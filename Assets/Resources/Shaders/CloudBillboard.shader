Shader "GemeoDigital/CloudBillboard"
{
    // Cumulos grandes: billboards com textura procedural (runtime),
    // transparencia suave, sem escrever profundidade. A cor do
    // material acompanha a hora (branco ao meio-dia, dourado no
    // entardecer, escuro a noite) via Bootstrap/MaterialFactory.
    //
    // v0.5 (Linear): _Color virou Vector e chega ja em linear
    // (MaterialFactory.SetCloudTint converte de sRGB), a textura
    // procedural e sRGB (a GPU entrega linear) e a cor por vertice
    // so carrega alpha/variacao leve. Passa pelo mesmo grade ACES
    // do resto da cena. A nevoa entra so pela metade: nuvem longe
    // nao pode sumir na cor da nevoa como um morro sumiria.
    Properties
    {
        _Color ("Tint (linear)", Vector) = (1,1,1,1)
        _MainTex ("Nuvem (alpha)", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Color;
            float _GemeoExposure;
            float _GemeoSaturation;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                float fogDist : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                o.fogDist = -UnityObjectToViewPos(v.vertex.xyz).z;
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

            half4 frag(v2f i) : SV_Target
            {
                half4 tex = tex2D(_MainTex, i.uv);
                // Variacao por vertice autorada em sRGB -> linear.
                half3 tint = pow(saturate(i.color.rgb), 2.2)
                           * _Color.rgb;
                half3 col = GemeoGrade(tex.rgb * tint);
                half alpha = tex.a * i.color.a * _Color.a;

                // Nevoa pela metade (ver topo). unity_FogParams.z/w
                // sao os coeficientes da nevoa linear.
                #ifdef FOG_LINEAR
                    float fogFactor = saturate(
                        i.fogDist * unity_FogParams.z + unity_FogParams.w);
                    col = lerp(col, unity_FogColor.rgb,
                               (half)(fogFactor * 0.45));
                #endif
                return half4(col, alpha);
            }
            ENDCG
        }
    }
    FallBack "Sprites/Default"
}
