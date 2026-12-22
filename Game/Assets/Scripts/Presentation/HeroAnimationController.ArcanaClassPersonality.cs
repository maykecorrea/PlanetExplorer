using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Integração AAA da Classe Arcana (Job Class) × Sexo (Masculino / Feminino) em runtime:
    /// - Sempre que o jogador seleciona uma das 22 Classes Arcanas, o controlador ativa imediatamente
    ///   o idle de parada único da classe, a pose de combate correta (cajados verticais/diagonais,
    ///   katana iaido, adagas baixas, levitação psiônica, guarda marcial, etc.), o combo 3-tempos
    ///   (Início → Meio → Fim) e as magias/skills 3-tempos (Antecipação → Canalização → Liberação).
    /// - Sincronização automática de baixo custo (0 GC) com o <see cref="GameSession"/> ativo em PlayMode.
    /// </summary>
    public partial class HeroAnimationController
    {
        private bool _arcanaPersonalityActive;
        private string _activeArcanaClassId;
        private bool _isFemalePersonality;
        private ArcanaClassAnimationProfile _activeArcanaAnimProfile;
        private ArcanaGenderAnimationSet _activeArcanaGenderSet;
        private ArcanaAttitudeKind _activeAttitude = ArcanaAttitudeKind.Balanced;
        private CombatUnitState _boundArcanaUnit;
        private float _arcanaSessionPollTimer;
        private bool _isProtagonistAutoSyncCandidate;

        private const float ArcanaSessionSyncIntervalSeconds = 0.20f;

        /// <summary>ID canônico da Classe Arcana ativa nesta instância (ex.: "bio_alquimista", "ronin_cristal").</summary>
        public string ActiveArcanaClassId => _activeArcanaClassId;

        /// <summary>Sexo ativo aplicado às variações de parada e pose de combate.</summary>
        public bool IsFemalePersonality => _isFemalePersonality;

        /// <summary>Perfil de animação da Classe Arcana ativa (null se ainda não vinculado a uma Job Class).</summary>
        public ArcanaClassAnimationProfile ActiveArcanaAnimProfile => _activeArcanaAnimProfile;

        /// <summary>Conjunto de parada, pose de combate e atitudes compatível com a Classe Arcana + Sexo.</summary>
        public ArcanaGenderAnimationSet ActiveArcanaGenderSet => _activeArcanaGenderSet;

        /// <summary>Atitude tática atual (Equilibrada, Agressiva, Defensiva, Suporte/Passiva).</summary>
        public ArcanaAttitudeKind ActiveAttitude => _activeAttitude;

        /// <summary>Quando true em PlayMode, detecta automaticamente trocas de Classe Arcana no GameSession.</summary>
        public bool AutoSyncArcanaClassFromSession { get; set; } = true;

        /// <summary>
        /// Vincula explicitamente um <see cref="CombatUnitState"/> para sincronizar automaticamente sua Classe Arcana.
        /// </summary>
        public void BindArcanaSessionUnit(CombatUnitState unit, bool isFemale, bool applyImmediately = true)
        {
            _boundArcanaUnit = unit;
            _isFemalePersonality = isFemale;
            if (applyImmediately && unit != null && !string.IsNullOrWhiteSpace(unit.ArcanaClassId))
                ApplyArcanaClassPersonality(unit.ArcanaClassId, isFemale, refreshCurrentClip: true);
        }

        /// <summary>
        /// Ativa a personalidade completa da Classe Arcana (Job Class) + Sexo (M/F):
        /// troca imediatamente Idle de Parada, Pose de Combate, Combo 3-Tempos e Conjuração de Magias.
        /// </summary>
        public bool ApplyArcanaClassPersonality(string arcanaClassId, bool isFemale, bool refreshCurrentClip = true)
        {
            var profile = ArcanaClassAnimationProfileCatalog.GetProfile(arcanaClassId);
            if (profile == null) return false;

            var genderSet = profile.GetForGender(isFemale);
            if (genderSet == null) return false;

            bool changed = !_arcanaPersonalityActive
                || !string.Equals(_activeArcanaClassId, profile.ClassId, StringComparison.OrdinalIgnoreCase)
                || _isFemalePersonality != isFemale;

            _arcanaPersonalityActive = true;
            _activeArcanaClassId = profile.ClassId;
            _isFemalePersonality = isFemale;
            _activeArcanaAnimProfile = profile;
            _activeArcanaGenderSet = genderSet;

            // 1. Atualiza Idle de Exploração (Parada) único da classe × gênero
            string relaxedClipName = UseCustomAvatarRelaxedIdle(out string customAvatarRelaxed)
                ? customAvatarRelaxed
                : ResolveFirstAvailableClipName(
                genderSet.ExplorationIdleClip,
                genderSet.ExplorationIdleFallbackClip,
                isFemale ? CharacterIdlePersonalityCatalog.IdleParadoFeminino : CharacterIdlePersonalityCatalog.IdleParadoMasculino);

            // 2. Pose de Combate: se houver ARMA equipada, a guarda de combate SEMPRE segue a arma em punho;
            //    desarmado usa a guarda épica da Classe Arcana × sexo!
            string weaponCombatClip = HasEquippedWeapon ? ResolveWeaponBoundCombatStanceClipName() : null;
            string combatClipName = !string.IsNullOrEmpty(weaponCombatClip)
                ? ResolveFirstAvailableClipName(weaponCombatClip, HeroCombatReadyRules.GuardClipName, relaxedClipName)
                : ResolveFirstAvailableClipName(
                    genderSet.CombatStanceClip,
                    genderSet.CombatStanceFallbackClip,
                    ArcanaClassAnimationProfileCatalog.ResolveSafeUprightStaffCombatStance(profile.ClassId, isFemale));

            bool inCombatNow = IsInCombatStance || _combatReadyIdle;
            if (!_isMonsterHumanoidLocomotion)
            {
                // IdleOrStop guarda SEMPRE o idle relaxado de exploração; a postura de combate é resolvida
                // dinamicamente em PlayClipForCurrentState/SetCombatReadyIdle para nunca vazar após a batalha!
                OverrideStateClip(HeroMotionState.IdleOrStop, relaxedClipName);
                OverrideStateClip(HeroMotionState.SoldierIdle, combatClipName);
                OverrideStateClip(HeroMotionState.AfkDanceMale, relaxedClipName);
                OverrideStateClip(HeroMotionState.AfkDanceFemale, relaxedClipName);
            }

            // 3. Atualiza Combo de Ataque em 3 Fases (Início / Meio / Fim)
            //    Com arma equipada (HasEquippedWeapon), o golpe básico segue o combo da ARMA (WeaponMotionStyleCatalog por
            //    WeaponKind, 3 clips distintos por gênero) — a Arcana só define os 3 golpes de quem luta desarmado.
            if (PreferWeaponCombo)
            {
                var wp = ActiveWeaponPreset;
                OverrideStateClip(HeroMotionState.StrikeObject, ResolveFirstAvailableClipName(wp.ComboHit1Clip, null, null));
                OverrideStateClip(HeroMotionState.MeleeDownwardAttack, ResolveFirstAvailableClipName(wp.ComboHit2Clip, null, null));
                OverrideStateClip(HeroMotionState.CriticalStepBackAttack, ResolveFirstAvailableClipName(wp.ComboHit3Clip, null, null));
            }
            else if (profile.ComboSteps != null && profile.ComboSteps.Length >= 3)
            {
                OverrideStateClip(HeroMotionState.StrikeObject,
                    ResolveFirstAvailableClipName(profile.ComboSteps[0].ClipName, profile.ComboSteps[0].FallbackClipName, null));
                OverrideStateClip(HeroMotionState.MeleeDownwardAttack,
                    ResolveFirstAvailableClipName(profile.ComboSteps[1].ClipName, profile.ComboSteps[1].FallbackClipName, null));
                OverrideStateClip(HeroMotionState.CriticalStepBackAttack,
                    ResolveFirstAvailableClipName(profile.ComboSteps[2].ClipName, profile.ComboSteps[2].FallbackClipName, null));
            }

            // 4. Atualiza Magia/Skill padrão em 3 Fases (Antecipação → Canalização → Liberação)
            if (profile.DefaultSpellSpec != null)
            {
                OverrideStateClip(HeroMotionState.MagicCast1,
                    ResolveFirstAvailableClipName(profile.DefaultSpellSpec.ClipName, profile.DefaultSpellSpec.FallbackClipName, "magic cast 1"));
            }

            // Garante que o driver de idle legado não sobrescreva o clip da Classe Arcana
            if (_idleDriver != null && _idleDriver.enabled)
                _idleDriver.enabled = false;

            if (refreshCurrentClip && changed && _graphInitialized && !IsDead
                && _actionOverrideTimer <= 0f && !IsTimedActionActive
                && CurrentState == HeroMotionState.IdleOrStop)
            {
                var targetClip = LoadClipByResourceName(inCombatNow ? combatClipName : relaxedClipName);
                if (targetClip != null)
                {
                    float speed = inCombatNow ? (HasEquippedWeapon ? 1.0f : genderSet.CombatStanceSpeed) : genderSet.ExplorationIdleSpeed;
                    float startPhase = inCombatNow ? 0f : genderSet.ExplorationStartPhase01;
                    _activeDynamicClipName = GetResourceNameOfClip(targetClip);
                    PlaySpecificClip(targetClip, speed, instant: false, loop: true, blendSeconds: 0.22f, startNormalizedTime: startPhase);
                }
            }

            return true;
        }

        /// <summary>Define a atitude tática da classe (Agressiva / Defensiva / Equilibrada / Suporte) sem nunca ajoelhar.</summary>
        public bool SetArcanaAttitude(ArcanaAttitudeKind attitude, bool playPreview = false)
        {
            _activeAttitude = attitude;
            if (!_arcanaPersonalityActive || _activeArcanaGenderSet == null) return false;
            if (!playPreview || IsDead || !_graphInitialized) return true;

            string clipName = _activeArcanaGenderSet.ResolveAttitudeClip(attitude);
            if (ArcanaClassAnimationProfileCatalog.IsForbiddenCombatOrSpellClip(clipName))
                clipName = _activeArcanaGenderSet.CombatStanceClip;
            return PlayShowcaseReactionClip(clipName, 1.15f);
        }

        /// <summary>Há arma na mão (estilo diferente de desarmado aplicado por ApplyWeaponMotionStyle, ou arma de fogo/arco).</summary>
        public bool HasEquippedWeapon =>
            (ActiveWeaponPreset != null && ActiveWeaponStyle != WeaponMotionStyle.UnarmedOrFist)
            || GunAnimationRules.UsesUpperBodyAimLayer(_gunFamily);

        /// <summary>O golpe básico usa o combo de 3 golpes da arma (WeaponMotionStyleCatalog) em vez do combo da Arcana.</summary>
        public bool PreferWeaponCombo => HasEquippedWeapon && ActiveWeaponPreset != null;

        /// <summary>Resolve o sexo efetivo desta instância a partir da personalidade ativa, perfil ou override de idle.</summary>
        public bool ResolveEffectiveIsFemale()
        {
            if (_arcanaPersonalityActive) return _isFemalePersonality;
            if (!string.IsNullOrEmpty(_preferredIdleClipOverride)
                && string.Equals(_preferredIdleClipOverride, CharacterIdlePersonalityCatalog.IdleParadoFeminino, StringComparison.OrdinalIgnoreCase))
                return true;
            if (ActiveProfile != null && CharacterIdlePersonalityCatalog.IsFemaleCharacterId(ActiveProfile.ProfileId))
                return true;
            return UseFemaleAfkDance;
        }

        /// <summary>Clip de guarda de combate da Classe Arcana ativa (ou null se não houver personalidade ativa).</summary>
        internal AnimationClip ResolveArcanaCombatStanceClip()
        {
            if (!_arcanaPersonalityActive || _activeArcanaGenderSet == null) return null;
            return LoadClipByResourceName(_activeArcanaGenderSet.CombatStanceClip)
                ?? LoadClipByResourceName(_activeArcanaGenderSet.CombatStanceFallbackClip);
        }

        /// <summary>Nome do clip de idle de exploração da Classe Arcana ativa (ou null).</summary>
        internal string ResolveArcanaExplorationIdleClipName()
        {
            if (!_arcanaPersonalityActive || _activeArcanaGenderSet == null) return null;
            if (UseCustomAvatarRelaxedIdle(out string customAvatarRelaxed)) return customAvatarRelaxed;
            return ResolveFirstAvailableClipName(
                _activeArcanaGenderSet.ExplorationIdleClip,
                _activeArcanaGenderSet.ExplorationIdleFallbackClip,
                _isFemalePersonality ? CharacterIdlePersonalityCatalog.IdleParadoFeminino : CharacterIdlePersonalityCatalog.IdleParadoMasculino);
        }

        /// <summary>Resolve o clip de combo 3-fases (0, 1, 2) para a Classe Arcana ativa, respeitando o gênero.</summary>
        public string ResolveArcanaComboClipForStep(int stepIndex, out ArcanaComboStepSpec stepSpec)
        {
            bool isFemale = ResolveEffectiveIsFemale();
            stepSpec = _arcanaPersonalityActive && _activeArcanaAnimProfile != null
                ? _activeArcanaAnimProfile.GetComboStep(stepIndex, isFemale)
                : null;
            if (stepSpec == null) return null;
            return ResolveFirstAvailableClipName(stepSpec.ClipName, stepSpec.FallbackClipName, null);
        }

        /// <summary>Resolve o clip 3-fases de magia/skill (Antecipação → Canalização → Liberação) único por skill e gênero.</summary>
        public string ResolveArcanaSpellClipForSkill(string skillId, out ArcanaSpellAnimationSpec spellSpec)
        {
            spellSpec = ArcanaClassAnimationProfileCatalog.ResolveSpellAnimation(skillId, _activeArcanaClassId, ResolveEffectiveIsFemale());
            if (spellSpec == null) return null;
            return ResolveFirstAvailableClipName(spellSpec.ClipName, spellSpec.FallbackClipName, "magic cast 1");
        }

        private static string ResolveFirstAvailableClipName(string primary, string fallback, string lastResort)
        {
            if (!string.IsNullOrEmpty(primary) && LoadClipByResourceName(primary) != null)
                return primary;
            if (!string.IsNullOrEmpty(fallback) && LoadClipByResourceName(fallback) != null)
                return fallback;
            return lastResort ?? primary ?? fallback;
        }

        /// <summary>
        /// Marca se esta instância é candidata à auto-sincronização de Classe Arcana do jogador (protagonista/avatar).
        /// Monstros, NPCs e aliados fixos lendários não são sobrescritos pela classe do líder!
        /// </summary>
        private void UpdateProtagonistAutoSyncEligibility(string profileId)
        {
            if (_isMonsterHumanoidLocomotion)
            {
                _isProtagonistAutoSyncCandidate = false;
                return;
            }
            if (string.IsNullOrWhiteSpace(profileId))
            {
                _isProtagonistAutoSyncCandidate = false;
                return;
            }
            string low = profileId.Trim().ToLowerInvariant();
            _isProtagonistAutoSyncCandidate =
                low == "hero_prince_anu"
                || low == "hero_princess_anu"
                || low.StartsWith("avatar_", StringComparison.Ordinal)
                || ArcanaClassAnimationProfileCatalog.IsKnownArcanaClass(low);
        }

        /// <summary>
        /// Sincroniza automaticamente a Classe Arcana (Job Class) e o Sexo do protagonista/unidade vinculada
        /// sempre que o jogador mudar de classe na aba Profissões (PlayMode, 0 GC, a cada 0.20s).
        /// </summary>
        private void TickArcanaClassSessionAutoSync(float dt)
        {
            if (!Application.isPlaying || !AutoSyncArcanaClassFromSession || _isMonsterHumanoidLocomotion || IsDead)
                return;

            _arcanaSessionPollTimer += dt;
            if (_arcanaSessionPollTimer < ArcanaSessionSyncIntervalSeconds)
                return;
            _arcanaSessionPollTimer = 0f;

            string desiredClassId = null;
            bool desiredFemale = ResolveEffectiveIsFemale();

            if (_boundArcanaUnit != null)
            {
                desiredClassId = _boundArcanaUnit.ArcanaClassId;
            }
            else if (_isProtagonistAutoSyncCandidate)
            {
                var session = UI.LowHpBloodOverlay.ResolveSession();
                if (session == null) return;

                // Só aplica automaticamente no herói principal da cena (não em clones/parceiros secundários)
                if (!IsSceneMainHeroController()) return;

                CombatUnitState leader = (session.PlayerSquad != null && session.PlayerSquad.Count > 0)
                    ? session.PlayerSquad[0]
                    : null;
                desiredClassId = leader != null && !string.IsNullOrWhiteSpace(leader.ArcanaClassId)
                    ? leader.ArcanaClassId
                    : (session.Party?.Leader?.ArcanaClassId ?? session.Avatar?.ArcanaClassId);

                if (session.Avatar != null && session.Avatar.IsConfigured)
                    desiredFemale = session.Avatar.IsFemale;
                else if (session.Journey != null)
                    desiredFemale = session.Journey.HeroIsFemale;
            }

            if (string.IsNullOrWhiteSpace(desiredClassId)
                || !ArcanaClassAnimationProfileCatalog.IsKnownArcanaClass(desiredClassId))
            {
                return;
            }

            if (!_arcanaPersonalityActive
                || !string.Equals(_activeArcanaClassId, desiredClassId, StringComparison.OrdinalIgnoreCase)
                || _isFemalePersonality != desiredFemale)
            {
                ApplyArcanaClassPersonality(desiredClassId, desiredFemale, refreshCurrentClip: true);
            }
        }

        private bool IsSceneMainHeroController()
        {
            // Se o nome contém parceiro/aliado/inimigo/palco 3D de UI, NÃO pode ser sequestrado pela classe do líder da sessão!
            Transform cur = transform;
            while (cur != null)
            {
                string n = cur.name ?? string.Empty;
                if (n.IndexOf("Partner", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Ally", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Enemy", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Monster", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Npc", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("FormationHero3D", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("PartyFormation", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("StageHero3D", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Hero3DInspection", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("HeroStage", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Preview", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Showcase", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }
                cur = cur.parent;
            }
            return true;
        }
    }
}
