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
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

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
            CBUFFER_END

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
                half facetK = lerp(1.0h, lerp(0.45h, 1.25h, fv), _FacetVariation);

                // degradê de altura relativo ao pivô (pé fundo, pontas acesas)
                float hRange = max(0.2, _HeightRange * max(0.2, input.pivot.w));
                half h = (half)saturate((P.y - input.pivot.y) / hRange);
                half tip = pow(h, 1.6h);

                // pulso: mesma fórmula do KharDunEnvLight.CrystalPulse01
                float phase = fmod(abs(input.pivot.x * 12.9898 + input.pivot.z * 78.233), 97.0);
                half pulse = (half)(0.5 + 0.5 * sin(_Time.y * _PulseSpeed + phase));
                half pulseK = 1.0h - _PulseAmount + _PulseAmount * pulse;

                half NdotV = saturate(dot(N, V));
                half fres = pow(1.0h - NdotV, _RimPower);

                SurfaceData sd = (SurfaceData)0;
                sd.albedo = lerp(_DeepColor.rgb, _BaseColor.rgb, h) * facetK;
                sd.metallic = 0.0h;
                sd.specular = half3(0, 0, 0);
                sd.smoothness = _Smoothness;
                sd.normalTS = half3(0, 0, 1);
                sd.occlusion = 1.0h;
                half3 core = _CoreColor.rgb * (0.18h + tip * _TipBoost) * facetK;
                // "luz por dentro": faces vistas de frente mostram o núcleo, as de lado mostram o rim
                core *= lerp(0.55h, 1.0h, NdotV);
                sd.emission = (core * _EmissionStrength + _RimColor.rgb * fres * _RimStrength * (0.35h + 0.65h * h)) * pulseK;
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
                color.rgb = MixFog(color.rgb, id.fogCoord);
                color.a = 1.0h;
                return color;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/SHADOWCASTER"
        UsePass "Universal Render Pipeline/Lit/DEPTHONLY"
        UsePass "Universal Render Pipeline/Lit/DEPTHNORMALS"
    }
    FallBack "Universal Render Pipeline/Lit"
}
