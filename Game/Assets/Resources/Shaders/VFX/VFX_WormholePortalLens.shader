Shader "PlanetDiscover/VFX/WormholePortalLens"
{
    Properties
    {
        _PortalTex ("Event Horizon Vortex Texture", 2D) = "black" {}
        _NoiseTex ("Lensing Distortion Noise", 2D) = "gray" {}
        [HDR] _RimColor ("Einstein Ring HDR", Color) = (0.35, 2.35, 4.20, 1.0)
        [HDR] _AccentColor ("Outer Cherenkov Arc HDR", Color) = (1.55, 0.42, 3.20, 1.0)
        [HDR] _CoreColor ("Photon Ring White-Gold HDR", Color) = (3.40, 2.95, 1.90, 1.0)
        _DistortionStrength ("Gravitational Lensing Strength", Range(0.0, 0.24)) = 0.14
        _ChromaticSplit ("Prismatic Chromatic Split", Range(0.0, 0.05)) = 0.018
        _SpinSpeed ("Vortex Spin Speed", Float) = 3.1
        _OpenProgress ("Portal Open Progress (0..1)", Range(0.0, 1.0)) = 0.0
        _CoreVoidOpacity ("Abyss Throat Darkness (0..1)", Range(0.0, 1.0)) = 0.72
        _FlashBloom ("Supernova Flash", Range(0.0, 2.0)) = 0.0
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
                half4 _AccentColor;
                half4 _CoreColor;
                half _DistortionStrength;
                half _ChromaticSplit;
                float _SpinSpeed;
                half _OpenProgress;
                half _CoreVoidOpacity;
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
                if (dist > 0.99) discard;

                float t = _Time.y;
                float angle = t * _SpinSpeed + (1.0 - dist) * 2.8;
                float s = sin(angle);
                float c = cos(angle);
                float2 rotUV = float2(centered.x * c - centered.y * s, centered.x * s + centered.y * c) + 0.5;

                // Counter-rotating swirling accretion disc
                float angle2 = -t * _SpinSpeed * 0.72;
                float s2 = sin(angle2);
                float c2 = cos(angle2);
                float2 rotUV2 = float2(centered.x * c2 - centered.y * s2, centered.x * s2 + centered.y * c2) + 0.5;

                half4 vortexA = SAMPLE_TEXTURE2D(_PortalTex, sampler_PortalTex, rotUV);
                half4 vortexB = SAMPLE_TEXTURE2D(_PortalTex, sampler_PortalTex, rotUV2);
                half n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv * 2.6 + float2(t * 0.42, -t * 0.54)).r;

                float2 radialDir = dist > 0.0001 ? (centered / dist) : float2(0.0, 1.0);
                float2 tangentDir = float2(-radialDir.y, radialDir.x);
                float outerFade = 1.0 - smoothstep(0.76, 0.98, dist);

                // Gravitational Einstein lensing band right around the photon ring (feathers to 0 at edge & core)
                float ringBand = exp(-pow((dist - 0.56) / 0.16, 2.0));
                float lensWeight = ringBand * outerFade * (float)open;
                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float2 lensOffset = (radialDir * 0.72 + tangentDir * 0.68) * (float)_DistortionStrength * lensWeight * (0.75 + 0.50 * (float)n);
                float2 chromOffset = radialDir * (float)_ChromaticSplit * lensWeight;

                half rCol = SampleSceneColor(clamp(screenUV + lensOffset + chromOffset, 0.002, 0.998)).r;
                half gCol = SampleSceneColor(clamp(screenUV + lensOffset, 0.002, 0.998)).g;
                half bCol = SampleSceneColor(clamp(screenUV + lensOffset - chromOffset, 0.002, 0.998)).b;
                half3 warpedSpace = half3(rCol, gCol, bCol);

                // Crisp dark obsidian singularity throat (Interstellar look — ZERO flat milky sticker!)
                half throatMask = (half)(1.0 - smoothstep(0.24, 0.46, dist)) * _CoreVoidOpacity;
                half innerPhotonRing = (half)exp(-pow((dist - 0.44) / 0.032, 2.0));
                half einsteinRing = (half)exp(-pow((dist - 0.59) / 0.055, 2.0)) * (half)outerFade;
                half cherenkovHalo = (half)exp(-pow((dist - 0.72) / 0.095, 2.0)) * (half)outerFade;

                float ang = atan2(centered.y, centered.x);
                half electricArc = pow(max((half)(0.5 + 0.5 * sin(ang * 7.0 - t * 6.5 + (float)n * 6.0)), 0.0001h), 8.0h);

                half vLum = saturate(max(vortexA.r, max(vortexA.g, vortexA.b)) * vortexA.a * 1.15h + max(vortexB.r, max(vortexB.g, vortexB.b)) * vortexB.a * 0.65h);
                half3 accretionRgb = (vortexA.rgb * 1.25h + vortexB.rgb * 0.72h) * _RimColor.rgb * (0.78h + 0.45h * n);

                half3 ringGlow = accretionRgb * (1.0h - throatMask * 0.85h)
                               + _CoreColor.rgb * (innerPhotonRing * (1.85h + _FlashBloom * 1.15h))
                               + _RimColor.rgb * (einsteinRing * (1.45h + electricArc * 0.95h))
                               + _AccentColor.rgb * (cherenkovHalo * (0.85h + electricArc * 0.55h));

                // Deep obsidian center with pinpoint blinding flash on entry/exit only
                half3 voidCore = half3(0.008h, 0.014h, 0.042h) + _CoreColor.rgb * ((half)exp(-pow(dist / 0.14, 2.0)) * _FlashBloom * 1.65h);
                half3 finalRgb = lerp(ringGlow + warpedSpace * (half)(lensWeight * 0.48), voidCore, throatMask);

                half glowAlpha = saturate(vLum * 0.78h + innerPhotonRing * 0.98h + einsteinRing * 0.92h + cherenkovHalo * 0.62h + (half)lensWeight * 0.42h);
                half alpha = saturate(max(throatMask * 0.92h, glowAlpha) * (half)outerFade * open * _Alpha * IN.color.a);
                return half4(finalRgb * IN.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
