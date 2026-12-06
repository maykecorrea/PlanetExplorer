// fx/colosso-power-aaa — núcleo de energia do "Bolão de Luz" do Colosso (substitui a esfera branca chapada).
// Camadas: casca fresnel HDR, plasma girando (filamentos em crista, rotação diferencial por latitude), núcleo quente
// dependente da vista, veios ciano, refração da cena por trás (_CameraOpaqueTexture) e pulso de carga/hold.
// _Layer 0 = núcleo (esfera interna)  1 = halo de calor (esfera externa: só distorção + aura fresnel suave).
// Arte do Flow opcional: _SwirlTex (preto = vazio), mapeada em coordenadas esféricas e rolando em 2 camadas.
Shader "PlanetDiscover/VFX/ColossoEnergyOrb"
{
    Properties
    {
        _Layer ("Camada (0 núcleo, 1 halo de calor)", Float) = 0
        [HDR] _ColorDeep ("Violeta profundo", Color) = (0.22, 0.015, 0.55, 1)
        [HDR] _ColorA ("Magenta", Color) = (1.9, 0.12, 1.5, 1)
        [HDR] _ColorCyan ("Veios ciano", Color) = (0.15, 1.1, 1.9, 1)
        [HDR] _ColorHot ("Núcleo quente", Color) = (2.1, 0.22, 1.85, 1)
        _SwirlTex ("Plasma (Flow, preto = vazio)", 2D) = "black" {}
        _UseSwirlTex ("Usar arte do plasma", Float) = 0
        _Charge ("Carga 0..1", Range(0, 1)) = 0
        _Hold ("Hold 0..1", Range(0, 1)) = 0
        _Distort ("Refração", Range(0, 0.12)) = 0.045
        _Alpha ("Alpha", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ColossoOrb"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "ColossoVfxCommon.hlsl"

            TEXTURE2D(_SwirlTex); SAMPLER(sampler_SwirlTex);
            CBUFFER_START(UnityPerMaterial)
                float _Layer;
                half4 _ColorDeep; half4 _ColorA; half4 _ColorCyan; half4 _ColorHot;
                float _UseSwirlTex; float _Charge; float _Hold; float _Distort; float _Alpha;
                float4 _SwirlTex_ST;
            CBUFFER_END

            struct Attr { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Vary { float4 positionCS : SV_POSITION; float3 nWS : TEXCOORD0; float3 vWS : TEXCOORD1; float4 sp : TEXCOORD2; float3 dOS : TEXCOORD3; };

            Vary vert(Attr i)
            {
                Vary o;
                float3 w = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(w);
                o.nWS = TransformObjectToWorldNormal(i.normalOS);
                o.vWS = GetWorldSpaceNormalizeViewDir(w);
                o.sp = ComputeScreenPos(o.positionCS);
                o.dOS = normalize(i.positionOS.xyz);
                return o;
            }

            float3 RotY(float3 d, float a) { float s = sin(a), c = cos(a); return float3(c * d.x + s * d.z, d.y, -s * d.x + c * d.z); }

            half4 frag(Vary i) : SV_Target
            {
                float t = _ColossoVfxTime;
                float3 n = normalize(i.nWS), v = normalize(i.vWS);
                float ndv = saturate(dot(n, v));
                float fres = pow(1.0 - ndv, 2.4);
                float charge = saturate(_Charge), hold = saturate(_Hold);
                float2 suv = i.sp.xy / max(1e-4, i.sp.w);

                if (_Layer > 0.5)
                {
                    // halo de calor: distorção forte no meio do anel, some no centro e na silhueta
                    float ring = saturate(fres * 3.0) * (1.0 - smoothstep(0.55, 1.0, fres));
                    float3 d = i.dOS * 3.5 + float3(0, -t * 1.6, t * 0.7);
                    float2 nn = float2(CNoise3(d), CNoise3(d + 13.7)) - 0.5;
                    float k = _Distort * (0.5 + 0.8 * charge + 0.8 * hold);
                    half3 scene = SampleSceneColor(saturate(suv + nn * k * ring * 2.0 + n.xy * k * ring * 0.5));
                    half3 aura = (half3)_ColorA.rgb * pow(saturate(1.0 - ndv), 3.0) * (0.015 + 0.03 * charge + 0.08 * hold) * (0.7 + 0.6 * CNoise3(d * 0.7));
                    float a = saturate(ring * 0.9) * _Alpha;
                    return half4(scene * a + aura * _Alpha, a);
                }

                // plasma girando (rotação diferencial: equador mais rápido) + filamentos em crista
                float3 d0 = i.dOS;
                float spin = t * (0.9 + 1.6 * charge + 3.0 * hold);
                float3 d1 = RotY(d0, spin * (1.2 - 0.6 * abs(d0.y)));
                float3 d2 = RotY(d0, -spin * 0.7 + 1.3);
                float fil, fil2;
                if (_UseSwirlTex > 0.5)
                {
                    float2 uv1 = float2(atan2(d1.z, d1.x) / 6.2831853 + 0.5, asin(clamp(d1.y, -1, 1)) / 3.14159 + 0.5);
                    float2 uv2 = float2(atan2(d2.z, d2.x) / 6.2831853 + 0.5, asin(clamp(d2.y, -1, 1)) / 3.14159 + 0.5) * 1.3;
                    fil = CLuma(SAMPLE_TEXTURE2D_LOD(_SwirlTex, sampler_SwirlTex, uv1, 0).rgb);
                    fil2 = CLuma(SAMPLE_TEXTURE2D_LOD(_SwirlTex, sampler_SwirlTex, uv2 + t * 0.03, 0).rgb);
                }
                else
                {
                    float3 warp = float3(CNoise3(d1 * 2.0 + t * 0.4), CNoise3(d1 * 2.0 + 7.1), CNoise3(d1 * 2.0 - t * 0.3)) - 0.5;
                    fil = CRidge3(d1 * 2.6 + warp * 1.4 + float3(0, t * 0.35, 0));
                    fil2 = CRidge3(d2 * 4.2 - warp * 0.8);
                }
                float plasma = saturate(fil * 1.15 - 0.08);
                float veins = pow(saturate(fil2 * 1.3), 5.0);
                float core = pow(ndv, 4.0);
                float pulse = 0.5 + 0.5 * sin(t * (7.0 + 18.0 * charge));

                // contraste: fundo violeta escuro, filamentos magenta, veios ciano, núcleo quente pequeno, borda fina
                half3 col = (half3)_ColorDeep.rgb * (0.18 + 0.55 * plasma);
                col += (half3)_ColorA.rgb * pow(plasma, 3.0) * (0.55 + 0.6 * charge);
                col += (half3)_ColorCyan.rgb * veins * (0.25 + 0.45 * charge);
                col += (half3)_ColorHot.rgb * core * (0.08 + 0.18 * charge + 0.08 * pulse * charge);
                col += (half3)_ColorA.rgb * fres * (0.7 + 0.6 * pulse * charge);
                // hold: intensifica o magenta/violeta, SEM virar branco
                half3 holdCol = (half3)_ColorA.rgb * (0.55 + 0.75 * plasma) + (half3)_ColorCyan.rgb * veins * 0.35;
                col = lerp(col, holdCol, hold * 0.45);

                // refração da cena atrás do núcleo (aparece entre os filamentos)
                float2 off = (n.xy * 0.6 + float2(fil - 0.5, fil2 - 0.5)) * _Distort;
                half3 behind = SampleSceneColor(saturate(suv + off)) * (half3)_ColorA.rgb * 0.18;
                float density = saturate(0.55 + plasma * 0.45 + fres + core * 0.5 + hold);
                col = col + behind * (1.0 - density);
                col = (half3)CTonemapHue((float3)col, 1.40);
                return half4(col * _Alpha, density * _Alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
