#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace GemeoDigital.Editor
{
    /// <summary>
    /// Menu "Vale Simulador > Configurar para as lojas".
    /// Ajusta os PlayerSettings para publicacao na Google Play e na
    /// App Store. Rodar uma vez no Unity 6 antes do primeiro build.
    ///
    /// ATENCAO - decisoes do Joao antes do primeiro envio:
    /// - Nome oficial completo (confirmado pelo Joao em 19/12/2026): "Vale Simulador: O Centenario Mutuipense"; productName curto: "Vale Simulador".
    /// - Bundle id (provisorio: com.joaopedro.valesimulator; lancamento gratuito por APK/link, sem loja paga).
    ///   Depois que o app e publicado, o bundle id NUNCA pode mudar.
    /// </summary>
    public static class ConfigurarLojas
    {
        private const string NomeProduto = "Vale Simulador";
        private const string Empresa = "Joao Pedro Oliveira Silva";
        private const string BundleId = "com.joaopedro.valesimulator";
        private const string Versao = "1.0.1"; // V1.0.1 do lancamento, escolhida pelo Joao
        private const int CodigoVersao = 10;

        [MenuItem("Vale Simulador/Configurar para as lojas")]
        public static void Configurar()
        {
            // Identidade do app (as duas lojas)
            PlayerSettings.companyName = Empresa;
            PlayerSettings.productName = NomeProduto;
            PlayerSettings.bundleVersion = Versao;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, BundleId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleId);

            // Visual v0.5 (mesma forca do PreBuildNuvem): color
            // space Linear, Android Vulkan+GLES3, Always Included
            // Shaders e nevoa linear garantida no build. Sem isto
            // o projeto sem ProjectSettings.asset caia nos defaults
            // do Unity (Gamma, ceu/nevoa removidos) e saia lavado.
            ConfiguracaoVisual.Aplicar();

            // Paisagem apenas (o HUD e os controles foram feitos assim)
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            // ---- Google Play ----
            PlayerSettings.Android.bundleVersionCode = CodigoVersao;
            // Moto G60 e aparelhos da mesma epoca: Android 7 (API 24) p/ cima
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            // Apps novos na Play miram Android 16 (API 36). Se o Unity/SDK
            // instalado ainda nao conhecer a API 36, instale o SDK pelo
            // Unity Hub e confira em Project Settings > Player > Android
            // > Target API Level antes do build final.
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;
            // Play exige 64 bits: IL2CPP + ARM64
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android,
                ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            // Formato exigido pela Play: AAB (Android App Bundle)
            EditorUserBuildSettings.buildAppBundle = true;

            // ---- App Store ----
            PlayerSettings.iOS.buildNumber = CodigoVersao.ToString();
            // iOS 13 cobre iPhones a partir do 6s/SE (2016) em diante
            PlayerSettings.iOS.targetOSVersionString = "13.0";
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS,
                ScriptingImplementation.IL2CPP);

            // ---- Icone realista (Assets/Arte/icone-1024.png) ----
            if (!ConfiguracaoVisual.AplicarIcone(true))
            {
                Debug.LogWarning("[Lojas] Icone nao encontrado em " +
                    "Assets/Arte/icone-1024.png - configure manualmente em " +
                    "Project Settings > Player > Icon.");
            }

            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("Vale Simulador",
                "PlayerSettings configurados para as lojas:\n\n" +
                "- Nome: " + NomeProduto + " (provisorio)\n" +
                "- Bundle id: " + BundleId + " (provisorio - nao muda " +
                "depois de publicar!)\n" +
                "- Versao: " + Versao + " (" + CodigoVersao + ")\n" +
                "- Android: IL2CPP + ARM64 + AAB, API alvo 36, minima 24\n" +
                "- Visual: Linear, Vulkan+GLES3, ceu/nevoa garantidos\n" +
                "- iOS: minimo 13.0, paisagem\n\n" +
                "Confira o Target API Level e salve a cena " +
                "Assets/Scenes/Main.unity antes do build.",
                "Entendi");
            Debug.Log("[Lojas] Configuracao aplicada: " + NomeProduto +
                " " + Versao + " (" + BundleId + ")");
        }
    }
}
#endif
