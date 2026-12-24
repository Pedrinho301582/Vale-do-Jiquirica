#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace GemeoDigital.Editor
{
    /// <summary>
    /// Configuracao visual forcada em codigo (v0.5) — a correcao da
    /// causa raiz do visual "horrivel" da v0.4.
    ///
    /// O repositorio NAO tem ProjectSettings/ProjectSettings.asset
    /// nem GraphicsSettings.asset (so EditorBuildSettings +
    /// ProjectVersion). Sem eles, o build na nuvem (Unity Build
    /// Automation) abria o projeto com os defaults do Unity:
    ///  - color space Gamma: cores lavadas, sem o contraste da
    ///    previa web (sRGB/ACES);
    ///  - Skybox/Procedural fora do build (stripping: nenhuma cena
    ///    ou material o referencia), Shader.Find retornava null e
    ///    o ceu virava cor chapada;
    ///  - variante FOG_LINEAR removida pelo stripping automatico
    ///    (a cena Main.unity nao tem nevoa ligada), entao a nevoa
    ///    de horizonte simplesmente nao existia no APK.
    ///
    /// Como nao ha editor local para gerar esses .asset (o Joao so
    /// tem o celular), tudo e forcado aqui, em tres momentos:
    ///  1. [InitializeOnLoad]: assim que o editor da nuvem abre o
    ///     projeto, antes de importar/buildar;
    ///  2. IPreprocessBuildWithReport (callbackOrder bem cedo);
    ///  3. menu "Vale Simulador > Configurar para as lojas".
    /// Idempotente: so escreve o que estiver diferente.
    /// </summary>
    internal static class ConfiguracaoVisual
    {
        // Shaders que precisam existir no build mesmo sem nenhuma
        // cena/material referenciando (o mundo inteiro nasce em
        // runtime pelo Bootstrap). Os proprios ja estao em
        // Resources, mas entram na lista tambem por seguranca.
        private static readonly string[] ShadersEmbutidos =
        {
            "Skybox/Procedural",
            "Standard",
            "Sprites/Default",
        };

        private static readonly string[] ShadersProprios =
        {
            "Assets/Resources/Shaders/VertexColorPBR.shader",
            "Assets/Resources/Shaders/VertexColorLit.shader",
            "Assets/Resources/Shaders/SkyGradient.shader",
            "Assets/Resources/Shaders/CloudBillboard.shader",
            "Assets/Resources/Shaders/FoliageCutout.shader",
            "Assets/Resources/Shaders/CarGlass.shader",
        };

        public static void Aplicar()
        {
            // 1) Color space Linear: sem isso o PBR, as texturas
            //    sRGB e o grade ACES dos shaders nao fazem sentido.
            if (PlayerSettings.colorSpace != ColorSpace.Linear)
            {
                PlayerSettings.colorSpace = ColorSpace.Linear;
                Debug.Log("[BuildNuvem] Color space forcado: Linear.");
            }

            // 2) Android: Vulkan primeiro (Adreno 618 do Moto G60
            //    roda bem e com menos overhead de driver), GLES3 de
            //    reserva para aparelho sem Vulkan. E a mesma ordem
            //    do "Auto Graphics API" do Unity 6, so que explicita
            //    para o build na nuvem nao depender de default.
            try
            {
                PlayerSettings.SetUseDefaultGraphicsAPIs(
                    BuildTarget.Android, false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,
                    new[]
                    {
                        GraphicsDeviceType.Vulkan,
                        GraphicsDeviceType.OpenGLES3,
                    });
                // Ritmo de quadros estavel a 30 fps no Android.
                PlayerSettings.Android.optimizedFramePacing = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[BuildNuvem] APIs graficas Android " +
                    "nao aplicadas: " + e.Message);
            }

            // 3) GraphicsSettings: Always Included Shaders + nevoa.
            AplicarGraphicsSettings();
        }

        private static void AplicarGraphicsSettings()
        {
            UnityEngine.Object[] assets =
                AssetDatabase.LoadAllAssetsAtPath(
                    "ProjectSettings/GraphicsSettings.asset");
            if (assets == null || assets.Length == 0 || assets[0] == null)
            {
                Debug.LogWarning("[BuildNuvem] GraphicsSettings.asset " +
                    "nao encontrado; Always Included Shaders e nevoa " +
                    "nao forcados (o ceu proprio em Resources e o " +
                    "fallback).");
                return;
            }

            var so = new SerializedObject(assets[0]);
            bool mudou = false;

            SerializedProperty sempre =
                so.FindProperty("m_AlwaysIncludedShaders");
            if (sempre != null && sempre.isArray)
            {
                var existentes = new HashSet<string>();
                for (int i = 0; i < sempre.arraySize; i++)
                {
                    UnityEngine.Object atual =
                        sempre.GetArrayElementAtIndex(i)
                              .objectReferenceValue;
                    if (atual != null) existentes.Add(atual.name);
                }

                var candidatos = new List<Shader>();
                foreach (string nome in ShadersEmbutidos)
                {
                    Shader shader = Shader.Find(nome);
                    if (shader != null) candidatos.Add(shader);
                }
                foreach (string caminho in ShadersProprios)
                {
                    Shader shader =
                        AssetDatabase.LoadAssetAtPath<Shader>(caminho);
                    if (shader != null) candidatos.Add(shader);
                    else
                        Debug.LogWarning("[BuildNuvem] Shader nao " +
                            "achado em " + caminho);
                }

                foreach (Shader shader in candidatos)
                {
                    if (existentes.Contains(shader.name)) continue;
                    sempre.InsertArrayElementAtIndex(sempre.arraySize);
                    sempre.GetArrayElementAtIndex(sempre.arraySize - 1)
                          .objectReferenceValue = shader;
                    existentes.Add(shader.name);
                    mudou = true;
                    Debug.Log("[BuildNuvem] Always Included Shader: " +
                              shader.name);
                }
            }

            // Nevoa: stripping Manual mantendo SO a linear (a que o
            // Bootstrap usa). No automatico, como a cena nao tem
            // nevoa ligada, a variante FOG_LINEAR era removida e a
            // nevoa nao aparecia no aparelho.
            // m_FogStripping: 0=Automatico, 1=Manual, 2=Remover tudo.
            mudou |= ForcarInteiro(so, "m_FogStripping", 1);
            mudou |= ForcarBool(so, "m_FogKeepLinear", true);
            mudou |= ForcarBool(so, "m_FogKeepExp", false);
            mudou |= ForcarBool(so, "m_FogKeepExp2", false);

            if (mudou)
            {
                so.ApplyModifiedProperties();
                AssetDatabase.SaveAssets();
                Debug.Log("[BuildNuvem] GraphicsSettings atualizado " +
                          "(shaders sempre incluidos + nevoa linear).");
            }
        }

        private static bool ForcarInteiro(SerializedObject so,
                                          string nome, int valor)
        {
            SerializedProperty prop = so.FindProperty(nome);
            if (prop == null || prop.intValue == valor) return false;
            prop.intValue = valor;
            return true;
        }

        private static bool ForcarBool(SerializedObject so,
                                       string nome, bool valor)
        {
            SerializedProperty prop = so.FindProperty(nome);
            if (prop == null || prop.boolValue == valor) return false;
            prop.boolValue = valor;
            return true;
        }

        /// <summary>Aplica o icone realista novo
        /// (Assets/Arte/icone-1024.png, arte propria, sem Street
        /// View). Retorna false se o arquivo nao existir.</summary>
        public static bool AplicarIcone(bool incluirIos)
        {
            Texture2D icone = AssetDatabase.LoadAssetAtPath<Texture2D>(
                "Assets/Arte/icone-1024.png");
            if (icone == null) return false;
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown,
                new[] { icone }, IconKind.Application);
            PlayerSettings.SetIcons(NamedBuildTarget.Android,
                new[] { icone }, IconKind.Application);
            if (incluirIos)
                PlayerSettings.SetIcons(NamedBuildTarget.iOS,
                    new[] { icone }, IconKind.Application);
            return true;
        }
    }

    /// <summary>
    /// Aplica as configuracoes do jogo automaticamente antes de cada
    /// build (local ou na nuvem), sem precisar clicar em menu
    /// nenhum: identidade, orientacao, Android IL2CPP + ARM64,
    /// APIs graficas, color space Linear, shaders, icone.
    ///
    /// ATENCAO - decisoes do Joao antes do primeiro envio a loja:
    /// - Nome oficial completo (confirmado pelo Joao em 19/12/2026): "Vale Simulador: O Centenario Mutuipense"; productName curto: "Vale Simulador".
    /// - Bundle id (provisorio: com.joaopedro.valesimulator; lancamento gratuito por APK/link, sem loja paga).
    ///   Depois que o app e publicado, o bundle id NUNCA pode mudar.
    /// </summary>
    [InitializeOnLoad]
    public class PreBuildNuvem : IPreprocessBuildWithReport
    {
        private const string NomeProduto = "Vale Simulador";
        private const string Empresa = "Joao Pedro Oliveira Silva";
        private const string BundleId = "com.joaopedro.valesimulator";
        private const string Versao = "1.0.1"; // V1.0.1 do lancamento, escolhida pelo Joao
        private const int CodigoVersao = 10;
        private const string CenaPrincipal = "Assets/Scenes/Main.unity";

        // Roda assim que o editor (local ou da nuvem) abre o
        // projeto: garante Linear + shaders + nevoa ANTES da
        // importacao e do build, nao so no preprocess.
        static PreBuildNuvem()
        {
            try
            {
                ConfiguracaoVisual.Aplicar();
            }
            catch (Exception e)
            {
                // Nunca travar a abertura do projeto por causa disto;
                // o preprocess do build tenta de novo.
                Debug.LogWarning("[BuildNuvem] Configuracao visual " +
                    "inicial nao aplicada: " + e.Message);
            }
        }

        // Bem cedo, antes de qualquer outro preprocess.
        public int callbackOrder { get { return -1000; } }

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

            // Visual: Linear, Vulkan+GLES3, shaders, nevoa.
            ConfiguracaoVisual.Aplicar();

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
                // WebGL: nada de especial alem da identidade e do
                // Linear acima. O template padrao do Unity ja gera
                // o index.html.
            }

            // Icone realista (Assets/Arte/icone-1024.png), se existir
            if (!ConfiguracaoVisual.AplicarIcone(false))
                Debug.LogWarning("[BuildNuvem] Icone nao encontrado " +
                    "em Assets/Arte/icone-1024.png.");

            Debug.Log("[BuildNuvem] Configuracoes aplicadas para " +
                      report.summary.platform + " (versao " + Versao +
                      ", color space " + PlayerSettings.colorSpace +
                      ").");
        }
    }
}
#endif
