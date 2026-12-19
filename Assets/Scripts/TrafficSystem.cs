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
    /// Inclui o carro estilo Street View circulando pela cidade,
    /// motos com piloto e o ônibus escolar amarelo da prefeitura
    /// (v0.4): ele prefere rotas que passam perto das escolas reais
    /// do OpenStreetMap (ou dos lugares nomeados/centro quando a
    /// cidade não tem escola no OSM — em Mutuípe entram as três
    /// escolas municipais injetadas pelo CityBuilder), para perto
    /// da escola por alguns segundos com a porta aberta e as luzes
    /// âmbar piscando, e depois continua a rota.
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
            public CarVisual Visual;
            public Node From;
            public Node To;
            public string RoadType;
            public float Speed;          // m/s atual
            public float CruiseSpeed;    // m/s desejada
            public float WheelSpin;
            public float Steer;
            public bool IsStreetView;
            public bool IsSchoolBus;
            public bool IsMotorcycle;
            public bool BrakeForTurn;
            public System.Random Rng;
            // Ônibus escolar: parada atual e estado da parada
            public int StopIndex;
            public bool StoppedAtSchool;
            public float StopTimer;
            public float StopCooldown;
            public float DoorOpen01;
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
        private string _cityName = "Mutuípe";
        private readonly List<StopPoint> _schoolStops = new List<StopPoint>();

        /// <summary>Carros comuns ativos (+1 do Street View).
        /// No celular (qualidade Leve) o Bootstrap reduz para ~14.</summary>
        public int CarCount = 26;
        public Vector3 StreetViewCarPosition { get; private set; }
        public bool HasStreetViewCar { get; private set; }
        public Vector3 SchoolBusPosition { get; private set; }
        public bool HasSchoolBus { get; private set; }
        public bool SchoolBusStopped { get; private set; }
        public string SchoolBusStopName { get; private set; }
        /// <summary>Sobe a cada parada do ônibus escolar (o celular
        /// usa para gerar a mensagem "ônibus parou na escola").</summary>
        public int SchoolBusStopCounter { get; private set; }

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
                if (i == CarCount - 1 && CarCount >= 20)
                    type = CarType.Bus; // um ônibus urbano nas qualidades maiores
                SpawnAgent(type, rng.Next(0, CarFactory.PaintColors.Length),
                           false, new System.Random(rng.Next()));
            }
            // O carro com a câmera 360° no teto
            SpawnAgent(CarType.Sedan, 0, true, new System.Random(777));
            // Ônibus escolar da prefeitura (extra, fora da contagem)
            int buses = (int)Mathf.Clamp(schoolBusCount, 0, 2);
            for (int i = 0; i < buses; i++)
                SpawnAgent(CarType.SchoolBus, 0, false,
                           new System.Random(2026 + i * 17));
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
            _running = false;
            HasStreetViewCar = false;
            HasSchoolBus = false;
            SchoolBusStopped = false;
            SchoolBusStopName = "";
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

        private StopPoint CurrentStop(Agent agent)
        {
            if (_schoolStops.Count == 0) return null;
            int idx = ((agent.StopIndex % _schoolStops.Count) +
                       _schoolStops.Count) % _schoolStops.Count;
            return _schoolStops[idx];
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

        private void SpawnAgent(CarType type, int colorIndex, bool streetView,
                                System.Random rng)
        {
            GameObject car;
            if (type == CarType.SchoolBus)
                car = CarFactory.CreateSchoolBus(_cityName);
            else if (type == CarType.Motorcycle)
                car = CarFactory.CreateMotorcycle(colorIndex);
            else
                car = CarFactory.CreateCar(type, colorIndex, streetView);
            car.transform.SetParent(transform, false);
            var agent = new Agent
            {
                Car = car,
                Visual = car.GetComponent<CarVisual>(),
                IsStreetView = streetView,
                IsSchoolBus = type == CarType.SchoolBus,
                IsMotorcycle = type == CarType.Motorcycle,
                Rng = rng,
                Speed = 0f,
                StopIndex = rng.Next(0, Math.Max(1, _schoolStops.Count)),
                StopCooldown = 20f,
            };
            if (agent.IsSchoolBus)
            {
                StopPoint stop = CurrentStop(agent);
                Vector3 near = stop != null ? stop.Position : _cityCenter;
                PlaceOnRandomEdge(agent, near, 650f);
                HasSchoolBus = true;
                SchoolBusPosition = car.transform.position;
            }
            else
            {
                PlaceOnRandomEdge(agent, _cityCenter, 900f);
            }
            _agents.Add(agent);
            if (streetView) HasStreetViewCar = true;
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
            if (agent.IsStreetView) kmh = Mathf.Min(kmh, 30f); // ele vai devagar, fotografando
            if (agent.IsSchoolBus) kmh = Mathf.Min(kmh, 34f); // ônibus escolar, sem pressa
            if (agent.IsMotorcycle) kmh = Mathf.Min(kmh * 1.12f, 52f);
            float variation = 0.85f + (float)agent.Rng.NextDouble() * 0.3f;
            return kmh / 3.6f * variation;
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

        private void Update()
        {
            if (!_running) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Vector3 playerPos = _player != null ? _player.position : _cityCenter;

            foreach (Agent agent in _agents)
            {
                if (agent.To == null) continue;

                // Se ficou muito longe do jogador, renasce perto dele
                // (mantém o tráfego sempre ao redor, sem gastar CPU à toa).
                float distPlayer = Vector3.Distance(agent.Car.transform.position, playerPos);
                if (distPlayer > 1300f)
                {
                    agent.StoppedAtSchool = false;
                    agent.DoorOpen01 = 0f;
                    if (agent.Visual != null)
                    {
                        agent.Visual.SetDoorOpen(0f);
                        agent.Visual.SetAmber(false);
                    }
                    PlaceOnRandomEdge(agent, playerPos, 750f, 220f);
                    continue;
                }

                // O alvo é o nó de destino deslocado para a mão direita
                // do sentido atual:
                Vector3 target = agent.To.Position +
                         RightOffset(agent.From.Position, agent.To.Position, agent.RoadType);

                Vector3 pos = agent.Car.transform.position;
                Vector3 toTarget = target - pos; toTarget.y = 0f;
                float dist = toTarget.magnitude;
                float targetY = TerrainHeight.Sample(target.x, target.z) + 0.08f;

                // Ônibus escolar: chegou perto da escola da rota?
                // Para por alguns segundos (porta abre, âmbar pisca).
                StopPoint stop = agent.IsSchoolBus ? CurrentStop(agent) : null;
                float distStop = stop != null
                    ? Vector3.Distance(pos, stop.Position) : float.MaxValue;
                if (agent.IsSchoolBus)
                {
                    agent.StopCooldown -= dt;
                    if (!agent.StoppedAtSchool && agent.StopCooldown <= 0f &&
                        distStop < 55f)
                    {
                        agent.StoppedAtSchool = true;
                        agent.StopTimer = 7f;
                        SchoolBusStopped = true;
                        SchoolBusStopName = stop.Name;
                        SchoolBusStopCounter++;
                    }
                    if (agent.StoppedAtSchool && agent.Speed < 0.5f)
                    {
                        agent.StopTimer -= dt;
                        if (agent.StopTimer <= 0f)
                        {
                            agent.StoppedAtSchool = false;
                            agent.StopCooldown = 50f;
                            agent.StopIndex++; // próxima escola da rota
                            SchoolBusStopped = false;
                        }
                    }
                }

                // Freia se houver veículo logo à frente
                float desired = agent.CruiseSpeed;
                float followDist = agent.IsSchoolBus ? 14f
                                 : agent.IsMotorcycle ? 7f : 9f;
                float followSide = agent.IsMotorcycle ? 1.1f : 1.6f;
                foreach (Agent other in _agents)
                {
                    if (other == agent) continue;
                    Vector3 diff = other.Car.transform.position - pos;
                    float ahead = Vector3.Dot(diff, agent.Car.transform.forward);
                    float side = Mathf.Abs(Vector3.Dot(diff, agent.Car.transform.right));
                    if (ahead > 0f && ahead < followDist && side < followSide)
                        desired = Mathf.Min(desired, other.Speed * 0.9f);
                }
                if (agent.StoppedAtSchool)
                    desired = 0f;
                else if (agent.IsSchoolBus && agent.StopCooldown <= 0f &&
                         distStop < 95f)
                    desired = Mathf.Min(desired, 3.2f); // aproxima devagar
                // Freia um pouco antes de uma curva fechada (não em
                // todo nó: os pontos das ruas do OSM são densos)
                if (agent.BrakeForTurn && dist < 14f)
                    desired = Mathf.Min(desired, 4.5f);

                bool braking = desired < agent.Speed - 0.4f ||
                               (agent.BrakeForTurn && dist < 14f) ||
                               agent.StoppedAtSchool;
                if (agent.Visual != null)
                {
                    agent.Visual.SetBrake(braking);
                    float blink = (Time.time * 1.6f + agent.WheelSpin * 0.01f) % 1f;
                    int side = agent.StoppedAtSchool ? 0
                             : agent.Steer > 14f ? 1
                             : agent.Steer < -14f ? -1 : 0;
                    agent.Visual.SetIndicator(side, blink < 0.55f);
                    if (agent.IsSchoolBus)
                    {
                        bool amberOn = agent.StoppedAtSchool ||
                            (agent.StopCooldown <= 0f && distStop < 95f);
                        agent.Visual.SetAmber(amberOn &&
                            (Time.time * 1.4f) % 1f < 0.55f);
                        float doorTarget = agent.StoppedAtSchool &&
                                           agent.Speed < 0.5f ? 1f : 0f;
                        agent.DoorOpen01 = Mathf.MoveTowards(
                            agent.DoorOpen01, doorTarget, dt * 1.6f);
                        agent.Visual.SetDoorOpen(agent.DoorOpen01);
                    }
                }
                float accel = desired < agent.Speed ? 6.5f
                            : agent.IsSchoolBus ? 2.0f
                            : agent.IsMotorcycle ? 5.0f : 3.5f;
                agent.Speed = Mathf.MoveTowards(agent.Speed, desired, dt * accel);
                float step = agent.Speed * dt;

                if (agent.StoppedAtSchool && agent.Speed < 0.05f)
                {
                    // Parado na escola: espera a porta e o timer.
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
                    agent.Car.transform.position = newPos;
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
                    agent.Car.transform.rotation = Quaternion.Slerp(
                        agent.Car.transform.rotation, look, dt * turnRate);

                    // Rodas giram; dianteiras esterçam conforme a curva
                    agent.WheelSpin += agent.Speed * dt / agent.Visual.WheelRadius
                                       * Mathf.Rad2Deg;
                    float headingError = Vector3.SignedAngle(
                        agent.Car.transform.forward, dir, Vector3.up);
                    agent.Steer = Mathf.Lerp(agent.Steer,
                        Mathf.Clamp(headingError, -32f, 32f), dt * 5f);
                    UpdateWheels(agent);
                }

                if (agent.IsStreetView)
                    StreetViewCarPosition = agent.Car.transform.position;
                if (agent.IsSchoolBus)
                    SchoolBusPosition = agent.Car.transform.position;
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
                if (agent.IsStreetView && !string.IsNullOrEmpty(edge.RoadName))
                    score += 0.5f; // prefere ruas com nome (principais)
                if (agent.IsSchoolBus)
                {
                    // Rota do escolar: prefere seguir em direção à
                    // próxima escola da lista de paradas.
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
