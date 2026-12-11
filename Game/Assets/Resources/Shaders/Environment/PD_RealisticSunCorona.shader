Shader "PlanetDiscover/Environment/RealisticSunCorona"
{
    Properties
    {
        _NoiseTex ("Solar Corona Turbulence", 2D) = "white" {}
        [HDR] _InnerColor ("Inner Chromosphere Gold HDR", Color) = (2.85, 1.48, 0.24, 1.0)
        [HDR] _OuterColor ("Outer Solar Corona Fire HDR", Color) = (1.95, 0.42, 0.05, 1.0)
        _Tiling ("Corona Noise Tiling", Float) = 2.2
        _FlowSpeed ("Coronal Streamer Speed", Float) = 0.085
        _EdgeFalloff ("Outer Soft Edge Power", Range(1.5, 7.0)) = 3.6
        _RimPeak ("Limb Glow Concentration", Range(0.5, 4.0)) = 1.65
        _Intensity ("Corona Intensity", Range(0.0, 3.0)) = 1.15
        _Alpha ("Global Alpha", Range(0.0, 1.5)) = 0.85
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+15"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "PD_RealisticSunCorona"
            Blend SrcAlpha One
            Cull Back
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
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 posOS : TEXCOORD0;
                float3 normalOS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 viewDirWS : TEXCOORD3;
            };

            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseTex_ST;
                half4 _InnerColor;
                half4 _OuterColor;
                float _Tiling;
                float _FlowSpeed;
                half _EdgeFalloff;
                half _RimPeak;
                half _Intensity;
                half _Alpha;
            CBUFFER_END

            half SampleTriplanarR(float3 p, float3 w, float2 drift)
            {
                half cx = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p.yz + drift).r;
                half cy = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p.xz + drift * float2(-0.8, 0.9)).r;
                half cz = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, p.xy + drift * float2(0.9, -0.75)).r;
                return cx * (half)w.x + cy * (half)w.y + cz * (half)w.z;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float3 nOS = normalize(IN.normalOS);
                float t = _Time.y;

                // Subtle coronal plasma undulations (zero hard sphere outline)
                float wave = sin(posOS.x * 6.0 + t * 1.4) * cos(posOS.y * 5.5 - t * 1.2) * 0.018;
                posOS += nOS * wave;

                float3 posWS = TransformObjectToWorld(posOS);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.posOS = normalize(IN.positionOS.xyz);
                OUT.normalOS = nOS;
                OUT.normalWS = normalize(TransformObjectToWorldNormal(nOS));
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 nWS = normalize(IN.normalWS);
                float3 vWS = normalize(IN.viewDirWS);
                half ndv = saturate((half)dot(nWS, vWS));

                // Smooth volumetric falloff: strictly 0.0 at silhouette edge (ndv->0), soft fiery halo around limb!
                half outerSoft = pow(max(ndv, 0.0001h), _EdgeFalloff);
                half limbBand = pow(max(1.0h - ndv, 0.0001h), _RimPeak);
                half shellMask = saturate(outerSoft * (0.45h + limbBand * 3.8h));

                float3 nOS = normalize(IN.normalOS);
                float3 triW = pow(abs(nOS), 4.0);
                triW /= max(triW.x + triW.y + triW.z, 0.0001);

                float t = _Time.y;
                float3 p = IN.posOS * _Tiling;
                half n1 = SampleTriplanarR(p, triW, float2(t * _FlowSpeed, -t * _FlowSpeed * 0.65));
                half n2 = SampleTriplanarR(p * 1.75, triW, float2(-t * _FlowSpeed * 0.85, t * _FlowSpeed * 1.15));
                half streamers = saturate(n1 * 0.65h + n2 * 0.55h);

                float pulse = 0.88 + 0.12 * sin(t * 2.1 + (float)n1 * 5.0);
                half3 coronaRgb = lerp(_OuterColor.rgb, _InnerColor.rgb, saturate(ndv * 1.35h + streamers * 0.35h));
                coronaRgb *= (0.65h + 0.85h * streamers) * _Intensity * (half)pulse;

                half alpha = saturate(shellMask * (0.42h + 0.78h * streamers) * _Alpha);
                return half4(coronaRgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
