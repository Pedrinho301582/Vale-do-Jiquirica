Shader "GemeoDigital/CarGlass"
{
    // v0.4 — vidro de veículo transparente (Built-in RP): dá para ver
    // o interior modelado (bancos, painel, volante, motorista).
    // Cor e alpha vêm do vértice; fica em Resources para entrar no
    // build. Se faltar, o CarFactory cai para o vidro opaco antigo.
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _Glossiness ("Smoothness", Range(0,1)) = 0.92
        _Metallic ("Metallic", Range(0,1)) = 0.10
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" }
        LOD 150
        Cull Off
        ZWrite Off

        CGPROGRAM
        #pragma surface surf Standard alpha:fade
        #pragma target 3.0

        fixed4 _Color;
        half _Glossiness;
        half _Metallic;

        struct Input
        {
            float4 color : COLOR;
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            o.Albedo = IN.color.rgb * _Color.rgb;
            o.Alpha = IN.color.a * _Color.a;
            o.Smoothness = _Glossiness;
            o.Metallic = _Metallic;
        }
        ENDCG
    }
    FallBack "GemeoDigital/VertexColorLit"
}
