Shader "PlanetDiscover/Environment/ZoneADecal"
{
    // Decal leve de terreno em UniversalForward (malha moldada ao heightfield — zero DBuffer, zero erro rosa):
    // mascara fundo preto/escuro de texturas JPG, aplica borda eliptica organica suave e suporta opacidade por vertice.
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Opacity ("Opacity", Range(0, 1)) = 0.85
        _EdgeSoftness ("Edge Softness", Range(0.05, 0.5)) = 0.30
        _BlackCut ("Black Cut", Range(0, 0.5)) = 0.05
        _WhiteCut ("White Cut", Range(0.05, 1.0)) = 0.28
        _CoreFill ("Center Fill (Scorch)", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "IgnoreProjector"="True" }

        Pass
        {
            Name "ZoneADecalForward"
            Tags { "LightMode"="UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            Offset -2, -2

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Opacity;
                half _EdgeSoftness;
                half _BlackCut;
                half _WhiteCut;
                half _CoreFill;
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
                float3 posWS      : TEXCOORD1;
                half   vertAlpha  : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.posWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                // Em D3D11, se COLOR nao existir, evita zerar o alpha
                half sumRgb = IN.color.r + IN.color.g + IN.color.b;
                OUT.vertAlpha = (sumRgb < 0.001h && IN.color.a < 0.001h) ? 1.0h : IN.color.a;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv * _BaseMap_ST.xy + _BaseMap_ST.zw);
                half3 col = tex.rgb * _BaseColor.rgb;

                // Borda eliptica organica suave: elimina qualquer recorte retangular
                float2 d = (IN.uv - 0.5) * 2.0;
                float warp = sin(IN.posWS.x * 1.37 + IN.posWS.z * 0.91) * 0.08
                           + cos(IN.posWS.x * 2.83 - IN.posWS.z * 2.17) * 0.05;
                float r = length(d) + warp;
                half edgeFade = saturate(1.0h - smoothstep(1.0 - _EdgeSoftness * 2.1, 0.98, r));
                edgeFade = edgeFade * edgeFade * (3.0h - 2.0h * edgeFade);

                // Mascara por luminancia/pico de canal para recortar o fundo preto das texturas JPG
                half maxCh = max(tex.r, max(tex.g, tex.b));
                half contentMask = smoothstep(_BlackCut, max(_BlackCut + 0.02h, _WhiteCut), maxCh);

                // Para queimado (scorch): mantem o miolo carbonizado opaco enquanto a borda some suavemente
                half centerCore = saturate(1.0h - smoothstep(0.18, 0.72, r)) * _CoreFill;
                half mask = max(contentMask, centerCore);

                half alpha = saturate(_Opacity * _BaseColor.a * IN.vertAlpha * edgeFade * mask);
                if (alpha < 0.01h) discard;

                col = MixFog(col, IN.fogFactor);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
