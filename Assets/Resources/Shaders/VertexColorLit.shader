Shader "GemeoDigital/VertexColorLit"
{
    // Shader simples e rápido (celular + PC): cor por vértice iluminada
    // pelo "sol" global que o Bootstrap atualiza com a hora real da Bahia.
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull [_Cull]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float3 _GemeoSunDir;    // direção PARA o sol (global)
            fixed4 _GemeoSunColor;  // cor/intensidade do sol (global)
            fixed4 _GemeoAmbient;   // luz ambiente (global)

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float3 normal : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 sunDir = normalize(_GemeoSunDir);
                float diffuse = max(dot(n, sunDir), 0.0);

                // Brilho especular leve (vidro e lataria dos carros)
                float3 viewDir = normalize(_WorldSpaceCameraPos - i.worldPos);
                float3 halfDir = normalize(sunDir + viewDir);
                float specular = pow(max(dot(n, halfDir), 0.0), 40.0) * 0.35;

                fixed3 light = _GemeoAmbient.rgb + _GemeoSunColor.rgb * diffuse;
                fixed3 col = i.color.rgb * light + specular * _GemeoSunColor.rgb;
                return fixed4(col, i.color.a);
            }
            ENDCG
        }
    }
    FallBack "Sprites/Default"
}
