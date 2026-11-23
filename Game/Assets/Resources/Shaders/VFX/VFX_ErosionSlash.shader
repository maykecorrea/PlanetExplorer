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
            "Queue" = "Transparent"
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
                half4 color : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _NoiseTex_ST;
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
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half mainMask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uvMain).r;
                half noiseVal = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uvNoise).r;

                // Erosao organica: dissolve progride pelas bordas do ruido Voronoi/Fumaca
                half threshold = _Dissolve * (1.0h + _EdgeSoftness);
                half erosion = smoothstep(threshold - _EdgeSoftness, threshold + _EdgeSoftness, mainMask * (0.45h + 0.55h * noiseVal));
                half combined = mainMask * erosion;

                // Nucleo branco incandescente onde a mascara esta mais forte -> dispara HDR Bloom!
                half coreMask = smoothstep(0.55h, 0.92h, combined);
                half3 rgb = lerp(_Color.rgb, _CoreColor.rgb, coreMask) * _EmissionPower * IN.color.rgb;
                half alpha = saturate(combined * _Color.a * _Alpha * IN.color.a);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
