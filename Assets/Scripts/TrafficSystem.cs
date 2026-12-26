using System;
using System.Collections.Generic;
using UnityEngine;

namespace GemeoDigital
{
    /// <summary>
    /// Tráfego de verdade sobre a rede de ruas reais do OpenStreetMap:
    /// monta um grafo dos cruzamentos, os carros seguem pela mão direita,
    /// com velocidade conforme o tipo de via, e viram nos cruzamentos
    /// escolhendo uma rua conectada. Sem física pesada (só matemática),
    /// quantidade moderada e meshes compartilhadas = roda bem no celular.
    /// Inclui motos com piloto e o ônibus escolar amarelo da prefeitura
    /// (v0.4): ele prefere rotas que passam perto das escolas reais
    /// do OpenStreetMap (ou dos lugares nomeados/centro quando a
    /// cidade não tem escola no OSM — em Mutuípe entram as três
    /// escolas municipais injetadas pelo CityBuilder), para perto
    /// da escola por alguns segundos com a porta aberta e as luzes
    /// âmbar piscando, e depois continua a rota.
    /// v0.6: o ônibus urbano (letreiro de destino, porta dupla,
    /// catraca) circula SEMPRE, inclusive no modo Leve do celular
    /// (antes ele só entrava com CarCount >= 20 e no Leve, com 12,
    /// nenhum ônibus urbano aparecia). Ele é extra, fora da
    /// contagem de carros como o escolar. Segue uma rota de
    /// pontos simples (lugares nomeados da cidade, ou o centro),
    /// para ~5 s em cada ponto com a seta direita piscando e a
    /// porta dupla abrindo, sem luz âmbar (essa é só do escolar).
    /// 24/12: quatro silhuetas de micro-ônibus definidas pelo
    /// João (escolar grande amarelo + urbano arredondado,
    /// compacto e inclinado), modeladas pelo formato com nomes
    /// genéricos e emblema próprio, sem marca escrita. Na Alta
    /// os três urbanos circulam juntos; no Leve/Normal vão dois,
    /// girando a silhueta que fica de fora conforme a cidade.
    /// </summary>
    public class TrafficSystem : MonoBehaviour
    {
        private class Node
        {
            public Vector3 Position;
            public List<Edge> Edges = new List<Edge>();
        }

        private class Edge
        {
            public Node To;
            public string RoadType;
            public string RoadName;
            public float Length;
        }

        private class Agent
        {
            public GameObject Car;
            public Transform CarTransform; // cache (25/12/2026)
            public CarVisual Visual;
            public Node From;
            public Node To;
            public string RoadType;
            public float Speed;          // m/s atual
            public float CruiseSpeed;    // m/s desejada
            public float WheelSpin;
            public float Steer;
            public bool IsSchoolBus;
            public bool IsUrbanBus;
            public bool IsMotorcycle;
            public bool BrakeForTurn;
            public System.Random Rng;
            // Ônibus (escolar/urbano): parada atual e estado dela
            public int StopIndex;
            public bool StoppedAtStop;
            public float StopTimer;
            public float StopCooldown;
            public float DoorOpen01;
            // 22/12: medidas reais p/ folga de frenagem e desvio
            // de estacionado; PrevDistStop p/ parar no ponto mais
            // proximo da rota (antes parava ~53 m antes da escola).
            public float HalfLength;
            public float HalfWidth;
            public float LateralShift;
            public float PrevDistStop = float.MaxValue;
        }

        private class StopPoint
        {
            public Vector3 Position;
            public string Name;
        }

        private readonly Dictionary<long, Node> _nodes = new Dictionary<long, Node>();
        private readonly List<Node> _nodeList = new List<Node>();
        private readonly List<Agent> _agents = new List<Agent>();
        private Transform _player;
        private Vector3 _cityCenter;
        private bool _running;
        private float _cullTimer; // 23/12: culling de distancia
        // Grade dos estacionados (25/12/2026): antes cada um dos
        // ate 53 agentes varria todos os estacionados da cidade a
        // cada frame. Celula de 40 m, consulta 3x3 (alcance 30 m).
        private readonly Dictionary<long, List<ParkedCarInfo>>
            _parkedGrid = new Dictionary<long, List<ParkedCarInfo>>();
        private List<ParkedCarInfo> _parkedSource;
        private string _cityName = "Mutuípe";
        private readonly List<StopPoint> _schoolStops = new List<StopPoint>();
        private readonly List<StopPoint> _urbanStops = new List<StopPoint>();

        /// <summary>Carros comuns ativos (os ônibus escolar e urbano
        /// são extras, fora desta contagem).
        /// No celular (qualidade Leve) o Bootstrap reduz para 12.</summary>
        public int CarCount = 26;
        /// <summary>Ônibus urbanos circulando. 0 = automático pelo
        /// CarCount (2 no Leve/Normal, 3 na Alta, CarCount >= 30,
        /// um de cada silhueta urbana); valor positivo força a
        /// quantidade (máx. 3).</summary>
        public int UrbanBusCount = 0;
        public Vector3 SchoolBusPosition { get; private set; }
        public bool HasSchoolBus { get; private set; }
        public bool SchoolBusStopped { get; private set; }
        public string SchoolBusStopName { get; private set; }
        /// <summary>Sobe a cada parada do ônibus escolar (o celular
        /// usa para gerar a mensagem "ônibus parou na escola").</summary>
        public int SchoolBusStopCounter { get; private set; }
        public Vector3 UrbanBusPosition { get; private set; }
        public bool HasUrbanBus { get; private set; }
        public bool UrbanBusStopped { get; private set; }
        public string UrbanBusStopName { get; private set; }
        /// <summary>Sobe a cada parada do ônibus urbano num ponto
        /// (o celular pode avisar "ônibus parou no ponto").</summary>
        public int UrbanBusStopCounter { get; private set; }

        /// <summary>(Re)inicia o tráfego para a cidade recém-carregada.</summary>
        public void StartTraffic(List<RoadPath> roads, Vector3 cityCenter, Transform player)
        {
            StartTraffic(roads, cityCenter, player, null, null, 1);
        }

        /// <summary>Versão completa (v0.4): recebe os POIs e o nome da
        /// cidade para o ônibus escolar da prefeitura passar e parar
        /// perto das escolas. schoolBusCount: 1 no Leve/Normal, 2 na Alta.</summary>
        public void StartTraffic(List<RoadPath> roads, Vector3 cityCenter,
                                 Transform player, List<PoiInfo> pois,
                                 string cityName, int schoolBusCount)
        {
            StopTraffic();
            _player = player;
            _cityCenter = cityCenter;
            _cityName = string.IsNullOrEmpty(cityName) ? "Mutuípe" : cityName;
            BuildSchoolStops(pois, cityCenter);
            BuildUrbanStops(pois, cityCenter);
            BuildGraph(roads);
            if (_nodeList.Count < 4)
            {
                Debug.LogWarning("[GemeoDigital] Poucas ruas para tráfego nesta cidade.");
                return;
            }

            var rng = new System.Random(12345);
            // Frota típica do interior: muito hatch, picapes, vans e
            // motos com piloto circulando entre os carros.
            CarType[] mix =
            {
                CarType.Hatch, CarType.Motorcycle, CarType.Hatch, CarType.Sedan,
                CarType.Pickup, CarType.Hatch, CarType.Motorcycle, CarType.Suv,
                CarType.Sedan, CarType.Pickup, CarType.Van, CarType.Hatch,
                CarType.Motorcycle, CarType.Sedan,
            };
            for (int i = 0; i < CarCount; i++)
            {
                CarType type = mix[i % mix.Length];
                SpawnAgent(type, rng.Next(0, CarFactory.PaintColors.Length),
                           new System.Random(rng.Next()));
            }
            // Ônibus escolar da prefeitura (extra, fora da contagem)
            int buses = (int)Mathf.Clamp(schoolBusCount, 0, 2);
            for (int i = 0; i < buses; i++)
                SpawnAgent(CarType.SchoolBus, 0,
                           new System.Random(2026 + i * 17));
            // Micro-ônibus urbanos da linha do Vale (extras, fora
            // da contagem): circulam sempre, também no Leve do
            // celular. Na Alta vão as três silhuetas urbanas
            // (arredondado branco, compacto azul claro, inclinado
            // azul vivo); no Leve/Normal vão duas, e a que fica de
            // fora gira conforme a cidade, para todas aparecerem
            // pelo Vale sem pesar no Moto G60.
            int urbanBuses = UrbanBusCount > 0
                ? (int)Mathf.Clamp(UrbanBusCount, 1, 3)
                : CarCount >= 30 ? 3 : 2;
            BusVariant[] urbanVariants =
            {
                BusVariant.UrbanoArredondado,
                BusVariant.UrbanoCompacto,
                BusVariant.UrbanoInclinado
            };
            int[] urbanColors = { 0, 9, 5 };
            int variantOffset = urbanBuses >= 3 ? 0
                : Mathf.Abs(_cityName.GetHashCode()) % 3;
            for (int i = 0; i < urbanBuses; i++)
            {
                int v = (variantOffset + i) % 3;
                SpawnAgent(CarType.Bus, urbanColors[v],
                           new System.Random(1989 + v * 31),
                           urbanVariants[v]);
            }
            _running = true;
        }

        public void StopTraffic()
        {
            foreach (Agent a in _agents)
                if (a.Car != null) Destroy(a.Car);
            _agents.Clear();
            _nodes.Clear();
            _nodeList.Clear();
            _schoolStops.Clear();
            _urbanStops.Clear();
            _running = false;
            HasSchoolBus = false;
            SchoolBusStopped = false;
            SchoolBusStopName = "";
            HasUrbanBus = false;
            UrbanBusStopped = false;
            UrbanBusStopName = "";
        }

        /// <summary>Paradas do ônibus escolar: escolas reais do OSM
        /// (kind school ou nome com escola/colégio) têm prioridade;
        /// sem escola no OSM, usa lugares nomeados; sem nada, o centro.
        /// Em Mutuípe as três escolas municipais entram como POI
        /// kind "school" pelo CityBuilder (posição provisória).</summary>
        private void BuildSchoolStops(List<PoiInfo> pois, Vector3 cityCenter)
        {
            _schoolStops.Clear();
            if (pois != null)
            {
                foreach (PoiInfo poi in pois)
                    if (IsSchoolPoi(poi))
                        _schoolStops.Add(new StopPoint
                        {
                            Position = poi.Position, Name = poi.Name
                        });
                if (_schoolStops.Count == 0)
                    foreach (PoiInfo poi in pois)
                        if (!string.IsNullOrEmpty(poi.Name))
                            _schoolStops.Add(new StopPoint
                            {
                                Position = poi.Position, Name = poi.Name
                            });
            }
            if (_schoolStops.Count == 0)
                _schoolStops.Add(new StopPoint
                {
                    Position = cityCenter, Name = "centro de " + _cityName
                });
        }

        private static bool IsSchoolPoi(PoiInfo poi)
        {
            if (poi == null) return false;
            if (poi.Kind == "school" || poi.Kind == "kindergarten")
                return true;
            string name = (poi.Name ?? "").ToLowerInvariant();
            return name.Contains("escola") || name.Contains("colégio") ||
                   name.Contains("colegio") || name.Contains("creche") ||
                   name.Contains("centro educacional");
        }

        /// <summary>Pontos do ônibus urbano: lugares nomeados da
        /// cidade (igreja, mercado, praça...), espaçados de pelo
        /// menos ~120 m para a rota não parar toda hora no mesmo
        /// quarteirão; sem lugar nomeado, o centro vira o ponto.
        /// O centro entra sempre como ponto final da rota.</summary>
        private void BuildUrbanStops(List<PoiInfo> pois, Vector3 cityCenter)
        {
            _urbanStops.Clear();
            if (pois != null)
                foreach (PoiInfo poi in pois)
                {
                    if (string.IsNullOrEmpty(poi.Name)) continue;
                    bool tooClose = false;
                    foreach (StopPoint kept in _urbanStops)
                        if (Vector3.Distance(kept.Position, poi.Position) < 120f)
                        { tooClose = true; break; }
                    if (!tooClose)
                        _urbanStops.Add(new StopPoint
                        {
                            Position = poi.Position, Name = poi.Name
                        });
                    if (_urbanStops.Count >= 12) break;
                }
            _urbanStops.Add(new StopPoint
            {
                Position = cityCenter, Name = "centro de " + _cityName
            });
        }

        private StopPoint CurrentStop(Agent agent)
        {
            List<StopPoint> stops = agent.IsUrbanBus ? _urbanStops
                                                     : _schoolStops;
            if (stops.Count == 0) return null;
            int idx = ((agent.StopIndex % stops.Count) + stops.Count)
                      % stops.Count;
            return stops[idx];
        }

        // ---------------- grafo de ruas ----------------

        private static long NodeKey(Vector3 p)
        {
            long x = Mathf.RoundToInt(p.x);
            long z = Mathf.RoundToInt(p.z);
            return (x + 100000) * 1000000L + (z + 100000);
        }

        private Node GetOrCreateNode(Vector3 p)
        {
            long key = NodeKey(p);
            Node node;
            if (!_nodes.TryGetValue(key, out node))
            {
                node = new Node { Position = p }; // y já segue o relevo SRTM
                _nodes[key] = node;
                _nodeList.Add(node);
            }
            return node;
        }

        private void BuildGraph(List<RoadPath> roads)
        {
            foreach (RoadPath road in roads)
            {
                for (int i = 0; i < road.Points.Count - 1; i++)
                {
                    Node a = GetOrCreateNode(road.Points[i]);
                    Node b = GetOrCreateNode(road.Points[i + 1]);
                    if (a == b) continue;
                    float len = Vector3.Distance(a.Position, b.Position);
                    if (len < 2f) continue;
                    AddEdge(a, b, road, len);
                    AddEdge(b, a, road, len);
                }
            }
        }

        private static void AddEdge(Node from, Node to, RoadPath road, float len)
        {
            foreach (Edge e in from.Edges)
                if (e.To == to) return; // sem duplicar
            from.Edges.Add(new Edge
            {
                To = to, RoadType = road.Type, RoadName = road.Name, Length = len
            });
        }

        // ---------------- agentes ----------------

        private void SpawnAgent(CarType type, int colorIndex,
                                System.Random rng,
                                BusVariant variant =
                                    BusVariant.UrbanoArredondado)
        {
            GameObject car;
            if (type == CarType.SchoolBus)
                car = CarFactory.CreateSchoolBus(_cityName);
            else if (type == CarType.Bus)
                car = CarFactory.CreateUrbanBus(_cityName, colorIndex,
                                                variant);
            else if (type == CarType.Motorcycle)
                car = CarFactory.CreateMotorcycle(colorIndex);
            else
                car = CarFactory.CreateCar(type, colorIndex);
            car.transform.SetParent(transform, false);
            var agent = new Agent
            {
                Car = car,
                CarTransform = car.transform,
                Visual = car.GetComponent<CarVisual>(),
                IsSchoolBus = type == CarType.SchoolBus,
                IsUrbanBus = type == CarType.Bus,
                IsMotorcycle = type == CarType.Motorcycle,
                Rng = rng,
                Speed = 0f,
                StopCooldown = 20f,
            };
            switch (type)
            {
                case CarType.Sedan:
                    agent.HalfLength = 2.35f; agent.HalfWidth = 0.90f;
                    break;
                case CarType.Pickup:
                    agent.HalfLength = 2.66f; agent.HalfWidth = 0.94f;
                    break;
                case CarType.Suv:
                    agent.HalfLength = 2.30f; agent.HalfWidth = 0.94f;
                    break;
                case CarType.Van:
                    agent.HalfLength = 2.68f; agent.HalfWidth = 0.99f;
                    break;
                case CarType.Motorcycle:
                    agent.HalfLength = 1.03f; agent.HalfWidth = 0.34f;
                    break;
                case CarType.SchoolBus:
                    agent.HalfLength = 4.75f; agent.HalfWidth = 1.23f;
                    break;
                case CarType.Bus:
                    // Medida real de cada silhueta (folga de
                    // frenagem e desvio de estacionado).
                    CarVisual busVisual = car.GetComponent<CarVisual>();
                    agent.HalfLength = busVisual.LengthMeters * 0.5f;
                    agent.HalfWidth = busVisual.WidthMeters * 0.5f;
                    break;
                default: // Hatch
                    agent.HalfLength = 2.01f; agent.HalfWidth = 0.87f;
                    break;
            }
            int stopCount = agent.IsUrbanBus ? _urbanStops.Count
                                             : _schoolStops.Count;
            agent.StopIndex = rng.Next(0, Math.Max(1, stopCount));
            if (agent.IsSchoolBus || agent.IsUrbanBus)
            {
                // Ônibus nasce perto de uma parada da rota dele
                StopPoint stop = CurrentStop(agent);
                Vector3 near = stop != null ? stop.Position : _cityCenter;
                PlaceOnRandomEdge(agent, near, 650f);
                if (agent.IsSchoolBus)
                {
                    HasSchoolBus = true;
                    SchoolBusPosition = car.transform.position;
                }
                else
                {
                    HasUrbanBus = true;
                    UrbanBusPosition = car.transform.position;
                }
            }
            else
            {
                PlaceOnRandomEdge(agent, _cityCenter, 900f);
            }
            _agents.Add(agent);
        }

        /// <summary>Coloca o carro numa rua aleatória perto de um ponto.</summary>
        private void PlaceOnRandomEdge(Agent agent, Vector3 near, float radius,
                                       float minRadius = 0f)
        {
            for (int attempt = 0; attempt < 60; attempt++)
            {
                Node node = _nodeList[agent.Rng.Next(_nodeList.Count)];
                if (node.Edges.Count == 0) continue;
                float distNear = Vector3.Distance(node.Position, near);
                if ((distNear > radius || distNear < minRadius) && attempt < 45)
                    continue;
                Edge edge = node.Edges[agent.Rng.Next(node.Edges.Count)];
                agent.From = node;
                agent.To = edge.To;
                agent.RoadType = edge.RoadType;
                agent.CruiseSpeed = CruiseSpeedFor(edge.RoadType, agent);
                Vector3 start = OffsetPoint(node.Position, edge.To.Position, edge.RoadType);
                start.y = TerrainHeight.Sample(start.x, start.z) + 0.08f;
                agent.Car.transform.position = start;
                Vector3 lookDir = edge.To.Position - node.Position;
                lookDir.y = Mathf.Clamp(lookDir.y, -0.4f, 0.4f);
                agent.Car.transform.rotation = Quaternion.LookRotation(
                    lookDir.normalized, Vector3.up);
                return;
            }
        }

        private static float CruiseSpeedFor(string roadType, Agent agent)
        {
            float kmh;
            switch (roadType)
            {
                case "primary": case "trunk": kmh = 45f; break;
                case "secondary": kmh = 40f; break;
                case "tertiary": kmh = 35f; break;
                case "residential": case "unclassified": kmh = 28f; break;
                case "living_street": case "service": kmh = 16f; break;
                default: kmh = 30f; break;
            }
            if (agent.IsMotorcycle) kmh *= 1.12f;
            float variation = 0.85f + (float)agent.Rng.NextDouble() * 0.3f;
            kmh *= variation;
            // Tetos DEPOIS da variação (antes o escolar chegava a
            // 39 e a moto a 60 km/h na rua residencial).
            if (agent.IsSchoolBus) kmh = Mathf.Min(kmh, 34f); // ônibus escolar, sem pressa
            if (agent.IsUrbanBus) kmh = Mathf.Min(kmh, 36f); // urbano: ritmo de linha
            if (agent.IsMotorcycle) kmh = Mathf.Min(kmh, 52f);
            return kmh / 3.6f;
        }

        /// <summary>Ponto deslocado para a mão direita da via.</summary>
        private static Vector3 OffsetPoint(Vector3 from, Vector3 to, string roadType)
        {
            Vector3 dir = to - from; dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return from;
            dir.Normalize();
            Vector3 right = new Vector3(dir.z, 0f, -dir.x);
            float offset = Mathf.Min(CityBuilder.RoadWidth(roadType) * 0.25f, 2.2f);
            return from + right * offset;
        }

        private void EnsureParkedGrid()
        {
            List<ParkedCarInfo> src = CityBuilder.ParkedCars;
            if (src == _parkedSource) return;
            _parkedSource = src;
            _parkedGrid.Clear();
            if (src == null) return;
            foreach (ParkedCarInfo parked in src)
            {
                long key = ((long)(Mathf.FloorToInt(
                                   parked.Position.x / 40f) +
                                   100000) << 32) |
                           (uint)(Mathf.FloorToInt(
                                   parked.Position.z / 40f) +
                                  100000);
                List<ParkedCarInfo> cell;
                if (!_parkedGrid.TryGetValue(key, out cell))
                {
                    cell = new List<ParkedCarInfo>();
                    _parkedGrid[key] = cell;
                }
                cell.Add(parked);
            }
        }

        private void Update()
        {
            if (!_running) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Vector3 playerPos = _player != null ? _player.position : _cityCenter;

            // Performance no Moto G60 sem baixar a qualidade Alta
            // (23/12): veiculo a mais de 800 m nao desenha os ~11
            // renderers (a simulacao continua; ele renasce perto
            // ao passar de 1300 m). A 800 m um carro tem poucos
            // pixels e some na curva/relevo — invisivel na pratica.
            _cullTimer -= dt;
            if (_cullTimer <= 0f)
            {
                _cullTimer = 0.5f;
                foreach (Agent a in _agents)
                {
                    if (a.Car == null) continue;
                    float dx = a.CarTransform.position.x - playerPos.x;
                    float dz = a.CarTransform.position.z - playerPos.z;
                    bool show = dx * dx + dz * dz < 800f * 800f;
                    if (a.Car.activeSelf != show) a.Car.SetActive(show);
                }
            }

            foreach (Agent agent in _agents)
            {
                if (agent.To == null) continue;

                // Se ficou muito longe do jogador, renasce perto dele
                // (mantém o tráfego sempre ao redor, sem gastar CPU à toa).
                Vector3 agentPos0 = agent.CarTransform.position;
                float pdx = agentPos0.x - playerPos.x;
                float pdz = agentPos0.z - playerPos.z;
                if (pdx * pdx + pdz * pdz > 1300f * 1300f)
                {
                    agent.StoppedAtStop = false;
                    agent.DoorOpen01 = 0f;
                    if (agent.IsSchoolBus) SchoolBusStopped = false;
                    if (agent.IsUrbanBus) UrbanBusStopped = false;
                    if (agent.Visual != null)
                    {
                        agent.Visual.SetDoorOpen(0f);
                        agent.Visual.SetAmber(false);
                    }
                    agent.Car.SetActive(true);
                    PlaceOnRandomEdge(agent, playerPos, 750f, 220f);
                    continue;
                }

                // O alvo é o nó de destino deslocado para a mão direita
                // do sentido atual, menos o desvio p/ espremer ao
                // lado de carro estacionado (22/12):
                Vector3 travelDir = agent.To.Position -
                                    agent.From.Position;
                travelDir.y = 0f;
                travelDir = travelDir.sqrMagnitude > 0.01f
                    ? travelDir.normalized : Vector3.forward;
                Vector3 travelRight = new Vector3(travelDir.z, 0f,
                                                  -travelDir.x);
                Vector3 target = agent.To.Position +
                         RightOffset(agent.From.Position, agent.To.Position, agent.RoadType) -
                         travelRight * agent.LateralShift;

                Vector3 pos = agent.CarTransform.position;
                Vector3 toTarget = target - pos; toTarget.y = 0f;
                float dist = toTarget.magnitude;
                float targetY = TerrainHeight.Sample(target.x, target.z) + 0.08f;

                // Ônibus: chegou perto da parada da rota? O escolar
                // para ~7 s na escola (porta + luz âmbar); o urbano
                // para ~5 s no ponto (porta dupla + seta direita).
                bool isBus = agent.IsSchoolBus || agent.IsUrbanBus;
                StopPoint stop = isBus ? CurrentStop(agent) : null;
                float distStop = stop != null
                    ? Vector3.Distance(pos, stop.Position) : float.MaxValue;
                bool approachingStop = isBus && !agent.StoppedAtStop &&
                    agent.StopCooldown <= 0f && distStop < 95f;
                if (isBus)
                {
                    agent.StopCooldown -= dt;
                    // 22/12: para NO ponto, nao 53 m antes. Gatilho:
                    // chegou a <16 m do POI ou passou do ponto mais
                    // proximo da rota (distancia voltou a crescer
                    // depois de ficar <42 m — POI recuado da rua).
                    bool passedClosest =
                        agent.PrevDistStop < 42f &&
                        distStop > agent.PrevDistStop + 0.4f &&
                        distStop < 45f;
                    if (!agent.StoppedAtStop && agent.StopCooldown <= 0f &&
                        (distStop < 16f || passedClosest))
                    {
                        agent.StoppedAtStop = true;
                        agent.StopTimer = agent.IsUrbanBus ? 5f : 7f;
                        if (agent.IsSchoolBus)
                        {
                            SchoolBusStopped = true;
                            SchoolBusStopName = stop.Name;
                            SchoolBusStopCounter++;
                        }
                        else
                        {
                            UrbanBusStopped = true;
                            UrbanBusStopName = stop.Name;
                            UrbanBusStopCounter++;
                        }
                    }
                    if (agent.StoppedAtStop && agent.Speed < 0.5f)
                    {
                        agent.StopTimer -= dt;
                        if (agent.StopTimer <= 0f)
                        {
                            agent.StoppedAtStop = false;
                            agent.PrevDistStop = float.MaxValue;
                            agent.StopCooldown =
                                agent.IsUrbanBus ? 38f : 50f;
                            agent.StopIndex++; // próxima parada da rota
                            if (agent.IsSchoolBus)
                                SchoolBusStopped = false;
                            else
                                UrbanBusStopped = false;
                        }
                    }
                }

                if (isBus && !agent.StoppedAtStop &&
                    agent.StopCooldown <= 0f)
                    agent.PrevDistStop = Mathf.Min(agent.PrevDistStop,
                                                   distStop);

                // Freia se houver veículo logo à frente. 22/12:
                // velocidade desejada pela FOLGA (antes so enxergava
                // a <9-15 m centro a centro e mandava desired=0:
                // a 45 km/h atravessava 4,7 m do carro parado).
                // v = v_da_frente + sqrt(2*a*(folga-1,4)) para
                // parar com 1,4 m de folga freando confortavel.
                float desired = agent.CruiseSpeed;
                float comfyDecel = isBus ? 2.2f
                                 : agent.IsMotorcycle ? 3.5f : 3.2f;
                Vector3 fwd = agent.CarTransform.forward;
                fwd.y = 0f; fwd.Normalize();
                Vector3 rightV = new Vector3(fwd.z, 0f, -fwd.x);
                foreach (Agent other in _agents)
                {
                    if (other == agent) continue;
                    Vector3 diff = other.CarTransform.position - pos;
                    float ahead = Vector3.Dot(diff, fwd);
                    if (ahead <= 0f || ahead > 34f) continue;
                    float side = Mathf.Abs(Vector3.Dot(diff, rightV));
                    Vector3 otherFwd = other.CarTransform.forward;
                    otherFwd.y = 0f;
                    float align = otherFwd.sqrMagnitude > 0.01f
                        ? Vector3.Dot(fwd, otherFwd.normalized) : 0f;
                    float widthSum = agent.HalfWidth + other.HalfWidth;
                    // Sentido contrario na outra faixa nao e obstaculo;
                    // so se estiver de frente na mesma faixa.
                    float sideLimit = align < -0.5f ? widthSum * 0.55f
                                                     : widthSum * 0.88f;
                    if (side > sideLimit) continue;
                    float gap = ahead - agent.HalfLength -
                                other.HalfLength;
                    if (gap > 26f) continue;
                    // Quem cruza ou vem de frente nao esta fugindo:
                    // velocidade dele ao longo do nosso sentido ~0.
                    float otherAlong = align > 0.5f ? other.Speed : 0f;
                    float allow = otherAlong + Mathf.Sqrt(
                        2f * comfyDecel * Mathf.Max(0f, gap - 1.4f));
                    if (gap < 1.4f)
                        allow = Mathf.Min(allow, otherAlong * 0.85f);
                    desired = Mathf.Min(desired, allow);
                }
                // Joao a pe na rua ou no onibus dele: freia tambem
                // (antes o trafego atravessava os dois).
                if (DriveSystem.IsDriving)
                {
                    Vector3 diff = DriveSystem.BusPosition - pos;
                    float ahead = Vector3.Dot(diff, fwd);
                    float side = Mathf.Abs(Vector3.Dot(diff, rightV));
                    if (ahead > 0f && ahead < 36f &&
                        side < (agent.HalfWidth + 1.25f) * 0.88f)
                    {
                        Vector3 busFwd = DriveSystem.BusForward;
                        busFwd.y = 0f;
                        float align = busFwd.sqrMagnitude > 0.01f
                            ? Vector3.Dot(fwd, busFwd.normalized) : 0f;
                        float gap = ahead - agent.HalfLength -
                                    DriveSystem.BusHalfLength;
                        if (gap < 26f)
                        {
                            float busAlong = align > 0.5f
                                ? Mathf.Max(0f, DriveSystem.BusSpeed)
                                : 0f;
                            float allow = busAlong + Mathf.Sqrt(
                                2f * comfyDecel *
                                Mathf.Max(0f, gap - 1.4f));
                            desired = Mathf.Min(desired, allow);
                        }
                    }
                }
                else if (Mathf.Abs(playerPos.y - pos.y) < 4f)
                {
                    Vector3 diff = playerPos - pos;
                    float ahead = Vector3.Dot(diff, fwd);
                    float side = Mathf.Abs(Vector3.Dot(diff, rightV));
                    if (ahead > 0f && ahead < 24f &&
                        side < agent.HalfWidth + 0.35f)
                    {
                        float gap = ahead - agent.HalfLength - 0.4f;
                        float allow = Mathf.Sqrt(2f * comfyDecel *
                            Mathf.Max(0f, gap - 1.6f));
                        desired = Mathf.Min(desired, allow);
                    }
                }
                // Carro estacionado na faixa: espreme p/ a esquerda
                // e passa devagar, como em rua estreita de verdade
                // (antes atravessava o estacionado).
                float targetShift = 0f;
                EnsureParkedGrid();
                int pcx = Mathf.FloorToInt(pos.x / 40f);
                int pcz = Mathf.FloorToInt(pos.z / 40f);
                for (int gx = pcx - 1; gx <= pcx + 1; gx++)
                for (int gz = pcz - 1; gz <= pcz + 1; gz++)
                {
                    List<ParkedCarInfo> cell;
                    if (!_parkedGrid.TryGetValue(
                            ((long)(gx + 100000) << 32) |
                            (uint)(gz + 100000), out cell))
                        continue;
                    foreach (ParkedCarInfo parked in cell)
                    {
                        Vector3 diff = parked.Position - pos;
                        float ahead = Vector3.Dot(diff, fwd);
                        if (ahead < -parked.HalfLength - 1f ||
                            ahead > 30f) continue;
                        float side = Vector3.Dot(diff, rightV);
                        if (side < 0.2f || side > 3.2f) continue;
                        float innerEdge = side - parked.HalfWidth;
                        float need = agent.HalfWidth + 0.18f -
                                     innerEdge;
                        if (need > targetShift) targetShift = need;
                    }
                }
                targetShift = Mathf.Clamp(targetShift, 0f, 1.65f);
                agent.LateralShift = Mathf.MoveTowards(
                    agent.LateralShift, targetShift, dt * 0.55f);
                if (targetShift > 0.15f)
                    desired = Mathf.Min(desired,
                                        isBus ? 3.6f : 4.2f);
                if (agent.StoppedAtStop)
                    desired = 0f;
                // Semáforo (v0.6): freia no vermelho/amarelo à frente,
                // parando antes da linha de retenção do cruzamento.
                SignalState signalState;
                float signalDist;
                if (CityLife.TryGetSignalAhead(pos, fwd,
                                               30f, out signalState,
                                               out signalDist) &&
                    signalState != SignalState.Green)
                {
                    float stopAt = signalState == SignalState.Red ? 9f : 7f;
                    if (signalDist < stopAt + 14f)
                        desired = Mathf.Min(desired,
                            Mathf.Clamp((signalDist - stopAt) * 0.55f, 0f, 4f));
                }
                if (approachingStop && desired > 0f)
                    // aproxima desacelerando ate o ponto (POI recuado
                    // mantem ~1,4 m/s ate passar do ponto mais perto)
                    desired = Mathf.Min(desired, Mathf.Clamp(
                        (distStop - 12f) * 0.22f, 1.4f, 3.4f));
                // Freia um pouco antes de uma curva fechada (não em
                // todo nó: os pontos das ruas do OSM são densos)
                if (agent.BrakeForTurn && dist < 14f)
                    desired = Mathf.Min(desired, isBus ? 3.2f : 4.5f);

                bool braking = desired < agent.Speed - 0.4f ||
                               (agent.BrakeForTurn && dist < 14f) ||
                               agent.StoppedAtStop;
                if (agent.Visual != null)
                {
                    agent.Visual.SetBrake(braking);
                    float blink = (Time.time * 1.6f + agent.WheelSpin * 0.01f) % 1f;
                    // Urbano encostando no ponto: seta direita, como
                    // ônibus de verdade. Escolar parado: sem seta.
                    int side;
                    if (agent.IsUrbanBus &&
                        (agent.StoppedAtStop || approachingStop))
                        side = 1;
                    else if (agent.StoppedAtStop)
                        side = 0;
                    else
                        side = agent.Steer > 14f ? 1
                             : agent.Steer < -14f ? -1 : 0;
                    agent.Visual.SetIndicator(side, blink < 0.55f);
                    if (agent.IsSchoolBus)
                    {
                        // Luz âmbar é só do escolar
                        bool amberOn = agent.StoppedAtStop || approachingStop;
                        agent.Visual.SetAmber(amberOn &&
                            (Time.time * 1.4f) % 1f < 0.55f);
                    }
                    if (isBus)
                    {
                        float doorTarget = agent.StoppedAtStop &&
                                           agent.Speed < 0.5f ? 1f : 0f;
                        agent.DoorOpen01 = Mathf.MoveTowards(
                            agent.DoorOpen01, doorTarget, dt * 1.6f);
                        agent.Visual.SetDoorOpen(agent.DoorOpen01);
                    }
                }
                // Acelera/freia por tipo (22/12: escolar freava a
                // 6,5 m/s2 igual a carro esporte; onibus com
                // passageiro em pe freia a ~3,4 no maximo).
                float accel = desired < agent.Speed
                            ? isBus ? 3.4f
                            : agent.IsMotorcycle ? 4.5f : 4.8f
                            : isBus ? 1.7f
                            : agent.IsMotorcycle ? 4.6f : 3.2f;
                agent.Speed = Mathf.MoveTowards(agent.Speed, desired, dt * accel);
                float step = agent.Speed * dt;

                if (agent.StoppedAtStop && agent.Speed < 0.05f)
                {
                    // Parado na parada: espera a porta e o timer.
                }
                else if (dist <= Mathf.Max(step, 0.6f))
                {
                    AdvanceToNextEdge(agent);
                }
                else
                {
                    Vector3 dir = toTarget / dist;
                    Vector3 newPos = pos + dir * step;
                    // sobe/desce o morro junto com a rua
                    float groundY = TerrainHeight.Sample(newPos.x, newPos.z) + 0.08f;
                    newPos.y = Mathf.Lerp(pos.y, groundY,
                                          Mathf.Clamp01(dt * 6f));
                    agent.CarTransform.position = newPos;
                    Vector3 lookDir = dir + Vector3.up * Mathf.Clamp(
                        (targetY - newPos.y) / Mathf.Max(dist, 4f),
                        -0.35f, 0.35f);
                    Quaternion look = Quaternion.LookRotation(
                        lookDir.normalized, Vector3.up);
                    if (agent.IsMotorcycle)
                    {
                        // Moto inclina na curva, como na vida real
                        float lean = Mathf.Clamp(-agent.Steer * 0.55f,
                                                 -22f, 22f);
                        look = look * Quaternion.Euler(0f, 0f, lean);
                    }
                    float turnRate = agent.Speed > 1f ? 2.2f : 0.8f;
                    agent.CarTransform.rotation = Quaternion.Slerp(
                        agent.CarTransform.rotation, look, dt * turnRate);

                    // Rodas giram; dianteiras esterçam conforme a curva
                    agent.WheelSpin += agent.Speed * dt / agent.Visual.WheelRadius
                                       * Mathf.Rad2Deg;
                    float headingError = Vector3.SignedAngle(
                        agent.CarTransform.forward, dir, Vector3.up);
                    agent.Steer = Mathf.Lerp(agent.Steer,
                        Mathf.Clamp(headingError, -32f, 32f), dt * 5f);
                    UpdateWheels(agent);
                }

                if (agent.IsSchoolBus)
                    SchoolBusPosition = agent.CarTransform.position;
                if (agent.IsUrbanBus)
                    UrbanBusPosition = agent.CarTransform.position;
            }
        }

        private static Vector3 RightOffset(Vector3 from, Vector3 to, string roadType)
        {
            Vector3 dir = to - from; dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return Vector3.zero;
            dir.Normalize();
            Vector3 right = new Vector3(dir.z, 0f, -dir.x);
            float offset = Mathf.Min(CityBuilder.RoadWidth(roadType) * 0.25f, 2.2f);
            return right * offset;
        }

        private void UpdateWheels(Agent agent)
        {
            if (agent.Visual == null || agent.Visual.Wheels == null) return;
            int frontCount = agent.Visual.FrontWheels != null
                ? agent.Visual.FrontWheels.Length : 0;
            for (int i = 0; i < agent.Visual.Wheels.Length; i++)
            {
                bool front = i < frontCount; // moto: só a dianteira
                float steer = front ? agent.Steer : 0f;
                agent.Visual.Wheels[i].localRotation =
                    Quaternion.Euler(agent.WheelSpin, steer, 0f);
            }
        }

        /// <summary>Chegou ao cruzamento: escolhe a próxima rua.</summary>
        private void AdvanceToNextEdge(Agent agent)
        {
            Node arrived = agent.To;
            Node cameFrom = agent.From;
            if (arrived.Edges.Count == 0)
            {
                PlaceOnRandomEdge(agent, _cityCenter, 900f);
                return;
            }

            Vector3 incomingDir = (arrived.Position - cameFrom.Position).normalized;
            Edge best = null;
            float bestScore = float.NegativeInfinity;
            foreach (Edge edge in arrived.Edges)
            {
                bool isUTurn = edge.To == cameFrom;
                if (isUTurn && arrived.Edges.Count > 1) continue;
                Vector3 outDir = (edge.To.Position - arrived.Position).normalized;
                float straightness = Vector3.Dot(incomingDir, outDir); // 1 = reto
                float roadBonus = RoadRank(edge.RoadType) * 0.35f;
                float score = straightness * 1.4f + roadBonus
                              + (float)agent.Rng.NextDouble() * 1.1f;
                if (agent.IsSchoolBus || agent.IsUrbanBus)
                {
                    // Rota do ônibus: prefere seguir em direção à
                    // próxima parada (escola ou ponto) da lista.
                    StopPoint stop = CurrentStop(agent);
                    if (stop != null)
                    {
                        Vector3 toStop = stop.Position - arrived.Position;
                        toStop.y = 0f;
                        if (toStop.sqrMagnitude > 25f)
                        {
                            toStop.Normalize();
                            score += Vector3.Dot(outDir, toStop) * 2.4f;
                            float endDist = Vector3.Distance(
                                edge.To.Position, stop.Position);
                            if (endDist < 70f) score += 1.2f;
                        }
                    }
                }
                if (score > bestScore) { bestScore = score; best = edge; }
            }
            if (best == null) best = arrived.Edges[0];

            Vector3 nextDir = (best.To.Position - arrived.Position).normalized;
            agent.BrakeForTurn = Vector3.Angle(incomingDir, nextDir) > 35f;
            agent.From = arrived;
            agent.To = best.To;
            agent.RoadType = best.RoadType;
            agent.CruiseSpeed = CruiseSpeedFor(best.RoadType, agent);
        }

        private static int RoadRank(string type)
        {
            switch (type)
            {
                case "primary": case "trunk": return 5;
                case "secondary": return 4;
                case "tertiary": return 3;
                case "residential": case "unclassified": return 2;
                default: return 1;
            }
        }
    }
}
