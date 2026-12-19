Shader "GemeoDigital/CarGlass"
{
    // Vidro de veiculo transparente (Built-in RP): da para ver o
    // interior modelado (bancos, painel, volante, motorista).
    // Cor e alpha vem do vertice; fica em Resources para entrar no
    // build. Se faltar, o CarFactory cai para o vidro opaco antigo.
    //
    // v0.5 (Linear): cor por vertice convertida de sRGB, grade
    // ACES igual ao resto, e fresnel de verdade — de frente ve-se
    // o interior, de raspao o vidro vira espelho do ceu (alpha e
    // reflexo sobem juntos). Metallic 0: vidro e dieletrico, o
    // reflexo vem do ReflectionProbe + brilho do sol Standard.
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _Glossiness ("Smoothness", Range(0,1)) = 0.96
        _Metallic ("Metallic", Range(0,1)) = 0
        _EnvBoost ("Reflexo ambiente extra", Float) = 1.4
        _MainTex ("Sujeira/escorridos", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" }
        LOD 150
        Cull Off
        ZWrite Off

        CGPROGRAM
        #pragma surface surf Standard alpha:fade finalcolor:GemeoFinalColor
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        half _Glossiness;
        half _Metallic;
        half _EnvBoost;
        float _GemeoExposure;
        float _GemeoSaturation;
        float _GemeoWarm;

        struct Input
        {
            float4 color : COLOR;
            float2 uv_MainTex;
            float3 viewDir;
            float3 worldNormal;
            float3 worldRefl;
            INTERNAL_DATA
        };

        void GemeoFinalColor(Input IN, SurfaceOutputStandard o,
                             inout half4 color)
        {
            float exposure = _GemeoExposure > 0.01
                ? _GemeoExposure : 1.05;
            half3 c = color.rgb * (half)exposure;
            half warm = (half)saturate(_GemeoWarm);
            c *= half3(1.0 + warm * 0.07, 1.0 + warm * 0.015,
                       1.0 - warm * 0.08);
            c = saturate((c * (2.51 * c + 0.03)) /
                         (c * (2.43 * c + 0.59) + 0.14));
            half saturation = _GemeoSaturation > 0.01
                ? (half)_GemeoSaturation : 1.08;
            half lum = dot(c, half3(0.2126, 0.7152, 0.0722));
            color.rgb = saturate(lerp(lum.xxx, c, saturation));
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            half3 vertexLinear = pow(saturate(IN.color.rgb), 2.2);
            half3 streak = tex2D(_MainTex, IN.uv_MainTex).rgb;
            // Albedo escuro: vidro fumê leve, o reflexo manda.
            o.Albedo = vertexLinear * _Color.rgb * 0.35 * streak;
            half fresnel = pow(1.0 - abs(dot(normalize(IN.viewDir),
                                             normalize(IN.worldNormal))),
                               2.4);
            half baseAlpha = IN.color.a * _Color.a;
            // A sombra de contato viaja na mesma mesh (vertice
            // quase preto): ela NAO pode refletir o ceu nem ganhar
            // alpha de fresnel. Mascara pela luminancia do vertice
            // (sombra ~0.03, vidro ~0.13).
            half glassMask = smoothstep(0.045, 0.09,
                dot(IN.color.rgb, half3(0.333, 0.333, 0.333)));
            // De frente: insulfilm leve, interior aparece. De
            // raspao: espelho do ceu (alpha e reflexo sobem).
            o.Alpha = saturate(lerp(baseAlpha,
                lerp(baseAlpha * 0.78, 0.94, fresnel), glassMask));
            o.Smoothness = _Glossiness;
            o.Metallic = _Metallic;
            // Reflexo do probe somado ao Standard: vidro de carro
            // de verdade espelha rua/ceu, nao so o ponto do sol.
            float3 reflDir = WorldReflectionVector(IN, o.Normal);
            half4 envSample = UNITY_SAMPLE_TEXCUBE_LOD(
                unity_SpecCube0, reflDir, 0.5);
            half3 env = DecodeHDR(envSample, unity_SpecCube0_HDR);
            o.Emission = env * (0.18 + 0.82 * fresnel) * _EnvBoost
                       * half3(0.92, 0.98, 1.05) * glassMask;
        }
        ENDCG
    }
    FallBack "GemeoDigital/VertexColorLit"
}
