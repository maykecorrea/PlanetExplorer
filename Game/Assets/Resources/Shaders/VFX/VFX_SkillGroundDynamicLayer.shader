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
                // Peso físico de detalhe: mantém fendas/runas nítidas e impede névoas translúcidas de estourarem para branco chapado
                half texWeight = tex.a * smoothstep(0.05h, 0.72h, artLuma * 0.80h + tex.a * 0.30h);
                half artAlpha = saturate(max(texWeight, artLuma * tex.a));

                // Stage 1-2 radial reveal with crisp leading wavefront
                float revealMask = 1.0 - smoothstep(_RevealRadius - 0.14, _RevealRadius, dist);
                float leadingWave = exp(-pow((dist - _RevealRadius * 0.92) * 14.0, 2.0)) * step(0.02, _RevealRadius) * step(_RevealRadius, 1.12);

                // Stage 3-5 harmonic pulse + organic outer-to-inner dissolution
                float waveNoise = sin(c.x * 19.0 + _Time.y * 2.6) * cos(c.y * 19.0 - _Time.y * 2.1) * 0.5 + 0.5;
                float dissolveThreshold = _DissolveAmount * 1.12;
                float dissolveMask = smoothstep(dissolveThreshold - 0.18, dissolveThreshold + 0.08, (float)artLuma * 0.72 + (1.0 - dist) * 0.28 + waveNoise * 0.14);

                float outerSoft = 1.0 - smoothstep(0.74, 0.98, dist);
                float pulse = 0.88 + 0.14 * sin(_Time.y * 5.2 - dist * 7.0);

                // Preserva saturação e contraste das artes sem lavagem branca aditiva em solos claros
                half3 paletteTint = lerp(_PrimaryColor.rgb, _SecondaryColor.rgb, (half)saturate(dist * 0.70 + _StageProgress * 0.30));
                half3 artRgb = tex.rgb * lerp(half3(1.0h, 1.0h, 1.0h), paletteTint * 1.18h, 0.68h) + paletteTint * (artLuma * 0.16h);
                half intensityScale = (half)clamp(pulse * _PulseIntensity, 0.25, 1.85);
                half3 finalRgb = (artRgb * intensityScale + _SecondaryColor.rgb * (half)(leadingWave * 1.45)) * IN.color.rgb;

                half finalAlpha = saturate((half)((artAlpha * revealMask * dissolveMask + leadingWave * 0.42) * outerSoft * _Alpha) * IN.color.a);
                if (finalAlpha < 0.004h) discard;
                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
