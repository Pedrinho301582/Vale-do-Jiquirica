using UnityEngine;

namespace GemeoDigital
{
    /// <summary>
    /// Jogador em primeira pessoa, PC e celular:
    /// - PC: WASD/setas + mouse (clique para capturar), F voa/anda,
    ///   Q/E ou Espaço/Ctrl sobe/desce voando, Shift acelera, 1-5 cidades.
    /// - Celular: joystick virtual (canto inferior esquerdo) para mover,
    ///   arrastar na tela para olhar; botões do HUD para voar e trocar
    ///   de cidade. Sem depender de teclado.
    /// Andar mantém os olhos a ~1,7 m do chão seguindo o relevo SRTM
    /// (v0.4): sobe e desce as ladeiras junto com as ruas.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        public bool Flying;
        public float WalkSpeed = 6f;      // m/s
        public float FlySpeed = 28f;      // m/s
        public float EyeHeight = 1.7f;
        public float MouseSensitivity = 2.4f;
        public float TouchSensitivity = 0.16f;

        private float _yaw;
        private float _pitch;
        private Camera _camera;

        // Toque
        private int _joystickTouchId = -1;
        private int _lookTouchId = -1;
        private Vector2 _joystickOrigin;
        private Vector2 _joystickValue;   // -1..1
        private Vector2 _lastLookPos;

        /// <summary>Dirigindo o ônibus (DriveSystem), quem move o
        /// jogador é a câmera do ônibus; o andar/voar pausa.</summary>
        public bool InputLocked;

        // Botões do HUD (celular)
        public bool TouchUpHeld;
        public bool TouchDownHeld;
        public bool TouchFastHeld;

        public Vector2 JoystickScreenPos { get; private set; }
        public Vector2 JoystickKnobOffset { get; private set; }
        public bool JoystickActive { get { return _joystickTouchId != -1; } }

        private void Awake()
        {
            _camera = GetComponentInChildren<Camera>();
            Vector3 e = transform.eulerAngles;
            _yaw = e.y;
        }

        public void Teleport(Vector3 position, float yawDegrees)
        {
            transform.position = position;
            _yaw = yawDegrees;
            _pitch = Flying ? -18f : 0f;
            ApplyRotation();
        }

        private void Update()
        {
            if (InputLocked) return;
            HandleKeyboardCityKeys();
            if (Input.GetKeyDown(KeyCode.F)) ToggleFly();

            Vector2 move = ReadKeyboardMove();
            float vertical = ReadKeyboardVertical();
            bool fast = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)
                        || TouchFastHeld;

            HandleMouseLook();
            HandleTouch(ref move);

            if (TouchUpHeld) vertical += 1f;
            if (TouchDownHeld) vertical -= 1f;

            Move(move, vertical, fast);
        }

        public void ToggleFly()
        {
            Flying = !Flying;
            if (!Flying)
            {
                Vector3 p = transform.position;
                p.y = TerrainHeight.Sample(p.x, p.z) + EyeHeight;
                transform.position = p;
                _pitch = 0f;
                ApplyRotation();
            }
            else
            {
                Vector3 p = transform.position;
                p.y = Mathf.Max(p.y, 25f);
                transform.position = p;
            }
        }

        // ---------------- PC ----------------

        private void HandleKeyboardCityKeys()
        {
            for (int i = 0; i < CityCatalog.Cities.Length; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) ||
                    Input.GetKeyDown(KeyCode.Keypad1 + i))
                {
                    if (Bootstrap.Instance != null)
                        Bootstrap.Instance.GoToCity(i);
                }
            }
        }

        private Vector2 ReadKeyboardMove()
        {
            float x = 0f, y = 0f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) y += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) y -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 1f;
            return new Vector2(x, y);
        }

        private float ReadKeyboardVertical()
        {
            float v = 0f;
            if (Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.Space)) v += 1f;
            if (Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.LeftControl)) v -= 1f;
            return v;
        }

        private void HandleMouseLook()
        {
            // Com o celular do jogo aberto, o mouse fica livre para
            // tocar nos apps (o jogo continua rodando atrás).
            if (PhoneHud.IsOpen)
            {
                if (Cursor.lockState == CursorLockMode.Locked)
                    Cursor.lockState = CursorLockMode.None;
                return;
            }
            if (Input.touchCount > 0) return;
            if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
            {
                // Só captura o mouse se o clique não foi num botão do HUD
                // (faixa superior da tela).
                if (Input.mousePosition.y < Screen.height - Hud.TopBarHeightPx)
                    Cursor.lockState = CursorLockMode.Locked;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
                Cursor.lockState = CursorLockMode.None;

            if (Cursor.lockState == CursorLockMode.Locked)
            {
                _yaw += Input.GetAxis("Mouse X") * MouseSensitivity;
                _pitch -= Input.GetAxis("Mouse Y") * MouseSensitivity;
                _pitch = Mathf.Clamp(_pitch, -85f, 85f);
                ApplyRotation();
            }
        }

        // ---------------- Celular (toque) ----------------

        private void HandleTouch(ref Vector2 move)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                Vector2 pos = touch.position; // origem embaixo-esquerda

                switch (touch.phase)
                {
                    case TouchPhase.Began:
                        // Toque no celular do jogo é dos apps, não do
                        // joystick nem da câmera.
                        if (PhoneHud.ContainsScreenPoint(pos))
                            break;
                        if (IsInJoystickZone(pos) && _joystickTouchId == -1)
                        {
                            _joystickTouchId = touch.fingerId;
                            _joystickOrigin = pos;
                            _joystickValue = Vector2.zero;
                        }
                        else if (_lookTouchId == -1 && !IsInHudZone(pos))
                        {
                            _lookTouchId = touch.fingerId;
                            _lastLookPos = pos;
                        }
                        break;

                    case TouchPhase.Moved:
                    case TouchPhase.Stationary:
                        if (touch.fingerId == _joystickTouchId)
                        {
                            float radius = JoystickRadiusPx();
                            Vector2 delta = (pos - _joystickOrigin) / radius;
                            _joystickValue = Vector2.ClampMagnitude(delta, 1f);
                        }
                        else if (touch.fingerId == _lookTouchId)
                        {
                            Vector2 delta = pos - _lastLookPos;
                            _lastLookPos = pos;
                            _yaw += delta.x * TouchSensitivity;
                            _pitch -= delta.y * TouchSensitivity;
                            _pitch = Mathf.Clamp(_pitch, -85f, 85f);
                            ApplyRotation();
                        }
                        break;

                    case TouchPhase.Ended:
                    case TouchPhase.Canceled:
                        if (touch.fingerId == _joystickTouchId)
                        {
                            _joystickTouchId = -1;
                            _joystickValue = Vector2.zero;
                        }
                        if (touch.fingerId == _lookTouchId)
                            _lookTouchId = -1;
                        break;
                }
            }

            if (_joystickTouchId != -1)
            {
                move += _joystickValue;
                JoystickScreenPos = _joystickOrigin;
                JoystickKnobOffset = _joystickValue * JoystickRadiusPx() * 0.55f;
            }
        }

        public static float JoystickRadiusPx()
        {
            return Mathf.Min(Screen.width, Screen.height) * 0.14f;
        }

        private bool IsInJoystickZone(Vector2 pos)
        {
            return pos.x < Screen.width * 0.45f && pos.y < Screen.height * 0.55f;
        }

        private bool IsInHudZone(Vector2 pos)
        {
            // Faixa superior (botões de cidade) e coluna de botões à direita
            float fromTop = Screen.height - pos.y;
            if (fromTop < Hud.TopBarHeightPx) return true;
            if (pos.x > Screen.width - Hud.SideButtonsWidthPx &&
                pos.y < Screen.height * 0.62f) return true;
            return false;
        }

        // ---------------- movimento ----------------

        private void Move(Vector2 move, float vertical, bool fast)
        {
            if (move.sqrMagnitude > 1f) move.Normalize();
            float speed = (Flying ? FlySpeed : WalkSpeed) * (fast ? 3.2f : 1f);
            float dt = Time.deltaTime;

            Quaternion yawRot = Quaternion.Euler(0f, _yaw, 0f);
            Vector3 forward = yawRot * Vector3.forward;
            Vector3 right = yawRot * Vector3.right;

            Vector3 displacement;
            if (Flying)
            {
                // Voando, "para frente" segue para onde a câmera olha
                Vector3 camForward = _camera != null
                    ? _camera.transform.forward : forward;
                displacement = (camForward * move.y + right * move.x) * speed * dt;
                displacement += Vector3.up * vertical * speed * 0.7f * dt;
            }
            else
            {
                displacement = (forward * move.y + right * move.x) * speed * dt;
            }

            Vector3 p = transform.position + displacement;
            float groundY = TerrainHeight.Sample(p.x, p.z);
            if (Flying)
                p.y = Mathf.Clamp(p.y, groundY + 2.0f, groundY + 650f);
            else
            {
                // Olhos a 1,7 m do chão, suavizado para não tremer
                // nas mudanças de declive da grade SRTM.
                float targetY = groundY + EyeHeight;
                p.y = Mathf.Lerp(transform.position.y, targetY,
                                 Mathf.Clamp01(Time.deltaTime * 7f));
                if (Mathf.Abs(p.y - targetY) > 6f) p.y = targetY;
            }
            transform.position = p;
        }

        private void ApplyRotation()
        {
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (_camera != null)
                _camera.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }
    }
}
