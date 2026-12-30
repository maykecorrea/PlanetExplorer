Shader "PlanetDiscover/Environment/DeepSpaceSkyDome"
{
    Properties
    {
        _BaseMap ("Space Panorama (RGB)", 2D) = "black" {}
        _Tint ("Nebula Tint", Color) = (0.72, 0.80, 1.0, 1.0)
        _Exposure ("Exposure", Range(0.2, 2.5)) = 1.15
        _StarIntensity ("Procedural Star Boost", Range(0.0, 3.0)) = 1.4
        _NebulaIntensity ("Volumetric Nebula Intensity", Range(0.0, 2.5)) = 1.05
        _MilkyWayIntensity ("Milky Way Galactic Core Boost", Range(0.0, 2.5)) = 1.15
        _DustLaneStrength ("Dark Dust Absorption Strength", Range(0.0, 1.0)) = 0.72
        _GalacticTiltDeg ("Galactic Plane Tilt (Deg)", Range(-90.0, 90.0)) = 28.0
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
                half _NebulaIntensity;
                half _MilkyWayIntensity;
                half _DustLaneStrength;
                half _GalacticTiltDeg;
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

            // Wrap-safe equirectangular derivatives eliminating prime-meridian seam lines & pole blur
            void ComputeSeamlessEquirectGrad(float2 uv, out float2 duvdx, out float2 duvdy)
            {
                duvdx = ddx(uv);
                duvdy = ddy(uv);
                duvdx.x = frac(duvdx.x + 0.5) - 0.5;
                duvdy.x = frac(duvdy.x + 0.5) - 0.5;
            }

            float PD_SkyHash31(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float3 Hash33(float3 p)
            {
                p = float3(
                    dot(p, float3(127.1, 311.7, 74.7)),
                    dot(p, float3(269.5, 183.3, 246.1)),
                    dot(p, float3(113.5, 271.9, 124.6)));
                return frac(sin(p) * 43758.5453123);
            }

            float PD_SkyNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = PD_SkyHash31(i + float3(0.0, 0.0, 0.0));
                float n100 = PD_SkyHash31(i + float3(1.0, 0.0, 0.0));
                float n010 = PD_SkyHash31(i + float3(0.0, 1.0, 0.0));
                float n110 = PD_SkyHash31(i + float3(1.0, 1.0, 0.0));
                float n001 = PD_SkyHash31(i + float3(0.0, 0.0, 1.0));
                float n101 = PD_SkyHash31(i + float3(1.0, 0.0, 1.0));
                float n011 = PD_SkyHash31(i + float3(0.0, 1.0, 1.0));
                float n111 = PD_SkyHash31(i + float3(1.0, 1.0, 1.0));
                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
            }

            // 3-octave FBM for domain warp and dust lanes (fast ALU, identical visual richness)
            float PD_SkyFbm3(float3 p)
            {
                float sum = 0.0;
                float amp = 0.56;
                float freq = 1.0;
                sum += PD_SkyNoise3D(p * freq) * amp; freq *= 2.07; amp *= 0.50;
                sum += PD_SkyNoise3D(p * freq + float3(13.1, 7.7, 29.3)) * amp; freq *= 2.03; amp *= 0.50;
                sum += PD_SkyNoise3D(p * freq + float3(3.7, 19.3, 11.9)) * amp;
                return sum;
            }

            // 5-octave seamless 3D FBM for volumetric nebula clouds
            float PD_SkyFbm5(float3 p)
            {
                float sum = PD_SkyFbm3(p) * 0.80;
                sum += PD_SkyNoise3D(p * 8.85 + float3(23.5, 5.1, 17.3)) * 0.13;
                sum += PD_SkyNoise3D(p * 18.14 + float3(9.3, 31.7, 4.1)) * 0.07;
                return sum;
            }

            // Realistic blackbody stellar spectral classes: O/B sapphire, A/F white, G champagne, K amber, M crimson
            half3 BlackbodyStarColor(float t)
            {
                if (t < 0.16) return half3(0.60h, 0.78h, 1.00h); // O/B blue-white sapphire
                if (t < 0.44) return half3(0.92h, 0.96h, 1.00h); // A/F pure white
                if (t < 0.70) return half3(1.00h, 0.93h, 0.78h); // G solar champagne
                if (t < 0.89) return half3(1.00h, 0.76h, 0.46h); // K warm amber
                return half3(1.00h, 0.45h, 0.28h);               // M crimson red dwarf
            }

            // Round anti-aliased 3D Voronoi star layer — ZERO voxel cube squares at any resolution or FOV
            half3 StarLayer(float3 dir, float scale, float threshold, float coreSharpness, float flareAmt, float densityBoost)
            {
                float3 p = dir * scale;
                float3 cell = floor(p);
                float3 f = frac(p);
                float3 rnd = Hash33(cell);

                // Keep star comfortably inside the cell so circles never clip on cell faces
                float3 starPos = 0.24 + rnd * 0.52;
                float d = length(f - starPos);

                float effThreshold = clamp(threshold - densityBoost, 0.10, 0.995);
                float present = step(effThreshold, rnd.z);
                float brightness = saturate((rnd.z - effThreshold) / max(1.0 - effThreshold, 0.01));
                float magScale = lerp(0.45, 1.25, brightness * brightness);

                float core = exp(-d * d * coreSharpness);
                float cellFade = saturate(1.0 - smoothstep(0.14, 0.235, d));
                float halo = exp(-d * (coreSharpness * 0.13)) * 0.20 * cellFade;
                float spark = (core + halo) * present * magScale;

                // Subtle scintillation (twinkle)
                float tw = 0.84 + 0.16 * sin(_Time.y * (1.1 + rnd.y * 3.2) + rnd.x * 31.4);

                half3 tint = BlackbodyStarColor(rnd.x);

                // Delicate 4-point optical diffraction glint on brightest hero stars only
                float3 delta = f - starPos;
                float flare = 0.0;
                if (flareAmt > 0.01 && rnd.z > lerp(effThreshold, 1.0, 0.72))
                {
                    float ax = exp(-abs(delta.y) * 58.0) * exp(-abs(delta.x) * 8.5);
                    float ay = exp(-abs(delta.x) * 58.0) * exp(-abs(delta.y) * 8.5);
                    flare = (ax + ay) * flareAmt * cellFade;
                }

                return tint * (half)((spark + flare * present) * tw);
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.dirOS);
                float u = atan2(d.z, d.x) * (1.0 / 6.28318530718) + 0.5;
                float v = asin(clamp(d.y, -1.0, 1.0)) * (1.0 / 3.14159265359) + 0.5;
                float2 sphUV = float2(u, v);
                float2 duvdx, duvdy;
                ComputeSeamlessEquirectGrad(sphUV, duvdx, duvdy);

                half3 texCol = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, sphUV, duvdx, duvdy).rgb;
                // Smooth polar pinch mask if the base equirect panorama has distortion near +/-90 deg latitude
                half poleBlend = smoothstep(0.92h, 0.992h, (half)abs(d.y));
                half3 poleAvg = half3(0.005h, 0.008h, 0.018h);
                texCol = lerp(texCol, poleAvg, poleBlend * 0.75h);

                // Tilt direction into galactic coordinate frame so Milky Way arches diagonally across space
                float tiltRad = (float)_GalacticTiltDeg * 0.0174532925;
                float ct = cos(tiltRad);
                float st = sin(tiltRad);
                float3 gDir = float3(
                    d.x,
                    d.y * ct - d.z * st,
                    d.y * st + d.z * ct);

                // Domain-warped 3D volumetric FBM nebula clouds
                float3 warp = float3(
                    PD_SkyFbm3(gDir * 1.9),
                    PD_SkyFbm3(gDir * 1.9 + float3(5.2, 1.3, 8.7)),
                    PD_SkyFbm3(gDir * 1.9 + float3(1.7, 9.2, 3.4))) - 0.5;
                float nebMacro = PD_SkyFbm5(gDir * 2.35 + warp * 0.78);
                float nebFine = PD_SkyFbm3(gDir * 5.10 - warp * 0.45);
                float ridgeRaw = 1.0 - abs(nebFine * 2.0 - 1.0);
                float ionRidge = pow(max(ridgeRaw, 0.0001), 3.4);

                // Milky Way galactic plane & warm glowing galactic core bulge
                float galPlane = exp(-abs(gDir.y + warp.y * 0.14) * 4.4);
                float galCore = pow(max(saturate(dot(gDir, normalize(float3(0.86, 0.04, 0.51)))), 0.0001), 4.2);
                float mwBand = saturate(galPlane * (0.55 + 0.85 * nebMacro));

                // Dark molecular dust absorption lanes (Great Rift extinction across the Milky Way)
                float dustFbm = PD_SkyFbm3(gDir * 3.8 + warp * 0.95 + float3(17.1, 4.3, 9.8));
                float dustMask = smoothstep(0.42, 0.78, dustFbm) * exp(-abs(gDir.y + warp.z * 0.09) * 6.8);
                float dustTrans = exp(-dustMask * (float)_DustLaneStrength * 2.45);

                // Deep astronomical void base + layered nebula emission colors
                half3 deepBase = half3(0.003h, 0.005h, 0.015h);
                half3 sapphireCloud = half3(0.016h, 0.046h, 0.118h) * (half)(smoothstep(0.32, 0.80, nebMacro) * (0.35 + 0.65 * galPlane));
                half3 hAlphaMagenta = half3(0.24h, 0.045h, 0.145h) * (half)(ionRidge * smoothstep(0.36, 0.74, nebMacro) * (0.28 + 0.72 * galPlane));
                half3 oiiiCyanRidge = half3(0.035h, 0.19h, 0.24h) * (half)(ionRidge * smoothstep(0.30, 0.72, 1.0 - nebMacro) * (0.25 + 0.75 * galPlane));

                half3 nebula = (sapphireCloud + hAlphaMagenta + oiiiCyanRidge) * _NebulaIntensity;

                // Milky Way unresolved starlight + luminous warm golden core bulge
                half3 mwHaze = half3(0.085h, 0.095h, 0.145h) * (half)(mwBand * 0.58);
                half3 mwCoreGlow = half3(0.28h, 0.20h, 0.11h) * (half)(galCore * (0.45 + 0.75 * galPlane) * (0.55 + 0.65 * nebMacro));
                half3 milkyWay = (mwHaze + mwCoreGlow) * _MilkyWayIntensity * (half)dustTrans;

                // 4 layered round anti-aliased blackbody starfields (dense faint Milky Way dust + hero diffraction stars)
                float mwDensityBoost = mwBand * 0.085;
                half3 stars = half3(0.0h, 0.0h, 0.0h);
                stars += StarLayer(d + float3(0.11, 0.47, 0.29), 220.0, 0.875, 220.0, 0.0, mwDensityBoost) * (half)(0.42 * lerp(0.45, 1.0, dustTrans));
                stars += StarLayer(d, 155.0, 0.905, 175.0, 0.0, mwDensityBoost * 0.65) * (half)(0.62 * lerp(0.55, 1.0, dustTrans));
                stars += StarLayer(d + float3(0.37, 0.19, 0.53), 94.0, 0.930, 120.0, 0.0, mwDensityBoost * 0.25) * 0.92h;
                stars += StarLayer(d + float3(0.71, 0.43, 0.17), 54.0, 0.958, 86.0, 0.44, 0.0) * 1.32h;

                half3 texLayer = texCol * _Tint.rgb * _Exposure * (half)lerp(0.65, 1.0, dustTrans);
                half3 col = max(deepBase, texLayer) + nebula * (half)lerp(0.45, 1.0, dustTrans) + milkyWay + stars * _StarIntensity;
                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
