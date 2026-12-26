using UnityEngine;

namespace GemeoDigital
{
    /// <summary>
    /// Modo dirigir (v0.6, a régua virou o Rodobus Simulador):
    /// o João assume o volante de um ônibus urbano nas ruas reais
    /// da cidade. Física arcade própria, sem Rigidbody (leve para o
    /// Moto G60): aceleração/freio/ré suaves, direção que esterça
    /// menos em velocidade, balanço de carroceria nas curvas e nas
    /// freadas, rodas girando/esterçando, luz de freio e setas.
    ///
    /// Controles: W/S ou setas aceleram/freiam, A/D esterçam,
    /// arrastar o mouse olha ao redor da cabine, F3 entra/sai do
    /// ônibus, F5 porta, F6 buzina, F7 farol, F8 limpador.
    /// No celular (26/12/2026): gestos p/ as ações e, dirigindo,
    /// os ÚNICOS controles visíveis são volante e pedais
    /// (GestosToque) — somem ao sair do ônibus.
    /// Câmera somente em primeira pessoa (ordem do João em
    /// 24/12/2026): olhos do motorista no banco, com painel,
    /// volante e rua pelo para-brisa grande. Não existe vista
    /// de fora do ônibus nem alternância de câmera.
    /// v0.7: colisão com casas/prédios (CollisionWorld, 3 círculos
    /// ao longo da carroceria): bate, freia no impacto e desliza
    /// raspando na parede — não atravessa mais a casa.
    /// </summary>
    public class DriveSystem : MonoBehaviour
    {
        public static DriveSystem Instance { get; private set; }
        public static bool IsDriving
        {
            get { return Instance != null && Instance._bus != null; }
        }
        /// <summary>Ônibus do João p/ o tráfego frear atrás dele
        /// em vez de atravessar (22/12).</summary>
        public static Vector3 BusPosition
        {
            get { return IsDriving ? Instance._bus.transform.position
                                   : Vector3.zero; }
        }
        public static Vector3 BusForward
        {
            get { return IsDriving ? Instance._bus.transform.forward
                                   : Vector3.forward; }
        }
        public static float BusSpeed
        {
            get { return IsDriving ? Instance._speed : 0f; }
        }
        /// <summary>Meio comprimento real do micro-ônibus do João
        /// (p/ o tráfego frear com a folga certa).</summary>
        public static float BusHalfLength
        {
            get
            {
                return IsDriving && Instance._visual != null
                    ? Instance._visual.LengthMeters * 0.5f : 4.60f;
            }
        }

        private GameObject _bus;
        private CarVisual _visual;
        private float _speed;        // m/s (negativo = ré)
        private float _steer;        // -1..1 (volante)
        private float _steerTarget;
        private float _yaw;
        private float _wheelSpin;
        private float _door01;
        private bool _doorOpen;
        private float _lookYaw;    // olhar ao redor da cabine,
        private float _lookPitch;  // sempre dos olhos do motorista
        private bool _lookDragging;
        private Vector2 _lastLookPos;
        private float _bodyRoll;
        private float _bodyPitch;
        private float _impactShake; // tranco curto ao bater na parede
        private float _fuel = 0.82f;   // painel vivo (v0.8, padrão
        private float _odometerKm;     // simulador de caminhão)
        private AudioSource _horn;
        private Light _headlightL, _headlightR;
        private bool _headlightsOn;
        private GUIStyle _speedStyle, _speedUnitStyle, _gearStyle;
        private GUIStyle _dashLabelStyle;
        private GUIStyle _doorStyle;
        private float _styleScale = -1f;
        private Camera _playerCam; // cache: GetComponentInChildren
                                   // a cada LateUpdate era varredura
        private string _dashLine1, _dashLine2, _speedText;
        private float _dashNextTime;
        private int _speedShown = -1;

        private const float MaxSpeed = 22.2f;    // 80 km/h
        private const float MaxReverse = -3.6f;  // ~13 km/h de ré
        private float _wheelBase = 5.10f; // do micro inclinado

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Entra/sai do ônibus (tecla F3).</summary>
        public void ToggleDrive()
        {
            if (_bus != null) ExitBus();
            else EnterBus();
        }

        private void EnterBus()
        {
            Bootstrap boot = Bootstrap.Instance;
            if (boot == null || boot.Player == null || boot.IsLoading) return;
            PlayerController player = boot.Player;

            // O ônibus nasce onde o jogador está, apontando para onde
            // ele olha (ele costuma estar na rua). Chão segue o relevo.
            Vector3 pos = player.transform.position;
            _yaw = player.transform.eulerAngles.y;
            pos.y = TerrainHeight.Sample(pos.x, pos.z) + 0.08f;

            // O João dirige a silhueta urbana de frente inclinada
            // e grade larga (9,20 m), com a cabine/painel e a UI
            // moderna de sempre.
            _bus = CarFactory.CreateUrbanBus(boot.CurrentCityName, 5,
                                             BusVariant.UrbanoInclinado);
            _bus.name = "OnibusDoJoao";
            _bus.transform.SetParent(transform, false);
            _visual = _bus.GetComponent<CarVisual>();
            _wheelBase = _visual.WheelBaseMeters;
            // Se nasceu encostado numa parede, sai dela antes de
            // aparecer (sem pulo visível: ainda não foi desenhado).
            Vector3 spawnPush;
            CollisionWorld.ResolveVehicle(ref pos, pos, _yaw,
                _visual.WidthMeters * 0.5f,
                _visual.LengthMeters * 0.5f,
                pos.y, pos.y + _visual.HeightMeters + 0.05f,
                out spawnPush);
            _bus.transform.position = pos;
            _bus.transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            _speed = 0f;
            _steer = 0f;
            _steerTarget = 0f;
            _door01 = 0f;
            _doorOpen = false;
            _lookYaw = 0f;
            _lookPitch = 0f;
            _lookDragging = false;

            // Farois do onibus do Joao (F7 liga/desliga; feixe real
            // na frente, sem botao na tela).
            _headlightsOn = false;
            _headlightL = MakeHeadlight(-0.78f);
            _headlightR = MakeHeadlight(0.78f);
            player.InputLocked = true;
            if (Cursor.lockState == CursorLockMode.Locked)
                Cursor.lockState = CursorLockMode.None;
        }

        private void ExitBus()
        {
            Bootstrap boot = Bootstrap.Instance;
            if (_bus != null)
            {
                // Desce pela porta, do lado direito do ônibus.
                Vector3 side = _bus.transform.right * 2.6f;
                float doorForward = _visual != null
                    ? _visual.LengthMeters * 0.5f - 0.85f : 3.75f;
                Vector3 pos = _bus.transform.position + side +
                              _bus.transform.forward * doorForward;
                pos.y = TerrainHeight.Sample(pos.x, pos.z) +
                        (boot != null && boot.Player != null
                            ? boot.Player.EyeHeight : 1.7f);
                // Desce na calçada, não dentro da parede da casa.
                Vector3 exitPush;
                CollisionWorld.ResolveCircle(ref pos, pos, 0.38f,
                    pos.y - 1.7f, pos.y + 0.1f, out exitPush);
                if (boot != null && boot.MainCamera != null)
                    boot.MainCamera.fieldOfView = 62f;
                if (boot != null && boot.Player != null)
                {
                    boot.Player.InputLocked = false;
                    boot.Player.PlaceAt(pos, _yaw);
                }
                Destroy(_bus);
            }
            _bus = null;
            _visual = null;
            _speed = 0f;
            _impactShake = 0f;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F3) || GestosToque.Onibus)
                ToggleDrive();
            if (_bus == null) return;
            HandleCabLook();
            if (Input.GetKeyDown(KeyCode.F5) || GestosToque.Porta)
                ToggleDoor();
            if (Input.GetKeyDown(KeyCode.F6) || GestosToque.Buzina)
                Honk();
            if (Input.GetKeyDown(KeyCode.F7) || GestosToque.Farol)
                ToggleHeadlights();
            if ((Input.GetKeyDown(KeyCode.F8) || GestosToque.Limpador) &&
                _visual != null)
                _visual.WipersManualOn = !_visual.WipersManualOn;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float throttle = 0f;   // -1 freio/ré .. 1 acelerador
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))
                throttle += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))
                throttle -= 1f;
            // Pedais visíveis do celular (segurar p/ acelerar/frear).
            throttle += GestosToque.Acelerador;
            throttle = Mathf.Clamp(throttle, -1f, 1f);

            float keySteer = 0f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))
                keySteer -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow))
                keySteer += 1f;
            if (GestosToque.VolanteAtivo)
                _steerTarget = GestosToque.Volante;
            else if (keySteer != 0f) _steerTarget = keySteer;
            else
                _steerTarget = Mathf.MoveTowards(_steerTarget, 0f, dt * 2.2f);
            _steer = Mathf.MoveTowards(_steer, _steerTarget, dt * 3.2f);

            bool doorBlocks = _door01 > 0.25f;
            if (throttle > 0f && !doorBlocks)
            {
                // 22/12: arrancada de ônibus (antes 3,4 m/s2, carro
                // esporte) e curva que deixa chegar aos 80 — com o
                // arrasto antigo o equilíbrio parava em ~64 km/h.
                float accel = 2.4f * (1f - Mathf.Clamp01(_speed / MaxSpeed) * 0.55f);
                _speed += accel * throttle * dt;
            }
            else if (throttle < 0f)
            {
                // Freio de ônibus andando p/ frente (antes 7,5 =
                // 0,76 g); ré devagar parado.
                float rate = _speed > 0.4f ? 5.2f : 1.4f;
                _speed += rate * throttle * dt;
            }
            // Resistência do ar/rolamento: solta o pedal e ele para.
            _speed = Mathf.MoveTowards(_speed, 0f, dt * (0.25f +
                     Mathf.Abs(_speed) * 0.020f));
            // Painel vivo conta AQUI, uma vez por frame (antes era
            // dentro do OnGUI: 2+ chamadas/frame contavam em dobro
            // e só com o painel visível).
            _fuel = Mathf.Max(0.05f,
                _fuel - Mathf.Abs(_speed) * dt * 0.00004f);
            _odometerKm += Mathf.Abs(_speed) * dt / 1000f;
            _speed = Mathf.Clamp(_speed, MaxReverse, MaxSpeed);

            // Direção: esterço máximo cai com a velocidade (ônibus
            // não vira igual a 60 km/h e parado na esquina).
            float speed01 = Mathf.Clamp01(Mathf.Abs(_speed) / MaxSpeed);
            float maxSteerDeg = Mathf.Lerp(34f, 9f, speed01);
            float steerDeg = _steer * maxSteerDeg;
            if (Mathf.Abs(_speed) > 0.05f)
            {
                float yawRate = _speed / _wheelBase *
                    Mathf.Tan(steerDeg * Mathf.Deg2Rad) * Mathf.Rad2Deg;
                _yaw += yawRate * dt;
            }

            Vector3 forward = Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
            Vector3 pos = _bus.transform.position;
            // Subpassos de até 0,4 m com colisão: a 80 km/h o ônibus
            // anda ~0,37 m por frame a 60 fps (0,74 m a 30 fps) e
            // nenhuma parede fina é pulada. Bater de frente para o
            // ônibus; raspar de lado só tira velocidade.
            float travel = _speed * dt;
            int steps = (int)Mathf.Clamp(
                Mathf.CeilToInt(Mathf.Abs(travel) / 0.4f), 1, 8);
            for (int i = 0; i < steps; i++)
            {
                Vector3 prev = pos;
                pos += forward * (travel / steps);
                Vector3 push;
                if (CollisionWorld.ResolveVehicle(
                        ref pos, prev, _yaw,
                        _visual.WidthMeters * 0.5f,
                        _visual.LengthMeters * 0.5f,
                        pos.y, pos.y + _visual.HeightMeters + 0.05f,
                        out push) &&
                    push.sqrMagnitude > 0.000001f)
                {
                    // Componente do empurrão contra o movimento =
                    // impacto. Frente: para. Raspão: perde um pouco.
                    float against = -Vector3.Dot(
                        push.normalized,
                        forward * (_speed < 0f ? -1f : 1f));
                    if (against > 0.55f)
                    {
                        if (Mathf.Abs(_speed) > 2.5f)
                            _impactShake = Mathf.Min(
                                1f, Mathf.Abs(_speed) / 14f);
                        _speed = 0f;
                        travel = 0f;
                    }
                    else if (against > 0.05f)
                        _speed *= 1f - 0.35f * against;
                }
            }
            float groundY = TerrainHeight.Sample(pos.x, pos.z) + 0.08f;
            pos.y = Mathf.Lerp(_bus.transform.position.y, groundY,
                               Mathf.Clamp01(dt * 6f));
            _bus.transform.position = pos;
            _impactShake = Mathf.MoveTowards(_impactShake, 0f, dt * 2.6f);

            // Balanço da carroceria: rola na curva, mergulha no freio.
            float targetRoll = Mathf.Clamp(
                -_steer * speed01 * 3.2f, -3.2f, 3.2f);
            float targetPitch = throttle < 0f && _speed > 1f ? 1.1f
                              : throttle > 0f ? -0.5f : 0f;
            _bodyRoll = Mathf.Lerp(_bodyRoll, targetRoll, dt * 4f);
            _bodyPitch = Mathf.Lerp(_bodyPitch, targetPitch, dt * 4f);
            float slopePitch = Mathf.Clamp(
                -Mathf.Atan2(groundY - _bus.transform.position.y, 6f) *
                Mathf.Rad2Deg, -12f, 12f);
            float shake = _impactShake *
                Mathf.Sin(Time.time * 55f) * 1.4f;
            _bus.transform.rotation = Quaternion.Euler(
                slopePitch + _bodyPitch + shake, _yaw,
                _bodyRoll + shake * 0.6f);

            // Rodas, freio, setas e porta
            _wheelSpin += _speed * dt /
                Mathf.Max(0.30f, _visual.WheelRadius) * Mathf.Rad2Deg;
            if (_visual != null)
            {
                if (_visual.Wheels != null)
                    for (int i = 0; i < _visual.Wheels.Length; i++)
                    {
                        bool front = _visual.FrontWheels != null &&
                                     i < _visual.FrontWheels.Length;
                        _visual.Wheels[i].localRotation = Quaternion.Euler(
                            _wheelSpin, front ? steerDeg : 0f, 0f);
                    }
                _visual.SetBrake(throttle < 0f && _speed > 0.2f);
                // Volante 3D da cabine segue a mão do João (antes só
                // reagia à curva: parado esterçando, ele não mexia).
                _visual.SetSteeringWheelAngle(-_steer * 160f);
                bool blink = (Time.time * 1.6f) % 1f < 0.55f;
                _visual.SetIndicator(
                    _steerTarget > 0.35f ? 1
                    : _steerTarget < -0.35f ? -1 : 0, blink);
                _door01 = Mathf.MoveTowards(_door01, _doorOpen ? 1f : 0f,
                                            dt * 1.7f);
                _visual.SetDoorOpen(_door01);
            }
        }

        private void LateUpdate()
        {
            if (_bus == null) return;
            Bootstrap boot = Bootstrap.Instance;
            if (boot == null || boot.Player == null) return;
            // FOV abre um pouco com a velocidade (sensação de
            // estrada dos simuladores), volta ao sair do ônibus.
            if (boot.MainCamera != null)
            {
                float targetFov = 64f + Mathf.Clamp01(
                    Mathf.Abs(_speed) / MaxSpeed) * 7f;
                boot.MainCamera.fieldOfView = Mathf.Lerp(
                    boot.MainCamera.fieldOfView, targetFov,
                    Mathf.Clamp01(Time.deltaTime * 3f));
            }
            Transform player = boot.Player.transform;
            if (_playerCam == null)
                _playerCam = player.GetComponentInChildren<Camera>();
            Vector3 busPos = _bus.transform.position;
            Quaternion busRot = Quaternion.Euler(0f, _yaw, 0f);

            // Primeira pessoa somente: olhos do motorista no banco,
            // painel e volante na frente, rua pelo para-brisa
            // grande (estilo Rodobus). Olhar ao redor gira só a
            // cabeça; a posição continua fixa no banco.
            float seatZ = _visual != null
                ? _visual.LengthMeters * 0.5f - 1.40f : 3.20f;
            Vector3 seat = busPos + busRot *
                new Vector3(-0.63f, 2.02f, seatZ);
            player.position = seat;
            player.rotation = busRot;
            Camera cam = _playerCam;
            if (cam != null)
                cam.transform.localRotation = Quaternion.Euler(
                    3f + _lookPitch, _lookYaw, 0f);
        }

        /// <summary>Olhar ao redor dentro da cabine arrastando o
        /// mouse (PC) ou o dedo na parte livre da tela (celular).
        /// A câmera nunca sai dos olhos do motorista: só gira a
        /// cabeça, com limites de pescoço de verdade.</summary>
        private void HandleCabLook()
        {
            // Arrastar o mouse olha ao redor da cabine.
            Vector3 mouse3 = Input.mousePosition;
            Vector2 mouse = new Vector2(mouse3.x, mouse3.y);
            if (Input.GetMouseButtonDown(0) && IsCabLookZone(mouse))
            {
                _lookDragging = true;
                _lastLookPos = mouse;
            }
            if (_lookDragging && Input.GetMouseButton(0))
            {
                Vector2 delta = mouse - _lastLookPos;
                _lastLookPos = mouse;
                ApplyCabLook(delta, 0.22f);
            }
            if (!Input.GetMouseButton(0)) _lookDragging = false;
            // Celular: arrastar na parte de cima olha a cabine.
            if (GestosToque.OlharCabineDelta.sqrMagnitude > 0f)
                ApplyCabLook(GestosToque.OlharCabineDelta, 0.22f);
        }

        private void ApplyCabLook(Vector2 delta, float sensitivity)
        {
            _lookYaw = Mathf.Clamp(
                _lookYaw + delta.x * sensitivity, -75f, 75f);
            _lookPitch = Mathf.Clamp(
                _lookPitch - delta.y * sensitivity, -32f, 38f);
        }

        /// <summary>Parte livre da tela p/ olhar ao redor: fora da
        /// margem superior do HUD e do celular do jogo aberto.</summary>
        private static bool IsCabLookZone(Vector2 posFromBottom)
        {
            float fromTop = Screen.height - posFromBottom.y;
            if (fromTop < Hud.TopBarHeightPx) return false;
            if (PhoneHud.ContainsScreenPoint(posFromBottom)) return false;
            return true;
        }

        private Light MakeHeadlight(float x)
        {
            var go = new GameObject("FarolOnibus");
            go.transform.SetParent(_bus.transform, false);
            float front = _visual != null
                ? _visual.LengthMeters * 0.5f : 4.6f;
            go.transform.localPosition = new Vector3(x, 0.95f, front);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.spotAngle = 52f;
            light.range = 55f;
            light.intensity = 0f;
            // Desligado de verdade (25/12/2026): luz com intensidade
            // zero mas enabled entra na lista de luzes do forward.
            light.enabled = false;
            light.shadows = LightShadows.None;
            light.color = new Color(1f, 0.94f, 0.82f);
            return light;
        }

        /// <summary>F7: farol do ônibus liga/desliga.</summary>
        public void ToggleHeadlights()
        {
            _headlightsOn = !_headlightsOn;
            float intensity = _headlightsOn ? 2.6f : 0f;
            if (_headlightL != null)
            {
                _headlightL.enabled = _headlightsOn;
                _headlightL.intensity = intensity;
            }
            if (_headlightR != null)
            {
                _headlightR.enabled = _headlightsOn;
                _headlightR.intensity = intensity;
            }
        }

        public void ToggleDoor()
        {
            if (_bus == null) return;
            if (!_doorOpen && Mathf.Abs(_speed) > 1.2f) return; // só parado
            _doorOpen = !_doorOpen;
        }

        public void Honk()
        {
            if (_horn == null)
            {
                _horn = gameObject.AddComponent<AudioSource>();
                _horn.clip = MakeHornClip();
                _horn.volume = 0.55f;
            }
            if (!_horn.isPlaying) _horn.Play();
        }

        /// <summary>Buzina de ônibus sintetizada (dois tons), sem
        /// nenhum áudio de terceiros.</summary>
        private static AudioClip MakeHornClip()
        {
            const int rate = 22050;
            const float seconds = 0.7f;
            int samples = (int)(rate * seconds);
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Min(1f, t * 30f) *
                            Mathf.Min(1f, (seconds - t) * 8f);
                data[i] = env * 0.35f * (Mathf.Sin(t * 2f * Mathf.PI * 370f) +
                                         Mathf.Sin(t * 2f * Mathf.PI * 466f));
            }
            AudioClip clip = AudioClip.Create("BuzinaOnibus", samples, 1, rate,
                                              false);
            clip.SetData(data, 0);
            return clip;
        }

        // ---------------- velocímetro/painel (OnGUI) ----------------
        // Sem botões na tela (ordem do João): só instrumentos.

        private string SpeedText(float kmh)
        {
            int shown = Mathf.RoundToInt(kmh);
            if (shown != _speedShown)
            {
                _speedShown = shown;
                _speedText = shown.ToString();
            }
            return _speedText;
        }

        private void EnsureStyles()
        {
            float s = Hud.UiScale;
            if (_speedStyle != null && Mathf.Abs(_styleScale - s) < 0.02f)
                return;
            _styleScale = s;
            _speedStyle = UiTheme.Label(s, 40, UiTheme.TextMain, true,
                                        TextAnchor.MiddleCenter);
            _speedUnitStyle = UiTheme.Label(s, 14, UiTheme.TextFaint, true,
                                            TextAnchor.MiddleCenter);
            _gearStyle = UiTheme.Label(s, 20, Color.white, true,
                                       TextAnchor.MiddleCenter);
            _dashLabelStyle = UiTheme.Label(s, 14, UiTheme.TextMuted, true,
                                            TextAnchor.MiddleCenter);
            _doorStyle = UiTheme.Label(s, 14,
                new Color(0.18f, 0.10f, 0.02f), true,
                TextAnchor.MiddleCenter);
        }

        private void OnGUI()
        {
            if (_bus == null) return;
            EnsureStyles();
            float s = Hud.UiScale;

            // Velocímetro + marcha
            float kmh = Mathf.Abs(_speed) * 3.6f;
            string gear = _speed < -0.2f ? "R" : _speed > 0.2f ? "D" : "N";
            var speedRect = new Rect(Screen.width / 2f - 105f * s,
                                     Screen.height - 128f * s,
                                     210f * s, 72f * s);
            UiTheme.DrawPanel(speedRect);
            GUI.Label(new Rect(speedRect.x + 8f * s, speedRect.y + 4f * s,
                               128f * s, 46f * s),
                      SpeedText(kmh), _speedStyle);
            GUI.Label(new Rect(speedRect.x + 8f * s, speedRect.y + 48f * s,
                               128f * s, 20f * s),
                      "km/h", _speedUnitStyle);
            var gearPill = new Rect(speedRect.x + speedRect.width - 58f * s,
                                    speedRect.y + 14f * s, 44f * s, 44f * s);
            UiTheme.DrawPill(gearPill,
                             gear == "R" ? UiTheme.Amber : UiTheme.Accent);
            GUI.Label(gearPill, gear, _gearStyle);
            if (_door01 > 0.25f)
            {
                var doorPill = new Rect(Screen.width / 2f - 95f * s,
                                        Screen.height - 164f * s,
                                        190f * s, 30f * s);
                UiTheme.DrawPill(doorPill, UiTheme.Amber);
                GUI.Label(doorPill, "Porta aberta", _doorStyle);
            }
            DrawLiveDashboard(s, kmh, gear);

        }

        /// <summary>Painel vivo da cabine (v0.8, régua do simulador
        /// de caminhão): conta-giros, combustível que baixa rodando,
        /// temperatura, odômetro e luzes de aviso — tudo reagindo
        /// ao dirigir, desenhado em código.</summary>
        private void DrawLiveDashboard(float s, float kmh, string gear)
        {
            float rpm = 650f + Mathf.Clamp01(kmh / 80f) * 1650f +
                        (Input.GetKey(KeyCode.W) ? 350f : 0f);
            float temp = 82f + Mathf.Clamp01(kmh / 80f) * 14f;
            float w = 430f * s, h = 92f * s;
            var rect = new Rect(Screen.width / 2f - w / 2f,
                                Screen.height - 140f * s - h - 8f * s,
                                w, h);
            UiTheme.DrawPanel(rect);
            // Texto do painel a 10 Hz (25/12/2026): string.Format
            // 2x por OnGUI (layout+repaint) alocava sem mudar o
            // numero que o olho le.
            if (_dashLine1 == null || Time.time >= _dashNextTime)
            {
                _dashNextTime = Time.time + 0.1f;
                _dashLine1 = string.Format(
                    "RPM {0:0}    Marcha {1}    {2:0} km/h",
                    rpm, gear, kmh);
                _dashLine2 = string.Format(
                    "Combustível {0:0}%    Temp {1:0}°C    Odômetro {2:0.0} km{3}",
                    _fuel * 100f, temp, _odometerKm,
                    _door01 > 0.25f ? "    PORTA" : "");
            }
            string line1 = _dashLine1;
            string line2 = _dashLine2;
            GUI.Label(new Rect(rect.x, rect.y + 6f * s, w, 26f * s),
                      line1, _dashLabelStyle);
            // medidor de RPM (âmbar perto do limite)
            float rpm01 = Mathf.Clamp01((rpm - 650f) / 2350f);
            UiTheme.DrawMeter(
                new Rect(rect.x + 18f * s, rect.y + 36f * s,
                         w - 36f * s, 7f * s),
                rpm01, rpm01 > 0.8f ? UiTheme.Danger : UiTheme.Amber);
            GUI.Label(new Rect(rect.x, rect.y + 46f * s, w, 26f * s),
                      line2, _dashLabelStyle);
            // barra de combustível
            UiTheme.DrawMeter(
                new Rect(rect.x + 18f * s, rect.y + h - 16f * s,
                         w - 36f * s, 7f * s),
                _fuel, _fuel < 0.18f ? UiTheme.Danger : UiTheme.Accent);
        }

    }
}
