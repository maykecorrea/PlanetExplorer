Shader "PlanetDiscover/VFX/SkillMicroParticle"
{
    Properties
    {
        [HDR] _Color ("Primary HDR Color", Color) = (1.0, 1.0, 1.0, 1.0)
        _ShapeMode ("Particle Shape (0=Orb, 1=Spark, 2=Star, 3=Streak, 4=Wisp)", Float) = 0.0
        _EmissionPower ("Emission Power", Range(0.2, 4.0)) = 1.35
        _CoreBoost ("White-Hot Core Boost", Range(0.0, 2.5)) = 0.85
        _Softness ("Edge Softness", Range(0.5, 4.0)) = 2.0
        _TwinkleSpeed ("Twinkle Speed", Range(0.0, 12.0)) = 3.2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+18"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SkillMicroParticleForward"
            Blend SrcAlpha One
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                half4  color       : COLOR;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _ShapeMode;
                float _EmissionPower;
                float _CoreBoost;
                float _Softness;
                float _TwinkleSpeed;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.uv * 2.0 - 1.0; // [-1, 1]
                float r2 = dot(p, p);
                // Hard circular boundary guarantee: ZERO square quad corners ever possible!
                if (r2 >= 0.98) discard;
                float r = sqrt(r2);
                float edgeClamp = (1.0 - smoothstep(0.72, 0.98, r));

                float mask = 0.0;
                float core = 0.0;

                if (_ShapeMode < 0.5)
                {
                    // Mode 0: Soft Luminous Ember / Stardust Orb
                    float halo = pow(saturate(1.0 - r), max(1.0, _Softness));
                    core = exp(-r2 * 9.5);
                    mask = saturate(halo * 0.72 + core * 0.95) * edgeClamp;
                }
                else if (_ShapeMode < 1.5)
                {
                    // Mode 1: Razor Spark / Comet Needle (Stretch-optimized along V/Y)
                    // Sharp luminous head near y = +0.25, sleek tapered plasma tail toward y = -0.95
                    float tailT = saturate((p.y + 0.95) / 1.85);
                    float waistWidth = lerp(0.08, 0.34, pow(tailT, 0.65)) * (1.0 - smoothstep(0.55, 1.0, p.y));
                    float xDist = abs(p.x) / max(0.04, waistWidth);
                    float yEnv = smoothstep(-0.98, -0.35, p.y) * (1.0 - smoothstep(0.35, 0.98, p.y));
                    float needle = exp(-xDist * xDist * 2.2) * yEnv;
                    float headR2 = dot(p - float2(0.0, 0.22), p - float2(0.0, 0.22)) * 4.5;
                    core = exp(-headR2 * 2.6) * yEnv;
                    float softAura = exp(-xDist * xDist * 0.55) * yEnv * 0.38;
                    mask = saturate(needle * 0.92 + softAura + core * 0.65) * edgeClamp;
                }
                else if (_ShapeMode < 2.5)
                {
                    // Mode 2: 4-Point Diamond Starlight / Crystal Frost Flake
                    float ax = abs(p.x);
                    float ay = abs(p.y);
                    float spikeH = exp(-ay * 13.5) * saturate(1.0 - ax * 1.10);
                    float spikeV = exp(-ax * 13.5) * saturate(1.0 - ay * 1.10);
                    float diag = abs(ax - ay);
                    float spikeD = exp(-diag * 11.0) * saturate(1.0 - r * 1.35) * 0.45;
                    float star = saturate(spikeH + spikeV + spikeD);
                    core = exp(-r2 * 14.0);
                    float halo = pow(saturate(1.0 - r), 2.8) * 0.32;
                    mask = saturate(star * 0.85 + core + halo) * edgeClamp;
                }
                else if (_ShapeMode < 3.5)
                {
                    // Mode 3: Aerodynamic Rain / Wind / Gravity Streak
                    float xBand = exp(-p.x * p.x * 16.0);
                    float yTaper = smoothstep(-0.96, -0.15, p.y) * (1.0 - smoothstep(0.10, 0.96, p.y));
                    float sheath = exp(-p.x * p.x * 4.2) * yTaper * 0.32;
                    core = exp(-p.x * p.x * 36.0) * yTaper * smoothstep(-0.5, 0.45, p.y);
                    mask = saturate(xBand * yTaper * 0.88 + sheath + core * 0.45) * edgeClamp;
                }
                else
                {
                    // Mode 4: Soft Volumetric Organic Dust / Spore Wisp
                    float w1 = sin(p.x * 4.7 + _Time.y * 1.6) * cos(p.y * 4.3 - _Time.y * 1.3);
                    float w2 = cos((p.x + p.y) * 6.1 - _Time.y * 1.1);
                    float organic = 0.72 + 0.28 * (w1 * 0.6 + w2 * 0.4);
                    float puff = pow(saturate(1.0 - r), 1.85) * organic;
                    core = exp(-r2 * 4.5) * 0.42;
                    mask = saturate(puff * 0.78 + core) * edgeClamp;
                }

                float twinkle = _TwinkleSpeed > 0.01
                    ? (0.86 + 0.14 * sin(_Time.y * _TwinkleSpeed + (IN.color.r * 17.3 + IN.color.g * 23.1)))
                    : 1.0;

                half3 baseRgb = _Color.rgb * IN.color.rgb;
                half3 hotRgb = lerp(baseRgb, max(baseRgb, half3(1.0h, 0.98h, 0.94h)), (half)saturate(core * _CoreBoost));
                half3 finalRgb = hotRgb * (half)(_EmissionPower * twinkle);
                half finalAlpha = saturate((half)(mask * _Color.a * IN.color.a));

                if (finalAlpha < 0.004h) discard;
                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
