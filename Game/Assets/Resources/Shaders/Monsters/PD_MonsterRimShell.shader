// Contorno (fresnel) sutil dos monstros de Khar-Dûn — passada aditiva por cima do URP Lit do monstro.
// Frio e mais forte em cima (luz de caverna vinda de cima); abaixo do limiar do bloom; some na neblina.
// Usado por KharDunMonsterReadability (material Resources/Materials/Monsters/Mat_MonsterRimShell).
Shader "PlanetDiscover/Monster/RimShell"
{
    Properties
    {
        _RimColor ("Cor do contorno", Color) = (0.50, 0.64, 0.80, 1)
        _RimStrength ("Força", Range(0, 2)) = 0.42
        _RimPower ("Expoente (fino = maior)", Range(0.5, 8)) = 2.6
        _TopBias ("Mais forte em cima", Range(0, 1)) = 0.45
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-50" "IgnoreProjector" = "True" }
        Pass
        {
            Name "MonsterRim"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor;
                half _RimStrength;
                half _RimPower;
                half _TopBias;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewDirWS = GetWorldSpaceViewDir(p.positionWS);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n = normalize(i.normalWS);
                half3 v = normalize(i.viewDirWS);
                half f = pow(saturate(1.0h - saturate(dot(n, v))), _RimPower);
                half up = saturate(n.y * 0.5h + 0.5h);
                half3 c = _RimColor.rgb * (_RimStrength * f * lerp(1.0h - _TopBias, 1.0h, up));
                c = MixFogColor(c, half3(0, 0, 0), i.fogFactor);
                return half4(c, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
