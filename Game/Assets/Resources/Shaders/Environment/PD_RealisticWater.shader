Shader "PlanetDiscover/Environment/RealisticWater"
{
    Properties
    {
        [Header(Textures)]
        _NormalMap ("Water Normal Map", 2D) = "bump" {}
        _CausticsTex ("Caustics & Ripples Texture", 2D) = "white" {}

        [Header(Color Palette — Only These Vary Per Biome or Scene)]
        _ShallowColor ("Shallow Water Color", Color) = (0.12, 0.64, 0.76, 0.56)
        _DeepColor ("Deep Water Color", Color) = (0.02, 0.18, 0.30, 0.84)
        _FoamColor ("Shore, Crest & Wake Foam Color", Color) = (0.84, 0.96, 1.00, 0.92)
        _FresnelColor ("Sky Fresnel Reflection", Color) = (0.48, 0.82, 0.98, 1.00)
        [HDR] _CausticColor ("Submerged Caustics Color", Color) = (0.58, 1.08, 1.22, 1.00)
        [HDR] _ScatterColor ("Wave Crest Subsurface Scatter", Color) = (0.16, 0.78, 0.88, 1.00)

        [Header(Global Standardized Physical Water Dynamics)]
        _DepthAbsorption ("Beer-Lambert Depth Absorption", Range(0.05, 3.0)) = 0.72
        _RefractionStrength ("Snell Refraction Strength", Range(0.0, 0.12)) = 0.042
        _FoamDepth ("Shoreline Foam Depth (m)", Range(0.05, 2.5)) = 0.78
        _NormalStrength ("Micro-Wave Normal Strength", Range(0.0, 2.0)) = 0.85
        _FresnelPower ("Fresnel Power", Range(0.8, 6.0)) = 4.2
        _SpecularIntensity ("Sun Specular Glint Intensity", Range(0.0, 3.0)) = 1.0
        _CausticScale ("Caustics World Scale", Float) = 0.34
        _FlowDir ("Flow Direction (XY) + Speed (Z)", Vector) = (0.45, 0.89, 0.55, 0.0)
        _WaveSpeed ("Wave Scroll Speed (XY, ZW)", Vector) = (0.045, 0.032, -0.036, 0.048)
        _Tiling ("Detail Tiling", Vector) = (0.28, 0.28, 0.0, 0.0)
        _WaveAmp ("Gerstner Wave Amplitude Scale", Range(0.0, 1.0)) = 0.24
        _UseEdgeMask ("Use UV Edge Shore Fallback", Range(0, 1)) = 0.0

        [Header(4-Wave Gerstner Spectrum (DirX, DirZ, Steepness, Wavelength))]
        _Wave0 ("Gerstner Wave 0 (Primary Swell)", Vector) = (0.94, 0.34, 0.14, 11.5)
        _Wave1 ("Gerstner Wave 1 (Cross Swell)", Vector) = (0.42, 0.91, 0.11, 7.4)
        _Wave2 ("Gerstner Wave 2 (Medium Chop)", Vector) = (-0.78, 0.62, 0.09, 4.6)
        _Wave3 ("Gerstner Wave 3 (Short Wind Wave)", Vector) = (0.25, -0.97, 0.07, 2.9)

        [Header(Interactive Actor Ripples (XYZ=WorldPos, W=Age))]
        _Ripple0 ("Dynamic Ripple 0", Vector) = (0, -999, 0, 10)
        _Ripple1 ("Dynamic Ripple 1", Vector) = (0, -999, 0, 10)
        _Ripple2 ("Dynamic Ripple 2", Vector) = (0, -999, 0, 10)
        _Ripple3 ("Dynamic Ripple 3", Vector) = (0, -999, 0, 10)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "PD_RealisticWater"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            #include "PD_RealisticWaterCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 posWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                float4 uvCrestFog : TEXCOORD4; // xy = uv, z = waveCrest, w = fogFactor
            };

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

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 basePosWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 displacedWS;
                float3 gerstnerN;
                float waveCrest;

                // Em poças/piscinas rasas de caverna (_UseEdgeMask > 0.5), amortece a amplitude vertical na margem
                // para que a lâmina d'água permaneça 100% rente à pedra úmida sem recortar o piso!
                float edgeAtten = _UseEdgeMask > 0.5
                    ? saturate((0.92 - length((IN.uv - 0.5) * 2.0)) * 1.8) * 0.28
                    : 1.0;

                PD_EvaluateGerstnerSurface(
                    basePosWS,
                    _Time.y,
                    _WaveAmp * edgeAtten,
                    _Wave0, _Wave1, _Wave2, _Wave3,
                    displacedWS,
                    gerstnerN,
                    waveCrest);

                OUT.posWS = displacedWS;
                OUT.positionHCS = TransformWorldToHClip(displacedWS);
                OUT.normalWS = gerstnerN;
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(displacedWS);
                OUT.screenPos = ComputeScreenPos(OUT.positionHCS);
                float fog = ComputeFogFactor(OUT.positionHCS.z);
                OUT.uvCrestFog = float4(IN.uv.x, IN.uv.y, waveCrest, fog);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                PDWaterShadeParams P;
                P.posWS = IN.posWS;
                P.gerstnerNormalWS = normalize(IN.normalWS);
                P.viewDirWS = IN.viewDirWS;
                P.screenPos = IN.screenPos;
                P.positionCSZ = IN.positionHCS.z;
                P.uv = IN.uvCrestFog.xy;
                P.waveCrest = IN.uvCrestFog.z;
                P.fogFactor = IN.uvCrestFog.w;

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
