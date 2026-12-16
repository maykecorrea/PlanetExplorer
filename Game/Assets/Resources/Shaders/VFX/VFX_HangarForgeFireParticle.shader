Shader "PlanetDiscover/VFX/HangarForgeFireParticle"
{
    Properties
    {
        _BaseMap ("Fire / Droplet / Spark Sprite", 2D) = "white" {}
        _FlipbookGrid ("Sprite Sheet Columns/Rows (x, y)", Vector) = (1, 1, 0, 0)
        [HDR] _TintColor ("HDR Emission Tint", Color) = (1.85, 1.15, 0.55, 1.0)
        _Intensity ("Global HDR Intensity", Range(0.2, 6.0)) = 2.1
        _CoreBoost ("White-Hot Core Boost", Range(0.0, 3.0)) = 1.15
        _FlickerStrength ("Organic Spark Flicker", Range(0.0, 0.8)) = 0.22
        _FlickerSpeed ("Flicker Speed", Float) = 16.0
        _EdgeGuardStrength ("Radial Edge Guard", Range(0.0, 1.0)) = 1.0
        _SoftParticleFade ("Depth Soft Fade (m)", Range(0.02, 1.5)) = 0.28
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+30"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "HangarForgeFireParticleForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _FlipbookGrid;
                half4  _TintColor;
                float  _Intensity;
                float  _CoreBoost;
                float  _FlickerStrength;
                float  _FlickerSpeed;
                float  _EdgeGuardStrength;
                float  _SoftParticleFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float4 screenPos  : TEXCOORD2;
                float  eyeDepth   : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.screenPos = ComputeScreenPos(OUT.positionCS);
                OUT.eyeDepth = -TransformWorldToView(posWS).z;
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);

                // Cell-local border fade ensures ZERO harsh square edges on single sprites, 2x2 or 4x4 sheets
                float2 grid = max(float2(1.0, 1.0), _FlipbookGrid.xy);
                float2 cellUV = frac(IN.uv * grid);
                float2 boxDist = abs(cellUV * 2.0 - 1.0);
                float edgeMask = (1.0 - smoothstep(0.82, 0.99, boxDist.x)) * (1.0 - smoothstep(0.82, 0.99, boxDist.y));
                float guard = lerp(1.0, edgeMask, saturate(_EdgeGuardStrength));

                // Organic scintillation per particle position
                float phase = dot(floor(IN.positionWS * 3.5), float3(12.9898, 78.233, 37.719));
                float flicker = 1.0 - _FlickerStrength * 0.5 + _FlickerStrength * 0.5 * sin(_Time.y * _FlickerSpeed + phase);

                // Boost white-hot cores smoothly into HDR bloom while keeping outer rims richly orange/red
                half luma = dot(tex.rgb, half3(0.299h, 0.587h, 0.114h));
                half coreMask = smoothstep(0.58h, 0.96h, luma * tex.a);
                half3 hdrColor = tex.rgb * IN.color.rgb * _TintColor.rgb * (half)(_Intensity * flicker);
                hdrColor += half3(1.0h, 0.88h, 0.62h) * (coreMask * (half)(_CoreBoost * flicker));

                // Soft depth intersection fade where flames/splashes meet crucible iron
                half depthFade = 1.0h;
                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float rawDepth = SampleSceneDepth(screenUV);
                if (rawDepth > 0.00001 && rawDepth < 0.99999)
                {
                    float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                    depthFade = (half)saturate((sceneEye - IN.eyeDepth) / max(0.02, _SoftParticleFade));
                }

                half alpha = saturate(tex.a * (half)guard * IN.color.a * _TintColor.a * depthFade);
                if (alpha <= 0.003h) discard;
                return half4(hdrColor, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
