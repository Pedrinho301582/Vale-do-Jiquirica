using System;
using System.Collections.Generic;
using UnityEngine;

namespace GemeoDigital
{
    public class CityBuildResult
    {
        public GameObject Root;
        public List<RoadPath> DrivableRoads = new List<RoadPath>();
        public List<PoiInfo> Pois = new List<PoiInfo>();
        public int RoadCount, BuildingCount, WaterCount, GeneratedHouseCount;
        public int ParkedCarCount, TreeCount, PoleCount, GrassTuftCount;
    }

    /// <summary>
    /// Constrói uma cidade em runtime a partir dos dados reais do
    /// OpenStreetMap + relevo SRTM (v0.4 "vida real no jogo"):
    /// terreno com morros pintado por declive, ruas de asfalto novo /
    /// paralelepípedo claro gasto / terra conforme a via, calçada e
    /// sarjeta, faixas gastas e de pedestre, casas detalhadas (beiral,
    /// cumeeira, calha, esquadrias, muro com chapim, portão vazado,
    /// caixa d'água, antena, ar-condicionado, varanda), prédios mistos
    /// com térreo comercial, POIs tipados com letreiro do nome real,
    /// postes com fiação densa, árvores em camadas, palmeiras, capim
    /// alphaTest e carros estacionados. Tudo em meshes combinadas por
    /// material (poucos draw calls) com texturas CC0 do ambientCG.
    /// Modelagem manual própria do estilo geral das ruas do interior
    /// baiano (casas térreas coloridas de telha cerâmica e beiral,
    /// muros com portão, caixas d'água, parabólicas, postes com
    /// fiação, calçadas, comércio com toldo/marquise, escolas com
    /// muro e quadra). Nenhuma imagem do Google Street View é usada
    /// nem fachada específica é copiada de foto; nomes/posições vêm
    /// do OpenStreetMap/dados abertos e das informações do João.
    /// </summary>
    public static class CityBuilder
    {
        // ---------- paletas (interior da Bahia) ----------
        private static readonly Color[] WallColors =
        {
            new Color(0.94f, 0.90f, 0.82f), new Color(0.96f, 0.82f, 0.64f),
            new Color(0.88f, 0.74f, 0.60f), new Color(0.80f, 0.86f, 0.90f),
            new Color(0.90f, 0.80f, 0.74f), new Color(0.97f, 0.94f, 0.88f),
            new Color(0.82f, 0.90f, 0.78f), new Color(0.92f, 0.78f, 0.72f),
            // cores fortes, bem comuns na rua brasileira
            new Color(0.98f, 0.78f, 0.18f), // amarelo
            new Color(0.20f, 0.48f, 0.85f), // azul
            new Color(0.25f, 0.68f, 0.38f), // verde
            new Color(0.95f, 0.55f, 0.62f), // rosa
            new Color(0.95f, 0.52f, 0.22f), // laranja
            new Color(0.45f, 0.78f, 0.82f), // turquesa
        };
        private static readonly Color[] RoofTints =
        {
            new Color(1.00f, 0.96f, 0.92f), new Color(0.92f, 0.86f, 0.84f),
            new Color(1.06f, 0.98f, 0.90f), new Color(0.82f, 0.80f, 0.82f),
            new Color(0.96f, 0.90f, 0.82f),
        };
        private static readonly Color[] SignColors =
        {
            new Color(0.85f, 0.22f, 0.18f), new Color(0.12f, 0.42f, 0.80f),
            new Color(0.10f, 0.62f, 0.34f), new Color(0.96f, 0.72f, 0.12f),
            new Color(0.55f, 0.25f, 0.70f), new Color(0.92f, 0.45f, 0.12f),
        };
        private static readonly Color WaterColor = new Color(0.20f, 0.46f, 0.64f);
        private static readonly Color TrunkColor = new Color(0.55f, 0.44f, 0.34f);
        private static readonly Color LeafA = new Color(0.20f, 0.46f, 0.22f);
        private static readonly Color LeafB = new Color(0.30f, 0.56f, 0.25f);
        private static readonly Color LeafDry = new Color(0.45f, 0.58f, 0.26f);
        private static readonly Color DarkGlass = new Color(0.13f, 0.20f, 0.27f);
        private static readonly Color FrameWhite = new Color(0.94f, 0.94f, 0.92f);
        private static readonly Color PoleColor = new Color(0.62f, 0.60f, 0.57f);
        private static readonly Color WireColor = new Color(0.10f, 0.10f, 0.11f);
        private static readonly Color LampGlow = new Color(1.0f, 0.85f, 0.55f);
        private static readonly Color WindowGlow = new Color(1.0f, 0.80f, 0.48f);

        // ---------- builders por material ----------
        private class Builders
        {
            public readonly MeshBuilder Terrain, Asphalt, Cobble, Dirt,
                Concrete, Plaster, Roof, Bark, Plain, Glass, Emissive,
                Foliage, Water, Wire;

            public Builders()
            {
                Terrain = new MeshBuilder { CellSize = 1000f, UvScale = 0.16f };
                Asphalt = new MeshBuilder { CellSize = 1000f, UvScale = 0.22f };
                Cobble = new MeshBuilder { CellSize = 1000f, UvScale = 0.30f };
                Dirt = new MeshBuilder { CellSize = 1000f, UvScale = 0.20f };
                Concrete = new MeshBuilder { CellSize = 1000f, UvScale = 0.30f };
                Plaster = new MeshBuilder { CellSize = 700f, UvScale = 0.28f };
                Roof = new MeshBuilder { CellSize = 700f, UvScale = 0.42f };
                Bark = new MeshBuilder { CellSize = 800f, UvScale = 0.5f };
                Plain = new MeshBuilder { CellSize = 700f };
                Glass = new MeshBuilder { CellSize = 800f };
                Emissive = new MeshBuilder { CellSize = 800f };
                Foliage = new MeshBuilder { CellSize = 400f };
                Water = new MeshBuilder { CellSize = 1000f };
                Wire = new MeshBuilder { CellSize = 700f };
            }

            public void BuildAll(Transform root)
            {
                Terrain.BuildInto(root, "Terreno", MaterialFactory.TerrainGrass, false, true);
                Asphalt.BuildInto(root, "Asfalto", MaterialFactory.Asphalt, false, true);
                Cobble.BuildInto(root, "Paralelepipedo", MaterialFactory.Cobble, false, true);
                Dirt.BuildInto(root, "Terra", MaterialFactory.Dirt, false, true);
                Concrete.BuildInto(root, "Concreto", MaterialFactory.Concrete, false, true);
                Plaster.BuildInto(root, "Paredes", MaterialFactory.Plaster, true, true);
                Roof.BuildInto(root, "Telhados", MaterialFactory.RoofTiles, true, true);
                Bark.BuildInto(root, "Troncos", MaterialFactory.Bark, true, true);
                Plain.BuildInto(root, "Detalhes", MaterialFactory.Plain, true, true);
                Glass.BuildInto(root, "Vidros", MaterialFactory.Glass, false, true);
                Emissive.BuildInto(root, "Luzes", MaterialFactory.Emissive, false, false);
                Foliage.BuildInto(root, "Capim", MaterialFactory.Foliage, false, false);
                Water.BuildInto(root, "Agua", MaterialFactory.Water, false, true);
                Wire.BuildInto(root, "Fiacao", MaterialFactory.Plain, false, false);
            }
        }

        private class Ctx
        {
            public OsmCityData Data;
            public Vector3 Center;
            public QualityLevel Quality;
            public System.Random Rng;
            public Builders B = new Builders();
            public CityBuildResult Result;
            public Transform Root;
            public Dictionary<long, List<Vector3>> RoadGrid =
                new Dictionary<long, List<Vector3>>();
            public List<Vector3> RealBuildingCenters = new List<Vector3>();

            public int Limit(int leve, int normal, int alta)
            {
                return Quality == QualityLevel.Leve ? leve
                     : Quality == QualityLevel.Normal ? normal : alta;
            }

            public float Limit(float leve, float normal, float alta)
            {
                return Quality == QualityLevel.Leve ? leve
                     : Quality == QualityLevel.Normal ? normal : alta;
            }
        }

        public static CityBuildResult Build(OsmCityData data, Transform parent,
                                            QualityLevel quality)
        {
            var result = new CityBuildResult();
            var root = new GameObject("Cidade_" + data.slug);
            root.transform.SetParent(parent, false);
            result.Root = root;

            var ctx = new Ctx
            {
                Data = data,
                Quality = quality,
                Result = result,
                Root = root.transform,
                Rng = new System.Random(data.slug.GetHashCode() * 31 + 7),
                Center = GeoMath.ToLocal(data.centerLat, data.centerLon, 0f),
            };

            InjectMutuipeSchools(ctx);
            BuildRoadGrid(ctx);
            BuildTerrain(ctx);
            BuildWater(ctx);
            BuildRoads(ctx);
            BuildRealBuildings(ctx);
            result.GeneratedHouseCount = GenerateStreetHouses(ctx);
            BuildPois(ctx);
            BuildPolesAndWires(ctx);
            BuildVegetation(ctx);
            BuildParkedCars(ctx);

            ctx.B.BuildAll(root.transform);
            return result;
        }

        // ---------- utilidades de terreno/grade ----------

        private static float GroundY(float x, float z)
        {
            return TerrainHeight.Sample(x, z);
        }

        private static Vector3 OnGround(Vector3 p, float yOffset)
        {
            return new Vector3(p.x, GroundY(p.x, p.z) + yOffset, p.z);
        }

        /// <summary>Ponto em coordenadas locais de uma construção:
        /// origem no chão, x = direita, y = altura, z = frente.</summary>
        private static Vector3 P(Vector3 origin, Vector3 right,
                                 Vector3 forward, float x, float y, float z)
        {
            return origin + right * x + Vector3.up * y + forward * z;
        }

        /// <summary>Caixa local (centro em x/y/z locais).</summary>
        private static void Box(MeshBuilder b, Vector3 origin, Vector3 right,
                                Vector3 forward, float x, float y, float z,
                                float sx, float sy, float sz, Color color)
        {
            Vector3 baseCenter = P(origin, right, forward, x, y - sy * 0.5f, z);
            b.AddOrientedBox(baseCenter, right, forward,
                             new Vector3(sx, sy, sz), color, color);
        }

        /// <summary>
        /// Escolas municipais de Mutuípe pedidas pelo João (v0.4):
        /// Anísio Teixeira, Lídio Santos e Ana Lúcia Magalhães.
        /// Elas existem de verdade (endereços públicos: Rua Santo
        /// Antônio s/n, bairro Santo Antônio; Rua Joana Angélica 32,
        /// Centro; Rua Dr. Alberto Mota 32/s/n, Centro), mas NÃO
        /// constam no OpenStreetMap embutido — por isso entram aqui
        /// como POIs extras só de Mutuípe, reaproveitando o prédio
        /// de escola com muro, portão, quadra e letreiro do BuildPois
        /// e virando parada prioritária do ônibus escolar
        /// (kind "school").
        ///
        /// ATENÇÃO: as coordenadas abaixo são PROVISÓRIAS/aproximadas
        /// (fonte secundária para Anísio Teixeira e Ana Lúcia
        /// Magalhães; Lídio Santos sem coordenada confiável, colocada
        /// provisoriamente no Centro, deslocada da Praça Goes Calmon
        /// e do hospital). Não são localização exata: confirmar com
        /// foto/GPS do João e ajustar aqui.
        /// </summary>
        private static void InjectMutuipeSchools(Ctx ctx)
        {
            if (ctx.Data == null || ctx.Data.slug != "Mutuipe") return;
            if (ctx.Data.pois == null) ctx.Data.pois = new List<OsmPoi>();
            // nome, lat, lon (PROVISÓRIAS, ver comentário acima)
            var schools = new[]
            {
                new OsmPoi { name = "Escola Anísio Teixeira",
                             kind = "school",
                             lat = -13.228744, lon = -39.513792 },
                new OsmPoi { name = "Escola Lídio Santos",
                             kind = "school",
                             lat = -13.228130, lon = -39.503852 },
                new OsmPoi { name = "Centro Educacional Ana Lúcia Magalhães",
                             kind = "school",
                             lat = -13.229029, lon = -39.503736 },
            };
            foreach (OsmPoi school in schools)
            {
                bool exists = false;
                foreach (OsmPoi poi in ctx.Data.pois)
                    if (poi.name == school.name) { exists = true; break; }
                if (!exists) ctx.Data.pois.Add(school);
                // Casas geradas não nascem em cima da escola
                ctx.RealBuildingCenters.Add(
                    GeoMath.ToLocal(school.lat, school.lon, 0f));
            }
        }

        private static void BuildRoadGrid(Ctx ctx)
        {
            if (ctx.Data.roads == null) return;
            foreach (OsmRoad road in ctx.Data.roads)
            {
                List<Vector3> pts = ConvertPoints(road.pts, 0f, false);
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    float segLen = Vector3.Distance(pts[i], pts[i + 1]);
                    int steps = Mathf.Max(1, Mathf.CeilToInt(segLen / 6f));
                    for (int st = 0; st <= steps; st++)
                    {
                        Vector3 p = Vector3.Lerp(pts[i], pts[i + 1],
                                                 (float)st / steps);
                        long key = GridKey(p);
                        List<Vector3> cell;
                        if (!ctx.RoadGrid.TryGetValue(key, out cell))
                        {
                            cell = new List<Vector3>();
                            ctx.RoadGrid[key] = cell;
                        }
                        cell.Add(p);
                    }
                }
            }
        }

        private static long GridKey(Vector3 p)
        {
            long x = Mathf.FloorToInt(p.x / 20f) + 10000;
            long z = Mathf.FloorToInt(p.z / 20f) + 10000;
            return x * 100000L + z;
        }

        private static bool NearRoad(Ctx ctx, Vector3 point, float radius)
        {
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    Vector3 probe = point + new Vector3(dx * 20f, 0f, dz * 20f);
                    List<Vector3> cell;
                    if (!ctx.RoadGrid.TryGetValue(GridKey(probe), out cell))
                        continue;
                    foreach (Vector3 p in cell)
                    {
                        float ddx = p.x - point.x, ddz = p.z - point.z;
                        if (ddx * ddx + ddz * ddz < radius * radius)
                            return true;
                    }
                }
            return false;
        }

        private static bool NearAny(List<Vector3> points, Vector3 point,
                                    float radius)
        {
            foreach (Vector3 p in points)
            {
                float dx = p.x - point.x, dz = p.z - point.z;
                if (dx * dx + dz * dz < radius * radius) return true;
            }
            return false;
        }

        /// <summary>Converte [lat,lon,...] para metros locais seguindo o
        /// relevo, subdividindo trechos longos para a rua abraçar o morro.</summary>
        public static List<Vector3> ConvertPoints(double[] flat, float yOffset,
                                                  bool subdivide = true)
        {
            var raw = new List<Vector3>();
            if (flat == null) return raw;
            for (int i = 0; i + 1 < flat.Length; i += 2)
            {
                Vector3 p = GeoMath.ToLocal(flat[i], flat[i + 1], 0f);
                if (raw.Count == 0 ||
                    Vector3.Distance(raw[raw.Count - 1], p) > 0.4f)
                    raw.Add(p);
            }
            var pts = new List<Vector3>();
            for (int i = 0; i < raw.Count; i++)
            {
                if (i > 0 && subdivide)
                {
                    float segLen = Vector3.Distance(raw[i - 1], raw[i]);
                    int steps = Mathf.CeilToInt(segLen / 12f);
                    for (int st = 1; st < steps; st++)
                    {
                        Vector3 p = Vector3.Lerp(raw[i - 1], raw[i],
                                                  (float)st / steps);
                        pts.Add(OnGround(p, yOffset));
                    }
                }
                pts.Add(OnGround(raw[i], yOffset));
            }
            return pts;
        }

        private static bool IsClosed(List<Vector3> pts)
        {
            return pts.Count > 2 &&
                   Vector3.Distance(pts[0], pts[pts.Count - 1]) < 1.0f;
        }

        private static float PathLength(List<Vector3> pts)
        {
            float len = 0f;
            for (int i = 1; i < pts.Count; i++)
                len += Vector3.Distance(pts[i - 1], pts[i]);
            return len;
        }

        public static bool IsDrivable(string type)
        {
            switch (type)
            {
                case "motorway": case "trunk": case "primary":
                case "secondary": case "tertiary": case "unclassified":
                case "residential": case "living_street": case "service":
                case "primary_link": case "secondary_link":
                case "tertiary_link":
                    return true;
                default:
                    return false;
            }
        }

        public static float RoadWidth(string type)
        {
            switch (type)
            {
                case "motorway": case "trunk": return 11f;
                case "primary": return 9f;
                case "secondary": return 8f;
                case "tertiary": return 7f;
                case "residential": case "unclassified": return 6f;
                case "living_street": case "service": return 4.5f;
                case "track": return 3f;
                case "footway": case "path": case "pedestrian":
                case "cycleway": case "steps": return 1.8f;
                default: return 5f;
            }
        }

        private static int HashOf(Vector3 p)
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + Mathf.RoundToInt(p.x * 10f);
                h = h * 31 + Mathf.RoundToInt(p.z * 10f);
                return h;
            }
        }

        private static Vector3 Centroid(List<Vector3> pts)
        {
            Vector3 sum = Vector3.zero;
            foreach (Vector3 p in pts) sum += p;
            return sum / Mathf.Max(1, pts.Count);
        }

        // ---------- terreno com relevo SRTM ----------

        private static void BuildTerrain(Ctx ctx)
        {
            float ext = TerrainHeight.HasData ? TerrainHeight.Data.ext : 3000f;
            float step = ctx.Limit(100f, 75f, 50f);
            int n = Mathf.RoundToInt(ext * 2f / step);
            Vector3 c = ctx.Center;
            for (int iz = 0; iz < n; iz++)
                for (int ix = 0; ix < n; ix++)
                {
                    float x0 = c.x - ext + ix * step;
                    float z0 = c.z - ext + iz * step;
                    float x1 = x0 + step, z1 = z0 + step;
                    Vector3 p00 = TerrainPoint(ctx, x0, z0);
                    Vector3 p10 = TerrainPoint(ctx, x1, z0);
                    Vector3 p11 = TerrainPoint(ctx, x1, z1);
                    Vector3 p01 = TerrainPoint(ctx, x0, z1);
                    // Cor por vértice (multiplica a textura de grama):
                    // pasto verde, pasto seco, mata escura, terra/rocha
                    // no íngreme — pintura por declive/altura/ruído.
                    ctx.B.Terrain.AddQuadUv(
                        p00, p01, p11, p10,
                        TerrainColor(ctx, (x0 + x1) * 0.5f, (z0 + z1) * 0.5f),
                        TerrainNormal((x0 + x1) * 0.5f, (z0 + z1) * 0.5f),
                        new Vector2(x0, z0) * 0.16f, new Vector2(x0, z1) * 0.16f,
                        new Vector2(x1, z1) * 0.16f, new Vector2(x1, z0) * 0.16f);
                }
        }

        private static Vector3 TerrainPoint(Ctx ctx, float x, float z)
        {
            float y = GroundY(x, z);
            // Nas bordas o relevo desce suave até o plano base da região
            float dx = x - ctx.Center.x, dz = z - ctx.Center.z;
            float dist = Mathf.Sqrt(dx * dx + dz * dz);
            float fade = Mathf.Clamp01((3050f - dist) / 450f);
            y = Mathf.Lerp(-0.35f, y, fade * fade * (3f - 2f * fade));
            return new Vector3(x, y, z);
        }

        private static Vector3 TerrainNormal(float x, float z)
        {
            const float d = 14f;
            float dx = GroundY(x + d, z) - GroundY(x - d, z);
            float dz = GroundY(x, z + d) - GroundY(x, z - d);
            return new Vector3(-dx / (2f * d), 1f, -dz / (2f * d)).normalized;
        }

        private static Color TerrainColor(Ctx ctx, float x, float z)
        {
            float slope = TerrainHeight.Slope(x, z);
            float h = GroundY(x, z);
            float noise = Mathf.PerlinNoise(x * 0.004f + 13.7f,
                                            z * 0.004f + 7.3f);
            float noise2 = Mathf.PerlinNoise(x * 0.02f + 3.1f,
                                             z * 0.02f + 9.4f);
            Color pasture = new Color(0.72f, 0.88f, 0.52f);   // grama viva
            Color dry = new Color(1.02f, 0.94f, 0.58f);       // pasto seco
            Color forest = new Color(0.34f, 0.58f, 0.34f);    // mata
            Color dirt = new Color(0.78f, 0.64f, 0.48f);      // terra exposta
            Color rock = new Color(0.62f, 0.60f, 0.58f);      // rocha

            Color col = Color.Lerp(pasture, dry,
                                   Mathf.Clamp01((noise - 0.35f) * 1.8f));
            float forestAmt = Mathf.Clamp01((slope - 0.18f) * 2.2f) * 0.8f
                            + Mathf.Clamp01((h - 60f) / 120f) * 0.35f;
            col = Color.Lerp(col, forest, Mathf.Clamp01(forestAmt));
            col = Color.Lerp(col, dirt,
                             Mathf.Clamp01((slope - 0.55f) * 2.0f));
            col = Color.Lerp(col, rock,
                             Mathf.Clamp01((slope - 0.95f) * 2.0f));
            float variation = 0.90f + noise2 * 0.20f;
            return col * variation;
        }

        // ---------- água ----------

        private static void BuildWater(Ctx ctx)
        {
            if (ctx.Data.water == null) return;
            foreach (OsmRoad w in ctx.Data.water)
            {
                List<Vector3> pts = ConvertPoints(w.pts, -0.35f);
                if (pts.Count < 2) continue;
                float width = w.type == "river" ? 15f
                            : w.type == "stream" ? 4.5f : 11f;
                if (IsClosed(pts) && pts.Count > 3)
                {
                    AddPolygonFlat(ctx.B.Water, pts, WaterColor);
                }
                else
                {
                    // Margem de terra/areia um pouco mais larga embaixo
                    AddRibbon(ctx.B.Dirt, pts, width + 3.5f,
                              new Color(0.85f, 0.76f, 0.60f), 0.18f, 0.25f);
                    AddRibbon(ctx.B.Water, pts, width, WaterColor, 0f, 0.08f);
                }
                ctx.Result.WaterCount++;
            }
        }

        // ---------- ruas ----------

        private enum Surface { Asphalt, Cobble, Dirt, Concrete }

        /// <summary>
        /// Pavimento pela via (regra da v0.3): asfalto novo nas vias
        /// principais e em avenida/rua nomeada importante — nome com
        /// "Avenida", "Antônio Fernandes" ou "Cruzeiro" é asfalto (a
        /// entrada das Traíras, Rua Antônio Fernandes, hoje é asfaltada;
        /// ela não existe com esse nome no OSM e não inventamos o
        /// traçado dela — a regra vale se/quando o nome aparecer).
        /// Paralelepípedo claro gasto nas residenciais menores e parte
        /// das tertiary sem nome; terra nas tracks; concreto nos caminhos.
        /// </summary>
        private static Surface RoadSurface(OsmRoad road)
        {
            string name = road.name ?? "";
            string lower = name.ToLowerInvariant();
            if (lower.Contains("avenida") || lower.Contains("antônio fernandes") ||
                lower.Contains("antonio fernandes") || lower.Contains("cruzeiro"))
                return Surface.Asphalt;
            switch (road.type)
            {
                case "motorway": case "trunk": case "primary":
                case "secondary": case "primary_link": case "secondary_link":
                case "tertiary_link":
                    return Surface.Asphalt;
                case "tertiary":
                    return name.Length > 0 ? Surface.Asphalt : Surface.Cobble;
                case "residential": case "living_street":
                case "unclassified": case "service":
                    return Surface.Cobble;
                case "track": case "construction":
                    return Surface.Dirt;
                case "footway": case "path": case "pedestrian":
                case "cycleway": case "steps":
                    return Surface.Concrete;
                default:
                    return Surface.Cobble;
            }
        }

        private static MeshBuilder SurfaceBuilder(Ctx ctx, Surface surface)
        {
            switch (surface)
            {
                case Surface.Asphalt: return ctx.B.Asphalt;
                case Surface.Cobble: return ctx.B.Cobble;
                case Surface.Dirt: return ctx.B.Dirt;
                default: return ctx.B.Concrete;
            }
        }

        private static void BuildRoads(Ctx ctx)
        {
            if (ctx.Data.roads == null) return;
            foreach (OsmRoad road in ctx.Data.roads)
            {
                float width = RoadWidth(road.type);
                Surface surface = RoadSurface(road);
                List<Vector3> pts = ConvertPoints(road.pts, 0.07f);
                if (pts.Count < 2) continue;

                Color tint = surface == Surface.Asphalt
                    ? new Color(1.02f, 1.02f, 1.04f)
                    : surface == Surface.Cobble
                        ? new Color(1.0f, 0.98f, 0.94f)
                        : Color.white;
                float tile = surface == Surface.Cobble ? 3.2f : 4.5f;
                AddRibbon(SurfaceBuilder(ctx, surface), pts, width, tint,
                          0f, 1f / tile);

                bool paved = surface == Surface.Asphalt ||
                             surface == Surface.Cobble;
                if (paved && width >= 6f)
                    AddSidewalks(ctx, pts, width);
                if (surface == Surface.Asphalt && width >= 7f)
                    AddCenterLine(ctx, pts, road.type);
                ctx.Result.RoadCount++;

                if (IsDrivable(road.type))
                {
                    var path = new RoadPath
                    {
                        Name = road.name, Type = road.type, Points = pts
                    };
                    path.Length = PathLength(pts);
                    if (path.Length > 15f)
                        ctx.Result.DrivableRoads.Add(path);
                }
            }
            AddCrosswalks(ctx);
        }

        /// <summary>Fita ao longo da polilinha abraçando o relevo:
        /// cada canto amostra a altura do terreno na sua posição.
        /// UV: u atravessa a via, v acompanha o comprimento.</summary>
        private static void AddRibbon(MeshBuilder builder, List<Vector3> pts,
                                      float width, Color color,
                                      float yLift, float uvScale)
        {
            float half = width * 0.5f;
            float dist = 0f;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector3 a = pts[i], b = pts[i + 1];
                Vector3 dir = b - a; dir.y = 0f;
                float segLen = dir.magnitude;
                if (segLen < 0.05f) continue;
                dir /= segLen;
                Vector3 side = new Vector3(dir.z, 0f, -dir.x) * half;
                Vector3 aL = OnGround(a - side, 0.07f + yLift);
                Vector3 aR = OnGround(a + side, 0.07f + yLift);
                Vector3 bR = OnGround(b + side, 0.07f + yLift);
                Vector3 bL = OnGround(b - side, 0.07f + yLift);
                float u = width * uvScale;
                float v0 = dist * uvScale;
                float v1 = (dist + segLen) * uvScale;
                builder.AddQuadUv(aR, aL, bL, bR, color, Vector3.up,
                    new Vector2(u, v0), new Vector2(0f, v0),
                    new Vector2(0f, v1), new Vector2(u, v1));
                dist += segLen;
            }
        }

        /// <summary>Calçada de concreto + sarjeta (meio-fio) dos dois
        /// lados das vias pavimentadas largas.</summary>
        private static void AddSidewalks(Ctx ctx, List<Vector3> pts, float width)
        {
            const float walkWidth = 1.6f;
            float half = width * 0.5f;
            Color walkTint = new Color(0.98f, 0.97f, 0.94f);
            Color curbTint = new Color(0.82f, 0.81f, 0.78f);
            float dist = 0f;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector3 a = pts[i], b = pts[i + 1];
                Vector3 dir = b - a; dir.y = 0f;
                float segLen = dir.magnitude;
                if (segLen < 0.05f) continue;
                dir /= segLen;
                Vector3 sideDir = new Vector3(dir.z, 0f, -dir.x);
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 inner = sideDir * (s * half);
                    Vector3 outer = sideDir * (s * (half + walkWidth));
                    Vector3 aIn = OnGround(a + inner, 0.20f);
                    Vector3 aOut = OnGround(a + outer, 0.20f);
                    Vector3 bOut = OnGround(b + outer, 0.20f);
                    Vector3 bIn = OnGround(b + inner, 0.20f);
                    float v0 = dist * 0.3f, v1 = (dist + segLen) * 0.3f;
                    // topo da calçada
                    ctx.B.Concrete.AddQuadUv(aIn, aOut, bOut, bIn, walkTint,
                        Vector3.up, new Vector2(0f, v0),
                        new Vector2(walkWidth * 0.3f, v0),
                        new Vector2(walkWidth * 0.3f, v1),
                        new Vector2(0f, v1));
                    // sarjeta/meio-fio (face vertical até o leito da rua)
                    Vector3 aLow = OnGround(a + inner, 0.05f);
                    Vector3 bLow = OnGround(b + inner, 0.05f);
                    ctx.B.Concrete.AddQuad(aLow, bLow, bIn, aIn, curbTint,
                                           sideDir * s);
                }
                dist += segLen;
            }
        }

        /// <summary>Faixa central tracejada gasta + linhas de bordo nas
        /// vias principais.</summary>
        private static void AddCenterLine(Ctx ctx, List<Vector3> pts, string type)
        {
            Color worn = new Color(0.88f, 0.85f, 0.72f);
            Color edge = new Color(0.85f, 0.85f, 0.82f);
            float width = RoadWidth(type);
            float dist = 0f;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector3 a = pts[i], b = pts[i + 1];
                Vector3 dir = b - a; dir.y = 0f;
                float segLen = dir.magnitude;
                if (segLen < 0.05f) continue;
                dir /= segLen;
                Vector3 sideDir = new Vector3(dir.z, 0f, -dir.x);
                // tracejado: 3 m pintado, 4 m apagado (gasto de verdade)
                for (float d = 0f; d < segLen; d += 1.5f)
                {
                    float phase = (dist + d) % 7f;
                    if (phase > 3f) continue;
                    float d1 = Mathf.Min(d + 1.5f, segLen);
                    Vector3 p0 = a + dir * d, p1 = a + dir * d1;
                    Vector3 s = sideDir * 0.09f;
                    ctx.B.Plain.AddQuad(
                        OnGround(p0 - s, 0.10f), OnGround(p0 + s, 0.10f),
                        OnGround(p1 + s, 0.10f), OnGround(p1 - s, 0.10f),
                        worn, Vector3.up);
                }
                if (type == "primary" || type == "secondary" ||
                    type == "trunk")
                {
                    for (int sgn = -1; sgn <= 1; sgn += 2)
                    {
                        Vector3 off = sideDir * (sgn * (width * 0.5f - 0.4f));
                        Vector3 s = sideDir * 0.07f;
                        ctx.B.Plain.AddQuad(
                            OnGround(a + off - s, 0.10f),
                            OnGround(a + off + s, 0.10f),
                            OnGround(b + off + s, 0.10f),
                            OnGround(b + off - s, 0.10f), edge, Vector3.up);
                    }
                }
                dist += segLen;
            }
        }

        /// <summary>Faixas de pedestre (zebra gasta) nos cruzamentos
        /// principais perto do centro.</summary>
        private static void AddCrosswalks(Ctx ctx)
        {
            var degree = new Dictionary<long, int>();
            var sample = new Dictionary<long, Vector3>();
            var direction = new Dictionary<long, Vector3>();
            var widths = new Dictionary<long, float>();
            foreach (RoadPath road in ctx.Result.DrivableRoads)
            {
                for (int i = 0; i < road.Points.Count; i++)
                {
                    Vector3 p = road.Points[i];
                    long key = NodeKey(p);
                    int deg;
                    degree.TryGetValue(key, out deg);
                    degree[key] = deg + 1;
                    if (!sample.ContainsKey(key))
                    {
                        sample[key] = p;
                        widths[key] = RoadWidth(road.Type);
                        Vector3 dir = i + 1 < road.Points.Count
                            ? road.Points[i + 1] - p
                            : p - road.Points[i - 1];
                        dir.y = 0f;
                        direction[key] = dir.sqrMagnitude > 0.01f
                            ? dir.normalized : Vector3.forward;
                    }
                }
            }
            int cap = ctx.Limit(40, 70, 110);
            int placed = 0;
            Color zebra = new Color(0.90f, 0.89f, 0.84f);
            foreach (KeyValuePair<long, int> pair in degree)
            {
                if (placed >= cap) break;
                if (pair.Value < 3) continue;
                Vector3 center = sample[pair.Key];
                if (Vector3.Distance(center, ctx.Center) > 1500f) continue;
                if ((Math.Abs(HashOf(center)) % 3) != 0) continue;
                Vector3 dir = direction[pair.Key];
                Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                float half = widths[pair.Key] * 0.5f - 0.5f;
                Vector3 origin = center + dir * (half + 1.6f);
                for (float off = -half; off < half; off += 0.95f)
                {
                    Vector3 p0 = origin + side * off - dir * 1.3f;
                    Vector3 p1 = origin + side * (off + 0.5f) - dir * 1.3f;
                    Vector3 p2 = origin + side * (off + 0.5f) + dir * 1.3f;
                    Vector3 p3 = origin + side * off + dir * 1.3f;
                    ctx.B.Plain.AddQuad(OnGround(p0, 0.10f), OnGround(p1, 0.10f),
                                        OnGround(p2, 0.10f), OnGround(p3, 0.10f),
                                        zebra, Vector3.up);
                }
                placed++;
            }
        }

        private static long NodeKey(Vector3 p)
        {
            long x = Mathf.RoundToInt(p.x / 3f) + 100000;
            long z = Mathf.RoundToInt(p.z / 3f) + 100000;
            return x * 1000000L + z;
        }

        private static void AddPolygonFlat(MeshBuilder builder,
                                           List<Vector3> pts, Color color,
                                           float yLift = 0f)
        {
            var flat = new List<Vector3>(pts);
            if (IsClosed(flat)) flat.RemoveAt(flat.Count - 1);
            if (flat.Count < 3) return;
            List<int> tris = Triangulate(flat);
            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                Vector3 a = flat[tris[i]]; a.y += yLift;
                Vector3 b = flat[tris[i + 1]]; b.y += yLift;
                Vector3 c = flat[tris[i + 2]]; c.y += yLift;
                builder.AddTriangle(a, c, b, color, Vector3.up);
            }
        }

        // ---------- construções reais do OSM ----------

        private static void BuildRealBuildings(Ctx ctx)
        {
            if (ctx.Data.buildings == null) return;
            foreach (OsmBuilding b in ctx.Data.buildings)
            {
                List<Vector3> pts = ConvertPoints(b.pts, 0f, false);
                if (pts.Count < 3) continue;
                if (IsClosed(pts)) pts.RemoveAt(pts.Count - 1);
                if (pts.Count < 3) continue;
                AddRealBuilding(ctx, pts, b);
                ctx.RealBuildingCenters.Add(Centroid(pts));
                ctx.Result.BuildingCount++;
            }
        }

        private static void AddRealBuilding(Ctx ctx, List<Vector3> footprint,
                                            OsmBuilding data)
        {
            float height;
            if (data.height > 1.0) height = (float)Math.Min(data.height, 60.0);
            else if (data.levels > 0) height = (float)data.levels * 3.0f;
            else
            {
                int hash = HashOf(footprint[0]);
                height = 3.4f + (Math.Abs(hash) % 100) / 100f * 2.6f;
            }
            int seed = Math.Abs(HashOf(footprint[0]));
            Color wall = WallColors[seed % WallColors.Length];
            Color roofTint = RoofTints[(seed / 7) % RoofTints.Length];
            Vector3 centroid = Centroid(footprint);
            float baseY = GroundY(centroid.x, centroid.z) - 0.35f;
            float topY = baseY + 0.35f + height;

            int n = footprint.Count;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = footprint[i];
                Vector3 b = footprint[(i + 1) % n];
                Vector3 edge = b - a; edge.y = 0f;
                if (edge.sqrMagnitude < 0.01f) continue;
                Vector3 outward = new Vector3(edge.z, 0f, -edge.x).normalized;
                Vector3 mid = (a + b) * 0.5f;
                if (Vector3.Dot(outward, mid - centroid) < 0f)
                    outward = -outward;
                Color c = (i % 2 == 0) ? wall : wall * 0.90f;
                ctx.B.Plaster.AddQuad(
                    new Vector3(a.x, baseY, a.z), new Vector3(b.x, baseY, b.z),
                    new Vector3(b.x, topY, b.z), new Vector3(a.x, topY, a.z),
                    c, outward);
                // Platibanda (beiral de laje) no topo da parede
                Vector3 aOut = a + outward * 0.18f;
                Vector3 bOut = b + outward * 0.18f;
                ctx.B.Plaster.AddQuad(
                    new Vector3(aOut.x, topY - 0.35f, aOut.z),
                    new Vector3(bOut.x, topY - 0.35f, bOut.z),
                    new Vector3(bOut.x, topY + 0.12f, bOut.z),
                    new Vector3(aOut.x, topY + 0.12f, aOut.z),
                    c * 1.03f, outward);
                // Janelas nas paredes compridas
                float edgeLen = edge.magnitude;
                if (edgeLen > 6f)
                {
                    Vector3 dir = edge / edgeLen;
                    int windows = Mathf.FloorToInt(edgeLen / 3.2f);
                    for (int wIdx = 0; wIdx < windows; wIdx++)
                    {
                        float t = (wIdx + 0.5f) / windows;
                        Vector3 wp = Vector3.Lerp(a, b, t) + outward * 0.06f;
                        AddWindowOnWall(ctx, wp, dir, outward,
                                        baseY + 1.55f, 1.15f, 1.25f, seed + wIdx);
                        if (height > 5.2f)
                            AddWindowOnWall(ctx, wp, dir, outward,
                                            baseY + 4.35f, 1.15f, 1.25f,
                                            seed + wIdx + 40);
                    }
                }
            }

            // Telhado de telha triangulado + caixa d'água em parte deles
            List<int> tris = Triangulate(footprint);
            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                Vector3 a = footprint[tris[i]]; a.y = topY;
                Vector3 b = footprint[tris[i + 1]]; b.y = topY;
                Vector3 c = footprint[tris[i + 2]]; c.y = topY;
                ctx.B.Roof.AddTriangle(a, c, b, roofTint, Vector3.up);
            }
            if (seed % 3 == 0)
            {
                Vector3 tankPos = new Vector3(centroid.x, topY, centroid.z);
                ctx.B.Plain.AddCylinder(tankPos, 0.75f, 0.95f, 10,
                                        new Color(0.15f, 0.35f, 0.75f));
            }
        }

        /// <summary>Janela com esquadria, profundidade e soleira numa
        /// parede qualquer (dir = ao longo da parede, outward = fora).</summary>
        private static void AddWindowOnWall(Ctx ctx, Vector3 pos, Vector3 dir,
                                            Vector3 outward, float centerY,
                                            float w, float h, int seed)
        {
            Vector3 origin = new Vector3(pos.x, 0f, pos.z);
            // moldura branca saliente
            Box(ctx.B.Plain, origin, dir, outward, 0f, centerY, 0.02f,
                w + 0.16f, h + 0.16f, 0.10f, FrameWhite);
            // vidro recuado (profundidade de verdade)
            Box(ctx.B.Glass, origin, dir, outward, 0f, centerY, 0.05f,
                w, h, 0.06f, DarkGlass);
            // cruzeta da esquadria
            Box(ctx.B.Plain, origin, dir, outward, 0f, centerY, 0.09f,
                0.05f, h, 0.03f, FrameWhite);
            Box(ctx.B.Plain, origin, dir, outward, 0f, centerY, 0.09f,
                w, 0.05f, 0.03f, FrameWhite);
            // soleira
            Box(ctx.B.Concrete, origin, dir, outward, 0f,
                centerY - h * 0.5f - 0.05f, 0.08f,
                w + 0.28f, 0.09f, 0.22f, new Color(0.90f, 0.89f, 0.85f));
            // janela acesa à noite em parte das casas
            if (seed % 4 == 0)
                Box(ctx.B.Emissive, origin, dir, outward, 0f, centerY, 0.085f,
                    w * 0.92f, h * 0.92f, 0.02f, WindowGlow);
        }

        // ---------- casas geradas detalhadas ----------

        /// <summary>
        /// Casas ao longo das ruas reais onde o OSM não tem a casa
        /// desenhada. Determinístico por cidade. Estilo genérico do
        /// interior baiano (sem copiar imagem de Street View nenhuma).
        /// </summary>
        private static int GenerateStreetHouses(Ctx ctx)
        {
            if (ctx.Data.roads == null) return 0;
            System.Random rng = ctx.Rng;
            int generated = 0;
            int maxHouses = ctx.Limit(420, 650, 900);

            foreach (OsmRoad road in ctx.Data.roads)
            {
                if (generated >= maxHouses) break;
                if (road.type != "residential" && road.type != "unclassified" &&
                    road.type != "tertiary" && road.type != "living_street" &&
                    road.type != "secondary")
                    continue;

                List<Vector3> pts = ConvertPoints(road.pts, 0f, false);
                float halfRoad = RoadWidth(road.type) * 0.5f;
                bool mainRoad = road.type == "tertiary" ||
                                road.type == "secondary";
                for (int i = 0; i < pts.Count - 1 && generated < maxHouses; i++)
                {
                    Vector3 a = pts[i], b = pts[i + 1];
                    Vector3 dir = b - a; dir.y = 0f;
                    float segLen = dir.magnitude;
                    if (segLen < 8f) continue;
                    dir /= segLen;
                    Vector3 side = new Vector3(dir.z, 0f, -dir.x);

                    float spacing = 14f + (float)rng.NextDouble() * 8f;
                    for (float d = spacing * 0.5f; d < segLen; d += spacing)
                    {
                        Vector3 streetPoint = a + dir * d;
                        float distCenter = Vector3.Distance(streetPoint,
                                                            ctx.Center);
                        if (distCenter > 2700f) continue;
                        float density = distCenter < 800f ? 0.92f
                                      : distCenter < 1800f ? 0.60f : 0.30f;

                        for (int sIdx = -1; sIdx <= 1; sIdx += 2)
                        {
                            if (generated >= maxHouses) break;
                            if (rng.NextDouble() > density) continue;
                            float depth = 8f + (float)rng.NextDouble() * 4f;
                            float setback = halfRoad + 1.6f + depth * 0.5f
                                          + (float)rng.NextDouble() * 2.5f;
                            Vector3 houseCenter = streetPoint +
                                                  side * (sIdx * setback);
                            if (NearRoad(ctx, houseCenter, depth * 0.5f + 3.2f))
                                continue;
                            if (NearAny(ctx.RealBuildingCenters, houseCenter, 16f))
                                continue;
                            if (TerrainHeight.Slope(houseCenter.x,
                                                    houseCenter.z) > 0.85f)
                                continue;

                            float w = 7f + (float)rng.NextDouble() * 4f;
                            bool twoFloors = rng.NextDouble() > 0.80;
                            float h = twoFloors
                                ? 5.8f + (float)rng.NextDouble() * 1.2f
                                : 3.1f + (float)rng.NextDouble() * 1.0f;
                            bool commercial = (mainRoad || distCenter < 450f) &&
                                              rng.NextDouble() < 0.38;
                            Vector3 forward = -side * sIdx; // frente p/ rua
                            Vector3 origin = new Vector3(
                                houseCenter.x,
                                GroundY(houseCenter.x, houseCenter.z) - 0.30f,
                                houseCenter.z);
                            AddHouse(ctx, origin, dir, forward, w, depth, h,
                                     twoFloors, commercial, halfRoad);
                            generated++;
                        }
                    }
                }
            }
            return generated;
        }

        /// <summary>Uma casa/prédio misto completo, frente em +forward.</summary>
        private static void AddHouse(Ctx ctx, Vector3 origin, Vector3 right,
                                     Vector3 forward, float w, float depth,
                                     float h, bool twoFloors, bool commercial,
                                     float halfRoad)
        {
            System.Random rng = ctx.Rng;
            Color wall = WallColors[rng.Next(WallColors.Length)];
            Color roofTint = RoofTints[rng.Next(RoofTints.Length)];
            float front = depth * 0.5f;
            float groundY = 0.30f; // origin está 0,30 m abaixo do chão

            // Fundação / baldrame
            Box(ctx.B.Concrete, origin, right, forward, 0f, groundY - 0.15f,
                0f, w + 0.3f, 0.5f, depth + 0.3f,
                new Color(0.72f, 0.70f, 0.66f));
            // Paredes
            ctx.B.Plaster.AddOrientedBox(
                P(origin, right, forward, 0f, 0f, 0f), right, forward,
                new Vector3(w, h + groundY, depth), wall, wall * 0.95f);
            // Faixa/barrado na base da fachada
            Box(ctx.B.Plaster, origin, right, forward, 0f, groundY + 0.45f,
                front + 0.03f, w + 0.06f, 0.9f, 0.08f, wall * 0.78f);

            bool slabRoof = commercial || rng.NextDouble() < 0.30;
            if (slabRoof)
            {
                // Laje com platibanda e marquise
                Box(ctx.B.Concrete, origin, right, forward, 0f,
                    h + groundY + 0.12f, 0f, w + 0.5f, 0.24f, depth + 0.5f,
                    new Color(0.84f, 0.82f, 0.78f));
                Box(ctx.B.Plaster, origin, right, forward, 0f,
                    h + groundY + 0.45f, front + 0.18f, w + 0.5f, 0.55f,
                    0.18f, wall * 1.02f);
                Box(ctx.B.Plaster, origin, right, forward, -w * 0.5f - 0.16f,
                    h + groundY + 0.45f, 0f, 0.18f, 0.55f, depth + 0.5f, wall);
                Box(ctx.B.Plaster, origin, right, forward, w * 0.5f + 0.16f,
                    h + groundY + 0.45f, 0f, 0.18f, 0.55f, depth + 0.5f, wall);
            }
            else
            {
                AddGableRoof(ctx, origin, right, forward, w, depth,
                             h + groundY, 1.5f + (float)rng.NextDouble() * 0.7f,
                             roofTint, wall);
            }

            if (commercial)
                AddCommercialGroundFloor(ctx, origin, right, forward, w, front);
            else
                AddResidentialFront(ctx, origin, right, forward, w, front,
                                    groundY);

            if (twoFloors)
            {
                int windows = Mathf.Max(2, Mathf.FloorToInt(w / 2.6f));
                for (int i = 0; i < windows; i++)
                {
                    float x = -w * 0.5f + (i + 0.5f) * (w / windows);
                    Vector3 wp = P(origin, right, forward, x, 0f, front + 0.02f);
                    AddWindowOnWall(ctx, wp, right, forward,
                                    origin.y + groundY + 4.35f, 1.15f, 1.3f,
                                    rng.Next(100));
                }
                if (!commercial && rng.NextDouble() < 0.45)
                {
                    // Sacada com guarda-corpo
                    Box(ctx.B.Concrete, origin, right, forward, 0f,
                        groundY + 3.55f, front + 0.55f, w * 0.7f, 0.14f,
                        1.1f, new Color(0.88f, 0.86f, 0.82f));
                    for (int i = 0; i <= 8; i++)
                    {
                        float x = -w * 0.35f + i * (w * 0.7f / 8f);
                        Box(ctx.B.Plain, origin, right, forward, x,
                            groundY + 4.05f, front + 1.05f, 0.045f, 0.9f,
                            0.045f, new Color(0.25f, 0.25f, 0.27f));
                    }
                    Box(ctx.B.Plain, origin, right, forward, 0f,
                        groundY + 4.52f, front + 1.05f, w * 0.7f, 0.06f,
                        0.06f, new Color(0.25f, 0.25f, 0.27f));
                }
            }

            // Janelas laterais
            for (int s = -1; s <= 1; s += 2)
            {
                if (rng.NextDouble() < 0.35) continue;
                Vector3 outward = right * s;
                Vector3 wp = P(origin, right, forward, s * (w * 0.5f + 0.02f),
                               0f, (float)(rng.NextDouble() - 0.5) * depth * 0.4f);
                AddWindowOnWall(ctx, wp, forward, outward,
                                origin.y + groundY + 1.7f, 1.0f, 1.15f,
                                rng.Next(100));
            }

            AddRoofAccessories(ctx, origin, right, forward, w, depth,
                               h + groundY, slabRoof);
            if (!commercial)
                AddFrontWallAndGate(ctx, origin, right, forward, w, front,
                                    groundY, wall);
        }

        private static void AddResidentialFront(Ctx ctx, Vector3 origin,
                                                Vector3 right, Vector3 forward,
                                                float w, float front,
                                                float groundY)
        {
            System.Random rng = ctx.Rng;
            // Porta com batente, degrau e (às vezes) varanda
            float doorX = w * 0.24f;
            Box(ctx.B.Plain, origin, right, forward, doorX, groundY + 1.08f,
                front + 0.04f, 1.06f, 2.22f, 0.12f, FrameWhite);
            Color doorColor = SignColors[rng.Next(SignColors.Length)] * 0.85f;
            Box(ctx.B.Plain, origin, right, forward, doorX, groundY + 1.05f,
                front + 0.08f, 0.92f, 2.10f, 0.08f, doorColor);
            Box(ctx.B.Plain, origin, right, forward, doorX + 0.34f,
                groundY + 1.05f, front + 0.14f, 0.05f, 0.05f, 0.05f,
                new Color(0.80f, 0.72f, 0.35f)); // maçaneta
            Box(ctx.B.Concrete, origin, right, forward, doorX, groundY + 0.06f,
                front + 0.45f, 1.5f, 0.14f, 0.9f,
                new Color(0.84f, 0.82f, 0.78f));

            // Janelas da frente com veneziana em parte delas
            int windows = w > 9f ? 3 : 2;
            for (int i = 0; i < windows; i++)
            {
                float x = -w * 0.5f + (i + 0.5f) * (w / windows);
                if (Mathf.Abs(x - doorX) < 1.3f) continue;
                Vector3 wp = P(origin, right, forward, x, 0f, front + 0.02f);
                AddWindowOnWall(ctx, wp, right, forward,
                                origin.y + groundY + 1.75f, 1.25f, 1.35f,
                                rng.Next(100));
                if (rng.NextDouble() < 0.4)
                {
                    Color shutter = SignColors[rng.Next(SignColors.Length)];
                    Box(ctx.B.Plain, origin, right, forward, x - 0.85f,
                        groundY + 1.75f, front + 0.06f, 0.42f, 1.35f, 0.05f,
                        shutter);
                    Box(ctx.B.Plain, origin, right, forward, x + 0.85f,
                        groundY + 1.75f, front + 0.06f, 0.42f, 1.35f, 0.05f,
                        shutter);
                }
            }

            if (rng.NextDouble() < 0.42)
            {
                // Varanda: laje fina sobre duas colunas + piso
                float porchW = w * 0.72f;
                Box(ctx.B.Concrete, origin, right, forward, 0f,
                    groundY + 0.10f, front + 1.0f, porchW, 0.20f, 2.0f,
                    new Color(0.86f, 0.80f, 0.72f));
                Box(ctx.B.Roof, origin, right, forward, 0f,
                    groundY + 2.85f, front + 1.0f, porchW + 0.5f, 0.16f,
                    2.4f, RoofTints[rng.Next(RoofTints.Length)]);
                for (int s = -1; s <= 1; s += 2)
                    ctx.B.Plaster.AddCylinder(
                        P(origin, right, forward, s * porchW * 0.46f,
                          groundY + 0.2f, front + 1.85f),
                        0.11f, 2.55f, 8, FrameWhite);
            }
        }

        private static void AddCommercialGroundFloor(Ctx ctx, Vector3 origin,
                                                     Vector3 right,
                                                     Vector3 forward,
                                                     float w, float front)
        {
            System.Random rng = ctx.Rng;
            float groundY = 0.30f;
            // Vão comercial aberto e escuro + pilares
            Box(ctx.B.Plain, origin, right, forward, 0f, groundY + 1.45f,
                front + 0.03f, w * 0.86f, 2.9f, 0.14f,
                new Color(0.10f, 0.10f, 0.11f));
            // Vitrine de vidro com reflexo
            Box(ctx.B.Glass, origin, right, forward, -w * 0.20f,
                groundY + 1.35f, front + 0.12f, w * 0.44f, 2.3f, 0.06f,
                DarkGlass);
            for (int s = -1; s <= 1; s += 2)
                Box(ctx.B.Plaster, origin, right, forward, s * w * 0.46f,
                    groundY + 1.5f, front + 0.10f, 0.32f, 3.0f, 0.32f,
                    FrameWhite);
            // Marquise + placa genérica (sem letreiro copiado de ninguém)
            Box(ctx.B.Concrete, origin, right, forward, 0f, groundY + 3.05f,
                front + 0.85f, w + 0.4f, 0.18f, 1.9f,
                new Color(0.88f, 0.86f, 0.82f));
            Color sign = SignColors[rng.Next(SignColors.Length)];
            Box(ctx.B.Plain, origin, right, forward, 0f, groundY + 3.55f,
                front + 0.14f, w * 0.92f, 0.85f, 0.16f, sign);
            Box(ctx.B.Emissive, origin, right, forward, 0f, groundY + 3.55f,
                front + 0.23f, w * 0.80f, 0.55f, 0.03f,
                new Color(1.0f, 0.95f, 0.85f));
            // Toldo inclinado em parte das lojas
            if (rng.NextDouble() < 0.5)
            {
                Vector3 a = P(origin, right, forward, -w * 0.42f,
                              groundY + 2.75f, front + 0.15f);
                Vector3 b = P(origin, right, forward, w * 0.42f,
                              groundY + 2.75f, front + 0.15f);
                Vector3 c = P(origin, right, forward, w * 0.42f,
                              groundY + 2.25f, front + 1.55f);
                Vector3 d = P(origin, right, forward, -w * 0.42f,
                              groundY + 2.25f, front + 1.55f);
                ctx.B.Plain.AddQuad(a, b, c, d, sign * 1.05f,
                                    (forward + Vector3.up).normalized);
            }
            // Calçada da loja
            Box(ctx.B.Concrete, origin, right, forward, 0f, groundY + 0.05f,
                front + 1.1f, w + 0.6f, 0.12f, 2.2f,
                new Color(0.86f, 0.84f, 0.80f));
        }

        /// <summary>Telhado de duas águas com beiral, cumeeira, calha e
        /// descida (cano) — telha cerâmica texturizada.</summary>
        private static void AddGableRoof(Ctx ctx, Vector3 origin, Vector3 right,
                                         Vector3 forward, float w, float depth,
                                         float wallTopY, float roofH,
                                         Color roofTint, Color wall)
        {
            const float ov = 0.55f; // beiral
            float hw = w * 0.5f + ov;
            float hd = depth * 0.5f + ov;
            float eaveY = wallTopY + 0.05f;
            float ridgeY = wallTopY + roofH;
            // Água da frente e de trás
            Vector3 f0 = P(origin, right, forward, -hw, eaveY, hd);
            Vector3 f1 = P(origin, right, forward, hw, eaveY, hd);
            Vector3 r1 = P(origin, right, forward, hw, ridgeY, 0f);
            Vector3 r0 = P(origin, right, forward, -hw, ridgeY, 0f);
            Vector3 b0 = P(origin, right, forward, hw, eaveY, -hd);
            Vector3 b1 = P(origin, right, forward, -hw, eaveY, -hd);
            Vector3 nFront = (forward * roofH + Vector3.up * hd).normalized;
            Vector3 nBack = (-forward * roofH + Vector3.up * hd).normalized;
            ctx.B.Roof.AddQuad(f0, f1, r1, r0, roofTint, nFront);
            ctx.B.Roof.AddQuad(b0, b1, r0, r1, roofTint * 0.94f, nBack);
            // Testeiras (triângulos das empenas)
            float gw = w * 0.5f, gd = depth * 0.5f;
            ctx.B.Plaster.AddTriangle(
                P(origin, right, forward, gw, wallTopY, gd),
                P(origin, right, forward, gw, wallTopY, -gd),
                P(origin, right, forward, gw, ridgeY - 0.05f, 0f),
                wall, right);
            ctx.B.Plaster.AddTriangle(
                P(origin, right, forward, -gw, wallTopY, -gd),
                P(origin, right, forward, -gw, wallTopY, gd),
                P(origin, right, forward, -gw, ridgeY - 0.05f, 0f),
                wall * 0.94f, -right);
            // Cumeeira (telha de cumeeira)
            ctx.B.Roof.AddBeam(r0, r1, 0.11f, roofTint * 0.88f, 6);
            // Calha na frente + cano de descida no canto
            Box(ctx.B.Plain, origin, right, forward, 0f, eaveY - 0.06f,
                hd + 0.02f, w + ov * 2f, 0.13f, 0.16f,
                new Color(0.78f, 0.79f, 0.80f));
            Vector3 pipeTop = P(origin, right, forward, hw - 0.25f,
                                eaveY - 0.1f, hd);
            ctx.B.Plain.AddBeam(pipeTop, pipeTop + Vector3.down * (eaveY - 0.2f),
                                0.045f, new Color(0.85f, 0.85f, 0.86f), 5);
        }

        /// <summary>Caixa d'água, antena/parabólica e ar-condicionado.</summary>
        private static void AddRoofAccessories(Ctx ctx, Vector3 origin,
                                               Vector3 right, Vector3 forward,
                                               float w, float depth,
                                               float topY, bool slabRoof)
        {
            System.Random rng = ctx.Rng;
            float roofY = slabRoof ? topY + 0.25f : topY + 0.9f;
            if (rng.NextDouble() < 0.62)
            {
                // Caixa d'água azul/preta (clássica do interior)
                float x = (float)(rng.NextDouble() - 0.5) * w * 0.55f;
                float z = (float)(rng.NextDouble() - 0.5) * depth * 0.45f;
                Color tank = rng.NextDouble() < 0.7
                    ? new Color(0.12f, 0.32f, 0.78f)
                    : new Color(0.16f, 0.16f, 0.18f);
                Vector3 basePos = P(origin, right, forward, x, roofY, z);
                if (!slabRoof)
                {
                    // torrezinha de alvenaria sob a caixa
                    Box(ctx.B.Plaster, origin, right, forward, x,
                        topY + 0.45f, z, 1.7f, 1.1f, 1.7f,
                        new Color(0.88f, 0.84f, 0.78f));
                }
                ctx.B.Plain.AddCylinder(basePos, 0.72f, 0.9f, 10, tank);
                ctx.B.Plain.AddCylinder(basePos + Vector3.up * 0.9f, 0.78f,
                                        0.10f, 10, tank * 0.85f);
            }
            if (rng.NextDouble() < 0.55)
            {
                // Antena de TV (mastro + travessas)
                float x = (float)(rng.NextDouble() - 0.5) * w * 0.7f;
                Vector3 basePos = P(origin, right, forward, x, roofY, 0f);
                Vector3 top = basePos + Vector3.up * 2.6f;
                ctx.B.Plain.AddBeam(basePos, top, 0.025f,
                                    new Color(0.55f, 0.56f, 0.58f), 4);
                for (int i = 0; i < 3; i++)
                {
                    float y = 1.7f + i * 0.4f;
                    float len = 0.85f - i * 0.18f;
                    ctx.B.Plain.AddBeam(basePos + Vector3.up * y - right * len,
                                        basePos + Vector3.up * y + right * len,
                                        0.015f, new Color(0.55f, 0.56f, 0.58f), 4);
                }
            }
            else if (rng.NextDouble() < 0.45)
            {
                // Parabólica apontada para o céu
                float x = (float)(rng.NextDouble() - 0.5) * w * 0.6f;
                Vector3 basePos = P(origin, right, forward, x, roofY,
                                    depth * 0.18f);
                ctx.B.Plain.AddBeam(basePos, basePos + Vector3.up * 0.8f,
                                    0.04f, new Color(0.6f, 0.6f, 0.62f), 5);
                Vector3 dishCenter = basePos + Vector3.up * 1.05f;
                Vector3 dishForward = (forward * 0.7f + Vector3.up).normalized;
                ctx.B.Plain.AddDisc(dishCenter, right, dishForward, 0.62f, 12,
                                    new Color(0.88f, 0.88f, 0.90f));
            }
            if (rng.NextDouble() < 0.40)
            {
                // Ar-condicionado split na parede da frente
                float x = (float)(rng.NextDouble() - 0.5) * w * 0.6f;
                Box(ctx.B.Plain, origin, right, forward, x, topY - 0.75f,
                    depth * 0.5f + 0.22f, 0.85f, 0.62f, 0.32f,
                    new Color(0.92f, 0.92f, 0.90f));
                Box(ctx.B.Plain, origin, right, forward, x, topY - 0.75f,
                    depth * 0.5f + 0.40f, 0.72f, 0.48f, 0.03f,
                    new Color(0.45f, 0.46f, 0.48f));
            }
        }

        /// <summary>Muro da frente com chapim e portão vazado.</summary>
        private static void AddFrontWallAndGate(Ctx ctx, Vector3 origin,
                                                Vector3 right, Vector3 forward,
                                                float w, float front,
                                                float groundY, Color wall)
        {
            System.Random rng = ctx.Rng;
            if (rng.NextDouble() < 0.22) return; // casa sem muro
            float lotFront = front + 2.6f + (float)rng.NextDouble() * 1.6f;
            float wallH = 1.35f + (float)rng.NextDouble() * 0.65f;
            float gateW = 2.6f;
            float gateX = w * 0.22f;
            Color muro = wall * 0.96f;
            Color chapim = new Color(0.86f, 0.84f, 0.80f);

            // Dois trechos de muro (antes/depois do portão)
            float leftEdge = -w * 0.62f, rightEdge = w * 0.62f;
            AddWallSegment(ctx, origin, right, forward, leftEdge,
                           gateX - gateW * 0.5f, lotFront, wallH, groundY,
                           muro, chapim);
            AddWallSegment(ctx, origin, right, forward, gateX + gateW * 0.5f,
                           rightEdge, lotFront, wallH, groundY, muro, chapim);
            // Laterais curtas voltando para a casa
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s < 0 ? leftEdge : rightEdge;
                Box(ctx.B.Plaster, origin, right, forward, x,
                    groundY + wallH * 0.5f, (front + lotFront) * 0.5f,
                    0.16f, wallH, lotFront - front, muro * 0.94f);
            }
            // Portão vazado: moldura + barras verticais
            Color gateColor = new Color(0.22f, 0.23f, 0.25f);
            float gateH = wallH + 0.25f;
            Box(ctx.B.Plain, origin, right, forward, gateX,
                groundY + gateH - 0.05f, lotFront, gateW, 0.09f, 0.06f,
                gateColor);
            Box(ctx.B.Plain, origin, right, forward, gateX,
                groundY + 0.18f, lotFront, gateW, 0.09f, 0.06f, gateColor);
            int bars = 9;
            for (int i = 0; i < bars; i++)
            {
                float x = gateX - gateW * 0.5f + (i + 0.5f) * (gateW / bars);
                Box(ctx.B.Plain, origin, right, forward, x,
                    groundY + gateH * 0.5f, lotFront, 0.045f, gateH, 0.045f,
                    gateColor);
            }
            // Pilares do portão com luminária
            for (int s = -1; s <= 1; s += 2)
            {
                float x = gateX + s * (gateW * 0.5f + 0.14f);
                Box(ctx.B.Plaster, origin, right, forward, x,
                    groundY + (wallH + 0.45f) * 0.5f, lotFront, 0.30f,
                    wallH + 0.45f, 0.30f, muro);
                Box(ctx.B.Emissive, origin, right, forward, x,
                    groundY + wallH + 0.58f, lotFront, 0.20f, 0.20f, 0.20f,
                    LampGlow);
            }
        }

        private static void AddWallSegment(Ctx ctx, Vector3 origin,
                                           Vector3 right, Vector3 forward,
                                           float x0, float x1, float z,
                                           float wallH, float groundY,
                                           Color muro, Color chapim)
        {
            float len = x1 - x0;
            if (len < 0.3f) return;
            float cx = (x0 + x1) * 0.5f;
            Box(ctx.B.Plaster, origin, right, forward, cx,
                groundY + wallH * 0.5f, z, len, wallH, 0.16f, muro);
            // chapim (pingadeira de concreto no topo do muro)
            Box(ctx.B.Concrete, origin, right, forward, cx,
                groundY + wallH + 0.05f, z, len + 0.05f, 0.10f, 0.30f, chapim);
        }

        // ---------- POIs tipados com letreiro do nome real ----------

        private enum PoiType
        {
            Church, School, Pharmacy, Restaurant, Commerce, Health,
            TownHall, Square, Fuel, Market, Bank, Hotel, Pitch, Park,
            Generic
        }

        private static PoiType ClassifyPoi(OsmPoi poi)
        {
            string name = (poi.name ?? "").ToLowerInvariant();
            string kind = poi.kind ?? "";
            if (kind == "place_of_worship" || name.Contains("igreja") ||
                name.Contains("capela") || name.Contains("paróquia") ||
                name.Contains("paroquia"))
                return PoiType.Church;
            if (kind == "school" || kind == "university" ||
                kind == "kindergarten" || name.Contains("escola") ||
                name.Contains("colégio") || name.Contains("colegio") ||
                name.Contains("universidade") || name.Contains("creche"))
                return PoiType.School;
            if (kind == "pharmacy" || name.Contains("farmácia") ||
                name.Contains("farmacia") || name.Contains("drogaria"))
                return PoiType.Pharmacy;
            if (kind == "restaurant" || kind == "fast_food" ||
                kind == "cafe" || name.Contains("restaurante") ||
                name.Contains("lanchonete") || name.Contains("pizzaria") ||
                name.Contains("bar ") || name.Contains("padaria"))
                return PoiType.Restaurant;
            if (kind == "hospital" || kind == "clinic" ||
                name.Contains("hospital") || name.Contains("posto de saúde") ||
                name.Contains("posto de saude") || name.Contains("ubs") ||
                name.Contains("clínica") || name.Contains("clinica"))
                return PoiType.Health;
            if (kind == "townhall" || name.Contains("prefeitura") ||
                name.Contains("câmara") || name.Contains("camara municipal"))
                return PoiType.TownHall;
            if (kind == "fuel" || name.Contains("posto ") &&
                !name.Contains("saúde") && !name.Contains("saude"))
                return PoiType.Fuel;
            if (kind == "marketplace" || name.Contains("mercado"))
                return PoiType.Market;
            if (kind == "bank" || name.Contains("banco") ||
                name.Contains("sicoob") || name.Contains("caixa econômica"))
                return PoiType.Bank;
            if (kind == "hotel" || kind == "guest_house" ||
                name.Contains("hotel") || name.Contains("pousada"))
                return PoiType.Hotel;
            if (kind == "pitch" || kind == "stadium" ||
                name.Contains("estádio") || name.Contains("estadio") ||
                name.Contains("quadra"))
                return PoiType.Pitch;
            if (name.Contains("praça") || name.Contains("praca") ||
                name.Contains("largo"))
                return PoiType.Square;
            if (kind == "park" || kind == "garden")
                return PoiType.Park;
            if (kind == "supermarket" || kind == "convenience" ||
                kind == "shop" || name.Contains("loja") ||
                name.Contains("comercial"))
                return PoiType.Commerce;
            return PoiType.Generic;
        }

        private static void BuildPois(Ctx ctx)
        {
            if (ctx.Data.pois == null) return;
            foreach (OsmPoi poi in ctx.Data.pois)
            {
                Vector3 pos = GeoMath.ToLocal(poi.lat, poi.lon, 0f);
                Vector3 groundPos = OnGround(pos, 0f);
                ctx.Result.Pois.Add(new PoiInfo
                {
                    Name = poi.name, Kind = poi.kind, Position = groundPos
                });

                // Frente virada para a rua mais próxima
                Vector3 forward = NearestRoadDirection(ctx, pos);
                Vector3 right = new Vector3(forward.z, 0f, -forward.x);
                Vector3 origin = new Vector3(pos.x, groundPos.y - 0.25f, pos.z);
                PoiType type = ClassifyPoi(poi);
                switch (type)
                {
                    case PoiType.Church: BuildChurch(ctx, origin, right, forward); break;
                    case PoiType.School: BuildSchool(ctx, origin, right, forward); break;
                    case PoiType.Health: BuildHealth(ctx, origin, right, forward); break;
                    case PoiType.TownHall: BuildTownHall(ctx, origin, right, forward); break;
                    case PoiType.Square: BuildSquare(ctx, origin, right, forward); break;
                    case PoiType.Fuel: BuildFuelStation(ctx, origin, right, forward); break;
                    case PoiType.Pitch: BuildPitch(ctx, origin, right, forward); break;
                    case PoiType.Park: BuildPark(ctx, origin, right, forward); break;
                    case PoiType.Pharmacy:
                        BuildShopPoi(ctx, origin, right, forward,
                                     new Color(0.08f, 0.62f, 0.34f), true);
                        break;
                    case PoiType.Restaurant:
                        BuildShopPoi(ctx, origin, right, forward,
                                     new Color(0.88f, 0.42f, 0.14f), false);
                        break;
                    case PoiType.Market:
                        BuildMarket(ctx, origin, right, forward);
                        break;
                    case PoiType.Bank:
                        BuildShopPoi(ctx, origin, right, forward,
                                     new Color(0.10f, 0.35f, 0.75f), false);
                        break;
                    case PoiType.Hotel:
                        BuildHotel(ctx, origin, right, forward);
                        break;
                    default:
                        BuildShopPoi(ctx, origin, right, forward,
                                     SignColors[Math.Abs(HashOf(pos)) %
                                                SignColors.Length], false);
                        break;
                }
                // Letreiro com o nome REAL do OpenStreetMap
                float signY = 4.15f, signZ = 5.48f;
                if (type == PoiType.Square || type == PoiType.Park)
                { signY = 2.6f; signZ = 9.68f; }
                else if (type == PoiType.Pitch)
                { signY = 2.6f; signZ = 14.68f; }
                else if (type == PoiType.Church)
                { signY = 2.6f; signZ = 10.35f; }
                else if (type == PoiType.Market)
                { signZ = 6.95f; }
                else if (type == PoiType.School)
                { signZ = 4.80f; }
                CreateSign(ctx, origin, right, forward, poi.name,
                           signY, signZ, 11f);
            }
        }

        private static Vector3 NearestRoadDirection(Ctx ctx, Vector3 pos)
        {
            Vector3 best = Vector3.zero;
            float bestDist = float.MaxValue;
            foreach (RoadPath road in ctx.Result.DrivableRoads)
                foreach (Vector3 p in road.Points)
                {
                    float dx = p.x - pos.x, dz = p.z - pos.z;
                    float d = dx * dx + dz * dz;
                    if (d < bestDist) { bestDist = d; best = p; }
                }
            if (bestDist == float.MaxValue || bestDist < 4f)
            {
                Vector3 toCenter = ctx.Center - pos;
                toCenter.y = 0f;
                return toCenter.sqrMagnitude > 1f
                    ? toCenter.normalized : Vector3.back;
            }
            Vector3 dir = best - pos;
            dir.y = 0f;
            return dir.normalized;
        }

        // --- letreiro (TextMesh, fonte builtin, falha segura) ---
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

        private static void CreateSign(Ctx ctx, Vector3 origin, Vector3 right,
                                       Vector3 forward, string text,
                                       float y, float z, float maxWidth)
        {
            if (string.IsNullOrEmpty(text)) return;
            Font font = SignFont;
            if (font == null) return; // sem fonte, fica só a placa colorida
            string label = text.Trim();
            if (label.Length > 42) label = label.Substring(0, 42);

            var go = new GameObject("Letreiro_" + label);
            go.transform.SetParent(ctx.Root, false);
            go.transform.position = P(origin, right, forward, 0f, y, z);
            // TextMesh lê de frente olhando para -Z do objeto
            go.transform.rotation = Quaternion.LookRotation(-forward,
                                                            Vector3.up);
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.text = label;
            tm.fontSize = 100;
            float height = 0.62f;
            float estimatedWidth = height * 0.58f * label.Length;
            if (estimatedWidth > maxWidth)
                height *= maxWidth / estimatedWidth;
            tm.characterSize = height / 10f; // fontSize 100 -> altura ~height
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = Color.white;
            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = font.material;
                renderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        /// <summary>Placa colorida atrás do letreiro.</summary>
        private static void SignBand(Ctx ctx, Vector3 origin, Vector3 right,
                                     Vector3 forward, float y, float z,
                                     float width, Color color)
        {
            Box(ctx.B.Plain, origin, right, forward, 0f, y, z,
                width, 0.95f, 0.16f, color);
            Box(ctx.B.Emissive, origin, right, forward, 0f, y, z + 0.09f,
                width * 0.96f, 0.80f, 0.03f,
                new Color(0.35f, 0.35f, 0.38f));
        }

        private static void BuildChurch(Ctx ctx, Vector3 origin, Vector3 right,
                                        Vector3 forward)
        {
            Color white = new Color(0.96f, 0.94f, 0.90f);
            // Nave
            ctx.B.Plaster.AddOrientedBox(
                P(origin, right, forward, 0f, 0f, -2f), right, forward,
                new Vector3(9f, 6.2f, 15f), white, white);
            AddGableRoof(ctx, P(origin, right, forward, 0f, 0f, -2f),
                         right, forward, 9f, 15f, 6.2f, 2.6f,
                         RoofTints[0], white);
            // Torre sineira na frente com pirâmide e cruz
            ctx.B.Plaster.AddOrientedBox(
                P(origin, right, forward, 0f, 0f, 6.2f), right, forward,
                new Vector3(3.4f, 11f, 3.4f), white, white);
            Box(ctx.B.Plaster, origin, right, forward, 0f, 8.6f, 7.95f,
                1.3f, 2.2f, 0.14f, new Color(0.20f, 0.18f, 0.16f)); // sino
            ctx.B.Roof.AddCone(P(origin, right, forward, 0f, 11f, 6.2f),
                               2.7f, 3.0f, 4, RoofTints[2]);
            Vector3 crossBase = P(origin, right, forward, 0f, 14f, 6.2f);
            ctx.B.Plain.AddBeam(crossBase, crossBase + Vector3.up * 1.6f,
                                0.06f, FrameWhite, 5);
            ctx.B.Plain.AddBeam(crossBase + Vector3.up * 1.15f - right * 0.45f,
                                crossBase + Vector3.up * 1.15f + right * 0.45f,
                                0.06f, FrameWhite, 5);
            // Porta em arco (retângulo + meio-círculo) e janela redonda
            Box(ctx.B.Plain, origin, right, forward, 0f, 1.65f, 7.95f,
                1.9f, 3.3f, 0.14f, new Color(0.32f, 0.20f, 0.12f));
            ctx.B.Glass.AddDisc(P(origin, right, forward, 0f, 5.6f, 7.95f),
                                right, Vector3.up, 0.85f, 14, DarkGlass);
            // Janelas laterais altas
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 3; i++)
                {
                    Vector3 wp = P(origin, right, forward, s * 4.55f, 0f,
                                   -6f + i * 4f);
                    AddWindowOnWall(ctx, wp, forward, right * s,
                                    origin.y + 3.4f, 1.1f, 2.4f, i + s);
                }
            // Placa do nome no adro
            Box(ctx.B.Plaster, origin, right, forward, 0f, 1.3f, 10.2f,
                6.5f, 2.6f, 0.35f, new Color(0.94f, 0.90f, 0.82f));
            SignBand(ctx, origin, right, forward, 2.6f, 10.2f, 6.2f,
                     new Color(0.55f, 0.38f, 0.20f));
            // Adro (piso) e degraus
            Box(ctx.B.Concrete, origin, right, forward, 0f, 0.32f, 8.6f,
                8f, 0.18f, 3.2f, new Color(0.86f, 0.84f, 0.80f));
        }

        private static void BuildSchool(Ctx ctx, Vector3 origin, Vector3 right,
                                        Vector3 forward)
        {
            Color wall = new Color(0.94f, 0.88f, 0.72f);
            Color trim = new Color(0.16f, 0.45f, 0.75f);
            // Bloco de salas 2 andares
            ctx.B.Plaster.AddOrientedBox(origin, right, forward,
                new Vector3(20f, 6.6f, 9f), wall, wall);
            Box(ctx.B.Roof, origin, right, forward, 0f, 6.85f, 0f,
                21f, 0.35f, 10f, RoofTints[1]);
            Box(ctx.B.Plain, origin, right, forward, 0f, 3.45f, 4.56f,
                20f, 0.35f, 0.10f, trim); // faixa entre andares
            for (int floor = 0; floor < 2; floor++)
                for (int i = 0; i < 7; i++)
                {
                    float x = -8.4f + i * 2.8f;
                    Vector3 wp = P(origin, right, forward, x, 0f, 4.55f);
                    AddWindowOnWall(ctx, wp, right, forward,
                                    origin.y + 1.9f + floor * 3.1f,
                                    1.5f, 1.4f, i + floor * 7);
                }
            Box(ctx.B.Plain, origin, right, forward, 0f, 1.35f, 4.60f,
                2.2f, 2.7f, 0.14f, trim); // portão de entrada
            SignBand(ctx, origin, right, forward, 4.15f, 4.62f, 12f, trim);
            // Muro com grade + quadra ao lado
            for (int s = -1; s <= 1; s += 2)
                Box(ctx.B.Plaster, origin, right, forward, s * 8.5f, 0.85f,
                    8.5f, 9f, 1.7f, 0.18f, wall * 0.95f);
            Vector3 court = P(origin, right, forward, 17f, 0.28f, 2f);
            Box(ctx.B.Concrete, court, right, forward, 0f, 0f, 0f,
                15f, 0.12f, 9f, new Color(0.55f, 0.68f, 0.62f));
            Box(ctx.B.Plain, court, right, forward, 0f, 0.08f, 0f,
                0.12f, 0.03f, 9f, FrameWhite);
            ctx.B.Plain.AddDisc(court + Vector3.up * 0.08f, right, forward,
                                1.6f, 16, new Color(0.92f, 0.92f, 0.90f));
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 goal = P(court, right, forward, s * 7.2f, 0f, 0f);
                ctx.B.Plain.AddBeam(goal + Vector3.up * 0.1f - forward * 1.5f,
                                    goal + Vector3.up * 2.2f - forward * 1.5f,
                                    0.05f, FrameWhite, 5);
                ctx.B.Plain.AddBeam(goal + Vector3.up * 0.1f + forward * 1.5f,
                                    goal + Vector3.up * 2.2f + forward * 1.5f,
                                    0.05f, FrameWhite, 5);
                ctx.B.Plain.AddBeam(goal + Vector3.up * 2.2f - forward * 1.5f,
                                    goal + Vector3.up * 2.2f + forward * 1.5f,
                                    0.05f, FrameWhite, 5);
            }
        }

        private static void BuildHealth(Ctx ctx, Vector3 origin, Vector3 right,
                                        Vector3 forward)
        {
            Color white = new Color(0.96f, 0.97f, 0.96f);
            Color green = new Color(0.10f, 0.62f, 0.38f);
            ctx.B.Plaster.AddOrientedBox(origin, right, forward,
                new Vector3(17f, 5.4f, 10f), white, white);
            Box(ctx.B.Concrete, origin, right, forward, 0f, 5.6f, 0f,
                18f, 0.35f, 11f, new Color(0.86f, 0.87f, 0.85f));
            Box(ctx.B.Plain, origin, right, forward, 0f, 3.1f, 5.06f,
                17f, 0.5f, 0.10f, green);
            // Cruz verde grande
            Box(ctx.B.Emissive, origin, right, forward, -6.8f, 4.35f, 5.10f,
                0.55f, 1.9f, 0.14f, new Color(0.15f, 0.95f, 0.45f));
            Box(ctx.B.Emissive, origin, right, forward, -6.8f, 4.35f, 5.10f,
                1.9f, 0.55f, 0.14f, new Color(0.15f, 0.95f, 0.45f));
            // Marquise da emergência + porta de vidro + rampa
            Box(ctx.B.Concrete, origin, right, forward, 0f, 3.35f, 6.6f,
                9f, 0.22f, 3.4f, new Color(0.90f, 0.90f, 0.88f));
            for (int s = -1; s <= 1; s += 2)
                ctx.B.Plain.AddCylinder(
                    P(origin, right, forward, s * 4.2f, 0.25f, 8.0f),
                    0.14f, 3.0f, 8, FrameWhite);
            Box(ctx.B.Glass, origin, right, forward, 0f, 1.55f, 5.08f,
                4.6f, 2.9f, 0.10f, DarkGlass);
            Box(ctx.B.Concrete, origin, right, forward, 0f, 0.32f, 7.2f,
                6f, 0.16f, 4.4f, new Color(0.84f, 0.84f, 0.82f));
            for (int i = 0; i < 4; i++)
            {
                float x = -7.5f + i * 5f;
                if (Mathf.Abs(x) < 3f) continue;
                Vector3 wp = P(origin, right, forward, x, 0f, 5.05f);
                AddWindowOnWall(ctx, wp, right, forward, origin.y + 2.0f,
                                1.6f, 1.4f, i);
            }
            SignBand(ctx, origin, right, forward, 4.15f, 5.35f, 12f, green);
        }

        private static void BuildTownHall(Ctx ctx, Vector3 origin, Vector3 right,
                                          Vector3 forward)
        {
            Color wall = new Color(0.95f, 0.92f, 0.84f);
            ctx.B.Plaster.AddOrientedBox(
                P(origin, right, forward, 0f, 0f, -1.5f), right, forward,
                new Vector3(18f, 6.8f, 9f), wall, wall);
            Box(ctx.B.Roof, origin, right, forward, 0f, 7.05f, -1.5f,
                19f, 0.4f, 10f, RoofTints[0]);
            // Colunas do pórtico + frontão triangular
            for (int i = 0; i < 6; i++)
            {
                float x = -7.5f + i * 3f;
                ctx.B.Plaster.AddCylinder(
                    P(origin, right, forward, x, 0.4f, 4.6f),
                    0.32f, 5.6f, 10, FrameWhite);
            }
            Box(ctx.B.Plaster, origin, right, forward, 0f, 6.35f, 4.6f,
                17.5f, 0.7f, 1.2f, FrameWhite);
            ctx.B.Plaster.AddTriangle(
                P(origin, right, forward, -6f, 6.7f, 4.6f),
                P(origin, right, forward, 6f, 6.7f, 4.6f),
                P(origin, right, forward, 0f, 8.4f, 4.6f),
                FrameWhite, forward);
            // Escadaria
            for (int i = 0; i < 3; i++)
                Box(ctx.B.Concrete, origin, right, forward, 0f,
                    0.18f + i * 0.14f, 6.4f - i * 0.55f,
                    10f, 0.16f, 1.1f, new Color(0.87f, 0.85f, 0.81f));
            Box(ctx.B.Plain, origin, right, forward, 0f, 1.9f, 3.06f,
                2.6f, 3.4f, 0.14f, new Color(0.30f, 0.20f, 0.12f));
            for (int i = 0; i < 5; i++)
            {
                float x = -6.8f + i * 3.4f;
                if (Mathf.Abs(x) < 2f) continue;
                Vector3 wp = P(origin, right, forward, x, 0f, 3.05f);
                AddWindowOnWall(ctx, wp, right, forward, origin.y + 3.6f,
                                1.4f, 2.0f, i);
            }
            SignBand(ctx, origin, right, forward, 4.15f, 5.35f, 12f,
                     new Color(0.14f, 0.38f, 0.70f));
            // Mastro com bandeira (verde/amarelo genérico)
            Vector3 poleBase = P(origin, right, forward, 8.5f, 0.25f, 7.5f);
            ctx.B.Plain.AddBeam(poleBase, poleBase + Vector3.up * 8f,
                                0.05f, new Color(0.75f, 0.76f, 0.78f), 6);
            Vector3 flagTop = poleBase + Vector3.up * 7.9f;
            ctx.B.Plain.AddQuad(flagTop, flagTop + right * 2.1f,
                                flagTop + right * 2.1f - Vector3.up * 1.35f,
                                flagTop - Vector3.up * 1.35f,
                                new Color(0.10f, 0.55f, 0.28f), forward);
            ctx.B.Plain.AddDisc(flagTop + right * 1.05f - Vector3.up * 0.67f,
                                right, Vector3.up, 0.42f, 12,
                                new Color(0.98f, 0.82f, 0.16f));
        }

        private static void BuildSquare(Ctx ctx, Vector3 origin, Vector3 right,
                                        Vector3 forward)
        {
            // Piso da praça (concreto com borda de paralelepípedo)
            ctx.B.Cobble.AddDisc(P(origin, right, forward, 0f, 0.30f, 0f),
                                 right, forward, 13.5f, 28,
                                 new Color(1.0f, 0.97f, 0.92f));
            ctx.B.Concrete.AddDisc(P(origin, right, forward, 0f, 0.36f, 0f),
                                   right, forward, 12.5f, 28,
                                   new Color(0.94f, 0.92f, 0.88f));
            // Coreto: plataforma, colunas, telhado cônico, gradil
            ctx.B.Concrete.AddCylinder(P(origin, right, forward, 0f, 0.36f, 0f),
                                       3.4f, 0.55f, 14,
                                       new Color(0.88f, 0.85f, 0.80f));
            for (int i = 0; i < 8; i++)
            {
                float ang = i * Mathf.PI * 2f / 8f;
                Vector3 colPos = P(origin, right, forward,
                                   Mathf.Cos(ang) * 2.9f, 0.9f,
                                   Mathf.Sin(ang) * 2.9f);
                ctx.B.Plaster.AddCylinder(colPos, 0.13f, 2.7f, 8, FrameWhite);
            }
            ctx.B.Roof.AddCone(P(origin, right, forward, 0f, 3.6f, 0f),
                               4.1f, 1.9f, 14, RoofTints[2]);
            ctx.B.Plain.AddBeam(P(origin, right, forward, 0f, 5.5f, 0f),
                                P(origin, right, forward, 0f, 6.3f, 0f),
                                0.05f, FrameWhite, 5);
            // Bancos e postes de luz ao redor
            for (int i = 0; i < 6; i++)
            {
                float ang = i * Mathf.PI * 2f / 6f + 0.4f;
                Vector3 benchPos = P(origin, right, forward,
                                     Mathf.Cos(ang) * 8.5f, 0.36f,
                                     Mathf.Sin(ang) * 8.5f);
                Vector3 benchRight = (right * -Mathf.Sin(ang) +
                                      forward * Mathf.Cos(ang)).normalized;
                Vector3 benchFwd = (right * Mathf.Cos(ang) +
                                    forward * Mathf.Sin(ang)).normalized;
                AddBench(ctx, benchPos, benchRight, benchFwd);
            }
            for (int i = 0; i < 4; i++)
            {
                float ang = i * Mathf.PI * 2f / 4f + 0.8f;
                Vector3 lampPos = P(origin, right, forward,
                                    Mathf.Cos(ang) * 10.5f, 0.36f,
                                    Mathf.Sin(ang) * 10.5f);
                AddParkLamp(ctx, lampPos);
            }
            // Árvores e palmeiras da praça
            for (int i = 0; i < 7; i++)
            {
                float ang = i * Mathf.PI * 2f / 7f + 0.2f;
                float radius = 11f + (i % 2) * 2.5f;
                Vector3 treePos = P(origin, right, forward,
                                    Mathf.Cos(ang) * radius, 0.25f,
                                    Mathf.Sin(ang) * radius);
                if (i % 3 == 0) AddPalm(ctx, treePos, ctx.Rng);
                else AddTree(ctx, treePos, ctx.Rng, 1.15f);
            }
            // Placa com o nome na entrada da praça
            Box(ctx.B.Plaster, origin, right, forward, 0f, 1.3f, 9.5f,
                6.5f, 2.6f, 0.35f, new Color(0.94f, 0.90f, 0.82f));
            SignBand(ctx, origin, right, forward, 2.6f, 9.5f, 6.2f,
                     new Color(0.14f, 0.45f, 0.32f));
        }

        private static void AddBench(Ctx ctx, Vector3 pos, Vector3 right,
                                     Vector3 forward)
        {
            Color wood = new Color(0.48f, 0.32f, 0.18f);
            Box(ctx.B.Plain, pos, right, forward, 0f, 0.48f, 0f,
                1.9f, 0.09f, 0.55f, wood);
            Box(ctx.B.Plain, pos, right, forward, 0f, 0.82f, -0.28f,
                1.9f, 0.55f, 0.08f, wood);
            for (int s = -1; s <= 1; s += 2)
                Box(ctx.B.Concrete, pos, right, forward, s * 0.8f, 0.24f, 0f,
                    0.14f, 0.48f, 0.55f, new Color(0.82f, 0.80f, 0.76f));
        }

        private static void AddParkLamp(Ctx ctx, Vector3 pos)
        {
            ctx.B.Plain.AddCylinder(pos, 0.07f, 3.6f, 7,
                                    new Color(0.20f, 0.28f, 0.24f));
            ctx.B.Emissive.AddSphere(pos + Vector3.up * 3.85f, 0.24f, 8, 5,
                                     LampGlow);
        }

        private static void BuildFuelStation(Ctx ctx, Vector3 origin,
                                             Vector3 right, Vector3 forward)
        {
            Color brand = new Color(0.12f, 0.45f, 0.78f);
            // Pátio de concreto
            Box(ctx.B.Concrete, origin, right, forward, 0f, 0.30f, 1f,
                22f, 0.14f, 15f, new Color(0.90f, 0.89f, 0.86f));
            // Cobertura sobre as bombas
            Box(ctx.B.Plain, origin, right, forward, 0f, 5.6f, 2.5f,
                17f, 0.45f, 9f, FrameWhite);
            Box(ctx.B.Plain, origin, right, forward, 0f, 5.15f, 7.05f,
                17f, 0.55f, 0.18f, brand);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    ctx.B.Plain.AddCylinder(
                        P(origin, right, forward, sx * 7.6f, 0.35f,
                          2.5f + sz * 3.6f),
                        0.22f, 5.0f, 9, FrameWhite);
            // Bombas
            for (int i = 0; i < 3; i++)
            {
                float x = -4.5f + i * 4.5f;
                Box(ctx.B.Plain, origin, right, forward, x, 1.05f, 2.5f,
                    0.75f, 1.45f, 0.55f, FrameWhite);
                Box(ctx.B.Plain, origin, right, forward, x, 1.35f, 2.82f,
                    0.55f, 0.55f, 0.06f, brand);
                Box(ctx.B.Emissive, origin, right, forward, x, 1.62f, 2.82f,
                    0.42f, 0.22f, 0.03f, new Color(0.85f, 0.95f, 1.0f));
            }
            // Loja de conveniência atrás
            ctx.B.Plaster.AddOrientedBox(
                P(origin, right, forward, 0f, 0f, -6.5f), right, forward,
                new Vector3(13f, 4.2f, 6f), FrameWhite, FrameWhite);
            Box(ctx.B.Glass, origin, right, forward, 0f, 1.6f, -3.42f,
                11f, 2.6f, 0.10f, DarkGlass);
            SignBand(ctx, origin, right, forward, 4.15f, 5.35f, 12f, brand);
            // Totem de preço na calçada
            Box(ctx.B.Plain, origin, right, forward, 9.5f, 2.6f, 7.5f,
                1.3f, 5.2f, 0.35f, brand);
            Box(ctx.B.Emissive, origin, right, forward, 9.5f, 3.6f, 7.72f,
                1.05f, 1.6f, 0.05f, new Color(1.0f, 0.92f, 0.70f));
        }

        private static void BuildPitch(Ctx ctx, Vector3 origin, Vector3 right,
                                       Vector3 forward)
        {
            // Campo gramado com linhas, traves e mureta
            Box(ctx.B.Terrain, origin, right, forward, 0f, 0.30f, 0f,
                42f, 0.14f, 26f, new Color(0.62f, 0.85f, 0.50f));
            Box(ctx.B.Plain, origin, right, forward, 0f, 0.39f, 0f,
                0.16f, 0.03f, 24f, FrameWhite);
            ctx.B.Plain.AddDisc(P(origin, right, forward, 0f, 0.39f, 0f),
                                right, forward, 4.2f, 20,
                                new Color(0.94f, 0.94f, 0.92f));
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 goal = P(origin, right, forward, s * 19f, 0.35f, 0f);
                ctx.B.Plain.AddBeam(goal - forward * 3.6f,
                                    goal - forward * 3.6f + Vector3.up * 2.4f,
                                    0.07f, FrameWhite, 6);
                ctx.B.Plain.AddBeam(goal + forward * 3.6f,
                                    goal + forward * 3.6f + Vector3.up * 2.4f,
                                    0.07f, FrameWhite, 6);
                ctx.B.Plain.AddBeam(goal - forward * 3.6f + Vector3.up * 2.4f,
                                    goal + forward * 3.6f + Vector3.up * 2.4f,
                                    0.07f, FrameWhite, 6);
                Box(ctx.B.Plaster, origin, right, forward, 0f, 0.75f,
                    s * 13.6f, 44f, 1.1f, 0.25f,
                    new Color(0.90f, 0.87f, 0.80f));
            }
            Box(ctx.B.Plaster, origin, right, forward, 0f, 1.3f, 14.5f,
                7f, 2.6f, 0.35f, new Color(0.94f, 0.90f, 0.82f));
            SignBand(ctx, origin, right, forward, 2.6f, 14.5f, 6.6f,
                     new Color(0.12f, 0.50f, 0.30f));
        }

        private static void BuildPark(Ctx ctx, Vector3 origin, Vector3 right,
                                      Vector3 forward)
        {
            ctx.B.Concrete.AddDisc(P(origin, right, forward, 0f, 0.30f, 0f),
                                   right, forward, 9f, 22,
                                   new Color(0.92f, 0.90f, 0.85f));
            for (int i = 0; i < 8; i++)
            {
                float ang = i * Mathf.PI * 2f / 8f + 0.3f;
                Vector3 treePos = P(origin, right, forward,
                                    Mathf.Cos(ang) * 10.5f, 0.25f,
                                    Mathf.Sin(ang) * 10.5f);
                if (i % 4 == 0) AddPalm(ctx, treePos, ctx.Rng);
                else AddTree(ctx, treePos, ctx.Rng, 1.0f);
            }
            for (int i = 0; i < 4; i++)
            {
                float ang = i * Mathf.PI * 2f / 4f + 0.7f;
                Vector3 benchPos = P(origin, right, forward,
                                     Mathf.Cos(ang) * 6f, 0.30f,
                                     Mathf.Sin(ang) * 6f);
                Vector3 benchRight = (right * -Mathf.Sin(ang) +
                                      forward * Mathf.Cos(ang)).normalized;
                Vector3 benchFwd = (right * Mathf.Cos(ang) +
                                    forward * Mathf.Sin(ang)).normalized;
                AddBench(ctx, benchPos, benchRight, benchFwd);
                AddParkLamp(ctx, P(origin, right, forward,
                                   Mathf.Cos(ang + 0.5f) * 7.5f, 0.30f,
                                   Mathf.Sin(ang + 0.5f) * 7.5f));
            }
            Box(ctx.B.Plaster, origin, right, forward, 0f, 1.3f, 9.5f,
                6.5f, 2.6f, 0.35f, new Color(0.94f, 0.90f, 0.82f));
            SignBand(ctx, origin, right, forward, 2.6f, 9.5f, 6.2f,
                     new Color(0.14f, 0.45f, 0.32f));
        }

        private static void BuildMarket(Ctx ctx, Vector3 origin, Vector3 right,
                                        Vector3 forward)
        {
            Color wall = new Color(0.93f, 0.86f, 0.70f);
            ctx.B.Plaster.AddOrientedBox(origin, right, forward,
                new Vector3(22f, 6.5f, 13f), wall, wall);
            // Telhado alto de duas águas (galpão de mercado)
            AddGableRoof(ctx, origin, right, forward, 22f, 13f, 6.5f, 3.2f,
                         RoofTints[3], wall);
            // Arcada de entradas
            for (int i = 0; i < 5; i++)
            {
                float x = -8.8f + i * 4.4f;
                Box(ctx.B.Plain, origin, right, forward, x, 1.9f, 6.56f,
                    2.6f, 3.8f, 0.14f, new Color(0.14f, 0.12f, 0.10f));
                ctx.B.Plaster.AddCylinder(
                    P(origin, right, forward, x + 2.2f, 0.25f, 6.9f),
                    0.20f, 4.4f, 8, FrameWhite);
            }
            Box(ctx.B.Plaster, origin, right, forward, 0f, 4.85f, 6.9f,
                22f, 0.5f, 0.8f, FrameWhite);
            SignBand(ctx, origin, right, forward, 4.15f, 6.78f, 13f,
                     new Color(0.80f, 0.45f, 0.14f));
        }

        private static void BuildHotel(Ctx ctx, Vector3 origin, Vector3 right,
                                       Vector3 forward)
        {
            Color wall = new Color(0.94f, 0.90f, 0.82f);
            ctx.B.Plaster.AddOrientedBox(origin, right, forward,
                new Vector3(15f, 9.5f, 10f), wall, wall);
            Box(ctx.B.Roof, origin, right, forward, 0f, 9.75f, 0f,
                16f, 0.4f, 11f, RoofTints[0]);
            for (int floor = 0; floor < 3; floor++)
                for (int i = 0; i < 5; i++)
                {
                    float x = -5.6f + i * 2.8f;
                    Vector3 wp = P(origin, right, forward, x, 0f, 5.05f);
                    AddWindowOnWall(ctx, wp, right, forward,
                                    origin.y + 2.0f + floor * 3.0f,
                                    1.4f, 1.5f, i + floor * 5);
                    if (floor > 0)
                        Box(ctx.B.Concrete, origin, right, forward, x,
                            0.95f + floor * 3.0f, 5.55f, 2.0f, 0.14f, 1.1f,
                            new Color(0.88f, 0.86f, 0.82f));
                }
            Box(ctx.B.Concrete, origin, right, forward, 0f, 3.3f, 6.2f,
                7f, 0.22f, 2.6f, new Color(0.90f, 0.88f, 0.84f));
            SignBand(ctx, origin, right, forward, 4.15f, 5.35f, 11f,
                     new Color(0.55f, 0.30f, 0.65f));
        }

        /// <summary>Loja/farmácia/restaurante/banco: vitrine, toldo,
        /// placa com o nome real (letreiro criado em BuildPois).</summary>
        private static void BuildShopPoi(Ctx ctx, Vector3 origin, Vector3 right,
                                         Vector3 forward, Color brand,
                                         bool pharmacyCross)
        {
            Color wall = new Color(0.95f, 0.93f, 0.89f);
            ctx.B.Plaster.AddOrientedBox(origin, right, forward,
                new Vector3(13f, 5.6f, 9f), wall, wall);
            Box(ctx.B.Concrete, origin, right, forward, 0f, 5.85f, 0f,
                14f, 0.35f, 10f, new Color(0.88f, 0.86f, 0.82f));
            // Vitrine ampla + porta
            Box(ctx.B.Glass, origin, right, forward, -2.2f, 1.65f, 4.56f,
                7.6f, 2.9f, 0.10f, DarkGlass);
            Box(ctx.B.Plain, origin, right, forward, 3.6f, 1.5f, 4.58f,
                1.8f, 3.0f, 0.12f, new Color(0.16f, 0.15f, 0.14f));
            for (int i = 0; i < 4; i++)
                Box(ctx.B.Plain, origin, right, forward, -5.6f + i * 2.3f,
                    1.65f, 4.64f, 0.09f, 2.9f, 0.06f, FrameWhite);
            // Toldo
            Vector3 a = P(origin, right, forward, -6.2f, 3.45f, 4.6f);
            Vector3 b = P(origin, right, forward, 6.2f, 3.45f, 4.6f);
            Vector3 c = P(origin, right, forward, 6.2f, 2.95f, 6.3f);
            Vector3 d = P(origin, right, forward, -6.2f, 2.95f, 6.3f);
            ctx.B.Plain.AddQuad(a, b, c, d, brand,
                                (forward + Vector3.up).normalized);
            SignBand(ctx, origin, right, forward, 4.15f, 5.35f, 12.5f, brand);
            if (pharmacyCross)
            {
                Box(ctx.B.Emissive, origin, right, forward, 5.6f, 4.15f, 5.55f,
                    0.42f, 1.5f, 0.16f, new Color(0.15f, 0.95f, 0.45f));
                Box(ctx.B.Emissive, origin, right, forward, 5.6f, 4.15f, 5.55f,
                    1.5f, 0.42f, 0.16f, new Color(0.15f, 0.95f, 0.45f));
            }
            // Janelas do andar de cima
            for (int i = 0; i < 4; i++)
            {
                float x = -4.8f + i * 3.2f;
                Vector3 wp = P(origin, right, forward, x, 0f, 4.55f);
                AddWindowOnWall(ctx, wp, right, forward, origin.y + 4.9f,
                                1.3f, 1.1f, i + 3);
            }
        }

        // ---------- postes e fiação densa ----------

        private static void BuildPolesAndWires(Ctx ctx)
        {
            int cap = ctx.Limit(200, 340, 520);
            int placed = 0;
            foreach (RoadPath road in ctx.Result.DrivableRoads)
            {
                if (placed >= cap) break;
                if (road.Type == "service" || road.Type == "living_street")
                    continue;
                float halfRoad = RoadWidth(road.Type) * 0.5f;
                int sideSign = (Math.Abs(HashOf(road.Points[0])) % 2 == 0)
                    ? 1 : -1;
                Vector3 prevTop = Vector3.zero;
                Vector3 prevCrossA = Vector3.zero, prevCrossB = Vector3.zero;
                bool hasPrev = false;
                float distSincePole = 20f + (float)ctx.Rng.NextDouble() * 15f;

                for (int i = 0; i < road.Points.Count - 1 && placed < cap; i++)
                {
                    Vector3 a = road.Points[i], b = road.Points[i + 1];
                    Vector3 dir = b - a; dir.y = 0f;
                    float segLen = dir.magnitude;
                    if (segLen < 0.05f) continue;
                    dir /= segLen;
                    distSincePole += segLen;
                    if (distSincePole < 38f) continue;
                    distSincePole = 0f;

                    Vector3 streetPoint = b;
                    if (Vector3.Distance(streetPoint, ctx.Center) > 1800f)
                    {
                        hasPrev = false;
                        continue;
                    }
                    Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                    Vector3 poleBase = streetPoint +
                                       side * (sideSign * (halfRoad + 2.1f));
                    poleBase = OnGround(poleBase, -0.2f);
                    float poleH = 8.5f + (float)ctx.Rng.NextDouble() * 1.2f;
                    Vector3 top = poleBase + Vector3.up * poleH;

                    // Poste de concreto afunilado + cruzeta + isoladores
                    ctx.B.Concrete.AddCylinder(poleBase, 0.17f, poleH, 8,
                                               PoleColor, 0.11f);
                    Vector3 crossDir = side;
                    Vector3 crossA = top - Vector3.up * 0.35f - crossDir * 1.15f;
                    Vector3 crossB = top - Vector3.up * 0.35f + crossDir * 1.15f;
                    ctx.B.Bark.AddBeam(crossA, crossB, 0.06f,
                                       new Color(0.42f, 0.32f, 0.22f), 5);
                    // Braço de luz sobre a rua + luminária acesa à noite
                    Vector3 lampArmEnd = top - Vector3.up * 0.9f -
                                         side * (sideSign * 2.2f);
                    ctx.B.Plain.AddBeam(top - Vector3.up * 0.9f, lampArmEnd,
                                        0.045f, PoleColor, 5);
                    Box(ctx.B.Plain, lampArmEnd, dir, side, 0f, -0.08f, 0f,
                        0.75f, 0.14f, 0.34f, new Color(0.55f, 0.56f, 0.58f));
                    Box(ctx.B.Emissive, lampArmEnd, dir, side, 0f, -0.18f, 0f,
                        0.62f, 0.07f, 0.26f, LampGlow);
                    // Transformador em alguns postes
                    if (placed % 6 == 3)
                    {
                        Vector3 canPos = poleBase + Vector3.up * (poleH - 2.0f) +
                                         side * (sideSign * 0.45f);
                        ctx.B.Plain.AddCylinder(canPos, 0.42f, 1.15f, 9,
                                                new Color(0.48f, 0.50f, 0.52f));
                    }
                    // Fios com catenária simples até o poste anterior:
                    // 3 fases na cruzeta + 1 fio baixo (telefonia)
                    if (hasPrev && Vector3.Distance(top, prevTop) < 75f)
                    {
                        AddWire(ctx, prevCrossA, crossA, 0.85f);
                        AddWire(ctx, prevTop - Vector3.up * 0.15f,
                                top - Vector3.up * 0.15f, 0.95f);
                        AddWire(ctx, prevCrossB, crossB, 0.85f);
                        AddWire(ctx, prevTop - Vector3.up * 1.9f,
                                top - Vector3.up * 1.9f, 1.15f);
                        // Ramal cruzando a rua para o outro lado (denso!)
                        if (placed % 3 == 0)
                        {
                            Vector3 across = streetPoint -
                                side * (sideSign * (halfRoad + 6f));
                            across = OnGround(across, 5.6f);
                            AddWire(ctx, top - Vector3.up * 1.9f, across, 0.7f);
                        }
                    }
                    prevTop = top;
                    prevCrossA = crossA;
                    prevCrossB = crossB;
                    hasPrev = true;
                    placed++;
                }
            }
            ctx.Result.PoleCount = placed;
        }

        private static void AddWire(Ctx ctx, Vector3 a, Vector3 b, float sag)
        {
            const int segments = 6;
            Vector3 prev = a;
            for (int i = 1; i <= segments; i++)
            {
                float t = i / (float)segments;
                Vector3 p = Vector3.Lerp(a, b, t);
                p.y -= sag * 4f * t * (1f - t); // barriga da catenária
                ctx.B.Wire.AddBeam(prev, p, 0.022f, WireColor, 4);
                prev = p;
            }
        }

        // ---------- vegetação ----------

        private static void BuildVegetation(Ctx ctx)
        {
            System.Random rng = ctx.Rng;
            int treeCap = ctx.Limit(260, 480, 800);
            int trees = 0;

            // Árvores de rua (calçada) ao longo das vias
            foreach (RoadPath road in ctx.Result.DrivableRoads)
            {
                if (trees >= treeCap) break;
                if (road.Type == "service") continue;
                float halfRoad = RoadWidth(road.Type) * 0.5f;
                float distSince = (float)rng.NextDouble() * 30f;
                for (int i = 0; i < road.Points.Count - 1 && trees < treeCap; i++)
                {
                    Vector3 a = road.Points[i], b = road.Points[i + 1];
                    Vector3 dir = b - a; dir.y = 0f;
                    float segLen = dir.magnitude;
                    if (segLen < 0.05f) continue;
                    dir /= segLen;
                    distSince += segLen;
                    if (distSince < 34f) continue;
                    distSince = 0f;
                    if (rng.NextDouble() < 0.45) continue;
                    if (Vector3.Distance(b, ctx.Center) > 1600f) continue;
                    Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                    int s = rng.NextDouble() < 0.5 ? -1 : 1;
                    Vector3 pos = b + side * (s * (halfRoad + 3.4f));
                    pos = OnGround(pos, -0.1f);
                    if (rng.NextDouble() < 0.14) AddPalm(ctx, pos, rng);
                    else AddTree(ctx, pos, rng, 0.9f + (float)rng.NextDouble() * 0.5f);
                    trees++;
                }
            }

            // Mata/pasto arborizado fora das ruas (morros inclusive)
            int wildCap = ctx.Limit(180, 380, 700);
            int wild = 0;
            for (int attempt = 0; attempt < wildCap * 4 && wild < wildCap; attempt++)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float radius = 220f + (float)rng.NextDouble() * 2550f;
                Vector3 pos = ctx.Center + new Vector3(
                    Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                if (NearRoad(ctx, pos, 11f)) continue;
                float slope = TerrainHeight.Slope(pos.x, pos.z);
                // mais árvore no morro/mata, menos no pasto plano
                float chance = 0.25f + Mathf.Clamp01(slope * 1.6f) * 0.75f;
                if (rng.NextDouble() > chance) continue;
                pos = OnGround(pos, -0.1f);
                if (rng.NextDouble() < 0.08) AddPalm(ctx, pos, rng);
                else AddTree(ctx, pos, rng, 0.8f + (float)rng.NextDouble() * 0.9f);
                wild++;
            }
            ctx.Result.TreeCount = trees + wild;

            // Arbustos perto das ruas
            int bushCap = ctx.Limit(160, 320, 560);
            for (int i = 0; i < bushCap; i++)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float radius = 60f + (float)rng.NextDouble() * 1250f;
                Vector3 pos = ctx.Center + new Vector3(
                    Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                if (NearRoad(ctx, pos, 4.5f)) continue;
                pos = OnGround(pos, 0f);
                float r = 0.55f + (float)rng.NextDouble() * 0.75f;
                Color leaf = Color.Lerp(LeafA, LeafB, (float)rng.NextDouble());
                ctx.B.Plain.AddSphereScaled(
                    pos + Vector3.up * r * 0.62f,
                    new Vector3(r, r * 0.72f, r), 7, 4, leaf);
            }

            BuildGrassTufts(ctx);
        }

        /// <summary>Árvore com tronco texturizado, galhos e copa em
        /// camadas (3-5 esferas achatadas com tons variados).</summary>
        private static void AddTree(Ctx ctx, Vector3 pos, System.Random rng,
                                    float scale)
        {
            float trunkH = (2.2f + (float)rng.NextDouble() * 1.6f) * scale;
            ctx.B.Bark.AddCylinder(pos, 0.20f * scale, trunkH, 7,
                                   TrunkColor, 0.12f * scale);
            Vector3 crownBase = pos + Vector3.up * trunkH;
            int branches = 3 + rng.Next(3);
            for (int i = 0; i < branches; i++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                Vector3 end = crownBase + new Vector3(
                    Mathf.Cos(ang) * 1.3f * scale,
                    (0.7f + (float)rng.NextDouble() * 0.8f) * scale,
                    Mathf.Sin(ang) * 1.3f * scale);
                ctx.B.Bark.AddBeam(crownBase - Vector3.up * 0.3f, end,
                                   0.07f * scale, TrunkColor * 0.9f, 5);
            }
            int blobs = 4 + rng.Next(3);
            for (int i = 0; i < blobs; i++)
            {
                float ang = i * Mathf.PI * 2f / blobs +
                            (float)rng.NextDouble() * 0.8f;
                float ringR = (i == 0 ? 0f : 1.15f) * scale;
                Vector3 center = crownBase + new Vector3(
                    Mathf.Cos(ang) * ringR,
                    (1.15f + (i == 0 ? 0.85f : 0f) +
                     (float)rng.NextDouble() * 0.5f) * scale,
                    Mathf.Sin(ang) * ringR);
                float r = (1.55f + (float)rng.NextDouble() * 0.85f) * scale;
                Color leaf = Color.Lerp(LeafA, LeafDry,
                                        (float)rng.NextDouble() * 0.55f);
                if (i % 2 == 0) leaf = Color.Lerp(leaf, LeafB, 0.5f);
                ctx.B.Plain.AddSphereScaled(center,
                    new Vector3(r, r * 0.78f, r), 8, 5, leaf);
            }
            // sombra interna embaixo da copa (profundidade)
            ctx.B.Plain.AddSphereScaled(
                crownBase + Vector3.up * 0.75f * scale,
                new Vector3(1.7f * scale, 0.8f * scale, 1.7f * scale),
                8, 4, LeafA * 0.62f);
        }

        /// <summary>Palmeira/coqueiro: tronco curvo em segmentos e
        /// folhas longas caindo.</summary>
        private static void AddPalm(Ctx ctx, Vector3 pos, System.Random rng)
        {
            float height = 6.5f + (float)rng.NextDouble() * 3.5f;
            float leanAng = (float)rng.NextDouble() * Mathf.PI * 2f;
            Vector3 lean = new Vector3(Mathf.Cos(leanAng), 0f,
                                       Mathf.Sin(leanAng));
            Vector3 prev = pos;
            const int segments = 5;
            for (int i = 1; i <= segments; i++)
            {
                float t = i / (float)segments;
                Vector3 p = pos + Vector3.up * (height * t) +
                            lean * (t * t * 1.4f);
                ctx.B.Bark.AddBeam(prev, p,
                                   Mathf.Lerp(0.20f, 0.11f, t),
                                   new Color(0.62f, 0.54f, 0.44f), 7);
                prev = p;
            }
            Vector3 crown = prev;
            // cocos
            for (int i = 0; i < 4; i++)
            {
                float ang = i * Mathf.PI * 0.5f + 0.4f;
                ctx.B.Plain.AddSphere(
                    crown + new Vector3(Mathf.Cos(ang) * 0.28f, -0.28f,
                                        Mathf.Sin(ang) * 0.28f),
                    0.17f, 6, 4, new Color(0.45f, 0.55f, 0.22f));
            }
            int fronds = 9;
            for (int i = 0; i < fronds; i++)
            {
                float ang = i * Mathf.PI * 2f / fronds +
                            (float)rng.NextDouble() * 0.35f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                Color leaf = Color.Lerp(LeafB, LeafDry,
                                        (float)rng.NextDouble() * 0.5f);
                Vector3 mid = crown + dir * 1.7f + Vector3.up * 0.75f;
                Vector3 tip = crown + dir * 3.3f - Vector3.up * 0.85f;
                ctx.B.Plain.AddQuad(crown - side * 0.30f, crown + side * 0.30f,
                                    mid + side * 0.20f, mid - side * 0.20f,
                                    leaf, Vector3.up);
                ctx.B.Plain.AddQuad(mid - side * 0.20f, mid + side * 0.20f,
                                    tip + side * 0.03f, tip - side * 0.03f,
                                    leaf * 0.92f, Vector3.up);
            }
        }

        /// <summary>Capim em tufos cruzados alphaTest perto das ruas e
        /// casas (contagem por qualidade; Leve = pouco, mas presente).</summary>
        private static void BuildGrassTufts(Ctx ctx)
        {
            System.Random rng = ctx.Rng;
            int cap = ctx.Limit(1400, 3800, 8000);
            int placed = 0;
            for (int attempt = 0; attempt < cap * 3 && placed < cap; attempt++)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float radius = 25f + (float)Math.Pow(rng.NextDouble(), 1.6) * 950f;
                Vector3 pos = ctx.Center + new Vector3(
                    Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                if (NearRoad(ctx, pos, 4.2f)) continue;
                if (TerrainHeight.Slope(pos.x, pos.z) > 0.7f) continue;
                pos = OnGround(pos, -0.03f);
                float size = 0.55f + (float)rng.NextDouble() * 0.55f;
                float rot = (float)rng.NextDouble() * Mathf.PI;
                Vector3 dirA = new Vector3(Mathf.Cos(rot), 0f, Mathf.Sin(rot));
                Vector3 dirB = new Vector3(-dirA.z, 0f, dirA.x);
                Color tint = Color.Lerp(new Color(0.85f, 1.0f, 0.75f),
                                        new Color(1.15f, 1.05f, 0.62f),
                                        (float)rng.NextDouble());
                AddTuftQuad(ctx, pos, dirA, size, tint);
                AddTuftQuad(ctx, pos, dirB, size, tint * 0.94f);
                placed++;
            }
            ctx.Result.GrassTuftCount = placed;
        }

        private static void AddTuftQuad(Ctx ctx, Vector3 pos, Vector3 dir,
                                        float size, Color tint)
        {
            float half = size * 0.5f;
            Vector3 a = pos - dir * half;
            Vector3 b = pos + dir * half;
            Vector3 c = b + Vector3.up * size;
            Vector3 d = a + Vector3.up * size;
            ctx.B.Foliage.AddQuadUv(a, b, c, d, tint, Vector3.up,
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(1f, 1f), new Vector2(0f, 1f));
        }

        // ---------- carros estacionados ----------

        private static void BuildParkedCars(Ctx ctx)
        {
            System.Random rng = ctx.Rng;
            int cap = ctx.Limit(34, 75, 130);
            int placed = 0;
            CarType[] types =
            {
                CarType.Hatch, CarType.Hatch, CarType.Sedan, CarType.Sedan,
                CarType.Pickup, CarType.Suv, CarType.Hatch, CarType.Van,
            };
            foreach (RoadPath road in ctx.Result.DrivableRoads)
            {
                if (placed >= cap) break;
                if (road.Type == "service" || road.Type == "living_street" ||
                    road.Type == "primary" || road.Type == "trunk")
                    continue;
                float halfRoad = RoadWidth(road.Type) * 0.5f;
                float distSince = (float)rng.NextDouble() * 40f;
                for (int i = 0; i < road.Points.Count - 1 && placed < cap; i++)
                {
                    Vector3 a = road.Points[i], b = road.Points[i + 1];
                    Vector3 dir = b - a; dir.y = 0f;
                    float segLen = dir.magnitude;
                    if (segLen < 0.05f) continue;
                    dir /= segLen;
                    distSince += segLen;
                    if (distSince < 26f) continue;
                    distSince = 0f;
                    if (rng.NextDouble() < 0.42) continue;
                    if (Vector3.Distance(b, ctx.Center) > 1350f) continue;

                    Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                    int s = rng.NextDouble() < 0.5 ? -1 : 1;
                    // encostado na calçada, no sentido da via
                    Vector3 pos = b + side * (s * (halfRoad - 1.15f));
                    pos = OnGround(pos, 0.08f);
                    CarType type = types[rng.Next(types.Length)];
                    int colorIndex;
                    double roll = rng.NextDouble();
                    if (type == CarType.Pickup && roll < 0.55)
                        colorIndex = 4 + rng.Next(6); // picape colorida
                    else if (roll < 0.42) colorIndex = 0;      // branco
                    else if (roll < 0.68) colorIndex = 1;      // prata
                    else if (roll < 0.80) colorIndex = 2;      // cinza
                    else colorIndex = rng.Next(CarFactory.PaintColors.Length);

                    GameObject car = CarFactory.CreateCar(type, colorIndex,
                                                          false, false);
                    car.transform.SetParent(ctx.Root, false);
                    car.transform.position = pos;
                    Vector3 facing = s > 0 ? dir : -dir;
                    float aheadY = GroundY(pos.x + facing.x * 3f,
                                           pos.z + facing.z * 3f);
                    Vector3 lookDir = facing + Vector3.up *
                        Mathf.Clamp((aheadY - pos.y) / 3f, -0.35f, 0.35f);
                    car.transform.rotation = Quaternion.LookRotation(
                        lookDir.normalized, Vector3.up);
                    placed++;
                }
            }
            ctx.Result.ParkedCarCount = placed;
        }

        // ---------------- triangulação (ear clipping) ----------------

        /// <summary>Triangula polígono simples no plano XZ.</summary>
        public static List<int> Triangulate(List<Vector3> polygon)
        {
            var result = new List<int>();
            int n = polygon.Count;
            if (n < 3) return result;
            if (n == 3) { result.Add(0); result.Add(1); result.Add(2); return result; }

            var indices = new List<int>();
            for (int i = 0; i < n; i++) indices.Add(i);
            if (SignedArea(polygon) < 0f) indices.Reverse();

            int guard = 0;
            while (indices.Count > 3 && guard++ < n * n * 2)
            {
                bool clipped = false;
                for (int i = 0; i < indices.Count; i++)
                {
                    int prev = indices[(i + indices.Count - 1) % indices.Count];
                    int curr = indices[i];
                    int next = indices[(i + 1) % indices.Count];
                    Vector3 a = polygon[prev], b = polygon[curr],
                            c = polygon[next];
                    if (Cross2D(a, b, c) <= 0.0001f) continue;
                    bool contains = false;
                    foreach (int idx in indices)
                    {
                        if (idx == prev || idx == curr || idx == next) continue;
                        if (PointInTriangle(polygon[idx], a, b, c))
                        {
                            contains = true;
                            break;
                        }
                    }
                    if (contains) continue;
                    result.Add(prev); result.Add(curr); result.Add(next);
                    indices.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) break;
            }

            if (indices.Count == 3)
            {
                result.Add(indices[0]); result.Add(indices[1]);
                result.Add(indices[2]);
            }
            else if (result.Count == 0)
            {
                for (int i = 1; i < n - 1; i++)
                {
                    result.Add(0); result.Add(i); result.Add(i + 1);
                }
            }
            return result;
        }

        private static float SignedArea(List<Vector3> p)
        {
            float area = 0f;
            for (int i = 0; i < p.Count; i++)
            {
                Vector3 a = p[i], b = p[(i + 1) % p.Count];
                area += a.x * b.z - b.x * a.z;
            }
            return area * 0.5f;
        }

        private static float Cross2D(Vector3 a, Vector3 b, Vector3 c)
        {
            return (b.x - a.x) * (c.z - a.z) - (b.z - a.z) * (c.x - a.x);
        }

        private static bool PointInTriangle(Vector3 p, Vector3 a, Vector3 b,
                                            Vector3 c)
        {
            float d1 = Cross2D(a, b, p);
            float d2 = Cross2D(b, c, p);
            float d3 = Cross2D(c, a, p);
            bool hasNeg = d1 < -0.0001f || d2 < -0.0001f || d3 < -0.0001f;
            bool hasPos = d1 > 0.0001f || d2 > 0.0001f || d3 > 0.0001f;
            return !(hasNeg && hasPos);
        }
    }
}
