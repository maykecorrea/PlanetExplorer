using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Core
{
    public enum DriveBossRigArchetype
    {
        Biped = 0,
        BipedTail = 1,
        BipedFourArmTail = 2,
        BipedFourArmRobed = 3,
        Quadruped = 4,
        Crustacean = 5
    }

    public enum DriveBossDeliveryKind
    {
        SlamRing = 0,
        FrontalCone = 1,
        LineBeam = 2,
        MeteorDrop = 3,
        RadialNova = 4,
        GapCloseStrike = 5,
        WardBarrier = 6,
        SummonPulse = 7
    }

    public enum DriveBossAnimKind
    {
        Spawn = 0,
        Idle = 1,
        Walk = 2,
        Attack = 3,
        Defend = 4,
        CastMagic = 5,
        Skill = 6,
        Death = 7
    }

    /// <summary>
    /// Identificador canônico de fase para o pacote dos 19 Drive Bosses.
    /// Inclui <see cref="CoracaoAnu"/> (ausente em <see cref="PlanetaryMonsterMapId"/>).
    /// </summary>
    public enum DriveBossPhaseId
    {
        FerrumIX = 0,
        NoZero = 1,
        MiragemDeVidro = 2,
        SelvaVyr = 3,
        FendaDestrocos = 4,
        EclipsePerpetuo = 5,
        MarDeNevoa = 6,
        CoracaoAnu = 7
    }

    /// <summary>
    /// Faixa de quadros de um clipe Generic a 30 fps, alinhada ao esquema de <c>pm_aracno_osseo.fbx.meta</c>.
    /// </summary>
    [Serializable]
    public readonly struct DriveBossClipFrameRange
    {
        public readonly DriveBossAnimKind AnimKind;
        public readonly string ClipName;
        public readonly int FirstFrame;
        public readonly int LastFrame;
        public readonly bool Loops;
        public readonly float ReferenceDurationSec;

        public DriveBossClipFrameRange(
            DriveBossAnimKind animKind,
            string clipName,
            int firstFrame,
            int lastFrame,
            bool loops,
            float fps)
        {
            AnimKind = animKind;
            ClipName = clipName;
            FirstFrame = firstFrame;
            LastFrame = lastFrame;
            Loops = loops;
            ReferenceDurationSec = fps > 0f && lastFrame > firstFrame
                ? (lastFrame - firstFrame) / fps
                : 0f;
        }
    }

    /// <summary>
    /// Definição de uma habilidade exclusiva de um Drive Boss (6 por chefe, slot 5 = Suprema/Ultimate posicional).
    /// Sem miniaturas quadradas de skill (<see cref="IconResourcePath"/> permanece vazio).
    /// </summary>
    [Serializable]
    public sealed class DriveBossSkillDef
    {
        public string SkillId;
        public int SlotIndex;
        public string NameBr;
        public string NameEn;
        public string DescriptionBr;
        public string DescriptionEn;
        public string CounterplayHintBr;
        public string CounterplayHintEn;
        public string IconResourcePath;
        public DriveBossDeliveryKind DeliveryKind;
        public DriveBossAnimKind AnimKind;
        public StatusEffectType StatusEffect;
        public float StatusDurationSec;
        public float CastTimeSec;
        public float CooldownSec;
        public float RangeMeters;
        public float DamageMultiplier;
        public float DamageFractionMaxHp;
        public float GrantsWardPct;
        public bool IsUltimate;
        public string UltPatternKey;
        public string PrimaryHex;
        public string SecondaryHex;
        public int MinPhase = 1;

        public string GetName(bool english) => english ? NameEn : NameBr;
        public string GetDescription(bool english) => english ? DescriptionEn : DescriptionBr;
        public string GetCounterplayHint(bool english) => english ? CounterplayHintEn : CounterplayHintBr;
    }

    /// <summary>
    /// Ficha completa de um dos 19 chefes do pacote Google Drive (zips 110..128).
    /// </summary>
    [Serializable]
    public sealed class DriveBossDef
    {
        public string BossId;
        public int ZipNumber;
        public DriveBossPhaseId PhaseId;
        public string PhasePlanetId;
        public string PhaseLabel;
        public int Level;
        public bool IsPhaseFinalBoss;
        public DriveBossRigArchetype RigArchetype;
        public float ScaleMeters;
        public float MaxHp;
        public float Attack;
        public float Defense;
        public float AggroRangeMeters;
        public float LeashRangeMeters;
        public float RespawnSeconds = DriveBossPackCatalog.DefaultRespawnSeconds;
        public float Phase2HpFraction = DriveBossPackCatalog.DefaultPhase2HpFraction;
        public float Phase3HpFraction = DriveBossPackCatalog.DefaultPhase3HpFraction;
        public float EnrageSeconds = DriveBossPackCatalog.DefaultEnrageSeconds;
        public string PrimaryHex;
        public string SecondaryHex;
        public string NameBr;
        public string NameEn;
        public string TitleBr;
        public string TitleEn;
        public string ModelResourcePath;
        public string TexturePrefix;
        public string PortraitResourcePath;
        public string SigilResourcePath;
        public IReadOnlyList<DriveBossSkillDef> Skills;

        public string GetName(bool english) => english ? NameEn : NameBr;
        public string GetTitle(bool english) => english ? TitleEn : TitleBr;
    }

    /// <summary>
    /// Catálogo puro (zero UnityEngine, C# 9.0) dos 19 Drive Bosses (zips 110..128) e suas
    /// 114 habilidades exclusivas (6 por chefe, slot 5 = Ultimate posicional).
    /// </summary>
    public static partial class DriveBossPackCatalog
    {
        public const string ModelsRoot = "Models/DriveBosses";
        public const string TexturesRoot = "Textures/DriveBosses";
        public const string UiRoot = "Textures/UI/DriveBosses";
        public const string PortraitsRoot = UiRoot + "/Portraits";
        public const string SigilsRoot = UiRoot + "/Sigils";

        public const int BossCount = 19;
        public const int SkillsPerBoss = 6;
        public const bool DriveBossSkillThumbnailsEnabled = false;
        public const float MinUltimateDamageFraction = 0.75f;
        public const float MaxUltimateDamageFraction = 0.95f;
        public const int ClipCount = 8;
        public const float ClipFps = 30f;

        /// <summary>Tempo padrão de renascimento de boss de campo repetível: 15 minutos (900 s).</summary>
        public const float DefaultRespawnSeconds = 900f;
        /// <summary>Valor opcional para encontro permanente sem renascimento automático.</summary>
        public const float PermanentRespawnSeconds = -1f;
        public const float DefaultPhase2HpFraction = 0.65f;
        public const float DefaultPhase3HpFraction = 0.30f;
        public const float DefaultEnrageSeconds = 180f;

        // Faixas exatas de quadros de pm_aracno_osseo.fbx.meta (30 fps)
        public const int SpawnFirstFrame = 0;
        public const int SpawnLastFrame = 45;
        public const int IdleFirstFrame = 0;
        public const int IdleLastFrame = 90;
        public const int WalkFirstFrame = 0;
        public const int WalkLastFrame = 48;
        public const int AttackFirstFrame = 0;
        public const int AttackLastFrame = 32;
        public const int DefendFirstFrame = 0;
        public const int DefendLastFrame = 36;
        public const int CastMagicFirstFrame = 0;
        public const int CastMagicLastFrame = 48;
        public const int SkillFirstFrame = 0;
        public const int SkillLastFrame = 54;
        public const int DeathFirstFrame = 0;
        public const int DeathLastFrame = 52;

        public const string IdCapitaoNevoa = "db_110_capitao_nevoa";
        public const string IdTitaCarmesim = "db_111_tita_carmesim";
        public const string IdComandanteFenda = "db_112_comandante_fenda";
        public const string IdVanguardaBicefala = "db_113_vanguarda_bicefala";
        public const string IdArautoRunico = "db_114_arauto_runico";
        public const string IdSenhorDraconico = "db_115_senhor_draconico";
        public const string IdLoboAstral = "db_116_lobo_astral";
        public const string IdColossoAmetista = "db_117_colosso_ametista";
        public const string IdArquitetoSoberano = "db_118_arquiteto_soberano";
        public const string IdTitaFraturado = "db_119_tita_fraturado";
        public const string IdOraculoOpala = "db_120_oraculo_opala";
        public const string IdGuardiaoAureo = "db_121_guardiao_aureo";
        public const string IdPangolimForja = "db_122_pangolim_forja";
        public const string IdSacerdoteAbissal = "db_123_sacerdote_abissal";
        public const string IdRainhaAracnidea = "db_124_rainha_aracnidea";
        public const string IdColossoFornalha = "db_125_colosso_fornalha";
        public const string IdBeemoteGlacial = "db_126_beemote_glacial";
        public const string IdHidraTriElemental = "db_127_hidra_tri_elemental";
        public const string IdSenhorDraconato = "db_128_senhor_draconato";

        private static readonly DriveBossClipFrameRange[] ClipRangeTemplates =
        {
            new DriveBossClipFrameRange(DriveBossAnimKind.Spawn, "Spawn", SpawnFirstFrame, SpawnLastFrame, false, ClipFps),
            new DriveBossClipFrameRange(DriveBossAnimKind.Idle, "Idle", IdleFirstFrame, IdleLastFrame, true, ClipFps),
            new DriveBossClipFrameRange(DriveBossAnimKind.Walk, "Walk", WalkFirstFrame, WalkLastFrame, true, ClipFps),
            new DriveBossClipFrameRange(DriveBossAnimKind.Attack, "Attack", AttackFirstFrame, AttackLastFrame, false, ClipFps),
            new DriveBossClipFrameRange(DriveBossAnimKind.Defend, "Defend", DefendFirstFrame, DefendLastFrame, false, ClipFps),
            new DriveBossClipFrameRange(DriveBossAnimKind.CastMagic, "CastMagic", CastMagicFirstFrame, CastMagicLastFrame, false, ClipFps),
            new DriveBossClipFrameRange(DriveBossAnimKind.Skill, "Skill", SkillFirstFrame, SkillLastFrame, false, ClipFps),
            new DriveBossClipFrameRange(DriveBossAnimKind.Death, "Death", DeathFirstFrame, DeathLastFrame, false, ClipFps)
        };

        private static readonly List<DriveBossDef> _allBosses = new List<DriveBossDef>(BossCount);
        private static readonly List<DriveBossSkillDef> _allSkills = new List<DriveBossSkillDef>(BossCount * SkillsPerBoss); // 114
        private static readonly Dictionary<string, DriveBossDef> _byId =
            new Dictionary<string, DriveBossDef>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<int, DriveBossDef> _byZip =
            new Dictionary<int, DriveBossDef>(BossCount);
        private static readonly Dictionary<DriveBossPhaseId, List<DriveBossDef>> _byPhase =
            new Dictionary<DriveBossPhaseId, List<DriveBossDef>>();
        private static bool _initialized;

        public static IReadOnlyList<DriveBossDef> AllBosses
        {
            get
            {
                EnsureInitialized();
                return _allBosses;
            }
        }

        public static IReadOnlyList<DriveBossSkillDef> AllSkills
        {
            get
            {
                EnsureInitialized();
                return _allSkills;
            }
        }

        public static string GetModelResourcePath(string bossId)
        {
            return $"{ModelsRoot}/{bossId}";
        }

        public static string GetTexturePrefix(string bossId)
        {
            return $"{TexturesRoot}/tex_{bossId}";
        }

        public static string GetPortraitResourcePath(string bossId)
        {
            return $"{PortraitsRoot}/portrait_{bossId}";
        }

        public static string GetSigilResourcePath(string bossId)
        {
            return $"{SigilsRoot}/vfx_db_sigil_{bossId}";
        }

        public static string GetPhasePlanetIdString(DriveBossPhaseId phase)
        {
            switch (phase)
            {
                case DriveBossPhaseId.FerrumIX: return "planet_ferrum";
                case DriveBossPhaseId.NoZero: return "planet_cristal";
                case DriveBossPhaseId.MiragemDeVidro: return "planet_duna";
                case DriveBossPhaseId.SelvaVyr: return "planet_vyr";
                case DriveBossPhaseId.FendaDestrocos: return "planet_fenda";
                case DriveBossPhaseId.EclipsePerpetuo: return "planet_eclipse";
                case DriveBossPhaseId.MarDeNevoa: return "planet_mar_nevoa";
                case DriveBossPhaseId.CoracaoAnu: return "planet_anu_core";
                default: return string.Empty;
            }
        }

        public static string GetPhaseLabel(DriveBossPhaseId phase)
        {
            switch (phase)
            {
                case DriveBossPhaseId.FerrumIX: return "Ferrum-IX";
                case DriveBossPhaseId.NoZero: return "Nó-Zero";
                case DriveBossPhaseId.MiragemDeVidro: return "Miragem de Vidro";
                case DriveBossPhaseId.SelvaVyr: return "Selva Vyr";
                case DriveBossPhaseId.FendaDestrocos: return "Fenda dos Destroços";
                case DriveBossPhaseId.EclipsePerpetuo: return "Eclipse Perpétuo";
                case DriveBossPhaseId.MarDeNevoa: return "Mar de Névoa";
                case DriveBossPhaseId.CoracaoAnu: return "Coração de ANU";
                default: return string.Empty;
            }
        }

        public static bool TryMapPhaseId(string rawPhase, out DriveBossPhaseId phaseId)
        {
            phaseId = DriveBossPhaseId.FerrumIX;
            if (string.IsNullOrWhiteSpace(rawPhase))
                return false;

            string key = rawPhase.Trim();
            if (Enum.TryParse(key, true, out DriveBossPhaseId parsed) && Enum.IsDefined(typeof(DriveBossPhaseId), parsed))
            {
                phaseId = parsed;
                return true;
            }

            if (string.Equals(key, "planet_ferrum", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Ferrum-IX", StringComparison.OrdinalIgnoreCase))
            {
                phaseId = DriveBossPhaseId.FerrumIX;
                return true;
            }
            if (string.Equals(key, "planet_cristal", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Nó-Zero", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "No-Zero", StringComparison.OrdinalIgnoreCase))
            {
                phaseId = DriveBossPhaseId.NoZero;
                return true;
            }
            if (string.Equals(key, "planet_duna", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "planet_miragem_vidro", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Miragem de Vidro", StringComparison.OrdinalIgnoreCase))
            {
                phaseId = DriveBossPhaseId.MiragemDeVidro;
                return true;
            }
            if (string.Equals(key, "planet_vyr", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Selva Vyr", StringComparison.OrdinalIgnoreCase))
            {
                phaseId = DriveBossPhaseId.SelvaVyr;
                return true;
            }
            if (string.Equals(key, "planet_fenda", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Fenda dos Destroços", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Fenda dos Destrocos", StringComparison.OrdinalIgnoreCase))
            {
                phaseId = DriveBossPhaseId.FendaDestrocos;
                return true;
            }
            if (string.Equals(key, "planet_eclipse", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Eclipse Perpétuo", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Eclipse Perpetuo", StringComparison.OrdinalIgnoreCase))
            {
                phaseId = DriveBossPhaseId.EclipsePerpetuo;
                return true;
            }
            if (string.Equals(key, "planet_mar_nevoa", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Mar de Névoa", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Mar de Nevoa", StringComparison.OrdinalIgnoreCase))
            {
                phaseId = DriveBossPhaseId.MarDeNevoa;
                return true;
            }
            if (string.Equals(key, "planet_anu_core", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Coração de ANU", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Coracao de ANU", StringComparison.OrdinalIgnoreCase))
            {
                phaseId = DriveBossPhaseId.CoracaoAnu;
                return true;
            }

            return false;
        }

        public static DriveBossDef FindById(string bossId)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(bossId))
                return null;
            return _byId.TryGetValue(bossId.Trim(), out DriveBossDef def) ? def : null;
        }

        public static DriveBossDef FindByZipNumber(int zipNumber)
        {
            EnsureInitialized();
            return _byZip.TryGetValue(zipNumber, out DriveBossDef def) ? def : null;
        }

        public static IReadOnlyList<DriveBossDef> GetBossesForPhase(DriveBossPhaseId phase)
        {
            EnsureInitialized();
            return _byPhase.TryGetValue(phase, out List<DriveBossDef> list)
                ? list
                : Array.Empty<DriveBossDef>();
        }

        public static IReadOnlyList<DriveBossDef> GetBossesForPhase(string phasePlanetId)
        {
            if (!TryMapPhaseId(phasePlanetId, out DriveBossPhaseId phase))
                return Array.Empty<DriveBossDef>();
            return GetBossesForPhase(phase);
        }

        public static IReadOnlyList<DriveBossDef> GetBossesForPhase(PlanetaryMonsterMapId mapId)
        {
            switch (mapId)
            {
                case PlanetaryMonsterMapId.FerrumIX: return GetBossesForPhase(DriveBossPhaseId.FerrumIX);
                case PlanetaryMonsterMapId.NoZero: return GetBossesForPhase(DriveBossPhaseId.NoZero);
                case PlanetaryMonsterMapId.MiragemDeVidro: return GetBossesForPhase(DriveBossPhaseId.MiragemDeVidro);
                case PlanetaryMonsterMapId.SelvaVyr: return GetBossesForPhase(DriveBossPhaseId.SelvaVyr);
                case PlanetaryMonsterMapId.FendaDestrocos: return GetBossesForPhase(DriveBossPhaseId.FendaDestrocos);
                case PlanetaryMonsterMapId.EclipsePerpetuo: return GetBossesForPhase(DriveBossPhaseId.EclipsePerpetuo);
                case PlanetaryMonsterMapId.MarDeNevoa: return GetBossesForPhase(DriveBossPhaseId.MarDeNevoa);
                default: return Array.Empty<DriveBossDef>();
            }
        }

        /// <summary>
        /// Resolve a fase de combate atual (1, 2 ou 3) a partir da fração de HP restante do chefe.
        /// </summary>
        public static int ResolvePhaseNumber(DriveBossDef boss, float hpFraction)
        {
            float p2 = boss != null ? boss.Phase2HpFraction : DefaultPhase2HpFraction;
            float p3 = boss != null ? boss.Phase3HpFraction : DefaultPhase3HpFraction;
            float clamped = hpFraction < 0f ? 0f : (hpFraction > 1f ? 1f : hpFraction);

            if (clamped <= p3)
                return 3;
            if (clamped <= p2)
                return 2;
            return 1;
        }

        /// <summary>
        /// Seleciona a próxima habilidade pronta e dentro do alcance, respeitando portão de fase e justiça.
        /// Retorna <c>-1</c> se nenhuma estiver pronta ou ao alcance. Prefere a Ultimate quando fase >= 2.
        /// </summary>
        public static int SelectNextReadySkill(
            DriveBossDef boss,
            float[] cooldowns,
            float distToTarget,
            float hpFraction,
            bool allowUltimate)
        {
            if (boss == null || boss.Skills == null || boss.Skills.Count == 0 || cooldowns == null)
                return -1;
            if (distToTarget < 0f || float.IsNaN(distToTarget) || float.IsInfinity(distToTarget))
                return -1;

            int phase = ResolvePhaseNumber(boss, hpFraction);
            int count = boss.Skills.Count;

            if (allowUltimate && phase >= 2)
            {
                for (int i = 0; i < count && i < cooldowns.Length; i++)
                {
                    DriveBossSkillDef skill = boss.Skills[i];
                    if (skill == null || !skill.IsUltimate)
                        continue;
                    if (IsSkillEligible(skill, cooldowns[i], distToTarget, phase))
                        return i;
                }
            }

            int bestIdx = -1;
            int bestMinPhase = -1;
            float bestPriority = -1f;
            float bestCooldown = -1f;

            for (int i = 0; i < count && i < cooldowns.Length; i++)
            {
                DriveBossSkillDef skill = boss.Skills[i];
                if (skill == null || skill.IsUltimate)
                    continue;
                if (!IsSkillEligible(skill, cooldowns[i], distToTarget, phase))
                    continue;

                float priority = skill.DamageMultiplier + skill.GrantsWardPct * 2f;
                bool better = bestIdx < 0
                    || skill.MinPhase > bestMinPhase
                    || (skill.MinPhase == bestMinPhase && priority > bestPriority)
                    || (skill.MinPhase == bestMinPhase && Math.Abs(priority - bestPriority) < 0.0001f && skill.CooldownSec > bestCooldown);

                if (better)
                {
                    bestIdx = i;
                    bestMinPhase = skill.MinPhase;
                    bestPriority = priority;
                    bestCooldown = skill.CooldownSec;
                }
            }

            if (bestIdx >= 0)
                return bestIdx;

            if (allowUltimate)
            {
                for (int i = 0; i < count && i < cooldowns.Length; i++)
                {
                    DriveBossSkillDef skill = boss.Skills[i];
                    if (skill == null || !skill.IsUltimate)
                        continue;
                    if (IsSkillEligible(skill, cooldowns[i], distToTarget, phase))
                        return i;
                }
            }

            return -1;
        }

        private static bool IsSkillEligible(DriveBossSkillDef skill, float cooldownRemaining, float distToTarget, int currentPhase)
        {
            if (cooldownRemaining > 0f || float.IsNaN(cooldownRemaining))
                return false;
            if (currentPhase < skill.MinPhase)
                return false;
            if (skill.RangeMeters > 0f && distToTarget > skill.RangeMeters)
                return false;
            return true;
        }

        /// <summary>
        /// Retorna uma nova cópia das 8 faixas de quadros dos clipes Generic (<c>pm_aracno_osseo.fbx.meta</c>).
        /// </summary>
        public static DriveBossClipFrameRange[] ComputeClipFrameRanges()
        {
            var copy = new DriveBossClipFrameRange[ClipRangeTemplates.Length];
            Array.Copy(ClipRangeTemplates, copy, ClipRangeTemplates.Length);
            return copy;
        }

        public static bool TryGetClipFrameRange(DriveBossAnimKind animKind, out DriveBossClipFrameRange range)
        {
            int idx = (int)animKind;
            if (idx >= 0 && idx < ClipRangeTemplates.Length)
            {
                range = ClipRangeTemplates[idx];
                return true;
            }
            range = default;
            return false;
        }

        public static void EnsureInitialized()
        {
            if (_initialized)
                return;

            _initialized = true;
            _allBosses.Clear();
            _allSkills.Clear();
            _byId.Clear();
            _byZip.Clear();
            _byPhase.Clear();

            // 110 — Capitão Abissal da Névoa (Mar de Névoa, Lv 92)
            Register(
                id: IdCapitaoNevoa, zipNumber: 110, phase: DriveBossPhaseId.MarDeNevoa,
                level: 92, isPhaseFinalBoss: false, rig: DriveBossRigArchetype.Biped,
                scaleMeters: 5.0f, maxHp: 72000f, attack: 560f, defense: 235f,
                aggroRange: 26f, leashRange: 62f, respawnSeconds: DefaultRespawnSeconds,
                primaryHex: "#38C6D9", secondaryHex: "#204A6E",
                nameBr: "Capitão Abissal da Névoa", nameEn: "Abyssal Mist Captain",
                titleBr: "TIMONEIRO DAS MARÉS MORTAS", titleEn: "HELMSMAN OF DEAD TIDES",
                BuildSkill(IdCapitaoNevoa, 0,
                    "Impacto de Âncora", "Anchor Slam",
                    "Erge a âncora colossal e a crava no solo, liberando uma onda circular de água pressurizada.",
                    "Hoists his colossal anchor and drives it down, unleashing a circular pressurized shockwave.",
                    "Afaste-se do anel ciano quando a âncora subir acima do ombro.",
                    "Move outside the cyan ring once the anchor rises above his shoulder.",
                    DriveBossDeliveryKind.SlamRing, DriveBossAnimKind.Attack,
                    StatusEffectType.Stun, 1.5f, 1.15f, 7.5f, 10.5f, 1.45f, 0f, false,
                    "#38C6D9", "#204A6E", 1),
                BuildSkill(IdCapitaoNevoa, 1,
                    "Arpão Pressurizado", "Pressurized Harpoon",
                    "Dispara um jato de vapor e ferro em linha reta que perfura e prende o alvo no lugar.",
                    "Fires a straight-line steam-and-iron harpoon lance that pierces and pins targets in place.",
                    "Desloque perpendicularmente à linha azul assim que o brilho no canhão concentrar.",
                    "Sidestep perpendicular to the blue firing line as the muzzle charge brightens.",
                    DriveBossDeliveryKind.LineBeam, DriveBossAnimKind.CastMagic,
                    StatusEffectType.Immobilize, 3.0f, 1.25f, 9.5f, 22.0f, 1.55f, 0f, false,
                    "#38C6D9", "#204A6E", 1),
                BuildSkill(IdCapitaoNevoa, 2,
                    "Maelstrom da Bruma", "Mist Maelstrom",
                    "Convoca um redemoinho espectral em torno do corpo que retarda e esmaga todos ao redor.",
                    "Summons a spectral whirlpool around his hull that slows and batters nearby foes.",
                    "Recue para além do perímetro da bruma enquanto o sigilo gira mais rápido.",
                    "Retreat beyond the swirling mist perimeter as the sigil accelerates.",
                    DriveBossDeliveryKind.RadialNova, DriveBossAnimKind.Skill,
                    StatusEffectType.Slow, 5.0f, 1.45f, 13.5f, 14.0f, 1.75f, 0f, false,
                    "#38C6D9", "#204A6E", 2),
                BuildSkill(IdCapitaoNevoa, 3,
                    "Tsunami Espectral", "Spectral Tsunami",
                    "Conjura uma muralha abissal em cone frontal capaz de cegar e varrer toda a vanguarda.",
                    "Conjures a towering abyssal wave cone that blinds and sweeps the entire front line.",
                    "Contorne para as costas do capitão antes do colapso da crista espectral.",
                    "Flank behind the captain before the spectral wave crest crashes forward.",
                    DriveBossDeliveryKind.FrontalCone, DriveBossAnimKind.Skill,
                    StatusEffectType.Blind, 4.5f, 1.85f, 20.0f, 20.0f, 2.55f, 0f, false,
                    "#38C6D9", "#204A6E", 2),
                BuildSkill(IdCapitaoNevoa, 4,
                    "Correntes do Naufrágio", "Shipwreck Chains",
                    "Lança três correntes em leque que trincam o solo e puxam alvos fisgados para o impacto.",
                    "Launches three fanned anchor chains that crack the floor and drag hooked foes inward.",
                    "Deslize pelos corredores estreitos entre as três correntes ciano antes do puxão.",
                    "Slip through the narrow lanes between the three cyan chains before the pull.",
                    DriveBossDeliveryKind.LineBeam, DriveBossAnimKind.CastMagic,
                    StatusEffectType.Slow, 3.0f, 1.50f, 15.0f, 21.0f, 1.65f, 0f, false,
                    "#38C6D9", "#204A6E", 2),
                BuildSkill(IdCapitaoNevoa, 5,
                    "Maelstrom do Farol Afogado", "Drowned Lighthouse Maelstrom",
                    "Gira quatro feixes abissais a 360 graus enquanto apenas dois bolsões seguros de luz orbitam a arena.",
                    "Sweeps four abyssal beams across 360 degrees while only two safe light pockets orbit the arena.",
                    "Entre em um dos bolsões turquesa e acompanhe a órbita horária desviando dos feixes ativos.",
                    "Step into a turquoise safe pocket and follow its clockwise orbit clear of active beams.",
                    DriveBossDeliveryKind.RadialNova, DriveBossAnimKind.Skill,
                    StatusEffectType.Immobilize, 2.0f, 3.20f, 28.0f, 28.0f, 2.95f, 0f, true,
                    "#38C6D9", "#204A6E", 2, 0.86f, "ClockRays360"));

            // 111 — Titã Carmesim da Forja (Ferrum-IX, Lv 34)
            Register(
                id: IdTitaCarmesim, zipNumber: 111, phase: DriveBossPhaseId.FerrumIX,
                level: 34, isPhaseFinalBoss: false, rig: DriveBossRigArchetype.BipedTail,
                scaleMeters: 4.6f, maxHp: 14500f, attack: 140f, defense: 68f,
                aggroRange: 22f, leashRange: 54f, respawnSeconds: DefaultRespawnSeconds,
                primaryHex: "#FF5733", secondaryHex: "#A87B28",
                nameBr: "Titã Carmesim da Forja", nameEn: "Crimson Forge Titan",
                titleBr: "COLOSSO DE ESCÓRIA VIVA", titleEn: "COLOSSUS OF LIVING SLAG",
                BuildSkill(IdTitaCarmesim, 0,
                    "Punho de Magma", "Magma Fist",
                    "Golpeia o piso vulcânico com o braço incandescente, abrindo uma onda abrasadora radial.",
                    "Smashes the volcanic floor with an incandescent fist, unleashing a searing shockwave.",
                    "Salte ou recue do círculo laranja quando o punho brilhar em brasa branca.",
                    "Jump or step outside the orange circle as the fist glows white-hot.",
                    DriveBossDeliveryKind.SlamRing, DriveBossAnimKind.Attack,
                    StatusEffectType.Burn, 4.5f, 1.05f, 7.0f, 9.5f, 1.40f, 0f, false,
                    "#FF5733", "#A87B28", 1),
                BuildSkill(IdTitaCarmesim, 1,
                    "Sopro de Escória", "Slag Breath",
                    "Expira um cone espesso de cinza fervente e faíscas metálicas que carboniza a armadura.",
                    "Exhales a broad cone of boiling ash and metallic sparks that chars enemy armor.",
                    "Mova-se para os flancos assim que a fornalha torácica abrir.",
                    "Circle to either flank the moment his furnace chest plates flare open.",
                    DriveBossDeliveryKind.FrontalCone, DriveBossAnimKind.CastMagic,
                    StatusEffectType.Burn, 5.0f, 1.25f, 10.0f, 15.0f, 1.50f, 0f, false,
                    "#FF5733", "#A87B28", 1),
                BuildSkill(IdTitaCarmesim, 2,
                    "Couraça de Obsidiana", "Obsidian Carapace",
                    "Resfria a lava externa em placas negras, erguendo uma barreira densa de proteção.",
                    "Hardens outer magma into black obsidian plates, raising a heavy defensive ward.",
                    "Concentre quebras de guarda ou reserve explosões para depois da barreira cair.",
                    "Apply guard-break pressure or hold burst damage until the barrier fades.",
                    DriveBossDeliveryKind.WardBarrier, DriveBossAnimKind.Defend,
                    StatusEffectType.Protect, 6.0f, 1.00f, 16.0f, 22.0f, 0f, 0.28f, false,
                    "#FF5733", "#A87B28", 2),
                BuildSkill(IdTitaCarmesim, 3,
                    "Pilar Vulcânico", "Volcanic Pillar",
                    "Invoca erupções de meteoro e colunas de magma sobre a posição marcada do alvo.",
                    "Calls down meteoric eruptions and towering magma columns onto targeted ground.",
                    "Não permaneça parado nos marcadores ígneos que pulsam sob seus pés.",
                    "Keep moving out of the pulsing fiery target zones beneath your feet.",
                    DriveBossDeliveryKind.MeteorDrop, DriveBossAnimKind.Skill,
                    StatusEffectType.Burn, 6.0f, 1.80f, 19.5f, 21.0f, 2.40f, 0f, false,
                    "#FF5733", "#A87B28", 2),
                BuildSkill(IdTitaCarmesim, 4,
                    "Chicote de Escória Fundida", "Molten Slag Tail-Whip",
                    "Varre a retaguarda em arco de 220 graus com a cauda e abre três trilhas retas de lava persistente.",
                    "Sweeps behind in a 220-degree tail arc and carves three lingering straight trails of lava.",
                    "Evite permanecer atrás da cauda após o sopro e passe entre as trilhas retas incandescentes.",
                    "Avoid lingering behind the tail after the breath and cross between the straight magma tracks.",
                    DriveBossDeliveryKind.FrontalCone, DriveBossAnimKind.Attack,
                    StatusEffectType.Burn, 5.0f, 1.35f, 14.0f, 12.5f, 1.70f, 0f, false,
                    "#FF5733", "#A87B28", 2),
                BuildSkill(IdTitaCarmesim, 5,
                    "Fornalha do Núcleo Aberto", "Open-Core Furnace Reckoning",
                    "Escancara a fornalha inundando o piso em magma, salvo três bolsões de obsidiana fria sob linhas varredoras.",
                    "Flings open his furnace to flood the floor with magma, leaving three cooled obsidian pockets under sweeping lines.",
                    "Abrigue-se nos bolsões frios de obsidiana e salte cada linha reta de magma que cruzar a plataforma.",
                    "Shelter inside the cooled obsidian pockets and jump each straight magma line crossing the pad.",
                    DriveBossDeliveryKind.MeteorDrop, DriveBossAnimKind.Skill,
                    StatusEffectType.Burn, 6.0f, 3.00f, 27.0f, 24.0f, 2.85f, 0f, true,
                    "#FF5733", "#A87B28", 2, 0.75f, "SafePocketCircles"));

            // 112 — Comandante da Fenda Sombria (Fenda dos Destroços, Lv 82)
            Register(
                id: IdComandanteFenda, zipNumber: 112, phase: DriveBossPhaseId.FendaDestrocos,
                level: 82, isPhaseFinalBoss: false, rig: DriveBossRigArchetype.Biped,
                scaleMeters: 4.8f, maxHp: 52000f, attack: 430f, defense: 185f,
                aggroRange: 25f, leashRange: 60f, respawnSeconds: DefaultRespawnSeconds,
                primaryHex: "#22E3FF", secondaryHex: "#1D3557",
                nameBr: "Comandante da Fenda Sombria", nameEn: "Shadow Rift Commander",
                titleBr: "ESTRATEGISTA DO VÁCUO", titleEn: "VOID TACTICIAN",
                BuildSkill(IdComandanteFenda, 0,
                    "Corte Duplo de Plasma", "Twin Plasma Cleave",
                    "Desfere dois arcos cruzados de plasma azul que rompem escudos e marcam o alvo.",
                    "Delivers twin crossed blue plasma arcs that shred shields and expose armor.",
                    "Recue da faixa frontal logo após o primeiro lampejo das lâminas.",
                    "Backstep out of the frontal arc immediately after the first blade flash.",
                    DriveBossDeliveryKind.FrontalCone, DriveBossAnimKind.Attack,
                    StatusEffectType.Pressagio, 5.0f, 1.00f, 7.0f, 11.0f, 1.45f, 0f, false,
                    "#22E3FF", "#1D3557", 1),
                BuildSkill(IdComandanteFenda, 1,
                    "Passo Espectral", "Spectral Step",
                    "Atravessa uma microfenda para reaparecer junto ao alvo com estocada desacelerante.",
                    "Blinks through a micro-rift to strike beside his target with a slowing thrust.",
                    "Guarde esquiva para o instante em que a silhueta se fragmentar em ciano.",
                    "Save your dodge for the instant his silhouette fractures into cyan static.",
                    DriveBossDeliveryKind.GapCloseStrike, DriveBossAnimKind.Attack,
                    StatusEffectType.Slow, 4.0f, 0.95f, 10.5f, 19.0f, 1.50f, 0f, false,
                    "#22E3FF", "#1D3557", 1),
                BuildSkill(IdComandanteFenda, 2,
                    "Mira Tática do Visor", "Tactical Visor Lock",
                    "Alinha o visor óptico e dispara um feixe perfurante que trava funções motoras.",
                    "Locks his tactical visor and fires a piercing beam that jams motor servos.",
                    "Use pilares ou saia do feixe estreito antes do disparo final do visor.",
                    "Break line of sight or sidestep the narrow lock beam before discharge.",
                    DriveBossDeliveryKind.LineBeam, DriveBossAnimKind.CastMagic,
                    StatusEffectType.Disable, 3.0f, 1.35f, 13.0f, 24.0f, 1.65f, 0f, false,
                    "#22E3FF", "#1D3557", 2),
                BuildSkill(IdComandanteFenda, 3,
                    "Ruptura Orbital", "Orbital Breach",
                    "Sinaliza coordenadas de artilharia do vazio, derrubando uma chuva energética devastadora.",
                    "Designates void artillery coordinates, dropping a devastating orbital barrage.",
                    "Abandone o epicentro luminoso assim que as marcas orbitais convergiram.",
                    "Clear the glowing epicenter the moment the orbital markers converge.",
                    DriveBossDeliveryKind.MeteorDrop, DriveBossAnimKind.Skill,
                    StatusEffectType.Stun, 2.0f, 1.85f, 21.0f, 24.0f, 2.55f, 0f, false,
                    "#22E3FF", "#1D3557", 2),
                BuildSkill(IdComandanteFenda, 4,
                    "Grade de Interdição Quântica", "Quantum Interdiction Grid",
                    "Crava microbalizas que esticam quatro feixes cruzados em grade e giram 45 graus antes de detonar.",
                    "Plants micro-beacons that stretch four crossed beams into a grid rotating 45 degrees before detonation.",
                    "Acompanhe a rotação dentro de uma célula vazia e nunca cruze as linhas durante o flash branco.",
                    "Rotate inside an empty cell and never cross the beam lines during the white flash.",
                    DriveBossDeliveryKind.LineBeam, DriveBossAnimKind.CastMagic,
                    StatusEffectType.Disable, 2.5f, 1.40f, 15.0f, 25.0f, 1.70f, 0f, false,
                    "#22E3FF", "#1D3557", 2),
                BuildSkill(IdComandanteFenda, 5,
                    "Sentença da Malha Estelar", "Star-Mesh Execution",
                    "Aciona oito feixes orbitais retos em duas rajadas alternadas e finaliza com um corte diagonal em X no centro.",
                    "Fires eight sequential straight orbital beams in two alternating salvos ending in a center X sweep.",
                    "Alterne rapidamente entre os dois bolsões seguros luminosos e evite o centro no terceiro pulso.",
                    "Move briskly between the two glowing safe pockets and clear the center on the final pulse.",
                    DriveBossDeliveryKind.LineBeam, DriveBossAnimKind.Skill,
                    StatusEffectType.Disable, 3.0f, 3.10f, 29.0f, 28.0f, 2.95f, 0f, true,
                    "#22E3FF", "#1D3557", 2, 0.84f, "SweepingStraightLines"));

            // 113 — Vanguarda Bicéfala do Eclipse (Eclipse Perpétuo, Lv 88)
            Register(
                id: IdVanguardaBicefala, zipNumber: 113, phase: DriveBossPhaseId.EclipsePerpetuo,
                level: 88, isPhaseFinalBoss: false, rig: DriveBossRigArchetype.BipedFourArmTail,
                scaleMeters: 5.2f, maxHp: 64000f, attack: 510f, defense: 215f,
                aggroRange: 26f, leashRange: 64f, respawnSeconds: DefaultRespawnSeconds,
                primaryHex: "#F5B841", secondaryHex: "#9B4DFF",
                nameBr: "Vanguarda Bicéfala do Eclipse", nameEn: "Bicephalous Eclipse Vanguard",
                titleBr: "DUALIDADE SOL E PENUMBRA", titleEn: "DUALITY OF SUN AND PENUMBRA",
                BuildSkill(IdVanguardaBicefala, 0,
                    "Punho Solar Dourado", "Golden Solar Fist",
                    "Os braços solares golpeiam o chão gerando um anel radiante que incendeia o perímetro.",
                    "His solar arms slam the ground, unleashing a radiant ring that ignites the area.",
                    "Saia da coroa dourada antes da explosão térmica dos punhos gêmeos.",
                    "Escape the golden corona ring before the twin fists detonate.",
                    DriveBossDeliveryKind.SlamRing, DriveBossAnimKind.Attack,
                    StatusEffectType.Burn, 5.0f, 1.10f, 7.5f, 11.0f, 1.45f, 0f, false,
                    "#F5B841", "#9B4DFF", 1),
                BuildSkill(IdVanguardaBicefala, 1,
                    "Garra do Vazio", "Void Claw",
                    "O lado umbral avança em investida abrupta e rasga a área, silenciando conjurações.",
                    "His umbral side lunges abruptly and tears through space, silencing spellcasters.",
                    "Não canalize habilidades longas quando a cabeça violeta fixar o olhar.",
                    "Avoid long casts when the violet head locks its gaze onto you.",
                    DriveBossDeliveryKind.GapCloseStrike, DriveBossAnimKind.Attack,
                    StatusEffectType.Silence, 3.5f, 1.00f, 11.0f, 18.0f, 1.50f, 0f, false,
                    "#9B4DFF", "#F5B841", 1),
                BuildSkill(IdVanguardaBicefala, 2,
                    "Égide Yin-Yang", "Yin-Yang Aegis",
                    "Entrelaça luz e sombra em órbita protetora, erguendo escudo arcano contra magia.",
                    "Intertwines light and shadow into an orbiting ward that blunts arcane strikes.",
                    "Alterne ataques físicos rápidos enquanto o selo yin-yang estiver ativo.",
                    "Switch to fast physical pressure while the yin-yang seal holds.",
                    DriveBossDeliveryKind.WardBarrier, DriveBossAnimKind.Defend,
                    StatusEffectType.Shell, 6.0f, 1.05f, 16.5f, 24.0f, 0f, 0.30f, false,
                    "#F5B841", "#9B4DFF", 2),
                BuildSkill(IdVanguardaBicefala, 3,
                    "Feixe do Eclipse Total", "Total Eclipse Beam",
                    "As duas cabeças alinham polaridades opostas e disparam um raio ouro-violeta fatal.",
                    "Both heads align opposing polarities to unleash a fatal gold-and-violet beam.",
                    "Corra lateralmente assim que os dois núcleos começarem a fundir no peito.",
                    "Sprint laterally the moment both chest cores begin to fuse.",
                    DriveBossDeliveryKind.LineBeam, DriveBossAnimKind.Skill,
                    StatusEffectType.Doom, 6.0f, 1.95f, 22.0f, 26.0f, 2.65f, 0f, false,
                    "#F5B841", "#9B4DFF", 2),
                BuildSkill(IdVanguardaBicefala, 4,
                    "Colisão de Polaridades", "Polarity Collision",
                    "Expande anéis solares dourados enquanto crescentes violetas fecham de fora para dentro sobre a arena.",
                    "Expands golden solar rings while violet umbral crescents close inward across the arena.",
                    "Permaneça na faixa neutra onde o ouro e o violeta se anulam para evitar o silenciamento.",
                    "Stand along the neutral seam where gold and violet cancel out to avoid silence.",
                    DriveBossDeliveryKind.RadialNova, DriveBossAnimKind.CastMagic,
                    StatusEffectType.Silence, 3.0f, 1.50f, 16.0f, 20.0f, 1.75f, 0f, false,
                    "#F5B841", "#9B4DFF", 2),
                BuildSkill(IdVanguardaBicefala, 5,
                    "Coroa da Meia-Noite Dividida", "Split-Midnight Corona",
                    "Alterna oito feixes radiais de 360 graus entre sol dourado e penumbra violeta ao redor de dois bolsões neutros.",
                    "Alternates eight 360-degree radial beams between solar gold and umbral violet around two neutral pockets.",
                    "Corra aos bolsões neutros de crepúsculo ou rotacione 45 graus no compasso sol-penumbra.",
                    "Dash into the neutral twilight pockets or step 45 degrees in rhythm with sun-and-shadow pulses.",
                    DriveBossDeliveryKind.RadialNova, DriveBossAnimKind.Skill,
                    StatusEffectType.Doom, 6.0f, 3.40f, 30.0f, 28.0f, 3.05f, 0f, true,
                    "#F5B841", "#9B4DFF", 2, 0.88f, "ClockRays360"));

            // 114 — Arauto Rúnico de ANU (Coração de ANU, Lv 95)
            Register(
                id: IdArautoRunico, zipNumber: 114, phase: DriveBossPhaseId.CoracaoAnu,
                level: 95, isPhaseFinalBoss: false, rig: DriveBossRigArchetype.BipedTail,
                scaleMeters: 5.0f, maxHp: 80000f, attack: 605f, defense: 255f,
                aggroRange: 27f, leashRange: 64f, respawnSeconds: DefaultRespawnSeconds,
                primaryHex: "#A855F7", secondaryHex: "#C99A3B",
                nameBr: "Arauto Rúnico de ANU", nameEn: "Runic Herald of ANU",
                titleBr: "ARQUIVISTA DOS SELOS VIVOS", titleEn: "ARCHIVIST OF LIVING SEALS",
                BuildSkill(IdArautoRunico, 0,
                    "Agulhas Rúnicas", "Runic Needles",
                    "Projeta uma saraivada linear de estacas arcanas douradas que cortam conjurações.",
                    "Projects a linear volley of golden arcane stakes that sever enemy spellcasting.",
                    "Quebre a linha reta quando as runas verticais acenderem à frente dele.",
                    "Break the straight line when vertical runes flare ahead of him.",
                    DriveBossDeliveryKind.LineBeam, DriveBossAnimKind.CastMagic,
                    StatusEffectType.Silence, 3.5f, 1.15f, 8.0f, 22.0f, 1.45f, 0f, false,
                    "#A855F7", "#C99A3B", 1),
                BuildSkill(IdArautoRunico, 1,
                    "Glifo Explosivo", "Explosive Glyph",
                    "Grava um selo violeta sob o alvo que detona em anel deixando fraqueza de Presságio.",
                    "Inscribes a violet seal under the foe that erupts in a ring inflicting Omen.",
                    "Deixe o círculo rúnico assim que o contorno dourado fechar por completo.",
                    "Leave the runic circle before the outer gold contour seals shut.",
                    DriveBossDeliveryKind.SlamRing, DriveBossAnimKind.CastMagic,
                    StatusEffectType.Pressagio, 5.5f, 1.25f, 11.0f, 16.0f, 1.60f, 0f, false,
                    "#A855F7", "#C99A3B", 1),
                BuildSkill(IdArautoRunico, 2,
                    "Véu de Névoa Arcana", "Arcane Mist Veil",
                    "Envolve o manto em neblina espelhada que eleva barreira e reflete feitiços.",
                    "Wraps his mantle in mirrored mist, raising a ward capable of reflecting spells.",
                    "Interrompa o uso de magias pesadas enquanto o véu espelhado brilhar.",
                    "Hold heavy magic casts while the mirrored veil shimmers.",
                    DriveBossDeliveryKind.WardBarrier, DriveBossAnimKind.Defend,
                    StatusEffectType.Reflect, 5.0f, 1.05f, 17.0f, 24.0f, 0f, 0.26f, false,
                    "#A855F7", "#C99A3B", 2),
                BuildSkill(IdArautoRunico, 3,
                    "Obelisco de Correntes", "Obelisk of Chains",
                    "Ergue um obelisco arcano irradiando grilhões de energia que imobilizam em área.",
                    "Raises an arcane obelisk radiating energy chains that bind everyone in range.",
                    "Rompa o alcance da nova assim que o primeiro elo dourado surgir no solo.",
                    "Clear the nova radius as soon as the first gold chain surfaces.",
                    DriveBossDeliveryKind.RadialNova, DriveBossAnimKind.Skill,
                    StatusEffectType.Immobilize, 4.0f, 1.85f, 21.5f, 17.0f, 2.55f, 0f, false,
                    "#A855F7", "#C99A3B", 2),
                BuildSkill(IdArautoRunico, 4,
                    "Tesselação do Selo Vivo", "Living Seal Tessellation",
                    "Projeta cinco corredores rúnicos retos em sequência numerada que detonam em ordem de um a cinco.",
                    "Projects five straight runic corridors in numbered order that detonate sequentially from one to five.",
                    "Atravesse para o corredor um logo após a primeira explosão enquanto os demais ainda detonam.",
                    "Cross into corridor one right after it bursts while corridors two through five finish firing.",
                    DriveBossDeliveryKind.LineBeam, DriveBossAnimKind.CastMagic,
                    StatusEffectType.Silence, 3.5f, 1.40f, 15.0f, 23.0f, 1.75f, 0f, false,
                    "#A855F7", "#C99A3B", 2),
                BuildSkill(IdArautoRunico, 5,
                    "Decreto do Arquivo Proibido", "Forbidden Archive Decree",
                    "Traça uma estrela de seis feixes a 360 graus em pulsos intermitentes antes de implodir fora do glifo dourado.",
                    "Draws a six-ray 360-degree star in pulsing waves before imploding everything outside the golden glyph.",
                    "Acompanhe os três saltos horários do bolsão dourado sem atravessar os feixes acesos.",
                    "Follow the three clockwise hops of the golden glyph pocket without clipping lit beams.",
                    DriveBossDeliveryKind.RadialNova, DriveBossAnimKind.Skill,
                    StatusEffectType.Silence, 4.0f, 3.50f, 30.0f, 28.0f, 3.05f, 0f, true,
                    "#A855F7", "#C99A3B", 2, 0.88f, "ClockRays360"));

            // 115 — Senhor Dracônico Áureo (Coração de ANU, Lv 96)
            Register(
                id: IdSenhorDraconico, zipNumber: 115, phase: DriveBossPhaseId.CoracaoAnu,
                level: 96, isPhaseFinalBoss: false, rig: DriveBossRigArchetype.BipedTail,
                scaleMeters: 5.4f, maxHp: 85000f, attack: 635f, defense: 268f,
                aggroRange: 27f, leashRange: 66f, respawnSeconds: DefaultRespawnSeconds,
                primaryHex: "#E0B14A", secondaryHex: "#5B3E8C",
                nameBr: "Senhor Dracônico Áureo", nameEn: "Gilded Draconic Lord",
                titleBr: "CAMPEÃO DA LÂMINA SOBERANA", titleEn: "CHAMPION OF THE SOVEREIGN BLADE",
                BuildSkill(IdSenhorDraconico, 0,
                    "Chicote de Cauda Áurea", "Golden Tail Lash",
                    "Varre o chão com a cauda blindada em anel de choque que atordoa os desavisados.",
                    "Sweeps his armored tail across the floor in a shock ring that stuns foes.",
                    "Afaste-se antes do giro de quadril completar a rotação.",
                    "Step back before his hip twist completes the full sweep.",
                    DriveBossDeliveryKind.SlamRing, DriveBossAnimKind.Attack,
                    StatusEffectType.Stun, 1.5f, 1.05f, 7.5f, 11.5f, 1.50f, 0f, false,
                    "#E0B14A", "#5B3E8C", 1),
                BuildSkill(IdSenhorDraconico, 1,
                    "Rugido Dracônico", "Draconic Roar",
                    "Lança um cone de ondas sonoras douradas e violetas capaz de desorientar o grupo.",
                    "Unleashes a roaring cone of gold-and-violet shockwaves that disorient targets.",
                    "Posicione-se fora do arco frontal quando ele erguer a mandíbula.",
                    "Move out of the frontal arc whenever he lifts his horned jaw.",
                    DriveBossDeliveryKind.FrontalCone, DriveBossAnimKind.CastMagic,
                    StatusEffectType.Confuse, 3.5f, 1.25f, 11.5f, 17.0f, 1.55f, 0f, false,
                    "#E0B14A", "#5B3E8C", 1),
                BuildSkill(IdSenhorDraconico, 2,
                    "Bastião Escamado", "Scaled Bastion",
                    "Sobrepõe escamas de ouro e éter formando uma muralha resistente de barreira.",
                    "Overlaps golden ether scales into a formidable defensive bastion ward.",
                    "Preserve habilidades de impacto para o fim da duração do bastião.",
                    "Save burst abilities until the scaled bastion fades down.",
                    DriveBossDeliveryKind.WardBarrier, DriveBossAnimKind.Defend,
                    StatusEffectType.Protect, 6.0f, 1.05f, 16.5f, 24.0f, 0f, 0.32f, false,
                    "#E0B14A", "#5B3E8C", 2),
                BuildSkill(IdSenhorDraconico, 3,
                    "Meteoro da Lâmina Soberana", "Sovereign Blade Meteor",
                    "Desaba energia soberana em forma de espada celestial que incendeia toda a arena.",
                    "Calls down a celestial blade meteor that ignites the target impact zone.",
                    "Corra para as bordas do marcador imperial antes da lâmina tocar o chão.",
                    "Dash to the edge of the imperial marker before the blade strikes.",
                    DriveBossDeliveryKind.MeteorDrop, DriveBossAnimKind.Skill,
                    StatusEffectType.Burn, 5.5f, 1.90f, 21.0f, 23.0f, 2.65f, 0f, false,
                    "#E0B14A", "#5B3E8C", 2),
                BuildSkill(IdSenhorDraconico, 4,
                    "Fúria da Mandíbula Blindada", "Armored Jaw Tempest",
                    "Emenda um arco curto de cauda com investida frontal que risca duas trilhas paralelas de fogo dourado.",
                    "Chains a tight tail sweep into a frontal lunge that sears two parallel lanes of golden flame.",
                    "Mova-se para o flanco externo fora da faixa central assim que a cauda encerrar o giro.",
                    "Step to the outer flank clear of the central lane once the tail sweep completes.",
                    DriveBossDeliveryKind.GapCloseStrike, DriveBossAnimKind.Attack,
                    StatusEffectType.Burn, 4.0f, 1.30f, 14.0f, 19.0f, 1.80f, 0f, false,
                    "#E0B14A", "#5B3E8C", 2),
                BuildSkill(IdSenhorDraconico, 5,
                    "Juízo das Escamas Imperiais", "Imperial Scale Judgement",
                    "Crava espadas celestiais que varrem centro, flancos e cruz diagonal ao redor de dois bolsões dourados seguros.",
                    "Drives celestial blades sweeping center, flanks, and a diagonal cross around two safe golden pockets.",
                    "Saia do centro na onda um, volte ao meio na onda dois e abrigue-se nos bolsões antes da cruz final.",
                    "Clear the center on wave one, regroup mid on wave two, and enter a pocket before the final cross.",
                    DriveBossDeliveryKind.LineBeam, DriveBossAnimKind.Skill,
                    StatusEffectType.Burn, 6.0f, 3.30f, 30.0f, 28.0f, 3.15f, 0f, true,
                    "#E0B14A", "#5B3E8C", 2, 0.90f, "SweepingStraightLines"));

            // 116 — Lobo Astral do Eclipse (Eclipse Perpétuo, Lv 85)
            Register(
                id: IdLoboAstral, zipNumber: 116, phase: DriveBossPhaseId.EclipsePerpetuo,
                level: 85, isPhaseFinalBoss: false, rig: DriveBossRigArchetype.Quadruped,
                scaleMeters: 3.6f, maxHp: 56000f, attack: 465f, defense: 195f,
                aggroRange: 28f, leashRange: 66f, respawnSeconds: DefaultRespawnSeconds,
                primaryHex: "#6366F1", secondaryHex: "#C59B43",
                nameBr: "Lobo Astral do Eclipse", nameEn: "Astral Eclipse Wolf",
                titleBr: "PREDADOR DAS CONSTELAÇÕES", titleEn: "STALKER OF CONSTELLATIONS",
                BuildSkill(IdLoboAstral, 0,
                    "Presas Estelares", "Starlight Fangs",
                    "Arremete em bote ágil cravando presas cósmicas que corroem a vitalidade.",
                    "Lunges swiftly with cosmic fangs that tear defenses and poison vital systems.",
                    "Esquive lateralmente quando as patas traseiras se agacharem.",
                    "Dodge sideways once his hind legs coil low to the ground.",
                    DriveBossDeliveryKind.GapCloseStrike, DriveBossAnimKind.Attack,
                    StatusEffectType.Poison, 5.0f, 0.90f, 7.0f, 18.0f, 1.45f, 0f, false,
                    "#6366F1", "#C59B43", 1),
                BuildSkill(IdLoboAstral, 1,
                    "Salto Meteórico", "Meteoric Leap",
                    "Salta alto sob a luz astral e cai sobre o alvo com anel de choque atordoante.",
                    "Vaults high beneath astral light and crashes down in a stunning shock ring.",
                    "Afaste-se da sombra circular assim que ele deixar o solo.",
                    "Move away from the circular shadow the instant he leaves the ground.",
                    DriveBossDeliveryKind.SlamRing, DriveBossAnimKind.Attack,
                    StatusEffectType.Stun, 1.5f, 1.15f, 10.0f, 14.5f, 1.55f, 0f, false,
                    "#6366F1", "#C59B43", 1),
                BuildSkill(IdLoboAstral, 2,
                    "Uivo do Eclipse", "Eclipse Howl",
                    "Emite um uivo estelar em onda radial que incendeia seu instinto de fúria.",
                    "Unleashes a radial starlight howl that whips his instincts into a frenzy.",
                    "Recue da aura índigo e prepare defesa após o uivo cessar.",
                    "Back away from the indigo aura and brace right after the howl peaks.",
                    DriveBossDeliveryKind.RadialNova, DriveBossAnimKind.CastMagic,
                    StatusEffectType.Berserk, 5.0f, 1.35f, 15.0f, 16.0f, 1.40f, 0f, false,
                    "#6366F1", "#C59B43", 2),
                BuildSkill(IdLoboAstral, 3,
                    "Matilha Nebular", "Nebular Pack",
                    "Invoca ecos espectrais da matilha astral que cercam a arena e marcam fraqueza.",
                    "Summons spectral astral pack echoes that surge across the arena inflicting Omen.",
                    "Mantenha movimento circular constante durante o pulso nebular.",
                    "Maintain continuous circular strafing throughout the nebular pulse.",
                    DriveBossDeliveryKind.SummonPulse, DriveBossAnimKind.Skill,
                    StatusEffectType.Pressagio, 6.0f, 1.80f, 22.0f, 24.0f, 2.45f, 0f, false,
                    "#6366F1", "#C59B43", 2),
                BuildSkill(IdLoboAstral, 4,
                    "Rastro de Constelações", "Constellation Trail",
                    "Executa três investidas rápidas ligando vértices estelares em triângulo que prende e detona quem ficar dentro.",
                    "Performs three swift dashes linking starlight vertices into a triangle that traps and blasts anyone inside.",
                    "Posicione-se fora do triângulo luminoso antes que o terceiro vértice toque o chão.",
                    "Step outside the glowing triangle before the third dash vertex strikes the ground.",
                    DriveBossDeliveryKind.GapCloseStrike, DriveBossAnimKind.Attack,
                    StatusEffectType.Immobilize, 2.8f, 1.25f, 14.0f, 22.0f, 1.65f, 0f, false,
                    "#6366F1", "#C59B43", 2),
                BuildSkill(IdLoboAstral, 5,
                    "Eclipse da Alcateia Eterna", "Eternal Pack Eclipse",
                    "Alinha doze lobos espectrais a 360 graus disparando feixes em ondas pares, ímpares e espiral fechando.",
                    "Lines twelve spectral wolves around 360 degrees firing beams in even, odd, and closing spiral waves.",
                    "Refugie-se nos dois bolsões circulares âmbar ou acompanhe a alternância par e ímpar dos feixes.",
                    "Shelter inside the two amber circular pockets or weave with the even-and-odd beam cadence.",
                    DriveBossDeliveryKind.SummonPulse, DriveBossAnimKind.Skill,
                    StatusEffectType.Pressagio, 6.0f, 2.90f, 28.0f, 28.0f, 2.95f, 0f, true,
                    "#6366F1", "#C59B43", 2, 0.82f, "ClockRays360"));

            // 117 — Colosso de Ametista do Vazio (Miragem de Vidro, Lv 65)
            Register(
                id: IdColossoAmetista, zipNumber: 117, phase: DriveBossPhaseId.MiragemDeVidro,
                level: 65, isPhaseFinalBoss: false, rig: DriveBossRigArchetype.Crustacean,
                scaleMeters: 5.2f, maxHp: 34000f, attack: 290f, defense: 130f,
                aggroRange: 23f, leashRange: 56f, respawnSeconds: DefaultRespawnSeconds,
                primaryHex: "#9F5BFF", secondaryHex: "#4A3F6B",
                nameBr: "Colosso de Ametista do Vazio", nameEn: "Void Amethyst Colossus",
                titleBr: "BASTIÃO DO GEODE PARTIDO", titleEn: "BASTION OF THE SPLIT GEODE",
                BuildSkill(IdColossoAmetista, 0,
                    "Foices de Ametista", "Amethyst Scythes",
                    "Fecha as pinças cristalinas em arco frontal que perfura e expõe a guarda.",
                    "Scythes forward with twin crystal claws in a frontal cleave that exposes guard.",
                    "Deslize para trás da carapaça antes das garras se fecharem.",
                    "Slip behind the carapace rim before the twin claws snap shut.",
                    DriveBossDeliveryKind.FrontalCone, DriveBossAnimKind.Attack,
                    StatusEffectType.Pressagio, 5.0f, 1.05f, 7.5f, 11.0f, 1.45f, 0f, false,
                    "#9F5BFF", "#4A3F6B", 1),
                BuildSkill(IdColossoAmetista, 1,
                    "Erupção de Cristais", "Crystal Eruption",
                    "Crava as patas no vidro e faz brotar estalagmites violetas que prendem os pés.",
                    "Stabs the glass floor, erupting jagged violet spires that anchor enemy movement.",
                    "Abandone o anel púrpura antes que as pontas de ametista perfurem o chão.",
                    "Evacuate the purple ring before amethyst spires breach the floor.",
                    DriveBossDeliveryKind.SlamRing, DriveBossAnimKind.CastMagic,
                    StatusEffectType.Immobilize, 3.5f, 1.25f, 10.5f, 14.0f, 1.55f, 0f, false,
                    "#9F5BFF", "#4A3F6B", 1),
                BuildSkill(IdColossoAmetista, 2,
                    "Carapaça Geode", "Geode Shell",
                    "Recolhe as lâminas e cristaliza uma camada espessa de proteção mineral.",
                    "Tucks his blades inward and crystallizes a thick protective geode barrier.",
                    "Quebre a barreira com dano contínuo ou recupere fôlego enquanto durar.",
                    "Chip the shell with steady strikes or reset positioning while active.",
                    DriveBossDeliveryKind.WardBarrier, DriveBossAnimKind.Defend,
                    StatusEffectType.Protect, 6.0f, 1.00f, 16.5f, 22.0f, 0f, 0.34f, false,
                    "#9F5BFF", "#4A3F6B", 2),
                BuildSkill(IdColossoAmetista, 3,
                    "Nova de Ametista", "Amethyst Nova",
                    "Sobrecarga o núcleo do geode em uma detonação radial que petrifica os atingidos.",
                    "Overloads the geode core in a radial blast that petrifies anyone caught inside.",
                    "Corra para o limite externo quando os cristais dorsais vibrarem em branco.",
                    "Run to the outer rim once the dorsal crystals vibrate bright white.",
                    DriveBossDeliveryKind.RadialNova, DriveBossAnimKind.Skill,
                    StatusEffectType.Petrify, 2.5f, 1.90f, 21.0f, 16.5f, 2.50f, 0f, false,
                    "#9F5BFF", "#4A3F6B", 2),
                BuildSkill(IdColossoAmetista, 4,
                    "Guilhotina de Seis Patas", "Six-Leg Scythe Guillotine",
                    "Bate as seis patas em sequência empurrando para o eixo e fecha ambas as foices em linha reta dupla.",
                    "Slams all six legs in sequence herding foes inward before snapping both scythes down a twin line.",
                    "Escape pela diagonal externa antes da terceira batida de pata fechar o corte duplo.",
                    "Escape along the outer diagonal before the third leg slam seals the twin scythe cut.",
                    DriveBossDeliveryKind.FrontalCone, DriveBossAnimKind.Attack,
                    StatusEffectType.Petrify, 2.0f, 1.45f, 15.0f, 19.0f, 1.75f, 0f, false,
                    "#9F5BFF", "#4A3F6B", 2),
                BuildSkill(IdColossoAmetista, 5,
                    "Fratura do Geode Primordial", "Primordial Geode Fracture",
                    "Estilhaça o geode em anéis expansivos e espiras prismáticas, poupando três bolsões claros atrás dos cascos.",
                    "Shatters the geode in expanding shock rings and prism spires, sparing three clear pockets behind inert shells.",
                    "Corra para os três bolsões de vidro transparente e salte ou esquive a onda de cristal expansiva.",
                    "Shelter inside the three clear glass pockets and evade each expanding crystal shock ring.",
                    DriveBossDeliveryKind.RadialNova, DriveBossAnimKind.Skill,
                    StatusEffectType.Petrify, 3.0f, 3.20f, 30.0f, 28.0f, 2.90f, 0f, true,
                    "#9F5BFF", "#4A3F6B", 2, 0.80f, "ExpandingShockRings"));

            // 118 — Soberano Fraturado Malakor (Coração de ANU, Lv 100, Boss Final)
            Register(
                id: IdArquitetoSoberano, zipNumber: 118, phase: DriveBossPhaseId.CoracaoAnu,
                level: 100, isPhaseFinalBoss: true, rig: DriveBossRigArchetype.BipedFourArmRobed,
                scaleMeters: 6.0f, maxHp: 128000f, attack: 760f, defense: 320f,
                aggroRange: 30f, leashRange: 72f, respawnSeconds: DefaultRespawnSeconds,
                primaryHex: "#F4CE6A", secondaryHex: "#8B5CF6",
                nameBr: "Soberano Fraturado Malakor", nameEn: "Fractured Sovereign Malakor",
                titleBr: "ARQUITETO DO CORAÇÃO PARTIDO", titleEn: "ARCHITECT OF THE BROKEN HEART",
                BuildSkill(IdArquitetoSoberano, 0,
                    "Convergência Kintsugi", "Kintsugi Convergence",
                    "Canaliza fissuras de ouro nos quatro braços em um feixe duplo que corta a Sintonia.",
                    "Channels molten gold fractures across four arms into a beam that severs Attunement.",
                    "Desloque lateralmente quando as veias douradas do manto acenderem juntas.",
                    "Strafe aside when the golden mantle veins ignite in unison.",
                    DriveBossDeliveryKind.LineBeam, DriveBossAnimKind.CastMagic,
                    StatusEffectType.Atheist, 4.5f, 1.15f, 8.0f, 26.0f, 1.55f, 0f, false,
                    "#F4CE6A", "#8B5CF6", 1),
                BuildSkill(IdArquitetoSoberano, 1,
                    "Pulso da Coroa Partida", "Broken Crown Pulse",
                    "Libera uma onda majestosa da coroa partida que silencia e empurra invasores.",
                    "Emits a sovereign shockwave from his shattered crown that silences intruders.",
                    "Observe os estilhaços dourados levitarem e deixe o perímetro interno.",
                    "Watch golden crown shards levitate and clear the inner perimeter.",
                    DriveBossDeliveryKind.RadialNova, DriveBossAnimKind.CastMagic,
                    StatusEffectType.Silence, 4.0f, 1.30f, 11.5f, 16.5f, 1.65f, 0f, false,
                    "#8B5CF6", "#F4CE6A", 1),
                BuildSkill(IdArquitetoSoberano, 2,
                    "Véu de Porcelana", "Porcelain Veil",
                    "Recompõe sua armadura em porcelana celestial e ouro, ativando escudo refletor.",
                    "Restores his shell in celestial porcelain and gold, raising a reflecting ward.",
                    "Evite disparar ultimates mágicas enquanto o véu reflexivo estiver íntegro.",
                    "Hold magical ultimates while the porcelain reflection veil stands.",
                    DriveBossDeliveryKind.WardBarrier, DriveBossAnimKind.Defend,
                    StatusEffectType.Reflect, 5.5f, 1.10f, 18.0f, 28.0f, 0f, 0.35f, false,
                    "#F4CE6A", "#8B5CF6", 2),
                BuildSkill(IdArquitetoSoberano, 3,
                    "Colapso do Astrolábio", "Astrolabe Collapse",
                    "Desalinha os anéis celestiais e derruba uma singularidade áurea que impõe Sentença.",
                    "Breaks the celestial rings, crashing a gilded singularity that inflicts Doom.",
                    "Abandone o disco central imediatamente ao surgir a projeção do astrolábio.",
                    "Evacuate the central disc immediately when the astrolabe projection forms.",
                    DriveBossDeliveryKind.MeteorDrop, DriveBossAnimKind.Skill,
                    StatusEffectType.Doom, 7.0f, 2.05f, 23.0f, 28.0f, 2.85f, 0f, false,
                    "#F4CE6A", "#8B5CF6", 2),
                BuildSkill(IdArquitetoSoberano, 4,
                    "Sinfonia dos Quatro Braços", "Four-Arm Kintsugi Symphony",
                    "Fecha paredes de porcelana e ouro nos flancos enquanto o par inferior traça um X reto violeta no centro.",
                    "Closes porcelain-and-gold flank walls while his lower arms carve a straight violet X across center.",
                    "Desenhe uma curva em S entre a parede lateral dourada e a diagonal violeta oposta.",
                    "Trace an S-curve through the open lane between the golden flank wall and opposing violet line.",
                    DriveBossDeliveryKind.LineBeam, DriveBossAnimKind.CastMagic,
                    StatusEffectType.Atheist, 4.5f, 1.50f, 16.0f, 26.0f, 1.90f, 0f, false,
                    "#F4CE6A", "#8B5CF6", 2),
                BuildSkill(IdArquitetoSoberano, 5,
                    "Apoteose do Coração Partido", "Broken Heart Apotheosis",
                    "Encadeia dez feixes radiais, duas retas kintsugi varredoras e colapso total salvo um único santuário dourado.",
                    "Chains ten radial beams, two sweeping kintsugi lines, and total collapse sparing one golden sanctuary.",
                    "Sobreviva aos raios da onda um, cruze o vão da onda dois e alcance o único bolsão esmeralda-ouro.",
                    "Weave through wave one beams, cross wave two's gap, and reach the lone emerald-gold sanctuary.",
                    DriveBossDeliveryKind.MeteorDrop, DriveBossAnimKind.Skill,
                    StatusEffectType.Doom, 7.0f, 4.00f, 34.0f, 32.0f, 3.40f, 0f, true,
                    "#F4CE6A", "#8B5CF6", 2, 0.95f, "MultiBeatSequence"));

            // 119 — Titã Fraturado de ANU (Coração de ANU, Lv 98)
            Register(
                id: IdTitaFraturado, zipNumber: 119, phase: DriveBossPhaseId.CoracaoAnu,
                level: 98, isPhaseFinalBoss: false, rig: DriveBossRigArchetype.BipedTail,
                scaleMeters: 5.8f, maxHp: 94000f, attack: 680f, defense: 285f,
                aggroRange: 27f, leashRange: 66f, respawnSeconds: DefaultRespawnSeconds,
                primaryHex: "#C89232", secondaryHex: "#6E44A8",
                nameBr: "Titã Fraturado de ANU", nameEn: "Fractured Titan of ANU",
                titleBr: "COLOSSO DE OSSOS E BRONZE", titleEn: "COLOSSUS OF BONE AND BRONZE",
                BuildSkill(IdTitaFraturado, 0,
                    "Esmagamento Tectônico", "Tectonic Crush",
                    "Ergue os dois punhos de bronze e parte o terreno em uma onda circular massiva.",
                    "Raises twin bronze fists and fractures the earth in a massive shock ring.",
                    "Corra para fora da rachadura circular dourada antes do impacto.",
                    "Run outside the glowing golden fault ring before impact.",
                    DriveBossDeliveryKind.SlamRing, DriveBossAnimKind.Attack,
                    StatusEffectType.Stun, 1.8f, 1.20f, 8.0f, 12.0f, 1.55f, 0f, false,
                    "#C89232", "#6E44A8", 1),
                BuildSkill(IdTitaFraturado, 1,
                    "Fúria da Fenda Óssea", "Bone Rift Fury",
                    "Estoura energia roxa através das fissuras da ossada, desacelerando todos próximos.",
                    "Bursts violet energy from fractured ribs, slowing every combatant nearby.",
                    "Use o recuo rápido quando as costelas brilharem em violeta profundo.",
                    "Backstep briskly once the ribcage seams glow deep violet.",
                    DriveBossDeliveryKind.RadialNova, DriveBossAnimKind.CastMagic,
                    StatusEffectType.Slow, 5.0f, 1.30f, 11.5f, 15.0f, 1.60f, 0f, false,
                    "#6E44A8", "#C89232", 1),
                BuildSkill(IdTitaFraturado, 2,
                    "Costelas de Bronze", "Bronze Ribs",
                    "Trava a gaiola torácica metálica em postura defensiva e recompõe uma égide pesada.",
                    "Locks his metallic ribcage in guard stance and reinforces a heavy barrier.",
                    "Aproveite a janela para curar e reposicionar até a guarda abaixar.",
                    "Use the guard window to heal and reposition until the ribs reopen.",
                    DriveBossDeliveryKind.WardBarrier, DriveBossAnimKind.Defend,
                    StatusEffectType.Protect, 6.0f, 1.05f, 17.0f, 24.0f, 0f, 0.33f, false,
                    "#C89232", "#6E44A8", 2),
                BuildSkill(IdTitaFraturado, 3,
                    "Queda do Monólito", "Monolith Fall",
                    "Invoca um pilar colossal de rocha runada que cai e trava as ações dos sobreviventes.",
                    "Calls down a colossal runed monolith that crashes and disables survivors.",
                    "Desvie para fora da sombra retangular antes da pedra romper as nuvens.",
                    "Clear the expanding impact shadow before the monolith breaches.",
                    DriveBossDeliveryKind.MeteorDrop, DriveBossAnimKind.Skill,
                    StatusEffectType.Disable, 3.0f, 1.95f, 22.0f, 24.0f, 2.70f, 0f, false,
                    "#C89232", "#6E44A8", 2),
                BuildSkill(IdTitaFraturado, 4,
                    "Grilhões da Fenda Abissal", "Abyssal Shackle Slam",
                    "Gira as correntes de bronze abrindo duas faixas retas largas de onde brotam espinhos de ossada.",
                    "Swings his bronze shackles along two wide straight lanes that erupt with jagged bone spikes.",
                    "Avance para a brecha próxima ao quadril ou corra perpendicular às duas faixas de bronze.",
                    "Move into the gap beside his hip or sprint perpendicular to both bronze chain lanes.",
                    DriveBossDeliveryKind.LineBeam, DriveBossAnimKind.Attack,
                    StatusEffectType.Disable, 2.8f, 1.45f, 15.0f, 24.0f, 1.85f, 0f, false,
                    "#C89232", "#6E44A8", 2),
                BuildSkill(IdTitaFraturado, 5,
                    "Cataclismo dos Ossos Acorrentados", "Chained Bones Cataclysm",
                    "Afunda os punhos acorrentados gerando ondas sísmicas, correntes em tesoura e monólitos fora dos arcos.",
                    "Drives chained fists deep, sending shock rings, scissoring chains, and monoliths outside three rib arches.",
                    "Abrigue-se sob os arcos de costela violeta e migre ao próximo arco quando as ondas cruzarem.",
                    "Take cover beneath the violet rib arches and rotate to the next arch as shockwaves cross.",
                    DriveBossDeliveryKind.SlamRing, DriveBossAnimKind.Skill,
                    StatusEffectType.Disable, 3.0f, 3.40f, 31.0f, 28.0f, 3.20f, 0f, true,
                    "#C89232", "#6E44A8", 2, 0.92f, "ExpandingShockRings"));

            // 120 — Oráculo Psíquico de Opala (Miragem de Vidro, Lv 68)
            Register(
                id: IdOraculoOpala, zipNumber: 120, phase: DriveBossPhaseId.MiragemDeVidro,
                level: 68, isPhaseFinalBoss: false, rig: DriveBossRigArchetype.BipedTail,
                scaleMeters: 4.9f, maxHp: 37500f, attack: 315f, defense: 138f,
                aggroRange: 25f, leashRange: 58f, respawnSeconds: DefaultRespawnSeconds,
                primaryHex: "#C084FC", secondaryHex: "#E5D0B1",
                nameBr: "Oráculo Psíquico de Opala", nameEn: "Opal Psychic Oracle",
                titleBr: "VIDENTE DO PRISMA MENTAL", titleEn: "SEER OF THE MIND PRISM",
                BuildSkill(IdOraculoOpala, 0,
                    "Lança do Terceiro Olho", "Third-Eye Lance",
                    "Dispara um feixe linear de opala ofuscante direto da testa, cegando o alvo.",
                    "Fires a blinding opal beam straight from the forehead eye, dazzling foes.",
                    "Desloque para os lados assim que o terceiro olho concentrar luz clara.",
                    "Step sideways as the forehead eye gathers pale violet light.",
                    DriveBossDeliveryKind.LineBeam, DriveBossAnimKind.CastMagic,
                    StatusEffectType.Blind, 4.5f, 1.10f, 7.5f, 23.0f, 1.45f, 0f, false,
                    "#C084FC", "#E5D0B1", 1),
                BuildSkill(IdOraculoOpala, 1,
                    "Espelhos Hipnóticos", "Hypnotic Mirrors",
                    "Gira estilhaços iridescentes ao redor que refratam a mente e causam confusão.",
                    "Spins iridescent mirror shards around him that refract perception and confuse.",
                    "Mantenha distância segura enquanto os espelhos girarem em anel largo.",
                    "Keep clear distance while the mirror ring orbits widely.",
                    DriveBossDeliveryKind.RadialNova, DriveBossAnimKind.CastMagic,
                    StatusEffectType.Confuse, 4.0f, 1.25f, 11.5f, 15.5f, 1.55f, 0f, false,
                    "#C084FC", "#E5D0B1", 1),
                BuildSkill(IdOraculoOpala, 2,
                    "Domo de Refração", "Refraction Dome",
                    "Ergue uma cúpula de opala translúcida capaz de absorver dano e refletir magias.",
                    "Raises a translucent opal dome that absorbs impact and reflects spells.",
                    "Mude para ataques diretos leves ou aguarde o colapso do prisma.",
                    "Switch to light direct hits or wait out the prism dome.",
                    DriveBossDeliveryKind.WardBarrier, DriveBossAnimKind.Defend,
                    StatusEffectType.Reflect, 5.0f, 1.00f, 16.5f, 24.0f, 0f, 0.28f, false,
                    "#E5D0B1", "#C084FC", 2),
                BuildSkill(IdOraculoOpala, 3,
                    "Supernova do Prisma Mental", "Mind Prism Supernova",
                    "Concentra uma estrela psíquica sobre o campo que explode em sono profundo.",
                    "Condenses a psychic star overhead that bursts, inducing deep slumber.",
                    "Deixe a área opalina antes que as linhas prismáticas se cruzem no centro.",
                    "Leave the opal zone before the prism beams intersect at center.",
                    DriveBossDeliveryKind.MeteorDrop, DriveBossAnimKind.Skill,
                    StatusEffectType.Sleep, 3.5f, 1.85f, 21.0f, 23.0f, 2.55f, 0f, false,
                    "#C084FC", "#E5D0B1", 2),
                BuildSkill(IdOraculoOpala, 4,
                    "Refração dos Cinco Prismas", "Five-Prism Refraction",
                    "Ergue cinco espelhos na borda que rebatem o feixe do terceiro olho formando uma estrela de luz.",
                    "Raises five rim mirrors that bounce his third-eye beam into a sharp five-pointed star across the glass.",
                    "Leia as linhas tracejadas de ricochete e pare dentro do pentágono interno livre.",
                    "Read the dotted bounce lines and hold inside the clear inner pentagon.",
                    DriveBossDeliveryKind.LineBeam, DriveBossAnimKind.CastMagic,
                    StatusEffectType.Blind, 4.0f, 1.40f, 15.0f, 25.0f, 1.70f, 0f, false,
                    "#C084FC", "#E5D0B1", 2),
                BuildSkill(IdOraculoOpala, 5,
                    "Eclipse da Mente Espelhada", "Mirrored Mind Eclipse",
                    "Corta o campo em oito setores prismáticos com um único bolsão dourado real e duas miragens falsas.",
                    "Splits the field into eight prism sectors with one true solid gold pocket and two false mirages.",
                    "Entre apenas no círculo dourado de traço cheio e evite as duas miragens tracejadas em lavanda.",
                    "Enter only the solid-ring gold pocket and steer clear of the two dashed lavender mirages.",
                    DriveBossDeliveryKind.RadialNova, DriveBossAnimKind.Skill,
                    StatusEffectType.Sleep, 3.5f, 3.30f, 29.0f, 28.0f, 2.95f, 0f, true,
                    "#C084FC", "#E5D0B1", 2, 0.82f, "SafePocketCircles"));

            // 121 — Guardião Real do Tempo (Nó-Zero, Lv 44)
            Register(
                id: IdGuardiaoAureo, zipNumber: 121, phase: DriveBossPhaseId.NoZero,
                level: 44, isPhaseFinalBoss: false, rig: DriveBossRigArchetype.BipedTail,
                scaleMeters: 4.8f, maxHp: 21000f, attack: 185f, defense: 86f,
                aggroRange: 23f, leashRange: 56f, respawnSeconds: DefaultRespawnSeconds,
                primaryHex: "#D4AF37", secondaryHex: "#7C3AED",
                nameBr: "Guardião Real do Tempo", nameEn: "Royal Time Guardian",
                titleBr: "SENTINELA DA MEIA-NOITE", titleEn: "SENTINEL OF MIDNIGHT",
                BuildSkill(IdGuardiaoAureo, 0,
                    "Golpe de Engrenagem", "Gear Strike",
                    "Crava a lâmina dentada dourada no solo e irradia uma onda que desacelera o relógio.",
                    "Drives his toothed gold blade into the floor, radiating a time-slowing ring.",
                    "Saia da engrenagem dourada marcada no chão antes do golpe descer.",
                    "Step off the golden gear stencil before the blade descends.",
                    DriveBossDeliveryKind.SlamRing, DriveBossAnimKind.Attack,
                    StatusEffectType.Slow, 4.5f, 1.10f, 7.5f, 10.5f, 1.40f, 0f, false,
                    "#D4AF37", "#7C3AED", 1),
                BuildSkill(IdGuardiaoAureo, 1,
                    "Ampulheta Paralisante", "Paralyzing Hourglass",
                    "Inverte uma ampulheta violeta em pulso radial que congela os ponteiros do alvo.",
                    "Flips a violet hourglass in a radial pulse that freezes targets in stasis.",
                    "Afastar-se ao som da areia cristalina evita o congelamento temporal.",
                    "Retreat as the crystal sand chimes to dodge the temporal freeze.",
                    DriveBossDeliveryKind.RadialNova, DriveBossAnimKind.CastMagic,
                    StatusEffectType.Stop, 2.2f, 1.35f, 12.5f, 14.5f, 1.50f, 0f, false,
                    "#7C3AED", "#D4AF37", 1),
                BuildSkill(IdGuardiaoAureo, 2,
                    "Égide Cronométrica", "Chronometric Aegis",
                    "Envolve a armadura em anéis de ponteiros dourados, criando escudo e acelerando.",
                    "Surrounds his plate in golden clock hands, raising a ward and quickening pace.",
                    "Prepare-se para ataques mais velozes logo após o escudo erguer.",
                    "Brace for accelerated strike cadence once the clock ward forms.",
                    DriveBossDeliveryKind.WardBarrier, DriveBossAnimKind.Defend,
                    StatusEffectType.Haste, 5.5f, 1.00f, 17.0f, 22.0f, 0f, 0.27f, false,
                    "#D4AF37", "#7C3AED", 2),
                BuildSkill(IdGuardiaoAureo, 3,
                    "Feixe da Meia-Noite", "Midnight Beam",
                    "Alinha as engrenagens às doze badaladas e dispara um raio ouro-violeta temporal.",
                    "Aligns his gears to midnight and blasts a temporal gold-and-violet beam.",
                    "Rompa o corredor frontal assim que o mostrador gigante fechar no XII.",
                    "Clear the frontal corridor once the giant dial locks onto XII.",
                    DriveBossDeliveryKind.LineBeam, DriveBossAnimKind.Skill,
                    StatusEffectType.Stop, 2.5f, 1.85f, 20.5f, 24.0f, 2.50f, 0f, false,
                    "#D4AF37", "#7C3AED", 2),
                BuildSkill(IdGuardiaoAureo, 4,
                    "Ponteiros da Sentença", "Clockhand Cleave",
                    "Gira o ponteiro dourado dos minutos em 180 graus velozes seguido pelo pulso largo violeta das horas.",
                    "Sweeps the swift golden minute hand 180 degrees followed by the heavy violet hour hand pulse.",
                    "Caminhe contra o giro dos minutos e desloque antes da passagem atrasada do ponteiro das horas.",
                    "Move opposite the spinning minute hand and step clear before the trailing hour hand arrives.",
                    DriveBossDeliveryKind.FrontalCone, DriveBossAnimKind.Attack,
                    StatusEffectType.Stop, 2.0f, 1.35f, 14.5f, 23.0f, 1.70f, 0f, false,
                    "#D4AF37", "#7C3AED", 2),
                BuildSkill(IdGuardiaoAureo, 5,
                    "Badalada Final - XIII", "Final Chime - XIII",
                    "Acende doze feixes radiais romanos em pares opostos enquanto o Santuário XII desliza no sentido anti-horário.",
                    "Lights twelve Roman dial beams in opposite pairs while Sanctuary XII drifts counter-clockwise.",
                    "Acompanhe o bolsão circular Santuário XII evitando os pares opostos acesos até a décima terceira badalada.",
                    "Pace along the Sanctuary XII safe pocket away from lit opposite beam pairs until the thirteenth chime.",
                    DriveBossDeliveryKind.RadialNova, DriveBossAnimKind.Skill,
                    StatusEffectType.Stop, 3.0f, 3.20f, 29.0f, 28.0f, 2.90f, 0f, true,
                    "#D4AF37", "#7C3AED", 2, 0.78f, "ClockRays360"));

            RegisterWave2Bosses();
        }

        private static void Register(
            string id,
            int zipNumber,
            DriveBossPhaseId phase,
            int level,
            bool isPhaseFinalBoss,
            DriveBossRigArchetype rig,
            float scaleMeters,
            float maxHp,
            float attack,
            float defense,
            float aggroRange,
            float leashRange,
            float respawnSeconds,
            string primaryHex,
            string secondaryHex,
            string nameBr,
            string nameEn,
            string titleBr,
            string titleEn,
            params DriveBossSkillDef[] skills)
        {
            var skillList = new List<DriveBossSkillDef>(SkillsPerBoss);
            if (skills != null)
            {
                for (int i = 0; i < skills.Length; i++)
                {
                    if (skills[i] == null)
                        continue;
                    skillList.Add(skills[i]);
                    _allSkills.Add(skills[i]);
                }
            }

            var boss = new DriveBossDef
            {
                BossId = id,
                ZipNumber = zipNumber,
                PhaseId = phase,
                PhasePlanetId = GetPhasePlanetIdString(phase),
                PhaseLabel = GetPhaseLabel(phase),
                Level = level,
                IsPhaseFinalBoss = isPhaseFinalBoss,
                RigArchetype = rig,
                ScaleMeters = scaleMeters,
                MaxHp = Math.Max(1f, (float)Math.Round(maxHp * PlanetDiscover.Core.Combat.ProgressionBalanceCurve.MonsterHpScaleMultiplier)),
                Attack = attack,
                Defense = defense,
                AggroRangeMeters = aggroRange,
                LeashRangeMeters = leashRange,
                RespawnSeconds = respawnSeconds,
                Phase2HpFraction = DefaultPhase2HpFraction,
                Phase3HpFraction = DefaultPhase3HpFraction,
                EnrageSeconds = DefaultEnrageSeconds,
                PrimaryHex = primaryHex,
                SecondaryHex = secondaryHex,
                NameBr = nameBr,
                NameEn = nameEn,
                TitleBr = titleBr,
                TitleEn = titleEn,
                ModelResourcePath = GetModelResourcePath(id),
                TexturePrefix = GetTexturePrefix(id),
                PortraitResourcePath = GetPortraitResourcePath(id),
                SigilResourcePath = GetSigilResourcePath(id),
                Skills = skillList
            };

            _allBosses.Add(boss);
            _byId[id] = boss;
            _byZip[zipNumber] = boss;

            if (!_byPhase.TryGetValue(phase, out List<DriveBossDef> phaseList))
            {
                phaseList = new List<DriveBossDef>(4);
                _byPhase[phase] = phaseList;
            }
            phaseList.Add(boss);
        }

        private static DriveBossSkillDef BuildSkill(
            string bossId,
            int slotIndex,
            string nameBr,
            string nameEn,
            string descriptionBr,
            string descriptionEn,
            string counterplayHintBr,
            string counterplayHintEn,
            DriveBossDeliveryKind deliveryKind,
            DriveBossAnimKind animKind,
            StatusEffectType statusEffect,
            float statusDurationSec,
            float castTimeSec,
            float cooldownSec,
            float rangeMeters,
            float damageMultiplier,
            float grantsWardPct,
            bool isUltimate,
            string primaryHex,
            string secondaryHex,
            int minPhase,
            float damageFractionMaxHp = 0f,
            string ultPatternKey = "")
        {
            float clampedUltFraction = 0f;
            if (isUltimate)
            {
                float raw = (float.IsNaN(damageFractionMaxHp) || float.IsInfinity(damageFractionMaxHp) || damageFractionMaxHp <= 0f)
                    ? 0.85f
                    : damageFractionMaxHp;
                clampedUltFraction = Math.Max(MinUltimateDamageFraction, Math.Min(MaxUltimateDamageFraction, raw));
            }

            return new DriveBossSkillDef
            {
                SkillId = $"{bossId}_s{slotIndex + 1}",
                SlotIndex = slotIndex,
                NameBr = nameBr,
                NameEn = nameEn,
                DescriptionBr = descriptionBr,
                DescriptionEn = descriptionEn,
                CounterplayHintBr = counterplayHintBr,
                CounterplayHintEn = counterplayHintEn,
                // Sem miniaturas quadradas de skill (decisão do usuário): UI exibe pílulas/barras ornamentadas.
                IconResourcePath = string.Empty,
                DeliveryKind = deliveryKind,
                AnimKind = animKind,
                StatusEffect = statusEffect,
                StatusDurationSec = statusDurationSec,
                CastTimeSec = castTimeSec,
                CooldownSec = cooldownSec,
                RangeMeters = rangeMeters,
                DamageMultiplier = damageMultiplier,
                DamageFractionMaxHp = clampedUltFraction,
                GrantsWardPct = grantsWardPct,
                IsUltimate = isUltimate,
                UltPatternKey = isUltimate ? (ultPatternKey ?? string.Empty) : string.Empty,
                PrimaryHex = primaryHex,
                SecondaryHex = secondaryHex,
                MinPhase = minPhase
            };
        }
    }
}
