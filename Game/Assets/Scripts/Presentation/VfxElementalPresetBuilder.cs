using System;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    public enum ElementalVfxPresetSchool
    {
        StormLightning = 0,
        FirePlasma = 1,
        IceCrystal = 2,
        PoisonAcid = 3,
        VoidGravity = 4,
        QuantumTime = 5,
        LightAnu = 6,
        KineticBlade = 7
    }

    /// <summary>
    /// Fase 4B — Construtor de 8 Presets Compostos AAA para Escalar Automaticamente às 195 Skills Ativas
    /// (22 Classes Arcanas + 10 Heróis Lendários + Núcleo Primordial):
    /// - Adiciona luz dinâmica real sem sombra (VfxDynamicLightPool) calibrada por escola;
    /// - Dispara Muzzle Charge + Raios Fractais / Speed Streaks / Sky Strikes nos padrões compatíveis;
    /// - Garante impacto físico e leitura instantânea em TODA skill do catálogo mantendo 60+ FPS!
    /// </summary>
    public static class VfxElementalPresetBuilder
    {
        public static ElementalVfxPresetSchool ResolveSchool(SkillChoreographySpec spec)
        {
            if (spec == null) return ElementalVfxPresetSchool.KineticBlade;
            string pat = spec.VfxPattern.ToString().ToLowerInvariant();
            string id = (spec.SkillId ?? "").ToLowerInvariant();
            string combined = pat + "_" + id;

            if (combined.Contains("storm") || combined.Contains("thunder") || combined.Contains("lightning") || combined.Contains("volt") || combined.Contains("shock") || combined.Contains("arc"))
                return ElementalVfxPresetSchool.StormLightning;
            if (combined.Contains("chrono") || combined.Contains("quantum") || combined.Contains("time") || combined.Contains("stasis") || combined.Contains("rollback") || combined.Contains("retro"))
                return ElementalVfxPresetSchool.QuantumTime;
            if (combined.Contains("fire") || combined.Contains("flame") || combined.Contains("pyro") || combined.Contains("burn") || combined.Contains("flare") || combined.Contains("meteor") || combined.Contains("plasma"))
                return ElementalVfxPresetSchool.FirePlasma;
            if (combined.Contains("ice") || combined.Contains("frost") || combined.Contains("cryo") || combined.Contains("bliz") || combined.Contains("glac"))
                return ElementalVfxPresetSchool.IceCrystal;
            if (combined.Contains("poison") || combined.Contains("venom") || combined.Contains("toxin") || combined.Contains("acid") || combined.Contains("bio") || combined.Contains("plague") || combined.Contains("pollen") || combined.Contains("regen") || combined.Contains("jade"))
                return ElementalVfxPresetSchool.PoisonAcid;
            if (combined.Contains("void") || combined.Contains("dark") || combined.Contains("abyss") || combined.Contains("grav") || combined.Contains("shadow") || combined.Contains("doom") || combined.Contains("singul"))
                return ElementalVfxPresetSchool.VoidGravity;
            if (combined.Contains("light") || combined.Contains("holy") || combined.Contains("solar") || combined.Contains("heal") || combined.Contains("anu") || combined.Contains("aegis") || combined.Contains("divin"))
                return ElementalVfxPresetSchool.LightAnu;

            return ElementalVfxPresetSchool.KineticBlade;
        }

        public static Color GetPresetLightColor(ElementalVfxPresetSchool school)
        {
            switch (school)
            {
                case ElementalVfxPresetSchool.StormLightning: return new Color(0.45f, 0.72f, 1.00f);
                case ElementalVfxPresetSchool.FirePlasma: return new Color(1.00f, 0.44f, 0.14f);
                case ElementalVfxPresetSchool.IceCrystal: return new Color(0.54f, 0.92f, 1.00f);
                case ElementalVfxPresetSchool.PoisonAcid: return new Color(0.48f, 1.00f, 0.28f);
                case ElementalVfxPresetSchool.VoidGravity: return new Color(0.68f, 0.28f, 1.00f);
                case ElementalVfxPresetSchool.QuantumTime: return new Color(0.36f, 0.84f, 1.00f);
                case ElementalVfxPresetSchool.LightAnu: return new Color(1.00f, 0.90f, 0.56f);
                default: return new Color(0.95f, 0.86f, 0.68f);
            }
        }

        /// <summary>
        /// Enriquece qualquer uma das 236 coreografias de skill com iluminação dinâmica leve + acentos PoE2 por escola.
        /// </summary>
        public static void ApplyDesktopPresetEnhancement(SkillChoreographySpec spec, Vector3 muzzleOrCasterPos, Vector3 targetPos)
        {
            if (spec == null) return;
            var school = ResolveSchool(spec);
            Color lightCol = GetPresetLightColor(school);
            float scale = Mathf.Clamp(spec.Scale, 0.75f, 2.0f);

            VfxDynamicLightPool.SpawnFlashLight(
                targetPos,
                lightCol,
                peakIntensity: 8.5f * scale,
                range: 6.8f * scale,
                duration: 0.30f);

            switch (school)
            {
                case ElementalVfxPresetSchool.StormLightning:
                    if (scale >= 1.25f)
                        ProceduralFractalLightningRenderer.SpawnSkyStrike(targetPos, lightCol, skyHeight: 15f, subBranches: 3, duration: 0.30f);
                    else
                        ProceduralFractalLightningRenderer.SpawnChainArc(muzzleOrCasterPos, targetPos + Vector3.up * 0.95f, lightCol, subBranches: 2, width: 0.18f, duration: 0.24f);
                    break;

                case ElementalVfxPresetSchool.VoidGravity:
                case ElementalVfxPresetSchool.QuantumTime:
                    ProceduralFractalLightningRenderer.SpawnRadialImpactStreaks(targetPos, 3.2f * scale, lightCol, streakCount: 8, duration: 0.28f);
                    break;

                case ElementalVfxPresetSchool.FirePlasma:
                case ElementalVfxPresetSchool.LightAnu:
                    if (scale >= 1.2f)
                        ProceduralFractalLightningRenderer.SpawnRadialImpactStreaks(targetPos, 3.6f * scale, lightCol, streakCount: 10, duration: 0.26f);
                    break;
            }
        }
    }
}
