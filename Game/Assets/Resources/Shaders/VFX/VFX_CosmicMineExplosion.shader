Shader "PlanetDiscover/VFX/CosmicMineExplosion"
{
    Properties
    {
        _NoiseTex ("3D Fireball Turbulence Noise", 2D) = "white" {}
        _Progress ("Explosion Timeline (0..1)", Range(0.0, 1.0)) = 0.0
        _Displacement ("Organic Billow Displacement", Range(0.0, 0.55)) = 0.24
        _SwirlSpeed ("Plasma Swirl Speed", Float) = 2.6
        _Intensity ("HDR Ignition Brightness", Range(0.5, 4.0)) = 2.15
        _EdgeSoftness ("Fresnel Silhouette Edge Softness", Range(0.05, 0.65)) = 0.26
        _Alpha ("Global Alpha", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+35"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VFX_CosmicMineExplosion"
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 posOS       : TEXCOORD0;
                float3 normalOS    : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float3 viewDirWS   : TEXCOORD3;
                float  camInside   : TEXCOORD4;
            };

            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseTex_ST;
                float _Progress;
                float _Displacement;
                float _SwirlSpeed;
                half _Intensity;
                half _EdgeSoftness;
                half _Alpha;
            CBUFFER_END

            half SampleTriplanarR(float3 p, float3 w, float2 drift)
            {
                half cx = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p.yz + drift).r;
                half cy = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p.xz + drift * float2(-0.82, 0.94)).r;
                half cz = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p.xy + drift * float2(0.91, -0.76)).r;
                return cx * (half)w.x + cy * (half)w.y + cz * (half)w.z;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float3 nOS = normalize(IN.normalOS);
                float r0 = length(posOS);
                float3 radialDir = (r0 > 0.0001) ? (posOS / r0) : nOS;
                float p = saturate(_Progress);
                float t = _Time.y * _SwirlSpeed;

                // Multi-octave organic billowing turbulence during expansion, tapering down into a tight black sphere at the end
                float billowEnv = sin(saturate(p / 0.88) * 3.14159265);
                float wave1 = sin(posOS.x * 7.5 + t * 2.4) * cos(posOS.y * 6.8 - t * 2.1);
                float wave2 = sin(posOS.z * 9.2 + t * 3.1 + posOS.x * 4.0) * 0.65;
                float wave3 = cos((posOS.x - posOS.y + posOS.z) * 11.5 - t * 3.8) * 0.35;
                float waveNorm = (wave1 + wave2 + wave3) * 0.5;
                float disp = clamp(waveNorm * _Displacement * billowEnv * r0, -0.20 * r0, 0.32 * r0);
                float displacedR = max(0.18, r0 + disp);
                posOS = radialDir * displacedR;

                float3 posWS = TransformObjectToWorld(posOS);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.posOS = radialDir;
                OUT.normalOS = nOS;
                OUT.normalWS = normalize(TransformObjectToWorldNormal(nOS));
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                float3 camOS = TransformWorldToObject(GetCameraPositionWS());
                float maxShellR = max(r0 * (1.0 + min(max(0.0, _Displacement), 0.32)), 0.18) * 1.04;
                OUT.camInside = (dot(camOS, camOS) <= maxShellR * maxShellR) ? 1.0 : 0.0;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float p = saturate(_Progress);
                if (p >= 0.998) discard;

                float3 nOS = normalize(IN.normalOS);
                float3 a2 = nOS * nOS;
                float3 triW = a2 * a2;
                triW /= max(triW.x + triW.y + triW.z, 0.0001);

                float t = _Time.y * _SwirlSpeed * 0.22;
                float3 sampleP = IN.posOS * 2.15;
                half n1 = SampleTriplanarR(sampleP, triW, float2(t, -t * 0.72));
                half n2 = SampleTriplanarR(sampleP * 1.85 + float3((float)n1 * 0.35, -(float)n1 * 0.25, (float)n1 * 0.20), triW, float2(-t * 1.18, t * 0.95));
                half turb = saturate(n1 * 0.60h + n2 * 0.56h);

                float3 nWS = normalize(IN.normalWS);
                float3 vWS = normalize(IN.viewDirWS);
                float rawNdv = dot(nWS, vWS);

                // Smooth Fresnel silhouette fade replaces the hard rawNdv < 0 discard cliff on displaced billowing lobes
                half edgeSoft = max(0.05h, _EdgeSoftness);
                half frontFade = (IN.camInside > 0.5)
                    ? 1.0h
                    : smoothstep(-edgeSoft * 0.35h, edgeSoft, (half)rawNdv);
                half ndv = saturate((half)abs(rawNdv));
                half rim = pow(max(1.0h - ndv, 0.0001h), 2.3h);

                // ORGANIC NON-ROBOTIC PHASE AGE:
                // Turbulence & viewing angle stagger the transition so green veins crawl through red flames,
                // then purple eddies swallow emerald pockets, deepening into dark void purple -> tiny pitch-black pinch!
                float stagger = ((float)turb - 0.5) * 0.26 + ((float)rim - 0.35) * 0.14;
                float localAge = saturate(p * 1.14 - 0.06 + stagger * (1.0 - smoothstep(0.84, 0.98, p)));

                // Exact chromatic singularity progression preserved:
                // 0.00..0.24: Blazing Crimson Red (with hot white-scarlet core cracks)
                // 0.24..0.50: Toxic Emerald Green transmutation
                // 0.50..0.72: Electric Ultraviolet Purple
                // 0.72..0.88: Deep Void Dark Purple
                // 0.88..1.00: Tiny Pitch-Black Singularity Core -> Smooth Vanish
                half3 cHotCore   = half3(3.60h, 0.85h, 0.42h);
                half3 cRed       = half3(2.85h, 0.18h, 0.08h);
                half3 cGreen     = half3(0.24h, 2.75h, 0.52h);
                half3 cPurple    = half3(1.55h, 0.26h, 2.85h);
                half3 cDarkPurp  = half3(0.22h, 0.03h, 0.36h);
                half3 cBlackCore = half3(0.012h, 0.004h, 0.020h);

                half3 col = lerp(cHotCore, cRed, (half)smoothstep(0.00, 0.16, localAge));
                col = lerp(col, cGreen, (half)smoothstep(0.18, 0.42, localAge));
                col = lerp(col, cPurple, (half)smoothstep(0.44, 0.68, localAge));
                col = lerp(col, cDarkPurp, (half)smoothstep(0.68, 0.85, localAge));
                col = lerp(col, cBlackCore, (half)smoothstep(0.84, 0.94, localAge));

                // Luminous turbulent veins while burning (Red/Green/Purple), cooling into a razor dark-violet rim on the tiny black orb
                half burnHeat = 1.0h - (half)smoothstep(0.72, 0.92, localAge);
                half veinBoost = (0.72h + 0.75h * turb) * lerp(1.0h, _Intensity, burnHeat);
                half3 finalRgb = col * veinBoost;

                // Subtle dying violet event-horizon rim around the shrinking black core so it stays visible against deep space
                half blackPhase = (half)smoothstep(0.76, 0.92, p) * (1.0h - (half)smoothstep(0.92, 1.0, p));
                finalRgb += half3(0.55h, 0.12h, 0.95h) * pow(max(1.0h - ndv, 0.0001h), 3.4h) * blackPhase * 1.45h;

                // Smooth organic alpha: full fiery body -> turbulent smoke dissolution -> crisp tiny black pinch -> vanish!
                half bodyMask = smoothstep(0.04h, 0.36h, ndv + turb * 0.35h);
                half lateCoreMask = smoothstep(0.08h, 0.42h, ndv);
                half finalFade = 1.0h - (half)smoothstep(0.90, 1.0, p);
                half edgeErode = lerp(bodyMask, lateCoreMask, (half)smoothstep(0.74, 0.90, p));
                half alpha = saturate(edgeErode * frontFade * (0.76h + 0.24h * turb) * finalFade * _Alpha);

                return half4(finalRgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
