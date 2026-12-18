Shader "PlanetDiscover/VFX/SkillEnergyRibbon"
{
    Properties
    {
        _MainTex ("Ribbon / Slash Mask", 2D) = "white" {}
        _NoiseTex ("Flow Erosion Noise", 2D) = "white" {}
        [HDR] _Color ("Primary Energy Color", Color) = (0.35, 0.88, 1.0, 1.0)
        [HDR] _RimColor ("Secondary Accent / Rim Color", Color) = (0.95, 0.72, 0.28, 1.0)
        [HDR] _CoreColor ("Hot Core HDR Color", Color) = (2.4, 2.5, 2.8, 1.0)
        _EmissionPower ("Emission Power", Range(0.2, 4.0)) = 1.85
        _Alpha ("Global Alpha", Range(0.0, 1.0)) = 0.68
        _MaxOpacity ("Hard Max Opacity Ceiling", Range(0.1, 0.85)) = 0.72
        _AdditiveMix ("Dual Blend Additive Mix (0=Alpha, 1=Additive)", Range(0.0, 1.0)) = 0.58
        _Dissolve ("Dissolve Progress", Range(0.0, 1.0)) = 0.0
        _EdgeSoftness ("Dissolve Edge Softness", Range(0.02, 0.45)) = 0.14
        _FresnelPower ("Fresnel Rim Sharpness", Range(0.5, 6.0)) = 2.8
        _FresnelFade ("Fresnel Rim Weight", Range(0.0, 1.0)) = 0.42
        _ScrollSpeed ("UV Scroll (MainXY, NoiseZW)", Vector) = (0.55, 0.0, -0.35, 0.42)
        _Tiling ("UV Tiling (MainXY, NoiseZW)", Vector) = (1.0, 1.0, 2.2, 2.2)
        _VerticalFade ("Feather (BotV, TopV, EdgeU, Mode)", Vector) = (0.22, 0.28, 0.14, 0.0)
        _WaveAmp ("Organic Wave Amplitude", Range(0.0, 0.12)) = 0.018
        _WaveFreq ("Organic Wave Frequency", Range(0.5, 12.0)) = 3.5
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VFX_SkillEnergyRibbon"
            // Premultiplied dual-blend: rgb já multiplicado por alpha; canal A interpola entre AlphaBlend (0) e Additive (1).
            // Lê com nitidez AAA em desertos claros E cavernas escuras sem estourar em branco/magenta sólido!
            Blend One OneMinusSrcAlpha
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
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                float2 uvRaw : TEXCOORD2;
                float2 uvMain : TEXCOORD3;
                float2 uvNoise : TEXCOORD4;
                half4 color : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _NoiseTex_ST;
                half4 _Color;
                half4 _RimColor;
                half4 _CoreColor;
                half _EmissionPower;
                half _Alpha;
                half _MaxOpacity;
                half _AdditiveMix;
                half _Dissolve;
                half _EdgeSoftness;
                half _FresnelPower;
                half _FresnelFade;
                float4 _ScrollSpeed;
                float4 _Tiling;
                float4 _VerticalFade;
                half _WaveAmp;
                half _WaveFreq;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float t = _Time.y;
                float3 posOS = IN.positionOS.xyz;

                // Oscilação sutil de fita energética sem inflar bounding box
                float wave = sin(IN.uv.x * _WaveFreq * 6.2831853 + t * 4.2 + IN.uv.y * 3.14159) * _WaveAmp;
                posOS += IN.normalOS * wave;

                float3 posWS = TransformObjectToWorld(posOS);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.uvRaw = IN.uv;
                OUT.uvMain = IN.uv * _Tiling.xy + _ScrollSpeed.xy * t;
                OUT.uvNoise = IN.uv * _Tiling.zw + _ScrollSpeed.zw * t;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                half ndv = abs(dot(n, v));
                half fresnel = pow(saturate(1.0h - ndv), _FresnelPower);

                // Suavização obrigatória de topo/base/laterais: elimina qualquer borda poligonal seca de cone!
                half botFade = smoothstep(0.0h, max(0.01h, (half)_VerticalFade.x), (half)IN.uvRaw.y);
                half topFade = smoothstep(0.0h, max(0.01h, (half)_VerticalFade.y), 1.0h - (half)IN.uvRaw.y);
                half uEdge = max(0.01h, (half)_VerticalFade.z);
                half sideFade = smoothstep(0.0h, uEdge, (half)IN.uvRaw.x) * smoothstep(0.0h, uEdge, 1.0h - (half)IN.uvRaw.x);
                half borderFeather = botFade * topFade * lerp(1.0h, sideFade, step(0.5h, (half)_VerticalFade.w));

                half mainMask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uvMain).r;
                half noiseA = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uvNoise).r;
                half noiseB = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uvNoise * 1.45 + float2(0.31, -0.27)).r;
                half flow = saturate(noiseA * 0.62h + noiseB * 0.52h);

                // Erosão orgânica de bordas (estilo PoE2/FF16)
                half threshold = _Dissolve * (1.0h + _EdgeSoftness);
                half erosion = smoothstep(threshold - _EdgeSoftness, threshold + _EdgeSoftness, mainMask * (0.42h + 0.58h * flow));

                // Combina fita principal com fresnel suave nas bordas de contorno
                half shapeMask = saturate(mainMask * erosion * borderFeather);
                half rimBoost = lerp(1.0h, 0.45h + 0.85h * fresnel, _FresnelFade);
                half coreMask = smoothstep(0.58h, 0.94h, shapeMask * (0.65h + 0.45h * flow));

                half3 gradCol = lerp(_Color.rgb, _RimColor.rgb, saturate(IN.uvRaw.y * 0.7h + flow * 0.45h));
                half3 litCol = lerp(gradCol, _CoreColor.rgb, coreMask * 0.65h) * _EmissionPower * IN.color.rgb;

                half finalAlpha = min(_MaxOpacity, saturate(shapeMask * rimBoost * _Color.a * _Alpha * IN.color.a));
                half3 premulRgb = litCol * finalAlpha;
                half outAlpha = finalAlpha * (1.0h - _AdditiveMix);
                return half4(premulRgb, outAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
