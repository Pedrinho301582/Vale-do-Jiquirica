using System.Collections.Generic;
using UnityEngine;

namespace GemeoDigital
{
    /// <summary>
    /// Gestos de toque no celular (decisão do João em 26/12/2026:
    /// "Gestos, sem botões na tela" — F1-F9 não existe no celular).
    /// NENHUM elemento visual: são só áreas invisíveis de toque.
    /// Teclado/mouse (F1-F9, WASD) continuam funcionando no PC e
    /// com teclado externo; este script só lê Input.touches.
    ///
    /// A PÉ:
    ///   arrastar 1 dedo ............ olhar ao redor
    ///   segurar metade esquerda .... andar para frente
    ///   segurar 2 dedos ............ correr para frente
    ///   toque duplo metade direita . acenar (F4)
    ///   segurar metade direita ..... entrar no ônibus (F3)
    /// DIRIGINDO (únicos controles visíveis: volante e pedais,
    /// ordem do João em 26/12/2026; somem ao sair do ônibus):
    ///   segurar pedal direito ...... acelerar
    ///   segurar pedal esquerdo ..... frear / ré
    ///   arrastar o volante ......... virar
    ///   arrastar na parte de cima .. olhar ao redor da cabine
    ///   toque duplo parte de cima .. buzina (F6)
    ///   deslizar p/ direita ........ porta (F5)
    ///   deslizar p/ esquerda ....... farol (F7)
    ///   deslizar p/ baixo .......... limpador (F8)
    ///   segurar parte de cima ...... sair do ônibus (F3)
    /// SEMPRE:
    ///   deslizar de baixo p/ cima .. celular do jogo (F2)
    ///   deslizar de cima p/ baixo .. celular aberto no Mapa
    ///   2 dedos deslizar p/ cima ... rádio 96,5 (F9)
    ///   toque com 3 dedos .......... ajuda (F1)
    ///
    /// Com o celular do jogo ou a ajuda abertos, os gestos do
    /// mundo pausam: nada dispara por baixo dos aplicativos.
    /// Na ajuda aberta, um toque fecha a ajuda.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GestosToque : MonoBehaviour
    {
        // Estado contínuo (vale enquanto o dedo está na tela).
        public static bool Andar { get; private set; }
        public static bool Correr { get; private set; }
        /// <summary>Olhar a pé, em graus neste frame (x=yaw).</summary>
        public static Vector2 OlharDelta { get; private set; }
        /// <summary>-1 freio/ré .. 1 acelerador (dirigindo).</summary>
        public static float Acelerador { get; private set; }
        /// <summary>-1 esquerda .. 1 direita (dirigindo).</summary>
        public static float Volante { get; private set; }
        public static bool VolanteAtivo { get; private set; }
        /// <summary>Arrastar na parte de cima da cabine, em pixels.</summary>
        public static Vector2 OlharCabineDelta { get; private set; }

        // Ações de um frame só (equivalentes às teclas F1-F9).
        public static bool Ajuda { get; private set; }    // F1
        public static bool Celular { get; private set; }  // F2
        public static bool Onibus { get; private set; }   // F3
        public static bool Acenar { get; private set; }   // F4
        public static bool Porta { get; private set; }    // F5
        public static bool Buzina { get; private set; }   // F6
        public static bool Farol { get; private set; }    // F7
        public static bool Limpador { get; private set; } // F8
        public static bool Radio { get; private set; }    // F9
        public static bool Mapa { get; private set; }     // celular no Mapa

        private class Toque
        {
            public Vector2 Inicio;
            public Vector2 Ultima;
            public float InicioTempo;
            public float MaiorDesvio;
            public bool LongoDisparou;
            public bool Borda;
        }

        private readonly Dictionary<int, Toque> _toques =
            new Dictionary<int, Toque>();
        private float _ultimoToqueTempo = -10f;
        private Vector2 _ultimoToquePos;
        private bool _tresDedosDisparou;
        private bool _doisDedosAtivo;
        private Vector2 _doisDedosInicio;
        private bool _doisDedosDisparou;

        private void OnDisable()
        {
            Limpar();
        }

        private void Limpar()
        {
            _toques.Clear();
            Andar = Correr = VolanteAtivo = false;
            Acelerador = Volante = 0f;
            OlharDelta = OlharCabineDelta = Vector2.zero;
            Ajuda = Celular = Onibus = Acenar = Porta = Buzina =
                Farol = Limpador = Radio = Mapa = false;
            _tresDedosDisparou = false;
            _doisDedosAtivo = false;
        }

        private void Update()
        {
            // Ações valem um frame; estado contínuo recalcula abaixo.
            Ajuda = Celular = Onibus = Acenar = Porta = Buzina =
                Farol = Limpador = Radio = Mapa = false;
            Andar = Correr = VolanteAtivo = false;
            Acelerador = Volante = 0f;
            OlharDelta = OlharCabineDelta = Vector2.zero;

            int count = Input.touchCount;
            if (count == 0)
            {
                _toques.Clear();
                _tresDedosDisparou = false;
                _doisDedosAtivo = false;
                return;
            }

            // Celular do jogo aberto: o toque é dos aplicativos,
            // nenhum gesto do mundo dispara por baixo.
            if (PhoneHud.IsOpen)
            {
                _toques.Clear();
                _doisDedosAtivo = false;
                return;
            }

            float w = Mathf.Max(1f, Screen.width);
            float h = Mathf.Max(1f, Screen.height);
            bool dirigindo = DriveSystem.IsDriving;

            // Registra/atualiza cada dedo.
            var vivos = new HashSet<int>();
            for (int i = 0; i < count; i++)
            {
                Touch t = Input.GetTouch(i);
                vivos.Add(t.fingerId);
                Toque tr;
                if (!_toques.TryGetValue(t.fingerId, out tr) ||
                    t.phase == TouchPhase.Began)
                {
                    tr = new Toque
                    {
                        Inicio = t.position,
                        Ultima = t.position,
                        InicioTempo = Time.time,
                        Borda = t.position.y < h * 0.06f ||
                                t.position.y > h * 0.94f
                    };
                    _toques[t.fingerId] = tr;
                }
                tr.Ultima = t.position;
                float desvio = Vector2.Distance(tr.Inicio, t.position);
                if (desvio > tr.MaiorDesvio) tr.MaiorDesvio = desvio;
            }
            // Remove dedos que sumiram sem Ended (cancelamento).
            var mortos = new List<int>();
            foreach (KeyValuePair<int, Toque> kv in _toques)
                if (!vivos.Contains(kv.Key)) mortos.Add(kv.Key);
            foreach (int id in mortos) _toques.Remove(id);

            // Ajuda aberta: um toque curto fecha; o resto pausa.
            if (Hud.HelpOpen)
            {
                for (int i = 0; i < count; i++)
                {
                    Touch t = Input.GetTouch(i);
                    Toque tr;
                    if (t.phase == TouchPhase.Ended &&
                        _toques.TryGetValue(t.fingerId, out tr) &&
                        Time.time - tr.InicioTempo < 0.4f &&
                        tr.MaiorDesvio < h * 0.03f)
                        Ajuda = true;
                }
                return;
            }

            // Três dedos: ajuda (F1), uma vez por contato.
            if (count >= 3)
            {
                if (!_tresDedosDisparou)
                {
                    _tresDedosDisparou = true;
                    Ajuda = true;
                }
                return;
            }

            // Dois dedos: correr (a pé), rádio ao deslizar p/ cima,
            // sair do ônibus segurando parados (dirigindo).
            if (count == 2)
            {
                Vector2 media = Vector2.zero;
                float maisNovo = 0f;
                for (int i = 0; i < count; i++)
                {
                    Touch t = Input.GetTouch(i);
                    media += t.position;
                    Toque tr;
                    if (_toques.TryGetValue(t.fingerId, out tr))
                    {
                        maisNovo = Mathf.Max(maisNovo,
                            Time.time - tr.InicioTempo);
                    }
                }
                media *= 0.5f;
                if (!_doisDedosAtivo)
                {
                    _doisDedosAtivo = true;
                    _doisDedosInicio = media;
                    _doisDedosDisparou = false;
                }
                float dy = media.y - _doisDedosInicio.y;
                if (!_doisDedosDisparou && dy > h * 0.14f &&
                    _doisDedosInicio.y > h * 0.5f)
                {
                    _doisDedosDisparou = true;
                    Radio = true; // F9
                }
                if (!dirigindo && !_doisDedosDisparou &&
                    maisNovo > 0.15f)
                {
                    Correr = true;
                    Andar = true;
                }
            }
            else
            {
                _doisDedosAtivo = false;
            }

            // Um dedo: olhar, andar, pedais, volante e ações.
            for (int i = 0; i < count; i++)
            {
                Touch t = Input.GetTouch(i);
                Toque tr;
                if (!_toques.TryGetValue(t.fingerId, out tr)) continue;
                float idade = Time.time - tr.InicioTempo;
                bool esquerda = tr.Inicio.x < w * 0.5f;
                bool parteBaixo = tr.Inicio.y < h * 0.65f;

                if (t.phase == TouchPhase.Moved ||
                    t.phase == TouchPhase.Stationary)
                {
                    if (!dirigindo)
                    {
                        // Arrastar olha ao redor (menos gesto de
                        // borda, que abre celular/mapa).
                        if (count == 1 && !tr.Borda &&
                            t.phase == TouchPhase.Moved)
                        {
                            float graus = 140f / h;
                            OlharDelta += new Vector2(
                                t.deltaPosition.x * graus,
                                -t.deltaPosition.y * graus);
                        }
                        if (count == 1 && esquerda && idade > 0.15f)
                            Andar = true;
                        // Segurar metade direita parado: ônibus (F3).
                        if (count == 1 && !esquerda && !tr.LongoDisparou &&
                            idade > 0.65f && tr.MaiorDesvio < h * 0.03f)
                        {
                            tr.LongoDisparou = true;
                            Onibus = true;
                        }
                    }
                    else
                    {
                        if (NoVolante(tr.Inicio, w, h))
                        {
                            // Volante visível: arrastar p/ lados vira.
                            float giro = (t.position.x - tr.Inicio.x) /
                                         (w * 0.22f);
                            VolanteAtivo = true;
                            Volante = Mathf.Clamp(giro, -1f, 1f);
                        }
                        else if (NoPedalFreio(tr.Inicio, w, h) ||
                                 NoPedalAcelerador(tr.Inicio, w, h))
                        {
                            // Pedal visível segurado (freio tem
                            // prioridade se os dois forem segurados).
                            if (idade > 0.05f)
                            {
                                float pedal =
                                    NoPedalFreio(tr.Inicio, w, h)
                                        ? -1f : 1f;
                                if (pedal < 0f || Acelerador >= 0f)
                                    Acelerador = pedal;
                            }
                        }
                        else if (!parteBaixo && count == 1 && !tr.Borda)
                        {
                            if (t.phase == TouchPhase.Moved)
                                OlharCabineDelta += t.deltaPosition;
                            // Segurar a parte de cima parado: sair (F3).
                            if (!tr.LongoDisparou && idade > 0.65f &&
                                tr.MaiorDesvio < h * 0.03f)
                            {
                                tr.LongoDisparou = true;
                                Onibus = true;
                            }
                        }
                    }
                }

                if (t.phase == TouchPhase.Ended && count == 1)
                    AoSoltarUmDedo(t, tr, dirigindo, w, h);
            }
        }


        // ---------- volante e pedais (só dirigindo) ----------
        // Geometria única p/ toque e desenho (origem embaixo).
        private static Rect PedalFreio(float w, float h)
        {
            return new Rect(w * 0.035f, h * 0.05f,
                            w * 0.13f, h * 0.30f);
        }
        private static Rect PedalAcelerador(float w, float h)
        {
            return new Rect(w * 0.835f, h * 0.05f,
                            w * 0.13f, h * 0.38f);
        }
        private static Vector2 CentroVolante(float w, float h)
        {
            return new Vector2(w * 0.20f, h * 0.62f);
        }
        private static float RaioVolante(float w, float h)
        {
            return Mathf.Min(w, h) * 0.20f;
        }
        private static bool NoPedalFreio(Vector2 p, float w, float h)
        {
            Rect r = PedalFreio(w, h);
            return p.x >= r.x - w * 0.02f && p.x <= r.x + r.width + w * 0.02f &&
                   p.y >= r.y && p.y <= r.y + r.height + h * 0.04f;
        }
        private static bool NoPedalAcelerador(Vector2 p, float w, float h)
        {
            Rect r = PedalAcelerador(w, h);
            return p.x >= r.x - w * 0.02f && p.x <= r.x + r.width + w * 0.02f &&
                   p.y >= r.y && p.y <= r.y + r.height + h * 0.04f;
        }
        private static bool NoVolante(Vector2 p, float w, float h)
        {
            return Vector2.Distance(p, CentroVolante(w, h)) <=
                   RaioVolante(w, h) * 1.15f;
        }

        /// <summary>Volante e pedais: os ÚNICOS controles visíveis,
        /// e só no modo direção (ordem do João). A pé, nada aparece.
        /// Some também com celular/ajuda abertos.</summary>
        private void OnGUI()
        {
            if (!DriveSystem.IsDriving || PhoneHud.IsOpen ||
                Hud.HelpOpen || !Input.touchSupported)
                return;
            float w = Screen.width, h = Screen.height;
            float s = Hud.UiScale;
            GUIStyle rotulo = UiTheme.Label(s, 13, UiTheme.TextMain,
                                            true, TextAnchor.MiddleCenter);

            // Pedais (origem de toque embaixo -> GUI em cima).
            Rect freio = PedalFreio(w, h);
            Rect acel = PedalAcelerador(w, h);
            var freioGui = new Rect(freio.x,
                h - freio.y - freio.height, freio.width, freio.height);
            var acelGui = new Rect(acel.x,
                h - acel.y - acel.height, acel.width, acel.height);
            UiTheme.DrawPill(freioGui, Acelerador < 0f
                ? UiTheme.Danger
                : new Color(0.10f, 0.14f, 0.15f, 0.72f));
            UiTheme.DrawPill(acelGui, Acelerador > 0f
                ? UiTheme.Accent
                : new Color(0.10f, 0.14f, 0.15f, 0.72f));
            GUI.Label(freioGui, "FREIO", rotulo);
            GUI.Label(acelGui, "ACELERADOR", rotulo);

            // Volante: aro + raios + cubo, girando com o esterço.
            Vector2 c = CentroVolante(w, h);
            float r = RaioVolante(w, h);
            var centroGui = new Vector2(c.x, h - c.y);
            Matrix4x4 antiga = GUI.matrix;
            GUIUtility.RotateAroundPivot(Volante * 130f, centroGui);
            var aro = new Rect(centroGui.x - r, centroGui.y - r,
                               r * 2f, r * 2f);
            Color corAntiga = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.92f);
            GUI.DrawTexture(aro, UiTheme.RingTex);
            GUI.color = corAntiga;
            UiTheme.DrawPill(new Rect(centroGui.x - r * 0.92f,
                centroGui.y - r * 0.07f, r * 1.84f, r * 0.14f),
                new Color(0.10f, 0.14f, 0.15f, 0.88f));
            UiTheme.DrawPill(new Rect(centroGui.x - r * 0.07f,
                centroGui.y, r * 0.14f, r * 0.92f),
                new Color(0.10f, 0.14f, 0.15f, 0.88f));
            float cubo = r * 0.42f;
            GUI.DrawTexture(new Rect(centroGui.x - cubo / 2f,
                centroGui.y - cubo / 2f, cubo, cubo),
                UiTheme.KnobTex);
            GUI.matrix = antiga;
        }

        /// <summary>Toque curto, toque duplo e deslizes de um dedo,
        /// reconhecidos ao soltar.</summary>
        private void AoSoltarUmDedo(Touch t, Toque tr, bool dirigindo,
                                    float w, float h)
        {
            float duracao = Time.time - tr.InicioTempo;
            Vector2 d = t.position - tr.Inicio;
            float limiar = Mathf.Min(w, h) * 0.12f;

            if (duracao < 0.6f && Mathf.Abs(d.y) > limiar &&
                Mathf.Abs(d.y) > Mathf.Abs(d.x) * 1.4f)
            {
                if (d.y > 0f && tr.Inicio.y < h * 0.10f)
                {
                    Celular = true; // F2: de baixo p/ cima
                    return;
                }
                if (d.y < 0f && tr.Inicio.y > h * 0.90f)
                {
                    Mapa = true; // de cima p/ baixo: celular no Mapa
                    return;
                }
                if (dirigindo && d.y < 0f)
                {
                    Limpador = true; // F8: deslizar p/ baixo
                    return;
                }
            }
            if (dirigindo && duracao < 0.6f &&
                Mathf.Abs(d.x) > limiar &&
                Mathf.Abs(d.x) > Mathf.Abs(d.y) * 1.4f)
            {
                if (d.x > 0f) Porta = true;  // F5: p/ direita
                else Farol = true;           // F7: p/ esquerda
                return;
            }

            // Toque curto: segundo toque rápido = toque duplo.
            if (duracao < 0.3f && tr.MaiorDesvio < h * 0.03f)
            {
                bool duplo = Time.time - _ultimoToqueTempo < 0.38f &&
                    Vector2.Distance(_ultimoToquePos, t.position) <
                        h * 0.18f;
                _ultimoToqueTempo = Time.time;
                _ultimoToquePos = t.position;
                if (!duplo) return;
                _ultimoToqueTempo = -10f;
                if (dirigindo)
                {
                    if (t.position.y > h * 0.55f) Buzina = true; // F6
                }
                else if (t.position.x > w * 0.5f)
                {
                    Acenar = true; // F4
                }
            }
        }
    }
}
