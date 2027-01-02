using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Monsters
{
    /// <summary>
    /// Posicionamento estratégico e ficha completa de um dos 4 Mini-Bosses AAA do Mapa 1 (Khar-Dûn Cenário A).
    /// </summary>
    [Serializable]
    public sealed class StrategicMiniBossPlacementDef
    {
        public string SpeciesId;
        public string ArenaId;
        public string ArenaNamePt;
        public string ArenaNameEn;
        public string MinimapShortLabelPt;
        public string MinimapShortLabelEn;
        public int GridX;
        public int GridY;
        public float YawDegrees;
        public float PatrolRadiusMeters;
        public float LeashRadiusMeters;
        public int Level;
        public float RespawnSeconds;
        public PlanetaryMonsterSpeciesDef Species;

        public string GetArenaName(bool english) => english ? ArenaNameEn : ArenaNamePt;
        public string GetMinimapShortLabel(bool english) => english ? MinimapShortLabelEn : MinimapShortLabelPt;
    }

    /// <summary>
    /// Catálogo oficial dos 4 Mini-Bosses Estratégicos AAA (Google Drive 1he16hp9pe_bOJnjfXDpx6p-QQVPVCsSE):
    /// - 4 modelos articulados com esqueleto anatômico completo e 8 clipes (Spawn, Idle, Walk, Attack, Defend, CastMagic, Skill, Death).
    /// - 12 habilidades exclusivas (3 por Mini-Boss, sendo o slot 2 a Suprema/Ultimate) com UI-UX dedicada.
    /// - Posicionados em 4 arenas estratégicas de Khar-Dûn (Cenário A), cada um com respawn de 15 minutos (900 s).
    /// Core puro (zero UnityEngine, zero emojis Unicode).
    /// </summary>
    public static class StrategicMiniBossCatalog
    {
        public const string ModelsRoot = "Models/StrategicMiniBosses";
        public const string TexturesRoot = "Textures/StrategicMiniBosses";
        public const string UiRoot = "Textures/UI/StrategicMiniBosses";
        public const string PortraitsRoot = UiRoot + "/Portraits";
        public const string SkillsRoot = UiRoot + "/Skills";
        public const string VfxRoot = UiRoot + "/Vfx";

        public const string SigilFauces = VfxRoot + "/vfx_mb_sigil_fauces";
        public const string SigilOssario = VfxRoot + "/vfx_mb_sigil_ossario";
        public const string SigilCarmesim = VfxRoot + "/vfx_mb_sigil_carmesim";
        public const string SigilBasalto = VfxRoot + "/vfx_mb_sigil_basalto";
        public const string SigilHidraForja = VfxRoot + "/vfx_mb_sigil_hidra_forja";

        /// <summary>Tempo oficial de renascimento dos Mini-Bosses Estratégicos: 15 minutos exatos (900 s).</summary>
        public const float RespawnSeconds = 900f;

        public const string IdDevoradorFauces = "mb_devorador_fauces";
        public const string IdCerberoOssario = "mb_cerbero_ossario";
        public const string IdEscorpiaoCarmesim = "mb_escorpiao_carmesim";
        public const string IdCaoBasaltoMagma = "mb_cao_basalto_magma";
        public const string IdHydraGeneral = "khardun_general_dragao_tres_cabecas";
        public const string QuarryHydraSocketName = "Socket_General_Pedreira_Dragao3Cabecas";

        private static readonly List<StrategicMiniBossPlacementDef> _placements = new List<StrategicMiniBossPlacementDef>(4);
        private static readonly List<StrategicMiniBossPlacementDef> _allCenarioA = new List<StrategicMiniBossPlacementDef>(5);
        private static StrategicMiniBossPlacementDef _quarryHydraPlacement;
        private static readonly List<PlanetaryMonsterSkillDef> _allSkills = new List<PlanetaryMonsterSkillDef>(12);
        private static readonly Dictionary<string, StrategicMiniBossPlacementDef> _byId =
            new Dictionary<string, StrategicMiniBossPlacementDef>(StringComparer.OrdinalIgnoreCase);
        private static bool _initialized;

        public static IReadOnlyList<StrategicMiniBossPlacementDef> AllPlacements
        {
            get
            {
                EnsureInitialized();
                return _placements;
            }
        }

        /// <summary>Todos os Mini-Bosses Estratégicos ativos em Khar-Dûn Cenário A (4 do Drive + General Hidra-Dragão de 3 Cabeças da Pedreira).</summary>
        public static IReadOnlyList<StrategicMiniBossPlacementDef> AllCenarioAMiniBosses
        {
            get
            {
                EnsureInitialized();
                return _allCenarioA;
            }
        }

        /// <summary>Ficha oficial do General Hidra-Dragão de 3 Cabeças (Lv. 7, Pedreira do General).</summary>
        public static StrategicMiniBossPlacementDef QuarryHydraPlacement
        {
            get
            {
                EnsureInitialized();
                return _quarryHydraPlacement;
            }
        }

        public static IReadOnlyList<PlanetaryMonsterSkillDef> AllSkills
        {
            get
            {
                EnsureInitialized();
                return _allSkills;
            }
        }

        public static StrategicMiniBossPlacementDef GetBySpeciesId(string speciesId)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(speciesId)) return null;
            return _byId.TryGetValue(speciesId.Trim(), out var def) ? def : null;
        }

        public static bool IsStrategicMiniBossId(string speciesId)
        {
            return GetBySpeciesId(speciesId) != null;
        }

        public static string GetSkillIconResourcePath(string speciesId, int slot0To2)
        {
            int clamped = slot0To2 < 0 ? 0 : (slot0To2 > 2 ? 2 : slot0To2);
            return $"{SkillsRoot}/icon_{speciesId}_s{clamped + 1}";
        }

        public static string GetPortraitResourcePath(string speciesId)
        {
            return $"{PortraitsRoot}/portrait_{speciesId}";
        }

        public static string GetModelResourcePath(string speciesId)
        {
            return $"{ModelsRoot}/{speciesId}";
        }

        public static string GetTexturePrefix(string speciesId)
        {
            return $"{TexturesRoot}/tex_{speciesId}";
        }

        public static string GetSigilResourcePath(string speciesId)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(speciesId)) return null;
            string clean = speciesId.Trim();
            if (_byId.TryGetValue(clean, out var def) && def?.Species != null && !string.IsNullOrWhiteSpace(def.Species.SigilResourcePath))
                return def.Species.SigilResourcePath;

            if (string.Equals(clean, IdDevoradorFauces, StringComparison.OrdinalIgnoreCase)) return SigilFauces;
            if (string.Equals(clean, IdCerberoOssario, StringComparison.OrdinalIgnoreCase)) return SigilOssario;
            if (string.Equals(clean, IdEscorpiaoCarmesim, StringComparison.OrdinalIgnoreCase)) return SigilCarmesim;
            if (string.Equals(clean, IdCaoBasaltoMagma, StringComparison.OrdinalIgnoreCase)) return SigilBasalto;
            if (string.Equals(clean, IdHydraGeneral, StringComparison.OrdinalIgnoreCase)) return SigilHidraForja;
            return null;
        }

        public static IReadOnlyList<PlanetaryMonsterSkillDef> GetSkillsForSpecies(string speciesId)
        {
            var def = GetBySpeciesId(speciesId);
            if (def?.Species?.Skills != null)
                return def.Species.Skills;
            return Array.Empty<PlanetaryMonsterSkillDef>();
        }

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            _placements.Clear();
            _allCenarioA.Clear();
            _quarryHydraPlacement = null;
            _allSkills.Clear();
            _byId.Clear();

            float hpScale = Math.Max(0.01f, ProgressionBalanceCurve.MonsterHpScaleMultiplier);

            // 1. Arconte-Escorpião Carmesim — Mirante do Oásis da Miragem (NO, Rota Norte) — Lv. 4 (SSOT profundidade Cenário A)
            int escorpiaoLv = MapDepthLevelRules.ComputeKharDunCenarioALevel(31, 6, isMiniBoss: true);
            var escorpiaoStats = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(escorpiaoLv, MonsterCombatRank.UniqueBoss);
            Register(
                speciesId: IdEscorpiaoCarmesim,
                arenaId: "arena_mb_oasis_norte",
                arenaNamePt: "Oásis da Miragem (NO)",
                arenaNameEn: "Mirage Oasis (NW)",
                shortLabelPt: "ESCORPIÃO",
                shortLabelEn: "SCORPION",
                gridX: 31, gridY: 6, yawDeg: 215f,
                patrolRadius: 6.5f, leashRadius: 28f,
                level: escorpiaoLv,
                namePt: "Arconte-Escorpião Carmesim", nameEn: "Crimson Scorpion Archon",
                titlePt: "MINI-BOSS · FOICE DE SANGUE", titleEn: "MINI-BOSS · BLOOD SCYTHE",
                habPt: "Guarda as margens turquesa do Oásis da Miragem na rota norte de Khar-Dûn.",
                habEn: "Guards the turquoise rim of the Mirage Oasis along Khar-Dun's northern route.",
                scale: 3.3f, hitR: 1.55f, sepR: 4.5f,
                aggroR: 18f, prefR: 4.4f,
                hp: escorpiaoStats.MaxHp / hpScale, ward: ComputeScaledWard(escorpiaoStats.MaxHp),
                atk: escorpiaoStats.Atk, sp: escorpiaoStats.Mag, def: escorpiaoStats.Def,
                speed: 5.2f, turnRate: 4.8f,
                xp: escorpiaoStats.XpReward, jp: escorpiaoStats.JobPointsReward, sov: escorpiaoStats.SovereignsReward,
                priHex: "#FF2E4C", secHex: "#FF9E7A", sigil: SigilCarmesim,
                BuildSkill(IdEscorpiaoCarmesim, 0,
                    "Foices de Sangue", "Blood Scythes",
                    "Avança cortando em X com ambas as lâminas ensanguentadas e marca a armadura com Presságio.",
                    "Lunges forward in an X-cleave with twin blood scythes, afflicting Omen vulnerability.",
                    "Role lateralmente quando as foices cruzarem acima do tórax.",
                    "Sidestep sharply as both scythes cross above its thorax.",
                    PlanetaryMonsterSkillUxArchetype.CrimsonScorpionArchon,
                    PlanetaryMonsterSkillDelivery.LungeRush, PlanetaryMonsterAnimState.Attack,
                    StatusEffectType.Pressagio, 5.0f, 1.05f, 8.0f, 11.0f, 1.35f, 0f, false,
                    "#FF2E4C", "#FF9E7A"),
                BuildSkill(IdEscorpiaoCarmesim, 1,
                    "Dardo do Ferrão", "Stinger Venom Dart",
                    "Arqueia a cauda segmentada e dispara uma rajada de peçonha carmesim que envenena e desacelera.",
                    "Arches its segmented tail to fire a crimson venom volley that poisons and slows.",
                    "Afaste-se da linha frontal ao ver o ferrão incandescente erguer.",
                    "Break the firing line as the glowing stinger arches overhead.",
                    PlanetaryMonsterSkillUxArchetype.CrimsonScorpionArchon,
                    PlanetaryMonsterSkillDelivery.ProjectileVolley, PlanetaryMonsterAnimState.CastMagic,
                    StatusEffectType.Poison, 6.0f, 1.15f, 11.0f, 15.0f, 1.25f, 0f, false,
                    "#FF2E4C", "#FF9E7A"),
                BuildSkill(IdEscorpiaoCarmesim, 2,
                    "Julgamento Carmesim", "Crimson Judgment",
                    "Crava as seis patas e golpeia o solo com o ferrão, detonando uma onda rubro-obsidiana devastadora.",
                    "Plants all six legs and slams its stinger into the sand, erupting a devastating crimson shockwave.",
                    "Saia do anel carmesim expandido antes da queda do ferrão.",
                    "Escape the expanding crimson ring before the stinger slams down.",
                    PlanetaryMonsterSkillUxArchetype.CrimsonScorpionArchon,
                    PlanetaryMonsterSkillDelivery.GroundNova, PlanetaryMonsterAnimState.Skill,
                    StatusEffectType.Slow, 5.0f, 1.75f, 16.0f, 9.5f, 2.20f, 0f, true,
                    "#FF2E4C", "#FF9E7A")
            );

            // 2. Bicéfalo do Ossário — Clareira de Esporos / Ossário (SO) — Lv. 3 (SSOT profundidade Cenário A)
            int cerberoLv = MapDepthLevelRules.ComputeKharDunCenarioALevel(21, 35, isMiniBoss: true);
            var cerberoStats = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(cerberoLv, MonsterCombatRank.UniqueBoss);
            Register(
                speciesId: IdCerberoOssario,
                arenaId: "arena_mb_clareira_so",
                arenaNamePt: "Clareira do Ossário (SO)",
                arenaNameEn: "Ossuary Glade (SW)",
                shortLabelPt: "BICÉFALO",
                shortLabelEn: "TWIN-SKULL",
                gridX: 21, gridY: 35, yawDeg: 45f,
                patrolRadius: 6.5f, leashRadius: 28f,
                level: cerberoLv,
                namePt: "Bicéfalo do Ossário", nameEn: "Twin-Skull Ossuary Hound",
                titlePt: "MINI-BOSS · DUPLO RUGIDO", titleEn: "MINI-BOSS · TWIN HOWL",
                habPt: "Reivindica a bacia sudoeste entre esporos petrificados e restos calcificados.",
                habEn: "Stalks the southwestern spore basin amidst calcified skeletal remains.",
                scale: 3.2f, hitR: 1.55f, sepR: 4.5f,
                aggroR: 18f, prefR: 4.2f,
                hp: cerberoStats.MaxHp / hpScale, ward: ComputeScaledWard(cerberoStats.MaxHp),
                atk: cerberoStats.Atk, sp: cerberoStats.Mag, def: cerberoStats.Def,
                speed: 5.0f, turnRate: 4.5f,
                xp: cerberoStats.XpReward, jp: cerberoStats.JobPointsReward, sov: cerberoStats.SovereignsReward,
                priHex: "#F2E2C4", secHex: "#D93B48", sigil: SigilOssario,
                BuildSkill(IdCerberoOssario, 0,
                    "Mordida Gêmea", "Twin-Skull Bite",
                    "As duas mandíbulas caninas avançam em pinça simultânea, esmagando a defesa com impacto brutal.",
                    "Both canine skulls lunge in a synchronized pincer bite, shattering guard with heavy force.",
                    "Desloque para fora do arco frontal quando os crânios recuarem.",
                    "Backstep out of the frontal arc when both skulls coil back.",
                    PlanetaryMonsterSkillUxArchetype.TwinSkullOssuary,
                    PlanetaryMonsterSkillDelivery.ConeBreath, PlanetaryMonsterAnimState.Attack,
                    StatusEffectType.Pressagio, 5.0f, 1.05f, 8.5f, 8.5f, 1.40f, 0f, false,
                    "#F2E2C4", "#D93B48"),
                BuildSkill(IdCerberoOssario, 1,
                    "Muralha de Costelas", "Ribcage Bastion",
                    "Fecha os braços esqueléticos e calcifica a caixa torácica, erguendo uma égide óssea absorvente.",
                    "Locks its skeletal arms and calcifies its ribcage to raise a bone-forged protective ward.",
                    "Quebre o escudo com golpes concentrados ou habilidades pesadas.",
                    "Shatter the bone ward with heavy strikes before it renews.",
                    PlanetaryMonsterSkillUxArchetype.TwinSkullOssuary,
                    PlanetaryMonsterSkillDelivery.WardBastion, PlanetaryMonsterAnimState.Defend,
                    StatusEffectType.Protect, 5.5f, 1.00f, 14.0f, 14.0f, 0f, 0.35f, false,
                    "#F2E2C4", "#D93B48"),
                BuildSkill(IdCerberoOssario, 2,
                    "Uivo do Ossário", "Ossuary Twin Howl",
                    "Os dois crânios uivam em dissonância ancestral, silenciando magias e estremecendo toda a arena.",
                    "Both skulls howl in dissonant unison, silencing spells and shaking the entire glade.",
                    "Recue além de 9m enquanto as duas mandíbulas miram o céu.",
                    "Retreat beyond 9m while both jaws tilt skyward to charge.",
                    PlanetaryMonsterSkillUxArchetype.TwinSkullOssuary,
                    PlanetaryMonsterSkillDelivery.GroundNova, PlanetaryMonsterAnimState.Skill,
                    StatusEffectType.Silence, 4.5f, 1.70f, 16.5f, 10.0f, 2.15f, 0f, true,
                    "#F2E2C4", "#D93B48")
            );

            // 3. Devorador das Mil Fauces — Praça do Obelisco Cósmico (NE) — Lv. 5 (SSOT profundidade Cenário A)
            int devoradorLv = MapDepthLevelRules.ComputeKharDunCenarioALevel(43, 8, isMiniBoss: true);
            var devoradorStats = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(devoradorLv, MonsterCombatRank.UniqueBoss);
            Register(
                speciesId: IdDevoradorFauces,
                arenaId: "arena_mb_obelisco_ne",
                arenaNamePt: "Praça do Obelisco (NE)",
                arenaNameEn: "Obelisk Plaza (NE)",
                shortLabelPt: "DEVORADOR",
                shortLabelEn: "DEVOURER",
                gridX: 43, gridY: 8, yawDeg: 240f,
                patrolRadius: 7.0f, leashRadius: 30f,
                level: devoradorLv,
                namePt: "Devorador das Mil Fauces", nameEn: "Maw-Crowned Devourer",
                titlePt: "MINI-BOSS · COROA ABISSAL", titleEn: "MINI-BOSS · ABYSSAL MAW",
                habPt: "Vigia a praça circular de ruínas cósmicas onde o obelisco partido ainda pulsa.",
                habEn: "Haunts the circular ruins where the fractured cosmic obelisk still pulses.",
                scale: 3.4f, hitR: 1.65f, sepR: 4.8f,
                aggroR: 19f, prefR: 4.5f,
                hp: devoradorStats.MaxHp / hpScale, ward: ComputeScaledWard(devoradorStats.MaxHp),
                atk: devoradorStats.Atk, sp: devoradorStats.Mag, def: devoradorStats.Def,
                speed: 4.7f, turnRate: 4.2f,
                xp: devoradorStats.XpReward, jp: devoradorStats.JobPointsReward, sov: devoradorStats.SovereignsReward,
                priHex: "#B855FF", secHex: "#FF6B9D", sigil: SigilFauces,
                BuildSkill(IdDevoradorFauces, 0,
                    "Mordida da Coroa", "Crown Maw Crush",
                    "Inclina a coroa circular de dentes para frente e puxa o alvo com um vácuo abissal atordoante.",
                    "Tips its circular tooth-crown forward and yanks foes inward with a stunning void pull.",
                    "Use esquiva ou corra para longe assim que as 4 mandíbulas se abrirem.",
                    "Move away quickly the moment all four crown jaws flare open.",
                    PlanetaryMonsterSkillUxArchetype.MawCrownDevourer,
                    PlanetaryMonsterSkillDelivery.VortexPull, PlanetaryMonsterAnimState.Attack,
                    StatusEffectType.Stun, 2.5f, 1.15f, 9.0f, 10.5f, 1.38f, 0f, false,
                    "#B855FF", "#FF6B9D"),
                BuildSkill(IdDevoradorFauces, 1,
                    "Olhar dos Mil Olhos", "Thousand-Eye Gaze",
                    "Todos os olhos nos ombros se acendem em uníssono, disparando feixes violeta que confundem a mente.",
                    "Every shoulder eye flares at once, projecting violet beams that scramble perception.",
                    "Contorne o colosso para sair do cone frontal dos feixes oculares.",
                    "Circle behind the colossus to escape the converging eye beams.",
                    PlanetaryMonsterSkillUxArchetype.MawCrownDevourer,
                    PlanetaryMonsterSkillDelivery.MultiBeam, PlanetaryMonsterAnimState.CastMagic,
                    StatusEffectType.Confuse, 4.0f, 1.25f, 12.0f, 14.5f, 1.30f, 0f, false,
                    "#B855FF", "#FF6B9D"),
                BuildSkill(IdDevoradorFauces, 2,
                    "Voragem das Fauces", "Abyssal Maw Vortex",
                    "Esmaga o piso com ambos os punhos abrindo uma fenda circular dentada de dano cósmico maciço.",
                    "Slams both colossal fists down to tear open a toothed cosmic vortex of massive damage.",
                    "Abandone o círculo violeta imediatamente ao ver o salto de carga.",
                    "Evacuate the violet circle immediately when it raises both fists.",
                    PlanetaryMonsterSkillUxArchetype.MawCrownDevourer,
                    PlanetaryMonsterSkillDelivery.GroundNova, PlanetaryMonsterAnimState.Skill,
                    StatusEffectType.Pressagio, 6.0f, 1.80f, 17.0f, 10.5f, 2.30f, 0f, true,
                    "#B855FF", "#FF6B9D")
            );

            // 4. Mastim de Basalto Vulcânico — Bastião Quebrado (SE) — Lv. 5 (SSOT profundidade Cenário A)
            int caoLv = MapDepthLevelRules.ComputeKharDunCenarioALevel(39, 37, isMiniBoss: true);
            var caoStats = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(caoLv, MonsterCombatRank.UniqueBoss);
            Register(
                speciesId: IdCaoBasaltoMagma,
                arenaId: "arena_mb_bastiao_se",
                arenaNamePt: "Bastião Quebrado (SE)",
                arenaNameEn: "Broken Bastion (SE)",
                shortLabelPt: "MASTIM",
                shortLabelEn: "HELLHOUND",
                gridX: 39, gridY: 37, yawDeg: 270f,
                patrolRadius: 7.0f, leashRadius: 30f,
                level: caoLv,
                namePt: "Mastim de Basalto Vulcânico", nameEn: "Volcanic Basalt Hellhound",
                titlePt: "MINI-BOSS · SEIS GARRAS ÍGNEAS", titleEn: "MINI-BOSS · SIX-CLAW MAGMA",
                habPt: "Domina o Bastião Quebrado que antecede a Pedreira do General no extremo sudeste.",
                habEn: "Rules the Broken Bastion guarding the approach to the Quarry in the southeast.",
                scale: 3.1f, hitR: 1.65f, sepR: 4.8f,
                aggroR: 20f, prefR: 4.6f,
                hp: caoStats.MaxHp / hpScale, ward: ComputeScaledWard(caoStats.MaxHp),
                atk: caoStats.Atk, sp: caoStats.Mag, def: caoStats.Def,
                speed: 5.5f, turnRate: 4.8f,
                xp: caoStats.XpReward, jp: caoStats.JobPointsReward, sov: caoStats.SovereignsReward,
                priHex: "#FF5A1F", secHex: "#FFD15C", sigil: SigilBasalto,
                BuildSkill(IdCaoBasaltoMagma, 0,
                    "Sopro de Escória", "Molten Slag Breath",
                    "Abre a mandíbula rachada por lava e expele um cone incandescente que inflige Queimadura.",
                    "Parts its lava-veined jaws to unleash a blazing cone of molten slag that burns foes.",
                    "Desloque lateralmente ao notar o núcleo laranja no peito brilhar.",
                    "Strafe laterally as the molten core inside its chest ignites.",
                    PlanetaryMonsterSkillUxArchetype.VolcanicBasaltHound,
                    PlanetaryMonsterSkillDelivery.ConeBreath, PlanetaryMonsterAnimState.CastMagic,
                    StatusEffectType.Burn, 5.5f, 1.15f, 8.5f, 11.0f, 1.42f, 0f, false,
                    "#FF5A1F", "#FFD15C"),
                BuildSkill(IdCaoBasaltoMagma, 1,
                    "Crosta Vulcânica", "Volcanic Basalt Crust",
                    "Resfria instantaneamente as placas de basalto em seis apoios, erguendo blindagem térmica reforçada.",
                    "Hardens all volcanic plates across its hexapod stance to raise a reinforced magma ward.",
                    "Concentre ataques rápidos ou quebra de armadura para dissipar o domo.",
                    "Focus rapid strikes or armor breaks to shatter the thermal dome.",
                    PlanetaryMonsterSkillUxArchetype.VolcanicBasaltHound,
                    PlanetaryMonsterSkillDelivery.WardBastion, PlanetaryMonsterAnimState.Defend,
                    StatusEffectType.Protect, 6.0f, 1.00f, 14.5f, 14.0f, 0f, 0.40f, false,
                    "#FF5A1F", "#FFD15C"),
                BuildSkill(IdCaoBasaltoMagma, 2,
                    "Ruptura das Seis Garras", "Six-Claw Magma Rupture",
                    "Salta e crava as seis garras incandescentes rasgando o solo em uma zona vulcânica explosiva.",
                    "Leaps and drives all six glowing claws into the ground, tearing open an explosive magma zone.",
                    "Saia da fissura circular dourada antes da erupção final.",
                    "Leave the golden fissure zone before the magma eruption peaks.",
                    PlanetaryMonsterSkillUxArchetype.VolcanicBasaltHound,
                    PlanetaryMonsterSkillDelivery.HazardZone, PlanetaryMonsterAnimState.Skill,
                    StatusEffectType.Burn, 6.5f, 1.85f, 18.0f, 11.5f, 2.35f, 0f, true,
                    "#FF5A1F", "#FFD15C")
            );

            // 5. General Hidra-Dragão de 3 Cabeças — Pedreira do General (SE) — Lv. 7 (alinhado com BossEncounterCatalog 1x)
            int hydraLv = MapDepthLevelRules.CenarioAGeneralDragonLevel;
            var hydraTier = BossEncounterCatalog.GetStats(BossEncounterCatalog.IdDragao3Cabecas, BossEncounterTier.Encounter1x);
            var hydraCurve = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(hydraLv, MonsterCombatRank.UniqueBoss);
            _quarryHydraPlacement = RegisterPlacement(
                addToPlacements: false,
                addToAllSkills: false,
                speciesId: IdHydraGeneral,
                arenaId: "arena_mb_pedreira_hidra",
                arenaNamePt: "Pedreira do General (SE)",
                arenaNameEn: "General's Quarry (SE)",
                shortLabelPt: "HIDRA 3C",
                shortLabelEn: "TRI-HYDRA",
                gridX: 53, gridY: 37, yawDeg: 270f,
                patrolRadius: 6.5f, leashRadius: 30f,
                level: hydraLv,
                namePt: "General Hidra-Dragão de 3 Cabeças", nameEn: "General Three-Headed Hydra Dragon",
                titlePt: "MINI-BOSS · FORJA DAS TRÊS CABEÇAS", titleEn: "MINI-BOSS · TRI-HEAD FORGE",
                habPt: "Guardião blindado de bronze e engrenagens no coração da Pedreira do General.",
                habEn: "Armored bronze-and-clockwork guardian holding the heart of the General's Quarry.",
                scale: 3.65f, hitR: 1.65f, sepR: 4.8f,
                aggroR: 19f, prefR: 4.6f,
                hp: hydraTier.MaxHp / hpScale, ward: hydraTier.Ward,
                atk: hydraTier.Atk, sp: hydraTier.Mag, def: hydraTier.Def,
                speed: 4.6f, turnRate: 4.4f,
                xp: hydraCurve.XpReward, jp: hydraCurve.JobPointsReward, sov: hydraCurve.SovereignsReward,
                priHex: "#FF6B1A", secHex: "#FFD166", sigil: SigilHidraForja,
                modelPathOverride: "Models/KharDun/monster_dragao_tres_cabecas",
                texPrefixOverride: "Textures/KharDun/monster_dragao_tres_cabecas",
                s0: BuildSkill(IdHydraGeneral, 0,
                    "Sopro Triplo da Forja", "Triple Forge Breath",
                    "As três cabeças inspiram em uníssono e disparam um cone escaldante de fogo de bronze que incendeia o alvo.",
                    "All three heads inhale in unison and unleash a searing cone of molten-bronze flame that ignites targets.",
                    "Afaste-se lateralmente ao notar as três gargantas abrirem em brasa.",
                    "Strafe wide as all three jaws flare open in molten ember light.",
                    PlanetaryMonsterSkillUxArchetype.TriHeadForgeHydra,
                    PlanetaryMonsterSkillDelivery.ConeBreath, PlanetaryMonsterAnimState.CastMagic,
                    StatusEffectType.Burn, 5.5f, 1.10f, 7.5f, 11.5f, 1.55f, 0f, false,
                    "#FF6B1A", "#FFD166"),
                s1: BuildSkill(IdHydraGeneral, 1,
                    "Égide das Engrenagens", "Clockwork Gear Aegis",
                    "Enrola os pescoços blindados sobre o núcleo de bronze, ativando escudo refletor de engrenagens incandescentes.",
                    "Coils its armored necks around its bronze core, raising a reflective incandescent clockwork gear shield.",
                    "Aguarde o pulso da égide ou use quebra de defesa para dissipar o escudo.",
                    "Wait out the reflective pulse or apply armor break to shatter the shield.",
                    PlanetaryMonsterSkillUxArchetype.TriHeadForgeHydra,
                    PlanetaryMonsterSkillDelivery.WardBastion, PlanetaryMonsterAnimState.Defend,
                    StatusEffectType.Reflect, 4.5f, 0.95f, 13.5f, 9.0f, 0f, 0.40f, false,
                    "#FF6B1A", "#FFD166"),
                s2: BuildSkill(IdHydraGeneral, 2,
                    "Cataclismo das Três Cabeças", "Tri-Headed Cataclysm",
                    "Ergue o torso sobre a pedreira e desfere um golpe triplo sísmico que estilhaça o solo e atordoa quem ficar no raio.",
                    "Rears high over the quarry before slamming all three heads down in a seismic blast that stuns nearby foes.",
                    "Corra para fora do anel dourado antes da queda simultânea das três cabeças.",
                    "Clear the golden ring before all three heads crash into the stone.",
                    PlanetaryMonsterSkillUxArchetype.TriHeadForgeHydra,
                    PlanetaryMonsterSkillDelivery.GroundNova, PlanetaryMonsterAnimState.Skill,
                    StatusEffectType.Stun, 2.2f, 1.55f, 16.5f, 10.5f, 2.10f, 0f, true,
                    "#FF6B1A", "#FFD166")
            );
        }

        private static float ComputeScaledWard(int finalMaxHp)
        {
            return (float)(Math.Round(finalMaxHp * 0.26 / 10.0) * 10.0);
        }

        private static void Register(
            string speciesId,
            string arenaId,
            string arenaNamePt,
            string arenaNameEn,
            string shortLabelPt,
            string shortLabelEn,
            int gridX,
            int gridY,
            float yawDeg,
            float patrolRadius,
            float leashRadius,
            int level,
            string namePt,
            string nameEn,
            string titlePt,
            string titleEn,
            string habPt,
            string habEn,
            float scale,
            float hitR,
            float sepR,
            float aggroR,
            float prefR,
            float hp,
            float ward,
            float atk,
            float sp,
            float def,
            float speed,
            float turnRate,
            int xp,
            int jp,
            int sov,
            string priHex,
            string secHex,
            string sigil,
            PlanetaryMonsterSkillDef s0,
            PlanetaryMonsterSkillDef s1,
            PlanetaryMonsterSkillDef s2)
        {
            RegisterPlacement(
                true, true, speciesId, arenaId, arenaNamePt, arenaNameEn, shortLabelPt, shortLabelEn,
                gridX, gridY, yawDeg, patrolRadius, leashRadius, level, namePt, nameEn, titlePt, titleEn,
                habPt, habEn, scale, hitR, sepR, aggroR, prefR, hp, ward, atk, sp, def, speed, turnRate,
                xp, jp, sov, priHex, secHex, sigil, null, null, s0, s1, s2);
        }

        private static StrategicMiniBossPlacementDef RegisterPlacement(
            bool addToPlacements,
            bool addToAllSkills,
            string speciesId,
            string arenaId,
            string arenaNamePt,
            string arenaNameEn,
            string shortLabelPt,
            string shortLabelEn,
            int gridX,
            int gridY,
            float yawDeg,
            float patrolRadius,
            float leashRadius,
            int level,
            string namePt,
            string nameEn,
            string titlePt,
            string titleEn,
            string habPt,
            string habEn,
            float scale,
            float hitR,
            float sepR,
            float aggroR,
            float prefR,
            float hp,
            float ward,
            float atk,
            float sp,
            float def,
            float speed,
            float turnRate,
            int xp,
            int jp,
            int sov,
            string priHex,
            string secHex,
            string sigil,
            string modelPathOverride,
            string texPrefixOverride,
            PlanetaryMonsterSkillDef s0,
            PlanetaryMonsterSkillDef s1,
            PlanetaryMonsterSkillDef s2)
        {
            var species = new PlanetaryMonsterSpeciesDef
            {
                SpeciesId = speciesId,
                MapId = PlanetaryMonsterMapId.KharDun,
                PlanetId = "planet_khardun",
                NamePt = namePt,
                NameEn = nameEn,
                TitlePt = titlePt,
                TitleEn = titleEn,
                HabitatNotePt = habPt,
                HabitatNoteEn = habEn,
                ThreatTier = PlanetaryMonsterThreatTier.Elite,
                LocomotionMode = PlanetaryMonsterLocomotionMode.Grounded,
                HoverHeightMeters = 0f,
                MinLevel = level,
                MaxLevel = level,
                ScaleMeters = scale,
                HitRadiusMeters = hitR,
                SeparationRadiusMeters = sepR,
                AggroRangeMeters = aggroR,
                PreferredCombatRangeMeters = prefR,
                MaxHp = Math.Max(1f, (float)Math.Round(hp * PlanetDiscover.Core.Combat.ProgressionBalanceCurve.MonsterHpScaleMultiplier)),
                MaxWard = ward,
                Attack = atk,
                SkillPower = sp,
                Defense = def,
                MoveSpeed = speed,
                TurnRateRad = turnRate,
                BaseXpReward = xp,
                BaseJpReward = jp,
                BaseSovereignsReward = sov,
                PrimaryHex = priHex,
                SecondaryHex = secHex,
                SigilResourcePath = sigil,
                ModelResourcePath = string.IsNullOrEmpty(modelPathOverride) ? GetModelResourcePath(speciesId) : modelPathOverride,
                TexturePrefix = string.IsNullOrEmpty(texPrefixOverride) ? GetTexturePrefix(speciesId) : texPrefixOverride,
                PortraitResourcePath = GetPortraitResourcePath(speciesId),
                SpawnCountPerMap = 1,
                SupportsOrbitalVariant = false
            };

            species.Skills.Add(s0);
            species.Skills.Add(s1);
            species.Skills.Add(s2);

            if (addToAllSkills)
            {
                _allSkills.Add(s0);
                _allSkills.Add(s1);
                _allSkills.Add(s2);
            }

            var placement = new StrategicMiniBossPlacementDef
            {
                SpeciesId = speciesId,
                ArenaId = arenaId,
                ArenaNamePt = arenaNamePt,
                ArenaNameEn = arenaNameEn,
                MinimapShortLabelPt = shortLabelPt,
                MinimapShortLabelEn = shortLabelEn,
                GridX = gridX,
                GridY = gridY,
                YawDegrees = yawDeg,
                PatrolRadiusMeters = patrolRadius,
                LeashRadiusMeters = leashRadius,
                Level = level,
                RespawnSeconds = RespawnSeconds,
                Species = species
            };

            if (addToPlacements)
                _placements.Add(placement);
            _allCenarioA.Add(placement);
            _byId[speciesId] = placement;
            return placement;
        }

        private static PlanetaryMonsterSkillDef BuildSkill(
            string speciesId,
            int slotIndex,
            string namePt,
            string nameEn,
            string descPt,
            string descEn,
            string hintPt,
            string hintEn,
            PlanetaryMonsterSkillUxArchetype archetype,
            PlanetaryMonsterSkillDelivery delivery,
            PlanetaryMonsterAnimState animState,
            StatusEffectType status,
            float statusDurSec,
            float castTimeSec,
            float cooldownSec,
            float rangeMeters,
            float dmgMult,
            float wardPct,
            bool isUltimate,
            string priHex,
            string secHex)
        {
            return new PlanetaryMonsterSkillDef
            {
                SkillId = $"{speciesId}_s{slotIndex + 1}",
                SlotIndex = slotIndex,
                NamePt = namePt,
                NameEn = nameEn,
                DescriptionPt = descPt,
                DescriptionEn = descEn,
                CounterplayHintPt = hintPt,
                CounterplayHintEn = hintEn,
                IconResourcePath = GetSkillIconResourcePath(speciesId, slotIndex),
                UxArchetype = archetype,
                DeliveryKind = delivery,
                AnimState = animState,
                StatusEffect = status,
                StatusDurationSec = statusDurSec,
                CastTimeSec = castTimeSec,
                CooldownSec = cooldownSec,
                RangeMeters = rangeMeters,
                DamageMultiplier = dmgMult,
                GrantsWardPct = wardPct,
                IsUltimate = isUltimate,
                PrimaryHex = priHex,
                SecondaryHex = secHex
            };
        }
    }
}
