#ifndef PD_TRANSPORTER_BEAM_INCLUDED
#define PD_TRANSPORTER_BEAM_INCLUDED

// Planet Discover · Teletransporte estilo Star Trek (desmaterialização em energia).
// Requer no CBUFFER UnityPerMaterial do shader que inclui:
//   float4 _PDBeamParams;  // x = dissolve 0..1, y = largura da borda, z = Y mínimo (mundo), w = Y máximo (mundo)
//   half4  _PDBeamColor;   // rgb = cor HDR da borda/cintilação, a = intensidade da cintilação 0..1
// Com x = 0 e a = 0 (padrão) o shader fica idêntico ao original (ramo uniforme, custo ~zero).

float PDBeamHash31(float3 p)
{
    p = frac(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return frac((p.x + p.y) * p.z);
}

float PDBeamValueNoise(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float n000 = PDBeamHash31(i);
    float n100 = PDBeamHash31(i + float3(1, 0, 0));
    float n010 = PDBeamHash31(i + float3(0, 1, 0));
    float n110 = PDBeamHash31(i + float3(1, 1, 0));
    float n001 = PDBeamHash31(i + float3(0, 0, 1));
    float n101 = PDBeamHash31(i + float3(1, 0, 1));
    float n011 = PDBeamHash31(i + float3(0, 1, 1));
    float n111 = PDBeamHash31(i + float3(1, 1, 1));
    float x00 = lerp(n000, n100, f.x);
    float x10 = lerp(n010, n110, f.x);
    float x01 = lerp(n001, n101, f.x);
    float x11 = lerp(n011, n111, f.x);
    return lerp(lerp(x00, x10, f.y), lerp(x01, x11, f.y), f.z);
}

// Campo de dissolução: ruído orgânico em espiral (sem linhas retas) + grão cintilante + leve varredura de cima para baixo.
float PDBeamField(float3 posWS)
{
    float span = max(0.05, _PDBeamParams.w - _PDBeamParams.z);
    float h = saturate((posWS.y - _PDBeamParams.z) / span);
    float t = _Time.y;
    float s, c;
    sincos(posWS.y * 1.7 + t * 0.9, s, c);
    float3 q = float3(posWS.x * c - posWS.z * s, posWS.y, posWS.x * s + posWS.z * c);
    float n = PDBeamValueNoise(q * 5.5 + float3(0.0, -t * 0.8, 0.0)) * 0.65
            + PDBeamValueNoise(q * 11.0 + float3(t * 0.3, -t * 1.6, 0.0)) * 0.35;
    float grain = PDBeamHash31(floor(posWS * 46.0));
    return saturate(n * 0.55 + grain * 0.20 + (1.0 - h) * 0.25);
}

void PDBeamClip(float3 posWS)
{
    if (_PDBeamParams.x > 0.0001)
    {
        clip(PDBeamField(posWS) - _PDBeamParams.x * 1.04);
    }
}

half3 PDBeamEmission(float3 posWS, half3 normalWS, half3 viewDirWS)
{
    float d = _PDBeamParams.x;
    float shimmer = _PDBeamColor.a;
    if (d <= 0.0001 && shimmer <= 0.0001) return half3(0, 0, 0);

    half3 col = _PDBeamColor.rgb;
    float edge = 0.0;
    if (d > 0.0001)
    {
        float f = PDBeamField(posWS);
        edge = 1.0 - saturate((f - d * 1.04) / max(0.01, _PDBeamParams.y));
        edge *= edge;
    }
    float t = _Time.y;
    float tw = PDBeamHash31(floor(posWS * 60.0) + floor(t * 14.0));
    float sparkle = smoothstep(0.90, 0.98, tw) * shimmer;
    half3 gold = half3(1.0, 0.78, 0.38) * max(max(col.r, col.g), col.b);
    half fres = pow(1.0h - saturate(dot(normalWS, viewDirWS)), 2.0h);
    return col * (edge * 5.0 + fres * shimmer * 0.9 + shimmer * 0.12)
         + lerp(col, gold, step(0.975, tw)) * sparkle * 3.0;
}

#endif
