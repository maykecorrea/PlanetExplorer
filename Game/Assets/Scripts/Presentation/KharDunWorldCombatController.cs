using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Audio;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;
using UnityEngine.UI;

using PlanetDiscover.Presentation.Input;
namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Combate em TEMPO REAL no próprio mapa de Khar-Dûn (Opção A — 27/11/2026, substitui a Arena Paralela):
    /// - Clique no inimigo: herói anda até ele (A* no grid andável) e ataca; segurar o clique continua atacando.
    /// - Clique no chão: anda até o ponto (marcador); WASD cancela o caminho. Segurar no chão = segue o cursor.
    /// - Habilidades 1–8 (slots da barra da classe) + botão direito (slot 2). Relíquia Raízes da Gênese em [X]. R = Poção.
    /// - Inimigos: aggro pelos sentidos FFXI (Visão/Som) ou ao tomar dano → perseguem por rampas → atacam. Nunca desistem (sem leash, sem timeout de aggro); só param se o herói morrer, teleportar ou trocar de cena.
    ///   Alvo = maior inimizade (EnmityTable) entre herói e parceiro.
    /// - Dano = curva documentada (CombatEarlyGameBalanceSystem) × altura (TacticalTerrainRules) × arco Frente/Flanco/Costas.
    /// - Barras de HP aparecem ao tomar dano ou com o mouse em cima; números de dano + impacto visceral.
    /// - Boss Caranguejo Cósmico no próprio Cenário C (câmara do Colosso).
    /// - F9 (só Editor/Development Build): mostra a malha andável — azul = 1 (anda), vermelho = 0 (bloqueado).
    /// Nada aqui altera materiais/texturas da cena.
    /// </summary>
    public sealed partial class KharDunWorldCombatController : MonoBehaviour
    {
        private enum EnemyState { Idle, Chase, Attack, Return, Dying, Dead, Emerging }

        private sealed partial class WorldEnemy
        {
            public string Id;
            public string SocketName;
            public string SpeciesId;
            public string Name;
            public MonsterCombatRank Rank;
            public int Level;
            public int MaxHp;
            public int Hp;
            public int Atk;
            public int Def;
            public Transform T;
            public HeroAnimationController Anim;
            public float FootOffsetY;
            public float GroundY;
            public float Height = 2f;
            public Vector3 Home;
            public EnemyState State;
            public float AttackCd;
            public float AttackRange = 2.75f;
            public float MoveSpeed = 4.8f;
            public float RepathTimer;
            public float SenseTimer;
            public float DyingTimer;
            public float ShowBarTimer;
            public readonly List<NavPoint> Path = new List<NavPoint>();
            public int PathIdx;
            public readonly EnmityTable Enmity = new EnmityTable();
            public bool IsBoss;
            public KharDunCrabBossController Boss;
            // Caranguejo comum (malha estática): animação procedural no pivô (andar de lado, bote, hit, morte)
            public KharDunCrabCreatureAnimator Crab;
            // Lobo Vulcânico / Besta da Crosta (ranged de fogo + habilidade Rajada de Magma)
            public KharDunLavaWolfAnimator Wolf;
            public bool IsRangedFireWolf;
            public float WolfSpecialSkillCd = 3.2f;
            public bool WolfPendingBarrage;
            // Recuo tático do lobo: virar e andar (longe) ou passos de ré (perto) — nunca deslizar parado
            public RetreatStyle WolfRetreat;
            public float WolfRetreatTimer;
            // Prioridade universal de aggro: 1º quem bateu nele (vira na hora!), 2º quem chegou mais próximo (Herói ou Aliado)
            public EnemyPriorityTargetKind LastAttackerKind;
            public float LastAttackerTimer;
            public EnemyPriorityTargetKind AttackTargetKind;
            public Transform LastTargetTransform;
            public float TargetNavCheckTimer;
            public bool CachedHeroNavPath = true;
            public bool CachedPartnerNavPath = true;
            public bool CachedExtraNavPath = true;
            // Golpe sofrido: empurrão restante (m, no chão) e ataque telegrafado em andamento
            public Vector3 Knockback;
            /// <summary>Progresso já aplicado do stagger (curva do clip de reação).</summary>
            public float StaggerProgress;
            public float AttackImpactTimer = -1f;
            public bool AttackOnPartner;
        }

        // ===== Tempo dos golpes (Diablo IV: antecipação curta → impacto → recuperação cancelável) =====
        // O dano sai NO IMPACTO medido do clip (ClipMotionTable), não no clique.
        private const float BasicImpactSeconds = 0.34f;     // golpes 1 e 2 do combo (cadência tática −75% attack speed)
        private const float FinisherImpactSeconds = 0.44f;  // golpe 3 (mais peso)
        private const float SkillImpactSeconds = 0.34f;     // habilidades (próximo do ImpactDelay 0,35 do catálogo)
        private const float EnemyImpactSeconds = 0.45f;     // telegrafado: dá para sair do alcance
        private const float ComboResetSeconds = 0.60f;      // pausa maior que isso recomeça no golpe 1
        private const float HitStopNormal = AttackTimingRules.HeroHitStopSeconds, HitStopFinisher = AttackTimingRules.HeroFinisherHitStopSeconds, HitStopCrit = AttackTimingRules.HeroCritHitStopSeconds; // 45/55/60 ms, só o herói do jogador
        private const float WhiffExtraMeters = 1.0f;        // alvo que saiu do alcance antes do impacto = golpe no ar
        private const float EnemyDodgeExtraMeters = 0.6f;

        private sealed class PendingHit { public float Timer; public Action Apply; }
        private readonly List<PendingHit> _pendingHits = new List<PendingHit>();
        private int _comboStep;
        private float _sinceLastBasic = 99f;
        private bool _bufferedAttack;

        /// <summary>Gancho para VFX/som no instante do impacto do herói: (id da skill ou "basic_N", posição do alvo, crítico).</summary>
        public event Action<string, Vector3, bool> HeroStrikeImpact;
        /// <summary>Hook de VFX: skill de passo teleportou o herói (tag, de, para).</summary>
        public event Action<string, Vector3, Vector3> HeroBlink;

        // Golpe básico base 2,20 s (1,5x base * 0,75x jogador/aliados -> ~1,96 s); aliado usa o mesmo intervalo. Monstro: MonsterAttackRules (0,95 s comum / 1,1 s General, início a início).
        public const float BasicAttackInterval = (2.20f / CombatTuning.BaseAttackSpeedMultiplier) / CombatTuning.PlayerAttackSpeedMultiplier; // -25% attack speed jogador/party (1,47 s -> 1,96 s)
        /// <summary>Intervalo do golpe básico do herói: fórmula única de ataques/s (base (1,5*0,75)/2,2 + Destreza + arma + itens).</summary>
        private float HeroBasicAttackInterval => AttackSpeedRules.IntervalSeconds(Hero);
        private const float PartnerAttackInterval = (2.2f / CombatTuning.BaseAttackSpeedMultiplier) / CombatTuning.PlayerAttackSpeedMultiplier;
        private const float HeroFlinchMinGapSeconds = 1.0f;
        private float _heroFlinchAt = -99f, _partnerFlinchAt = -99f;
        private const float LeashMeters = 22f;
        private const float BossEngageMeters = 16f;
        private const string HeroUnitId = "hero";
        private const string PartnerUnitId = "partner";

        private KharDunSceneRuntimeController _scene;
        private readonly List<WorldEnemy> _enemies = new List<WorldEnemy>();
        private readonly List<SmartTargetCandidate> _smartTargetCandidates = new List<SmartTargetCandidate>(3);
        private WorldEnemy _boss;
        private bool _bossEngaged;
        private float _bossGroundY;

        private WorldEnemy _target;
        private WorldEnemy _hovered;
        public bool HasLiveTarget => _target != null && IsAlive(_target);
        public bool HoveredEnemyThisFrame => _hovered != null && IsAlive(_hovered);
        private bool _hoverInteractable;
        private int _queuedSlot = -1;
        private float _basicCd;
        private float _partnerAttackTimer;
        private bool _clickedEnemyThisFrame;
        private float _heroDeathTimer;
        private bool _deathRewindApplied;
        private int _appliedCurveLevel = -1;
        private JobType _appliedCurveJob;
        private int _appliedCurveMasteredCount = -1;
        private int _appliedPartnerCurveLevel = -1;
        private JobType _appliedPartnerCurveJob;
        private int _appliedPartnerCurveMasteredCount = -1;

        // UI
        private sealed class EnemyDebuffBadgeSlot
        {
            public GameObject Root;
            public Image Bg;
            public Outline Border;
            public RawImage Icon;
            public Text Timer;
        }

        private sealed class EnemyOverheadBarSlot
        {
            public PlanetDiscover.Presentation.UI.StyledEnemyOverheadBar Styled;
            public GameObject Root;
            public Image Bg;
            public Outline Border;
            public Image Fill;
            public Text Name;
            public GameObject DebuffRow;
            public readonly List<EnemyDebuffBadgeSlot> Debuffs = new List<EnemyDebuffBadgeSlot>(EnemyCombatBarRules.MaxOverheadDebuffSlots);
        }

        private Canvas _canvas;
        private readonly List<EnemyOverheadBarSlot> _barPool = new List<EnemyOverheadBarSlot>();
        private readonly List<WorldEnemy> _overheadEnemyScratch = new List<WorldEnemy>(16);
        private readonly List<PlanetDiscover.Presentation.UI.EnemyOverheadLayoutItem> _overheadLayoutScratch =
            new List<PlanetDiscover.Presentation.UI.EnemyOverheadLayoutItem>(16);
        private readonly List<bool> _overheadShowNameScratch = new List<bool>(16);
        private readonly List<bool> _overheadInCombatScratch = new List<bool>(16);
        private readonly List<bool> _overheadHoveredScratch = new List<bool>(16);
        private readonly List<PlanetDiscover.Presentation.UI.EnemyBarRank> _overheadRankScratch =
            new List<PlanetDiscover.Presentation.UI.EnemyBarRank>(16);
        private CombatTargetHeaderHud _targetHeader;
        private WorldEnemy _headerShownEnemy;
        private Image _bossBarFill;
        private Text _bossBarText;
        private GameObject _bossBarRoot;
        private GameObject _bossDebuffRow;
        private Text _bossDebuffSummary;
        private readonly List<EnemyDebuffBadgeSlot> _bossDebuffSlots = new List<EnemyDebuffBadgeSlot>(EnemyCombatBarRules.MaxHeaderDebuffSlots);
        private readonly List<ActiveStatusEffect> _uiStatusScratch = new List<ActiveStatusEffect>(EnemyCombatBarRules.MaxHeaderDebuffSlots);

        public static bool IsEpicBossBarVisible { get; private set; }
        public static float ActiveEpicBossBarBottomReferenceY { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticEpicBossBarState()
        {
            IsEpicBossBarVisible = false;
            ActiveEpicBossBarBottomReferenceY = 0f;
        }
        private LineRenderer _hoverRing;
        private LineRenderer _targetRing;
        private LineRenderer _targetHalo; // brilho suave largo sob o anel fino do alvo (visual encantado)
        private readonly NearestTargetCycler _targetCycler = new NearestTargetCycler();
        private readonly List<TargetCandidate> _targetCandidates = new List<TargetCandidate>(48);
        private static readonly Color TargetRingNormal = new Color(1f, 0.84f, 0.50f, 0.92f);
        private static readonly Color TargetRingElite = new Color(0.80f, 0.56f, 1f, 0.95f);
        private static readonly Color TargetRingBoss = new Color(1f, 0.42f, 0.36f, 0.95f);
        private LineRenderer _clickMarker;
        private float _clickMarkerTimer;
        private Vector3 _clickMarkerPos;
        private static Material _lineMat;
        private static Sprite _whiteSprite;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private GameObject _navOverlay;
#endif

        public int AliveEnemyCount { get { int n = 0; foreach (var e in _enemies) if (IsAlive(e)) n++; return n; } }
        public bool IsBossActive => _boss != null && IsAlive(_boss);

        private GameSession Session => _scene != null ? _scene.Session : null;
        private WalkGridNavGraph Nav => _scene != null ? _scene.NavGraph : null;
        private CombatUnitState Hero => Session?.PlayerSquad != null && Session.PlayerSquad.Count > 0 ? Session.PlayerSquad[0] : null;
        private CombatUnitState PartnerUnit =>
            _scene != null && _scene.PartnerTransform != null && _scene.PartnerTransform.gameObject.activeInHierarchy
                ? _scene.GetActiveUnitForActor(_scene.PartnerTransform)
                : null;

        private System.Func<int, bool> _hotbarCaster;

        private float _bossPostStunImmunitySeconds;
        private float _heroBossStunLockRemaining;
        private float _skillBlockToastCd;

        private void ToastSkillBlocked(string msg)
        {
            if (string.IsNullOrEmpty(msg) || _scene == null || _skillBlockToastCd > 0f) return;
            _skillBlockToastCd = 0.85f;
            _scene.Toast(msg);
        }

        private bool IsHeroCurrentlyStunned()
        {
            var h = Hero;
            return _heroBossStunLockRemaining > 0f
                || (h != null && MapStatusRules.Has(h.Statuses, StatusEffectType.Stun));
        }

        /// <summary>
        /// Clique num slot da barra = mesma ação da tecla de atalho (TryUseSlot: nível/skill aprendida, silêncio,
        /// MP, recarga, alvo). Durante travas curtas (esquiva/canal/stun), entra no buffer ou avisa o motivo.
        /// </summary>
        public bool TryCastHotbarSlot(int slotIndex)
        {
            if (_scene == null || Hero == null || _heroDeathTimer > 0f) return false;
            if (slotIndex < 0 || slotIndex >= PlanetDiscover.Core.Combat.ClassSkillBarAndCooldownSystem.MaxBarSlots) return false;
            if (_scene.HeroInputLockSeconds > 0f)
            {
                _fluidBuffer.Queue(BufferedCombatActionKind.SkillSlot, slotIndex);
                if (IsHeroCurrentlyStunned()) ToastSkillBlocked("Atordoado — aguarde liberar!");
                return true;
            }
            TryUseSlot(slotIndex);
            return true;
        }

        public void Bind(KharDunSceneRuntimeController scene)
        {
            _scene = scene;
            if (_hotbarCaster == null) _hotbarCaster = TryCastHotbarSlot;
            PlanetDiscover.Presentation.UI.SkillHotbarInput.Register(_hotbarCaster);
            ApplyDocumentedBalanceCurve(force: true);
            SyncArcanaClassPassives(force: true);
            BuildEnemiesFromSockets();
            SpawnCrabBossIfNeeded();
            if (Application.isPlaying) EnsureUi();
            if (Application.isPlaying) SkillWorldVfx.PrewarmCombatPools(); // DS-11: VFX do combate sem Instantiate no 1º golpe
            if (Application.isPlaying)
            {
                GameCursorTheme.SetSoftwareCursorDesired(true);
                CelestialManaCursorOverlay.Ensure();
            }
        }

        private void OnEnable()
        {
            if (_canvas != null && !_canvas.gameObject.activeSelf)
                _canvas.gameObject.SetActive(true);
            if (_scene != null && _hotbarCaster != null)
                PlanetDiscover.Presentation.UI.SkillHotbarInput.Register(_hotbarCaster);
        }

        private void OnDisable()
        {
            PlanetDiscover.Presentation.UI.SkillHotbarInput.Unregister(_hotbarCaster);
            GameCursorTheme.SetSoftwareCursorDesired(false);
            GameCursorTheme.SetHoverKind(CursorHoverKind.Default);
            HideAllOverheadBars();
            if (_canvas != null) _canvas.gameObject.SetActive(false);
            _targetHeader?.Hide();
            _headerShownEnemy = null;
            ResetStaticEpicBossBarState();
            CancelActiveCastSilently();
            CleanupAllPhysicsDefyingSpells(restoreGround: true);
            ResetClonePathEffectsOnHeroDeath();
            DisposeStrategicMiniBossOverlay();
            if (_scene != null) _scene.HeroStatusMoveMultiplier = 1f;
        }

        private void OnDestroy()
        {
            ResetStaticEpicBossBarState();
            CancelActiveCastSilently();
            CleanupAllPhysicsDefyingSpells(restoreGround: true);
            ResetClonePathEffectsOnHeroDeath();
            DisposeStrategicMiniBossOverlay();
            if (_scene != null) _scene.HeroStatusMoveMultiplier = 1f;
        }

        // ===== Balanceamento (curva documentada: Lv.1 = 32 HP, ~2–3 de dano por golpe em inimigo Lv.1) =====
        private void ApplyDocumentedBalanceCurve(bool force)
        {
            var hero = Hero;
            if (hero != null && (force
                || hero.Level != _appliedCurveLevel
                || hero.ActiveJob != _appliedCurveJob
                || hero.MasteredJobCount != _appliedCurveMasteredCount))
            {
                ApplyCurveTo(hero);
                _appliedCurveLevel = hero.Level;
                _appliedCurveJob = hero.ActiveJob;
                _appliedCurveMasteredCount = hero.MasteredJobCount;
            }
            var partner = Session?.PlayerSquad != null && Session.PlayerSquad.Count > 1 ? Session.PlayerSquad[1] : null;
            if (partner != null && (force
                || partner.Level != _appliedPartnerCurveLevel
                || partner.ActiveJob != _appliedPartnerCurveJob
                || partner.MasteredJobCount != _appliedPartnerCurveMasteredCount))
            {
                ApplyCurveTo(partner);
                _appliedPartnerCurveLevel = partner.Level;
                _appliedPartnerCurveJob = partner.ActiveJob;
                _appliedPartnerCurveMasteredCount = partner.MasteredJobCount;
            }
        }

        public static void ApplyCurveTo(CombatUnitState u)
        {
            if (u == null) return;
            int lv = Math.Max(1, u.Level);
            var curve = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(lv);
            var job = JobCatalog.Get(u.ActiveJob);
            int growthLevels = u.Level - 1; // espelha exatamente CombatUnitState.MaxHp/MaxMp (JobAndProgressionSystem.cs)
            int jobHpGrowth = growthLevels * (job != null ? job.HpGrowth : 0) + u.MasteredJobCount * 10;
            int jobMpGrowth = growthLevels * (job != null ? job.MpGrowth : 0) + u.MasteredJobCount * 4;

            // Define BaseMaxHp/BaseMaxMp diretamente pela curva menos o crescimento de Job/Maestria,
            // com piso seguro (>= 1 HP / >= 0 MP) para nunca gravar base negativa (evita colapso para 0/0 MP ao trocar de Job),
            // preservando 100% dos bônus de Atributos (VIT/INT), Equipamentos, Conjuntos, Comida e Poções
            // sem qualquer deriva em chamadas repetidas (estritamente idempotente).
            u.BaseMaxHp = Math.Max(1, curve.BaseMaxHp - jobHpGrowth);
            u.BaseMaxMp = Math.Max(0, curve.BaseMaxMp - jobMpGrowth);
            u.BaseAtk = curve.BaseAtk;
            u.BaseMag = curve.BaseMag;
            u.BaseDef = curve.BaseDef;
            u.CurrentHp = Mathf.Clamp(u.CurrentHp, 0, u.MaxHp);
            u.CurrentMp = Mathf.Clamp(u.CurrentMp, 0, u.MaxMp);
        }

        private static int ResolveHeroOffenseStat(CombatUnitState hero, ElementType element, bool forceMagicStat = false)
        {
            return WeaponBasicAttackDynamics.ResolveOffenseStat(hero, element, forceMagicStat);
        }

        private static float ResolveHeroCritChance(CombatUnitState hero, RelativeArc arc)
        {
            float baseCrit = arc == RelativeArc.Back ? 0.32f : 0.22f;
            float bonus = hero != null ? Mathf.Max(0f, hero.BonusCritChance) : 0f;
            return Mathf.Clamp(baseCrit + bonus, 0f, 0.85f);
        }

        // ===== Registro de inimigos a partir dos sockets do mapa =====
        private void BuildEnemiesFromSockets()
        {
            _enemies.Clear();
            var socketsRoot = _scene.GetSocketsRoot();
            if (socketsRoot == null) return;

            EnsureCenarioCScarabGeneralSpawned(socketsRoot);
            EnsureCenarioCCrystalBeetleAlphaSpawned(socketsRoot);
            EnsureCenarioACrystalScorpionsSpawned(socketsRoot);
            EnsurePhase1CustomMonstersAndBiomesSpawned(socketsRoot);

            // Candidatos: qualquer visual de inimigo pelo NOME (não só quem tem Animator). O caranguejo de lava
            // (monster_devorador_crosta), o Escaravelho General e o Besouro de Cristal são registrados aqui.
            Transform[] candidates = CollectEnemyVisualCandidates();
            bool anyEnemyColliderConverted = false;
            for (int i = 0; i < candidates.Length; i++)
            {
                if (candidates[i] == null) continue;
                foreach (var tr in candidates[i].GetComponentsInChildren<Transform>(true))
                    if (tr != null && tr.gameObject.isStatic) tr.gameObject.isStatic = false;
                foreach (var col in candidates[i].GetComponentsInChildren<Collider>(true))
                {
                    if (col != null && !col.isTrigger)
                    {
                        col.isTrigger = true;
                        anyEnemyColliderConverted = true;
                    }
                }
            }
            if (anyEnemyColliderConverted)
                _scene.RefreshPropNavigationBlocks();
            var used = new HashSet<Transform>();
            foreach (Transform socket in socketsRoot.transform)
            {
                string n = socket.name;
                bool isEncounter = n.StartsWith("Socket_Encounter_");
                bool isMini = n.StartsWith("Socket_MiniBoss_");
                if (!isEncounter && !isMini) continue;
                // Comuns e Generais sempre nascem no load, mesmo com a 1ª derrota gravada (EnemyRespawnRules.AlwaysSpawnOnMapLoad).

                string suggestedAsset = _scene.ResolveSocketAssetId(n);
                bool isCrystalBeetleSocket = KharDunCrabRules.IsCrystalBeetleAlphaSocketOrSpecies(n)
                                             || KharDunCrabRules.IsCrystalBeetleBroodSocketOrSpecies(n)
                                             || KharDunCrabRules.IsCrystalBeetleName(suggestedAsset);
                bool isScarabSocket = !isCrystalBeetleSocket && (string.Equals(n, KharDunCrabRules.ScarabGeneralSocketName, StringComparison.OrdinalIgnoreCase)
                                      || n.IndexOf("Scarab", StringComparison.OrdinalIgnoreCase) >= 0);
                Transform visual = isCrystalBeetleSocket
                    ? FindMatchingCrystalBeetleVisual(socket.position, candidates, used, n)
                    : (isScarabSocket
                        ? FindMatchingScarabVisual(socket.position, candidates, used)
                        : FindNearestEnemyVisual(socket.position, candidates, used));
                if (visual == null) continue;
                used.Add(visual);

                _scene.ResolveSocketEnemy(n, out string species, out string display, out int level, out MonsterCombatRank rank);

                KharDunCrabCreatureAnimator crab = null;
                KharDunLavaWolfAnimator wolf = null;
                KharDunCustomMonsterAnimator customAnim = null;
                MonsterCombatProfile customProfile = null;
                bool isCrystalBeetleAlpha = KharDunCrabRules.IsCrystalBeetleAlphaSocketOrSpecies(n)
                                            || KharDunCrabRules.IsCrystalBeetleAlphaSocketOrSpecies(species);
                bool isCrystalBeetleBrood = !isCrystalBeetleAlpha
                                            && (KharDunCrabRules.IsCrystalBeetleBroodSocketOrSpecies(n)
                                                || KharDunCrabRules.IsCrystalBeetleBroodSocketOrSpecies(species));
                bool isCrystalBeetle = isCrystalBeetleAlpha
                                       || isCrystalBeetleBrood
                                       || KharDunCrabRules.IsCrystalBeetleName(visual.name)
                                       || KharDunCrabRules.IsCrystalBeetleName(species);
                bool hasCustomProfile = !isCrystalBeetle
                                        && (MonsterSkillCatalog.TryGetProfile(suggestedAsset, out customProfile)
                                            || MonsterSkillCatalog.TryGetProfile(species, out customProfile)
                                            || MonsterSkillCatalog.TryGetProfile(visual.name, out customProfile));
                bool isCrystalScorpion = !isCrystalBeetle && !hasCustomProfile
                                         && (KharDunCrabRules.IsCrystalScorpionName(visual.name)
                                             || KharDunCrabRules.IsCrystalScorpionName(species)
                                             || KharDunCrabRules.IsCrystalScorpionName(suggestedAsset));
                bool isScarabGeneral = !isCrystalBeetle && !hasCustomProfile && !isCrystalScorpion && (KharDunCrabRules.IsScarabGeneralName(visual.name) || KharDunCrabRules.IsScarabGeneralName(species));
                bool isCommonCrab = !isCrystalBeetle && !hasCustomProfile && !isCrystalScorpion && !isScarabGeneral && KharDunCrabRules.IsCommonCrabName(visual.name);
                if (hasCustomProfile && customProfile != null)
                {
                    KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(visual.gameObject, customProfile.ModelResourcePath);
                    customAnim = KharDunCustomMonsterAnimator.Attach(visual, customProfile);
                    if (customAnim != null) { visual = customAnim.transform; used.Add(visual); }
                }
                else if (isCrystalBeetle)
                {
                    string beetleResPath = "Models/KharDun/" + KharDunCrabRules.CrystalBeetleAssetId;
                    KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(visual.gameObject, beetleResPath);
                    crab = KharDunCrabCreatureAnimator.Attach(visual, beetleResPath, walkForward: true);
                    if (crab != null) { visual = crab.transform; used.Add(visual); }
                }
                else if (isCrystalScorpion)
                {
                    string scorpResPath = "Models/KharDun/" + KharDunCrabRules.CrystalScorpionAssetId;
                    KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(visual.gameObject, scorpResPath);
                    crab = KharDunCrabCreatureAnimator.Attach(visual, scorpResPath, walkForward: true);
                    if (crab != null) { visual = crab.transform; used.Add(visual); }
                }
                else if (isScarabGeneral)
                {
                    string scarabResPath = "Models/KharDun/" + KharDunCrabRules.ScarabGeneralAssetId;
                    KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(visual.gameObject, scarabResPath);
                    crab = KharDunCrabCreatureAnimator.Attach(visual, scarabResPath, walkForward: true);
                    if (crab != null) { visual = crab.transform; used.Add(visual); }
                }
                else if (isCommonCrab)
                {
                    KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(visual.gameObject, "Models/KharDun/" + KharDunCrabRules.CommonCrabAssetId);
                    crab = KharDunCrabCreatureAnimator.Attach(visual);
                    if (crab != null) { visual = crab.transform; used.Add(visual); }
                }

                bool isLavaWolf = !hasCustomProfile && !isCrystalBeetle && !isCrystalScorpion && !isCommonCrab && !isScarabGeneral && (KharDunLavaWolfRules.IsLavaWolfName(visual.name) || KharDunLavaWolfRules.IsLavaWolfName(species));
                if (isLavaWolf)
                {
                    KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(visual.gameObject, "Models/KharDun/" + KharDunLavaWolfRules.WolfAssetId);
                    wolf = KharDunLavaWolfAnimator.Attach(visual);
                    if (wolf != null) { visual = wolf.transform; used.Add(visual); }
                }
                var baseEnemy = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(level, false, display);
                var prof = CombatEarlyGameBalanceSystem.GetRankCombatProfile(rank);
                float broodHpMul = isCrystalBeetleBrood ? KharDunCrabRules.CrystalBeetleBroodHpMultiplier : 1f;
                float broodAtkMul = isCrystalBeetleBrood ? KharDunCrabRules.CrystalBeetleBroodAtkMultiplier : 1f;
                float broodDefMul = isCrystalBeetleBrood ? KharDunCrabRules.CrystalBeetleBroodDefMultiplier : 1f;

                var e = new WorldEnemy
                {
                    Id = "enemy_" + n,
                    SocketName = n,
                    SpeciesId = species,
                    Name = display,
                    Rank = rank,
                    Level = level,
                    MaxHp = Mathf.Max(1, Mathf.RoundToInt(baseEnemy.BaseMaxHp * prof.HpMultiplier * broodHpMul)),
                    Atk = Mathf.Max(1, Mathf.RoundToInt(baseEnemy.BaseAtk * prof.AtkMultiplier * broodAtkMul)),
                    Def = Mathf.Max(0, Mathf.RoundToInt(baseEnemy.BaseDef * prof.DefMultiplier * broodDefMul)),
                    T = visual,
                    Anim = (crab != null || wolf != null || customAnim != null) ? null : (visual.GetComponent<HeroAnimationController>() ?? visual.GetComponentInParent<HeroAnimationController>()),
                    Crab = crab,
                    Wolf = wolf,
                    CustomAnim = customAnim,
                    IsRangedFireWolf = isLavaWolf,
                    WolfSpecialSkillCd = 3.2f,
                    Home = visual.position,
                    State = EnemyState.Idle,
                    AttackRange = isLavaWolf
                        ? KharDunLavaWolfRules.FireSpitAttackRangeMeters
                        : (isCrystalBeetleAlpha
                            ? 3.85f
                            : (isCrystalBeetleBrood
                                ? 2.05f
                                : (rank == MonsterCombatRank.General ? 3.35f : 2.75f))),
                    MoveSpeed = isLavaWolf
                        ? KharDunLavaWolfRules.MoveSpeedMetersPerSecond
                        : (isCrystalBeetleAlpha
                            ? KharDunCrabRules.CrystalBeetleAlphaMoveSpeed
                            : (isCrystalBeetleBrood
                                ? KharDunCrabRules.CrystalBeetleBroodMoveSpeed
                                : (isCrystalBeetle
                                    ? KharDunCrabRules.CrystalBeetleMoveSpeed
                                    : (isCrystalScorpion
                                        ? KharDunCrabRules.CrystalScorpionMoveSpeed
                                        : (isScarabGeneral
                                            ? KharDunCrabRules.ScarabGeneralMoveSpeed
                                            : KharDunCrabRules.EnemyMoveSpeed(isCommonCrab, rank == MonsterCombatRank.General)))))),
                    AttackCd = MonsterAttackRules.FirstAttackDelaySeconds
                };
                if (isCrystalBeetleAlpha) e.Radius = 1.45f;
                else if (isCrystalBeetleBrood) e.Radius = KharDunCrabRules.CrystalBeetleBroodRadiusMeters;
                else if (isCrystalBeetle) e.Radius = 0.78f;
                else if (isCrystalScorpion) e.Radius = 0.72f;
                else if (customProfile != null) e.Radius = customProfile.IsGeneral ? 1.35f : 0.72f;
                else if (isScarabGeneral) e.Radius = 1.10f;
                else if (isCommonCrab) e.Radius = 0.78f;
                else if (rank == MonsterCombatRank.General) e.Radius = 0.70f;
                e.Hp = e.MaxHp;
                MonsterEmberGlow.AttachIfSupported(visual, species); // Colosso: ranhuras + coração pulsando e luz no peito (t535u)
                var customAnimRef = e.CustomAnim ?? visual.GetComponent<KharDunCustomMonsterAnimator>() ?? visual.GetComponentInParent<KharDunCustomMonsterAnimator>();
                if (customAnimRef != null && customAnimRef.HasMeasuredBounds)
                {
                    e.Height = Mathf.Max(isCrystalBeetleBrood ? 0.85f : 1.2f, customAnimRef.MeasuredHeight);
                    e.FootOffsetY = customAnimRef.MeasuredFootOffsetY;
                }
                else if (HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(visual, out Bounds b))
                {
                    e.Height = Mathf.Max(isCrystalBeetleBrood ? 0.85f : 1.2f, b.size.y);
                    e.FootOffsetY = visual.position.y - b.min.y;
                }
                BindCustomMonsterProfile(e, visual.name, species, suggestedAsset);
                GetEnemyBodyCapsule(e, out float spawnR, out float spawnH);
                SnapSpawnToGround(e, visual, spawnR, spawnH, updateHome: true);
                e.GroundY = visual.position.y - e.FootOffsetY;
                e.Crab?.SyncPosition();
                e.CustomAnim?.SyncPosition();
                ArmWorldEnemy(e);
                _enemies.Add(e);
            }
            SpawnStrategicMiniBossesIfCenarioA();
        }

        /// <summary>
        /// Garante que o General Escaravelho Ósseo da Crosta (<c>monster_escaravelho_general</c>) nasça no Loop Superior
        /// da caverna do Cenário C mesmo em cenas já assadas sem o socket no YAML.
        /// </summary>
        private void EnsureCenarioCScarabGeneralSpawned(GameObject socketsRoot)
        {
            if (_scene == null || _scene.SceneKind != KharDunSceneKind.CenarioC_CidadeDoKoorEColosso || socketsRoot == null)
                return;

            var gridC = _scene.GridC;
            var def = gridC?.FindSocket(KharDunCrabRules.ScarabGeneralSocketName);
            int gx = def != null ? def.GridX : (KharDunCenarioCGridData.LegacyOffsetX + 26);
            int gy = def != null ? def.GridY : (KharDunCenarioCGridData.LegacyOffsetY + 9);
            float yaw = def != null ? def.YawDegrees : 135f;
            Vector3 worldPos = new Vector3(
                KharDunCenarioCGridData.GridToWorldX(gx),
                gridC != null ? gridC.GetWorldYAt(gx, gy) : 0.9f,
                KharDunCenarioCGridData.GridToWorldZ(gy));

            Transform scarabSocket = socketsRoot.transform.Find(KharDunCrabRules.ScarabGeneralSocketName);
            if (scarabSocket == null)
            {
                var sockGo = new GameObject(KharDunCrabRules.ScarabGeneralSocketName);
                sockGo.transform.SetParent(socketsRoot.transform, false);
                sockGo.transform.position = worldPos;
                sockGo.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                scarabSocket = sockGo.transform;
            }

            // Só instancia o FBX se ainda não houver visual do Escaravelho próximo a ESTE socket
            bool hasVisual = false;
            Vector2 sock2 = new Vector2(scarabSocket.position.x, scarabSocket.position.z);
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (r == null) continue;
                for (Transform t = r.transform; t != null; t = t.parent)
                {
                    if (KharDunCrabRules.IsScarabGeneralName(t.name))
                    {
                        float d = Vector2.Distance(new Vector2(t.position.x, t.position.z), sock2);
                        if (d < 8.5f)
                        {
                            hasVisual = true;
                            break;
                        }
                    }
                }
                if (hasVisual) break;
            }
            if (hasVisual) return;

            string resPath = "Models/KharDun/" + KharDunCrabRules.ScarabGeneralAssetId;
            var prefab = Resources.Load<GameObject>(resPath);
            if (prefab == null) return;

            var inst = Instantiate(prefab, scarabSocket.position, scarabSocket.rotation);
            inst.name = KharDunCrabRules.ScarabGeneralAssetId;
            KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(inst, resPath);
        }

        /// <summary>
        /// Garante que o Mini-Chefe gigante Besouro de Cristal Alfa (<c>Socket_MiniBoss_C_CrystalBeetleAlpha</c>)
        /// nasça no fundo da caverna do Cenário C antes da Cidadela do Boss mesmo em cenas assadas antigas.
        /// </summary>
        private void EnsureCenarioCCrystalBeetleAlphaSpawned(GameObject socketsRoot)
        {
            if (_scene == null || _scene.SceneKind != KharDunSceneKind.CenarioC_CidadeDoKoorEColosso || socketsRoot == null)
                return;

            var gridC = _scene.GridC;
            var def = gridC?.FindSocket(KharDunCrabRules.CrystalBeetleAlphaSocketName);
            int gx = def != null ? def.GridX : 29;
            int gy = def != null ? def.GridY : 36;
            float yaw = def != null ? def.YawDegrees : 90f;
            Vector3 worldPos = new Vector3(
                KharDunCenarioCGridData.GridToWorldX(gx),
                gridC != null ? gridC.GetWorldYAt(gx, gy) : 0.45f,
                KharDunCenarioCGridData.GridToWorldZ(gy));

            Transform alphaSocket = socketsRoot.transform.Find(KharDunCrabRules.CrystalBeetleAlphaSocketName);
            if (alphaSocket == null)
            {
                var sockGo = new GameObject(KharDunCrabRules.CrystalBeetleAlphaSocketName);
                sockGo.transform.SetParent(socketsRoot.transform, false);
                sockGo.transform.position = worldPos;
                sockGo.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                alphaSocket = sockGo.transform;
            }
            else if (Vector2.Distance(new Vector2(alphaSocket.position.x, alphaSocket.position.z), new Vector2(worldPos.x, worldPos.z)) > 0.25f)
            {
                alphaSocket.position = worldPos;
                alphaSocket.rotation = Quaternion.Euler(0f, yaw, 0f);
            }

            bool hasVisual = false;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (r == null) continue;
                for (Transform t = r.transform; t != null; t = t.parent)
                {
                    if (KharDunCrabRules.IsCrystalBeetleName(t.name)
                        && !KharDunCrabRules.IsCrystalBeetleBroodSocketOrSpecies(t.name)
                        && t.name.IndexOf(KharDunCrabRules.CrystalBeetleAlphaSocketName, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        hasVisual = true;
                        break;
                    }
                }
                if (hasVisual) break;
            }
            if (hasVisual) return;

            string resPath = "Models/KharDun/" + KharDunCrabRules.CrystalBeetleAssetId;
            var prefab = Resources.Load<GameObject>(resPath);
            if (prefab == null) return;

            var inst = Instantiate(prefab, alphaSocket.position, alphaSocket.rotation);
            inst.name = KharDunCrabRules.CrystalBeetleAssetId + "_" + KharDunCrabRules.CrystalBeetleAlphaSocketName;
            KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(inst, resPath);
            HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(inst.transform, KharDunCrabRules.CrystalBeetleAlphaHeightMeters);

            var auraGo = new GameObject("CrystalBeetleAlphaAuraLight");
            auraGo.transform.SetParent(inst.transform, false);
            auraGo.transform.localPosition = new Vector3(0f, 1.35f, 0.25f);
            var auraLight = auraGo.AddComponent<Light>();
            auraLight.type = LightType.Point;
            auraLight.color = new Color(0.78f, 0.36f, 1.00f);
            auraLight.intensity = 4.2f;
            auraLight.range = 8.5f;
            auraLight.shadows = LightShadows.None;
        }

        /// <summary>
        /// Garante que os sockets de Escorpião de Cristal das Dunas (<c>monster_escorpiao_cristal</c>) na área externa
        /// da 1ª fase (Khar-Dûn Cenário A) exibam o modelo 3D real com texturas PBR e escala no chão, mesmo antes de
        /// re-assar a cena no Unity Editor.
        /// </summary>
        private void EnsureCenarioACrystalScorpionsSpawned(GameObject socketsRoot)
        {
            if (_scene == null || _scene.SceneKind != KharDunSceneKind.CenarioA_CrateraDaNave || socketsRoot == null) return;

            string resPath = "Models/KharDun/" + KharDunCrabRules.CrystalScorpionAssetId;
            var prefab = Resources.Load<GameObject>(resPath);
            if (prefab == null) return;

            var existingCandidates = CollectEnemyVisualCandidates();
            foreach (Transform socket in socketsRoot.transform)
            {
                if (socket == null || !socket.name.StartsWith("Socket_Encounter_")) continue;
                string suggested = _scene.ResolveSocketAssetId(socket.name);
                if (!KharDunCrabRules.IsCrystalScorpionName(suggested)) continue;

                Vector2 s2 = new Vector2(socket.position.x, socket.position.z);
                bool alreadyScorpion = false;
                Transform oldVisual = null;
                float oldDist = 3.2f;
                for (int i = 0; i < existingCandidates.Length; i++)
                {
                    var t = existingCandidates[i];
                    if (t == null) continue;
                    float d = Vector2.Distance(new Vector2(t.position.x, t.position.z), s2);
                    if (d < 3.2f && KharDunCrabRules.IsCrystalScorpionName(t.name))
                    {
                        alreadyScorpion = true;
                        break;
                    }
                    if (d < oldDist)
                    {
                        oldDist = d;
                        oldVisual = t;
                    }
                }
                if (alreadyScorpion) continue;

                if (oldVisual != null)
                {
                    oldVisual.gameObject.SetActive(false);
                }

                var inst = Instantiate(prefab, socket.position, socket.rotation);
                inst.name = KharDunCrabRules.CrystalScorpionAssetId + "_" + socket.name;
                KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(inst, resPath);
                HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(inst.transform, KharDunCrabRules.CrystalScorpionHeightMeters);
            }
        }

        private void GetEnemyBodyCapsule(WorldEnemy e, out float bodyR, out float bodyH)
        {
            if (e == null)
            {
                bodyR = CharacterCollisionSweep.DefaultRadius;
                bodyH = CharacterCollisionSweep.DefaultHeight;
                return;
            }

            float rawR;
            if (e.IsBoss)
            {
                rawR = BossCollisionRadius;
            }
            else if (e.Radius > 0.05f && (e.MoveInit || Mathf.Abs(e.Radius - 0.45f) > 0.001f))
            {
                rawR = e.Radius;
            }
            else if (e.Crab != null)
            {
                rawR = e.Rank == MonsterCombatRank.General ? 1.10f : 0.78f;
            }
            else if (e.CustomAnim != null)
            {
                rawR = e.Rank == MonsterCombatRank.General ? 1.35f : 0.72f;
            }
            else
            {
                rawR = e.Rank == MonsterCombatRank.General ? 0.70f : 0.45f;
            }

            if (e.MiniBossSpecies != null && e.MiniBossSpecies.HitRadiusMeters > rawR)
                rawR = e.MiniBossSpecies.HitRadiusMeters;

            bodyR = Mathf.Max(CharacterCollisionSweep.DefaultRadius, rawR);
            float fallbackH = e.IsBoss
                ? BossCollisionHeight
                : (e.MiniBossSpecies != null ? e.MiniBossSpecies.ScaleMeters : CharacterCollisionSweep.DefaultHeight);
            float rawH = e.Height > 0.1f ? e.Height : fallbackH;
            bodyH = Mathf.Max(bodyR * 2f + 0.02f, rawH);
        }

        /// <summary>
        /// Raio real do corpo/alvo para clique, hover, habilidades (AoE/cone/linha/projétil), Investida,
        /// Passo Dimensional e alcance corpo-a-corpo do parceiro.
        /// Cobre Boss (2,2 m), Mini-Bosses Estratégicos (HitRadiusMeters, ex.: Dragão 3C = 1,65 m)
        /// e Generais (1,10–1,45 m conforme arquétipo).
        /// </summary>
        private static float EffectiveTargetBodyRadius(WorldEnemy e)
        {
            if (e == null) return 0f;
            if (e.IsBoss) return BossBodyExtra;
            float r = Mathf.Max(0f, e.Radius);
            if (e.MiniBossSpecies != null && e.MiniBossSpecies.HitRadiusMeters > r)
                r = e.MiniBossSpecies.HitRadiusMeters;
            if (e.IsStrategicMiniBoss && r < 1.35f)
                r = 1.35f;
            else if (e.Rank == MonsterCombatRank.General)
            {
                if (e.CustomAnim != null && r < 1.35f) r = 1.35f;
                else if (e.Crab != null && r < 1.10f) r = 1.10f;
                else if (r < 0.70f) r = 0.70f;
            }
            return r;
        }

        private bool TryFindClearSpawnPosition(
            Transform visual,
            float x,
            float z,
            float refGroundY,
            float bodyR,
            float bodyH,
            out float outX,
            out float outZ,
            out float outGroundY,
            Func<float, float, bool> rejectCandidate = null)
        {
            var nav = Nav;
            Transform hero = _scene != null ? _scene.HeroTransform : null;
            Transform partner = _scene != null ? _scene.PartnerTransform : null;
            Transform extraAlly = _scene != null ? _scene.ExtraAllyTransform : null;

            float vx = x, vz = z;
            if (nav != null && (!nav.WorldToCell(vx, vz, out int scx, out int scy) || !nav.IsWalkable(scx, scy)))
            {
                if (EnemyCrowdSteering.FindNearestWalkableWorld(nav, vx, vz, 6, out float wx, out float wz)
                    && nav.WorldToCell(wx, wz, out int wgx, out int wgy) && nav.IsWalkable(wgx, wgy))
                {
                    vx = wx;
                    vz = wz;
                }
                else if (nav.WorldToCell(vx, vz, out int fx, out int fy) && nav.FindNearestWalkable(fx, fy, 6, out int ncx, out int ncy))
                {
                    vx = nav.CellCenterX(ncx);
                    vz = nav.CellCenterZ(ncy);
                }
            }

            float gridY = nav != null && nav.WorldToCell(vx, vz, out int gcx, out int gcy) ? nav.CellWorldY(gcx, gcy) : refGroundY;
            float gy = HeroRuntimeSpawnAndLocomotion.SampleGroundY(new Vector3(vx, gridY, vz), gridY, visual, hero, 0.6f);
            bool initialWalkable = nav == null || (nav.WorldToCell(vx, vz, out int icx, out int icy) && nav.IsWalkable(icx, icy));
            bool initialRejected = rejectCandidate != null && rejectCandidate(vx, vz);

            float fallbackR = Mathf.Max(CharacterCollisionSweep.DefaultRadius, bodyR);
            float preferredR = fallbackR + 0.15f;
            for (int pass = 0; pass < 2; pass++)
            {
                float probeR = pass == 0 ? preferredR : fallbackR;
                float probeH = Mathf.Max(probeR * 2f + 0.02f, bodyH);

                if (initialWalkable && !initialRejected
                    && !CharacterCollisionSweep.IsBlockedAt(
                        new Vector3(vx, gy, vz), gy, probeR, probeH,
                        CharacterCollisionSweep.DefaultMaxStepUpMeters, visual, hero, partner, extraAlly))
                {
                    outX = vx;
                    outZ = vz;
                    outGroundY = gy;
                    return true;
                }

                for (int ring = 1; ring <= 7; ring++)
                {
                    float rad = ring == 7 ? 8.0f : ring * 1.2f;
                    int angleSteps = ring <= 4 ? 12 : 16;
                    for (int a = 0; a < angleSteps; a++)
                    {
                        float ang = (a / (float)angleSteps) * Mathf.PI * 2f;
                        float cx = vx + Mathf.Cos(ang) * rad;
                        float cz = vz + Mathf.Sin(ang) * rad;
                        if (rejectCandidate != null && rejectCandidate(cx, cz)) continue;
                        if (nav != null && (!nav.WorldToCell(cx, cz, out int cgx, out int cgy)
                            || !nav.IsWalkable(cgx, cgy)
                            || (initialWalkable && !nav.CanMoveWorld(vx, vz, cx, cz))))
                            continue;

                        float cGridY = nav != null && nav.WorldToCell(cx, cz, out int cgx2, out int cgy2) ? nav.CellWorldY(cgx2, cgy2) : gridY;
                        float cGy = HeroRuntimeSpawnAndLocomotion.SampleGroundY(new Vector3(cx, cGridY, cz), cGridY, visual, hero, 0.6f);
                        if (!CharacterCollisionSweep.IsBlockedAt(
                                new Vector3(cx, cGy, cz), cGy, probeR, probeH,
                                CharacterCollisionSweep.DefaultMaxStepUpMeters, visual, hero, partner, extraAlly))
                        {
                            outX = cx;
                            outZ = cz;
                            outGroundY = cGy;
                            return true;
                        }
                    }
                }
            }

            outX = vx;
            outZ = vz;
            outGroundY = gy;
            return false;
        }

        /// <summary>
        /// Mayke t410u: nunca nasce no ar. O FBX assado na cena podia ficar acima do terreno novo (zona A 4x)
        /// e só "caía" no 1º passo. Ancora o pé no chão (grid andável + raycast do terreno + cápsula real do monstro) já no load.
        /// </summary>
        private void SnapSpawnToGround(WorldEnemy e, Transform visual, float radiusOverride = -1f, float heightOverride = -1f, bool updateHome = true)
        {
            if (visual == null) return;
            // Qualquer collider físico no próprio modelo do inimigo/General vira trigger:
            // o bloqueio de corpo é tratado por BodyBlocking/EnemyCrowdSteering e nunca pode
            // prender o próprio General no CharacterCollisionSweep ou no WalkGridPropOccupancy!
            foreach (var col in visual.GetComponentsInChildren<Collider>(true))
                if (col != null && !col.isTrigger) col.isTrigger = true;

            GetEnemyBodyCapsule(e, out float bodyR, out float bodyH);
            if (radiusOverride > 0.05f) bodyR = Mathf.Max(CharacterCollisionSweep.DefaultRadius, radiusOverride);
            if (heightOverride > 0.1f) bodyH = heightOverride;
            bodyH = Mathf.Max(bodyR * 2f + 0.02f, bodyH);

            Vector3 vp = visual.position;
            float footOffsetY = e != null ? e.FootOffsetY : 0f;
            float groundNow = vp.y - footOffsetY;
            bool foundClear = TryFindClearSpawnPosition(visual, vp.x, vp.z, groundNow, bodyR, bodyH, out float outX, out float outZ, out float gy);
            if (!foundClear)
            {
                string label = e != null && !string.IsNullOrEmpty(e.Id) ? e.Id : visual.name;
                Debug.LogWarning($"[KharDunWorldCombatController] Spawn still blocked after 8.0m search for '{label}' at ({outX:F2}, {gy:F2}, {outZ:F2}) (r={bodyR:F2}, h={bodyH:F2}).");
            }

            if (Mathf.Abs(gy - groundNow) <= 0.03f && Mathf.Abs(outX - vp.x) <= 0.01f && Mathf.Abs(outZ - vp.z) <= 0.01f)
            {
                if (e != null)
                {
                    e.GroundY = gy;
                    if (updateHome) e.Home = visual.position;
                }
                return;
            }
            visual.position = new Vector3(outX, gy + footOffsetY, outZ);
            if (e != null)
            {
                e.GroundY = gy;
                if (updateHome) e.Home = visual.position;
                SyncSteerAgent(e);
            }
        }

        /// <summary>Raízes (mais altas na hierarquia) de visuais de inimigo ativos: Animator OU nome de inimigo/caranguejo.</summary>
        private Transform[] CollectEnemyVisualCandidates()
        {
            var set = new HashSet<Transform>();
            foreach (var a in FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (a != null) set.Add(a.transform);
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (r == null) continue;
                // sobe até a raiz com nome de inimigo (instância do FBX ou o wrapper Crab_*)
                Transform top = null;
                for (Transform t = r.transform; t != null; t = t.parent)
                    if (KharDunCrabRules.IsEnemyVisualName(t.name)) top = t;
                if (top != null) set.Add(top);
            }
            var list = new List<Transform>();
            foreach (var t in set)
            {
                if (t == null || !KharDunCrabRules.IsEnemyVisualName(t.name)) continue;
                // pula filhos de outro candidato (fica só a raiz)
                bool nested = false;
                for (Transform p = t.parent; p != null; p = p.parent)
                    if (set.Contains(p) && KharDunCrabRules.IsEnemyVisualName(p.name)) { nested = true; break; }
                if (!nested) list.Add(t);
            }
            return list.ToArray();
        }

        private Transform FindNearestEnemyVisual(Vector3 socketPos, Transform[] candidates, HashSet<Transform> used)
        {
            Transform best = null;
            float bestDist = 2.5f;
            for (int i = 0; i < candidates.Length; i++)
            {
                Transform t = candidates[i];
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                if (_scene.IsHeroOrPartner(t)) continue;
                if (!KharDunCrabRules.IsEnemyVisualName(t.name)) continue;
                if (KharDunCrabRules.IsScarabGeneralName(t.name)) continue;
                if (KharDunCrabRules.IsCrystalBeetleName(t.name)) continue;
                if (t.name.IndexOf(MonsterSkillCatalog.GeneralDragonAssetId, StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (used.Contains(t)) continue;
                float d = Vector2.Distance(new Vector2(t.position.x, t.position.z), new Vector2(socketPos.x, socketPos.z));
                if (d < bestDist) { bestDist = d; best = t; }
            }
            return best;
        }

        private Transform FindMatchingCrystalBeetleVisual(Vector3 socketPos, Transform[] candidates, HashSet<Transform> used, string socketName = null)
        {
            bool expectAlpha = KharDunCrabRules.IsCrystalBeetleAlphaSocketOrSpecies(socketName);
            bool expectBrood = KharDunCrabRules.IsCrystalBeetleBroodSocketOrSpecies(socketName);
            string suffix = !string.IsNullOrEmpty(socketName) ? "_" + socketName : null;

            if (suffix != null)
            {
                for (int i = 0; i < candidates.Length; i++)
                {
                    Transform t = candidates[i];
                    if (t == null || !t.gameObject.activeInHierarchy) continue;
                    if (_scene.IsHeroOrPartner(t)) continue;
                    if (!KharDunCrabRules.IsCrystalBeetleName(t.name)) continue;
                    if (used.Contains(t)) continue;
                    if (t.name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                        return t;
                }
            }

            Transform bestNear = null;
            float bestNearDist = 6.5f;
            Vector2 s2 = new Vector2(socketPos.x, socketPos.z);
            for (int i = 0; i < candidates.Length; i++)
            {
                Transform t = candidates[i];
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                if (_scene.IsHeroOrPartner(t)) continue;
                if (!KharDunCrabRules.IsCrystalBeetleName(t.name)) continue;
                if (used.Contains(t)) continue;
                bool isBroodVis = KharDunCrabRules.IsCrystalBeetleBroodSocketOrSpecies(t.name);
                bool isAlphaVis = KharDunCrabRules.IsCrystalBeetleAlphaSocketOrSpecies(t.name);
                if (expectAlpha && isBroodVis) continue;
                if (expectBrood && isAlphaVis) continue;
                if (!expectAlpha && !expectBrood && (isBroodVis || isAlphaVis)) continue;
                float d = Vector2.Distance(new Vector2(t.position.x, t.position.z), s2);
                if (d < bestNearDist)
                {
                    bestNearDist = d;
                    bestNear = t;
                }
            }
            return bestNear;
        }

        private Transform FindMatchingScarabVisual(Vector3 socketPos, Transform[] candidates, HashSet<Transform> used)
        {
            Transform bestNear = null;
            float bestNearDist = 8.5f;
            Transform bestFallback = null;
            float bestFallbackDist = float.MaxValue;
            Vector2 s2 = new Vector2(socketPos.x, socketPos.z);

            for (int i = 0; i < candidates.Length; i++)
            {
                Transform t = candidates[i];
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                if (_scene.IsHeroOrPartner(t)) continue;
                if (!KharDunCrabRules.IsScarabGeneralName(t.name)) continue;
                if (used.Contains(t)) continue;

                float d = Vector2.Distance(new Vector2(t.position.x, t.position.z), s2);
                if (d < bestNearDist)
                {
                    bestNearDist = d;
                    bestNear = t;
                }
                if (d < bestFallbackDist)
                {
                    bestFallbackDist = d;
                    bestFallback = t;
                }
            }
            return bestNear != null ? bestNear : bestFallback;
        }

        // ===== Boss Caranguejo no mapa (Cenário C) =====
        private void SpawnCrabBossIfNeeded()
        {
            bool isC = _scene.SceneKind == KharDunSceneKind.CenarioC_CidadeDoKoorEColosso;
            bool defeated = isC && _scene.IsColossoAlreadyDefeated;
            var socket = isC ? _scene.FindSocket(KharDunCrabRules.BossSocketName) : null;
            var nav = Nav;

            // O Boss só existe na arena dele. O dresser antigo deixava o FBX do Boss assado na cena como PROP
            // (material de piso, sem controller): se o Boss já foi derrotado, se faltava socket/nav, ou em qualquer
            // outra cena, esse modelo ficava parado, sem barra e sem IA. Agora toda cópia fora dessas regras é desligada.
            if (_boss != null && _boss.T != null && IsAlive(_boss)) return; // já ligado (re-Bind)
            if (!isC || defeated || socket == null || nav == null)
            {
                DisableStrayBossVisuals(null, socket);
                return;
            }

            Vector3 sp = socket.position;
            if (nav.WorldToCell(sp.x, sp.z, out int gx, out int gy) && nav.FindNearestWalkable(gx, gy, 4, out int nx, out int ny))
                sp = new Vector3(nav.CellCenterX(nx), nav.CellWorldY(nx, ny), nav.CellCenterZ(ny));

            // Reaproveita o visual assado SÓ se estiver dentro da arena; qualquer outra cópia é desligada.
            GameObject bossGo = null;
            foreach (var cand in FindBossVisuals())
            {
                Vector3 cp = cand.transform.position;
                if (bossGo == null && KharDunCrabRules.ShouldKeepBossVisual(true, false, true, cp.x, cp.z, socket.position.x, socket.position.z))
                    bossGo = cand;
            }
            DisableStrayBossVisuals(bossGo, socket);

            if (bossGo == null)
            {
                const string path = "Models/KharDun/" + KharDunCrabRules.BossAssetId;
                // Usa sempre o modelo ORIGINAL reconstruído e estanque do Boss (com espadas e carapaça natural AAA).
                var prefab = Resources.Load<GameObject>(path);
                if (prefab == null) return; // sem modelo → não inventa placeholder
                bossGo = Instantiate(prefab, sp, Quaternion.Euler(0f, socket.eulerAngles.y, 0f));
                bossGo.name = KharDunCrabRules.BossObjectName;
                HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(bossGo);
                HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(bossGo.transform, 4.4f);
            }
            else
            {
                // Visual assado pelo dresser: tira o LOD/estático de prop para animar e não sumir.
                var lod = bossGo.GetComponent<LODGroup>();
                if (lod != null) Destroy(lod);
                foreach (var t in bossGo.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
                foreach (var smr in bossGo.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
            }
            KharDunCrabMaterials.ApplyBossMaterial(bossGo); // carapaça PBR (URP Lit) obsidiana + brilho ametista natural

            bool bossClear = TryFindClearSpawnPosition(
                bossGo.transform, sp.x, sp.z, sp.y,
                BossCollisionRadius, BossCollisionHeight,
                out float bossX, out float bossZ, out float bossGy);
            if (!bossClear)
                Debug.LogWarning($"[KharDunWorldCombatController] Boss spawn still blocked after 8.0m search at ({bossX:F2}, {bossGy:F2}, {bossZ:F2}).");
            if (Mathf.Abs(bossX - sp.x) > 0.01f || Mathf.Abs(bossZ - sp.z) > 0.01f)
            {
                sp = new Vector3(bossX, bossGy, bossZ);
                bossGo.transform.position = sp;
            }
            else
            {
                sp = new Vector3(bossX, bossGy, bossZ);
            }

            var brain = CreateBossBrain(sp, bossGo.transform);
            var ctrl = bossGo.GetComponent<KharDunCrabBossController>() ?? bossGo.AddComponent<KharDunCrabBossController>();
            ctrl.Initialize(brain);
            _bossGroundY = ctrl.SampleRealFloorY(sp.x, sp.z);

            _boss = new WorldEnemy
            {
                Id = "boss_colosso",
                SocketName = "Socket_Boss_ColossoSubterraneo",
                SpeciesId = CrabBossCombatBrain.BossSpeciesId,
                Name = CrabBossCombatBrain.LocalizedDisplayName,
                Rank = MonsterCombatRank.UniqueBoss,
                Level = brain.Level,
                MaxHp = brain.MaxHp,
                Hp = brain.CurrentHp,
                Def = brain.DefensePower,
                T = bossGo.transform,
                Home = sp,
                Height = 4.4f,
                IsBoss = true,
                Boss = ctrl,
                State = EnemyState.Idle
            };
        }

        /// <summary>Todos os visuais do Boss caranguejo ativos na cena (pelo nome do FBX/objeto ou pelo controller).</summary>
        private static List<GameObject> FindBossVisuals()
        {
            var list = new List<GameObject>();
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (t == null) continue;
                bool isBoss = t.GetComponent<KharDunCrabBossController>() != null ||
                              (KharDunCrabRules.IsBossCrabName(t.name) && (t.parent == null || !KharDunCrabRules.IsBossCrabName(t.parent.name)));
                if (isBoss && !list.Contains(t.gameObject)) list.Add(t.gameObject);
            }
            return list;
        }

        /// <summary>Desliga toda cópia do Boss que não seja a da luta (prop congelado fora da arena / Boss já derrotado).</summary>
        private void DisableStrayBossVisuals(GameObject keep, Transform arenaSocket)
        {
            foreach (var go in FindBossVisuals())
            {
                if (go == null || go == keep) continue;
                if (_boss != null && _boss.T != null && go == _boss.T.gameObject && IsAlive(_boss)) continue;
                go.SetActive(false);
            }
        }

        /// <summary>Distância mínima do pivô do Boss até a parede/borda da câmara para o corpo nunca invadir rocha ou pisar no vazio.</summary>
        public const float BossArenaWallInsetMeters = 2.0f;
        private const float BossCollisionRadius = 1.15f;
        private const float BossCollisionHeight = 2.8f;

        private CrabBossCombatBrain CreateBossBrain(Vector3 home, Transform bossTransform = null)
        {
            var nav = Nav;
            var brain = new CrabBossCombatBrain(KharDunCenarioCGridData.BossEnemyLevel, home.x, home.z)
            {
                ElevationSampler = (x, z) =>
                {
                    float gy = nav != null && nav.WorldToCell(x, z, out int cx, out int cy) ? nav.CellWorldY(cx, cy) : 0f;
                    return HeroRuntimeSpawnAndLocomotion.SampleGroundY(new Vector3(x, gy, z), gy, bossTransform, null, 1.4f);
                },
                CanMoveCheck = (fx, fz, tx, tz) =>
                {
                    if (nav == null) return true;
                    if (!nav.CanMoveWorld(fx, fz, tx, tz)) return false;
                    // Garante chão sólido sob a pegada das 4 patas (raio 1,15m) para nunca pisar no vazio!
                    if (!nav.WorldToCell(tx, tz, out int cx, out int cy)) return false;
                    float baseY = nav.CellWorldY(cx, cy);
                    const float footR = BossCollisionRadius;
                    for (int i = 0; i < 4; i++)
                    {
                        float ox = i == 0 ? footR : (i == 1 ? -footR : 0f);
                        float oz = i == 2 ? footR : (i == 3 ? -footR : 0f);
                        if (!nav.WorldToCell(tx + ox, tz + oz, out int px, out int py)) return false;
                        if (!nav.IsWalkable(px, py)) return false;
                        if (Mathf.Abs(nav.CellWorldY(px, py) - baseY) > 0.65f) return false;
                    }

                    Transform hero = _scene != null ? _scene.HeroTransform : null;
                    Transform partner = _scene != null ? _scene.PartnerTransform : null;
                    Transform extraAlly = _scene != null ? _scene.ExtraAllyTransform : null;
                    float groundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(new Vector3(tx, baseY, tz), baseY, bossTransform, hero, 1.4f);
                    float dx = tx - fx, dz = tz - fz;
                    float moveDist = Mathf.Sqrt(dx * dx + dz * dz);
                    if (moveDist <= 1e-4f)
                    {
                        return !CharacterCollisionSweep.IsBlockedAt(
                            new Vector3(tx, groundY, tz), groundY,
                            BossCollisionRadius, BossCollisionHeight,
                            CharacterCollisionSweep.DefaultMaxStepUpMeters,
                            bossTransform, hero, partner, extraAlly);
                    }

                    int steps = Mathf.Max(1, Mathf.CeilToInt(moveDist / (BossCollisionRadius * 0.5f)));
                    float curX = fx, curZ = fz;
                    for (int s = 1; s <= steps; s++)
                    {
                        float t = s / (float)steps;
                        float candX = fx + dx * t;
                        float candZ = fz + dz * t;
                        if (CharacterCollisionSweep.IsMoveBlockedBySolid(
                                new Vector3(curX, groundY, curZ),
                                new Vector3(candX, groundY, candZ),
                                groundY,
                                BossCollisionRadius, BossCollisionHeight,
                                CharacterCollisionSweep.DefaultMaxStepUpMeters,
                                bossTransform, hero, partner, extraAlly))
                            return false;
                        curX = candX;
                        curZ = candZ;
                    }
                    return true;
                }
            };
            var grid = _scene != null ? _scene.GridC : KharDunCenarioCGridData.Build();
            if (grid != null)
            {
                grid.GetBossArenaWorldAabb(out float minX, out float minZ, out float maxX, out float maxZ);
                const float inset = BossArenaWallInsetMeters;
                brain.SetArenaBounds(minX + inset, maxX - inset, minZ + inset, maxZ - inset);
            }
            else
            {
                brain.BoundsCenterX = home.x;
                brain.BoundsCenterZ = home.z;
                brain.BoundsHalfExtent = 14f;
            }
            return brain;
        }

        // ===== Loop (chamado pelo KharDunSceneRuntimeController quando nenhum modal está aberto) =====
        public void Tick(float dt)
        {
            if (_scene == null || Session == null || Hero == null)
            {
                HideAllOverheadBars();
                return;
            }
            ApplyDocumentedBalanceCurve(force: false);
            SyncArcanaClassPassives(force: false);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var kbDev = UnityEngine.InputSystem.Keyboard.current;
            if (kbDev != null && kbDev.f9Key.wasPressedThisFrame) ToggleNavOverlay();
#endif

            if (BossBuffWarningModalOverlay.IsAnyOpen)
            {
                HideAllOverheadBars();
                return;
            }

            if (_heroDeathTimer <= 0f && TryTriggerCenarioCMiniBossBuffWarning(HeroPos))
            {
                HideAllOverheadBars();
                return;
            }

            if (_heroDeathTimer > 0f)
            {
                ExitEngagedCombat();
                _heroDeathTimer -= dt;
                if (_heroDeathTimer <= 0f) RespawnAfterDefeat();
                TickEnemies(dt);
                TickPillarWar(dt);
                UpdateHeroCombatReady(dt);
                UpdateUi(dt);
                UpdateGenesisHud();
                return;
            }

            TickHeroCooldownsAndBuffs(dt);
            UpdateHover();
            TickSkillRuntime(dt);
            HandleCombatInput();
            TickAutoAttackToggle(dt);
            TickEngagedCombat(dt);
            TickSafeArea(dt);
            TickPendingHits(dt);
            TickHeroEngage(dt);
            TickPartner(dt);
            TickExtraAllyCombat(dt);
            TickEnemies(dt);
            TickPillarWar(dt);
            TickBoss(dt);
            UpdateHeroCombatReady(dt);
            UpdateUi(dt);
            UpdateGenesisHud();
        }

        private void TickHeroCooldownsAndBuffs(float dt)
        {
            _basicCd = Mathf.Max(0f, _basicCd - dt);
            if (_bossPostStunImmunitySeconds > 0f) _bossPostStunImmunitySeconds = Mathf.Max(0f, _bossPostStunImmunitySeconds - dt);
            if (_heroBossStunLockRemaining > 0f)
            {
                _heroBossStunLockRemaining = Mathf.Max(0f, _heroBossStunLockRemaining - dt);
                var activeHero = Hero;
                if (activeHero == null || !MapStatusRules.Has(activeHero.Statuses, StatusEffectType.Stun))
                {
                    if (_scene != null && _scene.HeroInputLockSeconds > 0f)
                        _scene.HeroInputLockSeconds = Mathf.Max(0f, _scene.HeroInputLockSeconds - _heroBossStunLockRemaining);
                    _heroBossStunLockRemaining = 0f;
                }
            }
            var squad = Session.PlayerSquad;
            for (int s = 0; s < squad.Count; s++)
            {
                var u = squad[s];
                if (u == null) continue;
                u.TickGlobalCooldown(dt);
                if (_heroDeathTimer <= 0f) u.TickPassiveManaRegen(dt);
                if (u.SkillCooldowns == null) continue;
                for (int i = u.SkillCooldowns.Count - 1; i >= 0; i--)
                {
                    u.SkillCooldowns[i].RemainingSeconds -= dt;
                    if (u.SkillCooldowns[i].RemainingSeconds <= 0f) u.SkillCooldowns.RemoveAt(i);
                }
            }
            PotionBuffSystem.TickPotionBuffs(squad, dt);
        }

        // ===== Entrada do jogador =====
        /// <summary>Clique no mundo: movimento exclusivo pelas Setas/WASD (zero clique-para-andar no chão).
        /// Clicar em cima de um inimigo com o botão ESQUERDO ou DIREITO trava e ataca imediatamente.</summary>
        public void HandlePointer(bool chestConsumedClick)
        {
            _clickedEnemyThisFrame = false;
            if (_scene == null || Hero == null || _heroDeathTimer > 0f || _scene.HeroInputLockSeconds > 0f) return;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null || chestConsumedClick) return;
            // Clique no toast da dica (checkbox) não deve atacar.
            if (VitalCrystalHintOverlay.IsPointerOverInteractive()) return;

            bool leftPressed = mouse.leftButton.wasPressedThisFrame;
            bool rightPressed = mouse.rightButton.wasPressedThisFrame;
            if (!leftPressed && !rightPressed) return;
            // Clique que começou na UI (botão "Próximo", ATALHOS, HUD), modal aberto ou clique que
            // acabou de fechar um modal: nada de mirar/atacar no mundo.
            if (UIInputBlocker.IsWorldPointerBlocked) return;

            UpdateHover();
            bool canHitHovered = _hovered != null && IsAlive(_hovered) && IsTargetable(_hovered);
            var intent = AutoCombatRules.ResolveWorldClickIntent(leftPressed, rightPressed, canHitHovered);
            if (intent != WorldPointerClickIntent.None)
            {
                _target = _hovered;
                _queuedSlot = -1;
                _clickedEnemyThisFrame = true;
                _explicitClickedTarget = true;
                _autoHuntChainActive = true; // clicar 1x ou 2x em cima do inimigo aproxima e auto-ataca continuamente até abater!
                _bufferedAttack = true;
                _autoAttackIdleSeconds = AutoAttackToggleRules.ResumeIdleSeconds;
                EnterEngagedCombat(); // t667u/t668u: clicar para bater = combate engajado (raio curto)
                if (intent == WorldPointerClickIntent.AttackEnemyAutoChain)
                {
                    CameraOrbitInput.CancelGesture();
                }
                if (_hovered == _boss) OnBossClicked(); else _bossFocusZone = CrabHitZone.Body; // foco na pinça (Gênese)
            }
        }

        private void HandleCombatInput()
        {
            if (UIInputBlocker.AreGameplayKeysBlocked) return; // modal aberto ou clique recente na UI (não fecha-por-teclado)
            if (_scene.HeroInputLockSeconds > 0f)
            {
                int lockedSlot = SkillHotbarInput.TryReadPressedSlot();
                if (lockedSlot >= 0)
                {
                    _fluidBuffer.Queue(BufferedCombatActionKind.SkillSlot, lockedSlot);
                    if (IsHeroCurrentlyStunned()) ToastSkillBlocked("Atordoado — aguarde liberar!");
                }
                return;
            }
            var mouse = UnityEngine.InputSystem.Mouse.current;
            bool movingWithKeys = DesktopInputRouter.GetMoveVector().sqrMagnitude > 0.01f;
            if (!IsHeroCastingActive && movingWithKeys && !_clickedEnemyThisFrame)
            {
                // Soft-Lock fluido: WASD cancela perseguição automática para esquivar/flanquear livremente,
                // mas preserva o alvo em soft-lock se ainda estiver vivo dentro do alcance de engajamento!
                CancelAutoRetarget();
                _autoHuntChainActive = false;
                _explicitClickedTarget = false;
                if (_target != null)
                {
                    float dist = IsAlive(_target) ? Vector3.Distance(HeroPos, EnemyPos(_target)) : 999f;
                    if (!CombatFluidityRules.ShouldKeepSoftLockWhileMoving(IsAlive(_target), dist, false))
                    {
                        _target = null;
                        _queuedSlot = -1;
                    }
                }
            }

            int slot = SkillHotbarInput.TryReadPressedSlot();
            if (slot >= 0) TryUseSlot(slot);

            if (!IsHeroCastingActive && GameInputBindings.WasPressed(GameInputAction.GenesisRoots)) TryCastGenesisRoots();
            if (DesktopInputRouter.WasCycleNearestTargetPressed()) CycleNearestTarget();

            // Auto-Ataque no [Espaço] (ou botão de ataque do controle): aperta ou segura para travar e encadear ataques contínuos!
            bool attackKeyHeld = DesktopInputRouter.IsPrimaryAttackKeyOrGamepadHeld();
            bool attackKeyPressed = DesktopInputRouter.WasPrimaryAttackPressed() && (mouse == null || !mouse.leftButton.wasPressedThisFrame);
            bool hasLivingTarget = _target != null && IsAlive(_target);
            if (!IsHeroCastingActive && !movingWithKeys && (attackKeyPressed || attackKeyHeld))
            {
                if (attackKeyPressed) EnterEngagedCombat();
                if (ShouldAcquireHoldAttackTarget(attackKeyPressed, attackKeyHeld, hasLivingTarget))
                {
                    float acquireRadius = Mathf.Max(
                        attackKeyHeld ? AutoHuntChainRadiusMeters : AutoAttackTapAcquireRadiusMeters,
                        Mathf.Min(HeroBasicReachMeters() + 0.5f, AutoAttackMaxRangedAcquireMeters));
                    var acquired = FindAutoTarget(HeroPos, acquireRadius, false);
                    if (acquired != null)
                    {
                        _target = acquired;
                        _queuedSlot = -1;
                        _autoHuntChainActive = true;
                    }
                }
                else if (hasLivingTarget && attackKeyPressed)
                {
                    _autoHuntChainActive = true;
                }
            }

            if (DesktopInputRouter.WasUsePotionPressed() && !HudConsumableQuickBar.DidConsumeInputThisFrame)
            {
                var dock = _scene != null ? _scene.RailItemsDock : UnityEngine.Object.FindFirstObjectByType<HudSideItemsDock>();
                if (dock != null)
                {
                    dock.TryUse(0);
                }
                else
                {
                    var bar = UnityEngine.Object.FindFirstObjectByType<HudConsumableQuickBar>();
                    if (bar != null)
                    {
                        if (!bar.TryUse(0) && _scene != null)
                            _scene.Toast("Sem Poção disponível no slot [R].");
                    }
                    else
                    {
                        bool ok = TryUseFallbackHealPotion(out string msg);
                        if (ok) Session?.NotifyWorldPotionUsed(1);
                        if (_scene != null) _scene.Toast(!string.IsNullOrEmpty(msg) ? msg : (ok ? "Poção usada!" : "Sem Poção de Vida no inventário!"));
                    }
                }
            }

            if (DesktopInputRouter.WasUseManaPotionPressed() && !HudConsumableQuickBar.DidConsumeInputThisFrame)
            {
                bool ok = ConsumableAndFoodRules.UseMedicalItem("pot_mana", Hero, Session.MedicalBackpack, Session.Inventory, false, out string msg)
                          || ConsumableAndFoodRules.UseMedicalItem("pot_mana_rare", Hero, Session.MedicalBackpack, Session.Inventory, false, out msg);
                if (ok)
                {
                    Session?.NotifyWorldPotionUsed(1);
                    HudConsumableQuickBar.MarkInputConsumedThisFrame();
                }
                if (_scene != null) _scene.Toast(!string.IsNullOrEmpty(msg) ? msg : "Sem Poção de Mana no inventário!");
            }
        }

        private static readonly string[] HealPotionFallbackIds =
        {
            "pot_heal",
            "pot_heal_t2",
            "pot_heal_high",
            "pot_heal_t3",
            "pot_heal_t4",
            "pot_heal_t5",
            "pot_heal_t6"
        };

        private bool TryUseFallbackHealPotion(out string msg)
        {
            msg = null;
            if (Session == null || Hero == null) return false;
            string lastFailMsg = null;
            for (int i = 0; i < HealPotionFallbackIds.Length; i++)
            {
                string id = HealPotionFallbackIds[i];
                if (HudConsumableQuickBar.CountOf(Session, id) <= 0) continue;
                if (ConsumableAndFoodRules.UseMedicalItem(id, Hero, Session.MedicalBackpack, Session.Inventory, false, out msg))
                    return true;
                if (!string.IsNullOrEmpty(msg))
                {
                    lastFailMsg = msg;
                    if (!msg.StartsWith("Sem ", StringComparison.Ordinal))
                        break;
                }
            }
            msg = !string.IsNullOrEmpty(lastFailMsg) ? lastFailMsg : "Sem Poção de Vida no inventário!";
            return false;
        }

        private void TryUseSlot(int slotIndex)
        {
            var slots = Session.GetActiveHeroSkillBarSlots(Hero);
            if (slotIndex < 0 || slotIndex >= slots.Count) return;
            var s = slots[slotIndex];
            if (!s.HasSkill) { ToastSkillBlocked($"Slot {slotIndex + 1} vazio para a classe atual."); return; }
            if (!s.IsUnlocked) { ToastSkillBlocked(s.LockReasonPt); return; }
            string tacticalBlock = ClassSkillBarAndCooldownSystem.WorldUseBlockReason(s, Session != null ? Session.ActiveLanguage : PlanetDiscover.Core.GameLanguage.BR);
            if (!string.IsNullOrEmpty(tacticalBlock)) { ToastSkillBlocked(tacticalBlock); return; }
            int effMp = EffectiveSkillMpCost(s);
            if (IsHeroCastingActive)
            {
                if (_activeCast != null && _activeCast.RemainingSeconds <= 0.45f && Hero.CurrentMp >= effMp)
                    _fluidBuffer.Queue(BufferedCombatActionKind.SkillSlot, slotIndex);
                else
                    ToastSkillBlocked("Conjurando habilidade...");
                return;
            }
            float cdRem = Hero.GetEffectiveSkillCooldown(s.SkillId);
            if (cdRem > 0.01f)
            {
                // Tolerância de Input Buffer (0.25s): se a skill/GCD está quase pronto, entra na fila fluida!
                if (CombatFluidityRules.IsWithinCooldownQueueTolerance(cdRem) && Hero.CurrentMp >= effMp)
                {
                    _fluidBuffer.Queue(BufferedCombatActionKind.SkillSlot, slotIndex);
                }
                else
                {
                    float ownCd = Hero.GetSkillCooldown(s.SkillId);
                    ToastSkillBlocked(ownCd > 0.01f
                        ? $"{s.DisplayName} em recarga ({ownCd:0.0}s)."
                        : $"Aguarde recarga global ({cdRem:0.0}s).");
                }
                return;
            }
            if (HeroSkillBlockedByStatus(s)) return; // Silence: só o básico (respeita GrantsSilenceImmunity)
            if (Hero.CurrentMp < effMp) { ToastSkillBlocked($"MP insuficiente para {s.DisplayName}!"); return; }

            if (GenesisRootsSkill.IsSkillId(s.SkillId))
            {
                EnterEngagedCombat();
                TryCastGenesisRoots();
                return;
            }

            if (IsSelfOrGroundPhysicsSpell(s.SkillId))
            {
                var haPhys = _scene.HeroAnimator;
                bool canCancelBasicPhys = haPhys != null && CombatFluidityRules.CanSkillCancelBasicRecovery(
                    haPhys.IsTimedActionActive,
                    !string.IsNullOrEmpty(haPhys.CurrentTimedActionTag) && haPhys.CurrentTimedActionTag.StartsWith("basic_", StringComparison.Ordinal),
                    haPhys.TimedActionElapsed,
                    haPhys.CurrentTimedAction.ImpactSeconds);
                if (haPhys != null && haPhys.IsActionCommitted && !canCancelBasicPhys) { _queuedSlot = -1; _queuedSupport = null; _queuedFreeCast = s; return; }
                if (haPhys != null && canCancelBasicPhys) haPhys.CancelTimedAction(blendToIdle: false);
                _queuedSlot = -1;
                _queuedSupport = null;
                _queuedFreeCast = null;
                EnterEngagedCombat();
                WorldEnemy physHovered = (_hovered != null && IsTargetable(_hovered) && IsJackpotAutoAttackEligible(_hovered) && !IsAutoTargetOnUnreachableCooldown(_hovered))
                    ? _hovered : null;
                WorldEnemy physTarget = physHovered ?? _target;
                if (physTarget != null && !IsTargetable(physTarget)) physTarget = null;
                TryBeginOrExecuteSkillSlot(s, physTarget, isSupport: false, isFreeCast: true, cancelledRecovery: canCancelBasicPhys);
                return;
            }

            if (IsSupportSlot(s) && !IsOffensiveHybridSkillSlot(s))
            {
                var ha = _scene.HeroAnimator;
                bool canCancelBasic = ha != null && CombatFluidityRules.CanSkillCancelBasicRecovery(
                    ha.IsTimedActionActive,
                    !string.IsNullOrEmpty(ha.CurrentTimedActionTag) && ha.CurrentTimedActionTag.StartsWith("basic_", StringComparison.Ordinal),
                    ha.TimedActionElapsed,
                    ha.CurrentTimedAction.ImpactSeconds);
                if (ha != null && ha.IsActionCommitted && !canCancelBasic) { _queuedSlot = -1; _queuedFreeCast = null; _queuedSupport = s; return; }
                if (ha != null && canCancelBasic) ha.CancelTimedAction(blendToIdle: false);
                _queuedSlot = -1;
                _queuedFreeCast = null;
                _queuedSupport = null;
                EnterEngagedCombat();
                TryBeginOrExecuteSkillSlot(s, null, isSupport: true, isFreeCast: false, cancelledRecovery: canCancelBasic);
                return;
            }
            EnterEngagedCombat(); // t667u: usar habilidade = combate engajado (ataca sozinho quem estiver no raio curto)
            if (TryFreeCastSlot(s)) { _queuedSlot = -1; _queuedSupport = null; return; } // área em volta de si / mira no chão: sem alvo
            WorldEnemy hoveredValid = (_hovered != null && IsTargetable(_hovered) && IsJackpotAutoAttackEligible(_hovered) && !IsAutoTargetOnUnreachableCooldown(_hovered))
                ? _hovered : null;
            var tgt = hoveredValid ?? _target;
            float skillAutoRadius = Mathf.Max(AutoHuntChainRadiusMeters, Mathf.Min(SlotRangeMeters(s) + 1.0f, 12.0f));
            if (PhysicsDefyingSpellRules.TryGetSpec(s.SkillId, out var physTargetedSpec))
                skillAutoRadius = Mathf.Max(skillAutoRadius, physTargetedSpec.SecondaryRangeMeters);
            if (tgt == null || !IsTargetable(tgt)) tgt = FindAutoTarget(HeroPos, skillAutoRadius, false) ?? (IsAlive(tgt) ? tgt : null);
            if (tgt == null)
            {
                if (PhysicsDefyingSpellRules.IsPhysicsDefyingSpell(s.SkillId))
                {
                    var haFwd = _scene.HeroAnimator;
                    bool canCancelFwd = haFwd != null && CombatFluidityRules.CanSkillCancelBasicRecovery(
                        haFwd.IsTimedActionActive,
                        !string.IsNullOrEmpty(haFwd.CurrentTimedActionTag) && haFwd.CurrentTimedActionTag.StartsWith("basic_", StringComparison.Ordinal),
                        haFwd.TimedActionElapsed,
                        haFwd.CurrentTimedAction.ImpactSeconds);
                    if (haFwd != null && haFwd.IsActionCommitted && !canCancelFwd) { _queuedSlot = -1; _queuedSupport = null; _queuedFreeCast = s; return; }
                    if (haFwd != null && canCancelFwd) haFwd.CancelTimedAction(blendToIdle: false);
                    _queuedSlot = -1;
                    _queuedSupport = null;
                    _queuedFreeCast = null;
                    TryBeginOrExecuteSkillSlot(s, null, isSupport: false, isFreeCast: true, cancelledRecovery: canCancelFwd);
                    return;
                }
                ToastSkillBlocked($"Sem alvo para {s.DisplayName}.");
                return;
            }
            if (tgt == _boss && !IsTargetable(_boss))
            {
                ToastSkillBlocked("O Colosso sumiu para lançar o Bolão de Luz!");
                return;
            }
            _target = tgt;
            _queuedFreeCast = null;
            _queuedSupport = null;
            _queuedSlot = slotIndex;
        }

        private static bool IsOffensiveHybridSkillSlot(ClassSkillBarSlotData s)
        {
            if (s == null || VoidSpecterSummonRules.IsVoidSpecterSkill(s.SkillId)) return false;
            if (!string.IsNullOrEmpty(s.SkillId) && s.SkillId.StartsWith("inv_", StringComparison.OrdinalIgnoreCase)) return false;
            if (ClonePathCatalog.TryGetSkill(s.SkillId, out var csk))
                return !csk.IsPureSupport;
            if (SkillDamageTypeRules.Classify(s.SkillId, s.Element, false, s.IsHeal, s.IsSelfOrPartyBuff, null, s.DisplayName, s.Description).DealsDamage())
                return true;
            string desc = (s.Description ?? string.Empty).ToLowerInvariant();
            return desc.IndexOf("ferindo inimig", StringComparison.Ordinal) >= 0
                || desc.IndexOf("empal", StringComparison.Ordinal) >= 0
                || desc.IndexOf("cega os inimig", StringComparison.Ordinal) >= 0
                || desc.IndexOf("cega inimig", StringComparison.Ordinal) >= 0;
        }

        private void ExecuteSupportSkill(ClassSkillBarSlotData s, bool alreadyPaid = false)
        {
            var hero = Hero;
            if (!alreadyPaid)
            {
                int effMp = EffectiveSkillMpCost(s);
                hero.CurrentMp = Math.Max(0, hero.CurrentMp - effMp);
                if (s.CooldownTotalSeconds > 0.01f) hero.SetSkillCooldown(s.SkillId, s.CooldownTotalSeconds);
                hero.TriggerGlobalCooldown();
                _combatFlow.RegisterSkillCast(s.SkillId, s.CooldownTotalSeconds >= 60f, cancelledRecovery: false);
                Session?.NotifyWorldSkillCast(1);
            }
            if (!VoidSpecterSummonRules.IsVoidSpecterSkill(s.SkillId))
                PlanetDiscover.Presentation.Vfx.SkillMultiStageChoreographyDirector.TriggerSkillChoreography(s.SkillId, HeroPos, HeroPos, _scene.CurrentHeroGroundY);
            // Cura/buff com tempo medido: o efeito sai no ápice do gesto (~0,35 s), não no clique
            float impact = 0f;
            var ha = _scene.HeroAnimator;
            if (ha != null)
            {
                var gesture = ResolveSupportGestureState(ha, s); // cura / buff / invocação; senão MagicHeal
                string spellClip = ha.ResolveArcanaSpellClipForSkill(s.SkillId, out _);
                if (string.IsNullOrEmpty(spellClip) || HeroAnimationController.LoadClipByResourceName(spellClip) == null)
                {
                    var c = ha.GetLoadedClip(gesture);
                    spellClip = c != null ? HeroAnimationController.GetResourceNameOfClip(c) : null;
                }
                var info = !string.IsNullOrEmpty(spellClip) ? ha.PlayTimedAction(spellClip, gesture,
                    SkillImpactSeconds, s.SkillId, null, _combatFlow.ComputeAnimBlendSeconds(HeroAnimationController.StrikeBlendSeconds), 0.8f, 2.2f, 1.0f) : default;
                if (info.Valid) impact = info.ImpactSeconds;
            }
            if (SamuraiFlameBladeRules.ShouldUseSamuraiFlame(hero?.ArcanaClassId, s.SkillId))
            {
                var flamePal = SamuraiFlameBladeRules.ResolveForSkill(s.SkillId);
                _scene.HeroWeapon?.TriggerVolumetricFlameSwing(flamePal, Mathf.Max(0.42f, impact + 0.30f));
                if (Application.isPlaying)
                {
                    Vector3 fwd = _scene.HeroTransform != null ? _scene.HeroTransform.forward : Vector3.forward;
                    PlanetDiscover.Presentation.Vfx.VolumetricFlameVfxLibrary.SpawnShapeForPalette(flamePal, HeroPos, HeroPos + fwd * 3.0f, 2.6f);
                }
            }
            _pendingHits.Add(new PendingHit { Timer = impact, Apply = () => ApplySupportSkill(s) });
        }

        private void ApplySupportSkill(ClassSkillBarSlotData s)
        {
            var hero = Hero;
            if (_heroDeathTimer > 0f) return;
            if (!VoidSpecterSummonRules.IsVoidSpecterSkill(s.SkillId))
            {
                HeroStrikeImpact?.Invoke(s.SkillId, HeroPos, false);
                var supportSpec = CharacterActionProfileCatalog.GetSkillChoreography(s.SkillId);
                if (supportSpec != null)
                {
                    var artFx = AetherMagicArtEffect3DController.SpawnNow(supportSpec, HeroPos, HeroPos, _scene != null ? _scene.HeroTransform : null);
                    if (artFx != null)
                        artFx.GetComponent<MagicArtEffectRunner>()?.SanitizeAntiTornadoAndScaleLimits(s.SkillId);
                }
                if (Application.isPlaying && !string.IsNullOrEmpty(s.SkillId))
                {
                    var archetype = SkillVfxArchetypeCatalog.ResolveForSkill(s.SkillId, s.Element, s.IsHeal, s.IsSelfOrPartyBuff);
                    SkillVfxLayers.NoteSkillElement(s.SkillId, s.Element);
                    SkillVfxLayers.NoteSkillArchetype(s.SkillId, archetype);
                    Color primary = supportSpec != null ? supportSpec.PrimaryColor : new Color(0.35f, 0.92f, 1f);
                    Color secondary = supportSpec != null ? supportSpec.SecondaryColor : Color.white;
                    float scale = Mathf.Clamp(supportSpec != null ? supportSpec.Scale : 1.0f, 0.65f, 1.55f);
                    float groundY = _scene != null ? _scene.CurrentHeroGroundY : HeroPos.y;
                    Vector3 at = new Vector3(HeroPos.x, groundY + 0.30f, HeroPos.z);
                    SkillWorldVfx.SpawnArchetypeImpact(s.SkillId, HeroPos, at, groundY, primary, secondary, scale, 2.4f, 0.95f, s.Element);
                    SkillVfxLayers.PlayResidue(s.SkillId, at, groundY, 2.2f, 0.90f);
                }
            }
            if (TryApplyClonePathSupportSkill(s)) return;
            ApplySupportSkillStatuses(s); // Haste/Regen/Protect/Shell do registro e remove debuffs
            if (!s.IsHeal || IsOffensiveHybridSkillSlot(s)) { _scene.Toast($"{s.DisplayName} ativado."); return; }

            // Mesma fórmula da Arena 360° (24% do HP máx. × poder), sem o piso de 180 HP do late game.
            int heal = Mathf.Max(1, Mathf.RoundToInt(hero.MaxHp * 0.24f * HeroHealPower(s)));
            HealUnit(hero, heal, _scene.HeroTransform);
            var p = PartnerUnit;
            if (p != null && !p.IsDowned && p.CurrentHp > 0 && _scene.PartnerTransform != null && Vector3.Distance(_scene.PartnerTransform.position, HeroPos) < 10f)
                HealUnit(p, heal, _scene.PartnerTransform);
            _scene.Toast($"{s.DisplayName}: +{heal} HP");
        }

        private static void HealUnit(CombatUnitState u, int amount, Transform t)
        {
            if (u == null || u.IsDowned || u.CurrentHp <= 0) return;
            amount = MapStatusRules.ResolveHealAmount(u.Statuses, amount); // Undead: cura vira dano (não derruba: mín. 1 HP)
            if (amount < 0)
            {
                u.CurrentHp = Mathf.Max(1, u.CurrentHp + amount);
                if (t != null) FloatingDamageNumberSystem.SpawnAtWorldAnchor(t.position + Vector3.up * 1.4f, -amount, DamagePopupKind.IncomingEnemyDamage, anchorIsFeet: false);
                return;
            }
            u.CurrentHp = Mathf.Min(u.MaxHp, u.CurrentHp + amount);
            if (t != null) FloatingDamageNumberSystem.SpawnAtWorldAnchor(t.position + Vector3.up * 1.4f, amount, DamagePopupKind.Heal, anchorIsFeet: false);
        }

        private WeaponBasicAttackProfile ResolveHeroBasicWeaponProfile()
            => WeaponBasicAttackDynamics.ResolveForUnit(Hero, _scene?.HeroWeapon?.ActiveRightModelPath);

        private float HeroBasicReachMeters()
            => ResolveHeroBasicWeaponProfile().ReachMeters;

        private float SlotRangeMeters(ClassSkillBarSlotData s)
            => WeaponBasicAttackDynamics.ResolveBasicOrSlotRangeMeters(s, Hero, _scene?.HeroWeapon?.ActiveRightModelPath);

        // ===== Herói: andar até o alvo e atacar =====
        private void TickHeroEngage(float dt)
        {
            TickAutoToastCooldown(dt);
            TickAutoRetarget(dt);
            if (IsHeroCastingActive) return;
            if (_target == null) return;
            if (!IsAlive(_target)) { LoseTargetOnDeath(_target); return; }
            if (_scene.HeroInputLockSeconds > 0f) return;
            if (_autoTargetRef != _target) ResetAutoApproachState(_target);

            var slots = _queuedSlot >= 0 ? Session.GetActiveHeroSkillBarSlots(Hero) : null;
            ClassSkillBarSlotData slot = slots != null && _queuedSlot < slots.Count ? slots[_queuedSlot] : null;
            // Se o jogador está segurando WASD sem skill na fila, respeita o movimento manual sem puxar auto-aproximação!
            bool playerSteering = DesktopInputRouter.GetMoveVector().sqrMagnitude > 0.01f;
            // Alcance medido até a SUPERFÍCIE do corpo (Colosso: raio 2,2 m); "range" = equivalente centro-a-centro
            float reachSurface = SlotRangeMeters(slot);
            float bodyRadius = TargetBodyRadius(_target);
            float range = reachSurface + bodyRadius;

            Vector3 tp = EnemyPos(_target);
            bool inReach = AutoCombatRules.InReach(Flat2(HeroPos), Flat2(tp), bodyRadius, reachSurface, _autoInReach);
            if (inReach && !HasClearAttackLineOfSightForTarget(HeroPos, _target, _scene.HeroTransform))
                inReach = false; // parede/obstáculo sólido (grid 2D ou física 3D) no caminho: contorna pelo A* antes de golpear!
            _autoInReach = inReach;
            if (playerSteering && slot == null) return;
            var autoAct = AutoCombatRules.Decide(IsTargetable(_target), IsHeroRooted, inReach);
            if (autoAct == AutoCombatAction.Hold)
            {
                // Boss sumido no Especial / herói enraizado: mantém o alvo (não corre atrás do pivô invisível) e retoma depois
                _scene.ClearClickMove();
                return;
            }
            if (autoAct == AutoCombatAction.Approach)
            {
                TickAutoApproach(dt, _target, tp, bodyRadius, reachSurface);
                return;
            }
            _autoPathFailures = 0;

            _scene.ClearClickMove();
            var mouse = UnityEngine.InputSystem.Mouse.current;
            bool attackKeyHeld = !UIInputBlocker.AreGameplayKeysBlocked && DesktopInputRouter.IsPrimaryAttackKeyOrGamepadHeld();
            bool rightHeld = !UIInputBlocker.IsWorldPointerBlocked && !CameraOrbitInput.IsOrbiting && mouse != null && mouse.rightButton.isPressed;
            bool holding = UIInputBlocker.WorldLeftHeld() || rightHeld || attackKeyHeld || _autoHuntChainActive;
            bool mouseLeftNow = mouse != null && mouse.leftButton.wasPressedThisFrame;
            bool pressedAgain = UIInputBlocker.WorldLeftPressedThisFrame() || _clickedEnemyThisFrame
                || (!mouseLeftNow && !UIInputBlocker.AreGameplayKeysBlocked && DesktopInputRouter.WasPrimaryAttackPressed());

            // Golpe comprometido: Skills podem cancelar a recuperação de um ataque básico assim que o impacto já conectou!
            var anim = _scene.HeroAnimator;
            bool canSkillCancel = slot != null && anim != null && CombatFluidityRules.CanSkillCancelBasicRecovery(
                anim.IsTimedActionActive,
                !string.IsNullOrEmpty(anim.CurrentTimedActionTag) && anim.CurrentTimedActionTag.StartsWith("basic_", StringComparison.Ordinal),
                anim.TimedActionElapsed,
                anim.CurrentTimedAction.ImpactSeconds);
            if (anim != null && anim.IsActionCommitted && !canSkillCancel)
            {
                if (pressedAgain || holding) _bufferedAttack = true;
                return;
            }
            if (canSkillCancel) anim.CancelTimedAction(blendToIdle: false);
            _scene.FaceHeroTowards(tp);

            if (slot != null)
            {
                if (!slot.IsUnlocked) { ToastSkillBlocked(slot.LockReasonPt); _queuedSlot = -1; return; }
                float ownCd = Hero.GetSkillCooldown(slot.SkillId);
                float effCd = Hero.GetEffectiveSkillCooldown(slot.SkillId);
                if (effCd > 0.01f)
                {
                    if (CrabBossCombatFixRules.ShouldDropQueuedSkillForCooldown(ownCd, effCd))
                    {
                        ToastSkillBlocked($"{slot.DisplayName} em recarga ({ownCd:0.0}s).");
                        _queuedSlot = -1;
                    }
                    // Se apenas o GCD global está segurando a habilidade, mantém _queuedSlot ativo até liberar!
                    return;
                }
                if (HeroSkillBlockedByStatus(slot)) { _queuedSlot = -1; return; }
                int effMp = EffectiveSkillMpCost(slot);
                if (Hero.CurrentMp < effMp) { ToastSkillBlocked($"MP insuficiente para {slot.DisplayName}!"); _queuedSlot = -1; return; }
                _queuedSlot = -1;
                TryBeginOrExecuteTargetedSlot(slot, _target, range, canSkillCancel);
                return;
            }

            float surfDistNow = AutoCombatRules.SurfaceDistance(Flat2(HeroPos), Flat2(tp), bodyRadius);
            if (AutoAttackToggleState.Enabled && TryTriggerAutoAttackRotationSkill(surfDistNow)) return;

            if (_basicCd <= 0f)
            {
                _basicCd = HeroBasicAttackInterval;
                var tgt = _target;
                bool chained = ShouldChainContinuousBasicAttack(
                    _bufferedAttack,
                    _sinceLastBasic <= ComboResetSeconds + HeroBasicAttackInterval,
                    holding,
                    tgt.State != EnemyState.Idle);
                _bufferedAttack = false;
                StartHeroStrike(tgt, 1.0f, false, ElementType.Physical, null, range);
                if (_target == tgt && !_autoHuntChainActive && !_explicitClickedTarget && !_engagedCombat && AutoCombatRules.ShouldDropTargetAfterBasic(chained, tgt.IsBoss, tgt.IsGenesisNode, tgt.State == EnemyState.Idle)) _target = null;
            }
        }

        /// <summary>Regra pura para aquisição automática de alvo ao apertar ou segurar Espaço.</summary>
        public static bool ShouldAcquireHoldAttackTarget(bool attackPressed, bool attackHeld, bool hasLivingTarget)
        {
            return (attackPressed || attackHeld) && !hasLivingTarget;
        }

        /// <summary>Regra pura para manter a cadeia de ataques básicos contínua enquanto Espaço/clique estiver segurado.</summary>
        public static bool ShouldChainContinuousBasicAttack(bool bufferedAttack, bool withinComboWindow, bool attackHeld, bool targetAlreadyAggro)
        {
            return (bufferedAttack && withinComboWindow) || attackHeld || targetAlreadyAggro;
        }

        /// <summary>Clip do golpe N do combo pelo perfil do herói. Clip sem antecipação medida (impacto já no
        /// começo, ex. "ataquecritical...") não serve de golpe: cai no golpe para baixo, que tem impacto claro.</summary>
        public static string ResolveComboClip(HeroAnimationController anim, int step)
        {
            var prof = anim.ActiveProfile;
            string clip = prof == null ? null : (step == 0 ? prof.Attack1Clip : step == 1 ? prof.Attack2Clip : prof.Attack3Clip);
            if (string.IsNullOrEmpty(clip))
            {
                var c = anim.GetLoadedClip(step == 0 ? HeroMotionState.StrikeObject : step == 1 ? HeroMotionState.MeleeDownwardAttack : HeroMotionState.CriticalStepBackAttack);
                clip = c != null ? HeroAnimationController.GetResourceNameOfClip(c) : null;
            }
            if (!IsUsableStrikeClip(clip)) clip = "Standing Melee Attack Downward";
            return clip;
        }

        /// <summary>
        /// Escolhe o clip de ataque básico adequado à arma equipada, ciclando 3 golpes VISUALMENTE distintos por arma
        /// (o passo de dano pode ser sempre 0 em armas de golpe único; o passo visual vem do próprio herói):
        /// - Arco / Rifle / Pistola / Pistolas Duplas: 3 disparos da família (GunAnimationRules.ResolveFireComboClip);
        /// - Demais armas (espada, montante, machado, escudos, cajado, grimório, orbe, lâmina oculta, foice, chicote,
        ///   tridente, leques, chakram, rapieira, lâmina-âncora): WeaponMotionStyleCatalog.ResolveWeaponComboClip, por gênero;
        /// - Sem clip da arma disponível: preserva integralmente <see cref="ResolveComboClip"/> (combo da classe Arcana).
        /// </summary>
        public static string ResolveWeaponAwareComboClip(
            HeroAnimationController anim,
            int step,
            WeaponBasicAttackProfile profile,
            out HeroMotionState motionState,
            string equippedWeaponIdOrPath = null)
        {
            int variantCount = AttackTimingRules.MinVisualComboVariants;
            if (profile != null)
            {
                bool isFemale = anim != null && anim.ResolveEffectiveIsFemale();
                if (profile.IsRanged && (profile.ProjectileKind == WeaponBasicProjectileKind.Arrow || profile.ProjectileKind == WeaponBasicProjectileKind.PlasmaBolt))
                {
                    GunFamily g = profile.ProjectileKind == WeaponBasicProjectileKind.Arrow
                        ? GunFamily.Bow
                        : (anim != null && GunAnimationRules.IsGun(anim.EquippedGunFamily)
                            ? anim.EquippedGunFamily
                            : (profile.WeaponKind == WeaponKind.Rifle ? GunFamily.Rifle : GunFamily.Pistol));
                    var gc = GunAnimationRules.GetFireComboClips(g, isFemale);
                    if (gc != null && gc.Count > 0) variantCount = gc.Count;
                }
                else if (profile.WeaponKind != WeaponKind.None)
                {
                    var cat = WeaponMotionStyleCatalog.CategoryFor(profile.WeaponKind, profile.IsTwoHanded, anim != null ? anim.EquippedGunFamily : GunFamily.None, equippedWeaponIdOrPath);
                    var wc = WeaponMotionStyleCatalog.GetWeaponComboClips(cat, isFemale);
                    if (wc != null && wc.Count > 0) variantCount = wc.Count;
                }
            }
            int visual = anim != null ? anim.AdvanceBasicVisualComboStep(variantCount) : Mathf.Max(0, step);
            motionState = visual == 0 ? HeroMotionState.StrikeObject : visual == 1 ? HeroMotionState.MeleeDownwardAttack : HeroMotionState.CriticalStepBackAttack;

            if (profile != null && profile.IsRanged
                && (profile.ProjectileKind == WeaponBasicProjectileKind.Arrow || profile.ProjectileKind == WeaponBasicProjectileKind.PlasmaBolt))
            {
                // Disparo mirando à frente: cada família tem 3 tiros próprios (antes todo tiro repetia o mesmo clip).
                motionState = HeroMotionState.MagicCast1;
                GunFamily gun;
                if (profile.ProjectileKind == WeaponBasicProjectileKind.Arrow) gun = GunFamily.Bow;
                else
                {
                    gun = anim != null ? anim.EquippedGunFamily : GunFamily.None;
                    if (!GunAnimationRules.IsGun(gun))
                        gun = profile.WeaponKind == WeaponKind.Rifle ? GunFamily.Rifle : GunFamily.Pistol;
                }
                string fire = anim != null ? anim.ResolveRangedFireClipForBasic(gun, visual) : GunAnimationRules.ResolveFireComboClip(gun, visual, false);
                if (string.IsNullOrEmpty(fire))
                {
                    fire = gun == GunFamily.Bow ? GunAnimationRules.BowShootClip : GunAnimationRules.FireClip(gun);
                    if (gun == GunFamily.Pistol && HeroAnimationController.LoadClipByResourceName(fire) == null) fire = GunAnimationRules.RifleFireClip;
                }
                return fire;
            }

            if (profile != null && profile.WeaponKind != WeaponKind.None && anim != null)
            {
                string weaponClip = anim.ResolveWeaponComboClipForBasic(profile.WeaponKind, profile.IsTwoHanded, visual, equippedWeaponIdOrPath);
                if (!string.IsNullOrEmpty(weaponClip))
                {
                    if (profile.IsRanged) motionState = profile.ProjectileKind == WeaponBasicProjectileKind.ArcanePlasmaOrb ? HeroMotionState.MagicCast1 : HeroMotionState.StrikeObject;
                    return weaponClip;
                }
            }

            if (profile != null && profile.WeaponKind != WeaponKind.None && anim == null)
                return WeaponMotionStyleCatalog.ResolveWeaponComboClip(
                    WeaponMotionStyleCatalog.CategoryFor(profile.WeaponKind, profile.IsTwoHanded, GunFamily.None, equippedWeaponIdOrPath), visual, false);

            return anim != null ? ResolveComboClip(anim, visual) : "Standing Melee Attack Downward";
        }

        public static bool IsUsableStrikeClip(string clip)
        {
            if (string.IsNullOrEmpty(clip)) return false;
            if (!ClipMotionTable.TryGet(clip, out var d) && !WeaponComboClipMotionExtras.TryGet(clip, out d))
                return true; // sem medida: usa o padrão 40%/60%
            float len = Mathf.Max(0.05f, d.LengthSeconds);
            // precisa de ≥0,12 s de antecipação antes do impacto (clips de 8,3 s com cauda parada servem:
            // a ação termina logo depois da recuperação)
            return d.ImpactT * len >= 0.12f;
        }

        /// <summary>Começa o golpe: anima com tempo medido e agenda o dano (ou lançamento de projétil 3D para armas de longo alcance).</summary>
        private void StartHeroStrike(WorldEnemy e, float power, bool isSkill, ElementType element, string skillId, float range)
        {
            var anim = _scene.HeroAnimator;
            Vector3 tp = EnemyPos(e);
            if (e != null)
            {
                if (!IsTargetable(e))
                {
                    ToastSkillBlocked("O Colosso sumiu para lançar o Bolão de Luz!");
                    return;
                }
                if (!HasClearAttackLineOfSightForTarget(HeroPos, e, _scene.HeroTransform))
                {
                    ToastSkillBlocked(LocalizationCatalog.T("Alvo bloqueado por parede!", "Target blocked by wall!"));
                    return;
                }
            }
            // Ciclo cheio (AttackTimingRules): sequência conectada de 4 hits (1 → 2 → 3 → 4 Finisher → 1)
            // preservando exatamente a média de DPS (1,0933×) via FourHitComboPowerMultiplier.
            float basicCycle = HeroBasicAttackInterval;
            int comboLen = AttackTimingRules.BasicAttackChainLength;
            bool chainedBasic = !isSkill && _sinceLastBasic <= CombatFluidityRules.ComputeSafeComboWindowSeconds(basicCycle) && _comboStep >= 0;
            if (!isSkill)
            {
                _comboStep = AttackTimingRules.NextComboStep(_comboStep, _sinceLastBasic, basicCycle, comboLen);
                _sinceLastBasic = 0f;
            }
            int step = isSkill ? -1 : _comboStep;
            bool finisher = !isSkill && AttackTimingRules.IsFinisher(step, comboLen);
            if (!isSkill) power *= AttackTimingRules.ComboPowerMultiplier(step, comboLen) / (finisher ? AttackTimingRules.FinisherDamageMultiplier : 1f);
            string tag = isSkill ? (skillId ?? "skill") : "basic_" + (step + 1);

            WeaponBasicAttackProfile basicProfile = !isSkill ? ResolveHeroBasicWeaponProfile() : null;
            bool isRangedBasic = !isSkill && basicProfile != null && basicProfile.IsRanged;
            ElementType effectiveElement = isRangedBasic && element == ElementType.Physical
                ? basicProfile.ImpactElement
                : element;
            bool forceMagicStat = isRangedBasic && basicProfile.UsesMagicStat;

            float impactDelay = 0f;
            if (anim != null)
            {
                string clip; HeroMotionState st; float desired; float maxTotal;
                if (isSkill)
                {
                    SkillVfxLayers.NoteSkillElement(skillId, effectiveElement); // a carga/resíduo da skill seguem o elemento
                    string arcanaSpell = anim.ResolveArcanaSpellClipForSkill(skillId, out _);
                    var spec = CharacterActionProfileCatalog.GetSkillChoreography(skillId);
                    clip = !string.IsNullOrEmpty(arcanaSpell) && HeroAnimationController.LoadClipByResourceName(arcanaSpell) != null
                        ? arcanaSpell
                        : (spec != null && IsUsableStrikeClip(spec.AnimationClip) ? spec.AnimationClip : anim.ActiveProfile?.CastDefaultClip);
                    if (!IsUsableStrikeClip(clip)) clip = "Sword_and_Shield_Pack_sword and shield power up";
                    st = HeroMotionState.MagicCast1; desired = SkillImpactSeconds; maxTotal = 1.0f;
                }
                else
                {
                    anim.SyncBasicVisualComboStep(step - 1, comboLen);
                    clip = ResolveWeaponAwareComboClip(anim, step, basicProfile, out st, Hero?.EquippedWeaponId);
                    var tempo = basicProfile != null ? AttackTimingRules.TempoFor(basicProfile.WeaponKind) : AttackTempoClass.Standard;
                    desired = AttackTimingRules.ImpactSecondsFor(basicCycle, BasicAttackInterval, tempo, finisher);
                    maxTotal = basicCycle;
                }
                float baseBlend = chainedBasic ? HeroAnimationController.IntraComboBlendSeconds : HeroAnimationController.StrikeBlendSeconds;
                float blendSec = _combatFlow.ComputeAnimBlendSeconds(baseBlend);
                var info = isSkill
                    ? anim.PlayTimedAction(clip, st, desired, tag, tp, blendSec, 0.8f, 2.2f, maxTotal)
                    : anim.PlayCycleAction(clip, st, desired, basicCycle, tag, tp, blendSec);
                if (info.Valid) impactDelay = info.ImpactSeconds;
                if (!isSkill && basicProfile != null)
                {
                    var fw = AttackFootworkRules.ForWeapon(
                        basicProfile.WeaponKind,
                        basicProfile.IsTwoHanded,
                        step,
                        isPistol1H: anim.EquippedGunFamily == GunFamily.Pistol);
                    float maxOrbit = isRangedBasic ? 0f : Mathf.Max(2.2f, range * 0.90f);
                    float minStop = isRangedBasic ? 3.2f : Mathf.Max(1.05f, TargetBodyRadius(e) + 0.55f);
                    anim.BeginAttackFootwork(
                        fw,
                        tp,
                        info.Valid ? info.DurationSeconds : basicCycle,
                        minStop,
                        maxOrbit,
                        (x0, z0, x1, z1) => (Nav == null || Nav.CanMoveWorld(x0, z0, x1, z1))
                            && HasClearAttackLineOfSightForTarget(new Vector3(x1, HeroPos.y, z1), e, _scene.HeroTransform));
                }
            }
            if (isSkill && !string.IsNullOrEmpty(skillId))
                PlanetDiscover.Presentation.Vfx.SkillMultiStageChoreographyDirector.TriggerSkillChoreography(skillId, HeroPos, tp, e.IsBoss ? _bossGroundY : e.GroundY, Hero != null && Hero.IsSkillTranscended(skillId));

            bool useSamuraiFlame = !isRangedBasic && SamuraiFlameBladeRules.ShouldUseSamuraiFlame(Hero?.ArcanaClassId, isSkill ? skillId : null);
            if (useSamuraiFlame)
            {
                var flamePal = isSkill
                    ? SamuraiFlameBladeRules.ResolveForSkill(skillId)
                    : SamuraiFlameBladeRules.ResolveForBasicStrike(Mathf.Max(0, step));
                _scene.HeroWeapon?.TriggerVolumetricFlameSwing(flamePal, impactDelay + (isSkill ? 0.30f : 0.22f));
                if (isSkill && Application.isPlaying)
                    PlanetDiscover.Presentation.Vfx.VolumetricFlameVfxLibrary.SpawnShapeForPalette(flamePal, HeroPos, tp, 2.7f);
            }
            else
            {
                Color? swingTint = isSkill
                    ? new Color(0.35f, 0.92f, 1.0f)
                    : (isRangedBasic ? new Color(basicProfile.PrimaryR, basicProfile.PrimaryG, basicProfile.PrimaryB) : (Color?)null);
                _scene.HeroWeapon?.TriggerWeaponSwingTrail(impactDelay + (isSkill ? 0.22f : 0.14f),
                    swingTint, isSkill ? 1.35f : (finisher ? 1.15f : 1.0f));
            }

            // Passo Dimensional / Salto de Sombra: "teleporta para as costas do alvo" — some no fim da preparação
            // e reaparece atrás do inimigo antes do impacto (só em chão andável no mesmo nível; senão golpeia de onde está).
            if (isSkill && IsBlinkBehindSkill(skillId))
            {
                _pendingHits.Add(new PendingHit
                {
                    Timer = Mathf.Max(0f, impactDelay * 0.55f),
                    Apply = () =>
                    {
                        if (!IsAlive(e) || _heroDeathTimer > 0f) return;
                        TryBlinkBehind(e, tag);
                    }
                });
            }

            float reach = Mathf.Max(range, isRangedBasic ? (basicProfile.ReachMeters + TargetBodyRadius(e)) : range)
                        + (e.IsBoss ? 2.2f : 0f) + WhiffExtraMeters;

            if (isRangedBasic)
            {
                // Armas de longo alcance disparam projétil 3D real no instante da soltura e aplicam o dano no impacto!
                float launchAllowance = reach + 4.5f;
                int capturedStep = Mathf.Max(0, step);
                _pendingHits.Add(new PendingHit
                {
                    Timer = impactDelay,
                    Apply = () =>
                    {
                        if (!IsAlive(e) || _heroDeathTimer > 0f) return;
                        if (!IsTargetable(e)) { ToastSkillBlocked("O Colosso sumiu para lançar o Bolão de Luz!"); return; }
                        Vector3 epLaunch = EnemyPos(e);
                        if (FlatDist(HeroPos, epLaunch) > launchAllowance) return;
                        if (!HasClearAttackLineOfSightForTarget(HeroPos, e, _scene.HeroTransform))
                        {
                            ToastSkillBlocked(LocalizationCatalog.T("Alvo bloqueado por parede!", "Target blocked by wall!"));
                            return; // parede no meio bloqueia disparo
                        }

                        Vector3 targetAimNow = epLaunch + Vector3.up * Mathf.Clamp(e.Height * 0.55f, 0.85f, 2.4f);
                        var runner = WeaponBasicProjectileRunner.EnsureFor(this);
                        if (runner == null)
                        {
                            PerformHeroStrike(e, power, false, effectiveElement, finisher, tag, forceMagicStat);
                            return;
                        }

                        runner.LaunchWeaponBurst(
                            basicProfile,
                            useOffHand => WeaponBasicProjectileRunner.ResolveWeaponLaunchOrigin(
                                _scene.HeroTransform, _scene.HeroWeapon, _scene.HeroAnimator, basicProfile, targetAimNow, useOffHand),
                            targetAimNow,
                            () => IsAlive(e) ? EnemyPos(e) + Vector3.up * Mathf.Clamp(e.Height * 0.55f, 0.85f, 2.4f) : (Vector3?)null,
                            (shotIdx, totalShots, _) =>
                            {
                                if (!IsAlive(e) || _heroDeathTimer > 0f) return;
                                if (!IsTargetable(e)) return;
                                if (!HasClearAttackLineOfSightForTarget(HeroPos, e, _scene.HeroTransform)) return;
                                float shotPower = totalShots > 1 ? power * (1.12f / totalShots) : power;
                                PerformHeroStrike(e, shotPower, false, effectiveElement, finisher && shotIdx == totalShots - 1, tag, forceMagicStat);
                            },
                            capturedStep);
                    }
                });
                return;
            }

            _pendingHits.Add(new PendingHit
            {
                Timer = impactDelay,
                Apply = () =>
                {
                    if (!IsAlive(e) || _heroDeathTimer > 0f) return;
                    if (!IsTargetable(e)) { ToastSkillBlocked("O Colosso sumiu para lançar o Bolão de Luz!"); return; }
                    Vector3 epNow = EnemyPos(e);
                    if (FlatDist(HeroPos, epNow) > reach) return; // saiu do alcance: golpe no ar
                    if (!HasMeleeImpactLineOfSight(HeroPos, e, reach, startValidated: true))
                    {
                        ToastSkillBlocked(LocalizationCatalog.T("Alvo bloqueado por parede!", "Target blocked by wall!"));
                        return; // parede/obstáculo no meio
                    }
                    PerformHeroStrike(e, power, isSkill, effectiveElement, finisher, tag, forceMagicStat, closeMeleeLoSValidated: true);
                }
            });
        }

        public static bool IsBlinkBehindSkill(string skillId)
            => skillId == "anu_passo_dimensional" || skillId == "esp_shadow_step";

        private void TryBlinkBehind(WorldEnemy e, string tag)
        {
            Vector3 from = HeroPos, ep = EnemyPos(e);
            Vector3 dir = ep - from; dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = _scene.HeroTransform != null ? _scene.HeroTransform.forward : Vector3.forward;
            dir.y = 0f; dir.Normalize();
            float behind = Mathf.Max(1.1f, EffectiveTargetBodyRadius(e) + 0.65f);
            Vector3 side = new Vector3(-dir.z, 0f, dir.x);
            // Costas primeiro; se não der (parede/borda), flancos diagonais.
            Vector3[] cands = { ep + dir * behind, ep + (dir + side).normalized * behind, ep + (dir - side).normalized * behind };
            foreach (var c in cands)
            {
                // O trecho inimigo→destino tem que ser andável no grid (não atravessa célula 0 nem desce penhasco
                // para "aparecer atrás" de quem está na borda)
                var nav = Nav;
                if (nav != null && !nav.CanMoveWorld(ep.x, ep.z, c.x, c.z)) continue;
                if (_scene.TryBlinkHeroTo(c, ep))
                {
                    HeroBlink?.Invoke(tag, from, HeroPos);
                    return;
                }
            }
        }

        private ClassSkillBarSlotData _queuedSupport;

        private void TickPendingHits(float dt)
        {
            _sinceLastBasic += dt;
            if (!IsHeroCastingActive && (_scene == null || _scene.HeroInputLockSeconds <= 0f) && _queuedSupport != null && (_scene.HeroAnimator == null || !_scene.HeroAnimator.IsActionCommitted))
            {
                if (!Hero.IsOnGlobalCooldown)
                {
                    var q = _queuedSupport;
                    _queuedSupport = null;
                    if (_heroDeathTimer <= 0f && !HeroSkillBlockedByStatus(q) && Hero.GetEffectiveSkillCooldown(q.SkillId) <= 0.01f && Hero.CurrentMp >= EffectiveSkillMpCost(q))
                        TryBeginOrExecuteSkillSlot(q, null, isSupport: true, isFreeCast: false, cancelledRecovery: false);
                }
            }
            for (int i = _pendingHits.Count - 1; i >= 0; i--)
            {
                var h = _pendingHits[i];
                h.Timer -= dt;
                if (h.Timer > 0f) continue;
                _pendingHits.RemoveAt(i);
                h.Apply?.Invoke();
            }
        }

        private bool HasMeleeImpactLineOfSight(Vector3 heroPos, WorldEnemy e, float reach, bool startValidated)
        {
            if (e == null) return false;
            Vector3 epGround = GroundAt(e);
            if (!GridLineClear(heroPos, epGround))
                return false; // parede lógica/penhasco/portão selado sempre bloqueia
            if (HasClearAttackLineOfSightForTarget(heroPos, e, _scene != null ? _scene.HeroTransform : null))
                return true;
            if (!startValidated)
                return false;
            float body = EffectiveTargetBodyRadius(e);
            float dist = FlatDist(heroPos, EnemyPos(e));
            return dist <= Mathf.Min(reach, body + 2.6f);
        }

        /// <summary>Impacto do golpe do herói (chamado no tempo do impacto do clip ou na chegada do projétil 3D): dano, reação, empurrão, hit-stop.</summary>
        private void PerformHeroStrike(WorldEnemy e, float power, bool isSkill, ElementType element, bool finisher = false, string tag = null, bool forceMagicStat = false, bool closeMeleeLoSValidated = false)
        {
            if (e == null || IsEmerging(e)) return; // ainda saindo da terra: invulnerável
            if (!IsTargetable(e))
            {
                ToastSkillBlocked("O Colosso sumiu para lançar o Bolão de Luz!");
                return;
            }
            // Trava final contra ataque pelas paredes (2D WalkGrid + 3D Physics), sem cancelar contato corpo-a-corpo já validado por micro-clip no colisor do alvo
            if (!closeMeleeLoSValidated
                && !HasClearAttackLineOfSightForTarget(HeroPos, e, _scene != null ? _scene.HeroTransform : null))
            {
                float body = EffectiveTargetBodyRadius(e);
                bool closeContactClear = GridLineClear(HeroPos, GroundAt(e))
                    && FlatDist(HeroPos, EnemyPos(e)) <= body + 1.25f;
                if (!closeContactClear)
                {
                    ToastSkillBlocked(LocalizationCatalog.T("Alvo bloqueado por parede!", "Target blocked by wall!"));
                    return;
                }
            }
            Session?.NotifyHeroEnteredCombat();
            Vector3 hp = HeroPos;
            Vector3 ep = EnemyPos(e);
            int defendProbe = 1000;
            bool armedBlocked = false;
            if (!e.IsBoss && !(e.IsJackpotGoblin && e.JackpotActor != null) && e.Armed != null)
            {
                if (TryArmedDefend(e, hp, ref defendProbe)) return;
                armedBlocked = defendProbe < 1000;
            }
            var hero = Hero;
            if (hero != null)
            {
                power *= MapStatusRules.OpenerDamageMultiplier(hero.Statuses); // Invisible: só este acerto (o 1º) dá dano dobrado; o ricochete já sai depois, sem Invisible
                power *= AetherChroniclesCatalog.ComputePassiveDamageDealtMultiplier(hero);
            }
            bool hadCounter = _combatFlow.IsPerfectDodgeCounterActive;
            power *= _combatFlow.ComputeFlowWeaveMultiplier(finisher, consumeCounter: true);

            float heroY = _scene.CurrentHeroGroundY;
            float eY = e.IsBoss ? _bossGroundY : e.GroundY;
            float heightMult = TacticalTerrainRules.ComputeHeightAdvantageMultiplier(heroY, eY);
            var arc = TacticalTerrainRules.ComputeArc(hp.x, hp.z, ep.x, ep.z, e.T != null ? e.T.eulerAngles.y : 0f);
            float arcMult = TacticalTerrainRules.RollArcMultiplier(arc, hero != null ? hero.Dexterity : 0, Session.Rng);
            var formProfile = Session != null ? Session.ActivePartyFormationProfile : null;
            if (formProfile != null)
            {
                bool isMagicOrElemental = forceMagicStat || element != ElementType.Physical;
                power *= isMagicOrElemental ? formProfile.MagicalDamageMult : formProfile.PhysicalDamageMult;
            }
            float critChance = Mathf.Clamp01(ResolveHeroCritChance(hero, arc) + ResolvePassiveCritBonus(hero) + (formProfile != null ? formProfile.CritChanceBonus : 0f));
            bool crit = UnityEngine.Random.value < critChance;
            if (!isSkill) _combatFlow.RegisterBasicHit(_comboStep, crit);
            if (hadCounter)
                FloatingDamageNumberSystem.SpawnAtWorldAnchor(ep + Vector3.up * (Mathf.Min(e.Height, 3.2f) + 0.95f), 0, DamagePopupKind.Status, false, false, "CONTRA-ATAQUE +25%!", anchorIsFeet: false);
            int offense = ResolveHeroOffenseStat(hero, element, forceMagicStat);

            int dealt;
            WetElementalModifierResult wetMod = WetElementalModifierResult.Neutral;
            if (e.IsBoss)
            {
                var brain = e.Boss.Brain;
                if (brain.IsVanishedInSpecial) { _scene.Toast("O Colosso sumiu para lançar o Bolão de Luz! CORRA PARA FORA DO CÍRCULO!"); return; }
                var bu = EnemyStatus(e, false);
                bool isMag = forceMagicStat || element != ElementType.Physical;
                float defMult = bu != null
                    ? (isMag ? MapStatusRules.MagicDefenseMultiplierForRank(bu.Statuses, StatusTargetRank.Boss)
                             : MapStatusRules.DefenseMultiplierForRank(bu.Statuses, StatusTargetRank.Boss))
                    : 1f;
                int effDef = Math.Max(0, (int)Math.Round(brain.DefensePower * defMult));
                int raw = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(hero.Level, brain.Level, offense, effDef, crit, arcMult, power);
                raw = WetEnvironmentElementalRules.ApplyToDamage(raw, element, tag, WorldWeatherCombatContext.EffectiveWetness01, out wetMod);
                dealt = brain.TakeDamage(raw, heroY, eY, ResolveHeroBossZone()); // altura aplicada dentro do Brain; pinça/corpo (Gênese)
                e.Hp = brain.CurrentHp;
                _bossEngaged = true;
            }
            else if (e.IsJackpotGoblin && e.JackpotActor != null)
            {
                dealt = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(hero.Level, e.Level, offense, e.Def, crit, heightMult * arcMult, power);
                dealt = WetEnvironmentElementalRules.ApplyToDamage(dealt, element, tag, WorldWeatherCombatContext.EffectiveWetness01, out wetMod);
                dealt = e.JackpotActor.ApplyDamage(dealt, crit);
                e.Hp = Mathf.Max(0, Mathf.RoundToInt(e.JackpotActor.Hp));
                if (e.Hp <= 0 || !e.JackpotActor.IsTargetable)
                {
                    e.State = EnemyState.Dead;
                    if (_target == e) _target = null;
                }
            }
            else
            {
                dealt = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(hero.Level, e.Level, offense, e.Def, crit, heightMult * arcMult, power);
                dealt = WetEnvironmentElementalRules.ApplyToDamage(dealt, element, tag, WorldWeatherCombatContext.EffectiveWetness01, out wetMod);
                if (armedBlocked && e.Armed != null && e.Armed.Weapon != null)
                    dealt = Mathf.Max(1, Mathf.RoundToInt(dealt * e.Armed.Weapon.BlockDamageFactor));
                if (e.IsStrategicMiniBoss)
                    ApplyStrategicMiniBossDamageMitigation(e, ref dealt, crit, isSkill);
                e.Hp = Mathf.Max(0, e.Hp - dealt);
                if (e.IsStrategicMiniBoss && e.Hp > 0)
                    TryApplyStrategicMiniBossReflect(e, dealt, attackerIsPartner: false);
                if (e.Hp > 0)
                {
                    // Reação direcional curta; não cancela um ataque que o inimigo já telegrafou
                    if (e.AttackImpactTimer < 0f) e.Anim?.TriggerTimedHitReact(hp);
                    e.Crab?.PlayHit();
                    e.Wolf?.PlayHit();
                    e.CustomAnim?.PlayHit();
                    float push = (finisher ? 0.55f : 0.22f) + (crit ? 0.15f : 0f) + (isSkill ? 0.2f : 0f);
                    if (e.Rank == MonsterCombatRank.General) push *= 0.5f;
                    if (e.IsStrategicMiniBoss) push *= 0.4f;
                    Vector3 away = new Vector3(ep.x - hp.x, 0f, ep.z - hp.z);
                    if (away.sqrMagnitude > 0.0001f) e.Knockback += away.normalized * push;
                }
            }
            // Hit-stop junto do estágio de recuo do VisceralCombatImpactController (+0,032 s): os dois viram UMA parada
            // (o rig usa o maior valor), em vez de duas travadas seguidas.
            float stop = crit ? HitStopCrit : (finisher || isSkill ? HitStopFinisher : HitStopNormal);
            _pendingHits.Add(new PendingHit { Timer = 0.032f, Apply = () => HD2DCameraRig.TriggerGlobalHitStop(stop) });

            RegisterEnemyDamageAggro(e, EnemyPriorityTargetKind.Hero, hp, dealt);

            Vector3 popAt = ep + Vector3.up * Mathf.Min(e.Height, 3.2f);
            FloatingDamageNumberSystem.SpawnAtWorldAnchor(popAt, dealt, FloatingDamageNumberSystem.ResolveKindFromHit(isSkill ? tag : null, element, forceMagicStat), crit, attackArc: arc, anchorIsFeet: false);
            if (wetMod.IsModified && !string.IsNullOrEmpty(wetMod.ShortTagPt))
                FloatingDamageNumberSystem.SpawnAtWorldAnchor(popAt + Vector3.up * 1.15f, 0,
                    wetMod.Affinity == WetElementalAffinity.Boosted ? DamagePopupKind.Lightning : DamagePopupKind.Fire,
                    false, false, wetMod.ShortTagPt, anchorIsFeet: false);
            var bloodArch = ResolveEnemyBloodArchetype(e);
            VisceralCombatImpactController.PlayStaggeredHitSequence(ep, hp, element, crit, spawnBlood: !e.IsBoss, intensity: isSkill ? 1.25f : (finisher ? 1.12f : 1f), bloodArchetype: bloodArch);
            if (e.Hp > 0 && Application.isPlaying)
            {
                EnemyBloodFluidVfxController.EnsureForScene(gameObject.scene).TriggerHitFluidSpray(
                    ep, e.Height, e.SpeciesId, e.Name, ep - hp, crit,
                    targetKey: e.T != null ? Unity67IdCompat.LegacyInstanceId(e.T) : 0,
                    groundYSampler: (pt, defY) => SampleFluidFloorY(pt, e.IsBoss ? _bossGroundY : e.GroundY),
                    assetHint: e.T != null ? e.T.name : null);
            }
            if (e.T != null) TargetHitFlash.Flash(e.T, crit ? TargetHitFlash.EnemyCritColor : TargetHitFlash.EnemyHitColor, crit || finisher ? 0.12f : 0.09f);
            if (dealt > 0 && e == _headerShownEnemy && _targetHeader != null)
                _targetHeader.TriggerHitFeedback(dealt, crit);
            HeroStrikeImpact?.Invoke(tag ?? (isSkill ? "skill" : "basic"), ep, crit);
            RecordChronoEchoDamage(e, dealt, tag);
            OnHeroStrikeLanded(e, isSkill, element, tag, ep); // status da skill, Sleep acorda com físico, feedback
            if (isSkill) OnClonePathEnemyHitEffects(tag, e, dealt);

            if (e.Hp <= 0) OnEnemyKilled(e);
        }

        private static DamagePopupKind ElementToPopup(ElementType el)
            => FloatingDamageNumberSystem.ResolveKindFromElement(el);

        // ===== Parceiro (Valerius / Aliados da Party): golpe a cada 2,2 s como na Arena, respeitando armas de longo alcance =====
        private void TickPartner(float dt)
        {
            var p = PartnerUnit;
            var pt = _scene.PartnerTransform;
            if (p == null || pt == null || p.IsDowned || p.CurrentHp <= 0) return;
            TickPartnerPotion(dt, p);
            TickPartnerHazardAndDisengage(dt, pt.position);
            if (IsPartnerSuppressingAttacks) return;
            _partnerAttackTimer += dt;
            if (_partnerAttackTimer < PartnerAttackInterval) return;
            // modo/alvo do painel (Seguir = nunca ataca; Passivo = só revida; Defensivo = só quem ameaça o grupo)
            var e = SelectPartnerTarget(pt.position);
            if (e == null) return;

            var partnerProfile = WeaponBasicAttackDynamics.ResolveForUnit(p, _scene?.PartnerWeapon?.ActiveRightModelPath);
            bool partnerRanged = partnerProfile != null && partnerProfile.IsRanged;
            float partnerReach = partnerRanged
                ? (partnerProfile.ReachMeters + TargetBodyRadius(e))
                : (e.IsBoss ? 5.5f : 3.5f + EffectiveTargetBodyRadius(e));
            if (FlatDist(pt.position, EnemyPos(e)) > partnerReach) return;
            if (!HasClearAttackLineOfSightForTarget(pt.position, e, pt)) return;

            _partnerAttackTimer = 0f;
            // Skill PRÓPRIA do herói que está no slot de parceiro (barra, recarga e MP dele) — nunca o Corte Solar fixo do Korr.
            var partnerSkill = TryConsumeCompanionOwnSkill(p, e, PartnerAi ?? new PartnerAiSettings());
            bool special = partnerSkill != null;

            // Golpe do parceiro com tempo medido: o dano (ou disparo de projétil 3D) sai no impacto (~0,24–0,28 s)
            float impact = 0f;
            var pa = _scene.PartnerAnimator;
            if (special && pa != null)
            {
                impact = PlayCompanionSkillGesture(pa, partnerSkill);
            }
            else if (pa != null)
            {
                string clipName;
                HeroMotionState st;
                if (partnerRanged)
                {
                    clipName = ResolveWeaponAwareComboClip(pa, 0, partnerProfile, out st, p?.EquippedWeaponId);
                }
                else
                {
                    var c = pa.GetLoadedClip(HeroMotionState.MeleeDownwardAttack);
                    clipName = c != null ? HeroAnimationController.GetResourceNameOfClip(c) : null;
                    st = HeroMotionState.MeleeDownwardAttack;
                }
                var info = !string.IsNullOrEmpty(clipName)
                    ? pa.PlayCycleAction(clipName, st,
                        AttackTimingRules.ImpactSecondsFor(PartnerAttackInterval, BasicAttackInterval,
                            partnerProfile != null ? AttackTimingRules.TempoFor(partnerProfile.WeaponKind) : AttackTempoClass.Standard, special),
                        PartnerAttackInterval, "partner_attack", EnemyPos(e), 0.10f) // mesmo ritmo do herói (ciclo cheio)
                    : default;
                if (info.Valid) impact = info.ImpactSeconds;
            }
            Color partnerTrailColor = partnerRanged
                ? new Color(partnerProfile.PrimaryR, partnerProfile.PrimaryG, partnerProfile.PrimaryB)
                : LavaBladeLook.LavaHot;
            var partnerCastSpec = special ? CharacterActionProfileCatalog.GetSkillChoreography(partnerSkill.SkillId) : null;
            if (partnerCastSpec != null) partnerTrailColor = partnerCastSpec.PrimaryColor;
            _scene.PartnerWeapon?.TriggerWeaponSwingTrail(impact + (special ? 0.22f : 0.16f), partnerTrailColor, special ? 1.55f : 1.30f);
            if (special) PlayCompanionSkillVfx(partnerSkill, pt, e);

            var target = e;
            if (special)
            {
                var caster = p;
                var casterBody = pt;
                var sk = partnerSkill;
                float skillReach = partnerReach + 6f;
                _pendingHits.Add(new PendingHit { Timer = impact, Apply = () => ApplyCompanionHit(caster, casterBody, target, sk, partnerProfile, skillReach, PartnerThreatId) });
            }
            else if (partnerRanged)
            {
                _pendingHits.Add(new PendingHit
                {
                    Timer = impact,
                    Apply = () =>
                    {
                        var curP = PartnerUnit;
                        var curPt = _scene.PartnerTransform;
                        if (curP == null || curPt == null || curP.IsDowned || curP.CurrentHp <= 0 || !IsAlive(target)) return;
                        Vector3 aimPos = EnemyPos(target) + Vector3.up * Mathf.Clamp(target.Height * 0.55f, 0.85f, 2.4f);
                        var runner = WeaponBasicProjectileRunner.EnsureFor(this);
                        if (runner == null)
                        {
                            ApplyPartnerStrike(target, partnerProfile);
                            return;
                        }
                        runner.LaunchWeaponBurst(
                            partnerProfile,
                            useOffHand => WeaponBasicProjectileRunner.ResolveWeaponLaunchOrigin(curPt, _scene.PartnerWeapon, _scene.PartnerAnimator, partnerProfile, aimPos, useOffHand),
                            aimPos,
                            () => IsAlive(target) ? EnemyPos(target) + Vector3.up * Mathf.Clamp(target.Height * 0.55f, 0.85f, 2.4f) : (Vector3?)null,
                            (shotIdx, totalShots, _) => ApplyPartnerStrike(target, partnerProfile, totalShots > 1 ? 1.12f / totalShots : 1f));
                    }
                });
            }
            else
            {
                _pendingHits.Add(new PendingHit { Timer = impact, Apply = () => ApplyPartnerStrike(target, partnerProfile) });
            }
        }

        /// <summary>Golpe básico do parceiro (skills próprias passam por ApplyCompanionHit).</summary>
        private void ApplyPartnerStrike(WorldEnemy target, WeaponBasicAttackProfile partnerProfile, float shotScale = 1f)
        {
            if (target == null) return;
            ApplyPartnerHit(target, partnerProfile, shotScale);
        }

        private void ApplyPartnerHit(WorldEnemy e, WeaponBasicAttackProfile partnerProfile = null, float shotScale = 1f)
        {
            var p = PartnerUnit;
            var pt = _scene.PartnerTransform;
            if (p == null || pt == null || p.IsDowned || p.CurrentHp <= 0 || !IsAlive(e)) return;
            bool partnerRanged = partnerProfile != null && partnerProfile.IsRanged;
            float partnerMeleeReach = e.IsBoss ? 5.5f : (3.5f + EffectiveTargetBodyRadius(e));
            if (!partnerRanged && FlatDist(pt.position, EnemyPos(e)) > partnerMeleeReach + WhiffExtraMeters) return;

            ElementType el = partnerRanged ? partnerProfile.ImpactElement : ElementType.Physical;
            int offense = WeaponBasicAttackDynamics.ResolveOffenseStat(p, el, partnerProfile != null && partnerProfile.UsesMagicStat);
            float pY = pt.position.y;
            float eY = e.IsBoss ? _bossGroundY : e.GroundY;
            int dmg;
            var formProfile = Session != null ? Session.ActivePartyFormationProfile : null;
            float formOffenseMult = formProfile != null
                ? ((el != ElementType.Physical || (partnerProfile != null && partnerProfile.UsesMagicStat))
                    ? formProfile.MagicalDamageMult
                    : formProfile.PhysicalDamageMult)
                : 1f;
            if (e.IsBoss)
            {
                if (e.Boss.Brain.IsVanishedInSpecial) return;
                int raw = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(p.Level, e.Boss.Brain.Level, offense, e.Boss.Brain.DefensePower);
                if (shotScale < 0.99f) raw = Mathf.Max(1, Mathf.RoundToInt(raw * shotScale));
                if (Mathf.Abs(formOffenseMult - 1f) > 0.001f) raw = Mathf.Max(1, Mathf.RoundToInt(raw * formOffenseMult));
                raw = WetEnvironmentElementalRules.ApplyToDamage(raw, el, null, WorldWeatherCombatContext.EffectiveWetness01, out _);
                dmg = e.Boss.Brain.TakeDamage(raw, pY, eY, ResolvePartnerBossZone());
                e.Hp = e.Boss.Brain.CurrentHp;
            }
            else
            {
                float h = TacticalTerrainRules.ComputeHeightAdvantageMultiplier(pY, eY);
                dmg = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(p.Level, e.Level, offense, e.Def, false, h);
                if (shotScale < 0.99f) dmg = Mathf.Max(1, Mathf.RoundToInt(dmg * shotScale));
                if (Mathf.Abs(formOffenseMult - 1f) > 0.001f) dmg = Mathf.Max(1, Mathf.RoundToInt(dmg * formOffenseMult));
                dmg = WetEnvironmentElementalRules.ApplyToDamage(dmg, el, null, WorldWeatherCombatContext.EffectiveWetness01, out _);
                if (!(e.IsJackpotGoblin && e.JackpotActor != null) && TryArmedDefend(e, pt.position, ref dmg)) return;
                if (!TryApplyJackpotEnemyDamage(e, dmg))
                {
                    if (e.IsStrategicMiniBoss)
                        ApplyStrategicMiniBossDamageMitigation(e, ref dmg, false, false);
                    e.Hp = Mathf.Max(0, e.Hp - dmg);
                    if (e.IsStrategicMiniBoss && e.Hp > 0)
                        TryApplyStrategicMiniBossReflect(e, dmg, attackerIsPartner: true);
                }
            }
            if (!e.IsBoss && e.Hp > 0)
            {
                if (e.AttackImpactTimer < 0f) e.Anim?.TriggerTimedHitReact(pt.position);
                e.Crab?.PlayHit();
                e.Wolf?.PlayHit();
                e.CustomAnim?.PlayHit();
            }
            RegisterEnemyDamageAggro(e, EnemyPriorityTargetKind.Partner, pt.position, dmg);
            if (dmg > 0 && e == _headerShownEnemy && _targetHeader != null)
                _targetHeader.TriggerHitFeedback(dmg, false);
            FloatingDamageNumberSystem.SpawnAtWorldAnchor(EnemyPos(e) + Vector3.up * Mathf.Min(e.Height, 3.2f), dmg,
                FloatingDamageNumberSystem.ResolveKindFromHit(null, el, partnerProfile != null && partnerProfile.UsesMagicStat), anchorIsFeet: false);
            if (e.Hp <= 0) OnEnemyKilled(e, p); // o parceiro matou: o drop usa a Sorte DELE
        }

        /// <summary>
        /// 1ª Prioridade Universal de IA: ao receber dano (do Herói ou de qualquer Aliado),
        /// o monstro vira NA HORA em quem está batendo nele, sai de Idle/Return imediatamente e foca no atacante!
        /// </summary>
        private void RegisterEnemyDamageAggro(WorldEnemy e, EnemyPriorityTargetKind attackerKind, Vector3 attackerPos, int dealt, string threatIdOverride = null)
        {
            if (e == null) return;
            e.ShowBarTimer = 4f;
            string unitId = !string.IsNullOrEmpty(threatIdOverride) ? threatIdOverride
                : attackerKind == EnemyPriorityTargetKind.Partner ? PartnerUnitId
                : (attackerKind == EnemyPriorityTargetKind.ExtraAlly ? ExtraAllyThreatId : HeroUnitId);
            float amount = Mathf.Max(1f, dealt);
            e.Enmity.AddEnmity(unitId, amount * 0.45f, amount * 1.10f);

            e.LastAttackerKind = attackerKind;
            e.LastAttackerTimer = EnemyAggroPriorityRules.RecentAttackerMemorySeconds;

            if (!e.IsBoss && e.Hp > 0 && e.T != null)
            {
                bool wasIdleOrReturning = e.State == EnemyState.Idle || e.State == EnemyState.Return;
                if (wasIdleOrReturning)
                {
                    e.State = EnemyState.Chase;
                    e.RepathTimer = 0f;
                    e.Wandering = false;
                    e.Looking = false;
                    e.Awareness = MonsterAwareness.Engaged;
                    e.UnseenSeconds = 0f;
                    UpdateCombatStanceFlag(e);
                    FloatingDamageNumberSystem.SpawnAtWorldAnchor(e.T.position + Vector3.up * (e.Height + 0.3f), 0, DamagePopupKind.Status, false, false, "!", anchorIsFeet: false);
                }
                else if (e.Awareness != MonsterAwareness.Engaged)
                {
                    e.Awareness = MonsterAwareness.Engaged;
                    e.UnseenSeconds = 0f;
                    UpdateCombatStanceFlag(e);
                }

                // Vira instantaneamente para quem acabou de bater nele!
                if (e.AttackImpactTimer < 0f)
                {
                    Vector3 p = e.T.position;
                    float wantYaw = MonsterPerceptionRules.YawTo(p.x, p.z, attackerPos.x, attackerPos.z);
                    e.T.rotation = Quaternion.Euler(0f, wantYaw, 0f);
                }
            }
        }

        private const float CrystalBeetleAlphaWarningRadiusMeters = 20f;
        private const float CenarioCMiniBossWarningRadiusMeters = 18f;

        private string ResolveCenarioCMiniBossWarningId(WorldEnemy e)
        {
            if (e == null || e.IsBoss || e.IsStrategicMiniBoss) return null;
            if (_scene == null || _scene.SceneKind != KharDunSceneKind.CenarioC_CidadeDoKoorEColosso) return null;

            string sock = e.SocketName ?? string.Empty;
            if (KharDunCrabRules.IsCrystalBeetleAlphaSocketOrSpecies(sock)
                || KharDunCrabRules.IsCrystalBeetleAlphaSocketOrSpecies(e.SpeciesId))
                return BossBuffWarningCatalog.CrystalBeetleAlphaId;
            if (string.Equals(sock, BossBuffWarningCatalog.CenarioCDeepGolemId, StringComparison.OrdinalIgnoreCase))
                return BossBuffWarningCatalog.CenarioCDeepGolemId;
            if (string.Equals(sock, BossBuffWarningCatalog.CenarioCAbyssScarabId, StringComparison.OrdinalIgnoreCase))
                return BossBuffWarningCatalog.CenarioCAbyssScarabId;
            if (string.Equals(sock, KharDunCrabRules.ScarabGeneralSocketName, StringComparison.OrdinalIgnoreCase)
                || KharDunCrabRules.IsScarabGeneralName(e.SpeciesId))
                return BossBuffWarningCatalog.ScarabGeneralId;
            if (string.Equals(sock, "Socket_MiniBoss_C_Gate", StringComparison.OrdinalIgnoreCase)
                || string.Equals(e.SpeciesId, BossBuffWarningCatalog.StoneColossusGeneralId, StringComparison.OrdinalIgnoreCase))
                return BossBuffWarningCatalog.StoneColossusGeneralId;

            return null;
        }

        private bool TryTriggerCenarioCMiniBossBuffWarning(Vector3 heroPos)
        {
            if (_scene == null || _scene.SceneKind != KharDunSceneKind.CenarioC_CidadeDoKoorEColosso) return false;
            if (_heroDeathTimer > 0f || _heroInSafeArea || ShouldSuppressMiniBossOverlay()) return false;
            if (BossBuffWarningModalOverlay.IsAnyOpen || Session == null) return false;

            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || e.T == null || !IsAlive(e)) continue;
                if (e.State == EnemyState.Dead || e.State == EnemyState.Dying || !e.T.gameObject.activeInHierarchy) continue;

                string warningId = ResolveCenarioCMiniBossWarningId(e);
                if (string.IsNullOrEmpty(warningId)) continue;

                bool isAlpha = string.Equals(warningId, BossBuffWarningCatalog.CrystalBeetleAlphaId, StringComparison.OrdinalIgnoreCase);
                float triggerRadius = isAlpha ? CrystalBeetleAlphaWarningRadiusMeters : CenarioCMiniBossWarningRadiusMeters;
                bool engaged = e.State == EnemyState.Chase || e.State == EnemyState.Attack;
                if (!engaged && FlatDist(heroPos, e.T.position) > triggerRadius) continue;

                if (!BossBuffWarningModalOverlay.CanTriggerForBoss(Session, warningId, false)) continue;

                if (BossBuffWarningModalOverlay.TryShowForBoss(
                        Session,
                        warningId,
                        fallbackDisplayName: e.Name,
                        fallbackLevel: e.Level,
                        isFinalBoss: false,
                        isBossDefeated: false,
                        isKoorCenarioC: true))
                {
                    return true;
                }
            }
            return false;
        }

        // ===== IA dos inimigos comuns / Generais =====
        private void TickEnemies(float dt)
        {
            if (BossBuffWarningModalOverlay.IsAnyOpen) return;
            Vector3 heroPos = HeroPos;
            bool heroDead = _heroDeathTimer > 0f;
            if (!heroDead && TryTriggerCenarioCMiniBossBuffWarning(heroPos)) return;
            var hero = Hero;
            bool heroTeleported = DetectHeroTeleport(heroPos);
            BeginEnemyMovementTick(dt); // escalonamento do repath, agentes de separação e slots do cerco

            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e.T == null) continue;
                if (e.IsGenesisNode) { e.ShowBarTimer = Mathf.Max(e.ShowBarTimer, 1f); continue; } // Nódulo Vital: estático, sem IA
                if (TickJackpotEnemy(e, dt)) continue; // Coletor Dourado (Jackpot): nunca ataca, fuga controlada pelo JackpotGoblinRuntimeActor
                if (TickEnemyRespawn(e, dt))
                {
                    if (e.IsPhysicsLevitated) ForceRestoreEnemyGround(e);
                    e.PhysicsTimeScale = 1f;
                    continue; // Dead (ou acabou de renascer): relógio de renascimento
                }
                if (TickEmergence(e, dt))
                {
                    if (e.IsPhysicsLevitated) ForceRestoreEnemyGround(e);
                    e.PhysicsTimeScale = 1f;
                    continue;    // saindo da terra: sem IA, invulnerável
                }
                e.ShowBarTimer = Mathf.Max(0f, e.ShowBarTimer - dt);

                if (e.State == EnemyState.Dying)
                {
                    if (e.IsPhysicsLevitated) ForceRestoreEnemyGround(e);
                    e.PhysicsTimeScale = 1f;
                    if (e.IsStrategicMiniBoss && e.MiniBossAnim != null)
                        e.MiniBossAnim.TickAnimation(dt, 0f, 0f, false, e.MiniBossAnimPhase);
                    e.DyingTimer -= dt;
                    if (e.DyingTimer <= 0f) { e.State = EnemyState.Dead; e.T.gameObject.SetActive(false); }
                    continue;
                }

                // Auto-cura de integridade física: garante que nenhum inimigo fique preso no ar ou dilatado sem magia ativa
                if (e.IsPhysicsLevitated && !IsEnemyActivelyLevitatedByPhysicsSpell(e))
                    ForceRestoreEnemyGround(e);
                if (e.PhysicsTimeScale < 0.999f && !IsEnemyActivelyTimeDilatedByPhysicsSpell(e))
                    e.PhysicsTimeScale = 1f;

                float enemyDt = dt * Mathf.Clamp(e.PhysicsTimeScale, 0.05f, 1f);
                if (e.IsStrategicMiniBoss)
                    TickStrategicMiniBossTimers(e, enemyDt);
                e.Enmity.Tick(enemyDt);

                if (e.IsPhysicsLevitated)
                {
                    e.AttackImpactTimer = -1f;
                    e.HasPendingArmedAction = false;
                    e.Knockback = Vector3.zero;
                    e.Velocity = Vector3.zero;
                    e.AttackCd = Mathf.Max(e.AttackCd, 0.25f);
                    if (e.MiniBossCastingSkillIndex >= 0 || e.PendingCustomSkill != null)
                        AbortStrategicMiniBossCast(e, clearDefend: false);
                    continue;
                }

                if (e.Knockback.sqrMagnitude > 0.0004f) ApplyKnockback(e, enemyDt);
                // Só param se o herói morrer ou se teletransportar/trocar de cena (nunca por distância ou tempo)
                if (MonsterPerceptionRules.ShouldDropAggro(heroDead, heroTeleported, false) && (e.State == EnemyState.Chase || e.State == EnemyState.Attack || e.Awareness != MonsterAwareness.Unaware))
                {
                    e.AttackImpactTimer = -1f;
                    AbortStrategicMiniBossCast(e, clearDefend: true);
                    if (e.State == EnemyState.Idle) ResetAwareness(e); else BeginReturn(e);
                }
                if (TickMindControlledEnemy(e, enemyDt)) continue; // Confuse/Charm

                switch (e.State)
                {
                    case EnemyState.Idle:
                        // Percepção (cone + distância + linha de visada / proximidade 360°): atento em guarda ou engaja
                        TickIdleAwareness(e, enemyDt, heroPos, heroDead || _heroInSafeArea);
                        break;
                    case EnemyState.Chase:
                    case EnemyState.Attack:
                        TickEnemyCombat(e, enemyDt);
                        break;
                    case EnemyState.Return:
                        float returnSpeed = (e.Crab != null && !e.Crab.WalkForward)
                            ? Mathf.Min(6.0f, e.MoveSpeed * 1.22f)
                            : 6.0f;
                        if (FollowPath(e, e.Home, returnSpeed, 0.6f, enemyDt))
                        {
                            e.State = EnemyState.Idle;
                            e.Velocity = Vector3.zero;
                            ResetAwareness(e);
                            AbortStrategicMiniBossCast(e, clearDefend: true);
                            e.MiniBossSustainedFocusTimer = 0f;
                            e.Hp = e.MaxHp;
                            if (_enemyStatus.TryGetValue(e, out var retStatus)) DropEnemyStatus(e, retStatus);
                            e.LastTargetTransform = null;
                            e.AttackTargetKind = EnemyPriorityTargetKind.None;
                            e.AttackOnPartner = false;
                            e.Enmity.ResetEnmity(HeroUnitId);
                            e.Enmity.ResetEnmity(PartnerUnitId);
                            e.Enmity.ResetEnmity(ExtraAllyThreatId);
                        }
                        break;
                }
            }
            EndEnemyMovementTick(dt); // bando (aggro social) + ninguém dentro de ninguém
            TickStrategicMiniBossOverlay(dt, heroPos);
            ReapplyActivePhysicsLevitationTransforms();
        }

        /// <summary>Empurrão do golpe: ~0,12 s, só por chão andável (nunca atravessa parede/penhasco).</summary>
        private void ApplyKnockback(WorldEnemy e, float dt)
        {
            var nav = Nav;
            Vector3 p = e.T.position;
            Vector3 step = e.Knockback * Mathf.Clamp01(dt / 0.12f * 1.6f);
            // Stagger dirigido pela animação: o empurrão segue a curva de recuo do clip de reação (o corpo anda quando
            // o pé apoiado do clip empurra), em vez de 0,12 s deslizando com os pés parados.
            if (e.Anim != null && e.Anim.TryGetStaggerProgress(out float prog))
            {
                if (prog < e.StaggerProgress) e.StaggerProgress = 0f; // nova reação
                float frac = e.StaggerProgress >= 0.999f ? 1f : Mathf.Clamp01((prog - e.StaggerProgress) / (1f - e.StaggerProgress));
                e.StaggerProgress = prog;
                step = e.Knockback * frac;
            }
            else e.StaggerProgress = 0f;
            if (step.magnitude > e.Knockback.magnitude) step = e.Knockback;
            e.Knockback -= step;
            if (e.Knockback.sqrMagnitude < 0.0004f) e.Knockback = Vector3.zero;
            float moveLen = Mathf.Sqrt(step.x * step.x + step.z * step.z);
            if (moveLen <= 1e-5f) return;

            GetEnemyBodyCapsule(e, out float bodyR, out float bodyH);
            Transform hero = _scene != null ? _scene.HeroTransform : null;
            Transform partner = _scene != null ? _scene.PartnerTransform : null;
            Transform extraAlly = _scene != null ? _scene.ExtraAllyTransform : null;

            int steps = Mathf.Max(1, Mathf.CeilToInt(moveLen / Mathf.Max(0.2f, bodyR * 0.5f)));
            float curX = p.x, curZ = p.z;
            for (int s = 1; s <= steps; s++)
            {
                float t = s / (float)steps;
                float candX = p.x + step.x * t;
                float candZ = p.z + step.z * t;
                if (nav != null && !nav.CanMoveWorld(curX, curZ, candX, candZ))
                {
                    e.Knockback = Vector3.zero;
                    break;
                }
                if (CharacterCollisionSweep.IsMoveBlockedBySolid(
                        new Vector3(curX, e.GroundY, curZ),
                        new Vector3(candX, e.GroundY, candZ),
                        e.GroundY, bodyR, bodyH,
                        CharacterCollisionSweep.DefaultMaxStepUpMeters,
                        e.T, hero, partner, extraAlly))
                {
                    e.Knockback = Vector3.zero;
                    break;
                }
                curX = candX;
                curZ = candZ;
            }

            if (Mathf.Abs(curX - p.x) <= 1e-5f && Mathf.Abs(curZ - p.z) <= 1e-5f) return;
            float gridY = nav != null && nav.WorldToCell(curX, curZ, out int gx, out int gy) ? nav.CellWorldY(gx, gy) : e.GroundY;
            float groundY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(new Vector3(curX, gridY, curZ), gridY, e.T, hero, 0.6f);
            e.GroundY = groundY;
            e.T.position = new Vector3(curX, groundY + e.FootOffsetY, curZ);
            SyncSteerAgent(e);
        }

        private void TickEnemyCombat(WorldEnemy e, float dt)
        {
            Vector3 p = e.T.position;
            // Mayke t417u: durante PillarWar (e.IsPuzzleWave) os monstros nunca desistem / não sofrem leash.
            if (!e.IsPuzzleWave && EnemyPersistenceRules.ShouldLeashByDistance(FlatDist(p, e.Home), LeashMeters))
            { e.AttackImpactTimer = -1f; BeginReturn(e); return; }

            // Ataque telegrafado em andamento: o inimigo termina o golpe; o dano sai no impacto se o alvo ainda estiver perto
            // Mayke t417u: "os bichos NUNCA DESISTEM" — sem leash, sem distância máxima, sem timeout de aggro.
            if (e.Awareness != MonsterAwareness.Engaged) { e.Awareness = MonsterAwareness.Engaged; e.UnseenSeconds = 0f; UpdateCombatStanceFlag(e); }
            // Recargas correm sempre que engajado: intervalo de início a início (antes parava no telegrafado → ciclo 2,55 s)
            e.AttackCd -= dt;
            e.LungeCd -= dt;
            if (e.LastAttackerTimer > 0f) e.LastAttackerTimer = Mathf.Max(0f, e.LastAttackerTimer - dt);
            if (e.IsRangedFireWolf && e.WolfSpecialSkillCd > 0f) e.WolfSpecialSkillCd -= dt;
            // (golpe em andamento: encara e ACOMPANHA o alvo — passo de entrada / bote)
            if (e.AttackImpactTimer >= 0f)
            {
                Vector3 wt = StrikeTargetPos(e);
                FaceTowards(e, wt, dt);
                if (!e.IsRangedFireWolf)
                    StepStrikeTowards(e, wt, dt);
                e.AttackImpactTimer -= dt;
                if (e.AttackImpactTimer < 0f)
                {
                    ResolveEnemyAttack(e);
                    // Combo duplo: o 2º golpe sai colado no impacto do 1º (passo de entrada curto)
                    if (!e.IsRangedFireWolf && e.ComboHitsLeft > 0 && IsAlive(e) && e.State == EnemyState.Attack && _heroDeathTimer <= 0f && !IsCrowdControlled(e))
                    {
                        e.ComboHitsLeft--;
                        e.StrikeTraveled = 0f;
                        e.StrikeMaxTravel = MonsterAggressionRules.StepInMaxMeters * 0.6f;
                        e.AttackImpactTimer = StartEnemyAttackAnimation(e, wt, MonsterAttackMove.ComboDuplo, 1);
                    }
                }
                return;
            }

            var nav = Nav;
            Vector3 myFeet = GroundAt(e);
            Transform heroTf = _scene != null ? _scene.HeroTransform : null;
            Transform partnerTf = _scene != null ? _scene.PartnerTransform : null;
            Transform extraTf = _scene != null ? _scene.ExtraAllyTransform : null;

            var partner = PartnerUnit;
            var extra = _scene != null ? _scene.ExtraAllyUnit : null;
            bool heroOk = _heroDeathTimer <= 0f && Hero != null && !Hero.IsDowned && Hero.CurrentHp > 0;
            bool partnerOk = partner != null && !partner.IsDowned && partner.CurrentHp > 0
                && partnerTf != null && partnerTf.gameObject.activeInHierarchy;
            bool extraOk = extra != null && !extra.IsDowned && extra.CurrentHp > 0
                && extraTf != null && extraTf.gameObject.activeInHierarchy
                && extraTf != heroTf && extraTf != partnerTf
                && !ReferenceEquals(extra, Hero) && !ReferenceEquals(extra, partner);

            Vector3 heroPos = HeroPos;
            Vector3 heroFeet = new Vector3(heroPos.x, _scene != null ? _scene.CurrentHeroGroundY : heroPos.y, heroPos.z);
            Vector3 partnerPos = partnerOk ? partnerTf.position : heroPos;
            Vector3 partnerFeet = partnerOk
                ? new Vector3(partnerPos.x, partnerPos.y - (_scene != null ? _scene.PartnerFootOffsetY : 0f), partnerPos.z)
                : heroFeet;
            Vector3 extraPos = extraOk ? extraTf.position : heroPos;
            Vector3 extraFeet = extraOk
                ? new Vector3(extraPos.x, extraPos.y - (_scene != null ? _scene.ExtraAllyFootOffsetY : 0f), extraPos.z)
                : heroFeet;

            e.TargetNavCheckTimer -= dt;
            bool refreshNav = e.TargetNavCheckTimer <= 0f;
            if (refreshNav) e.TargetNavCheckTimer = 0.35f;

            _smartTargetCandidates.Clear();
            bool heroPhysLos = false;
            bool partnerPhysLos = false;
            bool extraPhysLos = false;

            if (heroOk)
            {
                float heroDist = FlatDist(p, heroPos);
                heroPhysLos = HasFullBodyLineOfSight(e, myFeet, heroFeet, heroTf);
                bool heroNav = EvaluateCandidateNavPath(e, nav, p, myFeet, heroPos, heroFeet, heroTf, heroDist, heroPhysLos, refreshNav, ref e.CachedHeroNavPath);
                float heroBlocked = e.LastTargetTransform == heroTf ? e.TargetBlockedSeconds : 0f;
                _smartTargetCandidates.Add(new SmartTargetCandidate(EnemyPriorityTargetKind.Hero, true, heroPhysLos, heroNav, heroDist, heroBlocked));
            }
            if (partnerOk)
            {
                float partnerDist = FlatDist(p, partnerPos);
                partnerPhysLos = HasFullBodyLineOfSight(e, myFeet, partnerFeet, partnerTf);
                bool partnerNav = EvaluateCandidateNavPath(e, nav, p, myFeet, partnerPos, partnerFeet, partnerTf, partnerDist, partnerPhysLos, refreshNav, ref e.CachedPartnerNavPath);
                float partnerBlocked = e.LastTargetTransform == partnerTf ? e.TargetBlockedSeconds : 0f;
                _smartTargetCandidates.Add(new SmartTargetCandidate(EnemyPriorityTargetKind.Partner, true, partnerPhysLos, partnerNav, partnerDist, partnerBlocked));
            }
            if (extraOk)
            {
                float extraDist = FlatDist(p, extraPos);
                extraPhysLos = HasFullBodyLineOfSight(e, myFeet, extraFeet, extraTf);
                bool extraNav = EvaluateCandidateNavPath(e, nav, p, myFeet, extraPos, extraFeet, extraTf, extraDist, extraPhysLos, refreshNav, ref e.CachedExtraNavPath);
                float extraBlocked = e.LastTargetTransform == extraTf ? e.TargetBlockedSeconds : 0f;
                _smartTargetCandidates.Add(new SmartTargetCandidate(EnemyPriorityTargetKind.ExtraAlly, true, extraPhysLos, extraNav, extraDist, extraBlocked));
            }

            // Prioridade inteligente (3 vias): 1º quem bateu (salvo bloqueado sem caminho com outro alvo aberto); 2º alcançável + mais próximo
            EnemyPriorityTargetKind prioTarget = _smartTargetCandidates.Count > 0
                ? MonsterIntelligentAggroAndSteeringRules.SelectSmartCombatTarget(
                    e.LastAttackerKind, e.LastAttackerTimer, _smartTargetCandidates)
                : EnemyPriorityTargetKind.None;

            EnemyPriorityTargetKind targetKind;
            Transform tt;
            Vector3 tp;
            Vector3 targetFeet;
            bool physicalLos;
            if (prioTarget == EnemyPriorityTargetKind.ExtraAlly && extraOk)
            {
                targetKind = EnemyPriorityTargetKind.ExtraAlly;
                tt = extraTf;
                tp = extraPos;
                targetFeet = extraFeet;
                physicalLos = extraPhysLos;
            }
            else if (prioTarget == EnemyPriorityTargetKind.Partner && partnerOk)
            {
                targetKind = EnemyPriorityTargetKind.Partner;
                tt = partnerTf;
                tp = partnerPos;
                targetFeet = partnerFeet;
                physicalLos = partnerPhysLos;
            }
            else if (heroOk || (!partnerOk && !extraOk))
            {
                targetKind = EnemyPriorityTargetKind.Hero;
                tt = heroTf;
                tp = heroPos;
                targetFeet = heroFeet;
                physicalLos = heroOk ? heroPhysLos : HasFullBodyLineOfSight(e, myFeet, heroFeet, heroTf);
            }
            else if (partnerOk)
            {
                targetKind = EnemyPriorityTargetKind.Partner;
                tt = partnerTf;
                tp = partnerPos;
                targetFeet = partnerFeet;
                physicalLos = partnerPhysLos;
            }
            else
            {
                targetKind = EnemyPriorityTargetKind.ExtraAlly;
                tt = extraTf;
                tp = extraPos;
                targetFeet = extraFeet;
                physicalLos = extraPhysLos;
            }

            bool targetPartner = targetKind == EnemyPriorityTargetKind.Partner;
            bool switchedTarget = e.LastTargetTransform != null && e.LastTargetTransform != tt;
            e.LastTargetTransform = tt;
            e.AttackTargetKind = targetKind;
            e.AttackOnPartner = targetPartner;
            if (switchedTarget)
            {
                e.TargetBlockedSeconds = 0f;
                e.EngagedSenseTimer = 0f;
                e.HasProgressInit = false;
                e.Path.Clear();
                e.HasPathGoal = false;
                e.RepathTimer = 0f;
            }

            // Sem visão: vai até a última posição conhecida e depois segue rastreando o alvo pelo grid (nunca desiste)
            bool seen = TickEngagedSight(e, tp, dt);
            Vector3 huntGoal = HuntGoal(e, tp, seen);
            float dist = FlatDist(p, tp);

            if (TickCustomMonsterSkill(e, tp, dist, targetPartner, dt)) return;
            if (e.IsStrategicMiniBoss && TickStrategicMiniBossCombat(e, tp, dist, targetPartner, dt)) return;

            bool targetStealthed = targetKind == EnemyPriorityTargetKind.Hero && HeroInvisibleToSight();
            bool directVisible = seen || (physicalLos && !targetStealthed);

            // Lobo Vulcânico RANGED: ataca de longe cuspindo fogo + ativa habilidade especial Rajada de Magma!
            if (e.IsRangedFireWolf)
            {
                bool hasLos = physicalLos && (directVisible || HasLineOfSight(e, tp));
                if (dist > e.AttackRange || !hasLos)
                {
                    e.State = EnemyState.Chase;
                    float wolfStop = Mathf.Max(2.5f, e.AttackRange * 0.72f);
                    Vector3 wolfGoal = !physicalLos && dist <= e.AttackRange + 2.2f
                        ? ComputeVantageGoalWhenBlocked(e, tp, out wolfStop)
                        : huntGoal;
                    FollowPath(e, wolfGoal, MonsterAggressionRules.ChaseSpeed(e.MoveSpeed, dist), wolfStop, dt);
                    return;
                }

                e.State = EnemyState.Attack;
                // Recuo tático sem deslizar (Mayke pt499u): longe demais do ideal → vira de costas e ANDA;
                // pouco → passos curtos de ré encarando o alvo (as pernas procedurais dão os passos para trás).
                if (TickWolfRetreat(e, p, tp, dist, dt)) return;

                if (e.AttackCd > 0f || IsCrowdControlled(e)) return;
                BeginWolfRangedFireAttack(e, tp, targetPartner, dist, targetKind);
                return;
            }

            bool attackLos = physicalLos || HasDirectAttackLineOfSight(e, myFeet, tp, tt);
            if (dist > e.AttackRange || !attackLos)
            {
                // Bote (gap-closer): alvo a até 4,5 m — somente se o corpo inteiro passar livre sem colidir em prop/quina
                if (physicalLos
                    && !IsCrowdControlled(e)
                    && MonsterAggressionRules.ShouldLunge(dist, e.AttackRange, e.AttackCd, e.LungeCd)
                    && MonsterAggressionRules.ShouldLungeSafe(dist, e.AttackRange, e.AttackCd, e.LungeCd, IsClearFullBodyLunge(e, tp, tt)))
                {
                    e.State = EnemyState.Attack;
                    BeginEnemyStrike(e, tp, targetPartner, true, targetKind);
                    return;
                }
                e.State = EnemyState.Chase;
                float chaseStop = 0.8f; // sem visão: vai até a última posição conhecida
                Vector3 chaseGoal = huntGoal;
                if (directVisible && physicalLos)
                {
                    chaseGoal = ChaseGoal(e, tp, out chaseStop); // slot do cerco
                }
                else if (!attackLos && dist <= e.AttackRange + 2.2f)
                {
                    chaseGoal = ComputeVantageGoalWhenBlocked(e, tp, out chaseStop); // flanqueia obstáculo no meio da sala
                }
                FollowPath(e, chaseGoal, MonsterAggressionRules.ChaseSpeed(e.MoveSpeed, dist), chaseStop, dt); // arrancada quando longe
                return;
            }

            e.State = EnemyState.Attack;
            bool repositioning = AttackShuffleOrBrake(e, tp, dt); // troca de flanco entre golpes / freia em guarda
            if (!repositioning) FaceTowards(e, tp, dt);           // em guarda: encara o alvo sem parar

            if (e.AttackCd > 0f || IsCrowdControlled(e)) return;
            BeginEnemyStrike(e, tp, targetPartner, false, targetKind);
        }

        private static bool EvaluateCandidateNavPath(
            WorldEnemy e,
            WalkGridNavGraph nav,
            Vector3 enemyPos,
            Vector3 enemyFeet,
            Vector3 candPos,
            Vector3 candFeet,
            Transform candTf,
            float candDist,
            bool candPhysLos,
            bool refreshNav,
            ref bool cachedNav)
        {
            if (Mathf.Abs(enemyFeet.y - candFeet.y) > 3.5f && !(e.IsRangedFireWolf && candDist <= e.AttackRange && candPhysLos))
            {
                cachedNav = false;
                return false;
            }
            if (candPhysLos && (nav == null || EnemyCrowdSteering.HasWorldLineOfSight(nav, enemyPos.x, enemyPos.z, candPos.x, candPos.z, 0f)))
            {
                cachedNav = true;
                return true;
            }
            if (nav == null)
            {
                cachedNav = true;
                return true;
            }
            if (refreshNav)
            {
                cachedNav = nav.FindPathWorld(enemyPos.x, enemyPos.z, candPos.x, candPos.z, null);
                return cachedNav;
            }
            if (e.LastTargetTransform == candTf && e.Path.Count > 0 && e.PathIdx < e.Path.Count)
            {
                cachedNav = true;
                return true;
            }
            return cachedNav;
        }

        private void BeginWolfRangedFireAttack(WorldEnemy e, Vector3 tp, bool targetPartner, float dist, EnemyPriorityTargetKind targetKind = EnemyPriorityTargetKind.None)
        {
            EnemyPriorityTargetKind effectiveKind = targetKind != EnemyPriorityTargetKind.None
                ? targetKind
                : (targetPartner ? EnemyPriorityTargetKind.Partner : EnemyPriorityTargetKind.Hero);
            bool useBarrage = KharDunLavaWolfRules.ShouldCastMagmaBarrage(e.WolfSpecialSkillCd, dist);
            e.WolfPendingBarrage = useBarrage;
            e.AttackTargetKind = effectiveKind;
            e.AttackOnPartner = effectiveKind == EnemyPriorityTargetKind.Partner;
            e.AttackCd = KharDunLavaWolfRules.FireSpitIntervalSeconds;
            if (useBarrage)
            {
                e.WolfSpecialSkillCd = KharDunLavaWolfRules.MagmaBarrageCooldownSeconds;
                FloatingDamageNumberSystem.SpawnAtWorldAnchor(
                    e.T.position + Vector3.up * (e.Height + 0.45f),
                    0, DamagePopupKind.Fire, false, false, "RAJADA DE MAGMA!", anchorIsFeet: false);
            }
            e.Wolf?.PlayFireSpit(useBarrage);
            e.AttackImpactTimer = KharDunLavaWolfRules.FireSpitWindupSeconds;
        }

        private void LaunchWolfFireSpitProjectiles(WorldEnemy e, Vector3 tp, bool targetPartner, EnemyPriorityTargetKind targetKind = EnemyPriorityTargetKind.None)
        {
            EnemyPriorityTargetKind effectiveKind = targetKind != EnemyPriorityTargetKind.None
                ? targetKind
                : (targetPartner ? EnemyPriorityTargetKind.Partner : EnemyPriorityTargetKind.Hero);
            Vector3 start = e.Wolf != null
                ? e.Wolf.MuzzleWorldPosition
                : (e.T.position + Vector3.up * (e.Height * 0.6f) + e.T.forward * 0.7f);
            bool barrage = e.WolfPendingBarrage;
            e.WolfPendingBarrage = false;

            int bolts = barrage ? KharDunLavaWolfRules.MagmaBarrageProjectileCount : 1;
            float halfSpread = barrage ? KharDunLavaWolfRules.MagmaBarrageSpreadDeg : 0f;
            Vector3 toTarget = tp - start;
            toTarget.y = 0f;
            float baseDist = Mathf.Max(2.5f, toTarget.magnitude);
            Vector3 fwd = toTarget.sqrMagnitude > 0.001f ? toTarget.normalized : e.T.forward;

            for (int b = 0; b < bolts; b++)
            {
                float angleDeg = bolts == 1 ? 0f : Mathf.Lerp(-halfSpread, halfSpread, b / (float)(bolts - 1));
                Vector3 dir = Quaternion.Euler(0f, angleDeg, 0f) * fwd;
                Vector3 aimPos = start + dir * baseDist;
                aimPos.y = tp.y + 0.95f;

                bool trackLive = (b == bolts / 2); // projétil central acompanha suavemente o alvo
                int boltIndex = b;
                bool isCenter = boltIndex == bolts / 2;
                float teleRadius = barrage ? 2.15f : 1.65f;
                float projSpeed = KharDunLavaWolfRules.FireSpitProjectileSpeed;
                float travelSec = Mathf.Clamp(Vector3.Distance(start, aimPos) / Mathf.Max(6f, projSpeed), 0.18f, 1.35f);
                var tele = LavaWolfFireSpitProjectile.SpawnGroundTelegraph(
                    new Vector3(aimPos.x, Mathf.Max(0f, aimPos.y - 0.90f), aimPos.z),
                    teleRadius, travelSec, barrage);
                var tracked = RegisterTrackedWolfProjectile(tele);
                tracked.Proj = LavaWolfFireSpitProjectile.Spawn(
                    start,
                    aimPos,
                    trackLive ? (Func<Vector3>)(() => StrikeTargetPos(e) + Vector3.up * 0.95f) : null,
                    projSpeed,
                    onImpactAtPos: impactPos =>
                    {
                        if (tracked.Captured) return;
                        ApplyWolfFireProjectileImpact(e, impactPos, targetPartner, barrage, isCenter, effectiveKind);
                    },
                    isMagmaBarrage: barrage,
                    telegraphRadius: teleRadius,
                    existingTelegraph: tele);
            }
        }

        private void ApplyWolfFireProjectileImpact(WorldEnemy e, Vector3 impactPos, bool targetPartner, bool isBarrage, bool isCenterBolt, EnemyPriorityTargetKind targetKind = EnemyPriorityTargetKind.None)
        {
            if (InvulnerabilityGuard.IsInvulnerable) return;
            if (e == null || _heroDeathTimer > 0f) return;
            var partner = PartnerUnit;
            var extra = _scene != null ? _scene.ExtraAllyUnit : null;
            Transform extraTf = _scene != null ? _scene.ExtraAllyTransform : null;
            bool extraOk = targetKind == EnemyPriorityTargetKind.ExtraAlly
                && extra != null && !extra.IsDowned && extra.CurrentHp > 0
                && extraTf != null && extraTf.gameObject.activeInHierarchy;
            bool tpOk = !extraOk && (targetPartner || targetKind == EnemyPriorityTargetKind.Partner)
                && partner != null && !partner.IsDowned && partner.CurrentHp > 0
                && _scene != null && _scene.PartnerTransform != null;
            Transform tt = extraOk ? extraTf : (tpOk ? _scene.PartnerTransform : (_scene != null ? _scene.HeroTransform : null));
            var unit = extraOk ? extra : (tpOk ? partner : Hero);
            if (unit == null || unit.IsDowned || unit.CurrentHp <= 0 || tt == null) return;

            // Se o alvo saiu completamente da área da bola de fogo (> 2,4m no centro ou > 1,9m nas laterais), esquivou!
            float hitRadius = isCenterBolt ? 2.6f : 2.0f;
            if (FlatDist(tt.position, impactPos) > hitRadius) return;
            if (EnemyStrikeMissedByBlind(e)) return;

            float mult = isBarrage ? (isCenterBolt ? KharDunLavaWolfRules.MagmaBarrageDamageMultiplier : 0.65f) : 1.0f;
            _incomingMonsterHit = e;
            int dmg = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(e.Level, unit.Level, e.Atk, unit.EffectiveDef, false, mult);
            bool targetIsAlly = tpOk || (extraOk && !ReferenceEquals(unit, Hero));
            ApplyDamageToParty(unit, targetIsAlly, dmg, e.T != null ? e.T.position : impactPos, element: ElementType.Fire);

            // Habilidade Rajada de Magma tem chance de aplicar Queimadura (Burn) — agora respeita resistência a Fogo, imunidade, equipamento e acerto real.
            if (_lastPartyHitLanded && isBarrage && isCenterBolt && e.Rng != null)
            {
                var burn = new WorldMonsterStatusRules.Offer
                {
                    Type = StatusEffectType.Burn, Seconds = 6.0f, Element = ElementType.Fire,
                    BaseChance = KharDunLavaWolfRules.MagmaBarrageBurnChance
                };
                bool appliedBurn = false;
                if (extraOk)
                {
                    var outcome = WorldMonsterStatusRules.TryInflict(unit, burn, e.Rng);
                    if (outcome == WorldMonsterStatusRules.Outcome.Applied || outcome == WorldMonsterStatusRules.Outcome.Refreshed)
                    {
                        BindStatusVfx(tt, unit);
                        if (Application.isPlaying && outcome == WorldMonsterStatusRules.Outcome.Applied)
                            StatusPopup(tt.position, burn.Type, 2.1f);
                        appliedBurn = outcome == WorldMonsterStatusRules.Outcome.Applied;
                    }
                }
                else
                {
                    appliedBurn = InflictOfferOnParty(burn, unit, tpOk, e.Rng);
                }
                if (appliedBurn)
                    FloatingDamageNumberSystem.SpawnAtWorldAnchor(tt.position + Vector3.up * 2.1f, 0, DamagePopupKind.Fire, false, false, "QUEIMADURA!", anchorIsFeet: false);
            }
        }

        private bool IsCrowdControlled(WorldEnemy e)
        {
            var u = EnemyStatus(e, false);
            return u != null && !MapStatusRules.CanAct(u.Statuses);
        }

        /// <summary>Começa golpe parado (passo de entrada curto) ou bote (avanço rápido); ambos com antecipação legível.</summary>
        private void BeginEnemyStrike(WorldEnemy e, Vector3 tp, bool targetPartner, bool lunge, EnemyPriorityTargetKind targetKind = EnemyPriorityTargetKind.None)
        {
            if (e == null || IsCrowdControlled(e)) return;
            EnemyPriorityTargetKind effectiveKind = targetKind != EnemyPriorityTargetKind.None
                ? targetKind
                : (targetPartner ? EnemyPriorityTargetKind.Partner : EnemyPriorityTargetKind.Hero);
            float interval = MonsterAttackRules.AttackIntervalSeconds(e.Rank);
            if (lunge) { e.AttackCd = interval; e.LungeCd = MonsterAggressionRules.LungeCooldownSeconds; }
            else
            {
                e.AttackCd += interval;
                if (e.AttackCd < 0.05f) e.AttackCd = interval; // voltou de CC/hit-stop longo
            }
            e.IsLunge = lunge;
            e.StrikeTraveled = 0f;
            e.StrikeMaxTravel = lunge ? MonsterAggressionRules.LungeMaxMeters : MonsterAggressionRules.StepInMaxMeters;
            e.CombatIdleOn = false;
            e.AttackTargetKind = effectiveKind;
            e.AttackOnPartner = effectiveKind == EnemyPriorityTargetKind.Partner;
            if (TryBeginArmedAttack(e, tp, e.AttackOnPartner)) return;
            float impact = EnemyImpactSeconds;
            // ↑ legado (0,45 s): o tempo real vem do golpe escolhido abaixo (MonsterAttackRules)
            e.CurrentMove = MonsterAttackRules.ChooseMove(lunge, e.Rng != null ? e.Rng.NextDouble() : 0.5);
            e.ComboHitsLeft = MonsterAttackRules.HitsFor(e.CurrentMove) - 1;
            impact = StartEnemyAttackAnimation(e, tp, e.CurrentMove, 0);
            if (lunge) impact = Mathf.Min(impact, MonsterAggressionRules.LungeImpactSeconds + 0.04f);
            e.AttackImpactTimer = impact;
            // Próxima troca de flanco (cerco dinâmico): alterna o lado a cada golpe
            e.FlankSign = (e.Rng != null && e.Rng.NextDouble() < 0.3) ? e.FlankSign : -e.FlankSign;
            e.FlankOffset = MonsterAggressionRules.NextFlankOffset(e.FlankOffset, e.FlankSign);
        }

        private Vector3 StrikeTargetPos(WorldEnemy e)
        {
            if (e != null && e.AttackTargetKind == EnemyPriorityTargetKind.ExtraAlly)
            {
                var extra = _scene != null ? _scene.ExtraAllyUnit : null;
                var extraTf = _scene != null ? _scene.ExtraAllyTransform : null;
                if (extra != null && !extra.IsDowned && extra.CurrentHp > 0 && extraTf != null && extraTf.gameObject.activeInHierarchy)
                    return extraTf.position;
            }
            var partner = PartnerUnit;
            bool tpOk = e != null
                && (e.AttackOnPartner || e.AttackTargetKind == EnemyPriorityTargetKind.Partner)
                && partner != null && !partner.IsDowned && partner.CurrentHp > 0
                && _scene != null && _scene.PartnerTransform != null;
            return tpOk ? _scene.PartnerTransform.position : HeroPos;
        }

        /// <summary>Avanço do golpe pelo chão andável (nunca atravessa parede/penhasco nem cola peito a peito).</summary>
        private void StepStrikeTowards(WorldEnemy e, Vector3 target, float dt)
        {
            Vector3 p = e.T.position;
            float d = FlatDist(p, target);
            float stopMeters = MonsterAggressionRules.PreferredStrikeStopMeters(e.AttackRange, e.Radius, PartyBodyRadius);
            float s = MonsterAggressionRules.StrikeStepMeters(d, e.StrikeTraveled, e.StrikeMaxTravel, dt, stopMeters);
            if (s <= 0f || d < 1e-3f) return;
            float dx = (target.x - p.x) / d * s, dz = (target.z - p.z) / d * s;
            float nx = p.x + dx, nz = p.z + dz;
            var nav = Nav;
            bool startWalkable = nav == null || (nav.WorldToCell(p.x, p.z, out int sgx, out int sgy) && nav.IsWalkable(sgx, sgy));
            if (nav != null && !EnemyCrowdSteering.TryMoveOnGrid(nav, p.x, p.z, dx, dz, out nx, out nz))
            {
                nx = p.x;
                nz = p.z;
            }
            ApplyPropCollisionSlide(e, p.x, p.z, ref nx, ref nz);
            if (nav != null)
            {
                if (!nav.WorldToCell(nx, nz, out int ngx, out int ngy) || !nav.IsWalkable(ngx, ngy))
                    return;
                if (startWalkable && !nav.CanMoveWorld(p.x, p.z, nx, nz))
                    return;
            }
            float moved = Mathf.Sqrt((nx - p.x) * (nx - p.x) + (nz - p.z) * (nz - p.z));
            if (moved < 1e-4f) return;
            e.StrikeTraveled += moved;
            SetEnemyGroundPos(e, nx, nz);
        }

        /// <summary>
        /// Toca o golpe do monstro com o clip NUNCA abaixo de 1,0x (antes 0,7x → o "Standing Melee Attack Downward"
        /// tocava a 0,89x = câmera lenta) e devolve o tempo até o impacto (casado com o quadro de impacto do clip).
        /// Variedade (Mayke t414u): golpe (alterna de cima / em arco), investida com salto e combo duplo.
        /// </summary>
        private static float StartEnemyAttackAnimation(WorldEnemy e, Vector3 tp) =>
            StartEnemyAttackAnimation(e, tp, MonsterAttackMove.Golpe, 0);

        private static float StartEnemyAttackAnimation(WorldEnemy e, Vector3 tp, MonsterAttackMove move, int hitIndex)
        {
            float impact = MonsterAttackRules.DesiredImpactFor(move, hitIndex, e.Rank);
            // Mesmas regras de ritmo do herói: o golpe de abertura preenche o ciclo do monstro (sem pausa parada) e o
            // impacto fica numa fração legível do ciclo; investida e 2º golpe do combo mantêm o tempo próprio.
            float enemyCycle = MonsterAttackRules.AttackIntervalSeconds(e.Rank);
            bool cycleFill = move != MonsterAttackMove.Investida && hitIndex == 0;
            if (cycleFill) impact = Mathf.Max(impact, AttackTimingRules.ImpactSecondsFor(enemyCycle, enemyCycle, AttackTempoClass.Standard, false));
            if (e.Anim != null)
            {
                string clipName = MonsterAttackRules.HumanoidClipFor(move, hitIndex, e.StrikeCounter);
                var clip = HeroAnimationController.LoadClipByResourceName(clipName);
                if (clip == null)
                {
                    var c = e.Anim.GetLoadedClip(HeroMotionState.MeleeDownwardAttack);
                    clipName = c != null ? HeroAnimationController.GetResourceNameOfClip(c) : null;
                }
                var info = clipName != null && cycleFill
                    ? e.Anim.PlayCycleAction(clipName, HeroMotionState.MeleeDownwardAttack, impact, enemyCycle, "enemy_attack", tp, 0.08f)
                    : clipName != null
                    ? e.Anim.PlayTimedAction(clipName, HeroMotionState.MeleeDownwardAttack,
                        impact, "enemy_attack", tp, hitIndex > 0 ? 0.06f : 0.08f,
                        MonsterAttackRules.MinAttackPlayback, MonsterAttackRules.HumanoidMaxPlayback, MonsterAttackRules.HumanoidMaxActionSeconds)
                    : default;
                if (info.Valid) impact = info.ImpactSeconds;
            }
            if (e.Crab != null)
            {
                // pinçada explosiva: 1,9x (2º beliscão do combo 2,2x); impacto no frame 27 do clip
                bool second = move == MonsterAttackMove.ComboDuplo && hitIndex > 0;
                e.Crab.AttackRate = second ? MonsterAttackRules.CommonCrabComboRate : MonsterAttackRules.CommonCrabAttackRate;
                e.Crab.PlayAttack();
                impact = second ? MonsterAttackRules.CommonCrabComboImpactSeconds : MonsterAttackRules.CommonCrabImpactSeconds;
            }
            if (e.CustomAnim != null)
            {
                e.CustomAnim.PlayAttack(impact);
            }
            if (e.MiniBossAnim != null)
            {
                e.MiniBossAnim.TriggerAttack(impact);
                if (e.IsStrategicMiniBoss && e.T != null) MysticAudioRuntimeService.PlayMonster(e.SpeciesId, MysticMonsterAction.Attack, e.T.position, 0.9f);
            }
            e.StrikeCounter++;
            return impact;
        }

        private void ResolveEnemyAttack(WorldEnemy e)
        {
            e.AttackImpactTimer = -1f;
            if (e.T == null || e.State == EnemyState.Dying || e.State == EnemyState.Dead || _heroDeathTimer > 0f) return;
            var partner = PartnerUnit;
            var extra = _scene != null ? _scene.ExtraAllyUnit : null;
            Transform extraTf = _scene != null ? _scene.ExtraAllyTransform : null;
            bool targetExtra = e.AttackTargetKind == EnemyPriorityTargetKind.ExtraAlly
                && extra != null && !extra.IsDowned && extra.CurrentHp > 0
                && extraTf != null && extraTf.gameObject.activeInHierarchy;
            bool targetPartner = !targetExtra
                && (e.AttackOnPartner || e.AttackTargetKind == EnemyPriorityTargetKind.Partner)
                && partner != null && !partner.IsDowned && partner.CurrentHp > 0
                && _scene != null && _scene.PartnerTransform != null;
            Transform tt = targetExtra ? extraTf : (targetPartner ? _scene.PartnerTransform : (_scene != null ? _scene.HeroTransform : null));
            Vector3 tp = (targetExtra || targetPartner) && tt != null ? tt.position : HeroPos;
            EnemyPriorityTargetKind effectiveKind = targetExtra
                ? EnemyPriorityTargetKind.ExtraAlly
                : (targetPartner ? EnemyPriorityTargetKind.Partner : EnemyPriorityTargetKind.Hero);

            if (e.IsRangedFireWolf)
            {
                LaunchWolfFireSpitProjectiles(e, tp, targetPartner, effectiveKind);
                return;
            }
            Vector3 p = e.T.position;
            Vector3 feet = GroundAt(e);
            float tY = targetExtra && tt != null
                ? tt.position.y - (_scene != null ? _scene.ExtraAllyFootOffsetY : 0f)
                : (targetPartner && tt != null
                    ? tt.position.y - (_scene != null ? _scene.PartnerFootOffsetY : 0f)
                    : (_scene != null ? _scene.CurrentHeroGroundY : tp.y));
            Vector3 targetFeet = new Vector3(tp.x, tY, tp.z);

            // rastro da garra (t414u): plano pela direção do ataque, centro no peito (VfxGroundAlign) — aparece mesmo se errar.
            // Monstro armado não tem garra: só o VFX da arma (ResolveArmedAttackImpact → MonsterWeaponSkillVfx).
            if (Application.isPlaying && MonsterAttackRules.ShouldPlayClawTrail(e.Rank, HasEquippedWeapon(e)))
            {
                int hitIndex = Mathf.Clamp(MonsterAttackRules.HitsFor(e.CurrentMove) - 1 - e.ComboHitsLeft, 0, 1);
                Vector3 dir = tp - p; if (new Vector2(dir.x, dir.z).sqrMagnitude < 1e-4f) dir = e.T.forward;
                MonsterSwingArcFx.Play(feet, dir, e.Height, e.CurrentMove, hitIndex, Mathf.Max(0, e.StrikeCounter - 1));
            }
            if (FlatDist(p, tp) > e.AttackRange + EnemyDodgeExtraMeters) return; // esquivou saindo do alcance
            if (!HasDirectAttackLineOfSight(e, feet, targetFeet, tt)) return; // parede/obstáculo no meio
            if (EnemyStrikeMissedByBlind(e)) return; // Blind: 50% de erro no golpe físico

            var unit = targetExtra ? extra : (targetPartner ? partner : Hero);
            if (unit == null || unit.IsDowned || unit.CurrentHp <= 0) return;
            float h = TacticalTerrainRules.ComputeHeightAdvantageMultiplier(e.GroundY, tY);
            var arc = TacticalTerrainRules.ComputeArc(p.x, p.z, tp.x, tp.z, tt != null ? tt.eulerAngles.y : 0f);
            float arcMult = TacticalTerrainRules.RollArcMultiplier(arc, 0, Session.Rng);
            _incomingMonsterHit = e; // ApplyDamageToParty: Soldado Nv.1–2 em paridade = 1; Nv.3+ ou nível superior aplica escala real; General mantém DPS
            int dmg = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(e.Level, unit.Level, e.Atk, unit.EffectiveDef, false, h * arcMult);
            bool targetIsAlly = targetPartner || (targetExtra && !ReferenceEquals(unit, Hero));
            ResolveArmedAttackImpact(e, tp, unit, targetIsAlly, ref dmg);
            ApplyDamageToParty(unit, targetIsAlly, dmg, p);
            // Golpe severo (Mayke t414u): hit-stop de 60 ms + tremor leve no herói, no máximo 1 a cada 0,35 s (bando não trava o jogo)
            float now = Time.unscaledTime;
            if (unit.CurrentHp >= 0 && MonsterAttackRules.ShouldApplyIncomingHitStop(now, _lastIncomingHitStopAt) && _lastPartyHitLanded)
            {
                _lastIncomingHitStopAt = now;
                HD2DCameraRig.TriggerGlobalHitStop(MonsterAttackRules.IncomingHitStopSeconds);
                HD2DCameraRig.TriggerGlobalMicroShake(MonsterAttackRules.IncomingShakeAmplitude, MonsterAttackRules.IncomingShakeSeconds);
            }
        }

        private float _lastIncomingHitStopAt = -99f;
        private bool _lastPartyHitLanded;

        /// <summary>Golpe de monstro do mundo em resolução (setado logo antes do cálculo do dano em ResolveEnemyAttack).</summary>
        private WorldEnemy _incomingMonsterHit;

        private void ApplyDamageToParty(CombatUnitState unit, bool isPartner, int dmg, Vector3 fromPos, bool hitStop = true, ElementType element = ElementType.Physical)
        {
            var monsterHit = _incomingMonsterHit;
            _incomingMonsterHit = null;
            _lastPartyHitLanded = false;
            if (InvulnerabilityGuard.IsInvulnerable) return;
            if (monsterHit != null)
            {
                int targetLevel = unit != null ? Math.Max(1, unit.Level) : 1;
                dmg = MonsterAttackRules.ResolveHitDamage(monsterHit.Rank, dmg, monsterHit.Level, targetLevel);
                hitStop = false; // o golpe do monstro usa o hit-stop curto e limitado de ResolveEnemyAttack
            }
            _lastPartyHitLanded = false;
            if (unit == null || dmg <= 0 || unit.IsDowned || unit.CurrentHp <= 0) return;

            var extraUnit = _scene != null ? _scene.ExtraAllyUnit : null;
            bool isExtraAlly = extraUnit != null
                && ReferenceEquals(unit, extraUnit)
                && !ReferenceEquals(unit, Hero)
                && !ReferenceEquals(unit, PartnerUnit);
            bool effectivePartner = isPartner && !isExtraAlly;

            bool blockedBySafeArea = isExtraAlly
                ? (_safeAreaEnabled && _scene != null && _scene.ExtraAllyTransform != null && SafeAreaRules.BlocksIncomingDamage(IsInSafeArea(_scene.ExtraAllyTransform.position)))
                : SafeAreaBlocksDamage(effectivePartner);
            if (blockedBySafeArea) return; // t673u: área segura da base
            if (!isExtraAlly && TryEvadeWithIFrames(effectivePartner)) return; // i-frames da esquiva (somente Herói)
            _lastPartyHitLanded = true;
            dmg = ModifyIncomingPartyDamage(unit, dmg, element);  // Protect -33% + Passiva da Classe Arcana (CODEX §4.3)
            dmg = WetEnvironmentElementalRules.ApplyToDamage(dmg, element, null, WorldWeatherCombatContext.EffectiveWetness01, out var partyWetMod);
            // CRÍTICO: avalia reação passiva ANTES da subtração de CurrentHp (AetherChroniclesCatalog calcula postHitHp = CurrentHp - dmg).
            var passiveReaction = EvaluateAndStagePassiveReaction(unit, dmg);
            unit.CurrentHp = Mathf.Max(0, unit.CurrentHp - dmg);
            if (!isPartner && unit != null && unit == Hero && dmg > 0)
                Session?.NotifyHeroDamagedAndRollMountKnockOff(dmg, Mathf.Max(1, unit.MaxHp), allowKnockOff: unit.CurrentHp > 0);
            Transform t = isExtraAlly
                ? (_scene != null ? _scene.ExtraAllyTransform : null)
                : (effectivePartner ? (_scene != null ? _scene.PartnerTransform : null) : (_scene != null ? _scene.HeroTransform : null));

            if (isExtraAlly)
            {
                if (unit.CurrentHp <= 0)
                {
                    int reraiseHp = unit.CurrentHp;
                    if (MapStatusRules.TryConsumeReraise(unit.Statuses, unit.MaxHp, ref reraiseHp))
                    {
                        unit.CurrentHp = reraiseHp;
                        if (t != null)
                        {
                            FloatingDamageNumberSystem.SpawnAtWorldAnchor(t.position + Vector3.up * 1.4f, reraiseHp, DamagePopupKind.Heal, anchorIsFeet: false);
                            StatusPopup(t.position, StatusEffectType.Reraise, 2.2f);
                            SkillWorldVfx.Impact(t.position + Vector3.up * 1.0f, t.position.y, new Color(1f, 0.96f, 0.85f), new Color(1f, 0.75f, 0.35f), 1.2f, 1.6f, 1f);
                        }
                    }
                }
            }
            else
            {
                TryReraise(unit, effectivePartner); // Reraise: revive uma vez com 25% do HP
            }

            if (unit.CurrentHp > 0 && passiveReaction != null)
                ApplyStagedPassiveReaction(unit, isExtraAlly || effectivePartner, passiveReaction, monsterHit);
            if (t != null)
            {
                var popupKind = DamagePopupKind.IncomingEnemyDamage;
                bool merge = FloatingDamageNumberSystem.ShouldMergeTinyTick(dmg, false, false, null);
                FloatingDamageNumberSystem.SpawnAtWorldAnchor(t.position + Vector3.up * 1.6f, dmg, popupKind, mergeTicks: merge, anchorIsFeet: false);
                if (partyWetMod.IsModified && !string.IsNullOrEmpty(partyWetMod.ShortTagPt))
                    FloatingDamageNumberSystem.SpawnAtWorldAnchor(t.position + Vector3.up * 2.15f, 0,
                        partyWetMod.Affinity == WetElementalAffinity.Boosted ? DamagePopupKind.Lightning : DamagePopupKind.Fire,
                        false, false, partyWetMod.ShortTagPt, anchorIsFeet: false);
                VisceralCombatImpactController.PlayStaggeredHitSequence(t.position, fromPos, element, false, spawnBlood: element == ElementType.Physical, intensity: 0.8f, allowHitStop: hitStop);
                TargetHitFlash.Flash(t, TargetHitFlash.HeroHurtColor, 0.14f, 1.1f);
            }
            // InflictsStatus do monstro (projétil do Lobo de Lava já rola o seu próprio Burn em ApplyWolfFireProjectileImpact)
            if (monsterHit != null && !monsterHit.IsRangedFireWolf && unit.CurrentHp > 0)
            {
                if (isExtraAlly)
                {
                    if (!monsterHit.IsBoss)
                    {
                        var offer = WorldMonsterStatusRules.Resolve(monsterHit.SpeciesId, monsterHit.Rank, monsterHit.Rng != null ? monsterHit.Rng.NextDouble() : 0.5);
                        if (!offer.IsNone)
                        {
                            var outcome = WorldMonsterStatusRules.TryInflict(unit, offer, monsterHit.Rng ?? Session?.Rng);
                            if ((outcome == WorldMonsterStatusRules.Outcome.Applied || outcome == WorldMonsterStatusRules.Outcome.Refreshed) && t != null)
                            {
                                BindStatusVfx(t, unit);
                                if (Application.isPlaying && outcome == WorldMonsterStatusRules.Outcome.Applied)
                                    StatusPopup(t.position, offer.Type, 2.1f);
                            }
                        }
                    }
                }
                else
                {
                    TryMonsterHitInflictStatus(monsterHit, unit, effectivePartner);
                }
            }
            if (effectivePartner || isExtraAlly)
            {
                var pa = isExtraAlly ? _scene?.ExtraAllyAnimator : _scene?.PartnerAnimator;
                if (unit.CurrentHp > 0 && pa != null && !pa.IsTimedActionActive && Time.time - _partnerFlinchAt >= HeroFlinchMinGapSeconds)
                { pa.TriggerTimedHitReact(fromPos, 0.36f); _partnerFlinchAt = Time.time; }
                if (unit.CurrentHp <= 0)
                {
                    unit.IsDowned = true;
                    unit.DownedRoundsRemaining = 3;
                    // Fica caído até o checkpoint (antes levantava sozinho em 1,6 s e seguia o herói "caído")
                    if (pa != null)
                    {
                        var dc = pa.GetLoadedClip(HeroMotionState.Dying);
                        float fall = HeroAnimationController.GetDeathFallClipSeconds(dc != null ? HeroAnimationController.GetResourceNameOfClip(dc) : "");
                        pa.TriggerDeath(Mathf.Clamp(fall / 1.3f, 1f, 2.4f));
                    }
                    _scene.Toast($"{unit.Name} caiu! Ele levanta num Checkpoint (com 1 HP) ou dormindo no acampamento.");
                }
                return;
            }
            // O herói só reage parado e fora de golpe (Diablo IV: golpe comum não interrompe o jogador)
            _combatFlow.RegisterHeroDamaged();
            if (dmg > 0 && unit.CurrentHp > 0 && IsHeroCastingActive)
                _heroTookHitDuringCast = true;
            var ha = _scene.HeroAnimator;
            // Monstros batem a cada ~0,95 s: no máximo 1 tranco por segundo (não prende o herói em hit-react sem parar nem cancela cast)
            if (!IsHeroCastingActive && ha != null && !ha.IsTimedActionActive && !_scene.IsClickMoving && DesktopInputRouter.GetMoveVector().sqrMagnitude < 0.01f
                && Time.time - _heroFlinchAt >= HeroFlinchMinGapSeconds)
            { ha.TriggerTimedHitReact(fromPos, 0.36f); _heroFlinchAt = Time.time; }
            DesktopInputRouter.TriggerRumble(0.45f, 0.25f, 0.16f);
            if (unit.CurrentHp <= 0)
            {
                unit.IsDowned = true;
                unit.DownedRoundsRemaining = 3;
                // Ainda há outro membro vivo: passa o controle para ele em vez de dar derrota/rewind.
                if (_scene != null && _scene.TrySwitchControlAfterLeaderDeath())
                {
                    OnControlledLeaderDiedAndSwitched(unit);
                    return;
                }
                OnHeroDefeated();
                return;
            }

            // Revide imediato: com Ataque Automático ligado, ao tomar golpe trava e revida na hora (sem interromper conjuração ativa)!
            Vector3 hp = HeroPos;
            Transform heroTf = _scene != null ? _scene.HeroTransform : null;
            WorldEnemy attacker = (monsterHit != null && IsTargetable(monsterHit))
                ? monsterHit
                : FindAutoTarget(hp, AutoAttackToggleRules.AggroRadiusMeters, engagedOnly: true);
            bool attackerValid = false;
            if (attacker != null && IsTargetable(attacker) && IsJackpotAutoAttackEligible(attacker) && !IsAutoTargetOnUnreachableCooldown(attacker))
            {
                Vector3 ap = EnemyPos(attacker);
                float aDist = AutoCombatRules.SurfaceDistance(Flat2(hp), Flat2(ap), TargetBodyRadius(attacker));
                attackerValid = aDist <= AutoAttackToggleRules.LeashMeters
                    && AutoAttackToggleRules.HasVerticalDeltaOk(hp.y, ap.y)
                    && HasClearAttackLineOfSightForTarget(hp, attacker, heroTf);
            }
            if (!IsHeroCastingActive && AutoAttackToggleRules.ShouldRetaliateOnHit(
                    AutoAttackToggleState.Enabled,
                    unit.CurrentHp > 0 && _heroDeathTimer <= 0f,
                    attackerValid,
                    IsHeroInSafeArea))
            {
                if (_target == null || !IsTargetable(_target))
                {
                    _target = attacker;
                    _explicitClickedTarget = false;
                }
                _autoHuntChainActive = true;
                _autoAttackIdleSeconds = AutoAttackToggleRules.ResumeIdleSeconds;
                EnterEngagedCombat();
                Vector3 tp = EnemyPos(_target);
                bool targetOk = _target == attacker;
                if (!targetOk)
                {
                    float tDist = AutoCombatRules.SurfaceDistance(Flat2(hp), Flat2(tp), TargetBodyRadius(_target));
                    targetOk = tDist <= AutoAttackToggleRules.LeashMeters
                        && AutoAttackToggleRules.HasVerticalDeltaOk(hp.y, tp.y)
                        && HasClearAttackLineOfSightForTarget(hp, _target, heroTf);
                }
                if (targetOk)
                {
                    _scene?.FaceHeroTowards(tp);
                    if (_basicCd > 0.08f) _basicCd = 0f;
                    _bufferedAttack = true;
                }
            }
        }

        private void OnControlledLeaderDiedAndSwitched(CombatUnitState dead)
        {
            CancelActiveCastSilently();
            ClearMiniBossDebuffs();
            _target = null;
            _queuedSlot = -1;
            _bufferedAttack = false;
            _queuedSupport = null;
            _scene.HeroInputLockSeconds = 0f;
            _heroBossStunLockRemaining = 0f;
            _bossPostStunImmunitySeconds = 0f;
            OnPartyLeaderSwapped(prevLeaderBecamePartner: false, prevPartnerBecameLeader: true);
            _scene.Toast(PlanetDiscover.Core.LocalizationCatalog.T(
                $"✦ {dead?.Name} caiu! Controle assumido pelo próximo do grupo.",
                $"✦ {dead?.Name} fell! Control passed to the next party member."));
        }

        private void BeginReturn(WorldEnemy e)
        {
            AbortStrategicMiniBossCast(e, clearDefend: true);
            e.MiniBossSustainedFocusTimer = 0f;
            e.ShowBarTimer = 0f;
            e.State = EnemyState.Return;
            e.Awareness = MonsterAwareness.Unaware;
            UpdateCombatStanceFlag(e);
            e.Path.Clear();
            e.HasPathGoal = false;
            e.RepathTimer = 0f;
            e.LastTargetTransform = null;
            e.AttackTargetKind = EnemyPriorityTargetKind.None;
            e.AttackOnPartner = false;
            ResetSmartAvoidance(e);
            if (_hovered == e) _hovered = null;
            if (_target == e) _target = null;
        }

        /// <summary>Segue o A* do grid andável até `goal`. Retorna true ao chegar (dentro de stopDist).
        /// Implementação suave (string-pulling, aceleração, separação, repath escalonado) em FollowPathSmooth.</summary>
        private bool FollowPath(WorldEnemy e, Vector3 goal, float speed, float stopDist, float dt) =>
            FollowPathSmooth(e, goal, speed, stopDist, dt);

        private static void DriveEnemyAnim(WorldEnemy e, Vector3 vel, float dt, bool faceMove = false)
        {
            if (e.Anim == null) return;
            // Parado (inclusive girando para o alvo): a pose parada continua — guarda se engajado — e os pés ficam
            // presos no chão com passos procedurais um de cada vez (HumanoidFootPlanting), não pião na pose.
            float flatSpd = new Vector2(vel.x, vel.z).magnitude;
            bool stationary = flatSpd < LocomotionGaitRules.IdleSpeed;
            if (stationary && !e.Anim.IsTimedActionActive)
            {
                e.Anim.TrackFacingOnly(e.T.forward, dt);
                if (TryDriveCombatIdle(e, vel)) return; // atento/engajado e parado: guarda (CombatIdle), não o idle de passeio
                e.Anim.SetDirectionalLocomotion(vel, e.T.forward, e.GroundY, dt, 6f, false, yawAlreadyTracked: true);
                return;
            }
            if (TryDriveCombatIdle(e, vel)) return;
            // Quando anda/corre virando para a própria direção de deslocamento (patrulha, perseguição, retorno),
            // mantém marcha frontal limpa durante a curva em vez de piscar strafe/ré por 0,3 s no meio do giro.
            Vector3 facing = faceMove && flatSpd > 0.20f
                ? new Vector3(vel.x / flatSpd, 0f, vel.z / flatSpd)
                : e.T.forward;
            e.Anim.SetDirectionalLocomotion(vel, facing, e.GroundY, dt, 6f);
        }

        /// <summary>
        /// Distância tática do Lobo de Magma enquanto recarrega o cuspe. Retorna true se ainda está virado de costas
        /// (não pode cuspir neste quadro). Nunca translada para trás com o corpo parado: ré curta = passos de ré
        /// (pernas procedurais), ré longa = vira e anda, depois vira de volta com passos (sem pião).
        /// </summary>
        private bool TickWolfRetreat(WorldEnemy e, Vector3 p, Vector3 tp, float dist, float dt)
        {
            Vector3 away = p - tp; away.y = 0f;
            bool hasAway = away.sqrMagnitude > 0.01f;
            Vector3 awayDir = hasAway ? away.normalized : -e.T.forward;
            float need = KharDunLavaWolfRules.PreferredMinDistanceMeters - dist;
            bool canStepBack = hasAway && (Nav == null || Nav.CanMoveWorld(p.x, p.z, p.x + awayDir.x * 2.2f, p.z + awayDir.z * 2.2f));

            if (e.WolfRetreat == RetreatStyle.TurnAndWalk)
            {
                e.WolfRetreatTimer += dt;
                bool done = !canStepBack || dist >= KharDunLavaWolfRules.PreferredMinDistanceMeters + 0.8f || e.WolfRetreatTimer > 2.4f || IsCrowdControlled(e);
                if (!done)
                {
                    MoveEnemyWithVelocity(e, awayDir * (e.MoveSpeed * 0.72f), dt, true); // corre de frente para longe
                    return true;
                }
                e.WolfRetreat = RetreatStyle.None;
            }

            FaceTowards(e, tp, dt);
            bool reloading = e.AttackCd > 0.35f;
            RetreatStyle plan = reloading && canStepBack ? LocomotionGaitRules.PlanRetreat(need) : RetreatStyle.None;
            if (plan == RetreatStyle.TurnAndWalk)
            {
                e.WolfRetreat = RetreatStyle.TurnAndWalk;
                e.WolfRetreatTimer = 0f;
                MoveEnemyWithVelocity(e, awayDir * (e.MoveSpeed * 0.72f), dt, true);
                return true;
            }
            if (plan == RetreatStyle.BackStep)
            {
                MoveEnemyWithVelocity(e, awayDir * (e.MoveSpeed * LocomotionGaitRules.BackStepSpeedFraction), dt, false);
                return false;
            }
            MoveEnemyWithVelocity(e, Vector3.zero, dt, false);
            // ainda virando para o alvo (voltando do recuo): só cospe quando estiver de frente
            Vector3 toT = tp - p; toT.y = 0f;
            return toT.sqrMagnitude > 0.01f && Vector3.Angle(e.T.forward, toT) > 25f;
        }

        bool ShouldEnterBossArena(Vector3 heroPos)
        {
            var grid = _scene != null ? _scene.GridC : null;
            if (grid != null && KharDunCenarioCGridData.TryWorldToCell(heroPos.x, heroPos.z, out int gx, out int gy))
                return grid.IsBossFightCell(gx, gy);
            return KharDunCrabRules.ShouldEngageBoss(heroPos.x, heroPos.z, _boss.Home.x, _boss.Home.z);
        }

        // ===== Boss Caranguejo (tempo real no mapa) =====
        private void TickBoss(float dt)
        {
            if (_boss == null || _boss.State == EnemyState.Dead) return;
            var brain = _boss.Boss != null ? _boss.Boss.Brain : null;
            if (brain == null) return;
            EnsureGenesisPresentation(brain); // cristal + VFX de arena da Gênese (também dormente)
            Vector3 heroPos = HeroPos;

            if (_boss.State == EnemyState.Dying)
            {
                _boss.Boss.TickVisuals(dt, heroPos);
                _boss.DyingTimer -= dt;
                if (_boss.DyingTimer <= 0f)
                {
                    _boss.State = EnemyState.Dead;
                    _scene.OnCenarioCColossoDefeated();
                }
                return;
            }

            if (!_bossEngaged)
            {
                // Dormente até a luta: respira (Idle em loop) mas sem barra/IA. A luta começa quando o herói ENTRA
                // na arena (antes: raio de 16 m, que acordava o Boss do outro lado da parede).
                _boss.Boss.TickVisuals(dt, _boss.T.position + _boss.T.forward);
                if (BossBuffWarningModalOverlay.IsAnyOpen) return;
                if (!ShouldEnterBossArena(heroPos)) return;
                if (_scene != null && !_scene.IsColossoAlreadyDefeated
                    && BossBuffWarningModalOverlay.CanTriggerForBoss(Session, BossBuffWarningCatalog.ColossoSubterraneoId, false))
                {
                    if (BossBuffWarningModalOverlay.TryShowForBoss(
                            Session,
                            BossBuffWarningCatalog.ColossoSubterraneoId,
                            isFinalBoss: true,
                            isBossDefeated: false,
                            isKoorCenarioC: true))
                        return;
                }
                _bossEngaged = true;
            }
            if (!_bossAnnounced)
            {
                _bossAnnounced = true;
                _bossFuria50VoPlayed = false;
                _bossLastVoMove = CrabBossMoveKind.Idle;
                _bossLaminasVoCd = 0f;
                _scene.NotifyBossEngaged();
                var lang = Session != null ? Session.ActiveLanguage : GameSettingsManager.CurrentLanguage;
                var introEntry = BossDialogueCatalog.Get(BossDialogueCatalog.VoKharDunCrab01Emergencia);
                if (introEntry != null)
                {
                    string echoLine = introEntry.GetText(lang);
                    _scene.Toast($"{introEntry.GetSpeaker(lang)}: \"{echoLine}\"");
                    if (Application.isPlaying)
                        VoiceLineService.EnsureGlobal()?.PlayLine("enemy_boss", echoLine, introEntry.AudioId);
                }
                else
                {
                    _scene.Toast($"{_boss.Name} desperta!");
                }
            }
            // A barreira só fecha com o herói DENTRO da câmara. Se o Boss acordou por golpe à distância (herói ainda no vestíbulo),
            // espera: nunca tranca o herói do lado de fora nem em cima do portão.
            if (!_bossSealed && ShouldEnterBossArena(heroPos))
            {
                _bossSealed = true;
                _scene.NotifyBossArenaSealed();
            }

            var hero = Hero;
            // investida de punição no parceiro preso nas raízes: o Boss mira nele
            bool targetsPartner = BossTargetsPartner(brain);
            var tUnit = targetsPartner ? PartnerUnit : hero;
            Vector3 tPos = targetsPartner ? _scene.PartnerTransform.position : heroPos;
            float tY = targetsPartner ? _scene.PartnerTransform.position.y - _scene.PartnerFootOffsetY : _scene.CurrentHeroGroundY;
            if (_boss.PhysicsTimeScale < 0.999f && !IsEnemyActivelyTimeDilatedByPhysicsSpell(_boss))
                _boss.PhysicsTimeScale = 1f;
            float bossDt = dt * Mathf.Clamp(_boss.PhysicsTimeScale, 0.05f, 1f);
            brain.Tick(bossDt, tPos.x, tPos.z, tY, tUnit.EffectiveDef, tUnit.Level, out var outcome);
            _boss.Boss.TickVisuals(bossDt, tPos);
            _bossGroundY = brain.SampleElevation(brain.PosX, brain.PosZ);
            _boss.Hp = brain.CurrentHp;

            if (_bossLaminasVoCd > 0f) _bossLaminasVoCd -= dt;
            if (brain.CurrentMove != _bossLastVoMove)
            {
                if (brain.CurrentMove == CrabBossMoveKind.Attack3_SwordCleave && _bossLaminasVoCd <= 0f)
                {
                    _bossLaminasVoCd = 5.5f;
                    if (Application.isPlaying)
                        VoiceLineService.EnsureGlobal()?.PlayDropInClipIfPresent(BossDialogueCatalog.VoKharDunCrab02Laminas);
                }
                _bossLastVoMove = brain.CurrentMove;
            }
            if (!_bossFuria50VoPlayed && !brain.IsDead && brain.CurrentHp * 2 <= brain.MaxHp)
            {
                _bossFuria50VoPlayed = true;
                if (Application.isPlaying)
                    VoiceLineService.EnsureGlobal()?.PlayDropInClipIfPresent(BossDialogueCatalog.VoKharDunCrab03Furia50);
            }

            TickGenesis(dt, brain);
            if (HandleGenesisOutcome(outcome, brain, targetsPartner)) outcome = null;

            if (outcome != null)
            {
                if (outcome.IsMassiveSpecialHit)
                {
                    _boss.Boss.TriggerReturnImpactFlash(new Vector3(brain.PosX, _scene.CurrentHeroGroundY, brain.PosZ));
                    DesktopInputRouter.TriggerRumble(0.95f, 0.85f, 0.42f);
                }
                bool strikeLanded = outcome.DamageDealt > 0 && !BossStrikeMissedByBlind(outcome.IsMassiveSpecialHit);
                if (outcome.Move == CrabBossMoveKind.Charge) _boss.Boss.RaiseChargeImpact(strikeLanded && !_dodge.IsInvulnerable); // SFX: investida acertou/errou
                if (strikeLanded)
                {
                    ApplyDamageToParty(hero, false, outcome.DamageDealt, new Vector3(brain.PosX, _bossGroundY, brain.PosZ));
                    if (outcome.AppliedStatus == StatusEffectType.Stun &&
                        CrabBossCombatFixRules.ShouldApplyBossStun(
                            _lastPartyHitLanded,
                            hero != null && hero.CurrentHp > 0,
                            hero != null && hero.HasDebuffImmunity,
                            hero != null && GearPassiveEffectsEngine.IsStatusBlockedByGear(hero, StatusEffectType.Stun, Session?.Rng),
                            _bossPostStunImmunitySeconds))
                    {
                        float stunSec = CrabBossCombatFixRules.ComputeRealtimeHeroStunSeconds(outcome.StunDurationSeconds);
                        MapStatusRules.ApplyOrRefresh(hero.Statuses, StatusEffectType.Stun, stunSec);
                        BindStatusVfx(_scene.HeroTransform, hero);
                        StatusPopup(HeroPos, StatusEffectType.Stun, 2.2f);
                        _scene.HeroInputLockSeconds = Mathf.Max(_scene.HeroInputLockSeconds, stunSec);
                        _heroBossStunLockRemaining = stunSec;
                        _bossPostStunImmunitySeconds = CrabBossCombatFixRules.PostBossStunImmunitySeconds;
                        _bossStunHardCcInterrupt = true;
                        _scene.ClearClickMove();
                        ToastSkillBlocked($"Atordoado por {stunSec:0.0}s!");
                        DesktopInputRouter.TriggerRumble(0.80f, 0.45f, 0.32f);
                    }
                }
                // t531u: o aviso "X acertou ATAQUE causando N de dano" foi removido. Números flutuantes permanecem.
            }
            if (brain.IsDead) OnEnemyKilled(_boss);
        }

        private bool _bossAnnounced;
        private bool _bossSealed;
        private bool _bossFuria50VoPlayed;
        private CrabBossMoveKind _bossLastVoMove = CrabBossMoveKind.Idle;
        private float _bossLaminasVoCd;

        private EnemyBloodArchetype ResolveEnemyBloodArchetype(WorldEnemy e)
        {
            if (e == null) return EnemyBloodArchetype.HumanoidOrganic;
            if (e.Wolf != null) return EnemyBloodArchetype.HumanoidOrganic;
            if (e.Crab != null || e.IsBoss) return EnemyBloodArchetype.CrystalAndAlien;
            return EnemyBloodFluidRules.ClassifyEnemy(e.SpeciesId, e.Name, e.T != null ? e.T.name : null);
        }

        private float SampleFluidFloorY(Vector3 pt, float fallbackY)
        {
            if (_scene != null && HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(pt, _scene.IsWorldPointStandable, out Vector3 sn, out float gY))
                return TreasureChestModelFit.SampleChestFloorY(sn, gY, _scene.HeroTransform, _scene.PartnerTransform);
            return fallbackY;
        }

        // ===== Morte do inimigo / recompensas (portado de ParallelCombatArenaController.FinishBattle, por inimigo) =====
        /// <param name="killer">Quem deu o golpe final (herói, parceiro/aliado). Nulo = sem autor (veneno, controle mental...): vale o líder.
        /// Todo personagem que mata gera drop; a Sorte usada é a de quem matou (<see cref="KillDropRules"/>).</param>
        private void OnEnemyKilled(WorldEnemy e, CombatUnitState killer = null)
        {
            if (e.State == EnemyState.Dying || e.State == EnemyState.Dead) return;
            if (e.IsJackpotGoblin) return; // Jackpot gerencia a própria morte, portal e drops em JackpotGoblinRuntimeActor
            if (TryHandleGenesisNodeKilled(e)) return; // Nódulo Vital: sem loot/XP/renascer (a poça nasce na Genesis)
            e.State = EnemyState.Dying;
            RestoreEnemyFromPhysicsSpells(e);
            e.DyingTimer = e.IsBoss ? 2.4f : 1.6f;
            MonsterEmberGlow.NotifyDying(e.T); // brilho do Colosso apaga na morte
            if (Application.isPlaying)
            {
                Vector3 killPos = EnemyPos(e);
                float killFloorY = e.IsBoss ? _bossGroundY : e.GroundY;
                EnemyBloodFluidVfxController.EnsureForScene(gameObject.scene).TriggerDeathFluidExplosionByArchetype(
                    killPos,
                    Mathf.Max(1.2f, e.Height),
                    ResolveEnemyBloodArchetype(e),
                    isBoss: e.IsBoss,
                    isElite: e.Rank == MonsterCombatRank.General,
                    hitDirection: killPos - HeroPos,
                    groundYSampler: (pt, defY) => SampleFluidFloorY(pt, killFloorY));
            }
            if (e.IsBoss)
            {
                if (Application.isPlaying)
                    VoiceLineService.EnsureGlobal()?.PlayDropInClipIfPresent(BossDialogueCatalog.VoKharDunCrab04Colapso);
                ResetGenesisPresentation();
            }
            BeginEnemyRespawn(e); // monstros comuns/Generais voltam depois (60 s / 300 s); o Boss não
            LoseTargetOnDeath(e);
            CancelCustomMonsterSkill(e);
            e.AttackImpactTimer = -1f;
            e.Knockback = Vector3.zero;
            if (!e.IsBoss && e.Anim != null)
            {
                // Queda até o chão em ~1,2 s e o corpo fica 0,8 s deitado (antes sumia no meio da queda do "Dying", 3,3 s)
                var dc = e.Anim.GetLoadedClip(HeroMotionState.Dying);
                float fall = HeroAnimationController.GetDeathFallClipSeconds(dc != null ? HeroAnimationController.GetResourceNameOfClip(dc) : "");
                float speed = Mathf.Clamp(fall / 1.2f, 1f, 2.4f);
                e.Anim.TriggerDeath(speed);
                e.DyingTimer = fall / speed + 0.8f;
            }
            if (!e.IsBoss && e.Crab != null)
            {
                e.Crab.PlayDeath(); // vira de barriga para cima e afunda
                e.DyingTimer = e.Crab.DeathDurationSeconds + 0.6f; // clipe death (1,5 s) ou procedural (1,2 s) + corpo parado
            }
            if (!e.IsBoss && e.Wolf != null)
            {
                e.Wolf.PlayDeath();
                e.DyingTimer = e.Wolf.DeathDurationSeconds + 0.6f;
            }
            if (!e.IsBoss && e.CustomAnim != null)
            {
                e.CustomAnim.PlayDeath();
                e.DyingTimer = e.CustomAnim.DeathDurationSeconds + 0.6f;
            }
            if (!e.IsBoss && e.IsStrategicMiniBoss)
            {
                OnStrategicMiniBossKilled(e);
            }

            var prog = Session.Chapter01Trilogy;
            // 1ª morte deste socket no save: só nela rola o super baú (renascido dá XP/ouro/drop normais, sem nova rolagem do baú)
            bool firstKillOfSocket = !e.IsPuzzleWave; // onda dos pilares: sem super baú nem progresso de socket
            if (!e.IsBoss && !e.IsPuzzleWave && prog != null)
            {
                firstKillOfSocket = e.Rank == MonsterCombatRank.General
                    ? prog.MarkMiniBossDefeated(e.SocketName)
                    : prog.MarkEncounterCleared(e.SocketName);
            }

            var squad = Session.PlayerSquad;
            int playerLevel = LevelGapRewardPolicy.ResolvePlayerLevel(Hero ?? (squad != null && squad.Count > 0 ? squad[0] : null));
            MonsterCombatRank effectiveRank = e.IsBoss ? MonsterCombatRank.UniqueBoss : e.Rank;
            bool grantsRewards = LevelGapRewardPolicy.GrantsKillRewards(playerLevel, e.Level, e.IsBoss, effectiveRank);

            int xp = 0;
            int jp = 0;
            int gold = 0;
            int crystalDust = 0;
            var drops = new System.Collections.Generic.List<RolledDropResult>();
            Vector3 ep = EnemyPos(e);
            if (grantsRewards)
            {
                var enemySnap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(e.Level, effectiveRank);
                xp = enemySnap.XpReward;
                jp = enemySnap.JobPointsReward;

                // Spillover FFT (25% JP na classe ativa) concedido EXATAMENTE UMA VEZ por abate (zero triple-dip!).
                CombatUnitState primarySpilloverUnit = null;
                if (squad != null)
                {
                    if (killer != null && killer.IsPlayerTeam && killer.IsAlive && squad.Contains(killer))
                        primarySpilloverUnit = killer;
                    else if (Hero != null && Hero.IsAlive && squad.Contains(Hero))
                        primarySpilloverUnit = Hero;

                    bool spilloverApplied = false;
                    if (Application.isPlaying && xp > 0)
                        PlanetDiscover.Presentation.UI.XpGainPopupController.NotifyKillWorldPosition(ep + Vector3.up * Mathf.Min(e.Height + 0.35f, 3.2f));
                    for (int i = 0; i < squad.Count; i++)
                    {
                        var member = squad[i];
                        if (member == null || !member.IsAlive) continue;
                        bool grantSpillover = !spilloverApplied && (primarySpilloverUnit == null || ReferenceEquals(member, primarySpilloverUnit));
                        if (grantSpillover) spilloverApplied = true;
                        ExperienceSystem.AwardExperience(member, xp, jp, grantSpillover ? squad : null);
                    }
                }

                var wpnXpRes = Session.AwardCombatKillWeaponMasteryXp(xp);
                if (wpnXpRes != null && (wpnXpRes.WeaponLeveledUp || wpnXpRes.MasteryLeveledUp))
                {
                    string kindName = PlanetDiscover.Core.Items.BlacksmithEnchantAndDismantleSystem.GetWeaponKindDisplayName(wpnXpRes.WeaponKind);
                    Vector3 heroPos = _scene != null && _scene.HeroTransform != null ? _scene.HeroTransform.position : ep;
                    string notice = wpnXpRes.WeaponLeveledUp
                        ? (wpnXpRes.NewWeaponLevel >= PlanetDiscover.Core.Items.BlacksmithEnchantAndDismantleSystem.MaxCombatAutoEnhanceLevel
                            ? $"✦ {wpnXpRes.WeaponName} +{wpnXpRes.NewWeaponLevel} (Forja p/ +4+) · Maestria {kindName} Nv.{wpnXpRes.NewMasteryLevel}!"
                            : $"✦ {wpnXpRes.WeaponName} +{wpnXpRes.NewWeaponLevel} · Maestria {kindName} Nv.{wpnXpRes.NewMasteryLevel}!")
                        : $"✦ Maestria {kindName} Nv.{wpnXpRes.NewMasteryLevel}/{PlanetDiscover.Core.Items.BlacksmithEnchantAndDismantleSystem.MaxEnhanceLevel} ({wpnXpRes.WeaponName} +{wpnXpRes.NewWeaponLevel})!";
                    FloatingDamageNumberSystem.SpawnDiscreetNotice(heroPos + Vector3.up * 2.45f, notice);
                    if (wpnXpRes.WeaponLeveledUp)
                        _scene?.RefreshHeroWeaponVisuals();
                }

                // Pó de Estrela (CrystalDust) concedido em abates de Generais (Elites) e Chefes Únicos (respeitando LevelGapRewardPolicy)
                if (effectiveRank == MonsterCombatRank.General || effectiveRank == MonsterCombatRank.UniqueBoss)
                {
                    float dustMult = Hero != null ? Hero.PotionCrystalDustMultiplier : 1.0f;
                    crystalDust = Math.Max(1, Mathf.RoundToInt(enemySnap.CrystalDustReward * dustMult));
                    Session.CrystalDust += crystalDust;
                    if (Application.isPlaying)
                    {
                        FloatingDamageNumberSystem.SpawnDiscreetNotice(
                            ep + Vector3.up * Mathf.Min(e.Height + 0.55f, 3.6f),
                            $"+{crystalDust} Pó de Estrela");
                    }
                }

                gold = enemySnap.SovereignsReward;
                drops = KillDropRules.Roll(e.SpeciesId, Session.LootRng ?? Session.Rng, killer, Hero, e.Level, effectiveRank);

                // Apenas XP (e Pó de Estrela de Elite/Boss) vai direto; SOB (pilha 3D escalável) e itens 3D caem fisicamente no chão.
                float fallbackFloorY = e.IsBoss ? _bossGroundY : e.GroundY;
                var lootMgr = WorldLootDropManager.EnsureForScene(gameObject.scene);
                lootMgr.SpawnMonsterLootDrops(
                    ep,
                    gold,
                    drops,
                    groundYSampler: (pt, defY) =>
                    {
                        if (_scene != null && HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(pt, _scene.IsWorldPointStandable, out Vector3 sn, out float gY))
                            return TreasureChestModelFit.SampleChestFloorY(sn, gY, _scene.HeroTransform, _scene.PartnerTransform);
                        return fallbackFloorY;
                    },
                    walkableCheck: _scene != null
                        ? (Func<Vector3, bool>)(pt => _scene.IsWorldPointStandable(pt, out _))
                        : null);
            }
            else
            {
                FloatingDamageNumberSystem.SpawnDiscreetNotice(
                    ep + Vector3.up * Mathf.Min(e.Height + 0.35f, 3.4f),
                    LevelGapRewardPolicy.NoRewardFloatingText);
            }

            Session.Bestiary.RecordKill(e.SpeciesId, 1);
            if (Session.MainStory != null && Session.MainStory.CurrentChapterIndex == 1)
            {
                PlanetDiscover.Core.Story.MainStoryChroniclesCatalog.NotifyProgress(
                    Session.MainStory,
                    PlanetDiscover.Core.Story.ChronicleStageObjectiveType.WinTacticalBattles,
                    1);
            }
            Session.NotifyWorldEnemyDefeated(
                1,
                isBoss: e.IsBoss || e.IsStrategicMiniBoss,
                fireStateChanged: true,
                countAsBattleVictory: e.IsBoss || e.IsStrategicMiniBoss,
                bossChapterId: e.IsBoss ? "anu_01_khar_dun" : null);
            bool isCrystalBeetleMiniBoss = KharDunCrabRules.IsCrystalBeetleAlphaSocketOrSpecies(e.SocketName)
                                           || KharDunCrabRules.IsCrystalBeetleAlphaSocketOrSpecies(e.SpeciesId);
            bool hasPendingAlphaChest = false;
            if (isCrystalBeetleMiniBoss && Session.TreasureChests != null)
            {
                var pending = Session.TreasureChests.GetPendingDynamicChestsForPlanet("planet_khardun");
                for (int pi = 0; pi < pending.Count; pi++)
                {
                    if (pending[pi] != null && pending[pi].SourceEnemyName != null
                        && pending[pi].SourceEnemyName.IndexOf(KharDunCrabRules.CrystalBeetleAlphaDisplayName, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        hasPendingAlphaChest = true;
                        break;
                    }
                }
            }
            bool guaranteedMiniBossChest = grantsRewards && isCrystalBeetleMiniBoss && !hasPendingAlphaChest;
            // Garante que o Chefe e o Mini-Chefe Besouro de Cristal Alfa sempre dropem o Super Baú se não houver um pendente
            bool bossNeedsSuperChest = e.IsBoss && (Session.TreasureChests == null
                || Session.TreasureChests.GetPendingDynamicChestsForPlanet("planet_khardun").Count == 0);
            bool rollSuperChest = guaranteedMiniBossChest || (grantsRewards && (firstKillOfSocket || bossNeedsSuperChest));
            TreasureChestWorldNode droppedSuperNode = null;
            Vector3 dropPos = ep;
            if (rollSuperChest)
            {
                if ((e.IsBoss || isCrystalBeetleMiniBoss) && _scene != null && _scene.HeroTransform != null)
                {
                    // Desloca ~2,2 m na direção do herói para o Super Baú cair bem visível na frente do jogador (não escondido sob a carapaça)
                    Vector3 toHero = _scene.HeroTransform.position - ep;
                    toHero.y = 0f;
                    if (toHero.sqrMagnitude > 0.25f)
                        dropPos = ep + toHero.normalized * Mathf.Min(2.4f, toHero.magnitude * 0.45f);
                }
                if (_scene != null && HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(dropPos, _scene.IsWorldPointStandable, out Vector3 snapped, out float gridY))
                {
                    dropPos = snapped;
                    dropPos.y = TreasureChestModelFit.SampleChestFloorY(snapped, gridY, _scene.HeroTransform, _scene.PartnerTransform);
                }
                else
                {
                    dropPos.y = e.IsBoss ? _bossGroundY : e.GroundY;
                }
            }

            bool superChest = rollSuperChest && Session.TryRollAndSpawnSuperChestFromKill(
                effectiveRank, e.Name, dropPos.x, dropPos.z, out droppedSuperNode, "planet_khardun",
                deterministicRoll01: guaranteedMiniBossChest ? 0.0 : (double?)null);
            if (superChest && droppedSuperNode != null)
            {
                droppedSuperNode.WorldY = dropPos.y;
                _scene?.SyncDroppedSuperChestsNow(playSkyDrop: true);
            }
            // No abate, apenas XP (e Pó de Estrela de Elite/Boss) entra imediatamente no feed; SOB e itens entram ao serem coletados do chão!
            if (grantsRewards && (xp > 0 || crystalDust > 0)) LootFeedOverlay.PresentKill(null, xp, 0, crystalDust);
            if (superChest)
                _scene.Toast(isCrystalBeetleMiniBoss
                    ? "★ MINI-CHEFE DERROTADO! SUPER BAÚ DO TESOURO DROPADO NA CAVERNA!"
                    : "★ SUPER BAÚ DO TESOURO DROPADO NA ARENA!");
            if (!e.IsPuzzleWave) _scene.NotifyEnemySocketCleared(e.SocketName);

            if (e.IsBoss) _scene.HeroAnimator?.TriggerActionAnimation(HeroMotionState.VictoryCelebration, 2.0f);
            // Cristal da Gênese Viva (verde) é coletado exclusivamente no Altar do Cenário B — o Boss não dropa este cristal.
            ApplyDocumentedBalanceCurve(force: false);
        }

        // ===== Derrota do herói: laço temporal rebobina o snapshot do último checkpoint =====
        private void OnHeroDefeated()
        {
            if (_heroDeathTimer > 0f) return;
            _deathRewindApplied = false;
            _heroDeathTimer = TimeLoopRewindOverlay.DurationSeconds;
            _target = null;
            _headerShownEnemy = null;
            _targetHeader?.Hide();
            _queuedSlot = -1;
            _scene.ClearClickMove();
            _scene.HeroInputLockSeconds = TimeLoopRewindOverlay.DurationSeconds;
            _pendingHits.Clear();
            _bufferedAttack = false;
            _queuedSupport = null;
            ResetSkillRuntimeOnHeroDeath();
            for (int i = 0; i < _enemies.Count; i++)
                AbortStrategicMiniBossCast(_enemies[i], clearDefend: true);
            ClearMiniBossDebuffs();
            HideStrategicMiniBossOverlay();
            GetComponent<WeaponBasicProjectileRunner>()?.ClearAll();
            var ha = _scene.HeroAnimator;
            if (ha != null)
            {
                // Cai até o chão em ~1,3 s e fica deitado até o respawn (antes levantava no meio da queda)
                var dc = ha.GetLoadedClip(HeroMotionState.Dying);
                float fall = HeroAnimationController.GetDeathFallClipSeconds(dc != null ? HeroAnimationController.GetResourceNameOfClip(dc) : "");
                ha.TriggerDeath(Mathf.Clamp(fall / 1.3f, 1f, 2.4f));
            }

            string lore = LocalizationCatalog.Get("checkpoint.rewind.line", Session != null ? Session.ActiveLanguage : GameLanguage.BR);
            TimeLoopRewindOverlay.Play(lore, midRestore: ApplyDeathRewindIfNeeded);
            _scene.Toast(lore);
        }

        private void ApplyDeathRewindIfNeeded()
        {
            if (!_deathRewindApplied)
                RespawnAfterDefeat();
        }

        private void RespawnAfterDefeat()
        {
            if (_deathRewindApplied) return;
            _deathRewindApplied = true;
            // Enigma dos Pilares: guarda os erros ANTES do rewind (o snapshot do checkpoint é anterior a eles) e encerra a guerra
            int pillarAttemptsBefore = Session?.Chapter01Trilogy != null ? Session.Chapter01Trilogy.CenarioBPillarWrongAttempts : 0;
            ClearPillarWar(silent: true);

            if (Session != null)
            {
                Session.TryRewindToLastCheckpoint(out string status);
                if (!string.IsNullOrEmpty(status))
                    _scene.Toast(status);
            }

            _scene.ApplyDeathRewindToWorld();
            RebuildAfterDeathRewind();
            _scene.NotifyPillarPuzzleAfterDeathRewind(pillarAttemptsBefore);

            _scene.HeroAnimator?.ResetAlive(true);   // teleportados para o ponto seguro: sem blend do corpo deitado
            var restoredPartner = PartnerUnit;
            if (restoredPartner != null && !restoredPartner.IsDowned && restoredPartner.CurrentHp > 0)
                _scene.PartnerAnimator?.ResetAlive(true);
            var restoredExtra = _scene.ExtraAllyUnit;
            if (restoredExtra != null && !restoredExtra.IsDowned && restoredExtra.CurrentHp > 0)
                _scene.ExtraAllyAnimator?.ResetAlive(true);
            if (_scene.HeroTransform != null)
                PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.RegisterLiveHero(_scene.HeroTransform);
        }

        /// <summary>
        /// Após o rewind: reativa visuais mortos, reconstrói os inimigos no estado do mapa
        /// e recoloca o chefe se o snapshot ainda não registra a derrota.
        /// </summary>
        public void RebuildAfterDeathRewind()
        {
            CancelActiveCastSilently();
            CleanupAllPhysicsDefyingSpells(restoreGround: true);
            ResetClonePathEffectsOnHeroDeath();
            _pendingHits.Clear();
            _target = null; _queuedSlot = -1; _bufferedAttack = false; _hovered = null;
            ClearPillarWar(silent: true);
            _suppressEmergence = true; // o rewind recoloca todos na hora (atrás do overlay), sem sigilo
            try { RebuildEnemiesAfterRewindCore(); } finally { _suppressEmergence = false; }
        }

        private void RebuildEnemiesAfterRewindCore()
        {
            ClearMiniBossDebuffs();
            HideStrategicMiniBossOverlay();
            ResetGenesisPresentation(); // nódulos/gaiolas/poças da luta anterior saem antes do RespawnEnemy
            if (_enemies.Count == 0) BuildEnemiesFromSockets();
            else
            {
                // NÃO reconstruir pelos visuais: Home viraria a posição atual (monstro no meio de uma perseguição), o
                // relógio de renascimento e a direção original se perderiam e status/congelamento do objeto antigo
                // ficariam presos na animação reaproveitada. Cada inimigo volta pelo mesmo caminho do renascimento
                // (casa, HP cheio, Idle, ResetAlive, sem status/Stop congelado).
                // Mini-Bosses Estratégicos derrotados preservam seu timer real de 15 min (900 s).
                float nowSec = Time.realtimeSinceStartup;
                for (int i = 0; i < _enemies.Count; i++)
                {
                    var e = _enemies[i];
                    if (e == null || e.T == null) continue;
                    if (e.IsStrategicMiniBoss)
                    {
                        float remRespawn = StrategicMiniBossRespawnTracker.Shared.GetRemainingRespawnSeconds(e.SpeciesId, nowSec);
                        float keepSec = remRespawn > 0f ? remRespawn : (e.Respawn.Active ? e.Respawn.Remaining : 0f);
                        if (keepSec > 0f)
                        {
                            RespawnEnemy(e, preserveActiveStrategicTimer: true);
                            continue;
                        }
                        e.Respawn.Cancel();
                        RespawnEnemy(e, preserveActiveStrategicTimer: true);
                        continue;
                    }
                    e.Respawn.Cancel();
                    RespawnEnemy(e);
                }
            }

            bool bossDefeated = _scene != null && _scene.IsColossoAlreadyDefeated;
            if (_boss != null && _boss.T != null)
                _boss.T.gameObject.SetActive(!bossDefeated);

            if (bossDefeated)
            {
                _bossEngaged = false;
                return;
            }

            if (_boss == null || _boss.T == null)
                SpawnCrabBossIfNeeded();
            else if (_boss.Boss != null)
            {
                var brain = CreateBossBrain(_boss.Home, _boss.T);
                _boss.Boss.Initialize(brain);
                _boss.Hp = brain.CurrentHp;
                _boss.MaxHp = brain.MaxHp;
                _boss.State = EnemyState.Idle;
                _boss.Boss.GroundImmediately();
                _bossEngaged = false;
                _bossAnnounced = false;
                _bossSealed = false;
                _bossFuria50VoPlayed = false;
                _bossLastVoMove = CrabBossMoveKind.Idle;
                _bossLaminasVoCd = 0f;
            }
        }

        /// <summary>
        /// Chamado quando o jogador morre no desabamento pós-Boss (estouro dos 7s ou dos 25s de fuga):
        /// ressuscita o Colosso Subterrâneo em HP cheio na arena e limpa alvos para que precise derrotá-lo de novo.
        /// </summary>
        public void ResetBossAndEnemiesForCollapseRewind()
        {
            CancelActiveCastSilently();
            CleanupAllPhysicsDefyingSpells(restoreGround: true);
            ResetClonePathEffectsOnHeroDeath();
            _pendingHits.Clear();
            _target = null;
            _hovered = null;
            _headerShownEnemy = null;
            _targetHeader?.Hide();
            _heroDeathTimer = 0f;
            _deathRewindApplied = false;
            if (_bossBarRoot != null)
                _bossBarRoot.SetActive(false);
            ResetStaticEpicBossBarState();
            RebuildEnemiesAfterRewindCore();
        }

        /// <summary>Checkpoint/acampamento: parceiro caído levanta — com 1 HP num checkpoint comum (checkpoint não cura),
        /// cheio se o ponto é acampamento/nave. Quem está de pé não é curado.</summary>
        public void ReviveDownedPartyAtCheckpoint(bool isCampOrShip = false)
        {
            if (Session?.PlayerSquad == null) return;
            PlanetDiscover.Core.Items.ConsumableAndFoodRules.ReviveDownedAtRestPoint(Session.PlayerSquad, isCampOrShip);
            var pa = _scene != null ? _scene.PartnerAnimator : null;
            if (pa != null && pa.IsDead) { pa.ResetAlive(true); _scene.SnapPartnerNearHero(); }
            _scene?.ReviveCompanionBodiesIfAlive();
        }

        // ===== Hover / seleção (sem colliders: elipse projetada em tela sobre o corpo do inimigo) =====
        private void UpdateHover()
        {
            _hovered = null;
            _hoverInteractable = false;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            Camera cam = ActiveCamera;
            if (mouse == null || cam == null) return;
            if (UIInputBlocker.IsWorldPointerBlocked) return; // mouse em cima do HUD/modal: sem hover de inimigo atrás
            Vector2 mp = mouse.position.ReadValue();

            float best = float.MaxValue;
            for (int i = -1; i < _enemies.Count; i++)
            {
                var e = i < 0 ? _boss : _enemies[i];
                if (!IsAlive(e) || e.T == null) continue;
                if (e.IsBoss && e.Boss.Brain.IsVanishedInSpecial) continue;
                Vector3 basePos = GroundAt(e);
                Vector3 mid = basePos + Vector3.up * (e.Height * 0.5f);
                Vector3 s = cam.WorldToScreenPoint(mid);
                if (s.z <= 0f) continue;
                float hoverRadius = e.IsBoss ? 2.6f : Mathf.Max(0.75f, EffectiveTargetBodyRadius(e));
                Vector3 sEdge = cam.WorldToScreenPoint(mid + cam.transform.right * hoverRadius);
                Vector3 sTop = cam.WorldToScreenPoint(basePos + Vector3.up * e.Height);
                float rx = Mathf.Max(28f, Mathf.Abs(sEdge.x - s.x));
                float ry = Mathf.Max(36f, Mathf.Abs(sTop.y - s.y) * 1.1f);
                float nx = (mp.x - s.x) / rx, ny = (mp.y - s.y) / ry;
                float d = nx * nx + ny * ny;
                if (d <= 1f && d < best) { best = d; _hovered = e; }
            }
            UpdateBossZoneHover(cam, mp);
            if (_hovered == null) _hoverInteractable = _scene.IsPointerOverInteractable(mp, cam);
        }

        private Camera ActiveCamera => _scene.TacticalCamera != null ? _scene.TacticalCamera : Camera.main;

        private bool TryGetGroundPoint(Vector2 screen, out Vector3 point)
        {
            point = default;
            Camera cam = ActiveCamera;
            if (cam == null) return false;
            Ray ray = cam.ScreenPointToRay(screen);
            var hits = Physics.RaycastAll(ray, 200f, SolidWorldPropColliders.GroundPickLayerMask, QueryTriggerInteraction.Ignore);
            float bestD = float.MaxValue;
            bool found = false;
            for (int i = 0; i < hits.Length; i++)
            {
                if (_scene.IsHeroOrPartner(hits[i].collider.transform)) continue;
                if (hits[i].distance < bestD) { bestD = hits[i].distance; point = hits[i].point; found = true; }
            }
            if (found) return true;
            var plane = new Plane(Vector3.up, new Vector3(0f, _scene.CurrentHeroGroundY, 0f));
            if (plane.Raycast(ray, out float enter)) { point = ray.GetPoint(enter); return true; }
            return false;
        }

        // ===== UI: barras de HP, barra do Boss, cursor, anéis (geometria de linha — nenhuma textura nova) =====
        /// <summary>Ordem do canvas do cursor por software: acima de qualquer HUD/modal (máx. do Unity: 32767).
        /// A aura vive em <see cref="CelestialManaCursorOverlay"/> no mesmo valor (não no canvas 45 das barras).</summary>
        public const int SoftwareCursorSortingOrder = GameCursorTheme.SoftwareCursorSortingOrder;

        private void EnsureUi()
        {
            if (_canvas != null) return;
            var go = new GameObject("KharDun_WorldCombatOverlay");
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 45;
            go.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

            // Barra de Alvo e Barra de Boss AAA responsivas em Canvas próprio ScaleWithScreenSize (1920×1080) — acima do HUD (100) e abaixo de modais (200+)!
            var bossCanvasGo = new GameObject("KharDun_BossHudCanvas");
            bossCanvasGo.transform.SetParent(transform, false);
            var bossCanvas = bossCanvasGo.AddComponent<Canvas>();
            bossCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            bossCanvas.sortingOrder = 105;
            var bossScaler = bossCanvasGo.AddComponent<CanvasScaler>();
            bossScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            bossScaler.referenceResolution = new Vector2(1920f, 1080f);
            bossScaler.matchWidthOrHeight = 0.5f;

            // Barra de Vida Superior AAA (CombatTargetHeaderHud) + Debuffs abaixo — ativa durante todo combate em Khar-Dûn (Cenários A, B e C)
            var hudFont = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            _targetHeader = gameObject.GetComponent<CombatTargetHeaderHud>() ?? gameObject.AddComponent<CombatTargetHeaderHud>();
            _targetHeader.Initialize(bossCanvasGo.transform, hudFont);
            _targetHeader.Hide();

            const float kharBossW = 580f;
            const float kharBossH = 44f;
            _bossBarRoot = new GameObject("BossBar", typeof(RectTransform));
            _bossBarRoot.transform.SetParent(bossCanvasGo.transform, false);
            var brt = (RectTransform)_bossBarRoot.transform;
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1f);
            brt.pivot = new Vector2(0.5f, 1f);
            brt.anchoredPosition = new Vector2(0f, -44f);
            brt.sizeDelta = new Vector2(kharBossW, kharBossH);

            // Cavidade mascarada alinhada com hud_target_hp_frame_modern (1024×164, bordas 350/350/38/38)
            var cavityGo = new GameObject("Cavity", typeof(RectTransform));
            cavityGo.transform.SetParent(_bossBarRoot.transform, false);
            var cavityRt = (RectTransform)cavityGo.transform;
            cavityRt.anchorMin = Vector2.zero; cavityRt.anchorMax = Vector2.one;
            cavityRt.offsetMin = new Vector2(12f, 9f); cavityRt.offsetMax = new Vector2(-12f, -9f);
            cavityGo.AddComponent<RectMask2D>();
            var bgImg = MakeRect("Back", cavityGo.transform, Vector2.zero, new Color(0.04f, 0.03f, 0.06f, 0.92f)).GetComponent<Image>();
            var bgRt = bgImg.rectTransform; bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one; bgRt.offsetMin = bgRt.offsetMax = Vector2.zero;

            _bossBarFill = MakeRect("Fill", cavityGo.transform, Vector2.zero, new Color(0.86f, 0.16f, 0.22f, 0.98f)).GetComponent<Image>();
            var fillRt = _bossBarFill.rectTransform; fillRt.anchorMin = Vector2.zero; fillRt.anchorMax = Vector2.one; fillRt.offsetMin = fillRt.offsetMax = Vector2.zero;
            SetupFill(_bossBarFill);

            var frameTex = Resources.Load<Texture2D>(PlanetDiscover.Presentation.UI.CombatTargetHeaderHud.ModernFrameResource);
            if (frameTex != null)
            {
                var frameGo = new GameObject("OrnateFrame", typeof(RectTransform));
                frameGo.transform.SetParent(_bossBarRoot.transform, false);
                var frt = (RectTransform)frameGo.transform;
                frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = frt.offsetMax = Vector2.zero;
                var fimg = frameGo.AddComponent<Image>();
                fimg.sprite = Sprite.Create(frameTex, new Rect(0, 0, frameTex.width, frameTex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(350f, 38f, 350f, 38f));
                fimg.type = Image.Type.Sliced;
                fimg.pixelsPerUnitMultiplier = frameTex.height / kharBossH;
                fimg.raycastTarget = false;
            }

            _bossBarText = MakeText("Label", _bossBarRoot.transform, 19, new Vector2(kharBossW + 120f, 28f));
            var trt = (RectTransform)_bossBarText.transform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 1f);
            trt.pivot = new Vector2(0.5f, 0f);
            trt.anchoredPosition = new Vector2(0f, 4f);
            _bossBarText.fontStyle = FontStyle.Bold;
            _bossBarText.color = new Color(1f, 0.94f, 0.80f);
            var txtOutline = _bossBarText.gameObject.AddComponent<Outline>();
            txtOutline.effectColor = new Color(0.02f, 0.02f, 0.05f, 0.95f);
            txtOutline.effectDistance = new Vector2(1.4f, -1.4f);

            // Fileira compacta de debuffs do Boss Colosso logo abaixo da barra de Postura
            _bossDebuffRow = BuildDebuffRow("BossDebuffRow", _bossBarRoot.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 1f),
                new Vector2(0f, -32f), EnemyCombatBarRules.MaxHeaderDebuffSlots, 24f, 5f, 9, _bossDebuffSlots);
            _bossDebuffRow.SetActive(false);

            _bossDebuffSummary = MakeText("BossDebuffSummary", _bossBarRoot.transform, 10, new Vector2(440f, 18f));
            var bsrt = (RectTransform)_bossDebuffSummary.transform;
            bsrt.anchorMin = bsrt.anchorMax = new Vector2(0.5f, 0f);
            bsrt.pivot = new Vector2(0.5f, 1f);
            bsrt.anchoredPosition = new Vector2(0f, -60f);
            _bossDebuffSummary.fontStyle = FontStyle.Bold;
            var bsOut = _bossDebuffSummary.gameObject.AddComponent<Outline>();
            bsOut.effectColor = new Color(0.02f, 0.02f, 0.05f, 0.92f);
            bsOut.effectDistance = new Vector2(1f, -1f);
            _bossDebuffSummary.gameObject.SetActive(false);

            _bossBarRoot.SetActive(false);

            // O cursor de espada + aura vive no overlay global (sorting 32000), acima de toda a UI.
            GameCursorTheme.SetSoftwareCursorDesired(true);
            CelestialManaCursorOverlay.Ensure();

            _hoverRing = MakeRing("HoverRing", new Color(1f, 0.25f, 0.2f, 0.9f));
            _targetRing = MakeRing("TargetRing", TargetRingNormal);
            _targetRing.widthMultiplier = 0.045f; // fino e elegante
            _targetRing.positionCount = 64;
            _targetHalo = MakeRing("TargetRingHalo", new Color(TargetRingNormal.r, TargetRingNormal.g, TargetRingNormal.b, 0.22f));
            _targetHalo.widthMultiplier = 0.17f;
            _targetHalo.positionCount = 64;
            _clickMarker = MakeRing("ClickMarker", new Color(0.35f, 0.9f, 1f, 0.95f));
        }

        private static void SetupFill(Image img)
        {
            if (_whiteSprite == null)
                _whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            img.sprite = _whiteSprite; // Image Filled precisa de sprite: usa a textura branca embutida (nenhuma arte nova)
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = 0;
        }

        private static GameObject MakeRect(string name, Transform parent, Vector2 size, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = col;
            img.raycastTarget = false;
            return go;
        }

        private static Text MakeText(string name, Transform parent, int size, Vector2 dims)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = dims;
            var t = go.AddComponent<Text>();
            t.font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            t.fontSize = size;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.supportRichText = true;
            t.raycastTarget = false;
            go.AddComponent<Shadow>().effectDistance = new Vector2(1f, -1f);
            return t;
        }

        private static GameObject BuildDebuffRow(
            string name, Transform parent,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos,
            int maxSlots, float badgeSize, float spacing, int timerFontSize,
            List<EnemyDebuffBadgeSlot> outSlots)
        {
            var rowGo = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowGo.transform.SetParent(parent, false);
            var rrt = (RectTransform)rowGo.transform;
            rrt.anchorMin = anchorMin;
            rrt.anchorMax = anchorMax;
            rrt.pivot = pivot;
            rrt.anchoredPosition = anchoredPos;
            rrt.sizeDelta = new Vector2(maxSlots * (badgeSize + spacing), badgeSize + 2f);
            var hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;

            outSlots.Clear();
            float pillH = Mathf.Max(8f, Mathf.Round(badgeSize * 0.42f));
            for (int i = 0; i < maxSlots; i++)
            {
                var sq = new GameObject($"Debuff_{i}", typeof(RectTransform), typeof(Image));
                sq.transform.SetParent(rowGo.transform, false);
                var sqrt = (RectTransform)sq.transform;
                sqrt.sizeDelta = new Vector2(badgeSize, badgeSize);
                var bg = sq.GetComponent<Image>();
                bg.color = new Color(0.05f, 0.04f, 0.09f, 0.94f);
                bg.raycastTarget = false;
                var border = sq.AddComponent<Outline>();
                border.effectColor = new Color(0.90f, 0.36f, 0.36f, 0.92f);
                border.effectDistance = new Vector2(1.2f, -1.2f);

                var icGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                icGo.transform.SetParent(sq.transform, false);
                var icRt = (RectTransform)icGo.transform;
                icRt.anchorMin = Vector2.zero;
                icRt.anchorMax = Vector2.one;
                icRt.offsetMin = new Vector2(1f, 1f);
                icRt.offsetMax = new Vector2(-1f, -1f);
                var rImg = icGo.GetComponent<RawImage>();
                rImg.raycastTarget = false;

                var pill = new GameObject("TimerBg", typeof(RectTransform), typeof(Image));
                pill.transform.SetParent(sq.transform, false);
                var prt = (RectTransform)pill.transform;
                prt.anchorMin = new Vector2(0f, 0f);
                prt.anchorMax = new Vector2(1f, 0f);
                prt.pivot = new Vector2(0.5f, 0f);
                prt.anchoredPosition = Vector2.zero;
                prt.sizeDelta = new Vector2(0f, pillH);
                var pImg = pill.GetComponent<Image>();
                pImg.color = new Color(0.02f, 0.02f, 0.05f, 0.80f);
                pImg.raycastTarget = false;

                var tm = MakeText("Sec", pill.transform, timerFontSize, new Vector2(badgeSize, pillH));
                var tmRt = (RectTransform)tm.transform;
                tmRt.anchorMin = Vector2.zero;
                tmRt.anchorMax = Vector2.one;
                tmRt.offsetMin = tmRt.offsetMax = Vector2.zero;
                tm.fontStyle = FontStyle.Bold;

                sq.SetActive(false);
                outSlots.Add(new EnemyDebuffBadgeSlot { Root = sq, Bg = bg, Border = border, Icon = rImg, Timer = tm });
            }
            return rowGo;
        }

        private void RefreshDebuffBadgeRow(GameObject rowGo, List<EnemyDebuffBadgeSlot> slots, List<ActiveStatusEffect> sourceStatuses, bool debuffsOnly, bool includeSecondsSuffix)
        {
            if (rowGo == null || slots == null) return;
            EnemyCombatBarRules.CollectActiveStatusesForHud(sourceStatuses, _uiStatusScratch, slots.Count, debuffsOnly);
            int count = _uiStatusScratch.Count;
            rowGo.SetActive(count > 0);
            if (count == 0) return;

            for (int i = 0; i < count; i++)
            {
                var st = _uiStatusScratch[i];
                var slot = slots[i];
                slot.Root.SetActive(true);
                Texture2D tex = CombatTargetHeaderHud.LoadDebuffSigilTexture(st.Type);
                slot.Icon.texture = tex;
                Color rim = StatusEffectIconCatalog.RimColor(st.Type);
                bool expiring = st.RemainingSeconds <= 2.0f;
                float rimAlpha = expiring ? (0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 9f))) : 0.96f;
                slot.Icon.color = tex != null
                    ? new Color(1f, 1f, 1f, expiring ? (0.72f + 0.28f * rimAlpha) : 1f)
                    : new Color(rim.r * 0.6f, rim.g * 0.6f, rim.b * 0.6f, 0.92f);
                slot.Bg.color = new Color(rim.r * 0.16f, rim.g * 0.16f, rim.b * 0.16f, 0.94f);
                if (slot.Border != null)
                    slot.Border.effectColor = new Color(rim.r, rim.g, rim.b, rimAlpha);
                int sec = Mathf.CeilToInt(Mathf.Max(1f, st.RemainingSeconds));
                slot.Timer.text = includeSecondsSuffix ? (sec + "s") : sec.ToString();
                slot.Timer.color = expiring ? new Color(1f, 0.78f, 0.44f, 1f) : Color.white;
            }
            for (int i = count; i < slots.Count; i++)
                slots[i].Root.SetActive(false);
        }

        private static Material LineMaterial()
        {
            if (_lineMat == null)
            {
                var sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (sh != null) _lineMat = new Material(sh) { name = "WorldCombatDebugAndRings" };
            }
            return _lineMat;
        }

        private LineRenderer MakeRing(string name, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = LineMaterial();
            lr.loop = true;
            lr.useWorldSpace = true;
            lr.positionCount = 40;
            lr.widthMultiplier = 0.07f;
            lr.startColor = lr.endColor = col;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            go.SetActive(false);
            return lr;
        }

        /// <summary>Anel no chão (seleção, alvo, clique, telegraph): plano na normal do terreno, fita deitada (VfxGroundAlign).</summary>
        private static void PlaceRing(LineRenderer lr, Vector3 center, float radius)
        {
            if (lr == null) return;
            // Marcador de clique/hover/alvo no mundo: pousa no terreno (VfxGroundAlign.PlaceOnGround)
            // e deita a fita na normal, em vez de um anel plano em Y+0,08.
            Vector3 n = Vector3.up;
            if (Application.isPlaying)
                n = VfxGroundAlign.PlaceOnGround(lr.transform, center, Vector3.forward, 0.08f, null, null, radius);
            VfxGroundAlign.ConformLineRing(lr, center, radius, n, 0.08f);
        }

        /// <summary>Anel de alvo encantado: fino, com halo suave que respira; raio pelo corpo do inimigo; cor por faixa
        /// (comum dourado-suave, elite violeta, chefe rubi). Some sozinho quando o alvo morre ou muda.</summary>
        private void UpdateTargetHighlight(WorldEnemy t)
        {
            var tier = t.IsBoss ? TargetHighlightTier.Boss : (t.Rank == MonsterCombatRank.General ? TargetHighlightTier.Elite : TargetHighlightTier.Normal);
            float baseR = TargetHighlightRules.RingRadius(TargetBodyRadius(t), tier);
            float pulse = TargetHighlightRules.Pulse01(Time.time);
            float r = baseR * (1f + TargetHighlightRules.PulseRadiusAmplitude * (pulse - 0.5f) * 2f);
            Color c = tier == TargetHighlightTier.Boss ? TargetRingBoss : (tier == TargetHighlightTier.Elite ? TargetRingElite : TargetRingNormal);
            Vector3 g = GroundAt(t);
            _targetRing.startColor = _targetRing.endColor = new Color(c.r, c.g, c.b, c.a * Mathf.Lerp(0.78f, 1f, pulse));
            PlaceRing(_targetRing, g, r);
            if (_targetHalo != null)
            {
                _targetHalo.startColor = _targetHalo.endColor = new Color(c.r, c.g, c.b, Mathf.Lerp(0.12f, 0.26f, pulse));
                PlaceRing(_targetHalo, g, r);
            }
        }

        /// <summary>Próximo alvo (Caps Lock / Mouse 4): do inimigo vivo e visível mais perto para fora (NearestTargetCycler).</summary>
        private void CycleNearestTarget()
        {
            _targetCandidates.Clear();
            Vector3 hp = HeroPos;
            Camera cam = ActiveCamera;
            for (int i = 0; i < _enemies.Count; i++) AddTargetCandidate(_enemies[i], cam);
            if (_boss != null && _bossEngaged) AddTargetCandidate(_boss, cam);
            string next = _targetCycler.Next(_targetCandidates, hp.x, hp.z, NearestTargetCycler.DefaultMaxRangeMeters,
                IsTargetable(_target) ? _target.Id : null, Time.time);
            if (next == null) return;
            WorldEnemy picked = null;
            for (int i = 0; i < _enemies.Count && picked == null; i++) if (_enemies[i] != null && _enemies[i].Id == next) picked = _enemies[i];
            if (picked == null && _boss != null && _boss.Id == next) picked = _boss;
            if (picked == null) return;
            _target = picked;
            _queuedSlot = -1;
            _bufferedAttack = false;
        }

        private void AddTargetCandidate(WorldEnemy e, Camera cam)
        {
            if (e == null || string.IsNullOrEmpty(e.Id) || !IsTargetable(e) || IsEmerging(e)) return;
            if (e.State == EnemyState.Return) return;
            if (!IsJackpotAutoAttackEligible(e)) return;
            if (IsAutoTargetOnUnreachableCooldown(e)) return;
            Vector3 hp = HeroPos;
            Vector3 p = EnemyPos(e);
            if (!AutoAttackToggleRules.HasVerticalDeltaOk(hp.y, p.y)) return;
            if (cam != null)
            {
                Vector3 v = cam.WorldToViewportPoint(p + Vector3.up * 0.8f);
                if (v.z <= 0f || v.x < -0.02f || v.x > 1.02f || v.y < -0.02f || v.y > 1.02f) return; // fora da tela
            }
            if (!HasClearAttackLineOfSightForTarget(hp, e, _scene != null ? _scene.HeroTransform : null)) return;
            _targetCandidates.Add(new TargetCandidate(e.Id, p.x, p.z, true));
        }

        private void ShowClickMarker(Vector3 p)
        {
            if (_clickMarker == null) return;
            _clickMarkerTimer = 0.6f;
            _clickMarkerPos = p;
            PlaceRing(_clickMarker, p, 0.7f); // pontos validos antes de ligar (o anel recem-criado nasce todo na origem)
            _clickMarker.gameObject.SetActive(true);
        }

        private void UpdateUi(float dt)
        {
            if (_canvas == null) return;
            Camera cam = ActiveCamera;

            // Cursor contextual no overlay global: inimigo = Espada (Attack), interagível = Mão (Interact), chão = Movimento (Default), HUD/modal = Mão UI.
            if (!GameCursorTheme.IsUiPointerRequired && !UIInputBlocker.IsWorldPointerBlocked)
            {
                if (_hovered != null) GameCursorTheme.SetHoverKind(CursorHoverKind.Attack);
                else if (_hoverInteractable) GameCursorTheme.SetHoverKind(CursorHoverKind.Interact);
                else GameCursorTheme.SetHoverKind(CursorHoverKind.Default);
            }
            else
            {
                GameCursorTheme.SetHoverKind(CursorHoverKind.Default);
            }

            if (_hoverRing != null)
            {
                bool showHover = _hovered != null && _hovered != _target;
                _hoverRing.gameObject.SetActive(showHover);
                if (showHover) PlaceRing(_hoverRing, GroundAt(_hovered), _hovered.IsBoss ? 3.2f : Mathf.Max(0.9f, EffectiveTargetBodyRadius(_hovered) * 1.15f));
                bool showTarget = IsTargetable(_target);
                _targetRing.gameObject.SetActive(showTarget);
                if (_targetHalo != null) _targetHalo.gameObject.SetActive(showTarget);
                if (showTarget) UpdateTargetHighlight(_target);
            }
            if (_clickMarker != null && _clickMarkerTimer > 0f)
            {
                _clickMarkerTimer -= dt;
                PlaceRing(_clickMarker, _clickMarkerPos, Mathf.Lerp(0.15f, 0.7f, _clickMarkerTimer / 0.6f));
                if (_clickMarkerTimer <= 0f) _clickMarker.gameObject.SetActive(false);
            }

            bool hideOverhead = _heroDeathTimer > 0f || MenuOpenState.IsAnyFullMenuOpen || UIInputBlocker.IsModalOpen;

            // Ícone AAA de Alvo Selecionado (asas ciano ◀ [Nome] ▶ + HP + Nível + Retícula no corpo)
            if (!hideOverhead
                && _target != null && IsAlive(_target) && _target.T != null
                && !IsStrategicMiniBossOverlayOwningTarget(_target))
            {
                int pLv = LevelGapRewardPolicy.ResolvePlayerLevel(Hero);
                float tHpPct = _target.MaxHp > 0 ? Mathf.Clamp01((float)_target.Hp / _target.MaxHp) : 0f;
                bool tElite = _target.IsBoss || _target.Rank == MonsterCombatRank.General || _target.Rank == MonsterCombatRank.UniqueBoss;
                bool tGray = LevelGapRewardPolicy.ShouldGrayOutLevel(pLv, _target.Level, _target.IsBoss, _target.Rank);
                PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.SetActiveSelectedTarget(
                    _target.T,
                    _target.Name,
                    Mathf.Max(1, _target.Level),
                    tHpPct,
                    _target.Height,
                    FlatDist(HeroPos, EnemyPos(_target)),
                    tElite,
                    tGray);
            }
            else
            {
                PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.ClearActiveSelectedTarget();
            }

            // Barras de vida + pílulas + debuffs sobre a cabeça dos monstros, com anti-sobreposição e área segura da HUD
            int used = 0;
            _overheadEnemyScratch.Clear();
            _overheadLayoutScratch.Clear();
            _overheadShowNameScratch.Clear();
            _overheadInCombatScratch.Clear();
            _overheadHoveredScratch.Clear();
            _overheadRankScratch.Clear();
            if (hideOverhead)
            {
                HideAllOverheadBars();
            }
            else
            {
                if (cam != null)
                {
                    int playerLv = LevelGapRewardPolicy.ResolvePlayerLevel(Hero);
                    Vector3 heroPosNow = HeroPos;
                    for (int i = 0; i < _enemies.Count; i++)
                    {
                        var e = _enemies[i];
                        if (e == null) continue;
                        bool isAlive = IsAlive(e);
                        bool isVisibleInHierarchy = e.T != null && e.T.gameObject.activeInHierarchy;
                        float distToHero = (isAlive && isVisibleInHierarchy) ? FlatDist(heroPosNow, EnemyPos(e)) : -1f;
                        bool isInCombat = e.State == EnemyState.Chase || e.State == EnemyState.Attack;
                        bool isHovered = e == _hovered;
                        bool isTargeted = e == _target;
                        if (!EnemyCombatBarRules.ShouldShowOverheadBarWithContext(
                            isAlive,
                            isVisibleInHierarchy,
                            hideOverhead,
                            isInCombat,
                            e.ShowBarTimer,
                            isHovered,
                            isTargeted,
                            distToHero)) continue;
                        if (isTargeted && PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.IsDisplayingTarget(e.T)) continue;

                        Vector3 groundPos = GroundAt(e);
                        float anchorY = groundPos.y;
                        float liveY = e.T.position.y;
                        if (!float.IsNaN(liveY) && !float.IsInfinity(liveY) && Mathf.Abs(liveY - groundPos.y) <= 25f)
                            anchorY = Mathf.Max(groundPos.y, liveY - e.FootOffsetY);
                        Vector3 s = cam.WorldToScreenPoint(new Vector3(groundPos.x, anchorY + e.Height + 0.38f, groundPos.z));
                        if (!EnemyCombatBarRules.IsScreenAnchorVisible(s.x, s.y, s.z, Screen.width, Screen.height, marginPx: 0f)) continue;

                        var barRank = e.IsBoss || e.Rank == MonsterCombatRank.UniqueBoss
                            ? PlanetDiscover.Presentation.UI.EnemyBarRank.Boss
                            : (e.Rank == MonsterCombatRank.General
                                ? PlanetDiscover.Presentation.UI.EnemyBarRank.EliteOrGeneral
                                : PlanetDiscover.Presentation.UI.EnemyBarRank.Normal);
                        bool showName = EnemyCombatBarRules.ShouldShowOverheadNameplate(isInCombat, isHovered, isTargeted);
                        bool hasDebuffs = _enemyStatus.TryGetValue(e, out var stChk) && stChk != null && stChk.Statuses != null && stChk.Statuses.Count > 0;
                        float measuredHalfW = 0f;
                        for (int sIdx = 0; sIdx < _barPool.Count; sIdx++)
                        {
                            var boundSlot = _barPool[sIdx];
                            if (boundSlot != null && boundSlot.Styled != null && ReferenceEquals(boundSlot.Styled.LastBoundOwner, e))
                            {
                                measuredHalfW = boundSlot.Styled.MeasuredHalfWidth(showName);
                                break;
                            }
                        }
                        float halfW = measuredHalfW > 0f
                            ? measuredHalfW
                            : (barRank == PlanetDiscover.Presentation.UI.EnemyBarRank.Boss ? 102f
                                : (showName ? Mathf.Clamp((e.Name != null ? e.Name.Length : 6) * 3.8f + 16f, 68f, 118f) : 72f));

                        _overheadEnemyScratch.Add(e);
                        _overheadShowNameScratch.Add(showName);
                        _overheadInCombatScratch.Add(isInCombat);
                        _overheadHoveredScratch.Add(isHovered);
                        _overheadRankScratch.Add(barRank);
                        _overheadLayoutScratch.Add(new PlanetDiscover.Presentation.UI.EnemyOverheadLayoutItem
                        {
                            AnchorScreenPos = new Vector2(s.x, s.y),
                            HalfWidth = halfW,
                            ExtentUp = showName ? 27f : 7f,
                            ExtentDown = hasDebuffs ? 26f : 7f,
                            Priority = PlanetDiscover.Presentation.UI.EnemyOverheadBarStyleAndLayout.ComputePriority(isHovered, barRank, isInCombat, distToHero),
                            ShowNameplate = showName,
                            Visible = true
                        });
                    }

                    if (_overheadLayoutScratch.Count > 0)
                    {
                        Rect safeRect = PlanetDiscover.Presentation.UI.EnemyOverheadBarStyleAndLayout.ComputeSafeViewportRect(Screen.width, Screen.height);
                        bool hasTargetObs = PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.TryGetActiveTargetScreenRect(out Rect targetObs);
                        PlanetDiscover.Presentation.UI.EnemyOverheadBarStyleAndLayout.ResolveLayout(_overheadLayoutScratch, safeRect, hasTargetObs, targetObs);

                        for (int i = 0; i < _overheadEnemyScratch.Count; i++)
                        {
                            var item = _overheadLayoutScratch[i];
                            if (!item.Visible) continue;

                            var e = _overheadEnemyScratch[i];
                            var bar = GetBar(used++);
                            bar.Root.transform.position = new Vector3(item.ResolvedScreenPos.x, item.ResolvedScreenPos.y, 0f);
                            float hpPct = e.MaxHp > 0 ? Mathf.Clamp01((float)e.Hp / e.MaxHp) : 0f;
                            bool grayLevel = LevelGapRewardPolicy.ShouldGrayOutLevel(playerLv, e.Level, e.IsBoss, e.Rank);
                            if (bar.Styled != null)
                            {
                                bar.Styled.ApplyState(
                                    e,
                                    e.Name,
                                    e.Level,
                                    grayLevel,
                                    hpPct,
                                    dt,
                                    _overheadRankScratch[i],
                                    _overheadInCombatScratch[i],
                                    _overheadHoveredScratch[i],
                                    item.ShowNameplate);
                            }

                            List<ActiveStatusEffect> eStatuses = _enemyStatus.TryGetValue(e, out var stU) && stU != null ? stU.Statuses : null;
                            RefreshDebuffBadgeRow(bar.DebuffRow, bar.Debuffs, eStatuses, debuffsOnly: true, includeSecondsSuffix: false);
                        }
                    }
                }
                for (int i = used; i < _barPool.Count; i++)
                {
                    var unused = _barPool[i];
                    if (unused == null) continue;
                    if (unused.Root != null) unused.Root.SetActive(false);
                    unused.Styled?.ClearBinding();
                }
            }

            bool miniBossOwnsHud = IsStrategicMiniBossCardActive();
            bool menuOpen = MenuOpenState.IsAnyFullMenuOpen;
            bool bossBar = !miniBossOwnsHud && !menuOpen && _boss != null && _bossEngaged && IsAlive(_boss);
            if (_bossBarRoot != null)
            {
                // Saída animada da barra épica segura o objeto ativo (antes: desligava e religava todo quadro da saída)
                if (!CombatBarVisualRules.BossBarHoldsActiveForOutro(bossBar, _epicWasOn, _epicOutroT)) _bossBarRoot.SetActive(bossBar);
                UpdateEpicBossBar(bossBar, dt); // entrada/saída, rastro, fases, pulso e textos separados sem colisão
                if (bossBar)
                {
                    if (!_epicBossBuilt)
                    {
                        _bossBarFill.fillAmount = _boss.MaxHp > 0 ? (float)_boss.Hp / _boss.MaxHp : 0f;
                        _bossBarText.text = EnemyCombatBarRules.FormatBossDisplayName(_boss.Name);
                    }
                    List<ActiveStatusEffect> bossSt = _enemyStatus.TryGetValue(_boss, out var bsu) && bsu != null ? bsu.Statuses : null;
                    RefreshDebuffBadgeRow(_bossDebuffRow, _bossDebuffSlots, bossSt, debuffsOnly: false, includeSecondsSuffix: true);
                    if (_bossDebuffSummary != null)
                    {
                        bool en = Session != null && Session.ActiveLanguage == GameLanguage.EN;
                        string sum = EnemyCombatBarRules.FormatStatusSummaryRichText(_uiStatusScratch, maxEntries: 4, english: en);
                        bool hasSum = !string.IsNullOrEmpty(sum);
                        _bossDebuffSummary.gameObject.SetActive(hasSum);
                        if (hasSum) _bossDebuffSummary.text = sum;
                    }
                }
            }
            SyncStaticEpicBossBarBounds();

            if (bossBar || miniBossOwnsHud || menuOpen)
            {
                _targetHeader?.Hide();
                _headerShownEnemy = null;
            }
            else
            {
                UpdateTargetHeaderHud();
            }
        }

        private void SyncStaticEpicBossBarBounds()
        {
            bool vis = _bossBarRoot != null
                && _bossBarRoot.activeInHierarchy
                && (!_epicBossBuilt || (_epicBossGroup != null && _epicBossGroup.alpha > 0.01f));
            if (!vis)
            {
                IsEpicBossBarVisible = false;
                ActiveEpicBossBarBottomReferenceY = 0f;
                return;
            }

            float rootTop = _epicBossBuilt ? Mathf.Abs(EnemyCombatBarRules.EpicBossRootTopOffset) : 44f;
            float rootHeight = _epicBossBuilt ? EnemyCombatBarRules.EpicBossRootHeight : 44f;
            float rootBottom = rootTop + rootHeight;
            float bottom = rootBottom;

            if (_epicBossBuilt)
            {
                float postureTopY = EnemyCombatBarRules.ComputeEpicBossPostureTopOffsetY();
                bool postureOn = _postureRoot != null && _postureRoot.activeSelf;
                if (postureOn)
                    bottom = Mathf.Max(bottom, rootBottom - postureTopY + 27.5f);

                float debuffY = postureOn ? (postureTopY - 32f) : (postureTopY - 2f);
                if (_bossDebuffRow != null && _bossDebuffRow.activeSelf)
                    bottom = Mathf.Max(bottom, rootBottom - debuffY + 24f);
                if (_bossDebuffSummary != null && _bossDebuffSummary.gameObject.activeSelf && !string.IsNullOrEmpty(_bossDebuffSummary.text))
                    bottom = Mathf.Max(bottom, rootBottom - (debuffY - 28f) + 18f);
            }
            else
            {
                if (_bossDebuffRow != null && _bossDebuffRow.activeSelf)
                    bottom = Mathf.Max(bottom, rootBottom + 32f + 24f);
                if (_bossDebuffSummary != null && _bossDebuffSummary.gameObject.activeSelf && !string.IsNullOrEmpty(_bossDebuffSummary.text))
                    bottom = Mathf.Max(bottom, rootBottom + 60f + 18f);
            }

            IsEpicBossBarVisible = true;
            ActiveEpicBossBarBottomReferenceY = bottom;
        }

        private void UpdateTargetHeaderHud()
        {
            if (_targetHeader == null) return;
            if (_heroDeathTimer > 0f || Hero == null || MenuOpenState.IsAnyFullMenuOpen || IsStrategicMiniBossCardActive())
            {
                _targetHeader.Hide();
                _headerShownEnemy = null;
                return;
            }

            Vector3 heroPos = HeroPos;
            int lockedIdx = -1;
            int hoveredIdx = -1;
            int nearestEngagedIdx = -1;
            float bestEngagedDist = 36f;
            int nearestDamagedIdx = -1;
            float bestDamagedDist = 36f;

            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (!IsAlive(e) || e.T == null) continue;
                if (e == _target) lockedIdx = i;
                if (e == _hovered) hoveredIdx = i;

                float d = FlatDist(heroPos, EnemyPos(e));
                if ((e.State == EnemyState.Chase || e.State == EnemyState.Attack) && d < bestEngagedDist)
                {
                    bestEngagedDist = d;
                    nearestEngagedIdx = i;
                }
                if (e.ShowBarTimer > 0f && d < bestDamagedDist)
                {
                    bestDamagedDist = d;
                    nearestDamagedIdx = i;
                }
            }

            int pick = EnemyCombatBarRules.SelectPriorityTargetIndex(lockedIdx, hoveredIdx, nearestEngagedIdx, nearestDamagedIdx);
            WorldEnemy shown = pick >= 0 ? _enemies[pick] : null;
            if (shown == null && _boss != null && IsAlive(_boss) && (_boss == _target || _boss == _hovered))
                shown = _boss;

            if (shown == null || IsStrategicMiniBossOverlayOwningTarget(shown))
            {
                _targetHeader.Hide();
                _headerShownEnemy = null;
                return;
            }

            _headerShownEnemy = shown;
            bool english = Session != null && Session.ActiveLanguage == GameLanguage.EN;
            float dist = FlatDist(heroPos, EnemyPos(shown));
            bool isEliteOrBoss = shown.IsBoss || shown.Rank == MonsterCombatRank.General || shown.Rank == MonsterCombatRank.UniqueBoss;

            // Alvo do Alvo (Target-of-Target): aliado extra ou parceiro se estiver segurando aggro, senão o Herói
            var partner = PartnerUnit;
            var extra = _scene != null ? _scene.ExtraAllyUnit : null;
            bool partnerAlive = partner != null && !partner.IsDowned && partner.CurrentHp > 0;
            bool extraAlive = extra != null && !extra.IsDowned && extra.CurrentHp > 0
                && !ReferenceEquals(extra, Hero) && !ReferenceEquals(extra, partner);
            bool extraAggro = extraAlive && (
                shown.AttackTargetKind == EnemyPriorityTargetKind.ExtraAlly
                || (shown.LastAttackerKind == EnemyPriorityTargetKind.ExtraAlly && shown.LastAttackerTimer > 0f)
                || string.Equals(shown.Enmity.GetTopHateUnitId(), ExtraAllyThreatId, StringComparison.Ordinal));
            bool partnerAggro = !extraAggro && partnerAlive && (
                shown.AttackTargetKind == EnemyPriorityTargetKind.Partner
                || (shown.LastAttackerKind == EnemyPriorityTargetKind.Partner && shown.LastAttackerTimer > 0f)
                || string.Equals(shown.Enmity.GetTopHateUnitId(), PartnerUnitId, StringComparison.Ordinal));
            var aggroUnit = extraAggro ? extra : (partnerAggro ? partner : Hero);
            string aggroName = aggroUnit != null ? aggroUnit.Name : null;
            int aggroLv = aggroUnit != null ? Mathf.Max(1, aggroUnit.Level) : 1;
            float aggroHpPct = aggroUnit != null && aggroUnit.MaxHp > 0
                ? Mathf.Clamp01((float)aggroUnit.CurrentHp / aggroUnit.MaxHp)
                : 1f;

            // Barra de conjuração inimiga (habilidades especiais telegrafadas, ex.: Rajada de Magma)
            string castName = null;
            float castRem = 0f;
            float castDur = 0f;
            Color? castColor = null;
            if (shown.IsRangedFireWolf && shown.WolfPendingBarrage && shown.AttackImpactTimer > 0.02f)
            {
                castName = english ? "Magma Barrage" : "Rajada de Magma";
                castRem = shown.AttackImpactTimer;
                castDur = KharDunLavaWolfRules.FireSpitWindupSeconds;
                castColor = new Color(1.0f, 0.44f, 0.14f, 0.96f);
            }

            List<ActiveStatusEffect> statuses = _enemyStatus.TryGetValue(shown, out var su) && su != null ? su.Statuses : null;
            string targetKey = (!string.IsNullOrEmpty(shown.SpeciesId) ? shown.SpeciesId : "khardun_enemy")
                + "#" + (!string.IsNullOrEmpty(shown.Id) ? shown.Id : shown.GetHashCode().ToString());

            _targetHeader.RefreshForWorldTarget(
                targetKey,
                shown.Name,
                Mathf.Max(1, shown.Level),
                Mathf.Max(0, shown.Hp),
                Mathf.Max(1, shown.MaxHp),
                dist,
                isEliteOrBoss,
                aggroName,
                aggroLv,
                aggroHpPct,
                statuses,
                castName,
                castRem,
                castDur,
                null,
                castColor,
                english);
        }

        /// <summary>Oculta imediatamente todas as barras de HP sobre a cabeça dos inimigos e libera referências presas.</summary>
        public void HideAllOverheadBars()
        {
            for (int i = 0; i < _barPool.Count; i++)
            {
                var bar = _barPool[i];
                if (bar == null) continue;
                if (bar.Root != null) bar.Root.SetActive(false);
                bar.Styled?.ClearBinding();
            }
        }

        private EnemyOverheadBarSlot GetBar(int index)
        {
            while (_barPool.Count <= index)
            {
                var styled = PlanetDiscover.Presentation.UI.StyledEnemyOverheadBar.Build(
                    _canvas.transform,
                    PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont,
                    "EnemyHpBar",
                    PlanetDiscover.Presentation.UI.EnemyBarRank.Normal);
                var slot = new EnemyOverheadBarSlot
                {
                    Styled = styled,
                    Root = styled.Root,
                    Bg = styled.BarFrame,
                    Border = styled.BarOutline,
                    Fill = styled.BarFill,
                    Name = styled.NameLabel
                };
                // Fileira compacta de ícones de debuffs logo abaixo da barra de HP sobre o monstro
                slot.DebuffRow = BuildDebuffRow("OverheadDebuffs", styled.Root.transform,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -4f), EnemyCombatBarRules.MaxOverheadDebuffSlots, 18f, 3f, 8, slot.Debuffs);
                slot.DebuffRow.SetActive(false);

                _barPool.Add(slot);
            }
            var b = _barPool[index];
            b.Root.SetActive(true);
            return b;
        }

        // ===== F9 — malha andável (debug, SÓ Editor/Development Build, desligada por padrão) =====
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void ToggleNavOverlay()
        {
            bool show = _navOverlay == null || !_navOverlay.activeSelf;
            if (_navOverlay != null) Destroy(_navOverlay);
            _navOverlay = show ? BuildNavOverlay() : null;
            _scene.Toast(show ? "DEBUG F9: malha andável (azul = 1 anda · vermelho = 0 bloqueado)" : "DEBUG F9: malha oculta");
        }

        private GameObject BuildNavOverlay()
        {
            var nav = Nav;
            if (nav == null) return null;
            int cells = nav.Width * nav.Height;
            var verts = new List<Vector3>(cells * 4);
            var cols = new List<Color>(cells * 4);
            var tris = new List<int>(cells * 6);
            var blue = new Color(0.15f, 0.45f, 1f, 0.38f);
            var red = new Color(1f, 0.15f, 0.12f, 0.38f);
            float h = nav.TileSize * 0.44f;
            for (int gx = 0; gx < nav.Width; gx++)
            for (int gy = 0; gy < nav.Height; gy++)
            {
                float cx = nav.CellCenterX(gx), cz = nav.CellCenterZ(gy);
                float y = nav.CellWorldY(gx, gy) + 0.06f;
                int b = verts.Count;
                verts.Add(new Vector3(cx - h, y, cz - h));
                verts.Add(new Vector3(cx - h, y, cz + h));
                verts.Add(new Vector3(cx + h, y, cz + h));
                verts.Add(new Vector3(cx + h, y, cz - h));
                var c = nav.IsWalkable(gx, gy) ? blue : red;
                cols.Add(c); cols.Add(c); cols.Add(c); cols.Add(c);
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            }
            var mesh = new Mesh { name = "KharDunNavDebug", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            var go = new GameObject("DEBUG_F9_NavGrid");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = LineMaterial(); // Sprites/Default usa cor de vértice + alpha (overlay separado, não toca no chão)
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }
#endif

        // ===== Utilidades =====
        private Vector3 HeroPos => _scene.HeroTransform != null ? _scene.HeroTransform.position : _scene.CameraFocusPoint;

        private Vector3 EnemyPos(WorldEnemy e)
        {
            if (e.IsBoss && e.Boss != null && e.Boss.Brain != null)
                return new Vector3(e.Boss.Brain.PosX, _bossGroundY, e.Boss.Brain.PosZ);
            return e.T != null ? e.T.position : e.Home;
        }

        private Vector3 GroundAt(WorldEnemy e)
        {
            Vector3 p = EnemyPos(e);
            return new Vector3(p.x, e.IsBoss ? _bossGroundY : e.GroundY, p.z);
        }

        private static bool IsAlive(WorldEnemy e) =>
            e != null && e.State != EnemyState.Dead && e.State != EnemyState.Dying && e.State != EnemyState.Emerging && e.Hp > 0; // saindo da terra = invulnerável

        private WorldEnemy FindNearestAlive(Vector3 from, float maxDist)
        {
            WorldEnemy best = null;
            float bd = maxDist;
            for (int i = -1; i < _enemies.Count; i++)
            {
                var e = i < 0 ? _boss : _enemies[i];
                if (!IsAlive(e) || (e.IsBoss && !_bossEngaged)) continue;
                float d = FlatDist(from, EnemyPos(e));
                if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        private WorldEnemy FindNearestEngaged(Vector3 from, float maxDist)
        {
            WorldEnemy best = null;
            float bd = maxDist;
            for (int i = -1; i < _enemies.Count; i++)
            {
                var e = i < 0 ? _boss : _enemies[i];
                if (!IsAlive(e)) continue;
                bool engaged = e.IsBoss ? _bossEngaged : (e.State == EnemyState.Chase || e.State == EnemyState.Attack);
                if (!engaged) continue;
                float d = FlatDist(from, EnemyPos(e));
                if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        private static float FlatDist(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
    }
}
