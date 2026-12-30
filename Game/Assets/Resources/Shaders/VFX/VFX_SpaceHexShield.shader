Shader "PlanetDiscover/VFX/SpaceHexShield"
{
    Properties
    {
        _HexTex ("Hex Lattice Texture", 2D) = "white" {}
        [HDR] _Color ("Shield Color HDR", Color) = (0.18, 1.45, 2.40, 1.0)
        [HDR] _ImpactColor ("Impact Flash HDR", Color) = (3.40, 2.40, 1.00, 1.0)
        [HDR] _DistressColor ("Low-Shield Crackle HDR", Color) = (3.60, 0.68, 0.35, 1.0)
        _FresnelPower ("Fresnel Rim Power", Range(0.8, 6.0)) = 2.3
        _HexTiling ("Hex Tiling", Float) = 6.0
        _ProceduralHexStrength ("Procedural Hex Edge Boost", Range(0.0, 1.0)) = 0.42
        _ImpactFlash ("Impact Flash (0..1)", Range(0.0, 1.0)) = 0.0
        _Alpha ("Global Alpha", Range(0.0, 1.0)) = 0.88
        _IntersectionWidth ("Hull Intersection Glow Width (m)", Range(0.05, 6.0)) = 1.35
        _IntersectionIntensity ("Hull Intersection Glow HDR", Range(0.0, 4.0)) = 1.65
        _LowShieldRatio ("Low Shield Distress Ratio (0=Full, 1=Critical)", Range(0.0, 1.0)) = 0.0
        _ImpactPointsInLocalSpace ("Impact Space (1=Local, 0=World)", Float) = 1.0
        _ImpactPoint0 ("Impact Ripple 0 (xyz=Hit, w=Age01)", Vector) = (0, 0, 0, 0)
        _ImpactPoint1 ("Impact Ripple 1 (xyz=Hit, w=Age01)", Vector) = (0, 0, 0, 0)
        _ImpactPoint2 ("Impact Ripple 2 (xyz=Hit, w=Age01)", Vector) = (0, 0, 0, 0)
        _ImpactPoint3 ("Impact Ripple 3 (xyz=Hit, w=Age01)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VFX_SpaceHexShield"
            Blend SrcAlpha One
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS    : TEXCOORD0;
                float3 viewDirWS   : TEXCOORD1;
                float3 normalOS    : TEXCOORD2;
                float3 posOS       : TEXCOORD3;
                float3 posWS       : TEXCOORD4;
                float3 centerWS    : TEXCOORD5;
                float4 screenPos   : TEXCOORD6;
                float  eyeDepth    : TEXCOORD7;
            };

            TEXTURE2D(_HexTex);
            SAMPLER(sampler_HexTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _HexTex_ST;
                half4 _Color;
                half4 _ImpactColor;
                half4 _DistressColor;
                half _FresnelPower;
                float _HexTiling;
                half _ProceduralHexStrength;
                half _ImpactFlash;
                half _Alpha;
                float _IntersectionWidth;
                half _IntersectionIntensity;
                half _LowShieldRatio;
                float _ImpactPointsInLocalSpace;
                float4 _ImpactPoint0;
                float4 _ImpactPoint1;
                float4 _ImpactPoint2;
                float4 _ImpactPoint3;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // Sharp seamless procedural hex edge distance (0 on border, >0 inside cell)
            float HexEdge(float2 uv)
            {
                const float2 s = float2(1.0, 1.7320508);
                float2 h = s * 0.5;
                float2 a = frac(uv / s) * s - h;
                float2 b = frac((uv - h) / s) * s - h;
                float2 gv = dot(a, a) < dot(b, b) ? a : b;
                float2 p = abs(gv);
                float d = max(dot(p, normalize(s)), p.x);
                return smoothstep(0.41, 0.495, d);
            }

            half SampleTriplanarHex(float3 p, float3 w, float2 scroll)
            {
                half4 sx = SAMPLE_TEXTURE2D(_HexTex, sampler_HexTex, p.yz + scroll);
                half4 sy = SAMPLE_TEXTURE2D(_HexTex, sampler_HexTex, p.xz + scroll * float2(-0.8, 0.9));
                half4 sz = SAMPLE_TEXTURE2D(_HexTex, sampler_HexTex, p.xy + scroll * float2(0.9, -0.7));
                half tx = max(sx.r, sx.a) * (half)w.x + max(sy.r, sy.a) * (half)w.y + max(sz.r, sz.a) * (half)w.z;

                float px = HexEdge(p.yz * 1.35 + scroll * 0.4);
                float py = HexEdge(p.xz * 1.35 + scroll * 0.4);
                float pz = HexEdge(p.xy * 1.35 + scroll * 0.4);
                half procHex = (half)(px * w.x + py * w.y + pz * w.z);

                return saturate(lerp(tx, max(tx * 0.72h, procHex), _ProceduralHexStrength));
            }

            // Returns (shockRingEnergy, hexCellHighlight) for one localized expanding impact slot
            float2 EvalImpactRipple(float3 surfDir, float4 impactPt, float3 centerWS, half hexVal)
            {
                float age = impactPt.w;
                if (age <= 0.001 || age >= 0.999) return float2(0.0, 0.0);

                float3 refVec = _ImpactPointsInLocalSpace > 0.5 ? impactPt.xyz : (impactPt.xyz - centerWS);
                float refLen = length(refVec);
                if (refLen < 0.0001) return float2(0.0, 0.0);

                float3 hitDir = refVec / refLen;
                // Geodesic chord distance (scale-invariant on fighters, corvettes, and 175m motherships)
                float dist = length(surfDir - hitDir);
                float radius = age * 1.15;
                float ringWidth = 0.08 + age * 0.09;
                float fade = (1.0 - age);
                fade *= fade;

                float ring = exp(-pow((dist - radius) / max(0.02, ringWidth), 2.0)) * fade;
                float epicenter = exp(-dist * dist * 16.0) * saturate(1.0 - age * 2.4);
                float hexWave = ring * (0.45 + 1.25 * (float)hexVal) + epicenter * (0.85 + 0.65 * (float)hexVal);
                return float2(ring * 0.65 + epicenter * 0.85, hexWave);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 centerWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float4 posHCS = TransformWorldToHClip(posWS);
                OUT.positionHCS = posHCS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.normalOS = IN.normalOS;
                OUT.posOS = IN.positionOS.xyz;
                OUT.posWS = posWS;
                OUT.centerWS = centerWS;
                OUT.screenPos = ComputeScreenPos(posHCS);
                OUT.eyeDepth = -TransformWorldToView(posWS).z;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                half fresnel = pow(max(saturate(1.0h - abs(dot(n, v))), 0.0001h), _FresnelPower);

                // Seamless triplanar hex lattice (zero equirectangular pole pinching)
                float3 nOS = normalize(IN.normalOS + float3(0.0, 1e-5, 0.0));
                float3 a2 = nOS * nOS;
                float3 triW = a2 * a2;
                triW /= max(triW.x + triW.y + triW.z, 0.0001);

                float t = _Time.y;
                float3 triPos = IN.posOS * _HexTiling;
                half hex = SampleTriplanarHex(triPos, triW, float2(t * 0.05, -t * 0.035));

                // Travelling scanwave pulse across the shield hull (full float for _Time.y)
                float scanSin = sin(IN.posOS.z * 8.0 - t * 5.2) * 0.5 + 0.5;
                half scan = pow(max(saturate((half)scanSin), 0.0001h), 6.0h);

                // 4 localized expanding impact shockwave ripples (SRP-Batcher safe individual float4s)
                float3 surfVec = _ImpactPointsInLocalSpace > 0.5 ? IN.posOS : (IN.posWS - IN.centerWS);
                float3 surfDir = normalize(surfVec + float3(0.0, 0.0, 1e-5));
                float2 imp = EvalImpactRipple(surfDir, _ImpactPoint0, IN.centerWS, hex)
                           + EvalImpactRipple(surfDir, _ImpactPoint1, IN.centerWS, hex)
                           + EvalImpactRipple(surfDir, _ImpactPoint2, IN.centerWS, hex)
                           + EvalImpactRipple(surfDir, _ImpactPoint3, IN.centerWS, hex);
                half rippleGlow = (half)saturate(imp.x + imp.y * 0.85);
                half rippleFlash = (half)saturate(imp.y);

                // Soft depth-buffer intersection rim glow where ship hull/objects pierce shield
                half intersectGlow = 0.0h;
                if (max(_ScaledScreenParams.x, 1.0) > 8.0 && _IntersectionIntensity > 0.001h)
                {
                    float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                    float rawDepth = SampleSceneDepth(screenUV);
                    if (rawDepth > 0.0 && rawDepth < 1.0)
                    {
                        float sceneDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                        float depthDiff = sceneDepth - IN.eyeDepth;
                        if (depthDiff > -0.15 && depthDiff < _IntersectionWidth)
                        {
                            float rim = 1.0 - smoothstep(0.0, max(0.05, _IntersectionWidth), max(0.0, depthDiff));
                            intersectGlow = (half)(rim * rim) * _IntersectionIntensity * (0.75h + 0.55h * hex);
                        }
                    }
                }

                // Subtle low-shield electric distress crackle arcs
                half lowRatio = saturate(_LowShieldRatio);
                half crackle = 0.0h;
                if (lowRatio > 0.01h)
                {
                    float stepT = floor(t * 24.0);
                    float arcN1 = Noise2D(IN.posOS.xy * 9.5 + float2(stepT * 0.73, t * 2.4));
                    float arcN2 = Noise2D(IN.posOS.yz * 11.2 - float2(t * 3.1, stepT * 0.51));
                    float bolt = smoothstep(0.08, 0.0, abs(arcN1 - 0.5)) * smoothstep(0.25, 0.85, arcN2);
                    float flicker = 0.45 + 0.55 * Hash21(float2(stepT, 17.3));
                    crackle = (half)(bolt * flicker) * lowRatio * (0.55h + 1.15h * hex);
                }

                half mask = saturate(
                    fresnel * 0.90h
                    + hex * (0.20h + 0.76h * fresnel)
                    + scan * 0.28h
                    + _ImpactFlash * (0.50h + hex * 0.45h)
                    + rippleGlow * 0.95h
                    + intersectGlow * 0.85h
                    + crackle * 0.90h);

                half3 baseRgb = lerp(_Color.rgb, _ImpactColor.rgb, saturate(_ImpactFlash * 0.82h + scan * 0.22h + rippleFlash * 0.95h));
                baseRgb = lerp(baseRgb, _DistressColor.rgb, saturate(crackle * 0.88h + lowRatio * fresnel * 0.24h));

                half3 rgb = baseRgb * (0.68h + 0.65h * hex + _ImpactFlash * 1.35h + rippleFlash * 1.65h + intersectGlow * 1.10h)
                          + _DistressColor.rgb * (crackle * 1.85h);
                half alpha = saturate(mask * _Alpha);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
