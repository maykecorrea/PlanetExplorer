using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// "Nascimento das trevas" de TODOS os monstros (renascimento no mapa e onda da guerra dos pilares):
    /// sigilo de 7 pontas invertido roxo (DarkSpawnSigilFx, pool) → o corpo sai da terra conforme o corpo
    /// (MonsterEmergenceStyleCatalog) → rugido curto → IA ligada. Durante tudo: invulnerável e sem IA.
    /// Também: a onda de 20 monstros da combinação errada dos pilares (Cenário B).
    /// Compatível com o KharDunCrabCreatureAnimator (fix/crab-alive): aqui só se move/gira a RAIZ do inimigo;
    /// a pose procedural das pernas/pinças dele fica por conta dele.
    /// </summary>
    public sealed partial class KharDunWorldCombatController
    {
        private sealed partial class WorldEnemy
        {
            public readonly MonsterEmergenceClock Emergence = new MonsterEmergenceClock();
            public Vector3 EmergeGround;     // posição final (pé no chão)
            public float EmergeYaw;
            public float EmergePhase;        // dessincroniza wobble
            public DarkSpawnSigilFx EmergeFx;
            public bool EmergeAnimStarted;
            public bool EmergeAggroOnDone;   // onda da guerra: sai já caçando o herói
            public bool IsPuzzleWave;        // onda dos pilares: sem renascer, sem progresso de socket, sem super baú
            public Vector3 BaseScale = Vector3.one;
        }

        /// <summary>Desliga o nascimento das trevas (ex.: rewind da morte reposiciona todos na hora).</summary>
        private bool _suppressEmergence;

        /// <summary>O inimigo pode tomar dano/ser alvo? (falso durante o nascimento).</summary>
        private static bool IsEmerging(WorldEnemy e) => e != null && e.State == EnemyState.Emerging;


        /// <param name="earthOnly">Renascer comum (Mayke t410u): sai da TERRA — fendas, poeira e pedrinhas, sem sigilo roxo.
        /// A onda das trevas do pilar mantém o sigilo.</param>
        private void BeginEmergence(WorldEnemy e, bool aggroOnDone = false, bool earthOnly = false)
        {
            if (e == null || e.T == null || e.IsBoss) return;
            var profile = MonsterEmergenceStyleCatalog.Resolve(e.SpeciesId, e.T.name, forceBoss: false);
            e.Emergence.Begin(profile);
            e.EmergeGround = e.T.position;
            e.EmergeYaw = e.T.eulerAngles.y;
            e.EmergePhase = (EnemyCrowdSteering.StableHash(e.Id) & 1023) / 1023f * 6.28f;
            e.EmergeAnimStarted = false;
            e.EmergeAggroOnDone = aggroOnDone;
            e.BaseScale = e.T.localScale;
            e.State = EnemyState.Emerging;
            e.ShowBarTimer = 0f;

            Vector3 fwd = CameraFlatForward();
            var fx = DarkSpawnVfxPool.Acquire();
            fx.Play(new Vector3(e.EmergeGround.x, e.GroundY, e.EmergeGround.z), fwd, profile,
                MonsterEmergenceStyleCatalog.SigilDrawSeconds, e.Emergence.RiseSeconds,
                MonsterEmergenceStyleCatalog.RoarBeatSeconds * (profile.IsBoss ? 2f : 1f), earthOnly);
            e.EmergeFx = fx;
            if (e.Crab != null) { e.Crab.SuppressLocomotionSampling = true; e.Crab.SyncPosition(); }
            ApplyEmergencePose(e); // já enterrado neste frame
        }

        private Vector3 CameraFlatForward()
        {
            var cam = ActiveCamera;
            if (cam == null) return Vector3.forward;
            Vector3 f = cam.transform.forward; f.y = 0f;
            return f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
        }

        /// <summary>Avança o nascimento. Retorna true enquanto ainda está saindo (o TickEnemies pula IA/movimento).</summary>
        private bool TickEmergence(WorldEnemy e, float dt)
        {
            if (e.State != EnemyState.Emerging) return false;
            bool done = e.Emergence.Advance(dt);
            var phase = e.Emergence.Phase;
            if (!e.EmergeAnimStarted && phase == MonsterEmergencePhase.Rising)
            {
                e.EmergeAnimStarted = true;
                // Humanoide: agachado → de pé enquanto sobe (pé plantado). Antes: clip de ESCALADA, cujo quadril sobe
                // sozinho no clip — somado à subida da raiz, o corpo aparecia ACIMA do chão ("saindo do céu", t410u).
                if (e.Anim != null && e.Emergence.Profile.Body == MonsterEmergenceBody.HumanoidClaw)
                {
                    float rise = e.Emergence.RiseSeconds;
                    var info = e.Anim.PlayTimedAction(EmergeRiseClip, HeroMotionState.SoldierIdle, rise * 0.5f, "emerge", null, 0.05f, 0.5f, 1.5f, rise + 0.35f);
                    if (!info.Valid) e.Anim.TriggerActionAnimation(HeroMotionState.MonsterIdle2, rise);
                }
            }
            if (phase == MonsterEmergencePhase.RoarBeat && e.EmergeAnimStarted && e.Anim != null && e.Emergence.Profile.Body == MonsterEmergenceBody.HumanoidClaw)
            {
                e.EmergeAnimStarted = false; // uma vez
                e.Anim.TriggerActionAnimation(HeroMotionState.MonsterIdle2, MonsterEmergenceStyleCatalog.RoarBeatSeconds + 0.2f);
                SfxLibrary.PlayFirstAt("monsters", RoarNamesFor(e.SpeciesId), e.EmergeGround, 0.7f);
            }
            if (!done) { ApplyEmergencePose(e); return true; }
            FinishEmergence(e);
            return false;
        }

        private const string EmergeRiseClip = "Pro_Melee_Axe_Pack_crouch to standing idle";
        private static readonly string[] RoarStone = { "colosso_pedra_aggro" };
        private static readonly string[] RoarStrong = { "scout_strong_aggro" };
        private static readonly string[] RoarWeak = { "scout_weak_aggro" };
        private static string[] RoarNamesFor(string species)
        {
            if (string.IsNullOrEmpty(species)) return RoarWeak;
            if (species.Contains("stone") || species.Contains("colosso")) return RoarStone;
            if (species.Contains("strong")) return RoarStrong;
            return RoarWeak;
        }

        private void FinishEmergence(WorldEnemy e)
        {
            e.Emergence.Cancel();
            e.T.localScale = e.BaseScale;
            e.T.rotation = Quaternion.Euler(0f, e.EmergeYaw, 0f);
            SetEnemyGroundPos(e, e.EmergeGround.x, e.EmergeGround.z);
            if (e.Crab != null) { e.Crab.SuppressLocomotionSampling = false; e.Crab.SyncPosition(); }
            e.EmergeFx = null; // o FX termina sozinho (fade) e volta ao pool
            e.Velocity = Vector3.zero;
            e.SenseTimer = 0.1f;
            if (e.EmergeAggroOnDone)
            {
                e.Enmity.AddEnmity(HeroUnitId, 300f, 500f);
                e.State = EnemyState.Chase;
                e.Awareness = MonsterAwareness.Engaged;
                e.UnseenSeconds = 0f;
                e.EngagedSenseTimer = 0f;
                e.TargetBlockedSeconds = 0f;
                e.LastProbeHadPhysicalLos = false;
                e.HasEngagedProbeTarget = false;
                e.AlertTargetKind = EnemyPriorityTargetKind.Hero;
                e.AttackTargetKind = EnemyPriorityTargetKind.Hero;
                e.RepathTimer = 0f;
                e.ShowBarTimer = 3f;
                UpdateCombatStanceFlag(e);
            }
            else e.State = EnemyState.Idle;
        }

        private void CancelEmergence(WorldEnemy e)
        {
            if (e == null) return;
            if (e.EmergeFx != null && e.EmergeFx.IsPlaying) e.EmergeFx.Stop();
            e.EmergeFx = null;
            if (e.State == EnemyState.Emerging && e.T != null)
            {
                e.T.localScale = e.BaseScale;
                e.T.rotation = Quaternion.Euler(0f, e.EmergeYaw, 0f);
                SetEnemyGroundPos(e, e.EmergeGround.x, e.EmergeGround.z);
                e.State = EnemyState.Idle;
            }
            if (e.Crab != null) { e.Crab.SuppressLocomotionSampling = false; e.Crab.SyncPosition(); }
            e.Emergence.Cancel();
        }

        private void ApplyEmergencePose(WorldEnemy e)
        {
            var p = e.Emergence.Profile;
            float t = e.Emergence.Elapsed + e.EmergePhase;
            ComputeEmergencePose(p.Body, p.IsBoss, e.Emergence.Rise01, t, e.Height,
                out float dy, out float pitch, out float roll, out float spin, out float side, out float scale);
            Vector3 right = Quaternion.Euler(0f, e.EmergeYaw, 0f) * Vector3.right;
            if (dy > 0f) dy = 0f; // nunca acima do chão (o "estouro" do caranguejo passava do solo e caía = "do céu")
            e.T.position = e.EmergeGround + Vector3.up * dy + right * side;
            e.T.rotation = Quaternion.Euler(pitch, e.EmergeYaw + spin, roll);
            e.T.localScale = e.BaseScale * scale;
        }

        /// <summary>
        /// Pose da raiz durante a saída (puro, usado também nas capturas): <paramref name="rise01"/> 0 = todo enterrado, 1 = de pé.
        /// dy em metros (negativo = abaixo do chão), ângulos em graus (pitch + = inclina para frente), side = balanço lateral.
        /// </summary>
        public static void ComputeEmergencePose(MonsterEmergenceBody body, bool boss, float rise01, float t, float height,
            out float dy, out float pitch, out float roll, out float spin, out float side, out float scale)
        {
            float h = Mathf.Max(0.6f, height);
            float r = Mathf.Clamp01(rise01);
            float inv = 1f - r;
            float shake = boss ? 1.6f : 1f;
            spin = 0f; side = 0f; scale = 1f;
            switch (body)
            {
                case MonsterEmergenceBody.HumanoidClaw:
                {
                    // Puxadas: sobe em 3 trancos (mão, cabeça, tronco) — "se arrastando para fora"
                    float pulls = r + 0.07f * Mathf.Sin(r * Mathf.PI * 6f) * inv;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(pulls)); // começa devagar (cavando), acelera, assenta
                    dy = -h * 1.02f * (1f - k);
                    pitch = Mathf.Lerp(42f, 0f, Mathf.SmoothStep(0f, 1f, r)) + 5f * Mathf.Sin(t * 11f) * inv;
                    roll = 7f * Mathf.Sin(t * 8.3f) * inv * shake;
                    side = 0.05f * Mathf.Sin(t * 5.1f) * inv;
                    break;
                }
                case MonsterEmergenceBody.QuadrupedScramble:
                {
                    float k = 1f - Mathf.Pow(inv, 3f);
                    dy = -h * 1.1f * (1f - k);
                    // focinho primeiro (nariz para cima = pitch negativo), ombros arfando
                    pitch = Mathf.Lerp(-38f, 0f, Mathf.SmoothStep(0f, 1f, r)) + 9f * Mathf.Sin(t * 7.5f) * inv;
                    roll = 5f * Mathf.Sin(t * 13f) * inv * shake;
                    side = 0.09f * Mathf.Sin(t * 23f) * inv; // patas cavando
                    break;
                }
                case MonsterEmergenceBody.CrabBurst:
                {
                    // estoura: passa do chão (overshoot) e cai de volta, carapaça primeiro, chacoalhando
                    float c1 = 1.70158f * 1.6f, c3 = c1 + 1f;
                    float x = r - 1f;
                    float back = 1f + c3 * x * x * x + c1 * x * x;
                    dy = -h * 1.25f * (1f - back);
                    pitch = -14f * inv + 4f * Mathf.Sin(t * 26f) * inv;
                    roll = 12f * Mathf.Sin(t * 31f) * inv * shake;
                    side = 0.04f * Mathf.Sin(t * 37f) * inv;
                    break;
                }
                case MonsterEmergenceBody.SerpentCoil:
                {
                    float k = Mathf.SmoothStep(0f, 1f, r);
                    dy = -h * 1.3f * (1f - k);
                    spin = 540f * (1f - k);                       // enrola subindo pelo buraco
                    pitch = 10f * Mathf.Sin(t * 4f) * inv;
                    roll = 18f * Mathf.Sin(t * 3.2f) * inv;
                    side = 0.18f * Mathf.Sin(t * 4.5f) * inv;
                    break;
                }
                case MonsterEmergenceBody.FlyingPortal:
                {
                    float k = 1f - Mathf.Pow(inv, 2.4f);
                    dy = -h * 0.95f * (1f - k) + 0.12f * Mathf.Sin(t * 6f) * inv;
                    pitch = 6f * Mathf.Sin(t * 5f) * inv;
                    roll = 6f * Mathf.Sin(t * 4.1f) * inv;
                    scale = Mathf.Lerp(0.55f, 1f, k);
                    break;
                }
                default:
                {
                    float k = Mathf.SmoothStep(0f, 1f, r);
                    dy = -h * 1.0f * (1f - k);
                    pitch = 8f * inv;
                    roll = 5f * Mathf.Sin(t * 9f) * inv * shake;
                    break;
                }
            }
            if (boss) { roll += 3f * Mathf.Sin(t * 41f) * inv; }
            if (dy > 0f) dy = 0f; // Mayke t410u: SAI DA TERRA — a raiz nunca passa acima do chão (nada de "cair do céu")
        }

        // ===================== Guerra dos Pilares (combinação errada) =====================
        private readonly List<WorldEnemy> _waveEnemies = new List<WorldEnemy>();
        private readonly List<GameObject> _waveVisualPool = new List<GameObject>();
        private readonly List<string> _waveVisualSpecies = new List<string>();
        private float _waveStagger;
        private readonly List<float> _waveSpawnAt = new List<float>();
        private bool _waveActive;

        /// <summary>Todos os monstros da onda morreram (o enigma reseta para nova tentativa).</summary>
        public event Action PillarWarCleared;
        public bool IsPillarWarActive => _waveActive;
        public int PillarWarAliveCount
        {
            get { int n = 0; for (int i = 0; i < _waveEnemies.Count; i++) if (_waveEnemies[i].State != EnemyState.Dead) n++; return n; }
        }

        /// <summary>Quais modelos/espécies a guerra usa (Monstros de Pedra da lore do Cenário B + Batedores Pesados).</summary>
        public static string WaveSpeciesFor(int i) => (i % 10) < 7 ? "cavern_stone_monster" : "khardun_scout_strong";

        /// <summary>
        /// Começa a guerra: <paramref name="count"/> monstros Lv.<paramref name="minLevel"/>+ nascem das trevas em anéis
        /// em volta de <paramref name="center"/> (só célula andável), escalonados em ~2,4 s. Os visuais são reaproveitados.
        /// </summary>
        public void StartPillarWar(Vector3 center, int count, int minLevel, int maxLevel)
        {
            ClearPillarWar(silent: true);
            DarkSpawnVfxPool.Prewarm(count);
            var nav = Nav;
            var rng = Session != null ? Session.Rng : new System.Random(77);
            Vector3 heroAnchor = _scene != null ? _scene.ResolveHeroAnchorForSpawn(center) : center;
            Func<int, int, bool> extraAllowed = _scene != null
                ? (Func<int, int, bool>)((gx, gy) => _scene.IsTileSafeForAmbushSpawn(gx, gy))
                : null;
            var spawnPositions = EnemyRespawnRules.BuildReachableRingSpawnPositions(
                nav,
                heroAnchor.x,
                heroAnchor.z,
                center.x,
                center.z,
                count,
                extraAllowed,
                minHeroSeparationMeters: 4.2f,
                minRingRadiusMeters: 18.5f,
                ringStepMeters: 1.8f);

            float minRingD = float.MaxValue, maxRingD = 0f;
            for (int i = 0; i < spawnPositions.Count; i++)
            {
                float d = Vector2.Distance(new Vector2(spawnPositions[i].x, spawnPositions[i].z), new Vector2(center.x, center.z));
                if (d < minRingD) minRingD = d;
                if (d > maxRingD) maxRingD = d;
            }
            if (maxRingD <= minRingD + 0.01f) { minRingD = 18.5f; maxRingD = 26.0f; }

            int placed = 0;
            for (int i = 0; i < spawnPositions.Count; i++)
            {
                string species = WaveSpeciesFor(i);
                var go = AcquireWaveVisual(species, i);
                if (go == null) continue;

                float x = spawnPositions[i].x;
                float z = spawnPositions[i].z;

                float distFromCenter = Vector2.Distance(new Vector2(x, z), new Vector2(center.x, center.z));
                int lvl = MapDepthLevelRules.ComputePillarWarRingLevel(distFromCenter, minRingD, maxRingD, minLevel, maxLevel);
                var rank = MonsterCombatRank.Soldier;
                var entry = MonsterBestiaryCodex.GetMonster(species);
                string display = entry != null ? entry.Name : "Monstro das Trevas";
                var baseEnemy = CombatEarlyGameBalanceSystem.CreateBalancedEnemyForLevel(lvl, false, display);
                var prof = CombatEarlyGameBalanceSystem.GetRankCombatProfile(rank);
                bool isLavaWolf = KharDunLavaWolfRules.IsLavaWolfName(go.name) || KharDunLavaWolfRules.IsLavaWolfName(species);
                KharDunLavaWolfAnimator wolf = null;
                Transform enemyT = go.transform;
                if (isLavaWolf)
                {
                    wolf = KharDunLavaWolfAnimator.Attach(enemyT);
                    if (wolf != null) enemyT = wolf.transform;
                }
                var e = new WorldEnemy
                {
                    Id = "pillar_war_" + i,
                    SocketName = "PillarWar_" + i,
                    SpeciesId = species,
                    Name = display,
                    Rank = rank,
                    Level = lvl,
                    MaxHp = Mathf.Max(1, Mathf.RoundToInt(baseEnemy.BaseMaxHp * prof.HpMultiplier)),
                    Atk = Mathf.Max(1, Mathf.RoundToInt(baseEnemy.BaseAtk * prof.AtkMultiplier)),
                    Def = Mathf.Max(0, Mathf.RoundToInt(baseEnemy.BaseDef * prof.DefMultiplier)),
                    T = enemyT,
                    Anim = wolf != null ? null : go.GetComponent<HeroAnimationController>(),
                    Wolf = wolf,
                    IsRangedFireWolf = isLavaWolf,
                    WolfSpecialSkillCd = 3.2f,
                    State = EnemyState.Dead,
                    AttackRange = isLavaWolf ? KharDunLavaWolfRules.FireSpitAttackRangeMeters : 2.75f,
                    MoveSpeed = isLavaWolf ? KharDunLavaWolfRules.MoveSpeedMetersPerSecond : KharDunCrabRules.DefaultEnemyMoveSpeed,
                    AttackCd = 1.2f,
                    IsPuzzleWave = true
                };
                e.Hp = e.MaxHp;
                enemyT.gameObject.SetActive(true);
                enemyT.rotation = Quaternion.Euler(0f, Mathf.Atan2(center.x - x, center.z - z) * Mathf.Rad2Deg, 0f);
                if (HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(enemyT, out Bounds b))
                {
                    e.Height = Mathf.Max(1.2f, b.size.y);
                    e.FootOffsetY = enemyT.position.y - b.min.y;
                }
                SetEnemyGroundPos(e, x, z);
                e.Home = enemyT.position;
                e.HomeYaw = enemyT.eulerAngles.y; e.HomeYawSet = true;
                e.MoveInit = true;
                e.Radius = 0.45f;
                e.Rng = new System.Random(EnemyCrowdSteering.StableHash(e.Id));
                e.IdleTimer = 2f;
                enemyT.gameObject.SetActive(false); // aparece no próprio tempo (escalonado)
                ArmWorldEnemy(e);
                _enemies.Add(e);
                _waveEnemies.Add(e);
                _waveSpawnAt.Add(0.15f + placed * 0.12f + (float)rng.NextDouble() * 0.25f);
                placed++;
            }
            _waveStagger = 0f;
            _waveActive = _waveEnemies.Count > 0;
            if (!_waveActive)
                PillarWarCleared?.Invoke();
        }

        /// <summary>Remove a onda (morte do herói / enigma resolvido). Visuais ficam no pool, desligados.</summary>
        public void ClearPillarWar(bool silent = false)
        {
            for (int i = 0; i < _waveEnemies.Count; i++)
            {
                var e = _waveEnemies[i];
                CancelEmergence(e);
                CancelCustomMonsterSkill(e);
                e.AttackImpactTimer = -1f;
                e.WolfPendingBarrage = false;
                if (_target == e) { _target = null; _queuedSlot = -1; _bufferedAttack = false; }
                if (_partnerTarget == e) _partnerTarget = null;
                if (_hovered == e) _hovered = null;
                if (e.T != null) e.T.gameObject.SetActive(false);
                _enemies.Remove(e);
            }
            bool had = _waveEnemies.Count > 0;
            _waveEnemies.Clear();
            _waveSpawnAt.Clear();
            _waveActive = false;
            if (had && !silent) PillarWarCleared?.Invoke();
        }

        /// <summary>Chamado no Tick: solta a onda escalonada e detecta o fim da guerra.</summary>
        private void TickPillarWar(float dt)
        {
            if (!_waveActive) return;
            _waveStagger += dt;
            bool anyAlive = false;
            for (int i = 0; i < _waveEnemies.Count; i++)
            {
                var e = _waveEnemies[i];
                if (_waveSpawnAt[i] >= 0f && _waveStagger >= _waveSpawnAt[i])
                {
                    _waveSpawnAt[i] = -1f;
                    e.T.gameObject.SetActive(true);
                    e.Anim?.ResetAlive(true);
                    e.Hp = e.MaxHp;
                    BeginEmergence(e, aggroOnDone: true);
                }
                if (_waveSpawnAt[i] >= 0f || e.State != EnemyState.Dead) anyAlive = true;
            }
            if (!anyAlive)
            {
                ClearPillarWar(silent: true);
                PillarWarCleared?.Invoke();
            }
        }

        private GameObject AcquireWaveVisual(string species, int index)
        {
            for (int i = 0; i < _waveVisualPool.Count; i++)
            {
                var g = _waveVisualPool[i];
                if (g == null || g.activeSelf || _waveVisualSpecies[i] != species) continue;
                bool inUse = false;
                for (int k = 0; k < _waveEnemies.Count; k++) if (_waveEnemies[k].T == g.transform) { inUse = true; break; }
                if (!inUse) return g;
            }
            var prefab = Resources.Load<GameObject>("Models/KharDun/" + species);
            if (prefab == null) return null;
            var go = Instantiate(prefab);
            go.name = species; // "monster"/"scout" no nome: mesmas regras de textura/animação das cenas
            HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
            ScaleToHeight(go, species.Contains("stone") ? 2.05f : 1.95f);
            KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(go, "Models/KharDun/" + species);
            HeroRuntimeSpawnAndLocomotion.AttachAmbientHumanoidAnimation(go, HeroMotionState.MonsterIdle2, 0.25f + (index % 7) * 0.31f, true);
            MonsterEmberGlow.AttachIfSupported(go.transform, species);
            go.SetActive(false);
            _waveVisualPool.Add(go);
            _waveVisualSpecies.Add(species);
            return go;
        }

        private static void ScaleToHeight(GameObject go, float targetHeight)
        {
            if (!HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(go.transform, out Bounds b) || b.size.y < 0.01f) return;
            float s = targetHeight / b.size.y;
            go.transform.localScale *= s;
        }

        /// <summary>Capturas: força o relógio de um inimigo do nascimento (sem esperar frames).</summary>
        internal void DebugStepAllEmergences(float dt)
        {
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e.State != EnemyState.Emerging) continue;
                TickEmergence(e, dt);
                if (e.EmergeFx != null) e.EmergeFx.StepForCapture(dt);
            }
        }
    }
}
