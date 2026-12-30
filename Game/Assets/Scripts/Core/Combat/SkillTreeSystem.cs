using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Combat
{
    public enum SkillNodeVisualShape
    {
        SquareActive = 0,
        CirclePassive = 1,
        DiamondCapstone = 2
    }

    public enum SkillNodeUnlockState
    {
        Locked = 0,
        NeedJp = 1,
        Available = 2,
        Learned = 3,
        Maxed = 4
    }

    /// <summary>
    /// Tier Base permanente do personagem (NUNCA muda ao trocar de Classe Arcana):
    /// Herdeiro (Protagonista), Único (Herói Lendário) ou Clone (Soldados).
    /// </summary>
    public enum CharacterBaseTierKind
    {
        Heir = 0,
        UniqueHero = 1,
        CloneSoldier = 2,
        ClonePath = 3
    }

    public sealed class SkillTreePanelBranch
    {
        public string BranchId;
        public string TitlePt;
        public string SubtitlePt;
        public string ClonePathId = "";
        public string BannerResourcePath = "";
        public string CrestResourcePath = "";
        public string ThemeAccentHex = "";
        public int SpentPoints;
        public int MaxPoints;
        public int Columns;
        public int Rows;
        public List<SkillTreeNodeDefinition> Nodes = new List<SkillTreeNodeDefinition>();
    }

    public sealed class SkillUpgradeSummary
    {
        public string SkillId;
        public string SkillTitlePt;
        public string SkillTitle;
        public bool IsSpeciesSkill;
        public string SpeciesChipLabel;
        public bool IsUnlock;
        public int JpCost;
        public int OldRank;
        public int NewRank;
        public int MaxRank;
        public string Headline;
        public string LevelTransitionText;
        public string CostText;
        public List<string> ImprovementLines = new List<string>();
        public List<string> NewlyUnlockedSkillTitles = new List<string>();
    }

    public sealed class SkillTreeNodeDefinition
    {
        public string SkillId;
        public string TitlePt;
        public string TitleEn;
        public string DescriptionPt;
        public string DescriptionEn;
        public JobType JobOwner;
        public string ArcanaClassId = "";
        public string LegendaryId = "";
        public SkillKind Kind = SkillKind.Active;
        public int TreeRow;
        public int TreeCol;
        public List<string> PrerequisiteSkillIds = new List<string>();
        /// <summary>Nível mínimo exigido em cada habilidade pré-requisito para liberar este nó.</summary>
        public int RequiredPrerequisiteRank = 1;
        public bool IsCapstone;
        public int RequiredLevel = 1;
        public int MaxRank = 5;
        public int JpCostPerRank = 60;
        public int MpCost;
        public float CooldownSeconds;
        public int RangeMin = 1;
        public int RangeMax = 1;
        public ElementType Element = ElementType.Physical;
        public StatusEffectType InflictsStatus = StatusEffectType.None;
        /// <summary>Físico / Mágico / Misto (ou Cura/Suporte quando não causa dano). Preenchido por AssignDamageTypes.</summary>
        public SkillDamageType DamageType = SkillDamageType.Physical;
        public float BasePowerMultiplier = 1.0f;
        public string ThumbnailResourcePath = SkillTreeSystem.DefaultWhiteMockPath;
    }

    public sealed class SkillTreeTooltipData
    {
        public string SkillId;
        public string Title;
        public string Description;
        public string CategoryLabel;
        public int CurrentRank;
        public int MaxRank;
        public bool IsUnlocked;
        public bool CanUpgrade;
        public int JpCostForNextRank;
        public int MpCost;
        public float CooldownSeconds;
        public int RangeMin;
        public int RangeMax;
        public ElementType Element;
        public StatusEffectType InflictsStatus;
        public float CurrentPowerMultiplier;
        public float NextRankPowerMultiplier;
        public int RequiredLevel;
        public List<string> MissingPrerequisiteNames = new List<string>();
        public string LockReason;
        public string ThumbnailResourcePath;
        public bool IsUsingWhiteMock;
        public float CastTimeSeconds;
        public CastMovementMode CastMovementMode = CastMovementMode.Full;
    }

    /// <summary>
    /// Árvore de Habilidades e Magias unificando todas as 33 habilidades de JobCatalog
    /// com as habilidades das 22 Classes Arcanas e 9 Arquétipos Lendários (102 nós únicos).
    /// 100% C# puro (PlanetDiscover.Core), com suporte a pré-requisitos, níveis, ranques,
    /// tooltips bilíngues e resolução para mock branco substituível.
    /// </summary>
    public static class SkillTreeSystem
    {
        public const string DefaultWhiteMockPath = "Textures/UI/Mocks/skill_mock_white";
        public const string CloneSoldierBaseLineageId = "clone_soldier";

        private static readonly List<SkillTreeNodeDefinition> _nodes = new List<SkillTreeNodeDefinition>();
        private static readonly Dictionary<string, SkillTreeNodeDefinition> _byId =
            new Dictionary<string, SkillTreeNodeDefinition>(StringComparer.OrdinalIgnoreCase);
        private static bool _initialized;

        private static readonly Dictionary<string, (string titleEn, string descEn)> CoreSkillEnMap =
            new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
            {
                ["skill_basic_strike"] = ("Tactical Strike", "Standard physical attack (CD 1s, 5 MP)."),
                ["skill_first_aid"] = ("Bio-Heal", "Restores ally HP."),
                ["passive_jp_boost"] = ("Academic Mind", "Passive: +40% JP earned from actions."),
                ["skill_shield_bash"] = ("Shield Bash", "Deals damage and stuns the target."),
                ["skill_aegis_guard"] = ("Aegis Barrier", "Light heal + Shield (-30% incoming damage)."),
                ["passive_atk_up"] = ("Brute Force", "Passive: +20% effective ATK (+5% per rank)."),
                ["skill_flare_burst"] = ("Solar Burst", "Cross-shaped Fire AoE + Burn."),
                ["skill_volt_chain"] = ("Cosmic Discharge", "Diamond Lightning AoE + Slow."),
                ["passive_mag_up"] = ("Arcane Amplification", "Passive: +20% effective MAG (+5% per rank)."),
                ["skill_sniper_shot"] = ("Orbital Shot", "Long-range precision shot (2-5 tiles)."),
                ["passive_move_plus"] = ("Light Step", "Passive: +1 movement range."),
                ["skill_haste_pulse"] = ("Haste Pulse", "Grants Haste (+40% CT speed)."),
                ["passive_jump_plus"] = ("Jump Thruster", "Passive: +1 jump height."),
                ["skill_holy_nova"] = ("Stellar Nova", "Cross-shaped Cosmic wave + Shield."),
                ["passive_auto_shield"] = ("Solar Aegis", "Passive: starts battles with Shield."),
                ["skill_meteor_drop"] = ("Void Meteor", "Diamond Cosmic impact + Stun."),
                ["passive_ct_quick"] = ("Temporal Flow", "Passive: +25% CT charge speed."),
                ["ora_chrono_dart"] = ("Split-Second Lance", "Cosmic temporal attack inflicting Slow — freezes into Stop if already Slowed."),
                ["ora_time_dilation"] = ("Erosion of Seconds", "Cross temporal bubble: Cosmic damage, -40 CT drain, Slow/Stop."),
                ["ora_stasis_prison"] = ("Absolute Stasis Prison", "Locks target out of time in absolute Stop for multiple turns."),
                ["ora_rollback"] = ("Quantum Rollback", "Saves HP, MP, position & cooldowns; rewinds ally upon death while keeping all damage dealt."),
                ["ora_echo_cast"] = ("Near-Future Pulse", "Strikes twice across time: immediate Cosmic damage + 50% temporal echo."),
                ["ora_accelerate_pulse"] = ("Clock Leap", "Advances ally +65% CT, grants Haste, and resets all skill cooldowns."),
                ["ora_chrono_rewind_strike"] = ("Chrono Rewind Strike", "[CAST 1.55s] Creates a 0.18x time-dilation zone recording 2.2s of hero damage and collapsing it into a simultaneous temporal echo detonation."),
                ["ora_temporal_collapse"] = ("Hourglass Collapse", "Area Cosmic ultimate: 2.0x damage on Slow/Stop targets and extends Stop."),
                ["skill_revive_spark"] = ("Reanimation Pulse", "Revives fallen ally (within 3 rounds) with 50% HP."),
                ["skill_grad_tier1"] = ("[T1] Graduate Strike (24h)", "Special Tier 1 skill: precise strike with Haste."),
                ["skill_grad_tier2"] = ("[T2] Tactical Rupture (48h)", "Special Tier 2 skill: cross Fire explosion + Burn."),
                ["skill_grad_tier3"] = ("[T3] Stellar Judgment (78h)", "Special Tier 3 skill: diamond Cosmic devastation + Stun."),
                ["skill_species_acid_gel"] = ("[Species] Symbiotic Acid Gel", "Organic strike inflicting Poison."),
                ["skill_species_prism_shard"] = ("[Species] Prismatic Shard", "Piercing Cosmic cross strike."),
                ["skill_species_magma_eruption"] = ("[Species] Magma Eruption", "Volcanic diamond blast + Burn."),
                ["skill_species_tidal_surge"] = ("[Species] Abyssal Tide", "Oceanic wave inflicting Slow."),
                ["skill_species_void_rift"] = ("[Species] Void Rift", "Devastating Lightning rift + Stun."),
                ["anu_corte_soberano"] = ("Sovereign Slash", "Basic ANU Royal Fencing strike (CD 1s, 5 MP). Builds bonus TP and opens combos/Skillchains."),
                ["anu_sovereign_slash"] = ("Sovereign Slash", "Basic ANU Royal Fencing strike (CD 1s, 5 MP). Builds bonus TP and opens combos/Skillchains."),
                ["anu_destiny_blade"] = ("Blade of Destiny", "Projects a cyan-gold cutting wave from the Sword of Destiny up to 4m away. (CD 5s)"),
                ["anu_dimensional_step"] = ("Dimensional Step", "Lightning dash with the Dimensional Ring: strikes swiftly and grants Haste. (CD 10s)"),
                ["anu_third_eye"] = ("Third Eye Awakening", "Activates ANU's crystalline sight: grants Protect and boosts accuracy and critical rate. (CD 16s)"),
                ["anu_cocoon_break"] = ("Cocoon Break", "Explosive upward slash in a frontal arc dealing heavy damage, Knockback and Slow. (CD 20s)"),
                ["anu_divine_resonance"] = ("Divine Gene Resonance", "Cyan-emerald healing pulse restoring HP to the hero and nearby allies while cleansing a debuff. (CD 25s)"),
                ["anu_judgment"] = ("Judgment of ANU", "Signature ANU Technique: 3 swift stellar slashes amplified by Destiny Shards. (CD 40s)"),
                ["anu_cosmic_butterfly"] = ("Cosmic Butterfly Spiral", "ANU Ultimate: unfurls prismatic wings devastating nearby foes and granting Haste + Regen to the Party. (CD 75s)"),
                ["anu_convergencia_prismatica"] = ("ANU Prismatic Convergence", "Channels the Destiny Shards into a straight prismatic beam refracting across cosmic impacts and lowering enemy defenses. (CD 85s)"),
                ["anu_singularidade_soberana"] = ("ANU Sovereign Singularity", "Supreme ANU Ascension: unfurls celestial wings collapsing gravity and light over enemies with colossal damage, stun, and party vital restoration. (CD 110s)"),
                ["eter_campo_gravidade"] = ("Terrestrial Resonance Field", "Ground AoE spell: opens a spiritual-scientific mandala pulsing Cosmic damage and Slow. (CD 14s)"),
                ["eter_corrente_astral"] = ("Astral Chain", "Chain spell: spiritual-quantum arc ricocheting across up to 5 nearby enemies. (CD 16s)"),
                ["eter_cadeia_entropia"] = ("Harmonic Entropy Chain", "Advanced chain spell: bounces across up to 6 enemies applying Omen (-25% Phys/Mag DEF) and dealing bonus damage to marked foes. (CD 24s)"),
                ["eter_meteoro_dual"] = ("Meteor of Light and Darkness", "Single-target Supreme Spell (Monster & Boss Killer): hurls a colossal Light-and-Darkness meteor directly onto 1 marked enemy. 5-minute cooldown (300s).")
            };

        public static IReadOnlyList<SkillTreeNodeDefinition> AllNodes
        {
            get
            {
                EnsureInitialized();
                return _nodes;
            }
        }

        public static SkillTreeNodeDefinition GetNode(string skillId)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(skillId)) return null;
            return _byId.TryGetValue(skillId, out var node) ? node : null;
        }

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            BuildNodes();
        }

        private static void BuildNodes()
        {
            _nodes.Clear();
            _byId.Clear();

            var jobRowCounters = new Dictionary<JobType, int>();

            // 1. Registrar todas as 33 skills de JobCatalog.Skills
            foreach (var sk in JobCatalog.Skills)
            {
                if (sk == null || string.IsNullOrEmpty(sk.Id)) continue;
                var (row, col, reqLv, prereqs, arcanaId) = ResolveCoreSkillLayout(sk, jobRowCounters);

                string titleEn = sk.Name;
                string descEn = sk.Description;
                if (CoreSkillEnMap.TryGetValue(sk.Id, out var enPair))
                {
                    titleEn = enPair.titleEn;
                    descEn = enPair.descEn;
                }

                var node = new SkillTreeNodeDefinition
                {
                    SkillId = sk.Id,
                    TitlePt = sk.Name,
                    TitleEn = titleEn,
                    DescriptionPt = sk.Description,
                    DescriptionEn = descEn,
                    JobOwner = sk.OwnerJob,
                    ArcanaClassId = arcanaId,
                    Kind = sk.Kind,
                    TreeRow = row,
                    TreeCol = col,
                    PrerequisiteSkillIds = prereqs,
                    RequiredPrerequisiteRank = ResolveCoreRequiredPrereqRank(sk.Id),
                    IsCapstone = IsCoreCapstoneSkill(sk.Id),
                    RequiredLevel = reqLv,
                    MaxRank = sk.Kind == SkillKind.Passive ? 3 : 5,
                    JpCostPerRank = sk.JpCost > 0 ? sk.JpCost : 40,
                    MpCost = sk.Kind == SkillKind.Active ? Math.Max(ClassSkillBarAndCooldownSystem.MinBasicMpCost, sk.MpCost) : 0,
                    CooldownSeconds = sk.Kind == SkillKind.Active ? Math.Max(ClassSkillBarAndCooldownSystem.MinBasicCooldownSeconds, sk.CooldownSeconds) : 0f,
                    RangeMin = sk.RangeMin,
                    RangeMax = sk.RangeMax,
                    Element = sk.Element,
                    InflictsStatus = sk.InflictsStatus,
                    BasePowerMultiplier = sk.PowerMultiplier,
                    ThumbnailResourcePath = $"Textures/UI/Skills/{sk.Id}"
                };

                if (sk.Id == "passive_atk_up" || sk.Id == "passive_mag_up")
                    node.MaxRank = 5;

                RegisterNode(node);
            }

            // 1B. Árvore ramificada oficial da Classe Base do Protagonista (Herdeiro de ANU — 6 níveis em constelação)
            // Ordem de evolução real:
            //   Row 0 (Col 1): Corte Soberano (raiz)
            //   Row 1 (Col 0 / Col 2): Lâmina do Destino  |  Passo Dimensional
            //   Row 2 (Col 0 / Col 2): Quebra do Casulo (Lâmina Nv.2)  |  Despertar do 3º Olho (Passo Nv.1)
            //   Row 3 (Col 1): Ressonância do Gene Divino (converge Quebra do Casulo + 3º Olho)
            //   Row 4 (Col 1): Julgamento de ANU (Ressonância Nv.2)
            //   Row 5 (Col 1): Espiral da Borboleta Cósmica (Capstone · Julgamento Nv.2)
            AetherChroniclesCatalog.EnsureInitialized();
            var protClass = AetherChroniclesCatalog.ProtagonistClass;
            if (protClass != null && protClass.ActiveSkills != null)
            {
                for (int i = 0; i < protClass.ActiveSkills.Count; i++)
                {
                    var psk = protClass.ActiveSkills[i];
                    if (psk == null || string.IsNullOrEmpty(psk.Id)) continue;
                    if (_byId.TryGetValue(psk.Id, out var existingP))
                    {
                        existingP.ArcanaClassId = protClass.Id;
                        existingP.RequiredLevel = Math.Max(1, psk.RequiredLevel);
                        existingP.MpCost = Math.Max(ClassSkillBarAndCooldownSystem.MinBasicMpCost, psk.MpCost);
                        existingP.CooldownSeconds = Math.Max(ClassSkillBarAndCooldownSystem.MinBasicCooldownSeconds, psk.CooldownSeconds);
                        ApplyProtagonistTreePlacement(existingP, i);
                        existingP.ThumbnailResourcePath = $"Textures/UI/Skills/{ClassSkillBarAndCooldownSystem.ResolveIconKey(psk.Id)}";
                    }
                    else
                    {
                        string titleEn = psk.Name;
                        string descEn = psk.Mechanics ?? "";
                        if (CoreSkillEnMap.TryGetValue(psk.Id, out var enPair))
                        {
                            titleEn = enPair.titleEn;
                            descEn = enPair.descEn;
                        }
                        int reqLv = Math.Max(1, psk.RequiredLevel);
                        var newNode = new SkillTreeNodeDefinition
                        {
                            SkillId = psk.Id,
                            TitlePt = psk.Name,
                            TitleEn = titleEn,
                            DescriptionPt = psk.Mechanics ?? "",
                            DescriptionEn = descEn,
                            JobOwner = JobType.Colonist,
                            ArcanaClassId = protClass.Id,
                            Kind = SkillKind.Active,
                            RequiredLevel = reqLv,
                            MaxRank = 5,
                            JpCostPerRank = 80 + (reqLv * 3),
                            MpCost = Math.Max(ClassSkillBarAndCooldownSystem.MinBasicMpCost, psk.MpCost),
                            CooldownSeconds = Math.Max(ClassSkillBarAndCooldownSystem.MinBasicCooldownSeconds, psk.CooldownSeconds),
                            RangeMin = 1,
                            RangeMax = Math.Max(1, psk.RangeMax),
                            Element = psk.Element,
                            InflictsStatus = psk.InflictsStatus,
                            BasePowerMultiplier = ClassSkillBarAndCooldownSystem.ResolveCombatPowerMultiplier(psk.Id),
                            ThumbnailResourcePath = ResolveUniqueSkillThumbnailPath(psk.Id, protClass.Id, null)
                        };
                        ApplyProtagonistTreePlacement(newNode, i);
                        RegisterNode(newNode);
                    }
                }
            }

            // 1B. Registrar habilidades da Classe Especial Secreta (Arconte do Éter) na árvore de magias
            var specialClass = AetherChroniclesCatalog.SpecialCosmicMageClass;
            if (specialClass != null && specialClass.ActiveSkills != null)
            {
                for (int i = 0; i < specialClass.ActiveSkills.Count; i++)
                {
                    var ssk = specialClass.ActiveSkills[i];
                    if (ssk == null || string.IsNullOrEmpty(ssk.Id)) continue;
                    if (_byId.TryGetValue(ssk.Id, out var existingS))
                    {
                        existingS.ArcanaClassId = specialClass.Id;
                        existingS.RequiredLevel = Math.Max(1, ssk.RequiredLevel);
                        existingS.MpCost = Math.Max(ClassSkillBarAndCooldownSystem.MinBasicMpCost, ssk.MpCost);
                        existingS.CooldownSeconds = Math.Max(ClassSkillBarAndCooldownSystem.MinBasicCooldownSeconds, ssk.CooldownSeconds);
                        existingS.TreeRow = i;
                        existingS.TreeCol = 1;
                        existingS.IsCapstone = i == specialClass.ActiveSkills.Count - 1;
                        existingS.PrerequisiteSkillIds.Clear();
                        if (i > 0) existingS.PrerequisiteSkillIds.Add(specialClass.ActiveSkills[i - 1].Id);
                        existingS.ThumbnailResourcePath = $"Textures/UI/Skills/{ClassSkillBarAndCooldownSystem.ResolveIconKey(ssk.Id)}";
                    }
                }
            }

            // 1C. Registrar Raiz de Habilidades do Personagem Principal (Clone: Sol, Vazio e Eterno — 3 × 7 = 21 nós em constelação)
            ClonePathCatalog.EnsureInitialized();
            foreach (var cpath in ClonePathCatalog.AllPaths)
            {
                if (cpath == null || cpath.Skills == null) continue;
                for (int i = 0; i < cpath.Skills.Count; i++)
                {
                    var csk = cpath.Skills[i];
                    if (csk == null || string.IsNullOrEmpty(csk.SkillId)) continue;
                    if (_byId.TryGetValue(csk.SkillId, out var existingC))
                    {
                        existingC.ArcanaClassId = cpath.PathId;
                        existingC.TitlePt = csk.TitlePt;
                        existingC.TitleEn = csk.TitleEn;
                        existingC.DescriptionPt = csk.DescriptionPt;
                        existingC.DescriptionEn = csk.DescriptionEn;
                        existingC.TreeRow = csk.TreeRow;
                        existingC.TreeCol = csk.TreeCol;
                        existingC.PrerequisiteSkillIds.Clear();
                        if (csk.PrerequisiteSkillIds != null)
                        {
                            for (int p = 0; p < csk.PrerequisiteSkillIds.Length; p++)
                                existingC.PrerequisiteSkillIds.Add(csk.PrerequisiteSkillIds[p]);
                        }
                        existingC.RequiredPrerequisiteRank = Math.Max(1, csk.RequiredPrerequisiteRank);
                        existingC.IsCapstone = csk.IsCapstone;
                        existingC.RequiredLevel = Math.Max(1, csk.RequiredLevel);
                        existingC.MaxRank = Math.Max(1, csk.MaxRank);
                        existingC.JpCostPerRank = Math.Max(0, csk.JpCostPerRank);
                        existingC.MpCost = Math.Max(ClassSkillBarAndCooldownSystem.MinBasicMpCost, csk.MpCost);
                        existingC.CooldownSeconds = Math.Max(5f, csk.CooldownSeconds);
                        existingC.RangeMin = Math.Max(1, csk.RangeMin);
                        existingC.RangeMax = Math.Max(1, csk.RangeMax);
                        existingC.Element = csk.Element;
                        existingC.InflictsStatus = csk.InflictsStatus;
                        existingC.BasePowerMultiplier = csk.PowerMultiplier;
                        existingC.ThumbnailResourcePath = csk.ThumbnailResourcePath;
                    }
                    else
                    {
                        var prereqs = new List<string>();
                        if (csk.PrerequisiteSkillIds != null)
                        {
                            for (int p = 0; p < csk.PrerequisiteSkillIds.Length; p++)
                                prereqs.Add(csk.PrerequisiteSkillIds[p]);
                        }
                        RegisterNode(new SkillTreeNodeDefinition
                        {
                            SkillId = csk.SkillId,
                            TitlePt = csk.TitlePt,
                            TitleEn = csk.TitleEn,
                            DescriptionPt = csk.DescriptionPt,
                            DescriptionEn = csk.DescriptionEn,
                            JobOwner = JobType.Colonist,
                            ArcanaClassId = cpath.PathId,
                            Kind = SkillKind.Active,
                            TreeRow = csk.TreeRow,
                            TreeCol = csk.TreeCol,
                            PrerequisiteSkillIds = prereqs,
                            RequiredPrerequisiteRank = Math.Max(1, csk.RequiredPrerequisiteRank),
                            IsCapstone = csk.IsCapstone,
                            RequiredLevel = Math.Max(1, csk.RequiredLevel),
                            MaxRank = Math.Max(1, csk.MaxRank),
                            JpCostPerRank = Math.Max(0, csk.JpCostPerRank),
                            MpCost = Math.Max(ClassSkillBarAndCooldownSystem.MinBasicMpCost, csk.MpCost),
                            CooldownSeconds = Math.Max(5f, csk.CooldownSeconds),
                            RangeMin = Math.Max(1, csk.RangeMin),
                            RangeMax = Math.Max(1, csk.RangeMax),
                            Element = csk.Element,
                            InflictsStatus = csk.InflictsStatus,
                            BasePowerMultiplier = csk.PowerMultiplier,
                            ThumbnailResourcePath = csk.ThumbnailResourcePath
                        });
                    }
                }
            }

            // 2. Registrar habilidades das 22 Classes Arcanas em árvore ramificada real (deduplicando ora_* que já está em JobCatalog)
            foreach (var arc in AetherChroniclesCatalog.AllClasses)
            {
                if (arc == null || arc.ActiveSkills == null) continue;
                var orderedIds = new List<string>(arc.ActiveSkills.Count);
                for (int i = 0; i < arc.ActiveSkills.Count; i++)
                {
                    var ask = arc.ActiveSkills[i];
                    if (ask != null && !string.IsNullOrEmpty(ask.Id))
                        orderedIds.Add(ask.Id);
                }

                for (int i = 0; i < arc.ActiveSkills.Count; i++)
                {
                    var ask = arc.ActiveSkills[i];
                    if (ask == null || string.IsNullOrEmpty(ask.Id)) continue;

                    if (_byId.TryGetValue(ask.Id, out var existing))
                    {
                        if (string.IsNullOrEmpty(existing.ArcanaClassId))
                            existing.ArcanaClassId = arc.Id;
                        if (string.Equals(existing.ThumbnailResourcePath, DefaultWhiteMockPath, StringComparison.OrdinalIgnoreCase))
                            existing.ThumbnailResourcePath = ResolveArcanaThumbnailPath(arc.Id);
                        continue;
                    }

                    int row;
                    int col;
                    List<string> prereqs;
                    int reqPreRank;
                    bool isCapstone;
                    if (string.Equals(ask.Id, PhysicsDefyingSpellRules.ChronoRewindStrikeId, StringComparison.OrdinalIgnoreCase))
                    {
                        // Preenche simetricamente o slot vazio (3,2) da constelação do Oráculo Quântico sem colisão!
                        row = 3;
                        col = 2;
                        prereqs = new List<string> { "ora_accelerate_pulse" };
                        reqPreRank = 1;
                        isCapstone = false;
                    }
                    else
                    {
                        ResolveBranchingClassNodePlacement(i, orderedIds, out row, out col, out prereqs, out reqPreRank, out isCapstone);
                    }

                    string arcTitleEn = $"{ask.Name} ({arc.BaseJobName})";
                    string arcDescEn = $"[{arc.BaseJobName}] {ask.Mechanics}";
                    if (CoreSkillEnMap.TryGetValue(ask.Id, out var arcEnPair))
                    {
                        arcTitleEn = arcEnPair.titleEn;
                        arcDescEn = arcEnPair.descEn;
                    }

                    int reqLv = Math.Max(1, ask.RequiredLevel);
                    var node = new SkillTreeNodeDefinition
                    {
                        SkillId = ask.Id,
                        TitlePt = ask.Name,
                        TitleEn = arcTitleEn,
                        DescriptionPt = ask.Mechanics,
                        DescriptionEn = arcDescEn,
                        JobOwner = arc.MappedCoreJob,
                        ArcanaClassId = arc.Id,
                        Kind = SkillKind.Active,
                        TreeRow = row,
                        TreeCol = col,
                        PrerequisiteSkillIds = prereqs,
                        RequiredPrerequisiteRank = reqPreRank,
                        IsCapstone = isCapstone,
                        RequiredLevel = reqLv,
                        MaxRank = 5,
                        JpCostPerRank = 60 + (reqLv * 2),
                        MpCost = Math.Max(ClassSkillBarAndCooldownSystem.MinBasicMpCost, ask.MpCost),
                        CooldownSeconds = Math.Max(ClassSkillBarAndCooldownSystem.MinBasicCooldownSeconds, ask.CooldownSeconds),
                        RangeMin = 1,
                        RangeMax = Math.Max(1, ask.RangeMax),
                        Element = ask.Element,
                        InflictsStatus = ask.InflictsStatus,
                        BasePowerMultiplier = 1.15f + (reqLv / 90f) * 1.15f,
                        ThumbnailResourcePath = ResolveUniqueSkillThumbnailPath(ask.Id, arc.Id, null)
                    };
                    RegisterNode(node);
                }
            }

            // 3. Registrar habilidades dos 9 Arquétipos Lendários em árvore ramificada real
            foreach (var leg in AetherChroniclesCatalog.AllLegendaries)
            {
                if (leg == null || leg.UniqueSkills == null) continue;
                var orderedIds = new List<string>(leg.UniqueSkills.Count);
                for (int i = 0; i < leg.UniqueSkills.Count; i++)
                {
                    var lsk = leg.UniqueSkills[i];
                    if (lsk != null && !string.IsNullOrEmpty(lsk.Id))
                        orderedIds.Add(lsk.Id);
                }

                for (int i = 0; i < leg.UniqueSkills.Count; i++)
                {
                    var lsk = leg.UniqueSkills[i];
                    if (lsk == null || string.IsNullOrEmpty(lsk.Id)) continue;
                    if (_byId.ContainsKey(lsk.Id)) continue;

                    ResolveBranchingClassNodePlacement(i, orderedIds, out int row, out int col, out var prereqs, out int reqPreRank, out bool isCapstone);

                    int reqLv = Math.Max(1, lsk.RequiredLevel);
                    var node = new SkillTreeNodeDefinition
                    {
                        SkillId = lsk.Id,
                        TitlePt = lsk.Name,
                        TitleEn = $"{lsk.Name} ({leg.Name})",
                        DescriptionPt = lsk.Mechanics,
                        DescriptionEn = $"[Legendary] {lsk.Mechanics}",
                        JobOwner = JobType.StarPaladin,
                        LegendaryId = leg.Id,
                        Kind = SkillKind.Active,
                        TreeRow = row,
                        TreeCol = col,
                        PrerequisiteSkillIds = prereqs,
                        RequiredPrerequisiteRank = reqPreRank,
                        IsCapstone = isCapstone,
                        RequiredLevel = reqLv,
                        MaxRank = 5,
                        JpCostPerRank = 85 + (reqLv * 2),
                        MpCost = Math.Max(ClassSkillBarAndCooldownSystem.MinBasicMpCost, lsk.MpCost),
                        CooldownSeconds = Math.Max(ClassSkillBarAndCooldownSystem.MinBasicCooldownSeconds, lsk.CooldownSeconds),
                        RangeMin = 1,
                        RangeMax = Math.Max(1, lsk.RangeMax),
                        Element = lsk.Element,
                        InflictsStatus = lsk.InflictsStatus,
                        BasePowerMultiplier = 1.35f + (reqLv / 90f) * 1.30f,
                        ThumbnailResourcePath = ResolveUniqueSkillThumbnailPath(lsk.Id, null, leg.Id)
                    };
                    RegisterNode(node);
                }
            }

            AssignDamageTypes();
        }

        /// <summary>Define o tipo de dano (Físico/Mágico/Misto/Cura/Suporte) de cada nó a partir dos dados do catálogo.</summary>
        private static void AssignDamageTypes()
        {
            for (int i = 0; i < _nodes.Count; i++)
            {
                var n = _nodes[i];
                var job = JobCatalog.GetSkill(n.SkillId);
                bool? catalogMagic = job != null ? (bool?)job.IsMagical : null;
                string mech = !string.IsNullOrEmpty(n.DescriptionPt) ? n.DescriptionPt : (job != null ? job.Description : "");
                bool isHeal = job != null && job.IsHeal;
                bool isBuff = false;
                n.DamageType = SkillDamageTypeRules.Classify(
                    n.SkillId, n.Element, n.Kind == SkillKind.Passive, isHeal, isBuff, catalogMagic, n.TitlePt, mech);
            }
        }

        private static void ApplyProtagonistTreePlacement(SkillTreeNodeDefinition node, int fallbackIndex)
        {
            if (node == null) return;
            switch (node.SkillId)
            {
                case "anu_corte_soberano":
                    node.TreeRow = 0; node.TreeCol = 1;
                    node.PrerequisiteSkillIds = new List<string>();
                    node.RequiredPrerequisiteRank = 1;
                    node.IsCapstone = false;
                    break;
                case "anu_lamina_astral":
                    node.TreeRow = 1; node.TreeCol = 0;
                    node.PrerequisiteSkillIds = new List<string> { "anu_corte_soberano" };
                    node.RequiredPrerequisiteRank = 1;
                    node.IsCapstone = false;
                    break;
                case "anu_passo_dimensional":
                    node.TreeRow = 1; node.TreeCol = 2;
                    node.PrerequisiteSkillIds = new List<string> { "anu_corte_soberano" };
                    node.RequiredPrerequisiteRank = 1;
                    node.IsCapstone = false;
                    break;
                case "anu_quebra_casulo":
                    node.TreeRow = 2; node.TreeCol = 0;
                    node.PrerequisiteSkillIds = new List<string> { "anu_lamina_astral" };
                    node.RequiredPrerequisiteRank = 2;
                    node.IsCapstone = false;
                    break;
                case "anu_terceiro_olho":
                    node.TreeRow = 2; node.TreeCol = 2;
                    node.PrerequisiteSkillIds = new List<string> { "anu_passo_dimensional" };
                    node.RequiredPrerequisiteRank = 1;
                    node.IsCapstone = false;
                    break;
                case "anu_ressonancia_cristal":
                    node.TreeRow = 3; node.TreeCol = 1;
                    node.PrerequisiteSkillIds = new List<string> { "anu_quebra_casulo", "anu_terceiro_olho" };
                    node.RequiredPrerequisiteRank = 1;
                    node.IsCapstone = false;
                    break;
                case "anu_julgamento_anu":
                    node.TreeRow = 4; node.TreeCol = 1;
                    node.PrerequisiteSkillIds = new List<string> { "anu_ressonancia_cristal" };
                    node.RequiredPrerequisiteRank = 2;
                    node.IsCapstone = false;
                    break;
                case "anu_espiral_borboleta":
                    node.TreeRow = 5; node.TreeCol = 1;
                    node.PrerequisiteSkillIds = new List<string> { "anu_julgamento_anu" };
                    node.RequiredPrerequisiteRank = 2;
                    node.IsCapstone = true;
                    break;
                case "anu_convergencia_prismatica":
                    node.TreeRow = 6; node.TreeCol = 1;
                    node.PrerequisiteSkillIds = new List<string> { "anu_espiral_borboleta" };
                    node.RequiredPrerequisiteRank = 1;
                    node.IsCapstone = false;
                    break;
                case "anu_singularidade_soberana":
                    node.TreeRow = 7; node.TreeCol = 1;
                    node.PrerequisiteSkillIds = new List<string> { "anu_convergencia_prismatica" };
                    node.RequiredPrerequisiteRank = 2;
                    node.IsCapstone = true;
                    break;
                default:
                    node.TreeRow = fallbackIndex;
                    node.TreeCol = 1;
                    break;
            }
        }

        private static void ResolveBranchingClassNodePlacement(
            int index,
            List<string> orderedIds,
            out int row,
            out int col,
            out List<string> prereqs,
            out int reqPreRank,
            out bool isCapstone)
        {
            prereqs = new List<string>();
            reqPreRank = 1;
            int total = orderedIds.Count;
            isCapstone = total >= 3 && index == total - 1;

            if (index == 0)
            {
                row = 0; col = 1;
                return;
            }
            if (index == 1)
            {
                row = 1; col = 0;
                prereqs.Add(orderedIds[0]);
                return;
            }
            if (index == 2)
            {
                row = 1; col = 2;
                prereqs.Add(orderedIds[0]);
                return;
            }
            if (index == 3)
            {
                row = 2; col = 0;
                prereqs.Add(orderedIds[1]);
                reqPreRank = 2;
                return;
            }
            if (index == 4)
            {
                row = 2; col = 2;
                prereqs.Add(orderedIds[2]);
                return;
            }
            if (index == 5)
            {
                row = 3; col = 1;
                prereqs.Add(orderedIds[3]);
                prereqs.Add(orderedIds[4]);
                return;
            }
            row = 3 + (index - 5);
            col = 1;
            prereqs.Add(orderedIds[index - 1]);
            reqPreRank = 2;
        }

        private static int ResolveCoreRequiredPrereqRank(string skillId)
        {
            switch (skillId)
            {
                case "skill_grad_tier2":
                case "skill_grad_tier3":
                case "skill_species_void_rift":
                    return 2;
                default:
                    return 1;
            }
        }

        private static bool IsCoreCapstoneSkill(string skillId)
        {
            switch (skillId)
            {
                case "skill_grad_tier3":
                case "skill_species_void_rift":
                case "ora_temporal_collapse":
                    return true;
                default:
                    return false;
            }
        }

        // Mapa oficial de ícones únicos 256x256 (169 ícones em Resources/Textures/UI/Skills/) para uso múltiplo
        // (Árvore de Habilidades, HUD de Combate e Badges dos 702 Amuletos/Colares de Skills!)
        private static readonly Dictionary<string, string> UniqueSkillIconAliasMap =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                // Sucateiro (00)
                ["suc_stone"] = "suc_shrapnel",
                ["suc_salve"] = "suc_first_aid",
                // Bio-Alquimista (01)
                ["alq_soro"] = "alq_nanosoro",
                ["alq_eter"] = "alq_eter_cell",
                ["alq_purif"] = "alq_antitoxin",
                ["alq_desfib"] = "alq_defib",
                // Luminar (02)
                ["lum_cure"] = "lum_restore",
                ["lum_raise"] = "lum_resurrect",
                ["lum_reraise"] = "lum_resurrect",
                ["lum_prot"] = "lum_protect",
                ["lum_esuna"] = "lum_purify",
                // Terraformador (03)
                ["ter_biomas"] = "ter_planet_pulse",
                // Vanguarda (04)
                ["van_rend_eq"] = "van_break_weapon",
                ["van_rend_st"] = "van_kinetic_brake",
                // Emissário (05)
                ["emi_rec"] = "emi_inspire",
                ["emi_freq"] = "emi_verdict_doom",
                // Sintetizador (06)
                ["sin_song"] = "sin_cosmic_symphony",
                // Lançador Orbital (07)
                ["lan_jump"] = "lan_orbital_drop",
                // Psiônico (09)
                ["psi_debuffs"] = "psi_confuse",
                ["psi_faith"] = "psi_atheist",
                // Cronomante Estelar (10)
                ["cro_stop"] = "cro_slow",
                ["cro_grav_util"] = "cro_float",
                ["cro_quick"] = "cro_reflect",
                ["cro_grav"] = "cro_gravity",
                // Ronin de Cristal (11)
                ["ron_atk"] = "ron_ashura",
                ["ron_sup"] = "ron_masamune",
                // Saqueador (12)
                ["saq_steal"] = "saq_steal_gear",
                // Atirador de Fótons (16)
                ["ati_carga"] = "ati_focused_shot",
                // Tecelã de Néon (17)
                ["tec_dance"] = "tec_entropy_dance",
                // Espectro de Fase (18)
                ["esp_throw"] = "esp_shuriken",
                // Invocador Cósmico (19)
                ["inv_elem"] = "inv_titan_solar",
                ["inv_sup"] = "inv_aegis_prism",
                ["inv_ult"] = "inv_bahamut",
                // Heróis Lendários (L2, L4, L5, L6, L7, L8, L9)
                ["leg_orl_all"] = "leg_orl_trinity_blade",
                ["leg_beo_cuts"] = "leg_beo_blind_blade",
                ["leg_rei_breath"] = "leg_rei_solar_breath",
                ["leg_rei_bond"] = "leg_rei_cryo_breath",
                ["leg_mel_crush"] = "leg_mel_system_crash",
                ["leg_cld_ult"] = "leg_cld_omnislash",
                ["leg_gem_storm"] = "leg_gem_eclipse",
                ["leg_bal_snipe"] = "leg_bal_leg_snipe",
                // Weapon Skills FFXI (10 técnicas de TP 1000–3000): cada uma tem ícone próprio Textures/UI/Skills/ws_*.png (sem alias)
                // t822u: Coroa (sol_manto_solar) e Sobrecarga (suc_focus) — ícones AAA novos servidos por nome novo,
                // para nenhum cache/caminho antigo devolver a arte anterior.
                ["sol_manto_solar"] = "sol_manto_solar_coroa_fogo",
                ["suc_focus"] = "suc_focus_sobrecarga_raio",
                // Ações Táticas & Atalhos do HUD de Combate / Arena 360°
                ["action_engage"] = "skill_basic_strike",
                ["action_move"] = "passive_move_plus",
                ["action_pause"] = "ora_time_dilation",
                ["action_wait"] = "skill_haste_pulse",
                ["action_switch_unit"] = "hol_phase_swap",
                ["action_potion_bag"] = "alq_nanosoro",
                ["action_sneak_trick"] = "saq_backstab",
                ["action_utsusemi"] = "esp_utsusemi",
                ["action_high_jump"] = "lan_low_jump",
                ["action_super_jump"] = "lan_orbital_drop",
                ["action_rollback"] = "ora_rollback",
                ["action_slow_stop"] = "cro_slow",
                ["action_knockback"] = "mon_shock",
                ["action_gearswap_tp"] = "suc_focus",
                ["action_gearswap_dt"] = "skill_aegis_guard",
                ["action_gearswap_idle"] = "lum_protect",
                ["action_monk_toggle"] = "arc_08_cibermonge",
                ["action_admin_panel"] = "ora_accelerate_pulse"
            };

        public static string ResolveUniqueSkillThumbnailPath(string skillId, string arcanaFallback = null, string legendaryFallback = null)
        {
            if (!string.IsNullOrEmpty(skillId))
            {
                if (UniqueSkillIconAliasMap.TryGetValue(skillId, out var mappedName))
                    return $"Textures/UI/Skills/{mappedName}";
                return $"Textures/UI/Skills/{skillId}";
            }
            if (!string.IsNullOrEmpty(arcanaFallback)) return ResolveArcanaThumbnailPath(arcanaFallback);
            if (!string.IsNullOrEmpty(legendaryFallback)) return ResolveLegendaryThumbnailPath(legendaryFallback);
            return DefaultWhiteMockPath;
        }

        public static string ResolveArcanaThumbnailPath(string arcanaId)
        {
            if (string.IsNullOrEmpty(arcanaId)) return DefaultWhiteMockPath;
            switch (arcanaId.ToLowerInvariant())
            {
                case "sucateiro": return "Textures/UI/Skills/arc_00_sucateiro";
                case "bio_alquimista": return "Textures/UI/Skills/arc_01_bio_alquimista";
                case "luminar": return "Textures/UI/Skills/arc_02_luminar";
                case "terraformador": return "Textures/UI/Skills/arc_03_terraformador";
                case "vanguarda": return "Textures/UI/Skills/arc_04_vanguarda";
                case "emissario": return "Textures/UI/Skills/arc_05_emissario";
                case "sintetizador": return "Textures/UI/Skills/arc_06_sintetizador";
                case "lancador_orbital": return "Textures/UI/Skills/arc_07_lancador_orbital";
                case "cibermonge": return "Textures/UI/Skills/arc_08_cibermonge";
                case "psionico": return "Textures/UI/Skills/arc_09_psionico";
                case "cronomante_estelar": return "Textures/UI/Skills/arc_10_cronomante_estelar";
                case "ronin_cristal": return "Textures/UI/Skills/arc_11_ronin_cristal";
                case "saqueador": return "Textures/UI/Skills/arc_12_saqueador";
                case "cavaleiro_vazio": return "Textures/UI/Skills/arc_13_cavaleiro_vazio";
                case "oraculo_quantico": return "Textures/UI/Skills/arc_14_oraculo_quantico";
                case "arcanista_plasma": return "Textures/UI/Skills/arc_15_arcanista_plasma";
                case "atirador_fotons": return "Textures/UI/Skills/arc_16_atirador_fotons";
                case "tecela_neon": return "Textures/UI/Skills/arc_17_tecela_neon";
                case "espectro_fase": return "Textures/UI/Skills/arc_18_espectro_fase";
                case "invocador_cosmico": return "Textures/UI/Skills/arc_19_invocador_cosmico";
                case "holografico": return "Textures/UI/Skills/arc_20_holografico";
                case "nucleo_primordial": return "Textures/UI/Skills/arc_21_nucleo_primordial";
                default: return DefaultWhiteMockPath;
            }
        }

        public static string ResolveLegendaryThumbnailPath(string legendaryId)
        {
            if (string.IsNullOrEmpty(legendaryId)) return DefaultWhiteMockPath;
            switch (legendaryId.ToLowerInvariant())
            {
                case "paladina_solar": return "Textures/UI/Skills/leg_01_paladina_solar";
                case "grao_arquiteto_lamina": return "Textures/UI/Skills/leg_02_grao_arquiteto";
                case "engenheiro_balistico": return "Textures/UI/Skills/leg_03_engenheiro_balistico";
                case "inquisidor_psionico": return "Textures/UI/Skills/leg_04_inquisidor_psionico";
                case "hibrida_draconica": return "Textures/UI/Skills/leg_05_hibrida_draconica";
                case "quebradora_sistemas": return "Textures/UI/Skills/leg_06_quebradora_sistemas";
                case "mercenario_dimensional": return "Textures/UI/Skills/leg_07_mercenario_dimensional";
                case "gemeos_anomalia": return "Textures/UI/Skills/leg_08_gemeos_anomalia";
                case "corsario_estelar": return "Textures/UI/Skills/leg_09_corsario_estelar";
                default: return DefaultWhiteMockPath;
            }
        }

        private static (int row, int col, int reqLv, List<string> prereqs, string arcanaId) ResolveCoreSkillLayout(
            SkillDefinition sk,
            Dictionary<JobType, int> jobCounters)
        {
            switch (sk.Id)
            {
                // Colonist — Ramo 0: Tática & Graduação | Ramo 1: Bio-Suporte | Ramo 2: Afinidade Elemental/Espécie
                case "skill_basic_strike": return (0, 0, 1, new List<string>(), "");
                case "passive_jp_boost": return (1, 0, 10, new List<string> { "skill_basic_strike" }, "");
                case "skill_grad_tier1": return (2, 0, 15, new List<string> { "passive_jp_boost" }, "");
                case "skill_grad_tier2": return (3, 0, 45, new List<string> { "skill_grad_tier1" }, "");
                case "skill_grad_tier3": return (4, 0, 80, new List<string> { "skill_grad_tier2" }, "");

                case "skill_first_aid": return (0, 1, 5, new List<string>(), "");
                case "skill_revive_spark": return (1, 1, 20, new List<string> { "skill_first_aid" }, "");

                case "skill_species_acid_gel": return (0, 2, 1, new List<string>(), "");
                case "skill_species_prism_shard": return (1, 2, 6, new List<string> { "skill_species_acid_gel" }, "");
                case "skill_species_magma_eruption": return (2, 2, 12, new List<string> { "skill_species_prism_shard" }, "");
                case "skill_species_tidal_surge": return (3, 2, 22, new List<string> { "skill_species_magma_eruption" }, "");
                case "skill_species_void_rift": return (4, 2, 35, new List<string> { "skill_species_tidal_surge" }, "");

                // Vanguard
                case "skill_shield_bash": return (0, 1, 1, new List<string>(), "");
                case "skill_aegis_guard": return (1, 0, 15, new List<string> { "skill_shield_bash" }, "");
                case "passive_atk_up": return (1, 2, 25, new List<string> { "skill_shield_bash" }, "");

                // BioMage
                case "skill_flare_burst": return (0, 1, 1, new List<string>(), "");
                case "skill_volt_chain": return (1, 0, 15, new List<string> { "skill_flare_burst" }, "");
                case "passive_mag_up": return (1, 2, 25, new List<string> { "skill_flare_burst" }, "");

                // StarRanger
                case "skill_sniper_shot": return (0, 1, 1, new List<string>(), "");
                case "passive_move_plus": return (1, 1, 20, new List<string> { "skill_sniper_shot" }, "");

                // AeroTactician
                case "skill_haste_pulse": return (0, 1, 1, new List<string>(), "");
                case "passive_jump_plus": return (1, 1, 20, new List<string> { "skill_haste_pulse" }, "");

                // StarPaladin
                case "skill_holy_nova": return (0, 1, 35, new List<string>(), "");
                case "passive_auto_shield": return (1, 1, 50, new List<string> { "skill_holy_nova" }, "");

                // VoidChronomancer
                case "skill_meteor_drop": return (0, 1, 60, new List<string>(), "");
                case "passive_ct_quick": return (1, 1, 70, new List<string> { "skill_meteor_drop" }, "");

                // Oráculo Quântico: ordem crescente Lv. 1 -> 5 -> 15 -> 25 -> 45 -> 68 -> 90 em árvore ramificada
                case "ora_chrono_dart": return (0, 1, 1, new List<string>(), "oraculo_quantico");
                case "ora_time_dilation": return (1, 0, 15, new List<string> { "ora_chrono_dart" }, "oraculo_quantico");
                case "ora_echo_cast": return (1, 2, 5, new List<string> { "ora_chrono_dart" }, "oraculo_quantico");
                case "ora_stasis_prison": return (2, 0, 25, new List<string> { "ora_time_dilation" }, "oraculo_quantico");
                case "ora_accelerate_pulse": return (2, 2, 45, new List<string> { "ora_echo_cast" }, "oraculo_quantico");
                case "ora_rollback": return (3, 0, 68, new List<string> { "ora_stasis_prison" }, "oraculo_quantico");
                case "ora_temporal_collapse": return (4, 1, 90, new List<string> { "ora_stasis_prison", "ora_rollback" }, "oraculo_quantico");
            }

            jobCounters.TryGetValue(sk.OwnerJob, out int idx);
            jobCounters[sk.OwnerJob] = idx + 1;
            return (3 + (idx / 3), idx % 3, 1, new List<string>(), "");
        }

        private static void RegisterNode(SkillTreeNodeDefinition node)
        {
            _nodes.Add(node);
            _byId[node.SkillId] = node;
        }

        public static List<SkillTreeNodeDefinition> GetNodesForJob(JobType job)
        {
            EnsureInitialized();
            var list = new List<SkillTreeNodeDefinition>();
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (_nodes[i].JobOwner == job
                    && string.IsNullOrEmpty(_nodes[i].LegendaryId)
                    && !ClonePathCatalog.IsClonePathId(_nodes[i].ArcanaClassId))
                    list.Add(_nodes[i]);
            }
            list.Sort(CompareNodeLayout);
            return list;
        }

        public static List<SkillTreeNodeDefinition> GetNodesForArcanaClass(string arcanaClassId)
        {
            EnsureInitialized();
            var list = new List<SkillTreeNodeDefinition>();
            if (string.IsNullOrEmpty(arcanaClassId)) return list;
            for (int i = 0; i < _nodes.Count; i++)
            {
                if (string.Equals(_nodes[i].ArcanaClassId, arcanaClassId, StringComparison.OrdinalIgnoreCase))
                    list.Add(_nodes[i]);
            }
            list.Sort(CompareNodeLayout);
            return list;
        }

        public static List<SkillTreeNodeDefinition> GetNodesForUnit(CombatUnitState unit)
        {
            EnsureInitialized();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list = new List<SkillTreeNodeDefinition>();

            void AddIfMatch(SkillTreeNodeDefinition n)
            {
                if (n != null && seen.Add(n.SkillId))
                    list.Add(n);
            }

            if (unit == null)
            {
                foreach (var n in _nodes) AddIfMatch(n);
                list.Sort(CompareNodeLayout);
                return list;
            }

            foreach (var n in _nodes)
            {
                bool matchesJob = string.IsNullOrEmpty(n.ArcanaClassId) && string.IsNullOrEmpty(n.LegendaryId) &&
                                  (n.JobOwner == unit.ActiveJob || n.JobOwner == unit.SecondaryJob);
                bool matchesArcana = !string.IsNullOrEmpty(n.ArcanaClassId) &&
                                     string.Equals(n.ArcanaClassId, unit.ArcanaClassId, StringComparison.OrdinalIgnoreCase);
                bool matchesBaseTier = IsBaseTierNodeForUnit(unit, n);
                bool alreadyUnlocked = unit.GetSkillRank(n.SkillId) > 0;
                if (matchesJob || matchesArcana || matchesBaseTier || alreadyUnlocked)
                    AddIfMatch(n);
            }

            // Garante que nós genéricos do Job ativo/secundário apareçam sem vazar skills de outra Classe Arcana,
            // Lendária, Secreta, Herdeiro ou Caminho do Clone.
            foreach (var n in _nodes)
            {
                if (ClonePathCatalog.IsClonePathId(n.ArcanaClassId)) continue;
                if (!string.IsNullOrEmpty(n.ArcanaClassId) || !string.IsNullOrEmpty(n.LegendaryId)) continue;
                if (n.JobOwner == unit.ActiveJob || n.JobOwner == unit.SecondaryJob)
                    AddIfMatch(n);
            }

            list.Sort(CompareNodeLayout);
            return list;
        }

        private static int CompareNodeLayout(SkillTreeNodeDefinition a, SkillTreeNodeDefinition b)
        {
            int c = a.RequiredLevel.CompareTo(b.RequiredLevel);
            if (c != 0) return c;
            c = a.TreeRow.CompareTo(b.TreeRow);
            if (c != 0) return c;
            c = a.TreeCol.CompareTo(b.TreeCol);
            if (c != 0) return c;
            return string.Compare(a.SkillId, b.SkillId, StringComparison.OrdinalIgnoreCase);
        }

        public static int GetRank(CombatUnitState unit, string skillId)
        {
            return unit != null ? unit.GetSkillRank(skillId) : 0;
        }

        public static float GetRankPowerMultiplier(int rank)
        {
            return rank <= 1 ? 1.0f : 1.0f + (rank - 1) * 0.15f;
        }

        public static bool IsSkillAscended(CombatUnitState unit, string skillId)
        {
            return unit != null && unit.IsSkillTranscended(skillId);
        }

        /// <summary>Multiplicador real de poder: Nível na árvore × bônus lendário (1,65x se Ascendida).</summary>
        public static float GetEffectiveSkillPowerMultiplier(CombatUnitState unit, string skillId)
        {
            if (unit == null) return 1.0f;
            float rankMul = GetRankPowerMultiplier(unit.GetSkillRank(skillId));
            return unit.IsSkillTranscended(skillId)
                ? rankMul * SkillAscensionConstants.LegendaryPowerMultiplier
                : rankMul;
        }

        public static float GetEffectiveCooldown(CombatUnitState unit, string skillId, float baseCooldown)
        {
            if (baseCooldown <= 0f) return 0f;
            return unit != null && unit.IsSkillTranscended(skillId)
                ? Math.Max(0.25f, baseCooldown * SkillAscensionConstants.LegendaryCooldownScale)
                : baseCooldown;
        }

        public static int GetEffectiveMpCost(CombatUnitState unit, string skillId, int baseMpCost)
        {
            if (baseMpCost <= 0) return 0;
            return unit != null && unit.IsSkillTranscended(skillId)
                ? Math.Max(1, (int)Math.Round(baseMpCost * SkillAscensionConstants.LegendaryMpCostScale))
                : baseMpCost;
        }

        public static int GetAscensionAvailableJp(CombatUnitState unit, SkillTreeNodeDefinition node)
        {
            if (unit == null || node == null) return 0;
            var ownerProg = unit.JobProgress?.Find(j => j.Job == node.JobOwner);
            int ownerJp = ownerProg != null ? Math.Max(0, ownerProg.AvailableJp) : 0;
            int activeJp = Math.Max(0, unit.JobPoints);
            var activeProg = unit.JobProgress?.Find(j => j.Job == unit.ActiveJob);
            if (activeProg != null) activeJp = Math.Max(activeJp, Math.Max(0, activeProg.AvailableJp));
            return Math.Max(ownerJp, activeJp);
        }

        public static bool CanAscendSkill(
            CombatUnitState unit,
            PlanetDiscover.Core.Items.InventorySystem inventory,
            string skillId,
            GameLanguage language,
            out string reason)
        {
            EnsureInitialized();
            bool isPt = LocalizationCatalog.IsPortuguese(language);
            if (unit == null)
            {
                reason = isPt ? "Unidade inválida." : "Invalid unit.";
                return false;
            }
            var node = GetNode(skillId);
            if (node == null)
            {
                reason = isPt ? "Habilidade desconhecida." : "Unknown skill.";
                return false;
            }
            if (unit.IsSkillTranscended(skillId))
            {
                reason = isPt ? "Habilidade já Ascendida ao Modo Lendário." : "Skill already Ascended to Legendary Mode.";
                return false;
            }
            int curRank = GetRank(unit, skillId);
            if (curRank < node.MaxRank)
            {
                reason = isPt
                    ? $"Alcance o nível máximo ({curRank}/{node.MaxRank}) antes de ascender."
                    : $"Reach max level ({curRank}/{node.MaxRank}) before ascending.";
                return false;
            }
            int availJp = GetAscensionAvailableJp(unit, node);
            if (availJp < SkillAscensionConstants.RequiredJp)
            {
                reason = isPt
                    ? $"JP insuficiente: {availJp:N0} / {SkillAscensionConstants.RequiredJp:N0} JP."
                    : $"Insufficient JP: {availJp:N0} / {SkillAscensionConstants.RequiredJp:N0} JP.";
                return false;
            }
            int availSob = inventory != null ? inventory.Gold : 0;
            if (availSob < SkillAscensionConstants.RequiredSovereigns)
            {
                reason = isPt
                    ? $"Soberanos insuficientes: {availSob:N0} / {SkillAscensionConstants.RequiredSovereigns:N0} SOB."
                    : $"Insufficient Sovereigns: {availSob:N0} / {SkillAscensionConstants.RequiredSovereigns:N0} SOB.";
                return false;
            }
            reason = isPt ? "Pronta para Ascensão Lendária!" : "Ready for Legendary Ascension!";
            return true;
        }

        public static bool TryAscendSkill(
            CombatUnitState unit,
            PlanetDiscover.Core.Items.InventorySystem inventory,
            string skillId,
            GameLanguage language,
            out string reason)
        {
            if (!CanAscendSkill(unit, inventory, skillId, language, out reason))
                return false;

            var node = GetNode(skillId);
            int jpCost = SkillAscensionConstants.RequiredJp;
            int sobCost = SkillAscensionConstants.RequiredSovereigns;

            // Desconta JP do maior pool elegível (ownerJob ou activeJob)
            var ownerProg = unit.JobProgress?.Find(j => j.Job == node.JobOwner);
            int ownerJp = ownerProg != null ? Math.Max(0, ownerProg.AvailableJp) : 0;
            var activeProg = unit.GetOrCreateJobProgress(unit.ActiveJob);
            int activeJp = Math.Max(Math.Max(0, activeProg.AvailableJp), Math.Max(0, unit.JobPoints));

            if (node.JobOwner == unit.ActiveJob || activeJp >= jpCost)
            {
                int nextActive = Math.Max(0, activeJp - jpCost);
                activeProg.AvailableJp = nextActive;
                unit.JobPoints = nextActive;
            }
            else
            {
                var prog = unit.GetOrCreateJobProgress(node.JobOwner);
                prog.AvailableJp = Math.Max(0, ownerJp - jpCost);
            }

            if (inventory != null)
                inventory.Gold = Math.Max(0, inventory.Gold - sobCost);

            unit.SetSkillTranscended(skillId, true);

            var leg = SkillLegendaryAscensionCatalog.GetProfile(skillId);
            bool isPt = LocalizationCatalog.IsPortuguese(language);
            string legTitle = leg != null ? (isPt ? leg.LegendaryTitlePt : leg.LegendaryTitleEn) : (isPt ? node.TitlePt : node.TitleEn);
            reason = isPt
                ? $"{unit.DisplayNameWithStars}: {legTitle} — Ascendida ao Modo Lendário!"
                : $"{unit.DisplayNameWithStars}: {legTitle} — Ascended to Legendary Mode!";
            return true;
        }

        public static bool CanUnlockOrUpgrade(CombatUnitState unit, string skillId, out string reason)
        {
            return CanUnlockOrUpgrade(unit, skillId, GameLanguage.BR, out reason);
        }

        public static bool CanUnlockOrUpgrade(CombatUnitState unit, string skillId, GameLanguage language, out string reason)
        {
            EnsureInitialized();
            if (unit == null)
            {
                reason = LocalizationCatalog.IsPortuguese(language) ? "Unidade inválida." : "Invalid unit.";
                return false;
            }

            var node = GetNode(skillId);
            if (node == null)
            {
                reason = LocalizationCatalog.IsPortuguese(language) ? "Habilidade desconhecida." : "Unknown skill.";
                return false;
            }

            int currentRank = GetRank(unit, skillId);
            if (currentRank >= node.MaxRank)
            {
                reason = LocalizationCatalog.Get("skills.maxed", language);
                return false;
            }

            if (unit.Level < node.RequiredLevel)
            {
                reason = LocalizationCatalog.Format("skills.req_level", language, node.RequiredLevel);
                return false;
            }

            if (node.PrerequisiteSkillIds != null)
            {
                int reqPreRank = Math.Max(1, node.RequiredPrerequisiteRank);
                for (int i = 0; i < node.PrerequisiteSkillIds.Count; i++)
                {
                    string prereqId = node.PrerequisiteSkillIds[i];
                    if (GetRank(unit, prereqId) < reqPreRank)
                    {
                        var preNode = GetNode(prereqId);
                        string preName = preNode != null
                            ? (LocalizationCatalog.IsPortuguese(language) ? preNode.TitlePt : preNode.TitleEn)
                            : prereqId;
                        reason = reqPreRank > 1
                            ? (LocalizationCatalog.IsPortuguese(language)
                                ? $"Requer {preName} no Nível {reqPreRank}."
                                : $"Requires {preName} Rank {reqPreRank}.")
                            : LocalizationCatalog.Format("skills.prereq_missing", language, preName);
                        return false;
                    }
                }
            }

            bool isOwnArcana = !string.IsNullOrEmpty(node.ArcanaClassId) &&
                               string.Equals(unit.ArcanaClassId, node.ArcanaClassId, StringComparison.OrdinalIgnoreCase);
            bool isOwnBaseTier = IsBaseTierNodeForUnit(unit, node);
            bool isLegendary = MatchesNodeLegendary(unit, node);

            if (!string.IsNullOrEmpty(node.LegendaryId) && !isLegendary && !isOwnBaseTier)
            {
                reason = LocalizationCatalog.IsPortuguese(language)
                    ? "Exclusiva de outro Herói Lendário."
                    : "Exclusive to another Legendary Hero.";
                return false;
            }

            if (!isOwnArcana && !isOwnBaseTier && !isLegendary && !ExperienceSystem.IsJobUnlocked(unit, node.JobOwner, out string missingJob))
            {
                reason = LocalizationCatalog.IsPortuguese(language)
                    ? $"Classe bloqueada: {missingJob}"
                    : $"Job locked: {missingJob}";
                return false;
            }

            int cost = node.JpCostPerRank;
            if (cost > 0)
            {
                int pool = GetAvailableJpPool(unit, node, out _);
                if (pool < cost)
                {
                    reason = LocalizationCatalog.Format("skills.jp_cost", language, $"{cost} ({pool})") ;
                    return false;
                }
            }

            reason = currentRank == 0
                ? LocalizationCatalog.Get("skills.unlock", language)
                : LocalizationCatalog.Get("skills.upgrade", language);
            return true;
        }

        private static bool MatchesNodeLegendary(CombatUnitState unit, SkillTreeNodeDefinition node)
        {
            if (unit == null || node == null || string.IsNullOrEmpty(node.LegendaryId))
                return false;
            return string.Equals(unit.ArcanaClassId, node.LegendaryId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(unit.BaseLineageId, node.LegendaryId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(ResolveUniqueLegendaryIdFromUnit(unit), node.LegendaryId, StringComparison.OrdinalIgnoreCase);
        }

        private static int GetAvailableJpPool(CombatUnitState unit, SkillTreeNodeDefinition node, out JobType poolJob)
        {
            JobType targetJob = node.JobOwner;
            poolJob = targetJob;
            var prog = unit.JobProgress?.Find(j => j.Job == targetJob);
            int progJp = prog != null ? prog.AvailableJp : 0;
            int pool = Math.Max(progJp, targetJob == unit.ActiveJob ? unit.JobPoints : 0);

            bool eligibleForActivePool =
                (!string.IsNullOrEmpty(node.ArcanaClassId) &&
                 string.Equals(unit.ArcanaClassId, node.ArcanaClassId, StringComparison.OrdinalIgnoreCase))
                || IsBaseTierNodeForUnit(unit, node)
                || MatchesNodeLegendary(unit, node);

            if (pool < node.JpCostPerRank && eligibleForActivePool && targetJob != unit.ActiveJob)
            {
                JobType activeJob = unit.ActiveJob;
                var activeProg = unit.JobProgress?.Find(j => j.Job == activeJob);
                int activeProgJp = activeProg != null ? activeProg.AvailableJp : 0;
                int activePool = Math.Max(activeProgJp, unit.JobPoints);
                if (activePool > pool)
                {
                    poolJob = activeJob;
                    return activePool;
                }
            }
            return pool;
        }

        public static bool TryUnlockOrUpgrade(CombatUnitState unit, string skillId, out string reason)
        {
            return TryUnlockOrUpgrade(unit, skillId, GameLanguage.BR, out reason);
        }

        public static bool TryUnlockOrUpgrade(CombatUnitState unit, string skillId, GameLanguage language, out string reason)
        {
            if (!CanUnlockOrUpgrade(unit, skillId, language, out reason))
                return false;

            var node = GetNode(skillId);
            int currentRank = GetRank(unit, skillId);
            bool hadExplicitRank = unit.SkillRanks != null &&
                unit.SkillRanks.Exists(r => string.Equals(r.SkillId, skillId, StringComparison.OrdinalIgnoreCase) && r.Rank > 0);
            int nextRank = currentRank + 1;

            if (node.JpCostPerRank > 0)
            {
                int pool = GetAvailableJpPool(unit, node, out JobType poolJob);
                var prog = unit.GetOrCreateJobProgress(poolJob);
                prog.AvailableJp = pool - node.JpCostPerRank;
                if (poolJob == unit.ActiveJob)
                    unit.JobPoints = prog.AvailableJp;
            }

            unit.SetSkillRank(skillId, nextRank);
            if (JobCatalog.GetSkill(skillId) != null)
                ExperienceSystem.CheckJobMastery(unit, node.JobOwner);

            if (node.Kind == SkillKind.Passive && string.IsNullOrEmpty(unit.EquippedPassiveId))
                unit.EquippedPassiveId = skillId;

            // 1ª vez fazendo upgrade em uma magia ativa nova (rank 0 → 1, ou 1º upgrade explícito na árvore):
            // envia automaticamente para o 1º espaço vazio da barra de magias!
            if ((currentRank <= 0 || !hadExplicitRank) && node.Kind == SkillKind.Active)
                SkillHotbarBindings.BindNewlyLearnedSkill(unit, skillId);

            string title = LocalizationCatalog.IsPortuguese(language) ? node.TitlePt : node.TitleEn;
            reason = LocalizationCatalog.IsPortuguese(language)
                ? $"{unit.DisplayNameWithStars}: {title} (Nível {nextRank}/{node.MaxRank})!"
                : $"{unit.DisplayNameWithStars}: {title} (Rank {nextRank}/{node.MaxRank})!";
            return true;
        }

        public static string ResolveThumbnailResourcePath(string skillId, Func<string, bool> resourceExistsPredicate = null)
        {
            var node = GetNode(skillId);
            string custom = node != null ? node.ThumbnailResourcePath : null;
            if (!string.IsNullOrEmpty(custom) &&
                !string.Equals(custom, DefaultWhiteMockPath, StringComparison.OrdinalIgnoreCase) &&
                (resourceExistsPredicate == null || resourceExistsPredicate(custom)))
            {
                return custom;
            }
            return DefaultWhiteMockPath;
        }

        public static SkillTreeTooltipData GetTooltipData(
            CombatUnitState unit,
            string skillId,
            string languageCode = "pt",
            Func<string, bool> resourceExistsPredicate = null)
        {
            GameLanguage lang = string.Equals(languageCode, "en", StringComparison.OrdinalIgnoreCase)
                ? GameLanguage.EN
                : GameLanguage.BR;
            return GetTooltipData(unit, skillId, lang, resourceExistsPredicate);
        }

        public static SkillTreeTooltipData GetTooltipData(
            CombatUnitState unit,
            string skillId,
            GameLanguage language,
            Func<string, bool> resourceExistsPredicate = null)
        {
            EnsureInitialized();
            var node = GetNode(skillId);
            if (node == null) return null;

            bool isPt = LocalizationCatalog.IsPortuguese(language);
            int rank = GetRank(unit, skillId);
            bool canUpgrade = CanUnlockOrUpgrade(unit, skillId, language, out string lockReason);
            string thumb = ResolveThumbnailResourcePath(skillId, resourceExistsPredicate);

            var missingNames = new List<string>();
            if (node.PrerequisiteSkillIds != null && unit != null)
            {
                int reqPreRank = Math.Max(1, node.RequiredPrerequisiteRank);
                foreach (var preId in node.PrerequisiteSkillIds)
                {
                    if (GetRank(unit, preId) < reqPreRank)
                    {
                        var preNode = GetNode(preId);
                        string baseTitle = preNode != null ? (isPt ? preNode.TitlePt : preNode.TitleEn) : preId;
                        missingNames.Add(reqPreRank > 1 ? $"{baseTitle} (Nv.{reqPreRank})" : baseTitle);
                    }
                }
            }

            string category = node.Kind == SkillKind.Passive
                ? (isPt ? "Passiva" : "Passive")
                : (!string.IsNullOrEmpty(node.ArcanaClassId)
                    ? $"Arcana: {node.ArcanaClassId}"
                    : (!string.IsNullOrEmpty(node.LegendaryId) ? $"Legendary: {node.LegendaryId}" : JobCatalog.Get(node.JobOwner).Name));

            float effectiveCastSec;
            CastMovementMode castMovementMode;
            if (node.Kind == SkillKind.Passive)
            {
                effectiveCastSec = 0f;
                castMovementMode = CastMovementMode.Full;
            }
            else
            {
                bool isAoeKeyword = ClassSkillBarAndCooldownSystem.HasAoeKeyword((node.DescriptionPt ?? "").ToLowerInvariant());
                string tooltipDelivery = SkillCastRules.InferDeliveryKind(
                    node.SkillId, node.DescriptionPt, node.RangeMax,
                    node.DamageType == SkillDamageType.Heal,
                    node.DamageType == SkillDamageType.Support,
                    isAoeKeyword);
                var castSpec = SkillCastRules.ResolveSpec(node.SkillId, node.RequiredLevel, node.MpCost, tooltipDelivery);
                effectiveCastSec = unit != null
                    ? SkillCastRules.ComputeEffectiveCastSeconds(unit, castSpec.BaseCastSeconds)
                    : castSpec.BaseCastSeconds;
                castMovementMode = castSpec.MovementMode;
            }

            int effectiveMp = unit != null ? GetEffectiveMpCost(unit, node.SkillId, node.MpCost) : node.MpCost;
            float effectiveCd = unit != null ? GetEffectiveCooldown(unit, node.SkillId, node.CooldownSeconds) : node.CooldownSeconds;
            float basePower = node.Kind == SkillKind.Passive
                ? node.BasePowerMultiplier
                : ClassSkillBarAndCooldownSystem.ResolveCombatPowerMultiplier(node.SkillId);
            float currentEffectiveMult = unit != null
                ? GetEffectiveSkillPowerMultiplier(unit, node.SkillId)
                : GetRankPowerMultiplier(Math.Max(1, rank));
            float ascensionMul = unit != null && unit.IsSkillTranscended(node.SkillId)
                ? SkillAscensionConstants.LegendaryPowerMultiplier
                : 1.0f;
            float nextEffectiveMult = GetRankPowerMultiplier(Math.Min(node.MaxRank, rank + 1)) * ascensionMul;

            return new SkillTreeTooltipData
            {
                SkillId = node.SkillId,
                Title = isPt ? node.TitlePt : node.TitleEn,
                Description = isPt ? node.DescriptionPt : node.DescriptionEn,
                CategoryLabel = category,
                CurrentRank = rank,
                MaxRank = node.MaxRank,
                IsUnlocked = rank > 0,
                CanUpgrade = canUpgrade,
                JpCostForNextRank = rank >= node.MaxRank ? 0 : node.JpCostPerRank,
                MpCost = effectiveMp,
                CooldownSeconds = effectiveCd,
                RangeMin = node.RangeMin,
                RangeMax = node.RangeMax,
                Element = node.Element,
                InflictsStatus = node.InflictsStatus,
                CurrentPowerMultiplier = basePower * currentEffectiveMult,
                NextRankPowerMultiplier = basePower * nextEffectiveMult,
                RequiredLevel = node.RequiredLevel,
                MissingPrerequisiteNames = missingNames,
                LockReason = canUpgrade ? string.Empty : lockReason,
                ThumbnailResourcePath = thumb,
                IsUsingWhiteMock = string.Equals(thumb, DefaultWhiteMockPath, StringComparison.OrdinalIgnoreCase),
                CastTimeSeconds = effectiveCastSec,
                CastMovementMode = castMovementMode
            };
        }

        public static SkillNodeVisualShape GetNodeVisualShape(SkillTreeNodeDefinition node)
        {
            if (node == null) return SkillNodeVisualShape.SquareActive;
            if (node.IsCapstone) return SkillNodeVisualShape.DiamondCapstone;
            if (node.Kind == SkillKind.Passive) return SkillNodeVisualShape.CirclePassive;
            return SkillNodeVisualShape.SquareActive;
        }

        public static bool ArePrerequisitesMet(CombatUnitState unit, SkillTreeNodeDefinition node)
        {
            if (node == null) return false;
            if (node.PrerequisiteSkillIds == null || node.PrerequisiteSkillIds.Count == 0) return true;
            if (unit == null) return false;
            int reqRank = Math.Max(1, node.RequiredPrerequisiteRank);
            for (int i = 0; i < node.PrerequisiteSkillIds.Count; i++)
            {
                if (GetRank(unit, node.PrerequisiteSkillIds[i]) < reqRank)
                    return false;
            }
            return true;
        }

        public static SkillNodeUnlockState GetNodeUnlockState(CombatUnitState unit, SkillTreeNodeDefinition node)
        {
            if (node == null) return SkillNodeUnlockState.Locked;
            int rank = GetRank(unit, node.SkillId);
            if (rank >= node.MaxRank) return SkillNodeUnlockState.Maxed;
            if (rank > 0) return SkillNodeUnlockState.Learned;
            if (unit == null) return node.PrerequisiteSkillIds == null || node.PrerequisiteSkillIds.Count == 0
                ? SkillNodeUnlockState.NeedJp
                : SkillNodeUnlockState.Locked;
            if (unit.Level < node.RequiredLevel || !ArePrerequisitesMet(unit, node))
                return SkillNodeUnlockState.Locked;
            return CanUnlockOrUpgrade(unit, node.SkillId, out _)
                ? SkillNodeUnlockState.Available
                : SkillNodeUnlockState.NeedJp;
        }

        /// <summary>
        /// Trava permanentemente a identidade da Tier Base do personagem (<see cref="CombatUnitState.BaseLineageId"/>)
        /// antes de qualquer troca de Classe Arcana: Herdeiro, Único ou Clone (Soldado).
        /// </summary>
        public static void EnsureBaseLineageLocked(CombatUnitState unit)
        {
            if (unit == null || !string.IsNullOrWhiteSpace(unit.BaseLineageId))
                return;

            ResolveCharacterBaseTier(unit, isFemale: false, out _, out string baseLineageId, out _, out _);
            unit.BaseLineageId = baseLineageId;
        }

        /// <summary>
        /// Resolve o ID de Arquétipo Lendário (Herói Único) caso a unidade pertença a um dos 9/10 Heróis Únicos oficiais.
        /// Verifica BaseLineageId, UnitId, ArcanaClassId e Nome (nesta ordem).
        /// </summary>
        public static string ResolveUniqueLegendaryIdFromUnit(CombatUnitState unit)
        {
            if (unit == null) return string.Empty;
            AetherChroniclesCatalog.EnsureInitialized();

            string fromBase = ResolveUniqueLegendaryIdFromToken(unit.BaseLineageId);
            if (!string.IsNullOrEmpty(fromBase)) return fromBase;

            string fromUid = ResolveUniqueLegendaryIdFromToken(unit.UnitId);
            if (!string.IsNullOrEmpty(fromUid)) return fromUid;

            string fromArc = ResolveUniqueLegendaryIdFromToken(unit.ArcanaClassId);
            if (!string.IsNullOrEmpty(fromArc)) return fromArc;

            return ResolveUniqueLegendaryIdFromName(unit.Name);
        }

        private static string ResolveUniqueLegendaryIdFromToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token)) return string.Empty;
            string t = token.Trim();
            var direct = AetherChroniclesCatalog.GetLegendary(t);
            if (direct != null) return direct.Id;

            switch (t.ToLowerInvariant())
            {
                case "party_valerius":
                case "valerius_korr":
                case "valerius":
                case "leg_valerius":
                    return "grao_arquiteto_lamina";
                case "party_angelica":
                case "angelica_solis":
                case "angelica":
                case "party_aurelia":
                case "party_aurelia_solis":
                case "aurelia_solis":
                case "aurelia":
                    return "paladina_solar";
                case "party_dante":
                case "dante_ferros":
                case "dante":
                    return "engenheiro_balistico";
                case "party_lucien":
                case "lucien_vey":
                case "lucien":
                    return "inquisidor_psionico";
                case "party_nyra":
                case "nyra_astria":
                case "nyra":
                    return "hibrida_draconica";
                case "party_rhea":
                case "rhea_voss":
                case "rhea":
                    return "quebradora_sistemas";
                case "party_kieran":
                case "kieran_ashvale":
                case "kieran":
                    return "mercenario_dimensional";
                case "party_selene":
                case "party_noxian":
                case "gemea_celeste":
                case "gemeo_abissal":
                case "selene":
                case "noxian":
                    return "gemeos_anomalia";
                case "party_darian":
                case "darian_locke":
                case "darian":
                    return "corsario_estelar";
                default:
                    return string.Empty;
            }
        }

        private static string ResolveUniqueLegendaryIdFromName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return string.Empty;
            string nm = name.ToLowerInvariant();
            if (nm.Contains("valerius") || nm.Contains("arquiteto")) return "grao_arquiteto_lamina";
            if (nm.Contains("angelica") || nm.Contains("angélica") || nm.Contains("aurelia") || nm.Contains("aurélia") || nm.Contains("paladina")) return "paladina_solar";
            if (nm.Contains("dante") || nm.Contains("ferros") || nm.Contains("balist") || nm.Contains("balíst")) return "engenheiro_balistico";
            if (nm.Contains("lucien") || nm.Contains("inquisidor")) return "inquisidor_psionico";
            if (nm.Contains("nyra") || nm.Contains("dracon") || nm.Contains("dracôn")) return "hibrida_draconica";
            if (nm.Contains("rhea") || nm.Contains("voss") || nm.Contains("quebradora")) return "quebradora_sistemas";
            if (nm.Contains("kieran") || nm.Contains("ashvale") || nm.Contains("dimensional")) return "mercenario_dimensional";
            if (nm.Contains("selene") || nm.Contains("noxian") || nm.Contains("vaelor") || nm.Contains("gêmeo") || nm.Contains("gemeo") || nm.Contains("celeste") || nm.Contains("abissal")) return "gemeos_anomalia";
            if (nm.Contains("darian") || nm.Contains("locke") || nm.Contains("corsario") || nm.Contains("corsário")) return "corsario_estelar";
            return string.Empty;
        }

        /// <summary>
        /// Resolve a Tier Base permanente do personagem (NUNCA muda ao trocar de classe):
        /// 1) Herdeiro (Protagonista: HERDEIRO/HERDEIRA DE ANU)
        /// 2) Único (Herói Lendário: sua linhagem exclusiva)
        /// 3) Clone (Soldados: árvore base de soldado/recruta)
        /// </summary>
        public static void ResolveCharacterBaseTier(
            CombatUnitState unit,
            bool isFemale,
            out CharacterBaseTierKind tierKind,
            out string baseLineageId,
            out string baseTitlePt,
            out string baseSubtitlePt)
        {
            AetherChroniclesCatalog.EnsureInitialized();

            if (unit == null)
            {
                tierKind = CharacterBaseTierKind.Heir;
                baseLineageId = ClassSkillBarAndCooldownSystem.ProtagonistClassId;
                baseTitlePt = ClassSkillBarAndCooldownSystem.ProtagonistClassDisplayNameFor(isFemale).ToUpperInvariant();
                baseSubtitlePt = isFemale ? "TIER BASE · HERDEIRA" : "TIER BASE · HERDEIRO";
                return;
            }

            // 0. Herói criado pelo jogador (Avatar, slot 1): SEMPRE a Raiz do Clone escolhida na criação.
            // Nunca herda a árvore do Herdeiro de ANU (Kael/Aelira) nem de um Herói Único (ex.: Grão-Arquiteto da Lâmina / Valerius).
            if (IsPlayerCreatedAvatarUnit(unit))
            {
                var avatarPath = ClonePathCatalog.GetPath(ClonePathCatalog.IsClonePathId(unit.BaseLineageId) ? unit.BaseLineageId : null);
                tierKind = CharacterBaseTierKind.ClonePath;
                baseLineageId = avatarPath.PathId;
                baseTitlePt = avatarPath.TitleUpperPt;
                baseSubtitlePt = avatarPath.SubtitlePt;
                return;
            }

            // 1. BaseLineageId já gravado de forma permanente no personagem
            if (!string.IsNullOrWhiteSpace(unit.BaseLineageId))
            {
                if (ClonePathCatalog.IsClonePathId(unit.BaseLineageId))
                {
                    var pathDef = ClonePathCatalog.GetPath(unit.BaseLineageId);
                    tierKind = CharacterBaseTierKind.ClonePath;
                    baseLineageId = pathDef.PathId;
                    baseTitlePt = pathDef.TitleUpperPt;
                    baseSubtitlePt = pathDef.SubtitlePt;
                    return;
                }
                if (ClassSkillBarAndCooldownSystem.IsProtagonistClassName(unit.BaseLineageId))
                {
                    bool heirFemale = ResolveHeirIsFemale(unit, isFemale);
                    tierKind = CharacterBaseTierKind.Heir;
                    baseLineageId = ClassSkillBarAndCooldownSystem.ProtagonistClassId;
                    baseTitlePt = ClassSkillBarAndCooldownSystem.ProtagonistClassDisplayNameFor(heirFemale).ToUpperInvariant();
                    baseSubtitlePt = heirFemale ? "TIER BASE · HERDEIRA" : "TIER BASE · HERDEIRO";
                    return;
                }
                if (string.Equals(unit.BaseLineageId, CloneSoldierBaseLineageId, StringComparison.OrdinalIgnoreCase))
                {
                    tierKind = CharacterBaseTierKind.CloneSoldier;
                    baseLineageId = CloneSoldierBaseLineageId;
                    baseTitlePt = "CLONE · SOLDADO";
                    baseSubtitlePt = "TIER BASE · CLONE (SOLDADO)";
                    return;
                }
                string lockedLegId = ResolveUniqueLegendaryIdFromToken(unit.BaseLineageId);
                if (!string.IsNullOrEmpty(lockedLegId))
                {
                    var lockedLeg = AetherChroniclesCatalog.GetLegendary(lockedLegId);
                    tierKind = CharacterBaseTierKind.UniqueHero;
                    baseLineageId = lockedLegId;
                    baseTitlePt = (lockedLeg != null ? lockedLeg.Name : lockedLegId).ToUpperInvariant();
                    baseSubtitlePt = "TIER BASE · ÚNICO";
                    return;
                }
            }

            // 2. Herói Único (9 Arquétipos / 10 Heróis Únicos oficiais)
            string uniqueLegId = ResolveUniqueLegendaryIdFromUnit(unit);
            if (!string.IsNullOrEmpty(uniqueLegId))
            {
                var leg = AetherChroniclesCatalog.GetLegendary(uniqueLegId);
                tierKind = CharacterBaseTierKind.UniqueHero;
                baseLineageId = uniqueLegId;
                baseTitlePt = (leg != null ? leg.Name : uniqueLegId).ToUpperInvariant();
                baseSubtitlePt = "TIER BASE · ÚNICO";
                return;
            }

            // 3. Clone / Soldado explícito (por UnitId ou Nome)
            string uid = (unit.UnitId ?? string.Empty).Trim().ToLowerInvariant();
            string nm = (unit.Name ?? string.Empty).Trim().ToLowerInvariant();
            if (uid.StartsWith("clone_", StringComparison.Ordinal)
                || uid.StartsWith("soldier_", StringComparison.Ordinal)
                || uid.StartsWith("soldado_", StringComparison.Ordinal)
                || uid.StartsWith("recruit_", StringComparison.Ordinal)
                || uid.StartsWith("recruta_", StringComparison.Ordinal)
                || uid.StartsWith("trooper_", StringComparison.Ordinal)
                || nm.Contains("clone")
                || nm.Contains("soldado")
                || nm.Contains("soldier")
                || nm.Contains("recruta"))
            {
                tierKind = CharacterBaseTierKind.CloneSoldier;
                baseLineageId = CloneSoldierBaseLineageId;
                baseTitlePt = "CLONE · SOLDADO";
                baseSubtitlePt = "TIER BASE · CLONE (SOLDADO)";
                return;
            }

            // 4. Protagonista / Herdeiro(a) de ANU (inclui Kael/Aelira canônicos `ally_kael_anu` / `ally_aelira_anu`)
            bool isProtag = unit.IsCanonicalAlly
                || ClassSkillBarAndCooldownSystem.IsProtagonistClassName(unit.ArcanaClassId)
                || uid == "ally_kael_anu"
                || uid == "ally_aelira_anu"
                || uid == "party_kael"
                || uid == "party_aelira"
                || uid == "hero_lead"
                || uid == "hero_captain"
                || uid == "hero_main"
                || uid == "hero"
                || uid == "hero_01"
                || uid == "hero_player"
                || uid == "party_leader"
                || uid == "tree_layout_hero"
                || uid == "tree_hero_order"
                || (uid.StartsWith("hero_", StringComparison.Ordinal) && uid != "hero_aria");
            if (isProtag)
            {
                bool heirFemale = ResolveHeirIsFemale(unit, isFemale);
                tierKind = CharacterBaseTierKind.Heir;
                baseLineageId = ClassSkillBarAndCooldownSystem.ProtagonistClassId;
                baseTitlePt = ClassSkillBarAndCooldownSystem.ProtagonistClassDisplayNameFor(heirFemale).ToUpperInvariant();
                baseSubtitlePt = heirFemale ? "TIER BASE · HERDEIRA" : "TIER BASE · HERDEIRO";
                return;
            }

            // 5. Qualquer outra unidade genérica do esquadrão sem linhagem Única ou de Herdeiro → Clone (Soldado)
            tierKind = CharacterBaseTierKind.CloneSoldier;
            baseLineageId = CloneSoldierBaseLineageId;
            baseTitlePt = "CLONE · SOLDADO";
            baseSubtitlePt = "TIER BASE · CLONE (SOLDADO)";
        }

        /// <summary>Herói criado pelo jogador (Avatar customizável, UnitId <c>hero_avatar</c>).</summary>
        public static bool IsPlayerCreatedAvatarUnit(CombatUnitState unit)
        {
            return unit != null && !unit.IsCanonicalAlly &&
                   string.Equals(unit.UnitId, PlanetDiscover.Core.Characters.AvatarCustomizationData.AvatarLeaderUnitId, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Migração de saves: devolve o JP investido em nós de Tier Base que NÃO pertencem mais à linhagem do personagem
        /// (Herdeiro de ANU, Herói Único, Raiz do Clone de outro caminho ou Clone/Soldado) e remove esses ranks.
        /// Ranks das 22 Classes Arcanas nunca são tocados. Ranks gratuitos (inicial do Herdeiro, formatura e espécie Nv.1) não geram JP.
        /// O JP volta para o pool da classe ativa (que pode ser gasto na Tier Base atual). Idempotente: retorna o JP devolvido.
        /// </summary>
        public static int RefundOffLineageBaseTierRanks(CombatUnitState unit)
        {
            if (unit == null || unit.SkillRanks == null || unit.SkillRanks.Count == 0) return 0;
            EnsureInitialized();
            int refund = 0;
            var removed = new List<string>();
            for (int i = unit.SkillRanks.Count - 1; i >= 0; i--)
            {
                var sr = unit.SkillRanks[i];
                if (sr == null || sr.Rank <= 0 || string.IsNullOrEmpty(sr.SkillId)) continue;
                // Golpe básico universal: nunca removido (ataque padrão de qualquer unidade).
                if (string.Equals(sr.SkillId, "skill_basic_strike", StringComparison.OrdinalIgnoreCase)) continue;
                var node = GetNode(sr.SkillId);
                if (node == null || !IsAnyBaseTierNode(node)) continue;
                if (IsBaseTierNodeForUnit(unit, node)) continue;
                int freeRanks = IsFreeStarterRankSkill(unit, sr.SkillId) ? 1 : 0;
                int paidRanks = Math.Max(0, Math.Min(sr.Rank, node.MaxRank) - freeRanks);
                refund += paidRanks * Math.Max(0, node.JpCostPerRank);
                removed.Add(sr.SkillId);
                unit.SkillRanks.RemoveAt(i);
            }
            if (removed.Count == 0) return 0;

            for (int i = 0; i < removed.Count; i++)
            {
                string id = removed[i];
                unit.UnlockedSkillIds?.RemoveAll(x => string.Equals(x, id, StringComparison.OrdinalIgnoreCase));
                int slot = SkillHotbarBindings.FindSlot(unit, id);
                if (slot >= 0) SkillHotbarBindings.Clear(unit, slot);
                if (string.Equals(unit.EquippedPassiveId, id, StringComparison.OrdinalIgnoreCase)) unit.EquippedPassiveId = null;
            }

            if (refund > 0)
            {
                var prog = unit.GetOrCreateJobProgress(unit.ActiveJob);
                prog.AvailableJp = Math.Max(prog.AvailableJp, unit.JobPoints) + refund;
                unit.JobPoints = prog.AvailableJp;
            }
            return refund;
        }

        private static bool IsAnyBaseTierNode(SkillTreeNodeDefinition node)
        {
            if (!string.IsNullOrEmpty(node.LegendaryId)) return true;
            if (!string.IsNullOrEmpty(node.ArcanaClassId))
                return ClassSkillBarAndCooldownSystem.IsProtagonistClassName(node.ArcanaClassId) || ClonePathCatalog.IsClonePathId(node.ArcanaClassId);
            return node.JobOwner == JobType.Colonist;
        }

        private static bool IsFreeStarterRankSkill(CombatUnitState unit, string skillId)
        {
            if (string.Equals(skillId, "anu_corte_soberano", StringComparison.OrdinalIgnoreCase)
                || string.Equals(skillId, "anu_lamina_astral", StringComparison.OrdinalIgnoreCase)
                || skillId.StartsWith("skill_grad_", StringComparison.OrdinalIgnoreCase)
                || skillId.StartsWith("skill_species_", StringComparison.OrdinalIgnoreCase))
                return true;
            if (ClonePathCatalog.TryGetSkill(skillId, out _))
            {
                foreach (var p in ClonePathCatalog.AllPaths)
                    if (p != null && string.Equals(p.StarterSkillId, skillId, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return unit.GraduatedSpecialSkillIds != null && unit.GraduatedSpecialSkillIds.Contains(skillId);
        }

        private static bool ResolveHeirIsFemale(CombatUnitState unit, bool fallbackFemale)
        {
            if (unit == null) return fallbackFemale;
            string uid = (unit.UnitId ?? string.Empty).Trim().ToLowerInvariant();
            string nm = (unit.Name ?? string.Empty).Trim().ToLowerInvariant();
            if (uid == "ally_aelira_anu" || uid == "party_aelira" || uid == "hero_princess_anu" || nm.Contains("aelira") || nm.Contains("princesa"))
                return true;
            if (uid == "ally_kael_anu" || uid == "party_kael" || uid == "hero_prince_anu" || nm == "kael" || nm.StartsWith("kael ", StringComparison.Ordinal) || nm.Contains("príncipe") || nm.Contains("principe"))
                return false;
            return fallbackFemale;
        }

        /// <summary>
        /// Verifica se um nó da árvore pertence à Tier Base permanente do personagem
        /// (Herdeiro de ANU, Herói Único, Raiz do Clone ou Clone/Soldado), permitindo mantê-lo e evoluí-lo
        /// mesmo após ativar qualquer uma das 22 Classes Arcanas.
        /// </summary>
        public static bool IsBaseTierNodeForUnit(CombatUnitState unit, SkillTreeNodeDefinition node)
        {
            if (unit == null || node == null) return false;
            ResolveCharacterBaseTier(unit, isFemale: false, out var tierKind, out string baseLineageId, out _, out _);

            switch (tierKind)
            {
                case CharacterBaseTierKind.ClonePath:
                    return !string.IsNullOrEmpty(node.ArcanaClassId) &&
                           string.Equals(node.ArcanaClassId, baseLineageId, StringComparison.OrdinalIgnoreCase);
                case CharacterBaseTierKind.Heir:
                    return !string.IsNullOrEmpty(node.ArcanaClassId) &&
                           ClassSkillBarAndCooldownSystem.IsProtagonistClassName(node.ArcanaClassId);
                case CharacterBaseTierKind.UniqueHero:
                    return !string.IsNullOrEmpty(node.LegendaryId) &&
                           string.Equals(node.LegendaryId, baseLineageId, StringComparison.OrdinalIgnoreCase);
                case CharacterBaseTierKind.CloneSoldier:
                    return node.JobOwner == JobType.Colonist &&
                           string.IsNullOrEmpty(node.ArcanaClassId) &&
                           string.IsNullOrEmpty(node.LegendaryId);
                default:
                    return false;
            }
        }

        /// <summary>
        /// Constrói o par de árvores de evolução para a tela de Habilidades (estilo dual-tree cósmico):
        /// 1) Esquerda (FIXA — Tier Base do Personagem): SEMPRE Raiz do Clone (Sol/Vazio/Eterno), Herdeiro de ANU, Herói Único ou Clone (Soldado). Nunca muda ao trocar de classe!
        /// 2) Direita (DINÂMICA — Classe Ativa): muda dinamicamente para a Classe Arcana escolhida (22 Arcanos / Especial) ou Domínio inicial do ofício.
        /// Cada árvore garante coordenadas (TreeRow, TreeCol) sem sobreposição e pré-requisitos ordenados de cima para baixo.
        /// </summary>
        public static List<SkillTreePanelBranch> BuildDualTreeForUnit(CombatUnitState unit, bool isFemale = false)
        {
            EnsureInitialized();
            var branches = new List<SkillTreePanelBranch>(2);
            var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. Árvore da Esquerda — TIER BASE PERMANENTE DO PERSONAGEM (Raiz do Clone / Herdeiro / Único / Clone Soldado)
            ResolveCharacterBaseTier(unit, isFemale, out var baseTierKind, out string baseLineageId, out string baseTitlePt, out string baseSubtitlePt);
            var baseNodes = new List<SkillTreeNodeDefinition>();

            switch (baseTierKind)
            {
                case CharacterBaseTierKind.ClonePath:
                    baseNodes.AddRange(GetNodesForArcanaClass(baseLineageId));
                    break;
                case CharacterBaseTierKind.Heir:
                    baseNodes.AddRange(GetNodesForArcanaClass(ClassSkillBarAndCooldownSystem.ProtagonistClassId));
                    break;
                case CharacterBaseTierKind.UniqueHero:
                    for (int i = 0; i < _nodes.Count; i++)
                    {
                        if (string.Equals(_nodes[i].LegendaryId, baseLineageId, StringComparison.OrdinalIgnoreCase))
                            baseNodes.Add(_nodes[i]);
                    }
                    break;
                case CharacterBaseTierKind.CloneSoldier:
                    for (int i = 0; i < _nodes.Count; i++)
                    {
                        var n = _nodes[i];
                        if (n.JobOwner == JobType.Colonist &&
                            string.IsNullOrEmpty(n.ArcanaClassId) &&
                            string.IsNullOrEmpty(n.LegendaryId))
                        {
                            baseNodes.Add(n);
                        }
                    }
                    break;
            }

            if (baseNodes.Count > 0)
            {
                foreach (var n in baseNodes) claimed.Add(n.SkillId);
                var baseBranch = FinalizeBranch(
                    "base_tier_lineage",
                    baseTitlePt,
                    baseSubtitlePt,
                    baseNodes,
                    unit);
                if (baseTierKind == CharacterBaseTierKind.ClonePath)
                {
                    var pathDef = ClonePathCatalog.GetPath(baseLineageId);
                    if (pathDef != null)
                    {
                        baseBranch.ClonePathId = pathDef.PathId;
                        baseBranch.BannerResourcePath = pathDef.BannerResourcePath;
                        baseBranch.CrestResourcePath = pathDef.CrestResourcePath;
                        baseBranch.ThemeAccentHex = pathDef.AccentHex;
                    }
                }
                branches.Add(baseBranch);
            }

            // 2. Árvore da Direita — CLASSE ATIVA DINÂMICA (MUDA ao trocar de Classe Arcana!)
            JobType activeJob = unit != null ? unit.ActiveJob : JobType.Colonist;
            ArcanaClassDefinition activeArcana = null;
            if (unit != null &&
                !string.IsNullOrWhiteSpace(unit.ArcanaClassId) &&
                !ClassSkillBarAndCooldownSystem.IsProtagonistClassName(unit.ArcanaClassId))
            {
                AetherChroniclesCatalog.EnsureInitialized();
                activeArcana = AetherChroniclesCatalog.GetClass(unit.ArcanaClassId);
            }

            if (activeArcana != null)
            {
                var arcanaNodes = new List<SkillTreeNodeDefinition>();
                var rawArcNodes = GetNodesForArcanaClass(activeArcana.Id);
                for (int i = 0; i < rawArcNodes.Count; i++)
                {
                    if (!claimed.Contains(rawArcNodes[i].SkillId))
                        arcanaNodes.Add(rawArcNodes[i]);
                }

                if (arcanaNodes.Count > 0)
                {
                    foreach (var n in arcanaNodes) claimed.Add(n.SkillId);
                    string arcTitle = (!string.IsNullOrWhiteSpace(activeArcana.Name)
                        ? activeArcana.Name
                        : activeArcana.BaseJobName).ToUpperInvariant();
                    string arcSubtitle = string.Equals(activeArcana.Id, SpecialCosmicMageClassSystem.ClassId, StringComparison.OrdinalIgnoreCase)
                        ? "CLASSE ATIVA · ESPECIAL"
                        : "CLASSE ATIVA · 22 ARCANOS";
                    branches.Add(FinalizeBranch(
                        "active_class_branch",
                        arcTitle,
                        arcSubtitle,
                        arcanaNodes,
                        unit));
                }
            }
            else
            {
                // Sem uma das 22 Classes Arcanas ativada ainda (ex: início da campanha no Herdeiro / Único):
                // exibe a árvore de Domínio do Ofício atual à direita
                var masteryNodes = new List<SkillTreeNodeDefinition>();
                for (int i = 0; i < _nodes.Count; i++)
                {
                    var n = _nodes[i];
                    if (claimed.Contains(n.SkillId)) continue;
                    if (!string.IsNullOrEmpty(n.LegendaryId)) continue;
                    if (!string.IsNullOrEmpty(n.ArcanaClassId)) continue;
                    if (n.JobOwner != activeJob) continue;
                    masteryNodes.Add(n);
                }

                if (masteryNodes.Count > 0)
                {
                    string jobTitle = JobCatalog.Get(activeJob)?.Name ?? "Especialização";
                    branches.Add(FinalizeBranch(
                        "job_mastery",
                        $"DOMÍNIO · {jobTitle.ToUpperInvariant()}",
                        "CLASSE ATIVA · TÁTICA & SUPORTE",
                        masteryNodes,
                        unit));
                }
                else
                {
                    // Ex: Clone (Soldado) cujos nós de Colonista já estão na Tier Base (Esquerda) e ainda sem classe explícita -> Sucateiro à direita
                    var starterArcNodes = new List<SkillTreeNodeDefinition>();
                    var rawStarter = GetNodesForArcanaClass("sucateiro");
                    for (int i = 0; i < rawStarter.Count; i++)
                    {
                        if (!claimed.Contains(rawStarter[i].SkillId))
                            starterArcNodes.Add(rawStarter[i]);
                    }
                    if (starterArcNodes.Count > 0)
                    {
                        branches.Add(FinalizeBranch(
                            "active_class_branch",
                            "SUCATEIRO",
                            "CLASSE ATIVA · 22 ARCANOS",
                            starterArcNodes,
                            unit));
                    }
                }
            }

            // Fallback de segurança se nenhum nó foi encontrado
            if (branches.Count == 0)
            {
                var fallback = GetNodesForJob(activeJob);
                if (fallback.Count > 0)
                    branches.Add(FinalizeBranch("fallback_tree", "HABILIDADES DA CLASSE", "EVOLUÇÃO", fallback, unit));
            }

            return branches;
        }

        private static SkillTreePanelBranch FinalizeBranch(
            string id,
            string titlePt,
            string subtitlePt,
            List<SkillTreeNodeDefinition> rawNodes,
            CombatUnitState unit)
        {
            rawNodes.Sort((a, b) =>
            {
                int c = a.TreeRow.CompareTo(b.TreeRow);
                if (c != 0) return c;
                c = a.TreeCol.CompareTo(b.TreeCol);
                if (c != 0) return c;
                return a.RequiredLevel.CompareTo(b.RequiredLevel);
            });

            int maxRow = 0;
            int maxCol = 0;
            int spent = 0;
            int maxPts = 0;
            for (int i = 0; i < rawNodes.Count; i++)
            {
                var n = rawNodes[i];
                if (n.TreeRow > maxRow) maxRow = n.TreeRow;
                if (n.TreeCol > maxCol) maxCol = n.TreeCol;
                spent += GetRank(unit, n.SkillId);
                maxPts += n.MaxRank;
            }

            return new SkillTreePanelBranch
            {
                BranchId = id,
                TitlePt = titlePt,
                SubtitlePt = subtitlePt,
                SpentPoints = spent,
                MaxPoints = maxPts,
                Columns = Math.Max(3, maxCol + 1),
                Rows = Math.Max(1, maxRow + 1),
                Nodes = rawNodes
            };
        }

        /// <summary>
        /// Remove tags cruas de prefixo ([Espécie], [Species], tiers) do título exibido.
        /// </summary>
        public static string StripTitlePrefixTags(string title)
        {
            if (string.IsNullOrEmpty(title)) return string.Empty;
            string s = title.Trim();
            string[] prefixes =
            {
                "[Espécie]", "[Especie]", "[Species]",
                "[★ T1]", "[★★ T2]", "[★★★ T3]",
                "[T1]", "[T2]", "[T3]"
            };
            bool stripped;
            do
            {
                stripped = false;
                for (int i = 0; i < prefixes.Length; i++)
                {
                    if (s.StartsWith(prefixes[i], StringComparison.OrdinalIgnoreCase))
                    {
                        s = s.Substring(prefixes[i].Length).TrimStart();
                        stripped = true;
                    }
                }
            } while (stripped);
            return s;
        }

        public static bool TryGetSkillFamilyChip(string rawTitle, GameLanguage language, out string chipLabel)
        {
            chipLabel = string.Empty;
            if (string.IsNullOrEmpty(rawTitle)) return false;
            string t = rawTitle.TrimStart();
            if (t.StartsWith("[Espécie]", StringComparison.OrdinalIgnoreCase) ||
                t.StartsWith("[Especie]", StringComparison.OrdinalIgnoreCase) ||
                t.StartsWith("[Species]", StringComparison.OrdinalIgnoreCase))
            {
                chipLabel = LocalizationCatalog.Get("skills.species_chip", language);
                return !string.IsNullOrEmpty(chipLabel);
            }
            return false;
        }

        public static string GetLocalizedSkillTitle(SkillTreeNodeDefinition node, GameLanguage language, bool stripTags = true)
        {
            if (node == null) return string.Empty;
            string raw = LocalizationCatalog.IsPortuguese(language)
                ? (node.TitlePt ?? node.TitleEn ?? "")
                : (node.TitleEn ?? node.TitlePt ?? "");
            if (!LocalizationCatalog.IsPortuguese(language))
                raw = LocalizationCatalog.TranslateText(raw, language);
            return stripTags ? StripTitlePrefixTags(raw) : raw;
        }

        public static string GetLocalizedSkillDescription(SkillTreeNodeDefinition node, GameLanguage language)
        {
            if (node == null) return string.Empty;
            string raw = LocalizationCatalog.IsPortuguese(language)
                ? (node.DescriptionPt ?? node.DescriptionEn ?? "")
                : (node.DescriptionEn ?? node.DescriptionPt ?? "");
            if (SkillPlayerTooltipText.HasText(node.SkillId))
                return SkillPlayerTooltipText.Describe(node.SkillId, raw, language);
            if (!LocalizationCatalog.IsPortuguese(language))
                raw = LocalizationCatalog.TranslateText(raw, language);
            return SkillPlayerTooltipText.CleanFallback(raw ?? string.Empty);
        }

        /// <summary>
        /// Constrói o resumo do que vai melhorar ao aprender ou evoluir uma habilidade
        /// (modal de confirmação sim/não, antes de gastar JP).
        /// </summary>
        public static SkillUpgradeSummary BuildUpgradeSummary(
            CombatUnitState unit,
            SkillTreeNodeDefinition node,
            int oldRank,
            int newRank)
        {
            return BuildUpgradeSummary(unit, node, oldRank, newRank, LocalizationCatalog.ActiveLanguage);
        }

        public static SkillUpgradeSummary BuildUpgradeSummary(
            CombatUnitState unit,
            SkillTreeNodeDefinition node,
            int oldRank,
            int newRank,
            GameLanguage language)
        {
            EnsureInitialized();
            string rawTitle = node == null
                ? ""
                : (LocalizationCatalog.IsPortuguese(language) ? (node.TitlePt ?? "") : (node.TitleEn ?? node.TitlePt ?? ""));
            string displayTitle = string.IsNullOrEmpty(rawTitle)
                ? (LocalizationCatalog.IsPortuguese(language) ? "Habilidade" : "Skill")
                : StripTitlePrefixTags(rawTitle);
            if (string.IsNullOrEmpty(displayTitle))
                displayTitle = LocalizationCatalog.IsPortuguese(language) ? "Habilidade" : "Skill";

            var summary = new SkillUpgradeSummary
            {
                SkillId = node?.SkillId ?? "",
                SkillTitlePt = node?.TitlePt ?? displayTitle,
                SkillTitle = displayTitle,
                IsUnlock = oldRank <= 0,
                JpCost = node != null ? Math.Max(0, node.JpCostPerRank) : 0,
                OldRank = Math.Max(0, oldRank),
                NewRank = Math.Max(1, newRank),
                MaxRank = node != null ? Math.Max(1, node.MaxRank) : 5
            };
            summary.IsSpeciesSkill = TryGetSkillFamilyChip(rawTitle, language, out string chip);
            summary.SpeciesChipLabel = chip;
            summary.CostText = LocalizationCatalog.Format("skills.confirm.cost", language, summary.JpCost);
            summary.Headline = summary.IsUnlock
                ? LocalizationCatalog.Format("skills.confirm.learn_title", language, displayTitle)
                : LocalizationCatalog.Format("skills.confirm.upgrade_title", language, displayTitle, summary.NewRank);
            summary.LevelTransitionText = summary.IsUnlock
                ? LocalizationCatalog.Format("skills.confirm.new_skill", language, summary.NewRank, summary.MaxRank)
                : LocalizationCatalog.Format("skills.confirm.level_transition", language, summary.OldRank, summary.NewRank, summary.MaxRank);

            if (node == null) return summary;

            float oldMult = GetRankPowerMultiplier(Math.Max(1, summary.OldRank));
            float newMult = GetRankPowerMultiplier(summary.NewRank);
            int totalBonusPct = (int)Math.Round((newMult - 1f) * 100f);
            int stepGainPct = (int)Math.Round((newMult - oldMult) * 100f);
            string newMultText = FormatMultiplier(newMult, language);
            string oldMultText = FormatMultiplier(oldMult, language);

            bool isPassive = node.Kind == SkillKind.Passive;
            if (summary.IsUnlock)
            {
                summary.ImprovementLines.Add(LocalizationCatalog.Format("skills.confirm.power_unlock", language, newMultText));
                if (isPassive)
                    summary.ImprovementLines.Add(LocalizationCatalog.Get("skills.confirm.passive_on", language));
                else
                    summary.ImprovementLines.Add(node.MpCost > 0
                        ? LocalizationCatalog.Format("skills.confirm.combat_mp", language, node.MpCost)
                        : LocalizationCatalog.Get("skills.confirm.combat_free", language));
            }
            else
            {
                summary.ImprovementLines.Add(LocalizationCatalog.Format(
                    "skills.confirm.power_up", language, oldMultText, newMultText, Math.Max(1, stepGainPct)));
                if (isPassive)
                    summary.ImprovementLines.Add(LocalizationCatalog.Format("skills.confirm.passive_up", language, totalBonusPct));
                else
                    summary.ImprovementLines.Add(node.MpCost > 0
                        ? LocalizationCatalog.Format("skills.confirm.efficiency_mp", language, totalBonusPct, node.MpCost)
                        : LocalizationCatalog.Format("skills.confirm.efficiency_free", language, totalBonusPct));
            }

            if (node.IsCapstone)
                summary.ImprovementLines.Add(LocalizationCatalog.Get("skills.confirm.capstone", language));
            if (summary.NewRank >= summary.MaxRank)
                summary.ImprovementLines.Add(LocalizationCatalog.Format("skills.confirm.mastery", language, summary.NewRank, summary.MaxRank));

            // Detecta quais nós filhos da árvore terão o pré-requisito desta skill liberado
            for (int i = 0; i < _nodes.Count; i++)
            {
                var child = _nodes[i];
                if (child == null || child.PrerequisiteSkillIds == null || child.PrerequisiteSkillIds.Count == 0) continue;
                int req = Math.Max(1, child.RequiredPrerequisiteRank);
                if (summary.OldRank < req && summary.NewRank >= req)
                {
                    for (int k = 0; k < child.PrerequisiteSkillIds.Count; k++)
                    {
                        if (string.Equals(child.PrerequisiteSkillIds[k], node.SkillId, StringComparison.OrdinalIgnoreCase))
                        {
                            string childTitle = GetLocalizedSkillTitle(child, language);
                            if (!summary.NewlyUnlockedSkillTitles.Contains(childTitle))
                            {
                                summary.NewlyUnlockedSkillTitles.Add(childTitle);
                                summary.ImprovementLines.Add(LocalizationCatalog.Format("skills.confirm.path_unlock", language, childTitle));
                            }
                            break;
                        }
                    }
                }
            }

            return summary;
        }

        private static string FormatMultiplier(float value, GameLanguage language)
        {
            string raw = value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            return LocalizationCatalog.IsPortuguese(language) ? raw.Replace('.', ',') : raw;
        }
    }
}
