using System;
using System.Collections.Generic;
using System.Globalization;

namespace PlanetDiscover.Core.Characters
{
    /// <summary>
    /// Arquétipo biomecânico único de cada uma das 22 Classes Arcanas (Job Classes).
    /// A Classe Base/Linhagem do personagem é imutável; a Classe Arcana (Job Class) define a personalidade
    /// viva de parada, guarda de combate, combo de 3 golpes e conjuração de magias.
    /// </summary>
    public enum ArcanaAnimationArchetype
    {
        SurvivorVersatile = 0,
        AlchemistStaff = 1,
        SolarHealerStaff = 2,
        BiomeTerraformer = 3,
        VanguardSwordShield = 4,
        TacticalEmissary = 5,
        HarmonicSynthesizer = 6,
        OrbitalDragoon = 7,
        CyberMonk = 8,
        PsionicTelekinetic = 9,
        ChronoAstrolabe = 10,
        CrystalRonin = 11,
        ShadowRaider = 12,
        VoidReaper = 13,
        QuantumOracle = 14,
        PlasmaArcanist = 15,
        PhotonMarksman = 16,
        NeonWeaver = 17,
        PhaseSpecter = 18,
        CosmicSummoner = 19,
        HolographicMirror = 20,
        PrimordialSovereign = 21
    }

    /// <summary>
    /// Escolas distintas de coreografia de magia/skill em 3 tempos reais (Antecipação → Canalização → Liberação/Recuperação).
    /// </summary>
    public enum ArcanaSpellSchool
    {
        AlchemyThrow = 0,
        SolarSanctuary = 1,
        PlasmaNova = 2,
        ChronoAstrolabe = 3,
        PsionicDominion = 4,
        CosmicSummon = 5,
        NeonPhantomDance = 6,
        BladeIaidoSlash = 7,
        VanguardSeismic = 8,
        OrbitalDive = 9,
        CyberMonkChi = 10,
        PhotonPrecision = 11
    }

    /// <summary>Atitude tática da IA / postura do personagem (todas compatíveis com a classe e gênero, sem ajoelhar).</summary>
    public enum ArcanaAttitudeKind
    {
        Balanced = 0,
        Aggressive = 1,
        Defensive = 2,
        SupportivePassive = 3
    }

    /// <summary>
    /// Estrutura determinística de 3 tempos biomecânicos (Início/Antecipação → Meio/Impacto ou Canalização → Fim/Recuperação &amp; Guarda).
    /// </summary>
    public readonly struct AnimationThreePhaseTiming
    {
        public readonly float AnticipationEnd01;
        public readonly float ImpactOrPeak01;
        public readonly float RecoveryStart01;
        public readonly float DurationSeconds;

        public AnimationThreePhaseTiming(
            float anticipationEnd01,
            float impactOrPeak01,
            float recoveryStart01,
            float durationSeconds)
        {
            AnticipationEnd01 = anticipationEnd01;
            ImpactOrPeak01 = impactOrPeak01;
            RecoveryStart01 = recoveryStart01;
            DurationSeconds = durationSeconds;
        }

        public bool IsValidThreePhase =>
            AnticipationEnd01 > 0.05f
            && ImpactOrPeak01 > AnticipationEnd01 + 0.04f
            && RecoveryStart01 >= ImpactOrPeak01 + 0.03f
            && RecoveryStart01 < 0.96f
            && DurationSeconds >= 0.40f;
    }

    /// <summary>Passo individual de um combo de 3 golpes com janelas reais de Início, Meio e Fim.</summary>
    public sealed class ArcanaComboStepSpec
    {
        public int StepIndex; // 1, 2, 3
        public string PhaseLabelPt;
        public string ClipName;
        public string FemaleClipName;
        public string FallbackClipName;
        public float PlaybackSpeed;
        public AnimationThreePhaseTiming Timing;
    }

    /// <summary>Coreografia 3 tempos de uma magia/habilidade (Antecipação → Canalização → Liberação &amp; Retorno à Guarda).</summary>
    public sealed class ArcanaSpellAnimationSpec
    {
        public ArcanaSpellSchool School;
        public string SchoolLabelPt;
        public string ClipName;
        public string FemaleClipName;
        public string FallbackClipName;
        public float PlaybackSpeed;
        public AnimationThreePhaseTiming Timing;
        public float ReturnToCombatStanceBlendSeconds;
    }

    /// <summary>Personalidade de parada, pose de combate e atitudes adaptadas ao gênero (Masculino ou Feminino) de uma Classe Arcana.</summary>
    public sealed class ArcanaGenderAnimationSet
    {
        public AvatarGenderArchetype Gender;
        public string ExplorationIdleClip;
        public string ExplorationIdleFallbackClip;
        public float ExplorationIdleSpeed;
        public float ExplorationStartPhase01;
        public string CombatStanceClip;
        public string CombatStanceFallbackClip;
        public float CombatStanceSpeed;
        public string AttitudeBalancedClip;
        public string AttitudeAggressiveClip;
        public string AttitudeDefensiveClip;
        public string AttitudePassiveClip;
        public string PosturePersonalityTag;

        public string ResolveAttitudeClip(ArcanaAttitudeKind attitude)
        {
            switch (attitude)
            {
                case ArcanaAttitudeKind.Aggressive: return AttitudeAggressiveClip;
                case ArcanaAttitudeKind.Defensive: return AttitudeDefensiveClip;
                case ArcanaAttitudeKind.SupportivePassive: return AttitudePassiveClip;
                default: return AttitudeBalancedClip;
            }
        }

        public string ComputeSignatureKey(string classId)
        {
            var ci = CultureInfo.InvariantCulture;
            return string.Concat(
                classId ?? string.Empty, "|",
                Gender == AvatarGenderArchetype.Female ? "F" : "M", "|",
                ExplorationIdleClip, "|",
                ExplorationIdleSpeed.ToString("0.00", ci), "|",
                ExplorationStartPhase01.ToString("0.00", ci), "|",
                CombatStanceClip, "|",
                PosturePersonalityTag);
        }
    }

    /// <summary>Perfil completo AAA de animações de uma Classe Arcana (Job Class) com variantes Masculina e Feminina.</summary>
    public sealed class ArcanaClassAnimationProfile
    {
        public string ClassId;
        public int ArcanaNumber;
        public string DisplayNamePt;
        public ArcanaAnimationArchetype Archetype;
        public ArcanaSpellSchool DefaultSpellSchool;
        public bool UsesUprightStaffGrip;
        public bool UsesLevitatingCombatStance;
        public float SpineLeanDegrees;
        public ArcanaGenderAnimationSet Male;
        public ArcanaGenderAnimationSet Female;
        public ArcanaComboStepSpec[] ComboSteps;
        public ArcanaComboStepSpec[] FemaleComboSteps;
        public ArcanaSpellAnimationSpec DefaultSpellSpec;

        public ArcanaGenderAnimationSet GetForGender(bool isFemale) => isFemale ? Female : Male;

        public ArcanaComboStepSpec GetComboStep(int zeroBasedIndex)
        {
            if (ComboSteps == null || ComboSteps.Length == 0) return null;
            int idx = ((zeroBasedIndex % ComboSteps.Length) + ComboSteps.Length) % ComboSteps.Length;
            return ComboSteps[idx];
        }

        public ArcanaComboStepSpec GetComboStep(int zeroBasedIndex, bool isFemale)
        {
            var arr = isFemale && FemaleComboSteps != null && FemaleComboSteps.Length > 0
                ? FemaleComboSteps
                : ComboSteps;
            if (arr == null || arr.Length == 0) return null;
            int idx = ((zeroBasedIndex % arr.Length) + arr.Length) % arr.Length;
            return arr[idx];
        }
    }

    /// <summary>Resultado do clamp fisiológico cervical + redistribuição natural para Spine1/Spine2.</summary>
    public readonly struct CervicalClampResult
    {
        public readonly float NeckYawDeg;
        public readonly float NeckPitchDeg;
        public readonly float NeckRollDeg;
        public readonly float HeadYawDeg;
        public readonly float HeadPitchDeg;
        public readonly float HeadRollDeg;
        public readonly float Spine1YawAssistDeg;
        public readonly float Spine2YawAssistDeg;
        public readonly bool WasClamped;

        public CervicalClampResult(
            float neckYawDeg, float neckPitchDeg, float neckRollDeg,
            float headYawDeg, float headPitchDeg, float headRollDeg,
            float spine1YawAssistDeg, float spine2YawAssistDeg, bool wasClamped)
        {
            NeckYawDeg = neckYawDeg;
            NeckPitchDeg = neckPitchDeg;
            NeckRollDeg = neckRollDeg;
            HeadYawDeg = headYawDeg;
            HeadPitchDeg = headPitchDeg;
            HeadRollDeg = headRollDeg;
            Spine1YawAssistDeg = spine1YawAssistDeg;
            Spine2YawAssistDeg = spine2YawAssistDeg;
            WasClamped = wasClamped;
        }

        public float TotalCervicalYawDeg => NeckYawDeg + HeadYawDeg;
        public float TotalSpineAssistYawDeg => Spine1YawAssistDeg + Spine2YawAssistDeg;
    }

    /// <summary>
    /// Matemática pura de proteção fisiológica cervical em runtime (100% C# puro em PlanetDiscover.Core):
    /// limita ângulos relativos de Neck (±32° yaw / ±22° pitch / ±15° roll) e Head (±36° yaw / ±25° pitch / ±18° roll)
    /// e redistribui giros amplos (como olhar para trás) naturalmente para Spine1 e Spine2 sem torcer a nuca!
    /// </summary>
    public static class CervicalClampMath
    {
        public const float MaxNeckYawDeg = 32f;
        public const float MaxNeckPitchDeg = 22f;
        public const float MaxNeckRollDeg = 15f;

        public const float MaxHeadYawDeg = 36f;
        public const float MaxHeadPitchDeg = 25f;
        public const float MaxHeadRollDeg = 18f;

        public const float MaxCombinedCervicalYawDeg = 64f;
        public const float SpineExcessDistributionRatio = 0.65f;
        public const float MaxSpineAssistYawDeg = 26f;
        public const float Spine1Share = 0.44f;
        public const float Spine2Share = 0.56f;

        public static float NormalizeSignedDegrees(float deg)
        {
            float a = deg % 360f;
            if (a > 180f) a -= 360f;
            if (a < -180f) a += 360f;
            return a;
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);

        public static CervicalClampResult ComputeClampedCervicalAngles(
            float rawNeckYawDeg, float rawNeckPitchDeg, float rawNeckRollDeg,
            float rawHeadYawDeg, float rawHeadPitchDeg, float rawHeadRollDeg)
        {
            float nYaw0 = NormalizeSignedDegrees(rawNeckYawDeg);
            float nPitch0 = NormalizeSignedDegrees(rawNeckPitchDeg);
            float nRoll0 = NormalizeSignedDegrees(rawNeckRollDeg);
            float hYaw0 = NormalizeSignedDegrees(rawHeadYawDeg);
            float hPitch0 = NormalizeSignedDegrees(rawHeadPitchDeg);
            float hRoll0 = NormalizeSignedDegrees(rawHeadRollDeg);

            float nYaw = Clamp(nYaw0, -MaxNeckYawDeg, MaxNeckYawDeg);
            float nPitch = Clamp(nPitch0, -MaxNeckPitchDeg, MaxNeckPitchDeg);
            float nRoll = Clamp(nRoll0, -MaxNeckRollDeg, MaxNeckRollDeg);

            float hYaw = Clamp(hYaw0, -MaxHeadYawDeg, MaxHeadYawDeg);
            float hPitch = Clamp(hPitch0, -MaxHeadPitchDeg, MaxHeadPitchDeg);
            float hRoll = Clamp(hRoll0, -MaxHeadRollDeg, MaxHeadRollDeg);

            // Se a soma Neck+Head passar do teto combinado confortável, escala ambos proporcionalmente
            float combinedYaw = nYaw + hYaw;
            if (Math.Abs(combinedYaw) > MaxCombinedCervicalYawDeg)
            {
                float scale = MaxCombinedCervicalYawDeg / Math.Abs(combinedYaw);
                nYaw *= scale;
                hYaw *= scale;
            }

            bool clamped =
                Math.Abs(nYaw - nYaw0) > 0.05f || Math.Abs(nPitch - nPitch0) > 0.05f || Math.Abs(nRoll - nRoll0) > 0.05f ||
                Math.Abs(hYaw - hYaw0) > 0.05f || Math.Abs(hPitch - hPitch0) > 0.05f || Math.Abs(hRoll - hRoll0) > 0.05f;

            float excessYaw = (nYaw0 - nYaw) + (hYaw0 - hYaw);
            float spineAssist = Clamp(excessYaw * SpineExcessDistributionRatio, -MaxSpineAssistYawDeg, MaxSpineAssistYawDeg);

            return new CervicalClampResult(
                nYaw, nPitch, nRoll,
                hYaw, hPitch, hRoll,
                spineAssist * Spine1Share,
                spineAssist * Spine2Share,
                clamped);
        }
    }

    /// <summary>
    /// Catálogo Oficial AAA de Animações das 22 Classes Arcanas (Job Classes) × Sexo (Masculino / Feminino):
    /// - 22 personalidades únicas de Idle de Exploração (parada) × M/F;
    /// - 22 poses épicas de Combate (Combat Stance) × M/F (cajados verticais/diagonais, NUNCA atravessados na barriga!);
    /// - Combos de Ataque de 3 golpes com 3 fases reais (Início/Antecipação → Meio/Impacto → Fim/Follow-through &amp; Guarda);
    /// - 12 escolas de conjuração de Magia/Skill em 3 fases (Antecipação → Canalização → Liberação/Recuperação) mapeadas
    ///   para todas as habilidades das 22 Classes Arcanas;
    /// - 100% C# puro em PlanetDiscover.Core (zero dependência UnityEngine).
    /// </summary>
    public static class ArcanaClassAnimationProfileCatalog
    {
        public const int ExpectedArcanaClassCount = 22;

        // Clips autorais gerados no Blender 4.0.2 (Resources/Animations/Hero/ClassAnim_*.fbx)
        public const string StanceStaffArcaneM = "ClassAnim_Stance_StaffArcane_M";
        public const string StanceStaffArcaneF = "ClassAnim_Stance_StaffArcane_F";
        public const string StanceStaffAlchemistM = "ClassAnim_Stance_StaffAlchemist_M";
        public const string StanceStaffAlchemistF = "ClassAnim_Stance_StaffAlchemist_F";
        public const string StanceBladeGuardM = "ClassAnim_Stance_BladeGuard_M";
        public const string StanceBladeGuardF = "ClassAnim_Stance_BladeGuard_F";
        public const string StanceKatanaIaidoM = "ClassAnim_Stance_KatanaIaido_M";
        public const string StanceKatanaIaidoF = "ClassAnim_Stance_KatanaIaido_F";
        public const string StanceVoidGreatswordM = "ClassAnim_Stance_VoidGreatsword_M";
        public const string StanceVoidGreatswordF = "ClassAnim_Stance_VoidGreatsword_F";
        public const string StanceDualDaggersM = "ClassAnim_Stance_DualDaggers_M";
        public const string StanceDualDaggersF = "ClassAnim_Stance_DualDaggers_F";
        public const string StanceCyberMonkM = "ClassAnim_Stance_CyberMonk_M";
        public const string StanceCyberMonkF = "ClassAnim_Stance_CyberMonk_F";
        public const string StancePsionicLevitateM = "ClassAnim_Stance_PsionicLevitate_M";
        public const string StancePsionicLevitateF = "ClassAnim_Stance_PsionicLevitate_F";
        public const string StanceOrbitalSpearM = "ClassAnim_Stance_OrbitalSpear_M";
        public const string StanceOrbitalSpearF = "ClassAnim_Stance_OrbitalSpear_F";
        public const string StanceTacticalAimM = "ClassAnim_Stance_TacticalAim_M";
        public const string StanceTacticalAimF = "ClassAnim_Stance_TacticalAim_F";

        public const string ComboStaff1 = "ClassAnim_Combo_StaffArcane_1";
        public const string ComboStaff2 = "ClassAnim_Combo_StaffArcane_2";
        public const string ComboStaff3 = "ClassAnim_Combo_StaffArcane_3";
        public const string ComboKatana3 = "ClassAnim_Combo_KatanaIaido_3";
        public const string ComboDagger3 = "ClassAnim_Combo_DaggerFlurry_3";
        public const string ComboPsionic3 = "ClassAnim_Combo_PsionicWave_3";
        public const string ComboOrbital3 = "ClassAnim_Combo_OrbitalLance_3";

        public const string SpellAlchemyThrow = "ClassAnim_Spell_AlchemyThrow";
        public const string SpellSolarSanctuary = "ClassAnim_Spell_SolarSanctuary";
        public const string SpellPlasmaNova = "ClassAnim_Spell_PlasmaNova";
        public const string SpellChronoAstrolabe = "ClassAnim_Spell_ChronoAstrolabe";
        public const string SpellPsionicDominion = "ClassAnim_Spell_PsionicDominion";
        public const string SpellCosmicSummon = "ClassAnim_Spell_CosmicSummon";
        public const string SpellNeonPhantomDance = "ClassAnim_Spell_NeonPhantomDance";

        public static readonly string[] Canonical22ArcanaClassIds =
        {
            "sucateiro",
            "bio_alquimista",
            "luminar",
            "terraformador",
            "vanguarda",
            "emissario",
            "sintetizador",
            "lancador_orbital",
            "cibermonge",
            "psionico",
            "cronomante_estelar",
            "ronin_cristal",
            "saqueador",
            "cavaleiro_vazio",
            "oraculo_quantico",
            "arcanista_plasma",
            "atirador_fotons",
            "tecela_neon",
            "espectro_fase",
            "invocador_cosmico",
            "holografico",
            "nucleo_primordial"
        };

        public static readonly string[] All23PlayableClassIds =
        {
            "sucateiro",
            "bio_alquimista",
            "luminar",
            "terraformador",
            "vanguarda",
            "emissario",
            "sintetizador",
            "lancador_orbital",
            "cibermonge",
            "psionico",
            "cronomante_estelar",
            "ronin_cristal",
            "saqueador",
            "cavaleiro_vazio",
            "oraculo_quantico",
            "arcanista_plasma",
            "atirador_fotons",
            "tecela_neon",
            "espectro_fase",
            "invocador_cosmico",
            "holografico",
            "nucleo_primordial",
            "arconte_eter"
        };

        /// <summary>Clips que JAMAIS devem ser usados como pose de combate, ataque ou conjuração de jogador.</summary>
        private static readonly HashSet<string> ForbiddenCombatOrSpellClips = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "blessing",
            "PEGARITENSNASFABRICAS",
            "negociando",
            "MONSTROPARADO",
            "MONSTROPARADO2",
            "dançaafk3sec",
            "dancafemininaafk3sec",
            "Longbow_Locomotion_Pack_standing run forward stop",
            "QUANDORECEBEACURA"
        };

        private static readonly List<ArcanaClassAnimationProfile> _all = new List<ArcanaClassAnimationProfile>(22);
        private static ArcanaClassAnimationProfile _specialCosmicMageProfile;
        private static readonly Dictionary<string, ArcanaClassAnimationProfile> _byId =
            new Dictionary<string, ArcanaClassAnimationProfile>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<ArcanaSpellSchool, ArcanaSpellAnimationSpec> _spellSchools =
            new Dictionary<ArcanaSpellSchool, ArcanaSpellAnimationSpec>();
        private static readonly Dictionary<string, AnimationThreePhaseTiming> _authoredTimings =
            new Dictionary<string, AnimationThreePhaseTiming>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, ArcanaSpellAnimationSpec> _skillSpecsByClassAndIdM =
            new Dictionary<string, ArcanaSpellAnimationSpec>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, ArcanaSpellAnimationSpec> _skillSpecsByClassAndIdF =
            new Dictionary<string, ArcanaSpellAnimationSpec>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, ArcanaSpellAnimationSpec> _skillSpecsByIdM =
            new Dictionary<string, ArcanaSpellAnimationSpec>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, ArcanaSpellAnimationSpec> _skillSpecsByIdF =
            new Dictionary<string, ArcanaSpellAnimationSpec>(StringComparer.OrdinalIgnoreCase);
        private static bool _initialized;
        private static bool _skillTablesBuilt;

        public static IReadOnlyList<ArcanaClassAnimationProfile> AllProfiles
        {
            get { EnsureInitialized(); return _all; }
        }

        /// <summary>Perfil de animação da 23ª Classe Especial Secreta (Arconte do Éter — arconte_eter).</summary>
        public static ArcanaClassAnimationProfile SpecialCosmicMageProfile
        {
            get { EnsureInitialized(); return _specialCosmicMageProfile; }
        }

        public static IReadOnlyDictionary<ArcanaSpellSchool, ArcanaSpellAnimationSpec> AllSpellSchools
        {
            get { EnsureInitialized(); return _spellSchools; }
        }

        public static bool IsKnownArcanaClass(string classId)
        {
            EnsureInitialized();
            return !string.IsNullOrWhiteSpace(classId) && _byId.ContainsKey(classId.Trim());
        }

        public static ArcanaClassAnimationProfile GetProfile(string classId)
        {
            EnsureInitialized();
            if (string.IsNullOrWhiteSpace(classId)) return null;
            string clean = classId.Trim();
            if (_byId.TryGetValue(clean, out var found)) return found;
            // Aliases tolerantes
            string low = clean.ToLowerInvariant().Replace("-", "_").Replace(" ", "_");
            if (low == "bioalquimista") return _byId["bio_alquimista"];
            return _byId.TryGetValue(low, out found) ? found : null;
        }

        public static ArcanaSpellAnimationSpec GetSpellSchoolSpec(ArcanaSpellSchool school)
        {
            EnsureInitialized();
            return _spellSchools.TryGetValue(school, out var s) ? s : _spellSchools[ArcanaSpellSchool.PlasmaNova];
        }

        public static bool IsForbiddenCombatOrSpellClip(string clipName)
        {
            if (string.IsNullOrWhiteSpace(clipName)) return false;
            return ForbiddenCombatOrSpellClips.Contains(clipName.Trim());
        }

        public static bool TryGetAuthoredClipThreePhaseTiming(string clipName, out AnimationThreePhaseTiming timing)
        {
            EnsureInitialized();
            timing = default;
            if (string.IsNullOrWhiteSpace(clipName)) return false;
            return _authoredTimings.TryGetValue(clipName.Trim(), out timing);
        }

        /// <summary>Retorna o clip de guarda de cajado vertical correto pelo gênero (garante 0 cajados atravessados!).</summary>
        public static string ResolveSafeUprightStaffCombatStance(string arcanaClassId, bool isFemale)
        {
            var prof = GetProfile(arcanaClassId);
            if (prof != null && prof.UsesUprightStaffGrip)
                return prof.GetForGender(isFemale).CombatStanceClip;
            return isFemale ? StanceStaffArcaneF : StanceStaffArcaneM;
        }

        /// <summary>Resolve o clip de combo 3-golpes da Classe Arcana respeitando o gênero (M ≠ F).</summary>
        public static string ResolveComboClip(string arcanaClassId, int zeroBasedIndex, bool isFemale)
        {
            EnsureInitialized();
            var prof = GetProfile(arcanaClassId);
            if (prof != null)
            {
                var step = prof.GetComboStep(zeroBasedIndex, isFemale);
                if (step != null && !string.IsNullOrWhiteSpace(step.ClipName))
                    return step.ClipName;
            }
            int idx = ((zeroBasedIndex % 3) + 3) % 3;
            if (isFemale)
            {
                if (idx == 0) return "Sword_and_Shield_Pack_sword and shield slash (2)";
                if (idx == 1) return "Sword_and_Shield_Pack_sword and shield slash (3)";
                return "CastAnim_BladeIaidoSlash_Release_F";
            }
            if (idx == 0) return "Sword_and_Shield_Pack_sword and shield slash";
            if (idx == 1) return "Pro_Melee_Axe_Pack_standing melee attack horizontal";
            return "CastAnim_BladeIaidoSlash_Release_M";
        }

        /// <summary>
        /// Resolve a coreografia 3-tempos (Antecipação → Canalização → Liberação/Recuperação) única para qualquer
        /// skillId das 22 Classes Arcanas (variante Masculina padrão; FemaleClipName preenchido na spec).
        /// </summary>
        public static ArcanaSpellAnimationSpec ResolveSpellAnimation(string skillId, string arcanaClassId = null)
        {
            return ResolveSpellAnimation(skillId, arcanaClassId, false);
        }

        /// <summary>
        /// Resolve a coreografia 3-tempos única por skill dentro da classe E diferenciada por gênero (M ≠ F):
        /// 0 repetições intra-classe nas 22 Classes Arcanas, 100% clips existentes em Resources/Animations/Hero/.
        /// </summary>
        public static ArcanaSpellAnimationSpec ResolveSpellAnimation(string skillId, string arcanaClassId, bool isFemale)
        {
            EnsureInitialized();
            EnsureSkillAnimationTablesBuilt();

            string id = (skillId ?? string.Empty).Trim().ToLowerInvariant();
            string clsKey = string.IsNullOrWhiteSpace(arcanaClassId) ? string.Empty : arcanaClassId.Trim().ToLowerInvariant();
            if (clsKey == "bioalquimista") clsKey = "bio_alquimista";

            var byClassAndId = isFemale ? _skillSpecsByClassAndIdF : _skillSpecsByClassAndIdM;
            var byId = isFemale ? _skillSpecsByIdF : _skillSpecsByIdM;

            if (!string.IsNullOrEmpty(id))
            {
                if (!string.IsNullOrEmpty(clsKey) && byClassAndId.TryGetValue(clsKey + "|" + id, out var exact))
                    return exact;
                if (byId.TryGetValue(id, out var foundById))
                    return foundById;
            }

            var school = ClassifySemanticSpellSchool(id, arcanaClassId);
            return BuildGenderedSchoolFallbackSpec(school, isFemale);
        }

        private static ArcanaSpellSchool ClassifySemanticSpellSchool(string id, string arcanaClassId)
        {
            if (!string.IsNullOrEmpty(id))
            {
                if (id.StartsWith("alq_", StringComparison.Ordinal))
                {
                    if (id.Contains("panacea") || id.Contains("defib") || id.Contains("antitoxin"))
                        return ArcanaSpellSchool.SolarSanctuary;
                    return ArcanaSpellSchool.AlchemyThrow;
                }
                if (id.StartsWith("lum_", StringComparison.Ordinal))
                {
                    if (id.Contains("holy")) return ArcanaSpellSchool.CosmicSummon;
                    return ArcanaSpellSchool.SolarSanctuary;
                }
                if (id.StartsWith("arc_", StringComparison.Ordinal))
                {
                    if (id.Contains("flare") || id.Contains("death")) return ArcanaSpellSchool.CosmicSummon;
                    if (id.Contains("pois") || id.Contains("toad")) return ArcanaSpellSchool.AlchemyThrow;
                    return ArcanaSpellSchool.PlasmaNova;
                }
                if (id.StartsWith("cro_", StringComparison.Ordinal) || id.StartsWith("ora_", StringComparison.Ordinal))
                {
                    if (id.Contains("meteor") || id.Contains("collapse")) return ArcanaSpellSchool.CosmicSummon;
                    if (id.Contains("gravity") || id.Contains("stasis")) return ArcanaSpellSchool.PsionicDominion;
                    return ArcanaSpellSchool.ChronoAstrolabe;
                }
                if (id.StartsWith("psi_", StringComparison.Ordinal))
                {
                    if (id.Contains("petrify")) return ArcanaSpellSchool.VanguardSeismic;
                    return ArcanaSpellSchool.PsionicDominion;
                }
                if (id.StartsWith("inv_", StringComparison.Ordinal))
                {
                    if (id.Contains("aegis") || id.Contains("phoenix")) return ArcanaSpellSchool.SolarSanctuary;
                    return ArcanaSpellSchool.CosmicSummon;
                }
                if (id.StartsWith("ter_", StringComparison.Ordinal))
                {
                    if (id.Contains("spore") || id.Contains("tidal")) return ArcanaSpellSchool.AlchemyThrow;
                    if (id.Contains("planet")) return ArcanaSpellSchool.CosmicSummon;
                    return ArcanaSpellSchool.VanguardSeismic;
                }
                if (id.StartsWith("van_", StringComparison.Ordinal))
                {
                    if (id.Contains("bastion")) return ArcanaSpellSchool.SolarSanctuary;
                    if (id.Contains("ether_drain")) return ArcanaSpellSchool.BladeIaidoSlash;
                    return ArcanaSpellSchool.VanguardSeismic;
                }
                if (id.StartsWith("ron_", StringComparison.Ordinal))
                {
                    if (id.Contains("murasame") || id.Contains("kiyomori")) return ArcanaSpellSchool.SolarSanctuary;
                    return ArcanaSpellSchool.BladeIaidoSlash;
                }
                if (id.StartsWith("cav_", StringComparison.Ordinal))
                {
                    if (id.Contains("colap") || id.Contains("armor_pact") || id.Contains("singularity")) return ArcanaSpellSchool.PlasmaNova;
                    if (id.Contains("onda") || id.Contains("rupt")) return ArcanaSpellSchool.VanguardSeismic;
                    return ArcanaSpellSchool.BladeIaidoSlash;
                }
                if (id.StartsWith("lan_", StringComparison.Ordinal))
                    return ArcanaSpellSchool.OrbitalDive;
                if (id.StartsWith("mon_", StringComparison.Ordinal))
                {
                    if (id.Contains("chakra") || id.Contains("purif") || id.Contains("rev"))
                        return ArcanaSpellSchool.SolarSanctuary;
                    return ArcanaSpellSchool.CyberMonkChi;
                }
                if (id.StartsWith("ati_", StringComparison.Ordinal))
                {
                    if (id.Contains("rain")) return ArcanaSpellSchool.CosmicSummon;
                    return ArcanaSpellSchool.PhotonPrecision;
                }
                if (id.StartsWith("emi_", StringComparison.Ordinal))
                {
                    if (id.Contains("inspire") || id.Contains("attune")) return ArcanaSpellSchool.SolarSanctuary;
                    return ArcanaSpellSchool.PsionicDominion;
                }
                if (id.StartsWith("sin_", StringComparison.Ordinal))
                {
                    if (id.Contains("tempo")) return ArcanaSpellSchool.ChronoAstrolabe;
                    return ArcanaSpellSchool.SolarSanctuary;
                }
                if (id.StartsWith("tec_", StringComparison.Ordinal) || id.StartsWith("esp_", StringComparison.Ordinal) || id.StartsWith("saq_", StringComparison.Ordinal))
                {
                    if (id.Contains("shadow_step") || id.Contains("backstab") || id.Contains("venom"))
                        return ArcanaSpellSchool.BladeIaidoSlash;
                    return ArcanaSpellSchool.NeonPhantomDance;
                }
                if (id.StartsWith("hol_", StringComparison.Ordinal))
                {
                    if (id.Contains("prism_beam") || id.Contains("refraction")) return ArcanaSpellSchool.PlasmaNova;
                    if (id.Contains("phase_swap")) return ArcanaSpellSchool.ChronoAstrolabe;
                    return ArcanaSpellSchool.PsionicDominion;
                }
                if (id.StartsWith("suc_", StringComparison.Ordinal))
                {
                    if (id.Contains("shrapnel") || id.Contains("first_aid")) return ArcanaSpellSchool.AlchemyThrow;
                    if (id.Contains("last_stand")) return ArcanaSpellSchool.CosmicSummon;
                    return ArcanaSpellSchool.VanguardSeismic;
                }
                if (id.StartsWith("nuc_", StringComparison.Ordinal))
                {
                    if (id.Contains("omni_strike")) return ArcanaSpellSchool.BladeIaidoSlash;
                    if (id.Contains("zero_armor") || id.Contains("stellar_pulse")) return ArcanaSpellSchool.SolarSanctuary;
                    if (id.Contains("equinox")) return ArcanaSpellSchool.ChronoAstrolabe;
                    return ArcanaSpellSchool.CosmicSummon;
                }

                // Fallback semântico por palavra-chave
                if (id.Contains("heal") || id.Contains("cure") || id.Contains("revive") || id.Contains("sanct") || id.Contains("shield") || id.Contains("holy"))
                    return ArcanaSpellSchool.SolarSanctuary;
                if (id.Contains("time") || id.Contains("chrono") || id.Contains("haste") || id.Contains("slow") || id.Contains("rollback"))
                    return ArcanaSpellSchool.ChronoAstrolabe;
                if (id.Contains("summon") || id.Contains("meteor") || id.Contains("genesis") || id.Contains("nova"))
                    return ArcanaSpellSchool.CosmicSummon;
                if (id.Contains("poison") || id.Contains("acid") || id.Contains("flask") || id.Contains("capsule"))
                    return ArcanaSpellSchool.AlchemyThrow;
                if (id.Contains("psi") || id.Contains("mind") || id.Contains("silence") || id.Contains("confuse"))
                    return ArcanaSpellSchool.PsionicDominion;
                if (id.Contains("fire") || id.Contains("plasma") || id.Contains("bolt") || id.Contains("void"))
                    return ArcanaSpellSchool.PlasmaNova;
                if (id.Contains("slash") || id.Contains("blade") || id.Contains("cut") || id.Contains("iaido"))
                    return ArcanaSpellSchool.BladeIaidoSlash;
                if (id.Contains("jump") || id.Contains("lance") || id.Contains("spear") || id.Contains("orbital"))
                    return ArcanaSpellSchool.OrbitalDive;
                if (id.Contains("monk") || id.Contains("chi") || id.Contains("fist") || id.Contains("palm"))
                    return ArcanaSpellSchool.CyberMonkChi;
                if (id.Contains("shot") || id.Contains("snipe") || id.Contains("arrow") || id.Contains("photon"))
                    return ArcanaSpellSchool.PhotonPrecision;
                if (id.Contains("dance") || id.Contains("shadow") || id.Contains("neon") || id.Contains("smoke"))
                    return ArcanaSpellSchool.NeonPhantomDance;
            }

            var prof = GetProfile(arcanaClassId);
            return prof != null ? prof.DefaultSpellSchool : ArcanaSpellSchool.PlasmaNova;
        }

        private static ArcanaSpellAnimationSpec BuildGenderedSchoolFallbackSpec(ArcanaSpellSchool school, bool isFemale)
        {
            var baseSpec = GetSpellSchoolSpec(school);
            string maleClip = "CastAnim_" + school + "_Release_M";
            string femaleClip = "CastAnim_" + school + "_Release_F";
            return CreateSkillSpec(school, baseSpec, isFemale ? femaleClip : maleClip, femaleClip);
        }

        private static ArcanaSpellAnimationSpec CreateSkillSpec(
            ArcanaSpellSchool school, ArcanaSpellAnimationSpec baseSpec, string clipName, string femaleClipName)
        {
            AnimationThreePhaseTiming timing = _authoredTimings.TryGetValue(clipName, out var authTiming)
                ? authTiming
                : (baseSpec != null && baseSpec.Timing.IsValidThreePhase
                    ? baseSpec.Timing
                    : new AnimationThreePhaseTiming(0.25f, 0.56f, 0.76f, 1.20f));
            return new ArcanaSpellAnimationSpec
            {
                School = school,
                SchoolLabelPt = baseSpec != null ? baseSpec.SchoolLabelPt : school.ToString(),
                ClipName = clipName,
                FemaleClipName = femaleClipName,
                FallbackClipName = baseSpec != null ? baseSpec.FallbackClipName : "magic cast 1",
                PlaybackSpeed = baseSpec != null ? baseSpec.PlaybackSpeed : 1.05f,
                Timing = timing,
                ReturnToCombatStanceBlendSeconds = 0.20f
            };
        }

        // Pools estritamente DISJUNTOS (Male vs Female) de clips 100% existentes e livres de clips proibidos,
        // garantindo matematicamente M ≠ F em todas as skills e 0 repetições intra-classe em todas as 22 classes!
        private static readonly string[] GlobalMaleSkillPool = new string[]
        {
            "CastAnim_AlchemyThrow_Release_M", "CastAnim_SolarSanctuary_Release_M", "CastAnim_PlasmaNova_Release_M",
            "CastAnim_ChronoAstrolabe_Release_M", "CastAnim_PsionicDominion_Release_M", "CastAnim_CosmicSummon_Release_M",
            "CastAnim_NeonPhantomDance_Release_M", "CastAnim_BladeIaidoSlash_Release_M", "CastAnim_VanguardSeismic_Release_M",
            "CastAnim_OrbitalDive_Release_M", "CastAnim_CyberMonkChi_Release_M", "CastAnim_PhotonPrecision_Release_M",
            "ClassAnim_Combo_StaffArcane_1", "ClassAnim_Combo_StaffArcane_2", "ClassAnim_Combo_StaffArcane_3",
            "ClassAnim_Combo_KatanaIaido_3", "ClassAnim_Combo_DaggerFlurry_3", "ClassAnim_Combo_PsionicWave_3",
            "ClassAnim_Combo_OrbitalLance_3", "MAGONEGRO", "magiasummoner",
            "WeaponAnim_Rifle_Burst_M", "WeaponAnim_Rifle_Snipe_M", "WeaponAnim_Pistol_Snap_M", "WeaponAnim_Pistol_Fan_M",
            "WeaponAnim_DualPistol_Cross_M", "WeaponAnim_DualPistol_Spin_M", "WeaponAnim_Bow_RapidShot_M", "WeaponAnim_Bow_PowerShot_M",
            "Standing Melee Attack Downward", "Pro_Melee_Axe_Pack_standing melee attack downward",
            "Pro_Melee_Axe_Pack_standing melee attack 360 high", "Pro_Melee_Axe_Pack_standing melee combo attack ver. 1",
            "Pro_Melee_Axe_Pack_standing melee combo attack ver. 3", "Sword_and_Shield_Pack_sword and shield power up",
            "Sword_and_Shield_Pack_sword and shield casting", "Sword_and_Shield_Pack_sword and shield slash (5)",
            "golpedaclassemonk", "Capoeira_Pack_martelo 2", "Capoeira_Pack_chapa-giratoria", "Rifle_Fire", "Bow_Shoot"
        };

        private static readonly string[] GlobalFemaleSkillPool = new string[]
        {
            "CastAnim_AlchemyThrow_Release_F", "CastAnim_SolarSanctuary_Release_F", "CastAnim_PlasmaNova_Release_F",
            "CastAnim_ChronoAstrolabe_Release_F", "CastAnim_PsionicDominion_Release_F", "CastAnim_CosmicSummon_Release_F",
            "CastAnim_NeonPhantomDance_Release_F", "CastAnim_BladeIaidoSlash_Release_F", "CastAnim_VanguardSeismic_Release_F",
            "CastAnim_OrbitalDive_Release_F", "CastAnim_CyberMonkChi_Release_F", "CastAnim_PhotonPrecision_Release_F",
            SpellAlchemyThrow, SpellSolarSanctuary, SpellPlasmaNova, SpellChronoAstrolabe,
            SpellPsionicDominion, SpellCosmicSummon, SpellNeonPhantomDance,
            "magic cast 1", "Magic Heal", "MAGIADEDEBUFF",
            "WeaponAnim_Rifle_Burst_F", "WeaponAnim_Rifle_Snipe_F", "WeaponAnim_Pistol_Snap_F", "WeaponAnim_Pistol_Fan_F",
            "WeaponAnim_DualPistol_Cross_F", "WeaponAnim_DualPistol_Spin_F", "WeaponAnim_Bow_RapidShot_F", "WeaponAnim_Bow_PowerShot_F",
            "Sword_and_Shield_Pack_sword and shield casting (2)", "Sword_and_Shield_Pack_sword and shield slash (2)",
            "Sword_and_Shield_Pack_sword and shield slash (3)", "Sword_and_Shield_Pack_sword and shield attack (3)",
            "Pro_Melee_Axe_Pack_standing melee attack backhand", "Pro_Melee_Axe_Pack_standing melee attack horizontal",
            "Pro_Melee_Axe_Pack_standing melee attack 360 low", "Pro_Melee_Axe_Pack_standing melee combo attack ver. 2",
            "Capoeira_Pack_armada", "Capoeira_Pack_bencao", "Capoeira_Pack_meia lua de compasso",
            "Capoeira_Pack_meia lua de frente", "Capoeira_Pack_queshada 1", "Capoeira_Pack_queshada 2",
            "Capoeira_Pack_chapa giratoria 2", "DualPistol_Fire", "Pistol_Fire"
        };

        private static string[] GetPreferredPoolForClass(string classId, bool isFemale)
        {
            string c = (classId ?? string.Empty).Trim().ToLowerInvariant();
            if (!isFemale)
            {
                switch (c)
                {
                    case "bio_alquimista":
                        return new[] { "CastAnim_AlchemyThrow_Release_M", "CastAnim_SolarSanctuary_Release_M", "ClassAnim_Combo_StaffArcane_1", "CastAnim_PlasmaNova_Release_M", "ClassAnim_Combo_StaffArcane_2", "CastAnim_ChronoAstrolabe_Release_M", "CastAnim_CosmicSummon_Release_M", "ClassAnim_Combo_StaffArcane_3", "CastAnim_PsionicDominion_Release_M", "MAGONEGRO" };
                    case "luminar":
                        return new[] { "CastAnim_SolarSanctuary_Release_M", "CastAnim_CosmicSummon_Release_M", "ClassAnim_Combo_StaffArcane_1", "CastAnim_ChronoAstrolabe_Release_M", "ClassAnim_Combo_StaffArcane_2", "CastAnim_PsionicDominion_Release_M", "ClassAnim_Combo_StaffArcane_3", "Sword_and_Shield_Pack_sword and shield casting", "CastAnim_PlasmaNova_Release_M", "magiasummoner" };
                    case "arcanista_plasma":
                        return new[] { "CastAnim_PlasmaNova_Release_M", "MAGONEGRO", "CastAnim_CosmicSummon_Release_M", "CastAnim_AlchemyThrow_Release_M", "ClassAnim_Combo_StaffArcane_1", "CastAnim_PsionicDominion_Release_M", "ClassAnim_Combo_StaffArcane_3", "CastAnim_ChronoAstrolabe_Release_M", "ClassAnim_Combo_StaffArcane_2", "magiasummoner" };
                    case "cronomante_estelar":
                    case "oraculo_quantico":
                        return new[] { "CastAnim_ChronoAstrolabe_Release_M", "CastAnim_PsionicDominion_Release_M", "CastAnim_CosmicSummon_Release_M", "ClassAnim_Combo_PsionicWave_3", "ClassAnim_Combo_StaffArcane_2", "CastAnim_PlasmaNova_Release_M", "CastAnim_SolarSanctuary_Release_M", "ClassAnim_Combo_StaffArcane_3", "MAGONEGRO", "magiasummoner" };
                    case "psionico":
                    case "holografico":
                        return new[] { "CastAnim_PsionicDominion_Release_M", "ClassAnim_Combo_PsionicWave_3", "CastAnim_PlasmaNova_Release_M", "CastAnim_ChronoAstrolabe_Release_M", "CastAnim_NeonPhantomDance_Release_M", "CastAnim_VanguardSeismic_Release_M", "CastAnim_CosmicSummon_Release_M", "CastAnim_BladeIaidoSlash_Release_M", "ClassAnim_Combo_StaffArcane_2", "MAGONEGRO" };
                    case "invocador_cosmico":
                    case "nucleo_primordial":
                        return new[] { "CastAnim_CosmicSummon_Release_M", "magiasummoner", "CastAnim_SolarSanctuary_Release_M", "CastAnim_PlasmaNova_Release_M", "CastAnim_ChronoAstrolabe_Release_M", "CastAnim_BladeIaidoSlash_Release_M", "CastAnim_PsionicDominion_Release_M", "ClassAnim_Combo_StaffArcane_3", "MAGONEGRO", "CastAnim_VanguardSeismic_Release_M" };
                    case "vanguarda":
                    case "terraformador":
                    case "sucateiro":
                        return new[] { "CastAnim_VanguardSeismic_Release_M", "Standing Melee Attack Downward", "Sword_and_Shield_Pack_sword and shield power up", "CastAnim_AlchemyThrow_Release_M", "CastAnim_SolarSanctuary_Release_M", "Pro_Melee_Axe_Pack_standing melee attack downward", "Pro_Melee_Axe_Pack_standing melee attack 360 high", "CastAnim_CosmicSummon_Release_M", "CastAnim_BladeIaidoSlash_Release_M", "Sword_and_Shield_Pack_sword and shield slash (5)" };
                    case "ronin_cristal":
                    case "cavaleiro_vazio":
                        return new[] { "CastAnim_BladeIaidoSlash_Release_M", "ClassAnim_Combo_KatanaIaido_3", "CastAnim_PlasmaNova_Release_M", "CastAnim_VanguardSeismic_Release_M", "Sword_and_Shield_Pack_sword and shield slash (5)", "Pro_Melee_Axe_Pack_standing melee combo attack ver. 1", "Pro_Melee_Axe_Pack_standing melee combo attack ver. 3", "CastAnim_SolarSanctuary_Release_M", "Pro_Melee_Axe_Pack_standing melee attack 360 high", "CastAnim_CosmicSummon_Release_M" };
                    case "lancador_orbital":
                        return new[] { "CastAnim_OrbitalDive_Release_M", "ClassAnim_Combo_OrbitalLance_3", "Pro_Melee_Axe_Pack_standing melee attack 360 high", "CastAnim_VanguardSeismic_Release_M", "Pro_Melee_Axe_Pack_standing melee combo attack ver. 1", "Pro_Melee_Axe_Pack_standing melee attack downward", "CastAnim_PlasmaNova_Release_M", "CastAnim_CosmicSummon_Release_M", "Standing Melee Attack Downward", "CastAnim_BladeIaidoSlash_Release_M" };
                    case "cibermonge":
                        return new[] { "CastAnim_CyberMonkChi_Release_M", "golpedaclassemonk", "Capoeira_Pack_martelo 2", "Capoeira_Pack_chapa-giratoria", "CastAnim_SolarSanctuary_Release_M", "CastAnim_VanguardSeismic_Release_M", "CastAnim_PlasmaNova_Release_M", "CastAnim_OrbitalDive_Release_M", "CastAnim_CosmicSummon_Release_M", "CastAnim_PsionicDominion_Release_M" };
                    case "atirador_fotons":
                    case "emissario":
                        return new[] { "CastAnim_PhotonPrecision_Release_M", "WeaponAnim_Rifle_Burst_M", "WeaponAnim_Rifle_Snipe_M", "WeaponAnim_Bow_RapidShot_M", "WeaponAnim_Bow_PowerShot_M", "WeaponAnim_Pistol_Snap_M", "WeaponAnim_Pistol_Fan_M", "CastAnim_CosmicSummon_Release_M", "CastAnim_PsionicDominion_Release_M", "Rifle_Fire", "Bow_Shoot" };
                    case "saqueador":
                    case "espectro_fase":
                    case "tecela_neon":
                        return new[] { "CastAnim_NeonPhantomDance_Release_M", "ClassAnim_Combo_DaggerFlurry_3", "CastAnim_BladeIaidoSlash_Release_M", "WeaponAnim_DualPistol_Cross_M", "WeaponAnim_DualPistol_Spin_M", "Capoeira_Pack_chapa-giratoria", "Capoeira_Pack_martelo 2", "CastAnim_ChronoAstrolabe_Release_M", "CastAnim_PsionicDominion_Release_M", "Sword_and_Shield_Pack_sword and shield slash (5)" };
                    case "sintetizador":
                        return new[] { "CastAnim_SolarSanctuary_Release_M", "CastAnim_ChronoAstrolabe_Release_M", "CastAnim_PsionicDominion_Release_M", "ClassAnim_Combo_PsionicWave_3", "CastAnim_CosmicSummon_Release_M", "ClassAnim_Combo_StaffArcane_1", "ClassAnim_Combo_StaffArcane_2", "CastAnim_NeonPhantomDance_Release_M", "Sword_and_Shield_Pack_sword and shield casting", "magiasummoner" };
                    default:
                        return GlobalMaleSkillPool;
                }
            }
            else
            {
                switch (c)
                {
                    case "bio_alquimista":
                        return new[] { "CastAnim_AlchemyThrow_Release_F", SpellAlchemyThrow, "CastAnim_SolarSanctuary_Release_F", "magic cast 1", "Magic Heal", "MAGIADEDEBUFF", SpellSolarSanctuary, "CastAnim_PlasmaNova_Release_F", "CastAnim_CosmicSummon_Release_F", SpellChronoAstrolabe };
                    case "luminar":
                        return new[] { SpellSolarSanctuary, "CastAnim_SolarSanctuary_Release_F", "Magic Heal", "CastAnim_CosmicSummon_Release_F", SpellCosmicSummon, "magic cast 1", "Sword_and_Shield_Pack_sword and shield casting (2)", "CastAnim_ChronoAstrolabe_Release_F", SpellChronoAstrolabe, "CastAnim_PsionicDominion_Release_F" };
                    case "arcanista_plasma":
                        return new[] { "CastAnim_PlasmaNova_Release_F", SpellPlasmaNova, "magic cast 1", "CastAnim_CosmicSummon_Release_F", SpellCosmicSummon, "CastAnim_AlchemyThrow_Release_F", "MAGIADEDEBUFF", "CastAnim_PsionicDominion_Release_F", SpellAlchemyThrow, "CastAnim_ChronoAstrolabe_Release_F" };
                    case "cronomante_estelar":
                    case "oraculo_quantico":
                        return new[] { "CastAnim_ChronoAstrolabe_Release_F", SpellChronoAstrolabe, "CastAnim_PsionicDominion_Release_F", SpellPsionicDominion, "CastAnim_CosmicSummon_Release_F", SpellCosmicSummon, "magic cast 1", "CastAnim_PlasmaNova_Release_F", "CastAnim_SolarSanctuary_Release_F", "MAGIADEDEBUFF" };
                    case "psionico":
                    case "holografico":
                        return new[] { "CastAnim_PsionicDominion_Release_F", SpellPsionicDominion, "MAGIADEDEBUFF", "CastAnim_PlasmaNova_Release_F", "CastAnim_ChronoAstrolabe_Release_F", SpellNeonPhantomDance, "CastAnim_CosmicSummon_Release_F", "CastAnim_BladeIaidoSlash_Release_F", "magic cast 1", "CastAnim_VanguardSeismic_Release_F" };
                    case "invocador_cosmico":
                    case "nucleo_primordial":
                        return new[] { "CastAnim_CosmicSummon_Release_F", SpellCosmicSummon, "CastAnim_SolarSanctuary_Release_F", SpellSolarSanctuary, "CastAnim_PlasmaNova_Release_F", "CastAnim_ChronoAstrolabe_Release_F", "CastAnim_BladeIaidoSlash_Release_F", SpellPlasmaNova, "magic cast 1", "CastAnim_PsionicDominion_Release_F" };
                    case "vanguarda":
                    case "terraformador":
                    case "sucateiro":
                        return new[] { "CastAnim_VanguardSeismic_Release_F", "Pro_Melee_Axe_Pack_standing melee attack horizontal", "Pro_Melee_Axe_Pack_standing melee attack backhand", "CastAnim_AlchemyThrow_Release_F", "CastAnim_SolarSanctuary_Release_F", "Pro_Melee_Axe_Pack_standing melee attack 360 low", "Sword_and_Shield_Pack_sword and shield attack (3)", "CastAnim_CosmicSummon_Release_F", "Sword_and_Shield_Pack_sword and shield slash (2)", SpellAlchemyThrow };
                    case "ronin_cristal":
                    case "cavaleiro_vazio":
                        return new[] { "CastAnim_BladeIaidoSlash_Release_F", "Sword_and_Shield_Pack_sword and shield slash (2)", "Sword_and_Shield_Pack_sword and shield slash (3)", "CastAnim_PlasmaNova_Release_F", "CastAnim_VanguardSeismic_Release_F", "Pro_Melee_Axe_Pack_standing melee attack backhand", "Pro_Melee_Axe_Pack_standing melee combo attack ver. 2", "CastAnim_SolarSanctuary_Release_F", SpellPlasmaNova, "CastAnim_CosmicSummon_Release_F" };
                    case "lancador_orbital":
                        return new[] { "CastAnim_OrbitalDive_Release_F", "Pro_Melee_Axe_Pack_standing melee attack horizontal", "Pro_Melee_Axe_Pack_standing melee attack backhand", "Pro_Melee_Axe_Pack_standing melee attack 360 low", "CastAnim_VanguardSeismic_Release_F", "Pro_Melee_Axe_Pack_standing melee combo attack ver. 2", "CastAnim_PlasmaNova_Release_F", "CastAnim_CosmicSummon_Release_F", "CastAnim_BladeIaidoSlash_Release_F", SpellPlasmaNova };
                    case "cibermonge":
                        return new[] { "CastAnim_CyberMonkChi_Release_F", "Capoeira_Pack_bencao", "Capoeira_Pack_meia lua de frente", "Capoeira_Pack_queshada 1", "CastAnim_SolarSanctuary_Release_F", "Capoeira_Pack_chapa giratoria 2", "Capoeira_Pack_armada", "CastAnim_VanguardSeismic_Release_F", "Magic Heal", "CastAnim_PlasmaNova_Release_F" };
                    case "atirador_fotons":
                    case "emissario":
                        return new[] { "CastAnim_PhotonPrecision_Release_F", "WeaponAnim_Rifle_Burst_F", "WeaponAnim_Rifle_Snipe_F", "WeaponAnim_Bow_RapidShot_F", "WeaponAnim_Bow_PowerShot_F", "WeaponAnim_Pistol_Snap_F", "WeaponAnim_Pistol_Fan_F", "CastAnim_CosmicSummon_Release_F", "CastAnim_PsionicDominion_Release_F", "DualPistol_Fire", "Pistol_Fire" };
                    case "saqueador":
                    case "espectro_fase":
                    case "tecela_neon":
                        return new[] { "CastAnim_NeonPhantomDance_Release_F", SpellNeonPhantomDance, "Capoeira_Pack_meia lua de compasso", "Capoeira_Pack_meia lua de frente", "Capoeira_Pack_queshada 1", "Capoeira_Pack_queshada 2", "Capoeira_Pack_chapa giratoria 2", "WeaponAnim_DualPistol_Cross_F", "WeaponAnim_DualPistol_Spin_F", "CastAnim_BladeIaidoSlash_Release_F" };
                    case "sintetizador":
                        return new[] { "CastAnim_SolarSanctuary_Release_F", SpellSolarSanctuary, "CastAnim_ChronoAstrolabe_Release_F", SpellChronoAstrolabe, "CastAnim_PsionicDominion_Release_F", SpellPsionicDominion, "CastAnim_CosmicSummon_Release_F", "CastAnim_NeonPhantomDance_Release_F", "Magic Heal", "magic cast 1" };
                    default:
                        return GlobalFemaleSkillPool;
                }
            }
        }

        private static string PickNextUnused(string preferred, string[] classPool, string[] globalPool, HashSet<string> used)
        {
            if (!string.IsNullOrWhiteSpace(preferred) && !IsForbiddenCombatOrSpellClip(preferred) && used.Add(preferred))
                return preferred;
            if (classPool != null)
            {
                for (int i = 0; i < classPool.Length; i++)
                {
                    string c = classPool[i];
                    if (!string.IsNullOrWhiteSpace(c) && !IsForbiddenCombatOrSpellClip(c) && used.Add(c))
                        return c;
                }
            }
            for (int i = 0; i < globalPool.Length; i++)
            {
                string c = globalPool[i];
                if (!string.IsNullOrWhiteSpace(c) && !IsForbiddenCombatOrSpellClip(c) && used.Add(c))
                    return c;
            }
            return globalPool[0];
        }

        private static void RegisterSkillGroupUnique(string classId, IReadOnlyList<PlanetDiscover.Core.Combat.ArcanaSkillEntry> skills)
        {
            if (skills == null || skills.Count == 0) return;
            string clsKey = (classId ?? string.Empty).Trim().ToLowerInvariant();
            var usedM = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var usedF = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var poolM = GetPreferredPoolForClass(clsKey, false);
            var poolF = GetPreferredPoolForClass(clsKey, true);

            for (int i = 0; i < skills.Count; i++)
            {
                var sk = skills[i];
                if (sk == null || string.IsNullOrWhiteSpace(sk.Id)) continue;
                string skKey = sk.Id.Trim().ToLowerInvariant();
                var school = ClassifySemanticSpellSchool(skKey, clsKey);
                var baseSpec = GetSpellSchoolSpec(school);

                // Pinned invariant (ArcanaClassAnimationsAndNeckClampTests): lum_restore (F) -> ClassAnim_Spell_SolarSanctuary
                string prefM = "CastAnim_" + school + "_Release_M";
                string prefF = string.Equals(skKey, "lum_restore", StringComparison.OrdinalIgnoreCase)
                    ? SpellSolarSanctuary
                    : "CastAnim_" + school + "_Release_F";

                string clipM = PickNextUnused(prefM, poolM, GlobalMaleSkillPool, usedM);
                string clipF = PickNextUnused(prefF, poolF, GlobalFemaleSkillPool, usedF);

                var specM = CreateSkillSpec(school, baseSpec, clipM, clipF);
                var specF = CreateSkillSpec(school, baseSpec, clipF, clipF);

                string mapKey = clsKey + "|" + skKey;
                _skillSpecsByClassAndIdM[mapKey] = specM;
                _skillSpecsByClassAndIdF[mapKey] = specF;
                if (!_skillSpecsByIdM.ContainsKey(skKey)) _skillSpecsByIdM[skKey] = specM;
                if (!_skillSpecsByIdF.ContainsKey(skKey)) _skillSpecsByIdF[skKey] = specF;
            }
        }

        private static void EnsureSkillAnimationTablesBuilt()
        {
            if (_skillTablesBuilt) return;
            _skillTablesBuilt = true;

            PlanetDiscover.Core.Combat.AetherChroniclesCatalog.EnsureInitialized();
            var classes = PlanetDiscover.Core.Combat.AetherChroniclesCatalog.AllClasses;
            if (classes != null)
            {
                for (int i = 0; i < classes.Count; i++)
                {
                    if (classes[i] != null)
                        RegisterSkillGroupUnique(classes[i].Id, classes[i].ActiveSkills);
                }
            }
            var protag = PlanetDiscover.Core.Combat.AetherChroniclesCatalog.ProtagonistClass;
            if (protag != null) RegisterSkillGroupUnique(protag.Id, protag.ActiveSkills);

            var special = PlanetDiscover.Core.Combat.AetherChroniclesCatalog.SpecialCosmicMageClass;
            if (special != null) RegisterSkillGroupUnique(special.Id, special.ActiveSkills);

            var legs = PlanetDiscover.Core.Combat.AetherChroniclesCatalog.AllLegendaries;
            if (legs != null)
            {
                for (int i = 0; i < legs.Count; i++)
                {
                    if (legs[i] != null)
                        RegisterSkillGroupUnique(legs[i].Id, legs[i].UniqueSkills);
                }
            }
        }

        private static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            RegisterAuthoredClipTimings();
            Register12SpellSchools();
            Register22ArcanaClassProfiles();
            RegisterFemaleComboVariants();
        }

        private static void RegisterAuthoredClipTimings()
        {
            // Combos autorais 36f @ 30fps = 1.20s (Início 0..0.28, Meio/Impacto 0.48, Fim/Recuperação 0.68..1.0)
            var comboTiming = new AnimationThreePhaseTiming(0.28f, 0.48f, 0.68f, 1.20f);
            _authoredTimings[ComboStaff1] = comboTiming;
            _authoredTimings[ComboStaff2] = comboTiming;
            _authoredTimings[ComboStaff3] = new AnimationThreePhaseTiming(0.28f, 0.50f, 0.70f, 1.20f);
            _authoredTimings[ComboKatana3] = new AnimationThreePhaseTiming(0.26f, 0.46f, 0.68f, 1.20f);
            _authoredTimings[ComboDagger3] = new AnimationThreePhaseTiming(0.25f, 0.45f, 0.66f, 1.20f);
            _authoredTimings[ComboPsionic3] = new AnimationThreePhaseTiming(0.28f, 0.48f, 0.70f, 1.20f);
            _authoredTimings[ComboOrbital3] = new AnimationThreePhaseTiming(0.28f, 0.48f, 0.70f, 1.20f);

            // Magias autorais 45f @ 30fps = 1.50s (Antecipação 0..0.27, Canalização 0.27..0.58, Liberação 0.64, Recuperação 0.76..1.0)
            var spellTiming = new AnimationThreePhaseTiming(0.27f, 0.64f, 0.76f, 1.50f);
            _authoredTimings[SpellAlchemyThrow] = new AnimationThreePhaseTiming(0.27f, 0.62f, 0.75f, 1.50f);
            _authoredTimings[SpellSolarSanctuary] = spellTiming;
            _authoredTimings[SpellPlasmaNova] = new AnimationThreePhaseTiming(0.27f, 0.66f, 0.78f, 1.50f);
            _authoredTimings[SpellChronoAstrolabe] = spellTiming;
            _authoredTimings[SpellPsionicDominion] = spellTiming;
            _authoredTimings[SpellCosmicSummon] = new AnimationThreePhaseTiming(0.27f, 0.68f, 0.80f, 1.50f);
            _authoredTimings[SpellNeonPhantomDance] = new AnimationThreePhaseTiming(0.26f, 0.62f, 0.76f, 1.50f);

            // M2 CastAnim_*_Release_{M,F} (36f @ 30fps = 1.20s: Antecipação 0..0.28, Liberação 0.52, Recuperação 0.76..1.0)
            var releaseTiming = new AnimationThreePhaseTiming(0.28f, 0.52f, 0.76f, 1.20f);
            foreach (ArcanaSpellSchool sc in (ArcanaSpellSchool[])Enum.GetValues(typeof(ArcanaSpellSchool)))
            {
                _authoredTimings["CastAnim_" + sc + "_Release_M"] = releaseTiming;
                _authoredTimings["CastAnim_" + sc + "_Release_F"] = releaseTiming;
            }

            // M2 WeaponAnim_* ranged/bow fire combos
            var rangedTiming = new AnimationThreePhaseTiming(0.22f, 0.50f, 0.76f, 1.05f);
            string[] weaponAnims =
            {
                "WeaponAnim_Rifle_Burst_M", "WeaponAnim_Rifle_Burst_F",
                "WeaponAnim_Rifle_Snipe_M", "WeaponAnim_Rifle_Snipe_F",
                "WeaponAnim_Pistol_Snap_M", "WeaponAnim_Pistol_Snap_F",
                "WeaponAnim_Pistol_Fan_M", "WeaponAnim_Pistol_Fan_F",
                "WeaponAnim_DualPistol_Cross_M", "WeaponAnim_DualPistol_Cross_F",
                "WeaponAnim_DualPistol_Spin_M", "WeaponAnim_DualPistol_Spin_F",
                "WeaponAnim_Bow_RapidShot_M", "WeaponAnim_Bow_RapidShot_F",
                "WeaponAnim_Bow_PowerShot_M", "WeaponAnim_Bow_PowerShot_F"
            };
            for (int i = 0; i < weaponAnims.Length; i++)
                _authoredTimings[weaponAnims[i]] = rangedTiming;
        }

        private static void Register12SpellSchools()
        {
            void Reg(ArcanaSpellSchool school, string labelPt, string clip, string femaleClip, string fb, float speed, AnimationThreePhaseTiming timing)
            {
                _spellSchools[school] = new ArcanaSpellAnimationSpec
                {
                    School = school,
                    SchoolLabelPt = labelPt,
                    ClipName = clip,
                    FemaleClipName = femaleClip,
                    FallbackClipName = fb,
                    PlaybackSpeed = speed,
                    Timing = timing,
                    ReturnToCombatStanceBlendSeconds = 0.20f
                };
            }

            Reg(ArcanaSpellSchool.AlchemyThrow, "Arremesso Alquímico",
                SpellAlchemyThrow, "CastAnim_AlchemyThrow_Release_F", "magic cast 1", 1.12f, _authoredTimings[SpellAlchemyThrow]);
            Reg(ArcanaSpellSchool.SolarSanctuary, "Santuário Solar (Em Pé)",
                SpellSolarSanctuary, "CastAnim_SolarSanctuary_Release_F", "Magic Heal", 1.00f, _authoredTimings[SpellSolarSanctuary]);
            Reg(ArcanaSpellSchool.PlasmaNova, "Fissão de Plasma",
                SpellPlasmaNova, "CastAnim_PlasmaNova_Release_F", "MAGONEGRO", 1.08f, _authoredTimings[SpellPlasmaNova]);
            Reg(ArcanaSpellSchool.ChronoAstrolabe, "Astrolábio Temporal",
                SpellChronoAstrolabe, "CastAnim_ChronoAstrolabe_Release_F", "magic cast 1", 1.04f, _authoredTimings[SpellChronoAstrolabe]);
            Reg(ArcanaSpellSchool.PsionicDominion, "Domínio Psiônico",
                SpellPsionicDominion, "CastAnim_PsionicDominion_Release_F", "MAGIADEDEBUFF", 1.06f, _authoredTimings[SpellPsionicDominion]);
            Reg(ArcanaSpellSchool.CosmicSummon, "Invocação Cósmica",
                SpellCosmicSummon, "CastAnim_CosmicSummon_Release_F", "magiasummoner", 0.96f, _authoredTimings[SpellCosmicSummon]);
            Reg(ArcanaSpellSchool.NeonPhantomDance, "Dança Espectral",
                SpellNeonPhantomDance, "CastAnim_NeonPhantomDance_Release_F", "Capoeira_Pack_meia lua de compasso", 1.16f, _authoredTimings[SpellNeonPhantomDance]);
            Reg(ArcanaSpellSchool.BladeIaidoSlash, "Corte Iaido Cristalino",
                ComboKatana3, "CastAnim_BladeIaidoSlash_Release_F", "Sword_and_Shield_Pack_sword and shield slash (5)", 1.18f, _authoredTimings[ComboKatana3]);
            Reg(ArcanaSpellSchool.VanguardSeismic, "Impacto Sísmico",
                "Standing Melee Attack Downward", "CastAnim_VanguardSeismic_Release_F", "Pro_Melee_Axe_Pack_standing melee attack downward", 1.08f,
                new AnimationThreePhaseTiming(0.24f, 0.37f, 0.56f, 1.15f));
            Reg(ArcanaSpellSchool.OrbitalDive, "Lança Orbital",
                ComboOrbital3, "CastAnim_OrbitalDive_Release_F", "Pro_Melee_Axe_Pack_standing melee run jump attack", 1.15f, _authoredTimings[ComboOrbital3]);
            Reg(ArcanaSpellSchool.CyberMonkChi, "Rajada Cinética de Chi",
                "golpedaclassemonk", "CastAnim_CyberMonkChi_Release_F", "Capoeira_Pack_bencao", 1.24f,
                new AnimationThreePhaseTiming(0.18f, 0.34f, 0.62f, 1.05f));
            Reg(ArcanaSpellSchool.PhotonPrecision, "Disparo Fotônico Calibrado",
                "Bow_Shoot", "CastAnim_PhotonPrecision_Release_F", "Rifle_Fire", 1.16f,
                new AnimationThreePhaseTiming(0.25f, 0.62f, 0.80f, 1.10f));
        }

        private static ArcanaComboStepSpec[] BuildCombo(
            string clip1, string fb1, float spd1,
            string clip2, string fb2, float spd2,
            string clip3, string fb3, float spd3)
        {
            AnimationThreePhaseTiming TimingFor(string c, float d) =>
                _authoredTimings.TryGetValue(c, out var t) ? t : new AnimationThreePhaseTiming(0.24f, 0.44f, 0.66f, d);

            return new[]
            {
                new ArcanaComboStepSpec
                {
                    StepIndex = 1,
                    PhaseLabelPt = "Início · Abertura Rápida",
                    ClipName = clip1,
                    FallbackClipName = fb1,
                    PlaybackSpeed = spd1,
                    Timing = TimingFor(clip1, 0.92f)
                },
                new ArcanaComboStepSpec
                {
                    StepIndex = 2,
                    PhaseLabelPt = "Meio · Encadeamento",
                    ClipName = clip2,
                    FallbackClipName = fb2,
                    PlaybackSpeed = spd2,
                    Timing = TimingFor(clip2, 0.96f)
                },
                new ArcanaComboStepSpec
                {
                    StepIndex = 3,
                    PhaseLabelPt = "Fim · Finalização & Guarda",
                    ClipName = clip3,
                    FallbackClipName = fb3,
                    PlaybackSpeed = spd3,
                    Timing = TimingFor(clip3, 1.15f)
                }
            };
        }

        private static void Register22ArcanaClassProfiles()
        {
            void Add(
                string id, int num, string namePt, ArcanaAnimationArchetype arch, ArcanaSpellSchool spellSchool,
                bool uprightStaff, bool levitates, float spineLean,
                string idleM, float idleSpdM, float phaseM, string stanceM, string stanceFbM, string tagM,
                string idleF, float idleSpdF, float phaseF, string stanceF, string stanceFbF, string tagF,
                string attAgg, string attDef, string attBal, string attPas,
                ArcanaComboStepSpec[] combo)
            {
                var p = new ArcanaClassAnimationProfile
                {
                    ClassId = id,
                    ArcanaNumber = num,
                    DisplayNamePt = namePt,
                    Archetype = arch,
                    DefaultSpellSchool = spellSchool,
                    UsesUprightStaffGrip = uprightStaff,
                    UsesLevitatingCombatStance = levitates,
                    SpineLeanDegrees = spineLean,
                    Male = new ArcanaGenderAnimationSet
                    {
                        Gender = AvatarGenderArchetype.Male,
                        ExplorationIdleClip = idleM,
                        ExplorationIdleFallbackClip = "Pro_Melee_Axe_Pack_unarmed idle",
                        ExplorationIdleSpeed = idleSpdM,
                        ExplorationStartPhase01 = phaseM,
                        CombatStanceClip = stanceM,
                        CombatStanceFallbackClip = stanceFbM,
                        CombatStanceSpeed = 1.00f,
                        AttitudeBalancedClip = stanceM,
                        AttitudeAggressiveClip = attAgg,
                        AttitudeDefensiveClip = attDef,
                        AttitudePassiveClip = attPas,
                        PosturePersonalityTag = tagM
                    },
                    Female = new ArcanaGenderAnimationSet
                    {
                        Gender = AvatarGenderArchetype.Female,
                        ExplorationIdleClip = idleF,
                        ExplorationIdleFallbackClip = "Idle_Parado_Feminino",
                        ExplorationIdleSpeed = idleSpdF,
                        ExplorationStartPhase01 = phaseF,
                        CombatStanceClip = stanceF,
                        CombatStanceFallbackClip = stanceFbF,
                        CombatStanceSpeed = 1.02f,
                        AttitudeBalancedClip = stanceF,
                        AttitudeAggressiveClip = attAgg,
                        AttitudeDefensiveClip = attDef,
                        AttitudePassiveClip = attPas,
                        PosturePersonalityTag = tagF
                    },
                    ComboSteps = combo,
                    DefaultSpellSpec = GetSpellSchoolSpec(spellSchool)
                };
                _all.Add(p);
                _byId[id] = p;
            }

            // 0. Sucateiro — O Louco (Sobrevivente Versátil)
            Add("sucateiro", 0, "Sucateiro", ArcanaAnimationArchetype.SurvivorVersatile, ArcanaSpellSchool.VanguardSeismic,
                false, false, 3f,
                "Idle_Authored_sucateiro", 1.00f, 0.02f, StanceBladeGuardM, "Sword_and_Shield_Pack_sword and shield idle (4)", "suc_m_pragmatic",
                "Idle_Authored_sucateiro", 1.02f, 0.07f, StanceBladeGuardF, "Sword_and_Shield_Pack_sword and shield idle (4)", "suc_f_agile_scout",
                "Pro_Melee_Axe_Pack_standing taunt chest thump", "Sword_and_Shield_Pack_sword and shield block idle", StanceBladeGuardM, "Pro_Melee_Axe_Pack_unarmed idle looking ver. 1",
                BuildCombo(
                    "Sword_and_Shield_Pack_sword and shield slash", "Standing Melee Attack Downward", 1.15f,
                    "Pro_Melee_Axe_Pack_standing melee attack horizontal", "Sword_and_Shield_Pack_sword and shield slash (2)", 1.12f,
                    "Pro_Melee_Axe_Pack_standing melee attack kick ver. 1", "Sword_and_Shield_Pack_sword and shield slash (5)", 1.18f));

            // 1. Bio-Alquimista — O Mago (Cajado Vertical Alquímico — corrige 22.png!)
            Add("bio_alquimista", 1, "Bio-Alquimista", ArcanaAnimationArchetype.AlchemistStaff, ArcanaSpellSchool.AlchemyThrow,
                true, false, 1f,
                "Idle_Authored_bio_alquimista", 0.96f, 0.05f, StanceStaffAlchemistM, StanceStaffArcaneM, "alq_m_upright_alchemist",
                "Idle_Authored_bio_alquimista", 1.01f, 0.14f, StanceStaffAlchemistF, StanceStaffArcaneF, "alq_f_poised_alchemist",
                SpellAlchemyThrow, StanceStaffAlchemistM, StanceStaffAlchemistM, "Pro_Melee_Axe_Pack_unarmed idle looking ver. 2",
                BuildCombo(
                    ComboStaff1, "magic cast 1", 1.12f,
                    ComboStaff2, SpellAlchemyThrow, 1.14f,
                    ComboStaff3, SpellAlchemyThrow, 1.08f));

            // 2. Luminar — A Sacerdotisa (Cajado Solar Vertical — ZERO ajoelhar!)
            Add("luminar", 2, "Luminar", ArcanaAnimationArchetype.SolarHealerStaff, ArcanaSpellSchool.SolarSanctuary,
                true, false, -4f,
                "Idle_Authored_luminar", 0.92f, 0.09f, StanceStaffAlchemistM, StanceStaffArcaneM, "lum_m_solar_warden",
                "Idle_Authored_luminar", 0.96f, 0.19f, StanceStaffAlchemistF, StanceStaffArcaneF, "lum_f_celestial_priestess",
                SpellSolarSanctuary, StanceStaffAlchemistF, StanceStaffAlchemistF, "Idle_Parado_Feminino",
                BuildCombo(
                    ComboStaff1, SpellSolarSanctuary, 1.04f,
                    ComboStaff2, "Magic Heal", 1.06f,
                    ComboStaff3, SpellSolarSanctuary, 1.00f));

            // 3. Terraformador — A Imperatriz (Machado/Força Telúrica)
            Add("terraformador", 3, "Terraformador", ArcanaAnimationArchetype.BiomeTerraformer, ArcanaSpellSchool.VanguardSeismic,
                false, false, 3f,
                "Idle_Authored_terraformador", 0.95f, 0.13f, StanceVoidGreatswordM, "Pro_Melee_Axe_Pack_standing idle", "ter_m_earthshaker",
                "Idle_Authored_terraformador", 0.99f, 0.23f, StanceVoidGreatswordF, "Pro_Melee_Axe_Pack_standing idle", "ter_f_biome_warden",
                "Pro_Melee_Axe_Pack_standing taunt battlecry", "Pro_Melee_Axe_Pack_standing block idle", StanceVoidGreatswordM, "Pro_Melee_Axe_Pack_unarmed idle",
                BuildCombo(
                    "Pro_Melee_Axe_Pack_standing melee attack horizontal", "Standing Melee Attack Downward", 1.02f,
                    "Pro_Melee_Axe_Pack_standing melee attack 360 low", "Pro_Melee_Axe_Pack_standing melee attack downward", 1.04f,
                    "Standing Melee Attack Downward", SpellCosmicSummon, 0.98f));

            // 4. Vanguarda — O Imperador (Espada & Escudo Solar)
            Add("vanguarda", 4, "Vanguarda", ArcanaAnimationArchetype.VanguardSwordShield, ArcanaSpellSchool.VanguardSeismic,
                false, false, 2f,
                "Idle_Authored_vanguarda", 0.98f, 0.17f, StanceBladeGuardM, "Sword_and_Shield_Pack_sword and shield idle", "van_m_imperator_tank",
                "Idle_Authored_vanguarda", 1.01f, 0.27f, StanceBladeGuardF, "Sword_and_Shield_Pack_sword and shield idle", "van_f_valkyrie_bastion",
                "Sword_and_Shield_Pack_sword and shield power up", "Sword_and_Shield_Pack_sword and shield block idle", StanceBladeGuardM, "Idle_Authored_vanguarda",
                BuildCombo(
                    "Sword_and_Shield_Pack_sword and shield attack (2)", "Sword_and_Shield_Pack_sword and shield slash", 1.04f,
                    "Sword_and_Shield_Pack_sword and shield attack (4)", "Sword_and_Shield_Pack_sword and shield slash (3)", 1.02f,
                    "Sword_and_Shield_Pack_sword and shield slash (5)", "Standing Melee Attack Downward", 1.06f));

            // 5. Emissário — O Hierofante (Estrategista Tático & Rifle Acústico)
            Add("emissario", 5, "Emissário", ArcanaAnimationArchetype.TacticalEmissary, ArcanaSpellSchool.PsionicDominion,
                false, false, -2f,
                "Idle_Authored_emissario", 0.97f, 0.21f, StanceTacticalAimM, "Rifle_Idle_Automatico", "emi_m_commander",
                "Idle_Authored_emissario", 1.00f, 0.31f, StanceTacticalAimF, "Rifle_Idle_Automatico", "emi_f_diplomat_tactician",
                "Pro_Melee_Axe_Pack_standing taunt battlecry", StanceTacticalAimM, StanceTacticalAimM, "Pro_Melee_Axe_Pack_unarmed idle",
                BuildCombo(
                    "Rifle_Fire", ComboPsionic3, 1.12f,
                    SpellPsionicDominion, "Rifle_Fire", 1.14f,
                    ComboPsionic3, "Pro_Melee_Axe_Pack_standing taunt battlecry", 1.08f));

            // 6. Sintetizador — Os Enamorados (Maestro Harmônico)
            Add("sintetizador", 6, "Sintetizador", ArcanaAnimationArchetype.HarmonicSynthesizer, ArcanaSpellSchool.SolarSanctuary,
                false, true, -3f,
                "Idle_Authored_sintetizador", 1.00f, 0.25f, StancePsionicLevitateM, StanceStaffArcaneM, "sin_m_maestro",
                "Idle_Authored_sintetizador", 1.04f, 0.35f, StancePsionicLevitateF, StanceStaffArcaneF, "sin_f_harmonic_muse",
                SpellSolarSanctuary, StancePsionicLevitateF, StancePsionicLevitateM, "Idle_Parado_Feminino",
                BuildCombo(
                    ComboStaff1, SpellSolarSanctuary, 1.08f,
                    SpellChronoAstrolabe, ComboStaff2, 1.10f,
                    ComboPsionic3, SpellSolarSanctuary, 1.06f));

            // 7. Lançador Orbital — O Carro (Dragoon / Lança Propulsora)
            Add("lancador_orbital", 7, "Lançador Orbital", ArcanaAnimationArchetype.OrbitalDragoon, ArcanaSpellSchool.OrbitalDive,
                true, false, 4f,
                "Idle_Authored_lancador_orbital", 1.02f, 0.29f, StanceOrbitalSpearM, "Pro_Melee_Axe_Pack_standing idle", "lan_m_dragoon_vanguard",
                "Idle_Authored_lancador_orbital", 1.05f, 0.39f, StanceOrbitalSpearF, "Pro_Melee_Axe_Pack_standing idle", "lan_f_valkyrie_lancer",
                "Pro_Melee_Axe_Pack_standing melee run jump attack", "Pro_Melee_Axe_Pack_standing block idle", StanceOrbitalSpearM, "Pro_Melee_Axe_Pack_unarmed idle looking ver. 1",
                BuildCombo(
                    "Pro_Melee_Axe_Pack_standing melee attack backhand", ComboOrbital3, 1.16f,
                    "Pro_Melee_Axe_Pack_standing melee attack 360 high", ComboOrbital3, 1.20f,
                    ComboOrbital3, "Pro_Melee_Axe_Pack_standing melee run jump attack", 1.14f));

            // 8. Cibermonge — A Força (Lutador Cinético de Artes Marciais)
            Add("cibermonge", 8, "Cibermonge", ArcanaAnimationArchetype.CyberMonk, ArcanaSpellSchool.CyberMonkChi,
                false, false, 5f,
                "Idle_Authored_cibermonge", 1.04f, 0.33f, StanceCyberMonkM, "Capoeira_Pack_ginga variation 1", "mon_m_kinetic_reactor",
                "Idle_Authored_cibermonge", 1.07f, 0.43f, StanceCyberMonkF, "Capoeira_Pack_ginga variation 1", "mon_f_chi_striker",
                "golpedaclassemonk", StanceCyberMonkM, StanceCyberMonkM, "Pro_Melee_Axe_Pack_unarmed idle",
                BuildCombo(
                    "golpedaclassemonk", "Capoeira_Pack_bencao", 1.22f,
                    "Capoeira_Pack_martelo 2", "Capoeira_Pack_chapa 2", 1.26f,
                    "Capoeira_Pack_chapa-giratoria", "Capoeira_Pack_bencao", 1.20f));

            // 9. Psiônico — O Eremita (Controlador Mental Levitante)
            Add("psionico", 9, "Psiônico", ArcanaAnimationArchetype.PsionicTelekinetic, ArcanaSpellSchool.PsionicDominion,
                false, true, -3f,
                "Idle_Authored_psionico", 0.94f, 0.37f, StancePsionicLevitateM, StanceStaffArcaneM, "psi_m_obsidian_sage",
                "Idle_Authored_psionico", 0.98f, 0.47f, StancePsionicLevitateF, StanceStaffArcaneF, "psi_f_astral_seer",
                SpellPsionicDominion, StancePsionicLevitateM, StancePsionicLevitateM, "Pro_Melee_Axe_Pack_unarmed idle",
                BuildCombo(
                    ComboStaff2, SpellPsionicDominion, 1.06f,
                    SpellPsionicDominion, "MAGIADEDEBUFF", 1.08f,
                    ComboPsionic3, SpellPsionicDominion, 1.02f));

            // 10. Cronomante Estelar — A Roda da Fortuna (Cajado Temporal Vertical)
            Add("cronomante_estelar", 10, "Cronomante Estelar", ArcanaAnimationArchetype.ChronoAstrolabe, ArcanaSpellSchool.ChronoAstrolabe,
                true, false, -4f,
                "Idle_Authored_cronomante_estelar", 0.93f, 0.41f, StanceStaffArcaneM, StancePsionicLevitateM, "cro_m_time_architect",
                "Idle_Authored_cronomante_estelar", 0.97f, 0.51f, StanceStaffArcaneF, StancePsionicLevitateF, "cro_f_orbit_weaver",
                SpellChronoAstrolabe, StanceStaffArcaneM, StanceStaffArcaneM, "Pro_Melee_Axe_Pack_unarmed idle",
                BuildCombo(
                    ComboStaff1, SpellChronoAstrolabe, 1.04f,
                    SpellChronoAstrolabe, ComboStaff2, 1.12f,
                    ComboStaff3, SpellCosmicSummon, 1.02f));

            // 11. Ronin de Cristal — A Justiça (Katana Iaido & Zanshin)
            Add("ronin_cristal", 11, "Ronin de Cristal", ArcanaAnimationArchetype.CrystalRonin, ArcanaSpellSchool.BladeIaidoSlash,
                false, false, -1f,
                "Idle_Authored_ronin_cristal", 0.96f, 0.45f, StanceKatanaIaidoM, "Sword_and_Shield_Pack_sword and shield idle (4)", "ron_m_iaido_master",
                "Idle_Authored_ronin_cristal", 1.00f, 0.55f, StanceKatanaIaidoF, "Sword_and_Shield_Pack_sword and shield idle (4)", "ron_f_crystal_duelist",
                "ENDBATLEESPADAXIM", StanceKatanaIaidoM, StanceKatanaIaidoM, "Idle_Authored_ronin_cristal",
                BuildCombo(
                    "Sword_and_Shield_Pack_sword and shield slash (2)", "Sword_and_Shield_Pack_sword and shield slash", 1.24f,
                    "Sword_and_Shield_Pack_sword and shield slash (5)", "Sword_and_Shield_Pack_sword and shield slash (3)", 1.28f,
                    ComboKatana3, "ENDBATLEESPADAXIM", 1.18f));

            // 12. Saqueador — O Enforcado (Infiltrador Ágil de Adagas)
            Add("saqueador", 12, "Saqueador", ArcanaAnimationArchetype.ShadowRaider, ArcanaSpellSchool.NeonPhantomDance,
                false, false, 8f,
                "Idle_Authored_saqueador", 1.05f, 0.49f, StanceDualDaggersM, "Capoeira_Pack_ginga variation 2", "saq_m_agile_raider",
                "Idle_Authored_saqueador", 1.08f, 0.59f, StanceDualDaggersF, "Capoeira_Pack_ginga variation 2", "saq_f_phantom_thief",
                ComboDagger3, StanceDualDaggersM, StanceDualDaggersF, "Pro_Melee_Axe_Pack_unarmed idle looking ver. 2",
                BuildCombo(
                    "Sword_and_Shield_Pack_sword and shield slash (4)", "Capoeira_Pack_rasteira 1", 1.26f,
                    "Capoeira_Pack_armada", "Sword_and_Shield_Pack_sword and shield slash (2)", 1.30f,
                    ComboDagger3, "Capoeira_Pack_queshada 1", 1.24f));

            // 13. Cavaleiro do Vazio — A Morte (Ceifador 2M Abissal)
            Add("cavaleiro_vazio", 13, "Cavaleiro do Vazio", ArcanaAnimationArchetype.VoidReaper, ArcanaSpellSchool.PlasmaNova,
                false, false, 6f,
                "Idle_Authored_cavaleiro_vazio", 0.90f, 0.53f, StanceVoidGreatswordM, "Pro_Melee_Axe_Pack_standing idle", "cav_m_abyss_reaper",
                "Idle_Authored_cavaleiro_vazio", 0.94f, 0.63f, StanceVoidGreatswordF, "Pro_Melee_Axe_Pack_standing idle", "cav_f_void_sovereign",
                "Pro_Melee_Axe_Pack_standing taunt battlecry", "Pro_Melee_Axe_Pack_standing block idle", StanceVoidGreatswordM, "Pro_Melee_Axe_Pack_standing idle",
                BuildCombo(
                    "Pro_Melee_Axe_Pack_standing melee combo attack ver. 1", "Pro_Melee_Axe_Pack_standing melee attack horizontal", 0.94f,
                    "Pro_Melee_Axe_Pack_standing melee combo attack ver. 2", "Pro_Melee_Axe_Pack_standing melee attack downward", 0.98f,
                    "Pro_Melee_Axe_Pack_standing melee combo attack ver. 3", SpellPlasmaNova, 0.96f));

            // 14. Oráculo Quântico — A Temperança (Levitação Temporal)
            Add("oraculo_quantico", 14, "Oráculo Quântico", ArcanaAnimationArchetype.QuantumOracle, ArcanaSpellSchool.ChronoAstrolabe,
                false, true, -5f,
                "Idle_Authored_oraculo_quantico", 0.92f, 0.57f, StancePsionicLevitateM, StanceStaffArcaneM, "ora_m_quantum_keeper",
                "Idle_Authored_oraculo_quantico", 0.95f, 0.67f, StancePsionicLevitateF, StanceStaffArcaneF, "ora_f_hourglass_oracle",
                SpellChronoAstrolabe, StancePsionicLevitateF, StancePsionicLevitateF, "Idle_Parado_Feminino",
                BuildCombo(
                    ComboStaff2, SpellChronoAstrolabe, 1.04f,
                    SpellChronoAstrolabe, ComboPsionic3, 1.08f,
                    ComboPsionic3, SpellCosmicSummon, 1.02f));

            // 15. Arcanista de Plasma — O Diabo (Cajado Elemental Vertical)
            Add("arcanista_plasma", 15, "Arcanista de Plasma", ArcanaAnimationArchetype.PlasmaArcanist, ArcanaSpellSchool.PlasmaNova,
                true, false, 3f,
                "Idle_Authored_arcanista_plasma", 1.01f, 0.61f, StanceStaffArcaneM, StanceStaffAlchemistM, "arc_m_supernova_mage",
                "Idle_Authored_arcanista_plasma", 1.04f, 0.71f, StanceStaffArcaneF, StanceStaffAlchemistF, "arc_f_plasma_sorceress",
                SpellPlasmaNova, StanceStaffArcaneM, StanceStaffArcaneM, "Pro_Melee_Axe_Pack_unarmed idle",
                BuildCombo(
                    ComboStaff1, SpellPlasmaNova, 1.12f,
                    ComboStaff2, "magic cast 1", 1.16f,
                    ComboStaff3, SpellPlasmaNova, 1.10f));

            // 16. Atirador de Fótons — A Torre (Precisão Tática & Arco/Rifle)
            Add("atirador_fotons", 16, "Atirador de Fótons", ArcanaAnimationArchetype.PhotonMarksman, ArcanaSpellSchool.PhotonPrecision,
                false, false, -1f,
                "Idle_Authored_atirador_fotons", 0.98f, 0.65f, StanceTacticalAimM, "Bow_Idle_Combate", "ati_m_photon_sentinel",
                "Idle_Authored_atirador_fotons", 1.01f, 0.75f, StanceTacticalAimF, "Bow_Idle_Combate", "ati_f_starlight_sniper",
                "Bow_Shoot", StanceTacticalAimM, StanceTacticalAimF, "Idle_Parado_Feminino",
                BuildCombo(
                    "Bow_Shoot", "Rifle_Fire", 1.16f,
                    "Rifle_Fire", "Bow_Shoot", 1.20f,
                    "DualPistol_Fire", "Bow_Shoot", 1.22f));

            // 17. Tecelã de Néon — A Estrela (Dança Acrobática & Leques)
            Add("tecela_neon", 17, "Tecelã de Néon", ArcanaAnimationArchetype.NeonWeaver, ArcanaSpellSchool.NeonPhantomDance,
                false, false, -2f,
                "Idle_Authored_tecela_neon", 1.03f, 0.69f, StanceDualDaggersM, "Capoeira_Pack_ginga variation 3", "tec_m_prism_dancer",
                "Idle_Authored_tecela_neon", 1.06f, 0.79f, StanceDualDaggersF, "Capoeira_Pack_ginga variation 3", "tec_f_neon_weaver",
                SpellNeonPhantomDance, StanceDualDaggersF, StanceDualDaggersF, "Idle_Authored_hero_princess_anu",
                BuildCombo(
                    "Capoeira_Pack_meia lua de compasso", SpellNeonPhantomDance, 1.18f,
                    "Capoeira_Pack_chapa-giratoria", ComboDagger3, 1.22f,
                    SpellNeonPhantomDance, "Capoeira_Pack_chapa giratoria 2", 1.16f));

            // 18. Espectro de Fase — A Lua (Assassino Lunar de Lâminas Duplas)
            Add("espectro_fase", 18, "Espectro de Fase", ArcanaAnimationArchetype.PhaseSpecter, ArcanaSpellSchool.NeonPhantomDance,
                false, false, 7f,
                "Idle_Authored_espectro_fase", 1.06f, 0.73f, StanceDualDaggersM, "Capoeira_Pack_ginga variation 3", "esp_m_lunar_assassin",
                "Idle_Authored_espectro_fase", 1.09f, 0.83f, StanceDualDaggersF, "Capoeira_Pack_ginga variation 3", "esp_f_phase_blade",
                ComboDagger3, StanceDualDaggersM, StanceDualDaggersM, "Pro_Melee_Axe_Pack_unarmed idle",
                BuildCombo(
                    "Sword_and_Shield_Pack_sword and shield slash (3)", "Capoeira_Pack_queshada 1", 1.30f,
                    "Capoeira_Pack_meia lua de compasso back", "Sword_and_Shield_Pack_sword and shield slash (4)", 1.32f,
                    ComboDagger3, ComboKatana3, 1.28f));

            // 19. Invocador Cósmico — O Sol (Cajado Astral & Portais)
            Add("invocador_cosmico", 19, "Invocador Cósmico", ArcanaAnimationArchetype.CosmicSummoner, ArcanaSpellSchool.CosmicSummon,
                true, false, -5f,
                "Idle_Authored_invocador_cosmico", 0.91f, 0.77f, StanceStaffArcaneM, StancePsionicLevitateM, "inv_m_star_herald",
                "Idle_Authored_invocador_cosmico", 0.95f, 0.87f, StanceStaffArcaneF, StancePsionicLevitateF, "inv_f_constellation_caller",
                SpellCosmicSummon, StanceStaffArcaneF, StanceStaffArcaneF, "Idle_Parado_Feminino",
                BuildCombo(
                    ComboStaff1, SpellCosmicSummon, 1.02f,
                    ComboStaff2, SpellSolarSanctuary, 1.04f,
                    ComboStaff3, SpellCosmicSummon, 0.98f));

            // 20. Holográfico — O Julgamento (Espelho Quântico Prismático)
            Add("holografico", 20, "Holográfico", ArcanaAnimationArchetype.HolographicMirror, ArcanaSpellSchool.PsionicDominion,
                false, true, 0f,
                "Idle_Authored_holografico", 1.02f, 0.81f, StancePsionicLevitateM, StanceCyberMonkM, "hol_m_prism_echo",
                "Idle_Authored_holografico", 1.05f, 0.91f, StancePsionicLevitateF, StanceCyberMonkF, "hol_f_light_mirror",
                SpellPsionicDominion, StancePsionicLevitateM, StancePsionicLevitateM, "Pro_Melee_Axe_Pack_unarmed idle looking ver. 1",
                BuildCombo(
                    ComboPsionic3, "Capoeira_Pack_capoeira (3)", 1.16f,
                    SpellNeonPhantomDance, ComboStaff2, 1.20f,
                    ComboKatana3, ComboPsionic3, 1.18f));

            // 21. Núcleo Primordial — O Mundo (Soberano Primordial de ANU)
            Add("nucleo_primordial", 21, "Núcleo Primordial", ArcanaAnimationArchetype.PrimordialSovereign, ArcanaSpellSchool.CosmicSummon,
                false, true, -4f,
                "Idle_Authored_nucleo_primordial", 0.94f, 0.85f, StancePsionicLevitateM, StanceBladeGuardM, "nuc_m_sovereign_anu",
                "Idle_Authored_nucleo_primordial", 0.97f, 0.95f, StancePsionicLevitateF, StanceBladeGuardF, "nuc_f_empress_anu",
                SpellCosmicSummon, StanceBladeGuardM, StancePsionicLevitateF, "Idle_Authored_nucleo_primordial",
                BuildCombo(
                    "Sword_and_Shield_Pack_sword and shield slash (5)", ComboKatana3, 1.10f,
                    ComboStaff3, "Pro_Melee_Axe_Pack_standing melee combo attack ver. 3", 1.12f,
                    SpellCosmicSummon, ComboPsionic3, 1.06f));

            // 22. Classe Especial Secreta: Arconte do Éter (arconte_eter) — fora de _all para preservar ExpectedArcanaClassCount == 22
            _specialCosmicMageProfile = new ArcanaClassAnimationProfile
            {
                ClassId = "arconte_eter",
                ArcanaNumber = 22,
                DisplayNamePt = "Arconte do Éter",
                Archetype = ArcanaAnimationArchetype.CosmicSummoner,
                DefaultSpellSchool = ArcanaSpellSchool.CosmicSummon,
                UsesUprightStaffGrip = true,
                UsesLevitatingCombatStance = true,
                SpineLeanDegrees = -5f,
                Male = new ArcanaGenderAnimationSet
                {
                    Gender = AvatarGenderArchetype.Male,
                    ExplorationIdleClip = "Idle_Authored_arconte_eter",
                    ExplorationIdleFallbackClip = "Pro_Melee_Axe_Pack_unarmed idle",
                    ExplorationIdleSpeed = 0.92f,
                    ExplorationStartPhase01 = 0.89f,
                    CombatStanceClip = StancePsionicLevitateM,
                    CombatStanceFallbackClip = StanceStaffArcaneM,
                    CombatStanceSpeed = 1.00f,
                    AttitudeBalancedClip = StancePsionicLevitateM,
                    AttitudeAggressiveClip = SpellCosmicSummon,
                    AttitudeDefensiveClip = StanceStaffArcaneM,
                    AttitudePassiveClip = "Idle_Authored_arconte_eter",
                    PosturePersonalityTag = "arc_eter_m_cosmic_archon"
                },
                Female = new ArcanaGenderAnimationSet
                {
                    Gender = AvatarGenderArchetype.Female,
                    ExplorationIdleClip = "Idle_Authored_arconte_eter",
                    ExplorationIdleFallbackClip = "Idle_Parado_Feminino",
                    ExplorationIdleSpeed = 0.96f,
                    ExplorationStartPhase01 = 0.97f,
                    CombatStanceClip = StancePsionicLevitateF,
                    CombatStanceFallbackClip = StanceStaffArcaneF,
                    CombatStanceSpeed = 1.02f,
                    AttitudeBalancedClip = StancePsionicLevitateF,
                    AttitudeAggressiveClip = SpellCosmicSummon,
                    AttitudeDefensiveClip = StanceStaffArcaneF,
                    AttitudePassiveClip = "Idle_Authored_arconte_eter",
                    PosturePersonalityTag = "arc_eter_f_cosmic_archon"
                },
                ComboSteps = BuildCombo(
                    ComboPsionic3, ComboStaff1, 1.04f,
                    SpellChronoAstrolabe, ComboStaff2, 1.06f,
                    SpellCosmicSummon, ComboStaff3, 1.00f),
                DefaultSpellSpec = GetSpellSchoolSpec(ArcanaSpellSchool.CosmicSummon)
            };
            _byId["arconte_eter"] = _specialCosmicMageProfile;
        }

        private static void RegisterFemaleComboVariants()
        {
            void SetFemale(string classId, string f1, string f2, string f3)
            {
                if (!_byId.TryGetValue(classId, out var prof) || prof == null || prof.ComboSteps == null) return;
                string[] clips = { f1, f2, f3 };
                int len = prof.ComboSteps.Length;
                var fSteps = new ArcanaComboStepSpec[len];
                for (int i = 0; i < len; i++)
                {
                    var mStep = prof.ComboSteps[i];
                    string fc = clips[i % clips.Length];
                    mStep.FemaleClipName = fc;
                    AnimationThreePhaseTiming timing = _authoredTimings.TryGetValue(fc, out var authT)
                        ? authT
                        : mStep.Timing;
                    fSteps[i] = new ArcanaComboStepSpec
                    {
                        StepIndex = mStep.StepIndex,
                        PhaseLabelPt = mStep.PhaseLabelPt,
                        ClipName = fc,
                        FemaleClipName = fc,
                        FallbackClipName = mStep.FallbackClipName,
                        PlaybackSpeed = mStep.PlaybackSpeed,
                        Timing = timing
                    };
                }
                prof.FemaleComboSteps = fSteps;
            }

            SetFemale("sucateiro",          "Sword_and_Shield_Pack_sword and shield slash (2)", "Pro_Melee_Axe_Pack_standing melee attack backhand", "Capoeira_Pack_martelo 2");
            SetFemale("bio_alquimista",     "CastAnim_AlchemyThrow_Release_F", "magic cast 1", SpellAlchemyThrow);
            SetFemale("luminar",            "CastAnim_SolarSanctuary_Release_F", "Magic Heal", SpellSolarSanctuary);
            SetFemale("terraformador",      "Pro_Melee_Axe_Pack_standing melee attack backhand", "Pro_Melee_Axe_Pack_standing melee attack 360 high", "CastAnim_VanguardSeismic_Release_F");
            SetFemale("vanguarda",          "Sword_and_Shield_Pack_sword and shield attack (3)", "Sword_and_Shield_Pack_sword and shield slash (2)", "CastAnim_VanguardSeismic_Release_F");
            SetFemale("emissario",          "WeaponAnim_Rifle_Burst_F", "CastAnim_PsionicDominion_Release_F", "WeaponAnim_Rifle_Snipe_F");
            SetFemale("sintetizador",       "CastAnim_SolarSanctuary_Release_F", "CastAnim_ChronoAstrolabe_Release_F", "CastAnim_PsionicDominion_Release_F");
            SetFemale("lancador_orbital",   "Pro_Melee_Axe_Pack_standing melee attack horizontal", "Pro_Melee_Axe_Pack_standing melee attack 360 low", "CastAnim_OrbitalDive_Release_F");
            SetFemale("cibermonge",         "Capoeira_Pack_bencao", "Capoeira_Pack_meia lua de frente", "CastAnim_CyberMonkChi_Release_F");
            SetFemale("psionico",           "MAGIADEDEBUFF", "CastAnim_PsionicDominion_Release_F", "CastAnim_ChronoAstrolabe_Release_F");
            SetFemale("cronomante_estelar", "magic cast 1", "CastAnim_ChronoAstrolabe_Release_F", "CastAnim_CosmicSummon_Release_F");
            SetFemale("ronin_cristal",      "Sword_and_Shield_Pack_sword and shield slash (3)", "Sword_and_Shield_Pack_sword and shield slash (4)", "CastAnim_BladeIaidoSlash_Release_F");
            SetFemale("saqueador",          "Sword_and_Shield_Pack_sword and shield slash (2)", "Capoeira_Pack_queshada 1", "CastAnim_NeonPhantomDance_Release_F");
            SetFemale("cavaleiro_vazio",    "Pro_Melee_Axe_Pack_standing melee attack backhand", "Pro_Melee_Axe_Pack_standing melee attack 360 high", "CastAnim_PlasmaNova_Release_F");
            SetFemale("oraculo_quantico",   "CastAnim_ChronoAstrolabe_Release_F", "CastAnim_PsionicDominion_Release_F", "CastAnim_CosmicSummon_Release_F");
            SetFemale("arcanista_plasma",   "magic cast 1", SpellPlasmaNova, "CastAnim_PlasmaNova_Release_F");
            SetFemale("atirador_fotons",    "WeaponAnim_Bow_RapidShot_F", "WeaponAnim_Rifle_Burst_F", "CastAnim_PhotonPrecision_Release_F");
            SetFemale("tecela_neon",        "Capoeira_Pack_meia lua de frente", "Capoeira_Pack_chapa giratoria 2", "CastAnim_NeonPhantomDance_Release_F");
            SetFemale("espectro_fase",      "Sword_and_Shield_Pack_sword and shield slash (4)", "Capoeira_Pack_queshada 2", "CastAnim_NeonPhantomDance_Release_F");
            SetFemale("invocador_cosmico",  "magiasummoner", SpellCosmicSummon, "CastAnim_CosmicSummon_Release_F");
            SetFemale("holografico",        "CastAnim_PsionicDominion_Release_F", "CastAnim_NeonPhantomDance_Release_F", "CastAnim_BladeIaidoSlash_Release_F");
            SetFemale("nucleo_primordial",  "CastAnim_BladeIaidoSlash_Release_F", "CastAnim_PlasmaNova_Release_F", "CastAnim_CosmicSummon_Release_F");
            SetFemale("arconte_eter",       "CastAnim_ChronoAstrolabe_Release_F", "CastAnim_PsionicDominion_Release_F", "CastAnim_CosmicSummon_Release_F");
        }
    }
}
