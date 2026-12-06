// fx/colosso-power-aaa — ruído/hash compartilhados dos shaders do Especial do Colosso ("Bolão de Luz").
#ifndef COLOSSO_VFX_COMMON
#define COLOSSO_VFX_COMMON

float _ColossoVfxTime; // global (Shader.SetGlobalFloat) — avança no Tick, também no editor/batch

float CH1(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
float2 CH2(float2 p) { p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3))); return frac(sin(p) * 43758.5453); }
float CH3(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }

float CNoise2(float2 p)
{
    float2 i = floor(p), f = frac(p); float2 u = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(CH1(i), CH1(i + float2(1, 0)), u.x), lerp(CH1(i + float2(0, 1)), CH1(i + float2(1, 1)), u.x), u.y);
}
float CNoise3(float3 x)
{
    float3 i = floor(x), f = frac(x); f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(lerp(CH3(i + float3(0,0,0)), CH3(i + float3(1,0,0)), f.x), lerp(CH3(i + float3(0,1,0)), CH3(i + float3(1,1,0)), f.x), f.y),
                lerp(lerp(CH3(i + float3(0,0,1)), CH3(i + float3(1,0,1)), f.x), lerp(CH3(i + float3(0,1,1)), CH3(i + float3(1,1,1)), f.x), f.y), f.z);
}
float CFbm2(float2 p) { float a = 0.5, s = 0; [unroll] for (int k = 0; k < 4; k++) { s += a * CNoise2(p); p = p * 2.03 + 17.1; a *= 0.5; } return s; }
float CFbm3(float3 p) { float a = 0.5, s = 0; [unroll] for (int k = 0; k < 4; k++) { s += a * CNoise3(p); p = p * 2.07 + 11.3; a *= 0.5; } return s; }
// filamentos "plasma": ruído com crista (1 - |2n-1|)
float CRidge3(float3 p) { float a = 0.5, s = 0; [unroll] for (int k = 0; k < 3; k++) { float n = 1.0 - abs(CNoise3(p) * 2.0 - 1.0); s += a * n * n; p = p * 2.11 + 5.7; a *= 0.55; } return s; }

float CVoronoiEdge(float2 p)
{
    float2 i = floor(p), f = frac(p); float d1 = 8, d2 = 8;
    [unroll] for (int y = -1; y <= 1; y++)
    [unroll] for (int x = -1; x <= 1; x++)
    {
        float2 g = float2(x, y); float2 o = CH2(i + g); float d = length(g + o - f);
        if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
    }
    return d2 - d1;
}

// linha suave por distância (largura em unidades de d)
float CLine(float d, float w) { return saturate(1.0 - abs(d) / max(1e-4, w)); }
float CLuma(float3 c) { return dot(c, float3(0.299, 0.587, 0.114)); }

// Comprime a luminância HDR preservando o matiz: o pico continua magenta/violeta (não vira branco no bloom do URP).
// peak = teto assintótico do canal mais alto. Em Play Mode o bloom soma por cima, então o teto fica baixo (~1.4).
float3 CTonemapHue(float3 c, float peak)
{
    float m = max(c.r, max(c.g, c.b));
    float3 chroma = c / max(m, 1e-4);
    float avg = (chroma.r + chroma.g + chroma.b) * (1.0 / 3.0);
    chroma = saturate(avg + (chroma - avg) * 1.12);          // preserva violeta/azul/âmbar, sem achatar tudo em magenta
    float mapped = peak * (m / (m + peak * 0.90));           // ombro mais cedo, assíntota em `peak`
    return chroma * mapped;
}
#endif
