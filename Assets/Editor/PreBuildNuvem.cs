#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace GemeoDigital.Editor
{
    /// <summary>
    /// Aplica as configuracoes do jogo automaticamente antes de cada
    /// build (local ou na nuvem/GitHub Actions), sem precisar clicar
    /// em menu nenhum. E o que torna o build headless confiavel:
    /// identidade, orientacao, Android IL2CPP + ARM64, APIs e icone.
    ///
    /// ATENCAO - decisoes do Joao antes do primeiro envio a loja:
    /// - Nome definitivo do app (definido pelo Joao em 19/12/2026): "Vale Simulator".
    /// - Bundle id (provisorio: com.joaopedro.valesimulator; lancamento gratuito por APK/link, sem loja paga).
    ///   Depois que o app e publicado, o bundle id NUNCA pode mudar.
    /// </summary>
    public class PreBuildNuvem : IPreprocessBuildWithReport
    {
        private const string NomeProduto = "Vale Simulator";
        private const string Empresa = "Joao Pedro Oliveira Silva";
        private const string BundleId = "com.joaopedro.valesimulator";
        private const string Versao = "0.4.0";
        private const int CodigoVersao = 4;
        private const string CenaPrincipal = "Assets/Scenes/Main.unity";

        public int callbackOrder { get { return 0; } }

        public void OnPreprocessBuild(BuildReport report)
        {
            // Garante a cena principal na lista do build (o Bootstrap
            // cria o mundo inteiro em runtime a partir dela).
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(CenaPrincipal, true)
            };

            PlayerSettings.companyName = Empresa;
            PlayerSettings.productName = NomeProduto;
            PlayerSettings.bundleVersion = Versao;

            // Paisagem apenas (HUD e controles foram feitos assim)
            PlayerSettings.defaultInterfaceOrientation =
                UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            if (report.summary.platform == BuildTarget.Android)
            {
                PlayerSettings.SetApplicationIdentifier(
                    NamedBuildTarget.Android, BundleId);
                PlayerSettings.Android.bundleVersionCode = CodigoVersao;
                // Android 7 (API 24) para cima: cobre o Moto G60 e
                // aparelhos da mesma epoca.
                PlayerSettings.Android.minSdkVersion =
                    AndroidSdkVersions.AndroidApiLevel24;
                // Apps novos na Play miram Android 16 (API 36).
                PlayerSettings.Android.targetSdkVersion =
                    (AndroidSdkVersions)36;
                // 64 bits obrigatorio na Play: IL2CPP + ARM64
                PlayerSettings.SetScriptingBackend(
                    NamedBuildTarget.Android,
                    ScriptingImplementation.IL2CPP);
                PlayerSettings.Android.targetArchitectures =
                    AndroidArchitecture.ARM64;
            }
            else if (report.summary.platform == BuildTarget.WebGL)
            {
                // WebGL: nada de especial alem da identidade acima.
                // O template padrao do Unity ja gera o index.html.
            }

            // Icone (Assets/Arte/icone-1024.png), se existir
            Texture2D icone = AssetDatabase.LoadAssetAtPath<Texture2D>(
                "Assets/Arte/icone-1024.png");
            if (icone != null)
            {
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown,
                    new[] { icone }, IconKind.Application);
                PlayerSettings.SetIcons(NamedBuildTarget.Android,
                    new[] { icone }, IconKind.Application);
            }

            Debug.Log("[BuildNuvem] Configuracoes aplicadas para " +
                      report.summary.platform + " (versao " + Versao + ").");
        }
    }
}
#endif
