// Planet Discover · URP Soft Ground Transition, Sweeping Ground-Mist Blanket & 360 Panoramic Cloud Veil.
// _Mode = 0 : Soft Wood-to-Dirt / Deck-to-Soil organic fBm-feathered transition apron (zero straight seam).
// _Mode = 1 : Sweeping low horizontal ground-mist blanket drifting smoothly over terraces & shorelines.
// _Mode = 2 : 360-degree horizontally seamless backlit horizon cloud ring fading smoothly at top & bottom.
Shader "PlanetDiscover/Environment/SoftGroundTransition"
{
    Properties
    {
        _BaseMap("Base Albedo / Cloud Map", 2D) = "white" {}
        _BaseColor("Base / Cool Tint", Color) = (1,1,1,1)
        _WarmColor("Sunlit / Warm Rim Tint", Color) = (1.1,0.92,0.75,1)
        _Mode("Mode (0=SoilApron, 1=GroundMist, 2=HorizonClouds)", Float) = 0
        _WorldTileScale("World UV Tile Size (m)", Float) = 3.2
        _FeatherNoiseScale("Organic Edge Noise Scale", Float) = 1.65
        _FeatherSharpness("Edge Softness", Range(0.05, 1.0)) = 0.42
        _MistSpeed("Drift Speed", Float) = 0.018
        _Opacity("Opacity", Range(0, 1)) = 0.92
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-45" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Offset -2, -2

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _WarmColor;
                float _Mode;
                float _WorldTileScale;
                float _FeatherNoiseScale;
                float _FeatherSharpness;
                float _MistSpeed;
                half _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                half4  color      : TEXCOORD3;
                half   fogFactor  : TEXCOORD4;
            };

            float pdHash2(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.53);
                return frac(p.x * p.y);
            }

            float pdNoise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = pdHash2(i);
                float b = pdHash2(i + float2(1.0, 0.0));
                float c = pdHash2(i + float2(0.0, 1.0));
                float d = pdHash2(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float pdFbm4(float2 p)
            {
                float v = 0.0;
                float amp = 0.5;
                [unroll]
                for (int k = 0; k < 4; k++)
                {
                    v += amp * pdNoise2(p);
                    p = p * 2.07 + float2(13.7, 29.3);
                    amp *= 0.5;
                }
                return v;
            }

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                VertexPositionInputs pi = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pi.positionCS;
                o.positionWS = pi.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.color = v.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                Light mainLight = GetMainLight();
                float3 viewDir = normalize(i.positionWS - _WorldSpaceCameraPos.xyz);

                if (_Mode < 0.5)
                {
                    // Mode 0: Soft Organic Wood-to-Dirt / Soil-to-Deck Feather Apron
                    // uv.y = 0 (grounded on terrain side) -> uv.y = 1 (feathered irregularly over wooden planks)
                    float invScale = 1.0 / max(0.25, _WorldTileScale);
                    float2 worldUv = i.positionWS.xz * invScale;
                    half3 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, worldUv).rgb * _BaseColor.rgb * i.color.rgb;

                    float nMacro = pdFbm4(i.positionWS.xz * _FeatherNoiseScale);
                    float nMicro = pdNoise2(i.positionWS.xz * (_FeatherNoiseScale * 4.2));
                    float breakup = nMacro * 0.72 + nMicro * 0.28;

                    // Fade softly on terrain edge (uv.y near 0) AND dissolve organically onto timber (uv.y -> 1)
                    float terrainBlendIn = smoothstep(0.0, 0.18, i.uv.y);
                    float threshold = lerp(0.06, 0.94, i.uv.y);
                    float softWidth = max(0.08, _FeatherSharpness);
                    float organicEdge = smoothstep(threshold - softWidth, threshold + softWidth, breakup + (1.0 - i.uv.y) * 0.48);

                    // Soft taper at both strip ends (uv.x near 0 or 1)
                    float endFade = smoothstep(0.0, 0.08, i.uv.x) * smoothstep(1.0, 0.92, i.uv.x);
                    half alpha = saturate(terrainBlendIn * organicEdge * endFade * _Opacity * i.color.a);

                    half3 N = normalize(i.normalWS);
                    half ndl = saturate(dot(N, mainLight.direction) * 0.7 + 0.3);
                    half3 lit = texCol * (mainLight.color * ndl + SampleSH(N) * 0.95h);
                    lit = MixFog(lit, i.fogFactor);
                    return half4(lit, alpha);
                }
                else if (_Mode < 1.5)
                {
                    // Mode 1: Sweeping Low Horizontal Ground-Mist Blanket (Dream Crossroad / Lake Valley optical illusion)
                    float t = _Time.y * _MistSpeed;
                    float2 p1 = i.positionWS.xz * 0.011 + float2(t * 1.15, t * 0.42);
                    float2 p2 = i.positionWS.xz * 0.023 + float2(-t * 0.65, t * 0.92);
                    float wisp = pdFbm4(p1) * 0.62 + pdFbm4(p2) * 0.38;

                    // Radial band envelope: uv.y = 0 (inner playable rim) -> 1 (distant horizon)
                    float radial = smoothstep(0.0, 0.24, i.uv.y) * (1.0 - smoothstep(0.68, 1.0, i.uv.y));
                    float sunAlign = pow(saturate(dot(normalize(viewDir.xz + 1e-5), normalize(mainLight.direction.xz + 1e-5)) * 0.5 + 0.5), 2.5);
                    half3 mistCol = lerp(_BaseColor.rgb, _WarmColor.rgb, (half)sunAlign) * i.color.rgb;
                    mistCol *= (0.90h + 0.22h * (half)wisp);

                    // Soften when viewed straight down so player feet stay sharp
                    float grazing = lerp(0.55, 1.0, saturate(1.0 - abs(viewDir.y)));
                    half alpha = saturate(radial * smoothstep(0.22, 0.88, wisp) * grazing * _Opacity * i.color.a);
                    mistCol = lerp(mistCol, MixFog(mistCol, i.fogFactor), 0.65h);
                    return half4(mistCol, alpha);
                }
                else
                {
                    // Mode 2: 360 Panoramic Backlit Cloud Horizon Veil
                    float2 cloudUv = float2(i.uv.x + _Time.y * _MistSpeed, saturate(i.uv.y));
                    half3 cloudTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, cloudUv).rgb;
                    float sunAlign = pow(saturate(dot(normalize(viewDir.xz + 1e-5), normalize(mainLight.direction.xz + 1e-5)) * 0.5 + 0.5), 2.2);
                    half3 tint = lerp(_BaseColor.rgb, _WarmColor.rgb, (half)(sunAlign * 0.65)) * i.color.rgb;
                    half3 col = cloudTex * tint;

                    float lum = dot(cloudTex, half3(0.299h, 0.587h, 0.114h));
                    float verticalMask = smoothstep(0.0, 0.18, i.uv.y) * (1.0 - smoothstep(0.62, 1.0, i.uv.y));
                    half alpha = saturate(verticalMask * lerp(0.35, 1.0, saturate(lum * 1.15)) * _Opacity * i.color.a);
                    col = lerp(col, MixFog(col, i.fogFactor), 0.42h);
                    return half4(col, alpha);
                }
            }
            ENDHLSL
        }
    }
    Fallback Off
}
