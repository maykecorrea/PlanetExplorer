Shader "PlanetDiscover/VFX/WarpAlcubierreBubble"
{
    Properties
    {
        [HDR] _BowColor ("Bow Compression Plasma HDR", Color) = (2.6, 3.8, 4.8, 1.0)
        [HDR] _MidColor ("Cherenkov Shell Cyan HDR", Color) = (0.18, 1.95, 3.60, 1.0)
        [HDR] _WakeColor ("Expansion Wake Violet HDR", Color) = (1.35, 0.28, 3.10, 1.0)
        [HDR] _GoldColor ("Imperial Gold Arcs HDR", Color) = (3.20, 2.18, 0.64, 1.0)
        _Intensity ("Bubble Intensity (0..1)", Range(0.0, 1.0)) = 0.0
        _SpeedFactor ("Wave Speed Multiplier", Float) = 1.0
        _FresnelPower ("Hull Clarity Fresnel Power", Range(1.5, 6.0)) = 3.2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+34"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VFX_WarpAlcubierreBubble"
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
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                float3 posOS : TEXCOORD2;
                float3 normalOS : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BowColor;
                half4 _MidColor;
                half4 _WakeColor;
                half4 _GoldColor;
                half _Intensity;
                float _SpeedFactor;
                float _FresnelPower;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float t = _Time.y * (3.2 + _SpeedFactor * 2.5);
                // Subtle high-frequency spacetime flutter around the Mach cone envelope
                float ripple = sin(IN.positionOS.z * 7.0 + t) * 0.025 * (float)_Intensity;
                float3 posOS = IN.positionOS.xyz * (1.0 + ripple);

                float3 posWS = TransformObjectToWorld(posOS);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.posOS = posOS;
                OUT.normalOS = IN.normalOS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half inten = saturate(_Intensity);
                if (inten <= 0.004h) discard;

                float3 N = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDirWS);
                float3 nOS = normalize(IN.normalOS);
                float t = _Time.y * (4.0 + _SpeedFactor * 4.5);

                // Strictly grazing Fresnel: ship hull inside stays 100% razor-clear from 360° outside angles!
                half ndv = saturate(abs((half)dot(N, V)));
                half fresnel = pow(max(1.0h - ndv, 0.0001h), (half)_FresnelPower);

                // Local +Z is ship nose (bow compression), -Z is rear expansion wake
                float axialZ = clamp(nOS.z, -1.0, 1.0);
                half bowShock = (half)pow(saturate(axialZ), 2.4);
                half wakeBand = (half)pow(saturate(-axialZ), 1.6);

                // Sweeping Mach shock rings moving nose -> tail across the teardrop shell
                float ang = atan2(nOS.y, nOS.x);
                float wave1 = sin(axialZ * 18.0 + t * 2.6 + ang * 2.0) * 0.5 + 0.5;
                float wave2 = sin(axialZ * 30.0 + t * 4.1 - ang * 3.0) * 0.5 + 0.5;
                half machLines = pow(max((half)wave1, 0.0001h), 6.0h) * 0.65h + pow(max((half)wave2, 0.0001h), 10.0h) * 0.55h;

                // Helical ionized Cherenkov ribbons wrapping the bow & tail
                float helix = sin(ang * 4.0 + axialZ * 9.0 + t * 1.4) * 0.5 + 0.5;
                half helixArc = pow(max((half)helix, 0.0001h), 8.0h);

                half3 col = lerp(_WakeColor.rgb, _MidColor.rgb, (half)smoothstep(-0.65, 0.35, axialZ));
                col = lerp(col, _BowColor.rgb, (half)smoothstep(0.45, 0.96, axialZ));
                col += _GoldColor.rgb * (helixArc * 0.68h + bowShock * 0.35h);

                half strength = fresnel * (0.68h + machLines * 0.85h + helixArc * 0.52h)
                              + bowShock * (0.38h + fresnel * 0.95h)
                              + wakeBand * machLines * 0.34h;

                // Softly vanish right at the very back tail tip so the cone never ends abruptly
                half tailFade = (half)smoothstep(-0.98, -0.58, axialZ);
                half alpha = saturate(strength * tailFade * inten * 0.92h);
                return half4(col * (0.85h + 0.65h * bowShock + 0.45h * machLines), alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
