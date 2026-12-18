Shader "GemeoDigital/VertexColorPBR"
{
    // v0.3 — PBR de verdade no Built-in RP: cor por vértice x textura
    // albedo (ambientCG CC0) + normal map + roughness, iluminação
    // Standard (sol direcional com sombras, ambiente trilight e
    // ReflectionProbe entram de graça). Um shader só para quase tudo;
    // o que muda é o material (textura/gloss/metallic).
    // Fica em Assets/Resources para o Unity não remover do build
    // (shader só achado por Shader.Find pode ser "stripped").
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Força do normal", Float) = 1
        _RoughMap ("Roughness", 2D) = "white" {}
        _RoughOn ("Usar roughness (0/1)", Float) = 0
        _Glossiness ("Smoothness", Range(0,1)) = 0.25
        _Metallic ("Metallic", Range(0,1)) = 0
        _EmissionStrength ("Emissão à noite", Float) = 0
        _EmissionAlways ("Emissão sempre (freio/seta)", Float) = 0
        _Cull ("Cull (0=dois lados, 2=frente)", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200
        Cull [_Cull]

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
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
        // Global atualizado pelo Bootstrap: 0 de dia, 1 à noite.
        // Janelas/postes/faróis (material emissivo) acendem sozinhos.
        float _GemeoNightFactor;

        struct Input
        {
            float2 uv_MainTex;
            float4 color : COLOR;
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 tex = tex2D(_MainTex, IN.uv_MainTex);
            o.Albedo = tex.rgb * IN.color.rgb * _Color.rgb;
            o.Alpha = 1;

            float3 n = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));
            n.xy *= _BumpScale;
            o.Normal = n;

            half smoothness = _Glossiness;
            if (_RoughOn > 0.5)
            {
                half rough = tex2D(_RoughMap, IN.uv_MainTex).r;
                smoothness *= (1.0 - rough);
            }
            o.Smoothness = smoothness;
            o.Metallic = _Metallic;
            o.Emission = IN.color.rgb * (_EmissionStrength * _GemeoNightFactor + _EmissionAlways);
        }
        ENDCG
    }
    FallBack "GemeoDigital/VertexColorLit"
}
