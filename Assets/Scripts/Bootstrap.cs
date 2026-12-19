using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace GemeoDigital
{
    /// <summary>
    /// Ponto de entrada do gêmeo digital (v0.5, salto visual).
    /// Funciona mesmo abrindo uma cena completamente vazia e
    /// apertando Play: cria câmera/jogador, céu próprio com cúmulos
    /// (shader em Resources, nunca removido do build), sol com
    /// sombras de verdade seguindo a hora real da Bahia e
    /// acompanhando o jogador, ambiente trilight, ReflectionProbe,
    /// névoa de horizonte, chão base da região, HUD, tráfego e
    /// carrega a cidade atual (só uma por vez, para rodar bem no
    /// celular) junto com o relevo SRTM dela.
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
        public string BahiaTimeText { get; private set; }
        public string NearestPoiText { get; private set; }
        public string InfoLine { get; private set; }
        public bool StreetViewCarNearby { get; private set; }
        public bool SchoolBusNearby { get; private set; }
        // Dados da cidade atual expostos para o celular do jogo
        // (app Mapa/Mensagens) e para o tráfego.
        public List<RoadPath> CurrentRoads
        {
            get { return _currentCity != null ? _currentCity.DrivableRoads : null; }
        }
        public List<PoiInfo> CurrentPois
        {
            get { return _currentCity != null ? _currentCity.Pois : null; }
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
        private CityBuildResult _currentCity;
        private Light _sun;
        private Camera _camera;
        private Material _skyboxMaterial;
        private bool _skyIsGradient; // céu próprio (Resources) vs Procedural
        private ReflectionProbe _probe;
        private float _poiTimer;
        private GameObject _christmasA;
        private GameObject _christmasB;
        private float _christmasTimer;
        private int _nativeWidth, _nativeHeight;
        private int _lastMinute = -1;
        private int _lastProbeHour = -1;
        private bool _cityLoadedOnce;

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
            NearestPoiText = "";
            InfoLine = "";
            CityCenter = GeoMath.ToLocal(CityCatalog.Cities[0].Lat,
                                         CityCatalog.Cities[0].Lon, 0f);
            _nativeWidth = Screen.width;
            _nativeHeight = Screen.height;
            // Migra a preferência antiga (qualidade_leve 0/1)
            int saved = PlayerPrefs.GetInt("qualidade", -1);
            if (saved < 0)
            {
                int oldLight = PlayerPrefs.GetInt("qualidade_leve",
                    Application.isMobilePlatform ? 1 : 0);
                saved = oldLight == 1 ? 0 : 1;
            }
            Quality = (QualityLevel)Mathf.Clamp(saved, 0, 2);

            CreatePlayer();
            CreateSunAndSky();
            CreateClouds();
            CreateReflectionProbe();
            CreateBaseGround();

            var trafficGo = new GameObject("Trafego");
            trafficGo.transform.SetParent(transform, false);
            _traffic = trafficGo.AddComponent<TrafficSystem>();

            gameObject.AddComponent<Hud>();
            gameObject.AddComponent<PhoneHud>(); // celular dentro do jogo
            gameObject.AddComponent<DriveSystem>(); // dirigir o ônibus (v0.6)
            gameObject.AddComponent<WaveHand>();    // botão de acenar (v0.6)
            gameObject.AddComponent<CityLife>();    // semáforos e pedestres (v0.6)
            ApplyQuality(false);
        }

        /// <summary>Alterna Leve -> Normal -> Alta (botão no HUD),
        /// salva a escolha e recarrega a cidade com as novas contagens
        /// de casas/árvores/capim/carros.</summary>
        public void CycleQuality()
        {
            SetQuality((QualityLevel)(((int)Quality + 1) % 3));
        }

        public void SetQuality(QualityLevel quality)
        {
            Quality = quality;
            PlayerPrefs.SetInt("qualidade", (int)quality);
            PlayerPrefs.Save();
            ApplyQuality(true);
        }

        /// <summary>Compatibilidade com o botão antigo Leve/Normal.</summary>
        public void SetQuality(bool light)
        {
            SetQuality(light ? QualityLevel.Leve : QualityLevel.Normal);
        }

        private void ApplyQuality(bool reloadCity)
        {
            bool leve = Quality == QualityLevel.Leve;
            bool alta = Quality == QualityLevel.Alta;
            Application.targetFrameRate = leve ? 30 : 60;

            // Sombras de verdade mesmo no Leve, mas curtas e baratas:
            // atlas 1536 (resolução explícita na luz, sem depender
            // do mapeamento por plataforma), 2 cascatas, alcance
            // 90 m — o Adreno 618 do Moto G60 aguenta a 30 fps e a
            // rua ganha profundidade. Antes era Medium (512 no
            // Android) numa cascata só: sombra borrada/blocada.
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = leve
                ? ShadowResolution.High : ShadowResolution.VeryHigh;
            QualitySettings.shadowDistance = leve ? 90f
                : alta ? 260f : 170f;
            QualitySettings.shadowCascades = leve ? 2 : alta ? 4 : 2;
            QualitySettings.shadowCascade2Split = 0.22f;
            QualitySettings.shadowProjection = ShadowProjection.CloseFit;
            QualitySettings.shadowNearPlaneOffset = 2.5f;
            // MSAA 2x mesmo no Leve: sem ele, telhado/fio/poste
            // serrilham feio a 810p. Em GPU tile-based (Adreno) o
            // MSAA 2x em LDR custa bem menos que subir a resolução.
            QualitySettings.antiAliasing = leve ? 2 : 4;
            QualitySettings.pixelLightCount = 1;
            QualitySettings.anisotropicFiltering =
                AnisotropicFiltering.Enable;
            QualitySettings.lodBias = leve ? 1.0f : 1.2f;
            QualitySettings.maximumLODLevel = 0;
            QualitySettings.globalTextureMipmapLimit = 0;
            // Sem QualitySettings.asset no repo, não confiar no
            // default do nível de qualidade que o build escolher:
            QualitySettings.realtimeReflectionProbes = true;
            QualitySettings.vSyncCount = 0;
            QualitySettings.softParticles = false;
            QualitySettings.streamingMipmapsActive = false;

            if (_camera != null)
            {
                _camera.farClipPlane = leve ? 4200f
                    : alta ? 12000f : 8000f;
                // HDR no Normal/Alta. No Leve fica LDR de propósito:
                // o grade ACES nos shaders já faz o ombro dos
                // brancos (céu/sol não estouram) e LDR + MSAA 2x
                // gasta bem menos banda no Adreno 618 que FP16+MSAA.
                _camera.allowHDR = !leve;
                _camera.allowMSAA = true;
            }
            if (_sun != null)
            {
                _sun.shadows = LightShadows.Soft;
                _sun.shadowStrength = leve ? 0.90f : 0.94f;
                _sun.shadowCustomResolution = leve ? 1536 : 2048;
            }
            if (_probe != null)
                _probe.resolution = leve ? 128 : 256;

            // Névoa de horizonte (linear: some no azul do céu).
            // Termina antes do far plane para o chão base fechar
            // o horizonte sem corte visível.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = leve ? 650f
                : alta ? 1600f : 1000f;
            RenderSettings.fogEndDistance = leve ? 3600f
                : alta ? 10000f : 6800f;

            if (_traffic != null)
                _traffic.CarCount = leve ? 12 : alta ? 34 : 22;

            // No celular, limita a resolução de renderização:
            // Leve 810p + MSAA 2x (equilíbrio nitidez/30 fps no
            // Moto G60 1080p), Normal 900p, Alta nativa.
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

            if (reloadCity && _cityLoadedOnce && !IsLoading)
                GoToCity(CurrentCityIndex, true);
        }

        private void Start()
        {
            GoToCity(0); // começa em Mutuípe, terra do João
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
            _camera.fieldOfView = 68f;
            _camera.backgroundColor = Srgb(0.62f, 0.78f, 0.94f);
            _camera.clearFlags = CameraClearFlags.Skybox;
            _camera.allowMSAA = true;
            // Sem pós-processamento: nada de textura de profundidade.
            _camera.depthTextureMode =
                DepthTextureMode.None;
            camGo.AddComponent<AudioListener>();

            Player = playerGo.AddComponent<PlayerController>();
            Vector3 start = GeoMath.ToLocal(CityCatalog.Cities[0].Lat,
                                            CityCatalog.Cities[0].Lon,
                                            Player.EyeHeight);
            Player.Teleport(start + new Vector3(0f, 0f, -60f), 0f);
        }

        private void CreateSunAndSky()
        {
            var sunGo = new GameObject("Sol");
            sunGo.transform.SetParent(transform, false);
            _sun = sunGo.AddComponent<Light>();
            _sun.type = LightType.Directional;
            _sun.shadows = LightShadows.Soft;
            _sun.shadowBias = 0.04f;
            // Normal bias menor que o da v0.4 (0.6 vazava luz embaixo
            // de beiral/carro e a sombra "descolava" do objeto).
            _sun.shadowNormalBias = 0.35f;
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
            RenderSettings.defaultReflectionResolution = 128;

            // Grade seguro já no primeiro frame (o UpdateSun refina
            // pela hora real logo em seguida).
            MaterialFactory.SetGrade(1.06f, 1.08f);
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
            _probe.resolution = 128;
            _probe.hdr = true;
            _probe.size = new Vector3(900f, 500f, 900f);
            _probe.center = Vector3.zero;
            _probe.intensity = 1.0f;
            _probe.nearClipPlane = 1f;
            _probe.farClipPlane = 6000f;
        }

        private void RefreshProbe()
        {
            if (_probe == null || Player == null) return;
            Vector3 pos = Player.transform.position;
            _probe.transform.position = new Vector3(pos.x, pos.y + 25f, pos.z);
            _probe.RenderProbe();
        }

        /// <summary>Cúmulos grandes em camadas (billboards procedurais).</summary>
        private void CreateClouds()
        {
            var rng = new System.Random(20261218);
            var cloudRoot = new GameObject("Nuvens");
            cloudRoot.transform.SetParent(transform, false);
            const int cloudCount = 46;
            for (int i = 0; i < cloudCount; i++)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float radius = 750f + (float)rng.NextDouble() * 2450f;
                float height = 320f + (float)rng.NextDouble() * 340f;
                float width = 380f + (float)rng.NextDouble() * 640f;

                var builder = new MeshBuilder();
                float alpha = 0.50f + (float)rng.NextDouble() * 0.45f;
                // Variação por nuvem (sRGB, o shader converte):
                // umas mais brancas, outras levemente quentes/cinzas.
                float shade = 0.90f + (float)rng.NextDouble() * 0.12f;
                float warm = (float)rng.NextDouble() * 0.05f;
                Color tint = new Color(shade, shade - warm * 0.4f,
                                       shade - warm, alpha);
                builder.AddQuadUv(
                    new Vector3(-0.5f, -0.22f, 0f), new Vector3(0.5f, -0.22f, 0f),
                    new Vector3(0.5f, 0.22f, 0f), new Vector3(-0.5f, 0.22f, 0f),
                    tint, Vector3.back,
                    new Vector2(0f, 0f), new Vector2(1f, 0f),
                    new Vector2(1f, 1f), new Vector2(0f, 1f));
                // segunda camada menor e mais alta (volume)
                builder.AddQuadUv(
                    new Vector3(-0.32f, 0.05f, 0.02f),
                    new Vector3(0.30f, 0.05f, 0.02f),
                    new Vector3(0.30f, 0.38f, 0.02f),
                    new Vector3(-0.32f, 0.38f, 0.02f),
                    tint, Vector3.back,
                    new Vector2(0.15f, 0.1f), new Vector2(0.85f, 0.1f),
                    new Vector2(0.85f, 0.95f), new Vector2(0.15f, 0.95f));

                // terceira bolha menor, deslocada (silhueta menos
                // "retângulo com textura", mais cúmulo de verdade)
                float puffX = ((float)rng.NextDouble() - 0.5f) * 0.36f;
                builder.AddQuadUv(
                    new Vector3(puffX - 0.20f, 0.22f, 0.04f),
                    new Vector3(puffX + 0.20f, 0.22f, 0.04f),
                    new Vector3(puffX + 0.20f, 0.52f, 0.04f),
                    new Vector3(puffX - 0.20f, 0.52f, 0.04f),
                    tint, Vector3.back,
                    new Vector2(0.25f, 0.2f), new Vector2(0.75f, 0.2f),
                    new Vector2(0.75f, 0.9f), new Vector2(0.25f, 0.9f));

                var go = new GameObject("Cumulo_" + i);
                go.transform.SetParent(cloudRoot.transform, false);
                go.transform.position = new Vector3(
                    Mathf.Cos(angle) * radius, height,
                    Mathf.Sin(angle) * radius);
                float squash = 0.82f + (float)rng.NextDouble() * 0.25f;
                go.transform.localScale =
                    new Vector3(width, width * squash, 1f);
                go.AddComponent<MeshFilter>().sharedMesh = builder.Finish()[0];
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = MaterialFactory.Cloud;
                renderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                _clouds.Add(go.transform);
                _cloudSpeeds.Add(1.2f + (float)rng.NextDouble() * 2.2f);
            }
        }

        private void UpdateClouds()
        {
            if (Player == null || _camera == null) return;
            Vector3 playerPos = Player.transform.position;
            Vector3 camPos = _camera.transform.position;
            float dt = Time.deltaTime;
            for (int i = 0; i < _clouds.Count; i++)
            {
                Transform cloud = _clouds[i];
                Vector3 pos = cloud.position;
                pos.x += _cloudSpeeds[i] * dt; // vento de leste
                // recicla ao redor do jogador (céu infinito barato)
                float dx = pos.x - playerPos.x;
                float dz = pos.z - playerPos.z;
                if (dx > 3600f) pos.x -= 7200f;
                if (dx < -3600f) pos.x += 7200f;
                if (dz > 3600f) pos.z -= 7200f;
                if (dz < -3600f) pos.z += 7200f;
                cloud.position = pos;
                // billboard: encara a câmera mantendo o topo para cima
                Vector3 toCam = camPos - pos;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 1f)
                    cloud.rotation = Quaternion.LookRotation(
                        -toCam.normalized, Vector3.up);
            }
        }

        private void CreateBaseGround()
        {
            // Plano gigante da região (~52x52 km) sob o terreno da
            // cidade atual; cor de pasto/mata para o horizonte fechar.
            var builder = new MeshBuilder { UvScale = 0.02f };
            Vector3 center = GeoMath.ToLocal(-13.17, -39.54, -0.45f);
            const float half = 26000f;
            builder.AddQuadUv(
                center + new Vector3(-half, 0, -half),
                center + new Vector3(half, 0, -half),
                center + new Vector3(half, 0, half),
                center + new Vector3(-half, 0, half),
                new Color(0.62f, 0.78f, 0.50f), Vector3.up,
                new Vector2(-half, -half) * 0.02f,
                new Vector2(half, -half) * 0.02f,
                new Vector2(half, half) * 0.02f,
                new Vector2(-half, half) * 0.02f);
            var ground = new GameObject("ChaoBase");
            ground.transform.SetParent(transform, false);
            builder.BuildInto(ground.transform, "Chao",
                              MaterialFactory.TerrainGrass, false, true);
        }

        // ---------------- cidades ----------------

        public void GoToCity(int index)
        {
            GoToCity(index, false);
        }

        private void GoToCity(int index, bool forceReload)
        {
            if (index < 0 || index >= CityCatalog.Cities.Length) return;
            if (IsLoading && index == CurrentCityIndex && !forceReload) return;
            CurrentCityIndex = index;
            StopAllCoroutines();
            StartCoroutine(LoadCityRoutine(index));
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

        private IEnumerator LoadCityRoutine(int index)
        {
            IsLoading = true;
            CityInfo city = CityCatalog.Cities[index];

            string cityJson = null;
            yield return LoadJson("/Cities/" + city.Slug + ".json",
                                  delegate (string text) { cityJson = text; });
            if (cityJson == null)
            {
                IsLoading = false;
                yield break;
            }
            OsmCityData data = JsonUtility.FromJson<OsmCityData>(cityJson);
            if (data == null)
            {
                Debug.LogError("[GemeoDigital] JSON inválido da cidade " +
                               city.Name);
                IsLoading = false;
                yield break;
            }

            // Relevo SRTM da cidade (se faltar, a cidade fica plana,
            // mas o jogo continua — nunca quebra o Play)
            string elevJson = null;
            yield return LoadJson("/Elevation/" + city.Slug + ".json",
                                  delegate (string text) { elevJson = text; });
            ElevationData elevation = null;
            if (elevJson != null)
            {
                try { elevation = JsonUtility.FromJson<ElevationData>(elevJson); }
                catch (Exception e)
                {
                    Debug.LogWarning("[GemeoDigital] Relevo inválido de " +
                                     city.Name + ": " + e.Message);
                }
            }
            TerrainHeight.Set(elevation);

            Vector3 center = GeoMath.ToLocal(city.Lat, city.Lon, 0f);
            CityCenter = center;
            if (Player != null)
            {
                Vector3 spawn = center + new Vector3(0f, 0f, -70f);
                float groundY = TerrainHeight.Sample(spawn.x, spawn.z);
                float y = Player.Flying
                    ? groundY + 120f
                    : groundY + Player.EyeHeight;
                Player.Teleport(new Vector3(spawn.x, y, spawn.z), 0f);
            }

            if (_currentCity != null && _currentCity.Root != null)
                Destroy(_currentCity.Root);
            _traffic.StopTraffic();
            if (DriveSystem.Instance != null)
                DriveSystem.Instance.OnCityChanged();
            CityLife life = GetComponent<CityLife>();
            if (life != null) life.StopLife();

            _currentCity = CityBuilder.Build(data, transform, Quality);
            _cityLoadedOnce = true;
            Debug.Log(string.Format(
                "[GemeoDigital] {0} ({1}): {2} ruas, {3} construções reais, " +
                "{4} casas geradas, {5} águas, {6} lugares nomeados, " +
                "{7} carros estacionados, {8} árvores, {9} postes, " +
                "{10} tufos de capim. Relevo: {11}.",
                city.Name, QualityName, _currentCity.RoadCount,
                _currentCity.BuildingCount, _currentCity.GeneratedHouseCount,
                _currentCity.WaterCount, _currentCity.Pois.Count,
                _currentCity.ParkedCarCount, _currentCity.TreeCount,
                _currentCity.PoleCount, _currentCity.GrassTuftCount,
                TerrainHeight.HasData ? "SRTM" : "plano (sem dados)"));

            _traffic.CarCount = Quality == QualityLevel.Leve ? 12
                              : Quality == QualityLevel.Alta ? 34 : 22;
            _traffic.StartTraffic(_currentCity.DrivableRoads, center,
                                  Player.transform, _currentCity.Pois,
                                  city.Name,
                                  Quality == QualityLevel.Alta ? 2 : 1);
            CityLife cityLife = GetComponent<CityLife>();
            if (cityLife != null)
                cityLife.StartLife(_currentCity.DrivableRoads, center,
                                   Player.transform, Quality);
            CreateChristmasLights(center);
            IsLoading = false;
            RefreshProbe();
            _lastProbeHour = BahiaNow().Hour;
        }

        // ---------------- sol / hora real / POI próximo ----------------

        private void Update()
        {
            UpdateSun();
            UpdateClouds();
            UpdateChristmasLights();
            _poiTimer -= Time.deltaTime;
            if (_poiTimer <= 0f)
            {
                _poiTimer = 0.5f;
                UpdateNearestPoi();
                UpdateStreetViewAlert();
            }
        }

        private static DateTime BahiaNow()
        {
            try
            {
                TimeZoneInfo tz = TimeZoneInfo.FindSystemTimeZoneById(
                    "America/Bahia");
                return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
            }
            catch (Exception)
            {
                return DateTime.UtcNow.AddHours(-3); // Bahia é UTC-3
            }
        }

        private void UpdateSun()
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
            if (now.Hour != _lastProbeHour && _cityLoadedOnce)
            {
                _lastProbeHour = now.Hour;
                RefreshProbe(); // reflexos acompanham a hora
            }
            float hour = now.Hour + now.Minute / 60f + now.Second / 3600f;

            // Sol nasce ~6h, se põe ~18h (aproximação boa para a Bahia)
            float dayFraction = Mathf.Clamp01((hour - 6f) / 12f);
            float elevation = Mathf.Sin(dayFraction * Mathf.PI) * 72f;
            float azimuth = Mathf.Lerp(95f, 265f, dayFraction);
            bool isDay = hour > 5.7f && hour < 18.4f;
            float sunAmount = isDay
                ? Mathf.Clamp01(Mathf.Sin(dayFraction * Mathf.PI) * 1.6f)
                : 0f;
            float golden = isDay
                ? 1f - Mathf.Clamp01(elevation / 38f) : 0f;
            float nightFactor = 1f - Mathf.Clamp01(sunAmount * 2.2f);

            Quaternion sunRotation = Quaternion.Euler(
                Mathf.Max(elevation, 3f), azimuth, 0f);
            Vector3 sunDir = sunRotation * Vector3.back; // p/ o sol

            // Grade pela hora: meio-dia limpo, entardecer mais
            // saturado/exposto, noite contida.
            float exposure = Mathf.Lerp(
                Mathf.Lerp(1.06f, 1.12f, golden), 0.95f, nightFactor);
            float saturation = Mathf.Lerp(
                Mathf.Lerp(1.08f, 1.15f, golden), 1.02f, nightFactor);
            MaterialFactory.SetGrade(exposure, saturation);

            if (_sun != null)
            {
                _sun.transform.rotation = sunRotation;
                // A luz acompanha o jogador (sombras sempre por perto)
                if (Player != null)
                    _sun.transform.position = Player.transform.position +
                                              Vector3.up * 120f;
                // Calibrado p/ Linear + ACES: ~2.15 ao meio-dia
                // (antes 1.45 em Gamma, que em Linear lavava tudo),
                // dourado e mais fraco no entardecer, lua à noite.
                _sun.intensity = isDay
                    ? Mathf.Lerp(0.45f, 2.15f, Mathf.Pow(sunAmount, 0.75f))
                    : 0.14f;
                _sun.color = isDay
                    ? Color.Lerp(Srgb(1f, 0.60f, 0.34f),
                                 Srgb(1f, 0.98f, 0.94f), 1f - golden)
                    : Srgb(0.55f, 0.65f, 0.90f);
            }

            // Céu: azul vivo de meio-dia, dourado no entardecer,
            // azul-noite com estrelas. Cores autoradas em sRGB e
            // entregues em linear (propriedades Vector do shader).
            Color zenith = MixDayGoldenNight(
                Srgb(0.20f, 0.42f, 0.84f), Srgb(0.20f, 0.34f, 0.66f),
                Srgb(0.015f, 0.03f, 0.08f), golden, nightFactor);
            Color horizon = MixDayGoldenNight(
                Srgb(0.62f, 0.78f, 0.94f), Srgb(1.0f, 0.58f, 0.30f),
                Srgb(0.05f, 0.08f, 0.16f), golden, nightFactor);
            Color ground = MixDayGoldenNight(
                Srgb(0.36f, 0.44f, 0.34f), Srgb(0.40f, 0.32f, 0.24f),
                Srgb(0.02f, 0.03f, 0.03f), golden, nightFactor);
            if (_skyboxMaterial != null && _skyIsGradient)
            {
                _skyboxMaterial.SetVector("_ZenithColor", Vec(zenith));
                _skyboxMaterial.SetVector("_HorizonColor", Vec(horizon));
                _skyboxMaterial.SetVector("_GroundColor", Vec(ground));
                Color sunDisc = (isDay
                    ? Color.Lerp(Srgb(1f, 0.45f, 0.18f),
                                 Srgb(1f, 0.95f, 0.88f), 1f - golden)
                    : Srgb(0.70f, 0.80f, 1.0f)) * (isDay ? 6f : 0.8f);
                _skyboxMaterial.SetVector("_SunColor", Vec(sunDisc));
                _skyboxMaterial.SetVector("_SunDirection",
                    new Vector4(sunDir.x, sunDir.y, sunDir.z, 0f));
                _skyboxMaterial.SetFloat("_StarAmount", nightFactor);
            }
            else if (_skyboxMaterial != null)
            {
                // Fallback Skybox/Procedural (só se o céu próprio faltar)
                _skyboxMaterial.SetColor("_SkyTint", zenith);
                _skyboxMaterial.SetColor("_GroundColor", ground);
                _skyboxMaterial.SetFloat("_Exposure",
                    isDay ? Mathf.Lerp(0.85f, 1.25f, sunAmount) : 0.35f);
                _skyboxMaterial.SetFloat("_AtmosphereThickness",
                    isDay ? Mathf.Lerp(1.6f, 0.75f, sunAmount) : 0.4f);
            }
            if (_camera != null)
                _camera.backgroundColor =
                    GradeColor(horizon, exposure, saturation);

            // Ambiente trilight em linear: céu azul de preenchimento
            // (sombra azulada, como na vida real), horizonte quente,
            // chão verde. Bem mais contido que os valores Gamma da
            // v0.4, que em Linear estourariam o preenchimento.
            RenderSettings.ambientSkyColor = MixDayGoldenNight(
                Srgb(0.46f, 0.58f, 0.80f), Srgb(0.38f, 0.44f, 0.66f),
                Srgb(0.10f, 0.14f, 0.24f), golden, nightFactor);
            RenderSettings.ambientEquatorColor = MixDayGoldenNight(
                Srgb(0.55f, 0.57f, 0.59f), Srgb(0.72f, 0.55f, 0.42f),
                Srgb(0.08f, 0.10f, 0.15f), golden, nightFactor);
            RenderSettings.ambientGroundColor = MixDayGoldenNight(
                Srgb(0.38f, 0.44f, 0.32f), Srgb(0.40f, 0.34f, 0.26f),
                Srgb(0.05f, 0.06f, 0.07f), golden, nightFactor);
            RenderSettings.ambientIntensity = 1.0f;

            // Névoa = cor do horizonte já graduada, para o morro
            // longe sumir exatamente na cor do céu (a névoa é
            // aplicada depois do grade nos shaders).
            Color fogBase = MixDayGoldenNight(
                Srgb(0.64f, 0.78f, 0.93f), Srgb(0.98f, 0.66f, 0.44f),
                Srgb(0.04f, 0.06f, 0.11f), golden, nightFactor);
            RenderSettings.fogColor =
                GradeColor(fogBase, exposure, saturation);
            RenderSettings.reflectionIntensity = Mathf.Lerp(
                Mathf.Lerp(1.0f, 0.9f, golden), 0.4f, nightFactor);

            // Nuvens: brancas ao meio-dia, douradas/rosadas no pôr
            // do sol (sRGB aqui; SetCloudTint converte p/ linear).
            Color cloudTint = MixDayGoldenNight(
                new Color(1.03f, 1.01f, 0.99f),
                new Color(1.06f, 0.66f, 0.48f),
                new Color(0.16f, 0.20f, 0.32f), golden, nightFactor);
            cloudTint.a = 0.95f;
            MaterialFactory.SetCloudTint(cloudTint);

            // Janelas/postes/faróis acendem à noite
            MaterialFactory.SetNightFactor(nightFactor);

            // Compatibilidade com o shader antigo (fallback)
            MaterialFactory.SetSun(sunDir,
                _sun != null ? _sun.color * _sun.intensity
                             : new Color(0.02f, 0.03f, 0.06f),
                RenderSettings.ambientSkyColor * 0.7f);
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
                                        float saturation)
        {
            float r = Aces(linear.r * exposure);
            float g = Aces(linear.g * exposure);
            float b = Aces(linear.b * exposure);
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
            if (_currentCity == null || Player == null)
            {
                NearestPoiText = "";
                return;
            }
            Vector3 pos = Player.transform.position;
            PoiInfo best = null;
            float bestDist = 400f;
            foreach (PoiInfo poi in _currentCity.Pois)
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
            InfoLine = string.Format("{0:F5}, {1:F5}  -  {2}  -  {3} (Bahia)",
                lat, lon, Player.Flying ? "voando" : "andando",
                BahiaTimeText);
        }

        private void UpdateStreetViewAlert()
        {
            StreetViewCarNearby = false;
            SchoolBusNearby = false;
            if (_traffic == null || Player == null) return;
            if (_traffic.HasStreetViewCar)
            {
                float d = Vector3.Distance(Player.transform.position,
                                           _traffic.StreetViewCarPosition);
                StreetViewCarNearby = d < 160f;
            }
            if (_traffic.HasSchoolBus)
            {
                float d = Vector3.Distance(Player.transform.position,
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

        private void CreateChristmasLights(Vector3 center)
        {
            _christmasA = null;
            _christmasB = null;
            if (BahiaNow().Month != 12) return;
            if (_currentCity == null || _currentCity.Root == null) return;

            // Praça mais perto do centro, se houver; senão o centro.
            Vector3 spot = center + new Vector3(14f, 0f, 14f);
            float bestDist = 700f;
            if (_currentCity.Pois != null)
                foreach (PoiInfo poi in _currentCity.Pois)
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

            Transform parent = _currentCity.Root.transform;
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
