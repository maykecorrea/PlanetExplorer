Shader "PlanetDiscover/VFX/HangarJetFlameParticle"
{
    Properties
    {
        _BaseMap ("Flipbook Sprite Sheet", 2D) = "white" {}
        _FlipbookGrid ("Sprite Sheet Columns/Rows (x, y)", Vector) = (4, 4, 0, 0)
        [HDR] _CoreColor ("Electric Ion Core HDR", Color) = (0.32, 1.58, 3.05, 1.0)
        [HDR] _MidColor ("Primary Ion Plume HDR", Color) = (0.05, 0.78, 2.42, 1.0)
        [HDR] _TipColor ("Cooling Outer Ion Tip HDR", Color) = (0.02, 0.22, 1.28, 1.0)
        _Mode ("0=Flame4x4, 1=Smoke4x4, 2=HotEmber, 3=LightShaft", Float) = 0.0
        _Intensity ("Global HDR Intensity", Range(0.1, 6.0)) = 1.05
        _Alpha ("Global Alpha", Range(0.0, 2.0)) = 0.72
        _FlickerStrength ("Flicker Strength", Range(0.0, 0.7)) = 0.20
        _FlickerSpeed ("Flicker Speed", Float) = 24.0
        _DepthFadeDistance ("Soft Particle Fade (m)", Range(0.02, 2.0)) = 0.22
        _ToneMapRollOff ("ACES Soft Clip (0=HDR, 1=LDR)", Range(0.0, 1.0)) = 0.0
        [HideInInspector] _SrcBlend ("Src Blend", Float) = 5.0
        [HideInInspector] _DstBlend ("Dst Blend", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+24"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "HangarJetFlameParticleForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _FlipbookGrid;
                half4  _CoreColor;
                half4  _MidColor;
                half4  _TipColor;
                float  _Mode;
                half   _Intensity;
                half   _Alpha;
                half   _FlickerStrength;
                float  _FlickerSpeed;
                float  _DepthFadeDistance;
                half   _ToneMapRollOff;
                float  _SrcBlend;
                float  _DstBlend;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float3 viewDirWS  : TEXCOORD3;
                float4 screenPos  : TEXCOORD4;
                float  eyeDepth   : TEXCOORD5;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float4 posCS = TransformWorldToHClip(posWS);
                OUT.positionWS = posWS;
                OUT.positionCS = posCS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.screenPos = ComputeScreenPos(posCS);
                OUT.eyeDepth = -TransformWorldToView(posWS).z;
                OUT.color = IN.color;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half CellEdgeGuard(float2 uv, float2 grid)
            {
                float2 g = max(float2(1.0, 1.0), grid);
                float2 cellUV = frac(uv * g);
                float2 boxDist = abs(cellUV * 2.0 - 1.0);
                return (half)((1.0 - smoothstep(0.76, 0.99, boxDist.x)) * (1.0 - smoothstep(0.76, 0.99, boxDist.y)));
            }

            half SampleSoftDepthFade(float4 screenPos, float eyeDepth)
            {
                half fade = 1.0h;
                if (max(_ScaledScreenParams.x, 1.0) > 8.0)
                {
                    float2 screenUV = clamp(screenPos.xy / max(0.0001, screenPos.w), 0.001, 0.999);
                    float rawDepth = SampleSceneDepth(screenUV);
                    if (rawDepth > 0.0 && rawDepth < 1.0)
                    {
                        float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                        fade = (half)saturate((sceneEye - eyeDepth) / max(0.02, _DepthFadeDistance));
                    }
                }
                return fade;
            }

            half3 ApplyAcesSoftClip(half3 hdrColor, half rollOff)
            {
                float3 x = max((float3)hdrColor, 0.0);
                float3 mapped = saturate((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14));
                return (half3)lerp(x, mapped, saturate((float)rollOff));
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float flickerWave = sin(dot(IN.positionWS, float3(7.31, 11.17, 5.73)) + _Time.y * _FlickerSpeed);
                half flicker = (half)(1.0 - _FlickerStrength * 0.5 + _FlickerStrength * 0.5 * flickerWave);

                if (_Mode < 0.5)
                {
                    // Mode 0: Chama organica 4x4 (vfx_forge_flame_lick_4x4) remapeada por temperatura blackbody/plasmica
                    half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                    half guard = CellEdgeGuard(IN.uv, _FlipbookGrid.xy);
                    half luma = dot(tex.rgb, half3(0.299h, 0.587h, 0.114h));
                    half shapeAlpha = tex.a * guard;
                    if (shapeAlpha <= 0.008h) discard;

                    half alpha = saturate(shapeAlpha * IN.color.a * _Alpha);
                    if (alpha <= 0.004h) discard;
                    alpha *= SampleSoftDepthFade(IN.screenPos, IN.eyeDepth);
                    if (alpha <= 0.004h) discard;

                    half heat = saturate(luma * 0.72h + shapeAlpha * 0.36h);
                    half3 ramp = lerp(_TipColor.rgb, _MidColor.rgb, smoothstep(0.10h, 0.62h, heat));
                    ramp = lerp(ramp, _CoreColor.rgb, smoothstep(0.60h, 0.96h, heat));

                    // Modula leve esfriamento ao longo da vida via IN.color.a
                    half lifeHot = saturate(IN.color.a * 1.15h);
                    half3 rgb = lerp(_TipColor.rgb * 0.85h, ramp, lifeHot) * (_Intensity * flicker);
                    rgb = ApplyAcesSoftClip(rgb * IN.color.rgb, _ToneMapRollOff);
                    return half4(rgb, alpha);
                }
                else if (_Mode < 1.5)
                {
                    // Mode 1: Fumaca / vapor termico 4x4 (RGBA com RGB claro e alpha real)
                    half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                    half guard = CellEdgeGuard(IN.uv, _FlipbookGrid.xy);
                    float2 g = max(float2(1.0, 1.0), _FlipbookGrid.xy);
                    float2 cellUV = frac(IN.uv * g) * 2.0 - 1.0;
                    half radialGuard = (half)(1.0 - smoothstep(0.68, 0.98, length(cellUV)));
                    half puff = tex.a * guard * radialGuard;
                    if (puff <= 0.008h) discard;

                    half alpha = saturate(puff * IN.color.a * _Alpha);
                    if (alpha <= 0.004h) discard;
                    alpha *= SampleSoftDepthFade(IN.screenPos, IN.eyeDepth);
                    if (alpha <= 0.004h) discard;

                    // Usa variacao sutil de brilho RGB da nuvem para volume 3D macio
                    half shade = saturate(dot(tex.rgb, half3(0.299h, 0.587h, 0.114h)) * 1.15h - 0.18h);
                    half3 rgb = lerp(_TipColor.rgb, _MidColor.rgb, shade) * (_Intensity * 0.85h);
                    // Leve incandescencia quente quando a fumaca recem deixou o bocal
                    rgb += _CoreColor.rgb * (saturate(IN.color.a * 1.6h - 0.7h) * shade * 0.24h);
                    return half4(rgb * IN.color.rgb, alpha);
                }
                else if (_Mode < 2.5)
                {
                    // Mode 2: Faiscas incandescentes / brasas alongadas (zero quadrados, 100% radial/afilado)
                    float2 p = IN.uv * 2.0 - 1.0;
                    float d = length(p);
                    if (d >= 1.0) discard;
                    half core = (half)exp(-d * d * 13.0);
                    half halo = (half)pow(max(saturate(1.0 - d), 0.0001), 2.6);
                    half edgeFade = (half)(1.0 - smoothstep(0.72, 0.98, d));
                    half alpha = saturate((halo * 0.72h + core * 0.90h) * edgeFade * IN.color.a * _Alpha);
                    if (alpha <= 0.004h) discard;
                    alpha *= SampleSoftDepthFade(IN.screenPos, IN.eyeDepth);
                    if (alpha <= 0.004h) discard;

                    half3 rgb = lerp(_MidColor.rgb, _CoreColor.rgb, saturate(core * 1.25h)) * (_Intensity * flicker);
                    rgb = ApplyAcesSoftClip(rgb * IN.color.rgb, _ToneMapRollOff);
                    return half4(rgb, alpha);
                }
                else
                {
                    // Mode 3: Feixe volumetrico suave da claraboia do Hangar (god-ray descendo sobre a nave)
                    float3 n = normalize(IN.normalWS);
                    float3 v = normalize(IN.viewDirWS);
                    half facing = pow(max(saturate((half)abs(dot(n, v))), 0.0001h), 1.85h);
                    float vCoord = saturate(IN.uv.y); // 0 = topo/claraboia, 1 = piso do pad
                    half topFade = smoothstep(0.0h, 0.14h, (half)vCoord);
                    half bottomFade = pow(max(saturate(1.0h - (half)vCoord), 0.0001h), 1.65h);
                    float uEdge = abs(IN.uv.x * 2.0 - 1.0);
                    half sideFade = (half)pow(max(1.0 - uEdge, 0.0), 1.9);
                    half shimmer = 0.90h + 0.10h * sin((half)(_Time.y * 0.45 + IN.uv.x * 9.0 + vCoord * 3.0));
                    half alpha = saturate(facing * sideFade * topFade * bottomFade * shimmer * _Alpha * IN.color.a);
                    if (alpha <= 0.002h) discard;
                    alpha *= SampleSoftDepthFade(IN.screenPos, IN.eyeDepth);
                    if (alpha <= 0.002h) discard;
                    half3 rgb = lerp(_TipColor.rgb, _CoreColor.rgb, (half)(1.0 - vCoord * 0.65)) * _Intensity;
                    return half4(rgb, alpha);
                }
            }
            ENDHLSL
        }
    }

    FallBack Off
}
