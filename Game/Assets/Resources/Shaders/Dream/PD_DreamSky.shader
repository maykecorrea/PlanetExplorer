// Planet Discover · Mundo dos Sonhos · Céu cósmico onírico (skybox procedural, sem textura).
// Gradiente pastel-cósmico, nebulosa em domain-warp que gira devagar, estrelas cintilantes, um "olho-lua" gigante
// com anel, auroras em fita. _Nightmare 0..1 vira tudo para carmesim/violeta; _Fissures 0..1 rasga fissuras violetas.
Shader "PlanetDiscover/Dream/Sky"
{
    Properties
    {
        _TopColor("Topo", Color) = (0.10,0.06,0.28,1)
        _HorizonColor("Horizonte", Color) = (0.95,0.55,0.75,1)
        _BottomColor("Base", Color) = (0.05,0.10,0.22,1)
        _NebulaA("Nebulosa A", Color) = (0.35,0.85,1.0,1)
        _NebulaB("Nebulosa B", Color) = (1.0,0.55,0.95,1)
        _MoonDir("Direção da lua", Vector) = (0.35,0.42,0.84,0)
        _Nightmare("Pesadelo", Range(0,1)) = 0
        _Fissures("Fissuras", Range(0,1)) = 0
        _Exposure("Exposição", Range(0.2,3)) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor, _HorizonColor, _BottomColor, _NebulaA, _NebulaB; float4 _MoonDir;
                half _Nightmare, _Fissures, _Exposure;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert(A i) { V o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.dir = i.positionOS.xyz; return o; }

            float h31(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float n3(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(h31(i), h31(i + float3(1,0,0)), f.x), lerp(h31(i + float3(0,1,0)), h31(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(h31(i + float3(0,0,1)), h31(i + float3(1,0,1)), f.x), lerp(h31(i + float3(0,1,1)), h31(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            float fbm3(float3 p) { float v = 0, a = 0.5; [unroll] for (int k = 0; k < 5; k++) { v += a * n3(p); p = p * 2.03 + 11.7; a *= 0.5; } return v; }

            half4 frag(V i) : SV_Target
            {
                float t = _Time.y;
                float3 d = normalize(i.dir);
                float y = d.y;
                // rotação lenta do céu (o sonho gira)
                float a = t * 0.004; float ca = cos(a), sa = sin(a);
                float3 rd = float3(ca * d.x - sa * d.z, d.y, sa * d.x + ca * d.z);

                float3 top = lerp(_TopColor.rgb, float3(0.10, 0.0, 0.03), _Nightmare);
                float3 hor = lerp(_HorizonColor.rgb, float3(0.75, 0.06, 0.12), _Nightmare);
                float3 bot = lerp(_BottomColor.rgb, float3(0.02, 0.0, 0.03), _Nightmare);
                float3 col = y > 0 ? lerp(hor, top, pow(saturate(y), 0.55)) : lerp(hor, bot, pow(saturate(-y), 0.45));

                // nebulosa com domain warp
                float3 w = float3(fbm3(rd * 2.0 + t * 0.01), fbm3(rd * 2.0 + 5.1), fbm3(rd * 2.0 - 3.3));
                float neb = fbm3(rd * 3.1 + w * 1.6);
                float3 na = lerp(_NebulaA.rgb, float3(0.55, 0.05, 0.75), _Nightmare);
                float3 nb = lerp(_NebulaB.rgb, float3(0.95, 0.10, 0.20), _Nightmare);
                float band = smoothstep(0.75, 0.0, abs(y - 0.25 + 0.2 * sin(rd.x * 2.0)));
                col += na * pow(saturate(neb), 3.0) * 1.3 * band;
                col += nb * pow(saturate(neb * w.x * 1.8), 4.0) * 1.6 * band;

                // estrelas
                float3 sp = rd * 220.0; float3 cell = floor(sp); float hs = h31(cell);
                float star = step(0.985, hs) * smoothstep(0.42, 0.0, length(frac(sp) - 0.5)) * (0.6 + 0.4 * sin(t * (2.0 + hs * 6.0) + hs * 50.0));
                col += star * saturate(y + 0.25) * 1.4;

                // olho-lua gigante com íris e anel
                float3 md = normalize(_MoonDir.xyz);
                float cosm = dot(d, md);
                float ang = acos(saturate(cosm));
                float moon = smoothstep(0.115, 0.108, ang);
                float3 moonCol = lerp(float3(1.0, 0.93, 0.86), float3(1.0, 0.25, 0.25), _Nightmare);
                float iris = smoothstep(0.055, 0.05, ang) * (0.6 + 0.4 * n3(d * 90.0 + t * 0.05));
                float pupil = smoothstep(0.022, 0.018, ang * (1.0 + 0.3 * sin(t * 0.3)));
                float3 m = moonCol * (0.75 + 0.25 * n3(d * 40.0));
                m = lerp(m, lerp(float3(0.30, 0.75, 0.95), float3(0.85, 0.05, 0.10), _Nightmare), iris);
                m = lerp(m, float3(0.02, 0.0, 0.04), pupil);
                col = lerp(col, m * 1.6, moon);
                col += moonCol * exp(-ang * 9.0) * 0.45;
                // anel inclinado ao redor da lua
                float3 up = normalize(float3(0.2, 1.0, -0.3));
                float3 rx = normalize(cross(up, md)); float3 ry = cross(md, rx);
                float2 pl = float2(dot(d - md * cosm, rx), dot(d - md * cosm, ry) * 3.2);
                float ringR = length(pl);
                col += lerp(float3(1.0, 0.85, 0.55), float3(0.8, 0.1, 0.9), _Nightmare) * smoothstep(0.012, 0.0, abs(ringR - 0.19)) * step(0.0, cosm) * (1.0 - moon) * 0.9;

                // auroras em fita
                float aur = smoothstep(0.08, 0.0, abs(y - 0.45 - 0.08 * sin(rd.x * 4.0 + t * 0.1) - 0.05 * fbm3(rd * 6.0 + t * 0.05)));
                col += lerp(float3(0.3, 1.0, 0.75), float3(0.9, 0.1, 0.3), _Nightmare) * aur * 0.35 * (0.5 + 0.5 * sin(rd.x * 30.0 + t));

                // fissuras violetas (6º cristal / pesadelo)
                if (_Fissures > 0.001)
                {
                    float f = fbm3(rd * 7.0 + 2.0);
                    float crack = smoothstep(0.012, 0.0, abs(f - 0.5)) * smoothstep(0.2, 0.7, fbm3(rd * 2.0 + 9.0));
                    col += float3(0.75, 0.25, 1.0) * crack * _Fissures * (2.2 + 0.8 * sin(t * 3.0 + f * 20.0));
                }
                col *= _Exposure;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
