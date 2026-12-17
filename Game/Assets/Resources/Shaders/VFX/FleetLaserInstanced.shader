Shader "PlanetDiscover/URP/FleetLaserInstanced"
{
    Properties
    {
        [HDR] _BeamColor ("HDR Laser Color", Color) = (0.4, 2.8, 3.5, 1.0)
        _CoreSharpness ("White Core Sharpness", Range(1.0, 8.0)) = 3.5
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline"="UniversalPipeline"
            "Queue"="Transparent"
            "RenderType"="Transparent"
        }

        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ForwardInstancedLaser"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _BeamColor;
                float _CoreSharpness;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                // Gradiente radial suave + afilamento nas extremidades do pulso
                float radial = 1.0 - saturate(abs(input.uv.x - 0.5) * 2.0);
                float tipFade = sin(saturate(input.uv.y) * 3.14159265);
                float core = pow(radial, _CoreSharpness);

                float3 col = lerp(_BeamColor.rgb * radial, float3(3.2, 3.2, 3.2), core) * tipFade;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
