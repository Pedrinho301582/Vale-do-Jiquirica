using System;
using System.Collections.Generic;
using UnityEngine;

namespace GemeoDigital
{
    /// <summary>
    /// Vida nas margens das rodovias (25/12/2026, passada Unity):
    /// pontos de ônibus intermunicipal com abrigo, banco e placa
    /// genérica (pictograma próprio, sem marca nem empresa), gente
    /// esperando (em pé, sentada, com mala/sacola/mochila, olhando
    /// para a estrada) e gente andando no acostamento de frente
    /// para o tráfego, como na vida real.
    ///
    /// Os pontos nascem do traçado real das rodovias pavimentadas
    /// de ligação (BR-420, BA-026, BA-120, BA-046, BA-540): a cada
    /// ~2,6 km fora do miolo das cidades, um ponto de cada lado,
    /// desencontrados ~35 m (um para cada sentido), recuados do
    /// acostamento com piso de concreto. A posição exata é
    /// preenchimento provisório do estilo rural — o OSM não mapeia
    /// cada ponto — e nenhuma distância/nome é inventado na placa.
    ///
    /// Custo no Moto G60: abrigos são mesh combinada em células de
    /// 500 m (culling); as pessoas são um pool limitado por
    /// qualidade (Leve 10, Normal 20, Alta 30), 2 renderers cada,
    /// só desenhadas a menos de 420 m e só animadas perto do
    /// jogador. Quem fica longe é reaproveitado num ponto próximo
    /// (mesmo truque do tráfego/pedestre urbano), sem criar objeto
    /// novo durante a viagem.
    /// </summary>
    public class VidaMargens : MonoBehaviour
    {
        private const float StopSpacing = 2600f;
        private const float StopMinCityDist = 2800f;
        private const float StopMinSeparation = 1700f;
        private const float VisibleDist = 420f;
        private const float AssignRadius = 1100f;

        public class BusStop
        {
            public Vector3 Position;   // centro do abrigo, no chão
            public Vector3 RoadDir;    // sentido do traçado (XZ)
            public Vector3 ToRoad;     // do abrigo para a pista (XZ)
            public string Ref;
            public int WaitingCount;   // 0..4, determinístico
            public int Seed;
        }

        private class Person
        {
            public GameObject Root;
            public Transform Body;
            public Transform Legs;
            public GameObject Umbrella;
            public BusStop Stop;       // null = andando no acostamento
            public int Slot;
            public bool Sitting;
            public float Phase;
            public float YawBase;
            public float ScanTimer;
            public float ScanYaw;
            // andando no acostamento
            public ValeWorld.HighwayRoad Road;
            public float S;
            public int Dir;            // sentido da caminhada
            public float Speed;
        }

        private Bootstrap _boot;
        private bool _ready;
        private GameObject _root;
        private float _time;
        private float _assignTimer;
        private readonly List<BusStop> _stops = new List<BusStop>();
        private readonly List<Person> _people = new List<Person>();
        private readonly List<Mesh> _ownedMeshes = new List<Mesh>();

        public int StopCount { get { return _stops.Count; } }
        public int PeopleCount { get { return _people.Count; } }
        public List<BusStop> Stops { get { return _stops; } }

        private int PoolCap
        {
            get
            {
                if (_boot == null) return 20;
                return _boot.Quality == QualityLevel.Leve ? 10
                    : _boot.Quality == QualityLevel.Alta ? 30 : 20;
            }
        }

        public void Init(Bootstrap boot)
        {
            _boot = boot;
            Rebuild();
        }

        /// <summary>Troca de qualidade: reconstrói pool/abrigos nos
        /// novos tetos, sem mover jogador/ônibus.</summary>
        public void RefreshQuality()
        {
            if (_boot != null) Rebuild();
        }

        private void Rebuild()
        {
            if (_root != null) Destroy(_root);
            foreach (Mesh mesh in _ownedMeshes)
                if (mesh != null) Destroy(mesh);
            _ownedMeshes.Clear();
            _stops.Clear();
            _people.Clear();
            _ready = ValeWorld.HasData;
            if (!_ready) return;

            _root = new GameObject("VidaNasMargens");
            _root.transform.SetParent(transform, false);
            BuildStops();
            BuildShelters();
            BuildPeople();
            AssignPeople(FocusPosition(), true);
            Debug.Log(string.Format(
                "[GemeoDigital] Vida nas margens: {0} pontos de " +
                "ônibus intermunicipal, pool de {1} pessoas " +
                "esperando/andando no acostamento ({2}).",
                _stops.Count, _people.Count,
                _boot != null ? _boot.QualityName : "?"));
        }

        private Vector3 FocusPosition()
        {
            if (DriveSystem.IsDriving) return DriveSystem.BusPosition;
            if (_boot != null && _boot.Player != null)
                return _boot.Player.transform.position;
            return Vector3.zero;
        }

        // ---------- pontos a partir do traçado real ----------

        private static bool IsIntercityRef(string r)
        {
            return r == "BR-420" || r == "BA-026" || r == "BA-120" ||
                   r == "BA-046" || r == "BA-540";
        }

        private static float HashFrac(float x, float z, int salt)
        {
            unchecked
            {
                uint h = (uint)Mathf.RoundToInt(x) * 374761393u
                       + (uint)Mathf.RoundToInt(z) * 668265263u
                       + (uint)salt * 3266489917u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h >> 8) & 0xffffffu) / 16777216f;
            }
        }

        private void BuildStops()
        {
            var accum = new Dictionary<string, float>();
            foreach (ValeWorld.HighwayRoad road in ValeWorld.Roads)
            {
                if (!road.Paved || !IsIntercityRef(road.Ref)) continue;
                float acc;
                accum.TryGetValue(road.Ref, out acc);
                for (int i = 0; i < road.Points.Count - 1; i++)
                {
                    Vector3 a = road.Points[i];
                    float seg = road.Cum[i + 1] - road.Cum[i];
                    acc += seg;
                    if (acc < StopSpacing) continue;
                    int ci;
                    if (ValeWorld.DistToNearestCity(a.x, a.z, out ci) <
                        StopMinCityDist)
                        continue; // miolo: ponto urbano já existe
                    // Não nasce em rampa forte nem colado em outro.
                    Vector3 ahead;
                    Vector3 dirAhead;
                    ValeWorld.PointAt(road,
                        Mathf.Min(road.Length, road.Cum[i] + 40f),
                        out ahead, out dirAhead);
                    if (Mathf.Abs(ahead.y - a.y) > 3.2f) continue;
                    bool tooClose = false;
                    foreach (BusStop other in _stops)
                    {
                        float dx = other.Position.x - a.x;
                        float dz = other.Position.z - a.z;
                        if (dx * dx + dz * dz <
                            StopMinSeparation * StopMinSeparation)
                        { tooClose = true; break; }
                    }
                    if (tooClose) continue;
                    acc = 0f;
                    // Um ponto de cada lado, desencontrados: quem
                    // espera de um lado pega o ônibus de um sentido.
                    AddStop(road, road.Cum[i], 1);
                    AddStop(road, road.Cum[i] + 35f, -1);
                }
                accum[road.Ref] = acc;
            }
        }

        private void AddStop(ValeWorld.HighwayRoad road, float s,
                             int sideSign)
        {
            if (s < 0f || s > road.Length) return;
            Vector3 pos, dir;
            ValeWorld.PointAt(road, s, out pos, out dir);
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return;
            dir.Normalize();
            Vector3 side = new Vector3(dir.z, 0f, -dir.x);
            // Recuo: pista + acostamento (1,6 m) + piso do ponto.
            float off = road.HalfWidth + 3.4f;
            Vector3 center = pos + side * (sideSign * off);
            // Não põe abrigo em cima de outra pista/entroncamento.
            float dist, profileH;
            ValeWorld.HighwayRoad nearRoad;
            if (ValeWorld.NearestProfile(center.x, center.z,
                    road.HalfWidth + 1.2f, out dist, out profileH,
                    out nearRoad) && nearRoad != road)
                return;
            center.y = TerrainHeight.Sample(center.x, center.z);
            float f = HashFrac(center.x, center.z, 21);
            int waiting = f < 0.18f ? 0
                        : f < 0.48f ? 1
                        : f < 0.76f ? 2
                        : f < 0.92f ? 3 : 4;
            _stops.Add(new BusStop
            {
                Position = center,
                RoadDir = dir,
                ToRoad = -side * sideSign,
                Ref = road.Ref,
                WaitingCount = waiting,
                Seed = Mathf.RoundToInt(center.x) * 31 +
                       Mathf.RoundToInt(center.z),
            });
        }

        // ---------- abrigo/banco/placa (mesh combinada) ----------

        private void BuildShelters()
        {
            var plain = new MeshBuilder { CellSize = 500f };
            var concrete = new MeshBuilder
            { CellSize = 500f, UvScale = 0.30f };
            foreach (BusStop stop in _stops)
                BuildShelter(plain, concrete, stop);
            concrete.BuildInto(_root.transform, "PisosPontos",
                               MaterialFactory.Concrete, false, true);
            plain.BuildInto(_root.transform, "AbrigosPontos",
                            MaterialFactory.Plain, true, true);
        }

        private static void BuildShelter(MeshBuilder b,
                                         MeshBuilder concrete,
                                         BusStop stop)
        {
            Vector3 toRoad = stop.ToRoad;
            Vector3 along = stop.RoadDir;
            Vector3 c = stop.Position;
            Color post = new Color(0.20f, 0.42f, 0.38f);
            Color roofCol = new Color(0.16f, 0.50f, 0.46f);
            Color benchCol = new Color(0.55f, 0.38f, 0.24f);
            Color signBlue = new Color(0.08f, 0.30f, 0.72f);
            Color white = new Color(0.95f, 0.95f, 0.93f);
            float ground = c.y;

            // Piso de concreto do ponto (4,6 x 2,2 m), levemente
            // acima do acostamento de terra/cascalho.
            concrete.AddOrientedBox(
                new Vector3(c.x, ground - 0.06f, c.z),
                along, toRoad, new Vector3(4.6f, 0.14f, 2.3f),
                new Color(0.82f, 0.80f, 0.76f),
                new Color(0.86f, 0.84f, 0.80f));

            // Quatro postes + cobertura levemente inclinada para
            // trás (água cai longe de quem espera).
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 p = c + along * (sx * 1.85f) +
                                toRoad * (sz * 0.78f);
                    p.y = ground + 0.05f;
                    b.AddCylinder(p, 0.055f, 2.42f, 7, post, 0.05f);
                }
            Vector3 roofC = c - toRoad * 0.10f;
            roofC.y = ground + 2.52f;
            b.AddOrientedBox(roofC, along, toRoad,
                new Vector3(4.4f, 0.09f, 2.15f), roofCol,
                roofCol * 1.12f);
            // Testeira da cobertura
            Vector3 fascia = c + toRoad * 0.98f;
            fascia.y = ground + 2.38f;
            b.AddOrientedBox(fascia, along, toRoad,
                new Vector3(4.4f, 0.30f, 0.06f), roofCol * 0.92f,
                roofCol * 0.92f);

            // Banco de madeira com pés de concreto, encostado atrás.
            Vector3 bench = c - toRoad * 0.55f;
            bench.y = ground + 0.44f;
            b.AddOrientedBox(bench, along, toRoad,
                new Vector3(3.1f, 0.09f, 0.46f), benchCol,
                benchCol * 1.10f);
            Vector3 back = c - toRoad * 0.82f;
            back.y = ground + 0.78f;
            b.AddOrientedBox(back, along, toRoad,
                new Vector3(3.1f, 0.42f, 0.07f), benchCol * 0.94f,
                benchCol * 0.94f);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Vector3 leg = c + along * (sx * 1.35f) -
                              toRoad * 0.55f;
                leg.y = ground + 0.04f;
                concrete.AddOrientedBox(leg, along, toRoad,
                    new Vector3(0.24f, 0.42f, 0.42f),
                    new Color(0.80f, 0.78f, 0.74f),
                    new Color(0.80f, 0.78f, 0.74f));
            }

            // Placa do ponto na beira do acostamento: poste, placa
            // azul e pictograma de ônibus próprio (caixa branca,
            // janelas e rodas) — sem nome de empresa/marca.
            Vector3 signBase = c + along * 2.55f + toRoad * 1.05f;
            signBase.y = TerrainHeight.Sample(signBase.x, signBase.z);
            b.AddCylinder(signBase, 0.045f, 2.55f, 7,
                          new Color(0.55f, 0.56f, 0.57f), 0.04f);
            Vector3 plate = signBase + Vector3.up * 2.02f;
            b.AddOrientedBox(plate, along, toRoad,
                new Vector3(0.78f, 0.78f, 0.05f), signBlue, signBlue);
            // Pictograma nos dois lados da placa
            for (int face = -1; face <= 1; face += 2)
            {
                Vector3 f = plate + toRoad * (face * 0.035f);
                Vector3 busBody = f + Vector3.up * 0.02f;
                b.AddOrientedBox(busBody, along, toRoad,
                    new Vector3(0.52f, 0.34f, 0.02f), white, white);
                Vector3 win = f + Vector3.up * 0.10f;
                b.AddOrientedBox(win, along, toRoad,
                    new Vector3(0.44f, 0.13f, 0.025f), signBlue,
                    signBlue);
                for (int wx = -1; wx <= 1; wx += 2)
                {
                    Vector3 wheel = f + along * (wx * 0.16f) -
                                    Vector3.up * 0.20f;
                    b.AddDisc(wheel, along, Vector3.up, 0.055f, 8, white);
                }
            }

            // Lixeira e um arbusto ao lado em parte dos pontos.
            if (HashFrac(c.x, c.z, 22) < 0.65f)
            {
                Vector3 bin = c - along * 2.35f + toRoad * 0.75f;
                bin.y = ground + 0.04f;
                b.AddCylinder(bin, 0.24f, 0.62f, 9,
                              new Color(0.16f, 0.44f, 0.30f), 0.22f);
                b.AddCylinder(bin + Vector3.up * 0.62f, 0.26f, 0.06f,
                              9, new Color(0.12f, 0.34f, 0.23f));
            }
            if (HashFrac(c.x, c.z, 23) < 0.55f)
            {
                Vector3 bush = c - along * 2.9f - toRoad * 0.6f;
                bush.y = TerrainHeight.Sample(bush.x, bush.z) + 0.55f;
                b.AddSphereScaled(bush,
                    new Vector3(0.85f, 0.62f, 0.85f), 7, 5,
                    new Color(0.22f, 0.52f, 0.22f));
            }
        }

        // ---------- pessoas (pool) ----------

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
        };
        private static readonly Color[] PantsColors =
        {
            new Color(0.18f, 0.25f, 0.50f), new Color(0.25f, 0.25f, 0.28f),
            new Color(0.45f, 0.38f, 0.30f), new Color(0.15f, 0.15f, 0.18f),
            new Color(0.60f, 0.55f, 0.45f), new Color(0.35f, 0.45f, 0.60f),
        };

        private void BuildPeople()
        {
            int cap = PoolCap;
            for (int i = 0; i < cap; i++)
                _people.Add(CreatePerson(i));
        }

        private Person CreatePerson(int index)
        {
            var rng = new System.Random(20261225 + index * 977);
            Color skin = SkinTones[rng.Next(SkinTones.Length)];
            Color shirt = ShirtColors[rng.Next(ShirtColors.Length)];
            Color pants = PantsColors[rng.Next(PantsColors.Length)];
            Color accent = ShirtColors[rng.Next(ShirtColors.Length)];
            bool skirt = rng.NextDouble() < 0.30;
            bool hat = rng.NextDouble() < 0.30;
            bool backpack = rng.NextDouble() < 0.30;
            bool bag = rng.NextDouble() < 0.35;
            bool suitcase = !bag && rng.NextDouble() < 0.30;
            bool phone = rng.NextDouble() < 0.35;
            bool castShadow = _boot == null ||
                              _boot.Quality != QualityLevel.Leve;

            var root = new GameObject("PessoaMargem");
            root.transform.SetParent(_root.transform, false);
            float scale = 0.92f + (float)rng.NextDouble() * 0.10f;
            root.transform.localScale =
                new Vector3(scale, scale, scale);

            // Corpo: tronco/cabeça/braços em pose de espera.
            // A origem do corpo fica no quadril (0,98 m em pé);
            // sentado, o corpo desce para o banco e as pernas
            // dobram (mesh de pernas trocada na atribuição).
            var bodyGo = new GameObject("Corpo");
            bodyGo.transform.SetParent(root.transform, false);
            var b = new MeshBuilder();
            if (skirt)
                b.AddCone(new Vector3(0f, -0.42f, 0f), 0.31f, 0.52f,
                          10, pants);
            else
                b.AddBox(new Vector3(0f, -0.03f, 0f),
                         new Vector3(0.34f, 0.24f, 0.23f), pants);
            b.AddTaperedBox(new Vector3(0f, 0.04f, 0f),
                            new Vector2(0.35f, 0.23f),
                            new Vector3(0f, 0.50f, 0f),
                            new Vector2(0.43f, 0.26f), shirt);
            b.AddCylinder(new Vector3(0f, 0.48f, 0f), 0.055f, 0.12f,
                          7, skin);
            b.AddSphere(new Vector3(0f, 0.68f, 0f), 0.135f, 10, 7,
                        skin);
            b.AddBox(new Vector3(0f, 0.65f, 0.135f),
                     new Vector3(0.045f, 0.06f, 0.04f), skin * 0.92f);
            if (hat)
            {
                b.AddDisc(new Vector3(0f, 0.765f, 0f), Vector3.right,
                          Vector3.forward, 0.21f, 12, accent);
                b.AddCylinder(new Vector3(0f, 0.75f, 0f), 0.135f,
                              0.11f, 10, accent, 0.12f);
            }
            else
            {
                b.AddSphereScaled(new Vector3(0f, 0.725f, -0.02f),
                    new Vector3(0.143f, 0.126f, 0.143f), 10, 6,
                    new Color(0.12f, 0.09f, 0.07f));
            }
            if (backpack)
                b.AddBox(new Vector3(0f, 0.29f, -0.20f),
                         new Vector3(0.34f, 0.44f, 0.17f), accent);
            // Braços: celular com as duas mãos, ou um segurando
            // sacola e o outro solto.
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 shoulder = new Vector3(s * 0.245f, 0.46f, 0f);
                Vector3 elbow, hand;
                if (phone)
                {
                    elbow = new Vector3(s * 0.30f, 0.20f, 0.10f);
                    hand = new Vector3(s * 0.09f, 0.16f, 0.30f);
                }
                else
                {
                    elbow = new Vector3(s * 0.31f, 0.18f, 0.03f);
                    hand = new Vector3(s * 0.29f, -0.08f, 0.10f);
                }
                b.AddBeam(shoulder, elbow, 0.058f, shirt, 6);
                b.AddBeam(elbow, hand, 0.045f, skin, 6);
                b.AddSphere(hand, 0.05f, 7, 5, skin);
            }
            if (phone)
                b.AddBox(new Vector3(0f, 0.20f, 0.32f),
                         new Vector3(0.09f, 0.17f, 0.02f),
                         new Color(0.08f, 0.08f, 0.10f));
            if (bag)
            {
                b.AddBox(new Vector3(0.34f, -0.34f, 0.10f),
                         new Vector3(0.16f, 0.42f, 0.30f), accent);
                b.AddBeam(new Vector3(0.29f, -0.08f, 0.10f),
                          new Vector3(0.34f, -0.14f, 0.10f), 0.018f,
                          accent * 0.8f, 5);
            }
            if (suitcase)
            {
                // Mala no chão ao lado, com alça (genérica).
                b.AddBox(new Vector3(-0.42f, -0.68f, 0.05f),
                         new Vector3(0.24f, 0.58f, 0.42f), accent);
                b.AddBeam(new Vector3(-0.42f, -0.38f, 0.05f),
                          new Vector3(-0.30f, -0.10f, 0.08f), 0.02f,
                          new Color(0.15f, 0.15f, 0.17f), 5);
            }
            AddPart(bodyGo, b, castShadow);

            // Pernas em pé (mesh própria; sentado troca a pose
            // girando o conjunto e descendo o corpo — ver
            // PlaceAtStop: pernas para a frente do banco).
            var legsGo = new GameObject("Pernas");
            legsGo.transform.SetParent(root.transform, false);
            var lb = new MeshBuilder();
            Color shoe = rng.NextDouble() < 0.5
                ? new Color(0.92f, 0.92f, 0.90f)
                : new Color(0.16f, 0.14f, 0.13f);
            for (int s = -1; s <= 1; s += 2)
            {
                Color legColor = skirt ? skin : pants;
                float thick = skirt ? 0.11f : 0.155f;
                lb.AddTaperedBox(
                    new Vector3(s * 0.10f, 0.10f, 0f),
                    new Vector2(thick * 0.85f, thick),
                    new Vector3(s * 0.10f, 0.94f, 0f),
                    new Vector2(thick, thick * 1.15f), legColor);
                lb.AddBox(new Vector3(s * 0.10f, 0.045f, 0.045f),
                          new Vector3(0.13f, 0.09f, 0.27f), shoe);
            }
            AddPart(legsGo, lb, castShadow);

            var person = new Person
            {
                Root = root,
                Body = bodyGo.transform,
                Legs = legsGo.transform,
                Phase = (float)rng.NextDouble() * Mathf.PI * 2f,
                Speed = 0.9f + (float)rng.NextDouble() * 0.6f,
                ScanTimer = (float)rng.NextDouble() * 4f,
            };
            // Guarda-chuva de parte do pool (abre na chuva).
            if (rng.NextDouble() < 0.55)
            {
                var umbGo = new GameObject("GuardaChuva");
                umbGo.transform.SetParent(bodyGo.transform, false);
                umbGo.transform.localRotation =
                    Quaternion.Euler(7f, 0f, -5f);
                var ub = new MeshBuilder();
                ub.AddCone(new Vector3(0f, 1.02f, 0f), 0.54f, 0.20f,
                           10, accent);
                ub.AddBeam(new Vector3(0.16f, 0.05f, 0.06f),
                           new Vector3(0f, 1.18f, 0f), 0.014f,
                           new Color(0.15f, 0.15f, 0.17f), 5);
                AddPart(umbGo, ub, castShadow);
                umbGo.SetActive(false);
                person.Umbrella = umbGo;
            }
            root.SetActive(false);
            return person;
        }

        private void AddPart(GameObject go, MeshBuilder builder,
                             bool castShadow)
        {
            List<Mesh> meshes = builder.Finish();
            Mesh mesh = meshes.Count > 0 ? meshes[0] : new Mesh();
            _ownedMeshes.Add(mesh);
            for (int i = 1; i < meshes.Count; i++)
                _ownedMeshes.Add(meshes[i]);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = MaterialFactory.Plain;
            renderer.shadowCastingMode = castShadow
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
        }

        // ---------- atribuição perto do jogador ----------

        private void AssignPeople(Vector3 focus, bool force)
        {
            // Vagas: lugares de espera dos pontos próximos +
            // caminhantes no acostamento das rodovias próximas.
            var slots = new List<KeyValuePair<float, BusStop>>();
            foreach (BusStop stop in _stops)
            {
                if (stop.WaitingCount == 0) continue;
                float dx = stop.Position.x - focus.x;
                float dz = stop.Position.z - focus.z;
                float d2 = dx * dx + dz * dz;
                if (d2 > AssignRadius * AssignRadius) continue;
                slots.Add(new KeyValuePair<float, BusStop>(d2, stop));
            }
            slots.Sort(delegate (KeyValuePair<float, BusStop> x,
                                 KeyValuePair<float, BusStop> y)
            { return x.Key.CompareTo(y.Key); });

            // Quem ja esta num ponto proximo fica (nao some da
            // vista quando a ordem das vagas muda ao viajar).
            var occupied = new HashSet<string>();
            var free = new List<Person>();
            foreach (Person p in _people)
            {
                bool keep = false;
                if (!force && p.Stop != null &&
                    p.Slot < p.Stop.WaitingCount)
                {
                    foreach (KeyValuePair<float, BusStop> entry in
                             slots)
                        if (entry.Value == p.Stop)
                        { keep = true; break; }
                }
                if (keep)
                    occupied.Add(p.Stop.Seed + ":" + p.Slot);
                else
                    free.Add(p);
            }
            int freeIdx = 0;
            foreach (KeyValuePair<float, BusStop> entry in slots)
            {
                BusStop stop = entry.Value;
                for (int slot = 0; slot < stop.WaitingCount &&
                                   freeIdx < free.Count; slot++)
                {
                    if (occupied.Contains(stop.Seed + ":" + slot))
                        continue;
                    PlaceAtStop(free[freeIdx++], stop, slot);
                }
                if (freeIdx >= free.Count) break;
            }
            // Restante do pool: andando no acostamento perto do
            // jogador (ou escondido dentro da cidade).
            int ci;
            float distCity = ValeWorld.DistToNearestCity(
                focus.x, focus.z, out ci);
            for (int idx = freeIdx; idx < free.Count; idx++)
            {
                Person p = free[idx];
                if (distCity < 2600f)
                {
                    p.Stop = null;
                    p.Road = null;
                    p.Root.SetActive(false);
                    continue;
                }
                if (!force && p.Road != null && p.Stop == null &&
                    DistXZ(p.Root.transform.position, focus) < 700f)
                    continue;
                PlaceWalker(p, focus, idx);
            }
        }

        private void PlaceAtStop(Person p, BusStop stop, int slot)
        {
            p.Stop = stop;
            p.Road = null;
            p.Slot = slot;
            // Sentado no banco: vagas 0-1 sentam (se houver mais
            // gente, o resto espera em pé na beira do piso).
            p.Sitting = slot < 2 &&
                        HashFrac(stop.Position.x, stop.Position.z,
                                 30 + slot) < 0.75f;
            float alongOff = -1.15f + slot * 0.78f;
            Vector3 pos;
            if (p.Sitting)
            {
                pos = stop.Position + stop.RoadDir * alongOff -
                      stop.ToRoad * 0.55f;
                pos.y = stop.Position.y + 0.08f;
                // Pernas esticadas do banco ate o chao: conjunto
                // inclinado, pe na frente e quadril no banco
                // (mesh unica, sem joelho articulado).
                p.Legs.localPosition = new Vector3(0f, 0.02f, 0.42f);
                p.Legs.localScale = new Vector3(1f, 0.68f, 1f);
                p.Legs.localRotation = Quaternion.Euler(-41f, 0f, 0f);
                p.Body.localPosition = new Vector3(0f, 0.56f, -0.05f);
            }
            else
            {
                pos = stop.Position + stop.RoadDir * alongOff +
                      stop.ToRoad * 0.55f;
                pos.y = stop.Position.y + 0.08f;
                p.Legs.localPosition = Vector3.zero;
                p.Legs.localScale = new Vector3(1f, 1f, 1f);
                p.Legs.localRotation = Quaternion.Euler(0f, 0f, 0f);
                p.Body.localPosition = new Vector3(0f, 0.98f, 0f);
            }
            p.Root.transform.position = pos;
            // Olha para a pista, levemente para o lado de onde o
            // ônibus vem (sentido contrário ao do seu lado).
            Vector3 face = (stop.ToRoad - stop.RoadDir * 0.45f)
                .normalized;
            p.YawBase = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg;
            p.Root.transform.rotation =
                Quaternion.Euler(0f, p.YawBase, 0f);
            p.Root.SetActive(true);
        }

        private void PlaceWalker(Person p, Vector3 focus, int index)
        {
            // Rodovia intermunicipal mais perto do jogador.
            ValeWorld.HighwayRoad best = null;
            float bestS = 0f;
            float bestDist = float.MaxValue;
            foreach (ValeWorld.HighwayRoad road in ValeWorld.Roads)
            {
                if (!road.Paved || !IsIntercityRef(road.Ref)) continue;
                for (int i = 0; i < road.Points.Count; i += 3)
                {
                    Vector3 q = road.Points[i];
                    float dx = q.x - focus.x;
                    float dz = q.z - focus.z;
                    float d2 = dx * dx + dz * dz;
                    if (d2 < bestDist)
                    {
                        bestDist = d2;
                        best = road;
                        bestS = road.Cum[i];
                    }
                }
            }
            if (best == null || bestDist > 900f * 900f)
            {
                p.Stop = null;
                p.Road = null;
                p.Root.SetActive(false);
                return;
            }
            p.Stop = null;
            p.Road = best;
            p.Sitting = false;
            p.Dir = (index % 2 == 0) ? 1 : -1;
            // Nasce 120-380 m à frente/atrás, fora da vista direta.
            float offset = 140f + (index % 5) * 55f;
            p.S = Mathf.Clamp(bestS + p.Dir * offset, 10f,
                              Mathf.Max(10f, best.Length - 10f));
            p.Legs.localPosition = Vector3.zero;
            p.Legs.localScale = new Vector3(1f, 1f, 1f);
            p.Legs.localRotation = Quaternion.Euler(0f, 0f, 0f);
            p.Body.localPosition = new Vector3(0f, 0.98f, 0f);
            SnapWalker(p);
            p.Root.SetActive(true);
        }

        private void SnapWalker(Person p)
        {
            Vector3 pos, dir;
            ValeWorld.PointAt(p.Road, p.S, out pos, out dir);
            dir.y = 0f;
            dir.Normalize();
            // Acostamento do lado esquerdo de quem anda: de frente
            // para o tráfego que vem, como manda a vida real.
            Vector3 walkDir = dir * p.Dir;
            Vector3 left = new Vector3(-walkDir.z, 0f, walkDir.x);
            Vector3 q = pos + left * (p.Road.HalfWidth + 0.85f);
            q.y = TerrainHeight.Sample(q.x, q.z) + 0.04f;
            p.Root.transform.position = q;
            p.YawBase = Mathf.Atan2(walkDir.x, walkDir.z) *
                        Mathf.Rad2Deg;
            p.Root.transform.rotation =
                Quaternion.Euler(0f, p.YawBase, 0f);
        }

        // ---------- animação ----------

        private void Update()
        {
            if (!_ready) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            _time += dt;
            Vector3 focus = FocusPosition();

            _assignTimer -= dt;
            if (_assignTimer <= 0f)
            {
                _assignTimer = 2.5f;
                AssignPeople(focus, false);
            }

            bool raining = _boot != null && _boot.IsRaining;
            foreach (Person p in _people)
            {
                if (p.Root == null) continue;
                float dist = DistXZ(p.Root.transform.position, focus);
                bool show = dist < VisibleDist &&
                            (p.Stop != null || p.Road != null);
                if (p.Root.activeSelf != show)
                    p.Root.SetActive(show);
                if (!show) continue;
                if (p.Umbrella != null &&
                    p.Umbrella.activeSelf != raining)
                    p.Umbrella.SetActive(raining);

                if (p.Road != null)
                {
                    // Caminhando: avança no acostamento, balança
                    // pernas/corpo; no fim do trecho faz a volta.
                    p.S += p.Dir * p.Speed * dt;
                    if (p.S <= 10f || p.S >= p.Road.Length - 10f)
                    {
                        p.S = Mathf.Clamp(p.S, 10f,
                            Mathf.Max(10f, p.Road.Length - 10f));
                        p.Dir = -p.Dir;
                    }
                    p.Phase += dt * p.Speed * 4.4f;
                    SnapWalker(p);
                    float swing = Mathf.Sin(p.Phase);
                    p.Legs.localRotation =
                        Quaternion.Euler(swing * 7f, 0f, 0f);
                    p.Body.localRotation = Quaternion.Euler(
                        3.5f, swing * 4.5f, swing * 3f);
                    Vector3 bp = p.Body.localPosition;
                    bp.y = 0.98f + Mathf.Abs(swing) * 0.04f;
                    p.Body.localPosition = bp;
                }
                else if (p.Stop != null)
                {
                    // Esperando: troca o peso de pé, olha para os
                    // lados procurando o ônibus, balança leve.
                    p.ScanTimer -= dt;
                    if (p.ScanTimer <= 0f)
                    {
                        p.ScanTimer = 2.5f +
                            HashFrac(p.Root.transform.position.x,
                                     _time, 40) * 4f;
                        p.ScanYaw = (HashFrac(_time,
                            p.Root.transform.position.z, 41) - 0.5f) *
                            55f;
                    }
                    float yaw = p.YawBase + p.ScanYaw *
                        (0.6f + 0.4f * Mathf.Sin(_time * 0.35f +
                                                  p.Phase));
                    p.Root.transform.rotation = Quaternion.Slerp(
                        p.Root.transform.rotation,
                        Quaternion.Euler(0f, yaw, 0f),
                        Mathf.Clamp01(dt * 1.8f));
                    float sway = Mathf.Sin(_time * 0.9f + p.Phase);
                    p.Body.localRotation = Quaternion.Euler(
                        p.Sitting ? 2f : 1f, sway * 2.5f, sway * 1.6f);
                    if (!p.Sitting)
                    {
                        Vector3 bp = p.Body.localPosition;
                        bp.y = 0.98f +
                            Mathf.Sin(_time * 1.7f + p.Phase) * 0.012f;
                        p.Body.localPosition = bp;
                    }
                }
            }
        }

        private static float DistXZ(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
