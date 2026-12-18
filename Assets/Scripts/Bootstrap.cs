using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace GemeoDigital
{
    /// <summary>
    /// Ponto de entrada do gêmeo digital (v0.3). Funciona mesmo abrindo
    /// uma cena completamente vazia e apertando Play: cria câmera/
    /// jogador, céu procedural com cúmulos, sol com sombras de verdade
    /// seguindo a hora real da Bahia e acompanhando o jogador, ambiente
    /// trilight, ReflectionProbe, névoa de horizonte, chão base da
    /// região, HUD, tráfego e carrega a cidade atual (só uma por vez,
    /// para rodar bem no celular) junto com o relevo SRTM dela.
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
        private ReflectionProbe _probe;
        private float _poiTimer;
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
            NearestPoiText = "";
            InfoLine = "";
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
            // mapa 1024, 1 cascata, alcance 90 m — o Adreno 618 do
            // Moto G60 aguenta em 720p e a rua ganha profundidade.
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = leve
                ? ShadowResolution.Medium
                : alta ? ShadowResolution.VeryHigh : ShadowResolution.High;
            QualitySettings.shadowDistance = leve ? 90f : alta ? 260f : 160f;
            QualitySettings.shadowCascades = leve ? 1 : alta ? 4 : 2;
            QualitySettings.shadowProjection = ShadowProjection.CloseFit;
            QualitySettings.antiAliasing = leve ? 0 : alta ? 4 : 2;
            QualitySettings.pixelLightCount = 1;
            QualitySettings.anisotropicFiltering = leve
                ? AnisotropicFiltering.Enable : AnisotropicFiltering.ForceEnable;
            QualitySettings.lodBias = leve ? 0.8f : 1.2f;

            if (_camera != null)
            {
                _camera.farClipPlane = leve ? 4200f : alta ? 12000f : 8000f;
                // HDR liga o brilho do céu/sol e dos reflexos; no Leve
                // fica desligado pelo custo no Moto G60.
                _camera.allowHDR = !leve;
                _camera.allowMSAA = !leve;
            }
            if (_sun != null)
            {
                _sun.shadows = LightShadows.Soft;
                _sun.shadowStrength = leve ? 0.82f : 0.92f;
            }
            if (_probe != null)
                _probe.resolution = leve ? 64 : alta ? 256 : 128;

            // Névoa de horizonte (linear: some no azul do céu)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = leve ? 700f : alta ? 1800f : 1100f;
            RenderSettings.fogEndDistance = leve ? 3900f : alta ? 10500f : 7200f;

            if (_traffic != null)
                _traffic.CarCount = leve ? 12 : alta ? 34 : 22;

            // No celular, limita a resolução de renderização:
            // Leve 720p, Normal 900p, Alta nativa (Moto G60 é 1080p).
            if (Application.isMobilePlatform && _nativeHeight > 0)
            {
                int targetHeight = leve ? 720 : alta ? _nativeHeight : 900;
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
            _camera.backgroundColor = new Color(0.45f, 0.68f, 0.94f);
            _camera.clearFlags = CameraClearFlags.Skybox;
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
            _sun.shadowNormalBias = 0.6f;
            _sun.shadowNearPlane = 0.5f;
            RenderSettings.sun = _sun;

            // Céu procedural do Built-in (disco do sol + gradiente).
            // Se o shader não estiver no build, cai para a cor de fundo
            // da câmera + nuvens (a cena nunca fica preta).
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                _skyboxMaterial = new Material(skyShader);
                _skyboxMaterial.name = "CeuProcedural";
                _skyboxMaterial.SetFloat("_SunSize", 0.045f);
                _skyboxMaterial.SetFloat("_SunSizeConvergence", 6f);
                _skyboxMaterial.SetFloat("_AtmosphereThickness", 0.85f);
                _skyboxMaterial.SetFloat("_Exposure", 1.15f);
                RenderSettings.skybox = _skyboxMaterial;
            }
            else
            {
                Debug.LogWarning("[GemeoDigital] Skybox/Procedural não " +
                    "encontrado; usando cor de fundo. Adicione-o em " +
                    "Project Settings > Graphics > Always Included Shaders.");
            }

            // Ambiente trilight: céu azul, horizonte quente, chão verde
            RenderSettings.ambientMode =
                UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientIntensity = 1.0f;
            RenderSettings.reflectionIntensity = 0.85f;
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
            _probe.intensity = 0.85f;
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
            const int cloudCount = 42;
            for (int i = 0; i < cloudCount; i++)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float radius = 900f + (float)rng.NextDouble() * 2600f;
                float height = 340f + (float)rng.NextDouble() * 320f;
                float width = 420f + (float)rng.NextDouble() * 620f;

                var builder = new MeshBuilder();
                float alpha = 0.55f + (float)rng.NextDouble() * 0.45f;
                Color tint = new Color(1f, 1f, 1f, alpha);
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

                var go = new GameObject("Cumulo_" + i);
                go.transform.SetParent(cloudRoot.transform, false);
                go.transform.position = new Vector3(
                    Mathf.Cos(angle) * radius, height,
                    Mathf.Sin(angle) * radius);
                go.transform.localScale = new Vector3(width, width, 1f);
                go.AddComponent<MeshFilter>().sharedMesh = builder.Finish()[0];
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = MaterialFactory.Cloud;
                renderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadow = false;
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
                new Color(0.55f, 0.72f, 0.45f), Vector3.up,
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
                                  Player.transform);
            IsLoading = false;
            RefreshProbe();
            _lastProbeHour = BahiaNow().Hour;
        }

        // ---------------- sol / hora real / POI próximo ----------------

        private void Update()
        {
            UpdateSun();
            UpdateClouds();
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
            if (now.Minute != _lastMinute)
            {
                _lastMinute = now.Minute;
                BahiaTimeText = now.ToString("HH:mm");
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

            if (_sun != null)
            {
                _sun.transform.rotation = Quaternion.Euler(
                    Mathf.Max(elevation, 3f), azimuth, 0f);
                // A luz acompanha o jogador (sombras sempre por perto)
                if (Player != null)
                    _sun.transform.position = Player.transform.position +
                                              Vector3.up * 120f;
                _sun.intensity = isDay
                    ? Mathf.Lerp(0.55f, 1.45f, sunAmount) : 0.10f;
                _sun.color = Color.Lerp(new Color(1f, 0.58f, 0.32f),
                                        new Color(1f, 0.97f, 0.90f),
                                        1f - golden);
                if (!isDay) _sun.color = new Color(0.55f, 0.65f, 0.90f);
            }

            // Céu azul vivo de meio-dia, dourado no entardecer
            Color skyTint = !isDay
                ? new Color(0.10f, 0.14f, 0.28f)
                : Color.Lerp(new Color(0.98f, 0.72f, 0.52f),
                             new Color(0.42f, 0.66f, 0.98f), 1f - golden);
            Color groundTint = !isDay
                ? new Color(0.08f, 0.10f, 0.14f)
                : Color.Lerp(new Color(0.55f, 0.42f, 0.30f),
                             new Color(0.42f, 0.52f, 0.38f), 1f - golden);
            if (_skyboxMaterial != null)
            {
                _skyboxMaterial.SetColor("_SkyTint", skyTint);
                _skyboxMaterial.SetColor("_GroundColor", groundTint);
                _skyboxMaterial.SetFloat("_Exposure",
                    isDay ? Mathf.Lerp(0.85f, 1.25f, sunAmount) : 0.35f);
                _skyboxMaterial.SetFloat("_AtmosphereThickness",
                    isDay ? Mathf.Lerp(1.6f, 0.75f, sunAmount) : 0.4f);
            }
            if (_camera != null)
                _camera.backgroundColor = skyTint;

            // Ambiente trilight + névoa combinando com o horizonte
            RenderSettings.ambientSkyColor = Color.Lerp(
                new Color(0.10f, 0.13f, 0.22f),
                new Color(0.55f, 0.70f, 0.95f), sunAmount);
            RenderSettings.ambientEquatorColor = Color.Lerp(
                new Color(0.12f, 0.13f, 0.18f),
                Color.Lerp(new Color(0.85f, 0.62f, 0.45f),
                           new Color(0.72f, 0.78f, 0.84f), 1f - golden),
                sunAmount);
            RenderSettings.ambientGroundColor = Color.Lerp(
                new Color(0.07f, 0.09f, 0.10f),
                new Color(0.38f, 0.46f, 0.32f), sunAmount);
            RenderSettings.fogColor = Color.Lerp(
                new Color(0.07f, 0.09f, 0.16f),
                Color.Lerp(new Color(0.96f, 0.70f, 0.50f),
                           new Color(0.68f, 0.80f, 0.94f), 1f - golden),
                Mathf.Max(sunAmount, 0.12f));
            RenderSettings.reflectionIntensity = isDay ? 0.85f : 0.35f;

            // Nuvens: brancas ao meio-dia, douradas/rosadas no pôr do sol
            Color cloudTint = !isDay
                ? new Color(0.16f, 0.19f, 0.30f, 0.9f)
                : Color.Lerp(new Color(1.05f, 0.72f, 0.55f, 0.95f),
                             new Color(1.04f, 1.02f, 1.0f, 0.95f),
                             1f - golden);
            MaterialFactory.SetCloudTint(cloudTint);

            // Janelas/postes/faróis acendem à noite
            MaterialFactory.SetNightFactor(nightFactor);

            // Compatibilidade com o shader antigo (fallback)
            Vector3 sunDir = Quaternion.Euler(Mathf.Max(elevation, 3f),
                                              azimuth, 0f) * Vector3.back;
            MaterialFactory.SetSun(sunDir,
                isDay ? _sun.color * _sun.intensity
                      : new Color(0.10f, 0.12f, 0.20f),
                RenderSettings.ambientSkyColor * 0.7f);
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
            if (_traffic == null || !_traffic.HasStreetViewCar ||
                Player == null)
                return;
            float d = Vector3.Distance(Player.transform.position,
                                       _traffic.StreetViewCarPosition);
            StreetViewCarNearby = d < 160f;
        }
    }
}
