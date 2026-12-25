Shader "PlanetDiscover/VFX/WormholeSpacetime"
{
    Properties
    {
        _MainTex ("Spacetime Nebula Flow", 2D) = "black" {}
        _NoiseTex ("Gravitational Turbulence Noise", 2D) = "gray" {}
        [HDR] _CoreColor ("Singularity Blueshift HDR", Color) = (2.6, 3.6, 4.8, 1.0)
        [HDR] _MidColor ("Throat Plasma Cyan HDR", Color) = (0.12, 1.95, 3.45, 1.0)
        [HDR] _EdgeColor ("Gravitational Redshift Violet HDR", Color) = (1.15, 0.24, 2.85, 1.0)
        [HDR] _GoldColor ("Relativistic Gold Veins HDR", Color) = (3.10, 2.15, 0.62, 1.0)
        _WarpIntensity ("Warp Intensity (0..1)", Range(0.0, 1.0)) = 0.0
        _WarpSpeed ("Relativistic Flow Speed", Float) = 3.4
        _TwistAmount ("Spacetime Helical Twist", Float) = 2.8
        _TurnBendX ("Tunnel Steering Bend X", Float) = 0.0
        _TurnBendY ("Tunnel Steering Bend Y", Float) = 0.0
        _EntryShock ("Entry Shockwave Position (0..1)", Range(-0.2, 1.2)) = -0.2
        _FlashBloom ("Supernova Light Flash", Range(0.0, 2.0)) = 0.0
        _Alpha ("Global Alpha", Range(0.0, 1.5)) = 0.90
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+28"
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
                float _EntryShock;
                half _FlashBloom;
                half _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float depth = saturate(IN.uv.y); // 0 = rear behind camera, 1 = far throat
                float t = _Time.y;
                float warp = saturate((float)_WarpIntensity);

                // Einstein-Rosen hourglass flare: wide around camera, tight hypnotic throat ahead
                float pinchWave = sin(depth * 18.0 - t * 14.0) * 0.065
                                + cos(depth * 30.0 - t * 21.0 + IN.uv.x * 18.84955) * 0.028;
                float flareRear = 1.0 + pow(1.0 - depth, 2.2) * 0.24;
                float horizonTaper = lerp(1.0, 0.28, pow(depth, 1.55));

                // Traveling entry shockwave ridge punching from nose -> horizon
                float shockDist = depth - _EntryShock;
                float shockBulge = exp(-(shockDist * shockDist) / 0.012) * 0.22 * step(-0.1, _EntryShock);

                float radialScale = lerp(1.30, 1.0, warp) * flareRear * horizonTaper * (1.0 + pinchWave * warp + shockBulge);
                posOS.xy *= radialScale;

                // Dynamic spacetime curvature bending when the pilot steers inside the wormhole
                float bendCurve = depth * depth * warp;
                posOS.x += _TurnBendX * bendCurve * 30.0;
                posOS.y += _TurnBendY * bendCurve * 30.0;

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

                float depth = saturate(IN.uv.y);
                float t = _Time.y;
                float flow = t * _WarpSpeed;

                // Dual helical spacetime twist along the Einstein-Rosen throat
                float twistA = IN.uv.x * 2.0 + depth * _TwistAmount * 0.38 - t * 0.36;
                float twistB = IN.uv.x * 3.0 - depth * _TwistAmount * 0.28 + t * 0.26;

                // Gravitational lensing turbulence
                float2 noiseUv = float2(IN.uv.x * 2.0 + t * 0.16, depth * 2.4 - flow * 0.72);
                half nSample = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, noiseUv).r;
                float warpShift = ((float)nSample - 0.5) * 0.11 * (float)warp;

                float2 uvA = float2(twistA + warpShift, depth * 2.05 - flow);
                float2 uvB = float2(twistB - warpShift * 0.75, depth * 3.25 - flow * 1.62);

                half4 nebA = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvA);
                half4 nebB = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvB);

                // Strictly dark-field energy extraction -> kills ANY grey/white milky blowout!
                half lumA = max(nebA.r, max(nebA.g, nebA.b)) * nebA.a;
                half lumB = max(nebB.r, max(nebB.g, nebB.b)) * nebB.a;
                half maskA = smoothstep(0.06h, 0.85h, lumA);
                half maskB = smoothstep(0.10h, 0.90h, lumB);

                // Procedural razor-sharp relativistic light needles & spiraling Cherenkov ribs
                float ribPhase = sin((IN.uv.x * 18.0 + depth * _TwistAmount * 1.35) * 6.2831853 - t * 3.4);
                half strandGlow = pow(max(saturate((half)(ribPhase * 0.5 + 0.5)), 0.0001h), 12.0h);

                float needlePhase = sin((IN.uv.x * 46.0 - depth * 0.9) * 6.2831853 + (float)nSample * 2.4);
                float needlePulse = sin(depth * 26.0 - flow * 11.0 + IN.uv.x * 14.0) * 0.5 + 0.5;
                half needles = pow(max(saturate((half)(needlePhase * 0.5 + 0.5)), 0.0001h), 16.0h) * (half)(0.35 + 0.65 * needlePulse);

                float geoRing = sin(depth * 48.0 - flow * 9.8 + (float)nSample * 3.0) * 0.5 + 0.5;
                half ringPulse = pow(max(saturate((half)geoRing), 0.0001h), 9.0h);

                // Ignition shockwave sweeping along the throat
                float shockDist = depth - _EntryShock;
                half entryRing = (half)exp(-(shockDist * shockDist) / 0.0045) * (half)step(-0.1, _EntryShock);

                // Relativistic Doppler gradient: deep ultraviolet wake -> electric cyan -> incandescent white-gold ahead
                half3 doppler = lerp(_EdgeColor.rgb, _MidColor.rgb, (half)smoothstep(0.06, 0.48, depth));
                doppler = lerp(doppler, _CoreColor.rgb, (half)smoothstep(0.68, 0.97, depth));

                half3 filamentRgb = (nebA.rgb * maskA * 1.10h + nebB.rgb * maskB * 0.78h) * doppler;
                filamentRgb += _MidColor.rgb * needles * 1.15h;
                filamentRgb += _GoldColor.rgb * (strandGlow * 0.72h + ringPulse * 0.46h * (half)smoothstep(0.18, 0.92, depth));
                filamentRgb += lerp(_MidColor.rgb, _CoreColor.rgb, 0.65h) * (entryRing * 2.4h);

                // Tight horizon blueshift flare (keeps center throat clear dark window instead of flat grey wash!)
                half horizonFlare = (half)pow(smoothstep(0.76, 0.99, depth), 2.8);
                filamentRgb += _CoreColor.rgb * (horizonFlare * 0.95h + _FlashBloom * 0.58h);

                // Smooth entry/exit axial fade so geometry never pops or clips
                half rearFade = (half)smoothstep(0.0, 0.14, depth);
                half farFade = (half)(1.0 - smoothstep(0.92, 1.0, depth));
                half axialMask = rearFade * farFade;

                float3 n = normalize(IN.normalWS);
                float3 v = normalize(IN.viewDirWS);
                half grazing = pow(max(1.0h - saturate(abs((half)dot(n, v))), 0.0001h), 1.45h);

                // Keep tunnel walls dramatic & deep — open window near camera axis, vivid arcs around rim
                half energy = saturate(maskA * 0.58h + maskB * 0.46h + strandGlow * 0.48h + needles * 0.55h + ringPulse * 0.36h + entryRing * 0.95h + horizonFlare * 0.52h);
                half finalAlpha = saturate(energy * (0.48h + grazing * 0.68h) * axialMask * warp * _Alpha * IN.color.a);

                return half4(filamentRgb * IN.color.rgb * (0.72h + 0.48h * warp), finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
