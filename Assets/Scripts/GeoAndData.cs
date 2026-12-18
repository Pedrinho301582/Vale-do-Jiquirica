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
    /// Altura do terreno da cidade atual (bilinear na grade SRTM).
    /// O centro da cidade vale 0 e os morros sobem/descem a partir daí,
    /// então ruas, casas, carros e jogador seguem o relevo de verdade
    /// sem a cidade inteira flutuar a 200+ m do plano base.
    /// Fora da grade (ou sem dados) devolve a borda / 0.
    /// </summary>
    public static class TerrainHeight
    {
        private static ElevationData _data;
        private static Vector3 _center;

        public static bool HasData { get { return _data != null; } }
        public static ElevationData Data { get { return _data; } }
        public static Vector3 Center { get { return _center; } }

        public static void Set(ElevationData data)
        {
            _data = (data != null && data.h != null && data.n > 1 &&
                     data.h.Length >= data.n * data.n) ? data : null;
            if (_data != null)
                _center = GeoMath.ToLocal(_data.centerLat, _data.centerLon, 0f);
        }

        public static void Clear() { _data = null; }

        public static float Sample(float x, float z)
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
