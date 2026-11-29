// Planet Discover · LUZ AAA · Cristal facetado (Khar-Dûn: cristais do Valerius / entrada da caverna / B / C).
// Antes: URP/Lit com emissão chapada no corpo inteiro + glow grande = "borrão" sem forma.
// Agora: corpo escuro e espelhado (reflete sol/luzes) + brilho interno que sobe da base para a ponta,
// facetas com brilho diferente (normal de face via derivadas), borda Fresnel fria e pulso lento (±8%, mesma fase da
// luz KharDunEnvLight). Só a borda/ponta passam do limiar do bloom -> o cristal brilha sem perder a silhueta.
// Sem textura nova: usa o albedo/normal do próprio prop (ou branco/flat).
Shader "PlanetDiscover/KharDun/Crystal"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Cor do corpo (escura)", Color) = (0.05,0.20,0.26,1)
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _BumpScale("Força do normal", Range(0,2)) = 0.6
        _Smoothness("Smoothness", Range(0,1)) = 0.88
        _Metallic("Metallic", Range(0,1)) = 0.0
        _Facet("Facetado (normal de face)", Range(0,1)) = 0.7
        [HDR] _CoreColor("Brilho interno", Color) = (0.20,0.78,1.0,1)
        _CoreIntensity("Intensidade do brilho interno", Range(0,4)) = 1.2
        _CoreBase("Brilho na base (0-1 da ponta)", Range(0,1)) = 0.22
        _ObjHeightRange("Altura do mesh (Y min, Y max) objeto", Vector) = (0,1,0,0)
        [HDR] _RimColor("Borda Fresnel", Color) = (0.36,0.90,1.0,1)
        _RimIntensity("Intensidade da borda", Range(0,4)) = 1.6
        _RimPower("Expoente da borda", Range(0.5,8)) = 3.0
        _FacetVariation("Variação entre facetas", Range(0,1)) = 0.45
        _PulseAmp("Pulso (amplitude)", Range(0,0.5)) = 0.08
        _PulseSpeed("Pulso (velocidade)", Range(0,6)) = 1.25
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex CrystalVert
            #pragma fragment CrystalFrag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);    SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                half _Smoothness;
                half _Metallic;
                half _Facet;
                half4 _CoreColor;
                half _CoreIntensity;
                half _CoreBase;
                float4 _ObjHeightRange;
                half4 _RimColor;
                half _RimIntensity;
                half _RimPower;
                half _FacetVariation;
                half _PulseAmp;
                half _PulseSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3  normalWS   : TEXCOORD2;
                half4  tangentWS  : TEXCOORD3;
                float2 heightSeed : TEXCOORD4; // x = altura 0-1 no mesh, y = semente da fase do pulso
                half   fogFactor  : TEXCOORD5;
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord : TEXCOORD6;
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float PDC_Hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            Varyings CrystalVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = vertexInput.positionCS;
                output.positionWS = vertexInput.positionWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = normalInput.normalWS;
                real tangentSign = input.tangentOS.w * GetOddNegativeScale();
                output.tangentWS = half4(normalInput.tangentWS.xyz, tangentSign);
                float hSpan = max(1e-4, _ObjHeightRange.y - _ObjHeightRange.x);
                output.heightSeed.x = saturate((input.positionOS.y - _ObjHeightRange.x) / hSpan);
                // Mesma semente do C# (KharDunLightingProfile.SeedFromPosition) pela origem do objeto.
                float3 originWS = TransformObjectToWorld(float3(0, 0, 0));
                output.heightSeed.y = fmod(abs(originWS.x * 12.9898 + originWS.z * 78.233), 97.0);
                output.fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                output.shadowCoord = GetShadowCoord(vertexInput);
            #endif
                return output;
            }

            half4 CrystalFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half lum = dot(baseTex.rgb, half3(0.299h, 0.587h, 0.114h));

                // Normal de face (facetas duras) misturada com a normal suave do mesh.
                float3 dpx = ddx(input.positionWS);
                float3 dpy = ddy(input.positionWS);
                float3 faceN = normalize(cross(dpy, dpx));
                faceN *= (dot(faceN, (float3)input.normalWS) < 0.0) ? -1.0 : 1.0;
                half3 smoothN = normalize(input.normalWS);
                half3 geomN = normalize(lerp(smoothN, (half3)faceN, _Facet));

                float tangentSignF = input.tangentWS.w;
                float3 bitangentWS = tangentSignF * cross(geomN, input.tangentWS.xyz);
                half3x3 tangentToWorld = half3x3(input.tangentWS.xyz, bitangentWS, geomN);
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, input.uv), _BumpScale);
                half3 N = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, tangentToWorld));
                half3 V = GetWorldSpaceNormalizeViewDir(input.positionWS);

                // Brilho interno: base apagada -> ponta acesa; cada faceta com um tom (lê a forma).
                half h = (half)input.heightSeed.x;
                half core = lerp(_CoreBase, 1.0h, h * h);
                half facetVar = 1.0h + _FacetVariation * ((half)PDC_Hash13(floor(faceN * 9.0 + 0.5)) - 0.5h) * 2.0h;
                half pulse = 1.0h + _PulseAmp * (half)sin(_Time.y * _PulseSpeed + input.heightSeed.y);
                half NdotV = saturate(dot(N, V));
                half fres = pow(1.0h - NdotV, _RimPower);
                // Olhando de frente vê-se "dentro" do cristal (mais núcleo); de lado, a borda.
                half3 emission = _CoreColor.rgb * (_CoreIntensity * core * facetVar * lerp(0.55h, 1.0h, NdotV) * (0.75h + 0.25h * lum));
                emission += _RimColor.rgb * (_RimIntensity * fres * (0.35h + 0.65h * h));
                emission *= pulse;

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = saturate(_BaseColor.rgb * lerp(0.7h, 1.15h, lum));
                surfaceData.metallic = _Metallic;
                surfaceData.smoothness = _Smoothness;
                surfaceData.normalTS = normalTS;
                surfaceData.emission = emission;
                surfaceData.occlusion = 1.0h;
                surfaceData.alpha = 1.0h;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.tangentToWorld = tangentToWorld;
                inputData.normalWS = N;
                inputData.viewDirectionWS = V;
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                inputData.shadowCoord = input.shadowCoord;
            #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
            #else
                inputData.shadowCoord = float4(0, 0, 0, 0);
            #endif
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                inputData.vertexLighting = half3(0.0h, 0.0h, 0.0h);
                inputData.bakedGI = SampleSH(N);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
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
