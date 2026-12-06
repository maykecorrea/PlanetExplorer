// Ícone de status sobre a cabeça: billboard 1 quad = fundo escuro + arte (máscara circular) + aro colorido do elemento
// + varredura radial de duração (parte já gasta escurece) + selo de stack (dígito 2..9) + pulso de urgência.
// ZTest Always: nunca fica escondido atrás do modelo do personagem. Normal alpha blend (legível sobre chão claro/escuro).
Shader "PlanetDiscover/VFX/StatusHeadIcon"
{
    Properties
    {
        _MainTex ("Icon", 2D) = "white" {}
        _DigitTex ("Stack digits atlas (10 cells)", 2D) = "black" {}
        _Rim ("Rim color", Color) = (1, 1, 1, 1)
        _Fill ("Elapsed fraction 0..1", Range(0, 1)) = 0
        _Stack ("Stack count", Float) = 0
        _Alpha ("Global alpha", Range(0, 1)) = 1
        _Pulse ("Urgency pulse 0..1", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+200"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "PD_StatusHeadIcon"
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            ZTest Always

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_DigitTex);
            SAMPLER(sampler_DigitTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Rim;
                float _Fill;
                float _Stack;
                float _Alpha;
                float _Pulse;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.uv - 0.5;
                float r = length(p) * 2.0;           // 0 centro .. 1 borda do quad
                float aa = 0.03;

                // varredura: ângulo horário a partir do topo (0..1); lado já gasto = t < _Fill
                float ang = atan2(p.x, p.y);
                float t = frac(ang / 6.2831853 + 1.0);
                float elapsed = step(t, _Fill) * step(0.0001, _Fill);

                // disco principal e brilho externo
                float coreA = 1.0 - smoothstep(0.93 - aa, 0.93, r);
                float glowA = (1.0 - smoothstep(0.93, 1.0, r)) * 0.50 * (1.0 - coreA);

                // arte (máscara circular r < 0.75)
                float2 iuv = p / 0.75 + 0.5;
                float4 ic = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, iuv);
                float inIcon = 1.0 - smoothstep(0.75 - aa, 0.75, r);
                float iconA = ic.a * inIcon;

                float3 col = float3(0.025, 0.030, 0.050);
                float3 iconRgb = ic.rgb * lerp(1.0, 0.36, elapsed);
                col = lerp(col, iconRgb, iconA);
                col *= lerp(1.0, 0.80, smoothstep(0.55, 0.78, r)); // vinheta interna

                // aro do elemento
                float ringIn = 0.77;
                float ringOut = 0.93;
                float ring = smoothstep(ringIn - aa, ringIn, r) * (1.0 - smoothstep(ringOut - aa, ringOut, r));
                float ringBright = lerp(1.0, 0.30, elapsed) * (1.0 + _Pulse * 0.65);
                float innerLine = 1.0 - smoothstep(0.0, 0.035, abs(r - (ringIn + 0.02)));
                float3 ringCol = _Rim.rgb * (1.10 * ringBright) + 0.06 * ringBright + innerLine * 0.18;
                col = lerp(col, ringCol, ring);

                float alpha = coreA * lerp(0.94, 1.0, ring) + glowA;
                float3 rgb = lerp(_Rim.rgb * 1.2, col, saturate(coreA * 4.0));

                // selo de stack (canto inferior direito)
                if (_Stack > 1.5)
                {
                    float2 bp = p - float2(0.29, -0.29);
                    float br = length(bp);
                    float badge = 1.0 - smoothstep(0.165 - 0.015, 0.165, br);
                    float badgeRing = smoothstep(0.125, 0.150, br) * badge;
                    float d = min(floor(_Stack + 0.5), 9.0);
                    float2 duv = bp / 0.24 + 0.5;
                    float inCell = step(0.0, duv.x) * step(duv.x, 1.0) * step(0.0, duv.y) * step(duv.y, 1.0);
                    float2 auv = float2((d + clamp(duv.x, 0.0, 1.0)) / 10.0, clamp(duv.y, 0.0, 1.0));
                    float dg = SAMPLE_TEXTURE2D(_DigitTex, sampler_DigitTex, auv).r * inCell;
                    float3 badgeCol = lerp(float3(0.02, 0.02, 0.04), _Rim.rgb, badgeRing);
                    badgeCol = lerp(badgeCol, float3(1.0, 1.0, 1.0), saturate(dg));
                    rgb = lerp(rgb, badgeCol, badge);
                    alpha = max(alpha, badge);
                }

                return half4((half3)rgb, (half)saturate(alpha * _Alpha));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
