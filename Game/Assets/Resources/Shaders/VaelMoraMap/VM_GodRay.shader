Shader "PlanetDiscover/VaelMora/GodRay"
{
    // Feixe de luz volumétrico falso entre as copas: cone aberto aditivo; borda suave pelo ângulo de visão, poeira em ruído rolando,
    // some perto do chão (depth soft), perto da câmera e na distância. uv.y = 0 na copa, 1 no chão.
    Properties
    {
        _Color ("Cor (HDR)", Color) = (0.55, 0.95, 0.85, 1)
        _Intensity ("Intensidade", Range(0, 4)) = 0.9
        _Soft ("Suavidade no chão (m)", Float) = 2.5
        _NearFade ("Some perto da câmera (m)", Float) = 6
        _FarFade ("Some longe (m)", Float) = 240
        _Dust ("Poeira", Range(0, 1)) = 0.55
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+20" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "VM_GodRay"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; float _Intensity, _Soft, _NearFade, _FarFade, _Dust;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; float3 nWS : TEXCOORD1; float2 uv : TEXCOORD2; float4 screen : TEXCOORD3; };
            float hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float vnoise(float2 p) { float2 i = floor(p), f = frac(p); float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), u.x), lerp(hash21(i + float2(0, 1)), hash21(i + 1), u.x), u.y); }
            V vert(A i)
            {
                V o; o.posWS = TransformObjectToWorld(i.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.posWS);
                o.nWS = TransformObjectToWorldNormal(i.normalOS); o.uv = i.uv; o.screen = ComputeScreenPos(o.positionCS); return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 v = GetWorldSpaceNormalizeViewDir(i.posWS);
                float edge = pow(saturate(abs(dot(normalize(i.nWS), v))), 1.55);          // centro do cone mais denso
                float along = smoothstep(0.0, 0.24, i.uv.y) * (1 - smoothstep(0.66, 1.0, i.uv.y) * 0.58);
                float t = _Time.y;
                float streak = 0.65 + 0.35 * pow(0.5 + 0.5 * sin(i.uv.x * 18.8495 + t * 0.12), 1.5);
                float dust = lerp(1, vnoise(float2(i.uv.x * 9, i.uv.y * 3 - t * 0.16)) * 0.65 + vnoise(float2(i.uv.x * 23 + 3, i.uv.y * 7 - t * 0.34)) * 0.62, _Dust);
                float shimmer = 0.90 + 0.10 * sin(t * 0.8 + i.posWS.x * 0.13);
                float2 suv = i.screen.xy / max(i.screen.w, 1e-4);
                float rawDepth = SampleSceneDepth(suv);
                float soft = 1.0;
                if (rawDepth > 0.0001 && rawDepth < 0.9999)
                {
                    float sceneZ = LinearEyeDepth(rawDepth, _ZBufferParams);
                    float z = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                    soft = saturate((sceneZ - z) / max(0.2, _Soft));
                }
                float dist = length(i.posWS - _WorldSpaceCameraPos);
                float fade = saturate((dist - 1.0) / max(0.5, _NearFade)) * (1 - saturate(dist / max(10.0, _FarFade)));
                float a = edge * along * streak * dust * shimmer * soft * fade * _Intensity;
                half3 tint = lerp(_Color.rgb, half3(1.0, 0.97, 0.84), saturate(edge * streak * 0.32));
                return half4(tint * a, 0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
