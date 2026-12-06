// Planet Discover · Mundo dos Sonhos · Céu cósmico onírico (skybox procedural, sem textura).
// Gradiente com faixa de valor (topo quase preto), nebulosa em domain-warp recortada por poeira escura, estrelas, "olho-lua"
// com anel e raios suaves, uma aurora fina. Todas as cores vêm da paleta do tier; _Fissures abre poucas rachaduras finas.
Shader "PlanetDiscover/Dream/Sky"
{
    Properties
    {
        _TopColor("Topo", Color) = (0.10,0.06,0.28,1)
        _HorizonColor("Horizonte", Color) = (0.95,0.55,0.75,1)
        _BottomColor("Base", Color) = (0.05,0.10,0.22,1)
        _NebulaA("Nebulosa A", Color) = (0.35,0.85,1.0,1)
        _NebulaB("Nebulosa B", Color) = (1.0,0.55,0.95,1)
        _MoonColor("Lua", Color) = (1.0,0.93,0.86,1)
        _IrisColor("Íris", Color) = (0.30,0.75,0.95,1)
        _RingColor("Anel", Color) = (1.0,0.85,0.55,1)
        _AuroraColor("Aurora", Color) = (0.3,1.0,0.75,1)
        _FissureColor("Fissura", Color) = (0.75,0.25,1.0,1)
        _MoonDir("Direção da lua", Vector) = (0.35,0.42,0.84,0)
        _Nightmare("Pesadelo", Range(0,1)) = 0
        _Fissures("Fissuras", Range(0,1)) = 0
        _Exposure("Exposição", Range(0.2,3)) = 1
        _NebulaAmount("Nebulosa", Range(0,2)) = 1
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
                half4 _TopColor, _HorizonColor, _BottomColor, _NebulaA, _NebulaB, _MoonColor, _IrisColor, _RingColor, _AuroraColor, _FissureColor; float4 _MoonDir;
                half _Nightmare, _Fissures, _Exposure, _NebulaAmount;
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

                // cores vêm da paleta do tier (DreamPalette); nada de lavar a tela de vermelho
                float3 top = _TopColor.rgb, hor = _HorizonColor.rgb, bot = _BottomColor.rgb;
                float3 col = y > 0 ? lerp(hor, top, pow(saturate(y), 0.45)) : lerp(hor, bot, pow(saturate(-y), 0.4));

                // nebulosa com domain warp — concentrada numa faixa, com vazios escuros (faixa de valor)
                float3 w = float3(fbm3(rd * 2.0 + t * 0.01), fbm3(rd * 2.0 + 5.1), fbm3(rd * 2.0 - 3.3));
                float neb = fbm3(rd * 3.1 + w * 1.6);
                float band = smoothstep(0.7, 0.0, abs(y - 0.25 + 0.2 * sin(rd.x * 2.0)));
                float dust = smoothstep(0.45, 0.75, fbm3(rd * 5.0 + w * 2.0));            // poeira escura recortando a nebulosa
                col += _NebulaA.rgb * pow(saturate(neb), 3.2) * 1.2 * band * (1.0 - dust * 0.8) * _NebulaAmount;
                col += _NebulaB.rgb * pow(saturate(neb * w.x * 1.8), 4.0) * 1.3 * band * (1.0 - dust * 0.6) * _NebulaAmount;
                col *= 1.0 - dust * 0.35 * band;

                // estrelas
                float3 sp = rd * 220.0; float3 cell = floor(sp); float hs = h31(cell);
                float star = step(0.986, hs) * smoothstep(0.42, 0.0, length(frac(sp) - 0.5)) * (0.6 + 0.4 * sin(t * (2.0 + hs * 6.0) + hs * 50.0));
                col += star * saturate(y + 0.25) * 1.3;

                // olho-lua gigante com íris e anel
                float3 md = normalize(_MoonDir.xyz);
                float cosm = dot(d, md);
                float ang = acos(saturate(cosm));
                float moon = smoothstep(0.115, 0.108, ang);
                float3 moonCol = _MoonColor.rgb;
                float iris = smoothstep(0.055, 0.05, ang) * (0.6 + 0.4 * n3(d * 90.0 + t * 0.05));
                float pupil = smoothstep(0.022, 0.018, ang * (1.0 + 0.3 * sin(t * 0.3)));
                float limb = sqrt(saturate(1.0 - (ang / 0.112) * (ang / 0.112)));
                float3 m = moonCol * (0.5 + 0.5 * n3(d * 40.0) * n3(d * 13.0 + 2.0) * 1.6) * (0.4 + 0.6 * limb);
                m = lerp(m, _IrisColor.rgb, iris);
                m = lerp(m, float3(0.01, 0.0, 0.02), pupil);
                col = lerp(col, m * 0.95, moon);
                col += moonCol * exp(-ang * 12.0) * 0.25;
                // raios suaves saindo da lua (god rays do céu)
                float3 ux = normalize(cross(float3(0, 1, 0), md)); float3 uy = cross(md, ux);
                float rayA = atan2(dot(d, uy), dot(d, ux));
                float rays = pow(saturate(0.5 + 0.5 * sin(rayA * 9.0 + n3(float3(rayA * 3.0, t * 0.05, 0)) * 3.0)), 6.0);
                col += moonCol * rays * exp(-ang * 3.5) * 0.14 * step(0.0, cosm) * (1.0 - moon);
                // anel inclinado ao redor da lua
                float3 up = normalize(float3(0.2, 1.0, -0.3));
                float3 rx = normalize(cross(up, md)); float3 ry = cross(md, rx);
                float2 pl = float2(dot(d - md * cosm, rx), dot(d - md * cosm, ry) * 3.2);
                float ringR = length(pl);
                col += _RingColor.rgb * smoothstep(0.01, 0.0, abs(ringR - 0.19)) * step(0.0, cosm) * (1.0 - moon) * 0.8;

                // aurora em fita (uma só, fina)
                float aur = smoothstep(0.06, 0.0, abs(y - 0.45 - 0.08 * sin(rd.x * 4.0 + t * 0.1) - 0.05 * fbm3(rd * 6.0 + t * 0.05)));
                col += _AuroraColor.rgb * aur * 0.28 * (0.5 + 0.5 * sin(rd.x * 30.0 + t));

                // fissuras: POUCAS rachaduras finas e isoladas (máscara rara), sem sobreposição de linhas
                if (_Fissures > 0.001)
                {
                    float f = fbm3(rd * 4.0 + 2.0);
                    float mask = smoothstep(0.62, 0.78, fbm3(rd * 1.3 + 9.0)) * saturate(y * 3.0 + 0.2);
                    float crack = smoothstep(0.006, 0.0, abs(f - 0.5)) * mask;
                    float halo = smoothstep(0.05, 0.0, abs(f - 0.5)) * mask * 0.15;
                    col += _FissureColor.rgb * (crack + halo) * _Fissures * (1.6 + 0.4 * sin(t * 2.0 + f * 12.0));
                }
                col *= _Exposure;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
