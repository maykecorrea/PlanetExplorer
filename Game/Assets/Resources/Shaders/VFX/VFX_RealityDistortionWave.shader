Shader "PlanetDiscover/VFX/RealityDistortionWave"
{
    Properties
    {
        _NoiseTex ("Warp Distortion Noise", 2D) = "white" {}
        [HDR] _RimColor ("Leading Edge Rim HDR", Color) = (1.6, 1.85, 2.4, 1.0)
        [HDR] _InnerTint ("Subtle Warp Tint", Color) = (0.45, 0.72, 1.15, 0.35)
        _DistortionStrength ("Reality Warp Strength", Range(0.0, 0.14)) = 0.065
        _ChromaticSplit ("Chromatic Aberration Split", Range(0.0, 0.03)) = 0.008
        _RingRadius ("Wave Radius (0..1)", Range(0.0, 1.0)) = 0.45
        _RingThickness ("Wave Band Thickness", Range(0.03, 0.45)) = 0.18
        _RimEmission ("Edge Glow Power", Range(0.2, 6.0)) = 1.85
        _Alpha ("Global Alpha", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+40"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VFX_RealityDistortionWave"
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

            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor;
                half4 _InnerTint;
                half _DistortionStrength;
                half _ChromaticSplit;
                half _RingRadius;
                half _RingThickness;
                half _RimEmission;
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
                float dist = length(centered) * 2.0; // 0..1
                if (dist > 1.0) discard;

                float2 radialDir = dist > 0.0001 ? (centered / dist) : float2(0.0, 1.0);
                float bandDist = abs(dist - (float)_RingRadius);
                half waveMask = (half)smoothstep((float)_RingThickness, 0.0, bandDist);
                half outerEdge = (half)(1.0 - smoothstep(0.84, 1.0, dist));

                float t = _Time.y;
                half n = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv * 2.4 + float2(t * 0.45, -t * 0.35)).r;
                half shapedWave = waveMask * outerEdge * (0.72h + 0.38h * n);

                // Radial screen-space warp + subtle RGB chromatic split (bends reality behind the wave!)
                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float2 warpVec = radialDir * (float)(_DistortionStrength * shapedWave);
                float2 chrom = radialDir * (float)(_ChromaticSplit * shapedWave);

                half rCol = SampleSceneColor(saturate(screenUV + warpVec + chrom)).r;
                half gCol = SampleSceneColor(saturate(screenUV + warpVec)).g;
                half bCol = SampleSceneColor(saturate(screenUV + warpVec - chrom)).b;
                half3 warpedScene = half3(rCol, gCol, bCol);

                // Crisp leading crescent shimmer along the distortion wave
                half leadingRim = (half)smoothstep((float)_RingThickness * 0.42, 0.0, bandDist) * outerEdge;
                half3 rimGlow = _RimColor.rgb * leadingRim * _RimEmission * IN.color.rgb;
                half3 tintLayer = _InnerTint.rgb * shapedWave * 0.35h * IN.color.rgb;

                half sceneLuma = saturate(dot(warpedScene, half3(0.33h, 0.33h, 0.33h)) * 10.0h);
                half3 finalRgb = lerp(rimGlow + tintLayer, warpedScene + rimGlow * 0.75h + tintLayer, sceneLuma);
                half finalAlpha = saturate((shapedWave * 0.92h + leadingRim * 0.55h) * _Alpha * IN.color.a);
                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
