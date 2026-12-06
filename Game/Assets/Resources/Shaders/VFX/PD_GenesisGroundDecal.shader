// Decal PROJETADO da Gênese (feat/boss-genese): caixa unitária (cubo -0.5..0.5) desenhada pelas faces de trás; cada
// pixel reconstrói a posição do mundo pela profundidade da cena (_CameraDepthTexture), entra no espaço da caixa e
// recebe o mesmo padrão do GenesisGroundFx (rachadura / poça / telegraph). Assim o efeito cola em QUALQUER relevo
// (lajotas hexagonais em alturas diferentes, rampas), sem flutuar nem cortar. Superfícies verticais e personagens em
// pé quase não recebem (filtro pela normal reconstruída). Requer textura de profundidade (PC_RPAsset liga).
//  _Shape 0 = faixa (x atravessado, z ao longo, origem em z = -0.5)  1 = leque (origem no centro, raio = 0.5, _HalfAngle)
//  _Shape 2 = disco (raio = 0.5).
Shader "PlanetDiscover/VFX/GenesisGroundDecal"
{
    Properties
    {
        _Mode ("Modo", Float) = 0
        _Shape ("Forma", Float) = 0
        _HalfAngle ("Meio ângulo (graus)", Float) = 32
        _Color ("Brilho (HDR)", Color) = (0.2, 2.2, 0.9, 1)
        _Color2 ("Brilho 2 (HDR)", Color) = (1.8, 1.2, 0.35, 1)
        _Dark ("Escurecimento", Range(0, 1)) = 0.55
        _CrackScale ("Escala das fissuras", Float) = 0.9
        _Dbg ("Debug uv", Float) = 0
        _Fade ("Fade (instância)", Range(0, 1)) = 1
        _Progress ("Progresso (instância)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-30" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DVert
            #pragma fragment DFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            float _Shape;
            float _HalfAngle;
            #include "GenesisGroundCommon.hlsl"

            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };

            V DVert(A i)
            {
                V o = (V)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                return o;
            }

            half4 DFrag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float fade = UNITY_ACCESS_INSTANCED_PROP(GenesisGroundProps, _Fade);
                float prog = UNITY_ACCESS_INSTANCED_PROP(GenesisGroundProps, _Progress);
                if (fade <= 0.001) discard;
                float2 suv = i.positionCS.xy / _ScaledScreenParams.xy;
            #if UNITY_REVERSED_Z
                float depth = SampleSceneDepth(suv);
            #else
                float depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, SampleSceneDepth(suv));
            #endif
                float3 wpos = ComputeWorldSpacePosition(suv, depth, UNITY_MATRIX_I_VP);
                float3 lp = TransformWorldToObject(wpos);
                if (any(abs(lp) > 0.5)) discard;

                // só superfícies "de chão" (normal reconstruída para cima), suavizado; some perto do topo/fundo da caixa
                float3 nrm = normalize(cross(ddy(wpos), ddx(wpos)));
                float upK = smoothstep(0.55, 0.8, abs(nrm.y));
                float hK = 1.0 - smoothstep(0.32, 0.5, abs(lp.y));

                float u, v;
                if (_Shape < 0.5) { u = lp.x + 0.5; v = lp.z + 0.5; }
                else
                {
                    float2 p = lp.xz * 2.0;              // raio 1 = borda
                    float r = length(p);
                    float ang = degrees(atan2(p.x, p.y));
                    if (_Shape < 1.5)
                    {
                        if (r > 1.0 || abs(ang) > _HalfAngle) discard;
                        u = ang / max(1.0, _HalfAngle) * 0.5 + 0.5;
                    }
                    else
                    {
                        if (r > 1.0) discard;
                        u = ang / 360.0 + 0.5;
                    }
                    v = r;
                }
                if (_Dbg > 2.5 && _Dbg < 3.5) return half4(fade, prog, _Mode * 0.5, 1) * 0.5;
                if (_Dbg > 1.5 && _Dbg < 2.5) { half4 dc = GenesisGroundPattern(u, v, wpos.xz, fade, prog); return half4(dc.a, saturate(dc.g), 0, 1) * 0.5; }
                if (_Dbg > 0.5 && _Dbg < 1.5) return half4(saturate(u), saturate(v), saturate(lp.y + 0.5), 1) * 0.5;
                half4 c = GenesisGroundPattern(u, v, wpos.xz, fade, prog);
                return c * (half)(upK * hK);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
