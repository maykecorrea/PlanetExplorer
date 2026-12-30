Shader "PlanetDiscover/VFX/VolumetricExplosion"
{
    // Volumetric billowing space explosion shader (URP 6000.7, SRP Batcher compatible).
    // Replaces bare smooth translucent spheres with a noise-displaced fireball shell:
    // - Vertex stage: 2-octave triplanar scrolling displacement along normal from _NoisePackA.r.
    // - Fragment stage: scrolling _NoisePackA.a erosion + _NoisePackB.b ridged plasma veins
    //   (+ subtle _NoisePackB.rg curl flow warp, neutral on gray fallback) + Fresnel rim,
    //   heat mapped through _LutTex (white-hot core -> molten orange -> crimson -> soot)
    //   and smooth alpha erosion to zero as _Dissolve -> 1.
    Properties
    {
        _NoisePackA ("Noise Pack A (R=fBM, G=Streak, B=Voronoi, A=Erosion)", 2D) = "gray" {}
        _NoisePackB ("Noise Pack B (R=CurlX, G=CurlY, B=Ridged, A=Smoke)", 2D) = "gray" {}
        _LutTex ("Heat Gradient LUT Atlas", 2D) = "white" {}
        _Dissolve ("Dissolve Progress (0..1)", Range(0.0, 1.0)) = 0.0
        _DisplaceStrength ("Billow Displacement Strength", Range(0.0, 1.5)) = 0.36
        _GlowIntensity ("HDR Glow Intensity", Range(0.0, 12.0)) = 3.5
        _SootColor ("Volumetric Soot Color", Color) = (0.045, 0.032, 0.036, 1.0)
        _RimPower ("Fresnel Rim Power", Range(0.5, 8.0)) = 2.6
        _ScrollSpeed ("Turbulence Scroll Speed", Float) = 0.85
        _Alpha ("Global Alpha", Range(0.0, 1.0)) = 1.0
        [HDR] _Color ("Explosion Tint HDR", Color) = (1.0, 1.0, 1.0, 1.0)
        _LutRowV ("LUT Band V (0.875=Burst)", Range(0.0, 1.0)) = 0.875
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+42"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VFX_VolumetricExplosion"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 radialDir   : TEXCOORD0;
                float3 normalOS    : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float3 viewDirWS   : TEXCOORD3;
                float  vertBillow  : TEXCOORD4;
                float  camInside   : TEXCOORD5;
                half   fogFactor   : TEXCOORD6;
            };

            TEXTURE2D(_NoisePackA);
            SAMPLER(sampler_NoisePackA);
            TEXTURE2D(_NoisePackB);
            SAMPLER(sampler_NoisePackB);
            TEXTURE2D(_LutTex);
            SAMPLER(sampler_LutTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _NoisePackA_ST;
                float4 _NoisePackB_ST;
                float4 _LutTex_ST;
                float  _Dissolve;
                float  _DisplaceStrength;
                half   _GlowIntensity;
                half4  _SootColor;
                half   _RimPower;
                float  _ScrollSpeed;
                half   _Alpha;
                half4  _Color;
                float  _LutRowV;
            CBUFFER_END

            float3 ComputeTriplanarWeights(float3 nOS)
            {
                float3 a2 = nOS * nOS;
                float3 w = a2 * a2;
                return w / max(w.x + w.y + w.z, 0.0001);
            }

            float SampleNoiseAR_Lod(float3 p, float3 w, float2 drift)
            {
                float2 st = _NoisePackA_ST.xy;
                float cx = SAMPLE_TEXTURE2D_LOD(_NoisePackA, sampler_NoisePackA, p.yz * st + drift, 0).r;
                float cy = SAMPLE_TEXTURE2D_LOD(_NoisePackA, sampler_NoisePackA, p.xz * st + drift * float2(-0.83, 0.91), 0).r;
                float cz = SAMPLE_TEXTURE2D_LOD(_NoisePackA, sampler_NoisePackA, p.xy * st + drift * float2(0.89, -0.77), 0).r;
                return cx * w.x + cy * w.y + cz * w.z;
            }

            half4 SamplePackA_Triplanar(float3 p, float3 w, float2 drift)
            {
                float2 st = _NoisePackA_ST.xy;
                half4 cx = SAMPLE_TEXTURE2D(_NoisePackA, sampler_NoisePackA, p.yz * st + drift);
                half4 cy = SAMPLE_TEXTURE2D(_NoisePackA, sampler_NoisePackA, p.xz * st + drift * float2(-0.83, 0.91));
                half4 cz = SAMPLE_TEXTURE2D(_NoisePackA, sampler_NoisePackA, p.xy * st + drift * float2(0.89, -0.77));
                return cx * (half)w.x + cy * (half)w.y + cz * (half)w.z;
            }

            half4 SamplePackB_Triplanar(float3 p, float3 w, float2 drift)
            {
                float2 st = _NoisePackB_ST.xy;
                half4 cx = SAMPLE_TEXTURE2D(_NoisePackB, sampler_NoisePackB, p.yz * st + drift);
                half4 cy = SAMPLE_TEXTURE2D(_NoisePackB, sampler_NoisePackB, p.xz * st + drift * float2(0.87, -0.79));
                half4 cz = SAMPLE_TEXTURE2D(_NoisePackB, sampler_NoisePackB, p.xy * st + drift * float2(-0.75, 0.93));
                return cx * (half)w.x + cy * (half)w.y + cz * (half)w.z;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float3 nOS = (dot(IN.normalOS, IN.normalOS) > 1e-6)
                    ? normalize(IN.normalOS)
                    : float3(0.0, 1.0, 0.0);
                float r0 = length(posOS);
                float3 radialDir = (r0 > 0.0001) ? (posOS / r0) : nOS;
                float3 triW = ComputeTriplanarWeights(nOS);

                float dissolve = saturate(_Dissolve);
                float t = _Time.y * _ScrollSpeed;

                // Two-octave scrolling billow noise from _NoisePackA.r (seam-free triplanar)
                float oct1 = SampleNoiseAR_Lod(radialDir * 1.15, triW, float2(t * 0.18, -t * 0.14));
                float3 warpedDir = radialDir * 2.45 + float3(oct1 - 0.5, -(oct1 - 0.5) * 0.85, (oct1 - 0.5) * 0.72) * 0.32;
                float oct2 = SampleNoiseAR_Lod(warpedDir, triW, float2(-t * 0.31, t * 0.24));
                float billow = saturate(oct1 * 0.65 + oct2 * 0.35);

                // Asymmetric puffing: outward rounded plumes bulge harder than tucked valleys
                float signedBillow = (billow - 0.42) * 1.85;
                float lifecycleScale = 0.78 + 0.42 * sin(saturate(dissolve * 1.15) * 3.14159265) + 0.20 * dissolve;
                float safeR = max(r0, 0.1);
                float disp = signedBillow * _DisplaceStrength * lifecycleScale * safeR;
                disp = clamp(disp, -0.35 * safeR, 0.95 * safeR);
                posOS += nOS * disp;

                float3 posWS = TransformObjectToWorld(posOS);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.radialDir = radialDir;
                OUT.normalOS = nOS;
                OUT.normalWS = normalize(TransformObjectToWorldNormal(nOS));
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.vertBillow = billow;

                float3 camOS = TransformWorldToObject(GetCameraPositionWS());
                float maxShellR = safeR * (1.0 + max(0.0, _DisplaceStrength) * 1.25) * 1.08;
                OUT.camInside = (dot(camOS, camOS) <= maxShellR * maxShellR) ? 1.0 : 0.0;
                OUT.fogFactor = (half)ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float dissolve = saturate(_Dissolve);
                if (dissolve >= 0.999) discard;

                float3 nOS = normalize(IN.normalOS);
                float3 triW = ComputeTriplanarWeights(nOS);
                float t = _Time.y * _ScrollSpeed;

                float3 pBase = normalize(IN.radialDir) * 1.75;

                // _NoisePackA: R = domain-warped fBM, A = soft Perlin erosion dissolve
                half4 packA1 = SamplePackA_Triplanar(pBase, triW, float2(t * 0.14, -t * 0.19));
                // _NoisePackB: RG = curl flowmap (0.5 neutral), B = ridged plasma, A = wispy smoke
                half4 packB1 = SamplePackB_Triplanar(pBase * 1.25 + float3((float)packA1.r - 0.5, 0.5 - (float)packA1.r, 0.0) * 0.24, triW, float2(-t * 0.17, -t * 0.23));

                // Curl warp stays zero when fallback gray (0.5, 0.5) is bound
                float2 curlWarp = ((float2)packB1.rg - 0.5) * 0.16;
                half4 packA2 = SamplePackA_Triplanar(pBase * 2.10 + float3(curlWarp.x, curlWarp.y, -curlWarp.x), triW, float2(-t * 0.22, t * 0.16) + curlWarp);
                half4 packB2 = SamplePackB_Triplanar(pBase * 2.35 + float3(-curlWarp.y, curlWarp.x, curlWarp.y), triW, float2(t * 0.25, -t * 0.13) - curlWarp * 0.75);

                half fbmTurb = saturate(packA1.r * 0.62h + packA2.r * 0.38h);
                half erosionBase = saturate(packA1.a * 0.62h + packA2.a * 0.38h);
                half ridged = saturate(packB1.b * 0.68h + packB2.b * 0.32h);

                float3 nWS = normalize(IN.normalWS);
                float3 vWS = normalize(IN.viewDirWS);
                float rawNdv = dot(nWS, vWS);
                half ndv = saturate((half)abs(rawNdv));
                half rim = pow(max(1.0h - ndv, 0.0001h), max(0.5h, _RimPower));

                // Heat model: blazing white-hot inner core & ridged cracks pushing through cooler billowing soot tips
                half coreWeight = lerp(0.55h, 1.0h, ndv);
                half crackGlow = smoothstep(0.18h, 0.88h, ridged) * 0.42h;
                half coolBias = (half)dissolve * 0.92h;
                half billowCool = ((half)IN.vertBillow - 0.35h) * 0.30h * smoothstep(0.08h, 0.55h, (half)dissolve);
                half rimCool = rim * (0.28h + 0.26h * (half)dissolve);
                half flashBoost = 0.28h * (1.0h - smoothstep(0.0h, 0.38h, (half)dissolve));

                half heat = saturate(
                    coreWeight * 0.56h
                    + fbmTurb * 0.34h
                    + crackGlow
                    - billowCool
                    - rimCool
                    - coolBias
                    + flashBoost
                );

                // Sample LUT atlas row (default V=0.875 selects Strip 0: Core Burst / Explosion)
                float lutRow = saturate(_LutRowV * _LutTex_ST.y + _LutTex_ST.w);
                half3 lutColor = SAMPLE_TEXTURE2D(_LutTex, sampler_LutTex, float2(saturate((float)heat), lutRow)).rgb * _Color.rgb;
                half3 edgeTint = SAMPLE_TEXTURE2D(_LutTex, sampler_LutTex, float2(saturate((float)heat + 0.32), lutRow)).rgb * _Color.rgb;

                half glowIntensity = max(0.0h, _GlowIntensity);
                half hdrMult = lerp(0.95h, glowIntensity, pow(max(heat, 0.0001h), 1.45h));
                half3 fireRgb = lutColor * hdrMult;

                // Dark volumetric soot with backlit ember glow on grazing rims and thin crevices
                half emberRim = pow(max(rim, 0.0001h), 1.35h) * smoothstep(0.10h, 0.45h, ridged) * (1.0h - smoothstep(0.65h, 0.96h, (half)dissolve));
                half3 sootRgb = _SootColor.rgb * (0.72h + 0.48h * (half)IN.vertBillow)
                    + edgeTint * (emberRim * glowIntensity * 0.52h);

                half sootToFire = smoothstep(0.06h, 0.34h, heat);
                half3 finalRgb = lerp(sootRgb, fireRgb, sootToFire);

                // Early detonation Fresnel shock-heat rim
                half earlyRimFlash = rim * (1.0h - smoothstep(0.05h, 0.50h, (half)dissolve)) * (0.45h + 0.55h * ridged);
                finalRgb += edgeTint * (earlyRimFlash * glowIntensity * 0.40h);

                // Clean erosion field from _NoisePackA.a + _NoisePackB.b breakup
                half erosionNoise = saturate(erosionBase * 0.72h + ridged * 0.28h);
                const half soft = 0.16h;
                half threshold = (half)dissolve * (1.0h + soft * 2.0h) - soft;
                half dissolveMask = smoothstep(threshold - soft, threshold + soft, erosionNoise);

                // Incandescent ember rim tracing tearing dissolve holes
                half dissolveEdge = (1.0h - smoothstep(0.0h, 0.18h, abs(erosionNoise - threshold)))
                    * smoothstep(0.06h, 0.25h, (half)dissolve)
                    * (1.0h - smoothstep(0.75h, 0.98h, (half)dissolve));
                finalRgb += edgeTint * (dissolveEdge * glowIntensity * 0.65h);

                // Organic silhouette feather + backface suppression (allows flying straight inside explosion)
                half silhouetteErode = smoothstep(0.02h, 0.36h, ndv + (erosionBase - 0.45h) * 0.48h);
                half frontFade = (IN.camInside > 0.5)
                    ? 1.0h
                    : smoothstep(-0.22h, 0.14h, (half)rawNdv);
                half endTail = 1.0h - smoothstep(0.84h, 0.995h, (half)dissolve);

                half alpha = saturate(silhouetteErode * dissolveMask * endTail * frontFade * _Alpha);
                clip(alpha - 0.004h);

                finalRgb = MixFog(finalRgb, IN.fogFactor);
                return half4(finalRgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
