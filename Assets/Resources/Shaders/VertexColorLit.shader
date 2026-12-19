Shader "GemeoDigital/VertexColorLit"
{
    // Shader simples e rapido (fallback se o PBR faltar no build):
    // cor por vertice iluminada pelo "sol" global que o Bootstrap
    // atualiza com a hora real da Bahia. v0.5: mesmo contrato de
    // cor do PBR (vertice sRGB -> linear, grade ACES) e nevoa de
    // verdade, para o fallback nao destoar do resto da cena.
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
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            fixed4 _Color;
            float3 _GemeoSunDir;    // direcao PARA o sol (global)
            float4 _GemeoSunColor;  // cor/intensidade linear (global)
            float4 _GemeoAmbient;   // luz ambiente linear (global)
            float _GemeoExposure;
            float _GemeoSaturation;
            float _GemeoWarm;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float3 normal : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                UNITY_FOG_COORDS(2)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 sunDir = normalize(_GemeoSunDir);
                float diffuse = max(dot(n, sunDir), 0.0);

                // Brilho especular leve (vidro e lataria dos carros)
                float3 viewDir = normalize(_WorldSpaceCameraPos
                                           - i.worldPos);
                float3 halfDir = normalize(sunDir + viewDir);
                float specular = pow(max(dot(n, halfDir), 0.0), 48.0)
                               * 0.4;

                half3 albedo = pow(saturate(i.color.rgb), 2.2)
                             * _Color.rgb;
                half3 light = _GemeoAmbient.rgb
                            + _GemeoSunColor.rgb * (half)diffuse;
                half3 col = albedo * light
                          + (half)specular * _GemeoSunColor.rgb;

                float exposure = _GemeoExposure > 0.01
                    ? _GemeoExposure : 1.05;
                col *= (half)exposure;
                half warm = (half)saturate(_GemeoWarm);
                col *= half3(1.0 + warm * 0.07, 1.0 + warm * 0.015,
                             1.0 - warm * 0.08);
                col = saturate((col * (2.51 * col + 0.03)) /
                               (col * (2.43 * col + 0.59) + 0.14));
                half saturation = _GemeoSaturation > 0.01
                    ? (half)_GemeoSaturation : 1.08;
                half lum = dot(col, half3(0.2126, 0.7152, 0.0722));
                col = saturate(lerp(lum.xxx, col, saturation));

                half4 result = half4(col, i.color.a * _Color.a);
                UNITY_APPLY_FOG(i.fogCoord, result);
                return result;
            }
            ENDCG
        }
    }
    FallBack "Sprites/Default"
}
