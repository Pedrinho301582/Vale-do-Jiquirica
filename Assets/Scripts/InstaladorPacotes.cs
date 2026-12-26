using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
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

            protected override void CompleteContent()
            {
                Fechar();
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
                {
                    // Leitor ZIP próprio (métodos stored e deflate):
                    // o perfil do player Android não traz
                    // a biblioteca de compressão do .NET (Build 15).
                    List<LeitorZip.Entrada> entradas =
                        LeitorZip.LerDiretorioCentral(fs);
                    long total = 0;
                    foreach (LeitorZip.Entrada entrada in entradas)
                        total += entrada.BytesOriginal;
                    long feitoBytes = 0;
                    foreach (LeitorZip.Entrada entrada in entradas)
                    {
                        string destino = CaminhoSeguro(temporaria,
                            entrada.Nome);
                        if (destino == null)
                            throw new InvalidDataException(
                                "caminho inválido no pacote: " +
                                entrada.Nome);
                        if (entrada.Nome.EndsWith("/"))
                        {
                            Directory.CreateDirectory(destino);
                            continue;
                        }
                        Directory.CreateDirectory(
                            Path.GetDirectoryName(destino));
                        long antes = feitoBytes;
                        using (FileStream saida = File.Create(destino))
                            LeitorZip.Extrair(fs, entrada, saida,
                                delegate (long gravados)
                                {
                                    if (total > 0)
                                        progresso(0.7f *
                                            (antes + gravados) /
                                            total);
                                });
                        feitoBytes += entrada.BytesOriginal;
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

        /// <summary>
        /// Leitor ZIP mínimo próprio, só com o que os pacotes das
        /// cidades usam: diretório central, método 0 (stored) e
        /// método 8 (deflate, RFC 1951 decodificado aqui mesmo).
        /// Existe porque o perfil do player Android da Unity 6 não
        /// traz a biblioteca de compressão do .NET (Build 15
        /// falhou com CS0246). Streaming em pedaços de 64 KB, janela
        /// de 32 KB do inflate, sem código unsafe e sem reflection:
        /// compatível com .NET Standard 2.1 / IL2CPP. Cada entrada
        /// sai conferida em tamanho e CRC-32; o SHA-256 de cada
        /// arquivo continua conferido depois, em ExtrairEConferir.
        /// Público para o teste local fora do projeto exercitar o
        /// mesmo código que vai no jogo.
        /// </summary>
        public static class LeitorZip
        {
            public class Entrada
            {
                public string Nome;
                public int Metodo;
                public long BytesComprimido;
                public long BytesOriginal;
                public uint Crc32;
                public long DeslocamentoDados;
            }

            private static readonly uint[] TabelaCrc = CriarTabelaCrc();

            private static uint[] CriarTabelaCrc()
            {
                uint[] tabela = new uint[256];
                for (uint i = 0; i < 256; i++)
                {
                    uint c = i;
                    for (int k = 0; k < 8; k++)
                        c = (c & 1) != 0
                            ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                    tabela[i] = c;
                }
                return tabela;
            }

            private static int U16(byte[] b, int i)
            {
                return b[i] | (b[i + 1] << 8);
            }

            private static uint U32(byte[] b, int i)
            {
                return (uint)(b[i] | (b[i + 1] << 8) |
                              (b[i + 2] << 16) | (b[i + 3] << 24));
            }

            private static void LerExato(FileStream fs, byte[] destino,
                                         int quantidade)
            {
                int lidos = 0;
                while (lidos < quantidade)
                {
                    int n = fs.Read(destino, lidos,
                                    quantidade - lidos);
                    if (n <= 0)
                        throw new InvalidDataException(
                            "pacote truncado");
                    lidos += n;
                }
            }

            public static List<Entrada> LerDiretorioCentral(
                FileStream fs)
            {
                if (fs.Length < 22)
                    throw new InvalidDataException(
                        "pacote pequeno demais para ser ZIP");
                int cauda = (int)Math.Min(fs.Length, 22 + 65535);
                byte[] fim = new byte[cauda];
                fs.Seek(fs.Length - cauda, SeekOrigin.Begin);
                LerExato(fs, fim, cauda);
                int eocd = -1;
                for (int i = cauda - 22; i >= 0; i--)
                {
                    if (U32(fim, i) == 0x06054b50u &&
                        i + 22 + U16(fim, i + 20) == cauda)
                    {
                        eocd = i;
                        break;
                    }
                }
                if (eocd < 0)
                    throw new InvalidDataException(
                        "fim do diretório central não encontrado");
                if (U16(fim, eocd + 4) != 0 ||
                    U16(fim, eocd + 6) != 0 ||
                    U16(fim, eocd + 8) != U16(fim, eocd + 10))
                    throw new InvalidDataException(
                        "ZIP de vários discos não suportado");
                int totalEntradas = U16(fim, eocd + 10);
                long tamanhoCentral = U32(fim, eocd + 12);
                long inicioCentral = U32(fim, eocd + 16);
                if (totalEntradas == 0xFFFF ||
                    tamanhoCentral == 0xFFFFFFFFL ||
                    inicioCentral == 0xFFFFFFFFL)
                    throw new InvalidDataException(
                        "ZIP64 não suportado neste leitor");
                long posicaoEocd = fs.Length - cauda + eocd;
                if (inicioCentral + tamanhoCentral > posicaoEocd)
                    throw new InvalidDataException(
                        "diretório central fora do pacote");

                List<Entrada> entradas = new List<Entrada>();
                byte[] cabecalho = new byte[46];
                fs.Seek(inicioCentral, SeekOrigin.Begin);
                for (int i = 0; i < totalEntradas; i++)
                {
                    LerExato(fs, cabecalho, 46);
                    if (U32(cabecalho, 0) != 0x02014b50u)
                        throw new InvalidDataException(
                            "cabeçalho central inválido");
                    int bandeiras = U16(cabecalho, 8);
                    int metodo = U16(cabecalho, 10);
                    uint crc = U32(cabecalho, 16);
                    long comprimido = U32(cabecalho, 20);
                    long original = U32(cabecalho, 24);
                    int nomeLen = U16(cabecalho, 28);
                    int extraLen = U16(cabecalho, 30);
                    int comentarioLen = U16(cabecalho, 32);
                    long local = U32(cabecalho, 42);
                    if ((bandeiras & 1) != 0)
                        throw new InvalidDataException(
                            "entrada criptografada não suportada");
                    if (metodo != 0 && metodo != 8)
                        throw new InvalidDataException(
                            "método ZIP não suportado: " + metodo);
                    if (comprimido == 0xFFFFFFFFL ||
                        original == 0xFFFFFFFFL ||
                        local == 0xFFFFFFFFL)
                        throw new InvalidDataException(
                            "ZIP64 não suportado neste leitor");
                    byte[] nomeBytes = new byte[nomeLen];
                    LerExato(fs, nomeBytes, nomeLen);
                    string nome = Encoding.UTF8.GetString(nomeBytes);
                    if (string.IsNullOrEmpty(nome))
                        throw new InvalidDataException(
                            "entrada sem nome no pacote");
                    long depoisCentral = fs.Position +
                        extraLen + comentarioLen;
                    if (depoisCentral >
                        inicioCentral + tamanhoCentral)
                        throw new InvalidDataException(
                            "diretório central truncado");

                    // Cabeçalho local: o deslocamento dos dados
                    // depende dos tamanhos de nome/extra dele, que
                    // podem diferir dos do diretório central.
                    long retorno = depoisCentral;
                    fs.Seek(local, SeekOrigin.Begin);
                    byte[] cabLocal = new byte[30];
                    LerExato(fs, cabLocal, 30);
                    if (U32(cabLocal, 0) != 0x04034b50u)
                        throw new InvalidDataException(
                            "cabeçalho local inválido: " + nome);
                    long dados = local + 30 +
                        U16(cabLocal, 26) + U16(cabLocal, 28);
                    if (dados + comprimido > fs.Length)
                        throw new InvalidDataException(
                            "dados fora do pacote: " + nome);
                    entradas.Add(new Entrada
                    {
                        Nome = nome,
                        Metodo = metodo,
                        BytesComprimido = comprimido,
                        BytesOriginal = original,
                        Crc32 = crc,
                        DeslocamentoDados = dados,
                    });
                    fs.Seek(retorno, SeekOrigin.Begin);
                }
                return entradas;
            }

            /// <summary>Extrai uma entrada em streaming para o
            /// destino, conferindo tamanho e CRC-32 no fim.
            /// progresso recebe os bytes já gravados desta
            /// entrada.</summary>
            public static void Extrair(FileStream fs, Entrada entrada,
                                       Stream destino,
                                       Action<long> progresso)
            {
                uint crc = 0xFFFFFFFFu;
                long gravados = 0;
                Action<byte[], int, int> gravar =
                    delegate (byte[] dados, int inicio, int quantos)
                    {
                        destino.Write(dados, inicio, quantos);
                        for (int i = inicio; i < inicio + quantos; i++)
                            crc = TabelaCrc[(crc ^ dados[i]) & 0xFF] ^
                                  (crc >> 8);
                        gravados += quantos;
                        if (progresso != null) progresso(gravados);
                    };

                fs.Seek(entrada.DeslocamentoDados, SeekOrigin.Begin);
                long restante = entrada.BytesComprimido;
                if (entrada.Metodo == 0)
                {
                    byte[] pedaco = new byte[1 << 16];
                    while (restante > 0)
                    {
                        int pedir = (int)Math.Min(pedaco.Length,
                                                  restante);
                        int n = fs.Read(pedaco, 0, pedir);
                        if (n <= 0)
                            throw new InvalidDataException(
                                "pacote truncado em " + entrada.Nome);
                        gravar(pedaco, 0, n);
                        restante -= n;
                    }
                }
                else
                {
                    byte[] entradaBuffer = new byte[1 << 16];
                    int bufferPos = 0, bufferLen = 0;
                    Func<int> proximoByte = delegate ()
                    {
                        if (bufferPos >= bufferLen)
                        {
                            if (restante <= 0) return -1;
                            int pedir = (int)Math.Min(
                                entradaBuffer.Length, restante);
                            bufferLen = fs.Read(entradaBuffer, 0,
                                                pedir);
                            if (bufferLen <= 0) return -1;
                            restante -= bufferLen;
                            bufferPos = 0;
                        }
                        return entradaBuffer[bufferPos++];
                    };
                    new Inflater(proximoByte, gravar).Executar();
                }

                if (gravados != entrada.BytesOriginal)
                    throw new InvalidDataException(
                        "tamanho extraído não confere: " +
                        entrada.Nome);
                if ((crc ^ 0xFFFFFFFFu) != entrada.Crc32)
                    throw new InvalidDataException(
                        "CRC não confere: " + entrada.Nome);
            }

            /// <summary>Decodificador DEFLATE (RFC 1951) próprio:
            /// blocos stored, fixos e dinâmicos, códigos de
            /// Huffman canônicos e janela de 32 KB.</summary>
            private class Inflater
            {
                private static readonly int[] ComprimentoBase =
                {
                    3, 4, 5, 6, 7, 8, 9, 10, 11, 13, 15, 17, 19,
                    23, 27, 31, 35, 43, 51, 59, 67, 83, 99, 115,
                    131, 163, 195, 227, 258
                };
                private static readonly int[] ComprimentoExtra =
                {
                    0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2,
                    3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 0
                };
                private static readonly int[] DistanciaBase =
                {
                    1, 2, 3, 4, 5, 7, 9, 13, 17, 25, 33, 49, 65,
                    97, 129, 193, 257, 385, 513, 769, 1025, 1537,
                    2049, 3073, 4097, 6145, 8193, 12289, 16385,
                    24577
                };
                private static readonly int[] DistanciaExtra =
                {
                    0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6,
                    7, 7, 8, 8, 9, 9, 10, 10, 11, 11, 12, 12, 13, 13
                };

                private readonly LeitorBits _bits;
                private readonly Action<byte[], int, int> _gravar;
                private readonly byte[] _janela = new byte[32768];
                private readonly byte[] _saida = new byte[1 << 16];
                private int _posJanela;
                private int _usadosSaida;
                private long _totalEmitido;

                public Inflater(Func<int> proximoByte,
                                Action<byte[], int, int> gravar)
                {
                    _bits = new LeitorBits(proximoByte);
                    _gravar = gravar;
                }

                public void Executar()
                {
                    bool ultimo;
                    do
                    {
                        ultimo = _bits.Ler(1) == 1;
                        int tipo = _bits.Ler(2);
                        if (tipo == 0) BlocoArmazenado();
                        else if (tipo == 1)
                        {
                            Huffman literal, distancia;
                            TabelasFixas(out literal, out distancia);
                            BlocoComprimido(literal, distancia);
                        }
                        else if (tipo == 2)
                        {
                            Huffman literal, distancia;
                            TabelasDinamicas(out literal,
                                             out distancia);
                            BlocoComprimido(literal, distancia);
                        }
                        else
                            throw new InvalidDataException(
                                "tipo de bloco deflate inválido");
                    } while (!ultimo);
                    DescarregarSaida();
                }

                private void BlocoArmazenado()
                {
                    _bits.AlinharByte();
                    int comprimento = _bits.Ler(8) |
                                      (_bits.Ler(8) << 8);
                    int inverso = _bits.Ler(8) |
                                  (_bits.Ler(8) << 8);
                    if (comprimento != (~inverso & 0xFFFF))
                        throw new InvalidDataException(
                            "bloco stored deflate inválido");
                    for (int i = 0; i < comprimento; i++)
                        Emitir((byte)_bits.Ler(8));
                }

                private void BlocoComprimido(Huffman literal,
                                             Huffman distancia)
                {
                    while (true)
                    {
                        int simbolo = literal.Decodificar(_bits);
                        if (simbolo < 256)
                        {
                            Emitir((byte)simbolo);
                        }
                        else if (simbolo == 256)
                        {
                            return;
                        }
                        else
                        {
                            int indice = simbolo - 257;
                            if (indice >= ComprimentoBase.Length)
                                throw new InvalidDataException(
                                    "comprimento deflate inválido");
                            int comprimento =
                                ComprimentoBase[indice] +
                                _bits.Ler(ComprimentoExtra[indice]);
                            int simboloDist =
                                distancia.Decodificar(_bits);
                            if (simboloDist >= DistanciaBase.Length)
                                throw new InvalidDataException(
                                    "distância deflate inválida");
                            int dist = DistanciaBase[simboloDist] +
                                _bits.Ler(DistanciaExtra[simboloDist]);
                            if (dist > _totalEmitido)
                                throw new InvalidDataException(
                                    "distância deflate antes do " +
                                    "início dos dados");
                            for (int i = 0; i < comprimento; i++)
                                Emitir(_janela[(_posJanela - dist) &
                                               32767]);
                        }
                    }
                }

                private static void TabelasFixas(out Huffman literal,
                                                 out Huffman distancia)
                {
                    int[] comprimentosLiteral = new int[288];
                    for (int i = 0; i < 144; i++)
                        comprimentosLiteral[i] = 8;
                    for (int i = 144; i < 256; i++)
                        comprimentosLiteral[i] = 9;
                    for (int i = 256; i < 280; i++)
                        comprimentosLiteral[i] = 7;
                    for (int i = 280; i < 288; i++)
                        comprimentosLiteral[i] = 8;
                    int[] comprimentosDistancia = new int[30];
                    for (int i = 0; i < 30; i++)
                        comprimentosDistancia[i] = 5;
                    literal = new Huffman(comprimentosLiteral);
                    distancia = new Huffman(comprimentosDistancia);
                }

                private void TabelasDinamicas(out Huffman literal,
                                              out Huffman distancia)
                {
                    int hlit = _bits.Ler(5) + 257;
                    int hdist = _bits.Ler(5) + 1;
                    int hclen = _bits.Ler(4) + 4;
                    int[] ordem =
                    {
                        16, 17, 18, 0, 8, 7, 9, 6, 10, 5, 11, 4,
                        12, 3, 13, 2, 14, 1, 15
                    };
                    int[] comprimentosCodigo = new int[19];
                    for (int i = 0; i < hclen; i++)
                        comprimentosCodigo[ordem[i]] = _bits.Ler(3);
                    Huffman codigo = new Huffman(comprimentosCodigo);

                    int total = hlit + hdist;
                    int[] comprimentos = new int[total];
                    int pos = 0;
                    while (pos < total)
                    {
                        int simbolo = codigo.Decodificar(_bits);
                        if (simbolo < 16)
                        {
                            comprimentos[pos++] = simbolo;
                        }
                        else if (simbolo == 16)
                        {
                            if (pos == 0)
                                throw new InvalidDataException(
                                    "repetição deflate sem anterior");
                            int repetir = 3 + _bits.Ler(2);
                            if (pos + repetir > total)
                                throw new InvalidDataException(
                                    "comprimentos deflate a mais");
                            int anterior = comprimentos[pos - 1];
                            while (repetir-- > 0)
                                comprimentos[pos++] = anterior;
                        }
                        else if (simbolo == 17)
                        {
                            int repetir = 3 + _bits.Ler(3);
                            if (pos + repetir > total)
                                throw new InvalidDataException(
                                    "comprimentos deflate a mais");
                            pos += repetir;
                        }
                        else if (simbolo == 18)
                        {
                            int repetir = 11 + _bits.Ler(7);
                            if (pos + repetir > total)
                                throw new InvalidDataException(
                                    "comprimentos deflate a mais");
                            pos += repetir;
                        }
                        else
                            throw new InvalidDataException(
                                "símbolo de comprimento inválido");
                    }
                    if (comprimentos[256] == 0)
                        throw new InvalidDataException(
                            "bloco deflate sem código de fim");
                    int[] comprimentosLiteral = new int[hlit];
                    int[] comprimentosDistancia = new int[hdist];
                    Array.Copy(comprimentos, 0,
                               comprimentosLiteral, 0, hlit);
                    Array.Copy(comprimentos, hlit,
                               comprimentosDistancia, 0, hdist);
                    literal = new Huffman(comprimentosLiteral);
                    distancia = new Huffman(comprimentosDistancia);
                }

                private void Emitir(byte b)
                {
                    _janela[_posJanela] = b;
                    _posJanela = (_posJanela + 1) & 32767;
                    _saida[_usadosSaida++] = b;
                    _totalEmitido++;
                    if (_usadosSaida == _saida.Length)
                        DescarregarSaida();
                }

                private void DescarregarSaida()
                {
                    if (_usadosSaida == 0) return;
                    _gravar(_saida, 0, _usadosSaida);
                    _usadosSaida = 0;
                }

                /// <summary>Bits do deflate, do menos significativo
                /// para o mais, byte a byte.</summary>
                private class LeitorBits
                {
                    private readonly Func<int> _proximoByte;
                    private int _acumulador;
                    private int _quantosBits;

                    public LeitorBits(Func<int> proximoByte)
                    {
                        _proximoByte = proximoByte;
                    }

                    public int Ler(int quantidade)
                    {
                        if (quantidade == 0) return 0;
                        while (_quantosBits < quantidade)
                        {
                            int b = _proximoByte();
                            if (b < 0)
                                throw new InvalidDataException(
                                    "dados deflate truncados");
                            _acumulador |= b << _quantosBits;
                            _quantosBits += 8;
                        }
                        int valor = _acumulador &
                            ((1 << quantidade) - 1);
                        _acumulador >>= quantidade;
                        _quantosBits -= quantidade;
                        return valor;
                    }

                    public void AlinharByte()
                    {
                        int descartar = _quantosBits % 8;
                        if (descartar > 0) Ler(descartar);
                    }
                }

                /// <summary>Código de Huffman canônico decodificado
                /// bit a bit a partir dos comprimentos (algoritmo
                /// clássico de contagem por comprimento).</summary>
                private class Huffman
                {
                    private readonly int[] _contagem = new int[16];
                    private readonly int[] _simbolos;

                    public Huffman(int[] comprimentos)
                    {
                        foreach (int comprimento in comprimentos)
                        {
                            if (comprimento < 0 || comprimento > 15)
                                throw new InvalidDataException(
                                    "comprimento de código inválido");
                            _contagem[comprimento]++;
                        }
                        if (_contagem[0] == comprimentos.Length)
                        {
                            _simbolos = new int[0];
                            return;
                        }
                        int restantes = 1;
                        for (int len = 1; len <= 15; len++)
                        {
                            restantes <<= 1;
                            restantes -= _contagem[len];
                            if (restantes < 0)
                                throw new InvalidDataException(
                                    "código de Huffman " +
                                    "sobrecarregado");
                        }
                        int[] deslocamentos = new int[16];
                        deslocamentos[1] = 0;
                        for (int len = 1; len < 15; len++)
                            deslocamentos[len + 1] =
                                deslocamentos[len] + _contagem[len];
                        _simbolos = new int[comprimentos.Length -
                                            _contagem[0]];
                        for (int simbolo = 0;
                             simbolo < comprimentos.Length; simbolo++)
                        {
                            int comprimento = comprimentos[simbolo];
                            if (comprimento != 0)
                                _simbolos[deslocamentos[comprimento]++] =
                                    simbolo;
                        }
                    }

                    public int Decodificar(LeitorBits bits)
                    {
                        int codigo = 0;
                        int primeiro = 0;
                        int indice = 0;
                        for (int len = 1; len <= 15; len++)
                        {
                            codigo |= bits.Ler(1);
                            int quantos = _contagem[len];
                            if (codigo - primeiro < quantos)
                                return _simbolos[indice +
                                                  (codigo - primeiro)];
                            indice += quantos;
                            primeiro = (primeiro + quantos) << 1;
                            codigo <<= 1;
                        }
                        throw new InvalidDataException(
                            "código de Huffman inválido");
                    }
                }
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
