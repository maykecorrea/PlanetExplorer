Shader "PlanetDiscover/VFX/CosmicPortalVortex"
{
    Properties
    {
        [HDR] _DeepColor ("Deep Abyss Core Color", Color) = (0.04, 0.02, 0.14, 1.0)
        [HDR] _SwirlPrimary ("Primary Vortex Color", Color) = (0.48, 0.16, 1.00, 1.0)
        [HDR] _SwirlSecondary ("Secondary Energy Filaments", Color) = (0.14, 0.86, 1.00, 1.0)
        [HDR] _RimGold ("Rim Runic Accent", Color) = (0.98, 0.78, 0.36, 1.0)
        _SwirlSpeed ("Swirl Angular Speed", Range(0.1, 4.0)) = 1.15
        _InwardFlow ("Inward Pull Speed", Range(0.1, 3.0)) = 0.75
        _Turbulence ("Plasma Turbulence", Range(0.1, 2.0)) = 0.85
        _Intensity ("Global Glow Intensity", Range(0.2, 3.0)) = 1.28
        _EdgeSoftness ("Arch Boundary Feather", Range(0.04, 0.45)) = 0.16
        _ArchMode ("Shape (0=Archway, 1=Oval)", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+15"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "CosmicPortalVortexForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _SwirlPrimary;
                half4 _SwirlSecondary;
                half4 _RimGold;
                float _SwirlSpeed;
                float _InwardFlow;
                float _Turbulence;
                float _Intensity;
                float _EdgeSoftness;
                float _ArchMode;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 posOS      : TEXCOORD1;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(234.34, 435.345));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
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

            float PortalFbm(float2 p)
            {
                float sum = 0.0;
                float amp = 0.52;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                sum += amp * ValueNoise(p);
                p = mul(rot, p) * 2.04 + float2(3.1, 7.4);
                amp *= 0.50;
                sum += amp * ValueNoise(p);
                p = mul(rot, p) * 2.07 + float2(9.2, 1.8);
                amp *= 0.50;
                sum += amp * ValueNoise(p);
                p = mul(rot, p) * 2.03 + float2(5.5, 6.1);
                amp *= 0.45;
                sum += amp * ValueNoise(p);
                return sum;
            }

            // Smooth arch SDF: uv in [0,1]x[0,1] -> returns <= 0 inside the stone arch silhouette, > 0 outside.
            // Eliminates 100% of square quad corners!
            float ComputeArchSdf(float2 uv)
            {
                if (_ArchMode > 0.5)
                {
                    float2 q = (uv - 0.5) * 2.0;
                    return length(q) - 0.96;
                }
                // Lower half: vertical columns (-0.94..+0.94), upper half (uv.y > 0.54): semicircular arch crown!
                float x = (uv.x - 0.5) * 2.0; // -1..1
                float y = uv.y;               // 0 (floor) .. 1 (arch keystone)
                float springY = 0.56;
                float sideDist = abs(x) - 0.92;
                float bottomDist = 0.02 - y;

                if (y <= springY)
                {
                    return max(sideDist, bottomDist);
                }
                float2 archP = float2(x / 0.92, (y - springY) / (0.97 - springY));
                return length(archP) - 1.0;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float t = _Time.y;
                float3 p = IN.positionOS.xyz;
                // Gentle living dimensional ripple in local Z (depth breathing inside the archway)
                float2 c = (IN.uv - 0.5) * 2.0;
                float r = length(c);
                float ripple = sin(r * 7.5 - t * 2.8) * 0.045 * saturate(1.0 - r * 0.85);
                p.z += ripple;

                OUT.posOS = p;
                OUT.positionCS = TransformObjectToHClip(p);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y;
                float2 uv = IN.uv;

                // 1. Clean arch silhouette mask (zero hard square corners anywhere!)
                float sdf = ComputeArchSdf(uv);
                float feather = max(0.03, _EdgeSoftness);
                float shapeMask = 1.0 - smoothstep(-feather, 0.01, sdf);
                // Soft floor mist fade so the bottom edge melts naturally into the stone threshold
                float floorFade = smoothstep(0.0, 0.11, uv.y);
                shapeMask *= floorFade;
                if (shapeMask <= 0.004) discard;

                // 2. Polar vortex coordinates centered slightly below arch crown
                float2 centered = float2((uv.x - 0.5) * 1.82, (uv.y - 0.46) * 2.18);
                float r = length(centered);
                float angle = atan2(centered.y, centered.x);

                // 3. Dual counter-rotating logarithmic spiral warp + domain-warped cosmic nebula FBM
                float twistA = angle + 3.4 * log(max(r, 0.045)) - t * _SwirlSpeed;
                float twistB = angle - 2.2 * log(max(r, 0.060)) + t * (_SwirlSpeed * 0.68);

                float2 warpUvA = float2(cos(twistA), sin(twistA)) * (r * 2.35 + 0.35) - float2(t * _InwardFlow * 0.28, -t * _InwardFlow * 0.22);
                float2 warpUvB = float2(cos(twistB), sin(twistB)) * (r * 3.10 + 0.50) + float2(t * _InwardFlow * 0.35, t * _InwardFlow * 0.19);

                float nA = PortalFbm(warpUvA * (1.35 + _Turbulence * 0.45));
                float nB = PortalFbm(warpUvB * (1.85 + _Turbulence * 0.35) + float2(nA * 1.4, -nA * 1.1));

                // Swirling spiral ribbons pulled smoothly inward toward the event horizon
                float spiralArm1 = 0.5 + 0.5 * sin(angle * 3.0 + r * 8.2 - t * (_SwirlSpeed * 2.2) + nA * 3.8);
                float spiralArm2 = 0.5 + 0.5 * sin(angle * 5.0 - r * 6.4 + t * (_SwirlSpeed * 1.5) + nB * 3.2);
                float filaments = pow(max(saturate(spiralArm1 * 0.65 + spiralArm2 * 0.35), 1e-4), 2.1) * lerp(0.55, 1.25, nB);

                // 4. Event-horizon abyssal core + bright cyan accretion ring around core
                float coreDarkness = smoothstep(0.06, 0.44, r + (nA - 0.5) * 0.08);
                float ringD = (r - 0.36) * 5.4;
                float accretionRing = exp(-(ringD * ringD)) * (0.75 + 0.45 * nB);

                // 5. Arch boundary luminous rim energy (hugs the stone arch opening cleanly!)
                float rimBand = smoothstep(-feather * 2.2, -feather * 0.25, sdf) * shapeMask;
                float rimShimmer = 0.72 + 0.28 * sin(angle * 6.0 + t * 3.2 + nA * 4.0);

                // 6. Subtle starlight motes swirling inside the deep cosmic void
                float starField = pow(max(saturate(ValueNoise(warpUvB * 9.5 + float2(0.0, t * 0.6))), 1e-4), 12.0) * 1.8;

                // 7. Rich layered color composition
                float pulse = 0.90 + 0.10 * sin(t * 2.3);
                half3 col = _DeepColor.rgb * (0.65 + 0.55 * nA);
                col = lerp(col, _SwirlPrimary.rgb * (0.85 + 0.75 * nA), saturate(coreDarkness * 0.85 + filaments * 0.45));
                col += _SwirlSecondary.rgb * (filaments * 0.78 + accretionRing * 0.95 + starField * 0.65);
                col += _RimGold.rgb * (rimBand * rimShimmer * 0.62 + accretionRing * 0.24);

                col *= (_Intensity * pulse);

                // Alpha: rich translucent nebula body (more opaque in swirling bands & dark core, feathered softly at arch rim)
                float bodyAlpha = lerp(0.76, 0.96, saturate(filaments * 0.55 + accretionRing * 0.55 + (1.0 - coreDarkness) * 0.45));
                float finalAlpha = saturate(bodyAlpha * shapeMask + rimBand * 0.35);

                return half4(col, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
