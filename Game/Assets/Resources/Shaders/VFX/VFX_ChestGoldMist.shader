Shader "PlanetDiscover/VFX/ChestGoldMist"
{
    // Névoa dourada / fagulhas do baú aberto. 100% procedural (sem textura): partícula macia com volutas
    // de ruído em espaço de mundo (a névoa "rola" enquanto sobe) e fagulha com núcleo quente + halo.
    // Cor HDR (bloom) = cor do vértice da partícula × _Tint × _Intensity. Mistura pré-multiplicada com
    // _Additive (1 = brilho puro, 0 = névoa opaca leve). Fica em Resources/ → entra no build.
    Properties
    {
        [HDR] _Tint ("Tint (HDR)", Color) = (1.0, 0.72, 0.30, 1.0)
        _Intensity ("Intensity", Float) = 1.0
        _Kind ("Kind (0 = mist, 1 = spark)", Float) = 0
        _Additive ("Additive amount", Range(0, 1)) = 0.65
        _NoiseScale ("Wisp noise scale (world)", Float) = 1.35
        _NoiseSpeed ("Wisp noise speed", Float) = 0.22
        _Softness ("Edge softness", Float) = 1.8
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
            Name "ChestGoldMist"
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
                half4 _Tint;
                float _Intensity;
                float _Kind;
                float _Additive;
                float _NoiseScale;
                float _NoiseSpeed;
                float _Softness;
            CBUFFER_END

            float hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float vnoise(float3 p)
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
                return lerp(lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                            lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y), f.z);
            }

            float fbm(float3 p)
            {
                float a = 0.5, s = 0.0;
                for (int k = 0; k < 3; k++)
                {
                    s += a * vnoise(p);
                    p = p * 2.03 + float3(1.7, 9.2, 3.1);
                    a *= 0.5;
                }
                return s / 0.875;
            }

            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionHCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.color = i.color;
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 d = i.uv * 2.0 - 1.0;
                float r2 = dot(d, d);
                float t = _Time.y;
                float a;
                float3 col;

                if (_Kind < 0.5)
                {
                    // Névoa: disco gaussiano + volutas fbm em espaço de mundo que sobem e se torcem devagar.
                    float disk = exp(-r2 * _Softness * 1.6);
                    disk *= saturate(1.0 - r2);
                    float3 q = i.positionWS * _NoiseScale + float3(0.0, -t * _NoiseSpeed, t * _NoiseSpeed * 0.35);
                    float n = fbm(q);
                    float wisps = smoothstep(0.28, 0.82, n);
                    a = disk * lerp(0.25, 1.0, wisps);
                    // miolo levemente mais quente/claro
                    col = lerp(float3(1.0, 0.86, 0.55), float3(1.0, 1.0, 1.0), disk * wisps * 0.35);
                }
                else
                {
                    // Fagulha: núcleo quente + halo, cintilando por partícula (hash da posição).
                    float core = exp(-r2 * 26.0);
                    float halo = exp(-r2 * 4.5) * 0.38;
                    float seed = hash13(floor(i.positionWS * 3.0));
                    float tw = 0.65 + 0.35 * sin(t * (7.0 + seed * 9.0) + seed * 40.0);
                    a = saturate(core + halo) * tw;
                    col = lerp(float3(1.0, 0.78, 0.40), float3(1.0, 0.97, 0.85), core);
                }

                a *= i.color.a;
                float3 rgb = col * i.color.rgb * _Tint.rgb * _Intensity * a;
                // pré-multiplicado: _Additive = 1 → só soma luz (brilho); 0 → cobre como névoa
                return half4(rgb, a * (1.0 - _Additive));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
