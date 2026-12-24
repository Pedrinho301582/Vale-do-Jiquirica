using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GemeoDigital
{
    /// <summary>
    /// Celular dentro do jogo (v0.5), desenhado com OnGUI como o HUD.
    /// Abre pelo botão "Celular" ou tecla C; o jogo continua rodando
    /// atrás (não trava). Apps próprios, sem marcas reais:
    /// Mapa (ruas reais do OSM da cidade atual + sua posição),
    /// Câmera (foto de verdade salva na pasta do jogo), Mensagens
    /// (avisos do carro 360°, do ônibus escolar e das cidades),
    /// Relógio/Clima (hora real da Bahia), Rádio (estações fictícias
    /// locais com música gerada em código), Cidades (agenda das
    /// cinco cidades com botão "ir") e Ajustes (qualidade/voar).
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
        private bool _wasStreetViewNear;
        private bool _wasSchoolBusNear;
        private float _streetViewMsgCooldown;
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
            new Station { Name = "Rádio Vale FM", Freq = "96,1",
                Desc = "Forró e piseiro instrumental do Vale (fictícia)",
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
        private int _radioClipStation = -1;
        private float _radioVolume = 0.35f;

        // Estilos/texturas
        private GUIStyle _title, _big, _label, _small, _button, _appLabel,
                         _msgSender, _msgText, _center, _centerSmall, _toast,
                         _status, _statusCenter;
        private float _styleScale = -1f;
        private Texture2D _texFrame, _texScreen, _texWhite, _texTeal,
                          _texDark, _texGray, _texLight, _texCircle,
                          _texToast;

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
            if (Input.GetKeyDown(KeyCode.C))
                SetOpen(!IsOpen);
            else if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
                SetOpen(false);
            PollGameMessages();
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
            _streetViewMsgCooldown -= Time.deltaTime;
            _schoolBusMsgCooldown -= Time.deltaTime;

            if (!boot.IsLoading && _announcedCity != boot.CurrentCityIndex)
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

            if (boot.StreetViewCarNearby && !_wasStreetViewNear &&
                _streetViewMsgCooldown <= 0f)
            {
                _streetViewMsgCooldown = 150f;
                AddMessage("Carro 360°",
                    "Estou passando pertinho de você fotografando as " +
                    "ruas. Acene para aparecer no mapa!", true);
            }
            _wasStreetViewNear = boot.StreetViewCarNearby;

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
            _title = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(21f * s), fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.10f, 0.16f, 0.22f) },
            };
            _big = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(44f * s), fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.08f, 0.20f, 0.30f) },
            };
            _label = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(16f * s), wordWrap = true,
                normal = { textColor = new Color(0.12f, 0.16f, 0.20f) },
            };
            _small = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(13f * s), wordWrap = true,
                normal = { textColor = new Color(0.32f, 0.38f, 0.44f) },
            };
            _center = new GUIStyle(_label) { alignment = TextAnchor.MiddleCenter };
            _status = new GUIStyle(_label)
            {
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white },
                fontSize = Mathf.RoundToInt(15f * s),
            };
            _statusCenter = new GUIStyle(_status)
            { alignment = TextAnchor.MiddleCenter };
            _toast = new GUIStyle(_center)
            {
                normal = { textColor = Color.white },
                fontSize = Mathf.RoundToInt(15f * s),
            };
            _centerSmall = new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter };
            _button = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.RoundToInt(16f * s), fontStyle = FontStyle.Bold,
                wordWrap = true,
            };
            _appLabel = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(14f * s), fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.10f, 0.16f, 0.22f) },
            };
            _msgSender = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(14f * s), fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.05f, 0.38f, 0.55f) },
            };
            _msgText = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(15f * s), wordWrap = true,
                normal = { textColor = new Color(0.12f, 0.16f, 0.20f) },
            };
            if (_texFrame == null)
            {
                _texFrame = Solid(new Color(0.07f, 0.08f, 0.10f));
                _texScreen = Solid(new Color(0.93f, 0.96f, 0.98f));
                _texWhite = Solid(Color.white);
                _texTeal = Solid(new Color(0.05f, 0.45f, 0.55f));
                _texDark = Solid(new Color(0.12f, 0.16f, 0.22f));
                _texGray = Solid(new Color(0.55f, 0.60f, 0.65f));
                _texLight = Solid(new Color(0.84f, 0.89f, 0.92f));
                _texToast = Solid(new Color(0f, 0f, 0f, 0.62f));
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
            GUI.DrawTexture(phone, _texFrame);
            Rect screen = new Rect(phone.x + 10f * s, phone.y + 10f * s,
                                   phone.width - 20f * s,
                                   phone.height - 20f * s);
            GUI.DrawTexture(screen, _texScreen);
            // câmera frontal (bolinha) no topo da moldura
            GUI.DrawTexture(new Rect(phone.x + phone.width / 2f - 5f * s,
                                     phone.y + 2f * s, 10f * s, 7f * s),
                            _texGray);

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
                           _app == App.Home ? "Fechar" : "Início", _button))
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
            GUI.DrawTexture(rect, _texToast);
            GUI.Label(new Rect(rect.x + 12f * s, rect.y + 4f * s,
                               rect.width - 24f * s, rect.height - 8f * s),
                      "Mensagem — " + _toastText, _toast);
        }

        private void DrawStatusBar(Bootstrap boot, Rect rect, float s)
        {
            GUI.DrawTexture(rect, _texTeal);
            GUI.Label(new Rect(rect.x + 12f * s, rect.y + 3f * s, 90f * s, rect.height),
                      boot.BahiaTimeText, _status);
            GUI.Label(rect, boot.CurrentCityName, _statusCenter);
            // sinal + bateria (desenho simples)
            float bx = rect.x + rect.width - 86f * s;
            for (int i = 0; i < 4; i++)
                GUI.DrawTexture(new Rect(bx + i * 7f * s,
                                         rect.y + rect.height - (8f + i * 4f) * s,
                                         5f * s, (5f + i * 4f) * s), _texWhite);
            GUI.DrawTexture(new Rect(rect.x + rect.width - 48f * s,
                                     rect.y + 8f * s, 34f * s, 14f * s), _texWhite);
            GUI.DrawTexture(new Rect(rect.x + rect.width - 45f * s,
                                     rect.y + 11f * s, 24f * s, 8f * s), _texTeal);
        }

        private Rect DrawAppHeader(Rect content, float s)
        {
            float h = 48f * s;
            if (GUI.Button(new Rect(content.x, content.y, 104f * s, h),
                           "< Voltar", _button))
                _app = App.Home;
            GUI.Label(new Rect(content.x + 110f * s, content.y,
                               content.width - 220f * s, h),
                      AppTitle(_app), _title);
            if (GUI.Button(new Rect(content.x + content.width - 52f * s,
                                    content.y, 52f * s, h), "X", _button))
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
            if (boot.StreetViewCarNearby || boot.SchoolBusNearby)
            {
                string alert = boot.StreetViewCarNearby
                    ? "O carro 360° está por perto!"
                    : "O ônibus escolar está por perto!";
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
                new Color(0.20f, 0.65f, 0.35f), new Color(0.25f, 0.30f, 0.38f),
                new Color(0.15f, 0.60f, 0.85f), new Color(0.95f, 0.60f, 0.15f),
                new Color(0.80f, 0.25f, 0.45f), new Color(0.45f, 0.35f, 0.80f),
                new Color(0.45f, 0.50f, 0.55f),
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
                bool clicked = GUI.Button(rect, "", _button);
                GUI.backgroundColor = old;
                DrawAppIcon(apps[i], rect, s);
                if (apps[i] == App.Messages && UnreadCount > 0)
                {
                    var badge = new Rect(rect.x + rect.width - 16f * s,
                                         rect.y - 6f * s, 26f * s, 26f * s);
                    Color oldColor = GUI.color;
                    GUI.color = new Color(0.90f, 0.20f, 0.20f);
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
            string info = boot.CurrentCityName + " — ruas reais do OpenStreetMap";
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
            Vector3 playerPos = boot.Player.transform.position;
            float heading = boot.Player.transform.eulerAngles.y;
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
            GUI.DrawTexture(preview, _texDark);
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

            float y = preview.y + preview.height + 14f * s;
            if (GUI.Button(new Rect(body.x + body.width * 0.18f, y,
                                    body.width * 0.64f, 58f * s),
                           "Tirar foto", _button))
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
                GUI.DrawTexture(bubble, _texLight);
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
            bool playing = _radioSource != null && _radioSource.isPlaying;
            if (GUI.Button(new Rect(body.x + btnW + 12f * s, y, btnW, 56f * s),
                           playing ? "Pausar" : "Ouvir", _button))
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
            GUI.Label(new Rect(body.x + 10f * s, y, body.width - 20f * s, 52f * s),
                      "Estações fictícias do jogo, com música gerada em " +
                      "código. Nenhuma rádio de verdade é reproduzida.",
                      _centerSmall);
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
            if (_radioSource.isPlaying) _radioSource.Stop();
            else PlayStation();
        }

        private void PlayStation()
        {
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
            float y = body.y;
            Vector3 playerPos = boot.Player != null
                ? boot.Player.transform.position : Vector3.zero;
            for (int i = 0; i < CityCatalog.Cities.Length; i++)
            {
                CityInfo city = CityCatalog.Cities[i];
                float rowH = 84f * s;
                var row = new Rect(body.x, y, body.width, rowH - 8f * s);
                GUI.DrawTexture(row, i == boot.CurrentCityIndex
                                     ? _texLight : _texWhite);
                GUI.Label(new Rect(row.x + 12f * s, row.y + 6f * s,
                                   row.width - 118f * s, 28f * s),
                          city.Name, _msgSender);
                Vector3 center = GeoMath.ToLocal(city.Lat, city.Lon, 0f);
                float distKm = Vector3.Distance(playerPos, center) / 1000f;
                string detail = i == boot.CurrentCityIndex
                    ? "Você está aqui"
                    : string.Format("{0:0.0} km daqui", distKm);
                GUI.Label(new Rect(row.x + 12f * s, row.y + 34f * s,
                                   row.width - 118f * s, 36f * s),
                          detail + " — " + city.Description, _small);
                Color old = GUI.backgroundColor;
                if (i == boot.CurrentCityIndex)
                    GUI.backgroundColor = new Color(0.45f, 0.75f, 0.50f);
                bool go = GUI.Button(new Rect(row.x + row.width - 96f * s,
                                              row.y + 14f * s, 84f * s, 48f * s),
                                     i == boot.CurrentCityIndex ? "Aqui" : "Ir >",
                                     _button);
                GUI.backgroundColor = old;
                if (go && i != boot.CurrentCityIndex)
                {
                    boot.GoToCity(i);
                    AddMessage("Vale Simulador",
                        "Viajando para " + city.Name + "...", false);
                    _app = App.Home;
                }
                y += rowH;
            }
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
                Color old = GUI.backgroundColor;
                if ((int)boot.Quality == i)
                    GUI.backgroundColor = new Color(0.40f, 0.75f, 0.50f);
                bool clicked = GUI.Button(
                    new Rect(body.x + i * (btnW + 12f * s), y, btnW, 52f * s),
                    names[i], _button);
                GUI.backgroundColor = old;
                if (clicked && (int)boot.Quality != i)
                    boot.SetQuality((QualityLevel)i);
            }
            y += 62f * s;
            GUI.Label(new Rect(body.x + 8f * s, y, body.width - 16f * s, 48f * s),
                      "Alta é o padrão: tudo como na vida real. " +
                      "Leve só se travar. Trocar a qualidade " +
                      "recarrega a cidade.", _centerSmall);
            y += 56f * s;

            PlayerController player = boot.Player;
            if (player != null &&
                GUI.Button(new Rect(body.x + body.width * 0.18f, y,
                                    body.width * 0.64f, 54f * s),
                           player.Flying ? "Voltar a andar" : "Voar pela cidade",
                           _button))
                player.ToggleFly();
            y += 70f * s;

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
                      "Vale Simulador: O Centenário Mutuipense V1.0.1\n" +
                      "Mapa © OpenStreetMap (ODbL) • relevo SRTM\n" +
                      "Apps próprios do jogo, sem marcas reais.",
                      _centerSmall);
        }
    }
}
