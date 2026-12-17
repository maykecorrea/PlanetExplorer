Shader "PlanetDiscover/VFX/HangarForgeHoloRing"
{
    Properties
    {
        _BaseMap ("Radial Glow / Hologram Texture (RGBA)", 2D) = "white" {}
        [HDR] _TintColor ("HDR Tint Color", Color) = (0.28, 1.35, 1.65, 1.0)
        _Intensity ("Global HDR Intensity", Range(0.0, 5.0)) = 1.35
        _RotateSpeed ("UV Rotation Speed (rad/s)", Float) = 0.45
        _PulseSpeed ("Pulse Frequency", Float) = 2.4
        _PulseAmp ("Pulse Amplitude", Range(0.0, 0.6)) = 0.18
        _ScanStrength ("Holographic Scanline Strength", Range(0.0, 1.0)) = 0.28
        _ScanSpeed ("Radial Scan Sweep Speed", Float) = 0.75
        _Alpha ("Global Opacity", Range(0.0, 1.5)) = 0.85
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+35"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "HangarForgeHoloRingForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _TintColor;
                float  _Intensity;
                float  _RotateSpeed;
                float  _PulseSpeed;
                float  _PulseAmp;
                float  _ScanStrength;
                float  _ScanSpeed;
                float  _Alpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 centered = IN.uv * 2.0 - 1.0;
                float radius = length(centered);
                // Hard mathematical circular clip guarantees ZERO square borders on any quad
                float radialGuard = 1.0 - smoothstep(0.84, 0.99, radius);
                if (radialGuard <= 0.001) discard;

                float ang = _Time.y * _RotateSpeed;
                float ca = cos(ang);
                float sa = sin(ang);
                float2 rotCentered = float2(
                    centered.x * ca - centered.y * sa,
                    centered.x * sa + centered.y * ca
                );
                float2 sampleUV = rotCentered * 0.5 + 0.5;

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, sampleUV);

                // Breathing pulse + delicate outward holographic radar sweep wave
                float pulse = 1.0 + sin(_Time.y * _PulseSpeed) * _PulseAmp;
                float sweepPhase = frac(_Time.y * _ScanSpeed);
                float sweepWave = exp(-pow((radius - sweepPhase * 0.92) * 9.0, 2.0)) * _ScanStrength;
                float scanLines = 1.0 - (_ScanStrength * 0.22) * (0.5 + 0.5 * sin(IN.positionWS.y * 95.0 - _Time.y * 8.0));

                half3 hdrCol = tex.rgb * IN.color.rgb * _TintColor.rgb * (half)(_Intensity * pulse * scanLines);
                hdrCol += _TintColor.rgb * (half)(sweepWave * 0.65 * radialGuard);

                half finalAlpha = saturate(tex.a * (half)radialGuard * IN.color.a * _TintColor.a * (half)_Alpha);
                if (finalAlpha <= 0.003h) discard;
                return half4(hdrCol, finalAlpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
