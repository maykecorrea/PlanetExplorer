using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core
{
    public enum DriveBossFaltandoRank
    {
        MiniBoss = 0,
        Boss = 1
    }

    public enum DriveBossFaltandoRigArchetype
    {
        Biped = 0,
        BipedTail = 1,
        BipedFourArm = 2,
        BipedFourArmTail = 3,
        Quadruped = 4,
        QuadrupedFungalBrute = 5,
        AvianWinged = 6,
        InsectoidWingedQueen = 7,
        TentacleBrain = 8,
        BloatedBipedTail = 9,
        BipedToadKing = 10,
        Crustacean = 11,
        Serpentine = 12,
        MultiHeaded = 13
    }

    /// <summary>
    /// Definicao de habilidade exclusiva de um boss ou mini-boss do pacote Drive Faltando.
    /// Sem miniaturas quadradas de skill (<see cref="IconResourcePath"/> permanece sempre vazio).
    /// </summary>
    [Serializable]
    public sealed class DriveBossFaltandoSkillDef
    {
        public string SkillId;
        public string OwnerId;
        public int SlotIndex;
        public string NamePt;
        public string NameEn;
        public float CooldownSec;
        public float RangeMeters;
        public float RadiusMeters;
        public float CastSec;
        public float DurationSec;
        public float DamageFractionMaxHp;
        public bool IsUltimate;
        public string UltPatternKey;
        public string CuePt;
        public string CueEn;
        public string IconResourcePath;

        public string GetName(bool english) => english ? NameEn : NamePt;
        public string GetCue(bool english) => english ? CueEn : CuePt;
    }

    /// <summary>
    /// Ficha completa de um dos 36 chefes e mini-bosses do pacote Drive Faltando
    /// (20 Bosses com 6 skills + 16 Mini-Bosses com 3 skills = 168 skills; duplicados bf_06/bf_08/bf_13 ignorados).
    /// </summary>
    [Serializable]
    public sealed class DriveBossFaltandoDef
    {
        public string Id;
        public DriveBossFaltandoRank Rank;
        public DriveBossPhaseId Phase;
        public string NamePt;
        public string NameEn;
        public int Level;
        public float MaxHp;
        public float MaxWard;
        public float Attack;
        public float Defense;
        public float MoveSpeed;
        public float AttackInterval;
        public float ScaleMeters;
        public float AggroMeters;
        public float LeashMeters;
        public float EnrageSec;
        public bool IsPhaseFinalBoss;
        public bool HasEmissive;
        public string PalettePrimaryHex;
        public string PaletteAccentHex;
        public DriveBossFaltandoRigArchetype RigArchetype;
        public int PlannedBones;
        public string HabitatAnchorHint;
        public IReadOnlyList<DriveBossFaltandoSkillDef> Skills;

        public string GetName(bool english) => english ? NameEn : NamePt;
    }

    /// <summary>
    /// Catalogo puro (zero UnityEngine, C# 9.0) dos 36 chefes e mini-bosses adicionais do Google Drive
    /// (20 Bosses x 6 skills + 16 Mini-Bosses x 3 skills = 168 habilidades; duplicados bf_06, bf_08, bf_13 ignorados).
    /// </summary>
    public sealed partial class DriveBossFaltandoCatalog
    {
        public const bool DriveBossSkillThumbnailsEnabled = false;

        public const int ExpectedBossCount = 20;
        public const int ExpectedMiniBossCount = 16;
        public const int ExpectedTotalCount = 36;
        public const int SkillsPerBoss = 6;
        public const int SkillsPerMiniBoss = 3;
        public const int ExpectedTotalSkills = 168;

        private static readonly HashSet<string> SkippedDuplicateIds =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "bf_06",
                "bf_08",
                "bf_13"
            };

        private static readonly List<DriveBossFaltandoDef> _all = new List<DriveBossFaltandoDef>(ExpectedTotalCount);
        private static readonly List<DriveBossFaltandoDef> _bosses = new List<DriveBossFaltandoDef>(ExpectedBossCount);
        private static readonly List<DriveBossFaltandoDef> _miniBosses = new List<DriveBossFaltandoDef>(ExpectedMiniBossCount);
        private static readonly List<DriveBossFaltandoSkillDef> _allSkills = new List<DriveBossFaltandoSkillDef>(ExpectedTotalSkills);
        private static readonly Dictionary<string, DriveBossFaltandoDef> _byId =
            new Dictionary<string, DriveBossFaltandoDef>(ExpectedTotalCount, StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> _seenSkillIds =
            new HashSet<string>(ExpectedTotalSkills, StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<DriveBossPhaseId, List<DriveBossFaltandoDef>> _byPhase =
            new Dictionary<DriveBossPhaseId, List<DriveBossFaltandoDef>>();

        private static readonly IReadOnlyList<DriveBossFaltandoDef> _allView = _all.AsReadOnly();
        private static readonly IReadOnlyList<DriveBossFaltandoDef> _bossesView = _bosses.AsReadOnly();
        private static readonly IReadOnlyList<DriveBossFaltandoDef> _miniBossesView = _miniBosses.AsReadOnly();
        private static readonly IReadOnlyList<DriveBossFaltandoSkillDef> _allSkillsView = _allSkills.AsReadOnly();

        static DriveBossFaltandoCatalog()
        {
            RegisterAllBosses();
            RegisterAllMiniBosses();
        }

        public static IReadOnlyList<DriveBossFaltandoDef> All => _allView;
        public static IReadOnlyList<DriveBossFaltandoDef> Bosses => _bossesView;
        public static IReadOnlyList<DriveBossFaltandoDef> MiniBosses => _miniBossesView;
        public static IReadOnlyList<DriveBossFaltandoSkillDef> AllSkills => _allSkillsView;

        public static DriveBossFaltandoDef FindById(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return null;

            string key = id.Trim();
            if (SkippedDuplicateIds.Contains(key))
                return null;

            return _byId.TryGetValue(key, out DriveBossFaltandoDef def) ? def : null;
        }

        public static IReadOnlyList<DriveBossFaltandoDef> GetForPhase(DriveBossPhaseId phase)
        {
            if (_byPhase.TryGetValue(phase, out List<DriveBossFaltandoDef> phaseList))
                return phaseList.AsReadOnly();

            return Array.Empty<DriveBossFaltandoDef>();
        }

        static partial void RegisterAllBosses();
        static partial void RegisterAllMiniBosses();

        private static DriveBossFaltandoSkillDef Skill(
            string skillId,
            string ownerId,
            int slotIndex,
            string namePt,
            string nameEn,
            float cooldownSec,
            float rangeMeters,
            float radiusMeters,
            float castSec,
            float durationSec,
            float damageFractionMaxHp,
            bool isUltimate,
            string ultPatternKey,
            string cuePt,
            string cueEn)
        {
            return new DriveBossFaltandoSkillDef
            {
                SkillId = skillId != null ? skillId.Trim() : string.Empty,
                OwnerId = ownerId != null ? ownerId.Trim() : string.Empty,
                SlotIndex = slotIndex,
                NamePt = namePt ?? string.Empty,
                NameEn = nameEn ?? string.Empty,
                CooldownSec = SanitizeNonNegative(cooldownSec),
                RangeMeters = SanitizeNonNegative(rangeMeters),
                RadiusMeters = SanitizeNonNegative(radiusMeters),
                CastSec = SanitizeNonNegative(castSec),
                DurationSec = SanitizeNonNegative(durationSec),
                DamageFractionMaxHp = SanitizeNonNegative(damageFractionMaxHp),
                IsUltimate = isUltimate,
                UltPatternKey = ultPatternKey ?? string.Empty,
                CuePt = cuePt ?? string.Empty,
                CueEn = cueEn ?? string.Empty,
                IconResourcePath = string.Empty
            };
        }

        private static void RegisterEntry(
            string id,
            DriveBossFaltandoRank rank,
            DriveBossPhaseId phase,
            string namePt,
            string nameEn,
            int level,
            float rawUnscaledMaxHp,
            float rawUnscaledMaxWard,
            float attack,
            float defense,
            float moveSpeed,
            float attackInterval,
            float scaleMeters,
            float aggroMeters,
            float leashMeters,
            float enrageSec,
            bool isPhaseFinalBoss,
            bool hasEmissive,
            string palettePrimaryHex,
            string paletteAccentHex,
            DriveBossFaltandoRigArchetype rigArchetype,
            int plannedBones,
            string habitatAnchorHint,
            params DriveBossFaltandoSkillDef[] skills)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("DriveBossFaltandoCatalog entry id cannot be null or empty.", nameof(id));

            string normalizedId = id.Trim();
            if (SkippedDuplicateIds.Contains(normalizedId))
                return;

            if (_byId.ContainsKey(normalizedId))
                throw new InvalidOperationException($"Duplicate DriveBossFaltandoCatalog entry id: '{normalizedId}'.");

            int expectedSkills = rank == DriveBossFaltandoRank.Boss ? SkillsPerBoss : SkillsPerMiniBoss;
            var skillList = new List<DriveBossFaltandoSkillDef>(expectedSkills);

            if (skills != null)
            {
                for (int i = 0; i < skills.Length; i++)
                {
                    DriveBossFaltandoSkillDef skill = skills[i];
                    if (skill == null)
                        continue;

                    string skillId = string.IsNullOrWhiteSpace(skill.SkillId)
                        ? $"{normalizedId}_s{skill.SlotIndex + 1}"
                        : skill.SkillId.Trim();

                    if (!_seenSkillIds.Add(skillId))
                        throw new InvalidOperationException($"Duplicate DriveBossFaltandoCatalog skill id: '{skillId}'.");

                    skill.SkillId = skillId;
                    skill.OwnerId = string.IsNullOrWhiteSpace(skill.OwnerId) ? normalizedId : skill.OwnerId.Trim();
                    skill.IconResourcePath = string.Empty;

                    if (skill.IsUltimate && rank == DriveBossFaltandoRank.Boss)
                    {
                        skill.DamageFractionMaxHp = BossPositionalUltimateRules.ClampUltimateDamageFraction(skill.DamageFractionMaxHp);
                    }
                    else
                    {
                        skill.DamageFractionMaxHp = SanitizeNonNegative(skill.DamageFractionMaxHp);
                    }

                    skillList.Add(skill);
                    _allSkills.Add(skill);
                }
            }

            float hpScale = ProgressionBalanceCurve.MonsterHpScaleMultiplier;
            float scaledMaxHp = Math.Max(1f, (float)Math.Round(SanitizeNonNegative(rawUnscaledMaxHp) * hpScale));
            float scaledMaxWard = rawUnscaledMaxWard > 0f && !float.IsNaN(rawUnscaledMaxWard) && !float.IsInfinity(rawUnscaledMaxWard)
                ? Math.Max(0f, (float)Math.Round(rawUnscaledMaxWard * hpScale))
                : 0f;

            var def = new DriveBossFaltandoDef
            {
                Id = normalizedId,
                Rank = rank,
                Phase = phase,
                NamePt = namePt ?? string.Empty,
                NameEn = nameEn ?? string.Empty,
                Level = level,
                MaxHp = scaledMaxHp,
                MaxWard = scaledMaxWard,
                Attack = SanitizeNonNegative(attack),
                Defense = SanitizeNonNegative(defense),
                MoveSpeed = SanitizeNonNegative(moveSpeed),
                AttackInterval = SanitizeNonNegative(attackInterval),
                ScaleMeters = SanitizeNonNegative(scaleMeters),
                AggroMeters = SanitizeNonNegative(aggroMeters),
                LeashMeters = SanitizeNonNegative(leashMeters),
                EnrageSec = SanitizeNonNegative(enrageSec),
                IsPhaseFinalBoss = isPhaseFinalBoss,
                HasEmissive = hasEmissive,
                PalettePrimaryHex = palettePrimaryHex ?? string.Empty,
                PaletteAccentHex = paletteAccentHex ?? string.Empty,
                RigArchetype = rigArchetype,
                PlannedBones = plannedBones > 0 ? plannedBones : 0,
                HabitatAnchorHint = habitatAnchorHint ?? string.Empty,
                Skills = skillList.AsReadOnly()
            };

            _all.Add(def);
            _byId[normalizedId] = def;

            if (rank == DriveBossFaltandoRank.Boss)
                _bosses.Add(def);
            else
                _miniBosses.Add(def);

            if (!_byPhase.TryGetValue(phase, out List<DriveBossFaltandoDef> phaseList))
            {
                phaseList = new List<DriveBossFaltandoDef>(8);
                _byPhase[phase] = phaseList;
            }
            phaseList.Add(def);
        }

        private static float SanitizeNonNegative(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f)
                return 0f;
            return value;
        }
    }
}
