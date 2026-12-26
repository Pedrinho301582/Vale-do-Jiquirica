using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GemeoDigital
{
    public class CityBuildResult
    {
        public GameObject Root;
        public List<RoadPath> DrivableRoads = new List<RoadPath>();
        public List<PoiInfo> Pois = new List<PoiInfo>();
        // Por cidade (streaming da viagem: duas vizinhas coexistem)
        public List<ParkedCarInfo> ParkedCars =
            new List<ParkedCarInfo>();
        public List<Vector4> SidewalkObstacles = new List<Vector4>();
        public int RoadCount, BuildingCount, WaterCount, GeneratedHouseCount;
        public int ParkedCarCount, TreeCount, PoleCount, GrassTuftCount;
    }

    /// <summary>
    /// Constrói uma cidade em runtime a partir dos dados reais do
    /// OpenStreetMap + relevo SRTM (v0.5 "salto visual"):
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
    /// muro e quadra). Nenhuma imagem de rua de terceiros é usada
    /// nem fachada específica é copiada de foto; nomes/posições vêm
    /// do OpenStreetMap/dados abertos e das informações do João.
    /// </summary>
    /// <summary>Carro estacionado da cidade atual (22/12): o
    /// tráfego usa para desviar/espremer ao passar e o pedestre
    /// não precisa — quem anda na calçada não cruza a rua aqui.</summary>
    public struct ParkedCarInfo
    {
        public Vector3 Position;
        public float HalfLength;
        public float HalfWidth;
    }

    public static class CityBuilder
    {
        /// <summary>Estacionados da cidade ativa (a do tráfego
        /// urbano; o Bootstrap aponta para a lista da cidade certa
        /// quando o tráfego troca de cidade na viagem).</summary>
        public static List<ParkedCarInfo> ParkedCars =
            new List<ParkedCarInfo>();
        /// <summary>Obstáculos da calçada (x, z, raio, -) da cidade
        /// ativa: engradado, freezer, cavalete e bagunça de rua. O
        /// pedestre desvia em vez de atravessar (22/12).</summary>
        public static List<Vector4> SidewalkObstacles =
            new List<Vector4>();

        // ---------- paletas (interior da Bahia) ----------
        // Reboco saturado do interior baiano (v0.5: menos branco
        // lavado, mais cor de verdade; a textura de reboco multiplica
        // e dessatura um pouco, por isso os valores sao fortes).
        private static readonly Color[] WallColors =
        {
            // fortes (a maioria da rua)
            new Color(1.02f, 0.72f, 0.10f), // amarelo-ouro
            new Color(0.10f, 0.42f, 0.92f), // azul vivo
            new Color(0.12f, 0.66f, 0.32f), // verde
            new Color(0.98f, 0.42f, 0.52f), // rosa
            new Color(0.98f, 0.45f, 0.14f), // laranja
            new Color(0.16f, 0.72f, 0.78f), // turquesa
            new Color(0.86f, 0.20f, 0.18f), // vermelho
            new Color(0.52f, 0.30f, 0.78f), // lilas/roxo
            new Color(0.98f, 0.60f, 0.16f), // abobora
            new Color(0.30f, 0.78f, 0.42f), // verde-claro
            // pastéis quentes
            new Color(0.98f, 0.84f, 0.58f), // bege quente
            new Color(0.96f, 0.76f, 0.66f), // salmao claro
            new Color(0.72f, 0.86f, 0.94f), // azul-claro
            new Color(0.78f, 0.92f, 0.70f), // verde-claro pastel
            new Color(0.96f, 0.90f, 0.78f), // creme
            new Color(0.94f, 0.88f, 0.84f), // branco quente (minoria)
        };

        private static readonly Color[] RoofTints =
        {
            // terracota vivo (a textura ja e telha ceramica)
            new Color(1.14f, 0.80f, 0.64f), new Color(1.08f, 0.72f, 0.58f),
            new Color(1.18f, 0.88f, 0.70f), new Color(0.94f, 0.70f, 0.60f),
            new Color(1.02f, 0.78f, 0.66f), new Color(0.86f, 0.68f, 0.62f),
        };
        private static readonly Color[] SignColors =
        {
            new Color(0.85f, 0.22f, 0.18f), new Color(0.12f, 0.42f, 0.80f),
            new Color(0.10f, 0.62f, 0.34f), new Color(0.96f, 0.72f, 0.12f),
            new Color(0.55f, 0.25f, 0.70f), new Color(0.92f, 0.45f, 0.12f),
        };
        private static readonly Color WaterColor = new Color(0.10f, 0.40f, 0.54f);
        private static readonly Color TrunkColor = new Color(0.50f, 0.38f, 0.28f);
        private static readonly Color LeafA = new Color(0.14f, 0.40f, 0.17f);
        private static readonly Color LeafB = new Color(0.22f, 0.54f, 0.21f);
        private static readonly Color LeafDry = new Color(0.42f, 0.56f, 0.22f);
        private static readonly Color LeafSun = new Color(0.36f, 0.66f, 0.26f);
        private static readonly Color DarkGlass = new Color(0.06f, 0.12f, 0.19f);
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
                Foliage, Water, Wire, Facade,
                Cobble2, Concrete2, Plaster2, Roof2;

            public Builders()
            {
                // v0.5: celulas bem menores que na v0.4 (700-1000 m
                // desenhava a cidade inteira quase sempre). 240-300 m
                // deixa o frustum culling descartar o que esta atras/
                // longe no Leve sem explodir draw calls (estimativa:
                // ~15-25 celulas visiveis por material na rua).
                Terrain = new MeshBuilder { CellSize = 600f, UvScale = 0.16f };
                Asphalt = new MeshBuilder { CellSize = 300f, UvScale = 0.22f };
                Cobble = new MeshBuilder { CellSize = 300f, UvScale = 0.30f };
                Dirt = new MeshBuilder { CellSize = 300f, UvScale = 0.20f };
                Concrete = new MeshBuilder { CellSize = 300f, UvScale = 0.30f };
                Plaster = new MeshBuilder { CellSize = 240f, UvScale = 0.28f };
                Roof = new MeshBuilder { CellSize = 240f, UvScale = 0.42f };
                Bark = new MeshBuilder { CellSize = 300f, UvScale = 0.5f };
                Plain = new MeshBuilder { CellSize = 240f };
                Glass = new MeshBuilder { CellSize = 300f };
                Emissive = new MeshBuilder { CellSize = 300f };
                Foliage = new MeshBuilder { CellSize = 160f };
                Water = new MeshBuilder { CellSize = 600f };
                Wire = new MeshBuilder { CellSize = 300f };
                // Fachadas do atlas procedural (v0.7): UV 0..1 por
                // face/célula do atlas, mesmo culling das paredes.
                Facade = new MeshBuilder { CellSize = 240f };
                // Variantes do pacote da cidade (leva 2 GB): mesma
                // celula/UV dos baldes principais.
                Cobble2 = new MeshBuilder { CellSize = 300f, UvScale = 0.30f };
                Concrete2 = new MeshBuilder { CellSize = 300f, UvScale = 0.30f };
                Plaster2 = new MeshBuilder { CellSize = 240f, UvScale = 0.28f };
                Roof2 = new MeshBuilder { CellSize = 240f, UvScale = 0.42f };
            }

            public void BuildAll(Transform root)
            {
                IEnumerator steps = BuildAllSteps(root);
                while (steps.MoveNext()) { }
            }

            /// <summary>Um material por passo, e dentro dele uma
            /// celula espacial por passo (25/12/2026): o upload
            /// das meshes combinadas nao cai todo num frame so
            /// quando a cidade vizinha entra na viagem. Mesma
            /// ordem de materiais/meshes de antes.</summary>
            public IEnumerator BuildAllSteps(Transform root)
            {
                var builders = new[]
                {
                    Terrain, Asphalt, Cobble, Dirt, Concrete, Plaster,
                    Roof, Bark, Plain, Glass, Emissive, Foliage, Water,
                    Wire, Facade, Cobble2, Concrete2, Plaster2, Roof2
                };
                var names = new[]
                {
                    "Terreno", "Asfalto", "Paralelepipedo", "Terra",
                    "Concreto", "Paredes", "Telhados", "Troncos",
                    "Detalhes", "Vidros", "Luzes", "Capim", "Agua",
                    "Fiacao", "Fachadas", "Paralelepipedo2",
                    "Concreto2", "Paredes2", "Telhados2"
                };
                var materials = new[]
                {
                    MaterialFactory.TerrainGrass, MaterialFactory.Asphalt,
                    MaterialFactory.Cobble, MaterialFactory.Dirt,
                    MaterialFactory.Concrete, MaterialFactory.Plaster,
                    MaterialFactory.RoofTiles, MaterialFactory.Bark,
                    MaterialFactory.Plain, MaterialFactory.Glass,
                    MaterialFactory.Emissive, MaterialFactory.Foliage,
                    MaterialFactory.Water, MaterialFactory.Plain,
                    MaterialFactory.Facade, MaterialFactory.Cobble2,
                    MaterialFactory.Concrete2, MaterialFactory.Plaster2,
                    MaterialFactory.RoofTiles2
                };
                var cast = new[]
                {
                    false, false, false, false, false, true, true, true,
                    true, false, false, false, false, false, true,
                    false, false, true, true
                };
                var receive = new[]
                {
                    true, true, true, true, true, true, true, true,
                    true, true, false, false, true, false, true,
                    true, true, true, true
                };
                for (int i = 0; i < builders.Length; i++)
                {
                    IEnumerator steps = builders[i].BuildIntoSteps(
                        root, names[i], materials[i], cast[i],
                        receive[i]);
                    while (steps.MoveNext()) yield return null;
                }
            }
        }

        private class Ctx
        {
            public OsmCityData Data;
            public Vector3 Center;
            public float BaseOffset; // altitude da cidade no mundo
            public QualityLevel Quality;
            public System.Random Rng;
            public Builders B = new Builders();
            public CityBuildResult Result;
            public Transform Root;
            public Dictionary<long, List<Vector3>> RoadGrid =
                new Dictionary<long, List<Vector3>>();
            public List<Vector3> RealBuildingCenters = new List<Vector3>();
            // Casa por casa (v0.7): a vizinha nunca repete a mesma
            // célula do atlas; o resto da unicidade vem da semente
            // de cada casa (cor, telhado, grade, detalhes 3D).
            // 21/12: alem da ultima casa gerada (que e a do outro
            // lado da rua), GenerateStreetHouses passa as duas
            // ultimas do MESMO lado — com so 4 celulas comerciais,
            // a mesma placa so volta a partir da 3a loja do lado.
            public int LastFacadeVariant = -1;
            // Retangulos das casas ja colocadas (21/12): guarda
            // contra casa dentro de casa em esquina/rua paralela
            // perto, que o NearRoad sozinho nao pegava.
            public List<PlacedHouse> PlacedHouses =
                new List<PlacedHouse>();
            // Ordem das ruas dirigiveis (perto->longe do centro),
            // calculada uma vez e reusada por placas/postes/
            // vegetacao/estacionados/bagunca: antes cada fase
            // reordenava a lista inteira num bloco sincrono.
            public List<RoadPath> RoadsByCenterCache;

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
                                            QualityLevel quality,
                                            int cityIndex = 0)
        {
            CityBuildResult done = null;
            IEnumerator steps = BuildSteps(data, parent, quality,
                cityIndex, delegate (CityBuildResult r) { done = r; },
                null);
            while (steps.MoveNext()) { }
            if (done != null && done.Root != null)
                done.Root.SetActive(true);
            return done;
        }

        /// <summary>Construcao fatiada por frames (25/12/2026,
        /// streaming da viagem sem engasgo): cada fase fatiada por
        /// dentro (campo de altura por linhas, terreno por linhas,
        /// casas de 24 em 24, ruas de 40 em 40, vegetacao/postes/
        /// POIs/placas/estacionados em lotes, meshes celula a
        /// celula). Quem chama executa os passos com orcamento de
        /// ~6 ms por frame na viagem. A raiz nasce DESLIGADA
        /// (cidade parcial nao aparece nem desenha) e quem chama
        /// liga no fim. O resultado e o mesmo do Build sincrono:
        /// mesma semente, mesma ordem, mesma cidade 1:1.</summary>
        public static IEnumerator BuildSteps(OsmCityData data,
            Transform parent, QualityLevel quality, int cityIndex,
            Action<CityBuildResult> onDone, Action<float> onProgress)
        {
            var result = new CityBuildResult();
            var root = new GameObject("Cidade_" + data.slug);
            root.transform.SetParent(parent, false);
            root.SetActive(false);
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

            // A geracao escreve nas listas DA cidade (ctx.Result);
            // as estaticas (cidade do trafego/pedestre) so trocam
            // no fim: durante a construcao fatiada o trafego da
            // cidade atual continua lendo as listas dela.
            CollisionWorld.CurrentOwner = cityIndex;
            ctx.BaseOffset = TerrainHeight.BaseOffset(data.slug);
            InjectMutuipeSchools(ctx);
            yield return null;
            // v0.8 RELEVO CORRETO: campo único de altura com bancada
            // de rua (corte/aterro) ANTES de qualquer geometria —
            // malha, rua, casa, jogador e tráfego leem o mesmo chão.
            // 25/12/2026: TODAS as fases fatiadas por dentro (campo
            // de altura, grade, terreno, agua, predios reais, POIs,
            // placas, postes/fiacao, vegetacao, estacionados e
            // bagunca), nao so casas/ruas: nenhum bloco grande cai
            // num frame so na viagem. Mesma semente e mesma ordem:
            // a cidade final e a mesma, 1:1.
            IEnumerator heightSteps = BuildHeightFieldSteps(ctx);
            while (heightSteps.MoveNext()) yield return null;
            IEnumerator gridSteps = BuildRoadGridSteps(ctx);
            while (gridSteps.MoveNext()) yield return null;
            if (onProgress != null) onProgress(0.06f);
            IEnumerator terrainSteps = BuildTerrainSteps(ctx);
            while (terrainSteps.MoveNext()) yield return null;
            if (onProgress != null) onProgress(0.12f);
            IEnumerator waterSteps = BuildWaterSteps(ctx);
            while (waterSteps.MoveNext()) yield return null;
            IEnumerator roadSteps = BuildRoadsSteps(ctx);
            while (roadSteps.MoveNext()) yield return null;
            if (onProgress != null) onProgress(0.24f);
            IEnumerator buildingSteps = BuildRealBuildingsSteps(ctx);
            while (buildingSteps.MoveNext()) yield return null;
            if (onProgress != null) onProgress(0.30f);
            IEnumerator houseSteps = GenerateStreetHousesSteps(ctx,
                delegate (float f)
                {
                    if (onProgress != null)
                        onProgress(0.30f + 0.32f * f);
                });
            while (houseSteps.MoveNext()) yield return null;
            IEnumerator poiSteps = BuildPoisSteps(ctx);
            while (poiSteps.MoveNext()) yield return null;
            if (onProgress != null) onProgress(0.68f);
            IEnumerator signSteps = BuildStreetSignsSteps(ctx);
            while (signSteps.MoveNext()) yield return null;
            IEnumerator poleSteps = BuildPolesAndWiresSteps(ctx);
            while (poleSteps.MoveNext()) yield return null;
            if (onProgress != null) onProgress(0.78f);
            IEnumerator vegetationSteps = BuildVegetationSteps(ctx);
            while (vegetationSteps.MoveNext()) yield return null;
            if (onProgress != null) onProgress(0.87f);
            IEnumerator parkedSteps = BuildParkedCarsSteps(ctx);
            while (parkedSteps.MoveNext()) yield return null;
            IEnumerator clutterSteps = BuildStreetClutterSteps(ctx);
            while (clutterSteps.MoveNext()) yield return null;
            if (onProgress != null) onProgress(0.96f);
            IEnumerator meshSteps = ctx.B.BuildAllSteps(root.transform);
            while (meshSteps.MoveNext()) yield return null;
            if (onProgress != null) onProgress(1f);
            ParkedCars = result.ParkedCars;
            SidewalkObstacles = result.SidewalkObstacles;
            if (onDone != null) onDone(result);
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

        // ---------- fachadas do atlas (v0.7) ----------

        /// <summary>Direita de quem olha a fachada da rua. O "right"
        /// da casa é a direção da rua e pode apontar para a esquerda
        /// de quem olha (casa do outro lado da via) — sem isto o
        /// texto da placa/número sairia espelhado em metade das
        /// casas. faceRight = cross(forward, up).</summary>
        private static Vector3 FaceRight(Vector3 forward)
        {
            Vector3 r = Vector3.Cross(forward, Vector3.up);
            return r.sqrMagnitude > 0.001f ? r.normalized : Vector3.right;
        }

        /// <summary>Tom neutro quente/frio por casa: varia a célula
        /// assada sem tingir porta/placa/cortina de outra cor.</summary>
        private static Color FacadeTint(System.Random rng)
        {
            float v = 0.90f + (float)rng.NextDouble() * 0.16f;
            float warm = (float)rng.NextDouble();
            return new Color(v * (0.97f + warm * 0.06f), v,
                             v * (1.03f - warm * 0.07f));
        }

        /// <summary>Quad de fachada do atlas: centro x local (ao
        /// longo de faceRight), base y local, profundidade z.</summary>
        private static void FacadeQuad(Ctx ctx, Vector3 origin,
                                       Vector3 faceRight, Vector3 forward,
                                       float xCenter, float yBottom,
                                       float z, float width, float height,
                                       Vector4 uv, Color tint)
        {
            float hw = width * 0.5f;
            Vector3 a = P(origin, faceRight, forward, xCenter - hw,
                          yBottom, z);
            Vector3 b = P(origin, faceRight, forward, xCenter + hw,
                          yBottom, z);
            Vector3 c = P(origin, faceRight, forward, xCenter + hw,
                          yBottom + height, z);
            Vector3 d = P(origin, faceRight, forward, xCenter - hw,
                          yBottom + height, z);
            ctx.B.Facade.AddQuadUv(a, b, c, d, tint, forward,
                new Vector2(uv.x, uv.y), new Vector2(uv.z, uv.y),
                new Vector2(uv.z, uv.w), new Vector2(uv.x, uv.w));
        }

        /// <summary>Parede lisa do atlas (neutra, tingida pela cor do
        /// vértice) segmentada em trechos de até ~6 m para a sujeira
        /// não esticar; alterna variante e espelha o U.</summary>
        private static void PlainWallQuad(Ctx ctx, Vector3 origin,
                                          Vector3 faceRight,
                                          Vector3 forward, float xCenter,
                                          float yBottom, float z,
                                          float width, float height,
                                          Color tint, int seed,
                                          float vMin = 0f, float vMax = 1f)
        {
            int segments = Mathf.Max(1,
                Mathf.CeilToInt(width / 6f));
            float segW = width / segments;
            for (int i = 0; i < segments; i++)
            {
                Vector4 uv = FacadeAtlas.UvPlainBand(
                    seed + i, vMin, vMax);
                if ((seed + i) % 2 == 1)
                {
                    float tmp = uv.x; uv.x = uv.z; uv.z = tmp;
                }
                float cx = xCenter - width * 0.5f + segW * (i + 0.5f);
                FacadeQuad(ctx, origin, faceRight, forward, cx,
                           yBottom, z, segW + 0.02f, height, uv, tint);
            }
        }

        /// <summary>Grade 3D saliente sobre a janela desenhada no
        /// atlas (paralaxe de verdade onde o olho bate).</summary>
        private static void AddGrade3D(Ctx ctx, Vector3 origin,
                                       Vector3 faceRight, Vector3 forward,
                                       float xCenter, float yCenter,
                                       float z, float w, float h)
        {
            Color bar = new Color(0.17f, 0.17f, 0.19f);
            int bars = Mathf.Max(3, Mathf.RoundToInt(w / 0.22f));
            for (int i = 0; i < bars; i++)
            {
                float x = xCenter - w * 0.5f +
                          (i + 0.5f) * (w / bars);
                Box(ctx.B.Plain, origin, faceRight, forward, x, yCenter,
                    z, 0.035f, h, 0.035f, bar);
            }
            Box(ctx.B.Plain, origin, faceRight, forward, xCenter,
                yCenter + h * 0.5f - 0.04f, z, w, 0.05f, 0.04f, bar);
            Box(ctx.B.Plain, origin, faceRight, forward, xCenter,
                yCenter - h * 0.5f + 0.04f, z, w, 0.05f, 0.04f, bar);
            // soleira saliente
            Box(ctx.B.Concrete, origin, faceRight, forward, xCenter,
                yCenter - h * 0.5f - 0.05f, z - 0.02f, w + 0.24f,
                0.09f, 0.24f, new Color(0.89f, 0.87f, 0.82f));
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

        /// <summary>Reúne as vias e constrói o campo único de altura
        /// (TerrainHeight.BuildField): SRTM suavizado + bancada de
        /// cada rua + fade de borda dentro do campo.</summary>
        private static IEnumerator BuildHeightFieldSteps(Ctx ctx)
        {
            var benches = new List<TerrainHeight.RoadBench>();
            if (ctx.Data.roads != null)
            {
                int roadIndex = 0;
                foreach (OsmRoad road in ctx.Data.roads)
                {
                    if (++roadIndex % 40 == 0) yield return null;
                    if (!IsDrivable(road.type) && road.type != "track" &&
                        road.type != "pedestrian")
                        continue;
                    List<Vector3> pts = ConvertPoints(road.pts, 0f, false);
                    if (pts.Count < 2) continue;
                    benches.Add(new TerrainHeight.RoadBench
                    {
                        Points = pts,
                        HalfWidth = RoadWidth(road.type) * 0.5f
                    });
                }
            }
            // Rodovias de ligação que cruzam o campo carimbam o
            // perfil delas: a emenda rua da cidade x estrada não
            // tem degrau e o ônibus sai da cidade pela pista real.
            benches.AddRange(ValeWorld.HighwayBenchesNear(
                ctx.Center, TerrainHeight.FieldExt));
            IEnumerator fieldSteps = TerrainHeight.BuildFieldSteps(
                ctx.Data.slug, ctx.Center, benches);
            while (fieldSteps.MoveNext()) yield return null;
        }

        /// <summary>Ponto com altura do EIXO da rua (seção transversal
        /// plana: rua de verdade não é rampa lateral de encosta).</summary>
        private static Vector3 FlatY(Vector3 point, Vector3 axisPoint,
                                     float lift)
        {
            return new Vector3(point.x,
                               GroundY(axisPoint.x, axisPoint.z) + lift,
                               point.z);
        }

        private static IEnumerator BuildRoadGridSteps(Ctx ctx)
        {
            if (ctx.Data.roads == null) yield break;
            int roadIndex = 0;
            foreach (OsmRoad road in ctx.Data.roads)
            {
                if (++roadIndex % 40 == 0) yield return null;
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

        /// <summary>Planta de uma casa gerada ja colocada, para o
        /// teste de sobreposicao (21/12). Right/Forward unitarios
        /// no plano; HalfW/HalfD = meia testada/meia profundidade.</summary>
        private struct PlacedHouse
        {
            public Vector3 Center;
            public Vector3 Right;
            public Vector3 Forward;
            public float HalfW;
            public float HalfD;
        }

        /// <summary>Dois retangulos orientados se invadem? SAT nos
        /// 4 eixos, com folga negativa: parede encostada na
        /// vizinha (centro comercial colado) NAO conta como
        /// invasao; so interpenetracao de verdade (&gt;~15 cm).</summary>
        private static bool HousesOverlap(PlacedHouse a, PlacedHouse b)
        {
            Vector3 d = b.Center - a.Center;
            d.y = 0f;
            float reach = a.HalfW + a.HalfD + b.HalfW + b.HalfD;
            if (d.sqrMagnitude > reach * reach) return false;
            const float slack = 0.15f;
            Vector3[] axes = { a.Right, a.Forward, b.Right, b.Forward };
            foreach (Vector3 axis in axes)
            {
                float dist = Mathf.Abs(Vector3.Dot(d, axis));
                float ra = a.HalfW * Mathf.Abs(Vector3.Dot(a.Right, axis))
                         + a.HalfD * Mathf.Abs(Vector3.Dot(a.Forward, axis));
                float rb = b.HalfW * Mathf.Abs(Vector3.Dot(b.Right, axis))
                         + b.HalfD * Mathf.Abs(Vector3.Dot(b.Forward, axis));
                if (dist > ra + rb - slack) return false;
            }
            return true;
        }

        private static bool OverlapsPlacedHouse(Ctx ctx, Vector3 center,
            Vector3 right, Vector3 forward, float w, float depth)
        {
            var candidate = new PlacedHouse
            {
                Center = center, Right = right, Forward = forward,
                HalfW = w * 0.5f, HalfD = depth * 0.5f,
            };
            foreach (PlacedHouse placed in ctx.PlacedHouses)
                if (HousesOverlap(candidate, placed)) return true;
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

        /// <summary>Vias dirigiveis ordenadas da mais perto do centro
        /// para a mais longe: os tetos por qualidade (casas, postes,
        /// arvores, carros) gastam primeiro onde o jogador esta.</summary>
        private static List<RoadPath> RoadsByCenter(Ctx ctx)
        {
            if (ctx.RoadsByCenterCache != null)
                return ctx.RoadsByCenterCache;
            var roads = new List<RoadPath>(ctx.Result.DrivableRoads);
            // Distancia ao centro calculada uma vez por rua: o
            // comparador antigo varria todos os pontos da rua a
            // cada comparacao do Sort. Os valores comparados sao
            // os mesmos, entao a ordem final e a mesma.
            var dist = new Dictionary<RoadPath, float>();
            foreach (RoadPath road in roads)
                dist[road] = ClosestDist(ctx, road);
            roads.Sort(delegate (RoadPath a, RoadPath b)
            {
                return dist[a].CompareTo(dist[b]);
            });
            ctx.RoadsByCenterCache = roads;
            return roads;
        }

        private static float ClosestDist(Ctx ctx, RoadPath road)
        {
            float best = float.MaxValue;
            foreach (Vector3 p in road.Points)
            {
                float d = Vector3.Distance(p, ctx.Center);
                if (d < best) best = d;
            }
            return best;
        }

        private static Vector3 Centroid(List<Vector3> pts)
        {
            Vector3 sum = Vector3.zero;
            foreach (Vector3 p in pts) sum += p;
            return sum / Mathf.Max(1, pts.Count);
        }

        // ---------- terreno com relevo SRTM ----------

        /// <summary>
        /// Malha do terreno (v0.8): vértices compartilhados, células
        /// de 500 m p/ culling, passo = FieldStep (10 m) no miolo de
        /// ±2.000 m — os MESMOS nós e a MESMA diagonal que
        /// TerrainHeight.Sample interpola, então o chão desenhado é
        /// o chão calculado. Anel externo a 50 m até ±4.000 m (fade
        /// já está dentro do campo; nada de fade só no visual).
        /// </summary>
        /// <summary>Terreno fatiado por linhas (25/12/2026): o
        /// miolo de 400x400 quads com cor/normal por vertice era
        /// um bloco sincrono enorme. Mesmos nos, mesma diagonal,
        /// mesma ordem de celulas no fechamento.</summary>
        private static IEnumerator BuildTerrainSteps(Ctx ctx)
        {
            float innerStep = ctx.Limit(20f, 10f, 10f);
            const float innerExt = 2000f;
            const float outerExt = TerrainHeight.FieldExt;
            const float outerStep = 50f;
            var cells = new Dictionary<long, TerrainCell>();
            // miolo fino
            int ni = Mathf.RoundToInt(innerExt * 2f / innerStep);
            for (int iz = 0; iz < ni; iz++)
            {
                if (iz > 0 && iz % 4 == 0) yield return null;
                for (int ix = 0; ix < ni; ix++)
                {
                    float x0 = ctx.Center.x - innerExt + ix * innerStep;
                    float z0 = ctx.Center.z - innerExt + iz * innerStep;
                    AddTerrainQuad(ctx, cells, x0, z0,
                                   x0 + innerStep, z0 + innerStep);
                }
            }
            // anel externo grosso (pula o miolo)
            int no = Mathf.RoundToInt(outerExt * 2f / outerStep);
            for (int iz = 0; iz < no; iz++)
            {
                if (iz > 0 && iz % 8 == 0) yield return null;
                for (int ix = 0; ix < no; ix++)
                {
                    float x0 = ctx.Center.x - outerExt + ix * outerStep;
                    float z0 = ctx.Center.z - outerExt + iz * outerStep;
                    float x1 = x0 + outerStep, z1 = z0 + outerStep;
                    if (x0 >= ctx.Center.x - innerExt &&
                        x1 <= ctx.Center.x + innerExt &&
                        z0 >= ctx.Center.z - innerExt &&
                        z1 <= ctx.Center.z + innerExt)
                        continue;
                    AddTerrainQuad(ctx, cells, x0, z0, x1, z1);
                }
            }
            foreach (KeyValuePair<long, TerrainCell> pair in cells)
            {
                pair.Value.Build(ctx);
                yield return null;
            }
        }

        private class TerrainCell
        {
            public readonly List<Vector3> Verts = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly List<int> Tris = new List<int>();
            private readonly Dictionary<long, int> _index =
                new Dictionary<long, int>();

            public int Vertex(Ctx ctx, float x, float z)
            {
                long key = ((long)Mathf.RoundToInt(x * 10f) + 1000000L) *
                           4000000L + Mathf.RoundToInt(z * 10f) + 1000000L;
                int idx;
                if (_index.TryGetValue(key, out idx)) return idx;
                idx = Verts.Count;
                _index[key] = idx;
                Verts.Add(new Vector3(x, GroundY(x, z), z));
                Normals.Add(TerrainNormal(x, z));
                Colors.Add(TerrainColor(ctx, x, z));
                Uvs.Add(new Vector2(x, z) * 0.16f);
                return idx;
            }

            public void Build(Ctx ctx)
            {
                var mesh = new Mesh();
                mesh.indexFormat =
                    UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(Verts);
                mesh.SetNormals(Normals);
                mesh.SetColors(Colors);
                mesh.SetUVs(0, Uvs);
                mesh.SetTriangles(Tris, 0);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                mesh.UploadMeshData(true); // estatico: so GPU
                var go = new GameObject("Terreno");
                go.transform.SetParent(ctx.Root, false);
                var filter = go.AddComponent<MeshFilter>();
                filter.sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = MaterialFactory.TerrainGrass;
                renderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = true;
            }
        }

        private static void AddTerrainQuad(Ctx ctx,
            Dictionary<long, TerrainCell> cells,
            float x0, float z0, float x1, float z1)
        {
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
            long key = (Mathf.FloorToInt(cx / 500f) + 1000L) * 100000L +
                       Mathf.FloorToInt(cz / 500f) + 1000L;
            TerrainCell cell;
            if (!cells.TryGetValue(key, out cell))
            {
                cell = new TerrainCell();
                cells[key] = cell;
            }
            int p00 = cell.Vertex(ctx, x0, z0);
            int p01 = cell.Vertex(ctx, x0, z1);
            int p11 = cell.Vertex(ctx, x1, z1);
            int p10 = cell.Vertex(ctx, x1, z0);
            // mesma ordem/diagonal do Sample: (p00,p01,p11)+(p00,p11,p10)
            cell.Tris.Add(p00); cell.Tris.Add(p01); cell.Tris.Add(p11);
            cell.Tris.Add(p00); cell.Tris.Add(p11); cell.Tris.Add(p10);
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
            float h = GroundY(x, z) - ctx.BaseOffset;
            float noise = Mathf.PerlinNoise(x * 0.004f + 13.7f,
                                            z * 0.004f + 7.3f);
            float noise2 = Mathf.PerlinNoise(x * 0.02f + 3.1f,
                                             z * 0.02f + 9.4f);
            // Saturado de verdade (a textura de grama multiplica e
            // escurece; valores da v0.4 saiam verde-lima lavado).
            Color pasture = new Color(0.52f, 0.80f, 0.38f);   // grama viva
            Color dry = new Color(0.98f, 0.84f, 0.42f);       // pasto seco
            Color forest = new Color(0.24f, 0.52f, 0.27f);    // mata
            Color dirt = new Color(0.74f, 0.56f, 0.38f);      // terra exposta
            Color rock = new Color(0.58f, 0.55f, 0.52f);      // rocha

            Color col = Color.Lerp(pasture, dry,
                                   Mathf.Clamp01((noise - 0.35f) * 1.8f));
            float forestAmt = Mathf.Clamp01((slope - 0.18f) * 2.2f) * 0.8f
                            + Mathf.Clamp01((h - 60f) / 120f) * 0.35f;
            col = Color.Lerp(col, forest, Mathf.Clamp01(forestAmt));

            // Rocas em retalhos fora do miolo: talhoes retangulares
            // (hash da celula de ~110 m) de mandioca/milho/terra arada,
            // so onde o relevo e manso — cara de zona rural do Vale.
            float dxC = x - ctx.Center.x, dzC = z - ctx.Center.z;
            float distC = Mathf.Sqrt(dxC * dxC + dzC * dzC);
            if (slope < 0.30f && distC > 650f)
            {
                int cellX = Mathf.FloorToInt((x + 4000f) / 110f);
                int cellZ = Mathf.FloorToInt((z + 4000f) / 110f);
                int hash = (cellX * 73856093) ^ (cellZ * 19349663);
                float pick = ((hash & 0x7fffffff) % 100) / 100f;
                Color crop = pick < 0.30f ? new Color(0.40f, 0.72f, 0.34f)
                           : pick < 0.52f ? new Color(0.78f, 0.82f, 0.36f)
                           : pick < 0.70f ? new Color(0.80f, 0.60f, 0.40f)
                           : pick < 0.86f ? dry : pasture;
                float cropAmt = Mathf.Clamp01((distC - 650f) / 500f) * 0.75f
                              * Mathf.Clamp01((0.30f - slope) * 4f);
                col = Color.Lerp(col, crop, cropAmt);
            }

            // Miolo urbano: chao de terra batida/quintal sob as casas,
            // nao gramado de condominio (era o que mais entregava o
            // "jogo" na v0.4). Some suave ate ~700 m do centro.
            float urbanAmt = Mathf.Clamp01((700f - distC) / 450f) * 0.72f
                           * Mathf.Clamp01((0.45f - slope) * 3f);
            Color urban = Color.Lerp(new Color(0.76f, 0.66f, 0.50f),
                                     new Color(0.62f, 0.58f, 0.48f), noise2);
            col = Color.Lerp(col, urban, urbanAmt);

            col = Color.Lerp(col, dirt,
                             Mathf.Clamp01((slope - 0.55f) * 2.0f));
            col = Color.Lerp(col, rock,
                             Mathf.Clamp01((slope - 0.95f) * 2.0f));
            float variation = 0.88f + noise2 * 0.24f;
            return col * variation;
        }

        // ---------- água ----------

        private static IEnumerator BuildWaterSteps(Ctx ctx)
        {
            if (ctx.Data.water == null) yield break;
            int waterIndex = 0;
            foreach (OsmRoad w in ctx.Data.water)
            {
                if (++waterIndex > 1) yield return null;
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
                    // Margens em camadas: terra molhada escura, areia/
                    // cascalho claro e so entao a agua (v0.5).
                    AddRibbon(ctx.B.Dirt, pts, width + 7f,
                              new Color(0.52f, 0.46f, 0.34f), 0.30f, 0.25f);
                    AddRibbon(ctx.B.Dirt, pts, width + 3.5f,
                              new Color(0.88f, 0.78f, 0.58f), 0.18f, 0.25f);
                    AddRibbon(ctx.B.Water, pts, width, WaterColor, 0f, 0.08f);
                    // Mata ciliar: arvores/arbustos nas margens
                    int bankCap = ctx.Limit(26, 48, 80);
                    int bankPlaced = 0;
                    float bankDist = 0f;
                    for (int i = 0; i < pts.Count - 1 && bankPlaced < bankCap; i++)
                    {
                        Vector3 segDir = pts[i + 1] - pts[i];
                        segDir.y = 0f;
                        float segLen = segDir.magnitude;
                        if (segLen < 0.1f) continue;
                        segDir /= segLen;
                        bankDist += segLen;
                        if (bankDist < 26f) continue;
                        bankDist = 0f;
                        if (ctx.Rng.NextDouble() < 0.35) continue;
                        Vector3 side = new Vector3(segDir.z, 0f, -segDir.x);
                        int sgn = ctx.Rng.NextDouble() < 0.5 ? -1 : 1;
                        Vector3 pos = pts[i + 1] +
                            side * (sgn * (width * 0.5f + 4.5f +
                                    (float)ctx.Rng.NextDouble() * 4f));
                        if (NearRoad(ctx, pos, 8f)) continue;
                        pos = OnGround(pos, -0.1f);
                        if (ctx.Rng.NextDouble() < 0.22)
                            AddPalm(ctx, pos, ctx.Rng);
                        else
                            AddTree(ctx, pos, ctx.Rng,
                                    0.95f + (float)ctx.Rng.NextDouble() * 0.6f);
                        bankPlaced++;
                        if (bankPlaced % 8 == 0) yield return null;
                    }
                }
                ctx.Result.WaterCount++;
            }
        }

        // ---------- ruas ----------

        private enum Surface { Asphalt, Cobble, Dirt, Concrete }

        /// <summary>
        /// Pavimento pela via (v0.5): asfalto novo nas vias principais,
        /// nas nomeadas e no miolo urbano (a entrada das Trairas, Rua
        /// Antonio Fernandes, hoje e asfaltada; ela nao existe com esse
        /// nome no OSM e nao inventamos o tracado dela — a regra vale
        /// se/quando o nome aparecer). Paralelepipedo so nas
        /// residenciais menores/sem nome fora do miolo; terra nas
        /// tracks; concreto nos caminhos e servicos.
        /// distCenter = distancia do meio do trecho ao centro da cidade.
        /// </summary>
        private static Surface RoadSurface(OsmRoad road, float distCenter)
        {
            string name = road.name ?? "";
            string lower = name.ToLowerInvariant();
            if (lower.Contains("avenida") || lower.Contains("antônio fernandes") ||
                lower.Contains("antonio fernandes") || lower.Contains("cruzeiro") ||
                lower.Contains("moisés lima") || lower.Contains("moises lima"))
                return Surface.Asphalt;
            switch (road.type)
            {
                case "motorway": case "trunk": case "primary":
                case "secondary": case "tertiary": case "unclassified":
                case "primary_link": case "secondary_link":
                case "tertiary_link":
                    return Surface.Asphalt;
                case "residential": case "living_street":
                    // Nomeada ou no miolo urbano: asfalto. Residencial
                    // menor de bairro, sem nome: paralelepipedo.
                    return (name.Length > 0 || distCenter < 750f)
                        ? Surface.Asphalt : Surface.Cobble;
                case "service":
                    return Surface.Concrete;
                case "track": case "construction":
                    return Surface.Dirt;
                case "footway": case "path": case "pedestrian":
                case "cycleway": case "steps":
                    return Surface.Concrete;
                default:
                    return Surface.Cobble;
            }
        }

        // Variante do pacote da cidade por posicao (leva 2 GB):
        // metade das casas/ruas usa o segundo conjunto CC0 da
        // cidade, deterministicamente pela posicao no mundo.
        private static bool UseVariant(Vector3 pos)
        {
            int h = Mathf.RoundToInt(pos.x * 0.37f) * 73856093 ^
                    Mathf.RoundToInt(pos.z * 0.37f) * 19349663;
            return (h & 1) == 0;
        }

        private static MeshBuilder SurfaceBuilder(Ctx ctx, Surface surface,
                                                  Vector3 mid)
        {
            switch (surface)
            {
                case Surface.Asphalt: return ctx.B.Asphalt;
                case Surface.Cobble:
                    return UseVariant(mid) ? ctx.B.Cobble2 : ctx.B.Cobble;
                case Surface.Dirt: return ctx.B.Dirt;
                default:
                    return UseVariant(mid) ? ctx.B.Concrete2
                                           : ctx.B.Concrete;
            }
        }

        private static IEnumerator BuildRoadsSteps(Ctx ctx)
        {
            if (ctx.Data.roads == null) yield break;
            int roadIndex = 0;
            foreach (OsmRoad road in ctx.Data.roads)
            {
                if (++roadIndex % 40 == 0) yield return null;
                float width = RoadWidth(road.type);
                List<Vector3> pts = ConvertPoints(road.pts, 0.07f);
                if (pts.Count < 2) continue;
                float distCenter = Vector3.Distance(
                    pts[pts.Count / 2], ctx.Center);
                Surface surface = RoadSurface(road, distCenter);

                // Asfalto novo bem escuro (contraste com a faixa e a
                // calcada); paralelepipedo claro gasto, pedra menor.
                Color tint = surface == Surface.Asphalt
                    ? new Color(0.62f, 0.62f, 0.66f)
                    : surface == Surface.Cobble
                        ? new Color(0.92f, 0.88f, 0.80f)
                        : Color.white;
                float tile = surface == Surface.Cobble ? 1.7f : 4.5f;
                AddRibbon(SurfaceBuilder(ctx, surface,
                        pts[pts.Count / 2]), pts, width, tint,
                          0f, 1f / tile);
                AddRoadWear(ctx, pts, width, surface);

                bool paved = surface == Surface.Asphalt ||
                             surface == Surface.Cobble;
                if (paved && width >= 4.5f)
                    AddSidewalks(ctx, pts, width);
                if (surface == Surface.Asphalt && width >= 6f)
                    AddCenterLine(ctx, pts, road.type, width);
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
            IEnumerator crosswalkSteps = AddCrosswalksSteps(ctx);
            while (crosswalkSteps.MoveNext()) yield return null;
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
                // v0.8: seção transversal PLANA na altura do eixo
                // (bancada de corte/aterro); antes cada borda seguia
                // a encosta e a rua virava rampa lateral.
                Vector3 aL = FlatY(a - side, a, 0.07f + yLift);
                Vector3 aR = FlatY(a + side, a, 0.07f + yLift);
                Vector3 bR = FlatY(b + side, b, 0.07f + yLift);
                Vector3 bL = FlatY(b - side, b, 0.07f + yLift);
                float u = width * uvScale;
                float v0 = dist * uvScale;
                float v1 = (dist + segLen) * uvScale;
                // variação por trecho: asfalto novo/remendado e
                // paralelepípedo gasto não têm tom único (v0.7)
                float f0 = 0.90f + (Math.Abs(HashOf(a)) % 100) / 100f
                           * 0.20f;
                float f1 = 0.90f + (Math.Abs(HashOf(b)) % 100) / 100f
                           * 0.20f;
                Color cA = color * f0, cB = color * f1;
                builder.AddQuadShaded(aR, aL, bL, bR,
                    cA, cA * 0.97f, cB * 0.97f, cB,
                    Vector3.up, Vector3.up, Vector3.up, Vector3.up,
                    new Vector2(u, v0), new Vector2(0f, v0),
                    new Vector2(0f, v1), new Vector2(u, v1));
                dist += segLen;
            }
        }

        /// <summary>Chão gasto/habitado (v0.7): remendo de asfalto,
        /// mancha de óleo, trinca, areia/terra na borda, pedra
        /// faltando no paralelepípedo. Decals fundidos nos builders
        /// existentes (zero draw call novo), determinístico por
        /// posição para a cidade ser sempre a mesma.</summary>
        private static void AddRoadWear(Ctx ctx, List<Vector3> pts,
                                        float width, Surface surface)
        {
            if (surface == Surface.Dirt || surface == Surface.Concrete)
                return;
            float half = width * 0.5f;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector3 a = pts[i], b = pts[i + 1];
                Vector3 dir = b - a; dir.y = 0f;
                float segLen = dir.magnitude;
                if (segLen < 3f) continue;
                dir /= segLen;
                Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                int hash = Math.Abs(HashOf(a + b));
                // remendo retangular mais escuro/novo
                if (hash % 100 < 42)
                {
                    float t = 0.25f + (hash % 50) / 100f;
                    Vector3 c = Vector3.Lerp(a, b, t) +
                        side * ((hash % 7 - 3) * half * 0.18f);
                    float pw = width * (0.34f + (hash % 30) / 100f);
                    float pl = 2.2f + (hash % 40) / 10f;
                    MeshBuilder patchBuilder = surface == Surface.Cobble
                        ? ctx.B.Dirt : ctx.B.Asphalt;
                    Color patch = surface == Surface.Cobble
                        ? new Color(0.80f, 0.70f, 0.55f)
                        : new Color(0.34f, 0.34f, 0.37f);
                    Vector3 p0 = OnGround(c - side * pw * 0.5f -
                                          dir * pl * 0.5f, 0.095f);
                    Vector3 p1 = OnGround(c + side * pw * 0.5f -
                                          dir * pl * 0.5f, 0.095f);
                    Vector3 p2 = OnGround(c + side * pw * 0.5f +
                                          dir * pl * 0.5f, 0.095f);
                    Vector3 p3 = OnGround(c - side * pw * 0.5f +
                                          dir * pl * 0.5f, 0.095f);
                    patchBuilder.AddQuad(p0, p1, p2, p3, patch,
                                         Vector3.up);
                    // borda de piche do remendo
                    ctx.B.Plain.AddQuad(
                        OnGround(c - side * pw * 0.5f - dir * pl * 0.5f,
                                 0.10f),
                        OnGround(c + side * pw * 0.5f - dir * pl * 0.5f,
                                 0.10f),
                        OnGround(c + side * pw * 0.5f -
                                 dir * (pl * 0.5f - 0.14f), 0.10f),
                        OnGround(c - side * pw * 0.5f -
                                 dir * (pl * 0.5f - 0.14f), 0.10f),
                        new Color(0.16f, 0.16f, 0.17f), Vector3.up);
                }
                // mancha de óleo no meio da pista
                if (hash % 100 >= 42 && hash % 100 < 68)
                {
                    Vector3 c = Vector3.Lerp(a, b, 0.5f) +
                        side * ((hash % 5 - 2) * half * 0.22f);
                    ctx.B.Plain.AddDisc(OnGround(c, 0.10f),
                        side * (0.8f + (hash % 40) / 40f),
                        dir * (1.3f + (hash % 50) / 40f), 0.55f, 10,
                        new Color(0.13f, 0.13f, 0.15f));
                }
                // trinca atravessando a pista
                if (hash % 100 >= 68 && hash % 100 < 86)
                {
                    Vector3 c = Vector3.Lerp(a, b,
                        0.3f + (hash % 40) / 100f);
                    Vector3 prev = OnGround(c - side * half * 0.85f,
                                            0.10f);
                    for (int k = 1; k <= 4; k++)
                    {
                        float f = -0.85f + k * 0.425f;
                        Vector3 p = OnGround(
                            c + side * (half * f) +
                            dir * ((hash >> k) % 5 - 2) * 0.22f, 0.10f);
                        Vector3 d = (p - prev).normalized;
                        Vector3 perp = new Vector3(d.z, 0f, -d.x) *
                                       0.045f;
                        ctx.B.Plain.AddQuad(prev - perp, prev + perp,
                                            p + perp, p - perp,
                            new Color(0.18f, 0.17f, 0.16f), Vector3.up);
                        prev = p;
                    }
                }
                // areia/terra acumulada na borda da pista
                if (hash % 100 >= 86)
                {
                    int sgn = hash % 2 == 0 ? 1 : -1;
                    Vector3 c = Vector3.Lerp(a, b, 0.5f) +
                        side * (sgn * (half - 0.45f));
                    ctx.B.Dirt.AddDisc(OnGround(c, 0.095f),
                        side * 0.55f, dir * 1.8f, 0.6f, 9,
                        new Color(0.92f, 0.82f, 0.64f));
                }
            }
        }

        /// <summary>Calçada de concreto + sarjeta (meio-fio) dos dois
        /// lados das vias pavimentadas largas.</summary>
        private static void AddSidewalks(Ctx ctx, List<Vector3> pts, float width)
        {
            float walkWidth = width >= 6f ? 2.3f : 1.6f;
            float half = width * 0.5f;
            Color walkTint = new Color(0.90f, 0.89f, 0.86f);
            Color curbTint = new Color(0.78f, 0.77f, 0.74f);
            Color gutterTint = new Color(0.38f, 0.38f, 0.40f);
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
                    Vector3 aIn = FlatY(a + inner, a, 0.20f);
                    Vector3 aOut = FlatY(a + outer, a, 0.20f);
                    Vector3 bOut = FlatY(b + outer, b, 0.20f);
                    Vector3 bIn = FlatY(b + inner, b, 0.20f);
                    float v0 = dist * 0.3f, v1 = (dist + segLen) * 0.3f;
                    // tom por trecho: calçada remendada/suja (v0.7)
                    int segHash = Math.Abs(HashOf(
                        a + sideDir * s * 3f));
                    float wf = 0.86f + (segHash % 100) / 100f * 0.22f;
                    Color walkC = walkTint * wf;
                    if (segHash % 9 == 0) // placa trocada, mais clara
                        walkC = new Color(0.97f, 0.95f, 0.90f);
                    // topo da calçada (com chanfro no meio-fio)
                    Vector3 chamfer = sideDir * (s * 0.14f);
                    ctx.B.Concrete.AddQuadUv(aIn + chamfer, aOut, bOut,
                        bIn + chamfer, walkC,
                        Vector3.up, new Vector2(0f, v0),
                        new Vector2(walkWidth * 0.3f, v0),
                        new Vector2(walkWidth * 0.3f, v1),
                        new Vector2(0f, v1));
                    // chanfro 45° do meio-fio (pega luz diferente)
                    Vector3 aCh = FlatY(a + inner + chamfer, a, 0.20f);
                    Vector3 bCh = FlatY(b + inner + chamfer, b, 0.20f);
                    Vector3 aMid = FlatY(a + inner, a, 0.12f);
                    Vector3 bMid = FlatY(b + inner, b, 0.12f);
                    Vector3 chamferNormal =
                        (Vector3.up - sideDir * s).normalized;
                    // meio-fio caiado de branco em trechos (cal)
                    bool painted = segHash % 5 < 2;
                    Color curbC = painted
                        ? new Color(0.95f, 0.94f, 0.90f) : curbTint;
                    ctx.B.Concrete.AddQuad(aMid, bMid, bCh, aCh,
                                           curbC * 1.04f, chamferNormal);
                    // face vertical do meio-fio até o leito da rua
                    Vector3 aLow = FlatY(a + inner, a, 0.04f);
                    Vector3 bLow = FlatY(b + inner, b, 0.04f);
                    ctx.B.Concrete.AddQuad(aLow, bLow, bMid, aMid,
                                           curbC * 0.88f, sideDir * -s);
                    // faixa de sarjeta escura no pe do meio-fio (v0.5)
                    Vector3 gOff = sideDir * (s * (half - 0.38f));
                    ctx.B.Asphalt.AddQuad(
                        OnGround(a + gOff, 0.085f), OnGround(a + inner, 0.085f),
                        OnGround(b + inner, 0.085f), OnGround(b + gOff, 0.085f),
                        gutterTint, Vector3.up);
                    // talude atrás da calçada: liga o platô da rua ao
                    // terreno (corte de um lado, aterro do outro)
                    Vector3 aTal = a + sideDir * (s * (half + walkWidth + 2.6f));
                    Vector3 bTal = b + sideDir * (s * (half + walkWidth + 2.6f));
                    ctx.B.Dirt.AddQuad(aOut, OnGround(aTal, -0.05f),
                                       OnGround(bTal, -0.05f), bOut,
                                       new Color(0.72f, 0.62f, 0.46f),
                                       Vector3.up);
                    // junta da calcada a cada trecho (~12 m subdividido
                    // em ConvertPoints; risca fina transversal)
                    Vector3 j0 = OnGround(a + inner, 0.215f);
                    Vector3 j1 = OnGround(a + outer, 0.215f);
                    Vector3 jDir = dir * 0.07f;
                    ctx.B.Plain.AddQuad(j0 - jDir, j1 - jDir, j1 + jDir,
                                        j0 + jDir,
                                        new Color(0.55f, 0.54f, 0.52f),
                                        Vector3.up);
                    // placa quebrada/terra e mato no pé do muro (v0.7)
                    if (segHash % 100 < 30)
                    {
                        Vector3 c = Vector3.Lerp(a, b, 0.5f) +
                            sideDir * (s * (half + walkWidth * 0.55f));
                        ctx.B.Dirt.AddDisc(OnGround(c, 0.215f),
                            sideDir * 0.5f, dir * 0.9f, 0.55f, 9,
                            new Color(0.84f, 0.74f, 0.58f));
                    }
                    if (segHash % 100 >= 30 && segHash % 100 < 52)
                    {
                        Vector3 c = Vector3.Lerp(a, b, 0.4f) +
                            sideDir * (s * (half + 0.22f));
                        ctx.B.Plain.AddDisc(OnGround(c, 0.22f),
                            sideDir * 0.16f, dir * 1.1f, 0.5f, 8,
                            new Color(0.30f, 0.52f, 0.24f));
                    }
                }
                dist += segLen;
            }
        }

        /// <summary>Sinalizacao horizontal brasileira (v0.5): faixa
        /// amarela separando sentidos (dupla continua nas principais,
        /// tracejada nas demais) + linhas de bordo brancas.</summary>
        private static void AddCenterLine(Ctx ctx, List<Vector3> pts,
                                          string type, float width)
        {
            Color yellow = new Color(0.98f, 0.78f, 0.16f);
            Color edge = new Color(0.92f, 0.92f, 0.90f);
            bool mainRoad = type == "primary" || type == "secondary" ||
                            type == "trunk" || type == "motorway";
            float dist = 0f;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector3 a = pts[i], b = pts[i + 1];
                Vector3 dir = b - a; dir.y = 0f;
                float segLen = dir.magnitude;
                if (segLen < 0.05f) continue;
                dir /= segLen;
                Vector3 sideDir = new Vector3(dir.z, 0f, -dir.x);
                // tinta gasta: alguns trechos quase apagados (v0.7)
                int lineHash = Math.Abs(HashOf(a));
                Color yellowC = lineHash % 7 == 0
                    ? Color.Lerp(yellow, new Color(0.40f, 0.40f, 0.42f),
                                 0.65f)
                    : yellow * (0.88f + (lineHash % 20) / 100f);
                Color edgeC = lineHash % 6 == 0
                    ? edge * 0.62f : edge;
                if (mainRoad)
                {
                    // dupla amarela continua
                    for (int sgn = -1; sgn <= 1; sgn += 2)
                    {
                        Vector3 off = sideDir * (sgn * 0.16f);
                        Vector3 s = sideDir * 0.07f;
                        ctx.B.Plain.AddQuad(
                            OnGround(a + off - s, 0.12f),
                            OnGround(a + off + s, 0.12f),
                            OnGround(b + off + s, 0.12f),
                            OnGround(b + off - s, 0.12f), yellowC,
                            Vector3.up);
                    }
                }
                else
                {
                    // tracejado amarelo: 3 m pintado, 4 m apagado
                    for (float d = 0f; d < segLen; d += 1.5f)
                    {
                        float phase = (dist + d) % 7f;
                        if (phase > 3f) continue;
                        float d1 = Mathf.Min(d + 1.5f, segLen);
                        Vector3 p0 = a + dir * d, p1 = a + dir * d1;
                        Vector3 s = sideDir * 0.09f;
                        ctx.B.Plain.AddQuad(
                            OnGround(p0 - s, 0.12f), OnGround(p0 + s, 0.12f),
                            OnGround(p1 + s, 0.12f), OnGround(p1 - s, 0.12f),
                            yellowC, Vector3.up);
                    }
                }
                // linhas de bordo brancas
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    Vector3 off = sideDir * (sgn * (width * 0.5f - 0.42f));
                    Vector3 s = sideDir * 0.07f;
                    ctx.B.Plain.AddQuad(
                        OnGround(a + off - s, 0.12f),
                        OnGround(a + off + s, 0.12f),
                        OnGround(b + off + s, 0.12f),
                        OnGround(b + off - s, 0.12f), edgeC, Vector3.up);
                }
                dist += segLen;
            }
        }

        /// <summary>Faixas de pedestre (zebra gasta) nos cruzamentos
        /// principais perto do centro.</summary>
        private static IEnumerator AddCrosswalksSteps(Ctx ctx)
        {
            var degree = new Dictionary<long, int>();
            var sample = new Dictionary<long, Vector3>();
            var direction = new Dictionary<long, Vector3>();
            var widths = new Dictionary<long, float>();
            int roadIndex = 0;
            foreach (RoadPath road in ctx.Result.DrivableRoads)
            {
                if (++roadIndex % 32 == 0) yield return null;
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
            int cap = ctx.Limit(72, 130, 190);
            int placed = 0;
            int checkedNodes = 0;
            Color zebra = new Color(0.95f, 0.94f, 0.90f);
            foreach (KeyValuePair<long, int> pair in degree)
            {
                if (++checkedNodes % 32 == 0) yield return null;
                if (placed >= cap) break;
                if (pair.Value < 3) continue;
                Vector3 center = sample[pair.Key];
                if (Vector3.Distance(center, ctx.Center) > 1600f) continue;
                if ((Math.Abs(HashOf(center)) % 2) != 0) continue;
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
                    ctx.B.Plain.AddQuad(OnGround(p0, 0.12f), OnGround(p1, 0.12f),
                                        OnGround(p2, 0.12f), OnGround(p3, 0.12f),
                                        zebra, Vector3.up);
                }
                // linha de retencao antes da zebra
                Vector3 stopC = origin - dir * 2.1f;
                ctx.B.Plain.AddQuad(
                    OnGround(stopC - side * half - dir * 0.22f, 0.12f),
                    OnGround(stopC + side * half - dir * 0.22f, 0.12f),
                    OnGround(stopC + side * half + dir * 0.22f, 0.12f),
                    OnGround(stopC - side * half + dir * 0.22f, 0.12f),
                    zebra, Vector3.up);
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

        private static IEnumerator BuildRealBuildingsSteps(Ctx ctx)
        {
            if (ctx.Data.buildings == null) yield break;
            int buildingIndex = 0;
            foreach (OsmBuilding b in ctx.Data.buildings)
            {
                if (++buildingIndex % 16 == 0) yield return null;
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
            int seed = Math.Abs(HashOf(footprint[0]));
            float height;
            if (data.height > 1.0) height = (float)Math.Min(data.height, 60.0);
            else if (data.levels > 0) height = (float)data.levels * 3.0f;
            else
            {
                // Auditoria 20/12: sorteio continuo 3,4-6,0 m criava
                // predio de "um andar e meio" com janela esticada.
                // Agora e andar inteiro: planta grande ou sorteio
                // vira dois andares (~6,1 m), o resto terrea ~3,3 m.
                double area2 = 0;
                for (int i = 0; i < footprint.Count; i++)
                {
                    Vector3 p0 = footprint[i];
                    Vector3 p1 = footprint[(i + 1) % footprint.Count];
                    area2 += p0.x * p1.z - p1.x * p0.z;
                }
                double area = Math.Abs(area2) * 0.5;
                height = (area > 240.0 || seed % 10 < 3)
                    ? 6.1f + (seed % 40) / 100f * 0.5f
                    : 3.3f + (seed % 40) / 100f * 0.45f;
            }
            Color wall = seed % 5 < 3
                ? WallColors[seed % 10]
                : WallColors[10 + seed % (WallColors.Length - 10)];
            Color roofTint = RoofTints[(seed / 7) % RoofTints.Length];
            Vector3 centroid = Centroid(footprint);
            // v0.8: base no ponto mais baixo da planta (saia de
            // fundação/arrimo), topo na altura de verdade — nada de
            // flutuar do lado de baixo nem enterrar o de cima.
            float minGround = float.MaxValue;
            foreach (Vector3 fp in footprint)
                minGround = Mathf.Min(minGround, GroundY(fp.x, fp.z));
            float baseY = minGround - 0.55f;
            float topY = GroundY(centroid.x, centroid.z) + height;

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
                // Parede viva do atlas (v0.7): célula neutra tingida,
                // segmentada por trecho e por andar para o barrado
                // ficar no térreo e a sujeira não esticar.
                {
                    Vector3 dirE = edge.normalized;
                    Vector3 faceR = FaceRight(outward);
                    // origem no meio da aresta, base em baseY
                    Vector3 org = new Vector3(mid.x, baseY, mid.z);
                    float edgeLen0 = edge.magnitude;
                    float totalH = topY - baseY;
                    int floors = Mathf.Max(1,
                        Mathf.CeilToInt(totalH / 3.1f));
                    float floorH = totalH / floors;
                    for (int fl = 0; fl < floors; fl++)
                    {
                        // térreo usa a célula inteira (barrado);
                        // andares de cima, acima do barrado
                        float vMin = fl == 0 ? 0f : 0.30f;
                        PlainWallQuad(ctx, org, faceR, outward, 0f,
                            fl * floorH, 0.02f, edgeLen0, floorH,
                            c, seed + i * 3 + fl, vMin, 1f);
                    }
                    // canto/pilastra de esquina em algumas arestas
                    if ((seed + i) % 3 == 0)
                    {
                        Vector3 corner = new Vector3(a.x, baseY, a.z) +
                            outward * 0.06f;
                        Box(ctx.B.Plaster, corner, dirE, outward, 0f,
                            totalH * 0.5f, 0f, 0.34f, totalH, 0.14f,
                            c * 1.06f);
                    }
                }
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

            // Telhado (v0.5): duas aguas de telha quando a planta e
            // mais ou menos retangular e baixa (casa de verdade, nao
            // caixa com tampa); senao laje triangulada + platibanda.
            Vector3 longestDir = Vector3.right;
            float longestLen = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector3 edge = footprint[(i + 1) % n] - footprint[i];
                edge.y = 0f;
                if (edge.magnitude > longestLen)
                {
                    longestLen = edge.magnitude;
                    longestDir = edge.normalized;
                }
            }
            Vector3 roofFwd = new Vector3(longestDir.z, 0f, -longestDir.x);
            float minX = float.MaxValue, maxX = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (Vector3 fp in footprint)
            {
                Vector3 rel = fp - centroid;
                float lx = Vector3.Dot(rel, longestDir);
                float lz = Vector3.Dot(rel, roofFwd);
                minX = Mathf.Min(minX, lx); maxX = Mathf.Max(maxX, lx);
                minZ = Mathf.Min(minZ, lz); maxZ = Mathf.Max(maxZ, lz);
            }
            float footW = maxX - minX, footD = maxZ - minZ;
            bool gable = height < 7.5f && footW > 4f && footD > 3.5f &&
                         footW < 26f && footD < 20f && seed % 4 != 0;
            Vector3 roofOrigin = new Vector3(centroid.x, baseY, centroid.z) +
                longestDir * ((minX + maxX) * 0.5f) +
                roofFwd * ((minZ + maxZ) * 0.5f);
            if (gable)
            {
                AddGableRoof(ctx, roofOrigin, longestDir, roofFwd,
                             footW, footD, topY - baseY,
                             Mathf.Clamp(footD * 0.30f, 1.1f, 2.4f),
                             roofTint, wall);
            }
            else
            {
                List<int> tris = Triangulate(footprint);
                for (int i = 0; i + 2 < tris.Count; i += 3)
                {
                    Vector3 a = footprint[tris[i]]; a.y = topY;
                    Vector3 b = footprint[tris[i + 1]]; b.y = topY;
                    Vector3 c = footprint[tris[i + 2]]; c.y = topY;
                    (UseVariant(centroid) ? ctx.B.Roof2 : ctx.B.Roof)
                        .AddTriangle(a, c, b, roofTint, Vector3.up);
                }
            }
            // Caixa d'agua + (as vezes) parabólica e ar-condicionado
            if (seed % 3 == 0)
            {
                Vector3 tankPos = new Vector3(centroid.x,
                    gable ? topY + 0.9f : topY, centroid.z);
                ctx.B.Plain.AddCylinder(tankPos, 0.75f, 0.95f, 10,
                                        new Color(0.12f, 0.34f, 0.80f));
                ctx.B.Plain.AddCylinder(tankPos + Vector3.up * 0.95f,
                                        0.80f, 0.10f, 10,
                                        new Color(0.10f, 0.28f, 0.68f));
            }
            if (seed % 4 == 1)
            {
                Vector3 dishBase = new Vector3(centroid.x + footW * 0.25f,
                    topY + 0.4f, centroid.z);
                ctx.B.Plain.AddBeam(dishBase, dishBase + Vector3.up * 0.8f,
                                    0.04f, PoleColor, 5);
                ctx.B.Plain.AddDisc(dishBase + Vector3.up * 1.05f,
                                    longestDir,
                                    (roofFwd * 0.7f + Vector3.up).normalized,
                                    0.62f, 12, new Color(0.88f, 0.88f, 0.90f));
            }
            // Porta na parede mais comprida, virada para o centro
            // (predio com nome no OSM ganha letreiro real na fachada)
            Vector3 faceDir = roofFwd;
            if (Vector3.Dot(faceDir, ctx.Center - centroid) < 0f)
                faceDir = -faceDir;
            Vector3 doorPos = roofOrigin + faceDir * (footD * 0.5f + 0.05f);
            Box(ctx.B.Plain, new Vector3(doorPos.x, 0f, doorPos.z),
                longestDir, faceDir, 0f, baseY + 1.35f, 0f,
                1.15f, 2.35f, 0.12f,
                SignColors[seed % SignColors.Length] * 0.8f);
            if (!string.IsNullOrEmpty(data.name))
            {
                Vector3 signPos = roofOrigin +
                    faceDir * (footD * 0.5f + 0.22f);
                Box(ctx.B.Plain, new Vector3(signPos.x, 0f, signPos.z),
                    longestDir, faceDir, 0f, topY - 0.55f, 0f,
                    Mathf.Min(footW * 0.9f, 11f), 0.85f, 0.16f,
                    SignColors[(seed / 3) % SignColors.Length]);
                CreateTextLabel(ctx,
                    new Vector3(signPos.x, topY - 0.55f, signPos.z) +
                        faceDir * 0.12f,
                    faceDir, data.name.Trim(), 0.60f,
                    Mathf.Min(footW * 0.85f, 10.5f), Color.white);
            }
        }

        /// <summary>Janela numa parede qualquer (dir = ao longo da
        /// parede, outward = fora): painel do atlas (esquadria,
        /// vidro, cortina, grade desenhada) + grade/soleira 3D
        /// salientes. v0.7: substitui as caixas lisas da v0.6.</summary>
        private static void AddWindowOnWall(Ctx ctx, Vector3 pos, Vector3 dir,
                                            Vector3 outward, float centerY,
                                            float w, float h, int seed)
        {
            Vector3 faceR = FaceRight(outward);
            Vector3 origin = new Vector3(pos.x, centerY - h * 0.5f,
                                         pos.z);
            int variant = Math.Abs(seed) % FacadeAtlas.ResidentialCount;
            FacadeQuad(ctx, origin, faceR, outward, 0f, 0f, 0.045f,
                       w + 0.22f, h + 0.18f,
                       FacadeAtlas.UvWindowPanel(variant),
                       Color.white);
            // moldura saliente (topo e laterais) = profundidade
            Vector3 boxOrigin = new Vector3(pos.x, 0f, pos.z);
            Box(ctx.B.Plain, boxOrigin, faceR, outward, 0f,
                centerY + h * 0.5f + 0.07f, 0.07f, w + 0.30f, 0.10f,
                0.14f, FrameWhite);
            for (int sgn = -1; sgn <= 1; sgn += 2)
                Box(ctx.B.Plain, boxOrigin, faceR, outward,
                    sgn * (w * 0.5f + 0.10f), centerY, 0.07f, 0.10f,
                    h + 0.16f, 0.14f, FrameWhite);
            if (seed % 3 == 0)
                AddGrade3D(ctx, boxOrigin, faceR, outward, 0f, centerY,
                           0.13f, w, h);
            else
                // soleira mesmo sem grade
                Box(ctx.B.Concrete, boxOrigin, faceR, outward, 0f,
                    centerY - h * 0.5f - 0.05f, 0.10f, w + 0.28f,
                    0.09f, 0.24f, new Color(0.90f, 0.89f, 0.85f));
            // janela acesa à noite em parte das casas (véu quente
            // sobre o vidro; de dia lê como cortina clara)
            if (seed % 4 == 0)
                Box(ctx.B.Emissive, boxOrigin, faceR, outward, 0f,
                    centerY, 0.06f, w * 0.86f, h * 0.86f, 0.02f,
                    WindowGlow);
            // ar-condicionado de janela em algumas (caixa saliente)
            if (seed % 7 == 3)
            {
                Box(ctx.B.Plain, boxOrigin, faceR, outward, 0f,
                    centerY - h * 0.28f, 0.30f, w * 0.72f, 0.52f,
                    0.48f, new Color(0.90f, 0.90f, 0.88f));
                Box(ctx.B.Plain, boxOrigin, faceR, outward, 0f,
                    centerY - h * 0.28f, 0.55f, w * 0.60f, 0.38f,
                    0.03f, new Color(0.42f, 0.44f, 0.46f));
            }
        }

        // ---------- casas geradas detalhadas ----------

        /// <summary>
        /// Casas ao longo das ruas reais onde o OSM não tem a casa
        /// desenhada. Determinístico por cidade. Estilo genérico do
        /// interior baiano (sem copiar imagem de rua de terceiros).
        /// </summary>
        private static IEnumerator GenerateStreetHousesSteps(
            Ctx ctx, Action<float> onProgress)
        {
            if (ctx.Data.roads == null) yield break;
            System.Random rng = ctx.Rng;
            int generated = 0;
            // v0.5: rua cheia de casa (celulas menores pagam a conta
            // no culling; ver Builders).
            int maxHouses = ctx.Limit(680, 1140, 1540);

            var orderedRoads = new List<OsmRoad>(ctx.Data.roads);
            orderedRoads.Sort(delegate (OsmRoad a, OsmRoad b)
            {
                return OsmRoadCenterDist(ctx, a)
                    .CompareTo(OsmRoadCenterDist(ctx, b));
            });
            foreach (OsmRoad road in orderedRoads)
            {
                if (generated >= maxHouses) break;
                if (road.type != "residential" && road.type != "unclassified" &&
                    road.type != "tertiary" && road.type != "living_street" &&
                    road.type != "secondary" && road.type != "primary")
                    continue;

                List<Vector3> pts = ConvertPoints(road.pts, 0f, false);
                float halfRoad = RoadWidth(road.type) * 0.5f;
                bool mainRoad = road.type == "tertiary" ||
                                road.type == "secondary" ||
                                road.type == "primary";
                // Auditoria de escala 20/12: lote de 10,2-14,8 m com
                // testada de ate 14,4 m fazia cada loja/casa parecer
                // um galpao e a rua, vazia. Testada de casa/loja do
                // interior: ~6-9 m, lote colado no lote no centro.
                // A fase anda junto com a rua (sem reiniciar a cada
                // trecho de ~12 m, o que aglomerava casa na juncao).
                float nextHouseIn = 2.5f;
                // 21/12: ultimas 2 fachadas de cada lado DESTA rua.
                // Antes so existia a ultima casa gerada no geral,
                // que e a do outro lado: a vizinha do mesmo lado
                // podia repetir a mesma celula/placa colada.
                int lastNeg1 = -1, lastNeg2 = -1;
                int lastPos1 = -1, lastPos2 = -1;
                for (int i = 0; i < pts.Count - 1 && generated < maxHouses; i++)
                {
                    Vector3 a = pts[i], b = pts[i + 1];
                    Vector3 dir = b - a; dir.y = 0f;
                    float segLen = dir.magnitude;
                    if (segLen < 2f) { nextHouseIn -= segLen; continue; }
                    dir /= segLen;
                    Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                    float segDistCenter = Vector3.Distance(
                        (a + b) * 0.5f, ctx.Center);
                    // (nao aperta mais: o teto de casas da qualidade
                    // Alta ja e gasto perto do centro; lote menor que
                    // isso deixava o bairro sem casa nenhuma)
                    float spacing = (mainRoad || segDistCenter < 650f)
                        ? 7.6f + (float)rng.NextDouble() * 2.0f
                        : 8.8f + (float)rng.NextDouble() * 2.6f;
                    float d = nextHouseIn;
                    for (; d < segLen; d += spacing)
                    {
                        Vector3 streetPoint = a + dir * d;
                        float distCenter = Vector3.Distance(streetPoint,
                                                            ctx.Center);
                        if (distCenter > 2700f) continue;
                        float density = distCenter < 800f ? 0.99f
                                      : distCenter < 1800f ? 0.84f : 0.52f;

                        for (int sIdx = -1; sIdx <= 1; sIdx += 2)
                        {
                            if (generated >= maxHouses) break;
                            if (rng.NextDouble() > density) continue;
                            float depth = 8f + (float)rng.NextDouble() * 4f;
                            bool commercialLot = (mainRoad ||
                                distCenter < 650f) &&
                                rng.NextDouble() < (distCenter < 650f
                                    ? 0.78 : 0.45);
                            // Fachada perto da calcada (rua brasileira
                            // e parede+muro na calcada, nao gramado):
                            // comercio quase colado, casa com quintal
                            // curto atras do muro.
                            float frontClear = commercialLot
                                ? 2.45f + (float)rng.NextDouble() * 0.7f
                                : 2.45f + (float)rng.NextDouble() * 1.7f;
                            float setback = halfRoad + frontClear +
                                            depth * 0.5f;
                            Vector3 houseCenter = streetPoint +
                                                  side * (sIdx * setback);
                            if (NearRoad(ctx, houseCenter, depth * 0.5f + 3.2f))
                                continue;
                            if (NearAny(ctx.RealBuildingCenters, houseCenter, 16f))
                                continue;
                            if (TerrainHeight.Slope(houseCenter.x,
                                                    houseCenter.z) > 0.85f)
                                continue;

                            float w = commercialLot && distCenter < 650f
                                ? spacing - 0.3f -
                                  (float)rng.NextDouble() * 0.5f
                                : 6.4f + (float)rng.NextDouble() * 2.0f;
                            bool twoFloors = rng.NextDouble() >
                                (commercialLot && distCenter < 650f
                                    ? 0.30
                                    : mainRoad || distCenter < 500f
                                        ? 0.68 : 0.84);
                            // Pe-direito real: terrea 3,15-3,60 m de
                            // parede (porta do atlas ~2,0-2,2 m);
                            // dois andares 5,9-6,4 m (~3 m/andar).
                            float h = twoFloors
                                ? 5.9f + (float)rng.NextDouble() * 0.5f
                                : 3.15f + (float)rng.NextDouble() * 0.45f;
                            bool commercial = commercialLot;
                            Vector3 forward = -side * sIdx; // frente p/ rua
                            // 21/12: nao nasce dentro da vizinha de
                            // esquina/rua paralela (parede encostada
                            // no centro comercial continua valendo).
                            if (OverlapsPlacedHouse(ctx, houseCenter,
                                    dir, forward, w, depth))
                                continue;
                            Vector3 frontPoint = houseCenter +
                                forward * (depth * 0.5f);
                            Vector3 origin = new Vector3(
                                houseCenter.x,
                                GroundY(frontPoint.x, frontPoint.z) - 0.30f,
                                houseCenter.z);
                            int avoid1 = sIdx < 0 ? lastNeg1 : lastPos1;
                            int avoid2 = sIdx < 0 ? lastNeg2 : lastPos2;
                            int facadeCode = AddHouse(ctx, origin, dir,
                                forward, w, depth, h, twoFloors,
                                commercial,
                                halfRoad + frontClear + depth * 0.5f,
                                halfRoad, avoid1, avoid2);
                            if (sIdx < 0)
                            { lastNeg2 = lastNeg1; lastNeg1 = facadeCode; }
                            else
                            { lastPos2 = lastPos1; lastPos1 = facadeCode; }
                            generated++;
                            ctx.Result.GeneratedHouseCount = generated;
                            if (onProgress != null)
                                onProgress(Mathf.Clamp01(
                                    generated / (float)maxHouses));
                            if (generated % 24 == 0)
                                yield return null;
                        }
                    }
                    nextHouseIn = d - segLen;
                }
            }
            ctx.Result.GeneratedHouseCount = generated;
        }

        private static float OsmRoadCenterDist(Ctx ctx, OsmRoad road)
        {
            if (road.pts == null || road.pts.Length < 2) return float.MaxValue;
            int mid = (road.pts.Length / 4) * 2;
            Vector3 p = GeoMath.ToLocal(road.pts[mid], road.pts[mid + 1], 0f);
            return Vector3.Distance(p, ctx.Center);
        }

        /// <summary>
        /// Uma casa/prédio misto completo, frente em +forward.
        /// Casa por casa (v0.7): cada casa nasce de uma semente
        /// própria — célula do atlas (nunca igual à vizinha), tom,
        /// telhado (tipo/inclinação/cor), grade, varanda/sacada,
        /// pilastra, luminária, vaso, muro/portão, caixa d'água,
        /// antena/parabólica e ar-condicionado variam por casa.
        /// Estilo geral das ruas do interior baiano, modelagem
        /// própria: nenhuma fachada específica é copiada de foto.
        /// </summary>
        /// <param name="centerToRoadCenter">distancia do centro da
        /// casa ao eixo da rua (para o muro nao invadir a calcada).</param>
        /// <returns>codigo da celula do atlas usada (21/12: quem
        /// chama guarda as ultimas do lado para a vizinha nao
        /// repetir). avoid1/avoid2 = codigos das duas vizinhas
        /// anteriores do mesmo lado da rua (-1 = nenhuma).</returns>
        private static int AddHouse(Ctx ctx, Vector3 origin, Vector3 right,
                                     Vector3 forward, float w, float depth,
                                     float h, bool twoFloors, bool commercial,
                                     float centerToRoadCenter, float halfRoad,
                                     int avoid1, int avoid2)
        {
            System.Random rng = ctx.Rng;
            int houseSeed = rng.Next(1000000);
            float front = depth * 0.5f;
            float groundY = 0.30f; // origin está 0,30 m abaixo do chão
            float totalH = h + groundY;
            Vector3 faceR = FaceRight(forward);
            // v0.7 colisão: casa gerada é parede de verdade
            CollisionWorld.AddBox(origin, right, forward, w * 0.5f,
                                  depth * 0.5f, origin.y, origin.y + totalH);

            // --- variante do atlas (vizinha nunca repete) ---
            int variant, code;
            if (commercial)
            {
                variant = rng.Next(FacadeAtlas.CommercialCount);
                code = 100 + variant;
            }
            else if (twoFloors)
            {
                variant = rng.Next(FacadeAtlas.TwoFloorCount);
                code = 200 + variant;
            }
            else
            {
                variant = rng.Next(FacadeAtlas.ResidentialCount);
                code = variant;
            }
            // 21/12: anda pela celula ate sair das proibidas (a
            // ultima do outro lado + as duas ultimas do mesmo
            // lado). Com 4 celulas comerciais sobra sempre pelo
            // menos 1 livre; o teto de voltas e so seguranca.
            {
                int count = commercial ? FacadeAtlas.CommercialCount
                    : twoFloors ? FacadeAtlas.TwoFloorCount
                    : FacadeAtlas.ResidentialCount;
                for (int step = 0; step < count &&
                     (code == ctx.LastFacadeVariant ||
                      code == avoid1 || code == avoid2); step++)
                {
                    variant = (variant + 1) % count;
                    code = commercial ? 100 + variant
                        : twoFloors ? 200 + variant : variant;
                }
            }
            ctx.LastFacadeVariant = code;
            ctx.PlacedHouses.Add(new PlacedHouse
            {
                Center = origin, Right = right, Forward = forward,
                HalfW = w * 0.5f, HalfD = depth * 0.5f,
            });

            Color wall = commercial
                ? FacadeAtlas.WallColorCommercial(variant)
                : twoFloors ? FacadeAtlas.WallColorTwoFloor(variant)
                : FacadeAtlas.WallColorResidential(variant);
            Color accent = commercial
                ? FacadeAtlas.SignColorCommercial(variant)
                : twoFloors ? FacadeAtlas.AccentColorTwoFloor(variant)
                : FacadeAtlas.AccentColorResidential(variant);
            Color trim = rng.NextDouble() < 0.6 ? accent
                : SignColors[rng.Next(SignColors.Length)];
            Color roofTint = RoofTints[rng.Next(RoofTints.Length)] *
                (0.92f + (float)rng.NextDouble() * 0.16f);
            Color tint = FacadeTint(rng);

            // Fundação / baldrame + saia de arrimo (v0.8): desce até
            // abaixo do canto mais baixo do lote — casa em ladeira
            // nunca flutua nem nasce enterrada.
            {
                float minG = float.MaxValue, maxG = float.MinValue;
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 corner = P(origin, right, forward,
                            sx * w * 0.5f, 0f, sz * depth * 0.5f);
                        float g = GroundY(corner.x, corner.z);
                        minG = Mathf.Min(minG, g);
                        maxG = Mathf.Max(maxG, g);
                    }
                float skirtTop = groundY + 0.12f;
                float skirtBottom = minG - 0.70f - origin.y;
                float skirtH = Mathf.Max(0.5f, skirtTop - skirtBottom);
                Box(ctx.B.Concrete, origin, right, forward, 0f,
                    skirtBottom + skirtH * 0.5f, 0f,
                    w + 0.34f, skirtH, depth + 0.34f,
                    new Color(0.70f, 0.68f, 0.64f));
                // platô do lote (terra nivelada ao redor da casa)
                Box(ctx.B.Dirt, origin, right, forward, 0f,
                    groundY - 0.06f, 0f, w + 2.2f, 0.14f,
                    depth + 2.2f, new Color(0.78f, 0.68f, 0.52f));
            }
            // Corpo (sombra/solidez) + laterais/fundos do atlas
            ctx.B.Plaster.AddOrientedBox(
                P(origin, right, forward, 0f, 0f, 0f), right, forward,
                new Vector3(w, totalH, depth), wall * 0.92f,
                wall * 0.88f);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 outward = right * s;
                PlainWallQuad(ctx, origin, FaceRight(outward), outward,
                              0f, 0f, w * 0.5f + 0.02f, depth, totalH,
                              wall * (s > 0 ? 0.96f : 0.90f),
                              houseSeed + s);
            }
            PlainWallQuad(ctx, origin, FaceRight(-forward), -forward,
                          0f, 0f, front + 0.02f, w, totalH, wall * 0.88f,
                          houseSeed + 7);

            // --- fachada da frente (atlas) ---
            FacadeAtlas.Layout layout = twoFloors && !commercial
                ? FacadeAtlas.LayoutTwoFloor(variant)
                : FacadeAtlas.LayoutResidential(variant);
            if (commercial && twoFloors)
            {
                // térreo comercial + andar de cima liso com janelas
                FacadeQuad(ctx, origin, faceR, forward, 0f, 0f,
                           front + 0.03f, w, 3.35f,
                           FacadeAtlas.UvCommercial(variant), tint);
                PlainWallQuad(ctx, origin, faceR, forward, 0f, 3.35f,
                              front + 0.03f, w, totalH - 3.35f, wall,
                              houseSeed + 3, 0.30f, 1f);
                // 21/12: metade dos predios mistos ganha a frente
                // de vidro espelhado (AddCommercialDetails) e a
                // outra metade, janelas de verdade. Antes os dois
                // eram desenhados e o vidro cobria as janelas.
                if (houseSeed % 100 >= 55)
                {
                    int wins = Mathf.Max(2, Mathf.FloorToInt(w / 2.7f));
                    for (int i = 0; i < wins; i++)
                    {
                        float fx = -w * 0.5f + (i + 0.5f) * (w / wins);
                        Vector3 wp = P(origin, faceR, forward, fx, 0f,
                                       front + 0.03f);
                        AddWindowOnWall(ctx, wp, faceR, forward,
                                        origin.y + groundY + 4.35f,
                                        1.15f, 1.3f, houseSeed + i * 13);
                    }
                }
            }
            else if (commercial)
            {
                FacadeQuad(ctx, origin, faceR, forward, 0f, 0f,
                           front + 0.03f, w, totalH,
                           FacadeAtlas.UvCommercial(variant), tint);
            }
            else if (twoFloors)
            {
                FacadeQuad(ctx, origin, faceR, forward, 0f, 0f,
                           front + 0.03f, w, totalH,
                           FacadeAtlas.UvTwoFloor(variant), tint);
            }
            else
            {
                FacadeQuad(ctx, origin, faceR, forward, 0f, 0f,
                           front + 0.03f, w, totalH,
                           FacadeAtlas.UvResidential(variant), tint);
            }

            // Quintal da frente pavimentado (concreto/terra), nao grama
            float yardDepth = Mathf.Max(0.6f,
                centerToRoadCenter - halfRoad - 1.85f - front);
            if (!commercial && yardDepth > 0.7f)
                Box(ctx.B.Concrete, origin, right, forward, 0f,
                    groundY + 0.03f, front + yardDepth * 0.5f,
                    w + 1.2f, 0.08f, yardDepth,
                    rng.NextDouble() < 0.5
                        ? new Color(0.84f, 0.80f, 0.72f)
                        : new Color(0.78f, 0.68f, 0.54f));

            bool slabRoof = commercial || rng.NextDouble() < 0.30;
            if (slabRoof)
            {
                // Laje com platibanda (frente do atlas, tingida)
                Box(ctx.B.Concrete, origin, right, forward, 0f,
                    totalH + 0.12f, 0f, w + 0.5f, 0.24f, depth + 0.5f,
                    new Color(0.84f, 0.82f, 0.78f));
                PlainWallQuad(ctx, origin, faceR, forward, 0f,
                              totalH + 0.18f, front + 0.28f, w + 0.5f,
                              0.55f, wall * 1.02f, houseSeed + 11,
                              0.30f, 1f);
                Box(ctx.B.Plaster, origin, right, forward, -w * 0.5f - 0.16f,
                    totalH + 0.45f, 0f, 0.18f, 0.55f, depth + 0.5f, wall);
                Box(ctx.B.Plaster, origin, right, forward, w * 0.5f + 0.16f,
                    totalH + 0.45f, 0f, 0.18f, 0.55f, depth + 0.5f, wall);
            }
            else
            {
                AddGableRoof(ctx, origin, right, forward, w, depth,
                             totalH,
                             1.30f + (float)rng.NextDouble() * 1.05f,
                             roofTint, wall);
            }

            if (commercial)
                AddCommercialDetails(ctx, origin, faceR, forward, w,
                                     front, groundY, totalH, variant,
                                     accent, houseSeed);
            else
                AddResidentialDetails(ctx, origin, faceR, forward, w,
                                      front, groundY, totalH, layout,
                                      trim, yardDepth, twoFloors,
                                      houseSeed);

            // Janelas laterais (posição/altura únicas por casa)
            for (int s = -1; s <= 1; s += 2)
            {
                if (rng.NextDouble() < 0.30) continue;
                Vector3 outward = right * s;
                int sideWins = rng.NextDouble() < 0.35 ? 2 : 1;
                for (int i = 0; i < sideWins; i++)
                {
                    float lz = (float)(rng.NextDouble() - 0.5) *
                               depth * 0.55f;
                    float wy = groundY + 1.55f +
                        (float)rng.NextDouble() * 0.45f +
                        (twoFloors && i == 1 ? 2.9f : 0f);
                    Vector3 wp = P(origin, right, forward,
                                   s * (w * 0.5f + 0.03f), 0f, lz);
                    AddWindowOnWall(ctx, wp, forward, outward,
                                    origin.y + wy,
                                    0.95f + (float)rng.NextDouble() * 0.3f,
                                    1.10f + (float)rng.NextDouble() * 0.3f,
                                    houseSeed + s * 31 + i * 7);
                }
            }

            AddRoofAccessories(ctx, origin, right, forward, w, depth,
                               totalH, slabRoof);
            if (!commercial)
            {
                AddFrontWallAndGate(ctx, origin, right, forward, w, front,
                                    groundY, wall,
                                    centerToRoadCenter, halfRoad);
                // Planta no quintal + varal de roupa as vezes
                if (yardDepth > 0.85f && rng.NextDouble() < 0.55)
                {
                    float bx = (rng.NextDouble() < 0.5 ? -1f : 1f) *
                               w * 0.36f;
                    float bz = front + Mathf.Min(
                        0.9f + (float)rng.NextDouble() * 1.2f,
                        yardDepth - 0.35f);
                    float br = 0.45f + (float)rng.NextDouble() * 0.4f;
                    ctx.B.Plain.AddSphereScaled(
                        P(origin, right, forward, bx, groundY + br * 0.7f, bz),
                        new Vector3(br, br * 0.75f, br), 7, 4,
                        Color.Lerp(LeafA, LeafSun,
                                   (float)rng.NextDouble()));
                }
                // Vida no quintal da frente (25/12), so onde
                // cabe sem pesar: perto do centro, fora do Leve.
                AddHouseLifeDetails(ctx, origin, right, forward, w,
                                    front, groundY, yardDepth,
                                    houseSeed);
                if (yardDepth > 1.75f && rng.NextDouble() < 0.22)
                {
                    Vector3 lineA = P(origin, right, forward, -w * 0.42f,
                                      groundY + 1.9f, front + 1.5f);
                    Vector3 lineB = P(origin, right, forward, w * 0.30f,
                                      groundY + 1.9f, front + 1.5f);
                    ctx.B.Wire.AddBeam(lineA, lineB, 0.012f, WireColor, 4);
                    for (int cloth = 0; cloth < 3; cloth++)
                    {
                        float cx = -w * 0.36f + cloth * w * 0.24f;
                        Box(ctx.B.Plain, origin, right, forward, cx,
                            groundY + 1.55f, front + 1.5f,
                            w * 0.17f, 0.68f, 0.03f,
                            SignColors[rng.Next(SignColors.Length)] *
                                1.05f);
                    }
                }
            }
            return code;
        }


        /// <summary>Vida casa por casa (25/12): cadeira de
        /// plastico e mesinha, bicicleta encostada, rede, cachorro
        /// deitado, vasos grandes, balde e vassoura — 2 itens por
        /// casa pela semente, so perto do centro e fora do Leve
        /// (mesh combinada das celulas existentes, nenhum renderer
        /// novo; longe do centro a casa segue como estava para o
        /// Moto G60 nao pagar detalhe que ninguem ve de perto).
        /// Tudo dentro do quintal, nunca na calcada.</summary>
        private static void AddHouseLifeDetails(
            Ctx ctx, Vector3 origin, Vector3 right, Vector3 forward,
            float w, float front, float groundY, float yardDepth,
            int houseSeed)
        {
            if (ctx.Quality == QualityLevel.Leve) return;
            if (yardDepth < 0.95f) return;
            float dx = origin.x - ctx.Center.x;
            float dz = origin.z - ctx.Center.z;
            float radius = ctx.Quality == QualityLevel.Alta
                ? 1600f : 1100f;
            if (dx * dx + dz * dz > radius * radius) return;
            if (houseSeed % 100 >= 62) return; // nem toda casa
            System.Random rng = ctx.Rng;
            Color itemCol = SignColors[rng.Next(SignColors.Length)];
            float z = front + Mathf.Min(0.85f, yardDepth - 0.35f);
            int first = houseSeed % 5;
            int second = (houseSeed / 5) % 5;
            for (int k = 0; k < 2; k++)
            {
                int kind = k == 0 ? first : second;
                if (k == 1 && kind == first) continue;
                float x = (k == 0 ? -1f : 1f) * w * 0.30f;
                if (kind == 0)
                {
                    // Cadeira de plastico + mesinha com garrafa
                    Box(ctx.B.Plain, origin, right, forward, x,
                        groundY + 0.45f, z, 0.52f, 0.07f, 0.50f,
                        itemCol);
                    Box(ctx.B.Plain, origin, right, forward, x,
                        groundY + 0.78f, z - 0.24f, 0.52f, 0.62f,
                        0.07f, itemCol);
                    for (int lx = -1; lx <= 1; lx += 2)
                        for (int lz = -1; lz <= 1; lz += 2)
                            Box(ctx.B.Plain, origin, right, forward,
                                x + lx * 0.21f, groundY + 0.22f,
                                z + lz * 0.20f, 0.06f, 0.45f, 0.06f,
                                itemCol);
                    Box(ctx.B.Plain, origin, right, forward,
                        x + 0.62f, groundY + 0.56f, z,
                        0.55f, 0.06f, 0.55f,
                        new Color(0.94f, 0.93f, 0.90f));
                    Box(ctx.B.Plain, origin, right, forward,
                        x + 0.62f, groundY + 0.27f, z,
                        0.09f, 0.54f, 0.09f,
                        new Color(0.85f, 0.84f, 0.82f));
                    ctx.B.Plain.AddCylinder(
                        P(origin, right, forward, x + 0.55f,
                          groundY + 0.59f, z + 0.08f),
                        0.045f, 0.24f, 7,
                        new Color(0.15f, 0.45f, 0.75f), 0.035f);
                }
                else if (kind == 1)
                {
                    // Bicicleta generica encostada na fachada
                    float bz = front + 0.38f;
                    for (int wx = -1; wx <= 1; wx += 2)
                    {
                        Vector3 wheel = P(origin, right, forward,
                            x + wx * 0.52f, groundY + 0.34f, bz);
                        ctx.B.Plain.AddDisc(wheel, right, Vector3.up,
                            0.34f, 12, new Color(0.10f, 0.10f, 0.11f));
                        ctx.B.Plain.AddDisc(
                            wheel + forward * 0.03f, right,
                            Vector3.up, 0.20f, 10,
                            new Color(0.70f, 0.71f, 0.73f));
                    }
                    Vector3 rear = P(origin, right, forward,
                        x - 0.52f, groundY + 0.34f, bz);
                    Vector3 seat = P(origin, right, forward,
                        x - 0.18f, groundY + 0.92f, bz);
                    Vector3 bars = P(origin, right, forward,
                        x + 0.42f, groundY + 0.98f, bz);
                    Vector3 crank = P(origin, right, forward,
                        x + 0.02f, groundY + 0.38f, bz);
                    ctx.B.Plain.AddBeam(rear, seat, 0.028f, itemCol, 5);
                    ctx.B.Plain.AddBeam(seat, bars, 0.028f, itemCol, 5);
                    ctx.B.Plain.AddBeam(crank, bars, 0.028f, itemCol, 5);
                    ctx.B.Plain.AddBeam(rear, crank, 0.024f, itemCol, 5);
                    Box(ctx.B.Plain, origin, right, forward,
                        x - 0.18f, groundY + 0.97f, bz,
                        0.28f, 0.07f, 0.16f,
                        new Color(0.12f, 0.12f, 0.14f));
                }
                else if (kind == 2 && yardDepth > 1.45f)
                {
                    // Rede armada no quintal (tecido com barriga)
                    Vector3 a0 = P(origin, right, forward,
                        x - 1.05f, groundY + 1.25f, z + 0.35f);
                    Vector3 a1 = P(origin, right, forward,
                        x + 1.05f, groundY + 1.25f, z + 0.35f);
                    Vector3 mid = (a0 + a1) * 0.5f -
                                  Vector3.up * 0.42f;
                    float hw = 0.34f;
                    ctx.B.Plain.AddQuad(a0 - forward * hw,
                        a0 + forward * hw, mid + forward * hw,
                        mid - forward * hw, itemCol * 1.05f,
                        Vector3.up);
                    ctx.B.Plain.AddQuad(mid - forward * hw,
                        mid + forward * hw, a1 + forward * hw,
                        a1 - forward * hw, itemCol, Vector3.up);
                    ctx.B.Wire.AddBeam(a0, a0 - Vector3.up * 1.25f,
                                      0.035f, TrunkColor, 5);
                    ctx.B.Wire.AddBeam(a1, a1 - Vector3.up * 1.25f,
                                      0.035f, TrunkColor, 5);
                }
                else if (kind == 3)
                {
                    // Cachorro deitado no quintal
                    Color dogCol = new Color(0.62f, 0.44f, 0.26f);
                    Vector3 dog = P(origin, right, forward, x,
                        groundY + 0.17f, z);
                    ctx.B.Plain.AddSphereScaled(dog,
                        new Vector3(0.36f, 0.18f, 0.22f), 8, 6,
                        dogCol);
                    ctx.B.Plain.AddSphere(
                        dog + right * 0.38f + Vector3.up * 0.10f,
                        0.135f, 8, 6, dogCol);
                    ctx.B.Plain.AddBeam(dog - right * 0.34f,
                        dog - right * 0.55f + Vector3.up * 0.15f,
                        0.035f, dogCol, 5);
                }
                else
                {
                    // Vasos grandes + balde e vassoura na parede
                    for (int v = 0; v < 2; v++)
                    {
                        float vx = x + (v == 0 ? -0.35f : 0.35f);
                        ctx.B.Plain.AddCylinder(
                            P(origin, right, forward, vx,
                              groundY + 0.02f, z),
                            0.24f, 0.42f, 9,
                            new Color(0.72f, 0.38f, 0.22f), 0.19f);
                        ctx.B.Plain.AddSphereScaled(
                            P(origin, right, forward, vx,
                              groundY + 0.62f, z),
                            new Vector3(0.34f, 0.30f, 0.34f), 7, 5,
                            Color.Lerp(LeafA, LeafSun,
                                       (float)rng.NextDouble()));
                    }
                    ctx.B.Plain.AddCylinder(
                        P(origin, right, forward, x + 0.78f,
                          groundY + 0.02f, front + 0.42f),
                        0.19f, 0.34f, 9, itemCol, 0.15f);
                    Vector3 broomTop = P(origin, right, forward,
                        x - 0.78f, groundY + 1.35f, front + 0.30f);
                    Vector3 broomBase = P(origin, right, forward,
                        x - 0.70f, groundY + 0.28f, front + 0.52f);
                    ctx.B.Plain.AddBeam(broomTop, broomBase, 0.025f,
                                        TrunkColor, 5);
                    Box(ctx.B.Plain, origin, right, forward,
                        x - 0.70f, groundY + 0.14f, front + 0.54f,
                        0.30f, 0.28f, 0.10f,
                        new Color(0.82f, 0.68f, 0.34f));
                }
            }
        }

        /// <summary>Camada 3D única da casa residencial sobre a
        /// fachada do atlas: grade, soleira, degrau, varanda/sacada,
        /// pilastra, moldura, luminária, vaso, basculante.</summary>
        private static void AddResidentialDetails(
            Ctx ctx, Vector3 origin, Vector3 faceR, Vector3 forward,
            float w, float front, float groundY, float totalH,
            FacadeAtlas.Layout layout, Color trim, float yardDepth,
            bool twoFloors, int houseSeed)
        {
            System.Random rng = ctx.Rng;
            float winW = layout.WindowW * w;
            float winH = layout.WindowH * totalH;
            // janelas do térreo: grade 3D e/ou soleira
            foreach (float fx in layout.WindowX)
            {
                float x = (fx - 0.5f) * w;
                float y = layout.WindowY * totalH;
                if (layout.HasGrade || rng.NextDouble() < 0.30)
                    AddGrade3D(ctx, origin, faceR, forward, x, y,
                               front + 0.14f, winW, winH);
                else
                    Box(ctx.B.Concrete, origin, faceR, forward, x,
                        y - winH * 0.5f - 0.05f, front + 0.10f,
                        winW + 0.26f, 0.09f, 0.26f,
                        new Color(0.89f, 0.87f, 0.82f));
                // vaso de flor na soleira de algumas
                if (rng.NextDouble() < 0.28)
                {
                    Vector3 pot = P(origin, faceR, forward,
                                    x + winW * 0.28f,
                                    y - winH * 0.5f + 0.02f,
                                    front + 0.18f);
                    ctx.B.Plain.AddCylinder(pot, 0.11f, 0.20f, 7,
                        new Color(0.66f, 0.36f, 0.22f), 0.14f);
                    ctx.B.Plain.AddSphereScaled(
                        pot + Vector3.up * 0.30f,
                        new Vector3(0.17f, 0.13f, 0.17f), 6, 4,
                        Color.Lerp(LeafB, LeafSun,
                                   (float)rng.NextDouble()));
                }
            }
            // janelas do andar de cima (2 andares)
            if (twoFloors)
                foreach (float fx in layout.UpperWindowX)
                {
                    float x = (fx - 0.5f) * w;
                    float y = layout.UpperWindowY * totalH;
                    Box(ctx.B.Concrete, origin, faceR, forward, x,
                        y - winH * 0.5f - 0.05f, front + 0.10f,
                        winW + 0.26f, 0.09f, 0.26f,
                        new Color(0.89f, 0.87f, 0.82f));
                    if (rng.NextDouble() < 0.25)
                        AddGrade3D(ctx, origin, faceR, forward, x, y,
                                   front + 0.14f, winW, winH);
                }

            float doorX = (layout.DoorX - 0.5f) * w;
            // degrau + tapete da porta
            Box(ctx.B.Concrete, origin, faceR, forward, doorX,
                groundY + 0.05f, front + 0.42f, 1.55f, 0.13f, 0.85f,
                new Color(0.84f, 0.82f, 0.78f));
            Box(ctx.B.Plain, origin, faceR, forward, doorX,
                groundY + 0.13f, front + 0.42f, 0.95f, 0.03f, 0.55f,
                trim * 0.85f);
            // luminária de parede ao lado da porta
            if (rng.NextDouble() < 0.65)
            {
                float lx = doorX + (layout.DoorX > 0.5f ? -0.85f : 0.85f);
                Box(ctx.B.Plain, origin, faceR, forward, lx,
                    groundY + 2.35f, front + 0.12f, 0.10f, 0.10f,
                    0.22f, new Color(0.22f, 0.22f, 0.24f));
                Box(ctx.B.Emissive, origin, faceR, forward, lx,
                    groundY + 2.22f, front + 0.20f, 0.17f, 0.20f,
                    0.17f, LampGlow);
            }
            // vaso grande ao lado da porta
            if (rng.NextDouble() < 0.5)
            {
                float vx = doorX + (layout.DoorX > 0.5f ? 0.95f : -0.95f);
                Vector3 pot = P(origin, faceR, forward, vx, groundY,
                                front + 0.38f);
                ctx.B.Plain.AddCylinder(pot, 0.20f, 0.42f, 8,
                    new Color(0.62f, 0.34f, 0.20f), 0.26f);
                ctx.B.Plain.AddSphereScaled(pot + Vector3.up * 0.72f,
                    new Vector3(0.34f, 0.42f, 0.34f), 7, 5,
                    Color.Lerp(LeafA, LeafSun,
                               (float)rng.NextDouble()));
            }
            // pilastras de canto / moldura do topo (identidade)
            if (rng.NextDouble() < 0.55)
                for (int s = -1; s <= 1; s += 2)
                    Box(ctx.B.Plaster, origin, faceR, forward,
                        s * (w * 0.5f - 0.17f), totalH * 0.5f,
                        front + 0.05f, 0.34f, totalH, 0.12f, trim);
            if (rng.NextDouble() < 0.5)
                Box(ctx.B.Plaster, origin, faceR, forward, 0f,
                    totalH - 0.16f, front + 0.06f, w + 0.06f, 0.30f,
                    0.12f, trim);
            // basculante pequeno (banheiro/cozinha) em posição única
            if (rng.NextDouble() < 0.45)
            {
                float bx = (float)(rng.NextDouble() - 0.5) * w * 0.8f;
                if (Mathf.Abs(bx - doorX) > 1.2f)
                {
                    Vector3 wp = P(origin, faceR, forward, bx, 0f,
                                   front + 0.03f);
                    AddWindowOnWall(ctx, wp, faceR, forward,
                                    origin.y + totalH - 0.75f,
                                    0.70f, 0.52f, houseSeed + 99);
                }
            }
            // varanda sobre a porta (quintal fundo)
            if (!twoFloors && yardDepth > 2.05f &&
                rng.NextDouble() < 0.42)
            {
                float porchW = 3.1f + (float)rng.NextDouble() * 1.2f;
                Box(ctx.B.Concrete, origin, faceR, forward, doorX,
                    groundY + 0.10f, front + 1.0f, porchW, 0.20f, 2.0f,
                    new Color(0.86f, 0.80f, 0.72f));
                Box(ctx.B.Roof, origin, faceR, forward, doorX,
                    groundY + 2.82f, front + 1.0f, porchW + 0.5f,
                    0.16f, 2.4f, RoofTints[rng.Next(RoofTints.Length)]);
                for (int s = -1; s <= 1; s += 2)
                    ctx.B.Plaster.AddCylinder(
                        P(origin, faceR, forward,
                          doorX + s * porchW * 0.46f, groundY + 0.2f,
                          front + 1.85f),
                        0.11f, 2.52f, 8, FrameWhite);
            }
            // sacada do andar de cima
            if (twoFloors && rng.NextDouble() < 0.45)
            {
                float balcW = w * (0.55f +
                    (float)rng.NextDouble() * 0.25f);
                float balcY = layout.UpperWindowY * totalH -
                              winH * 0.5f - 0.18f;
                Box(ctx.B.Concrete, origin, faceR, forward, 0f,
                    balcY, front + 0.55f, balcW, 0.14f, 1.1f,
                    new Color(0.88f, 0.86f, 0.82f));
                int rails = Mathf.RoundToInt(balcW / 0.45f);
                for (int i = 0; i <= rails; i++)
                {
                    float x = -balcW * 0.5f + i * (balcW / rails);
                    Box(ctx.B.Plain, origin, faceR, forward, x,
                        balcY + 0.50f, front + 1.05f, 0.045f, 0.9f,
                        0.045f, new Color(0.25f, 0.25f, 0.27f));
                }
                Box(ctx.B.Plain, origin, faceR, forward, 0f,
                    balcY + 0.97f, front + 1.05f, balcW, 0.06f,
                    0.06f, new Color(0.25f, 0.25f, 0.27f));
                // roupa/vaso na sacada
                if (rng.NextDouble() < 0.5)
                    Box(ctx.B.Plain, origin, faceR, forward,
                        balcW * 0.28f, balcY + 0.72f, front + 1.08f,
                        0.85f, 0.55f, 0.03f,
                        SignColors[rng.Next(SignColors.Length)]);
            }
        }

        /// <summary>Camada 3D do comercio sobre a vitrine do atlas:
        /// marquise OU toldo (nunca os dois empilhados), placa
        /// perpendicular em parte das lojas, engradado, cavalete,
        /// freezer externo. 21/12 (Mutuipe casa por casa): antes
        /// toda loja tinha marquise+toldo+azulejo na mesma altura
        /// e a faixa de azulejo (2,62-3,57 m) cobria o nome da
        /// placa do atlas (nome a ~2,53-2,98 m no terreo de
        /// 3,35 m); o vidro do andar de cima tambem cobria as
        /// janelas desenhadas atras dele. Agora a cobertura fica
        /// abaixo da placa, cada loja sorteia cobertura/cor/estilo
        /// proprios e o vidro so existe onde nao ha janela.</summary>
        private static void AddCommercialDetails(
            Ctx ctx, Vector3 origin, Vector3 faceR, Vector3 forward,
            float w, float front, float groundY, float totalH,
            int variant, Color sign, int houseSeed)
        {
            System.Random rng = ctx.Rng;
            // Clima da foto do Joao (centro comercial brasileiro,
            // modelagem propria, sem copiar fachada/marca): comercio
            // colorido com toldo, predio de dois andares com vidro,
            // fiacao cruzando a rua, ceu azul de meio-dia.
            Color tileTint = SignColors[houseSeed % SignColors.Length] *
                             1.15f;
            Color accentShop =
                SignColors[(houseSeed / 7) % SignColors.Length];
            Color coverColor = rng.NextDouble() < 0.5 ? sign : accentShop;

            // Pilastras de azulejo nas laterais da vitrine, so ate
            // abaixo da placa (2,10 m); a faixa horizontal que
            // cobria o nome da loja saiu.
            for (int s = -1; s <= 1; s += 2)
                FacadeQuad(ctx, origin, faceR, forward,
                           s * (w * 0.5f - 0.34f), groundY,
                           front + 0.06f, 0.68f, 2.10f,
                           FacadeAtlas.UvPlainBand(1, 0.37f, 0.60f),
                           tileTint);
            // Pilares da frente ate a cobertura (antes iam a 3,0 m
            // e tampavam os cantos da placa).
            for (int s = -1; s <= 1; s += 2)
                Box(ctx.B.Plaster, origin, faceR, forward,
                    s * w * 0.46f, groundY + 1.05f, front + 0.10f,
                    0.32f, 2.10f, 0.32f, FrameWhite);

            // Cobertura da calcada: marquise, toldo ou nenhuma.
            double coverRoll = rng.NextDouble();
            if (coverRoll < 0.50)
            {
                // Marquise colorida abaixo da placa + testeira.
                float depthM = 1.9f + (float)rng.NextDouble() * 0.4f;
                Box(ctx.B.Plain, origin, faceR, forward, 0f,
                    groundY + 2.24f, front + depthM * 0.5f,
                    w + 0.4f, 0.18f, depthM, coverColor);
                Box(ctx.B.Plain, origin, faceR, forward, 0f,
                    groundY + 2.20f, front + depthM - 0.05f,
                    w + 0.4f, 0.36f, 0.10f, coverColor * 1.08f);
                // Testeira de azulejo colorido em parte das lojas.
                if (rng.NextDouble() < 0.40)
                    FacadeQuad(ctx, origin, faceR, forward, 0f,
                               groundY + 2.02f, front + depthM + 0.01f,
                               w + 0.4f, 0.36f,
                               FacadeAtlas.UvPlainBand(1, 0.37f, 0.60f),
                               tileTint);
                // Tirantes diagonais da fachada a ponta da marquise.
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 rodA = P(origin, faceR, forward,
                                     s * w * 0.42f, groundY + 3.05f,
                                     front + 0.08f);
                    Vector3 rodB = P(origin, faceR, forward,
                                     s * w * 0.42f, groundY + 2.30f,
                                     front + depthM - 0.15f);
                    ctx.B.Plain.AddBeam(rodA, rodB, 0.022f,
                        new Color(0.25f, 0.25f, 0.27f), 4);
                }
            }
            else if (coverRoll < 0.90)
            {
                // Toldo inclinado: listrado, liso ou listrado
                // invertido; largura cheia ou parcial sobre a porta.
                int style = rng.Next(3);
                bool partial = rng.NextDouble() < 0.30;
                float awnW = partial ? w * 0.58f : w * 0.96f;
                float awnCx = partial
                    ? (FacadeAtlas.CommercialDoorX(variant) > 0.5f
                        ? 1f : -1f) * w * 0.19f
                    : 0f;
                float proj = 1.65f + (float)rng.NextDouble() * 0.4f;
                int stripes = Mathf.Max(5,
                    Mathf.RoundToInt(awnW / 0.65f) | 1);
                for (int i = 0; i < stripes; i++)
                {
                    float x0 = awnCx - awnW * 0.5f +
                               i * (awnW / stripes);
                    float x1 = x0 + awnW / stripes;
                    Vector3 a = P(origin, faceR, forward, x0,
                                  groundY + 2.38f, front + 0.16f);
                    Vector3 b = P(origin, faceR, forward, x1,
                                  groundY + 2.38f, front + 0.16f);
                    Vector3 c = P(origin, faceR, forward, x1,
                                  groundY + 2.14f, front + proj);
                    Vector3 d = P(origin, faceR, forward, x0,
                                  groundY + 2.14f, front + proj);
                    Color stripe;
                    if (style == 1)
                        stripe = coverColor;
                    else if (style == 2)
                        stripe = i % 2 == 0
                            ? new Color(0.96f, 0.94f, 0.90f) : sign;
                    else
                        stripe = i % 2 == 0 ? coverColor
                            : new Color(0.96f, 0.94f, 0.90f);
                    ctx.B.Plain.AddQuad(a, b, c, d, stripe,
                        (forward + Vector3.up).normalized);
                    // Babado frontal (base a 1,96 m: passa a cabeca).
                    Vector3 d2 = d - Vector3.up * 0.18f;
                    Vector3 c2 = c - Vector3.up * 0.18f;
                    ctx.B.Plain.AddQuad(d, c, c2, d2, stripe * 0.92f,
                                        forward);
                }
            }
            // (10% sem cobertura: placa e vitrine no sol, como
            // acontece em rua comercial de verdade.)

            // Vidro espelhado do andar de cima, so nos predios
            // mistos sem janela desenhada (mesma regra do AddHouse:
            // houseSeed % 100 < 55). Tom varia por loja.
            if (totalH > 5.2f && houseSeed % 100 < 55)
            {
                float glassY = groundY + 4.60f;
                Color glassTint = (houseSeed / 100) % 3 == 0
                    ? new Color(0.50f, 0.72f, 0.88f)
                    : (houseSeed / 100) % 3 == 1
                        ? new Color(0.42f, 0.74f, 0.70f)
                        : new Color(0.58f, 0.66f, 0.80f);
                Box(ctx.B.Glass, origin, faceR, forward, 0f, glassY,
                    front + 0.10f, w * 0.94f, 1.90f, 0.10f, glassTint);
                int mullions = Mathf.Max(3, Mathf.RoundToInt(w / 1.5f));
                for (int i = 0; i <= mullions; i++)
                {
                    float mx = -w * 0.47f + i * (w * 0.94f / mullions);
                    Box(ctx.B.Plain, origin, faceR, forward, mx, glassY,
                        front + 0.17f, 0.07f, 1.90f, 0.06f,
                        new Color(0.78f, 0.80f, 0.82f));
                }
                for (int rail = -1; rail <= 1; rail++)
                    Box(ctx.B.Plain, origin, faceR, forward, 0f,
                        glassY + rail * 0.95f, front + 0.17f,
                        w * 0.94f, 0.08f, 0.06f,
                        new Color(0.78f, 0.80f, 0.82f));
            }

            // Ar-condicionado split na fachada de parte das lojas.
            if (rng.NextDouble() < 0.35)
            {
                float acX = (FacadeAtlas.CommercialDoorX(variant) > 0.5f
                    ? -1f : 1f) * w * 0.36f;
                Box(ctx.B.Plain, origin, faceR, forward, acX,
                    groundY + 1.92f, front + 0.28f, 0.82f, 0.56f,
                    0.26f, new Color(0.90f, 0.90f, 0.88f));
                Box(ctx.B.Plain, origin, faceR, forward, acX,
                    groundY + 1.92f, front + 0.42f, 0.70f, 0.44f,
                    0.03f, new Color(0.42f, 0.44f, 0.46f));
            }

            // Placa perpendicular (bandeira) em 65% das lojas,
            // legivel dos dois lados, altura variando por loja.
            if (rng.NextDouble() < 0.65)
            {
                float signX = (FacadeAtlas.CommercialDoorX(variant) > 0.5f
                    ? 1f : -1f) * w * 0.44f;
                float signY = groundY + 2.48f +
                              (float)rng.NextDouble() * 0.22f;
                Box(ctx.B.Plain, origin, faceR, forward, signX,
                    signY, front + 0.78f, 0.09f, 0.74f, 1.38f,
                    accentShop);
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 normal = faceR * s;
                    Vector3 signOrigin = P(origin, faceR, forward, signX,
                                           signY - 0.31f, front + 0.78f);
                    FacadeQuad(ctx, signOrigin, FaceRight(normal), normal,
                               0f, 0f, 0.06f, 1.30f, 0.62f,
                               FacadeAtlas.UvSignBand(variant),
                               Color.white);
                }
            }
            // Calcada da loja, tom variando por loja.
            Color shopWalk = (houseSeed / 1000) % 3 == 0
                ? new Color(0.86f, 0.84f, 0.80f)
                : (houseSeed / 1000) % 3 == 1
                    ? new Color(0.80f, 0.74f, 0.66f)
                    : Color.Lerp(new Color(0.88f, 0.86f, 0.82f),
                                 tileTint, 0.22f);
            Box(ctx.B.Concrete, origin, faceR, forward, 0f,
                groundY + 0.05f, front + 1.1f, w + 0.6f, 0.12f, 2.2f,
                shopWalk);
            // Engradado de garrafas + caixas na porta
            if (rng.NextDouble() < 0.62)
            {
                float cx = (float)(rng.NextDouble() - 0.5) * w * 0.7f;
                Vector3 cratePos = P(origin, faceR, forward, cx,
                                     groundY, front + 1.35f);
                ctx.Result.SidewalkObstacles.Add(new Vector4(
                    cratePos.x, cratePos.z, 0.55f, 0f));
                for (int stack = 0; stack < 2; stack++)
                {
                    Box(ctx.B.Plain, origin, faceR, forward, cx,
                        groundY + 0.20f + stack * 0.40f, front + 1.35f,
                        0.78f, 0.36f, 0.58f,
                        SignColors[rng.Next(SignColors.Length)] *
                            0.9f);
                    for (int bt = 0; bt < 4; bt++)
                        ctx.B.Plain.AddCylinder(
                            P(origin, faceR, forward,
                              cx - 0.27f + bt * 0.18f,
                              groundY + 0.38f + stack * 0.40f,
                              front + 1.35f),
                            0.045f, 0.16f, 6,
                            new Color(0.30f, 0.18f, 0.08f));
                }
            }
            // Cavalete de preco na calcada
            if (rng.NextDouble() < 0.5)
            {
                float cx = (FacadeAtlas.CommercialDoorX(variant) > 0.5f
                    ? -1f : 1f) * w * 0.34f;
                Vector3 signPos = P(origin, faceR, forward, cx,
                                    groundY, front + 1.90f);
                ctx.Result.SidewalkObstacles.Add(new Vector4(
                    signPos.x, signPos.z, 0.45f, 0f));
                Vector3 top = P(origin, faceR, forward, cx,
                                groundY + 0.95f, front + 1.75f);
                Vector3 bl = P(origin, faceR, forward, cx - 0.34f,
                               groundY + 0.02f, front + 2.05f);
                Vector3 br = P(origin, faceR, forward, cx + 0.34f,
                               groundY + 0.02f, front + 2.05f);
                Vector3 tl = top - faceR * 0.34f;
                Vector3 tr = top + faceR * 0.34f;
                ctx.B.Plain.AddQuad(bl, br, tr, tl,
                    new Color(0.96f, 0.94f, 0.88f), forward);
                ctx.B.Plain.AddQuad(
                    bl + Vector3.up * 0.55f, br + Vector3.up * 0.55f,
                    br + Vector3.up * 0.72f, bl + Vector3.up * 0.72f,
                    accentShop, forward);
            }
            // Freezer externo ao lado da porta
            if (rng.NextDouble() < 0.42)
            {
                float fx = (FacadeAtlas.CommercialDoorX(variant) > 0.5f
                    ? -1f : 1f) * w * 0.40f;
                Vector3 freezerPos = P(origin, faceR, forward, fx,
                                       groundY, front + 0.75f);
                ctx.Result.SidewalkObstacles.Add(new Vector4(
                    freezerPos.x, freezerPos.z, 0.75f, 0f));
                Box(ctx.B.Plain, origin, faceR, forward, fx,
                    groundY + 0.48f, front + 0.75f, 1.25f, 0.92f,
                    0.75f, new Color(0.92f, 0.93f, 0.95f));
                Box(ctx.B.Glass, origin, faceR, forward, fx,
                    groundY + 0.96f, front + 0.75f, 1.10f, 0.06f,
                    0.60f, DarkGlass);
            }
        }

        /// <summary>Telhado de duas águas com beiral, cumeeira, calha e
        /// descida (cano) — telha cerâmica texturizada.</summary>
        private static void AddGableRoof(Ctx ctx, Vector3 origin, Vector3 right,
                                         Vector3 forward, float w, float depth,
                                         float wallTopY, float roofH,
                                         Color roofTint, Color wall)
        {
            MeshBuilder roofB = UseVariant(origin) ? ctx.B.Roof2
                                                   : ctx.B.Roof;
            MeshBuilder wallB = UseVariant(origin + Vector3.right * 13f)
                ? ctx.B.Plaster2 : ctx.B.Plaster;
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
            // águas com gradiente: escuro no beiral, claro na
            // cumeeira (sujeira/sombra onde a água escorre)
            float uvOff = (origin.x * 0.37f + origin.z * 0.53f);
            roofB.AddQuadShaded(f0, f1, r1, r0,
                roofTint * 0.78f, roofTint * 0.78f,
                roofTint * 1.05f, roofTint * 1.05f,
                nFront, nFront, nFront, nFront,
                new Vector2(-hw + uvOff, uvOff) * 0.42f,
                new Vector2(hw + uvOff, uvOff) * 0.42f,
                new Vector2(hw, hd + roofH) * 0.42f,
                new Vector2(-hw, hd + roofH) * 0.42f);
            roofB.AddQuadShaded(b0, b1, r0, r1,
                roofTint * 0.72f, roofTint * 0.72f,
                roofTint * 0.98f, roofTint * 0.98f,
                nBack, nBack, nBack, nBack,
                new Vector2(hw, 0f) * 0.42f,
                new Vector2(-hw, 0f) * 0.42f,
                new Vector2(-hw, hd + roofH) * 0.42f,
                new Vector2(hw, hd + roofH) * 0.42f);
            // forro do beiral (embaixo) + testeira frontal
            Color forro = new Color(0.82f, 0.78f, 0.70f);
            ctx.B.Plain.AddQuad(
                P(origin, right, forward, -hw, eaveY - 0.04f, hd),
                P(origin, right, forward, hw, eaveY - 0.04f, hd),
                P(origin, right, forward, hw, eaveY - 0.04f,
                  depth * 0.5f),
                P(origin, right, forward, -hw, eaveY - 0.04f,
                  depth * 0.5f), forro * 0.82f, Vector3.down);
            Box(ctx.B.Plain, origin, right, forward, 0f, eaveY - 0.10f,
                hd - 0.03f, w + ov * 2f, 0.20f, 0.07f,
                new Color(0.90f, 0.87f, 0.80f));
            // Testeiras (triângulos das empenas)
            float gw = w * 0.5f, gd = depth * 0.5f;
            wallB.AddTriangle(
                P(origin, right, forward, gw, wallTopY, gd),
                P(origin, right, forward, gw, wallTopY, -gd),
                P(origin, right, forward, gw, ridgeY - 0.05f, 0f),
                wall, right);
            wallB.AddTriangle(
                P(origin, right, forward, -gw, wallTopY, -gd),
                P(origin, right, forward, -gw, wallTopY, gd),
                P(origin, right, forward, -gw, ridgeY - 0.05f, 0f),
                wall * 0.94f, -right);
            // Cumeeira (telha de cumeeira)
            roofB.AddBeam(r0, r1, 0.11f, roofTint * 0.88f, 6);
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
                ctx.B.Plain.AddCylinder(basePos, 0.72f, 0.9f, 12, tank);
                // nervuras horizontais + tampa + cano de descida
                for (int rib = 1; rib <= 2; rib++)
                    ctx.B.Plain.AddCylinder(
                        basePos + Vector3.up * (rib * 0.30f), 0.75f,
                        0.07f, 12, tank * 0.88f);
                ctx.B.Plain.AddCylinder(basePos + Vector3.up * 0.9f, 0.78f,
                                        0.10f, 12, tank * 0.85f);
                Vector3 pipeTop = basePos + right * 0.72f +
                                  Vector3.up * 0.25f;
                ctx.B.Plain.AddBeam(pipeTop,
                    pipeTop + Vector3.down * 1.1f, 0.035f,
                    new Color(0.85f, 0.85f, 0.84f), 5);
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
                ctx.B.Plain.AddDisc(dishCenter, right, dishForward, 0.62f, 14,
                                    new Color(0.88f, 0.88f, 0.90f));
                // braço do LNB até o foco da parabólica
                Vector3 lnb = dishCenter + dishForward * 0.55f;
                ctx.B.Plain.AddBeam(dishCenter, lnb, 0.025f,
                    new Color(0.45f, 0.46f, 0.48f), 4);
                Box(ctx.B.Plain, lnb, right, forward, 0f, 0f, 0f,
                    0.12f, 0.12f, 0.22f,
                    new Color(0.85f, 0.85f, 0.87f));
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
                // ventoinha + pingos de ferrugem embaixo do split
                ctx.B.Plain.AddDisc(
                    P(origin, right, forward, x, topY - 0.75f,
                      depth * 0.5f + 0.43f),
                    right, Vector3.up, 0.19f, 12,
                    new Color(0.28f, 0.29f, 0.31f));
                Box(ctx.B.Plain, origin, right, forward, x,
                    topY - 1.25f, depth * 0.5f + 0.05f, 0.30f, 0.42f,
                    0.03f, new Color(0.55f, 0.42f, 0.30f));
            }
        }

        /// <summary>Muro da frente com chapim e portão vazado.</summary>
        private static void AddFrontWallAndGate(Ctx ctx, Vector3 origin,
                                                Vector3 right, Vector3 forward,
                                                float w, float front,
                                                float groundY, Color wall,
                                                float centerToRoadCenter,
                                                float halfRoad)
        {
            System.Random rng = ctx.Rng;
            if (rng.NextDouble() < 0.12) return; // casa sem muro
            // Muro na linha da calcada (1,85 m da borda da rua), nunca
            // dentro da rua/calcada — na v0.4 ele invadia a via.
            float maxLotFront = centerToRoadCenter - halfRoad - 1.85f;
            float lotFront = Mathf.Min(
                front + 2.4f + (float)rng.NextDouble() * 1.4f, maxLotFront);
            if (lotFront < front + 0.65f) return; // sem quintal p/ muro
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
            // Portão único por casa: vazado ou chapa fechada, cor
            // própria (preto/branco/verde/azul/ferrugem)
            Color[] gateColors =
            {
                new Color(0.20f, 0.21f, 0.23f),
                new Color(0.90f, 0.89f, 0.86f),
                new Color(0.14f, 0.42f, 0.30f),
                new Color(0.14f, 0.34f, 0.66f),
                new Color(0.52f, 0.32f, 0.20f),
            };
            Color gateColor = gateColors[rng.Next(gateColors.Length)];
            float gateH = wallH + 0.25f;
            Box(ctx.B.Plain, origin, right, forward, gateX,
                groundY + gateH - 0.05f, lotFront, gateW, 0.09f, 0.06f,
                gateColor);
            Box(ctx.B.Plain, origin, right, forward, gateX,
                groundY + 0.18f, lotFront, gateW, 0.09f, 0.06f, gateColor);
            Box(ctx.B.Plain, origin, right, forward, gateX,
                groundY + gateH * 0.52f, lotFront, gateW, 0.07f, 0.05f,
                gateColor);
            if (rng.NextDouble() < 0.38)
            {
                // chapa fechada ondulada
                Box(ctx.B.Plain, origin, right, forward, gateX,
                    groundY + gateH * 0.5f, lotFront, gateW, gateH,
                    0.05f, gateColor * 0.94f);
                for (int rib = 0; rib < 7; rib++)
                    Box(ctx.B.Plain, origin, right, forward,
                        gateX - gateW * 0.42f + rib * gateW * 0.14f,
                        groundY + gateH * 0.5f, lotFront + 0.04f,
                        0.07f, gateH * 0.96f, 0.04f, gateColor * 1.08f);
            }
            else
            {
                int bars = 9;
                for (int i = 0; i < bars; i++)
                {
                    float x = gateX - gateW * 0.5f +
                              (i + 0.5f) * (gateW / bars);
                    Box(ctx.B.Plain, origin, right, forward, x,
                        groundY + gateH * 0.5f, lotFront, 0.045f,
                        gateH, 0.045f, gateColor);
                }
                // diagonal de contraventamento
                Vector3 d0 = P(origin, right, forward,
                               gateX - gateW * 0.48f, groundY + 0.22f,
                               lotFront);
                Vector3 d1 = P(origin, right, forward,
                               gateX + gateW * 0.48f,
                               groundY + gateH - 0.12f, lotFront);
                ctx.B.Wire.AddBeam(d0, d1, 0.028f, gateColor, 4);
            }
            // plaquinha no portão (cão/correio) em algumas casas
            if (rng.NextDouble() < 0.4)
                Box(ctx.B.Plain, origin, right, forward,
                    gateX + gateW * 0.30f, groundY + 1.35f,
                    lotFront + 0.06f, 0.44f, 0.30f, 0.03f,
                    rng.NextDouble() < 0.5
                        ? new Color(0.96f, 0.80f, 0.16f)
                        : new Color(0.94f, 0.93f, 0.90f));
            // cerca elétrica sobre o muro (hastes + 3 fios)
            if (rng.NextDouble() < 0.42)
            {
                for (int seg = 0; seg < 2; seg++)
                {
                    float sx0 = seg == 0 ? leftEdge
                        : gateX + gateW * 0.5f;
                    float sx1 = seg == 0 ? gateX - gateW * 0.5f
                        : rightEdge;
                    if (sx1 - sx0 < 0.6f) continue;
                    for (float fx = sx0; fx <= sx1; fx += 1.6f)
                    {
                        Vector3 hb = P(origin, right, forward, fx,
                                       groundY + wallH + 0.08f,
                                       lotFront);
                        ctx.B.Wire.AddBeam(hb,
                            hb + Vector3.up * 0.42f + forward * 0.16f,
                            0.016f, new Color(0.30f, 0.30f, 0.32f), 4);
                    }
                    for (int wire = 0; wire < 3; wire++)
                    {
                        float wy = groundY + wallH + 0.20f +
                                   wire * 0.13f;
                        float wz = lotFront + 0.05f + wire * 0.05f;
                        ctx.B.Wire.AddBeam(
                            P(origin, right, forward, sx0, wy, wz),
                            P(origin, right, forward, sx1, wy, wz),
                            0.008f, WireColor, 3);
                    }
                }
            }
            // Caixa de medidor/correio no muro
            Box(ctx.B.Plain, origin, right, forward,
                gateX - gateW * 0.5f - 0.55f, groundY + 1.25f,
                lotFront + 0.14f, 0.42f, 0.55f, 0.16f,
                new Color(0.88f, 0.87f, 0.84f));
            // Pilares do portão com luminária
            for (int s = -1; s <= 1; s += 2)
            {
                float x = gateX + s * (gateW * 0.5f + 0.14f);
                Box(ctx.B.Plaster, origin, right, forward, x,
                    groundY + (wallH + 0.45f) * 0.5f, lotFront, 0.30f,
                    wallH + 0.45f, 0.30f, muro);
                Box(ctx.B.Concrete, origin, right, forward, x,
                    groundY + wallH + 0.48f, lotFront, 0.42f, 0.10f,
                    0.42f, chapim);
                Box(ctx.B.Emissive, origin, right, forward, x,
                    groundY + wallH + 0.64f, lotFront, 0.20f, 0.20f, 0.20f,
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
            // face viva do atlas (umidade, barrado, grafite) (v0.7)
            Vector3 faceR = FaceRight(forward);
            float sign = Vector3.Dot(faceR, right) > 0f ? 1f : -1f;
            PlainWallQuad(ctx, origin, faceR, forward, cx * sign,
                          groundY - 0.28f, z + 0.09f, len,
                          wallH + 0.28f, muro,
                          Math.Abs(HashOf(origin)) + (int)(cx * 10f),
                          0f, 0.62f);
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
            if (kind == "park" || kind == "garden" ||
                kind == "swimming_pool")
                return PoiType.Park;
            if (kind == "library" || kind == "fire_station")
                return PoiType.TownHall; // predio publico, nao loja
            if (kind == "supermarket" || kind == "convenience" ||
                kind == "shop" || name.Contains("loja") ||
                name.Contains("comercial"))
                return PoiType.Commerce;
            return PoiType.Generic;
        }

        /// <summary>Nome que o jogador ve (23/12): escola, igreja,
        /// praca, hospital, mercado municipal e predio publico
        /// mantem o nome real (como rua); comercio privado
        /// (farmacia, posto, banco, hotel, restaurante, loja)
        /// ganha nome generico inventado — nome/logo real de
        /// comercio nao entra no jogo publicado, pelo risco de
        /// derrubar o lancamento do Joao. A classificacao continua
        /// usando o nome/kind do OSM; so a exibicao muda, no
        /// letreiro, no HUD, no celular e nas paradas de onibus.</summary>
        private static string PoiDisplayName(OsmPoi poi, PoiType type,
                                             Vector3 pos)
        {
            int h = Math.Abs(HashOf(pos));
            switch (type)
            {
                case PoiType.Pharmacy:
                    return new[] { "Farmácia Vida Nova",
                        "Farmácia do Vale", "Drogaria Central" }[h % 3];
                case PoiType.Restaurant:
                    return new[] { "Restaurante Sabor do Vale",
                        "Lanchonete da Praça",
                        "Cantina Boa Mesa" }[h % 3];
                case PoiType.Fuel:
                    return new[] { "Posto do Vale",
                        "Posto Estrada Real",
                        "Auto Posto Central" }[h % 3];
                case PoiType.Bank:
                    return new[] { "Banco do Vale",
                        "Agência Central" }[h % 2];
                case PoiType.Hotel:
                    return new[] { "Hotel do Vale",
                        "Pousada Boa Vista" }[h % 2];
                case PoiType.Commerce:
                    return new[] { "Loja do Vale",
                        "Comercial Central",
                        "Armazém Boa Praça" }[h % 3];
                case PoiType.Generic:
                    return "Ponto de referência";
                default:
                    return poi.name;
            }
        }

        private static IEnumerator BuildPoisSteps(Ctx ctx)
        {
            if (ctx.Data.pois == null) yield break;
            // 23/12: POI colado nao nasce dentro do vizinho
            // (ex.: fonte a 12 m da praca em Amargosa). Guarda o centro do que ja foi
            // construido; o POI pulado continua no mapa/HUD.
            var placedPoi = new List<Vector3>();
            int poiIndex = 0;
            foreach (OsmPoi poi in ctx.Data.pois)
            {
                // Um POI por passo: acesso + frente varrem todos os
                // pontos das ruas dirigiveis, e o predio/letreiro
                // vem junto. Mesma ordem, mesmo resultado.
                if (++poiIndex > 1) yield return null;
                Vector3 pos = GeoMath.ToLocal(poi.lat, poi.lon, 0f);
                Vector3 groundPos = OnGround(pos, 0f);
                PoiType type = ClassifyPoi(poi);
                string displayName = PoiDisplayName(poi, type, pos);
                ctx.Result.Pois.Add(new PoiInfo
                {
                    Name = displayName, Kind = poi.kind,
                    Position = groundPos
                });
                bool open = type == PoiType.Square ||
                            type == PoiType.Park ||
                            type == PoiType.Pitch;
                bool crowded = false;
                foreach (Vector3 other in placedPoi)
                {
                    float dx = other.x - pos.x, dz = other.z - pos.z;
                    float minDist = open ? 20f : 16f;
                    if (dx * dx + dz * dz < minDist * minDist)
                    { crowded = true; break; }
                }
                if (crowded) continue;
                placedPoi.Add(pos);
                BuildPoiAccess(ctx, pos, type);

                // Frente virada para a rua mais próxima
                Vector3 forward = NearestRoadDirection(ctx, pos);
                Vector3 right = new Vector3(forward.z, 0f, -forward.x);
                Vector3 origin = new Vector3(pos.x, groundPos.y - 0.25f, pos.z);
                // v0.7 colisão dos prédios de POI (praça/parque/
                // quadra/posto ficam abertos de propósito)
                if (type != PoiType.Square && type != PoiType.Park &&
                    type != PoiType.Pitch && type != PoiType.Fuel)
                {
                    float hw = type == PoiType.School ? 10.5f
                        : type == PoiType.Market ? 11f : 7.5f;
                    float hd = type == PoiType.School ? 5f
                        : type == PoiType.Market ? 6.5f : 5f;
                    CollisionWorld.AddBox(origin, right, forward, hw, hd,
                                          origin.y, origin.y + 9f);
                }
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
                // Letreiro: nome real so de lugar publico/escola/
                // praca; comercio com nome generico (ver acima)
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
                CreateSign(ctx, origin, right, forward, displayName,
                           signY, signZ, 11f);
            }
        }

        /// <summary>Acesso do POI ate a rua (23/12): universidade,
        /// estadio e escola de tempo integral ficam a 54-92 m da
        /// via mais proxima nos dados — sem isto o predio flutua
        /// no mato. Faixa de concreto seguindo o relevo, do POI
        /// ate o ponto da rua mais perto; posicao real nao muda.</summary>
        private static void BuildPoiAccess(Ctx ctx, Vector3 pos,
                                           PoiType type)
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
            float dist = Mathf.Sqrt(bestDist);
            if (dist < 18f || dist > 220f) return;
            Vector3 dir = best - pos; dir.y = 0f; dir.Normalize();
            Vector3 side = new Vector3(dir.z, 0f, -dir.x);
            float halfW = type == PoiType.School ||
                          type == PoiType.Market ? 3.0f : 2.2f;
            Color concrete = new Color(0.78f, 0.76f, 0.72f);
            int steps = Mathf.Max(2, Mathf.CeilToInt(dist / 8f));
            for (int i = 0; i < steps; i++)
            {
                Vector3 a = Vector3.Lerp(pos, best, (float)i / steps);
                Vector3 b = Vector3.Lerp(pos, best,
                                         (float)(i + 1) / steps);
                a.y = GroundY(a.x, a.z) + 0.07f;
                b.y = GroundY(b.x, b.z) + 0.07f;
                ctx.B.Concrete.AddQuad(a - side * halfW,
                                       a + side * halfW,
                                       b + side * halfW,
                                       b - side * halfW,
                                       concrete, Vector3.up);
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
            CreateTextLabel(ctx, P(origin, right, forward, 0f, y, z),
                            forward, text, 0.62f, maxWidth, Color.white);
        }

        /// <summary>Texto 3D (TextMesh, fonte builtin, falha segura):
        /// letreiro de POI, nome real de rua, PARE. forward = direcao
        /// para onde o texto "olha" (quem le esta em +forward).</summary>
        private static void CreateTextLabel(Ctx ctx, Vector3 position,
                                            Vector3 forward, string text,
                                            float height, float maxWidth,
                                            Color color)
        {
            if (string.IsNullOrEmpty(text)) return;
            Font font = SignFont;
            if (font == null) return; // sem fonte, fica so a placa colorida
            string label = text.Trim();
            if (label.Length > 42) label = label.Substring(0, 42);

            var go = new GameObject("Letreiro_" + label);
            go.transform.SetParent(ctx.Root, false);
            go.transform.position = position;
            // TextMesh le de frente olhando para -Z do objeto
            go.transform.rotation = Quaternion.LookRotation(-forward,
                                                            Vector3.up);
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.text = label;
            tm.fontSize = 100;
            float estimatedWidth = height * 0.58f * label.Length;
            if (estimatedWidth > maxWidth)
                height *= maxWidth / estimatedWidth;
            tm.characterSize = height / 10f; // fontSize 100 -> altura ~height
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

        /// <summary>
        /// Placas de rua com o nome REAL do OpenStreetMap (v0.5) +
        /// placas de PARE em cruzamentos. Poste e placa vao nas meshes
        /// combinadas; so o texto e TextMesh (2 por placa, costas com
        /// costas, com culling proprio por bounds pequeno).
        /// </summary>
        private static IEnumerator BuildStreetSignsSteps(Ctx ctx)
        {
            int cap = ctx.Limit(52, 104, 156);
            int placed = 0;
            int roadIndex = 0;
            var seen = new HashSet<string>();
            Color boardBlue = new Color(0.08f, 0.32f, 0.72f);
            foreach (RoadPath road in RoadsByCenter(ctx))
            {
                if (++roadIndex % 16 == 0) yield return null;
                if (placed >= cap) break;
                if (string.IsNullOrEmpty(road.Name)) continue;
                string name = road.Name.Trim();
                if (name.Length < 3) continue;
                // ponto da via mais perto do centro (placa onde o
                // jogador realmente passa)
                Vector3 best = road.Points[0];
                float bestDist = float.MaxValue;
                int bestIdx = 0;
                for (int i = 0; i < road.Points.Count; i++)
                {
                    float d = Vector3.Distance(road.Points[i], ctx.Center);
                    if (d < bestDist) { bestDist = d; best = road.Points[i]; bestIdx = i; }
                }
                if (bestDist > 1500f) continue;
                // uma placa por nome a cada ~350 m
                string key = name + "|" +
                    Mathf.RoundToInt(best.x / 350f) + "|" +
                    Mathf.RoundToInt(best.z / 350f);
                if (!seen.Add(key)) continue;

                Vector3 dir = bestIdx + 1 < road.Points.Count
                    ? road.Points[bestIdx + 1] - best
                    : best - road.Points[bestIdx - 1];
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f) continue;
                dir.Normalize();
                Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                float halfRoad = RoadWidth(road.Type) * 0.5f;
                Vector3 poleBase = OnGround(
                    best + side * (halfRoad + 1.35f), -0.15f);
                float poleH = 2.85f;
                ctx.B.Plain.AddCylinder(poleBase, 0.045f, poleH, 7,
                                        PoleColor);
                float boardW = Mathf.Clamp(0.34f * name.Length, 1.7f, 3.4f);
                Vector3 boardCenter = poleBase + Vector3.up * (poleH - 0.28f);
                // placa ao longo da rua (le quem vem nos dois sentidos)
                Box(ctx.B.Plain, boardCenter, dir, side, 0f, 0f, 0f,
                    boardW, 0.44f, 0.05f, boardBlue);
                Box(ctx.B.Plain, boardCenter, dir, side, 0f, 0.20f, 0f,
                    boardW, 0.045f, 0.055f, FrameWhite);
                Box(ctx.B.Plain, boardCenter, dir, side, 0f, -0.20f, 0f,
                    boardW, 0.045f, 0.055f, FrameWhite);
                CreateTextLabel(ctx, boardCenter + side * 0.045f, side,
                                name, 0.30f, boardW - 0.15f, Color.white);
                CreateTextLabel(ctx, boardCenter - side * 0.045f, -side,
                                name, 0.30f, boardW - 0.15f, Color.white);
                placed++;
            }

            // PARE (octogono vermelho) em cruzamentos perto do centro
            int stopCap = ctx.Limit(18, 30, 46);
            int stops = 0;
            var degree = new Dictionary<long, int>();
            var sample = new Dictionary<long, Vector3>();
            var direction = new Dictionary<long, Vector3>();
            var widths = new Dictionary<long, float>();
            int pareRoadIndex = 0;
            foreach (RoadPath road in ctx.Result.DrivableRoads)
            {
                if (++pareRoadIndex % 32 == 0) yield return null;
                for (int i = 0; i < road.Points.Count; i++)
                {
                    Vector3 p = road.Points[i];
                    long k = NodeKey(p);
                    int deg;
                    degree.TryGetValue(k, out deg);
                    degree[k] = deg + 1;
                    if (!sample.ContainsKey(k))
                    {
                        sample[k] = p;
                        widths[k] = RoadWidth(road.Type);
                        Vector3 d = i + 1 < road.Points.Count
                            ? road.Points[i + 1] - p : p - road.Points[i - 1];
                        d.y = 0f;
                        direction[k] = d.sqrMagnitude > 0.01f
                            ? d.normalized : Vector3.forward;
                    }
                }
            }
            int checkedNodes = 0;
            foreach (KeyValuePair<long, int> pair in degree)
            {
                if (++checkedNodes % 64 == 0) yield return null;
                if (stops >= stopCap) break;
                if (pair.Value < 3) continue;
                Vector3 center = sample[pair.Key];
                if (Vector3.Distance(center, ctx.Center) > 1300f) continue;
                if ((Math.Abs(HashOf(center)) % 3) != 1) continue;
                Vector3 dir = direction[pair.Key];
                Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                Vector3 poleBase = OnGround(
                    center + dir * (widths[pair.Key] * 0.5f + 1.2f) +
                    side * (widths[pair.Key] * 0.5f + 1.35f), -0.15f);
                ctx.B.Plain.AddCylinder(poleBase, 0.04f, 2.6f, 7, PoleColor);
                Vector3 signCenter = poleBase + Vector3.up * 2.35f;
                ctx.B.Plain.AddDisc(signCenter, side, Vector3.up, 0.46f, 8,
                                    FrameWhite);
                ctx.B.Plain.AddDisc(signCenter - dir * 0.02f, side,
                                    Vector3.up, 0.42f, 8,
                                    new Color(0.82f, 0.10f, 0.10f));
                CreateTextLabel(ctx, signCenter - dir * 0.05f, -dir,
                                "PARE", 0.30f, 0.78f, Color.white);
                stops++;
            }
        }

        /// <summary>Placa colorida atrás do letreiro.</summary>
        /// <summary>Frente de POI com parede viva do atlas,
        /// segmentada por andar (barrado só no térreo).</summary>
        private static void PoiFront(Ctx ctx, Vector3 origin,
                                     Vector3 right, Vector3 forward,
                                     float w, float h, float z,
                                     Color tint)
        {
            Vector3 faceR = FaceRight(forward);
            int floors = Mathf.Max(1, Mathf.CeilToInt(h / 3.1f));
            float floorH = h / floors;
            int seed = Math.Abs(HashOf(origin));
            for (int fl = 0; fl < floors; fl++)
                PlainWallQuad(ctx, origin, faceR, forward, 0f,
                              fl * floorH, z, w, floorH, tint,
                              seed + fl * 5, fl == 0 ? 0f : 0.30f, 1f);
        }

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
            PoiFront(ctx, origin, right, forward, 3.4f, 11f, 7.93f,
                     white);
            PoiFront(ctx, origin, right, forward, 9f, 6.2f, 5.53f,
                     white * 0.97f);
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
            PoiFront(ctx, origin, right, forward, 20f, 6.6f, 4.53f,
                     wall);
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
            {
                Box(ctx.B.Plaster, origin, right, forward, s * 8.5f, 0.85f,
                    8.5f, 9f, 1.7f, 0.18f, wall * 0.95f);
                Box(ctx.B.Concrete, origin, right, forward, s * 8.5f, 1.75f,
                    8.5f, 9f, 0.10f, 0.30f, FrameWhite); // chapim
                for (int bar = 0; bar < 12; bar++)
                    Box(ctx.B.Plain, origin, right, forward,
                        s * 8.5f - 4.2f + bar * 0.76f, 2.05f, 8.5f,
                        0.04f, 0.55f, 0.04f, trim);
            }
            // Portao de grade + mastro com bandeira + arvores do patio
            for (int bar = 0; bar < 7; bar++)
                Box(ctx.B.Plain, origin, right, forward,
                    -1.5f + bar * 0.5f, 1.15f, 8.5f, 0.05f, 2.1f, 0.05f,
                    trim);
            Box(ctx.B.Plain, origin, right, forward, 0f, 2.22f, 8.5f,
                3.4f, 0.08f, 0.06f, trim);
            Vector3 flagBase = P(origin, right, forward, -7.5f, 0.25f, 7f);
            ctx.B.Plain.AddBeam(flagBase, flagBase + Vector3.up * 7f,
                                0.045f, PoleColor, 6);
            Vector3 flagTop = flagBase + Vector3.up * 6.9f;
            ctx.B.Plain.AddQuad(flagTop, flagTop + right * 1.9f,
                                flagTop + right * 1.9f - Vector3.up * 1.25f,
                                flagTop - Vector3.up * 1.25f,
                                new Color(0.10f, 0.55f, 0.28f), forward);
            ctx.B.Plain.AddDisc(flagTop + right * 0.95f - Vector3.up * 0.62f,
                                right, Vector3.up, 0.40f, 12,
                                new Color(0.98f, 0.82f, 0.16f));
            AddTree(ctx, P(origin, right, forward, 8f, 0.25f, 7f),
                    ctx.Rng, 1.05f);
            AddTree(ctx, P(origin, right, forward, -11f, 0.25f, 3f),
                    ctx.Rng, 0.95f);
            Vector3 court = P(origin, right, forward, 17f, 0.28f, 2f);
            Box(ctx.B.Concrete, court, right, forward, 0f, 0f, 0f,
                15f, 0.12f, 9f, new Color(0.55f, 0.68f, 0.62f));
            Box(ctx.B.Plain, court, right, forward, 0f, 0.08f, 0f,
                0.12f, 0.03f, 9f, FrameWhite);
            // linhas laterais/fundo + alambrado da quadra
            for (int s = -1; s <= 1; s += 2)
            {
                Box(ctx.B.Plain, court, right, forward, 0f, 0.08f, s * 4.3f,
                    15f, 0.03f, 0.12f, FrameWhite);
                Box(ctx.B.Plain, court, right, forward, s * 7.3f, 0.08f, 0f,
                    0.12f, 0.03f, 9f, FrameWhite);
                for (int post = 0; post < 6; post++)
                {
                    Vector3 postPos = P(court, right, forward,
                                        -7.5f + post * 3f, 0f, s * 4.7f);
                    ctx.B.Plain.AddBeam(postPos,
                                        postPos + Vector3.up * 3.2f,
                                        0.035f, PoleColor, 5);
                }
                Vector3 railA = P(court, right, forward, -7.5f, 3.2f,
                                  s * 4.7f);
                Vector3 railB = P(court, right, forward, 7.5f, 3.2f,
                                  s * 4.7f);
                ctx.B.Wire.AddBeam(railA, railB, 0.02f, WireColor, 4);
            }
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
            PoiFront(ctx, origin, right, forward, 17f, 5.4f, 5.03f,
                     white);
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
            PoiFront(ctx, origin, right, forward, 18f, 6.8f, 3.03f,
                     wall);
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
            // Canteiros gramados com flores ao redor do coreto
            for (int i = 0; i < 6; i++)
            {
                float ang = i * Mathf.PI * 2f / 6f + 0.15f;
                Vector3 bedPos = P(origin, right, forward,
                                   Mathf.Cos(ang) * 6.2f, 0.42f,
                                   Mathf.Sin(ang) * 6.2f);
                ctx.B.Terrain.AddDisc(bedPos, right, forward, 1.9f, 14,
                                      new Color(0.42f, 0.72f, 0.36f));
                for (int flower = 0; flower < 7; flower++)
                {
                    float fa = flower * 2.4f + i;
                    Vector3 fp = bedPos + new Vector3(
                        Mathf.Cos(fa) * 1.15f, 0.16f, Mathf.Sin(fa) * 1.15f);
                    ctx.B.Plain.AddSphere(fp, 0.15f, 6, 4,
                        SignColors[(i + flower) % SignColors.Length]);
                }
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
            PoiFront(ctx, origin, right, forward, 22f, 6.5f, 6.53f,
                     wall);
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
            PoiFront(ctx, origin, right, forward, 15f, 9.5f, 5.03f,
                     wall);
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
            // Vitrine do atlas (mercadoria, cartaz, porta de vidro)
            // + andar de cima liso; nome generico no letreiro.
            {
                Vector3 faceR = FaceRight(forward);
                int variant = Math.Abs(HashOf(origin)) %
                              FacadeAtlas.CommercialCount;
                FacadeQuad(ctx, origin, faceR, forward, 0f, 0f, 4.53f,
                           13f, 3.55f,
                           FacadeAtlas.UvCommercial(variant),
                           Color.white);
                PlainWallQuad(ctx, origin, faceR, forward, 0f, 3.55f,
                              4.53f, 13f, 2.05f, wall,
                              Math.Abs(HashOf(origin)), 0.30f, 1f);
            }
            // Toldo listrado
            for (int i = 0; i < 11; i++)
            {
                float x0 = -6.2f + i * (12.4f / 11f);
                float x1 = x0 + 12.4f / 11f;
                Vector3 a = P(origin, right, forward, x0, 3.45f, 4.6f);
                Vector3 b = P(origin, right, forward, x1, 3.45f, 4.6f);
                Vector3 c = P(origin, right, forward, x1, 2.95f, 6.3f);
                Vector3 d = P(origin, right, forward, x0, 2.95f, 6.3f);
                ctx.B.Plain.AddQuad(a, b, c, d,
                    i % 2 == 0 ? brand
                        : new Color(0.96f, 0.94f, 0.90f),
                    (forward + Vector3.up).normalized);
            }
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

        private static IEnumerator BuildPolesAndWiresSteps(Ctx ctx)
        {
            int cap = ctx.Limit(260, 520, 780);
            int placed = 0;
            int roadIndex = 0;
            foreach (RoadPath road in RoadsByCenter(ctx))
            {
                if (++roadIndex % 4 == 0) yield return null;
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
                    if (distSincePole < 27f) continue;
                    distSincePole = 0f;

                    Vector3 streetPoint = b;
                    if (Vector3.Distance(streetPoint, ctx.Center) > 1800f)
                    {
                        hasPrev = false;
                        continue;
                    }
                    Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                    // poste na calcada, junto ao meio-fio (v0.5; antes
                    // ficava dentro do quintal/muro das casas)
                    Vector3 poleBase = streetPoint +
                                       side * (sideSign * (halfRoad + 1.15f));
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
                        // Ramais cruzando a rua (teia densa da foto:
                        // 3 ramais em alturas/angulos variados para
                        // as lojas do outro lado). 21/12: terminavam
                        // a 5,5 m alem do meio-fio e 5,2-6,3 m de
                        // altura — atras da fachada (que fica a
                        // ~2,5-3,2 m do meio-fio), furando o predio
                        // de dois andares ou flutuando sobre o
                        // telhado da loja terrea. Agora o ramal
                        // chega na linha da fachada, na altura do
                        // padrao de entrada da loja.
                        for (int rw = 0; rw < 3; rw++)
                        {
                            if ((placed + rw) % 2 != 0 && rw > 0)
                                continue;
                            Vector3 across = streetPoint +
                                dir * ((rw - 1) * 7f) -
                                side * (sideSign * (halfRoad + 2.7f));
                            across = OnGround(across,
                                              4.0f + rw * 0.45f);
                            AddWire(ctx,
                                    top - Vector3.up * (1.9f - rw * 0.5f),
                                    across, 0.55f + rw * 0.10f);
                        }
                        // feixe baixo extra ao longo da rua (telefonia)
                        AddWire(ctx, prevTop - Vector3.up * 2.6f,
                                top - Vector3.up * 2.6f, 1.3f);
                    }
                    prevTop = top;
                    prevCrossA = crossA;
                    prevCrossB = crossB;
                    hasPrev = true;
                    placed++;
                    if (placed % 12 == 0) yield return null;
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

        private static IEnumerator BuildVegetationSteps(Ctx ctx)
        {
            System.Random rng = ctx.Rng;
            int treeCap = ctx.Limit(360, 720, 1150);
            int trees = 0;
            int roadIndex = 0;

            // Árvores de rua (calçada) ao longo das vias
            foreach (RoadPath road in RoadsByCenter(ctx))
            {
                if (++roadIndex % 4 == 0) yield return null;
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
                    if (distSince < 27f) continue;
                    distSince = 0f;
                    if (rng.NextDouble() < 0.38) continue;
                    if (Vector3.Distance(b, ctx.Center) > 1600f) continue;
                    Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                    int s = rng.NextDouble() < 0.5 ? -1 : 1;
                    // Canteiro da calcada (antes: dentro do
                    // quintal). 21/12: deslocada 6 m ao longo da
                    // rua — poste e arvore caiam no mesmo ponto de
                    // trecho (ambos a cada ~27 m no fim do trecho)
                    // e a arvore nascia dentro do poste.
                    Vector3 pos = b + dir * 6f +
                        side * (s * (halfRoad + 1.05f));
                    pos = OnGround(pos, -0.1f);
                    if (rng.NextDouble() < 0.14) AddPalm(ctx, pos, rng);
                    // Auditoria 20/12: escala ate 1,4 dava copa de
                    // ~7 m sobre rua de 6 m. Arvore de calcada menor.
                    else AddTree(ctx, pos, rng,
                                 0.8f + (float)rng.NextDouble() * 0.35f);
                    trees++;
                    if (trees % 16 == 0) yield return null;
                }
            }

            // Mata/pasto arborizado fora das ruas (morros inclusive)
            int wildCap = ctx.Limit(250, 620, 1100);
            int wild = 0;
            for (int attempt = 0; attempt < wildCap * 4 && wild < wildCap; attempt++)
            {
                if (attempt > 0 && attempt % 96 == 0) yield return null;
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

            // Arbustos ao longo das ruas (canteiro/quintal da frente),
            // em camadas de 2-3 bolhas menores (v0.5: nada de esfera
            // gigante facetada sozinha no gramado)
            int bushCap = ctx.Limit(240, 560, 920);
            int bushes = 0;
            int bushRoadIndex = 0;
            foreach (RoadPath road in RoadsByCenter(ctx))
            {
                if (++bushRoadIndex % 4 == 0) yield return null;
                if (bushes >= bushCap) break;
                if (road.Type == "service") continue;
                float halfRoad = RoadWidth(road.Type) * 0.5f;
                float distSince = (float)rng.NextDouble() * 18f;
                for (int i = 0; i < road.Points.Count - 1 && bushes < bushCap; i++)
                {
                    Vector3 a = road.Points[i], b = road.Points[i + 1];
                    Vector3 dir = b - a; dir.y = 0f;
                    float segLen = dir.magnitude;
                    if (segLen < 0.05f) continue;
                    dir /= segLen;
                    distSince += segLen;
                    if (distSince < 15f) continue;
                    distSince = 0f;
                    if (rng.NextDouble() < 0.45) continue;
                    if (Vector3.Distance(b, ctx.Center) > 1400f) continue;
                    Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                    int s = rng.NextDouble() < 0.5 ? -1 : 1;
                    Vector3 pos = b + side * (s * (halfRoad + 2.15f +
                        (float)rng.NextDouble() * 1.1f));
                    pos = OnGround(pos, 0f);
                    int blobs = 2 + rng.Next(2);
                    for (int blob = 0; blob < blobs; blob++)
                    {
                        float r = 0.34f + (float)rng.NextDouble() * 0.38f;
                        Vector3 bp = pos + dir * (blob - 1) * 0.55f +
                            side * (float)(rng.NextDouble() - 0.5) * 0.4f;
                        Color leaf = Color.Lerp(LeafA, LeafSun,
                                                (float)rng.NextDouble());
                        ctx.B.Plain.AddSphereScaled(
                            bp + Vector3.up * r * 0.68f,
                            new Vector3(r, r * 0.74f, r), 7, 4, leaf);
                    }
                    bushes++;
                    if (bushes % 16 == 0) yield return null;
                }
            }

            IEnumerator grassSteps = BuildGrassTuftsSteps(ctx);
            while (grassSteps.MoveNext()) yield return null;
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
            int blobs = 5 + rng.Next(3);
            for (int i = 0; i < blobs; i++)
            {
                float ang = i * Mathf.PI * 2f / blobs +
                            (float)rng.NextDouble() * 0.9f;
                float ringR = (i == 0 ? 0f
                    : 0.95f + (float)rng.NextDouble() * 0.65f) * scale;
                Vector3 center = crownBase + new Vector3(
                    Mathf.Cos(ang) * ringR,
                    (1.10f + (i == 0 ? 0.95f : 0f) +
                     (float)rng.NextDouble() * 0.65f) * scale,
                    Mathf.Sin(ang) * ringR);
                float r = (i == 0 ? 1.75f
                    : 1.15f + (float)rng.NextDouble() * 0.75f) * scale;
                Color leaf = Color.Lerp(LeafA, LeafDry,
                                        (float)rng.NextDouble() * 0.45f);
                if (i == 0) leaf = Color.Lerp(leaf, LeafSun, 0.55f);
                else if (i % 2 == 0) leaf = Color.Lerp(leaf, LeafB, 0.5f);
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
        private static IEnumerator BuildGrassTuftsSteps(Ctx ctx)
        {
            System.Random rng = ctx.Rng;
            int cap = ctx.Limit(2100, 6800, 13500);
            int placed = 0;
            int roadIndex = 0;
            // Metade ao longo das ruas (pe do muro/calcada, onde o
            // jogador ve), metade espalhada no entorno.
            foreach (RoadPath road in RoadsByCenter(ctx))
            {
                if (++roadIndex % 4 == 0) yield return null;
                if (placed >= cap / 2) break;
                float halfRoad = RoadWidth(road.Type) * 0.5f;
                for (int i = 0; i < road.Points.Count - 1 &&
                                placed < cap / 2; i++)
                {
                    Vector3 a = road.Points[i], b = road.Points[i + 1];
                    Vector3 dir = b - a; dir.y = 0f;
                    float segLen = dir.magnitude;
                    if (segLen < 0.05f) continue;
                    dir /= segLen;
                    Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                    for (float d = 0f; d < segLen && placed < cap / 2; d += 4.5f)
                    {
                        if (rng.NextDouble() < 0.45) continue;
                        Vector3 streetPoint = a + dir * d;
                        if (Vector3.Distance(streetPoint, ctx.Center) > 1300f)
                            continue;
                        int s = rng.NextDouble() < 0.5 ? -1 : 1;
                        Vector3 pos = streetPoint + side *
                            (s * (halfRoad + 1.75f +
                                  (float)rng.NextDouble() * 1.6f));
                        pos = OnGround(pos, -0.03f);
                        float size = 0.5f + (float)rng.NextDouble() * 0.5f;
                        float rot = (float)rng.NextDouble() * Mathf.PI;
                        Vector3 dirA = new Vector3(Mathf.Cos(rot), 0f,
                                                   Mathf.Sin(rot));
                        Vector3 dirB = new Vector3(-dirA.z, 0f, dirA.x);
                        Color tint = Color.Lerp(
                            new Color(0.80f, 1.0f, 0.70f),
                            new Color(1.12f, 1.02f, 0.58f),
                            (float)rng.NextDouble());
                        AddTuftQuad(ctx, pos, dirA, size, tint);
                        AddTuftQuad(ctx, pos, dirB, size, tint * 0.94f);
                        placed++;
                        if (placed % 256 == 0) yield return null;
                    }
                }
            }
            for (int attempt = 0; attempt < cap * 3 && placed < cap; attempt++)
            {
                if (attempt > 0 && attempt % 384 == 0) yield return null;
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

        private static IEnumerator BuildParkedCarsSteps(Ctx ctx)
        {
            System.Random rng = ctx.Rng;
            int cap = ctx.Limit(58, 132, 205);
            int placed = 0;
            int roadIndex = 0;
            CarType[] types =
            {
                CarType.Hatch, CarType.Hatch, CarType.Sedan, CarType.Sedan,
                CarType.Pickup, CarType.Suv, CarType.Hatch, CarType.Van,
            };
            foreach (RoadPath road in RoadsByCenter(ctx))
            {
                if (++roadIndex % 4 == 0) yield return null;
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
                    if (distSince < 19f) continue;
                    distSince = 0f;
                    if (rng.NextDouble() < 0.34) continue;
                    if (Vector3.Distance(b, ctx.Center) > 1350f) continue;

                    Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                    int s = rng.NextDouble() < 0.5 ? -1 : 1;
                    // 22/12: encostado no meio-fio (antes half-1,15
                    // invadia 1,39 m da faixa na rua de 6 m e o
                    // trafego atravessava o estacionado) e no meio
                    // do trecho, nao em cima do no/esquina.
                    Vector3 mid = (a + b) * 0.5f;
                    Vector3 pos = mid + side * (s * (halfRoad - 0.98f));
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

                    // moto estacionada na calcada as vezes (interior!),
                    // sem piloto e inclinada no pezinho. 22/12: ela
                    // ficava na rua igual a carro; agora sobe na
                    // calcada (0,55 m do meio-fio, fora da faixa do
                    // pedestre) e vira obstaculo que ele desvia.
                    bool parkedMoto = rng.NextDouble() < 0.14;
                    if (parkedMoto)
                    {
                        pos = mid + side * (s * (halfRoad + 0.55f));
                        pos = OnGround(pos, 0.28f); // topo da calcada
                        ctx.Result.SidewalkObstacles.Add(new Vector4(
                            pos.x, pos.z, 0.55f, 0f));
                    }
                    GameObject car = parkedMoto
                        ? CarFactory.CreateMotorcycle(colorIndex, false)
                        : CarFactory.CreateCar(type, colorIndex, false);
                    car.transform.SetParent(ctx.Root, false);
                    car.transform.position = pos;
                    Vector3 facing = s > 0 ? dir : -dir;
                    float aheadY = GroundY(pos.x + facing.x * 3f,
                                           pos.z + facing.z * 3f);
                    Vector3 lookDir = facing + Vector3.up *
                        Mathf.Clamp((aheadY - pos.y) / 3f, -0.35f, 0.35f);
                    car.transform.rotation = Quaternion.LookRotation(
                        lookDir.normalized, Vector3.up);
                    if (parkedMoto)
                        car.transform.rotation *=
                            Quaternion.Euler(0f, 0f, 9f);
                    if (!parkedMoto)
                    {
                        // Registro p/ o trafego espremer ao passar +
                        // colisao p/ o Joao (a pe ou no onibus) nao
                        // atravessar o estacionado.
                        float halfLen, halfWid, height;
                        ParkedDims(type, out halfLen, out halfWid,
                                   out height);
                        ctx.Result.ParkedCars.Add(new ParkedCarInfo
                        {
                            Position = pos,
                            HalfLength = halfLen,
                            HalfWidth = halfWid,
                        });
                        Vector3 right = new Vector3(facing.z, 0f,
                                                    -facing.x);
                        CollisionWorld.AddBox(pos, right, facing,
                            halfWid, halfLen, pos.y - 0.1f,
                            pos.y + height);
                    }
                    placed++;
                    if (placed % 6 == 0) yield return null;
                }
            }
            ctx.Result.ParkedCarCount = placed;
        }

        /// <summary>Meias-medidas reais dos tipos estacionados
        /// (mesmas do CarFactory.Dims, sem espelho).</summary>
        private static void ParkedDims(CarType type, out float halfLen,
                                       out float halfWid,
                                       out float height)
        {
            switch (type)
            {
                case CarType.Sedan:
                    halfLen = 2.35f; halfWid = 0.90f; height = 1.46f;
                    break;
                case CarType.Pickup:
                    halfLen = 2.66f; halfWid = 0.94f; height = 1.80f;
                    break;
                case CarType.Suv:
                    halfLen = 2.30f; halfWid = 0.94f; height = 1.74f;
                    break;
                case CarType.Van:
                    halfLen = 2.68f; halfWid = 0.99f; height = 2.02f;
                    break;
                default: // Hatch
                    halfLen = 2.01f; halfWid = 0.87f; height = 1.50f;
                    break;
            }
        }

        // ---------- rua suja/habitada (v0.7) ----------

        /// <summary>Objetos do dia a dia na calçada: lixeira, saco
        /// de lixo, cone, entulho, engradado, pneu, balde, caixote.
        /// Tudo fundido nos builders por célula (zero draw call
        /// novo); densidade máxima no Normal/Alta.</summary>
        private static IEnumerator BuildStreetClutterSteps(Ctx ctx)
        {
            System.Random rng = ctx.Rng;
            int cap = ctx.Limit(320, 760, 1250);
            int placed = 0;
            int roadIndex = 0;
            int nextYieldAt = 24;
            foreach (RoadPath road in RoadsByCenter(ctx))
            {
                if (++roadIndex % 4 == 0) yield return null;
                if (placed >= cap) break;
                if (road.Type == "service") continue;
                float halfRoad = RoadWidth(road.Type) * 0.5f;
                float distSince = (float)rng.NextDouble() * 22f;
                for (int i = 0; i < road.Points.Count - 1 &&
                                placed < cap; i++)
                {
                    Vector3 a = road.Points[i], b = road.Points[i + 1];
                    Vector3 dir = b - a; dir.y = 0f;
                    float segLen = dir.magnitude;
                    if (segLen < 0.05f) continue;
                    dir /= segLen;
                    distSince += segLen;
                    if (distSince < 13f) continue;
                    distSince = 0f;
                    if (rng.NextDouble() < 0.30) continue;
                    if (Vector3.Distance(b, ctx.Center) > 1700f)
                        continue;
                    Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                    int s = rng.NextDouble() < 0.5 ? -1 : 1;
                    // na calçada, junto ao meio-fio ou ao muro
                    float off = halfRoad + 0.55f +
                        (float)rng.NextDouble() * 1.15f;
                    Vector3 pos = OnGround(b + side * (s * off), 0.16f);
                    AddClutterItem(ctx, pos, dir, side,
                                   rng.Next(8), rng);
                    placed++;
                    // segundo item colado (lixo chama lixo)
                    if (rng.NextDouble() < 0.35 && placed < cap)
                    {
                        Vector3 pos2 = OnGround(
                            b + dir * (0.9f +
                                (float)rng.NextDouble()) +
                            side * (s * off), 0.16f);
                        AddClutterItem(ctx, pos2, dir, side,
                                       rng.Next(8), rng);
                        placed++;
                    }
                    if (placed >= nextYieldAt)
                    {
                        nextYieldAt = placed + 24;
                        yield return null;
                    }
                }
            }
        }

        private static void AddClutterItem(Ctx ctx, Vector3 pos,
                                           Vector3 dir, Vector3 side,
                                           int kind, System.Random rng)
        {
            ctx.Result.SidewalkObstacles.Add(new Vector4(pos.x, pos.z, 0.50f, 0f));
            switch (kind)
            {
                case 0: // lixeira de rua com saco dentro
                {
                    Color bin = rng.NextDouble() < 0.5
                        ? new Color(0.16f, 0.45f, 0.30f)
                        : new Color(0.20f, 0.38f, 0.72f);
                    ctx.B.Plain.AddCylinder(pos, 0.30f, 0.78f, 10, bin,
                                            0.34f);
                    ctx.B.Plain.AddCylinder(pos + Vector3.up * 0.78f,
                                            0.36f, 0.07f, 10, bin * 0.85f);
                    ctx.B.Plain.AddSphereScaled(
                        pos + Vector3.up * 0.86f,
                        new Vector3(0.27f, 0.16f, 0.27f), 8, 4,
                        new Color(0.13f, 0.13f, 0.15f));
                    break;
                }
                case 1: // sacos de lixo na calçada
                {
                    int bags = 1 + rng.Next(3);
                    for (int i = 0; i < bags; i++)
                    {
                        Vector3 bp = pos + dir * (i * 0.55f) +
                            side * (float)(rng.NextDouble() - 0.5) * 0.3f;
                        float r = 0.30f + (float)rng.NextDouble() * 0.14f;
                        Color bag = rng.NextDouble() < 0.75
                            ? new Color(0.12f, 0.12f, 0.14f)
                            : new Color(0.20f, 0.42f, 0.78f);
                        ctx.B.Plain.AddSphereScaled(
                            bp + Vector3.up * r * 0.72f,
                            new Vector3(r, r * 0.82f, r), 8, 5, bag);
                        // nó do saco
                        ctx.B.Plain.AddCylinder(
                            bp + Vector3.up * r * 1.45f, 0.05f, 0.14f,
                            6, bag * 1.15f, 0.02f);
                    }
                    break;
                }
                case 2: // cone de trânsito
                {
                    Color orange = new Color(0.94f, 0.42f, 0.10f);
                    Box(ctx.B.Plain, pos, dir, side, 0f, 0.03f, 0f,
                        0.42f, 0.06f, 0.42f, orange * 0.9f);
                    ctx.B.Plain.AddCylinder(pos + Vector3.up * 0.05f,
                                            0.20f, 0.62f, 10, orange,
                                            0.045f);
                    ctx.B.Plain.AddCylinder(pos + Vector3.up * 0.32f,
                                            0.135f, 0.16f, 10,
                                            new Color(0.94f, 0.94f, 0.92f),
                                            0.105f);
                    break;
                }
                case 3: // entulho de obra
                {
                    for (int i = 0; i < 5; i++)
                    {
                        Vector3 ep = pos + dir *
                            (float)(rng.NextDouble() - 0.5) * 1.3f +
                            side * (float)(rng.NextDouble() - 0.5) *
                            0.8f;
                        float r = 0.22f + (float)rng.NextDouble() * 0.30f;
                        ctx.B.Concrete.AddSphereScaled(
                            ep + Vector3.up * r * 0.45f,
                            new Vector3(r, r * 0.55f, r), 7, 4,
                            Color.Lerp(new Color(0.62f, 0.58f, 0.52f),
                                       new Color(0.78f, 0.70f, 0.60f),
                                       (float)rng.NextDouble()));
                    }
                    // tijolos e tábua
                    for (int i = 0; i < 4; i++)
                        Box(ctx.B.Plain, pos, dir, side,
                            (float)(rng.NextDouble() - 0.5) * 1.1f,
                            0.10f + i * 0.02f,
                            (float)(rng.NextDouble() - 0.5) * 0.7f,
                            0.42f, 0.16f, 0.20f,
                            new Color(0.66f, 0.36f, 0.24f));
                    Box(ctx.B.Plain, pos, dir, side, 0.2f, 0.30f, 0f,
                        1.7f, 0.05f, 0.28f,
                        new Color(0.58f, 0.44f, 0.28f));
                    break;
                }
                case 4: // engradado de garrafas
                {
                    Color crate = SignColors[rng.Next(
                        SignColors.Length)] * 0.9f;
                    Box(ctx.B.Plain, pos, dir, side, 0f, 0.19f, 0f,
                        0.78f, 0.36f, 0.58f, crate);
                    for (int bt = 0; bt < 6; bt++)
                        ctx.B.Plain.AddCylinder(
                            pos + dir * (-0.28f + bt % 3 * 0.28f) +
                            side * (bt < 3 ? -0.14f : 0.14f) +
                            Vector3.up * 0.37f,
                            0.045f, 0.18f, 6,
                            new Color(0.32f, 0.20f, 0.09f));
                    break;
                }
                case 5: // pneu velho encostado
                {
                    ctx.B.Plain.AddCylinder(pos, 0.34f, 0.24f, 12,
                        new Color(0.13f, 0.13f, 0.14f));
                    ctx.B.Plain.AddCylinder(pos + Vector3.up * 0.20f,
                                            0.20f, 0.06f, 12,
                        new Color(0.30f, 0.30f, 0.32f));
                    if (rng.NextDouble() < 0.5)
                        ctx.B.Plain.AddCylinder(
                            pos + Vector3.up * 0.24f, 0.33f, 0.23f,
                            12, new Color(0.15f, 0.15f, 0.16f));
                    break;
                }
                case 6: // balde / bacia
                {
                    Color bucket = SignColors[rng.Next(
                        SignColors.Length)];
                    ctx.B.Plain.AddCylinder(pos, 0.19f, 0.34f, 10,
                                            bucket, 0.24f);
                    ctx.B.Plain.AddCylinder(pos + Vector3.up * 0.34f,
                                            0.25f, 0.04f, 10,
                                            bucket * 0.85f);
                    break;
                }
                default: // caixote de madeira / caixa de papelão
                {
                    Color boxC = rng.NextDouble() < 0.5
                        ? new Color(0.62f, 0.48f, 0.30f)
                        : new Color(0.76f, 0.64f, 0.46f);
                    Box(ctx.B.Plain, pos, dir, side, 0f, 0.28f, 0f,
                        0.72f, 0.54f, 0.58f, boxC);
                    Box(ctx.B.Plain, pos, dir, side, 0.08f, 0.62f,
                        0.05f, 0.58f, 0.14f, 0.46f, boxC * 1.08f);
                    break;
                }
            }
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
