// Decal PROJETADO da Gênese (feat/boss-genese): caixa unitária (cubo -0.5..0.5) desenhada pelas faces de trás; cada
// pixel reconstrói a posição do mundo pela profundidade da cena (_CameraDepthTexture), entra no espaço da caixa e
// recebe o mesmo padrão do GenesisGroundFx (rachadura / poça / telegraph). Assim o efeito cola em QUALQUER relevo
// (lajotas hexagonais em alturas diferentes, rampas), sem flutuar nem cortar. Superfícies verticais e personagens em
// pé quase não recebem (filtro pela normal reconstruída). Requer textura de profundidade (PC_RPAsset liga).
//  _Shape 0 = faixa (x atravessado, z ao longo, origem em z = -0.5)  1 = leque (origem no centro, raio = 0.5, _HalfAngle)
//  _Shape 2 = disco (raio = 0.5).
Shader "PlanetDiscover/VFX/GenesisGroundDecal"
{
    Properties
    {
        _Mode ("Modo", Float) = 0
        _Shape ("Forma", Float) = 0
        _HalfAngle ("Meio ângulo (graus)", Float) = 32
        _Color ("Brilho (HDR)", Color) = (0.2, 2.2, 0.9, 1)
        _Color2 ("Brilho 2 (HDR)", Color) = (1.8, 1.2, 0.35, 1)
        _Dark ("Escurecimento", Range(0, 1)) = 0.55
        _CrackScale ("Escala das fissuras", Float) = 0.9
        _Dbg ("Debug uv", Float) = 0
        _Fade ("Fade (instância)", Range(0, 1)) = 1
        _Progress ("Progresso (instância)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-30" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DVert
            #pragma fragment DFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Mode;
                half4 _Color;
                half4 _Color2;
                half _Dark;
                float _CrackScale;
                float _Shape;
                float _HalfAngle;
                float _Dbg;
            CBUFFER_END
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

            // u = atravessado 0..1, v = ao longo/raio 0..1, w = xz do mundo
            // dm = distâncias métricas (m) à borda lateral / ao fim (malha: uv1; decal: aproximado)
            half4 GenesisGroundPattern(float u, float v, float2 w, float fade, float prog, float2 dm)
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
                    // poça de cura (uv.y = raio 0 centro -> 1 borda)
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
                    // telegraph (estilo ARPG): borda fina viva e animada, preenchimento em gradiente de baixa opacidade que
                    // varre do Boss até a ponta durante o windup (prog 0->1), rede fina de veias em ESPAÇO DE MUNDO no
                    // preenchimento e borda suave. Preenchimento sempre bem abaixo da borda.
                    float dEdge = dm.x, dEnd = dm.y;
                    float side = 1.0 - smoothstep(0.05, 0.13, dEdge);
                    float cap = 1.0 - smoothstep(0.05, 0.13, dEnd);
                    float border = saturate(max(side, cap));
                    float dash = 0.72 + 0.28 * sin(t * 9.0 - v * 26.0);
                    float reach = 1.0 - smoothstep(prog - 0.02, prog + 0.01, v);
                    float grad = reach * (0.3 + 0.7 * smoothstep(0.0, max(prog, 0.05), v));
                    float front = exp(-((v - prog) * 30.0) * ((v - prog) * 30.0)) * step(0.02, prog) * step(prog, 0.985);
                    float e = VoronoiEdge(w * 1.7);
                    float veins = (1.0 - smoothstep(0.0, 0.045, e)) * smoothstep(0.35, 0.65, N2(w * 0.9)) * reach;
                    float interior = smoothstep(0.14, 0.32, min(dEdge, dEnd));
                    half3 c = _Color.rgb * (border * 0.95 * dash)
                            + _Color.rgb * interior * (0.09 * grad + 0.2 * veins * (0.6 + 0.4 * grad))
                            + _Color2.rgb * interior * front * 0.12;
                    float m = smoothstep(0.0, 0.04, min(dEdge, dEnd));
                    float a = saturate(border * 0.55 + interior * (0.2 * grad + 0.14 * veins)) * fade * m;
                    return half4(c * fade * m, a);
                }
            }

            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };

            V DVert(A i)
            {
                V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                return o;
            }

            half4 DFrag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float fade = UNITY_ACCESS_INSTANCED_PROP(GenesisGroundProps, _Fade);
                float prog = UNITY_ACCESS_INSTANCED_PROP(GenesisGroundProps, _Progress);
                if (fade <= 0.001) discard;
                float2 suv = i.positionCS.xy / _ScaledScreenParams.xy;
            #if UNITY_REVERSED_Z
                float depth = SampleSceneDepth(suv);
            #else
                float depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, SampleSceneDepth(suv));
            #endif
                float3 wpos = ComputeWorldSpacePosition(suv, depth, UNITY_MATRIX_I_VP);
                float3 lp = TransformWorldToObject(wpos);
                if (any(abs(lp) > 0.5)) discard;

                // só superfícies "de chão" (normal reconstruída para cima), suavizado; some perto do topo/fundo da caixa
                float3 nrm = normalize(cross(ddy(wpos), ddx(wpos)));
                float upK = smoothstep(0.55, 0.8, abs(nrm.y));
                float hK = 1.0 - smoothstep(0.32, 0.5, abs(lp.y));

                float u, v;
                if (_Shape < 0.5) { u = lp.x + 0.5; v = lp.z + 0.5; }
                else
                {
                    float2 p = lp.xz * 2.0;              // raio 1 = borda
                    float r = length(p);
                    float ang = degrees(atan2(p.x, p.y));
                    if (_Shape < 1.5)
                    {
                        if (r > 1.0 || abs(ang) > _HalfAngle) discard;
                        u = ang / max(1.0, _HalfAngle) * 0.5 + 0.5;
                    }
                    else
                    {
                        if (r > 1.0) discard;
                        u = ang / 360.0 + 0.5;
                    }
                    v = r;
                }
                if (_Dbg > 0.5) return half4(saturate(u), saturate(v), saturate(lp.y + 0.5), 1) * 0.5;
                half4 c = GenesisGroundPattern(u, v, wpos.xz, fade, prog, float2(min(u, 1.0 - u), 1.0 - v) * 4.0);
                return c * (half)(upK * hK);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
