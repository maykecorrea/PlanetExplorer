using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace PlanetDiscover.Core.Combat
{
    /// <summary>
    /// 24 arquétipos visuais AAA genuinamente distintos para habilidades de combate
    /// (referência visual: Path of Exile 2 / Diablo IV / Genshin Impact / Final Fantasy XVI).
    /// Nenhum arquétipo utiliza cone invertido gigante, funil sólido ou tornadinho genérico.
    /// </summary>
    public enum SkillVfxArchetype
    {
        /// <summary>1. Arco cortante horizontal/diagonal fino com faíscas metálicas (Golpes físicos, Ronin, Vanguarda).</summary>
        CrescentSlashArc = 0,
        /// <summary>2. Nuvem baixa orgânica de névoa/bolhas/esporos esmeralda rente ao chão (0.2..1.6 m) com anel de corrosão sutil.</summary>
        ToxicSporeCloud = 1,
        /// <summary>3. Anéis gravitacionais finos colapsando para um ponto + estilhaços violetas (Entropia, Vazio).</summary>
        EntropyRiftPulse = 2,
        /// <summary>4. 3–5 lâminas espectrais direcionais translúcidas cruzando o alvo (Espectro, Saqueador).</summary>
        SpectralBladeFlurry = 3,
        /// <summary>5. Projétil/frasco que estoura em respingos líquidos e runas no chão (Cápsula, Alquimia).</summary>
        AlchemicalCapsuleBurst = 4,
        /// <summary>6. Lança estreita de luz dourada descendo com precisão + anel de impacto (Luminar, Sol).</summary>
        SolarLanceBeam = 5,
        /// <summary>7. Rachaduras radiais incandescentes no solo + detritos subindo (Rompimento de Crosta, Terraformador).</summary>
        SeismicGroundFissure = 6,
        /// <summary>8. Feixes elétricos quebrados/ramificados entre caster e alvo (Arcanista de Plasma, Atirador).</summary>
        PlasmaArcLightning = 7,
        /// <summary>9. Anéis finos de astrolábio rotativos paralelos ao solo + pulso temporal (Cronomante, Oráculo).</summary>
        ChronoAstrolabeRing = 8,
        /// <summary>10. Ondas concêntricas horizontais translúcidas + íris psíquica (Psiônico, Holográfico).</summary>
        PsionicMindWave = 9,
        /// <summary>11. Mira tática fina no solo + disparo orbital focalizado (Lançador Orbital).</summary>
        OrbitalStrikeReticle = 10,
        /// <summary>12. Pétalas/partículas ascendentes suaves de cura/escudo (Suporte, Emissário).</summary>
        AetherSanctuaryBloom = 11,
        /// <summary>13. Cúpula translúcida de inversão gravitacional elevando partículas com anel rúnico no solo.</summary>
        GravityInversionDome = 12,
        /// <summary>14. Singularidade escura com disco de acreção inclinado e lente gravitacional.</summary>
        EventHorizonVortex = 13,
        /// <summary>15. Portal estelar vertical de Einstein-Rosen projetando arco cortante dimensional.</summary>
        WormholePortalSlash = 14,
        /// <summary>16. Monólito prismático flutuante refratando 3 feixes cromáticos convergentes.</summary>
        RefractivePrismBeams = 15,
        /// <summary>17. Micro-estrela pulsante de antimatéria implosionando em onda tripla.</summary>
        AntimatterMicroStar = 16,
        /// <summary>18. Aglomerado de obeliscos criogênicos brotando do solo com fragmentos prismáticos.</summary>
        CryoCrystalShatter = 17,
        /// <summary>19. Fissura vulcânica incandescente expelindo rochas facetadas e brasas balísticas.</summary>
        MagmaEruptionGeyser = 18,
        /// <summary>20. Crista hidrodinâmica curva translúcida varrendo rente ao terreno com espuma ciano-turquesa.</summary>
        TidalWaveCrest = 19,
        /// <summary>21. Anéis acústicos concêntricos de alta frequência com distorção harmônica limpa.</summary>
        SonicResonanceRings = 20,
        /// <summary>22. Painel curvo de células hexagonais de luz sólida com runa ancorada no solo.</summary>
        HexAegisBarrierWall = 21,
        /// <summary>23. Rastro espectral de pós-imagens em velocidade extrema culminando em corte dimensional.</summary>
        PhantomAfterimageDash = 22,
        /// <summary>24. Par de asas seráficas translúcidas desdobrando sobre lótus luminoso no solo.</summary>
        CelestialWingAscension = 23
    }

    /// <summary>
    /// Especificação pura (sem dependência da engine Unity) de geometria, altura máxima,
    /// opacidade, paleta e comportamento de cada arquétipo VFX de combate.
    /// </summary>
    public sealed class SkillVfxArchetypeSpec
    {
        public SkillVfxArchetype Archetype { get; }
        public string DisplayNamePt { get; }
        public string DisplayNameEn { get; }
        public string SilhouetteSummary { get; }
        public string PrimaryHex { get; }
        public string SecondaryHex { get; }
        public string AccentHex { get; }
        public float MinHeightMeters { get; }
        public float MaxHeightMeters { get; }
        public float MaxHorizontalRadiusMeters { get; }
        public float MaxPeakAlpha { get; }
        public float MaxEmissionPower { get; }
        public float RibbonWidthMeters { get; }
        public int PrimaryLayerCount { get; }
        public bool UsesConeOrTornadoFunnel { get; }
        public bool PrefersGroundAnchored { get; }
        public bool PrefersDirectionalRibbon { get; }
        public float ParticleGravity { get; }
        public float ParticleSpeed { get; }
        public int BurstParticleCount { get; }

        public SkillVfxArchetypeSpec(
            SkillVfxArchetype archetype,
            string displayNamePt,
            string displayNameEn,
            string silhouetteSummary,
            string primaryHex,
            string secondaryHex,
            string accentHex,
            float minHeightMeters,
            float maxHeightMeters,
            float maxHorizontalRadiusMeters,
            float maxPeakAlpha,
            float maxEmissionPower,
            float ribbonWidthMeters,
            int primaryLayerCount,
            bool prefersGroundAnchored,
            bool prefersDirectionalRibbon,
            float particleGravity,
            float particleSpeed,
            int burstParticleCount)
        {
            Archetype = archetype;
            DisplayNamePt = displayNamePt;
            DisplayNameEn = displayNameEn;
            SilhouetteSummary = silhouetteSummary;
            PrimaryHex = primaryHex;
            SecondaryHex = secondaryHex;
            AccentHex = accentHex;
            MinHeightMeters = minHeightMeters;
            MaxHeightMeters = maxHeightMeters;
            MaxHorizontalRadiusMeters = maxHorizontalRadiusMeters;
            MaxPeakAlpha = maxPeakAlpha;
            MaxEmissionPower = maxEmissionPower;
            RibbonWidthMeters = ribbonWidthMeters;
            PrimaryLayerCount = primaryLayerCount;
            UsesConeOrTornadoFunnel = false;
            PrefersGroundAnchored = prefersGroundAnchored;
            PrefersDirectionalRibbon = prefersDirectionalRibbon;
            ParticleGravity = particleGravity;
            ParticleSpeed = particleSpeed;
            BurstParticleCount = burstParticleCount;
        }
    }

    /// <summary>
    /// Catálogo oficial AAA de diversidade de VFX de habilidades e política anti-cone/anti-tornadinho.
    /// - Garante 24 arquétipos visuais distintos, legíveis e proporcionais à câmera de combate.
    /// - Garante que nenhuma classe ou hotbar de 5–10 skills repita o mesmo arquétipo visual.
    /// - Impõe limites rígidos de altura (<= 3.6m em impactos comuns), raio e opacidade (zero cone sólido tampando a tela).
    /// </summary>
    public static class SkillVfxArchetypeCatalog
    {
        public const int ArchetypeCount = 24;

        /// <summary>Altura máxima permitida para impactos comuns de habilidades (nunca tampa topo da tela nem HUD).</summary>
        public const float StandardImpactMaxHeightMeters = 3.6f;

        /// <summary>Raio horizontal máximo para impactos comuns de habilidades.</summary>
        public const float StandardImpactMaxRadiusMeters = 3.4f;

        /// <summary>Altura máxima permitida para auras persistentes de status (buffs/debuffs).</summary>
        public const float MaxStatusAuraHeightMeters = 2.2f;

        /// <summary>Opacidade máxima permitida em auras persistentes de status.</summary>
        public const float MaxStatusAuraAlpha = 0.25f;

        /// <summary>Opacidade máxima permitida em malhas translúcidas de impacto de habilidade.</summary>
        public const float MaxSkillMeshAlpha = 0.72f;

        /// <summary>Teto controlado de emissão HDR para bloom cinematográfico sem estouro de tela.</summary>
        public const float MaxControlledEmissionPower = 3.0f;

        private static readonly string[] BannedConeMeshTokens =
        {
            "vortexfunnel",
            "vortex_funnel",
            "invertedcone",
            "inverted_cone",
            "tornadofunnel",
            "tornado_funnel",
            "giantcone",
            "solidcone"
        };

        private static readonly SkillVfxArchetypeSpec[] SpecsByIndex;
        private static readonly ReadOnlyCollection<SkillVfxArchetypeSpec> ReadOnlySpecs;
        private static readonly Dictionary<string, SkillVfxArchetype> ExplicitSkillMap;

        static SkillVfxArchetypeCatalog()
        {
            SpecsByIndex = BuildSpecs();
            ReadOnlySpecs = Array.AsReadOnly(SpecsByIndex);
            ExplicitSkillMap = BuildExplicitSkillMap();
        }

        public static IReadOnlyList<SkillVfxArchetypeSpec> AllSpecs => ReadOnlySpecs;

        public static int ExplicitMappedSkillCount => ExplicitSkillMap.Count;

        public static SkillVfxArchetypeSpec GetSpec(SkillVfxArchetype archetype)
        {
            int idx = (int)archetype;
            if (idx < 0 || idx >= SpecsByIndex.Length)
                return SpecsByIndex[0];
            return SpecsByIndex[idx];
        }

        public static bool HasExplicitMapping(string skillId)
        {
            return !string.IsNullOrWhiteSpace(skillId) && ExplicitSkillMap.ContainsKey(skillId.Trim());
        }

        /// <summary>
        /// Resolve o arquétipo visual AAA para qualquer skillId do jogo (catálogo explícito completo + fallback semântico).
        /// </summary>
        public static SkillVfxArchetype ResolveForSkill(
            string skillId,
            ElementType element = ElementType.Physical,
            bool isHeal = false,
            bool isBuff = false)
        {
            if (!string.IsNullOrWhiteSpace(skillId))
            {
                string key = skillId.Trim();
                if (ExplicitSkillMap.TryGetValue(key, out var mapped))
                    return mapped;

                string lower = key.ToLowerInvariant();

                // Tokens específicos dos 12 novos arquétipos AAA (verificados antes dos tokens genéricos)
                if (lower.Contains("gravity_inversion") || lower.Contains("antigrav") || lower.Contains("zero_g_dome") ||
                    lower.Contains("gravity_crush"))
                    return SkillVfxArchetype.GravityInversionDome;

                if (lower.Contains("event_horizon") || lower.Contains("singularity") || lower.Contains("black_hole") ||
                    lower.Contains("buraco_negro"))
                    return SkillVfxArchetype.EventHorizonVortex;

                if (lower.Contains("wormhole") || lower.Contains("portal") || lower.Contains("rift_dominion"))
                    return SkillVfxArchetype.WormholePortalSlash;

                if (lower.Contains("prism") || lower.Contains("refract"))
                    return SkillVfxArchetype.RefractivePrismBeams;

                if (lower.Contains("antimatter") || lower.Contains("micro_star") || lower.Contains("supernova"))
                    return SkillVfxArchetype.AntimatterMicroStar;

                if (lower.Contains("cryo") || lower.Contains("glacial") || lower.Contains("frost") ||
                    lower.Contains("ice") || lower.Contains("bliz"))
                    return SkillVfxArchetype.CryoCrystalShatter;

                if (lower.Contains("magma") || lower.Contains("geyser") || lower.Contains("eruption") ||
                    lower.Contains("volcan"))
                    return SkillVfxArchetype.MagmaEruptionGeyser;

                if (lower.Contains("tidal") || lower.Contains("tsunami") || lower.Contains("mare"))
                    return SkillVfxArchetype.TidalWaveCrest;

                if (lower.Contains("sonic") || lower.Contains("resonance") || lower.Contains("crescendo") ||
                    lower.Contains("harmonic"))
                    return SkillVfxArchetype.SonicResonanceRings;

                if (lower.Contains("hex_aegis") || lower.Contains("barricade") || lower.Contains("bulwark") ||
                    lower.Contains("fortress") || lower.Contains("bastion") || lower.Contains("aegis"))
                    return SkillVfxArchetype.HexAegisBarrierWall;

                if (lower.Contains("afterimage") || lower.Contains("mirage") || lower.Contains("decoy") ||
                    lower.Contains("zanshin") || lower.Contains("rewind"))
                    return SkillVfxArchetype.PhantomAfterimageDash;

                if (lower.Contains("celestial_wing") || lower.Contains("seraph") || lower.Contains("ascension") ||
                    lower.Contains("choir") || lower.Contains("phoenix"))
                    return SkillVfxArchetype.CelestialWingAscension;

                // Tokens legados (12 arquétipos base)
                if (lower.Contains("nevoa") || lower.Contains("poison") || lower.Contains("venom") ||
                    lower.Contains("spore") || lower.Contains("acid") || lower.Contains("toxic") ||
                    lower.Contains("miasma"))
                    return SkillVfxArchetype.ToxicSporeCloud;

                if (lower.Contains("capsula") || lower.Contains("capsule") || lower.Contains("nanosoro") ||
                    lower.Contains("flask") || lower.Contains("ampoule") || lower.Contains("alch") ||
                    lower.Contains("grenade"))
                    return SkillVfxArchetype.AlchemicalCapsuleBurst;

                if (lower.Contains("entropia") || lower.Contains("entropy") || lower.Contains("void") ||
                    lower.Contains("vazio") || lower.Contains("rift") || lower.Contains("gravity") ||
                    lower.Contains("abyss") || lower.Contains("doom"))
                    return SkillVfxArchetype.EntropyRiftPulse;

                if (lower.Contains("espectro") || lower.Contains("specter") || lower.Contains("blade") ||
                    lower.Contains("flurry") || lower.Contains("phantom") || lower.Contains("backstab") ||
                    lower.Contains("shrapnel") || lower.Contains("shadow"))
                    return SkillVfxArchetype.SpectralBladeFlurry;

                if (lower.Contains("orbital") || lower.Contains("meteor") || lower.Contains("reticle") ||
                    lower.Contains("salvo") || lower.Contains("sniper") || lower.Contains("rain") ||
                    lower.Contains("head"))
                    return SkillVfxArchetype.OrbitalStrikeReticle;

                if (lower.Contains("solar") || lower.Contains("lance") || lower.Contains("holy") ||
                    lower.Contains("sun") || lower.Contains("helio") || lower.Contains("celeste"))
                    return SkillVfxArchetype.SolarLanceBeam;

                if (lower.Contains("seismic") || lower.Contains("tectonic") || lower.Contains("slam") ||
                    lower.Contains("fissure") || lower.Contains("crosta") || lower.Contains("earth") ||
                    lower.Contains("quake") || lower.Contains("roots") || lower.Contains("raizes"))
                    return SkillVfxArchetype.SeismicGroundFissure;

                if (lower.Contains("plasma") || lower.Contains("volt") || lower.Contains("thun") ||
                    lower.Contains("lightning") || lower.Contains("shock") || lower.Contains("chain") ||
                    lower.Contains("defib") || lower.Contains("beam"))
                    return SkillVfxArchetype.PlasmaArcLightning;

                if (lower.Contains("chrono") || lower.Contains("time") || lower.Contains("stasis") ||
                    lower.Contains("slow") || lower.Contains("clock") || lower.Contains("astrolabe") ||
                    lower.Contains("protect") || lower.Contains("mirror"))
                    return SkillVfxArchetype.ChronoAstrolabeRing;

                if (lower.Contains("psi") || lower.Contains("mind") || lower.Contains("holo") ||
                    lower.Contains("wave") || lower.Contains("confuse") || lower.Contains("charm") ||
                    lower.Contains("sound") || lower.Contains("pulse"))
                    return SkillVfxArchetype.PsionicMindWave;

                if (lower.Contains("heal") || lower.Contains("restore") || lower.Contains("regen") ||
                    lower.Contains("sanctuary") || lower.Contains("bloom") || lower.Contains("first_aid") ||
                    lower.Contains("panacea") || lower.Contains("bencao") || lower.Contains("inspire"))
                    return SkillVfxArchetype.AetherSanctuaryBloom;

                if (lower.Contains("slash") || lower.Contains("golpe") || lower.Contains("strike") ||
                    lower.Contains("corte") || lower.Contains("cleave") || lower.Contains("rush"))
                    return SkillVfxArchetype.CrescentSlashArc;
            }

            if (isHeal || isBuff)
                return SkillVfxArchetype.AetherSanctuaryBloom;

            switch (element)
            {
                case ElementType.Light: return SkillVfxArchetype.SolarLanceBeam;
                case ElementType.Dark: return SkillVfxArchetype.EntropyRiftPulse;
                case ElementType.Lightning: return SkillVfxArchetype.PlasmaArcLightning;
                case ElementType.Earth: return SkillVfxArchetype.SeismicGroundFissure;
                case ElementType.Fire: return SkillVfxArchetype.MagmaEruptionGeyser;
                case ElementType.Ice: return SkillVfxArchetype.CryoCrystalShatter;
                case ElementType.Water: return SkillVfxArchetype.TidalWaveCrest;
                case ElementType.Wind: return SkillVfxArchetype.ToxicSporeCloud;
                case ElementType.Cosmic: return SkillVfxArchetype.ChronoAstrolabeRing;
                default: return SkillVfxArchetype.CrescentSlashArc;
            }
        }

        public static SkillVfxArchetypeSpec ResolveSpecForSkill(
            string skillId,
            ElementType element = ElementType.Physical,
            bool isHeal = false,
            bool isBuff = false)
        {
            return GetSpec(ResolveForSkill(skillId, element, isHeal, isBuff));
        }

        /// <summary>
        /// Verifica se um nome de malha/efeito corresponde ao antigo cone invertido/tornadinho gigante banido.
        /// </summary>
        public static bool IsConeOrTornadoMeshBanned(string meshOrEffectName)
        {
            if (string.IsNullOrWhiteSpace(meshOrEffectName))
                return false;
            string normalized = meshOrEffectName.Trim().ToLowerInvariant();
            for (int i = 0; i < BannedConeMeshTokens.Length; i++)
            {
                if (normalized.Contains(BannedConeMeshTokens[i]))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Limita rigorosamente a altura final de um efeito de habilidade ao teto do arquétipo e ao teto global (<= 3.6m).
        /// </summary>
        public static float ClampEffectHeightMeters(SkillVfxArchetype archetype, float requestedHeightMeters)
        {
            var spec = GetSpec(archetype);
            float ceiling = Math.Min(StandardImpactMaxHeightMeters, spec.MaxHeightMeters);
            float floor = Math.Max(0.05f, spec.MinHeightMeters);
            if (float.IsNaN(requestedHeightMeters) || float.IsNegativeInfinity(requestedHeightMeters) || requestedHeightMeters < floor)
                return floor;
            if (float.IsPositiveInfinity(requestedHeightMeters) || requestedHeightMeters > ceiling)
                return ceiling;
            return requestedHeightMeters;
        }

        /// <summary>
        /// Limita o raio horizontal de um efeito ao teto proporcional do combate.
        /// </summary>
        public static float ClampEffectRadiusMeters(SkillVfxArchetype archetype, float requestedRadiusMeters)
        {
            var spec = GetSpec(archetype);
            float ceiling = Math.Min(StandardImpactMaxRadiusMeters, spec.MaxHorizontalRadiusMeters);
            if (float.IsNaN(requestedRadiusMeters) || float.IsNegativeInfinity(requestedRadiusMeters) || requestedRadiusMeters < 0.25f)
                return 0.25f;
            if (float.IsPositiveInfinity(requestedRadiusMeters) || requestedRadiusMeters > ceiling)
                return ceiling;
            return requestedRadiusMeters;
        }

        /// <summary>
        /// Limita a opacidade máxima das camadas de malha para impedir véus sólidos tampando a câmera/personagem.
        /// </summary>
        public static float ClampEffectAlpha(SkillVfxArchetype archetype, float requestedAlpha)
        {
            var spec = GetSpec(archetype);
            float ceiling = Math.Min(MaxSkillMeshAlpha, spec.MaxPeakAlpha);
            if (float.IsNaN(requestedAlpha) || float.IsNegativeInfinity(requestedAlpha) || requestedAlpha < 0f)
                return 0f;
            if (float.IsPositiveInfinity(requestedAlpha) || requestedAlpha > ceiling)
                return ceiling;
            return requestedAlpha;
        }

        /// <summary>
        /// Limita o poder de emissão HDR para manter legibilidade cinematográfica sem estouro de tela.
        /// </summary>
        public static float ClampEmissionPower(SkillVfxArchetype archetype, float requestedEmission)
        {
            var spec = GetSpec(archetype);
            float ceiling = Math.Min(MaxControlledEmissionPower, spec.MaxEmissionPower);
            if (float.IsNaN(requestedEmission) || float.IsNegativeInfinity(requestedEmission) || requestedEmission < 0.25f)
                return 0.25f;
            if (float.IsPositiveInfinity(requestedEmission) || requestedEmission > ceiling)
                return ceiling;
            return requestedEmission;
        }

        /// <summary>
        /// Valida se todas as habilidades distintas de uma hotbar (5–8 skills) possuem arquétipos visuais únicos.
        /// </summary>
        public static bool ValidateHotbarDiversity(IReadOnlyList<string> skillIds, out List<string> duplicateReport)
        {
            duplicateReport = new List<string>();
            if (skillIds == null || skillIds.Count == 0)
                return true;

            var seenSkills = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var ownerByArchetype = new Dictionary<SkillVfxArchetype, string>();

            for (int i = 0; i < skillIds.Count; i++)
            {
                string id = skillIds[i];
                if (string.IsNullOrWhiteSpace(id)) continue;
                id = id.Trim();
                if (!seenSkills.Add(id)) continue;

                var archetype = ResolveForSkill(id);
                if (ownerByArchetype.TryGetValue(archetype, out string existing))
                {
                    duplicateReport.Add($"{id} colidiu com {existing} no arquétipo {archetype}");
                }
                else
                {
                    ownerByArchetype[archetype] = id;
                }
            }

            return duplicateReport.Count == 0;
        }

        /// <summary>
        /// Para hotbars híbridas montadas manualmente pelo jogador (misturando skills de linhagens distintas),
        /// garante determinismo e zero repetição de arquétipo na barra de 1..8 sem alterar o catálogo canônico.
        /// </summary>
        public static Dictionary<string, SkillVfxArchetype> ResolveDistinctHotbarArchetypes(IReadOnlyList<string> skillIds)
        {
            var result = new Dictionary<string, SkillVfxArchetype>(StringComparer.OrdinalIgnoreCase);
            if (skillIds == null || skillIds.Count == 0)
                return result;

            var used = new HashSet<SkillVfxArchetype>();
            for (int i = 0; i < skillIds.Count; i++)
            {
                string raw = skillIds[i];
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string id = raw.Trim();
                if (result.ContainsKey(id)) continue;

                var preferred = ResolveForSkill(id);
                if (used.Add(preferred))
                {
                    result[id] = preferred;
                    continue;
                }

                // Procura o próximo arquétipo livre determinístico para manter diversidade absoluta na barra.
                SkillVfxArchetype chosen = preferred;
                int start = ((int)preferred + 1) % ArchetypeCount;
                for (int step = 0; step < ArchetypeCount; step++)
                {
                    var candidate = (SkillVfxArchetype)((start + step) % ArchetypeCount);
                    if (used.Add(candidate))
                    {
                        chosen = candidate;
                        break;
                    }
                }
                result[id] = chosen;
            }
            return result;
        }

        /// <summary>
        /// Converte cor hexadecimal (#RRGGBB) em RGB [0..1] em C# puro (sem UnityEngine).
        /// </summary>
        public static bool TryParseHexRgb(string hex, out float r, out float g, out float b)
        {
            r = 1f; g = 1f; b = 1f;
            if (string.IsNullOrWhiteSpace(hex)) return false;
            string s = hex.Trim();
            if (s.StartsWith("#", StringComparison.Ordinal)) s = s.Substring(1);
            if (s.Length < 6) return false;
            if (!int.TryParse(s.Substring(0, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out int ri)) return false;
            if (!int.TryParse(s.Substring(2, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out int gi)) return false;
            if (!int.TryParse(s.Substring(4, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out int bi)) return false;
            r = ri / 255f;
            g = gi / 255f;
            b = bi / 255f;
            return true;
        }

        private static SkillVfxArchetypeSpec[] BuildSpecs()
        {
            return new[]
            {
                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.CrescentSlashArc,
                    "Arco Cortante Crescente",
                    "Crescent Slash Arc",
                    "Arco cortante horizontal/diagonal fino com faíscas metálicas direcionais.",
                    "#F2F7FF", "#FFB84D", "#78D8FF",
                    minHeightMeters: 0.70f, maxHeightMeters: 1.75f, maxHorizontalRadiusMeters: 2.35f,
                    maxPeakAlpha: 0.68f, maxEmissionPower: 2.6f, ribbonWidthMeters: 0.16f, primaryLayerCount: 2,
                    prefersGroundAnchored: false, prefersDirectionalRibbon: true,
                    particleGravity: 0.85f, particleSpeed: 4.8f, burstParticleCount: 16),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.ToxicSporeCloud,
                    "Nuvem Orgânica de Esporos",
                    "Toxic Spore Cloud",
                    "Névoa tóxica baixa rente ao chão (0.2..1.6 m) com bolhas/esporos esmeralda e anel de corrosão sutil.",
                    "#4CF268", "#8BFF3D", "#7A38E8",
                    minHeightMeters: 0.20f, maxHeightMeters: 1.60f, maxHorizontalRadiusMeters: 2.65f,
                    maxPeakAlpha: 0.44f, maxEmissionPower: 2.1f, ribbonWidthMeters: 0.20f, primaryLayerCount: 3,
                    prefersGroundAnchored: true, prefersDirectionalRibbon: false,
                    particleGravity: -0.18f, particleSpeed: 1.15f, burstParticleCount: 22),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.EntropyRiftPulse,
                    "Pulso de Fenda Entrópica",
                    "Entropy Rift Pulse",
                    "Anéis gravitacionais finos colapsando para o núcleo + estilhaços violetas convergentes.",
                    "#A84CFF", "#5620D8", "#FF4AD8",
                    minHeightMeters: 0.30f, maxHeightMeters: 2.10f, maxHorizontalRadiusMeters: 2.50f,
                    maxPeakAlpha: 0.56f, maxEmissionPower: 2.5f, ribbonWidthMeters: 0.14f, primaryLayerCount: 4,
                    prefersGroundAnchored: false, prefersDirectionalRibbon: false,
                    particleGravity: -0.05f, particleSpeed: 2.6f, burstParticleCount: 20),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.SpectralBladeFlurry,
                    "Rajada de Lâminas Espectrais",
                    "Spectral Blade Flurry",
                    "3–5 lâminas espectrais direcionais translúcidas cruzando o alvo em ângulos distintos.",
                    "#7C5CFF", "#3EF0FF", "#E8D8FF",
                    minHeightMeters: 0.50f, maxHeightMeters: 2.20f, maxHorizontalRadiusMeters: 2.40f,
                    maxPeakAlpha: 0.62f, maxEmissionPower: 2.6f, ribbonWidthMeters: 0.14f, primaryLayerCount: 4,
                    prefersGroundAnchored: false, prefersDirectionalRibbon: true,
                    particleGravity: 0.15f, particleSpeed: 4.4f, burstParticleCount: 18),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.AlchemicalCapsuleBurst,
                    "Estouro de Cápsula Alquímica",
                    "Alchemical Capsule Burst",
                    "Projétil/frasco que rompe em respingos líquidos brilhantes e runas alquímicas rente ao chão.",
                    "#2EE59D", "#9BFFCC", "#FFD859",
                    minHeightMeters: 0.15f, maxHeightMeters: 1.85f, maxHorizontalRadiusMeters: 2.30f,
                    maxPeakAlpha: 0.54f, maxEmissionPower: 2.3f, ribbonWidthMeters: 0.16f, primaryLayerCount: 3,
                    prefersGroundAnchored: true, prefersDirectionalRibbon: false,
                    particleGravity: 1.15f, particleSpeed: 3.1f, burstParticleCount: 24),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.SolarLanceBeam,
                    "Lança Solar Focalizada",
                    "Solar Lance Beam",
                    "Lança estreita de luz dourada descendo com precisão cirúrgica + anel de impacto solar.",
                    "#FFD54F", "#FFF5CC", "#FF9A2E",
                    minHeightMeters: 0.05f, maxHeightMeters: 3.50f, maxHorizontalRadiusMeters: 2.20f,
                    maxPeakAlpha: 0.64f, maxEmissionPower: 2.8f, ribbonWidthMeters: 0.24f, primaryLayerCount: 3,
                    prefersGroundAnchored: false, prefersDirectionalRibbon: true,
                    particleGravity: -0.25f, particleSpeed: 2.8f, burstParticleCount: 18),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.SeismicGroundFissure,
                    "Fissura Sísmica no Solo",
                    "Seismic Ground Fissure",
                    "Rachaduras radiais incandescentes no solo + detritos minerais subindo em arco controlado.",
                    "#F58A2A", "#FFCE54", "#7C4520",
                    minHeightMeters: 0.04f, maxHeightMeters: 1.90f, maxHorizontalRadiusMeters: 2.90f,
                    maxPeakAlpha: 0.66f, maxEmissionPower: 2.5f, ribbonWidthMeters: 0.22f, primaryLayerCount: 5,
                    prefersGroundAnchored: true, prefersDirectionalRibbon: false,
                    particleGravity: 1.55f, particleSpeed: 3.8f, burstParticleCount: 22),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.PlasmaArcLightning,
                    "Arco Elétrico de Plasma",
                    "Plasma Arc Lightning",
                    "Feixes elétricos quebrados/ramificados entre conjurador e alvo + faíscas de alta tensão.",
                    "#48B8FF", "#FFE866", "#B8F2FF",
                    minHeightMeters: 0.40f, maxHeightMeters: 2.40f, maxHorizontalRadiusMeters: 2.55f,
                    maxPeakAlpha: 0.70f, maxEmissionPower: 2.9f, ribbonWidthMeters: 0.15f, primaryLayerCount: 3,
                    prefersGroundAnchored: false, prefersDirectionalRibbon: true,
                    particleGravity: 0.0f, particleSpeed: 5.2f, burstParticleCount: 20),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.ChronoAstrolabeRing,
                    "Astrolábio Temporal",
                    "Chrono Astrolabe Ring",
                    "Anéis finos de astrolábio contra-rotativos paralelos ao solo + pulso cronométrico.",
                    "#36DCFF", "#FFD86B", "#7D72FF",
                    minHeightMeters: 0.06f, maxHeightMeters: 1.75f, maxHorizontalRadiusMeters: 2.60f,
                    maxPeakAlpha: 0.52f, maxEmissionPower: 2.4f, ribbonWidthMeters: 0.12f, primaryLayerCount: 3,
                    prefersGroundAnchored: true, prefersDirectionalRibbon: false,
                    particleGravity: -0.08f, particleSpeed: 1.4f, burstParticleCount: 16),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.PsionicMindWave,
                    "Onda Psíquica Concêntrica",
                    "Psionic Mind Wave",
                    "Ondas concêntricas horizontais translúcidas + íris psíquica sutil em ressonância.",
                    "#C25BFF", "#58E8FF", "#FF6EC7",
                    minHeightMeters: 0.25f, maxHeightMeters: 1.95f, maxHorizontalRadiusMeters: 2.75f,
                    maxPeakAlpha: 0.48f, maxEmissionPower: 2.3f, ribbonWidthMeters: 0.14f, primaryLayerCount: 3,
                    prefersGroundAnchored: false, prefersDirectionalRibbon: false,
                    particleGravity: -0.04f, particleSpeed: 2.2f, burstParticleCount: 16),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.OrbitalStrikeReticle,
                    "Retículo de Disparo Orbital",
                    "Orbital Strike Reticle",
                    "Mira tática fina gravada no solo + disparo orbital focalizado estreito e limpo.",
                    "#3AE0FF", "#FF8C3A", "#FFFFFF",
                    minHeightMeters: 0.04f, maxHeightMeters: 3.55f, maxHorizontalRadiusMeters: 2.95f,
                    maxPeakAlpha: 0.62f, maxEmissionPower: 2.8f, ribbonWidthMeters: 0.26f, primaryLayerCount: 3,
                    prefersGroundAnchored: true, prefersDirectionalRibbon: true,
                    particleGravity: 0.65f, particleSpeed: 4.5f, burstParticleCount: 22),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.AetherSanctuaryBloom,
                    "Florescer do Santuário de Éter",
                    "Aether Sanctuary Bloom",
                    "Pétalas e partículas ascendentes suaves de cura/escudo + halo sutil no solo.",
                    "#48F5B2", "#FFE680", "#E8FFF7",
                    minHeightMeters: 0.10f, maxHeightMeters: 2.40f, maxHorizontalRadiusMeters: 2.35f,
                    maxPeakAlpha: 0.42f, maxEmissionPower: 2.1f, ribbonWidthMeters: 0.14f, primaryLayerCount: 2,
                    prefersGroundAnchored: true, prefersDirectionalRibbon: false,
                    particleGravity: -0.35f, particleSpeed: 1.35f, burstParticleCount: 20),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.GravityInversionDome,
                    "Cúpula de Inversão Gravitacional",
                    "Gravity Inversion Dome",
                    "Cúpula gravitacional translúcida invertendo partículas para cima com anel rúnico no solo e colapso controlado.",
                    "#6A5CFF", "#3CE8FF", "#D9C8FF",
                    minHeightMeters: 0.10f, maxHeightMeters: 3.25f, maxHorizontalRadiusMeters: 3.20f,
                    maxPeakAlpha: 0.56f, maxEmissionPower: 2.6f, ribbonWidthMeters: 0.16f, primaryLayerCount: 4,
                    prefersGroundAnchored: true, prefersDirectionalRibbon: false,
                    particleGravity: -0.85f, particleSpeed: 2.4f, burstParticleCount: 22),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.EventHorizonVortex,
                    "Vórtice de Horizonte de Eventos",
                    "Event Horizon Vortex",
                    "Núcleo de singularidade escuro com disco de acreção inclinado e lente gravitacional atraindo estilhaços ao centro.",
                    "#2C1654", "#A844FF", "#FF9436",
                    minHeightMeters: 0.15f, maxHeightMeters: 2.45f, maxHorizontalRadiusMeters: 3.10f,
                    maxPeakAlpha: 0.64f, maxEmissionPower: 2.8f, ribbonWidthMeters: 0.18f, primaryLayerCount: 4,
                    prefersGroundAnchored: false, prefersDirectionalRibbon: false,
                    particleGravity: -0.12f, particleSpeed: 3.1f, burstParticleCount: 24),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.WormholePortalSlash,
                    "Corte de Portal de Buraco de Minhoca",
                    "Wormhole Portal Slash",
                    "Portal estelar vertical de Einstein-Rosen projetando arco cortante dimensional pela retaguarda do alvo.",
                    "#4A6CFF", "#FF4CE0", "#C4F6FF",
                    minHeightMeters: 0.35f, maxHeightMeters: 2.55f, maxHorizontalRadiusMeters: 2.80f,
                    maxPeakAlpha: 0.66f, maxEmissionPower: 2.8f, ribbonWidthMeters: 0.18f, primaryLayerCount: 4,
                    prefersGroundAnchored: false, prefersDirectionalRibbon: true,
                    particleGravity: 0.05f, particleSpeed: 5.0f, burstParticleCount: 20),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.RefractivePrismBeams,
                    "Feixes de Prisma Refrativo",
                    "Refractive Prism Beams",
                    "Monólito prismático flutuante refratando 3 feixes cromáticos convergentes em ângulos ópticos precisos.",
                    "#58F2FF", "#FF62E6", "#FFF49C",
                    minHeightMeters: 0.30f, maxHeightMeters: 2.85f, maxHorizontalRadiusMeters: 3.05f,
                    maxPeakAlpha: 0.64f, maxEmissionPower: 2.9f, ribbonWidthMeters: 0.15f, primaryLayerCount: 4,
                    prefersGroundAnchored: false, prefersDirectionalRibbon: true,
                    particleGravity: -0.05f, particleSpeed: 4.6f, burstParticleCount: 22),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.AntimatterMicroStar,
                    "Micro-Estrela de Antimatéria",
                    "Antimatter Micro-Star",
                    "Micro-estrela pulsante suspensa que implosiona e inverte em onda tripla dourado-magenta de antimatéria.",
                    "#FFE678", "#FF4C98", "#64DCFF",
                    minHeightMeters: 0.45f, maxHeightMeters: 3.15f, maxHorizontalRadiusMeters: 3.25f,
                    maxPeakAlpha: 0.68f, maxEmissionPower: 3.0f, ribbonWidthMeters: 0.20f, primaryLayerCount: 5,
                    prefersGroundAnchored: false, prefersDirectionalRibbon: false,
                    particleGravity: -0.15f, particleSpeed: 4.2f, burstParticleCount: 26),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.CryoCrystalShatter,
                    "Estilhaço de Cristais Criogênicos",
                    "Cryo Crystal Shatter",
                    "Aglomerado de obeliscos criogênicos brotando do solo com névoa gélida baixa e fragmentos prismáticos.",
                    "#6CEAFF", "#D8FAFF", "#3E8CFF",
                    minHeightMeters: 0.05f, maxHeightMeters: 2.35f, maxHorizontalRadiusMeters: 2.85f,
                    maxPeakAlpha: 0.64f, maxEmissionPower: 2.6f, ribbonWidthMeters: 0.14f, primaryLayerCount: 4,
                    prefersGroundAnchored: true, prefersDirectionalRibbon: false,
                    particleGravity: 0.95f, particleSpeed: 3.6f, burstParticleCount: 22),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.MagmaEruptionGeyser,
                    "Gêiser de Erupção Magmática",
                    "Magma Eruption Geyser",
                    "Fissura vulcânica incandescente expelindo rochas facetadas incandescentes e brasas com gravidade balística.",
                    "#FF5A1F", "#FFBE3B", "#8A2410",
                    minHeightMeters: 0.05f, maxHeightMeters: 3.10f, maxHorizontalRadiusMeters: 2.95f,
                    maxPeakAlpha: 0.68f, maxEmissionPower: 2.9f, ribbonWidthMeters: 0.22f, primaryLayerCount: 4,
                    prefersGroundAnchored: true, prefersDirectionalRibbon: false,
                    particleGravity: 1.45f, particleSpeed: 4.4f, burstParticleCount: 24),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.TidalWaveCrest,
                    "Crista de Onda de Maré",
                    "Tidal Wave Crest",
                    "Crista hidrodinâmica curva translúcida varrendo rente ao terreno com espuma ciano-turquesa e respingos.",
                    "#1AC8FF", "#6CFFE8", "#DDF9FF",
                    minHeightMeters: 0.08f, maxHeightMeters: 2.25f, maxHorizontalRadiusMeters: 3.15f,
                    maxPeakAlpha: 0.58f, maxEmissionPower: 2.4f, ribbonWidthMeters: 0.24f, primaryLayerCount: 3,
                    prefersGroundAnchored: true, prefersDirectionalRibbon: true,
                    particleGravity: 0.75f, particleSpeed: 3.8f, burstParticleCount: 24),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.SonicResonanceRings,
                    "Anéis de Ressonância Sônica",
                    "Sonic Resonance Rings",
                    "Anéis acústicos concêntricos de alta frequência expandindo horizontalmente com distorção harmônica limpa.",
                    "#4CE0FF", "#A682FF", "#FFFFFF",
                    minHeightMeters: 0.20f, maxHeightMeters: 2.10f, maxHorizontalRadiusMeters: 3.10f,
                    maxPeakAlpha: 0.54f, maxEmissionPower: 2.5f, ribbonWidthMeters: 0.12f, primaryLayerCount: 4,
                    prefersGroundAnchored: false, prefersDirectionalRibbon: false,
                    particleGravity: 0.00f, particleSpeed: 4.8f, burstParticleCount: 18),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.HexAegisBarrierWall,
                    "Muralha Égide Hexagonal",
                    "Hex Aegis Barrier Wall",
                    "Painel curvo de células hexagonais de luz sólida com runa ancorada no solo e pulso defletor translúcido.",
                    "#3AD8FF", "#FFD86B", "#C4F7FF",
                    minHeightMeters: 0.08f, maxHeightMeters: 2.40f, maxHorizontalRadiusMeters: 2.65f,
                    maxPeakAlpha: 0.52f, maxEmissionPower: 2.4f, ribbonWidthMeters: 0.14f, primaryLayerCount: 3,
                    prefersGroundAnchored: true, prefersDirectionalRibbon: false,
                    particleGravity: -0.10f, particleSpeed: 1.6f, burstParticleCount: 16),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.PhantomAfterimageDash,
                    "Avanço de Pós-Imagem Fantasma",
                    "Phantom Afterimage Dash",
                    "Rastro espectral de pós-imagens em velocidade extrema culminando em corte dimensional duplo.",
                    "#7B64FF", "#3CF5FF", "#F0DCFF",
                    minHeightMeters: 0.25f, maxHeightMeters: 2.30f, maxHorizontalRadiusMeters: 2.75f,
                    maxPeakAlpha: 0.58f, maxEmissionPower: 2.6f, ribbonWidthMeters: 0.16f, primaryLayerCount: 4,
                    prefersGroundAnchored: false, prefersDirectionalRibbon: true,
                    particleGravity: 0.05f, particleSpeed: 5.2f, burstParticleCount: 20),

                new SkillVfxArchetypeSpec(
                    SkillVfxArchetype.CelestialWingAscension,
                    "Ascensão das Asas Celestiais",
                    "Celestial Wing Ascension",
                    "Par de asas seráficas translúcidas desdobrando sobre lótus luminoso no solo com partículas ascendentes suaves.",
                    "#FFE066", "#78F4FF", "#FFF9E0",
                    minHeightMeters: 0.20f, maxHeightMeters: 3.35f, maxHorizontalRadiusMeters: 3.15f,
                    maxPeakAlpha: 0.62f, maxEmissionPower: 2.8f, ribbonWidthMeters: 0.18f, primaryLayerCount: 4,
                    prefersGroundAnchored: true, prefersDirectionalRibbon: false,
                    particleGravity: -0.42f, particleSpeed: 2.1f, burstParticleCount: 24)
            };
        }

        private static Dictionary<string, SkillVfxArchetype> BuildExplicitSkillMap()
        {
            var m = new Dictionary<string, SkillVfxArchetype>(StringComparer.OrdinalIgnoreCase)
            {
                // ==================== BÁSICAS, OFÍCIO, GRADUAÇÃO, RELÍQUIA & ESPÉCIES ====================
                ["skill_basic_strike"]        = SkillVfxArchetype.CrescentSlashArc,
                ["skill_first_aid"]           = SkillVfxArchetype.AetherSanctuaryBloom,
                ["skill_revive_spark"]        = SkillVfxArchetype.SolarLanceBeam,
                ["skill_shield_bash"]         = SkillVfxArchetype.SeismicGroundFissure,
                ["skill_aegis_guard"]         = SkillVfxArchetype.HexAegisBarrierWall,
                ["skill_flare_burst"]         = SkillVfxArchetype.AlchemicalCapsuleBurst,
                ["skill_volt_chain"]          = SkillVfxArchetype.PlasmaArcLightning,
                ["skill_sniper_shot"]         = SkillVfxArchetype.OrbitalStrikeReticle,
                ["skill_haste_pulse"]         = SkillVfxArchetype.PsionicMindWave,
                ["skill_holy_nova"]           = SkillVfxArchetype.SolarLanceBeam,
                ["skill_meteor_drop"]         = SkillVfxArchetype.EntropyRiftPulse,
                ["skill_grad_tier1"]          = SkillVfxArchetype.SpectralBladeFlurry,
                ["skill_grad_tier2"]          = SkillVfxArchetype.SeismicGroundFissure,
                ["skill_grad_tier3"]          = SkillVfxArchetype.OrbitalStrikeReticle,
                ["skill_species_acid_gel"]    = SkillVfxArchetype.ToxicSporeCloud,
                ["skill_species_prism_shard"] = SkillVfxArchetype.RefractivePrismBeams,
                ["skill_species_magma_eruption"] = SkillVfxArchetype.MagmaEruptionGeyser,
                ["skill_species_tidal_surge"] = SkillVfxArchetype.TidalWaveCrest,
                ["skill_species_void_rift"]   = SkillVfxArchetype.EntropyRiftPulse,
                ["genesis_roots"]             = SkillVfxArchetype.SeismicGroundFissure,
                ["relic_genesis_roots"]       = SkillVfxArchetype.SeismicGroundFissure,
                ["relic_raizes_genese"]       = SkillVfxArchetype.SeismicGroundFissure,

                // ==================== WEAPON SKILLS (10) ====================
                ["ws_savage_blade"]           = SkillVfxArchetype.CrescentSlashArc,
                ["ws_requiescat"]             = SkillVfxArchetype.SpectralBladeFlurry,
                ["ws_solar_cleave"]           = SkillVfxArchetype.MagmaEruptionGeyser,
                ["ws_void_torcleaver"]        = SkillVfxArchetype.EventHorizonVortex,
                ["ws_photon_apex"]            = SkillVfxArchetype.RefractivePrismBeams,
                ["ws_leaden_salute"]          = SkillVfxArchetype.GravityInversionDome,
                ["ws_cataclysm"]              = SkillVfxArchetype.AntimatterMicroStar,
                ["ws_blade_shun"]             = SkillVfxArchetype.PlasmaArcLightning,
                ["ws_victory_smite"]          = SkillVfxArchetype.SonicResonanceRings,
                ["ws_torcleaver"]             = SkillVfxArchetype.WormholePortalSlash,

                // ==================== PROTAGONISTA — HERDEIRO DE ANU (10) ====================
                ["anu_corte_soberano"]        = SkillVfxArchetype.CrescentSlashArc,
                ["anu_lamina_astral"]         = SkillVfxArchetype.SpectralBladeFlurry,
                ["anu_passo_dimensional"]     = SkillVfxArchetype.EntropyRiftPulse,
                ["anu_terceiro_olho"]         = SkillVfxArchetype.PsionicMindWave,
                ["anu_quebra_casulo"]         = SkillVfxArchetype.SeismicGroundFissure,
                ["anu_ressonancia_cristal"]   = SkillVfxArchetype.AetherSanctuaryBloom,
                ["anu_julgamento_anu"]        = SkillVfxArchetype.SolarLanceBeam,
                ["anu_espiral_borboleta"]     = SkillVfxArchetype.ChronoAstrolabeRing,
                ["anu_convergencia_prismatica"] = SkillVfxArchetype.RefractivePrismBeams,
                ["anu_singularidade_soberana"]  = SkillVfxArchetype.CelestialWingAscension,

                // ==================== CLASSE ESPECIAL SECRETA — ARCONTE DO ÉTER (4 + basic = 5) ====================
                ["eter_campo_gravidade"]      = SkillVfxArchetype.SeismicGroundFissure,
                ["eter_corrente_astral"]      = SkillVfxArchetype.PlasmaArcLightning,
                ["eter_cadeia_entropia"]      = SkillVfxArchetype.EntropyRiftPulse,
                ["eter_meteoro_dual"]         = SkillVfxArchetype.OrbitalStrikeReticle,

                // ==================== CAMINHOS DO CLONE: SOL, VAZIO & ETERNO (21) ====================
                // Caminho do Sol (7 + basic = 8)
                ["sol_chama_aurora"]          = SkillVfxArchetype.AlchemicalCapsuleBurst,
                ["sol_raio_helio"]            = SkillVfxArchetype.SolarLanceBeam,
                ["sol_bencao_alvorada"]       = SkillVfxArchetype.AetherSanctuaryBloom,
                ["sol_pilares_fogo"]          = SkillVfxArchetype.MagmaEruptionGeyser,
                ["sol_manto_solar"]           = SkillVfxArchetype.HexAegisBarrierWall,
                ["sol_julgamento_radiante"]   = SkillVfxArchetype.SpectralBladeFlurry,
                ["sol_supernova_eterna"]      = SkillVfxArchetype.AntimatterMicroStar,

                // Caminho do Vazio (7 + basic + alq_nanosoro = 9, hotbar exata do print 44.png!)
                ["vaz_toque_entropia"]        = SkillVfxArchetype.EntropyRiftPulse,
                ["vaz_nevoa_venenosa"]        = SkillVfxArchetype.ToxicSporeCloud,
                ["vaz_invocar_espectro"]      = SkillVfxArchetype.SpectralBladeFlurry,
                ["vaz_maldicao_abissal"]      = SkillVfxArchetype.PsionicMindWave,
                ["vaz_chuva_meteoros"]        = SkillVfxArchetype.OrbitalStrikeReticle,
                ["vaz_buraco_negro"]          = SkillVfxArchetype.EventHorizonVortex,
                ["vaz_colapso_apocalipse"]    = SkillVfxArchetype.SeismicGroundFissure,

                // Caminho do Eterno (7 + basic = 8)
                ["ete_lamina_cronos"]         = SkillVfxArchetype.SpectralBladeFlurry,
                ["ete_pulso_aceleracao"]      = SkillVfxArchetype.AetherSanctuaryBloom,
                ["ete_campo_estase"]          = SkillVfxArchetype.ChronoAstrolabeRing,
                ["ete_dobra_realidade"]       = SkillVfxArchetype.PhantomAfterimageDash,
                ["ete_fratura_espaco"]        = SkillVfxArchetype.WormholePortalSlash,
                ["ete_reversao_quantica"]     = SkillVfxArchetype.SolarLanceBeam,
                ["ete_juizo_eternidade"]      = SkillVfxArchetype.GravityInversionDome,

                // ==================== 1. SUCATEIRO (8, inicia com suc_rush) ====================
                ["suc_rush"]                  = SkillVfxArchetype.CrescentSlashArc,
                ["suc_focus"]                 = SkillVfxArchetype.SolarLanceBeam,
                ["suc_shrapnel"]              = SkillVfxArchetype.SpectralBladeFlurry,
                ["suc_first_aid"]             = SkillVfxArchetype.AetherSanctuaryBloom,
                ["suc_adapt_armor"]           = SkillVfxArchetype.ChronoAstrolabeRing,
                ["suc_last_stand"]            = SkillVfxArchetype.SeismicGroundFissure,
                ["suc_magnet_barricade"]      = SkillVfxArchetype.HexAegisBarrierWall,
                ["suc_scrap_nova_burst"]      = SkillVfxArchetype.MagmaEruptionGeyser,

                // ==================== 2. BIO-ALQUIMISTA (8 + basic = 9) ====================
                ["alq_nanosoro"]              = SkillVfxArchetype.AlchemicalCapsuleBurst,
                ["alq_acid_flask"]            = SkillVfxArchetype.ToxicSporeCloud,
                ["alq_antitoxin"]             = SkillVfxArchetype.AetherSanctuaryBloom,
                ["alq_eter_cell"]             = SkillVfxArchetype.ChronoAstrolabeRing,
                ["alq_defib"]                 = SkillVfxArchetype.PlasmaArcLightning,
                ["alq_panacea_nova"]          = SkillVfxArchetype.SolarLanceBeam,
                ["alq_cryo_catalyst"]         = SkillVfxArchetype.CryoCrystalShatter,
                ["alq_mutagen_geyser"]        = SkillVfxArchetype.MagmaEruptionGeyser,

                // ==================== 3. VANGUARDA (8 + basic = 9) ====================
                ["van_bastion_taunt"]         = SkillVfxArchetype.AetherSanctuaryBloom,
                ["van_break_weapon"]          = SkillVfxArchetype.SpectralBladeFlurry,
                ["van_break_armor"]           = SkillVfxArchetype.PlasmaArcLightning,
                ["van_kinetic_brake"]         = SkillVfxArchetype.ChronoAstrolabeRing,
                ["van_ether_drain"]           = SkillVfxArchetype.EntropyRiftPulse,
                ["van_titan_slam"]            = SkillVfxArchetype.SeismicGroundFissure,
                ["van_aegis_fortress"]        = SkillVfxArchetype.HexAegisBarrierWall,
                ["van_seismic_cataclysm"]     = SkillVfxArchetype.MagmaEruptionGeyser,

                // ==================== 4. ATIRADOR DE FÓTONS (8 + basic = 9) ====================
                ["ati_focused_shot"]          = SkillVfxArchetype.SolarLanceBeam,
                ["ati_knee_shot"]             = SkillVfxArchetype.ChronoAstrolabeRing,
                ["ati_recoil_vault"]          = SkillVfxArchetype.SpectralBladeFlurry,
                ["ati_armor_pierce"]          = SkillVfxArchetype.PlasmaArcLightning,
                ["ati_headshot_aim"]          = SkillVfxArchetype.PsionicMindWave,
                ["ati_photon_rain"]           = SkillVfxArchetype.RefractivePrismBeams,
                ["ati_ricochet_salvo"]        = SkillVfxArchetype.SonicResonanceRings,
                ["ati_orbital_rail_prism"]    = SkillVfxArchetype.OrbitalStrikeReticle,

                // ==================== 5. CIBERMONGE (8 + basic = 9) ====================
                ["mon_spin"]                  = SkillVfxArchetype.SpectralBladeFlurry,
                ["mon_aura"]                  = SkillVfxArchetype.SolarLanceBeam,
                ["mon_chakra"]                = SkillVfxArchetype.AetherSanctuaryBloom,
                ["mon_purif"]                 = SkillVfxArchetype.ChronoAstrolabeRing,
                ["mon_rep"]                   = SkillVfxArchetype.SeismicGroundFissure,
                ["mon_shock"]                 = SkillVfxArchetype.SonicResonanceRings,
                ["mon_rev"]                   = SkillVfxArchetype.AlchemicalCapsuleBurst,
                ["mon_doom"]                  = SkillVfxArchetype.EntropyRiftPulse,

                // ==================== 6. SAQUEADOR (8 + basic = 9) ====================
                ["saq_backstab"]              = SkillVfxArchetype.SpectralBladeFlurry,
                ["saq_steal_gold"]            = SkillVfxArchetype.SolarLanceBeam,
                ["saq_smoke_dash"]            = SkillVfxArchetype.ToxicSporeCloud,
                ["saq_steal_gear"]            = SkillVfxArchetype.PlasmaArcLightning,
                ["saq_charm"]                 = SkillVfxArchetype.PsionicMindWave,
                ["saq_phantom_heist"]         = SkillVfxArchetype.EntropyRiftPulse,
                ["saq_mirage_feint"]          = SkillVfxArchetype.PhantomAfterimageDash,
                ["saq_vault_breaker"]         = SkillVfxArchetype.WormholePortalSlash,

                // ==================== 7. LUMINAR (7 + basic = 8) ====================
                ["lum_restore"]               = SkillVfxArchetype.AetherSanctuaryBloom,
                ["lum_regen"]                 = SkillVfxArchetype.AlchemicalCapsuleBurst,
                ["lum_protect"]               = SkillVfxArchetype.HexAegisBarrierWall,
                ["lum_shell"]                 = SkillVfxArchetype.PsionicMindWave,
                ["lum_purify"]                = SkillVfxArchetype.PlasmaArcLightning,
                ["lum_resurrect"]             = SkillVfxArchetype.CelestialWingAscension,
                ["lum_sol_retrogrado"]        = SkillVfxArchetype.ChronoAstrolabeRing,
                ["lum_holy"]                  = SkillVfxArchetype.SolarLanceBeam,
                ["lum_prot"]                  = SkillVfxArchetype.HexAegisBarrierWall,

                // ==================== 8. ARCANISTA DE PLASMA (8 + basic = 9) ====================
                ["arc_fire"]                  = SkillVfxArchetype.MagmaEruptionGeyser,
                ["arc_bliz"]                  = SkillVfxArchetype.CryoCrystalShatter,
                ["arc_thun"]                  = SkillVfxArchetype.PlasmaArcLightning,
                ["arc_pois"]                  = SkillVfxArchetype.ToxicSporeCloud,
                ["arc_toad"]                  = SkillVfxArchetype.AlchemicalCapsuleBurst,
                ["arc_death"]                 = SkillVfxArchetype.EntropyRiftPulse,
                ["arc_flare"]                 = SkillVfxArchetype.OrbitalStrikeReticle,
                ["arc_antimatter_collapse"]   = SkillVfxArchetype.AntimatterMicroStar,

                // ==================== 9. PSIÔNICO (8 + basic = 9) ====================
                ["psi_blind"]                 = SkillVfxArchetype.ToxicSporeCloud,
                ["psi_silence"]               = SkillVfxArchetype.SpectralBladeFlurry,
                ["psi_drain"]                 = SkillVfxArchetype.EntropyRiftPulse,
                ["psi_confuse"]               = SkillVfxArchetype.PsionicMindWave,
                ["psi_atheist"]               = SkillVfxArchetype.ChronoAstrolabeRing,
                ["psi_petrify"]               = SkillVfxArchetype.SeismicGroundFissure,
                ["psi_resonance_shatter"]     = SkillVfxArchetype.SonicResonanceRings,
                ["psi_astral_singularity"]    = SkillVfxArchetype.EventHorizonVortex,

                // ==================== 10. CRONOMANTE ESTELAR (8 + basic = 9) ====================
                ["cro_haste"]                 = SkillVfxArchetype.AetherSanctuaryBloom,
                ["cro_slow"]                  = SkillVfxArchetype.ChronoAstrolabeRing,
                ["cro_float"]                 = SkillVfxArchetype.PsionicMindWave,
                ["cro_reflect"]               = SkillVfxArchetype.SolarLanceBeam,
                ["cro_gravity"]               = SkillVfxArchetype.EntropyRiftPulse,
                ["cro_meteor"]                = SkillVfxArchetype.OrbitalStrikeReticle,
                ["cro_time_barrier"]          = SkillVfxArchetype.HexAegisBarrierWall,
                ["cro_gravity_inversion"]     = SkillVfxArchetype.GravityInversionDome,

                // ==================== 11. TERRAFORMADOR (8 + basic = 9) ====================
                ["ter_tectonic"]              = SkillVfxArchetype.SeismicGroundFissure,
                ["ter_tidal"]                 = SkillVfxArchetype.TidalWaveCrest,
                ["ter_spore_mist"]            = SkillVfxArchetype.ToxicSporeCloud,
                ["ter_solar_wind"]            = SkillVfxArchetype.SolarLanceBeam,
                ["ter_cryo_bloom"]            = SkillVfxArchetype.SpectralBladeFlurry,
                ["ter_planet_pulse"]          = SkillVfxArchetype.OrbitalStrikeReticle,
                ["ter_magma_vent"]            = SkillVfxArchetype.MagmaEruptionGeyser,
                ["ter_zero_g_crystal_bloom"]  = SkillVfxArchetype.CryoCrystalShatter,

                // ==================== 12. LANÇADOR ORBITAL (8 + basic = 9) ====================
                ["lan_thrust"]                = SkillVfxArchetype.SpectralBladeFlurry,
                ["lan_low_jump"]              = SkillVfxArchetype.SeismicGroundFissure,
                ["lan_sky_pierce"]            = SkillVfxArchetype.SolarLanceBeam,
                ["lan_mach_sweep"]            = SkillVfxArchetype.PlasmaArcLightning,
                ["lan_orbital_drop"]          = SkillVfxArchetype.OrbitalStrikeReticle,
                ["lan_meteor_lance"]          = SkillVfxArchetype.EntropyRiftPulse,
                ["lan_sonic_dive"]            = SkillVfxArchetype.SonicResonanceRings,
                ["lan_hypervelocity_lance"]   = SkillVfxArchetype.PhantomAfterimageDash,

                // ==================== 13. EMISSÁRIO (8 + basic = 9) ====================
                ["emi_inspire"]               = SkillVfxArchetype.AetherSanctuaryBloom,
                ["emi_intimidate"]            = SkillVfxArchetype.PsionicMindWave,
                ["emi_attune"]                = SkillVfxArchetype.ChronoAstrolabeRing,
                ["emi_alpha_sleep"]           = SkillVfxArchetype.ToxicSporeCloud,
                ["emi_provoke_fury"]          = SkillVfxArchetype.PlasmaArcLightning,
                ["emi_verdict_doom"]          = SkillVfxArchetype.EntropyRiftPulse,
                ["emi_harmonic_decree"]       = SkillVfxArchetype.SonicResonanceRings,
                ["emi_sovereign_aegis"]       = SkillVfxArchetype.HexAegisBarrierWall,

                // ==================== 14. INVOCADOR CÓSMICO (8 + basic = 9) ====================
                ["inv_valkyrie_cryo"]         = SkillVfxArchetype.CryoCrystalShatter,
                ["inv_archon_volt"]           = SkillVfxArchetype.PlasmaArcLightning,
                ["inv_titan_solar"]           = SkillVfxArchetype.SolarLanceBeam,
                ["inv_aegis_prism"]           = SkillVfxArchetype.HexAegisBarrierWall,
                ["inv_colossus_earth"]        = SkillVfxArchetype.SeismicGroundFissure,
                ["inv_leviathan"]             = SkillVfxArchetype.TidalWaveCrest,
                ["inv_phoenix"]               = SkillVfxArchetype.CelestialWingAscension,
                ["inv_bahamut"]               = SkillVfxArchetype.OrbitalStrikeReticle,

                // ==================== 15. RONIN DE CRISTAL (8 + basic = 9) ====================
                ["ron_ashura"]                = SkillVfxArchetype.SpectralBladeFlurry,
                ["ron_murasame"]              = SkillVfxArchetype.AetherSanctuaryBloom,
                ["ron_kiyomori"]              = SkillVfxArchetype.ChronoAstrolabeRing,
                ["ron_kiku"]                  = SkillVfxArchetype.SeismicGroundFissure,
                ["ron_muramasa"]              = SkillVfxArchetype.EntropyRiftPulse,
                ["ron_masamune"]              = SkillVfxArchetype.PlasmaArcLightning,
                ["ron_cryo_iaido"]            = SkillVfxArchetype.CryoCrystalShatter,
                ["ron_phantom_zanshin"]       = SkillVfxArchetype.PhantomAfterimageDash,

                // ==================== 16. ESPECTRO DE FASE (8 + basic = 9) ====================
                ["esp_shuriken"]              = SkillVfxArchetype.ChronoAstrolabeRing,
                ["esp_venom_blade"]           = SkillVfxArchetype.ToxicSporeCloud,
                ["esp_grenade"]               = SkillVfxArchetype.AlchemicalCapsuleBurst,
                ["esp_utsusemi"]              = SkillVfxArchetype.PsionicMindWave,
                ["esp_shadow_step"]           = SkillVfxArchetype.EntropyRiftPulse,
                ["esp_phase_barrage"]         = SkillVfxArchetype.SpectralBladeFlurry,
                ["esp_phase_decoy_slash"]     = SkillVfxArchetype.PhantomAfterimageDash,
                ["esp_wormhole_ambush"]       = SkillVfxArchetype.WormholePortalSlash,

                // ==================== 17. ORÁCULO QUÂNTICO (8 + basic = 9) ====================
                ["ora_chrono_dart"]           = SkillVfxArchetype.SolarLanceBeam,
                ["ora_echo_cast"]             = SkillVfxArchetype.PsionicMindWave,
                ["ora_time_dilation"]         = SkillVfxArchetype.ChronoAstrolabeRing,
                ["ora_stasis_prison"]         = SkillVfxArchetype.SeismicGroundFissure,
                ["ora_accelerate_pulse"]      = SkillVfxArchetype.AetherSanctuaryBloom,
                ["ora_rollback"]              = SkillVfxArchetype.PlasmaArcLightning,
                ["ora_temporal_collapse"]     = SkillVfxArchetype.EntropyRiftPulse,
                ["ora_chrono_rewind_strike"]  = SkillVfxArchetype.PhantomAfterimageDash,

                // ==================== 18. SINTETIZADOR (8 + basic = 9) ====================
                ["sin_vital_pulse"]           = SkillVfxArchetype.AetherSanctuaryBloom,
                ["sin_ether_wave"]            = SkillVfxArchetype.PsionicMindWave,
                ["sin_tempo_rhythm"]          = SkillVfxArchetype.ChronoAstrolabeRing,
                ["sin_resonance_atk"]         = SkillVfxArchetype.PlasmaArcLightning,
                ["sin_barrier_chord"]         = SkillVfxArchetype.SolarLanceBeam,
                ["sin_cosmic_symphony"]       = SkillVfxArchetype.OrbitalStrikeReticle,
                ["sin_sonic_crescendo"]       = SkillVfxArchetype.SonicResonanceRings,
                ["sin_celestial_choir"]       = SkillVfxArchetype.CelestialWingAscension,

                // ==================== 19. TECELÃ DE NÉON (8 + basic = 9) ====================
                ["tec_siphon_dance"]          = SkillVfxArchetype.AetherSanctuaryBloom,
                ["tec_slow_waltz"]            = SkillVfxArchetype.ChronoAstrolabeRing,
                ["tec_weaken_step"]           = SkillVfxArchetype.SpectralBladeFlurry,
                ["tec_chaos_ribbon"]          = SkillVfxArchetype.PsionicMindWave,
                ["tec_cycle_reset"]           = SkillVfxArchetype.PlasmaArcLightning,
                ["tec_entropy_dance"]         = SkillVfxArchetype.EntropyRiftPulse,
                ["tec_dance"]                 = SkillVfxArchetype.EntropyRiftPulse,
                ["tec_prism_pirouette"]       = SkillVfxArchetype.RefractivePrismBeams,
                ["tec_tidal_veil"]            = SkillVfxArchetype.TidalWaveCrest,

                // ==================== 20. HOLOGRÁFICO (8 + basic = 9) ====================
                ["hol_mimic"]                 = SkillVfxArchetype.AetherSanctuaryBloom,
                ["hol_decoy"]                 = SkillVfxArchetype.PsionicMindWave,
                ["hol_prism_beam"]            = SkillVfxArchetype.PlasmaArcLightning,
                ["hol_phase_swap"]            = SkillVfxArchetype.ChronoAstrolabeRing,
                ["hol_mirror_shield"]         = SkillVfxArchetype.SolarLanceBeam,
                ["hol_singularity_clone"]     = SkillVfxArchetype.OrbitalStrikeReticle,
                ["hol_hardlight_bulwark"]     = SkillVfxArchetype.HexAegisBarrierWall,
                ["hol_prism_refraction"]      = SkillVfxArchetype.RefractivePrismBeams,

                // ==================== 21. CAVALEIRO DO VAZIO (8 + basic = 9) ====================
                ["cav_sang"]                  = SkillVfxArchetype.SpectralBladeFlurry,
                ["cav_abis"]                  = SkillVfxArchetype.PlasmaArcLightning,
                ["cav_armor_pact"]            = SkillVfxArchetype.ChronoAstrolabeRing,
                ["cav_rupt"]                  = SkillVfxArchetype.PsionicMindWave,
                ["cav_onda"]                  = SkillVfxArchetype.SeismicGroundFissure,
                ["cav_colap"]                 = SkillVfxArchetype.EntropyRiftPulse,
                ["cav_abyssal_crescent"]      = SkillVfxArchetype.WormholePortalSlash,
                ["cav_singularity_fold"]      = SkillVfxArchetype.EventHorizonVortex,

                // ==================== 22. NÚCLEO PRIMORDIAL (8 + basic = 9) ====================
                ["nuc_omni_strike"]           = SkillVfxArchetype.SpectralBladeFlurry,
                ["nuc_stellar_pulse"]         = SkillVfxArchetype.AetherSanctuaryBloom,
                ["nuc_zero_armor"]            = SkillVfxArchetype.ChronoAstrolabeRing,
                ["nuc_equinox"]               = SkillVfxArchetype.PsionicMindWave,
                ["nuc_star_forge"]            = SkillVfxArchetype.SolarLanceBeam,
                ["nuc_big_bang"]              = SkillVfxArchetype.OrbitalStrikeReticle,
                ["nuc_celestial_ascension"]   = SkillVfxArchetype.CelestialWingAscension,
                ["nuc_antimatter_orbit"]      = SkillVfxArchetype.AntimatterMicroStar,

                // ==================== 9 HERÓIS LENDÁRIOS (55 + basic) ====================
                // L1. Paladina Solar (7 + basic = 8)
                ["leg_pal_stasis"]            = SkillVfxArchetype.ChronoAstrolabeRing,
                ["leg_pal_split"]             = SkillVfxArchetype.SeismicGroundFissure,
                ["leg_pal_crush"]             = SkillVfxArchetype.SpectralBladeFlurry,
                ["leg_pal_light"]             = SkillVfxArchetype.PlasmaArcLightning,
                ["leg_pal_nova"]              = SkillVfxArchetype.SolarLanceBeam,
                ["leg_pal_solar_bastion"]     = SkillVfxArchetype.HexAegisBarrierWall,
                ["leg_pal_seraph_ascension"]  = SkillVfxArchetype.CelestialWingAscension,

                // L2. Grão-Arquiteto da Lâmina (6 + basic = 7)
                ["leg_orl_solar_cleave"]      = SkillVfxArchetype.SolarLanceBeam,
                ["leg_orl_void_siphon"]       = SkillVfxArchetype.EntropyRiftPulse,
                ["leg_orl_armor_shatter"]     = SkillVfxArchetype.SeismicGroundFissure,
                ["leg_orl_trinity_blade"]     = SkillVfxArchetype.SpectralBladeFlurry,
                ["leg_orl_phantom_iaido"]     = SkillVfxArchetype.PhantomAfterimageDash,
                ["leg_orl_rift_dominion"]     = SkillVfxArchetype.WormholePortalSlash,

                // L3. Engenheiro Balístico (6 + basic = 7)
                ["leg_mus_leg"]               = SkillVfxArchetype.ChronoAstrolabeRing,
                ["leg_mus_arm"]               = SkillVfxArchetype.PlasmaArcLightning,
                ["leg_mus_seal"]              = SkillVfxArchetype.SolarLanceBeam,
                ["leg_mus_head"]              = SkillVfxArchetype.OrbitalStrikeReticle,
                ["leg_mus_sonic_snare"]       = SkillVfxArchetype.SonicResonanceRings,
                ["leg_mus_rail_prism"]        = SkillVfxArchetype.RefractivePrismBeams,

                // L4. Inquisidor Psiônico (6 + basic = 7)
                ["leg_beo_blind_blade"]       = SkillVfxArchetype.PsionicMindWave,
                ["leg_beo_dispel"]            = SkillVfxArchetype.SolarLanceBeam,
                ["leg_beo_shock"]             = SkillVfxArchetype.EntropyRiftPulse,
                ["leg_beo_petrify_blade"]     = SkillVfxArchetype.SeismicGroundFissure,
                ["leg_beo_hex_nullifier"]     = SkillVfxArchetype.HexAegisBarrierWall,
                ["leg_beo_void_verdict"]      = SkillVfxArchetype.EventHorizonVortex,

                // L5. Híbrida Dracônica (6 + basic = 7)
                ["leg_rei_cryo_breath"]       = SkillVfxArchetype.CryoCrystalShatter,
                ["leg_rei_solar_breath"]      = SkillVfxArchetype.SeismicGroundFissure,
                ["leg_rei_volt_breath"]       = SkillVfxArchetype.PlasmaArcLightning,
                ["leg_rei_holy"]              = SkillVfxArchetype.OrbitalStrikeReticle,
                ["leg_rei_tidal_surge"]       = SkillVfxArchetype.TidalWaveCrest,
                ["leg_rei_magma_ascent"]      = SkillVfxArchetype.MagmaEruptionGeyser,

                // L6. Quebradora de Sistemas (6 + basic = 7)
                ["leg_mel_break_helm"]        = SkillVfxArchetype.PsionicMindWave,
                ["leg_mel_break_armor"]       = SkillVfxArchetype.SeismicGroundFissure,
                ["leg_mel_break_weapon"]      = SkillVfxArchetype.SpectralBladeFlurry,
                ["leg_mel_system_crash"]      = SkillVfxArchetype.OrbitalStrikeReticle,
                ["leg_mel_cryo_fracture"]     = SkillVfxArchetype.CryoCrystalShatter,
                ["leg_mel_gravity_crush"]     = SkillVfxArchetype.GravityInversionDome,

                // L7. Mercenário Dimensional (6 + basic = 7)
                ["leg_cld_braver"]            = SkillVfxArchetype.SeismicGroundFissure,
                ["leg_cld_cross"]             = SkillVfxArchetype.ChronoAstrolabeRing,
                ["leg_cld_meteorain"]         = SkillVfxArchetype.OrbitalStrikeReticle,
                ["leg_cld_omnislash"]         = SkillVfxArchetype.SpectralBladeFlurry,
                ["leg_cld_sonic_climhazzard"] = SkillVfxArchetype.SonicResonanceRings,
                ["leg_cld_portal_finisher"]   = SkillVfxArchetype.WormholePortalSlash,

                // L8. Gêmeos da Anomalia (6 + basic = 7)
                ["leg_gem_celeste"]           = SkillVfxArchetype.SolarLanceBeam,
                ["leg_gem_abissal"]           = SkillVfxArchetype.EntropyRiftPulse,
                ["leg_gem_asura"]             = SkillVfxArchetype.PlasmaArcLightning,
                ["leg_gem_eclipse"]           = SkillVfxArchetype.OrbitalStrikeReticle,
                ["leg_gem_prism_harmony"]     = SkillVfxArchetype.RefractivePrismBeams,
                ["leg_gem_antimatter_twin"]   = SkillVfxArchetype.AntimatterMicroStar,

                // L9. Corsário Estelar (6 + basic = 7)
                ["leg_bal_plunder"]           = SkillVfxArchetype.SpectralBladeFlurry,
                ["leg_bal_leg_snipe"]         = SkillVfxArchetype.ChronoAstrolabeRing,
                ["leg_bal_barrage"]           = SkillVfxArchetype.PlasmaArcLightning,
                ["leg_bal_star_salvo"]        = SkillVfxArchetype.OrbitalStrikeReticle,
                ["leg_bal_tidal_grapeshot"]   = SkillVfxArchetype.TidalWaveCrest,
                ["leg_bal_sky_broadside"]     = SkillVfxArchetype.MagmaEruptionGeyser
            };

            return m;
        }
    }
}
