// Planet Discover · Khar-Dûn Fase 1 · Céu AAA procedural (skybox, sem textura).
// Gradiente zênite azul -> horizonte quente do lado do sol / frio do lado oposto (mesmas cores da névoa das camadas),
// brilho do sol, duas luas pálidas e nuvens altas que derivam devagar. Abaixo do horizonte: bruma clara (nunca preto/marrom).
Shader "PlanetDiscover/KharDun/SkyAAA"
{
    Properties
    {
        _ZenithColor("Zênite", Color) = (0.15,0.30,0.56,1)
        _HorizonCool("Horizonte frio", Color) = (0.66,0.72,0.82,1)
        _HorizonWarm("Horizonte quente (lado do sol)", Color) = (1.18,0.90,0.66,1)
        _BelowColor("Abaixo do horizonte", Color) = (0.52,0.50,0.52,1)
        _SunDir("Direção do sol (para o sol)", Vector) = (-0.5,0.64,0.5,0)
        _SunColor("Sol", Color) = (1.0,0.87,0.71,1)
        _CloudLit("Nuvem luz", Color) = (1.25,1.12,0.98,1)
        _CloudShadow("Nuvem sombra", Color) = (0.50,0.50,0.62,1)
        _CloudCover("Cobertura", Range(0,1)) = 0.42
        _CloudSpeed("Deriva", Float) = 0.006
        _MoonTint("Luas", Color) = (0.86,0.84,0.96,1)
        _MoonDir("Lua 1", Vector) = (0.55,0.30,-0.78,0)
        _Moon2Dir("Lua 2", Vector) = (0.80,0.20,-0.56,0)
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
                half4 _ZenithColor, _HorizonCool, _HorizonWarm, _BelowColor, _SunColor, _CloudLit, _CloudShadow, _MoonTint;
                float4 _SunDir, _MoonDir, _Moon2Dir;
                half _CloudCover, _CloudSpeed, _Exposure;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            V vert(A i) { V o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.dir = i.positionOS.xyz; return o; }

            float pdHash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float pdNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(pdHash(i), pdHash(i + float2(1, 0)), f.x), lerp(pdHash(i + float2(0, 1)), pdHash(i + float2(1, 1)), f.x), f.y);
            }
            float pdFbm(float2 p) { float v = 0, a = 0.5; [unroll] for (int k = 0; k < 5; k++) { v += a * pdNoise(p); p = p * 2.03 + 17.1; a *= 0.5; } return v; }

            float3 Moon(float3 d, float3 md, float radius, float3 tint, float seed)
            {
                float c = dot(d, md);
                float ang = acos(clamp(c, -1.0, 1.0));
                float disk = smoothstep(radius, radius * 0.94, ang);
                float3 ux = normalize(cross(float3(0, 1, 0), md)); float3 uy = cross(md, ux);
                float2 p = float2(dot(d, ux), dot(d, uy)) / radius;
                float craters = pdFbm(p * 3.0 + seed) ;
                float limb = sqrt(saturate(1.0 - dot(p, p)));
                float3 m = tint * (0.55 + 0.45 * craters) * (0.35 + 0.65 * limb);
                return m * disk + tint * exp(-ang / radius * 0.9) * 0.05;
            }

            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float y = d.y;
                float3 sunD = normalize(_SunDir.xyz);
                float2 dxz = normalize(d.xz + 1e-5);
                float2 sxz = normalize(sunD.xz + 1e-5);
                float warm = pow(saturate(dot(dxz, sxz) * 0.5 + 0.5), 3.0);
                float3 horizon = lerp(_HorizonCool.rgb, _HorizonWarm.rgb, warm);
                float up = saturate(y);
                float3 col = lerp(horizon, _ZenithColor.rgb, pow(up, 0.55));
                col += horizon * 0.12 * exp(-abs(y) * 22.0);                       // faixa luminosa do horizonte
                if (y < 0.0) col = lerp(horizon, _BelowColor.rgb, saturate(-y * 2.5));

                float cs = dot(d, sunD);
                col += _SunColor.rgb * (pow(saturate(cs), 10.0) * 0.30 + pow(saturate(cs), 90.0) * 0.9);
                col += _SunColor.rgb * smoothstep(0.99955, 0.99975, cs) * 9.0;      // disco (HDR -> bloom suave)

                // luas pálidas (antes das nuvens: as nuvens passam na frente)
                float dayFade = 0.55;
                col += Moon(d, normalize(_MoonDir.xyz), 0.055, _MoonTint.rgb, 3.1) * dayFade;
                col += Moon(d, normalize(_Moon2Dir.xyz), 0.026, _MoonTint.rgb * float3(1.0, 0.92, 0.86), 9.7) * dayFade;

                // nuvens altas: projeção em plano, domain-warp leve, auto-sombra amostrando na direção do sol
                if (y > 0.0)
                {
                    float2 uv = d.xz / (y + 0.10) * 0.55;
                    float2 drift = _Time.y * _CloudSpeed * float2(1.0, 0.35);
                    float2 w = float2(pdFbm(uv * 0.7 + 3.0 + drift * 0.5), pdFbm(uv * 0.7 - 5.0));
                    float2 cuv = uv + w * 0.6 + drift;
                    float n = pdFbm(cuv * 1.2);
                    float nl = pdFbm(cuv * 1.2 + sxz * 0.10);
                    float cov = smoothstep(1.0 - _CloudCover, 1.0 - _CloudCover + 0.28, n);
                    float fade = smoothstep(0.015, 0.22, y);
                    float shade = saturate((n - nl) * 5.0 + 0.62);
                    float3 cc = lerp(_CloudShadow.rgb, _CloudLit.rgb, shade);
                    cc += _SunColor.rgb * pow(saturate(cs), 6.0) * 0.5 * (1.0 - cov);  // borda prateada
                    cc = lerp(horizon, cc, smoothstep(0.0, 0.32, y));                   // nuvens distantes somem na bruma
                    col = lerp(col, cc, cov * fade * 0.85);
                }
                col *= _Exposure;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
