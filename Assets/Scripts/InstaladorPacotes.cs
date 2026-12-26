using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Threading;
using UnityEngine;
using UnityEngine.Networking;

namespace GemeoDigital
{
    /// <summary>
    /// Instalador dos pacotes das 5 cidades na primeira abertura
    /// (25/12/2026, rota base + pacotes aprovada pelo João).
    ///
    /// A base que sobe pelo GitHub é pequena; o detalhe real de
    /// Mutuípe, Amargosa, Jiquiriçá, Laje e Ubaíra (texturas, céu,
    /// modelos, ambientes e a grade longa da emissora própria no
    /// dial 96,5, mais a fatia do detalhe compartilhado da base)
    /// baixa na primeira abertura para
    /// persistentDataPath/ValeSimuladorPacotes/V1.0.1/ e o mundo só
    /// abre depois que os 5 pacotes estão instalados e conferidos
    /// (tamanho + SHA-256 do zip e de cada arquivo extraído) e a
    /// soma base instalada + pacotes fecha pelo menos 2 GB, sem
    /// enchimento. Download retomável (Range), repetição automática
    /// com espera crescente em caso de falha, extração em pasta
    /// temporária com troca só no fim (nunca pacote pela metade) e
    /// tela moderna de progresso sem nenhum botão de toque.
    /// </summary>
    public class InstaladorPacotes : MonoBehaviour
    {
        // ============================================================
        // CONFIGURAÇÃO ÚNICA DA URL DOS PACOTES
        // Troque o endereço de exemplo abaixo pelo endereço real
        // onde os 5 zips do manifesto forem hospedados, mantendo os
        // nomes de arquivo do catálogo (PacotesCatalogo). É o único
        // lugar do código com essa URL. Enquanto estiver o exemplo
        // (.invalid), o jogo mostra a tela de instalação e tenta de
        // novo sem parar, sem abrir o mundo incompleto.
        // ============================================================
        public const string UrlBasePacotes =
            "https://github.com/Pedrinho301582/Vale-do-Jiquirica/releases/download/v1.0.1-pacotes/";

        public const long MetaInstaladaBytes = 2000000000L; // 2 GB

        public static bool Instalado { get; private set; }
        public static long BytesPacotesInstalados { get; private set; }

        public static string RaizInstalacao
        {
            get
            {
                return Path.Combine(Application.persistentDataPath,
                    "ValeSimuladorPacotes", "V1.0.1");
            }
        }

        /// <summary>Caminho de um arquivo do detalhe compartilhado
        /// já instalado (ex.: "Textures/asphalt.jpg"), ou null.</summary>
        public static string CaminhoBaseDetalhe(string relativo)
        {
            string caminho = Path.Combine(RaizInstalacao,
                "BaseDetalhe", relativo);
            return File.Exists(caminho) ? caminho : null;
        }

        public static string UrlArquivoLocal(string caminho)
        {
            return new Uri(caminho).AbsoluteUri;
        }

        [Serializable]
        private class ArquivoInstalacao
        {
            public string arquivo = "";
            public long bytes = 0;
            public string sha256 = "";
        }

        [Serializable]
        private class ListaInstalacao
        {
            public string cidade = "";
            public string nome = "";
            public string versao = "";
            public long bytes = 0;
            public List<ArquivoInstalacao> arquivos =
                new List<ArquivoInstalacao>();
        }

        [Serializable]
        private class Marcador
        {
            public string slug;
            public string sha256Zip;
            public long bytesExtraido;
            public int arquivos;
        }

        private readonly string[] _estado =
            new string[PacotesCatalogo.Pacotes.Length];
        private readonly float[] _fracao =
            new float[PacotesCatalogo.Pacotes.Length];
        private bool _mostrar;
        private string _mensagem = "";
        private string _detalhe = "";
        private long _bytesProntos;
        private GUIStyle _titulo, _sub, _linha, _pequeno;
        private float _escalaEstilo = -1f;

        private string PastaDownloads
        {
            get { return Path.Combine(RaizInstalacao, "Downloads"); }
        }

        private string PastaMarcadores
        {
            get { return Path.Combine(RaizInstalacao, "Marcadores"); }
        }

        /// <summary>Corrotina principal: só retorna com os 5 pacotes
        /// instalados e conferidos e a soma fechando 2 GB.</summary>
        public IEnumerator GarantirInstalado()
        {
            for (int i = 0; i < _estado.Length; i++)
            {
                _estado[i] = "aguardando";
                _fracao[i] = 0f;
            }

            // Editor com a fonte completa (pacotes em
            // StreamingAssets no disco): nada a baixar.
            if (Application.isEditor &&
                Directory.Exists(Path.Combine(
                    Application.streamingAssetsPath,
                    "Pacotes", "Mutuipe")))
            {
                BytesPacotesInstalados =
                    PacotesCatalogo.TotalBytesExtraido;
                Instalado = true;
                yield break;
            }

            Directory.CreateDirectory(RaizInstalacao);
            Directory.CreateDirectory(PastaDownloads);
            Directory.CreateDirectory(PastaMarcadores);

            int tentativa = 0;
            while (true)
            {
                tentativa++;
                string erro = null;
                yield return InstalarTodos(
                    delegate (string e) { erro = e; });
                if (erro == null)
                {
                    long total = BytesBaseInstalada() +
                                 BytesPacotesInstalados;
                    if (total >= MetaInstaladaBytes)
                    {
                        Instalado = true;
                        _mostrar = false;
                        Debug.Log("[GemeoDigital] Pacotes instalados: " +
                            FormatarGB(BytesPacotesInstalados) +
                            " de detalhe + base " +
                            FormatarGB(BytesBaseInstalada()) +
                            " = " + FormatarGB(total) + ".");
                        yield break;
                    }
                    erro = "A soma instalada ainda não fechou 2 GB (" +
                           FormatarGB(total) + ").";
                }

                _mostrar = true;
                float espera = Mathf.Min(30f,
                    2f * Mathf.Pow(2f, Mathf.Min(tentativa - 1, 4)));
                _mensagem = erro;
                _detalhe = "Tentando de novo em " +
                    Mathf.RoundToInt(espera) +
                    " s. Confira a conexão (Wi-Fi recomendado) e " +
                    "não feche o jogo: o download continua de onde " +
                    "parou.";
                float fim = Time.realtimeSinceStartup + espera;
                while (Time.realtimeSinceStartup < fim)
                    yield return null;
            }
        }

        private IEnumerator InstalarTodos(Action<string> feito)
        {
            _bytesProntos = 0;
            bool precisaBaixar = false;
            for (int i = 0; i < PacotesCatalogo.Pacotes.Length; i++)
            {
                PacotesCatalogo.Pacote pacote =
                    PacotesCatalogo.Pacotes[i];
                if (ConferirInstalado(pacote))
                {
                    _estado[i] = "pronto";
                    _fracao[i] = 1f;
                    _bytesProntos += pacote.BytesExtraido;
                }
                else
                {
                    _estado[i] = "aguardando";
                    _fracao[i] = 0f;
                    precisaBaixar = true;
                }
            }
            BytesPacotesInstalados = _bytesProntos;
            if (!precisaBaixar)
            {
                feito(null);
                yield break;
            }

            _mostrar = true;
            _mensagem = "Instalando o detalhe real das 5 cidades";
            _detalhe = "Primeira abertura: o Vale inteiro baixa uma " +
                "vez só e fica guardado no aparelho.";

            string erroEspaco = ConferirEspacoLivre();
            if (erroEspaco != null)
            {
                feito(erroEspaco);
                yield break;
            }

            for (int i = 0; i < PacotesCatalogo.Pacotes.Length; i++)
            {
                PacotesCatalogo.Pacote pacote =
                    PacotesCatalogo.Pacotes[i];
                if (_estado[i] == "pronto") continue;
                string erro = null;
                yield return InstalarUm(i, pacote,
                    delegate (string e) { erro = e; });
                if (erro != null)
                {
                    _estado[i] = "erro";
                    feito(erro);
                    yield break;
                }
                _estado[i] = "pronto";
                _fracao[i] = 1f;
                _bytesProntos += pacote.BytesExtraido;
                BytesPacotesInstalados = _bytesProntos;
            }
            feito(null);
        }

        private IEnumerator InstalarUm(
            int indice, PacotesCatalogo.Pacote pacote,
            Action<string> feito)
        {
            string zipFinal = Path.Combine(PastaDownloads,
                pacote.ArquivoZip);
            string parcial = zipFinal + ".part";

            // Zip já baixado de uma tentativa anterior: confere o
            // hash antes de baixar qualquer coisa de novo.
            bool zipOk = File.Exists(zipFinal) &&
                new FileInfo(zipFinal).Length == pacote.BytesZip &&
                Sha256Arquivo(zipFinal) == pacote.Sha256Zip;
            if (!zipOk && File.Exists(zipFinal))
                File.Delete(zipFinal);

            if (!zipOk)
            {
                _estado[indice] = "baixando";
                string erroDownload = null;
                yield return Baixar(indice, pacote, parcial,
                    delegate (string e) { erroDownload = e; });
                if (erroDownload != null)
                {
                    feito(erroDownload);
                    yield break;
                }
                _estado[indice] = "conferindo";
                _fracao[indice] = 0.55f;
                yield return null;
                if (new FileInfo(parcial).Length != pacote.BytesZip ||
                    Sha256Arquivo(parcial) != pacote.Sha256Zip)
                {
                    // Arquivo corrompido não vira instalação: apaga
                    // e a próxima tentativa baixa do zero.
                    File.Delete(parcial);
                    feito("O pacote de " + pacote.Nome +
                        " chegou corrompido e foi descartado.");
                    yield break;
                }
                if (File.Exists(zipFinal)) File.Delete(zipFinal);
                File.Move(parcial, zipFinal);
            }

            _estado[indice] = "instalando";
            _fracao[indice] = 0.60f;
            string erroExtracao = null;
            bool terminou = false;
            float progressoExtracao = 0f;
            Thread fio = new Thread(delegate ()
            {
                try
                {
                    ExtrairEConferir(pacote, zipFinal,
                        delegate (float f) { progressoExtracao = f; });
                }
                catch (Exception e)
                {
                    erroExtracao = e.Message;
                }
                terminou = true;
            });
            fio.IsBackground = true;
            fio.Start();
            while (!terminou)
            {
                _fracao[indice] = 0.60f + 0.40f * progressoExtracao;
                yield return null;
            }
            if (erroExtracao != null)
            {
                feito("Não consegui instalar " + pacote.Nome + ": " +
                      erroExtracao);
                yield break;
            }

            // Instalado e conferido: o zip sai para não ocupar o
            // dobro do espaço no aparelho.
            try { File.Delete(zipFinal); } catch { }
            feito(null);
        }

        /// <summary>Download retomável: continua do .part com Range;
        /// se o servidor ignorar o Range e mandar o arquivo inteiro,
        /// recomeça do zero em vez de colar duplicado.</summary>
        private IEnumerator Baixar(
            int indice, PacotesCatalogo.Pacote pacote, string parcial,
            Action<string> feito)
        {
            long jaTem = File.Exists(parcial)
                ? new FileInfo(parcial).Length : 0;
            if (jaTem > pacote.BytesZip)
            {
                File.Delete(parcial);
                jaTem = 0;
            }
            if (jaTem == pacote.BytesZip)
            {
                _fracao[indice] = 0.55f;
                feito(null);
                yield break;
            }

            string url = UrlBasePacotes.TrimEnd('/') + "/" +
                         pacote.ArquivoZip;
            var gravador = new GravadorDownload(parcial, jaTem > 0);
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.downloadHandler = gravador;
                req.disposeDownloadHandlerOnDispose = true;
                if (jaTem > 0)
                    req.SetRequestHeader("Range",
                        "bytes=" + jaTem + "-");
                req.SendWebRequest();
                bool reiniciarDoZero = false;
                while (!req.isDone)
                {
                    if (jaTem > 0 && req.responseCode == 200)
                    {
                        // Servidor ignorou o Range: aborta e a
                        // próxima tentativa baixa inteiro.
                        reiniciarDoZero = true;
                        req.Abort();
                        break;
                    }
                    long baixado = jaTem + gravador.BytesRecebidos;
                    _fracao[indice] = 0.55f * Mathf.Clamp01(
                        (float)baixado / pacote.BytesZip);
                    _detalhe = "Baixando " + pacote.Nome + ": " +
                        FormatarGB(Math.Min(baixado,
                            pacote.BytesZip)) + " de " +
                        FormatarGB(pacote.BytesZip) +
                        ". Não feche o jogo.";
                    yield return null;
                }
                gravador.Fechar();
                if (reiniciarDoZero)
                {
                    try { File.Delete(parcial); } catch { }
                    feito("O servidor não aceitou continuar o " +
                        "download de " + pacote.Nome +
                        "; recomeçando do zero.");
                    yield break;
                }
                if (req.responseCode == 416 &&
                    File.Exists(parcial) &&
                    new FileInfo(parcial).Length == pacote.BytesZip)
                {
                    feito(null);
                    yield break;
                }
                if (req.result != UnityWebRequest.Result.Success)
                {
                    feito("Sem conexão para baixar " + pacote.Nome +
                        " (" + req.error + ").");
                    yield break;
                }
            }
            _fracao[indice] = 0.55f;
            feito(null);
        }

        /// <summary>Grava o download direto no arquivo, em pedaços,
        /// sem segurar o pacote inteiro na memória do celular.</summary>
        private class GravadorDownload : DownloadHandlerScript
        {
            private FileStream _arquivo;
            public long BytesRecebidos { get; private set; }

            public GravadorDownload(string caminho, bool continuar)
            {
                _arquivo = new FileStream(caminho,
                    continuar ? FileMode.Append : FileMode.Create,
                    FileAccess.Write, FileShare.None, 1 << 16);
            }

            protected override bool ReceiveData(byte[] data,
                                                int dataLength)
            {
                if (_arquivo == null) return false;
                _arquivo.Write(data, 0, dataLength);
                BytesRecebidos += dataLength;
                return true;
            }

            public void Fechar()
            {
                if (_arquivo != null)
                {
                    _arquivo.Flush();
                    _arquivo.Dispose();
                    _arquivo = null;
                }
            }

            protected override void Dispose(bool disposing)
            {
                Fechar();
                base.Dispose(disposing);
            }
        }

        /// <summary>Extrai em pasta temporária, confere tamanho e
        /// SHA-256 de cada arquivo da lista de instalação e só
        /// então troca para o destino final e grava o marcador.
        /// Roda fora da thread principal.</summary>
        private void ExtrairEConferir(
            PacotesCatalogo.Pacote pacote, string zipCaminho,
            Action<float> progresso)
        {
            string temporaria = Path.Combine(RaizInstalacao,
                ".tmp-" + pacote.Slug);
            if (Directory.Exists(temporaria))
                Directory.Delete(temporaria, true);
            Directory.CreateDirectory(temporaria);
            try
            {
                using (FileStream fs = File.OpenRead(zipCaminho))
                using (ZipArchive zip = new ZipArchive(
                           fs, ZipArchiveMode.Read))
                {
                    long total = 0;
                    foreach (ZipArchiveEntry entrada in zip.Entries)
                        total += entrada.Length;
                    long feitoBytes = 0;
                    foreach (ZipArchiveEntry entrada in zip.Entries)
                    {
                        string destino = CaminhoSeguro(temporaria,
                            entrada.FullName);
                        if (destino == null)
                            throw new InvalidDataException(
                                "caminho inválido no pacote: " +
                                entrada.FullName);
                        if (entrada.FullName.EndsWith("/"))
                        {
                            Directory.CreateDirectory(destino);
                            continue;
                        }
                        Directory.CreateDirectory(
                            Path.GetDirectoryName(destino));
                        using (Stream origem = entrada.Open())
                        using (FileStream saida = File.Create(destino))
                            origem.CopyTo(saida, 1 << 16);
                        feitoBytes += entrada.Length;
                        if (total > 0)
                            progresso(0.7f * feitoBytes / total);
                    }
                }

                ListaInstalacao lista = LerLista(Path.Combine(
                    temporaria, "Pacotes", pacote.Slug,
                    "instalacao.json"));
                if (lista == null || lista.arquivos == null)
                    throw new InvalidDataException(
                        "lista de instalação ausente");
                long conferido = 0;
                foreach (ArquivoInstalacao arquivo in lista.arquivos)
                {
                    string caminho = CaminhoSeguro(temporaria,
                        arquivo.arquivo);
                    if (caminho == null || !File.Exists(caminho) ||
                        new FileInfo(caminho).Length != arquivo.bytes ||
                        Sha256Arquivo(caminho) != arquivo.sha256)
                        throw new InvalidDataException(
                            "arquivo não confere: " + arquivo.arquivo);
                    conferido += arquivo.bytes;
                    if (lista.bytes > 0)
                        progresso(0.7f + 0.3f * conferido /
                                  lista.bytes);
                }

                // Troca para o destino final: cidade inteira de uma
                // vez e fatia do detalhe compartilhado arquivo a
                // arquivo. O marcador é a última coisa gravada.
                string cidadeTmp = Path.Combine(temporaria, "Pacotes",
                    pacote.Slug);
                string cidadeFinal = Path.Combine(RaizInstalacao,
                    "Pacotes", pacote.Slug);
                Directory.CreateDirectory(
                    Path.GetDirectoryName(cidadeFinal));
                if (Directory.Exists(cidadeFinal))
                    Directory.Delete(cidadeFinal, true);
                Directory.Move(cidadeTmp, cidadeFinal);

                string baseTmp = Path.Combine(temporaria,
                    "BaseDetalhe");
                if (Directory.Exists(baseTmp))
                {
                    foreach (string arquivo in Directory.GetFiles(
                                 baseTmp, "*",
                                 SearchOption.AllDirectories))
                    {
                        string relativo = arquivo.Substring(
                            baseTmp.Length + 1);
                        string destino = Path.Combine(RaizInstalacao,
                            "BaseDetalhe", relativo);
                        Directory.CreateDirectory(
                            Path.GetDirectoryName(destino));
                        if (File.Exists(destino))
                            File.Delete(destino);
                        File.Move(arquivo, destino);
                    }
                }

                Marcador marcador = new Marcador
                {
                    slug = pacote.Slug,
                    sha256Zip = pacote.Sha256Zip,
                    bytesExtraido = pacote.BytesExtraido,
                    arquivos = pacote.Arquivos,
                };
                File.WriteAllText(Path.Combine(PastaMarcadores,
                    pacote.Slug + ".json"),
                    JsonUtility.ToJson(marcador, true));
                progresso(1f);
            }
            finally
            {
                try
                {
                    if (Directory.Exists(temporaria))
                        Directory.Delete(temporaria, true);
                }
                catch { }
            }
        }

        /// <summary>Conferência rápida das aberturas seguintes:
        /// marcador do catálogo atual + todos os arquivos da lista
        /// presentes com o tamanho certo. Hash completo é conferido
        /// na instalação; aqui não atrasamos a entrada no jogo.</summary>
        private bool ConferirInstalado(PacotesCatalogo.Pacote pacote)
        {
            try
            {
                string marcadorCaminho = Path.Combine(
                    PastaMarcadores, pacote.Slug + ".json");
                if (!File.Exists(marcadorCaminho)) return false;
                Marcador marcador = JsonUtility.FromJson<Marcador>(
                    File.ReadAllText(marcadorCaminho));
                if (marcador == null ||
                    marcador.sha256Zip != pacote.Sha256Zip ||
                    marcador.bytesExtraido != pacote.BytesExtraido)
                    return false;
                ListaInstalacao lista = LerLista(Path.Combine(
                    RaizInstalacao, "Pacotes", pacote.Slug,
                    "instalacao.json"));
                if (lista == null || lista.arquivos == null)
                    return false;
                foreach (ArquivoInstalacao arquivo in lista.arquivos)
                {
                    string caminho = CaminhoSeguro(RaizInstalacao,
                        arquivo.arquivo);
                    if (caminho == null || !File.Exists(caminho) ||
                        new FileInfo(caminho).Length != arquivo.bytes)
                        return false;
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static ListaInstalacao LerLista(string caminho)
        {
            if (!File.Exists(caminho)) return null;
            return JsonUtility.FromJson<ListaInstalacao>(
                File.ReadAllText(caminho));
        }

        private static string CaminhoSeguro(string raiz,
                                            string relativo)
        {
            if (string.IsNullOrEmpty(relativo)) return null;
            string limpo = relativo.Replace('\\', '/');
            if (limpo.StartsWith("/") || limpo.Contains("../") ||
                limpo.EndsWith("/..") || limpo == "..")
                return null;
            string raizCheia = Path.GetFullPath(raiz);
            string destino = Path.GetFullPath(
                Path.Combine(raizCheia, limpo));
            return destino.StartsWith(raizCheia +
                       Path.DirectorySeparatorChar)
                ? destino : null;
        }

        private static string Sha256Arquivo(string caminho)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream fs = File.OpenRead(caminho))
            {
                byte[] hash = sha.ComputeHash(fs);
                var texto = new System.Text.StringBuilder(
                    hash.Length * 2);
                foreach (byte b in hash)
                    texto.Append(b.ToString("x2",
                        CultureInfo.InvariantCulture));
                return texto.ToString();
            }
        }

        /// <summary>Tamanho da base instalada: arquivo do aplicativo
        /// quando o sistema deixa medir; senão, reserva conservadora.
        /// Os pacotes extraídos sozinhos já passam de 2 GB, então a
        /// meta nunca depende de chute.</summary>
        private static long BytesBaseInstalada()
        {
            try
            {
                FileInfo app = new FileInfo(Application.dataPath);
                if (app.Exists && app.Length > 0) return app.Length;
            }
            catch { }
            return 60000000L;
        }

        private string ConferirEspacoLivre()
        {
            long necessario = 100000000L; // margem de segurança
            for (int i = 0; i < PacotesCatalogo.Pacotes.Length; i++)
            {
                if (_estado[i] == "pronto") continue;
                PacotesCatalogo.Pacote pacote =
                    PacotesCatalogo.Pacotes[i];
                string parcial = Path.Combine(PastaDownloads,
                    pacote.ArquivoZip + ".part");
                long jaTem = File.Exists(parcial)
                    ? new FileInfo(parcial).Length : 0;
                necessario += Math.Max(0,
                    pacote.BytesZip - jaTem) + pacote.BytesExtraido;
            }
            long livre = EspacoLivreBytes();
            if (livre >= 0 && livre < necessario)
                return "Espaço livre insuficiente no aparelho: " +
                    "precisa de " + FormatarGB(necessario) +
                    " livres e há " + FormatarGB(livre) +
                    ". Libere espaço e o jogo continua sozinho.";
            return null;
        }

        private static long EspacoLivreBytes()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaObject stat = new AndroidJavaObject(
                           "android.os.StatFs",
                           Application.persistentDataPath))
                    return stat.Call<long>("getAvailableBytes");
            }
            catch
            {
                return -1;
            }
#else
            return -1;
#endif
        }

        public static string FormatarGB(long bytes)
        {
            return (bytes / 1000000000.0).ToString("0.000",
                CultureInfo.InvariantCulture).Replace('.', ',') +
                " GB";
        }

        // ---------- tela moderna de instalação (sem botões) ----------

        private void GarantirEstilos(float s)
        {
            if (_titulo != null &&
                Mathf.Abs(_escalaEstilo - s) < 0.02f) return;
            _escalaEstilo = s;
            _titulo = UiTheme.Label(s, 30, UiTheme.TextMain, true,
                TextAnchor.MiddleCenter, true);
            _sub = UiTheme.Label(s, 17, UiTheme.TextMuted, false,
                TextAnchor.MiddleCenter, true);
            _linha = UiTheme.Label(s, 18, UiTheme.TextMain);
            _pequeno = UiTheme.Label(s, 14, UiTheme.TextFaint, false,
                TextAnchor.MiddleCenter, true);
        }

        private void OnGUI()
        {
            if (!_mostrar) return;
            GUI.depth = -100;
            float s = Hud.UiScale;
            GarantirEstilos(s);
            Rect tela = new Rect(0f, 0f, Screen.width, Screen.height);
            UiTheme.DrawPill(tela,
                new Color(0.03f, 0.07f, 0.08f, 0.97f));

            float largura = Mathf.Min(760f * s, Screen.width * 0.92f);
            float altura = Mathf.Min(560f * s, Screen.height * 0.92f);
            Rect painel = new Rect((Screen.width - largura) / 2f,
                (Screen.height - altura) / 2f, largura, altura);
            UiTheme.DrawPanel(painel);
            UiTheme.DrawPill(new Rect(painel.x + 14f * s,
                painel.y + 16f * s, 6f * s, altura - 32f * s),
                UiTheme.Accent);

            float x = painel.x + 42f * s;
            float w = largura - 70f * s;
            float y = painel.y + 26f * s;
            GUI.Label(new Rect(x, y, w, 44f * s),
                "Vale Simulador: Os Caminhos até o Vale", _titulo);
            y += 46f * s;
            GUI.Label(new Rect(x, y, w, 30f * s),
                "V1.0.1 — preparando as 5 cidades do Vale", _sub);
            y += 44f * s;

            float geral = 0f;
            long pesoTotal = 0;
            for (int i = 0; i < PacotesCatalogo.Pacotes.Length; i++)
            {
                long peso = PacotesCatalogo.Pacotes[i].BytesZip +
                            PacotesCatalogo.Pacotes[i].BytesExtraido;
                geral += _fracao[i] * peso;
                pesoTotal += peso;
            }
            geral = pesoTotal > 0 ? geral / pesoTotal : 0f;
            UiTheme.DrawMeter(new Rect(x, y, w, 14f * s), geral,
                UiTheme.Accent);
            y += 24f * s;
            GUI.Label(new Rect(x, y, w, 28f * s),
                Mathf.RoundToInt(geral * 100f) + "%  •  " +
                FormatarGB(_bytesProntos) + " instalados de " +
                FormatarGB(PacotesCatalogo.TotalBytesExtraido),
                _sub);
            y += 42f * s;

            for (int i = 0; i < PacotesCatalogo.Pacotes.Length; i++)
            {
                PacotesCatalogo.Pacote pacote =
                    PacotesCatalogo.Pacotes[i];
                string estado = _estado[i] == "pronto" ? "pronto"
                    : _estado[i] == "baixando" ? "baixando"
                    : _estado[i] == "instalando" ? "instalando"
                    : _estado[i] == "conferindo" ? "conferindo"
                    : _estado[i] == "erro" ? "tentando de novo"
                    : "aguardando";
                GUI.Label(new Rect(x, y, w * 0.62f, 30f * s),
                    pacote.Nome + "  •  " +
                    FormatarGB(pacote.BytesExtraido), _linha);
                GUI.Label(new Rect(x + w * 0.62f, y, w * 0.38f,
                        30f * s),
                    estado + "  " +
                    Mathf.RoundToInt(_fracao[i] * 100f) + "%",
                    UiTheme.Label(s, 17,
                        _estado[i] == "pronto"
                            ? UiTheme.Accent : UiTheme.Amber,
                        true, TextAnchor.MiddleRight));
                y += 34f * s;
            }

            y += 10f * s;
            GUI.Label(new Rect(x, y, w, 56f * s), _mensagem, _sub);
            y += 58f * s;
            GUI.Label(new Rect(x, y, w, 56f * s), _detalhe, _pequeno);
            GUI.Label(new Rect(x, painel.y + altura - 40f * s, w,
                    26f * s),
                "Mapa © OpenStreetMap contributors (ODbL)  •  " +
                "emissora própria no dial 96,5", _pequeno);
        }
    }
}
