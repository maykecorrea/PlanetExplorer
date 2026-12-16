Shader "PlanetDiscover/VFX/HangarForgeSmoke"
{
    Properties
    {
        _BaseMap ("Volumetric Smoke 4x4 Flipbook", 2D) = "white" {}
        _FlipbookGrid ("Flipbook Columns/Rows (x, y)", Vector) = (4, 4, 0, 0)
        _SmokeShadowColor ("Dense Soot Shadow Color", Color) = (0.09, 0.095, 0.11, 1.0)
        _SmokeLitColor ("Skylight Lit Smoke Color", Color) = (0.34, 0.37, 0.43, 1.0)
        [HDR] _UnderGlowColor ("Furnace Lava Under-Glow HDR", Color) = (2.25, 0.68, 0.14, 1.0)
        _ForgeCenterXZ ("Forge Center World XZ", Vector) = (8.94, -0.88, 0, 0)
        _PoolSurfaceY ("Pool Surface World Y", Float) = 1.02
        _GlowFadeHeight ("Under-Glow Height Falloff (m)", Float) = 3.6
        _GlowRadius ("Under-Glow Horizontal Radius (m)", Float) = 2.45
        _GlowStrength ("Under-Glow Intensity", Range(0.0, 2.0)) = 0.92
        _SoftParticleFade ("Depth Soft Particle Distance (m)", Range(0.05, 2.5)) = 0.72
        _Opacity ("Global Smoke Opacity", Range(0.0, 1.5)) = 0.88
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+20"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "HangarForgeSmokeForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _FlipbookGrid;
                half4  _SmokeShadowColor;
                half4  _SmokeLitColor;
                half4  _UnderGlowColor;
                float4 _ForgeCenterXZ;
                float  _PoolSurfaceY;
                float  _GlowFadeHeight;
                float  _GlowRadius;
                float  _GlowStrength;
                float  _SoftParticleFade;
                float  _Opacity;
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

                // Cell-local UV guard guarantees ZERO square quad borders even across 4x4 flipbook tiles
                float2 grid = max(float2(1.0, 1.0), _FlipbookGrid.xy);
                float2 cellUV = frac(IN.uv * grid);
                float2 centered = cellUV * 2.0 - 1.0;
                float radialGuard = 1.0 - smoothstep(0.76, 0.98, length(centered));

                // Sculptural volumetric smoke shading baked in tex.r
                half billow = saturate(tex.r);
                half3 smokeBase = lerp(_SmokeShadowColor.rgb, _SmokeLitColor.rgb, smoothstep(0.32h, 0.92h, billow));

                // Physically grounded furnace under-illumination:
                // Bright molten orange bounce near crucible & lower halves of smoke puffs, cooling to dark soot overhead
                float2 relXZ = IN.positionWS.xz - _ForgeCenterXZ.xy;
                float horizFalloff = exp(-dot(relXZ, relXZ) / max(0.25, _GlowRadius * _GlowRadius));
                float heightAbove = max(0.0, IN.positionWS.y - _PoolSurfaceY);
                float heightFalloff = exp(-heightAbove / max(0.4, _GlowFadeHeight));
                float undersideWeight = smoothstep(0.88, 0.08, cellUV.y); // bottom of puff catches direct furnace glow
                float glowFlicker = 0.90 + 0.10 * sin(_Time.y * 6.4 + IN.positionWS.y * 1.9);

                half underGlowFactor = saturate((half)(horizFalloff * heightFalloff * (0.42 + 0.72 * undersideWeight) * _GlowStrength * glowFlicker));
                // Thin edges of smoke scatter extra warm light (subsurface forward scatter)
                half edgeScatter = (1.0h - tex.a * 0.55h) * 0.65h + billow * 0.45h;
                half3 litSmoke = smokeBase * IN.color.rgb + _UnderGlowColor.rgb * underGlowFactor * edgeScatter;

                // Soft depth intersection fade (with safe guard if Depth Texture is disabled on low presets)
                half depthFade = 1.0h;
                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float rawDepth = SampleSceneDepth(screenUV);
                if (rawDepth > 0.00001 && rawDepth < 0.99999)
                {
                    float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                    depthFade = (half)saturate((sceneEye - IN.eyeDepth) / max(0.05, _SoftParticleFade));
                }

                // Soft near-camera fade so walking close to the forge never clips harsh smoke planes
                half camFade = (half)smoothstep(0.45, 1.35, IN.eyeDepth);

                half alpha = saturate(tex.a * (half)radialGuard * IN.color.a * (half)_Opacity * depthFade * camFade);
                if (alpha <= 0.003h) discard;
                return half4(litSmoke, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
