using UnityEngine;

namespace GemeoDigital
{
    /// <summary>
    /// Acenar (v0.6): o João perguntou "Como é que eu
    /// aceno?" jogando — agora acena para a rua (pedestres, ônibus
    /// e quem estiver passando). Um braço com mão aparece no canto
    /// da tela e acena de verdade (sobe e balança).
    /// Tecla F4 (sem botões na tela, ordem do João em 24/12/2026).
    /// </summary>
    public class WaveHand : MonoBehaviour
    {
        public static WaveHand Instance { get; private set; }
        /// <summary>Texto do último aceno (o HUD mostra por uns segundos).</summary>
        public static string LastWaveText { get; private set; }
        public static float LastWaveTime { get; private set; }

        private Transform _armPivot;
        private GameObject _armRoot;
        private float _waveStart = -10f;
        private const float WaveDuration = 2.8f;

        private void Awake()
        {
            Instance = this;
            LastWaveText = "";
            LastWaveTime = -10f;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Acena (tecla F4).</summary>
        public static void Wave()
        {
            if (Instance != null) Instance.StartWave();
        }

        private void StartWave()
        {
            EnsureArm();
            _waveStart = Time.time;
            LastWaveText = "Você acenou!";
            LastWaveTime = Time.time;
        }

        private void Update()
        {
            if ((Input.GetKeyDown(KeyCode.F4) || GestosToque.Acenar) &&
                !DriveSystem.IsDriving)
                StartWave();
            if (_armRoot == null) return;

            float t = (Time.time - _waveStart) / WaveDuration;
            if (t < 0f || t > 1f)
            {
                if (_armRoot.activeSelf) _armRoot.SetActive(false);
                return;
            }
            if (!_armRoot.activeSelf) _armRoot.SetActive(true);
            // Sobe rápido, acena balançando, desce no fim.
            float raise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 4f)) *
                          Mathf.SmoothStep(1f, 0f, Mathf.Clamp01((t - 0.82f) / 0.18f));
            float swing = Mathf.Sin((Time.time - _waveStart) * 9f) * 26f * raise;
            _armPivot.localPosition = new Vector3(0.34f,
                                                  -0.55f + raise * 0.30f, 0.55f);
            _armPivot.localRotation = Quaternion.Euler(-12f, 0f,
                                                       -18f + swing);
        }

        /// <summary>Braço+mão low-poly presos à câmera (canto inferior
        /// direito), modelados em código, sem asset de ninguém.</summary>
        private void EnsureArm()
        {
            if (_armRoot != null) return;
            Bootstrap boot = Bootstrap.Instance;
            Camera cam = boot != null && boot.Player != null
                ? boot.Player.GetComponentInChildren<Camera>() : null;
            if (cam == null) return;

            _armRoot = new GameObject("BracoAcenando");
            _armRoot.transform.SetParent(cam.transform, false);
            _armPivot = new GameObject("Pivo").transform;
            _armPivot.SetParent(_armRoot.transform, false);

            var b = new MeshBuilder();
            Color skin = new Color(0.80f, 0.58f, 0.42f);
            Color shirt = new Color(0.10f, 0.55f, 0.30f); // verde, sem marca
            // Antebraço subindo na diagonal + manga da camiseta
            b.AddBeam(new Vector3(0.10f, -0.34f, 0f), new Vector3(0f, 0f, 0f),
                      0.045f, skin, 8);
            b.AddBeam(new Vector3(0.16f, -0.48f, 0f),
                      new Vector3(0.07f, -0.24f, 0f), 0.062f, shirt, 8);
            // Palma da mão
            b.AddSphereScaled(new Vector3(0f, 0.07f, 0f),
                              new Vector3(0.055f, 0.075f, 0.028f), 10, 7, skin);
            // Quatro dedos abertos + polegar
            for (int i = 0; i < 4; i++)
            {
                float x = -0.042f + i * 0.028f;
                float len = i == 1 || i == 2 ? 0.085f : 0.068f;
                b.AddBeam(new Vector3(x, 0.12f, 0f),
                          new Vector3(x * 1.25f, 0.12f + len, 0f),
                          0.0115f, skin, 6);
            }
            b.AddBeam(new Vector3(-0.05f, 0.05f, 0f),
                      new Vector3(-0.095f, 0.10f, 0f), 0.013f, skin, 6);

            var meshGo = new GameObject("Mao");
            meshGo.transform.SetParent(_armPivot, false);
            meshGo.AddComponent<MeshFilter>().sharedMesh = b.Finish()[0];
            MeshRenderer renderer = meshGo.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = MaterialFactory.Plain;
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _armRoot.SetActive(false);
        }
    }
}
