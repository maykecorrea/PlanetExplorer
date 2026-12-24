// Planet Discover · Khar-Dûn · Folhagem de arbustos secos do deserto (Zona A).
// Cartões de folhas com textura alpha-cutout (atlas gerado proceduralmente) + galhos com textura de casca; desenhado por
// KharDunZoneAVegetation (GPU instancing). Dupla face; vento sutil por vértice (A da cor de vértice = rigidez, 0 base .. 1 ponta);
// borda suave por alpha-to-coverage (MSAA ligado) ou clip duro (MSAA desligado); translucidez leve contra o sol;
// normais "dobradas" da copa (leaf) dão sombreado macio; sombra e depth recortam pelo mesmo alpha (sem triângulos sólidos).
Shader "PlanetDiscover/KharDun/DesertFoliage"
{
    Properties
    {
        [MainTexture] _MainTex("Atlas de folhas / casca (RGBA)", 2D) = "white" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
        _TintGain("Ganho da cor de vértice", Float) = 1.25
        _Cutoff("Alpha cutoff", Range(0,1)) = 0.5
        [Toggle] _BackNormalFlip("Inverte normal no verso (galho=1, folha=0)", Float) = 0
        _WindStrength("Vento: amplitude (m)", Float) = 0.07
        _WindSpeed("Vento: velocidade", Float) = 1.25
        _WindScale("Vento: escala das rajadas (m)", Float) = 9
        _Translucency("Translucidez contra o sol", Range(0,1)) = 0.5
        _Wrap("Wrap da luz", Range(0,1)) = 0.5
        _AOBase("Escurece so a base (AO)", Range(0,1)) = 0.5
        _LodFade("LOD fade (inStart, inEnd, outStart, outEnd) m", Vector) = (-100,-99,100000,100001)
        _FadeStart("Some a partir de (m)", Float) = 95
        _FadeEnd("Sumiu em (m)", Float) = 120
        [HideInInspector] _AlphaToMask("AlphaToMask", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        LOD 200
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _BaseColor;
            half _TintGain;
            half _Cutoff;
            half _BackNormalFlip;
            float _WindStrength;
            float _WindSpeed;
            float _WindScale;
            half _Translucency;
            half _Wrap;
            half _AOBase;
            float _FadeStart;
            float _FadeEnd;
            float4 _LodFade;
        CBUFFER_END

        // vento sutil: rajada lenta em 2 escalas + tremor curto; so as pontas (rigidez^2) se mexem
        float3 WindOffset(float3 posWS, half stiff)
        {
            float t = _Time.y * _WindSpeed;
            float gust = sin(posWS.x / _WindScale * 6.283 + t) * 0.6 + sin(posWS.z / (_WindScale * 1.7) * 6.283 + t * 1.37) * 0.4;
            float flutter = sin(t * 3.7 + posWS.x * 2.3 + posWS.z * 1.9) * 0.22;
            float a = (gust * 0.75 + flutter + 0.30) * _WindStrength * stiff * stiff;
            return float3(a * 0.8, -abs(a) * 0.20, a * 0.6);
        }

        // some com a distancia por dither (sem alpha blend)
        half DitherFade(float4 positionCS, float3 posWS)
        {
            float d = distance(posWS, _WorldSpaceCameraPos);
            half f = saturate((_FadeEnd - d) / max(0.01, _FadeEnd - _FadeStart));
            float2 p = floor(positionCS.xy);
            half dither = frac(52.9829189 * frac(dot(p, float2(0.06711056, 0.00583715))));
            return f - dither;
        }

        // cross-fade de LOD por dither: visibilidade (entra, sai) pela distancia da ORIGEM da instancia ate a camera.
        // O LOD que entra usa o ruido invertido, entao os dois se completam sem buraco nem sobreposicao.
        half2 LodVis(float3 originWS)
        {
            float d = distance(originWS, _WorldSpaceCameraPos);
            half vin = saturate((d - _LodFade.x) / max(0.01, _LodFade.y - _LodFade.x));
            half vout = 1.0h - saturate((d - _LodFade.z) / max(0.01, _LodFade.w - _LodFade.z));
            return half2(vin, vout);
        }
        half DitherNoise(float4 positionCS)
        {
            float2 p = floor(positionCS.xy);
            return frac(52.9829189 * frac(dot(p, float2(0.06711056, 0.00583715))));
        }
        void LodClip(half2 vis, float4 positionCS)
        {
            half n = DitherNoise(positionCS);
            clip(vis.x - (1.0h - n));   // entrando: ruido invertido
            clip(vis.y - n);            // saindo
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            AlphaToMask [_AlphaToMask]
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_local_fragment _ _ALPHATOCOVERAGE
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half4  color      : TEXCOORD2;
                float2 uv         : TEXCOORD3;
                half   fogFactor  : TEXCOORD4;
                half2  lodVis     : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                ws += WindOffset(ws, v.color.a);
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                o.lodVis = LodVis(TransformObjectToWorld(float3(0, 0, 0)));
                return o;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                clip(DitherFade(i.positionCS, i.positionWS));
                LodClip(i.lodVis, i.positionCS);
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half outAlpha = 1.0h;
            #if defined(_ALPHATOCOVERAGE)
                // borda suave: alfa afiado em torno do cutoff, resolvido pelo MSAA
                outAlpha = saturate((tex.a - _Cutoff) / max(fwidth(tex.a), 0.0001h) + 0.5h);
                clip(tex.a - _Cutoff * 0.35h);
            #else
                clip(tex.a - _Cutoff);
            #endif
                half3 N = normalize(i.normalWS);
                N *= (_BackNormalFlip > 0.5h) ? (front ? 1.0h : -1.0h) : 1.0h;
                half3 albedo = tex.rgb * (i.color.rgb * _TintGain) * _BaseColor.rgb;
                half ao = lerp(1.0h - _AOBase, 1.0h, saturate(i.color.a * 4.0h));
            #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                float4 sc = TransformWorldToShadowCoord(i.positionWS);
            #else
                float4 sc = float4(0,0,0,0);
            #endif
                Light L = GetMainLight(sc);
                half ndl = saturate((dot(N, L.direction) + _Wrap) / (1.0h + _Wrap));
                half back = saturate(dot(-N, L.direction)) * _Translucency * 0.45h;         // luz atravessando a folha
                half3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half trans = pow(saturate(dot(V, -L.direction)), 3.0h) * _Translucency * 0.8h;
                half atten = L.shadowAttenuation * L.distanceAttenuation;
                half3 transTint = lerp(half3(1,1,1), half3(1.15h, 1.05h, 0.7h), _Translucency);
                half3 col = albedo * (L.color * (ndl + (back + trans) * transTint) * atten + SampleSH(half3(0, 1, 0)) * 1.05h) * ao;
            #if defined(_ADDITIONAL_LIGHTS)
                uint n = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                #endif
                LIGHT_LOOP_BEGIN(n)
                    Light a = GetAdditionalLight(lightIndex, i.positionWS);
                    half w = saturate((dot(N, a.direction) + 0.6h) / 1.6h);
                    col += albedo * a.color * a.distanceAttenuation * w * ao;
                LIGHT_LOOP_END
            #endif
                col = MixFog(col, i.fogFactor);
                return half4(col, outAlpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SVert
            #pragma fragment SFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V SVert(A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                ws += WindOffset(ws, v.color.a);
                float3 nws = TransformObjectToWorldNormal(v.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 ld = normalize(_LightPosition - ws);
            #else
                float3 ld = _LightDirection;
            #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, nws, ld));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = cs;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }
            half4 SFrag(V i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a - _Cutoff);   // so a folha projeta sombra, nunca o cartao inteiro
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DVert
            #pragma fragment DFrag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; half2 lodVis : TEXCOORD2; };
            V DVert(A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                ws += WindOffset(ws, v.color.a);
                o.positionWS = ws; o.positionCS = TransformWorldToHClip(ws);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.lodVis = LodVis(TransformObjectToWorld(float3(0, 0, 0)));
                return o;
            }
            half DFrag(V i) : SV_Target
            {
                clip(DitherFade(i.positionCS, i.positionWS));
                LodClip(i.lodVis, i.positionCS);
                clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
