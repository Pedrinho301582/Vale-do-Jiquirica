using System;
using System.Collections.Generic;
using UnityEngine;

namespace GemeoDigital
{
    /// <summary>
    /// Mundo da viagem entre cidades no Unity (25/12/2026): terreno
    /// regional, pistas das rodovias de ligação com acostamento,
    /// faixas, balizadores, placas de destino/chegada, escudos da
    /// via, vegetação nas margens e tráfego intermunicipal — tudo
    /// em blocos de 2 km construídos sob demanda ao redor do
    /// jogador e descartados longe (streaming/cull para o Moto G60,
    /// qualidade máxima padrão sem carregar o Vale inteiro).
    ///
    /// A cidade detalhada continua sendo do CityBuilder; aqui fora
    /// do miolo urbano quem manda é o traçado real do
    /// OpenStreetMap (ValeWorld). Nenhum atalho: para chegar a
    /// outra cidade, viaja-se pela estrada, como na vida real.
    /// </summary>
    public class EstradasSystem : MonoBehaviour
    {
        private const float Cell = 2000f;

        private Bootstrap _boot;
        private bool _ready;
        private float _streamTimer;
        private readonly Dictionary<long, GameObject> _roadChunks =
            new Dictionary<long, GameObject>();
        private readonly Dictionary<long, GameObject> _terrainChunks =
            new Dictionary<long, GameObject>();
        private readonly List<long> _roadQueue = new List<long>();
        private readonly List<long> _terrainQueue = new List<long>();
        private int _roadQueueIndex;
        private int _terrainQueueIndex;
        // Buffers reusados do streaming (25/12/2026): a checagem
        // de 0,5 s nao aloca lista/hash novos a cada vez.
        private static readonly List<KeyValuePair<float, long>>
            _wantedBuffer = new List<KeyValuePair<float, long>>();
        private static readonly HashSet<long> _wantedSetBuffer =
            new HashSet<long>();
        private static readonly List<long> _removeBuffer =
            new List<long>();

        // Tráfego intermunicipal genérico (sem marca/modelo real)
        private class Agent
        {
            public GameObject Car;
            public Transform CarTransform;
            public CarVisual Visual;
            public ValeWorld.HighwayRoad Road;
            public float S;          // distância acumulada na via
            public int Dir;          // +1/-1 no sentido do traçado
            public float Speed;
            public float Cruise;
            public float HalfLength;
            public bool IsMotorcycle;
        }
        private readonly List<Agent> _agents = new List<Agent>();

        private float RoadRadius
        {
            get
            {
                if (_boot == null) return 3200f;
                return _boot.Quality == QualityLevel.Alta ? 4200f
                    : _boot.Quality == QualityLevel.Normal ? 3200f
                    : 2200f;
            }
        }

        private float TerrainRadius
        {
            get
            {
                if (_boot == null) return 5500f;
                return _boot.Quality == QualityLevel.Alta ? 7000f
                    : _boot.Quality == QualityLevel.Normal ? 5500f
                    : 4000f;
            }
        }

        private float TerrainStep
        {
            get
            {
                if (_boot == null) return 60f;
                return _boot.Quality == QualityLevel.Alta ? 50f
                    : _boot.Quality == QualityLevel.Normal ? 60f
                    : 80f;
            }
        }

        public void Init(Bootstrap boot)
        {
            _boot = boot;
            _ready = ValeWorld.HasData;
            SpawnTraffic();
            _streamTimer = 0f;
        }

        /// <summary>Troca de qualidade: descarta blocos e tráfego e
        /// reconstrói nos novos raios, sem mover o jogador.</summary>
        public void RefreshQuality()
        {
            foreach (KeyValuePair<long, GameObject> pair in _roadChunks)
                if (pair.Value != null) Destroy(pair.Value);
            foreach (KeyValuePair<long, GameObject> pair in _terrainChunks)
                if (pair.Value != null) Destroy(pair.Value);
            _roadChunks.Clear();
            _terrainChunks.Clear();
            _roadQueue.Clear();
            _terrainQueue.Clear();
            _roadQueueIndex = 0;
            _terrainQueueIndex = 0;
            if (_ready) SpawnTraffic();
            _streamTimer = 0f;
        }

        private Vector3 FocusPosition()
        {
            if (DriveSystem.IsDriving) return DriveSystem.BusPosition;
            if (_boot != null && _boot.Player != null)
                return _boot.Player.transform.position;
            return Vector3.zero;
        }

        private void Update()
        {
            if (!_ready) return;
            _streamTimer -= Time.deltaTime;
            if (_streamTimer <= 0f)
            {
                _streamTimer = 0.5f;
                UpdateStreaming();
            }
            // Constrói no máximo um bloco de cada tipo por frame:
            // a viagem não engasga com o Vale inteiro de uma vez.
            // Indice em vez de RemoveAt(0) (deslocava a fila toda).
            if (_terrainQueueIndex < _terrainQueue.Count)
            {
                long key = _terrainQueue[_terrainQueueIndex++];
                if (!_terrainChunks.ContainsKey(key))
                    _terrainChunks[key] = BuildTerrainChunk(key);
            }
            if (_roadQueueIndex < _roadQueue.Count)
            {
                long key = _roadQueue[_roadQueueIndex++];
                if (!_roadChunks.ContainsKey(key))
                    _roadChunks[key] = BuildRoadChunk(key);
            }
            UpdateTraffic(Mathf.Min(Time.deltaTime, 0.05f));
        }

        private static long CellKey(int cx, int cz)
        {
            return ((long)(cx + 100000) << 32) | (uint)(cz + 100000);
        }

        private static void CellCoords(long key, out int cx, out int cz)
        {
            cx = (int)(key >> 32) - 100000;
            cz = (int)(key & 0xffffffffL) - 100000;
        }

        private void UpdateStreaming()
        {
            Vector3 focus = FocusPosition();
            UpdateChunkSet(focus, RoadRadius, _roadChunks, _roadQueue,
                           ref _roadQueueIndex);
            UpdateChunkSet(focus, TerrainRadius, _terrainChunks,
                           _terrainQueue, ref _terrainQueueIndex);
        }

        private static void UpdateChunkSet(Vector3 focus, float radius,
            Dictionary<long, GameObject> chunks, List<long> queue,
            ref int queueIndex)
        {
            int ccx = Mathf.FloorToInt(focus.x / Cell);
            int ccz = Mathf.FloorToInt(focus.z / Cell);
            int cells = Mathf.CeilToInt(radius / Cell);
            List<KeyValuePair<float, long>> wanted = _wantedBuffer;
            wanted.Clear();
            for (int cx = ccx - cells; cx <= ccx + cells; cx++)
                for (int cz = ccz - cells; cz <= ccz + cells; cz++)
                {
                    float centerX = (cx + 0.5f) * Cell;
                    float centerZ = (cz + 0.5f) * Cell;
                    float dx = centerX - focus.x;
                    float dz = centerZ - focus.z;
                    float distSq = dx * dx + dz * dz;
                    // Bloco entra se o canto mais perto está no raio
                    float limit = radius + Cell * 0.72f;
                    if (distSq > limit * limit) continue;
                    wanted.Add(new KeyValuePair<float, long>(
                        distSq, CellKey(cx, cz)));
                }
            wanted.Sort(delegate (KeyValuePair<float, long> a,
                                  KeyValuePair<float, long> b)
            { return a.Key.CompareTo(b.Key); });

            HashSet<long> wantedSet = _wantedSetBuffer;
            wantedSet.Clear();
            queue.Clear();
            queueIndex = 0;
            foreach (KeyValuePair<float, long> w in wanted)
            {
                wantedSet.Add(w.Value);
                if (!chunks.ContainsKey(w.Value))
                    queue.Add(w.Value);
            }
            // Descarta o que ficou longe (com folga de um bloco para
            // não ficar construindo/destruindo na fronteira)
            List<long> remove = _removeBuffer;
            remove.Clear();
            foreach (KeyValuePair<long, GameObject> pair in chunks)
            {
                if (wantedSet.Contains(pair.Key)) continue;
                int cx, cz;
                CellCoords(pair.Key, out cx, out cz);
                float dx = (cx + 0.5f) * Cell - focus.x;
                float dz = (cz + 0.5f) * Cell - focus.z;
                float limit = radius + Cell + Cell * 0.72f;
                if (dx * dx + dz * dz > limit * limit)
                    remove.Add(pair.Key);
            }
            foreach (long key in remove)
            {
                if (chunks[key] != null) Destroy(chunks[key]);
                chunks.Remove(key);
            }
        }

        // ---------- terreno regional ----------

        private GameObject BuildTerrainChunk(long key)
        {
            int cx, cz;
            CellCoords(key, out cx, out cz);
            float x0 = cx * Cell, z0 = cz * Cell;
            float step = TerrainStep;
            int n = Mathf.RoundToInt(Cell / step);
            var heights = new float[(n + 1) * (n + 1)];
            for (int iz = 0; iz <= n; iz++)
                for (int ix = 0; ix <= n; ix++)
                {
                    float x = x0 + ix * step;
                    float z = z0 + iz * step;
                    float h = ValeWorld.SampleOutsideCities(x, z);
                    // Por baixo do terreno detalhado da cidade
                    // carregada, o regional desce e não briga com ele
                    float fieldH, fieldDist;
                    if (TerrainHeight.TryFieldSample(x, z, out fieldH,
                                                     out fieldDist) &&
                        fieldDist < 4000f)
                    {
                        // Desce 2 m sob a cidade e volta a encostar
                        // no campo na emenda (3900-4000 m), sem degrau
                        // nem faixa furada entre os dois terrenos.
                        float under = fieldDist < 3900f ? 2.0f
                            : 2.0f * (4000f - fieldDist) / 100f;
                        h = Mathf.Min(h, fieldH - under);
                    }
                    heights[iz * (n + 1) + ix] = h;
                }

            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            var index = new Dictionary<int, int>();
            Func<int, int, int> vertex = delegate (int ix, int iz)
            {
                int k = iz * (n + 1) + ix;
                int idx;
                if (index.TryGetValue(k, out idx)) return idx;
                float x = x0 + ix * step;
                float z = z0 + iz * step;
                float h = heights[k];
                float hx0 = heights[iz * (n + 1) + Mathf.Max(ix - 1, 0)];
                float hx1 = heights[iz * (n + 1) + Mathf.Min(ix + 1, n)];
                float hz0 = heights[Mathf.Max(iz - 1, 0) * (n + 1) + ix];
                float hz1 = heights[Mathf.Min(iz + 1, n) * (n + 1) + ix];
                var normal = new Vector3(-(hx1 - hx0) / (2f * step), 1f,
                                         -(hz1 - hz0) / (2f * step));
                normal.Normalize();
                float slope = Mathf.Sqrt(
                    Mathf.Pow((hx1 - hx0) / (2f * step), 2f) +
                    Mathf.Pow((hz1 - hz0) / (2f * step), 2f));
                idx = verts.Count;
                index[k] = idx;
                verts.Add(new Vector3(x, h, z));
                normals.Add(normal);
                colors.Add(RegionalColor(x, z, h, slope));
                uvs.Add(new Vector2(x, z) * 0.14f);
                return idx;
            };
            for (int iz = 0; iz < n; iz++)
                for (int ix = 0; ix < n; ix++)
                {
                    int p00 = vertex(ix, iz);
                    int p01 = vertex(ix, iz + 1);
                    int p11 = vertex(ix + 1, iz + 1);
                    int p10 = vertex(ix + 1, iz);
                    tris.Add(p00); tris.Add(p01); tris.Add(p11);
                    tris.Add(p00); tris.Add(p11); tris.Add(p10);
                }

            var mesh = new Mesh();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            mesh.UploadMeshData(true); // estatico: so GPU
            var go = new GameObject("TerrenoRegional_" + cx + "_" + cz);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = MaterialFactory.RegionalGrass;
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            return go;
        }

        private static Color RegionalColor(float x, float z, float h,
                                           float slope)
        {
            // Pasto/mata/roça do Vale, mesma família de cores do
            // terreno da cidade (textura de mato multiplica).
            float noise = Mathf.PerlinNoise(x * 0.004f + 13.7f,
                                            z * 0.004f + 7.3f);
            float noise2 = Mathf.PerlinNoise(x * 0.02f + 3.1f,
                                             z * 0.02f + 9.4f);
            Color pasture = new Color(0.52f, 0.80f, 0.38f);
            Color dry = new Color(0.98f, 0.84f, 0.42f);
            Color forest = new Color(0.24f, 0.52f, 0.27f);
            Color dirt = new Color(0.74f, 0.56f, 0.38f);
            Color rock = new Color(0.58f, 0.55f, 0.52f);
            Color col = Color.Lerp(pasture, dry,
                                   Mathf.Clamp01((noise - 0.35f) * 1.8f));
            float forestAmt = Mathf.Clamp01((slope - 0.18f) * 2.2f) * 0.8f
                            + Mathf.Clamp01((h - 60f) / 160f) * 0.30f;
            col = Color.Lerp(col, forest, Mathf.Clamp01(forestAmt));
            int ci;
            float distCity = ValeWorld.DistToNearestCity(x, z, out ci);
            if (slope < 0.30f && distCity > 900f)
            {
                int cellX = Mathf.FloorToInt((x + 4000f) / 110f);
                int cellZ = Mathf.FloorToInt((z + 4000f) / 110f);
                int hash = (cellX * 73856093) ^ (cellZ * 19349663);
                float pick = ((hash & 0x7fffffff) % 100) / 100f;
                Color crop = pick < 0.30f ? new Color(0.40f, 0.72f, 0.34f)
                           : pick < 0.52f ? new Color(0.78f, 0.82f, 0.36f)
                           : pick < 0.70f ? new Color(0.80f, 0.60f, 0.40f)
                           : pick < 0.86f ? dry : pasture;
                float cropAmt = Mathf.Clamp01((distCity - 900f) / 600f) *
                                0.75f *
                                Mathf.Clamp01((0.30f - slope) * 4f);
                col = Color.Lerp(col, crop, cropAmt);
            }
            col = Color.Lerp(col, dirt,
                             Mathf.Clamp01((slope - 0.55f) * 2.0f));
            col = Color.Lerp(col, rock,
                             Mathf.Clamp01((slope - 0.95f) * 2.0f));
            return col * (0.88f + noise2 * 0.24f);
        }

        // ---------- pistas, margens, placas ----------

        private class ChunkBuilders
        {
            public readonly MeshBuilder Asphalt =
                new MeshBuilder { UvScale = 0.22f };
            public readonly MeshBuilder Gravel =
                new MeshBuilder { UvScale = 0.30f };
            public readonly MeshBuilder Dirt =
                new MeshBuilder { UvScale = 0.20f };
            public readonly MeshBuilder Plain = new MeshBuilder();
            public readonly MeshBuilder Bark =
                new MeshBuilder { UvScale = 0.5f };
            public readonly MeshBuilder Foliage = new MeshBuilder();
            public readonly MeshBuilder Plaster =
                new MeshBuilder { UvScale = 0.28f };
            public readonly MeshBuilder Roof =
                new MeshBuilder { UvScale = 0.42f };

            public void BuildAll(Transform root)
            {
                Asphalt.BuildInto(root, "PistaRodovia",
                                  MaterialFactory.HighwayAsphalt,
                                  false, true);
                Gravel.BuildInto(root, "Acostamento",
                                 MaterialFactory.GravelShoulder,
                                 false, true);
                Dirt.BuildInto(root, "TaludeTerra",
                               MaterialFactory.Dirt, false, true);
                Plain.BuildInto(root, "MargensPlacas",
                                MaterialFactory.Plain, true, true);
                Bark.BuildInto(root, "TroncosEstrada",
                               MaterialFactory.Bark, true, true);
                Foliage.BuildInto(root, "CapimEstrada",
                                  MaterialFactory.Foliage, false, false);
                Plaster.BuildInto(root, "CasasBeiraEstrada",
                                  MaterialFactory.Plaster, true, true);
                Roof.BuildInto(root, "TelhadosBeiraEstrada",
                               MaterialFactory.RoofTiles, true, true);
            }
        }

        private GameObject BuildRoadChunk(long key)
        {
            int cx, cz;
            CellCoords(key, out cx, out cz);
            float x0 = cx * Cell, z0 = cz * Cell;
            var root = new GameObject("Estradas_" + cx + "_" + cz);
            root.transform.SetParent(transform, false);
            var b = new ChunkBuilders();
            bool alta = _boot != null &&
                        _boot.Quality == QualityLevel.Alta;
            bool leve = _boot != null &&
                        _boot.Quality == QualityLevel.Leve;

            foreach (ValeWorld.HighwayRoad road in ValeWorld.Roads)
            {
                // Atalho: via inteira longe deste bloco
                bool touches = false;
                for (int i = 0; i < road.Points.Count; i += 4)
                {
                    Vector3 p = road.Points[i];
                    if (p.x >= x0 - 300f && p.x < x0 + Cell + 300f &&
                        p.z >= z0 - 300f && p.z < z0 + Cell + 300f)
                    { touches = true; break; }
                }
                if (!touches) continue;

                bool rodovia = road.Type != "tertiary" &&
                               road.Type != "tertiary_link" &&
                               road.Type != "unclassified";
                float vegStep = (rodovia ? 34f
                                : road.Type == "unclassified" ? 55f : 44f)
                                * (leve ? 1.7f : alta ? 1f : 1.3f);
                float vegAccum = vegStep * 0.5f;
                float delineatorAccum = 50f;
                float houseAccum = 400f;

                for (int i = 0; i < road.Points.Count - 1; i++)
                {
                    Vector3 a = road.Points[i];
                    Vector3 c = road.Points[i + 1];
                    float midX = (a.x + c.x) * 0.5f;
                    float midZ = (a.z + c.z) * 0.5f;
                    if (midX < x0 || midX >= x0 + Cell ||
                        midZ < z0 || midZ >= z0 + Cell)
                        continue;
                    if (!ValeWorld.SegmentGenerated(road, i)) continue;
                    float seg = road.Cum[i + 1] - road.Cum[i];
                    BuildSegment(b, road, a, c, rodovia);

                    vegAccum += seg;
                    if (vegAccum >= vegStep)
                    {
                        vegAccum = 0f;
                        BuildVegetation(b, road, a, c, rodovia, leve);
                    }
                    if (rodovia && road.Paved)
                    {
                        delineatorAccum += seg;
                        if (delineatorAccum >= 100f)
                        {
                            delineatorAccum = 0f;
                            BuildDelineators(b, road, a, c);
                        }
                    }
                    if (!leve)
                    {
                        // Casa de beira de estrada com vida
                        // (25/12): tambem na rodovia, mais
                        // espacada e recuada que na vicinal.
                        houseAccum += seg;
                        float houseStep = rodovia ? 1500f : 900f;
                        if (houseAccum >= houseStep)
                        {
                            houseAccum = 0f;
                            BuildRoadsideHouse(b, road, a, c, rodovia);
                        }
                    }
                }
            }

            foreach (ValeWorld.SignPoint sign in ValeWorld.Signs)
                if (sign.Position.x >= x0 &&
                    sign.Position.x < x0 + Cell &&
                    sign.Position.z >= z0 &&
                    sign.Position.z < z0 + Cell)
                    BuildSign(b, root.transform, sign);
            foreach (ValeWorld.ShieldPoint shield in ValeWorld.Shields)
                if (shield.Position.x >= x0 &&
                    shield.Position.x < x0 + Cell &&
                    shield.Position.z >= z0 &&
                    shield.Position.z < z0 + Cell)
                    BuildShield(b, root.transform, shield);

            b.BuildAll(root.transform);
            return root;
        }

        private static Vector3 SideOf(Vector3 a, Vector3 c)
        {
            Vector3 dir = c - a;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return Vector3.right;
            dir.Normalize();
            return new Vector3(dir.z, 0f, -dir.x);
        }

        private static void BuildSegment(ChunkBuilders b,
            ValeWorld.HighwayRoad road, Vector3 a, Vector3 c,
            bool rodovia)
        {
            Vector3 side = SideOf(a, c);
            float half = road.HalfWidth;
            // Seção transversal: talude, acostamento, borda, eixo
            // (com abaulamento), borda, acostamento, talude.
            float[] offsets =
            {
                -(half + 7f), -(half + 1.6f), -half, 0f,
                half, half + 1.6f, half + 7f
            };
            var pa = new Vector3[offsets.Length];
            var pc = new Vector3[offsets.Length];
            for (int k = 0; k < offsets.Length; k++)
            {
                pa[k] = CrossPoint(a, side, offsets[k], half);
                pc[k] = CrossPoint(c, side, offsets[k], half);
            }
            MeshBuilder piste = road.Paved ? b.Asphalt : b.Gravel;
            Color pisteTint = road.Paved
                ? new Color(0.72f, 0.72f, 0.76f)
                : new Color(0.95f, 0.88f, 0.78f);
            // Taludes de corte/aterro em terra
            AddStrip(b.Dirt, pa[0], pa[1], pc[1], pc[0],
                     new Color(0.80f, 0.72f, 0.55f));
            AddStrip(b.Dirt, pa[5], pa[6], pc[6], pc[5],
                     new Color(0.80f, 0.72f, 0.55f));
            // Acostamento de cascalho
            AddStrip(b.Gravel, pa[1], pa[2], pc[2], pc[1],
                     new Color(0.92f, 0.88f, 0.80f));
            AddStrip(b.Gravel, pa[4], pa[5], pc[5], pc[4],
                     new Color(0.92f, 0.88f, 0.80f));
            // Pista
            AddStrip(piste, pa[2], pa[3], pc[3], pc[2], pisteTint);
            AddStrip(piste, pa[3], pa[4], pc[4], pc[3],
                     pisteTint * 0.97f);

            if (!road.Paved) return;
            // Faixas: bordo branco contínuo; eixo duplo amarelo na
            // rodovia, tracejado branco na terciária.
            Color edge = new Color(0.92f, 0.92f, 0.90f);
            AddLine(b, a, c, side, -(half - 0.35f), 0.15f, edge);
            AddLine(b, a, c, side, half - 0.35f, 0.15f, edge);
            if (rodovia)
            {
                Color yellow = new Color(0.95f, 0.75f, 0.15f);
                AddLine(b, a, c, side, -0.20f, 0.12f, yellow);
                AddLine(b, a, c, side, 0.20f, 0.12f, yellow);
            }
            else
            {
                float s0 = road.Cum[0];
                float along = Vector3.Distance(a, road.Points[0]);
                if (((along + s0) % 12f) < 7f)
                    AddLine(b, a, c, side, 0f, 0.14f, edge * 0.95f);
            }
        }

        private static Vector3 CrossPoint(Vector3 axis, Vector3 side,
                                          float offset, float half)
        {
            Vector3 p = axis + side * offset;
            float ao = Mathf.Abs(offset);
            if (ao <= half)
                p.y = axis.y + 0.07f +
                      0.05f * (1f - ao / Mathf.Max(half, 0.01f));
            else if (ao <= half + 1.6f)
                p.y = axis.y + 0.02f;
            else
                p.y = TerrainHeight.Sample(p.x, p.z) - 0.05f;
            return p;
        }

        private static void AddStrip(MeshBuilder builder,
            Vector3 a0, Vector3 a1, Vector3 c1, Vector3 c0, Color color)
        {
            builder.AddQuad(a0, a1, c1, c0, color, Vector3.up);
        }

        private static void AddLine(ChunkBuilders b, Vector3 a, Vector3 c,
            Vector3 side, float offset, float width, Color color)
        {
            float hw = width * 0.5f;
            Vector3 a0 = a + side * (offset - hw);
            Vector3 a1 = a + side * (offset + hw);
            Vector3 c0 = c + side * (offset - hw);
            Vector3 c1 = c + side * (offset + hw);
            a0.y = a.y + 0.13f;
            a1.y = a.y + 0.13f;
            c0.y = c.y + 0.13f;
            c1.y = c.y + 0.13f;
            b.Plain.AddQuad(a0, a1, c1, c0, color, Vector3.up);
        }

        private static float HashFrac(float x, float z, int side, int salt)
        {
            unchecked
            {
                uint h = (uint)Mathf.RoundToInt(x) * 374761393u
                       + (uint)Mathf.RoundToInt(z) * 668265263u
                       + (uint)side * 2246822519u
                       + (uint)salt * 3266489917u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h >> 8) & 0xffffffu) / 16777216f;
            }
        }

        private static readonly Color[] LeafTones =
        {
            new Color(0.14f, 0.40f, 0.17f),
            new Color(0.22f, 0.54f, 0.21f),
            new Color(0.36f, 0.66f, 0.26f),
            new Color(0.42f, 0.56f, 0.22f),
        };

        private static void BuildVegetation(ChunkBuilders b,
            ValeWorld.HighwayRoad road, Vector3 a, Vector3 c,
            bool rodovia, bool leve)
        {
            Vector3 side = SideOf(a, c);
            int ci;
            if (ValeWorld.DistToNearestCity(a.x, a.z, out ci) < 2600f)
                return; // miolo: árvore de calçada já existe na cidade
            for (int s = -1; s <= 1; s += 2)
            {
                float fSkip = HashFrac(a.x, a.z, s, 1);
                if (fSkip >= 0.35f) // 35% de clareira, como no PC
                {
                    float fOff = HashFrac(a.x, a.z, s, 2);
                    float fType = HashFrac(a.x, a.z, s, 3);
                    float off = road.HalfWidth + 14f + fOff * 26f;
                    Vector3 q = a + side * (s * off);
                    float dist, profileH;
                    ValeWorld.HighwayRoad nearRoad;
                    bool nearPiste = ValeWorld.NearestProfile(
                        q.x, q.z, 9f, out dist, out profileH, out nearRoad);
                    if (!nearPiste)
                    {
                        q.y = TerrainHeight.Sample(q.x, q.z);
                        Color leaf = LeafTones[
                            (int)(HashFrac(a.x, a.z, s, 5) *
                                  LeafTones.Length) % LeafTones.Length];
                        if (fType < 0.50f)
                            BuildTree(b, q, 1f, leaf, a, s);
                        else if (fType < 0.82f)
                            b.Plain.AddSphereScaled(
                                q + Vector3.up * 0.8f,
                                new Vector3(1.5f, 1.0f, 1.5f),
                                7, 5, leaf);
                        else
                            BuildTree(b, q, 1.6f, leaf, a, s);
                    }
                }
                if (!leve && rodovia &&
                    HashFrac(a.x, a.z, s, 4) < 0.45f)
                {
                    Vector3 q = a + side * (s * (road.HalfWidth + 3.2f));
                    q.y = TerrainHeight.Sample(q.x, q.z);
                    BuildGrassTuft(b, q, a, s);
                }
            }
        }

        private static void BuildTree(ChunkBuilders b, Vector3 basePos,
            float scale, Color leaf, Vector3 seedPos, int side)
        {
            float trunkH = (2.4f + HashFrac(seedPos.x, seedPos.z, side, 6) *
                            1.4f) * scale;
            b.Bark.AddCylinder(basePos + Vector3.down * 0.2f,
                               0.20f * scale, trunkH + 0.2f, 6,
                               new Color(0.50f, 0.38f, 0.28f),
                               0.13f * scale);
            Vector3 crown = basePos + Vector3.up * (trunkH + 1.5f * scale);
            float r = (2.1f + HashFrac(seedPos.x, seedPos.z, side, 7) *
                       1.1f) * scale;
            b.Plain.AddSphereScaled(crown, new Vector3(r, r * 0.78f, r),
                                    8, 6, leaf);
            b.Plain.AddSphereScaled(
                crown + new Vector3(r * 0.45f, r * 0.42f, r * 0.2f),
                new Vector3(r * 0.62f, r * 0.5f, r * 0.62f),
                7, 5, leaf * 1.10f);
        }

        private static void BuildGrassTuft(ChunkBuilders b, Vector3 pos,
                                           Vector3 seedPos, int side)
        {
            float h = 0.55f + HashFrac(seedPos.x, seedPos.z, side, 8) *
                      0.4f;
            Color col = new Color(0.45f, 0.72f, 0.30f);
            for (int k = 0; k < 3; k++)
            {
                float ang = k * Mathf.PI / 3f +
                            HashFrac(seedPos.x, seedPos.z, side, 9) * 3f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f,
                                          Mathf.Sin(ang)) * 0.45f;
                b.Foliage.AddQuad(pos - dir, pos + dir,
                                  pos + dir * 0.4f + Vector3.up * h,
                                  pos - dir * 0.4f + Vector3.up * h,
                                  col, Vector3.up);
            }
        }

        private static void BuildDelineators(ChunkBuilders b,
            ValeWorld.HighwayRoad road, Vector3 a, Vector3 c)
        {
            Vector3 side = SideOf(a, c);
            Vector3 dir = c - a;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return;
            dir.Normalize();
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 basePos = a + side * (s * (road.HalfWidth + 2.2f));
                basePos.y = TerrainHeight.Sample(basePos.x, basePos.z) -
                            0.1f;
                b.Plain.AddOrientedBox(basePos, side, dir,
                    new Vector3(0.14f, 0.85f, 0.14f),
                    new Color(0.92f, 0.92f, 0.90f),
                    new Color(0.92f, 0.92f, 0.90f));
                // Faixa refletiva vermelha virada para o tráfego
                Vector3 band = basePos + Vector3.up * 0.62f -
                               dir * (s > 0 ? 0.08f : -0.08f);
                b.Plain.AddOrientedBox(band, side, dir,
                    new Vector3(0.15f, 0.16f, 0.03f),
                    new Color(0.85f, 0.15f, 0.12f),
                    new Color(0.85f, 0.15f, 0.12f));
            }
        }

        /// <summary>Casa de beira de estrada com vida (25/12;
        /// preenchimento provisório do estilo rural do Vale, não
        /// é casa real mapeada): térrea colorida, telha cerâmica,
        /// varanda com cadeira, cerca com portão, caminho de terra
        /// até a estrada, varal, caixa d'água, antena, árvore de
        /// quintal, cachorro/galinha e moto genérica em parte
        /// delas. Detalhe todo em mesh combinada do bloco (sem
        /// renderer novo por casa).</summary>
        private static void BuildRoadsideHouse(ChunkBuilders b,
            ValeWorld.HighwayRoad road, Vector3 a, Vector3 c,
            bool rodovia)
        {
            if (HashFrac(a.x, a.z, 0, 11) >
                (rodovia ? 0.40f : 0.45f)) return;
            int ci;
            if (ValeWorld.DistToNearestCity(a.x, a.z, out ci) < 3000f)
                return;
            int s = HashFrac(a.x, a.z, 0, 12) < 0.5f ? -1 : 1;
            Vector3 side = SideOf(a, c);
            Vector3 dir = c - a;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return;
            dir.Normalize();
            float off = road.HalfWidth + (rodovia ? 20f : 16f) +
                        HashFrac(a.x, a.z, 0, 13) * 22f;
            Vector3 center = a + side * (s * off);
            float dist, profileH;
            ValeWorld.HighwayRoad nearRoad;
            if (ValeWorld.NearestProfile(center.x, center.z, 13f,
                                         out dist, out profileH,
                                         out nearRoad))
                return;
            float groundY = TerrainHeight.Sample(center.x, center.z);
            Vector3 basePos = new Vector3(center.x, groundY - 0.4f,
                                          center.z);
            Color[] walls =
            {
                new Color(0.98f, 0.84f, 0.58f),
                new Color(0.72f, 0.86f, 0.94f),
                new Color(0.94f, 0.88f, 0.84f),
                new Color(0.78f, 0.92f, 0.70f),
            };
            Color wall = walls[(int)(HashFrac(a.x, a.z, 0, 14) *
                                     walls.Length) % walls.Length];
            float w = 7f + HashFrac(a.x, a.z, 0, 15) * 3f;
            float d = 6f + HashFrac(a.x, a.z, 0, 16) * 2.5f;
            float h = 3.1f;
            // Frente virada para a estrada
            Vector3 forward = -side * s;
            Vector3 right = dir;
            b.Plaster.AddOrientedBox(basePos, right, forward,
                new Vector3(w, h + 0.4f, d), wall, wall);
            // Telhado de duas águas (cumeeira ao longo da frente)
            Vector3 ridgeBase = basePos + Vector3.up * (h + 0.4f);
            float roofH = 1.7f;
            Vector3 r0 = ridgeBase - right * (w * 0.56f) -
                         forward * (d * 0.58f);
            Vector3 r1 = ridgeBase + right * (w * 0.56f) -
                         forward * (d * 0.58f);
            Vector3 r2 = ridgeBase + right * (w * 0.56f) +
                         forward * (d * 0.58f);
            Vector3 r3 = ridgeBase - right * (w * 0.56f) +
                         forward * (d * 0.58f);
            Vector3 top0 = ridgeBase - right * (w * 0.56f) +
                           Vector3.up * roofH;
            Vector3 top1 = ridgeBase + right * (w * 0.56f) +
                           Vector3.up * roofH;
            Color roof = new Color(1.10f, 0.82f, 0.66f);
            b.Roof.AddQuad(r3, r2, top1, top0, roof, forward);
            b.Roof.AddQuad(r1, r0, top0, top1, roof, -forward);
            b.Plaster.AddTriangle(r0, r3, top0, wall, -right);
            b.Plaster.AddTriangle(r2, r1, top1, wall, right);
            // Porta e janela na frente
            Vector3 doorBase = basePos + forward * (d * 0.5f + 0.03f) +
                               right * (w * 0.22f);
            b.Plain.AddOrientedBox(doorBase, right, forward,
                new Vector3(0.95f, 2.25f, 0.06f),
                new Color(0.35f, 0.22f, 0.14f),
                new Color(0.35f, 0.22f, 0.14f));
            Vector3 winBase = basePos + forward * (d * 0.5f + 0.03f) -
                              right * (w * 0.25f) + Vector3.up * 1.15f;
            b.Plain.AddOrientedBox(winBase, right, forward,
                new Vector3(1.25f, 1.15f, 0.06f),
                new Color(0.10f, 0.18f, 0.26f),
                new Color(0.10f, 0.18f, 0.26f));
            // Janela com grade + cortina clara
            b.Plain.AddOrientedBox(
                winBase + forward * 0.04f + Vector3.up * 0.55f,
                right, forward, new Vector3(1.05f, 0.35f, 0.03f),
                new Color(0.92f, 0.88f, 0.78f),
                new Color(0.92f, 0.88f, 0.78f));
            for (int bar = -1; bar <= 1; bar++)
                b.Plain.AddBeam(
                    winBase + right * (bar * 0.38f) +
                    forward * 0.06f,
                    winBase + right * (bar * 0.38f) +
                    forward * 0.06f + Vector3.up * 1.15f,
                    0.018f, new Color(0.25f, 0.25f, 0.27f), 4);

            float gy = groundY; // chao na frente da casa
            // Varanda: piso, pilares e cobertura de telha
            Vector3 porch = basePos + forward * (d * 0.5f + 1.05f);
            b.Gravel.AddOrientedBox(
                new Vector3(porch.x, gy - 0.04f, porch.z),
                right, forward, new Vector3(w * 0.92f, 0.16f, 2.1f),
                new Color(0.84f, 0.80f, 0.72f),
                new Color(0.88f, 0.84f, 0.76f));
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Vector3 pillar = basePos +
                    right * (sx * w * 0.42f) +
                    forward * (d * 0.5f + 1.95f);
                pillar.y = gy;
                b.Plaster.AddCylinder(pillar, 0.09f, 2.45f, 7,
                                      wall * 0.95f, 0.08f);
            }
            Vector3 porchRoof = basePos +
                forward * (d * 0.5f + 1.05f) + Vector3.up * 2.95f;
            b.Roof.AddOrientedBox(porchRoof, right, forward,
                new Vector3(w * 0.98f, 0.10f, 2.5f), roof, roof);
            // Cadeira de plastico colorida na varanda
            Color chairCol = walls[(int)(HashFrac(a.x, a.z, 0, 17) *
                walls.Length) % walls.Length];
            Vector3 chair = basePos - right * (w * 0.30f) +
                            forward * (d * 0.5f + 1.15f);
            chair.y = gy + 0.10f;
            b.Plain.AddOrientedBox(chair + Vector3.up * 0.42f,
                right, forward, new Vector3(0.52f, 0.07f, 0.50f),
                chairCol, chairCol);
            b.Plain.AddOrientedBox(
                chair - forward * 0.24f + Vector3.up * 0.48f,
                right, forward, new Vector3(0.52f, 0.62f, 0.07f),
                chairCol, chairCol);
            for (int lx = -1; lx <= 1; lx += 2)
                for (int lz = -1; lz <= 1; lz += 2)
                {
                    Vector3 leg = chair + right * (lx * 0.21f) +
                                  forward * (lz * 0.20f);
                    b.Plain.AddCylinder(leg, 0.028f, 0.45f, 5,
                                        chairCol, 0.024f);
                }
            // Pessoa sentada na varanda em parte das casas
            // (figura simples da mesh combinada; quem anima de
            // verdade e o pool dos pontos/acostamento).
            if (HashFrac(a.x, a.z, 0, 18) < 0.45f)
            {
                Vector3 seat = chair + Vector3.up * 0.50f;
                Color shirt = chairCol * 0.85f;
                Color skin = new Color(0.66f, 0.44f, 0.30f);
                b.Plain.AddOrientedBox(seat, right, forward,
                    new Vector3(0.40f, 0.58f, 0.26f), shirt, shirt);
                b.Plain.AddSphere(
                    seat + Vector3.up * 0.78f + forward * 0.02f,
                    0.135f, 9, 7, skin);
                for (int lx = -1; lx <= 1; lx += 2)
                {
                    Vector3 thigh = seat + right * (lx * 0.11f) +
                                    forward * 0.28f -
                                    Vector3.up * 0.08f;
                    b.Plain.AddOrientedBox(thigh, right, forward,
                        new Vector3(0.15f, 0.15f, 0.52f),
                        new Color(0.25f, 0.30f, 0.48f),
                        new Color(0.25f, 0.30f, 0.48f));
                    Vector3 shin = thigh + forward * 0.24f -
                                   Vector3.up * 0.48f;
                    b.Plain.AddOrientedBox(shin, right, forward,
                        new Vector3(0.13f, 0.48f, 0.14f), skin, skin);
                }
            }
            // Cerca da frente com portao + caminho de terra ate a
            // estrada (o caminho e o que liga a casa a vida)
            float fenceZ = d * 0.5f + 4.2f;
            Color fenceCol = new Color(0.48f, 0.36f, 0.24f);
            for (float fx = -w * 0.62f; fx <= w * 0.62f; fx += 1.15f)
            {
                if (Mathf.Abs(fx - w * 0.22f) < 1.0f) continue;
                Vector3 post = basePos + right * fx +
                               forward * fenceZ;
                post.y = TerrainHeight.Sample(post.x, post.z) - 0.08f;
                b.Bark.AddCylinder(post, 0.055f, 1.12f, 6,
                                   fenceCol, 0.05f);
            }
            for (int rail = 0; rail < 2; rail++)
            {
                float ry = gy + 0.42f + rail * 0.48f;
                Vector3 rail0 = basePos - right * (w * 0.62f) +
                             forward * fenceZ + Vector3.up * (ry - gy);
                Vector3 rail1 = basePos + right * (w * 0.62f) +
                             forward * fenceZ + Vector3.up * (ry - gy);
                rail0.y = ry; rail1.y = ry;
                b.Bark.AddBeam(rail0, rail1, 0.035f, fenceCol, 5);
            }
            Vector3 pathStart = basePos + right * (w * 0.22f) +
                                forward * fenceZ;
            Vector3 pathEnd = a + side * (s * (road.HalfWidth + 1.8f));
            pathStart.y = TerrainHeight.Sample(pathStart.x,
                                               pathStart.z) + 0.05f;
            pathEnd.y = TerrainHeight.Sample(pathEnd.x, pathEnd.z) +
                        0.05f;
            Vector3 pathDir = pathEnd - pathStart;
            pathDir.y = 0f;
            if (pathDir.sqrMagnitude > 4f)
            {
                pathDir.Normalize();
                Vector3 pathSide = new Vector3(pathDir.z, 0f,
                                               -pathDir.x);
                b.Dirt.AddQuad(pathStart - pathSide * 0.85f,
                               pathStart + pathSide * 0.85f,
                               pathEnd + pathSide * 0.85f,
                               pathEnd - pathSide * 0.85f,
                               new Color(0.82f, 0.70f, 0.52f),
                               Vector3.up);
            }
            // Caixa d'agua + antena no telhado
            if (HashFrac(a.x, a.z, 0, 19) < 0.70f)
            {
                Vector3 tank = basePos - right * (w * 0.28f) -
                               forward * (d * 0.18f) +
                               Vector3.up * (h + 1.55f);
                b.Plain.AddCylinder(tank, 0.68f, 0.85f, 11,
                    new Color(0.12f, 0.32f, 0.78f), 0.64f);
            }
            if (HashFrac(a.x, a.z, 0, 20) < 0.55f)
            {
                Vector3 ant = basePos + right * (w * 0.30f) +
                              Vector3.up * (h + 1.35f);
                b.Plain.AddBeam(ant, ant + Vector3.up * 2.3f, 0.025f,
                    new Color(0.55f, 0.56f, 0.58f), 4);
                for (int i = 0; i < 3; i++)
                {
                    float ay = 1.45f + i * 0.38f;
                    float len = 0.80f - i * 0.16f;
                    b.Plain.AddBeam(
                        ant + Vector3.up * ay - right * len,
                        ant + Vector3.up * ay + right * len,
                        0.014f, new Color(0.55f, 0.56f, 0.58f), 4);
                }
            }
            // Varal com roupa colorida ao lado da casa
            if (HashFrac(a.x, a.z, 0, 24) < 0.60f)
            {
                Vector3 l0 = basePos - right * (w * 0.5f + 2.6f) +
                             forward * (d * 0.20f);
                Vector3 l1 = l0 + forward * 3.4f;
                l0.y = TerrainHeight.Sample(l0.x, l0.z) + 1.85f;
                l1.y = TerrainHeight.Sample(l1.x, l1.z) + 1.85f;
                b.Plain.AddBeam(l0 - Vector3.up * 1.85f, l0, 0.04f,
                                fenceCol, 5);
                b.Plain.AddBeam(l1 - Vector3.up * 1.85f, l1, 0.04f,
                                fenceCol, 5);
                b.Plain.AddBeam(l0, l1, 0.012f,
                    new Color(0.85f, 0.85f, 0.85f), 4);
                for (int cloth = 0; cloth < 4; cloth++)
                {
                    Vector3 cp = Vector3.Lerp(l0, l1,
                        0.16f + cloth * 0.22f);
                    Color clothCol = walls[(cloth +
                        (int)(HashFrac(a.x, a.z, 0, 25) * 4f)) %
                        walls.Length];
                    b.Plain.AddOrientedBox(
                        cp - Vector3.up * 0.72f, forward, right,
                        new Vector3(0.62f, 0.72f, 0.03f),
                        clothCol, clothCol);
                }
            }
            // Arvore de quintal + sombra onde a vida acontece
            if (HashFrac(a.x, a.z, 0, 26) < 0.75f)
            {
                Vector3 tree = basePos + right * (w * 0.5f + 3.0f) +
                               forward * (d * 0.30f);
                tree.y = TerrainHeight.Sample(tree.x, tree.z) - 0.15f;
                BuildTree(b, tree, 1.05f,
                          LeafTones[(int)(HashFrac(a.x, a.z, 0, 27) *
                              LeafTones.Length) % LeafTones.Length],
                          a, s);
            }
            // Cachorro deitado na varanda / galinhas no quintal
            if (HashFrac(a.x, a.z, 0, 28) < 0.50f)
            {
                Vector3 dog = basePos + right * (w * 0.28f) +
                              forward * (d * 0.5f + 1.45f);
                dog.y = gy + 0.16f;
                Color dogCol = new Color(0.62f, 0.44f, 0.26f);
                b.Plain.AddSphereScaled(dog,
                    new Vector3(0.34f, 0.17f, 0.20f), 8, 6, dogCol);
                b.Plain.AddSphere(dog + right * 0.36f +
                                  Vector3.up * 0.10f,
                                  0.13f, 8, 6, dogCol);
                b.Plain.AddBeam(dog - right * 0.32f,
                                dog - right * 0.52f +
                                Vector3.up * 0.14f,
                                0.035f, dogCol, 5);
            }
            if (HashFrac(a.x, a.z, 0, 29) < 0.45f)
            {
                for (int hen = 0; hen < 3; hen++)
                {
                    Vector3 hp = basePos +
                        right * (-w * 0.35f + hen * 0.85f) +
                        forward * (d * 0.5f + 3.1f + hen * 0.35f);
                    hp.y = TerrainHeight.Sample(hp.x, hp.z) + 0.20f;
                    Color henCol = hen == 1
                        ? new Color(0.55f, 0.32f, 0.16f)
                        : new Color(0.94f, 0.92f, 0.88f);
                    b.Plain.AddSphereScaled(hp,
                        new Vector3(0.17f, 0.16f, 0.21f), 7, 5,
                        henCol);
                    b.Plain.AddSphere(hp + forward * 0.18f +
                                      Vector3.up * 0.16f,
                                      0.075f, 7, 5, henCol);
                    b.Plain.AddCone(hp + forward * 0.24f +
                                    Vector3.up * 0.13f,
                                    0.035f, 0.09f, 6,
                                    new Color(0.92f, 0.55f, 0.12f));
                }
            }
            // Moto generica estacionada (sem marca/modelo)
            if (HashFrac(a.x, a.z, 0, 31) < 0.40f)
            {
                Vector3 moto = basePos + right * (w * 0.42f) +
                               forward * (d * 0.5f + 2.9f);
                moto.y = TerrainHeight.Sample(moto.x, moto.z);
                Color motoCol = chairCol;
                for (int wx = -1; wx <= 1; wx += 2)
                {
                    Vector3 wheel = moto + right * (wx * 0.62f) +
                                    Vector3.up * 0.31f;
                    b.Plain.AddDisc(wheel, right, Vector3.up, 0.31f,
                                    11, new Color(0.10f, 0.10f, 0.11f));
                    b.Plain.AddDisc(wheel + forward * 0.03f, right,
                                    Vector3.up, 0.16f, 9,
                                    new Color(0.65f, 0.66f, 0.68f));
                }
                b.Plain.AddOrientedBox(
                    moto + Vector3.up * 0.52f, right, forward,
                    new Vector3(1.05f, 0.30f, 0.30f), motoCol,
                    motoCol);
                b.Plain.AddOrientedBox(
                    moto - right * 0.18f + Vector3.up * 0.78f,
                    right, forward, new Vector3(0.62f, 0.13f, 0.28f),
                    new Color(0.12f, 0.12f, 0.14f),
                    new Color(0.12f, 0.12f, 0.14f));
                b.Plain.AddBeam(moto + right * 0.55f +
                                Vector3.up * 0.62f,
                                moto + right * 0.72f +
                                Vector3.up * 1.02f,
                                0.035f,
                                new Color(0.45f, 0.46f, 0.48f), 5);
            }
        }

        // ---------- placas ----------

        private static Font _signFont;
        private static bool _signFontSearched;

        private static Font SignFont
        {
            get
            {
                if (_signFontSearched) return _signFont;
                _signFontSearched = true;
                try
                {
                    _signFont = Resources.GetBuiltinResource<Font>(
                        "LegacyRuntime.ttf");
                }
                catch (Exception) { _signFont = null; }
                if (_signFont == null)
                {
                    try
                    {
                        _signFont = Resources.GetBuiltinResource<Font>(
                            "Arial.ttf");
                    }
                    catch (Exception) { _signFont = null; }
                }
                return _signFont;
            }
        }

        /// <summary>Texto 3D da placa (TextMesh, fonte builtin, falha
        /// segura). forward = direção de onde quem lê está.</summary>
        private static void AddSignText(Transform parent, Vector3 position,
            Vector3 forward, string text, float height, float maxWidth,
            Color color)
        {
            if (string.IsNullOrEmpty(text)) return;
            Font font = SignFont;
            if (font == null) return;
            var go = new GameObject("PlacaTexto");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.LookRotation(-forward,
                                                            Vector3.up);
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.text = text;
            tm.fontSize = 100;
            int longest = 0;
            foreach (string line in text.Split('\n'))
                longest = Mathf.Max(longest, line.Length);
            float estimated = height * 0.58f * longest;
            if (estimated > maxWidth) height *= maxWidth / estimated;
            tm.characterSize = height / 10f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = font.material;
                renderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        private void BuildSign(ChunkBuilders b, Transform parent,
                               ValeWorld.SignPoint sign)
        {
            Vector3 outDir = sign.OutDir;
            Vector3 side = new Vector3(outDir.z, 0f, -outDir.x);
            // Placa de destino: lado direito de quem sai da cidade
            if (sign.Destinations.Count > 0)
            {
                Vector3 basePos = sign.Position + side * 7.5f;
                basePos.y = TerrainHeight.Sample(basePos.x, basePos.z) -
                            0.15f;
                float boardW = 4.6f;
                float boardH = 0.55f + sign.Destinations.Count * 0.62f;
                float boardY = 2.6f + boardH * 0.5f;
                Color green = new Color(0.05f, 0.42f, 0.25f);
                foreach (float px in new[] { -1.7f, 1.7f })
                    b.Plain.AddCylinder(
                        basePos + side * px, 0.07f, boardY + boardH * 0.5f,
                        7, new Color(0.55f, 0.55f, 0.57f));
                Vector3 boardCenter = basePos + Vector3.up * boardY;
                b.Plain.AddOrientedBox(
                    boardCenter - Vector3.up * (boardH * 0.5f),
                    side, outDir, new Vector3(boardW, boardH, 0.08f),
                    green, green);
                // Borda branca
                b.Plain.AddOrientedBox(
                    boardCenter + Vector3.up * (boardH * 0.5f - 0.05f) -
                    outDir * 0.05f,
                    side, outDir, new Vector3(boardW, 0.09f, 0.02f),
                    Color.white, Color.white);
                b.Plain.AddOrientedBox(
                    boardCenter - Vector3.up * (boardH * 0.5f - 0.05f) -
                    outDir * 0.05f,
                    side, outDir, new Vector3(boardW, 0.09f, 0.02f),
                    Color.white, Color.white);
                string text = string.Join("\n",
                                          sign.Destinations.ToArray());
                AddSignText(parent,
                    boardCenter - outDir * 0.07f, -outDir, text,
                    0.52f, boardW - 0.4f, Color.white);
            }
            // Placa de chegada: nome da cidade + limite do perímetro
            // urbano, lado direito de quem entra
            {
                Vector3 basePos = sign.Position - side * 7.5f;
                basePos.y = TerrainHeight.Sample(basePos.x, basePos.z) -
                            0.15f;
                string cityName =
                    CityCatalog.Cities[sign.CityIndex].Name;
                float boardW = Mathf.Clamp(0.42f * cityName.Length,
                                           3.2f, 5.2f);
                float boardH = 1.5f;
                float boardY = 2.7f;
                Color green = new Color(0.05f, 0.42f, 0.25f);
                foreach (float px in new[] { -1.4f, 1.4f })
                    b.Plain.AddCylinder(
                        basePos + side * px, 0.07f, boardY + boardH * 0.5f,
                        7, new Color(0.55f, 0.55f, 0.57f));
                Vector3 boardCenter = basePos + Vector3.up * boardY;
                b.Plain.AddOrientedBox(
                    boardCenter - Vector3.up * (boardH * 0.5f),
                    side, outDir, new Vector3(boardW, boardH, 0.08f),
                    green, green);
                AddSignText(parent, boardCenter + outDir * 0.07f,
                    outDir, cityName + "\n60", 0.58f, boardW - 0.4f,
                    Color.white);
            }
        }

        private void BuildShield(ChunkBuilders b, Transform parent,
                                 ValeWorld.ShieldPoint shield)
        {
            Vector3 side = new Vector3(shield.Dir.z, 0f, -shield.Dir.x);
            Vector3 basePos = shield.Position + side * 7.0f;
            basePos.y = TerrainHeight.Sample(basePos.x, basePos.z) - 0.15f;
            b.Plain.AddCylinder(basePos, 0.06f, 3.1f, 7,
                                new Color(0.55f, 0.55f, 0.57f));
            Vector3 boardCenter = basePos + Vector3.up * 2.75f;
            Color blue = new Color(0.08f, 0.30f, 0.70f);
            b.Plain.AddOrientedBox(
                boardCenter - Vector3.up * 0.42f, side, shield.Dir,
                new Vector3(1.5f, 0.84f, 0.07f), blue, blue);
            // Código público da via, dos dois lados do poste
            AddSignText(parent, boardCenter - shield.Dir * 0.06f,
                        -shield.Dir, shield.Ref, 0.52f, 1.35f,
                        Color.white);
            AddSignText(parent, boardCenter + shield.Dir * 0.06f,
                        shield.Dir, shield.Ref, 0.52f, 1.35f,
                        Color.white);
        }

        // ---------- tráfego intermunicipal ----------

        private void SpawnTraffic()
        {
            foreach (Agent a in _agents)
                if (a.Car != null) Destroy(a.Car);
            _agents.Clear();
            if (ValeWorld.TrafficRoads.Count == 0) return;
            int count = _boot == null ? 16
                : _boot.Quality == QualityLevel.Alta ? 24
                : _boot.Quality == QualityLevel.Normal ? 16 : 10;
            float totalLength = 0f;
            foreach (ValeWorld.HighwayRoad road in ValeWorld.TrafficRoads)
                totalLength += road.Length;
            var rng = new System.Random(20261225);
            CarType[] mix =
            {
                CarType.Hatch, CarType.Sedan, CarType.Pickup,
                CarType.Motorcycle, CarType.Suv, CarType.Hatch,
                CarType.Van, CarType.Sedan,
            };
            for (int i = 0; i < count; i++)
            {
                // Nasce espalhado com peso do comprimento da via
                float pick = (float)rng.NextDouble() * totalLength;
                ValeWorld.HighwayRoad road = ValeWorld.TrafficRoads[0];
                foreach (ValeWorld.HighwayRoad r in ValeWorld.TrafficRoads)
                {
                    if (pick <= r.Length) { road = r; break; }
                    pick -= r.Length;
                }
                CarType type = mix[i % mix.Length];
                GameObject car = type == CarType.Motorcycle
                    ? CarFactory.CreateMotorcycle(
                        rng.Next(0, CarFactory.PaintColors.Length))
                    : CarFactory.CreateCar(type,
                        rng.Next(0, CarFactory.PaintColors.Length), true);
                car.name = "TrafegoEstrada_" + i;
                car.transform.SetParent(transform, false);
                CarVisual visual = car.GetComponent<CarVisual>();
                var agent = new Agent
                {
                    Car = car,
                    CarTransform = car.transform,
                    Visual = visual,
                    Road = road,
                    S = (float)rng.NextDouble() * road.Length,
                    Dir = rng.Next(0, 2) == 0 ? 1 : -1,
                    Cruise = road.SpeedLimit *
                             (0.85f + (float)rng.NextDouble() * 0.2f),
                    HalfLength = visual != null
                        ? visual.LengthMeters * 0.5f : 2.1f,
                    IsMotorcycle = type == CarType.Motorcycle,
                };
                agent.Speed = agent.Cruise;
                _agents.Add(agent);
                PlaceAgent(agent);
            }
        }

        private void PlaceAgent(Agent agent)
        {
            Vector3 pos, dir;
            ValeWorld.PointAt(agent.Road, agent.S, out pos, out dir);
            Vector3 travel = dir * agent.Dir;
            Vector3 right = new Vector3(travel.z, 0f, -travel.x);
            // Mão direita: faixa da direita da pista real
            pos += right * (agent.Road.HalfWidth * 0.45f);
            pos.y += 0.08f;
            agent.CarTransform.position = pos;
            Vector3 flat = travel;
            flat.y = dir.y * agent.Dir;
            if (flat.sqrMagnitude < 0.001f) flat = Vector3.forward;
            agent.CarTransform.rotation =
                Quaternion.LookRotation(flat.normalized, Vector3.up);
            if (agent.Visual != null && agent.Visual.Wheels != null)
            {
                float spin = agent.S / Mathf.Max(
                    agent.Visual.WheelRadius, 0.1f) * Mathf.Rad2Deg;
                foreach (Transform wheel in agent.Visual.Wheels)
                    if (wheel != null)
                        wheel.localRotation =
                            Quaternion.Euler(spin, 0f, 0f);
                agent.Visual.SetBrake(agent.Speed <
                                      agent.Cruise * 0.72f);
            }
        }

        private void UpdateTraffic(float dt)
        {
            if (_agents.Count == 0) return;
            Vector3 focus = FocusPosition();
            bool driving = DriveSystem.IsDriving;
            Vector3 busPos = DriveSystem.BusPosition;
            foreach (Agent agent in _agents)
            {
                float target = agent.Cruise;
                // Freia atrás de quem vai na frente na mesma via/sentido
                foreach (Agent other in _agents)
                {
                    if (other == agent || other.Road != agent.Road ||
                        other.Dir != agent.Dir)
                        continue;
                    float gap = (other.S - agent.S) * agent.Dir -
                                other.HalfLength - agent.HalfLength;
                    if (gap > 0f && gap < 26f)
                        target = Mathf.Min(target,
                            other.Speed * Mathf.Clamp01(gap / 18f));
                }
                // Freia atrás do ônibus do João / do jogador na pista
                Vector3 obstacle = driving ? busPos : focus;
                Vector3 pos, dir;
                ValeWorld.PointAt(agent.Road, agent.S, out pos, out dir);
                Vector3 travel = dir * agent.Dir;
                Vector3 toObstacle = obstacle - pos;
                toObstacle.y = 0f;
                float ahead = Vector3.Dot(toObstacle, travel);
                float lateral = Mathf.Abs(Vector3.Dot(
                    toObstacle, new Vector3(travel.z, 0f, -travel.x)));
                if (ahead > 0f && ahead < 30f &&
                    lateral < agent.Road.HalfWidth)
                {
                    float obstacleSpeed = driving
                        ? Mathf.Max(DriveSystem.BusSpeed, 0f) : 0f;
                    target = Mathf.Min(target, obstacleSpeed +
                        Mathf.Clamp01((ahead - 8f) / 20f) * 6f);
                }
                agent.Speed = Mathf.MoveTowards(agent.Speed, target,
                    dt * (target < agent.Speed ? 4.5f : 1.6f));
                agent.S += agent.Dir * agent.Speed * dt;

                // Fim da via: continua no entroncamento ou faz a volta
                if (agent.S >= agent.Road.Length)
                {
                    int link = agent.Road.LinkAtEnd;
                    if (link >= 0)
                    {
                        ValeWorld.HighwayRoad next =
                            ValeWorld.TrafficRoads[link];
                        agent.Dir = agent.Road.LinkAtEndEntersAtStart
                            ? 1 : -1;
                        agent.S = agent.Dir > 0 ? 0f : next.Length;
                        float factor = Mathf.Clamp(
                            agent.Cruise /
                            Mathf.Max(agent.Road.SpeedLimit, 1f),
                            0.8f, 1.05f);
                        agent.Road = next;
                        agent.Cruise = next.SpeedLimit * factor;
                    }
                    else
                    {
                        agent.S = agent.Road.Length;
                        agent.Dir = -1;
                    }
                }
                else if (agent.S <= 0f)
                {
                    int link = agent.Road.LinkAtStart;
                    if (link >= 0)
                    {
                        ValeWorld.HighwayRoad next =
                            ValeWorld.TrafficRoads[link];
                        agent.Dir = agent.Road.LinkAtStartEntersAtStart
                            ? 1 : -1;
                        agent.S = agent.Dir > 0 ? 0f : next.Length;
                        agent.Road = next;
                    }
                    else
                    {
                        agent.S = 0f;
                        agent.Dir = 1;
                    }
                }
                // Cull de desenho longe (a simulacao continua).
                // Invisivel nao escreve transform/roda/freio
                // (25/12/2026): pos ja veio do PointAt acima; ao
                // voltar ao raio, PlaceAgent posiciona no frame.
                float fdx = pos.x - focus.x;
                float fdz = pos.z - focus.z;
                bool visible = fdx * fdx + fdz * fdz <
                               1300f * 1300f;
                if (visible) PlaceAgent(agent);
                if (agent.Car.activeSelf != visible)
                    agent.Car.SetActive(visible);
            }
        }
    }
}
