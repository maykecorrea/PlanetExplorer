Shader "PlanetDiscover/VFX/BlackHoleAccretionDisk"
{
    Properties
    {
        _DiskTex ("Accretion Spiral Texture", 2D) = "white" {}
        [HDR] _InnerHotColor ("Inner ISCO Plasma HDR", Color) = (4.20, 3.30, 2.10, 1.0)
        [HDR] _IscoBlueColor ("Inner ISCO Blue-White Edge HDR", Color) = (2.85, 3.85, 6.20, 1.0)
        [HDR] _MidPlasmaColor ("Mid Accretion Amber HDR", Color) = (2.60, 0.92, 0.20, 1.0)
        [HDR] _OuterHaloColor ("Outer Cosmic Violet HDR", Color) = (1.10, 0.34, 2.25, 1.0)
        _SpinSpeed ("Keplerian Spin Speed", Float) = 0.78
        _InnerRadius ("Inner UV Cutout (0..0.5)", Range(0.05, 0.45)) = 0.21
        _OuterFade ("Outer Edge Feather", Range(0.55, 0.99)) = 0.96
        _DopplerStrength ("Relativistic Doppler Asymmetry", Range(0.0, 0.85)) = 0.38
        _DustLaneStrength ("Dark Dust Lane Absorption", Range(0.0, 0.95)) = 0.52
        _EdgeOnSoftFade ("Edge-On Soft Fade Width", Range(0.01, 0.45)) = 0.16
        _Intensity ("HDR Brightness", Range(0.1, 4.0)) = 1.45
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+25"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "BlackHoleAccretionForward"
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 posWS       : TEXCOORD1;
                float3 centerWS    : TEXCOORD2;
                float3 diskAxisWS  : TEXCOORD3;
                float3 viewDirWS   : TEXCOORD4;
                half4  color       : COLOR;
            };

            TEXTURE2D(_DiskTex);
            SAMPLER(sampler_DiskTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _DiskTex_ST;
                half4 _InnerHotColor;
                half4 _IscoBlueColor;
                half4 _MidPlasmaColor;
                half4 _OuterHaloColor;
                float _SpinSpeed;
                float _InnerRadius;
                float _OuterFade;
                float _DopplerStrength;
                float _DustLaneStrength;
                float _EdgeOnSoftFade;
                float _Intensity;
            CBUFFER_END

            float2 RotateAroundCenter(float2 p, float angle)
            {
                float s = sin(angle);
                float c = cos(angle);
                return float2(p.x * c - p.y * s, p.x * s + p.y * c);
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.57);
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

            float Fbm2D(float2 p)
            {
                float v = 0.0;
                float amp = 0.5;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                for (int i = 0; i < 4; i++)
                {
                    v += amp * Noise2D(p);
                    p = mul(rot, p) * 2.07;
                    amp *= 0.5;
                }
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 centerWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                OUT.posWS = posWS;
                OUT.centerWS = centerWS;
                OUT.diskAxisWS = normalize(TransformObjectToWorldNormal(IN.normalOS) + float3(0.0, 1e-5, 0.0));
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = (IN.uv - 0.5) * 2.0;
                float r = length(p);
                float rAA = max(fwidth(r), 0.002);
                if (r > 1.0) discard;

                float innerR2 = _InnerRadius * 2.0;
                float innerMask = smoothstep(innerR2 - 0.05 - rAA, innerR2 + 0.08 + rAA, r);
                float outerMask = 1.0 - smoothstep(_OuterFade * 0.68 - rAA, _OuterFade + rAA, r);
                float radialEnvelope = innerMask * outerMask;
                if (radialEnvelope <= 0.001) discard;

                // Soft edge-on fade so the disk never collapses into a harsh aliasing 1px line
                float3 diskAxisWS = normalize(IN.diskAxisWS);
                float3 viewDirWS = normalize(IN.viewDirWS);
                float absNdv = abs(dot(diskAxisWS, viewDirWS));
                float edgeSoft = lerp(0.22, 1.0, smoothstep(0.0, max(0.01, _EdgeOnSoftFade), absNdv))
                               * smoothstep(0.0, 0.032, absNdv);
                if (edgeSoft <= 0.001) discard;

                float t = _Time.y * _SpinSpeed;

                // Differential Keplerian orbital shear: inner plasma spirals dramatically faster
                float keplerTwist = 2.05 / max(0.26, r);
                float2 uvA = RotateAroundCenter(p, t * 1.15 + keplerTwist * 0.28) * 0.5 + 0.5;
                float2 uvB = RotateAroundCenter(p, t * 0.62 - keplerTwist * 0.16 + 1.57) * 0.5 + 0.5;

                half4 texA = SAMPLE_TEXTURE2D(_DiskTex, sampler_DiskTex, uvA);
                half4 texB = SAMPLE_TEXTURE2D(_DiskTex, sampler_DiskTex, uvB);

                // Turbulent multi-octave spiral plasma filaments (logarithmic spiral coordinates)
                float ang = atan2(p.y, p.x);
                float logR = log(max(r, 0.08));
                float2 spiralCoordA = float2(cos(ang - logR * 3.8 + t * 0.85), sin(ang - logR * 3.8 + t * 0.85)) * (r * 3.8 + 1.2);
                float2 spiralCoordB = float2(cos(ang * 2.0 - logR * 5.2 - t * 0.55), sin(ang * 2.0 - logR * 5.2 - t * 0.55)) * (r * 6.0 + 0.8);
                float turbA = Fbm2D(spiralCoordA + float2(t * 0.18, -t * 0.12));
                float turbB = Fbm2D(spiralCoordB + float2(-t * 0.24, t * 0.16));

                float spiralHar1 = 0.5 + 0.5 * sin(ang * 3.0 - r * 18.0 - t * 3.2 + turbA * 3.6);
                float spiralHar2 = 0.5 + 0.5 * sin(ang * 6.0 - r * 28.0 + t * 2.0 + turbB * 3.1);
                float filaments = saturate(0.32 + 0.48 * pow(max(spiralHar1, 0.0001), 1.45) + 0.42 * pow(max(spiralHar2, 0.0001), 1.75) + 0.30 * turbA);

                // Dark dust lane absorption veins concentrated in mid/outer disk
                float normR = saturate((r - innerR2) / max(0.05, _OuterFade - innerR2));
                float dustBands = smoothstep(0.32, 0.78, turbB * 0.65 + (1.0 - spiralHar1) * 0.55);
                float dustZone = smoothstep(0.18, 0.55, normR) * (1.0 - smoothstep(0.84, 1.0, normR));
                float dustMask = dustBands * dustZone;
                float dustTransmit = 1.0 - dustMask * (_DustLaneStrength * 0.82);

                // Temperature gradient: blue-white hot ISCO edge -> incandescent white-gold -> amber -> violet outer wisps
                float iscoBlueBand = exp(-pow(normR / 0.11, 2.0));
                half3 tempCol = lerp(_InnerHotColor.rgb, _MidPlasmaColor.rgb, (half)smoothstep(0.0, 0.44, normR));
                tempCol = lerp(tempCol, _OuterHaloColor.rgb, (half)smoothstep(0.46, 0.96, normR));
                tempCol = lerp(tempCol, _IscoBlueColor.rgb, (half)(iscoBlueBand * 0.85));

                // Intense incandescent photon lip right along the ISCO inner radius
                float photonLip = exp(-pow((normR - 0.03) / 0.075, 2.0));

                // Camera-relative relativistic Doppler beaming matching visible spiral motion
                float3 relWS = IN.posWS - IN.centerWS;
                float3 tangWS = cross(-diskAxisWS, relWS);
                float tangLen = length(tangWS);
                float3 tangUnit = tangLen > 0.0001 ? (tangWS / tangLen) : float3(1.0, 0.0, 0.0);
                float beta = dot(tangUnit, viewDirWS) * smoothstep(0.0, 0.25, r);
                float invD = max(0.38, 1.0 - beta * (_DopplerStrength * 0.62));
                float dopplerBeam = clamp(pow(1.0 / invD, 2.2), 0.30, 2.85);
                float dopplerFactor = lerp(1.0, dopplerBeam, saturate(_DopplerStrength * 1.15));
                half3 dopplerTint = lerp(
                    half3(1.22h, 0.56h, 0.28h),
                    half3(1.16h, 1.28h, 1.62h),
                    saturate((half)(beta * 0.5 + 0.5)));

                half3 sampleMix = texA.rgb * 0.72h + texB.rgb * 0.46h;
                half lum = max(sampleMix.r, max(sampleMix.g, sampleMix.b));
                half3 plasma = (sampleMix * tempCol * (half)(0.58 + 0.86 * filaments) * (half)dustTransmit
                             + lerp(_InnerHotColor.rgb, _IscoBlueColor.rgb, 0.55h) * (half)(photonLip * (0.72 + 0.60 * lum)))
                             * dopplerTint
                             * (half)(radialEnvelope * edgeSoft * dopplerFactor * _Intensity);

                plasma *= IN.color.rgb * IN.color.a;

                // Premultiplied absorption alpha ONLY in dark dust lanes (zero box edge, additive everywhere else)
                half dustAlpha = (half)saturate(dustMask * _DustLaneStrength * 0.68 * radialEnvelope * edgeSoft * IN.color.a);
                return half4(plasma, dustAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
