Shader "PlanetDiscover/VFX/BlackHoleAccretionDisk"
{
    Properties
    {
        _DiskTex ("Accretion Spiral Texture", 2D) = "white" {}
        [HDR] _InnerHotColor ("Inner ISCO Plasma HDR", Color) = (4.20, 3.30, 2.10, 1.0)
        [HDR] _MidPlasmaColor ("Mid Accretion Amber HDR", Color) = (2.60, 0.92, 0.20, 1.0)
        [HDR] _OuterHaloColor ("Outer Cosmic Violet HDR", Color) = (1.10, 0.34, 2.25, 1.0)
        _SpinSpeed ("Keplerian Spin Speed", Float) = 0.78
        _InnerRadius ("Inner UV Cutout (0..0.5)", Range(0.05, 0.45)) = 0.21
        _OuterFade ("Outer Edge Feather", Range(0.55, 0.99)) = 0.96
        _DopplerStrength ("Relativistic Doppler Asymmetry", Range(0.0, 0.85)) = 0.38
        _Intensity ("HDR Brightness", Range(0.1, 4.0)) = 1.45
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+25"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "BlackHoleAccretionForward"
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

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

            TEXTURE2D(_DiskTex);
            SAMPLER(sampler_DiskTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _DiskTex_ST;
                half4 _InnerHotColor;
                half4 _MidPlasmaColor;
                half4 _OuterHaloColor;
                float _SpinSpeed;
                float _InnerRadius;
                float _OuterFade;
                float _DopplerStrength;
                float _Intensity;
            CBUFFER_END

            float2 RotateAroundCenter(float2 p, float angle)
            {
                float s = sin(angle);
                float c = cos(angle);
                return float2(p.x * c - p.y * s, p.x * s + p.y * c);
            }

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
                float2 p = (IN.uv - 0.5) * 2.0;
                float r = length(p);
                if (r > 1.0) discard;

                // Smooth cutout around the Event Horizon shadow + soft feather at outer boundary
                float innerMask = smoothstep(_InnerRadius * 2.0 - 0.05, _InnerRadius * 2.0 + 0.08, r);
                float outerMask = 1.0 - smoothstep(_OuterFade * 0.72, _OuterFade, r);
                float radialEnvelope = innerMask * outerMask;
                if (radialEnvelope <= 0.001) discard;

                float t = _Time.y * _SpinSpeed;

                // Differential Keplerian orbital spin: inner plasma orbits significantly faster than outer plasma
                float keplerTwist = 1.85 / max(0.28, r);
                float2 uvA = RotateAroundCenter(p, t * 1.15 + keplerTwist * 0.25) * 0.5 + 0.5;
                float2 uvB = RotateAroundCenter(p, t * 0.62 - keplerTwist * 0.14 + 1.57) * 0.5 + 0.5;

                half4 texA = SAMPLE_TEXTURE2D(_DiskTex, sampler_DiskTex, uvA);
                half4 texB = SAMPLE_TEXTURE2D(_DiskTex, sampler_DiskTex, uvB);

                // Spiral harmonic filament boost for sharp cinematic plasma detail
                float ang = atan2(p.y, p.x);
                float spiral1 = 0.55 + 0.45 * sin(ang * 4.0 - r * 16.0 - t * 3.4);
                float spiral2 = 0.60 + 0.40 * sin(ang * 7.0 - r * 24.0 + t * 2.1);
                float filaments = saturate(0.55 + 0.45 * spiral1 * spiral2);

                // Temperature gradient: white-hot ISCO edge -> incandescent amber -> cosmic violet outer wisps
                float normR = saturate((r - _InnerRadius * 2.0) / max(0.05, _OuterFade - _InnerRadius * 2.0));
                half3 tempCol = lerp(_InnerHotColor.rgb, _MidPlasmaColor.rgb, smoothstep(0.0, 0.42, normR));
                tempCol = lerp(tempCol, _OuterHaloColor.rgb, smoothstep(0.45, 0.95, normR));

                // Intense incandescent photon ring right along the inner ISCO lip
                float photonLip = exp(-pow((normR - 0.04) / 0.09, 2.0));

                // Relativistic Doppler beaming: approaching side burns hotter & brighter
                float doppler = 1.0 + _DopplerStrength * (p.x / max(0.22, r));

                half3 sampleMix = texA.rgb * 0.78h + texB.rgb * 0.48h;
                half lum = max(sampleMix.r, max(sampleMix.g, sampleMix.b));
                half3 hdr = (sampleMix * tempCol * (half)(0.72 + 0.62 * filaments)
                          + _InnerHotColor.rgb * (half)(photonLip * (0.65 + 0.55 * lum)))
                          * (half)(radialEnvelope * doppler * _Intensity);

                hdr *= IN.color.rgb * IN.color.a;
                return half4(hdr, 1.0h);
            }
            ENDHLSL
        }
    }
}
