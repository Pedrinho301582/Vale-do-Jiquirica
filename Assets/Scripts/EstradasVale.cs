using System;
using System.Collections.Generic;
using UnityEngine;

namespace GemeoDigital
{
    // ---------- JSON das estradas/relevo regional (StreamingAssets) ----------
    // Mesmos arquivos da edição de PC: EstradasVale.json (vias reais
    // do OpenStreetMap, © OpenStreetMap contributors, ODbL) e
    // RelevoRegional.json (Terrarium/AWS Open Data z13, grade ~100 m;
    // elevação SRTM/GMTED compilada, mesmo datum das cidades).

    [Serializable]
    public class EstradaVia
    {
        public string name;
        public string @ref;
        public string type;
        public string surface;
        public string maxspeed;
        public string lanes;
        public string oneway;
        public string bridge;
        public double[] pts;
    }

    [Serializable]
    public class EstradasData
    {
        public string attribution;
        public double[] bbox;
        public List<EstradaVia> roads;
    }

    [Serializable]
    public class RelevoRegionalData
    {
        public string source;
        public double sul;
        public double oeste;
        public double passoLat;
        public double passoLon;
        public int linhas;
        public int colunas;
        public float[] h;
    }

    /// <summary>
    /// O Vale inteiro fora das cidades (25/12/2026): rodovias de
    /// ligação reais entre Mutuípe, Amargosa, Jiquiriçá, Laje e
    /// Ubaíra, viajando de verdade pela estrada — sem atalho, sem
    /// viagem instantânea. Reaproveita os dados e as auditorias da
    /// edição de PC (BR-420, BA-026, BA-120, BA-046, BA-540 e
    /// BR-101 na borda): mesmo traçado do OpenStreetMap, mesmas
    /// larguras por tipo de via, mesmo anel de placa de 2,8 km,
    /// mesma matriz de distâncias dirigíveis auditada pelo grafo
    /// real (Mutuípe→Jiquiriçá 11,0 km, →Laje 13,0 km, →Ubaíra
    /// 22,4 km, →Amargosa 29,9 km).
    ///
    /// Perfil de cada via: reamostrado do traçado real, altura do
    /// relevo regional encostando na altura da cidade nas saídas
    /// (mistura 2,6–3,8 km do centro), suavizado com rampa máxima
    /// de 12% — ladeira de verdade, ninguém embaixo da Terra.
    /// Entram rodovias/terciárias sempre e vicinais a menos de
    /// 4 km das cidades; as vicinais longe (a maior parte dos
    /// 1.718 km unclassified do OSM) ficam no arquivo para etapa
    /// seguinte — decisão de performance do Moto G60, igual à do PC.
    /// </summary>
    public static class ValeWorld
    {
        /// <summary>Distâncias dirigíveis auditadas (km), ordem do
        /// CityCatalog: Mutuípe, Amargosa, Jiquiriçá, Laje, Ubaíra.
        /// Fonte: grafo real OSM (audit_estradas.py, 24–25/12/2026).</summary>
        public static readonly float[,] DistKm =
        {
            { 0f,    29.9f, 11.0f, 13.0f, 22.4f },
            { 29.9f, 0f,    40.5f, 34.3f, 40.3f },
            { 11.0f, 40.5f, 0f,    23.8f, 14.8f },
            { 13.0f, 34.3f, 23.8f, 0f,    35.2f },
            { 22.4f, 40.3f, 14.8f, 35.2f, 0f    },
        };

        public class HighwayRoad
        {
            public string Ref;
            public string Name;
            public string Type;
            public bool Paved;
            public float Width;
            public float HalfWidth;
            public float SpeedLimit; // m/s
            /// <summary>Eixo reamostrado; Y = perfil da pista.</summary>
            public List<Vector3> Points = new List<Vector3>();
            public float[] Cum;      // distância acumulada por ponto
            public float Length;
            // Continuação do tráfego intermunicipal nas pontas
            // (entroncamento real a menos de 50 m, mesma rodovia
            // preferida); -1 = fim de linha, faz a volta.
            public int LinkAtStart = -1;
            public bool LinkAtStartEntersAtStart;
            public int LinkAtEnd = -1;
            public bool LinkAtEndEntersAtStart;
        }

        /// <summary>Placa de saída/chegada no anel de 2,8 km da
        /// cidade (sinalização do mundo, não barra na tela).</summary>
        public class SignPoint
        {
            public Vector3 Position;   // no eixo, Y = perfil
            public Vector3 OutDir;     // sentido de saída da cidade
            public int CityIndex;
            public List<string> Destinations = new List<string>();
        }

        public class ShieldPoint
        {
            public Vector3 Position;
            public Vector3 Dir;
            public string Ref;
        }

        private static RelevoRegionalData _regional;
        private static readonly List<HighwayRoad> _roads =
            new List<HighwayRoad>();
        private static readonly List<HighwayRoad> _trafficRoads =
            new List<HighwayRoad>();
        private static readonly List<SignPoint> _signs =
            new List<SignPoint>();
        private static readonly List<ShieldPoint> _shields =
            new List<ShieldPoint>();
        // Grade espacial dos pontos de perfil (célula de 100 m)
        private struct ProfileRef { public int Road; public int Pt; }
        private static readonly Dictionary<long, List<ProfileRef>> _grid =
            new Dictionary<long, List<ProfileRef>>();

        public static bool HasRegional { get { return _regional != null; } }
        public static bool HasData
        {
            get { return _regional != null || _roads.Count > 0; }
        }
        public static List<HighwayRoad> Roads { get { return _roads; } }
        public static List<HighwayRoad> TrafficRoads
        {
            get { return _trafficRoads; }
        }
        public static List<SignPoint> Signs { get { return _signs; } }
        public static List<ShieldPoint> Shields { get { return _shields; } }
        public static float GeneratedKm { get; private set; }

        public static Vector3 CityCenter(int index)
        {
            CityInfo city = CityCatalog.Cities[index];
            return GeoMath.ToLocal(city.Lat, city.Lon, 0f);
        }

        public static float DistToNearestCity(float x, float z,
                                              out int cityIndex)
        {
            cityIndex = 0;
            float best = float.MaxValue;
            for (int i = 0; i < CityCatalog.Cities.Length; i++)
            {
                Vector3 c = CityCenter(i);
                float dx = x - c.x, dz = z - c.z;
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d < best) { best = d; cityIndex = i; }
            }
            return best;
        }

        // ---------- relevo regional ----------

        /// <summary>Altitude regional na altura do mundo (menos a
        /// referência de Mutuípe), bilinear na grade de ~100 m.</summary>
        public static float RegionalSample(float x, float z)
        {
            if (_regional == null || _regional.h == null) return 0f;
            double lat, lon;
            GeoMath.ToLatLon(new Vector3(x, 0f, z), out lat, out lon);
            int cols = _regional.colunas;
            int rows = _regional.linhas;
            float gx = Mathf.Clamp(
                (float)((lon - _regional.oeste) / _regional.passoLon),
                0f, cols - 1.001f);
            float gy = Mathf.Clamp(
                (float)((lat - _regional.sul) / _regional.passoLat),
                0f, rows - 1.001f);
            int ix = (int)gx, iz = (int)gy;
            float tx = gx - ix, tz = gy - iz;
            float[] h = _regional.h;
            float a = Mathf.Lerp(h[iz * cols + ix],
                                 h[iz * cols + ix + 1], tx);
            float b = Mathf.Lerp(h[(iz + 1) * cols + ix],
                                 h[(iz + 1) * cols + ix + 1], tx);
            return Mathf.Lerp(a, b, tz) - TerrainHeight.ReferenceAlt;
        }

        // ---------- construção dos perfis ----------

        private static float SpacingFor(string type)
        {
            if (type == "trunk" || type == "primary" ||
                type == "primary_link") return 15f;
            if (type == "secondary" || type == "secondary_link")
                return 18f;
            if (type == "tertiary" || type == "tertiary_link")
                return 22f;
            return 40f;
        }

        private static float WidthFor(string type)
        {
            // Mesmas larguras auditadas da edição de PC.
            if (type == "trunk") return 11f;
            if (type == "primary" || type == "primary_link") return 10f;
            if (type == "secondary" || type == "secondary_link") return 9f;
            if (type == "tertiary" || type == "tertiary_link") return 7.5f;
            return 6f;
        }

        private static bool IsPaved(EstradaVia via)
        {
            string s = via.surface ?? "";
            if (s == "asphalt" || s == "paved" || s == "concrete" ||
                s == "pebblestone")
                return true;
            if (s == "unpaved" || s == "compacted" || s == "ground" ||
                s == "dirt" || s == "gravel")
                return false;
            string r = via.@ref ?? "";
            return r.StartsWith("BR-") || r.StartsWith("BA-");
        }

        private static float SpeedFor(EstradaVia via)
        {
            float kmh;
            if (!string.IsNullOrEmpty(via.maxspeed) &&
                float.TryParse(via.maxspeed, out kmh) && kmh >= 20f)
                return Mathf.Clamp(kmh, 30f, 80f) / 3.6f;
            if (via.type == "trunk" || via.type == "primary")
                return 80f / 3.6f;
            if (via.type == "secondary") return 70f / 3.6f;
            if (via.type == "tertiary") return 50f / 3.6f;
            return 40f / 3.6f;
        }

        /// <summary>Monta perfis, grade, placas, escudos e ligações
        /// do tráfego a partir dos JSONs. Chamar uma vez, depois de
        /// registrar os relevos das cinco cidades.</summary>
        public static void Init(RelevoRegionalData regional,
                                EstradasData estradas)
        {
            _regional = (regional != null && regional.h != null &&
                         regional.linhas > 1 && regional.colunas > 1)
                ? regional : null;
            _roads.Clear();
            _trafficRoads.Clear();
            _signs.Clear();
            _shields.Clear();
            _grid.Clear();
            GeneratedKm = 0f;
            if (estradas == null || estradas.roads == null) return;

            foreach (EstradaVia via in estradas.roads)
            {
                if (via == null || via.pts == null || via.pts.Length < 4)
                    continue;
                string type = via.type ?? "unclassified";
                bool vicinal = type == "unclassified";
                // Traçado real em metros locais
                var raw = new List<Vector3>();
                for (int i = 0; i + 1 < via.pts.Length; i += 2)
                {
                    Vector3 p = GeoMath.ToLocal(via.pts[i],
                                                via.pts[i + 1], 0f);
                    if (raw.Count == 0 ||
                        Vector3.Distance(raw[raw.Count - 1], p) > 0.5f)
                        raw.Add(p);
                }
                if (raw.Count < 2) continue;
                if (vicinal)
                {
                    // Vicinal só entra perto de cidade (performance).
                    bool near = false;
                    foreach (Vector3 p in raw)
                    {
                        int ci;
                        if (DistToNearestCity(p.x, p.z, out ci) < 4500f)
                        { near = true; break; }
                    }
                    if (!near) continue;
                }

                var road = new HighwayRoad
                {
                    Ref = via.@ref ?? "",
                    Name = via.name ?? "",
                    Type = type,
                    Paved = IsPaved(via),
                    Width = WidthFor(type),
                    SpeedLimit = SpeedFor(via),
                };
                road.HalfWidth = road.Width * 0.5f;

                // Reamostra o eixo no espaçamento do tipo de via
                float spacing = SpacingFor(type);
                for (int i = 0; i < raw.Count - 1; i++)
                {
                    Vector3 a = raw[i], b = raw[i + 1];
                    float seg = Vector3.Distance(a, b);
                    int steps = Mathf.Max(1, Mathf.CeilToInt(seg / spacing));
                    for (int st = (i == 0 ? 0 : 1); st <= steps; st++)
                    {
                        float t = (float)st / steps;
                        road.Points.Add(Vector3.Lerp(a, b, t));
                    }
                }
                if (road.Points.Count < 2) continue;

                // Altura crua: relevo regional encostando na cidade
                var prof = new float[road.Points.Count];
                for (int i = 0; i < road.Points.Count; i++)
                {
                    Vector3 p = road.Points[i];
                    int ci;
                    float distCity = DistToNearestCity(p.x, p.z, out ci);
                    float regionalH = RegionalSample(p.x, p.z);
                    float cityH = TerrainHeight.RawSampleFor(
                        CityCatalog.Cities[ci].Slug, p.x, p.z);
                    float t = Mathf.Clamp01((distCity - 2600f) / 1200f);
                    t = t * t * (3f - 2f * t);
                    prof[i] = Mathf.Lerp(cityH, regionalH, t);
                }
                // Suaviza (janela ~200 m, duas passadas) e limita a
                // rampa a 12% nos dois sentidos.
                int win = Mathf.Max(1, Mathf.RoundToInt(100f / spacing));
                for (int pass = 0; pass < 2; pass++)
                {
                    var src = (float[])prof.Clone();
                    for (int i = 0; i < prof.Length; i++)
                    {
                        float sum = 0f;
                        int cnt = 0;
                        for (int k = -win; k <= win; k++)
                        {
                            int j = i + k;
                            if (j < 0 || j >= prof.Length) continue;
                            sum += src[j];
                            cnt++;
                        }
                        prof[i] = sum / cnt;
                    }
                }
                road.Cum = new float[road.Points.Count];
                for (int i = 1; i < road.Points.Count; i++)
                {
                    float d = DistXZ(road.Points[i], road.Points[i - 1]);
                    road.Cum[i] = road.Cum[i - 1] + d;
                    float maxDy = 0.12f * Mathf.Max(d, 1f);
                    prof[i] = Mathf.Clamp(prof[i], prof[i - 1] - maxDy,
                                          prof[i - 1] + maxDy);
                }
                for (int i = road.Points.Count - 2; i >= 0; i--)
                {
                    float d = DistXZ(road.Points[i], road.Points[i + 1]);
                    float maxDy = 0.12f * Mathf.Max(d, 1f);
                    prof[i] = Mathf.Clamp(prof[i], prof[i + 1] - maxDy,
                                          prof[i + 1] + maxDy);
                }
                road.Length = road.Cum[road.Cum.Length - 1];
                for (int i = 0; i < road.Points.Count; i++)
                {
                    Vector3 p = road.Points[i];
                    p.y = prof[i];
                    road.Points[i] = p;
                }
                _roads.Add(road);
            }

            // Grade espacial + km gerados (regra de desenho: fora do
            // miolo de 2,4 km das cidades, onde a rua da cidade já
            // desenha a pista; vicinal só até 4 km da cidade)
            for (int r = 0; r < _roads.Count; r++)
            {
                HighwayRoad road = _roads[r];
                for (int i = 0; i < road.Points.Count; i++)
                {
                    long key = GridKey(road.Points[i].x, road.Points[i].z);
                    List<ProfileRef> cell;
                    if (!_grid.TryGetValue(key, out cell))
                    {
                        cell = new List<ProfileRef>();
                        _grid[key] = cell;
                    }
                    cell.Add(new ProfileRef { Road = r, Pt = i });
                    if (i > 0 && SegmentGenerated(road, i - 1))
                        GeneratedKm += (road.Cum[i] - road.Cum[i - 1]) /
                                       1000f;
                }
                if (road.Ref == "BR-420" || road.Ref == "BA-026")
                    _trafficRoads.Add(road);
            }

            BuildSignsAndShields();
            BuildTrafficLinks();
            Debug.Log(string.Format(
                "[GemeoDigital] Estradas do Vale: {0} vias, {1:0.0} km " +
                "de pista gerada, {2} placas de saída/chegada, " +
                "{3} escudos, tráfego intermunicipal em {4} vias " +
                "(BR-420/BA-026). Mapa © OpenStreetMap contributors (ODbL).",
                _roads.Count, GeneratedKm, _signs.Count, _shields.Count,
                _trafficRoads.Count));
        }

        /// <summary>O trecho i→i+1 é desenhado como rodovia? Dentro
        /// do miolo da cidade quem desenha é a rua da cidade (mesma
        /// pista do OSM, sem duplicar); vicinal longe fica no arquivo.</summary>
        public static bool SegmentGenerated(HighwayRoad road, int i)
        {
            int ci;
            float da = DistToNearestCity(road.Points[i].x,
                                         road.Points[i].z, out ci);
            float db = DistToNearestCity(road.Points[i + 1].x,
                                         road.Points[i + 1].z, out ci);
            if (da < 2400f && db < 2400f) return false;
            if (road.Type == "unclassified" && da > 4000f && db > 4000f)
                return false;
            return true;
        }

        private static void BuildSignsAndShields()
        {
            const float ring = 2800f;
            var accepted = new List<SignPoint>();
            var shieldAccum = new Dictionary<string, float>();
            foreach (HighwayRoad road in _roads)
            {
                bool rodovia = road.Type != "tertiary" &&
                               road.Type != "tertiary_link" &&
                               road.Type != "unclassified";
                for (int i = 0; i < road.Points.Count - 1; i++)
                {
                    Vector3 a = road.Points[i];
                    Vector3 b = road.Points[i + 1];
                    float seg = road.Cum[i + 1] - road.Cum[i];
                    int ci;
                    float distCityA = DistToNearestCity(a.x, a.z, out ci);

                    // Escudo da rodovia a cada ~8 km fora do miolo
                    if (rodovia && road.Ref.Length > 0 &&
                        distCityA > 2400f && SegmentGenerated(road, i))
                    {
                        float acc;
                        shieldAccum.TryGetValue(road.Ref, out acc);
                        acc += seg;
                        if (acc >= 8000f)
                        {
                            acc = 0f;
                            Vector3 dir = b - a;
                            dir.y = 0f;
                            if (dir.sqrMagnitude > 0.01f)
                                _shields.Add(new ShieldPoint
                                {
                                    Position = a,
                                    Dir = dir.normalized,
                                    Ref = road.Ref,
                                });
                        }
                        shieldAccum[road.Ref] = acc;
                    }

                    // Placa no anel de 2,8 km de cada cidade
                    if (!rodovia || !road.Paved) continue;
                    for (int c = 0; c < CityCatalog.Cities.Length; c++)
                    {
                        Vector3 center = CityCenter(c);
                        float da = DistXZ(a, center);
                        float db = DistXZ(b, center);
                        if (!((da < ring && db >= ring) ||
                              (db < ring && da >= ring)))
                            continue;
                        if (distCityA > ring + 400f) continue;
                        Vector3 pos = db >= ring ? b : a;
                        bool dup = false;
                        foreach (SignPoint s in accepted)
                            if (s.CityIndex == c &&
                                DistXZ(s.Position, pos) < 600f)
                            { dup = true; break; }
                        if (dup) continue;

                        Vector3 dir = b - a;
                        dir.y = 0f;
                        if (dir.sqrMagnitude < 0.01f) continue;
                        dir.Normalize();
                        Vector3 outDir = db > da ? dir : -dir;
                        var sign = new SignPoint
                        {
                            Position = pos,
                            OutDir = outDir,
                            CityIndex = c,
                        };
                        var dests = new List<KeyValuePair<float, string>>();
                        for (int o = 0; o < CityCatalog.Cities.Length; o++)
                        {
                            if (o == c) continue;
                            Vector3 to = CityCenter(o) - pos;
                            to.y = 0f;
                            if (to.sqrMagnitude < 1f) continue;
                            float align = Vector3.Dot(to.normalized, outDir);
                            if (align <= 0.15f) continue;
                            float km = DistKm[c, o];
                            int shown = Mathf.Max(2,
                                Mathf.RoundToInt(km - ring / 1000f));
                            dests.Add(new KeyValuePair<float, string>(
                                km, CityCatalog.Cities[o].Name + "  " +
                                    shown + " km"));
                        }
                        dests.Sort(delegate (KeyValuePair<float, string> x,
                                             KeyValuePair<float, string> y)
                        { return x.Key.CompareTo(y.Key); });
                        for (int k = 0; k < dests.Count && k < 3; k++)
                            sign.Destinations.Add(dests[k].Value);
                        accepted.Add(sign);
                        _signs.Add(sign);
                    }
                }
            }
        }

        private static void BuildTrafficLinks()
        {
            // Ponta de via do tráfego continua na via do entroncamento
            // (menos de 50 m, preferindo a mesma rodovia); sem
            // continuação, o carro faz a volta como em rua sem saída.
            for (int i = 0; i < _trafficRoads.Count; i++)
            {
                HighwayRoad road = _trafficRoads[i];
                int link;
                bool entersAtStart;
                FindLink(i, road.Points[0], out link, out entersAtStart);
                road.LinkAtStart = link;
                road.LinkAtStartEntersAtStart = entersAtStart;
                FindLink(i, road.Points[road.Points.Count - 1],
                         out link, out entersAtStart);
                road.LinkAtEnd = link;
                road.LinkAtEndEntersAtStart = entersAtStart;
            }
        }

        private static void FindLink(int selfIndex, Vector3 end,
                                     out int link, out bool entersAtStart)
        {
            link = -1;
            entersAtStart = true;
            float best = 50f;
            float bestSameRef = 50f;
            int bestSameRefLink = -1;
            bool bestSameRefEnters = true;
            for (int j = 0; j < _trafficRoads.Count; j++)
            {
                if (j == selfIndex) continue;
                HighwayRoad other = _trafficRoads[j];
                float dStart = DistXZ(end, other.Points[0]);
                float dEnd = DistXZ(end,
                                    other.Points[other.Points.Count - 1]);
                bool atStart = dStart <= dEnd;
                float d = atStart ? dStart : dEnd;
                if (d >= 50f) continue;
                if (other.Ref == _trafficRoads[selfIndex].Ref)
                {
                    if (d < bestSameRef)
                    {
                        bestSameRef = d;
                        bestSameRefLink = j;
                        bestSameRefEnters = atStart;
                    }
                }
                else if (d < best)
                {
                    best = d;
                    link = j;
                    entersAtStart = atStart;
                }
            }
            if (bestSameRefLink >= 0)
            {
                link = bestSameRefLink;
                entersAtStart = bestSameRefEnters;
            }
        }

        // ---------- consulta de altura/estrada ----------

        private static long GridKey(float x, float z)
        {
            long cx = Mathf.FloorToInt(x / 100f) + 100000;
            long cz = Mathf.FloorToInt(z / 100f) + 100000;
            return cx * 1000000L + cz;
        }

        private static float DistXZ(Vector3 a, Vector3 b)
        {
            float dx = b.x - a.x, dz = b.z - a.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Ponto de perfil mais perto (projeção nos trechos
        /// vizinhos). Devolve distância ao eixo e altura da pista.</summary>
        public static bool NearestProfile(float x, float z, float maxDist,
                                          out float distToAxis,
                                          out float profileHeight,
                                          out HighwayRoad road)
        {
            distToAxis = float.MaxValue;
            profileHeight = 0f;
            road = null;
            long cx = Mathf.FloorToInt(x / 100f) + 100000;
            long cz = Mathf.FloorToInt(z / 100f) + 100000;
            for (long gx = cx - 1; gx <= cx + 1; gx++)
                for (long gz = cz - 1; gz <= cz + 1; gz++)
                {
                    List<ProfileRef> cell;
                    if (!_grid.TryGetValue(gx * 1000000L + gz, out cell))
                        continue;
                    foreach (ProfileRef pr in cell)
                    {
                        HighwayRoad r = _roads[pr.Road];
                        // Trechos ao redor do ponto da grade
                        for (int s = pr.Pt - 1; s <= pr.Pt; s++)
                        {
                            if (s < 0 || s >= r.Points.Count - 1)
                                continue;
                            Vector3 a = r.Points[s];
                            Vector3 b = r.Points[s + 1];
                            float abx = b.x - a.x, abz = b.z - a.z;
                            float len2 = abx * abx + abz * abz;
                            float t = len2 > 0.01f
                                ? Mathf.Clamp01(((x - a.x) * abx +
                                                 (z - a.z) * abz) / len2)
                                : 0f;
                            float px = a.x + abx * t;
                            float pz = a.z + abz * t;
                            float dx = x - px, dz = z - pz;
                            float d = Mathf.Sqrt(dx * dx + dz * dz);
                            if (d < distToAxis)
                            {
                                distToAxis = d;
                                profileHeight = Mathf.Lerp(a.y, b.y, t);
                                road = r;
                            }
                        }
                    }
                }
            return road != null && distToAxis <= maxDist;
        }

        /// <summary>Chão fora das cidades carregadas: bancada da
        /// rodovia (plano na pista, talude até ~40 m do eixo)
        /// misturada no relevo regional.</summary>
        public static float SampleOutsideCities(float x, float z)
        {
            float ground = RegionalSample(x, z);
            float dist, profileH;
            HighwayRoad road;
            if (!NearestProfile(x, z, 60f, out dist, out profileH,
                                out road))
                return ground;
            if (road.Type == "unclassified")
            {
                int ci;
                if (DistToNearestCity(x, z, out ci) > 4000f)
                    return ground; // vicinal longe não é gerada
            }
            float flatR = road.HalfWidth + 2.5f;
            float taludeR = road.HalfWidth + 38f;
            if (dist <= flatR) return profileH;
            if (dist >= taludeR) return ground;
            float t = 1f - (dist - flatR) / (taludeR - flatR);
            t = t * t * (3f - 2f * t);
            return Mathf.Lerp(ground, profileH, t);
        }

        /// <summary>Nome da rodovia sob/perto do jogador (HUD/celular):
        /// código público da via ou nome real do OSM.</summary>
        public static string NearestRoadLabel(float x, float z)
        {
            float dist, profileH;
            HighwayRoad road;
            if (!NearestProfile(x, z, 70f, out dist, out profileH,
                                out road))
                return null;
            if (road.Ref.Length > 0) return road.Ref;
            if (road.Name.Length > 0) return road.Name;
            return null;
        }

        /// <summary>Bancadas das rodovias que cruzam o campo de uma
        /// cidade: a pista de ligação carimba o campo detalhado com
        /// o perfil dela, para a emenda rua×rodovia não ter degrau.</summary>
        public static List<TerrainHeight.RoadBench> HighwayBenchesNear(
            Vector3 center, float ext)
        {
            var benches = new List<TerrainHeight.RoadBench>();
            float lim = ext + 300f;
            foreach (HighwayRoad road in _roads)
            {
                // Recorta trechos contínuos dentro do campo: via
                // longa não carimba a cidade inteira à toa
                List<Vector3> run = null;
                for (int i = 0; i <= road.Points.Count; i++)
                {
                    bool inside = i < road.Points.Count &&
                        Mathf.Abs(road.Points[i].x - center.x) < lim &&
                        Mathf.Abs(road.Points[i].z - center.z) < lim;
                    if (inside)
                    {
                        if (run == null) run = new List<Vector3>();
                        run.Add(road.Points[i]);
                    }
                    else if (run != null)
                    {
                        if (run.Count >= 2)
                            benches.Add(new TerrainHeight.RoadBench
                            {
                                Points = run,
                                HalfWidth = road.HalfWidth,
                                UsePointHeights = true,
                            });
                        run = null;
                    }
                }
            }
            return benches;
        }

        /// <summary>Posição/direção num ponto da via pela distância
        /// acumulada (tráfego intermunicipal).</summary>
        public static void PointAt(HighwayRoad road, float s,
                                   out Vector3 pos, out Vector3 dir)
        {
            s = Mathf.Clamp(s, 0f, road.Length);
            int lo = 0, hi = road.Cum.Length - 1;
            while (lo < hi - 1)
            {
                int mid = (lo + hi) / 2;
                if (road.Cum[mid] <= s) lo = mid;
                else hi = mid;
            }
            Vector3 a = road.Points[lo];
            Vector3 b = road.Points[Mathf.Min(lo + 1,
                                              road.Points.Count - 1)];
            float seg = Mathf.Max(road.Cum[lo + 1] - road.Cum[lo], 0.01f);
            float t = Mathf.Clamp01((s - road.Cum[lo]) / seg);
            pos = Vector3.Lerp(a, b, t);
            dir = b - a;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
            dir.Normalize();
        }
    }
}
