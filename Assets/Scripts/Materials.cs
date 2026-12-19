using System.Collections.Generic;
using UnityEngine;

namespace GemeoDigital
{
    /// <summary>
    /// Materiais PBR compartilhados do projeto inteiro (v0.5).
    /// Poucos materiais = poucos draw calls no celular. Todos usam o
    /// shader próprio GemeoDigital/VertexColorPBR (Built-in RP,
    /// iluminação Standard com sombras de verdade): a cor por vértice
    /// multiplica a textura albedo CC0 do ambientCG (Resources/Textures),
    /// com normal map e roughness onde há. Valores calibrados para
    /// color space Linear + grade ACES do shader (ver o topo do
    /// VertexColorPBR.shader para o contrato de cor sRGB/linear).
    ///
    /// Texturas (ambientCG, licença CC0 1.0):
    ///   asphalt  = Asphalt031      concrete = Concrete034
    ///   tiles    = RoofingTiles006 (telha cerâmica)
    ///   plaster  = Plaster001      grass    = Grass005
    ///   dirt     = Ground106       bark     = Bark001
    ///   cobble   = PavingStones070 (paralelepípedo)
    /// Sufixo N = normal map (OpenGL), R = roughness.
    /// Nenhuma imagem do Google Street View é usada (os termos do
    /// Google proíbem derivar obra das imagens) — só estilo genérico
    /// do interior baiano com textura livre.
    /// </summary>
    public static class MaterialFactory
    {
        private static readonly Dictionary<string, Material> Cache =
            new Dictionary<string, Material>();
        private static Shader _pbrShader;
        private static bool _shaderSearched;

        private static Shader PbrShader
        {
            get
            {
                if (!_shaderSearched)
                {
                    _shaderSearched = true;
                    // Resources primeiro: garante que o shader entra no
                    // build (Shader.Find sozinho pode ser removido).
                    _pbrShader = Resources.Load<Shader>("Shaders/VertexColorPBR");
                    if (_pbrShader == null)
                        _pbrShader = Shader.Find("GemeoDigital/VertexColorPBR");
                    if (_pbrShader == null)
                        _pbrShader = Resources.Load<Shader>("Shaders/VertexColorLit");
                    if (_pbrShader == null)
                        _pbrShader = Shader.Find("GemeoDigital/VertexColorLit");
                    if (_pbrShader == null)
                        _pbrShader = Shader.Find("Sprites/Default");
                }
                return _pbrShader;
            }
        }

        private static Texture2D Tex(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            Texture2D tex = Resources.Load<Texture2D>("Textures/" + name);
            if (tex != null)
            {
                tex.wrapMode = TextureWrapMode.Repeat;
                // Aniso 16 + mip bias negativo: rua/chão em ângulo
                // rasante nítido até longe (gráfico máximo, ordem
                // do João; o Adreno 618 aguenta a banda extra).
                tex.anisoLevel = 16;
                tex.mipMapBias = -0.30f;
            }
            return tex;
        }

        private static Material Get(string key, string albedo, string normal,
                                    string rough, float gloss, float metallic,
                                    Color tint, float emission = 0f,
                                    bool twoSided = true, float bump = 1f,
                                    float ripple = 0f)
        {
            Material mat;
            if (Cache.TryGetValue(key, out mat)) return mat;
            mat = new Material(PbrShader);
            mat.name = "Gemeo_" + key;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            Texture2D alb = Tex(albedo);
            if (alb != null && mat.HasProperty("_MainTex"))
                mat.SetTexture("_MainTex", alb);
            Texture2D nrm = Tex(normal);
            if (nrm != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", nrm);
                mat.SetFloat("_BumpScale", bump);
            }
            Texture2D rgh = Tex(rough);
            if (rgh != null && mat.HasProperty("_RoughMap"))
            {
                mat.SetTexture("_RoughMap", rgh);
                mat.SetFloat("_RoughOn", 1f);
            }
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", gloss);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_EmissionStrength"))
                mat.SetFloat("_EmissionStrength", emission);
            if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", twoSided ? 0 : 2);
            if (ripple > 0f && mat.HasProperty("_Ripple"))
                mat.SetFloat("_Ripple", ripple);
            Cache[key] = mat;
            return mat;
        }

        private static readonly Color White = new Color(1f, 1f, 1f);

        // Ruas e chão
        public static Material Asphalt
        {
            // Gloss > 1 porque multiplica (1-roughness): sem isso o
            // asfalto ficava fosco morto, sem o brilho de sol rasante.
            get { return Get("Asphalt", "asphalt", "asphaltN", "asphaltR",
                             1.55f, 0f, new Color(0.98f, 0.98f, 1.0f),
                             0f, true, 0.85f); }
        }
        /// <summary>Paralelepípedo claro e gasto das ruas residenciais.</summary>
        public static Material Cobble
        {
            get { return Get("Cobble", "cobble", "cobbleN", null,
                             0.34f, 0f, new Color(1.03f, 0.99f, 0.92f),
                             0f, true, 1.1f); }
        }
        public static Material Dirt
        {
            get { return Get("Dirt", "dirt", "dirtN", null,
                             0.12f, 0f, new Color(1.02f, 0.98f, 0.92f)); }
        }
        public static Material Concrete
        {
            get { return Get("Concrete", "concrete", "concreteN", null,
                             0.24f, 0f, new Color(1.0f, 0.99f, 0.96f)); }
        }
        public static Material TerrainGrass
        {
            get { return Get("TerrainGrass", "grass", "grassN", "grassR",
                             0.50f, 0f, new Color(0.98f, 1.0f, 0.95f),
                             0f, true, 0.55f); }
        }
        public static Material Water
        {
            // Água: dielétrica, smoothness altíssima (espelho do
            // céu pelo ReflectionProbe) + ondulação procedural no
            // shader (_Ripple) para o brilho do sol dançar.
            get { return Get("Water", null, null, null, 0.95f, 0f,
                             new Color(0.65f, 0.85f, 0.95f),
                             0f, true, 1f, 1f); }
        }

        // Construções
        public static Material Plaster
        {
            get { return Get("Plaster", "plaster", "plasterN", null,
                             0.20f, 0f, White, 0f, true, 0.65f); }
        }
        public static Material RoofTiles
        {
            get { return Get("RoofTiles", "tiles", "tilesN", "tilesR",
                             1.15f, 0f, new Color(1.05f, 0.97f, 0.92f)); }
        }
        public static Material Bark
        {
            get { return Get("Bark", "bark", "barkN", null,
                             0.12f, 0f, White); }
        }

        // Genéricos / carros
        /// <summary>Fachadas do atlas procedural (v0.7): albedo
        /// 2048² com janela/porta/placa/sujeira assadas + normal e
        /// roughness derivados (vidro reflete, reboco fosco). Um
        /// material só para todas as casas/comércios/prédios.
        /// _Glossiness é multiplicador do mapa de roughness.</summary>
        public static Material Facade
        {
            get
            {
                Material mat;
                if (Cache.TryGetValue("Facade", out mat)) return mat;
                mat = new Material(PbrShader);
                mat.name = "Gemeo_Facade";
                if (mat.HasProperty("_Color"))
                    mat.SetColor("_Color", White);
                if (mat.HasProperty("_MainTex"))
                    mat.SetTexture("_MainTex", FacadeAtlas.Albedo);
                if (mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", FacadeAtlas.NormalMap);
                    mat.SetFloat("_BumpScale", 1.15f);
                }
                if (mat.HasProperty("_RoughMap"))
                {
                    mat.SetTexture("_RoughMap",
                                   FacadeAtlas.RoughnessMap);
                    mat.SetFloat("_RoughOn", 1f);
                }
                if (mat.HasProperty("_Glossiness"))
                    mat.SetFloat("_Glossiness", 1.0f);
                if (mat.HasProperty("_Metallic"))
                    mat.SetFloat("_Metallic", 0f);
                if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", 0);
                Cache["Facade"] = mat;
                return mat;
            }
        }

        /// <summary>Cor por vértice pura, fosco (detalhes, copas, fios).</summary>
        public static Material Plain
        {
            get { return Get("Plain", null, null, null, 0.32f, 0f, White,
                             0f, true); }
        }
        /// <summary>Compatibilidade com o código v0.1.</summary>
        public static Material VertexColor { get { return Plain; } }

        /// <summary>Pintura de carro: verniz dielétrico (metallic
        /// quase zero — metallic alto tinge o reflexo e mata o
        /// difuso, vira "bala"), smoothness alta para o reflexo do
        /// céu/probe e o ponto de brilho do sol.</summary>
        public static Material CarPaint
        {
            get { return Get("CarPaint", null, null, null, 0.92f, 0.05f, White); }
        }
        /// <summary>Vidro opaco reflexivo (janela de prédio,
        /// vitrine e fallback do vidro de carro): metallic alto =
        /// espelho tingido do céu, como janela de dia vista da rua.</summary>
        public static Material Glass
        {
            get { return Get("Glass", null, null, null, 0.96f, 0.85f,
                             new Color(0.62f, 0.72f, 0.82f)); }
        }
        public static Material Wheel
        {
            get { return Get("Wheel", null, null, null, 0.50f, 0.25f, White); }
        }
        /// <summary>Janelas acesas, postes e faróis: a emissão é
        /// multiplicada pelo fator de noite global (0 dia, 1 noite).</summary>
        public static Material Emissive
        {
            get { return Get("Emissive", null, null, null, 0.40f, 0f, White,
                             2.4f, true); }
        }

        // Capim alphaTest (textura procedural)
        private static Material _foliage;
        public static Material Foliage
        {
            get
            {
                if (_foliage != null) return _foliage;
                Shader shader = Resources.Load<Shader>("Shaders/FoliageCutout");
                if (shader == null) shader = Shader.Find("GemeoDigital/FoliageCutout");
                if (shader == null)
                {
                    _foliage = Plain;
                    return _foliage;
                }
                _foliage = new Material(shader);
                _foliage.name = "Gemeo_Foliage";
                _foliage.SetTexture("_MainTex", MakeGrassBladeTexture());
                if (_foliage.HasProperty("_Cutoff"))
                    _foliage.SetFloat("_Cutoff", 0.38f);
                if (_foliage.HasProperty("_Glossiness"))
                    _foliage.SetFloat("_Glossiness", 0.08f);
                if (_foliage.HasProperty("_Color"))
                    _foliage.SetColor("_Color",
                        new Color(1.02f, 1.0f, 0.94f));
                return _foliage;
            }
        }

        // Nuvens billboard (textura procedural)
        private static Material _cloud;
        public static Material Cloud
        {
            get
            {
                if (_cloud != null) return _cloud;
                Shader shader = Resources.Load<Shader>("Shaders/CloudBillboard");
                if (shader == null) shader = Shader.Find("GemeoDigital/CloudBillboard");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                _cloud = new Material(shader);
                _cloud.name = "Gemeo_Cloud";
                _cloud.SetTexture("_MainTex", MakeCloudTexture());
                return _cloud;
            }
        }

        /// <summary>Cor da nuvem pela hora. Recebe sRGB (como o
        /// Bootstrap autora) e entrega linear ao shader, cuja
        /// propriedade _Color é Vector (sem conversão automática).</summary>
        public static void SetCloudTint(Color tint)
        {
            Material mat = Cloud;
            if (!mat.HasProperty("_Color")) return;
            Color linear = tint.linear;
            mat.SetVector("_Color",
                new Vector4(linear.r, linear.g, linear.b, tint.a));
        }

        /// <summary>Grade global da cena (exposição + saturação)
        /// aplicado no finalcolor de todos os shaders próprios.
        /// O Bootstrap ajusta pela hora real da Bahia.</summary>
        public static void SetGrade(float exposure, float saturation)
        {
            Shader.SetGlobalFloat("_GemeoExposure", exposure);
            Shader.SetGlobalFloat("_GemeoSaturation", saturation);
        }

        /// <summary>0 = dia (emissivos apagados), 1 = noite (acesos).</summary>
        public static void SetNightFactor(float factor)
        {
            Shader.SetGlobalFloat("_GemeoNightFactor", Mathf.Clamp01(factor));
        }

        /// <summary>Compatibilidade: o shader antigo (fallback) usa o
        /// sol global; o PBR usa a DirectionalLight de verdade.</summary>
        public static void SetSun(Vector3 sunDirection, Color sunColor,
                                  Color ambient)
        {
            Shader.SetGlobalVector("_GemeoSunDir", sunDirection.normalized);
            Shader.SetGlobalColor("_GemeoSunColor", sunColor);
            Shader.SetGlobalColor("_GemeoAmbient", ambient);
        }

        // ---------------- texturas procedurais ----------------

        /// <summary>Tufo de capim: lâminas finas desenhadas em código
        /// (alphaTest). Verde na base, ponta mais seca.</summary>
        private static Texture2D MakeGrassBladeTexture()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color(0f, 0f, 0f, 0f);
            var rng = new System.Random(4242);
            for (int blade = 0; blade < 110; blade++)
            {
                float baseX = 8f + (float)rng.NextDouble() * (size - 16);
                float height = size * (0.45f + (float)rng.NextDouble() * 0.55f);
                float lean = ((float)rng.NextDouble() - 0.5f) * 34f;
                float dry = (float)rng.NextDouble();
                for (int y = 0; y < (int)height; y++)
                {
                    float t = y / height;
                    int x = Mathf.RoundToInt(baseX + lean * t * t);
                    int width = t < 0.75f ? 2 : 1;
                    Color c = Color.Lerp(
                        new Color(0.16f, 0.38f, 0.14f),
                        new Color(0.55f, 0.58f, 0.28f),
                        Mathf.Clamp01(t * 0.7f + dry * 0.45f));
                    c.a = 1f;
                    for (int dx = 0; dx < width; dx++)
                    {
                        int px = x + dx;
                        if (px >= 0 && px < size)
                            pixels[y * size + px] = c;
                    }
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.anisoLevel = 2;
            return tex;
        }

        /// <summary>Cúmulo: manchas suaves de ruído (value noise em
        /// camadas), base mais plana e topo arredondado.</summary>
        private static Texture2D MakeCloudTexture()
        {
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color[size * size];
            // Grade de ruído determinística
            var rng = new System.Random(777);
            float[,] noise = new float[33, 33];
            for (int y = 0; y < 33; y++)
                for (int x = 0; x < 33; x++)
                    noise[x, y] = (float)rng.NextDouble();
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float v = y / (float)size;
                    float n = Fbm(noise, u, v);
                    // Forma: elipse larga, base achatada
                    float dx = (u - 0.5f) * 2f;
                    float dy = (v - 0.42f) * 2.6f;
                    float shape = 1f - (dx * dx + dy * dy);
                    float density = Mathf.Clamp01(shape * 1.25f + (n - 0.5f) * 0.95f);
                    float alpha = Mathf.Clamp01((density - 0.16f) * 2.6f) * 0.94f;
                    // Volume: base sombreada e azulada (luz do céu),
                    // topo branco de sol; o ruído quebra a uniformidade.
                    float shade = 0.68f + 0.34f * v + (n - 0.5f) * 0.16f;
                    pixels[y * size + x] = new Color(
                        shade * 0.97f, shade * 0.99f, shade * 1.05f, alpha);
                }
            tex.SetPixels(pixels);
            tex.Apply(true);
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        private static float Fbm(float[,] noise, float u, float v)
        {
            float sum = 0f, amp = 0.55f, freq = 4f;
            for (int octave = 0; octave < 4; octave++)
            {
                sum += amp * SampleNoise(noise, u * freq, v * freq);
                amp *= 0.5f;
                freq *= 2f;
            }
            return sum;
        }

        private static float SampleNoise(float[,] noise, float x, float y)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float tx = x - ix, ty = y - iy;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            int x0 = ((ix % 32) + 32) % 32, x1 = (x0 + 1) % 32;
            int y0 = ((iy % 32) + 32) % 32, y1 = (y0 + 1) % 32;
            float a = Mathf.Lerp(noise[x0, y0], noise[x1, y0], tx);
            float b = Mathf.Lerp(noise[x0, y1], noise[x1, y1], tx);
            return Mathf.Lerp(a, b, ty);
        }
    }
}
