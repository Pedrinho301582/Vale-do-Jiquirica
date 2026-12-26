using UnityEngine;

namespace GemeoDigital
{
    /// <summary>
    /// Tema visual moderno da interface (24/12/2026, pedido do João:
    /// "Faça uma UI mais moderna"). Centraliza cores, texturas
    /// procedurais de cantos arredondados (9-slice via GUIStyle.border)
    /// e estilos de botão/painel usados pelo HUD, pelo celular do jogo
    /// e pelos controles de dirigir. Tudo desenhado em código, sem
    /// imagem de terceiros e sem marca nenhuma: painéis escuros
    /// translúcidos, acento verde do vale + âmbar do amanhecer da
    /// logo, texto branco com hierarquia clara. As texturas são
    /// geradas uma única vez (64x64) — custo desprezível no Moto G60.
    /// </summary>
    public static class UiTheme
    {
        // ---------- paleta ----------
        public static readonly Color Ink = new Color(0.04f, 0.08f, 0.09f);
        public static readonly Color Panel = new Color(0.05f, 0.10f, 0.11f, 0.78f);
        public static readonly Color PanelSoft = new Color(0.08f, 0.14f, 0.15f, 0.62f);
        public static readonly Color Card = new Color(1f, 1f, 1f, 0.08f);
        public static readonly Color Line = new Color(1f, 1f, 1f, 0.16f);
        public static readonly Color Accent = new Color(0.16f, 0.72f, 0.42f);   // verde do vale
        public static readonly Color AccentDeep = new Color(0.07f, 0.48f, 0.30f);
        public static readonly Color Amber = new Color(1.00f, 0.62f, 0.15f);    // amanhecer da logo
        public static readonly Color AmberDeep = new Color(0.92f, 0.45f, 0.08f);
        public static readonly Color Danger = new Color(0.88f, 0.30f, 0.24f);
        public static readonly Color TextMain = new Color(0.97f, 0.99f, 0.98f);
        public static readonly Color TextMuted = new Color(0.78f, 0.86f, 0.84f, 0.92f);
        public static readonly Color TextFaint = new Color(0.62f, 0.72f, 0.70f, 0.85f);

        public enum Btn { Normal, Accent, Amber, Danger, Ghost, Selected }

        // ---------- texturas procedurais (geradas 1x) ----------
        private static Texture2D _panelTex, _panelSoftTex, _cardTex,
            _btnNormal, _btnNormalHover, _btnNormalActive,
            _btnAccent, _btnAccentHover, _btnAccentActive,
            _btnAmber, _btnAmberHover, _btnAmberActive,
            _btnDanger, _btnDangerHover, _btnDangerActive,
            _btnGhost, _btnGhostHover, _btnGhostActive,
            _pillTex, _ringTex, _knobTex, _whiteTex, _shadowTex,
            _screenTex, _frameTex;

        private const int TexSize = 64;
        private const int Radius = 18;

        /// <summary>Retângulo arredondado com gradiente vertical e
        /// borda clara fina, anti-aliased. Branco tingível quando as
        /// cores são claras; usado com GUIStyle.border p/ 9-slice.</summary>
        private static Texture2D Rounded(Color top, Color bottom, Color edge)
        {
            var tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false);
            float half = TexSize / 2f;
            for (int y = 0; y < TexSize; y++)
                for (int x = 0; x < TexSize; x++)
                {
                    // distância até o retângulo arredondado (SDF)
                    float dx = Mathf.Abs(x + 0.5f - half) - (half - Radius);
                    float dy = Mathf.Abs(y + 0.5f - half) - (half - Radius);
                    float ax = Mathf.Max(dx, 0f), ay = Mathf.Max(dy, 0f);
                    float dist = Mathf.Sqrt(ax * ax + ay * ay) +
                                 Mathf.Min(Mathf.Max(dx, dy), 0f) - Radius;
                    float alpha = Mathf.Clamp01(0.5f - dist);
                    float t = y / (float)(TexSize - 1); // 0 embaixo, 1 em cima
                    Color c = Color.Lerp(bottom, top, t);
                    if (dist > -1.6f) c = Color.Lerp(c, edge, 0.55f);
                    c.a *= alpha;
                    tex.SetPixel(x, y, c);
                }
            tex.Apply(false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }

        private static Texture2D Circle(Color fill, Color ring, float ringWidth)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = size / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - half, dy = y + 0.5f - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(half - 1f - dist + 0.5f);
                    Color c = dist > half - 1f - ringWidth ? ring : fill;
                    c.a *= alpha;
                    tex.SetPixel(x, y, c);
                }
            tex.Apply(false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }

        private static void EnsureTextures()
        {
            if (_panelTex != null) return;
            _panelTex = Rounded(
                new Color(0.07f, 0.13f, 0.14f, 0.86f),
                new Color(0.03f, 0.07f, 0.08f, 0.86f), Line);
            _panelSoftTex = Rounded(
                new Color(0.08f, 0.14f, 0.15f, 0.66f),
                new Color(0.04f, 0.08f, 0.09f, 0.66f), Line);
            _cardTex = Rounded(
                new Color(1f, 1f, 1f, 0.10f),
                new Color(1f, 1f, 1f, 0.06f), Line);
            _shadowTex = Rounded(
                new Color(0f, 0f, 0f, 0.35f),
                new Color(0f, 0f, 0f, 0.35f), new Color(0f, 0f, 0f, 0f));

            _btnNormal = Rounded(
                new Color(0.13f, 0.20f, 0.21f, 0.88f),
                new Color(0.07f, 0.12f, 0.13f, 0.88f), Line);
            _btnNormalHover = Rounded(
                new Color(0.18f, 0.27f, 0.28f, 0.94f),
                new Color(0.10f, 0.17f, 0.18f, 0.94f),
                new Color(1f, 1f, 1f, 0.30f));
            _btnNormalActive = Rounded(
                new Color(0.07f, 0.12f, 0.13f, 0.96f),
                new Color(0.10f, 0.17f, 0.18f, 0.96f), Line);

            _btnAccent = Rounded(
                new Color(0.20f, 0.80f, 0.47f, 0.96f),
                new Color(0.07f, 0.50f, 0.31f, 0.96f),
                new Color(1f, 1f, 1f, 0.28f));
            _btnAccentHover = Rounded(
                new Color(0.27f, 0.88f, 0.54f, 1f),
                new Color(0.10f, 0.58f, 0.36f, 1f),
                new Color(1f, 1f, 1f, 0.40f));
            _btnAccentActive = Rounded(
                new Color(0.07f, 0.50f, 0.31f, 1f),
                new Color(0.13f, 0.66f, 0.40f, 1f), Line);

            _btnAmber = Rounded(
                new Color(1.00f, 0.68f, 0.20f, 0.96f),
                new Color(0.93f, 0.46f, 0.08f, 0.96f),
                new Color(1f, 1f, 1f, 0.30f));
            _btnAmberHover = Rounded(
                new Color(1.00f, 0.74f, 0.28f, 1f),
                new Color(0.97f, 0.53f, 0.11f, 1f),
                new Color(1f, 1f, 1f, 0.42f));
            _btnAmberActive = Rounded(
                new Color(0.93f, 0.46f, 0.08f, 1f),
                new Color(0.98f, 0.60f, 0.14f, 1f), Line);

            _btnDanger = Rounded(
                new Color(0.92f, 0.36f, 0.29f, 0.94f),
                new Color(0.72f, 0.20f, 0.16f, 0.94f),
                new Color(1f, 1f, 1f, 0.26f));
            _btnDangerHover = Rounded(
                new Color(0.97f, 0.43f, 0.35f, 1f),
                new Color(0.79f, 0.25f, 0.20f, 1f),
                new Color(1f, 1f, 1f, 0.38f));
            _btnDangerActive = Rounded(
                new Color(0.72f, 0.20f, 0.16f, 1f),
                new Color(0.86f, 0.30f, 0.24f, 1f), Line);

            _btnGhost = Rounded(
                new Color(1f, 1f, 1f, 0.07f),
                new Color(1f, 1f, 1f, 0.04f),
                new Color(1f, 1f, 1f, 0.10f));
            _btnGhostHover = Rounded(
                new Color(1f, 1f, 1f, 0.14f),
                new Color(1f, 1f, 1f, 0.09f),
                new Color(1f, 1f, 1f, 0.22f));
            _btnGhostActive = Rounded(
                new Color(1f, 1f, 1f, 0.18f),
                new Color(1f, 1f, 1f, 0.12f), Line);

            _pillTex = Rounded(Color.white, Color.white,
                               new Color(1f, 1f, 1f, 0f));
            _ringTex = Circle(new Color(0.05f, 0.10f, 0.11f, 0.38f),
                              new Color(1f, 1f, 1f, 0.55f), 5f);
            _knobTex = Circle(new Color(0.10f, 0.55f, 0.35f, 0.92f),
                              new Color(1f, 1f, 1f, 0.85f), 4f);
            _whiteTex = Rounded(Color.white, Color.white,
                                new Color(1f, 1f, 1f, 0f));

            // tela do celular do jogo: gradiente verde-ardósia escuro
            _screenTex = Rounded(
                new Color(0.10f, 0.20f, 0.20f, 1f),
                new Color(0.04f, 0.09f, 0.11f, 1f),
                new Color(1f, 1f, 1f, 0.10f));
            _frameTex = Rounded(
                new Color(0.10f, 0.11f, 0.12f, 1f),
                new Color(0.03f, 0.04f, 0.05f, 1f),
                new Color(1f, 1f, 1f, 0.22f));
        }

        public static Texture2D PanelTex { get { EnsureTextures(); return _panelTex; } }
        public static Texture2D PanelSoftTex { get { EnsureTextures(); return _panelSoftTex; } }
        public static Texture2D CardTex { get { EnsureTextures(); return _cardTex; } }
        public static Texture2D PillTex { get { EnsureTextures(); return _pillTex; } }
        public static Texture2D RingTex { get { EnsureTextures(); return _ringTex; } }
        public static Texture2D KnobTex { get { EnsureTextures(); return _knobTex; } }
        public static Texture2D WhiteTex { get { EnsureTextures(); return _whiteTex; } }
        public static Texture2D ScreenTex { get { EnsureTextures(); return _screenTex; } }
        public static Texture2D FrameTex { get { EnsureTextures(); return _frameTex; } }

        // ---------- desenho ----------

        /// <summary>Painel arredondado com sombra suave (9-slice).</summary>
        public static void DrawPanel(Rect rect, bool soft = false)
        {
            EnsureTextures();
            var shadow = new Rect(rect.x, rect.y + 3f, rect.width, rect.height);
            GUI.DrawTexture(shadow, _shadowTex, ScaleMode.StretchToFill,
                            true, 0f, Color.white, Vector4.zero,
                            new Vector4(Radius, Radius, Radius, Radius));
            GUI.DrawTexture(rect, soft ? _panelSoftTex : _panelTex,
                            ScaleMode.StretchToFill, true, 0f, Color.white,
                            Vector4.zero,
                            new Vector4(Radius, Radius, Radius, Radius));
        }

        /// <summary>Cartão claro translúcido (dentro do celular).</summary>
        public static void DrawCard(Rect rect, bool highlighted = false)
        {
            EnsureTextures();
            GUI.DrawTexture(rect, _cardTex, ScaleMode.StretchToFill,
                            true, 0f, Color.white, Vector4.zero,
                            new Vector4(Radius, Radius, Radius, Radius));
            if (highlighted)
            {
                // filete de acento à esquerda (respeita o fade)
                Color old = GUI.color;
                GUI.color = new Color(Accent.r, Accent.g, Accent.b,
                                      Accent.a * old.a);
                GUI.DrawTexture(new Rect(rect.x + 5f, rect.y + 8f, 4f,
                                         rect.height - 16f), _pillTex);
                GUI.color = old;
            }
        }

        /// <summary>Pílula colorida (badge, marcha, aviso).</summary>
        public static void DrawPill(Rect rect, Color color)
        {
            EnsureTextures();
            Color old = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b,
                                  color.a * old.a);
            GUI.DrawTexture(rect, _pillTex, ScaleMode.StretchToFill,
                            true, 0f, Color.white, Vector4.zero,
                            new Vector4(Radius, Radius, Radius, Radius));
            GUI.color = old;
        }

        /// <summary>Barra fina de progresso/medidor arredondada.</summary>
        public static void DrawMeter(Rect rect, float fill01, Color fill)
        {
            EnsureTextures();
            DrawPill(rect, new Color(1f, 1f, 1f, 0.14f));
            float w = rect.width * Mathf.Clamp01(fill01);
            if (w > 4f)
                DrawPill(new Rect(rect.x, rect.y, w, rect.height), fill);
        }

        // ---------- estilos ----------

        public static GUIStyle Button(float s, Btn kind, int fontSize = 16)
        {
            EnsureTextures();
            Texture2D normal, hover, active;
            Color text = TextMain;
            switch (kind)
            {
                case Btn.Accent:
                case Btn.Selected:
                    normal = _btnAccent; hover = _btnAccentHover;
                    active = _btnAccentActive; break;
                case Btn.Amber:
                    normal = _btnAmber; hover = _btnAmberHover;
                    active = _btnAmberActive;
                    text = new Color(0.16f, 0.09f, 0.02f); break;
                case Btn.Danger:
                    normal = _btnDanger; hover = _btnDangerHover;
                    active = _btnDangerActive; break;
                case Btn.Ghost:
                    normal = _btnGhost; hover = _btnGhostHover;
                    active = _btnGhostActive; break;
                default:
                    normal = _btnNormal; hover = _btnNormalHover;
                    active = _btnNormalActive; break;
            }
            var style = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.RoundToInt(fontSize * s),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                border = new RectOffset(Radius, Radius, Radius, Radius),
                padding = new RectOffset(Mathf.RoundToInt(10f * s),
                                         Mathf.RoundToInt(10f * s),
                                         Mathf.RoundToInt(6f * s),
                                         Mathf.RoundToInt(6f * s)),
            };
            style.normal.background = normal;
            style.normal.textColor = text;
            style.hover.background = hover;
            style.hover.textColor = text;
            style.active.background = active;
            style.active.textColor = text;
            style.focused.background = hover;
            style.focused.textColor = text;
            return style;
        }

        public static GUIStyle Label(float s, int fontSize, Color color,
                                     bool bold = false,
                                     TextAnchor anchor = TextAnchor.UpperLeft,
                                     bool wrap = false)
        {
            return new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(fontSize * s),
                fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                alignment = anchor,
                wordWrap = wrap,
                normal = { textColor = color },
            };
        }
    }
}
