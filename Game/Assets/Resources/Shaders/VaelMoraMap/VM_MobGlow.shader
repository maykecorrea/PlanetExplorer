Shader "PlanetDiscover/VaelMora/MobGlow"
{
    // Segundo passe aditivo dos mobs do Mayke: acentos bioluminescentes (mapa de emissão recortado do albedo) que pulsam
    // + aro (fresnel) frio. Pulso e fase vêm do tempo e da posição do objeto — nada por quadro na CPU.
    Properties
    {
        _GlowMap ("Mapa de brilho (cristais/acentos)", 2D) = "black" {}
        _GlowColor ("Cor do brilho (HDR)", Color) = (1, 1, 1, 1)
        _GlowBase ("Brilho base", Range(0, 4)) = 1.0
        _PulseAmp ("Amplitude do pulso", Range(0, 4)) = 0.8
        _PulseSpeed ("Velocidade do pulso (rad/s)", Float) = 2.2
        _RimColor ("Cor do aro (HDR)", Color) = (0.25, 0.9, 0.85, 1)
        _RimPower ("Expoente do aro", Range(0.5, 8)) = 3.0
        _RimPulse ("Aro acompanha o pulso", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "VM_MobGlow"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _GlowMap_ST; half4 _GlowColor; half _GlowBase; half _PulseAmp; float _PulseSpeed;
                half4 _RimColor; half _RimPower; half _RimPulse;
            CBUFFER_END
            TEXTURE2D(_GlowMap); SAMPLER(sampler_GlowMap);
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 nw : TEXCOORD1; float3 vw : TEXCOORD2; float3 pw : TEXCOORD3; };
            V vert(A i)
            {
                V o; float3 pw = TransformObjectToWorld(i.pos.xyz);
                o.pos = TransformWorldToHClip(pw); o.uv = TRANSFORM_TEX(i.uv, _GlowMap);
                o.nw = TransformObjectToWorldNormal(i.n); o.vw = GetWorldSpaceViewDir(pw); o.pw = pw; return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 org = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
                float phase = frac(sin(dot(org.xz, float2(12.9898, 78.233))) * 43758.5453) * 6.2831;
                // pulso com uma onda que sobe pelo corpo (cristais acendem em sequência)
                float wave = sin(_Time.y * _PulseSpeed + phase - (i.pw.y - org.y) * 1.6);
                half pulse = saturate(_GlowBase + _PulseAmp * (0.5 + 0.5 * wave));
                half3 glow = SAMPLE_TEXTURE2D(_GlowMap, sampler_GlowMap, i.uv).rgb * _GlowColor.rgb * (_GlowBase + _PulseAmp * (0.5 + 0.5 * wave));
                half nv = saturate(dot(normalize(i.nw), normalize(i.vw)));
                half rim = pow(1.0h - nv, _RimPower);
                half3 c = glow + _RimColor.rgb * rim * lerp(1.0h, pulse, _RimPulse);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
