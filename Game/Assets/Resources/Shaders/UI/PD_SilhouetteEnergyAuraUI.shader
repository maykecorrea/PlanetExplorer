// Planet Discover — Shader GPU AAA de Aura Energética Fluindo em Torno da Silhueta (UI Toolkit RenderTexture)
// Aplicado em tempo real (60 FPS via Graphics.Blit) nas 22 silhuetas de Profissões Bloqueadas:
// - Preserva o núcleo negro da silhueta 100% nítido e sólido (zero borramento no corpo do personagem);
// - Aplica Dual-Phase Flowmap Advection + FBM domain-warping contínuo na aura dourada/âmbar atrás da silhueta;
// - Corrente de energia viva deslizando no contorno (rim-light) + raios volumétricos suaves + fagulhas ascendentes.
Shader "Hidden/PD/SilhouetteEnergyAuraUI"
{
    Properties
    {
        _MainTex ("Silhouette Source", 2D) = "black" {}
        _AnimTime ("Unscaled Time", Float) = 0.0
        _PillarColor ("Pillar Tint", Color) = (1.0, 0.72, 0.28, 1.0)
        _AuraIntensity ("Aura Intensity", Float) = 1.0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "PreviewType"="Plane" }
        Cull Off
        ZWrite Off
        ZTest Always
        Blend Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _AnimTime;
            float4 _PillarColor;
            float _AuraIntensity;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            // Hash e Value Noise 2D contínuo de alta suavidade (sem blocos)
            float hash21(float2 p)
            {
                p = frac(p * float2(234.34, 435.345));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.52;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                for (int k = 0; k < 4; k++)
                {
                    v += amp * vnoise(p);
                    p = mul(rot, p) * 2.04 + float2(1.7, 9.2);
                    amp *= 0.50;
                }
                return v;
            }

            float luminance(float3 c)
            {
                return dot(c, float3(0.299, 0.587, 0.114));
            }

            // Camada de fagulhas/brasas cósmicas subindo suavemente ao redor da silhueta
            float emberLayer(float2 uv, float scale, float speedY, float t, float seedOffset)
            {
                float2 p = uv * scale;
                p.y -= t * speedY;
                p.x += sin(p.y * 0.75 + t * 0.9 + seedOffset) * 0.28;
                float2 cell = floor(p);
                float2 f = frac(p) - 0.5;
                float rnd = hash21(cell + seedOffset);
                if (rnd < 0.74) return 0.0;
                float2 jitter = float2(hash21(cell + 17.3 + seedOffset) - 0.5, hash21(cell + 53.7 + seedOffset) - 0.5) * 0.56;
                float d = length(f - jitter);
                float twinkle = 0.55 + 0.45 * sin(t * (2.6 + rnd * 3.5) + rnd * 42.0);
                float spark = smoothstep(0.16, 0.015, d) * twinkle;
                return spark;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _AnimTime;
                float intensity = max(0.25, _AuraIntensity);

                float3 orig = tex2D(_MainTex, uv).rgb;
                float lum = luminance(orig);
                float warm = saturate((orig.r - orig.b) * 1.9 + (orig.g - orig.b) * 0.65);

                // 1) Detecção de borda da silhueta (gradiente) e halo vizinho para proteger o interior negro do corpo
                float2 px = _MainTex_TexelSize.xy * 2.2;
                float lL = luminance(tex2D(_MainTex, uv + float2(-px.x, 0)).rgb);
                float lR = luminance(tex2D(_MainTex, uv + float2( px.x, 0)).rgb);
                float lD = luminance(tex2D(_MainTex, uv + float2(0, -px.y)).rgb);
                float lU = luminance(tex2D(_MainTex, uv + float2(0,  px.y)).rgb);
                float grad = length(float2(lR - lL, lU - lD));

                // Amostragem de raio médio para localizar a energia ao redor da silhueta
                float2 ringStep = _MainTex_TexelSize.xy * 9.0;
                float ringSum =
                    luminance(tex2D(_MainTex, uv + float2( ringStep.x, 0)).rgb) +
                    luminance(tex2D(_MainTex, uv + float2(-ringStep.x, 0)).rgb) +
                    luminance(tex2D(_MainTex, uv + float2(0,  ringStep.y)).rgb) +
                    luminance(tex2D(_MainTex, uv + float2(0, -ringStep.y)).rgb) +
                    luminance(tex2D(_MainTex, uv + float2( ringStep.x * 0.7,  ringStep.y * 0.7)).rgb) +
                    luminance(tex2D(_MainTex, uv + float2(-ringStep.x * 0.7,  ringStep.y * 0.7)).rgb) +
                    luminance(tex2D(_MainTex, uv + float2( ringStep.x * 0.7, -ringStep.y * 0.7)).rgb) +
                    luminance(tex2D(_MainTex, uv + float2(-ringStep.x * 0.7, -ringStep.y * 0.7)).rgb);
                float ringAvg = ringSum * 0.125;

                // Núcleo escuro da silhueta (corpo, cabeça, armas e membros): 100% intocável e nítido à frente da aura!
                float2 centered = (uv - float2(0.50, 0.50)) * float2(1.45, 0.92);
                float bodyZone = smoothstep(0.64, 0.20, length(centered));
                float limbNearAura = smoothstep(0.05, 0.20, ringAvg) * smoothstep(0.46, 0.18, abs(uv.x - 0.50));
                float darkPixel = 1.0 - smoothstep(0.035, 0.145, lum);
                float silhouetteCore = saturate(darkPixel * max(bodyZone, limbNearAura));

                // Máscara da borda luminosa (rim-light) contornando ombros, asas, elmo e pernas
                float rimMask = saturate(smoothstep(0.06, 0.34, grad) * smoothstep(0.05, 0.30, lum + ringAvg * 0.65));

                // Máscara da aura energética dourada atrás do personagem (zero sobre o corpo sólido!)
                float auraMask = saturate(smoothstep(0.045, 0.32, lum) * smoothstep(0.06, 0.42, warm + 0.15)) * (1.0 - silhouetteCore);
                float nearAuraMask = saturate(smoothstep(0.06, 0.34, max(lum, ringAvg * 1.15))) * (1.0 - silhouetteCore);

                // 2) Dual-Phase Flowmap Advection — faz os filamentos da aura original fluírem suavemente sem salto!
                float2 fromCore = uv - float2(0.50, 0.46);
                float radDist = length(fromCore) + 1e-4;
                float2 radDir = fromCore / radDist;
                // Direção orgânica: irradia suavemente para fora e sobe em espiral leve
                float2 tangentDir = float2(-radDir.y, radDir.x);
                float swirlNoise = fbm(uv * 3.8 + float2(0.0, -t * 0.26));
                float2 flowVec = radDir * 0.52 + float2(0.0, 0.78) + tangentDir * ((swirlNoise - 0.5) * 0.85);

                float cycle = t * 0.24;
                float phaseA = frac(cycle);
                float phaseB = frac(cycle + 0.5);
                float blendAB = abs(2.0 * phaseA - 1.0);

                // Amplitude elegante (sutil e fluida, nunca agressiva)
                float flowAmp = 0.024 * auraMask * smoothstep(0.08, 0.42, radDist);
                float2 uvA = clamp(uv - flowVec * (phaseA - 0.5) * flowAmp, 0.002, 0.998);
                float2 uvB = clamp(uv - flowVec * (phaseB - 0.5) * flowAmp, 0.002, 0.998);

                float3 advA = tex2D(_MainTex, uvA).rgb;
                float3 advB = tex2D(_MainTex, uvB).rgb;
                // Evita puxar pixels pretos do interior da silhueta para fora
                float3 flowedAura = lerp(advA, advB, blendAB);
                float3 baseBlended = lerp(orig, max(orig * 0.72, flowedAura * 1.08), auraMask * 0.78);

                // 3) Ondas de plasma/névoa energética fluindo em torno da silhueta
                float n1 = fbm(uv * float2(4.6, 5.4) + float2(sin(t * 0.32) * 0.35, -t * 0.48));
                float n2 = fbm(uv * float2(7.5, 8.2) + float2(n1 * 1.35 - t * 0.18, -t * 0.72));
                float energyWisps = smoothstep(0.32, 0.82, n1 * 0.55 + n2 * 0.65);

                // Respiração suave do núcleo luminoso atrás do peito
                float breath = 0.90 + 0.14 * sin(t * 1.65) + 0.06 * sin(t * 2.90 + 1.2);

                // 4) Raios volumétricos celestiais sutis rotacionando atrás da silhueta
                float ang = atan2(fromCore.y, fromCore.x);
                float rays =
                    pow(saturate(0.5 + 0.5 * sin(ang * 7.0 + t * 0.38)), 3.2) * 0.65 +
                    pow(saturate(0.5 + 0.5 * sin(ang * 13.0 - t * 0.24 + 1.4)), 4.0) * 0.45;
                float rayFalloff = smoothstep(0.68, 0.14, radDist) * smoothstep(0.04, 0.16, radDist);
                float rayField = rays * rayFalloff * (1.0 - silhouetteCore) * (0.45 + 0.55 * nearAuraMask);

                // 5) Energia viva percorrendo o contorno (Rim Flow)
                float rimWave = 0.55 + 0.45 * sin(uv.y * 10.5 - t * 2.35 + n1 * 3.2);
                float rimPulse = rimMask * rimWave * breath;

                // Paleta rica: Ouro Celestial + Solar Quente + nuance sutil do Pilar da Profissão
                float3 goldCore = float3(1.00, 0.82, 0.36);
                float3 solarHot = float3(1.00, 0.95, 0.74);
                float3 pillarAccent = lerp(goldCore, _PillarColor.rgb, 0.36);

                float3 col = baseBlended;
                // Soma filamentos fluidos atrás da silhueta
                col += lerp(pillarAccent, goldCore, n2) * energyWisps * nearAuraMask * 0.42 * breath * intensity;
                // Soma raios volumétricos suaves
                col += lerp(goldCore, solarHot, 0.45) * rayField * 0.26 * breath * intensity;
                // Soma brilho vivo deslizante no contorno da silhueta
                col += lerp(goldCore, solarHot, rimWave * 0.65) * rimPulse * 0.52 * intensity;

                // 6) Fagulhas/brasas ascendentes em 3 camadas ao redor da silhueta (fora do corpo sólido)
                float sp1 = emberLayer(uv, 11.0, 0.52, t, 1.3);
                float sp2 = emberLayer(uv, 17.0, 0.76, t, 7.9);
                float sp3 = emberLayer(uv, 24.0, 0.98, t, 19.4);
                float edgeFade = smoothstep(0.03, 0.14, uv.x) * smoothstep(0.97, 0.86, uv.x)
                               * smoothstep(0.04, 0.16, uv.y) * smoothstep(0.97, 0.84, uv.y);
                float sparkField = (sp1 * 1.0 + sp2 * 0.72 + sp3 * 0.48) * edgeFade * (1.0 - silhouetteCore) * (0.28 + 0.95 * nearAuraMask);
                col += lerp(solarHot, pillarAccent, 0.25) * sparkField * 0.95 * intensity;

                // Garante contraste profundo no núcleo da silhueta e vinheta suave nas extremidades
                col = lerp(col, orig * 0.92, silhouetteCore * 0.88);
                float vig = smoothstep(0.96, 0.38, length((uv - 0.5) * float2(1.15, 1.0)));
                col *= lerp(0.84, 1.0, vig);

                return fixed4(saturate(col), 1.0);
            }
            ENDCG
        }
    }
}
