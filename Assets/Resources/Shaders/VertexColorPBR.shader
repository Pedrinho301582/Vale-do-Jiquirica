Shader "GemeoDigital/VertexColorPBR"
{
    // v0.5 — PBR no Built-in RP com color space LINEAR de verdade
    // (o PreBuildNuvem forca PlayerSettings.colorSpace = Linear; sem
    // ProjectSettings.asset no repo, o build na nuvem caia no Gamma
    // padrao e a imagem saia lavada — era a causa raiz do "horrivel").
    //
    // Contrato de cor (importante p/ CityBuilder/CarFactory):
    //  - cor por vertice = cor de exibicao sRGB (paleta pastel das
    //    casas etc.); o shader converte p/ linear com pow(c, 2.2).
    //    Se um dia a paleta passar a ser autorada em linear, tirar
    //    essa conversao.
    //  - textura albedo tem meta sRGB=1: a GPU ja entrega linear.
    //  - normal/roughness tem meta linear.
    //  - _Color (tipo Color) e convertido pelo Unity em Linear.
    //
    // Grade barato no finalcolor (sem pos-processamento, roda no
    // Moto G60): exposicao global (_GemeoExposure, o Bootstrap
    // ajusta pela hora da Bahia) + curva ACES aproximada (ombro
    // suave nos brancos, sol/ceu nao estouram) + saturacao global
    // (_GemeoSaturation). A nevoa e aplicada DEPOIS do finalcolor
    // pelo codigo gerado, entao o Bootstrap ja entrega a cor da
    // nevoa "graduada" para casar com o horizonte do ceu.
    //
    // Variantes: o compilador de surface shader ja gera os passes
    // fwdbase/fwdadd/shadowcaster com multi_compile_fwdbase e
    // multi_compile_fog. O que garante a variante FOG_LINEAR no
    // build (a cena Main.unity nao tem nevoa ligada, entao o
    // stripping automatico a removeria) e o GraphicsSettings
    // forcado pelo PreBuildNuvem: FogStripping=Manual +
    // FogKeepLinear. Nao duplicar #pragma multi_compile aqui.
    //
    // Fica em Assets/Resources para o Unity nao remover do build
    // (shader so achado por Shader.Find pode ser "stripped").
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Forca do normal", Float) = 1
        _RoughMap ("Roughness", 2D) = "white" {}
        _RoughOn ("Usar roughness (0/1)", Float) = 0
        // Com mapa de roughness: smoothness = (1-rough) * _Glossiness,
        // entao valores > 1 fazem sentido (brilho de sol no asfalto).
        // Sem mapa: _Glossiness e a smoothness direta.
        _Glossiness ("Smoothness (multiplicador c/ roughness)", Range(0,2)) = 0.25
        _Metallic ("Metallic", Range(0,1)) = 0
        _EmissionStrength ("Emissao a noite", Float) = 0
        _EmissionAlways ("Emissao sempre (freio/seta)", Float) = 0
        _Ripple ("Ondulacao de agua (0/1)", Float) = 0
        // v0.7: reflexo de ambiente extra (verniz de carro, vidro,
        // agua) e especular rasante (asfalto no sol baixo). Padrao
        // 0 = materiais antigos intactos; Bootstrap/CarFactory
        // ligam onde faz sentido.
        _EnvBoost ("Reflexo ambiente extra", Float) = 0
        _GrazingBoost ("Especular rasante", Float) = 0
        _Cull ("Cull (0=dois lados, 2=frente)", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200
        Cull [_Cull]

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows finalcolor:GemeoFinalColor
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _BumpMap;
        sampler2D _RoughMap;
        fixed4 _Color;
        half _BumpScale;
        half _RoughOn;
        half _Glossiness;
        half _Metallic;
        half _EmissionStrength;
        half _EmissionAlways;
        half _Ripple;
        half _EnvBoost;
        half _GrazingBoost;
        // Globais atualizados pelo Bootstrap:
        //  _GemeoNightFactor 0 de dia, 1 a noite (janelas/postes).
        //  _GemeoExposure / _GemeoSaturation: grade pela hora real.
        // Global nunca setado vale 0: os guardas abaixo caem num
        // padrao seguro em vez de deixar a tela preta/cinza.
        float _GemeoNightFactor;
        float _GemeoExposure;
        float _GemeoSaturation;
        float _GemeoWarm; // calor do grade (foto dourada, Bootstrap)

        struct Input
        {
            float2 uv_MainTex;
            float4 color : COLOR;
            float3 worldPos;
            float3 viewDir;
            float3 worldNormal;
            float3 worldRefl;
            INTERNAL_DATA
        };

        half3 GemeoGrade(half3 c)
        {
            float exposure = _GemeoExposure > 0.01 ? _GemeoExposure : 1.05;
            c *= (half)exposure;
            // Calor de foto: vermelhos sobem, azuis descem um pouco
            // (assinatura dourada sem mexer na hora real).
            half warm = (half)saturate(_GemeoWarm);
            c *= half3(1.0 + warm * 0.07, 1.0 + warm * 0.015,
                       1.0 - warm * 0.08);
            // ACES aproximado (Narkowicz): brancos com ombro suave.
            c = saturate((c * (2.51 * c + 0.03)) /
                         (c * (2.43 * c + 0.59) + 0.14));
            half saturation = _GemeoSaturation > 0.01
                ? (half)_GemeoSaturation : 1.08;
            half lum = dot(c, half3(0.2126, 0.7152, 0.0722));
            c = lerp(lum.xxx, c, saturation);
            return saturate(c);
        }

        void GemeoFinalColor(Input IN, SurfaceOutputStandard o,
                             inout half4 color)
        {
            color.rgb = GemeoGrade(color.rgb);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 tex = tex2D(_MainTex, IN.uv_MainTex);
            // Cor por vertice autorada em sRGB -> linear (ver topo).
            half3 vertexLinear = pow(saturate(IN.color.rgb), 2.2);
            o.Albedo = tex.rgb * vertexLinear * _Color.rgb;
            o.Alpha = 1;

            float3 n = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));
            n.xy *= _BumpScale;
            if (_Ripple > 0.5)
            {
                // Agua do rio: ondulacao procedural barata sobre a
                // normal (2 ondas cruzadas pelo tempo). So os pixels
                // de agua pagam; o resto nem entra no ramo.
                float2 p = IN.worldPos.xz;
                float t = _Time.y;
                n.x += 0.10 * sin(p.x * 1.7 + t * 1.6)
                     + 0.06 * sin(p.y * 2.9 - t * 2.2);
                n.y += 0.10 * cos(p.y * 1.4 - t * 1.3)
                     + 0.06 * cos(p.x * 2.3 + t * 1.9);
            }
            o.Normal = n;

            half smoothness = _Glossiness;
            if (_RoughOn > 0.5)
            {
                half rough = tex2D(_RoughMap, IN.uv_MainTex).r;
                smoothness = saturate((1.0 - rough) * _Glossiness);
            }
            // Especular rasante: olhando a rua deitada, o asfalto
            // espelha o ceu/sol (e escurece um fio, como asfalto
            // bom no fim de tarde). So onde _GrazingBoost > 0.
            half fresnel = 0;
            if (_GrazingBoost > 0.001 || _EnvBoost > 0.001)
            {
                half ndv = saturate(dot(normalize(IN.viewDir),
                                        normalize(IN.worldNormal)));
                fresnel = pow(1.0 - ndv, 3.0);
            }
            if (_GrazingBoost > 0.001)
            {
                smoothness = saturate(smoothness +
                                      fresnel * _GrazingBoost);
                o.Albedo *= 1.0 - fresnel * _GrazingBoost * 0.22;
            }
            o.Smoothness = saturate(smoothness);
            o.Metallic = _Metallic;
            o.Emission = vertexLinear *
                (_EmissionStrength * _GemeoNightFactor + _EmissionAlways);

            // Reflexo de ambiente extra (verniz/vidro/agua): o
            // Standard ja reflete o probe, mas fraco p/ dieletrico;
            // aqui soma a camada de verniz que faz a lataria
            // espelhar ceu e casas ao passar. Amostra o mesmo cubo
            // do probe (unity_SpecCube0), mip pela smoothness.
            if (_EnvBoost > 0.001)
            {
                float3 reflDir = WorldReflectionVector(IN, o.Normal);
                half mip = (1.0 - o.Smoothness) * 6.0;
                half4 envSample = UNITY_SAMPLE_TEXCUBE_LOD(
                    unity_SpecCube0, reflDir, mip);
                half3 env = DecodeHDR(envSample, unity_SpecCube0_HDR);
                half clearcoat = 0.25 + 0.75 * fresnel;
                half3 tint = lerp(half3(1, 1, 1), o.Albedo, 0.30);
                o.Emission += env * tint * clearcoat * _EnvBoost;
            }
        }
        ENDCG
    }
    FallBack "GemeoDigital/VertexColorLit"
}
