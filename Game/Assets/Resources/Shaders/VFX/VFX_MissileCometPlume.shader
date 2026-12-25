Shader "PlanetDiscover/VFX/MissileCometPlume"
{
    Properties
    {
        _MainTex ("4:1 Comet Flame Texture", 2D) = "white" {}
        _NoiseTex ("Turbulence Flow Noise", 2D) = "white" {}
        [HDR] _CoreTint ("Cyan Mach Core HDR", Color) = (0.45, 2.35, 3.40, 1.0)
        [HDR] _FireTint ("Plasma Gold Core HDR", Color) = (2.85, 1.72, 0.55, 1.0)
        [HDR] _TailTint ("Cobalt Ion Tail HDR", Color) = (0.38, 0.88, 2.60, 1.0)
        _ScrollSpeed ("Flame Flow Speed", Float) = 5.4
        _FlickerAmp ("Acoustic Flicker", Range(0.0, 0.35)) = 0.16
        _Intensity ("Plume Intensity HDR", Range(0.2, 4.5)) = 1.95
        _IgnitionBoost ("Ignition Flare Boost", Range(0.0, 2.5)) = 0.0
        _Alpha ("Global Alpha", Range(0.0, 1.5)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+24"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VFX_MissileCometPlume"
            Blend One One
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
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _NoiseTex_ST;
                half4 _CoreTint;
                half4 _FireTint;
                half4 _TailTint;
                float _ScrollSpeed;
                float _FlickerAmp;
                half _Intensity;
                half _IgnitionBoost;
                half _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float u = saturate(IN.uv.x); // 0 = nozzle throat, 1 = tail tip
                float t = _Time.y;

                // Supersonic harmonic flutter expanding subtly downstream while staying locked to nozzle throat
                float flutter = (sin(t * 48.0 - u * 18.0) * 0.075 + sin(t * 82.0 - u * 27.0) * 0.04) * smoothstep(0.05, 0.95, u);
                posOS.y *= (1.0 + flutter);
                posOS.x *= (1.0 + flutter);

                // Axial Mach breathing + afterburner ignition elongation
                float lenPulse = (1.0 + _IgnitionBoost * 0.35) * (1.0 + sin(t * 64.0) * _FlickerAmp * 0.38);
                posOS.z *= lenPulse;

                OUT.positionHCS = TransformObjectToHClip(posOS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float u = saturate(IN.uv.x); // 0 = nozzle mouth -> 1 = dissipating ion tail
                float v = IN.uv.y;
                float t = _Time.y;

                // Dual counter-scrolling plasma turbulence
                float2 nUv1 = float2(u * 2.15 - t * _ScrollSpeed, v * 1.7 + t * 0.22);
                float2 nUv2 = float2(u * 3.80 - t * (_ScrollSpeed * 1.48), v * 2.5 - t * 0.31);
                half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUv1).r;
                half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUv2).r;
                half turb = saturate(n1 * 0.58h + n2 * 0.54h);

                float2 flameUv = float2(
                    saturate(u + ((float)n1 - 0.5) * 0.055 * smoothstep(0.08, 1.0, u)),
                    saturate(v + ((float)n2 - 0.5) * 0.095 * (0.20 + u * 0.80)));
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, flameUv);

                // Dark-field luminance mask ensures zero muddy haze or rectangular plane edge
                half texLuma = max(tex.r, max(tex.g, tex.b));
                half cleanMask = (half)smoothstep(0.025, 0.22, (float)texLuma);

                // Crisp supersonic cyan Mach shock diamonds locked near nozzle throat (u < 0.42)
                float dv = abs(v - 0.5) * 2.0;
                float machWave = sin(u * 34.0 - t * 44.0) * 0.5 + 0.5;
                float machCross = abs(sin((u * 17.0 - t * 22.0) * 1.5707963));
                half machEnvelope = (half)((1.0 - smoothstep(0.06, 0.44, u)) * (1.0 - smoothstep(0.05, 0.72, dv)));
                half machDiamonds = (pow(max(saturate((half)machWave), 0.0001h), 3.6h) * 0.85h
                                   + (half)exp(-pow(abs(dv - machCross * 0.46) * 8.5, 2.0)) * 0.55h)
                                  * machEnvelope;

                // Incandescent central plasma spine
                half spine = (half)(exp(-dv * dv * lerp(26.0, 7.5, u)) * (1.0 - smoothstep(0.45, 0.96, u)));

                // Soft perimeter fade so crossed '+' planes never show any quad edge
                half edgeV = (half)(1.0 - smoothstep(0.24, 0.49, abs(v - 0.5)));
                half edgeU = (half)(smoothstep(0.0, 0.025, u) * (1.0 - smoothstep(0.76, 1.0, u)));
                half mask = edgeV * edgeU;

                float flicker = 1.0 + sin(t * 68.0) * _FlickerAmp + sin(t * 107.0) * (_FlickerAmp * 0.45);
                half midBlend = (half)smoothstep(0.18, 0.50, u);
                half tailBlend = (half)smoothstep(0.56, 0.92, u);
                half3 tint = lerp(_CoreTint.rgb, _FireTint.rgb, midBlend);
                tint = lerp(tint, _TailTint.rgb, tailBlend);

                // Combine textured dark-field jet + procedural supersonic core + Mach diamonds
                half3 texJet = tex.rgb * cleanMask * lerp(half3(1.0h, 1.0h, 1.0h), tint, 0.36h) * (0.82h + 0.48h * turb);
                half3 procCore = lerp(_CoreTint.rgb, half3(1.0h, 0.99h, 1.0h) * 1.45h, saturate(1.0h - (half)u * 1.9h)) * spine * 0.65h;
                half3 machGlow = _CoreTint.rgb * machDiamonds * 0.95h;

                half energyMult = (_Intensity + _IgnitionBoost * 1.35h) * (half)flicker * _Alpha * IN.color.a * mask;
                half3 outRgb = (texJet + procCore + machGlow) * energyMult * IN.color.rgb;
                half outAlpha = saturate((texLuma + spine * 0.5h + machDiamonds * 0.5h) * mask * _Alpha * IN.color.a);
                return half4(outRgb, outAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
