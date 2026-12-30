using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace PlanetDiscover.Core.Combat
{
    public sealed class AetherStatusDefinition
    {
        public StatusEffectType Type;
        public string Id;
        public string NamePt;
        public string BaseName;
        public bool IsBuff;
        public string Mechanics;
        public string Vfx3DDescription;
        public string PrimaryColorHex;
    }

    public sealed class ArcanaSkillEntry
    {
        public string Id;
        public string Name;
        public string Mechanics;
        public string Vfx3D;
        public int MpCost;
        public int RangeMax;
        public ElementType Element = ElementType.Physical;
        public StatusEffectType InflictsStatus = StatusEffectType.None;
        public int RequiredLevel = 1;
        public float CooldownSeconds;
    }

    public sealed class ArcanaPrereq
    {
        public string ClassId;
        public int RequiredLevel;
    }

    public sealed class ArcanaClassDefinition
    {
        public string Id;
        public string Name;
        public string BaseJobName;
        public int ArcanaNumber; // 0..21
        public string ArcanaTitle;
        public JobType MappedCoreJob;
        public string CosmicOrigin;
        public List<ArcanaPrereq> Prerequisites = new List<ArcanaPrereq>();
        public int RequiredCrystallizedKills;
        public string[] AllowedEquipment;
        public string VisualStyle3D;
        public string CommandSetName;
        public List<ArcanaSkillEntry> ActiveSkills = new List<ArcanaSkillEntry>();
        public string[] ReactionSkills;
        public string[] SupportSkills;
        public string[] MovementSkills;
        public int BaseMove = 4;
        public int BaseJump = 3;
    }

    public sealed class LegendaryArchetypeDefinition
    {
        public string Id;
        public string Name;
        public string BaseReference;
        public string CosmicOrigin;
        public string VisualStyle3D;
        public string[] AllowedEquipment;
        public string UniqueCommandSetName;
        public List<ArcanaSkillEntry> UniqueSkills = new List<ArcanaSkillEntry>();
    }

    /// <summary>
    /// Especificação funcional e numérica das habilidades passivas reais de cada Classe Arcana,
    /// Protagonista (herdeiro_anu) e Classe Secreta (arconte_eter).
    /// </summary>
    public sealed class ArcanaClassPassiveSpec
    {
        public string ClassId = "";
        public string SummaryPt = "";
        public int BaseAtkBonus;
        public float AtkPerLevel;
        public int BaseMagBonus;
        public float MagPerLevel;
        public int BaseDefBonus;
        public float DefPerLevel;
        public int BonusJump;
        public float FastCastBonusPercent;
        public float MpCostReductionPercent;
        public float DamageDealtBonusPercent;
        public float DamageTakenMultiplier = 1.0f;
        public float CritChanceBonus;
        public float MoveSpeedBonusPercent;
        public float CounterTriggerChance;
        public float CounterDamageFraction;
        public float OnHitMpRestoreFraction;
        public float LowHpAutoHealFraction;
        public float XpBonusPercent;
        public float JpBonusPercent;
        public bool GrantsFloatAtCombatStart;
        public bool GrantsAutoProtectAtStart;
        public bool GrantsAutoShellAtStart;
        public bool GrantsSilenceImmunity;
        public bool GrantsMoveRegenHp;
        public bool GrantsMoveRegenMp;

        public ArcanaClassPassiveSpec Clone()
        {
            return new ArcanaClassPassiveSpec
            {
                ClassId = ClassId ?? "",
                SummaryPt = SummaryPt ?? "",
                BaseAtkBonus = BaseAtkBonus,
                AtkPerLevel = AtkPerLevel,
                BaseMagBonus = BaseMagBonus,
                MagPerLevel = MagPerLevel,
                BaseDefBonus = BaseDefBonus,
                DefPerLevel = DefPerLevel,
                BonusJump = BonusJump,
                FastCastBonusPercent = FastCastBonusPercent,
                MpCostReductionPercent = MpCostReductionPercent,
                DamageDealtBonusPercent = DamageDealtBonusPercent,
                DamageTakenMultiplier = DamageTakenMultiplier,
                CritChanceBonus = CritChanceBonus,
                MoveSpeedBonusPercent = MoveSpeedBonusPercent,
                CounterTriggerChance = CounterTriggerChance,
                CounterDamageFraction = CounterDamageFraction,
                OnHitMpRestoreFraction = OnHitMpRestoreFraction,
                LowHpAutoHealFraction = LowHpAutoHealFraction,
                XpBonusPercent = XpBonusPercent,
                JpBonusPercent = JpBonusPercent,
                GrantsFloatAtCombatStart = GrantsFloatAtCombatStart,
                GrantsAutoProtectAtStart = GrantsAutoProtectAtStart,
                GrantsAutoShellAtStart = GrantsAutoShellAtStart,
                GrantsSilenceImmunity = GrantsSilenceImmunity,
                GrantsMoveRegenHp = GrantsMoveRegenHp,
                GrantsMoveRegenMp = GrantsMoveRegenMp
            };
        }
    }

    /// <summary>
    /// Resultado determinístico da avaliação reativa da passiva de classe ao sofrer um golpe.
    /// </summary>
    public sealed class PassiveReactionResult
    {
        public bool TriggeredCounter;
        public int CounterDamage;
        public int RestoredMp;
        public int AutoHealedHp;
        public string SummaryPt = "";
    }

    /// <summary>
    /// Motor de Regras dos Status e Evolução Arcana ("Crônicas do Éter Partido").
    /// </summary>
    public static class AetherStatusRules
    {
        public static bool CanUnitMove(CombatUnitState unit)
        {
            if (unit == null || !unit.IsAlive) return false;
            return !unit.HasStatus(StatusEffectType.Immobilize)
                && !unit.HasStatus(StatusEffectType.Stop)
                && !unit.HasStatus(StatusEffectType.Petrify)
                && !unit.HasStatus(StatusEffectType.Sleep)
                && !unit.HasStatus(StatusEffectType.Stun);
        }

        public static bool CanUnitAct(CombatUnitState unit)
        {
            if (unit == null || !unit.IsAlive) return false;
            return !unit.HasStatus(StatusEffectType.Disable)
                && !unit.HasStatus(StatusEffectType.Stop)
                && !unit.HasStatus(StatusEffectType.Petrify)
                && !unit.HasStatus(StatusEffectType.Sleep)
                && !unit.HasStatus(StatusEffectType.Stun);
        }

        public static bool CanCastMagic(CombatUnitState unit)
        {
            if (!CanUnitAct(unit)) return false;
            return !unit.HasStatus(StatusEffectType.Silence)
                && !unit.HasStatus(StatusEffectType.Berserk)
                && !unit.HasStatus(StatusEffectType.Toad);
        }

        public static float GetChargeTimeMultiplier(CombatUnitState unit)
        {
            if (unit == null) return 1f;
            if (unit.HasStatus(StatusEffectType.Stop) || unit.HasStatus(StatusEffectType.Petrify) || unit.HasStatus(StatusEffectType.Sleep))
                return 0f;

            float mult = 1f;
            if (unit.HasStatus(StatusEffectType.Haste)) mult *= 1.50f;
            if (unit.HasStatus(StatusEffectType.Slow)) mult *= 0.50f;
            return mult;
        }

        public static float GetPhysicalDamageMultiplier(CombatUnitState attacker, CombatUnitState defender)
        {
            float mult = 1f;
            if (attacker != null)
            {
                if (attacker.HasStatus(StatusEffectType.Berserk)) mult *= 1.50f;
                if (attacker.HasStatus(StatusEffectType.Invisible)) mult *= 2.00f;
                if (attacker.HasStatus(StatusEffectType.Toad)) mult *= 0.15f;
            }
            if (defender != null)
            {
                if (defender.HasStatus(StatusEffectType.Protect)) mult *= 0.67f;
            }
            return mult;
        }

        /// <summary>Alinhado com MapStatusRules.FaithMagicMultiplier (+20% poder mágico sob Faith = 100).</summary>
        public const float FaithMagicMultiplier = 1.20f;

        private static float ScaleFaithFactor(int faith)
        {
            int f = Math.Max(0, Math.Min(100, faith));
            if (f <= 0) return 0f;
            if (f <= 70) return f / 70f;
            return 1.0f + ((f - 70f) / 30f) * (FaithMagicMultiplier - 1.0f);
        }

        public static float GetMagicalDamageMultiplier(CombatUnitState attacker, CombatUnitState defender)
        {
            int atkFaith = attacker != null ? attacker.EffectiveFaith : 70;
            int defFaith = defender != null ? defender.EffectiveFaith : 70;

            // Atheist (Corte de Sinal) força Sintonia 0 -> imunidade mágica total
            if (atkFaith <= 0 || defFaith <= 0) return 0f;

            // Normalizado em torno de 70x70 = 1.0; Super-Sintonia (100) aplica FaithMagicMultiplier (1.20x)!
            float faithScale = ScaleFaithFactor(atkFaith) * ScaleFaithFactor(defFaith);
            if (defender != null && defender.HasStatus(StatusEffectType.Shell))
                faithScale *= 0.67f;
            return faithScale;
        }

        public static float GetPhysicalHitChanceMultiplier(CombatUnitState attacker)
        {
            if (attacker != null && attacker.HasStatus(StatusEffectType.Blind))
                return 0.50f;
            return 1.0f;
        }

        public static bool CanUnlockArcanaClass(string classId, Dictionary<string, int> classLevels, int crystallizedKills = 0)
        {
            var def = AetherChroniclesCatalog.GetClass(classId);
            if (def == null) return false;
            if (crystallizedKills < def.RequiredCrystallizedKills) return false;
            if (def.Prerequisites == null || def.Prerequisites.Count == 0) return true;
            if (classLevels == null) return false;

            for (int i = 0; i < def.Prerequisites.Count; i++)
            {
                var req = def.Prerequisites[i];
                if (!classLevels.TryGetValue(req.ClassId, out int lvl) || lvl < req.RequiredLevel)
                    return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Bíblia Completa de Backend: "Crônicas do Éter Partido"
    /// - 9 Buffs + 16 Debuffs (25 Status Effects com Mecânica + Cenografia 3D)
    /// - 22 Classes Arcanas (Arcanos 0 a XXI com Origem Cósmica, Pré-requisitos, Equipamentos, VFX 3D e Habilidades)
    /// - 9 Arquétipos Lendários (Heróis Únicos com Lore, Estilo 3D e Habilidades Exclusivas)
    /// </summary>
    public static class AetherChroniclesCatalog
    {
        private static readonly Dictionary<StatusEffectType, AetherStatusDefinition> _statuses = new Dictionary<StatusEffectType, AetherStatusDefinition>();
        private static readonly Dictionary<string, ArcanaClassDefinition> _classes = new Dictionary<string, ArcanaClassDefinition>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<ArcanaClassDefinition> _classList = new List<ArcanaClassDefinition>();
        private static readonly Dictionary<string, LegendaryArchetypeDefinition> _legendaries = new Dictionary<string, LegendaryArchetypeDefinition>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<LegendaryArchetypeDefinition> _legendaryList = new List<LegendaryArchetypeDefinition>();
        private static bool _initialized;

        public static IReadOnlyCollection<AetherStatusDefinition> AllStatuses
        {
            get { EnsureInitialized(); return _statuses.Values; }
        }

        public static IReadOnlyList<ArcanaClassDefinition> AllClasses
        {
            get { EnsureInitialized(); return _classList; }
        }

        public static IReadOnlyList<LegendaryArchetypeDefinition> AllLegendaries
        {
            get { EnsureInitialized(); return _legendaryList; }
        }

        public static AetherStatusDefinition GetStatus(StatusEffectType type)
        {
            EnsureInitialized();
            return _statuses.TryGetValue(type, out var d) ? d : null;
        }

        public static ArcanaClassDefinition GetClass(string id)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(id)) return null;
            return _classes.TryGetValue(id, out var c) ? c : null;
        }

        public static LegendaryArchetypeDefinition GetLegendary(string id)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(id)) return null;
            return _legendaries.TryGetValue(id, out var l) ? l : null;
        }

        public static ArcanaClassDefinition ProtagonistClass
        {
            get { EnsureInitialized(); return _protagonistClass; }
        }

        public static ArcanaClassDefinition SpecialCosmicMageClass
        {
            get { EnsureInitialized(); return _specialCosmicMageClass; }
        }

        private static ArcanaClassDefinition _protagonistClass;
        private static ArcanaClassDefinition _specialCosmicMageClass;

        public static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;
            RegisterStatuses();
            RegisterProtagonistClass();
            RegisterSpecialCosmicMageClass();
            Register22ArcanaClasses();
            Register9LegendaryArchetypes();
            RegisterClassPassives();
            RebuildSkillIndex();
            RegisterNewSkillCinematicsInUxCatalog();
        }

        private static void RegisterProtagonistClass()
        {
            _protagonistClass = ClassSkillBarAndCooldownSystem.BuildProtagonistClassDefinition();
            if (_protagonistClass != null && !string.IsNullOrEmpty(_protagonistClass.Id))
                _classes[_protagonistClass.Id] = _protagonistClass;
        }

        private static void RegisterSpecialCosmicMageClass()
        {
            _specialCosmicMageClass = SpecialCosmicMageClassSystem.BuildClassDefinition();
            if (_specialCosmicMageClass != null && !string.IsNullOrEmpty(_specialCosmicMageClass.Id))
                _classes[_specialCosmicMageClass.Id] = _specialCosmicMageClass;
        }

        private static void AddStatus(StatusEffectType type, string id, string namePt, string baseName, bool isBuff, string mech, string vfx3d, string hex)
        {
            _statuses[type] = new AetherStatusDefinition
            {
                Type = type,
                Id = id,
                NamePt = namePt,
                BaseName = baseName,
                IsBuff = isBuff,
                Mechanics = mech,
                Vfx3DDescription = vfx3d,
                PrimaryColorHex = hex
            };
        }

        private static void RegisterStatuses()
        {
            // 9 Buffs
            AddStatus(StatusEffectType.Protect, "protect", "Campo Físico", "Protect", true, "Reduz dano físico recebido em 33%.", "Placas de energia âmbar-dourada metálica pulsando nos ombros e tórax.", "#F5B841");
            AddStatus(StatusEffectType.Shell, "shell", "Campo Arcano", "Shell", true, "Reduz dano mágico recebido em 33% e diminui chance de debuffs.", "Runas prateadas e violeta orbitando lentamente ao redor da cintura com poeira estelar.", "#B58CFF");
            AddStatus(StatusEffectType.Haste, "haste", "Aceleração", "Haste", true, "Velocidade de turno (CT) aumentada em +50%.", "Linhas de vento dourado e faíscas cinéticas saindo dos calcanhares e ombros.", "#FFD95A");
            AddStatus(StatusEffectType.Regen, "regen", "Nanoregeneração", "Regen", true, "Recupera 10% do HP máximo no início de cada turno.", "Enxame suave de micro-esporos luminosos verde-jade subindo da armadura.", "#2EE59D");
            AddStatus(StatusEffectType.Reraise, "reraise", "Backup Vital", "Reraise", true, "Ao cair a 0 HP, revive automaticamente no turno seguinte com pouco HP.", "Chama branca estelar em formato de fênix minimalista acima do ombro direito.", "#F0F8FF");
            AddStatus(StatusEffectType.Reflect, "reflect", "Espelho de Fase", "Reflect", true, "Rebate a próxima magia direcionada para o lado oposto.", "Três escudos de cristal lapidado prismático girando ao redor do personagem.", "#7AE8FF");
            AddStatus(StatusEffectType.Float, "float", "Antigravidade", "Float", true, "Flutua 1m acima do piso (+1.0m vantagem vertical); imune a ataques terrestres (Earth) e dano de queda; escala qualquer altura/paredão ignorando JumpHeight.", "Pedregulhos e poeira levitando sob as botas com distorção suave de ar.", "#64D2FF");
            AddStatus(StatusEffectType.Invisible, "invisible", "Camuflagem", "Invisible", true, "Inimigos ignoram o alvo; próximo ataque dá dano dobrado e encerra o efeito.", "Refração óptica estilo camaleão/vidro líquido quase transparente.", "#A8D5E5");
            AddStatus(StatusEffectType.Faith, "faith", "Super-Sintonia", "Faith", true, "Força Sintonia para 100 (maximiza dano e cura mágica causada e recebida).", "Olhos brilham em azul-celeste intenso com anéis de constelações acima da cabeça.", "#48BFFF");

            // 16 Debuffs
            AddStatus(StatusEffectType.Poison, "poison", "Radiação", "Poison", false, "Perde 12,5% do HP máximo ao fim de cada turno.", "Névoa tóxica verde-ácido escorrendo do corpo com bolhas químicas nos pés.", "#7CFF3A");
            AddStatus(StatusEffectType.Blind, "blind", "Blefe Óptico", "Blind", false, "Reduz drasticamente a precisão física (-50%).", "Fumaça escura densa com cinzas cintilantes cobrindo os olhos.", "#3C3E4A");
            AddStatus(StatusEffectType.Silence, "silence", "Silenciador", "Silence", false, "Impede uso de magias e habilidades vocais.", "Faixas de selos rúnicos vermelhos travados em 'X' diante do rosto.", "#E0485A");
            AddStatus(StatusEffectType.Sleep, "sleep", "Hibernação", "Sleep", false, "Perde turnos até o tempo acabar ou receber dano físico.", "Corpo inclinado; esporos azuis soníferos flutuam em espiral acima da cabeça.", "#5B84FF");
            AddStatus(StatusEffectType.Immobilize, "immobilize", "Âncora Gravitacional", "Immobilize", false, "Zera movimento (não anda), mas ainda ataca e usa skills.", "Pesos de energia gravitacional roxo-ferro prendendo as botas ao chão.", "#7F4CFF");
            AddStatus(StatusEffectType.Disable, "disable", "Travamento Motor", "Disable", false, "Impede ações (ataques/skills), mas permite caminhar.", "Filamentos de eletricidade estática laranja envolvendo os braços e mãos.", "#FF8A2B");
            AddStatus(StatusEffectType.Slow, "slow", "Desaceleração", "Slow", false, "Velocidade de turno (CT) reduzida pela metade (-50%).", "Lama temporal azul-escura escorrendo pelas pernas em câmera lenta.", "#284B8C");
            AddStatus(StatusEffectType.Stop, "stop", "Estase", "Stop", false, "Congela totalmente a unidade (sem turno, ação, movimento ou esquiva).", "Travado no frame exato envolto em película de gelo temporal transparente.", "#9BE8FF");
            AddStatus(StatusEffectType.Petrify, "petrify", "Cristalização", "Petrify", false, "Transforma em estátua mineral inativa; todo o time assim resulta em derrota.", "Malha 3D coberta por shader de quartzo cinza-azulado rachado e rígido.", "#7E8C9E");
            AddStatus(StatusEffectType.Confuse, "confuse", "Curto-Circuito", "Confuse", false, "Perde controle e ataca aliados/inimigos aleatoriamente; cura com dano físico.", "Faíscas desordenadas e estrelas de luz caótica girando tortas sobre a cabeça.", "#FFDC42");
            AddStatus(StatusEffectType.Berserk, "berserk", "Fúria Neural", "Berserk", false, "Perde controle, ganha +50% PA e só ataca fisicamente o inimigo mais próximo.", "Vapor escaldante vermelho-sangue nos ombros com veias luminosas no rosto.", "#D92626");
            AddStatus(StatusEffectType.Charm, "charm", "Sedução Neural", "Charm", false, "Luta temporariamente pelo time oposto; cura ao sofrer dano físico.", "Pétalas rosadas bioluminescentes e névoa aromática cintilante orbitando a cabeça.", "#FF6EB4");
            AddStatus(StatusEffectType.Doom, "doom", "Sentença", "Doom", false, "Contagem regressiva de 3 turnos; ao zerar, nocaute instantâneo (0 HP).", "Chama espectral roxo-negra formando relógio de caveira com 3, 2, 1 queimando.", "#6D1B99");
            AddStatus(StatusEffectType.Toad, "toad", "Mutação", "Toad", false, "Transforma o alvo em pequeno anfíbio bioluminescente mutado (sem skills).", "Substituição do modelo 3D por sapo-cristal pós-apocalíptico saltitante.", "#52D66A");
            AddStatus(StatusEffectType.Undead, "undead", "Necro-Vírus", "Undead", false, "Curas causam dano; pode voltar à vida sozinho após morrer.", "Pele/armadura desaturada com esporos cinzentos e olhos brilhando em roxo pálido.", "#8B7AA8");
            AddStatus(StatusEffectType.Atheist, "atheist", "Corte de Sinal", "Atheist", false, "Força Sintonia para 0 (imune a toda magia de dano, cura ou debuff mágico).", "Poeira de ferro cinzenta em aura opaca que absorve qualquer brilho mágico.", "#6E737D");
            AddStatus(StatusEffectType.Pressagio, "pressagio", "Presságio", "Omen", false, "Aura científico-espiritual do Arconte do Éter: reduz Defesa Física (-25%) e Defesa Mágica (-25%) de monstros próximos (-15% em Chefes).", "Selos estelares índigo-dourados girando invertidos sob o inimigo enfraquecendo sua armadura e aura.", "#B46EFF");
        }

        private static ArcanaSkillEntry Sk(string id, string name, string mech, string vfx, int mp = 5, int range = 1, ElementType el = ElementType.Physical, StatusEffectType st = StatusEffectType.None, int reqLv = 1)
        {
            mp = Math.Max(ClassSkillBarAndCooldownSystem.MinBasicMpCost, mp);
            bool isAoeOrUlt = reqLv >= 45 || mp >= 24 ||
                (mech != null && (mech.IndexOf("área", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  mech.IndexOf("Ultimate", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  mech.IndexOf("cruz", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  mech.IndexOf("cone", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  mech.IndexOf("leque", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  mech.IndexOf("cadeia", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  mech.IndexOf("diamante", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  mech.IndexOf("em linha", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  mech.IndexOf("ao redor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  mech.IndexOf("adjacentes", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  mech.IndexOf("360", StringComparison.OrdinalIgnoreCase) >= 0));
            float cd = Math.Max(
                ClassSkillBarAndCooldownSystem.MinBasicCooldownSeconds,
                ClassSkillBarAndCooldownSystem.ComputeScaledCooldownSeconds(id, reqLv, mp, 1.0f + (reqLv / 85f) * 1.2f, isAoeOrUlt));
            return new ArcanaSkillEntry
            {
                Id = id, Name = name, Mechanics = mech, Vfx3D = vfx,
                MpCost = mp, RangeMax = range, Element = el, InflictsStatus = st,
                RequiredLevel = reqLv, CooldownSeconds = cd
            };
        }

        private static ArcanaPrereq Req(string classId, int level) => new ArcanaPrereq { ClassId = classId, RequiredLevel = level };

        private static void AddClass(ArcanaClassDefinition c)
        {
            _classes[c.Id] = c;
            _classList.Add(c);
        }

        private static void Register22ArcanaClasses()
        {
            // 1. Sucateiro — Arcano 0: O Louco (6 habilidades: Lv. 1, 5, 15, 30, 55, 85)
            AddClass(new ArcanaClassDefinition
            {
                Id = "sucateiro", Name = "Sucateiro", BaseJobName = "Squire", ArcanaNumber = 0, ArcanaTitle = "O Louco",
                MappedCoreJob = JobType.Colonist,
                CosmicOrigin = "Errantes sem nome que sobreviveram nas cinzas da Convergência com a faísca humana pura do ponto zero.",
                AllowedEquipment = new[] { "Vibro-Faca", "Espada Energética", "Machado Hidráulico", "Mangual Gravitacional", "Capuz", "Traje", "Acessório" },
                VisualStyle3D = "Exo-traje tático de sobrevivência orbital com reator portátil, faíscas quentes e blindagem modular.",
                CommandSetName = "Sobrevivência",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("suc_rush",        "Investida Cinética",     "Avanço físico rápido com chance de empurrar o alvo 1 tile.", "Avanço brusco levantando poeira e faíscas brancas.", 5, 1, ElementType.Physical, StatusEffectType.None, 1),
                    Sk("suc_focus",       "Sobrecarga de Núcleo",   "Eleva o poder físico (+15% PA) acumulável na batalha.", "Vapor quente sai do traje com faíscas douradas subindo do chão.", 5, 1, ElementType.Physical, StatusEffectType.None, 5),
                    Sk("suc_shrapnel",    "Disparo de Estilhaço",   "Arremesso tático à distância (alcance 4) com dano perfurante e empurrão.", "Estilhaço energético disparado em arco luminoso.", 6, 4, ElementType.Physical, StatusEffectType.None, 15),
                    Sk("suc_first_aid",        "Sutura de Campo",        "Restaura HP próprio/aliado e limpa Blefe Óptico, Radiação e Silenciador.", "Spray rápido de névoa medicinal branca-esmeralda.", 10, 2, ElementType.Light, StatusEffectType.None, 30),
                    Sk("suc_magnet_barricade", "Barricada Magnética",    "Ergue placas magnéticas ao redor reduzindo dano sofrido e causando impacto físico de repulsão em inimigos adjacentes.", "Escudos magnéticos hexagonais pulsam ao redor do sobrevivente.", 14, 2, ElementType.Physical, StatusEffectType.Protect, 42),
                    Sk("suc_adapt_armor",      "Adaptação de Campo",     "Ativa blindagem modular (-25% dano sofrido) e imune a empurrão por 3 turnos.", "Placas cinéticas de titânio se fecham ao redor do traje.", 16, 1, ElementType.Physical, StatusEffectType.Protect, 55),
                    Sk("suc_scrap_nova_burst", "Detonação de Sucata",    "Sobrecarrega o reator portátil lançando explosão termocinética em área com estilhaços incandescentes e Queimadura.", "Gêiser incandescente de sucata fundida explode em nuvem vulcânica.", 24, 4, ElementType.Fire, StatusEffectType.Burn, 70),
                    Sk("suc_last_stand",       "Instinto do Ponto Zero", "Ultimate de Sobrevivência: dano colossal escalado pelo HP perdido + Haste + Reraise.", "Explosão branca-ouro do ponto zero envolve o sobrevivente.", 28, 2, ElementType.Cosmic, StatusEffectType.Reraise, 85)
                },
                ReactionSkills = new[] { "Contragolpe Cinético" },
                SupportSkills = new[] { "Coleta de Dados (+JP)", "Modo Defesa", "Equipar Machados", "Domador de Mutantes" },
                MovementSkills = new[] { "Propulsor +1" }
            });

            // 2. Bio-Alquimista — Arcano I: O Mago (6 habilidades: Lv. 1, 5, 15, 30, 55, 85)
            AddClass(new ArcanaClassDefinition
            {
                Id = "bio_alquimista", Name = "Bio-Alquimista", BaseJobName = "Chemist", ArcanaNumber = 1, ArcanaTitle = "O Mago",
                MappedCoreJob = JobType.BioMage,
                CosmicOrigin = "Estudiosos do sangue luminescente das plantas mutadas e laboratórios orbitais que transformam matéria em milagre vivo.",
                AllowedEquipment = new[] { "Vibro-Faca", "Rifle de Pulso", "Capuz", "Traje", "Acessório" },
                VisualStyle3D = "Vidro temperado, tubos de ensaio bioluminescentes (esmeralda, ciano, âmbar) e vapores químicos.",
                CommandSetName = "Bio-Insumos",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("alq_nanosoro",     "Cápsula de Nano-Soro",    "Dispara cápsula curativa que restaura HP até 4 tiles de distância.", "Frasco brilhante esmeralda explode em gotículas curativas.", 6, 4, ElementType.Light, StatusEffectType.None, 1),
                    Sk("alq_acid_flask",   "Ampola Corrosiva",        "Explosão ácida em cruz (alcance 4) causando dano e aplicando Radiação (Poison).", "Ampola verde-neon estoura em névoa química corrosiva.", 8, 4, ElementType.Dark, StatusEffectType.Poison, 5),
                    Sk("alq_antitoxin",    "Soro Purificador",        "Remove todos os debuffs químicos e mentais de um aliado à distância.", "Névoa branca cristalina dissolve toxinas no alvo.", 10, 4, ElementType.Light, StatusEffectType.None, 15),
                    Sk("alq_eter_cell",      "Injeção de Célula de Éter","Restaura grande reserva de MP e acelera o fluxo mágico do aliado.", "Ampola azul-dourada estoura em névoa energética de Éter.", 14, 4, ElementType.Cosmic, StatusEffectType.None, 30),
                    Sk("alq_cryo_catalyst",  "Catalisador Criogênico",  "Arremessa frasco de nitrogênio quântico em área congelando o solo com dano glacial e Slow intenso.", "Cristais criogênicos estilhaçam em explosão azul-prata.", 16, 4, ElementType.Ice, StatusEffectType.Slow, 42),
                    Sk("alq_defib",          "Desfibrilador Quântico",  "Revive aliado caído à distância com 65% HP e barreira vital temporária.", "Cápsula dourada dispara pulso elétrico revitalizante.", 22, 4, ElementType.Lightning, StatusEffectType.None, 55),
                    Sk("alq_mutagen_geyser", "Gêiser Mutagênico",       "Catalisa erupção química em área no solo causando dano ácido corrosivo severo e aplicando Radiação (Poison) e Blind.", "Gêiser ácido bioluminescente irrompe do piso em fumaça tóxica.", 28, 5, ElementType.Dark, StatusEffectType.Poison, 70),
                    Sk("alq_panacea_nova",   "Elixir da Convergência",  "Ultimate Alquímica: restaura 100% HP/MP em área, limpa debuffs e aplica Regen + Protect.", "Cúpula prismática esmeralda-ouro regenera toda a equipe.", 38, 4, ElementType.Light, StatusEffectType.Regen, 85)
                },
                ReactionSkills = new[] { "Injeção Automática" },
                SupportSkills = new[] { "Disparo de Cápsula (Inata)", "Trava de Segurança", "Troca Rápida" },
                MovementSkills = new[] { "Scanner de Relíquias" }
            });

            // 3. Vanguarda — Arcano IV: O Imperador (6 habilidades: Lv. 1, 5, 15, 30, 55, 85)
            AddClass(new ArcanaClassDefinition
            {
                Id = "vanguarda", Name = "Vanguarda", BaseJobName = "Knight", ArcanaNumber = 4, ArcanaTitle = "O Imperador",
                MappedCoreJob = JobType.Vanguard,
                CosmicOrigin = "Muralhas vivas temperadas com pó de meteorito, encarnando Ordem, Gravidade Firme e Autoridade.",
                Prerequisites = new List<ArcanaPrereq> { Req("sucateiro", 2) },
                AllowedEquipment = new[] { "Espada Energética", "Espada-Relíquia", "Escudo Defletor", "Capacete Pesado", "Exo-Armadura", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Aço escovado pesado, placas hidráulicas, brasões dourado-cobre e impactos sísmicos.",
                CommandSetName = "Sabotagem Tática",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("van_bastion_taunt", "Chamado do Bastião",    "Gera Enmity massivo em área, provoca inimigos e aplica Protect em si.", "Brasão dourado-safira pulsa onda gravitacional atraindo alvos.", 6, 3, ElementType.Physical, StatusEffectType.Protect, 1),
                    Sk("van_break_weapon",  "Quebra de Armamento",   "Golpe tático pesado que reduz -30% do ATK da arma do alvo.", "Lâmina cobre-incandescente racha o armamento inimigo.", 10, 1, ElementType.Physical, StatusEffectType.None, 5),
                    Sk("van_break_armor",   "Ruptura de Couraça",    "Parte a blindagem inimiga reduzindo -35% DEF física por 3 turnos.", "Impacto pesado estilhaça placas metálicas em faíscas.", 12, 1, ElementType.Physical, StatusEffectType.None, 15),
                    Sk("van_kinetic_brake",     "Freio Cinético",        "Trava as articulações do inimigo causando dano e Slow (-50% CT).", "Selo de ferro luminoso prende os pés do inimigo.", 14, 2, ElementType.Physical, StatusEffectType.Slow, 30),
                    Sk("van_aegis_fortress",    "Fortaleza Égide",       "Crava o escudo no solo gerando muralha hexagonal ao redor concedendo Campo Físico e Campo Arcano aos aliados e atraindo inimigos.", "Muralha hexagonal dourado-safira ergue-se protegendo o grupo.", 16, 2, ElementType.Light, StatusEffectType.Shell, 42),
                    Sk("van_ether_drain",       "Corte de Interferência","Drena 35% do MP do alvo, reduz poder mágico e aplica Silence.", "Arco magnético suga faíscas de Éter para a lâmina.", 18, 2, ElementType.Dark, StatusEffectType.Silence, 55),
                    Sk("van_seismic_cataclysm", "Cataclismo Sísmico",    "Concentra gravidade no aço e golpeia o solo abrindo fissuras em área de magma com alto dano físico e empurrão.", "Gêiseres tectônicos de magma e ferro irrompem sob os inimigos.", 26, 3, ElementType.Earth, StatusEffectType.Immobilize, 70),
                    Sk("van_titan_slam",        "Esmagamento Titânico",  "Ultimate da Vanguarda: impacto sísmico em diamante com dano massivo, Stun e arremesso.", "Salto pesado abre cratera dourada sísmica derrubando todos ao redor.", 32, 2, ElementType.Earth, StatusEffectType.Stun, 85)
                },
                ReactionSkills = new[] { "Bloqueio de Lâmina (Parry)" },
                SupportSkills = new[] { "Equipar Exo-Armadura", "Equipar Escudos", "Equipar Espadas" },
                MovementSkills = Array.Empty<string>(), BaseMove = 3
            });

            // 4. Atirador de Fótons — Arcano XVI: A Torre (6 habilidades: Lv. 1, 5, 15, 30, 55, 85)
            AddClass(new ArcanaClassDefinition
            {
                Id = "atirador_fotons", Name = "Atirador de Fótons", BaseJobName = "Archer", ArcanaNumber = 16, ArcanaTitle = "A Torre",
                MappedCoreJob = JobType.StarRanger,
                CosmicOrigin = "Sentinelas das torres arruinadas canalizando luz estelar residual através de lentes de quartzo.",
                Prerequisites = new List<ArcanaPrereq> { Req("sucateiro", 2) },
                AllowedEquipment = new[] { "Arco de Fótons", "Besta Eletromagnética", "Escudo Defletor (com Besta)", "Capuz", "Traje", "Acessório" },
                VisualStyle3D = "Lentes ópticas, feixes solares concentrados, fibra luminosa branca-ciano e faíscas fotônicas.",
                CommandSetName = "Mira Calibrada",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("ati_focused_shot", "Tiro Concentrado",           "Disparo óptico de alta precisão (alcance 6) com +15% taxa crítica.", "Luz solar sugada em anel óptico estourando em flecha ciano.", 6, 6, ElementType.Physical, StatusEffectType.None, 1),
                    Sk("ati_knee_shot",    "Tiro no Joelho",             "Disparo tático que aplica Âncora Gravitacional (Immobilize) à distância.", "Feixe ciano trava nas pernas do alvo com anel de estase.", 10, 6, ElementType.Physical, StatusEffectType.Immobilize, 5),
                    Sk("ati_recoil_vault", "Salto de Recuo",             "Atira e salta para trás ganhando distância segura e +20% esquiva.", "Disparo duplo impulsiona o atirador em acrobacia luminosa.", 12, 5, ElementType.Physical, StatusEffectType.Haste, 15),
                    Sk("ati_armor_pierce",     "Disparo Perfurante de Fótons","Feixe contínuo em linha que ignora 45% da DEF física do alvo.", "Raio laser branco-ciano atravessa armaduras em linha reta.", 18, 7, ElementType.Light, StatusEffectType.None, 30),
                    Sk("ati_ricochet_salvo",   "Salva Ricochete",             "Dispara três flechas acústicas que ricocheteiam em até 3 alvos próximos com pulsos sônicos perfurantes.", "Anéis sônicos azul-brancos reverberam entre os alvos atingidos.", 18, 7, ElementType.Physical, StatusEffectType.None, 42),
                    Sk("ati_headshot_aim",     "Mira Craniana — Headshot",    "Calibração mortal com +40% chance de Headshot e bônus de terreno alto.", "Retícula holográfica dourada fecha no ponto vital antes do disparo.", 24, 7, ElementType.Physical, StatusEffectType.Blind, 55),
                    Sk("ati_orbital_rail_prism","Lança Orbital Prismática",   "[CAST 1.75s] Trava cilindro orbital no céu dobrando a luz para dentro e dispara feixe railgun hipercinético com ondas concêntricas e relâmpago em cadeia.", "Cilindro orbital de prismas refrata feixe hipercinético com ondas elétricas.", 32, 8, ElementType.Lightning, StatusEffectType.Stun, 70),
                    Sk("ati_photon_rain",      "Chuva de Fótons Orbitais",    "Ultimate Balística: saraivada orbital em área grande com múltiplos acertos críticos.", "Dezenas de lanças de luz solar despencam do céu em diamante.", 36, 8, ElementType.Light, StatusEffectType.None, 85)
                },
                ReactionSkills = new[] { "Overclock de Velocidade", "Defletor Balístico" },
                SupportSkills = new[] { "Equipar Bestas", "Mira a Laser (Concentration)" },
                MovementSkills = new[] { "Impulso Vertical +1" }
            });

            // 5. Cibermonge — Arcano VIII: A Força (8 habilidades: Lv. 1, 5, 15, 25, 40, 58, 76, 92)
            AddClass(new ArcanaClassDefinition
            {
                Id = "cibermonge", Name = "Cibermonge", BaseJobName = "Monk", ArcanaNumber = 8, ArcanaTitle = "A Força",
                MappedCoreJob = JobType.Vanguard,
                CosmicOrigin = "Monges das montanhas magnéticas que descobriram o corpo humano como o maior reator de Éter.",
                Prerequisites = new List<ArcanaPrereq> { Req("vanguarda", 3) },
                AllowedEquipment = new[] { "Mãos Vazias (Punhos Biônicos)", "Traje", "Acessório" },
                VisualStyle3D = "Energia chi dourado-âmbar orgânica com pistões de bronze e ondas de pressão no ar.",
                CommandSetName = "Artes Cinéticas",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("mon_spin",   "Impacto Giratório",       "Dano físico nos 4 tiles adjacentes com pressão circular.", "Anel de vento dourado e faíscas cinéticas.", 5, 1, ElementType.Physical, StatusEffectType.None, 1),
                    Sk("mon_aura",   "Pulso de Éter",           "Projeta bola de chi comprimido à distância (alcance 3).", "Esfera densa de ar comprimido e aura dourada.", 6, 3, ElementType.Physical, StatusEffectType.None, 5),
                    Sk("mon_chakra", "Fluxo Interno — Chakra",  "Canaliza Éter para restaurar HP e MP do usuário e aliados adjacentes.", "Flor de lótus dourada e esmeralda sobe do solo.", 5, 1, ElementType.Light, StatusEffectType.None, 15),
                    Sk("mon_purif",  "Descontaminar",           "Remove debuffs de aliados adjacentes com onda pura.", "Onda de luz branca dissolve partículas escuras.", 8, 1, ElementType.Light, StatusEffectType.None, 25),
                    Sk("mon_rep",    "Sequência Hidráulica",    "Combo frenético de múltiplos socos (3 a 9 impactos) com arremesso crítico.", "Rajada frenética de socos com rastros de calor laranja.", 14, 1, ElementType.Physical, StatusEffectType.None, 40),
                    Sk("mon_shock",  "Onda de Choque",          "Dano físico massivo em linha reta de até 8 tiles rasgando o terreno.", "Fenda luminosa dourada correndo pelo solo lançando pedras.", 18, 8, ElementType.Earth, StatusEffectType.None, 58),
                    Sk("mon_rev",    "Reanimar",                "Descarga de chi que revive aliado adjacente com 50% HP.", "Pulso vital dourado acende o tórax do aliado.", 20, 1, ElementType.Light, StatusEffectType.None, 76),
                    Sk("mon_doom",   "Golpe de Colapso",        "Ultimate do Cibermonge: palma de pressão letal com dano colossal e Sentença (Doom).", "Onda de pressão roxo-dourada atravessa o inimigo com arremesso 3.5m+.", 32, 1, ElementType.Dark, StatusEffectType.Doom, 92)
                },
                ReactionSkills = new[] { "Contra-Ataque", "Reflexo Preventivo", "Sobrevivência Crítica" },
                SupportSkills = new[] { "Punho Amplificado (Inata)" },
                MovementSkills = new[] { "Regeneração Cinética" }
            });

            // 6. Saqueador — Arcano XII: O Enforcado (6 habilidades: Lv. 1, 5, 15, 30, 55, 85)
            AddClass(new ArcanaClassDefinition
            {
                Id = "saqueador", Name = "Saqueador", BaseJobName = "Thief", ArcanaNumber = 12, ArcanaTitle = "O Enforcado",
                MappedCoreJob = JobType.StarRanger,
                CosmicOrigin = "Sobreviventes das metrópoles soterradas que invertem o ângulo para achar brechas em qualquer fortaleza.",
                Prerequisites = new List<ArcanaPrereq> { Req("atirador_fotons", 3) },
                AllowedEquipment = new[] { "Vibro-Faca", "Capuz", "Traje", "Acessório" },
                VisualStyle3D = "Capas esfarrapadas com néon discreto, cabos magnéticos prateados e movimentação ágil.",
                CommandSetName = "Extração",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("saq_backstab",      "Corte nas Costas",         "Ataque cirúrgico com dano massivo (+60% bônus pelas costas/flanco).", "Corte duplo relâmpago em arco prateado-ciano.", 5, 1, ElementType.Physical, StatusEffectType.None, 1),
                    Sk("saq_steal_gold",    "Sifão de Créditos & EXP",  "Rouba créditos, Pó de Estrela e drena EXP tático do alvo.", "Cabo magnético dourado extrai partículas brilhantes do alvo.", 6, 2, ElementType.Physical, StatusEffectType.None, 5),
                    Sk("saq_smoke_dash",    "Passo de Fumaça",          "Desaparece em cortina óptica ganhando Camuflagem (Invisible) e reposicionamento.", "Nuvem de fumaça prateada com refração óptica.", 12, 2, ElementType.Dark, StatusEffectType.Invisible, 15),
                    Sk("saq_steal_gear",    "Extração de Equipamento",  "Arranca item/equipamento equipado do inimigo enfraquecendo-o na hora.", "Gancho magnético de precisão puxa a peça brilhando.", 14, 2, ElementType.Physical, StatusEffectType.None, 30),
                    Sk("saq_mirage_feint",  "Finta de Miragem",         "Avanço fantasma deixando pós-imagem que ataca o flanco do alvo com alto crítico e concede Camuflagem breve.", "Pós-imagens ciano-prata flanqueiam o inimigo em velocidade neon.", 16, 3, ElementType.Physical, StatusEffectType.Invisible, 42),
                    Sk("saq_charm",         "Sedução Neural",           "Aplica Sedução Neural (Charm) fazendo o inimigo lutar pelo seu grupo.", "Sopro de poeira estelar rosa-dourada envolve a mente do alvo.", 20, 3, ElementType.Cosmic, StatusEffectType.Charm, 55),
                    Sk("saq_vault_breaker", "Arrombador Dimensional",   "Abre fenda espacial atravessando a guarda inimiga com corte dimensional que ignora 40% da DEF e rouba créditos extras.", "Portal de dobra rasga a guarda inimiga em lâmina abissal.", 26, 4, ElementType.Dark, StatusEffectType.Disable, 70),
                    Sk("saq_phantom_heist", "Roubo Quântico",           "Ultimate do Saqueador: 4 golpes fantasmas instantâneos + roubo de buffs e loot raro.", "Silhuetas de néon ciano cortam o alvo de todos os ângulos.", 34, 3, ElementType.Cosmic, StatusEffectType.None, 85)
                },
                ReactionSkills = new[] { "Evasão Dinâmica", "Mãos Magnéticas" },
                SupportSkills = new[] { "Colheita Biológica (Poach)" },
                MovementSkills = new[] { "Propulsor +2", "Salto +2" }, BaseMove = 4, BaseJump = 4
            });

            // 7. Luminar — Arcano II: A Sacerdotisa (8 habilidades: Lv. 1, 5, 15, 25, 45, 56, 68, 90)
            AddClass(new ArcanaClassDefinition
            {
                Id = "luminar", Name = "Luminar", BaseJobName = "White Mage", ArcanaNumber = 2, ArcanaTitle = "A Sacerdotisa",
                MappedCoreJob = JobType.BioMage,
                CosmicOrigin = "Guardiões da luz primordial que escutam a melodia das nebulosas berçário para curar e proteger.",
                Prerequisites = new List<ArcanaPrereq> { Req("bio_alquimista", 2) },
                AllowedEquipment = new[] { "Cajado Estelar", "Capuz", "Traje", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Luz divina branco pérola, ouro antigo, god rays volumétricos, penas luminosas e círculos astronômicos.",
                CommandSetName = "Luz Estelar",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("lum_restore",   "Luz Restauradora",         "Cura HP em área em cruz com energia solar purificadora.", "Colunas de luz solar e eclipse dourado curativo.", 10, 4, ElementType.Light, StatusEffectType.None, 1),
                    Sk("lum_regen",     "Campo de Nanoregeneração", "Aplica Regen em cruz recuperando HP a cada turno.", "Brisa verde-dourada de pólen estelar.", 12, 4, ElementType.Light, StatusEffectType.Regen, 5),
                    Sk("lum_protect",   "Égide Física",             "Aplica Campo Físico (Protect -33% dano físico) em cruz.", "Cúpulas concêntricas de ouro solar.", 14, 4, ElementType.Light, StatusEffectType.Protect, 15),
                    Sk("lum_shell",     "Domo Arcano",              "Aplica Campo Arcano (Shell -33% dano mágico) em cruz.", "Cúpulas de prata e runas violeta protetoras.", 14, 4, ElementType.Light, StatusEffectType.Shell, 25),
                    Sk("lum_purify",    "Purgação Estelar",         "Remove todos os debuffs negativos dos aliados em área.", "Onda de luz pura evapora selos negativos.", 18, 4, ElementType.Light, StatusEffectType.None, 45),
                    Sk("lum_sol_retrogrado", "Sol Retrógrado",       "[CAST 1.20s] Acende um sol em miniatura que gira de trás para frente no tempo: por 3s todo dano sofrido pelos aliados em área é rebobinado e devolvido como cura com Regen, e o brilho invertido cega os inimigos na borda.", "Sol negro de coroa dourada gira em sentido anti-horário; a luz cai para cima e as feridas se fecham ao contrário.", 26, 4, ElementType.Light, StatusEffectType.Regen, 56),
                    Sk("lum_resurrect", "Despertar Solar",          "Revive aliado com 100% HP e aplica Backup Vital (Reraise); destrói Necro-Vírus.", "Raio de aurora celestial com asas de luz etérea.", 28, 4, ElementType.Light, StatusEffectType.Reraise, 68),
                    Sk("lum_holy",      "Feixe Solar — Holy",       "Ultimate Luminar: dano mágico colossal de Luz sagrada em 1 alvo e cruz.", "Cinco esferas solares convergem em pilar de fogo solar divino.", 48, 5, ElementType.Light, StatusEffectType.None, 90)
                },
                ReactionSkills = new[] { "Auto-Reparo" },
                SupportSkills = new[] { "Blindagem de Éter" },
                MovementSkills = Array.Empty<string>()
            });

            // 8. Arcanista de Plasma — Arcano XV: O Diabo (7 habilidades: Lv. 1, 5, 15, 25, 45, 68, 90)
            AddClass(new ArcanaClassDefinition
            {
                Id = "arcanista_plasma", Name = "Arcanista de Plasma", BaseJobName = "Black Mage", ArcanaNumber = 15, ArcanaTitle = "O Diabo",
                MappedCoreJob = JobType.VoidChronomancer,
                CosmicOrigin = "Canalizadores dos reatores colapsados que dobram calor estelar, relâmpagos e o zero absoluto.",
                Prerequisites = new List<ArcanaPrereq> { Req("bio_alquimista", 2) },
                AllowedEquipment = new[] { "Condutor de Plasma", "Capuz", "Traje", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Plasma incandescente, relâmpagos ramificados violentos, geleiras pontiagudas e fumaça de combustão.",
                CommandSetName = "Fissão Elemental",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("arc_fire",  "Explosão de Plasma Solar", "Dano mágico de Fogo/Plasma em cruz + chance de Queimadura.", "Mini-estrela instável detona em onda termobárica.", 12, 4, ElementType.Fire, StatusEffectType.Burn, 1),
                    Sk("arc_bliz",  "Lança Crio-Zero",          "Dano mágico de Gelo em cruz + redução de velocidade.", "Estalagmites glaciais e nevasca cósmica.", 14, 4, ElementType.Ice, StatusEffectType.Slow, 5),
                    Sk("arc_thun",  "Arco Voltaico",            "Dano Elétrico em diamante (+30% em inimigos na água).", "Tempestade iônica dispara raios ramificados.", 16, 4, ElementType.Lightning, StatusEffectType.None, 15),
                    Sk("arc_pois",  "Nuvem de Radiação",        "Aplica Radiação (Poison) e dano contínuo em cruz.", "Nuvem química verde-esmeralda radioativa.", 18, 4, ElementType.Dark, StatusEffectType.Poison, 25),
                    Sk("arc_toad",  "Transmutação Quântica",    "Transforma o alvo em anfíbio mutado (Toad) bloqueando suas skills.", "Raio violeta-esmeralda reescreve a estrutura celular.", 22, 4, ElementType.Dark, StatusEffectType.Toad, 45),
                    Sk("arc_death",               "Desintegração Molecular", "Dano abissal altíssimo com chance de nocaute instantâneo (0 HP).", "Vórtice negro-carmesim e foice espectral.", 32, 4, ElementType.Dark, StatusEffectType.Doom, 68),
                    Sk("arc_antimatter_collapse", "Colapso de Antimatéria",  "[CAST 2.00s] Comprime micro-estrela flutuante sobre a área que inverte em explosão tripla cataclísmica aplicando Burn, Slow e descarga elétrica em cadeia.", "Micro-estrela de antimatéria contrai acima dos alvos e explode em três estágios elementais.", 44, 6, ElementType.Cosmic, StatusEffectType.Burn, 78),
                    Sk("arc_flare",               "Fulgor Estelar — Flare",  "Ultimate Arcana: explosão nuclear não-elemental colossal ignorando 30% MDEF.", "Implosão de luz seguida de supernova azul-branca.", 52, 5, ElementType.Cosmic, StatusEffectType.None, 90)
                },
                ReactionSkills = new[] { "Retaliação de Éter" },
                SupportSkills = new[] { "Amplificador de Fluxo" },
                MovementSkills = Array.Empty<string>()
            });

            // 9. Psiônico — Arcano IX: O Eremita (6 habilidades: Lv. 1, 5, 15, 30, 55, 85)
            AddClass(new ArcanaClassDefinition
            {
                Id = "psionico", Name = "Psiônico", BaseJobName = "Mystic", ArcanaNumber = 9, ArcanaTitle = "O Eremita",
                MappedCoreJob = JobType.BioMage,
                CosmicOrigin = "Sábios das cavernas de obsidiana que manipulam a mente coletiva do cosmos com um sussurro.",
                Prerequisites = new List<ArcanaPrereq> { Req("luminar", 3) },
                AllowedEquipment = new[] { "Condutor de Plasma", "Cajado Estelar", "Bastão de Ressonância", "Grimório", "Capuz", "Traje", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Névoas índigo e magenta, olhos místicos flutuantes, ondas psíquicas e runas manuscritas.",
                CommandSetName = "Artes Psiônicas",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("psi_blind",   "Blefe Óptico",           "Aplica Blind (-50% precisão física) e dano psíquico à distância.", "Fumaça índigo cintilante fecha a visão do inimigo.", 8, 4, ElementType.Dark, StatusEffectType.Blind, 1),
                    Sk("psi_silence", "Corte Vocal",            "Aplica Silenciador (Silence) impedindo magias e skills vocais.", "Selos rúnicos carmesim travam em X diante do alvo.", 10, 4, ElementType.Dark, StatusEffectType.Silence, 5),
                    Sk("psi_drain",   "Sifão Vital & de Éter",  "Drena 25% do HP e MP do alvo transferindo para o conjurador.", "Fios luminosos rubi e safira fluem até o bastão.", 14, 4, ElementType.Dark, StatusEffectType.None, 15),
                    Sk("psi_confuse",            "Curto-Circuito Neural", "Aplica Confuse fazendo o inimigo atacar aliados aleatoriamente.", "Olho psíquico dispara onda caótica violeta-ouro.", 18, 4, ElementType.Dark, StatusEffectType.Confuse, 30),
                    Sk("psi_resonance_shatter",  "Estilhaço Ressonante",  "Emite anéis psíquicos sônicos em área detonando marcas mentais, causando dano cósmico e aplicando Silence.", "Anéis concêntricos magenta-índigo estilhaçam sinapses na arena.", 18, 5, ElementType.Cosmic, StatusEffectType.Silence, 42),
                    Sk("psi_atheist",            "Corte de Sinal",        "Aplica Atheist zerando a Sintonia mágica e anulando buffs mágicos.", "Aura cinzenta opaca absorve todo brilho arcano.", 22, 4, ElementType.Cosmic, StatusEffectType.Atheist, 55),
                    Sk("psi_astral_singularity", "Singularidade Astral",  "Canaliza mente coletiva em vórtice gravitacional em área puxando inimigos e drenando Éter com dano sombrio intenso.", "Horizonte psiônico violeta-negro atrai alvos e drena mana.", 28, 5, ElementType.Dark, StatusEffectType.Slow, 70),
                    Sk("psi_petrify",            "Cristalização",         "Ultimate Psiônica: transforma inimigos em estátua de quartzo (Petrify) com dano severo.", "Veios de quartzo cinza-azulado sobem cristalizando o alvo.", 34, 4, ElementType.Earth, StatusEffectType.Petrify, 85)
                },
                ReactionSkills = new[] { "Reciclagem de Éter" },
                SupportSkills = new[] { "Reforço Estrutural" },
                MovementSkills = new[] { "Coletor de Fluxo" }
            });

            // 10. Cronomante Estelar — Arcano X: A Roda da Fortuna (6 habilidades: Lv. 1, 5, 15, 30, 55, 85)
            AddClass(new ArcanaClassDefinition
            {
                Id = "cronomante_estelar", Name = "Cronomante Estelar", BaseJobName = "Time Mage", ArcanaNumber = 10, ArcanaTitle = "A Roda da Fortuna",
                MappedCoreJob = JobType.VoidChronomancer,
                CosmicOrigin = "Sobreviventes das bolhas de dobra espacial que escutam o tique-taque das órbitas galácticas.",
                Prerequisites = new List<ArcanaPrereq> { Req("arcanista_plasma", 3) },
                AllowedEquipment = new[] { "Cajado Estelar", "Capuz", "Traje", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Astrolábios dourados, anéis planetários, lente gravitacional de Einstein e meteoros incandescentes.",
                CommandSetName = "Astro-Cronomancia",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("cro_haste",   "Aceleração Temporal",  "Aplica Haste (+50% velocidade CT) em aliados em área.", "Astrolábio dourado acelera sob os aliados.", 10, 4, ElementType.Cosmic, StatusEffectType.Haste, 1),
                    Sk("cro_slow",    "Dilatação Negativa",   "Aplica Slow (-50% CT) em inimigos em cruz com dano temporal.", "Astrolábio índigo desacelera o relógio inimigo.", 12, 4, ElementType.Cosmic, StatusEffectType.Slow, 5),
                    Sk("cro_float",   "Campo Antigravidade",  "Aplica Float (+1.0m altura, escala qualquer paredão, imune a Terra/Queda).", "Pedregulhos levitam sob as botas com distorção ciano.", 14, 4, ElementType.Cosmic, StatusEffectType.Float, 15),
                    Sk("cro_reflect",           "Espelho de Fase",       "Aplica Reflect rebatendo a próxima magia inimiga.", "Três escudos prismáticos giram ao redor do aliado.", 18, 4, ElementType.Cosmic, StatusEffectType.Reflect, 30),
                    Sk("cro_time_barrier",      "Barreira Cronométrica", "Ergue parede hexagonal temporal ao redor dos aliados concedendo Campo Arcano e acelerando a recarga das habilidades próximas.", "Domo hexagonal dourado-ciano retarda impactos inimigos.", 20, 4, ElementType.Cosmic, StatusEffectType.Shell, 42),
                    Sk("cro_gravity",           "Poço Gravitacional",    "Arranca 35% do HP máximo dos inimigos em área em singularidade.", "Esfera negra distorce o cenário antes de implodir.", 30, 4, ElementType.Dark, StatusEffectType.None, 55),
                    Sk("cro_gravity_inversion", "Inversão Gravitacional","[CAST 1.45s] Inverte a gravidade em área erguendo inimigos a 3,2m em Zero-G no ápice antes de esmagá-los no solo em cratera sísmica com Stun.", "Domo antigravitacional levita rochas e inimigos antes do colapso sísmico.", 34, 5, ElementType.Cosmic, StatusEffectType.Stun, 70),
                    Sk("cro_meteor",            "Chuva de Meteoros",     "Ultimate Cronomante: bombardeio cósmico não-elemental colossal em área gigante.", "Rochas cósmicas em plasma roxo-laranja abrem crateras.", 60, 5, ElementType.Cosmic, StatusEffectType.Stun, 85)
                },
                ReactionSkills = new[] { "Escudo de Éter", "Dobra de Emergência" },
                SupportSkills = new[] { "Processamento Rápido" },
                MovementSkills = new[] { "Teleporte Quântico", "Levitação" }
            });

            // 11. Terraformador — Arcano III: A Imperatriz (6 habilidades: Lv. 1, 5, 15, 30, 55, 85)
            AddClass(new ArcanaClassDefinition
            {
                Id = "terraformador", Name = "Terraformador", BaseJobName = "Geomancer", ArcanaNumber = 3, ArcanaTitle = "A Imperatriz",
                MappedCoreJob = JobType.Engineer,
                CosmicOrigin = "Caminhantes sintonizados com a vitalidade selvagem do planeta mutado que despertam a fúria de cada bioma.",
                Prerequisites = new List<ArcanaPrereq> { Req("cibermonge", 4) },
                AllowedEquipment = new[] { "Espada Energética", "Machado Hidráulico", "Escudo Defletor", "Capuz", "Traje", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Raízes bioluminescentes, pedras flutuantes com musgo, lava real, cristais e água luminosa.",
                CommandSetName = "Ressonância Ambiental",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("ter_tectonic",     "Fratura Tectônica",       "Erupção de basalto cristalino em cruz (alcance 5) + chance de Immobilize.", "Pilares de pedra e energia âmbar rompem o solo.", 6, 5, ElementType.Earth, StatusEffectType.Immobilize, 1),
                    Sk("ter_tidal",        "Maremoto Local",          "Onda oceânica bioluminescente em área que aplica Slow e encharca alvos.", "Onda turquesa cristalina varre os inimigos.", 6, 5, ElementType.Water, StatusEffectType.Slow, 5),
                    Sk("ter_spore_mist",   "Névoa de Esporos",        "Esporos bioluminescentes em cruz aplicando Poison ou Sleep.", "Nuvem esmeralda-violeta de esporos flutuantes.", 10, 5, ElementType.Dark, StatusEffectType.Poison, 15),
                    Sk("ter_solar_wind",           "Vento Solar",            "Rajada térmica em linha causando dano de Fogo + Queimadura + empurrão.", "Labareda solar dourada empurra inimigos.", 14, 5, ElementType.Fire, StatusEffectType.Burn, 30),
                    Sk("ter_magma_vent",           "Chaminé Magmática",      "Rompe bolsão vulcânico sob o alvo disparando gêiser de magma em área com dano de Fogo severo e Queimadura.", "Coluna incandescente de basalto fundido rasga o terreno.", 18, 5, ElementType.Fire, StatusEffectType.Burn, 42),
                    Sk("ter_cryo_bloom",           "Cristalização Glacial",  "Explosão de flores de gelo em diamante congelando alvos (Stop).", "Cristais glaciais florescem travando o terreno.", 20, 5, ElementType.Ice, StatusEffectType.Stop, 55),
                    Sk("ter_zero_g_crystal_bloom", "Florescência Zero-G",    "[CAST 1.40s] Ergue monólitos de cristal em gravidade zero ao redor curando aliados no santuário enquanto empala inimigos erguidos no ar com dano glacial.", "Monólitos cristalinos esmeralda-ciano levitam em órbita curando e empalando.", 30, 5, ElementType.Ice, StatusEffectType.Immobilize, 70),
                    Sk("ter_planet_pulse",         "Ressonância Planetária", "Ultimate do Terraformador: desperta o núcleo do planeta causando dano multi-elemental colossal.", "Anel sísmico prismático de raízes, lava e cristal explode a arena.", 36, 6, ElementType.Earth, StatusEffectType.Stun, 85)
                },
                ReactionSkills = new[] { "Fúria do Bioma" },
                SupportSkills = new[] { "Sobrecarga de Ataque" },
                MovementSkills = new[] { "Tração Total", "Isolamento Térmico" }
            });

            // 12. Lançador Orbital — Arcano VII: O Carro (6 habilidades: Lv. 1, 5, 15, 30, 55, 85)
            AddClass(new ArcanaClassDefinition
            {
                Id = "lancador_orbital", Name = "Lançador Orbital", BaseJobName = "Dragoon", ArcanaNumber = 7, ArcanaTitle = "O Carro",
                MappedCoreJob = JobType.StarPaladin,
                CosmicOrigin = "Ex-pilotos de queda orbital com lanças propulsoras que descem sobre o inimigo como cometas.",
                Prerequisites = new List<ArcanaPrereq> { Req("saqueador", 4) },
                AllowedEquipment = new[] { "Lança Propulsora", "Escudo Defletor", "Capacete Pesado", "Exo-Armadura", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Armadura escamada aeroespacial, chamas azuis de turbina, Mach cone e crateras de impacto.",
                CommandSetName = "Salto Orbital",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("lan_thrust",       "Estocada Perfurante",   "Estocada linear de 2 tiles com bônus de penetração de armadura.", "Feixe azul-prata perfura dois alvos em linha.", 5, 2, ElementType.Physical, StatusEffectType.None, 1),
                    Sk("lan_low_jump",     "Salto Tático",          "Salto rápido de alcance 4 ignorando obstáculos e elevação.", "Turbinas azuis impulsionam queda certeira.", 6, 4, ElementType.Physical, StatusEffectType.None, 5),
                    Sk("lan_sky_pierce",   "Lança Antiaérea",       "Golpe ascendente letal (+50% dano em inimigos voadores ou sob Float).", "Lança ciano dispara verticalmente rasgando o ar.", 12, 4, ElementType.Lightning, StatusEffectType.None, 15),
                    Sk("lan_mach_sweep",          "Varredura Supersônica", "Giro em 360° quebrando a barreira do som com arremesso radial.", "Cone sônico branco varre todos os inimigos ao redor.", 16, 2, ElementType.Physical, StatusEffectType.None, 30),
                    Sk("lan_sonic_dive",          "Mergulho Sônico",       "Avanço aéreo quebrando o som em cone frontal com anéis de choque físico e empurrão tático.", "Anéis sônicos azuis rompem o ar em mergulho supersônico.", 18, 5, ElementType.Physical, StatusEffectType.Slow, 42),
                    Sk("lan_orbital_drop",        "Salto Orbital",         "Sai do mapa imune e cai de grande altitude causando 1,8× dano (alcance 8).", "Turbinas azul-brancas despencam com cone Mach gigante.", 24, 8, ElementType.Physical, StatusEffectType.Stun, 55),
                    Sk("lan_hypervelocity_lance", "Lança Hipercinética",   "Carrega propulsores ao limite e dispara investida fantasma em linha reta atravessando alvos com dano perfurante massivo.", "Pós-imagens supersônicas rasgam a linha inimiga em feixe ciano.", 28, 7, ElementType.Physical, StatusEffectType.Disable, 70),
                    Sk("lan_meteor_lance",        "Lança do Cometa",       "Ultimate Orbital: mergulho atmosférico em chamas celestes abrindo cratera em diamante.", "Cometa ciano-dourado explode em impacto orbital devastador.", 38, 8, ElementType.Cosmic, StatusEffectType.Burn, 85)
                },
                ReactionSkills = new[] { "Reator de Emergência" },
                SupportSkills = new[] { "Equipar Lanças Propulsoras" },
                MovementSkills = new[] { "Jato Antigravidade (Ignore Elevation)" }
            });

            // 13. Emissário — Arcano V: O Hierofante (6 habilidades: Lv. 1, 5, 15, 30, 55, 85)
            AddClass(new ArcanaClassDefinition
            {
                Id = "emissario", Name = "Emissário", BaseJobName = "Orator", ArcanaNumber = 5, ArcanaTitle = "O Hierofante",
                MappedCoreJob = JobType.Engineer,
                CosmicOrigin = "Diplomatas místicos que usam vibração vocal rúnica e rifles de pulso para despertar ou quebrar consciências.",
                Prerequisites = new List<ArcanaPrereq> { Req("psionico", 3) },
                AllowedEquipment = new[] { "Vibro-Faca", "Rifle de Pulso", "Capuz", "Traje", "Acessório" },
                VisualStyle3D = "Casacos diplomáticos com colares acústicos de latão/cristal e anéis de vibração sonora.",
                CommandSetName = "Frequência Neural",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("emi_inspire",      "Frequência de Coragem",   "Eleva Determinação (Bravery +20) e ATK de aliados em área.", "Anéis sonoros dourados ressoam elevando a moral.", 6, 4, ElementType.Light, StatusEffectType.None, 1),
                    Sk("emi_intimidate",   "Pulso de Pavor",          "Reduz Determinação (-25) e defesa física dos inimigos em cruz.", "Onda acústica carmesim abala a postura inimiga.", 8, 4, ElementType.Dark, StatusEffectType.None, 5),
                    Sk("emi_attune",       "Super-Sintonia",          "Eleva Sintonia (Faith 100) maximizando dano e cura mágica do alvo.", "Diapasão cristalino acende olhos azul-celeste no aliado.", 12, 4, ElementType.Cosmic, StatusEffectType.Faith, 15),
                    Sk("emi_alpha_sleep",     "Onda Alfa — Hibernação", "Frequência hipnótica que coloca inimigos em cruz em Sleep.", "Espiral sonora azul-violeta induz hibernação imediata.", 16, 4, ElementType.Cosmic, StatusEffectType.Sleep, 30),
                    Sk("emi_harmonic_decree", "Decreto Harmônico",      "Dispara anéis vocais de alta ressonância em área causando dano cósmico e aplicando Presságio (-25% defesas).", "Anéis acústicos dourado-índigo expandem marcando todos na área.", 18, 5, ElementType.Cosmic, StatusEffectType.Pressagio, 42),
                    Sk("emi_provoke_fury",    "Provocação Neural",      "Aplica Berserk quebrando a defesa estratégica de magos e curandeiros.", "Pulso sonoro vermelho escaldante incendeia a mente do alvo.", 20, 4, ElementType.Dark, StatusEffectType.Berserk, 55),
                    Sk("emi_sovereign_aegis", "Égide Diplomática",      "Projeta cúpula hexagonal acústica ao redor concedendo Campo Físico e Campo Arcano aos aliados e anulando silêncio próximo.", "Muralha acústica dourada-ciano harmoniza e blinda aliados.", 26, 4, ElementType.Light, StatusEffectType.Protect, 70),
                    Sk("emi_verdict_doom",    "Sentença da Frequência", "Ultimate do Emissário: decreto vocal em área com dano sonoro massivo + Sentença (Doom).", "Sino cósmico dourado-negro imprime contagem letal nos inimigos.", 34, 5, ElementType.Dark, StatusEffectType.Doom, 85)
                },
                ReactionSkills = new[] { "Cancelamento de Ruído" },
                SupportSkills = new[] { "Equipar Rifles", "Tradutor Xeno", "Controle de Feras" },
                MovementSkills = Array.Empty<string>()
            });

            // 14. Invocador Cósmico — Arcano XIX: O Sol (8 habilidades: Lv. 1, 5, 15, 25, 40, 58, 76, 92 — 1 por Invocação!)
            AddClass(new ArcanaClassDefinition
            {
                Id = "invocador_cosmico", Name = "Invocador Cósmico", BaseJobName = "Summoner", ArcanaNumber = 19, ArcanaTitle = "O Sol",
                MappedCoreJob = JobType.VoidChronomancer,
                CosmicOrigin = "Abridores de portais celestes que chamam os Arquitetos Estelares das nebulosas para o plano físico.",
                Prerequisites = new List<ArcanaPrereq> { Req("cronomante_estelar", 3) },
                AllowedEquipment = new[] { "Condutor de Plasma", "Capuz", "Traje", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Portais rasgados no céu, entidades monumentais de constelações vivas e luz volumétrica sem fogo amigo.",
                CommandSetName = "Projeção Astral",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("inv_valkyrie_cryo",  "Invocar: Valkíria Crio",            "Invocação glacial em área grande sem fogo amigo + Slow.", "Valkíria de gelo estelar desce em tempestade ciano.", 18, 5, ElementType.Ice, StatusEffectType.Slow, 1),
                    Sk("inv_archon_volt",    "Invocar: Arquiteto Voltaico",       "Invocação elétrica em área grande (+30% em água).", "Arconte de relâmpagos rasga o céu com raios dourados.", 22, 5, ElementType.Lightning, StatusEffectType.None, 5),
                    Sk("inv_titan_solar",    "Invocar: Titã Solar",               "Invocação flamejante em área grande + Queimadura.", "Titã incandescente golpeia a arena em fogo solar.", 26, 5, ElementType.Fire, StatusEffectType.Burn, 15),
                    Sk("inv_aegis_prism",    "Invocar: Égide Prismática",         "Invocação defensiva: aplica Protect + Shell + Reflect em todo o grupo.", "Guardião cristalino projeta cúpula prismática global.", 28, 5, ElementType.Light, StatusEffectType.Reflect, 25),
                    Sk("inv_colossus_earth", "Invocar: Colosso Tectônico",        "Invocação terrestre massiva quebrando defesas e aplicando Stun.", "Colosso de obsidiana e cristal racha o campo de batalha.", 34, 5, ElementType.Earth, StatusEffectType.Stun, 40),
                    Sk("inv_leviathan",      "Invocar: Leviatã Abissal",          "Invocação oceânica colossal inundando a arena com dano massivo.", "Serpente estelar aquática varre inimigos em maremoto.", 42, 5, ElementType.Water, StatusEffectType.Slow, 58),
                    Sk("inv_phoenix",        "Invocar: Fênix Estelar",            "Revive todos os aliados caídos em área e causa dano massivo de Fogo/Luz.", "Fênix solar dourada renasce cobrindo o mapa de chamas puras.", 54, 5, ElementType.Fire, StatusEffectType.Reraise, 76),
                    Sk("inv_bahamut",        "Invocar: Dragão de Nébulas — Bahamut","Ultimate Suprema: Mega-Flare cósmico sem fogo amigo devastando a arena inteira.", "Dragão de galáxia desce de portal eclipse disparando feixe estelar.", 70, 6, ElementType.Cosmic, StatusEffectType.None, 92)
                },
                ReactionSkills = new[] { "Recarga Crítica" },
                SupportSkills = new[] { "Eficiência Energética (Halve MP)" },
                MovementSkills = Array.Empty<string>()
            });

            // 15. Ronin de Cristal — Arcano XI: A Justiça (6 habilidades: Lv. 1, 5, 15, 30, 55, 85)
            AddClass(new ArcanaClassDefinition
            {
                Id = "ronin_cristal", Name = "Ronin de Cristal", BaseJobName = "Samurai", ArcanaNumber = 11, ArcanaTitle = "A Justiça",
                MappedCoreJob = JobType.StarPaladin,
                CosmicOrigin = "Forjadores de katanas de quartzo vitrificado que guardam memórias de guerreiros antigos.",
                Prerequisites = new List<ArcanaPrereq> { Req("vanguarda", 4), Req("cibermonge", 5), Req("lancador_orbital", 2) },
                AllowedEquipment = new[] { "Katana de Cristal", "Capacete Pesado", "Exo-Armadura", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Armadura samurai futurista com placas de quartzo, cortes cristalinos e pétalas minerais.",
                CommandSetName = "Descarga de Lâmina (Iaido)",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("ron_ashura",   "Corte Ashura",            "Arco mágico instantâneo ao redor do Ronin com lâmina de quartzo.", "Arco luminoso ciano-prata com pétalas cristalinas.", 8, 2, ElementType.Cosmic, StatusEffectType.None, 1),
                    Sk("ron_murasame", "Lâmina Murasame",         "Chuva turquesa curativa restaurando HP dos aliados ao redor.", "Gotejamento cristalino turquesa regenera aliados.", 12, 2, ElementType.Light, StatusEffectType.None, 5),
                    Sk("ron_kiyomori", "Postura Kiyomori",        "Invoca pétalas de escudo aplicando Protect + Shell ao redor.", "Anel de quartzo branco-ouro blinda a equipe.", 16, 2, ElementType.Light, StatusEffectType.Protect, 15),
                    Sk("ron_kiku",            "Fenda Kiku-Ichimonji", "Corte mágico perfurante em linha reta de até 8 tiles.", "Lâmina de luz dourada corre rasgando o piso.", 20, 8, ElementType.Cosmic, StatusEffectType.None, 30),
                    Sk("ron_cryo_iaido",      "Iaido Glacial",        "Desembainha lâmina de quartzo congelante em leque frontal causando dano de Gelo e estilhaçando postura com Slow.", "Arco glacial cristalino estilhaça em pétalas de gelo.", 20, 3, ElementType.Ice, StatusEffectType.Slow, 42),
                    Sk("ron_muramasa",        "Sussurro de Muramasa", "Onda rubi amaldiçoada em área com dano alto + Confuse/Doom.", "Pétalas carmesim giram cortando mente e armadura.", 26, 2, ElementType.Dark, StatusEffectType.Confuse, 55),
                    Sk("ron_phantom_zanshin", "Zanshin Espectral",    "Concentra postura e executa 3 cortes fantasma sucessivos atravessando o inimigo com pós-imagens cristalinas de alto crítico.", "Três silhuetas de quartzo cortam o alvo em flash prateado.", 28, 4, ElementType.Cosmic, StatusEffectType.None, 70),
                    Sk("ron_masamune",        "Ascensão Masamune",    "Ultimate do Ronin: concede Haste + Regen em área e libera corte cristalino supremo.", "Explosão branco-dourada de mil cortes de cristal.", 36, 3, ElementType.Light, StatusEffectType.Haste, 85)
                },
                ReactionSkills = new[] { "Desvio Relâmpago (Shirahadori)", "Contragolpe Brutal" },
                SupportSkills = new[] { "Equipar Katanas", "Empunhadura Dupla" },
                MovementSkills = new[] { "Passo Hidrofóbico" }
            });

            // 16. Espectro de Fase — Arcano XVIII: A Lua (6 habilidades: Lv. 1, 5, 15, 30, 55, 85)
            AddClass(new ArcanaClassDefinition
            {
                Id = "espectro_fase", Name = "Espectro de Fase", BaseJobName = "Ninja", ArcanaNumber = 18, ArcanaTitle = "A Lua",
                MappedCoreJob = JobType.StarRanger,
                CosmicOrigin = "Assassinos que dobram a luz em fibra estelar escura, deslizando entre sombras com duas lâminas.",
                Prerequisites = new List<ArcanaPrereq> { Req("atirador_fotons", 4), Req("saqueador", 5), Req("terraformador", 2) },
                AllowedEquipment = new[] { "Vibro-Faca", "Lâmina de Fase", "Mangual Gravitacional", "Capuz", "Traje", "Acessório" },
                VisualStyle3D = "Silhueta azul-noturno e prata lunar, fumaça de sombra e rastros duplos néon ciano/violeta.",
                CommandSetName = "Arremesso Tático (Throw)",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("esp_shuriken",      "Disco de Fase",                "Arremesso ultrarrápido de disco de plasma escalado por Velocidade.", "Disco giratório néon ciano corta o ar em alta velocidade.", 5, 5, ElementType.Physical, StatusEffectType.None, 1),
                    Sk("esp_venom_blade",   "Lâmina Neurotóxica",           "Corte duplo rápido que aplica Radiação (Poison) e Blind.", "Lâminas violeta-verde deixam rastro tóxico.", 8, 1, ElementType.Dark, StatusEffectType.Poison, 5),
                    Sk("esp_grenade",       "Granada de Fótons",            "Explosivo tático em cruz (alcance 5) causando dano e cegueira óptica.", "Esfera fotônica explode em clarão branco-violeta.", 12, 5, ElementType.Light, StatusEffectType.Blind, 15),
                    Sk("esp_utsusemi",          "Clone de Fase — Utsusemi",      "Cria 3 sombras ilusórias anulando os próximos ataques físicos diretos.", "Três cópias holográficas azuis circundam o Espectro.", 16, 1, ElementType.Dark, StatusEffectType.Invisible, 30),
                    Sk("esp_phase_decoy_slash", "Corte da Pós-Imagem",           "Avança em fase deixando clone que executa corte duplo sincronizado pelas costas com dano físico crítico.", "Clone de fase néon ciano desfere corte espelhado no flanco.", 18, 4, ElementType.Physical, StatusEffectType.None, 42),
                    Sk("esp_shadow_step",       "Salto de Sombra",               "Teleporta instantaneamente para as costas do alvo com ataque crítico garantido.", "Dobra de sombra lunar surge atrás do inimigo.", 22, 6, ElementType.Dark, StatusEffectType.None, 55),
                    Sk("esp_wormhole_ambush",   "Emboscada de Buraco de Minhoca","[CAST 1.10s] Abre portais gêmeos (A no herói, B atrás do alvo mais distante) projetando onda de lâminas pelas costas com acerto crítico garantido.", "Dois portais de dobra conectam o golpe surgindo pelas costas do inimigo.", 28, 7, ElementType.Dark, StatusEffectType.Blind, 70),
                    Sk("esp_phase_barrage",     "Tempestade de Lâminas Quânticas","Ultimate do Espectro: chuva de discos e lâminas dimensionais em área com altíssimo crítico.", "Vórtice prateado e néon ciano retalha todos na área.", 36, 5, ElementType.Cosmic, StatusEffectType.None, 85)
                },
                ReactionSkills = new[] { "Esquiva Quântica (Reflexes)", "Camuflagem Óptica (Vanish)" },
                SupportSkills = new[] { "Combate Duplo (Inata)" },
                MovementSkills = Array.Empty<string>(), BaseMove = 4, BaseJump = 4
            });

            // 17. Oráculo Quântico — Arcano XIV: A Temperança (7 habilidades: Lv. 1, 5, 15, 25, 45, 68, 90)
            AddClass(new ArcanaClassDefinition
            {
                Id = "oraculo_quantico", Name = "Oráculo Quântico", BaseJobName = "Quantum Time Oracle", ArcanaNumber = 14, ArcanaTitle = "A Temperança",
                MappedCoreJob = JobType.VoidChronomancer,
                CosmicOrigin = "Senhores exclusivos do tempo que atacam desacelerando inimigos (Slow até Stop por vários turnos) e gravam o Rollback Quântico para rebobinar aliados à vida, mana e skills sem apagar o dano causado!",
                Prerequisites = new List<ArcanaPrereq> { Req("luminar", 5), Req("arcanista_plasma", 5), Req("cronomante_estelar", 4), Req("psionico", 4) },
                AllowedEquipment = new[] { "Condutor de Plasma", "Grimório", "Capuz", "Traje", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Relógios astrais dourados/ciano, ampulhetas flutuantes, anéis anti-horários de Rollback e estilhaços de vidro temporal.",
                CommandSetName = "Domínio Temporal",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("ora_chrono_dart",       "Lança do Segundo Partido", "Dano Cósmico que aplica Slow; se o alvo já tiver Slow, congela em Stop por múltiplos turnos!", "Lança de cristal temporal dourado-ciano travando ponteiro sobre o inimigo.", 10, 5, ElementType.Cosmic, StatusEffectType.Slow, 1),
                    Sk("ora_echo_cast",         "Pulso do Futuro Próximo",  "Ataque temporal que pulsa duas vezes no relógio (impacto imediato + 50% de pulso temporal).", "Projétil duplo defasado criando dois impactos gêmeos em cascata.", 16, 5, ElementType.Cosmic, StatusEffectType.None, 5),
                    Sk("ora_time_dilation",     "Erosão de Segundos",       "Dano Cósmico em cruz + drena -40 CT + aplica Slow (ou Stop se já estiver sob Slow).", "Bolha translúcida em cruz com anéis desacelerando em espiral.", 18, 5, ElementType.Cosmic, StatusEffectType.Slow, 15),
                    Sk("ora_stasis_prison",     "Prisão de Estase Absoluta","Sela o inimigo fora do relógio em Stop absoluto por 3 turnos (20s) + dano temporal.", "Jaula hexagonal de vidro temporal congelando o alvo no ar.", 22, 4, ElementType.Cosmic, StatusEffectType.Stop, 25),
                    Sk("ora_accelerate_pulse",     "Salto de Relógio",        "Adianta um aliado no relógio (+65% CT), aplica Haste e zera os cooldowns das suas skills!", "Engrenagens e anéis solares subindo em velocidade ao redor do aliado.", 14, 5, ElementType.Cosmic, StatusEffectType.Haste, 45),
                    Sk("ora_chrono_rewind_strike", "Golpe do Eco Rebobinado", "[CAST 1.55s] Cria zona de dilatação 0,18× marcando alvos por 2,2s e colapsando todo o dano acumulado em detonação temporal simultânea em área.", "Relógio espectral rebobina pós-imagens detonando todo o dano gravado de uma só vez.", 28, 5, ElementType.Cosmic, StatusEffectType.Slow, 56),
                    Sk("ora_rollback",             "Rollback Quântico",       "Grava Foto Temporal (HP, MP, Posição, Cooldowns). Se o aliado morrer durante o buff, volta no tempo inteiro — mantendo TODO o dano causado aos inimigos!", "Dupla hélice anti-horária dourado-turquesa e anéis de relógio girando para trás.", 26, 5, ElementType.Cosmic, StatusEffectType.None, 68),
                    Sk("ora_temporal_collapse",    "Colapso da Ampulheta",    "Ultimate em área: dano Cósmico massivo, DOBRA o dano (2.0x) em alvos sob Slow/Stop e estende Stop por +2 turnos!", "Ampulheta colossal flutuante implodindo em nova dourado-violeta sobre a arena.", 34, 5, ElementType.Cosmic, StatusEffectType.None, 90)
                },
                ReactionSkills = new[] { "Vínculo de Dano", "Rebobinar Reflexo" },
                SupportSkills = new[] { "Processamento de Dados (+EXP)" },
                MovementSkills = new[] { "Mineração de EXP", "Mineração de JP" }, BaseMove = 3
            });

            // 18. Sintetizador — Arcano VI: Os Enamorados (6 habilidades: Lv. 1, 5, 15, 30, 55, 85)
            AddClass(new ArcanaClassDefinition
            {
                Id = "sintetizador", Name = "Sintetizador", BaseJobName = "Bard", ArcanaNumber = 6, ArcanaTitle = "Os Enamorados",
                MappedCoreJob = JobType.BioMage,
                CosmicOrigin = "Músicos de harpas laser que mantêm a humanidade unida elevando todos os aliados pelo mapa inteiro.",
                Prerequisites = new List<ArcanaPrereq> { Req("invocador_cosmico", 5), Req("emissario", 5) },
                AllowedEquipment = new[] { "Sintetizador/Harpa Laser", "Capuz", "Traje", "Acessório" },
                VisualStyle3D = "Cordas de luz ouro/âmbar/turquesa, partituras luminosas e ondas acústicas harmônicas.",
                CommandSetName = "Frequência Harmônica",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("sin_vital_pulse",     "Pulso Vital Harmônico", "Canção global restaurando HP contínuo de todos os aliados no mapa.", "Fitas de luz esmeralda-ouro sobem da harpa laser.", 6, 99, ElementType.Light, StatusEffectType.Regen, 1),
                    Sk("sin_ether_wave",      "Onda de Éter",          "Melodia global restaurando MP de toda a equipe.", "Ondas acústicas safira-ciano irrigam todos os aliados.", 8, 99, ElementType.Cosmic, StatusEffectType.None, 5),
                    Sk("sin_tempo_rhythm",    "Ritmo Relativístico",   "Acelera a cadência do grupo concedendo Haste e +15% Attack Speed.", "Partituras douradas aceleram o ritmo de batalha.", 14, 99, ElementType.Light, StatusEffectType.Haste, 15),
                    Sk("sin_resonance_atk",   "Ressonância de Poder", "Amplifica ATK e MAG de todos os aliados em +25% por 3 turnos.", "Acorde solar-carmesim energiza armas e cajados do grupo.", 18, 99, ElementType.Light, StatusEffectType.None, 30),
                    Sk("sin_sonic_crescendo", "Crescendo Sônico",     "Acorde amplificado de harpa laser em área causando dano sonoro harmônico e aplicando Blind em inimigos próximos.", "Anéis sônicos turquesa-ouro amplificam o acorde sobre a arena.", 20, 6, ElementType.Cosmic, StatusEffectType.Blind, 42),
                    Sk("sin_barrier_chord",   "Acorde de Escudo",     "Projeta cúpula harmônica concedendo Protect + Shell no mapa inteiro.", "Três anéis melódicos dourados blindam toda a party.", 22, 99, ElementType.Light, StatusEffectType.Protect, 55),
                    Sk("sin_celestial_choir", "Coro Celestial",       "Canaliza sinfonia alada global restaurando HP de todos os aliados e concedendo Regen + Faith pelo mapa inteiro.", "Asas luminosas celestes abrem sobre toda a equipe em harmonia.", 30, 99, ElementType.Light, StatusEffectType.Regen, 70),
                    Sk("sin_cosmic_symphony", "Sinfonia Cósmica",     "Ultimate do Sintetizador: cura global, aplica Haste + Faith + Regen e +300 TP a toda a equipe.", "Orquestra de luz estelar ilumina o céu inteiro da arena.", 40, 99, ElementType.Light, StatusEffectType.Faith, 85)
                },
                ReactionSkills = new[] { "Pico Arcano (+1 MA)" },
                SupportSkills = Array.Empty<string>(),
                MovementSkills = new[] { "Propulsor +3", "Voo Estelar (Fly)" }
            });

            // 19. Tecelã de Néon — Arcano XVII: A Estrela (6 habilidades: Lv. 1, 5, 15, 30, 55, 85)
            AddClass(new ArcanaClassDefinition
            {
                Id = "tecela_neon", Name = "Tecelã de Néon", BaseJobName = "Dancer", ArcanaNumber = 17, ArcanaTitle = "A Estrela",
                MappedCoreJob = JobType.StarRanger,
                CosmicOrigin = "Dançarinas de véus de fibra óptica que executam coreografias contínuas drenando todo o exército inimigo.",
                Prerequisites = new List<ArcanaPrereq> { Req("terraformador", 5), Req("lancador_orbital", 5) },
                AllowedEquipment = new[] { "Vibro-Faca", "Véu de Fibra Óptica", "Módulo Orbital", "Diadema Estelar", "Capuz", "Traje", "Acessório" },
                VisualStyle3D = "Tecidos fluidos com física real brilhando em magenta, ciano e índigo estelar.",
                CommandSetName = "Dissonância Cinética",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("tec_siphon_dance",  "Dança do Sifão",           "Coreografia global causando dano sombrio em todos os inimigos e drenando HP.", "Véus magenta-ciano serpenteiam drenando energia inimiga.", 6, 99, ElementType.Dark, StatusEffectType.None, 1),
                    Sk("tec_slow_waltz",    "Valsa da Distorção",       "Reduz velocidade de todos os inimigos aplicando Slow pelo mapa.", "Anéis índigo de fibra óptica desaceleram os alvos.", 10, 99, ElementType.Dark, StatusEffectType.Slow, 5),
                    Sk("tec_weaken_step",   "Passo do Enfraquecimento", "Reduz ATK e DEF de todos os inimigos simultaneamente.", "Cortes de luz neon desestabilizam a guarda inimiga.", 14, 99, ElementType.Dark, StatusEffectType.None, 15),
                    Sk("tec_chaos_ribbon",    "Fitas da Interferência", "Aplica debuffs neurais aleatórios (Blind, Silence ou Confuse) em inimigos.", "Fitas prismáticas envolvem a cabeça dos adversários.", 18, 99, ElementType.Dark, StatusEffectType.Confuse, 30),
                    Sk("tec_prism_pirouette", "Pirueta Prismática",     "Coreografia em feixes refratados de néon em linha que cortam defesas inimigas aplicando Blind e dano cósmico.", "Feixes prismáticos magenta-ciano cortam o campo em espiral.", 20, 5, ElementType.Light, StatusEffectType.Blind, 42),
                    Sk("tec_cycle_reset",     "Reset de Ciclo",         "Zera a barra CT e remove buffs de inimigos em área global.", "Vórtice neon ciano-magenta rebobina os inimigos.", 26, 99, ElementType.Cosmic, StatusEffectType.Slow, 55),
                    Sk("tec_tidal_veil",      "Véu da Maré Astral",     "Ondula véus de fibra óptica em onda global varrendo todos os inimigos com dano aquático-sombrio e Slow severo.", "Maré iridescente de néon ciano-índigo atravessa toda a arena.", 30, 99, ElementType.Water, StatusEffectType.Slow, 70),
                    Sk("tec_entropy_dance",   "Dança da Entropia",      "Ultimate da Tecelã: tempestade global de neon com dano massivo + Slow/Silence/Doom.", "Leques e véus cósmicos rasgam toda a arena em espiral estelar.", 40, 99, ElementType.Dark, StatusEffectType.Doom, 85)
                },
                ReactionSkills = new[] { "Sobrecarga Física (+1 PA)" },
                SupportSkills = Array.Empty<string>(),
                MovementSkills = new[] { "Salto +3", "Voo Estelar (Fly)" }
            });

            // 20. Holográfico — Arcano XX: O Julgamento (6 habilidades: Lv. 1, 5, 15, 30, 55, 85)
            AddClass(new ArcanaClassDefinition
            {
                Id = "holografico", Name = "Holográfico", BaseJobName = "Mime", ArcanaNumber = 20, ArcanaTitle = "O Julgamento",
                MappedCoreJob = JobType.VoidChronomancer,
                CosmicOrigin = "Consciência de luz estruturada desperta nos servidores cristalinos que espelha qualquer ação aliada.",
                Prerequisites = new List<ArcanaPrereq> { Req("sucateiro", 8), Req("bio_alquimista", 8), Req("terraformador", 5), Req("lancador_orbital", 5), Req("emissario", 5), Req("invocador_cosmico", 5) },
                AllowedEquipment = Array.Empty<string>(),
                VisualStyle3D = "100% holográfico — malha Fresnel ciano-iridescente, scanlines sutis e projeções translúcidas.",
                CommandSetName = "Espelhamento (Mimic)",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("hol_mimic",             "Espelhamento Quântico", "Repete automaticamente a última ação de um aliado com custo reduzido de Éter.", "Scanlines prismáticas projetam réplica ciano da skill.", 6, 99, ElementType.Cosmic, StatusEffectType.None, 1),
                    Sk("hol_decoy",             "Isca Holográfica",      "Projeta cópia luminosa que absorve ataques e gera distração tática.", "Silhueta holográfica ciano atrai golpes inimigos.", 8, 4, ElementType.Cosmic, StatusEffectType.None, 5),
                    Sk("hol_prism_beam",        "Feixe Refratado",       "Disparo prismático que ricocheteia em até 3 alvos próximos.", "Raio arco-íris cristalino rebate entre inimigos.", 14, 5, ElementType.Light, StatusEffectType.None, 15),
                    Sk("hol_phase_swap",        "Troca de Posição",      "Troca instantaneamente de posição com aliado ou inimigo no mapa.", "Dois cilindros de scanlines trocam os corpos de lugar.", 16, 6, ElementType.Cosmic, StatusEffectType.None, 30),
                    Sk("hol_hardlight_bulwark", "Baluarte de Luz Sólida","Materializa barreira hexagonal holográfica ao redor concedendo Campo Físico e Campo Arcano aos aliados e refletindo projéteis.", "Paredes hexagonais de luz sólida ciano blindam a posição.", 18, 4, ElementType.Cosmic, StatusEffectType.Protect, 42),
                    Sk("hol_mirror_shield",     "Camada Especular",      "Envolve o grupo em espelhos de luz aplicando Reflect + evasão mágica.", "Facetas holográficas refletem projéteis e magias.", 22, 4, ElementType.Cosmic, StatusEffectType.Reflect, 55),
                    Sk("hol_prism_refraction",  "Refração Prismática",   "[CAST 1.30s] Posiciona 3 prismas flutuantes ricocheteando feixe cromático A→B→C→alvo em 3 impactos luminosos com Confuse e Blind.", "Três prismas flutuantes triangulam lasers cromáticos sobre o alvo.", 30, 6, ElementType.Light, StatusEffectType.Confuse, 70),
                    Sk("hol_singularity_clone", "Sobreposição Quântica", "Ultimate Holográfica: invoca 2 clones simultâneos repetindo todas as ações com 100% poder.", "Três projeções prismáticas disparam em uníssono absoluto.", 38, 6, ElementType.Cosmic, StatusEffectType.Haste, 85)
                },
                ReactionSkills = Array.Empty<string>(),
                SupportSkills = new[] { "Punho Amplificado (Inata)", "Mira a Laser (Inata)", "Domador de Mutantes (Inata)" },
                MovementSkills = Array.Empty<string>()
            });

            // 21. Cavaleiro do Vazio — Arcano XIII: A Morte (6 habilidades: Lv. 1, 5, 15, 30, 55, 85)
            AddClass(new ArcanaClassDefinition
            {
                Id = "cavaleiro_vazio", Name = "Cavaleiro do Vazio", BaseJobName = "Dark Knight", ArcanaNumber = 13, ArcanaTitle = "A Morte",
                MappedCoreJob = JobType.StarPaladin,
                CosmicOrigin = "Guerreiros da Matéria Escura que dominam espada e plasma destrutivo sacrificando vitalidade por poder absoluto.",
                Prerequisites = new List<ArcanaPrereq> { Req("vanguarda", 8), Req("arcanista_plasma", 8), Req("terraformador", 8), Req("lancador_orbital", 8), Req("ronin_cristal", 8), Req("espectro_fase", 8) },
                RequiredCrystallizedKills = 20,
                AllowedEquipment = new[] { "Espada Energética", "Espada-Relíquia", "Lâmina do Vazio", "Machado Hidráulico", "Escudo Defletor", "Capacete Pesado", "Exo-Armadura", "Manto de Éter", "Acessório" },
                VisualStyle3D = "Armadura de obsidiana cósmica com fendas carmesim-violeta, fumaça gravitacional e relâmpagos negros.",
                CommandSetName = "Entropia",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("cav_sang",       "Lâmina Sanguínea",     "Dano físico alto (alcance 3) drenando 100% do dano em HP.", "Fenda vermelha projeta pilares sombrios retornando em corrente rubi.", 6, 3, ElementType.Dark, StatusEffectType.None, 1),
                    Sk("cav_abis",       "Corte Abissal",        "Dano de MP (alcance 3) drenando Éter do inimigo.", "Lâmina violeta-negra arranca faíscas azuis de Éter.", 5, 3, ElementType.Dark, StatusEffectType.None, 5),
                    Sk("cav_armor_pact", "Pacto de Obsidiana",   "Sacrifica 15% HP para ganhar +40% ATK e blindagem sombria por 3 turnos.", "Veios carmesim acendem na armadura em aura gravitacional.", 8, 1, ElementType.Dark, StatusEffectType.Protect, 15),
                    Sk("cav_rupt",             "Ruptura do Vazio",          "Dano físico altíssimo (alcance 3) + chance de Estase (Stop).", "Cruz de sombras e raios vermelhos trava o inimigo.", 12, 3, ElementType.Dark, StatusEffectType.Stop, 30),
                    Sk("cav_abyssal_crescent", "Crescente do Portal Abissal","Rasga fenda espacial em corte crescente frontal drenando 30% do dano em HP e aplicando Slow gravitacional.", "Portal carmesim projeta arco crescente de matéria escura.", 16, 3, ElementType.Dark, StatusEffectType.Slow, 42),
                    Sk("cav_onda",             "Onda de Matéria Escura",    "Consome 20% HP próprio para dano massivo em linha/área.", "Fenda de vazio rasga o solo com chamas negras.", 16, 4, ElementType.Dark, StatusEffectType.None, 55),
                    Sk("cav_singularity_fold", "Dobra de Singularidade",    "[CAST 1.85s] Abre vórtice de lente gravitacional em área dobrando projéteis, puxando inimigos ao núcleo e explodindo em onda cinética abissal.", "Horizonte de eventos carmesim curva a luz, puxa inimigos e detona em implosão.", 26, 5, ElementType.Dark, StatusEffectType.Immobilize, 70),
                    Sk("cav_colap",            "Colapso Gravitacional",     "Ultimate do Vazio: consome 30% HP para dano colossal ao redor + Sentença (Doom).", "Esfera de matéria escura engole a luz da arena.", 28, 3, ElementType.Dark, StatusEffectType.Doom, 85)
                },
                ReactionSkills = Array.Empty<string>(),
                SupportSkills = new[] { "Instabilidade (Vehemence: +50% dano causado/recebido)" },
                MovementSkills = new[] { "Propulsor +3" }
            });

            // 22. Núcleo Primordial — Arcano XXI: O Mundo (6 habilidades: Lv. 1, 5, 15, 30, 55, 85)
            AddClass(new ArcanaClassDefinition
            {
                Id = "nucleo_primordial", Name = "Núcleo Primordial", BaseJobName = "Onion Knight", ArcanaNumber = 21, ArcanaTitle = "O Mundo",
                MappedCoreJob = JobType.StarPaladin,
                CosmicOrigin = "A plenitude absoluta de quem percorreu todos os caminhos cósmicos, podendo empunhar qualquer relíquia.",
                Prerequisites = new List<ArcanaPrereq> { Req("sucateiro", 6), Req("bio_alquimista", 6) },
                AllowedEquipment = new[] { "TODOS os equipamentos e relíquias do jogo (Conjunto Primordial)" },
                VisualStyle3D = "Armadura branco-perolada e ouro astral com núcleo aurora refletindo todo o espectro cósmico.",
                CommandSetName = "Plenitude Cósmica",
                ActiveSkills = new List<ArcanaSkillEntry>
                {
                    Sk("nuc_omni_strike",   "Golpe da Origem",             "Ataque híbrido físico+mágico escalado pelo maior atributo do portador.", "Corte branco-pérola com prisma aurora.", 6, 2, ElementType.Cosmic, StatusEffectType.None, 1),
                    Sk("nuc_stellar_pulse", "Pulso Primordial",            "Onda estelar em cruz que causa dano cósmico e cura aliados próximos.", "Anel branco-dourado irradia harmonia na arena.", 12, 4, ElementType.Light, StatusEffectType.None, 5),
                    Sk("nuc_zero_armor",    "Manto do Ponto Zero",         "Ativa Protect + Shell + imunidade a debuffs por 3 turnos.", "Escudo aurora multifacetado envolve o Núcleo Primordial.", 16, 1, ElementType.Cosmic, StatusEffectType.Protect, 15),
                    Sk("nuc_equinox",             "Equinócio Perfeito",          "Equilibra HP/MP do grupo e dispara dano simultâneo de Luz e Sombra.", "Duas metades celeste e abissal giram em equilíbrio perfeito.", 22, 4, ElementType.Cosmic, StatusEffectType.None, 30),
                    Sk("nuc_celestial_ascension", "Ascensão Celestial",          "Abre asas de aurora cósmica ao redor restaurando HP dos aliados, purificando debuffs e concedendo Super-Sintonia e Aceleração.", "Asas branco-douradas erguem-se em aura de aurora primordial.", 24, 5, ElementType.Light, StatusEffectType.Faith, 42),
                    Sk("nuc_star_forge",          "Forja Estelar",               "Sobrecarga divina: +35% todos os atributos e +25% dano de Skillchain por 4 turnos.", "Sete cristais orbitam o herói em coroa transcendental.", 30, 2, ElementType.Cosmic, StatusEffectType.Haste, 55),
                    Sk("nuc_antimatter_orbit",    "Órbita de Antimatéria",       "Condensação estelar em área que colapsa micro-estrelas híbridas causando dano cósmico massivo e Presságio.", "Micro-estrelas de aurora orbitam e colapsam sobre os inimigos.", 38, 6, ElementType.Cosmic, StatusEffectType.Pressagio, 70),
                    Sk("nuc_big_bang",            "Plenitude Cósmica — Genesis", "Ultimate Suprema do Jogo: explosão de criação estelar em toda a arena ignorando 50% das defesas.", "Mini-universo nasce e se expande em aurora branco-dourada.", 55, 6, ElementType.Cosmic, StatusEffectType.Stun, 85)
                },
                ReactionSkills = Array.Empty<string>(),
                SupportSkills = Array.Empty<string>(),
                MovementSkills = Array.Empty<string>()
            });
        }

        private static void AddLegendary(LegendaryArchetypeDefinition l)
        {
            _legendaries[l.Id] = l;
            _legendaryList.Add(l);
        }

        private static void Register9LegendaryArchetypes()
        {
            // L1. Paladina Solar — Angelica Solis (5 habilidades: Lv. 1, 12, 30, 58, 88)
            AddLegendary(new LegendaryArchetypeDefinition
            {
                Id = "paladina_solar", Name = "Paladina Solar", BaseReference = "Agrias — Holy Knight",
                CosmicOrigin = "Última guardiã da Ordem da Aurora empunhando um fragmento estável de estrela branca.",
                VisualStyle3D = "Armadura branca e azul-real, capa esvoaçante, espada solar e trovões celestiais.",
                AllowedEquipment = new[] { "Espadas Energéticas", "Espadas-Relíquia", "Escudo Defletor", "Capacete Pesado", "Exo-Armadura", "Manto de Éter", "Acessório" },
                UniqueCommandSetName = "Lâmina Solar",
                UniqueSkills = new List<ArcanaSkillEntry>
                {
                    Sk("leg_pal_stasis", "Julgamento de Estase",  "Dano físico massivo em cruz (alcance 2) + Estase (Stop).", "Cinco pilares de gelo solar dourado caem do céu.", 8, 2, ElementType.Light, StatusEffectType.Stop, 1),
                    Sk("leg_pal_split",  "Fenda Sísmica",         "Dano físico alto (alcance 3) + Sentença (Doom).", "Rachadura luminosa azul-ouro explode sob o inimigo.", 12, 3, ElementType.Light, StatusEffectType.Doom, 12),
                    Sk("leg_pal_crush",            "Corte Aniquilador",     "Dano físico alto (alcance 3) + chance de Morte Instantânea.", "Feixe solar corta em 'X' com anel incandescente.", 16, 3, ElementType.Light, StatusEffectType.None, 30),
                    Sk("leg_pal_solar_bastion",    "Bastião da Aurora",     "Ergue barreira hexagonal de luz sagrada ao redor concedendo Campo Físico e Campo Arcano aos aliados e restaurando HP próximo.", "Escudo hexagonal solar branco-azul envolve toda a vanguarda.", 18, 3, ElementType.Light, StatusEffectType.Protect, 44),
                    Sk("leg_pal_light",            "Estocada do Relâmpago", "Dano altíssimo em cruz (alcance 3) + Silenciador.", "Espada colossal de relâmpago dourado desce do céu.", 22, 3, ElementType.Lightning, StatusEffectType.Silence, 58),
                    Sk("leg_pal_seraph_ascension", "Ascensão Seráfica",     "Desdobra asas de estrela branca em área causando dano sagrado massivo, cura aliada e aplicando Backup Vital.", "Asas seráficas solares descem iluminando o campo inteiro.", 28, 4, ElementType.Light, StatusEffectType.Reraise, 72),
                    Sk("leg_pal_nova",             "Supernova Sagrada",     "Ultimate Lendária: dano colossal em linha de 5 tiles + Curto-Circuito + cura aliados.", "Cinco explosões sequenciais de fogo solar e asas angelicais.", 34, 5, ElementType.Light, StatusEffectType.Confuse, 88)
                }
            });

            // L2. Grão-Arquiteto da Lâmina — Valerius Korr (4 habilidades: Lv. 1, 15, 45, 85)
            AddLegendary(new LegendaryArchetypeDefinition
            {
                Id = "grao_arquiteto_lamina", Name = "Grão-Arquiteto da Lâmina", BaseReference = "Orlandeau — Sword Saint",
                CosmicOrigin = "Comandante lendário 'Trovão Estelar' que dominou Lâmina Solar, Entropia e Corte Desmontador.",
                VisualStyle3D = "Manto aço e ouro envelhecido com relâmpagos brancos e sombras controladas.",
                AllowedEquipment = new[] { "Espadas Energéticas", "Espadas-Relíquia", "Katanas de Cristal", "Escudo", "Capacete Pesado", "Exo-Armadura", "Manto de Éter", "Acessório" },
                UniqueCommandSetName = "Arte Suprema da Lâmina",
                UniqueSkills = new List<ArcanaSkillEntry>
                {
                    Sk("leg_orl_solar_cleave",  "Corte Solar Supremo",   "Corte relâmpago solar em cruz (alcance 3) com velocidade superior.", "Relâmpago prateado-ouro cai em corte vertical.", 8, 3, ElementType.Lightning, StatusEffectType.None, 1),
                    Sk("leg_orl_void_siphon",   "Dreno do Arquiteto",    "Corte abissal drenando 100% do dano em HP e MP simultaneamente.", "Lâmina de sombras controladas suga energia vital.", 14, 3, ElementType.Dark, StatusEffectType.None, 15),
                    Sk("leg_orl_phantom_iaido", "Iaido Fantasma",        "Avanço relâmpago deixando 3 pós-imagens de espada que golpeiam em uníssono com dano físico-elétrico perfurante.", "Três silhuetas de aço e raio atravessam a linha inimiga.", 16, 4, ElementType.Lightning, StatusEffectType.None, 30),
                    Sk("leg_orl_armor_shatter", "Ruptura de Arquitetura","Estilhaça defesa física e mágica (-40% DEF/MDEF) com impacto em linha.", "Ondas prateadas desmontam a defesa do alvo.", 20, 4, ElementType.Physical, StatusEffectType.Disable, 45),
                    Sk("leg_orl_rift_dominion", "Domínio da Fenda",      "Fende o espaço com corte dimensional em cone frontal atravessando escudos com dano alto e Silence.", "Portal prateado-ouro rasga o ar em arco dimensional.", 28, 4, ElementType.Cosmic, StatusEffectType.Silence, 65),
                    Sk("leg_orl_trinity_blade", "Trindade da Lâmina",    "Ultimate Lendária: combina Lâmina Solar + Vazio + Desmontador em 3 golpes devastadores.", "Tempestade prateada, dourada e obsidiana corta toda a arena.", 36, 5, ElementType.Lightning, StatusEffectType.Stun, 85)
                }
            });

            // L3. Engenheiro Balístico — Dante Ferros (4 habilidades: Lv. 1, 15, 45, 85)
            AddLegendary(new LegendaryArchetypeDefinition
            {
                Id = "engenheiro_balistico", Name = "Engenheiro Balístico", BaseReference = "Mustadio — Machinist",
                CosmicOrigin = "Mestre relojoeiro das oficinas subterrâneas restaurador de rifles pré-Colapso.",
                VisualStyle3D = "Dieselpunk/sci-fi tático, óculos de precisão, mira laser vermelha e cápsulas ejetadas.",
                AllowedEquipment = new[] { "Rifles de Pulso", "Capuz", "Traje", "Acessório" },
                UniqueCommandSetName = "Tiro Cirúrgico",
                UniqueSkills = new List<ArcanaSkillEntry>
                {
                    Sk("leg_mus_leg",  "Disparo nos Propulsores",       "Aplica Âncora Gravitacional (Immobilize) até 8 tiles.", "Mira laser trava nos pés liberando grampo gravitacional.", 6, 8, ElementType.Physical, StatusEffectType.Immobilize, 1),
                    Sk("leg_mus_arm",         "Disparo nos Atuadores",         "Aplica Travamento Motor (Disable) até 8 tiles.", "Tiro no ombro gera estalo elétrico paralisante.", 10, 8, ElementType.Physical, StatusEffectType.Disable, 15),
                    Sk("leg_mus_sonic_snare", "Laço Sônico",                   "Dispara projétil acústico de precisão que explode em anéis sônicos em área aplicando Slow e Blind.", "Anéis sônicos carmesim prendem inimigos em onda acústica.", 14, 8, ElementType.Physical, StatusEffectType.Slow, 30),
                    Sk("leg_mus_seal",        "Selo Purificador",              "Aplica Cristalização (Petrify) instantânea em Necro-Vírus e alto dano de Luz.", "Munição de prata solar explode em selo rúnico branco.", 18, 8, ElementType.Light, StatusEffectType.Petrify, 45),
                    Sk("leg_mus_rail_prism",  "Railgun Prismático",            "Canaliza lente de quartzo disparando feixe railgun refratado em linha reta que ignora 50% DEF e aplica Disable.", "Lente prismática projeta feixe railgun cromático supersônico.", 26, 9, ElementType.Light, StatusEffectType.Disable, 65),
                    Sk("leg_mus_head",        "Calibração Balística — Headshot","Ultimate Lendária: disparo railgun perfurante com 2× dano de Headshot ignorando 50% DEF.", "Mira laser vermelha dispara projétil supersônico gravitacional.", 30, 9, ElementType.Physical, StatusEffectType.Stun, 85)
                }
            });

            // L4. Inquisidor Psiônico — Lucien Vey (4 habilidades: Lv. 1, 15, 45, 85)
            AddLegendary(new LegendaryArchetypeDefinition
            {
                Id = "inquisidor_psionico", Name = "Inquisidor Psiônico", BaseReference = "Beowulf — Templar",
                CosmicOrigin = "Caçador de anomalias que fundiu sua espada a um amplificador neural proibido.",
                VisualStyle3D = "Armadura grafite e índigo escuro com capa carmesim e lâmina de fumaça psiônica roxa.",
                AllowedEquipment = new[] { "Espadas Energéticas", "Espadas-Relíquia", "Escudo", "Capacete Pesado", "Exo-Armadura", "Manto de Éter", "Acessório" },
                UniqueCommandSetName = "Lâmina Neural",
                UniqueSkills = new List<ArcanaSkillEntry>
                {
                    Sk("leg_beo_blind_blade",   "Lâmina do Eclipse",   "Corte neural à distância (alcance 4) aplicando Blind + Silence com acerto quase garantido.", "Foice fina de névoa índigo atravessa o alvo.", 8, 4, ElementType.Dark, StatusEffectType.Blind, 1),
                    Sk("leg_beo_dispel",        "Purificação Total",    "Remove todos os buffs do inimigo e causa dano bônus por cada buff removido.", "Estocada libera onda prateada estilhaçando escudos.", 12, 4, ElementType.Light, StatusEffectType.None, 15),
                    Sk("leg_beo_hex_nullifier", "Nulificador Hexagonal","Ergue selo hexagonal psiônico em área silenciando magias inimigas e concedendo Campo Arcano ao Inquisidor.", "Selo hexagonal índigo-carmesim bloqueia conjurações inimigas.", 16, 4, ElementType.Dark, StatusEffectType.Silence, 30),
                    Sk("leg_beo_shock",         "Impacto de Choque",    "Dano verdadeiro massivo escalado pelo HP perdido pelo Inquisidor.", "Aura vermelha das feridas dispara feixe cinético carmesim.", 18, 4, ElementType.Physical, StatusEffectType.None, 45),
                    Sk("leg_beo_void_verdict",  "Veredito do Vazio",    "Condensa vórtice neural em área drenando Éter dos inimigos com dano abissal massivo e Doom.", "Vórtice neural obsidiana-roxo sentencia todos na área.", 26, 4, ElementType.Dark, StatusEffectType.Doom, 65),
                    Sk("leg_beo_petrify_blade", "Sentença de Quartzo",  "Ultimate Lendária: lâmina psiônica letal com altíssima chance de Petrify e ruptura de MDEF.", "Espiral esmeralda-índigo cristaliza o alvo no impacto.", 32, 4, ElementType.Dark, StatusEffectType.Petrify, 85)
                }
            });

            // L5. Híbrida Dracônica — Nyra Astria (4 habilidades: Lv. 1, 15, 45, 85)
            AddLegendary(new LegendaryArchetypeDefinition
            {
                Id = "hibrida_draconica", Name = "Híbrida Dracônica", BaseReference = "Reis — Dragonkin",
                CosmicOrigin = "Fusão de DNA humano com o sangue cósmico dos Dragões Estelares guardiões dos pilares planetários.",
                VisualStyle3D = "Escamas iridescentes, olhos dourados reptilianos e asas dracônicas etéreas nos golpes fortes.",
                AllowedEquipment = new[] { "Mãos Vazias", "Módulos Orbitais", "Diademas Estelares", "Capuz", "Traje", "Acessório" },
                UniqueCommandSetName = "Sopro Cósmico",
                UniqueSkills = new List<ArcanaSkillEntry>
                {
                    Sk("leg_rei_cryo_breath",  "Sopro Glacial Dracônico", "Cone dracônico de Gelo em área aplicando Slow.", "Asas dracônicas projetam nevasca cristalina.", 8, 3, ElementType.Ice, StatusEffectType.Slow, 1),
                    Sk("leg_rei_solar_breath", "Sopro Solar Dracônico",   "Cone dracônico flamejante causando dano massivo + Burn.", "Chama solar esmeralda-ouro varre a linha frontal.", 10, 3, ElementType.Fire, StatusEffectType.Burn, 15),
                    Sk("leg_rei_tidal_surge",  "Maré Dracônica",          "Projeta onda oceânica estelar em cone frontal causando dano aquático em área e aplicando Slow + empurrão.", "Crista de maré dracônica turquesa-ouro varre a frente.", 14, 4, ElementType.Water, StatusEffectType.Slow, 30),
                    Sk("leg_rei_volt_breath",  "Sopro Voltaico Dracônico","Descarga dracônica de raios com alto dano + chance de Stun.", "Relâmpagos dracônicos turquesa cortam o terreno.", 12, 3, ElementType.Lightning, StatusEffectType.Stun, 45),
                    Sk("leg_rei_magma_ascent", "Ascensão Magmática",      "Desperta o núcleo dracônico disparando gêiseres de magma em área com dano de Fogo colossal e Burn.", "Erupção vulcânica dracônica incendeia toda a zona alvo.", 24, 4, ElementType.Fire, StatusEffectType.Burn, 65),
                    Sk("leg_rei_holy",         "Julgamento Estelar",      "Ultimate Lendária: chuva múltipla de estrelas cadentes douradas em área colossal.", "Asas cósmicas abrem invocando cascata de meteoros de Luz.", 24, 5, ElementType.Light, StatusEffectType.None, 85)
                }
            });

            // L6. Quebradora de Sistemas — Rhea Voss (4 habilidades: Lv. 1, 15, 45, 85)
            AddLegendary(new LegendaryArchetypeDefinition
            {
                Id = "quebradora_sistemas", Name = "Quebradora de Sistemas", BaseReference = "Meliadoul — Divine Knight",
                CosmicOrigin = "Engenheira-templária mestre em ondas de ressonância destrutiva que pulverizam defesas.",
                VisualStyle3D = "Armadura vermelho-vinho e prata polida com ondas de choque carmesim-ouro.",
                AllowedEquipment = new[] { "Espadas Energéticas", "Espadas-Relíquia", "Lanças Propulsoras", "Bestas", "Escudo", "Capacete Pesado", "Exo-Armadura", "Manto de Éter", "Acessório" },
                UniqueCommandSetName = "Corte Desmontador",
                UniqueSkills = new List<ArcanaSkillEntry>
                {
                    Sk("leg_mel_break_helm",   "Demolir Visor",     "Alcance 3, dano alto + quebra a mira/capacete reduzindo Crit/Hit inimigo.", "Onda carmesim-ouro estilhaça o visor adversário.", 8, 3, ElementType.Physical, StatusEffectType.Blind, 1),
                    Sk("leg_mel_break_armor",   "Demolir Carapaça",         "Alcance 3, dano massivo + pulveriza -45% da armadura inimiga.", "Ressonância vulcânica abre fissuras na carapaça.", 14, 3, ElementType.Physical, StatusEffectType.None, 15),
                    Sk("leg_mel_cryo_fracture", "Fratura Criogênica",       "Golpe ressonante congelante em área que trinca armaduras reduzindo DEF e aplicando Slow cristalino.", "Cristais criogênicos partem placas metálicas em estilhaços.", 16, 3, ElementType.Ice, StatusEffectType.Slow, 30),
                    Sk("leg_mel_break_weapon",  "Demolir Armamento",        "Alcance 3, dano massivo + quebra -40% do poder ofensivo da arma alvo.", "Impacto rubi desarma a energia da arma inimiga.", 18, 3, ElementType.Physical, StatusEffectType.Disable, 45),
                    Sk("leg_mel_gravity_crush", "Esmagamento Gravitacional","Invoca domo de gravidade invertida em área derrubando barreiras e esmagando inimigos com dano físico-terrestre e Immobilize.", "Domo gravitacional carmesim-ouro esmaga barreiras no chão.", 26, 4, ElementType.Earth, StatusEffectType.Immobilize, 65),
                    Sk("leg_mel_system_crash",  "Colapso de Sistema",       "Ultimate Lendária: onda vulcânica em área destruindo todos os escudos e aplicando Wall Slam.", "Explosão carmesim-ouro desintegra barreiras em 360°.", 34, 4, ElementType.Fire, StatusEffectType.Stun, 85)
                }
            });

            // L7. Mercenário Dimensional — Kieran Ashvale (4 habilidades: Lv. 1, 15, 45, 85)
            AddLegendary(new LegendaryArchetypeDefinition
            {
                Id = "mercenario_dimensional", Name = "Mercenário Dimensional", BaseReference = "Cloud — Soldier",
                CosmicOrigin = "Guerreiro arrancado de outra linha temporal carregando Matéria planetária condensada.",
                VisualStyle3D = "Espada larga colossal com ranhuras verde-turquesa e cortes aéreos cinematográficos.",
                AllowedEquipment = new[] { "Espadas Energéticas (requer Lâmina de Matéria)", "Capuz", "Traje", "Acessório" },
                UniqueCommandSetName = "Overdrive (Limit)",
                UniqueSkills = new List<ArcanaSkillEntry>
                {
                    Sk("leg_cld_braver",    "Corte Valente",          "Salto vertical pesado esmagando o alvo com alto multiplicador físico.", "Rastro azul-turquesa racha o solo em impacto vertical.", 8, 2, ElementType.Physical, StatusEffectType.None, 1),
                    Sk("leg_cld_cross",             "Corte Cruzado",        "Três cortes em ideograma luminoso causando dano alto e Paralisia (Stop).", "Ideograma turquesa-ouro brilha paralisando o alvo.", 14, 3, ElementType.Physical, StatusEffectType.Stop, 15),
                    Sk("leg_cld_sonic_climhazzard", "Climhazzard Sônico",   "Avanço vertical perfurante com anéis sônicos de Matéria causando alto dano físico e empurrão aéreo.", "Anéis sônicos turquesa impulsionam o corte ascendente.", 18, 3, ElementType.Physical, StatusEffectType.None, 30),
                    Sk("leg_cld_meteorain",         "Chuva de Cometas",     "Invoca 6 cometas de Matéria em área bombardeando múltiplos inimigos.", "Cometas turquesa-violeta explodem em sequência.", 24, 5, ElementType.Cosmic, StatusEffectType.None, 45),
                    Sk("leg_cld_portal_finisher",   "Corte do Portal",      "Fende buraco de minhoca atrás do alvo executando 3 cortes dimensionais em área com crítico amplificado.", "Fenda dimensional turquesa projeta três cortes cruzados.", 30, 4, ElementType.Cosmic, StatusEffectType.None, 65),
                    Sk("leg_cld_omnislash",         "Onicorte — Omnislash", "Ultimate Lendária: sequência suprema de múltiplos cortes dimensionais com 100% crítico.", "Dezenas de cortes ciano-dourados encerrando em explosão pura.", 38, 4, ElementType.Cosmic, StatusEffectType.None, 85)
                }
            });

            // L8. Gêmeos da Anomalia — Selene & Noxian Vaelor (4 habilidades: Lv. 1, 15, 45, 85)
            AddLegendary(new LegendaryArchetypeDefinition
            {
                Id = "gemeos_anomalia", Name = "Gêmeos da Anomalia", BaseReference = "Rapha & Marach — Skyseer & Netherseer",
                CosmicOrigin = "Nascidos no epicentro de uma tempestade de Éter bipartida (alta Sintonia vs. baixa Sintonia).",
                VisualStyle3D = "Irmã em auroras celestes azul-douradas; irmão em vestes negras/violeta com fendas abissais.",
                AllowedEquipment = new[] { "Vibro-Facas", "Cajados Estelares", "Bastões de Ressonância", "Capuz", "Traje", "Manto de Éter", "Acessório" },
                UniqueCommandSetName = "Tempestades da Anomalia",
                UniqueSkills = new List<ArcanaSkillEntry>
                {
                    Sk("leg_gem_celeste", "Tempestade Celeste — Selene", "Múltiplos pilares de Luz celeste em cruz (escala com alta Sintonia).", "Pilares azul-dourados descem em aurora luminosa.", 10, 4, ElementType.Light, StatusEffectType.None, 1),
                    Sk("leg_gem_abissal",         "Vórtice Abissal — Noxian",      "Explosões de antimatéria em cruz (ignora escudos mágicos).", "Fendas violeta-negras explodem sob os inimigos.", 14, 4, ElementType.Dark, StatusEffectType.None, 15),
                    Sk("leg_gem_prism_harmony",   "Harmonia Prismática",           "Selene e Noxian cruzam feixes refratados em linha restaurando HP dos aliados próximos e ferindo inimigos no eixo.", "Feixes duplos dourado e violeta cruzam-se em prisma harmônico.", 18, 5, ElementType.Light, StatusEffectType.None, 30),
                    Sk("leg_gem_asura",           "Ressonância Asura",             "Rajada caótica de 3 a 6 impactos elementais dobrando bônus de Magic Burst.", "Pilares duplos de fogo celeste e raio abissal.", 22, 4, ElementType.Cosmic, StatusEffectType.None, 45),
                    Sk("leg_gem_antimatter_twin", "Estrela Gêmea de Antimatéria",  "Funde luz celeste e abismo em micro-estrela instável em área detonando em dano cósmico devastador com Blind.", "Micro-estrela bipartida de luz e sombra colapsa sobre a arena.", 30, 5, ElementType.Cosmic, StatusEffectType.Blind, 65),
                    Sk("leg_gem_eclipse",         "Convergência Yin-Yang",         "Ultimate Lendária: Selene e Noxian fundem Luz e Sombra em eclipse devastador total.", "Meia-lua dourada e meia-lua abissal colidem em supernova.", 38, 5, ElementType.Cosmic, StatusEffectType.Stun, 85)
                }
            });

            // L9. Corsário Estelar — Darian Locke (4 habilidades: Lv. 1, 15, 45, 85)
            AddLegendary(new LegendaryArchetypeDefinition
            {
                Id = "corsario_estelar", Name = "Corsário Estelar", BaseReference = "Balthier — Sky Pirate",
                CosmicOrigin = "Capitão de aeronave a velas solares unindo extração de Saqueador e precisão balística.",
                VisualStyle3D = "Colete de couro técnico com latão dourado, anéis de navegação e pólvora azul-dourada.",
                AllowedEquipment = new[] { "Rifles de Pulso", "Espadas Energéticas", "Lanças Propulsoras", "Arcos de Fótons", "Bestas", "Capuz", "Traje", "Acessório" },
                UniqueCommandSetName = "Pirataria Espacial",
                UniqueSkills = new List<ArcanaSkillEntry>
                {
                    Sk("leg_bal_plunder",    "Pilhagem Completa",       "Extração aprimorada que rouba loot/equipamento e causa dano físico.", "Gancho energético dourado arranca o item sem perder a pose.", 6, 3, ElementType.Physical, StatusEffectType.None, 1),
                    Sk("leg_bal_leg_snipe",       "Tiro de Contenção",       "Disparo balístico azul-dourado de longo alcance aplicando Immobilize/Disable.", "Tiro preciso de tridente-bússola trava o alvo.", 12, 8, ElementType.Physical, StatusEffectType.Immobilize, 15),
                    Sk("leg_bal_tidal_grapeshot", "Metralha das Marés",      "Dispara rajada naval pressurizada em cone frontal causando dano físico-aquático em área e empurrão.", "Onda pressurizada azul-ouro dispara em cone naval.", 16, 6, ElementType.Water, StatusEffectType.Slow, 30),
                    Sk("leg_bal_barrage",         "Rajada Orbital — Barrage","4 disparos consecutivos independentes com chance crítica aumentada.", "Quatro rastros azul-ouro paralelos com explosão final.", 20, 8, ElementType.Physical, StatusEffectType.None, 45),
                    Sk("leg_bal_sky_broadside",   "Bordada Celestial",       "Marca o chão para saraivada incendiária da fragata abrindo gêiseres explosivos em área com dano de Fogo e Burn.", "Bateria aérea incendeia o terreno com gêiseres dourados.", 28, 9, ElementType.Fire, StatusEffectType.Burn, 65),
                    Sk("leg_bal_star_salvo",      "Salva da Fragata",        "Ultimate Lendária: chama bombardeio coordenado da nave estelar em área gigante.", "Canhões orbitais azul-dourados varrem o campo de batalha.", 36, 9, ElementType.Cosmic, StatusEffectType.Burn, 85)
                }
            });
        }

        // =========================================================================
        // ÍNDICE RÁPIDO DE HABILIDADES (O(1) para PowerMultiplier / CastRules)
        // =========================================================================
        private static readonly Dictionary<string, ArcanaSkillEntry> _skillsById =
            new Dictionary<string, ArcanaSkillEntry>(StringComparer.OrdinalIgnoreCase);

        private static void RebuildSkillIndex()
        {
            _skillsById.Clear();
            IndexSkillList(_protagonistClass != null ? _protagonistClass.ActiveSkills : null);
            IndexSkillList(_specialCosmicMageClass != null ? _specialCosmicMageClass.ActiveSkills : null);
            for (int i = 0; i < _classList.Count; i++)
                IndexSkillList(_classList[i].ActiveSkills);
            for (int i = 0; i < _legendaryList.Count; i++)
                IndexSkillList(_legendaryList[i].UniqueSkills);
        }

        private static void IndexSkillList(List<ArcanaSkillEntry> list)
        {
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                var sk = list[i];
                if (sk != null && !string.IsNullOrEmpty(sk.Id) && !_skillsById.ContainsKey(sk.Id))
                    _skillsById[sk.Id] = sk;
            }
        }

        public static bool TryFindSkillEntry(string skillId, out ArcanaSkillEntry entry)
        {
            EnsureInitialized();
            entry = null;
            if (string.IsNullOrWhiteSpace(skillId)) return false;
            return _skillsById.TryGetValue(skillId.Trim(), out entry);
        }

        // =========================================================================
        // PASSIVAS FUNCIONAIS REAIS (22 Classes Arcanas + Herdeiro + Arconte)
        // =========================================================================
        private static readonly Dictionary<string, ArcanaClassPassiveSpec> _classPassives =
            new Dictionary<string, ArcanaClassPassiveSpec>(StringComparer.OrdinalIgnoreCase);

        public static IReadOnlyDictionary<string, ArcanaClassPassiveSpec> AllClassPassiveSpecs
        {
            get
            {
                EnsureInitialized();
                var copy = new Dictionary<string, ArcanaClassPassiveSpec>(_classPassives.Count, StringComparer.OrdinalIgnoreCase);
                foreach (var kv in _classPassives)
                {
                    if (kv.Value != null)
                        copy[kv.Key] = kv.Value.Clone();
                }
                return new ReadOnlyDictionary<string, ArcanaClassPassiveSpec>(copy);
            }
        }

        public static ArcanaClassPassiveSpec GetClassPassiveSpec(string arcanaClassId)
        {
            var internalSpec = GetClassPassiveSpecInternal(arcanaClassId);
            return internalSpec != null ? internalSpec.Clone() : null;
        }

        private static ArcanaClassPassiveSpec GetClassPassiveSpecInternal(string arcanaClassId)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(arcanaClassId)) return null;
            return _classPassives.TryGetValue(arcanaClassId.Trim(), out var spec) ? spec : null;
        }

        internal static ArcanaClassPassiveSpec ResolveEffectivePassiveSpecForUnit(CombatUnitState unit)
        {
            if (unit == null) return null;
            if (!string.IsNullOrWhiteSpace(unit.ArcanaClassId))
            {
                var byProp = GetClassPassiveSpecInternal(unit.ArcanaClassId);
                if (byProp != null) return byProp;
            }
            if (!string.IsNullOrEmpty(unit.AppliedArcanaPassiveClassId))
            {
                return GetClassPassiveSpecInternal(unit.AppliedArcanaPassiveClassId);
            }
            return null;
        }

        /// <summary>
        /// Cálculo somente-leitura (sem mutação nem persistência) dos deltas de atributos das passivas da Classe Arcana.
        /// </summary>
        public static void ComputePassiveStatDeltas(
            CombatUnitState unit,
            out int atk,
            out int mag,
            out int def,
            out int jump)
        {
            atk = 0; mag = 0; def = 0; jump = 0;
            if (unit == null) return;
            var spec = ResolveEffectivePassiveSpecForUnit(unit);
            if (spec == null) return;
            ComputePassiveStatDeltas(spec.ClassId, unit.Level, out atk, out mag, out def, out jump);
        }

        /// <summary>
        /// Cálculo somente-leitura dos deltas de atributos das passivas para uma classe e nível específicos.
        /// </summary>
        public static void ComputePassiveStatDeltas(
            string arcanaClassId,
            int heroLevel,
            out int atk,
            out int mag,
            out int def,
            out int jump)
        {
            atk = 0; mag = 0; def = 0; jump = 0;
            var spec = GetClassPassiveSpecInternal(arcanaClassId);
            if (spec == null) return;

            int lv = Math.Max(1, Math.Min(200, heroLevel));
            atk = Math.Max(0, spec.BaseAtkBonus + (int)Math.Round(lv * (double)spec.AtkPerLevel));
            mag = Math.Max(0, spec.BaseMagBonus + (int)Math.Round(lv * (double)spec.MagPerLevel));
            def = Math.Max(0, spec.BaseDefBonus + (int)Math.Round(lv * (double)spec.DefPerLevel));
            jump = Math.Max(0, spec.BonusJump);
        }

        private static void AddPassive(ArcanaClassPassiveSpec spec)
        {
            if (spec == null || string.IsNullOrWhiteSpace(spec.ClassId)) return;
            _classPassives[spec.ClassId] = spec;
        }

        private static void RegisterClassPassives()
        {
            _classPassives.Clear();

            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "sucateiro", SummaryPt = "Contragolpe Cinético · Coleta de Dados (+15% JP) · Modo Defesa",
                BaseAtkBonus = 2, AtkPerLevel = 0.12f, BaseDefBonus = 2, DefPerLevel = 0.12f,
                CounterTriggerChance = 0.22f, CounterDamageFraction = 0.50f, JpBonusPercent = 0.15f,
                DamageTakenMultiplier = 0.94f, MoveSpeedBonusPercent = 0.06f
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "bio_alquimista", SummaryPt = "Injeção Automática · Eficiência de Cápsulas · Scanner de Relíquias",
                BaseMagBonus = 2, MagPerLevel = 0.14f, BaseDefBonus = 1, DefPerLevel = 0.06f,
                LowHpAutoHealFraction = 0.18f, MpCostReductionPercent = 0.12f, FastCastBonusPercent = 0.06f, XpBonusPercent = 0.05f
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "vanguarda", SummaryPt = "Bloqueio de Lâmina (Parry) · Blindagem Pesada (-12% dano sofrido)",
                BaseAtkBonus = 3, AtkPerLevel = 0.15f, BaseDefBonus = 6, DefPerLevel = 0.30f,
                DamageTakenMultiplier = 0.88f, CounterTriggerChance = 0.20f, CounterDamageFraction = 0.45f, GrantsAutoProtectAtStart = true
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "atirador_fotons", SummaryPt = "Overclock de Velocidade · Mira a Laser (+12% Crítico) · Impulso +1",
                BaseAtkBonus = 4, AtkPerLevel = 0.20f, BonusJump = 1,
                CritChanceBonus = 0.12f, DamageDealtBonusPercent = 0.08f, FastCastBonusPercent = 0.08f, MoveSpeedBonusPercent = 0.06f
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "cibermonge", SummaryPt = "Punho Amplificado · Contra-Ataque (30%) · Regeneração Cinética",
                BaseAtkBonus = 5, AtkPerLevel = 0.24f, BaseDefBonus = 2, DefPerLevel = 0.10f,
                CounterTriggerChance = 0.30f, CounterDamageFraction = 0.60f, DamageDealtBonusPercent = 0.12f,
                LowHpAutoHealFraction = 0.12f, GrantsMoveRegenHp = true
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "saqueador", SummaryPt = "Evasão Dinâmica · Propulsor +2 · Salto +2 · Colheita Biológica",
                BaseAtkBonus = 3, AtkPerLevel = 0.16f, BonusJump = 2,
                CritChanceBonus = 0.10f, MoveSpeedBonusPercent = 0.12f, DamageTakenMultiplier = 0.92f, XpBonusPercent = 0.08f
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "luminar", SummaryPt = "Auto-Reparo · Blindagem de Éter · Campo Arcano Inicial",
                BaseMagBonus = 4, MagPerLevel = 0.22f, BaseDefBonus = 3, DefPerLevel = 0.14f,
                LowHpAutoHealFraction = 0.15f, DamageTakenMultiplier = 0.92f, MpCostReductionPercent = 0.10f,
                FastCastBonusPercent = 0.08f, GrantsAutoShellAtStart = true
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "arcanista_plasma", SummaryPt = "Amplificador de Fluxo (+14% Dano) · Retaliação de Éter · Cast +10%",
                BaseMagBonus = 6, MagPerLevel = 0.30f,
                DamageDealtBonusPercent = 0.14f, FastCastBonusPercent = 0.10f, CounterTriggerChance = 0.18f, CounterDamageFraction = 0.55f
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "psionico", SummaryPt = "Reciclagem de Éter (+10% MP ao sofrer golpe) · Coletor de Fluxo",
                BaseMagBonus = 4, MagPerLevel = 0.20f, BaseDefBonus = 3, DefPerLevel = 0.14f,
                OnHitMpRestoreFraction = 0.10f, MpCostReductionPercent = 0.15f, FastCastBonusPercent = 0.08f, GrantsMoveRegenMp = true
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "cronomante_estelar", SummaryPt = "Processamento Rápido (+18% Cast) · Levitação · Escudo de Éter",
                BaseMagBonus = 5, MagPerLevel = 0.24f, BaseDefBonus = 2, DefPerLevel = 0.08f,
                FastCastBonusPercent = 0.18f, MpCostReductionPercent = 0.10f, MoveSpeedBonusPercent = 0.10f, GrantsFloatAtCombatStart = true
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "terraformador", SummaryPt = "Fúria do Bioma · Sobrecarga de Ataque · Isolamento Térmico",
                BaseAtkBonus = 3, AtkPerLevel = 0.16f, BaseMagBonus = 3, MagPerLevel = 0.16f, BaseDefBonus = 3, DefPerLevel = 0.14f,
                DamageDealtBonusPercent = 0.12f, DamageTakenMultiplier = 0.93f, CounterTriggerChance = 0.18f, CounterDamageFraction = 0.50f, MoveSpeedBonusPercent = 0.08f
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "lancador_orbital", SummaryPt = "Reator de Emergência · Jato Antigravidade (+2 Salto / Float)",
                BaseAtkBonus = 5, AtkPerLevel = 0.24f, BaseDefBonus = 3, DefPerLevel = 0.14f, BonusJump = 2,
                LowHpAutoHealFraction = 0.20f, DamageDealtBonusPercent = 0.10f, GrantsFloatAtCombatStart = true
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "emissario", SummaryPt = "Cancelamento de Ruído (Imune a Silence) · Cast +10% · +10% JP",
                BaseAtkBonus = 2, AtkPerLevel = 0.12f, BaseMagBonus = 4, MagPerLevel = 0.18f,
                GrantsSilenceImmunity = true, FastCastBonusPercent = 0.10f, JpBonusPercent = 0.10f, CritChanceBonus = 0.06f
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "invocador_cosmico", SummaryPt = "Eficiência Energética (-30% custo MP) · Recarga Crítica · Cast +10%",
                BaseMagBonus = 6, MagPerLevel = 0.30f,
                MpCostReductionPercent = 0.30f, OnHitMpRestoreFraction = 0.15f, FastCastBonusPercent = 0.10f, DamageDealtBonusPercent = 0.10f
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "ronin_cristal", SummaryPt = "Desvio Relâmpago (Shirahadori) · Contragolpe Brutal · Empunhadura Dupla",
                BaseAtkBonus = 5, AtkPerLevel = 0.24f, BaseMagBonus = 2, MagPerLevel = 0.12f, BaseDefBonus = 3, DefPerLevel = 0.14f,
                CounterTriggerChance = 0.28f, CounterDamageFraction = 0.65f, DamageTakenMultiplier = 0.90f, CritChanceBonus = 0.10f, MoveSpeedBonusPercent = 0.08f
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "espectro_fase", SummaryPt = "Esquiva Quântica · Combate Duplo (+14% Crítico / +14% Velocidade)",
                BaseAtkBonus = 5, AtkPerLevel = 0.24f, BonusJump = 1,
                CritChanceBonus = 0.14f, DamageDealtBonusPercent = 0.10f, DamageTakenMultiplier = 0.90f, MoveSpeedBonusPercent = 0.14f, FastCastBonusPercent = 0.08f
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "oraculo_quantico", SummaryPt = "Processamento de Dados (+15% XP / +12% JP) · Rebobinar Reflexo · Cast +12%",
                BaseMagBonus = 6, MagPerLevel = 0.28f, BaseDefBonus = 2, DefPerLevel = 0.12f,
                FastCastBonusPercent = 0.12f, XpBonusPercent = 0.15f, JpBonusPercent = 0.12f,
                CounterTriggerChance = 0.20f, CounterDamageFraction = 0.50f, LowHpAutoHealFraction = 0.14f
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "sintetizador", SummaryPt = "Pico Arcano · Voo Estelar (+18% Velocidade) · Cast +12%",
                BaseMagBonus = 5, MagPerLevel = 0.24f, BonusJump = 2,
                MoveSpeedBonusPercent = 0.18f, FastCastBonusPercent = 0.12f, MpCostReductionPercent = 0.12f, GrantsFloatAtCombatStart = true
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "tecela_neon", SummaryPt = "Sobrecarga Física · Salto +3 · Voo Estelar (+14% Velocidade)",
                BaseAtkBonus = 5, AtkPerLevel = 0.24f, BaseMagBonus = 2, MagPerLevel = 0.10f, BonusJump = 3,
                DamageDealtBonusPercent = 0.10f, CritChanceBonus = 0.08f, MoveSpeedBonusPercent = 0.14f, GrantsFloatAtCombatStart = true
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "holografico", SummaryPt = "Síntese Inata (+Ataque/+Magia) · Mira Prismática (+12% Crítico / Conjuração +12%)",
                BaseAtkBonus = 5, AtkPerLevel = 0.24f, BaseMagBonus = 5, MagPerLevel = 0.24f,
                CritChanceBonus = 0.12f, FastCastBonusPercent = 0.12f, DamageDealtBonusPercent = 0.10f, MpCostReductionPercent = 0.10f
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "cavaleiro_vazio", SummaryPt = "Instabilidade (Veemência: +25% dano causado / 1,20x dano sofrido) · Propulsor +3",
                BaseAtkBonus = 8, AtkPerLevel = 0.36f, BaseMagBonus = 4, MagPerLevel = 0.18f,
                DamageDealtBonusPercent = 0.25f, DamageTakenMultiplier = 1.20f, MoveSpeedBonusPercent = 0.18f
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = "nucleo_primordial", SummaryPt = "Plenitude Primordial: síntese absoluta dos 21 Arcanos (Campo Físico + Campo Arcano)",
                BaseAtkBonus = 6, AtkPerLevel = 0.28f, BaseMagBonus = 6, MagPerLevel = 0.28f, BaseDefBonus = 5, DefPerLevel = 0.22f, BonusJump = 1,
                DamageDealtBonusPercent = 0.10f, DamageTakenMultiplier = 0.90f, FastCastBonusPercent = 0.08f,
                GrantsAutoProtectAtStart = true, GrantsAutoShellAtStart = true
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = ClassSkillBarAndCooldownSystem.ProtagonistClassId,
                SummaryPt = "Instinto do 3º Olho · Afinidade com a Espada do Destino · Passo Estelar",
                BaseAtkBonus = 3, AtkPerLevel = 0.16f, BaseMagBonus = 3, MagPerLevel = 0.16f, BaseDefBonus = 2, DefPerLevel = 0.10f, BonusJump = 1,
                CritChanceBonus = 0.08f, FastCastBonusPercent = 0.06f, MoveSpeedBonusPercent = 0.08f, JpBonusPercent = 0.10f
            });
            AddPassive(new ArcanaClassPassiveSpec
            {
                ClassId = SpecialCosmicMageClassSystem.ClassId,
                SummaryPt = "Sintonia Vital Planetária · Aura de Presságio · Cast +12% / -15% MP",
                BaseMagBonus = 7, MagPerLevel = 0.32f, BaseDefBonus = 3, DefPerLevel = 0.14f,
                FastCastBonusPercent = 0.12f, MpCostReductionPercent = 0.15f, DamageDealtBonusPercent = 0.10f, GrantsAutoShellAtStart = true
            });
        }

        private static int ApplySaturatedBonus(ref int statField, int rawDelta, out int lastObserved)
        {
            long before = statField;
            long delta = Math.Max(0, rawDelta);
            long next = Math.Min((long)int.MaxValue, before + delta);
            if (next < before) next = before;
            int actualDelta = (int)Math.Min((long)int.MaxValue, next - before);
            statField = (int)next;
            lastObserved = statField;
            return actualDelta;
        }

        private static void RemoveTrackedBonus(ref int statField, int delta, int lastObserved)
        {
            if (delta <= 0) return;
            long baseBefore = (long)lastObserved - (long)delta;
            long excessAboveBase = Math.Max(0L, (long)statField - baseBefore);
            long removable = Math.Min((long)delta, excessAboveBase);
            if (removable <= 0L) return;
            long restored = (long)statField - removable;
            statField = (int)Math.Max((long)int.MinValue, Math.Min((long)int.MaxValue, restored));
        }

        /// <summary>
        /// Aplica as passivas da Classe Arcana de forma 100% idempotente inclusive após save/reload:
        /// o ledger é gravado nos campos serializados <c>unit.AppliedArcanaPassive*</c>, impedindo
        /// empilhamento infinito ao desserializar, enquanto preserva sobrescritas e bônus externos.
        /// Para leitura pura sem mutação, use <see cref="ComputePassiveStatDeltas(CombatUnitState, out int, out int, out int, out int)"/>.
        /// </summary>
        public static ArcanaClassPassiveSpec ApplyArcanaClassPassives(CombatUnitState unit, string arcanaClassId, int heroLevel)
        {
            EnsureInitialized();
            if (unit == null) return null;

            RemoveArcanaClassPassives(unit);

            string resolvedId = !string.IsNullOrWhiteSpace(arcanaClassId) ? arcanaClassId.Trim() : (unit.ArcanaClassId ?? "");
            var spec = GetClassPassiveSpecInternal(resolvedId);
            if (spec == null) return null;

            ComputePassiveStatDeltas(spec.ClassId, heroLevel, out int rawAtk, out int rawMag, out int rawDef, out int rawJump);

            int dAtk = ApplySaturatedBonus(ref unit.BonusFlatAtk, rawAtk, out int obsAtk);
            int dMag = ApplySaturatedBonus(ref unit.BonusFlatMag, rawMag, out int obsMag);
            int dDef = ApplySaturatedBonus(ref unit.BonusFlatDef, rawDef, out int obsDef);
            int dJump = ApplySaturatedBonus(ref unit.BonusJump, rawJump, out int obsJump);

            unit.AppliedArcanaPassiveClassId = spec.ClassId;
            unit.AppliedArcanaPassiveAtk = dAtk;
            unit.AppliedArcanaPassiveMag = dMag;
            unit.AppliedArcanaPassiveDef = dDef;
            unit.AppliedArcanaPassiveJump = dJump;
            unit.AppliedArcanaPassiveObsAtk = obsAtk;
            unit.AppliedArcanaPassiveObsMag = obsMag;
            unit.AppliedArcanaPassiveObsDef = obsDef;
            unit.AppliedArcanaPassiveObsJump = obsJump;
            return spec.Clone();
        }

        /// <summary>
        /// Remove exclusivamente a parcela da passiva registrada em <c>unit.AppliedArcanaPassive*</c>,
        /// preservando bônus externos somados e sobrescritas feitas por GameSession.
        /// </summary>
        public static void RemoveArcanaClassPassives(CombatUnitState unit)
        {
            if (unit == null) return;
            if (string.IsNullOrEmpty(unit.AppliedArcanaPassiveClassId)
                && unit.AppliedArcanaPassiveAtk <= 0
                && unit.AppliedArcanaPassiveMag <= 0
                && unit.AppliedArcanaPassiveDef <= 0
                && unit.AppliedArcanaPassiveJump <= 0)
            {
                return;
            }

            RemoveTrackedBonus(ref unit.BonusFlatAtk, unit.AppliedArcanaPassiveAtk, unit.AppliedArcanaPassiveObsAtk);
            RemoveTrackedBonus(ref unit.BonusFlatMag, unit.AppliedArcanaPassiveMag, unit.AppliedArcanaPassiveObsMag);
            RemoveTrackedBonus(ref unit.BonusFlatDef, unit.AppliedArcanaPassiveDef, unit.AppliedArcanaPassiveObsDef);
            RemoveTrackedBonus(ref unit.BonusJump, unit.AppliedArcanaPassiveJump, unit.AppliedArcanaPassiveObsJump);

            unit.AppliedArcanaPassiveClassId = "";
            unit.AppliedArcanaPassiveAtk = 0;
            unit.AppliedArcanaPassiveMag = 0;
            unit.AppliedArcanaPassiveDef = 0;
            unit.AppliedArcanaPassiveJump = 0;
            unit.AppliedArcanaPassiveObsAtk = 0;
            unit.AppliedArcanaPassiveObsMag = 0;
            unit.AppliedArcanaPassiveObsDef = 0;
            unit.AppliedArcanaPassiveObsJump = 0;
        }

        public static int ComputePassiveEffectiveMpCost(CombatUnitState caster, int rawMpCost)
        {
            if (rawMpCost <= 0) return 0;
            var spec = ResolveEffectivePassiveSpecForUnit(caster);
            if (spec == null || spec.MpCostReductionPercent <= 0f)
                return rawMpCost;

            float reduction = Math.Max(0f, Math.Min(0.60f, SkillCastRules.SanitizeNonNegative(spec.MpCostReductionPercent)));
            double rawReduced = Math.Round((double)rawMpCost * (1.0 - (double)reduction));
            int reduced = (int)Math.Max(0.0, Math.Min((double)int.MaxValue, rawReduced));
            int floor = rawMpCost >= ClassSkillBarAndCooldownSystem.MinBasicMpCost
                ? ClassSkillBarAndCooldownSystem.MinBasicMpCost
                : 1;
            return Math.Max(floor, Math.Min(rawMpCost, reduced));
        }

        public static float ComputePassiveDamageDealtMultiplier(CombatUnitState attacker)
        {
            var spec = ResolveEffectivePassiveSpecForUnit(attacker);
            if (spec == null) return 1.0f;
            float bonus = Math.Max(-0.50f, Math.Min(1.0f, SkillCastRules.SanitizeFinite(spec.DamageDealtBonusPercent)));
            return 1.0f + bonus;
        }

        public static float ComputePassiveDamageTakenMultiplier(CombatUnitState defender)
        {
            var spec = ResolveEffectivePassiveSpecForUnit(defender);
            if (spec == null) return 1.0f;
            float mult = SkillCastRules.SanitizeFinite(spec.DamageTakenMultiplier);
            if (mult <= 0.10f) return 1.0f;
            return Math.Max(0.50f, Math.Min(2.0f, mult));
        }

        public static PassiveReactionResult EvaluatePassiveReactionOnHit(CombatUnitState defender, int incomingDamage, float roll01)
        {
            var res = new PassiveReactionResult();
            if (defender == null || !defender.IsAlive || defender.CurrentHp <= 0 || incomingDamage <= 0) return res;
            var spec = ResolveEffectivePassiveSpecForUnit(defender);
            if (spec == null) return res;

            int postHitHp = Math.Max(0, defender.CurrentHp - incomingDamage);
            if (postHitHp <= 0)
            {
                return res;
            }

            float safeRoll = float.IsNaN(roll01) || float.IsInfinity(roll01)
                ? 1f
                : Math.Max(0f, Math.Min(1f, roll01));

            if (spec.CounterTriggerChance > 0f && spec.CounterDamageFraction > 0f && safeRoll < spec.CounterTriggerChance)
            {
                int power = Math.Max(defender.EffectiveAtk, defender.EffectiveMag);
                res.TriggeredCounter = true;
                double rawCounter = Math.Round((double)Math.Max(incomingDamage, power) * (double)spec.CounterDamageFraction);
                res.CounterDamage = (int)Math.Max(1.0, Math.Min((double)int.MaxValue, rawCounter));
            }

            if (spec.OnHitMpRestoreFraction > 0f && defender.MaxMp > 0)
            {
                double rawMp = Math.Round((double)defender.MaxMp * (double)spec.OnHitMpRestoreFraction);
                res.RestoredMp = (int)Math.Max(1.0, Math.Min((double)int.MaxValue, rawMp));
            }

            if (spec.LowHpAutoHealFraction > 0f && defender.MaxHp > 0)
            {
                double hpRatio = (double)postHitHp / (double)defender.MaxHp;
                if (hpRatio <= 0.35)
                {
                    double rawHeal = Math.Round((double)defender.MaxHp * (double)spec.LowHpAutoHealFraction);
                    int clampedHeal = (int)Math.Max(1.0, Math.Min((double)int.MaxValue, rawHeal));
                    res.AutoHealedHp = Math.Min(defender.MaxHp, clampedHeal);
                }
            }

            res.SummaryPt = spec.SummaryPt ?? "";
            return res;
        }

        // =========================================================================
        // PERFIS CINEMATOGRÁFICOS (5..7 ESTÁGIOS) DAS 56 NOVAS SKILLS NO UX CATALOG
        // =========================================================================
        private static void RegisterNewSkillCinematicsInUxCatalog()
        {
            // Garante que SkillCinematicsAndUxCatalog conclua seu EnsureInitialized() antes de adicionarmos os novos perfis.
            SkillCinematicsAndUxCatalog.HasExplicitProfile("skill_basic_strike");

            // 8 Magias Canônicas que Quebram as Leis da Física (7 estágios + distorção temporal/gravitacional dedicada)
            RegisterPhysicsCinematic(
                PhysicsDefyingSpellRules.GravityInversionId, "Inversão Gravitacional", "Gravity Inversion", "Cronomante Estelar",
                SkillUiUxStyle.ChronoAstrolabeDial, "#8C5BFF", "#FFD859", "#6CEBFF", 2.35f,
                SkillWeatherMode.GravityPressureSquall, SkillGroundMode.AntiGravityLevitatingDebris, "stage_gravity_lensing_vortex",
                TemporalDistortionMode.GravityLiftZeroG, -1.6f, 0.45f, 0.09f, 0.024f, 0.85f, 0.20f, 0.85f, 0.45f,
                "Gravidade Invertida · Zero-G 3,2m", "Inverted Gravity · Zero-G 3.2m", 14, 3.2f, 6);

            RegisterPhysicsCinematic(
                PhysicsDefyingSpellRules.SingularityFoldId, "Dobra de Singularidade", "Singularity Fold", "Cavaleiro do Vazio",
                SkillUiUxStyle.VoidSingularityHorizon, "#C81D4E", "#5A189A", "#FFB3C6", 2.45f,
                SkillWeatherMode.AbyssalSkyEclipse, SkillGroundMode.GravitySingularityWell, "stage_gravity_lensing_vortex",
                TemporalDistortionMode.SingularityCollapse, 2.4f, 0.65f, 0.11f, 0.030f, 0.35f, 0.45f, 0.82f, 0.40f,
                "Horizonte de Eventos · Dobra Gravitacional", "Event Horizon · Gravity Fold", 12, 2.2f, 5);

            RegisterPhysicsCinematic(
                PhysicsDefyingSpellRules.PrismRefractionId, "Refração Prismática", "Prism Refraction", "Holográfico",
                SkillUiUxStyle.PhaseGlitchHoloGrid, "#3CF0FF", "#FF5CF0", "#FFE566", 2.15f,
                SkillWeatherMode.PrismaticAuroraWave, SkillGroundMode.CyberHoloMatrix, "stage_cyber_phase_glitch",
                TemporalDistortionMode.DimensionalPhaseRift, 0.85f, 1.15f, 0.08f, 0.032f, 0.25f, 0.10f, 0.92f, 0.25f,
                "Refração Triangulada · 3 Prismas", "Triangulated Refraction · 3 Prisms", 6, 1.6f, 5);

            RegisterPhysicsCinematic(
                PhysicsDefyingSpellRules.ChronoRewindStrikeId, "Golpe do Eco Rebobinado", "Chrono Rewind Strike", "Oráculo Quântico",
                SkillUiUxStyle.ChronoAstrolabeDial, "#FFD859", "#38E8FF", "#9B6BFF", 2.30f,
                SkillWeatherMode.ChronoRainReverseUpward, SkillGroundMode.ChronoAstrolabeDial, "stage_chrono_astrolabe_ring",
                TemporalDistortionMode.TimeRewindReverse, 0.5f, -0.82f, 0.09f, 0.026f, 1.05f, 0.35f, 0.78f, 0.50f,
                "Dilatação 0,18x · Eco Temporal 2,2s", "0.18x Dilation · 2.2s Temporal Echo", 8, 1.4f, 6);

            RegisterPhysicsCinematic(
                PhysicsDefyingSpellRules.WormholeAmbushId, "Emboscada de Buraco de Minhoca", "Wormhole Ambush", "Espectro de Fase",
                SkillUiUxStyle.PhaseGlitchHoloGrid, "#24F0FF", "#9D4EDD", "#FFFFFF", 1.95f,
                SkillWeatherMode.BarometricWindVortex, SkillGroundMode.VoidAbyssChasm, "stage_ground_void_abyss_rift",
                TemporalDistortionMode.DimensionalPhaseRift, 0.9f, 1.35f, 0.08f, 0.028f, 0.20f, 0.18f, 0.88f, 0.28f,
                "Portais Gêmeos A→B · Crítico Traseiro", "Twin Portals A→B · Back-Arc Crit", 4, 1.0f, 5);

            RegisterPhysicsCinematic(
                PhysicsDefyingSpellRules.OrbitalRailPrismId, "Lança Orbital Prismática", "Orbital Rail Prism", "Atirador de Fótons",
                SkillUiUxStyle.OrbitalBallisticHud, "#48F0FF", "#FFE169", "#FFFFFF", 2.35f,
                SkillWeatherMode.IonizedThunderStorm, SkillGroundMode.OrbitalTargetLock, "stage_orbital_reticle_hud",
                TemporalDistortionMode.MicroTimeDilate, 1.35f, 0.72f, 0.07f, 0.024f, 0.30f, 0.15f, 0.85f, 0.35f,
                "Feixe Orbital Hipercinético · Cadeia", "Hyper-Velocity Orbital Rail · Chain", 10, 1.8f, 5);

            RegisterPhysicsCinematic(
                PhysicsDefyingSpellRules.AntimatterCollapseId, "Colapso de Antimatéria", "Antimatter Collapse", "Arcanista de Plasma",
                SkillUiUxStyle.PlasmaReactorOverload, "#FF6A2B", "#6E2BFF", "#48F0FF", 2.55f,
                SkillWeatherMode.HeatMirageEmbers, SkillGroundMode.GravitySingularityWell, "stage_solar_supernova_corona",
                TemporalDistortionMode.SingularityCollapse, 2.2f, 0.55f, 0.11f, 0.032f, 0.45f, 0.30f, 0.80f, 0.45f,
                "Micro-Estrela de Antimatéria · Explosão Tripla", "Antimatter Micro-Star · Triple Burst", 14, 2.4f, 6);

            RegisterPhysicsCinematic(
                PhysicsDefyingSpellRules.ZeroGCrystalBloomId, "Florescência Zero-G", "Zero-G Crystal Bloom", "Terraformador",
                SkillUiUxStyle.TectonicSeismograph, "#2EE898", "#5CE8FF", "#E8FFF6", 2.20f,
                SkillWeatherMode.GlacialFrostFlurry, SkillGroundMode.GenesisCrystalRoots, "stage_ground_cryo_bloom",
                TemporalDistortionMode.GravityLiftZeroG, -0.8f, 0.75f, 0.06f, 0.016f, 0.25f, 0.08f, 0.90f, 0.30f,
                "Monólitos Zero-G · Santuário & Empalamento", "Zero-G Monoliths · Sanctuary & Impale", 10, 2.6f, 5);

            // Auto-registro rico (5..6 estágios) para TODAS as demais novas skills (Protagonista + Arcana + Lendários)
            EnsureClassCinematics(_protagonistClass, SkillUiUxStyle.AnuSovereignButterfly, "stage_anu_butterfly_seal", "#3CF0FF", "#FFD859", "#FFFFFF", SkillGroundMode.AnuButterflySeal, SkillWeatherMode.PrismaticAuroraWave);
            for (int i = 0; i < _classList.Count; i++)
            {
                var cls = _classList[i];
                ResolveCinematicThemeForOwner(cls.Id, out var style, out var art, out var hex1, out var hex2, out var ground, out var weather);
                EnsureClassCinematics(cls, style, art, hex1, hex2, "#F2FBFF", ground, weather);
            }
            for (int i = 0; i < _legendaryList.Count; i++)
            {
                var leg = _legendaryList[i];
                ResolveCinematicThemeForOwner(leg.Id, out var style, out var art, out var hex1, out var hex2, out var ground, out var weather);
                EnsureSkillListCinematics(leg.UniqueSkills, leg.Name, style, art, hex1, hex2, "#FFF8E6", ground, weather);
            }
        }

        private static void RegisterPhysicsCinematic(
            string skillId, string namePt, string nameEn, string ownerPt,
            SkillUiUxStyle style, string hex1, string hex2, string hex3, float dur,
            SkillWeatherMode weather, SkillGroundMode ground, string mainArt,
            TemporalDistortionMode tempMode, float gravMul, float localTime, float refr, float chroma,
            float clockAlpha, float desat, float camDil, float camSec, string statusPt, string statusEn,
            int debris, float lift, int slamStage)
        {
            if (SkillCinematicsAndUxCatalog.HasExplicitProfile(skillId)) return;
            SkillCinematicsAndUxCatalog.Add(new SkillMasterUxProfile
            {
                SkillId = skillId,
                DisplayNamePt = namePt,
                DisplayNameEn = nameEn,
                OwnerLabelPt = ownerPt,
                UiUxStyle = style,
                PrimaryHex = hex1,
                SecondaryHex = hex2,
                TertiaryHex = hex3,
                TotalDurationSeconds = dur,
                Environment = SkillCinematicsAndUxCatalog.MakeEnv(hex1, "#0B1020", 0.18f, 18f, 16f, 0.85f, namePt, nameEn, "stage_weather_celestial_rays"),
                Weather = SkillCinematicsAndUxCatalog.MakeWeather(weather, 0.35f, 0.45f, 0.20f, 1.9f, localTime, statusPt, statusEn),
                Ground = SkillCinematicsAndUxCatalog.MakeGround(ground, mainArt, 5.4f, 3.2f, 0.85f, debris, lift, slamStage, namePt, nameEn),
                TemporalGravity = SkillCinematicsAndUxCatalog.MakeTemporal(tempMode, gravMul, localTime, refr, chroma, clockAlpha, desat, camDil, camSec, statusPt, statusEn),
                Stages = SkillCinematicsAndUxCatalog.BuildStages(new[]
                {
                    ("Canalização Anômala", "Anomalous Channel", SkillStageRole.Ignition, mainArt, -1.6f, 0.06f, 1.2f, 0.55f),
                    ("Selo de Distorção no Solo", "Ground Distortion Seal", SkillStageRole.GroundSeal, mainArt, -1.0f, 0.09f, 1.5f, 0.85f),
                    ("Ruptura Atmosférica", "Atmospheric Shift", SkillStageRole.AtmosphereShift, "stage_weather_celestial_rays", -0.5f, 0.12f, 1.8f, 1.05f),
                    ("Convergência Vetorial", "Vector Convergence", SkillStageRole.VectorCharge, "stage_solar_supernova_corona", 0.4f, 0.16f, 2.2f, 1.20f),
                    ("Quebra das Leis da Física", "Physics-Defying Apex", SkillStageRole.ClimaxRupture, mainArt, 3.2f, 0.36f, 3.1f, 1.55f),
                    ("Onda de Colapso Cinético", "Kinetic Collapse Surge", SkillStageRole.AftermathSurge, "stage_solar_supernova_corona", 1.4f, 0.20f, 1.9f, 1.65f),
                    ("Estabilização do Espaço-Tempo", "Spacetime Stabilization", SkillStageRole.HarmonicEcho, mainArt, 0f, 0.04f, 0.8f, 1.10f)
                })
            });
        }

        private static void EnsureClassCinematics(
            ArcanaClassDefinition cls, SkillUiUxStyle style, string art, string hex1, string hex2, string hex3,
            SkillGroundMode ground, SkillWeatherMode weather)
        {
            if (cls == null) return;
            EnsureSkillListCinematics(cls.ActiveSkills, cls.Name, style, art, hex1, hex2, hex3, ground, weather);
        }

        private static void EnsureSkillListCinematics(
            List<ArcanaSkillEntry> skills, string ownerPt, SkillUiUxStyle style, string art, string hex1, string hex2, string hex3,
            SkillGroundMode ground, SkillWeatherMode weather)
        {
            if (skills == null) return;
            for (int i = 0; i < skills.Count; i++)
            {
                var sk = skills[i];
                if (sk == null || string.IsNullOrEmpty(sk.Id) || SkillCinematicsAndUxCatalog.HasExplicitProfile(sk.Id))
                    continue;

                bool isHighTier = sk.RequiredLevel >= 65;
                SkillCinematicsAndUxCatalog.Add(new SkillMasterUxProfile
                {
                    SkillId = sk.Id,
                    DisplayNamePt = sk.Name,
                    DisplayNameEn = sk.Name,
                    OwnerLabelPt = ownerPt ?? "",
                    UiUxStyle = style,
                    PrimaryHex = hex1,
                    SecondaryHex = hex2,
                    TertiaryHex = hex3,
                    TotalDurationSeconds = isHighTier ? 2.15f : 1.75f,
                    Environment = SkillCinematicsAndUxCatalog.MakeEnv(hex1, "#0E1526", 0.14f, 14f, 12f, isHighTier ? 0.72f : 0.48f, sk.Name, sk.Name, "stage_weather_celestial_rays"),
                    Weather = SkillCinematicsAndUxCatalog.MakeWeather(weather, 0.20f, 0.25f, 0.10f, 1.55f, 1.0f, sk.Name, sk.Name),
                    Ground = SkillCinematicsAndUxCatalog.MakeGround(ground, art, isHighTier ? 4.6f : 3.4f, 2.5f, 0.65f, isHighTier ? 8 : 4, isHighTier ? 1.4f : 0.6f, 4, sk.Name, sk.Name),
                    TemporalGravity = isHighTier
                        ? SkillCinematicsAndUxCatalog.MakeTemporal(TemporalDistortionMode.MicroTimeDilate, 1.15f, 0.82f, 0.05f, 0.015f, 0.20f, 0.10f, 0.90f, 0.22f, "Pulso de Éter Amplificado", "Amplified Aether Pulse")
                        : SkillCinematicsAndUxCatalog.NoTemporal(),
                    Stages = isHighTier
                        ? SkillCinematicsAndUxCatalog.BuildStages(new[]
                        {
                            ("Ignição Arcana", "Arcane Ignition", SkillStageRole.Ignition, art, -1.2f, 0.05f, 1.1f, 0.60f),
                            ("Selo no Terreno", "Ground Seal", SkillStageRole.GroundSeal, art, -0.6f, 0.08f, 1.4f, 0.90f),
                            ("Carga de Fluxo", "Flux Charge", SkillStageRole.VectorCharge, "stage_weather_celestial_rays", 0.2f, 0.12f, 1.8f, 1.10f),
                            ("Ruptura Suprema", "Apex Rupture", SkillStageRole.ClimaxRupture, "stage_solar_supernova_corona", 2.6f, 0.28f, 2.8f, 1.45f),
                            ("Onda de Impacto", "Impact Surge", SkillStageRole.AftermathSurge, art, 1.0f, 0.14f, 1.6f, 1.50f),
                            ("Eco Residual", "Harmonic Echo", SkillStageRole.HarmonicEcho, art, 0f, 0.02f, 0.7f, 1.05f)
                        })
                        : SkillCinematicsAndUxCatalog.BuildStages(new[]
                        {
                            ("Ignição Tática", "Tactical Ignition", SkillStageRole.Ignition, art, -0.9f, 0.04f, 1.0f, 0.60f),
                            ("Selo no Solo", "Floor Seal", SkillStageRole.GroundSeal, art, -0.4f, 0.06f, 1.3f, 0.90f),
                            ("Ruptura Direta", "Direct Rupture", SkillStageRole.ClimaxRupture, art, 2.0f, 0.20f, 2.3f, 1.30f),
                            ("Rescaldo Energético", "Energy Aftermath", SkillStageRole.AftermathSurge, "stage_weather_celestial_rays", 0.7f, 0.09f, 1.4f, 1.35f),
                            ("Eco Harmônico", "Harmonic Echo", SkillStageRole.HarmonicEcho, art, 0f, 0.0f, 0.6f, 1.00f)
                        })
                });
            }
        }

        private static void ResolveCinematicThemeForOwner(
            string ownerId,
            out SkillUiUxStyle style,
            out string artKey,
            out string hex1,
            out string hex2,
            out SkillGroundMode ground,
            out SkillWeatherMode weather)
        {
            switch ((ownerId ?? "").ToLowerInvariant())
            {
                case "sucateiro":
                case "bio_alquimista":
                    style = SkillUiUxStyle.BioAlchemyCentrifuge; artKey = "stage_ground_bio_spore_pool";
                    hex1 = "#36E088"; hex2 = "#FFB84D"; ground = SkillGroundMode.BioAcidMandala; weather = SkillWeatherMode.BioSporeAcidMist; return;
                case "vanguarda":
                case "terraformador":
                case "quebradora_sistemas":
                    style = SkillUiUxStyle.TectonicSeismograph; artKey = "stage_ground_magma_fissure";
                    hex1 = "#FF8A38"; hex2 = "#F5C747"; ground = SkillGroundMode.MagmaFissureCracks; weather = SkillWeatherMode.SeismicDustSquall; return;
                case "atirador_fotons":
                case "lancador_orbital":
                case "engenheiro_balistico":
                case "corsario_estelar":
                    style = SkillUiUxStyle.OrbitalBallisticHud; artKey = "stage_orbital_reticle_hud";
                    hex1 = "#42D8FF"; hex2 = "#FFD95A"; ground = SkillGroundMode.OrbitalTargetLock; weather = SkillWeatherMode.IonizedThunderStorm; return;
                case "cronomante_estelar":
                case "oraculo_quantico":
                    style = SkillUiUxStyle.ChronoAstrolabeDial; artKey = "stage_chrono_astrolabe_ring";
                    hex1 = "#FFD95A"; hex2 = "#7F4CFF"; ground = SkillGroundMode.ChronoAstrolabeDial; weather = SkillWeatherMode.GravityPressureSquall; return;
                case "psionico":
                case "inquisidor_psionico":
                    style = SkillUiUxStyle.PsionicMindEye; artKey = "stage_psionic_mind_iris";
                    hex1 = "#B45EFF"; hex2 = "#FF6EB4"; ground = SkillGroundMode.PsionicSynapseWeb; weather = SkillWeatherMode.AbyssalSkyEclipse; return;
                case "sintetizador":
                case "tecela_neon":
                case "emissario":
                    style = SkillUiUxStyle.NeonSynthEqualizer; artKey = "stage_harmonic_neon_wave";
                    hex1 = "#FF42B8"; hex2 = "#38F2FF"; ground = SkillGroundMode.HarmonicNeonRings; weather = SkillWeatherMode.PrismaticAuroraWave; return;
                case "holografico":
                case "espectro_fase":
                case "saqueador":
                    style = SkillUiUxStyle.PhaseGlitchHoloGrid; artKey = "stage_cyber_phase_glitch";
                    hex1 = "#24F0FF"; hex2 = "#9D4EDD"; ground = SkillGroundMode.CyberHoloMatrix; weather = SkillWeatherMode.BarometricWindVortex; return;
                case "cavaleiro_vazio":
                case "gemeos_anomalia":
                    style = SkillUiUxStyle.VoidSingularityHorizon; artKey = "stage_ground_void_abyss_rift";
                    hex1 = "#D91E4B"; hex2 = "#6E1AFF"; ground = SkillGroundMode.VoidAbyssChasm; weather = SkillWeatherMode.AbyssalSkyEclipse; return;
                case "ronin_cristal":
                case "grao_arquiteto_lamina":
                case "mercenario_dimensional":
                    style = SkillUiUxStyle.KineticComboSlashCard; artKey = "stage_kinetic_slash_crescent";
                    hex1 = "#3CF0FF"; hex2 = "#FFD859"; ground = SkillGroundMode.KineticCraterSlash; weather = SkillWeatherMode.BarometricWindVortex; return;
                case "hibrida_draconica":
                    style = SkillUiUxStyle.DraconicScaleCrest; artKey = "stage_draconic_breath_crest";
                    hex1 = "#2EE59D"; hex2 = "#FF7A29"; ground = SkillGroundMode.DraconicElementalRing; weather = SkillWeatherMode.HeatMirageEmbers; return;
                case "paladina_solar":
                case "luminar":
                    style = SkillUiUxStyle.SolarCathedralHalo; artKey = "stage_ground_sacred_cathedral";
                    hex1 = "#FFE066"; hex2 = "#7AE8FF"; ground = SkillGroundMode.SacredCathedralRose; weather = SkillWeatherMode.CelestialCrepuscularRays; return;
                case "nucleo_primordial":
                    style = SkillUiUxStyle.PrimordialGenesisCrown; artKey = "stage_solar_supernova_corona";
                    hex1 = "#FFF4C2"; hex2 = "#48D8FF"; ground = SkillGroundMode.SacredCathedralRose; weather = SkillWeatherMode.PrismaticAuroraWave; return;
                default:
                    style = SkillUiUxStyle.PlasmaReactorOverload; artKey = "stage_solar_supernova_corona";
                    hex1 = "#48D8FF"; hex2 = "#FF7A29"; ground = SkillGroundMode.StormConduitGrid; weather = SkillWeatherMode.IonizedThunderStorm; return;
            }
        }
    }
}
