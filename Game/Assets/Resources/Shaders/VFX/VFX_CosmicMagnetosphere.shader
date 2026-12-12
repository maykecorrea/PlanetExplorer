Shader "PlanetDiscover/VFX/CosmicMagnetosphere"
{
    Properties
    {
        _FluxTex ("Magnetic Dipole Flux Texture", 2D) = "white" {}
        [HDR] _PrimaryColor ("Primary Flux HDR", Color) = (0.28, 1.65, 2.85, 1.0)
        [HDR] _AuroraColor ("Polar Aurora HDR", Color) = (0.85, 2.30, 1.85, 1.0)
        _FlowSpeed ("Magnetic Current Speed", Float) = 0.42
        _TilingU ("Meridian Tiling", Float) = 3.0
        _TilingV ("Dipole Band Tiling", Float) = 2.0
        _FresnelPower ("Shell Fresnel Falloff", Range(1.0, 8.0)) = 2.6
        _AuroraStrength ("Polar Aurora Intensity", Range(0.0, 3.0)) = 1.25
        _Alpha ("Global Field Opacity", Range(0.0, 2.0)) = 0.55
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+22"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "CosmicMagnetosphereForward"
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float3 viewDirWS   : TEXCOORD2;
                float3 posOS       : TEXCOORD3;
                half4  color       : COLOR;
            };

            TEXTURE2D(_FluxTex);
            SAMPLER(sampler_FluxTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _FluxTex_ST;
                half4 _PrimaryColor;
                half4 _AuroraColor;
                float _FlowSpeed;
                float _TilingU;
                float _TilingV;
                float _FresnelPower;
                float _AuroraStrength;
                float _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                OUT.normalWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                OUT.viewDirWS = normalize(GetWorldSpaceViewDir(posWS));
                OUT.posOS = IN.positionOS.xyz;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(IN.viewDirWS);
                // Two-sided Fresnel so both outside viewers and pilots flying INSIDE the magnetosphere see crisp flux bands
                float fresnel = pow(saturate(1.0 - abs(dot(N, V))), _FresnelPower);

                float t = _Time.y * _FlowSpeed;
                float2 uvA = float2(IN.uv.x * _TilingU + t * 0.28, IN.uv.y * _TilingV - t * 0.55);
                float2 uvB = float2(IN.uv.x * _TilingU * 1.45 - t * 0.19, IN.uv.y * _TilingV * 1.25 + t * 0.42);

                half4 fA = SAMPLE_TEXTURE2D(_FluxTex, sampler_FluxTex, uvA);
                half4 fB = SAMPLE_TEXTURE2D(_FluxTex, sampler_FluxTex, uvB);

                // Dipole field lines converge cleanly toward magnetic north & south poles
                float absLat = saturate(abs(normalize(IN.posOS + float3(0.0, 0.0001, 0.0)).y));
                float auroraBand = exp(-pow((absLat - 0.80) / 0.14, 2.0)) * _AuroraStrength;

                // Subtle harmonic pulse along longitude lines
                float meridian = 0.65 + 0.35 * sin(IN.uv.x * 6.2831853 * 8.0 + t * 3.0);

                half3 fluxRgb = (fA.rgb * 0.85h + fB.rgb * 0.55h);
                half fluxLum = max(fluxRgb.r, max(fluxRgb.g, fluxRgb.b));

                half3 col = _PrimaryColor.rgb * (fluxLum * (half)(0.35 + 1.15 * fresnel) * (half)meridian)
                          + _AuroraColor.rgb * (half)(auroraBand * (0.45 + 0.85 * fluxLum));

                col *= (half)_Alpha * IN.color.rgb * IN.color.a;
                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
}
