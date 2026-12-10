Shader "PlanetDiscover/ShipAlive/Hologram"
{
    // Holograma aditivo AAA da Ponte de Comando:
    //   Mode 0 = Superfície/Fresnel holográfica (núcleo, marcador da nave, atmosferas)
    //   Mode 1 = Disco galáctico com braços espirais, grade polar e campo estelar
    //   Mode 2 = Cone volumétrico de projeção com raias rotativas
    //   Mode 3 = Planeta 3D holográfico texturizado (textura real 2K + relevo hemisférico + varredura + rim atmosférico)
    //   Mode 4 = Sistema de anéis planetários holográficos (faixas concêntricas + divisão de Cassini + brilho orbital)
    Properties
    {
        [HDR] _Color ("Color", Color) = (0.25, 1.4, 2.0, 1)
        [HDR] _RimColor ("Rim", Color) = (0.9, 2.4, 3.0, 1)
        _MainTex ("Planet Surface Texture", 2D) = "white" {}
        _Mode ("Mode", Float) = 0
        _Alpha ("Alpha", Range(0,2)) = 0.8
        _ScanFreq ("Scanline frequency (per m)", Float) = 60
        _ScanSpeed ("Scanline speed", Float) = 0.6
        _Flicker ("Flicker amount", Range(0,1)) = 0.14
        _FresnelPow ("Fresnel power", Float) = 2.0
        _Arms ("Spiral arms", Float) = 3
        _Twist ("Spiral twist", Float) = 5.5
        _Spin ("Disc spin speed", Float) = 0.05
        _TexBlend ("Texture Hologram Mix", Range(0,1)) = 0.78
        _RotSpeed ("UV Longitude Spin", Float) = 0.05
        _RingInner ("Planetary Ring Inner", Range(0.1,0.9)) = 0.50
        _RingOuter ("Planetary Ring Outer", Range(0.2,1.0)) = 0.96
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "ShipAliveHologram"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionHCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 viewDirWS : TEXCOORD1; float2 uv : TEXCOORD2; float3 posWS : TEXCOORD3; };

            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half4 _RimColor; float4 _MainTex_ST;
                float _Mode; float _Alpha; float _ScanFreq; float _ScanSpeed; float _Flicker; float _FresnelPow;
                float _Arms; float _Twist; float _Spin;
                float _TexBlend; float _RotSpeed; float _RingInner; float _RingOuter;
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
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _PDShipTime;
                // flicker sutil de projetor holográfico
                float fl = 1.0 - _Flicker * (0.30 * hash11(floor(t * 24.0)) + 0.70 * step(0.95, hash11(floor(t * 7.0) + 3.1)));
                float scan = 0.78 + 0.22 * sin((IN.posWS.y * _ScanFreq - t * _ScanSpeed * 10.0));
                float band = smoothstep(0.0, 0.05, frac(IN.posWS.y * 1.6 - t * 0.35)) * 0.22 + 0.78;
                half3 rgb; half a;

                if (_Mode > 3.5)
                {
                    // Mode 4: anéis planetários holográficos estilo Saturno (faixas + divisão de Cassini + brilho orbital)
                    float2 p = IN.uv * 2.0 - 1.0;
                    float r = length(p);
                    float mask = smoothstep(_RingInner, _RingInner + 0.05, r) * smoothstep(_RingOuter, _RingOuter - 0.05, r);
                    float ang = atan2(p.y, p.x);
                    float bands = 0.55 + 0.45 * sin(r * 46.0) * (0.65 + 0.35 * cos(r * 19.0 - t * 0.4));
                    float dr = (r - lerp(_RingInner, _RingOuter, 0.58)) * 28.0;
                    float cassini = 1.0 - 0.72 * exp(-(dr * dr));
                    float glint = 0.72 + 0.28 * sin(ang * 12.0 + t * 1.4 + r * 8.0);
                    float radialTone = saturate((r - _RingInner) / max(0.05, _RingOuter - _RingInner));
                    rgb = lerp(_RimColor.rgb, _Color.rgb, radialTone) * (0.75 + 0.45 * bands);
                    a = mask * bands * cassini * glint * 0.92;
                }
                else if (_Mode > 2.5)
                {
                    // Mode 3: planeta 3D holográfico texturizado com continentes/oceanos reais, volume 3D e atmosfera Fresnel
                    float3 n = normalize(IN.normalWS);
                    float3 v = normalize(IN.viewDirWS);
                    float2 puv = float2(frac(IN.uv.x + t * _RotSpeed), IN.uv.y);
                    half3 surfTex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, puv).rgb;
                    half luma = dot(surfTex, half3(0.299h, 0.587h, 0.114h));
                    half fr = pow(saturate(1.0 - abs(dot(n, v))), _FresnelPow);
                    // iluminação hemisférica suave para volume 3D nítido no globo
                    half3 keyDir = normalize(half3(0.55h, 0.65h, 0.52h));
                    half hemi = 0.48h + 0.52h * saturate(dot(n, keyDir) * 0.5h + 0.5h);
                    // onda fina de radar vertical percorrendo o globo
                    float dy = frac(IN.uv.y - t * 0.28) - 0.5;
                    half radar = exp(-(dy * dy) * 140.0) * 0.55h;
                    half3 holoSurf = lerp(_Color.rgb * (0.38h + 0.85h * luma), surfTex * _Color.rgb * 1.45h, (half)_TexBlend);
                    rgb = holoSurf * hemi + _RimColor.rgb * (fr * 1.35h + radar * 0.85h);
                    a = saturate(0.52h + 0.36h * luma + 0.65h * fr + radar * 0.35h);
                }
                else if (_Mode > 1.5)
                {
                    // Mode 2: cone de projeção: mais forte embaixo, some no topo; raias verticais girando
                    float v = IN.uv.y;
                    float rays = 0.55 + 0.45 * sin(IN.uv.x * 6.2831 * 18.0 + t * 1.5) * sin(IN.uv.x * 6.2831 * 7.0 - t * 0.9);
                    a = (1.0 - v) * (1.0 - v) * (0.35 + 0.65 * rays) * 0.52;
                    rgb = _Color.rgb;
                }
                else if (_Mode > 0.5)
                {
                    // Mode 1: disco galáctico: braços espirais + núcleo + grade polar + estrelas
                    float2 p = IN.uv * 2.0 - 1.0;
                    float r = length(p);
                    float ang = atan2(p.y, p.x) + t * _Spin;
                    float arms = pow(0.5 + 0.5 * cos(ang * _Arms - log(max(r, 0.02)) * _Twist), 3.6);
                    float disc = smoothstep(1.0, 0.74, r);
                    float core = exp(-r * r * 26.0) * 2.6;
                    float grid = saturate(1.0 - abs(frac(r * 6.0) - 0.5) * 2.0 / 0.08) * 0.38;
                    float spokes = saturate(1.0 - abs(frac((atan2(p.y, p.x) / 6.2831) * 12.0) - 0.5) * 2.0 / 0.04) * 0.22 * smoothstep(0.1, 0.3, r);
                    float2 sp = floor(p * 74.0);
                    float star = step(0.982, hash21(sp)) * (0.6 + 0.4 * sin(t * 3.0 + hash21(sp + 7.0) * 30.0));
                    float dens = arms * (1.0 - r) * 1.5 + core + star * disc * (0.45 + arms);
                    a = (dens * disc + (grid + spokes) * smoothstep(1.0, 0.95, r)) * 0.88;
                    rgb = lerp(_Color.rgb, _RimColor.rgb, saturate(core + star));
                }
                else
                {
                    // Mode 0: superfície Fresnel pura
                    float3 n = normalize(IN.normalWS); float3 v = normalize(IN.viewDirWS);
                    half fr = pow(saturate(1.0 - abs(dot(n, v))), _FresnelPow);
                    a = 0.35 + 0.65 * fr;
                    rgb = lerp(_Color.rgb, _RimColor.rgb, fr);
                }

                a *= scan * band * fl * _Alpha * _Color.a;
                return half4(rgb, saturate(a));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
