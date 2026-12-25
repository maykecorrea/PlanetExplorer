Shader "PlanetDiscover/VFX/HangarJetTurbineIdle"
{
    Properties
    {
        _NoiseTex ("Plasma Turbulence Noise", 2D) = "white" {}
        [HDR] _CoreColor ("White-Hot Core HDR", Color) = (3.60, 3.30, 2.55, 1.0)
        [HDR] _OuterColor ("Primary Flame HDR", Color) = (3.20, 1.12, 0.14, 1.0)
        [HDR] _WakeColor ("Cooling Outer Wake HDR", Color) = (1.45, 0.18, 0.03, 1.0)
        [HDR] _MachColor ("Mach Shock Diamond HDR", Color) = (0.85, 0.72, 1.85, 1.0)
        _LayerMode ("0=TurbineIris, 1=IdlePlume, 2=HeatHazeCone", Float) = 1.0
        _FlameStyle ("0=AfterburnerJet, 1=SolarPlasma, 2=IonCryo, 3=VoltaicStorm, 4=AbyssalVoid", Float) = 0.0
        _IdleIntensity ("Idle Breathing Intensity", Range(0.0, 2.8)) = 0.95
        _SpinSpeed ("Turbine Spin / Flow Speed", Float) = 3.8
        _BladeCount ("Turbine Fan Blades", Range(4.0, 24.0)) = 14.0
        _MachCount ("Standing Mach Diamonds", Range(1.0, 7.0)) = 3.2
        _FresnelPower ("Silhouette Edge Softness", Range(0.6, 5.0)) = 2.1
        _Alpha ("Global Alpha", Range(0.0, 1.5)) = 0.92
        _Seed ("Per-Nozzle Phase Seed", Float) = 0.0
        [HideInInspector] _SrcBlend ("Src Blend", Float) = 5.0
        [HideInInspector] _DstBlend ("Dst Blend", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+18"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VFX_HangarJetTurbineIdle"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            Cull Off
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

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
                float3 normalWS    : TEXCOORD0;
                float3 viewDirWS   : TEXCOORD1;
                float2 uv          : TEXCOORD2;
                half4  color       : COLOR;
            };

            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseTex_ST;
                half4  _CoreColor;
                half4  _OuterColor;
                half4  _WakeColor;
                half4  _MachColor;
                float  _LayerMode;
                float  _FlameStyle;
                half   _IdleIntensity;
                float  _SpinSpeed;
                float  _BladeCount;
                float  _MachCount;
                half   _FresnelPower;
                half   _Alpha;
                float  _Seed;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float t = _Time.y + _Seed;

                // Malha da pluma se estende ao longo de -Z (radial em X e Y — corrigido flutter radial!)
                if (_LayerMode > 0.5 && _LayerMode < 1.5)
                {
                    float axial = saturate(IN.uv.y);
                    float isJet = (_FlameStyle < 1.5 || _FlameStyle > 3.5) ? 1.0 : 0.65;
                    float amp = (0.036 + 0.022 * sin(t * 14.5)) * isJet;
                    float flutter = (sin(t * 42.0 + axial * 17.0) * amp
                                   + sin(t * 73.0 - axial * 25.0) * (amp * 0.48)) * axial;
                    posOS.x *= (1.0 + flutter);
                    posOS.y *= (1.0 + flutter);
                }
                else if (_LayerMode >= 1.5)
                {
                    float axial = saturate(IN.uv.y);
                    float shimmer = sin(t * 13.0 + axial * 11.0) * 0.048 * axial
                                  + cos(t * 21.5 - axial * 18.0) * 0.024 * axial;
                    posOS.x *= (1.0 + shimmer);
                    posOS.y *= (1.0 + shimmer);
                }

                float3 posWS = TransformObjectToWorld(posOS);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 fragTurbineIris(Varyings IN, float t)
            {
                // Cavidade profunda de turbina a jato / pós-combustor com pás giratórias, spraybars e anéis de ignição
                float2 p = IN.uv * 2.0 - 1.0;
                float r = length(p);
                if (r > 1.0) discard;

                float ang = atan2(p.y, p.x);
                float breath = 0.88 + 0.08 * sin(t * 9.5) + 0.05 * sin(t * 23.0 + 1.1);

                // Pás densas do compressor + contra-pás do estator criando profundidade mecânica real
                float rotorWave = sin(ang * _BladeCount - t * _SpinSpeed * 1.45 + r * 3.1) * 0.5 + 0.5;
                float statorWave = sin(ang * (_BladeCount * 0.5) + t * (_SpinSpeed * 0.35)) * 0.5 + 0.5;
                float bladeZone = smoothstep(0.18, 0.30, r) * (1.0 - smoothstep(0.78, 0.94, r));
                half bladesLit = lerp(1.0h, (half)(0.10 + 0.90 * pow(rotorWave, 2.2)), (half)bladeZone);
                half vaneShadow = lerp(1.0h, (half)(0.42 + 0.58 * statorWave), (half)bladeZone);

                // Spraybars radiais do pós-combustor (característica real de caças F-16/F-22/F-35!)
                float sprayBar = pow(max(0.0, sin(ang * 8.0 + 0.4)), 6.0) * smoothstep(0.32, 0.44, r) * (1.0 - smoothstep(0.74, 0.86, r));

                float2 swirlUv1 = float2(ang * 0.318309 + t * 0.28, r * 1.65 - t * 0.72);
                float2 swirlUv2 = float2(ang * 0.477464 - t * 0.21, r * 2.55 - t * 1.12);
                half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, swirlUv1).r;
                half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, swirlUv2).r;
                half swirl = saturate(n1 * 0.54h + n2 * 0.58h);

                half edgeFade = 1.0h - smoothstep(0.84h, 1.0h, (half)r);
                half chamberMask = 1.0h - smoothstep(0.78h, 0.99h, (half)r);

                // Interior escuro queimado (soot / aço temperado) para altíssimo contraste contra o fogo interno!
                half3 deepChamber = _WakeColor.rgb * 0.07h + half3(0.009h, 0.010h, 0.014h);

                half hubGlow = exp(-(half)(r * r) * 14.0h) * (0.78h + 0.24h * swirl);
                half ringOuter = exp(-pow((half)(r - 0.70), 2.0h) * 85.0h) * (0.68h + 0.42h * swirl);
                half ringInner = exp(-pow((half)(r - 0.42), 2.0h) * 95.0h) * (0.50h + 0.36h * swirl);
                half outerBloom = (1.0h - smoothstep(0.28h, 0.90h, (half)r)) * (0.20h + 0.56h * swirl);

                // Centelhas de ignição / arcos voltaicos girando no anel queimador
                float arcFreq = (_FlameStyle > 2.5 && _FlameStyle < 3.5) ? 5.0 : 3.0;
                float arcWave = sin(ang * arcFreq + t * (_SpinSpeed * 2.1) + n1 * 4.8) * 0.5 + 0.5;
                half sparkArc = pow(max((half)arcWave, 0.0001h), 9.5h) * ringOuter * 1.25h;

                half3 fireGlow = _OuterColor.rgb * outerBloom * bladesLit * vaneShadow * 0.82h;
                fireGlow += lerp(_OuterColor.rgb, _CoreColor.rgb, 0.38h) * (ringOuter * 0.72h + ringInner * bladesLit * 0.68h + (half)sprayBar * 0.58h);
                fireGlow += _MachColor.rgb * sparkArc * 0.78h;
                fireGlow += _CoreColor.rgb * (hubGlow * 0.95h);
                fireGlow *= (half)(breath * _IdleIntensity);

                half glowMask = saturate(outerBloom * 0.48h + hubGlow * 0.92h + ringOuter * 0.88h + ringInner * 0.52h + (half)sprayBar * 0.38h);
                half3 rgb = lerp(deepChamber, deepChamber + fireGlow, glowMask);
                half alpha = saturate((chamberMask * 0.96h + ringOuter * 0.72h + hubGlow * 0.95h) * edgeFade * _Alpha * IN.color.a);
                return half4(rgb * IN.color.rgb, alpha);
            }

            half4 fragIdlePlume(Varyings IN, float t)
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                half facing = saturate((half)abs(dot(n, v)));
                half radialSoft = pow(max(facing, 0.0001h), _FresnelPower);

                float axial = saturate(IN.uv.y); // 0 = saída do bocal, 1 = ponta da chama
                float isCombustion = (_FlameStyle < 1.5 || _FlameStyle > 3.5) ? 1.0 : 0.35;
                float breath = 0.85 + 0.10 * sin(t * 9.2) + 0.06 * sin(t * 24.5 + 0.9) + 0.03 * sin(t * 43.0);
                float flow = _SpinSpeed * (1.28 + 0.38 * isCombustion);

                // Turbulência multi-escala contra-rotativa simulando jato supersônico rasgando o ar
                float2 uv1 = float2(IN.uv.x * 2.2 + t * 0.42, axial * 1.55 - t * flow);
                float2 uv2 = float2(IN.uv.x * 3.6 - t * 0.31, axial * 2.85 - t * flow * 1.55);
                half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv1).r;
                half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv2).r;
                half turb = saturate(n1 * 0.54h + n2 * 0.62h);

                // Línguas helicoidais de fogo / plasma que lambem para fora
                float tonguePhase = (IN.uv.x * 3.0 + axial * 1.65) * 6.2831853 - t * (7.5 + 4.0 * isCombustion) + (n1 - 0.5) * 2.4;
                float tonguePhaseB = (IN.uv.x * 4.0 - axial * 2.45) * 6.2831853 - t * (10.5 + 5.0 * isCombustion) - (n2 - 0.5) * 2.1;
                half tongue = pow(max((half)(sin(tonguePhase) * 0.5 + 0.5) * 0.60h + (half)(sin(tonguePhaseB) * 0.5 + 0.5) * 0.40h, 0.0001h), 2.1h);

                // Para fogo realista de caça, a ponta rasga em línguas irregulares em vez de morrer num cone perfeito!
                half raggedCut = lerp(1.0h, saturate(0.45h + turb * 0.85h + tongue * 0.45h - (half)(axial * 0.55)), (half)isCombustion);
                half nozzleEntry = smoothstep(0.0h, 0.06h, (half)axial);
                half tailFade = pow(max(saturate(1.0h - (half)axial), 0.0001h), lerp(1.75h, 1.48h, (half)isCombustion));
                half axialMask = nozzleEntry * tailFade * raggedCut;

                // Diamantes de choque Mach estacionários (azul-violeta/branco perto do bocal -> quente/âmbar atrás!)
                float machFreq = _MachCount;
                float machWaveRaw = cos(axial * machFreq * 6.2831853 - t * 6.8) * 0.5 + 0.5;
                half machEnvelope = (1.0h - smoothstep(0.0h, 0.82h, (half)axial)) * smoothstep(0.03h, 0.14h, (half)axial);
                half machDiamond = pow(max((half)machWaveRaw, 0.0001h), 5.2h) * pow(max(facing, 0.0001h), 2.6h) * machEnvelope;
                half3 machTint = lerp(_MachColor.rgb, _CoreColor.rgb, saturate((half)axial * 0.68h + 0.25h));

                // Arco voltaico extra para Lança-Relâmpago Catedral (FlameStyle == 3)
                half voltaicCrack = 0.0h;
                if (_FlameStyle > 2.5 && _FlameStyle < 3.5)
                {
                    float bolt = abs(sin((IN.uv.x * 6.0 + n1 * 3.8) * 3.14159 - t * 18.0));
                    voltaicCrack = pow(max(1.0h - (half)bolt, 0.0001h), 9.0h) * (1.0h - (half)axial * 0.4h);
                }

                // Rampa térmica realista: garganta branco-quente -> corpo âmbar/laranja (ou solar/ion/abissal) -> cauda fumegante
                half coreMask = pow(max(facing, 0.0001h), 2.85h) * pow(max(saturate(1.0h - (half)axial * 1.22h), 0.0001h), 1.38h);
                half throatGlow = pow(max(facing, 0.0001h), 1.9h) * exp(-(half)axial * 5.2h);
                half3 bodyHue = lerp(_OuterColor.rgb, _WakeColor.rgb, smoothstep(0.18h, 0.92h, (half)axial + (0.35h - turb * 0.35h)));

                half3 rgb = bodyHue * (0.38h + 0.92h * turb + tongue * 0.72h);
                rgb += _CoreColor.rgb * (coreMask * 1.05h + throatGlow * 0.95h + voltaicCrack * 1.45h);
                rgb += machTint * (machDiamond * 1.55h);
                rgb *= (half)(breath * _IdleIntensity);

                half alpha = saturate((radialSoft * (0.32h + 0.62h * turb + tongue * 0.34h) + machDiamond * 0.48h + throatGlow * 0.35h + voltaicCrack * 0.42h)
                                      * axialMask * _Alpha * IN.color.a);
                return half4(rgb * IN.color.rgb, alpha);
            }

            half4 fragHeatHaze(Varyings IN, float t)
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                half facing = saturate((half)abs(dot(n, v)));
                half radialSoft = pow(max(facing, 0.0001h), _FresnelPower);

                float axial = saturate(IN.uv.y);
                float2 uv1 = float2(IN.uv.x * 2.4 + sin(t * 2.6 + axial * 4.8) * 0.09, axial * 1.9 - t * (_SpinSpeed * 0.85));
                float2 uv2 = float2(IN.uv.x * 4.0 - cos(t * 2.1 + axial * 6.5) * 0.07, axial * 2.9 - t * (_SpinSpeed * 1.25));
                half w1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv1).r;
                half w2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv2).r;
                half ripple = saturate(abs(w1 - w2) * 2.35h);

                half band = sin(axial * 19.0 - t * 9.5 + w1 * 5.2) * 0.5h + 0.5h;
                half entry = smoothstep(0.0h, 0.12h, (half)axial);
                half tail = pow(max(saturate(1.0h - (half)axial), 0.0001h), 1.42h);
                half mask = radialSoft * entry * tail;

                half3 hazeTint = lerp(_WakeColor.rgb * 0.90h, lerp(_OuterColor.rgb, _CoreColor.rgb, 0.38h), band);
                half3 rgb = hazeTint * (0.28h + 0.78h * ripple) * (half)_IdleIntensity;
                half alpha = saturate(mask * (0.14h + 0.28h * ripple) * _Alpha * IN.color.a);
                return half4(rgb * IN.color.rgb, alpha);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y + _Seed;
                if (_LayerMode < 0.5) return fragTurbineIris(IN, t);
                if (_LayerMode < 1.5) return fragIdlePlume(IN, t);
                return fragHeatHaze(IN, t);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
