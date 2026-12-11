Shader "PlanetDiscover/VFX/CosmicCometPlume"
{
    Properties
    {
        _MainTex ("4:1 Comet Plasma Texture", 2D) = "white" {}
        _NoiseTex ("Cosmic Turbulence Noise", 2D) = "white" {}
        [HDR] _HeadColor ("Coma Bow-Shock HDR", Color) = (2.80, 3.60, 4.20, 1.0)
        [HDR] _TailColor ("Comet Plasma Tail HDR", Color) = (0.35, 1.85, 3.20, 1.0)
        _ScrollSpeed ("Plasma Flow Speed", Float) = 2.6
        _Intensity ("Plume Brightness HDR", Range(0.2, 5.0)) = 2.1
        _Alpha ("Global Alpha", Range(0.0, 1.5)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+22"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VFX_CosmicCometPlume"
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
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _NoiseTex_ST;
                half4 _HeadColor;
                half4 _TailColor;
                float _ScrollSpeed;
                half _Intensity;
                half _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float u = saturate(IN.uv.x); // 0 = blazing coma bow-shock ahead of rock, 1 = streaming tail fade
                float t = _Time.y;

                // Subtle wavy cosmic wind turbulence widening smoothly toward the tail
                float billow = (sin(t * 9.5 - u * 11.0) * 0.11 + cos(t * 15.0 - u * 18.0) * 0.06) * u;
                posOS.x *= (1.0 + billow);
                posOS.y *= (1.0 - billow * 0.75);

                OUT.positionHCS = TransformObjectToHClip(posOS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float u = saturate(IN.uv.x);
                float v = IN.uv.y;
                float t = _Time.y;

                // Dual-octave scrolling solar-wind ionization wisps
                float2 nUv1 = float2(u * 2.1 - t * _ScrollSpeed, v * 1.5 + t * 0.18);
                float2 nUv2 = float2(u * 3.8 - t * _ScrollSpeed * 1.45, v * 2.4 - t * 0.24);
                half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUv1).r;
                half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUv2).r;
                half turb = saturate(n1 * 0.62h + n2 * 0.54h);

                float2 flameUv = float2(
                    saturate(u + ((float)n1 - 0.5) * 0.09 * u),
                    saturate(v + ((float)n2 - 0.5) * 0.14 * (0.25 + u * 0.75)));
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, flameUv);

                // Smooth envelope so 3D crossed fins dissolve organically with zero rectangular edges
                half radialDist = (half)abs(v - 0.5) * 2.0h;
                half widthProfile = lerp(0.85h, 1.0h, (half)smoothstep(0.0, 0.25, u)) * (1.0h - (half)smoothstep(0.45, 1.0, u) * 0.55h);
                half edgeV = 1.0h - smoothstep(0.28h * widthProfile, 0.96h * widthProfile, radialDist);
                half edgeU = (half)(smoothstep(0.0, 0.07, u) * (1.0 - smoothstep(0.76, 1.0, u)));

                // Blazing bow-shock head arc right around the leading hemisphere (u ~ 0.05..0.24)
                half headGlow = (1.0h - (half)smoothstep(0.04, 0.30, u)) * (1.0h - smoothstep(0.0h, 0.78h, radialDist));
                half3 tint = lerp(_HeadColor.rgb, _TailColor.rgb, (half)smoothstep(0.08, 0.44, u));

                half lum = max(tex.r, max(tex.g, tex.b));
                half3 rgb = tint * (lum * (0.72h + 0.68h * turb) + headGlow * 0.90h) * _Intensity;
                half alpha = saturate((lum * tex.a * (0.74h + 0.48h * turb) + headGlow * 0.58h) * edgeV * edgeU * _Alpha * IN.color.a);
                return half4(rgb * IN.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
