using System;

namespace PlanetDiscover.Core.Items
{
    public enum WeaponEnchantGlowStage
    {
        None = 0,          // +0     : Aço puro (sem aura, partículas ou fios)
        Awakened = 1,      // +1..+4 : Brisa translúcida bem sutil no +1 (partículas finas + fios geométricos leves) crescendo até +4
        Vibrant = 2,       // +5..+7 : Ressonância translúcida viva (fios geométricos elegantes + motes orbitais + centelhas)
        Transcendent = 3   // +8..+17: Transcendental & Suprema Cósmica (sempre translúcida: arma 100% visível + filigrana geométrica + anel rúnico)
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
        public bool HasGeometricFilaments;
        public float GeometricFilamentRate;
        public float GeometricFilamentLength;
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

        public float TotalParticleRate => ParticleRate + OrbitSparkRate + GeometricFilamentRate;
    }

    /// <summary>
    /// Regras puras (sem UnityEngine) da progressão visual AAA de aura suave, partículas e fios geométricos (+0 → +17):
    /// - +0: aço puro (ZERO aura, ZERO partículas, ZERO fios geométricos, ZERO emissão extra).
    /// - +1: desperta bem fraquinho — aura translúcida suave de partículas finas + pequenos fios geométricos saindo.
    /// - +2 → +17 (++): escalada estritamente monotônica em intensidade, densidade de partículas e fios geométricos,
    ///   SEMPRE respeitando o teto rígido de transparência (<see cref="MaxTransparentBaseAlpha"/> e
    ///   <see cref="MaxTransparentBladeSurfaceEmission"/>) para que a malha 3D da arma nunca seja ofuscada!
    /// </summary>
    public static class WeaponEnchantGlowRules
    {
        public const int MinGlowEnhanceLevel = 1;
        public const int MaxGlowEnhanceLevel = BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel; // 17

        /// <summary>Teto rígido de transparência da aura: o brilho NUNCA pode ser opaco ou mais forte que a arma 3D.</summary>
        public const float MaxTransparentBaseAlpha = 0.34f;
        /// <summary>Teto suave de emissão na superfície metálica da arma: mantém textura/relevo 100% legíveis até +17.</summary>
        public const float MaxTransparentBladeSurfaceEmission = 0.72f;
        /// <summary>Teto suave de emissão HDR da filigrana translúcida: evita bloco branco/estourado no Bloom.</summary>
        public const float MaxTransparentBaseEmission = 1.65f;

        // Dimensões de referência da malha de filigrana geométrica em espaço local Y-up (compatível com ComputeSheathFitScale):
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
                    SheathFresnelPower = 3.8f,
                    BladeSurfaceEmission = 0f,
                    HasBladeParticles = false,
                    ParticleRate = 0f,
                    HasGeometricFilaments = false,
                    GeometricFilamentRate = 0f,
                    GeometricFilamentLength = 0f,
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
                // +1: bem fraquinho — névoa translúcida delicada + poucos fios geométricos saindo da lâmina
                // +2..+3: intensidade crescendo suavemente mantendo 100% de transparência sobre a arma
                // +4: aura translúcida elegante + desperta centelhas orbitais finas
                float t = (lv - 1) / 3f; // 0 (+1), 0.33 (+2), 0.67 (+3), 1.0 (+4)
                bool awakenedSparks = lv >= 4;
                GetPaletteForLevel(lv, out float tr, out float tg, out float tb, out float sr, out float sg, out float sb, out float blend);
                return new WeaponEnchantGlowSpec
                {
                    EnhanceLevel = lv,
                    Stage = WeaponEnchantGlowStage.Awakened,
                    IsGlowVisible = true,
                    BaseEmission = Lerp(0.36f, 0.72f, t),
                    BaseAlpha = Lerp(0.09f, 0.18f, t),
                    SheathWidthMultiplier = Lerp(1.03f, 1.12f, t),
                    SheathFresnelPower = Lerp(3.80f, 3.25f, t),
                    BladeSurfaceEmission = Lerp(0.08f, 0.22f, t),
                    HasBladeParticles = true,
                    ParticleRate = Lerp(2.5f, 10.0f, t),
                    HasGeometricFilaments = true,
                    GeometricFilamentRate = Lerp(2.2f, 6.4f, t),
                    GeometricFilamentLength = Lerp(0.16f, 0.23f, t),
                    HasOrbitingSparks = awakenedSparks,
                    OrbitSparkRate = awakenedSparks ? 3.2f : 0f,
                    ParticleSize = Lerp(0.022f, 0.036f, t),
                    ParticleRiseSpeed = Lerp(0.16f, 0.28f, t),
                    HasPermanentHiltRing = false,
                    LightIntensity = Lerp(0.10f, 0.28f, t),
                    LightRange = Lerp(0.85f, 1.24f, t),
                    TintR = tr,
                    TintG = tg,
                    TintB = tb,
                    SecondaryR = sr,
                    SecondaryG = sg,
                    SecondaryB = sb,
                    TintBlendWeight = blend,
                    ShortLabelPt = lv == 1
                        ? "Brisa Translúcida (+1 · Fios Sutis)"
                        : (lv == 2 ? "Despertar Suave (+2 · Partículas Leves)"
                        : (lv == 3 ? "Aura Translúcida (+3 · Fios Geométricos)" : "Aura Luminosa (+4 · Centelhas Sutis)"))
                };
            }

            if (lv <= 7)
            {
                // +5..+7: Ressonância Translúcida Viva — partículas e fios geométricos mais presentes, arma sempre visível
                float t = (lv - 5) / 2f; // 0 (+5), 0.5 (+6), 1 (+7)
                GetPaletteForLevel(lv, out float tr, out float tg, out float tb, out float sr, out float sg, out float sb, out float blend);
                return new WeaponEnchantGlowSpec
                {
                    EnhanceLevel = lv,
                    Stage = WeaponEnchantGlowStage.Vibrant,
                    IsGlowVisible = true,
                    BaseEmission = Lerp(0.82f, 1.06f, t),
                    BaseAlpha = Lerp(0.20f, 0.25f, t),
                    SheathWidthMultiplier = Lerp(1.16f, 1.24f, t),
                    SheathFresnelPower = Lerp(3.15f, 2.95f, t),
                    BladeSurfaceEmission = Lerp(0.28f, 0.42f, t),
                    HasBladeParticles = true,
                    ParticleRate = Lerp(13.5f, 21.0f, t),
                    HasGeometricFilaments = true,
                    GeometricFilamentRate = Lerp(8.2f, 12.2f, t),
                    GeometricFilamentLength = Lerp(0.26f, 0.31f, t),
                    HasOrbitingSparks = true,
                    OrbitSparkRate = Lerp(5.2f, 9.6f, t),
                    ParticleSize = Lerp(0.040f, 0.048f, t),
                    ParticleRiseSpeed = Lerp(0.32f, 0.42f, t),
                    HasPermanentHiltRing = false,
                    LightIntensity = Lerp(0.34f, 0.48f, t),
                    LightRange = Lerp(1.36f, 1.62f, t),
                    TintR = tr,
                    TintG = tg,
                    TintB = tb,
                    SecondaryR = sr,
                    SecondaryG = sg,
                    SecondaryB = sb,
                    TintBlendWeight = blend,
                    ShortLabelPt = lv == 7
                        ? "Fulgor Translúcido (+7 · Fios Solares)"
                        : $"Ressonância Suave (+{lv} · Filigrana)"
                };
            }

            // +8..+17 (++): Transcendental (+8..+11) → Estelar (+12..+13) → Suprema Cósmica (+14..+17)
            // Mesmo no máximo (+17), BaseAlpha <= 0.34 e BladeSurfaceEmission <= 0.72 para a arma nunca sumir no brilho!
            float hi = Clamp01((lv - 8) / 3f);        // 0 (+8) .. 1 (+11)
            float supra = lv > 11 ? Clamp01((lv - 11) / 6f) : 0f; // 0 (+11) .. 1 (+17)
            GetPaletteForLevel(lv, out float r, out float g, out float b, out float s2r, out float s2g, out float s2b, out float weight);
            return new WeaponEnchantGlowSpec
            {
                EnhanceLevel = lv,
                Stage = WeaponEnchantGlowStage.Transcendent,
                IsGlowVisible = true,
                BaseEmission = Lerp(1.16f, 1.38f, hi) + supra * 0.27f,
                BaseAlpha = Lerp(0.265f, 0.300f, hi) + supra * 0.040f,
                SheathWidthMultiplier = Lerp(1.27f, 1.36f, hi) + supra * 0.12f,
                SheathFresnelPower = Lerp(2.88f, 2.74f, hi) - supra * 0.10f,
                BladeSurfaceEmission = Lerp(0.47f, 0.58f, hi) + supra * 0.14f,
                HasBladeParticles = true,
                ParticleRate = Lerp(25.0f, 35.0f, hi) + supra * 17.0f,
                HasGeometricFilaments = true,
                GeometricFilamentRate = Lerp(14.0f, 18.5f, hi) + supra * 6.5f,
                GeometricFilamentLength = Lerp(0.33f, 0.38f, hi) + supra * 0.06f,
                HasOrbitingSparks = true,
                OrbitSparkRate = Lerp(12.0f, 19.0f, hi) + supra * 9.0f,
                ParticleSize = Lerp(0.052f, 0.060f, hi) + supra * 0.010f,
                ParticleRiseSpeed = Lerp(0.46f, 0.56f, hi) + supra * 0.14f,
                HasPermanentHiltRing = true,
                LightIntensity = Lerp(0.54f, 0.66f, hi) + supra * 0.12f,
                LightRange = Lerp(1.72f, 1.94f, hi) + supra * 0.22f,
                TintR = r,
                TintG = g,
                TintB = b,
                SecondaryR = s2r,
                SecondaryG = s2g,
                SecondaryB = s2b,
                TintBlendWeight = weight,
                ShortLabelPt = lv >= 14
                    ? $"Suprema Cósmica (+{lv} ✦)"
                    : (lv >= 10 ? $"Divina Translúcida (+{lv} ★)" : $"Lendária Translúcida (+{lv})")
            };
        }

        /// <summary>
        /// Calcula a escala local (X=largura, Y=comprimento ao longo da lâmina, Z=espessura) da filigrana geométrica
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

            // Folga delicada (~22-28% fora da lâmina) para os fios geométricos orbitarem a arma sem formar cone gigante
            float targetHalfW = halfW * 1.24f + 0.014f;
            float targetHalfD = halfD * 1.28f + 0.014f;

            if (usesShardSpikeMesh)
            {
                scaleX = Clamp(targetHalfW / ShardSpikeHalfWidth, 0.24f, 1.55f);
                scaleY = Clamp((safeLen * 1.04f) / ShardSpikeLength, 0.24f, 2.50f);
                scaleZ = Clamp(targetHalfD / ShardSpikeHalfDepth, 0.24f, 1.55f);
            }
            else
            {
                // Fallback Capsule Unity padrão: raio = 0.5, altura total = 2.0
                scaleX = Clamp(targetHalfW / 0.5f, 0.14f, 0.85f);
                scaleY = Clamp((safeLen * 1.04f) / 2.0f, 0.16f, 1.80f);
                scaleZ = Clamp(targetHalfD / 0.5f, 0.14f, 0.85f);
            }
        }

        private static void GetPaletteForLevel(
            int lv,
            out float tr, out float tg, out float tb,
            out float sr, out float sg, out float sb,
            out float blend)
        {
            if (lv <= 1)
            {
                // +1: Brisa Prata-Ciano bem leve e delicada (preserva totalmente o visual da arma)
                tr = 0.62f; tg = 0.92f; tb = 1.00f;
                sr = 0.84f; sg = 0.96f; sb = 1.00f;
                blend = 0.22f;
                return;
            }
            if (lv == 2)
            {
                // +2: Ciano Éter suave
                tr = 0.36f; tg = 0.90f; tb = 1.00f;
                sr = 0.74f; sg = 0.98f; sb = 1.00f;
                blend = 0.34f;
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
