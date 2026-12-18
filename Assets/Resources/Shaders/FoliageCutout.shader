Shader "GemeoDigital/FoliageCutout"
{
    // Capim em tufos (quads cruzados com alphaTest): textura procedural
    // gerada em runtime pelo MaterialFactory, cor por vértice para
    // variar verde/pasto seco. Dois lados, sem sombra projetada
    // (barato no Moto G60), recebe a luz do sol Standard.
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Folhas (alpha)", 2D) = "white" {}
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.45
        _Glossiness ("Smoothness", Range(0,1)) = 0.05
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        LOD 150
        Cull Off

        CGPROGRAM
        #pragma surface surf Standard alphatest:_Cutoff
        #pragma target 3.0

        sampler2D _MainTex;
        fixed4 _Color;
        half _Glossiness;

        struct Input
        {
            float2 uv_MainTex;
            float4 color : COLOR;
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 tex = tex2D(_MainTex, IN.uv_MainTex);
            o.Albedo = tex.rgb * IN.color.rgb * _Color.rgb;
            o.Alpha = tex.a;
            o.Smoothness = _Glossiness;
            o.Metallic = 0;
        }
        ENDCG
    }
    FallBack "GemeoDigital/VertexColorLit"
}
