Shader "PlanetDiscover/VFX/PillarClimbGlow"
{
    // Brilho que SOBE pelos frisos/nicho do Pilar do Enigma (sem Shader Graph, 1 variante, URP).
    // Desenhado como overlay aditivo sobre a própria malha do pilar: acende tudo abaixo de _GlowHeight (Y do mundo)
    // e põe um anel mais forte na frente da subida. Cor/altura/intensidade vêm por MaterialPropertyBlock por slot.
    // Fica em Resources/ → entra no build sem depender de stripping.
    Properties
    {
        [HDR] _GlowColor ("Glow Color", Color) = (0.3, 0.9, 1.0, 1.0)
        _GlowHeight ("Glow Front Height (world Y)", Float) = 0
        _RingWidth ("Ring Width (m)", Float) = 0.32
        _RingBoost ("Ring Boost", Float) = 2.2
        _EdgeSoftness ("Front Softness (m)", Float) = 0.18
        _Intensity ("Intensity", Float) = 1
        _RimPower ("Rim Power", Float) = 2.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-1"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "PillarClimbGlow"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
                float _GlowHeight;
                float _RingWidth;
                float _RingBoost;
                float _EdgeSoftness;
                float _Intensity;
                float _RimPower;
            CBUFFER_END

            Varyings vert(Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionHCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float y = i.positionWS.y;
                // aceso abaixo da frente (borda suave)
                float lit = saturate((_GlowHeight - y) / max(_EdgeSoftness, 1e-3) + 0.5);
                // anel na frente da subida
                float d = (y - _GlowHeight) / max(_RingWidth, 1e-3);
                float ring = exp(-d * d * 2.0) * _RingBoost;
                // realce de quina (as arestas brilham mais que a face chapada)
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float rim = pow(1.0 - saturate(abs(dot(normalize(i.normalWS), v))), _RimPower);
                float g = lit * (0.7 + 0.6 * rim) + ring;
                return half4(_GlowColor.rgb * (g * _Intensity), 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
