// Planet Discover · Teletransporte · Partícula de energia (mote): disco suave procedural com núcleo branco quente,
// aditivo e HDR (amigo do bloom). Sem textura, sem bordas retas.
Shader "PlanetDiscover/VFX/TransporterMote"
{
    Properties
    {
        [HDR] _Color ("Cor", Color) = (1,1,1,1)
        _Intensity ("Intensidade HDR", Range(0, 12)) = 4
        _Softness ("Suavidade", Range(0.5, 8)) = 2.6
        _CoreWhite ("Núcleo Branco", Range(0, 1)) = 0.6
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+20" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                half _Softness;
                half _CoreWhite;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; half fog : TEXCOORD1; };
            V vert(A i)
            {
                V o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.color = i.color;
                o.uv = i.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float r = length(i.uv - 0.5) * 2.0;
                float core = pow(saturate(1.0 - r), _Softness);
                float halo = exp(-r * 3.5) * 0.45 * saturate(1.0 - r * r);
                half3 tint = i.color.rgb * _Color.rgb;
                half3 rgb = lerp(tint, half3(1, 1, 1), saturate(pow(core, 3.0) * _CoreWhite));
                half a = saturate((core + halo) * i.color.a * _Color.a);
                rgb = MixFogColor(rgb * _Intensity, half3(0, 0, 0), i.fog);
                return half4(rgb, a);
            }
            ENDHLSL
        }
    }
}
