using System;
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

    /// <summary>Qualidade gráfica (botão no HUD, salva em PlayerPrefs).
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
    /// FONTE ÚNICA DE ALTURA (v0.8 — "faça o relevo correto, eu não
    /// moro dentro da terra"). Antes havia três verdades: Sample
    /// bilinear SRTM (250 m) mandava em rua/casa/jogador, triângulos
    /// de 32–60 m mandavam no visual e o fade de borda só existia no
    /// visual — resultado medido: asfalto enterrado até ~0,8 m no
    /// miolo e enterramento/flutuação de dezenas de metros longe do
    /// centro. Agora tudo lê o MESMO campo pré-computado:
    ///  1) SRTM bilinear suavizado (quebras de célula de 250 m fora);
    ///  2) bancada de rua: perfil de cada via suavizado ao longo do
    ///     traçado (rampa limitada), constante na largura, com
    ///     corte/aterro (talude) misturado no terreno ao redor;
    ///  3) fade de borda DENTRO do campo (rua/jogador acompanham).
    /// Sample() interpola o campo nos mesmos triângulos da malha do
    /// terreno (passo FieldStep), então o chão calculado é o chão
    /// desenhado: pé/roda sempre no chão, em qualquer rua.
    /// </summary>
    public static class TerrainHeight
    {
        public const float FieldStep = 10f;
        public const float FieldExt = 4000f;

        private static ElevationData _data;
        private static Vector3 _center;
        private static float[] _field;
        private static int _fn;

        public static bool HasData { get { return _data != null; } }
        public static ElevationData Data { get { return _data; } }
        public static Vector3 Center { get { return _center; } }
        public static bool HasField { get { return _field != null; } }

        public static void Set(ElevationData data)
        {
            _data = (data != null && data.h != null && data.n > 1 &&
                     data.h.Length >= data.n * data.n) ? data : null;
            _field = null;
            if (_data != null)
                _center = GeoMath.ToLocal(_data.centerLat, _data.centerLon, 0f);
        }

        public static void Clear() { _data = null; _field = null; }

        /// <summary>Altura SRTM crua (bilinear, clamp na borda).</summary>
        public static float RawSample(float x, float z)
        {
            if (_data == null) return 0f;
            int n = _data.n;
            float fx = Mathf.Clamp01((x - _center.x + _data.ext) /
                                     (2f * _data.ext)) * (n - 1);
            float fz = Mathf.Clamp01((z - _center.z + _data.ext) /
                                     (2f * _data.ext)) * (n - 1);
            int ix = Mathf.Min(Mathf.FloorToInt(fx), n - 2);
            int iz = Mathf.Min(Mathf.FloorToInt(fz), n - 2);
            float tx = fx - ix, tz = fz - iz;
            float[] h = _data.h;
            float h00 = h[iz * n + ix],     h10 = h[iz * n + ix + 1];
            float h01 = h[(iz + 1) * n + ix], h11 = h[(iz + 1) * n + ix + 1];
            float a = Mathf.Lerp(h00, h10, tx);
            float b = Mathf.Lerp(h01, h11, tx);
            return Mathf.Lerp(a, b, tz);
        }

        /// <summary>Uma via para a bancada: polilinha XZ + meia-largura.</summary>
        public class RoadBench
        {
            public List<Vector3> Points;
            public float HalfWidth;
        }

        /// <summary>Constrói o campo único (chamar antes de erguer a
        /// cidade; ruas vêm do OSM já convertidas para metros).</summary>
        public static void BuildField(Vector3 center, List<RoadBench> roads)
        {
            _center = center;
            _fn = Mathf.RoundToInt(FieldExt * 2f / FieldStep) + 1;
            int n = _fn;
            var f = new float[n * n];
            for (int iz = 0; iz < n; iz++)
                for (int ix = 0; ix < n; ix++)
                {
                    float x = center.x - FieldExt + ix * FieldStep;
                    float z = center.z - FieldExt + iz * FieldStep;
                    float y = RawSample(x, z);
                    // Fade de borda dentro do campo: longe do centro o
                    // relevo desce ao plano base e rua/jogador descem
                    // junto (antes só o visual descia: dezenas de
                    // metros de enterramento/flutuação).
                    float dx = x - center.x, dz = z - center.z;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);
                    float fade = Mathf.Clamp01((3950f - dist) / 650f);
                    fade = fade * fade * (3f - 2f * fade);
                    f[iz * n + ix] = Mathf.Lerp(-0.35f, y, fade);
                }
            // Suaviza as quebras de gradiente da célula SRTM de 250 m
            // (duas passadas de blur 3x3 = ~30 m de janela).
            for (int pass = 0; pass < 2; pass++)
            {
                var src = (float[])f.Clone();
                for (int iz = 1; iz < n - 1; iz++)
                    for (int ix = 1; ix < n - 1; ix++)
                    {
                        float sum = 0f;
                        for (int dz = -1; dz <= 1; dz++)
                            for (int dx = -1; dx <= 1; dx++)
                                sum += src[(iz + dz) * n + ix + dx];
                        f[iz * n + ix] = sum / 9f;
                    }
            }
            if (roads != null && roads.Count > 0)
                ApplyRoadBenches(center, f, n, roads);
            _field = f;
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

        /// <summary>Bancada de rua (corte/aterro): perfil suavizado ao
        /// longo de cada via, plano de lado, talude misturado.</summary>
        private static void ApplyRoadBenches(Vector3 center, float[] f,
                                             int n, List<RoadBench> roads)
        {
            var wSum = new float[n * n];
            var hSum = new float[n * n];
            var pts = new List<Vector3>(256);
            var prof = new List<float>(256);
            foreach (RoadBench road in roads)
            {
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
                    prof.Add(FieldAt(f, n, center, pts[i].x, pts[i].z));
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
                // Carimba a bancada: peso 1 até meia-largura+2 m
                // (pista+calçada), talude suave até +11 m.
                float flatR = road.HalfWidth + 4.0f;
                float taludeR = road.HalfWidth + 14f;
                int cellR = Mathf.CeilToInt(taludeR / FieldStep);
                for (int i = 0; i < pts.Count; i++)
                {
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

        /// <summary>Altura do chão: o campo único, interpolado nos
        /// mesmos triângulos da malha do terreno (diagonal p00-p11).
        /// Antes do campo existir, cai no SRTM cru.</summary>
        public static float Sample(float x, float z)
        {
            if (_field == null) return RawSample(x, z);
            int n = _fn;
            float fx = Mathf.Clamp((x - _center.x + FieldExt) / FieldStep,
                                   0f, n - 1.001f);
            float fz = Mathf.Clamp((z - _center.z + FieldExt) / FieldStep,
                                   0f, n - 1.001f);
            int ix = (int)fx, iz = (int)fz;
            float tx = fx - ix, tz = fz - iz;
            float h00 = _field[iz * n + ix];
            float h10 = _field[iz * n + ix + 1];
            float h01 = _field[(iz + 1) * n + ix];
            float h11 = _field[(iz + 1) * n + ix + 1];
            // Triângulos da malha: (p00,p01,p11) se tz>=tx, senão
            // (p00,p11,p10) — idêntico ao desenho.
            if (tz >= tx)
                return h00 + (h01 - h00) * tz + (h11 - h01) * tx;
            return h00 + (h10 - h00) * tx + (h11 - h10) * tz;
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
