Shader "PlanetDiscover/VFX/StatusOverheadSigil"
{
    Properties
    {
        _MainTex ("Overhead Debuff Sigil Mask", 2D) = "white" {}
        _NoiseTex ("Spectral Smoke Halo Noise", 2D) = "white" {}
        [HDR] _Color ("Sigil Primary HDR Color", Color) = (1.0, 0.88, 0.45, 1.0)
        [HDR] _CoreColor ("Sigil Bright Core HDR", Color) = (2.8, 2.7, 2.4, 1.0)
        _EmissionPower ("Emission Power", Range(0.5, 8.0)) = 2.6
        _PulseSpeed ("Pulse Speed", Range(0.0, 12.0)) = 3.2
        _HaloStrength ("Spectral Mist Halo", Range(0.0, 1.5)) = 0.68
        _Alpha ("Global Alpha", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+30"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VFX_StatusOverheadSigil"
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
                half4 _CoreColor;
                half _EmissionPower;
                float _PulseSpeed;
                half _HaloStrength;
                half _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 centered = IN.uv - 0.5;
                float r = length(centered) * 2.0;
                half radialSoft = saturate(1.0h - (half)smoothstep(0.80, 1.0, r));

                float t = _Time.y;
                half smoke1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv * 1.4 + float2(t * 0.12, -t * 0.22)).r;
                half smoke2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv * 2.1 + float2(-t * 0.16, -t * 0.14)).r;
                half smoke = saturate(smoke1 * 0.6h + smoke2 * 0.4h);

                // Slight spectral heat distortion on the curse sigil
                float2 sigilUv = IN.uv + (float2(smoke1 - 0.5, smoke2 - 0.5)) * 0.018;
                half4 texSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, sigilUv);
                half sigilLuma = max(texSample.r, max(texSample.g, texSample.b)) * max(texSample.a, 0.001h);
                // Support both alpha-masked PNGs and black-background luminance masks
                half sigilMask = saturate(max(sigilLuma, texSample.r * radialSoft));

                // Ethereal cloudy back-halo exactly like Diablo/PoE overhead curse marks
                half backHalo = pow(saturate(1.0h - (half)r), 1.8h) * (0.45h + 0.65h * smoke) * _HaloStrength;

                half pulse = (half)(0.84 + 0.18 * sin(t * _PulseSpeed));
                half coreMask = smoothstep(0.45h, 0.90h, sigilMask);
                half3 rgb = lerp(_Color.rgb, _CoreColor.rgb, coreMask) * _EmissionPower * pulse * IN.color.rgb;
                half alpha = saturate((sigilMask * 0.98h + backHalo * 0.55h) * radialSoft * _Color.a * _Alpha * IN.color.a);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
