// Planet Discover · Fase 1 (Khar-Dûn) · ZONA A v2: deserto de cinza vulcânica + basalto.
// Malha gerada pelo KharDunPhase1EnvironmentPass (ZoneA). Cor de vértice:
//   R = rocha (face/planalto), G = proximidade da entrada da caverna (veios ciano acendem), B = chamuscado da nave,
//   A = oclusão falsa (1 = sem oclusão).
// Cinza: projeção de cima (XZ) em 2 escalas giradas + variação macro (sem repetição visível).
// Basalto: triplanar (sem esticar nas faces), veios ciano da caverna dessaturados (viram frestas escuras) longe da caverna.
// Topos planos da rocha recebem cinza assentada. Texturas: procedurais (docs/tools/zoneA_gen_ash_textures.py) + ground_rock.
Shader "PlanetDiscover/KharDun/AshDesert"
{
    Properties
    {
        [MainTexture] _BaseMap("Base (só sombra/profundidade)", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)

        [Header(Cinza)]
        _AshMap("Cinza Albedo (A = graos quentes)", 2D) = "grey" {}
        [Normal] _AshNormal("Cinza Normal", 2D) = "bump" {}
        _AshTint("Cinza Tint", Color) = (1,1,1,1)
        _AshScale("Cinza: metros por repeticao", Float) = 3.4
        _AshScale2("Cinza: 2a escala (m)", Float) = 7.9
        _AshNormalStrength("Cinza: forca do normal", Range(0,2)) = 0.9
        _AshSmoothness("Cinza Smoothness", Range(0,1)) = 0.08

        [Header(Basalto)]
        _RockMap("Basalto Albedo", 2D) = "grey" {}
        [Normal] _RockNormal("Basalto Normal", 2D) = "bump" {}
        _RockTint("Basalto Tint", Color) = (0.62,0.60,0.62,1)
        _RockScale("Basalto: metros por repeticao", Float) = 5.2
        _RockNormalStrength("Basalto: forca do normal", Range(0,2)) = 1.0
        _RockSmoothness("Basalto Smoothness", Range(0,1)) = 0.22
        _VeinDesaturate("Veios: dessatura longe da caverna", Range(0,1)) = 0.92
        [HDR] _VeinGlow("Veios: brilho perto da caverna (HDR)", Color) = (0.15,0.9,1.3,1)

        [Header(Macro e mistura)]
        _MacroMap("Macro (ruido baixo)", 2D) = "grey" {}
        _MacroScale("Macro: metros", Float) = 46
        _MacroStrength("Macro: variacao de brilho", Range(0,1)) = 0.32
        _MacroWarm("Macro: manchas quentes/frias", Range(0,1)) = 0.35
        _SlopeRock("Inclinacao que vira rocha (1 - normal.y)", Range(0,1)) = 0.32
        _TopAsh("Cinza assentada nos topos", Range(0,1)) = 0.65
        _BlendSharp("Contraste do height blend", Range(0.5,8)) = 3.0
        _AOStrength("Forca da oclusao por vertice", Range(0,1)) = 0.8

        [Header(Nave e caverna)]
        [HDR] _EmberColor("Brasas nos graos (chamuscado)", Color) = (2.2,0.7,0.15,1)
        _ScorchDark("Chamuscado escurece", Range(0,1)) = 0.55
        _CaveCool("Cinza esfria perto da caverna", Range(0,1)) = 0.35

        [Header(Kit de rochas (props sem cor de vertice))]
        _KitMode("Kit: ignora cor de vertice (rocha pura)", Float) = 0
        _KitCave("Kit: perto da caverna (veios acendem)", Range(0,1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex AshVert
            #pragma fragment AshFrag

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

            TEXTURE2D(_AshMap);    SAMPLER(sampler_AshMap);
            TEXTURE2D(_AshNormal);
            TEXTURE2D(_RockMap);
            TEXTURE2D(_RockNormal);
            TEXTURE2D(_MacroMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _AshTint;
                float _AshScale;
                float _AshScale2;
                half _AshNormalStrength;
                half _AshSmoothness;
                half4 _RockTint;
                float _RockScale;
                half _RockNormalStrength;
                half _RockSmoothness;
                half _VeinDesaturate;
                half4 _VeinGlow;
                float _MacroScale;
                half _MacroStrength;
                half _MacroWarm;
                half _SlopeRock;
                half _TopAsh;
                half _BlendSharp;
                half _AOStrength;
                half4 _EmberColor;
                half _ScorchDark;
                half _CaveCool;
                half _KitMode;
                half _KitCave;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half4  color      : TEXCOORD2;
                half   fogFactor  : TEXCOORD3;
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord : TEXCOORD4;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half Luma(half3 c) { return dot(c, half3(0.299h, 0.587h, 0.114h)); }

            float2 Rot(float2 p, float a)
            {
                float s = sin(a), c = cos(a);
                return float2(c * p.x - s * p.y, s * p.x + c * p.y);
            }

            Varyings AshVert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs vp = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs vn = GetVertexNormalInputs(input.normalOS);
                o.positionCS = vp.positionCS;
                o.positionWS = vp.positionWS;
                o.normalWS = vn.normalWS;
                o.color = lerp(input.color, half4(1.0h, _KitCave, 0.0h, 1.0h), _KitMode);
                o.fogFactor = ComputeFogFactor(vp.positionCS.z);
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                o.shadowCoord = GetShadowCoord(vp);
            #endif
                return o;
            }

            // Normal de mapa (tangente) projetado de cima (XZ) -> mundo, "whiteout" (UDN) em volta da normal geométrica.
            half3 TopNormal(half3 tn, half3 N)
            {
                half3 n = half3(tn.x + N.x, N.y * tn.z, tn.y + N.z);
                return normalize(n);
            }

            half4 AshFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 P = input.positionWS;
                half3 N = normalize(input.normalWS);

                // ---------------- macro (quebra repetição em 3 escalas)
                half3 macro = SAMPLE_TEXTURE2D(_MacroMap, sampler_AshMap, P.xz / _MacroScale).rgb;
                half3 macro2 = SAMPLE_TEXTURE2D(_MacroMap, sampler_AshMap, Rot(P.xz, 1.1) / (_MacroScale * 0.29) + 0.37).rgb;

                // ---------------- cinza (de cima, 2 escalas giradas, mistura por ruído)
                float2 uvA = P.xz / _AshScale;
                float2 uvB = Rot(P.xz, 0.83) / _AshScale2 + float2(0.21, 0.57);
                half4 ashA = SAMPLE_TEXTURE2D(_AshMap, sampler_AshMap, uvA);
                half4 ashB = SAMPLE_TEXTURE2D(_AshMap, sampler_AshMap, uvB);
                half mAB = smoothstep(0.35h, 0.65h, macro2.g);
                half4 ash = lerp(ashA, ashB, mAB);
                half3 nA = UnpackNormalScale(SAMPLE_TEXTURE2D(_AshNormal, sampler_AshMap, uvA), _AshNormalStrength);
                half3 nB = UnpackNormalScale(SAMPLE_TEXTURE2D(_AshNormal, sampler_AshMap, uvB), _AshNormalStrength);
                // nB está girado: desgira o XY do normal para o espaço do mundo
                float2 nBxy = Rot(nB.xy, -0.83);
                nB = half3(nBxy, nB.z);
                half3 ashTN = normalize(lerp(nA, nB, mAB));

                half3 ashCol = ash.rgb * _AshTint.rgb;
                // manchas macro: mais quente (marrom) / mais fria (grafite)
                half warmCold = (macro.r - 0.5h) * 2.0h;
                ashCol *= lerp(half3(1,1,1), warmCold > 0 ? half3(1.10h, 0.98h, 0.86h) : half3(0.88h, 0.92h, 0.98h), saturate(abs(warmCold)) * _MacroWarm);
                ashCol *= lerp(1.0h - _MacroStrength, 1.0h + _MacroStrength, saturate(macro.b * 0.7h + macro2.r * 0.3h));

                // ---------------- basalto (triplanar)
                half3 an = abs(N);
                half3 bw = pow(an, 4.0h);
                bw /= (bw.x + bw.y + bw.z);
                float2 uvX = P.zy / _RockScale;
                float2 uvY = P.xz / _RockScale + 0.5;
                float2 uvZ = P.xy / _RockScale + 0.25;
                half4 rX = SAMPLE_TEXTURE2D(_RockMap, sampler_AshMap, uvX);
                half4 rY = SAMPLE_TEXTURE2D(_RockMap, sampler_AshMap, uvY);
                half4 rZ = SAMPLE_TEXTURE2D(_RockMap, sampler_AshMap, uvZ);
                half3 rock = rX.rgb * bw.x + rY.rgb * bw.y + rZ.rgb * bw.z;
                half3 tX = UnpackNormalScale(SAMPLE_TEXTURE2D(_RockNormal, sampler_AshMap, uvX), _RockNormalStrength);
                half3 tY = UnpackNormalScale(SAMPLE_TEXTURE2D(_RockNormal, sampler_AshMap, uvY), _RockNormalStrength);
                half3 tZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_RockNormal, sampler_AshMap, uvZ), _RockNormalStrength);
                // whiteout triplanar (Golus)
                half3 axisSign = sign(N);
                tX.z *= axisSign.x; tY.z *= axisSign.y; tZ.z *= axisSign.z;
                half3 wX = half3(tX.xy + N.zy, abs(tX.z) * N.x).zyx;
                half3 wY = half3(tY.xy + N.xz, abs(tY.z) * N.y).xzy;
                half3 wZ = half3(tZ.xy + N.xy, abs(tZ.z) * N.z);
                half3 rockN = normalize(wX * bw.x + wY * bw.y + wZ * bw.z);

                // veios ciano: viram frestas escuras longe da caverna; perto da caverna acendem
                half vein = saturate((rock.b - rock.r) * 3.2h - 0.2h);
                half rl = Luma(rock);
                half cave = saturate(input.color.g);
                half3 rockDesat = lerp(rock, half3(rl, rl, rl) * 0.55h, vein * _VeinDesaturate * (1.0h - cave * 0.7h));
                half3 rockCol = rockDesat * _RockTint.rgb;
                rockCol *= lerp(0.82h, 1.12h, macro.b);

                // ---------------- pesos
                half slope = 1.0h - saturate(N.y);
                half rockW = saturate(input.color.r);
                // inclinação forte = rocha mesmo no andável (nunca areia num paredão)
                rockW = max(rockW, smoothstep(_SlopeRock, _SlopeRock + 0.18h, slope));
                // topos planos do planalto: cinza assentada (por manchas)
                half flatTop = smoothstep(0.86h, 0.97h, N.y) * saturate(input.color.r);
                rockW *= 1.0h - flatTop * _TopAsh * smoothstep(0.30h, 0.70h, macro2.b + 0.15h);
                // height blend: a cinza entra nas frestas (rocha escura baixa), a rocha aparece nas saliências
                half hRock = rl * 2.0h;
                half hAsh = Luma(ash.rgb) * 2.0h;
                half wr = saturate((rockW - 0.5h) * _BlendSharp + 0.5h + (hRock - hAsh) * 0.6h * (1.0h - abs(rockW - 0.5h) * 2.0h));
                wr = saturate(wr * smoothstep(0.0h, 0.12h, rockW) + step(0.97h, rockW));

                half3 albedo = lerp(ashCol, rockCol, wr);

                // chamuscado (nave): escurece e acende grãos quentes
                half scorch = saturate(input.color.b);
                albedo *= 1.0h - scorch * _ScorchDark * (1.0h - wr * 0.5h);
                half embers = ash.a * scorch * (1.0h - wr);
                // caverna: cinza esfria (azul-grafite) na transição para a zona B
                albedo = lerp(albedo, albedo * half3(0.80h, 0.90h, 1.08h), cave * _CaveCool);

                half3 nWS = normalize(lerp(TopNormal(ashTN, N), rockN, wr));

                SurfaceData sd = (SurfaceData)0;
                sd.albedo = saturate(albedo);
                sd.metallic = 0.0h;
                sd.specular = half3(0,0,0);
                sd.smoothness = lerp(_AshSmoothness, _RockSmoothness, wr);
                sd.normalTS = half3(0,0,1);
                sd.occlusion = lerp(1.0h, saturate(input.color.a), _AOStrength);
                sd.emission = _EmberColor.rgb * embers * embers * 1.6h
                            + _VeinGlow.rgb * vein * cave * cave * wr;
                sd.alpha = 1.0h;

                InputData id = (InputData)0;
                id.positionWS = P;
                id.positionCS = input.positionCS;
                id.normalWS = nWS;
                id.viewDirectionWS = GetWorldSpaceNormalizeViewDir(P);
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                id.shadowCoord = input.shadowCoord;
            #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                id.shadowCoord = TransformWorldToShadowCoord(P);
            #else
                id.shadowCoord = float4(0,0,0,0);
            #endif
                id.fogCoord = InitializeInputDataFog(float4(P, 1.0), input.fogFactor);
                id.vertexLighting = half3(0,0,0);
                id.bakedGI = SampleSH(nWS);
                id.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                id.shadowMask = half4(1,1,1,1);

                half4 color = UniversalFragmentPBR(id, sd);
                color.rgb = MixFog(color.rgb, id.fogCoord);
                color.a = 1.0h;
                return color;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
    }

    FallBack "Universal Render Pipeline/Lit"
}
