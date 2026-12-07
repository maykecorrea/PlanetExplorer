// Planet Discover · Mundo dos Sonhos · Partículas (poeira dourada, vaga-lumes, cachoeira ao contrário, cinzas do pesadelo).
// Aditivo com disco suave procedural (sem textura) e cor por vértice do ParticleSystem.
Shader "PlanetDiscover/Dream/Mote"
{
    Properties { [HDR] _Color("Cor", Color) = (1,1,1,1) _Softness("Suavidade", Range(0.5,6)) = 2.2 }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha One ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial) half4 _Color; half _Softness; CBUFFER_END
            struct A { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            V vert(A i) { V o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.color = i.color; o.uv = i.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                float r = length(i.uv - 0.5) * 2.0;
                float core = pow(saturate(1.0 - r), _Softness);
                float glow = exp(-r * 4.0) * 0.5;
                half4 c = i.color * _Color;
                return half4(c.rgb * (core + glow), saturate((core + glow) * c.a));
            }
            ENDHLSL
        }
    }
}
