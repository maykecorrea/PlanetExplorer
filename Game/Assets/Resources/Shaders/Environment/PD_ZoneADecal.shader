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
        Tags { "RenderType"="Overlay" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" }

        // Pass 1: URP Decal ScreenSpace / Forward+ Projector
        Pass
        {
            Name "DecalScreenSpaceProjector"
            Tags { "LightMode"="DecalScreenSpaceProjector" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Front
            ZTest Greater

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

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
                float3 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 screenPos  : TEXCOORD0;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS);
                OUT.screenPos = ComputeScreenPos(OUT.positionCS);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float2 screenUV = IN.screenPos.xy / IN.screenPos.w;
                float rawDepth = SampleSceneDepth(screenUV);
                float3 worldPos = ComputeWorldSpacePosition(screenUV, rawDepth, UNITY_MATRIX_I_VP);
                float3 objPos = TransformWorldToObject(worldPos);

                // URP DecalProjector volume is [-0.5, 0.5] in local space
                clip(0.5 - abs(objPos));

                float2 uv = objPos.xy + 0.5;
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * _BaseMap_ST.xy + _BaseMap_ST.zw);
                half3 col = tex.rgb * _BaseColor.rgb;

                // Soft elliptical edge fade so JPG textures never show hard rectangular edges
                float2 d = (uv - 0.5) * 2.0;
                float organicWarp = (sin(worldPos.x * 1.37 + worldPos.z * 0.91) * 0.09
                                   + cos(worldPos.x * 2.83 - worldPos.z * 2.17) * 0.06);
                float r = length(d) + organicWarp;
                half edgeFade = saturate(1.0 - smoothstep(1.0 - _EdgeSoftness * 2.2, 1.0, r));
                edgeFade = edgeFade * edgeFade * (3.0 - 2.0 * edgeFade);
                half depthFade = saturate(1.0 - smoothstep(0.30, 0.5, abs(objPos.z)));

                half luma = dot(tex.rgb, half3(0.299, 0.587, 0.114));
                half contentMask = 1.0;
                if (_AlphaMode > 1.5)
                {
                    // Bright-on-black mask (e.g. oil sheen / embers)
                    contentMask = smoothstep(_MaskThreshold, _MaskThreshold + 0.35, luma);
                }
                else if (_AlphaMode > 0.5)
                {
                    // Dark-on-sand mask (e.g. scorch, cracks, footprints)
                    contentMask = smoothstep(0.82, _MaskThreshold, luma);
                }

                half alpha = _Opacity * _BaseColor.a * edgeFade * depthFade * contentMask;
                return half4(col, alpha);
            }
            ENDHLSL
        }

        // Pass 2: URP DBuffer Projector (DBuffer Albedo)
        Pass
        {
            Name "DBufferProjector"
            Tags { "LightMode"="DBufferProjector" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Front
            ZTest Greater

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5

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
                float3 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 screenPos  : TEXCOORD0;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS);
                OUT.screenPos = ComputeScreenPos(OUT.positionCS);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float2 screenUV = IN.screenPos.xy / IN.screenPos.w;
                float rawDepth = SampleSceneDepth(screenUV);
                float3 worldPos = ComputeWorldSpacePosition(screenUV, rawDepth, UNITY_MATRIX_I_VP);
                float3 objPos = TransformWorldToObject(worldPos);

                clip(0.5 - abs(objPos));

                float2 uv = objPos.xy + 0.5;
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * _BaseMap_ST.xy + _BaseMap_ST.zw);
                half3 col = tex.rgb * _BaseColor.rgb;

                float2 d = (uv - 0.5) * 2.0;
                float organicWarp = (sin(worldPos.x * 1.37 + worldPos.z * 0.91) * 0.09
                                   + cos(worldPos.x * 2.83 - worldPos.z * 2.17) * 0.06);
                float r = length(d) + organicWarp;
                half edgeFade = saturate(1.0 - smoothstep(1.0 - _EdgeSoftness * 2.2, 1.0, r));
                edgeFade = edgeFade * edgeFade * (3.0 - 2.0 * edgeFade);
                half depthFade = saturate(1.0 - smoothstep(0.30, 0.5, abs(objPos.z)));

                half luma = dot(tex.rgb, half3(0.299, 0.587, 0.114));
                half contentMask = 1.0;
                if (_AlphaMode > 1.5)
                    contentMask = smoothstep(_MaskThreshold, _MaskThreshold + 0.35, luma);
                else if (_AlphaMode > 0.5)
                    contentMask = smoothstep(0.82, _MaskThreshold, luma);

                half alpha = _Opacity * _BaseColor.a * edgeFade * depthFade * contentMask;
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
