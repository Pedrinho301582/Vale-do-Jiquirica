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

        fixed4 _Color;
        half _Glossiness;
        half _Metallic;
        float _GemeoExposure;
        float _GemeoSaturation;

        struct Input
        {
            float4 color : COLOR;
            float3 viewDir;
            float3 worldNormal;
        };

        void GemeoFinalColor(Input IN, SurfaceOutputStandard o,
                             inout half4 color)
        {
            float exposure = _GemeoExposure > 0.01
                ? _GemeoExposure : 1.05;
            half3 c = color.rgb * (half)exposure;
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
            // Albedo escuro: vidro fumê leve, o reflexo manda.
            o.Albedo = vertexLinear * _Color.rgb * 0.35;
            half fresnel = pow(1.0 - abs(dot(normalize(IN.viewDir),
                                             normalize(IN.worldNormal))),
                               3.0);
            half baseAlpha = IN.color.a * _Color.a;
            o.Alpha = saturate(lerp(baseAlpha, 0.88, fresnel));
            o.Smoothness = _Glossiness;
            o.Metallic = _Metallic;
        }
        ENDCG
    }
    FallBack "GemeoDigital/VertexColorLit"
}
