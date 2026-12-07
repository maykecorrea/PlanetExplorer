// fx/colosso-power-aaa — pedaços de rocha arrancados pelo impacto (ParticleSystem em modo malha). Luz principal simples
// (Lambert + ambiente) e brasa magenta nas arestas que esfria com a vida da partícula (cor de vértice: a = calor).
Shader "PlanetDiscover/VFX/ColossoDebris"
{
    Properties
    {
        _BaseColor ("Rocha", Color) = (0.24, 0.21, 0.27, 1)
        [HDR] _EmberColor ("Brasa (HDR)", Color) = (1.8, 0.12, 1.4, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ColossoDebris"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor; half4 _EmberColor;
            CBUFFER_END
            struct Attr { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Vary { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; float3 w : TEXCOORD1; half4 color : COLOR; };
            Vary vert(Attr i)
            {
                Vary v; v.w = TransformObjectToWorld(i.positionOS.xyz); v.positionCS = TransformWorldToHClip(v.w); v.n = TransformObjectToWorldNormal(i.normalOS);
                v.color = i.color; return v;
            }
            half4 frag(Vary i) : SV_Target
            {
                Light L = GetMainLight();
                float3 n = normalize(i.n);
                half3 lit = _BaseColor.rgb * (L.color * saturate(dot(n, L.direction)) * 0.8 + SampleSH(n) + 0.06);
                float3 vdir = normalize(GetWorldSpaceViewDir(i.w));
                float rimE = pow(saturate(1.0 - abs(dot(n, vdir))), 4.0);
                half3 ember = _EmberColor.rgb * (rimE * 0.9 + 0.05) * i.color.a;
                return half4(lit * i.color.rgb + ember, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex v2
            #pragma fragment f2
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 v2(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half f2() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
