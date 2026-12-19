using System;

namespace PlanetDiscover.Core.World
{
    /// <summary>
    /// Temas atmosféricos suaves e etéreos para névoas fluidas e partículas leves em volta de
    /// marcos 3D compatíveis (monólitos, altares de cristal, portais, pilares antigos, santuários e relíquias).
    /// Projetado com cores leves/pasteis e baixa opacidade para valorizar o asset 3D sem nunca encobri-lo.
    /// </summary>
    public enum EtherealMistTheme
    {
        /// <summary>Assinatura de monólito rubro-etério: névoa rosada-carmesim macia + bruma azul-lavanda + pétalas coral/ouro.</summary>
        CrimsonMonolith = 0,
        /// <summary>Monólitos de Checkpoint: névoa celeste-lavanda serena que ganha calor coral-dourado ao ativar.</summary>
        MonolithSanctuary = 1,
        /// <summary>Altares dos Cristais do Destino: névoa pastel harmonizada à cor do cristal + poeira estelar.</summary>
        CrystalDestiny = 2,
        /// <summary>Portais Cósmicos e Astrais: véu índigo-lavanda e ciano gelo flutuando ao redor do arco de pedra.</summary>
        CosmicPortal = 3,
        /// <summary>Pilares de Enigma e Pedestais de Chaves: bruma antiga discreta reagindo ao estado rúnico.</summary>
        AncientPillar = 4,
        /// <summary>Santuários Botânicos / Selva Vyr: névoa sálvia-esmeralda e pólen bioluminescente dourado-menta.</summary>
        EmeraldGrove = 5,
        /// <summary>Relíquias Douradas / Núcleo do Pêndulo / Cristal Cinético: bruma champanhe-ouro e faíscas leves.</summary>
        SolarGoldRelic = 6,
        /// <summary>Altares Temporais / Nó-Zero / Miragem de Vidro / Sonhos: névoa lilás-ametista e prata-celeste.</summary>
        TemporalAmethyst = 7
    }

    /// <summary>
    /// Especificação pura (Core) de paleta suave, escala de halo e orçamento leve de partículas
    /// para <c>EtherealAssetMistAuraController</c>.
    /// </summary>
    public readonly struct EtherealMistPalette
    {
        public readonly EtherealMistTheme Theme;
        public readonly string LabelPt;

        // Névoa primária (próxima à base e núcleo do asset — alpha baixo para transparência sedosa!)
        public readonly float PrimaryMistR;
        public readonly float PrimaryMistG;
        public readonly float PrimaryMistB;
        public readonly float PrimaryMistAlpha;

        // Névoa secundária (flancos superiores e aura ampla em tom complementar suave)
        public readonly float SecondaryMistR;
        public readonly float SecondaryMistG;
        public readonly float SecondaryMistB;
        public readonly float SecondaryMistAlpha;

        // Partículas flutuantes leves (pétalas/brasas suaves que voam ao redor em halo amplo)
        public readonly float PetalR;
        public readonly float PetalG;
        public readonly float PetalB;

        // Micro-poeira luminosa (motes delicados em suspensão)
        public readonly float MoteR;
        public readonly float MoteG;
        public readonly float MoteB;

        // Geometria e dinâmica suave
        public readonly float HaloRadiusMultiplier;
        public readonly float MistDriftSpeed;
        public readonly float ParticleDriftSpeed;
        public readonly int MaxMistParticles;
        public readonly int MaxFloatingPetals;
        public readonly int MaxMicroMotes;
        public readonly float CullDistanceMeters;

        public EtherealMistPalette(
            EtherealMistTheme theme,
            string labelPt,
            float primaryMistR, float primaryMistG, float primaryMistB, float primaryMistAlpha,
            float secondaryMistR, float secondaryMistG, float secondaryMistB, float secondaryMistAlpha,
            float petalR, float petalG, float petalB,
            float moteR, float moteG, float moteB,
            float haloRadiusMultiplier = 2.15f,
            float mistDriftSpeed = 0.28f,
            float particleDriftSpeed = 0.34f,
            int maxMistParticles = 24,
            int maxFloatingPetals = 34,
            int maxMicroMotes = 24,
            float cullDistanceMeters = 46f)
        {
            Theme = theme;
            LabelPt = labelPt ?? "Névoa Etérea";
            PrimaryMistR = Clamp01(primaryMistR);
            PrimaryMistG = Clamp01(primaryMistG);
            PrimaryMistB = Clamp01(primaryMistB);
            // Trava rígida AAA: névoa atmosférica SEMPRE sedosa e translúcida (nunca bloco opaco!)
            PrimaryMistAlpha = Math.Max(0.05f, Math.Min(EtherealAssetMistRules.MaxSoftMistAlpha, primaryMistAlpha));

            SecondaryMistR = Clamp01(secondaryMistR);
            SecondaryMistG = Clamp01(secondaryMistG);
            SecondaryMistB = Clamp01(secondaryMistB);
            SecondaryMistAlpha = Math.Max(0.04f, Math.Min(EtherealAssetMistRules.MaxSoftSecondaryAlpha, secondaryMistAlpha));

            PetalR = Clamp01(petalR);
            PetalG = Clamp01(petalG);
            PetalB = Clamp01(petalB);
            MoteR = Clamp01(moteR);
            MoteG = Clamp01(moteG);
            MoteB = Clamp01(moteB);

            HaloRadiusMultiplier = Math.Max(1.30f, Math.Min(3.40f, haloRadiusMultiplier));
            MistDriftSpeed = Math.Max(0.08f, Math.Min(0.85f, mistDriftSpeed));
            ParticleDriftSpeed = Math.Max(0.10f, Math.Min(0.95f, particleDriftSpeed));
            MaxMistParticles = Math.Max(8, Math.Min(42, maxMistParticles));
            MaxFloatingPetals = Math.Max(10, Math.Min(56, maxFloatingPetals));
            MaxMicroMotes = Math.Max(8, Math.Min(40, maxMicroMotes));
            CullDistanceMeters = Math.Max(18f, Math.Min(90f, cullDistanceMeters));
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    /// <summary>
    /// Regras puras (Core) do sistema de Névoas Fluidas & Partículas Etéreas Leves em volta de assets 3D.
    /// Garante harmonia de cores suaves (sem neon agressivo), orçamento leve de GPU e filtro automático
    /// de compatibilidade para não poluir cenários/props comuns.
    /// </summary>
    public static class EtherealAssetMistRules
    {
        /// <summary>Teto de opacidade para manter a névoa atmosférica translúcida e legível sobre qualquer modelo 3D.</summary>
        public const float MaxSoftMistAlpha = 0.24f;
        public const float MaxSoftSecondaryAlpha = 0.20f;

        private static readonly string[] CompatibleKeywords =
        {
            "monolith", "monolito", "checkpoint", "altar", "crystal", "cristal",
            "portal", "shrine", "santuario", "pillar", "pilar", "beacon", "farol",
            "pedestal", "gate_lock", "relic", "reliquia", "obelisk", "obelisco",
            "pendulo", "pendulum", "prism", "prisma", "sanctuary", "totem"
        };

        private static readonly string[] IncompatibleKeywords =
        {
            "floor", "piso", "wall", "parede", "grass", "capim", "rock", "rocha",
            "crate", "caixote", "barrel", "barril", "road", "estrada", "ui_",
            "collider", "trigger", "ramp", "rampa", "debris", "escombro"
        };

        /// <summary>
        /// Determina se um asset/nó de cena é compatível com o efeito de névoa etérea e partículas flutuantes leves
        /// (monólitos, altares, cristais, portais, pilares rúnicos, relíquias — nunca piso, parede, capim ou caixas).
        /// </summary>
        public static bool IsAssetCompatible(string assetNameOrKind)
        {
            if (string.IsNullOrWhiteSpace(assetNameOrKind)) return false;
            string s = assetNameOrKind.Trim().ToLowerInvariant();
            for (int i = 0; i < IncompatibleKeywords.Length; i++)
                if (s.Contains(IncompatibleKeywords[i])) return false;
            for (int i = 0; i < CompatibleKeywords.Length; i++)
                if (s.Contains(CompatibleKeywords[i])) return true;
            return false;
        }

        /// <summary>Resolve a paleta suave oficial para cada um dos 8 temas etéreos.</summary>
        public static EtherealMistPalette ResolvePalette(EtherealMistTheme theme)
        {
            switch (theme)
            {
                case EtherealMistTheme.CrimsonMonolith:
                    // Inspiração direta do Monólito da referência: névoa rosada-carmesim macia + bruma azul-lavanda + pétalas coral/ouro!
                    return new EtherealMistPalette(
                        theme, "Monólito Carmesim Etéreo",
                        primaryMistR: 0.90f, primaryMistG: 0.56f, primaryMistB: 0.60f, primaryMistAlpha: 0.19f,
                        secondaryMistR: 0.58f, secondaryMistG: 0.72f, secondaryMistB: 0.92f, secondaryMistAlpha: 0.15f,
                        petalR: 1.00f, petalG: 0.58f, petalB: 0.46f,
                        moteR: 1.00f, moteG: 0.89f, moteB: 0.72f,
                        haloRadiusMultiplier: 2.35f, mistDriftSpeed: 0.26f, particleDriftSpeed: 0.34f,
                        maxMistParticles: 24, maxFloatingPetals: 38, maxMicroMotes: 24);

                case EtherealMistTheme.MonolithSanctuary:
                    // Monólitos de Checkpoint em todas as fases: bruma celeste-prateada + aura rosada/lavanda + pétalas suaves
                    return new EtherealMistPalette(
                        theme, "Monólito Santuário",
                        primaryMistR: 0.62f, primaryMistG: 0.84f, primaryMistB: 0.96f, primaryMistAlpha: 0.18f,
                        secondaryMistR: 0.78f, secondaryMistG: 0.66f, secondaryMistB: 0.94f, secondaryMistAlpha: 0.14f,
                        petalR: 1.00f, petalG: 0.74f, petalB: 0.62f,
                        moteR: 0.88f, moteG: 0.96f, moteB: 1.00f,
                        haloRadiusMultiplier: 2.30f, mistDriftSpeed: 0.24f, particleDriftSpeed: 0.32f,
                        maxMistParticles: 22, maxFloatingPetals: 34, maxMicroMotes: 22);

                case EtherealMistTheme.CosmicPortal:
                    // Portais cósmicos & astrais: véu lavanda-periwinkle + névoa ciano-gelo + fagulhas estelares leves
                    return new EtherealMistPalette(
                        theme, "Véu de Portal Cósmico",
                        primaryMistR: 0.64f, primaryMistG: 0.60f, primaryMistB: 0.94f, primaryMistAlpha: 0.18f,
                        secondaryMistR: 0.54f, secondaryMistG: 0.86f, secondaryMistB: 0.96f, secondaryMistAlpha: 0.15f,
                        petalR: 0.82f, petalG: 0.78f, petalB: 1.00f,
                        moteR: 0.92f, moteG: 0.97f, moteB: 1.00f,
                        haloRadiusMultiplier: 2.10f, mistDriftSpeed: 0.30f, particleDriftSpeed: 0.36f,
                        maxMistParticles: 24, maxFloatingPetals: 32, maxMicroMotes: 24);

                case EtherealMistTheme.AncientPillar:
                    // Pilares de Enigma & Pedestais antigos: névoa mineral azul-prata leve + poeira rúnica
                    return new EtherealMistPalette(
                        theme, "Bruma de Pilar Ancestral",
                        primaryMistR: 0.66f, primaryMistG: 0.84f, primaryMistB: 0.94f, primaryMistAlpha: 0.16f,
                        secondaryMistR: 0.74f, secondaryMistG: 0.70f, secondaryMistB: 0.90f, secondaryMistAlpha: 0.12f,
                        petalR: 0.76f, petalG: 0.94f, petalB: 1.00f,
                        moteR: 0.96f, moteG: 0.92f, moteB: 0.82f,
                        haloRadiusMultiplier: 1.95f, mistDriftSpeed: 0.22f, particleDriftSpeed: 0.28f,
                        maxMistParticles: 18, maxFloatingPetals: 24, maxMicroMotes: 18);

                case EtherealMistTheme.EmeraldGrove:
                    // Selva Vyr / Santuário da Vida & Bosque: névoa sálvia-esmeralda suave + pólen dourado-menta
                    return new EtherealMistPalette(
                        theme, "Névoa do Santuário Esmeralda",
                        primaryMistR: 0.54f, primaryMistG: 0.88f, primaryMistB: 0.72f, primaryMistAlpha: 0.18f,
                        secondaryMistR: 0.62f, secondaryMistG: 0.84f, secondaryMistB: 0.92f, secondaryMistAlpha: 0.14f,
                        petalR: 0.88f, petalG: 1.00f, petalB: 0.74f,
                        moteR: 0.96f, moteG: 0.98f, moteB: 0.82f,
                        haloRadiusMultiplier: 2.25f, mistDriftSpeed: 0.24f, particleDriftSpeed: 0.30f,
                        maxMistParticles: 22, maxFloatingPetals: 32, maxMicroMotes: 22);

                case EtherealMistTheme.SolarGoldRelic:
                    // Relíquias douradas, Pêndulo do Tempo, Cristal Cinético: névoa champanhe-ouro + âmbar-rosa suave
                    return new EtherealMistPalette(
                        theme, "Aura Champanhe-Solar",
                        primaryMistR: 0.94f, primaryMistG: 0.82f, primaryMistB: 0.60f, primaryMistAlpha: 0.17f,
                        secondaryMistR: 0.92f, secondaryMistG: 0.68f, secondaryMistB: 0.62f, secondaryMistAlpha: 0.13f,
                        petalR: 1.00f, petalG: 0.86f, petalB: 0.58f,
                        moteR: 1.00f, moteG: 0.95f, moteB: 0.84f,
                        haloRadiusMultiplier: 2.05f, mistDriftSpeed: 0.24f, particleDriftSpeed: 0.30f,
                        maxMistParticles: 20, maxFloatingPetals: 28, maxMicroMotes: 20);

                case EtherealMistTheme.TemporalAmethyst:
                    // Altares do Passado/Futuro (Nó-Zero, Miragem, Sonhos): lilás-ametista macio + prata-celeste
                    return new EtherealMistPalette(
                        theme, "Bruma Ametista Temporal",
                        primaryMistR: 0.76f, primaryMistG: 0.62f, primaryMistB: 0.94f, primaryMistAlpha: 0.18f,
                        secondaryMistR: 0.60f, secondaryMistG: 0.82f, secondaryMistB: 0.96f, secondaryMistAlpha: 0.14f,
                        petalR: 0.92f, petalG: 0.76f, petalB: 1.00f,
                        moteR: 0.92f, moteG: 0.96f, moteB: 1.00f,
                        haloRadiusMultiplier: 2.25f, mistDriftSpeed: 0.26f, particleDriftSpeed: 0.32f,
                        maxMistParticles: 22, maxFloatingPetals: 32, maxMicroMotes: 22);

                default: // CrystalDestiny
                    return new EtherealMistPalette(
                        EtherealMistTheme.CrystalDestiny, "Névoa de Cristal do Destino",
                        primaryMistR: 0.66f, primaryMistG: 0.88f, primaryMistB: 0.96f, primaryMistAlpha: 0.18f,
                        secondaryMistR: 0.86f, secondaryMistG: 0.72f, secondaryMistB: 0.94f, secondaryMistAlpha: 0.14f,
                        petalR: 0.96f, petalG: 0.88f, petalB: 0.98f,
                        moteR: 0.94f, moteG: 0.98f, moteB: 1.00f,
                        haloRadiusMultiplier: 2.20f, mistDriftSpeed: 0.25f, particleDriftSpeed: 0.32f,
                        maxMistParticles: 22, maxFloatingPetals: 32, maxMicroMotes: 22);
            }
        }

        /// <summary>
        /// Suaviza qualquer cor base (ex.: cor emissiva de um Cristal do Destino ou Pilar) para um tom
        /// pastel-etéreo harmonioso com cor complementar fria/quente na névoa secundária — sem nunca estourar em neon!
        /// </summary>
        public static EtherealMistPalette CreateHarmonizedPalette(
            float baseR,
            float baseG,
            float baseB,
            EtherealMistTheme theme = EtherealMistTheme.CrystalDestiny,
            string labelPt = "Névoa Etérea Harmonizada")
        {
            SoftenToPastel(baseR, baseG, baseB, lift: 0.42f, out float pr, out float pg, out float pb);

            // Cor secundária complementar suave (quente ganha contraponto azul-lavanda; frio ganha contraponto pêssego-lilás)
            bool isWarm = baseR > baseB + 0.15f;
            float sr = isWarm ? 0.58f : 0.84f;
            float sg = isWarm ? 0.74f : 0.72f;
            float sb = isWarm ? 0.94f : 0.92f;

            SoftenToPastel(baseR, baseG, baseB, lift: 0.56f, out float petR, out float petG, out float petB);
            SoftenToPastel(baseR, baseG, baseB, lift: 0.78f, out float motR, out float motG, out float motB);

            return new EtherealMistPalette(
                theme,
                labelPt,
                pr, pg, pb, 0.18f,
                sr, sg, sb, 0.14f,
                petR, petG, petB,
                motR, motG, motB,
                haloRadiusMultiplier: 2.25f,
                mistDriftSpeed: 0.25f,
                particleDriftSpeed: 0.32f,
                maxMistParticles: 22,
                maxFloatingPetals: 32,
                maxMicroMotes: 22);
        }

        /// <summary>Move uma cor saturada em direção ao branco perolado suave para leitura etérea AAA.</summary>
        public static void SoftenToPastel(float r, float g, float b, float lift, out float outR, out float outG, out float outB)
        {
            r = r < 0f ? 0f : (r > 1f ? 1f : r);
            g = g < 0f ? 0f : (g > 1f ? 1f : g);
            b = b < 0f ? 0f : (b > 1f ? 1f : b);
            float t = lift < 0f ? 0f : (lift > 0.90f ? 0.90f : lift);
            outR = r + (0.98f - r) * t;
            outG = g + (0.97f - g) * t;
            outB = b + (0.99f - b) * t;
        }
    }
}
