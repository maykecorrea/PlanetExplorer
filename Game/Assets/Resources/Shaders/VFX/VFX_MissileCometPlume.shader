Shader "PlanetDiscover/VFX/MissileCometPlume"
{
    Properties
    {
        _MainTex ("4:1 Comet Flame Texture", 2D) = "white" {}
        _NoiseTex ("Turbulence Flow Noise", 2D) = "white" {}
        [HDR] _CoreTint ("Cyan Mach Core HDR", Color) = (0.75, 2.40, 3.20, 1.0)
        [HDR] _FireTint ("Comet Amber Fire HDR", Color) = (2.60, 1.45, 0.45, 1.0)
        _ScrollSpeed ("Flame Flow Speed", Float) = 3.8
        _FlickerAmp ("Acoustic Flicker", Range(0.0, 0.35)) = 0.14
        _Intensity ("Plume Intensity HDR", Range(0.2, 4.0)) = 1.65
        _Alpha ("Global Alpha", Range(0.0, 1.5)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+24"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VFX_MissileCometPlume"
            Blend SrcAlpha One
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
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _NoiseTex_ST;
                half4 _CoreTint;
                half4 _FireTint;
                float _ScrollSpeed;
                float _FlickerAmp;
                half _Intensity;
                half _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posOS = IN.positionOS.xyz;
                float u = saturate(IN.uv.x); // 0 = nozzle throat, 1 = tail tip
                float t = _Time.y;

                // Subtle organic flame flutter growing toward the comet tail tip
                float flutter = (sin(t * 44.0 - u * 15.0) * 0.08 + sin(t * 73.0 - u * 23.0) * 0.045) * u;
                posOS.y *= (1.0 + flutter);
                posOS.x *= (1.0 + flutter);
                // Slight axial thrust breath
                float lenPulse = 1.0 + sin(t * 58.0) * _FlickerAmp * 0.45;
                posOS.z *= lenPulse;

                OUT.positionHCS = TransformObjectToHClip(posOS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float u = saturate(IN.uv.x); // 0 = nozzle mouth -> 1 = dissipating comet tail
                float v = IN.uv.y;
                float t = _Time.y;

                // Scrolling turbulent flow distortion
                float2 nUv1 = float2(u * 1.85 - t * _ScrollSpeed, v * 1.6 + t * 0.25);
                float2 nUv2 = float2(u * 3.10 - t * _ScrollSpeed * 1.45, v * 2.2 - t * 0.35);
                half n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUv1).r;
                half n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, nUv2).r;
                half turb = saturate(n1 * 0.62h + n2 * 0.58h);

                float2 flameUv = float2(
                    saturate(u + ((float)n1 - 0.5) * 0.075 * u),
                    saturate(v + ((float)n2 - 0.5) * 0.12 * (0.35 + u * 0.65)));
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, flameUv);

                // Supersonic cyan Mach diamonds near the nozzle (u < 0.34)
                float machWave = sin(u * 26.0 - t * 32.0) * 0.5 + 0.5;
                half machMask = pow(max(saturate((half)machWave), 0.0001h), 3.2h)
                              * (1.0h - (half)smoothstep(0.05, 0.38, u))
                              * (1.0h - (half)smoothstep(0.08, 0.42, abs(v - 0.5)));

                // Soft perimeter fade so crossed planes never show rectangular edges
                half edgeV = (half)(1.0 - smoothstep(0.32, 0.50, abs(v - 0.5)));
                half edgeU = (half)(smoothstep(0.0, 0.04, u) * (1.0 - smoothstep(0.84, 1.0, u)));

                float flicker = 1.0 + sin(t * 62.0) * _FlickerAmp + sin(t * 97.0) * (_FlickerAmp * 0.5);
                half fireBlend = (half)smoothstep(0.14, 0.42, u);
                half3 tint = lerp(_CoreTint.rgb, _FireTint.rgb, fireBlend);

                half3 rgb = tex.rgb * lerp(half3(1.0h, 1.0h, 1.0h), tint, 0.42h) * (0.78h + 0.55h * turb);
                rgb += _CoreTint.rgb * machMask * 0.85h;
                rgb *= _Intensity * (half)flicker;

                half alpha = saturate((tex.a * (0.78h + 0.42h * turb) + machMask * 0.45h) * edgeV * edgeU * _Alpha * IN.color.a);
                return half4(rgb * IN.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
