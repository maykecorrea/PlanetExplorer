Shader "PlanetDiscover/VFX/TemporalGravityDistortion"
{
    Properties
    {
        _ClockTex ("Chrono / Gravity Mandala Map", 2D) = "black" {}
        [HDR] _RimColor ("Chrono Lensing Rim HDR", Color) = (0.35, 0.92, 1.45, 1.0)
        [HDR] _SecondaryColor ("Gravity Accent HDR", Color) = (0.98, 0.78, 0.32, 1.0)
        _DistortionStrength ("Spacetime Refraction Strength", Range(0.0, 0.14)) = 0.055
        _ChromaticSplit ("Chromatic Dispersion", Range(0.0, 0.045)) = 0.014
        _GravitySign ("Gravity Sign (-1 Lift, 0 Stasis, +1 Collapse)", Range(-1.5, 1.5)) = 1.0
        _TimeDirection ("Time Flow (-1 Rewind, 0 Freeze, +1 Dilate)", Range(-2.0, 2.0)) = 1.0
        _StageProgress ("Stage Progress (0..1)", Range(0.0, 1.0)) = 0.45
        _ClockOverlayAlpha ("Clockwork / Mandala Alpha", Range(0.0, 1.5)) = 0.72
        _DesaturateInside ("Temporal Desaturation Inside Lens", Range(0.0, 0.85)) = 0.30
        _Alpha ("Global Alpha", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+48"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "TemporalGravityDistortionForward"
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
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
                half   fogFactor   : TEXCOORD2;
                half4  color       : COLOR;
            };

            TEXTURE2D(_ClockTex);
            SAMPLER(sampler_ClockTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor;
                half4 _SecondaryColor;
                float _DistortionStrength;
                float _ChromaticSplit;
                float _GravitySign;
                float _TimeDirection;
                float _StageProgress;
                float _ClockOverlayAlpha;
                float _DesaturateInside;
                float _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.screenPos = ComputeScreenPos(OUT.positionHCS);
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 centered = IN.uv - 0.5;
                float dist = length(centered) * 2.0; // 0..1
                if (dist > 1.0) discard;

                float2 radialDir = dist > 0.0001 ? (centered / dist) : float2(0.0, 1.0);
                float2 tangentDir = float2(-radialDir.y, radialDir.x);

                // Smooth circular outer feather so no quad or disc boundary is ever visible
                float outerMask = 1.0 - smoothstep(0.74, 0.99, dist);
                float einsteinRing = exp(-pow((dist - lerp(0.32, 0.78, _StageProgress)) * 6.5, 2.0));
                float innerWell = (1.0 - smoothstep(0.0, 0.72, dist));

                float t = _Time.y * _TimeDirection;
                float angle = atan2(centered.y, centered.x);

                // Gravitational lensing curvature + spiraling time-shear ripples
                float ripple = sin(dist * 18.0 - t * 4.8) * 0.5 + 0.5;
                float spiral = sin(angle * 6.0 + dist * 10.0 - t * 3.2) * 0.5 + 0.5;
                float lensProfile = (einsteinRing * 0.85 + innerWell * 0.55 * (0.6 + 0.4 * ripple)) * outerMask;

                // Gravity sign bends light inward (+1 singularity), outward (-1 anti-gravity lift), or pure shear (0 stasis)
                float2 bendVec = radialDir * (_GravitySign * 0.82) + tangentDir * (0.48 * (_TimeDirection >= 0.0 ? 1.0 : -1.0) * (0.4 + 0.6 * spiral));
                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float2 warp = bendVec * (_DistortionStrength * lensProfile);
                float2 chrom = (radialDir * 0.7 + tangentDir * 0.3) * (_ChromaticSplit * (einsteinRing + 0.35 * innerWell) * outerMask);

                float2 uvR = clamp(screenUV + warp + chrom, float2(0.002, 0.002), float2(0.998, 0.998));
                float2 uvG = clamp(screenUV + warp,         float2(0.002, 0.002), float2(0.998, 0.998));
                float2 uvB = clamp(screenUV + warp - chrom, float2(0.002, 0.002), float2(0.998, 0.998));

                half3 refracted = half3(
                    SampleSceneColor(uvR).r,
                    SampleSceneColor(uvG).g,
                    SampleSceneColor(uvB).b
                );

                // Subtle temporal desaturation / sepia-cyan shift inside the distorted time field
                half luma = dot(refracted, half3(0.299h, 0.587h, 0.114h));
                half3 timeShifted = lerp(refracted, half3(luma, luma, luma) * lerp(_RimColor.rgb, _SecondaryColor.rgb, 0.45h) * 0.85h, (half)(_DesaturateInside * innerWell * outerMask));

                // Rotating mandala/clockwork art texture composited cleanly in world space
                float rotAng = t * 0.55;
                float cs = cos(rotAng);
                float sn = sin(rotAng);
                float2 rotUv = float2(centered.x * cs - centered.y * sn, centered.x * sn + centered.y * cs) + 0.5;
                half4 clockSample = SAMPLE_TEXTURE2D(_ClockTex, sampler_ClockTex, rotUv);
                half clockLuma = dot(clockSample.rgb, half3(0.299h, 0.587h, 0.114h));
                half clockPeak = max(clockSample.r, max(clockSample.g, clockSample.b));
                half clockSignal = smoothstep(0.03h, 0.14h, max(clockLuma, clockPeak));
                // Guard against default "black" (0,0,0,1) or opaque-alpha textures turning the whole disc solid
                half clockMask = clockSignal * clockSample.a * (half)outerMask;

                half3 rimGlow = lerp(_RimColor.rgb, _SecondaryColor.rgb, (half)spiral) * (half)(einsteinRing * 1.35 * outerMask);
                half3 artLayer = clockSample.rgb * lerp(_RimColor.rgb, _SecondaryColor.rgb, 0.38h) * (half)_ClockOverlayAlpha * clockMask;
                // Fade only emissive overlays into fog; refracted scene color is already fogged.
                rimGlow = MixFogColor(rimGlow, half3(0.0h, 0.0h, 0.0h), IN.fogFactor);
                artLayer = MixFogColor(artLayer, half3(0.0h, 0.0h, 0.0h), IN.fogFactor);

                half scenePresent = saturate(dot(refracted, half3(0.33h, 0.33h, 0.33h)) * 8.0h);
                half3 composed = lerp(rimGlow + artLayer, timeShifted + rimGlow * 0.72h + artLayer, scenePresent);
                composed *= IN.color.rgb;

                half outAlpha = saturate((half)((lensProfile * 0.92 + einsteinRing * 0.58 * outerMask) * _Alpha) * IN.color.a + clockMask * (half)(_ClockOverlayAlpha * 0.82 * _Alpha) * IN.color.a);
                clip(outAlpha - 0.004h);
                return half4(composed, outAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
