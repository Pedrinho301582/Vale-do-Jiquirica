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
    /// Controles:
    /// - Celular: volante arrastável (canto inferior esquerdo),
    ///   pedais de freio e acelerador (canto inferior direito),
    ///   botões de câmera, porta e buzina.
    /// - PC: W/S ou setas aceleram/freiam, A/D esterçam,
    ///   V troca a câmera, P abre a porta, H buzina, G entra/sai.
    /// Câmeras: externa atrás do ônibus e interna no banco do
    /// motorista (painel, volante e rua pelo para-brisa grande).
    /// v0.7: colisão com casas/prédios (CollisionWorld, 3 círculos
    /// ao longo da carroceria): bate, freia no impacto e desliza
    /// raspando na parede — não atravessa mais a casa. A câmera
    /// externa também não entra dentro da parede.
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

        private GameObject _bus;
        private CarVisual _visual;
        private float _speed;        // m/s (negativo = ré)
        private float _steer;        // -1..1 (volante)
        private float _steerTarget;
        private float _yaw;
        private float _wheelSpin;
        private float _door01;
        private bool _doorOpen;
        private bool _interiorCam;
        private float _bodyRoll;
        private float _bodyPitch;
        private float _impactShake; // tranco curto ao bater na parede
        private float _fuel = 0.82f;   // painel vivo (v0.8, padrão
        private float _odometerKm;     // simulador de caminhão)
        private AudioSource _horn;
        private GUIStyle _btnStyle;
        private GUIStyle _speedStyle;
        private GUIStyle _smallStyle;
        private Texture2D _panelTex;
        private Texture2D _wheelTex;

        private const float MaxSpeed = 22.2f;    // 80 km/h
        private const float MaxReverse = -3.6f;  // ~13 km/h de ré
        private const float WheelBase = 6.20f;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Entra/sai do ônibus (botão do HUD ou tecla G).</summary>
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

            _bus = CarFactory.CreateUrbanBus(boot.CurrentCityName, 5);
            _bus.name = "OnibusDoJoao";
            _bus.transform.SetParent(transform, false);
            // Se nasceu encostado numa parede, sai dela antes de
            // aparecer (sem pulo visível: ainda não foi desenhado).
            Vector3 spawnPush;
            CollisionWorld.ResolveVehicle(ref pos, pos, _yaw,
                1.25f, 5.25f, pos.y, pos.y + 3.10f, out spawnPush);
            _bus.transform.position = pos;
            _bus.transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            _visual = _bus.GetComponent<CarVisual>();
            _speed = 0f;
            _steer = 0f;
            _steerTarget = 0f;
            _door01 = 0f;
            _doorOpen = false;
            _interiorCam = false;

            player.Flying = false;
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
                Vector3 pos = _bus.transform.position + side +
                              _bus.transform.forward * 3.4f;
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
                    boot.Player.Teleport(pos, _yaw);
                }
                Destroy(_bus);
            }
            _bus = null;
            _visual = null;
            _speed = 0f;
            _impactShake = 0f;
        }

        /// <summary>Troca de cidade/qualidade: o ônibus some junto
        /// com a cidade antiga e o jogador volta a andar.</summary>
        public void OnCityChanged()
        {
            if (_bus == null) return;
            Destroy(_bus);
            _bus = null;
            _visual = null;
            _speed = 0f;
            Bootstrap boot = Bootstrap.Instance;
            if (boot != null && boot.Player != null)
                boot.Player.InputLocked = false;
            if (boot != null && boot.MainCamera != null)
                boot.MainCamera.fieldOfView = 62f;
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.G)) ToggleDrive();
            if (_bus == null) return;
            if (Input.GetKeyDown(KeyCode.V)) _interiorCam = !_interiorCam;
            if (Input.GetKeyDown(KeyCode.P)) ToggleDoor();
            if (Input.GetKeyDown(KeyCode.H)) Honk();

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float throttle = 0f;   // -1 freio/ré .. 1 acelerador
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))
                throttle += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))
                throttle -= 1f;
            throttle += TouchThrottle;
            throttle = Mathf.Clamp(throttle, -1f, 1f);

            float keySteer = 0f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))
                keySteer -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow))
                keySteer += 1f;
            if (keySteer != 0f) _steerTarget = keySteer;
            else if (!WheelDragging && TouchSteer == 0f)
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
            // e só na câmera interna).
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
                float yawRate = _speed / WheelBase *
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
                        ref pos, prev, _yaw, 1.25f, 5.25f,
                        pos.y, pos.y + 3.10f, out push) &&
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
            _wheelSpin += _speed * dt / 0.48f * Mathf.Rad2Deg;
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
            Vector3 busPos = _bus.transform.position;
            Quaternion busRot = Quaternion.Euler(0f, _yaw, 0f);

            if (_interiorCam)
            {
                // Banco do motorista: painel e volante na frente,
                // rua pelo para-brisa grande (estilo Rodobus).
                Vector3 seat = busPos + busRot * new Vector3(-0.65f, 2.02f, 3.55f);
                player.position = seat;
                player.rotation = busRot;
                Camera cam = player.GetComponentInChildren<Camera>();
                if (cam != null)
                    cam.transform.localRotation = Quaternion.Euler(3f, 0f, 0f);
            }
            else
            {
                // Câmera externa atrás e acima, suave.
                // Auditoria 20/12: 14,5 m atras e 6,2 m acima fazia o
                // onibus de 10,5 m parecer miniatura. Mais perto e
                // mais baixo, ele volta a ter o tamanho dele.
                Vector3 back = busPos - busRot * Vector3.forward * 11.5f +
                               Vector3.up * 4.6f;
                float minY = TerrainHeight.Sample(back.x, back.z) + 2.2f;
                if (back.y < minY) back.y = minY;
                // Câmera externa não entra na parede da casa atrás.
                Vector3 camPush;
                CollisionWorld.ResolveCircle(ref back, busPos, 0.45f,
                    back.y - 1.7f, back.y + 0.4f, out camPush);
                player.position = Vector3.Lerp(player.position, back,
                                               Mathf.Clamp01(Time.deltaTime * 4.5f));
                Vector3 lookAt = busPos + busRot * Vector3.forward * 7f +
                                 Vector3.up * 1.6f;
                Vector3 dir = lookAt - player.position;
                if (dir.sqrMagnitude > 0.01f)
                {
                    Quaternion look = Quaternion.LookRotation(dir.normalized,
                                                              Vector3.up);
                    player.rotation = Quaternion.Slerp(player.rotation, look,
                        Mathf.Clamp01(Time.deltaTime * 5f));
                    Camera cam = player.GetComponentInChildren<Camera>();
                    if (cam != null)
                    {
                        // O pitch vai no jogador; câmera reta.
                        float pitch = look.eulerAngles.x;
                        if (pitch > 180f) pitch -= 360f;
                        player.rotation = Quaternion.Euler(0f,
                            look.eulerAngles.y, 0f);
                        cam.transform.localRotation =
                            Quaternion.Euler(pitch, 0f, 0f);
                    }
                }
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

        // ---------------- controles de toque (OnGUI) ----------------

        private float TouchThrottle;
        private float TouchSteer;
        private bool WheelDragging;
        private int _wheelTouchId = -1;
        private float _lastWheelAngle;

        private void EnsureStyles()
        {
            float s = Hud.UiScale;
            if (_btnStyle != null &&
                Mathf.Abs(_btnStyle.fontSize - 17f * s) < 2f) return;
            _btnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.RoundToInt(17f * s),
                fontStyle = FontStyle.Bold,
            };
            _speedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(34f * s),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white },
            };
            _smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(14f * s),
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white },
            };
            if (_panelTex == null)
            {
                _panelTex = new Texture2D(1, 1);
                _panelTex.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.45f));
                _panelTex.Apply();
                _wheelTex = MakeWheelTexture(256);
            }
        }

        /// <summary>Volante desenhado em código (aro + raios).</summary>
        private static Texture2D MakeWheelTexture(int size)
        {
            var tex = new Texture2D(size, size);
            float c = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x - c, dy = y - c;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) / c;
                    float ang = Mathf.Atan2(dy, dx);
                    bool rim = dist > 0.82f && dist < 0.99f;
                    bool hub = dist < 0.20f;
                    bool spoke = dist >= 0.20f && dist <= 0.84f &&
                        (Mathf.Abs(Mathf.Sin(ang)) < 0.10f && dy < 0f ||
                         Mathf.Abs(Mathf.Cos(ang)) < 0.10f && dy > 0f);
                    float a = rim || hub || spoke ? 0.88f : 0f;
                    tex.SetPixel(x, y, new Color(0.10f, 0.10f, 0.12f, a));
                }
            tex.Apply();
            return tex;
        }

        private void OnGUI()
        {
            if (_bus == null) return;
            EnsureStyles();
            float s = Hud.UiScale;

            // Velocímetro + marcha
            float kmh = Mathf.Abs(_speed) * 3.6f;
            string gear = _speed < -0.2f ? "R" : _speed > 0.2f ? "D" : "N";
            var speedRect = new Rect(Screen.width / 2f - 90f * s,
                                     Screen.height - 118f * s,
                                     180f * s, 58f * s);
            GUI.DrawTexture(speedRect, _panelTex);
            GUI.Label(speedRect, Mathf.RoundToInt(kmh) + " km/h  " + gear,
                      _speedStyle);
            if (_door01 > 0.25f)
                GUI.Label(new Rect(Screen.width / 2f - 120f * s,
                                   Screen.height - 150f * s, 240f * s, 26f * s),
                          "Porta aberta", _smallStyle);
            if (_interiorCam)
                DrawLiveDashboard(s, kmh, gear);

            // Volante arrastável (canto inferior esquerdo)
            float wheelR = Mathf.Min(Screen.width, Screen.height) * 0.17f;
            Vector2 wheelCenterGui = new Vector2(wheelR + 26f * s,
                                                 Screen.height - wheelR - 26f * s);
            HandleWheelTouch(wheelCenterGui, wheelR);
            Matrix4x4 oldMatrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(_steer * 115f, wheelCenterGui);
            GUI.DrawTexture(new Rect(wheelCenterGui.x - wheelR,
                                     wheelCenterGui.y - wheelR,
                                     wheelR * 2f, wheelR * 2f), _wheelTex);
            GUI.matrix = oldMatrix;

            // Pedais (canto inferior direito): freio e acelerador
            float pw = 96f * s, ph = 128f * s, margin = 14f * s;
            float px = Screen.width - pw - margin;
            float py = Screen.height - ph - margin;
            bool accel = GUI.RepeatButton(new Rect(px, py, pw, ph),
                                          "ACELERAR", _btnStyle);
            bool brake = GUI.RepeatButton(
                new Rect(px - pw - margin, py + ph * 0.22f, pw, ph * 0.78f),
                "FREIO", _btnStyle);
            TouchThrottle = (accel ? 1f : 0f) + (brake ? -1f : 0f);

            // Botões acima dos pedais: câmera, porta, buzina, sair
            float bw = 118f * s, bh = 50f * s;
            float bx = Screen.width - bw - margin;
            float by = py - bh - margin;
            if (GUI.Button(new Rect(bx, by, bw, bh),
                           _interiorCam ? "Camera fora" : "Camera dentro",
                           _btnStyle))
                _interiorCam = !_interiorCam;
            by -= bh + margin;
            if (GUI.Button(new Rect(bx, by, bw, bh),
                           _doorOpen ? "Fechar porta" : "Abrir porta",
                           _btnStyle))
                ToggleDoor();
            by -= bh + margin;
            if (GUI.Button(new Rect(bx, by, bw, bh), "Buzina", _btnStyle))
                Honk();
            by -= bh + margin;
            Color oldBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.85f, 0.35f, 0.25f);
            if (GUI.Button(new Rect(bx, by, bw, bh), "Sair do onibus",
                           _btnStyle))
                ExitBus();
            GUI.backgroundColor = oldBg;
        }

        /// <summary>Painel vivo da cabine (v0.8, régua do simulador
        /// de caminhão): conta-giros, combustível que baixa rodando,
        /// temperatura, odômetro e luzes de aviso — tudo reagindo
        /// ao dirigir, desenhado em código.</summary>
        private void DrawLiveDashboard(float s, float kmh, string gear)
        {
            float rpm = 650f + Mathf.Clamp01(kmh / 80f) * 1650f +
                        Mathf.Abs(TouchThrottle) * 350f;
            float temp = 82f + Mathf.Clamp01(kmh / 80f) * 14f;
            float w = 430f * s, h = 86f * s;
            var rect = new Rect(Screen.width / 2f - w / 2f,
                                Screen.height - 118f * s - h - 8f * s,
                                w, h);
            GUI.DrawTexture(rect, _panelTex);
            string line1 = string.Format(
                "RPM {0:0}   Marcha {1}   {2:0} km/h",
                rpm, gear, kmh);
            string line2 = string.Format(
                "Combustivel {0:0}%   Temp {1:0}C   Odometro {2:0.0} km{3}",
                _fuel * 100f, temp, _odometerKm,
                _door01 > 0.25f ? "   PORTA" : "");
            GUI.Label(new Rect(rect.x, rect.y + 6f * s, w, 34f * s),
                      line1, _smallStyle);
            GUI.Label(new Rect(rect.x, rect.y + 40f * s, w, 34f * s),
                      line2, _smallStyle);
            // barra de combustível
            var barBg = new Rect(rect.x + 18f * s, rect.y + h - 14f * s,
                                 w - 36f * s, 7f * s);
            GUI.DrawTexture(barBg, _panelTex);
            Color old = GUI.color;
            GUI.color = _fuel < 0.18f
                ? new Color(1f, 0.35f, 0.25f)
                : new Color(0.35f, 0.95f, 0.45f);
            GUI.DrawTexture(new Rect(barBg.x, barBg.y,
                                     barBg.width * _fuel, barBg.height),
                            Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>Arrastar o volante gira a direção, como nos
        /// simuladores de ônibus do celular.</summary>
        private void HandleWheelTouch(Vector2 centerGui, float radius)
        {
            TouchSteer = 0f;
            // Toque usa origem embaixo; GUI usa origem no topo.
            Vector2 centerTouch = new Vector2(centerGui.x,
                                              Screen.height - centerGui.y);
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.phase == TouchPhase.Began &&
                    _wheelTouchId == -1 &&
                    Vector2.Distance(touch.position, centerTouch) < radius * 1.25f)
                {
                    _wheelTouchId = touch.fingerId;
                    _lastWheelAngle = AngleOf(touch.position - centerTouch);
                }
                else if (touch.fingerId == _wheelTouchId)
                {
                    if (touch.phase == TouchPhase.Moved ||
                        touch.phase == TouchPhase.Stationary)
                    {
                        float ang = AngleOf(touch.position - centerTouch);
                        float delta = Mathf.DeltaAngle(_lastWheelAngle, ang);
                        _lastWheelAngle = ang;
                        // Girar o dedo no sentido horário = virar à direita
                        _steerTarget = Mathf.Clamp(
                            _steerTarget - delta / 115f, -1f, 1f);
                        TouchSteer = _steerTarget;
                    }
                    else if (touch.phase == TouchPhase.Ended ||
                             touch.phase == TouchPhase.Canceled)
                    {
                        _wheelTouchId = -1;
                    }
                }
            }
            WheelDragging = _wheelTouchId != -1;
            if (WheelDragging) TouchSteer = _steerTarget;
        }

        private static float AngleOf(Vector2 v)
        {
            return Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
        }
    }
}
