Shader "PlanetDiscover/VFX/SkillGroundDynamicLayer"
{
    Properties
    {
        _MainTex ("Stage Ground Art RGBA", 2D) = "white" {}
        [HDR] _PrimaryColor ("Primary HDR Tint", Color) = (0.38, 0.92, 1.0, 1.0)
        [HDR] _SecondaryColor ("Secondary Accent HDR", Color) = (1.0, 0.82, 0.36, 1.0)
        _StageProgress ("Stage Progress (0..1)", Range(0.0, 1.0)) = 0.5
        _RevealRadius ("Radial Reveal (0..1.25)", Range(0.0, 1.25)) = 1.0
        _DissolveAmount ("Organic Dissolve (0..1)", Range(0.0, 1.0)) = 0.0
        _SpinSpeed ("Spin Speed (rad/s)", Float) = 0.35
        _PulseIntensity ("Emissive Pulse HDR", Range(0.2, 5.0)) = 1.85
        _Alpha ("Global Alpha", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+22"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SkillGroundDynamicLayerForward"
            Blend SrcAlpha One
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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
                half4  color       : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _PrimaryColor;
                half4 _SecondaryColor;
                float _StageProgress;
                float _RevealRadius;
                float _DissolveAmount;
                float _SpinSpeed;
                float _PulseIntensity;
                float _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 c = IN.uv - 0.5;
                float dist = length(c) * 2.0; // 0..1
                if (dist > 1.0) discard;

                float ang = _Time.y * _SpinSpeed;
                float cs = cos(ang);
                float sn = sin(ang);
                float2 ruv = float2(c.x * cs - c.y * sn, c.x * sn + c.y * cs) + 0.5;

                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, ruv);
                half artLuma = max(tex.r, max(tex.g, tex.b));
                half artAlpha = max(tex.a, artLuma);

                // Stage 1-2 radial reveal with hot glowing leading wavefront
                float revealMask = 1.0 - smoothstep(_RevealRadius - 0.14, _RevealRadius, dist);
                float leadingWave = exp(-pow((dist - _RevealRadius * 0.92) * 11.0, 2.0)) * step(0.02, _RevealRadius) * step(_RevealRadius, 1.15);

                // Stage 3-5 harmonic pulse + organic outer-to-inner dissolution
                float waveNoise = sin(c.x * 19.0 + _Time.y * 2.6) * cos(c.y * 19.0 - _Time.y * 2.1) * 0.5 + 0.5;
                float dissolveThreshold = _DissolveAmount * 1.12;
                float dissolveMask = smoothstep(dissolveThreshold - 0.18, dissolveThreshold + 0.08, (float)artLuma * 0.72 + (1.0 - dist) * 0.28 + waveNoise * 0.14);

                float outerSoft = 1.0 - smoothstep(0.84, 1.0, dist);
                float pulse = 0.84 + 0.22 * sin(_Time.y * 5.2 - dist * 7.0);

                // Preserve rich full-color art while infusing skill HDR palette
                half3 paletteTint = lerp(_PrimaryColor.rgb, _SecondaryColor.rgb, (half)saturate(dist * 0.75 + _StageProgress * 0.35));
                half3 artRgb = lerp(tex.rgb * paletteTint * 1.35h, tex.rgb * 1.15h + paletteTint * 0.45h, 0.45h);
                half3 finalRgb = (artRgb * (half)(pulse * _PulseIntensity) + _SecondaryColor.rgb * (half)(leadingWave * 2.4)) * IN.color.rgb;

                half finalAlpha = saturate((half)((artAlpha * revealMask * dissolveMask + leadingWave * 0.65) * outerSoft * _Alpha) * IN.color.a);
                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
