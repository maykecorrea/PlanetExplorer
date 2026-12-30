Shader "PlanetDiscover/Environment/CavernVolumetricMist"
{
    Properties
    {
        [HDR] _CoreColor ("Dense Mist / Glow Core (HDR)", Color) = (0.24, 0.88, 0.56, 0.42)
        [HDR] _EdgeColor ("Outer Wisp Mist Color (HDR)", Color) = (0.14, 0.34, 0.48, 0.16)
        _NoiseScale ("Mist Cloud Scale", Float) = 2.4
        _DriftSpeed ("Drift Velocity (XY, ZW)", Vector) = (0.045, 0.025, -0.032, 0.040)
        _WarpStrength ("Swirl Turbulence", Range(0.0, 0.65)) = 0.24
        _Density ("Density / Opacity", Range(0.0, 2.5)) = 0.72
        _RadialPower ("Radial Feather Power", Range(0.6, 5.0)) = 2.1
        _SoftDepth ("Depth Soft Blend (m)", Range(0.1, 8.0)) = 1.8
        _NearFade ("Near Camera Fade (m)", Range(0.5, 16.0)) = 4.0
        _FarFade ("Far Distance Fade (m)", Range(30.0, 2400.0)) = 210.0
        _PhaseOffset ("Animation Seed", Float) = 0.0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+15"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "CavernMistForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4  _CoreColor;
                half4  _EdgeColor;
                float  _NoiseScale;
                float4 _DriftSpeed;
                float  _WarpStrength;
                float  _Density;
                float  _RadialPower;
                float  _SoftDepth;
                float  _NearFade;
                float  _FarFade;
                float  _PhaseOffset;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS      : TEXCOORD0;
                float2 uv         : TEXCOORD1;
                float4 screenPos  : TEXCOORD2;
                half4  color      : COLOR;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 41.23);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm3(float2 p)
            {
                float v = 0.0;
                float amp = 0.52;
                for (int i = 0; i < 3; i++)
                {
                    v += amp * ValueNoise(p);
                    p = p * 2.08 + float2(17.3, 9.1);
                    amp *= 0.5;
                }
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.posWS);
                OUT.uv = IN.uv;
                OUT.screenPos = ComputeScreenPos(OUT.positionCS);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y + _PhaseOffset;
                float2 centered = IN.uv * 2.0 - 1.0;
                float r2 = dot(centered, centered);
                if (r2 >= 1.0) discard;

                float radial = pow(saturate(1.0 - sqrt(r2)), _RadialPower);

                // World-aligned swirling dual-octave FBM mist (works on horizontal cavern blankets AND vertical 2.5D Abyss veils)
                float2 baseUv = (IN.posWS.xz + float2(IN.posWS.y * 0.35, IN.posWS.y * 0.65)) * (_NoiseScale * 0.065) + float2(_PhaseOffset * 0.37, _PhaseOffset * 0.21);
                float warpX = Fbm3(baseUv * 0.85 + _DriftSpeed.zw * t);
                float warpY = Fbm3(baseUv * 0.85 + float2(4.2, -3.1) - _DriftSpeed.xy * t * 0.7);
                float2 warpedUv = baseUv + (float2(warpX, warpY) - 0.5) * (_WarpStrength * 2.2);

                float cloudA = Fbm3(warpedUv + _DriftSpeed.xy * t);
                float cloudB = Fbm3(warpedUv * 1.65 + _DriftSpeed.zw * t * 1.2 + float2(2.7, 6.4));
                float mist = smoothstep(0.18, 0.86, cloudA * 0.62 + cloudB * 0.38);

                float breath = 0.90 + 0.10 * sin(t * 0.65 + _PhaseOffset);

                // Soft intersection against scene depth so mist melts gently into rocks and pools
                float2 screenUv = IN.screenPos.xy / max(IN.screenPos.w, 1e-4);
                float rawDepth = SampleSceneDepth(screenUv);
                float softEdge = 1.0;
                if (rawDepth > 0.0001 && rawDepth < 0.9999)
                {
                    float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                    float fragEye = LinearEyeDepth(IN.positionCS.z, _ZBufferParams);
                    softEdge = saturate((sceneEye - fragEye + 0.35) / max(0.2, _SoftDepth));
                }

                float camDist = length(IN.posWS - _WorldSpaceCameraPos);
                float distFade = saturate((camDist - 0.5) / max(0.5, _NearFade)) * (1.0 - saturate(camDist / max(10.0, _FarFade)));

                float alpha = saturate(radial * mist * _Density * softEdge * distFade * breath) * IN.color.a;
                float coreMix = saturate(radial * mist * 1.35);
                half3 rgb = lerp(_EdgeColor.rgb, _CoreColor.rgb, coreMix) * IN.color.rgb;
                float colAlpha = lerp(_EdgeColor.a, _CoreColor.a, coreMix);

                return half4(rgb, saturate(alpha * colAlpha));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
