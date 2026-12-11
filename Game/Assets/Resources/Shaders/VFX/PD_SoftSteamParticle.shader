Shader "PlanetDiscover/VFX/SoftSteamParticle"
{
    Properties
    {
        _BaseMap ("Particle Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Softness ("Edge Softness", Range(0.5, 4.0)) = 2.2
        _WispStrength ("Organic Wisp Strength", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags { "Queue"="Transparent+50" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "SoftSteamParticle"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Softness;
                half _WispStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color       : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color       : COLOR;
                float2 uv         : TEXCOORD0;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float2 centered = IN.uv * 2.0 - 1.0;
                float dist = length(centered);

                // Máscara circular/nuvem orgânica calculada no shader (jamais forma borda quadrada!)
                float rawWisp = 0.84
                              + 0.10 * sin(centered.x * 5.2 + centered.y * 3.7 + _Time.y * 0.9)
                              + 0.06 * cos(centered.y * 6.8 - centered.x * 4.1 - _Time.y * 0.7);
                float wisp = lerp(0.98, rawWisp, saturate(_WispStrength));
                half radial = saturate(1.0 - dist / max(0.35, wisp));
                radial = pow(radial, _Softness);

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half alpha = radial * tex.a * IN.color.a * _BaseColor.a;
                half3 rgb = tex.rgb * IN.color.rgb * _BaseColor.rgb;
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
