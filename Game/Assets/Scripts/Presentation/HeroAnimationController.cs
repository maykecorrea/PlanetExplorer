using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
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
        AfkDanceFemale
    }

    /// <summary>
    /// Controlador completo de animações 3D e lógica de movimentos do Personagem Principal:
    /// - Conecta todos os arquivos FBX nomeados pelo usuário em Resources/Animations/Hero/
    /// - Seleciona automaticamente a animação certa por estado de locomoção, classe ativa
    ///   (Espadachim, Arqueiro, Monge/Capoeira, Mago Negro, Bio-Mago, Invocador, Soldado),
    ///   interação com fábricas/minas/escadas/montanhas, treino de tropas, esquiva especial,
    ///   cura recebida, revive e comemoração de vitória!
    /// </summary>
    public class HeroAnimationController : MonoBehaviour
    {
        public const float AfkDanceThresholdSeconds = 15.0f;
        public const float MinRunTimeForStopTransition = 0.12f;
        public const float RunStopBlendInSeconds = 0.10f;
        public const float RunStopBlendOutSeconds = 0.22f;
        public const float RunResumeBlendSeconds = 0.10f;

        public static readonly Dictionary<HeroMotionState, string> ClipResourceNames = new Dictionary<HeroMotionState, string>
        {
            // Locomocao & Parada
            { HeroMotionState.IdleOrStop,             "parado" },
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
            { HeroMotionState.CriticalStepBackAttack, "ataquecriticalandaumacasapratras" },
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

            // AFK 3 Segundos
            { HeroMotionState.AfkDanceMale,           "dançaafk3sec" },
            { HeroMotionState.AfkDanceFemale,         "dancafemininaafk3sec" },
        };

        public HeroMotionState CurrentState { get; private set; } = HeroMotionState.IdleOrStop;
        public string CurrentClipName => !string.IsNullOrEmpty(_activeDynamicClipName)
            ? _activeDynamicClipName
            : (ClipResourceNames.TryGetValue(CurrentState, out var n) ? n : "parado");
        public float IdleElapsedSeconds { get; private set; }
        public bool UseFemaleAfkDance { get; set; }
        public bool IsInCombatStance { get; set; }
        public CharacterMotionProfile ActiveProfile { get; private set; }

        private static readonly Dictionary<string, AnimationClip> _sharedClipCache =
            new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<HeroMotionState, AnimationClip> _loadedClips = new Dictionary<HeroMotionState, AnimationClip>();
        private string _activeDynamicClipName;
        private int _comboStepIndex;
        private Animation _legacyAnim;
        private Animator _animator;

        // PlayableGraph para reproduzir clips Humanoid Mixamo com CrossFade suave (Editor + WebGL!)
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private AnimationClipPlayable _slotA;
        private AnimationClipPlayable _slotB;
        private int _activeSlot;
        private float _blendProgress = 1f;
        private float _blendDuration = 0.14f;
        private bool _graphInitialized;

        private float _actionOverrideTimer;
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
            if (!_slotA.IsValid() && !_slotB.IsValid())
                PlayClipForCurrentState(instant: true);
        }

        public AnimationClip GetLoadedClip(HeroMotionState state)
        {
            return _loadedClips.TryGetValue(state, out var clip) ? clip : null;
        }

        public static AnimationClip LoadClipByResourceName(string clipResourceName)
        {
            if (string.IsNullOrEmpty(clipResourceName)) return null;
            if (_sharedClipCache.TryGetValue(clipResourceName, out var cached))
                return cached;

            var clip = LoadFirstClip("Animations/Hero/" + clipResourceName);
            _sharedClipCache[clipResourceName] = clip;
            return clip;
        }

        /// <summary>
        /// Personaliza todos os movimentos do personagem (idle, postura de combate, caminhada, corrida,
        /// combo 3-hits, esquiva, bloqueio, conjuração, vitória e dança AFK) usando seu perfil exclusivo!
        /// </summary>
        public void ApplyProfile(string profileId, bool combatStance = false)
        {
            ActiveProfile = CharacterActionProfileCatalog.GetProfile(profileId);
            IsInCombatStance = combatStance;
            _armBindResolved = false;
            if (ActiveProfile == null) return;

            UseFemaleAfkDance = string.Equals(ActiveProfile.AfkClip, "dancafemininaafk3sec", StringComparison.OrdinalIgnoreCase);
            OverrideStateClip(HeroMotionState.IdleOrStop, combatStance ? ActiveProfile.CombatIdleClip : ActiveProfile.IdleClip);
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
            OverrideStateClip(HeroMotionState.AfkDanceMale, ActiveProfile.AfkClip);
            OverrideStateClip(HeroMotionState.AfkDanceFemale, ActiveProfile.AfkClip);
            OverrideStateClip(HeroMotionState.ReceiveDamage, ActiveProfile.HitClip);
            OverrideStateClip(HeroMotionState.Dying, ActiveProfile.DeathClip);

            if (_graphInitialized)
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
            var spec = CharacterActionProfileCatalog.GetSkillChoreography(skillId);
            if (spec == null)
            {
                TriggerActionById(skillId, fallbackDuration);
                return;
            }

            // Para golpe básico, alterna os 3 hits do combo personalizado da classe/herói!
            string clipName = spec.AnimationClip;
            if (string.Equals(skillId, "skill_basic_strike", StringComparison.OrdinalIgnoreCase) && ActiveProfile != null)
            {
                _comboStepIndex = (_comboStepIndex + 1) % 3;
                clipName = _comboStepIndex == 0 ? ActiveProfile.Attack1Clip
                    : (_comboStepIndex == 1 ? ActiveProfile.Attack2Clip : ActiveProfile.Attack3Clip);
            }

            var clip = LoadClipByResourceName(clipName);
            float dur = clip != null
                ? Mathf.Clamp(clip.length / Mathf.Max(0.4f, spec.AnimSpeed), 0.55f, 2.2f)
                : fallbackDuration;

            CurrentState = HeroMotionState.MagicCast1;
            _actionOverrideTimer = dur;
            IdleElapsedSeconds = 0f;

            if (clip != null)
            {
                _activeDynamicClipName = clipName;
                PlaySpecificClip(clip, spec.AnimSpeed, instant: false, loop: false, blendSeconds: 0.10f);
            }
            else
            {
                _activeDynamicClipName = null;
                TriggerActionAnimation(ResolveActionMotionState(skillId), dur);
            }

            // Gira suavemente para olhar o alvo da magia
            Vector3 look = targetWorldPos - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);

            // Dispara o Art Effect 3D exclusivo dessa magia no momento exato do impacto!
            AetherMagicArtEffect3DController.PlaySkillEffect(spec, transform.position, targetWorldPos, this);
        }

        private void OnDestroy()
        {
            if (_graph.IsValid())
                _graph.Destroy();
        }

        private void Update()
        {
            UpdateCrossfadeAndLoop(Time.deltaTime);

            // Em combate tático, unidades não chamam UpdateLocomotion() todo frame;
            // devolve suavemente para a postura de combate após finalizar uma magia/habilidade.
            if (IsInCombatStance && _actionOverrideTimer > 0f)
            {
                _actionOverrideTimer -= Time.deltaTime;
                if (_actionOverrideTimer <= 0f)
                {
                    _actionOverrideTimer = 0f;
                    CurrentState = HeroMotionState.IdleOrStop;
                    PlayClipForCurrentState(instant: false, previousState: HeroMotionState.MagicCast1);
                }
            }
        }

        private void LateUpdate()
        {
            StabilizeAnkleTwistDuringLocomotion();
            StabilizeSculptedSleeveForearms();
        }

        private void ResolveArmBindRotationsIfNeeded()
        {
            if (_armBindResolved || _animator == null) return;
            _armBindResolved = true;

            string rootName = gameObject.name.ToLowerInvariant();
            string profId = ActiveProfile != null && !string.IsNullOrEmpty(ActiveProfile.ProfileId)
                ? ActiveProfile.ProfileId.ToLowerInvariant()
                : "";
            string modelPath = ActiveProfile != null && !string.IsNullOrEmpty(ActiveProfile.ModelResourcePath)
                ? ActiveProfile.ModelResourcePath.ToLowerInvariant()
                : "";

            // O modelo 3D do Príncipe de ANU (Hero_Male_Base) possui mangas cerimoniais longas pendentes
            // com antebraços esculpidos emergindo pela abertura frontal; limitar a deflexão do cotovelo/punho
            // a partir da pose esculpida impede 100% que clips Mixamo torçam as mãos para dentro das mangas!
            _hasSculptedSleeveForearms = rootName.Contains("hero_male_base")
                                      || profId.Contains("prince_anu")
                                      || modelPath.Contains("hero_male_base")
                                      || (_leftForeArmBone != null && transform.Find("Armature/mixamorig:Hips/mixamorig:Spine/mixamorig:Spine1/mixamorig:Spine2/mixamorig:Neck/mixamorig:Head/Dread_01_01") != null);

            CacheBindPoseArmRotations();
        }

        private void StabilizeSculptedSleeveForearms()
        {
            if (!_armBindResolved) ResolveArmBindRotationsIfNeeded();
            if (!_hasSculptedSleeveForearms) return;

            if (_leftForeArmBone != null)
                _leftForeArmBone.localRotation = Quaternion.RotateTowards(_leftForeArmBindRot, _leftForeArmBone.localRotation, 24f);
            if (_rightForeArmBone != null)
                _rightForeArmBone.localRotation = Quaternion.RotateTowards(_rightForeArmBindRot, _rightForeArmBone.localRotation, 24f);
            if (_leftHandBone != null)
                _leftHandBone.localRotation = Quaternion.RotateTowards(_leftHandBindRot, _leftHandBone.localRotation, 16f);
            if (_rightHandBone != null)
                _rightHandBone.localRotation = Quaternion.RotateTowards(_rightHandBindRot, _rightHandBone.localRotation, 16f);
        }

        private void StabilizeAnkleTwistDuringLocomotion()
        {
            if (_animator == null) return;
            if (CurrentState != HeroMotionState.RunForward &&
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
                    _loadedClips[kv.Key] = clip;
            }
        }

        private static AnimationClip LoadFirstClip(string resourcePath)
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

            _graph = PlayableGraph.Create("HeroAnim_" + GetInstanceID());
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            _mixer = AnimationMixerPlayable.Create(_graph, 2);

            var output = AnimationPlayableOutput.Create(_graph, "HeroAnimOut", _animator);
            output.SetSourcePlayable(_mixer);
            _graph.Play();
            _graphInitialized = true;
        }

        private static bool IsLoopingLocomotionState(HeroMotionState st)
        {
            return st == HeroMotionState.IdleOrStop ||
                   st == HeroMotionState.HeroWalk1 ||
                   st == HeroMotionState.RunForward ||
                   st == HeroMotionState.RunBackward ||
                   st == HeroMotionState.StrafeSide ||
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
                if (idleSeconds >= AfkDanceThresholdSeconds)
                    return isFemale ? HeroMotionState.AfkDanceFemale : HeroMotionState.AfkDanceMale;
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
            _activeDynamicClipName = null;
            CurrentState = actionState;
            _actionOverrideTimer = Mathf.Max(0.25f, durationSeconds);
            IdleElapsedSeconds = 0f;
            PlayClipForCurrentState();
        }

        public void TriggerActionById(string actionOrSkillId, float durationSeconds = 1.15f)
        {
            if (!string.IsNullOrEmpty(actionOrSkillId) &&
                CharacterActionProfileCatalog.AllSkillChoreographies.TryGetValue(actionOrSkillId, out var spec))
            {
                var clip = LoadClipByResourceName(spec.AnimationClip);
                if (clip != null)
                {
                    float dur = Mathf.Clamp(clip.length / Mathf.Max(0.4f, spec.AnimSpeed), 0.55f, 2.1f);
                    CurrentState = HeroMotionState.MagicCast1;
                    _actionOverrideTimer = dur;
                    IdleElapsedSeconds = 0f;
                    _activeDynamicClipName = spec.AnimationClip;
                    PlaySpecificClip(clip, spec.AnimSpeed, instant: false, loop: false, blendSeconds: 0.10f);
                    return;
                }
            }
            TriggerActionAnimation(ResolveActionMotionState(actionOrSkillId), durationSeconds);
        }

        public void UpdateLocomotion(float rawInputX, float rawInputZ, float currentSurfaceY, float dt, bool isWalkMode = false)
        {
            float deltaY = 0f;
            if (_hasLastSurfaceY)
                deltaY = currentSurfaceY - _lastSurfaceY;
            _lastSurfaceY = currentSurfaceY;
            _hasLastSurfaceY = true;

            if (_actionOverrideTimer > 0f)
            {
                _actionOverrideTimer -= dt;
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
                next = EvaluateLocomotionState(rawInputX, rawInputZ, effectiveDeltaY, 0f, UseFemaleAfkDance, isWalkMode, true);
                if (next == HeroMotionState.RunForward)
                    _runActiveSeconds += dt;
                else
                    _runActiveSeconds = 0f;
            }
            else if (Mathf.Abs(effectiveDeltaY) > 0.15f)
            {
                _isPlayingRunStop = false;
                _runStopRemainingSeconds = 0f;
                _runActiveSeconds = 0f;
                IdleElapsedSeconds = 0f;
                next = EvaluateLocomotionState(0f, 0f, effectiveDeltaY, 0f, UseFemaleAfkDance, false, true);
            }
            else if (CurrentState == HeroMotionState.RunForward &&
                     _runActiveSeconds >= MinRunTimeForStopTransition &&
                     _loadedClips.TryGetValue(HeroMotionState.RunStopTransition, out var stopClip) &&
                     stopClip != null)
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
                    next = HeroMotionState.IdleOrStop;
                }
            }
            else
            {
                _runActiveSeconds = 0f;
                IdleElapsedSeconds += dt;
                next = EvaluateLocomotionState(0f, 0f, 0f, IdleElapsedSeconds, UseFemaleAfkDance, false, true);
            }

            if (next != CurrentState)
            {
                HeroMotionState prev = CurrentState;
                CurrentState = next;
                PlayClipForCurrentState(instant: false, previousState: prev);
            }
        }

        private float ResolveBlendDuration(HeroMotionState fromState, HeroMotionState toState)
        {
            if (toState == HeroMotionState.RunStopTransition)
                return RunStopBlendInSeconds;
            if (fromState == HeroMotionState.RunStopTransition && toState == HeroMotionState.IdleOrStop)
                return RunStopBlendOutSeconds;
            if (toState == HeroMotionState.RunForward)
                return RunResumeBlendSeconds;
            return 0.14f;
        }

        private void PlayClipForCurrentState(bool instant = false, HeroMotionState previousState = HeroMotionState.IdleOrStop)
        {
            _activeDynamicClipName = null;
            if (!_loadedClips.TryGetValue(CurrentState, out var clip) || clip == null)
                return;

            float blend = instant ? 0f : ResolveBlendDuration(previousState, CurrentState);
            PlaySpecificClip(clip, 1.0f, instant, IsLoopingLocomotionState(CurrentState), blend);
        }

        public void PlaySpecificClip(AnimationClip clip, float speed = 1.0f, bool instant = false, bool loop = false, float blendSeconds = 0.14f)
        {
            if (clip == null) return;

            if (_animator != null)
            {
                if (!_graphInitialized) InitializePlayableGraph();
                if (_graphInitialized && _mixer.IsValid())
                {
                    int prevSlot = _activeSlot;
                    int nextSlot = _activeSlot == 0 ? 1 : 0;
                    if (nextSlot == 0 && _slotA.IsValid())
                    {
                        _mixer.DisconnectInput(0);
                        _slotA.Destroy();
                    }
                    else if (nextSlot == 1 && _slotB.IsValid())
                    {
                        _mixer.DisconnectInput(1);
                        _slotB.Destroy();
                    }

                    var newPlayable = AnimationClipPlayable.Create(_graph, clip);
                    newPlayable.SetApplyFootIK(loop);
                    newPlayable.SetSpeed(Mathf.Clamp(speed, 0.25f, 2.5f));
                    newPlayable.SetTime(0);
                    _mixer.ConnectInput(nextSlot, newPlayable, 0);

                    if (nextSlot == 0) _slotA = newPlayable;
                    else _slotB = newPlayable;

                    _activeSlot = nextSlot;
                    bool hasPrevPlayable = prevSlot == 0 ? _slotA.IsValid() : _slotB.IsValid();
                    bool doInstant = instant || !hasPrevPlayable;
                    _blendDuration = doInstant ? 0f : Mathf.Max(0.02f, blendSeconds);
                    _blendProgress = doInstant ? 1f : 0f;

                    if (doInstant)
                    {
                        _mixer.SetInputWeight(_activeSlot, 1f);
                        _mixer.SetInputWeight(prevSlot, 0f);
                    }
                    else
                    {
                        // Define peso inicial imediatamente no mesmo frame (evita 1 frame de pop!)
                        _mixer.SetInputWeight(_activeSlot, 0f);
                        _mixer.SetInputWeight(prevSlot, 1f);
                    }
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

        private void UpdateCrossfadeAndLoop(float dt)
        {
            if (!_graphInitialized || !_mixer.IsValid()) return;

            if (_blendProgress < 1f)
            {
                _blendProgress = _blendDuration > 0.001f ? Mathf.Min(1f, _blendProgress + dt / _blendDuration) : 1f;
                float smoothWeight = Mathf.SmoothStep(0f, 1f, _blendProgress);
                int otherSlot = _activeSlot == 0 ? 1 : 0;
                _mixer.SetInputWeight(_activeSlot, smoothWeight);
                _mixer.SetInputWeight(otherSlot, 1f - smoothWeight);
            }

            // Garante loop continuo em clips de corrida/idle mesmo se nao estiver marcado loopTime no asset
            var activePlayable = _activeSlot == 0 ? _slotA : _slotB;
            if (activePlayable.IsValid() && IsLoopingLocomotionState(CurrentState))
            {
                var clip = activePlayable.GetAnimationClip();
                if (clip != null && !clip.isLooping && clip.length > 0.05f && activePlayable.GetTime() >= clip.length)
                {
                    activePlayable.SetTime(0);
                }
            }
        }
    }
}
