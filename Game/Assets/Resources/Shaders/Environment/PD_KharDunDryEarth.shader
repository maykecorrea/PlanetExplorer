// Planet Discover · Fase 1 (Khar-Dûn) · ZONA A v2: TERRA SECA (solo rachado + capim seco + basalto só nas bordas).
// Malha gerada pelo KharDunPhase1EnvironmentPass (ZoneA). Cor de vértice:
//   R = rocha (afloramentos/bordas), G = proximidade da entrada da caverna (vira cinza vulcânica, veios ciano acendem),
//   B = chamuscado da nave, A = oclusão falsa (1 = sem oclusão).
// Camadas (todas projetadas de cima em 2 escalas giradas + macro em 3 escalas => sem repetição visível):
//   solo seco rachado -> manchas de capim seco (máscara macro, só no plano) -> cinza vulcânica perto da caverna/nave
//   -> basalto triplanar (afloramentos, encostas íngremes). Height-blend entre camadas pelos alfas (altura).
// Texturas procedurais: docs/tools/zoneA_gen_dryearth_textures.py (+ zoneA_gen_ash_textures.py) + ground_rock.
Shader "PlanetDiscover/KharDun/DryEarth"
{
    Properties
    {
        [MainTexture] _BaseMap("Base (só sombra/profundidade)", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)

        [Header(Solo seco rachado)]
        _SoilMap("Solo Albedo (A = altura)", 2D) = "grey" {}
        [Normal] _SoilNormal("Solo Normal", 2D) = "bump" {}
        _SoilTint("Solo Tint", Color) = (1.0,0.97,0.92,1)
        _SoilScale("Solo: metros por repeticao", Float) = 6.3
        _SoilScale2("Solo: 2a escala (m)", Float) = 17.3
        _SoilNormalStrength("Solo: forca do normal", Range(0,2)) = 1.0

        [Header(Capim seco rasteiro)]
        _GrassMap("Capim Albedo (A = altura)", 2D) = "grey" {}
        [Normal] _GrassNormal("Capim Normal", 2D) = "bump" {}
        _GrassTint("Capim Tint (dessatura p/ Khar-Dun)", Color) = (0.86,0.78,0.60,1)
        _GrassScale("Capim: metros por repeticao", Float) = 3.1
        _GrassScale2("Capim: 2a escala (m)", Float) = 7.7
        _GrassCover("Capim: cobertura (0..1)", Range(0,1)) = 0.50
        _GrassNormalStrength("Capim: forca do normal", Range(0,2)) = 0.8

        [Header(Cinza vulcanica (caverna e nave))]
        _AshMap("Cinza Albedo (A = graos quentes)", 2D) = "grey" {}
        [Normal] _AshNormal("Cinza Normal", 2D) = "bump" {}
        _AshTint("Cinza Tint", Color) = (1,1,1,1)
        _AshScale("Cinza: metros por repeticao", Float) = 3.6
        _AshScale2("Cinza: 2a escala (m)", Float) = 7.9
        _AshCover("Cinza: cobertura perto da caverna/nave (0..1)", Range(0,1)) = 0.25
        _AshNormalStrength("Cinza: forca do normal", Range(0,2)) = 0.9
        _AshSmoothness("Cinza Smoothness", Range(0,1)) = 0.08

        [Header(Basalto)]
        _RockMap("Basalto Albedo", 2D) = "grey" {}
        [Normal] _RockNormal("Basalto Normal", 2D) = "bump" {}
        _RockTint("Basalto Tint", Color) = (0.66,0.60,0.55,1)
        _RockScale("Basalto: metros por repeticao", Float) = 5.2
        _RockNormalStrength("Basalto: forca do normal", Range(0,2)) = 1.0
        _RockSmoothness("Basalto Smoothness", Range(0,1)) = 0.22
        _VeinDesaturate("Veios: dessatura longe da caverna", Range(0,1)) = 0.92
        [HDR] _VeinGlow("Veios: brilho perto da caverna (HDR)", Color) = (0.15,0.9,1.3,1)

        [Header(Macro e mistura)]
        _MacroMap("Macro (ruido baixo)", 2D) = "grey" {}
        _MacroScale("Macro: metros", Float) = 64
        _MacroStrength("Macro: variacao de brilho", Range(0,1)) = 0.32
        _MacroWarm("Macro: manchas quentes/escuras", Range(0,1)) = 0.5
        _SlopeRock("Inclinacao que vira rocha (1 - normal.y)", Range(0,1)) = 0.55
        _TopAsh("Cinza assentada nos topos", Range(0,1)) = 0.65
        _BlendSharp("Contraste do height blend", Range(0.5,8)) = 3.0
        _AOStrength("Forca da oclusao por vertice", Range(0,1)) = 0.8

        [Header(Nave e caverna)]
        [HDR] _EmberColor("Brasas nos graos (chamuscado)", Color) = (2.2,0.7,0.15,1)
        _ScorchDark("Chamuscado escurece", Range(0,1)) = 0.55
        _CaveCool("Cinza esfria perto da caverna", Range(0,1)) = 0.35

        [Header(AAA Fase 1 faixas de bioma no UV1)]
        _BandEnable("Faixas: liga (0 = visual antigo)", Float) = 0
        _BandEdges("Faixas: fronteiras A1|A2|A3|A4|A5 (m)", Vector) = (52,104,152,194)
        _BandSoft("Faixas: meia largura da transicao (m)", Float) = 11
        _SandMap("Areia Albedo", 2D) = "grey" {}
        [Normal] _SandNormal("Areia Normal", 2D) = "bump" {}
        _SandTint("Areia Tint", Color) = (1.0,0.95,0.88,1)
        _SandScale("Areia: metros por repeticao", Float) = 7.5
        _StoneMap("Pedra (laje) Albedo", 2D) = "grey" {}
        [Normal] _StoneNormal("Pedra Normal", 2D) = "bump" {}
        _StoneTint("Pedra Tint (esquenta a laje azul)", Color) = (1.75,1.56,1.34,1)
        _StoneScale("Pedra: metros por repeticao", Float) = 5.5
        _CliffMap("Penhasco (A1-A3) Albedo", 2D) = "grey" {}
        [Normal] _CliffNormal("Penhasco Normal", 2D) = "bump" {}
        _CliffTint("Penhasco Tint", Color) = (0.92,0.84,0.76,1)
        _CliffScale("Penhasco: metros por repeticao", Float) = 7.0
        _GravelMap("Cascalho A2 (Flow)", 2D) = "grey" {}
        [Normal] _GravelNormal("Cascalho Normal", 2D) = "bump" {}
        _GravelScale("Cascalho: metros por repeticao", Float) = 4.5
        _TrailMap("Trilha batida com pegadas (Flow)", 2D) = "grey" {}
        [Normal] _TrailNormal("Trilha Normal", 2D) = "bump" {}
        _TrailScale("Trilha: metros por repeticao", Float) = 5.0
        _TrailStrength("Trilha: forca (UV1.y = 0 no miolo)", Range(0,1)) = 0.85
        _CharAshMap("Cinza vulcanica A4/A5 (Flow)", 2D) = "grey" {}
        [Normal] _CharAshNormal("Cinza vulcanica Normal", 2D) = "bump" {}
        _CharAshScale("Cinza vulcanica: metros por repeticao", Float) = 6.0
        _CharAshTint("Cinza vulcanica: tint (a arte do Flow e quase preta; >1 clareia)", Color) = (1,1,1,1)
        [HDR] _CharVeinGlow("Veios ciano A4 (abaixo do bloom)", Color) = (0.03,0.18,0.26,1)

        [Header(Kit de rochas (props sem cor de vertice))]
        _KitMode("Kit: ignora cor de vertice (rocha pura)", Float) = 0
        _KitCave("Kit: perto da caverna (veios acendem)", Range(0,1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_AshMap);    SAMPLER(sampler_AshMap);
        TEXTURE2D(_SoilMap);
        TEXTURE2D(_SoilNormal);
        TEXTURE2D(_GrassMap);
        TEXTURE2D(_GrassNormal);
        TEXTURE2D(_AshNormal);
        TEXTURE2D(_RockMap);
        TEXTURE2D(_RockNormal);
        TEXTURE2D(_MacroMap);
        TEXTURE2D(_SandMap);
        TEXTURE2D(_SandNormal);
        TEXTURE2D(_StoneMap);
        TEXTURE2D(_StoneNormal);
        TEXTURE2D(_CliffMap);
        TEXTURE2D(_CliffNormal);
        TEXTURE2D(_GravelMap);
        TEXTURE2D(_GravelNormal);
        TEXTURE2D(_TrailMap);
        TEXTURE2D(_TrailNormal);
        TEXTURE2D(_CharAshMap);
        TEXTURE2D(_CharAshNormal);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _SoilTint;
            float _SoilScale;
            float _SoilScale2;
            half _SoilNormalStrength;
            half4 _GrassTint;
            float _GrassScale;
            float _GrassScale2;
            half _GrassCover;
            half _GrassNormalStrength;
            half4 _AshTint;
            float _AshScale;
            float _AshScale2;
            half _AshCover;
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
            half _BandEnable;
            float4 _BandEdges;
            float _BandSoft;
            half4 _SandTint;
            float _SandScale;
            half4 _StoneTint;
            float _StoneScale;
            half4 _CliffTint;
            float _CliffScale;
            half4 _CharVeinGlow;
            float _GravelScale;
            float _TrailScale;
            half _TrailStrength;
            float _CharAshScale;
            half4 _CharAshTint;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex EarthVert
            #pragma fragment EarthFrag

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
                half4  color      : COLOR;
                float2 uv1        : TEXCOORD1;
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
                float  band       : TEXCOORD5;
                float  trail      : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half Luma(half3 c) { return dot(c, half3(0.299h, 0.587h, 0.114h)); }

            float2 Rot(float2 p, float a)
            {
                float s = sin(a), c = cos(a);
                return float2(c * p.x - s * p.y, s * p.x + c * p.y);
            }

            Varyings EarthVert(Attributes input)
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
                // faixa: malha do chão/montanha traz UV1.x; o kit de rochas (sem UV1) usa o X do mundo (o ruído entra no frag)
                o.band = _KitMode > 0.5h ? vp.positionWS.x : input.uv1.x;
                o.trail = _KitMode > 0.5h ? 1.0 : input.uv1.y; // 0 = miolo da trilha nave->caverna, 1 = longe
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                o.shadowCoord = GetShadowCoord(vp);
            #endif
                return o;
            }

            // Normal de mapa (tangente) projetado de cima (XZ) -> mundo, "whiteout" (UDN) em volta da normal geométrica.
            half3 TopNormal(half3 tn, half3 N)
            {
                half3 n = half3(tn.x + N.x, N.y * tn.z, tn.y + N.z);
                return normalize(n + half3(0.0h, 1e-4h, 0.0h));
            }

            half4 EarthFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 P = input.positionWS;
                half3 N = normalize(input.normalWS + half3(0.0h, 1e-4h, 0.0h));

                // ---------------- macro (quebra repetição em 3 escalas)
                half3 macro = SAMPLE_TEXTURE2D(_MacroMap, sampler_AshMap, P.xz / _MacroScale).rgb;
                half3 macro2 = SAMPLE_TEXTURE2D(_MacroMap, sampler_AshMap, Rot(P.xz, 1.1) / (_MacroScale * 0.29) + 0.37).rgb;
                half3 macro3 = SAMPLE_TEXTURE2D(_MacroMap, sampler_AshMap, Rot(P.xz, 2.3) / (_MacroScale * 2.7) + 0.11).rgb;

                // ---------------- solo seco rachado (2 escalas giradas)
                float2 uvS1 = P.xz / _SoilScale;
                float2 uvS2 = Rot(P.xz, 0.71) / _SoilScale2 + float2(0.43, 0.19);
                half4 s1 = SAMPLE_TEXTURE2D(_SoilMap, sampler_AshMap, uvS1);
                half4 s2 = SAMPLE_TEXTURE2D(_SoilMap, sampler_AshMap, uvS2);
                half mS = smoothstep(0.38h, 0.62h, macro2.g);
                half4 soil = lerp(s1, s2, mS);
                half3 nS1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_SoilNormal, sampler_AshMap, uvS1), _SoilNormalStrength);
                half3 nS2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_SoilNormal, sampler_AshMap, uvS2), _SoilNormalStrength);
                nS2 = half3(Rot(nS2.xy, -0.71), nS2.z);
                half3 soilTN = normalize(lerp(nS1, nS2, mS));
                half3 soilCol = soil.rgb * _SoilTint.rgb;
                // terra mais avermelhada / mais cinza em manchas grandes; brilho varia em 2 escalas
                half wc = (macro.r - 0.5h) * 2.0h;
                soilCol *= lerp(half3(1,1,1), wc > 0 ? half3(1.06h, 0.97h, 0.88h) : half3(0.76h, 0.70h, 0.64h), saturate(abs(wc)) * _MacroWarm);
                soilCol *= lerp(1.0h - _MacroStrength, 1.0h + _MacroStrength, saturate(macro.b * 0.55h + macro3.g * 0.45h));

                // ---------------- capim seco (2 escalas giradas)
                float2 uvG1 = Rot(P.xz, 0.37) / _GrassScale;
                float2 uvG2 = Rot(P.xz, 1.91) / _GrassScale2 + float2(0.7, 0.3);
                half4 g1 = SAMPLE_TEXTURE2D(_GrassMap, sampler_AshMap, uvG1);
                half4 g2 = SAMPLE_TEXTURE2D(_GrassMap, sampler_AshMap, uvG2);
                half mG = smoothstep(0.35h, 0.65h, macro.g);
                half4 grass = lerp(g1, g2, mG);
                half3 nG1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_GrassNormal, sampler_AshMap, uvG1), _GrassNormalStrength);
                half3 nG2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_GrassNormal, sampler_AshMap, uvG2), _GrassNormalStrength);
                nG1 = half3(Rot(nG1.xy, -0.37), nG1.z);
                nG2 = half3(Rot(nG2.xy, -1.91), nG2.z);
                half3 grassTN = normalize(lerp(nG1, nG2, mG));
                half3 grassCol = grass.rgb * _GrassTint.rgb;
                grassCol *= lerp(0.80h, 0.95h, macro2.b); // chão sob as touceiras um tom abaixo: os tufos 3D destacam
                // capim mais claro/amarelado em manchas, mais morto/cinza em outras
                half gl = Luma(grassCol);
                grassCol = lerp(grassCol, half3(gl, gl, gl) * half3(1.02h, 0.98h, 0.92h), saturate((0.5h - macro3.r) * 1.6h) * 0.4h);

                // ---------------- cinza vulcânica (perto da caverna e da nave)
                float2 uvA = P.xz / _AshScale;
                float2 uvB = Rot(P.xz, 0.83) / _AshScale2 + float2(0.21, 0.57);
                half4 ashA = SAMPLE_TEXTURE2D(_AshMap, sampler_AshMap, uvA);
                half4 ashB = SAMPLE_TEXTURE2D(_AshMap, sampler_AshMap, uvB);
                half mAB = smoothstep(0.35h, 0.65h, macro2.g);
                half4 ash = lerp(ashA, ashB, mAB);
                half3 nA = UnpackNormalScale(SAMPLE_TEXTURE2D(_AshNormal, sampler_AshMap, uvA), _AshNormalStrength);
                half3 nB = UnpackNormalScale(SAMPLE_TEXTURE2D(_AshNormal, sampler_AshMap, uvB), _AshNormalStrength);
                nB = half3(Rot(nB.xy, -0.83), nB.z);
                half3 ashTN = normalize(lerp(nA, nB, mAB));
                half3 ashCol = ash.rgb * _AshTint.rgb;

                // ---------------- chão (solo/capim/cinza) em degradê suave orgânico (sem bordas retas)
                half caveG = saturate(input.color.g);
                half scorchB = saturate(input.color.b);
                half flatG = smoothstep(0.74h, 0.96h, N.y);
                half organicNoise = (macro.g - 0.5h) * 0.55h + (macro2.r - 0.5h) * 0.35h + (macro3.b - 0.5h) * 0.25h;
                half gRaw = saturate(0.5h + organicNoise + (_GrassCover - 0.5h) * 0.85h + (grass.a - soil.a) * 0.35h);
                half grassW = smoothstep(0.22h, 0.80h, gRaw);
                grassW *= flatG * (1.0h - smoothstep(0.05h, 0.85h, caveG) * 0.85h) * (1.0h - smoothstep(0.05h, 0.85h, scorchB));
                half ashCover = saturate(_AshCover);
                half volcRaw = saturate(caveG * 0.95h + (macro2.b - 0.5h) * 0.36h + (macro.r - 0.5h) * 0.18h) * ashCover;
                volcRaw = max(volcRaw, saturate(scorchB * 0.85h + (macro2.g - 0.5h) * 0.22h) * max(ashCover, 0.32h));
                half volcW = smoothstep(0.14h, 0.86h, volcRaw) * smoothstep(0.02h, 0.18h, volcRaw);
                half3 groundCol = lerp(soilCol, grassCol, grassW);
                half3 groundTN = normalize(lerp(soilTN, grassTN, grassW));
                groundCol = lerp(groundCol, ashCol, volcW);
                groundTN = normalize(lerp(groundTN, ashTN, volcW));
                half groundH = lerp(lerp(soil.a, grass.a, grassW), Luma(ash.rgb) * 2.0h, volcW);

                // ---------------- AAA Fase 1: 5 faixas (A1 areia clara | A2 areia+pedra | A3 rocha | A4 "Char" | A5 caverna)
                half bW1 = 1, bW2 = 0, bW3 = 0, bW4 = 0, bW5 = 0;
                half charVein = 0;
                UNITY_BRANCH
                if (_BandEnable > 0.5h)
                {
                    // borda orgânica em 3 escalas: ruído largo (UV1, CPU) + macro (12–60 m) + altura da textura (cm)
                    float b = input.band + (macro3.r - 0.5) * 14.0 + (macro2.g - 0.5) * 6.0 + (soil.a - 0.5) * 3.0;
                    if (_KitMode > 0.5h) b += (macro.r - 0.5) * 30.0;
                    float bs = max(_BandSoft, 0.5);
                    half t1 = smoothstep(_BandEdges.x - bs, _BandEdges.x + bs, b);
                    half t2 = smoothstep(_BandEdges.y - bs, _BandEdges.y + bs, b);
                    half t3 = smoothstep(_BandEdges.z - bs, _BandEdges.z + bs, b);
                    half t4 = smoothstep(_BandEdges.w - bs, _BandEdges.w + bs, b);
                    bW1 = 1.0h - t1; bW2 = t1 * (1.0h - t2); bW3 = t1 * t2 * (1.0h - t3); bW4 = t1 * t2 * t3 * (1.0h - t4); bW5 = t1 * t2 * t3 * t4;

                    // areia (2 escalas giradas)
                    float2 uvSa1 = P.xz / _SandScale;
                    float2 uvSa2 = Rot(P.xz, 1.37) / (_SandScale * 2.3) + float2(0.31, 0.77);
                    half3 sa1 = SAMPLE_TEXTURE2D(_SandMap, sampler_AshMap, uvSa1).rgb;
                    half3 sa2 = SAMPLE_TEXTURE2D(_SandMap, sampler_AshMap, uvSa2).rgb;
                    half mSa = smoothstep(0.35h, 0.65h, macro.g);
                    half3 sandRaw = lerp(sa1, sa2, mSa);
                    half sal = Luma(sandRaw);
                    half3 sandCol = lerp(sandRaw, half3(sal, sal, sal), 0.28h) * _SandTint.rgb;
                    sandCol *= lerp(0.92h, 1.05h, macro2.b);
                    half3 nSa1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_SandNormal, sampler_AshMap, uvSa1), 0.8h);
                    half3 nSa2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_SandNormal, sampler_AshMap, uvSa2), 0.8h);
                    nSa2 = half3(Rot(nSa2.xy, -1.37), nSa2.z);
                    half3 sandTN = normalize(lerp(nSa1, nSa2, mSa));
                    half sandH = Luma(sandCol) * 1.2h;

                    // laje de pedra (azul do arquivo esquentada para cinza-ocre de Mar Sara)
                    float2 uvSt = Rot(P.xz, 0.53) / _StoneScale + float2(0.13, 0.41);
                    half3 st = SAMPLE_TEXTURE2D(_StoneMap, sampler_AshMap, uvSt).rgb;
                    half stl = Luma(st);
                    half3 stoneCol = lerp(st, half3(stl, stl, stl), 0.85h) * _StoneTint.rgb;
                    half3 nSt = UnpackNormalScale(SAMPLE_TEXTURE2D(_StoneNormal, sampler_AshMap, uvSt), 1.0h);
                    nSt = half3(Rot(nSt.xy, -0.53), nSt.z);
                    half stoneH = stl * 2.4h; // laje alta, junta (escura) baixa

                    // A1: areia domina, solo só nas manchas; A2: solo + manchas de laje; A3: laje com terra nas frestas
                    half sandMask = saturate(bW1 * (0.80h + (macro2.r - 0.5h) * 0.8h) + bW2 * (0.30h + (macro.b - 0.5h) * 0.9h));
                    half wSand = saturate((sandMask - 0.5h) * 3.0h + (sandH - groundH) * 0.5h + 0.5h) * step(0.02h, sandMask);
                    half stoneMask = saturate(bW2 * (0.18h + (macro3.g - 0.5h) * 1.6h + (macro2.b - 0.5h) * 0.6h) + bW3 * 0.78h + bW4 * 0.25h);
                    half wStone = saturate((stoneMask - 0.5h) * 4.0h + (stoneH - groundH) * 0.9h + 0.5h) * step(0.02h, stoneMask);
                    wStone *= flatG * 0.6h + 0.4h;
                    // menos capim no chão da A1 (areia), da A3 (rocha) e da A4/A5
                    half grassBand = bW1 * 0.35h + bW2 + bW3 * 0.35h + bW4 * 0.10h;
                    groundCol = lerp(groundCol, soilCol, grassW * (1.0h - grassBand)); // capim que some vira solo
                    groundCol = lerp(groundCol, sandCol, wSand * (1.0h - volcW));
                    groundTN = normalize(lerp(groundTN, sandTN, wSand * (1.0h - volcW)));
                    groundH = lerp(groundH, sandH, wSand);
                    groundCol = lerp(groundCol, stoneCol, wStone * (1.0h - volcW * 0.7h));
                    groundTN = normalize(lerp(groundTN, nSt, wStone * (1.0h - volcW * 0.7h)));
                    groundH = lerp(groundH, stoneH, wStone);

                    // A2: cascalho (Flow) em manchas entre areia e laje
                    float2 uvGr = Rot(P.xz, 2.03) / _GravelScale + float2(0.27, 0.66);
                    half3 grav = SAMPLE_TEXTURE2D(_GravelMap, sampler_AshMap, uvGr).rgb;
                    half3 nGr = UnpackNormalScale(SAMPLE_TEXTURE2D(_GravelNormal, sampler_AshMap, uvGr), 1.0h);
                    nGr = half3(Rot(nGr.xy, -2.03), nGr.z);
                    half gravMask = saturate(bW2 * (0.42h + (macro.r - 0.5h) * 1.2h) + bW1 * 0.10h + bW3 * 0.15h);
                    half wGrav = saturate((gravMask - 0.5h) * 3.0h + (Luma(grav) * 1.6h - groundH) * 0.6h + 0.5h) * step(0.02h, gravMask) * (1.0h - volcW);
                    groundCol = lerp(groundCol, grav * half3(1.04h, 1.0h, 0.95h), wGrav);
                    groundTN = normalize(lerp(groundTN, nGr, wGrav));
                    groundH = lerp(groundH, Luma(grav) * 1.6h, wGrav);

                    // A4/A5 "Char": chão vira basalto escuro + cinza; o basalto entra pelo topo (mapa projetado de cima)
                    // 2 escalas giradas misturadas pelo macro: quebra a malha regular das placas (não vira "piso")
                    float2 uvC1 = Rot(P.xz, 0.9) / _RockScale + 0.17;
                    float2 uvC2 = Rot(P.xz, 2.47) / (_RockScale * 1.73) + float2(0.61, 0.29);
                    half mC = smoothstep(0.38h, 0.62h, macro3.b * 0.6h + macro2.g * 0.4h);
                    half4 charTop = lerp(SAMPLE_TEXTURE2D(_RockMap, sampler_AshMap, uvC1), SAMPLE_TEXTURE2D(_RockMap, sampler_AshMap, uvC2), mC);
                    half3 cN1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_RockNormal, sampler_AshMap, uvC1), 1.0h);
                    half3 cN2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_RockNormal, sampler_AshMap, uvC2), 1.0h);
                    cN1 = half3(Rot(cN1.xy, -0.9), cN1.z);
                    cN2 = half3(Rot(cN2.xy, -2.47), cN2.z);
                    half3 charN = normalize(lerp(cN1, cN2, mC));
                    half charMask = saturate((bW4 + bW5) * (0.62h + (macro2.r - 0.5h) * 1.0h));
                    half charH = Luma(charTop.rgb) * 2.0h;
                    half wChar = saturate((charMask - 0.5h) * 3.5h + (charH - groundH) * 0.7h + 0.5h) * step(0.02h, charMask);
                    half cvein = saturate((charTop.b - charTop.r) * 3.2h - 0.2h);
                    half cl = Luma(charTop.rgb);
                    // veio do arquivo é ciano claro: vira fresta escura; o ciano volta só como emissivo fraco (abaixo do bloom)
                    half3 charCol = lerp(charTop.rgb * half3(1.10h, 1.00h, 0.90h), half3(cl, cl, cl) * 0.45h, saturate(cvein * 1.2h));
                    // cinza vulcânica (Flow) assentada entre as placas
                    float2 uvCA = Rot(P.xz, 1.21) / _CharAshScale + float2(0.44, 0.08);
                    half3 cash = SAMPLE_TEXTURE2D(_CharAshMap, sampler_AshMap, uvCA).rgb;
                    half3 nCA = UnpackNormalScale(SAMPLE_TEXTURE2D(_CharAshNormal, sampler_AshMap, uvCA), 0.9h);
                    nCA = half3(Rot(nCA.xy, -1.21), nCA.z);
                    half caW = saturate(0.25h + (macro.g - 0.5h) * 1.1h + bW5 * 0.25h) * ashCover;
                    charCol = lerp(charCol, cash * 1.35h * _CharAshTint.rgb, caW);
                    charN = normalize(lerp(charN, nCA, caW));
                    groundCol = lerp(groundCol, charCol, wChar);
                    groundTN = normalize(lerp(groundTN, charN, wChar));
                    groundH = lerp(groundH, charH, wChar);
                    charVein = cvein * wChar * (bW4 + bW5) * (1.0h - caW);

                    // trilha batida com pegadas (Flow): miolo da trilha nave->caverna (UV1.y), some na A4/A5
                    float2 uvTr = Rot(P.xz, 0.31) / _TrailScale + float2(0.52, 0.13);
                    half3 trc = SAMPLE_TEXTURE2D(_TrailMap, sampler_AshMap, uvTr).rgb;
                    half3 nTr = UnpackNormalScale(SAMPLE_TEXTURE2D(_TrailNormal, sampler_AshMap, uvTr), 0.9h);
                    nTr = half3(Rot(nTr.xy, -0.31), nTr.z);
                    half trailCore = 1.0h - smoothstep(0.0h, 1.0h, saturate(input.trail + (macro2.r - 0.5h) * 0.5h));
                    half wTrail = trailCore * _TrailStrength * saturate(bW1 + bW2 + bW3 + bW4 * 0.4h) * flatG * (1.0h - volcW * 0.8h);
                    groundCol = lerp(groundCol, trc * half3(1.0h, 0.97h, 0.93h), wTrail);
                    groundTN = normalize(lerp(groundTN, nTr, wTrail));
                    groundH = lerp(groundH, Luma(trc) * 1.4h, wTrail);
                }

                // ---------------- basalto (triplanar)
                half3 an = abs(N);
                half3 an2 = an * an;
                half3 bw = an2 * an2;
                bw /= max(bw.x + bw.y + bw.z, 1e-4h);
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
                // AAA Fase 1: A1–A3 = penhasco em camadas (terracota dessaturada); A4–A5 = basalto com veio ciano
                half cliffW = 0;
                half3 cliffAlb = rock;
                UNITY_BRANCH
                if (_BandEnable > 0.5h)
                {
                    cliffW = saturate(bW1 + bW2 + bW3) * (1.0h - saturate(input.color.g) * 0.8h);
                    float2 cX = P.zy / _CliffScale, cY = P.xz / _CliffScale + 0.5, cZ = P.xy / _CliffScale + 0.25;
                    half3 cA = SAMPLE_TEXTURE2D(_CliffMap, sampler_AshMap, cX).rgb * bw.x
                             + SAMPLE_TEXTURE2D(_CliffMap, sampler_AshMap, cY).rgb * bw.y
                             + SAMPLE_TEXTURE2D(_CliffMap, sampler_AshMap, cZ).rgb * bw.z;
                    half cal = Luma(cA);
                    cliffAlb = lerp(cA, half3(cal, cal, cal), 0.38h) * _CliffTint.rgb;
                    tX = lerp(tX, UnpackNormalScale(SAMPLE_TEXTURE2D(_CliffNormal, sampler_AshMap, cX), _RockNormalStrength), cliffW);
                    tY = lerp(tY, UnpackNormalScale(SAMPLE_TEXTURE2D(_CliffNormal, sampler_AshMap, cY), _RockNormalStrength), cliffW);
                    tZ = lerp(tZ, UnpackNormalScale(SAMPLE_TEXTURE2D(_CliffNormal, sampler_AshMap, cZ), _RockNormalStrength), cliffW);
                }
                // whiteout triplanar (Golus)
                half3 axisSign = sign(N);
                tX.z *= axisSign.x; tY.z *= axisSign.y; tZ.z *= axisSign.z;
                half3 wX = half3(tX.xy + N.zy, abs(tX.z) * N.x).zyx;
                half3 wY = half3(tY.xy + N.xz, abs(tY.z) * N.y).xzy;
                half3 wZ = half3(tZ.xy + N.xy, abs(tZ.z) * N.z);
                half3 rockN = normalize(wX * bw.x + wY * bw.y + wZ * bw.z + half3(0.0h, 1e-4h, 0.0h));

                // veios ciano: viram frestas escuras longe da caverna; perto da caverna acendem
                half vein = saturate((rock.b - rock.r) * 3.2h - 0.2h);
                half rl = Luma(rock);
                half cave = caveG;
                half3 rockDesat = lerp(rock, half3(rl, rl, rl) * 0.55h, vein * _VeinDesaturate * (1.0h - cave * 0.7h));
                half3 rockCol = rockDesat * _RockTint.rgb;
                rockCol *= lerp(0.82h, 1.12h, macro.b);
                rockCol = lerp(rockCol, cliffAlb * lerp(0.86h, 1.08h, macro.b), cliffW);
                vein *= 1.0h - cliffW;

                // ---------------- pesos
                half slope = 1.0h - saturate(N.y);
                half rockW = saturate(input.color.r);
                // inclinação forte = rocha mesmo no andável (nunca areia num paredão)
                rockW = max(rockW, smoothstep(_SlopeRock, _SlopeRock + 0.18h, slope));
                // topos planos: terra/capim assentados (por manchas)
                half flatTop = smoothstep(0.86h, 0.97h, N.y) * saturate(input.color.r);
                rockW *= 1.0h - flatTop * _TopAsh * smoothstep(0.30h, 0.70h, macro2.b + 0.15h);
                // height blend suave em degradê orgânico (quebra qualquer transição reta entre areia/terra e rocha)
                half hRock = rl * 2.0h;
                half hAsh = groundH;
                half edgeWarp = (macro2.r - 0.5h) * 0.28h + (macro.b - 0.5h) * 0.16h;
                half softSharp = min(_BlendSharp, 2.2h);
                half rockBlended = saturate(rockW + edgeWarp * (1.0h - abs(rockW - 0.5h) * 1.6h));
                half wr = saturate((rockBlended - 0.5h) * softSharp + 0.5h + (hRock - hAsh) * 0.45h * (1.0h - abs(rockBlended - 0.5h) * 1.8h));
                wr = smoothstep(0.06h, 0.94h, wr) * smoothstep(0.0h, 0.18h, rockW);
                wr = max(wr, smoothstep(0.92h, 0.995h, rockW));

                half3 albedo = lerp(groundCol, rockCol, wr);

                // chamuscado (nave): escurece e acende grãos quentes
                half scorch = scorchB;
                albedo *= 1.0h - scorch * min(_ScorchDark, 0.25h) * (1.0h - wr * 0.5h);
                half embers = ash.a * scorch * (1.0h - wr) * volcW;
                // caverna: cinza esfria (azul-grafite) na transição para a zona B
                albedo = lerp(albedo, albedo * half3(0.80h, 0.90h, 1.08h), cave * _CaveCool);

                half3 nWS = normalize(lerp(TopNormal(groundTN, N), rockN, wr) + half3(0.0h, 1e-4h, 0.0h));

                SurfaceData sd = (SurfaceData)0;
                sd.albedo = max(saturate(albedo), half3(0.15h, 0.12h, 0.095h));
                sd.metallic = 0.0h;
                sd.specular = half3(0,0,0);
                sd.smoothness = lerp(lerp(0.06h, 0.03h, grassW), _RockSmoothness, wr);
                sd.normalTS = half3(0,0,1);
                sd.occlusion = lerp(1.0h, saturate(input.color.a), _AOStrength);
                sd.emission = _EmberColor.rgb * embers * embers * 1.6h
                            + _VeinGlow.rgb * vein * cave * cave * wr * (1.0h - 0.6h * _BandEnable) // AAA: veio aceso mais contido (leitura do monstro)
                            + _CharVeinGlow.rgb * (vein * wr * (bW4 + bW5) + charVein * (1.0h - wr)) * _BandEnable;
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
                id.bakedGI = max(SampleSH(nWS), half3(0.34h, 0.29h, 0.25h));
                id.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                id.shadowMask = half4(1,1,1,1);

                half4 color = UniversalFragmentPBR(id, sd);
                color.rgb = MixFog(color.rgb, id.fogCoord);
                color.a = 1.0h;
                return color;
            }
            ENDHLSL
        }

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
