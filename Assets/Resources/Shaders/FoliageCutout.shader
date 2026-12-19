Shader "GemeoDigital/FoliageCutout"
{
    // Capim em tufos (quads cruzados com alphaTest): textura
    // procedural gerada em runtime pelo MaterialFactory, cor por
    // vertice para variar verde/pasto seco. Dois lados, sem sombra
    // projetada (barato no Moto G60), recebe a luz do sol Standard.
    //
    // v0.5 (Linear): cor por vertice convertida de sRGB, grade
    // ACES igual ao resto da cena e um empurraozinho de emissao
    // verde-amarelada proporcional ao albedo — finge a luz
    // atravessando a folha (translucencia) sem custo de verdade,
    // para o capim nao virar mancha preta contra o sol.
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Folhas (alpha)", 2D) = "white" {}
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.38
        _Glossiness ("Smoothness", Range(0,1)) = 0.08
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        LOD 150
        Cull Off

        CGPROGRAM
        #pragma surface surf Standard alphatest:_Cutoff finalcolor:GemeoFinalColor
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        half _Glossiness;
        float _GemeoExposure;
        float _GemeoSaturation;
        float _GemeoNightFactor;
        float _GemeoWarm;
        float3 _GemeoSunDir;
        float4 _GemeoSunColor;

        struct Input
        {
            float2 uv_MainTex;
            float4 color : COLOR;
            float3 viewDir;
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
            fixed4 tex = tex2D(_MainTex, IN.uv_MainTex);
            half3 vertexLinear = pow(saturate(IN.color.rgb), 2.2);
            o.Albedo = tex.rgb * vertexLinear * _Color.rgb;
            o.Alpha = tex.a;
            o.Smoothness = _Glossiness;
            o.Metallic = 0;
            // Translucencia fingida, so de dia: base constante +
            // contraluz de verdade (olhando p/ o sol, a folha
            // acende verde-dourada, como capim no fim de tarde).
            half day = 1.0 - saturate(_GemeoNightFactor);
            half backlit = pow(saturate(dot(
                -normalize(IN.viewDir), normalize(_GemeoSunDir))), 4.0);
            o.Emission = o.Albedo * half3(0.10, 0.14, 0.04) * day
                       + o.Albedo * _GemeoSunColor.rgb *
                         backlit * 0.30 * day;
        }
        ENDCG
    }
    FallBack "GemeoDigital/VertexColorLit"
}
