// fx/colosso-power-aaa — decal PROJETADO do Especial do Colosso ("Bolão de Luz"): caixa unitária (-0.5..0.5) desenhada
// pelas faces de trás; cada pixel reconstrói o mundo pela profundidade da cena e entra no espaço da caixa.
//  _Mode 0 = TELEGRAPH: círculo rúnico cósmico, preenchimento varrendo de FORA para DENTRO (_Progress), borda pulsando,
//            clareia/estoura no "hold" (_Hold). Recorte EXATO em raio = 0.5 da caixa (= raio de dano em metros).
//  _Mode 1 = RACHADURAS do impacto (radiais + estilhaços no centro), brasa magenta que esfria com _Fade.
// Só superfícies de chão (normal reconstruída para cima) e só dentro da janela de altura da caixa: não vaza em paredes
// nem em lajes/rochas acima ou abaixo do nível do impacto. Arte do Flow opcional: _RuneTex / _CrackTex (preto = vazio).
Shader "PlanetDiscover/VFX/ColossoGroundDecal"
{
    Properties
    {
        _Mode ("Modo (0 telegraph, 1 rachaduras)", Float) = 0
        _RadiusM ("Raio em metros", Float) = 7.5
        [HDR] _ColorA ("Magenta (HDR)", Color) = (2.1, 0.16, 1.7, 1)
        [HDR] _ColorB ("Violeta profundo (HDR)", Color) = (0.22, 0.06, 0.85, 1)
        [HDR] _ColorHot ("Quente (HDR)", Color) = (1.7, 0.95, 1.25, 1)
        _RuneTex ("Runas (Flow, preto = vazio)", 2D) = "black" {}
        _UseRuneTex ("Usar arte de runas", Float) = 0
        _OuterTex ("Anel externo (1b ou recorte da 09)", 2D) = "black" {}
        _UseOuterTex ("Usar anel externo", Float) = 0
        _SigilTex ("Selo central (1c core)", 2D) = "black" {}
        _UseSigilTex ("Usar selo central", Float) = 0
        _SoftRingTex ("Anel suave (1b soft, ~0,82R)", 2D) = "black" {}
        _UseSoftRing ("Usar anel suave", Float) = 0
        _SigilMidTex ("Selo médio (1c detailed, ~0,55R)", 2D) = "black" {}
        _UseSigilMid ("Usar selo médio", Float) = 0
        _CrackTex ("Rachaduras cheias (02)", 2D) = "black" {}
        _UseCrackTex ("Usar arte de rachaduras", Float) = 0
        _CrackSpark ("Faísca (04)", 2D) = "black" {}
        _UseCrackSpark ("Usar faísca", Float) = 0
        _CrackSmall ("Rachadura pequena (06)", 2D) = "black" {}
        _UseCrackSmall ("Usar pequena", Float) = 0
        _CrackOverflow ("Transbordo (07, recorte 7,5 m)", 2D) = "black" {}
        _UseCrackOverflow ("Usar transbordo", Float) = 0
        _CrackAftermath ("Pós-impacto centro vazio (08)", 2D) = "black" {}
        _UseCrackAftermath ("Usar aftermath", Float) = 0
        _UseCrackSeq ("Sequência 04-06-02-07-08", Float) = 0
        _CrackAge ("Idade das rachaduras (s)", Float) = 0
        _Progress ("Preenchimento 0..1", Range(0, 1)) = 0
        _Hold ("Hold/antecipação 0..1", Range(0, 1)) = 0
        _Fade ("Fade 0..1", Range(0, 1)) = 1
        _Seed ("Semente", Float) = 0
        _Intensity ("Intensidade", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-40" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ColossoDecal"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DVert
            #pragma fragment DFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "ColossoVfxCommon.hlsl"

            TEXTURE2D(_RuneTex); SAMPLER(sampler_RuneTex);
            TEXTURE2D(_OuterTex); SAMPLER(sampler_OuterTex);
            TEXTURE2D(_SigilTex); SAMPLER(sampler_SigilTex);
            TEXTURE2D(_SoftRingTex); SAMPLER(sampler_SoftRingTex);
            TEXTURE2D(_SigilMidTex); SAMPLER(sampler_SigilMidTex);
            TEXTURE2D(_CrackTex); SAMPLER(sampler_CrackTex);
            TEXTURE2D(_CrackSpark); SAMPLER(sampler_CrackSpark);
            TEXTURE2D(_CrackSmall); SAMPLER(sampler_CrackSmall);
            TEXTURE2D(_CrackOverflow); SAMPLER(sampler_CrackOverflow);
            TEXTURE2D(_CrackAftermath); SAMPLER(sampler_CrackAftermath);
            CBUFFER_START(UnityPerMaterial)
                float _Mode; float _RadiusM;
                half4 _ColorA; half4 _ColorB; half4 _ColorHot;
                float _UseRuneTex; float _UseOuterTex; float _UseSigilTex; float _UseSoftRing; float _UseSigilMid;
                float _UseCrackTex; float _UseCrackSpark; float _UseCrackSmall; float _UseCrackOverflow; float _UseCrackAftermath;
                float _UseCrackSeq; float _CrackAge;
                float _Progress; float _Hold; float _Fade; float _Seed; float _Intensity;
                float4 _RuneTex_ST; float4 _CrackTex_ST;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; };
            V DVert(A i) { V o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); return o; }

            float2 Rot(float2 p, float a) { float s = sin(a), c = cos(a); return float2(c * p.x - s * p.y, s * p.x + c * p.y); }

            // distância (m) à borda de um polígono regular de n lados com raio rho (coordenadas polares, metros)
            float PolyD(float rm, float ang, float n, float rho)
            {
                float k = 6.2831853 / n;
                float a = fmod(ang + 31.415926, k) - k * 0.5;
                return rm * cos(a) - rho * cos(k * 0.5);
            }

            float SegD(float2 p, float2 a, float2 b) { float2 pa = p - a, ba = b - a; float h = saturate(dot(pa, ba) / dot(ba, ba)); return length(pa - ba * h); }

            // glifo procedural numa célula (cu, cv em 0..1): 3x3 nós, segmentos sorteados pelo hash da célula
            float Glyph(float2 c, float id)
            {
                float m = 0;
                [unroll] for (int k = 0; k < 5; k++)
                {
                    float h1 = CH1(float2(id, k * 7.13 + 1.7));
                    float h2 = CH1(float2(id * 1.37 + 3.1, k * 3.71));
                    float h3 = CH1(float2(k * 1.9, id * 0.71 + 9.2));
                    float2 a = float2(floor(h1 * 3.0), floor(h2 * 3.0)) * 0.5;
                    float2 b = a + (h3 < 0.33 ? float2(0.5, 0) : (h3 < 0.66 ? float2(0, 0.5) : float2(0.5, 0.5)));
                    b = min(b, 1.0);
                    float on = step(0.28, CH1(float2(id + 5.3, k)));
                    m = max(m, on * CLine(SegD(c, a * 0.8 + 0.1, b * 0.8 + 0.1), 0.085));
                }
                return m;
            }

            half4 Telegraph(float2 p, float3 wpos)
            {
                float t = _ColossoVfxTime;
                float R = _RadiusM;
                float r = length(p);               // 1 = borda (= raio de dano)
                float rm = r * R;                  // metros do centro
                float ed = R - rm;                 // metros até a borda
                float ang = atan2(p.y, p.x);
                float a01 = ang / 6.2831853 + 0.5;
                float prog = saturate(_Progress);
                float hold = saturate(_Hold);
                float pulse = 0.5 + 0.5 * sin(t * (5.0 + prog * 16.0));

                // ---------- linhas do círculo ----------
                float rim = CLine(ed - 0.09, 0.11);
                float rimGlow = exp(-max(0, ed) * 2.4);
                float ring2 = CLine(ed - 0.48, 0.035);
                float ring3 = CLine(ed - 1.62, 0.035);
                // marcações (ticks) entre ring2 e a borda
                float tickN = floor(6.2831853 * R / 0.45);
                float tick = step(0.55, frac(a01 * tickN + t * 0.15)) * step(0.16, ed) * step(ed, 0.40);
                // faixa de runas girando (procedural, só se não houver arte da 09)
                float bandIn = 0.62, bandOut = 1.50;
                float runes = 0;
                float lines = 0;
                if (_UseRuneTex <= 0.5)
                {
                    if (ed > bandIn && ed < bandOut)
                    {
                        float cells = floor(6.2831853 * (R - 1.06) / 0.74);
                        float au = frac(a01 + t * 0.012) * cells;
                        float id = floor(au) + _Seed * 13.0;
                        float2 c = float2(frac(au), (ed - bandIn) / (bandOut - bandIn));
                        runes = Glyph(c, id) * step(0.12, CH1(float2(id, 2.2)));
                    }
                    // geometria interna: hexagrama girando, anel, raios (garras), sigilo central
                    float rho = R * 0.62;
                    float hex1 = CLine(PolyD(rm, ang + t * 0.08, 3, rho), 0.05);
                    float hex2 = CLine(PolyD(rm, ang + t * 0.08 + 1.0471976, 3, rho), 0.05);
                    float hexes = max(hex1, hex2) * step(rm, rho + 0.05);
                    float ringIn = CLine(rm - rho, 0.04) + CLine(rm - rho * 0.5, 0.03);
                    float spokeA = abs(frac((ang - t * 0.05) / 6.2831853 * 6.0) - 0.5) * 6.2831853 / 6.0 * rm;
                    float spokes = CLine(spokeA, 0.035) * step(rho * 0.5, rm) * step(rm, rho);
                    float cen = CLine(rm - 0.55, 0.05) + exp(-rm * 3.0) * 0.6;
                    // anel pontilhado intermediário
                    float dotN = floor(6.2831853 * rho * 0.82 / 0.32);
                    float dots = step(length(float2((frac(a01 * dotN - t * 0.2) - 0.5) * 0.32, rm - rho * 0.82)), 0.055);
                    lines = saturate(hexes + ringIn + spokes + cen + dots * 0.8);
                }
                lines = saturate(lines + runes + ring2 + ring3 * 0.8 + tick * 0.7);

                // ---------- preenchimento varrendo de fora para dentro ----------
                float front = 1.0 - prog;                     // raio normalizado da frente
                float filled = smoothstep(front - 0.012, front + 0.012, r);
                float frontLine = CLine(r - front, 0.018) * step(0.001, prog) * step(prog, 0.995);
                float flowN = CFbm2(float2(a01 * 18.0, rm * 0.55 + t * 1.6));
                float wisp = CFbm2(wpos.xz * 0.42 + float2(t * 0.25, -t * 0.18));
                float energy = saturate(flowN * 0.75 + wisp * 0.55 - 0.35);
                float fillE = filled * (0.10 + 0.55 * energy * energy) * (0.35 + 0.65 * prog);

                // ---------- composição ----------
                float lineI = lines * lerp(0.30, 1.0, filled) * (0.55 + 0.45 * prog);
                float rimI = (rim * (1.3 + 1.1 * pulse) + rimGlow * (0.22 + 0.4 * pulse)) * (0.8 + 0.6 * prog);
                half3 col = (half3)_ColorB.rgb * fillE
                          + (half3)_ColorA.rgb * (lineI * 0.8 + frontLine * 1.6)
                          + (half3)lerp(_ColorA.rgb, _ColorHot.rgb, 0.45) * rimI;

                if (_UseRuneTex > 0.5 || _UseOuterTex > 0.5 || _UseSigilTex > 0.5)
                {
                    half3 art = 0;
                    float artA = 0;
                    float fo = lerp(0.55, 1.0, filled);
                    // 1b+1c dedicados: linhas finas, pedra visível entre elas. Sem 09 (ela pintava o disco).
                    // Orçamento: anel nítido 100%, anel suave 35%, selo médio 40%, selo central 80%.
                    // Escalas: anel nítido na borda 7,5 m; anel soft ~0,82R; selo médio ~0,55R; núcleo menor no centro.
                    if (_UseOuterTex > 0.5 && _UseSoftRing > 0.5 && _UseSigilTex > 0.5 && _UseSigilMid > 0.5)
                    {
                        float sO = 0.74, sS = 0.74 / 0.82, sM = 0.78 / 0.55, sC = 0.78 / 0.34;
                        float2 uvO = Rot(p * 0.5 * sO,  t * 0.10) + 0.5;
                        float2 uvS = Rot(p * 0.5 * sS, -t * 0.20) + 0.5;
                        float2 uvM = Rot(p * 0.5 * sM, -t * 0.14) + 0.5;
                        float2 uvC = Rot(p * 0.5 * sC,  t * 0.055) + 0.5;
                        half4 o4 = SAMPLE_TEXTURE2D_LOD(_OuterTex, sampler_OuterTex, uvO, 0);
                        half4 s4 = SAMPLE_TEXTURE2D_LOD(_SoftRingTex, sampler_SoftRingTex, uvS, 0);
                        half4 m4 = SAMPLE_TEXTURE2D_LOD(_SigilMidTex, sampler_SigilMidTex, uvM, 0);
                        half4 c4 = SAMPLE_TEXTURE2D_LOD(_SigilTex, sampler_SigilTex, uvC, 0);
                        float gO = saturate(prog / 0.22);
                        float gS = saturate((prog - 0.16) / 0.24);
                        float gM = saturate((prog - 0.38) / 0.28);
                        float gC = saturate((prog - 0.60) / 0.32);
                        // selo central pulsa com a bola no hold (não levanta o disco inteiro)
                        float pulseC = 1.0 + hold * (0.22 + 0.26 * (0.5 + 0.5 * sin(t * 11.0)));
                        float wO = CLuma(o4.rgb) * o4.a * gO * fo * 1.00;
                        float wS = CLuma(s4.rgb) * s4.a * gS * fo * 0.35;
                        float wM = CLuma(m4.rgb) * m4.a * gM * fo * 0.40;
                        float wC = CLuma(c4.rgb) * c4.a * gC * fo * 0.80 * pulseC;
                        art = o4.rgb * wO + s4.rgb * wS + m4.rgb * wM + c4.rgb * wC;
                        artA += saturate(wO + wS + wM + wC);
                    }
                    else
                    {
                        // fallback: 3 camadas da 09 (ou 1b/1c parciais) até as quatro artes chegarem
                        float2 uvO = Rot(p * 0.5,  t * 0.12) + 0.5;
                        float2 uvM = Rot(p * 0.5, -t * 0.22) + 0.5;
                        float2 uvI = Rot(p * 0.5,  t * 0.40) + 0.5;
                        half4 o4 = _UseOuterTex > 0.5 ? SAMPLE_TEXTURE2D_LOD(_OuterTex, sampler_OuterTex, uvO, 0)
                                                      : SAMPLE_TEXTURE2D_LOD(_RuneTex, sampler_RuneTex, uvO, 0);
                        half4 m4 = SAMPLE_TEXTURE2D_LOD(_RuneTex, sampler_RuneTex, uvM, 0);
                        half4 i4 = _UseSigilTex > 0.5 ? SAMPLE_TEXTURE2D_LOD(_SigilTex, sampler_SigilTex, uvI, 0)
                                                      : SAMPLE_TEXTURE2D_LOD(_RuneTex, sampler_RuneTex, uvI, 0);
                        float mo = _UseOuterTex > 0.5 ? 1.0 : (smoothstep(0.64, 0.69, r) * smoothstep(1.02, 0.97, r));
                        float mm = smoothstep(0.48, 0.52, r) * smoothstep(0.68, 0.64, r);
                        float mi = _UseSigilTex > 0.5 ? 1.0 : smoothstep(0.50, 0.46, r);
                        float lo = saturate(prog / 0.32);
                        float lm = saturate((prog - 0.28) / 0.34);
                        float li = saturate((prog - 0.55) / 0.38);
                        float wo = CLuma(o4.rgb) * o4.a * mo * lo * fo;
                        float wm = CLuma(m4.rgb) * m4.a * mm * lm * fo;
                        float wi = CLuma(i4.rgb) * i4.a * mi * li * fo;
                        art = (half3)(o4.rgb * wo * 1.15 + m4.rgb * wm * 1.05 + i4.rgb * wi * 1.20);
                        artA = saturate(wo + wm + wi);
                    }
                    bool dedicated = (_UseOuterTex > 0.5 && _UseSoftRing > 0.5 && _UseSigilTex > 0.5 && _UseSigilMid > 0.5);
                    if (dedicated)
                    {
                        // sem lift unsaturado; fill quase zero para a pedra aparecer entre as linhas
                        art *= (half3)_ColorA.rgb * 0.50 + (half3)_ColorB.rgb * 0.25;
                        col = (half3)_ColorB.rgb * fillE * 0.06
                            + art
                            + (half3)_ColorA.rgb * (frontLine * 0.85)
                            + (half3)_ColorB.rgb * rimI * 0.28 + (half3)_ColorA.rgb * rimI * 0.12;
                        col *= (1.0h + (half)hold * 0.06h);
                    }
                    else
                    {
                        art *= (half3)_ColorA.rgb * 0.45 + (half3)_ColorB.rgb * 0.30 + 0.20;
                        col = (half3)_ColorB.rgb * fillE * 0.45
                            + art
                            + (half3)_ColorA.rgb * (frontLine * 0.85)
                            + (half3)_ColorB.rgb * rimI * 0.40 + (half3)_ColorA.rgb * rimI * 0.18;
                        col *= (1.0h + (half)hold * 0.18h);
                    }
                    col = (half3)CTonemapHue((float3)col, 1.40);
                    float alphaA = saturate(0.06 + filled * (0.14 + 0.10 * energy) + artA * 0.50 + rim * 0.30) * (0.45 + 0.55 * prog);
                    return half4(col * _Intensity, alphaA);
                }

                float strobe = 0.6 + 0.4 * step(0.5, frac(t * 18.0));
                col = lerp(col, (half3)_ColorHot.rgb * (lines * 0.6 + rim * 1.3 + filled * 0.06 + rimGlow * 0.35) * strobe, hold * 0.35);
                col = (half3)CTonemapHue((float3)col, 1.40);
                float alpha = saturate(0.16 + filled * (0.30 + 0.25 * energy) + lines * 0.25 + rim * 0.5) * (0.45 + 0.55 * prog);
                return half4(col * _Intensity, alpha);
            }

            half3 SampleCrack(Texture2D tex, SamplerState smp, float2 uv)
            {
                half4 c = SAMPLE_TEXTURE2D_LOD(tex, smp, uv, 0);
                return c.rgb * c.a;
            }
            float CrackW(float age, float in0, float in1, float out0, float out1)
            {
                return smoothstep(in0, in1, age) * (out1 <= 0.0 ? 1.0 : (1.0 - smoothstep(out0, out1, age)));
            }

            half4 Cracks(float2 p, float3 wpos)
            {
                float R = _RadiusM;
                float r = length(p);
                float rm = r * R;
                float ang = atan2(p.y, p.x);
                float fade = saturate(_Fade);
                float2 uv = p * 0.5 + 0.5;
                float clip7 = 1.0 - smoothstep(0.96, 1.0, r); // nunca passa de 7,5 m
                if (_UseCrackSeq > 0.5)
                {
                    float age = _CrackAge;
                    // máscara radial que cresce até o raio de dano
                    float maskR = 1.0 - pow(1.0 - saturate(age / 0.55), 2.0);
                    float grow = 1.0 - smoothstep(maskR - 0.08, maskR, r);
                    float w04 = CrackW(age, 0.00, 0.05, 0.12, 0.28);
                    float w06 = CrackW(age, 0.08, 0.16, 0.24, 0.42);
                    float w02 = CrackW(age, 0.18, 0.32, 0.70, 1.40);
                    float w07 = CrackW(age, 0.22, 0.38, 0.70, 1.40);
                    float w08 = CrackW(age, 0.50, 1.10, -1.0, -1.0);
                    half3 c04 = SampleCrack(_CrackSpark, sampler_CrackSpark, uv) * w04 * (1.0 - smoothstep(0.16, 0.24, r));
                    half3 c06 = SampleCrack(_CrackSmall, sampler_CrackSmall, uv) * w06 * (1.0 - smoothstep(0.30, 0.40, r));
                    half3 c02 = SampleCrack(_CrackTex, sampler_CrackTex, uv) * w02 * grow;
                    half3 c07 = SampleCrack(_CrackOverflow, sampler_CrackOverflow, uv) * w07 * grow * clip7;
                    half3 c08 = SampleCrack(_CrackAftermath, sampler_CrackAftermath, uv) * w08 * grow * clip7;
                    half3 add = c04 + c06 + c02 + c07 + c08;
                    float crack = saturate(CLuma(add) * 1.4);
                    float heat = fade * fade;
                    // meios-tons magenta, bordas violeta/azul profundas, pontos quentes rosa;
                    // no esfriamento a luma da arte é recolorida em vermelho/âmbar (lava da arena), sem misturar violeta
                    half3 lava = half3(1.70h, 0.42h, 0.07h);
                    float ember = smoothstep(0.38, 0.95, age);
                    half3 mid = add * ((half3)_ColorA.rgb * 0.70 + (half3)_ColorB.rgb * 0.35) * heat;
                    half3 edge = (half3)_ColorB.rgb * exp(-rm * 0.7) * 0.22 * heat
                               + half3(0.06h, 0.08h, 0.28h) * (1.0h - (half)crack) * heat * 0.15h;
                    half3 pins = (half3)_ColorHot.rgb * saturate(crack * 1.6 - 0.85) * 0.18 * heat;
                    half3 col = mid + edge + pins;
                    half3 cool = (half)CLuma((float3)add) * lava * (0.65h + 0.55h * (half)heat);
                    col = lerp(col, cool, (half)ember);
                    col = (half3)CTonemapHue((float3)col, 1.35);
                    float scorch = (1.0 - smoothstep(0.15, 0.95, r)) * 0.35 * w08 + crack * 0.45;
                    return half4(col * _Intensity, saturate(scorch) * fade * clip7);
                }
                float crack;
                half3 cc = SAMPLE_TEXTURE2D_LOD(_CrackTex, sampler_CrackTex, uv, 0).rgb;
                if (_UseCrackTex > 0.5)
                {
                    crack = saturate(CLuma(cc) * 1.5);
                }
                else
                {
                    // fendas principais radiais (ondulam com ruído), afinando até a borda
                    float wob = (CNoise2(float2(rm * 1.3, _Seed * 7.0)) - 0.5) * 0.22 + (CNoise2(float2(rm * 4.1, _Seed + 3.0)) - 0.5) * 0.06;
                    float n = 9.0;
                    float sec = (ang + wob) / 6.2831853 * n + _Seed;
                    float id = floor(sec);
                    float lenK = 0.55 + 0.45 * CH1(float2(id, _Seed));
                    float dA = abs(frac(sec) - 0.5) / n * 6.2831853 * rm;     // metros até a fenda
                    float w = lerp(0.16, 0.025, saturate(r / lenK));
                    float main = CLine(dA, w) * step(r, lenK) * (0.45 + 0.75 * CNoise2(float2(rm * 2.3, id * 3.7)));
                    // galhos secundários
                    float sec2 = (ang - wob * 1.7) / 6.2831853 * 27.0 + _Seed * 3.1;
                    float lenK2 = 0.25 + 0.4 * CH1(float2(floor(sec2), _Seed + 1.0));
                    float dA2 = abs(frac(sec2) - 0.5) / 27.0 * 6.2831853 * rm;
                    float branch = CLine(dA2, lerp(0.07, 0.015, saturate(r / lenK2))) * step(r, lenK2) * step(0.12, r);
                    // estilhaços no centro (Voronoi)
                    float vor = CVoronoiEdge(wpos.xz * 1.15 + _Seed * 5.0);
                    float shatter = CLine(vor, 0.06) * (1.0 - smoothstep(0.18, 0.42, r));
                    crack = saturate(main + branch * 0.8 + shatter);
                }
                float edge = (1.0 - smoothstep(0.82, 1.0, r)) * (1.0 - smoothstep(0.96, 1.0, r));
                float heat = fade * fade;                                    // a brasa esfria antes do escurecimento
                float core = saturate(crack * 1.6 - 0.6);
                half3 lava = half3(1.70h, 0.42h, 0.07h);
                float ember = 1.0 - heat;
                half3 col = ((half3)_ColorA.rgb * crack * 0.70 + (half3)_ColorHot.rgb * core * 0.14) * heat * edge
                          + (half3)_ColorB.rgb * exp(-rm * 0.9) * 0.45 * heat;
                col = lerp(col, (half)crack * lava * (0.55h + 0.5h * (half)heat) * (half)edge, (half)ember);
                col = (half3)CTonemapHue((float3)col, 1.35);
                float scorch = (1.0 - smoothstep(0.15, 0.95, r)) * 0.62 + crack * 0.55;
                return half4(col * _Intensity, saturate(scorch * edge) * fade);
            }

            half4 DFrag(V i) : SV_Target
            {
                if (_Fade <= 0.001) discard;
                float2 suv = i.positionCS.xy / _ScaledScreenParams.xy;
            #if UNITY_REVERSED_Z
                float depth = SampleSceneDepth(suv);
            #else
                float depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, SampleSceneDepth(suv));
            #endif
                float3 wpos = ComputeWorldSpacePosition(suv, depth, UNITY_MATRIX_I_VP);
                float3 lp = TransformWorldToObject(wpos);
                if (abs(lp.y) > 0.5) discard;
                float2 p = lp.xz * 2.0;
                if (dot(p, p) > 1.0) discard;          // recorte EXATO no raio de dano
                float3 nrm = normalize(cross(ddy(wpos), ddx(wpos)));
                float ny = abs(nrm.y);
                // descontinuidade de profundidade (degrau de laje): ddx/ddy da normal quebra — não furar
                float deriv = length(ddx(wpos)) + length(ddy(wpos));
                float disc = saturate((deriv - 0.12) * 6.0);
                // topo das lajes (círculo rúnico): intensidade cheia. Faces verticais: no máx. 25% e
                // apagam para baixo a partir do lábio, runas só sugeridas. Sem buracos nos degraus.
                float topK = smoothstep(0.50, 0.82, ny);
                float sideN = 1.0 - smoothstep(0.32, 0.70, ny);
                float downFade = 1.0 - smoothstep(0.012, 0.20, max(0.0, -lp.y));
                float sideCap = _Mode < 0.5 ? 0.25 : 0.40; // rachaduras podem descer um pouco mais na pedra
                float sideAmt = sideN * downFade * sideCap;
                float upK = saturate(max(topK, sideAmt) + disc * downFade * sideCap);
                // só some no topo/fundo da caixa (personagens altos); janela larga no meio
                float hK = 1.0 - smoothstep(0.40, 0.5, abs(lp.y));
                half4 c = _Mode < 0.5 ? Telegraph(p, wpos) : Cracks(p, wpos);
                // laterais: desaturar um pouco (runas sugeridas; acento de lava fica no topo)
                if (sideN > 0.01)
                {
                    float sideMix = sideN * (1.0 - topK);
                    half3 dim = (half3)(CLuma((float3)c.rgb) * float3(0.25, 0.12, 0.55));
                    c.rgb = lerp(c.rgb, dim * 0.7h, (half)(sideMix * 0.75));
                }
                float k = upK * hK * (_Mode < 0.5 ? _Fade : 1.0);
                // telegraph é ADITIVO (alpha 0): nunca escurece o que não recebe, nem os degraus
                if (_Mode < 0.5) return half4(c.rgb * (half)k, 0);
                return c * (half)k;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
