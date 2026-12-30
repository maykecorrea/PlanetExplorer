Shader "PlanetDiscover/Environment/PlanetCloudLayer"
{
    Properties
    {
        _CloudMap ("Cloud Layer (A = coverage)", 2D) = "black" {}
        _CloudTint ("Cloud Tint", Color) = (1.0, 1.0, 1.0, 1.0)
        _Opacity ("Cloud Opacity", Range(0.0, 1.0)) = 0.92
        _Speed ("Cloud Scroll Speed", Range(-0.1, 0.1)) = 0.0
        _SunWorldPos ("Sun World Position (XYZ)", Vector) = (0.0, 0.0, 0.0, 1.0)
        _SunDir ("Sun Direction Override (XYZ, W=1 Active)", Vector) = (0.0, 0.0, 0.0, 0.0)
        _Ambient ("Night Ambient", Range(0.0, 0.35)) = 0.12
        _PlanetCenter ("Planet Center (World, W=1 Active)", Vector) = (0.0, 0.0, 0.0, 0.0)
        _CloudTiling ("Cloud UV Tiling (XY)", Vector) = (1.0, 1.0, 0.0, 0.0)
        _BumpStrength ("Cloud Relief Bump Strength", Range(0.0, 3.0)) = 1.35
        _SelfShadowStrength ("Directional Self-Shadow Strength", Range(0.0, 1.0)) = 0.62
        _SilverLiningStrength ("Mie Silver-Lining Scatter", Range(0.0, 2.5)) = 1.05
        _AnisotropyG ("Mie Forward Scatter g", Range(0.0, 0.92)) = 0.68
        _RingNormal ("Ring Plane Normal (XYZ, W=1 World)", Vector) = (0.0, 1.0, 0.0, 0.0)
        _RingInnerRadius ("Ring Inner Radius (World)", Float) = 0.0
        _RingOuterRadius ("Ring Outer Radius (World)", Float) = 0.0
        _RingShadowStrength ("Ring Shadow Strength", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+4"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "PD_PlanetCloudLayer_Forward"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_CloudMap); SAMPLER(sampler_CloudMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _CloudTint;
                half _Opacity;
                half _Speed;
                float4 _SunWorldPos;
                float4 _SunDir;
                half _Ambient;
                float4 _PlanetCenter;
                float4 _CloudTiling;
                half _BumpStrength;
                half _SelfShadowStrength;
                half _SilverLiningStrength;
                half _AnisotropyG;
                float4 _RingNormal;
                float _RingInnerRadius;
                float _RingOuterRadius;
                half _RingShadowStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 posWS : TEXCOORD0;
                float3 posOS : TEXCOORD1;
            };

            float PD_CloudHash31(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float PD_CloudNoise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = PD_CloudHash31(i + float3(0.0, 0.0, 0.0));
                float n100 = PD_CloudHash31(i + float3(1.0, 0.0, 0.0));
                float n010 = PD_CloudHash31(i + float3(0.0, 1.0, 0.0));
                float n110 = PD_CloudHash31(i + float3(1.0, 1.0, 0.0));
                float n001 = PD_CloudHash31(i + float3(0.0, 0.0, 1.0));
                float n101 = PD_CloudHash31(i + float3(1.0, 0.0, 1.0));
                float n011 = PD_CloudHash31(i + float3(0.0, 1.0, 1.0));
                float n111 = PD_CloudHash31(i + float3(1.0, 1.0, 1.0));
                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
            }

            half EvaluateRingShadow(float3 posWS, float3 L)
            {
                if (_RingShadowStrength <= 0.001h || _RingOuterRadius <= _RingInnerRadius + 0.001)
                    return 1.0h;

                float3 pCenter = _PlanetCenter.w > 0.5 ? _PlanetCenter.xyz : TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float3 rawN = _RingNormal.xyz;
                if (dot(rawN, rawN) < 1e-5) rawN = float3(0.0, 1.0, 0.0);
                float3 ringN = _RingNormal.w > 0.5 ? normalize(rawN) : normalize(TransformObjectToWorldNormal(rawN));

                float denom = dot(L, ringN);
                if (abs(denom) < 1e-4)
                    return 1.0h;

                float t = dot(pCenter - posWS, ringN) / denom;
                if (t <= 0.0)
                    return 1.0h;

                float r = length((posWS + L * t) - pCenter);
                float uRing = (r - _RingInnerRadius) / max(_RingOuterRadius - _RingInnerRadius, 1e-4);
                if (uRing <= 0.0 || uRing >= 1.0)
                    return 1.0h;

                float edgeFade = smoothstep(0.0, 0.04, uRing) * smoothstep(0.0, 0.04, 1.0 - uRing);
                float density = 0.02;
                if (uRing < 0.22)
                    density = lerp(0.10, 0.36, smoothstep(0.03, 0.22, uRing));
                else if (uRing < 0.56)
                    density = 0.72 + 0.24 * sin(saturate((uRing - 0.22) / 0.34) * 3.14159265);
                else if (uRing < 0.635)
                    density = lerp(0.32, 0.04, saturate(min(uRing - 0.56, 0.635 - uRing) / 0.015));
                else if (uRing < 0.895)
                    density = lerp(0.66, 0.42, saturate((uRing - 0.635) / 0.26) * 0.7);
                else if (uRing >= 0.925 && uRing <= 0.955)
                    density = 0.35;

                float grazingSoft = smoothstep(0.0, 0.12, abs(denom));
                return 1.0h - saturate((half)(density * edgeFade * grazingSoft) * _RingShadowStrength) * 0.85h;
            }

            float HenyeyGreenstein(float cosTheta, float g)
            {
                float g2 = g * g;
                float denom = max(1.0 + g2 - 2.0 * g * cosTheta, 0.001);
                return (1.0 - g2) / (4.0 * 3.14159265 * denom * sqrt(denom));
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.posOS = IN.positionOS.xyz;
                OUT.posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(OUT.posWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Seamless equirectangular spherical UV (Y-up) with wrap-safe gradients (zero meridian seam)
                float3 d = normalize(IN.posOS + float3(1e-5, 0.0, 0.0));
                float u = atan2(d.z, d.x) * (1.0 / 6.28318530718) + 0.5;
                float v = asin(clamp(d.y, -1.0, 1.0)) * (1.0 / 3.14159265359) + 0.5;
                float2 baseUV = float2(u, v);
                float2 duvdx = ddx(baseUV);
                float2 duvdy = ddy(baseUV);
                duvdx.x = frac(duvdx.x + 0.5) - 0.5;
                duvdy.x = frac(duvdy.x + 0.5) - 0.5;

                float2 tile = float2(
                    _CloudTiling.x > 0.01 ? _CloudTiling.x : 1.0,
                    _CloudTiling.y > 0.01 ? _CloudTiling.y : 1.0);
                float2 gradX = duvdx * tile;
                float2 gradY = duvdy * tile;

                float scrollU = _Time.y * (float)_Speed;
                float vTiled = v * tile.y;
                float vMirrored = 1.0 - abs(frac(vTiled * 0.5) * 2.0 - 1.0);
                float2 uv = float2(frac((u + scrollU) * tile.x), clamp(vMirrored, 0.002, 0.998));
                half4 c = SAMPLE_TEXTURE2D_GRAD(_CloudMap, sampler_CloudMap, uv, gradX, gradY);

                // Analytical spherical tangent basis for derivative bump relief & sun-projected self-shadowing
                float3 horiz = float3(-d.z, 0.0, d.x);
                float horizLen = length(horiz);
                float3 sphT = horizLen > 1e-4 ? (horiz / horizLen) : float3(1.0, 0.0, 0.0);
                float3 sphB = normalize(cross(d, sphT)); // +sphB = south (-v)
                float poleFade = 1.0 - smoothstep(0.86, 0.975, abs(d.y));

                // Procedural derivative cloud bump relief (texture height gradient + close-range 3D puff micro-relief)
                float epsU = 0.0022 * tile.x / max(horizLen, 0.30);
                float epsV = 0.0022 * tile.y;
                half hE = SAMPLE_TEXTURE2D_GRAD(_CloudMap, sampler_CloudMap, float2(frac(uv.x + epsU), uv.y), gradX, gradY).a;
                half hS = SAMPLE_TEXTURE2D_GRAD(_CloudMap, sampler_CloudMap, float2(uv.x, clamp(uv.y - epsV, 0.002, 0.998)), gradX, gradY).a;

                float uvStep = max(length(duvdx), length(duvdy));
                float closeFade = saturate(1.0 - smoothstep(0.0005, 0.0045, uvStep));
                float3 spunD = float3(
                    d.x * cos(scrollU * 6.2831853) - d.z * sin(scrollU * 6.2831853),
                    d.y,
                    d.x * sin(scrollU * 6.2831853) + d.z * cos(scrollU * 6.2831853));
                float puffC = PD_CloudNoise3D(spunD * 42.0) * 0.65 + PD_CloudNoise3D(spunD * 96.0 + 13.7) * 0.35;
                float puffT = PD_CloudNoise3D(normalize(spunD + sphT * 0.008) * 42.0) * 0.65 + PD_CloudNoise3D(normalize(spunD + sphT * 0.008) * 96.0 + 13.7) * 0.35;
                float puffB = PD_CloudNoise3D(normalize(spunD + sphB * 0.008) * 42.0) * 0.65 + PD_CloudNoise3D(normalize(spunD + sphB * 0.008) * 96.0 + 13.7) * 0.35;

                // Subtle coverage carving on wisps for crisp photographic cloud decks
                float covRaw = saturate((float)c.a + (puffC - 0.5) * 0.14 * closeFade);
                half cov = smoothstep(0.08h, 0.88h, (half)covRaw);

                float dT = ((float)(c.a - hE) * 3.8 + (puffC - puffT) * 1.6 * closeFade) * poleFade;
                float dB = ((float)(c.a - hS) * 3.8 + (puffC - puffB) * 1.6 * closeFade) * poleFade;

                float3 Ngeo = normalize(TransformObjectToWorldNormal(d));
                float3 T_ws = normalize(TransformObjectToWorldNormal(sphT));
                float3 B_ws = normalize(TransformObjectToWorldNormal(sphB));
                float3 Ncloud = normalize(Ngeo + (T_ws * dT + B_ws * dB) * ((float)_BumpStrength * 0.35));

                float3 V = GetWorldSpaceNormalizeViewDir(IN.posWS);
                float3 toSun = _SunWorldPos.xyz - IN.posWS;
                float3 fallbackL = dot(toSun, toSun) > 0.001 ? normalize(toSun) : normalize(float3(0.75, 0.42, 0.52));
                bool hasSunDirOverride = (_SunDir.w > 0.5) || (dot(_SunDir.xyz, _SunDir.xyz) > 0.25);
                float3 L = hasSunDirOverride ? normalize(_SunDir.xyz) : fallbackL;

                // Directional Beer-Lambert self-shadowing along sun vector (2 stepped taps toward sun)
                float3 sunDirOS = normalize(mul((float3x3)GetWorldToObjectMatrix(), L));
                float2 sunStepUV = float2(
                    clamp((dot(sunDirOS, sphT) / max(horizLen, 0.28)) * 0.0048 * tile.x, -0.025, 0.025),
                    clamp(-dot(sunDirOS, sphB) * 0.0048 * tile.y, -0.018, 0.018)) * poleFade;
                half s1 = SAMPLE_TEXTURE2D_GRAD(_CloudMap, sampler_CloudMap, float2(frac(uv.x + sunStepUV.x), clamp(uv.y + sunStepUV.y, 0.002, 0.998)), gradX, gradY).a;
                half s2 = SAMPLE_TEXTURE2D_GRAD(_CloudMap, sampler_CloudMap, float2(frac(uv.x + sunStepUV.x * 2.4), clamp(uv.y + sunStepUV.y * 2.4, 0.002, 0.998)), gradX, gradY).a;
                float sunOpticalDepth = (float)(s1 * 0.65h + s2 * 0.48h);
                half selfShadow = (half)exp(-sunOpticalDepth * ((float)_SelfShadowStrength * 2.15));
                half ringShadow = EvaluateRingShadow(IN.posWS, L);

                // Smooth fade toward planet silhouette so Rayleigh atmosphere shell dominates the limb
                half ndv = saturate((half)dot(Ngeo, V));
                half limb = smoothstep(0.02h, 0.28h, ndv);

                half ndlGeo = (half)dot(Ngeo, L);
                half ndlBump = saturate((half)dot(Ncloud, L));
                half day = smoothstep(-0.14h, 0.20h, ndlGeo);
                half twBand = (ndlGeo - 0.02h) * 5.8h;
                half twilight = exp(-(twBand * twBand)) * 0.48h;
                half3 dayTint = lerp(half3(1.0h, 0.99h, 0.97h), half3(1.0h, 0.66h, 0.38h), twilight);
                half ambient = clamp(_Ambient, 0.0h, 0.35h);
                half3 nightTint = half3(0.32h, 0.44h, 0.68h) * (ambient * 1.15h);

                // Lit cloud tops + self-shadowed flanks + planetary ring shadow
                half directCloud = lerp(0.32h, 1.12h, saturate(ndlBump * 0.72h + 0.28h)) * lerp(0.45h, 1.0h, selfShadow) * ringShadow;
                half3 lit = _CloudTint.rgb * lerp(nightTint, dayTint * directCloud, day);
                // Thick cumulus peaks brighter than wispy edges
                lit *= lerp(0.84h, 1.08h, c.a);

                // Henyey-Greenstein Mie forward scatter ("silver lining") on sunlit backlit wisps/edges
                float cosTheta = dot(-V, L);
                float hgPhase = HenyeyGreenstein(cosTheta, clamp((float)_AnisotropyG, 0.0, 0.92));
                half edgeMask = saturate(cov * (1.0h - cov * 0.68h) * 3.1h);
                half silverMask = edgeMask * smoothstep(-0.22h, 0.25h, ndlGeo) * ringShadow;
                half3 silverCol = lerp(half3(1.0h, 0.97h, 0.90h), half3(1.0h, 0.74h, 0.46h), twilight);
                half silverIntensity = min((half)(hgPhase * 0.52), 1.65h) * _SilverLiningStrength;
                lit += silverCol * (silverMask * silverIntensity);

                half alpha = saturate(cov * _Opacity * limb);
                return half4(lit, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
