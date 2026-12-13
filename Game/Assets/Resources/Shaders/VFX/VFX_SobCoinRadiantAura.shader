Shader "PlanetDiscover/VFX/SobCoinRadiantAura"
{
    // Aura radiante AAA branca e dourada emanando das pilhas de moedas SOB no chão.
    // 100% procedural em HLSL (URP UniversalForward, zero textura externa, zero shader stripping em Resources/):
    //   _LayerKind = 0 -> Halo suave no solo (núcleo branco-pérola sob as moedas + ondas expansivas douradas + wisps)
    //   _LayerKind = 1 -> Véu volumétrico ascendente sem emenda 360° (fios brancos e dourados subindo das moedas + Fresnel suave)
    //   _LayerKind = 2 -> Fagulhas / partículas estelares brancas e douradas subindo das moedas (ParticleSystem)
    Properties
    {
        [HDR] _CoreColor ("White Core Color (HDR)", Color) = (1.35, 1.32, 1.22, 1.0)
        [HDR] _GoldColor ("Royal Gold Color (HDR)", Color) = (1.30, 0.94, 0.24, 1.0)
        [HDR] _RimColor ("Champagne Shimmer Color (HDR)", Color) = (1.25, 1.12, 0.72, 1.0)
        _LayerKind ("Layer Kind (0=Ground, 1=Veil, 2=Spark)", Float) = 0
        _Intensity ("Intensity", Float) = 1.0
        _Fade ("Master Fade", Range(0, 1)) = 1.0
        _WhiteBias ("White-to-Gold Mix", Range(0, 1)) = 0.55
        _FlowSpeed ("Upward Flow Speed", Float) = 1.0
        _Twist ("Helical Twist", Float) = 1.5
        _EdgeSoftPower ("Silhouette Softness", Float) = 1.25
        _Phase ("Random Phase", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+20"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "SobCoinRadiantAura"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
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
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _GoldColor;
                half4 _RimColor;
                float _LayerKind;
                float _Intensity;
                float _Fade;
                float _WhiteBias;
                float _FlowSpeed;
                float _Twist;
                float _EdgeSoftPower;
                float _Phase;
            CBUFFER_END

            float hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float vnoise3(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = hash13(i);
                float n100 = hash13(i + float3(1.0, 0.0, 0.0));
                float n010 = hash13(i + float3(0.0, 1.0, 0.0));
                float n110 = hash13(i + float3(1.0, 1.0, 0.0));
                float n001 = hash13(i + float3(0.0, 0.0, 1.0));
                float n101 = hash13(i + float3(1.0, 0.0, 1.0));
                float n011 = hash13(i + float3(0.0, 1.0, 1.0));
                float n111 = hash13(i + float3(1.0, 1.0, 1.0));

                return lerp(
                    lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                    lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y),
                    f.z);
            }

            float fbm3(float3 p)
            {
                float sum = 0.0;
                float amp = 0.55;
                for (int k = 0; k < 3; k++)
                {
                    sum += amp * vnoise3(p);
                    p = p * 2.04 + float3(3.1, 7.4, 2.7);
                    amp *= 0.5;
                }
                return sum / 0.9625;
            }

            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs vp = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionHCS = vp.positionCS;
                o.positionWS = vp.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.color = i.color;
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y + _Phase;
                float fade = saturate(_Fade);
                if (fade <= 0.001) return half4(0.0, 0.0, 0.0, 0.0);

                // =====================================================================
                // MODO 0: Halo radial branco-pérola e dourado no chão (zero borda dura)
                // =====================================================================
                if (_LayerKind < 0.5)
                {
                    float2 d = i.uv * 2.0 - 1.0;
                    float r = length(d);
                    float outerMask = smoothstep(1.0, 0.16, r);
                    if (outerMask <= 0.001) return half4(0.0, 0.0, 0.0, 0.0);

                    float ang = atan2(d.y, d.x);
                    float rot = t * 0.42;
                    float2 pRot = float2(cos(ang + rot), sin(ang + rot)) * r;

                    // Ruído sedoso girando ao redor das moedas
                    float wisp = fbm3(float3(pRot * 2.6, t * 0.36));
                    float wispMask = lerp(0.68, 1.32, smoothstep(0.20, 0.85, wisp));

                    // Núcleo branco luminoso abraçando as moedas + halo dourado macio
                    float whiteCore = exp(-r * r * 11.5);
                    float goldGlow = exp(-r * r * 3.3) * outerMask * wispMask;

                    // Duas ondas sutis de aura expandindo continuamente a partir das moedas
                    float ringPhaseA = frac(r * 1.35 - t * 0.44);
                    float ringA = exp(-pow((ringPhaseA - 0.5) * 7.2, 2.0));
                    float ringPhaseB = frac(r * 1.35 - t * 0.44 + 0.5);
                    float ringB = exp(-pow((ringPhaseB - 0.5) * 8.5, 2.0)) * 0.58;
                    float ringEnv = smoothstep(0.08, 0.28, r) * smoothstep(0.96, 0.34, r);
                    float ripples = (ringA + ringB) * ringEnv * (0.65 + 0.35 * wisp);

                    // Raios solares delicados emanando do centro (6 pontas suaves)
                    float rays = pow(0.5 + 0.5 * cos(ang * 6.0 - t * 0.65), 4.0) * exp(-r * r * 5.2) * outerMask;

                    float breath = 0.88 + 0.12 * sin(t * 2.7);
                    float3 col = _GoldColor.rgb * (goldGlow * 0.62 + ripples * 0.38)
                               + _RimColor.rgb * (rays * 0.48 + ripples * 0.24)
                               + _CoreColor.rgb * (whiteCore * (0.78 + 0.22 * _WhiteBias) + ripples * whiteCore * 0.45);

                    float3 finalRgb = col * (_Intensity * breath * fade) * i.color.rgb * i.color.a;
                    return half4(finalRgb, 1.0);
                }

                // =====================================================================
                // MODO 1: Véu volumétrico ascendente 360° sem emenda (branco + dourado)
                // =====================================================================
                if (_LayerKind < 1.5)
                {
                    float u = i.uv.x;
                    float v = saturate(i.uv.y);

                    // Envelope vertical sedoso: ancora luminosa nas moedas e dissolve suavemente até o topo
                    float baseAnchor = smoothstep(0.0, 0.13, v);
                    float topDissolve = pow(saturate(1.0 - v), 1.55);
                    float vertMask = baseAnchor * topDissolve;
                    if (vertMask <= 0.001) return half4(0.0, 0.0, 0.0, 0.0);

                    // Suavização Fresnel das bordas laterais (elimina qualquer linha dura de cilindro)
                    float3 nWS = normalize(i.normalWS);
                    float3 vWS = normalize(GetWorldSpaceViewDir(i.positionWS));
                    float ndotv = abs(dot(nWS, vWS));
                    float edgeSoft = pow(saturate(ndotv), max(0.35, _EdgeSoftPower));

                    // Coordenadas cilíndricas periódicas (zero costura em u = 0 / 1)
                    float theta = u * 6.2831853 + v * _Twist - t * (0.48 * _FlowSpeed);
                    float3 cylA = float3(cos(theta) * 1.45, v * 3.1 - t * (1.28 * _FlowSpeed), sin(theta) * 1.45);
                    float flowA = fbm3(cylA);

                    float thetaB = u * 6.2831853 - v * (_Twist * 0.65) + t * (0.34 * _FlowSpeed);
                    float3 cylB = float3(cos(thetaB) * 2.55, v * 4.8 - t * (1.85 * _FlowSpeed), sin(thetaB) * 2.55);
                    float flowB = fbm3(cylB);

                    // Fios sedosos de aura subindo das moedas
                    float ribbons = smoothstep(0.24, 0.86, flowA * 0.62 + flowB * 0.48);
                    float brightStreaks = smoothstep(0.56, 0.90, flowB) * (0.45 + 0.55 * flowA);

                    // Brilho de raiz logo acima das moedas (aura "nascendo" das moedas)
                    float rootGlow = exp(-v * 6.2) * (0.65 + 0.35 * flowA);

                    // Mistura branca (núcleo/raiz/filamentos quentes) + dourado real (véu fluido)
                    float whiteFactor = saturate(_WhiteBias * 0.72 + rootGlow * 0.55 + brightStreaks * 0.52 - v * 0.32);
                    float3 baseTone = lerp(_GoldColor.rgb, _CoreColor.rgb, whiteFactor);
                    float3 streakTone = lerp(_RimColor.rgb, _CoreColor.rgb, 0.65);

                    float energy = (ribbons * 0.68 + rootGlow * 0.52) * vertMask * edgeSoft;
                    float streakEnergy = brightStreaks * vertMask * edgeSoft * 0.55;
                    float breath = 0.90 + 0.10 * sin(t * 3.2 - v * 3.0);

                    float3 finalRgb = (baseTone * energy + streakTone * streakEnergy)
                                    * (_Intensity * breath * fade) * i.color.rgb * i.color.a;
                    return half4(finalRgb, 1.0);
                }

                // =====================================================================
                // MODO 2: Partículas estelares brancas e douradas subindo das moedas
                // =====================================================================
                {
                    float2 d = i.uv * 2.0 - 1.0;
                    float r2 = dot(d, d);
                    if (r2 >= 1.0) return half4(0.0, 0.0, 0.0, 0.0);

                    float core = exp(-r2 * 24.0);
                    float halo = exp(-r2 * 4.2) * 0.52;
                    float crossH = exp(-abs(d.y) * 15.0) * exp(-abs(d.x) * 3.2);
                    float crossV = exp(-abs(d.x) * 15.0) * exp(-abs(d.y) * 3.2);
                    float star = saturate(crossH + crossV) * 0.75 * saturate(1.0 - r2);

                    float seed = hash13(floor(i.positionWS * 6.0));
                    float twinkle = 0.68 + 0.32 * sin(t * (7.5 + seed * 6.0) + seed * 37.0);

                    float3 col = _GoldColor.rgb * halo + _CoreColor.rgb * (core + star * 0.85);
                    float3 finalRgb = col * (_Intensity * twinkle * fade) * i.color.rgb * i.color.a;
                    return half4(finalRgb, 1.0);
                }
            }
            ENDHLSL
        }
    }
    Fallback Off
}
