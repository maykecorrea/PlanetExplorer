Shader "PlanetDiscover/Environment/StylizedVolumetricCloud"
{
    Properties
    {
        _LitColor ("Sunlit Top Color", Color) = (1.0, 0.99, 0.96, 1.0)
        _MidColor ("Mid Scattering Color", Color) = (0.87, 0.92, 0.98, 1.0)
        _ShadowColor ("Cool Underside Shadow Color", Color) = (0.56, 0.68, 0.84, 1.0)
        _RimColor ("Sun Silver-Lining Rim", Color) = (1.0, 0.96, 0.88, 1.0)
        _RainTint ("Rain Cloud Darkening Tint", Color) = (0.58, 0.66, 0.76, 1.0)
        _RainDarken ("Rain Darken Factor", Range(0.0, 1.0)) = 0.0
        _BillowAmp ("Organic Puff Billow Amplitude", Range(0.0, 0.6)) = 0.14
        _BillowSpeed ("Organic Puff Billow Speed", Float) = 0.45
        _RimStrength ("Silver-Lining Rim Strength", Range(0.0, 1.0)) = 0.28
        _FogInfluence ("Atmospheric Fog Blend", Range(0.0, 1.0)) = 0.35
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry+5"
        }

        Pass
        {
            Name "StylizedCloudForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS    : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                half   heightMask  : TEXCOORD2;
                float  fogFactor   : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _LitColor;
                float4 _MidColor;
                float4 _ShadowColor;
                float4 _RimColor;
                float4 _RainTint;
                float  _RainDarken;
                float  _BillowAmp;
                float  _BillowSpeed;
                float  _RimStrength;
                float  _FogInfluence;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;

                float3 worldPre = TransformObjectToWorld(IN.positionOS.xyz);
                float t = _Time.y * _BillowSpeed;
                float wave = sin(worldPre.x * 0.14 + t) * cos(worldPre.z * 0.12 - t * 0.85);
                float3 displacedOS = IN.positionOS.xyz + IN.normalOS * (wave * _BillowAmp);

                VertexPositionInputs posInputs = GetVertexPositionInputs(displacedOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                // Canal R da cor de vértice carrega a altura relativa do lóbulo (0 = base da nuvem, 1 = topo fofo)
                OUT.heightMask = IN.color.r;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 n = normalize(IN.normalWS);
                float3 viewDir = normalize(GetWorldSpaceViewDir(IN.positionWS));

                Light mainLight = GetMainLight();
                float3 lightDir = normalize(mainLight.direction);

                // Iluminação volumétrica estilizada (half-Lambert suave + gradiente vertical da nuvem)
                float ndotl = dot(n, lightDir) * 0.5 + 0.5;
                float heightTerm = saturate(IN.heightMask * 0.72 + n.y * 0.38 + 0.15);
                float sunShade = saturate(ndotl * 0.62 + heightTerm * 0.48);

                // Mistura em 3 tons: base azulada macia -> meio pérola -> topo branco-creme iluminado
                float3 col = lerp(_ShadowColor.rgb, _MidColor.rgb, smoothstep(0.18, 0.58, sunShade));
                col = lerp(col, _LitColor.rgb, smoothstep(0.52, 0.88, sunShade));

                // Brilho sutil de dispersão (silver lining) nas bordas voltadas para o sol
                float rim = pow(saturate(1.0 - max(0.0, dot(n, viewDir))), 2.4);
                float sunForward = saturate(dot(viewDir, -lightDir) * 0.5 + 0.5);
                col += _RimColor.rgb * (rim * _RimStrength * (0.45 + 0.55 * sunForward) * (1.0 - _RainDarken * 0.65));

                // Escurece suavemente para cinza-ardósia atmosférica quando nuvens de chuva se acumulam
                float3 rainCloudCol = col * _RainTint.rgb;
                col = lerp(col, rainCloudCol, saturate(_RainDarken));

                // Acompanha sutilmente o matiz do sol sem estourar o Bloom HDR
                float3 lightTint = lerp(float3(1.0, 1.0, 1.0), saturate(mainLight.color), 0.32);
                col *= lightTint;

                // Mistura suave com a neblina distante do cenário
                float3 fogged = MixFog(col, IN.fogFactor);
                col = lerp(col, fogged, _FogInfluence);

                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
