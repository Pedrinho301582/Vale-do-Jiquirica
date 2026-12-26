using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GemeoDigital
{
    /// <summary>Uma das cinco cidades do gêmeo digital.</summary>
    public class CityInfo
    {
        public string Slug;        // nome do arquivo JSON (sem acento)
        public string Name;        // nome de exibição
        public double Lat;
        public double Lon;
        public string Description;

        public CityInfo(string slug, string name, double lat, double lon, string description)
        {
            Slug = slug; Name = name; Lat = lat; Lon = lon; Description = description;
        }
    }

    public static class CityCatalog
    {
        public static readonly CityInfo[] Cities =
        {
            new CityInfo("Mutuipe",   "Mutuípe",   -13.22883, -39.50503,
                "Terra do João, bairro Traíras. Cortada pelo rio Jiquiriçá."),
            new CityInfo("Amargosa",  "Amargosa",  -13.02227, -39.60292,
                "Cidade Jardim, famosa pelo São João."),
            new CityInfo("Jiquirica", "Jiquiriçá", -13.26612, -39.57005,
                "Às margens do rio que dá nome ao vale."),
            new CityInfo("Laje",      "Laje",      -13.18274, -39.42219,
                "Entre Mutuípe e Santo Antônio de Jesus."),
            new CityInfo("Ubaira",    "Ubaíra",    -13.25995, -39.66168,
                "No coração do Vale do Jiquiriçá."),
        };
    }

    /// <summary>
    /// Conversão lat/lon &lt;-&gt; metros locais. Origem em Mutuípe,
    /// 1 unidade do Unity = 1 metro. X = leste, Z = norte.
    /// </summary>
    public static class GeoMath
    {
        public const double OriginLat = -13.22883;
        public const double OriginLon = -39.50503;
        private const double MetersPerDegLat = 110540.0;
        private static readonly double MetersPerDegLon =
            111320.0 * Math.Cos(OriginLat * Math.PI / 180.0);

        public static Vector3 ToLocal(double lat, double lon, float y)
        {
            double x = (lon - OriginLon) * MetersPerDegLon;
            double z = (lat - OriginLat) * MetersPerDegLat;
            return new Vector3((float)x, y, (float)z);
        }

        public static void ToLatLon(Vector3 local, out double lat, out double lon)
        {
            lat = OriginLat + local.z / MetersPerDegLat;
            lon = OriginLon + local.x / MetersPerDegLon;
        }
    }

    // ---------- Estrutura do JSON gerado a partir do OpenStreetMap ----------
    // pts = [lat, lon, lat, lon, ...] (lista plana, compacta)

    [Serializable]
    public class OsmRoad
    {
        public string name;
        public string type;   // highway=* ou waterway=*
        public double[] pts;
    }

    [Serializable]
    public class OsmBuilding
    {
        public string name;
        public double levels;
        public double height;
        public double[] pts;
    }

    [Serializable]
    public class OsmPoi
    {
        public string name;
        public string kind;
        public double lat;
        public double lon;
    }

    [Serializable]
    public class OsmCityData
    {
        public string city;
        public string slug;
        public double centerLat;
        public double centerLon;
        public string attribution;
        public List<OsmRoad> roads;
        public List<OsmBuilding> buildings;
        public List<OsmRoad> water;
        public List<OsmPoi> pois;
    }

    /// <summary>Rua já convertida para metros locais (para tráfego e builder).</summary>
    public class RoadPath
    {
        public string Name;
        public string Type;
        public List<Vector3> Points = new List<Vector3>();
        public float Length;
    }

    public class PoiInfo
    {
        public string Name;
        public string Kind;
        public Vector3 Position;
    }

    /// <summary>Qualidade gráfica (Ajustes do celular do jogo, salva em PlayerPrefs).
    /// Leve é o padrão no Android (Moto G60 / Snapdragon 732G).</summary>
    public enum QualityLevel { Leve = 0, Normal = 1, Alta = 2 }

    // ---------- Relevo (SRTM) ----------
    // Assets/StreamingAssets/Elevation/<Slug>.json: grade n x n num
    // quadrado de +/- ext metros ao redor do centro da cidade.
    // h = metros relativos à altitude do centro (base, em metros),
    // linhas de sul para norte, colunas de oeste para leste — ou seja,
    // já convertido para o Unity (X leste, Z norte). A grade original
    // da prévia web tinha z sul-positivo; as linhas foram invertidas
    // na exportação, não invente outra inversão aqui.

    [Serializable]
    public class ElevationData
    {
        public string slug;
        public float ext;
        public int n;
        public float baseAlt;
        public double centerLat;
        public double centerLon;
        public string source;
        public float[] h;
    }

    /// <summary>
    /// FONTE ÚNICA DE ALTURA DO VALE INTEIRO (25/12/2026, viagem
    /// entre cidades no Unity). Antes cada cidade nascia no seu
    /// zero e só uma existia por vez: Amargosa ficaria 175 m fora
    /// do lugar numa viagem de estrada (Laje -52 m, Ubaíra +146 m,
    /// Jiquiriçá +121 m em relação a Mutuípe). Agora a altura do
    /// mundo é a altitude real menos a de Mutuípe (222,9 m na
    /// grade fina Terrarium z13 de 25/12/2026), e a
    /// fonte única cobre a região toda, nesta ordem:
    ///  1) campo detalhado da cidade carregada mais perto (SRTM
    ///     suavizado + bancada de rua/rodovia com corte/aterro,
    ///     fade de borda para o relevo regional dentro do campo);
    ///  2) perfil da rodovia de ligação (ValeWorld: traçado real
    ///     do OpenStreetMap, perfil suavizado com rampa máx. 12%,
    ///     talude misturado no terreno até ~40 m do eixo);
    ///  3) relevo regional (Terrarium/AWS Open Data, grade ~100 m).
    /// Sample() interpola o campo nos mesmos triângulos da malha
    /// do terreno da cidade, então o chão calculado é o chão
    /// desenhado: pé/roda sempre no chão, na cidade e na estrada.
    /// Duas cidades vizinhas podem estar carregadas ao mesmo tempo
    /// (streaming da viagem); cada uma guarda o seu campo.
    /// </summary>
    public static class TerrainHeight
    {
        public const float FieldStep = 10f;
        public const float FieldExt = 4000f;
        /// <summary>Altitude de referência: Mutuípe vira o zero do
        /// mundo e as outras cidades entram na altura real delas.</summary>
        public const float ReferenceAlt = 222.9f;

        private class CityField
        {
            public string Slug;
            public Vector3 Center;
            public float[] Field;
            public int Fn;
        }

        private static readonly Dictionary<string, ElevationData>
            _elevations = new Dictionary<string, ElevationData>();
        private static readonly Dictionary<string, CityField>
            _fields = new Dictionary<string, CityField>();

        public static bool HasData { get { return _elevations.Count > 0; } }
        public static bool HasField { get { return _fields.Count > 0; } }
        public static bool HasFieldFor(string slug)
        {
            return slug != null && _fields.ContainsKey(slug);
        }

        /// <summary>Registra o relevo SRTM de uma cidade (as cinco
        /// entram na abertura do mundo, mesmo sem a cidade
        /// construída: o perfil da rodovia encosta nelas).</summary>
        public static void RegisterElevation(ElevationData data)
        {
            if (data == null || data.slug == null || data.h == null ||
                data.n <= 1 || data.h.Length < data.n * data.n)
                return;
            _elevations[data.slug] = data;
        }

        public static ElevationData ElevationFor(string slug)
        {
            ElevationData data;
            return slug != null && _elevations.TryGetValue(slug, out data)
                ? data : null;
        }

        /// <summary>Deslocamento de altitude da cidade no mundo
        /// (baseAlt real - Mutuípe). Sem dado: 0.</summary>
        public static float BaseOffset(string slug)
        {
            ElevationData data = ElevationFor(slug);
            return data != null ? data.baseAlt - ReferenceAlt : 0f;
        }

        /// <summary>Altura SRTM crua da cidade (bilinear, clamp na
        /// borda), já na altitude do mundo.</summary>
        public static float RawSampleFor(string slug, float x, float z)
        {
            ElevationData data = ElevationFor(slug);
            if (data == null) return 0f;
            Vector3 center = GeoMath.ToLocal(data.centerLat,
                                             data.centerLon, 0f);
            return RawSampleData(data, center, x, z);
        }

        /// <summary>Mesma conta do RawSampleFor com dado/centro ja
        /// resolvidos: o preenchimento do campo (801x801 celulas)
        /// nao repete busca no dicionario nem conversao por celula.
        /// Valores identicos, bit a bit.</summary>
        private static float RawSampleData(ElevationData data,
                                           Vector3 center,
                                           float x, float z)
        {
            int n = data.n;
            float fx = Mathf.Clamp01((x - center.x + data.ext) /
                                     (2f * data.ext)) * (n - 1);
            float fz = Mathf.Clamp01((z - center.z + data.ext) /
                                     (2f * data.ext)) * (n - 1);
            int ix = Mathf.Min(Mathf.FloorToInt(fx), n - 2);
            int iz = Mathf.Min(Mathf.FloorToInt(fz), n - 2);
            float tx = fx - ix, tz = fz - iz;
            float[] h = data.h;
            float h00 = h[iz * n + ix],     h10 = h[iz * n + ix + 1];
            float h01 = h[(iz + 1) * n + ix], h11 = h[(iz + 1) * n + ix + 1];
            float a = Mathf.Lerp(h00, h10, tx);
            float b = Mathf.Lerp(h01, h11, tx);
            return Mathf.Lerp(a, b, tz) + data.baseAlt - ReferenceAlt;
        }

        /// <summary>SRTM cru da cidade registrada mais perto.</summary>
        public static float RawSample(float x, float z)
        {
            string best = null;
            float bestDist = float.MaxValue;
            foreach (KeyValuePair<string, ElevationData> pair in _elevations)
            {
                Vector3 c = GeoMath.ToLocal(pair.Value.centerLat,
                                            pair.Value.centerLon, 0f);
                float dx = x - c.x, dz = z - c.z;
                float d = dx * dx + dz * dz;
                if (d < bestDist) { bestDist = d; best = pair.Key; }
            }
            return best != null ? RawSampleFor(best, x, z) : 0f;
        }

        /// <summary>Uma via para a bancada: polilinha XZ + meia-largura.
        /// UsePointHeights: o Y de cada ponto já é o perfil pronto
        /// (rodovia de ligação) e a bancada só carimba, sem
        /// re-suavizar nem limitar a rampa de novo.</summary>
        public class RoadBench
        {
            public List<Vector3> Points;
            public float HalfWidth;
            public bool UsePointHeights;
        }

        /// <summary>Constrói o campo detalhado de uma cidade (chamar
        /// antes de erguer a cidade; ruas vêm do OSM já convertidas
        /// para metros, rodovias vêm do ValeWorld).</summary>
        public static void BuildField(string slug, Vector3 center,
                                      List<RoadBench> roads)
        {
            IEnumerator steps = BuildFieldSteps(slug, center, roads);
            while (steps.MoveNext()) { }
        }

        /// <summary>Campo fatiado por frames (25/12/2026, streaming
        /// sem engasgo): preencher 801x801 celulas + 2 passadas de
        /// blur + carimbo das bancadas era o maior bloco sincrono
        /// da cidade vizinha, antes ate do primeiro yield. Mesma
        /// ordem e mesma matematica: o campo final e identico. O
        /// campo so entra em _fields no FIM — durante a obra o
        /// Sample continua lendo a cidade atual/regional, nunca
        /// um campo pela metade.</summary>
        public static IEnumerator BuildFieldSteps(string slug,
            Vector3 center, List<RoadBench> roads)
        {
            int fn = Mathf.RoundToInt(FieldExt * 2f / FieldStep) + 1;
            int n = fn;
            var f = new float[n * n];
            float offset = BaseOffset(slug);
            ElevationData elev = ElevationFor(slug);
            Vector3 elevCenter = elev != null
                ? GeoMath.ToLocal(elev.centerLat, elev.centerLon, 0f)
                : Vector3.zero;
            for (int iz = 0; iz < n; iz++)
            {
                if (iz > 0 && iz % 24 == 0) yield return null;
                for (int ix = 0; ix < n; ix++)
                {
                    float x = center.x - FieldExt + ix * FieldStep;
                    float z = center.z - FieldExt + iz * FieldStep;
                    float y = elev != null
                        ? RawSampleData(elev, elevCenter, x, z) : 0f;
                    // Fade de borda dentro do campo: longe do centro
                    // o relevo da cidade encontra o relevo regional
                    // (antes descia a um plano fixo e furaria os
                    // vales da viagem entre cidades).
                    float dx = x - center.x, dz = z - center.z;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);
                    float fade = Mathf.Clamp01((3950f - dist) / 650f);
                    fade = fade * fade * (3f - 2f * fade);
                    float outside = ValeWorld.HasRegional
                        ? ValeWorld.RegionalSample(x, z)
                        : offset - 0.35f;
                    f[iz * n + ix] = Mathf.Lerp(outside, y, fade);
                }
            }
            // Suaviza as quebras de gradiente da grade fina de 25 m
            // (duas passadas de blur 3x3 no campo de 10 m = ~30 m).
            for (int pass = 0; pass < 2; pass++)
            {
                var src = (float[])f.Clone();
                for (int iz = 1; iz < n - 1; iz++)
                {
                    if (iz % 24 == 0) yield return null;
                    for (int ix = 1; ix < n - 1; ix++)
                    {
                        float sum = 0f;
                        for (int dz = -1; dz <= 1; dz++)
                            for (int dx = -1; dx <= 1; dx++)
                                sum += src[(iz + dz) * n + ix + dx];
                        f[iz * n + ix] = sum / 9f;
                    }
                }
            }
            if (roads != null && roads.Count > 0)
            {
                IEnumerator benchSteps =
                    ApplyRoadBenchesSteps(center, f, n, roads);
                while (benchSteps.MoveNext()) yield return null;
            }
            _fields[slug] = new CityField
            {
                Slug = slug, Center = center, Field = f, Fn = fn
            };
        }

        /// <summary>Descarrega o campo da cidade que saiu do
        /// streaming (o relevo regional/rodovia assume o lugar).</summary>
        public static void RemoveField(string slug)
        {
            if (slug != null) _fields.Remove(slug);
        }

        private static CityField NearestField(float x, float z,
                                              out float dist)
        {
            CityField best = null;
            dist = float.MaxValue;
            foreach (KeyValuePair<string, CityField> pair in _fields)
            {
                float dx = x - pair.Value.Center.x;
                float dz = z - pair.Value.Center.z;
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d < dist) { dist = d; best = pair.Value; }
            }
            return best;
        }

        private static float FieldSampleAt(CityField field,
                                           float x, float z)
        {
            int n = field.Fn;
            float fx = Mathf.Clamp((x - field.Center.x + FieldExt) /
                                   FieldStep, 0f, n - 1.001f);
            float fz = Mathf.Clamp((z - field.Center.z + FieldExt) /
                                   FieldStep, 0f, n - 1.001f);
            int ix = (int)fx, iz = (int)fz;
            float tx = fx - ix, tz = fz - iz;
            float[] f = field.Field;
            float h00 = f[iz * n + ix];
            float h10 = f[iz * n + ix + 1];
            float h01 = f[(iz + 1) * n + ix];
            float h11 = f[(iz + 1) * n + ix + 1];
            // Triângulos da malha: (p00,p01,p11) se tz>=tx, senão
            // (p00,p11,p10) — idêntico ao desenho.
            if (tz >= tx)
                return h00 + (h01 - h00) * tz + (h11 - h01) * tx;
            return h00 + (h10 - h00) * tx + (h11 - h10) * tz;
        }

        /// <summary>Altura do campo detalhado se o ponto estiver
        /// dentro de uma cidade carregada (o terreno regional usa
        /// para descer por baixo do terreno da cidade).</summary>
        public static bool TryFieldSample(float x, float z,
                                          out float height,
                                          out float distToCenter)
        {
            CityField field = NearestField(x, z, out distToCenter);
            if (field == null || distToCenter > FieldExt)
            {
                height = 0f;
                return false;
            }
            height = FieldSampleAt(field, x, z);
            return true;
        }

        private static float FieldAt(float[] f, int n, Vector3 center,
                                     float x, float z)
        {
            float fx = Mathf.Clamp((x - center.x + FieldExt) / FieldStep,
                                   0f, n - 1.001f);
            float fz = Mathf.Clamp((z - center.z + FieldExt) / FieldStep,
                                   0f, n - 1.001f);
            int ix = (int)fx, iz = (int)fz;
            float tx = fx - ix, tz = fz - iz;
            float a = Mathf.Lerp(f[iz * n + ix], f[iz * n + ix + 1], tx);
            float b = Mathf.Lerp(f[(iz + 1) * n + ix],
                                 f[(iz + 1) * n + ix + 1], tx);
            return Mathf.Lerp(a, b, tz);
        }

        private static IEnumerator ApplyRoadBenchesSteps(
            Vector3 center, float[] f,
                                             int n, List<RoadBench> roads)
        {
            var wSum = new float[n * n];
            var hSum = new float[n * n];
            var pts = new List<Vector3>(256);
            var prof = new List<float>(256);
            int roadIndex = 0;
            foreach (RoadBench road in roads)
            {
                if (++roadIndex % 8 == 0) yield return null;
                if (road.Points == null || road.Points.Count < 2) continue;
                // Reamostra a cada ~5 m
                pts.Clear(); prof.Clear();
                for (int i = 0; i < road.Points.Count - 1; i++)
                {
                    Vector3 a = road.Points[i], b = road.Points[i + 1];
                    float seg = Mathf.Sqrt((b.x - a.x) * (b.x - a.x) +
                                           (b.z - a.z) * (b.z - a.z));
                    int steps = Mathf.Max(1, Mathf.CeilToInt(seg / 5f));
                    for (int st = 0; st < steps; st++)
                    {
                        float t = (float)st / steps;
                        pts.Add(new Vector3(Mathf.Lerp(a.x, b.x, t), 0f,
                                            Mathf.Lerp(a.z, b.z, t)));
                    }
                }
                pts.Add(road.Points[road.Points.Count - 1]);
                if (pts.Count < 2) continue;
                for (int i = 0; i < pts.Count; i++)
                    prof.Add(road.UsePointHeights
                        ? pts[i].y
                        : FieldAt(f, n, center, pts[i].x, pts[i].z));
                if (!road.UsePointHeights)
                {
                // Perfil suavizado: média móvel ~85 m (janela 17x5 m),
                // duas passadas; depois limita a rampa a 15%.
                for (int pass = 0; pass < 2; pass++)
                {
                    var src = new List<float>(prof);
                    int win = 8;
                    for (int i = 0; i < prof.Count; i++)
                    {
                        float sum = 0f; int cnt = 0;
                        for (int k = -win; k <= win; k++)
                        {
                            int j = i + k;
                            if (j < 0 || j >= prof.Count) continue;
                            sum += src[j]; cnt++;
                        }
                        prof[i] = sum / cnt;
                    }
                }
                for (int i = 1; i < prof.Count; i++)
                {
                    float d = DistXZ(pts[i], pts[i - 1]);
                    float maxDy = 0.15f * Mathf.Max(d, 1f);
                    prof[i] = Mathf.Clamp(prof[i], prof[i - 1] - maxDy,
                                          prof[i - 1] + maxDy);
                }
                for (int i = prof.Count - 2; i >= 0; i--)
                {
                    float d = DistXZ(pts[i], pts[i + 1]);
                    float maxDy = 0.15f * Mathf.Max(d, 1f);
                    prof[i] = Mathf.Clamp(prof[i], prof[i + 1] - maxDy,
                                          prof[i + 1] + maxDy);
                }
                }
                // Carimba a bancada: peso 1 até meia-largura+2 m
                // (pista+calçada), talude suave até +11 m.
                float flatR = road.HalfWidth + 4.0f;
                float taludeR = road.HalfWidth + 14f;
                int cellR = Mathf.CeilToInt(taludeR / FieldStep);
                for (int i = 0; i < pts.Count; i++)
                {
                    if (i > 0 && i % 512 == 0) yield return null;
                    float px = pts[i].x, pz = pts[i].z;
                    int cx = Mathf.RoundToInt((px - center.x + FieldExt) /
                                              FieldStep);
                    int cz = Mathf.RoundToInt((pz - center.z + FieldExt) /
                                              FieldStep);
                    for (int dz = -cellR; dz <= cellR; dz++)
                        for (int dx = -cellR; dx <= cellR; dx++)
                        {
                            int ix = cx + dx, iz = cz + dz;
                            if (ix < 0 || iz < 0 || ix >= n || iz >= n)
                                continue;
                            float nx = center.x - FieldExt + ix * FieldStep;
                            float nz = center.z - FieldExt + iz * FieldStep;
                            float ddx = nx - px, ddz = nz - pz;
                            float dist = Mathf.Sqrt(ddx * ddx + ddz * ddz);
                            if (dist > taludeR) continue;
                            float w = dist <= flatR ? 1f
                                : 1f - (dist - flatR) / (taludeR - flatR);
                            w = Mathf.Sqrt(w * w * (3f - 2f * w));
                            int idx = iz * n + ix;
                            wSum[idx] += w;
                            hSum[idx] += w * prof[i];
                        }
                }
            }
            for (int i = 0; i < f.Length; i++)
            {
                if (i > 0 && i % 32768 == 0) yield return null;
                if (wSum[i] <= 0.001f) continue;
                float target = hSum[i] / wSum[i];
                float blend = Mathf.Clamp01(wSum[i]);
                f[i] = Mathf.Lerp(f[i], target, blend);
            }
        }

        private static float DistXZ(Vector3 a, Vector3 b)
        {
            float dx = b.x - a.x, dz = b.z - a.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Altura do chão em qualquer ponto do Vale:
        /// campo da cidade carregada > perfil da rodovia com
        /// talude > relevo regional (ver o resumo da classe).</summary>
        public static float Sample(float x, float z)
        {
            float dist;
            CityField field = NearestField(x, z, out dist);
            if (field != null && dist <= FieldExt)
                return FieldSampleAt(field, x, z);
            if (ValeWorld.HasData)
                return ValeWorld.SampleOutsideCities(x, z);
            return RawSample(x, z);
        }

        public static float Sample(Vector3 p) { return Sample(p.x, p.z); }

        /// <summary>Inclinação aproximada (0 = plano, 1 = 45 graus).</summary>
        public static float Slope(float x, float z)
        {
            const float d = 12f;
            float dx = Sample(x + d, z) - Sample(x - d, z);
            float dz = Sample(x, z + d) - Sample(x, z - d);
            return Mathf.Sqrt(dx * dx + dz * dz) / (2f * d);
        }
    }
}
