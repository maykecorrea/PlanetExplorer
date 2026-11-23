Shader "PlanetDiscover/VFX/GroundRuneDecal"
{
    Properties
    {
        _MainTex ("Rune / Clock / Crack Texture", 2D) = "white" {}
        _NoiseTex ("Optional Dissolve Noise", 2D) = "white" {}
        [HDR] _Color ("Primary HDR Color", Color) = (1.0, 0.84, 0.35, 1.0)
        [HDR] _AccentColor ("Inner Core HDR Color", Color) = (2.6, 2.3, 1.6, 1.0)
        _EmissionPower ("Emission Power", Range(0.5, 8.0)) = 2.5
        _SpinSpeed ("UV Rotation Speed (rad/s)", Range(-6.0, 6.0)) = 0.65
        _PulseSpeed ("Pulse Speed", Range(0.0, 12.0)) = 3.2
        _Dissolve ("Radial Reveal / Fade", Range(0.0, 1.0)) = 0.0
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
            Name "VFX_GroundRuneDecal"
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
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half4 _AccentColor;
                half _EmissionPower;
                float _SpinSpeed;
                float _PulseSpeed;
                half _Dissolve;
                half _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 centered = IN.uv - 0.5;
                float angle = _Time.y * _SpinSpeed;
                float s = sin(angle);
                float c = cos(angle);
                float2 rotUv = float2(centered.x * c - centered.y * s, centered.x * s + centered.y * c) + 0.5;

                half runeMask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, rotUv).r;
                half noiseVal = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv * 1.8).r;

                float distFromCenter = length(centered) * 2.0;
                half radialFade = saturate(1.0h - smoothstep(0.88, 1.0, distFromCenter));
                half dissolveMask = smoothstep(_Dissolve - 0.12h, _Dissolve + 0.12h, (1.0h - distFromCenter * 0.4h) * (0.5h + 0.5h * noiseVal));

                half pulse = 0.84h + 0.22h * sin(_Time.y * _PulseSpeed);
                half coreBias = saturate(1.0h - distFromCenter * 0.85h);
                half3 rgb = lerp(_Color.rgb, _AccentColor.rgb, coreBias * runeMask) * _EmissionPower * pulse * IN.color.rgb;
                half alpha = saturate(runeMask * radialFade * dissolveMask * _Color.a * _Alpha * IN.color.a);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
