Shader "PlanetDiscover/VFX/WormholePortalLens"
{
    Properties
    {
        _PortalTex ("Event Horizon Vortex Texture", 2D) = "white" {}
        _NoiseTex ("Lensing Distortion Noise", 2D) = "white" {}
        [HDR] _RimColor ("Einstein Ring HDR", Color) = (1.65, 2.85, 4.20, 1.0)
        [HDR] _CoreColor ("Singularity Flash HDR", Color) = (3.40, 3.85, 4.50, 1.0)
        _DistortionStrength ("Gravitational Lensing Strength", Range(0.0, 0.22)) = 0.11
        _ChromaticSplit ("Prismatic Chromatic Split", Range(0.0, 0.04)) = 0.014
        _SpinSpeed ("Vortex Spin Speed", Float) = 2.6
        _OpenProgress ("Portal Open Progress (0..1)", Range(0.0, 1.0)) = 0.0
        _FlashBloom ("Supernova White-Out Flash", Range(0.0, 2.0)) = 0.0
        _Alpha ("Global Alpha", Range(0.0, 1.5)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+42"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VFX_WormholePortalLens"
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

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

            TEXTURE2D(_PortalTex);
            SAMPLER(sampler_PortalTex);
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _PortalTex_ST;
                float4 _NoiseTex_ST;
                half4 _RimColor;
                half4 _CoreColor;
                half _DistortionStrength;
                half _ChromaticSplit;
                float _SpinSpeed;
                half _OpenProgress;
                half _FlashBloom;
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
                half open = saturate(_OpenProgress);
                if (open <= 0.002h) discard;

                float2 centered = IN.uv - 0.5;
                float dist = length(centered) * 2.0; // 0 center .. 1 edge
                if (dist > 1.0) discard;

                float t = _Time.y;
                float angle = t * _SpinSpeed + (1.0 - dist) * 2.2;
                float s = sin(angle);
                float c = cos(angle);
                float2 rotUV = float2(centered.x * c - centered.y * s, centered.x * s + centered.y * c) + 0.5;

                // Subtle counter-rotating accretion layer
                float angle2 = -t * _SpinSpeed * 0.65;
                float s2 = sin(angle2);
                float c2 = cos(angle2);
                float2 rotUV2 = float2(centered.x * c2 - centered.y * s2, centered.x * s2 + centered.y * c2) + 0.5;

                half4 vortexA = SAMPLE_TEXTURE2D(_PortalTex, sampler_PortalTex, rotUV);
                half4 vortexB = SAMPLE_TEXTURE2D(_PortalTex, sampler_PortalTex, rotUV2);
                half n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv * 2.4 + float2(t * 0.35, -t * 0.45)).r;

                // Gravitational Einstein lensing: bends screen space tangentially & radially near the horizon ring
                float2 radialDir = dist > 0.0001 ? (centered / dist) : float2(0.0, 1.0);
                float2 tangentDir = float2(-radialDir.y, radialDir.x);
                float outerFade = 1.0 - smoothstep(0.74, 1.0, dist);
                float ringProfile = exp(-pow((dist - 0.58) / 0.22, 2.0));
                float lensWeight = (ringProfile * 0.85 + (1.0 - dist) * 0.45) * outerFade * (float)open;

                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float2 lensOffset = (radialDir * 0.65 + tangentDir * 0.55) * (float)_DistortionStrength * lensWeight * (0.78 + 0.44 * (float)n);
                float2 chromOffset = radialDir * (float)_ChromaticSplit * lensWeight;

                half rCol = SampleSceneColor(saturate(screenUV + lensOffset + chromOffset)).r;
                half gCol = SampleSceneColor(saturate(screenUV + lensOffset)).g;
                half bCol = SampleSceneColor(saturate(screenUV + lensOffset - chromOffset)).b;
                half3 warpedSpace = half3(rCol, gCol, bCol);

                // Blinding Einstein ring + luminous singularity core ("o mundo vira luz")
                half einsteinRing = (half)exp(-pow((dist - 0.68) / 0.085, 2.0)) * (half)outerFade;
                half coreLight = (half)exp(-pow(dist / 0.34, 2.0));
                half3 vortexRgb = (vortexA.rgb * 1.15h + vortexB.rgb * 0.55h) * (0.95h + 0.45h * n);
                half3 energyGlow = vortexRgb * _RimColor.rgb * 0.72h
                                 + _RimColor.rgb * einsteinRing * 1.45h
                                 + _CoreColor.rgb * (coreLight * (0.72h + _FlashBloom * 1.65h));

                half sceneLuma = saturate(dot(warpedSpace, half3(0.33h, 0.33h, 0.33h)) * 8.0h);
                half3 finalRgb = lerp(energyGlow, warpedSpace * (0.65h + 0.35h * (half)ringProfile) + energyGlow, sceneLuma * 0.75h);

                half alpha = saturate((vortexA.a * 0.88h + einsteinRing * 0.90h + coreLight * (0.75h + _FlashBloom * 0.55h) + (half)lensWeight * 0.45h) * (half)outerFade * open * _Alpha * IN.color.a);
                return half4(finalRgb * IN.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
