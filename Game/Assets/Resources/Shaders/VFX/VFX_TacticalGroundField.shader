Shader "PlanetDiscover/VFX/TacticalGroundField"
{
    Properties
    {
        _MainTex ("Rune / Field Pattern", 2D) = "white" {}
        _NoiseTex ("Swirl / Cloud Noise", 2D) = "white" {}
        [HDR] _Color ("Inner Field Color", Color) = (0.36, 0.24, 0.88, 0.58)
        [HDR] _BorderColor ("Crisp Tactical Border HDR", Color) = (1.6, 2.5, 3.8, 1.0)
        [HDR] _AccentColor ("Inner Energy Arc Color", Color) = (0.55, 0.82, 1.8, 1.0)
        _EmissionPower ("Emission Power", Range(0.5, 8.0)) = 2.6
        _ExpandProgress ("Radial Expansion (0..1)", Range(0.0, 1.0)) = 1.0
        _BorderWidth ("Outer Ring Width", Range(0.005, 0.12)) = 0.028
        _InnerRingOffset ("Inner Ring Offset", Range(0.02, 0.20)) = 0.055
        _PulseWave ("Reaction Pulse (0..1)", Range(0.0, 1.0)) = 0.0
        _SpinSpeed ("Rune Spin Speed", Range(-4.0, 4.0)) = 0.32
        _DepthFade ("Depth Softness", Range(0.05, 3.0)) = 0.45
        _Alpha ("Global Alpha", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VFX_TacticalGroundField"
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                half4 color : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half4 _BorderColor;
                half4 _AccentColor;
                half _EmissionPower;
                half _ExpandProgress;
                half _BorderWidth;
                half _InnerRingOffset;
                half _PulseWave;
                float _SpinSpeed;
                half _DepthFade;
                half _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.screenPos = ComputeScreenPos(OUT.positionHCS);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 centered = IN.uv - 0.5;
                float r = length(centered) * 2.0; // 0 at center, 1 at rim
                float maxR = max(0.05, (float)_ExpandProgress);
                if (r > maxR + 0.04) discard;

                float normR = r / maxR;
                float angle = atan2(centered.y, centered.x);

                // Dual rotating noise for translucent storm/energy mist (keeps stones visible underneath!)
                float t = _Time.y;
                float s1 = sin(t * _SpinSpeed);
                float c1 = cos(t * _SpinSpeed);
                float2 rotUv = float2(centered.x * c1 - centered.y * s1, centered.x * s1 + centered.y * c1) + 0.5;

                float2 swirlUv1 = float2(angle * 0.47746 + t * 0.18, normR * 1.6 - t * 0.28);
                float2 swirlUv2 = float2(angle * 0.95493 - t * 0.14, normR * 2.4 + t * 0.22);

                half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, swirlUv1).r;
                half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, swirlUv2).r;
                half runeTex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, rotUv).r;
                half swirl = saturate(n1 * 0.58h + n2 * 0.48h);

                // Crisp double sacred border (PoE2 tactical precision!)
                float outerDist = abs(normR - 0.965);
                float innerDist = abs(normR - (0.965 - (float)_InnerRingOffset));
                half outerRing = (half)smoothstep((float)_BorderWidth, (float)_BorderWidth * 0.18, outerDist);
                half innerRing = (half)smoothstep((float)_BorderWidth * 0.65, (float)_BorderWidth * 0.12, innerDist);

                // Sacred geometric notch accents along the double border
                half notch = (half)(0.68 + 0.32 * smoothstep(0.35, 0.85, sin(angle * 16.0 + t * _SpinSpeed * 2.0)));
                half borderMask = saturate(outerRing * (0.85h + 0.25h * notch) + innerRing * 0.72h * notch);

                // Translucent interior mist strongest near edge & swirls, clear enough in center to read ground
                half insideMask = (half)(1.0 - smoothstep(0.955, 1.0, normR));
                half radialGrad = (half)smoothstep(0.08, 0.94, normR);
                half mistAlpha = insideMask * (0.14h + 0.30h * swirl + 0.18h * radialGrad) * _Color.a;

                // Reaction / empowerment shockwave traveling from center to border
                float wavePos = frac(t * 0.85);
                half pulseRing = (half)smoothstep(0.11, 0.0, abs(normR - wavePos)) * _PulseWave * insideMask;

                // Soft scene depth contact (prevents harsh clipping on rocks/ramps; safe fallback if depth unavailable)
                half depthSoft = 1.0h;
                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float rawDepth = SampleSceneDepth(screenUV);
                if (rawDepth > 0.00001 && rawDepth < 0.99999)
                {
                    float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                    float fragEye = IN.screenPos.w;
                    depthSoft = saturate((half)((sceneEye - fragEye) / max(0.05, (float)_DepthFade) + 0.35));
                }

                // Compose final HDR color: deep violet/elemental interior + glowing arcs + crisp white-cyan tactical rim
                half3 mistRgb = lerp(_Color.rgb * 0.75h, _AccentColor.rgb, swirl * 0.65h + runeTex * 0.25h);
                half3 rimRgb = _BorderColor.rgb * (1.0h + 0.45h * _PulseWave);
                half3 rgb = mistRgb * (0.75h + 0.45h * swirl) + rimRgb * (borderMask * _EmissionPower + pulseRing * 2.2h);
                rgb *= IN.color.rgb;

                half finalAlpha = saturate((mistAlpha + borderMask * 0.94h + pulseRing * 0.65h) * _Alpha * IN.color.a * lerp(0.55h, 1.0h, depthSoft));
                return half4(rgb, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
