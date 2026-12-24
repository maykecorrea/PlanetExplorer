Shader "PlanetDiscover/Environment/DeepSpaceSkyDome"
{
    Properties
    {
        _BaseMap ("Space Panorama (RGB)", 2D) = "black" {}
        _Tint ("Nebula Tint", Color) = (0.72, 0.80, 1.0, 1.0)
        _Exposure ("Exposure", Range(0.2, 2.5)) = 1.15
        _StarIntensity ("Procedural Star Boost", Range(0.0, 3.0)) = 1.4
    }

    SubShader
    {
        Tags { "RenderType"="Background" "Queue"="Background" "RenderPipeline"="UniversalPipeline" }
        Cull Front
        ZWrite Off

        Pass
        {
            Name "DeepSpaceSkyDome"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Exposure;
                half _StarIntensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirOS : TEXCOORD0;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dirOS = IN.positionOS.xyz;
                return OUT;
            }

            float3 Hash33(float3 p)
            {
                p = float3(
                    dot(p, float3(127.1, 311.7, 74.7)),
                    dot(p, float3(269.5, 183.3, 246.1)),
                    dot(p, float3(113.5, 271.9, 124.6)));
                return frac(sin(p) * 43758.5453123);
            }

            // Round anti-aliased 3D Voronoi star layer — ZERO voxel cube squares at any resolution or FOV!
            half3 StarLayer(float3 dir, float scale, float threshold, float coreSharpness, float flareAmt)
            {
                float3 p = dir * scale;
                float3 cell = floor(p);
                float3 f = frac(p);
                float3 rnd = Hash33(cell);

                // Keep star comfortably inside the cell so circles never clip on cell faces
                float3 starPos = 0.24 + rnd * 0.52;
                float d = length(f - starPos);

                float present = step(threshold, rnd.z);
                float core = exp(-d * d * coreSharpness);
                float cellFade = saturate(1.0 - smoothstep(0.14, 0.235, d));
                float halo = exp(-d * (coreSharpness * 0.14)) * 0.18 * cellFade;
                float spark = (core + halo) * present;

                // Subtle twinkle
                float tw = 0.80 + 0.20 * sin(_Time.y * (1.2 + rnd.y * 3.5) + rnd.x * 31.4);

                // Rare crisp color temperatures (O/B sapphire, A white, G champagne, K warm amber)
                half3 tint;
                if (rnd.x < 0.35) tint = half3(0.66, 0.85, 1.0);
                else if (rnd.x < 0.72) tint = half3(0.96, 0.98, 1.0);
                else if (rnd.x < 0.90) tint = half3(1.0, 0.90, 0.70);
                else tint = half3(0.86, 0.72, 1.0);

                // Delicate cross-glint on the brightest stars only
                float3 delta = f - starPos;
                float flare = 0.0;
                if (flareAmt > 0.01 && rnd.z > lerp(threshold, 1.0, 0.72))
                {
                    float ax = exp(-abs(delta.y) * 58.0) * exp(-abs(delta.x) * 9.0);
                    float ay = exp(-abs(delta.x) * 58.0) * exp(-abs(delta.y) * 9.0);
                    flare = (ax + ay) * flareAmt * cellFade;
                }

                return tint * (half)((spark + flare * present) * tw);
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.dirOS);
                float u = atan2(d.z, d.x) * (1.0 / 6.2831853) + 0.5;
                float v = asin(clamp(d.y, -1.0, 1.0)) * (1.0 / 3.1415926) + 0.5;

                half3 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, float2(u, v)).rgb;

                // Deep cinematic space base + subtle cosmic nebula ribbon
                half3 deepBase = half3(0.005, 0.009, 0.022);
                half band = exp(-abs(d.y * 2.25 + sin(d.x * 3.1 + d.z * 2.1) * 0.36) * 3.0);
                half3 nebula = lerp(half3(0.018, 0.048, 0.125), half3(0.105, 0.036, 0.185), saturate(d.x * 0.5 + 0.5)) * band * 0.78;
                half3 goldenDust = half3(0.10, 0.068, 0.028) * pow(band, 3.0) * saturate(0.5 + 0.5 * sin(d.z * 4.2));

                // 3 parallax-rich layers of true ROUND anti-aliased procedural stars (zero squares!)
                half3 stars = 0.0h;
                stars += StarLayer(d, 165.0, 0.905, 190.0, 0.0) * 0.55h;
                stars += StarLayer(d + float3(0.37, 0.19, 0.53), 98.0, 0.928, 120.0, 0.0) * 0.88h;
                stars += StarLayer(d + float3(0.71, 0.43, 0.17), 56.0, 0.956, 86.0, 0.42) * 1.25h;

                half3 col = max(deepBase, texCol * _Tint.rgb * _Exposure) + nebula + goldenDust + stars * _StarIntensity;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
