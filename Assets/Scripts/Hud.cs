using System;
using UnityEngine;

namespace GemeoDigital
{
    /// <summary>
    /// HUD do jogo (OnGUI), visual moderno (24/12/2026): SEM barra
    /// de cidades na parte superior, SEM voar e SEM NENHUM botão
    /// na tela (ordens do João) — tela limpa, como na vida real.
    /// Só cartão de informações discreto, aviso do aceno e rodapé
    /// com teclas + créditos. Ações nas teclas F1-F9 do João:
    /// F1 ajuda, F2 celular do jogo, F3 entrar/sair do ônibus,
    /// F4 acenar, F5 porta, F6 buzina, F7 farol, F8 limpador,
    /// F9 rádio do Vale no dial 96,5. WASD/setas e mouse
    /// andam/dirigem/olham; outra cidade, só viajando pela estrada.
    /// Shift corre. O celular DENTRO do jogo (F2) continua com
    /// ícones clicáveis: é o aparelho do personagem,
    /// não botão flutuante. O tema vive em UiTheme (verde + âmbar).
    /// 25/12/2026 (UI moderna conferida): respeita a area segura
    /// do aparelho (entalhe do iPhone), o cartao e o rodape
    /// esmaecem sozinhos depois de alguns segundos parados
    /// (tela limpa de verdade) e acordam quando o lugar, a carga
    /// da cidade vizinha ou as mensagens mudam; a viagem mostra
    /// medidor discreto da cidade entrando pelo streaming.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        public static float UiScale
        {
            get { return Mathf.Clamp(Screen.height / 760f, 0.85f, 2.2f); }
        }
        // Sem barra superior: só margem de respiro no topo.
        public static float TopBarHeightPx { get { return 12f * UiScale; } }

        private GUIStyle _titleStyle, _labelStyle, _smallStyle,
            _alertStyle, _footerStyle, _timeStyle;
        private float _styleScale = -1f;
        // OnGUI roda 2x/frame (layout+repaint): texto do rodape
        // so remonta quando muda o contador (25/12/2026).
        private string _footerCache;
        private int _footerUnread = -1;
        // Esmaecer p/ tela limpa: 1 = acordado, cai ate o piso
        // discreto; qualquer mudanca de lugar/carga/mensagem acorda.
        private float _panelAlpha = 1f;
        private float _wakeUntil;
        private string _lastTitle = "";
        private bool _lastStreaming;

        private void EnsureStyles()
        {
            float s = UiScale;
            if (_titleStyle != null && Mathf.Abs(_styleScale - s) < 0.02f)
                return;
            _styleScale = s;
            _titleStyle = UiTheme.Label(s, 25, UiTheme.TextMain, true);
            _labelStyle = UiTheme.Label(s, 16, UiTheme.TextMuted);
            _smallStyle = UiTheme.Label(s, 13, UiTheme.TextFaint);
            _footerStyle = UiTheme.Label(s, 12, UiTheme.TextFaint);
            _alertStyle = UiTheme.Label(s, 19,
                new Color(0.18f, 0.10f, 0.02f), true,
                TextAnchor.MiddleCenter);
            _timeStyle = UiTheme.Label(s, 15, UiTheme.Amber, true,
                                       TextAnchor.UpperLeft);
            _helpStyle = UiTheme.Label(s, 15, UiTheme.TextMain);
        }

        private bool _helpOpen;
        /// <summary>Ajuda aberta (gestos do mundo pausam).</summary>
        public static bool HelpOpen { get; private set; }
        private GUIStyle _helpStyle;

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1) || GestosToque.Ajuda)
            {
                _helpOpen = !_helpOpen;
                HelpOpen = _helpOpen;
                _wakeUntil = Time.time + 6f;
            }
            Bootstrap boot = Bootstrap.Instance;
            if (boot != null)
            {
                if (boot.LocationTitle != _lastTitle ||
                    boot.IsStreamingCity != _lastStreaming ||
                    boot.IsLoading)
                {
                    _lastTitle = boot.LocationTitle;
                    _lastStreaming = boot.IsStreamingCity;
                    _wakeUntil = Time.time + 6f;
                }
            }
            float target = (Time.time < _wakeUntil || _helpOpen)
                ? 1f : 0.52f;
            _panelAlpha = Mathf.MoveTowards(_panelAlpha, target,
                                            Time.deltaTime * 0.45f);
        }

        private void OnGUI()
        {
            Bootstrap boot = Bootstrap.Instance;
            if (boot == null) return;
            EnsureStyles();
            float s = UiScale;

            DrawInfoPanel(boot, s);
            DrawWaveText(s);
            if (_helpOpen) DrawHelp(s);
        }

        /// <summary>F1: lista de controles (abre e fecha).</summary>
        private void DrawHelp(float s)
        {
            Rect safe = SafeRect();
            float w = Mathf.Min(560f * s, safe.width * 0.94f);
            float h = Mathf.Min(660f * s, safe.height * 0.96f);
            var rect = new Rect(safe.x + (safe.width - w) / 2f,
                                safe.y + (safe.height - h) / 2f, w, h);
            UiTheme.DrawPanel(rect);
            string texto =
                "CONTROLES — Vale Simulador V1.0.1\n\n" +
                "NO CELULAR (gestos, sem botões na tela):\n" +
                "Arrastar o dedo — olhar ao redor\n" +
                "Segurar metade esquerda — andar\n" +
                "Segurar 2 dedos — correr\n" +
                "Toque duplo à direita — acenar\n" +
                "Segurar metade direita — entrar no ônibus\n" +
                "Deslizar de baixo p/ cima — celular do jogo\n" +
                "Deslizar de cima p/ baixo — mapa\n" +
                "2 dedos deslizar p/ cima — rádio 96,5\n" +
                "Toque com 3 dedos — esta ajuda\n\n" +
                "DIRIGINDO (só volante e pedais na tela):\n" +
                "Arrastar o volante — virar\n" +
                "Segurar os pedais — acelerar / frear e ré\n" +
                "Arrastar em cima — olhar a cabine\n" +
                "Toque duplo em cima — buzina\n" +
                "Deslizar p/ direita — porta\n" +
                "Deslizar p/ esquerda — farol\n" +
                "Deslizar p/ baixo — limpador\n" +
                "Segurar em cima — sair do ônibus\n\n" +
                "NO COMPUTADOR: WASD/setas, mouse, Shift corre,\n" +
                "F1 ajuda • F2 celular • F3 ônibus • F4 acenar\n" +
                "F5 porta • F6 buzina • F7 farol • F8 limpador\n" +
                "F9 rádio 96,5\n" +
                "Outra cidade: viajando pelas estradas do Vale";
            GUI.Label(new Rect(rect.x + 28f * s, rect.y + 24f * s,
                               w - 56f * s, h - 48f * s),
                      texto, _helpStyle);
        }


        /// <summary>Area segura em coordenadas de GUI (origem no
        /// topo): Screen.safeArea nasce embaixo; sem entalhe, e a
        /// tela inteira. Vale p/ iPhone e Android.</summary>
        private static Rect SafeRect()
        {
            Rect a = Screen.safeArea;
            if (a.width < 10f || a.height < 10f)
                return new Rect(0f, 0f, Screen.width, Screen.height);
            return new Rect(a.x, Screen.height - a.y - a.height,
                            a.width, a.height);
        }

        private void DrawInfoPanel(Bootstrap boot, float s)
        {
            Rect safe = SafeRect();
            Color oldColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, _panelAlpha);
            float panelW = Mathf.Min(440f * s, safe.width * 0.70f);
            float panelH = (boot.IsStreamingCity ? 150f : 128f) * s;
            float x = safe.x + 12f * s;
            float y = safe.y + TopBarHeightPx + 8f * s;
            var panel = new Rect(x, y, panelW, panelH);
            UiTheme.DrawPanel(panel);

            // filete de acento verde->âmbar à esquerda
            UiTheme.DrawPill(new Rect(x + 10f * s, y + 14f * s,
                                      5f * s, panelH - 28f * s),
                             UiTheme.Accent);
            UiTheme.DrawPill(new Rect(x + 10f * s, y + panelH - 34f * s,
                                      5f * s, 20f * s),
                             UiTheme.Amber);

            CityInfo city = CityCatalog.Cities[boot.CurrentCityIndex];
            float textX = x + 28f * s;
            float textW = panelW - 42f * s;
            float lineH = 23f * s;
            float ty = y + 10f * s;
            GUI.Label(new Rect(textX, ty, textW, 34f * s),
                      boot.LocationTitle, _titleStyle);
            // hora real da Bahia no canto do cartão
            GUI.Label(new Rect(x + panelW - 96f * s, ty + 6f * s,
                               82f * s, 24f * s),
                      boot.BahiaTimeText, _timeStyle);
            ty += 36f * s;

            string status = boot.IsLoading
                ? "Carregando ruas e casas do mapa real..."
                : boot.IsStreamingCity
                    ? "Preparando " + boot.StreamingCityName +
                      " pela estrada..."
                    : boot.InCityArea
                        ? city.Description
                        : "Viajando pelas estradas do Vale";
            GUI.Label(new Rect(textX, ty, textW, lineH), status, _labelStyle);
            ty += lineH;

            if (!string.IsNullOrEmpty(boot.InfoLine))
            {
                GUI.Label(new Rect(textX, ty, textW, lineH),
                          boot.InfoLine, _labelStyle);
                ty += lineH;
            }

            string poi = boot.NearestPoiText;
            if (!string.IsNullOrEmpty(poi))
                GUI.Label(new Rect(textX, ty, textW, lineH), poi, _smallStyle);

            if (boot.IsStreamingCity)
                UiTheme.DrawMeter(
                    new Rect(textX, y + panelH - 18f * s,
                             textW, 6f * s),
                    boot.StreamingProgress, UiTheme.Accent);

            // rodapé: ajuda + créditos em pílula discreta
            if (_footerCache == null ||
                _footerUnread != PhoneHud.UnreadCount)
            {
                _footerUnread = PhoneHud.UnreadCount;
                _footerCache = "Gestos no celular • 3 dedos ajuda" +
                    " • deslizar p/ cima celular • F1-F9 no PC" +
                    (_footerUnread > 0
                        ? " • " + _footerUnread + " msg no celular"
                        : "") +
                    "   •   Mapa © OpenStreetMap contributors (ODbL)" +
                    " • Vale Simulador: Os Caminhos até o Vale V1.0.1";
            }
            string help = _footerCache;
            var foot = new Rect(safe.x + 12f * s,
                                safe.y + safe.height - 30f * s,
                                Mathf.Min(safe.width - 24f * s, 980f * s),
                                22f * s);
            UiTheme.DrawPanel(foot, true);
            GUI.Label(new Rect(foot.x + 12f * s, foot.y + 2f * s,
                               foot.width - 24f * s, 18f * s),
                      help, _footerStyle);
            GUI.color = oldColor;
        }

        private void DrawWaveText(float s)
        {
            if (string.IsNullOrEmpty(WaveHand.LastWaveText)) return;
            float age = Time.time - WaveHand.LastWaveTime;
            if (age > 4.5f) return;
            // entra e sai suave, sem piscar na tela limpa
            float alpha = Mathf.Clamp01(
                Mathf.Min(age / 0.25f, (4.5f - age) / 0.8f));
            DrawAlertPill(WaveHand.LastWaveText, s, 0.24f, alpha);
        }

        private void DrawAlertPill(string text, float s,
                                   float heightFrac, float alpha)
        {
            Rect safe = SafeRect();
            float w = Mathf.Min(660f * s, safe.width * 0.92f);
            float h = 46f * s;
            var rect = new Rect(safe.x + (safe.width - w) / 2f,
                                safe.y + safe.height * heightFrac,
                                w, h);
            Color oldColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            UiTheme.DrawPill(new Rect(rect.x, rect.y + 3f, w, h),
                             new Color(0f, 0f, 0f, 0.35f));
            UiTheme.DrawPill(rect, UiTheme.Amber);
            GUI.Label(rect, text, _alertStyle);
            GUI.color = oldColor;
        }
    }
}
