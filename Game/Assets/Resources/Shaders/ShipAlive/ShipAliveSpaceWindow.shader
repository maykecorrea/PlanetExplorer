Shader "PlanetDiscover/ShipAlive/SpaceWindow"
{
    // Janela panorâmica espacial da Nave-Mãe (Deck 1):
    // - Projeta o vídeo de simulação do cosmos em loop contínuo (_VideoTex) sem esticar, com parallax de profundidade
    // - Camada viva de estrelas cintilantes + micro-estrelas cadentes + nebulosa viva de fallback caso o vídeo ainda esteja preparando
    // - Preserva intacta a moldura dourada metálica da janela panorâmica (_PreserveGoldTrim)
    // - Reflexo fresnel sutil de vidro espacial nas bordas.
    Properties
    {
        _VideoTex ("Space Video", 2D) = "black" {}
        _FallbackTex ("Fallback Space Map", 2D) = "black" {}
        _VideoBlend ("Video Blend", Range(0, 1)) = 0
        _Origin ("Window Center (WS)", Vector) = (-30.0, 2.5, -4.5, 0)
        _Right ("Window Right / ScaleX (WS)", Vector) = (-0.22, 0, 0.05, 0)
        _Up ("Window Up / ScaleY (WS)", Vector) = (0, 0.40, 0, 0)
        _Parallax ("View Parallax", Range(0, 0.25)) = 0.045
        _Brightness ("Video Brightness", Range(0.5, 2.2)) = 1.28
        _GlassTint ("Glass Tint", Color) = (0.96, 1.00, 1.06, 1)
        _GlassRimColor ("Glass Fresnel Rim", Color) = (0.20, 0.56, 0.86, 1)
        _GlassRimStrength ("Glass Rim Strength", Range(0, 1)) = 0.24
        _GlassRimPow ("Glass Rim Power", Range(1, 6)) = 2.8
        _PreserveGoldTrim ("Preserve Gold Frame Trim", Range(0, 1)) = 0
        _StarOverlay ("Live Cosmos Star Overlay", Range(0, 1)) = 0.55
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
                float _PreserveGoldTrim;
                float _StarOverlay;
            CBUFFER_END
            float _PDShipTime;

            float hash21(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float vnoise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            half3 SampleStarLayer(float2 uv, float scale, float t, float driftSpeed, float threshold)
            {
                float2 p = uv * scale + float2(t * driftSpeed, t * driftSpeed * 0.22);
                float2 cell = floor(p);
                float2 f = frac(p) - 0.5;
                float rnd = hash21(cell);
                if (rnd < threshold) return half3(0.0h, 0.0h, 0.0h);
                float2 jitter = float2(hash21(cell + 17.3) - 0.5, hash21(cell + 41.7) - 0.5) * 0.58;
                float2 d = f - jitter;
                float dist2 = dot(d, d);
                float core = exp(-dist2 * 42.0);
                float twinkle = 0.55 + 0.45 * sin(t * (2.2 + rnd * 5.0) + rnd * 62.83);
                half3 tint = lerp(half3(0.68h, 0.88h, 1.0h), half3(1.0h, 0.90h, 0.72h), (half)hash21(cell + 9.1));
                return tint * (half)(core * twinkle);
            }

            half3 ProceduralLiveCosmos(float2 uv, float t)
            {
                float2 p = uv * 3.4;
                float n1 = vnoise2(p + float2(t * 0.025, -t * 0.012));
                float n2 = vnoise2(p * 2.1 - float2(t * 0.038, t * 0.018));
                float n3 = vnoise2(p * 4.2 + float2(t * 0.015, t * 0.022));
                float neb = saturate(n1 * 0.55 + n2 * 0.35 + n3 * 0.20 - 0.25);

                half3 deepSpace = half3(0.012h, 0.026h, 0.058h);
                half3 cyanNeb   = half3(0.06h, 0.34h, 0.52h);
                half3 violetNeb = half3(0.24h, 0.12h, 0.44h);
                half3 goldDust  = half3(0.42h, 0.28h, 0.12h);

                half3 col = deepSpace;
                col += cyanNeb * (half)(neb * neb * 1.15);
                col += violetNeb * (half)(saturate(n2 - 0.45) * neb * 1.1);
                col += goldDust * (half)(saturate(n3 - 0.62) * neb * 0.85);
                return col;
            }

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
                float t = _PDShipTime;
                half3 fallbackCol = SAMPLE_TEXTURE2D(_FallbackTex, sampler_FallbackTex, IN.uv).rgb;

                // Preserva a moldura metálica dourada da janela panorâmica (mat_01) sem pintar estrelas sobre o metal
                half isWarmGold = smoothstep(0.05h, 0.14h, fallbackCol.r - fallbackCol.b);
                half inGlassUv = smoothstep(0.34, 0.38, IN.uv.y) * smoothstep(0.81, 0.76, IN.uv.x);
                half glassMask = lerp(1.0h, inGlassUv * (1.0h - isWarmGold), (half)_PreserveGoldTrim);

                float3 rel = IN.posWS - _Origin.xyz;
                float3 viewRay = normalize(IN.posWS - _WorldSpaceCameraPos);
                // Parallax suave de profundidade espacial ao mover a câmera da Ponte
                float3 shifted = rel + viewRay * (_Parallax * 4.0);
                float2 videoUv = float2(
                    dot(shifted, _Right.xyz) * 0.5 + 0.5,
                    dot(shifted, _Up.xyz) * 0.5 + 0.5
                );
                videoUv = clamp(videoUv, 0.002, 0.998);

                // Vídeo real de simulação do cosmos em loop contínuo (mothership_bridge_space_bg.mp4)
                half3 videoCol = SAMPLE_TEXTURE2D(_VideoTex, sampler_VideoTex, videoUv).rgb * (half)_Brightness * _GlassTint.rgb;

                // Enquanto o vídeo prepara (ou se não houver decoder no ambiente), exibe cosmos vivo animado — nunca estático
                half3 liveFallback = lerp(fallbackCol * 0.65h, ProceduralLiveCosmos(videoUv, t), 0.72h);
                half3 baseGlass = lerp(liveFallback, videoCol, (half)saturate(_VideoBlend));

                // Profundidade extra: 2 camadas sutis de estrelas vivas cintilantes + poeira em deriva cósmica
                half3 starsFar = SampleStarLayer(videoUv, 36.0, t, 0.018, 0.935);
                half3 starsNear = SampleStarLayer(videoUv, 19.0, t, 0.042, 0.968);
                baseGlass += (starsFar * 0.55h + starsNear * 0.80h) * (half)_StarOverlay;

                // Reflexo sutil de vidro panorâmico nas bordas
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                half fresnel = pow(saturate(1.0 - abs(dot(n, v))), _GlassRimPow);
                half3 glassCol = baseGlass + _GlassRimColor.rgb * (fresnel * _GlassRimStrength);

                half3 finalCol = lerp(fallbackCol, glassCol, glassMask);
                return half4(finalCol, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
