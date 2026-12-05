Shader "PlanetDiscover/ShipAlive/Hologram"
{
    // Holograma aditivo ciano: linhas de varredura no espaço do mundo, flicker, aro fresnel e
    // modos procedurais (0=superfície, 1=disco galáctico com braços espirais e grade, 2=cone de projeção).
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.25, 1.4, 2.0, 1)
        [HDR] _RimColor ("Rim", Color) = (0.9, 2.4, 3.0, 1)
        _Mode ("Mode", Float) = 0
        _Alpha ("Alpha", Range(0,2)) = 0.8
        _ScanFreq ("Scanline frequency (per m)", Float) = 60
        _ScanSpeed ("Scanline speed", Float) = 0.6
        _Flicker ("Flicker amount", Range(0,1)) = 0.18
        _FresnelPow ("Fresnel power", Float) = 2.0
        _Arms ("Spiral arms", Float) = 3
        _Twist ("Spiral twist", Float) = 5.5
        _Spin ("Disc spin speed", Float) = 0.05
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "ShipAliveHologram"
            Blend SrcAlpha One
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionHCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 viewDirWS : TEXCOORD1; float2 uv : TEXCOORD2; float3 posWS : TEXCOORD3; half4 color : COLOR; };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half4 _RimColor; float _Mode; float _Alpha; float _ScanFreq; float _ScanSpeed; float _Flicker; float _FresnelPow;
                float _Arms; float _Twist; float _Spin;
            CBUFFER_END
            float _PDShipTime;

            float hash11(float p) { p = frac(p * 0.1031); p *= p + 33.33; p *= p + p; return frac(p); }
            float hash21(float2 p) { float3 p3 = frac(float3(p.xyx) * 0.1031); p3 += dot(p3, p3.yzx + 33.33); return frac((p3.x + p3.y) * p3.z); }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.posWS = posWS;
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _PDShipTime;
                // flicker global (degraus rápidos + queda rara)
                float fl = 1.0 - _Flicker * (0.35 * hash11(floor(t * 24.0)) + 0.65 * step(0.93, hash11(floor(t * 7.0) + 3.1)));
                float scan = 0.72 + 0.28 * sin((IN.posWS.y * _ScanFreq - t * _ScanSpeed * 10.0));
                float band = smoothstep(0.0, 0.05, frac(IN.posWS.y * 1.6 - t * 0.35)) * 0.25 + 0.75; // banda de varredura lenta
                half3 rgb; half a;
                if (_Mode > 1.5)
                {
                    // cone de projeção: mais forte embaixo, some no topo; raias verticais girando
                    float v = IN.uv.y;
                    float rays = 0.55 + 0.45 * sin(IN.uv.x * 6.2831 * 18.0 + t * 1.5) * sin(IN.uv.x * 6.2831 * 7.0 - t * 0.9);
                    a = (1.0 - v) * (1.0 - v) * (0.35 + 0.65 * rays) * 0.5;
                    rgb = _Color.rgb;
                }
                else if (_Mode > 0.5)
                {
                    // disco galáctico: braços espirais + núcleo + grade polar + estrelas
                    float2 p = IN.uv * 2.0 - 1.0;
                    float r = length(p);
                    float ang = atan2(p.y, p.x) + t * _Spin;
                    float arms = pow(0.5 + 0.5 * cos(ang * _Arms - log(max(r, 0.02)) * _Twist), 4.0);
                    float disc = smoothstep(1.0, 0.75, r);
                    float core = exp(-r * r * 30.0) * 2.5;
                    float grid = saturate(1.0 - abs(frac(r * 6.0) - 0.5) * 2.0 / 0.08) * 0.35;
                    float spokes = saturate(1.0 - abs(frac((atan2(p.y, p.x) / 6.2831) * 12.0) - 0.5) * 2.0 / 0.04) * 0.18 * smoothstep(0.1, 0.3, r);
                    float2 sp = floor(p * 70.0);
                    float star = step(0.985, hash21(sp)) * (0.6 + 0.4 * sin(t * 3.0 + hash21(sp + 7.0) * 30.0));
                    float dens = arms * (1.0 - r) * 1.4 + core + star * disc * (0.4 + arms);
                    a = (dens * disc + (grid + spokes) * smoothstep(1.0, 0.95, r)) * 0.85;
                    rgb = lerp(_Color.rgb, _RimColor.rgb, saturate(core + star));
                }
                else
                {
                    float3 n = normalize(IN.normalWS); float3 v = normalize(IN.viewDirWS);
                    half fr = pow(saturate(1.0 - abs(dot(n, v))), _FresnelPow);
                    a = 0.35 + 0.65 * fr;
                    rgb = lerp(_Color.rgb, _RimColor.rgb, fr);
                }
                a *= scan * band * fl * _Alpha * _Color.a * IN.color.a;
                return half4(rgb * IN.color.rgb, saturate(a));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
