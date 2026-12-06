// Padrões compartilhados dos efeitos de chão da Gênese (malha GenesisGroundFx e decal projetado GenesisGroundDecal).
#ifndef GENESIS_GROUND_COMMON
#define GENESIS_GROUND_COMMON
            CBUFFER_START(UnityPerMaterial)
                float _Mode;
                half4 _Color;
                half4 _Color2;
                half _Dark;
                float _CrackScale;
            CBUFFER_END
            float _Dbg; // depuração (só usado pelo harness de captura)
            UNITY_INSTANCING_BUFFER_START(GenesisGroundProps)
                UNITY_DEFINE_INSTANCED_PROP(float, _Fade)
                UNITY_DEFINE_INSTANCED_PROP(float, _Progress)
            UNITY_INSTANCING_BUFFER_END(GenesisGroundProps)

            float2 H2(float2 p) { p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3))); return frac(sin(p) * 43758.5453); }
            // distância à borda da célula de Voronoi (F2 - F1)
            float VoronoiEdge(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float d1 = 8, d2 = 8;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 g = float2(x, y);
                    float2 o = H2(i + g);
                    float d = length(g + o - f);
                    if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                }
                return d2 - d1;
            }
            float N2(float2 p) { float2 i = floor(p), f = frac(p); float2 u = f*f*(3-2*f);
                return lerp(lerp(H2(i).x, H2(i+float2(1,0)).x, u.x), lerp(H2(i+float2(0,1)).x, H2(i+float2(1,1)).x, u.x), u.y); }

            float edgeMaskSoft(float u, float v) { return smoothstep(0.0, 0.03, u) * smoothstep(1.0, 0.97, u) * smoothstep(1.0, 0.985, v); }


            // u = atravessado 0..1, v = ao longo/raio 0..1, w = xz do mundo
            half4 GenesisGroundPattern(float u, float v, float2 w, float fade, float prog)
            {
                float edgeMask = smoothstep(0.0, 0.18, u) * smoothstep(1.0, 0.82, u);
                float t = _Time.y;

                if (_Mode < 0.5)
                {
                    // rachadura: fissura principal sinuosa + rede de Voronoi; some nas bordas e no fim
                    float wob = (N2(float2(v * 9.0, 1.3)) - 0.5) * 0.35;
                    float main = 1.0 - smoothstep(0.02, 0.09, abs(u - 0.5 + wob));
                    float e = VoronoiEdge(w * 0.9);
                    float net = (1.0 - smoothstep(0.0, 0.06, e)) * smoothstep(0.35, 0.7, N2(w * 0.7));
                    float crack = saturate(max(main, net * 0.85)) * edgeMask * smoothstep(1.0, 0.85, v) * smoothstep(0.0, 0.05, v);
                    float scorch = edgeMask * smoothstep(1.0, 0.7, v) * (0.45 + 0.55 * N2(w * 1.3));
                    float a = saturate(crack * 0.9 + scorch * _Dark * 0.6) * fade;
                    half3 glow = lerp(_Color.rgb, _Color2.rgb, saturate(N2(w * 2.0) * 1.3 - 0.4)) * crack * (0.7 + 0.3 * sin(t * 3.0 + v * 12.0));
                    return half4(glow * fade, a);
                }
                else if (_Mode < 1.5)
                {
                    // poça de cura (uv.y = raio 0 centro → 1 borda)
                    float r = v;
                    float body = pow(saturate(1.0 - r), 1.6);
                    float ring = exp(-((r - 0.86) * 9.0) * ((r - 0.86) * 9.0));
                    float ca = 1.0 - smoothstep(0.0, 0.09, VoronoiEdge(w * 1.6 + float2(t * 0.25, t * 0.18)));
                    float cb = 1.0 - smoothstep(0.0, 0.09, VoronoiEdge(w * 2.1 - float2(t * 0.2, -t * 0.27)));
                    float caus = saturate(ca * cb * 1.6 + (ca + cb) * 0.18) * saturate(1.0 - r * 1.05);
                    half3 c = _Color.rgb * (body * 0.3 + caus * 0.9) + _Color2.rgb * ring * 0.55;
                    float a = saturate(body * 0.18 + caus * 0.15 + ring * 0.2) * fade;
                    return half4(c * fade, a);
                }
                else
                {
                    // telegraph: preenchimento, borda viva, frente de progresso e rachaduras avançando
                    float border = max(1.0 - smoothstep(0.0, 0.06, u), 1.0 - smoothstep(0.94, 1.0, u));
                    border = max(border, smoothstep(0.96, 1.0, v)); // borda do fim (antes: invertido → área inteira acesa)
                    float filled = step(v, prog);
                    float front = exp(-((v - prog) * 22.0) * ((v - prog) * 22.0)) * step(0.001, prog) * step(prog, 0.999);
                    // rede de rachaduras (duas escalas) só onde a frente já passou; preenchimento quase só escurece o chão
                    float e = VoronoiEdge(w * 1.1);
                    float e2 = VoronoiEdge(w * 2.3 + 7.1);
                    float cracks = max(1.0 - smoothstep(0.0, 0.11, e), (1.0 - smoothstep(0.0, 0.07, e2)) * 0.55);
                    cracks *= filled * smoothstep(0.3, 0.6, N2(w * 0.8) + 0.25 * filled);
                    float core = 1.0 - smoothstep(0.0, 0.5, abs(u - 0.5)); // faixa central levemente mais viva
                    float flick = 0.8 + 0.2 * sin(t * 20.0);
                    half3 c = _Color.rgb * (0.006 * filled * core + border * 0.5 * flick + cracks * 0.75 * (0.75 + 0.25 * sin(t * 6.0 + v * 9.0)))
                            + _Color2.rgb * front * 0.7;
                    if (_Dbg > 3.5) return half4(saturate(cracks), filled, saturate(e), 1) * 0.5;
                    float m = edgeMaskSoft(u, v);
                    float a = saturate(0.25 * filled + border * 0.4 + cracks * 0.4 + front * 0.3) * fade * m;
                    return half4(c * fade * m, a);
                }
                        }
#endif
