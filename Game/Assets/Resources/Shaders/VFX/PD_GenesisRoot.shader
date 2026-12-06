// Raiz da Gênese (feat/boss-genese): tubo de spline com casca/fibra procedural (dourada ↔ branca pela cor de vértice R),
// relevo por bump de derivada, veias ESMERALDA emissivas que correm da base para a ponta e pulsam no telegraph,
// crescimento/recuo por recorte ao longo do comprimento (_Grow, uv.y = 0 base → 1 ponta) com frente incandescente.
// Iluminação URP completa (UniversalFragmentPBR: luz principal + sombras + luzes pontuais Forward+/cluster + SH).
// _Grow/_Pulse são por instância (MaterialPropertyBlock + GPU instancing); o resto é material compartilhado.
// Atributos: uv0 = (volta 0..1, comprimento 0..1), uv1 = (comprimento em m, semente), cor.r = ouro, cor.g = força da veia.
Shader "PlanetDiscover/VFX/GenesisRoot"
{
    Properties
    {
        _GoldColor ("Ouro", Color) = (0.86, 0.6, 0.2, 1)
        _WhiteColor ("Branco-osso", Color) = (0.86, 0.85, 0.76, 1)
        _BarkDark ("Fenda da casca", Color) = (0.16, 0.11, 0.07, 1)
        _VeinColor ("Veia (HDR)", Color) = (0.18, 2.4, 0.75, 1)
        _VeinGlow ("Veia base", Range(0, 4)) = 1.5
        _VeinWidth ("Largura da veia", Range(0.01, 0.4)) = 0.12
        _BarkScale ("Escala da casca", Float) = 2.2
        _Bump ("Relevo", Range(0, 3)) = 1.1
        _BaseEmission ("Emissão base (HDR)", Color) = (0, 0, 0, 1)
        _GrowEdge ("Frente de crescimento (HDR)", Color) = (0.25, 1.5, 0.6, 1)
        _Grow ("Crescimento (instância)", Range(0, 1)) = 1
        _Pulse ("Pulso telegraph (instância)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _GoldColor;
            half4 _WhiteColor;
            half4 _BarkDark;
            half4 _VeinColor;
            half _VeinGlow;
            half _VeinWidth;
            float _BarkScale;
            half _Bump;
            half4 _BaseEmission;
            half4 _GrowEdge;
        CBUFFER_END
        UNITY_INSTANCING_BUFFER_START(GenesisRootProps)
            UNITY_DEFINE_INSTANCED_PROP(float, _Grow)
            UNITY_DEFINE_INSTANCED_PROP(float, _Pulse)
        UNITY_INSTANCING_BUFFER_END(GenesisRootProps)

        float GRHash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
        float GRNoise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            float2 u = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(GRHash(i), GRHash(i + float2(1, 0)), u.x), lerp(GRHash(i + float2(0, 1)), GRHash(i + float2(1, 1)), u.x), u.y);
        }
        float GRFbm(float2 p) { return GRNoise(p) * 0.55 + GRNoise(p * 2.07 + 13.1) * 0.3 + GRNoise(p * 4.3 + 7.7) * 0.15; }
        float GrowOf() { return UNITY_ACCESS_INSTANCED_PROP(GenesisRootProps, _Grow); }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex RootVert
            #pragma fragment RootFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float4 uv : TEXCOORD2;
                half4 color : TEXCOORD3;
                half fogFactor : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings RootVert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs vp = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = vp.positionCS;
                o.positionWS = vp.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = float4(input.uv0, input.uv1);
                o.color = input.color;
                o.fogFactor = ComputeFogFactor(vp.positionCS.z);
                return o;
            }

            half4 RootFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float grow = GrowOf();
                float pulseT = UNITY_ACCESS_INSTANCED_PROP(GenesisRootProps, _Pulse);
                float along = input.uv.y;
                clip(grow - along + 0.0001);

                float lenM = max(0.2, input.uv.z);
                float seed = input.uv.w;
                float2 bp = float2(input.uv.x * 6.0, along * lenM * _BarkScale) + seed * 17.0;
                float n = GRFbm(bp);
                float n2 = GRFbm(bp * 0.45 + 3.1);
                // fibras retorcidas ao longo da raiz
                float fib = 0.5 + 0.5 * sin(input.uv.x * 6.2831 * 7.0 + n * 5.0 + along * lenM * 1.3);
                float h = saturate(fib * 0.55 + n * 0.6);

                float3 P = input.positionWS;
                half3 N = normalize(input.normalWS);
                // bump por derivada de tela (Mikkelsen) — casca com sulcos sem textura
                float3 dpdx = ddx(P), dpdy = ddy(P);
                float3 r1 = cross(dpdy, N), r2 = cross(N, dpdx);
                float det = dot(dpdx, r1);
                float3 grad = sign(det) * (ddx(h) * r1 + ddy(h) * r2);
                N = normalize(abs(det) * N - grad * _Bump);

                half goldK = saturate(input.color.r);
                half3 baseCol = lerp(_WhiteColor.rgb, _GoldColor.rgb, goldK);
                baseCol *= lerp(0.72h, 1.12h, (half)n2);
                half3 albedo = lerp(_BarkDark.rgb * lerp(1.0h, 2.2h, goldK), baseCol, (half)smoothstep(0.18, 0.62, h));

                // veias: 3 filetes sinuosos que correm nos sulcos; pulso viaja da base à ponta
                float vu = frac(input.uv.x * 3.0 + n2 * 0.55 + seed);
                float vein = 1.0 - smoothstep(_VeinWidth * 0.35, _VeinWidth, abs(vu - 0.5) * 2.0 * 0.5);
                // veias em trechos (somem e reaparecem nos sulcos) — não uma listra contínua
                vein *= smoothstep(0.32, 0.55, GRNoise(float2(along * lenM * 1.3, seed * 31.0 + floor(input.uv.x * 3.0) * 7.0)));
                vein *= (half)smoothstep(0.7, 0.25, h);
                float travel = 0.55 + 0.45 * sin(along * lenM * 2.4 - _Time.y * (3.0 + 5.0 * pulseT));
                half veinK = (half)(vein * input.color.g * (_VeinGlow * travel + pulseT * (2.2 + 1.6 * travel)));

                // frente de crescimento: ponta acesa enquanto cresce/recua
                float front = (grow < 0.999) ? smoothstep(grow - 0.07, grow, along) : 0.0;

                SurfaceData sd = (SurfaceData)0;
                sd.albedo = albedo * (1.0h - 0.65h * saturate(veinK));
                sd.metallic = goldK * 0.55h * (half)smoothstep(0.3, 0.7, h);
                sd.specular = half3(0, 0, 0);
                sd.smoothness = lerp(0.28h, 0.62h, goldK) * (half)(0.6 + 0.4 * h);
                sd.normalTS = half3(0, 0, 1);
                sd.occlusion = (half)lerp(0.55, 1.0, h);
                // leitura em caverna escura: borda (fresnel) quente na casca + leve auto-luz da cor da raiz
                half3 Vd = GetWorldSpaceNormalizeViewDir(P);
                half rim = pow(1.0h - saturate(dot(normalize(input.normalWS), Vd)), 3.0h);
                half3 rimCol = baseCol * (0.35h + 0.65h * goldK) * rim * 0.55h + baseCol * 0.045h;
                // brilho de sulco fraco e contínuo: a raiz lê à distância da câmera tática sem perder a casca espinhosa
                half groove = (half)smoothstep(0.45, 0.1, h) * (half)input.color.g;
                sd.emission = _VeinColor.rgb * (veinK + groove * (0.18h + 0.5h * (half)pulseT)) + _BaseEmission.rgb * (half)(0.65 + 0.35 * h) + _GrowEdge.rgb * (half)front + rimCol * (half)(1.0 - saturate(veinK));
                sd.alpha = 1.0h;

                InputData id = (InputData)0;
                id.positionWS = P;
                id.positionCS = input.positionCS;
                id.normalWS = N;
                id.viewDirectionWS = GetWorldSpaceNormalizeViewDir(P);
            #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                id.shadowCoord = TransformWorldToShadowCoord(P);
            #else
                id.shadowCoord = float4(0, 0, 0, 0);
            #endif
                id.fogCoord = InitializeInputDataFog(float4(P, 1.0), input.fogFactor);
                id.bakedGI = SampleSH(N);
                id.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                id.shadowMask = half4(1, 1, 1, 1);
                half4 c = UniversalFragmentPBR(id, sd);
                c.rgb = MixFog(c.rgb, id.fogCoord);
                c.a = 1.0h;
                return c;
            }
            ENDHLSL
        }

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
            #pragma vertex ShVert
            #pragma fragment ShFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv0 : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float along : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V ShVert(A i)
            {
                V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                float3 p = TransformObjectToWorld(i.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(i.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - p);
            #else
                float3 l = _LightDirection;
            #endif
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, l)));
                o.along = i.uv0.y;
                return o;
            }
            half4 ShFrag(V i) : SV_Target { UNITY_SETUP_INSTANCE_ID(i); clip(GrowOf() - i.along + 0.0001); return 0; }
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
            #pragma vertex DVert
            #pragma fragment DFrag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; float2 uv0 : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float along : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V DVert(A i) { V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.along = i.uv0.y; return o; }
            half DFrag(V i) : SV_Target { UNITY_SETUP_INSTANCE_ID(i); clip(GrowOf() - i.along + 0.0001); return i.positionCS.z; }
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
            #pragma vertex NVert
            #pragma fragment NFrag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv0 : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; float along : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V NVert(A i) { V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.n = TransformObjectToWorldNormal(i.normalOS); o.along = i.uv0.y; return o; }
            half4 NFrag(V i) : SV_Target { UNITY_SETUP_INSTANCE_ID(i); clip(GrowOf() - i.along + 0.0001); return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
