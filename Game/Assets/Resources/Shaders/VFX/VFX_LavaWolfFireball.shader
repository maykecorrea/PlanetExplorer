Shader "PlanetDiscover/VFX/LavaWolfFireball"
{
    // Bola de Fogo Volumétrica AAA para o Lobo de Magma (URP HDR · 100% procedural em Resources/ -> entra no build).
    // - Vertex shader com deslocamento turbulento 3D + alongamento de cometa na cauda (-Z) para nunca parecer esfera chapada.
    // - Fragment shader com FBM 3D animado + rampa térmica de corpo negro (branco-ouro incandescente -> laranja -> carmesim)
    //   + borda erodida por línguas de fogo (Fresnel flamejante) + suporte a núcleo e coroa aditiva via _LayerMode / _Additive.
    Properties
    {
        [HDR] _CoreColor ("Incandescent Core HDR", Color) = (3.8, 3.1, 1.55, 1.0)
        [HDR] _MidColor ("Blazing Flame HDR", Color) = (2.6, 0.78, 0.10, 1.0)
        [HDR] _EdgeColor ("Volcanic Rim HDR", Color) = (1.35, 0.14, 0.02, 1.0)
        _CrustColor ("Dark Magma Vein", Color) = (0.14, 0.02, 0.01, 1.0)
        _Intensity ("Emission Intensity", Float) = 1.25
        _NoiseScale ("Plasma Noise Scale", Float) = 3.2
        _FlowSpeed ("Backward Flame Flow Speed", Float) = 6.5
        _DisplaceAmp ("Vertex Displacement Amp", Range(0.0, 0.45)) = 0.14
        _TailStretch ("Comet Tail Stretch (-Z)", Range(0.0, 2.5)) = 0.65
        _LayerMode ("Layer Mode (0 = Core, 1 = Corona)", Float) = 0.0
        _Additive ("Additive Blend Weight", Range(0.0, 1.0)) = 0.25
        _Alpha ("Global Alpha", Range(0.0, 1.0)) = 1.0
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
            Name "LavaWolfFireball"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 posOS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
                half4 color : COLOR;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _MidColor;
                half4 _EdgeColor;
                half4 _CrustColor;
                float _Intensity;
                float _NoiseScale;
                float _FlowSpeed;
                float _DisplaceAmp;
                float _TailStretch;
                float _LayerMode;
                float _Additive;
                float _Alpha;
            CBUFFER_END

            float hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float vnoise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = hash13(i);
                float n100 = hash13(i + float3(1, 0, 0));
                float n010 = hash13(i + float3(0, 1, 0));
                float n110 = hash13(i + float3(1, 1, 0));
                float n001 = hash13(i + float3(0, 0, 1));
                float n101 = hash13(i + float3(1, 0, 1));
                float n011 = hash13(i + float3(0, 1, 1));
                float n111 = hash13(i + float3(1, 1, 1));
                return lerp(
                    lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                    lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y),
                    f.z);
            }

            float fbm(float3 p)
            {
                float a = 0.5;
                float s = 0.0;
                for (int k = 0; k < 3; k++)
                {
                    s += a * vnoise(p);
                    p = p * 2.07 + float3(2.3, 7.1, 4.9);
                    a *= 0.5;
                }
                return s / 0.875;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float t = _Time.y;
                float3 p = IN.positionOS.xyz;
                float3 n = normalize(IN.normalOS);

                // Estica organicamente a metade traseira (-Z) em formato de cabeça de cometa flamejante
                float backMask = saturate(-p.z * 2.0);
                p.z -= backMask * backMask * _TailStretch * 0.5;
                // Afila suavemente a ponta traseira
                float pinch = 1.0 - backMask * backMask * 0.36;
                p.xy *= pinch;

                // Deslocamento turbulento 3D fluindo da frente (+Z) para trás (-Z)
                float w1 = sin(p.x * 9.5 + t * 13.0) * cos(p.y * 9.5 - t * 11.0);
                float w2 = sin((p.z * 8.0 + t * _FlowSpeed * 1.4) + p.x * 5.0);
                float disp = (w1 * 0.55 + w2 * 0.45) * _DisplaceAmp * (0.45 + 0.85 * backMask);
                p += n * disp;

                float3 posWS = TransformObjectToWorld(p);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.posOS = p;
                OUT.normalWS = TransformObjectToWorldNormal(n);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y;
                float3 nWS = normalize(IN.normalWS);
                float3 vWS = normalize(IN.viewDirWS);
                float ndotv = saturate(abs(dot(nWS, vWS)));
                float fresnel = pow(1.0 - ndotv, 1.85);

                // Fluxo duplo de plasma de fogo escorrendo da frente (+Z) para a cauda (-Z)
                float3 sampleA = IN.posOS * _NoiseScale + float3(0.0, -t * 1.4, t * _FlowSpeed);
                float3 sampleB = IN.posOS * (_NoiseScale * 1.85) + float3(t * 1.1, t * 0.9, t * (_FlowSpeed * 1.45));
                float nA = fbm(sampleA);
                float nB = fbm(sampleB);
                float plasma = saturate(nA * 0.62 + nB * 0.52);

                // Parte dianteira (+Z) mais quente por compressão aerodinâmica; cauda (-Z) mais alaranjada/erodida
                float noseHeat = saturate(IN.posOS.z * 1.3 + 0.55);
                float tailFade = saturate(1.0 - saturate(-IN.posOS.z - 0.15) * 0.72);

                half3 rgb;
                float alpha;

                if (_LayerMode < 0.5)
                {
                    // NÚCLEO DE MAGMA INCANDESCENTE: miolo branco-ouro com veios turbulentos de lava e borda flamejante
                    float heat = saturate(ndotv * 0.62 + plasma * 0.55 + noseHeat * 0.20 - fresnel * 0.25);
                    half3 c0 = lerp(_CrustColor.rgb, _EdgeColor.rgb, smoothstep(0.10, 0.38, heat));
                    half3 c1 = lerp(c0, _MidColor.rgb, smoothstep(0.32, 0.68, heat));
                    rgb = lerp(c1, _CoreColor.rgb, smoothstep(0.64, 0.95, heat));

                    // Borda organicamente erodida por línguas de fogo (nunca círculo recortado!)
                    float edgeErode = smoothstep(0.04, 0.42, ndotv + (plasma - 0.45) * 0.42);
                    alpha = saturate(edgeErode * tailFade * _Alpha * IN.color.a);
                }
                else
                {
                    // COROA / MANTO DE CHAMAS EXTERNO: línguas aditivas translúcidas envolvendo o núcleo
                    float flameLicks = smoothstep(0.30, 0.86, plasma + fresnel * 0.28);
                    float rimMask = pow(saturate(ndotv), 0.55) * (0.45 + 0.75 * fresnel);
                    float mask = flameLicks * rimMask * tailFade;
                    rgb = lerp(_EdgeColor.rgb, _MidColor.rgb, smoothstep(0.25, 0.72, plasma));
                    rgb = lerp(rgb, _CoreColor.rgb, smoothstep(0.75, 0.98, plasma * noseHeat));
                    alpha = saturate(mask * 0.92 * _Alpha * IN.color.a);
                }

                float3 finalRgb = rgb * _Intensity * IN.color.rgb * alpha;
                return half4(finalRgb, alpha * (1.0 - _Additive));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
