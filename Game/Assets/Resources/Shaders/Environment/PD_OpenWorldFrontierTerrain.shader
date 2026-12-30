// Planet Discover · Mundo Aberto 1000m×1000m · Terreno de Fronteira AAA (SRP-Batcher-safe).
// Splat por vertex color (COLOR RGBA, normalizado no shader):
//   R = Areia / Deserto (dunas, vento)
//   G = Terra rachada vermelha (hematita, platôs secos)
//   B = Cascalho / Arenito (trilhas, ruínas, bacia salina)
//   A = Rocha basáltica triplanar (fissuras, encostas íngremes, paredões)
// Recursos:
//   - Anti-tiling macro de 3 frequências rotacionadas em escala 1000×1000m (zero grade monótona).
//   - Height-blend nítido pelas luminâncias das texturas.
//   - Projeção triplanar automática para rocha basáltica em encostas (dot(normalWS, up)).
//   - Blending contínuo na borda do núcleo Cenário A (_CoreBlendRect + _CoreBlendFade).
//   - Sem dependência de vertex tangents (base ortonormal robusta para OpenWorldTerrainMeshBuilder).
//   - Único HLSLINCLUDE + CBUFFER_START(UnityPerMaterial) compartilhado em todos os passes.
Shader "PlanetDiscover/Environment/OpenWorldFrontierTerrain"
{
    Properties
    {
        [MainTexture] _BaseMap("Base (fallback sombra/profundidade)", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)

        [Header(Layer R Areia Deserto)]
        _SandMap("Sand Albedo", 2D) = "grey" {}
        [Normal] _SandNormal("Sand Normal", 2D) = "bump" {}
        _SandTint("Sand Tint", Color) = (0.98, 0.84, 0.66, 1)
        _SandScale("Sand Meters/Tile", Float) = 13.0
        _SandSmoothness("Sand Smoothness", Range(0,1)) = 0.14

        [Header(Layer G Terra Rachada Vermelha)]
        _CrackedMap("Cracked Earth Albedo", 2D) = "grey" {}
        [Normal] _CrackedNormal("Cracked Earth Normal", 2D) = "bump" {}
        _CrackedTint("Cracked Earth Tint", Color) = (0.92, 0.74, 0.62, 1)
        _CrackedScale("Cracked Earth Meters/Tile", Float) = 15.5
        _CrackedSmoothness("Cracked Earth Smoothness", Range(0,1)) = 0.12

        [Header(Layer B Cascalho Arenito)]
        _GravelMap("Gravel Sandstone Albedo", 2D) = "grey" {}
        [Normal] _GravelNormal("Gravel Sandstone Normal", 2D) = "bump" {}
        _GravelTint("Gravel Tint", Color) = (0.90, 0.82, 0.72, 1)
        _GravelScale("Gravel Meters/Tile", Float) = 11.0
        _GravelSmoothness("Gravel Smoothness", Range(0,1)) = 0.18

        [Header(Layer A Rocha Basaltica Triplanar)]
        _RockMap("Basalt Rock Albedo", 2D) = "grey" {}
        [Normal] _RockNormal("Basalt Rock Normal", 2D) = "bump" {}
        _RockTint("Basalt Tint", Color) = (0.68, 0.60, 0.56, 1)
        _RockScale("Basalt Meters/Tile", Float) = 16.0
        _RockSmoothness("Basalt Smoothness", Range(0,1)) = 0.25

        [Header(Anti Tiling Macro e Height Blend)]
        _NormalStrength("Normal Strength", Range(0,2)) = 0.88
        _HeightBlend("Height Blend Contrast", Range(0.2,4.0)) = 1.45
        _BlendDepth("Height Blend Depth", Range(0.04,0.6)) = 0.22
        _AntiTileMix("Anti-Tiling Dual Scale Mix", Range(0,1)) = 0.52
        _MacroScale("Macro Noise Scale (1/m)", Float) = 0.0085
        _MacroStrength("Macro Value Variation", Range(0,0.6)) = 0.26
        _MacroWarmColor("Macro Warm Tint", Color) = (1.08, 0.96, 0.86, 1)
        _MacroCoolColor("Macro Cool Tint", Color) = (0.88, 0.90, 0.98, 1)
        _TriplanarSlopeStart("Slope Triplanar Start (1-up)", Range(0.05,0.6)) = 0.16
        _TriplanarSlopeEnd("Slope Triplanar End (1-up)", Range(0.2,0.9)) = 0.46
        _DetailFadeDistance("Detail Normal Fade Distance (m)", Float) = 240.0

        [Header(Blend Nucleo Cenario A)]
        _CoreBlendEnable("Core Blend Enable (0/1)", Float) = 1.0
        _CoreBlendRect("Core Rect (minX, minZ, maxX, maxZ)", Vector) = (-4, -4, 234, 145)
        _CoreBlendFade("Core Border Fade Width (m)", Float) = 52.0
        _CoreBlendColor("Core Perimeter Tint", Color) = (0.82, 0.68, 0.54, 1)
        _CoreBlendStrength("Core Perimeter Mix", Range(0,1)) = 0.58
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_SandMap); SAMPLER(sampler_SandMap);
        TEXTURE2D(_SandNormal);
        TEXTURE2D(_CrackedMap);
        TEXTURE2D(_CrackedNormal);
        TEXTURE2D(_GravelMap);
        TEXTURE2D(_GravelNormal);
        TEXTURE2D(_RockMap);
        TEXTURE2D(_RockNormal);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _SandTint;
            float _SandScale;
            half _SandSmoothness;
            half4 _CrackedTint;
            float _CrackedScale;
            half _CrackedSmoothness;
            half4 _GravelTint;
            float _GravelScale;
            half _GravelSmoothness;
            half4 _RockTint;
            float _RockScale;
            half _RockSmoothness;
            half _NormalStrength;
            half _HeightBlend;
            half _BlendDepth;
            half _AntiTileMix;
            float _MacroScale;
            half _MacroStrength;
            half4 _MacroWarmColor;
            half4 _MacroCoolColor;
            half _TriplanarSlopeStart;
            half _TriplanarSlopeEnd;
            float _DetailFadeDistance;
            float _CoreBlendEnable;
            float4 _CoreBlendRect;
            float _CoreBlendFade;
            half4 _CoreBlendColor;
            half _CoreBlendStrength;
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
            #pragma vertex FrontierVert
            #pragma fragment FrontierFrag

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
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3  normalWS   : TEXCOORD2;
                half4  color      : TEXCOORD3;
                half   fogFactor  : TEXCOORD4;
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord : TEXCOORD5;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half FrontierLuma(half3 c) { return dot(c, half3(0.299h, 0.587h, 0.114h)); }

            float2 Rot2(float2 p, float c, float s)
            {
                return float2(c * p.x - s * p.y, s * p.x + c * p.y);
            }

            half Hash2(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            half Noise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                half a = Hash2(i);
                half b = Hash2(i + float2(1.0, 0.0));
                half c = Hash2(i + float2(0.0, 1.0));
                half d = Hash2(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            void SampleAntiTiled(
                TEXTURE2D_PARAM(albedoTex, smp),
                TEXTURE2D_PARAM(normalTex, nsmp),
                float2 worldXZ,
                float2 ddxXZ,
                float2 ddyXZ,
                float metersPerTile,
                half antiTileBlend,
                half normalScale,
                out half3 albedo,
                out half3 normalTS)
            {
                float invS = 1.0 / max(metersPerTile, 0.5);
                float2 uvA = worldXZ * invS;
                float2 uvB = Rot2(uvA, 0.78801, 0.61566) * 0.37 + float2(0.23, 0.71);
                float2 uvC = Rot2(uvA, -0.57358, 0.81915) * 0.19 + float2(0.59, 0.17);

                float2 ddxA = ddxXZ * invS;
                float2 ddyA = ddyXZ * invS;
                float2 ddxB = Rot2(ddxA, 0.78801, 0.61566) * 0.37;
                float2 ddyB = Rot2(ddyA, 0.78801, 0.61566) * 0.37;
                float2 ddxC = Rot2(ddxA, -0.57358, 0.81915) * 0.19;
                float2 ddyC = Rot2(ddyA, -0.57358, 0.81915) * 0.19;

                half3 a0 = SAMPLE_TEXTURE2D_GRAD(albedoTex, smp, uvA, ddxA, ddyA).rgb;
                half3 a1 = SAMPLE_TEXTURE2D_GRAD(albedoTex, smp, uvB, ddxB, ddyB).rgb;
                half3 a2 = SAMPLE_TEXTURE2D_GRAD(albedoTex, smp, uvC, ddxC, ddyC).rgb;
                albedo = lerp(a0, lerp(a1, a2, 0.38h), antiTileBlend);

                half3 n0 = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(normalTex, nsmp, uvA, ddxA, ddyA), normalScale);
                half3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(normalTex, nsmp, uvB, ddxB, ddyB), normalScale * 0.85h);
                normalTS = normalize(lerp(n0, n1, antiTileBlend * 0.75h) + half3(0.0h, 0.0h, 0.001h));
            }

            void SampleTriplanar(
                TEXTURE2D_PARAM(albedoTex, smp),
                TEXTURE2D_PARAM(normalTex, nsmp),
                float3 posWS,
                float3 ddxPos,
                float3 ddyPos,
                half3 nWS,
                float metersPerTile,
                half normalScale,
                out half3 albedo,
                out half3 worldNormalOut)
            {
                float invS = 1.0 / max(metersPerTile, 0.5);
                half3 blend = abs(nWS);
                blend = pow(max(blend, half3(0.001h, 0.001h, 0.001h)), 4.0h);
                blend /= max(blend.x + blend.y + blend.z, 0.001h);

                float2 uvX = posWS.zy * invS;
                float2 uvY = posWS.xz * invS;
                float2 uvZ = posWS.xy * invS;

                float2 ddxX = ddxPos.zy * invS; float2 ddyX = ddyPos.zy * invS;
                float2 ddxY = ddxPos.xz * invS; float2 ddyY = ddyPos.xz * invS;
                float2 ddxZ = ddxPos.xy * invS; float2 ddyZ = ddyPos.xy * invS;

                albedo = SAMPLE_TEXTURE2D_GRAD(albedoTex, smp, uvX, ddxX, ddyX).rgb * blend.x
                       + SAMPLE_TEXTURE2D_GRAD(albedoTex, smp, uvY, ddxY, ddyY).rgb * blend.y
                       + SAMPLE_TEXTURE2D_GRAD(albedoTex, smp, uvZ, ddxZ, ddyZ).rgb * blend.z;

                half3 tnX = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(normalTex, nsmp, uvX, ddxX, ddyX), normalScale);
                half3 tnY = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(normalTex, nsmp, uvY, ddxY, ddyY), normalScale);
                half3 tnZ = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(normalTex, nsmp, uvZ, ddxZ, ddyZ), normalScale);

                // Whiteout world-space triplanar normal blending (sign-safe on vertical cliffs).
                tnX = half3(tnX.xy + nWS.zy, abs(tnX.z) * nWS.x);
                tnY = half3(tnY.xy + nWS.xz, abs(tnY.z) * nWS.y);
                tnZ = half3(tnZ.xy + nWS.xy, abs(tnZ.z) * nWS.z);

                worldNormalOut = normalize(
                    tnX.zyx * blend.x + tnY.xzy * blend.y + tnZ.xyz * blend.z + half3(0.0h, 0.0001h, 0.0h));
            }

            float DistanceOutsideRect(float2 p, float4 r)
            {
                float dx = max(max(r.x - p.x, p.x - r.z), 0.0);
                float dz = max(max(r.y - p.y, p.y - r.w), 0.0);
                return sqrt(dx * dx + dz * dz);
            }

            Varyings FrontierVert(Attributes input)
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
                output.normalWS = NormalizeNormalPerPixel(vn.normalWS);
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(vp.positionCS.z);
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                output.shadowCoord = GetShadowCoord(vp);
            #endif
                return output;
            }

            half4 FrontierFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half3 nWS = NormalizeNormalPerPixel(input.normalWS);
                half slope = saturate(1.0h - max(dot(nWS, half3(0.0h, 1.0h, 0.0h)), 0.0h));
                half triFactor = smoothstep(_TriplanarSlopeStart, _TriplanarSlopeEnd, slope);

                // Pesos por vertex color RGBA (normalizados) + rocha em encostas
                half4 w = max(input.color, 0.0h);
                half wSum = w.r + w.g + w.b + w.a;
                if (wSum < 0.001h)
                    w = half4(0.45h, 0.30h, 0.20h, 0.05h);
                else
                    w /= wSum;

                w.a = max(w.a, triFactor * 0.90h);
                w /= max(w.r + w.g + w.b + w.a, 0.001h);

                // Macro noise multi-escala (elimina repetição em 1000×1000m)
                float2 mUV = input.positionWS.xz * _MacroScale;
                half nA = Noise2(mUV);
                half nB = Noise2(Rot2(mUV * 2.37, 0.7071, 0.7071) + 4.1);
                half nC = Noise2(Rot2(mUV * 5.91, -0.6428, 0.7660) + 11.7);
                half macroN = saturate(nA * 0.50h + nB * 0.32h + nC * 0.18h);
                half antiTile = _AntiTileMix * smoothstep(0.18h, 0.82h, nA * 0.6h + nB * 0.4h);

                // Suavização leve de normal à grande distância (reduz shimmer)
                float camDist = distance(_WorldSpaceCameraPos, input.positionWS);
                half distFade = 1.0h - smoothstep(_DetailFadeDistance * 0.55, _DetailFadeDistance * 1.45, camDist) * 0.55h;
                half normScale = _NormalStrength * distFade;

                // Precompute world-space derivatives outside dynamic branches so mip selection stays exact.
                float2 ddxXZ = ddx(input.positionWS.xz);
                float2 ddyXZ = ddy(input.positionWS.xz);
                float3 ddxPos = ddx(input.positionWS);
                float3 ddyPos = ddy(input.positionWS);

                half3 aSand = half3(0.0h, 0.0h, 0.0h);
                half3 nSand = half3(0.0h, 0.0h, 1.0h);
                half3 aCracked = half3(0.0h, 0.0h, 0.0h);
                half3 nCracked = half3(0.0h, 0.0h, 1.0h);
                half3 aGravel = half3(0.0h, 0.0h, 0.0h);
                half3 nGravel = half3(0.0h, 0.0h, 1.0h);
                half3 aRock = half3(0.0h, 0.0h, 0.0h);
                half3 nRockWS = nWS;

                UNITY_BRANCH if (w.r > 0.002h)
                    SampleAntiTiled(TEXTURE2D_ARGS(_SandMap, sampler_SandMap), TEXTURE2D_ARGS(_SandNormal, sampler_SandMap), input.positionWS.xz, ddxXZ, ddyXZ, _SandScale, antiTile, normScale, aSand, nSand);
                UNITY_BRANCH if (w.g > 0.002h)
                    SampleAntiTiled(TEXTURE2D_ARGS(_CrackedMap, sampler_SandMap), TEXTURE2D_ARGS(_CrackedNormal, sampler_SandMap), input.positionWS.xz, ddxXZ, ddyXZ, _CrackedScale, antiTile, normScale, aCracked, nCracked);
                UNITY_BRANCH if (w.b > 0.002h)
                    SampleAntiTiled(TEXTURE2D_ARGS(_GravelMap, sampler_SandMap), TEXTURE2D_ARGS(_GravelNormal, sampler_SandMap), input.positionWS.xz, ddxXZ, ddyXZ, _GravelScale, antiTile, normScale, aGravel, nGravel);
                UNITY_BRANCH if (w.a > 0.002h)
                    SampleTriplanar(TEXTURE2D_ARGS(_RockMap, sampler_SandMap), TEXTURE2D_ARGS(_RockNormal, sampler_SandMap), input.positionWS, ddxPos, ddyPos, nWS, _RockScale, normScale * 1.15h, aRock, nRockWS);

                aSand *= _SandTint.rgb;
                aCracked *= _CrackedTint.rgb;
                aGravel *= _GravelTint.rgb;
                aRock *= _RockTint.rgb;

                // Height-blend orgânico
                half4 activeMask = half4(
                    w.r > 0.002h ? 1.0h : 0.0h,
                    w.g > 0.002h ? 1.0h : 0.0h,
                    w.b > 0.002h ? 1.0h : 0.0h,
                    w.a > 0.002h ? 1.0h : 0.0h);
                half4 heights = half4(FrontierLuma(aSand), FrontierLuma(aCracked), FrontierLuma(aGravel), FrontierLuma(aRock));
                half4 hb = heights * _HeightBlend + w * 2.0h;
                half hbMax = max(max(hb.x, hb.y), max(hb.z, hb.w)) - _BlendDepth;
                half4 b = max(hb - hbMax, 0.0h) * saturate(w * 10.0h) * activeMask;
                b /= max(b.x + b.y + b.z + b.w, 0.001h);

                half3 albedo = aSand * b.x + aCracked * b.y + aGravel * b.z + aRock * b.w;
                half smoothness = dot(b, half4(_SandSmoothness, _CrackedSmoothness, _GravelSmoothness, _RockSmoothness));

                // Variação macro tonal (quebra horizontes repetidos)
                half3 macroTint = lerp(_MacroCoolColor.rgb, _MacroWarmColor.rgb, macroN);
                half macroVal = lerp(1.0h - _MacroStrength, 1.0h + _MacroStrength, macroN);
                albedo *= macroTint * macroVal * _BaseColor.rgb;

                // Blending contínuo na borda do núcleo Cenário A
                if (_CoreBlendEnable > 0.5)
                {
                    float dCore = DistanceOutsideRect(input.positionWS.xz, _CoreBlendRect);
                    float coreT = 1.0 - smoothstep(0.0, max(_CoreBlendFade, 1.0), dCore);
                    coreT *= _CoreBlendStrength;
                    albedo = lerp(albedo, albedo * 0.45h + _CoreBlendColor.rgb * 0.55h, (half)coreT);
                }

                // Base ortonormal alinhada ao UV mundial XZ (+X = T, +Z = B, +Y = N em terreno plano; sem depender de mesh.tangents).
                float3 refAxis = abs(nWS.z) < 0.99h ? float3(0.0, 0.0, 1.0) : float3(1.0, 0.0, 0.0);
                float3 tangentWS = normalize(cross(nWS, refAxis));
                float3 bitangentWS = normalize(cross(tangentWS, nWS));
                half3x3 tangentToWorld = half3x3(tangentWS, bitangentWS, nWS);

                // Combina normais planares em tangent-space com normal triplanar Whiteout em world-space (rocha/encostas).
                half planarWeightSum = max(b.x + b.y + b.z, 0.0001h);
                half3 planarNormalTS = normalize(
                    (nSand * b.x + nCracked * b.y + nGravel * b.z) / planarWeightSum
                    + half3(0.0h, 0.0h, 0.001h));
                half3 planarWorldN = NormalizeNormalPerPixel(TransformTangentToWorld(planarNormalTS, tangentToWorld));
                half3 worldNormal = NormalizeNormalPerPixel(lerp(planarWorldN, nRockWS, b.w));

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = saturate(albedo);
                surfaceData.metallic = 0.0h;
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = half3(0.0h, 0.0h, 1.0h);
                surfaceData.emission = half3(0.0h, 0.0h, 0.0h);
                surfaceData.occlusion = 1.0h;
                surfaceData.alpha = 1.0h;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.tangentToWorld = tangentToWorld;
                inputData.normalWS = worldNormal;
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
                inputData.bakedGI = SampleSH(inputData.normalWS);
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
