// Planet Discover · Horizonte Panorâmico AAA Multi-Camadas (Khar-Dûn & biomas abertos).
// Ilusão de ótica de horizonte sem fim usando cilindros concêntricos de arte RGBA 360° em múltiplas camadas,
// com deriva contínua por camada, ondulação suave de bruma, contraluz solar direcional e fade suave na base/topo.
// Compatível com Unity 6000.7 URP (HLSLPROGRAM puro, zero ShaderKeyword legado).
Shader "PlanetDiscover/Environment/HorizonParallaxPanorama"
{
    Properties
    {
        _MainTex("Panorama RGBA", 2D) = "white" {}
        _Tint("Cor / Multiplicador", Color) = (1, 1, 1, 1)
        _HazeColor("Bruma (lado oposto ao sol)", Color) = (0.66, 0.72, 0.82, 1)
        _HazeSunColor("Bruma (lado do sol)", Color) = (1.18, 0.90, 0.66, 1)
        _HazeBlend("Perspectiva Aérea (0..1)", Range(0, 1)) = 0.25
        _SunRimStrength("Brilho Solar no Horizonte", Range(0, 1.5)) = 0.22
        _ScrollSpeed("Velocidade de Deriva U", Float) = 0.0
        _VerticalWaveAmp("Ondulação Vertical UV", Range(0, 0.04)) = 0.0
        _VerticalWaveSpeed("Velocidade da Ondulação", Float) = 0.25
        _TileU("Repetições Horizontais (360°)", Float) = 3.0
        _TileV("Escala Vertical", Float) = 1.0
        _OffsetU("Deslocamento U Inicial", Float) = 0.0
        _OffsetV("Deslocamento V Inicial", Float) = 0.0
        _BottomFade("Fade Suave da Base (V)", Range(0, 0.35)) = 0.0
        _TopFade("Fade Suave do Topo (V)", Range(0, 0.35)) = 0.04
        _BottomMistHeight("Altura da Bruma na Base", Range(0, 0.6)) = 0.22
        _BottomMistStrength("Intensidade da Bruma na Base", Range(0, 1)) = 0.28
        _Opacity("Opacidade Global", Range(0, 1)) = 1.0
        _PulseAmp("Respiração de Opacidade", Range(0, 0.3)) = 0.0
        _PulseSpeed("Velocidade da Respiração", Float) = 0.35
        _FogMix("Mistura com Névoa do Unity", Range(0, 1)) = 0.0
        _EmberGlow("Realce de Brasa / Luz Quente", Range(0, 2)) = 0.0
        _MipBias("Nitidez Mip Bias", Range(-1.5, 0.5)) = -0.55
        _Sharpness("Realce de Nitidez Full HD", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-80"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "HorizonPanoramaForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half4 _HazeColor;
                half4 _HazeSunColor;
                half _HazeBlend;
                half _SunRimStrength;
                float _ScrollSpeed;
                half _VerticalWaveAmp;
                half _VerticalWaveSpeed;
                float _TileU;
                float _TileV;
                float _OffsetU;
                float _OffsetV;
                half _BottomFade;
                half _TopFade;
                half _BottomMistHeight;
                half _BottomMistStrength;
                half _Opacity;
                half _PulseAmp;
                half _PulseSpeed;
                half _FogMix;
                half _EmberGlow;
                float4 _MainTex_TexelSize;
                half _MipBias;
                half _Sharpness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float fogCoord : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.uv = input.uv;
                output.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float rawV = saturate(input.uv.y);

                // Deslocamento contínuo em U (repeat 360°) + ondulação orgânica sutil em V para sensação viva de vento/calor
                float u = input.uv.x * _TileU + _OffsetU + t * _ScrollSpeed;
                float wave = sin(u * 6.2831853 + t * _VerticalWaveSpeed) * _VerticalWaveAmp * (1.0 - rawV * 0.5);
                float v = saturate(input.uv.y * _TileV + _OffsetV + wave);

                float2 uvMain = float2(u, v);
                half4 tex = SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex, uvMain, _MipBias);

                // Nitidez sutil RGB (unsharp mask 4-taps ponderada por alfa para evitar halos nas bordas transparentes).
                // Amostragens ficam sob condição uniforme (_Sharpness) para evitar uso de derivadas em branch divergente.
                half3 sharpenedRgb = tex.rgb;
                if (_Sharpness > 0.001h)
                {
                    float2 tx = _MainTex_TexelSize.xy;
                    half4 sL = SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex, float2(u - tx.x, v), _MipBias);
                    half4 sR = SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex, float2(u + tx.x, v), _MipBias);
                    half4 sD = SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex, float2(u, saturate(v - tx.y)), _MipBias);
                    half4 sU = SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex, float2(u, saturate(v + tx.y)), _MipBias);

                    if (tex.a > 0.08h)
                    {
                        half wSum = sL.a + sR.a + sD.a + sU.a;
                        if (wSum > 0.001h)
                        {
                            half3 blurRgb = (sL.rgb * sL.a + sR.rgb * sR.a + sD.rgb * sD.a + sU.rgb * sU.a) / wSum;
                            half edgeWeight = saturate(tex.a * 1.25h) * saturate(wSum * 0.25h);
                            half3 detail = clamp(tex.rgb - blurRgb, -0.35h, 0.35h);
                            sharpenedRgb = max(tex.rgb + detail * (_Sharpness * edgeWeight), 0.0h);
                        }
                    }
                }

                // Fade suave de base e topo para eliminar bordas secas
                half alpha = tex.a * _Opacity;
                if (_BottomFade > 0.001h)
                    alpha *= smoothstep(0.0h, _BottomFade, rawV);
                if (_TopFade > 0.001h)
                    alpha *= smoothstep(0.0h, _TopFade, 1.0h - rawV);
                if (_PulseAmp > 0.001h)
                    alpha *= (1.0h - _PulseAmp * 0.5h + _PulseAmp * 0.5h * sin(t * _PulseSpeed + input.uv.x * 6.2831853));

                if (alpha <= 0.003h)
                    return half4(0, 0, 0, 0);

                Light mainLight = GetMainLight();
                float3 viewDir = normalize(input.positionWS - _WorldSpaceCameraPos.xyz);
                float2 vXZ = normalize(viewDir.xz + float2(1e-5, 1e-5));
                float2 lXZ = normalize(mainLight.direction.xz + float2(1e-5, 1e-5));
                float sunAlign = saturate(dot(vXZ, lXZ) * 0.5 + 0.5);
                float warm = pow(sunAlign, 2.8);

                half3 hazeCol = lerp(_HazeColor.rgb, _HazeSunColor.rgb, warm);
                half3 rgb = sharpenedRgb * _Tint.rgb;

                // Realce opcional de lava/brasas quentes no vulcão distante
                if (_EmberGlow > 0.001h)
                {
                    half emberMask = saturate((rgb.r - rgb.b) * 2.2h - 0.35h) * saturate(rgb.r * 1.4h - 0.45h);
                    half flicker = 0.85h + 0.15h * sin(t * 1.7 + input.uv.x * 18.0);
                    rgb += half3(1.4h, 0.42h, 0.10h) * (emberMask * _EmberGlow * flicker);
                }

                // Perspectiva aérea + bruma na base que funde as camadas no horizonte infinito
                half baseMist = _BottomMistHeight > 0.001h
                    ? (1.0h - smoothstep(0.0h, _BottomMistHeight, rawV)) * _BottomMistStrength
                    : 0.0h;
                half hazeFactor = saturate(_HazeBlend + baseMist * (1.0h - _HazeBlend));
                rgb = lerp(rgb, hazeCol, hazeFactor);

                // Contraluz suave do sol no horizonte
                rgb += _HazeSunColor.rgb * (warm * _SunRimStrength * smoothstep(0.2h, 0.95h, rawV) * 0.35h);

                if (_FogMix > 0.001h)
                    rgb = lerp(rgb, MixFog(rgb, input.fogCoord), _FogMix);

                return half4(rgb, saturate(alpha));
            }
            ENDHLSL
        }
    }

    Fallback Off
}
