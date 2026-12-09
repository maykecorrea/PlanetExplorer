Shader "PlanetDiscover/Environment/ZoneADecal"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Opacity ("Opacity", Range(0, 1)) = 0.85
        _EdgeSoftness ("Edge Softness", Range(0.05, 0.5)) = 0.28
        _AlphaMode ("Alpha Mode (0=Radial, 1=DarkenMask, 2=BrightMask)", Float) = 0
        _MaskThreshold ("Mask Threshold", Range(0, 1)) = 0.22
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-25" }

        // Forward depth-projected ground decal (mesma técnica estável de PD_GenesisGroundDecal:
        // funciona em URP 17 / Unity 6 sem erro magenta do DecalDrawErrorSystem e filtra vegetação/personagens pela normal).
        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode"="UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Opacity;
                half _EdgeSoftness;
                half _AlphaMode;
                half _MaskThreshold;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float2 screenUV = IN.positionCS.xy / _ScaledScreenParams.xy;
            #if UNITY_REVERSED_Z
                float rawDepth = SampleSceneDepth(screenUV);
            #else
                float rawDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, SampleSceneDepth(screenUV));
            #endif
                float3 worldPos = ComputeWorldSpacePosition(screenUV, rawDepth, UNITY_MATRIX_I_VP);
                float3 objPos = TransformWorldToObject(worldPos);

                // Caixa unitária [-0.5, 0.5] com projeção vertical ao longo de Y local
                if (any(abs(objPos) > 0.5)) discard;

                // Só superfícies de solo (normal apontando para cima): evita pintar arbustos, grama ou pernas
                float3 nrm = normalize(cross(ddy(worldPos), ddx(worldPos)));
                half groundMask = smoothstep(0.55, 0.85, abs(nrm.y));

                float2 uv = objPos.xz + 0.5;
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * _BaseMap_ST.xy + _BaseMap_ST.zw);
                half3 col = tex.rgb * _BaseColor.rgb;

                // Borda elíptica orgânica suave (zero retângulo duro)
                float2 d = (uv - 0.5) * 2.0;
                float organicWarp = (sin(worldPos.x * 1.37 + worldPos.z * 0.91) * 0.09
                                   + cos(worldPos.x * 2.83 - worldPos.z * 2.17) * 0.06);
                float r = length(d) + organicWarp;
                half edgeFade = saturate(1.0 - smoothstep(1.0 - _EdgeSoftness * 2.2, 1.0, r));
                edgeFade = edgeFade * edgeFade * (3.0 - 2.0 * edgeFade);
                half depthFade = saturate(1.0 - smoothstep(0.30, 0.50, abs(objPos.y)));

                half luma = dot(tex.rgb, half3(0.299, 0.587, 0.114));
                half contentMask = 1.0;
                if (_AlphaMode > 1.5)
                {
                    // Bright-on-black mask (oil sheen / embers)
                    contentMask = smoothstep(_MaskThreshold, _MaskThreshold + 0.35, luma);
                }
                else if (_AlphaMode > 0.5)
                {
                    // Dark-on-sand mask (scorch, cracks, footprints)
                    contentMask = smoothstep(0.82, _MaskThreshold, luma);
                }

                half alpha = _Opacity * _BaseColor.a * edgeFade * depthFade * groundMask * contentMask;
                if (alpha <= 0.002) discard;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
