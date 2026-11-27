Shader "PlanetDiscover/VFX/FractalLightningArc"
{
    Properties
    {
        _MainTex ("Lightning Flipbook / Strip Mask", 2D) = "white" {}
        _NoiseTex ("Electric Erosion Noise", 2D) = "white" {}
        [HDR] _Color ("Outer Electric Aura HDR", Color) = (0.32, 0.68, 2.2, 1.0)
        [HDR] _CoreColor ("Incandescent White Core HDR", Color) = (4.2, 4.5, 5.2, 1.0)
        _CoreWidth ("Hot Core Width", Range(0.05, 0.48)) = 0.22
        _EmissionPower ("Emission Power", Range(0.5, 10.0)) = 3.2
        _FlickerHz ("Flicker Frequency Hz", Range(0.0, 45.0)) = 22.0
        _TravelStart ("Reveal Start (0..1)", Range(0.0, 1.0)) = 0.0
        _TravelEnd ("Reveal End (0..1)", Range(0.0, 1.0)) = 1.0
        _UseFlipbook ("Use Flipbook Atlas (0=Ribbon, 1=Flipbook)", Range(0.0, 1.0)) = 0.0
        _FlipbookCols ("Flipbook Columns", Float) = 4.0
        _FlipbookRows ("Flipbook Rows", Float) = 2.0
        _FlipbookFps ("Flipbook FPS", Float) = 18.0
        _FlipbookSeed ("Flipbook Frame Offset", Float) = 0.0
        _Alpha ("Global Alpha", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+20"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VFX_FractalLightningArc"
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
                half4 _Color;
                half4 _CoreColor;
                half _CoreWidth;
                half _EmissionPower;
                float _FlickerHz;
                half _TravelStart;
                half _TravelEnd;
                half _UseFlipbook;
                float _FlipbookCols;
                float _FlipbookRows;
                float _FlipbookFps;
                float _FlipbookSeed;
                half _Alpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y;
                half flicker = (half)(0.80 + 0.20 * sin(t * _FlickerHz * 6.28318 + IN.uv.x * 16.0));

                if (_UseFlipbook > 0.5h)
                {
                    // Ultra-lightweight AAA Flipbook mode (2-triangle billboard cycling pre-drawn lightning frames!)
                    float cols = max(1.0, floor(_FlipbookCols + 0.5));
                    float rows = max(1.0, floor(_FlipbookRows + 0.5));
                    float total = cols * rows;
                    float frame = floor(fmod(t * _FlipbookFps + _FlipbookSeed, total));
                    float col = fmod(frame, cols);
                    float row = floor(frame / cols);
                    float2 cellUv = float2((IN.uv.x + col) / cols, (IN.uv.y + (rows - 1.0 - row)) / rows);

                    half4 s = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, cellUv);
                    half luma = max(s.r, max(s.g, s.b));
                    half edgeMask = (half)(smoothstep(0.0, 0.06, IN.uv.x) * smoothstep(1.0, 0.94, IN.uv.x) *
                                           smoothstep(0.0, 0.04, IN.uv.y) * smoothstep(1.0, 0.96, IN.uv.y));
                    half core = smoothstep(0.52h, 0.88h, luma);
                    half3 rgb = lerp(_Color.rgb, _CoreColor.rgb, core) * _EmissionPower * flicker * IN.color.rgb;
                    half alpha = saturate(luma * edgeMask * _Color.a * _Alpha * IN.color.a);
                    return half4(rgb, alpha);
                }

                // Lightweight Ribbon mode (10-14 vertex chain arc / perimeter crawler)
                float u = IN.uv.x;
                float vDist = abs(IN.uv.y - 0.5) * 2.0;

                half travelMask = (half)(smoothstep((float)_TravelStart - 0.06, (float)_TravelStart + 0.04, u) *
                                         (1.0 - smoothstep((float)_TravelEnd - 0.04, (float)_TravelEnd + 0.06, u)));

                half noiseVal = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(u * 4.5 - t * 3.8, IN.uv.y * 1.4 + t * 0.9)).r;

                half outerFalloff = pow(saturate(1.0h - (half)vDist), 1.65h);
                half coreMask = (half)smoothstep((float)_CoreWidth + 0.14, (float)_CoreWidth * 0.35, vDist);
                half tipFade = (half)(smoothstep(0.0, 0.06, u) * smoothstep(1.0, 0.94, u));

                half intensity = (outerFalloff * (0.55h + 0.45h * noiseVal) + coreMask * 1.25h) * flicker * travelMask * tipFade;
                half3 rgb = lerp(_Color.rgb, _CoreColor.rgb, coreMask) * _EmissionPower * IN.color.rgb;
                half alpha = saturate(intensity * _Color.a * _Alpha * IN.color.a);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
