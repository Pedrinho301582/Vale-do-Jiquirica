#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace GemeoDigital.Editor
{
    /// <summary>
    /// Orcamento leve Android/iPhone do Vale Simulador: Os Caminhos
    /// ate o Vale (V1.0.1), base + pacotes por cidade rumo a no minimo 2 GB
    /// de detalhe real SEM encher (ordem do Joao, 25/12/2026).
    ///
    /// A biblioteca de assets da edicao de PC (50 GB inteiros) nao
    /// entra no celular. No mobile so entra o subconjunto medido do
    /// MANIFESTO-ASSETS-MOBILE.md, gerado por
    /// hidden_files/preparar_subset_android_1gb.py com os mesmos
    /// nomes que Materials.cs/AudioVale.cs/PhoneHud.cs ja carregam.
    ///
    /// Este script faz duas coisas, sem tocar no gameplay:
    ///  1. AssetPostprocessor: trava a importacao mobile de
    ///     Resources/Textures (diffuse ate 2048, normal/roughness
    ///     ate 1024, comprimido no Android/iPhone) e de
    ///     Resources/AudioVale (mono Vorbis; radio do dial 96,5 em
    ///     Streaming sem preload, ambientes Compressed In Memory).
    ///     Assim um asset novo grande nao entra escondido no build.
    ///  2. Auditoria de tamanho por categoria (menu e pre-build),
    ///     so com aviso no Console: nunca falha o build sozinha.
    ///
    /// Regra da loja: base instalada ate 0,5 GB, cada pacote ate
    /// 1,5 GB, base + pacotes ate 4 GB. A auditoria mede bytes de
    /// FONTE no projeto (antes da compressao do Unity no AAB/IPA):
    /// base sem Pacotes/ e cada pacote de cidade separado, com a
    /// meta de 2 GB instalada como referencia (nao como teto).
    /// </summary>
    public class OrcamentoMobile : AssetPostprocessor,
        IPreprocessBuildWithReport
    {
        // Tetos por categoria (bytes de fonte no projeto).
        private const long TetoTexturas = 80L * 1000 * 1000;
        private const long TetoAudio = 300L * 1000 * 1000;
        private const long TetoDados = 60L * 1000 * 1000;
        private const long TetoArte = 5L * 1000 * 1000;
        private const long TetoCodigo = 10L * 1000 * 1000;
        // Reserva estimada (nao medida) p/ engine + IL2CPP + nativo.
        private const long ReservaEngine = 150L * 1000 * 1000;
        private const long TetoBase = 500L * 1000 * 1000;
        private const long TetoPacote = 1500L * 1000 * 1000;
        private const long TetoTotal = 4000L * 1000 * 1000;
        private const long MetaTotal = 2000L * 1000 * 1000;

        public int callbackOrder { get { return 100; } }

        public void OnPreprocessBuild(BuildReport report)
        {
            Auditar(false);
        }

        [MenuItem("Vale Simulador/Auditar orcamento mobile (base + pacotes)")]
        public static void AuditarMenu()
        {
            Auditar(true);
        }

        private static long Somar(string pastaRelativa)
        {
            return Somar(pastaRelativa, null);
        }

        private static long Somar(string pastaRelativa, string excluir)
        {
            string pasta = Path.Combine(
                Directory.GetCurrentDirectory(), pastaRelativa);
            if (!Directory.Exists(pasta)) return 0;
            long total = 0;
            foreach (string arquivo in Directory.GetFiles(
                         pasta, "*", SearchOption.AllDirectories))
            {
                if (excluir != null &&
                    arquivo.Replace('\\', '/').Contains(excluir))
                    continue;
                total += new FileInfo(arquivo).Length;
            }
            return total;
        }

        private static void Linha(string nome, long bytes, long teto)
        {
            string texto = "[OrcamentoMobile] " + nome + ": " +
                (bytes / 1000000000.0).ToString("0.000") +
                " GB de teto " +
                (teto / 1000000000.0).ToString("0.000") + " GB";
            if (bytes > teto) Debug.LogWarning(texto + " - ACIMA DO TETO");
            else Debug.Log(texto);
        }

        public static void Auditar(bool menu)
        {
            long texturas = Somar("Assets/Resources/Textures");
            long audio = Somar("Assets/Resources/AudioVale");
            long dados = Somar("Assets/StreamingAssets", "/Pacotes/");
            long arte = Somar("Assets/Arte");
            long codigo = Somar("Assets/Scripts") +
                          Somar("Assets/Editor") +
                          Somar("Assets/Resources/Shaders") +
                          Somar("Assets/Scenes");
            long fonte = texturas + audio + dados + arte + codigo;
            long estimado = fonte + ReservaEngine;
            // Rota base + pacotes: o detalhe das cidades nao mora
            // mais no projeto; baixa na primeira abertura. O tamanho
            // conferido e o do catalogo (PacotesCatalogo).
            long pacotes = PacotesCatalogo.TotalBytesExtraido;
            foreach (PacotesCatalogo.Pacote pacote in
                     PacotesCatalogo.Pacotes)
                Linha("Pacote " + pacote.Nome,
                      pacote.BytesExtraido, TetoPacote);
            estimado += pacotes;

            Linha("Texturas", texturas, TetoTexturas);
            Linha("Audio (radio 96,5 + ambientes)", audio, TetoAudio);
            Linha("Dados StreamingAssets (OSM/relevo)", dados, TetoDados);
            Linha("Arte/icone", arte, TetoArte);
            Linha("Codigo/shaders/cenas", codigo, TetoCodigo);
            string resumo = "[OrcamentoMobile] Base fonte: " +
                (fonte / 1000000000.0).ToString("0.000") +
                " GB (teto base 0,500 GB instalada); pacotes: " +
                (pacotes / 1000000000.0).ToString("0.000") +
                " GB; total com reserva estimada de engine: " +
                (estimado / 1000000000.0).ToString("0.000") +
                " GB (meta minima 2 GB, teto loja 4 GB). " +
                "Tamanho real so a build na nuvem/aparelho confirma.";
            if (estimado > TetoTotal || fonte + ReservaEngine > TetoBase)
                Debug.LogWarning(resumo);
            else Debug.Log(resumo);
            if (estimado < MetaTotal)
                Debug.Log("[OrcamentoMobile] Ainda abaixo da meta " +
                    "de 2 GB: faltam " +
                    ((MetaTotal - estimado) / 1000000000.0)
                        .ToString("0.000") +
                    " GB de detalhe real carregavel.");
            if (menu)
            {
                EditorUtility.DisplayDialog("Vale Simulador",
                    resumo, "Entendi");
            }
        }

        // ---- Importacao mobile travada (so Resources do jogo) ----

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/Textures/"))
                return;
            TextureImporter importer = assetImporter as TextureImporter;
            if (importer == null) return;

            string nome = Path.GetFileNameWithoutExtension(assetPath);
            bool normal = nome.EndsWith("N");
            bool rough = nome.EndsWith("R");
            int teto = (normal || rough) ? 1024 : 2048;

            importer.textureType = normal
                ? TextureImporterType.NormalMap
                : TextureImporterType.Default;
            importer.sRGBTexture = !(normal || rough);
            importer.mipmapEnabled = true;
            if (importer.maxTextureSize > teto)
                importer.maxTextureSize = teto;

            foreach (string plataforma in new[] { "Android", "iPhone" })
            {
                TextureImporterPlatformSettings ajustes =
                    importer.GetPlatformTextureSettings(plataforma);
                ajustes.overridden = true;
                if (ajustes.maxTextureSize > teto)
                    ajustes.maxTextureSize = teto;
                ajustes.textureCompression =
                    TextureImporterCompression.Compressed;
                ajustes.compressionQuality = 50;
                importer.SetPlatformTextureSettings(ajustes);
            }
        }

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/AudioVale/"))
                return;
            AudioImporter importer = assetImporter as AudioImporter;
            if (importer == null) return;

            string nome = Path.GetFileNameWithoutExtension(assetPath);
            bool radio = nome.StartsWith("radio965_") &&
                         nome != "radio965_vinheta";

            importer.forceToMono = true;
            AudioImporterSampleSettings ajustes =
                importer.defaultSampleSettings;
            ajustes.loadType = radio
                ? AudioClipLoadType.Streaming
                : AudioClipLoadType.CompressedInMemory;
            ajustes.compressionFormat = AudioCompressionFormat.Vorbis;
            ajustes.quality = 0.7f;
            importer.defaultSampleSettings = ajustes;
            // Radio longa em streaming: nao pre-carrega na RAM.
            importer.preloadAudioData = !radio;
            importer.loadInBackground = radio;
        }
    }
}
#endif
