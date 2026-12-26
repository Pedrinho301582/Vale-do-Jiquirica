using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GemeoDigital
{
    /// <summary>
    /// Celular dentro do jogo (v0.5), desenhado com OnGUI como o HUD.
    /// Abre e fecha pela tecla F2 (sem botões na tela); o jogo continua rodando
    /// atrás (não trava). Aparelho realista no formato/clima dos
    /// celulares da rua — moldura fina, câmera de furo, brilho de
    /// vidro, barra de status, papel de parede do vale e conjunto
    /// de câmeras traseiras no app Câmera — com marca própria
    /// genérica do Vale (VALE), sem nome/logo de marca de terceiro
    /// nem sistema idêntico. Apps próprios, sem marcas reais:
    /// Mapa (ruas reais do OSM da cidade atual + sua posição),
    /// Câmera (foto de verdade salva na pasta do jogo), Mensagens
    /// (avisos do ônibus escolar e das cidades),
    /// Relógio/Clima (hora real da Bahia), Rádio (estações fictícias
    /// locais com música gerada em código), Cidades (agenda das
    /// cinco cidades com botão "ir") e Ajustes (qualidade).
    /// Botões grandes para toque; também funciona com mouse/teclado.
    /// </summary>
    public class PhoneHud : MonoBehaviour
    {
        public static PhoneHud Instance { get; private set; }
        public static bool IsOpen { get; private set; }
        public static int UnreadCount { get; private set; }

        private enum App { Home, Map, Camera, Messages, Clock, Radio, Cities, Settings }
        private App _app = App.Home;

        private class Msg
        {
            public string Sender;
            public string Text;
            public string Time;
        }
        private readonly List<Msg> _messages = new List<Msg>();
        private string _toastText = "";
        private float _toastUntil;
        private int _announcedCity = -1;
        private bool _wasSchoolBusNear;
        private float _schoolBusMsgCooldown;
        private int _lastSchoolStopCounter;
        private bool _christmasAnnounced;

        // Mapa
        private Texture2D _mapTex;
        private float _mapRadius = 750f;
        private Vector3 _mapCenter;
        private float _mapHeading;
        private int _mapCity = -1;
        private float _mapBuiltAt = -10f;

        // Câmera
        private Texture2D _photoTex;
        private string _photoStatus = "Aponte para a rua e tire uma foto do Vale.";
        private int _photoCount;

        // Rádio
        private class Station
        {
            public string Name, Freq, Desc;
            public float BaseFreq, NoteDur;
            public int Seed;
        }
        private static readonly Station[] Stations =
        {
            new Station { Name = "Rádio Vale FM", Freq = "96,5",
                Desc = "A emissora do Vale: forró, seresta e estrada " +
                       "o dia todo (própria do jogo)",
                BaseFreq = 220f, NoteDur = 0.24f, Seed = 11 },
            new Station { Name = "Jiquiriçá AM", Freq = "720",
                Desc = "Moda de viola e conversa da roça (fictícia)",
                BaseFreq = 196f, NoteDur = 0.30f, Seed = 23 },
            new Station { Name = "Traíras FM", Freq = "87,9",
                Desc = "MPB acústica do bairro (fictícia)",
                BaseFreq = 261.6f, NoteDur = 0.27f, Seed = 37 },
            new Station { Name = "Estrada Sertaneja", Freq = "101,3",
                Desc = "Sertanejo de estrada para viajar (fictícia)",
                BaseFreq = 246.9f, NoteDur = 0.22f, Seed = 53 },
        };
        private int _stationIndex;
        private AudioSource _radioSource;
        private AudioClip _radioClip;
        // Grade longa da emissora própria 96,5 do pacote da cidade:
        // playlist de programas de 600 s em streaming sob demanda.
        private bool _radioOn;
        private bool _radioPackMode;
        private bool _radioLoading;
        private int _radioPackIndex;
        private int _radioClipStation = -1;
        private float _radioVolume = 0.35f;

        // Estilos/texturas
        private GUIStyle _title, _big, _small, _button, _appLabel,
                         _msgSender, _msgText, _center, _centerSmall, _toast,
                         _status, _statusCenter, _buttonAccent, _buttonGhost,
                         _iconStyle;
        private float _styleScale = -1f;
        private Texture2D _texFrame, _texScreen, _texWhite, _texTeal,
                          _texDark, _texGray, _texLight, _texCircle;

        private void Awake()
        {
            Instance = this;
            _radioSource = gameObject.AddComponent<AudioSource>();
            _radioSource.playOnAwake = false;
            _radioSource.loop = true;
            _radioSource.volume = _radioVolume * 0.6f;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                IsOpen = false;
            }
        }

        public static void Toggle()
        {
            if (Instance != null) Instance.SetOpen(!IsOpen);
        }

        /// <summary>Gesto de cima p/ baixo: abre já no Mapa.</summary>
        public static void OpenMap()
        {
            if (Instance == null) return;
            Instance._app = App.Map;
            Instance.SetOpen(true);
        }

        private void SetOpen(bool open)
        {
            IsOpen = open;
            if (open)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                if (_app == App.Messages) UnreadCount = 0;
            }
        }

        /// <summary>O toque está sobre o celular aberto? (pos com
        /// origem embaixo-esquerda, como Input.touch.)</summary>
        public static bool ContainsScreenPoint(Vector2 posFromBottom)
        {
            if (!IsOpen) return false;
            Rect r = PhoneRect();
            float guiY = Screen.height - posFromBottom.y;
            return posFromBottom.x >= r.x && posFromBottom.x <= r.x + r.width &&
                   guiY >= r.y && guiY <= r.y + r.height;
        }

        private static Rect PhoneRect()
        {
            float s = Hud.UiScale;
            float w = Mathf.Min(440f * s, Screen.width * 0.94f);
            float h = Mathf.Min(680f * s,
                        Screen.height - Hud.TopBarHeightPx - 18f * s);
            h = Mathf.Max(h, 320f * s);
            float x = (Screen.width - w) * 0.5f;
            float y = Hud.TopBarHeightPx + 8f * s +
                      Mathf.Max(0f, (Screen.height - Hud.TopBarHeightPx -
                                     18f * s - h) * 0.5f);
            return new Rect(x, y, w, h);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F9) || GestosToque.Radio)
            {
                // F9: rádio do Vale no dial 96,5, de qualquer lugar
                _stationIndex = 0;
                ToggleRadio();
            }
            if (GestosToque.Mapa)
                OpenMap();
            else if (Input.GetKeyDown(KeyCode.F2) || GestosToque.Celular)
                SetOpen(!IsOpen);
            else if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
                SetOpen(false);
            PollGameMessages();
            // Programa da grade 96,5 terminou: avança para o
            // próximo da playlist da cidade (streaming sob demanda).
            if (_radioOn && _radioPackMode && !_radioLoading &&
                _stationIndex == 0 && _radioSource != null &&
                _radioSource.clip != null && !_radioSource.isPlaying)
            {
                _radioPackIndex = (_radioPackIndex + 1) %
                                  PacotesCidade.RadioCount;
                StartCoroutine(PlayPackRadio(_radioPackIndex));
            }
        }

        // ---------------- mensagens do jogo ----------------

        private void AddMessage(string sender, string text, bool toast)
        {
            Bootstrap boot = Bootstrap.Instance;
            _messages.Add(new Msg
            {
                Sender = sender,
                Text = text,
                Time = boot != null ? boot.BahiaTimeText : ""
            });
            if (_messages.Count > 40) _messages.RemoveAt(0);
            if (!(IsOpen && _app == App.Messages))
            {
                UnreadCount++;
                if (toast)
                {
                    _toastText = sender + ": " + text;
                    _toastUntil = Time.time + 6f;
                }
            }
        }

        private void PollGameMessages()
        {
            Bootstrap boot = Bootstrap.Instance;
            if (boot == null || boot.Player == null) return;
            _schoolBusMsgCooldown -= Time.deltaTime;

            if (!boot.IsLoading && boot.InCityArea &&
                _announcedCity != boot.CurrentCityIndex)
            {
                bool first = _announcedCity < 0;
                _announcedCity = boot.CurrentCityIndex;
                CityInfo city = CityCatalog.Cities[boot.CurrentCityIndex];
                AddMessage("Vale Simulador",
                    (first ? "Bem-vindo ao Vale Simulador! Você está em "
                           : "Você chegou a ") + city.Name + ". " +
                    city.Description, !first);
                if (first)
                    AddMessage("Vale Simulador",
                        "Toque nos apps: Mapa mostra as ruas reais, " +
                        "Câmera tira foto e o ônibus escolar da " +
                        "prefeitura passa pelas escolas.", false);
                if (!_christmasAnnounced &&
                    boot.BahiaDateText != null &&
                    boot.BahiaDateText.Contains("/12/"))
                {
                    _christmasAnnounced = true;
                    AddMessage("Vale Simulador",
                        "É dezembro: as luzinhas de Natal estão acesas " +
                        "perto da praça. Feliz Natal!", true);
                }
            }

            if (boot.SchoolBusNearby && !_wasSchoolBusNear &&
                _schoolBusMsgCooldown <= 0f)
            {
                _schoolBusMsgCooldown = 120f;
                AddMessage("Ônibus escolar",
                    "O ônibus da Prefeitura de " + boot.CurrentCityName +
                    " está chegando perto. Lá vem ele!", true);
            }
            _wasSchoolBusNear = boot.SchoolBusNearby;

            TrafficSystem traffic = boot.Traffic;
            if (traffic != null &&
                traffic.SchoolBusStopCounter != _lastSchoolStopCounter)
            {
                _lastSchoolStopCounter = traffic.SchoolBusStopCounter;
                float dist = Vector3.Distance(boot.Player.transform.position,
                                              traffic.SchoolBusPosition);
                if (dist < 650f && !string.IsNullOrEmpty(traffic.SchoolBusStopName))
                    AddMessage("Ônibus escolar",
                        "Parei perto de " + traffic.SchoolBusStopName +
                        ", porta aberta e luz âmbar piscando.", dist < 300f);
            }
        }

        // ---------------- desenho ----------------

        private void EnsureStyles()
        {
            float s = Hud.UiScale;
            if (_title != null && Mathf.Abs(_styleScale - s) < 0.02f) return;
            _styleScale = s;
            // Tema escuro moderno (UiTheme): tela verde-ardósia,
            // texto branco, acento verde/âmbar do vale.
            _title = UiTheme.Label(s, 21, UiTheme.TextMain, true,
                                   TextAnchor.MiddleCenter);
            _big = UiTheme.Label(s, 46, UiTheme.TextMain, true,
                                 TextAnchor.MiddleCenter);
            _small = UiTheme.Label(s, 13, UiTheme.TextFaint, false,
                                   TextAnchor.UpperLeft, true);
            _center = UiTheme.Label(s, 16, UiTheme.TextMuted, false,
                                    TextAnchor.MiddleCenter, true);
            _status = UiTheme.Label(s, 15, UiTheme.TextMain, true);
            _statusCenter = UiTheme.Label(s, 15, UiTheme.TextMain, true,
                                          TextAnchor.MiddleCenter);
            _toast = UiTheme.Label(s, 15, UiTheme.TextMain, false,
                                   TextAnchor.MiddleCenter, true);
            _centerSmall = UiTheme.Label(s, 13, UiTheme.TextFaint, false,
                                         TextAnchor.MiddleCenter, true);
            _button = UiTheme.Button(s, UiTheme.Btn.Normal, 16);
            _buttonAccent = UiTheme.Button(s, UiTheme.Btn.Accent, 16);
            _buttonGhost = UiTheme.Button(s, UiTheme.Btn.Ghost, 15);
            _iconStyle = new GUIStyle(GUI.skin.button)
            {
                border = new RectOffset(18, 18, 18, 18),
            };
            _iconStyle.normal.background = UiTheme.WhiteTex;
            _iconStyle.hover.background = UiTheme.WhiteTex;
            _iconStyle.active.background = UiTheme.WhiteTex;
            _appLabel = UiTheme.Label(s, 14, UiTheme.TextMain, true,
                                      TextAnchor.MiddleCenter);
            _msgSender = UiTheme.Label(s, 14, UiTheme.Accent, true);
            _msgText = UiTheme.Label(s, 15, UiTheme.TextMain, false,
                                     TextAnchor.UpperLeft, true);
            if (_texFrame == null)
            {
                _texFrame = UiTheme.FrameTex;
                _texScreen = UiTheme.ScreenTex;
                _texWhite = Solid(Color.white);
                _texTeal = Solid(new Color(0.10f, 0.55f, 0.40f));
                _texDark = Solid(new Color(0.05f, 0.09f, 0.10f));
                _texGray = Solid(new Color(0.55f, 0.62f, 0.60f));
                _texLight = UiTheme.CardTex;
                _texCircle = MakeCircle();
            }
        }

        private static Texture2D Solid(Color c)
        {
            var tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, c);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeCircle()
        {
            const int size = 64;
            var tex = new Texture2D(size, size);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x - size / 2f, dy = y - size / 2f;
                    bool inside = dx * dx + dy * dy < (size / 2f - 1f) * (size / 2f - 1f);
                    tex.SetPixel(x, y, inside ? Color.white
                                              : new Color(1f, 1f, 1f, 0f));
                }
            tex.Apply();
            return tex;
        }

        private void OnGUI()
        {
            Bootstrap boot = Bootstrap.Instance;
            if (boot == null) return;
            EnsureStyles();
            GUI.depth = -20; // celular por cima do HUD
            float s = Hud.UiScale;

            if (!IsOpen)
            {
                DrawToast(s);
                return;
            }

            Rect phone = PhoneRect();
            // sombra + moldura arredondada de celular atual
            UiTheme.DrawPill(new Rect(phone.x, phone.y + 6f * s,
                                      phone.width, phone.height),
                             new Color(0f, 0f, 0f, 0.40f));
            GUI.DrawTexture(phone, _texFrame, ScaleMode.StretchToFill,
                            true, 0f, Color.white, Vector4.zero,
                            new Vector4(28f, 28f, 28f, 28f));
            // Moldura fina, como aparelho atual da rua.
            Rect screen = new Rect(phone.x + 6f * s, phone.y + 6f * s,
                                   phone.width - 12f * s,
                                   phone.height - 12f * s);
            // Botões físicos na lateral do aparelho (volume/liga),
            // desenhados na moldura — não são botões de tela do jogo.
            UiTheme.DrawPill(new Rect(phone.x + phone.width - 2f * s,
                                      phone.y + 120f * s, 4f * s, 64f * s),
                             UiTheme.TextFaint);
            UiTheme.DrawPill(new Rect(phone.x + phone.width - 2f * s,
                                      phone.y + 196f * s, 4f * s, 40f * s),
                             UiTheme.Amber);
            GUI.DrawTexture(screen, _texScreen, ScaleMode.StretchToFill,
                            true, 0f, Color.white, Vector4.zero,
                            new Vector4(22f, 22f, 22f, 22f));
            // Câmera de furo no topo da tela, com lente e brilho.
            float hole = 15f * s;
            var holeRect = new Rect(phone.x + phone.width / 2f - hole / 2f,
                                    screen.y + 7f * s, hole, hole);
            GUI.DrawTexture(holeRect, _texCircle, ScaleMode.StretchToFill,
                            true, 0f, Color.black, Vector4.zero, Vector4.zero);
            GUI.DrawTexture(new Rect(holeRect.x + 4f * s, holeRect.y + 4f * s,
                                     7f * s, 7f * s),
                            _texCircle, ScaleMode.StretchToFill, true, 0f,
                            new Color(0.25f, 0.45f, 0.70f),
                            Vector4.zero, Vector4.zero);
            // Brilho diagonal de vidro sobre a tela.
            UiTheme.DrawPill(new Rect(screen.x + screen.width * 0.62f,
                                      screen.y + 10f * s, 26f * s,
                                      screen.height * 0.42f),
                             new Color(1f, 1f, 1f, 0.07f));
            UiTheme.DrawPill(new Rect(screen.x + screen.width * 0.74f,
                                      screen.y + 10f * s, 10f * s,
                                      screen.height * 0.42f),
                             new Color(1f, 1f, 1f, 0.05f));

            float statusH = 30f * s;
            DrawStatusBar(boot, new Rect(screen.x, screen.y, screen.width, statusH), s);
            Rect content = new Rect(screen.x + 14f * s, screen.y + statusH,
                                    screen.width - 28f * s,
                                    screen.height - statusH - 34f * s);
            if (_app == App.Home)
                DrawHome(boot, content, s);
            else
            {
                Rect body = DrawAppHeader(content, s);
                switch (_app)
                {
                    case App.Map: DrawMap(boot, body, s); break;
                    case App.Camera: DrawCamera(boot, body, s); break;
                    case App.Messages: DrawMessages(body, s); break;
                    case App.Clock: DrawClock(boot, body, s); break;
                    case App.Radio: DrawRadio(body, s); break;
                    case App.Cities: DrawCities(boot, body, s); break;
                    case App.Settings: DrawSettings(boot, body, s); break;
                }
            }
            // barra de início / fechar
            float barW = 130f * s;
            if (GUI.Button(new Rect(screen.x + (screen.width - barW) / 2f,
                                    screen.y + screen.height - 30f * s,
                                    barW, 24f * s),
                           _app == App.Home ? "Fechar" : "Início",
                           _buttonGhost))
            {
                if (_app == App.Home) SetOpen(false);
                else _app = App.Home;
            }
        }

        private void DrawToast(float s)
        {
            if (Time.time > _toastUntil || string.IsNullOrEmpty(_toastText))
                return;
            float w = Mathf.Min(580f * s, Screen.width * 0.92f);
            float h = 52f * s;
            var rect = new Rect((Screen.width - w) / 2f,
                                Hud.TopBarHeightPx + 8f * s, w, h);
            UiTheme.DrawPanel(rect);
            GUI.Label(new Rect(rect.x + 14f * s, rect.y + 4f * s,
                               rect.width - 24f * s, rect.height - 8f * s),
                      "Mensagem — " + _toastText, _toast);
        }

        private void DrawStatusBar(Bootstrap boot, Rect rect, float s)
        {
            GUI.Label(new Rect(rect.x + 14f * s, rect.y + 3f * s, 90f * s, rect.height),
                      boot.BahiaTimeText, _status);
            GUI.Label(rect, "VALE • " + boot.CurrentCityName, _statusCenter);
            // sinal + bateria (desenho simples)
            float bx = rect.x + rect.width - 86f * s;
            for (int i = 0; i < 4; i++)
                GUI.DrawTexture(new Rect(bx + i * 7f * s,
                                         rect.y + rect.height - (8f + i * 4f) * s,
                                         5f * s, (5f + i * 4f) * s), _texWhite);
            GUI.DrawTexture(new Rect(rect.x + rect.width - 48f * s,
                                     rect.y + 8f * s, 34f * s, 14f * s), _texWhite);
            UiTheme.DrawPill(new Rect(rect.x + rect.width - 45f * s,
                                      rect.y + 11f * s, 24f * s, 8f * s),
                             UiTheme.Accent);
        }

        private Rect DrawAppHeader(Rect content, float s)
        {
            float h = 48f * s;
            if (GUI.Button(new Rect(content.x, content.y, 104f * s, h),
                           "‹ Voltar", _buttonGhost))
                _app = App.Home;
            GUI.Label(new Rect(content.x + 110f * s, content.y,
                               content.width - 220f * s, h),
                      AppTitle(_app), _title);
            if (GUI.Button(new Rect(content.x + content.width - 52f * s,
                                    content.y, 52f * s, h), "✕", _buttonGhost))
                SetOpen(false);
            return new Rect(content.x, content.y + h + 8f * s, content.width,
                            content.height - h - 8f * s);
        }

        private static string AppTitle(App app)
        {
            switch (app)
            {
                case App.Map: return "Mapa";
                case App.Camera: return "Câmera";
                case App.Messages: return "Mensagens";
                case App.Clock: return "Relógio e clima";
                case App.Radio: return "Rádio";
                case App.Cities: return "Cidades";
                case App.Settings: return "Ajustes";
                default: return "Início";
            }
        }

        private void OpenApp(App app)
        {
            _app = app;
            if (app == App.Messages) UnreadCount = 0;
        }

        // ---------------- tela inicial ----------------

        private void DrawHome(Bootstrap boot, Rect content, float s)
        {
            // Papel de parede do vale: sol âmbar e morros verdes.
            GUI.DrawTexture(new Rect(content.x + content.width - 74f * s,
                                     content.y + 2f * s, 54f * s, 54f * s),
                            _texCircle, ScaleMode.StretchToFill, true, 0f,
                            new Color(0.98f, 0.66f, 0.12f, 0.55f),
                            Vector4.zero, Vector4.zero);
            UiTheme.DrawPill(new Rect(content.x - 30f * s,
                                      content.y + 96f * s,
                                      content.width * 0.75f, 44f * s),
                             new Color(0.08f, 0.42f, 0.26f, 0.45f));
            UiTheme.DrawPill(new Rect(content.x + content.width * 0.38f,
                                      content.y + 108f * s,
                                      content.width * 0.75f, 40f * s),
                             new Color(0.05f, 0.32f, 0.20f, 0.45f));
            float y = content.y + 4f * s;
            GUI.Label(new Rect(content.x, y, content.width, 30f * s),
                      "Olá, João!", _title);
            y += 30f * s;
            GUI.Label(new Rect(content.x, y, content.width, 54f * s),
                      boot.BahiaTimeText, _big);
            y += 54f * s;
            string sub = boot.BahiaDateText + " • " + boot.DayPeriodText +
                         " em " + boot.CurrentCityName;
            if (boot.IsLoading) sub = "Carregando " + boot.CurrentCityName + "...";
            GUI.Label(new Rect(content.x, y, content.width, 24f * s), sub, _center);
            y += 26f * s;
            if (!string.IsNullOrEmpty(boot.NearestPoiText))
            {
                GUI.Label(new Rect(content.x, y, content.width, 24f * s),
                          "Perto: " + boot.NearestPoiText, _centerSmall);
                y += 24f * s;
            }
            if (boot.SchoolBusNearby)
            {
                string alert = "O ônibus escolar está por perto!";
                GUI.Label(new Rect(content.x, y, content.width, 24f * s),
                          alert, _center);
                y += 24f * s;
            }
            y += 8f * s;

            App[] apps = { App.Map, App.Camera, App.Messages, App.Clock,
                           App.Radio, App.Cities, App.Settings };
            string[] names = { "Mapa", "Câmera", "Mensagens", "Relógio",
                               "Rádio", "Cidades", "Ajustes" };
            Color[] colors =
            {
                new Color(0.16f, 0.72f, 0.42f), new Color(0.16f, 0.22f, 0.28f),
                new Color(0.10f, 0.55f, 0.72f), new Color(1.00f, 0.62f, 0.15f),
                new Color(0.85f, 0.30f, 0.42f), new Color(0.42f, 0.38f, 0.78f),
                new Color(0.30f, 0.38f, 0.40f),
            };
            int cols = 3;
            float cellW = content.width / cols;
            float iconSize = Mathf.Min(76f * s, cellW - 22f * s);
            float cellH = iconSize + 34f * s;
            for (int i = 0; i < apps.Length; i++)
            {
                int col = i % cols, row = i / cols;
                float cx = content.x + col * cellW + (cellW - iconSize) / 2f;
                float cy = y + row * cellH;
                var rect = new Rect(cx, cy, iconSize, iconSize);
                Color old = GUI.backgroundColor;
                GUI.backgroundColor = colors[i];
                bool clicked = GUI.Button(rect, "", _iconStyle);
                GUI.backgroundColor = old;
                DrawAppIcon(apps[i], rect, s);
                if (apps[i] == App.Messages && UnreadCount > 0)
                {
                    var badge = new Rect(rect.x + rect.width - 16f * s,
                                         rect.y - 6f * s, 26f * s, 26f * s);
                    Color oldColor = GUI.color;
                    GUI.color = UiTheme.Danger;
                    GUI.DrawTexture(badge, _texCircle);
                    GUI.color = oldColor;
                    GUI.Label(badge, UnreadCount.ToString(), _statusCenter);
                }
                GUI.Label(new Rect(content.x + col * cellW, cy + iconSize + 2f * s,
                                   cellW, 26f * s), names[i], _appLabel);
                if (clicked) OpenApp(apps[i]);
            }
        }

        private void DrawAppIcon(App app, Rect r, float s)
        {
            float cx = r.x + r.width / 2f, cy = r.y + r.height / 2f;
            float u = r.width / 76f; // unidade do desenho
            switch (app)
            {
                case App.Map:
                    GUI.DrawTexture(new Rect(r.x + 12f * u, r.y + 16f * u, 52f * u, 42f * u), _texWhite);
                    GUI.DrawTexture(new Rect(r.x + 12f * u, cy - 3f * u, 52f * u, 6f * u), _texTeal);
                    GUI.DrawTexture(new Rect(cx - 3f * u, r.y + 16f * u, 6f * u, 42f * u), _texTeal);
                    Color old = GUI.color;
                    GUI.color = new Color(0.90f, 0.25f, 0.20f);
                    GUI.DrawTexture(new Rect(cx - 8f * u, cy - 16f * u, 16f * u, 16f * u), _texCircle);
                    GUI.color = old;
                    break;
                case App.Camera:
                    GUI.DrawTexture(new Rect(r.x + 10f * u, r.y + 24f * u, 56f * u, 36f * u), _texWhite);
                    GUI.DrawTexture(new Rect(cx - 10f * u, r.y + 16f * u, 20f * u, 10f * u), _texWhite);
                    GUI.DrawTexture(new Rect(cx - 13f * u, cy - 13f * u, 26f * u, 26f * u), _texDark);
                    GUI.DrawTexture(new Rect(cx - 7f * u, cy - 7f * u, 14f * u, 14f * u), _texTeal);
                    break;
                case App.Messages:
                    GUI.DrawTexture(new Rect(r.x + 11f * u, r.y + 18f * u, 54f * u, 36f * u), _texWhite);
                    GUI.DrawTexture(new Rect(r.x + 20f * u, r.y + 52f * u, 14f * u, 10f * u), _texWhite);
                    for (int i = 0; i < 3; i++)
                        GUI.DrawTexture(new Rect(cx - 18f * u + i * 14f * u,
                                                 cy - 4f * u, 8f * u, 8f * u), _texTeal);
                    break;
                case App.Clock:
                    GUI.DrawTexture(new Rect(cx - 24f * u, cy - 24f * u, 48f * u, 48f * u), _texWhite);
                    GUI.DrawTexture(new Rect(cx - 2.5f * u, cy - 17f * u, 5f * u, 17f * u), _texDark);
                    GUI.DrawTexture(new Rect(cx, cy - 2.5f * u, 14f * u, 5f * u), _texDark);
                    break;
                case App.Radio:
                    GUI.DrawTexture(new Rect(cx - 20f * u, cy - 20f * u, 40f * u, 40f * u), _texWhite);
                    GUI.DrawTexture(new Rect(cx - 11f * u, cy - 11f * u, 22f * u, 22f * u), _texDark);
                    GUI.DrawTexture(new Rect(cx - 4f * u, cy - 4f * u, 8f * u, 8f * u), _texWhite);
                    break;
                case App.Cities:
                    GUI.DrawTexture(new Rect(r.x + 12f * u, r.y + 34f * u, 22f * u, 26f * u), _texWhite);
                    GUI.DrawTexture(new Rect(r.x + 42f * u, r.y + 24f * u, 22f * u, 36f * u), _texWhite);
                    GUI.DrawTexture(new Rect(r.x + 9f * u, r.y + 28f * u, 28f * u, 8f * u), _texDark);
                    GUI.DrawTexture(new Rect(r.x + 39f * u, r.y + 18f * u, 28f * u, 8f * u), _texDark);
                    break;
                default: // Ajustes: engrenagem simples
                    GUI.DrawTexture(new Rect(cx - 21f * u, cy - 21f * u, 42f * u, 42f * u), _texWhite);
                    GUI.DrawTexture(new Rect(cx - 5f * u, r.y + 8f * u, 10f * u, 60f * u), _texWhite);
                    GUI.DrawTexture(new Rect(r.x + 8f * u, cy - 5f * u, 60f * u, 10f * u), _texWhite);
                    GUI.DrawTexture(new Rect(cx - 10f * u, cy - 10f * u, 20f * u, 20f * u), _texGray);
                    break;
            }
        }

        // ---------------- Mapa ----------------

        private void DrawMap(Bootstrap boot, Rect body, float s)
        {
            float mapSize = Mathf.Min(body.width, body.height - 152f * s);
            var mapRect = new Rect(body.x + (body.width - mapSize) / 2f,
                                   body.y, mapSize, mapSize);
            EnsureMapTexture(boot);
            if (_mapTex != null)
                GUI.DrawTexture(mapRect, _mapTex);
            else
                GUI.DrawTexture(mapRect, _texLight);
            // norte
            GUI.Label(new Rect(mapRect.x + mapRect.width - 44f * s,
                               mapRect.y + 4f * s, 40f * s, 28f * s),
                      "N ^", _appLabel);
            // barra de escala (200 m)
            float scaleW = mapSize * 200f / (_mapRadius * 2f);
            GUI.DrawTexture(new Rect(mapRect.x + 10f * s,
                                     mapRect.y + mapRect.height - 16f * s,
                                     scaleW, 5f * s), _texDark);
            GUI.Label(new Rect(mapRect.x + 10f * s,
                               mapRect.y + mapRect.height - 40f * s,
                               90f * s, 24f * s), "200 m", _small);

            float y = mapRect.y + mapRect.height + 8f * s;
            string info = boot.LocationTitle + " — ruas reais do OpenStreetMap";
            if (!string.IsNullOrEmpty(boot.NearestPoiText))
                info += "\nPerto: " + boot.NearestPoiText;
            GUI.Label(new Rect(body.x, y, body.width, 52f * s), info, _centerSmall);
            y += 54f * s;
            float btnW = (body.width - 12f * s) / 2f;
            if (GUI.Button(new Rect(body.x, y, btnW, 44f * s),
                           "Aproximar +", _button))
            {
                _mapRadius = Mathf.Max(320f, _mapRadius * 0.55f);
                _mapBuiltAt = -10f;
            }
            if (GUI.Button(new Rect(body.x + btnW + 12f * s, y, btnW, 44f * s),
                           "Afastar -", _button))
            {
                _mapRadius = Mathf.Min(1600f, _mapRadius * 1.8f);
                _mapBuiltAt = -10f;
            }
            GUI.Label(new Rect(body.x, y + 48f * s, body.width, 24f * s),
                      "Você = ponto vermelho • escola = amarelo • lugar = azul",
                      _centerSmall);
        }

        private void EnsureMapTexture(Bootstrap boot)
        {
            if (boot.Player == null) return;
            Vector3 playerPos = boot.FocusPosition;
            float heading = DriveSystem.IsDriving
                ? DriveSystem.BusForward.y >= -1f
                    ? Mathf.Atan2(DriveSystem.BusForward.x,
                                  DriveSystem.BusForward.z) *
                      Mathf.Rad2Deg
                    : 0f
                : boot.Player.transform.eulerAngles.y;
            float headingDiff = Mathf.Abs(heading - _mapHeading);
            if (headingDiff > 180f) headingDiff = 360f - headingDiff;
            // Redesenha só quando anda/vira/cidade muda (barato no
            // celular); no máximo ~2x por segundo.
            bool stale = _mapTex == null || _mapCity != boot.CurrentCityIndex ||
                         Vector3.Distance(playerPos, _mapCenter) > 25f ||
                         headingDiff > 25f;
            if (!stale || Time.time - _mapBuiltAt < 0.45f) return;
            _mapBuiltAt = Time.time;
            _mapCity = boot.CurrentCityIndex;
            _mapCenter = playerPos;
            _mapHeading = heading;
            BuildMapTexture(boot, playerPos);
        }

        private void BuildMapTexture(Bootstrap boot, Vector3 center)
        {
            const int size = 512;
            if (_mapTex == null)
                _mapTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            Color bg = new Color(0.86f, 0.91f, 0.80f);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = bg;

            List<RoadPath> roads = boot.CurrentRoads;
            if (roads != null)
                foreach (RoadPath road in roads)
                {
                    Color c = RoadMapColor(road.Type);
                    int brush = road.Type == "primary" || road.Type == "trunk"
                        ? 3 : 2;
                    for (int i = 0; i < road.Points.Count - 1; i++)
                    {
                        Vector3 a = road.Points[i], b = road.Points[i + 1];
                        float len = Vector3.Distance(a, b);
                        int steps = Mathf.Max(1, Mathf.CeilToInt(len / 5f));
                        for (int k = 0; k <= steps; k++)
                        {
                            Vector3 p = Vector3.Lerp(a, b, k / (float)steps);
                            PlotMap(pixels, size, center, p, c, brush);
                        }
                    }
                }
            List<PoiInfo> pois = boot.CurrentPois;
            if (pois != null)
                foreach (PoiInfo poi in pois)
                {
                    Color c = new Color(0.15f, 0.45f, 0.85f);
                    string kind = poi.Kind ?? "";
                    string name = (poi.Name ?? "").ToLowerInvariant();
                    if (kind == "school" || name.Contains("escola") ||
                        name.Contains("colégio") ||
                        name.Contains("centro educacional"))
                        c = new Color(0.98f, 0.70f, 0.07f);
                    else if (kind == "hospital")
                        c = new Color(0.88f, 0.25f, 0.25f);
                    else if (kind == "park")
                        c = new Color(0.25f, 0.65f, 0.35f);
                    PlotMap(pixels, size, center, poi.Position, Color.black, 4);
                    PlotMap(pixels, size, center, poi.Position, c, 3);
                }
            // jogador + direção
            Vector3 fwd = boot.Player.transform.forward;
            for (int k = 0; k < 8; k++)
            {
                Vector3 p = center + new Vector3(fwd.x, 0f, fwd.z) * (k * 4f);
                PlotMap(pixels, size, center, p,
                        new Color(0.88f, 0.15f, 0.15f), 2);
            }
            PlotMap(pixels, size, center, center, Color.white, 6);
            PlotMap(pixels, size, center, center,
                    new Color(0.88f, 0.15f, 0.15f), 4);
            _mapTex.SetPixels(pixels);
            _mapTex.Apply(false);
            _mapTex.wrapMode = TextureWrapMode.Clamp;
        }

        private static Color RoadMapColor(string type)
        {
            switch (type)
            {
                case "primary": case "trunk":
                    return new Color(0.96f, 0.62f, 0.25f);
                case "secondary": return new Color(0.98f, 0.85f, 0.45f);
                case "tertiary": return Color.white;
                case "service": case "living_street":
                    return new Color(0.82f, 0.84f, 0.82f);
                default: return new Color(0.97f, 0.97f, 0.95f);
            }
        }

        private void PlotMap(Color[] pixels, int size, Vector3 center,
                             Vector3 world, Color c, int brush)
        {
            float fx = ((world.x - center.x) / _mapRadius * 0.5f + 0.5f) * (size - 1);
            float fy = ((world.z - center.z) / _mapRadius * 0.5f + 0.5f) * (size - 1);
            int cx = Mathf.RoundToInt(fx), cy = Mathf.RoundToInt(fy);
            if (cx < -brush || cx >= size + brush ||
                cy < -brush || cy >= size + brush)
                return;
            for (int dy = -brush; dy <= brush; dy++)
                for (int dx = -brush; dx <= brush; dx++)
                {
                    int px = cx + dx, py = cy + dy;
                    if (px >= 0 && px < size && py >= 0 && py < size)
                        pixels[py * size + px] = c;
                }
        }

        // ---------------- Câmera ----------------

        private void DrawCamera(Bootstrap boot, Rect body, float s)
        {
            float previewH = Mathf.Min(body.width * 0.62f, body.height - 170f * s);
            var preview = new Rect(body.x, body.y, body.width, previewH);
            UiTheme.DrawPanel(preview);
            if (_photoTex != null)
                GUI.DrawTexture(new Rect(preview.x + 6f * s, preview.y + 6f * s,
                                         preview.width - 12f * s,
                                         preview.height - 12f * s), _photoTex);
            else
                GUI.Label(preview, "Sua foto aparece aqui", _center);
            // cantos do visor
            float corner = 26f * s, thick = 4f * s;
            foreach (float sx in new[] { 0f, 1f })
                foreach (float sy in new[] { 0f, 1f })
                {
                    float x = preview.x + sx * (preview.width - corner);
                    float yy = preview.y + sy * (preview.height - thick);
                    GUI.DrawTexture(new Rect(x, yy, corner, thick), _texWhite);
                    float x2 = preview.x + sx * (preview.width - thick);
                    float y2 = preview.y + sy * (preview.height - corner);
                    GUI.DrawTexture(new Rect(x2, y2, thick, corner), _texWhite);
                }

            // Conjunto de câmeras traseiras do aparelho (desenho do
            // módulo no canto do visor): 3 lentes + flash, marca VALE.
            var module = new Rect(preview.x + preview.width - 86f * s,
                                  preview.y + 12f * s, 72f * s, 96f * s);
            UiTheme.DrawPanel(module);
            foreach (var lens in new[]
                     {
                         new Vector2(18f, 16f), new Vector2(18f, 52f),
                         new Vector2(50f, 34f)
                     })
            {
                GUI.DrawTexture(new Rect(module.x + (lens.x - 13f) * s,
                                         module.y + (lens.y - 13f) * s,
                                         26f * s, 26f * s),
                                _texCircle, ScaleMode.StretchToFill, true,
                                0f, Color.black, Vector4.zero, Vector4.zero);
                GUI.DrawTexture(new Rect(module.x + (lens.x - 6f) * s,
                                         module.y + (lens.y - 6f) * s,
                                         12f * s, 12f * s),
                                _texCircle, ScaleMode.StretchToFill, true,
                                0f, new Color(0.25f, 0.45f, 0.70f),
                                Vector4.zero, Vector4.zero);
            }
            GUI.DrawTexture(new Rect(module.x + 52f * s, module.y + 70f * s,
                                     12f * s, 12f * s),
                            _texCircle, ScaleMode.StretchToFill, true, 0f,
                            new Color(1f, 0.92f, 0.70f),
                            Vector4.zero, Vector4.zero);
            GUI.Label(new Rect(module.x, module.y + module.height - 20f * s,
                               module.width, 18f * s),
                      "VALE", _centerSmall);

            float y = preview.y + preview.height + 14f * s;
            if (GUI.Button(new Rect(body.x + body.width * 0.18f, y,
                                    body.width * 0.64f, 58f * s),
                           "Tirar foto", _buttonAccent))
                TakePhoto(boot);
            y += 68f * s;
            GUI.Label(new Rect(body.x, y, body.width, 66f * s),
                      _photoStatus, _centerSmall);
            if (_photoCount > 0)
                GUI.Label(new Rect(body.x, y + 62f * s, body.width, 24f * s),
                          "Fotos tiradas nesta sessão: " + _photoCount,
                          _centerSmall);
        }

        private void TakePhoto(Bootstrap boot)
        {
            Camera cam = boot != null ? boot.MainCamera : null;
            if (cam == null)
            {
                _photoStatus = "Câmera do jogo não encontrada agora.";
                return;
            }
            const int w = 1280, h = 720;
            RenderTexture rt = null;
            try
            {
                rt = new RenderTexture(w, h, 24);
                cam.aspect = (float)w / h;
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply(false);
                cam.targetTexture = null;
                RenderTexture.active = null;
                cam.ResetAspect();

                string dir = Path.Combine(Application.persistentDataPath,
                                          "FotosVale");
                Directory.CreateDirectory(dir);
                string fileName = "foto_" +
                    DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
                File.WriteAllBytes(Path.Combine(dir, fileName),
                                   tex.EncodeToPNG());
                if (_photoTex != null) Destroy(_photoTex);
                _photoTex = tex;
                _photoCount++;
                _photoStatus = "Foto salva na pasta do jogo (FotosVale/" +
                               fileName + ").";
                AddMessage("Câmera", "Foto nova de " + boot.CurrentCityName +
                           " salva no celular do jogo.", false);
            }
            catch (Exception e)
            {
                _photoStatus = "Não consegui salvar a foto: " + e.Message;
                if (cam != null)
                {
                    cam.targetTexture = null;
                    cam.ResetAspect();
                }
                RenderTexture.active = null;
            }
            finally
            {
                if (rt != null)
                {
                    rt.Release();
                    Destroy(rt);
                }
            }
        }

        // ---------------- Mensagens ----------------

        private void DrawMessages(Rect body, float s)
        {
            if (_messages.Count == 0)
            {
                GUI.Label(body, "Nenhuma mensagem ainda.", _center);
                return;
            }
            int show = Mathf.Min(_messages.Count, 7);
            float y = body.y;
            for (int i = _messages.Count - show; i < _messages.Count; i++)
            {
                Msg msg = _messages[i];
                float bubbleH = 74f * s;
                if (y + bubbleH > body.y + body.height) break;
                var bubble = new Rect(body.x, y, body.width, bubbleH - 8f * s);
                UiTheme.DrawCard(bubble);
                GUI.Label(new Rect(bubble.x + 12f * s, bubble.y + 5f * s,
                                   bubble.width - 90f * s, 22f * s),
                          msg.Sender, _msgSender);
                GUI.Label(new Rect(bubble.x + bubble.width - 78f * s,
                                   bubble.y + 5f * s, 66f * s, 22f * s),
                          msg.Time, _small);
                GUI.Label(new Rect(bubble.x + 12f * s, bubble.y + 27f * s,
                                   bubble.width - 24f * s, bubbleH - 34f * s),
                          msg.Text, _msgText);
                y += bubbleH;
            }
        }

        // ---------------- Relógio / clima ----------------

        private void DrawClock(Bootstrap boot, Rect body, float s)
        {
            float y = body.y + 10f * s;
            GUI.Label(new Rect(body.x, y, body.width, 70f * s),
                      boot.BahiaTimeText, _big);
            y += 74f * s;
            GUI.Label(new Rect(body.x, y, body.width, 28f * s),
                      boot.BahiaDateText + " • " + boot.DayPeriodText +
                      " na Bahia", _center);
            y += 44f * s;
            string desc;
            float hour = boot.BahiaHourValue;
            if (hour < 5f)
                desc = "Madrugada: céu escuro, janelas e postes acesos, " +
                       "ruas quietas no Vale.";
            else if (hour < 7f)
                desc = "Amanhecendo: o sol nasce por volta das 6h e a " +
                       "cidade acorda.";
            else if (hour < 11.5f)
                desc = "Manhã de sol com cúmulos brancos — bom horário " +
                       "para andar pelas ruas.";
            else if (hour < 15f)
                desc = "Sol forte do meio-dia baiano: procure a sombra " +
                       "das árvores da praça.";
            else if (hour < 17f)
                desc = "Tarde quente e clara, luz bonita nas casas " +
                       "coloridas e nas telhas.";
            else if (hour < 18.6f)
                desc = "Entardecer dourado: o sol se põe por volta das " +
                       "18h e os faróis começam a acender.";
            else
                desc = "Noite no Vale: postes, janelas e faróis acesos " +
                       "seguindo a hora real.";
            GUI.Label(new Rect(body.x + 10f * s, y, body.width - 20f * s, 92f * s),
                      desc, _center);
            y += 104f * s;
            GUI.Label(new Rect(body.x + 10f * s, y, body.width - 20f * s, 76f * s),
                      "O céu do jogo segue a hora real da Bahia (UTC-3). " +
                      "Não é previsão do tempo de verdade — é o clima " +
                      "do jogo para aquela hora.", _centerSmall);
        }

        // ---------------- Rádio ----------------

        private void DrawRadio(Rect body, float s)
        {
            Station station = Stations[_stationIndex];
            float y = body.y + 16f * s;
            GUI.Label(new Rect(body.x, y, body.width, 40f * s),
                      station.Name, _title);
            y += 44f * s;
            GUI.Label(new Rect(body.x, y, body.width, 64f * s),
                      station.Freq, _big);
            y += 70f * s;
            GUI.Label(new Rect(body.x + 10f * s, y, body.width - 20f * s, 52f * s),
                      station.Desc, _centerSmall);
            y += 66f * s;
            float btnW = (body.width - 24f * s) / 3f;
            if (GUI.Button(new Rect(body.x, y, btnW, 56f * s), "< Ant.", _button))
                ChangeStation(-1);
            bool playing = _radioOn;
            if (GUI.Button(new Rect(body.x + btnW + 12f * s, y, btnW, 56f * s),
                           playing ? "Pausar" : "Ouvir", _buttonAccent))
                ToggleRadio();
            if (GUI.Button(new Rect(body.x + (btnW + 12f * s) * 2f, y, btnW, 56f * s),
                           "Próx. >", _button))
                ChangeStation(1);
            y += 76f * s;
            GUI.Label(new Rect(body.x, y, body.width, 26f * s),
                      "Volume", _centerSmall);
            y += 28f * s;
            float newVolume = GUI.HorizontalSlider(
                new Rect(body.x + 20f * s, y, body.width - 40f * s, 30f * s),
                _radioVolume, 0f, 1f);
            if (Mathf.Abs(newVolume - _radioVolume) > 0.001f)
            {
                _radioVolume = newVolume;
                if (_radioSource != null)
                    _radioSource.volume = _radioVolume * 0.6f;
            }
            y += 52f * s;
            string radioInfo = "Emissora própria do jogo no dial " +
                "96,5 (F9 liga/desliga). Nenhuma rádio de verdade " +
                "é reproduzida.";
            if (_stationIndex == 0 && PacotesCidade.RadioCount > 0)
                radioInfo = "Grade da cidade: " +
                    PacotesCidade.RadioCount + " programas longos " +
                    "da emissora própria 96,5, pelo horário da " +
                    "Bahia (F9 liga/desliga).";
            GUI.Label(new Rect(body.x + 10f * s, y, body.width - 20f * s, 52f * s),
                      radioInfo, _centerSmall);
        }

        private void ChangeStation(int delta)
        {
            _stationIndex = (_stationIndex + delta + Stations.Length) %
                            Stations.Length;
            if (_radioSource != null && _radioSource.isPlaying)
                PlayStation();
        }

        private void ToggleRadio()
        {
            if (_radioSource == null) return;
            if (_radioOn)
            {
                _radioOn = false;
                _radioSource.Stop();
            }
            else PlayStation();
        }

        private void PlayStation()
        {
            _radioOn = true;
            _radioPackMode = false;
            if (_stationIndex == 0)
            {
                // Emissora própria do dial 96,5: grade longa do
                // pacote da cidade (23 programas de 600 s, distintos
                // por cidade), começando pelo período da hora real
                // da Bahia e avançando programa a programa em
                // streaming. Sem pacote, programa por horário da
                // base, em loop.
                if (PacotesCidade.RadioCount > 0)
                {
                    Bootstrap boot = Bootstrap.Instance;
                    float hour = boot != null
                        ? boot.BahiaHourValue : 12f;
                    _radioPackMode = true;
                    _radioPackIndex =
                        PacotesCidade.RadioStartIndex(hour);
                    StartCoroutine(PlayPackRadio(_radioPackIndex));
                    return;
                }
                AudioClip clip = Resources.Load<AudioClip>(
                    "AudioVale/" + Radio965ClipName());
                if (clip != null)
                {
                    _radioSource.clip = clip;
                    _radioSource.volume = _radioVolume * 0.6f;
                    _radioSource.loop = true;
                    _radioSource.Play();
                    return;
                }
                // Rota base + pacotes: o programa da base mora em
                // BaseDetalhe/AudioVale depois da instalacao.
                string caminhoBase =
                    InstaladorPacotes.CaminhoBaseDetalhe(
                        "AudioVale/" + Radio965ClipName() + ".ogg");
                if (caminhoBase != null)
                {
                    StartCoroutine(PlayBaseRadio(caminhoBase));
                    return;
                }
            }
            if (_radioClip == null || _radioClipStation != _stationIndex)
            {
                if (_radioClip != null) Destroy(_radioClip);
                _radioClip = GenerateStationClip(Stations[_stationIndex]);
                _radioClipStation = _stationIndex;
            }
            _radioSource.clip = _radioClip;
            _radioSource.volume = _radioVolume * 0.6f;
            _radioSource.loop = true;
            _radioSource.Play();
        }

        private System.Collections.IEnumerator PlayPackRadio(
            int index)
        {
            _radioLoading = true;
            AudioClip clip = null;
            yield return PacotesCidade.LoadRadioClip(
                index, delegate (AudioClip c) { clip = c; });
            _radioLoading = false;
            if (!_radioOn || !_radioPackMode || _stationIndex != 0)
                yield break;
            if (clip == null)
            {
                // Arquivo faltando: pula para o próximo programa.
                _radioPackIndex = (index + 1) %
                                  PacotesCidade.RadioCount;
                StartCoroutine(PlayPackRadio(_radioPackIndex));
                yield break;
            }
            _radioSource.clip = clip;
            _radioSource.volume = _radioVolume * 0.6f;
            _radioSource.loop = false; // grade avança ao terminar
            _radioSource.Play();
        }

        private System.Collections.IEnumerator PlayBaseRadio(
            string caminho)
        {
            _radioLoading = true;
            AudioClip clip = null;
            using (UnityEngine.Networking.UnityWebRequest req =
                   UnityEngine.Networking.UnityWebRequestMultimedia
                       .GetAudioClip(
                           InstaladorPacotes.UrlArquivoLocal(caminho),
                           AudioType.OGGVORBIS))
            {
                var handler = req.downloadHandler as
                    UnityEngine.Networking.DownloadHandlerAudioClip;
                if (handler != null) handler.streamAudio = true;
                yield return req.SendWebRequest();
                if (req.result ==
                        UnityEngine.Networking.UnityWebRequest
                            .Result.Success)
                    clip = UnityEngine.Networking
                        .DownloadHandlerAudioClip.GetContent(req);
            }
            _radioLoading = false;
            if (!_radioOn || _radioPackMode || _stationIndex != 0 ||
                clip == null || _radioSource == null)
                yield break;
            _radioSource.clip = clip;
            _radioSource.volume = _radioVolume * 0.6f;
            _radioSource.loop = true;
            _radioSource.Play();
        }

        private static string Radio965ClipName()
        {
            Bootstrap boot = Bootstrap.Instance;
            float hour = boot != null ? boot.BahiaHourValue : 12f;
            bool driving = DriveSystem.IsDriving;
            if (driving && hour >= 6f && hour < 19f)
                return "radio965_estrada";
            if (hour >= 5f && hour < 12f) return "radio965_manha";
            if (hour >= 12f && hour < 19f) return "radio965_tarde";
            return "radio965_noite";
        }

        /// <summary>Melodia instrumental gerada em código (osciladores):
        /// arpejo pentatônico + baixo, em loop, diferente por estação.</summary>
        private static AudioClip GenerateStationClip(Station station)
        {
            const int sampleRate = 22050;
            int noteCount = 32;
            int samplesPerNote = Mathf.RoundToInt(station.NoteDur * sampleRate);
            int total = samplesPerNote * noteCount;
            var data = new float[total];
            int[] scale = { 0, 2, 4, 7, 9, 12, 14, 16, 19, 21 };
            int[] roots = { 0, -5, -3, -7 }; // progressão por compasso
            int rngState = station.Seed * 1103515245 + 12345;
            for (int note = 0; note < noteCount; note++)
            {
                rngState = rngState * 1103515245 + 12345;
                int pick = ((rngState >> 16) & 0x7fff) % scale.Length;
                int bar = note / 8;
                float freq = station.BaseFreq *
                    Mathf.Pow(2f, (roots[bar] + scale[pick]) / 12f);
                float bassFreq = station.BaseFreq *
                    Mathf.Pow(2f, roots[bar] / 12f) * 0.5f;
                int start = note * samplesPerNote;
                for (int i = 0; i < samplesPerNote; i++)
                {
                    float t = i / (float)sampleRate;
                    float env = Mathf.Exp(-t * 5.5f);
                    float phase = 2f * Mathf.PI * freq * t;
                    float sample = Mathf.Sin(phase) +
                                   0.35f * Mathf.Sin(phase * 2f) +
                                   0.12f * Mathf.Sin(phase * 3f);
                    data[start + i] += sample * env * 0.30f;
                    if (note % 8 == 0)
                    {
                        float bassEnv = Mathf.Exp(-t * 2.2f);
                        data[start + i] += Mathf.Sin(2f * Mathf.PI *
                            bassFreq * t) * bassEnv * 0.22f;
                    }
                    if (note % 4 == 2)
                    {
                        // batidinha suave (triângulo curto)
                        float beatEnv = Mathf.Exp(-t * 18f);
                        data[start + i] += Mathf.Sin(2f * Mathf.PI *
                            140f * t) * beatEnv * 0.10f;
                    }
                }
            }
            // suaviza a emenda do loop
            int fade = 512;
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                data[i] *= k;
                data[total - 1 - i] *= k;
            }
            var clip = AudioClip.Create(station.Name, total, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ---------------- Cidades (agenda) ----------------

        private void DrawCities(Bootstrap boot, Rect body, float s)
        {
            // Agenda das cinco cidades com a distância de estrada
            // auditada: para chegar, viaja-se pelas rodovias do
            // Vale, como na vida real. Nenhum atalho de viagem.
            float y = body.y;
            GUI.Label(new Rect(body.x + 4f * s, y, body.width - 8f * s,
                               30f * s),
                      "Distâncias pela estrada, da cidade mais perto:",
                      _small);
            y += 34f * s;
            for (int i = 0; i < CityCatalog.Cities.Length; i++)
            {
                CityInfo city = CityCatalog.Cities[i];
                float rowH = 76f * s;
                var row = new Rect(body.x, y, body.width, rowH - 8f * s);
                bool here = i == boot.CurrentCityIndex && boot.InCityArea;
                UiTheme.DrawCard(row, here);
                GUI.Label(new Rect(row.x + 12f * s, row.y + 6f * s,
                                   row.width - 24f * s, 28f * s),
                          city.Name, _msgSender);
                string detail;
                if (here)
                    detail = "Você está aqui";
                else if (i == boot.CurrentCityIndex)
                    detail = "Cidade mais perto daqui";
                else
                    detail = string.Format(
                        "{0:0.0} km de estrada de {1}",
                        ValeWorld.DistKm[boot.CurrentCityIndex, i],
                        CityCatalog.Cities[boot.CurrentCityIndex].Name);
                GUI.Label(new Rect(row.x + 12f * s, row.y + 34f * s,
                                   row.width - 24f * s, 32f * s),
                          detail + " — " + city.Description, _small);
                y += rowH;
            }
            GUI.Label(new Rect(body.x + 4f * s, y, body.width - 8f * s,
                               44f * s),
                      "Pegue a BR-420 ou a BA-026 e viaje de verdade: " +
                      "as placas de destino mostram o caminho.",
                      _small);
        }

        // ---------------- Ajustes ----------------

        private void DrawSettings(Bootstrap boot, Rect body, float s)
        {
            float y = body.y + 6f * s;
            GUI.Label(new Rect(body.x, y, body.width, 28f * s),
                      "Qualidade gráfica", _center);
            y += 34f * s;
            string[] names = { "Leve", "Normal", "Alta" };
            float btnW = (body.width - 24f * s) / 3f;
            for (int i = 0; i < 3; i++)
            {
                bool clicked = GUI.Button(
                    new Rect(body.x + i * (btnW + 12f * s), y, btnW, 52f * s),
                    names[i], (int)boot.Quality == i
                        ? _buttonAccent : _buttonGhost);
                if (clicked && (int)boot.Quality != i)
                    boot.SetQuality((QualityLevel)i);
            }
            y += 62f * s;
            GUI.Label(new Rect(body.x + 8f * s, y, body.width - 16f * s, 48f * s),
                      "Alta é o padrão: tudo como na vida real. " +
                      "Leve só se travar. Trocar a qualidade " +
                      "recarrega a cidade.", _centerSmall);
            y += 56f * s;


            GUI.Label(new Rect(body.x, y, body.width, 26f * s),
                      "Volume do rádio", _centerSmall);
            y += 28f * s;
            float newVolume = GUI.HorizontalSlider(
                new Rect(body.x + 20f * s, y, body.width - 40f * s, 30f * s),
                _radioVolume, 0f, 1f);
            if (Mathf.Abs(newVolume - _radioVolume) > 0.001f)
            {
                _radioVolume = newVolume;
                if (_radioSource != null)
                    _radioSource.volume = _radioVolume * 0.6f;
            }
            y += 54f * s;
            GUI.Label(new Rect(body.x + 8f * s, y, body.width - 16f * s, 88f * s),
                      "Vale Simulador: Os Caminhos até o Vale V1.0.1\n" +
                      "Mapa © OpenStreetMap (ODbL) • relevo SRTM\n" +
                      "Apps próprios do jogo, sem marcas reais.",
                      _centerSmall);
        }
    }
}
