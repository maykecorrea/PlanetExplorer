// Planet Discover - Shared AAA 6-Layer Planetary Biome Terrain Shader (Fases 3-10 + Epilogue).
// Strictly SRP-Batcher-safe: single HLSLINCLUDE + identical CBUFFER_START(UnityPerMaterial)
// across all 4 passes (ForwardLit, ShadowCaster, DepthOnly, DepthNormals), zero pass reuse, target 4.5.
// Control maps:
//   _Control0 (RGBA): normalized weights for Layer 0 (R), Layer 1 (G), Layer 2 (B), Layer 3 cliff/rock (A)
//   _Control1 (RGBA): Layer 4 weight (R), Layer 5 weight (G), Wetness01 mask (B), Emissive01 vein mask (A)
// Features:
//   - Luminance height-blend across 6 PBR layers with adjustable contrast.
//   - Dual-scale rotated anti-tiling + 2-octave macro tonal variation.
//   - Automatic world-space triplanar rock projection (Layer 3) with Whiteout normal blend on steep slopes.
//   - Wetness / mirror glaze darkening and smoothness boost driven by _Control1.b.
//   - Gently pulsing emissive veins driven by _Control1.a * _EmissiveColor * _EmissiveIntensity.
Shader "PlanetDiscover/Environment/PlanetaryBiomeTerrainAAA"
{
    Properties
    {
        [MainTexture] _BaseMap("Base (fallback compat)", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)

        [Header(Splat Maps)]
        _Control0("Control 0 (RGBA = L0..L3 Weights)", 2D) = "black" {}
        _Control1("Control 1 (R=L4 G=L5 B=Wetness A=Emissive)", 2D) = "black" {}

        [Header(Layer 0)]
        _Layer0("Layer 0 Albedo", 2D) = "white" {}
        [Normal] _Layer0Normal("Layer 0 Normal", 2D) = "bump" {}
        _Layer0Tint("Layer 0 Tint", Color) = (1, 1, 1, 1)
        _Layer0Scale("Layer 0 Meters/Tile", Float) = 6.0
        _Layer0Smoothness("Layer 0 Smoothness", Range(0, 1)) = 0.22

        [Header(Layer 1)]
        _Layer1("Layer 1 Albedo", 2D) = "white" {}
        [Normal] _Layer1Normal("Layer 1 Normal", 2D) = "bump" {}
        _Layer1Tint("Layer 1 Tint", Color) = (1, 1, 1, 1)
        _Layer1Scale("Layer 1 Meters/Tile", Float) = 5.5
        _Layer1Smoothness("Layer 1 Smoothness", Range(0, 1)) = 0.20

        [Header(Layer 2)]
        _Layer2("Layer 2 Albedo", 2D) = "white" {}
        [Normal] _Layer2Normal("Layer 2 Normal", 2D) = "bump" {}
        _Layer2Tint("Layer 2 Tint", Color) = (1, 1, 1, 1)
        _Layer2Scale("Layer 2 Meters/Tile", Float) = 5.0
        _Layer2Smoothness("Layer 2 Smoothness", Range(0, 1)) = 0.28

        [Header(Layer 3 Cliff Triplanar)]
        _Layer3("Layer 3 Albedo (Triplanar Cliff)", 2D) = "white" {}
        [Normal] _Layer3Normal("Layer 3 Normal", 2D) = "bump" {}
        _Layer3Tint("Layer 3 Tint", Color) = (1, 1, 1, 1)
        _Layer3Scale("Layer 3 Meters/Tile", Float) = 7.0
        _Layer3Smoothness("Layer 3 Smoothness", Range(0, 1)) = 0.30

        [Header(Layer 4)]
        _Layer4("Layer 4 Albedo", 2D) = "white" {}
        [Normal] _Layer4Normal("Layer 4 Normal", 2D) = "bump" {}
        _Layer4Tint("Layer 4 Tint", Color) = (1, 1, 1, 1)
        _Layer4Scale("Layer 4 Meters/Tile", Float) = 5.5
        _Layer4Smoothness("Layer 4 Smoothness", Range(0, 1)) = 0.26

        [Header(Layer 5)]
        _Layer5("Layer 5 Albedo", 2D) = "white" {}
        [Normal] _Layer5Normal("Layer 5 Normal", 2D) = "bump" {}
        _Layer5Tint("Layer 5 Tint", Color) = (1, 1, 1, 1)
        _Layer5Scale("Layer 5 Meters/Tile", Float) = 4.8
        _Layer5Smoothness("Layer 5 Smoothness", Range(0, 1)) = 0.34

        [Header(Blending Anti Tiling Triplanar)]
        _NormalStrength("Normal Strength", Range(0, 2)) = 1.0
        _MacroNoiseScale("Macro Noise Scale (1/m)", Float) = 0.018
        _MacroStrength("Macro Variation Strength", Range(0, 0.6)) = 0.24
        _HeightBlendContrast("Height Blend Contrast", Range(0.2, 4.0)) = 1.65
        _TriplanarStartSlope("Triplanar Start Slope (1-up)", Range(0.05, 0.85)) = 0.35
        _TriplanarSharpness("Triplanar Projection Sharpness", Range(1.0, 12.0)) = 4.0

        [Header(Wetness And Emissive Veins)]
        _WetSmoothness("Wet Smoothness Target", Range(0, 1)) = 0.72
        _WetDarken("Wet Albedo Darken", Range(0, 0.7)) = 0.30
        _EmissiveColor("Emissive Vein Color", Color) = (0, 0, 0, 1)
        _EmissiveIntensity("Emissive Vein Intensity", Range(0, 8)) = 0.0
        _EmissivePulseSpeed("Emissive Pulse Speed", Range(0, 10)) = 1.6

        [Header(Height Mist Blend)]
        _HeightMistStrength("Height Mist Strength", Range(0, 1)) = 0.16
        _HeightMistBaseY("Height Mist Base Y (m)", Float) = -12.0
        _HeightMistTopY("Height Mist Top Y (m)", Float) = 16.0
        _HeightMistStartDist("Height Mist Start Distance (m)", Float) = 65.0
        _HeightMistEndDist("Height Mist End Distance (m)", Float) = 380.0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        TEXTURE2D(_Control0); SAMPLER(sampler_Control0);
        TEXTURE2D(_Control1);

        TEXTURE2D(_Layer0); SAMPLER(sampler_Layer0);
        TEXTURE2D(_Layer0Normal);
        TEXTURE2D(_Layer1);
        TEXTURE2D(_Layer1Normal);
        TEXTURE2D(_Layer2);
        TEXTURE2D(_Layer2Normal);
        TEXTURE2D(_Layer3);
        TEXTURE2D(_Layer3Normal);
        TEXTURE2D(_Layer4);
        TEXTURE2D(_Layer4Normal);
        TEXTURE2D(_Layer5);
        TEXTURE2D(_Layer5Normal);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4  _BaseColor;
            float4 _Control0_ST;

            half4  _Layer0Tint;
            float  _Layer0Scale;
            half   _Layer0Smoothness;

            half4  _Layer1Tint;
            float  _Layer1Scale;
            half   _Layer1Smoothness;

            half4  _Layer2Tint;
            float  _Layer2Scale;
            half   _Layer2Smoothness;

            half4  _Layer3Tint;
            float  _Layer3Scale;
            half   _Layer3Smoothness;

            half4  _Layer4Tint;
            float  _Layer4Scale;
            half   _Layer4Smoothness;

            half4  _Layer5Tint;
            float  _Layer5Scale;
            half   _Layer5Smoothness;

            half   _NormalStrength;
            float  _MacroNoiseScale;
            half   _MacroStrength;
            half   _HeightBlendContrast;
            half   _TriplanarStartSlope;
            half   _TriplanarSharpness;

            half   _WetSmoothness;
            half   _WetDarken;
            half4  _EmissiveColor;
            half   _EmissiveIntensity;
            half   _EmissivePulseSpeed;

            half   _HeightMistStrength;
            float  _HeightMistBaseY;
            float  _HeightMistTopY;
            float  _HeightMistStartDist;
            float  _HeightMistEndDist;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex PDBiomeTerrainVert
            #pragma fragment PDBiomeTerrainFrag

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

            half PBLuma(half3 c)
            {
                return dot(c, half3(0.299h, 0.587h, 0.114h));
            }

            float2 RotateUVPB(float2 uv, float cosA, float sinA)
            {
                return float2(cosA * uv.x - sinA * uv.y, sinA * uv.x + cosA * uv.y);
            }

            half HashPB(float2 p)
            {
                float h = dot(p, float2(127.1, 311.7));
                return frac(sin(h) * 43758.5453);
            }

            half ValueNoisePB(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                half a = HashPB(i);
                half b = HashPB(i + float2(1.0, 0.0));
                half c = HashPB(i + float2(0.0, 1.0));
                half d = HashPB(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            void SampleAntiTiledLayerPB(
                TEXTURE2D_PARAM(albedoTex, smp),
                TEXTURE2D_PARAM(normalTex, nsmp),
                float2 worldXZ,
                float metersPerTile,
                half antiTileBlend,
                half normalScale,
                out half3 albedo,
                out half3 normalTS)
            {
                float invS = 1.0 / max(metersPerTile, 0.25);
                float2 uvA = worldXZ * invS;
                float2 uvB = RotateUVPB(uvA, 0.81915, 0.57358) * 0.47 + float2(0.37, 0.61);

                half3 a0 = SAMPLE_TEXTURE2D(albedoTex, smp, uvA).rgb;
                half3 a1 = SAMPLE_TEXTURE2D(albedoTex, smp, uvB).rgb;
                albedo = lerp(a0, a1, antiTileBlend);

                half3 n0 = UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvA), normalScale);
                half3 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvB), normalScale);
                normalTS = normalize(lerp(n0, n1, antiTileBlend) + half3(0.0h, 0.0h, 0.001h));
            }

            void SampleTriplanarLayerPB(
                TEXTURE2D_PARAM(albedoTex, smp),
                TEXTURE2D_PARAM(normalTex, nsmp),
                float3 posWS,
                half3 nWS,
                float metersPerTile,
                half sharpness,
                half normalScale,
                out half3 albedo,
                out half3 worldNormalOut)
            {
                float invS = 1.0 / max(metersPerTile, 0.25);
                half3 blend = abs(nWS);
                blend = pow(max(blend, half3(0.001h, 0.001h, 0.001h)), max(sharpness, 1.0h));
                blend /= max(blend.x + blend.y + blend.z, 0.001h);

                float2 uvX = posWS.zy * invS;
                float2 uvY = posWS.xz * invS;
                float2 uvZ = posWS.xy * invS;

                half3 cx = SAMPLE_TEXTURE2D(albedoTex, smp, uvX).rgb;
                half3 cy = SAMPLE_TEXTURE2D(albedoTex, smp, uvY).rgb;
                half3 cz = SAMPLE_TEXTURE2D(albedoTex, smp, uvZ).rgb;
                albedo = cx * blend.x + cy * blend.y + cz * blend.z;

                half3 tnX = UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvX), normalScale);
                half3 tnY = UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvY), normalScale);
                half3 tnZ = UnpackNormalScale(SAMPLE_TEXTURE2D(normalTex, nsmp, uvZ), normalScale);

                // Whiteout world-space triplanar normal blending (sign-safe on vertical cliffs).
                tnX = half3(tnX.xy + nWS.zy, abs(tnX.z) * nWS.x);
                tnY = half3(tnY.xy + nWS.xz, abs(tnY.z) * nWS.y);
                tnZ = half3(tnZ.xy + nWS.xy, abs(tnZ.z) * nWS.z);

                worldNormalOut = normalize(
                    tnX.zyx * blend.x + tnY.xzy * blend.y + tnZ.xyz * blend.z + half3(0.0h, 0.0001h, 0.0h));
            }

            half3x3 BuildSafeTBNPB(half3 nWS, half4 tangentWS)
            {
                float3 tRaw = tangentWS.xyz;
                float tLenSq = dot(tRaw, tRaw);
                float3 t;
                float3 b;
                if (tLenSq > 1e-4)
                {
                    t = normalize(tRaw - nWS * dot(nWS, tRaw));
                    b = tangentWS.w * cross(nWS, t);
                }
                else
                {
                    float3 upRef = abs(nWS.y) > 0.99h ? float3(1.0, 0.0, 0.0) : float3(0.0, 1.0, 0.0);
                    t = normalize(cross(upRef, nWS));
                    b = cross(nWS, t);
                }
                return half3x3(t, b, nWS);
            }

            Varyings PDBiomeTerrainVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs vp = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs vn = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = vp.positionCS;
                output.positionWS = vp.positionWS;
                output.uv = input.uv;
                output.normalWS = NormalizeNormalPerPixel(vn.normalWS);
                real tangentSign = input.tangentOS.w * GetOddNegativeScale();
                output.tangentWS = half4(vn.tangentWS.xyz, tangentSign);
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(vp.positionCS.z);
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                output.shadowCoord = GetShadowCoord(vp);
            #endif
                return output;
            }

            half4 PDBiomeTerrainFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 ctrlUV = TRANSFORM_TEX(input.uv, _Control0);
                half4 c0 = max(SAMPLE_TEXTURE2D(_Control0, sampler_Control0, ctrlUV), 0.0h);
                half4 rawCtrl1 = saturate(SAMPLE_TEXTURE2D(_Control1, sampler_Control0, ctrlUV));
                half2 c1 = rawCtrl1.rg;

                half totalW = c0.x + c0.y + c0.z + c0.w + c1.x + c1.y;
                if (totalW < 0.001h)
                {
                    c0 = half4(1.0h, 0.0h, 0.0h, 0.0h);
                    c1 = half2(0.0h, 0.0h);
                    totalW = 1.0h;
                }
                half invTotalW = 1.0h / totalW;
                c0 *= invTotalW;
                c1 *= invTotalW;

                half3 nWS = NormalizeNormalPerPixel(input.normalWS);
                half slope = saturate(1.0h - max(dot(nWS, half3(0.0h, 1.0h, 0.0h)), 0.0h));
                half triEnd = min(_TriplanarStartSlope + 0.30h, 0.98h);
                half triFactor = smoothstep(_TriplanarStartSlope, max(triEnd, _TriplanarStartSlope + 0.01h), slope);

                // Steep slopes automatically project Layer 3 (triplanar cliff/rock).
                c0.w = max(c0.w, triFactor * 0.92h);
                half reNorm = 1.0h / max(c0.x + c0.y + c0.z + c0.w + c1.x + c1.y, 0.001h);
                c0 *= reNorm;
                c1 *= reNorm;

                // Dual-scale macro anti-tiling and subtle landscape tonal variation.
                float2 macroUV = input.positionWS.xz * max(_MacroNoiseScale, 0.0005);
                half macroA = ValueNoisePB(macroUV);
                half macroB = ValueNoisePB(RotateUVPB(macroUV * 2.13, 0.7071, 0.7071) + 7.3);
                half macroN = saturate(macroA * 0.65h + macroB * 0.35h);
                half antiTile = 0.46h * smoothstep(0.20h, 0.80h, macroN);

                half3 alb[6];
                half3 nrmTS[6];
                half  lum[6];
                half3 layer3WorldN = nWS;

                SampleAntiTiledLayerPB(TEXTURE2D_ARGS(_Layer0, sampler_Layer0), TEXTURE2D_ARGS(_Layer0Normal, sampler_Layer0), input.positionWS.xz, _Layer0Scale, antiTile, _NormalStrength, alb[0], nrmTS[0]);
                SampleAntiTiledLayerPB(TEXTURE2D_ARGS(_Layer1, sampler_Layer0), TEXTURE2D_ARGS(_Layer1Normal, sampler_Layer0), input.positionWS.xz, _Layer1Scale, antiTile, _NormalStrength, alb[1], nrmTS[1]);
                SampleAntiTiledLayerPB(TEXTURE2D_ARGS(_Layer2, sampler_Layer0), TEXTURE2D_ARGS(_Layer2Normal, sampler_Layer0), input.positionWS.xz, _Layer2Scale, antiTile, _NormalStrength, alb[2], nrmTS[2]);
                SampleTriplanarLayerPB(TEXTURE2D_ARGS(_Layer3, sampler_Layer0), TEXTURE2D_ARGS(_Layer3Normal, sampler_Layer0), input.positionWS, nWS, _Layer3Scale, _TriplanarSharpness, _NormalStrength * 1.10h, alb[3], layer3WorldN);
                nrmTS[3] = half3(0.0h, 0.0h, 1.0h);
                SampleAntiTiledLayerPB(TEXTURE2D_ARGS(_Layer4, sampler_Layer0), TEXTURE2D_ARGS(_Layer4Normal, sampler_Layer0), input.positionWS.xz, _Layer4Scale, antiTile, _NormalStrength, alb[4], nrmTS[4]);
                SampleAntiTiledLayerPB(TEXTURE2D_ARGS(_Layer5, sampler_Layer0), TEXTURE2D_ARGS(_Layer5Normal, sampler_Layer0), input.positionWS.xz, _Layer5Scale, antiTile, _NormalStrength, alb[5], nrmTS[5]);

                alb[0] *= _Layer0Tint.rgb;
                alb[1] *= _Layer1Tint.rgb;
                alb[2] *= _Layer2Tint.rgb;
                alb[3] *= _Layer3Tint.rgb;
                alb[4] *= _Layer4Tint.rgb;
                alb[5] *= _Layer5Tint.rgb;

                [unroll]
                for (int i = 0; i < 6; i++)
                    lum[i] = PBLuma(alb[i]);

                half contrast = max(_HeightBlendContrast, 0.2h);
                half blendDepth = clamp(0.32h / contrast, 0.05h, 0.45h);

                half h0 = lum[0] * contrast + c0.x * 2.0h;
                half h1 = lum[1] * contrast + c0.y * 2.0h;
                half h2 = lum[2] * contrast + c0.z * 2.0h;
                half h3 = lum[3] * contrast + c0.w * 2.0h;
                half h4 = lum[4] * contrast + c1.x * 2.0h;
                half h5 = lum[5] * contrast + c1.y * 2.0h;

                half hMax = max(max(max(h0, h1), max(h2, h3)), max(h4, h5)) - blendDepth;

                half4 b0 = half4(
                    max(h0 - hMax, 0.0h) * saturate(c0.x * 10.0h),
                    max(h1 - hMax, 0.0h) * saturate(c0.y * 10.0h),
                    max(h2 - hMax, 0.0h) * saturate(c0.z * 10.0h),
                    max(h3 - hMax, 0.0h) * saturate(c0.w * 10.0h));
                half2 b1 = half2(
                    max(h4 - hMax, 0.0h) * saturate(c1.x * 10.0h),
                    max(h5 - hMax, 0.0h) * saturate(c1.y * 10.0h));

                half bSum = b0.x + b0.y + b0.z + b0.w + b1.x + b1.y;
                half invB = 1.0h / max(bSum, 0.0001h);
                b0 *= invB;
                b1 *= invB;

                half3 albedo = alb[0] * b0.x + alb[1] * b0.y + alb[2] * b0.z + alb[3] * b0.w
                             + alb[4] * b1.x + alb[5] * b1.y;

                // Macro tonal variation without distorting biome palette.
                half macroVal = lerp(1.0h - _MacroStrength, 1.0h + _MacroStrength, macroN);
                albedo *= macroVal * _BaseColor.rgb;

                // Combine planar tangent-space normals (L0,L1,L2,L4,L5) with triplanar world-space cliff normal (L3).
                half planarWeightSum = max(b0.x + b0.y + b0.z + b1.x + b1.y, 0.0001h);
                half3 planarNormalTS = normalize(
                    (nrmTS[0] * b0.x + nrmTS[1] * b0.y + nrmTS[2] * b0.z
                   + nrmTS[4] * b1.x + nrmTS[5] * b1.y) / planarWeightSum
                   + half3(0.0h, 0.0h, 0.001h));

                half3x3 tangentToWorld = BuildSafeTBNPB(nWS, input.tangentWS);
                half3 planarWorldN = NormalizeNormalPerPixel(TransformTangentToWorld(planarNormalTS, tangentToWorld));
                half3 worldNormal = NormalizeNormalPerPixel(lerp(planarWorldN, layer3WorldN, b0.w));

                half smoothness =
                    _Layer0Smoothness * b0.x + _Layer1Smoothness * b0.y + _Layer2Smoothness * b0.z + _Layer3Smoothness * b0.w
                  + _Layer4Smoothness * b1.x + _Layer5Smoothness * b1.y;

                // Wetness / glaze driven by _Control1.b, capped at 0.72 so non-water terrain avoids plastic sheen.
                half wetMask = rawCtrl1.b;
                albedo *= lerp(1.0h, 1.0h - saturate(_WetDarken), wetMask);
                worldNormal = NormalizeNormalPerPixel(lerp(worldNormal, nWS, wetMask * 0.65h));
                half wetSmoothTarget = min(_WetSmoothness, 0.72h);
                smoothness = saturate(lerp(smoothness, max(smoothness, wetSmoothTarget), wetMask));

                // Gently pulsing emissive veins driven by _Control1.a.
                half emissiveMask = rawCtrl1.a;
                half pulse = 0.78h + 0.22h * sin(_Time.y * _EmissivePulseSpeed + macroN * 6.28318h + (input.positionWS.x + input.positionWS.z) * 0.035h);
                half3 emission = _EmissiveColor.rgb * (emissiveMask * _EmissiveIntensity * pulse);

                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = saturate(albedo);
                surfaceData.metallic = wetMask * 0.08h;
                surfaceData.specular = half3(0.0h, 0.0h, 0.0h);
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = half3(0.0h, 0.0h, 1.0h);
                surfaceData.emission = emission;
                surfaceData.occlusion = 1.0h;
                surfaceData.alpha = 1.0h;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.tangentToWorld = tangentToWorld;
                inputData.normalWS = worldNormal;
                inputData.viewDirectionWS = viewDirWS;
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
            #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                if (_HeightMistStrength > 0.001h)
                {
                    float camDist = distance(_WorldSpaceCameraPos, input.positionWS);
                    half distMask = (half)smoothstep(_HeightMistStartDist, max(_HeightMistEndDist, _HeightMistStartDist + 1.0), camDist);
                    half heightMask = 1.0h - (half)smoothstep(_HeightMistBaseY, max(_HeightMistTopY, _HeightMistBaseY + 1.0), input.positionWS.y);
                    half mistAmount = saturate(heightMask * distMask * _HeightMistStrength);
                    color.rgb = lerp(color.rgb, unity_FogColor.rgb, mistAmount);
                }
            #endif
                color.a = 1.0h;
                return color;
            }
            ENDHLSL
        }

        // SRP-Batcher-safe ShadowCaster sharing identical UnityPerMaterial CBUFFER.
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex PDBiomeShadowVert
            #pragma fragment PDBiomeShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct PBShadowAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct PBShadowVaryings { float4 positionCS : SV_POSITION; };

            PBShadowVaryings PDBiomeShadowVert(PBShadowAttributes input)
            {
                PBShadowVaryings o = (PBShadowVaryings)0;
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

            half4 PDBiomeShadowFrag(PBShadowVaryings input) : SV_Target { return 0; }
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
            #pragma target 4.5
            #pragma vertex PDBiomeDepthVert
            #pragma fragment PDBiomeDepthFrag
            #pragma multi_compile_instancing

            struct PBDepthAttributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct PBDepthVaryings { float4 positionCS : SV_POSITION; };

            PBDepthVaryings PDBiomeDepthVert(PBDepthAttributes input)
            {
                PBDepthVaryings o = (PBDepthVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }

            half PDBiomeDepthFrag(PBDepthVaryings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex PDBiomeDepthNormalsVert
            #pragma fragment PDBiomeDepthNormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_fragment _ _WRITE_RENDERING_LAYERS
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            struct PBDNAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct PBDNVaryings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            PBDNVaryings PDBiomeDepthNormalsVert(PBDNAttributes input)
            {
                PBDNVaryings o = (PBDNVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            void PDBiomeDepthNormalsFrag(PBDNVaryings input, out half4 outNormalWS : SV_Target0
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
