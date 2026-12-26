using System;
using System.Collections.Generic;
using UnityEngine;

namespace GemeoDigital
{
    /// <summary>Estado de um eixo do semáforo.</summary>
    public enum SignalState { Green, Amber, Red }

    /// <summary>
    /// Um cruzamento semaforizado (para o tráfego frear no vermelho).
    /// Position = centro do cruzamento; AxisA/AxisB = direções dos
    /// dois eixos de ruas (unitárias, no plano XZ); StateA/StateB =
    /// estado atual de cada eixo; StopOffset = distância aproximada
    /// do centro até a linha de retenção (pare antes disso).
    /// Os campos de estado são atualizados pelo CityLife a cada
    /// troca de fase — não modifique esta lista por fora.
    /// </summary>
    public class TrafficSignalInfo
    {
        public Vector3 Position;
        public Vector3 AxisA;
        public Vector3 AxisB;
        public SignalState StateA;
        public SignalState StateB;
        public float StopOffset;
    }

    /// <summary>
    /// Vida da cidade (v0.6): semáforos funcionais nos cruzamentos
    /// principais e pedestres andando nas calçadas das ruas reais.
    /// Tudo procedural, sem marcas nem imagens de terceiros.
    ///
    /// Semáforos: detecta nós do grafo de ruas com grau &gt;= 3 perto
    /// do centro (raio ~700 m), com espaçamento mínimo de ~90 m e
    /// teto por qualidade (Leve 6, Normal 10, Alta 16). Cada
    /// aproximação ganha poste na esquina, braço sobre a via e caixa
    /// com 3 luzes de verdade. Os dois eixos do cruzamento alternam:
    /// verde 14 s, amarelo 3 s, vermelho total 1 s de segurança —
    /// ciclo de 36 s, então cada eixo fica ~19 s no vermelho (é o
    /// preço de alternar os dois sentidos, como num semáforo real).
    /// As fases são desencontradas por cruzamento (hash da posição).
    /// Normal/Alta ganham também semáforo de pedestre no poste
    /// (vermelho/verde), um por eixo.
    ///
    /// Draw calls dos semáforos: postes/braços/caixas/lentes apagadas
    /// vão numa mesh combinada em células de 200 m (culling por
    /// célula). Só a lente acesa de cada caixa é um renderer próprio
    /// (1 por aproximação, desligado a mais de 300 m do jogador) e
    /// troca de mesh/material só na virada de fase — custo de CPU
    /// praticamente zero por frame.
    ///
    /// Pedestres: 10 no Leve, 22 no Normal, 34 na Alta (25/12),
    /// andando na
    /// calçada de ruas reais (deslocados para o lado da calçada,
    /// virando no fim do trecho), com velocidades, roupas, tons de
    /// pele e alturas variados. Alguns esperam parados (ponto de
    /// ônibus / vitrine) e quem anda às vezes para um pouco. Quem
    /// fica a mais de 500 m do jogador renasce perto dele, como o
    /// tráfego faz. Renderers por pedestre: 4 no Leve (corpo com
    /// braços modelados, 2 pernas que balançam, sombra de contato),
    /// 5 no Normal/Alta (braços balançam de verdade e o corpo projeta
    /// sombra dinâmica; sem disco de contato). No Leve a sombra é o
    /// disco transparente barato (mesmo truque dos carros): ancora o
    /// pedestre no chão sem gastar o passe de sombras do Adreno 618.
    /// </summary>
    public class CityLife : MonoBehaviour
    {
        // ---------- constantes de ajuste ----------
        private const float SignalRadius = 700f;    // raio do centro
        private const float SignalSpacing = 90f;    // entre semáforos
        private const float GreenTime = 14f;
        private const float AmberTime = 3f;
        private const float AllRedTime = 1f;        // segurança
        private const float CycleTime =
            (GreenTime + AmberTime + AllRedTime) * 2f; // 36 s
        private const float LitVisibleDist = 300f;  // culling das lentes
        private const float PedRespawnDist = 500f;

        // ---------- estruturas internas ----------
        private class Arm
        {
            public Vector3 Dir;    // do centro para fora, unitário XZ
            public float Width;    // largura da via deste braço
            public int Axis;       // 0 = eixo A, 1 = eixo B
        }

        private class NodeInfo
        {
            public long Key;
            public Vector3 Position;
            public List<Arm> Arms = new List<Arm>();
            public float WidthSum;
            public float MaxWidth;
        }

        private class SignalHead
        {
            public GameObject Lit;        // lente acesa (renderer próprio)
            public MeshFilter LitFilter;
            public Vector3 Center;        // centro da caixa
            public Vector3 Facing;        // para onde a caixa olha
            public int Axis;
            public bool Pedestrian;       // true = semáforo de pedestre
        }

        private class Intersection
        {
            public TrafficSignalInfo Info;
            public float PhaseOffset;
            public int PhaseIndex = -1;
            public List<SignalHead> Heads = new List<SignalHead>();
        }

        private class Pedestrian
        {
            public GameObject Root;
            public Transform Body;        // tronco/cabeça (balança)
            public Transform LegL;
            public Transform LegR;
            public Transform ArmL;        // null no Leve (braço no corpo)
            public Transform ArmR;
            public RoadPath Road;
            public float[] Cum;           // comprimento acumulado
            public float Length;
            public float S;               // posição ao longo da rua
            public int DirSign = 1;
            public float SideOffset;      // deslocamento p/ a calçada
            public float SideSign = 1f;
            public float YOffset;         // topo da calçada (0,20 m)
            public float Speed;
            public float Phase;           // fase da passada (rad)
            public float SwingAmp;        // 0 parado, 1 andando
            public bool Waiting;
            public float StateTimer;
            public float TurnTimer;
            public Quaternion TargetRot;
            public System.Random Rng;
            // 22/12: guarda-chuva (null = nao tem, apressa na
            // chuva) e desvio lateral p/ nao atravessar
            // engradado/freezer/cavalete nem outra pessoa.
            public GameObject Umbrella;
            public float Dodge;
            // 25/12: tipo de espera (0 ponto, 1 conversa,
            // 2 celular, 3 vitrine) e se tem celular na mao.
            public int WaitKind;
            public bool HasPhone;
        }

        // ---------- estado ----------
        private GameObject _root;
        private Transform _player;
        private Vector3 _cityCenter;
        private QualityLevel _quality;
        private bool _running;
        private float _time;
        private float _visibilityTimer;
        private readonly List<Intersection> _intersections =
            new List<Intersection>();
        private readonly List<Pedestrian> _peds = new List<Pedestrian>();
        private readonly List<RoadPath> _walkRoads = new List<RoadPath>();
        private readonly Dictionary<RoadPath, float[]> _cumCache =
            new Dictionary<RoadPath, float[]>();
        private readonly List<float> _walkWeights = new List<float>();
        private float _walkWeightTotal;
        private readonly List<Mesh> _ownedMeshes = new List<Mesh>();
        private readonly List<Material> _ownedMaterials =
            new List<Material>();
        // Grade espacial dos obstaculos de calcada (25/12/2026):
        // antes cada pedestre varria a lista da cidade inteira a
        // cada frame (34 x milhares). Celula de 8 m, consulta 3x3.
        private readonly Dictionary<long, List<Vector4>> _obGrid =
            new Dictionary<long, List<Vector4>>();
        private List<Vector4> _obSource;

        // Lentes acesas: o shader emite pela cor do VÉRTICE
        // (o.Emission = vertexLinear * _EmissionAlways), então cada
        // cor é uma mesh tingida e um único material emissivo serve
        // para todas — trocar a lente é trocar a mesh do filtro.
        private Material _litMaterial;
        private Mesh _lensRed, _lensAmber, _lensGreen;
        private Mesh _pedLensRed, _pedLensGreen;
        private Material _shadowMaterial;
        private Mesh _shadowMesh;

        /// <summary>Semáforos ativos da cidade atual (somente leitura;
        /// os estados mudam sozinhos a cada fase).</summary>
        public static List<TrafficSignalInfo> Signals
        {
            get { return Registry; }
        }
        private static readonly List<TrafficSignalInfo> Registry =
            new List<TrafficSignalInfo>();

        public int SignalCount { get { return _intersections.Count; } }
        public int PedestrianCount { get { return _peds.Count; } }

        // ================= API pública =================

        /// <summary>(Re)inicia semáforos e pedestres para a cidade
        /// recém-carregada. roads = vias dirigíveis (as mesmas do
        /// tráfego); quality define os tetos de contagem.</summary>
        public void StartLife(List<RoadPath> roads, Vector3 cityCenter,
                              Transform player, QualityLevel quality)
        {
            StopLife();
            if (roads == null || roads.Count == 0) return;
            _player = player;
            _cityCenter = cityCenter;
            _quality = quality;
            _time = 0f;

            _root = new GameObject("VidaDaCidade");
            _root.transform.SetParent(transform, false);

            CreateSharedAssets();
            BuildSignals(roads);
            BuildPedestrians(roads);
            _running = true;
            foreach (Intersection inter in _intersections)
                ApplyPhase(inter, true);
            UpdateLitVisibility();
            Debug.Log(string.Format(
                "[GemeoDigital] Vida da cidade: {0} semáforos, " +
                "{1} pedestres ({2}).",
                _intersections.Count, _peds.Count, quality));
        }

        /// <summary>Remove semáforos e pedestres (troca de cidade).</summary>
        public void StopLife()
        {
            _running = false;
            if (_root != null) Destroy(_root);
            _root = null;
            _intersections.Clear();
            _peds.Clear();
            _walkRoads.Clear();
            _cumCache.Clear();
            _walkWeights.Clear();
            _walkWeightTotal = 0f;
            Registry.Clear();
            foreach (Mesh mesh in _ownedMeshes)
                if (mesh != null) Destroy(mesh);
            _ownedMeshes.Clear();
            foreach (Material mat in _ownedMaterials)
                if (mat != null) Destroy(mat);
            _ownedMaterials.Clear();
            _litMaterial = null;
            _shadowMaterial = null;
            _lensRed = _lensAmber = _lensGreen = null;
            _pedLensRed = _pedLensGreen = null;
            _shadowMesh = null;
        }

        private void OnDestroy() { StopLife(); }

        /// <summary>
        /// Há um semáforo no vermelho (ou amarelo) logo à frente?
        /// Para o tráfego frear: pos/forward = posição e frente do
        /// veículo, range = até onde olhar (ex.: 26 m). Só conta
        /// cruzamento à frente (2 m a range), alinhado com a via
        /// (desvio lateral até 9 m) e cujo eixo coincide com o
        /// sentido do veículo — quem já entrou no cruzamento não
        /// freia no meio dele. Amarelo conta como "pare" (freio
        /// suave é decisão de quem chama; veja TryGetSignalAhead
        /// para distinguir e saber a distância).
        /// </summary>
        public static bool IsRedNear(Vector3 pos, Vector3 forward,
                                     float range)
        {
            SignalState state;
            float distance;
            return TryGetSignalAhead(pos, forward, range,
                                     out state, out distance) &&
                   state != SignalState.Green;
        }

        /// <summary>Versão completa do IsRedNear: devolve o estado do
        /// eixo do veículo e a distância até o centro do cruzamento
        /// (compare com TrafficSignalInfo.StopOffset para saber onde
        /// parar). Retorna false se não há semáforo à frente.</summary>
        public static bool TryGetSignalAhead(Vector3 pos, Vector3 forward,
                                             float range,
                                             out SignalState state,
                                             out float distance)
        {
            state = SignalState.Green;
            distance = float.MaxValue;
            Vector3 fwd = forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) return false;
            fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            bool found = false;
            foreach (TrafficSignalInfo info in Registry)
            {
                Vector3 to = info.Position - pos;
                to.y = 0f;
                float ahead = Vector3.Dot(to, fwd);
                if (ahead < 2f || ahead > range) continue;
                float side = Mathf.Abs(Vector3.Dot(to, right));
                if (side > 9f) continue; // rua paralela / outro eixo
                if (ahead >= distance) continue;
                // Eixo do veículo = o mais alinhado com a frente dele.
                float alignA = Mathf.Abs(Vector3.Dot(fwd, info.AxisA));
                float alignB = Mathf.Abs(Vector3.Dot(fwd, info.AxisB));
                state = alignA >= alignB ? info.StateA : info.StateB;
                distance = ahead;
                found = true;
            }
            return found;
        }

        // ================= ciclo de vida =================

        private void Update()
        {
            if (!_running) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            _time += dt;

            foreach (Intersection inter in _intersections)
                ApplyPhase(inter, false);

            _visibilityTimer -= dt;
            if (_visibilityTimer <= 0f)
            {
                _visibilityTimer = 0.4f;
                UpdateLitVisibility();
            }

            Vector3 playerPos = _player != null
                ? _player.position : _cityCenter;
            foreach (Pedestrian ped in _peds)
            {
                UpdatePedestrian(ped, dt, playerPos);
                // 23/12: pedestre longe nao desenha (5 renderers
                // x28 na Alta); a 450 m ele e sub-pixel. A logica
                // e o renascimento perto do jogador continuam.
                if (ped.Root != null)
                {
                    float dx = ped.Root.transform.position.x -
                               playerPos.x;
                    float dz = ped.Root.transform.position.z -
                               playerPos.z;
                    bool show = dx * dx + dz * dz < 450f * 450f;
                    if (ped.Root.activeSelf != show)
                        ped.Root.SetActive(show);
                }
            }
        }

        private void CreateSharedAssets()
        {
            // Material das lentes acesas: clone do emissivo com
            // emissão sempre ligada (semáforo acende de dia também),
            // no mesmo padrão do CarFactory.MakeLightMaterial.
            _litMaterial = new Material(MaterialFactory.Emissive);
            _litMaterial.name = "Gemeo_SemaforoAceso";
            if (_litMaterial.HasProperty("_Color"))
                _litMaterial.SetColor("_Color", Color.white);
            if (_litMaterial.HasProperty("_EmissionStrength"))
                _litMaterial.SetFloat("_EmissionStrength", 0f);
            if (_litMaterial.HasProperty("_EmissionAlways"))
                _litMaterial.SetFloat("_EmissionAlways", 3.4f);
            _ownedMaterials.Add(_litMaterial);

            _lensRed = MakeLensMesh(0.125f,
                new Color(1.0f, 0.10f, 0.07f));
            _lensAmber = MakeLensMesh(0.125f,
                new Color(1.0f, 0.62f, 0.08f));
            _lensGreen = MakeLensMesh(0.125f,
                new Color(0.10f, 0.95f, 0.35f));
            _pedLensRed = MakeSquareMesh(0.17f,
                new Color(1.0f, 0.12f, 0.08f));
            _pedLensGreen = MakeSquareMesh(0.17f,
                new Color(0.12f, 0.95f, 0.38f));

            // Sombra de contato do pedestre (Leve): disco com alpha
            // sumindo na borda, no shader transparente dos vidros —
            // mesmo truque da sombra de contato dos carros.
            Shader shader = Resources.Load<Shader>("Shaders/CarGlass");
            if (shader == null)
                shader = Shader.Find("GemeoDigital/CarGlass");
            if (shader != null)
            {
                _shadowMaterial = new Material(shader);
                _shadowMaterial.name = "Gemeo_SombraPedestre";
                if (_shadowMaterial.HasProperty("_Color"))
                    _shadowMaterial.SetColor("_Color", Color.white);
                if (_shadowMaterial.HasProperty("_Glossiness"))
                    _shadowMaterial.SetFloat("_Glossiness", 0.1f);
                _ownedMaterials.Add(_shadowMaterial);
            }
            else
            {
                // Sem o shader: disco escuro opaco (alpha ignorado),
                // ainda ancora o pedestre no chão.
                _shadowMaterial = MaterialFactory.Plain;
            }
            _shadowMesh = MakeShadowMesh();
        }

        /// <summary>Disco de lente virado para +Z (a rotação do
        /// GameObject aponta para os motoristas).</summary>
        private Mesh MakeLensMesh(float radius, Color color)
        {
            var b = new MeshBuilder();
            b.AddDisc(Vector3.zero, Vector3.left, Vector3.up,
                      radius, 14, color);
            return TakeMesh(b);
        }

        private Mesh MakeSquareMesh(float size, Color color)
        {
            float h = size * 0.5f;
            var b = new MeshBuilder();
            b.AddQuad(new Vector3(-h, -h, 0f), new Vector3(h, -h, 0f),
                      new Vector3(h, h, 0f), new Vector3(-h, h, 0f),
                      color, Vector3.forward);
            return TakeMesh(b);
        }

        private Mesh MakeShadowMesh()
        {
            var b = new MeshBuilder();
            const int segs = 14;
            var centerColor = new Color(0.02f, 0.02f, 0.03f, 0.50f);
            var rimColor = new Color(0.02f, 0.02f, 0.03f, 0f);
            Vector3 center = new Vector3(0f, 0.02f, 0f);
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * Mathf.PI * 2f / segs;
                float a1 = (i + 1) * Mathf.PI * 2f / segs;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * 0.46f, 0.02f,
                                         Mathf.Sin(a0) * 0.46f);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * 0.46f, 0.02f,
                                         Mathf.Sin(a1) * 0.46f);
                b.AddTriangleShaded(center, p1, p0,
                                    centerColor, rimColor, rimColor,
                                    Vector3.up, Vector3.up, Vector3.up,
                                    Vector2.zero, Vector2.zero,
                                    Vector2.zero);
            }
            return TakeMesh(b);
        }

        private Mesh TakeMesh(MeshBuilder builder)
        {
            List<Mesh> meshes = builder.Finish();
            Mesh mesh = meshes.Count > 0 ? meshes[0] : new Mesh();
            _ownedMeshes.Add(mesh);
            for (int i = 1; i < meshes.Count; i++)
                _ownedMeshes.Add(meshes[i]);
            return mesh;
        }

        // ================= semáforos =================

        private static long NodeKey(Vector3 p)
        {
            long x = Mathf.RoundToInt(p.x);
            long z = Mathf.RoundToInt(p.z);
            return (x + 100000) * 1000000L + (z + 100000);
        }

        private void BuildSignals(List<RoadPath> roads)
        {
            int cap = _quality == QualityLevel.Leve ? 6
                    : _quality == QualityLevel.Alta ? 16 : 10;

            // Grafo de nós: cada ponto coincidente de ruas vira um nó
            // com "braços" (direções de saída). Grau = nº de braços
            // distintos (direções quase iguais são fundidas).
            var nodes = new Dictionary<long, NodeInfo>();
            foreach (RoadPath road in roads)
            {
                if (road.Points == null || road.Points.Count < 2)
                    continue;
                float width = CityBuilder.RoadWidth(road.Type);
                for (int i = 0; i < road.Points.Count - 1; i++)
                {
                    Vector3 a = road.Points[i];
                    Vector3 b = road.Points[i + 1];
                    Vector3 dir = b - a;
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 2.25f) continue; // < 1,5 m
                    dir.Normalize();
                    AddArm(GetNode(nodes, a), dir, width);
                    AddArm(GetNode(nodes, b), -dir, width);
                }
            }

            var candidates = new List<NodeInfo>();
            foreach (KeyValuePair<long, NodeInfo> pair in nodes)
            {
                NodeInfo node = pair.Value;
                if (node.Arms.Count < 3) continue;
                foreach (Arm arm in node.Arms)
                {
                    node.WidthSum += arm.Width;
                    node.MaxWidth = Mathf.Max(node.MaxWidth, arm.Width);
                }
                candidates.Add(node);
            }
            // Mais importantes primeiro: vias largas e perto do centro.
            Vector3 center = _cityCenter;
            candidates.Sort(delegate (NodeInfo x, NodeInfo y)
            {
                float sx = x.WidthSum + x.Arms.Count * 3f -
                           DistXZ(x.Position, center) * 0.015f;
                float sy = y.WidthSum + y.Arms.Count * 3f -
                           DistXZ(y.Position, center) * 0.015f;
                return sy.CompareTo(sx);
            });

            var chosen = new List<NodeInfo>();
            var chosenKeys = new HashSet<long>();
            // 1ª passada: regra cheia (centro, vias de verdade, 90 m).
            PickSignals(candidates, chosen, chosenKeys, cap,
                        SignalRadius, 18f, SignalSpacing);
            // 2ª passada relaxada: cidade pequena/ruas estreitas ainda
            // ganha semáforo no cruzamento principal.
            if (chosen.Count < cap)
                PickSignals(candidates, chosen, chosenKeys, cap,
                            1000f, 13.5f, 70f);
            if (chosen.Count == 0) return;

            var statics = new MeshBuilder { CellSize = 200f };
            foreach (NodeInfo node in chosen)
                BuildIntersection(node, statics);
            BuildStaticInto(statics, "Semaforos", MaterialFactory.Plain,
                            true, true);
        }

        private void PickSignals(List<NodeInfo> candidates,
                                 List<NodeInfo> chosen,
                                 HashSet<long> chosenKeys, int cap,
                                 float radius, float minWidthSum,
                                 float spacing)
        {
            foreach (NodeInfo node in candidates)
            {
                if (chosen.Count >= cap) return;
                if (chosenKeys.Contains(node.Key)) continue;
                if (node.WidthSum < minWidthSum) continue;
                if (DistXZ(node.Position, _cityCenter) > radius)
                    continue;
                bool tooClose = false;
                foreach (NodeInfo other in chosen)
                    if (DistXZ(node.Position, other.Position) < spacing)
                    { tooClose = true; break; }
                if (tooClose) continue;
                chosen.Add(node);
                chosenKeys.Add(node.Key);
            }
        }

        private static NodeInfo GetNode(Dictionary<long, NodeInfo> nodes,
                                        Vector3 p)
        {
            long key = NodeKey(p);
            NodeInfo node;
            if (!nodes.TryGetValue(key, out node))
            {
                node = new NodeInfo { Key = key, Position = p };
                nodes[key] = node;
            }
            return node;
        }

        private static void AddArm(NodeInfo node, Vector3 dir, float width)
        {
            foreach (Arm arm in node.Arms)
            {
                if (Vector3.Dot(arm.Dir, dir) > 0.90f)
                {
                    arm.Width = Mathf.Max(arm.Width, width);
                    return;
                }
            }
            if (node.Arms.Count < 5)
                node.Arms.Add(new Arm { Dir = dir, Width = width });
        }

        private void BuildIntersection(NodeInfo node, MeshBuilder statics)
        {
            Vector3 center = node.Position;
            center.y = TerrainHeight.Sample(center.x, center.z);

            // Eixo A = braço da via mais larga; eixo B = braço mais
            // perpendicular a ele. Cada braço pertence ao eixo mais
            // alinhado com ele (sentidos opostos = mesmo eixo).
            Arm armA = node.Arms[0];
            foreach (Arm arm in node.Arms)
                if (arm.Width > armA.Width) armA = arm;
            Arm armB = node.Arms[0];
            float bestPerp = float.MaxValue;
            foreach (Arm arm in node.Arms)
            {
                float align = Mathf.Abs(Vector3.Dot(arm.Dir, armA.Dir));
                if (align < bestPerp) { bestPerp = align; armB = arm; }
            }
            foreach (Arm arm in node.Arms)
            {
                float alignA = Mathf.Abs(Vector3.Dot(arm.Dir, armA.Dir));
                float alignB = Mathf.Abs(Vector3.Dot(arm.Dir, armB.Dir));
                arm.Axis = alignA >= alignB ? 0 : 1;
            }

            float crossHalfMax = 0f;
            foreach (Arm arm in node.Arms)
                crossHalfMax = Mathf.Max(crossHalfMax, arm.Width * 0.5f);

            var inter = new Intersection
            {
                Info = new TrafficSignalInfo
                {
                    Position = center,
                    AxisA = armA.Dir,
                    AxisB = armB.Dir,
                    StateA = SignalState.Red,
                    StateB = SignalState.Red,
                    StopOffset = crossHalfMax + 2.4f,
                },
                PhaseOffset = PhaseOffsetFor(center),
            };
            _intersections.Add(inter);
            Registry.Add(inter.Info);

            bool pedSignals = _quality != QualityLevel.Leve;
            var pedAxisDone = new bool[2];
            foreach (Arm arm in node.Arms)
            {
                // Meia-largura da rua que cruza (para pôr o poste do
                // outro lado do cruzamento, como no Brasil).
                float crossHalf = 0f;
                foreach (Arm other in node.Arms)
                    if (other.Axis != arm.Axis)
                        crossHalf = Mathf.Max(crossHalf,
                                              other.Width * 0.5f);
                if (crossHalf <= 0f) crossHalf = arm.Width * 0.5f;
                crossHalf = Mathf.Clamp(crossHalf, 2.5f, 5.5f);

                bool withPed = pedSignals && !pedAxisDone[arm.Axis];
                if (withPed) pedAxisDone[arm.Axis] = true;
                BuildSignalHead(inter, arm, center, crossHalf,
                                withPed, statics);
            }
        }

        /// <summary>Poste + braço + caixa para quem vem pelo braço
        /// "arm" (motorista anda em -arm.Dir e olha para a caixa do
        /// outro lado do cruzamento).</summary>
        private void BuildSignalHead(Intersection inter, Arm arm,
                                     Vector3 center, float crossHalf,
                                     bool withPedestrian,
                                     MeshBuilder statics)
        {
            Vector3 d = arm.Dir;                       // p/ fora do centro
            Vector3 right = new Vector3(d.z, 0f, -d.x);   // direita de d
            Vector3 driverRight = -right;              // direita de quem vem
            float half = arm.Width * 0.5f;
            float far = crossHalf + 1.6f;              // além do centro

            Color poleColor = new Color(0.16f, 0.20f, 0.18f);
            Color boxColor = new Color(0.05f, 0.055f, 0.06f);
            Color plateColor = new Color(0.85f, 0.62f, 0.10f);

            // Poste na esquina do outro lado, na calçada, à direita
            // do motorista.
            Vector3 poleXZ = center - d * far + driverRight * (half + 1.0f);
            float poleGround = TerrainHeight.Sample(poleXZ.x, poleXZ.z);
            Vector3 poleBase = new Vector3(poleXZ.x, poleGround + 0.10f,
                                           poleXZ.z);
            statics.AddCylinder(poleBase, 0.17f, 0.45f, 8,
                                poleColor * 0.8f);
            statics.AddCylinder(poleBase, 0.09f, 5.6f, 8, poleColor,
                                0.07f);

            // Caixa sobre a faixa de quem vem, pendurada no braço.
            Vector3 headXZ = center - d * far + driverRight * (half * 0.45f);
            float headGround = TerrainHeight.Sample(headXZ.x, headXZ.z);
            float headY = Mathf.Max(poleGround, headGround) + 4.55f;
            Vector3 headCenter = new Vector3(headXZ.x, headY, headXZ.z);

            Vector3 armStart = poleBase + Vector3.up * 5.45f;
            Vector3 armEnd = headCenter + Vector3.up * 0.72f;
            statics.AddBeam(armStart, armEnd, 0.055f, poleColor, 6);
            // Tirante diagonal do poste até o meio do braço.
            statics.AddBeam(poleBase + Vector3.up * 4.35f,
                            (armStart + armEnd) * 0.5f,
                            0.028f, poleColor, 5);
            // Haste que desce do braço até a caixa.
            statics.AddBeam(armEnd, headCenter + Vector3.up * 0.49f,
                            0.035f, poleColor, 5);

            // Placa de fundo amarela + caixa preta (padrão brasileiro).
            statics.AddOrientedBox(
                headCenter - d * 0.17f - Vector3.up * 0.54f,
                right, d, new Vector3(0.48f, 1.08f, 0.04f),
                plateColor, plateColor * 0.9f);
            statics.AddOrientedBox(
                headCenter - Vector3.up * 0.49f,
                right, d, new Vector3(0.36f, 0.98f, 0.30f),
                boxColor, boxColor * 1.6f);

            // Lentes apagadas (tingidas escuras) + aro + pala.
            Color[] darkLens =
            {
                new Color(0.28f, 0.05f, 0.04f),  // vermelho
                new Color(0.30f, 0.18f, 0.03f),  // amarelo
                new Color(0.04f, 0.26f, 0.10f),  // verde
            };
            for (int i = 0; i < 3; i++)
            {
                float yOff = 0.32f - i * 0.32f;
                Vector3 lens = headCenter + d * 0.155f +
                               Vector3.up * yOff;
                statics.AddDisc(lens - d * 0.006f, -right, Vector3.up,
                                0.148f, 12, boxColor * 2.2f);
                statics.AddDisc(lens, -right, Vector3.up,
                                0.125f, 12, darkLens[i]);
                // Pala (visor) sobre a lente.
                Vector3 hood = headCenter + d * 0.26f +
                               Vector3.up * (yOff + 0.145f);
                statics.AddOrientedBox(hood, right, d,
                    new Vector3(0.31f, 0.035f, 0.30f),
                    boxColor, boxColor * 1.4f);
            }

            // Lente acesa: renderer próprio, troca de mesh/posição
            // só na virada de fase.
            var lit = new GameObject("LuzSemaforo");
            lit.transform.SetParent(_root.transform, false);
            lit.transform.position = headCenter + d * 0.168f;
            lit.transform.rotation = Quaternion.LookRotation(d,
                                                             Vector3.up);
            var litFilter = lit.AddComponent<MeshFilter>();
            litFilter.sharedMesh = _lensRed;
            MeshRenderer litRenderer = lit.AddComponent<MeshRenderer>();
            litRenderer.sharedMaterial = _litMaterial;
            litRenderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            litRenderer.receiveShadows = false;
            inter.Heads.Add(new SignalHead
            {
                Lit = lit,
                LitFilter = litFilter,
                Center = headCenter,
                Facing = d,
                Axis = arm.Axis,
                Pedestrian = false,
            });

            if (!withPedestrian) return;

            // Semáforo de pedestre no poste, olhando para quem vai
            // atravessar a rua transversal (verde junto do eixo).
            Vector3 pedCenter = poleBase + d * 0.16f +
                                Vector3.up * 2.55f;
            statics.AddOrientedBox(
                pedCenter - d * 0.10f - Vector3.up * 0.30f,
                right, d, new Vector3(0.36f, 0.60f, 0.04f),
                plateColor, plateColor * 0.9f);
            statics.AddOrientedBox(
                pedCenter - Vector3.up * 0.26f,
                right, d, new Vector3(0.28f, 0.52f, 0.18f),
                boxColor, boxColor * 1.6f);
            statics.AddDisc(pedCenter + d * 0.095f + Vector3.up * 0.13f,
                            -right, Vector3.up, 0.09f, 10, darkLens[0]);
            statics.AddDisc(pedCenter + d * 0.095f - Vector3.up * 0.13f,
                            -right, Vector3.up, 0.09f, 10, darkLens[2]);

            var pedLit = new GameObject("LuzPedestre");
            pedLit.transform.SetParent(_root.transform, false);
            pedLit.transform.position = pedCenter + d * 0.108f +
                                        Vector3.up * 0.13f;
            pedLit.transform.rotation = Quaternion.LookRotation(d,
                                                                Vector3.up);
            var pedFilter = pedLit.AddComponent<MeshFilter>();
            pedFilter.sharedMesh = _pedLensRed;
            MeshRenderer pedRenderer =
                pedLit.AddComponent<MeshRenderer>();
            pedRenderer.sharedMaterial = _litMaterial;
            pedRenderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            pedRenderer.receiveShadows = false;
            inter.Heads.Add(new SignalHead
            {
                Lit = pedLit,
                LitFilter = pedFilter,
                Center = pedCenter,
                Facing = d,
                Axis = arm.Axis,
                Pedestrian = true,
            });
        }

        private static float PhaseOffsetFor(Vector3 center)
        {
            unchecked
            {
                int h = Mathf.RoundToInt(center.x) * 73856093 ^
                        Mathf.RoundToInt(center.z) * 19349663;
                return (h & 0xFFFF) / 65535f * CycleTime;
            }
        }

        /// <summary>Avança o ciclo e, se a fase virou, troca as
        /// lentes acesas e os estados expostos ao tráfego.</summary>
        private void ApplyPhase(Intersection inter, bool force)
        {
            float t = (_time + inter.PhaseOffset) % CycleTime;
            float greenEnd = GreenTime;
            float amberEnd = greenEnd + AmberTime;
            float allRedEnd = amberEnd + AllRedTime;
            int phase;
            SignalState stateA, stateB;
            if (t < greenEnd)
            { phase = 0; stateA = SignalState.Green; stateB = SignalState.Red; }
            else if (t < amberEnd)
            { phase = 1; stateA = SignalState.Amber; stateB = SignalState.Red; }
            else if (t < allRedEnd)
            { phase = 2; stateA = SignalState.Red; stateB = SignalState.Red; }
            else if (t < allRedEnd + GreenTime)
            { phase = 3; stateA = SignalState.Red; stateB = SignalState.Green; }
            else if (t < allRedEnd + GreenTime + AmberTime)
            { phase = 4; stateA = SignalState.Red; stateB = SignalState.Amber; }
            else
            { phase = 5; stateA = SignalState.Red; stateB = SignalState.Red; }

            if (!force && phase == inter.PhaseIndex) return;
            inter.PhaseIndex = phase;
            inter.Info.StateA = stateA;
            inter.Info.StateB = stateB;

            foreach (SignalHead head in inter.Heads)
            {
                SignalState state = head.Axis == 0 ? stateA : stateB;
                if (head.Pedestrian)
                {
                    bool go = state == SignalState.Green;
                    head.LitFilter.sharedMesh =
                        go ? _pedLensGreen : _pedLensRed;
                    head.Lit.transform.position = head.Center +
                        head.Facing * 0.108f +
                        Vector3.up * (go ? -0.13f : 0.13f);
                }
                else
                {
                    head.LitFilter.sharedMesh =
                        state == SignalState.Red ? _lensRed
                        : state == SignalState.Amber ? _lensAmber
                        : _lensGreen;
                    float yOff = state == SignalState.Red ? 0.32f
                               : state == SignalState.Amber ? 0f
                               : -0.32f;
                    head.Lit.transform.position = head.Center +
                        head.Facing * 0.168f + Vector3.up * yOff;
                }
            }
        }

        /// <summary>Lente acesa longe do jogador nem entra no
        /// culling: desliga o GameObject (checagem a cada 0,4 s).</summary>
        private void UpdateLitVisibility()
        {
            Vector3 playerPos = _player != null
                ? _player.position : _cityCenter;
            foreach (Intersection inter in _intersections)
            {
                bool near = DistXZ(inter.Info.Position, playerPos) <
                            LitVisibleDist;
                foreach (SignalHead head in inter.Heads)
                    if (head.Lit != null) head.Lit.SetActive(near);
            }
        }

        private void BuildStaticInto(MeshBuilder builder, string name,
                                     Material material, bool castShadows,
                                     bool receiveShadows)
        {
            List<Mesh> meshes = builder.Finish();
            for (int i = 0; i < meshes.Count; i++)
            {
                _ownedMeshes.Add(meshes[i]);
                var go = new GameObject(name + "_" + i);
                go.transform.SetParent(_root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = meshes[i];
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = castShadows
                    ? UnityEngine.Rendering.ShadowCastingMode.On
                    : UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = receiveShadows;
            }
        }

        // ================= pedestres =================

        private static readonly Color[] SkinTones =
        {
            new Color(0.98f, 0.80f, 0.64f), new Color(0.92f, 0.70f, 0.52f),
            new Color(0.80f, 0.57f, 0.40f), new Color(0.66f, 0.44f, 0.30f),
            new Color(0.52f, 0.34f, 0.23f), new Color(0.40f, 0.26f, 0.18f),
        };
        private static readonly Color[] ShirtColors =
        {
            new Color(0.85f, 0.20f, 0.16f), new Color(0.15f, 0.40f, 0.85f),
            new Color(0.95f, 0.80f, 0.15f), new Color(0.20f, 0.70f, 0.35f),
            new Color(0.95f, 0.55f, 0.15f), new Color(0.90f, 0.45f, 0.70f),
            new Color(0.95f, 0.95f, 0.92f), new Color(0.25f, 0.25f, 0.30f),
            new Color(0.45f, 0.25f, 0.75f), new Color(0.15f, 0.75f, 0.80f),
            new Color(0.70f, 0.15f, 0.35f), new Color(0.55f, 0.75f, 0.30f),
        };
        private static readonly Color[] PantsColors =
        {
            new Color(0.18f, 0.25f, 0.50f), new Color(0.25f, 0.25f, 0.28f),
            new Color(0.45f, 0.38f, 0.30f), new Color(0.15f, 0.15f, 0.18f),
            new Color(0.60f, 0.55f, 0.45f), new Color(0.35f, 0.45f, 0.60f),
            new Color(0.50f, 0.20f, 0.20f), new Color(0.85f, 0.82f, 0.75f),
        };
        private static readonly Color[] HairColors =
        {
            new Color(0.08f, 0.06f, 0.05f), new Color(0.16f, 0.10f, 0.06f),
            new Color(0.32f, 0.20f, 0.10f), new Color(0.55f, 0.42f, 0.25f),
            new Color(0.75f, 0.73f, 0.70f),
        };

        private void BuildPedestrians(List<RoadPath> roads)
        {
            // Ruas onde faz sentido andar: sem rodovia nem beco de
            // serviço, com trecho mínimo para ir e voltar.
            foreach (RoadPath road in roads)
            {
                if (road.Points == null || road.Points.Count < 2)
                    continue;
                if (road.Type == "motorway" || road.Type == "trunk" ||
                    road.Type == "service" || road.Type == "track")
                    continue;
                if (road.Length < 60f) continue;
                _walkRoads.Add(road);
                float weight = Mathf.Min(road.Length, 500f);
                _walkWeights.Add(weight);
                _walkWeightTotal += weight;
            }
            if (_walkRoads.Count == 0) return;

            int count = _quality == QualityLevel.Leve ? 10
                      : _quality == QualityLevel.Alta ? 34 : 22;
            Vector3 anchor = _player != null
                ? _player.position : _cityCenter;
            for (int i = 0; i < count; i++)
            {
                var rng = new System.Random(20261219 + i * 131);
                Pedestrian ped = CreatePedestrian(rng);
                PlacePedestrian(ped, anchor, 20f, 380f);
                // Um quarto já nasce esperando (ponto de ônibus).
                if (rng.NextDouble() < 0.25)
                {
                    ped.Waiting = true;
                    ped.WaitKind = PickWaitKind(ped);
                    ped.StateTimer = 6f + (float)rng.NextDouble() * 16f;
                }
                _peds.Add(ped);
            }
        }

        private Pedestrian CreatePedestrian(System.Random rng)
        {
            Color skin = SkinTones[rng.Next(SkinTones.Length)];
            Color shirt = ShirtColors[rng.Next(ShirtColors.Length)];
            Color pants = PantsColors[rng.Next(PantsColors.Length)];
            Color hair = HairColors[rng.Next(HairColors.Length)];
            bool skirt = rng.NextDouble() < 0.30;
            bool hat = rng.NextDouble() < 0.22;
            bool bald = !hat && rng.NextDouble() < 0.12;
            bool backpack = rng.NextDouble() < 0.25;
            bool bag = !backpack && rng.NextDouble() < 0.20;
            // 25/12: vida de calcada - sacola de compras, mala,
            // capacete na mao, bone, cabelo longo, barba, oculos.
            bool shopping = rng.NextDouble() < 0.28;
            bool suitcase = !shopping && rng.NextDouble() < 0.12;
            bool helmet = !shopping && !suitcase &&
                          rng.NextDouble() < 0.14;
            bool cap = !hat && rng.NextDouble() < 0.18;
            bool longHair = !hat && !cap && rng.NextDouble() < 0.30;
            bool beard = rng.NextDouble() < 0.18;
            bool sunglasses = rng.NextDouble() < 0.16;
            bool cane = rng.NextDouble() < 0.08;
            Color accent = ShirtColors[rng.Next(ShirtColors.Length)];
            Color shoe = rng.NextDouble() < 0.5
                ? new Color(0.92f, 0.92f, 0.90f)
                : new Color(0.16f, 0.14f, 0.13f);
            bool swingArms = _quality != QualityLevel.Leve;
            bool castShadow = _quality != QualityLevel.Leve;

            var root = new GameObject("Pedestre");
            root.transform.SetParent(_root.transform, false);
            // Auditoria 20/12: 0,90-1,08 dava pedestre de ate
            // 1,94 m. Faixa adulta comum: 1,65-1,83 m.
            float heightScale = 0.92f + (float)rng.NextDouble() * 0.10f;
            root.transform.localScale =
                new Vector3(heightScale, heightScale, heightScale);

            var ped = new Pedestrian
            {
                Root = root,
                Rng = rng,
                Speed = 0.9f + (float)rng.NextDouble() * 0.8f,
                Phase = (float)rng.NextDouble() * Mathf.PI * 2f,
                TargetRot = Quaternion.LookRotation(Vector3.forward,
                                                    Vector3.up),
            };
            if (rng.NextDouble() < 0.12) ped.Speed = 2.0f; // apressado
            if (cane) ped.Speed = 0.72f; // passo curto, com bengala
            ped.HasPhone = rng.NextDouble() < 0.42;

            // ---- corpo (tronco, cabeça, cabelo/chapéu, mochila) ----
            var bodyGo = new GameObject("Corpo");
            bodyGo.transform.SetParent(root.transform, false);
            ped.Body = bodyGo.transform;
            var b = new MeshBuilder();
            if (skirt)
            {
                b.AddCone(new Vector3(0f, 0.58f, 0f), 0.31f, 0.52f,
                          10, pants);
                b.AddBox(new Vector3(0f, 1.02f, 0f),
                         new Vector3(0.34f, 0.18f, 0.22f), pants);
            }
            else
            {
                b.AddBox(new Vector3(0f, 0.95f, 0f),
                         new Vector3(0.34f, 0.24f, 0.23f), pants);
            }
            b.AddTaperedBox(new Vector3(0f, 1.02f, 0f),
                            new Vector2(0.35f, 0.23f),
                            new Vector3(0f, 1.48f, 0f),
                            new Vector2(0.43f, 0.26f), shirt);
            b.AddCylinder(new Vector3(0f, 1.46f, 0f), 0.055f, 0.12f,
                          7, skin);
            b.AddSphere(new Vector3(0f, 1.66f, 0f), 0.135f, 10, 7, skin);
            b.AddBox(new Vector3(0f, 1.63f, 0.135f),
                     new Vector3(0.045f, 0.06f, 0.04f), skin * 0.92f);
            if (hat)
            {
                b.AddDisc(new Vector3(0f, 1.745f, 0f), Vector3.right,
                          Vector3.forward, 0.21f, 12, accent);
                b.AddCylinder(new Vector3(0f, 1.73f, 0f), 0.135f, 0.11f,
                              10, accent, 0.12f);
            }
            else if (!bald)
            {
                b.AddSphereScaled(new Vector3(0f, 1.705f, -0.02f),
                                  new Vector3(0.143f, 0.126f, 0.143f),
                                  10, 6, hair);
            }
            if (backpack)
                b.AddBox(new Vector3(0f, 1.27f, -0.20f),
                         new Vector3(0.34f, 0.44f, 0.17f), accent);
            if (bag)
                b.AddBox(new Vector3(0.31f, 0.92f, 0f),
                         new Vector3(0.11f, 0.36f, 0.27f), accent);
            if (cap)
            {
                b.AddSphereScaled(new Vector3(0f, 1.72f, -0.01f),
                    new Vector3(0.145f, 0.10f, 0.145f), 10, 6, accent);
                b.AddBox(new Vector3(0f, 1.70f, 0.19f),
                         new Vector3(0.20f, 0.03f, 0.16f), accent);
            }
            if (longHair)
                b.AddBox(new Vector3(0f, 1.42f, -0.13f),
                         new Vector3(0.27f, 0.52f, 0.10f), hair);
            if (beard)
                b.AddBox(new Vector3(0f, 1.56f, 0.11f),
                         new Vector3(0.17f, 0.16f, 0.08f), hair);
            if (sunglasses)
                b.AddBox(new Vector3(0f, 1.68f, 0.13f),
                         new Vector3(0.22f, 0.06f, 0.04f),
                         new Color(0.06f, 0.06f, 0.08f));
            if (shopping)
            {
                // Sacola de compras generica na mao esquerda
                b.AddBox(new Vector3(-0.34f, 0.62f, 0.10f),
                         new Vector3(0.17f, 0.44f, 0.32f), accent);
                b.AddBeam(new Vector3(-0.29f, 0.90f, 0.10f),
                          new Vector3(-0.34f, 0.84f, 0.10f), 0.018f,
                          accent * 0.8f, 5);
            }
            if (suitcase)
            {
                b.AddBox(new Vector3(0.42f, 0.30f, 0.05f),
                         new Vector3(0.24f, 0.58f, 0.42f), accent);
                b.AddBeam(new Vector3(0.42f, 0.60f, 0.05f),
                          new Vector3(0.30f, 0.88f, 0.08f), 0.02f,
                          new Color(0.15f, 0.15f, 0.17f), 5);
            }
            if (helmet)
                b.AddSphereScaled(new Vector3(0.34f, 0.78f, 0.10f),
                    new Vector3(0.15f, 0.13f, 0.17f), 9, 6, accent);
            if (cane)
                b.AddBeam(new Vector3(0.30f, 0.88f, 0.12f),
                          new Vector3(0.36f, 0.02f, 0.22f), 0.02f,
                          new Color(0.40f, 0.28f, 0.16f), 5);
            if (ped.HasPhone && !swingArms)
                b.AddBox(new Vector3(0.29f, 0.96f, 0.16f),
                         new Vector3(0.09f, 0.17f, 0.02f),
                         new Color(0.08f, 0.08f, 0.10f));
            if (!swingArms)
            {
                // Leve: braços modelados no corpo (levemente dobrados);
                // o balanço vem do tronco girando a cada passada.
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 shoulder = new Vector3(s * 0.245f, 1.44f, 0f);
                    Vector3 elbow = new Vector3(s * 0.31f, 1.16f, 0.03f);
                    Vector3 hand = new Vector3(s * 0.29f, 0.90f, 0.10f);
                    b.AddBeam(shoulder, elbow, 0.058f, shirt, 6);
                    b.AddBeam(elbow, hand, 0.045f, skin, 6);
                    b.AddSphere(hand, 0.05f, 7, 5, skin);
                }
            }
            AddPart(bodyGo, b, castShadow);

            // ---- pernas (pivô no quadril) ----
            ped.LegL = CreateLeg(root.transform, -1, skirt, pants, skin,
                                 shoe, castShadow);
            ped.LegR = CreateLeg(root.transform, 1, skirt, pants, skin,
                                 shoe, castShadow);

            // ---- braços que balançam (Normal/Alta) ----
            if (swingArms)
            {
                ped.ArmL = CreateArm(ped.Body, -1, shirt, skin,
                                     _quality == QualityLevel.Alta,
                                     false);
                ped.ArmR = CreateArm(ped.Body, 1, shirt, skin,
                                     _quality == QualityLevel.Alta,
                                     ped.HasPhone);
            }
            else
            {
                // Leve: sombra de contato em vez de sombra dinâmica.
                var shadowGo = new GameObject("SombraContato");
                shadowGo.transform.SetParent(root.transform, false);
                shadowGo.AddComponent<MeshFilter>().sharedMesh =
                    _shadowMesh;
                MeshRenderer shadowRenderer =
                    shadowGo.AddComponent<MeshRenderer>();
                shadowRenderer.sharedMaterial = _shadowMaterial;
                shadowRenderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
                shadowRenderer.receiveShadows = false;
            }

            // Guarda-chuva de parte dos pedestres (22/12): aparece
            // so quando chove; quem nao tem apressa o passo.
            if (rng.NextDouble() < 0.60)
            {
                var umbGo = new GameObject("GuardaChuva");
                umbGo.transform.SetParent(ped.Body, false);
                umbGo.transform.localRotation =
                    Quaternion.Euler(7f, 0f, -5f);
                var ub = new MeshBuilder();
                Color canopy = ShirtColors[rng.Next(ShirtColors.Length)];
                ub.AddCone(new Vector3(0f, 1.98f, 0f), 0.54f, 0.20f,
                           10, canopy);
                ub.AddBeam(new Vector3(0.16f, 1.00f, 0.06f),
                           new Vector3(0f, 2.14f, 0f), 0.014f,
                           new Color(0.15f, 0.15f, 0.17f), 5);
                AddPart(umbGo, ub, castShadow);
                umbGo.SetActive(false);
                ped.Umbrella = umbGo;
            }
            return ped;
        }

        private Transform CreateLeg(Transform parent, int side, bool skirt,
                                    Color pants, Color skin, Color shoe,
                                    bool castShadow)
        {
            var go = new GameObject(side < 0 ? "PernaE" : "PernaD");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(side * 0.10f, 0.98f,
                                                     0f);
            var b = new MeshBuilder();
            Color legColor = skirt ? skin : pants;
            float thick = skirt ? 0.11f : 0.155f;
            b.AddTaperedBox(new Vector3(0f, -0.86f, 0f),
                            new Vector2(thick * 0.85f, thick),
                            new Vector3(0f, -0.04f, 0f),
                            new Vector2(thick, thick * 1.15f), legColor);
            b.AddBox(new Vector3(0f, -0.945f, 0.045f),
                     new Vector3(0.13f, 0.09f, 0.27f), shoe);
            AddPart(go, b, castShadow);
            return go.transform;
        }

        private Transform CreateArm(Transform parent, int side, Color shirt,
                                    Color skin, bool castShadow,
                                    bool phone)
        {
            var go = new GameObject(side < 0 ? "BracoE" : "BracoD");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(side * 0.245f, 1.45f,
                                                     0f);
            var b = new MeshBuilder();
            Vector3 elbow = new Vector3(side * 0.04f, -0.28f, 0.01f);
            Vector3 hand = new Vector3(side * 0.03f, -0.56f, 0.06f);
            b.AddBeam(Vector3.zero, elbow, 0.058f, shirt, 6);
            b.AddBeam(elbow, hand, 0.045f, skin, 6);
            b.AddSphere(hand, 0.05f, 7, 5, skin);
            if (phone)
                b.AddBox(hand + new Vector3(0f, 0.05f, 0.04f),
                         new Vector3(0.09f, 0.17f, 0.02f),
                         new Color(0.08f, 0.08f, 0.10f));
            AddPart(go, b, castShadow);
            return go.transform;
        }

        private static int PickWaitKind(Pedestrian ped)
        {
            double r = ped.Rng.NextDouble();
            if (r < 0.40) return 0;              // ponto de onibus
            if (r < 0.65) return 1;              // conversa
            if (r < 0.85) return ped.HasPhone ? 2 : 0; // celular
            return 3;                            // vitrine
        }

        private void AddPart(GameObject go, MeshBuilder builder,
                             bool castShadow)
        {
            go.AddComponent<MeshFilter>().sharedMesh = TakeMesh(builder);
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = MaterialFactory.Plain;
            renderer.shadowCastingMode = castShadow
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
        }

        /// <summary>Coloca (ou renasce) o pedestre numa calçada perto
        /// da âncora, sorteando rua pelo comprimento.</summary>
        private void PlacePedestrian(Pedestrian ped, Vector3 anchor,
                                     float minDist, float maxDist)
        {
            RoadPath bestRoad = null;
            float bestS = 0f;
            float bestScore = float.MaxValue;
            for (int attempt = 0; attempt < 80; attempt++)
            {
                RoadPath road = PickWalkRoad(ped.Rng);
                float s = 4f + (float)ped.Rng.NextDouble() *
                          Mathf.Max(1f, road.Length - 8f);
                Vector3 unusedDir;
                Vector3 pos = RoadPointAt(road, s, out unusedDir);
                float dist = DistXZ(pos, anchor);
                float lo = attempt < 45 ? minDist : 0f;
                float hi = attempt < 45 ? maxDist : maxDist * 1.8f;
                if (dist >= lo && dist <= hi)
                {
                    bestRoad = road;
                    bestS = s;
                    break;
                }
                float score = dist < lo ? lo - dist : dist - hi;
                if (score < bestScore)
                {
                    bestScore = score;
                    bestRoad = road;
                    bestS = s;
                }
            }
            if (bestRoad == null) return;

            ped.Road = bestRoad;
            ped.Cum = CumulativeLengthsCached(bestRoad);
            ped.Length = ped.Cum[ped.Cum.Length - 1];
            ped.S = Mathf.Clamp(bestS, 2f, Mathf.Max(2f, ped.Length - 2f));
            ped.DirSign = ped.Rng.NextDouble() < 0.5 ? -1 : 1;
            ped.SideSign = ped.Rng.NextDouble() < 0.5 ? -1f : 1f;
            float width = CityBuilder.RoadWidth(bestRoad.Type);
            // Mesma calcada do CityBuilder (2,3/1,6 m); anda na
            // faixa de fora do meio-fio, fora da linha de poste/
            // arvore (halfRoad + ~1,1 m).
            float walkWidth = width >= 6f ? 2.3f : 1.6f;
            float jitter = ((float)ped.Rng.NextDouble() - 0.5f) * 0.44f;
            float offset = width * 0.5f + walkWidth * 0.62f + jitter;
            offset = Mathf.Min(offset, width * 0.5f + walkWidth - 0.28f);
            ped.SideOffset = ped.SideSign * offset;
            // Topo da calçada do CityBuilder = chão + 0,20 m.
            ped.YOffset = 0.20f;
            ped.Waiting = false;
            ped.TurnTimer = 0f;
            ped.SwingAmp = 0f;
            ped.StateTimer = 18f + (float)ped.Rng.NextDouble() * 30f;
            SnapPedestrian(ped);
        }

        private RoadPath PickWalkRoad(System.Random rng)
        {
            float pick = (float)rng.NextDouble() * _walkWeightTotal;
            for (int i = 0; i < _walkRoads.Count; i++)
            {
                pick -= _walkWeights[i];
                if (pick <= 0f) return _walkRoads[i];
            }
            return _walkRoads[_walkRoads.Count - 1];
        }

        private static float[] CumulativeLengths(RoadPath road)
        {
            var cum = new float[road.Points.Count];
            float total = 0f;
            for (int i = 1; i < road.Points.Count; i++)
            {
                Vector3 d = road.Points[i] - road.Points[i - 1];
                d.y = 0f;
                total += d.magnitude;
                cum[i] = total;
            }
            return cum;
        }

        /// <summary>Ponto da rua no comprimento s (e direção do trecho,
        /// se dirOut for passado como vetor de 1 posição).</summary>
        private Vector3 RoadPointAt(RoadPath road, float s,
                                    out Vector3 dirOut)
        {
            return RoadPointAt(road, CumulativeLengthsCached(road),
                               s, out dirOut);
        }

        private float[] CumulativeLengthsCached(RoadPath road)
        {
            float[] cum;
            if (!_cumCache.TryGetValue(road, out cum))
            {
                cum = CumulativeLengths(road);
                _cumCache[road] = cum;
            }
            return cum;
        }

        private static Vector3 RoadPointAt(RoadPath road, float[] cum,
                                           float s, out Vector3 dirOut)
        {
            int last = road.Points.Count - 1;
            s = Mathf.Clamp(s, 0f, cum[last]);
            int i = 1;
            while (i < last && cum[i] < s) i++;
            float segLen = Mathf.Max(0.001f, cum[i] - cum[i - 1]);
            float t = (s - cum[i - 1]) / segLen;
            Vector3 a = road.Points[i - 1];
            Vector3 b = road.Points[i];
            {
                Vector3 dir = b - a;
                dir.y = 0f;
                dirOut = dir.sqrMagnitude > 0.0001f
                    ? dir.normalized : Vector3.forward;
            }
            return Vector3.Lerp(a, b, t);
        }

        /// <summary>Posição/rotação imediatas (nascimento/renascimento).</summary>
        private void SnapPedestrian(Pedestrian ped)
        {
            Vector3 dirOut;
            Vector3 pos = PedPosition(ped, out dirOut);
            ped.Root.transform.position = pos;
            Vector3 walkDir = dirOut * ped.DirSign;
            ped.TargetRot = Quaternion.LookRotation(walkDir, Vector3.up);
            ped.Root.transform.rotation = ped.TargetRot;
        }

        private Vector3 PedPosition(Pedestrian ped, out Vector3 dirOut)
        {
            Vector3 center = RoadPointAt(ped.Road, ped.Cum, ped.S,
                                         out dirOut);
            Vector3 dir = dirOut;
            Vector3 right = new Vector3(dir.z, 0f, -dir.x);
            Vector3 pos = center + right * ped.SideOffset;
            pos.y = TerrainHeight.Sample(pos.x, pos.z) + ped.YOffset;
            return pos;
        }

        private void EnsureObstacleGrid()
        {
            List<Vector4> src = CityBuilder.SidewalkObstacles;
            if (src == _obSource) return;
            _obSource = src;
            _obGrid.Clear();
            if (src == null) return;
            foreach (Vector4 ob in src)
            {
                long key = ((long)(Mathf.FloorToInt(ob.x / 8f) +
                                   100000) << 32) |
                           (uint)(Mathf.FloorToInt(ob.y / 8f) +
                                  100000);
                List<Vector4> cell;
                if (!_obGrid.TryGetValue(key, out cell))
                {
                    cell = new List<Vector4>();
                    _obGrid[key] = cell;
                }
                cell.Add(ob);
            }
        }

        private void UpdatePedestrian(Pedestrian ped, float dt,
                                      Vector3 playerPos)
        {
            if (ped.Road == null) return;

            // Longe do jogador: renasce perto dele (como o tráfego).
            if (DistXZ(ped.Root.transform.position, playerPos) >
                PedRespawnDist)
            {
                PlacePedestrian(ped, playerPos, 80f, 330f);
                return;
            }

            ped.StateTimer -= dt;
            if (ped.Waiting)
            {
                if (ped.StateTimer <= 0f)
                {
                    ped.Waiting = false;
                    ped.StateTimer =
                        20f + (float)ped.Rng.NextDouble() * 35f;
                }
            }
            else if (ped.TurnTimer <= 0f && ped.StateTimer <= 0f)
            {
                // Pausa ocasional: ponto, conversa, celular, vitrine.
                ped.Waiting = true;
                ped.WaitKind = PickWaitKind(ped);
                ped.StateTimer = 3f + (float)ped.Rng.NextDouble() * 7f;
            }

            // Chuva (22/12): abre o guarda-chuva de quem tem; quem
            // nao tem apressa o passo p/ sair da chuva.
            bool raining = Bootstrap.Instance != null &&
                           Bootstrap.Instance.IsRaining;
            if (ped.Umbrella != null &&
                ped.Umbrella.activeSelf != raining)
                ped.Umbrella.SetActive(raining);
            float effSpeed = ped.Speed *
                (raining && ped.Umbrella == null ? 1.30f : 1f);

            Vector3 segDir;
            bool moving = !ped.Waiting && ped.TurnTimer <= 0f;
            if (moving)
            {
                ped.S += ped.DirSign * effSpeed * dt;
                if (ped.S >= ped.Length - 2f || ped.S <= 2f)
                {
                    ped.S = Mathf.Clamp(ped.S, 2f,
                                        Mathf.Max(2f, ped.Length - 2f));
                    ped.DirSign = -ped.DirSign;
                    ped.TurnTimer = 0.55f; // meia-volta no fim da rua
                    moving = false;
                }
            }
            if (ped.TurnTimer > 0f) ped.TurnTimer -= dt;

            Vector3 pos = PedPosition(ped, out segDir);

            // Direção alvo: andando = sentido da rua; esperando =
            // de frente para a rua (ponto de ônibus).
            Vector3 faceDir;
            if (ped.Waiting)
            {
                Vector3 right = new Vector3(segDir.z, 0f, -segDir.x);
                if (ped.WaitKind == 1)
                    // Conversa: de lado na calcada, gesticulando
                    faceDir = segDir * (ped.Phase > 3.14f ? 1f : -1f);
                else if (ped.WaitKind == 3)
                    // Vitrine: de frente para a casa/loja
                    faceDir = right * ped.SideSign;
                else
                    // Ponto/celular: de frente para a rua
                    faceDir = right * -ped.SideSign;
            }
            else
            {
                faceDir = segDir * ped.DirSign;
            }
            ped.TargetRot = Quaternion.LookRotation(faceDir, Vector3.up);
            ped.Root.transform.rotation = Quaternion.Slerp(
                ped.Root.transform.rotation, ped.TargetRot,
                Mathf.Clamp01(dt * 5f));

            // Desvio lateral (22/12): obstaculo da calcada
            // (engradado/freezer/cavalete/bagunca/moto), outro
            // pedestre ou o Joao na frente -> sai de lado em vez
            // de atravessar. Suavizado, volta sozinho depois.
            {
                Vector3 walkDir = segDir * ped.DirSign;
                Vector3 walkRight = new Vector3(walkDir.z, 0f,
                                                -walkDir.x);
                float desiredDodge = 0f;
                EnsureObstacleGrid();
                int ocx = Mathf.FloorToInt(pos.x / 8f);
                int ocz = Mathf.FloorToInt(pos.z / 8f);
                for (int gx = ocx - 1; gx <= ocx + 1; gx++)
                for (int gz = ocz - 1; gz <= ocz + 1; gz++)
                {
                    List<Vector4> cell;
                    if (!_obGrid.TryGetValue(
                            ((long)(gx + 100000) << 32) |
                            (uint)(gz + 100000), out cell))
                        continue;
                    foreach (Vector4 ob in cell)
                    {
                        // ob = (x do mundo, z do mundo, raio, -)
                        float dx = ob.x - pos.x, dz = ob.y - pos.z;
                        if (dx * dx + dz * dz > 9f) continue;
                        Vector3 diff = new Vector3(dx, 0f, dz);
                        float ahead = Vector3.Dot(diff, walkDir);
                        if (ahead < -0.3f || ahead > 2.2f) continue;
                        float side = Vector3.Dot(diff, walkRight);
                        float reach = ob.z + 0.30f;
                        if (Mathf.Abs(side) < reach)
                        {
                            float push = (reach - Mathf.Abs(side)) *
                                (side >= 0f ? -1f : 1f);
                            if (Mathf.Abs(push) >
                                Mathf.Abs(desiredDodge))
                                desiredDodge = push;
                        }
                    }
                }
                foreach (Pedestrian other in _peds)
                {
                    if (other == ped || other.Root == null) continue;
                    Vector3 diff = other.Root.transform.position - pos;
                    diff.y = 0f;
                    if (diff.sqrMagnitude > 4f) continue;
                    float ahead = Vector3.Dot(diff, walkDir);
                    if (ahead < 0f || ahead > 1.6f) continue;
                    float side = Vector3.Dot(diff, walkRight);
                    if (Mathf.Abs(side) < 0.55f)
                    {
                        float push = (0.55f - Mathf.Abs(side)) *
                            (side >= 0f ? -1f : 1f);
                        if (Mathf.Abs(push) > Mathf.Abs(desiredDodge))
                            desiredDodge = push;
                    }
                }
                if (!DriveSystem.IsDriving)
                {
                    Vector3 diff = playerPos - pos;
                    diff.y = 0f;
                    if (diff.sqrMagnitude < 4f)
                    {
                        float ahead = Vector3.Dot(diff, walkDir);
                        float side = Vector3.Dot(diff, walkRight);
                        if (ahead > 0f && ahead < 1.6f &&
                            Mathf.Abs(side) < 0.55f)
                        {
                            float push = (0.55f - Mathf.Abs(side)) *
                                (side >= 0f ? -1f : 1f);
                            if (Mathf.Abs(push) >
                                Mathf.Abs(desiredDodge))
                                desiredDodge = push;
                        }
                    }
                }
                desiredDodge = Mathf.Clamp(desiredDodge, -0.65f, 0.65f);
                ped.Dodge = Mathf.MoveTowards(ped.Dodge,
                                              desiredDodge, dt * 1.1f);
                pos += walkRight * ped.Dodge;
            }

            // Passada: amplitude sobe/desce suave ao andar/parar.
            float ampTarget = moving ? 1f : 0f;
            ped.SwingAmp = Mathf.MoveTowards(ped.SwingAmp, ampTarget,
                                             dt * 2.2f);
            if (moving)
                ped.Phase += dt * effSpeed * 4.4f; // ~passo de 1,4 m
            float swing = Mathf.Sin(ped.Phase) * ped.SwingAmp;
            // 22/12: 27 graus fazia o pe varrer 0,89 m p/ passo de
            // 0,71 m (deslizava 25%); 21 graus casa com o passo.
            float legAngle = swing * 21f;
            ped.LegL.localRotation = Quaternion.Euler(legAngle, 0f, 0f);
            ped.LegR.localRotation = Quaternion.Euler(-legAngle, 0f, 0f);
            if (ped.ArmL != null)
            {
                float armAngle = swing * 17f;
                if (ped.Waiting && ped.WaitKind == 2)
                {
                    // Celular: braco direito levantado na frente
                    ped.ArmL.localRotation =
                        Quaternion.Euler(-6f, 0f, 4f);
                    ped.ArmR.localRotation =
                        Quaternion.Euler(-52f, 0f, -10f);
                }
                else if (ped.Waiting && ped.WaitKind == 1)
                {
                    // Conversa: gesto com as maos
                    float gesture =
                        Mathf.Sin(_time * 2.6f + ped.Phase) * 14f;
                    ped.ArmL.localRotation =
                        Quaternion.Euler(-24f + gesture, 0f, 8f);
                    ped.ArmR.localRotation =
                        Quaternion.Euler(-24f - gesture, 0f, -8f);
                }
                else
                {
                    ped.ArmL.localRotation =
                        Quaternion.Euler(-armAngle, 0f, 4f);
                    ped.ArmR.localRotation =
                        Quaternion.Euler(armAngle, 0f, -4f);
                }
            }

            // Corpo: sobe e desce a cada passo, gira e balança leve.
            float bob = Mathf.Abs(Mathf.Sin(ped.Phase)) * 0.045f *
                        ped.SwingAmp;
            float idleSway = ped.Waiting
                ? Mathf.Sin(_time * 0.8f + ped.Phase) * 1.2f : 0f;
            ped.Body.localPosition = new Vector3(0f, bob, 0f);
            float phonePitch = ped.Waiting && ped.WaitKind == 2
                ? 13f : 0f; // cabeca baixa no celular
            ped.Body.localRotation = Quaternion.Euler(
                ped.SwingAmp * 3.5f + phonePitch, // inclinacao
                swing * 4.5f,                      // ombros giram
                swing * 3.0f + idleSway);          // balanço lateral

            // Altura segue o relevo sem tranco.
            Vector3 current = ped.Root.transform.position;
            pos.y = Mathf.Lerp(current.y, pos.y, Mathf.Clamp01(dt * 8f));
            ped.Root.transform.position = pos;
        }

        private static float DistXZ(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
