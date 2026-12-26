using UnityEngine;

namespace GemeoDigital
{
    /// <summary>
    /// Jogador em primeira pessoa, sempre com o pé no chão
    /// (ordem do João em 24/12/2026: nem voar).
    /// - Teclado/mouse: WASD/setas + mouse (clique para capturar),
    ///   Shift corre. Para outra cidade, viaja-se pela estrada
    ///   (a pé ou dirigindo o ônibus) — nenhum atalho de viagem.
    /// - SEM botões na tela (ordem do João): no celular, gestos
    ///   invisíveis (GestosToque, 26/12/2026) — arrastar olha,
    ///   segurar metade esquerda anda, 2 dedos corre.
    /// Andar mantém os olhos a ~1,7 m do chão seguindo o relevo
    /// real: sobe e desce as ladeiras junto com as ruas.
    /// Colisão com casas/prédios (CollisionWorld): desliza ao
    /// longo da parede, não atravessa.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        // Auditoria de escala 20/12: andar era 6 m/s = 21,6 km/h
        // (corrida de atleta), o que encolhia a cidade percebida.
        // Agora o joystick cheio e passo apressado de verdade
        // (2,4 m/s = 8,6 km/h); o botao rapido corre (~6,7 m/s).
        public float WalkSpeed = 2.4f;    // m/s
        public float EyeHeight = 1.7f;
        public float MouseSensitivity = 2.4f;

        private float _yaw;
        private float _pitch;
        private Camera _camera;
        private float _bobPhase;   // balanço leve ao andar
        private float _bobAmount;

        /// <summary>Dirigindo o ônibus (DriveSystem), quem move o
        /// jogador é a câmera do ônibus; o andar pausa.</summary>
        public bool InputLocked;

        private void Awake()
        {
            _camera = GetComponentInChildren<Camera>();
            Vector3 e = transform.eulerAngles;
            _yaw = e.y;
        }

        /// <summary>Coloca o jogador num ponto: só abertura do jogo
        /// em Mutuípe e descida do ônibus pela porta. Não é viagem
        /// entre cidades (isso é pela estrada).</summary>
        public void PlaceAt(Vector3 position, float yawDegrees)
        {
            transform.position = position;
            _yaw = yawDegrees;
            _pitch = 0f;
            ApplyRotation();
        }

        private void Update()
        {
            if (InputLocked)
            {
                // Dirigindo, a câmera é do ônibus: sem balanço residual.
                _bobAmount = 0f;
                if (_camera != null)
                    _camera.transform.localPosition = Vector3.zero;
                return;
            }
            Vector2 move = ReadKeyboardMove();
            // Gestos no celular (sem botões): segurar esquerda anda,
            // 2 dedos corre, arrastar olha.
            if (GestosToque.Andar) move.y += 1f;
            bool fast = Input.GetKey(KeyCode.LeftShift) ||
                        Input.GetKey(KeyCode.RightShift) ||
                        GestosToque.Correr;
            if (GestosToque.OlharDelta.sqrMagnitude > 0f &&
                !PhoneHud.IsOpen && !Hud.HelpOpen)
            {
                _yaw += GestosToque.OlharDelta.x;
                _pitch = Mathf.Clamp(
                    _pitch + GestosToque.OlharDelta.y, -85f, 85f);
                ApplyRotation();
            }
            HandleMouseLook();

            Move(move, fast);
        }


        // ---------------- PC ----------------

        private Vector2 ReadKeyboardMove()
        {
            float x = 0f, y = 0f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) y += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) y -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 1f;
            return new Vector2(x, y);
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
            if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
            {
                // Só captura o mouse se o clique não foi na margem
                // superior da tela.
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

        // ---------------- movimento ----------------

        private void Move(Vector2 move, bool fast)
        {
            if (move.sqrMagnitude > 1f) move.Normalize();
            float speed = WalkSpeed * (fast ? 2.8f : 1f);
            float dt = Time.deltaTime;

            Quaternion yawRot = Quaternion.Euler(0f, _yaw, 0f);
            Vector3 forward = yawRot * Vector3.forward;
            Vector3 right = yawRot * Vector3.right;

            Vector3 displacement =
                (forward * move.y + right * move.x) * speed * dt;

            // Colisão em subpassos curtos (<= 0,25 m): mesmo correndo,
            // nenhum passo pula uma parede fina.
            // O círculo do corpo tem 0,38 m de raio andando.
            Vector3 p = transform.position;
            float horizontal = Mathf.Sqrt(displacement.x * displacement.x +
                                          displacement.z * displacement.z);
            int steps = (int)Mathf.Clamp(
                Mathf.CeilToInt(horizontal / 0.25f), 1, 24);
            Vector3 stepDelta = displacement / steps;
            for (int i = 0; i < steps; i++)
            {
                Vector3 prev = p;
                p += stepDelta;
                float feetY = TerrainHeight.Sample(p.x, p.z);
                Vector3 push;
                CollisionWorld.ResolveCircle(
                    ref p, prev, 0.38f,
                    feetY, feetY + 1.80f, out push);
            }

            float groundY = TerrainHeight.Sample(p.x, p.z);
            // Pé no chão: olhos a 1,7 m, suavizado para não tremer
            // nas mudanças de declive da grade do relevo.
            float targetY = groundY + EyeHeight;
            p.y = Mathf.Lerp(transform.position.y, targetY,
                             Mathf.Clamp01(Time.deltaTime * 7f));
            if (Mathf.Abs(p.y - targetY) > 6f) p.y = targetY;
            transform.position = p;

            // Balanço de cabeça discreto ao andar (some parado):
            // dá sensação de corpo sem enjoar.
            float moveAmount = (dt > 0f)
                ? Mathf.Clamp01(horizontal / dt / WalkSpeed) : 0f;
            _bobAmount = Mathf.Lerp(_bobAmount, moveAmount,
                                    Mathf.Clamp01(dt * 6f));
            if (_bobAmount > 0.01f && _camera != null)
            {
                _bobPhase += dt * (fast ? 11f : 8.5f);
                float bobY = Mathf.Sin(_bobPhase * 2f) * 0.028f *
                             _bobAmount;
                float bobX = Mathf.Sin(_bobPhase) * 0.016f * _bobAmount;
                _camera.transform.localPosition =
                    new Vector3(bobX, bobY, 0f);
            }
            else if (_camera != null)
                _camera.transform.localPosition = Vector3.zero;
        }

        private void ApplyRotation()
        {
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (_camera != null)
                _camera.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }
    }
}
