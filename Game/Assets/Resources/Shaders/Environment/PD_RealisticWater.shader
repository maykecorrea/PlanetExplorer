Shader "PlanetDiscover/Environment/RealisticWater"
{
    Properties
    {
        _CausticsTex ("Caustics & Ripples Texture", 2D) = "white" {}
        _ShallowColor ("Shallow Water Color", Color) = (0.14, 0.36, 0.42, 0.52)
        _DeepColor ("Deep Water Color", Color) = (0.05, 0.16, 0.22, 0.72)
        _FoamColor ("Wake & Shore Foam Color", Color) = (0.72, 0.92, 0.98, 0.85)
        _FresnelColor ("Sky Fresnel Reflection", Color) = (0.42, 0.74, 0.88, 1.0)
        _FresnelPower ("Fresnel Power", Range(0.8, 6.0)) = 2.8
        _WaveSpeed ("Wave Scroll Speed (XY, ZW)", Vector) = (0.05, 0.035, -0.04, 0.055)
        _Tiling ("Caustics Tiling", Vector) = (0.28, 0.28, 0.0, 0.0)
        _WaveAmp ("Vertex Wave Amplitude", Range(0.0, 0.15)) = 0.025
        _Ripple0 ("Dynamic Ripple 0 (XYZ=WorldPos, W=Age)", Vector) = (0, -999, 0, 10)
        _Ripple1 ("Dynamic Ripple 1 (XYZ=WorldPos, W=Age)", Vector) = (0, -999, 0, 10)
        _Ripple2 ("Dynamic Ripple 2 (XYZ=WorldPos, W=Age)", Vector) = (0, -999, 0, 10)
        _Ripple3 ("Dynamic Ripple 3 (XYZ=WorldPos, W=Age)", Vector) = (0, -999, 0, 10)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "PD_RealisticWater"
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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
                float2 uv : TEXCOORD3;
            };

            TEXTURE2D(_CausticsTex);
            SAMPLER(sampler_CausticsTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _CausticsTex_ST;
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                half4 _FresnelColor;
                half _FresnelPower;
                float4 _WaveSpeed;
                float4 _Tiling;
                float _WaveAmp;
                float4 _Ripple0;
                float4 _Ripple1;
                float4 _Ripple2;
                float4 _Ripple3;
            CBUFFER_END

            half EvaluateRipple(float3 posWS, float4 ripple)
            {
                float age = ripple.w;
                if (age < 0.0 || age > 2.2) return 0.0h;

                float dist = length(posWS.xz - ripple.xz);
                float radius = 0.25 + age * 2.15;
                float band = abs(dist - radius);
                float ring = exp(-band * band * 16.0);
                float secondaryRing = exp(-pow(abs(dist - max(0.05, radius - 0.55)), 2.0) * 20.0) * 0.55;
                float fade = saturate(1.0 - age / 2.2);
                return (half)((ring + secondaryRing) * fade);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float t = _Time.y;
                float wave = sin(posWS.x * 1.35 + t * 1.8) * cos(posWS.z * 1.15 - t * 1.4) * _WaveAmp;
                posWS.y += wave;

                OUT.posWS = posWS;
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y;
                float2 worldUv = IN.posWS.xz * _Tiling.xy;
                float2 uv1 = worldUv + _WaveSpeed.xy * t;
                float2 uv2 = worldUv * 1.35 + _WaveSpeed.zw * t;

                half c1 = SAMPLE_TEXTURE2D(_CausticsTex, sampler_CausticsTex, uv1).r;
                half c2 = SAMPLE_TEXTURE2D(_CausticsTex, sampler_CausticsTex, uv2).r;
                half caustics = saturate((c1 * 0.58h + c2 * 0.58h));

                // Perturbação sutil da normal para reflexo realista
                float3 n = normalize(IN.normalWS + float3((c1 - 0.5) * 0.16, 0.0, (c2 - 0.5) * 0.16));
                float3 v = normalize(IN.viewDirWS);
                half fresnel = pow(saturate(1.0h - abs(dot(n, v))), _FresnelPower);

                // Espuma suave nas margens (UV 0..1 perto da borda)
                float edgeDist = min(min(IN.uv.x, 1.0 - IN.uv.x), min(IN.uv.y, 1.0 - IN.uv.y));
                half shoreMask = saturate((0.09 - edgeDist) * 11.0) * (0.45h + 0.55h * caustics);

                // Ondulações dinâmicas (wake) causadas por personagens atravessando a água
                half wake = 0.0h;
                wake += EvaluateRipple(IN.posWS, _Ripple0);
                wake += EvaluateRipple(IN.posWS, _Ripple1);
                wake += EvaluateRipple(IN.posWS, _Ripple2);
                wake += EvaluateRipple(IN.posWS, _Ripple3);
                wake = saturate(wake);

                half4 waterCol = lerp(_ShallowColor, _DeepColor, saturate(0.35h + fresnel * 0.55h));
                half3 rgb = waterCol.rgb;
                rgb += caustics * half3(0.08h, 0.18h, 0.22h);
                rgb = lerp(rgb, _FresnelColor.rgb, fresnel * 0.42h);
                rgb = lerp(rgb, _FoamColor.rgb, saturate(shoreMask * 0.65h + wake * 0.90h));

                half alpha = saturate(waterCol.a + fresnel * 0.16h + shoreMask * 0.25h + wake * 0.35h);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
