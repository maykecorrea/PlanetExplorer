// Cristal facetado de Khar-Dûn (passe de fontes de luz, 29/11).
// - Normal de faceta (ddx/ddy da posição) misturada com a da malha: cada face lê com um tom próprio (nada de "borrão chapado").
// - Emissão interna com degradê de altura (pé escuro, pontas acesas) e variação por faceta.
// - Fresnel/rim frio nas arestas + especular forte (brilho de gema) da luz principal e das luzes pontuais (Forward+).
// - Pulso lento: mesma fórmula do KharDunEnvLight.CrystalPulse01 (a luz pontual e o cristal respiram juntos).
Shader "PlanetDiscover/KharDun/CrystalFaceted"
{
    Properties
    {
        _BaseColor ("Cor do corpo", Color) = (0.05, 0.16, 0.30, 1)
        _DeepColor ("Cor funda (pé)", Color) = (0.02, 0.05, 0.12, 1)
        _CoreColor ("Emissão interna (HDR)", Color) = (0.25, 0.85, 1.6, 1)
        _RimColor ("Rim/fresnel (HDR)", Color) = (0.55, 1.3, 2.2, 1)
        _EmissionStrength ("Força da emissão", Range(0, 4)) = 1
        _RimPower ("Potência do rim", Range(0.5, 8)) = 3
        _RimStrength ("Força do rim", Range(0, 4)) = 1
        _Facet ("Faceta (0 = normal da malha, 1 = faceta)", Range(0, 1)) = 0.85
        _FacetVariation ("Variação por faceta", Range(0, 1)) = 0.55
        _HeightRange ("Altura do degradê (m)", Float) = 1.6
        _TipBoost ("Pontas mais acesas", Range(0, 3)) = 1.4
        _Smoothness ("Lisura", Range(0, 1)) = 0.9
        _PulseAmount ("Pulso (0..1)", Range(0, 1)) = 0.22
        _PulseSpeed ("Velocidade do pulso", Float) = 1.1
        _BaseMap ("Textura Cristal (Triplanar)", 2D) = "white" {}
        _TexScale ("Escala da Textura", Float) = 0.65
        _TexBlend ("Força da Textura", Range(0, 1)) = 0.78
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _DeepColor;
            half4 _CoreColor;
            half4 _RimColor;
            half _EmissionStrength;
            half _RimPower;
            half _RimStrength;
            half _Facet;
            half _FacetVariation;
            float _HeightRange;
            half _TipBoost;
            half _Smoothness;
            half _PulseAmount;
            float _PulseSpeed;
            float _TexScale;
            half _TexBlend;
        CBUFFER_END
        // DS-228: caverna B (global ligado so la). Cristais de nucleo lilas (639) recebem as cores do cristal azul 389,
        // com emissao reduzida para nao lavar. Fora da caverna B fica 0 e nada muda.
        float _DS228CaveBCrystalBlue;
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex CrystalVert
            #pragma fragment CrystalFrag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // texturas e UnityPerMaterial: no HLSLINCLUDE do SubShader (iguais em todos os passes)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half   fogFactor  : TEXCOORD2;
                float4 pivot      : TEXCOORD3; // xyz = pivô do objeto no mundo, w = escala Y
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings CrystalVert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs vp = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs vn = GetVertexNormalInputs(input.normalOS);
                o.positionCS = vp.positionCS;
                o.positionWS = vp.positionWS;
                o.normalWS = vn.normalWS;
                o.fogFactor = ComputeFogFactor(vp.positionCS.z);
                float4x4 m = GetObjectToWorldMatrix();
                o.pivot = float4(m._m03, m._m13, m._m23, length(float3(m._m01, m._m11, m._m21)));
                return o;
            }

            float Hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            half3 SampleCrystalTriplanar(float3 posWS, half3 nWS, float scale)
            {
                half3 w = pow(abs(nWS), 4.0h);
                w /= max(0.001h, w.x + w.y + w.z);
                half3 sx = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, posWS.zy * scale).rgb;
                half3 sy = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, posWS.xz * scale).rgb;
                half3 sz = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, posWS.xy * scale).rgb;
                return sx * w.x + sy * w.y + sz * w.z;
            }

            half4 CrystalFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 P = input.positionWS;
                half3 V = GetWorldSpaceNormalizeViewDir(P);

                // normal de faceta (plana por triângulo), sempre virada para a câmera
                float3 ng = normalize(cross(ddy(P), ddx(P)));
                if (dot(ng, V) < 0) ng = -ng;
                half3 nm = normalize(input.normalWS);
                half3 N = normalize(lerp(nm, (half3)ng, _Facet));

                // variação por faceta: hash da normal plana quantizada (estável no tempo)
                half fv = (half)Hash13(round(ng * 5.0) + 7.0);
                half facetK = lerp(1.0h, lerp(0.55h, 1.32h, fv), _FacetVariation);

                // textura triplanar de gema + veios cristalinos internos
                float tScale = max(0.1, _TexScale);
                half3 texCol = SampleCrystalTriplanar(P, N, tScale);
                half texLum = dot(texCol, half3(0.299h, 0.587h, 0.114h));
                // veios prismáticos sutis para reforçar clivagem mesmo quando _BaseMap está padrão
                float veinWave = abs(sin((P.x * 5.2 + P.y * 7.8 - P.z * 4.6)) * cos((P.y * 6.4 + P.z * 5.7)));
                half veinGlow = (half)smoothstep(0.62, 0.96, veinWave);
                half detailFactor = lerp(1.0h, lerp(0.58h, 1.38h, texLum), _TexBlend);

                // degradê de altura relativo ao pivô (pé fundo, pontas acesas)
                float hRange = max(0.2, _HeightRange * max(0.2, input.pivot.w));
                half h = (half)saturate((P.y - input.pivot.y) / hRange);
                half tip = pow(h, 1.35h);

                // pulso: mesma fórmula do KharDunEnvLight.CrystalPulse01
                float phase = fmod(abs(input.pivot.x * 12.9898 + input.pivot.z * 78.233), 97.0);
                half pulse = (half)(0.5 + 0.5 * sin(_Time.y * _PulseSpeed + phase));
                half pulseK = 1.0h - _PulseAmount + _PulseAmount * pulse;

                half NdotV = saturate(dot(N, V));
                half fres = pow(1.0h - NdotV, _RimPower);

                SurfaceData sd = (SurfaceData)0;
                half dsCrysBlue = (_DS228CaveBCrystalBlue > 0.5 && _CoreColor.r > _CoreColor.g) ? 1.0h : 0.0h;
                half3 crBase = lerp(_BaseColor.rgb, half3(0.05h, 0.113h, 0.13h), dsCrysBlue);
                half3 crDeep = lerp(_DeepColor.rgb, half3(0.0125h, 0.03h, 0.052h), dsCrysBlue);
                half3 crCore = lerp(_CoreColor.rgb, half3(0.616h, 1.2656h, 1.4h), dsCrysBlue);
                half3 crRim = lerp(_RimColor.rgb, half3(0.984h, 1.4944h, 1.6h), dsCrysBlue);
                half crEmis = lerp(_EmissionStrength, _EmissionStrength * 0.45h, dsCrysBlue);
                half3 bodyGrad = lerp(crDeep, crBase * 1.45h, h);
                sd.albedo = lerp(bodyGrad, bodyGrad * texCol * 1.65h + texCol * 0.18h, _TexBlend) * facetK;
                sd.metallic = 0.08h;
                sd.specular = half3(0, 0, 0);
                sd.smoothness = max(_Smoothness, 0.88h);
                sd.normalTS = half3(0, 0, 1);
                sd.occlusion = 1.0h;

                half3 core = crCore * (0.22h + tip * _TipBoost + veinGlow * 0.48h) * facetK * detailFactor;
                // "luz por dentro": faces vistas de frente mostram o núcleo, as de lado mostram o rim
                core *= lerp(0.62h, 1.0h, NdotV);
                half3 rim = crRim * fres * _RimStrength * (0.35h + 0.85h * h) * (0.75h + 0.45h * texLum);
                sd.emission = (core * max(crEmis, lerp(1.05h, 0.3h, dsCrysBlue)) + rim * lerp(1.0h, 0.35h, dsCrysBlue)) * pulseK;
                sd.alpha = 1.0h;

                InputData id = (InputData)0;
                id.positionWS = P;
                id.positionCS = input.positionCS;
                id.normalWS = N;
                id.viewDirectionWS = V;
            #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                id.shadowCoord = TransformWorldToShadowCoord(P);
            #else
                id.shadowCoord = float4(0, 0, 0, 0);
            #endif
                id.fogCoord = InitializeInputDataFog(float4(P, 1.0), input.fogFactor);
                id.vertexLighting = half3(0, 0, 0);
                id.bakedGI = SampleSH(N);
                id.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                id.shadowMask = half4(1, 1, 1, 1);

                half4 color = UniversalFragmentPBR(id, sd);
                // DS-228: caverna B, cristal lilas: a luz difusa/ambiente lavava o corpo; escurece a luz e deixa a emissao dominar.
                if (dsCrysBlue > 0.5h)
                {
                    half3 lit = max(color.rgb - sd.emission, 0.0h) * 0.12h;
                    half eL = dot(sd.emission, half3(0.299h, 0.587h, 0.114h));
                    half3 eDeep = half3(0.10h, 0.20h, 1.0h) * eL * 0.85h;
                    color.rgb = lit + eDeep;
                }
                color.rgb = MixFog(color.rgb, id.fogCoord);
                color.a = 1.0h;
                return color;
            }
            ENDHLSL
        }

        // Passes próprios com o MESMO UnityPerMaterial do ForwardLit. Antes eram UsePass do URP/Lit, cujo CBUFFER tem
        // outro layout: shader incompatível com o SRP Batcher e o 1º desenho lia constantes erradas (mesmo bug do chão roxo).
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex PDShadowVert
            #pragma fragment PDDepthFragEmpty
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct PDShadowAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct PDShadowVaryings { float4 positionCS : SV_POSITION; };

            PDShadowVaryings PDShadowVert(PDShadowAttributes input)
            {
                PDShadowVaryings o = (PDShadowVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS)));
                return o;
            }
            half4 PDDepthFragEmpty(PDShadowVaryings input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex PDDepthVert
            #pragma fragment PDDepthFrag
            #pragma multi_compile_instancing

            struct PDDepthAttributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct PDDepthVaryings { float4 positionCS : SV_POSITION; };

            PDDepthVaryings PDDepthVert(PDDepthAttributes input)
            {
                PDDepthVaryings o = (PDDepthVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }
            half PDDepthFrag(PDDepthVaryings input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex PDDepthNormalsVert
            #pragma fragment PDDepthNormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_fragment _ _WRITE_RENDERING_LAYERS
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            struct PDDNAttributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct PDDNVaryings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            PDDNVaryings PDDepthNormalsVert(PDDNAttributes input)
            {
                PDDNVaryings o = (PDDNVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            void PDDepthNormalsFrag(PDDNVaryings input, out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
            #if defined(_GBUFFER_NORMALS_OCT)
                float3 n = normalize(input.normalWS);
                float2 oct = PackNormalOctQuadEncode(n);
                float2 remapped = saturate(oct * 0.5 + 0.5);
                outNormalWS = half4(PackFloat2To888(remapped), 0.0);
            #else
                outNormalWS = half4(NormalizeNormalPerPixel(input.normalWS), 0.0);
            #endif
            #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
            #endif
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
