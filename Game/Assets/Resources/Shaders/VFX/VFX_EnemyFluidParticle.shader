Shader "PlanetDiscover/VFX/EnemyFluidParticle"
{
    Properties
    {
        _MainTex ("Particle Sprite", 2D) = "white" {}
        _TintColor ("Tint Color", Color) = (1.0, 1.0, 1.0, 1.0)
        _Mode ("Render Mode (0=LiquidGloss, 1=SoftMist, 2=AdditiveSpark)", Float) = 0.0
        _GlossStrength ("Wet Liquid Specular Strength", Range(0.0, 2.5)) = 1.15
        _EmissionBoost ("HDR Emission / Spark Boost", Range(0.0, 4.0)) = 0.0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5.0
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+18"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "EnemyFluidParticleForward"
            Blend [_SrcBlend] [_DstBlend]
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

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4  _TintColor;
                half   _Mode;
                half   _GlossStrength;
                half   _EmissionBoost;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = posInputs.positionCS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                half4 vc = IN.color * _TintColor;

                // Trava matemática anti-borda: é fisicamente impossível aparecer aresta quadrada do quad!
                float borderDist = min(min(IN.uv.x, 1.0 - IN.uv.x), min(IN.uv.y, 1.0 - IN.uv.y));
                half borderGuard = smoothstep(0.008, 0.055, borderDist);

                half lum = max(tex.r, max(tex.g, tex.b));

                // MODO 2: Faíscas elétricas & arcos aditivos HDR (Robôs / Impactos)
                if (_Mode > 1.5h)
                {
                    half sparkAlpha = saturate(tex.a * borderGuard * vc.a);
                    clip(sparkAlpha - 0.004h);
                    half l = saturate(lum);
                    half core = l * l;
                    half3 sparkRgb = vc.rgb * (1.0h + _EmissionBoost) + half3(core, core, core) * (0.65h + _EmissionBoost * 0.45h);
                    return half4(sparkRgb, sparkAlpha);
                }

                // MODO 1: Névoa aerossol orgânica pressurizada (suave, jamais escurece p/ bloco preto!)
                if (_Mode > 0.5h)
                {
                    float2 centered = IN.uv * 2.0 - 1.0;
                    float rad = length(centered);
                    half radialFade = smoothstep(0.96, 0.25, rad);
                    half mistAlpha = saturate(tex.a * radialFade * borderGuard * vc.a);
                    clip(mistAlpha - 0.004h);
                    half3 mistRgb = vc.rgb * (0.85h + 0.35h * lum + _EmissionBoost * 0.35h);
                    return half4(mistRgb, mistAlpha);
                }

                // MODO 0: Gota / Splash de líquido viscoso brilhante (Sangue Arterial, Óleo Azul ou Ícor Verde HDR)
                half liqAlpha = saturate(tex.a * borderGuard * vc.a);
                clip(liqAlpha - 0.008h);

                // Corpo mais denso/escuro no centro da gota + reflexo especular molhado nítido apenas no brilho máximo
                half shade = lerp(0.50h, 1.08h, saturate(lum));
                half s = saturate((lum - 0.85h) / 0.15h);
                half specMask = (s * s * s) * _GlossStrength;
                half3 wetHighlight = lerp(vc.rgb * 1.55h, half3(1.0h, 0.94h, 0.93h), 0.65h) * (specMask * 0.72h);
                half3 emissive = vc.rgb * (_EmissionBoost * (0.45h + 0.55h * lum));
                half3 finalRgb = vc.rgb * shade + wetHighlight + emissive;
                return half4(finalRgb, liqAlpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
