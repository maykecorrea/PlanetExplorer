Shader "PlanetDiscover/VFX/EnemyFluidPuddle"
{
    Properties
    {
        _MainTex ("Splatter Pack (R:Cov G:Spread B:Meniscus A:Alpha)", 2D) = "white" {}
        _BumpMap ("Liquid Surface Normal", 2D) = "bump" {}
        _NoiseTex ("Seamless Flow & Dissolve Noise", 2D) = "gray" {}
        _CoreColor ("Deep Fluid Core Color", Color) = (0.34, 0.012, 0.018, 0.96)
        _EdgeColor ("Translucent Fluid Edge Color", Color) = (0.64, 0.04, 0.05, 0.88)
        [HDR] _EmissionColor ("Bioluminescent / Plasma HDR Glow", Color) = (0.45, 0.03, 0.03, 1.0)
        _EmissionStrength ("Emission Strength", Range(0.0, 5.0)) = 0.05
        _SpreadProgress ("Viscous Floor Spread (0=Impact -> 1=Spread)", Range(0.0, 1.0)) = 1.0
        _DissolveProgress ("Organic Edge Evaporation (0=Full -> 1=Gone)", Range(0.0, 1.0)) = 0.0
        _CreepVector ("Creep Dir XY / Age Z / WetBoost W", Vector) = (0.0, 0.0, 0.0, 1.0)
        _Wetness ("Wet Specular Intensity", Range(0.0, 2.5)) = 1.35
        _BumpScale ("Liquid Surface Ripple Strength", Range(0.0, 2.5)) = 1.15
        _Alpha ("Global Alpha", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+12"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "EnemyFluidPuddleForward"
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            Offset -1, -2

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float3 tangentWS   : TEXCOORD3;
                float3 bitangentWS : TEXCOORD4;
                half4  color       : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _CoreColor;
                half4 _EdgeColor;
                half4 _EmissionColor;
                half _EmissionStrength;
                half _SpreadProgress;
                half _DissolveProgress;
                float4 _CreepVector;
                half _Wetness;
                half _BumpScale;
                half _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS  = posInputs.positionWS;
                OUT.normalWS    = normalize(normInputs.normalWS);
                OUT.tangentWS   = normalize(normInputs.tangentWS);
                OUT.bitangentWS = normalize(normInputs.bitangentWS);
                OUT.uv          = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color       = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half spread = saturate(_SpreadProgress);
                half dissolve = saturate(_DissolveProgress);
                float age = _CreepVector.z;
                half wetBoost = max(0.35h, (half)_CreepVector.w);

                // Subtle viscous creeping slide along terrain downhill slope & hit momentum
                float2 centered = IN.uv - 0.5;
                float scaleFactor = lerp(1.18, 1.00, spread);
                float2 creepOffset = -_CreepVector.xy * spread;
                float2 baseUv = centered * scaleFactor + 0.5 + creepOffset;

                // Seamless noise for organic edge warp, viscous flow & evaporation
                float2 flowUv = baseUv * 2.1 + float2(age * 0.045, -age * 0.032) - _CreepVector.xy * (age * 0.12);
                half4 noiseFlow = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, flowUv);
                half4 noiseStatic = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, baseUv * 1.65);

                // Active viscous distortion strongest while spreading, relaxing once settled
                half activeCreep = (1.0h - spread * 0.65h) * (1.0h - dissolve * 0.7h);
                float2 warp = (noiseFlow.gb - 0.5) * (0.028 * activeCreep);
                float2 uv = saturate(baseUv + warp);

                // Guard outer UV margin so quad border NEVER bleeds even with creep offset
                float borderDist = min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y));
                half borderGuard = smoothstep(0.008, 0.045, borderDist);

                // R = coverage, G = spread arrival field (1=center -> 0=outer tips), B = meniscus, A = alpha
                half4 splat = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                half cov = splat.r;
                half spreadField = splat.g;
                half meniscus = splat.b;
                half rawAlpha = splat.a * borderGuard;

                // Progressive viscous spread: liquid starts concentrated in core and creeps out through splatter channels
                half spreadEdge = 1.0h - spread * 1.14h;
                half spreadSample = spreadField + (noiseStatic.r - 0.5h) * 0.15h;
                half spreadMask = smoothstep(spreadEdge - 0.09h, spreadEdge + 0.11h, spreadSample);

                // Moving glossy liquid frontier ridge while spreading
                half frontierWave = saturate(1.0h - abs(spreadSample - spreadEdge) * 7.5h) * (1.0h - spread * 0.55h);

                // Organic edge-inward evaporation / floor absorption dissolve
                half dissolveField = spreadField * 0.54h + noiseStatic.r * 0.46h;
                half dissolveCut = dissolve * 1.14h;
                half dissolveMask = smoothstep(dissolveCut - 0.10h, dissolveCut + 0.08h, dissolveField);
                // Drying rim darkens slightly right as moisture absorbs into stone/sand
                half dryingEdge = saturate(1.0h - abs(dissolveField - dissolveCut) * 8.0h) * smoothstep(0.02h, 0.25h, dissolve);

                half alpha = saturate(rawAlpha * spreadMask * dissolveMask * _Alpha * IN.color.a);
                clip(alpha - 0.008h);

                // Liquid surface tangent normal -> world space for glossy wet reflections
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale);
                // Add subtle moving viscous ripple normal perturbation
                normalTS.xy += (noiseFlow.gb - 0.5h) * (0.22h * (0.45h + activeCreep));
                normalTS = normalize(normalTS);

                float3x3 tbn = float3x3(IN.tangentWS, IN.bitangentWS, IN.normalWS);
                float3 N = normalize(mul(normalTS, tbn));
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));

                // Main directional light + overhead sky fill so puddles glisten wet even inside dark caverns
                Light mainLight = GetMainLight();
                float3 L1 = normalize(mainLight.direction + float3(0.0, 0.35, 0.0));
                float3 H1 = normalize(L1 + V);
                half ndotl1 = saturate(dot(N, L1));
                half ndoth1 = saturate(dot(N, H1));

                // Secondary overhead sky reflection lobe (keeps liquid glossy when cavern/boss arena is dim)
                float3 L2 = normalize(float3(-0.32, 0.88, 0.35));
                float3 H2 = normalize(L2 + V);
                half ndoth2 = saturate(dot(N, H2));

                half dryDamp = 1.0h - dissolve * 0.78h;
                // Razor-sharp wet liquid mirror specular (never broad chalky haze that washes out crimson red!)
                half specSharp = pow(ndoth1, 140.0h) * 1.95h + pow(ndoth2, 88.0h) * 1.05h;
                half specSheen = pow(ndoth1, 36.0h) * 0.14h + pow(ndoth2, 28.0h) * 0.08h;
                half fresnel = pow(1.0h - saturate(dot(N, V)), 4.2h);
                // Meniscus edge catches crisp wet glint mainly at grazing angle + light alignment
                half rimGlint = (meniscus * 0.28h + frontierWave * 0.36h) * (0.20h + 0.80h * fresnel) * (0.35h + 0.65h * ndotl1);
                half wetSpec = (specSharp + specSheen + rimGlint) * _Wetness * wetBoost * dryDamp;

                // Fluid depth color gradient: thick deep core -> vibrant translucent edge
                half thickness = saturate(cov * spreadField * 1.32h);
                half3 baseRgb = lerp(_EdgeColor.rgb, _CoreColor.rgb, thickness);
                // Subtle diffuse modulation + wet darkening right before evaporation
                half diffLight = 0.66h + 0.34h * ndotl1;
                baseRgb *= diffLight * lerp(1.0h, 0.58h, dryingEdge);

                // Crisp glossy highlight tinted slightly by scene light
                half3 lightCol = max(half3(0.55h, 0.58h, 0.62h), mainLight.color);
                half3 specCol = lerp(half3(0.96h, 0.98h, 1.0h), lightCol, 0.35h) * wetSpec;

                // Bioluminescent / Plasma HDR emission veins (strong for Crystal Green & Robot Blue, minimal for Red Blood)
                half veinPulse = 0.82h + 0.18h * sin(age * 4.5 + noiseStatic.a * 6.2831);
                half veinPattern = lerp(0.42h, 1.25h, noiseFlow.a) * (0.55h + 0.45h * (meniscus + frontierWave));
                half3 emission = _EmissionColor.rgb * (_EmissionStrength * veinPattern * veinPulse * dryDamp);

                half3 finalRgb = (baseRgb * IN.color.rgb) + specCol + emission;
                half finalAlpha = saturate(alpha * lerp(_EdgeColor.a, _CoreColor.a, thickness));
                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
