// Planet Discover · Fase 1 (Khar-Dûn) · Chão com transição de bioma suave (areia -> rocha -> caverna).
// Pesos por vértice (gerados pelo KharDunPhase1EnvironmentPass):
//   R = areia, G = caverna, rocha = 1 - R - G, B = brilho por tipo de tile (0,5 = neutro), A = oclusão falsa (1 = sem oclusão).
// A mistura usa "height blend" com a luminância de cada textura: a areia entra pelas frestas da rocha (sem corte reto).
// Texturas: só as que já existem no projeto (ground_sand, mat_slate_armor, ground_rock, ground_terracotta). Nada gerado.
Shader "PlanetDiscover/KharDun/GroundBiomeBlend"
{
    Properties
    {
        [MainTexture] _BaseMap("Base (usado só nos passes de sombra/profundidade)", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)
        _Cutoff("Alpha Cutoff", Range(0,1)) = 0.5

        [Header(Areia)]
        _SandMap("Areia Albedo", 2D) = "white" {}
        [Normal] _SandNormal("Areia Normal", 2D) = "bump" {}
        _SandTint("Areia Tint", Color) = (1,0.86,0.68,1)
        _SandTiling("Areia Tiling (por 3,2 m)", Float) = 0.8
        _SandSmoothness("Areia Smoothness", Range(0,1)) = 0.12

        [Header(Rocha)]
        _RockMap("Rocha Albedo", 2D) = "white" {}
        [Normal] _RockNormal("Rocha Normal", 2D) = "bump" {}
        _RockTint("Rocha Tint", Color) = (1.3,1.1,0.92,1)
        _RockTiling("Rocha Tiling (por 3,2 m)", Float) = 0.64
        _RockSmoothness("Rocha Smoothness", Range(0,1)) = 0.22

        [Header(Rocha 2 e cavidade)]
        _Rock2Map("Rocha 2 Albedo (manchas)", 2D) = "white" {}
        [Normal] _Rock2Normal("Rocha 2 Normal", 2D) = "bump" {}
        _Rock2Tint("Rocha 2 Tint", Color) = (1,1,1,1)
        _Rock2Tiling("Rocha 2 Tiling (por 3,2 m)", Float) = 0.9
        _Rock2Mix("Rocha 2: quanto entra", Range(0,1)) = 0
        _RockCavity("Rocha: frestas escuras / topos claros", Range(0,1)) = 0

        [Header(Areia anti repeticao)]
        _SandAntiTile("Areia: mistura da 2a escala", Range(0,1)) = 0
        _SandDetailScale("Areia: 2a escala (x tiling)", Float) = 0.43
        _SandDotLift("Areia: clareia os pontinhos pretos", Range(0,1)) = 0

        [Header(Gradiente de altura e borda superior)]
        _HeightGradY("Altura (Y min, Y max) do gradiente", Vector) = (0,1,0,0)
        _HeightGradDark("Escurece no pé (0 = desligado)", Range(0,1)) = 0
        [HDR] _TopRimColor("Borda superior (emissão)", Color) = (0,0,0,0)
        [HDR] _CaveReadableFill("Caverna B: preenchimento legível (emissão)", Color) = (0,0,0,0)

        [Header(Caverna)]
        _CaveMap("Caverna Albedo", 2D) = "white" {}
        [Normal] _CaveNormal("Caverna Normal", 2D) = "bump" {}
        _CaveTint("Caverna Tint", Color) = (0.62,0.68,0.78,1)
        _CaveTiling("Caverna Tiling (por 3,2 m)", Float) = 0.67
        _CaveSmoothness("Caverna Smoothness", Range(0,1)) = 0.30
        [HDR] _VeinGlowColor("Brilho dos veios ciano (HDR)", Color) = (0,0,0,0)
        _VeinDesaturate("Dessatura veios ciano", Range(0,1)) = 0.55

        [Header(Mistura)]
        _NormalStrength("Força do normal", Range(0,2)) = 0.55
        _HeightBlend("Contraste do height blend", Range(0,3)) = 1.2
        _BlendDepth("Largura da mistura", Range(0.02,1)) = 0.22
        _MacroTiling("Escala da variação macro (por metro)", Float) = 0.035
        _MacroStrength("Variação macro", Range(0,1)) = 0.22
        _AOStrength("Força da oclusão por vértice", Range(0,1)) = 0.75
        _KindBrightness("Faixa de brilho por tipo de tile", Range(0,1)) = 0.18
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_SandMap);    SAMPLER(sampler_SandMap);
        TEXTURE2D(_SandNormal);
        TEXTURE2D(_RockMap);
        TEXTURE2D(_RockNormal);
        TEXTURE2D(_Rock2Map);
        TEXTURE2D(_Rock2Normal);
        TEXTURE2D(_CaveMap);
        TEXTURE2D(_CaveNormal);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Cutoff;
            half4 _SandTint;
            float _SandTiling;
            half _SandSmoothness;
            half4 _RockTint;
            float _RockTiling;
            half _RockSmoothness;
            half4 _CaveTint;
            float _CaveTiling;
            half _CaveSmoothness;
            half4 _VeinGlowColor;
            half _VeinDesaturate;
            half _NormalStrength;
            half _HeightBlend;
            half _BlendDepth;
            float _MacroTiling;
            half _MacroStrength;
            half _AOStrength;
            half _KindBrightness;
            half4 _Rock2Tint;
            float _Rock2Tiling;
            half _Rock2Mix;
            half _RockCavity;
            half _SandAntiTile;
            float _SandDetailScale;
            half _SandDotLift;
            float4 _HeightGradY;
            half _HeightGradDark;
            half4 _TopRimColor;
            half4 _CaveReadableFill;
        CBUFFER_END
        // DS-228: preenchimento global so da caverna B (propriedades de material nao chegam a GPU neste shader). 0 = demais cenas iguais.
        float4 _DS228CaveBFloorFill;
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex GroundVert
            #pragma fragment GroundFrag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // texturas e UnityPerMaterial: no HLSLINCLUDE do SubShader (iguais em todos os passes)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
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
                half4  color      : TEXCOORD4;
                half   fogFactor  : TEXCOORD5;
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord : TEXCOORD6;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half GroundLuma(half3 c)
            {
                return dot(c, half3(0.299h, 0.587h, 0.114h));
            }

            Varyings GroundVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = vertexInput.positionCS;
                output.positionWS = vertexInput.positionWS;
                output.uv = input.uv;
                output.normalWS = normalInput.normalWS;
                real tangentSign = input.tangentOS.w * GetOddNegativeScale();
                output.tangentWS = half4(normalInput.tangentWS.xyz, tangentSign);
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                output.shadowCoord = GetShadowCoord(vertexInput);
            #endif
                return output;
            }

            half4 GroundFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uvSand = input.uv * _SandTiling;
                float2 uvRock = input.uv * _RockTiling;
                float2 uvCave = input.uv * _CaveTiling;

                // Ruído de baixa frequência (as próprias texturas em escala grande) para as variações abaixo.
                half lowA = GroundLuma(SAMPLE_TEXTURE2D(_RockMap, sampler_SandMap, input.positionWS.xz * 0.021).rgb);
                half lowB = GroundLuma(SAMPLE_TEXTURE2D(_SandMap, sampler_SandMap, input.positionWS.zx * 0.013 + 0.37).rgb);
                // Normalizado pela média/desvio reais das texturas (ardósia 0,29 ± 0,05; areia 0,65 ± 0,13): 0..1 com média ~0,5.
                half lowN = saturate(0.5h + (lowA - 0.286h) * 7.0h + (lowB - 0.648h) * 2.5h);

                half4 sand = SAMPLE_TEXTURE2D(_SandMap, sampler_SandMap, uvSand);
                // Areia: 2ª escala girada (quebra a grade dos pontinhos) + clareia os pontos pretos por manchas.
                float2 uvSand2 = float2(uvSand.y, -uvSand.x) * _SandDetailScale + 0.21;
                half4 sand2 = SAMPLE_TEXTURE2D(_SandMap, sampler_SandMap, uvSand2);
                sand = lerp(sand, sand2, _SandAntiTile * smoothstep(0.25h, 0.75h, lowN));
                half sandL = GroundLuma(sand.rgb);
                half dot01 = saturate((0.48h - sandL) * 3.0h); // 1 = pontinho escuro
                sand.rgb = lerp(sand.rgb, sand.rgb * 0.35h + half3(0.62h, 0.54h, 0.42h) * 0.65h, dot01 * _SandDotLift * (0.70h + 0.30h * lowN));

                half4 rock = SAMPLE_TEXTURE2D(_RockMap, sampler_SandMap, uvRock);
                // Rocha: frestas escuras, topos claros (pela luminância da própria textura) + manchas de uma 2ª rocha.
                half rockL = GroundLuma(rock.rgb);
                // Limiares no histograma real da ardósia (p5 0,20 · mediana 0,29 · p95 0,34): frestas de fato escurecem, topos clareiam.
                half cav = smoothstep(0.20h, 0.32h, rockL);
                rock.rgb *= lerp(1.0h, lerp(0.50h, 1.40h, cav) * lerp(0.78h, 1.22h, lowN), _RockCavity);
                float2 uvRock2 = input.uv * _Rock2Tiling;
                half4 rock2 = SAMPLE_TEXTURE2D(_Rock2Map, sampler_SandMap, uvRock2) * _Rock2Tint;
                half r2 = _Rock2Mix * smoothstep(0.30h, 0.62h, lowN + (1.0h - cav) * 0.30h);
                rock.rgb = lerp(rock.rgb, rock2.rgb, r2);
                half4 cave = SAMPLE_TEXTURE2D(_CaveMap, sampler_SandMap, uvCave);

                // Veios ciano do basalto da caverna: dessatura (pedido da investigação PROPOSTA_MAPA) e devolve um brilho contido.
                half veinMask = saturate((cave.b - cave.r) * 3.0h - 0.25h);
                half caveLuma = GroundLuma(cave.rgb);
                half3 caveCol = lerp(cave.rgb, half3(caveLuma, caveLuma, caveLuma), veinMask * _VeinDesaturate);

                // Pesos base vindos do vértice (contínuos no mundo = sem emenda entre tiles).
                half wSand = saturate(input.color.r);
                half wCave = saturate(input.color.g);
                half wRock = saturate(1.0h - wSand - wCave);
                half3 w = half3(wSand, wRock, wCave);
                w /= max(w.x + w.y + w.z, 0.001h);

                // Height blend: cada camada "sobe" pela sua luminância; borda orgânica, nunca linha reta.
                half3 heights = half3(GroundLuma(sand.rgb), GroundLuma(rock.rgb), caveLuma);
                half3 hb = heights * _HeightBlend + w * 2.0h;
                half hbMax = max(hb.x, max(hb.y, hb.z)) - _BlendDepth;
                half3 b = max(hb - hbMax, 0.0h) * saturate(w * 12.0h);
                b /= max(b.x + b.y + b.z, 0.001h);

                // Variação macro (quebra a repetição do tile) com as próprias texturas em escala grande.
                half macroA = GroundLuma(SAMPLE_TEXTURE2D(_RockMap, sampler_SandMap, input.positionWS.xz * _MacroTiling).rgb);
                half macroB = GroundLuma(SAMPLE_TEXTURE2D(_SandMap, sampler_SandMap, input.positionWS.zx * (_MacroTiling * 0.37)).rgb);
                half macro = saturate((macroA + macroB) - 0.55h);
                half macroMul = lerp(1.0h - _MacroStrength, 1.0h + _MacroStrength, macro);

                half kindMul = lerp(1.0h - _KindBrightness, 1.0h + _KindBrightness, saturate(input.color.b));

                half3 albedo = sand.rgb * _SandTint.rgb * b.x
                             + rock.rgb * _RockTint.rgb * b.y
                             + caveCol * _CaveTint.rgb * b.z;
                albedo *= macroMul * kindMul;
                // Gradiente de altura (paredes: pé escuro, topo claro contra o teto preto).
                half hg = smoothstep(_HeightGradY.x, _HeightGradY.y, input.positionWS.y);
                albedo *= lerp(1.0h - _HeightGradDark, 1.0h + _HeightGradDark * 0.35h, hg);
                albedo = saturate(albedo);
                // DS-228: caverna B (global ligado so la) - pedra neutra/quente em vez de azulada; veios ciano preservados.
                half dsCaveBAlb = dot(_DS228CaveBFloorFill.rgb, half3(1.0h, 1.0h, 1.0h)) > 0.0001h ? 1.0h : 0.0h;
                half albL = dot(albedo, half3(0.299h, 0.587h, 0.114h));
                half3 albWarm = lerp(half3(albL, albL, albL), albedo, 0.10h) * half3(1.16h, 1.0h, 0.72h);
                albedo = lerp(albedo, lerp(albWarm, albedo, veinMask * b.z), dsCaveBAlb);

                half3 nSand = UnpackNormalScale(SAMPLE_TEXTURE2D(_SandNormal, sampler_SandMap, uvSand), _NormalStrength);
                half3 nRock = UnpackNormalScale(SAMPLE_TEXTURE2D(_RockNormal, sampler_SandMap, uvRock), _NormalStrength);
                half3 nRock2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_Rock2Normal, sampler_SandMap, uvRock2), _NormalStrength);
                nRock = normalize(lerp(nRock, nRock2, r2));
                half3 nCave = UnpackNormalScale(SAMPLE_TEXTURE2D(_CaveNormal, sampler_SandMap, uvCave), _NormalStrength);
                half3 normalTS = normalize(nSand * b.x + nRock * b.y + nCave * b.z + half3(0.0h, 0.0h, 0.001h));

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
                surfaceData.metallic = 0.0h;
                surfaceData.smoothness = dot(b, half3(_SandSmoothness, _RockSmoothness, _CaveSmoothness));
                surfaceData.normalTS = normalTS;
                surfaceData.emission = _DS228CaveBFloorFill.rgb * lerp(half3(0.35h, 0.35h, 0.35h), albedo, 0.65h)
                                     + _CaveReadableFill.rgb * lerp(half3(0.35h, 0.35h, 0.35h), albedo, 0.65h)
                                     + _VeinGlowColor.rgb * (veinMask * b.z)
                                     + _TopRimColor.rgb * (hg * hg * (0.35h + 0.65h * saturate(input.normalWS.y)));
                surfaceData.occlusion = lerp(1.0h, saturate(input.color.a), _AOStrength);
                surfaceData.alpha = 1.0h;
                surfaceData.clearCoatMask = 0.0h;
                surfaceData.clearCoatSmoothness = 0.0h;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                float tangentSignF = input.tangentWS.w;
                float3 bitangentWS = tangentSignF * cross(input.normalWS.xyz, input.tangentWS.xyz);
                half3x3 tangentToWorld = half3x3(input.tangentWS.xyz, bitangentWS.xyz, input.normalWS.xyz);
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
                half dsCaveBOn = dot(_DS228CaveBFloorFill.rgb, half3(1.0h, 1.0h, 1.0h)) > 0.0001h ? 1.0h : 0.0h;
                // DS-228: piso de GI neutro/quente de pedra, so na caverna B (global ligado so la). Demais cenas: SampleSH puro.
                inputData.bakedGI = lerp(max(SampleSH(inputData.normalWS), half3(0.22h, 0.34h, 0.54h)), max(SampleSH(inputData.normalWS), half3(0.27h, 0.25h, 0.225h)), dsCaveBOn);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = 1.0h;
                return color;
            }
            ENDHLSL
        }

        // Sombra, profundidade e normais (SSAO) reaproveitados do URP Lit (opaco, sem alpha test).
        // Passes próprios com o MESMO UnityPerMaterial do ForwardLit. Antes eram UsePass do URP/Lit, cujo CBUFFER tem
        // outro layout: shader incompatível com o SRP Batcher e o 1º desenho do chão lia constantes erradas (chão roxo escuro).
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
