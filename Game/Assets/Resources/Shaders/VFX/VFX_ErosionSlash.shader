Shader "PlanetDiscover/VFX/ErosionSlash"
{
    Properties
    {
        _MainTex ("Main Mask (Slash/Beam)", 2D) = "white" {}
        _NoiseTex ("Erosion Noise (Voronoi/Smoke)", 2D) = "white" {}
        [HDR] _Color ("Primary HDR Color", Color) = (0.35, 0.88, 1.0, 1.0)
        [HDR] _CoreColor ("Hot Core HDR Color", Color) = (2.8, 2.8, 3.0, 1.0)
        _EmissionPower ("Emission Power", Range(0.5, 10.0)) = 2.8
        _Dissolve ("Dissolve Progress", Range(0.0, 1.0)) = 0.0
        _EdgeSoftness ("Dissolve Edge Softness", Range(0.02, 0.5)) = 0.14
        _PanSpeed ("UV Pan (MainXY, NoiseZW)", Vector) = (0.0, 0.0, 0.65, 0.25)
        _NoiseScale ("Noise Tiling", Vector) = (2.0, 2.0, 0.0, 0.0)
        _Alpha ("Global Alpha", Range(0.0, 1.0)) = 1.0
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
            Name "VFX_ErosionSlash"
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
                float2 uvMain : TEXCOORD0;
                float2 uvNoise : TEXCOORD1;
                float2 uvRaw : TEXCOORD2;
                half fogFactor : TEXCOORD3;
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
                half _Dissolve;
                half _EdgeSoftness;
                float4 _PanSpeed;
                float4 _NoiseScale;
                half _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                float t = _Time.y;
                OUT.uvMain = TRANSFORM_TEX(IN.uv, _MainTex) + _PanSpeed.xy * t;
                OUT.uvNoise = IN.uv * _NoiseScale.xy + _PanSpeed.zw * t;
                OUT.uvRaw = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Smooth UV border + corner feather prevents opaque-corner quad boxes while frac(u) preserves wrapped meshes (u 0..2).
                float uWrap = frac(IN.uvRaw.x);
                float vClamp = saturate(IN.uvRaw.y);
                half uFade = smoothstep(0.0h, 0.06h, (half)uWrap) * smoothstep(0.0h, 0.06h, 1.0h - (half)uWrap);
                half vFade = smoothstep(0.0h, 0.08h, (half)vClamp) * smoothstep(0.0h, 0.08h, 1.0h - (half)vClamp);
                half cornerFade = saturate(1.0h - smoothstep(1.05, 1.36, length(float2(uWrap - 0.5, vClamp - 0.5)) * 2.0));
                half edgeMask = uFade * vFade * cornerFade;

                half4 mainSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uvMain);
                half mainMask = mainSample.r * mainSample.a * edgeMask;
                half4 noiseSample = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uvNoise);
                half noiseVal = noiseSample.r * noiseSample.a;

                // Erosao organica: dissolve progride pelas bordas do ruido Voronoi/Fumaca (1.0 em _Dissolve=0, 0.0 em _Dissolve=1)
                half soft = max(0.001h, _EdgeSoftness);
                half dissolveClamped = saturate(_Dissolve);
                half threshold = dissolveClamped * (1.0h + soft * 2.0h) - soft;
                half erosion = smoothstep(threshold - soft, threshold + soft, saturate(mainMask * (0.45h + 0.55h * noiseVal)));
                half combined = mainMask * erosion;

                // Nucleo branco incandescente onde a mascara esta mais forte -> dispara HDR Bloom!
                half coreMask = smoothstep(0.55h, 0.92h, combined);
                half3 rgb = lerp(_Color.rgb, _CoreColor.rgb, coreMask) * _EmissionPower * IN.color.rgb;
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
