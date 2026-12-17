using System;

namespace PlanetDiscover.Core.Items
{
    public enum WeaponEnchantGlowStage
    {
        None = 0,          // +0..+1 : Aço puro (sem aura nem partículas)
        Awakened = 1,      // +2..+4 : Despertar luminoso (partículas sutis desde o +2, crescendo no +3 e +4)
        Vibrant = 2,       // +5..+7 : Ressonância viva (aura vibrante + motes orbitais + centelhas)
        Transcendent = 3   // +8..+17: Transcendental & Suprema Cósmica (anel rúnico permanente + tempestade estelar)
    }

    public struct WeaponEnchantGlowSpec
    {
        public int EnhanceLevel;
        public WeaponEnchantGlowStage Stage;
        public bool IsGlowVisible;
        public float BaseEmission;
        public float BaseAlpha;
        public float SheathWidthMultiplier;
        public float SheathFresnelPower;
        public float BladeSurfaceEmission;
        public bool HasBladeParticles;
        public float ParticleRate;
        public bool HasOrbitingSparks;
        public float OrbitSparkRate;
        public float ParticleSize;
        public float ParticleRiseSpeed;
        public bool HasPermanentHiltRing;
        public float LightIntensity;
        public float LightRange;
        public float TintR;
        public float TintG;
        public float TintB;
        public float SecondaryR;
        public float SecondaryG;
        public float SecondaryB;
        public float TintBlendWeight;
        public string ShortLabelPt;

        public float TotalParticleRate => ParticleRate + OrbitSparkRate;
    }

    /// <summary>
    /// Regras puras (sem UnityEngine) da progressão visual de brilho e partículas das armas encantadas (+0 → +17):
    /// - +0 e +1: lâmina limpa (ZERO aura, ZERO partículas, ZERO emissão extra).
    /// - +2: desperta imediatamente brilho suave na lâmina + partículas luminosas sutis subindo pela lâmina.
    /// - +3 → +4 → +5 → +7 → +8..+11 → +12..+17: escalada estritamente monotônica em emissão de bainha,
    ///   brilho emissivo na superfície da arma, taxa/tamanho/velocidade de partículas, centelhas orbitais,
    ///   luz local e anel rúnico permanente (+8+).
    /// </summary>
    public static class WeaponEnchantGlowRules
    {
        public const int MinGlowEnhanceLevel = 2;
        public const int MaxGlowEnhanceLevel = BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel; // 17

        // Dimensões reais medidas no vfx_shard_spike.fbx após rotação MeshAxis (-90° X):
        // X = [-0.24, +0.24] (halfW = 0.24), Y = [0.00, +1.35] (len = 1.35), Z = [-0.2078, +0.2078] (halfD = 0.2078).
        public const float ShardSpikeHalfWidth = 0.24f;
        public const float ShardSpikeHalfDepth = 0.2078f;
        public const float ShardSpikeLength = 1.35f;

        public static int ResolveGlowLevel(int enhanceLevel, int destinyCount)
        {
            int clampedDestiny = Math.Max(0, Math.Min(7, destinyCount));
            int destinyFloor = clampedDestiny > 0 ? 1 + clampedDestiny : 0;
            int raw = Math.Max(enhanceLevel, destinyFloor);
            return ClampInt(raw, 0, MaxGlowEnhanceLevel);
        }

        public static WeaponEnchantGlowSpec Evaluate(int enhanceLevel)
        {
            int lv = ClampInt(enhanceLevel, 0, MaxGlowEnhanceLevel);
            if (lv < MinGlowEnhanceLevel)
            {
                return new WeaponEnchantGlowSpec
                {
                    EnhanceLevel = lv,
                    Stage = WeaponEnchantGlowStage.None,
                    IsGlowVisible = false,
                    BaseEmission = 0f,
                    BaseAlpha = 0f,
                    SheathWidthMultiplier = 1.0f,
                    SheathFresnelPower = 2.4f,
                    BladeSurfaceEmission = 0f,
                    HasBladeParticles = false,
                    ParticleRate = 0f,
                    HasOrbitingSparks = false,
                    OrbitSparkRate = 0f,
                    ParticleSize = 0f,
                    ParticleRiseSpeed = 0f,
                    HasPermanentHiltRing = false,
                    LightIntensity = 0f,
                    LightRange = 0f,
                    TintR = 0f,
                    TintG = 0f,
                    TintB = 0f,
                    SecondaryR = 0f,
                    SecondaryG = 0f,
                    SecondaryB = 0f,
                    TintBlendWeight = 0f,
                    ShortLabelPt = "Aço Puro (Sem Brilho)"
                };
            }

            if (lv <= 4)
            {
                // +2: despertar sutil com partículas leves já visíveis!
                // +3: brilho e partículas claramente mais intensos
                // +4: aura luminosa marcante + desperta centelhas orbitais
                float t = (lv - 2) / 2f; // 0 (+2), 0.5 (+3), 1 (+4)
                bool awakenedSparks = lv >= 4;
                GetPaletteForLevel(lv, out float tr, out float tg, out float tb, out float sr, out float sg, out float sb, out float blend);
                return new WeaponEnchantGlowSpec
                {
                    EnhanceLevel = lv,
                    Stage = WeaponEnchantGlowStage.Awakened,
                    IsGlowVisible = true,
                    BaseEmission = Lerp(1.15f, 1.75f, t),
                    BaseAlpha = Lerp(0.34f, 0.54f, t),
                    SheathWidthMultiplier = Lerp(1.06f, 1.17f, t),
                    SheathFresnelPower = Lerp(2.05f, 1.85f, t),
                    BladeSurfaceEmission = Lerp(0.38f, 0.78f, t),
                    HasBladeParticles = true,
                    ParticleRate = Lerp(6.0f, 13.5f, t),
                    HasOrbitingSparks = awakenedSparks,
                    OrbitSparkRate = awakenedSparks ? 4.0f : 0f,
                    ParticleSize = Lerp(0.045f, 0.060f, t),
                    ParticleRiseSpeed = Lerp(0.24f, 0.36f, t),
                    HasPermanentHiltRing = false,
                    LightIntensity = Lerp(0.35f, 0.72f, t),
                    LightRange = Lerp(1.15f, 1.50f, t),
                    TintR = tr,
                    TintG = tg,
                    TintB = tb,
                    SecondaryR = sr,
                    SecondaryG = sg,
                    SecondaryB = sb,
                    TintBlendWeight = blend,
                    ShortLabelPt = lv == 2
                        ? "Despertar Sutil (+2 · Partículas Leves)"
                        : (lv == 3 ? "Aura Desperta (+3 · Brilho Crescente)" : "Aura Luminosa (+4 · Centelhas Vivas)")
                };
            }

            if (lv <= 7)
            {
                // +5..+7: Colorida Viva — brilho vibrante + motes orbitais + centelhas radiantes
                float t = (lv - 5) / 2f; // 0 (+5), 0.5 (+6), 1 (+7)
                GetPaletteForLevel(lv, out float tr, out float tg, out float tb, out float sr, out float sg, out float sb, out float blend);
                return new WeaponEnchantGlowSpec
                {
                    EnhanceLevel = lv,
                    Stage = WeaponEnchantGlowStage.Vibrant,
                    IsGlowVisible = true,
                    BaseEmission = Lerp(2.15f, 3.00f, t),
                    BaseAlpha = Lerp(0.64f, 0.80f, t),
                    SheathWidthMultiplier = Lerp(1.24f, 1.38f, t),
                    SheathFresnelPower = Lerp(1.78f, 1.62f, t),
                    BladeSurfaceEmission = Lerp(1.02f, 1.56f, t),
                    HasBladeParticles = true,
                    ParticleRate = Lerp(18.0f, 27.0f, t),
                    HasOrbitingSparks = true,
                    OrbitSparkRate = Lerp(7.0f, 13.5f, t),
                    ParticleSize = Lerp(0.068f, 0.082f, t),
                    ParticleRiseSpeed = Lerp(0.42f, 0.54f, t),
                    HasPermanentHiltRing = false,
                    LightIntensity = Lerp(0.95f, 1.42f, t),
                    LightRange = Lerp(1.70f, 2.10f, t),
                    TintR = tr,
                    TintG = tg,
                    TintB = tb,
                    SecondaryR = sr,
                    SecondaryG = sg,
                    SecondaryB = sb,
                    TintBlendWeight = blend,
                    ShortLabelPt = lv == 7
                        ? "Fulgor Radiante (+7 · Centelhas Solares)"
                        : $"Colorida Viva (+{lv} · Ressonância)"
                };
            }

            // +8..+17: Transcendental (+8..+11) → Estelar (+12..+13) → Suprema Cósmica (+14..+17)
            float hi = Clamp01((lv - 8) / 3f);        // 0 (+8) .. 1 (+11)
            float supra = lv > 11 ? Clamp01((lv - 11) / 6f) : 0f; // 0 (+11) .. 1 (+17)
            GetPaletteForLevel(lv, out float r, out float g, out float b, out float s2r, out float s2g, out float s2b, out float weight);
            return new WeaponEnchantGlowSpec
            {
                EnhanceLevel = lv,
                Stage = WeaponEnchantGlowStage.Transcendent,
                IsGlowVisible = true,
                BaseEmission = Lerp(3.45f, 4.80f, hi) + supra * 2.15f,
                BaseAlpha = Lerp(0.86f, 0.97f, hi) + supra * 0.03f,
                SheathWidthMultiplier = Lerp(1.46f, 1.70f, hi) + supra * 0.32f,
                SheathFresnelPower = Lerp(1.56f, 1.42f, hi) - supra * 0.14f,
                BladeSurfaceEmission = Lerp(1.85f, 2.82f, hi) + supra * 1.83f,
                HasBladeParticles = true,
                ParticleRate = Lerp(32.0f, 47.0f, hi) + supra * 25.0f,
                HasOrbitingSparks = true,
                OrbitSparkRate = Lerp(17.0f, 29.0f, hi) + supra * 22.0f,
                ParticleSize = Lerp(0.090f, 0.111f, hi) + supra * 0.031f,
                ParticleRiseSpeed = Lerp(0.60f, 0.78f, hi) + supra * 0.24f,
                HasPermanentHiltRing = true,
                LightIntensity = Lerp(1.68f, 2.42f, hi) + supra * 1.23f,
                LightRange = Lerp(2.30f, 2.90f, hi) + supra * 0.95f,
                TintR = r,
                TintG = g,
                TintB = b,
                SecondaryR = s2r,
                SecondaryG = s2g,
                SecondaryB = s2b,
                TintBlendWeight = weight,
                ShortLabelPt = lv >= 14
                    ? $"Suprema Cósmica (+{lv} ✦)"
                    : (lv >= 10 ? $"Divina Transcendental (+{lv} ★)" : $"Lendária Incandescente (+{lv})")
            };
        }

        /// <summary>
        /// Calcula a escala local (X=largura, Y=comprimento ao longo da lâmina, Z=espessura) da bainha luminosa
        /// garantindo que ela envolva SEMPRE por fora da malha sólida da arma (nunca ocluída por dentro da lâmina).
        /// </summary>
        public static void ComputeSheathFitScale(
            float bladeSpanX,
            float bladeLength,
            float bladeSpanZ,
            bool usesShardSpikeMesh,
            out float scaleX,
            out float scaleY,
            out float scaleZ)
        {
            float safeLen = Math.Max(0.28f, bladeLength);
            float halfW = Math.Max(0.055f, bladeSpanX * 0.5f);
            float halfD = Math.Max(0.045f, bladeSpanZ * 0.5f);

            // Folga mínima de ~28-35% fora da malha opaca para que o Fresnel brilhe visível em 360° sem Z-oclusão.
            float targetHalfW = halfW * 1.32f + 0.016f;
            float targetHalfD = halfD * 1.38f + 0.016f;

            if (usesShardSpikeMesh)
            {
                scaleX = Clamp(targetHalfW / ShardSpikeHalfWidth, 0.26f, 1.80f);
                scaleY = Clamp((safeLen * 1.06f) / ShardSpikeLength, 0.24f, 2.60f);
                scaleZ = Clamp(targetHalfD / ShardSpikeHalfDepth, 0.26f, 1.80f);
            }
            else
            {
                // Fallback Capsule Unity padrão: raio = 0.5, altura total = 2.0
                scaleX = Clamp(targetHalfW / 0.5f, 0.14f, 0.90f);
                scaleY = Clamp((safeLen * 1.04f) / 2.0f, 0.16f, 1.80f);
                scaleZ = Clamp(targetHalfD / 0.5f, 0.14f, 0.90f);
            }
        }

        private static void GetPaletteForLevel(
            int lv,
            out float tr, out float tg, out float tb,
            out float sr, out float sg, out float sb,
            out float blend)
        {
            if (lv <= 2)
            {
                // +2: Ciano Éter sutil
                tr = 0.32f; tg = 0.92f; tb = 1.00f;
                sr = 0.72f; sg = 0.98f; sb = 1.00f;
                blend = 0.36f;
                return;
            }
            if (lv == 3)
            {
                // +3: Ciano-Safira desperta
                tr = 0.36f; tg = 0.80f; tb = 1.00f;
                sr = 0.54f; sg = 0.94f; sb = 1.00f;
                blend = 0.42f;
                return;
            }
            if (lv == 4)
            {
                // +4: Safira-Violeta luminosa + faíscas ciano
                tr = 0.54f; tg = 0.58f; tb = 1.00f;
                sr = 0.28f; sg = 0.94f; sb = 1.00f;
                blend = 0.48f;
                return;
            }
            if (lv == 5)
            {
                // +5: Violeta Astral vibrante + ciano quântico
                tr = 0.72f; tg = 0.44f; tb = 1.00f;
                sr = 0.28f; sg = 0.92f; sb = 1.00f;
                blend = 0.54f;
                return;
            }
            if (lv == 6)
            {
                // +6: Ametista Intensa + rosa estelar
                tr = 0.82f; tg = 0.38f; tb = 1.00f;
                sr = 1.00f; sg = 0.56f; sb = 0.94f;
                blend = 0.58f;
                return;
            }
            if (lv == 7)
            {
                // +7: Ouro Solar / Âmbar Radiante
                tr = 1.00f; tg = 0.74f; tb = 0.26f;
                sr = 1.00f; sg = 0.46f; sb = 0.18f;
                blend = 0.62f;
                return;
            }
            if (lv == 8)
            {
                // +8: Magenta Incandescente + Ouro Solar
                tr = 0.96f; tg = 0.42f; tb = 0.84f;
                sr = 1.00f; sg = 0.82f; sb = 0.30f;
                blend = 0.64f;
                return;
            }
            if (lv == 9)
            {
                // +9: Chama Cósmica Rubi-Ouro + Magenta Hiper-Neon
                tr = 1.00f; tg = 0.56f; tb = 0.26f;
                sr = 1.00f; sg = 0.34f; sb = 0.86f;
                blend = 0.66f;
                return;
            }
            if (lv <= 11)
            {
                // +10..+11: Ouro Prismático Divino / Ascensão Mítica
                float k = (lv - 10) / 1f;
                tr = 1.00f; tg = Lerp(0.84f, 0.90f, k); tb = Lerp(0.32f, 0.44f, k);
                sr = 1.00f; sg = Lerp(0.34f, 0.46f, k); sb = Lerp(0.86f, 0.94f, k);
                blend = Lerp(0.70f, 0.74f, k);
                return;
            }
            if (lv <= 13)
            {
                // +12..+13: Ouro-Prisma Estelar + Ciano Quântico
                float k = (lv - 12) / 1f;
                tr = 1.00f; tg = Lerp(0.92f, 0.94f, k); tb = Lerp(0.50f, 0.58f, k);
                sr = 0.28f; sg = 0.96f; sb = 1.00f;
                blend = Lerp(0.76f, 0.78f, k);
                return;
            }

            // +14..+17: Ouro Celestial Supremo / Supernova de ANU
            float s = Clamp01((lv - 14) / 3f);
            tr = 1.00f; tg = Lerp(0.95f, 0.98f, s); tb = Lerp(0.64f, 0.82f, s);
            sr = Lerp(0.28f, 0.64f, s); sg = Lerp(0.96f, 1.00f, s); sb = 1.00f;
            blend = Lerp(0.80f, 0.86f, s);
        }

        private static int ClampInt(int v, int min, int max) => v < min ? min : (v > max ? max : v);
        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
        private static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
    }
}
