Shader "PlanetDiscover/VFX/BlackHoleEventHorizon"
{
    Properties
    {
        [HDR] _PhotonRingColor ("Photon Ring HDR", Color) = (4.60, 3.10, 1.35, 1.0)
        [HDR] _RimAccentColor ("Chromatic Lensing Rim HDR", Color) = (1.65, 0.72, 3.40, 1.0)
        _CoreShadowPower ("Event Horizon Shadow Tightness", Range(1.2, 8.0)) = 3.8
        _PhotonRingPower ("Photon Ring Sharpness", Range(2.0, 24.0)) = 9.5
        _ShimmerSpeed ("Relativistic Shimmer Speed", Float) = 2.4
        _Intensity ("Global HDR Intensity", Range(0.2, 3.5)) = 1.35
        _LensingStrength ("Einstein Lensing Distortion", Range(0.0, 0.35)) = 0.14
        _ChromaticSplit ("Lensing Chromatic Dispersion", Range(0.0, 0.04)) = 0.012
        _DopplerStrength ("Kerr Relativistic Doppler", Range(0.0, 1.0)) = 0.58
        _SpinAxisWS ("Kerr Spin Axis WS (0=Object Y)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "BlackHoleEventHorizonForward"
            Blend One Zero
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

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
                float3 posOS       : TEXCOORD2;
                float3 posWS       : TEXCOORD3;
                float4 screenPos   : TEXCOORD4;
                float4 centerSC    : TEXCOORD5;
                float3 spinAxisWS  : TEXCOORD6;
                float3 centerWS    : TEXCOORD7;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _PhotonRingColor;
                half4 _RimAccentColor;
                float _CoreShadowPower;
                float _PhotonRingPower;
                float _ShimmerSpeed;
                float _Intensity;
                float _LensingStrength;
                float _ChromaticSplit;
                float _DopplerStrength;
                float4 _SpinAxisWS;
            CBUFFER_END

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);

                float n000 = Hash31(i + float3(0, 0, 0));
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));

                float nx00 = lerp(n000, n100, u.x);
                float nx10 = lerp(n010, n110, u.x);
                float nx01 = lerp(n001, n101, u.x);
                float nx11 = lerp(n011, n111, u.x);
                return lerp(lerp(nx00, nx10, u.y), lerp(nx01, nx11, u.y), u.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 centerWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float4 posHCS = TransformWorldToHClip(posWS);
                float4 centerHCS = TransformWorldToHClip(centerWS);

                OUT.positionHCS = posHCS;
                OUT.normalWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.posOS = IN.positionOS.xyz;
                OUT.posWS = posWS;
                OUT.screenPos = ComputeScreenPos(posHCS);
                OUT.centerSC = ComputeScreenPos(centerHCS);
                OUT.spinAxisWS = length(_SpinAxisWS.xyz) > 0.01
                    ? normalize(_SpinAxisWS.xyz)
                    : normalize(TransformObjectToWorldDir(float3(0.0, 1.0, 0.0), true));
                OUT.centerWS = centerWS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDirWS);
                float ndotv = saturate(dot(N, V));
                float fresnel = 1.0 - ndotv;

                // Pure Schwarzschild void inside the event horizon shadow (central ~56%)
                float shadowExit = smoothstep(0.54, 0.78, fresnel);
                float voidMask = smoothstep(0.56, 0.96, fresnel);

                // Camera-relative Kerr frame-dragging Doppler asymmetry around the spinning horizon
                float3 relDirWS = normalize(IN.posWS - IN.centerWS + float3(0.0, 0.0, 1e-5));
                float3 tangVelWS = cross(IN.spinAxisWS, relDirWS);
                float tangLen = length(tangVelWS);
                float3 tangUnit = tangLen > 0.0001 ? (tangVelWS / tangLen) : float3(1.0, 0.0, 0.0);
                float dopplerCos = dot(tangUnit, V);
                float dBoost = clamp(1.0 / max(0.45, 1.0 - dopplerCos * (_DopplerStrength * 0.56)), 0.45, 2.15);
                half dopplerFactor = (half)lerp(1.0, dBoost, _DopplerStrength);
                half3 dopplerTint = lerp(
                    half3(1.18h, 0.68h, 0.42h),
                    half3(1.22h, 1.32h, 1.56h),
                    saturate((half)(dopplerCos * 0.5 + 0.5)));

                // Relativistic ray-bent Einstein-ring gravitational lensing via _CameraOpaqueTexture
                half3 lensedScene = half3(0.0h, 0.0h, 0.0h);
                bool hasOpaqueTex = max(_ScaledScreenParams.x, 1.0) > 8.0;
                if (hasOpaqueTex && _LensingStrength > 0.0005 && IN.centerSC.w > 0.0001)
                {
                    float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                    float2 centerUV = IN.centerSC.xy / max(0.0001, IN.centerSC.w);
                    float2 toPixel = screenUV - centerUV;
                    float distUV = length(toPixel);
                    float2 radialDir = distUV > 0.0001 ? (toPixel / distUV) : float2(0.0, 1.0);
                    float2 tangentDir = float2(-radialDir.y, radialDir.x);

                    // Deflection peaks along the photon-sphere Einstein band and tapers cleanly to 0 at silhouette edge
                    float einsteinBand = exp(-pow((fresnel - 0.80) / 0.14, 2.0));
                    float rimTaper = 1.0 - smoothstep(0.92, 1.0, fresnel);
                    float bendMag = _LensingStrength * einsteinBand * rimTaper * shadowExit;
                    // Ray bends inward toward shadow so background images warp into tangential Einstein arcs
                    float2 lensOffset = (-radialDir * 1.15 + tangentDir * (0.18 + dopplerCos * 0.28)) * bendMag;
                    float2 chromOffset = radialDir * (_ChromaticSplit * einsteinBand * rimTaper * shadowExit);

                    float2 uvR = clamp(screenUV + lensOffset + chromOffset, 0.002, 0.998);
                    float2 uvG = clamp(screenUV + lensOffset, 0.002, 0.998);
                    float2 uvB = clamp(screenUV + lensOffset - chromOffset, 0.002, 0.998);

                    half3 rawBg = half3(
                        SampleSceneColor(uvR).r,
                        SampleSceneColor(uvG).g,
                        SampleSceneColor(uvB).b);
                    // Safe guard if opaque texture is blank/negative/extreme HDR
                    rawBg = clamp(max(rawBg, half3(0.0h, 0.0h, 0.0h)), half3(0.0h, 0.0h, 0.0h), half3(14.0h, 14.0h, 14.0h));

                    // Slight gravitational magnification brightness near the Einstein ring critical curve
                    float mag = 1.0 + einsteinBand * 0.85;
                    lensedScene = rawBg * (half)(shadowExit * mag * lerp(0.55, 1.0, smoothstep(0.58, 0.88, fresnel)));
                }

                // Relativistic swirling micro-shimmer along the photon sphere edge
                float ang = atan2(IN.posOS.z, IN.posOS.x);
                float lat = IN.posOS.y;
                float t = _Time.y * _ShimmerSpeed;
                float nFlow = Noise3D(normalize(IN.posOS + float3(0.0, 0.0, 1e-4)) * 5.2 + float3(t * 0.35, -t * 0.22, t * 0.28));
                float shimmer = 0.72
                    + 0.20 * sin(ang * 7.0 - t * 2.1 + lat * 5.0 + nFlow * 2.4)
                    + 0.14 * sin(ang * 13.0 + t * 3.4 - lat * 8.0)
                    + 0.18 * nFlow;

                // Razor-bright primary photon ring + secondary inner lensed Einstein arc + outer chromatic halo
                float photonRing = pow(max(fresnel, 0.0001), _PhotonRingPower) * shimmer;
                float einsteinArc = exp(-pow((fresnel - 0.84) / 0.032, 2.0)) * (0.65 + 0.55 * nFlow);
                float outerHalo = pow(max(fresnel, 0.0001), _CoreShadowPower) * voidMask * 0.72;

                half3 emissive = (
                    _PhotonRingColor.rgb * dopplerTint * (half)(photonRing * 2.25)
                    + lerp(_PhotonRingColor.rgb, _RimAccentColor.rgb, 0.45h) * (half)(einsteinArc * 1.15)
                    + _RimAccentColor.rgb * (half)(outerHalo * 1.18)
                ) * dopplerFactor * (half)_Intensity;

                // Keep central Schwarzschild shadow pitch-black (#000000)
                half3 rgb = lensedScene + emissive * (half)smoothstep(0.48, 0.78, fresnel);
                return half4(rgb, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
