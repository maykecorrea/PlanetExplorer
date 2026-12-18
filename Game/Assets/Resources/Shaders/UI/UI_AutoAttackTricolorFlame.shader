// Planet Discover — Shader UI AAA de Fogo Tricolor Cósmico (Dourado Solar + Rosa/Magenta + Azul Elétrico)
// Aplicado em 60 FPS na Espada Cósmica de Ataque Automático (uGUI Canvas / RawImage / Image):
// - OFF (_FlameIntensity = 0): espada prateada-dourada 100% nítida com sombra de contraste e brilho sutil no hover;
// - ON (_FlameIntensity = 1): línguas verticais de fogo vivo FBM subindo ao longo da lâmina real da espada em
//   3 faixas cromáticas saturadas e distintas (Núcleo Dourado Solar #FFD54A/#FFAE22 -> Línguas Rosa/Magenta
//   Cósmico #FF44B4/#E034FF -> Pontas Azul/Ciano Elétrico #2ED4FF/#4A7CFF), arestas incandescentes na lâmina,
//   línguas frontais envolventes, micro-faíscas GPU e onda de ignição ao ativar.
// Compatível com URP Canvas, Stencil, UNITY_UI_CLIP_RECT e UNITY_UI_ALPHACLIP.
Shader "UI/AutoAttackTricolorFlame"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sword Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _AnimTime ("Anim Time", Float) = 0
        _FlameIntensity ("Flame Intensity", Range(0, 1.5)) = 0
        _IgniteBurst ("Ignite Burst", Range(0, 1)) = 0
        _Hover ("Hover Sheen", Range(0, 1)) = 0
        _Pad ("Flame Margin Pad", Range(0, 0.42)) = 0.22

        _ColorGold ("Solar Gold Core", Color) = (1.000, 0.835, 0.290, 1)
        _ColorGoldDeep ("Amber Gold Core", Color) = (1.000, 0.682, 0.133, 1)
        _ColorPink ("Cosmic Pink Flame", Color) = (1.000, 0.267, 0.706, 1)
        _ColorMagenta ("Arcane Magenta Flame", Color) = (0.878, 0.204, 1.000, 1)
        _ColorBlue ("Electric Cyan Tip", Color) = (0.180, 0.831, 1.000, 1)
        _ColorBlueDeep ("Astral Sapphire Tip", Color) = (0.290, 0.486, 1.000, 1)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;

            float _AnimTime;
            float _FlameIntensity;
            float _IgniteBurst;
            float _Hover;
            float _Pad;

            fixed4 _ColorGold;
            fixed4 _ColorGoldDeep;
            fixed4 _ColorPink;
            fixed4 _ColorMagenta;
            fixed4 _ColorBlue;
            fixed4 _ColorBlueDeep;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(234.34, 435.345));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm4(float2 p)
            {
                float sum = 0.0;
                float amp = 0.52;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                [unroll]
                for (int k = 0; k < 4; k++)
                {
                    sum += amp * ValueNoise(p);
                    p = mul(rot, p) * 2.04 + float2(1.7, 9.2);
                    amp *= 0.50;
                }
                return sum;
            }

            float2 OverlayToSword(float2 uv, float pad)
            {
                return (uv - pad) / max(1e-4, 1.0 - 2.0 * pad);
            }

            float4 SampleSword(float2 suv)
            {
                if (suv.x <= 0.001 || suv.x >= 0.999 || suv.y <= 0.001 || suv.y >= 0.999)
                    return float4(0.0, 0.0, 0.0, 0.0);
                return tex2D(_MainTex, suv) + _TextureSampleAdd;
            }

            float SampleSwordAlpha(float2 suv)
            {
                if (suv.x <= 0.001 || suv.x >= 0.999 || suv.y <= 0.001 || suv.y >= 0.999)
                    return 0.0;
                return tex2D(_MainTex, suv).a;
            }

            // Rampa saturada de plasma tricolor (sem lavagem pastel!):
            //   0.00..0.34 -> Azul/Ciano Elétrico (#2ED4FF / #4A7CFF) nas pontas incandescentes
            //   0.34..0.68 -> Rosa/Magenta Cósmico (#FF44B4 / #E034FF) nas línguas médias ondulantes
            //   0.68..1.00 -> Dourado Solar (#FFAE22 / #FFD54A) no núcleo quente rente à lâmina
            float3 EvaluateTricolorFlameRamp(float heat, float chromaWave)
            {
                float h = saturate(heat);
                float3 blueBand = lerp(_ColorBlueDeep.rgb, _ColorBlue.rgb, saturate(0.28 + chromaWave * 0.72));
                float3 pinkBand = lerp(_ColorMagenta.rgb, _ColorPink.rgb, saturate(0.32 + chromaWave * 0.68));
                float3 goldBand = lerp(_ColorGoldDeep.rgb, _ColorGold.rgb, smoothstep(0.66, 0.92, h));
                float3 solarTip = float3(1.00, 0.96, 0.78);

                float3 col = lerp(blueBand, pinkBand, smoothstep(0.24, 0.44, h));
                col = lerp(col, goldBand, smoothstep(0.58, 0.78, h));
                col = lerp(col, solarTip, smoothstep(0.90, 1.00, h) * 0.55);
                return col;
            }

            // Camada procedural GPU de micro-faíscas tricolores subindo da lâmina
            float3 EvaluateGpuSparks(float2 uv, float t, float flameMask)
            {
                float3 total = float3(0.0, 0.0, 0.0);
                [unroll]
                for (int layer = 0; layer < 3; layer++)
                {
                    float fl = (float)layer;
                    float scale = 7.5 + fl * 4.5;
                    float speed = 0.95 + fl * 0.45;
                    float2 p = uv * scale;
                    p.y -= t * speed;
                    p.x += sin(p.y * 0.95 + t * (1.4 + fl * 0.5) + fl * 3.1) * 0.34;

                    float2 cell = floor(p);
                    float2 f = frac(p) - 0.5;
                    float rnd = Hash21(cell + fl * 29.7);
                    float keep = step(0.75, rnd);
                    float2 jitter = float2(Hash21(cell + 13.1 + fl * 7.3) - 0.5, Hash21(cell + 51.7 + fl * 11.9) - 0.5) * 0.54;
                    float d = length(f - jitter);
                    float twinkle = 0.5 + 0.5 * sin(t * (5.2 + rnd * 4.8) + rnd * 40.0);
                    float spark = smoothstep(0.15, 0.015, d) * keep * twinkle;

                    float3 scol = layer == 0 ? _ColorGold.rgb : (layer == 1 ? _ColorPink.rgb : _ColorBlue.rgb);
                    total += lerp(scol, float3(1.0, 0.98, 0.95), 0.25) * spark * (1.15 - fl * 0.15);
                }
                return total * flameMask;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.texcoord;
                float pad = saturate(_Pad);
                float2 suv = OverlayToSword(uv, pad);
                float t = _AnimTime;
                float flame = saturate(_FlameIntensity);
                float burst = saturate(_IgniteBurst);
                float hover = saturate(_Hover);

                float4 sword = SampleSword(suv);
                float swordA = saturate(sword.a);

                // Coordenada ao longo da espada diagonal (0 = pomo inf-esq, 0.34 = guarda/gema, 1 = ponta sup-dir)
                float along = saturate((suv.x + suv.y - 0.24) / 1.48);
                float bladeEmphasis = lerp(0.55, 1.24, smoothstep(0.20, 0.52, along));

                // Máscara radial suave que zera o alpha antes das bordas do quad (zero corte quadrado!)
                float2 centered = (uv - 0.5) * 2.0;
                float radialDist = length(centered);
                float quadFade = smoothstep(0.99, 0.64, radialDist);

                // Sombra sutil de recorte em repouso (OFF) para destaque da espada prateada
                float shadowA = SampleSwordAlpha(suv + float2(0.014, 0.018)) * 0.44 * (1.0 - swordA) * (1.0 - flame * 0.80) * quadFade;
                float3 outRgb = float3(0.01, 0.015, 0.04);
                float outA = shadowA;

                // ===== FOGO TRICOLOR VIVO (DOURADO + ROSA + AZUL) QUANDO ATIVADO =====
                if (flame > 0.002)
                {
                    // FBM verticalmente alongado (línguas de fogo estreitas subindo vigorosamente!)
                    float nBase   = Fbm4(uv * float2(7.4, 3.6) + float2(sin(t * 1.25) * 0.28, -t * 2.35));
                    float nDetail = Fbm4(uv * float2(13.2, 6.4) + float2(nBase * 1.65 - t * 0.52, -t * 3.95));
                    float nWisp   = Fbm4(uv * float2(17.0, 7.8) + float2(-nDetail * 1.35 + t * 0.35, -t * 4.80));
                    float turb = saturate(nBase * 0.48 + nDetail * 0.52);

                    // Advectação ascendente em 3 alturas (núcleo rente à lâmina -> línguas rosa -> pontas azuis altas)
                    float swayX = (nBase - 0.5) * 0.115 + sin(uv.y * 13.0 - t * 5.8) * 0.022;
                    float riseCore = 0.024 + nDetail * 0.048;
                    float riseMid  = 0.072 + turb * 0.125;
                    float riseTip  = 0.135 + saturate(nWisp * 0.6 + nBase * 0.5) * 0.175;

                    float2 coreUv = suv + float2(swayX * 0.30 - 0.006, -riseCore);
                    float2 midUv  = suv + float2(swayX * 0.82 - 0.014, -riseMid);
                    float2 tipUv  = suv + float2(swayX * 1.38 - 0.022, -riseTip);

                    // Amostragem multi-anel em 8 direções ao redor da silhueta advectada
                    float coreSum = SampleSwordAlpha(coreUv) * 1.45;
                    float midSum  = SampleSwordAlpha(midUv) * 1.25;
                    float tipSum  = SampleSwordAlpha(tipUv);

                    const float TWO_PI = 6.2831853;
                    [unroll]
                    for (int k = 0; k < 8; k++)
                    {
                        float ang = ((float)k / 8.0) * TWO_PI;
                        float2 dir = float2(cos(ang), sin(ang));
                        coreSum += SampleSwordAlpha(coreUv + dir * 0.032);
                        midSum  += SampleSwordAlpha(midUv  + dir * 0.082);
                        tipSum  += SampleSwordAlpha(tipUv  + dir * 0.148);
                    }
                    coreSum *= (1.0 / 9.45);
                    midSum  *= (1.0 / 9.25);
                    tipSum  *= (1.0 / 9.00);

                    // Escultura de línguas de fogo com recorte turbulento acentuado (chama viva, não névoa chapada!)
                    float pulse = 0.93 + 0.09 * sin(t * 5.6) + 0.05 * sin(t * 9.1 + 1.3);
                    float lickA = smoothstep(0.24, 0.80, nDetail * 0.65 + nBase * 0.45);
                    float lickB = smoothstep(0.28, 0.84, nWisp * 0.62 + nDetail * 0.48);

                    float coreField = smoothstep(0.10, 0.60, coreSum * (0.95 + nDetail * 0.52)) * bladeEmphasis;
                    float midField  = smoothstep(0.06, 0.52, midSum  * (0.62 + lickA * 1.18)) * bladeEmphasis;
                    float tipField  = smoothstep(0.04, 0.46, tipSum  * (0.50 + lickB * 1.25));

                    // Densidade orgânica composta pelas 3 faixas
                    float flameDensity = saturate(
                        coreField * 1.08 +
                        midField  * (0.78 + 0.35 * lickA) +
                        tipField  * (0.66 * (0.45 + 0.55 * lickB))
                    ) * pulse * flame * quadFade;

                    // Temperatura limpa e bem separada para cores 100% vibrantes (sem desbotar para branco!)
                    float totalWeight = coreField + midField + tipField + 1e-4;
                    float heat = saturate(
                        (coreField * 0.95 + midField * 0.50 + tipField * 0.14) / totalWeight
                        + (nDetail - 0.50) * 0.14
                        + burst * 0.25
                    );
                    float chromaWave = 0.5 + 0.5 * sin(along * 5.2 - t * 3.6 + nBase * 3.8);
                    float3 flameCol = EvaluateTricolorFlameRamp(heat, chromaWave);

                    // Realce direcionado exclusivamente na sua própria zona (mantém saturação pura!)
                    float pureGoldZone = saturate(coreField * 0.95);
                    float purePinkZone = saturate(midField * (1.0 - coreField * 0.78));
                    float pureBlueZone = saturate(tipField * (1.0 - max(coreField, midField * 0.72)));

                    flameCol = lerp(flameCol, _ColorGold.rgb, pureGoldZone * 0.32);
                    flameCol = lerp(flameCol, _ColorPink.rgb, purePinkZone * 0.42);
                    flameCol = lerp(flameCol, _ColorBlue.rgb, pureBlueZone * 0.52);

                    // Onda de ignição radiante ao ativar
                    if (burst > 0.001)
                    {
                        float wave = exp(-pow((along - (1.0 - burst)) * 5.5, 2.0));
                        flameCol = lerp(flameCol, _ColorGold.rgb, saturate(wave * burst * 0.75));
                        flameDensity = saturate(flameDensity + wave * burst * 0.48 * quadFade);
                    }

                    // Micro-faíscas GPU subindo ao redor da lâmina
                    float sparkZone = saturate(tipSum * 1.5 + midSum * 1.2) * quadFade * flame;
                    float3 gpuSparks = EvaluateGpuSparks(uv, t, sparkZone);
                    float sparkLum = max(gpuSparks.r, max(gpuSparks.g, gpuSparks.b));

                    float backA = saturate(flameDensity * 0.96 + sparkLum * 0.72);
                    float3 backRgb = saturate(flameCol * (1.06 + 0.20 * burst) + gpuSparks * 0.95);

                    // Composição Porter-Duff straight-alpha (saturação 100% pura até alpha 0.01!)
                    float newA = saturate(backA + outA * (1.0 - backA));
                    outRgb = newA > 1e-4 ? (backRgb * backA + outRgb * outA * (1.0 - backA)) / newA : float3(0.0, 0.0, 0.0);
                    outA = newA;
                }

                // ===== ESPADA CÓSMICA EM SI (AÇO NÍTIDO + ARESTA EM BRASA + LÍNGUAS FRONTAIS) =====
                if (swordA > 0.002)
                {
                    float3 swRgb = sword.rgb;

                    // Brilho especular suave percorrendo a lâmina no hover (mesmo OFF)
                    if (hover > 0.01)
                    {
                        float sheenPos = frac(t * 0.55) * 1.6 - 0.3;
                        float sheen = exp(-pow((along - sheenPos) * 7.0, 2.0)) * smoothstep(0.28, 0.55, along);
                        swRgb += float3(0.88, 0.96, 1.0) * sheen * hover * 0.42;
                    }

                    if (flame > 0.002)
                    {
                        // Detecção precisa da borda da silhueta da espada (fio da lâmina em fogo dourado-solar!)
                        float minNbr = min(
                            min(SampleSwordAlpha(suv + float2(0.018, 0.0)), SampleSwordAlpha(suv - float2(0.018, 0.0))),
                            min(SampleSwordAlpha(suv + float2(0.0, 0.018)), SampleSwordAlpha(suv - float2(0.0, 0.018)))
                        );
                        float edgeMask = saturate((swordA - minNbr) * 1.85);
                        float bladeOnly = smoothstep(0.24, 0.48, along);

                        // Aquece sutilmente o aço preservando 100% o contraste metálico e as runas esculpidas!
                        float runeFlow = Fbm4(uv * float2(9.0, 6.5) + float2(0.0, -t * 3.4));
                        float rimWave = 0.5 + 0.5 * sin(along * 7.5 - t * 5.2 + runeFlow * 3.2);
                        float3 edgeFireCol = lerp(_ColorGold.rgb, lerp(_ColorPink.rgb, _ColorBlue.rgb, rimWave), 0.26);

                        swRgb = lerp(swRgb, swRgb * float3(1.10, 1.04, 0.96), bladeOnly * 0.45 * flame);
                        swRgb += edgeFireCol * edgeMask * (0.68 + 0.45 * bladeOnly) * flame;

                        // Pulso delicado nas runas centrais da lâmina (ouro + magenta)
                        float runeHighlight = smoothstep(0.55, 0.90, runeFlow) * bladeOnly * (1.0 - edgeMask * 0.5);
                        swRgb += lerp(_ColorGoldDeep.rgb, _ColorPink.rgb, 0.38) * runeHighlight * 0.24 * flame;

                        // Gema central no punho brilha em ciano elétrico cristalino
                        float gemDist = length(suv - float2(0.36, 0.37));
                        float gemGlow = exp(-gemDist * gemDist * 165.0) * (0.78 + 0.22 * sin(t * 6.5));
                        swRgb += _ColorBlue.rgb * gemGlow * 0.72 * flame;

                        // Línguas frontais estreitas e saturadas lambendo as bordas da lâmina (profundidade 3D real sem lavar o centro!)
                        float frontNoise = Fbm4(uv * float2(14.0, 7.2) + float2(sin(t * 1.8) * 0.35, -t * 4.5));
                        float frontTongues = smoothstep(0.62, 0.88, frontNoise) * (0.18 + 0.82 * edgeMask) * bladeOnly * flame;
                        float3 frontCol = EvaluateTricolorFlameRamp(lerp(0.28, 0.82, frontNoise), rimWave);
                        swRgb = lerp(swRgb, frontCol * 1.08, frontTongues * 0.68);

                        // Clarão dourado de ativação subindo da guarda até a ponta
                        if (burst > 0.001)
                        {
                            float bWave = exp(-pow((along - (1.0 - burst)) * 6.0, 2.0));
                            swRgb += _ColorGold.rgb * bWave * burst * 0.85;
                        }
                    }

                    // Composição Porter-Duff straight-alpha da espada sobre o fogo traseiro
                    float compA = saturate(swordA + outA * (1.0 - swordA));
                    outRgb = compA > 1e-4 ? (saturate(swRgb) * swordA + outRgb * outA * (1.0 - swordA)) / compA : float3(0.0, 0.0, 0.0);
                    outA = compA;
                }

                fixed4 finalCol = fixed4(saturate(outRgb), saturate(outA * IN.color.a));

                #ifdef UNITY_UI_CLIP_RECT
                finalCol.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(finalCol.a - 0.001);
                #endif

                return finalCol;
            }
            ENDCG
        }
    }
}
