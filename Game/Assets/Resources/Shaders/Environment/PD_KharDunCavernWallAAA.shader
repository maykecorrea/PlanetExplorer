// Planet Discover · Fase 1 (Khar-Dûn) · Paredões de Caverna AAA (Cenários B & C, SRP-Batcher-safe).
// Projeção triplanar verdadeira em espaço de mundo (zero costuras UV, zero degraus, zero inversão em quinas):
//   - Albedo, normal (whiteout em espaço de mundo) e veios emissivos amostrados por posWS * _TriplanarScale
//     com pesos abs(normalWS)^4 normalizados.
//   - Ruído procedural 3D multi-escala (posWS) para quebra macro de rocha (albedo, matiz sutil e smoothness)
//     sem repetição visível em grandes paredões e sem estiramento vertical.
//   - Oclusão de contato parede-piso (smoothstep de _FloorAOBaseY até _FloorAOBaseY + _FloorAOHeight) com
//     quebra orgânica sutil, assentando a rocha no chão da caverna.
//   - Piso de GI de caverna profunda (indigo-slate) para faces perpendiculares fora do limite de luzes do Forward.
//   - Rim de silhueta superior (_TopRimColor) para destacar paredões altos contra o teto escuro.
//   - Único HLSLINCLUDE + CBUFFER_START(UnityPerMaterial) compartilhado em todos os 4 passes (zero UsePass).
Shader "PlanetDiscover/KharDun/CavernWallAAA"
{
    Properties
    {
        [MainTexture] _BaseMap("Wall Albedo", 2D) = "grey" {}
        [Normal] _BumpMap("Wall Normal", 2D) = "bump" {}
        _EmissionMap("Vein Emissive", 2D) = "black" {}
        [MainColor] _BaseColor("Base Color", Color) = (0.95, 0.90, 1.00, 1)
        _EmissionColor("Emission Color", Color) = (0.48, 0.32, 0.70, 1)
        _BumpScale("Normal Strength", Range(0, 2.5)) = 1.65
        _Smoothness("Smoothness", Range(0, 1)) = 0.28
        _Metallic("Metallic", Range(0, 1)) = 0.08
        _TriplanarScale("World Tile Scale", Float) = 0.20
        _MacroVariation("Macro Rock Breakup", Range(0, 1)) = 0.28
        _AmbientFloorColor("Deep Cavern GI Floor", Color) = (0.14, 0.16, 0.24, 1)
        _FloorAOBaseY("Floor Contact AO Base Y", Float) = 0.90
        _FloorAOHeight("Floor Contact AO Height", Float) = 1.85
        _FloorAOStrength("Floor Contact AO Strength", Range(0, 1)) = 0.52
        _TopRimColor("Silhouette Rim Color", Color) = (0.04, 0.05, 0.09, 1)
        _TopRimRange("Rim Height Range (Min,Max)", Vector) = (6.0, 24.0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);     SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);
        TEXTURE2D(_EmissionMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4  _BaseColor;
            half4  _EmissionColor;
            half   _BumpScale;
            half   _Smoothness;
            half   _Metallic;
            float  _TriplanarScale;
            half   _MacroVariation;
            half4  _AmbientFloorColor;
            float  _FloorAOBaseY;
            float  _FloorAOHeight;
            half   _FloorAOStrength;
            half4  _TopRimColor;
            float4 _TopRimRange;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex WallVert
            #pragma fragment WallFrag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half   fogFactor  : TEXCOORD2;
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord : TEXCOORD3;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Sin-free 3D hash for stable multi-scale procedural rock breakup across world coordinates.
            half HashWall(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return (half)frac((p.x + p.y) * p.z);
            }

            half NoiseWall3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                half n000 = HashWall(i + float3(0.0, 0.0, 0.0));
                half n100 = HashWall(i + float3(1.0, 0.0, 0.0));
                half n010 = HashWall(i + float3(0.0, 1.0, 0.0));
                half n110 = HashWall(i + float3(1.0, 1.0, 0.0));
                half n001 = HashWall(i + float3(0.0, 0.0, 1.0));
                half n101 = HashWall(i + float3(1.0, 0.0, 1.0));
                half n011 = HashWall(i + float3(0.0, 1.0, 1.0));
                half n111 = HashWall(i + float3(1.0, 1.0, 1.0));

                half fx = (half)f.x;
                half fy = (half)f.y;
                half fz = (half)f.z;

                half nx00 = lerp(n000, n100, fx);
                half nx10 = lerp(n010, n110, fx);
                half nx01 = lerp(n001, n101, fx);
                half nx11 = lerp(n011, n111, fx);

                half nxy0 = lerp(nx00, nx10, fy);
                half nxy1 = lerp(nx01, nx11, fy);

                return lerp(nxy0, nxy1, fz);
            }

            Varyings WallVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs vp = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs vn = GetVertexNormalInputs(input.normalOS);

                output.positionCS = vp.positionCS;
                output.positionWS = vp.positionWS;
                output.normalWS = NormalizeNormalPerPixel(vn.normalWS + half3(0.0h, 0.001h, 0.0h));
                output.fogFactor = ComputeFogFactor(vp.positionCS.z);
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                output.shadowCoord = GetShadowCoord(vp);
            #endif
                return output;
            }

            half4 WallFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 posWS = input.positionWS;
                half3 nGeo = NormalizeNormalPerPixel(input.normalWS + half3(0.0h, 0.001h, 0.0h));

                // Sharpened triplanar weights: abs(normalWS)^4 normalized (seamless across corners and orientations).
                half3 an = abs(nGeo);
                half3 an2 = an * an;
                half3 triW = an2 * an2;
                triW /= max(triW.x + triW.y + triW.z, 0.001h);

                float scale = max(_TriplanarScale, 0.001);
                float2 uvX = posWS.zy * scale;
                float2 uvY = posWS.xz * scale + 0.5;
                float2 uvZ = posWS.xy * scale + 0.25;

                // Triplanar albedo.
                half3 aX = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvX).rgb;
                half3 aY = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvY).rgb;
                half3 aZ = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvZ).rgb;
                half3 albedo = (aX * triW.x + aY * triW.y + aZ * triW.z) * _BaseColor.rgb;

                // Triplanar whiteout normal blending (Ben Golus) — tangent-free, outward-safe even at high _BumpScale.
                half3 tX = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, uvX), _BumpScale);
                half3 tY = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, uvY), _BumpScale);
                half3 tZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, uvZ), _BumpScale);
                tX.z = max(abs(tX.z), 0.12h);
                tY.z = max(abs(tY.z), 0.12h);
                tZ.z = max(abs(tZ.z), 0.12h);

                half3 wX = half3(tX.xy + nGeo.zy, tX.z * nGeo.x).zyx;
                half3 wY = half3(tY.xy + nGeo.xz, tY.z * nGeo.y).xzy;
                half3 wZ = half3(tZ.xy + nGeo.xy, tZ.z * nGeo.z);
                half3 normalWS = NormalizeNormalPerPixel(wX * triW.x + wY * triW.y + wZ * triW.z + half3(0.0h, 0.001h, 0.0h));

                // Triplanar emissive mineral veins.
                half3 eX = SAMPLE_TEXTURE2D(_EmissionMap, sampler_BaseMap, uvX).rgb;
                half3 eY = SAMPLE_TEXTURE2D(_EmissionMap, sampler_BaseMap, uvY).rgb;
                half3 eZ = SAMPLE_TEXTURE2D(_EmissionMap, sampler_BaseMap, uvZ).rgb;
                half3 veinTex = eX * triW.x + eY * triW.y + eZ * triW.z;

                // Multi-scale 3D procedural macro rock breakup (zero vertical stretching on cliffs).
                half nBroad = NoiseWall3D(posWS * 0.065);
                half nMed = NoiseWall3D(posWS * 0.19 + float3(13.7, 5.3, 21.1));
                half nStrata = NoiseWall3D(float3(posWS.x * 0.04, posWS.y * 0.34, posWS.z * 0.04) + float3(4.1, 11.7, 2.9));
                half macro = saturate(nBroad * 0.50h + nMed * 0.32h + nStrata * 0.18h);

                half macroVal = lerp(1.0h - _MacroVariation, 1.0h + _MacroVariation * 0.72h, macro);
                half3 macroTint = lerp(half3(0.90h, 0.92h, 1.05h), half3(1.06h, 1.00h, 0.94h), nBroad);
                albedo *= lerp(half3(1.0h, 1.0h, 1.0h), macroTint, _MacroVariation * 0.65h) * macroVal;

                half smoothness = saturate(_Smoothness + (nMed - 0.5h) * 0.24h * _MacroVariation);

                // Wall-to-floor contact AO grounding stone organically into the cavern floor.
                float aoTopY = _FloorAOBaseY + max(_FloorAOHeight, 0.001);
                half floorFactor = (half)smoothstep(_FloorAOBaseY, aoTopY, posWS.y);
                half floorContact = saturate(floorFactor * lerp(0.86h, 1.12h, nMed));
                half ao = lerp(1.0h - _FloorAOStrength * 0.73h, 1.0h, floorContact);
                albedo *= lerp(1.0h - _FloorAOStrength * 0.23h, 1.0h, floorContact);

                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);

                // Subtle height silhouette rim so high cliffs separate cleanly from dark cavern ceilings.
                float rimMaxY = max(_TopRimRange.y, _TopRimRange.x + 0.001);
                half rimHeight = (half)smoothstep(_TopRimRange.x, rimMaxY, posWS.y);
                half upMask = saturate(normalWS.y * 0.55h + 0.45h);
                half oneMinusV = saturate(1.0h - saturate(dot(normalWS, viewDirWS)));
                half fresnel = oneMinusV * oneMinusV * (0.45h + 0.55h * oneMinusV);
                half rimMask = rimHeight * saturate(upMask * 0.55h + fresnel * 0.65h) * (0.70h + 0.30h * nMed);
                half3 rimEmission = _TopRimColor.rgb * rimMask;

                half3 veinEmission = veinTex * _EmissionColor.rgb * lerp(0.72h, 1.18h, macro) * lerp(0.65h, 1.0h, ao);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = saturate(albedo);
                surfaceData.metallic = _Metallic;
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = half3(0.0h, 0.0h, 1.0h);
                surfaceData.emission = veinEmission + rimEmission;
                surfaceData.occlusion = ao;
                surfaceData.alpha = 1.0h;

                InputData inputData = (InputData)0;
                inputData.positionWS = posWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                inputData.shadowCoord = input.shadowCoord;
            #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(posWS);
            #else
                inputData.shadowCoord = float4(0, 0, 0, 0);
            #endif
                inputData.fogCoord = InitializeInputDataFog(float4(posWS, 1.0), input.fogFactor);
                inputData.vertexLighting = half3(0.0h, 0.0h, 0.0h);
                inputData.bakedGI = max(SampleSH(inputData.normalWS), _AmbientFloorColor.rgb * lerp(0.78h, 1.0h, ao));
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = 1.0h;
                return color;
            }
            ENDHLSL
        }

        // Passes próprios SRP-Batcher-safe compartilhando o mesmo UnityPerMaterial do ForwardLit.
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
