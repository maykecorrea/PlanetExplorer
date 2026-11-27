Shader "PlanetDiscover/VFX/RefractionOrb"
{
    Properties
    {
        _NoiseTex ("Swirl / Distortion Noise", 2D) = "white" {}
        [HDR] _Color ("Core Energy Color", Color) = (0.26, 0.62, 1.0, 0.75)
        [HDR] _RimColor ("Fresnel Rim HDR Color", Color) = (1.8, 2.8, 4.0, 1.0)
        _FresnelPower ("Fresnel Sharpness", Range(0.8, 6.0)) = 2.6
        _RefractionStrength ("Screen Refraction Strength", Range(0.0, 0.08)) = 0.028
        _EmissionPower ("Emission Power", Range(0.5, 8.0)) = 2.6
        _OverloadPulse ("Overload / Detonate Pulse", Range(0.0, 1.0)) = 0.0
        _ScrollSpeed ("Dual Scroll (L1 XY, L2 ZW)", Vector) = (0.32, 0.46, -0.28, 0.36)
        _Alpha ("Global Alpha", Range(0.0, 1.0)) = 0.88
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VFX_RefractionOrb"
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Back
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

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
                float4 screenPos : TEXCOORD2;
                float2 uv1 : TEXCOORD3;
                float2 uv2 : TEXCOORD4;
                half4 color : COLOR;
            };

            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _RimColor;
                half _FresnelPower;
                half _RefractionStrength;
                half _EmissionPower;
                half _OverloadPulse;
                float4 _ScrollSpeed;
                half _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.screenPos = ComputeScreenPos(OUT.positionHCS);
                float t = _Time.y;
                OUT.uv1 = IN.uv * 2.2 + _ScrollSpeed.xy * t;
                OUT.uv2 = IN.uv * 3.1 + _ScrollSpeed.zw * t;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                half ndotv = saturate(abs(dot(n, v)));
                half fresnel = pow(1.0h - ndotv, _FresnelPower);

                half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv1).r;
                half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv2).r;
                half energy = saturate(n1 * 0.58h + n2 * 0.52h);

                // Screen-space refraction (bends stones & characters visible behind the storm orb!)
                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float2 distort = (float2(n1 - 0.5, n2 - 0.5) + n.xy * 0.35) * (float)_RefractionStrength * (0.4 + 0.6 * (float)fresnel);
                half3 refractedScene = SampleSceneColor(saturate(screenUV + distort));

                half pulse = 1.0h + _OverloadPulse * (0.45h + 0.35h * (half)sin(_Time.y * 16.0));
                half3 energyRgb = lerp(_Color.rgb, _RimColor.rgb, saturate(fresnel * 1.15h + energy * 0.25h))
                                * (0.45h + 0.85h * energy) * _EmissionPower * pulse * IN.color.rgb;

                // Blend refracted background inside sphere with luminous Fresnel shell
                half scenePresence = saturate(dot(refractedScene, half3(0.33h, 0.33h, 0.33h)) * 8.0h);
                half3 rgb = lerp(energyRgb, refractedScene * (0.85h + _Color.rgb * 0.45h) + energyRgb * (0.38h + 0.72h * fresnel), scenePresence * (1.0h - fresnel * 0.75h));

                half alpha = saturate((0.28h + fresnel * 0.72h + energy * 0.22h + _OverloadPulse * 0.20h) * _Alpha * IN.color.a);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
