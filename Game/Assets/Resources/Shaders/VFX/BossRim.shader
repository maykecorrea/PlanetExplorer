// Contorno de leitura dos chefes: fresnel aditivo desenhado DEPOIS dos transparentes (vórtices, ondas), com ZTest na
// profundidade do próprio chefe — a silhueta atravessa o efeito sem cobrir o herói nem os avisos que estão na frente.
Shader "PlanetDiscover/VFX/BossRim"
{
    Properties
    {
        _RimColor ("Rim Color", Color) = (0.5, 1, 1, 1)
        _RimStrength ("Rim Strength", Float) = 0.6
        _RimPower ("Rim Power", Float) = 3.0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+100" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "BossRim"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor; half _RimStrength; half _RimPower;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };
            Varyings vert(Attributes i)
            {
                Varyings o; VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS; o.normalWS = TransformObjectToWorldNormal(i.normalOS); return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                half fr = pow(1.0h - saturate(abs(dot(normalize(i.normalWS), v))), _RimPower);
                return half4(_RimColor.rgb * (fr * _RimStrength), 0);
            }
            ENDHLSL
        }
    }
}
