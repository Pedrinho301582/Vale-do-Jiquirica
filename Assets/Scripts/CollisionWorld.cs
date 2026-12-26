using System.Collections.Generic;
using UnityEngine;

namespace GemeoDigital
{
    /// <summary>
    /// Colisão simples e barata com casas/prédios (v0.7): nada de
    /// Rigidbody nem de colliders nas malhas fundidas da cidade.
    /// Cada construção vira um conjunto de PAREDES (segmentos 2D no
    /// plano XZ, com base e topo em Y) guardadas numa grade espacial
    /// (células de 16 m). Andar/dirigir consulta só as paredes da
    /// vizinhança e empurra um círculo (jogador) ou três círculos
    /// ao longo da carroceria (ônibus) para fora — desliza ao longo
    /// da parede em vez de travar, como num simulador de verdade.
    ///
    /// Quem alimenta (costura com o CityBuilder):
    ///  - O Bootstrap já registra TODOS os prédios reais do
    ///    OpenStreetMap (footprint exato do JSON) ao carregar a
    ///    cidade: CollisionWorld.Clear() + AddPolygon(...) por
    ///    prédio, antes do CityBuilder.Build.
    ///  - Casas geradas, prédios de POI (escolas, hospital etc.),
    ///    muros e qualquer caixa orientada: chamar
    ///    CollisionWorld.AddBox(centro, right, forward, meiaLargura,
    ///    meiaProfundidade, baseY, topoY) no momento em que a
    ///    construção é gerada (right/forward unitários no plano XZ,
    ///    centro = centro da caixa no chão). Para muro/portão fino,
    ///    AddWall(a, b, baseY, topoY) com a/b nas pontas.
    ///  - Troca de cidade/qualidade: o Bootstrap chama Clear() antes
    ///    de registrar a cidade nova, então quem gerar construção
    ///    nova só precisa chamar AddBox/AddWall de novo no Build.
    ///
    /// Custo: cidade com ~2 mil prédios = ~10 mil segmentos;
    /// consulta típica olha &lt; 40 segmentos. Sem alocação por
    /// frame (listas reutilizadas, carimbo de visita por parede).
    /// </summary>
    public static class CollisionWorld
    {
        private struct Wall
        {
            public float Ax, Az, Bx, Bz;
            public float BaseY, TopY;
            public int Owner; // cidade dona (streaming da viagem)
        }

        private const float CellSize = 16f;
        private static readonly List<Wall> Walls = new List<Wall>(8192);
        private static readonly Dictionary<long, List<int>> Grid =
            new Dictionary<long, List<int>>();
        private static int[] _seen = new int[8192];
        private static int _seenStamp;
        private static readonly List<int> _query = new List<int>(64);

        // Polígonos fechados registrados (prédio/caixa), só para
        // detectar "nasceu dentro da casa": nesse caso as paredes
        // daquele prédio são ignoradas até sair, em vez de prender
        // o jogador lá dentro para sempre.
        private struct Poly
        {
            public int WallStart, WallCount;
            public int Owner;
            public float BaseY, TopY, MinX, MaxX, MinZ, MaxZ;
            public Vector2[] Points;
        }
        private static readonly List<Poly> Polys = new List<Poly>(2048);
        private static readonly List<int> _skipRanges = new List<int>(8);

        public static int WallCount { get { return Walls.Count; } }

        /// <summary>Cidade dona das próximas paredes registradas
        /// (índice no CityCatalog). Na viagem entre cidades duas
        /// cidades vizinhas coexistem: descarregar uma remove só
        /// as paredes dela (ClearCity), sem apagar a outra.</summary>
        public static int CurrentOwner;

        /// <summary>Cidade ainda construindo no streaming
        /// fatiado (25/12/2026): as paredes dela ja estao
        /// registradas, mas nao colidem ate a cidade aparecer —
        /// nada de parede invisivel na chegada. -1 = nenhuma.</summary>
        public static int InactiveOwner = -1;

        public static void Clear()
        {
            Walls.Clear();
            Grid.Clear();
            Polys.Clear();
        }

        /// <summary>Remove só as paredes/polígonos de uma cidade
        /// que saiu do streaming, remapeando os índices.</summary>
        public static void ClearCity(int owner)
        {
            var remap = new int[Walls.Count];
            var keptWalls = new List<Wall>(Walls.Count);
            for (int i = 0; i < Walls.Count; i++)
            {
                if (Walls[i].Owner == owner) { remap[i] = -1; continue; }
                remap[i] = keptWalls.Count;
                keptWalls.Add(Walls[i]);
            }
            var keptPolys = new List<Poly>(Polys.Count);
            foreach (Poly poly in Polys)
            {
                if (poly.Owner == owner) continue;
                Poly kept = poly;
                kept.WallStart = remap[poly.WallStart];
                keptPolys.Add(kept);
            }
            Walls.Clear();
            Walls.AddRange(keptWalls);
            Polys.Clear();
            Polys.AddRange(keptPolys);
            Grid.Clear();
            for (int i = 0; i < Walls.Count; i++)
                RegisterInGrid(i, Walls[i]);
        }

        private static void RegisterInGrid(int index, Wall wall)
        {
            // Registra nas células que a caixa da parede (com folga
            // de 2 m, maior que qualquer raio de consulta) encosta.
            float minX = Mathf.Min(wall.Ax, wall.Bx) - 2f;
            float maxX = Mathf.Max(wall.Ax, wall.Bx) + 2f;
            float minZ = Mathf.Min(wall.Az, wall.Bz) - 2f;
            float maxZ = Mathf.Max(wall.Az, wall.Bz) + 2f;
            int cx0 = Mathf.FloorToInt(minX / CellSize);
            int cx1 = Mathf.FloorToInt(maxX / CellSize);
            int cz0 = Mathf.FloorToInt(minZ / CellSize);
            int cz1 = Mathf.FloorToInt(maxZ / CellSize);
            for (int cx = cx0; cx <= cx1; cx++)
                for (int cz = cz0; cz <= cz1; cz++)
                {
                    long key = Key(cx, cz);
                    List<int> cell;
                    if (!Grid.TryGetValue(key, out cell))
                    {
                        cell = new List<int>(16);
                        Grid[key] = cell;
                    }
                    cell.Add(index);
                }
        }

        private static long Key(int cx, int cz)
        {
            return ((long)(cx + 100000) << 32) | (uint)(cz + 100000);
        }

        /// <summary>Uma parede reta de a até b (só XZ importa),
        /// sólida entre baseY e topoY.</summary>
        public static void AddWall(Vector3 a, Vector3 b,
                                   float baseY, float topY)
        {
            float dx = b.x - a.x, dz = b.z - a.z;
            if (dx * dx + dz * dz < 0.04f) return; // segmento degenerado
            if (topY <= baseY + 0.2f) return;
            var wall = new Wall
            {
                Ax = a.x, Az = a.z, Bx = b.x, Bz = b.z,
                BaseY = baseY, TopY = topY, Owner = CurrentOwner,
            };
            int index = Walls.Count;
            Walls.Add(wall);
            if (_seen.Length < Walls.Count)
                System.Array.Resize(ref _seen, Walls.Count * 2);
            RegisterInGrid(index, wall);
        }

        /// <summary>Alias com nome óbvio para quem for costurar.</summary>
        public static void AddWallSegment(Vector3 a, Vector3 b,
                                          float baseY, float topY)
        {
            AddWall(a, b, baseY, topY);
        }

        /// <summary>Footprint fechado (prédio real do OSM): uma
        /// parede por aresta do polígono.</summary>
        public static void AddPolygon(IList<Vector3> points,
                                      float baseY, float topY)
        {
            if (points == null || points.Count < 3) return;
            int n = points.Count;
            // Remove o ponto final repetido, se houver.
            Vector3 first = points[0], last = points[n - 1];
            if (n > 3 && Mathf.Abs(first.x - last.x) < 0.01f &&
                Mathf.Abs(first.z - last.z) < 0.01f)
                n--;
            var poly = new Poly
            {
                WallStart = Walls.Count, WallCount = n,
                Owner = CurrentOwner,
                BaseY = baseY, TopY = topY,
                MinX = float.MaxValue, MaxX = float.MinValue,
                MinZ = float.MaxValue, MaxZ = float.MinValue,
                Points = new Vector2[n],
            };
            for (int i = 0; i < n; i++)
            {
                poly.Points[i] = new Vector2(points[i].x, points[i].z);
                poly.MinX = Mathf.Min(poly.MinX, points[i].x);
                poly.MaxX = Mathf.Max(poly.MaxX, points[i].x);
                poly.MinZ = Mathf.Min(poly.MinZ, points[i].z);
                poly.MaxZ = Mathf.Max(poly.MaxZ, points[i].z);
            }
            Polys.Add(poly);
            for (int i = 0; i < n; i++)
                AddWall(points[i], points[(i + 1) % n], baseY, topY);
        }

        /// <summary>Alias com nome óbvio para quem for costurar.</summary>
        public static void AddBuildingPolygon(IList<Vector3> points,
                                              float baseY, float topY)
        {
            AddPolygon(points, baseY, topY);
        }

        /// <summary>Caixa orientada (casa gerada, prédio de POI):
        /// centro no chão, right/forward unitários no plano XZ,
        /// meias-medidas em metros. Vira 4 paredes.</summary>
        public static void AddBox(Vector3 center, Vector3 right,
                                  Vector3 forward, float halfWidth,
                                  float halfDepth, float baseY, float topY)
        {
            Vector3 r = new Vector3(right.x, 0f, right.z);
            Vector3 f = new Vector3(forward.x, 0f, forward.z);
            if (r.sqrMagnitude < 0.001f || f.sqrMagnitude < 0.001f)
                return;
            r = r.normalized * halfWidth;
            f = f.normalized * halfDepth;
            Vector3 c = new Vector3(center.x, 0f, center.z);
            Vector3 p0 = c - r - f, p1 = c + r - f;
            Vector3 p2 = c + r + f, p3 = c - r + f;
            AddPolygon(new[] { p0, p1, p2, p3 }, baseY, topY);
        }

        /// <summary>Alias com nome óbvio para quem for costurar.</summary>
        public static void AddOrientedBox(Vector3 center, Vector3 right,
                                          Vector3 forward, float halfWidth,
                                          float halfDepth, float baseY,
                                          float topY)
        {
            AddBox(center, right, forward, halfWidth, halfDepth,
                   baseY, topY);
        }

        /// <summary>
        /// Empurra um círculo (centro em pos, no plano XZ) para fora
        /// das paredes próximas. prev é a posição antes do passo:
        /// serve para não atravessar parede fina num frame rápido
        /// (se o passo cruzou a parede, volta para o lado de onde
        /// veio). feetY/headY filtram por altura do corpo.
        /// ônibus... (o ônibus usa feetY = chão dele).
        /// Devolve true se encostou em algo; push = deslocamento
        /// total aplicado (para frear o ônibus no impacto).
        /// </summary>
        /// <summary>Ponto dentro da planta de algum predio
        /// registrado? (colocacao dos modelos do pacote da cidade:
        /// arvore/banco nao nasce dentro de casa.)</summary>
        public static bool IsInsideBuilding(float x, float z, float y)
        {
            for (int i = 0; i < Polys.Count; i++)
            {
                Poly poly = Polys[i];
                if (poly.TopY < y + 0.35f || poly.BaseY > y + 2f)
                    continue;
                if (x < poly.MinX || x > poly.MaxX ||
                    z < poly.MinZ || z > poly.MaxZ)
                    continue;
                if (PointInPolygon(x, z, poly.Points)) return true;
            }
            return false;
        }

        public static bool ResolveCircle(ref Vector3 pos, Vector3 prev,
                                         float radius, float feetY,
                                         float headY, out Vector3 push)
        {
            push = Vector3.zero;
            if (Walls.Count == 0) return false;
            bool hit = false;

            // Nasceu (ou foi teleportado) dentro de um prédio?
            // Ignora as paredes dele para poder sair andando.
            _skipRanges.Clear();
            for (int i = 0; i < Polys.Count; i++)
            {
                Poly poly = Polys[i];
                if (poly.Owner == InactiveOwner) continue;
                if (poly.TopY < feetY + 0.35f || poly.BaseY > headY)
                    continue;
                if (prev.x < poly.MinX || prev.x > poly.MaxX ||
                    prev.z < poly.MinZ || prev.z > poly.MaxZ)
                    continue;
                if (!PointInPolygon(prev.x, prev.z, poly.Points))
                    continue;
                _skipRanges.Add(poly.WallStart);
                _skipRanges.Add(poly.WallStart + poly.WallCount);
            }

            // 3 passadas: canto de casa (duas paredes) resolve sem
            // ficar vibrando entre elas.
            for (int pass = 0; pass < 3; pass++)
            {
                CollectNearby(pos.x, pos.z);
                bool movedThisPass = false;
                for (int q = 0; q < _query.Count; q++)
                {
                    int wallIndex = _query[q];
                    bool skip = false;
                    for (int sIdx = 0; sIdx + 1 < _skipRanges.Count;
                         sIdx += 2)
                        if (wallIndex >= _skipRanges[sIdx] &&
                            wallIndex < _skipRanges[sIdx + 1])
                        { skip = true; break; }
                    if (skip) continue;
                    Wall w = Walls[wallIndex];
                    if (w.Owner == InactiveOwner) continue;
                    if (w.TopY < feetY + 0.35f || w.BaseY > headY)
                        continue;

                    float ex = w.Bx - w.Ax, ez = w.Bz - w.Az;
                    float len2 = ex * ex + ez * ez;
                    float t = ((pos.x - w.Ax) * ex +
                               (pos.z - w.Az) * ez) / len2;
                    t = Mathf.Clamp01(t);
                    float cx = w.Ax + ex * t, cz = w.Az + ez * t;
                    float dx = pos.x - cx, dz = pos.z - cz;
                    float dist2 = dx * dx + dz * dz;

                    // Cruzou a parede neste passo? (sinais opostos e
                    // projeção dentro do segmento) — volta p/ o lado
                    // de origem, encostado na parede.
                    float invLen = 1f / Mathf.Sqrt(len2);
                    float nx = -ez * invLen, nz = ex * invLen;
                    float sidePrev = (prev.x - w.Ax) * nx +
                                     (prev.z - w.Az) * nz;
                    float sideNow = (pos.x - w.Ax) * nx +
                                    (pos.z - w.Az) * nz;
                    float tPrev = ((prev.x - w.Ax) * ex +
                                   (prev.z - w.Az) * ez) / len2;
                    // Só trata como travessia se antes do passo já
                    // estava livre da parede (senão estava dentro/
                    // sobreposto e precisa poder sair).
                    if (sidePrev * sideNow < 0f &&
                        tPrev > -0.05f && tPrev < 1.05f &&
                        Mathf.Abs(sidePrev) >= radius * 0.95f)
                    {
                        float sign = sidePrev > 0f ? 1f : -1f;
                        float target = sign * radius;
                        float delta = target - sideNow;
                        pos.x += nx * delta;
                        pos.z += nz * delta;
                        push.x += nx * delta;
                        push.z += nz * delta;
                        hit = true;
                        movedThisPass = true;
                        continue;
                    }

                    if (dist2 >= radius * radius) continue;
                    float dist = Mathf.Sqrt(dist2);
                    float px, pz;
                    if (dist > 0.0001f)
                    {
                        px = dx / dist;
                        pz = dz / dist;
                    }
                    else
                    {
                        // Centro exatamente sobre a parede: sai pelo
                        // lado de onde veio.
                        float sign = sidePrev >= 0f ? 1f : -1f;
                        px = nx * sign;
                        pz = nz * sign;
                    }
                    float amount = radius - dist;
                    pos.x += px * amount;
                    pos.z += pz * amount;
                    push.x += px * amount;
                    push.z += pz * amount;
                    hit = true;
                    movedThisPass = true;
                }
                if (!movedThisPass) break;
            }
            return hit;
        }

        /// <summary>
        /// Veículo como 3 círculos ao longo do comprimento (frente,
        /// meio, traseira) — cobre os cantos do ônibus sem física
        /// pesada e deixa ele deslizar raspando na parede.
        /// pos é o centro do veículo no chão; yaw em graus.
        /// </summary>
        public static bool ResolveVehicle(ref Vector3 pos, Vector3 prev,
                                          float yawDegrees,
                                          float halfWidth, float halfLength,
                                          float baseY, float topY,
                                          out Vector3 push)
        {
            push = Vector3.zero;
            if (Walls.Count == 0) return false;
            Quaternion rot = Quaternion.Euler(0f, yawDegrees, 0f);
            Vector3 forward = rot * Vector3.forward;
            float radius = halfWidth + 0.06f;
            float offset = Mathf.Max(0f, halfLength - radius * 0.82f);
            bool hit = false;
            // Duas passadas p/ os três círculos concordarem no canto.
            for (int pass = 0; pass < 2; pass++)
                for (int i = -1; i <= 1; i++)
                {
                    Vector3 center = pos + forward * (offset * i);
                    Vector3 centerPrev = prev + forward * (offset * i);
                    Vector3 p;
                    if (ResolveCircle(ref center, centerPrev, radius,
                                      baseY, topY, out p))
                    {
                        pos += p;
                        push += p;
                        hit = true;
                    }
                }
            return hit;
        }

        private static bool PointInPolygon(float x, float z,
                                           Vector2[] points)
        {
            bool inside = false;
            for (int i = 0, j = points.Length - 1;
                 i < points.Length; j = i++)
            {
                float xi = points[i].x, zi = points[i].y;
                float xj = points[j].x, zj = points[j].y;
                if ((zi > z) != (zj > z) &&
                    x < (xj - xi) * (z - zi) / (zj - zi) + xi)
                    inside = !inside;
            }
            return inside;
        }

        private static void CollectNearby(float x, float z)
        {
            _query.Clear();
            _seenStamp++;
            if (_seenStamp == int.MaxValue)
            {
                System.Array.Clear(_seen, 0, _seen.Length);
                _seenStamp = 1;
            }
            int cx = Mathf.FloorToInt(x / CellSize);
            int cz = Mathf.FloorToInt(z / CellSize);
            for (int ix = cx - 1; ix <= cx + 1; ix++)
                for (int iz = cz - 1; iz <= cz + 1; iz++)
                {
                    List<int> cell;
                    if (!Grid.TryGetValue(Key(ix, iz), out cell))
                        continue;
                    for (int i = 0; i < cell.Count; i++)
                    {
                        int index = cell[i];
                        if (_seen[index] == _seenStamp) continue;
                        _seen[index] = _seenStamp;
                        _query.Add(index);
                    }
                }
        }
    }
}
