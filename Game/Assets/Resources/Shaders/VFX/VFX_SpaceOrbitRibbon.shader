Shader "PlanetDiscover/VFX/SpaceOrbitRibbon"
{
    Properties
    {
        [HDR] _BaseColor ("Orbit Color", Color) = (0.35, 0.78, 1.0, 0.45)
        _PulseSpeed ("Starlight Pulse Speed", Float) = 0.42
        _PulseFreq ("Pulse Frequency", Float) = 6.0
        _CoreSharpness ("Core Filament Sharpness", Range(6.0, 48.0)) = 26.0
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
            Name "VFX_SpaceOrbitRibbon"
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

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _PulseSpeed;
                float _PulseFreq;
                half _CoreSharpness;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformWorldToHClip(TransformObjectToWorld(IN.positionOS.xyz));
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float v = abs(IN.uv.y * 2.0 - 1.0); // 0 = center filament, 1 = quad edge
                float core = exp(-v * v * _CoreSharpness);
                float halo = pow(max(saturate(1.0 - v), 0.0001), 3.4) * 0.34;
                float edgeMask = saturate(1.0 - smoothstep(0.65, 1.0, v));

                // Gentle sweeping starlight energy pulse along the orbit loop
                float wave1 = pow(saturate(sin(IN.uv.x * 6.2831853 * _PulseFreq - _Time.y * _PulseSpeed) * 0.5 + 0.5), 6.0);
                float pulse = 0.72 + 0.55 * wave1;

                half3 baseRgb = IN.color.rgb * _BaseColor.rgb;
                half3 hotRgb = lerp(baseRgb, half3(1.0h, 0.98h, 1.0h), saturate((half)core * 0.55h));
                half alpha = saturate((half)((core + halo) * edgeMask * pulse) * IN.color.a * _BaseColor.a);
                return half4(hotRgb * (half)pulse, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
