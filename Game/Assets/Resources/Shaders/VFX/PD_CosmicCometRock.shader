Shader "PlanetDiscover/VFX/CosmicCometRock"
{
    Properties
    {
        _BaseMap ("Obsidian Rock Albedo", 2D) = "black" {}
        _BumpMap ("Obsidian Rock Normal", 2D) = "bump" {}
        _FissureMap ("Incandescent Fissures Mask", 2D) = "black" {}
        _BaseColor ("Obsidian Rock Tint", Color) = (0.14, 0.16, 0.22, 1.0)
        [HDR] _FissureColor ("Fissure Plasma/Magma HDR", Color) = (3.40, 1.45, 0.32, 1.0)
        [HDR] _BowShockColor ("Leading Bow-Shock Heat HDR", Color) = (4.20, 2.80, 1.40, 1.0)
        [HDR] _RimColor ("Cosmic Silhouette Rim HDR", Color) = (1.60, 0.90, 0.45, 1.0)
        _VelocityDirWS ("Travel Direction WS", Vector) = (0, 0, 1, 0)
        _BumpScale ("Normal Strength", Range(0.0, 2.5)) = 1.45
        _TriplanarScale ("Triplanar Tiling", Float) = 1.65
        _FissurePulse ("Fissure Pulse Speed", Float) = 2.8
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);
        SAMPLER(sampler_BumpMap);
        TEXTURE2D(_FissureMap);
        SAMPLER(sampler_FissureMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BumpMap_ST;
            float4 _FissureMap_ST;
            half4 _BaseColor;
            half4 _FissureColor;
            half4 _BowShockColor;
            half4 _RimColor;
            float4 _VelocityDirWS;
            float _BumpScale;
            float _TriplanarScale;
            float _FissurePulse;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "CosmicCometRockForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 posOS : TEXCOORD0;
                float3 normalOS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 viewDirWS : TEXCOORD3;
            };

            half3 SampleTriplanarRGB(TEXTURE2D_PARAM(tex, samp), float3 p, float3 w)
            {
                half3 cx = SAMPLE_TEXTURE2D(tex, samp, p.yz).rgb;
                half3 cy = SAMPLE_TEXTURE2D(tex, samp, p.xz).rgb;
                half3 cz = SAMPLE_TEXTURE2D(tex, samp, p.xy).rgb;
                return cx * (half)w.x + cy * (half)w.y + cz * (half)w.z;
            }

            half SampleTriplanarR(TEXTURE2D_PARAM(tex, samp), float3 p, float3 w)
            {
                half cx = SAMPLE_TEXTURE2D(tex, samp, p.yz).r;
                half cy = SAMPLE_TEXTURE2D(tex, samp, p.xz).r;
                half cz = SAMPLE_TEXTURE2D(tex, samp, p.xy).r;
                return cx * (half)w.x + cy * (half)w.y + cz * (half)w.z;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.posOS = IN.positionOS.xyz;
                OUT.normalOS = normalize(IN.normalOS);
                OUT.normalWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 nOS = normalize(IN.normalOS);
                float3 triW = pow(abs(nOS), 4.0);
                triW /= max(triW.x + triW.y + triW.z, 0.0001);
                float3 p = IN.posOS * _TriplanarScale;

                // Seamless charred black obsidian volcanic stone (zero UV seams on tumbling rock!)
                half3 rockTex = SampleTriplanarRGB(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), p, triW);
                half fissure = SampleTriplanarR(TEXTURE2D_ARGS(_FissureMap, sampler_FissureMap), p, triW);

                // Platform-safe URP UnpackNormal (DXT5nm/BC5/RGB) rotated cleanly with tumbling rock
                half3 nx = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, p.yz));
                half3 ny = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, p.xz));
                half3 nz = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, p.xy));
                float3 pertOS = normalize(nOS
                    + float3(0.0, nx.y, nx.x) * (triW.x * _BumpScale * 0.45)
                    + float3(ny.x, 0.0, ny.y) * (triW.y * _BumpScale * 0.45)
                    + float3(nz.x, nz.y, 0.0) * (triW.z * _BumpScale * 0.45));
                float3 nWS = normalize(TransformObjectToWorldNormal(pertOS));
                float3 vWS = normalize(IN.viewDirWS);

                // Crisp volcanic lighting + glossy obsidian specular glints
                Light mainLight = GetMainLight();
                float3 lDir = normalize(mainLight.direction);
                half ndl = saturate((half)dot(nWS, lDir));
                float3 halfVec = normalize(lDir + vWS);
                half spec = pow(max(saturate((half)dot(nWS, halfVec)), 0.0001h), 38.0h) * 0.55h;

                half3 albedo = rockTex * _BaseColor.rgb;
                half3 litRock = albedo * (0.28h + ndl * 1.15h * half3(mainLight.color)) + half3(0.45h, 0.55h, 0.72h) * spec;

                // Incandescent magma/plasma fissures pulsing through the black rock cracks
                float pulse = 0.78 + 0.22 * sin(_Time.y * _FissurePulse + (IN.posOS.x + IN.posOS.y + IN.posOS.z) * 5.0);
                half3 fissureGlow = _FissureColor.rgb * pow(max(fissure, 0.0001h), 1.35h) * (half)(1.65 * pulse);

                // Leading bow-shock thermal ablation: front face heading into velocity burns incandescent!
                float3 velDir = length(_VelocityDirWS.xyz) > 0.01 ? normalize(_VelocityDirWS.xyz) : float3(0, 0, 1);
                half bowFacing = saturate((half)dot(nWS, velDir));
                half bowHeat = pow(max(bowFacing, 0.0001h), 2.4h) * (0.55h + 0.75h * fissure);
                half3 bowGlow = _BowShockColor.rgb * bowHeat * (half)(0.85 + 0.15 * sin(_Time.y * 19.0));

                // Luminous Fresnel silhouette rim so the jet-black rock always pops against deep space
                half ndv = saturate((half)dot(nWS, vWS));
                half fresnel = pow(max(1.0h - ndv, 0.0001h), 2.8h);
                half3 rimGlow = _RimColor.rgb * fresnel * (0.65h + 0.45h * bowFacing);

                half3 finalRgb = litRock + fissureGlow + bowGlow + rimGlow;
                return half4(finalRgb, 1.0h);
            }
            ENDHLSL
        }

        // SRP-Batcher-safe passes sharing identical UnityPerMaterial CBUFFER (avoids FallBack URP/Lit mismatch).
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex PDShadowVert
            #pragma fragment PDDepthFragEmpty
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct PDShadowAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct PDShadowVaryings { float4 positionCS : SV_POSITION; };

            PDShadowVaryings PDShadowVert(PDShadowAttributes input)
            {
                PDShadowVaryings o = (PDShadowVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
                return o;
            }
            half4 PDDepthFragEmpty(PDShadowVaryings input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex PDDepthVert
            #pragma fragment PDDepthFrag
            #pragma multi_compile_instancing

            struct PDDepthAttributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct PDDepthVaryings { float4 positionCS : SV_POSITION; };

            PDDepthVaryings PDDepthVert(PDDepthAttributes input)
            {
                PDDepthVaryings o = (PDDepthVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }
            half PDDepthFrag(PDDepthVaryings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex PDDepthNormalsVert
            #pragma fragment PDDepthNormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_fragment _ _WRITE_RENDERING_LAYERS
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            struct PDDNAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct PDDNVaryings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            PDDNVaryings PDDepthNormalsVert(PDDNAttributes input)
            {
                PDDNVaryings o = (PDDNVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            void PDDepthNormalsFrag(PDDNVaryings input, out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
            #if defined(_GBUFFER_NORMALS_OCT)
                float3 n = normalize(input.normalWS + float3(0.0, 1e-5, 0.0));
                float2 oct = PackNormalOctQuadEncode(n);
                float2 remapped = saturate(oct * 0.5 + 0.5);
                outNormalWS = half4(PackFloat2To888(remapped), 0.0);
            #else
                outNormalWS = half4(NormalizeNormalPerPixel(input.normalWS + float3(0.0, 1e-5, 0.0)), 0.0);
            #endif
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
