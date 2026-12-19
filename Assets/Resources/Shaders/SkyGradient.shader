Shader "GemeoDigital/SkyGradient"
{
    // v0.5 — Ceu proprio do Vale Simulator (Built-in RP), em
    // Assets/Resources para NUNCA ser removido do build. Era um dos
    // motivos do visual "horrivel" da v0.4: o ceu dependia de
    // Shader.Find("Skybox/Procedural"), que o stripping remove
    // quando nenhuma cena/material o referencia (a Main.unity e
    // vazia), e o jogo caia numa cor chapada de fundo.
    //
    // Gradiente zenite -> horizonte -> chao, disco do sol com halo,
    // brilho quente no horizonte ao redor do sol (entardecer
    // dourado da Bahia), estrelas a noite e dithering anti-banding
    // (importante no modo Leve, que roda LDR sem HDR). As cores
    // chegam em LINEAR (propriedades Vector setadas pelo Bootstrap
    // ja convertidas de sRGB) e passam pelo mesmo grade ACES +
    // saturacao dos outros shaders, para ceu, nevoa e cidade
    // casarem. Sem imagem nenhuma do Google: tudo procedural.
    Properties
    {
        _ZenithColor ("Zenite (linear)", Vector) = (0.02,0.12,0.65,1)
        _HorizonColor ("Horizonte (linear)", Vector) = (0.35,0.57,0.87,1)
        _GroundColor ("Chao (linear)", Vector) = (0.11,0.16,0.10,1)
        _SunColor ("Sol (linear, HDR)", Vector) = (6,5.4,4.6,1)
        _SunDirection ("Direcao p/ o sol", Vector) = (0,0.6,-0.8,0)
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

            float4 _ZenithColor;
            float4 _HorizonColor;
            float4 _GroundColor;
            float4 _SunColor;
            float4 _SunDirection;
            float _StarAmount;
            float _GemeoExposure;
            float _GemeoSaturation;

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
                // A malha do skybox e centrada na camera: a posicao
                // do vertice ja e a direcao do olhar.
                o.dir = v.vertex.xyz;
                return o;
            }

            half3 GemeoGrade(half3 c)
            {
                float exposure = _GemeoExposure > 0.01
                    ? _GemeoExposure : 1.05;
                c *= (half)exposure;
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
                float3 sunDir = normalize(_SunDirection.xyz);
                float h = dir.y;

                // Gradiente: horizonte quente embaixo, zenite em
                // cima, chao esverdeado abaixo do horizonte.
                float upT = pow(saturate(h), 0.55);
                half3 col = lerp(_HorizonColor.rgb, _ZenithColor.rgb,
                                 (half)upT);
                float downT = pow(saturate(-h), 0.6);
                col = lerp(col, _GroundColor.rgb, (half)downT);

                float sunDot = dot(dir, sunDir);
                // Brilho do horizonte ao redor do sol (mais forte
                // com o sol baixo: e o dourado do entardecer).
                float horizonBand = pow(1.0 - abs(h), 6.0);
                float sunAzimuth = pow(saturate(sunDot * 0.5 + 0.5), 4.0);
                col += _SunColor.rgb * (half)(horizonBand * sunAzimuth
                                              * 0.10);
                // Halo + disco do sol (HDR: o ACES faz o ombro).
                float halo = pow(saturate(sunDot), 90.0);
                float disc = smoothstep(0.9993, 0.9997, sunDot);
                col += _SunColor.rgb * (half)(halo * 0.35 + disc);

                // Estrelas simples a noite (hash por celula de
                // direcao), sumindo perto do horizonte.
                if (_StarAmount > 0.01)
                {
                    float2 grid = dir.xz / max(0.15, 1.0 - h) * 140.0;
                    float2 cell = floor(grid);
                    float rnd = Hash21(cell);
                    float2 offset = float2(Hash21(cell + 17.0),
                                           Hash21(cell + 43.0)) - 0.5;
                    float dist = length(frac(grid) - 0.5 - offset * 0.7);
                    float star = (1.0 - smoothstep(0.0, 0.09, dist))
                               * step(0.93, rnd);
                    col += (half)(star * _StarAmount
                                  * smoothstep(0.05, 0.35, h) * 0.8);
                }

                col = GemeoGrade(col);

                // Dithering: quebra o banding do gradiente em LDR.
                float dither = Hash21(i.pos.xy) - 0.5;
                col += (half)(dither / 255.0);
                return half4(col, 1);
            }
            ENDCG
        }
    }
    FallBack Off
}
