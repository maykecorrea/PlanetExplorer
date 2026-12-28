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

                float v = saturate(input.uv.y);

                // Taper width slightly at tail and nose for a sleek energy capsule without clipping quad edges.
                float widthProfile = lerp(0.72, 1.0, smoothstep(0.0, 0.18, v))
                                   * lerp(1.0, 0.76, smoothstep(0.84, 1.0, v));

                float distFromCenter = abs(input.uv.x - 0.5) * 2.0;
                float radial = 1.0 - saturate(distFromCenter / max(widthProfile, 0.0001));
                float edgeGuard = smoothstep(0.0, 0.14, radial);

                // Bright hot tapered capsule (1.0 - smoothstep avoids edge0 > edge1 UB on Metal/Vulkan/GLES).
                float capsuleFade = smoothstep(0.0, 0.10, v) * (1.0 - smoothstep(0.88, 1.0, v));
                float noseSurge = smoothstep(0.58, 0.88, v);
                float longitudinalBoost = lerp(0.88, 1.18, v) + noseSurge * 0.42;

                // NaN-safe pow guards for strict HLSL/Metal/Vulkan targets where radial == 0 at quad edges.
                float coreSharpness = max(_CoreSharpness, 1.0);
                float core = pow(max(radial, 0.0001), coreSharpness);
                float midPlasma = pow(max(radial, 0.0001), max(coreSharpness * 0.55, 1.25)) * edgeGuard;
                float halo = pow(max(radial, 0.0001), 1.25) * edgeGuard;

                // Saturated outer plasma halo + crisp white-hot inner filament (no blown-out flat white box).
                float3 beamRgb = max(_BeamColor.rgb, 0.0);
                float3 outerGlow = beamRgb * (1.15 * halo + 0.45 * midPlasma);
                float3 coreHot = lerp(beamRgb * 1.10, float3(5.4, 5.25, 5.05), 0.80);

                float3 col = lerp(outerGlow, coreHot, core) * capsuleFade * longitudinalBoost * edgeGuard;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
