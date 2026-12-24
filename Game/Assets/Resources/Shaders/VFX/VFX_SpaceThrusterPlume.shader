Shader "PlanetDiscover/VFX/SpaceThrusterPlume"
{
    Properties
    {
        _NoiseTex ("Plasma Turbulence Noise", 2D) = "white" {}
        [HDR] _CoreColor ("White-Hot Core HDR", Color) = (2.8, 3.4, 4.0, 1.0)
        [HDR] _OuterColor ("Outer Plasma HDR", Color) = (0.16, 1.85, 2.80, 1.0)
        [HDR] _BoostColor ("Boost / Warp Overdrive HDR", Color) = (2.80, 1.65, 0.35, 1.0)
        _Throttle ("Throttle (0..1.5)", Range(0.0, 1.6)) = 1.0
        _BoostBlend ("Boost / Warp Color Blend", Range(0.0, 1.0)) = 0.0
        _ScrollSpeed ("Plasma Flow Speed", Float) = 6.5
        _MachCount ("Mach Diamond Count", Range(1.0, 8.0)) = 4.0
        _FresnelPower ("Edge Softness (Fresnel)", Range(0.5, 5.0)) = 1.9
        _Alpha ("Global Alpha", Range(0.0, 1.5)) = 1.0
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
            Name "VFX_SpaceThrusterPlume"
            Blend SrcAlpha One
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
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 color : COLOR;
            };

            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseTex_ST;
                half4 _CoreColor;
                half4 _OuterColor;
                half4 _BoostColor;
                half _Throttle;
                half _BoostBlend;
                float _ScrollSpeed;
                float _MachCount;
                half _FresnelPower;
                half _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float axial = saturate(IN.uv.y); // 0 = nozzle throat, 1 = exhaust tip

                // High-frequency acoustic plasma flutter along the plume tail
                float t = _Time.y;
                float flutter = (sin(t * 48.0 + axial * 14.0) * 0.045 + sin(t * 79.0 - axial * 22.0) * 0.025)
                    * axial * saturate(_Throttle);
                posOS.x *= (1.0 + flutter);
                posOS.z *= (1.0 + flutter);

                float3 posWS = TransformObjectToWorld(posOS);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);

                // Soft volumetric cylinder falloff: brightest through center, silky zero at silhouette edges
                half facing = saturate(abs(dot(n, v)));
                half radialSoft = pow(max(facing, 0.0001h), _FresnelPower);

                float axial = saturate(IN.uv.y); // 0 at nozzle -> 1 at tip
                float t = _Time.y;
                float flow = _ScrollSpeed * (0.75 + _Throttle * 0.65);

                // Dual counter-scrolling plasma turbulence layers + helical cosmic filaments
                float2 uv1 = float2(IN.uv.x * 2.0 + t * 0.45, axial * 1.65 - t * flow);
                float2 uv2 = float2(IN.uv.x * 3.0 - t * 0.32, axial * 2.60 - t * flow * 1.48);
                half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv1).r;
                half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv2).r;
                half turb = saturate(n1 * 0.58h + n2 * 0.54h);

                float helixA = sin((IN.uv.x * 2.0 + axial * 1.8) * 6.2831853 - t * 9.5) * 0.5 + 0.5;
                float helixB = sin((IN.uv.x * 3.0 - axial * 2.2) * 6.2831853 - t * 12.2) * 0.5 + 0.5;
                half helix = pow(max(saturate((half)(helixA * 0.58 + helixB * 0.42)), 0.0001h), 2.4h) * (1.0h - (half)axial * 0.65h);

                // Smooth nozzle entry + long silky aerodynamic tail fade
                half nozzleEntry = smoothstep(0.0h, 0.07h, (half)axial);
                half tailFade = pow(max(saturate(1.0h - (half)axial), 0.0001h), 1.55h);
                half axialMask = nozzleEntry * tailFade;

                // Supersonic Mach shock diamonds pulsing crisply along the plume core
                float machSin = sin(axial * _MachCount * 6.2831853 - t * 16.0) * 0.5 + 0.5;
                half machWave = pow(max(saturate((half)machSin), 0.0001h), 5.2h);
                half machStrength = machWave * pow(max(facing, 0.0001h), 2.4h) * saturate((_Throttle - 0.25h) * 1.35h) * (1.0h - (half)axial * 0.68h);

                // Spectral shift: crisp white throat -> electric cyan/outer -> deep cosmic violet edge (or gold-violet on boost/warp)
                half coreMask = pow(max(facing, 0.0001h), 3.0h) * pow(max(saturate(1.0h - (half)axial * 1.12h), 0.0001h), 1.3h);
                half throatGlow = pow(max(facing, 0.0001h), 1.8h) * exp(-(half)axial * 5.8h);
                half3 outerHue = lerp(_OuterColor.rgb, _BoostColor.rgb, _BoostBlend);
                half3 deepWakeHue = lerp(half3(0.24h, 0.34h, 1.85h), half3(1.65h, 0.36h, 1.75h), _BoostBlend);
                half3 rimHue = lerp(outerHue, deepWakeHue, saturate((half)axial * 0.85h));
                half3 coreHue = lerp(_CoreColor.rgb, half3(4.2h, 3.4h, 2.0h), _BoostBlend * 0.55h);

                half3 plasmaRgb = rimHue * (0.50h + 0.88h * turb + helix * 0.65h);
                plasmaRgb += coreHue * (coreMask * 1.10h + throatGlow * 1.15h + machStrength * 1.55h);
                plasmaRgb *= (0.58h + 0.68h * saturate(_Throttle));

                half alpha = saturate((radialSoft * (0.40h + 0.62h * turb + helix * 0.32h) + machStrength * 0.50h + throatGlow * 0.35h) * axialMask * _Alpha * IN.color.a);
                return half4(plasmaRgb * IN.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
