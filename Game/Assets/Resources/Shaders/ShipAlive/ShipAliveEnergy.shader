Shader "PlanetDiscover/ShipAlive/Energy"
{
    // Energia aditiva procedural da "Nave Viva" (sem texturas): fitas/feixes que fluem, cascas de vidro com fresnel,
    // pontos suaves de partícula e anéis de piso com pulsos em órbita. Tempo global _PDShipTime (capturas determinísticas).
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.3, 1.6, 2.4, 1)
        [HDR] _Color2 ("Color 2 (peaks)", Color) = (1.6, 2.6, 3.2, 1)
        _Mode ("Mode 0=flow 1=softdot 2=polar rings 3=glass shell", Float) = 0
        _Speed ("Flow speed", Float) = 1.2
        _Freq ("Band frequency", Float) = 3
        _Sharp ("Band sharpness", Float) = 3
        _Base ("Base level", Range(0,1)) = 0.25
        _EdgeFade ("Edge fade (across)", Range(0,1)) = 1
        _EndFade ("End fade (along)", Range(0,0.5)) = 0.12
        _FresnelPow ("Fresnel power", Float) = 2.5
        _Noise ("Noise amount", Range(0,1)) = 0.35
        _Alpha ("Alpha", Range(0,2)) = 1
        _Phase ("Phase", Float) = 0
        _Rings ("Polar: ring radii (0..1)", Vector) = (0.62, 0.88, 0.96, 0)
        _RingWidth ("Polar: ring width", Float) = 0.012
        _Comets ("Polar: comets per ring", Float) = 3
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "ShipAliveEnergy"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionHCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 viewDirWS : TEXCOORD1; float2 uv : TEXCOORD2; half4 color : COLOR; };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half4 _Color2;
                float _Mode; float _Speed; float _Freq; float _Sharp; float _Base; float _EdgeFade; float _EndFade;
                float _FresnelPow; float _Noise; float _Alpha; float _Phase; float4 _Rings; float _RingWidth; float _Comets;
            CBUFFER_END
            float _PDShipTime;

            float hash11(float p) { p = frac(p * 0.1031); p *= p + 33.33; p *= p + p; return frac(p); }
            float vnoise(float x) { float i = floor(x); float f = frac(x); f = f * f * (3.0 - 2.0 * f); return lerp(hash11(i), hash11(i + 1.0), f); }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.uv = IN.uv;
                // Em D3D11, malhas sem stream COLOR chegam como (0,0,0,1); partículas usam branco com alpha 0..1.
                half sumRgb = IN.color.r + IN.color.g + IN.color.b;
                OUT.color = (sumRgb < 0.001h) ? half4(1.0h, 1.0h, 1.0h, 1.0h) : IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _PDShipTime + _Phase;
                float2 uv = IN.uv;
                half3 rgb; half a;
                if (_Mode > 2.5)
                {
                    // casca de vidro: fresnel + faixas verticais lentas que sobem (refração "viva")
                    float3 n = normalize(IN.normalWS); float3 v = normalize(IN.viewDirWS);
                    half fr = pow(saturate(1.0 - abs(dot(n, v))), _FresnelPow);
                    float bands = pow(0.5 + 0.5 * sin((uv.y * _Freq - t * _Speed) * 6.2831 + vnoise(uv.x * 9.0 + t * 0.3) * 3.0), _Sharp);
                    float caust = vnoise(uv.x * 23.0 + t * 0.7) * vnoise(uv.y * 11.0 - t * 1.3);
                    half m = saturate(fr * 0.9 + bands * (0.18 + 0.5 * fr) + caust * _Noise * 0.5);
                    float ends = smoothstep(0.0, _EndFade + 1e-4, uv.y) * smoothstep(0.0, _EndFade + 1e-4, 1.0 - uv.y);
                    rgb = lerp(_Color.rgb, _Color2.rgb, bands * fr);
                    a = m * ends;
                }
                else if (_Mode > 1.5)
                {
                    // anéis polares com cometas de luz girando (piso/trim)
                    float2 p = uv * 2.0 - 1.0;
                    float r = length(p);
                    float ang = atan2(p.y, p.x) / 6.2831 + 0.5;
                    half acc = 0;
                    [unroll] for (int k = 0; k < 3; k++)
                    {
                        float rr = _Rings[k];
                        if (rr <= 0.001) continue;
                        float ring = saturate(1.0 - abs(r - rr) / _RingWidth);
                        ring = ring * ring;
                        float dir = (k % 2 == 0) ? 1.0 : -1.0;
                        float c = frac(ang * _Comets - t * _Speed * dir * (0.6 + 0.2 * k) + k * 0.37);
                        float comet = pow(c, _Sharp * 4.0) ;
                        acc += ring * (_Base + comet * 2.2);
                    }
                    rgb = lerp(_Color.rgb, _Color2.rgb, saturate(acc - _Base));
                    a = saturate(acc) * smoothstep(1.0, 0.97, r);
                }
                else if (_Mode > 0.5)
                {
                    // ponto suave (partículas / brilho de núcleo)
                    float2 p = uv * 2.0 - 1.0;
                    float d = saturate(1.0 - dot(p, p));
                    a = d * d;
                    rgb = lerp(_Color.rgb, _Color2.rgb, d * d * d);
                }
                else
                {
                    // fluxo ao longo de uv.x (LineRenderer/fitas): pulsos que viajam + ruído elétrico
                    float along = uv.x;
                    float across = uv.y;
                    float nz = vnoise(along * 17.0 - t * 6.0) * _Noise;
                    float bands = pow(0.5 + 0.5 * sin((along * _Freq - t * _Speed) * 6.2831 + nz * 4.0), _Sharp);
                    float edge = lerp(1.0, saturate(1.0 - abs(across * 2.0 - 1.0)), _EdgeFade);
                    edge = edge * edge;
                    float ends = smoothstep(0.0, _EndFade + 1e-4, along) * smoothstep(0.0, _EndFade + 1e-4, 1.0 - along);
                    half m = (_Base + bands) * edge * ends;
                    rgb = lerp(_Color.rgb, _Color2.rgb, saturate(bands * edge));
                    a = saturate(m);
                }
                return half4(rgb * IN.color.rgb, saturate(a * _Alpha * _Color.a * IN.color.a));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
