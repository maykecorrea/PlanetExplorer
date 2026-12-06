// Efeitos de chão da Gênese (feat/boss-genese) — decal em malha que acompanha o relevo (pré-multiplicado, sem ZWrite):
//  _Mode 0 = Rachadura: fissuras Voronoi escuras com brilho esmeralda/dourado no fundo (ao longo da linha/leque das raízes)
//  _Mode 1 = Poça de cura: disco luminoso com cáusticas animadas e anel suave
//  _Mode 2 = Telegraph: área esmeralda com borda viva + rachaduras que avançam com _Progress (origem → ponta)
// uv.x = atravessado (0..1), uv.y = ao longo/raio (0..1). _Fade/_Progress por instância (MaterialPropertyBlock).
Shader "PlanetDiscover/VFX/GenesisGroundFx"
{
    Properties
    {
        _Mode ("Modo", Float) = 0
        _Color ("Brilho (HDR)", Color) = (0.2, 2.2, 0.9, 1)
        _Color2 ("Brilho 2 (HDR)", Color) = (1.8, 1.2, 0.35, 1)
        _Dark ("Escurecimento", Range(0, 1)) = 0.55
        _CrackScale ("Escala das fissuras", Float) = 0.9
        _Fade ("Fade (instância)", Range(0, 1)) = 1
        _Progress ("Progresso (instância)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Offset -2, -2
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex GVert
            #pragma fragment GFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "GenesisGroundCommon.hlsl"

            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; float2 dm : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };

            V GVert(A i)
            {
                V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = i.uv; o.dm = i.uv1;
                return o;
            }

            half4 GFrag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float fade = UNITY_ACCESS_INSTANCED_PROP(GenesisGroundProps, _Fade);
                float prog = UNITY_ACCESS_INSTANCED_PROP(GenesisGroundProps, _Progress);
                return GenesisGroundPattern(i.uv.x, i.uv.y, i.positionWS.xz, fade, prog, i.dm);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
