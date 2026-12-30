using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Todos os estados de movimento e ação do Personagem Principal (e unidades/monstros)
    /// mapeados diretamente para todos os 32 arquivos .fbx descritivos + os 4 pacotes
    /// (Capoeira Pack, Longbow Locomotion Pack, Pro Melee Axe Pack, Sword and Shield Pack)
    /// sincronizados em Assets/Resources/Animations/Hero/!
    /// </summary>
    public enum HeroMotionState
    {
        IdleOrStop,
        HeroWalk1,
        SoldierIdle,
        MonsterIdle1,
        MonsterIdle2,
        MutantWalk,
        RunForward,
        RunStopTransition,
        RunBackward,
        StrafeSide,
        Descend,
        ClimbStairs,
        ClimbMountain,
        StrikeObject,
        MeleeDownwardAttack,
        CriticalStepBackAttack,
        MonkClassStrike,
        CapoeiraStrike,
        ArcherShootArrow,
        ArcherSpecialDodge,
        GrabAndPutBackRifle,
        PickupFactoryItems,
        TroopTraining1,
        TroopTraining2,
        MagicHeal,
        WhenReceivingHeal,
        ReviveAlly,
        MagicCast1,
        MagicDebuff,
        BlackMageCast,
        MagicSummoner,
        Blessing,
        Negotiating,
        BlockReactLarge,
        ReceiveDamage,
        ReactionHit,
        Dying,
        VictoryCelebration,
        SwordsmanEndBattle,
        AfkDanceMale,
        AfkDanceFemale,
        // Estados Avançados de Movimento AAA (Especialização Completa + 8 Estilos de Arma)
        SprintForward,
        StrafeLeft,
        StrafeRight,
        TurnInPlaceLeft,
        TurnInPlaceRight,
        Jump,
        RunningJump,
        CrouchIdle,
        CrouchWalk,
        CrouchBlock,
        EquipWeapon,
        SheathWeapon,
        BlockIdle,
        HitReactLeft,
        HitReactRight,
        HitReactGut,
        // Andar direcional com passada medida (ré/lado sem moonwalk; também usados como passos ao virar no lugar)
        WalkBackward,
        WalkStrafeLeft,
        WalkStrafeRight,
        // Trote (corrida leve desarmada, 2,4 m/s medidos): cobre o buraco entre o teto do andar (~1,6 m/s) e o piso da corrida (~3,2 m/s)
        Jog
    }

    /// <summary>
    /// Controlador completo de animações 3D e lógica de movimentos do Personagem Principal:
    /// - Conecta todos os arquivos FBX nomeados pelo usuário em Resources/Animations/Hero/
    /// - Seleciona automaticamente a animação certa por estado de locomoção, classe ativa
    ///   (Espadachim, Arqueiro, Monge/Capoeira, Mago Negro, Bio-Mago, Invocador, Soldado),
    ///   interação com fábricas/minas/escadas/montanhas, treino de tropas, esquiva especial,
    ///   cura recebida, revive e comemoração de vitória!
    /// </summary>
    public partial class HeroAnimationController : MonoBehaviour
    {
        public const float AfkDanceThresholdSeconds = 15.0f;
        public const float MinRunTimeForStopTransition = 0.12f;
        public const float RunStopBlendInSeconds = 0.10f;
        public const float RunStopBlendOutSeconds = 0.22f;
        public const float RunResumeBlendSeconds = 0.10f;
        public const float IdleToRunBlendSeconds = 0.18f;

        public static readonly Dictionary<HeroMotionState, string> ClipResourceNames = new Dictionary<HeroMotionState, string>
        {
            // Locomocao & Parada
            { HeroMotionState.IdleOrStop,             CharacterIdlePersonalityCatalog.IdleParadoMasculino },
            { HeroMotionState.HeroWalk1,              "ANDARDOHEROI1" },
            { HeroMotionState.SoldierIdle,            "IdleSOLDADOPARADO" },
            { HeroMotionState.MonsterIdle1,           "MONSTROPARADO" },
            { HeroMotionState.MonsterIdle2,           "MONSTROPARADO2" },
            { HeroMotionState.MutantWalk,             "Mutant Walking" },
            { HeroMotionState.RunForward,             "Running" },
            { HeroMotionState.RunStopTransition,      "masculinocorreepara" },
            { HeroMotionState.RunBackward,            "homem Running Backward" },
            { HeroMotionState.StrafeSide,             "correndodelado" },
            { HeroMotionState.Descend,                "descendo" },
            { HeroMotionState.ClimbStairs,            "SUBINDOESCADA" },
            { HeroMotionState.ClimbMountain,          "ESCALANDOMONTANHA" },

            // Combate Fisico, Classes & Armas
            { HeroMotionState.StrikeObject,           "batendoemobjeto" },
            { HeroMotionState.MeleeDownwardAttack,    "Standing Melee Attack Downward" },
            { HeroMotionState.CriticalStepBackAttack, "Sword_and_Shield_Pack_sword and shield slash (5)" },
            { HeroMotionState.MonkClassStrike,        "golpedaclassemonk" },
            { HeroMotionState.CapoeiraStrike,         "Capoeira_Pack_armada" },
            { HeroMotionState.ArcherShootArrow,       "Shooting Arrow" },
            { HeroMotionState.ArcherSpecialDodge,     "ESQUIVA ESPECIAL - HABILIDADE UNICA DE ARQUEIRO QUE PRECISA SER APRENDIDA" },
            { HeroMotionState.GrabAndPutBackRifle,    "Grab And Put Back Rifle" },

            // Base, Fabricas, Treinamento & Diplomacia
            { HeroMotionState.PickupFactoryItems,     "PEGARITENSNASFABRICAS" },
            { HeroMotionState.TroopTraining1,         "TREINAMENTOTROPAS" },
            { HeroMotionState.TroopTraining2,         "TREINAMENTOTROPAS2" },
            { HeroMotionState.Negotiating,            "negociando" },

            // Magias, Cura & Suporte
            { HeroMotionState.MagicHeal,              "Magic Heal" },
            { HeroMotionState.WhenReceivingHeal,      "QUANDORECEBEACURA" },
            { HeroMotionState.ReviveAlly,             "REVIVE" },
            { HeroMotionState.MagicCast1,             "magic cast 1" },
            { HeroMotionState.MagicDebuff,            "MAGIADEDEBUFF" },
            { HeroMotionState.BlackMageCast,          "MAGONEGRO" },
            { HeroMotionState.MagicSummoner,          "magiasummoner" },
            { HeroMotionState.Blessing,               "blessing" },

            // Dano, Bloqueio, Morte & Vitoria
            { HeroMotionState.BlockReactLarge,        "Standing Block React Large" },
            { HeroMotionState.ReceiveDamage,          "recebendodano" },
            { HeroMotionState.ReactionHit,            "Reaction" },
            { HeroMotionState.Dying,                  "Dying" },
            { HeroMotionState.VictoryCelebration,     "COMEMORACAO" },
            { HeroMotionState.SwordsmanEndBattle,     "ENDBATLEESPADAXIM" },

            // AFK: permanece estritamente em Idle oficial por gênero (sem dança dos personagens!)
            { HeroMotionState.AfkDanceMale,           CharacterIdlePersonalityCatalog.IdleParadoMasculino },
            { HeroMotionState.AfkDanceFemale,         CharacterIdlePersonalityCatalog.IdleParadoFeminino },

            // Locomoção Avançada, Postura de Arma, Agachar, Pulo & Impactos Direcionais
            { HeroMotionState.SprintForward,          "Running" },
            { HeroMotionState.StrafeLeft,             "Sword_and_Shield_Pack_sword and shield strafe" },
            { HeroMotionState.StrafeRight,            "Sword_and_Shield_Pack_sword and shield strafe (2)" },
            { HeroMotionState.TurnInPlaceLeft,        "Pro_Melee_Axe_Pack_standing turn left 90" },
            { HeroMotionState.TurnInPlaceRight,       "Pro_Melee_Axe_Pack_standing turn right 90" },
            { HeroMotionState.Jump,                   "Pro_Melee_Axe_Pack_unarmed jump" },
            { HeroMotionState.RunningJump,            "Pro_Melee_Axe_Pack_unarmed jump running" },
            { HeroMotionState.CrouchIdle,             "Pro_Melee_Axe_Pack_crouch idle" },
            { HeroMotionState.CrouchWalk,             "Sword_and_Shield_Pack_sword and shield crouching" },
            { HeroMotionState.CrouchBlock,            "Sword_and_Shield_Pack_sword and shield crouch block idle" },
            { HeroMotionState.EquipWeapon,            "Pro_Melee_Axe_Pack_unarmed equip over shoulder" },
            { HeroMotionState.SheathWeapon,           "Sword_and_Shield_Pack_sheath sword 1" },
            { HeroMotionState.BlockIdle,              "Sword_and_Shield_Pack_sword and shield block idle" },
            { HeroMotionState.HitReactLeft,           "Pro_Melee_Axe_Pack_standing react large from left" },
            { HeroMotionState.HitReactRight,          "Pro_Melee_Axe_Pack_standing react large from right" },
            { HeroMotionState.HitReactGut,            "Pro_Melee_Axe_Pack_standing react large gut" },
            { HeroMotionState.WalkBackward,           "Pro_Melee_Axe_Pack_unarmed walk back" },
            { HeroMotionState.WalkStrafeLeft,         "Pro_Melee_Axe_Pack_standing walk left" },
            { HeroMotionState.WalkStrafeRight,        "Pro_Melee_Axe_Pack_standing walk right" },
            { HeroMotionState.Jog,                    "Pro_Melee_Axe_Pack_unarmed run forward" },
        };

        public HeroMotionState CurrentState { get; private set; } = HeroMotionState.IdleOrStop;
        public Animator UnityAnimator => _animator != null ? _animator : (_animator = GetComponentInChildren<Animator>(true));
        public string CurrentClipName => !string.IsNullOrEmpty(_activeDynamicClipName)
            ? _activeDynamicClipName
            : (ClipResourceNames.TryGetValue(CurrentState, out var n) ? n : "parado");
        /// <summary>Nome do recurso do clip que está tocando de fato (já com os overrides de perfil/arma).</summary>
        public double ActivePlayableTime => ActivePlayable.IsValid() ? ActivePlayable.GetTime() : -1.0;
        public double ActivePlayableSpeed => ActivePlayable.IsValid() ? ActivePlayable.GetSpeed() : -1.0;
        public int ActiveSlotIndex => _activeSlot;
        /// <summary>Só para verificação em lote: força o playback do clip ativo.</summary>
        public void DebugForceActivePlaybackSpeed(float speed) { if (ActivePlayable.IsValid()) ActivePlayable.SetSpeed(speed); }
        private bool _playbackFrozen;
        private double _playbackSpeedBeforeFreeze = 1.0;
        private bool _useUnscaledTime;
        /// <summary>
        /// Quando ativo (ex.: palco 3D do menu Ficha/Inventário), o PlayableGraph avança em tempo real
        /// (UnscaledGameTime) para que a respiração/Idle continue fluindo mesmo se o jogo estiver pausado.
        /// </summary>
        public bool UseUnscaledTime
        {
            get => _useUnscaledTime;
            set
            {
                if (_useUnscaledTime == value) return;
                _useUnscaledTime = value;
                if (_idleDriver != null) _idleDriver.UseUnscaledTime = value;
                if (_animator != null)
                    _animator.updateMode = _useUnscaledTime ? AnimatorUpdateMode.UnscaledTime : AnimatorUpdateMode.Normal;
                if (_graphInitialized && _graph.IsValid())
                    _graph.SetTimeUpdateMode(_useUnscaledTime ? DirectorUpdateMode.UnscaledGameTime : DirectorUpdateMode.GameTime);
            }
        }
        /// <summary>Stop/Petrify no mapa: a pose desta instância está congelada (mixer do PlayableGraph em velocidade 0).</summary>
        public bool PlaybackFrozen => _playbackFrozen;
        /// <summary>Velocidade do mixer da instância (1 = normal, 0 = congelado). -1 sem grafo.</summary>
        public double MixerSpeed => _graphInitialized && _mixer.IsValid() ? _mixer.GetSpeed() : -1.0;
        /// <summary>
        /// Congela/solta a animação só desta instância via mixer do PlayableGraph (playable.SetSpeed(0)); os clips filhos
        /// não são tocados, então trocas de clip/crossfade seguem normais por baixo e a pose volta exatamente de onde parou.
        /// Ao soltar, restaura a velocidade que o mixer tinha antes.
        /// </summary>
        public void SetPlaybackFrozen(bool frozen)
        {
            if (frozen == _playbackFrozen) return;
            if (!_graphInitialized || !_mixer.IsValid()) { _playbackFrozen = false; return; }
            if (frozen)
            {
                _playbackSpeedBeforeFreeze = _mixer.GetSpeed();
                _mixer.SetSpeed(0.0);
                _playbackFrozen = true;
            }
            else
            {
                _mixer.SetSpeed(_playbackSpeedBeforeFreeze > 0.0 ? _playbackSpeedBeforeFreeze : 1.0);
                _playbackFrozen = false;
            }
        }
        public string ActiveClipResourceName => ActivePlayable.IsValid() ? GetResourceNameOfClip(ActivePlayable.GetAnimationClip()) : CurrentClipName;
        public float IdleElapsedSeconds { get; private set; }
        public bool UseFemaleAfkDance { get; set; }
        public bool IsInCombatStance { get; set; }
        public bool IsCrouching { get; private set; }
        public bool IsDead { get; private set; }
        public int CurrentComboStep => _comboStepIndex;
        public float CurrentPlaybackSpeed { get; private set; } = 1.0f;
        public CharacterMotionProfile ActiveProfile { get; private set; }
        public WeaponMotionStyle ActiveWeaponStyle { get; private set; } = WeaponMotionStyle.OneHandBlade;
        public WeaponMotionPreset ActiveWeaponPreset { get; private set; }

        public const float ComboWindowSeconds = 1.45f;
        private float _comboWindowTimer;
        private float _sleeveClampWeight = 1.0f;
        private float _prevYawDeg;
        private bool _hasPrevYaw;
        private float _smoothedTurnBankDeg;
        private Transform _spineBankBone;
        private HumanoidAnatomicalHandAndArmPose _anatomicalHandPose;
        private CharacterWeaponAttachmentController _cachedWeaponController;

        /// <summary>Camada AAA de ergonomia de punhos/antebraços e empunhadura real dos 10 dedos.</summary>
        public bool EnableAnatomicalHandAndArmPose { get; set; } = true;

        private static readonly Dictionary<string, AnimationClip> _sharedClipCache =
            new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
        // O AnimationClip.name do FBX Mixamo costuma ser "mixamo.com"/"Scene"; guarda o nome do recurso para achar as medidas.
        private static readonly Dictionary<AnimationClip, string> _clipResourceNameByClip = new Dictionary<AnimationClip, string>();

        // ===== Locomoção sem foot sliding (velocidade da passada medida no Blender, ClipMotionTable) =====
        public const float MinGaitPlayback = 0.60f;
        public const float MaxGaitPlayback = 1.75f;
        public const float WalkRunHysteresis = 0.10f;
        public const float WalkMaxPlaybackBeforeJog = 1.55f;
        public const float GaitSyncBlendSeconds = 0.22f;
        private float _hipsHeightMeters = -1f;
        private float _hipsHeightScaleY = -1f;
        public float LastGroundSpeed { get; private set; }

        private readonly Dictionary<HeroMotionState, AnimationClip> _loadedClips = new Dictionary<HeroMotionState, AnimationClip>();
        private string _activeDynamicClipName;
        private int _comboStepIndex;
        private Animation _legacyAnim;
        private Animator _animator;

        // PlayableGraph para reproduzir clips Humanoid Mixamo com CrossFade suave (Editor + WebGL!)
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        // Camada de animação com N entradas: cada clip entra com fade-in e TODOS os anteriores saem
        // a partir do peso em que estavam (interromper uma transição no meio não dá "pop").
        public const int MixerSlotCount = 4;
        private readonly AnimationClipPlayable[] _pool = new AnimationClipPlayable[MixerSlotCount];
        private readonly float[] _poolFadeStartWeight = new float[MixerSlotCount];
        private float _activeFadeStartWeight;
        private int _activeSlot;
        private AnimationClipPlayable ActivePlayable => _pool[_activeSlot];
        private bool HasAnyPlayable
        {
            get
            {
                for (int i = 0; i < MixerSlotCount; i++)
                    if (_pool[i].IsValid()) return true;
                return false;
            }
        }
        private float _blendProgress = 1f;
        private float _blendDuration = 0.14f;
        private bool _graphInitialized;

        private const float CastReleaseMoveCancelFraction = 0.45f;
        private const float SkillOverrideMoveCancelFraction = 0.55f;
        private float _actionOverrideTimer;
        private float _actionOverrideTotalDuration;
        private float _overrideCancelableAfterFraction = -1f;
        private float _lastComboActionDurationSeconds;
        private float _runActiveSeconds;
        private float _runStopRemainingSeconds;
        private bool _isPlayingRunStop;
        private float _lastSurfaceY;
        private bool _hasLastSurfaceY;
        private Transform _leftFootBone;
        private Transform _rightFootBone;
        private bool _footBonesResolved;
        private Transform _leftForeArmBone;
        private Transform _rightForeArmBone;
        private Transform _leftHandBone;
        private Transform _rightHandBone;
        private Quaternion _leftForeArmBindRot;
        private Quaternion _rightForeArmBindRot;
        private Quaternion _leftHandBindRot;
        private Quaternion _rightHandBindRot;
        private bool _armBindResolved;
        private bool _hasSculptedSleeveForearms;

        private void Awake()
        {
            CacheBindPoseArmRotations();
            CaptureCervicalBindPose();
            LoadAllClipsFromResources();
            InitializePlayableGraph();
        }

        private void CacheBindPoseArmRotations()
        {
            if (_leftForeArmBone != null) return;
            foreach (var tr in GetComponentsInChildren<Transform>(true))
            {
                string n = tr.name;
                if (n.EndsWith("LeftForeArm", StringComparison.OrdinalIgnoreCase)) _leftForeArmBone = tr;
                else if (n.EndsWith("RightForeArm", StringComparison.OrdinalIgnoreCase)) _rightForeArmBone = tr;
                else if (n.EndsWith("LeftHand", StringComparison.OrdinalIgnoreCase)) _leftHandBone = tr;
                else if (n.EndsWith("RightHand", StringComparison.OrdinalIgnoreCase)) _rightHandBone = tr;
                else if (_spineBankBone == null && (n.EndsWith("Spine1", StringComparison.OrdinalIgnoreCase) || n.EndsWith("Spine2", StringComparison.OrdinalIgnoreCase)))
                    _spineBankBone = tr;
            }
            if (_leftForeArmBone != null) _leftForeArmBindRot = _leftForeArmBone.localRotation;
            if (_rightForeArmBone != null) _rightForeArmBindRot = _rightForeArmBone.localRotation;
            if (_leftHandBone != null) _leftHandBindRot = _leftHandBone.localRotation;
            if (_rightHandBone != null) _rightHandBindRot = _rightHandBone.localRotation;
        }

        private void Start()
        {
            if (!_graphInitialized)
                InitializePlayableGraph();
            if (!HasAnyPlayable)
                PlayClipForCurrentState(instant: true);
        }

        /// <summary>
        /// Permite avaliar o PlayableGraph Humanoid determinísticamente em EditMode / Batch QA GPU
        /// para posar o esqueleto em Idle ou Running real (sem ficar congelado em T-Pose).
        /// </summary>
        public void EvaluateGraphStepForBatch(float dt)
        {
            if (!_graphInitialized)
                InitializePlayableGraph();
            if (!HasAnyPlayable)
                PlayClipForCurrentState(instant: true);

            float step = Mathf.Max(0f, dt);
            UpdateCrossfadeAndLoop(step);
            if (!Application.isPlaying) TickTimedAction(step);
            if (!Application.isPlaying && _graph.IsValid())
            {
                _graph.Evaluate(step);
                ApplyStanceBodyYawCorrection();
                if (_idleDriver != null && _idleDriver.enabled) _idleDriver.ApplyNow(step);
                if (_footPlanting != null && _footPlanting.enabled) _footPlanting.ApplyNow(step);
                ApplyPhysiologicalCervicalClamp();
            }
        }

        /// <summary>
        /// Avalia imediatamente o PlayableGraph + IdlePersonality no frame atual (tanto em PlayMode quanto EditMode)
        /// para palcos 3D de UI (<see cref="UI.Hero3DInspectionStage"/> e <see cref="UI.PartyFormation3DStage"/>),
        /// eliminando 1º frame em T-pose e medições de bounds antes da pose real.
        /// </summary>
        public void EvaluateImmediateForShowcase(float stepSeconds = 0.02f)
        {
            if (!_graphInitialized)
                InitializePlayableGraph();
            if (!HasAnyPlayable)
                PlayClipForCurrentState(instant: true);

            float step = Mathf.Clamp(stepSeconds, 0f, 0.25f);
            UpdateCrossfadeAndLoop(step);
            if (_graph.IsValid())
            {
                if (!_graph.IsPlaying()) _graph.Play();
                _graph.Evaluate(step);
            }
            ApplyStanceBodyYawCorrection();
            if (_idleDriver != null && _idleDriver.enabled)
                _idleDriver.ApplyNow(0f);
            ApplyPhysiologicalCervicalClamp();
        }

        /// <summary>Liga ou desliga o IK de adaptação ao terreno (<see cref="HumanoidFootPlanting"/>) nesta instância (palcos 3D de UI mantêm desligado).</summary>
        public void SetFootPlantingEnabled(bool enabled)
        {
            if (_footPlanting != null)
            {
                _footPlanting.enabled = enabled;
                if (!enabled) _footPlanting.ResetState();
            }
        }

        public AnimationClip GetLoadedClip(HeroMotionState state)
        {
            return _loadedClips.TryGetValue(state, out var clip) ? clip : null;
        }

        /// <summary>
        /// Caminhos de Resources dos clips que <see cref="LoadAllClipsFromResources"/> + <see cref="ApplyProfile"/> vão pedir
        /// para este perfil (sem os que já estão no cache compartilhado). O spawn fatiado pré-carrega isto com LoadAsync.
        /// </summary>
        public static List<string> PredictClipResourcePaths(string profileId, bool combatStance)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in ClipResourceNames) set.Add("Animations/Hero/" + kv.Value);
            set.Add("Animations/Hero/" + CharacterIdlePersonalityCatalog.IdleParadoMasculino);
            set.Add("Animations/Hero/" + CharacterIdlePersonalityCatalog.IdleParadoFeminino);
            set.Add("Animations/Hero/masculinocorrendo");
            set.Add("Animations/Hero/IdleSOLDADOPARADO");
            var prof = string.IsNullOrEmpty(profileId) ? null : CharacterActionProfileCatalog.GetProfile(profileId);
            if (prof != null)
            {
                foreach (var n in new[] { prof.IdleClip, prof.CombatIdleClip, prof.WalkClip, prof.RunClip, prof.RunStopClip, prof.StrafeClip,
                             prof.Attack1Clip, prof.Attack2Clip, prof.Attack3Clip, prof.DodgeClip, prof.BlockClip, prof.CastDefaultClip,
                             prof.VictoryClip, prof.HitClip, prof.DeathClip })
                    if (!string.IsNullOrEmpty(n) && !_sharedClipCache.ContainsKey(n)) set.Add("Animations/Hero/" + n);
            }
            return new List<string>(set);
        }

        /// <summary>Clips que <see cref="ApplyWeaponMotionStyle"/> vai pedir para o estilo (campos *Clip do preset), fora do cache.</summary>
        public static List<string> PredictWeaponStyleClipPaths(WeaponMotionStyle style)
        {
            var list = new List<string>();
            var preset = WeaponMotionStyleCatalog.GetPreset(style);
            if (preset == null) return list;
            var seen = new HashSet<string>(StringComparer.Ordinal) { "Running" };
            foreach (var f in preset.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public))
                if (f.FieldType == typeof(string) && f.Name.EndsWith("Clip", StringComparison.Ordinal) && f.GetValue(preset) is string v && !string.IsNullOrEmpty(v))
                    seen.Add(v);
            foreach (var v in seen) if (!_sharedClipCache.ContainsKey(v)) list.Add("Animations/Hero/" + v);
            return list;
        }

        public static AnimationClip LoadClipByResourceName(string clipResourceName)
        {
            if (string.IsNullOrEmpty(clipResourceName)) return null;
            if (_sharedClipCache.TryGetValue(clipResourceName, out var cached))
                return cached;

            var clip = LoadFirstClip("Animations/Hero/" + clipResourceName);
            if (clip == null)
            {
                string nfc = clipResourceName.Normalize(System.Text.NormalizationForm.FormC);
                if (nfc != clipResourceName) clip = LoadFirstClip("Animations/Hero/" + nfc);
            }
            if (clip != null && !_clipResourceNameByClip.ContainsKey(clip))
                _clipResourceNameByClip[clip] = clipResourceName;
            if (clip == null && clipResourceName.IndexOf("afk3sec", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                clip = LoadFirstClip("Animations/Hero/parado")
                       ?? LoadFirstClip("Animations/Hero/IdleSOLDADOPARADO");
            }
            _sharedClipCache[clipResourceName] = clip;
            return clip;
        }

        /// <summary>
        /// Adapta automaticamente toda a biomecânica de movimento (postura de combate, locomoção 8-direções,
        /// pulo, agachar, sacar/guardar, bloqueio, impactos direcionais e combo 3-hits) à arma 3D equipada!
        /// </summary>
        public void ApplyWeaponMotionStyle(WeaponMotionStyle style, bool refreshCurrentClip = false)
        {
            ActiveWeaponStyle = style;
            ActiveWeaponPreset = WeaponMotionStyleCatalog.GetPreset(style);
            if (ActiveWeaponPreset == null) return;

            var p = ActiveWeaponPreset;
            string weaponCombatIdle = ResolveWeaponBoundCombatStanceClipName() ?? p.CombatIdleClip;
            OverrideStateClip(HeroMotionState.SoldierIdle, weaponCombatIdle);
            OverrideStateClip(HeroMotionState.RunBackward, p.RunBackClip);
            OverrideStateClip(HeroMotionState.WalkBackward, p.WalkBackClip);
            OverrideStateClip(HeroMotionState.WalkStrafeLeft, p.WalkLeftClip);
            OverrideStateClip(HeroMotionState.WalkStrafeRight, p.WalkRightClip);
            OverrideStateClip(HeroMotionState.StrafeSide, p.RunLeftClip);
            OverrideStateClip(HeroMotionState.StrafeLeft, p.RunLeftClip);
            OverrideStateClip(HeroMotionState.StrafeRight, p.RunRightClip);
            OverrideStateClip(HeroMotionState.RunStopTransition, p.RunStopClip);
            OverrideStateClip(HeroMotionState.TurnInPlaceLeft, p.TurnLeftClip);
            OverrideStateClip(HeroMotionState.TurnInPlaceRight, p.TurnRightClip);
            OverrideStateClip(HeroMotionState.Jump, p.JumpClip);
            OverrideStateClip(HeroMotionState.RunningJump, p.RunningJumpClip);
            OverrideStateClip(HeroMotionState.CrouchIdle, p.CrouchIdleClip);
            OverrideStateClip(HeroMotionState.CrouchWalk, p.CrouchWalkClip);
            OverrideStateClip(HeroMotionState.CrouchBlock, p.CrouchBlockClip);
            OverrideStateClip(HeroMotionState.EquipWeapon, p.EquipClip);
            OverrideStateClip(HeroMotionState.SheathWeapon, p.SheathClip);
            OverrideStateClip(HeroMotionState.BlockIdle, p.BlockIdleClip);
            OverrideStateClip(HeroMotionState.BlockReactLarge, p.BlockReactClip);
            OverrideStateClip(HeroMotionState.HitReactLeft, p.HitLeftClip);
            OverrideStateClip(HeroMotionState.HitReactRight, p.HitRightClip);
            OverrideStateClip(HeroMotionState.HitReactGut, p.HitGutClip);
            OverrideStateClip(HeroMotionState.ArcherSpecialDodge, p.DodgeClip);
            OverrideStateClip(HeroMotionState.Dying, p.DeathClip);

            if (HasEquippedWeapon)
            {
                // Regra do combate: ataque normal e guarda de combate são conectados à ARMA equipada;
                // o que muda por classe/skill são as animações de SPELL!
                // IdleOrStop permanece SEMPRE no idle relaxado — PlayClipForCurrentState resolve a guarda em combate.
                if (ActiveProfile == null)
                {
                    if (IsInCombatStance)
                    {
                        OverrideStateClip(HeroMotionState.HeroWalk1, p.WalkForwardClip);
                        OverrideStateClip(HeroMotionState.RunForward, p.RunForwardClip);
                        OverrideStateClip(HeroMotionState.SprintForward, p.RunForwardClip);
                    }
                    else
                    {
                        OverrideStateClip(HeroMotionState.SprintForward, "Running");
                    }
                }
                else
                {
                    if (IsInCombatStance)
                    {
                        OverrideStateClip(HeroMotionState.HeroWalk1, p.WalkForwardClip);
                        OverrideStateClip(HeroMotionState.RunForward, p.RunForwardClip);
                        OverrideStateClip(HeroMotionState.SprintForward, p.RunForwardClip);
                    }
                    else
                    {
                        OverrideStateClip(HeroMotionState.SprintForward, ActiveProfile.RunClip);
                    }
                    OverrideStateClip(HeroMotionState.ArcherSpecialDodge, ActiveProfile.DodgeClip);
                }

                OverrideStateClip(HeroMotionState.IdleOrStop, ResolveRelaxedIdleClipName());
                OverrideStateClip(HeroMotionState.StrikeObject, p.ComboHit1Clip);
                OverrideStateClip(HeroMotionState.MeleeDownwardAttack, p.ComboHit2Clip);
                OverrideStateClip(HeroMotionState.CriticalStepBackAttack, p.ComboHit3Clip);
            }
            else if (ActiveProfile == null)
            {
                if (IsInCombatStance)
                {
                    OverrideStateClip(HeroMotionState.HeroWalk1, p.WalkForwardClip);
                    OverrideStateClip(HeroMotionState.RunForward, p.RunForwardClip);
                    OverrideStateClip(HeroMotionState.SprintForward, p.RunForwardClip);
                }
                else
                {
                    OverrideStateClip(HeroMotionState.SprintForward, "Running");
                }

                OverrideStateClip(HeroMotionState.StrikeObject, p.ComboHit1Clip);
                OverrideStateClip(HeroMotionState.MeleeDownwardAttack, p.ComboHit2Clip);
                OverrideStateClip(HeroMotionState.CriticalStepBackAttack, p.ComboHit3Clip);
            }
            else
            {
                // Desarmado: preserva a assinatura própria do perfil do personagem
                OverrideStateClip(HeroMotionState.SprintForward, ActiveProfile.RunClip);
                OverrideStateClip(HeroMotionState.StrikeObject, ActiveProfile.Attack1Clip);
                OverrideStateClip(HeroMotionState.MeleeDownwardAttack, ActiveProfile.Attack2Clip);
                OverrideStateClip(HeroMotionState.CriticalStepBackAttack, ActiveProfile.Attack3Clip);
                OverrideStateClip(HeroMotionState.ArcherSpecialDodge, ActiveProfile.DodgeClip);
            }

            EnsureFastGaitClip();
            RefreshGunCombatLocomotion();
            if (refreshCurrentClip && _graphInitialized && _actionOverrideTimer <= 0f && !IsDead)
                PlayClipForCurrentState(instant: false, previousState: CurrentState);
        }

        private bool _isMonsterHumanoidLocomotion;

        /// <summary>
        /// Configura estilo de arma para monstros humanoides (Khar-Dûn e outros planetas):
        /// preserva golpes/bloqueios/reações distintos por família de arma (1M, 2M Pesada, Adagas Duplas),
        /// mas mantém locomoção e idle eretos e limpos (sem ginga de capoeira em adagas duplas, sem andar
        /// agachado de machado 2M e sem idle torto 50° de espada+escudo).
        /// </summary>
        public void ApplyMonsterWeaponLocomotion(MonsterWeaponMotionKind kind, bool refreshCurrentClip = false)
        {
            _isMonsterHumanoidLocomotion = true;
            WeaponMotionStyle style = kind == MonsterWeaponMotionKind.TwoHandHeavy
                ? WeaponMotionStyle.TwoHandHeavy
                : WeaponMotionStyle.OneHandBlade;
            ApplyWeaponMotionStyle(style, refreshCurrentClip: false);

            // Locomoção e idle eretos, medidos em ClipMotionTable (zero patinação, zero capoeira, zero pose zumbi)
            OverrideStateClip(HeroMotionState.IdleOrStop, "IdleSOLDADOPARADO");
            OverrideStateClip(HeroMotionState.SoldierIdle, "IdleSOLDADOPARADO");
            OverrideStateClip(HeroMotionState.HeroWalk1, "Pro_Melee_Axe_Pack_unarmed walk forward");
            OverrideStateClip(HeroMotionState.WalkBackward, "Pro_Melee_Axe_Pack_unarmed walk back");
            OverrideStateClip(HeroMotionState.WalkStrafeLeft, "Pro_Melee_Axe_Pack_standing walk left");
            OverrideStateClip(HeroMotionState.WalkStrafeRight, "Pro_Melee_Axe_Pack_standing walk right");
            OverrideStateClip(HeroMotionState.Jog, "Pro_Melee_Axe_Pack_unarmed run forward");
            OverrideStateClip(HeroMotionState.RunForward, "Pro_Melee_Axe_Pack_unarmed run forward");
            OverrideStateClip(HeroMotionState.RunStopTransition, "masculinocorreepara");
            OverrideStateClip(HeroMotionState.ArcherSpecialDodge, "Pro_Melee_Axe_Pack_standing turn left 90");

            EnsureFastGaitClip();
            if (refreshCurrentClip && _graphInitialized && _actionOverrideTimer <= 0f && !IsDead)
                PlayClipForCurrentState(instant: false, previousState: CurrentState);
        }

        /// <summary>
        /// O estado de sprint usa o clip de corrida MAIS RÁPIDO medido entre a corrida do perfil e "Running",
        /// para o sprint nunca precisar de playback acima de MaxGaitPlayback (pés patinando).
        /// </summary>
        private void EnsureFastGaitClip()
        {
            AnimationClip best = null;
            float bestNorm = -1f;
            void Consider(string name)
            {
                var c = LoadClipByResourceName(name);
                if (c != null && TryGetClipMotion(c, out var d) && d.StrideSpeedNorm > bestNorm) { best = c; bestNorm = d.StrideSpeedNorm; }
            }
            if (_loadedClips.TryGetValue(HeroMotionState.RunForward, out var run) && run != null && TryGetClipMotion(run, out var rd))
            { best = run; bestNorm = rd.StrideSpeedNorm; }
            Consider(ActiveProfile?.RunClip);
            Consider("Running");
            if (best != null) _loadedClips[HeroMotionState.SprintForward] = best;
        }

        /// <summary>
        /// Alterna entre postura relaxada de exploração e postura de combate com a arma em punho,
        /// tocando a animação real de sacar ou embainhar a arma!
        /// </summary>
        public void SetCombatStance(bool inCombat, bool playTransitionAnim = true)
            => SetCombatStance(inCombat, playTransitionAnim, forceRefresh: false);

        public void SetCombatStance(bool inCombat, bool playTransitionAnim, bool forceRefresh)
        {
            bool stanceChanged = IsInCombatStance != inCombat;
            if (!stanceChanged && !forceRefresh) return;
            IsInCombatStance = inCombat;

            if (!_isMonsterHumanoidLocomotion)
            {
                string combatIdleClip = null;
                if (HasEquippedWeapon)
                {
                    combatIdleClip = ResolveWeaponBoundCombatStanceClipName()
                        ?? ActiveWeaponPreset?.CombatIdleClip;
                }
                else if (_arcanaPersonalityActive && _activeArcanaGenderSet != null)
                {
                    combatIdleClip = _activeArcanaGenderSet.CombatStanceClip;
                }
                else if (ActiveWeaponPreset != null)
                {
                    combatIdleClip = ActiveWeaponPreset.CombatIdleClip;
                }

                if (!string.IsNullOrEmpty(combatIdleClip))
                    OverrideStateClip(HeroMotionState.SoldierIdle, combatIdleClip);
                if (!inCombat)
                    OverrideStateClip(HeroMotionState.IdleOrStop, ResolveRelaxedIdleClipName());

                if (ActiveWeaponPreset != null)
                {
                    OverrideStateClip(HeroMotionState.HeroWalk1, inCombat ? ActiveWeaponPreset.WalkForwardClip : (ActiveProfile?.WalkClip ?? "ANDARDOHEROI1"));
                    OverrideStateClip(HeroMotionState.RunForward, inCombat ? ActiveWeaponPreset.RunForwardClip : (ActiveProfile?.RunClip ?? "Running"));
                    OverrideStateClip(HeroMotionState.SprintForward, inCombat ? ActiveWeaponPreset.RunForwardClip : (ActiveProfile?.RunClip ?? "Running"));
                }
            }
            EnsureFastGaitClip();

            if (playTransitionAnim && stanceChanged && !IsDead)
                TriggerActionAnimation(inCombat ? HeroMotionState.EquipWeapon : HeroMotionState.SheathWeapon, 0.72f);
            else if (_graphInitialized && _actionOverrideTimer <= 0f && !IsDead)
                PlayClipForCurrentState(instant: false, previousState: CurrentState);
            RefreshGunCombatLocomotion(); // a postura pode ter trocado andar/correr: reaplica a locomoção com rifle
        }

        /// <summary>
        /// Executa o Combo Encadeado de 3 Golpes (Hit 1 → Hit 2 → Hit 3 Finisher) com a arma equipada,
        /// respeitando a janela de combo dinâmica (mínimo 1.45s) e girando suavemente para o alvo!
        /// </summary>
        public int TriggerWeaponComboAttack(Vector3? targetWorldPos = null, float speedMultiplier = 1.0f)
        {
            if (IsDead) return 0;

            int chainLen = PlanetDiscover.Core.Combat.AttackTimingRules.BasicAttackChainLength;
            if (_comboWindowTimer > 0f)
                _comboStepIndex = (_comboStepIndex + 1) % chainLen;
            else
                _comboStepIndex = 0;

            bool isFinisher = _comboStepIndex == chainLen - 1;

            // Prioridade 1 (com arma equipada): combo de 4 hits conectado à ARMA em punho (WeaponMotionStyleCatalog)!
            // Prioridade 2 (desarmado): combo da Classe Arcana ou perfil do personagem.
            string clipName = null;
            float profileBaseSpeed = isFinisher ? 1.05f : 1.16f;
            if (PreferWeaponCombo)
            {
                bool isFemale = ResolveEffectiveIsFemale();
                var wc = _cachedWeaponController
                    ?? GetComponent<CharacterWeaponAttachmentController>()
                    ?? GetComponentInChildren<CharacterWeaponAttachmentController>()
                    ?? GetComponentInParent<CharacterWeaponAttachmentController>();
                string wpnPath = wc != null ? wc.ActiveRightModelPath : null;
                var kind = ResolveWeaponKindFromStyleOrPath(ActiveWeaponStyle, wpnPath);
                bool twoHand = ActiveWeaponStyle == WeaponMotionStyle.TwoHandHeavy
                    || ActiveWeaponStyle == WeaponMotionStyle.TridentOrPolearm
                    || (!string.IsNullOrEmpty(wpnPath) && wpnPath.ToLowerInvariant().Contains("2m"));
                var cat = WeaponMotionStyleCatalog.CategoryFor(kind, twoHand, _gunFamily, wpnPath);
                var clips = WeaponMotionStyleCatalog.GetWeaponComboClips(cat, isFemale);
                if (clips != null && clips.Count > 0)
                    clipName = PickFirstLoadableFrom(clips, _comboStepIndex);
                if (string.IsNullOrEmpty(clipName) && ActiveWeaponPreset != null)
                {
                    clipName = _comboStepIndex == 0 ? ActiveWeaponPreset.ComboHit1Clip
                        : (_comboStepIndex == 1 ? ActiveWeaponPreset.ComboHit2Clip
                        : (_comboStepIndex == 2 ? ActiveWeaponPreset.ComboHit3Clip : ActiveWeaponPreset.KickOrFinisherClip));
                }
            }
            else
            {
                int arcanaStepIdx = _comboStepIndex < 3 ? _comboStepIndex : 2;
                string arcanaComboClip = ResolveArcanaComboClipForStep(arcanaStepIdx, out var arcanaStep);
                if (_comboStepIndex == 3 && ActiveWeaponPreset != null && !string.IsNullOrEmpty(ActiveWeaponPreset.KickOrFinisherClip)
                    && LoadClipByResourceName(ActiveWeaponPreset.KickOrFinisherClip) != null)
                {
                    clipName = ActiveWeaponPreset.KickOrFinisherClip;
                    profileBaseSpeed = 1.08f;
                }
                else if (!string.IsNullOrEmpty(arcanaComboClip) && arcanaStep != null)
                {
                    clipName = arcanaComboClip;
                    profileBaseSpeed = arcanaStep.PlaybackSpeed;
                }
                else if (ActiveProfile != null)
                {
                    clipName = _comboStepIndex == 0 ? ActiveProfile.Attack1Clip
                        : (_comboStepIndex == 1 ? ActiveProfile.Attack2Clip : ActiveProfile.Attack3Clip);
                    profileBaseSpeed = _comboStepIndex == 0 ? ActiveProfile.Attack1Speed
                        : (_comboStepIndex == 1 ? ActiveProfile.Attack2Speed : ActiveProfile.Attack3Speed);
                }
                else if (ActiveWeaponPreset != null)
                {
                    clipName = _comboStepIndex == 0 ? ActiveWeaponPreset.ComboHit1Clip
                        : (_comboStepIndex == 1 ? ActiveWeaponPreset.ComboHit2Clip
                        : (_comboStepIndex == 2 ? ActiveWeaponPreset.ComboHit3Clip : ActiveWeaponPreset.KickOrFinisherClip));
                }
            }

            var clip = LoadClipByResourceName(clipName);
            float combatLogicMult = CombatLogicSettings.Active != null ? CombatLogicSettings.Active.HeroSwingSpeedMultiplier : 1.15f;
            float spd = Mathf.Clamp(profileBaseSpeed * speedMultiplier * combatLogicMult, 0.75f, 2.35f);
            float dur = clip != null ? Mathf.Clamp(clip.length / spd, 0.36f, 1.15f) : 0.62f;
            _lastComboActionDurationSeconds = dur;
            _comboWindowTimer = PlanetDiscover.Core.Combat.CombatFluidityRules.ComputeSafeComboWindowSeconds(
                ResolveDynamicComboIntervalSeconds(dur), ComboWindowSeconds);

            CurrentState = _comboStepIndex == 0 ? HeroMotionState.StrikeObject
                : (_comboStepIndex == 1 ? HeroMotionState.MeleeDownwardAttack : HeroMotionState.CriticalStepBackAttack);
            SetActionOverrideTimer(dur, SkillOverrideMoveCancelFraction);
            IdleElapsedSeconds = 0f;
            _isPlayingRunStop = false;

            if (targetWorldPos.HasValue)
            {
                Vector3 look = targetWorldPos.Value - transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
            }

            if (clip != null)
            {
                _activeDynamicClipName = clipName;
                PlaySpecificClip(clip, spd, instant: false, loop: false, blendSeconds: 0.08f);
                BeginRealisticSwingInertiaCurve(spd, dur);
            }
            else
            {
                PlayClipForCurrentState(instant: false, previousState: HeroMotionState.IdleOrStop);
            }

            // Eco de movimento da espada/arma durante o golpe normal (mais intenso no 4º golpe finisher!)
            TriggerSwingEchoTrail(
                durationSeconds: Mathf.Clamp(dur * 0.72f, 0.24f, 0.65f),
                tint: isFinisher
                    ? new Color(1.00f, 0.72f, 0.24f, 0.90f)
                    : WeaponSwingTrailController.ResolveSwingTint(DamagePopupKind.Physical),
                intensity: isFinisher ? 1.28f : 1.02f,
                trailPersistence: isFinisher ? 0.28f : 0.22f);

            return _comboStepIndex + 1;
        }

        private static PlanetDiscover.Core.Items.WeaponKind ResolveWeaponKindFromStyleOrPath(WeaponMotionStyle style, string path)
        {
            string low = (path ?? string.Empty).ToLowerInvariant();
            if (low.Contains("adaga") || low.Contains("dagger") || low.Contains("faca") || low.Contains("punhal")) return PlanetDiscover.Core.Items.WeaponKind.Sword;
            if (low.Contains("lamina_oculta") || low.Contains("hidden")) return PlanetDiscover.Core.Items.WeaponKind.HiddenBlade;
            if (low.Contains("rapieira") || low.Contains("rapier") || low.Contains("katana")) return PlanetDiscover.Core.Items.WeaponKind.Rapier;
            if (low.Contains("foice") || low.Contains("scythe")) return PlanetDiscover.Core.Items.WeaponKind.Scythe;
            if (low.Contains("machado") || low.Contains("axe")) return PlanetDiscover.Core.Items.WeaponKind.Axe;
            if (low.Contains("tridente") || low.Contains("trident") || low.Contains("lanca") || low.Contains("lance")) return PlanetDiscover.Core.Items.WeaponKind.Trident;
            if (low.Contains("ancora") || low.Contains("anchor")) return PlanetDiscover.Core.Items.WeaponKind.AnchorBlade;
            if (low.Contains("chicote") || low.Contains("whip")) return PlanetDiscover.Core.Items.WeaponKind.Whip;
            if (low.Contains("leque") || low.Contains("fan")) return PlanetDiscover.Core.Items.WeaponKind.WarFans;
            if (low.Contains("chakram")) return PlanetDiscover.Core.Items.WeaponKind.Chakram;
            if (low.Contains("cajado") || low.Contains("staff")) return PlanetDiscover.Core.Items.WeaponKind.Staff;
            if (low.Contains("grimorio") || low.Contains("spellbook") || low.Contains("livro")) return PlanetDiscover.Core.Items.WeaponKind.Spellbook;
            if (low.Contains("orbe") || low.Contains("orb")) return PlanetDiscover.Core.Items.WeaponKind.AntimatterOrb;
            if (low.Contains("escudo") || low.Contains("shield")) return PlanetDiscover.Core.Items.WeaponKind.Shield;
            if (low.Contains("arco") || low.Contains("bow")) return PlanetDiscover.Core.Items.WeaponKind.Bow;
            if (low.Contains("rifle") || low.Contains("canhao") || low.Contains("engenheiro")) return PlanetDiscover.Core.Items.WeaponKind.Rifle;
            if (low.Contains("pistola") || low.Contains("pistol")) return PlanetDiscover.Core.Items.WeaponKind.DualPistols;
            switch (style)
            {
                case WeaponMotionStyle.SwordAndShield: return PlanetDiscover.Core.Items.WeaponKind.Shield;
                case WeaponMotionStyle.OneHandBlade: return PlanetDiscover.Core.Items.WeaponKind.Sword;
                case WeaponMotionStyle.TwoHandHeavy: return PlanetDiscover.Core.Items.WeaponKind.Sword;
                case WeaponMotionStyle.RangedRifleOrBow: return PlanetDiscover.Core.Items.WeaponKind.Bow;
                case WeaponMotionStyle.DualFansOrChakram: return PlanetDiscover.Core.Items.WeaponKind.WarFans;
                case WeaponMotionStyle.ArcaneStaffOrOrb: return PlanetDiscover.Core.Items.WeaponKind.Staff;
                case WeaponMotionStyle.TridentOrPolearm: return PlanetDiscover.Core.Items.WeaponKind.Trident;
                default: return PlanetDiscover.Core.Items.WeaponKind.None;
            }
        }

        private bool _swingInertiaCurveActive;
        private float _swingInertiaElapsed;
        private float _swingInertiaDuration = 0.65f;
        private float _swingInertiaBaseSpeed = 1.0f;

        /// <summary>
        /// Curva Biomecânica Não-Linear de Realismo de Golpe (ArcheAge Chronicles Feel):
        /// - 0%..16%  (Windup)          : tensão contida (0.92x..1.05x)
        /// - 16%..50% (Snap Strike)     : aceleração atingindo o alvo (pico 1.38x)
        /// - 50%..82% (End Deceleration): desaceleração no extremo final do arco (1.02x..0.85x, sem câmera lenta)
        /// - 82%..100%(Counter Return)  : retomada ágil voltando o golpe (0.92x..1.16x)
        /// </summary>
        public static float EvaluateRealisticSwingVelocityCurve(float normalizedTime01)
        {
            float t = Mathf.Clamp01(normalizedTime01);
            if (t < 0.16f)
                return Mathf.Lerp(0.92f, 1.05f, t / 0.16f);
            if (t < 0.50f)
            {
                float u = (t - 0.16f) / 0.34f;
                return Mathf.Lerp(1.18f, 1.38f, Mathf.Sin(u * Mathf.PI));
            }
            if (t < 0.82f)
            {
                float u = (t - 0.50f) / 0.32f;
                // Peso natural sem travar em câmera lenta (antes caía para 0.42x!)
                return Mathf.Lerp(1.02f, 0.85f, Mathf.SmoothStep(0f, 1f, u));
            }
            float r = (t - 0.82f) / 0.18f;
            return Mathf.Lerp(0.92f, 1.16f, Mathf.SmoothStep(0f, 1f, r));
        }

        public void BeginRealisticSwingInertiaCurve(float baseSpeed, float durationSeconds)
        {
            _swingInertiaCurveActive = true;
            _swingInertiaElapsed = 0f;
            _swingInertiaBaseSpeed = Mathf.Clamp(baseSpeed, 0.55f, 2.0f);
            _swingInertiaDuration = Mathf.Max(0.24f, durationSeconds);
        }

        private WeaponSwingTrailController _unarmedSwingTrail;

        public void TriggerSwingEchoTrail(float durationSeconds = 0.36f, Color? tint = null, float intensity = 1.0f, float trailPersistence = 0.21f)
        {
            var weaponCtrl = GetComponent<CharacterWeaponAttachmentController>();
            if (weaponCtrl != null)
            {
                weaponCtrl.TriggerWeaponSwingTrail(durationSeconds, tint, intensity, trailPersistence);
                return;
            }

            if (_unarmedSwingTrail == null)
            {
                Transform limb = _rightHandBone ?? transform;
                _unarmedSwingTrail = limb.gameObject.GetComponent<WeaponSwingTrailController>()
                    ?? limb.gameObject.AddComponent<WeaponSwingTrailController>();
                _unarmedSwingTrail.ConfigureForLimb(limb, 0.48f);
            }
            _unarmedSwingTrail.BeginSwing(durationSeconds, tint, intensity, trailPersistence);
        }

        public void TriggerJump(bool isRunning = false)
        {
            if (IsDead) return;
            IsCrouching = false;
            var st = isRunning ? HeroMotionState.RunningJump : HeroMotionState.Jump;
            var clip = GetLoadedClip(st);
            float dur = clip != null ? Mathf.Clamp(clip.length, 0.55f, 1.05f) : 0.72f;
            TriggerActionAnimation(st, dur);
        }

        public void TriggerDodge()
        {
            if (IsDead) return;
            CancelAttackFootwork();
            IsCrouching = false;
            string profileDodge = ActiveProfile?.DodgeClip;
            if (!string.IsNullOrWhiteSpace(profileDodge)
                && profileDodge.StartsWith("Dodge_Authored_", StringComparison.OrdinalIgnoreCase))
            {
                var info = PlayTimedAction(profileDodge, HeroMotionState.ArcherSpecialDodge, DodgeRollState.MoveSeconds, "dodge",
                    null, 0.05f, 0.9f, 2.2f, 0.72f);
                if (info.Valid) return;
            }
            var clip = GetLoadedClip(HeroMotionState.ArcherSpecialDodge);
            float dur = clip != null ? Mathf.Clamp(clip.length / 1.18f, 0.45f, 0.95f) : 0.62f;
            TriggerActionAnimation(HeroMotionState.ArcherSpecialDodge, dur);
        }

        public void SetCrouching(bool crouching)
        {
            if (IsDead || IsCrouching == crouching) return;
            IsCrouching = crouching;
            IdleElapsedSeconds = 0f;
        }

        public void TriggerDirectionalHit(Vector3 attackerWorldPos)
        {
            if (IsDead) return;
            Vector3 toAttacker = attackerWorldPos - transform.position;
            toAttacker.y = 0f;
            HeroMotionState hitState = HeroMotionState.HitReactGut;
            if (toAttacker.sqrMagnitude > 0.01f)
            {
                float rightDot = Vector3.Dot(transform.right, toAttacker.normalized);
                if (rightDot < -0.35f) hitState = HeroMotionState.HitReactLeft;
                else if (rightDot > 0.35f) hitState = HeroMotionState.HitReactRight;
            }
            TriggerActionAnimation(hitState, 0.48f);
        }

        public void TriggerDeath() => TriggerDeath(1f);

        /// <summary>Morte que fica no chão (não volta ao idle). <paramref name="playbackSpeed"/> acelera a queda
        /// (ex.: "Dying" só chega ao chão em 3,3 s de clip).</summary>
        public void TriggerDeath(float playbackSpeed)
        {
            if (IsDead) return;
            var prevState = CurrentState;
            BeginDeadState();
            var deathClip = EnsureDyingClipLoaded();
            PlayClipForCurrentState(instant: false, previousState: prevState);
            if (deathClip == null) return;
            if (playbackSpeed > 0.01f && Mathf.Abs(playbackSpeed - 1f) > 0.01f && ActivePlayable.IsValid())
            {
                float safeSpeed = Mathf.Clamp(playbackSpeed, 0.25f, 3.0f);
                ActivePlayable.SetSpeed(safeSpeed);
                CurrentPlaybackSpeed = safeSpeed;
            }
        }

        /// <summary>
        /// Posiciona imediatamente o corpo no último quadro da animação de morte (deitado no chão),
        /// para aliados que já nascem, recarregam ou voltam da Reserva com estado caído (<c>IsDowned || CurrentHp &lt;= 0</c>).
        /// </summary>
        public void TriggerDeathInstant()
        {
            if (IsDead && CurrentState == HeroMotionState.Dying && ActivePlayable.IsValid() && CurrentPlaybackSpeed <= 0.001f)
                return;
            var prevState = CurrentState;
            BeginDeadState();
            var deathClip = EnsureDyingClipLoaded();
            if (deathClip == null) return;
            PlayClipForCurrentState(instant: true, previousState: prevState);
            if (ActivePlayable.IsValid())
            {
                double endTime = deathClip.length > 0.02f ? Math.Max(0.0, deathClip.length - 0.001) : 0.0;
                ActivePlayable.SetTime(endTime);
                ActivePlayable.SetSpeed(0.0);
                CurrentPlaybackSpeed = 0f;
            }
        }

        private void BeginDeadState()
        {
            IsDead = true;
            CancelAttackFootwork();
            if (_timedActive) { _timedActive = false; RaiseActionEvent(ActionEventKind.End, _timedTag); }
            _postImpactBlendActive = false;
            _lastComboActionDurationSeconds = 0f;
            _isPlayingRunStop = false;
            _runStopRemainingSeconds = 0f;
            _pendingReturnToIdleAfterOverride = false;
            _swingInertiaCurveActive = false;
            SetActionOverrideTimer(999f);
            if (_playbackFrozen) SetPlaybackFrozen(false);
            else _playbackFrozen = false;
            CurrentState = HeroMotionState.Dying;
        }

        private AnimationClip EnsureDyingClipLoaded()
        {
            if (_loadedClips.Count == 0)
                LoadAllClipsFromResources();
            if (_loadedClips.TryGetValue(HeroMotionState.Dying, out var existing) && existing != null)
                return existing;
            if (ActiveProfile != null && !string.IsNullOrEmpty(ActiveProfile.DeathClip))
                OverrideStateClip(HeroMotionState.Dying, ActiveProfile.DeathClip);
            if (!_loadedClips.TryGetValue(HeroMotionState.Dying, out existing) || existing == null)
                OverrideStateClip(HeroMotionState.Dying, "Dying");
            return _loadedClips.TryGetValue(HeroMotionState.Dying, out existing) ? existing : null;
        }

        /// <summary>Segundos de clip até o quadril chegar ao chão (medido no Blender, 90% da queda).</summary>
        public static float GetDeathFallClipSeconds(string clipResourceName)
        {
            switch (clipResourceName)
            {
                case "Dying": return 3.27f;
                case "Sword_and_Shield_Pack_sword and shield death": return 1.60f;
                case "Sword_and_Shield_Pack_sword and shield death (2)": return 3.17f;
                default: return 1.6f;
            }
        }

        /// <summary>Reação curta e direcional ao golpe (tempo medido: pico em ~0,14 s, some em ~0,4 s).
        /// Não interrompe um golpe já comprometido (o inimigo termina o ataque que telegrafou).</summary>
        public bool TriggerTimedHitReact(Vector3 attackerWorldPos, float maxSeconds = 0.42f)
        {
            if (IsDead || IsActionCommitted) return false;
            if (_loadedClips.Count == 0) LoadAllClipsFromResources();
            Vector3 toAttacker = attackerWorldPos - transform.position;
            toAttacker.y = 0f;
            HeroMotionState hitState = HeroMotionState.HitReactGut;
            if (toAttacker.sqrMagnitude > 0.01f)
            {
                float rightDot = Vector3.Dot(transform.right, toAttacker.normalized);
                if (rightDot < -0.35f) hitState = HeroMotionState.HitReactLeft;
                else if (rightDot > 0.35f) hitState = HeroMotionState.HitReactRight;
            }
            if (!_loadedClips.TryGetValue(hitState, out var clip) || clip == null)
            {
                hitState = HeroMotionState.ReactionHit;
                if (!_loadedClips.TryGetValue(hitState, out clip) || clip == null) return false;
            }
            // pico em ~0,14 s, playback ≤1,6x (2,2x dava 8 cm/quadro na cabeça) e blend de 0,08 s
            var info = PlayTimedAction(GetResourceNameOfClip(clip), hitState, 0.14f, "hit", null, 0.08f, 0.8f, 1.6f, maxSeconds);
            return info.Valid;
        }

        /// <summary>
        /// CombatIdle de monstro/NPC: guarda em loop (clip por nome) com blend, sem cortar golpe em andamento.
        /// Retorna false se o clip não existe ou se há ação temporizada ativa.
        /// </summary>
        public bool PlayCombatIdleClip(string clipName, float blendSeconds = 0.2f)
        {
            if (IsDead || IsTimedActionActive) return false;
            var clip = LoadClipByResourceName(clipName);
            if (clip == null) return false;
            CurrentState = HeroMotionState.SoldierIdle;
            SetActionOverrideTimer(0f);
            PlaySpecificClip(clip, 1.0f, instant: false, loop: true, blendSeconds: blendSeconds);
            return true;
        }

        public void TriggerAmbientIdleState(HeroMotionState state, float phaseOffsetSeconds = 0.2f)
        {
            if (IsDead) return;
            if (_loadedClips.Count == 0) LoadAllClipsFromResources();
            CurrentState = state;
            SetActionOverrideTimer(0f);
            if (_loadedClips.TryGetValue(state, out var clip) && clip != null)
            {
                PlaySpecificClip(clip, 1.0f, instant: true, loop: true, blendSeconds: 0f);
                if (phaseOffsetSeconds > 0.001f)
                    EvaluateGraphStepForBatch(phaseOffsetSeconds);
            }
            else
            {
                PlayClipForCurrentState(instant: true, previousState: state);
                if (phaseOffsetSeconds > 0.001f)
                    EvaluateGraphStepForBatch(phaseOffsetSeconds);
            }
        }

        /// <summary>
        /// Idle parado oficial no palco 3D do menu / vitrine (Masculino -> Idle_Parado_Masculino | Feminino -> Idle_Parado_Feminino),
        /// sem StanceYaw brigando com os ombros/quadril e com tempo real (UnscaledTime) para jamais travar no menu.
        /// </summary>
        public void PlayMenuShowcaseIdle(string clipResourceName = CharacterIdlePersonalityCatalog.IdleParadoMasculino, float initialPoseSeconds = 0.25f,
            float speed = 1f, float startNormalized = 0f)
        {
            if (IsDead) return;
            if (_loadedClips.Count == 0) LoadAllClipsFromResources();
            if (!_graphInitialized) InitializePlayableGraph();

            var clip = LoadClipByResourceName(clipResourceName)
                       ?? LoadClipByResourceName(CharacterIdlePersonalityCatalog.IdleParadoMasculino)
                       ?? LoadClipByResourceName("Pro_Melee_Axe_Pack_unarmed idle looking ver. 1")
                       ?? LoadClipByResourceName("Pro_Melee_Axe_Pack_unarmed idle")
                       ?? LoadClipByResourceName("IdleSOLDADOPARADO")
                       ?? LoadClipByResourceName("parado");
            if (clip == null) return;

            BypassStanceYawCorrection = true;
            if (_playbackFrozen) SetPlaybackFrozen(false);
            if (_animator != null)
                _animator.updateMode = _useUnscaledTime ? AnimatorUpdateMode.UnscaledTime : AnimatorUpdateMode.Normal;

            IsInCombatStance = false;
            IsCrouching = false;
            _isPlayingRunStop = false;
            SetActionOverrideTimer(0f);
            _timedActive = false;
            _postImpactBlendActive = false;
            _swingInertiaCurveActive = false;
            _loadedClips[HeroMotionState.IdleOrStop] = clip;
            _loadedClips[HeroMotionState.AfkDanceMale] = clip;
            _loadedClips[HeroMotionState.AfkDanceFemale] = clip;
            CurrentState = HeroMotionState.IdleOrStop;
            _activeDynamicClipName = GetResourceNameOfClip(clip);

            PlaySpecificClip(clip, Mathf.Clamp(speed, 0.2f, 2f), instant: true, loop: true, blendSeconds: 0f, startNormalizedTime: Mathf.Repeat(startNormalized, 1f));
            if (_graph.IsValid())
            {
                if (!_graph.IsPlaying()) _graph.Play();
                float step = Mathf.Max(0.02f, initialPoseSeconds);
                _graph.Evaluate(step);
            }
        }

        private string _preferredIdleClipOverride;
        private CharacterIdlePersonalityDriver _idleDriver;
        /// <summary>Camada do idle oficial (ou procedural legado) — null se o personagem não tem personalidade.</summary>
        public CharacterIdlePersonalityDriver IdlePersonalityDriver => _idleDriver;

        /// <summary>
        /// Fixa o clip de idle parado preferido por gênero nesta instância (ex.: Avatar feminino com classe inicial masculina
        /// mantém sempre <c>Idle_Parado_Feminino</c> ao parar de andar ou sair do combate).
        /// </summary>
        public void SetPreferredIdleClip(string clipResourceName, bool refreshNow = true)
        {
            _preferredIdleClipOverride = string.IsNullOrWhiteSpace(clipResourceName) ? null : clipResourceName.Trim();
            if (!string.IsNullOrEmpty(_preferredIdleClipOverride) && !IsInCombatStance)
            {
                OverrideStateClip(HeroMotionState.IdleOrStop, _preferredIdleClipOverride);
                OverrideStateClip(HeroMotionState.AfkDanceMale, _preferredIdleClipOverride);
                OverrideStateClip(HeroMotionState.AfkDanceFemale, _preferredIdleClipOverride);
                if (refreshNow && _graphInitialized && CurrentState == HeroMotionState.IdleOrStop && _actionOverrideTimer <= 0f && !IsDead)
                    PlayClipForCurrentState(instant: false, previousState: CurrentState);
            }
        }

        private string ResolveRelaxedIdleClipName()
        {
            if (UseCustomAvatarRelaxedIdle(out string customRelaxedIdle))
                return customRelaxedIdle;
            // Com arma equipada em campo: usa sempre o idle parado único da arma (cada tipo de arma tem o seu).
            if (HasEquippedWeapon)
            {
                string gunRelaxed = GunAnimationRules.RelaxedIdleClip(_gunFamily);
                if (!string.IsNullOrEmpty(gunRelaxed) && LoadClipByResourceName(gunRelaxed) != null)
                    return gunRelaxed;
                if (ActiveWeaponPreset != null && !string.IsNullOrEmpty(ActiveWeaponPreset.RelaxedIdleClip)
                    && LoadClipByResourceName(ActiveWeaponPreset.RelaxedIdleClip) != null)
                    return ActiveWeaponPreset.RelaxedIdleClip;
            }
            if (_arcanaPersonalityActive && _activeArcanaGenderSet != null)
            {
                string arcanaIdle = ResolveArcanaExplorationIdleClipName();
                if (!string.IsNullOrEmpty(arcanaIdle) && LoadClipByResourceName(arcanaIdle) != null)
                    return arcanaIdle;
            }
            if (!string.IsNullOrEmpty(_preferredIdleClipOverride) && LoadClipByResourceName(_preferredIdleClipOverride) != null)
                return _preferredIdleClipOverride;
            if (ActiveProfile != null && !string.IsNullOrEmpty(ActiveProfile.IdleClip))
            {
                if (LoadClipByResourceName(ActiveProfile.IdleClip) != null)
                    return ActiveProfile.IdleClip;
                if (!string.IsNullOrEmpty(ActiveProfile.IdleClipFallback))
                    return ActiveProfile.IdleClipFallback;
            }
            return CharacterIdlePersonalityCatalog.IdleParadoMasculino;
        }

        public static bool IsOfficialGenderIdleClipName(string clipResourceName) =>
            string.Equals(clipResourceName, CharacterIdlePersonalityCatalog.IdleParadoMasculino, StringComparison.OrdinalIgnoreCase)
            || string.Equals(clipResourceName, CharacterIdlePersonalityCatalog.IdleParadoFeminino, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// True para clips de idle autorados (<c>Idle_Authored_*</c>) cujos punhos/dedos foram coreografados
        /// diretamente no Blender/Mixamo e devem permanecer intactos quando o personagem está desarmado.
        /// </summary>
        public static bool IsAuthoredPureIdleClipName(string clipResourceName) =>
            !string.IsNullOrEmpty(clipResourceName)
            && clipResourceName.StartsWith("Idle_Authored_", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Regra pura que decide se mãos/pulsos desarmados devem ser preservados sem intervenção procedural de
        /// <see cref="HumanoidAnatomicalHandAndArmPose"/> durante <c>LateUpdate</c>.
        /// Mãos empunhando arma ou escudo continuam recebendo empunhadura normalmente em <c>ApplyLateUpdate</c>.
        /// </summary>
        public static bool ShouldPreserveUnarmedHandsForIdle(
            bool isDead,
            bool isInCombatStance,
            bool combatReadyIdleActive,
            bool isCastAnimationActive,
            float actionOverrideTimer,
            bool isTimedActionActive,
            HeroMotionState currentState,
            string activeClipName,
            bool hasActivePureClipIdleDriver,
            string driverClipName = null)
        {
            if (isDead || isInCombatStance || combatReadyIdleActive || isCastAnimationActive
                || actionOverrideTimer > 0f || isTimedActionActive || currentState != HeroMotionState.IdleOrStop)
                return false;

            if (IsOfficialGenderIdleClipName(activeClipName) || IsAuthoredPureIdleClipName(activeClipName))
                return true;

            if (hasActivePureClipIdleDriver
                && (string.IsNullOrEmpty(activeClipName)
                    || string.IsNullOrEmpty(driverClipName)
                    || string.Equals(activeClipName, driverClipName, StringComparison.OrdinalIgnoreCase)))
                return true;

            return false;
        }

        /// <summary>
        /// True quando o personagem está parado fora de combate executando um clip oficial de idle por gênero
        /// (<c>Idle_Parado_Masculino</c> ou <c>Idle_Parado_Feminino</c>) ou um idle autorado puro
        /// (<c>PureClipIdle</c> / <c>Idle_Authored_*</c>), preservando mãos e pulsos desarmados do clip.
        /// </summary>
        public bool IsPlayingOfficialGenderIdle()
        {
            string activeName = !string.IsNullOrEmpty(_activeDynamicClipName)
                ? _activeDynamicClipName
                : (_loadedClips.TryGetValue(HeroMotionState.IdleOrStop, out var idleClip) && idleClip != null
                    ? GetResourceNameOfClip(idleClip)
                    : null);

            bool hasActivePureDriver = _idleDriver != null
                && _idleDriver.enabled
                && _idleDriver.Personality != null
                && _idleDriver.Personality.PureClipIdle;
            string driverClipName = hasActivePureDriver ? _idleDriver.Personality.ClipName : null;

            return ShouldPreserveUnarmedHandsForIdle(
                IsDead,
                IsInCombatStance,
                CombatReadyIdleActive,
                IsCastAnimationActive,
                _actionOverrideTimer,
                IsTimedActionActive,
                CurrentState,
                activeName,
                hasActivePureDriver,
                driverClipName);
        }

        /// <summary>
        /// Toca o idle parado oficial do personagem (<see cref="CharacterIdlePersonalityCatalog"/>: Masculino ou Feminino).
        /// <paramref name="fullLayer"/> = true no palco 3D e na Nave-Mãe; em jogo use false.
        /// Retorna false (e cai no idle limpo compatível com o gênero) quando o id não está no catálogo.
        /// </summary>
        // ===== Herói com Avatar Customizado (corpos Avatar_M01..M07 / F01..F07): idle SEMPRE com braços retos e relaxados =====
        private int _customAvatarBodyCache = -1; // -1 desconhecido, 0 não, 1 masculino, 2 feminino

        /// <summary>
        /// True quando este Animator está num corpo de Avatar Customizado (malha AvatarBody_M01..M07 / AvatarBody_F01..F07).
        /// Esses corpos nunca usam a postura autorada da Classe Arcana (ex.: Idle_Authored_sucateiro, braço direito dobrado
        /// com a mão no quadril): o idle parado é sempre o idle relaxado do gênero.
        /// </summary>
        public bool IsCustomAvatarBody
        {
            get { bool female; return TryGetCustomAvatarBody(out female); }
        }

        private bool TryGetCustomAvatarBody(out bool female)
        {
            female = false;
            if (_customAvatarBodyCache < 0)
            {
                int found = 0;
                var smrs = GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < smrs.Length && found == 0; i++)
                {
                    var smr = smrs[i];
                    if (smr == null) continue;
                    found = CustomAvatarBodyKindFromName(smr.name);
                    if (found == 0 && smr.sharedMesh != null) found = CustomAvatarBodyKindFromName(smr.sharedMesh.name);
                }
                if (found != 0) _customAvatarBodyCache = found; // só memoriza quando achou (malha pode ainda não estar montada)
                else return false;
            }
            female = _customAvatarBodyCache == 2;
            return true;
        }

        private static int CustomAvatarBodyKindFromName(string n)
        {
            if (string.IsNullOrEmpty(n)) return 0;
            if (n.IndexOf("AvatarBody_F", StringComparison.OrdinalIgnoreCase) >= 0) return 2;
            if (n.IndexOf("AvatarBody_M", StringComparison.OrdinalIgnoreCase) >= 0) return 1;
            return 0;
        }

        /// <summary>Idle relaxado do gênero do corpo customizado (braços retos para baixo, respiração natural do clip).</summary>
        private string CustomAvatarRelaxedIdleClip(bool female) => female
            ? CharacterIdlePersonalityCatalog.IdleParadoFeminino
            : CharacterIdlePersonalityCatalog.UnarmedIdle;

        private string ResolveExistingCustomAvatarIdleClip(bool female)
        {
            string primary = CustomAvatarRelaxedIdleClip(female);
            if (LoadClipByResourceName(primary) != null) return primary;
            string alt = female ? CharacterIdlePersonalityCatalog.UnarmedIdle : CharacterIdlePersonalityCatalog.IdleParadoFeminino;
            if (LoadClipByResourceName(alt) != null) return alt;
            if (LoadClipByResourceName("parado") != null) return "parado";
            if (LoadClipByResourceName("IdleSOLDADOPARADO") != null) return "IdleSOLDADOPARADO";
            if (_loadedClips.TryGetValue(HeroMotionState.IdleOrStop, out var loaded) && loaded != null)
                return GetResourceNameOfClip(loaded);
            return primary;
        }

        /// <summary>Regra do herói customizado (pt958u/pt963u): parado = SEMPRE o idle relaxado do gênero (braços retos para baixo),
        /// com ou sem arma e também em guarda de combate — os idles de arma (espada+escudo agachado, ginga de capoeira...)
        /// deixavam o corpo curvado e "pisoteando". Ataques/skills seguem os clips da arma normalmente.</summary>
        private bool UseCustomAvatarRelaxedIdle(out string clipName)
        {
            clipName = null;
            if (!TryGetCustomAvatarBody(out bool female)) return false;
            clipName = ResolveExistingCustomAvatarIdleClip(female);
            return true;
        }

        public bool PlayPersonalityIdle(string characterId, float initialPoseSeconds = 0.25f, bool fullLayer = true)
        {
            if (IsDead) return false;
            if (UseCustomAvatarRelaxedIdle(out string customRelaxed))
            {
                if (_idleDriver != null) _idleDriver.enabled = false;
                _preferredIdleClipOverride = customRelaxed;
                PlayMenuShowcaseIdle(customRelaxed, initialPoseSeconds);
                BypassStanceYawCorrection = fullLayer;
                return true;
            }
            var p = CharacterIdlePersonalityCatalog.Get(characterId);
            if (p == null)
            {
                if (_idleDriver != null) _idleDriver.enabled = false;
                string genderIdle = CharacterIdlePersonalityCatalog.GetGenderIdleClipForId(characterId);
                _preferredIdleClipOverride = genderIdle;
                PlayMenuShowcaseIdle(genderIdle, initialPoseSeconds);
                BypassStanceYawCorrection = fullLayer;
                return false;
            }
            _preferredIdleClipOverride = p.ClipName;
            PlayMenuShowcaseIdle(p.ClipName, initialPoseSeconds, p.Speed, p.StartNormalized);
            BypassStanceYawCorrection = fullLayer;
            EnsureIdlePersonalityDriver(p, fullLayer);
            if (_idleDriver != null) _idleDriver.ApplyNow(0f);
            return true;
        }

        private void EnsureIdlePersonalityDriver(IdlePersonality p, bool fullLayer)
        {
            if (p == null) return;
            if (_idleDriver == null) _idleDriver = GetComponent<CharacterIdlePersonalityDriver>();
            if (_idleDriver == null) _idleDriver = gameObject.AddComponent<CharacterIdlePersonalityDriver>();
            _idleDriver.enabled = true;
            _idleDriver.UseUnscaledTime = _useUnscaledTime;
            _idleDriver.Configure(p, fullLayer);
        }

        public void ResetAlive() => ResetAlive(false);

        /// <summary>Volta a viver. <paramref name="instant"/>: sem blend (personagem teleportado/renascido — senão
        /// o corpo deitado "levanta" em 0,14 s na frente do jogador).</summary>
        public void ResetAlive(bool instant)
        {
            if (!IsDead) return;
            IsDead = false;
            SetActionOverrideTimer(0f);
            _timedActive = false;
            _timedElapsed = 0f;
            _timedImpactFired = false;
            _timedRecoveryFired = false;
            _postImpactBlendActive = false;
            _lastComboActionDurationSeconds = 0f;
            _timedTag = null;
            _isPlayingRunStop = false;
            _runStopRemainingSeconds = 0f;
            _runActiveSeconds = 0f;
            _swingInertiaCurveActive = false;
            _swingInertiaElapsed = 0f;
            _activeDynamicClipName = null;
            _pendingReturnToIdleAfterOverride = false;
            ForceHolsterWeaponsDuringOverride = false;
            if (_playbackFrozen) SetPlaybackFrozen(false);
            else _playbackFrozen = false;
            CurrentState = HeroMotionState.IdleOrStop;
            PlayClipForCurrentState(instant: instant, previousState: HeroMotionState.Dying);
        }

        /// <summary>
        /// Personaliza todos os movimentos do personagem (idle, postura de combate, caminhada, corrida,
        /// combo 3-hits, esquiva, bloqueio, conjuração, vitória e AFK) usando seu perfil exclusivo!
        /// </summary>
        public void ApplyProfile(string profileId, bool combatStance = false, string preferredIdleClipOverride = null)
        {
            ActiveProfile = CharacterActionProfileCatalog.GetProfile(profileId);
            IsInCombatStance = combatStance;
            _armBindResolved = false;
            _arcanaPersonalityActive = false;
            UpdateProtagonistAutoSyncEligibility(profileId);
            // Limpa override antigo ao trocar de perfil para jamais vazar gênero do personagem anterior,
            // ou aplica imediatamente o override explícito informado (ex.: gênero do Avatar Customizado).
            _preferredIdleClipOverride = string.IsNullOrWhiteSpace(preferredIdleClipOverride)
                ? null
                : preferredIdleClipOverride.Trim();
            if (ActiveProfile == null) return;

            UseFemaleAfkDance = false;
            string relaxedIdleName = ResolveRelaxedIdleClipName();
            OverrideStateClip(HeroMotionState.IdleOrStop, relaxedIdleName);
            OverrideStateClip(HeroMotionState.SoldierIdle, ActiveProfile.CombatIdleClip);
            OverrideStateClip(HeroMotionState.HeroWalk1, ActiveProfile.WalkClip);
            OverrideStateClip(HeroMotionState.RunForward, ActiveProfile.RunClip);
            OverrideStateClip(HeroMotionState.RunStopTransition, ActiveProfile.RunStopClip);
            OverrideStateClip(HeroMotionState.StrafeSide, ActiveProfile.StrafeClip);
            OverrideStateClip(HeroMotionState.StrikeObject, ActiveProfile.Attack1Clip);
            OverrideStateClip(HeroMotionState.MeleeDownwardAttack, ActiveProfile.Attack2Clip);
            OverrideStateClip(HeroMotionState.CriticalStepBackAttack, ActiveProfile.Attack3Clip);
            OverrideStateClip(HeroMotionState.ArcherSpecialDodge, ActiveProfile.DodgeClip);
            OverrideStateClip(HeroMotionState.BlockReactLarge, ActiveProfile.BlockClip);
            OverrideStateClip(HeroMotionState.MagicCast1, ActiveProfile.CastDefaultClip);
            OverrideStateClip(HeroMotionState.VictoryCelebration, ActiveProfile.VictoryClip);
            // Personagens parados permanecem exclusivamente no Idle oficial por gênero (dança removida!)
            OverrideStateClip(HeroMotionState.AfkDanceMale, relaxedIdleName);
            OverrideStateClip(HeroMotionState.AfkDanceFemale, relaxedIdleName);
            OverrideStateClip(HeroMotionState.ReceiveDamage, ActiveProfile.HitClip);
            OverrideStateClip(HeroMotionState.Dying, ActiveProfile.DeathClip);
            EnsureFastGaitClip();

            // Em jogo: ativa o driver (em modo PureClipIdle reproduz o clip distinto do personagem 100% puro sem distorção).
            if (Application.isPlaying && !combatStance)
            {
                var personality = CharacterIdlePersonalityCatalog.Get(profileId);
                if (personality == null && !string.IsNullOrEmpty(_preferredIdleClipOverride))
                {
                    bool wantsFemale = CharacterIdlePersonalityCatalog.IsFemaleCharacterId(profileId)
                        || string.Equals(_preferredIdleClipOverride, CharacterIdlePersonalityCatalog.IdleParadoFeminino, StringComparison.OrdinalIgnoreCase);
                    personality = CharacterIdlePersonalityCatalog.Get(wantsFemale ? "avatar_f01" : "avatar_m01");
                }
                if (personality != null && (_idleDriver == null || !_idleDriver.FullLayer)) EnsureIdlePersonalityDriver(personality, false);
            }

            if (_graphInitialized && !IsDead)
                PlayClipForCurrentState(instant: true);
        }

        private void OverrideStateClip(HeroMotionState state, string clipName)
        {
            if (string.IsNullOrEmpty(clipName)) return;
            var clip = LoadClipByResourceName(clipName);
            if (clip != null)
                _loadedClips[state] = clip;
        }

        /// <summary>
        /// Executa a coreografia 100% única de uma magia/habilidade:
        /// toca o movimento exclusivo daquela magia na velocidade certa e dispara seu Art Effect 3D próprio!
        /// </summary>
        public void PlaySkillChoreography(string skillId, Vector3 targetWorldPos, float fallbackDuration = 1.25f)
        {
            CancelAttackFootwork();
            var spec = CharacterActionProfileCatalog.GetSkillChoreography(skillId);
            if (spec == null)
            {
                TriggerActionById(skillId, fallbackDuration);
                return;
            }

            // Para golpe básico, alterna os 3 hits do combo personalizado da Classe Arcana / herói!
            string clipName = spec.AnimationClip;
            float animSpeed = spec.AnimSpeed;
            if (string.Equals(skillId, "skill_basic_strike", StringComparison.OrdinalIgnoreCase))
            {
                _comboStepIndex = (_comboStepIndex + 1) % PlanetDiscover.Core.Combat.AttackTimingRules.BasicAttackChainLength;
                int arcanaStepIdx = _comboStepIndex < 3 ? _comboStepIndex : 2;
                string arcanaCombo = ResolveArcanaComboClipForStep(arcanaStepIdx, out var stepSpec);
                if (!string.IsNullOrEmpty(arcanaCombo) && stepSpec != null)
                {
                    clipName = arcanaCombo;
                    animSpeed = stepSpec.PlaybackSpeed;
                }
                else if (ActiveProfile != null)
                {
                    clipName = _comboStepIndex == 0 ? ActiveProfile.Attack1Clip
                        : (_comboStepIndex == 1 ? ActiveProfile.Attack2Clip : ActiveProfile.Attack3Clip);
                }
            }
            else if (_arcanaPersonalityActive || ArcanaClassAnimationProfileCatalog.IsForbiddenCombatOrSpellClip(clipName))
            {
                string spellClip = ResolveArcanaSpellClipForSkill(skillId, out var spellSpec);
                if (!string.IsNullOrEmpty(spellClip) && spellSpec != null)
                {
                    clipName = spellClip;
                    animSpeed = spellSpec.PlaybackSpeed;
                }
            }

            var clip = LoadClipByResourceName(clipName);
            float dur = clip != null
                ? Mathf.Clamp(clip.length / Mathf.Max(0.4f, animSpeed), 0.55f, 2.2f)
                : fallbackDuration;

            IdleElapsedSeconds = 0f;

            if (clip != null)
            {
                if (_timedActive) { _timedActive = false; _postImpactBlendActive = false; RaiseActionEvent(ActionEventKind.End, _timedTag); }
                CurrentState = HeroMotionState.MagicCast1;
                SetActionOverrideTimer(dur, SkillOverrideMoveCancelFraction);
                _activeDynamicClipName = clipName;
                PlaySpecificClip(clip, animSpeed, instant: false, loop: false, blendSeconds: 0.10f);
                BeginRealisticSwingInertiaCurve(animSpeed, dur);
            }
            else
            {
                _activeDynamicClipName = null;
                HeroMotionState fallbackState = ResolveActionMotionState(skillId);
                TriggerActionAnimation(fallbackState, dur);
                if (IsSkillOverrideCancelableState(fallbackState))
                    SetActionOverrideTimer(Mathf.Max(0.25f, dur), SkillOverrideMoveCancelFraction);
            }

            // Gira suavemente para olhar o alvo da magia
            Vector3 look = targetWorldPos - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);

            // Eco de movimento da arma tingido sutilmente pelo elemento da habilidade (ou aço branco em golpe físico!)
            var popupKind = FloatingDamageNumberSystem.ResolveKindFromSkillAndElement(skillId, Core.Combat.ElementType.Physical);
            Color trailTint = popupKind == DamagePopupKind.Physical
                ? WeaponSwingTrailController.ResolveSwingTint(DamagePopupKind.Physical)
                : Color.Lerp(WeaponSwingTrailController.ResolveSwingTint(popupKind), spec.PrimaryColor, 0.35f);
            trailTint.a = 0.84f;
            TriggerSwingEchoTrail(Mathf.Clamp(dur * 0.68f, 0.26f, 0.72f), trailTint, intensity: 1.12f, trailPersistence: 0.24f);

            // Dispara o Art Effect 3D exclusivo dessa magia no momento exato do impacto!
            bool aura = VfxMeshBasis.IsCasterAnchoredPattern(spec.VfxPattern);
            Vector3 vfxDest = aura ? transform.position : targetWorldPos;
            AetherMagicArtEffect3DController.PlaySkillEffect(spec, transform.position, vfxDest, this, aura ? transform : null);
        }

        // ===================== Ações com tempo (golpes / habilidades) =====================
        // Antecipação → impacto → recuperação vêm da medição do clip (ClipMotionTable). O playback é escolhido para
        // o impacto cair no tempo pedido (ex.: 0,22 s no golpe básico) e a ação termina pouco depois do início da
        // recuperação (janela de cancelamento). Os eventos são por TEMPO (não dependem de AnimationEvent no FBX).

        public enum ActionEventKind { WindupStart, Impact, RecoveryStart, End }

        /// <summary>Gancho para VFX/som/câmera: (tipo do evento, etiqueta da ação, ex. id da skill).</summary>
        public event Action<ActionEventKind, string> ActionEvent;

        public struct TimedActionInfo
        {
            public string ClipName;
            public float Playback;
            public float ImpactSeconds;     // do início da ação até o impacto
            public float RecoverySeconds;   // do início até a janela de cancelamento
            public float DurationSeconds;   // fim da ação (volta para locomoção)
            public float StartNormalized;   // onde o clip começa (pula a entrada parada do FBX)
            /// <summary>&gt;0: no impacto o clip troca para esta velocidade (recuperação esticada até o fim do ciclo).</summary>
            public float PostImpactPlayback;
            public bool Valid;
        }

        public const float RecoveryTailSeconds = 0.16f;
        /// <summary>Blend de entrada do golpe: cabe na antecipação (impacto ≥ 0,20 s) e evita pop do tronco
        /// vindo da corrida ou do golpe anterior (0,06 s dava 11 cm/quadro na cabeça).</summary>
        public static float StrikeBlendSeconds = 0.12f;
        public const float AnticipationLeadClipSeconds = 0.10f;

        private bool _timedActive;
        private float _timedElapsed;
        private TimedActionInfo _timed;
        private string _timedTag;
        private bool _timedImpactFired, _timedRecoveryFired;
        private const float PostImpactPlaybackBlendSeconds = 0.08f;
        private bool _postImpactBlendActive;
        private float _postImpactBlendElapsed;
        private float _postImpactBlendFromSpeed = 1f;
        private float _postImpactBlendToSpeed = 1f;

        public bool IsTimedActionActive => _timedActive;
        /// <summary>Antes do início da recuperação: o golpe está comprometido (não anda, não troca de golpe).</summary>
        public bool IsActionCommitted => _timedActive && _timedElapsed < _timed.RecoverySeconds;
        /// <summary>Recuperação: pode cancelar andando ou encadear o próximo golpe.</summary>
        public bool IsInCancelWindow => _timedActive && _timedElapsed >= _timed.RecoverySeconds;
        public float TimedActionElapsed => _timedElapsed;
        public TimedActionInfo CurrentTimedAction => _timed;
        public string CurrentTimedActionTag => _timedTag;

        private static ClipMotionData ResolveMotionDataForTimedAction(string clipName, float len)
        {
            if (ClipMotionTable.TryGet(clipName, out var d) && d.ImpactT > 0.01f)
                return d;
            if (WeaponComboClipMotionExtras.TryGet(clipName, out var extra) && extra.ImpactT > 0.01f)
                return extra;
            if (ArcanaClassAnimationProfileCatalog.TryGetAuthoredClipThreePhaseTiming(clipName, out var authored))
            {
                return new ClipMotionData(len, 0f, -1f, authored.AnticipationEnd01, authored.ImpactOrPeak01, authored.RecoveryStart01, "RightHand");
            }
            return new ClipMotionData(len, 0f, -1f, 0.25f, 0.40f, 0.60f, "");
        }

        /// <summary>Calcula o tempo de um clip para que o impacto caia em <paramref name="desiredImpactSeconds"/>.</summary>
        public static TimedActionInfo ComputeTimedAction(string clipName, AnimationClip clip, float desiredImpactSeconds,
            float minPlayback = 0.8f, float maxPlayback = 2.2f, float maxTotalSeconds = 1.4f)
        {
            var info = new TimedActionInfo { ClipName = clipName, Playback = 1f, Valid = clip != null };
            if (clip == null) return info;
            float len = clip.length;
            var d = ResolveMotionDataForTimedAction(clipName, len);
            float start = StartNormalizedFor(d, len);
            float toImpactClip = Mathf.Max(0.02f, (d.ImpactT - start) * len);
            float pb = Mathf.Clamp(toImpactClip / Mathf.Max(0.05f, desiredImpactSeconds), minPlayback, maxPlayback);
            float impact = toImpactClip / pb;
            float recovery = Mathf.Max(impact + 0.05f, (Mathf.Max(d.RecoveryStartT, d.ImpactT) - start) * len / pb);
            float endClip = (1f - start) * len / pb;
            float duration = Mathf.Min(maxTotalSeconds, Mathf.Min(endClip, recovery + RecoveryTailSeconds));
            recovery = Mathf.Min(recovery, duration);
            info.Playback = pb;
            info.StartNormalized = start;
            info.ImpactSeconds = impact;
            info.RecoverySeconds = recovery;
            info.DurationSeconds = Mathf.Max(duration, impact + 0.05f);
            return info;
        }

        private static float StartNormalizedFor(in ClipMotionData d, float len)
        {
            // Pula a "entrada parada" do FBX: começa ~0,1 s de clip antes da aceleração (mantém a antecipação)
            if (len <= 0.05f) return 0f;
            float lead = AnticipationLeadClipSeconds / len;
            return Mathf.Clamp(d.WindupEndT - lead, 0f, Mathf.Max(0f, d.ImpactT - 0.02f));
        }

        private string RemapActionClipForArcanaIfApplicable(string clipName, HeroMotionState state, string tag)
        {
            if (!_isMonsterHumanoidLocomotion)
            {
                bool isBasicTag = !string.IsNullOrEmpty(tag)
                    && tag.StartsWith("basic_", StringComparison.OrdinalIgnoreCase);

                // Bloco 1: só remapeia MagicCast1 para SKILL da Classe Arcana — nunca sobrescreve ataques básicos ranged (Bow/Rifle/Pistol/Orb).
                if (!isBasicTag
                    && state == HeroMotionState.MagicCast1
                    && (_arcanaPersonalityActive || ArcanaClassAnimationProfileCatalog.IsForbiddenCombatOrSpellClip(clipName)))
                {
                    string spellClip = ResolveArcanaSpellClipForSkill(tag, out _);
                    if (!string.IsNullOrEmpty(spellClip))
                        return spellClip;
                }

                // Bloco 2: ataque básico só usa o combo da Classe Arcana quando DESARMADO (!PreferWeaponCombo).
                // Com arma equipada, respeita integralmente WeaponMotionStyleCatalog / GunAnimationRules.
                if (_arcanaPersonalityActive && isBasicTag && !PreferWeaponCombo && _gunFamily == GunFamily.None)
                {
                    int stepIdx = 0;
                    if (tag.Length > 6 && int.TryParse(tag.Substring(6), out int parsed) && parsed >= 1)
                        stepIdx = (parsed - 1) % 3;
                    string comboClip = ResolveArcanaComboClipForStep(stepIdx, out _);
                    if (!string.IsNullOrEmpty(comboClip))
                        return comboClip;
                }
            }
            return clipName;
        }

        /// <summary>
        /// Toca um golpe/habilidade com tempo medido. Retorna os tempos para o combate aplicar o dano no impacto.
        /// </summary>
        public TimedActionInfo PlayTimedAction(string clipName, HeroMotionState state, float desiredImpactSeconds, string tag,
            Vector3? faceTarget = null, float blendSeconds = 0.07f, float minPlayback = 0.8f, float maxPlayback = 2.2f, float maxTotalSeconds = 1.4f)
        {
            if (IsDead) return default;
            clipName = RemapActionClipForArcanaIfApplicable(clipName, state, tag);
            var clip = LoadClipByResourceName(clipName);
            if (clip == null && _loadedClips.TryGetValue(state, out var stClip) && stClip != null)
            {
                clip = stClip;
                clipName = GetResourceNameOfClip(stClip);
            }
            var info = ComputeTimedAction(clipName, clip, desiredImpactSeconds, minPlayback, maxPlayback, maxTotalSeconds);
            if (!info.Valid) return info;
            return BeginTimedAction(clip, clipName, state, info, tag, faceTarget, blendSeconds);
        }

        /// <summary>Encaixa um clip medido no ciclo do golpe básico (AttackTimingRules): impacto no quadro do clip,
        /// a ação preenche o ciclo inteiro e a recuperação é cancelável logo após o impacto.</summary>
        public static TimedActionInfo ComputeCycleAction(string clipName, AnimationClip clip, float desiredImpactSeconds, float cycleSeconds)
        {
            var info = new TimedActionInfo { ClipName = clipName, Playback = 1f, Valid = clip != null };
            if (clip == null) return info;
            float len = clip.length;
            var d = ResolveMotionDataForTimedAction(clipName, len);
            float start = StartNormalizedFor(d, len);
            var t = PlanetDiscover.Core.Combat.AttackTimingRules.FitClip(len, start, d.ImpactT, d.RecoveryStartT, cycleSeconds, desiredImpactSeconds);
            if (!t.Valid) { info.Valid = false; return info; }
            info.Playback = t.Playback;
            info.StartNormalized = start;
            info.ImpactSeconds = t.ImpactSeconds;
            info.RecoverySeconds = t.CancelSeconds;
            info.DurationSeconds = t.DurationSeconds;
            info.PostImpactPlayback = t.PostImpactPlayback;
            return info;
        }

        /// <summary>Golpe básico com ciclo cheio (sem ficar parado entre golpes). Ver <see cref="ComputeCycleAction"/>.</summary>
        public TimedActionInfo PlayCycleAction(string clipName, HeroMotionState state, float desiredImpactSeconds, float cycleSeconds, string tag,
            Vector3? faceTarget = null, float blendSeconds = 0.07f)
        {
            if (IsDead) return default;
            clipName = RemapActionClipForArcanaIfApplicable(clipName, state, tag);
            var clip = LoadClipByResourceName(clipName);
            if (clip == null && _loadedClips.TryGetValue(state, out var stClip) && stClip != null)
            {
                clip = stClip;
                clipName = GetResourceNameOfClip(stClip);
            }
            var info = ComputeCycleAction(clipName, clip, desiredImpactSeconds, cycleSeconds);
            if (!info.Valid) return info;
            return BeginTimedAction(clip, clipName, state, info, tag, faceTarget, blendSeconds);
        }

        private TimedActionInfo BeginTimedAction(AnimationClip clip, string clipName, HeroMotionState state, TimedActionInfo info, string tag,
            Vector3? faceTarget, float blendSeconds)
        {

            if (_timedActive) RaiseActionEvent(ActionEventKind.End, _timedTag); // toda ação interrompida fecha com End (VFX/som não ficam pendurados)
            float start = info.StartNormalized;

            CurrentState = state;
            IdleElapsedSeconds = 0f;
            _isPlayingRunStop = false;
            _swingInertiaCurveActive = false; // a curva antiga mudaria a velocidade e quebraria o tempo do impacto
            SetActionOverrideTimer(info.DurationSeconds);
            _activeDynamicClipName = clipName;
            _timed = info;
            _timedTag = tag;
            _timedElapsed = 0f;
            _timedActive = true;
            _timedImpactFired = false;
            _timedRecoveryFired = false;
            _postImpactBlendActive = false;
            _postImpactBlendElapsed = 0f;
            _postImpactBlendFromSpeed = info.Playback;
            _postImpactBlendToSpeed = info.Playback;
            if (!string.IsNullOrEmpty(tag) && tag.StartsWith("basic_", StringComparison.OrdinalIgnoreCase))
                _lastComboActionDurationSeconds = info.DurationSeconds;

            if (faceTarget.HasValue)
            {
                Vector3 look = faceTarget.Value - transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
            }

            PlaySpecificClip(clip, info.Playback, instant: false, loop: false, blendSeconds: blendSeconds, startNormalizedTime: start);
            CurrentPlaybackSpeed = info.Playback;
            RaiseActionEvent(ActionEventKind.WindupStart, tag);
            return info;
        }

        /// <summary>Cancela a ação (ex.: o jogador andou na janela de recuperação) e volta para a locomoção.</summary>
        public void CancelTimedAction(bool blendToIdle = true)
        {
            CancelAttackFootwork();
            if (!_timedActive) return;
            _timedActive = false;
            _timedElapsed = 0f;
            _postImpactBlendActive = false;
            SetActionOverrideTimer(0f);
            _pendingReturnToIdleAfterOverride = false;
            RaiseActionEvent(ActionEventKind.End, _timedTag);
            if (blendToIdle && !IsDead)
            {
                var prev = CurrentState;
                CurrentState = HeroMotionState.IdleOrStop;
                PlayClipForCurrentState(instant: false, previousState: prev);
            }
        }

        // ===================== Micro-Deslocamento Posicional Seguro (Footwork) =====================
        private bool _footworkActive;
        private float _footworkElapsed;
        private float _footworkDuration;
        private float _footworkStartSec;
        private float _footworkEndSec;
        private Vector3 _footworkAppliedOffset;
        private Vector3 _footworkTargetTotal;

        public bool IsAttackFootworkActive => _footworkActive;

        /// <summary>
        /// Inicia um micro-passo seguro (0,25–0,75 m, fora do frame de impacto) sem ativar <c>applyRootMotion</c>.
        /// Valida destino → lado oposto → 0,5x → in-place; cancela imediatamente em WASD/Esquiva/Skill/CancelTimedAction.
        /// </summary>
        public bool BeginAttackFootwork(
            in PlanetDiscover.Core.Combat.AttackFootworkSpec spec,
            Vector3? targetWorldPos,
            float cycleDurationSeconds,
            float minStopDist,
            float maxOrbitDist,
            Func<float, float, float, float, bool> canMoveXZ)
        {
            CancelAttackFootwork();
            if (IsDead || spec.IsZero || cycleDurationSeconds <= 0.05f) return false;

            Vector3 cur = transform.position;
            Vector3 fwd = targetWorldPos.HasValue ? (targetWorldPos.Value - cur) : transform.forward;
            fwd.y = 0f;
            float dist = fwd.magnitude;
            if (dist < 0.001f) { fwd = transform.forward; fwd.y = 0f; dist = 0f; }

            if (!PlanetDiscover.Core.Combat.AttackFootworkRules.TryResolveSafeDeltaXZ(
                    cur.x, cur.z, fwd.x, fwd.z, spec, dist, minStopDist, maxOrbitDist, canMoveXZ,
                    out float dx, out float dz))
            {
                return false;
            }

            _footworkTargetTotal = new Vector3(dx, 0f, dz);
            _footworkAppliedOffset = Vector3.zero;
            _footworkDuration = cycleDurationSeconds;
            _footworkStartSec = Mathf.Clamp01(spec.MoveStart01) * cycleDurationSeconds;
            _footworkEndSec = Mathf.Max(_footworkStartSec + 0.05f, Mathf.Clamp01(spec.MoveEnd01) * cycleDurationSeconds);
            _footworkElapsed = 0f;
            _footworkActive = true;
            return true;
        }

        public void CancelAttackFootwork()
        {
            _footworkActive = false;
            _footworkElapsed = 0f;
            _footworkAppliedOffset = Vector3.zero;
            _footworkTargetTotal = Vector3.zero;
        }

        public void TickAttackFootwork(float dt)
        {
            if (!_footworkActive || float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f) return;
            if (IsDead || _playbackFrozen) { CancelAttackFootwork(); return; }
            if (Application.isPlaying && DesktopInputRouter.GetMoveVector().sqrMagnitude > 0.01f)
            {
                CancelAttackFootwork();
                return;
            }

            _footworkElapsed += dt;
            if (_footworkElapsed < _footworkStartSec) return;

            float span = Mathf.Max(0.05f, _footworkEndSec - _footworkStartSec);
            float t = Mathf.Clamp01((_footworkElapsed - _footworkStartSec) / span);
            float eased = t * t * (3f - 2f * t); // SmoothStep: saída e chegada macias
            Vector3 desired = _footworkTargetTotal * eased;
            Vector3 stepDelta = desired - _footworkAppliedOffset;
            if (stepDelta.sqrMagnitude > 1e-8f)
            {
                transform.position += stepDelta;
                _footworkAppliedOffset = desired;
            }
            if (_footworkElapsed >= _footworkEndSec || _footworkElapsed >= _footworkDuration)
                CancelAttackFootwork();
        }

        /// <summary>Avança os eventos da ação. Chamado no Update (e pelos testes/lote com dt fixo).</summary>
        public void TickTimedAction(float dt)
        {
            if (!_timedActive || float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f) return;
            _timedElapsed += dt;
            if (!_timedImpactFired && _timedElapsed >= _timed.ImpactSeconds)
            {
                _timedImpactFired = true;
                // Fase 2 do golpe de ciclo cheio: interpola suavemente até a velocidade de recuperação (~0.08s) sem tranco de 1 frame.
                if (_timed.PostImpactPlayback > 0.01f && !float.IsNaN(_timed.PostImpactPlayback) && !float.IsInfinity(_timed.PostImpactPlayback) && ActivePlayable.IsValid())
                {
                    float postPb = Mathf.Clamp(_timed.PostImpactPlayback, 0.25f, 2.5f);
                    float rawFrom = CurrentPlaybackSpeed > 0.01f && !float.IsNaN(CurrentPlaybackSpeed) && !float.IsInfinity(CurrentPlaybackSpeed)
                        ? CurrentPlaybackSpeed
                        : _timed.Playback;
                    float fromPb = Mathf.Clamp(rawFrom, 0.25f, 2.5f);
                    if (Mathf.Abs(postPb - fromPb) <= 0.01f)
                    {
                        _postImpactBlendActive = false;
                        ActivePlayable.SetSpeed(postPb);
                        CurrentPlaybackSpeed = postPb;
                    }
                    else
                    {
                        _postImpactBlendActive = true;
                        _postImpactBlendElapsed = 0f;
                        _postImpactBlendFromSpeed = fromPb;
                        _postImpactBlendToSpeed = postPb;
                    }
                }
                RaiseActionEvent(ActionEventKind.Impact, _timedTag);
            }
            if (_timedActive && _postImpactBlendActive && ActivePlayable.IsValid())
            {
                _postImpactBlendElapsed += dt;
                float u = Mathf.Clamp01(_postImpactBlendElapsed / PostImpactPlaybackBlendSeconds);
                float smoothU = u * u * (3f - 2f * u);
                float blendedSpeed = Mathf.Lerp(_postImpactBlendFromSpeed, _postImpactBlendToSpeed, smoothU);
                ActivePlayable.SetSpeed(blendedSpeed);
                CurrentPlaybackSpeed = blendedSpeed;
                if (u >= 1f)
                    _postImpactBlendActive = false;
            }
            if (!_timedRecoveryFired && _timedElapsed >= _timed.RecoverySeconds)
            {
                _timedRecoveryFired = true;
                RaiseActionEvent(ActionEventKind.RecoveryStart, _timedTag);
            }
            if (_timedElapsed >= _timed.DurationSeconds)
            {
                _timedActive = false;
                _timedElapsed = 0f;
                _postImpactBlendActive = false;
                RaiseActionEvent(ActionEventKind.End, _timedTag);
                if (!IsDead && _actionOverrideTimer <= 0.0001f && CurrentState != HeroMotionState.Dying &&
                    !IsLoopingLocomotionState(CurrentState) && !IsCyclicGaitState(CurrentState))
                {
                    // Fora de UpdateLocomotion (ex.: inimigo parado), volta sozinho para o idle
                    var prev = CurrentState;
                    CurrentState = HeroMotionState.IdleOrStop;
                    PlayClipForCurrentState(instant: false, previousState: prev);
                }
            }
        }

        private void RaiseActionEvent(ActionEventKind kind, string tag)
        {
            try { ActionEvent?.Invoke(kind, tag); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        private void OnDestroy()
        {
            DisposeGraphForBatch();
        }

        public void DisposeGraphForBatch()
        {
            if (_graph.IsValid())
                _graph.Destroy();
            _graphInitialized = false;
            _playbackFrozen = false;
        }

        private int _lastArenaLocomotionFrame = -10;
        private int _lastLocomotionFrame = -10;
        private int _lastOverrideTickFrame = -10;
        private bool _pendingReturnToIdleAfterOverride;
        public float ActionOverrideRemaining => _actionOverrideTimer;

        private void SetActionOverrideTimer(float durationSeconds, float cancelableAfterFraction = -1f)
        {
            if (float.IsNaN(durationSeconds) || float.IsInfinity(durationSeconds) || durationSeconds <= 0f)
            {
                _actionOverrideTimer = 0f;
                _actionOverrideTotalDuration = 0f;
                _overrideCancelableAfterFraction = -1f;
                return;
            }
            _actionOverrideTimer = durationSeconds;
            _actionOverrideTotalDuration = durationSeconds;
            _overrideCancelableAfterFraction = cancelableAfterFraction >= 0f ? Mathf.Clamp01(cancelableAfterFraction) : -1f;
        }

        private bool CanMoveCancelActionOverride()
        {
            if (_actionOverrideTimer <= 0f) return false;
            if (_timedActive) return IsInCancelWindow;
            if (_overrideCancelableAfterFraction < 0f || _actionOverrideTotalDuration <= 0.001f)
                return false;
            float elapsed = _actionOverrideTotalDuration - _actionOverrideTimer;
            return elapsed >= _actionOverrideTotalDuration * _overrideCancelableAfterFraction;
        }

        private void CancelNonTimedActionOverride(bool blendToIdle = false)
        {
            CancelAttackFootwork();
            SetActionOverrideTimer(0f);
            _pendingReturnToIdleAfterOverride = false;
            _swingInertiaCurveActive = false;
            _activeDynamicClipName = null;
            _castAnimActive = false;
            _castAnimChannelLooping = false;
            if (blendToIdle && !IsDead)
            {
                var prev = CurrentState;
                CurrentState = HeroMotionState.IdleOrStop;
                PlayClipForCurrentState(instant: false, previousState: prev);
            }
        }

        private static bool IsSkillOverrideCancelableState(HeroMotionState state)
        {
            return state != HeroMotionState.Dying
                && state != HeroMotionState.ArcherSpecialDodge
                && state != HeroMotionState.ReceiveDamage
                && state != HeroMotionState.ReactionHit
                && state != HeroMotionState.HitReactLeft
                && state != HeroMotionState.HitReactRight
                && state != HeroMotionState.HitReactGut
                && state != HeroMotionState.BlockReactLarge
                && state != HeroMotionState.Jump
                && state != HeroMotionState.RunningJump
                && state != HeroMotionState.EquipWeapon
                && state != HeroMotionState.SheathWeapon;
        }

        private float ResolveDynamicComboIntervalSeconds(float currentSwingDuration = 0f)
        {
            float candidate = currentSwingDuration > 0f ? currentSwingDuration
                : (_timedActive ? _timed.DurationSeconds : _lastComboActionDurationSeconds);
            if (float.IsNaN(candidate) || float.IsInfinity(candidate) || candidate <= 0f)
                candidate = ComboWindowSeconds;
            return Mathf.Clamp(Mathf.Max(ComboWindowSeconds, candidate), ComboWindowSeconds, 3.2f);
        }

        /// <summary>
        /// Decrementa <c>_actionOverrideTimer</c> no máximo UMA vez por frame em PlayMode
        /// (eliminando duplo/triplo decremento entre Update, UpdateLocomotion e SetDirectionalLocomotion).
        /// Em EditMode/lote (!Application.isPlaying), decrementa deterministicamente uma vez por chamada.
        /// </summary>
        private bool TickActionOverrideIfNotTickedThisFrame(float dt)
        {
            if (IsDead || _playbackFrozen || _actionOverrideTimer <= 0f || float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f)
                return false;
            int frame = Time.frameCount;
            if (Application.isPlaying && _lastOverrideTickFrame == frame)
                return false;
            _lastOverrideTickFrame = frame;
            _actionOverrideTimer = Mathf.Max(0f, _actionOverrideTimer - dt);
            return true;
        }

        private void Update()
        {
            float dt = _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt < 0f) dt = 0f;
            UpdateCrossfadeAndLoop(dt);
            if (!IsDead && !_playbackFrozen)
            {
                TickTimedAction(dt);
                TickAttackFootwork(dt);
            }
            UpdateGunUpperBodyAimLayer(dt);
            TickArcanaClassSessionAutoSync(dt);

            if (!_playbackFrozen && _comboWindowTimer > 0f)
                _comboWindowTimer = Mathf.Max(0f, _comboWindowTimer - dt);

            bool drivenByLocomotion = _lastArenaLocomotionFrame >= Time.frameCount - 1 || _lastLocomotionFrame >= Time.frameCount - 1;

            // Watchdog anti-travamento: impede qualquer herói, aliado ou monstro humanoide de ficar preso em IsActionCommitted.
            if (!IsDead && _timedActive)
            {
                float watchdogLimit = Mathf.Max(_timed.DurationSeconds + 0.5f, 3.5f);
                if (float.IsNaN(_timedElapsed) || float.IsInfinity(_timedElapsed) || float.IsNaN(watchdogLimit) || _timedElapsed > watchdogLimit)
                    CancelTimedAction(blendToIdle: !drivenByLocomotion);
            }

            // Clamping defensivo: morte usa 999f intencionalmente; vivos nunca ficam com override acima de 8s ou NaN.
            if (!IsDead)
            {
                if (float.IsNaN(_actionOverrideTimer) || float.IsInfinity(_actionOverrideTimer))
                    SetActionOverrideTimer(0f);
                else if (_actionOverrideTimer > 8.0f)
                {
                    _actionOverrideTimer = 8.0f;
                    _actionOverrideTotalDuration = Mathf.Min(_actionOverrideTotalDuration, 8.0f);
                }
            }

            // Decremento ÚNICO de _actionOverrideTimer por frame (inclusive fora de IsInCombatStance).
            bool tickedOverride = TickActionOverrideIfNotTickedThisFrame(dt);
            if (tickedOverride && _actionOverrideTimer <= 0f)
            {
                SetActionOverrideTimer(0f);
                if (drivenByLocomotion)
                {
                    _pendingReturnToIdleAfterOverride = true;
                }
                else if (CurrentState != HeroMotionState.Dying && CurrentState != HeroMotionState.IdleOrStop)
                {
                    _pendingReturnToIdleAfterOverride = false;
                    _isPlayingRunStop = false;
                    _runStopRemainingSeconds = 0f;
                    var prev = CurrentState;
                    CurrentState = HeroMotionState.IdleOrStop;
                    PlayClipForCurrentState(instant: false, previousState: prev);
                }
            }
            else if (_pendingReturnToIdleAfterOverride && !IsDead && !_playbackFrozen && _actionOverrideTimer <= 0f && !drivenByLocomotion)
            {
                _pendingReturnToIdleAfterOverride = false;
                if (!_timedActive && CurrentState != HeroMotionState.Dying && CurrentState != HeroMotionState.IdleOrStop
                    && !IsLoopingLocomotionState(CurrentState))
                {
                    _isPlayingRunStop = false;
                    _runStopRemainingSeconds = 0f;
                    var prev = CurrentState;
                    CurrentState = HeroMotionState.IdleOrStop;
                    PlayClipForCurrentState(instant: false, previousState: prev);
                }
            }
        }

        private void LateUpdate()
        {
            // Mantém a pose limpa do Animator Humanoid Mixamo, girando o corpo inteiro no Hips quando necessário (StanceYaw.cs),
            // aplicando a camada AAA de ergonomia de punho/antebraço + dedos e o clamp fisiológico cervical.
            if (!IsMountedPoseActive)
                ApplyStanceBodyYawCorrection();

            if (_cachedWeaponController == null)
            {
                _cachedWeaponController = GetComponent<CharacterWeaponAttachmentController>()
                    ?? GetComponentInChildren<CharacterWeaponAttachmentController>()
                    ?? GetComponentInParent<CharacterWeaponAttachmentController>();
            }

            if (IsMountedPoseActive)
            {
                ForceHolsterWeaponsForMount();
                ApplyMountedPoseLateUpdate();
                ApplyPhysiologicalCervicalClamp();
                return;
            }

            // Embainhamento automático AAA fora de combate (hubs como Nave-Mãe, Aurea Nexo e exploração pacífica):
            // mantém os 23 idles autorais de classe com mãos 100% livres (adagas/1M no quadril; 2M/escudos nas costas)
            // e saca instantaneamente para a mão fechada assim que entra em combate, golpe ou magia!
            if (Application.isPlaying && !_useUnscaledTime && _cachedWeaponController != null
                && _cachedWeaponController.AllowAutoHolster
                && !CharacterWeaponAttachmentController.IsValeriusProfile(_cachedWeaponController.ActiveProfileId))
            {
                bool drawnForCombat = !ForceHolsterWeaponsDuringOverride && !IsDead && (IsInCombatStance || CombatReadyIdleActive || IsTimedActionActive
                    || IsCastAnimationActive || _actionOverrideTimer > 0f);
                _cachedWeaponController.SetWeaponsHolstered(!drawnForCombat);
            }

            if (EnableAnatomicalHandAndArmPose && !IsDead && !_playbackFrozen && _animator != null)
            {
                if (_anatomicalHandPose == null || _anatomicalHandPose.BoundAnimator != _animator)
                {
                    _anatomicalHandPose = new HumanoidAnatomicalHandAndArmPose(_animator, _cachedWeaponController);
                    _anatomicalHandPose.EnsureInitialized();
                }
                else if (_cachedWeaponController != null)
                {
                    _anatomicalHandPose.SetWeaponController(_cachedWeaponController);
                }
                bool isFreeSwingAction = _actionOverrideTimer > 0f;
                bool preserveUnarmedHands = IsPlayingOfficialGenderIdle();
                float dt = _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
                _anatomicalHandPose.ApplyLateUpdate(isFreeSwingAction, IsDead, dt, preserveUnarmedHands);
            }

            ApplyPhysiologicalCervicalClamp();
        }

        private void ResolveArmBindRotationsIfNeeded()
        {
            if (_armBindResolved || _animator == null) return;
            _armBindResolved = true;

            // Os protagonistas v2 (Hero_Male_Base / Hero_Female_Base, rig Mixamo 78 ossos limpo) não possuem
            // mangas pendentes compridas; mantém o clamp apenas se detectar o osso legado v1 `Dread_01_01`.
            _hasSculptedSleeveForearms = _leftForeArmBone != null
                && transform.Find("Armature/mixamorig:Hips/mixamorig:Spine/mixamorig:Spine1/mixamorig:Spine2/mixamorig:Neck/mixamorig:Head/Dread_01_01") != null;

            CacheBindPoseArmRotations();
        }

        private void StabilizeSculptedSleeveForearms()
        {
            if (!_armBindResolved) ResolveArmBindRotationsIfNeeded();
            if (!_hasSculptedSleeveForearms) return;

            // Durante ataques, combos, magias, pulo, bloqueio ou esquiva, LIBERA totalmente os braços e o punho
            // para que a espada/arma na mão execute o arco completo de golpe sem ficar travada em 24°!
            bool isFreeSwingAction = _actionOverrideTimer > 0f || IsDead;
            float targetClampWeight = isFreeSwingAction ? 0f : 1f;
            float rawSleeveDt = _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            float dt = Application.isPlaying ? Mathf.Clamp(rawSleeveDt, 0.001f, 0.05f) : 1f;
            _sleeveClampWeight = Mathf.MoveTowards(_sleeveClampWeight, targetClampWeight, dt * 12f);

            if (_sleeveClampWeight <= 0.01f) return;

            float forearmMax = Mathf.Lerp(175f, 24f, _sleeveClampWeight);
            float handMax = Mathf.Lerp(175f, 16f, _sleeveClampWeight);

            if (_leftForeArmBone != null)
                _leftForeArmBone.localRotation = Quaternion.RotateTowards(_leftForeArmBindRot, _leftForeArmBone.localRotation, forearmMax);
            if (_rightForeArmBone != null)
                _rightForeArmBone.localRotation = Quaternion.RotateTowards(_rightForeArmBindRot, _rightForeArmBone.localRotation, forearmMax);
            if (_leftHandBone != null)
                _leftHandBone.localRotation = Quaternion.RotateTowards(_leftHandBindRot, _leftHandBone.localRotation, handMax);
            if (_rightHandBone != null)
                _rightHandBone.localRotation = Quaternion.RotateTowards(_rightHandBindRot, _rightHandBone.localRotation, handMax);
        }

        /// <summary>
        /// Aplica a inclinação corporal de curva (Turn Banking) + a postura filosófica exclusiva
        /// do personagem (`ActiveProfile.SpineLeanDegrees`: ereto radiante em Paladina/Luminar,
        /// predador baixo em Saqueador/Espectro, peso gravitacional em Cavaleiro do Vazio)!
        /// </summary>
        private void ApplyProceduralTurnBanking()
        {
            if (_spineBankBone == null || !Application.isPlaying) return;
            float rawBankDt = _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            float dt = Mathf.Clamp(rawBankDt, 0.001f, 0.05f);
            float yaw = transform.eulerAngles.y;
            float targetBank = 0f;
            if (_hasPrevYaw && (CurrentState == HeroMotionState.RunForward || CurrentState == HeroMotionState.SprintForward || CurrentState == HeroMotionState.Jog))
            {
                float yawDelta = Mathf.DeltaAngle(_prevYawDeg, yaw);
                float yawVel = yawDelta / dt; // graus/seg
                targetBank = Mathf.Clamp(-yawVel * 0.032f, -7.5f, 7.5f);
            }
            _prevYawDeg = yaw;
            _hasPrevYaw = true;

            _smoothedTurnBankDeg = Mathf.Lerp(_smoothedTurnBankDeg, targetBank, Mathf.Clamp01(dt * 9.5f));
            float posturePitch = (ActiveProfile != null && !IsDead && _actionOverrideTimer <= 0f)
                ? Mathf.Clamp(ActiveProfile.SpineLeanDegrees, -8f, 12f)
                : 0f;

            if (Mathf.Abs(_smoothedTurnBankDeg) > 0.15f || Mathf.Abs(posturePitch) > 0.15f)
            {
                _spineBankBone.localRotation *= Quaternion.Euler(posturePitch, 0f, _smoothedTurnBankDeg);
            }
        }

        private void StabilizeAnkleTwistDuringLocomotion()
        {
            if (_animator == null) return;
            if (CurrentState != HeroMotionState.RunForward &&
                CurrentState != HeroMotionState.Jog &&
                CurrentState != HeroMotionState.HeroWalk1 &&
                CurrentState != HeroMotionState.RunStopTransition &&
                CurrentState != HeroMotionState.RunBackward &&
                CurrentState != HeroMotionState.StrafeSide)
                return;

            if (!_footBonesResolved)
            {
                _footBonesResolved = true;
                if (_animator.isHuman)
                {
                    _leftFootBone = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                    _rightFootBone = _animator.GetBoneTransform(HumanBodyBones.RightFoot);
                }
            }

            ClampFootBoneLocalTwist(_leftFootBone);
            ClampFootBoneLocalTwist(_rightFootBone);
        }

        /// <summary>
        /// Garante que a torção lateral (Y/Z) do tornozelo nunca passe dos limites fisiológicos
        /// durante a corrida, evitando pé virado/torto mesmo em clips Mixamo com diferença de T-pose.
        /// </summary>
        private static void ClampFootBoneLocalTwist(Transform footBone)
        {
            if (footBone == null) return;
            Vector3 e = footBone.localEulerAngles;
            float x = NormalizeSignedAngle(e.x);
            float y = NormalizeSignedAngle(e.y);
            float z = NormalizeSignedAngle(e.z);

            // Mantém flexão plantar/dorsiflexão natural em X, limitando torções laterais anormais em Y e Z
            y = Mathf.Clamp(y, -18f, 18f);
            z = Mathf.Clamp(z, -16f, 16f);
            footBone.localEulerAngles = new Vector3(x, y, z);
        }

        private static float NormalizeSignedAngle(float angleDeg)
        {
            angleDeg %= 360f;
            if (angleDeg > 180f) angleDeg -= 360f;
            if (angleDeg < -180f) angleDeg += 360f;
            return angleDeg;
        }

        public void LoadAllClipsFromResources()
        {
            _animator = GetComponentInChildren<Animator>();
            if (_animator != null)
            {
                _animator.applyRootMotion = false;
                _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                if (_anatomicalHandPose == null || _anatomicalHandPose.BoundAnimator != _animator)
                {
                    _cachedWeaponController = GetComponent<CharacterWeaponAttachmentController>();
                    _anatomicalHandPose = new HumanoidAnatomicalHandAndArmPose(_animator, _cachedWeaponController);
                    _anatomicalHandPose.EnsureInitialized();
                }
            }
            _legacyAnim = GetComponentInChildren<Animation>();

            foreach (var kv in ClipResourceNames)
            {
                AnimationClip clip = LoadFirstClip("Animations/Hero/" + kv.Value);
                if (clip == null && kv.Key == HeroMotionState.RunForward)
                    clip = LoadFirstClip("Animations/Hero/masculinocorrendo");
                if (clip == null && kv.Key == HeroMotionState.IdleOrStop)
                    clip = LoadFirstClip("Animations/Hero/IdleSOLDADOPARADO");

                if (clip != null)
                {
                    _loadedClips[kv.Key] = clip;
                    if (!_clipResourceNameByClip.ContainsKey(clip)) _clipResourceNameByClip[clip] = kv.Value;
                }
            }
        }

        // t563u: em Play o conteúdo de Resources não muda — o resultado (inclusive "não existe", que custava um LoadAll)
        // fica em cache por caminho. Awake/ApplyProfile de cada spawn viram consultas de dicionário.
        private static readonly Dictionary<string, AnimationClip> FirstClipCache = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
        public static int FirstClipCacheMisses { get; private set; }

        private static AnimationClip LoadFirstClip(string resourcePath)
        {
            if (!Application.isPlaying) return LoadFirstClipUncached(resourcePath);
            // vivo, ou "não existe" (null de verdade); um clip destruído (null do Unity) é recarregado
            if (FirstClipCache.TryGetValue(resourcePath, out var cached) && (cached != null || ReferenceEquals(cached, null)))
                return cached;
            FirstClipCacheMisses++;
            var c = LoadFirstClipUncached(resourcePath);
            FirstClipCache[resourcePath] = c;
            return c;
        }

        /// <summary>Pré-preenche o cache de clips (sob o loading), um caminho por chamada.</summary>
        public static void WarmFirstClip(string resourcePath)
        {
            if (!Application.isPlaying || string.IsNullOrEmpty(resourcePath) || FirstClipCache.ContainsKey(resourcePath)) return;
            FirstClipCache[resourcePath] = LoadFirstClipUncached(resourcePath);
        }

        private static AnimationClip LoadFirstClipUncached(string resourcePath)
        {
            var clip = Resources.Load<AnimationClip>(resourcePath);
            if (clip != null && !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                return clip;

            var allClips = Resources.LoadAll<AnimationClip>(resourcePath);
            if (allClips != null)
            {
                foreach (var c in allClips)
                {
                    if (c != null && !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                        return c;
                }
                if (allClips.Length > 0) return allClips[0];
            }
            return clip;
        }

        private void InitializePlayableGraph()
        {
            if (_graphInitialized) return;
            if (_animator == null)
                _animator = GetComponentInChildren<Animator>();
            if (_animator == null) return;

            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _animator.updateMode = _useUnscaledTime ? AnimatorUpdateMode.UnscaledTime : AnimatorUpdateMode.Normal;

            _graph = PlayableGraph.Create("HeroAnim_" + Unity67IdCompat.LegacyInstanceId(this));
            _graph.SetTimeUpdateMode(_useUnscaledTime ? DirectorUpdateMode.UnscaledGameTime : DirectorUpdateMode.GameTime);
            _mixer = AnimationMixerPlayable.Create(_graph, MixerSlotCount);

            var output = AnimationPlayableOutput.Create(_graph, "HeroAnimOut", _animator);
            output.SetSourcePlayable(BuildGunUpperBodyLayer(BuildDirectionalRoot()));
            _graph.Play();
            _graphInitialized = true;
            _footPlanting = HumanoidFootPlanting.Attach(this, _animator);
        }

        private static bool IsLoopingLocomotionState(HeroMotionState st)
        {
            return st == HeroMotionState.IdleOrStop ||
                   st == HeroMotionState.HeroWalk1 ||
                   st == HeroMotionState.RunForward ||
                   st == HeroMotionState.SprintForward ||
                   st == HeroMotionState.RunBackward ||
                   st == HeroMotionState.StrafeSide ||
                   st == HeroMotionState.StrafeLeft ||
                   st == HeroMotionState.StrafeRight ||
                   st == HeroMotionState.WalkBackward ||
                   st == HeroMotionState.WalkStrafeLeft ||
                   st == HeroMotionState.WalkStrafeRight ||
                   st == HeroMotionState.Jog ||
                   st == HeroMotionState.CrouchIdle ||
                   st == HeroMotionState.CrouchWalk ||
                   st == HeroMotionState.CrouchBlock ||
                   st == HeroMotionState.BlockIdle ||
                   st == HeroMotionState.AfkDanceMale ||
                   st == HeroMotionState.AfkDanceFemale ||
                   st == HeroMotionState.SoldierIdle;
        }

        /// <summary>
        /// Resolve o estado de locomocao do personagem.
        /// Quando turnToMoveDirection=true (360° livre), o boneco gira suavemente para onde anda
        /// e usa sempre a corrida frontal (Running.fbx) para evitar animacoes tortas!
        /// </summary>
        public static HeroMotionState EvaluateLocomotionState(
            float rawInputX,
            float rawInputZ,
            float deltaSurfaceY,
            float idleSeconds,
            bool isFemale = false,
            bool isWalkMode = false,
            bool turnToMoveDirection = true)
        {
            if (deltaSurfaceY > 0.55f)
                return HeroMotionState.ClimbMountain;
            if (deltaSurfaceY > 0.15f)
                return HeroMotionState.ClimbStairs;
            if (deltaSurfaceY < -0.15f)
                return HeroMotionState.Descend;

            float magSq = rawInputX * rawInputX + rawInputZ * rawInputZ;
            if (magSq <= 0.01f)
            {
                // Sem dança AFK: personagens parados ficam exclusivamente em Idle limpo!
                return HeroMotionState.IdleOrStop;
            }

            if (!turnToMoveDirection)
            {
                if (Mathf.Abs(rawInputX) > Mathf.Abs(rawInputZ) * 1.15f)
                    return HeroMotionState.StrafeSide;
                if (rawInputZ < -0.1f)
                    return HeroMotionState.RunBackward;
            }

            if (isWalkMode)
                return HeroMotionState.HeroWalk1;

            return HeroMotionState.RunForward;
        }

        /// <summary>
        /// Mapeia qualquer habilidade, classe, interacao de fabrica, treino, esquiva, cura,
        /// revive ou comemoracao para o arquivo FBX correspondente nomeado pelo usuario!
        /// </summary>
        public static HeroMotionState ResolveActionMotionState(string actionOrSkillId)
        {
            if (string.IsNullOrEmpty(actionOrSkillId))
                return HeroMotionState.StrikeObject;

            string id = actionOrSkillId.ToLowerInvariant();

            if (id.Contains("revive"))
                return HeroMotionState.ReviveAlly;
            if (id.Contains("receive_heal") || id.Contains("quandorecebeacura"))
                return HeroMotionState.WhenReceivingHeal;
            if (id.Contains("heal") || id.Contains("first_aid") || id.Contains("pot_heal"))
                return HeroMotionState.MagicHeal;

            if (id.Contains("debuff") || id.Contains("curse") || id.Contains("poison") || id.Contains("slow"))
                return HeroMotionState.MagicDebuff;
            if (id.Contains("magonegro") || id.Contains("black") || id.Contains("flare") || id.Contains("meteor") || id.Contains("void"))
                return HeroMotionState.BlackMageCast;
            if (id.Contains("summon") || id.Contains("spore") || id.Contains("recruit"))
                return HeroMotionState.MagicSummoner;
            if (id.Contains("bless") || id.Contains("shield") || id.Contains("buff") || id.Contains("water") || id.Contains("fertilize"))
                return HeroMotionState.Blessing;

            if (id.Contains("monk") || id.Contains("fist") || id.Contains("palm"))
                return HeroMotionState.MonkClassStrike;
            if (id.Contains("capoeira") || id.Contains("kick") || id.Contains("armada"))
                return HeroMotionState.CapoeiraStrike;
            if (id.Contains("arrow") || id.Contains("bow") || id.Contains("sniper") || id.Contains("archer_shot"))
                return HeroMotionState.ArcherShootArrow;
            if (id.Contains("esquiva") || id.Contains("dodge") || id.Contains("evade"))
                return HeroMotionState.ArcherSpecialDodge;
            if (id.Contains("rifle") || id.Contains("gun") || id.Contains("reload"))
                return HeroMotionState.GrabAndPutBackRifle;
            if (id.Contains("crit") || id.Contains("stepback") || id.Contains("ataquecritical"))
                return HeroMotionState.CriticalStepBackAttack;
            if (id.Contains("downward") || id.Contains("heavy_slash") || id.Contains("cleave"))
                return HeroMotionState.MeleeDownwardAttack;

            if (id.Contains("factory") || id.Contains("fabrica") || id.Contains("craft") || id.Contains("collect") || id.Contains("pegar"))
                return HeroMotionState.PickupFactoryItems;
            if (id.Contains("train2") || id.Contains("treinamentotropas2"))
                return HeroMotionState.TroopTraining2;
            if (id.Contains("train") || id.Contains("study") || id.Contains("treinamento") || id.Contains("barracks"))
                return HeroMotionState.TroopTraining1;
            if (id.Contains("trade") || id.Contains("buy") || id.Contains("sell") || id.Contains("gift") || id.Contains("contract") || id.Contains("negocia"))
                return HeroMotionState.Negotiating;

            if (id.Contains("mine") || id.Contains("till") || id.Contains("harvest") || id.Contains("strike") || id.Contains("batendo"))
                return HeroMotionState.StrikeObject;

            if (id.Contains("block") || id.Contains("guard") || id.Contains("parry"))
                return HeroMotionState.BlockReactLarge;
            if (id.Contains("recebendodano") || id.Contains("damage") || id.Contains("hurt"))
                return HeroMotionState.ReceiveDamage;
            if (id.Contains("hit") || id.Contains("react"))
                return HeroMotionState.ReactionHit;
            if (id.Contains("die") || id.Contains("dead") || id.Contains("down"))
                return HeroMotionState.Dying;

            if (id.Contains("espadaxim") || id.Contains("swordsman_win"))
                return HeroMotionState.SwordsmanEndBattle;
            if (id.Contains("win") || id.Contains("victory") || id.Contains("comemoracao"))
                return HeroMotionState.VictoryCelebration;

            if (id.Contains("climb_mountain") || id.Contains("escalando"))
                return HeroMotionState.ClimbMountain;
            if (id.Contains("stairs") || id.Contains("escada"))
                return HeroMotionState.ClimbStairs;

            return HeroMotionState.MagicCast1;
        }

        public void TriggerActionAnimation(HeroMotionState actionState, float durationSeconds = 1.15f)
        {
            if (IsDead) return;
            CancelAttackFootwork();
            if (_timedActive) { _timedActive = false; _postImpactBlendActive = false; RaiseActionEvent(ActionEventKind.End, _timedTag); }
            _activeDynamicClipName = null;
            CurrentState = actionState;
            SetActionOverrideTimer(Mathf.Max(0.25f, durationSeconds));
            IdleElapsedSeconds = 0f;
            PlayClipForCurrentState();
        }

        /// <summary>Mantém armas embainhadas (costas/cintura) durante sequências acrobáticas cinematográficas (ex.: Salto da Fé).</summary>
        public bool ForceHolsterWeaponsDuringOverride { get; set; }

        /// <summary>Reproduz um clip cinematográfico dedicado (ex.: LeapOfFaith_Dive_M/F) sem interferência do loop de exploração.</summary>
        public bool PlayCinematicOneShot(string clipResourceName, float durationSeconds, float blendSeconds = 0.10f)
        {
            if (IsDead || string.IsNullOrEmpty(clipResourceName)) return false;
            if (_loadedClips.Count == 0) LoadAllClipsFromResources();
            if (!_graphInitialized) InitializePlayableGraph();

            var clip = LoadClipByResourceName(clipResourceName);
            if (clip == null) return false;

            if (_timedActive) { _timedActive = false; _postImpactBlendActive = false; RaiseActionEvent(ActionEventKind.End, _timedTag); }
            if (_playbackFrozen) SetPlaybackFrozen(false);

            _activeDynamicClipName = clipResourceName;
            CurrentState = HeroMotionState.Jump;
            SetActionOverrideTimer(Mathf.Max(0.25f, durationSeconds));
            IdleElapsedSeconds = 0f;
            PlaySpecificClip(clip, 1.0f, instant: false, loop: false, blendSeconds: blendSeconds, startNormalizedTime: 0f);
            return true;
        }

        /// <summary>Encerra um clip cinematográfico devolvendo suavemente o personagem ao Idle oficial.</summary>
        public void ClearCinematicOneShot(float blendSeconds = 0.18f)
        {
            ForceHolsterWeaponsDuringOverride = false;
            _activeDynamicClipName = null;
            SetActionOverrideTimer(0f);
            if (IsDead) return;
            var prev = CurrentState;
            CurrentState = HeroMotionState.IdleOrStop;
            PlayClipForCurrentState(instant: false, previousState: prev);
        }

        /// <summary>
        /// Reproduz uma reação de guerreiro/atitude específica pelo nome do clip em Resources/Animations/Hero
        /// (palcos 3D do Grupo e Equipamentos), respeitando UnscaledTime e voltando suavemente ao idle distinto do personagem.
        /// Nunca recorre à animação ajoelhada <c>blessing</c>.
        /// </summary>
        public bool PlayShowcaseReactionClip(string clipResourceName, float durationSeconds = 1.15f)
        {
            if (IsDead) return false;
            if (_loadedClips.Count == 0) LoadAllClipsFromResources();
            if (!_graphInitialized) InitializePlayableGraph();

            var clip = LoadClipByResourceName(clipResourceName)
                ?? LoadClipByResourceName(CharacterIdlePersonalityCatalog.ReactionSwordShieldPowerUp)
                ?? LoadClipByResourceName(CharacterIdlePersonalityCatalog.ReactionTauntChestThump)
                ?? LoadClipByResourceName(CharacterIdlePersonalityCatalog.ReactionTroopDrill1)
                ?? LoadClipByResourceName(CharacterIdlePersonalityCatalog.ReactionVictoryCelebrate);
            if (clip == null) return false;

            if (_timedActive) { _timedActive = false; _postImpactBlendActive = false; RaiseActionEvent(ActionEventKind.End, _timedTag); }
            if (_playbackFrozen) SetPlaybackFrozen(false);
            if (_animator != null && _useUnscaledTime)
                _animator.updateMode = AnimatorUpdateMode.UnscaledTime;

            float clipLen = clip.length > 0.1f ? clip.length : 1.0f;
            float dur = Mathf.Clamp(Mathf.Min(clipLen, Mathf.Max(0.75f, durationSeconds)), 0.65f, 1.85f);
            CurrentState = HeroMotionState.VictoryCelebration;
            SetActionOverrideTimer(dur);
            IdleElapsedSeconds = 0f;
            _activeDynamicClipName = GetResourceNameOfClip(clip);
            PlaySpecificClip(clip, 1.0f, instant: false, loop: false, blendSeconds: 0.14f);
            return true;
        }

        public void TriggerActionById(string actionOrSkillId, float durationSeconds = 1.15f)
        {
            if (IsDead) return;
            CancelAttackFootwork();
            if (!string.IsNullOrEmpty(actionOrSkillId))
            {
                if (_arcanaPersonalityActive)
                {
                    string arcanaSpellClip = ResolveArcanaSpellClipForSkill(actionOrSkillId, out var arcanaSpell);
                    var spellClipObj = LoadClipByResourceName(arcanaSpellClip);
                    if (spellClipObj != null && arcanaSpell != null)
                    {
                        if (_timedActive) { _timedActive = false; _postImpactBlendActive = false; RaiseActionEvent(ActionEventKind.End, _timedTag); }
                        float dur = Mathf.Clamp(spellClipObj.length / Mathf.Max(0.4f, arcanaSpell.PlaybackSpeed), 0.55f, 2.1f);
                        CurrentState = HeroMotionState.MagicCast1;
                        SetActionOverrideTimer(dur, SkillOverrideMoveCancelFraction);
                        IdleElapsedSeconds = 0f;
                        _activeDynamicClipName = arcanaSpellClip;
                        PlaySpecificClip(spellClipObj, arcanaSpell.PlaybackSpeed, instant: false, loop: false, blendSeconds: 0.10f);
                        return;
                    }
                }

                if (CharacterActionProfileCatalog.AllSkillChoreographies.TryGetValue(actionOrSkillId, out var spec))
                {
                    string chosenName = ArcanaClassAnimationProfileCatalog.IsForbiddenCombatOrSpellClip(spec.AnimationClip)
                        ? ResolveArcanaSpellClipForSkill(actionOrSkillId, out _)
                        : spec.AnimationClip;
                    var clip = LoadClipByResourceName(chosenName);
                    if (clip != null)
                    {
                        if (_timedActive) { _timedActive = false; _postImpactBlendActive = false; RaiseActionEvent(ActionEventKind.End, _timedTag); }
                        float dur = Mathf.Clamp(clip.length / Mathf.Max(0.4f, spec.AnimSpeed), 0.55f, 2.1f);
                        CurrentState = HeroMotionState.MagicCast1;
                        SetActionOverrideTimer(dur, SkillOverrideMoveCancelFraction);
                        IdleElapsedSeconds = 0f;
                        _activeDynamicClipName = chosenName;
                        PlaySpecificClip(clip, spec.AnimSpeed, instant: false, loop: false, blendSeconds: 0.10f);
                        return;
                    }
                }
            }
            HeroMotionState fallbackState = ResolveActionMotionState(actionOrSkillId);
            TriggerActionAnimation(fallbackState, durationSeconds);
            if (IsSkillOverrideCancelableState(fallbackState))
                SetActionOverrideTimer(Mathf.Max(0.25f, durationSeconds), SkillOverrideMoveCancelFraction);
        }

        /// <summary>
        /// Retorna a posição mundial real da ponta da arma equipada (ou mão direita Mixamo)
        /// para ancorar Muzzle Charge e Raios Fractais saindo exatamente da arma do personagem (Prints 1–2)!
        /// </summary>
        public Vector3 GetSkillMuzzleWorldPosition()
        {
            var weaponCtrl = GetComponent<CharacterWeaponAttachmentController>() ?? GetComponentInChildren<CharacterWeaponAttachmentController>();
            if (weaponCtrl != null && weaponCtrl.RightHandWeapon != null)
            {
                var rend = weaponCtrl.RightHandWeapon.GetComponentInChildren<Renderer>();
                if (rend != null)
                    return rend.bounds.center + weaponCtrl.RightHandWeapon.transform.up * (rend.bounds.extents.magnitude * 0.55f);
                return weaponCtrl.RightHandWeapon.transform.position;
            }

            if (_animator != null && _animator.isHuman)
            {
                var hand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
                if (hand != null) return hand.position;
            }

            return transform.position + Vector3.up * 1.15f + transform.forward * 0.45f;
        }

        public void UpdateLocomotion(
            float rawInputX,
            float rawInputZ,
            float currentSurfaceY,
            float dt,
            bool isWalkMode = false,
            bool isSprintMode = false,
            bool isCrouching = false,
            float strideSpeedMultiplier = 1.0f,
            float groundSpeedMetersPerSec = -1f)
        {
            if (IsDead) return;
            if (IsMountedPoseActive)
            {
                HandleMountedUpdateLocomotion();
                return;
            }
            _lastLocomotionFrame = Time.frameCount;
            _pendingReturnToIdleAfterOverride = false;
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt < 0f) dt = 0f;
            IsCrouching = isCrouching;
            LastGroundSpeed = groundSpeedMetersPerSec;

            float deltaY = 0f;
            if (_hasLastSurfaceY)
                deltaY = currentSurfaceY - _lastSurfaceY;
            _lastSurfaceY = currentSurfaceY;
            _hasLastSurfaceY = true;

            // Andar na janela de recuperação cancela o resto do golpe/cast (parceiro/aliados também, não só o herói)
            if (_actionOverrideTimer > 0f && (rawInputX * rawInputX + rawInputZ * rawInputZ) > 0.01f)
            {
                if (_timedActive && IsInCancelWindow)
                    CancelTimedAction(blendToIdle: false);
                else if (CanMoveCancelActionOverride())
                    CancelNonTimedActionOverride(blendToIdle: false);
            }
            if (_actionOverrideTimer > 0f)
            {
                TickActionOverrideIfNotTickedThisFrame(dt);
                if (_actionOverrideTimer > 0f)
                    return;
            }

            bool hasInput = (rawInputX * rawInputX + rawInputZ * rawInputZ) > 0.01f;
            float effectiveDeltaY = Mathf.Abs(deltaY) >= 0.85f ? deltaY : 0f;
            HeroMotionState next;

            if (hasInput)
            {
                // Retomada imediata para corrida cancela suavemente a frenagem sem travar o jogador
                _isPlayingRunStop = false;
                _runStopRemainingSeconds = 0f;
                IdleElapsedSeconds = 0f;
                if (isCrouching)
                {
                    next = HeroMotionState.CrouchWalk;
                    _runActiveSeconds = 0f;
                }
                else
                {
                    next = EvaluateLocomotionState(rawInputX, rawInputZ, effectiveDeltaY, 0f, UseFemaleAfkDance, isWalkMode, true);
                    if (groundSpeedMetersPerSec > 0.05f && (next == HeroMotionState.HeroWalk1 || next == HeroMotionState.RunForward || next == HeroMotionState.Jog))
                        next = SelectGaitBySpeed(groundSpeedMetersPerSec, isSprintMode);
                    else if (next == HeroMotionState.RunForward && isSprintMode)
                        next = HeroMotionState.SprintForward;
                    if (next == HeroMotionState.RunForward || next == HeroMotionState.SprintForward)
                        _runActiveSeconds += dt;
                    else
                        _runActiveSeconds = 0f;
                }
            }
            else if (Mathf.Abs(effectiveDeltaY) > 0.15f)
            {
                _isPlayingRunStop = false;
                _runStopRemainingSeconds = 0f;
                _runActiveSeconds = 0f;
                IdleElapsedSeconds = 0f;
                next = EvaluateLocomotionState(0f, 0f, effectiveDeltaY, 0f, UseFemaleAfkDance, false, true);
            }
            else if ((CurrentState == HeroMotionState.RunForward || CurrentState == HeroMotionState.SprintForward) &&
                     !isCrouching &&
                     _runActiveSeconds >= MinRunTimeForStopTransition &&
                     _loadedClips.TryGetValue(HeroMotionState.RunStopTransition, out var stopClip) &&
                     stopClip != null && IsRealStopClip(stopClip))
            {
                // Aciona masculinocorreepara imediatamente ao terminar a corrida!
                _isPlayingRunStop = true;
                float clipDur = Mathf.Clamp(stopClip.length, 0.35f, 1.05f);
                // Comeca o crossfade para parado ~0.16s antes do fim do clipe para fluidez total
                _runStopRemainingSeconds = Mathf.Max(0.24f, clipDur - 0.16f);
                _runActiveSeconds = 0f;
                IdleElapsedSeconds = 0f;
                next = HeroMotionState.RunStopTransition;
            }
            else if (_isPlayingRunStop)
            {
                _runStopRemainingSeconds -= dt;
                IdleElapsedSeconds = 0f;
                if (_runStopRemainingSeconds > 0f)
                {
                    next = HeroMotionState.RunStopTransition;
                }
                else
                {
                    _isPlayingRunStop = false;
                    next = isCrouching ? HeroMotionState.CrouchIdle : HeroMotionState.IdleOrStop;
                }
            }
            else
            {
                _runActiveSeconds = 0f;
                if (isCrouching)
                {
                    IdleElapsedSeconds = 0f;
                    next = HeroMotionState.CrouchIdle;
                }
                else
                {
                    IdleElapsedSeconds += dt;
                    next = EvaluateLocomotionState(0f, 0f, 0f, IdleElapsedSeconds, UseFemaleAfkDance, false, true);
                }
            }

            if (next != CurrentState)
            {
                HeroMotionState prev = CurrentState;
                CurrentState = next;
                PlayClipForCurrentState(instant: false, previousState: prev, startNormalizedTime: ComputeGaitSyncStartTime(prev, next));
            }

            // Velocidade da passada = velocidade real no chão / velocidade medida do clip (sem foot sliding)
            if (groundSpeedMetersPerSec > 0.05f && IsCyclicGaitState(CurrentState) &&
                TryGetStrideMatchedPlayback(ActivePlayable.IsValid() ? ActivePlayable.GetAnimationClip() : null, groundSpeedMetersPerSec, out float matched))
            {
                SetActiveLocomotionPlaybackSpeed(matched);
                return;
            }

            float targetAnimSpeed = 1.0f;
            if (CurrentState == HeroMotionState.SprintForward)
                targetAnimSpeed = Mathf.Clamp(1.30f * strideSpeedMultiplier, 0.85f, 1.55f);
            else if (CurrentState == HeroMotionState.RunForward || CurrentState == HeroMotionState.StrafeLeft || CurrentState == HeroMotionState.StrafeRight)
                targetAnimSpeed = Mathf.Clamp(1.04f * strideSpeedMultiplier, 0.72f, 1.40f);
            else if (CurrentState == HeroMotionState.HeroWalk1 || CurrentState == HeroMotionState.CrouchWalk)
                targetAnimSpeed = Mathf.Clamp(0.96f * strideSpeedMultiplier, 0.70f, 1.25f);
            SetActiveLocomotionPlaybackSpeed(targetAnimSpeed);
        }

        /// <summary>
        /// API simples e direta de locomoção em exploração (Khar-Dûn, Nave-Mãe, Superfície Planetária):
        /// recebe velocidade normalizada [0..1] + sprint e dirige suavemente Idle / Walk / Run / Sprint
        /// no rig Mixamo padrão sem conflitar com o modo de combate!
        /// </summary>
        public void SetExplorationLocomotion(float normalizedSpeed, bool isSprinting, float currentSurfaceY = 0f, float dt = -1f, float actualSpeedMetersPerSec = -1f)
        {
            if (IsDead) return;
            if (IsInCombatStance) IsInCombatStance = false;
            RefreshGunCombatLocomotion();

            float stepDt = dt > 0f ? dt : Mathf.Clamp(Time.deltaTime, 0.001f, 0.1f);
            float clamped = Mathf.Clamp01(normalizedSpeed);
            bool moving = clamped > 0.05f;
            bool walkOnly = moving && clamped < 0.42f && !isSprinting;
            float strideMult = moving ? Mathf.Lerp(0.85f, 1.18f, clamped) : 1.0f;

            UpdateLocomotion(
                rawInputX: 0f,
                rawInputZ: moving ? clamped : 0f,
                currentSurfaceY: currentSurfaceY,
                dt: stepDt,
                isWalkMode: walkOnly,
                isSprintMode: moving && isSprinting,
                isCrouching: false,
                strideSpeedMultiplier: strideMult,
                groundSpeedMetersPerSec: moving ? actualSpeedMetersPerSec : -1f);
        }

        /// <summary>
        /// Locomoção direcional 8-vias para Arena Livre 360° (Líder e todos os 4 Aliados da Party):
        /// converte a velocidade real do combatente em direção local (Frente, Trás, Strafe Esq/Dir ou CombatIdle)
        /// com sincronização de passada e transições suaves!
        /// </summary>
        public void UpdateArenaCombatLocomotion(Vector3 worldVelocity, float facingYawDeg, float currentSurfaceY, float dt)
        {
            if (IsDead) return;
            IsInCombatStance = true;
            _lastArenaLocomotionFrame = Time.frameCount;
            _pendingReturnToIdleAfterOverride = false;
            RefreshGunCombatLocomotion();

            // Aliado/herói na Arena andando na recuperação do golpe/cast: cancela o resto (não desliza com a pose do ataque)
            if (_actionOverrideTimer > 0f && new Vector3(worldVelocity.x, 0f, worldVelocity.z).sqrMagnitude >= 0.22f * 0.22f)
            {
                if (_timedActive && IsInCancelWindow)
                    CancelTimedAction(blendToIdle: false);
                else if (CanMoveCancelActionOverride())
                    CancelNonTimedActionOverride(blendToIdle: false);
            }
            // NÃO decrementa _actionOverrideTimer aqui — ele já é decrementado UMA ÚNICA VEZ em Update()!
            if (_actionOverrideTimer > 0f)
                return;

            Vector3 flatVel = new Vector3(worldVelocity.x, 0f, worldVelocity.z);
            float speed = flatVel.magnitude;
            HeroMotionState next;

            if (speed < 0.22f)
            {
                next = HeroMotionState.IdleOrStop;
            }
            else
            {
                Quaternion facingRot = Quaternion.Euler(0f, facingYawDeg, 0f);
                Vector3 fwd = facingRot * Vector3.forward;
                Vector3 right = facingRot * Vector3.right;
                Vector3 dir = flatVel / speed;
                float fwdDot = Vector3.Dot(fwd, dir);
                float rightDot = Vector3.Dot(right, dir);

                if (fwdDot < -0.45f)
                    next = HeroMotionState.RunBackward;
                else if (Mathf.Abs(rightDot) > 0.65f && Mathf.Abs(fwdDot) < 0.55f)
                    next = rightDot < 0f ? HeroMotionState.StrafeLeft : HeroMotionState.StrafeRight;
                else
                    next = SelectGaitBySpeed(speed, false); // andar / trote / corrida / sprint pela passada medida
            }

            // Fora do eixo e na faixa do andar: blend direcional 2D (F/B/L/R na mesma fase, passada casada)
            if (speed >= 0.22f)
            {
                Quaternion fr = Quaternion.Euler(0f, facingYawDeg, 0f);
                Vector3 f3 = fr * Vector3.forward, r3 = fr * Vector3.right;
                Vector2 local = new Vector2(Vector3.Dot(r3, flatVel), Vector3.Dot(f3, flatVel)) / speed;
                if (Vector2.Angle(local, Vector2.up) > DirectionalBlendMinAngleDeg && TryEnterDirectionalBlend(local, speed, dt))
                {
                    IsInCombatStance = true;
                    return;
                }
            }

            // Ré/lado devagar: andar de ré/de lado com passada medida (a corrida de ré a 0,8x patinava)
            next = PreferMeasuredDirectionalWalk(next, speed);

            if (next != CurrentState)
            {
                HeroMotionState prev = CurrentState;
                CurrentState = next;
                PlayClipForCurrentState(instant: false, previousState: prev, startNormalizedTime: ComputeGaitSyncStartTime(prev, next));
            }

            float clipV = speed < 0.22f ? -1f : GetStateGroundSpeedAtUnitPlayback(CurrentState);
            float speedFactor = speed < 0.22f ? 1.0f
                : clipV > 0f ? LocomotionGaitRules.StrideMatchedPlayback(speed, clipV)
                : Mathf.Clamp(speed / 3.5f, 0.78f, 1.42f);
            SetActiveLocomotionPlaybackSpeed(speedFactor);
        }

        private HeroMotionState PreferMeasuredDirectionalWalk(HeroMotionState next, float speed)
        {
            HeroMotionState walk;
            if (next == HeroMotionState.RunBackward) walk = HeroMotionState.WalkBackward;
            else if (next == HeroMotionState.StrafeLeft) walk = HeroMotionState.WalkStrafeLeft;
            else if (next == HeroMotionState.StrafeRight) walk = HeroMotionState.WalkStrafeRight;
            else return next;
            float walkV = GetStateGroundSpeedAtUnitPlayback(walk);
            if (walkV <= 0f) return next;
            float runV = GetStateGroundSpeedAtUnitPlayback(next);
            bool walkFits = speed <= LocomotionGaitRules.MaxSlideFreeSpeed(walkV);
            return (walkFits || runV <= 0f) ? walk : next;
        }

        private void SetActiveLocomotionPlaybackSpeed(float targetSpeed)
        {
            if (float.IsNaN(targetSpeed) || float.IsInfinity(targetSpeed)) targetSpeed = 1.0f;
            float clampedSpeed = Mathf.Clamp(targetSpeed, 0.25f, 2.5f);
            CurrentPlaybackSpeed = clampedSpeed;
            if (!_graphInitialized || !_mixer.IsValid()) return;
            var activePlayable = ActivePlayable;
            if (activePlayable.IsValid() && IsLoopingLocomotionState(CurrentState))
                activePlayable.SetSpeed(clampedSpeed);
        }

        private float ResolveBlendDuration(HeroMotionState fromState, HeroMotionState toState)
        {
            if (toState == HeroMotionState.RunStopTransition)
                return RunStopBlendInSeconds;
            if (fromState == HeroMotionState.RunStopTransition && toState == HeroMotionState.IdleOrStop)
                return RunStopBlendOutSeconds;
            if (IsCyclicGaitState(fromState) && IsCyclicGaitState(toState))
                return GaitSyncBlendSeconds; // fase sincronizada: pode ser mais longo sem cruzar pernas
            if (toState == HeroMotionState.RunForward)
            {
                // Retomada no meio da parada: rápida. Parado → correr: o tronco inclina ~30 cm para frente;
                // em 0,10 s isso dava 7 cm/quadro na cabeça (pop). Saindo de golpe/reação: meio-termo.
                if (fromState == HeroMotionState.RunStopTransition) return RunResumeBlendSeconds;
                if (fromState == HeroMotionState.IdleOrStop) return IdleToRunBlendSeconds;
                return 0.14f;
            }
            if (IsCyclicGaitState(fromState) && toState == HeroMotionState.IdleOrStop)
                return 0.18f;
            return 0.14f;
        }

        private void PlayClipForCurrentState(bool instant = false, HeroMotionState previousState = HeroMotionState.IdleOrStop, float startNormalizedTime = 0f)
        {
            _activeDynamicClipName = null;
            if (!_loadedClips.TryGetValue(CurrentState, out var clip) || clip == null)
                return;
            float speed = 1.0f;
            if (CurrentState == HeroMotionState.IdleOrStop && !_isMonsterHumanoidLocomotion)
            {
                string customRelaxedIdle;
                if (UseCustomAvatarRelaxedIdle(out customRelaxedIdle) && LoadClipByResourceName(customRelaxedIdle) != null)
                {
                    clip = LoadClipByResourceName(customRelaxedIdle); // avatar customizado parado: idle relaxado mesmo em combate
                }
                else if (_combatReadyIdle || IsInCombatStance)
                {
                    clip = ResolveCombatReadyClip() ?? clip; // guarda de combate no parado (HeroAnimationController.CombatReady.cs)
                    if (!HasEquippedWeapon && _arcanaPersonalityActive && _activeArcanaGenderSet != null)
                        speed = _activeArcanaGenderSet.CombatStanceSpeed;
                }
                else
                {
                    // Fora de combate: garante SEMPRE o idle relaxado (nunca vaza idle da metralhadora/guarda pós-batalha!)
                    var healthy = EnsureRelaxedIdleSlotHealthy();
                    if (healthy != null)
                        clip = healthy;
                    if (!_gunRelaxedIdleApplied && _arcanaPersonalityActive && _activeArcanaGenderSet != null)
                        speed = _activeArcanaGenderSet.ExplorationIdleSpeed;
                }
            }

            _activeDynamicClipName = GetResourceNameOfClip(clip);
            float blend = instant ? 0f : ResolveBlendDuration(previousState, CurrentState);
            PlaySpecificClip(clip, speed, instant, IsLoopingLocomotionState(CurrentState), blend, startNormalizedTime);
        }

        // ===================== Locomoção medida (sem foot sliding) =====================

        public static string GetResourceNameOfClip(AnimationClip clip)
        {
            if (clip == null) return null;
            return _clipResourceNameByClip.TryGetValue(clip, out var n) ? n : clip.name;
        }

        public static bool TryGetClipMotion(AnimationClip clip, out ClipMotionData data)
        {
            data = default;
            if (clip == null) return false;
            if (_clipResourceNameByClip.TryGetValue(clip, out var n) && ClipMotionTable.TryGet(n, out data)) return true;
            return ClipMotionTable.TryGet(clip.name, out data);
        }

        public static bool IsCyclicGaitState(HeroMotionState st)
        {
            return st == HeroMotionState.HeroWalk1 || st == HeroMotionState.RunForward || st == HeroMotionState.SprintForward ||
                   st == HeroMotionState.RunBackward || st == HeroMotionState.StrafeSide || st == HeroMotionState.StrafeLeft ||
                   st == HeroMotionState.StrafeRight || st == HeroMotionState.CrouchWalk || st == HeroMotionState.MutantWalk ||
                   st == HeroMotionState.WalkBackward || st == HeroMotionState.WalkStrafeLeft || st == HeroMotionState.WalkStrafeRight ||
                   st == HeroMotionState.Jog;
        }

        /// <summary>
        /// Altura do quadril do personagem (m) lida da pose de bind da malha — a mesma referência usada
        /// na medição dos clips no Blender e no retarget Humanoid. Recalcula se a escala mudar.
        /// </summary>
        public float CharacterHipsHeightMeters
        {
            get
            {
                float sy = transform.lossyScale.y;
                if (_hipsHeightMeters > 0f && Mathf.Abs(sy - _hipsHeightScaleY) < 0.0001f) return _hipsHeightMeters;
                _hipsHeightScaleY = sy;
                _hipsHeightMeters = MeasureBindPoseHipsHeight();
                return _hipsHeightMeters;
            }
        }

        private float MeasureBindPoseHipsHeight()
        {
            var assembler = GetComponent<PlanetDiscover.Presentation.Characters.ModularAvatarEquipmentAssembler>();
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null) continue;
                if (assembler != null && assembler.IsEquippedRenderer(smr)) continue;
                if (HeroRuntimeSpawnAndLocomotion.ShouldExcludeFromCharacterBounds(smr, transform)) continue;
                var mesh = smr.sharedMesh;
                var bones = smr.bones;
                if (mesh == null || bones == null) continue;
                var bind = mesh.bindposes;
                if (bind == null || bind.Length != bones.Length) continue;
                int hips = -1, lf = -1, rf = -1;
                for (int i = 0; i < bones.Length; i++)
                {
                    if (bones[i] == null) continue;
                    string n = bones[i].name;
                    int c = n.LastIndexOf(':');
                    if (c >= 0) n = n.Substring(c + 1);
                    if (n == "Hips") hips = i;
                    else if (n == "LeftFoot") lf = i;
                    else if (n == "RightFoot") rf = i;
                }
                if (hips < 0 || lf < 0 || rf < 0) continue;
                Vector3 P(int i) => smr.transform.TransformPoint(bind[i].inverse.GetColumn(3));
                float h = P(hips).y - Mathf.Min(P(lf).y, P(rf).y);
                if (h > 0.15f) return h;
            }
            // Sem malha com pose de bind: proporção humana média (quadril ≈ 0,53 da altura de 1,8 m) na escala atual
            return 0.53f * 1.8f * Mathf.Max(0.01f, transform.lossyScale.y);
        }

        /// <summary>Velocidade (m/s) em que o clip do estado não escorrega a 1,0x; -1 se não medido.</summary>
        public float GetStateGroundSpeedAtUnitPlayback(HeroMotionState st)
        {
            if (!_loadedClips.TryGetValue(st, out var clip) || clip == null) return -1f;
            if (!TryGetClipMotion(clip, out var d) || d.StrideSpeedNorm < 0.5f) return -1f;
            return d.StrideSpeedNorm * CharacterHipsHeightMeters * StrideCalib(clip);
        }

        private string _rigSig; private bool _rigSigDone;
        /// <summary>Correção de passada deste rig para o clip (BipedStrideCalibration; 1 = rig do herói / não medido).</summary>
        public float StrideCalib(AnimationClip clip)
        {
            if (!_rigSigDone) { _rigSig = BipedStrideCalibration.RigSignature(this); _rigSigDone = true; }
            if (clip == null) return 1f;
            // clips Mixamo se chamam todos "mixamo.com": a chave é o nome do recurso
            return BipedStrideCalibration.Factor(_rigSig, _clipResourceNameByClip.TryGetValue(clip, out var rn) ? rn : clip.name);
        }
        public string RigSignature { get { if (!_rigSigDone) { _rigSig = BipedStrideCalibration.RigSignature(this); _rigSigDone = true; } return _rigSig; } }

        public bool TryGetStrideMatchedPlayback(AnimationClip clip, float groundSpeed, out float playback)
        {
            playback = 1f;
            if (clip == null || groundSpeed <= 0.05f) return false;
            if (!TryGetClipMotion(clip, out var d) || d.StrideSpeedNorm < 0.5f) return false;
            float clipSpeed = d.StrideSpeedNorm * CharacterHipsHeightMeters * StrideCalib(clip);
            if (clipSpeed < 0.05f) return false;
            playback = Mathf.Clamp(groundSpeed / clipSpeed, MinGaitPlayback, MaxGaitPlayback);
            return true;
        }

        /// <summary>
        /// Escolhe a marcha pela velocidade real: andar ↔ correr no ponto em que os dois clips esticam igual
        /// (média geométrica das velocidades medidas, com histerese), e "sprint" quando a corrida da classe
        /// precisaria passar de MaxGaitPlayback e o clip de sprint é mais rápido.
        /// </summary>
        public HeroMotionState SelectGaitBySpeed(float groundSpeed, bool sprintHeld)
        {
            float wV = GetStateGroundSpeedAtUnitPlayback(HeroMotionState.HeroWalk1);
            float rV = GetStateGroundSpeedAtUnitPlayback(HeroMotionState.RunForward);
            float sV = GetStateGroundSpeedAtUnitPlayback(HeroMotionState.SprintForward);
            if (rV <= 0f) return sprintHeld ? HeroMotionState.SprintForward : HeroMotionState.RunForward;

            // Faixa morta: o andar não chega sem patinar (teto) até onde a corrida começa (piso) → entra o trote.
            float jV = GetStateGroundSpeedAtUnitPlayback(HeroMotionState.Jog);
            if (JogGaitEnabled && LocomotionGaitRules.NeedsIntermediateGait(wV, rV) && jV > wV && jV < rV)
            {
                // trote só onde a corrida ainda patinaria: assim que o Run casa a passada (≥ piso), volta a correr
                float wj = Mathf.Sqrt(wV * jV), jr = Mathf.Min(Mathf.Sqrt(jV * rV), rV * LocomotionGaitRules.GaitMinPlayback);
                float tw = CurrentState == HeroMotionState.HeroWalk1 ? wj * (1f + WalkRunHysteresis) : wj * (1f - WalkRunHysteresis);
                // andar acima de ~1,55x patina mais do que um trote lento: a histerese não segura o andar além disso
                tw = Mathf.Min(tw, wV * WalkMaxPlaybackBeforeJog);
                if (groundSpeed < tw) return HeroMotionState.HeroWalk1;
                bool wasJog = CurrentState == HeroMotionState.Jog;
                float tj = wasJog ? Mathf.Min(jr * (1f + WalkRunHysteresis), jV * MaxGaitPlayback) : jr;
                if (groundSpeed < tj && !sprintHeld) return HeroMotionState.Jog;
            }
            else if (wV > 0f && wV < rV)
            {
                float threshold = Mathf.Sqrt(wV * rV);
                bool wasWalking = CurrentState == HeroMotionState.HeroWalk1;
                float t = wasWalking ? threshold * (1f + WalkRunHysteresis) : threshold * (1f - WalkRunHysteresis);
                if (groundSpeed < t) return HeroMotionState.HeroWalk1;
            }

            bool sprintFaster = sV > rV * 1.15f;
            if (sprintFaster && (sprintHeld || groundSpeed / rV > MaxGaitPlayback))
                return HeroMotionState.SprintForward;
            return HeroMotionState.RunForward;
        }

        /// <summary>
        /// Ao trocar entre dois ciclos de passo (andar/correr/sprint), começa o novo clip na mesma fase do pé
        /// (contato do pé esquerdo medido no Blender), para a troca não cruzar as pernas.
        /// </summary>
        private float ComputeGaitSyncStartTime(HeroMotionState prev, HeroMotionState next)
        {
            if (!IsCyclicGaitState(prev) || !IsCyclicGaitState(next)) return 0f;
            var ap = ActivePlayable;
            if (!ap.IsValid()) return 0f;
            var pc = ap.GetAnimationClip();
            if (pc == null || pc.length < 0.05f) return 0f;
            if (!_loadedClips.TryGetValue(next, out var nc) || nc == null) return 0f;
            if (!TryGetClipMotion(pc, out var a) || !TryGetClipMotion(nc, out var b)) return 0f;
            if (a.LeftContactT < 0f || b.LeftContactT < 0f) return 0f;
            float pt = (float)(ap.GetTime() / pc.length);
            pt -= Mathf.Floor(pt);
            float t = pt - a.LeftContactT + b.LeftContactT;
            return t - Mathf.Floor(t);
        }

        /// <summary>
        /// Só usa o clip de parada se ele for uma parada de verdade (pés quase parados, medido) e não a própria
        /// corrida (ex.: o perfil do Príncipe apontava RunStopClip para o clip de corrida → patinava parado).
        /// </summary>
        private bool IsRealStopClip(AnimationClip stopClip)
        {
            if (stopClip == null) return false;
            if (_loadedClips.TryGetValue(HeroMotionState.RunForward, out var run) && run == stopClip) return false;
            if (TryGetClipMotion(stopClip, out var d) && d.StrideSpeedNorm >= 0.6f) return false;
            return true;
        }

        public void PlaySpecificClip(AnimationClip clip, float speed = 1.0f, bool instant = false, bool loop = false, float blendSeconds = 0.14f, float startNormalizedTime = 0f)
        {
            if (clip == null) return;

            if (_animator != null)
            {
                if (!_graphInitialized) InitializePlayableGraph();
                if (_graphInitialized && _mixer.IsValid())
                {
                    PlayOnPool(clip, speed, instant, blendSeconds, startNormalizedTime);
                    return;
                }
            }

            if (_legacyAnim != null && clip.legacy)
            {
                if (_legacyAnim.GetClip(clip.name) == null)
                    _legacyAnim.AddClip(clip, clip.name);
                _legacyAnim.CrossFade(clip.name, 0.15f);
            }
        }

        /// <summary>
        /// Toca um clip numa entrada livre do mixer. Se todas estiverem ocupadas, recicla a de menor peso.
        /// Os clips anteriores saem a partir do peso atual (soma dos pesos sempre = 1).
        /// </summary>
        private void PlayOnPool(AnimationClip clip, float speed, bool instant, float blendSeconds, float startNormalizedTime)
        {
            if (clip == null) return;
            if (float.IsNaN(speed) || float.IsInfinity(speed)) speed = 1f;
            if (float.IsNaN(blendSeconds) || float.IsInfinity(blendSeconds)) blendSeconds = 0.14f;
            if (float.IsNaN(startNormalizedTime) || float.IsInfinity(startNormalizedTime)) startNormalizedTime = 0f;

            CancelDirectionalBlendForClip(instant ? 0.02f : blendSeconds);
            int nextSlot = -1;
            for (int i = 0; i < MixerSlotCount; i++)
                if (!_pool[i].IsValid()) { nextSlot = i; break; }
            if (nextSlot < 0)
            {
                float best = float.MaxValue;
                for (int i = 0; i < MixerSlotCount; i++)
                {
                    if (i == _activeSlot) continue;
                    float w = _mixer.GetInputWeight(i);
                    if (w < best) { best = w; nextSlot = i; }
                }
                if (nextSlot < 0) nextSlot = 0;
                ReleasePoolSlot(nextSlot);
            }

            bool hasPrev = false;
            float sum = 0f;
            for (int i = 0; i < MixerSlotCount; i++)
            {
                float w = _pool[i].IsValid() ? Mathf.Max(0f, _mixer.GetInputWeight(i)) : 0f;
                if (float.IsNaN(w) || float.IsInfinity(w)) w = 0f;
                _poolFadeStartWeight[i] = w;
                sum += w;
                if (w > 0.0001f) hasPrev = true;
            }
            if (sum > 0.0001f)
                for (int i = 0; i < MixerSlotCount; i++) _poolFadeStartWeight[i] /= sum;

            var newPlayable = AnimationClipPlayable.Create(_graph, clip);
            newPlayable.SetApplyFootIK(false);
            newPlayable.SetSpeed(Mathf.Clamp(speed, 0.25f, 2.5f));
            float startNorm = startNormalizedTime - Mathf.Floor(startNormalizedTime);
            newPlayable.SetTime(clip.length > 0.05f ? startNorm * clip.length : 0f);
            _mixer.ConnectInput(nextSlot, newPlayable, 0);
            _pool[nextSlot] = newPlayable;
            _poolFadeStartWeight[nextSlot] = 0f;
            _activeFadeStartWeight = 0f;
            _activeSlot = nextSlot;

            bool doInstant = instant || !hasPrev;
            _blendDuration = doInstant ? 0f : Mathf.Max(0.02f, blendSeconds);
            _blendProgress = doInstant ? 1f : 0f;
            // Define o peso inicial já neste frame (evita 1 frame de pose errada)
            ApplyPoolWeights(doInstant ? 1f : 0f);
        }

        private void ApplyPoolWeights(float activeBlend01)
        {
            float t = (float.IsNaN(activeBlend01) || float.IsInfinity(activeBlend01)) ? 1f : Mathf.Clamp01(activeBlend01);
            float a = Mathf.Lerp(_activeFadeStartWeight, 1f, t);
            for (int i = 0; i < MixerSlotCount; i++)
            {
                if (!_pool[i].IsValid()) continue;
                if (i == _activeSlot) _mixer.SetInputWeight(i, a);
                else _mixer.SetInputWeight(i, _poolFadeStartWeight[i] * (1f - t));
            }
            if (t >= 1f)
            {
                for (int i = 0; i < MixerSlotCount; i++)
                    if (i != _activeSlot && _pool[i].IsValid()) ReleasePoolSlot(i);
            }
        }

        private void ReleasePoolSlot(int i)
        {
            if (i < 0 || i >= MixerSlotCount || !_pool[i].IsValid()) return;
            _mixer.DisconnectInput(i);
            _pool[i].Destroy();
            _pool[i] = default;
            _poolFadeStartWeight[i] = 0f;
            if (_mixer.IsValid()) _mixer.SetInputWeight(i, 0f);
        }

        private void UpdateCrossfadeAndLoop(float dt)
        {
            if (!_graphInitialized || !_mixer.IsValid()) return;
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt < 0f) dt = 0f;
            TickDirectionalBlend(dt);

            if (_blendProgress < 1f)
            {
                _blendProgress = _blendDuration > 0.001f ? Mathf.Min(1f, _blendProgress + dt / _blendDuration) : 1f;
                ApplyPoolWeights(Mathf.SmoothStep(0f, 1f, _blendProgress));
            }

            // Garante loop continuo em clips de corrida/idle e aplica Curva de Desaceleração Realista em golpes!
            // Loop explícito: a medição na Unity mostrou que "Running" (loopTime=1) CONGELAVA no último quadro dentro
            // do PlayableGraph depois do 1º ciclo (pé parado = 93% de escorregamento). Embrulha o tempo de todo clip cíclico.
            for (int i = 0; i < MixerSlotCount; i++)
            {
                var pl = _pool[i];
                if (!pl.IsValid()) continue;
                var c = pl.GetAnimationClip();
                if (c == null || c.length <= 0.05f) continue;
                bool cyclic = c.isLooping || (i == _activeSlot && IsLoopingLocomotionState(CurrentState));
                if (!cyclic) continue;
                double curTime = pl.GetTime();
                double spd = pl.GetSpeed();
                if (double.IsNaN(curTime) || double.IsInfinity(curTime) || double.IsNaN(spd) || double.IsInfinity(spd))
                {
                    pl.SetTime(0.0);
                    pl.SetSpeed(1.0);
                    continue;
                }
                // Embrulha ANTES de passar do fim (e também abaixo de 0 em ré invertida): SetTime segura o quadro em que é chamado.
                double next = curTime + spd * dt;
                if (next >= c.length)
                {
                    pl.SetTime(next % c.length);
                }
                else if (next < 0.0)
                {
                    double wrapped = next % c.length;
                    if (wrapped < 0.0) wrapped += c.length;
                    pl.SetTime(wrapped);
                }
            }

            var activePlayable = ActivePlayable;
            if (activePlayable.IsValid())
            {
                if (IsLoopingLocomotionState(CurrentState))
                {
                    _swingInertiaCurveActive = false;
                }
                else if (_swingInertiaCurveActive)
                {
                    _swingInertiaElapsed += dt;
                    float t01 = Mathf.Clamp01(_swingInertiaElapsed / Mathf.Max(0.1f, _swingInertiaDuration));
                    float curveMult = EvaluateRealisticSwingVelocityCurve(t01);
                    float dynamicSpeed = Mathf.Clamp(_swingInertiaBaseSpeed * curveMult, 0.32f, 2.5f);
                    if (float.IsNaN(dynamicSpeed) || float.IsInfinity(dynamicSpeed)) dynamicSpeed = 1f;
                    activePlayable.SetSpeed(dynamicSpeed);
                    CurrentPlaybackSpeed = dynamicSpeed;
                    if (t01 >= 1f)
                        _swingInertiaCurveActive = false;
                }
            }
        }
    }
}
