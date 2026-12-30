// Planet Discover · Fase 1 (Khar-Dûn) · Piso de Caverna AAA (Cenários B & C, SRP-Batcher-safe).
// Splat por vertex color (COLOR RGBA, normalizado no shader):
//   R = DryStone (rocha/laje seca da caverna)
//   G = WetMoss (rocha úmida / musgo subterrâneo)
//   B = Rubble (escombros / cascalho fragmentado)
//   A = ScorchMineral (basalto queimado / veios minerais)
// Recursos:
//   - Poças úmidas realistas com specular/smoothness elevado e achatamento de normal.
//   - Projeção triplanar automática em saias/degraus verticais (zero estiramento em chanfros).
//   - Suporte a vertex AO de caverna (UV1.x opcional via _UseUV1AO) e tint/preenchimento legível de caverna.
//   - Brilho mineral sutil nos veios de ScorchMineral (HDR abaixo do bloom agressivo).
//   - Único HLSLINCLUDE + CBUFFER_START(UnityPerMaterial) compartilhado em todos os passes.
Shader "PlanetDiscover/KharDun/CavernFloorAAA"
{
    Properties
    {
        [MainTexture] _BaseMap("Base (fallback sombra/profundidade)", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)

        [Header(Layer R DryStone)]
        _DryStoneMap("DryStone Albedo", 2D) = "grey" {}
        [Normal] _DryStoneNormal("DryStone Normal", 2D) = "bump" {}
        _DryStoneTint("DryStone Tint", Color) = (0.78, 0.74, 0.70, 1)
        _DryStoneScale("DryStone Meters/Tile", Float) = 4.2
        _DryStoneSmoothness("DryStone Smoothness", Range(0,1)) = 0.24

        [Header(Layer G WetMoss)]
        _WetMossMap("WetMoss Albedo", 2D) = "grey" {}
        [Normal] _WetMossNormal("WetMoss Normal", 2D) = "bump" {}
        _WetMossTint("WetMoss Tint", Color) = (0.58, 0.68, 0.56, 1)
        _WetMossScale("WetMoss Meters/Tile", Float) = 3.8
        _WetMossSmoothness("WetMoss Smoothness", Range(0,1)) = 0.42

        [Header(Layer B Rubble)]
        _RubbleMap("Rubble Albedo", 2D) = "grey" {}
        [Normal] _RubbleNormal("Rubble Normal", 2D) = "bump" {}
        _RubbleTint("Rubble Tint", Color) = (0.68, 0.62, 0.56, 1)
        _RubbleScale("Rubble Meters/Tile", Float) = 3.4
        _RubbleSmoothness("Rubble Smoothness", Range(0,1)) = 0.16

        [Header(Layer A ScorchMineral)]
        _ScorchMap("ScorchMineral Albedo", 2D) = "grey" {}
        [Normal] _ScorchNormal("ScorchMineral Normal", 2D) = "bump" {}
        _ScorchTint("ScorchMineral Tint", Color) = (0.48, 0.46, 0.52, 1)
        _ScorchScale("ScorchMineral Meters/Tile", Float) = 4.8
        _ScorchSmoothness("ScorchMineral Smoothness", Range(0,1)) = 0.34
        [HDR] _MineralGlowColor("Mineral Vein Glow (HDR)", Color) = (0.14, 0.58, 0.78, 1)
        _MineralGlowStrength("Mineral Vein Glow Strength", Range(0,2)) = 0.38

        [Header(Pocas Umidas Triplanar e AO)]
        _NormalStrength("Normal Strength", Range(0,2)) = 0.95
        _HeightBlend("Height Blend Contrast", Range(0.2,4.0)) = 1.55
        _BlendDepth("Height Blend Depth", Range(0.03,0.55)) = 0.18
        _AntiTileMix("Anti-Tiling Dual Scale Mix", Range(0,1)) = 0.45
        _TriplanarSlopeStart("Slope Triplanar Start (1-up)", Range(0.05,0.6)) = 0.14
        _TriplanarSlopeEnd("Slope Triplanar End (1-up)", Range(0.2,0.85)) = 0.42
        _PuddleStrength("Puddle Strength", Range(0,1)) = 0.68
        _PuddleThreshold("Puddle Coverage Threshold", Range(0.2,0.9)) = 0.56
        _PuddleMaxY("Puddle Max World Y", Float) = 0.56
        _PuddleSmoothness("Puddle Smoothness", Range(0.5,1.0)) = 0.92
        _PuddleDarken("Puddle Albedo Darken", Range(0,0.6)) = 0.32
        _UseUV1AO("Use UV1.x as Vertex AO (0/1)", Float) = 0.0
        _AOStrength("Cavern AO Strength", Range(0,1)) = 0.65
        [HDR] _CavernAmbientFill("Cavern Readable Fill (HDR)", Color) = (0.04, 0.045, 0.055, 0)
        _CavernTint("Cavern Global Tint", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_DryStoneMap); SAMPLER(sampler_DryStoneMap);
        TEXTURE2D(_DryStoneNormal);
        TEXTURE2D(_WetMossMap);
        TEXTURE2D(_WetMossNormal);
        TEXTURE2D(_RubbleMap);
        TEXTURE2D(_RubbleNormal);
        TEXTURE2D(_ScorchMap);
        TEXTURE2D(_ScorchNormal);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _DryStoneTint;
            float _DryStoneScale;
            half _DryStoneSmoothness;
            half4 _WetMossTint;
            float _WetMossScale;
            half _WetMossSmoothness;
            half4 _RubbleTint;
            float _RubbleScale;
            half _RubbleSmoothness;
            half4 _ScorchTint;
            float _ScorchScale;
            half _ScorchSmoothness;
            half4 _MineralGlowColor;
            half _MineralGlowStrength;
            half _NormalStrength;
            half _HeightBlend;
            half _BlendDepth;
            half _AntiTileMix;
            half _TriplanarSlopeStart;
            half _TriplanarSlopeEnd;
            half _PuddleStrength;
            half _PuddleThreshold;
            float _PuddleMaxY;
            half _PuddleSmoothness;
            half _PuddleDarken;
            float _UseUV1AO;
            half _AOStrength;
            half4 _CavernAmbientFill;
            half4 _CavernTint;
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
            #pragma vertex CavernVert
            #pragma fragment CavernFrag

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
                float2 uv         : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half3  normalWS   : TEXCOORD3;
                half4  color      : TEXCOORD4;
                half   fogFactor  : TEXCOORD5;
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord : TEXCOORD6;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half CaveLuma(half3 c) { return dot(c, half3(0.299h, 0.587h, 0.114h)); }

            float2 RotUV(float2 p, float c, float s)
            {
                return float2(c * p.x - s * p.y, s * p.x + c * p.y);
            }

            half HashCave(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            half NoiseCave(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                half a = HashCave(i);
                half b = HashCave(i + float2(1.0, 0.0));
                half c = HashCave(i + float2(0.0, 1.0));
                half d = HashCave(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            void SampleCaveTriplanar(
                TEXTURE2D_PARAM(albedoTex, smp),
                TEXTURE2D_PARAM(normalTex, nsmp),
                float3 posWS,
                half3 nWS,
                float metersPerTile,
                half antiTileBlend,
                half triFactor,
                half normalScale,
                out half3 albedo,
                out half3 normalTS)
            {
                float invS = 1.0 / max(metersPerTile, 0.4);
                float2 uvY = posWS.xz * invS;
                float2 uvY2 = RotUV(uvY, 0.80902, 0.58779) * 0.49 + float2(0.41, 0.23);

                half3 aTop = lerp(
                    SAMPLE_TEXTURE2D(albedoTex, smp, uvY).rgb,
                    SAMPLE_TEXTURE2D(albedoTex, smp, uvY2).rgb,
                    antiTileBlend);
                half3 nTop = normalize(lerp(
                    UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvY), normalScale),
                    UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvY2), normalScale),
                    antiTileBlend) + half3(0.0h, 0.0h, 0.001h));

                half3 blend = abs(nWS);
                blend = pow(max(blend, half3(0.001h, 0.001h, 0.001h)), 4.0h);
                blend /= max(blend.x + blend.y + blend.z, 0.001h);

                float2 uvX = posWS.zy * invS;
                float2 uvZ = posWS.xy * invS;

                half3 aSide = SAMPLE_TEXTURE2D(albedoTex, smp, uvX).rgb * blend.x
                            + aTop * blend.y
                            + SAMPLE_TEXTURE2D(albedoTex, smp, uvZ).rgb * blend.z;
                half3 nSide = normalize(
                    UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvX), normalScale) * blend.x
                    + nTop * blend.y
                    + UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvZ), normalScale) * blend.z
                    + half3(0.0h, 0.0h, 0.001h));

                albedo = lerp(aTop, aSide, triFactor);
                normalTS = normalize(lerp(nTop, nSide, triFactor) + half3(0.0h, 0.0h, 0.001h));
            }

            Varyings CavernVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs vp = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs vn = GetVertexNormalInputs(input.normalOS);

                output.positionCS = vp.positionCS;
                output.positionWS = vp.positionWS;
                output.uv = input.uv;
                output.uv1 = input.uv1;
                output.normalWS = NormalizeNormalPerPixel(vn.normalWS);
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(vp.positionCS.z);
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                output.shadowCoord = GetShadowCoord(vp);
            #endif
                return output;
            }

            half4 CavernFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half3 nWS = NormalizeNormalPerPixel(input.normalWS);
                half upDot = max(dot(nWS, half3(0.0h, 1.0h, 0.0h)), 0.0h);
                half slope = saturate(1.0h - upDot);
                half triFactor = smoothstep(_TriplanarSlopeStart, _TriplanarSlopeEnd, slope);

                // Pesos por vertex color RGBA
                half4 w = max(input.color, 0.0h);
                half wSum = w.r + w.g + w.b + w.a;
                if (wSum < 0.001h)
                    w = half4(0.65h, 0.15h, 0.12h, 0.08h);
                else
                    w /= wSum;

                // Anti-tiling macro
                half nMacro = NoiseCave(input.positionWS.xz * 0.085);
                half nDetail = NoiseCave(RotUV(input.positionWS.xz * 0.24, 0.7071, 0.7071) + 5.7);
                half antiTile = _AntiTileMix * smoothstep(0.22h, 0.78h, nMacro);

                half3 aDry, nDry, aMoss, nMoss, aRubble, nRubble, aScorch, nScorch;
                SampleCaveTriplanar(TEXTURE2D_ARGS(_DryStoneMap, sampler_DryStoneMap), TEXTURE2D_ARGS(_DryStoneNormal, sampler_DryStoneMap), input.positionWS, nWS, _DryStoneScale, antiTile, triFactor, _NormalStrength, aDry, nDry);
                SampleCaveTriplanar(TEXTURE2D_ARGS(_WetMossMap, sampler_DryStoneMap), TEXTURE2D_ARGS(_WetMossNormal, sampler_DryStoneMap), input.positionWS, nWS, _WetMossScale, antiTile, triFactor * 0.65h, _NormalStrength, aMoss, nMoss);
                SampleCaveTriplanar(TEXTURE2D_ARGS(_RubbleMap, sampler_DryStoneMap), TEXTURE2D_ARGS(_RubbleNormal, sampler_DryStoneMap), input.positionWS, nWS, _RubbleScale, antiTile, triFactor, _NormalStrength * 1.05h, aRubble, nRubble);
                SampleCaveTriplanar(TEXTURE2D_ARGS(_ScorchMap, sampler_DryStoneMap), TEXTURE2D_ARGS(_ScorchNormal, sampler_DryStoneMap), input.positionWS, nWS, _ScorchScale, antiTile, triFactor, _NormalStrength, aScorch, nScorch);

                aDry *= _DryStoneTint.rgb;
                aMoss *= _WetMossTint.rgb;
                aRubble *= _RubbleTint.rgb;
                aScorch *= _ScorchTint.rgb;

                // Height-blend
                half4 heights = half4(CaveLuma(aDry), CaveLuma(aMoss), CaveLuma(aRubble), CaveLuma(aScorch));
                half4 hb = heights * _HeightBlend + w * 2.0h;
                half hbMax = max(max(hb.x, hb.y), max(hb.z, hb.w)) - _BlendDepth;
                half4 b = max(hb - hbMax, 0.0h) * saturate(w * 10.0h);
                b /= max(b.x + b.y + b.z + b.w, 0.001h);

                half3 albedo = aDry * b.x + aMoss * b.y + aRubble * b.z + aScorch * b.w;
                half3 normalTS = normalize(nDry * b.x + nMoss * b.y + nRubble * b.z + nScorch * b.w + half3(0.0h, 0.0h, 0.001h));
                half smoothness = dot(b, half4(_DryStoneSmoothness, _WetMossSmoothness, _RubbleSmoothness, _ScorchSmoothness));

                // Poças úmidas realistas restritas a áreas planas, baixas e úmidas (próximas à água, nunca em praças elevadas secas)
                half flatMask = smoothstep(0.86h, 0.97h, upDot);
                half wetMask = smoothstep(0.32h, 0.52h, w.g);
                half lowElevMask = 1.0h - smoothstep((half)(_PuddleMaxY - 0.16), (half)(_PuddleMaxY + 0.08), (half)input.positionWS.y);
                half puddleField = saturate(nMacro * 0.48h + nDetail * 0.30h + b.y * 0.46h - b.z * 0.22h);
                half puddleMask = smoothstep(_PuddleThreshold, _PuddleThreshold + 0.12h, puddleField) * flatMask * wetMask * lowElevMask * _PuddleStrength;
                albedo *= lerp(1.0h, 1.0h - _PuddleDarken, puddleMask);
                normalTS = normalize(lerp(normalTS, half3(0.0h, 0.0h, 1.0h), puddleMask * 0.88h));
                smoothness = lerp(smoothness, _PuddleSmoothness, puddleMask);

                // Veios minerais sutis na camada ScorchMineral via fissura procedural + fendas escuras da textura
                half fissureN = abs(NoiseCave(input.positionWS.xz * 0.42 + float2(3.1, -1.7)) * 2.0h - 1.0h);
                half crackLine = 1.0h - smoothstep(0.03h, 0.16h, fissureN);
                half creviceMask = smoothstep(0.55h, 0.90h, 1.0h - CaveLuma(aScorch));
                half vein = saturate(crackLine * (0.45h + 0.55h * creviceMask));
                half3 mineralEmit = _MineralGlowColor.rgb * (vein * b.w * _MineralGlowStrength);

                albedo *= _BaseColor.rgb * _CavernTint.rgb * lerp(0.88h, 1.12h, nMacro);

                // AO de caverna seguro (só usa UV1.x quando explicitamente habilitado)
                half rawAO = _UseUV1AO > 0.5 ? saturate(input.uv1.x) : 1.0h;
                half occlusion = lerp(1.0h, rawAO, _AOStrength);

                // Base ortonormal estável (sem depender de mesh.tangents)
                float3 refAxis = abs(nWS.z) < 0.99h ? float3(0.0, 0.0, 1.0) : float3(1.0, 0.0, 0.0);
                float3 tangentWS = normalize(cross(refAxis, nWS));
                float3 bitangentWS = cross(nWS, tangentWS);
                half3x3 tangentToWorld = half3x3(tangentWS, bitangentWS, nWS);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = saturate(albedo);
                surfaceData.metallic = puddleMask * 0.08h;
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = normalTS;
                surfaceData.emission = mineralEmit + _CavernAmbientFill.rgb * lerp(half3(0.35h, 0.35h, 0.35h), saturate(albedo), 0.65h);
                surfaceData.occlusion = occlusion;
                surfaceData.alpha = 1.0h;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.tangentToWorld = tangentToWorld;
                inputData.normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, tangentToWorld));
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                inputData.shadowCoord = input.shadowCoord;
            #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #else
                inputData.shadowCoord = float4(0, 0, 0, 0);
            #endif
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                inputData.vertexLighting = half3(0.0h, 0.0h, 0.0h);
                inputData.bakedGI = max(SampleSH(inputData.normalWS), half3(0.18h, 0.19h, 0.22h));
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
