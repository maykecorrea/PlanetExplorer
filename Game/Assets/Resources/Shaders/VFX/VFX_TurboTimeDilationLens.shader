Shader "PlanetDiscover/VFX/TurboTimeDilationLens"
{
    Properties
    {
        [HDR] _CyanTint ("Temporal Leading Cyan HDR", Color) = (0.28, 0.94, 1.55, 1.0)
        [HDR] _GoldTint ("Chrono Gold Accent HDR", Color) = (1.50, 1.12, 0.42, 1.0)
        [HDR] _VioletTint ("Relativistic Wake Violet HDR", Color) = (0.72, 0.34, 1.55, 1.0)
        _Intensity ("Time Dilation Intensity (0..1)", Range(0.0, 1.0)) = 0.0
        _DistortionStrength ("Spacetime Refraction Strength", Range(0.0, 0.06)) = 0.022
        _ChromaticSplit ("Chromatic Time-Shear Split", Range(0.0, 0.025)) = 0.0085
        _TimeScaleFactor ("Temporal Ripple Speed", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+37"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "TurboTimeDilationLensForward"
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float4 screenPos   : TEXCOORD1;
                half4  color       : COLOR;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _CyanTint;
                half4 _GoldTint;
                half4 _VioletTint;
                float _Intensity;
                float _DistortionStrength;
                float _ChromaticSplit;
                float _TimeScaleFactor;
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
                float inten = saturate(_Intensity);
                if (inten <= 0.008) discard;

                float2 c = IN.uv - 0.5;
                float dist = length(c) * 2.0; // 0 = ship center, 1 = quad edge
                if (dist >= 0.98) discard;

                float2 radialDir = dist > 0.0001 ? (c / dist) : float2(0.0, 1.0);
                float2 tangentDir = float2(-radialDir.y, radialDir.x);

                // Strictly hollow clear core (ship stays 100% razor-sharp) & zero quad edge
                float innerHole = smoothstep(0.16, 0.42, dist);
                float outerFeather = 1.0 - smoothstep(0.68, 0.96, dist);
                float ringEnvelope = innerHole * outerFeather;

                float t = _Time.y * (1.25 + _TimeScaleFactor * 2.4);
                float ang = atan2(c.y, c.x);

                // Outward Einstein-dilation ripples + counter-rotating Kerr frame-drag swirl
                float waveA = sin(dist * 22.0 - t * 3.8) * 0.5 + 0.5;
                float waveB = cos(dist * 34.0 - t * 5.6 + ang * 2.0) * 0.5 + 0.5;
                float einsteinRing = exp(-pow((dist - (0.52 + sin(t * 1.4) * 0.04)) * 7.5, 2.0));
                float pulseRingDist = frac(t * 0.36);
                float expandingRipple = exp(-pow((dist - lerp(0.28, 0.92, pulseRingDist)) * 12.0, 2.0))
                                      * (1.0 - smoothstep(0.75, 1.0, pulseRingDist)) * outerFeather;

                float swirl = sin(ang * 4.0 + dist * 9.0 - t * 2.2) * 0.5 + 0.5;
                float lensStrength = (einsteinRing * 0.85 + ringEnvelope * (0.35 + 0.35 * waveA) + expandingRipple * 0.65) * ringEnvelope;

                // Bend background space/stars gently radially + tangentially (time-shear around the ship!)
                float2 bendVec = radialDir * (0.72 * (waveA - 0.35)) + tangentDir * (0.62 * (0.45 + 0.55 * swirl));
                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 0.0001);
                float2 warp = bendVec * (_DistortionStrength * inten * lensStrength);
                float2 chrom = (radialDir * 0.65 + tangentDir * 0.35) * (_ChromaticSplit * inten * (einsteinRing * 0.9 + expandingRipple * 0.75));

                float2 uvR = clamp(screenUV + warp + chrom, float2(0.002, 0.002), float2(0.998, 0.998));
                float2 uvG = clamp(screenUV + warp,         float2(0.002, 0.002), float2(0.998, 0.998));
                float2 uvB = clamp(screenUV + warp - chrom, float2(0.002, 0.002), float2(0.998, 0.998));

                half3 refracted = half3(
                    SampleSceneColor(uvR).r,
                    SampleSceneColor(uvG).g,
                    SampleSceneColor(uvB).b
                );
                half sceneLuma = dot(refracted, half3(0.299h, 0.587h, 0.114h));
                half scenePresent = saturate(sceneLuma * 6.5h);

                // Ultra-delicate chronal astrolabe ticks & dual counter-rotating arcs (time manipulation signature!)
                float tickAng = ang + t * 0.28;
                float tickWave = pow(max(0.0, cos(tickAng * 12.0)), 64.0);
                float tickBand = exp(-pow((dist - 0.61) * 26.0, 2.0));
                float ticks = tickWave * tickBand;

                float arcA = exp(-pow((dist - 0.56) * 44.0, 2.0)) * smoothstep(0.15, 0.65, sin(ang * 2.0 - t * 1.15));
                float arcB = exp(-pow((dist - 0.68) * 48.0, 2.0)) * smoothstep(0.22, 0.72, cos(ang * 3.0 + t * 0.85));
                float clockMask = saturate(ticks * 0.75 + arcA * 0.62 + arcB * 0.45) * outerFeather;

                // Subtle chromatic shimmer tint along lensing rim (cyan -> violet -> whisper gold)
                half3 rimHue = lerp(_CyanTint.rgb, _VioletTint.rgb, (half)smoothstep(0.42, 0.78, dist));
                rimHue = lerp(rimHue, _GoldTint.rgb, (half)(ticks * 0.72 + expandingRipple * 0.25));

                half rimGlowAmt = (half)(einsteinRing * 0.18 + expandingRipple * 0.16 + waveB * ringEnvelope * 0.055);
                half3 auraRgb = rimHue * (rimGlowAmt + (half)(clockMask * 0.22));

                // Blend real refracted space + subtle chronal glow without washing or darkening the ship
                half refractMix = saturate((half)(lensStrength * 0.82 * inten)) * scenePresent;
                half3 finalRgb = lerp(auraRgb, refracted + auraRgb, refractMix) * IN.color.rgb;
                half outAlpha = saturate((half)((refractMix * 0.68 + (rimGlowAmt * 0.92 + clockMask * 0.24) * inten) * IN.color.a));

                return half4(finalRgb, outAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
