Shader "PlanetDiscover/VaelMora/AcidRiver"
{
    // Rio ácido de Vael-Mora: refração (opaque texture), escurecimento pela profundidade (depth texture), normais de fluxo procedurais,
    // cáusticas emissivas verdes (HDR → bloom), espuma nas margens, reflexo do céu e brilho do sol. Sem textura externa.
    Properties
    {
        _ShallowColor ("Raso", Color) = (0.20, 0.95, 0.45, 1)
        _DeepColor ("Fundo", Color) = (0.01, 0.10, 0.06, 1)
        _Absorb ("Absorção por metro", Range(0.05, 3)) = 0.55
        _FoamColor ("Espuma", Color) = (0.75, 1.0, 0.70, 1)
        _FoamDepth ("Profundidade da espuma (m)", Range(0.05, 3)) = 0.9
        _CausticColor ("Cáustica (HDR)", Color) = (0.25, 2.2, 0.75, 1)
        _CausticScale ("Escala da cáustica", Float) = 0.22
        _FlowDir ("Direção do fluxo (xz) + velocidade (z)", Vector) = (0.45, 0.89, 0.55, 0)
        _NormalScale ("Escala das ondas", Float) = 0.16
        _NormalStrength ("Força da normal", Range(0, 1.5)) = 0.55
        _Refraction ("Refração", Range(0, 0.12)) = 0.045
        _WaveAmp ("Onda de vértice", Range(0, 0.3)) = 0.05
        _Glow ("Brilho base (emissão)", Range(0, 2)) = 0.35
        _EmeraldTint ("Esmeralda (reflexo/longe)", Color) = (0.06, 0.42, 0.20, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "VM_AcidRiver"
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            Cull Off
            Blend One Zero
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor, _DeepColor, _FoamColor, _CausticColor, _EmeraldTint;
                float4 _FlowDir;
                float _Absorb, _FoamDepth, _CausticScale, _NormalScale, _NormalStrength, _Refraction, _WaveAmp, _Glow;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; float4 screen : TEXCOORD1; float fog : TEXCOORD2; };

            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float2 hash22(float2 p) { float n = hash21(p); return float2(n, hash21(p + n + 17.17)); }
            float vnoise(float2 p)
            {
                float2 i = floor(p), f = frac(p); float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), u.x), lerp(hash21(i + float2(0, 1)), hash21(i + 1), u.x), u.y);
            }
            float fbm(float2 p) { float s = 0, a = 0.5; for (int k = 0; k < 4; k++) { s += a * vnoise(p); p = p * 2.03 + 11.7; a *= 0.5; } return s; }
            float2x2 rot(float a) { float c = cos(a), s = sin(a); return float2x2(c, -s, s, c); }
            float noise2(float2 p) { return vnoise(p) * 0.65 + vnoise(p * 2.13 + 5.1) * 0.35; }
            // Cáusticas sem células: 3 camadas de ruído "ridged" em ângulos diferentes, com domain warp e fluxos opostos.
            // O produto de duas camadas forma a teia de filamentos; a terceira quebra a repetição em escala maior.
            float caustic(float2 p, float t)
            {
                float2 w = float2(noise2(p * 0.37 + t * 0.05), noise2(p * 0.37 - 4.7 - t * 0.04)) * 2.2;
                float2 q = p + w;
                float r1 = 1 - abs(2 * noise2(mul(rot(0.53), q) * 1.00 + float2(t * 0.21, -t * 0.13)) - 1);
                float r2 = 1 - abs(2 * noise2(mul(rot(2.17), q) * 1.31 + float2(-t * 0.17, t * 0.19) + 9.2) - 1);
                float r3 = 1 - abs(2 * noise2(mul(rot(4.02), q) * 0.61 + float2(t * 0.07, t * 0.11) + 3.3) - 1);
                return saturate(pow(r1 * r2, 5) * 1.8 + pow(r3, 9) * 0.5);
            }
            float height(float2 p, float t)
            {
                float2 fl = _FlowDir.xy * _FlowDir.z * t;
                return fbm(p * _NormalScale + fl * _NormalScale) * 0.6 + fbm(p * _NormalScale * 2.7 - fl * _NormalScale * 1.6 + 3.1) * 0.4;
            }

            V vert(A i)
            {
                V o; float3 p = TransformObjectToWorld(i.positionOS.xyz); float t = _Time.y;
                p.y += (sin(p.x * 0.35 + t * 1.3) * cos(p.z * 0.29 - t * 1.1)) * _WaveAmp;
                o.posWS = p; o.positionCS = TransformWorldToHClip(p); o.screen = ComputeScreenPos(o.positionCS); o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float t = _Time.y; float2 p = i.posWS.xz;
                float e = 0.35; float h0 = height(p, t);
                float3 n = normalize(float3((h0 - height(p + float2(e, 0), t)) * _NormalStrength * 6, 1, (h0 - height(p + float2(0, e), t)) * _NormalStrength * 6));
                float2 suv = i.screen.xy / i.screen.w;
                float sceneZ = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float surfZ = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float depth = max(0, sceneZ - surfZ);
                // refração: desloca a amostra pela normal (só onde há profundidade, evita pegar objeto à frente)
                float2 ruv = suv + n.xz * _Refraction * saturate(depth * 0.5);
                float rz = LinearEyeDepth(SampleSceneDepth(ruv), _ZBufferParams); if (rz < surfZ) ruv = suv;
                float rdepth = max(0, LinearEyeDepth(SampleSceneDepth(ruv), _ZBufferParams) - surfZ);
                half3 under = SampleSceneColor(ruv);
                float trans = exp(-rdepth * _Absorb);
                half3 water = lerp(_DeepColor.rgb, _ShallowColor.rgb, saturate(trans * 1.15));
                half3 col = lerp(water, under * _ShallowColor.rgb * 1.3, trans * 0.55);
                // cáusticas emissivas (mais fortes no raso, distorcidas pelo fluxo)
                float2 cp = p * _CausticScale + _FlowDir.xy * _FlowDir.z * t * 0.12 + n.xz * 0.6;
                float c = caustic(cp, t * 0.9) * 0.75 + caustic(mul(rot(1.1), cp) * 1.7 + 7.3, -t * 1.2) * 0.35;
                c *= 0.08 + 0.92 * saturate(trans * 1.8);
                c *= 0.25 + 0.75 * smoothstep(0.35, 0.7, fbm(p * 0.045 + _FlowDir.xy * t * 0.02)); // manchas: sem grade de células uniforme
                col += _CausticColor.rgb * c * 0.42 + _ShallowColor.rgb * _Glow * (0.4 + 0.6 * h0);
                // espuma nas margens (borda rasa), quebrada por ruído e fluxo
                float fn = fbm(p * 0.9 + _FlowDir.xy * t * 0.4);
                float foam = saturate(1 - depth / _FoamDepth) * smoothstep(0.35, 0.75, fn + saturate(1 - depth / (_FoamDepth * 0.35)) * 0.6);
                col = lerp(col, _FoamColor.rgb * 1.2, foam * 0.85);
                // céu/fresnel + sol — o reflexo do céu crepuscular é convertido para luminância tingida de esmeralda
                // (o céu roxo deixava o rio azulado de longe, onde o fresnel domina)
                float3 vdir = GetWorldSpaceNormalizeViewDir(i.posWS);
                float fres = pow(1 - saturate(dot(n, vdir)), 4) * 0.85 + 0.03;
                half3 sky = GlossyEnvironmentReflection(reflect(-vdir, n), 0.05, 1);
                half skyL = dot(sky, half3(0.3, 0.59, 0.11));
                half3 refl = lerp(skyL * _EmeraldTint.rgb * 1.6, sky, 0.18);
                Light L = GetMainLight(TransformWorldToShadowCoord(i.posWS));
                float spec = pow(saturate(dot(n, normalize(L.direction + vdir))), 220) * 6 * L.shadowAttenuation;
                col = lerp(col, refl, fres * 0.35) + L.color * spec;
                // longe: o corpo do rio converge para esmeralda (média das cáusticas + cor rasa), sem perder o brilho
                float far = saturate((surfZ - 35) / 180);
                col = lerp(col, _EmeraldTint.rgb * (0.35 + _Glow) + _CausticColor.rgb * 0.05, far * 0.55);
                // trava de matiz: verde sempre domina o azul (esmeralda, nunca ciano)
                col.b = min(col.b, col.g * 0.72);
                half3 fogged = MixFog(col, i.fog);
                col = lerp(fogged, col, 0.28 * far);
                col.b = min(col.b, max(col.g * 0.85, fogged.b * 0.6));
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
