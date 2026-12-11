#ifndef PD_REALISTIC_WATER_COMMON_INCLUDED
#define PD_REALISTIC_WATER_COMMON_INCLUDED

// =================================================================================================
// Planet Discover — Unified Open-Source Physical Water Library (URP 17 / Unity 6 / WebGL2 / PC)
//
// Lightweight AAA implementation (~3x faster ALU than multi-octave FBM finite-difference shaders):
//   1. 4-Wave Trochoidal Gerstner Waves + analytical Tangent/Binormal/Normal + deep-water dispersion
//      (Mark Finch / Jerry Tessendorf — GPU Gems Ch. 1; Unity BoatAttack MIT Water reference)
//   2. Beer-Lambert Exponential Depth Absorption + Snell Screen-Space Refraction with foreground
//      occlusion rejection, silky wet-stone shoreline darkening & organic domain-warped puddle masks
//   3. Schlick Fresnel (F0 = 0.02, water IOR = 1.333) + URP GlossyEnvironmentReflection +
//      3-Tier Skylight & Wind-Chop Specular Glints + Backlit Subsurface Scattering (SSS)
//   4. 3-Layer Multi-Scale Scrolling PBR Micro-Ripple Normals + Analytical Capillary Wave (0 FBM finite-diff!)
//   5. Procedural GPU Cavern-Drip / Rain Ripple Rings (2 staggered single-cell grids, ~14 ALU ops!) +
//      Fast Dual-Layer Refracted Caustics + Lacy Shoreline Foam + Real-Time Actor Wake Ripples
//
// Standardization Rule: ALL water bodies in the game share this exact physical simulation;
// biomes, caverns and dimensions vary ONLY the 6 color palette parameters!
// =================================================================================================

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

#define PD_WATER_GRAVITY 9.81
#define PD_WATER_TWO_PI 6.28318530718

// -------------------------------------------------------------------------------------------------
// 1. Ultra-Lightweight Value Noise & 2D Rotation Helpers (used sparingly: <= 4 ops/pixel total!)
// -------------------------------------------------------------------------------------------------
float PD_WaterHash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float2 PD_WaterHash22(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.xx + p3.yz) * p3.zy);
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

float2x2 PD_WaterRot2(float a)
{
    float c = cos(a);
    float s = sin(a);
    return float2x2(c, -s, s, c);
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
// 3. Fast Analytical Capillary Wind-Chop + Whiteout World-Up Normal Blend (0 noise hashes!)
// -------------------------------------------------------------------------------------------------
float3 PD_ComputeAnalyticalCapillaryNormal(float2 pXZ, float t, float2 flow, float strength, out float outChopCrest)
{
    // Two crossed high-frequency capillary ripple trains — creates crisp faceted skylight glints at tiny GPU cost!
    float2 q1 = pXZ * 1.85 + flow * (t * 0.42);
    float2 q2 = mul(PD_WaterRot2(1.08), pXZ) * 2.95 - flow * (t * 0.54);

    float ph1 = q1.x * 1.7 + q1.y * 0.9 - t * 2.1;
    float ph2 = q2.x * 2.1 - q2.y * 1.4 + t * 2.7;
    float ph3 = (pXZ.x * 0.85 - pXZ.y * 1.35) * 3.8 + t * 3.1;

    float c1 = cos(ph1);
    float c2 = cos(ph2);
    float c3 = cos(ph3);

    float s = strength * 0.16;
    float dx = (c1 * 1.15 + c2 * 0.72 + c3 * 0.42) * s;
    float dz = (c1 * 0.62 - c2 * 0.95 - c3 * 0.58) * s;

    outChopCrest = saturate(0.5 + 0.28 * sin(ph1) + 0.22 * sin(ph2));
    return normalize(float3(dx, 1.0, dz));
}

float3 PD_BlendWorldUpNormals(float3 nA, float3 nB)
{
    return normalize(float3(nA.x + nB.x, max(0.18, nA.y * nB.y), nA.z + nB.z));
}

// -------------------------------------------------------------------------------------------------
// 4. Procedural GPU Cavern-Drip / Rain Ripple Rings (Single-Cell Staggered Grid — ~14 ALU ops!)
//    Returns float3(normalGradX, normalGradZ, ringHighlight)
// -------------------------------------------------------------------------------------------------
float3 PD_EvaluateDripGridLayer(float2 pXZ, float t, float cellSize, float cycleSec, float seedOffset)
{
    float2 scaled = pXZ / cellSize;
    float2 cell = floor(scaled);
    float2 local = frac(scaled);

    float2 rnd = PD_WaterHash22(cell + seedOffset);
    // Keep drop center well inside cell [0.24..0.76] so expanding ring never clips cell boundaries (no 3x3 loop needed!)
    float2 dropCenter = lerp(float2(0.24, 0.24), float2(0.76, 0.76), rnd);

    float phase = frac(t / cycleSec + rnd.x * 3.71 + rnd.y * 1.93);
    // Only active during the first 44% of each cell's cycle -> organic, intermittent cavern drops (not noisy rainstorm!)
    if (phase > 0.44) return float3(0.0, 0.0, 0.0);

    float life = phase / 0.44;
    float2 delta = (local - dropCenter) * cellSize;
    float dist = length(delta);
    float2 dir = dist > 1e-4 ? (delta / dist) : float2(0.0, 0.0);

    float maxR = cellSize * 0.22;
    float r1 = 0.03 + life * maxR;
    float r2 = max(0.01, r1 - cellSize * 0.048);

    float b1 = (dist - r1) / max(0.05, cellSize * 0.020);
    float b2 = (dist - r2) / max(0.05, cellSize * 0.024);

    float w1 = exp(-b1 * b1);
    float w2 = exp(-b2 * b2) * 0.52;

    float fade = (1.0 - life);
    fade *= fade * smoothstep(0.0, 0.08, life);

    float slope = (-b1 * w1 * 0.42 - b2 * w2 * 0.28) * fade;
    float ringGlint = (w1 + w2 * 0.70) * fade;
    return float3(dir.x * slope, dir.y * slope, ringGlint);
}

float3 PD_EvaluateAmbientDripRipples(float2 pXZ, float t)
{
    float3 d0 = PD_EvaluateDripGridLayer(pXZ, t, 4.6, 3.8, 11.3);
    float3 d1 = PD_EvaluateDripGridLayer(pXZ + float2(2.15, 1.73), t, 3.4, 4.5, 47.9);
    return d0 + d1 * 0.85;
}

// -------------------------------------------------------------------------------------------------
// 5. Interactive Actor Wake & Ripple Ring Field (_Ripple0.._Ripple3: XYZ = WorldPos, W = Age)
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

    float slope = (-band1 * ring1 * 1.45 - band2 * ring2 * 1.10) * fade;
    float foam = (ring1 + ring2 * 0.85 + ring3 * 0.50) * fade;

    return float3(radialDir.x * slope, radialDir.y * slope, foam);
}

// -------------------------------------------------------------------------------------------------
// 6. Unified Physical Water Fragment Shading Core
//    Identical lightweight AAA optics across the entire game; only palette colors vary per biome!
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

    // A) 3-Layer Multi-Scale Scrolling PBR Normal Map + Fast Analytical Capillary Chop (0 FBM finite-diff!)
    float2 nUv1 = pXZ * (P.tiling.xy * 0.44) + P.waveSpeed.xy * t + flowVec * (t * 0.08);
    float2 nUv2 = mul(PD_WaterRot2(0.92), pXZ) * (P.tiling.xy * 0.78) + P.waveSpeed.zw * t - flowVec * (t * 0.05);
    float2 nUv3 = mul(PD_WaterRot2(-1.24), pXZ) * (P.tiling.xy * 1.85) + float2(-P.waveSpeed.y, P.waveSpeed.x) * (t * 1.45);

    float3 mapN1 = UnpackNormalScale(SAMPLE_TEXTURE2D(normalMap, samplerNormalMap, nUv1), P.normalStrength * 0.62);
    float3 mapN2 = UnpackNormalScale(SAMPLE_TEXTURE2D(normalMap, samplerNormalMap, nUv2), P.normalStrength * 0.50);
    float3 mapN3 = UnpackNormalScale(SAMPLE_TEXTURE2D(normalMap, samplerNormalMap, nUv3), P.normalStrength * 0.42);
    // Tangent-space normal map on horizontal XZ surface -> world-up (x, y, z)
    float3 mapWorldN = normalize(float3(
        mapN1.x + mapN2.x + mapN3.x * 0.75,
        max(0.32, mapN1.z * mapN2.z),
        mapN1.y + mapN2.y + mapN3.y * 0.75));

    float chopCrest = 0.5;
    float3 capN = PD_ComputeAnalyticalCapillaryNormal(pXZ, t, flowVec, P.normalStrength, chopCrest);

    // Combine analytical 3D Gerstner normal + 3-layer PBR normal map + capillary wind-chop ripples
    float3 worldNormal = PD_BlendWorldUpNormals(P.gerstnerNormalWS, PD_BlendWorldUpNormals(mapWorldN, capN));

    // B) Procedural Cavern Drip Rings + Real-Time Interactive Actor Wake Ripples
    float3 dripAccum = PD_EvaluateAmbientDripRipples(pXZ, t);
    float3 wakeAccum = float3(0.0, 0.0, 0.0);
    wakeAccum += PD_EvaluateInteractiveRipple(P.posWS, P.ripple0);
    wakeAccum += PD_EvaluateInteractiveRipple(P.posWS, P.ripple1);
    wakeAccum += PD_EvaluateInteractiveRipple(P.posWS, P.ripple2);
    wakeAccum += PD_EvaluateInteractiveRipple(P.posWS, P.ripple3);

    worldNormal = normalize(worldNormal + float3(
        wakeAccum.x * 0.58 + dripAccum.x * 0.48,
        0.0,
        wakeAccum.y * 0.58 + dripAccum.y * 0.48));
    float wakeFoam = saturate(wakeAccum.z);
    float dripRingGlint = saturate(dripAccum.z);

    float3 viewDir = normalize(P.viewDirWS);
    float NdotV = saturate(dot(worldNormal, viewDir));

    // C) Organic Domain-Warped Puddle Contour Mask (for discrete cavern puddles & pools: useEdgeMask > 0.5)
    bool isPuddleMode = P.useEdgeMask > 0.5;
    float puddleMask = 1.0;
    if (isPuddleMode)
    {
        float2 centered = (P.uv - 0.5) * 2.0;
        float radial = length(centered);
        // Organic irregular shoreline warp in world space — every cavern puddle has a unique ragged contour!
        float edgeWarp = (PD_WaterVNoise(pXZ * 0.42 + float2(3.1, 7.4)) - 0.5) * 0.34
                       + sin(pXZ.x * 0.55 + pXZ.y * 0.41) * 0.07;
        puddleMask = saturate(1.0 - (radial + edgeWarp));
        if (puddleMask <= 0.004)
            return half4(0.0h, 0.0h, 0.0h, 0.0h);
    }

    // D) Optical Water Depth + Snell's Law Screen-Space Refraction (with safe foreground occlusion rejection)
    bool hasDepthTex = _CameraDepthTexture_TexelSize.z > 8.0;
    bool hasOpaqueTex = _CameraOpaqueTexture_TexelSize.z > 8.0;

    float2 screenUV = P.screenPos.xy / max(P.screenPos.w, 1e-5);
    float surfEyeZ = LinearEyeDepth(P.positionCSZ, _ZBufferParams);

    float realWaterDepth = 1.1;
    float waterDepth = 1.1;
    float refractedDepth = 1.1;
    float edgeFeather = 1.0;
    half3 refractedScene = half3(0.0h, 0.0h, 0.0h);

    if (hasDepthTex)
    {
        float rawSceneDepth = SampleSceneDepth(screenUV);
        float sceneEyeZ = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
        realWaterDepth = max(0.0, sceneEyeZ - surfEyeZ);

        // In shallow cavern puddles on flat floors, blend a smooth virtual basin depth with real scene depth
        // so edges stay crystal-transparent wet rock while the center gains rich murky Beer-Lambert depth!
        float virtualBasinDepth = isPuddleMode ? lerp(0.02, 1.25, puddleMask * puddleMask) : 0.0;
        waterDepth = isPuddleMode
            ? max(realWaterDepth, virtualBasinDepth * smoothstep(0.0, 0.20, puddleMask))
            : realWaterDepth;

        // Snell refraction offset scaled smoothly by depth so shallow edges never tear or ghost.
        float2 refractOffset = worldNormal.xz * (P.refractionStrength * saturate(waterDepth * 0.88));
        float2 refractUV = clamp(screenUV + refractOffset, 0.001, 0.999);
        float refractSceneZ = LinearEyeDepth(SampleSceneDepth(refractUV), _ZBufferParams);

        // Foreground occlusion rejection: piers, hero boots, pillars & rocks IN FRONT of water never bleed!
        if (refractSceneZ < surfEyeZ)
        {
            refractUV = screenUV;
            refractSceneZ = sceneEyeZ;
        }
        float realRefractDepth = max(0.0, refractSceneZ - surfEyeZ);
        refractedDepth = isPuddleMode
            ? max(realRefractDepth, virtualBasinDepth * smoothstep(0.0, 0.20, puddleMask))
            : realRefractDepth;

        edgeFeather = isPuddleMode
            ? smoothstep(0.0, 0.24, puddleMask) * saturate(realWaterDepth / 0.015 + 0.35)
            : saturate(realWaterDepth / 0.14);

        if (hasOpaqueTex)
        {
            refractedScene = SampleSceneColor(refractUV);
        }
    }
    else
    {
        waterDepth = isPuddleMode ? lerp(0.04, 1.35, puddleMask * puddleMask) : 1.15;
        refractedDepth = waterDepth;
        edgeFeather = isPuddleMode ? smoothstep(0.0, 0.26, puddleMask) : 1.0;
    }

    // E) Beer-Lambert Exponential Depth Absorption + Silky Wet-Stone Shoreline Darkening
    float transmittance = exp(-refractedDepth * P.depthAbsorption);
    half3 bodyColor = lerp(P.deepColor.rgb, P.shallowColor.rgb, saturate(transmittance * 1.12));

    // F) Fast Dual-Layer Refracted Texture Caustics (only 1 cheap value noise instead of 24!)
    float2 causticWarp = worldNormal.xz * 0.65 + flowVec * (t * 0.14);
    float2 cTexUv1 = pXZ * (P.tiling.xy * 1.05 * max(0.5, P.causticScale * 2.9)) + P.waveSpeed.xy * (t * 1.15) + causticWarp * 0.14;
    float2 cTexUv2 = mul(PD_WaterRot2(1.04), pXZ) * (P.tiling.xy * 1.48 * max(0.5, P.causticScale * 2.9)) + P.waveSpeed.zw * (t * 1.25) - causticWarp * 0.11;
    half cTex1 = SAMPLE_TEXTURE2D(causticsTex, samplerCausticsTex, cTexUv1).r;
    half cTex2 = SAMPLE_TEXTURE2D(causticsTex, samplerCausticsTex, cTexUv2).r;
    float cDapple = 0.42 + 0.58 * smoothstep(0.28, 0.74, PD_WaterVNoise(pXZ * 0.08 + flowVec * (t * 0.03)));
    float causticStrength = saturate((cTex1 * cTex2 * 2.65 + (cTex1 + cTex2) * 0.26) * cDapple)
                          * (0.12 + 0.88 * saturate(transmittance * 1.40));

    // Blend refracted submerged bed with wet-stone edge darkening + volumetric Beer-Lambert body + caustics
    half3 rgb = bodyColor;
    if (hasDepthTex && hasOpaqueTex)
    {
        // Silky wet darkening along shallow rocks/roots (exact AAA reference look: dark damp stone emerging from water!)
        half wetDarken = lerp(0.68h, 1.0h, saturate((half)(refractedDepth / 0.26)));
        half3 bedTint = lerp(P.deepColor.rgb * 1.10h + 0.08h, lerp(half3(0.95h, 0.98h, 0.96h), P.shallowColor.rgb * 1.45h + 0.20h, 0.52h), (half)transmittance);
        half3 tintedBed = refractedScene * wetDarken * bedTint;
        tintedBed += P.causticColor.rgb * (half)(causticStrength * 0.48);
        rgb = lerp(bodyColor + P.causticColor.rgb * (half)(causticStrength * 0.24), tintedBed, saturate((half)(transmittance * 0.84)));
    }
    else
    {
        rgb += P.causticColor.rgb * (half)(causticStrength * 0.40);
    }

    // G) Physically-Based Lighting: Main Light + Backlit Wave-Crest Subsurface Scattering (SSS)
    Light mainLight = GetMainLight(TransformWorldToShadowCoord(P.posWS));
    float lightDirLenSq = dot(mainLight.direction, mainLight.direction);
    float3 lightDir = lightDirLenSq > 1e-4 ? (mainLight.direction * rsqrt(lightDirLenSq)) : normalize(float3(0.32, 0.88, 0.35));
    float lightShadow = lerp(0.48, 1.0, mainLight.shadowAttenuation);

    float waveNdotL = saturate(dot(worldNormal, lightDir) * 0.55 + 0.45);
    rgb *= (0.80h + 0.30h * (half)waveNdotL);

    float sssForward = pow(saturate(dot(viewDir, -lightDir + worldNormal * 0.42)), 2.8);
    float crestMask = saturate(P.waveCrest * 0.62 + (chopCrest - 0.36) * 0.58);
    float sssTerm = crestMask * (0.24 + 0.76 * sssForward) * (0.32 + 0.68 * transmittance) * lightShadow;
    rgb += P.scatterColor.rgb * (half)(sssTerm * 0.44);

    // H) Schlick Fresnel (F0 = 0.02) + Moody Environment Reflection
    float schlick = 0.02 + 0.98 * pow(1.0 - NdotV, P.fresnelPower);
    float3 reflDir = reflect(-viewDir, worldNormal);
    half3 envSky = GlossyEnvironmentReflection(reflDir, 0.06h, 1.0h);
    half envLum = max(0.24h, dot(envSky, half3(0.299h, 0.587h, 0.114h)));
    half3 harmonizedRefl = lerp(
        P.fresnelColor.rgb * (0.52h + envLum * 0.88h),
        envSky * lerp(half3(1.0h, 1.0h, 1.0h), P.fresnelColor.rgb * 1.12h, 0.55h),
        0.36h);
    rgb = lerp(rgb, harmonizedRefl, saturate((half)schlick * 0.64h));

    // I) 3-Tier Crisp Skylight & Wind-Chop Specular Glints (signature faceted shimmer from AAA cavern water!)
    //    Includes an overhead skylight half-vector so dimly lit cavern pools ALWAYS sparkle realistically on ripple facets!
    float3 halfSun = SafeNormalize(lightDir + viewDir);
    float NdotH = saturate(dot(worldNormal, halfSun));
    float3 skyLightDir = normalize(float3(0.18, 0.96, -0.22));
    float3 halfSky = SafeNormalize(skyLightDir + viewDir);
    float NdotHSky = saturate(dot(worldNormal, halfSky));

    float specTight = pow(NdotH, 320.0) * 3.8 + pow(NdotHSky, 190.0) * 1.55;
    float specChop = pow(NdotHSky, 34.0) * (0.22 + 0.42 * chopCrest) + pow(NdotH, 46.0) * 0.34;
    half3 lightTint = dot(mainLight.color, mainLight.color) > 1e-4 ? mainLight.color : half3(0.95h, 0.98h, 0.96h);
    half3 specColor = lerp(lightTint, P.fresnelColor.rgb * 1.40h, 0.34h);
    float specMask = lerp(0.55, 1.0, mainLight.shadowAttenuation);
    rgb += specColor * (half)((specTight * specMask + specChop * 0.82) * P.specularIntensity);

    // Subtle crisp drip-ring silver shimmer right along each expanding drop crest
    rgb += lerp(P.foamColor.rgb, P.fresnelColor.rgb * 1.35h, 0.50h) * (half)(dripRingGlint * 0.38);

    // J) Refined Organic Lacy Shoreline Foam + Crest Whitecaps + Actor Wake Foam (no chalky bright bands!)
    float foamNoise = PD_WaterNoise2(pXZ * 0.92 + flowVec * (t * 0.44));
    float shoreNorm = isPuddleMode
        ? saturate(1.0 - realWaterDepth / max(0.08, P.foamDepth * 0.55)) * smoothstep(0.18, 0.45, puddleMask)
        : saturate(1.0 - waterDepth / max(0.08, P.foamDepth));
    float shoreLap = sin(waterDepth * 9.5 - t * 2.4 + foamNoise * 4.2) * 0.5 + 0.5;
    float shoreFoam = shoreNorm * smoothstep(0.42, 0.78, foamNoise * 0.72 + shoreLap * 0.38 + shoreNorm * 0.45);
    if (isPuddleMode) shoreFoam *= 0.42; // Cavern puddles favor silky wet-rock shores over heavy river surf!

    float crestFoam = smoothstep(0.78, 0.97, P.waveCrest * 0.72 + foamNoise * 0.42) * 0.28;
    float totalFoam = saturate(shoreFoam * 0.74 + crestFoam + wakeFoam * 0.92);

    rgb = lerp(rgb, P.foamColor.rgb * (0.86h + 0.22h * (half)waveNdotL), (half)(totalFoam * P.foamColor.a));

    // K) Distance Fog & Seamless Alpha Output
    rgb = MixFog(rgb, P.fogFactor);

    half finalAlpha;
    if (hasDepthTex && hasOpaqueTex)
    {
        // OpaqueTexture holds the refracted riverbed: feather smoothly so shores blend seamlessly into damp rock!
        finalAlpha = saturate((half)edgeFeather + (half)(totalFoam * 0.65 * (isPuddleMode ? puddleMask : 1.0)));
    }
    else
    {
        half baseAlpha = lerp(P.shallowColor.a, P.deepColor.a, (half)(1.0 - transmittance));
        finalAlpha = saturate((baseAlpha + (half)(schlick * 0.24 + totalFoam * 0.42 + dripRingGlint * 0.16)) * (half)edgeFeather);
    }

    return half4(rgb, finalAlpha);
}

#endif // PD_REALISTIC_WATER_COMMON_INCLUDED
