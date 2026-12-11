Shader "PlanetDiscover/VFX/WormholeSpacetime"
{
    Properties
    {
        _MainTex ("Spacetime Nebula Flow", 2D) = "white" {}
        _NoiseTex ("Gravitational Turbulence Noise", 2D) = "white" {}
        [HDR] _CoreColor ("Singularity Blueshift HDR", Color) = (2.8, 3.6, 4.4, 1.0)
        [HDR] _MidColor ("Throat Plasma Cyan HDR", Color) = (0.16, 1.85, 3.05, 1.0)
        [HDR] _EdgeColor ("Gravitational Redshift Violet HDR", Color) = (1.18, 0.34, 2.55, 1.0)
        [HDR] _GoldColor ("Relativistic Gold Veins HDR", Color) = (2.95, 1.98, 0.65, 1.0)
        _WarpIntensity ("Warp Intensity (0..1)", Range(0.0, 1.0)) = 0.0
        _WarpSpeed ("Relativistic Flow Speed", Float) = 3.2
        _TwistAmount ("Spacetime Helical Twist", Float) = 2.4
        _TurnBendX ("Tunnel Steering Bend X", Float) = 0.0
        _TurnBendY ("Tunnel Steering Bend Y", Float) = 0.0
        _FlashBloom ("Supernova Light Flash", Range(0.0, 2.0)) = 0.0
        _Alpha ("Global Alpha", Range(0.0, 1.5)) = 0.92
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
            Name "VFX_WormholeSpacetime"
            Blend SrcAlpha One
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
                half4 color : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _NoiseTex_ST;
                half4 _CoreColor;
                half4 _MidColor;
                half4 _EdgeColor;
                half4 _GoldColor;
                half _WarpIntensity;
                float _WarpSpeed;
                float _TwistAmount;
                float _TurnBendX;
                float _TurnBendY;
                half _FlashBloom;
                half _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float depth = saturate(IN.uv.y); // 0 = rear behind camera, 1 = singularity far ahead
                float t = _Time.y;
                float warp = saturate((float)_WarpIntensity);

                // Relativistic throat breathing + traveling gravitational compression waves
                float pinchWave = sin(depth * 14.0 - t * 10.5) * 0.085
                                + sin(depth * 25.0 - t * 17.0 + IN.uv.x * 12.56637) * 0.035;
                float radialScale = lerp(1.22, 1.0, warp) * (1.0 + pinchWave * warp);
                // Taper gently toward the far singularity horizon to create endless tunnel perspective
                float horizonTaper = lerp(1.0, 0.36, pow(depth, 1.75));
                posOS.xy *= radialScale * horizonTaper;

                // Dynamic spacetime curvature bending when the pilot steers inside the wormhole
                float bendCurve = depth * depth * warp;
                posOS.x += _TurnBendX * bendCurve * 26.0;
                posOS.y += _TurnBendY * bendCurve * 26.0;

                float3 posWS = TransformObjectToWorld(posOS);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half warp = saturate(_WarpIntensity);
                if (warp <= 0.002h) discard;

                float depth = saturate(IN.uv.y); // 0 = rear, 1 = far singularity
                float t = _Time.y;
                float flow = t * _WarpSpeed;

                // Helical spacetime twist along the Einstein-Rosen throat
                float twistA = IN.uv.x * 2.0 + depth * _TwistAmount * 0.32 - t * 0.28;
                float twistB = IN.uv.x * 3.0 - depth * _TwistAmount * 0.24 + t * 0.22;

                // Gravitational lensing turbulence offset
                float2 noiseUv = float2(IN.uv.x * 2.0 + t * 0.14, depth * 2.2 - flow * 0.65);
                half nSample = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, noiseUv).r;
                float warpShift = ((float)nSample - 0.5) * 0.14 * (float)warp;

                float2 uvA = float2(twistA + warpShift, depth * 2.15 - flow);
                float2 uvB = float2(twistB - warpShift * 0.8, depth * 3.40 - flow * 1.48);

                half4 nebA = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvA);
                half4 nebB = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvB);

                // Relativistic light filaments + warped geodesic spacetime metric lines
                float geoRing = sin(depth * 42.0 - flow * 8.5 + (float)nSample * 3.2) * 0.5 + 0.5;
                half ringPulse = pow(max(saturate((half)geoRing), 0.0001h), 7.0h);

                float geoStrands = sin((IN.uv.x * 16.0 + depth * _TwistAmount) * 6.2831853 - t * 2.6) * 0.5 + 0.5;
                half strandGlow = pow(max(saturate((half)geoStrands), 0.0001h), 9.0h);

                // Relativistic Doppler shift: violet-magenta behind -> electric cyan mid -> blinding white-gold singularity ahead
                half3 doppler = lerp(_EdgeColor.rgb, _MidColor.rgb, (half)smoothstep(0.08, 0.52, depth));
                doppler = lerp(doppler, _CoreColor.rgb, (half)smoothstep(0.62, 0.96, depth));

                half3 filamentRgb = (nebA.rgb * 1.15h + nebB.rgb * 0.72h) * doppler;
                filamentRgb += _GoldColor.rgb * (strandGlow * 0.65h + ringPulse * 0.42h * (half)smoothstep(0.20, 0.95, depth));

                // Singularity horizon flare & entry/exit "o mundo vira luz" bloom surge
                half horizonFlare = (half)pow(smoothstep(0.68, 1.0, depth), 2.2);
                filamentRgb += _CoreColor.rgb * (horizonFlare * 1.35h + _FlashBloom * 1.15h);

                // Smooth entry/exit fade along both ends of the tunnel so geometry never clips harshly
                half rearFade = (half)smoothstep(0.0, 0.16, depth);
                half farFade = (half)(1.0 - smoothstep(0.94, 1.0, depth));
                half axialMask = rearFade * farFade;

                // Subtle grazing angle enhancement along tunnel walls
                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                half grazing = pow(max(1.0h - saturate(abs((half)dot(n, v))), 0.0001h), 1.35h);

                half density = saturate(max(nebA.a, nebB.a * 0.85h) * 0.78h + strandGlow * 0.42h + ringPulse * 0.35h + horizonFlare * 0.70h);
                half finalAlpha = saturate((density * (0.62h + grazing * 0.55h) + _FlashBloom * 0.35h) * axialMask * warp * _Alpha * IN.color.a);

                return half4(filamentRgb * IN.color.rgb * (0.65h + 0.55h * warp), finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
