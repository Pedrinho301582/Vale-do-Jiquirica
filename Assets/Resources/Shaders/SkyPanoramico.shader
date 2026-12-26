Shader "GemeoDigital/SkyPanoramico"
{
    // Ceu panoramico do pacote da cidade (25/12/2026, leva 2 GB):
    // foto equiretangular CC0 Poly Haven (HDRI 8k -> JPG 4096x2048
    // no pacote). So a metade do CEU da foto e amostrada: abaixo do
    // horizonte entra a cor de chao do gradiente, e a faixa perto do
    // horizonte mistura com a cor do horizonte do jogo — o chao e as
    // arvores da foto original nao aparecem atras da cidade. A
    // exposicao/tinta seguem a hora real da Bahia (Bootstrap) e as
    // estrelas entram a noite. Sem pacote, vale o SkyGradient.
    Properties
    {
        _MainTex ("Ceu equiretangular", 2D) = "white" {}
        _Exposure ("Exposicao por hora", Float) = 1.0
        _Tint ("Tinta por hora (linear)", Vector) = (1,1,1,1)
        _HorizonColor ("Horizonte (linear)", Vector) = (0.35,0.57,0.87,1)
        _GroundColor ("Chao (linear)", Vector) = (0.11,0.16,0.10,1)
        _StarAmount ("Estrelas (0 dia, 1 noite)", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background"
               "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off
        Fog { Mode Off }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Exposure;
            float4 _Tint;
            float4 _HorizonColor;
            float4 _GroundColor;
            float _StarAmount;
            float _GemeoExposure;
            float _GemeoSaturation;
            float _GemeoWarm;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            half3 GemeoGrade(half3 c)
            {
                float exposure = _GemeoExposure > 0.01
                    ? _GemeoExposure : 1.05;
                c *= (half)exposure;
                half warm = (half)saturate(_GemeoWarm);
                c *= half3(1.0 + warm * 0.07, 1.0 + warm * 0.015,
                           1.0 - warm * 0.08);
                c = saturate((c * (2.51 * c + 0.03)) /
                             (c * (2.43 * c + 0.59) + 0.14));
                half saturation = _GemeoSaturation > 0.01
                    ? (half)_GemeoSaturation : 1.08;
                half lum = dot(c, half3(0.2126, 0.7152, 0.0722));
                c = lerp(lum.xxx, c, saturation);
                return saturate(c);
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float h = dir.y;
                // Equiretangular: u pelo azimute, v so na metade do
                // ceu da foto (v 0.60 no horizonte -> 1.0 no zenite,
                // pulando a faixa de arvores/chao da foto).
                float u = atan2(dir.x, dir.z) / (2.0 * 3.14159265) + 0.5;
                float elev = asin(clamp(h, -1.0, 1.0)) / 1.5707963;
                float v = 0.60 + saturate(elev) * 0.40;
                half3 sky = tex2D(_MainTex, float2(u, v)).rgb;
                sky *= (half)_Exposure * _Tint.rgb;
                // Horizonte do jogo mistura na faixa baixa e o chao
                // do gradiente assume abaixo do horizonte.
                half3 col = lerp(_HorizonColor.rgb, sky,
                                 smoothstep(0.0, 0.14, h));
                col = lerp(_GroundColor.rgb, col,
                           smoothstep(-0.06, 0.005, h));
                // Estrelas a noite sobre a foto escurecida.
                if (_StarAmount > 0.01 && h > 0.02)
                {
                    float2 sp = float2(u * 360.0, elev * 180.0);
                    float star = step(0.9985, Hash21(floor(sp)));
                    col += star * _StarAmount * 0.8 *
                           smoothstep(0.02, 0.25, h);
                }
                return half4(GemeoGrade(col), 1.0);
            }
            ENDCG
        }
    }
    FallBack Off
}
