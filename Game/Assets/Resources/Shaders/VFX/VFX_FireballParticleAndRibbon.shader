Shader "PlanetDiscover/VFX/FireballParticleAndRibbon"
{
    // Shader procedural HDR unificado (100% em Resources/ -> entra no build) para toda a suíte VFX + UI-UX da Bola de Fogo:
    //   _Mode = 0 : Língua de Fogo / Pluma de Chama (partículas com FBM 3D e gradiente térmico branco-ouro -> laranja -> carmesim)
    //   _Mode = 1 : Fagulha / Brasa Esticada Incandescente (núcleo branco + halo quente + cintilação)
    //   _Mode = 2 : Fumaça Vulcânica Escura / Fuligem (contraste AAA atrás do fogo + leve brasa interna)
    //   _Mode = 3 : Rastro Cometa Flamejante (TrailRenderer com UV-scroll turbulento e afinamento suave na cauda)
    //   _Mode = 4 : UI-UX de Solo — Telegraph de Alerta (anel giratório + preenchimento progressivo _FillProgress) ou Marca de Lava Rachada (_ScorchMode=1)
    Properties
    {
        [HDR] _HotColor ("Hot Core HDR", Color) = (3.4, 2.7, 1.25, 1.0)
        [HDR] _MidColor ("Mid Flame HDR", Color) = (2.2, 0.62, 0.08, 1.0)
        [HDR] _CoolColor ("Cool Edge / Smoke Color", Color) = (0.55, 0.06, 0.02, 1.0)
        _Intensity ("Emission Intensity", Float) = 1.25
        _Mode ("Mode (0=Flame, 1=Spark, 2=Smoke, 3=Trail, 4=GroundUI)", Float) = 0.0
        _Additive ("Additive Weight (1=Glow, 0=OpaqueSmoke)", Range(0.0, 1.0)) = 0.85
        _NoiseScale ("Noise Scale", Float) = 2.4
        _NoiseSpeed ("Noise Speed", Float) = 3.2
        _FillProgress ("Ground Telegraph Fill / Scorch Heat", Range(0.0, 1.0)) = 0.5
        _ScorchMode ("Ground Mode (0=TelegraphRing, 1=LavaScorch)", Float) = 0.0
        _Alpha ("Global Alpha", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "FireballParticleAndRibbon"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _HotColor;
                half4 _MidColor;
                half4 _CoolColor;
                float _Intensity;
                float _Mode;
                float _Additive;
                float _NoiseScale;
                float _NoiseSpeed;
                float _FillProgress;
                float _ScorchMode;
                float _Alpha;
            CBUFFER_END

            float hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float vnoise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash12(i);
                float b = hash12(i + float2(1, 0));
                float c = hash12(i + float2(0, 1));
                float d = hash12(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm2(float2 p)
            {
                float a = 0.5;
                float s = 0.0;
                for (int k = 0; k < 3; k++)
                {
                    s += a * vnoise2(p);
                    p = p * 2.04 + float2(3.1, 7.7);
                    a *= 0.5;
                }
                return s / 0.875;
            }

            float vnoise3(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = hash13(i);
                float n100 = hash13(i + float3(1, 0, 0));
                float n010 = hash13(i + float3(0, 1, 0));
                float n110 = hash13(i + float3(1, 1, 0));
                float n001 = hash13(i + float3(0, 0, 1));
                float n101 = hash13(i + float3(1, 0, 1));
                float n011 = hash13(i + float3(0, 1, 1));
                float n111 = hash13(i + float3(1, 1, 1));
                return lerp(
                    lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                    lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y),
                    f.z);
            }

            float fbm3(float3 p)
            {
                float a = 0.5;
                float s = 0.0;
                for (int k = 0; k < 3; k++)
                {
                    s += a * vnoise3(p);
                    p = p * 2.05 + float3(1.9, 6.4, 3.7);
                    a *= 0.5;
                }
                return s / 0.875;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vp = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = vp.positionCS;
                OUT.positionWS = vp.positionWS;
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y;
                float2 centered = IN.uv * 2.0 - 1.0;
                float r2 = dot(centered, centered);
                float r = sqrt(r2);

                float a = 0.0;
                float3 col = float3(1.0, 0.5, 0.1);
                float additive = _Additive;

                if (_Mode < 0.5)
                {
                    // MODE 0: PLUMA / LÍNGUA DE FOGO TURBULENTA
                    float disk = exp(-r2 * 2.6) * saturate(1.0 - r2);
                    float3 q = IN.positionWS * _NoiseScale + float3(0.0, -t * _NoiseSpeed, t * 0.7);
                    float n = fbm3(q);
                    float flameShape = smoothstep(0.16, 0.88, disk * (0.55 + 0.95 * n));
                    float heat = saturate(flameShape * 0.78 + n * 0.32);
                    col = lerp(_CoolColor.rgb, _MidColor.rgb, smoothstep(0.08, 0.52, heat));
                    col = lerp(col, _HotColor.rgb, smoothstep(0.58, 0.95, heat));
                    a = flameShape * IN.color.a * _Alpha;
                }
                else if (_Mode < 1.5)
                {
                    // MODE 1: FAGULHA / BRASA INCANDESCENTE
                    float core = exp(-r2 * 22.0);
                    float halo = exp(-r2 * 4.2) * 0.45;
                    float seed = hash13(floor(IN.positionWS * 4.0));
                    float tw = 0.72 + 0.28 * sin(t * (12.0 + seed * 14.0) + seed * 37.0);
                    a = saturate(core + halo) * tw * IN.color.a * _Alpha;
                    col = lerp(_MidColor.rgb, _HotColor.rgb, saturate(core * 1.4));
                }
                else if (_Mode < 2.5)
                {
                    // MODE 2: FUMAÇA VULCÂNICA ESCURA + LEVE BRASA INTERNA
                    float disk = exp(-r2 * 2.1) * saturate(1.0 - r2);
                    float3 q = IN.positionWS * (_NoiseScale * 0.75) + float3(0.0, -t * (_NoiseSpeed * 0.35), 0.0);
                    float n = fbm3(q);
                    float puff = disk * smoothstep(0.18, 0.85, n);
                    // Miolo da fumaça recebe leve iluminação laranja da bola de fogo
                    float emberBounce = saturate(disk * 0.55 * n);
                    col = lerp(_CoolColor.rgb, _MidColor.rgb * 0.35, emberBounce);
                    a = saturate(puff * 0.85) * IN.color.a * _Alpha;
                    additive = 0.0;
                }
                else if (_Mode < 3.5)
                {
                    // MODE 3: RASTRO COMETA (TrailRenderer: uv.x = 0 cabeça -> 1 ponta da cauda; uv.y = 0..1 largura)
                    float along = saturate(IN.uv.x);
                    float across = abs(IN.uv.y * 2.0 - 1.0);
                    float n1 = fbm2(float2(along * 4.5 - t * _NoiseSpeed * 2.4, IN.uv.y * 3.0));
                    float n2 = fbm2(float2(along * 9.0 - t * _NoiseSpeed * 3.6, IN.uv.y * 5.2 + 1.7));
                    float turb = saturate(n1 * 0.65 + n2 * 0.45);

                    // Largura afinando e ondulando com línguas de fogo ao longo da cauda
                    float edgeDist = across + (turb - 0.5) * (0.28 + 0.55 * along);
                    float widthMask = 1.0 - smoothstep(0.12, 0.92 - along * 0.25, edgeDist);
                    float lengthFade = pow(1.0 - along, 1.25) * smoothstep(0.0, 0.06, along);
                    float flameMask = saturate(widthMask * lengthFade * (0.62 + 0.75 * turb));

                    float heat = saturate((1.0 - along * 0.85) * (1.0 - across * 0.55) + turb * 0.28);
                    col = lerp(_CoolColor.rgb, _MidColor.rgb, smoothstep(0.12, 0.54, heat));
                    col = lerp(col, _HotColor.rgb, smoothstep(0.62, 0.96, heat));
                    a = flameMask * IN.color.a * _Alpha;
                }
                else
                {
                    // MODE 4: UI-UX DE SOLO (Telegraph de Alerta ou Cratera/Scorch de Magma)
                    float radialClip = 1.0 - smoothstep(0.94, 1.0, r);
                    if (_ScorchMode < 0.5)
                    {
                        // TELEGRAPH ARPG DE ALTA LEITURA:
                        // - Aro externo nítido e pulsante + segmentos rúnicos girando + preenchimento radial (_FillProgress)
                        float ang = atan2(centered.y, centered.x);
                        float outerRing = smoothstep(0.80, 0.89, r) * (1.0 - smoothstep(0.91, 0.98, r));
                        float ticks = smoothstep(0.35, 0.65, sin(ang * 8.0 + t * 5.5));
                        float innerRing = smoothstep(0.56, 0.60, r) * (1.0 - smoothstep(0.62, 0.66, r)) * (0.35 + 0.65 * ticks);

                        // Onda de preenchimento que avança do centro até a borda conforme a bola de fogo se aproxima!
                        float fillRadius = max(0.05, _FillProgress * 0.92);
                        float fillArea = (1.0 - smoothstep(fillRadius - 0.06, fillRadius + 0.02, r)) * (0.14 + 0.22 * _FillProgress);
                        float fillWave = smoothstep(fillRadius - 0.10, fillRadius - 0.01, r) * (1.0 - smoothstep(fillRadius, fillRadius + 0.04, r));

                        float pulse = 0.86 + 0.14 * sin(t * 16.0);
                        float mask = saturate((outerRing * 1.15 + innerRing * 0.55 + fillArea + fillWave * 0.95) * radialClip * pulse);
                        col = lerp(_CoolColor.rgb, _MidColor.rgb, saturate(outerRing + fillWave));
                        col = lerp(col, _HotColor.rgb, saturate(fillWave * 0.85 + outerRing * _FillProgress * 0.55));
                        a = mask * IN.color.a * _Alpha;
                    }
                    else
                    {
                        // MARCA DE IMPACTO / RACHADURA DE LAVA FUMEGANTE NO SOLO
                        float n1 = fbm2(IN.uv * 6.5);
                        float n2 = fbm2(IN.uv * 13.0 + float2(4.2, 1.9));
                        float ridge = 1.0 - abs(n1 * 2.0 - 1.0);
                        float cracks = pow(saturate(ridge), 3.6) * (0.65 + 0.55 * n2);
                        float centerGlow = exp(-r2 * 3.8);
                        float scorch = saturate((cracks * 1.25 + centerGlow * 0.65) * radialClip);

                        float heat = saturate(scorch * _FillProgress * 1.35);
                        col = lerp(_CoolColor.rgb, _MidColor.rgb, smoothstep(0.15, 0.55, heat));
                        col = lerp(col, _HotColor.rgb, smoothstep(0.60, 0.96, heat));
                        a = saturate(scorch * _FillProgress) * IN.color.a * _Alpha;
                    }
                }

                float3 rgb = col * IN.color.rgb * _Intensity * a;
                return half4(rgb, a * (1.0 - additive));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
