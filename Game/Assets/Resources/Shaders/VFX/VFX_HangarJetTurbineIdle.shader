Shader "PlanetDiscover/VFX/HangarJetTurbineIdle"
{
    Properties
    {
        _NoiseTex ("Plasma Turbulence Noise", 2D) = "white" {}
        [HDR] _CoreColor ("Ion Core HDR", Color) = (0.32, 1.58, 3.05, 1.0)
        [HDR] _OuterColor ("Primary Ion Plasma HDR", Color) = (0.05, 0.78, 2.42, 1.0)
        [HDR] _WakeColor ("Deep Sapphire Wake HDR", Color) = (0.02, 0.22, 1.28, 1.0)
        [HDR] _MachColor ("Mach Shock Diamond HDR", Color) = (0.26, 1.88, 3.25, 1.0)
        _LayerMode ("0=TurbineIris, 1=IdlePlume, 2=HeatHazeCone", Float) = 1.0
        _FlameStyle ("0=AfterburnerJet, 1=SolarPlasma, 2=IonCryo, 3=VoltaicStorm, 4=AbyssalVoid", Float) = 2.0
        _IdleIntensity ("Idle Breathing Intensity", Range(0.0, 2.8)) = 0.85
        _SpinSpeed ("Turbine Spin / Flow Speed", Float) = 3.8
        _BladeCount ("Turbine Fan Blades", Range(4.0, 24.0)) = 14.0
        _MachCount ("Standing Mach Diamonds", Range(1.0, 7.0)) = 3.2
        _FresnelPower ("Silhouette Edge Softness", Range(0.6, 5.0)) = 2.1
        _Alpha ("Global Alpha", Range(0.0, 1.5)) = 0.85
        _RecessDepth ("Cavity Parallax Depth", Range(0.0, 0.85)) = 0.42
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
                float3 positionWS  : TEXCOORD3;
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
                float  _RecessDepth;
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
                OUT.positionWS = posWS;
                OUT.color = IN.color;
                return OUT;
            }

            half4 fragTurbineIris(Varyings IN, float t)
            {
                // Recessed jet ion cavity with view-dependent 3D parallax, dark metallic vane gaps, and feathered rim.
                float2 p = IN.uv * 2.0 - 1.0;
                float rOuter = length(p);
                if (rOuter > 1.0) discard;

                // Parallax ray projection into the nozzle cavity (+Z is deeper inside the bell, away from viewer at -Z).
                // Surface sits at z=0 with unit view vector vOS pointing to eye (normally vOS.z < 0),
                // so projecting along -vOS to z=+depth gives pInner = p - (vOS.xy / abs(vOS.z)) * depth.
                // Project onto orthonormalized object axes so TurbineIrisDisc's non-uniform (r, r, 1) scale cannot distort parallax.
                float3 rawVWS = GetWorldSpaceViewDir(IN.positionWS);
                float3 vWS = rawVWS * rsqrt(max(dot(rawVWS, rawVWS), 1e-8));
                float3 axisX = TransformObjectToWorldDir(float3(1.0, 0.0, 0.0), true);
                float3 axisY = TransformObjectToWorldDir(float3(0.0, 1.0, 0.0), true);
                float3 axisZ = TransformObjectToWorldDir(float3(0.0, 0.0, 1.0), true);
                float3 vOS = float3(dot(vWS, axisX), dot(vWS, axisY), dot(vWS, axisZ));
                float vz = max(0.32, abs(vOS.z));
                float2 pInner = p - clamp(vOS.xy / vz, -0.85, 0.85) * (_RecessDepth * 0.48);
                float r = length(pInner);

                float ang = (dot(pInner, pInner) > 1e-8) ? atan2(pInner.y, pInner.x) : 0.0;
                float ang01 = ang * 0.15915494; // 1 / (2*PI) * integer wraps preserves atan2 seam continuity
                float breath = 0.88 + 0.08 * sin(t * 9.5) + 0.05 * sin(t * 23.0 + 1.1);

                // Compressor rotor blades + counter-stator vanes with dark metallic gaps between lit blades
                float bladeInt = max(4.0, round(_BladeCount));
                float statorInt = max(2.0, round(bladeInt * 0.5));
                float rotorWave = sin(ang * bladeInt - t * _SpinSpeed * 1.45 + r * 3.6) * 0.5 + 0.5;
                float statorWave = sin(ang * statorInt + t * (_SpinSpeed * 0.35)) * 0.5 + 0.5;
                float bladeZone = smoothstep(0.16, 0.28, r) * (1.0 - smoothstep(0.72, 0.90, r));
                half bladesLit = lerp(1.0h, (half)(0.06 + 0.94 * pow(max(rotorWave, 0.0001), 2.8)), (half)bladeZone);
                half vaneShadow = lerp(1.0h, (half)(0.24 + 0.76 * pow(max(statorWave, 0.0001), 1.4)), (half)bladeZone);

                // Radial injector spraybars recessed deep inside the throat
                float sprayBar = pow(max(0.0001, sin(ang * 8.0 + 0.4)), 7.0) * smoothstep(0.28, 0.40, r) * (1.0 - smoothstep(0.68, 0.80, r));

                float2 swirlUv1 = TRANSFORM_TEX(float2(ang01 * 2.0 + t * 0.28, r * 1.65 - t * 0.72), _NoiseTex);
                float2 swirlUv2 = TRANSFORM_TEX(float2(ang01 * 3.0 - t * 0.21, r * 2.55 - t * 1.12), _NoiseTex);
                half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, swirlUv1).r;
                half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, swirlUv2).r;
                half swirl = saturate(n1 * 0.54h + n2 * 0.58h);

                // Inner barrel wall occlusion (parallax-shifted) + soft feathered rim (no pasted sticker edge)
                half wallMask = (half)(1.0 - smoothstep(0.66, 0.96, r));
                half innerVis = wallMask * (half)smoothstep(0.0, 0.18, 1.0 - rOuter);
                half edgeFade = (half)(1.0 - smoothstep(0.66, 0.96, rOuter));
                half chamberMask = (half)(1.0 - smoothstep(0.58, 0.95, rOuter));

                // Deep gunmetal-sapphire cavity shadow framing the recessed electric ion core
                half3 deepChamber = _WakeColor.rgb * 0.05h + half3(0.004h, 0.010h, 0.026h);
                half barrelBounce = (1.0h - wallMask) * (half)smoothstep(0.0, 0.22, 1.0 - rOuter) * (0.35h + 0.65h * swirl);
                deepChamber += _WakeColor.rgb * (barrelBounce * 0.08h);

                half hubGlow = exp(-(half)(r * r) * 15.0h) * (0.76h + 0.24h * swirl) * innerVis;
                half dOuter = (half)(r - 0.64);
                half dInner = (half)(r - 0.39);
                half ringOuter = exp(-(dOuter * dOuter) * 95.0h) * (0.62h + 0.38h * swirl) * innerVis;
                half ringInner = exp(-(dInner * dInner) * 105.0h) * (0.48h + 0.36h * swirl) * innerVis;
                half outerBloom = (half)(1.0 - smoothstep(0.24, 0.86, r)) * (0.18h + 0.52h * swirl) * innerVis;

                // Ion ignition arcs spinning around the inner combustor ring
                float arcFreq = (_FlameStyle > 2.5 && _FlameStyle < 3.5) ? 5.0 : 3.0;
                float arcWave = sin(ang * arcFreq + t * (_SpinSpeed * 2.1) + n1 * 4.8) * 0.5 + 0.5;
                half sparkArc = pow(max((half)arcWave, 0.0001h), 10.0h) * ringOuter * 1.15h;

                half3 fireGlow = _WakeColor.rgb * (outerBloom * 0.36h * (0.35h + 0.65h * bladesLit));
                fireGlow += _OuterColor.rgb * outerBloom * bladesLit * vaneShadow * 0.78h;
                fireGlow += lerp(_OuterColor.rgb, _CoreColor.rgb, 0.40h) * (ringOuter * 0.66h * vaneShadow + ringInner * bladesLit * 0.64h + (half)sprayBar * innerVis * 0.48h * vaneShadow);
                fireGlow += _MachColor.rgb * sparkArc * 0.72h;
                fireGlow += _CoreColor.rgb * (hubGlow * 0.88h);
                fireGlow *= (half)(breath * _IdleIntensity);

                half glowMask = saturate(outerBloom * 0.46h + hubGlow * 0.92h + ringOuter * 0.82h + ringInner * 0.54h + (half)sprayBar * innerVis * 0.36h);
                half3 rgb = lerp(deepChamber, deepChamber + fireGlow, glowMask);
                half alpha = saturate((chamberMask * 0.90h + ringOuter * 0.58h + hubGlow * 0.88h) * edgeFade * _Alpha * IN.color.a);
                return half4(rgb * IN.color.rgb, alpha);
            }

            half4 fragIdlePlume(Varyings IN, float t)
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                half facing = saturate((half)abs(dot(n, v)));
                // Exhaust axis is -Z in object space; non-uniform (r, r, plumeLen) scaling crushes inverse-transpose n.z near 0 deg aft.
                float3 axisWS = TransformObjectToWorldDir(float3(0.0, 0.0, -1.0), true);
                half axisAlign = saturate((half)abs(dot(axisWS, v)));
                half aftCone = (half)smoothstep(0.18, 0.92, axisAlign);
                half softFresnel = max(0.85h, _FresnelPower * 0.72h);
                half radialSoft = pow(max(facing, 0.0001h), softFresnel);

                float axial = saturate(IN.uv.y); // 0 = nozzle throat inside bell, 1 = exhaust tip
                float isCombustion = (_FlameStyle < 1.5 || _FlameStyle > 3.5) ? 1.0 : 0.35;
                float breath = 0.85 + 0.10 * sin(t * 9.2) + 0.06 * sin(t * 24.5 + 0.9) + 0.03 * sin(t * 43.0);
                float flow = _SpinSpeed * (1.28 + 0.38 * isCombustion);

                // Seamless counter-rotating turbulence with trig ripple fallback when _NoiseTex is white
                float2 uv1 = TRANSFORM_TEX(float2(IN.uv.x * 2.0 + t * 0.42, axial * 1.55 - t * flow), _NoiseTex);
                float2 uv2 = TRANSFORM_TEX(float2(IN.uv.x * 4.0 - t * 0.31, axial * 2.85 - t * flow * 1.55), _NoiseTex);
                half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv1).r;
                half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv2).r;
                float trigTurb = 0.5
                    + 0.28 * sin((IN.uv.x * 3.0 + axial * 2.2) * 6.2831853 - t * (flow * 2.2))
                    + 0.22 * cos((IN.uv.x * 5.0 - axial * 3.4) * 6.2831853 - t * (flow * 3.1));
                half flatNoise = smoothstep(0.96h, 0.995h, n1 * n2);
                half n1Eff = lerp(n1, (half)trigTurb, flatNoise);
                half n2Eff = lerp(n2, (half)(1.0 - trigTurb), flatNoise);
                half turb = saturate(lerp(n1 * 0.54h + n2 * 0.62h, (half)(0.30 + 0.70 * trigTurb), flatNoise));

                half axialFill = aftCone * (half)(0.68 - 0.30 * axial) * (0.70h + 0.30h * turb);
                half radialSoftEff = saturate(radialSoft + axialFill * (1.0h - 0.45h * radialSoft));
                half facingEff = max(facing, aftCone * (half)(0.80 - 0.24 * axial));

                // Helical ion plasma ribbons along the plume cone
                float tonguePhase = (IN.uv.x * 3.0 + axial * 1.65) * 6.2831853 - t * (7.5 + 4.0 * isCombustion) + (n1Eff - 0.5) * 2.4;
                float tonguePhaseB = (IN.uv.x * 4.0 - axial * 2.45) * 6.2831853 - t * (10.5 + 5.0 * isCombustion) - (n2Eff - 0.5) * 2.1;
                half tongue = pow(max((half)(sin(tonguePhase) * 0.5 + 0.5) * 0.60h + (half)(sin(tonguePhaseB) * 0.5 + 0.5) * 0.40h, 0.0001h), 2.1h);

                // Soft bell entry eliminates any hard ring cutting across the nozzle lip
                half raggedCut = lerp(1.0h, saturate(0.45h + turb * 0.85h + tongue * 0.45h - (half)(axial * 0.55)), (half)isCombustion);
                half nozzleEntry = (half)smoothstep(0.0, 0.14, axial);
                half tailFade = pow(max(saturate(1.0h - (half)axial), 0.0001h), lerp(1.70h, 1.48h, (half)isCombustion));
                half axialMask = nozzleEntry * tailFade * raggedCut;

                // Crisp standing ion Mach shock diamonds (3-4 harmonic nodes along axial)
                float machFreq = _MachCount;
                float machWaveRaw = cos(axial * machFreq * 6.2831853 - t * 6.8) * 0.5 + 0.5;
                half machEnvelope = (half)((1.0 - smoothstep(0.18, 0.86, axial)) * smoothstep(0.08, 0.20, axial));
                half machDiamond = pow(max((half)machWaveRaw, 0.0001h), 5.2h) * pow(max(facingEff, 0.0001h), 2.0h) * machEnvelope;
                half3 machTint = lerp(_MachColor.rgb, _CoreColor.rgb, saturate((half)axial * 0.55h + 0.15h));

                // Extra voltaic arc filaments for lightning-lance style (FlameStyle == 3)
                half voltaicCrack = 0.0h;
                if (_FlameStyle > 2.5 && _FlameStyle < 3.5)
                {
                    float bolt = abs(sin((IN.uv.x * 6.0 + n1Eff * 3.8) * 3.14159 - t * 18.0));
                    voltaicCrack = pow(max(1.0h - (half)bolt, 0.0001h), 9.0h) * (1.0h - (half)axial * 0.4h);
                }

                // Sapphire wake -> electric cyan mid -> icy-blue core & Mach diamonds
                half coreMask = pow(max(facingEff, 0.0001h), 2.25h) * pow(max(saturate(1.0h - (half)axial * 1.18h), 0.0001h), 1.38h);
                half throatGlow = pow(max(facingEff, 0.0001h), 1.65h) * exp(-(half)axial * 4.2h) * nozzleEntry;
                half3 bodyHue = lerp(_OuterColor.rgb, _WakeColor.rgb, (half)smoothstep(0.14, 0.90, axial + (0.35 - turb * 0.35)));

                half3 rgb = bodyHue * (0.38h + 0.88h * turb + tongue * 0.66h);
                rgb += _CoreColor.rgb * (coreMask * 0.98h + throatGlow * 0.86h + voltaicCrack * 1.35h);
                rgb += machTint * (machDiamond * 1.50h);
                rgb *= (half)(breath * _IdleIntensity);

                half alpha = saturate((radialSoftEff * (0.38h + 0.58h * turb + tongue * 0.30h) + machDiamond * 0.50h + throatGlow * 0.36h + voltaicCrack * 0.40h)
                                      * axialMask * _Alpha * IN.color.a);
                return half4(rgb * IN.color.rgb, alpha);
            }

            half4 fragHeatHaze(Varyings IN, float t)
            {
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                half facing = saturate((half)abs(dot(n, v)));
                float3 axisWS = TransformObjectToWorldDir(float3(0.0, 0.0, -1.0), true);
                half axisAlign = saturate((half)abs(dot(axisWS, v)));
                half aftCone = (half)smoothstep(0.18, 0.92, axisAlign);
                half softFresnel = max(0.85h, _FresnelPower * 0.72h);
                half radialSoft = pow(max(facing, 0.0001h), softFresnel);

                float axial = saturate(IN.uv.y);
                half axialHaze = aftCone * (half)(0.66 - 0.24 * axial);
                half radialSoftEff = saturate(radialSoft + axialHaze * (1.0h - 0.45h * radialSoft));
                float2 uv1 = TRANSFORM_TEX(float2(IN.uv.x * 2.0 + sin(t * 2.6 + axial * 4.8) * 0.09, axial * 1.9 - t * (_SpinSpeed * 0.85)), _NoiseTex);
                float2 uv2 = TRANSFORM_TEX(float2(IN.uv.x * 4.0 - cos(t * 2.1 + axial * 6.5) * 0.07, axial * 2.9 - t * (_SpinSpeed * 1.25)), _NoiseTex);
                half w1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv1).r;
                half w2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uv2).r;
                // Smooth trig ripple fallback so shimmer never collapses to 0 if _NoiseTex is white
                float trigRipple = 0.5
                    + 0.30 * sin((IN.uv.x * 3.0 + axial * 2.8) * 6.2831853 - t * (_SpinSpeed * 2.1))
                    + 0.20 * cos((IN.uv.x * 4.0 - axial * 4.2) * 6.2831853 - t * (_SpinSpeed * 2.9));
                half texRipple = saturate(abs(w1 - w2) * 2.35h);
                half flatNoise = smoothstep(0.96h, 0.995h, w1 * w2);
                half ripple = lerp(texRipple, (half)(0.22 + 0.78 * trigRipple), flatNoise);

                half w1Eff = lerp(w1, (half)trigRipple, flatNoise);
                half band = (half)(sin(axial * 19.0 - t * 9.5 + w1Eff * 5.2) * 0.5 + 0.5);
                half entry = (half)smoothstep(0.0, 0.18, axial);
                half tail = pow(max(saturate(1.0h - (half)axial), 0.0001h), 1.55h);
                half mask = radialSoftEff * entry * tail;

                half3 hazeTint = lerp(_WakeColor.rgb * 0.88h, lerp(_OuterColor.rgb, _CoreColor.rgb, 0.30h), band);
                half3 rgb = hazeTint * (0.28h + 0.72h * ripple) * (half)_IdleIntensity;
                half alpha = saturate(mask * (0.34h + 0.42h * ripple) * _Alpha * IN.color.a);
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
