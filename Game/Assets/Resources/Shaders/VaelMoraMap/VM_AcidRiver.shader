Shader "PlanetDiscover/VaelMora/AcidRiver"
{
    // Alias padronizado do rio verde de Vael-Mora: compartilha 100% da biblioteca física de água realista
    // (PD_RealisticWaterCommon.hlsl — ondas de Gerstner, refração de Snell, Beer-Lambert, Fresnel, SSS,
    // cáusticas, espuma de margem e ripples dinâmicos) com paleta esmeralda-verde por padrão.
    Properties
    {
        _NormalMap ("Water Normal Map", 2D) = "bump" {}
        _CausticsTex ("Caustics & Ripples Texture", 2D) = "white" {}

        _ShallowColor ("Raso", Color) = (0.11, 0.54, 0.34, 0.48)
        _DeepColor ("Fundo", Color) = (0.015, 0.16, 0.10, 0.90)
        _FoamColor ("Espuma", Color) = (0.62, 0.88, 0.72, 0.76)
        _FresnelColor ("Reflexo Fresnel", Color) = (0.46, 0.84, 0.68, 1.00)
        [HDR] _CausticColor ("Cáustica (HDR)", Color) = (0.36, 1.18, 0.64, 1.00)
        [HDR] _ScatterColor ("Subsurface Scattering (Crista)", Color) = (0.16, 0.88, 0.44, 1.00)

        _DepthAbsorption ("Absorção por metro", Range(0.05, 3.0)) = 0.72
        _RefractionStrength ("Refração", Range(0.0, 0.12)) = 0.042
        _FoamDepth ("Profundidade da espuma (m)", Range(0.05, 2.5)) = 0.78
        _NormalStrength ("Força da normal", Range(0.0, 2.0)) = 0.85
        _FresnelPower ("Fresnel Power", Range(0.8, 6.0)) = 4.2
        _SpecularIntensity ("Brilho Specular", Range(0.0, 3.0)) = 1.0
        _CausticScale ("Escala da cáustica", Float) = 0.34
        _FlowDir ("Direção do fluxo (xz) + velocidade (z)", Vector) = (0.45, 0.89, 0.55, 0.0)
        _WaveSpeed ("Wave Scroll Speed", Vector) = (0.045, 0.032, -0.036, 0.048)
        _Tiling ("Detail Tiling", Vector) = (0.28, 0.28, 0.0, 0.0)
        _WaveAmp ("Onda de Gerstner", Range(0.0, 1.0)) = 0.24
        _UseEdgeMask ("Use UV Edge Shore Fallback", Range(0, 1)) = 0.0

        _Wave0 ("Gerstner Wave 0", Vector) = (0.94, 0.34, 0.14, 11.5)
        _Wave1 ("Gerstner Wave 1", Vector) = (0.42, 0.91, 0.11, 7.4)
        _Wave2 ("Gerstner Wave 2", Vector) = (-0.78, 0.62, 0.09, 4.6)
        _Wave3 ("Gerstner Wave 3", Vector) = (0.25, -0.97, 0.07, 2.9)

        _Ripple0 ("Dynamic Ripple 0", Vector) = (0, -999, 0, 10)
        _Ripple1 ("Dynamic Ripple 1", Vector) = (0, -999, 0, 10)
        _Ripple2 ("Dynamic Ripple 2", Vector) = (0, -999, 0, 10)
        _Ripple3 ("Dynamic Ripple 3", Vector) = (0, -999, 0, 10)
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "VM_AcidRiver"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            #include "../Environment/PD_RealisticWaterCommon.hlsl"

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);
            TEXTURE2D(_CausticsTex);
            SAMPLER(sampler_CausticsTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _NormalMap_ST;
                float4 _CausticsTex_ST;
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                half4 _FresnelColor;
                half4 _CausticColor;
                half4 _ScatterColor;
                float _DepthAbsorption;
                float _RefractionStrength;
                float _FoamDepth;
                float _NormalStrength;
                float _FresnelPower;
                float _SpecularIntensity;
                float _CausticScale;
                float4 _FlowDir;
                float4 _WaveSpeed;
                float4 _Tiling;
                float _WaveAmp;
                float _UseEdgeMask;
                float4 _Wave0;
                float4 _Wave1;
                float4 _Wave2;
                float4 _Wave3;
                float4 _Ripple0;
                float4 _Ripple1;
                float4 _Ripple2;
                float4 _Ripple3;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V
            {
                float4 positionHCS : SV_POSITION;
                float3 posWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                float4 uvCrestFog : TEXCOORD4;
            };

            V vert(A i)
            {
                V o;
                float3 basePosWS = TransformObjectToWorld(i.positionOS.xyz);
                float3 displacedWS;
                float3 gerstnerN;
                float waveCrest;
                float edgeAtten = _UseEdgeMask > 0.5
                    ? saturate((0.92 - length((i.uv - 0.5) * 2.0)) * 1.8) * 0.28
                    : 1.0;
                PD_EvaluateGerstnerSurface(basePosWS, _Time.y, _WaveAmp * edgeAtten, _Wave0, _Wave1, _Wave2, _Wave3, displacedWS, gerstnerN, waveCrest);
                o.posWS = displacedWS;
                o.positionHCS = TransformWorldToHClip(displacedWS);
                o.normalWS = gerstnerN;
                o.viewDirWS = GetWorldSpaceNormalizeViewDir(displacedWS);
                o.screenPos = ComputeScreenPos(o.positionHCS);
                o.uvCrestFog = float4(i.uv.x, i.uv.y, waveCrest, ComputeFogFactor(o.positionHCS.z));
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                PDWaterShadeParams P;
                P.posWS = i.posWS;
                P.gerstnerNormalWS = normalize(i.normalWS);
                P.viewDirWS = i.viewDirWS;
                P.screenPos = i.screenPos;
                P.positionCSZ = i.positionHCS.z;
                P.uv = i.uvCrestFog.xy;
                P.waveCrest = i.uvCrestFog.z;
                P.fogFactor = i.uvCrestFog.w;

                P.shallowColor = _ShallowColor;
                P.deepColor = _DeepColor;
                P.foamColor = _FoamColor;
                P.fresnelColor = _FresnelColor;
                P.causticColor = _CausticColor;
                P.scatterColor = _ScatterColor;

                P.depthAbsorption = _DepthAbsorption;
                P.refractionStrength = _RefractionStrength;
                P.foamDepth = _FoamDepth;
                P.normalStrength = _NormalStrength;
                P.fresnelPower = _FresnelPower;
                P.specularIntensity = _SpecularIntensity;
                P.causticScale = _CausticScale;
                P.useEdgeMask = _UseEdgeMask;

                P.flowDir = _FlowDir.xy;
                P.flowSpeed = _FlowDir.z;
                P.waveSpeed = _WaveSpeed;
                P.tiling = _Tiling;

                P.ripple0 = _Ripple0;
                P.ripple1 = _Ripple1;
                P.ripple2 = _Ripple2;
                P.ripple3 = _Ripple3;

                return PD_ShadeRealisticWater(
                    P,
                    TEXTURE2D_ARGS(_NormalMap, sampler_NormalMap),
                    TEXTURE2D_ARGS(_CausticsTex, sampler_CausticsTex));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
