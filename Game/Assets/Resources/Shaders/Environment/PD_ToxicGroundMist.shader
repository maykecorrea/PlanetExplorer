Shader "PlanetDiscover/Environment/ToxicGroundMist"
{
    Properties
    {
        [HDR] _CoreColor ("Dense Mist Core (HDR)", Color) = (0.16, 0.84, 0.42, 0.62)
        [HDR] _EdgeColor ("Soft Wisp Edge (HDR)", Color) = (0.10, 0.56, 0.32, 0.24)
        _NoiseScale ("World Cloud Scale", Float) = 0.22
        _DriftSpeed ("Drift Velocity (XY, ZW)", Vector) = (0.08, 0.05, -0.06, 0.09)
        _WarpStrength ("Swirl Turbulence", Range(0.0, 0.8)) = 0.34
        _Density ("Layer Density", Range(0.0, 1.5)) = 0.72
        _FadeRadius ("Field Fade Radius (m)", Float) = 21.0
        _SoftDepth ("Soft Leg/Ground Depth Blend (m)", Range(0.05, 4.0)) = 0.65
        _GlobalFade ("Global Visibility Multiplier", Range(0.0, 1.0)) = 1.0
        _PhaseOffset ("Layer Phase Offset", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+18"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ToxicGroundMistForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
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
                float  _FadeRadius;
                float  _SoftDepth;
                float  _GlobalFade;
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
                float amp = 0.54;
                for (int i = 0; i < 3; i++)
                {
                    v += amp * ValueNoise(p);
                    p = p * 2.05 + float2(19.7, 11.3);
                    amp *= 0.48;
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
                if (_GlobalFade <= 0.001) discard;

                // Suave queda circular nas bordas do campo ao redor do herói (sem borda quadrada)
                float2 centered = IN.uv * 2.0 - 1.0;
                float radialDist = length(centered);
                if (radialDist >= 1.0) discard;
                float radialMask = smoothstep(1.0, 0.22, radialDist);
                radialMask *= radialMask;

                float t = _Time.y + _PhaseOffset;

                // Nuvem FBM em coordenadas de mundo (nunca desliza junto com o grid ao caminhar!)
                float2 worldUv = IN.posWS.xz * _NoiseScale + float2(_PhaseOffset * 0.41, _PhaseOffset * 0.27);
                float warpX = Fbm3(worldUv * 0.72 + _DriftSpeed.zw * t);
                float warpY = Fbm3(worldUv * 0.72 + float2(5.3, -4.1) - _DriftSpeed.xy * t * 0.75);
                float2 warped = worldUv + (float2(warpX, warpY) - 0.5) * (_WarpStrength * 2.4);

                float layerA = Fbm3(warped + _DriftSpeed.xy * t);
                float layerB = Fbm3(warped * 1.75 + _DriftSpeed.zw * t * 1.15 + float2(3.1, 7.9));
                float cloud = smoothstep(0.16, 0.84, layerA * 0.62 + layerB * 0.38);

                // Respiração orgânica suave da atmosfera tóxica
                float pulse = 0.91 + 0.09 * sin(t * 0.75 + IN.posWS.x * 0.12 + IN.posWS.z * 0.09);

                // Interseção suave na profundidade para pés, canelas e pedras cortarem a névoa sem quina dura
                float2 screenUv = IN.screenPos.xy / max(IN.screenPos.w, 1e-4);
                float rawDepth = SampleSceneDepth(screenUv);
                float softEdge = 1.0;
                if (rawDepth > 0.0001 && rawDepth < 0.9999)
                {
                    float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                    float fragEye = LinearEyeDepth(IN.positionCS.z, _ZBufferParams);
                    softEdge = saturate((sceneEye - fragEye + 0.14) / max(0.08, _SoftDepth));
                }

                float camDist = length(IN.posWS - _WorldSpaceCameraPos);
                float nearFade = saturate((camDist - 0.6) / 1.8);

                float mistStrength = saturate(radialMask * cloud * _Density * softEdge * nearFade * pulse * _GlobalFade) * IN.color.a;
                float coreMix = saturate(cloud * 1.35 * radialMask);
                half3 rgb = lerp(_EdgeColor.rgb, _CoreColor.rgb, coreMix) * IN.color.rgb;
                float alpha = saturate(mistStrength * lerp(_EdgeColor.a, _CoreColor.a, coreMix));

                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
