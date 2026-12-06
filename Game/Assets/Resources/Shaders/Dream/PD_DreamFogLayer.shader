// Planet Discover · Mundo dos Sonhos · Camada de névoa (planos grandes empilhados em alturas diferentes).
// Ruído fbm em XZ do mundo rolando devagar, fade suave na interseção com a cena (profundidade), fade perto da câmera
// (nunca mostra a borda do plano ao atravessar) e fade radial na borda. Dá profundidade em camadas sem custo de volume.
Shader "PlanetDiscover/Dream/FogLayer"
{
    Properties
    {
        _Color("Cor", Color) = (0.2,0.18,0.4,1)
        _Density("Densidade", Range(0,1)) = 0.35
        _Scale("Escala do ruído", Float) = 0.012
        _Scroll("Vento (xz)", Vector) = (0.6,0.2,0,0)
        _SoftDepth("Interseção suave (m)", Float) = 6
        _NearFade("Fade perto da câmera (m)", Float) = 18
        _Radius("Raio do plano", Float) = 330
        _Center("Centro", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-20" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half _Density; float _Scale; float4 _Scroll; float _SoftDepth, _NearFade, _Radius; float4 _Center;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; float4 screen : TEXCOORD1; };
            V vert(A i)
            {
                V o; o.posWS = TransformObjectToWorld(i.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.posWS);
                o.screen = ComputeScreenPos(o.positionCS); return o;
            }
            float h21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float n2(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(h21(i), h21(i + float2(1,0)), f.x), lerp(h21(i + float2(0,1)), h21(i + float2(1,1)), f.x), f.y); }
            float fbm(float2 p) { float v = 0, a = 0.5; [unroll] for (int k = 0; k < 5; k++) { v += a * n2(p); p = p * 2.03 + 17.1; a *= 0.5; } return v; }
            half4 frag(V i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.posWS.xz * _Scale;
                float2 warp = float2(fbm(p * 0.7 + t * 0.01), fbm(p * 0.7 - 3.7));
                float nz = fbm(p + warp * 1.4 + _Scroll.xy * t * 0.01);
                float cloud = smoothstep(0.35, 0.8, nz);
                float2 suv = i.screen.xy / i.screen.w;
                float sceneEye = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                float fragEye = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float soft = saturate((sceneEye - fragEye) / max(0.01, _SoftDepth));
                float camD = distance(GetCameraPositionWS(), i.posWS);
                float nearF = saturate((camD - _NearFade * 0.3) / max(0.01, _NearFade));
                float edge = 1.0 - smoothstep(_Radius * 0.6, _Radius, distance(i.posWS.xz, _Center.xz));
                float a = cloud * _Density * soft * nearF * edge;
                float3 col = _Color.rgb * (0.75 + 0.35 * nz);
                return half4(col, saturate(a));
            }
            ENDHLSL
        }
    }
}
