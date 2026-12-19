using System;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// Formas reutilizáveis do motor de chamas volumétricas AAA (rastro em lâmina, ignição de arma,
    /// onda em arco, anel orbital, aura de chefe/buff e esteira de dash/projétil).
    /// Projetado para ser reaproveitado em classes, chefes, armas encantadas, portais e habilidades futuras.
    /// </summary>
    public enum VolumetricFlameShape
    {
        /// <summary>Onda crescente larga e afiada que acompanha o arco de corte da arma no ar.</summary>
        CrescentSlash = 0,
        /// <summary>Fogo contínuo envolvendo a lâmina física 3D antes e durante magias/golpes.</summary>
        BladeSheath = 1,
        /// <summary>Anel/onda circular de chamas no chão ou em torno do personagem (AoE / postura / escudo).</summary>
        OrbitalRing = 2,
        /// <summary>Coroa/flare volumétrico radial para ativações, despertos e fases de chefe.</summary>
        AuraFlare = 3,
        /// <summary>Esteira contínua de chamas incandescentes para dashes, investidas, montarias ou naves.</summary>
        TrailWake = 4
    }

    /// <summary>
    /// Paleta e parâmetros físicos/visuais reutilizáveis do efeito de chama volumétrica com borda
    /// cortante incandescente, estrias luminosas radiais e corpo de fogo saturado HDR.
    /// 100% puro C# (PlanetDiscover.Core) para uso em regras, catálogos UI-UX e testes EditMode.
    /// </summary>
    public readonly struct VolumetricFlamePalette
    {
        public readonly string Id;
        public readonly string LabelPt;
        public readonly string LabelEn;
        public readonly VolumetricFlameShape DefaultShape;

        // Núcleo/fio cortante incandescente (borda externa branca/quente que gera bloom nítido)
        public readonly float CoreR;
        public readonly float CoreG;
        public readonly float CoreB;

        // Estrias internas luminosas (veios de plasma/fogo puxados pelo vento do corte)
        public readonly float InnerR;
        public readonly float InnerG;
        public readonly float InnerB;

        // Corpo volumétrico saturado da onda de fogo (cor dominante que identifica a magia/efeito)
        public readonly float OuterR;
        public readonly float OuterG;
        public readonly float OuterB;

        // Geometria e dinâmica do efeito
        public readonly float FlameReachMultiplier;
        public readonly float PreCastIgniteSeconds;
        public readonly float SwingRibbonPersistence;
        public readonly float Intensity;
        public readonly float StriationDensity;
        public readonly float FlameTurbulence;

        public VolumetricFlamePalette(
            string id,
            string labelPt,
            string labelEn,
            VolumetricFlameShape defaultShape,
            float coreR, float coreG, float coreB,
            float innerR, float innerG, float innerB,
            float outerR, float outerG, float outerB,
            float flameReachMultiplier = 1.85f,
            float preCastIgniteSeconds = 0.55f,
            float swingRibbonPersistence = 0.32f,
            float intensity = 1.32f,
            float striationDensity = 1.0f,
            float flameTurbulence = 1.0f)
        {
            Id = id ?? "crimson_ruby";
            LabelPt = labelPt ?? "Chama Carmesim";
            LabelEn = labelEn ?? "Crimson Flame";
            DefaultShape = defaultShape;
            CoreR = Clamp01(coreR);
            CoreG = Clamp01(coreG);
            CoreB = Clamp01(coreB);
            InnerR = Clamp01(innerR);
            InnerG = Clamp01(innerG);
            InnerB = Clamp01(innerB);
            OuterR = Clamp01(outerR);
            OuterG = Clamp01(outerG);
            OuterB = Clamp01(outerB);
            FlameReachMultiplier = Math.Max(1.10f, Math.Min(3.20f, flameReachMultiplier));
            PreCastIgniteSeconds = Math.Max(0.12f, Math.Min(4.00f, preCastIgniteSeconds));
            SwingRibbonPersistence = Math.Max(0.14f, Math.Min(0.85f, swingRibbonPersistence));
            Intensity = Math.Max(0.60f, Math.Min(2.40f, intensity));
            StriationDensity = Math.Max(0.40f, Math.Min(2.20f, striationDensity));
            FlameTurbulence = Math.Max(0.25f, Math.Min(2.00f, flameTurbulence));
        }

        public string OuterHex => ToHex(OuterR, OuterG, OuterB);
        public string InnerHex => ToHex(InnerR, InnerG, InnerB);
        public string CoreHex => ToHex(CoreR, CoreG, CoreB);

        /// <summary>Cria uma variação desta paleta ajustando forma, alcance, persistência ou intensidade.</summary>
        public VolumetricFlamePalette WithTuning(
            string overrideId = null,
            VolumetricFlameShape? shape = null,
            float? reachMultiplier = null,
            float? preCastSeconds = null,
            float? persistence = null,
            float? intensity = null,
            float? striationDensity = null,
            float? turbulence = null)
        {
            return new VolumetricFlamePalette(
                overrideId ?? Id,
                LabelPt,
                LabelEn,
                shape ?? DefaultShape,
                CoreR, CoreG, CoreB,
                InnerR, InnerG, InnerB,
                OuterR, OuterG, OuterB,
                reachMultiplier ?? FlameReachMultiplier,
                preCastSeconds ?? PreCastIgniteSeconds,
                persistence ?? SwingRibbonPersistence,
                intensity ?? Intensity,
                striationDensity ?? StriationDensity,
                turbulence ?? FlameTurbulence);
        }

        /// <summary>Distância euclidiana RGB combinada (Outer 75% + Inner 25%) para auditar distinção cromática.</summary>
        public static float ComputePerceptualDistance(VolumetricFlamePalette a, VolumetricFlamePalette b)
        {
            float dOuter = (float)Math.Sqrt(
                (a.OuterR - b.OuterR) * (a.OuterR - b.OuterR) +
                (a.OuterG - b.OuterG) * (a.OuterG - b.OuterG) +
                (a.OuterB - b.OuterB) * (a.OuterB - b.OuterB));
            float dInner = (float)Math.Sqrt(
                (a.InnerR - b.InnerR) * (a.InnerR - b.InnerR) +
                (a.InnerG - b.InnerG) * (a.InnerG - b.InnerG) +
                (a.InnerB - b.InnerB) * (a.InnerB - b.InnerB));
            return dOuter * 0.75f + dInner * 0.25f;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        private static string ToHex(float r, float g, float b)
        {
            int ri = (int)Math.Round(Clamp01(r) * 255f);
            int gi = (int)Math.Round(Clamp01(g) * 255f);
            int bi = (int)Math.Round(Clamp01(b) * 255f);
            return $"#{ri:X2}{gi:X2}{bi:X2}";
        }
    }

    /// <summary>
    /// Biblioteca central de paletas de chama volumétrica reutilizável em todo o jogo
    /// (Samurai, chefes, dashes, auras de armas, portais, escudos e eventos futuros).
    /// </summary>
    public static class VolumetricFlamePresets
    {
        /// <summary>Chama Carmesim-Rubi (referência visual oficial: borda branca-rosa incandescente + onda vermelha profunda).</summary>
        public static readonly VolumetricFlamePalette CrimsonRuby = new VolumetricFlamePalette(
            id: "flame_crimson_ruby",
            labelPt: "Chama Carmesim-Rubi",
            labelEn: "Crimson Ruby Flame",
            defaultShape: VolumetricFlameShape.CrescentSlash,
            coreR: 1.00f, coreG: 0.94f, coreB: 0.96f,
            innerR: 1.00f, innerG: 0.26f, innerB: 0.47f,
            outerR: 0.91f, outerG: 0.03f, outerB: 0.16f,
            flameReachMultiplier: 1.92f,
            preCastIgniteSeconds: 0.55f,
            swingRibbonPersistence: 0.34f,
            intensity: 1.42f,
            striationDensity: 1.15f,
            flameTurbulence: 1.05f);

        /// <summary>Chama Ciano-Cristal elétrica (lâmina de quartzo azul-turquesa incandescente).</summary>
        public static readonly VolumetricFlamePalette CrystalCyan = new VolumetricFlamePalette(
            id: "flame_crystal_cyan",
            labelPt: "Chama Ciano-Cristal",
            labelEn: "Crystal Cyan Flame",
            defaultShape: VolumetricFlameShape.CrescentSlash,
            coreR: 0.94f, coreG: 1.00f, coreB: 1.00f,
            innerR: 0.42f, innerG: 0.96f, innerB: 1.00f,
            outerR: 0.00f, outerG: 0.78f, outerB: 1.00f,
            flameReachMultiplier: 1.88f,
            preCastIgniteSeconds: 0.45f,
            swingRibbonPersistence: 0.32f,
            intensity: 1.38f,
            striationDensity: 1.10f,
            flameTurbulence: 0.95f);

        /// <summary>Chama Esmeralda-Jade (vento úmido e lâmina espiritual verde-esmeralda).</summary>
        public static readonly VolumetricFlamePalette EmeraldJade = new VolumetricFlamePalette(
            id: "flame_emerald_jade",
            labelPt: "Chama Esmeralda-Jade",
            labelEn: "Emerald Jade Flame",
            defaultShape: VolumetricFlameShape.OrbitalRing,
            coreR: 0.92f, coreG: 1.00f, coreB: 0.95f,
            innerR: 0.38f, innerG: 1.00f, innerB: 0.68f,
            outerR: 0.00f, outerG: 0.85f, outerB: 0.42f,
            flameReachMultiplier: 1.78f,
            preCastIgniteSeconds: 0.55f,
            swingRibbonPersistence: 0.34f,
            intensity: 1.32f,
            striationDensity: 0.95f,
            flameTurbulence: 1.00f);

        /// <summary>Chama Safira-Índigo imperial (azul cobalto profundo para guardas, escudos e selos).</summary>
        public static readonly VolumetricFlamePalette ImperialSapphire = new VolumetricFlamePalette(
            id: "flame_imperial_sapphire",
            labelPt: "Chama Safira-Imperial",
            labelEn: "Imperial Sapphire Flame",
            defaultShape: VolumetricFlameShape.AuraFlare,
            coreR: 0.93f, coreG: 0.95f, coreB: 1.00f,
            innerR: 0.45f, innerG: 0.62f, innerB: 1.00f,
            outerR: 0.14f, outerG: 0.28f, outerB: 1.00f,
            flameReachMultiplier: 1.74f,
            preCastIgniteSeconds: 0.60f,
            swingRibbonPersistence: 0.35f,
            intensity: 1.34f,
            striationDensity: 0.92f,
            flameTurbulence: 0.88f);

        /// <summary>Chama Ouro-Solar fundida (corte sísmico dourado-âmbar de altíssima energia).</summary>
        public static readonly VolumetricFlamePalette SolarGold = new VolumetricFlamePalette(
            id: "flame_solar_gold",
            labelPt: "Chama Ouro-Solar",
            labelEn: "Solar Gold Flame",
            defaultShape: VolumetricFlameShape.CrescentSlash,
            coreR: 1.00f, coreG: 0.99f, coreB: 0.90f,
            innerR: 1.00f, innerG: 0.90f, innerB: 0.34f,
            outerR: 1.00f, outerG: 0.66f, outerB: 0.00f,
            flameReachMultiplier: 2.02f,
            preCastIgniteSeconds: 0.60f,
            swingRibbonPersistence: 0.36f,
            intensity: 1.46f,
            striationDensity: 1.20f,
            flameTurbulence: 1.08f);

        /// <summary>Chama Gelo-Prata glacial (frio absoluto prateado-celeste com núcleo branco puro).</summary>
        public static readonly VolumetricFlamePalette GlacialSilver = new VolumetricFlamePalette(
            id: "flame_glacial_silver",
            labelPt: "Chama Gelo-Prata",
            labelEn: "Glacial Silver Flame",
            defaultShape: VolumetricFlameShape.CrescentSlash,
            coreR: 1.00f, coreG: 1.00f, coreB: 1.00f,
            innerR: 0.86f, innerG: 0.97f, innerB: 1.00f,
            outerR: 0.56f, outerG: 0.85f, outerB: 1.00f,
            flameReachMultiplier: 1.94f,
            preCastIgniteSeconds: 0.55f,
            swingRibbonPersistence: 0.33f,
            intensity: 1.40f,
            striationDensity: 1.25f,
            flameTurbulence: 0.82f);

        /// <summary>Chama Violeta-Ametista espectral (energia dimensional roxa intensa).</summary>
        public static readonly VolumetricFlamePalette PhantomAmethyst = new VolumetricFlamePalette(
            id: "flame_phantom_amethyst",
            labelPt: "Chama Violeta-Ametista",
            labelEn: "Phantom Amethyst Flame",
            defaultShape: VolumetricFlameShape.TrailWake,
            coreR: 0.99f, coreG: 0.93f, coreB: 1.00f,
            innerR: 0.85f, innerG: 0.45f, innerB: 1.00f,
            outerR: 0.58f, outerG: 0.09f, outerB: 1.00f,
            flameReachMultiplier: 1.96f,
            preCastIgniteSeconds: 0.55f,
            swingRibbonPersistence: 0.35f,
            intensity: 1.44f,
            striationDensity: 1.18f,
            flameTurbulence: 1.15f);

        /// <summary>Chama Fênix-Solar Suprema (fogo laranja-escarlate vulcânico com núcleo branco-dourado para Ultimates).</summary>
        public static readonly VolumetricFlamePalette PhoenixSupreme = new VolumetricFlamePalette(
            id: "flame_phoenix_supreme",
            labelPt: "Chama Fênix-Suprema",
            labelEn: "Supreme Phoenix Flame",
            defaultShape: VolumetricFlameShape.CrescentSlash,
            coreR: 1.00f, coreG: 0.99f, coreB: 0.92f,
            innerR: 1.00f, innerG: 0.62f, innerB: 0.14f,
            outerR: 1.00f, outerG: 0.24f, outerB: 0.00f,
            flameReachMultiplier: 2.22f,
            preCastIgniteSeconds: 0.85f,
            swingRibbonPersistence: 0.42f,
            intensity: 1.62f,
            striationDensity: 1.32f,
            flameTurbulence: 1.22f);

        /// <summary>Chama Rosa-Astral (magenta estelar pronta para reuso em classes cósmicas, portais e chefes).</summary>
        public static readonly VolumetricFlamePalette AstralMagenta = new VolumetricFlamePalette(
            id: "flame_astral_magenta",
            labelPt: "Chama Rosa-Astral",
            labelEn: "Astral Magenta Flame",
            defaultShape: VolumetricFlameShape.AuraFlare,
            coreR: 1.00f, coreG: 0.94f, coreB: 0.99f,
            innerR: 1.00f, innerG: 0.44f, innerB: 0.86f,
            outerR: 0.92f, outerG: 0.06f, outerB: 0.64f,
            flameReachMultiplier: 1.88f,
            preCastIgniteSeconds: 0.55f,
            swingRibbonPersistence: 0.34f,
            intensity: 1.40f,
            striationDensity: 1.12f,
            flameTurbulence: 1.06f);

        /// <summary>Chama do Vazio-Obsidiana (chama abissal roxo-escura com fio elétrico branco-violeta para chefes do Vazio).</summary>
        public static readonly VolumetricFlamePalette VoidObsidian = new VolumetricFlamePalette(
            id: "flame_void_obsidian",
            labelPt: "Chama Vazio-Obsidiana",
            labelEn: "Void Obsidian Flame",
            defaultShape: VolumetricFlameShape.CrescentSlash,
            coreR: 0.96f, coreG: 0.90f, coreB: 1.00f,
            innerR: 0.56f, innerG: 0.16f, innerB: 0.92f,
            outerR: 0.22f, outerG: 0.02f, outerB: 0.44f,
            flameReachMultiplier: 2.08f,
            preCastIgniteSeconds: 0.70f,
            swingRibbonPersistence: 0.38f,
            intensity: 1.48f,
            striationDensity: 1.25f,
            flameTurbulence: 1.20f);

        public static readonly VolumetricFlamePalette[] AllPresets =
        {
            CrimsonRuby,
            CrystalCyan,
            EmeraldJade,
            ImperialSapphire,
            SolarGold,
            GlacialSilver,
            PhantomAmethyst,
            PhoenixSupreme,
            AstralMagenta,
            VoidObsidian
        };

        /// <summary>Resolve uma paleta de chama pelo elemento canônico do combate (útil para reuso universal em qualquer skill/chefe).</summary>
        public static VolumetricFlamePalette ResolveForElement(ElementType element)
        {
            switch (element)
            {
                case ElementType.Fire:      return PhoenixSupreme;
                case ElementType.Ice:       return GlacialSilver;
                case ElementType.Lightning: return SolarGold;
                case ElementType.Wind:      return EmeraldJade;
                case ElementType.Water:     return CrystalCyan;
                case ElementType.Earth:     return SolarGold;
                case ElementType.Light:     return ImperialSapphire;
                case ElementType.Dark:      return VoidObsidian;
                default:                    return CrimsonRuby;
            }
        }
    }
}
