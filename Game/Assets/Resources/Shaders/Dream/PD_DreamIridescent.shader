// Planet Discover · Mundo dos Sonhos · Superfície onírica (ilhas, objetos gigantes, escadas, kit do Blender).
// Lit URP (luz principal + sombras + luzes extras + SH). Passe de arte 2:
//  · detalhe sem "plástico": rachaduras triplanares (voronoi 2D projetado nos 3 eixos), grão fbm 3D, estratos de rocha
//    e normal perturbada pelo gradiente do ruído (relevo fino sem textura);
//  · cavidades: cor de vértice = oclusão assada no Blender (rgb); escurece difuso e, mais forte, o ambiente;
//  · aresta: alfa do vértice = 1 − máscara de aresta convexa → rim emissivo FINO nas quinas (+ fresnel pow 5);
//  · veias emissivas vivem nas fendas (máscara de cavidade/rachadura), não lavam a superfície;
//  · faixa de valor: wrap lighting menor (sombras profundas), especular quebrado pelo ruído.
// As cores vêm da paleta do tier (DreamPalette); _Nightmare só acelera o pulso e aprofunda as fendas.
Shader "PlanetDiscover/Dream/Iridescent"
{
    Properties
    {
        _BaseColor("Cor base", Color) = (0.82,0.78,0.95,1)
        _TopTint("Tinta do topo", Color) = (0.70,1.0,0.90,1)
        _HeightRange("Altura (min,max)", Vector) = (-10,10,0,0)
        _Iridescence("Iridescência", Range(0,2)) = 0.25
        [HDR] _VeinColor("Veias", Color) = (0.6,0.9,2.2,1)
        _VeinAmount("Quantidade de veias", Range(0,1)) = 0.35
        _VeinScale("Escala das veias", Float) = 0.12
        _Smoothness("Smoothness", Range(0,1)) = 0.3
        _Nightmare("Pesadelo", Range(0,1)) = 0
        [HDR] _EdgeColor("Rim de aresta", Color) = (1.4,1.1,0.6,1)
        _EdgeGlow("Força do rim de aresta", Range(0,4)) = 1
        _FresnelRim("Rim fresnel fino", Range(0,2)) = 0.35
        _Cavity("Cavidade (cor de vértice)", Range(0,1)) = 1
        _DetailScale("Escala do detalhe", Float) = 0.6
        _Crack("Rachaduras triplanares", Range(0,1)) = 0.55
        _Bump("Relevo do ruído", Range(0,2)) = 0.7
        _Strata("Estratos", Range(0,1)) = 0.35
        _Wrap("Wrap da luz", Range(0,1)) = 0.2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _TopTint; float4 _HeightRange; half _Iridescence; half4 _VeinColor; half _VeinAmount; float _VeinScale; half _Smoothness; half _Nightmare;
            half4 _EdgeColor; half _EdgeGlow, _FresnelRim, _Cavity; float _DetailScale; half _Crack, _Bump, _Strata, _Wrap;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _LIGHT_LAYERS
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            half4 _DreamBounce; // global (paleta): cor de rebote nas faces viradas para baixo

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; float3 nWS : TEXCOORD1; half4 color : COLOR; float fog : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };

            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                o.posWS = TransformObjectToWorld(i.positionOS.xyz);
                o.nWS = TransformObjectToWorldNormal(i.normalOS);
                o.positionCS = TransformWorldToHClip(o.posWS);
                o.color = i.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            float h31(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float n3(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(h31(i), h31(i + float3(1,0,0)), f.x), lerp(h31(i + float3(0,1,0)), h31(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(h31(i + float3(0,0,1)), h31(i + float3(1,0,1)), f.x), lerp(h31(i + float3(0,1,1)), h31(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            float fbm3(float3 p) { return n3(p) * 0.5 + n3(p * 2.03 + 7.1) * 0.25 + n3(p * 4.11 + 3.3) * 0.125 + n3(p * 8.3 + 1.7) * 0.0625; }
            float2 h22(float2 p) { p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3))); return frac(sin(p) * 43758.5453); }
            // rachaduras: distância à borda da célula de voronoi (F2−F1)
            float crack2(float2 p)
            {
                float2 i = floor(p), f = frac(p); float d1 = 8, d2 = 8;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 g = float2(x, y); float2 o = h22(i + g); float d = length(g + o - f);
                    if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                }
                return d2 - d1;
            }
            float3 thinFilm(float x) { return 0.5 + 0.5 * cos(6.2831853 * (x + float3(0.0, 0.33, 0.67))); }

            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float t = _Time.y;
                float3 n0 = normalize(i.nWS);
                float3 vd = normalize(GetWorldSpaceViewDir(i.posWS));
                float3 P = i.posWS * _DetailScale;

                // relevo fino: gradiente do fbm (diferenças finitas) projetado no plano tangente
                float e = 0.35;
                float g0 = fbm3(P * 2.0);
                float3 grad = float3(fbm3(P * 2.0 + float3(e, 0, 0)), fbm3(P * 2.0 + float3(0, e, 0)), fbm3(P * 2.0 + float3(0, 0, e))) - g0;
                grad /= e;
                float3 n = normalize(n0 - (grad - dot(grad, n0) * n0) * _Bump * 0.6);

                // rachaduras triplanares: domínio torcido (nada de grade hexagonal), finas e só em manchas
                float3 bw = pow(abs(n0), 4.0); bw /= (bw.x + bw.y + bw.z + 1e-4);
                float cs = 0.9;
                float3 Pw = P + (float3(fbm3(P * 0.7), fbm3(P * 0.7 + 4.3), fbm3(P * 0.7 + 8.1)) - 0.5) * 1.6;
                float c = crack2(Pw.zy * cs) * bw.x + crack2(Pw.xz * cs + 3.1) * bw.y + crack2(Pw.xy * cs + 7.7) * bw.z;
                float patch = smoothstep(0.42, 0.68, fbm3(P * 0.35 + 2.0));
                float crackM = smoothstep(0.045, 0.0, c) * patch * _Crack;

                float vmax = max(i.color.r, max(i.color.g, i.color.b));
                float ao = lerp(1.0, saturate(vmax * 1.05), _Cavity);   // oclusão assada (brilho da cor de vértice)
                float3 vtint = i.color.rgb / max(1e-3, vmax);            // matiz da cor de vértice (procedurais)
                float edgeM = smoothstep(0.45, 0.95, 1.0 - i.color.a);

                float hN = saturate((i.posWS.y - _HeightRange.x) / max(0.01, _HeightRange.y - _HeightRange.x));
                float topMask = saturate(n0.y * 1.6 - 0.35);
                float3 albedo = lerp(_BaseColor.rgb, _TopTint.rgb, topMask * 0.8) * lerp(0.7, 1.08, hN) * vtint;
                float grain = fbm3(P * 1.3);
                float strata = 0.5 + 0.5 * sin(i.posWS.y * 1.7 + grain * 5.0);
                albedo *= (0.72 + 0.5 * grain) * (1.0 - _Strata * 0.35 * strata);
                albedo *= 1.0 - crackM * 0.75;
                albedo *= lerp(1.0, ao, 0.85);
                albedo *= 1.0 - _Nightmare * 0.25;

                float4 sc = TransformWorldToShadowCoord(i.posWS);
                Light ml = GetMainLight(sc);
                float ndl = saturate(dot(n, ml.direction));
                float wrap = saturate((dot(n, ml.direction) + _Wrap) / (1.0 + _Wrap));
                float3 diffuse = albedo * ml.color * wrap * ml.shadowAttenuation;
                float3 hv = normalize(ml.direction + vd);
                float rough = saturate(_Smoothness * (0.55 + 0.6 * grain) * (1.0 - crackM));
                float spec = pow(saturate(dot(n, hv)), exp2(9.0 * rough + 2.0)) * rough * ndl * ml.shadowAttenuation * ao;
                float3 ambient = SampleSH(n) * albedo * (ao * ao) * (1.0 - crackM * 0.5);
                ambient += (albedo + 0.12) * _DreamBounce.rgb * saturate(-n.y * 0.8 + 0.25) * (0.4 + 0.6 * ao); // rebote da névoa: undersides em meio-tom, não buraco preto

                float3 addL = 0;
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.posWS;
                inputData.normalWS = n;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint cnt = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(cnt)
                    Light l = GetAdditionalLight(lightIndex, i.posWS);
                    #ifdef _LIGHT_LAYERS
                    if (IsMatchingLightLayer(l.layerMask, GetMeshRenderingLayer()))
                    #endif
                    addL += albedo * l.color * saturate(dot(n, l.direction) * 0.8 + 0.2) * l.distanceAttenuation;
                LIGHT_LOOP_END
                #endif

                float ndv = saturate(dot(n0, vd));
                float fres = pow(1.0 - ndv, 3.0);
                float3 irid = thinFilm(fres * 1.3 + grain * 0.6 + t * 0.03) * fres * _Iridescence * ao;

                // veias: linhas de nível do ruído, só nas fendas/cavidades
                float vn = n3(i.posWS * _VeinScale) * 0.65 + n3(i.posWS * _VeinScale * 2.7) * 0.35;
                float vein = smoothstep(0.03, 0.0, abs(vn - 0.5));
                float veinMask = saturate((1.0 - ao) * 2.2 + crackM * 1.2 + 0.12);
                float breath = 0.6 + 0.4 * sin(t * lerp(0.9, 2.2, _Nightmare) + i.posWS.x * 0.05 + i.posWS.z * 0.04);
                float3 veinE = _VeinColor.rgb * vein * veinMask * _VeinAmount * breath + _VeinColor.rgb * crackM * _VeinAmount * 0.06 * breath;

                // rim fino: arestas convexas (cor de vértice) + fresnel estreito
                // aresta acende mais na silhueta (fresnel) — detalhe pequeno de frente não vira bloco brilhante
                float3 rimE = _EdgeColor.rgb * (edgeM * _EdgeGlow * 0.32 * (0.2 + 0.8 * pow(1.0 - ndv, 2.0)) + pow(1.0 - ndv, 5.0) * _FresnelRim);

                float3 col = diffuse + ambient + addL + spec * ml.color + irid + veinE + rimE;
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex sv
            #pragma fragment sf
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection; float3 _LightPosition;
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 sv(A i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 p = TransformObjectToWorld(i.positionOS.xyz);
                float3 nn = TransformObjectToWorldNormal(i.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 ld = normalize(_LightPosition - p);
                #else
                    float3 ld = _LightDirection;
                #endif
                float4 c = TransformWorldToHClip(ApplyShadowBias(p, nn, ld));
                #if UNITY_REVERSED_Z
                    c.z = min(c.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    c.z = max(c.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return c;
            }
            half4 sf() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex dv
            #pragma fragment df
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 dv(A i) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(i); return TransformObjectToHClip(i.positionOS.xyz); }
            half df() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
