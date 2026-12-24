using System;
using UnityEngine;

namespace GemeoDigital
{
    /// <summary>
    /// HUD simples (OnGUI) que funciona no PC e no celular:
    /// botões das cinco cidades no topo, botão voar/andar e subir/descer
    /// na lateral, joystick virtual desenhado, cidade atual, coordenadas,
    /// hora real da Bahia, lugar nomeado mais próximo, alerta do carro
    /// do Street View e créditos do OpenStreetMap.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        public static float UiScale
        {
            get { return Mathf.Clamp(Screen.height / 760f, 0.85f, 2.2f); }
        }
        public static float TopBarHeightPx { get { return 64f * UiScale; } }
        public static float SideButtonsWidthPx { get { return 104f * UiScale; } }

        private GUIStyle _titleStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _alertStyle;
        private Texture2D _panelTex;
        private Texture2D _circleTex;

        private void EnsureStyles()
        {
            float s = UiScale;
            if (_titleStyle != null && Mathf.Abs(_titleStyle.fontSize - 26f * s) < 2f)
                return;
            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(26f * s),
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white },
            };
            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(17f * s),
                normal = { textColor = Color.white },
            };
            _smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(13f * s),
                normal = { textColor = new Color(1f, 1f, 1f, 0.85f) },
            };
            _alertStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(21f * s),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(1f, 0.85f, 0.25f) },
            };
            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.RoundToInt(16f * s),
                fontStyle = FontStyle.Bold,
            };
            if (_panelTex == null)
            {
                _panelTex = new Texture2D(1, 1);
                _panelTex.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.45f));
                _panelTex.Apply();
                _circleTex = MakeCircleTexture(128);
            }
        }

        private static Texture2D MakeCircleTexture(int size)
        {
            var tex = new Texture2D(size, size);
            float center = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y),
                                                 new Vector2(center, center));
                    float alpha = dist < center - 2f ? 0.35f : 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            tex.Apply();
            return tex;
        }

        private void OnGUI()
        {
            Bootstrap boot = Bootstrap.Instance;
            if (boot == null) return;
            EnsureStyles();
            float s = UiScale;

            DrawCityButtons(boot, s);
            DrawSideButtons(boot, s);
            DrawInfoPanel(boot, s);
            if (!DriveSystem.IsDriving) DrawJoystick(boot);
            DrawStreetViewAlert(boot, s);
            DrawWaveText(s);
        }

        private void DrawCityButtons(Bootstrap boot, float s)
        {
            float margin = 8f * s;
            float height = 46f * s;
            float width = (Screen.width - margin * (CityCatalog.Cities.Length + 1))
                          / CityCatalog.Cities.Length;
            for (int i = 0; i < CityCatalog.Cities.Length; i++)
            {
                var rect = new Rect(margin + i * (width + margin), margin, width, height);
                string label = (i + 1) + " " + CityCatalog.Cities[i].Name;
                bool current = boot.CurrentCityIndex == i;
                Color old = GUI.backgroundColor;
                if (current) GUI.backgroundColor = new Color(0.35f, 0.75f, 0.45f);
                if (GUI.Button(rect, label, _buttonStyle))
                    boot.GoToCity(i);
                GUI.backgroundColor = old;
            }
        }

        private void DrawSideButtons(Bootstrap boot, float s)
        {
            PlayerController player = boot.Player;
            if (player == null) return;
            float w = 92f * s, h = 52f * s, margin = 10f * s;
            float x = Screen.width - w - margin;
            float y = Screen.height - h - margin;

            string modeLabel = player.Flying ? "Andar" : "Voar";
            if (GUI.Button(new Rect(x, y, w, h), modeLabel, _buttonStyle))
                player.ToggleFly();
            y -= h + margin;

            if (player.Flying)
            {
                player.TouchUpHeld = GUI.RepeatButton(
                    new Rect(x, y, w, h), "Subir +", _buttonStyle);
                y -= h + margin;
                player.TouchDownHeld = GUI.RepeatButton(
                    new Rect(x, y, w, h), "Descer -", _buttonStyle);
                y -= h + margin;
            }
            else
            {
                player.TouchUpHeld = false;
                player.TouchDownHeld = false;
            }
            // Dirigir o ônibus (v0.6) e acenar (pedido do João)
            if (!DriveSystem.IsDriving)
            {
                Color oldDrive = GUI.backgroundColor;
                GUI.backgroundColor = new Color(0.95f, 0.62f, 0.12f);
                if (GUI.Button(new Rect(x, y, w, h), "Dirigir onibus",
                               _buttonStyle))
                {
                    if (DriveSystem.Instance != null)
                        DriveSystem.Instance.ToggleDrive();
                }
                GUI.backgroundColor = oldDrive;
                y -= h + margin;
                if (GUI.Button(new Rect(x, y, w, h), "Acenar", _buttonStyle))
                    WaveHand.Wave();
                y -= h + margin;
            }
            player.TouchFastHeld = GUI.RepeatButton(
                new Rect(x, y, w, h), "Rapido >>", _buttonStyle);
            y -= h + margin;
            string qualityLabel = "Qualidade: " + boot.QualityName;
            if (GUI.Button(new Rect(x, y, w, h), qualityLabel, _buttonStyle))
                boot.CycleQuality();
            y -= h + margin;
            // Celular dentro do jogo (apps próprios, sem marcas reais)
            string phoneLabel = PhoneHud.UnreadCount > 0
                ? "Celular (" + PhoneHud.UnreadCount + ")"
                : "Celular";
            Color oldBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.20f, 0.55f, 0.85f);
            if (GUI.Button(new Rect(x, y, w, h), phoneLabel, _buttonStyle))
                PhoneHud.Toggle();
            GUI.backgroundColor = oldBg;
        }

        private void DrawInfoPanel(Bootstrap boot, float s)
        {
            float panelW = Mathf.Min(430f * s, Screen.width * 0.72f);
            float panelH = 132f * s;
            float x = 10f * s;
            float y = TopBarHeightPx + 6f * s;
            GUI.DrawTexture(new Rect(x, y, panelW, panelH), _panelTex);

            CityInfo city = CityCatalog.Cities[boot.CurrentCityIndex];
            float lineH = 24f * s;
            float ty = y + 6f * s;
            GUI.Label(new Rect(x + 12f * s, ty, panelW - 20f * s, 34f * s),
                      city.Name + " — Vale do Jiquiriçá", _titleStyle);
            ty += 36f * s;

            string status = boot.IsLoading
                ? "Carregando ruas e casas do mapa real..."
                : city.Description;
            GUI.Label(new Rect(x + 12f * s, ty, panelW - 20f * s, lineH),
                      status, _labelStyle);
            ty += lineH;

            if (!string.IsNullOrEmpty(boot.InfoLine))
            {
                GUI.Label(new Rect(x + 12f * s, ty, panelW - 20f * s, lineH),
                          boot.InfoLine, _labelStyle);
                ty += lineH;
            }

            string poi = boot.NearestPoiText;
            if (!string.IsNullOrEmpty(poi))
                GUI.Label(new Rect(x + 12f * s, ty, panelW - 20f * s, lineH),
                          poi, _labelStyle);

            // Créditos + ajuda, rodapé
            string help = Application.isMobilePlatform
                ? "Joystick move • arraste para olhar • Dirigir onibus • Acenar • Celular"
                : "WASD + mouse • F voa • C abre o celular • Shift acelera • 1-5 cidades • Esc solta o mouse";
            GUI.Label(new Rect(10f * s, Screen.height - 44f * s,
                               Screen.width - 20f * s, 20f * s), help, _smallStyle);
            GUI.Label(new Rect(10f * s, Screen.height - 24f * s,
                               Screen.width - 20f * s, 20f * s),
                      "Mapa © OpenStreetMap (ODbL) • relevo SRTM • texturas ambientCG (CC0)  •  " +
                      "Vale Simulador: O Centenário Mutuipense V1.0.1", _smallStyle);
        }

        private void DrawJoystick(Bootstrap boot)
        {
            PlayerController player = boot.Player;
            if (player == null) return;
            float radius = PlayerController.JoystickRadiusPx();

            // Base fixa do joystick (canto inferior esquerdo) quando há toque
            // na tela ou em plataforma móvel; o botão segue o dedo.
            if (!Application.isMobilePlatform && !player.JoystickActive) return;

            Vector2 baseCenter = player.JoystickActive
                ? player.JoystickScreenPos
                : new Vector2(radius + 30f * UiScale, radius + 70f * UiScale);
            Vector2 knob = baseCenter + (player.JoystickActive
                ? player.JoystickKnobOffset : Vector2.zero);

            // GUI usa origem no topo; toque usa origem embaixo.
            DrawCircle(baseCenter, radius);
            DrawCircle(knob, radius * 0.45f);
        }

        private void DrawCircle(Vector2 centerFromBottom, float radius)
        {
            float guiY = Screen.height - centerFromBottom.y;
            GUI.DrawTexture(new Rect(centerFromBottom.x - radius, guiY - radius,
                                     radius * 2f, radius * 2f), _circleTex);
        }

        private void DrawWaveText(float s)
        {
            if (string.IsNullOrEmpty(WaveHand.LastWaveText)) return;
            if (Time.time - WaveHand.LastWaveTime > 4.5f) return;
            float w = Mathf.Min(680f * s, Screen.width * 0.92f);
            float h = 44f * s;
            var rect = new Rect((Screen.width - w) / 2f,
                                Screen.height * 0.24f, w, h);
            GUI.DrawTexture(rect, _panelTex);
            GUI.Label(rect, WaveHand.LastWaveText, _alertStyle);
        }

        private void DrawStreetViewAlert(Bootstrap boot, float s)
        {
            if (!boot.StreetViewCarNearby) return;
            float w = Mathf.Min(640f * s, Screen.width * 0.92f);
            float h = 44f * s;
            var rect = new Rect((Screen.width - w) / 2f,
                                Screen.height * 0.16f, w, h);
            GUI.DrawTexture(rect, _panelTex);
            GUI.Label(rect, "O carro do Street View esta por perto! Acene!",
                      _alertStyle);
        }
    }
}
