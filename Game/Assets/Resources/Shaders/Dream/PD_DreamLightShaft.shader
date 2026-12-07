// Planet Discover · Mundo dos Sonhos · God ray suave (quad aditivo alinhado à direção da lua).
// Perfil gaussiano na largura, fade no comprimento, estrias de poeira que descem devagar, some quando visto de lado
// (fresnel invertido) e ao tocar a geometria (profundidade). Barato: algumas dezenas de quads no mundo todo.
Shader "PlanetDiscover/Dream/LightShaft"
{
    Properties
    {
        [HDR] _Color("Cor", Color) = (0.6,0.5,1.0,1)
        _Intensity("Intensidade", Range(0,2)) = 0.35
        _SoftDepth("Interseção suave (m)", Float) = 4
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial) half4 _Color; half _Intensity; float _SoftDepth; CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; float3 nWS : TEXCOORD2; float4 screen : TEXCOORD3; };
            V vert(A i)
            {
                V o; o.posWS = TransformObjectToWorld(i.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.posWS);
                o.nWS = TransformObjectToWorldNormal(i.normalOS); o.uv = i.uv; o.screen = ComputeScreenPos(o.positionCS); return o;
            }
            float h11(float x) { return frac(sin(x * 127.1) * 43758.5453); }
            float n1(float x) { float i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return lerp(h11(i), h11(i + 1), f); }
            half4 frag(V i) : SV_Target
            {
                float t = _Time.y;
                float x = i.uv.x * 2.0 - 1.0;
                float prof = exp(-x * x * 4.5);
                float len = smoothstep(0.0, 0.25, i.uv.y) * smoothstep(1.0, 0.55, i.uv.y);
                float streak = 0.55 + 0.45 * n1(i.uv.x * 23.0 + 3.0) * (0.6 + 0.4 * n1(i.uv.y * 6.0 + t * 0.15 + i.uv.x * 9.0));
                float3 vd = normalize(GetWorldSpaceViewDir(i.posWS));
                float face = saturate(abs(dot(normalize(i.nWS), vd)) * 1.6 - 0.15);
                float2 suv = i.screen.xy / i.screen.w;
                float soft = saturate((LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams) - LinearEyeDepth(i.positionCS.z, _ZBufferParams)) / max(0.01, _SoftDepth));
                float camD = distance(GetCameraPositionWS(), i.posWS);
                float nearF = saturate((camD - 4.0) / 20.0);
                float a = prof * len * streak * face * soft * nearF * _Intensity * (0.85 + 0.15 * sin(t * 0.4 + i.posWS.x * 0.05));
                return half4(_Color.rgb * a, 0);
            }
            ENDHLSL
        }
    }
}
