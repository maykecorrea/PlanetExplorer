Shader "PlanetDiscover/Characters/ModularBodyPBR"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Albedo (2K PBR)", 2D) = "white" {}
        [MainColor]   _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [Normal]      _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0.0, 2.0)) = 1.0
        _MetallicGlossMap ("Metallic (R) Smoothness (A)", 2D) = "white" {}
        _Metallic ("Metallic", Range(0.0, 1.0)) = 0.0
        _Smoothness ("Smoothness", Range(0.0, 1.0)) = 0.42
        _OcclusionMap ("Occlusion", 2D) = "white" {}
        _OcclusionStrength ("Occlusion Strength", Range(0.0, 1.0)) = 1.0
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _EmissionMap ("Emission Map", 2D) = "black" {}

        [Header(Modular Tactical Undersuit and Alpha Discard)]
        _CoveredZones ("Covered Zones (R=Torso G=Arms B=Legs A=Shoulders)", Vector) = (0, 0, 0, 0)
        _DiscardMask ("Discard Mask (X=Hair0.35 Y=Hands0.70 Z=Feet1.0 W=Head)", Vector) = (0, 0, 0, 0)
        _UndersuitColor ("Tactical Undersuit Color (#101218)", Color) = (0.0627, 0.0706, 0.0941, 1.0)
        _UndersuitSmoothness ("Undersuit Smoothness (Matte)", Range(0.0, 0.4)) = 0.14
        _UndersuitMetallic ("Undersuit Metallic", Range(0.0, 0.3)) = 0.06
        _HeadClipY ("Object-Space Head Clip Height (Closed Helm)", Float) = 1.48

        [Header(Natural Skin Readability and Studio Fill)]
        _SkinAmbientFloor ("Skin Minimum Ambient Floor", Range(0.0, 0.5)) = 0.22
        _SkinSubsurfaceWrap ("Skin Warm Subsurface Wrap", Range(0.0, 0.5)) = 0.20

        [Header(Transporter Beam Dematerialize (runtime via MaterialPropertyBlock))]
        [HideInInspector] _PDBeamParams ("Beam Params (x=dissolve y=edge z=minY w=maxY)", Vector) = (0, 0.08, 0, 2)
        [HideInInspector][HDR] _PDBeamColor ("Beam Edge Color (a=shimmer)", Color) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "UniversalMaterialType" = "Lit"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4  _BaseColor;
            half   _BumpScale;
            half   _Metallic;
            half   _Smoothness;
            half   _OcclusionStrength;
            half4  _EmissionColor;
            float4 _CoveredZones;
            float4 _DiscardMask;
            half4  _UndersuitColor;
            half   _UndersuitSmoothness;
            half   _UndersuitMetallic;
            float  _HeadClipY;
            half   _SkinAmbientFloor;
            half   _SkinSubsurfaceWrap;
            float4 _PDBeamParams;
            half4  _PDBeamColor;
        CBUFFER_END

        #include "VFX/PD_TransporterBeam.hlsl"

        // Avalia descarte de vértices/fragmentos nas bandas do canal A da Vertex Color:
        // 0.00 = cabeça/corpo, 0.35 = cabelo acima do crânio, 0.70 = mãos/dedos, 1.00 = pés/dedos.
        inline void ApplyModularDiscard(half vertAlpha, float posOSY)
        {
            float discardHit = 0.0;
            // X = Cabelo (banda ~0.35)
            if (_DiscardMask.x > 0.5 && abs(vertAlpha - 0.35h) < 0.14h)
                discardHit = 1.0;
            // Y = Mãos / Dedos (banda ~0.70)
            if (_DiscardMask.y > 0.5 && abs(vertAlpha - 0.70h) < 0.14h)
                discardHit = 1.0;
            // Z = Pés / Dedos (banda ~1.00)
            if (_DiscardMask.z > 0.5 && vertAlpha > 0.86h)
                discardHit = 1.0;
            // W = Cabeça completa para elmos fechados
            if (_DiscardMask.w > 0.5 && (posOSY >= _HeadClipY || abs(vertAlpha - 0.35h) < 0.14h))
                discardHit = 1.0;

            clip(0.5 - discardHit);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_OcclusionMap);     SAMPLER(sampler_OcclusionMap);
            TEXTURE2D(_EmissionMap);      SAMPLER(sampler_EmissionMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                float2 uv2        : TEXCOORD1; // x=1: cabelo/nuca sob elmo fechado (HeadHide)
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3  normalWS   : TEXCOORD2;
                half4  tangentWS  : TEXCOORD3;
                half4  vertColor  : TEXCOORD4;
                float  posOSY     : TEXCOORD5;
                half   fogFactor  : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                VertexPositionInputs posIn = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normIn = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posIn.positionCS;
                OUT.positionWS = posIn.positionWS;
                OUT.normalWS = normIn.normalWS;
                real sign = IN.tangentOS.w * GetOddNegativeScale();
                OUT.tangentWS = half4(normIn.tangentWS.xyz, sign);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.vertColor = IN.color;
                OUT.posOSY = IN.positionOS.y + IN.uv2.x * 100.0; // HeadHide: marcado some junto com a cabeça
                OUT.fogFactor = ComputeFogFactor(posIn.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                // 1. Alpha Discard nas extremidades (cabelo / mãos / pés / elmo fechado)
                ApplyModularDiscard(IN.vertColor.a, IN.posOSY);
                PDBeamClip(IN.positionWS); // teletransporte: desmaterialização (no-op quando inativo)

                // 2. Amostragem PBR 2K da pele / traje base
                half4 albedoSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                half4 mgSample = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, IN.uv);
                half  aoSample = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, IN.uv).g;
                half3 emSample = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb * _EmissionColor.rgb;
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);

                // 3. Máscara de Segunda Pele Tática Fosca (#101218) nas regiões cobertas por armadura (R=Torso, G=Arms, B=Legs)
                // R (v3) = 0.5*max(deltoide, s(tronco)) + 0.5*tronco: sem ombreira (A=0) o deltoide continua pele -> sat(2R-1);
                // com ombreira medida (A=1) deltoide + tronco viram segunda pele -> sat(2R).
                half torsoZone = _CoveredZones.a > 0.5h ? saturate(IN.vertColor.r * 2.0h) : saturate(IN.vertColor.r * 2.0h - 1.0h);
                half covered = saturate(dot(half3(torsoZone, IN.vertColor.g, IN.vertColor.b), (half3)_CoveredZones.rgb));
                half undersuitBlend = smoothstep(0.18h, 0.55h, covered);
                half skinMask = 1.0h - undersuitBlend;

                half3 finalAlbedo = lerp(albedoSample.rgb, _UndersuitColor.rgb, undersuitBlend);
                half  finalMetallic = lerp(mgSample.r * _Metallic, _UndersuitMetallic, undersuitBlend);
                half  finalSmoothness = lerp(mgSample.a * _Smoothness, _UndersuitSmoothness, undersuitBlend);
                half  finalOcclusion = lerp(1.0h, aoSample, _OcclusionStrength);
                half3 finalEmission = lerp(emSample, half3(0.0h, 0.0h, 0.0h), undersuitBlend);

                // Atenua micro-relevo de pele sob a malha da segunda pele tática
                normalTS = normalize(lerp(normalTS, half3(0.0h, 0.0h, 1.0h), undersuitBlend * 0.65h));

                // Guarda anti-tangente degenerada: garante normalWS válida mesmo sem tangentes baked
                half3 geomN = NormalizeNormalPerPixel(IN.normalWS);
                half3 normalWS = geomN;
                half tanLenSq = dot(IN.tangentWS.xyz, IN.tangentWS.xyz);
                if (tanLenSq > 1e-4h)
                {
                    half3 tanWS = IN.tangentWS.xyz * rsqrt(tanLenSq);
                    half3 bitangent = cross(geomN, tanWS) * IN.tangentWS.w;
                    normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, half3x3(tanWS, bitangent, geomN)));
                }

                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);

                // Piso mínimo de GI hemisférico para pele humana nunca escurecer para carvão em cenas escuras/estúdio
                half upMask = saturate(normalWS.y * 0.5h + 0.5h);
                half3 minHemiGI = lerp(half3(0.72h, 0.78h, 0.88h), half3(1.00h, 0.96h, 0.92h), upMask)
                                * (_SkinAmbientFloor * lerp(0.45h, 1.0h, skinMask));
                half3 sampledSH = SampleSH(normalWS);

                // Wrap difuso quente suave (subsurface scattering leve na pele exposta)
                Light mainL = GetMainLight(shadowCoord);
                half ndlRaw = dot(normalWS, mainL.direction);
                half wrapBand = saturate((ndlRaw + 0.45h) / 1.45h) * (1.0h - saturate(ndlRaw));
                half3 sssScatter = finalAlbedo * half3(1.00h, 0.62h, 0.46h) * mainL.color
                                 * (wrapBand * _SkinSubsurfaceWrap * skinMask * (0.45h + 0.55h * mainL.shadowAttenuation));

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = shadowCoord;
                inputData.fogCoord = InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogFactor);
                inputData.bakedGI = max(sampledSH, minHemiGI);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = finalAlbedo;
                surfaceData.metallic = finalMetallic;
                surfaceData.specular = half3(0, 0, 0);
                surfaceData.smoothness = finalSmoothness;
                surfaceData.occlusion = finalOcclusion;
                surfaceData.emission = finalEmission + sssScatter + PDBeamEmission(IN.positionWS, normalWS, viewDirWS);
                surfaceData.alpha = 1.0h;

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct ShadowAttr
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv2        : TEXCOORD1;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVar
            {
                float4 positionCS : SV_POSITION;
                half   vertAlpha  : TEXCOORD0;
                float  posOSY     : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            ShadowVar ShadowVert(ShadowAttr IN)
            {
                ShadowVar OUT = (ShadowVar)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                OUT.positionWS = posWS;
                OUT.vertAlpha = IN.color.a;
                OUT.posOSY = IN.positionOS.y + IN.uv2.x * 100.0; // HeadHide: marcado some junto com a cabeça
                return OUT;
            }

            half4 ShadowFrag(ShadowVar IN) : SV_Target
            {
                ApplyModularDiscard(IN.vertAlpha, IN.posOSY);
                PDBeamClip(IN.positionWS);
                return 0;
            }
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
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct DepthAttr
            {
                float4 positionOS : POSITION;
                float2 uv2        : TEXCOORD1;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVar
            {
                float4 positionCS : SV_POSITION;
                half   vertAlpha  : TEXCOORD0;
                float  posOSY     : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            DepthVar DepthVert(DepthAttr IN)
            {
                DepthVar OUT = (DepthVar)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.vertAlpha = IN.color.a;
                OUT.posOSY = IN.positionOS.y + IN.uv2.x * 100.0; // HeadHide: marcado some junto com a cabeça
                return OUT;
            }

            half DepthFrag(DepthVar IN) : SV_Target
            {
                ApplyModularDiscard(IN.vertAlpha, IN.posOSY);
                PDBeamClip(IN.positionWS);
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
