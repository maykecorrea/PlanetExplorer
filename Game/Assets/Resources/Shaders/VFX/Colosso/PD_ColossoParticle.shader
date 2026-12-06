// fx/colosso-power-aaa — partículas/malhas do Especial do Colosso (aditivo ou fumaça), saída PRÉ-MULTIPLICADA.
//  _Shape 0 = textura (Flow: impacto, preto = vazio)  1 = brilho macio  2 = anel de choque (uv.y 0 dentro .. 1 borda)
//         3 = faísca alongada  4 = poeira/fumaça (use _DstBlend = OneMinusSrcAlpha)  5 = raio (LineRenderer, uv.y = largura)
//         6 = estouro procedural (raios estelares)  7 = halo anel (centro oco)
//         8 = sequência do impacto (10, 11, 11b, 12) com crossfade, giro e recorte em 7,5 m
// Partículas macias pela profundidade da cena (_SoftDist) para não cortar no chão.
Shader "PlanetDiscover/VFX/ColossoParticle"
{
    Properties
    {
        _MainTex ("Textura (Flow)", 2D) = "black" {}
        [HDR] _TintColor ("Cor (HDR)", Color) = (3.0, 0.4, 2.4, 1)
        _Shape ("Forma", Float) = 1
        _SoftDist ("Partícula macia (m)", Float) = 0.6
        _Fade ("Fade", Range(0, 1)) = 1
        _Progress ("Progresso (anel/estouro)", Range(0, 1)) = 0
        _Seed ("Semente", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 1
        _BurstTex0 ("Burst 10 small", 2D) = "black" {}
        _BurstTex1 ("Burst 11 mid", 2D) = "black" {}
        _BurstTex2 ("Burst 11b prefull", 2D) = "black" {}
        _BurstTex3 ("Burst 12 full (recorte 7,5 m)", 2D) = "black" {}
        _BurstAge ("Idade do estouro (s)", Float) = 0
        _BurstSpin ("Giro da espiral (rad)", Float) = 0
        _UseBurstSeq ("Usar sequência 10-11-11b-12", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+30" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "ColossoParticle"
            Tags { "LightMode" = "UniversalForward" }
            Blend One [_DstBlend]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "ColossoVfxCommon.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_BurstTex0); SAMPLER(sampler_BurstTex0);
            TEXTURE2D(_BurstTex1); SAMPLER(sampler_BurstTex1);
            TEXTURE2D(_BurstTex2); SAMPLER(sampler_BurstTex2);
            TEXTURE2D(_BurstTex3); SAMPLER(sampler_BurstTex3);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; half4 _TintColor; float _Shape; float _SoftDist; float _Fade; float _Progress; float _Seed; float _DstBlend;
                float _BurstAge; float _BurstSpin; float _UseBurstSeq;
            CBUFFER_END

            struct Attr { float4 positionOS : POSITION; float4 uv : TEXCOORD0; half4 color : COLOR; };
            struct Vary { float4 positionCS : SV_POSITION; float4 uv : TEXCOORD0; half4 color : COLOR; float4 sp : TEXCOORD1; float3 w : TEXCOORD2; };

            Vary vert(Attr i)
            {
                Vary o;
                o.w = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.w);
                o.uv = i.uv; o.color = i.color;
                o.sp = ComputeScreenPos(o.positionCS);
                return o;
            }

            half4 frag(Vary i) : SV_Target
            {
                float t = _ColossoVfxTime;
                float2 uv = i.uv.xy;
                float2 q = uv * 2.0 - 1.0;
                float r = length(q);
                half3 col = (half3)_TintColor.rgb * i.color.rgb;
                float a = 0;
                float smoke = 0;
                if (_Shape < 0.5)
                {
                    half3 tc = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                    a = saturate(CLuma(tc) * 1.4) * (1.0 - smoothstep(0.85, 1.0, r));
                    col = (half3)CTonemapHue((float3)(col * (tc * 1.15 + 0.08)), 1.40);
                }
                else if (_Shape < 1.5) { a = exp(-r * r * 4.5) * (1.0 - smoothstep(0.8, 1.0, r)); }
                else if (_Shape < 2.5)
                {
                    // anel FINO na borda que se expande e some — sem preenchimento de disco
                    float y = uv.y;
                    float brk = CFbm2(float2(uv.x * 46.0 + _Seed * 3.0, _Progress * 3.0));
                    float lead = pow(saturate(y), 5.0) * smoothstep(1.0, 0.82, y);
                    a = lead * (0.55 + 0.55 * brk);
                    col = lerp((half3)_TintColor.rgb * 0.45h, (half3)_TintColor.rgb, (half)lead);
                }
                else if (_Shape < 3.5)
                {
                    float2 s = float2(q.x, q.y * 3.2);
                    a = exp(-dot(s, s) * 3.0) + exp(-dot(s, s) * 20.0);
                    col *= 1.0 + exp(-dot(s, s) * 20.0) * 2.0;
                }
                else if (_Shape < 4.5)
                {
                    float n = CFbm2(uv * 3.0 + float2(_Seed * 7.1 + i.uv.z * 13.0, t * 0.12));
                    a = saturate((1.0 - smoothstep(0.25, 1.0, r)) * (n * 1.6 - 0.25));
                    smoke = 1;
                }
                else if (_Shape < 5.5)
                {
                    float d = abs(uv.y - 0.5) * 2.0;
                    a = saturate(CLine(d, 0.22) * 1.4 + exp(-d * 3.5) * 0.45);
                    col *= 1.0 + CLine(d, 0.12) * 2.5;
                }
                else if (_Shape < 6.5)
                {
                    float ang = atan2(q.y, q.x);
                    float rays = pow(CNoise2(float2(ang * 7.0 + _Seed * 11.0, 0.5)), 3.0) * 1.6 + pow(CNoise2(float2(ang * 19.0, _Seed + 4.0)), 6.0);
                    float front = lerp(0.15, 1.0, _Progress);
                    a = saturate(rays * (1.0 - smoothstep(front * 0.55, front, r)) + exp(-r * r * 9.0) * 1.2) * (1.0 - smoothstep(0.92, 1.0, r));
                    col *= 1.0 + exp(-r * r * 12.0) * 2.0;
                }
                else if (_Shape < 7.5)
                {
                    // 7 = halo do núcleo: anel, centro oco para não estourar branco por cima do plasma
                    a = exp(-r * r * 3.0) * smoothstep(0.0, 0.42, r) * (1.0 - smoothstep(0.78, 1.0, r));
                }
                else
                {
                    // 8 = sequência 10 → 11 → 11b → 12, crossfade, giro leve, recorte circular em 7,5 m
                    float2 c = uv - 0.5;
                    float cs = cos(_BurstSpin), sn = sin(_BurstSpin);
                    float2 ru = float2(cs * c.x - sn * c.y, sn * c.x + cs * c.y) + 0.5;
                    float rr = length(c) * 2.0; // 1 = borda do quad (= raio de dano)
                    float clipR = 1.0 - smoothstep(0.92, 1.0, rr); // fade dos raios na 12, sem passar de 7,5 m
                    float age = _BurstAge;
                    float w0 = smoothstep(0.00, 0.04, age) * (1.0 - smoothstep(0.08, 0.16, age));
                    float w1 = smoothstep(0.06, 0.12, age) * (1.0 - smoothstep(0.16, 0.26, age));
                    float w2 = smoothstep(0.14, 0.22, age) * (1.0 - smoothstep(0.26, 0.36, age));
                    float w3 = smoothstep(0.24, 0.32, age) * (1.0 - smoothstep(0.40, 0.55, age));
                    half4 t0 = SAMPLE_TEXTURE2D(_BurstTex0, sampler_BurstTex0, ru);
                    half4 t1 = SAMPLE_TEXTURE2D(_BurstTex1, sampler_BurstTex1, ru);
                    half4 t2 = SAMPLE_TEXTURE2D(_BurstTex2, sampler_BurstTex2, ru);
                    half4 t3 = SAMPLE_TEXTURE2D(_BurstTex3, sampler_BurstTex3, ru);
                    half3 add = t0.rgb * t0.a * w0 + t1.rgb * t1.a * w1 + t2.rgb * t2.a * w2 + t3.rgb * t3.a * w3;
                    add *= clipR;
                    a = saturate(CLuma(add) * 1.6) * clipR;
                    // faixa de valor: núcleo rosa-claro bem no centro, meios magenta, borda violeta/azul profunda
                    half3 hot = half3(1.55h, 0.90h, 1.15h);
                    half3 mid = (half3)_TintColor.rgb;
                    half3 rim = half3(0.20h, 0.08h, 0.55h);
                    half3 deep = half3(0.07h, 0.08h, 0.28h);
                    float coreW = exp(-rr * rr * 22.0);
                    half3 grade = (half3)lerp((float3)deep, lerp((float3)rim, (float3)mid, saturate(1.15 - rr)), saturate(1.35 - rr));
                    grade = lerp(grade, hot, (half)coreW);
                    col = (half3)CTonemapHue((float3)(grade * i.color.rgb * (add * 1.10 + 0.02)), 1.40);
                }

                // partícula macia
                float2 suv = i.sp.xy / max(1e-4, i.sp.w);
                float sceneZ = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float soft = _SoftDist > 0.001 ? saturate((sceneZ - i.sp.w) / _SoftDist) : 1.0;
                a *= soft * i.color.a * _Fade;
                if (smoke > 0.5) return half4(col * a, a);       // fumaça: alpha-blend pré-multiplicado
                return half4(col * a, 0);                        // aditivo
            }
            ENDHLSL
        }
    }
    FallBack Off
}
