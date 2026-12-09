using System.Collections.Generic;
using System.Linq;
using PlanetDiscover.Core;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.Input;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>Guardiões (Gigante Árvore, Serpente + Tribunal), Portão de Luz e combate "lite" da superfície.</summary>
    public sealed partial class VaelMoraSceneRuntimeController
    {
        // ================================================================ combate lite (espelha os tempos de Khar-Dûn)
        public const float LightCooldown = 0.55f, LightImpact = 0.20f, HeavyCooldown = 1.4f, HeavyImpact = 0.35f, EnemyTelegraph = 0.45f;
        private float _atkCd, _atkImpactT = -1f;
        private bool _atkHeavy;
        private float _rootSnareT;
        public bool RootSnared => _rootSnareT > 0f;

        public sealed class SurfaceMob
        {
            public VaelMoraMobKind Kind; public VaelMoraMobDef Def; public string Id;
            public Transform T; public Vector3 Home; public int Hp;
            public float Timer, AtkCd, Fuse, SnareCd; public bool Telegraph, Alive = true, Aggro, ShieldBroken, HitThisFrame;
            public int HeavyHits; public TextMesh Label;
            // fase 3 (modelos do Mayke): rig por script, ronda, investida + streaming visual por distância (50x mobs a 60 FPS)
            public VaelMoraMobRig Rig; public GameObject VisualGo; public bool VisualSpawned; public bool IsSwarm;
            public Vector3[] Patrol; public int PatrolIdx; public float PatrolWait, DeathT, DashT; public Vector3 DashDir; public bool DashHit;
            // navegação (fase 3): caminho A* em volta da trilha de raízes/destroços + desvio local
            public List<VmVec2> Path; public int PathIdx; public float PathTime = -99f; public VmVec2 PathGoal; public int SteerSide = 1;
            public bool Detouring; public Vector3 MoveDir; public float NavY; public float Body = 0.5f;
            public float LineT = -99f; public bool LineOk = true, PathReached = true;
            public System.Func<VmVec2, bool> CoreBlocked, CellBlocked;
        }

        public readonly List<SurfaceMob> SurfaceMobs = new List<SurfaceMob>();

        public const float MobVisualSpawnRadius = 96f;
        public const float MobVisualHideRadius = 116f;
        private const int MaxLazyMobVisualsPerFrame = 8;

        private void SpawnMobs()
        {
            Vector3 heroStart = _hero != null ? _hero.position : VaelMoraVisuals.W(VaelMoraLayout.PlayerSpawn, 0f);
            float immediateSqr = (MobVisualSpawnRadius + 10f) * (MobVisualSpawnRadius + 10f);

            foreach (var sp in World.GetComponentsInChildren<VaelMoraMobSpawn>(true))
            {
                if (sp.Where == VmMobSpawnKind.Abyss) continue;
                var def = VaelMoraMobCatalog.Get(sp.Kind);
                bool isSwarm = !string.IsNullOrEmpty(sp.Id) && sp.Id.StartsWith("swarm_", System.StringComparison.Ordinal);
                var m = new SurfaceMob
                {
                    Kind = sp.Kind,
                    Def = def,
                    Id = sp.Id,
                    T = sp.transform,
                    Home = sp.transform.position,
                    Hp = MobMaxHp(def),
                    Patrol = sp.Patrol,
                    IsSwarm = isSwarm
                };

                Vector3 d = Flat(sp.transform.position - heroStart);
                if (!isSwarm || d.sqrMagnitude <= immediateSqr)
                    EnsureMobVisual(m);

                SurfaceMobs.Add(m);
            }
        }

        private void EnsureMobVisual(SurfaceMob m)
        {
            if (m == null || m.VisualSpawned || m.T == null) return;
            m.VisualSpawned = true;
            var go = CreateMobVisual(m.Kind, m.T, out var rig);
            if (rig == null && go != null) go.transform.localPosition = Vector3.zero;
            if (IsPhase3SurfaceMob(m.Kind))
            {
                float gy = ProbeGround(m.T.position + Vector3.up * 3f, out bool gf);
                if (gf)
                {
                    m.T.position = new Vector3(m.T.position.x, gy, m.T.position.z);
                    m.Home = m.T.position;
                }
            }
            m.VisualGo = go;
            m.Rig = rig;
            m.Label = MakeLabel(m.T, MobHeight(m.Kind) + 0.8f);
        }

        public static float MobHeight(VaelMoraMobKind k)
        {
            switch (k)
            {
                case VaelMoraMobKind.BrotoDeVidro: return 1.1f;
                case VaelMoraMobKind.TroncoEscudo: return 3.4f;
                case VaelMoraMobKind.FlorEsporoTecelaDeRaiz: return 2.4f;
                case VaelMoraMobKind.DroneOrdemCrepuscular: return 1.2f;
                case VaelMoraMobKind.SentinelaEliteDeAnu: return 4.2f;
                case VaelMoraMobKind.SentinelaDeCristal: return 2.8f;
                case VaelMoraMobKind.SlimeDivisorMeduso: return 3f;
                case VaelMoraMobKind.SlimeMiniDivisor: return 1.5f;
                case VaelMoraMobKind.CriaturaDaFossa: return 2.6f;
                case VaelMoraMobKind.SlimeBruto: return 2.7f;
                case VaelMoraMobKind.SlimeAtirador: return 1.9f;
                case VaelMoraMobKind.SlimeRapido: return 1.5f;
                case VaelMoraMobKind.GuardiaoCristalBosque: return 3f;
                default: return 1.4f;
            }
        }

        /// <summary>Mobs procedurais (placeholders marcados no ASSET_SLOTS): 3 árvores, 3 slimes, drone e sentinelas.</summary>
        public static GameObject ProceduralMob(VaelMoraMobKind k, Transform parent)
        {
            var root = new GameObject("PROC_mob_" + k); root.transform.SetParent(parent, false);
            var glass = VaelMoraVisuals.Crystal("mob_glass", new Color(0.5f, 0.9f, 0.85f), new Color(0.4f, 1.4f, 1.2f));
            var bark = VaelMoraVisuals.Lit("mob_bark", new Color(0.30f, 0.24f, 0.17f), 0.2f);
            var acid = VaelMoraVisuals.Fresnel("mob_slime_acid", new Color(0.35f, 1f, 0.4f), 0.75f);
            switch (k)
            {
                case VaelMoraMobKind.BrotoDeVidro:
                    VaelMoraVisuals.Prim(PrimitiveType.Capsule, "Body", root.transform, new Vector3(0f, 0.5f, 0f), new Vector3(0.6f, 0.5f, 0.6f), glass, false);
                    for (int i = 0; i < 3; i++) VaelMoraVisuals.Prim(PrimitiveType.Cube, "Leaf", root.transform, new Vector3(0f, 1f, 0f), new Vector3(0.1f, 0.5f, 0.3f), glass, false, Quaternion.Euler(30f, i * 120f, 0f));
                    break;
                case VaelMoraMobKind.TroncoEscudo:
                    VaelMoraVisuals.Prim(PrimitiveType.Cylinder, "Trunk", root.transform, new Vector3(0f, 1.7f, 0f), new Vector3(1.4f, 1.7f, 1.4f), bark, false);
                    VaelMoraVisuals.Prim(PrimitiveType.Cube, "BranchShield", root.transform, new Vector3(0f, 1.6f, 1f), new Vector3(2.4f, 2.6f, 0.35f), bark, false);
                    break;
                case VaelMoraMobKind.FlorEsporoTecelaDeRaiz:
                    VaelMoraVisuals.Prim(PrimitiveType.Cylinder, "Stem", root.transform, new Vector3(0f, 0.9f, 0f), new Vector3(0.35f, 0.9f, 0.35f), bark, false);
                    VaelMoraVisuals.Prim(PrimitiveType.Sphere, "Bloom", root.transform, new Vector3(0f, 2f, 0f), new Vector3(1.4f, 0.8f, 1.4f), VaelMoraVisuals.Lit("bloom", new Color(0.9f, 0.4f, 0.8f), 0.4f, 0f, new Color(0.6f, 0.2f, 0.5f)), false);
                    break;
                case VaelMoraMobKind.DroneOrdemCrepuscular:
                    VaelMoraVisuals.Prim(PrimitiveType.Sphere, "Drone", root.transform, new Vector3(0f, 0.6f, 0f), new Vector3(1f, 0.6f, 1f), VaelMoraVisuals.Lit("drone_m", new Color(0.25f, 0.22f, 0.3f), 0.6f, 0.8f, new Color(0.6f, 0.1f, 0.2f)), false);
                    break;
                case VaelMoraMobKind.SentinelaEliteDeAnu:
                case VaelMoraMobKind.SentinelaDeCristal:
                case VaelMoraMobKind.GuardiaoCristalBosque:
                case VaelMoraMobKind.CriaturaDaFossa:
                case VaelMoraMobKind.SlimeBruto:
                    float h = MobHeight(k);
                    VaelMoraVisuals.Prim(PrimitiveType.Capsule, "Body", root.transform, new Vector3(0f, h * 0.5f, 0f), new Vector3(h * 0.35f, h * 0.5f, h * 0.35f), k == VaelMoraMobKind.SentinelaDeCristal ? glass : VaelMoraVisuals.Stone, false);
                    VaelMoraVisuals.Prim(PrimitiveType.Sphere, "Eye", root.transform, new Vector3(0f, h * 0.8f, h * 0.17f), Vector3.one * 0.35f, VaelMoraVisuals.Gold(true), false);
                    break;
                case VaelMoraMobKind.SlimeEspinhoCristal:
                    VaelMoraVisuals.Prim(PrimitiveType.Sphere, "Body", root.transform, Vector3.zero, new Vector3(1.6f, 1.1f, 1.4f), VaelMoraVisuals.Fresnel("mob_slime_spine", new Color(0.5f, 0.9f, 1f), 0.75f), false);
                    for (int i = 0; i < 6; i++) VaelMoraVisuals.Prim(PrimitiveType.Cube, "Spine", root.transform, Quaternion.Euler(0f, 0f, i * 60f) * Vector3.up * 0.7f, new Vector3(0.12f, 0.6f, 0.12f), glass, false, Quaternion.Euler(0f, 0f, i * 60f));
                    break;
                case VaelMoraMobKind.SlimeDivisorMeduso:
                    VaelMoraVisuals.Prim(PrimitiveType.Sphere, "Bell", root.transform, Vector3.zero, new Vector3(2.6f, 2f, 2.2f), VaelMoraVisuals.Fresnel("mob_slime_medu", new Color(0.8f, 0.45f, 1f), 0.7f), false);
                    for (int i = 0; i < 4; i++) VaelMoraVisuals.Prim(PrimitiveType.Capsule, "Tendril", root.transform, new Vector3(-0.75f + i * 0.5f, -1.4f, 0f), new Vector3(0.18f, 0.6f, 0.18f), VaelMoraVisuals.Fresnel("mob_slime_medu", new Color(0.8f, 0.45f, 1f), 0.7f), false);
                    break;
                default: // Ácido comum / mini
                    VaelMoraVisuals.Prim(PrimitiveType.Sphere, "Body", root.transform, Vector3.zero, k == VaelMoraMobKind.SlimeMiniDivisor ? new Vector3(1f, 0.8f, 0.9f) : new Vector3(1.5f, 1.1f, 1.3f), k == VaelMoraMobKind.SlimeMiniDivisor ? VaelMoraVisuals.Fresnel("mob_slime_medu", new Color(0.8f, 0.45f, 1f), 0.7f) : acid, false);
                    VaelMoraVisuals.Prim(PrimitiveType.Sphere, "Core", root.transform, Vector3.zero, Vector3.one * 0.4f, VaelMoraVisuals.Gold(true), false);
                    break;
            }
            return root;
        }

        private TextMesh MakeLabel(Transform parent, float height)
        {
            var go = new GameObject("HpLabel"); go.transform.SetParent(parent, false); go.transform.localPosition = Vector3.up * height;
            var tm = go.AddComponent<TextMesh>();
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
            tm.characterSize = 0.12f; tm.fontSize = 48; tm.anchor = TextAnchor.LowerCenter; tm.color = new Color(1f, 0.9f, 0.8f);
            tm.text = "";
            return tm;
        }

        private void TickSurfaceCombat(float dt, Vector3 feet)
        {
            _atkCd -= dt; _rootSnareT -= dt;
            TryBeginHeroAttack(dt);
            if (_atkImpactT >= 0f)
            {
                _atkImpactT -= dt;
                if (_atkImpactT < 0f) ResolveHeroStrikeSurface(feet, _atkHeavy);
            }
            var cam = _cam.transform;
            SurfaceMob valTarget = null; float valBest = 12f;
            float spawnSqr = MobVisualSpawnRadius * MobVisualSpawnRadius;
            float hideSqr = MobVisualHideRadius * MobVisualHideRadius;
            int lazySpawnedThisFrame = 0;
            foreach (var m in SurfaceMobs)
            {
                if (!m.Alive || !m.T.gameObject.activeInHierarchy) continue;
                var mp = m.T.position;
                float dx = mp.x - feet.x, dz = mp.z - feet.z;
                float dSqr = dx * dx + dz * dz;

                if (!m.VisualSpawned)
                {
                    if (dSqr <= spawnSqr && lazySpawnedThisFrame < MaxLazyMobVisualsPerFrame)
                    {
                        EnsureMobVisual(m);
                        lazySpawnedThisFrame++;
                        mp = m.T.position;
                    }
                    else
                    {
                        continue;
                    }
                }
                else if (dSqr > hideSqr && !m.Aggro)
                {
                    if (m.VisualGo != null && m.VisualGo.activeSelf) m.VisualGo.SetActive(false);
                    if (m.Rig != null && m.Rig.enabled) m.Rig.enabled = false;
                    if (m.Label != null && m.Label.gameObject.activeSelf) m.Label.gameObject.SetActive(false);
                    continue;
                }
                else if (dSqr <= spawnSqr)
                {
                    if (m.VisualGo != null && !m.VisualGo.activeSelf) m.VisualGo.SetActive(true);
                    if (m.Label != null && !m.Label.gameObject.activeSelf) m.Label.gameObject.SetActive(true);
                }

                float d = Mathf.Sqrt(dSqr);
                if (m.Rig != null) m.Rig.enabled = d < MobRigCullDistance;
                if (d > MobRigCullDistance && !m.Aggro) continue;
                if (!m.Aggro && d < (m.Kind == VaelMoraMobKind.DroneOrdemCrepuscular ? 18f : 13f) && Mathf.Abs(mp.y - feet.y) < 8f) m.Aggro = true;
                if (m.Aggro && Vector3.Distance(Flat(mp), Flat(m.Home)) > 40f) { m.Aggro = false; m.Hp = MobMaxHp(m.Def); m.Telegraph = false; m.DashT = 0f; }
                float hurtR = 2.8f;
                if (!m.Aggro && IsPhase3SurfaceMob(m.Kind)) TickMobIdle(m, mp, dt);
                if (m.Aggro)
                {
                    if (d < valBest) { valBest = d; valTarget = m; }
                    var to = Flat(feet - mp);
                    { var face = m.Detouring && m.MoveDir.sqrMagnitude > 0.01f ? m.MoveDir : to; if (face.sqrMagnitude > 0.01f && m.DashT <= 0f) m.T.rotation = Quaternion.Slerp(m.T.rotation, Quaternion.LookRotation(face.normalized), 1f - Mathf.Exp(-6f * dt)); }
                    if (IsPhase3SurfaceMob(m.Kind)) TickPhase3Mob(m, d, to, mp, feet, dt);
                    else
                    {
                    if (m.Kind == VaelMoraMobKind.BrotoDeVidro)
                    {
                        if (TreeMobRules.TickBrotoFuse(ref m.Fuse, dt, d < 3f, m.HitThisFrame))
                        {
                            if (d < TreeMobRules.BrotoExplosionRadius + 0.5f) DamageHero(MobHitOnHero(m.Def, 2.5f), mp);
                            KillMob(m);
                            continue;
                        }
                        m.T.localScale = Vector3.one * (1f + Mathf.Clamp01(m.Fuse / TreeMobRules.BrotoFuseSeconds) * 0.4f);
                    }
                    if (m.Kind == VaelMoraMobKind.FlorEsporoTecelaDeRaiz)
                    {
                        foreach (var o in SurfaceMobs)
                            if (o.Alive && o != m && IsTreeMob(o.Kind) && Vector3.Distance(o.T.position, mp) < TreeMobRules.SporeHealRadius)
                                o.Hp = Mathf.Min(MobMaxHp(o.Def), o.Hp + Mathf.CeilToInt(TreeMobRules.SporeHealPerSecond(MobMaxHp(o.Def)) * dt));
                        m.SnareCd -= dt;
                        if (m.SnareCd <= 0f && d < 10f) { m.SnareCd = TreeMobRules.RootSnareInterval; _rootSnareT = TreeMobRules.RootSnareSeconds; _hud.Toast(Ui("vaelmora.ui.snared"), 1.5f); }
                    }
                    else if (m.Def.MoveSpeed > 0f && d > 2.1f && !m.Telegraph)
                    {
                        var step = to.normalized * m.Def.MoveSpeed * dt;
                        var np = mp + step;
                        float gy = ProbeGround(np, out bool f);
                        if (f && gy - mp.y < 1f) { np.y = m.Kind == VaelMoraMobKind.DroneOrdemCrepuscular ? gy + 2.5f : gy; m.T.position = np; }
                    }
                    // ataque corpo a corpo telegrafado
                    m.AtkCd -= dt;
                    if (m.Kind != VaelMoraMobKind.BrotoDeVidro && m.Kind != VaelMoraMobKind.FlorEsporoTecelaDeRaiz)
                    {
                        if (!m.Telegraph && m.AtkCd <= 0f && d < 2.6f) { m.Telegraph = true; m.Timer = EnemyTelegraph; }
                        if (m.Telegraph)
                        {
                            m.Timer -= dt;
                            m.T.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin((EnemyTelegraph - m.Timer) * 30f));
                            if (m.Timer <= 0f)
                            {
                                m.Telegraph = false; m.AtkCd = 1.6f; m.T.localScale = Vector3.one;
                                if (d < hurtR) DamageHero(MobHitOnHero(m.Def), mp);
                            }
                        }
                    }
                    }
                }
                m.HitThisFrame = false;
                if (m.Label != null)
                {
                    m.Label.text = m.Aggro ? $"{LocalizationCatalog.T(m.Def.NamePt, m.Def.NameEn, Lang)}  {m.Hp}/{MobMaxHp(m.Def)}" : "";
                    m.Label.transform.rotation = cam.rotation;
                }
            }
            TickMobShots(dt, feet);
            TickMobDeaths(dt);
            // party lite: Valerius pressiona o alvo mais próximo; Aurelia cura
            if (valTarget != null && !_pendingChain)
            {
                _valeriusOverride = valTarget.T.position - (valTarget.T.position - _valerius.position).normalized * 1.8f;
                _valAtkCd -= dt;
                if (_valAtkCd <= 0f && Vector3.Distance(Flat(_valerius.position), Flat(valTarget.T.position)) < 3f)
                {
                    _valAtkCd = 1.3f; _valAnim?.TriggerWeaponComboAttack(valTarget.T.position);
                    DamageMob(valTarget, Mathf.RoundToInt(70 * Random.Range(0.9f, 1.1f)), true, _valerius.position);
                }
            }
            else if (!_pendingChain && _valeriusOverride.HasValue && Mode == VmMode.Surface && !InGuardianFight()) _valeriusOverride = null;
            if (IsAureliaInParty && _heroHp < HeroMaxHp * 0.6f && (valTarget != null || InGuardianFight())) _heroHp = Mathf.Min(HeroMaxHp, _heroHp + HeroMaxHp * 0.03f * dt);
        }

        private float _valAtkCd;
        private bool InGuardianFight() => Tree.Phase == GuardianPhase.Combate || SerpentFight.Phase == GuardianPhase.Combate;

        private static bool IsTreeMob(VaelMoraMobKind k) => k == VaelMoraMobKind.BrotoDeVidro || k == VaelMoraMobKind.TroncoEscudo || k == VaelMoraMobKind.FlorEsporoTecelaDeRaiz;

        private void ResolveHeroStrikeSurface(Vector3 feet, bool heavy)
        {
            var fwd = _hero.forward; fwd.y = 0f; fwd.Normalize();
            float reach = CurrentReach(heavy ? 3.3f : 2.9f);
            bool hitAny = false;
            foreach (var m in SurfaceMobs)
            {
                if (!m.Alive || !m.T.gameObject.activeInHierarchy) continue;
                var to = Flat(m.T.position - feet);
                if (to.magnitude > reach + (m.Kind == VaelMoraMobKind.SentinelaEliteDeAnu ? 1f : 0f)) continue;
                if (to.sqrMagnitude > 0.01f && Vector3.Angle(fwd, to) > _curHalfAngle) continue;
                int dmg = HeroHitOnMob(m.Def);
                if (m.Kind == VaelMoraMobKind.TroncoEscudo)
                {
                    float ang = Vector3.Angle(m.T.forward, -to.normalized);
                    dmg = TreeMobRules.ApplyShieldTrunkDamage(dmg, ang, heavy, ref m.HeavyHits, ref m.ShieldBroken);
                    if (m.ShieldBroken) { var sh = m.T.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name == "BranchShield"); if (sh != null) sh.gameObject.SetActive(false); }
                }
                m.Aggro = true; m.HitThisFrame = true;
                DamageMob(m, dmg, heavy, feet);
                hitAny = true;
            }
            // Gigante Árvore (o corpo é o alvo) — qualquer golpe quebra a trégua
            if (World.GiantTree != null && !Tree.IsResolved && Vector3.Distance(Flat(feet), Flat(World.GiantTree.position)) < 9f)
            {
                bool wasPeace = Tree.Phase != GuardianPhase.Combate;
                Tree.ApplyDamageToBody(TreeTrunkDamage(HeroHitOn(VaelMoraCombatRules.TreeLevel, VaelMoraCombatRules.TreeDef)));
                if (wasPeace) { _hud.Banner(Ui("vaelmora.ui.tree_angry"), 2.5f); PlayBossVideo(BossVideoHook.TreeIntro, LocalizationCatalog.T("ÁRVORE ANCESTRAL", "ANCESTRAL TREE", Lang), () => { if (TreeFight == null) BeginTreeFight(feet); }, null); } // ataque direto: mesma intro
                hitAny = true;
                if (Tree.IsResolved) OnTreeResolved();
            }
            if (StrikeTreeBoss(feet, reach)) hitAny = true;
            // Serpente Cósmica: HP compartilhado nas 3 cabeças (escamas ×0,4; cabeça do meio abaixada ×1/×2)
            if (World.SerpentRoot != null && !SerpentFight.IsResolved)
            {
                var rig = World.SerpentRoot.GetComponent<VaelMoraSerpentRig>();
                bool near = false;
                for (int i = 0; i < 3 && rig != null; i++) if (Vector3.Distance(rig.Heads[i].position, feet + Vector3.up) <= reach + 4.5f) near = true;
                if (near && SerpentFight.Phase == GuardianPhase.Adormecido) { SerpentFight.BeginFight(false); _hud.Banner(Ui("vaelmora.ui.serpent_fight"), 2.5f); }
                if (SerpentFight.Phase == GuardianPhase.Combate && SerpentCombat == null) BeginSerpentCombat(feet);
                if (StrikeSerpentCombat(feet, reach, HeroHitOn(VaelMoraCombatRules.SerpentLevel, VaelMoraCombatRules.SerpentHeadDef))) hitAny = true;
            }
            ResolveArenaStrike(feet, heavy, reach, ref hitAny);
            if (hitAny) _audio?.Play(_audio.Impact, heavy ? 0.9f : 0.6f, heavy ? 0.8f : 1f);
        }

        private SurfaceMob _lockedTarget;

        private Vector3 ResolveAttackAimPoint(float defaultDist)
        {
            if (_lockedTarget != null && _lockedTarget.Alive && _lockedTarget.T != null && _lockedTarget.T.gameObject.activeInHierarchy)
                return _lockedTarget.T.position + Vector3.up * (MobHeight(_lockedTarget.Kind) * 0.55f);
            if (_hero != null)
                return _hero.position + _hero.forward * defaultDist + Vector3.up * 1.0f;
            return Vector3.zero;
        }

        private void FaceNearestCombatTargetForAttack()
        {
            if (_hero == null || Mode != VmMode.Surface) return;
            SurfaceMob aim = (_lockedTarget != null && _lockedTarget.Alive && _lockedTarget.T != null && _lockedTarget.T.gameObject.activeInHierarchy)
                ? _lockedTarget
                : null;
            if (aim != null && Vector3.Distance(Flat(_hero.position), Flat(aim.T.position)) > 11f)
                aim = null;

            if (aim == null)
            {
                float bestD = 7.5f;
                foreach (var m in SurfaceMobs)
                {
                    if (!m.Alive || m.T == null || !m.T.gameObject.activeInHierarchy) continue;
                    float d = Vector3.Distance(Flat(_hero.position), Flat(m.T.position));
                    if (d < bestD) { bestD = d; aim = m; }
                }
            }

            if (aim != null)
            {
                _lockedTarget = aim;
                var dir = Flat(aim.T.position - _hero.position);
                if (dir.sqrMagnitude > 0.01f)
                    _hero.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
        }

        private SurfaceMob FindMobUnderCursor(Ray ray)
        {
            SurfaceMob best = null;
            float bestDistToRay = float.MaxValue;
            foreach (var m in SurfaceMobs)
            {
                if (!m.Alive || m.T == null || !m.T.gameObject.activeInHierarchy) continue;
                float h = MobHeight(m.Kind);
                Vector3 center = m.T.position + Vector3.up * (h * 0.5f);
                float t = Vector3.Dot(center - ray.origin, ray.direction);
                if (t < 0f || t > 80f) continue;
                Vector3 closest = ray.origin + ray.direction * t;
                float r = Mathf.Max(1.15f, h * 0.55f);
                float d = Vector3.Distance(closest, center);
                if (d <= r && d < bestDistToRay)
                {
                    bestDistToRay = d;
                    best = m;
                }
            }
            return best;
        }

        private void UpdateTargetHeaderHud(Vector3 feet)
        {
            if (_vmTargetHeader == null) return;

            if (_lockedTarget != null && (!_lockedTarget.Alive || _lockedTarget.T == null || !_lockedTarget.T.gameObject.activeInHierarchy || Vector3.Distance(Flat(feet), Flat(_lockedTarget.T.position)) > 45f))
                _lockedTarget = null;

            SurfaceMob shown = _lockedTarget;
            if (shown == null)
            {
                float bestD = 22f;
                foreach (var m in SurfaceMobs)
                {
                    if (!m.Alive || !m.Aggro || m.T == null || !m.T.gameObject.activeInHierarchy) continue;
                    float d = Vector3.Distance(Flat(feet), Flat(m.T.position));
                    if (d < bestD) { bestD = d; shown = m; }
                }
            }

            if (shown == null)
            {
                _vmTargetHeader.Hide();
                return;
            }

            string name = LocalizationCatalog.T(shown.Def.NamePt, shown.Def.NameEn, Lang);
            int effLv = EffectiveMobLevel(shown.Def);
            int maxHp = MobMaxHp(shown.Def);
            float dist = Vector3.Distance(Flat(feet), Flat(shown.T.position));
            string heroLabel = _heroUnit != null && !string.IsNullOrEmpty(_heroUnit.UnitName) ? _heroUnit.UnitName : HeroName;
            float heroHpPct = HeroMaxHp > 0f ? Mathf.Clamp01(_heroHp / HeroMaxHp) : 1f;
            _vmTargetHeader.RefreshForWorldTarget(
                shown.Id ?? shown.Kind.ToString(),
                name,
                effLv,
                Mathf.Max(0, shown.Hp),
                Mathf.Max(1, maxHp),
                dist,
                shown.Def.IsElite,
                heroLabel,
                HeroLevel,
                heroHpPct);
        }

        private void DamageMob(SurfaceMob m, int dmg, bool heavy, Vector3 from)
        {
            m.Hp -= dmg;
            _lockedTarget = m;

            if (m.T != null)
            {
                Vector3 popPos = m.T.position + Vector3.up * Mathf.Clamp(MobHeight(m.Kind) + 0.25f, 1.4f, 3.5f);
                var kind = heavy ? DamagePopupKind.Cosmic : DamagePopupKind.Physical;
                FloatingDamageNumberSystem.Spawn(popPos, Mathf.Max(1, dmg), kind, _lastHitWasCrit);
                if (heavy || _lastHitWasCrit)
                {
                    SkillWorldVfx.Impact(
                        m.T.position + Vector3.up * 0.9f,
                        m.T.position.y,
                        _lastHitWasCrit ? new Color(1.0f, 0.85f, 0.25f) : new Color(0.45f, 0.90f, 1.0f),
                        Color.white,
                        _lastHitWasCrit ? 1.15f : 0.85f,
                        1.2f);
                }
            }
            _vmTargetHeader?.TriggerHitFeedback(dmg, _lastHitWasCrit);

            if (m.Hp <= 0) KillMob(m);
            else m.Rig?.PlayHit();
        }

        private void KillMob(SurfaceMob m)
        {
            m.Alive = false; m.Telegraph = false; m.DashT = 0f;
            if (_lockedTarget == m) _lockedTarget = null;
            if (m.Label != null) m.Label.text = "";
            if (m.Rig != null && m.T.gameObject.activeInHierarchy) { m.Rig.enabled = true; m.Rig.PlayDeath(); m.DeathT = VaelMoraMobRig.DeathSeconds; }
            else m.T.gameObject.SetActive(false);

            GrantVaelMoraMobKillRewards(m);
        }

        private void GrantVaelMoraMobKillRewards(SurfaceMob m)
        {
            if (Session == null || m == null || m.Def == null) return;
            var squad = Session.PlayerSquad;
            if (squad == null || squad.Count == 0) return;

            int mobLv = EffectiveMobLevel(m.Def);
            var rank = m.Def.IsElite ? PlanetDiscover.Core.Monsters.MonsterCombatRank.General : PlanetDiscover.Core.Monsters.MonsterCombatRank.Soldier;
            int xp = PlanetDiscover.Core.Combat.CombatEarlyGameBalanceSystem.ComputeRankedEnemyKillXp(mobLv, rank);
            var prof = PlanetDiscover.Core.Combat.CombatEarlyGameBalanceSystem.GetRankCombatProfile(rank);
            int gold = Mathf.RoundToInt(28 * mobLv * prof.GoldMultiplier);

            int heroLevelBefore = _heroUnit != null ? _heroUnit.Level : HeroLevel;
            int levelsGainedTotal = 0;
            for (int i = 0; i < squad.Count; i++)
            {
                if (squad[i] == null) continue;
                var res = PlanetDiscover.Core.Combat.ExperienceSystem.AwardExperience(squad[i], xp, 15);
                if (i == 0) levelsGainedTotal = res.levelsGained;
            }

            if (Session.Inventory != null)
                Session.Inventory.Gold += gold;

            var drops = new List<PlanetDiscover.Core.Monsters.RolledDropResult>();
            if (Session.Inventory != null && Random.value < (m.Def.IsElite ? 0.65f : 0.24f))
            {
                string dropId = Random.value < 0.65f ? "pot_heal_t2" : "pot_mana";
                Session.Inventory.AddItem(dropId, 1);
                drops.Add(new PlanetDiscover.Core.Monsters.RolledDropResult { ItemId = dropId, Quantity = 1 });
            }

            if (Session.Bestiary != null)
                Session.Bestiary.RecordKill("vaelmora_" + m.Kind.ToString().ToLowerInvariant(), 1);

            PlanetDiscover.Presentation.UI.LootFeedOverlay.PresentKill(drops, xp, gold);

            if (levelsGainedTotal > 0 && _heroUnit != null)
            {
                _heroUnit.CurrentHp = _heroUnit.MaxHp;
                _heroUnit.CurrentMp = _heroUnit.MaxMp;
                _heroHp = _heroUnit.MaxHp;
                _lastSyncedSessionHp = _heroUnit.CurrentHp;
                _lastSyncedSessionMaxHp = _heroUnit.MaxHp;
                _hud?.Banner(LocalizationCatalog.T($"★ SUBIU PARA O NÍVEL {_heroUnit.Level}!", $"★ LEVEL UP! LV. {_heroUnit.Level}!", Lang), 2.8f);
                // Re-resolve barra de skills caso novas skills tenham sido desbloqueadas ao subir de nível
                _skillSlots = GetLiveSkillSlots();
                if (heroLevelBefore != _heroUnit.Level)
                    _mobUnits.Clear();
            }
        }

        private void AlertSentinels()
        {
            foreach (var m in SurfaceMobs) if (m.Kind == VaelMoraMobKind.SentinelaDeCristal) m.Aggro = true;
            _hud.Toast(Ui("vaelmora.ui.sentinels"), 2.5f);
        }

        private void KillTempleSentinels()
        {
            foreach (var m in SurfaceMobs) if (m.Kind == VaelMoraMobKind.SentinelaDeCristal && m.Alive) KillMob(m);
        }

        // ================================================================ Gigante Árvore

        private void InteractTree()
        {
            if (Tree.IsResolved) return;
            if (Tree.Phase == GuardianPhase.Adormecido)
            {
                bool neg = Tree.Approach(Progress.HasCristalDaGeneseViva);
                if (neg)
                    OpenTreeChoice(); // [Negociar] / [Atacar] ("O rei de ANU nunca se curva")
                else
                {
                    var first = VaelMoraDialogueCatalog.Cena3GiganteArvore.Lines[0];
                    PlayLines(new List<VaelMoraLine> { new VaelMoraLine { Key = "vaelmora.cena3.01_hostile", Speaker = first.Speaker, DirectionPt = first.DirectionPt, DirectionEn = first.DirectionEn, TextPt = "Mais botas de ferro… mais fogo…", TextEn = "More iron boots… more fire…", Seconds = 3f } },
                        () => { _hud.Banner(Ui("vaelmora.ui.tree_no_crystal"), 3f); });
                }
                return;
            }
            if (Tree.Phase == GuardianPhase.MissaoDePaz)
            {
                if (Tree.ReturnToTree()) PlayScene(VaelMoraDialogueCatalog.Cena3GiganteArvore, true, OnTreeResolved);
                else _hud.Toast(string.Format(Ui("vaelmora.ui.tree_pockets_left"), GiantTreeEncounter.PocketCount - Tree.PocketsPurified), 2.5f);
            }
        }

        private void HandleHoldPurify(VaelMoraInteractable it, float dt)
        {
            if (Tree.Phase != GuardianPhase.MissaoDePaz || Tree.IsPocketPurified(it.Index)) return;
            if (!GameInputBindings.IsHeld(GameInputAction.Interact)) return;
            bool done = Tree.ChannelPurify(it.Index, dt);
            _hud.SetProgress(Tree.PocketProgress(it.Index), Ui("vaelmora.ui.purifying"));
            if (done)
            {
                World.AcidPocketRenderers[it.Index].sharedMaterial = VaelMoraVisuals.Lit("pocket_clean", new Color(0.3f, 0.7f, 0.9f), 0.9f, 0f, new Color(0.2f, 0.6f, 1f));
                _hud.SetProgress(-1f, null);
                _hud.Toast(Tree.AllPocketsPurified ? Ui("vaelmora.ui.tree_return") : string.Format(Ui("vaelmora.ui.tree_pockets_left"), GiantTreeEncounter.PocketCount - Tree.PocketsPurified), 3f);
                _audio.Play(_audio.Chime, 0.6f);
            }
        }

        private void OnTreeResolved()
        {
            if (!Tree.CommitTo(Progress)) return;
            if (Tree.Outcome == GuardianOutcome.VencidoEmCombate && World.GiantTree != null)
                World.GiantTree.rotation = Quaternion.Euler(0f, World.GiantTree.eulerAngles.y, 12f); // colosso tomba de lado
            _hud.Banner(Ui("vaelmora.ui.key1"), 3f);
            EndTreeFight();
            RefreshWorldFromProgress();
        }

        private void TickGuardiansSurface(float dt, Vector3 feet)
        {
            TickTreeBoss(dt, feet); // Árvore Ancestral: AncestralTreeFight (GUARDIANS_DESIGN §1)
            TickCosmicSerpent(dt, feet); // combate novo (GUARDIANS_DESIGN §2); TickSerpentFight antigo fica sem uso
        }

        // ================================================================ Serpente: Tribunal + luta
        private readonly List<GameObject> _serpentFx = new List<GameObject>();
        private float _ringWaveT = -1f, _fakeStrikeGuard;
        private readonly float[] _headDownT = new float[3];

        private void InteractSerpentAltar()
        {
            if (SerpentFight.IsResolved || SerpentFight.Phase == GuardianPhase.Combate) return;
            var rig = World.SerpentRoot.GetComponent<VaelMoraSerpentRig>();
            for (int i = 0; i < 3; i++) rig.SetPose(i, VaelMoraSerpentRig.HeadPose.Lean, _hero.position + Vector3.up * 9f + Quaternion.Euler(0f, (i - 1) * 50f, 0f) * (Flat(rig.RestPosition(i) - _hero.position).normalized * 12f));
            PlayScene(VaelMoraDialogueCatalog.Cena4Serpente, false, StartTribunal);
        }

        private int RuinsInscriptionsRead() => SerpentTribunal.RuinsInscriptionIds.Count(id => Progress.InscriptionsRead.Contains(id));

        private void StartTribunal()
        {
            Tribunal.Begin(Progress.HasMemoriaIntactaAnu, RuinsInscriptionsRead());
            Mode = VmMode.Tribunal;
            Banter.Suspended = true;
        }

        private static readonly GameInputAction[] OptionKeys = { GameInputAction.Skill1, GameInputAction.Skill2, GameInputAction.Skill3, GameInputAction.Skill4 };

        private void TickTribunal(float dt)
        {
            Tribunal.Tick(dt);
            var rig = World.SerpentRoot.GetComponent<VaelMoraSerpentRig>();
            switch (Tribunal.Phase)
            {
                case TribunalPhase.Pergunta:
                {
                    var r = Tribunal.CurrentRound;
                    var opts = Tribunal.VisibleOptions();
                    var labels = opts.Select(o => LocalizationCatalog.T(o.TextPt, o.TextEn, Lang)).ToList();
                    _hud.ShowDialogue(HeadName(r.Head), string.Format(Ui("vaelmora.ui.tribunal_round"), r.Index + 1, Tribunal.Rounds.Count), LocalizationCatalog.T(r.QuestionPt, r.QuestionEn, Lang), labels, Tribunal.TimeRemaining / SerpentTribunal.QuestionSeconds);
                    for (int i = 0; i < 3; i++) rig.SetPose(i, i == (int)r.Head ? VaelMoraSerpentRig.HeadPose.Lean : VaelMoraSerpentRig.HeadPose.Idle, _hero.position + Vector3.up * 7f + (Flat(rig.RestPosition(i) - _hero.position).normalized * 9f));
                    for (int i = 0; i < opts.Count && i < OptionKeys.Length; i++)
                        if (GameInputBindings.WasPressed(OptionKeys[i])) { Tribunal.Answer(opts[i].Id); _fakeStrikeGuard = 0.15f; break; }
                    break;
                }
                case TribunalPhase.FalsoBote:
                {
                    _fakeStrikeGuard -= dt;
                    // bote da Cabeça do Presente para a centímetros do [Portador]
                    float k = 1f - Tribunal.FakeStrikeRemaining / SerpentTribunal.FakeStrikeSeconds;
                    var stop = _hero.position + _hero.forward * 1.6f + Vector3.up * 1.8f;
                    rig.SetPose((int)SerpentHead.Presente, k < 0.25f ? VaelMoraSerpentRig.HeadPose.SlamWindup : VaelMoraSerpentRig.HeadPose.Slam, stop);
                    _hud.ShowDialogue(HeadName(SerpentHead.Presente), "", Ui("vaelmora.ui.fake_strike"), null, Tribunal.FakeStrikeRemaining / SerpentTribunal.FakeStrikeSeconds);
                    if (_fakeStrikeGuard <= 0f && AnyHostileInput()) Tribunal.ReportHostileInput();
                    break;
                }
                case TribunalPhase.Aprovado:
                    _hud.HideDialogue();
                    Mode = VmMode.Surface;
                    PlayScene(VaelMoraDialogueCatalog.Cena4Serpente, true, () =>
                    {
                        SerpentFight.ResolveByTribunal();
                        OnSerpentResolved();
                    });
                    break;
                case TribunalPhase.Reprovado:
                    _hud.HideDialogue();
                    Mode = VmMode.Surface; Banter.Suspended = false;
                    _hud.Banner(Ui("vaelmora.ui.tribunal_fail") + "\n" + FailReasonText(Tribunal.FailReason), 3.5f);
                    SerpentFight.BeginFight(true);
                    for (int i = 0; i < 3; i++) rig.SetPose(i, VaelMoraSerpentRig.HeadPose.Idle, rig.RestPosition(i));
                    if (BossVideoHook.Exists(BossVideoHook.SerpentIntro))
                        PlayBossVideo(BossVideoHook.SerpentIntro, LocalizationCatalog.T("SERPENTE CÓSMICA", "COSMIC SERPENT", Lang), () => { if (SerpentCombat == null) BeginSerpentCombat(DebugHeroFeet); }, null);
                    break;
            }
        }

        private static bool AnyHostileInput() =>
            GameInputBindings.WasPressed(GameInputAction.Attack) || GameInputBindings.WasPressed(GameInputAction.SprintDodge) ||
            GameInputBindings.WasPressed(GameInputAction.Skill1) || GameInputBindings.WasPressed(GameInputAction.Skill2) ||
            GameInputBindings.WasPressed(GameInputAction.Skill3) || GameInputBindings.WasPressed(GameInputAction.Skill4) ||
            GameInputBindings.WasPressed(GameInputAction.SurfaceDodge) || GameInputBindings.WasPressed(GameInputAction.WeaponCombo);

        private string HeadName(SerpentHead h) => h == SerpentHead.Passado ? LocalizationCatalog.T("Cabeça do Passado", "Head of the Past", Lang)
            : h == SerpentHead.Presente ? LocalizationCatalog.T("Cabeça do Presente", "Head of the Present", Lang) : LocalizationCatalog.T("Cabeça do Futuro", "Head of the Future", Lang);

        private string FailReasonText(TribunalFailReason r) => Ui("vaelmora.ui.fail." + r.ToString().ToLowerInvariant());

        private void OnSerpentResolved()
        {
            if (!SerpentFight.CommitTo(Progress)) return;
            Progress.Grant(VaelMoraIds.PeleDeNevoaBuffId);
            _hud.Banner(Ui("vaelmora.ui.key2_immunity"), 4f);
            _hud.RadialFlash(new Color(0.6f, 0.5f, 1f), 0.5f);
            foreach (var fx in _serpentFx) if (fx != null) fx.SetActive(false);
            var rig = World.SerpentRoot.GetComponent<VaelMoraSerpentRig>();
            for (int i = 0; i < 3; i++)
                rig.SetPose(i, SerpentFight.Outcome == GuardianOutcome.VencidoEmCombate ? VaelMoraSerpentRig.HeadPose.Down : VaelMoraSerpentRig.HeadPose.Idle,
                    SerpentFight.Outcome == GuardianOutcome.VencidoEmCombate ? HeadGround(i, VaelMoraVisuals.W(VaelMoraLayout.SerpentAltar)) : rig.RestPosition(i));
            RefreshWorldFromProgress();
        }

        private Vector3 HeadGround(int i, Vector3 near)
        {
            var al = VaelMoraVisuals.W(VaelMoraLayout.SerpentAltar);
            var dir = Flat(near - al); if (dir.sqrMagnitude < 1f) dir = Vector3.back;
            var p = al + Quaternion.Euler(0f, (i - 1) * 35f, 0f) * dir.normalized * 13f;
            float gy = ProbeGround(p + Vector3.up * 20f, out bool f);
            return new Vector3(p.x, (f ? gy : 0f) + 3.4f, p.z); // cabeça em escala 2,2: queixo rente ao chão
        }

        private GameObject SerpentTelegraph(int i, Vector3 pos, float radius, Color c)
        {
            while (_serpentFx.Count <= i) _serpentFx.Add(null);
            if (_serpentFx[i] == null) _serpentFx[i] = VaelMoraVisuals.Prim(PrimitiveType.Cylinder, "FX_Serpent_Telegraph_" + i, World.SurfaceRoot, Vector3.zero, Vector3.one, null, false);
            var g = _serpentFx[i];
            g.SetActive(true);
            g.GetComponent<Renderer>().sharedMaterial = VaelMoraVisuals.Fresnel("serp_tel_" + i, c, 0.6f);
            g.transform.position = pos + Vector3.up * 0.08f; g.transform.localScale = new Vector3(radius * 2f, 0.03f, radius * 2f);
            return g;
        }

        private void TickSerpentFight(float dt, Vector3 feet)
        {
            if (SerpentFight.Phase != GuardianPhase.Combate) return;
            var rig = World.SerpentRoot.GetComponent<VaelMoraSerpentRig>();
            var al = VaelMoraLayout.SerpentAltar;
            SerpentFight.Tick(dt, feet.x, feet.z, _heroVel.x, _heroVel.z, al.X, al.Z);
            foreach (var e in SerpentFight.Events)
            {
                int i = (int)e.Head;
                var target = new Vector3(e.X, feet.y, e.Z);
                if (e.IsTelegraphStart)
                {
                    switch (e.Kind)
                    {
                        case SerpentAttackKind.CuspeAcidoEmCone: rig.SetPose(i, VaelMoraSerpentRig.HeadPose.Spit, target + Vector3.up * 14f + Flat(VaelMoraVisuals.W(al) - target).normalized * 10f); SerpentTelegraph(i, target, 9f, new Color(0.4f, 1f, 0.3f)); break;
                        case SerpentAttackKind.LamentoDeChoque: rig.SetPose(i, VaelMoraSerpentRig.HeadPose.Lean, rig.RestPosition(i) + Vector3.up * 8f); SerpentTelegraph(i, VaelMoraVisuals.W(al), 2f, new Color(1f, 0.85f, 0.4f)); break;
                        case SerpentAttackKind.BotePreditivo: rig.SetPose(i, VaelMoraSerpentRig.HeadPose.SlamWindup, target); SerpentTelegraph(i, target, 4.5f, new Color(1f, 0.3f, 0.3f)); break;
                    }
                    continue;
                }
                if (i < _serpentFx.Count && _serpentFx[i] != null && e.Kind != SerpentAttackKind.LamentoDeChoque) _serpentFx[i].SetActive(false);
                switch (e.Kind)
                {
                    case SerpentAttackKind.CuspeAcidoEmCone:
                        if (Vector3.Distance(Flat(feet), Flat(target)) < e.Radius && !CoverBetween(rig.Heads[i].position, feet)) DamageHero(Hazard(380f), target);
                        _audio.Play(_audio.AcidHiss, 0.8f);
                        break;
                    case SerpentAttackKind.LamentoDeChoque:
                        _ringWaveT = 0f; _ringHead = i; _ringHit = false;
                        break;
                    case SerpentAttackKind.BotePreditivo:
                        rig.SetPose(i, VaelMoraSerpentRig.HeadPose.Slam, new Vector3(e.X, ProbeGround(new Vector3(e.X, feet.y + 20f, e.Z), out _) + 3.4f, e.Z));
                        if (Vector3.Distance(Flat(feet), Flat(target)) < e.Radius) DamageHero(Hazard(520f), target);
                        if (e.CreatesCover) SpawnCover(new Vector3(e.X, 0f, e.Z));
                        _audio.Play(_audio.DeepImpact, 1f);
                        break;
                }
                _headDownT[i] = 2.8f; // janela de punição: cabeça baixa e atingível
                if (e.Kind != SerpentAttackKind.BotePreditivo) rig.SetPose(i, VaelMoraSerpentRig.HeadPose.Down, HeadGround(i, feet));
            }
            SerpentFight.ClearEvents();
            for (int i = 0; i < 3; i++)
            {
                if (SerpentFight.Heads[i].Down) { rig.SetPose(i, VaelMoraSerpentRig.HeadPose.Down, HeadGround(i, VaelMoraVisuals.W(al))); continue; }
                if (_headDownT[i] > 0f) { _headDownT[i] -= dt; if (_headDownT[i] <= 0f && SerpentFight.Heads[i].Telegraphing == SerpentAttackKind.Nenhum) rig.SetPose(i, VaelMoraSerpentRig.HeadPose.Idle, rig.RestPosition(i)); }
            }
            // Lamento de Choque: anel lento que se expande a partir do altar — esquivar (i-frames) ou estar atrás de cobertura alta
            if (_ringWaveT >= 0f)
            {
                _ringWaveT += dt;
                float front = _ringWaveT / 1.6f * 26f;
                var fx = SerpentTelegraph(_ringHead, VaelMoraVisuals.W(al), Mathf.Max(0.5f, front), new Color(1f, 0.85f, 0.4f));
                float hd = Vector3.Distance(Flat(feet), Flat(VaelMoraVisuals.W(al)));
                if (!_ringHit && Mathf.Abs(hd - front) < 1.2f && !CoverBetween(VaelMoraVisuals.W(al, 1f), feet)) { _ringHit = true; DamageHero(Hazard(300f), VaelMoraVisuals.W(al)); }
                if (front >= 26f) { _ringWaveT = -1f; fx.SetActive(false); }
            }
            float total = 0f; foreach (var h in SerpentFight.Heads) total += Mathf.Max(0, h.Hp);
            _hud.SetProgress(total / SerpentFight.MaxHp, LocalizationCatalog.T("Serpente de 3 Cabeças", "Three-Headed Serpent", Lang));
        }

        private int _ringHead; private bool _ringHit;
        private readonly List<GameObject> _covers = new List<GameObject>();

        private void SpawnCover(Vector3 p)
        {
            float gy = ProbeGround(p + Vector3.up * 30f, out bool f);
            var c = VaelMoraVisuals.Prim(PrimitiveType.Cube, "SlamRubble_Cover", World.SurfaceRoot, new Vector3(p.x, (f ? gy : 0f) + 1.3f, p.z), new Vector3(3.2f, 2.6f, 2.2f), VaelMoraVisuals.Basalt, true, Quaternion.Euler(0f, Random.Range(0f, 360f), 8f));
            c.layer = 0;
            _covers.Add(c);
            if (_covers.Count > 6) { Destroy(_covers[0]); _covers.RemoveAt(0); }
        }

        private bool CoverBetween(Vector3 from, Vector3 feet)
        {
            var to = feet + Vector3.up * 1f;
            var dir = to - from;
            int n = Physics.RaycastNonAlloc(from, dir.normalized, _hits, dir.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (_hits[i].collider.name == "SlamRubble_Cover" || _hits[i].collider.name.StartsWith("BrokenColumn_")) return true;
            return false;
        }

        // ================================================================ Portão de Luz
        private void TryInsertNextKey()
        {
            foreach (VaelMoraGuardian g in new[] { VaelMoraGuardian.GiganteArvore, VaelMoraGuardian.SerpenteTresCabecas, VaelMoraGuardian.SlimeCosmico })
            {
                if (Progress.TryInsertKey(g))
                {
                    _audio.Play(_audio.Chime);
                    RefreshWorldFromProgress();
                    if (Progress.TryOpenGate())
                        PlayScene(VaelMoraDialogueCatalog.Cena6Portao, false, () => { RefreshWorldFromProgress(); _hud.Banner(Ui("vaelmora.ui.gate_opened"), 3f); });
                    return;
                }
            }
        }

        private void EnterGate()
        {
            if (!Progress.GateOpened) return;
            Progress.EnteredCrystalGuardianArena = true;
            World.GuardianArenaRoot.gameObject.SetActive(true);
            var c = World.GuardianArenaCenter;
            var entry = ArenaEntryLocal; // com a arte: vestíbulo fora da câmara (checkpoint), nunca no chão da luta
            _hero.position = c + entry + new Vector3(0f, _heroFoot, 0f);
            if (IsAureliaInParty && _aurelia != null) _aurelia.position = c + entry + new Vector3(-2.5f, _aurFoot, -2f);
            if (_valerius != null) _valerius.position = c + entry + new Vector3(2.5f, _valFoot, -2f);
            _hero.rotation = Quaternion.identity; _heroVel = Vector3.zero; _vy = 0f; _camYaw = 0f; _clickMoveGoal = null;
            _respawn = _hero.position;
            Mode = VmMode.Arena;
            SnapSurfaceCameraToHero();
            SetArenaAtmosphere(true);
            var mods = Progress.BuildCrystalGuardianModifiers();
            BeginArenaFight(mods);
            var lines = new List<string>();
            if (mods.LivingRootCoverAndHealPulses) lines.Add(Ui("vaelmora.ui.mod_roots"));
            if (mods.RingTemporalCooldownMultiplier < 1f) lines.Add(Ui("vaelmora.ui.mod_ring"));
            if (mods.PeriodicAcidWaveDissolvesShield) lines.Add(Ui("vaelmora.ui.mod_acid_wave"));
            foreach (var d in mods.CombatDropItemIds) lines.Add("+ " + d);
            _hud.Banner(Ui("vaelmora.ui.crystal_guardian"), 4f);
            _hud.Toast(string.Join("  •  ", lines), 8f);
        }
    }
}
