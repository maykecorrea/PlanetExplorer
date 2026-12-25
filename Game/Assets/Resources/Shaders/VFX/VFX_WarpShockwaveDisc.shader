Shader "PlanetDiscover/VFX/WarpShockwaveDisc"
{
    Properties
    {
        [HDR] _PrimaryColor ("Primary Ring HDR", Color) = (0.32, 2.30, 4.20, 1.0)
        [HDR] _SecondaryColor ("Outer Chromatic Ring HDR", Color) = (1.60, 0.45, 3.30, 1.0)
        [HDR] _GoldColor ("Core Mach Spark HDR", Color) = (3.40, 2.40, 0.85, 1.0)
        _RingRadius ("Ring Radius (0..1)", Range(0.1, 0.9)) = 0.68
        _RingWidth ("Ring Sharpness Width", Range(0.015, 0.25)) = 0.055
        _Alpha ("Alpha (0..1)", Range(0.0, 1.5)) = 1.0
        _SpokeIntensity ("Radial Cherenkov Spokes", Range(0.0, 2.0)) = 0.85
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+38"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VFX_WarpShockwaveDisc"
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

            CBUFFER_START(UnityPerMaterial)
                half4 _PrimaryColor;
                half4 _SecondaryColor;
                half4 _GoldColor;
                float _RingRadius;
                float _RingWidth;
                half _Alpha;
                half _SpokeIntensity;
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
                float2 c = (IN.uv - 0.5) * 2.0;
                float r = length(c);
                if (r > 1.0) discard;

                float ang = atan2(c.y, c.x);
                float t = _Time.y;
                float edgeFade = 1.0 - smoothstep(0.84, 1.0, r);

                // Chromatic triple-split Mach ring (gold inner core -> electric cyan -> violet outer)
                float drMain = r - _RingRadius;
                float drIn = r - (_RingRadius - _RingWidth * 0.65);
                float drOut = r - (_RingRadius + _RingWidth * 0.90);

                float w2 = max(0.0004, _RingWidth * _RingWidth);
                half ringGold = (half)exp(-(drIn * drIn) / (w2 * 0.55));
                half ringCyan = (half)exp(-(drMain * drMain) / w2);
                half ringViolet = (half)exp(-(drOut * drOut) / (w2 * 1.45));

                // Sharp radial Cherenkov lightning arcs pulsing around the shockwave ring
                float arcA = sin(ang * 14.0 + t * 9.0) * 0.5 + 0.5;
                float arcB = sin(ang * 23.0 - t * 13.0 + r * 6.0) * 0.5 + 0.5;
                half spokes = (pow(max((half)arcA, 0.0001h), 7.0h) * 0.7h + pow(max((half)arcB, 0.0001h), 11.0h) * 0.55h)
                            * (half)exp(-(drMain * drMain) / (w2 * 8.0)) * _SpokeIntensity;

                half3 rgb = _GoldColor.rgb * ringGold * 1.15h
                          + _PrimaryColor.rgb * (ringCyan * 1.35h + spokes * 0.95h)
                          + _SecondaryColor.rgb * (ringViolet * 0.95h + spokes * 0.45h);

                half energy = saturate(ringGold * 0.85h + ringCyan * 0.95h + ringViolet * 0.70h + spokes * 0.65h);
                half alpha = saturate(energy * (half)edgeFade * _Alpha * IN.color.a);
                return half4(rgb * IN.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
