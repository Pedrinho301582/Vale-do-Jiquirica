using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.Networking;

namespace GemeoDigital
{
    /// <summary>
    /// Ponto de entrada do gêmeo digital (v0.7, "como na vida real").
    /// Funciona mesmo abrindo uma cena completamente vazia e
    /// apertando Play: cria câmera/jogador, céu próprio com cúmulos
    /// (shader em Resources, nunca removido do build), sol com
    /// sombras de verdade seguindo a hora real da Bahia e
    /// acompanhando o jogador, ambiente trilight, ReflectionProbe,
    /// névoa de horizonte, chão base da região, HUD, tráfego e
    /// carrega o Vale inteiro para viajar de verdade: estradas de
    /// ligação reais entre as cinco cidades (EstradasSystem),
    /// terreno regional e as cidades detalhadas por streaming —
    /// a vizinha carrega ao aproximar e a distante descarrega,
    /// mantendo posição e continuidade do jogador/ônibus. Sem
    /// atalho de viagem: para chegar a outra cidade, viaja-se
    /// pela estrada, como na vida real (ordem do João).
    ///
    /// v0.7: padrão é qualidade MÁXIMA (Alta) — resolução cheia do
    /// aparelho, sombras 4096 a 340 m, MSAA 4x, HDR, névoa longe.
    /// Ordem do João: "Não quero leve. Eu quero tudo como na vida
    /// real." O Leve continua só como opção nos Ajustes.
    /// v0.8 (foto da Rua Moisés Lima, Mutuípe): meio-dia baiano de
    /// verdade — zênite azul profundo saturado, horizonte azul claro
    /// sem lavar, cúmulos brancos volumosos de base sombreada, sol
    /// branco quente alto (sombra curta) e névoa azulada. Um fator
    /// de meio-dia (elevação real do sol) mistura esse ramo só no
    /// miolo do dia; manhã, entardecer dourado e noite ficam como
    /// estavam. A hora real da Bahia continua mandando.
    /// Clima (v0.8): céu limpo/nublado/chuva por blocos de 3 h do
    /// relógio da Bahia (determinístico, transição suave), com
    /// chuva de partículas, céu cinzento, névoa mais perto e
    /// asfalto molhado reflexivo que seca aos poucos depois.
    /// SetWeatherOverride permite alternar na mão (botão futuro).
    /// Luz: assinatura de fim de tarde dourado SEM abandonar a hora
    /// real da Bahia — o sol segue o relógio, mas a elevação visual
    /// é comprimida (sombras mais longas o dia todo), a cor do sol
    /// e o grade puxam para foto quente e o dourado entra mais cedo
    /// à tarde. À noite continua noite de verdade.
    ///
    /// Cor (v0.5): tudo calibrado para color space Linear (forçado
    /// pelo PreBuildNuvem — sem ProjectSettings.asset no repo, o
    /// build caía no Gamma padrão e saía lavado). Cores autoradas
    /// aqui em sRGB são convertidas com Srgb(); o grade ACES +
    /// saturação dos shaders faz o papel de tone mapping barato.
    ///
    /// Pipeline: Built-in RP bem configurado (decisão da v0.3 — migrar
    /// para URP sem editor para validar arriscaria o primeiro Play;
    /// o passo a passo da migração futura está no README).
    /// </summary>
    public class Bootstrap : MonoBehaviour
    {
        public static Bootstrap Instance { get; private set; }

        public PlayerController Player { get; private set; }
        public int CurrentCityIndex { get; private set; }
        public bool IsLoading { get; private set; }
        /// <summary>Cidade detalhada entrando pelo streaming da
        /// viagem (nome p/ HUD) e progresso 0..1 da construcao
        /// fatiada; vazio/0 quando nenhuma esta carregando.</summary>
        public string StreamingCityName { get; private set; }
        public float StreamingProgress { get; private set; }
        public bool IsStreamingCity
        { get { return !string.IsNullOrEmpty(StreamingCityName); } }
        public string BahiaTimeText { get; private set; }
        public string NearestPoiText { get; private set; }
        public string InfoLine { get; private set; }
        public bool SchoolBusNearby { get; private set; }
        // Dados da cidade carregada mais perto, expostos para o
        // celular do jogo (app Mapa/Mensagens) e para o tráfego.
        // Na estrada longe de cidade carregada, vem null.
        public List<RoadPath> CurrentRoads
        {
            get
            {
                CityBuildResult city = NearestLoadedCity();
                return city != null ? city.DrivableRoads : null;
            }
        }
        public List<PoiInfo> CurrentPois
        {
            get
            {
                CityBuildResult city = NearestLoadedCity();
                return city != null ? city.Pois : null;
            }
        }
        /// <summary>Onde o jogador está, para HUD/celular: nome da
        /// cidade no perímetro urbano, código da rodovia na estrada.</summary>
        public string LocationTitle { get; private set; }
        /// <summary>Dentro do perímetro urbano da cidade mais perto.</summary>
        public bool InCityArea { get; private set; }
        public bool IsCityLoaded(int index)
        {
            return _cities.ContainsKey(index);
        }
        public int LoadedCityCount { get { return _cities.Count; } }
        /// <summary>Posição que o mundo acompanha: o ônibus
        /// dirigindo, senão o jogador a pé.</summary>
        public Vector3 FocusPosition
        {
            get
            {
                if (DriveSystem.IsDriving) return DriveSystem.BusPosition;
                return Player != null ? Player.transform.position
                                      : Vector3.zero;
            }
        }
        public Vector3 CityCenter { get; private set; }
        public TrafficSystem Traffic { get { return _traffic; } }
        public Camera MainCamera { get { return _camera; } }
        public string CurrentCityName
        {
            get { return CityCatalog.Cities[CurrentCityIndex].Name; }
        }
        /// <summary>Hora real da Bahia em fração (ex.: 15.5 = 15h30).</summary>
        public float BahiaHourValue { get; private set; }
        public string BahiaDateText { get; private set; }
        /// <summary>madrugada/manhã/tarde/entardecer/noite (hora real).</summary>
        public string DayPeriodText { get; private set; }
        /// <summary>céu limpo / nublado / chuva (clima atual).</summary>
        public string WeatherText { get; private set; }
        public bool IsRaining { get; private set; }

        /// <summary>Leve (padrão Android/Moto G60) / Normal / Alta.</summary>
        public QualityLevel Quality { get; private set; }
        public bool LightQuality { get { return Quality == QualityLevel.Leve; } }
        public string QualityName
        {
            get
            {
                return Quality == QualityLevel.Leve ? "Leve"
                     : Quality == QualityLevel.Normal ? "Normal" : "Alta";
            }
        }

        private TrafficSystem _traffic;
        private EstradasSystem _estradas;
        private VidaMargens _margens;
        // Cidades detalhadas carregadas (streaming da viagem)
        private readonly Dictionary<int, CityBuildResult> _cities =
            new Dictionary<int, CityBuildResult>();
        private readonly HashSet<int> _loadingCities =
            new HashSet<int>();
        // Uma cidade construindo por vez (25/12/2026): duas
        // construcoes no mesmo frame eram o engasgo da viagem.
        private bool _cityBuildBusy;

        /// <summary>Resultado do parse do JSON da cidade feito
        /// numa thread de fundo (25/12/2026): Done volatile
        /// publica Data/Error para a thread do jogo.</summary>
        private class CityParseBox
        {
            public OsmCityData Data;
            public Exception Error;
            public volatile bool Done;
        }
        private bool _worldReady;
        private float _streamTimer;
        private int _trafficCity = -1;
        private int _lifeCity = -1;
        private int _christmasCity = -1;
        private Light _sun;
        private Camera _camera;
        private Material _skyboxMaterial;
        private Material _skyPanoMaterial; // céu do pacote da cidade
        private bool _skyIsGradient; // céu próprio (Resources) vs Procedural
        private ReflectionProbe _probe;
        private float _poiTimer;
        private GameObject _christmasA;
        private GameObject _christmasB;
        private float _christmasTimer;
        private int _nativeWidth, _nativeHeight;
        private int _lastMinute = -1;
        private int _lastProbeHour = -1;
        private Vector3 _probePos;
        private float _probeWet; // umidade quando o probe rendeu
        private float _probeTimer;
        // Performance Android (25/12/2026): sol/ceu/clima mudam
        // devagar (relogio real) e nuvem e billboard longe; rodar
        // a 4 Hz / 20 Hz com dt acumulado e invisivel e tira do
        // frame a busca de fuso, dezenas de SetVector/SetGlobal e
        // 84 LookRotation. Qualidade Alta intacta.
        private float _sunTimer;
        private float _sunDt;
        private float _cloudTimer;
        private float _cloudDt;
        private static TimeZoneInfo _bahiaTz;
        private static bool _bahiaTzTried;

        // Clima (v0.8): 0 limpo .. 1 fechado/chuva forte
        private float _cloudiness;
        private float _rainAmount;
        private float _wetAmount;   // asfalto molhado (seca devagar)
        private float _wetApplied = -1f;
        private int _weatherOverride = -1; // -1 horário, 0/1/2 manual
        private bool _weatherInit;
        private ParticleSystem _rain;

        // Nuvens (cúmulos billboard)
        private readonly List<Transform> _clouds = new List<Transform>();
        private readonly List<float> _cloudSpeeds = new List<float>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoStart()
        {
            if (Instance != null) return;
            if (FindFirstObjectByType<Bootstrap>() != null) return;
            var go = new GameObject("GemeoDigital_Bootstrap");
            go.AddComponent<Bootstrap>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BahiaTimeText = "--:--";
            BahiaDateText = "";
            DayPeriodText = "";
            WeatherText = "céu limpo";
            NearestPoiText = "";
            InfoLine = "";
            StreamingCityName = "";
            StreamingProgress = 0f;
            LocationTitle = "Mutuípe";
            InCityArea = true;
            CityCenter = GeoMath.ToLocal(CityCatalog.Cities[0].Lat,
                                         CityCatalog.Cities[0].Lon, 0f);
            _nativeWidth = Screen.width;
            _nativeHeight = Screen.height;
            // v0.7: abre no MÁXIMO realista (Alta) por padrão, em
            // qualquer aparelho. Só muda se o João trocar nos
            // Ajustes depois da v0.7 (chave nova: a preferência
            // antiga de Leve não segura mais o padrão).
            int saved = PlayerPrefs.GetInt("qualidade_v07", -1);
            Quality = saved < 0 ? QualityLevel.Alta
                : (QualityLevel)Mathf.Clamp(saved, 0, 2);

            CreatePlayer();
            CreateSunAndSky();
            CreateClouds();
            CreateRain();
            CreateReflectionProbe();
            // Terreno regional + rodovias de ligação (streaming) e
            // som ambiente do Vale; os dados entram no LoadWorld.
            _estradas = gameObject.AddComponent<EstradasSystem>();
            // Pontos intermunicipais + gente nas margens (25/12)
            _margens = gameObject.AddComponent<VidaMargens>();
            gameObject.AddComponent<AudioVale>();

            var trafficGo = new GameObject("Trafego");
            trafficGo.transform.SetParent(transform, false);
            _traffic = trafficGo.AddComponent<TrafficSystem>();

            gameObject.AddComponent<GestosToque>(); // gestos no celular, sem botões (26/12/2026)
            gameObject.AddComponent<Hud>();
            gameObject.AddComponent<PhoneHud>(); // celular dentro do jogo
            gameObject.AddComponent<DriveSystem>(); // dirigir o ônibus (v0.6)
            gameObject.AddComponent<WaveHand>();    // acenar, tecla F4 (v0.6)
            gameObject.AddComponent<CityLife>();    // semáforos e pedestres (v0.6)
            ApplyQuality(false);
        }

        /// <summary>Clima manual: -1 = pelo horário da Bahia,
        /// 0 = céu limpo, 1 = nublado, 2 = chuva. Para um botão
        /// futuro nos Ajustes; a transição continua suave.</summary>
        public void SetWeatherOverride(int mode)
        {
            _weatherOverride = Mathf.Clamp(mode, -1, 2);
        }

        /// <summary>Alterna Leve -> Normal -> Alta (Ajustes do celular, F2),
        /// salva a escolha e recarrega a cidade com as novas contagens
        /// de casas/árvores/capim/carros.</summary>
        public void CycleQuality()
        {
            SetQuality((QualityLevel)(((int)Quality + 1) % 3));
        }

        public void SetQuality(QualityLevel quality)
        {
            Quality = quality;
            PlayerPrefs.SetInt("qualidade_v07", (int)quality);
            PlayerPrefs.SetInt("qualidade", (int)quality);
            PlayerPrefs.Save();
            ApplyQuality(true);
        }

        /// <summary>Compatibilidade com a alternância antiga Leve/Normal.</summary>
        public void SetQuality(bool light)
        {
            SetQuality(light ? QualityLevel.Leve : QualityLevel.Normal);
        }

        private void ApplyQuality(bool reloadCity)
        {
            bool leve = Quality == QualityLevel.Leve;
            bool alta = Quality == QualityLevel.Alta;
            // Alta (padrão v0.7): o aparelho entrega o que aguentar,
            // sem teto artificial de 30 fps. Leve mantém 30.
            Application.targetFrameRate = leve ? 30 : 60;

            // Sombras como na vida real no padrão Alta: atlas 4096,
            // 4 cascatas, alcance 340 m — sombra longa e nítida da
            // casa do outro lado da rua, não só do poste ao lado.
            // Normal 2048/200 m; Leve (opção) 1536/110 m.
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = leve
                ? ShadowResolution.High : ShadowResolution.VeryHigh;
            QualitySettings.shadowDistance = leve ? 110f
                : alta ? 340f : 200f;
            QualitySettings.shadowCascades = leve ? 2 : 4;
            QualitySettings.shadowCascade2Split = 0.18f;
            QualitySettings.shadowProjection = ShadowProjection.CloseFit;
            QualitySettings.shadowNearPlaneOffset = 1.6f;
            // MSAA 8x no padrão Alta (4x no Normal): telhado, fio e
            // poste sem serrilhado na resolução cheia. Ordem do
            // João: gráfico máximo, peso de verdade.
            QualitySettings.antiAliasing = leve ? 2 : alta ? 8 : 4;
            QualitySettings.pixelLightCount = 2;
            QualitySettings.anisotropicFiltering = alta
                ? AnisotropicFiltering.ForceEnable
                : AnisotropicFiltering.Enable;
            QualitySettings.lodBias = alta ? 2.0f : leve ? 1.0f : 1.25f;
            QualitySettings.maximumLODLevel = 0;
            QualitySettings.globalTextureMipmapLimit = 0;
            // Sem QualitySettings.asset no repo, não confiar no
            // default do nível de qualidade que o build escolher:
            QualitySettings.realtimeReflectionProbes = true;
            QualitySettings.vSyncCount = 0;
            QualitySettings.softParticles = false;
            QualitySettings.streamingMipmapsActive = false;
            // Upload de textura/mesh do streaming sem alocar buffer
            // novo a cada bloco de cidade/estrada que entra.
            QualitySettings.asyncUploadPersistentBuffer = true;
            // Chuva nao colide com nada: orcamento de raycast de
            // particula baixo nao muda um pixel.
            QualitySettings.particleRaycastBudget = 64;

            if (_camera != null)
            {
                _camera.farClipPlane = leve ? 4200f
                    : alta ? 16000f : 9000f;
                // HDR ligado no padrão: o sol dourado e o céu têm
                // brilho de verdade e o grade ACES faz o ombro.
                // Só o Leve (opção) fica LDR.
                _camera.allowHDR = !leve;
                _camera.allowMSAA = true;
            }
            if (_sun != null)
            {
                _sun.shadows = LightShadows.Soft;
                _sun.shadowStrength = alta ? 0.96f : leve ? 0.90f : 0.94f;
                _sun.shadowCustomResolution = leve ? 1536
                    : alta ? 4096 : 2048;
            }
            if (_probe != null)
                _probe.resolution = leve ? 128 : alta ? 1024 : 256;

            // Névoa de horizonte longe no padrão: o morro aparece
            // inteiro e só some no azul/dourado do céu bem longe.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = leve ? 650f
                : alta ? 1500f : 1100f;
            RenderSettings.fogEndDistance = leve ? 3600f
                : alta ? 13000f : 7600f;

            if (_traffic != null)
                _traffic.CarCount = leve ? 12 : alta ? 48 : 24;

            // Resolução: Alta = cheia do aparelho (sem redução).
            // Normal 900p e Leve 810p continuam como opções.
            if (Application.isMobilePlatform && _nativeHeight > 0)
            {
                int targetHeight = leve ? 810 : alta ? _nativeHeight : 900;
                if (targetHeight < _nativeHeight)
                {
                    int targetWidth = Mathf.RoundToInt(
                        _nativeWidth * (float)targetHeight / _nativeHeight);
                    Screen.SetResolution(targetWidth, targetHeight, true);
                }
                else if (_nativeHeight > 0)
                {
                    Screen.SetResolution(_nativeWidth, _nativeHeight, true);
                }
            }

            if (reloadCity && _worldReady && !IsLoading)
                StartCoroutine(ReloadWorldInPlace());
        }

        private void Start()
        {
            // Base + pacotes (25/12/2026): na primeira abertura o
            // detalhe real das 5 cidades baixa e instala (tela
            // moderna sem botões, retomável) e o mundo só abre com
            // os 2 GB conferidos. Depois, começa em Mutuípe, terra
            // do João, com o Vale inteiro pronto para viajar pelas
            // estradas.
            StartCoroutine(AbrirJogo());
        }

        private IEnumerator AbrirJogo()
        {
            IsLoading = true;
            if (Player != null) Player.enabled = false;
            PhoneHud celular = GetComponent<PhoneHud>();
            if (celular != null) celular.enabled = false;
            InstaladorPacotes instalador =
                gameObject.AddComponent<InstaladorPacotes>();
            yield return instalador.GarantirInstalado();
            // Detalhe compartilhado recém-instalado entra nos
            // materiais e nos ambientes já criados.
            MaterialFactory.RefreshBaseTextures();
            AudioVale audio = GetComponent<AudioVale>();
            if (audio != null) audio.CarregarBaseDetalhe();
            if (celular != null) celular.enabled = true;
            if (Player != null) Player.enabled = true;
            yield return LoadWorldRoutine();
        }

        // ---------------- construção do mundo ----------------

        private void CreatePlayer()
        {
            var playerGo = new GameObject("Jogador");
            playerGo.transform.SetParent(transform, false);

            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(playerGo.transform, false);
            camGo.transform.localPosition = Vector3.zero;
            _camera = camGo.AddComponent<Camera>();
            _camera.nearClipPlane = 0.3f;
            _camera.farClipPlane = 8000f;
            // Auditoria 20/12: 68 graus verticais = ~112 horizontais
            // no celular (20:9), periferia esticada. 62 = ~106, ainda
            // amplo para dirigir, sem deformar a escala das fachadas.
            _camera.fieldOfView = 62f;
            _camera.backgroundColor = Srgb(0.62f, 0.78f, 0.94f);
            _camera.clearFlags = CameraClearFlags.Skybox;
            _camera.allowMSAA = true;
            // Mundo procedural sem occlusion baking: consultar
            // oclusao assada inexistente so custa CPU por frame.
            _camera.useOcclusionCulling = false;
            // Sem pós-processamento: nada de textura de profundidade.
            _camera.depthTextureMode =
                DepthTextureMode.None;
            camGo.AddComponent<AudioListener>();

            Player = playerGo.AddComponent<PlayerController>();
            Vector3 start = GeoMath.ToLocal(CityCatalog.Cities[0].Lat,
                                            CityCatalog.Cities[0].Lon,
                                            Player.EyeHeight);
            Player.PlaceAt(start + new Vector3(0f, 0f, -60f), 0f);
        }

        private void CreateSunAndSky()
        {
            var sunGo = new GameObject("Sol");
            sunGo.transform.SetParent(transform, false);
            _sun = sunGo.AddComponent<Light>();
            _sun.type = LightType.Directional;
            _sun.shadows = LightShadows.Soft;
            _sun.shadowBias = 0.03f;
            // Normal bias contido: sombra grudada no beiral/carro,
            // sem vazar luz embaixo (atlas 4096 segura o acne).
            _sun.shadowNormalBias = 0.28f;
            _sun.shadowNearPlane = 0.5f;
            RenderSettings.sun = _sun;

            // Céu PRÓPRIO em Resources (SkyGradient): gradiente +
            // disco do sol + entardecer dourado + estrelas, sempre
            // presente no build. A v0.4 dependia de
            // Shader.Find("Skybox/Procedural"), que o stripping
            // removia (nenhuma cena/material o referenciava) e o
            // céu virava cor chapada. O Procedural agora é só o
            // segundo fallback (e também entrou nos Always Included
            // Shaders pelo PreBuildNuvem).
            Shader skyShader = Resources.Load<Shader>("Shaders/SkyGradient");
            if (skyShader == null)
                skyShader = Shader.Find("GemeoDigital/SkyGradient");
            if (skyShader != null)
            {
                _skyboxMaterial = new Material(skyShader);
                _skyboxMaterial.name = "CeuDoVale";
                _skyIsGradient = true;
                RenderSettings.skybox = _skyboxMaterial;
            }
            else
            {
                Shader procedural = Shader.Find("Skybox/Procedural");
                if (procedural != null)
                {
                    _skyboxMaterial = new Material(procedural);
                    _skyboxMaterial.name = "CeuProcedural";
                    _skyIsGradient = false;
                    _skyboxMaterial.SetFloat("_SunSize", 0.045f);
                    _skyboxMaterial.SetFloat("_SunSizeConvergence", 6f);
                    _skyboxMaterial.SetFloat("_AtmosphereThickness", 0.85f);
                    _skyboxMaterial.SetFloat("_Exposure", 1.15f);
                    RenderSettings.skybox = _skyboxMaterial;
                }
                else
                {
                    // Último recurso: cor sólida do horizonte (a cena
                    // nunca fica preta) + nuvens.
                    Debug.LogWarning("[GemeoDigital] Nenhum shader de " +
                        "céu encontrado; usando cor de fundo.");
                    if (_camera != null)
                        _camera.clearFlags = CameraClearFlags.SolidColor;
                }
            }

            // Ambiente trilight (cores por hora no UpdateSun) e
            // reflexo padrão vindo do céu, para objeto fora do
            // alcance do ReflectionProbe não ficar sem reflexo.
            RenderSettings.ambientMode =
                UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientIntensity = 1.0f;
            RenderSettings.reflectionIntensity = 1.0f;
            RenderSettings.defaultReflectionMode =
                UnityEngine.Rendering.DefaultReflectionMode.Skybox;
            RenderSettings.defaultReflectionResolution = 256;

            // Grade seguro já no primeiro frame (o UpdateSun refina
            // pela hora real logo em seguida).
            MaterialFactory.SetGrade(1.10f, 1.14f);
            Shader.SetGlobalFloat("_GemeoWarm", 0.45f);
            Shader.SetGlobalFloat("_GemeoMidday", 0f);
            TuneSharedMaterials();
        }

        /// <summary>Brilho de foto nos materiais compartilhados sem
        /// tocar no Materials.cs: asfalto/paralelepípedo ganham
        /// especular rasante (sol batendo na rua, como no fim de
        /// tarde), telha e vidro de prédio ganham reflexo de
        /// ambiente extra. Propriedades novas do VertexColorPBR
        /// (v0.7); se o shader antigo estiver no build, HasProperty
        /// protege e nada quebra.</summary>
        private static void TuneSharedMaterials()
        {
            SetMatFloat(MaterialFactory.Asphalt, "_GrazingBoost", 0.42f);
            SetMatFloat(MaterialFactory.Cobble, "_GrazingBoost", 0.26f);
            SetMatFloat(MaterialFactory.Concrete, "_GrazingBoost", 0.18f);
            SetMatFloat(MaterialFactory.RoofTiles, "_GrazingBoost", 0.22f);
            SetMatFloat(MaterialFactory.Water, "_EnvBoost", 1.1f);
            SetMatFloat(MaterialFactory.Glass, "_EnvBoost", 1.25f);
            SetMatFloat(MaterialFactory.Glass, "_GrazingBoost", 0.30f);
        }

        private static void SetMatFloat(Material mat, string property,
                                        float value)
        {
            if (mat != null && mat.HasProperty(property))
                mat.SetFloat(property, value);
        }

        private void CreateReflectionProbe()
        {
            var probeGo = new GameObject("Reflexos");
            probeGo.transform.SetParent(transform, false);
            _probe = probeGo.AddComponent<ReflectionProbe>();
            _probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            _probe.refreshMode =
                UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            _probe.timeSlicingMode =
                UnityEngine.Rendering.ReflectionProbeTimeSlicingMode
                    .IndividualFaces;
            _probe.resolution = 1024;
            _probe.hdr = true;
            _probe.size = new Vector3(1400f, 700f, 1400f);
            _probe.center = Vector3.zero;
            _probe.intensity = 1.15f;
            _probe.nearClipPlane = 1f;
            // Reflexo e da rua em volta (probe de 1400 m): renderizar
            // 6 faces ate 9 km desenhava a cidade vizinha inteira
            // para um reflexo borrado. 3,2 km mantem morro/ceu.
            _probe.farClipPlane = 3200f;
        }

        private void RefreshProbe()
        {
            if (_probe == null || Player == null) return;
            Vector3 pos = FocusPosition;
            _probe.transform.position = new Vector3(pos.x, pos.y + 25f, pos.z);
            _probePos = _probe.transform.position;
            _probeWet = _wetAmount;
            _probe.RenderProbe();
        }

        /// <summary>Céu com volume (v0.7): cúmulos grandes em duas
        /// camadas (perto, altos e fofos; longe, maiores e mais
        /// baixos no horizonte) + cirros finos bem altos. Cada
        /// cúmulo tem 4 bolhas sobrepostas — silhueta de nuvem de
        /// verdade, não retângulo com textura. O sombreamento
        /// (base cinza-azulada, topo branco, borda dourada perto do
        /// sol) é do CloudBillboard.shader.</summary>
        private void CreateClouds()
        {
            var rng = new System.Random(20261218);
            var cloudRoot = new GameObject("Nuvens");
            cloudRoot.transform.SetParent(transform, false);
            const int cloudCount = 84;
            for (int i = 0; i < cloudCount; i++)
            {
                bool farLayer = i >= 52;
                bool cirrus = i >= 70;
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float radius = cirrus
                    ? 1400f + (float)rng.NextDouble() * 2200f
                    : farLayer
                        ? 1900f + (float)rng.NextDouble() * 1700f
                        : 700f + (float)rng.NextDouble() * 1500f;
                float height = cirrus
                    ? 780f + (float)rng.NextDouble() * 320f
                    : farLayer
                        ? 300f + (float)rng.NextDouble() * 260f
                        : 380f + (float)rng.NextDouble() * 380f;
                float width = cirrus
                    ? 1900f + (float)rng.NextDouble() * 1600f
                    : farLayer
                        ? 760f + (float)rng.NextDouble() * 860f
                        : 460f + (float)rng.NextDouble() * 700f;

                var builder = new MeshBuilder();
                // Cúmulo de meio-dia é quase opaco no miolo (foto):
                // alpha alto; o sombreamento da base é do shader,
                // então o tint por vértice fica perto do branco.
                float alpha = cirrus
                    ? 0.16f + (float)rng.NextDouble() * 0.14f
                    : 0.74f + (float)rng.NextDouble() * 0.26f;
                float shade = 0.96f + (float)rng.NextDouble() * 0.08f;
                float warm = (float)rng.NextDouble() * 0.05f;
                Color tint = new Color(shade, shade - warm * 0.4f,
                                       shade - warm, alpha);
                // base larga e achatada
                builder.AddQuadUv(
                    new Vector3(-0.5f, -0.22f, 0f), new Vector3(0.5f, -0.22f, 0f),
                    new Vector3(0.5f, 0.22f, 0f), new Vector3(-0.5f, 0.22f, 0f),
                    tint, Vector3.back,
                    new Vector2(0f, 0f), new Vector2(1f, 0f),
                    new Vector2(1f, 1f), new Vector2(0f, 1f));
                if (!cirrus)
                {
                    // camada do meio (volume)
                    builder.AddQuadUv(
                        new Vector3(-0.34f, 0.02f, 0.02f),
                        new Vector3(0.32f, 0.02f, 0.02f),
                        new Vector3(0.32f, 0.40f, 0.02f),
                        new Vector3(-0.34f, 0.40f, 0.02f),
                        tint, Vector3.back,
                        new Vector2(0.12f, 0.08f), new Vector2(0.88f, 0.08f),
                        new Vector2(0.88f, 0.96f), new Vector2(0.12f, 0.96f));
                    // lobos laterais baixos (ombros do cúmulo)
                    foreach (float lobeSx in new[] { -1f, 1f })
                    {
                        float lobeX = lobeSx * (0.30f +
                            (float)rng.NextDouble() * 0.10f);
                        float lobeY = 0.10f +
                            (float)rng.NextDouble() * 0.08f;
                        builder.AddQuadUv(
                            new Vector3(lobeX - 0.17f, lobeY - 0.15f, 0.03f),
                            new Vector3(lobeX + 0.17f, lobeY - 0.15f, 0.03f),
                            new Vector3(lobeX + 0.17f, lobeY + 0.15f, 0.03f),
                            new Vector3(lobeX - 0.17f, lobeY + 0.15f, 0.03f),
                            tint, Vector3.back,
                            new Vector2(0.18f, 0.14f), new Vector2(0.82f, 0.14f),
                            new Vector2(0.82f, 0.90f), new Vector2(0.18f, 0.90f));
                    }
                    // três bolhas do topo, deslocadas (cúmulo fofo e
                    // alto, como o da foto do meio-dia)
                    for (int puff = 0; puff < 3; puff++)
                    {
                        float puffX = ((float)rng.NextDouble() - 0.5f) * 0.42f;
                        float puffY = 0.24f + puff * 0.12f +
                                      (float)rng.NextDouble() * 0.06f;
                        float puffW = 0.23f - puff * 0.04f;
                        builder.AddQuadUv(
                            new Vector3(puffX - puffW, puffY - 0.16f, 0.04f + puff * 0.02f),
                            new Vector3(puffX + puffW, puffY - 0.16f, 0.04f + puff * 0.02f),
                            new Vector3(puffX + puffW, puffY + 0.16f, 0.04f + puff * 0.02f),
                            new Vector3(puffX - puffW, puffY + 0.16f, 0.04f + puff * 0.02f),
                            tint, Vector3.back,
                            new Vector2(0.22f, 0.18f), new Vector2(0.78f, 0.18f),
                            new Vector2(0.78f, 0.92f), new Vector2(0.22f, 0.92f));
                    }
                }

                var go = new GameObject(cirrus ? "Cirro_" + i
                                               : "Cumulo_" + i);
                go.transform.SetParent(cloudRoot.transform, false);
                go.transform.position = new Vector3(
                    Mathf.Cos(angle) * radius, height,
                    Mathf.Sin(angle) * radius);
                float squash = cirrus ? 0.10f
                    : farLayer
                        ? 0.85f + (float)rng.NextDouble() * 0.25f
                        : 0.95f + (float)rng.NextDouble() * 0.35f;
                go.transform.localScale =
                    new Vector3(width, width * squash, 1f);
                go.AddComponent<MeshFilter>().sharedMesh = builder.Finish()[0];
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = MaterialFactory.Cloud;
                renderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                _clouds.Add(go.transform);
                _cloudSpeeds.Add(cirrus
                    ? 2.6f + (float)rng.NextDouble() * 2.4f
                    : 1.2f + (float)rng.NextDouble() * 2.2f);
            }
        }

        /// <summary>Chuva de partículas esticadas (v0.8): emissor
        /// segue o jogador, gotas em espaço de mundo (não arrastam
        /// junto ao dirigir), material com shader próprio em
        /// Resources. Sem o shader, simplesmente não chove — o
        /// jogo nunca quebra por causa do clima.</summary>
        private void CreateRain()
        {
            Shader rainShader = Resources.Load<Shader>("Shaders/RainStreak");
            if (rainShader == null)
                rainShader = Shader.Find("GemeoDigital/RainStreak");
            if (rainShader == null) return;
            var rainGo = new GameObject("Chuva");
            rainGo.transform.SetParent(transform, false);
            _rain = rainGo.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = _rain.main;
            main.loop = true;
            // 22/12: vida 1,15 s a 22 m/s = caia 25,3 m e morria
            // a ~2,4 m do chao (na altura da cabeca). 1,5 s chega
            // ao chao em volta do jogador.
            main.startLifetime = 1.5f;
            main.startSpeed = 0f;
            main.startSize = 0.035f;
            main.startColor = new Color(0.75f, 0.85f, 1.0f, 0.38f);
            main.maxParticles = 4000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;
            ParticleSystem.EmissionModule emission = _rain.emission;
            emission.rateOverTime = 0f;
            ParticleSystem.ShapeModule shape = _rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            // Caixa menor + taxa maior: chuva densa perto do
            // jogador em vez de rala num quarteirao inteiro.
            shape.scale = new Vector3(48f, 1f, 48f);
            ParticleSystem.VelocityOverLifetimeModule velocity =
                _rain.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = -3f;   // vento de leste, igual às nuvens
            velocity.y = -22f;
            velocity.z = 0f;
            ParticleSystemRenderer renderer =
                rainGo.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.12f;
            renderer.lengthScale = 2.5f;
            renderer.material = new Material(rainShader);
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _rain.Play();
        }

        private void UpdateClouds(float dt)
        {
            if (Player == null || _camera == null) return;
            Vector3 playerPos = FocusPosition;
            Vector3 camPos = _camera.transform.position;
            for (int i = 0; i < _clouds.Count; i++)
            {
                Transform cloud = _clouds[i];
                Vector3 pos = cloud.position;
                pos.x += _cloudSpeeds[i] * dt; // vento de leste
                // recicla ao redor do jogador (céu infinito barato)
                float dx = pos.x - playerPos.x;
                float dz = pos.z - playerPos.z;
                if (dx > 4200f) pos.x -= 8400f;
                if (dx < -4200f) pos.x += 8400f;
                if (dz > 4200f) pos.z -= 8400f;
                if (dz < -4200f) pos.z += 8400f;
                cloud.position = pos;
                // billboard: encara a câmera mantendo o topo para cima
                Vector3 toCam = camPos - pos;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 1f)
                    cloud.rotation = Quaternion.LookRotation(
                        -toCam.normalized, Vector3.up);
            }
        }

        // ---------------- mundo: estradas + cidades por streaming ----
        //
        // Viagem de verdade (25/12/2026): o Vale inteiro existe —
        // terreno regional, rodovias de ligação reais e as cinco
        // cidades detalhadas carregando ao aproximar (raio de
        // carga) e descarregando longe (raio de descarga, com
        // folga para não piscar na fronteira). Posição, direção,
        // ônibus e relógio continuam; nada de atalho de viagem.

        private float CityLoadRadius
        {
            get
            {
                // Alta comeca a vizinha mais cedo (25/12/2026):
                // a construcao fatiada ganha segundos de estrada
                // p/ terminar antes da chegada, sem baixar detalhe.
                return Quality == QualityLevel.Alta ? 5200f
                    : Quality == QualityLevel.Normal ? 4400f : 4200f;
            }
        }

        private const float CityUnloadRadius = 6000f;

        private CityBuildResult NearestLoadedCity()
        {
            CityBuildResult best = null;
            float bestDist = float.MaxValue;
            Vector3 focus = FocusPosition;
            foreach (KeyValuePair<int, CityBuildResult> pair in _cities)
            {
                Vector3 center = ValeWorld.CityCenter(pair.Key);
                float dx = focus.x - center.x, dz = focus.z - center.z;
                float d = dx * dx + dz * dz;
                if (d < bestDist) { bestDist = d; best = pair.Value; }
            }
            return best;
        }

        private IEnumerator LoadJson(string relativePath,
                                     Action<string> onDone)
        {
            string path = Application.streamingAssetsPath + relativePath;
            string url = path.Contains("://") ? path : "file://" + path;
            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                    onDone(request.downloadHandler.text);
                else
                {
                    Debug.LogError("[GemeoDigital] Não consegui ler " + url +
                                   " : " + request.error);
                    onDone(null);
                }
            }
        }

        /// <summary>Abre o mundo: relevo regional + estradas de
        /// ligação + relevo das cinco cidades, depois Mutuípe
        /// detalhada com o jogador nela.</summary>
        private IEnumerator LoadWorldRoutine()
        {
            IsLoading = true;

            string regionalJson = null;
            yield return LoadJson("/RelevoRegional.json",
                delegate (string text) { regionalJson = text; });
            RelevoRegionalData regional = null;
            if (regionalJson != null)
            {
                try
                {
                    regional = JsonUtility.FromJson<RelevoRegionalData>(
                        regionalJson);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[GemeoDigital] Relevo regional " +
                                     "inválido: " + e.Message);
                }
            }

            string estradasJson = null;
            yield return LoadJson("/EstradasVale.json",
                delegate (string text) { estradasJson = text; });
            EstradasData estradas = null;
            if (estradasJson != null)
            {
                try
                {
                    estradas = JsonUtility.FromJson<EstradasData>(
                        estradasJson);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[GemeoDigital] Estradas inválidas: " +
                                     e.Message);
                }
            }

            // Relevo das cinco cidades registrado desde a abertura:
            // o perfil da rodovia encosta na altura real de cada uma
            // mesmo antes de a cidade detalhada carregar.
            for (int i = 0; i < CityCatalog.Cities.Length; i++)
            {
                CityInfo city = CityCatalog.Cities[i];
                string elevJson = null;
                yield return LoadJson("/Elevation/" + city.Slug + ".json",
                    delegate (string text) { elevJson = text; });
                if (elevJson == null) continue;
                try
                {
                    TerrainHeight.RegisterElevation(
                        JsonUtility.FromJson<ElevationData>(elevJson));
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[GemeoDigital] Relevo inválido de " +
                                     city.Name + ": " + e.Message);
                }
            }

            ValeWorld.Init(regional, estradas);
            if (_estradas != null) _estradas.Init(this);
            if (_margens != null) _margens.Init(this);

            yield return LoadCityRoutine(0, true);
            _worldReady = true;
            IsLoading = false;
            RefreshProbe();
            _lastProbeHour = BahiaNow().Hour;
        }

        /// <summary>Carrega uma cidade detalhada sem mover o
        /// jogador (só a abertura coloca o jogador em Mutuípe).</summary>
        private IEnumerator LoadCityRoutine(int index, bool initialSpawn)
        {
            if (_cities.ContainsKey(index) ||
                _loadingCities.Contains(index))
                yield break;
            _loadingCities.Add(index);
            CityInfo city = CityCatalog.Cities[index];

            string cityJson = null;
            yield return LoadJson("/Cities/" + city.Slug + ".json",
                                  delegate (string text) { cityJson = text; });
            if (cityJson == null)
            {
                _loadingCities.Remove(index);
                yield break;
            }
            // Parse fora da thread principal (25/12/2026): o
            // JsonUtility so roda na thread do jogo e o JSON da
            // cidade vizinha caia inteiro num frame da viagem.
            // O parser proprio e C# puro e roda em fundo; se algo
            // vier fora do formato, cai para o JsonUtility.
            var parseBox = new CityParseBox();
            var parseThread = new Thread(delegate ()
            {
                try { parseBox.Data = CityJsonParser.Parse(cityJson); }
                catch (Exception e) { parseBox.Error = e; }
                parseBox.Done = true;
            });
            parseThread.IsBackground = true;
            parseThread.Start();
            while (!parseBox.Done) yield return null;
            OsmCityData data = parseBox.Data;
            if (data == null)
            {
                if (parseBox.Error != null)
                    Debug.LogWarning("[GemeoDigital] Parser da cidade " +
                        "falhou (" + parseBox.Error.Message +
                        "); tentando JsonUtility.");
                try
                {
                    data = JsonUtility.FromJson<OsmCityData>(cityJson);
                }
                catch (Exception e)
                {
                    Debug.LogError("[GemeoDigital] JSON invalido da " +
                                   "cidade " + city.Name + ": " +
                                   e.Message);
                }
            }
            if (data == null)
            {
                Debug.LogError("[GemeoDigital] JSON inválido da cidade " +
                               city.Name);
                _loadingCities.Remove(index);
                yield break;
            }

            // Pacote de detalhe da cidade (base + pacotes): carrega
            // antes de construir, p/ a cidade ja nascer com as
            // texturas/ambiente/radio dela. Sem pacote, base segue.
            yield return PacotesCidade.Load(city.Slug);

            Vector3 center = ValeWorld.CityCenter(index);
            // Fila unica: espera a cidade anterior terminar de
            // construir antes de comecar esta (sem duas obras no
            // mesmo frame disputando a CPU do Moto G60).
            while (_cityBuildBusy) yield return null;
            _cityBuildBusy = true;
            StreamingCityName = city.Name;
            StreamingProgress = 0f;
            CollisionWorld.ClearCity(index);
            CollisionWorld.InactiveOwner = index;
            CityBuildResult result = null;
            IEnumerator buildSteps = CityBuilder.BuildSteps(data,
                transform, Quality, index,
                delegate (CityBuildResult r) { result = r; },
                delegate (float f) { StreamingProgress = f; });
            // Orcamento por frame: pelo menos um passo, depois
            // so continua enquanto couber em ~6 ms; o resto do
            // frame fica p/ dirigir/olhar sem engasgar. Na
            // abertura (initialSpawn) o orcamento e maior p/ nao
            // atrasar a entrada no jogo.
            float budget = initialSpawn ? 0.050f : 0.006f;
            bool building = true;
            while (building)
            {
                float frameStart = Time.realtimeSinceStartup;
                do
                {
                    building = buildSteps.MoveNext();
                }
                while (building &&
                       Time.realtimeSinceStartup - frameStart < budget);
                if (building) yield return null;
            }
            _cityBuildBusy = false;
            StreamingCityName = "";
            StreamingProgress = 0f;
            if (result == null)
            {
                CollisionWorld.InactiveOwner = -1;
                _loadingCities.Remove(index);
                yield break;
            }
            _cities[index] = result;
            if (result.Root != null) result.Root.SetActive(true);
            // Footprints reais do OSM viram colisão depois do campo
            // de altura existir (base assentada no relevo certo),
            // fatiados por frame com a colisao da cidade ainda
            // inativa: parede so vale quando o registro inteiro
            // termina, nunca pela metade no caminho do jogador.
            CollisionWorld.CurrentOwner = index;
            IEnumerator collisionSteps =
                RegisterBuildingCollisionSteps(data);
            while (collisionSteps.MoveNext()) yield return null;
            CollisionWorld.InactiveOwner = -1;
            // Modelos do pacote da cidade (árvores/mobiliário OBJ)
            // entram depois da colisão: assentados no relevo e fora
            // da planta dos prédios.
            if (PacotesCidade.LoadedSlug == city.Slug)
                PacotesCidade.PlaceModels(center);
            _loadingCities.Remove(index);
            // A construção apontou as listas estáticas para a cidade
            // nova; se o tráfego urbano é de outra cidade, devolve
            // as listas dela (desvio de estacionado/pedestre).
            CityBuildResult trafficResult;
            if (_trafficCity >= 0 && _trafficCity != index &&
                _cities.TryGetValue(_trafficCity, out trafficResult))
            {
                CityBuilder.ParkedCars = trafficResult.ParkedCars;
                CityBuilder.SidewalkObstacles =
                    trafficResult.SidewalkObstacles;
            }
            Debug.Log(string.Format(
                "[GemeoDigital] {0} ({1}): {2} ruas, {3} construções reais, " +
                "{4} casas geradas, {5} águas, {6} lugares nomeados, " +
                "{7} carros estacionados, {8} árvores, {9} postes, " +
                "{10} tufos de capim. Altitude no mundo: {11:0} m.",
                city.Name, QualityName, result.RoadCount,
                result.BuildingCount, result.GeneratedHouseCount,
                result.WaterCount, result.Pois.Count,
                result.ParkedCarCount, result.TreeCount,
                result.PoleCount, result.GrassTuftCount,
                TerrainHeight.BaseOffset(city.Slug)));

            if (initialSpawn && Player != null)
            {
                Vector3 spawn = center + new Vector3(0f, 0f, -70f);
                float groundY = TerrainHeight.Sample(spawn.x, spawn.z);
                Player.PlaceAt(new Vector3(spawn.x,
                                           groundY + Player.EyeHeight,
                                           spawn.z), 0f);
                CurrentCityIndex = index;
                CityCenter = center;
            }
            UpdateStreamingCities(true);
        }

        private void UnloadCity(int index)
        {
            CityBuildResult result;
            if (!_cities.TryGetValue(index, out result)) return;
            _cities.Remove(index);
            if (result.Root != null)
            {
                // Desliga ja (some da tela e do desenho) e destroi
                // os filhos em lotes por frame: Destroy da cidade
                // inteira num frame so tambem engasgava a viagem.
                result.Root.SetActive(false);
                StartCoroutine(DestroyCitySliced(result.Root));
            }
            CollisionWorld.ClearCity(index);
            TerrainHeight.RemoveField(CityCatalog.Cities[index].Slug);
            if (_trafficCity == index)
            {
                _traffic.StopTraffic();
                _trafficCity = -1;
            }
            if (_lifeCity == index)
            {
                CityLife life = GetComponent<CityLife>();
                if (life != null) life.StopLife();
                _lifeCity = -1;
            }
            if (_christmasCity == index)
            {
                _christmasA = null;
                _christmasB = null;
                _christmasCity = -1;
            }
            Debug.Log("[GemeoDigital] " +
                      CityCatalog.Cities[index].Name +
                      " descarregada (longe); a estrada continua.");
        }

        private IEnumerator DestroyCitySliced(GameObject root)
        {
            Transform tr = root.transform;
            while (tr.childCount > 0)
            {
                int batch = Mathf.Min(24, tr.childCount);
                for (int i = 0; i < batch; i++)
                    Destroy(tr.GetChild(tr.childCount - 1).gameObject);
                yield return null;
            }
            Destroy(root);
        }

        /// <summary>Troca de qualidade sem sair do lugar: descarrega
        /// as cidades e os blocos de estrada e reconstrói ao redor
        /// do jogador/ônibus, que não se movem.</summary>
        private IEnumerator ReloadWorldInPlace()
        {
            IsLoading = true;
            var wasLoaded = new List<int>(_cities.Keys);
            foreach (int index in wasLoaded) UnloadCity(index);
            if (_estradas != null) _estradas.RefreshQuality();
            if (_margens != null) _margens.RefreshQuality();
            // Cidade mais perto primeiro, depois as do raio de carga
            Vector3 focus = FocusPosition;
            wasLoaded.Sort(delegate (int a, int b)
            {
                float da = Vector3.Distance(focus,
                                            ValeWorld.CityCenter(a));
                float db = Vector3.Distance(focus,
                                            ValeWorld.CityCenter(b));
                return da.CompareTo(db);
            });
            foreach (int index in wasLoaded)
                yield return LoadCityRoutine(index, false);
            IsLoading = false;
            UpdateStreamingCities(true);
            RefreshProbe();
        }

        /// <summary>Coração do streaming: cidade mais perto, carga/
        /// descarga por distância, tráfego e vida urbana seguindo a
        /// cidade onde o jogador está, título do lugar.</summary>
        private void UpdateStreamingCities(bool force)
        {
            if (!_worldReady && !force) return;
            Vector3 focus = FocusPosition;
            int nearest;
            float distNearest = ValeWorld.DistToNearestCity(
                focus.x, focus.z, out nearest);
            CurrentCityIndex = nearest;
            CityCenter = ValeWorld.CityCenter(nearest);
            InCityArea = distNearest < 2600f;
            if (InCityArea)
                LocationTitle = CityCatalog.Cities[nearest].Name;
            else
            {
                string road = ValeWorld.NearestRoadLabel(focus.x, focus.z);
                LocationTitle = road != null
                    ? road + " — rumo a " +
                      CityCatalog.Cities[nearest].Name
                    : "Zona rural do Vale";
            }

            for (int i = 0; i < CityCatalog.Cities.Length; i++)
            {
                float dist = Vector3.Distance(focus,
                                              ValeWorld.CityCenter(i));
                if (dist < CityLoadRadius && !_cities.ContainsKey(i) &&
                    !_loadingCities.Contains(i))
                    StartCoroutine(LoadCityRoutine(i, false));
                else if (dist > CityUnloadRadius && i != nearest &&
                         _cities.ContainsKey(i))
                    UnloadCity(i);
            }

            // Tráfego/vida urbana da cidade onde o jogador está;
            // no meio da estrada, sem tráfego urbano (o intermunicipal
            // continua nas rodovias).
            bool wantUrban = _cities.ContainsKey(nearest) &&
                             distNearest < 3400f;
            if (wantUrban && _trafficCity != nearest)
                StartUrbanLife(nearest);
            else if (!wantUrban && _trafficCity >= 0 &&
                     Vector3.Distance(focus, ValeWorld.CityCenter(
                         _trafficCity)) > 4600f)
            {
                _traffic.StopTraffic();
                _trafficCity = -1;
                CityLife life = GetComponent<CityLife>();
                if (life != null) life.StopLife();
                _lifeCity = -1;
            }
            if (wantUrban && _christmasCity != nearest &&
                _cities.ContainsKey(nearest))
                CreateChristmasLights(CityCenter, _cities[nearest],
                                      nearest);
        }

        private void StartUrbanLife(int index)
        {
            CityBuildResult result;
            if (!_cities.TryGetValue(index, out result)) return;
            CityInfo city = CityCatalog.Cities[index];
            Vector3 center = ValeWorld.CityCenter(index);
            // Estacionados/obstáculos da cidade certa para o
            // tráfego e o pedestre desviarem
            CityBuilder.ParkedCars = result.ParkedCars;
            CityBuilder.SidewalkObstacles = result.SidewalkObstacles;
            _traffic.CarCount = Quality == QualityLevel.Leve ? 12
                              : Quality == QualityLevel.Alta ? 48 : 24;
            _traffic.StartTraffic(result.DrivableRoads, center,
                                  Player.transform, result.Pois,
                                  city.Name,
                                  Quality == QualityLevel.Alta ? 2 : 1);
            _trafficCity = index;
            CityLife life = GetComponent<CityLife>();
            if (life != null)
                life.StartLife(result.DrivableRoads, center,
                               Player.transform, Quality);
            _lifeCity = index;
        }

        /// <summary>Footprints reais do OSM viram paredes de
        /// colisão (altura = height/levels do OSM, senão ~2
        /// pavimentos). Base um pouco abaixo do chão do relevo
        /// para a parede nunca flutuar numa ladeira.</summary>
        private static IEnumerator RegisterBuildingCollisionSteps(
            OsmCityData data)
        {
            if (data == null || data.buildings == null) yield break;
            var points = new List<Vector3>(16);
            int buildingIndex = 0;
            foreach (OsmBuilding building in data.buildings)
            {
                if (++buildingIndex % 32 == 0) yield return null;
                if (building == null || building.pts == null ||
                    building.pts.Length < 6)
                    continue;
                points.Clear();
                for (int i = 0; i + 1 < building.pts.Length; i += 2)
                    points.Add(GeoMath.ToLocal(building.pts[i],
                                               building.pts[i + 1], 0f));
                if (points.Count < 3) continue;
                float cx = 0f, cz = 0f;
                foreach (Vector3 p in points) { cx += p.x; cz += p.z; }
                cx /= points.Count;
                cz /= points.Count;
                float height = building.height > 1.0
                    ? Mathf.Min((float)building.height, 60f)
                    : building.levels > 0
                        ? (float)building.levels * 3.0f
                        : 5.6f;
                float baseY = TerrainHeight.Sample(cx, cz) - 1.2f;
                CollisionWorld.AddPolygon(points, baseY,
                                          baseY + 1.2f + height);
            }
        }

        // ---------------- sol / hora real / POI próximo ----------------

        private void Update()
        {
            _sunDt += Time.deltaTime;
            _sunTimer -= Time.deltaTime;
            if (_sunTimer <= 0f)
            {
                _sunTimer = 0.25f;
                UpdateSun(_sunDt);
                _sunDt = 0f;
            }
            _cloudDt += Time.deltaTime;
            _cloudTimer -= Time.deltaTime;
            if (_cloudTimer <= 0f)
            {
                _cloudTimer = 0.05f;
                UpdateClouds(_cloudDt);
                _cloudDt = 0f;
            }
            if (_rain != null && Player != null)
                _rain.transform.position = FocusPosition +
                                           Vector3.up * 26f;
            UpdateChristmasLights();
            // Reflexos acompanham o jogador: re-renderiza o probe
            // (fatiado por face) ao andar ~200 m, para o reflexo no
            // carro/vidro ser da rua atual, não da rua do spawn.
            _probeTimer -= Time.deltaTime;
            if (_probeTimer <= 0f)
            {
                _probeTimer = 3f;
                if (_worldReady && Player != null &&
                    (Vector3.Distance(FocusPosition,
                                      _probePos) > 350f ||
                     Mathf.Abs(_wetAmount - _probeWet) > 0.5f))
                    RefreshProbe(); // rua molhou/secou: reflexo novo
            }
            _poiTimer -= Time.deltaTime;
            if (_poiTimer <= 0f)
            {
                _poiTimer = 0.5f;
                UpdateNearestPoi();
                UpdateSchoolBusAlert();
            }
            // Streaming da viagem: cidade vizinha carrega ao
            // aproximar, distante descarrega, sem mover o jogador
            _streamTimer -= Time.deltaTime;
            if (_worldReady && _streamTimer <= 0f)
            {
                _streamTimer = 0.5f;
                UpdateStreamingCities(false);
            }
        }

        private static DateTime BahiaNow()
        {
            // Fuso resolvido uma vez so (25/12/2026): buscar por id
            // a cada chamada era o custo escondido do relogio.
            if (!_bahiaTzTried)
            {
                _bahiaTzTried = true;
                try
                {
                    _bahiaTz = TimeZoneInfo.FindSystemTimeZoneById(
                        "America/Bahia");
                }
                catch (Exception) { _bahiaTz = null; }
            }
            if (_bahiaTz != null)
                return TimeZoneInfo.ConvertTimeFromUtc(
                    DateTime.UtcNow, _bahiaTz);
            return DateTime.UtcNow.AddHours(-3); // Bahia é UTC-3
        }

        private void UpdateSun(float dt)
        {
            DateTime now = BahiaNow();
            BahiaHourValue = now.Hour + now.Minute / 60f + now.Second / 3600f;
            if (now.Minute != _lastMinute)
            {
                _lastMinute = now.Minute;
                BahiaTimeText = now.ToString("HH:mm");
                BahiaDateText = now.ToString("dd/MM/yyyy");
                DayPeriodText = BahiaHourValue < 5f ? "madrugada"
                    : BahiaHourValue < 11.5f ? "manhã"
                    : BahiaHourValue < 17f ? "tarde"
                    : BahiaHourValue < 18.6f ? "entardecer" : "noite";
            }
            if (now.Hour != _lastProbeHour && _worldReady)
            {
                _lastProbeHour = now.Hour;
                RefreshProbe(); // reflexos acompanham a hora
            }
            float hour = now.Hour + now.Minute / 60f + now.Second / 3600f;

            // Sol nasce ~6h, se põe ~18h (aproximação boa para a
            // Bahia) e o RELÓGIO é o real. O viés de foto (v0.7):
            // a elevação visual é comprimida (x0,74, teto ~53°) para
            // a sombra ser longa e desenhada o dia todo, como no
            // fim de tarde do Rodobus — sem virar entardecer falso
            // ao meio-dia: o azimute e o período continuam os da
            // hora de verdade, e à noite é noite.
            float dayFraction = Mathf.Clamp01((hour - 6f) / 12f);
            float realElevation = Mathf.Sin(dayFraction * Mathf.PI) * 72f;
            // Fator de meio-dia (v0.8): 0 de manhã cedo e do meio da
            // tarde em diante, 1 no miolo do dia (~10h-14h). Só ele
            // mistura o céu forte da foto; fora dele, nada muda —
            // entardecer dourado e noite seguem idênticos.
            float middayRaw = Mathf.Clamp01((realElevation - 40f) / 24f);
            float midday = middayRaw * middayRaw *
                           (3f - 2f * middayRaw);
            // A compressão de elevação (sombra longa de foto) afrouxa
            // ao meio-dia: sol alto de verdade e sombra curta embaixo
            // da casa/carro, como na foto do meio-dia baiano.
            float elevation = realElevation *
                              Mathf.Lerp(0.74f, 0.93f, midday);
            float azimuth = Mathf.Lerp(95f, 265f, dayFraction);
            bool isDay = hour > 5.7f && hour < 18.4f;
            float sunAmount = isDay
                ? Mathf.Clamp01(Mathf.Sin(dayFraction * Mathf.PI) * 1.6f)
                : 0f;
            // Dourado entra mais cedo e sai mais tarde: às 15h já
            // há um banho quente leve; 16h30 é foto dourada.
            float golden = isDay
                ? 1f - Mathf.Clamp01(elevation / 47f) : 0f;
            golden = Mathf.Pow(golden, 1.25f);
            float nightFactor = 1f - Mathf.Clamp01(sunAmount * 2.2f);
            // Calor do grade: base quente de dia + dourado nas
            // bordas. Os shaders usam _GemeoWarm no grade.
            // Calor do grade some ao meio-dia (o azul da foto não é
            // lavado pelo quente); nas bordas do dia, como antes.
            float warm = isDay
                ? Mathf.Lerp(0.38f + 0.62f * golden, 0.10f, midday)
                : 0.05f;

            // Clima do bloco de 3 h (determinístico pelo relógio da
            // Bahia) ou manual; transição suave de ~1 min.
            float cloudTarget, rainTarget;
            if (_weatherOverride >= 0)
            {
                cloudTarget = _weatherOverride == 0 ? 0f
                            : _weatherOverride == 1 ? 0.85f : 1f;
                rainTarget = _weatherOverride == 2 ? 1f : 0f;
            }
            else
            {
                float seed = now.Year * 1000f + now.DayOfYear * 8f +
                             now.Hour / 3;
                float roll = Mathf.Sin(seed * 12.9898f) * 43758.5453f;
                roll -= Mathf.Floor(roll);
                rainTarget = roll < 0.12f ? 1f : 0f;
                cloudTarget = roll < 0.12f ? 1f
                            : roll < 0.40f ? 0.85f : 0f;
            }
            if (!_weatherInit)
            {
                // Abre já no clima do bloco (sem rampa na entrada);
                // a transição suave vale para as trocas seguintes.
                _weatherInit = true;
                _cloudiness = cloudTarget;
                _rainAmount = rainTarget;
                _wetAmount = rainTarget;
            }
            float weatherDt = dt;
            _cloudiness = Mathf.MoveTowards(_cloudiness, cloudTarget,
                                            weatherDt * 0.02f);
            _rainAmount = Mathf.MoveTowards(_rainAmount, rainTarget,
                                            weatherDt * 0.03f);
            _wetAmount = _rainAmount > _wetAmount
                ? Mathf.MoveTowards(_wetAmount, _rainAmount,
                                    weatherDt * 0.05f)
                : Mathf.MoveTowards(_wetAmount, 0f, weatherDt * 0.004f);
            IsRaining = _rainAmount > 0.25f;
            WeatherText = IsRaining ? "chuva"
                        : _cloudiness > 0.5f ? "nublado" : "céu limpo";

            Quaternion sunRotation = Quaternion.Euler(
                Mathf.Max(elevation, 3f), azimuth, 0f);
            Vector3 sunDir = sunRotation * Vector3.back; // p/ o sol

            // Grade de foto: exposição um pouco acima, saturação
            // viva de câmera de celular boa, calor pela hora.
            float exposure = Mathf.Lerp(
                Mathf.Lerp(Mathf.Lerp(1.10f, 1.16f, golden),
                           1.13f, midday), 0.95f, nightFactor);
            float saturation = Mathf.Lerp(
                Mathf.Lerp(Mathf.Lerp(1.15f, 1.22f, golden),
                           1.20f, midday), 1.02f, nightFactor);
            exposure *= 1f - _cloudiness * 0.12f;
            saturation *= 1f - _cloudiness * 0.35f;
            MaterialFactory.SetGrade(exposure, saturation);
            Shader.SetGlobalFloat("_GemeoWarm", warm);
            Shader.SetGlobalFloat("_GemeoMidday", midday);

            if (_sun != null)
            {
                _sun.transform.rotation = sunRotation;
                // A luz acompanha o jogador (sombras sempre por perto)
                if (Player != null)
                    _sun.transform.position = FocusPosition +
                                              Vector3.up * 120f;
                // Sol forte e quente (HDR + ACES seguram o branco):
                // meio-dia 2,45 levemente quente, bordas do dia
                // laranja-dourado sem perder força (sombra longa
                // precisa de luz para desenhar).
                _sun.intensity = isDay
                    ? Mathf.Lerp(0.55f, 2.45f, Mathf.Pow(sunAmount, 0.65f))
                      * (1f + golden * 0.12f + midday * 0.14f)
                      * (1f - _cloudiness * 0.55f - _rainAmount * 0.25f)
                    : 0.20f;
                float shadowBase = Quality == QualityLevel.Alta ? 0.96f
                                 : Quality == QualityLevel.Leve ? 0.90f
                                 : 0.94f;
                _sun.shadowStrength = shadowBase *
                                      (1f - _cloudiness * 0.60f);
                Color sunDay = Color.Lerp(
                    Color.Lerp(Srgb(1f, 0.52f, 0.26f),
                               Srgb(1f, 0.94f, 0.84f), 1f - golden),
                    Srgb(1f, 0.97f, 0.91f), midday); // branco quente
                _sun.color = isDay ? sunDay : Srgb(0.55f, 0.65f, 0.90f);
            }

            // Céu: zênite azul profundo, horizonte pálido e quente
            // de dia; laranja no entardecer; azul-noite c/ estrelas.
            Color zenith = MixDayGoldenNight(
                Color.Lerp(Srgb(0.15f, 0.37f, 0.83f),
                           Srgb(0.04f, 0.29f, 0.87f), midday),
                Srgb(0.17f, 0.32f, 0.65f),
                Srgb(0.015f, 0.03f, 0.08f), golden, nightFactor);
            Color horizon = MixDayGoldenNight(
                Color.Lerp(Srgb(0.64f, 0.78f, 0.93f),
                           Srgb(0.42f, 0.67f, 0.96f), midday),
                Srgb(1.0f, 0.52f, 0.24f),
                Srgb(0.05f, 0.08f, 0.16f), golden, nightFactor);
            if (_cloudiness > 0.01f)
            {
                Color grayZenith = MixDayGoldenNight(
                    Srgb(0.42f, 0.50f, 0.62f), Srgb(0.38f, 0.42f, 0.58f),
                    Srgb(0.03f, 0.04f, 0.07f), golden, nightFactor);
                Color grayHorizon = MixDayGoldenNight(
                    Srgb(0.66f, 0.71f, 0.78f), Srgb(0.72f, 0.55f, 0.48f),
                    Srgb(0.06f, 0.07f, 0.11f), golden, nightFactor);
                zenith = Color.Lerp(zenith, grayZenith, _cloudiness);
                horizon = Color.Lerp(horizon, grayHorizon, _cloudiness);
            }
            Color ground = MixDayGoldenNight(
                Srgb(0.34f, 0.42f, 0.30f), Srgb(0.42f, 0.31f, 0.22f),
                Srgb(0.02f, 0.03f, 0.03f), golden, nightFactor);
            // Céu panorâmico CC0 do pacote da cidade (leva 2 GB):
            // foto equiretangular com exposição/tinta pela hora real
            // da Bahia; sem pacote, o gradiente próprio continua.
            if (PacotesCidade.SkyTexture != null)
            {
                if (_skyPanoMaterial == null)
                {
                    Shader panoShader = Resources.Load<Shader>(
                        "Shaders/SkyPanoramico");
                    if (panoShader == null)
                        panoShader = Shader.Find(
                            "GemeoDigital/SkyPanoramico");
                    if (panoShader != null)
                    {
                        _skyPanoMaterial = new Material(panoShader);
                        _skyPanoMaterial.name = "CeuPacoteCidade";
                    }
                }
                if (_skyPanoMaterial != null)
                {
                    _skyPanoMaterial.SetTexture(
                        "_MainTex", PacotesCidade.SkyTexture);
                    _skyPanoMaterial.SetFloat("_Exposure",
                        Mathf.Lerp(0.16f, 1.55f,
                                   Mathf.Clamp01(sunAmount * 1.6f)));
                    Color tint = MixDayGoldenNight(
                        new Color(1f, 1f, 1f),
                        new Color(1.15f, 0.72f, 0.48f),
                        new Color(0.35f, 0.45f, 0.75f),
                        golden, nightFactor);
                    _skyPanoMaterial.SetVector("_Tint", Vec(tint));
                    _skyPanoMaterial.SetVector(
                        "_HorizonColor", Vec(horizon));
                    _skyPanoMaterial.SetVector(
                        "_GroundColor", Vec(ground));
                    _skyPanoMaterial.SetFloat(
                        "_StarAmount", nightFactor);
                    if (RenderSettings.skybox != _skyPanoMaterial)
                        RenderSettings.skybox = _skyPanoMaterial;
                }
            }
            else if (_skyboxMaterial != null &&
                     RenderSettings.skybox != _skyboxMaterial)
                RenderSettings.skybox = _skyboxMaterial;
            if (_skyboxMaterial != null && _skyIsGradient)
            {
                _skyboxMaterial.SetVector("_ZenithColor", Vec(zenith));
                _skyboxMaterial.SetVector("_HorizonColor", Vec(horizon));
                _skyboxMaterial.SetVector("_GroundColor", Vec(ground));
                Color sunDisc = (isDay
                    ? Color.Lerp(
                        Color.Lerp(Srgb(1f, 0.40f, 0.15f),
                                   Srgb(1f, 0.93f, 0.82f), 1f - golden),
                        Srgb(1f, 0.98f, 0.94f), midday)
                    : Srgb(0.70f, 0.80f, 1.0f))
                    * (isDay ? 7f + midday * 2f : 0.8f);
                _skyboxMaterial.SetVector("_SunColor", Vec(sunDisc));
                _skyboxMaterial.SetVector("_SunDirection",
                    new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
                _skyboxMaterial.SetFloat("_StarAmount", nightFactor);
                if (_skyboxMaterial.HasProperty("_GoldenAmount"))
                    _skyboxMaterial.SetFloat("_GoldenAmount", golden);
                if (_skyboxMaterial.HasProperty("_MiddayAmount"))
                    _skyboxMaterial.SetFloat("_MiddayAmount", midday);
            }
            else if (_skyboxMaterial != null)
            {
                // Fallback Skybox/Procedural (só se o céu próprio faltar)
                _skyboxMaterial.SetColor("_SkyTint", zenith);
                _skyboxMaterial.SetColor("_GroundColor", ground);
                _skyboxMaterial.SetFloat("_Exposure",
                    isDay ? Mathf.Lerp(0.85f, 1.3f, sunAmount) : 0.35f);
                _skyboxMaterial.SetFloat("_AtmosphereThickness",
                    isDay ? Mathf.Lerp(1.7f, 0.8f, sunAmount) : 0.4f);
            }
            if (_camera != null)
                _camera.backgroundColor =
                    GradeColor(horizon, exposure, saturation, warm);

            // Ambiente trilight CONTIDO (sem lavar): sombra recebe
            // azul do céu, lateral recebe calor do horizonte, chão
            // devolve verde-marrom. Contraste de foto, não de névoa.
            RenderSettings.ambientSkyColor = MixDayGoldenNight(
                Color.Lerp(Srgb(0.40f, 0.53f, 0.78f),
                           Srgb(0.34f, 0.52f, 0.86f), midday),
                Srgb(0.34f, 0.41f, 0.64f),
                Srgb(0.10f, 0.14f, 0.24f), golden, nightFactor);
            RenderSettings.ambientEquatorColor = MixDayGoldenNight(
                Color.Lerp(Srgb(0.54f, 0.53f, 0.50f),
                           Srgb(0.50f, 0.56f, 0.62f), midday),
                Srgb(0.74f, 0.53f, 0.38f),
                Srgb(0.08f, 0.10f, 0.15f), golden, nightFactor);
            RenderSettings.ambientGroundColor = MixDayGoldenNight(
                Srgb(0.36f, 0.41f, 0.28f), Srgb(0.42f, 0.32f, 0.23f),
                Srgb(0.05f, 0.06f, 0.07f), golden, nightFactor);
            RenderSettings.ambientIntensity =
                0.94f + _cloudiness * 0.08f - _rainAmount * 0.05f;

            // Névoa = horizonte já graduado e aquecido, para o morro
            // longe sumir exatamente na cor do céu.
            Color fogBase = MixDayGoldenNight(
                Color.Lerp(Srgb(0.66f, 0.79f, 0.93f),
                           Srgb(0.50f, 0.71f, 0.96f), midday),
                Srgb(0.99f, 0.62f, 0.40f),
                Srgb(0.04f, 0.06f, 0.11f), golden, nightFactor);
            if (_cloudiness > 0.01f)
                fogBase = Color.Lerp(fogBase,
                    MixDayGoldenNight(Srgb(0.64f, 0.70f, 0.78f),
                                      Srgb(0.70f, 0.55f, 0.48f),
                                      Srgb(0.05f, 0.06f, 0.10f),
                                      golden, nightFactor),
                    _cloudiness);
            RenderSettings.fogColor =
                GradeColor(fogBase, exposure, saturation, warm);
            RenderSettings.reflectionIntensity = Mathf.Lerp(
                Mathf.Lerp(Mathf.Lerp(1.15f, 1.05f, golden),
                           1.25f, midday), 0.4f, nightFactor)
                * (1f - _cloudiness * 0.30f);

            // Nuvens: brancas ao meio-dia, douradas/rosadas no pôr
            // do sol (sRGB aqui; SetCloudTint converte p/ linear).
            Color cloudTint = MixDayGoldenNight(
                Color.Lerp(new Color(1.04f, 1.01f, 0.98f),
                           new Color(1.12f, 1.11f, 1.08f), midday),
                new Color(1.08f, 0.64f, 0.44f),
                new Color(0.16f, 0.20f, 0.32f), golden, nightFactor);
            if (_cloudiness > 0.01f)
                cloudTint = Color.Lerp(cloudTint,
                    new Color(0.60f, 0.64f, 0.70f), _cloudiness * 0.85f);
            cloudTint.a = 0.96f;
            MaterialFactory.SetCloudTint(cloudTint);

            // Janelas/postes/faróis acendem à noite; na chuva de
            // dia o farol acende tambem (lei e costume no Brasil),
            // junto com poste em tempo fechado.
            MaterialFactory.SetNightFactor(Mathf.Max(nightFactor,
                                                     _rainAmount * 0.6f));

            // Sol global p/ shaders simples (fallback, nuvem, capim)
            // Névoa fecha sob nuvem/chuva (escala sobre a base da
            // qualidade, que o ApplyQuality definiu).
            float fogScale = 1f - _cloudiness * 0.25f -
                             _rainAmount * 0.45f;
            bool leveFog = Quality == QualityLevel.Leve;
            bool altaFog = Quality == QualityLevel.Alta;
            RenderSettings.fogStartDistance =
                (leveFog ? 650f : altaFog ? 1500f : 1100f) * fogScale;
            RenderSettings.fogEndDistance =
                (leveFog ? 3600f : altaFog ? 13000f : 7600f) * fogScale;

            // Asfalto molhado reflexivo: verniz de água sobre a rua
            // (reflexo do céu/farol), secando devagar depois da chuva.
            if (Mathf.Abs(_wetAmount - _wetApplied) > 0.02f)
            {
                _wetApplied = _wetAmount;
                float wet = _wetAmount;
                SetMatFloat(MaterialFactory.Asphalt, "_Glossiness",
                            Mathf.Lerp(1.55f, 2.10f, wet));
                SetMatFloat(MaterialFactory.Asphalt, "_EnvBoost",
                            Mathf.Lerp(0f, 0.90f, wet));
                SetMatFloat(MaterialFactory.Asphalt, "_GrazingBoost",
                            Mathf.Lerp(0.42f, 0.85f, wet));
                SetMatFloat(MaterialFactory.Cobble, "_Glossiness",
                            Mathf.Lerp(0.34f, 0.85f, wet));
                SetMatFloat(MaterialFactory.Cobble, "_EnvBoost",
                            Mathf.Lerp(0f, 0.60f, wet));
                SetMatFloat(MaterialFactory.Cobble, "_GrazingBoost",
                            Mathf.Lerp(0.26f, 0.60f, wet));
                SetMatFloat(MaterialFactory.Concrete, "_EnvBoost",
                            Mathf.Lerp(0f, 0.50f, wet));
                SetMatFloat(MaterialFactory.Concrete, "_GrazingBoost",
                            Mathf.Lerp(0.18f, 0.45f, wet));
            }
            if (_rain != null)
            {
                ParticleSystem.EmissionModule emission = _rain.emission;
                emission.enabled = _rainAmount > 0.02f;
                emission.rateOverTime = _rainAmount * 1500f;
            }

            MaterialFactory.SetSun(sunDir,
                _sun != null ? _sun.color * _sun.intensity
                             : new Color(0.02f, 0.03f, 0.06f),
                RenderSettings.ambientSkyColor * 0.65f);
        }

        // ---------------- cor (sRGB autorado -> linear) ----------------

        /// <summary>Cor autorada em sRGB, entregue em linear (o
        /// pipeline é Linear; Color cru seria lido como linear e
        /// sairia lavado/brilhante demais).</summary>
        private static Color Srgb(float r, float g, float b)
        {
            return new Color(r, g, b).linear;
        }

        private static Color MixDayGoldenNight(Color day, Color golden,
                                               Color night,
                                               float goldenAmount,
                                               float nightFactor)
        {
            return Color.Lerp(
                Color.Lerp(day, golden, goldenAmount), night, nightFactor);
        }

        private static Vector4 Vec(Color c)
        {
            return new Vector4(c.r, c.g, c.b, 1f);
        }

        /// <summary>Mesmo grade dos shaders (exposição + ACES +
        /// saturação), para cores que não passam por shader próprio
        /// (névoa, fundo da câmera) casarem com o céu graduado.</summary>
        private static Color GradeColor(Color linear, float exposure,
                                        float saturation, float warm = 0f)
        {
            // Mesmo calor dos shaders (_GemeoWarm): R sobe, B desce.
            float r = Aces(linear.r * exposure * (1f + warm * 0.07f));
            float g = Aces(linear.g * exposure * (1f + warm * 0.015f));
            float b = Aces(linear.b * exposure * (1f - warm * 0.08f));
            float lum = 0.2126f * r + 0.7152f * g + 0.0722f * b;
            return new Color(
                Mathf.Clamp01(Mathf.Lerp(lum, r, saturation)),
                Mathf.Clamp01(Mathf.Lerp(lum, g, saturation)),
                Mathf.Clamp01(Mathf.Lerp(lum, b, saturation)));
        }

        private static float Aces(float x)
        {
            return Mathf.Clamp01(
                (x * (2.51f * x + 0.03f)) /
                (x * (2.43f * x + 0.59f) + 0.14f));
        }

        private void UpdateNearestPoi()
        {
            Vector3 pos = FocusPosition;
            CityBuildResult city = NearestLoadedCity();
            PoiInfo best = null;
            float bestDist = 400f;
            if (city != null && city.Pois != null)
            foreach (PoiInfo poi in city.Pois)
            {
                float d = Vector3.Distance(pos, poi.Position);
                if (d < bestDist) { bestDist = d; best = poi; }
            }
            NearestPoiText = best == null
                ? ""
                : string.Format("{0} ({1} m)", best.Name,
                                Mathf.RoundToInt(bestDist));

            double lat, lon;
            GeoMath.ToLatLon(pos, out lat, out lon);
            string mode = DriveSystem.IsDriving ? "dirigindo"
                        : InCityArea ? "andando" : "na estrada";
            InfoLine = string.Format("{0:F5}, {1:F5}  -  {2}  -  {3} (Bahia)",
                lat, lon, mode,
                BahiaTimeText);
        }

        private void UpdateSchoolBusAlert()
        {
            SchoolBusNearby = false;
            if (_traffic == null || Player == null) return;
            if (_traffic.HasSchoolBus)
            {
                float d = Vector3.Distance(FocusPosition,
                                           _traffic.SchoolBusPosition);
                SchoolBusNearby = d < 200f;
            }
        }

        // ---------------- Natal (só em dezembro) ----------------
        // Toque natalino discreto e barato para o lançamento de
        // 25/12: uma árvore com luzinhas e cordões de pisca-pisca
        // perto da praça/centro, em 2 meshes emissivas mescladas que
        // alternam (pisca). Só aparece em dezembro pela data real
        // da Bahia; fora de dezembro não cria nada.

        private void CreateChristmasLights(Vector3 center,
                                           CityBuildResult city,
                                           int cityIndex)
        {
            _christmasA = null;
            _christmasB = null;
            _christmasCity = cityIndex;
            if (BahiaNow().Month != 12) return;
            if (city == null || city.Root == null) return;

            // Praça mais perto do centro, se houver; senão o centro.
            Vector3 spot = center + new Vector3(14f, 0f, 14f);
            float bestDist = 700f;
            if (city.Pois != null)
                foreach (PoiInfo poi in city.Pois)
                {
                    string kind = poi.Kind ?? "";
                    string name = (poi.Name ?? "").ToLowerInvariant();
                    if (kind != "park" && !name.Contains("praça") &&
                        !name.Contains("praca"))
                        continue;
                    float dist = Vector3.Distance(poi.Position, center);
                    if (dist < bestDist) { bestDist = dist; spot = poi.Position; }
                }
            spot.y = TerrainHeight.Sample(spot.x, spot.z);

            var builderA = new MeshBuilder();
            var builderB = new MeshBuilder();
            var treeBuilder = new MeshBuilder();
            Color[] bulbColors =
            {
                new Color(1.0f, 0.25f, 0.20f), new Color(1.0f, 0.80f, 0.25f),
                new Color(0.30f, 0.90f, 0.40f), new Color(0.35f, 0.60f, 1.0f),
                new Color(1.0f, 0.50f, 0.85f),
            };
            int bulbIndex = 0;

            // Árvore: tronco + 3 cones verdes + estrela
            treeBuilder.AddCylinder(spot, 0.16f, 1.1f, 8,
                                    new Color(0.35f, 0.24f, 0.16f));
            Color pine = new Color(0.14f, 0.42f, 0.22f);
            treeBuilder.AddCone(spot + Vector3.up * 0.9f, 2.35f, 2.6f, 12, pine);
            treeBuilder.AddCone(spot + Vector3.up * 2.4f, 1.75f, 2.3f, 12,
                                pine * 1.08f);
            treeBuilder.AddCone(spot + Vector3.up * 3.8f, 1.15f, 2.0f, 12,
                                pine * 1.16f);
            Vector3 star = spot + Vector3.up * 6.05f;
            Color starColor = new Color(1.0f, 0.85f, 0.30f);
            // Nas duas meshes que alternam: a estrela fica sempre acesa
            foreach (MeshBuilder starBuilder in
                     new[] { builderA, builderB })
            {
                starBuilder.AddBox(star, new Vector3(0.16f, 0.78f, 0.16f),
                                   starColor);
                starBuilder.AddBox(star, new Vector3(0.78f, 0.16f, 0.16f),
                                   starColor);
            }
            // Luzinhas em espiral na árvore
            for (int i = 0; i < 64; i++)
            {
                float t = i / 64f;
                float angle = t * Mathf.PI * 10f;
                float radius = Mathf.Lerp(2.15f, 0.45f, t);
                Vector3 pos = spot + new Vector3(
                    Mathf.Cos(angle) * radius, 1.15f + t * 4.35f,
                    Mathf.Sin(angle) * radius);
                MeshBuilder target = bulbIndex % 2 == 0 ? builderA : builderB;
                target.AddSphere(pos, 0.085f, 6, 4,
                                 bulbColors[bulbIndex % bulbColors.Length]);
                bulbIndex++;
            }
            // Cordões entre 4 postes ao redor (com barriga/catenária)
            Vector3[] corners = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                Vector3 corner = spot + new Vector3(
                    Mathf.Cos(angle) * 11f, 0f, Mathf.Sin(angle) * 11f);
                corner.y = TerrainHeight.Sample(corner.x, corner.z);
                corners[i] = corner + Vector3.up * 5.2f;
                treeBuilder.AddCylinder(corner, 0.07f, 5.2f, 7,
                                        new Color(0.30f, 0.30f, 0.32f));
            }
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = corners[i];
                Vector3 b = corners[(i + 1) % 4];
                const int bulbs = 13;
                Vector3 prev = a;
                for (int k = 1; k <= bulbs; k++)
                {
                    float t = k / (float)bulbs;
                    Vector3 pos = Vector3.Lerp(a, b, t);
                    pos.y -= Mathf.Sin(t * Mathf.PI) * 0.85f; // barriga do fio
                    treeBuilder.AddBeam(prev, pos, 0.018f,
                                        new Color(0.12f, 0.12f, 0.12f), 4);
                    prev = pos;
                    if (k < bulbs)
                    {
                        MeshBuilder target = bulbIndex % 2 == 0
                            ? builderA : builderB;
                        target.AddSphere(pos + Vector3.down * 0.10f, 0.09f,
                                         6, 4,
                                         bulbColors[bulbIndex %
                                                    bulbColors.Length]);
                        bulbIndex++;
                    }
                }
            }

            Transform parent = city.Root.transform;
            treeBuilder.BuildInto(parent, "ArvoreDeNatal",
                                  MaterialFactory.Plain, true, true);
            _christmasA = BuildChristmasMesh(builderA, parent, "LuzinhasNatalA");
            _christmasB = BuildChristmasMesh(builderB, parent, "LuzinhasNatalB");
        }

        private static GameObject BuildChristmasMesh(MeshBuilder builder,
                                                     Transform parent,
                                                     string name)
        {
            List<Mesh> meshes = builder.Finish();
            if (meshes.Count == 0) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = meshes[0];
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = MaterialFactory.Emissive;
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private void UpdateChristmasLights()
        {
            if (_christmasA == null || _christmasB == null) return;
            _christmasTimer -= Time.deltaTime;
            if (_christmasTimer > 0f) return;
            _christmasTimer = 0.65f;
            bool aOn = _christmasA.activeSelf;
            _christmasA.SetActive(!aOn);
            _christmasB.SetActive(aOn);
        }
    }
}
