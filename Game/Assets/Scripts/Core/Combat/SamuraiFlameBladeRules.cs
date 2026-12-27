using System;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Regras puras (Core) do sistema de Chamas na Espada & Onda Cortante Volumétrica da classe Samurai
    /// (Ronin de Cristal — <c>ronin_cristal</c>):
    /// - Antes de soltar cada magia (cast wind-up / carga) e ao desferir golpes básicos ou skills,
    ///   a espada do Samurai pega fogo vivo.
    /// - Cada uma das 8 magias/skills do Samurai (<c>ron_*</c>) acende a arma e varre a onda de corte
    ///   em uma COR EXCLUSIVA e inconfundível (8 matizes distintos ao redor do espectro cromático).
    /// - Construído sobre o motor reutilizável <see cref="VolumetricFlamePalette"/> / <see cref="VolumetricFlamePresets"/>.
    /// </summary>
    public static class SamuraiFlameBladeRules
    {
        public const string SamuraiClassId = "ronin_cristal";
        public const string SamuraiSkillPrefix = "ron_";

        /// <summary>Lista oficial das 8 habilidades canônicas do Samurai (Ronin de Cristal).</summary>
        public static readonly string[] AllSamuraiSkillIds =
        {
            "ron_ashura",          // 1. Corte Ashura          -> Chama Ciano-Cristal
            "ron_murasame",        // 2. Lâmina Murasame       -> Chama Esmeralda-Jade
            "ron_kiyomori",        // 3. Postura Kiyomori      -> Chama Safira-Imperial
            "ron_kiku",            // 4. Fenda Kiku-Ichimonji  -> Chama Ouro-Solar
            "ron_cryo_iaido",      // 5. Iaido Glacial         -> Chama Gelo-Prata
            "ron_muramasa",        // 6. Sussurro de Muramasa  -> Chama Carmesim-Rubi (referência oficial!)
            "ron_phantom_zanshin", // 7. Zanshin Espectral     -> Chama Violeta-Ametista
            "ron_masamune"         // 8. Ascensão Masamune     -> Chama Fênix-Suprema (Ultimate)
        };

        /// <summary>Retorna true se o ID de classe corresponde ao Samurai (Ronin de Cristal).</summary>
        public static bool IsSamuraiClass(string arcanaClassId)
        {
            if (string.IsNullOrWhiteSpace(arcanaClassId)) return false;
            string s = arcanaClassId.Trim();
            return string.Equals(s, SamuraiClassId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(s, "samurai", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Retorna true se a habilidade pertence ao repertório do Samurai (<c>ron_*</c>).</summary>
        public static bool IsSamuraiSkill(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId)) return false;
            return skillId.Trim().StartsWith(SamuraiSkillPrefix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Retorna true quando o efeito de espada flamejante + onda volumétrica Samurai deve ser acionado:
        /// sempre para a classe Samurai (em golpes básicos ou qualquer magia) OU quando qualquer personagem
        /// multiclasse usa uma skill do Samurai (<c>ron_*</c>).
        /// </summary>
        public static bool ShouldUseSamuraiFlame(string arcanaClassId, string skillId = null)
        {
            return IsSamuraiClass(arcanaClassId) || IsSamuraiSkill(skillId);
        }

        /// <summary>
        /// Resolve a paleta exclusiva de fogo da espada para cada uma das 8 skills do Samurai.
        /// Cada skill tem uma cor distinta garantida!
        /// </summary>
        public static VolumetricFlamePalette ResolveForSkill(string skillId)
        {
            string id = (skillId ?? string.Empty).Trim().ToLowerInvariant();
            switch (id)
            {
                case "ron_ashura":
                    return VolumetricFlamePresets.CrystalCyan.WithTuning(
                        overrideId: "ron_ashura",
                        shape: VolumetricFlameShape.CrescentSlash,
                        reachMultiplier: 1.90f,
                        preCastSeconds: 0.45f,
                        persistence: 0.33f,
                        intensity: 1.40f);

                case "ron_murasame":
                    return VolumetricFlamePresets.EmeraldJade.WithTuning(
                        overrideId: "ron_murasame",
                        shape: VolumetricFlameShape.OrbitalRing,
                        reachMultiplier: 1.82f,
                        preCastSeconds: 0.55f,
                        persistence: 0.35f,
                        intensity: 1.35f);

                case "ron_kiyomori":
                    return VolumetricFlamePresets.ImperialSapphire.WithTuning(
                        overrideId: "ron_kiyomori",
                        shape: VolumetricFlameShape.AuraFlare,
                        reachMultiplier: 1.76f,
                        preCastSeconds: 0.60f,
                        persistence: 0.36f,
                        intensity: 1.36f);

                case "ron_kiku":
                    return VolumetricFlamePresets.SolarGold.WithTuning(
                        overrideId: "ron_kiku",
                        shape: VolumetricFlameShape.CrescentSlash,
                        reachMultiplier: 2.06f,
                        preCastSeconds: 0.60f,
                        persistence: 0.36f,
                        intensity: 1.48f);

                case "ron_cryo_iaido":
                    return VolumetricFlamePresets.GlacialSilver.WithTuning(
                        overrideId: "ron_cryo_iaido",
                        shape: VolumetricFlameShape.CrescentSlash,
                        reachMultiplier: 1.96f,
                        preCastSeconds: 0.58f,
                        persistence: 0.34f,
                        intensity: 1.42f);

                case "ron_muramasa":
                    return VolumetricFlamePresets.CrimsonRuby.WithTuning(
                        overrideId: "ron_muramasa",
                        shape: VolumetricFlameShape.CrescentSlash,
                        reachMultiplier: 2.04f,
                        preCastSeconds: 0.62f,
                        persistence: 0.37f,
                        intensity: 1.50f);

                case "ron_phantom_zanshin":
                    return VolumetricFlamePresets.PhantomAmethyst.WithTuning(
                        overrideId: "ron_phantom_zanshin",
                        shape: VolumetricFlameShape.TrailWake,
                        reachMultiplier: 2.00f,
                        preCastSeconds: 0.58f,
                        persistence: 0.36f,
                        intensity: 1.46f);

                case "ron_masamune":
                    return VolumetricFlamePresets.PhoenixSupreme.WithTuning(
                        overrideId: "ron_masamune",
                        shape: VolumetricFlameShape.CrescentSlash,
                        reachMultiplier: 2.28f,
                        preCastSeconds: 0.90f,
                        persistence: 0.44f,
                        intensity: 1.68f);

                default:
                    // Fallback para skills de subclasse usadas enquanto estiver na classe Samurai:
                    // usa a chama carmesim-rubi assinatura do Samurai (ou varia por hash se quiser expandir).
                    return VolumetricFlamePresets.CrimsonRuby.WithTuning(
                        overrideId: string.IsNullOrEmpty(id) ? "samurai_skill" : id,
                        shape: VolumetricFlameShape.CrescentSlash,
                        reachMultiplier: 1.92f,
                        preCastSeconds: 0.52f,
                        persistence: 0.34f,
                        intensity: 1.42f);
            }
        }

        /// <summary>
        /// Resolve a chama carmesim-rubi assinatura do Samurai (referência visual oficial) para os 4 tempos do combo básico,
        /// intensificando alcance e brilho até o finalizador (step 3).
        /// </summary>
        public static VolumetricFlamePalette ResolveForBasicStrike(int comboStep)
        {
            int step = comboStep < 0 ? 0 : (comboStep % AttackTimingRules.BasicAttackChainLength);
            switch (step)
            {
                case 0:
                    return VolumetricFlamePresets.CrimsonRuby.WithTuning(
                        overrideId: "samurai_basic_1",
                        shape: VolumetricFlameShape.CrescentSlash,
                        reachMultiplier: 1.72f,
                        preCastSeconds: 0.30f,
                        persistence: 0.28f,
                        intensity: 1.28f);
                case 1:
                    return VolumetricFlamePresets.CrimsonRuby.WithTuning(
                        overrideId: "samurai_basic_2",
                        shape: VolumetricFlameShape.CrescentSlash,
                        reachMultiplier: 1.88f,
                        preCastSeconds: 0.34f,
                        persistence: 0.31f,
                        intensity: 1.38f);
                case 2:
                    return VolumetricFlamePresets.CrimsonRuby.WithTuning(
                        overrideId: "samurai_basic_3",
                        shape: VolumetricFlameShape.CrescentSlash,
                        reachMultiplier: 2.05f,
                        preCastSeconds: 0.38f,
                        persistence: 0.34f,
                        intensity: 1.48f);
                default:
                    return VolumetricFlamePresets.CrimsonRuby.WithTuning(
                        overrideId: "samurai_basic_4",
                        shape: VolumetricFlameShape.CrescentSlash,
                        reachMultiplier: 2.22f,
                        preCastSeconds: 0.44f,
                        persistence: 0.39f,
                        intensity: 1.62f);
            }
        }

        /// <summary>
        /// Calcula a duração total recomendada de ignição da espada antes e durante a soltura da skill,
        /// garantindo que a arma já esteja pegando fogo ANTES do golpe/magia sair.
        /// </summary>
        public static float ComputePreCastIgniteDuration(VolumetricFlamePalette palette, float castSeconds)
        {
            float baseCast = castSeconds > 0.01f ? castSeconds : palette.PreCastIgniteSeconds;
            return Math.Max(0.45f, baseCast + 0.65f);
        }
    }
}
