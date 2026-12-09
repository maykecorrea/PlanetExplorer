Shader "PlanetDiscover/ShipAlive/SpaceWindow"
{
    // Janela panorâmica espacial da Nave-Mãe: projeta o vídeo espacial animado em loop sobre o vidro
    // usando projeção planar em espaço de mundo calibrada pelos limites reais da janela (ignora UV de atlas),
    // com transição suave a partir da textura original (_FallbackTex) e reflexo fresnel de vidro espacial.
    Properties
    {
        _VideoTex ("Space Video", 2D) = "black" {}
        _FallbackTex ("Fallback Space Map", 2D) = "black" {}
        _VideoBlend ("Video Blend", Range(0, 1)) = 0
        _Origin ("Window Center (WS)", Vector) = (-30.0, 2.5, -4.5, 0)
        _Right ("Window Right / ScaleX (WS)", Vector) = (-0.22, 0, 0.05, 0)
        _Up ("Window Up / ScaleY (WS)", Vector) = (0, 0.40, 0, 0)
        _Parallax ("View Parallax", Range(0, 0.25)) = 0.04
        _Brightness ("Video Brightness", Range(0.5, 2.0)) = 1.12
        _GlassTint ("Glass Tint", Color) = (0.94, 0.98, 1.04, 1)
        _GlassRimColor ("Glass Fresnel Rim", Color) = (0.16, 0.48, 0.72, 1)
        _GlassRimStrength ("Glass Rim Strength", Range(0, 1)) = 0.22
        _GlassRimPow ("Glass Rim Power", Range(1, 6)) = 2.8
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "ShipAliveSpaceWindow"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 posWS       : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float3 viewDirWS   : TEXCOORD2;
                float2 uv          : TEXCOORD3;
            };

            TEXTURE2D(_VideoTex);
            SAMPLER(sampler_VideoTex);
            TEXTURE2D(_FallbackTex);
            SAMPLER(sampler_FallbackTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _VideoTex_ST;
                float4 _FallbackTex_ST;
                float4 _Origin;
                float4 _Right;
                float4 _Up;
                half4 _GlassTint;
                half4 _GlassRimColor;
                float _VideoBlend;
                float _Parallax;
                float _Brightness;
                float _GlassRimStrength;
                float _GlassRimPow;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.posWS = posWS;
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 rel = IN.posWS - _Origin.xyz;
                float3 viewRay = normalize(IN.posWS - _WorldSpaceCameraPos);
                // Parallax suave de profundidade espacial ao mover a câmera da Ponte
                float3 shifted = rel + viewRay * (_Parallax * 4.0);
                float2 videoUv = float2(
                    dot(shifted, _Right.xyz) * 0.5 + 0.5,
                    dot(shifted, _Up.xyz) * 0.5 + 0.5
                );
                videoUv = clamp(videoUv, 0.002, 0.998);

                half3 videoCol = SAMPLE_TEXTURE2D(_VideoTex, sampler_VideoTex, videoUv).rgb * _Brightness * _GlassTint.rgb;
                half3 fallbackCol = SAMPLE_TEXTURE2D(_FallbackTex, sampler_FallbackTex, IN.uv).rgb;
                half3 baseCol = lerp(fallbackCol, videoCol, saturate(_VideoBlend));

                // Reflexo sutil de vidro panorâmico nas bordas
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                half fresnel = pow(saturate(1.0 - abs(dot(n, v))), _GlassRimPow);
                half3 finalCol = baseCol + _GlassRimColor.rgb * (fresnel * _GlassRimStrength);

                return half4(finalCol, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
