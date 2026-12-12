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
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry+10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "BlackHoleEventHorizonForward"
            Cull Back
            ZWrite On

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
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS    : TEXCOORD0;
                float3 viewDirWS   : TEXCOORD1;
                float3 posOS       : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _PhotonRingColor;
                half4 _RimAccentColor;
                float _CoreShadowPower;
                float _PhotonRingPower;
                float _ShimmerSpeed;
                float _Intensity;
            CBUFFER_END

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                OUT.viewDirWS = normalize(GetWorldSpaceViewDir(posWS));
                OUT.posOS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDirWS);
                float ndotv = saturate(dot(N, V));
                float fresnel = 1.0 - ndotv;

                // Absolute Schwarzschild void inside the shadow disk (strictly pure black center)
                float voidMask = smoothstep(0.56, 0.96, fresnel);

                // Relativistic swirling shimmer along the photon sphere edge
                float ang = atan2(IN.posOS.z, IN.posOS.x);
                float lat = IN.posOS.y;
                float t = _Time.y * _ShimmerSpeed;
                float shimmer = 0.78
                    + 0.22 * sin(ang * 7.0 - t * 2.1 + lat * 5.0)
                    + 0.14 * sin(ang * 13.0 + t * 3.4 - lat * 8.0);

                // Razor-bright inner Einstein photon ring + outer chromatic violet/cyan halo
                float photonRing = pow(fresnel, _PhotonRingPower) * shimmer;
                float outerHalo = pow(fresnel, _CoreShadowPower) * voidMask * 0.65;

                // Subtle asymmetric Doppler brightening on one hemisphere of the spinning Kerr horizon
                float doppler = 0.78 + 0.36 * saturate(dot(normalize(IN.posOS + float3(0.0001, 0, 0)), normalize(float3(1.0, 0.15, 0.35))) * 0.5 + 0.5);

                half3 rgb = (_PhotonRingColor.rgb * (half)(photonRing * 2.15 * doppler)
                           + _RimAccentColor.rgb * (half)(outerHalo * 1.15)) * (half)_Intensity;

                // Keep central 62% pitch-black absolute void (#000000)
                rgb *= (half)smoothstep(0.48, 0.78, fresnel);

                return half4(rgb, 1.0h);
            }
            ENDHLSL
        }
    }
}
