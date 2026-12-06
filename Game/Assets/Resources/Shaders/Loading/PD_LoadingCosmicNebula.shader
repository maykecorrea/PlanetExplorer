// Planet Discover · Fallback procedural das telas de loading em vídeo (t545u/t546u).
// Enquanto o MP4 do Mayke não chega em StreamingAssets/Videos/Loading/, este shader pinta (via Blit num RenderTexture)
// uma nebulosa cósmica viva: fbm com domain-warp, poeira estelar com parallax, e 4 variações oníricas para o REST.
// _Mode: 0 = mapa (tingido pela cor do mapa), 1 = Sonho Errante, 2 = Sonho Lúcido, 3 = Pesadelo, 4 = Despertar.
Shader "Hidden/PlanetDiscover/LoadingCosmicNebula"
{
    Properties
    {
        _Accent("Accent", Color) = (0.3,0.8,1,1)
        _Accent2("Accent 2", Color) = (0.7,0.3,1,1)
        _Mode("Mode", Float) = 0
        _T("Time (unscaled)", Float) = 0
        _Aspect("Aspect", Float) = 1.7777
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Accent; half4 _Accent2; float _Mode; float _T; float _Aspect;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i) { V o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.uv = i.uv; return o; }

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i), b = hash21(i + float2(1, 0)), c = hash21(i + float2(0, 1)), d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }
            float fbm(float2 p)
            {
                float v = 0.0, a = 0.5; float2x2 m = float2x2(1.6, 1.2, -1.2, 1.6);
                [unroll] for (int k = 0; k < 6; k++) { v += a * noise(p); p = mul(m, p); a *= 0.5; }
                return v;
            }
            float stars(float2 uv, float density, float t)
            {
                float2 g = floor(uv * density), f = frac(uv * density) - 0.5;
                float h = hash21(g); if (h < 0.86) return 0.0;
                float2 o = float2(hash21(g + 7.1), hash21(g + 3.3)) - 0.5;
                float d = length(f - o * 0.7);
                float tw = 0.55 + 0.45 * sin(t * (1.5 + h * 4.0) + h * 40.0);
                return smoothstep(0.09, 0.0, d) * tw * (h - 0.86) * 7.0;
            }

            half4 frag(V i) : SV_Target
            {
                float t = _T;
                float2 uv = i.uv; float2 p = (uv - 0.5) * float2(_Aspect, 1.0);
                float r = length(p), ang = atan2(p.y, p.x);
                int mode = (int)round(_Mode);

                // redemoinho lento (mais forte no pesadelo)
                float swirl = (mode == 3 ? 0.55 : 0.18) * exp(-r * 1.6);
                float s = sin(swirl + t * 0.03), c = cos(swirl + t * 0.03);
                float2 q = float2(c * p.x - s * p.y, s * p.x + c * p.y);

                float2 w = float2(fbm(q * 2.1 + float2(t * 0.020, -t * 0.013)), fbm(q * 2.1 + float2(5.2, 1.3) - t * 0.017));
                float n = fbm(q * 2.6 + w * 1.9 + t * 0.010);
                float n2 = fbm(q * 5.0 - w * 1.2 - t * 0.022);

                float3 deep = float3(0.012, 0.016, 0.040);
                float3 a1 = _Accent.rgb, a2 = _Accent2.rgb;
                if (mode == 1) { a1 = float3(1.00, 0.78, 0.38); a2 = float3(0.45, 0.35, 0.95); }
                if (mode == 2) { a1 = float3(1.00, 0.84, 0.42); a2 = float3(0.30, 0.85, 0.95); }
                if (mode == 3) { a1 = float3(0.95, 0.08, 0.16); a2 = float3(0.48, 0.06, 0.70); deep = float3(0.02, 0.0, 0.015); }
                if (mode == 4) { a1 = float3(1.00, 0.95, 0.88); a2 = float3(0.70, 0.80, 1.00); }

                float3 col = deep;
                col += a2 * pow(saturate(n), 2.2) * 0.85;
                col += a1 * pow(saturate(n2 * n * 1.6), 3.0) * 1.35;
                // filamentos brilhantes nas bordas do warp
                float fil = smoothstep(0.09, 0.0, abs(n - 0.52)) * 0.22 * saturate(n2 * 1.4);
                col += lerp(a1, a2, 0.5) * fil;

                // poeira estelar em 3 camadas (parallax lento)
                col += stars(uv * float2(_Aspect, 1) + t * 0.004, 60.0, t) * float3(0.9, 0.95, 1.0);
                col += stars(uv * float2(_Aspect, 1) * 1.7 - t * 0.007, 90.0, t * 1.3) * 0.7;
                col += stars(uv * float2(_Aspect, 1) * 2.9 + float2(t * 0.011, 0), 140.0, t * 1.7) * 0.45;

                if (mode == 1)
                {
                    // Errante: poeira dourada subindo e portais-anel flutuando calmos
                    float2 g = uv * float2(_Aspect, 1) * 22.0 + float2(0, -t * 0.6);
                    float2 cell = floor(g); float2 f = frac(g) - 0.5; float h = hash21(cell);
                    col += float3(1.0, 0.8, 0.4) * smoothstep(0.12, 0.0, length(f + (h - 0.5) * 0.6)) * step(0.82, h) * 0.9;
                    [unroll] for (int k = 0; k < 3; k++)
                    {
                        float2 cpos = float2(sin(t * 0.07 + k * 2.1) * 0.55 * _Aspect * 0.5, cos(t * 0.05 + k * 1.7) * 0.28);
                        float rr = length(p - cpos); float ring = smoothstep(0.012, 0.0, abs(rr - (0.07 + 0.02 * k)));
                        col += lerp(a1, a2, k / 2.0) * ring * 0.9 + a2 * exp(-rr * 18.0) * 0.25;
                    }
                }
                if (mode == 2)
                {
                    // Lúcido: Anel Dimensional dourado se expandindo em geometria sagrada
                    float pulse = frac(t * 0.12);
                    float ringR = lerp(0.05, 0.85, pulse);
                    col += a1 * smoothstep(0.010, 0.0, abs(r - ringR)) * (1.0 - pulse) * 1.6;
                    float hex = abs(cos(ang * 3.0 + t * 0.1)) * 0.5 + 0.5;
                    col += a1 * smoothstep(0.006, 0.0, abs(r - 0.28 * hex)) * 0.8;
                    col += a1 * smoothstep(0.006, 0.0, abs(r - 0.18)) * 0.9;
                    float spokes = smoothstep(0.985, 1.0, cos(ang * 6.0 - t * 0.2)) * smoothstep(0.42, 0.18, r);
                    col += a1 * spokes * 0.5;
                    // pontes de luz se formando na névoa
                    float bridge = smoothstep(0.006, 0.0, abs(p.y + 0.22 + 0.04 * sin(p.x * 3.0 + t * 0.3))) * smoothstep(0.9, 0.2, abs(p.x));
                    col += a2 * bridge * (0.5 + 0.5 * sin(p.x * 40.0 - t * 2.0));
                }
                if (mode == 3)
                {
                    // Pesadelo: singularidade carmesim/violeta, espelhos estilhaçados, tempestade abissal
                    float hole = smoothstep(0.16, 0.10, r);
                    float disk = exp(-abs(r - 0.21) * 22.0) * (0.6 + 0.4 * sin(ang * 5.0 + t * 1.5 + n * 6.0));
                    col = lerp(col, float3(0, 0, 0), hole);
                    col += a1 * disk * 1.4;
                    // fissuras radiais finas (vidro rachado) em vez de blocos
                    float crack = smoothstep(0.035, 0.0, abs(sin(ang * 5.0 + n * 5.0 + t * 0.05))) * smoothstep(0.22, 0.75, r) * (0.4 + 0.6 * n2);
                    col += a2 * crack * 0.9 + a1 * crack * crack * 0.4;
                    float lightning = step(0.985, hash21(float2(floor(t * 3.0), 1.0))) * exp(-abs(p.x - (hash21(float2(floor(t * 3.0), 2.0)) - 0.5) * _Aspect) * 30.0);
                    col += float3(0.9, 0.5, 1.0) * lightning;
                }
                if (mode == 4)
                {
                    // despertar: aurora quente nascendo do centro, raios suaves, estrelas ainda visíveis
                    float3 warm = float3(1.0, 0.88, 0.66);
                    float glow = saturate(0.95 - r * 1.45);
                    float rays = pow(saturate(cos(ang * 9.0 + t * 0.08) * 0.5 + 0.5), 6.0) * smoothstep(0.9, 0.1, r);
                    col = lerp(col, warm * 1.1, glow * glow * 0.85) + warm * rays * 0.22 + float3(0.7, 0.8, 1.0) * fil * 0.4;
                }

                // vinheta cinematográfica + grão suave
                col *= smoothstep(1.25, 0.25, r);
                col += (hash21(uv * 1000.0 + frac(t)) - 0.5) * 0.012;
                col = col / (1.0 + col * 0.35); // tonemap suave
                return half4(saturate(col), 1);
            }
            ENDHLSL
        }
    }
}
