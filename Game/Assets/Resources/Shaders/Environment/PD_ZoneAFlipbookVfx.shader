Shader "PlanetDiscover/Environment/ZoneAFlipbookVfx"
{
    // Shader leve URP para flipbooks 4x4 JPG com fundo preto (fumaca escura, poeira, brasas, faiscas, cristais, godray).
    // Remove 100% o fundo preto por luminancia + fade suave nas bordas de cada celula 4x4 (zero quadrados pretos!).
    Properties
    {
        _BaseMap ("Flipbook Map", 2D) = "black" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _GridSize ("Flipbook Grid (X, Y)", Vector) = (4, 4, 0, 0)
        _BlackCut ("Black Cut", Range(0, 0.4)) = 0.035
        _WhiteCut ("White Cut", Range(0.05, 1.0)) = 0.28
        _EdgeFade ("Cell Edge Fade", Range(0.01, 0.3)) = 0.10
        _Intensity ("Color Intensity", Range(0.2, 3.0)) = 1.0
        _SrcBlend ("Src Blend", Float) = 5
        _DstBlend ("Dst Blend", Float) = 10
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "IgnoreProjector"="True" }

        Pass
        {
            Name "ZoneAFlipbookVfx"
            Tags { "LightMode"="UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _GridSize;
                half4 _BaseColor;
                half _BlackCut;
                half _WhiteCut;
                half _EdgeFade;
                half _Intensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                half sumRgb = IN.color.r + IN.color.g + IN.color.b;
                OUT.color = (sumRgb < 0.001h && IN.color.a > 0.99h) ? half4(1, 1, 1, 1) : IN.color;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);

                // Mascara por pico de canal: fundo preto do JPG vira alpha 0 sem quadrados escuros
                half peak = max(tex.r, max(tex.g, tex.b));
                half keyAlpha = smoothstep(_BlackCut, max(_BlackCut + 0.02h, _WhiteCut), peak);

                // Fade nas bordas internas da celula 4x4 para eliminar qualquer aresta quadrada do flipbook
                float2 cellUv = frac(IN.uv * max(_GridSize.xy, float2(1.0, 1.0)));
                float2 border = min(cellUv, 1.0 - cellUv);
                half edgeMask = smoothstep(0.0, _EdgeFade, border.x) * smoothstep(0.0, _EdgeFade, border.y);

                half alpha = saturate(keyAlpha * edgeMask * _BaseColor.a * IN.color.a);
                if (alpha < 0.005h) discard;

                half3 rgb = tex.rgb * _BaseColor.rgb * IN.color.rgb * _Intensity;
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
