Shader "PlanetDiscover/VFX/ShockwaveRing"
{
    Properties
    {
        _MainTex ("Shockwave / Burst Texture", 2D) = "white" {}
        _NoiseTex ("Edge Distortion Noise", 2D) = "white" {}
        [HDR] _Color ("Primary HDR Color", Color) = (1.0, 0.92, 0.55, 1.0)
        [HDR] _CoreColor ("Flash Core HDR Color", Color) = (3.5, 3.5, 3.5, 1.0)
        _EmissionPower ("Emission Power", Range(0.5, 10.0)) = 3.2
        _DistortStrength ("Noise Distortion", Range(0.0, 0.15)) = 0.035
        _Dissolve ("Fade Out Progress", Range(0.0, 1.0)) = 0.0
        _Alpha ("Global Alpha", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+40"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VFX_ShockwaveRing"
            Blend SrcAlpha One
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 uvRaw : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                half4 color : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half4 _CoreColor;
                half _EmissionPower;
                half _DistortStrength;
                half _Dissolve;
                half _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.uvRaw = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Circular UV feather kills opaque-corner quad boxes while frac(u) keeps both halves of wrapped ShockwaveTorus (u 0..2) intact.
                float2 wrappedCentered = float2(abs(frac(IN.uvRaw.x) - 0.5), saturate(IN.uvRaw.y) - 0.5);
                float distFromCenter = length(wrappedCentered) * 2.0;
                half radialFade = saturate(1.0h - smoothstep(0.86, 0.995, distFromCenter));

                float2 nUv = IN.uv * 2.2 + float2(_Time.y * 0.45, -_Time.y * 0.35);
                half4 nSample = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUv);
                half nVal = nSample.r * nSample.a;
                float2 dUv = IN.uv + (nVal - 0.5) * _DistortStrength;

                half4 burstSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, dUv);
                half burst = burstSample.r * burstSample.a * radialFade;
                half soft = 0.15h;
                half dissolveClamped = saturate(_Dissolve);
                half dissolveField = saturate(burst * (0.6h + 0.4h * nVal));
                half threshold = dissolveClamped * (1.0h + soft * 2.0h) - soft;
                half fade = smoothstep(threshold - soft, threshold + soft, dissolveField);
                half combined = burst * fade;

                half core = smoothstep(0.62h, 0.95h, combined);
                half3 rgb = lerp(_Color.rgb, _CoreColor.rgb, core) * _EmissionPower * IN.color.rgb;
                rgb = MixFogColor(rgb, half3(0.0h, 0.0h, 0.0h), IN.fogFactor);
                half alpha = saturate(combined * _Color.a * _Alpha * IN.color.a);
                clip(alpha - 0.004h);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
