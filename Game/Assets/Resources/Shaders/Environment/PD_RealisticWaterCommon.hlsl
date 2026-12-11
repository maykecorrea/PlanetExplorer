#ifndef PD_REALISTIC_WATER_COMMON_INCLUDED
#define PD_REALISTIC_WATER_COMMON_INCLUDED

// =================================================================================================
// Planet Discover — Unified Open-Source Physical Water Library (URP 17 / Unity 6 / WebGL2 / PC)
//
// Open-source physical oceanography & rendering references implemented natively in HLSL:
//   1. 4-Wave Trochoidal Gerstner Waves + analytical Tangent/Binormal/Normal + deep-water dispersion
//      (Mark Finch / Jerry Tessendorf — GPU Gems Ch. 1; Unity BoatAttack MIT Water reference)
//   2. Beer-Lambert Exponential Depth Absorption + Snell Screen-Space Refraction with foreground
//      occlusion rejection & soft shoreline depth feathering (Catlike Coding / URP Water standards)
//   3. Schlick Fresnel (F0 = 0.02, water IOR = 1.333) + URP GlossyEnvironmentReflection +
//      Dual-Lobe GGX/Blinn Sun Specular + Backlit Wave-Crest Subsurface Scattering (SSS)
//   4. 3-Layer Domain-Warped Ridged Caustics + Dual-Scale Animated Micro-Ripples (RNM normal blend)
//   5. Dynamic Shoreline Lapping Foam + Gerstner Crest Whitecaps + Real-Time Actor Wake Ripples
//
// Standardization Rule: ALL water bodies in the game share this exact physical simulation;
// biomes and dimensions vary ONLY the 6 color palette parameters!
// =================================================================================================

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

#define PD_WATER_GRAVITY 9.81
#define PD_WATER_TWO_PI 6.28318530718
// Note: _CameraDepthTexture_TexelSize and _CameraOpaqueTexture_TexelSize are declared by
// URP's DeclareDepthTexture.hlsl and DeclareOpaqueTexture.hlsl above.

// -------------------------------------------------------------------------------------------------
// 1. Procedural Value Noise, FBM & Domain-Warped Ridged Caustics (cell-free, tile-seamless)
// -------------------------------------------------------------------------------------------------
float PD_WaterHash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float PD_WaterVNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = PD_WaterHash21(i);
    float b = PD_WaterHash21(i + float2(1.0, 0.0));
    float c = PD_WaterHash21(i + float2(0.0, 1.0));
    float d = PD_WaterHash21(i + float2(1.0, 1.0));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

float PD_WaterNoise2(float2 p)
{
    return PD_WaterVNoise(p) * 0.65 + PD_WaterVNoise(p * 2.13 + float2(5.1, 2.7)) * 0.35;
}

float PD_WaterFbm(float2 p)
{
    float sum = 0.0;
    float amp = 0.5;
    [unroll]
    for (int k = 0; k < 4; k++)
    {
        sum += amp * PD_WaterVNoise(p);
        p = p * 2.03 + float2(11.7, 6.3);
        amp *= 0.5;
    }
    return sum;
}

float2x2 PD_WaterRot2(float a)
{
    float c = cos(a);
    float s = sin(a);
    return float2x2(c, -s, s, c);
}

// 3-layer domain-warped ridged caustics — produces organic intersecting light webs with zero grid repetition.
float PD_EvaluateRidgedCaustics(float2 p, float t)
{
    float2 warp = float2(
        PD_WaterNoise2(p * 0.37 + float2(t * 0.06, -t * 0.04)),
        PD_WaterNoise2(p * 0.37 - float2(4.7, 2.9) - float2(t * 0.05, t * 0.03))
    ) * 2.15;
    float2 q = p + warp;

    float r1 = 1.0 - abs(2.0 * PD_WaterNoise2(mul(PD_WaterRot2(0.53), q) * 1.00 + float2(t * 0.22, -t * 0.14)) - 1.0);
    float r2 = 1.0 - abs(2.0 * PD_WaterNoise2(mul(PD_WaterRot2(2.17), q) * 1.31 + float2(-t * 0.18, t * 0.20) + 9.2) - 1.0);
    float r3 = 1.0 - abs(2.0 * PD_WaterNoise2(mul(PD_WaterRot2(4.02), q) * 0.63 + float2(t * 0.09, t * 0.12) + 3.3) - 1.0);

    return saturate(pow(saturate(r1 * r2), 4.6) * 1.95 + pow(saturate(r3), 8.0) * 0.45);
}

// -------------------------------------------------------------------------------------------------
// 2. 4-Wave Trochoidal Gerstner Waves (Vertex Displacement + Analytical Tangent/Binormal/Normal)
//    wave = (dirX, dirZ, steepness, wavelength)
// -------------------------------------------------------------------------------------------------
float3 PD_EvaluateGerstnerWave(
    float4 wave,
    float3 worldPos,
    float t,
    float ampScale,
    inout float3 tangent,
    inout float3 binormal,
    inout float crestAccum)
{
    float wavelength = max(wave.w, 0.5);
    float steepness = clamp(wave.z, 0.0, 0.35);
    float k = PD_WATER_TWO_PI / wavelength;
    float c = sqrt(PD_WATER_GRAVITY / k);

    float2 d = wave.xy;
    float dLen = length(d);
    d = dLen > 1e-4 ? (d / dLen) : float2(1.0, 0.0);

    float phase = k * (dot(d, worldPos.xz) - c * t);
    float s = sin(phase);
    float cs = cos(phase);

    float rawAmp = steepness / k;
    float a = rawAmp * ampScale;
    float effSteep = steepness * saturate(ampScale * 1.85);

    tangent += float3(
        -d.x * d.x * (effSteep * s),
        d.x * (effSteep * cs),
        -d.x * d.y * (effSteep * s)
    );
    binormal += float3(
        -d.x * d.y * (effSteep * s),
        d.y * (effSteep * cs),
        -d.y * d.y * (effSteep * s)
    );

    crestAccum += saturate(s * 0.5 + 0.5) * steepness;

    return float3(
        d.x * (a * cs),
        a * s,
        d.y * (a * cs)
    );
}

void PD_EvaluateGerstnerSurface(
    float3 baseWorldPos,
    float t,
    float ampScale,
    float4 wave0,
    float4 wave1,
    float4 wave2,
    float4 wave3,
    out float3 displacedWorldPos,
    out float3 outNormalWS,
    out float outCrest)
{
    float3 tangent = float3(1.0, 0.0, 0.0);
    float3 binormal = float3(0.0, 0.0, 1.0);
    float crestAccum = 0.0;

    float3 disp = float3(0.0, 0.0, 0.0);
    disp += PD_EvaluateGerstnerWave(wave0, baseWorldPos, t, ampScale, tangent, binormal, crestAccum);
    disp += PD_EvaluateGerstnerWave(wave1, baseWorldPos, t, ampScale, tangent, binormal, crestAccum);
    disp += PD_EvaluateGerstnerWave(wave2, baseWorldPos, t, ampScale, tangent, binormal, crestAccum);
    disp += PD_EvaluateGerstnerWave(wave3, baseWorldPos, t, ampScale, tangent, binormal, crestAccum);

    displacedWorldPos = baseWorldPos + disp;
    outNormalWS = normalize(cross(binormal, tangent));
    if (outNormalWS.y < 0.0) outNormalWS = -outNormalWS;

    float steepSum = max(0.05, wave0.z + wave1.z + wave2.z + wave3.z);
    outCrest = saturate(crestAccum / steepSum);
}

// -------------------------------------------------------------------------------------------------
// 3. Procedural Multi-Scale Capillary Micro-Ripples + RNM Normal Blending
// -------------------------------------------------------------------------------------------------
float PD_WaterMicroHeight(float2 p, float t, float2 flow)
{
    float2 fl = flow * t;
    float h1 = PD_WaterFbm(p * 0.24 + fl * 0.22);
    float h2 = PD_WaterFbm(mul(PD_WaterRot2(0.85), p) * 0.58 - fl * 0.34 + float2(3.7, 8.1));
    float h3 = PD_WaterNoise2(mul(PD_WaterRot2(-1.15), p) * 1.45 + fl * 0.55 + float2(1.9, 4.4));
    return h1 * 0.52 + h2 * 0.33 + h3 * 0.15;
}

float3 PD_ComputeMicroWaveNormal(float2 posXZ, float t, float2 flow, float strength, out float outMicroH)
{
    const float eps = 0.22;
    float h0 = PD_WaterMicroHeight(posXZ, t, flow);
    float hx = PD_WaterMicroHeight(posXZ + float2(eps, 0.0), t, flow);
    float hz = PD_WaterMicroHeight(posXZ + float2(0.0, eps), t, flow);
    outMicroH = h0;
    float dx = (h0 - hx) * (strength * 3.4);
    float dz = (h0 - hz) * (strength * 3.4);
    return normalize(float3(dx, 1.0, dz));
}

// Whiteout / Reoriented world-up normal blend for combining Gerstner + normal map + capillary ripples.
float3 PD_BlendWorldUpNormals(float3 nA, float3 nB)
{
    return normalize(float3(nA.x + nB.x, max(0.15, nA.y * nB.y), nA.z + nB.z));
}

// -------------------------------------------------------------------------------------------------
// 4. Interactive Actor Wake & Ripple Ring Field (_Ripple0.._Ripple3: XYZ = WorldPos, W = Age)
//    Returns float3(normalGradX, normalGradZ, foamIntensity)
// -------------------------------------------------------------------------------------------------
float3 PD_EvaluateInteractiveRipple(float3 posWS, float4 ripple)
{
    float age = ripple.w;
    if (age < 0.0 || age > 2.4) return float3(0.0, 0.0, 0.0);

    float2 delta = posWS.xz - ripple.xz;
    float dist = length(delta);
    float2 radialDir = dist > 1e-4 ? (delta / dist) : float2(0.0, 0.0);

    float radius1 = 0.24 + age * 2.20;
    float radius2 = max(0.08, radius1 - 0.58);
    float radius3 = max(0.04, radius1 - 1.05);

    float band1 = dist - radius1;
    float band2 = dist - radius2;
    float band3 = dist - radius3;

    float ring1 = exp(-band1 * band1 * 15.0);
    float ring2 = exp(-band2 * band2 * 19.0) * 0.58;
    float ring3 = exp(-band3 * band3 * 24.0) * 0.28;

    float fade = saturate(1.0 - age / 2.4);
    fade *= fade * (3.0 - 2.0 * fade);

    // Radial slope derivative tilts the water normal across the expanding crest for realistic reflections!
    float slope = (-band1 * ring1 * 1.45 - band2 * ring2 * 1.10) * fade;
    float foam = (ring1 + ring2 * 0.85 + ring3 * 0.50) * fade;

    return float3(radialDir.x * slope, radialDir.y * slope, foam);
}

// -------------------------------------------------------------------------------------------------
// 5. Unified Physical Water Fragment Shading Core
//    Identical optical dynamics across the entire game; only palette colors vary per world/biome!
// -------------------------------------------------------------------------------------------------
struct PDWaterShadeParams
{
    float3 posWS;
    float3 gerstnerNormalWS;
    float3 viewDirWS;
    float4 screenPos;
    float positionCSZ;
    float2 uv;
    float waveCrest;
    float fogFactor;

    half4 shallowColor;
    half4 deepColor;
    half4 foamColor;
    half4 fresnelColor;
    half4 causticColor;
    half4 scatterColor;

    float depthAbsorption;
    float refractionStrength;
    float foamDepth;
    float normalStrength;
    float fresnelPower;
    float specularIntensity;
    float causticScale;
    float useEdgeMask;

    float2 flowDir;
    float flowSpeed;
    float4 waveSpeed;
    float4 tiling;

    float4 ripple0;
    float4 ripple1;
    float4 ripple2;
    float4 ripple3;
};

half4 PD_ShadeRealisticWater(
    PDWaterShadeParams P,
    TEXTURE2D_PARAM(normalMap, samplerNormalMap),
    TEXTURE2D_PARAM(causticsTex, samplerCausticsTex))
{
    float t = _Time.y;
    float2 pXZ = P.posWS.xz;
    float2 flowVec = P.flowDir * P.flowSpeed;

    // A) Dual-layer scrolling PBR Normal Map (world-space seamless) + Procedural Capillary Micro-Waves
    float2 nUv1 = pXZ * (P.tiling.xy * 0.42) + P.waveSpeed.xy * t + flowVec * (t * 0.08);
    float2 nUv2 = mul(PD_WaterRot2(0.92), pXZ) * (P.tiling.xy * 0.68) + P.waveSpeed.zw * t - flowVec * (t * 0.05);

    float3 mapN1 = UnpackNormalScale(SAMPLE_TEXTURE2D(normalMap, samplerNormalMap, nUv1), P.normalStrength * 0.65);
    float3 mapN2 = UnpackNormalScale(SAMPLE_TEXTURE2D(normalMap, samplerNormalMap, nUv2), P.normalStrength * 0.48);
    // Tangent-space normal map on horizontal surface: (x, z, y) -> world-up (x, y, z)
    float3 mapWorldN = normalize(float3(mapN1.x + mapN2.x, max(0.35, mapN1.z * mapN2.z), mapN1.y + mapN2.y));

    float microH = 0.5;
    float3 procMicroN = PD_ComputeMicroWaveNormal(pXZ, t, flowVec, P.normalStrength, microH);

    // Combine analytical 3D Gerstner normal + PBR normal map + procedural capillary ripples
    float3 worldNormal = PD_BlendWorldUpNormals(P.gerstnerNormalWS, PD_BlendWorldUpNormals(mapWorldN, procMicroN));

    // B) Real-Time Interactive Actor Wake Ripples (both normal perturbation AND bubbly wake foam)
    float3 wakeAccum = float3(0.0, 0.0, 0.0);
    wakeAccum += PD_EvaluateInteractiveRipple(P.posWS, P.ripple0);
    wakeAccum += PD_EvaluateInteractiveRipple(P.posWS, P.ripple1);
    wakeAccum += PD_EvaluateInteractiveRipple(P.posWS, P.ripple2);
    wakeAccum += PD_EvaluateInteractiveRipple(P.posWS, P.ripple3);

    worldNormal = normalize(worldNormal + float3(wakeAccum.x * 0.55, 0.0, wakeAccum.y * 0.55));
    float wakeFoam = saturate(wakeAccum.z);

    float3 viewDir = normalize(P.viewDirWS);
    float NdotV = saturate(dot(worldNormal, viewDir));

    // C) Optical Water Depth + Snell's Law Screen-Space Refraction (with automatic safe fallback)
    bool hasDepthTex = _CameraDepthTexture_TexelSize.z > 8.0;
    bool hasOpaqueTex = _CameraOpaqueTexture_TexelSize.z > 8.0;

    float2 screenUV = P.screenPos.xy / max(P.screenPos.w, 1e-5);
    float surfEyeZ = LinearEyeDepth(P.positionCSZ, _ZBufferParams);

    float waterDepth = 1.1;
    float refractedDepth = 1.1;
    float edgeFeather = 1.0;
    half3 refractedScene = half3(0.0h, 0.0h, 0.0h);

    if (hasDepthTex)
    {
        float rawSceneDepth = SampleSceneDepth(screenUV);
        float sceneEyeZ = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
        waterDepth = max(0.0, sceneEyeZ - surfEyeZ);

        // Snell refraction offset scaled smoothly by depth so shallow edges never tear or ghost.
        float2 refractOffset = worldNormal.xz * (P.refractionStrength * saturate(waterDepth * 0.90));
        float2 refractUV = clamp(screenUV + refractOffset, 0.001, 0.999);
        float refractSceneZ = LinearEyeDepth(SampleSceneDepth(refractUV), _ZBufferParams);

        // Foreground occlusion rejection: objects IN FRONT of water (piers, legs, bridges) never bleed!
        if (refractSceneZ < surfEyeZ)
        {
            refractUV = screenUV;
            refractSceneZ = sceneEyeZ;
        }
        refractedDepth = max(0.0, refractSceneZ - surfEyeZ);
        edgeFeather = saturate(waterDepth / 0.14);

        if (hasOpaqueTex)
        {
            refractedScene = SampleSceneColor(refractUV);
        }
    }
    else
    {
        // Graceful analytical depth fallback when scene depth texture is disabled
        float edgeDist = min(min(P.uv.x, 1.0 - P.uv.x), min(P.uv.y, 1.0 - P.uv.y));
        float radialEdge = P.useEdgeMask > 0.5 ? saturate(edgeDist * 6.5) : 1.0;
        waterDepth = lerp(0.18, 1.65, radialEdge);
        refractedDepth = waterDepth;
        edgeFeather = P.useEdgeMask > 0.5 ? saturate(edgeDist * 14.0) : 1.0;
    }

    // D) Beer-Lambert Exponential Depth Absorption
    float transmittance = exp(-refractedDepth * P.depthAbsorption);
    half3 bodyColor = lerp(P.deepColor.rgb, P.shallowColor.rgb, saturate(transmittance * 1.18));

    // E) Submerged 3-Layer Domain-Warped Ridged Caustics (+ subtle texture detail)
    float2 causticPos = pXZ * P.causticScale + flowVec * (t * 0.16) + worldNormal.xz * 0.72;
    float cProc = PD_EvaluateRidgedCaustics(causticPos, t * 0.92) * 0.78
                + PD_EvaluateRidgedCaustics(mul(PD_WaterRot2(1.12), causticPos) * 1.68 + float2(7.3, 4.1), -t * 1.15) * 0.34;
    float cPatch = 0.38 + 0.62 * smoothstep(0.30, 0.72, PD_WaterFbm(pXZ * 0.055 + flowVec * (t * 0.03)));
    float2 cTexUv1 = pXZ * P.tiling.xy + P.waveSpeed.xy * t;
    float2 cTexUv2 = pXZ * (P.tiling.xy * 1.37) + P.waveSpeed.zw * t;
    half cTex = (SAMPLE_TEXTURE2D(causticsTex, samplerCausticsTex, cTexUv1).r
               + SAMPLE_TEXTURE2D(causticsTex, samplerCausticsTex, cTexUv2).r) * 0.5h;
    float causticStrength = (cProc * 0.82 + cTex * 0.24) * cPatch * (0.14 + 0.86 * saturate(transmittance * 1.45));

    // Blend refracted riverbed with volumetric Beer-Lambert water body + dancing caustics
    half3 rgb = bodyColor;
    if (hasDepthTex && hasOpaqueTex)
    {
        half3 tintedBed = refractedScene * lerp(P.deepColor.rgb * 1.15h + 0.12h, lerp(half3(1.0h, 1.0h, 1.0h), P.shallowColor.rgb * 1.35h, 0.65h), transmittance);
        tintedBed += P.causticColor.rgb * (causticStrength * 0.52h);
        rgb = lerp(bodyColor + P.causticColor.rgb * (causticStrength * 0.26h), tintedBed, saturate(transmittance * 0.78));
    }
    else
    {
        rgb += P.causticColor.rgb * (causticStrength * 0.42h);
    }

    // F) Physically-Based Lighting: Main Light + Backlit Wave-Crest Subsurface Scattering (SSS)
    Light mainLight = GetMainLight(TransformWorldToShadowCoord(P.posWS));
    float lightDirLenSq = dot(mainLight.direction, mainLight.direction);
    float3 lightDir = lightDirLenSq > 1e-4 ? (mainLight.direction * rsqrt(lightDirLenSq)) : normalize(float3(0.35, 0.85, 0.40));
    float lightShadow = lerp(0.45, 1.0, mainLight.shadowAttenuation);

    // Subtle diffuse wave shading so 3D Gerstner swells read unmistakably from top-down camera angles!
    float waveNdotL = saturate(dot(worldNormal, lightDir) * 0.55 + 0.45);
    rgb *= (0.82h + 0.28h * (half)waveNdotL);

    // Backlit Subsurface Scattering (SSS) through translucent wave crests
    float sssForward = pow(saturate(dot(viewDir, -lightDir + worldNormal * 0.42)), 2.8);
    float crestMask = saturate(P.waveCrest * 0.65 + (microH - 0.35) * 0.55);
    float sssTerm = crestMask * (0.28 + 0.72 * sssForward) * (0.35 + 0.65 * transmittance) * lightShadow;
    rgb += P.scatterColor.rgb * (half)(sssTerm * 0.48);

    // G) Schlick Fresnel (water F0 = 0.02) + Harmonized Sky/Environment Reflection
    float schlick = 0.02 + 0.98 * pow(1.0 - NdotV, P.fresnelPower);
    float3 reflDir = reflect(-viewDir, worldNormal);
    half3 envSky = GlossyEnvironmentReflection(reflDir, 0.05h, 1.0h);
    half envLum = max(0.22h, dot(envSky, half3(0.299h, 0.587h, 0.114h)));
    // Harmonize reflection with preset Fresnel tint so water keeps authentic color under alien/dusk skies!
    half3 harmonizedRefl = lerp(P.fresnelColor.rgb * (0.65h + envLum * 0.95h), envSky * lerp(half3(1.0h, 1.0h, 1.0h), P.fresnelColor.rgb * 1.15h, 0.55h), 0.32h);
    rgb = lerp(rgb, harmonizedRefl, saturate((half)schlick * 0.62h));

    // H) Dual-Lobe Sun Specular Sparkles (tight sparkling micro-glint + broad wet liquid sheen)
    float3 halfVec = SafeNormalize(lightDir + viewDir);
    float NdotH = saturate(dot(worldNormal, halfVec));
    float specTight = pow(NdotH, 280.0) * 3.6;
    float specBroad = pow(NdotH, 38.0) * 0.36;
    half3 lightTint = dot(mainLight.color, mainLight.color) > 1e-4 ? mainLight.color : half3(1.0h, 0.98h, 0.92h);
    half3 specColor = lerp(lightTint, P.fresnelColor.rgb * 1.35h, 0.22h);
    rgb += specColor * (half)((specTight + specBroad) * P.specularIntensity * mainLight.shadowAttenuation);

    // I) Dynamic Shoreline Lapping Foam + Wave-Crest Whitecap Foam + Actor Wake Foam
    float foamNoise = PD_WaterFbm(pXZ * 0.85 + flowVec * (t * 0.48));
    float shoreNorm = saturate(1.0 - waterDepth / max(0.08, P.foamDepth));
    float shoreLap = sin(waterDepth * 9.5 - t * 2.6 + foamNoise * 4.5) * 0.5 + 0.5;
    float shoreFoam = shoreNorm * smoothstep(0.32, 0.72, foamNoise * 0.75 + shoreLap * 0.42 + shoreNorm * 0.55);

    // Optional UV-edge shore foam for discrete pools without depth texture
    if (!hasDepthTex && P.useEdgeMask > 0.5)
    {
        float edgeDist = min(min(P.uv.x, 1.0 - P.uv.x), min(P.uv.y, 1.0 - P.uv.y));
        shoreFoam = max(shoreFoam, saturate((0.11 - edgeDist) * 9.5) * (0.45 + 0.55 * foamNoise));
    }

    // Subtle crest whitecaps on strong Gerstner wave peaks
    float crestFoam = smoothstep(0.76, 0.96, P.waveCrest * 0.72 + foamNoise * 0.42) * 0.34;
    float totalFoam = saturate(shoreFoam * 0.86 + crestFoam + wakeFoam * 0.92);

    rgb = lerp(rgb, P.foamColor.rgb * (0.92h + 0.20h * (half)waveNdotL), (half)totalFoam);

    // J) Distance Fog & Seamless Alpha Output
    rgb = MixFog(rgb, P.fogFactor);

    half finalAlpha;
    if (hasDepthTex && hasOpaqueTex)
    {
        // OpaqueTexture already holds the refracted riverbed: feather smoothly over first 14cm of depth!
        finalAlpha = saturate((half)edgeFeather + (half)(totalFoam * 0.85));
    }
    else
    {
        half baseAlpha = lerp(P.shallowColor.a, P.deepColor.a, (half)(1.0 - transmittance));
        finalAlpha = saturate((baseAlpha + (half)(schlick * 0.22 + totalFoam * 0.45)) * (half)edgeFeather);
    }

    return half4(rgb, finalAlpha);
}

#endif // PD_REALISTIC_WATER_COMMON_INCLUDED
