Shader "PlanetDiscover/VFX/SacredGeometryField"
{
    Properties
    {
        _SacredTex ("Sacred Geometry Mandala (RGBA)", 2D) = "black" {}
        [HDR] _PrimaryColor ("Primary Field Color HDR", Color) = (0.14, 1.45, 2.65, 1.0)
        [HDR] _AccentGoldColor ("Sacred Gold Filigree HDR", Color) = (2.40, 1.85, 0.62, 1.0)
        [HDR] _ImpactColor ("Impact / Surge HDR", Color) = (3.40, 2.55, 1.15, 1.0)
        _FieldMode ("0=Shield Metatron, 1=Healing FlowerOfLife", Float) = 0.0
        _FlatMandalaMode ("0=3D Dome, 1=Floating Mandala Disc", Float) = 0.0
        _FresnelPower ("Crystal Rim Fresnel Power", Range(1.2, 6.5)) = 3.4
        _PatternScale ("Sacred Lattice Density", Float) = 5.5
        _FlowSpeed ("Harmonic Flow Speed", Float) = 0.55
        _ImpactFlash ("Impact / Pulse Surge (0..1)", Range(0.0, 1.0)) = 0.0
        _Alpha ("Global Field Opacity", Range(0.0, 1.5)) = 0.92
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+30"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SacredGeometryFieldForward"
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float3 viewDirWS   : TEXCOORD2;
                float3 posOS       : TEXCOORD3;
                half4  color       : COLOR;
            };

            TEXTURE2D(_SacredTex);
            SAMPLER(sampler_SacredTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _SacredTex_ST;
                half4 _PrimaryColor;
                half4 _AccentGoldColor;
                half4 _ImpactColor;
                float _FieldMode;
                float _FlatMandalaMode;
                float _FresnelPower;
                float _PatternScale;
                float _FlowSpeed;
                float _ImpactFlash;
                float _Alpha;
            CBUFFER_END

            // Distância exata para malha hexagonal + triângulos inscritos (Metatron / Merkaba Aegis)
            float2 HexGridSacred(float2 p)
            {
                const float2 s = float2(1.0, 1.7320508);
                float2 hC = floor(float2(p.x, p.y) / s);
                float4 h = float4(hC, floor((p - s * 0.5) / s) + 0.5);
                float2 a = p - (h.xy + 0.5) * s;
                float2 b = p - (h.zw + 0.5) * s;
                float2 gv = dot(a, a) < dot(b, b) ? a : b;

                // Borda hexagonal nítida
                float2 ap = abs(gv);
                float hexDist = max(dot(ap, normalize(s)), ap.x);
                float hexLine = smoothstep(0.455, 0.495, hexDist);

                // Estrela de 6 pontas / triângulos sagrados internos (Merkaba)
                float triA = abs(gv.y + 0.16);
                float triB = abs(dot(gv, float2(0.8660254, -0.5)) + 0.16);
                float triC = abs(dot(gv, float2(-0.8660254, -0.5)) + 0.16);
                float invA = abs(-gv.y + 0.16);
                float invB = abs(dot(-gv, float2(0.8660254, -0.5)) + 0.16);
                float invC = abs(dot(-gv, float2(-0.8660254, -0.5)) + 0.16);

                float starEdge1 = min(triA, min(triB, triC));
                float starEdge2 = min(invA, min(invB, invC));
                float starLine = (1.0 - smoothstep(0.012, 0.036, min(starEdge1, starEdge2))) * smoothstep(0.48, 0.36, hexDist);

                // Nó luminoso central de Metatron
                float nodeDot = exp(-dot(gv, gv) * 58.0);
                return float2(saturate(hexLine + nodeDot * 0.65), saturate(starLine + nodeDot * 0.55));
            }

            // Flor da Vida / Semente da Vida matemática (círculos sagrados entrelaçados de Cura)
            float2 FlowerOfLifeSacred(float2 p)
            {
                const float2 s = float2(1.0, 1.7320508);
                float2 gvA = frac(p / s) * s - s * 0.5;
                float2 gvB = frac((p + s * 0.5) / s) * s - s * 0.5;

                // 7 círculos entrelaçados (centro + 6 pétalas da Semente da Vida)
                float ringA = 1.0 - smoothstep(0.018, 0.052, abs(length(gvA) - 0.5));
                float ringB = 1.0 - smoothstep(0.018, 0.052, abs(length(gvB) - 0.5));

                float2 gvC = frac((p + float2(0.5, 0.0)) / s) * s - s * 0.5;
                float2 gvD = frac((p + float2(0.0, 0.8660254)) / s) * s - s * 0.5;
                float ringC = 1.0 - smoothstep(0.018, 0.052, abs(length(gvC) - 0.5));
                float ringD = 1.0 - smoothstep(0.018, 0.052, abs(length(gvD) - 0.5));

                float flowerLines = saturate(max(max(ringA, ringB), max(ringC, ringD) * 0.85));
                // Nós luminosos nas intersecções das pétalas
                float petalIntersections = saturate((ringA * ringB + ringC * ringD) * 2.2);
                return float2(flowerLines, petalIntersections);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 pos = IN.positionOS.xyz;

                // Respiração harmônica sutil da geometria sagrada no modo domo 3D
                if (_FlatMandalaMode < 0.5)
                {
                    float breath = sin(_Time.y * (1.8 + _FieldMode * 1.1) + pos.y * 5.0 + pos.z * 3.5) * 0.008;
                    pos += normalize(IN.normalOS + float3(0.0, 0.0001, 0.0)) * (breath + _ImpactFlash * 0.025);
                }

                float3 posWS = TransformObjectToWorld(pos);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                OUT.normalWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                OUT.viewDirWS = normalize(GetWorldSpaceViewDir(posWS));
                OUT.posOS = pos;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _FlowSpeed;

                // ===============================================================
                // MODO 1: DISCO / SELO HOLOGRÁFICO DE MANDALA SAGRADA FLUTUANTE
                // ===============================================================
                if (_FlatMandalaMode >= 0.5)
                {
                    float2 centered = IN.uv - 0.5;
                    float dist = length(centered);
                    float edgeFade = smoothstep(0.495, 0.44, dist);

                    half4 tex = SAMPLE_TEXTURE2D(_SacredTex, sampler_SacredTex, IN.uv);
                    half texLum = max(tex.r, max(tex.g, tex.b));

                    // Pulso radial harmônico saindo do centro da mandala
                    float wave = 0.72 + 0.28 * sin(dist * 26.0 - t * 4.8);
                    float impactRing = exp(-pow((dist - frac(_Time.y * 1.45) * 0.48) / 0.045, 2.0)) * _ImpactFlash;

                    // Separa naturalmente o dourado sagrado do tom primário (ciano no escudo / esmeralda na cura)
                    half goldFactor = saturate((tex.r - tex.b * 0.65h) * 2.2h);
                    half3 tint = lerp(_PrimaryColor.rgb, _AccentGoldColor.rgb, goldFactor * 0.85h);

                    half3 rgb = tex.rgb * tint * (half)(0.78 + 0.42 * wave)
                              + _ImpactColor.rgb * (half)(impactRing * 1.15 + texLum * _ImpactFlash * 0.75);
                    rgb *= (half)(edgeFade * _Alpha) * IN.color.rgb * IN.color.a;
                    return half4(rgb, 1.0h);
                }

                // ===============================================================
                // MODO 0: DOMO 3D CRISTALINO COM GEOMETRIA SAGRADA (ZERO OPAQUE / ZERO CORTE SECO!)
                // ===============================================================
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDirWS);
                float ndv = saturate(abs(dot(N, V)));

                // Envelope suave na silhueta externa (zero borda oval recortada!) + centro cristalino transparente
                float outerEdgeFeather = smoothstep(0.01, 0.22, ndv);
                float rimFeather = smoothstep(0.0, 0.16, ndv);
                float fresnel = pow(max(1.0 - ndv, 0.0001), _FresnelPower);
                float crystalRim = fresnel * rimFeather;
                float coreGlass = (0.006 + 0.036 * pow(max(1.0 - ndv, 0.0001), 2.2)) * outerEdgeFeather;

                float3 dirOS = normalize(IN.posOS + float3(0.0, 0.0001, 0.0));
                float lon = atan2(dirOS.x, dirOS.z) / 6.2831853 + 0.5;
                float lat = asin(clamp(dirOS.y, -1.0, 1.0)) / 3.1415926 + 0.5;

                // Coordenadas esféricas livres de distorção severa
                float2 domeUV = float2(lon * _PatternScale * 2.0, lat * _PatternScale);

                // Projeção planar limpa da Mandala Sagrada nos polos (topo/base) e na proa/popa (Z)
                float2 polarUV = dirOS.xz * 0.46 + 0.5;
                float2 bowUV   = dirOS.xy * 0.46 + 0.5;
                float polarMask = smoothstep(0.42, 0.78, abs(dirOS.y));
                float bowMask   = smoothstep(0.55, 0.88, abs(dirOS.z));

                // Rotação suave das mandalas projetadas sobre a cúpula
                float ca = cos(t * 0.45);
                float sa = sin(t * 0.45);
                float2 rotPolar = mul(float2x2(ca, -sa, sa, ca), polarUV - 0.5) + 0.5;
                float2 rotBow   = mul(float2x2(ca, sa, -sa, ca), bowUV - 0.5) + 0.5;

                half4 mandalaPolar = SAMPLE_TEXTURE2D(_SacredTex, sampler_SacredTex, rotPolar) * (half)polarMask;
                half4 mandalaBow   = SAMPLE_TEXTURE2D(_SacredTex, sampler_SacredTex, rotBow) * (half)bowMask;
                half3 mandalaRgb   = mandalaPolar.rgb + mandalaBow.rgb * 0.85h;
                half mandalaLum    = max(mandalaRgb.r, max(mandalaRgb.g, mandalaRgb.b));

                float2 sacred;
                float scanWave;
                if (_FieldMode < 0.5)
                {
                    // ESCUDO: Metatron + Merkaba Hexagrama + Onda de varredura frontal->traseira
                    sacred = HexGridSacred(domeUV + float2(t * 0.16, -t * 0.09));
                    float scanSin = sin(dirOS.z * 9.0 - _Time.y * 4.4) * 0.5 + 0.5;
                    scanWave = pow(scanSin, 9.0);
                }
                else
                {
                    // CURA: Flor da Vida + Semente da Vida + Hélice Bio-Harmônica ascendente
                    sacred = FlowerOfLifeSacred(domeUV + float2(-t * 0.12, -t * 0.24));
                    float helix = sin(lon * 6.2831853 * 3.0 + dirOS.y * 10.0 - _Time.y * 3.6) * 0.5 + 0.5;
                    scanWave = pow(helix, 8.0);
                }

                // Linhas sagradas nítidas e finas (mais fortes nas bordas, delicadas no centro para nunca tampar a nave!)
                float patternVis = (0.18 + 0.82 * crystalRim) * outerEdgeFeather;
                half3 latticeCol = _PrimaryColor.rgb * (half)(sacred.x * 0.52 * patternVis)
                                 + _AccentGoldColor.rgb * (half)(sacred.y * 0.58 * (0.24 + 0.76 * crystalRim) * outerEdgeFeather);

                // Brilho da mandala sagrada gravada na cúpula
                half3 sealCol = lerp(_PrimaryColor.rgb, _AccentGoldColor.rgb, 0.48h) * (mandalaLum * (half)((0.32 + 0.68 * crystalRim) * outerEdgeFeather));

                // Borda cristalina suave + onda harmônica (zero filme branco no centro!)
                half3 rimCol = lerp(_PrimaryColor.rgb, _AccentGoldColor.rgb, (half)(0.20 + 0.42 * scanWave))
                             * (half)(crystalRim * 0.76 + coreGlass * 0.35 + scanWave * 0.22 * outerEdgeFeather);

                // Onda de impacto restrita à geometria sagrada + borda cristalina (remove o banho branco uniforme 0.32!)
                float impactMask = (crystalRim * 0.62 + sacred.x * 0.72 + sacred.y * 0.48 + (float)mandalaLum * 0.52 + scanWave * 0.28) * outerEdgeFeather;
                half3 impactCol = _ImpactColor.rgb * (half)(_ImpactFlash * impactMask);

                // Suaviza fortemente o verso para nunca duplicar intensidade de forma leitosa
                float backDamp = (dot(N, V) >= 0.0) ? 1.0 : 0.16;
                half3 finalRgb = (latticeCol + sealCol + rimCol + impactCol) * (half)(backDamp * _Alpha) * IN.color.rgb * IN.color.a;
                return half4(finalRgb, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
