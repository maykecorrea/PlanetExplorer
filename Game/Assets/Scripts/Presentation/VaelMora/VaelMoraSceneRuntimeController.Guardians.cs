using System.Collections.Generic;
using System.Linq;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>Guardiões (Gigante Árvore, Serpente + Tribunal), Portão de Luz e combate de superfície (Padrão Global).</summary>
    public sealed partial class VaelMoraSceneRuntimeController
    {
        // ================================================================ combate global (espelha os tempos da Fase 1 / Khar-Dûn — −75% attack speed)
        // t679u: +50% attack speed base (CombatTuning.BaseAttackSpeedMultiplier) em golpe leve/pesado e golpe telegrafado dos mobs
        // Ajuste de balanco: -25% attack speed (CombatTuning.PlayerAttackSpeedMultiplier) somente para jogador/grupo; EnemyTelegraph mantido
        public const float LightCooldown = (2.20f / CombatTuning.BaseAttackSpeedMultiplier) / CombatTuning.PlayerAttackSpeedMultiplier,
            LightImpact = (0.34f / CombatTuning.BaseAttackSpeedMultiplier) / CombatTuning.PlayerAttackSpeedMultiplier,
            HeavyCooldown = (5.60f / CombatTuning.BaseAttackSpeedMultiplier) / CombatTuning.PlayerAttackSpeedMultiplier,
            HeavyImpact = 0.48f / CombatTuning.PlayerAttackSpeedMultiplier,
            EnemyTelegraph = 0.45f / CombatTuning.BaseAttackSpeedMultiplier;
        private float _atkCd, _atkImpactT = -1f;
        private bool _atkHeavy;
        private float _rootSnareT;
        public bool RootSnared => _rootSnareT > 0f;

        public sealed class SurfaceMob
        {
            public VaelMoraMobKind Kind; public VaelMoraMobDef Def; public string Id;
            public int DepthLevelBonus;
            public Transform T; public Vector3 Home; public int Hp;
            public float Timer, AtkCd, Fuse, SnareCd, ShowBarTimer, DotTimer;
            public bool Telegraph, Alive = true, Aggro, ShieldBroken, HitThisFrame, LastAttackerIsPartner;
            public int HeavyHits; public TextMesh Label;
            public Vector3 Knockback;
            public readonly List<ActiveStatusEffect> Statuses = new List<ActiveStatusEffect>();
            // fase 3 (modelos do Mayke): rig por script, ronda, investida + streaming visual por distância (50x mobs a 60 FPS)
            public VaelMoraMobRig Rig; public KharDunCustomMonsterAnimator CustomAnim; public GameObject VisualGo; public bool VisualSpawned; public bool IsSwarm;
            public bool BrotoFusing;
            public Vector3[] Patrol; public int PatrolIdx; public float PatrolWait, DeathT, DashT; public Vector3 DashDir; public bool DashHit;
            // navegação (fase 3): caminho A* em volta da trilha de raízes/destroços + desvio local
            public List<VmVec2> Path; public int PathIdx; public float PathTime = -99f; public VmVec2 PathGoal; public int SteerSide = 1;
            public bool Detouring; public Vector3 MoveDir; public float NavY; public float Body = 0.5f;
            public float LineT = -99f; public bool LineOk = true, PathReached = true;
            public System.Func<VmVec2, bool> CoreBlocked, CellBlocked;
            // habilidades ativas e barra de conjuração UI-UX (mobs de superfície da Fase 2 + aracnídeos da caverna)
            public float SkillCd2;
            public int ActiveSkillSlot;
            public VaelMoraMobSkillId ActiveSkillId;
            public string ActiveSkillName;
            public float ActiveSkillDuration;
            public string ActiveSkillIconPath;
            public Color ActiveSkillColor;
            public Vector3 CastTargetPos;
            // locomoção AAA sem deslizamento/moonwalk + salto parabólico real
            public float FlankDir = 1f;
            public float FlankSwitchTimer;
            public float LastYawDeg;
            public float YawRateDeg;
            public bool IsLeaping;
            public float LeapArcHeight;
            public float LeapElapsed;
            public float LeapDuration;
            public Vector3 LeapStartPos;
            public Vector3 LeapEndPos;
        }

        public readonly List<SurfaceMob> SurfaceMobs = new List<SurfaceMob>();

        public const float MobVisualSpawnRadius = 96f;
        public const float MobVisualHideRadius = 116f;
        private const int MaxLazyMobVisualsPerFrame = 8;
        private const float DroneHoverHeight = 2.5f;

        private Transform _activeDroneTransform;
        private float _activeDroneFromY;
        private bool _activeDroneBlockHazards;
        private bool _hasDroneFloorCache;
        private float _droneFloorCacheX;
        private float _droneFloorCacheZ;
        private float _droneFloorCacheY;
        private System.Func<float, float, bool> _droneAvoidWalkableFn;
        private System.Func<float, float, float> _droneAvoidSampleFloorFn;

        private static int ResolveSpawnDepthBonus(VaelMoraMobSpawn sp)
        {
            if (sp == null) return 0;
            if (sp.DepthLevelBonus > 0) return sp.DepthLevelBonus;
            Vector3 p = sp.transform.position;
            if (sp.Where == VmMobSpawnKind.SerpentCavern)
                return MapDepthLevelRules.ComputeVaelMoraSerpentCavernDepthBonusFromWorld(p.x, p.z);
            return MapDepthLevelRules.ComputeVaelMoraSurfaceDepthBonus(p.x, p.z);
        }

        private static readonly Dictionary<string, Material> _runtimeFase2MatCache = new Dictionary<string, Material>(System.StringComparer.OrdinalIgnoreCase);

        private void EnsureGiantTreeBossModelWired()
        {
            if (World == null || World.GiantTree == null) return;
            if (World.GiantTree.GetComponentInChildren<VaelMoraBossModel>(true) != null) return;
            if (!string.Equals(World.GiantTree.name, "ART_boss_gigante_arvore", System.StringComparison.Ordinal)) return;
            if (Resources.Load<GameObject>(VaelMoraBossModels.Tree.ModelPath) == null) return;

            var oldTree = World.GiantTree;
            var holder = new GameObject("Boss_ArvoreAncestral").transform;
            holder.SetParent(oldTree.parent, false);
            holder.position = oldTree.position;
            holder.rotation = Quaternion.Euler(0f, -90f, 0f);
            var model = VaelMoraBossModel.Spawn(VaelMoraBossModels.Tree, holder, Vector3.zero, Quaternion.Euler(0f, 180f, 0f));
            if (model != null)
            {
                oldTree.gameObject.SetActive(false);
                World.GiantTree = holder;
            }
            else
            {
                SafeDestroyObj(holder.gameObject);
            }
        }

        private static string ResolveFase2AssetIdForKind(VaelMoraMobKind k)
        {
            var def = VaelMoraMobCatalog.Get(k);
            var slot = def != null ? VaelMoraAssetSlots.Get(def.AssetSlotId) : null;
            if (slot == null || string.IsNullOrEmpty(slot.Fallback)) return null;
            const string prefix = "Models/Fase2/";
            if (!slot.Fallback.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase)) return null;
            string id = slot.Fallback.Substring(prefix.Length).Trim();
            return id.StartsWith("monster_f2_", System.StringComparison.OrdinalIgnoreCase) ? id : null;
        }

        private static Material GetOrBuildFase2RuntimeMaterial(string assetId)
        {
            string texBase = "Textures/Fase2/" + assetId;
            if (_runtimeFase2MatCache.TryGetValue(assetId, out var cached) && cached != null)
                return cached;

            var sh = VaelMoraVisuals.LitShader;
            if (sh == null) return null;
            var m = new Material(sh) { name = "VM_RT_" + assetId };
            var alb = Resources.Load<Texture2D>(texBase + "_albedo");
            var nrm = Resources.Load<Texture2D>(texBase + "_normal");
            var ms = Resources.Load<Texture2D>(texBase + "_metallic_smoothness");
            var emi = Resources.Load<Texture2D>(texBase + "_emissive");
            if (alb != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", alb);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (nrm != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", nrm);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1.0f);
                m.EnableKeyword("_NORMALMAP");
            }
            if (ms != null && m.HasProperty("_MetallicGlossMap"))
            {
                m.SetTexture("_MetallicGlossMap", ms);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 1.0f);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.85f);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else
            {
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.15f);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.45f);
            }
            if (emi != null && m.HasProperty("_EmissionMap"))
            {
                m.SetTexture("_EmissionMap", emi);
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", new Color(2.2f, 2.2f, 2.2f, 1f));
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            _runtimeFase2MatCache[assetId] = m;
            return m;
        }

        private static void ApplyFase2MonsterMaterialsIfNeeded(GameObject go, string assetId)
        {
            if (go == null || string.IsNullOrEmpty(assetId)) return;
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0)
                {
                    var built = GetOrBuildFase2RuntimeMaterial(assetId);
                    if (built != null) r.sharedMaterial = built;
                    continue;
                }

                bool changed = false;
                for (int mi = 0; mi < mats.Length; mi++)
                {
                    var cur = mats[mi];
                    bool needsFull = cur == null || (cur.HasProperty("_BaseMap") && cur.GetTexture("_BaseMap") == null);
                    if (needsFull)
                    {
                        var built = GetOrBuildFase2RuntimeMaterial(assetId);
                        if (built != null) { mats[mi] = built; changed = true; }
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static KharDunCustomMonsterAnimator TryConfigureFase2MonsterVisual(SurfaceMob m, GameObject go)
        {
            if (m == null || go == null) return null;
            if (!go.name.StartsWith("PH_", System.StringComparison.Ordinal)) return null;
            string assetId = ResolveFase2AssetIdForKind(m.Kind);
            if (string.IsNullOrEmpty(assetId)) return null;

            ApplyFase2MonsterMaterialsIfNeeded(go, assetId);
            if (!PlanetDiscover.Core.Monsters.MonsterSkillCatalog.TryGetProfile(assetId, out var profile))
                return null;

            var customAnim = KharDunCustomMonsterAnimator.Attach(go.transform, profile);
            if (customAnim != null && customAnim.GetComponent<Collider>() == null)
            {
                var col = customAnim.gameObject.AddComponent<CapsuleCollider>();
                col.isTrigger = true;
                float r = Mathf.Max(0.4f, m.Body);
                float h = Mathf.Max(r * 2f, MobHeight(m.Kind));
                col.radius = r;
                col.height = h;
                col.center = new Vector3(0f, h * 0.5f, 0f);
            }
            return customAnim;
        }

        private void SpawnMobs()
        {
            EnsureGiantTreeBossModelWired();
            Vector3 heroStart = _hero != null ? _hero.position : VaelMoraVisuals.W(VaelMoraLayout.PlayerSpawn, 0f);
            float immediateSqr = (MobVisualSpawnRadius + 10f) * (MobVisualSpawnRadius + 10f);

            foreach (var sp in World.GetComponentsInChildren<VaelMoraMobSpawn>(true))
            {
                if (sp.Where == VmMobSpawnKind.Abyss) continue;
                var def = VaelMoraMobCatalog.Get(sp.Kind);
                int depthBonus = ResolveSpawnDepthBonus(sp);
                bool isSwarm = (!string.IsNullOrEmpty(sp.Id) && sp.Id.StartsWith("swarm_", System.StringComparison.Ordinal))
                            || sp.Where == VmMobSpawnKind.SerpentCavern;
                var m = new SurfaceMob
                {
                    Kind = sp.Kind,
                    Def = def,
                    Id = sp.Id,
                    DepthLevelBonus = depthBonus,
                    T = sp.transform,
                    Home = sp.transform.position,
                    Hp = MobMaxHp(def, depthBonus),
                    Patrol = sp.Patrol,
                    IsSwarm = isSwarm,
                    Body = VaelMoraMobPlacement.BodyRadius(sp.Kind)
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
            if (rig == null && go != null)
            {
                float fittedY = go.transform.localPosition.y;
                go.transform.localPosition = new Vector3(0f, fittedY, 0f);
            }
            if (IsPhase3SurfaceMob(m.Kind))
            {
                float gy = ProbeGround(m.T.position + Vector3.up * 3f, out bool gf);
                if (gf)
                {
                    m.T.position = new Vector3(m.T.position.x, gy, m.T.position.z);
                    m.Home = m.T.position;
                }
            }
            KharDunCustomMonsterAnimator customAnim = rig == null ? TryConfigureFase2MonsterVisual(m, go) : null;
            m.CustomAnim = customAnim;
            m.VisualGo = customAnim != null ? customAnim.gameObject : go;
            m.Rig = rig;
            m.Label = MakeLabel(m.T, MobHeight(m.Kind) + 0.8f);
            if (_unifiedHudBuilt || IsSurfaceCombatOverlayActive)
            {
                m.Label.text = "";
                m.Label.gameObject.SetActive(false);
            }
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
                case VaelMoraMobKind.AracnideoOsseo: return 1.55f;
                case VaelMoraMobKind.AracnideoVenenoCaverna: return 2.20f;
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
            tm.font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
            tm.characterSize = 0.12f; tm.fontSize = 48; tm.anchor = TextAnchor.LowerCenter; tm.color = new Color(1f, 0.9f, 0.8f);
            tm.text = "";
            return tm;
        }

        private void TickSurfaceCombat(float dt, Vector3 feet)
        {
            _atkCd -= dt; _rootSnareT -= dt;
            // Em Surface e Arena, o auto-combate/skills [1–8] (mobs + bosses) é regido por TickSurfaceAutoEngage.
            if (Mode != VmMode.Surface && Mode != VmMode.Arena)
                TryBeginHeroAttack(dt);
            if (_atkImpactT >= 0f)
            {
                _atkImpactT -= dt;
                if (_atkImpactT < 0f)
                {
                    ResolveHeroStrikeSurface(feet, _atkHeavy);
                }
            }
            var cam = _cam.transform;
            bool hideLegacyLabels = _unifiedHudBuilt || IsSurfaceCombatOverlayActive;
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
                    if (m.CustomAnim != null && m.CustomAnim.enabled) m.CustomAnim.enabled = false;
                    if (m.Label != null && m.Label.gameObject.activeSelf) m.Label.gameObject.SetActive(false);
                    continue;
                }
                else if (dSqr <= spawnSqr)
                {
                    if (m.VisualGo != null && !m.VisualGo.activeSelf)
                    {
                        m.VisualGo.SetActive(true);
                        if (m.CustomAnim != null) { m.CustomAnim.enabled = true; m.CustomAnim.SyncPosition(); }
                    }
                    if (m.Label != null && !hideLegacyLabels && !m.Label.gameObject.activeSelf) m.Label.gameObject.SetActive(true);
                }

                // Ejeção de segurança: se um mob nasceu ou foi empurrado para dentro de uma raiz/obstáculo/parede sólida, reposiciona imediatamente fora!
                if (!m.IsLeaping && m.DashT <= 0f)
                {
                    if (IsCavernArachnidMob(m.Kind))
                    {
                        if (TryEjectCavernArachnidIfBlocked(m, mp, out var ejectedCavern))
                        {
                            mp = ejectedCavern;
                            m.T.position = mp;
                            m.Path = null;
                        }
                    }
                    else if (m.Kind != VaelMoraMobKind.DroneOrdemCrepuscular)
                    {
                        var mp2 = new VmVec2(mp.x, mp.z);
                        bool ejectedApplied = false;
                        if (VaelMoraMobObstacles.TryEjectFromObstacles(mp2, m.Body, out var ejected))
                        {
                            float egy = ProbeMobWalkableGround(m.T, new Vector3(ejected.X, mp.y + 1.5f, ejected.Z), out bool ef);
                            var ePos = new Vector3(ejected.X, egy, ejected.Z);
                            if (ef && IsFiniteValue(egy) && !IsMobCapsuleBlockedAt(m, ePos, egy, GetMobCollisionRadius(m)))
                            {
                                mp = ePos;
                                m.T.position = mp;
                                m.Path = null;
                                ejectedApplied = true;
                            }
                        }
                        if (!ejectedApplied && TryEjectMobFromSolidOverlap(m, mp, 0.65f, out var ejectedPhys))
                        {
                            mp = ejectedPhys;
                            m.T.position = mp;
                            m.Path = null;
                        }
                    }
                }

                // Knockback físico suave (validado contra terreno, raízes, altar e paredes sólidas!)
                if (m.Knockback.sqrMagnitude > 0.0001f)
                {
                    Vector3 push = m.Knockback * Mathf.Min(1f, dt * 10f);
                    m.Knockback -= push;
                    Vector3 np = mp + push;
                    var np2 = new VmVec2(np.x, np.z);
                    bool isCavern = IsCavernArachnidMob(m.Kind);
                    bool isDrone = m.Kind == VaelMoraMobKind.DroneOrdemCrepuscular;
                    float gy = ProbeMobWalkableGround(m.T, np, out bool gf);
                    float targetY = isDrone ? gy + DroneHoverHeight : gy;
                    Vector3 sweepTo = new Vector3(np.x, targetY, np.z);
                    float colR = GetMobCollisionRadius(m);
                    float bodyH = isDrone ? MobHeight(m.Kind) : MobNavBodyHeight;
                    var selfIgnore = RefreshMobSelfIgnore(m.T);
                    float sweepGroundY = targetY >= mp.y ? mp.y : (mp.y + targetY) * 0.5f;
                    bool obstacleBlocked = isCavern
                        ? IsCavernMobBlocked(np2, m.Body)
                        : VaelMoraMobObstacles.Blocked(np2, m.Body);
                    bool startedPhysOverlap = isDrone
                        ? CharacterCollisionSweep.IsBlockedAt(mp, mp.y, colR, bodyH, MobNavMaxStepUp, selfIgnore)
                        : IsMobCapsuleBlockedAt(m, mp, mp.y, colR);
                    bool clearLine = CombatLineOfSightAndDetour.HasClearBodyStep(mp, sweepTo, m.T, Mathf.Clamp(m.Body * 0.5f, 0.25f, 0.7f));
                    bool sweepBlocked = CharacterCollisionSweep.IsMoveBlockedBySolid(mp, sweepTo, sweepGroundY, colR, bodyH, MobNavMaxStepUp, selfIgnore);
                    bool destBlocked = !startedPhysOverlap && (isDrone
                        ? CharacterCollisionSweep.IsBlockedAt(sweepTo, targetY, colR, bodyH, MobNavMaxStepUp, selfIgnore)
                        : IsMobCapsuleBlockedAt(m, sweepTo, targetY, colR));
                    bool wallBlocked = !clearLine || sweepBlocked || destBlocked;
                    if (gf && IsFiniteValue(gy) && targetY - mp.y < 1f && !obstacleBlocked && !wallBlocked && !VaelMoraLayout.IsAcidWater(np2) && !VaelMoraLayout.IsChasm(np2))
                    {
                        m.T.position = sweepTo;
                        mp = sweepTo;
                    }
                    else m.Knockback = Vector3.zero;
                }

                // Debuffs/status no mob (Poison/Burn/Stun/Freeze/Slow/Sleep)
                if (!TickSurfaceMobStatuses(m, dt))
                    continue;

                float d = Mathf.Sqrt(dSqr);
                if (m.Rig != null) m.Rig.enabled = d < MobRigCullDistance;
                if (m.CustomAnim != null) m.CustomAnim.enabled = d < MobRigCullDistance || m.Aggro;
                if (d > MobRigCullDistance && !m.Aggro) continue;
                if (!m.Aggro && d < (m.Kind == VaelMoraMobKind.DroneOrdemCrepuscular ? 18f : (IsCavernArachnidMob(m.Kind) ? 16f : 13f)) && Mathf.Abs(mp.y - feet.y) < 8f)
                {
                    // Durante combate ativo contra a Serpente no Altar, aranhas distantes não invadem a arena central
                    if ((!IsCavernArachnidMob(m.Kind) || SerpentCombat == null || SerpentCombat.Defeated || d < 10f)
                        && CombatLineOfSightAndDetour.HasCombatLineOfSight(mp, feet, m.T, _hero))
                        m.Aggro = true;
                }
                if (m.Aggro && Vector3.Distance(Flat(mp), Flat(m.Home)) > 62f)
                {
                    m.Aggro = false;
                    m.Hp = MobMaxHp(m);
                    m.ShowBarTimer = 0f;
                    m.Telegraph = false;
                    m.BrotoFusing = false;
                    m.DashT = 0f;
                    m.IsLeaping = false;
                    m.ActiveSkillName = null;
                    m.ActiveSkillId = VaelMoraMobSkillId.None;
                }

                bool mobCanAct = m.Statuses.Count == 0 || MapStatusRules.CanAct(m.Statuses);
                if (m.CustomAnim != null)
                {
                    m.CustomAnim.Frozen = !mobCanAct;
                    m.CustomAnim.CombatAlert = m.Aggro;
                }
                float mobDt = dt * (m.Statuses.Count > 0 ? MapStatusRules.MoveSpeedMultiplier(m.Statuses) : 1f);
                float effectiveBody = Mathf.Max(m.Body, m.Kind == VaelMoraMobKind.SentinelaEliteDeAnu ? 1f : 0f);
                float bodyExtra = Mathf.Max(0f, effectiveBody - 0.5f);
                float meleeStop = 2.75f + bodyExtra;
                float meleeTrigger = 3.25f + bodyExtra;
                float hurtR = 3.55f + bodyExtra;

                if (!m.Aggro && mobCanAct && IsPhase3SurfaceMob(m.Kind)) TickMobIdle(m, mp, mobDt);
                if (m.Aggro && mobCanAct)
                {
                    var to = Flat(feet - mp);
                    if (IsPhase3SurfaceMob(m.Kind))
                    {
                        // Move primeiro e gira alinhado ao vetor real de deslocamento (zero moonwalk/deslizamento lateral!)
                        float prevYaw = m.T.eulerAngles.y;
                        m.MoveDir = Vector3.zero;
                        TickPhase3Mob(m, d, to, mp, feet, mobDt);
                        Vector3 face = (m.IsLeaping || m.DashT > 0f)
                            ? Flat(m.DashDir)
                            : (m.Telegraph ? to : (m.MoveDir.sqrMagnitude > 0.0001f ? m.MoveDir : to));
                        if (face.sqrMagnitude > 0.0001f)
                        {
                            float turnSharpness = (m.Telegraph || m.IsLeaping || m.DashT > 0f) ? 14f : 8.5f;
                            m.T.rotation = Quaternion.Slerp(m.T.rotation, Quaternion.LookRotation(face.normalized, Vector3.up), 1f - Mathf.Exp(-turnSharpness * dt));
                        }
                        float curYaw = m.T.eulerAngles.y;
                        m.YawRateDeg = dt > 0.001f ? Mathf.DeltaAngle(prevYaw, curYaw) / dt : 0f;
                        m.LastYawDeg = curYaw;
                    }
                    else
                    {
                    bool hasLegLos = CombatLineOfSightAndDetour.HasCombatLineOfSight(mp, feet, m.T, _hero);
                    { var face = m.Detouring && m.MoveDir.sqrMagnitude > 0.01f ? m.MoveDir : to; if (face.sqrMagnitude > 0.01f && m.DashT <= 0f) m.T.rotation = Quaternion.Slerp(m.T.rotation, Quaternion.LookRotation(face.normalized), 1f - Mathf.Exp(-6f * dt)); }
                    if (m.Kind == VaelMoraMobKind.BrotoDeVidro)
                    {
                        bool inFuse = d < 3f && hasLegLos;
                        if (inFuse && !m.BrotoFusing)
                        {
                            m.BrotoFusing = true;
                            m.CustomAnim?.PlaySkill(false, TreeMobRules.BrotoFuseSeconds, 0.35f);
                        }
                        else if (!inFuse && m.Fuse <= 0.01f)
                        {
                            m.BrotoFusing = false;
                        }
                        if (TreeMobRules.TickBrotoFuse(ref m.Fuse, dt, inFuse, m.HitThisFrame))
                        {
                            if (d < TreeMobRules.BrotoExplosionRadius + 0.5f && hasLegLos) DamageHero(MobHitOnHero(m, 2.5f), mp);
                            KillMob(m);
                            continue;
                        }
                        m.T.localScale = Vector3.one * (1f + Mathf.Clamp01(m.Fuse / TreeMobRules.BrotoFuseSeconds) * 0.4f);
                    }
                    if (m.Kind == VaelMoraMobKind.FlorEsporoTecelaDeRaiz)
                    {
                        foreach (var o in SurfaceMobs)
                            if (o.Alive && o != m && IsTreeMob(o.Kind) && Vector3.Distance(o.T.position, mp) < TreeMobRules.SporeHealRadius)
                                o.Hp = Mathf.Min(MobMaxHp(o), o.Hp + Mathf.CeilToInt(TreeMobRules.SporeHealPerSecond(MobMaxHp(o)) * dt));
                        m.SnareCd -= dt;
                        if (m.SnareCd <= 0f && d < 10f && hasLegLos) { m.SnareCd = TreeMobRules.RootSnareInterval; _rootSnareT = TreeMobRules.RootSnareSeconds; m.CustomAnim?.PlaySkill(false, 0.55f, 0.5f); _hud.Toast(Ui("vaelmora.ui.snared"), 1.5f); }
                    }
                    else if (m.Def.MoveSpeed > 0f && !m.Telegraph)
                    {
                        if (d > meleeStop || !hasLegLos)
                        {
                            var step = to.sqrMagnitude > 0.0001f ? to.normalized * (m.Def.MoveSpeed * mobDt) : Vector3.zero;
                            if (m.Kind == VaelMoraMobKind.DroneOrdemCrepuscular)
                            {
                                TryStepDrone(m, mp, step, blockHazards: false);
                            }
                            else
                            {
                                StepMob(m, mp, step, feet, steer: true);
                            }
                        }
                        else if (m.Kind != VaelMoraMobKind.BrotoDeVidro && m.Kind != VaelMoraMobKind.TroncoEscudo && d < meleeStop - 0.55f && to.sqrMagnitude > 0.0001f)
                        {
                            // Em vez de recuar para fora dos golpes melee do jogador, circula lateralmente mantendo postura dentro do alcance.
                            m.FlankSwitchTimer -= mobDt;
                            if (m.FlankSwitchTimer <= 0f)
                            {
                                m.FlankSwitchTimer = 2.4f;
                                m.FlankDir = m.FlankDir >= 0f ? -1f : 1f;
                            }
                            Vector3 dirToHero = to.normalized;
                            Vector3 tangent = new Vector3(-dirToHero.z, 0f, dirToHero.x) * m.FlankDir;
                            var circleStep = tangent * (m.Def.MoveSpeed * 0.30f * mobDt);
                            float nextDist = Vector3.Distance(Flat(mp + circleStep), Flat(feet));
                            if (nextDist <= meleeStop)
                            {
                                if (m.Kind == VaelMoraMobKind.DroneOrdemCrepuscular)
                                {
                                    if (!TryStepDrone(m, mp, circleStep, blockHazards: true))
                                        m.FlankDir = -m.FlankDir;
                                }
                                else
                                {
                                    StepMob(m, mp, circleStep, feet, steer: true);
                                }
                            }
                        }
                        else if (m.Kind == VaelMoraMobKind.DroneOrdemCrepuscular)
                        {
                            m.Detouring = false;
                        }
                    }
                    // ataque corpo a corpo telegrafado (bloqueado se houver parede/raiz entre o mob e o herói!)
                    m.AtkCd -= dt;
                    if (m.Kind != VaelMoraMobKind.BrotoDeVidro && m.Kind != VaelMoraMobKind.FlorEsporoTecelaDeRaiz)
                    {
                        if (!m.Telegraph && m.AtkCd <= 0f && d < meleeTrigger && hasLegLos) { m.Telegraph = true; m.Timer = EnemyTelegraph; m.CustomAnim?.PlayAttack(EnemyTelegraph); }
                        if (m.Telegraph)
                        {
                            m.Timer -= dt;
                            m.T.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin((EnemyTelegraph - m.Timer) * 30f));
                            if (m.Timer <= 0f)
                            {
                                m.Telegraph = false; m.AtkCd = CombatTuning.FasterSeconds(1.6f); m.T.localScale = Vector3.one;
                                if (d < hurtR && CombatLineOfSightAndDetour.HasCombatLineOfSight(mp, feet, m.T, _hero)) DamageHero(MobHitOnHero(m), mp);
                            }
                        }
                    }
                    }
                }
                else if (m.Aggro && !mobCanAct)
                {
                    m.Rig?.SetMove(0f);
                }
                m.HitThisFrame = false;
                if (m.Label != null)
                {
                    if (hideLegacyLabels)
                    {
                        if (m.Label.gameObject.activeSelf) m.Label.gameObject.SetActive(false);
                    }
                    else
                    {
                        m.Label.text = m.Aggro ? $"{LocalizationCatalog.T(m.Def.NamePt, m.Def.NameEn, Lang)} Nv.{EffectiveMobLevel(m)}  {m.Hp}/{MobMaxHp(m)}" : "";
                        m.Label.transform.rotation = cam.rotation;
                    }
                }
            }
            TickMobShots(dt, feet);
            TickCavernHazards(dt, feet);
            TickMobDeaths(dt);
            TickCompanionsCombatAi(dt, feet);
        }

        private bool TryEjectCavernArachnidIfBlocked(SurfaceMob m, Vector3 mp, out Vector3 escapedPos)
        {
            escapedPos = mp;
            if (m == null || m.T == null || !IsFiniteVec3(mp)) return false;
            var pos2 = new VmVec2(mp.x, mp.z);
            float r = GetMobCollisionRadius(m);
            bool physOverlap = IsMobCapsuleBlockedAt(m, mp, mp.y, r);
            bool coreOverlap = IsCavernMobBlocked(pos2, m.Body) && !VaelMoraLayout.IsAcidWater(pos2);
            if (!physOverlap && !coreOverlap) return false;
            if (TryEjectMobFromSolidOverlap(m, mp, 0.65f, out escapedPos)) return true;
            return TryEjectMobFromSolidOverlap(m, mp, 0.35f, out escapedPos);
        }

        private bool IsActiveDroneWalkableXZ(float x, float z)
        {
            if (_activeDroneTransform == null || !IsFiniteValue(x) || !IsFiniteValue(z)) return false;
            var p2 = new VmVec2(x, z);
            if (_activeDroneBlockHazards && (VaelMoraLayout.IsAcidWater(p2) || VaelMoraLayout.IsChasm(p2)))
                return false;
            float gy = ProbeMobWalkableGround(_activeDroneTransform, new Vector3(x, _activeDroneFromY - DroneHoverHeight, z), out bool gf);
            if (!gf || !IsFiniteValue(gy)) return false;
            float hoverY = gy + DroneHoverHeight;
            if (hoverY - _activeDroneFromY > MobNavMaxStepUp + 0.05f || hoverY - _activeDroneFromY < -(MobNavMaxStepUp + 0.60f))
                return false;
            _hasDroneFloorCache = true;
            _droneFloorCacheX = x;
            _droneFloorCacheZ = z;
            _droneFloorCacheY = hoverY;
            return true;
        }

        private float SampleActiveDroneFloorY(float x, float z)
        {
            if (_hasDroneFloorCache
                && Mathf.Abs(x - _droneFloorCacheX) <= 1e-4f
                && Mathf.Abs(z - _droneFloorCacheZ) <= 1e-4f)
            {
                return _droneFloorCacheY;
            }
            if (_activeDroneTransform == null || !IsFiniteValue(x) || !IsFiniteValue(z)) return _activeDroneFromY;
            float gy = ProbeMobWalkableGround(_activeDroneTransform, new Vector3(x, _activeDroneFromY - DroneHoverHeight, z), out bool gf);
            return (gf && IsFiniteValue(gy)) ? gy + DroneHoverHeight : _activeDroneFromY;
        }

        private bool TryStepDrone(SurfaceMob m, Vector3 mp, Vector3 stepXZ, bool blockHazards)
        {
            if (m == null || m.T == null || !IsFiniteVec3(mp) || !IsFiniteVec3(stepXZ))
                return false;
            Vector3 flatStep = Flat(stepXZ);
            float stepLen = flatStep.magnitude;
            if (stepLen <= 0.0001f)
                return false;

            float droneH = MobHeight(m.Kind);
            float colR = GetMobCollisionRadius(m);
            var selfIgnore = RefreshMobSelfIgnore(m.T);
            Vector3 desiredDir = flatStep / stepLen;

            Vector3 np = mp + flatStep;
            var np2 = new VmVec2(np.x, np.z);
            bool hazardOk = !blockHazards || (!VaelMoraLayout.IsAcidWater(np2) && !VaelMoraLayout.IsChasm(np2));
            float gy = ProbeMobWalkableGround(m.T, new Vector3(np.x, np.y - DroneHoverHeight, np.z), out bool f);
            if (hazardOk && f && IsFiniteValue(gy))
            {
                float hoverY = gy + DroneHoverHeight;
                if (hoverY - mp.y < 1f)
                {
                    Vector3 hoverTarget = new Vector3(np.x, hoverY, np.z);
                    float sweepGroundY = hoverY >= mp.y ? mp.y : (mp.y + hoverY) * 0.5f;
                    bool clearLine = CombatLineOfSightAndDetour.HasClearBodyStep(mp, hoverTarget, m.T, Mathf.Clamp(colR * 0.8f, 0.25f, 0.65f));
                    bool moveClear = !CharacterCollisionSweep.IsMoveBlockedBySolid(mp, hoverTarget, sweepGroundY, colR, droneH, MobNavMaxStepUp, selfIgnore);
                    if (clearLine && moveClear)
                    {
                        m.T.position = hoverTarget;
                        m.Detouring = false;
                        m.MoveDir = desiredDir;
                        ClearMobStuck(m.T);
                        return true;
                    }
                }
            }

            if (_droneAvoidWalkableFn == null) _droneAvoidWalkableFn = IsActiveDroneWalkableXZ;
            if (_droneAvoidSampleFloorFn == null) _droneAvoidSampleFloorFn = SampleActiveDroneFloorY;

            int side = m.SteerSide != 0 ? m.SteerSide : ((Unity67IdCompat.LegacyInstanceId(m.T) & 1) == 0 ? 1 : -1);
            _activeDroneTransform = m.T;
            _activeDroneFromY = mp.y;
            _activeDroneBlockHazards = blockHazards;
            _hasDroneFloorCache = false;

            bool avoided;
            Vector3 candPos;
            Vector3 candDir;
            try
            {
                avoided = CombatLineOfSightAndDetour.TryComputeObstacleAvoidanceStep(
                    mp,
                    desiredDir,
                    stepLen,
                    colR,
                    droneH,
                    MobNavMaxStepUp,
                    ref side,
                    _droneAvoidWalkableFn,
                    _droneAvoidSampleFloorFn,
                    out candPos,
                    out candDir,
                    selfIgnore);
            }
            finally
            {
                _activeDroneTransform = null;
                _hasDroneFloorCache = false;
            }

            m.SteerSide = side >= 0 ? 1 : -1;
            if (avoided && IsFiniteVec3(candPos))
            {
                m.T.position = candPos;
                m.Detouring = true;
                m.MoveDir = candDir.sqrMagnitude > 1e-6f ? candDir : desiredDir;
                if (Vector3.Distance(Flat(candPos), Flat(mp)) < stepLen * 0.2f)
                    RegisterMobStuckAndFlipIfNeeded(m);
                else
                    ClearMobStuck(m.T);
                return true;
            }

            m.Detouring = true;
            RegisterMobStuckAndFlipIfNeeded(m);
            return false;
        }

        private bool TickSurfaceMobStatuses(SurfaceMob m, float dt)
        {
            if (m.Statuses.Count == 0) return true;
            bool hasDot = false;
            StatusEffectType dotType = StatusEffectType.None;
            for (int i = m.Statuses.Count - 1; i >= 0; i--)
            {
                m.Statuses[i].RemainingSeconds -= dt;
                var t = m.Statuses[i].Type;
                if (t == StatusEffectType.Poison || t == StatusEffectType.Burn)
                {
                    hasDot = true;
                    dotType = t;
                }
                if (m.Statuses[i].RemainingSeconds <= 0f)
                    m.Statuses.RemoveAt(i);
            }
            if (hasDot)
            {
                m.DotTimer += dt;
                if (m.DotTimer >= 1.5f)
                {
                    m.DotTimer = 0f;
                    var rank = m.Def != null && m.Def.IsElite ? StatusTargetRank.General : StatusTargetRank.Common;
                    int dotDmg = Mathf.Max(1, Mathf.RoundToInt(MobMaxHp(m) * MapStatusRules.DotFractionPerTick(rank, dotType)));
                    m.Hp -= dotDmg;
                    m.ShowBarTimer = 4f;
                    if (m.T != null)
                        FloatingDamageNumberSystem.Spawn(m.T.position + Vector3.up * (MobHeight(m.Kind) + 0.1f), dotDmg,
                            dotType == StatusEffectType.Burn ? DamagePopupKind.Fire : DamagePopupKind.Poison);
                    if (m.Hp <= 0)
                    {
                        KillMob(m);
                        return false;
                    }
                }
            }
            return true;
        }

        private float _valAtkCd, _valSkillCd, _valPotionCd;
        private float _aurAtkCd, _aurHealCd;
        private readonly List<PartnerTargetCandidate> _vmPartnerCands = new List<PartnerTargetCandidate>(16);
        private readonly List<SurfaceMob> _vmPartnerCandMobs = new List<SurfaceMob>(16);

        /// <summary>
        /// IA dos parceiros (Valerius + Aurelia) comandada diretamente por PartnerAiSettings ([Y] Controle da IA) —
        /// exatamente igual à Fase 1 (Khar-Dûn): modo Agressivo/Defensivo/Passivo/Seguir, política de alvo, skill e poção.
        /// </summary>
        private void TickCompanionsCombatAi(float dt, Vector3 feet)
        {
            var settings = ActivePartnerAiSettings ?? new PartnerAiSettings();
            _valAtkCd = Mathf.Max(0f, _valAtkCd - dt);
            _valSkillCd = Mathf.Max(0f, _valSkillCd - dt);
            _valPotionCd = Mathf.Max(0f, _valPotionCd - dt);
            _aurAtkCd = Mathf.Max(0f, _aurAtkCd - dt);
            _aurHealCd = Mathf.Max(0f, _aurHealCd - dt);

            // Poção automática do Valerius conforme PartnerAiSettings.PotionThresholdPercent
            bool valActive = IsValeriusActiveInParty && _valerius != null && _valerius.gameObject.activeInHierarchy;
            bool aurActive = IsAureliaActiveInParty && _aurelia != null && _aurelia.gameObject.activeInHierarchy;
            var valUnit = valActive ? ValeriusUnit : null;
            if (valActive && valUnit != null && !valUnit.IsDowned && Session?.Inventory != null)
            {
                bool hasPot = Session.Inventory.GetCount("pot_heal") > 0 || Session.Inventory.GetCount("pot_heal_t2") > 0;
                if (PartnerAiRules.ShouldDrinkPotion(valUnit.CurrentHp, valUnit.MaxHp, settings.PotionThresholdPercent, hasPot, _valPotionCd))
                {
                    if (ConsumableAndFoodRules.UseMedicalItem("pot_heal", valUnit, Session.MedicalBackpack, Session.Inventory, false, out _)
                        || ConsumableAndFoodRules.UseMedicalItem("pot_heal_t2", valUnit, Session.MedicalBackpack, Session.Inventory, false, out _))
                    {
                        _valPotionCd = 5.0f;
                        if (_valerius != null)
                            FloatingDamageNumberSystem.Spawn(_valerius.position + Vector3.up * 1.4f, Mathf.Max(1, valUnit.MaxHp / 4), DamagePopupKind.Heal);
                    }
                }
            }

            // Seleção oficial de alvo pela tabela PartnerAiRules (respeita Agressivo/Defensivo/Passivo/Seguir)
            SurfaceMob partnerTarget = null;
            if (settings.Mode != PartnerAiMode.Passive && settings.Mode != PartnerAiMode.Follow && (valActive || aurActive))
            {
                _vmPartnerCands.Clear();
                _vmPartnerCandMobs.Clear();
                Vector3 vp = valActive ? _valerius.position : _aurelia.position;
                for (int i = 0; i < SurfaceMobs.Count; i++)
                {
                    var m = SurfaceMobs[i];
                    if (m == null || !m.Alive || m.T == null || !m.T.gameObject.activeInHierarchy) continue;
                    float distHero = Vector3.Distance(Flat(feet), Flat(m.T.position));
                    if (distHero > 24f) continue;
                    float distPartner = Vector3.Distance(Flat(vp), Flat(m.T.position));
                    var cand = new PartnerTargetCandidate
                    {
                        Index = _vmPartnerCandMobs.Count,
                        Alive = m.Alive,
                        IsHeroTarget = m == _lockedTarget,
                        ThreatensParty = m.Aggro,
                        AttackingPartner = m.Aggro && m.LastAttackerIsPartner,
                        IsBoss = m.Def != null && m.Def.IsElite,
                        DistToHero = distHero,
                        DistToPartner = distPartner,
                        Hp = m.Hp,
                        MaxHp = Mathf.Max(1, MobMaxHp(m))
                    };
                    if (!PartnerAiRules.IsEligible(settings.Mode, in cand)) continue;
                    _vmPartnerCands.Add(cand);
                    _vmPartnerCandMobs.Add(m);
                }

                int chosen = PartnerAiRules.SelectTarget(_vmPartnerCands, settings);
                if (chosen >= 0 && chosen < _vmPartnerCandMobs.Count)
                    partnerTarget = _vmPartnerCandMobs[chosen];
            }

            // Valerius Korr: ataca o alvo escolhido usando seus atributos reais + Corte Solar Supremo (SOMENTE quando ativo na formação!)
            if (valActive && partnerTarget != null && !_pendingChain)
            {
                Vector3 toVal = _valerius.position - partnerTarget.T.position;
                toVal.y = 0f;
                Vector3 standoff = toVal.sqrMagnitude > 0.001f ? toVal.normalized * Mathf.Max(1.6f, partnerTarget.Body + 0.9f) : Vector3.right * 1.8f;
                _valeriusOverride = partnerTarget.T.position + standoff;

                if (_valAtkCd <= 0f
                    && Vector3.Distance(Flat(_valerius.position), Flat(partnerTarget.T.position)) <= 3.1f + partnerTarget.Body
                    && CombatLineOfSightAndDetour.HasCombatLineOfSight(_valerius.position - Vector3.up * _valFoot, partnerTarget.T.position, _valerius, partnerTarget.T))
                {
                    _valAtkCd = CombatTuning.PlayerAdjustedSeconds(CombatTuning.FasterSeconds(1.9f));
                    var mu = MobUnitFor(partnerTarget);
                    bool useSpecial = valUnit != null && PartnerAiRules.ShouldUseSkill(settings.Skill, partnerTarget.Def != null && partnerTarget.Def.IsElite, _valSkillCd, valUnit.CurrentMp, 12);
                    float power = useSpecial ? 1.8f : 1.0f;
                    int valAtk = valUnit != null ? valUnit.EffectiveAtk : (_heroUnit != null ? _heroUnit.EffectiveAtk : 45);
                    int valLv = valUnit != null ? valUnit.Level : HeroLevel;
                    if (useSpecial)
                    {
                        _valSkillCd = 7.5f;
                        valUnit.CurrentMp = Mathf.Max(0, valUnit.CurrentMp - 12);
                        if (Application.isPlaying)
                            AetherMagicArtEffect3DController.PlaySkillEffect("leg_orl_solar_cleave", _valerius.position + Vector3.up, partnerTarget.T.position + Vector3.up * 0.8f, this);
                    }
                    _valAnim?.TriggerWeaponComboAttack(partnerTarget.T.position, CombatTuning.BaseAttackSpeedMultiplier * CombatTuning.PlayerAttackSpeedMultiplier);
                    _valWeapon?.TriggerWeaponSwingTrail(useSpecial ? 0.45f : 0.30f, LavaBladeLook.LavaHot, useSpecial ? 1.55f : 1.25f);
                    int dmg = VaelMoraCombatRules.HeroHit(valLv, valAtk, mu.Level, mu.EffectiveDef, power, useSpecial, 1f);
                    partnerTarget.Aggro = true;
                    partnerTarget.LastAttackerIsPartner = true;
                    DamageMobDetailed(partnerTarget, dmg, useSpecial, useSpecial, useSpecial ? ElementType.Fire : ElementType.Physical, _valerius.position, useSpecial, fromPartner: true, attacker: valUnit);
                }
            }
            else if (!_pendingChain && _valeriusOverride.HasValue && Mode == VmMode.Surface && !InGuardianFight())
            {
                _valeriusOverride = null;
            }

            // Aurelia Solis (quando recrutada E ativa na formação): cura solar real quando alguém cai < 65% HP e apoia no combate
            if (aurActive)
            {
                if (_aurHealCd <= 0f && (partnerTarget != null || InGuardianFight() || _heroHp < HeroMaxHp * 0.65f))
                {
                    if (_heroHp < HeroMaxHp * 0.65f)
                    {
                        _aurHealCd = 5.5f;
                        int heal = Mathf.Max(1, Mathf.RoundToInt(HeroMaxHp * 0.16f));
                        HealUnitWithFeedback(_heroUnit, heal, _hero, isHero: true);
                        _audio?.Play(_audio.Chime, 0.45f, 1.35f);
                    }
                    else if (valActive && valUnit != null && valUnit.CurrentHp > 0 && valUnit.CurrentHp < valUnit.MaxHp * 0.60f)
                    {
                        _aurHealCd = 5.5f;
                        int heal = Mathf.Max(1, Mathf.RoundToInt(valUnit.MaxHp * 0.22f));
                        HealUnitWithFeedback(valUnit, heal, _valerius, isHero: false);
                    }
                }

                var aurUnitForAi = AureliaUnit;
                var aurAi = (Session != null && aurUnitForAi != null) ? Session.GetPartnerAiSettings(aurUnitForAi.UnitId) : settings;
                if (partnerTarget != null && partnerTarget.Alive && aurAi.Mode != PartnerAiMode.Passive && aurAi.Mode != PartnerAiMode.Follow)
                {
                    Vector3 toAur = _aurelia.position - partnerTarget.T.position;
                    toAur.y = 0f;
                    // Lança Solar de 2 Mãos: mantém distância estendida de lança e golpeia em varredura solar
                    Vector3 standoff = toAur.sqrMagnitude > 0.001f ? toAur.normalized * Mathf.Max(2.15f, partnerTarget.Body + 1.35f) : Vector3.left * 2.15f;
                    _aureliaOverride = partnerTarget.T.position + standoff;

                    if (_aurAtkCd <= 0f
                        && Vector3.Distance(Flat(_aurelia.position), Flat(partnerTarget.T.position)) <= 3.6f + partnerTarget.Body
                        && CombatLineOfSightAndDetour.HasCombatLineOfSight(_aurelia.position - Vector3.up * _aurFoot, partnerTarget.T.position, _aurelia, partnerTarget.T))
                    {
                        _aurAtkCd = CombatTuning.PlayerAdjustedSeconds(CombatTuning.FasterSeconds(2.1f));
                        var aurUnit = AureliaUnit;
                        var mu = MobUnitFor(partnerTarget);
                        int aurAtk = aurUnit != null ? aurUnit.EffectiveAtk : (_heroUnit != null ? _heroUnit.EffectiveAtk : 40);
                        int aurLv = aurUnit != null ? aurUnit.Level : HeroLevel;
                        _aurAnim?.TriggerWeaponComboAttack(partnerTarget.T.position, CombatTuning.BaseAttackSpeedMultiplier * CombatTuning.PlayerAttackSpeedMultiplier);
                        _aurWeapon?.TriggerWeaponSwingTrail(0.36f, new Color(1.0f, 0.88f, 0.35f), 1.40f);
                        int dmg = VaelMoraCombatRules.HeroHit(aurLv, aurAtk, mu.Level, mu.EffectiveDef, 0.95f, false, 1f);
                        DamageMobDetailed(partnerTarget, dmg, false, false, ElementType.Light, _aurelia.position, false, fromPartner: true, attacker: aurUnit);
                    }
                }
                else if (_aureliaOverride.HasValue && Mode == VmMode.Surface && !InGuardianFight())
                {
                    _aureliaOverride = null;
                }
            }
            else if (_aureliaOverride.HasValue && Mode == VmMode.Surface && !InGuardianFight())
            {
                _aureliaOverride = null;
            }
        }

        private bool InGuardianFight() => Tree.Phase == GuardianPhase.Combate || SerpentFight.Phase == GuardianPhase.Combate;

        private static bool IsTreeMob(VaelMoraMobKind k) => k == VaelMoraMobKind.BrotoDeVidro || k == VaelMoraMobKind.TroncoEscudo || k == VaelMoraMobKind.FlorEsporoTecelaDeRaiz;

        private void ResolveHeroStrikeSurface(Vector3 feet, bool heavy)
        {
            var fwd = _hero.forward; fwd.y = 0f; fwd.Normalize();
            var weaponProfile = ResolveHeroBasicWeaponProfile();
            bool isRangedWeapon = weaponProfile != null && weaponProfile.IsRanged;
            float meleeMinReach = heavy ? 3.3f : 2.9f;
            float baseReach = isRangedWeapon ? weaponProfile.ReachMeters : (weaponProfile != null ? Mathf.Max(meleeMinReach, weaponProfile.ReachMeters) : meleeMinReach);
            float reach = CurrentReach(baseReach);
            ElementType strikeElem = isRangedWeapon ? weaponProfile.ImpactElement : ElementType.Physical;

            if (isRangedWeapon && Application.isPlaying)
            {
                Vector3 freeAim = ResolveAttackAimPoint(reach);
                var runner = WeaponBasicProjectileRunner.EnsureFor(this);
                runner?.LaunchWeaponBurst(
                    weaponProfile,
                    useOffHand => WeaponBasicProjectileRunner.ResolveWeaponLaunchOrigin(_hero, _heroWeapon, _heroAnim, weaponProfile, freeAim, useOffHand),
                    freeAim,
                    null,
                    null,
                    _comboStep);
            }

            bool hitAny = false;
            foreach (var m in SurfaceMobs)
            {
                if (!m.Alive || !m.T.gameObject.activeInHierarchy) continue;
                var to = Flat(m.T.position - feet);
                float mobBody = Mathf.Max(m.Body, m.Kind == VaelMoraMobKind.SentinelaEliteDeAnu ? 1f : 0f);
                if (to.magnitude > reach + mobBody) continue;
                if (to.sqrMagnitude > 0.01f && Vector3.Angle(fwd, to) > _curHalfAngle) continue;
                ApplySurfaceHeroStrikeOnMob(m, _curPower, heavy, heavy, strikeElem, LastCastSkillId, StatusEffectType.None);
                hitAny = true;
                if (isRangedWeapon) break; // ataque básico à distância acerta o primeiro inimigo na linha de tiro
            }
            // Gigante Árvore (o corpo é o alvo) — alcance generoso cobrindo o tronco + qualquer golpe quebra a trégua
            if (World.GiantTree != null && !Tree.IsResolved && Vector3.Distance(Flat(feet), Flat(World.GiantTree.position)) <= reach + AncestralTreeBodyRadius + 1.8f)
            {
                if (ApplyHeroDamageToBoss(VmBossTargetKind.AncestralTree, 0, _curPower, heavy, heavy, strikeElem, isRanged: reach >= 6f, reachMeters: reach) > 0)
                    hitAny = true;
            }
            if (StrikeTreeBoss(feet, reach)) hitAny = true;
            // Serpente Cósmica: HP compartilhado nas 3 cabeças (escamas ×0,4; cabeça do meio abaixada ×1/×2)
            if (World.SerpentRoot != null && !SerpentFight.IsResolved)
            {
                var rig = World.SerpentRoot.GetComponent<VaelMoraSerpentRig>();
                bool near = Vector3.Distance(Flat(feet), Flat(SerpentFrontAltarAimPoint())) <= reach + 6.0f;
                for (int i = 0; i < 3 && rig != null && !near; i++)
                    if (rig.Heads[i] != null && Vector3.Distance(rig.Heads[i].position, feet + Vector3.up) <= reach + 5.5f) near = true;
                if (near && SerpentFight.Phase == GuardianPhase.Adormecido) { SerpentFight.BeginFight(false); _hud.Banner(Ui("vaelmora.ui.serpent_fight"), 2.5f); }
                if (SerpentFight.Phase == GuardianPhase.Combate && SerpentCombat == null) BeginSerpentCombat(feet);
                if (StrikeSerpentCombat(feet, reach, HeroHitOnElement(VaelMoraCombatRules.SerpentLevel, VaelMoraCombatRules.SerpentHeadDef, strikeElem, RelativeArc.Front, 1f, _curPower))) hitAny = true;
            }
            ResolveArenaStrike(feet, heavy, reach, ref hitAny);
            // Coletor Dourado (Jackpot): golpe básico corpo a corpo/à distância e skills legadas (guardiões/arena/abismo)
            // acertam-no dentro do alcance real e do ângulo do golpe, com o mesmo poder do golpe.
            if (TryDamageJackpotFromHero(j =>
                {
                    Vector3 to = Flat(j.WorldPosition - feet);
                    float d = to.magnitude;
                    if (d > reach + JackpotBodyRadius) return false;
                    return !(to.sqrMagnitude > 0.01f && Vector3.Angle(fwd, to) > _curHalfAngle);
                }, _curPower, heavy))
                hitAny = true;
            if (hitAny) _audio?.Play(_audio.Impact, heavy ? 0.9f : 0.6f, heavy ? 0.8f : 1f);
        }

        // ===== Coletor Dourado (Jackpot) em Vael Mora =====
        private const float JackpotBodyRadius = PlanetDiscover.Core.Monsters.JackpotGoblinRules.CollisionRadiusMeters;

        private PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor FindJackpotInThisScene()
        {
            var j = PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor.ActiveInScene(gameObject.scene);
            return j != null && j.IsTargetable ? j : null;
        }

        /// <summary>Aplica ao Jackpot o dano de um golpe do herói (mesma fórmula dos mobs) se <paramref name="inShape"/> aceitar a posição dele.</summary>
        private bool TryDamageJackpotFromHero(System.Func<PlanetDiscover.Presentation.Monsters.JackpotGoblinRuntimeActor, bool> inShape, float power, bool heavy)
        {
            var j = FindJackpotInThisScene();
            if (j == null || _hero == null || Mode == VmMode.Dead) return false;
            if (inShape != null && !inShape(j)) return false;
            Vector3 hp = _hero.position - Vector3.up * _heroFoot;
            if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(hp, j.WorldPosition, _hero, j.transform)) return false;
            int dmg = HeroHitOnElement(j.Level, Mathf.RoundToInt(j.Defense), ElementType.Physical, RelativeArc.Front, 1f, Mathf.Max(0.5f, power));
            bool crit = _lastHitWasCrit;
            int dealt = j.ApplyDamage(Mathf.Max(1, dmg), crit || heavy);
            if (dealt > 0)
                FloatingDamageNumberSystem.Spawn(j.WorldPosition + Vector3.up * (j.VisualHeightMeters + 0.35f), dealt,
                    heavy ? DamagePopupKind.Physical : DamagePopupKind.Physical, crit);
            return dealt > 0;
        }

        /// <summary>Ataque básico mirado em mob/boss (não passa por ResolveHeroStrikeSurface): acerta o Jackpot se ele estiver no alcance e no cone/linha da mira.</summary>
        private void TryDamageJackpotFromTargetedBasic(float strikeReach, bool ranged, float power, bool finisher)
        {
            if (_hero == null) return;
            Vector3 feet = _hero.position - Vector3.up * _heroFoot;
            Vector3 fwd = Flat(_hero.forward);
            if (fwd.sqrMagnitude < 0.001f) return;
            fwd.Normalize();
            float halfAngle = ranged ? 30f : 75f;
            TryDamageJackpotFromHero(j =>
            {
                Vector3 to = Flat(j.WorldPosition - feet);
                float d = to.magnitude;
                if (d > strikeReach + JackpotBodyRadius) return false;
                return !(to.sqrMagnitude > 0.01f && Vector3.Angle(fwd, to) > halfAngle);
            }, power, finisher);
        }

        /// <summary>Skill de área (em volta de si / no alvo / no chão).</summary>
        private void TryDamageJackpotInArea(Vector3 center, float radius, float power, bool heavy)
        {
            TryDamageJackpotFromHero(j => Vector3.Distance(Flat(center), Flat(j.WorldPosition)) <= radius + JackpotBodyRadius, power, heavy);
        }

        /// <summary>Skill em cone.</summary>
        private void TryDamageJackpotInCone(Vector3 origin, Vector3 dir, float range, float cosHalfAngle, float power, bool heavy)
        {
            TryDamageJackpotFromHero(j =>
            {
                Vector3 to = Flat(j.WorldPosition - origin);
                float d = to.magnitude;
                if (d > range + JackpotBodyRadius) return false;
                if (d <= JackpotBodyRadius) return true;
                return Vector3.Dot(Flat(dir).normalized, to / d) >= cosHalfAngle;
            }, power, heavy);
        }

        /// <summary>Skill em linha/feixe ou projétil (segmento com meia-largura).</summary>
        private void TryDamageJackpotAlongSegment(Vector3 a, Vector3 b, float halfWidth, float power, bool heavy)
        {
            TryDamageJackpotFromHero(j =>
            {
                Vector3 p = Flat(j.WorldPosition);
                Vector3 a2 = Flat(a), b2 = Flat(b);
                Vector3 ab = b2 - a2;
                float len2 = ab.sqrMagnitude;
                float t = len2 > 0.0001f ? Mathf.Clamp01(Vector3.Dot(p - a2, ab) / len2) : 0f;
                return Vector3.Distance(p, a2 + ab * t) <= halfWidth + JackpotBodyRadius;
            }, power, heavy);
        }

        private static float SegmentDistanceXZ(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 p2 = Flat(p), a2 = Flat(a), b2 = Flat(b);
            Vector3 ab = b2 - a2;
            float len2 = ab.sqrMagnitude;
            float t = len2 > 0.0001f ? Mathf.Clamp01(Vector3.Dot(p2 - a2, ab) / len2) : 0f;
            return Vector3.Distance(p2, a2 + ab * t);
        }

        /// <summary>Skill de alvo único / dash: acerta o Jackpot se ele for o alvo mais próximo do golpe (ou estiver junto do alvo).</summary>
        private void TryDamageJackpotSingleTarget(SurfaceMob target, float range, float power, bool heavy)
        {
            if (_hero == null) return;
            Vector3 feet = _hero.position - Vector3.up * _heroFoot;
            TryDamageJackpotFromHero(j =>
            {
                float dj = Vector3.Distance(Flat(feet), Flat(j.WorldPosition));
                if (dj > range + JackpotBodyRadius) return false;
                if (target == null || !target.Alive || target.T == null) return true;
                float dt2 = Vector3.Distance(Flat(feet), Flat(target.T.position));
                bool nearTarget = Vector3.Distance(Flat(target.T.position), Flat(j.WorldPosition)) <= 2.2f;
                return dj <= dt2 + 0.5f || nearTarget;
            }, power, heavy);
        }

        private SurfaceMob _lockedTarget;

        private Vector3 ResolveAttackAimPoint(float defaultDist)
        {
            if (_lockedTarget != null && _lockedTarget.Alive && _lockedTarget.T != null && _lockedTarget.T.gameObject.activeInHierarchy)
                return _lockedTarget.T.position + Vector3.up * (MobHeight(_lockedTarget.Kind) * 0.55f);
            if (_lockedBossKind != VmBossTargetKind.None && _hero != null
                && TryGetBossTargetInfo(_lockedBossKind, _lockedBossIndex, _hero.position - Vector3.up * _heroFoot, out _, out Vector3 bossAim, out _, out _, out _))
                return bossAim;
            if (_hero != null)
                return _hero.position + _hero.forward * defaultDist + Vector3.up * 1.0f;
            return Vector3.zero;
        }

        private void FaceNearestCombatTargetForAttack()
        {
            if (_hero == null || (Mode != VmMode.Surface && Mode != VmMode.Arena)) return;
            Vector3 feet = _hero.position - Vector3.up * _heroFoot;
            var weaponProfile = ResolveHeroBasicWeaponProfile();
            float autoFaceRadius = weaponProfile != null && weaponProfile.IsRanged
                ? Mathf.Min(weaponProfile.ReachMeters, KharDunWorldCombatController.AutoAttackMaxRangedAcquireMeters)
                : 4.5f;

            if (_lockedBossKind != VmBossTargetKind.None && TryGetBossTargetInfo(_lockedBossKind, _lockedBossIndex, feet, out Vector3 bPos, out _, out _, out _, out _))
            {
                var bDir = Flat(bPos - _hero.position);
                if (bDir.sqrMagnitude > 0.01f)
                    _hero.rotation = Quaternion.LookRotation(bDir.normalized, Vector3.up);
                return;
            }

            SurfaceMob aim = (_lockedTarget != null && _lockedTarget.Alive && _lockedTarget.T != null && _lockedTarget.T.gameObject.activeInHierarchy)
                ? _lockedTarget
                : null;
            if (aim != null && Vector3.Distance(Flat(_hero.position), Flat(aim.T.position)) > Mathf.Max(KharDunWorldCombatController.AutoAttackMaxRangedAcquireMeters, autoFaceRadius))
                aim = null;

            if (aim == null)
            {
                float bestD = autoFaceRadius;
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
                return;
            }

            if (FindAutoBossTarget(feet, Mathf.Max(9.0f, autoFaceRadius + 2.5f), out var bossKind, out int bossIdx, out _)
                && TryGetBossTargetInfo(bossKind, bossIdx, feet, out Vector3 autoBossPos, out _, out _, out _, out _))
            {
                var dir = Flat(autoBossPos - _hero.position);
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

        /// <summary>Retorna true se qualquer HUD dedicado de Boss de Vael-Mora estiver visível no topo da tela.</summary>
        public bool IsAnyVaelMoraBossHudVisible =>
            (_treeHud != null && _treeHud.Visible)
            || (_serpHud != null && _serpHud.Visible)
            || (_globHud != null && _globHud.Visible)
            || (Vael != null && Vael.Hud != null && Vael.Hud.Visible);

        /// <summary>Garante exclusividade mútua entre todos os HUDs de Boss de Vael-Mora (nunca dois títulos sobrepostos).</summary>
        private void HideOtherBossHuds(string activeBossId)
        {
            if (activeBossId != "tree" && _treeHud != null && _treeHud.Visible) _treeHud.Show(false);
            if (activeBossId != "serpent" && _serpHud != null && _serpHud.Visible) _serpHud.Show(false);
            if (activeBossId != "glob" && _globHud != null && _globHud.Visible) _globHud.Show(false);
            if (activeBossId != "vael" && Vael != null && Vael.Hud != null && Vael.Hud.Visible) Vael.Hud.SetVisible(false);
            if (_vmTargetHeader != null) _vmTargetHeader.Hide();
        }

        private void HideAllVaelMoraBossHuds() => HideOtherBossHuds(null);

        private void UpdateTargetHeaderHud(Vector3 feet)
        {
            if (_vmTargetHeader == null) return;
            if (IsAnyVaelMoraBossHudVisible)
            {
                _vmTargetHeader.Hide();
                return;
            }

            float maxTether = _explicitClickedTarget ? 75f : 48f;
            if (_lockedTarget != null && (!_lockedTarget.Alive || _lockedTarget.T == null || !_lockedTarget.T.gameObject.activeInHierarchy || Vector3.Distance(Flat(feet), Flat(_lockedTarget.T.position)) > maxTether))
            {
                _lockedTarget = null;
                _explicitClickedTarget = false;
            }

            // Prioridade idêntica ao padrão AAA (Khar-Dûn + Vael-Mora): alvo travado → mouse → engajado mais próximo → recém-atingido
            int lockedIdx = -1;
            int hoveredIdx = -1;
            int nearestEngagedIdx = -1;
            float bestEngagedD = 36f;
            int nearestDamagedIdx = -1;
            float bestDamagedD = 36f;
            for (int i = 0; i < SurfaceMobs.Count; i++)
            {
                var m = SurfaceMobs[i];
                if (m == null || !m.Alive || m.T == null || !m.T.gameObject.activeInHierarchy) continue;
                if (m == _lockedTarget) lockedIdx = i;
                if (m == _hoveredMob) hoveredIdx = i;
                float d = Vector3.Distance(Flat(feet), Flat(m.T.position));
                if (m.Aggro && d < bestEngagedD) { bestEngagedD = d; nearestEngagedIdx = i; }
                if (m.ShowBarTimer > 0f && d < bestDamagedD) { bestDamagedD = d; nearestDamagedIdx = i; }
            }

            int pick = EnemyCombatBarRules.SelectPriorityTargetIndex(lockedIdx, hoveredIdx, nearestEngagedIdx, nearestDamagedIdx);
            SurfaceMob shown = pick >= 0 ? SurfaceMobs[pick] : null;

            if (shown == null)
            {
                _vmTargetHeader.Hide();
                return;
            }

            string name = LocalizationCatalog.T(shown.Def.NamePt, shown.Def.NameEn, Lang);
            int effLv = EffectiveMobLevel(shown);
            int maxHp = Mathf.Max(1, MobMaxHp(shown));
            if (shown.Hp > maxHp) shown.Hp = maxHp;
            float dist = Vector3.Distance(Flat(feet), Flat(shown.T.position));

            // Alvo do Alvo (Target-of-Target): mostra Valerius ou Aurelia somente se estiverem ATIVOS na formação, senão o Herói
            var valUnit = IsValeriusActiveInParty ? ValeriusUnit : null;
            var aurUnitTot = IsAureliaActiveInParty ? AureliaUnit : null;
            CombatUnitState partnerAggro = (valUnit != null && !valUnit.IsDowned) ? valUnit : ((aurUnitTot != null && !aurUnitTot.IsDowned) ? aurUnitTot : null);
            bool partnerHoldsAggro = shown.LastAttackerIsPartner && partnerAggro != null;
            string aggroLabel = partnerHoldsAggro ? partnerAggro.Name : HeroName;
            int aggroLv = partnerHoldsAggro ? partnerAggro.Level : HeroLevel;
            float aggroHpPct = partnerHoldsAggro
                ? (partnerAggro.MaxHp > 0 ? Mathf.Clamp01((float)partnerAggro.CurrentHp / partnerAggro.MaxHp) : 1f)
                : (HeroMaxHp > 0f ? Mathf.Clamp01(_heroHp / HeroMaxHp) : 1f);

            bool showCast = shown.Telegraph && !string.IsNullOrEmpty(shown.ActiveSkillName) && shown.Timer > 0.01f && shown.ActiveSkillDuration > 0.05f;
            _vmTargetHeader.RefreshForWorldTarget(
                shown.Id ?? shown.Kind.ToString(),
                name,
                effLv,
                Mathf.Clamp(shown.Hp, 0, maxHp),
                maxHp,
                dist,
                shown.Def.IsElite,
                aggroLabel,
                aggroLv,
                aggroHpPct,
                shown.Statuses,
                showCast ? shown.ActiveSkillName : null,
                showCast ? shown.Timer : 0f,
                showCast ? shown.ActiveSkillDuration : 0f,
                showCast ? shown.ActiveSkillIconPath : null,
                showCast ? (Color?)shown.ActiveSkillColor : null,
                Lang == GameLanguage.EN);
        }

        private void DamageMob(SurfaceMob m, int dmg, bool heavy, Vector3 from)
            => DamageMobDetailed(m, dmg, heavy, heavy, heavy ? ElementType.Cosmic : ElementType.Physical, from, _lastHitWasCrit, fromPartner: false);

        private void DamageMobDetailed(SurfaceMob m, int dmg, bool heavy, bool isSkill, ElementType element, Vector3 from, bool isCrit, bool fromPartner, CombatUnitState attacker = null, RelativeArc? attackArc = null)
        {
            if (m == null || !m.Alive) return;
            m.Hp -= dmg;
            m.ShowBarTimer = 6.0f;
            if (!fromPartner) _lockedTarget = m;

            if (m.T != null)
            {
                Vector3 ep = m.T.position;
                var resolvedArc = attackArc ?? TacticalTerrainRules.ComputeArc(from.x, from.z, ep.x, ep.z, m.T.eulerAngles.y);
                Vector3 popPos = ep + Vector3.up * Mathf.Clamp(MobHeight(m.Kind) + 0.25f, 1.4f, 3.5f);
                var kind = FloatingDamageNumberSystem.ResolveKindFromHit(null, element);
                FloatingDamageNumberSystem.Spawn(popPos, Mathf.Max(1, dmg), kind, isCrit, attackArc: resolvedArc);

                // Impacto visceral + flash + hit-stop + knockback (idênticos a KharDunWorldCombatController.PerformHeroStrike)
                if (Application.isPlaying)
                {
                    string mobSpecies = "vaelmora_" + m.Kind.ToString().ToLowerInvariant();
                    string mobName = m.Def != null ? m.Def.NamePt : m.Kind.ToString();
                    var mobArch = EnemyBloodFluidRules.ClassifyEnemy(mobSpecies, mobName, m.Kind.ToString());
                    VisceralCombatImpactController.PlayStaggeredHitSequence(
                        ep + Vector3.up * 0.8f, from, element, isCrit,
                        spawnBlood: m.Def == null || !m.Def.IsElite,
                        intensity: isSkill ? 1.25f : (heavy ? 1.15f : 1.0f),
                        allowHitStop: false,
                        bloodArchetype: mobArch);
                    if (m.Hp > 0)
                    {
                        EnemyBloodFluidVfxController.EnsureForScene(gameObject.scene).TriggerHitFluidSpray(
                            ep, MobHeight(m.Kind), mobSpecies, mobName, ep - from, isCrit,
                            targetKey: Unity67IdCompat.LegacyInstanceId(m.T),
                            groundYSampler: (pt, defY) => { float gy = ProbeGround(pt + Vector3.up * 2.5f, out bool hit); return hit ? gy : defY; },
                            assetHint: m.Kind.ToString());
                    }
                    TargetHitFlash.Flash(m.T, isCrit ? TargetHitFlash.EnemyCritColor : TargetHitFlash.EnemyHitColor, isCrit || heavy ? 0.12f : 0.09f);
                    if (!fromPartner)
                    {
                        float stop = isCrit ? 0.070f : (heavy || isSkill ? 0.055f : 0.040f);
                        HD2DCameraRig.TriggerGlobalHitStop(stop);
                    }
                    if (heavy || isCrit || isSkill)
                    {
                        SkillWorldVfx.Impact(
                            ep + Vector3.up * 0.9f, ep.y,
                            isCrit ? new Color(1.0f, 0.85f, 0.25f) : new Color(0.45f, 0.90f, 1.0f),
                            Color.white, isCrit ? 1.15f : 0.85f, 1.2f);
                    }
                }

                if (m.Hp > 0)
                {
                    float push = (heavy ? 0.50f : 0.22f) + (isCrit ? 0.15f : 0f) + (isSkill ? 0.18f : 0f);
                    if (m.Def != null && m.Def.IsElite) push *= 0.45f;
                    Vector3 away = Flat(ep - from);
                    if (away.sqrMagnitude > 0.0001f) m.Knockback += away.normalized * push;
                }
            }
            if (!fromPartner || _lockedTarget == m)
                _vmTargetHeader?.TriggerHitFeedback(dmg, isCrit);

            if (m.Hp <= 0) KillMob(m, fromPartner ? attacker : null);
            else { m.Rig?.PlayHit(); m.CustomAnim?.PlayHit(); }
        }

        private void KillMob(SurfaceMob m, CombatUnitState killer = null)
        {
            m.Alive = false; m.Telegraph = false; m.BrotoFusing = false; m.DashT = 0f; m.ShowBarTimer = 0f; m.ActiveSkillName = null; m.Statuses.Clear();
            if (_lockedTarget == m)
            {
                _lockedTarget = null;
                _queuedSkillSlot = -1;
                _bufferedAttack = false;
                _autoRetargetSeconds = AutoCombatRules.RetargetWindowSeconds;
            }
            if (_hoveredMob == m) _hoveredMob = null;
            if (m.Label != null) m.Label.text = "";
            if (m.T != null && Application.isPlaying)
            {
                string mobSpecies = "vaelmora_" + m.Kind.ToString().ToLowerInvariant();
                string mobName = m.Def != null ? m.Def.NamePt : m.Kind.ToString();
                Vector3 hitDir = _hero != null ? (m.T.position - _hero.position) : Vector3.forward;
                EnemyBloodFluidVfxController.EnsureForScene(gameObject.scene).TriggerDeathFluidExplosion(
                    m.T.position,
                    MobHeight(m.Kind),
                    mobSpecies,
                    mobName,
                    isBoss: false,
                    isElite: m.Def != null && m.Def.IsElite,
                    hitDirection: hitDir,
                    groundYSampler: (pt, defY) => { float gy = ProbeGround(pt + Vector3.up * 2.5f, out bool hit); return hit ? gy : defY; },
                    assetHint: m.Kind.ToString());
            }
            if (m.Rig != null && m.T.gameObject.activeInHierarchy) { m.Rig.enabled = true; m.Rig.PlayDeath(); m.DeathT = VaelMoraMobRig.DeathSeconds; }
            else if (m.CustomAnim != null && m.T.gameObject.activeInHierarchy) { m.CustomAnim.enabled = true; m.CustomAnim.Frozen = false; m.CustomAnim.PlayDeath(); m.DeathT = m.CustomAnim.DeathDurationSeconds; }
            else m.T.gameObject.SetActive(false);

            GrantVaelMoraMobKillRewards(m, killer);
        }

        private void GrantVaelMoraMobKillRewards(SurfaceMob m, CombatUnitState killer = null)
        {
            if (Session == null || m == null || m.Def == null) return;
            var squad = Session.PlayerSquad;
            if (squad == null || squad.Count == 0) return;

            int mobLv = EffectiveMobLevel(m);
            var rank = m.Def.IsElite ? PlanetDiscover.Core.Monsters.MonsterCombatRank.General : PlanetDiscover.Core.Monsters.MonsterCombatRank.Soldier;
            string speciesId = "vaelmora_" + m.Kind.ToString().ToLowerInvariant();
            Vector3 mobPos = m.T != null ? m.T.position : (_hero != null ? _hero.position : Vector3.zero);

            int playerLevel = LevelGapRewardPolicy.ResolvePlayerLevel(_heroUnit ?? squad[0]);
            bool grantsRewards = LevelGapRewardPolicy.GrantsKillRewards(playerLevel, mobLv, isBoss: false, rank);
            int xp = 0;
            int heroLevelBefore = _heroUnit != null ? _heroUnit.Level : HeroLevel;
            int levelsGainedTotal = 0;

            if (grantsRewards)
            {
                var enemySnap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(mobLv, rank);
                xp = enemySnap.XpReward;
                int jp = enemySnap.JobPointsReward;
                int gold = enemySnap.SovereignsReward;

                CombatUnitState primarySpilloverUnit = null;
                if (killer != null && killer.IsPlayerTeam && killer.IsAlive && squad.Contains(killer))
                    primarySpilloverUnit = killer;
                else if (_heroUnit != null && _heroUnit.IsAlive && squad.Contains(_heroUnit))
                    primarySpilloverUnit = _heroUnit;

                bool spilloverApplied = false;
                if (Application.isPlaying && xp > 0)
                    PlanetDiscover.Presentation.UI.XpGainPopupController.NotifyKillWorldPosition(mobPos + Vector3.up * Mathf.Min(MobHeight(m.Kind) + 0.35f, 3.2f));
                for (int i = 0; i < squad.Count; i++)
                {
                    var member = squad[i];
                    if (member == null || !member.IsAlive) continue;
                    bool grantSpillover = !spilloverApplied && (primarySpilloverUnit == null || ReferenceEquals(member, primarySpilloverUnit));
                    if (grantSpillover) spilloverApplied = true;
                    var res = ExperienceSystem.AwardExperience(member, xp, jp, grantSpillover ? squad : null);
                    if (i == 0) levelsGainedTotal = res.levelsGained;
                }

                var wpnXpRes = Session.AwardCombatKillWeaponMasteryXp(xp);
                if (wpnXpRes != null && (wpnXpRes.WeaponLeveledUp || wpnXpRes.MasteryLeveledUp))
                {
                    string kindName = PlanetDiscover.Core.Items.BlacksmithEnchantAndDismantleSystem.GetWeaponKindDisplayName(wpnXpRes.WeaponKind);
                    _hud?.Toast($"✦ {wpnXpRes.WeaponName} +{wpnXpRes.NewWeaponLevel}! Maestria {kindName}: Nv. {wpnXpRes.NewMasteryLevel}/17", 3.2f);
                    if (_heroUnit != null) OnModalUnitEquipmentChanged(_heroUnit);
                }

                if (rank == PlanetDiscover.Core.Monsters.MonsterCombatRank.General)
                {
                    float dustMult = _heroUnit != null ? _heroUnit.PotionCrystalDustMultiplier : 1.0f;
                    int crystalDust = System.Math.Max(1, Mathf.RoundToInt(enemySnap.CrystalDustReward * dustMult));
                    Session.CrystalDust += crystalDust;
                    if (Application.isPlaying)
                    {
                        FloatingDamageNumberSystem.SpawnDiscreetNotice(
                            mobPos + Vector3.up * Mathf.Min(MobHeight(m.Kind) + 0.55f, 3.6f),
                            $"+{crystalDust} Pó de Estrela");
                    }
                }

                // Todo personagem que mata gera drop: a Sorte é a de quem matou (Valerius, Aurelia...), senão a do herói.
                var drops = PlanetDiscover.Core.Monsters.KillDropRules.Roll(speciesId, Session.LootRng ?? Session.Rng, killer, _heroUnit, mobLv, rank);
                if ((drops == null || drops.Count == 0) && Random.value < (m.Def.IsElite ? 0.65f : 0.24f))
                {
                    if (drops == null) drops = new List<PlanetDiscover.Core.Monsters.RolledDropResult>(1);
                    string dropId = Random.value < 0.65f ? "pot_heal_t2" : "pot_mana";
                    var dDef = ItemCatalog.Get(dropId);
                    drops.Add(new PlanetDiscover.Core.Monsters.RolledDropResult
                    {
                        ItemId = dropId,
                        Quantity = 1,
                        RarityTier = dDef != null ? dDef.RarityTier : EquipmentRarityTier.Normal
                    });
                }

                // Apenas XP (e Pó de Estrela de Elite) vai direto! Pilha 3D de SOB e itens 3D caem fisicamente no chão.
                var lootMgr = WorldLootDropManager.EnsureForScene(gameObject.scene);
                lootMgr.SpawnMonsterLootDrops(
                    mobPos,
                    gold,
                    drops,
                    groundYSampler: (pt, defY) =>
                    {
                        float gy = ProbeGround(pt + Vector3.up * 2.5f, out bool hit);
                        return hit ? gy : defY;
                    });
            }
            else if (Application.isPlaying)
            {
                FloatingDamageNumberSystem.SpawnDiscreetNotice(
                    mobPos + Vector3.up * Mathf.Min(MobHeight(m.Kind) + 0.35f, 3.4f),
                    LevelGapRewardPolicy.NoRewardFloatingText);
            }

            if (Session.Bestiary != null)
                Session.Bestiary.RecordKill(speciesId, 1);
            Session.NotifyWorldEnemyDefeated(1, isBoss: m.Def.IsElite);

            // No abate, apenas XP entra imediatamente no feed; SOB e itens entram ao serem coletados do chão!
            if (xp > 0) PlanetDiscover.Presentation.UI.LootFeedOverlay.PresentKill(null, xp, 0);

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
                {
                    _mobUnits.Clear();
                    for (int i = 0; i < SurfaceMobs.Count; i++)
                    {
                        var sm = SurfaceMobs[i];
                        if (sm != null && sm.Alive && !sm.Aggro)
                            sm.Hp = MobMaxHp(sm);
                    }
                }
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

        // ================================================================ Árvore Ancestral

        public const string TreeArrivalVideoSeenId = "video_tree_arrival_seen";
        private bool _treeArrivalVideoPlaying;

        /// <summary>1º contato com a Árvore Ancestral: vídeo de chegada (Video_Tree_Apresentacao) uma única vez, depois o diálogo de sempre.</summary>
        private void InteractTree()
        {
            if (Tree.IsResolved) return;
            if (_treeArrivalVideoPlaying) return;
            if (Application.isPlaying && Tree.Phase == GuardianPhase.Adormecido && Progress != null
                && !Progress.SeenDialogueIds.Contains(TreeArrivalVideoSeenId) && BossVideoHook.Exists(BossVideoHook.TreeArrival)
                && !BossVideoBlocking && !CutsceneVideoOverlayController.AnyPlaying)
            {
                Progress.SeenDialogueIds.Add(TreeArrivalVideoSeenId);
                SaveVaelMoraProgressToSession();
                _treeArrivalVideoPlaying = true;
                PlayBossVideo(BossVideoHook.TreeArrival, LocalizationCatalog.T("ÁRVORE ANCESTRAL", "ANCESTRAL TREE", Lang), null,
                    () => { _treeArrivalVideoPlaying = false; InteractTreeDialogue(); });
                return;
            }
            InteractTreeDialogue();
        }

        private void InteractTreeDialogue()
        {
            if (Tree.IsResolved) return;
            if (Tree.Phase == GuardianPhase.Adormecido)
            {
                bool neg = Tree.Approach(Progress.HasCristalDaGeneseViva);
                if (neg)
                {
                    // Primeiro contato oficial: VO_Arvore_01_Abertura -> VO_Arvore_02_Centelha -> escolha VO_Arvore_03_Escolha
                    PlayLines(
                        VaelMoraDialogueCatalog.Cena3ArvoreAberturaLines,
                        OpenTreeChoice,
                        VaelMoraDialogueCatalog.Cena3GiganteArvore.Stage(Lang, HeroName));
                }
                else
                {
                    var hostileLines = new List<VaelMoraLine>
                    {
                        VaelMoraDialogueCatalog.Cena3ArvoreAberturaLines[0],
                        VaelMoraDialogueCatalog.Cena3ArvoreCombateInicioLine
                    };
                    PlayLines(hostileLines, () => { _hud.Banner(Ui("vaelmora.ui.tree_no_crystal"), 3f); });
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
                World.AcidPocketRenderers[it.Index].sharedMaterial = RealisticWaterSurfaceLibrary.LoadUnifiedShader() != null
                    ? RealisticWaterSurfaceLibrary.CreateWaterMaterial(RealisticWaterPreset.RiverCrystalBlue, "VM_PocketCleanWater", useUvEdgeFallback: true)
                    : VaelMoraVisuals.Lit("pocket_clean", new Color(0.3f, 0.7f, 0.9f), 0.9f, 0f, new Color(0.2f, 0.6f, 1f));
                _hud.SetProgress(-1f, null);
                _hud.Toast(Tree.AllPocketsPurified ? Ui("vaelmora.ui.tree_return") : string.Format(Ui("vaelmora.ui.tree_pockets_left"), GiantTreeEncounter.PocketCount - Tree.PocketsPurified), 3f);
                _audio.Play(_audio.Chime, 0.6f);
            }
        }

        private void OnTreeResolved()
        {
            if (!Tree.CommitTo(Progress)) return;
            bool wonByCombat = Tree.Outcome == GuardianOutcome.VencidoEmCombate;
            if (wonByCombat)
            {
                if (Application.isPlaying && World != null && World.GiantTree != null)
                {
                    EnemyBloodFluidVfxController.EnsureForScene(gameObject.scene).TriggerDeathFluidExplosionByArchetype(
                        World.GiantTree.position, 6.2f, EnemyBloodArchetype.CrystalAndAlien,
                        isBoss: true, isElite: true,
                        hitDirection: _hero != null ? (World.GiantTree.position - _hero.position) : Vector3.forward,
                        groundYSampler: (pt, defY) => { float gy = ProbeGround(pt + Vector3.up * 3f, out bool hit); return hit ? gy : defY; });
                }
                if (TreeModel != null) TreeModel.PlayDeath();
                else if (World.GiantTree != null) World.GiantTree.rotation = Quaternion.Euler(0f, World.GiantTree.eulerAngles.y, 12f); // fallback procedural
            }
            EndTreeFight();
            SaveVaelMoraProgressToSession();
            RefreshWorldFromProgress();
            if (wonByCombat)
            {
                PlayLines(VaelMoraDialogueCatalog.Cena3ArvoreDerrotaLines, () => _hud.Banner(Ui("vaelmora.ui.key1"), 3f));
            }
            else
            {
                _hud.Banner(Ui("vaelmora.ui.key1"), 3f);
            }
        }

        private void TickGuardiansSurface(float dt, Vector3 feet)
        {
            EnsureGiantTreeBossModelWired();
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
            Progress.SeenDialogueIds.Add(VaelMoraDialogueCatalog.Cena4Serpente.Id);
            PlayLines(
                VaelMoraDialogueCatalog.BuildCena4SerpenteOpeningLines(IsAureliaInParty),
                StartTribunal,
                VaelMoraDialogueCatalog.Cena4Serpente.Stage(Lang, HeroName));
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
                    if (!UIInputBlocker.AreGameplayKeysBlocked)
                    {
                        for (int i = 0; i < opts.Count && i < OptionKeys.Length; i++)
                            if (GameInputBindings.WasPressed(OptionKeys[i])) { Tribunal.Answer(opts[i].Id); _fakeStrikeGuard = 0.15f; break; }
                    }
                    break;
                }
                case TribunalPhase.FalsoBote:
                {
                    _fakeStrikeGuard -= dt;
                    // bote da Cabeça Central para a centímetros do [Portador]
                    float k = 1f - Tribunal.FakeStrikeRemaining / SerpentTribunal.FakeStrikeSeconds;
                    var stop = _hero.position + _hero.forward * 1.6f + Vector3.up * 1.8f;
                    rig.SetPose((int)SerpentHead.Presente, k < 0.25f ? VaelMoraSerpentRig.HeadPose.SlamWindup : VaelMoraSerpentRig.HeadPose.Slam, stop);
                    _hud.ShowDialogue(HeadName(SerpentHead.Presente), "", Ui("vaelmora.ui.fake_strike"), null, Tribunal.FakeStrikeRemaining / SerpentTribunal.FakeStrikeSeconds);
                    if (_fakeStrikeGuard <= 0f && !UIInputBlocker.AreGameplayKeysBlocked && AnyHostileInput()) Tribunal.ReportHostileInput();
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
                    string failDetail = FailReasonText(Tribunal.FailReason);
                    for (int i = 0; i < 3; i++) rig.SetPose(i, VaelMoraSerpentRig.HeadPose.Idle, rig.RestPosition(i));
                    PlayLines(VaelMoraDialogueCatalog.Cena4SerpenteMentiraCombateLines, () =>
                    {
                        _hud.Banner(Ui("vaelmora.ui.tribunal_fail") + (string.IsNullOrEmpty(failDetail) ? "" : "\n" + failDetail), 3.5f);
                        SerpentFight.BeginFight(true);
                        if (!Progress.SeenDialogueIds.Contains(SerpentIntroVideoSeenId) && BossVideoHook.Exists(BossVideoHook.SerpentIntro))
                        {
                            Progress.SeenDialogueIds.Add(SerpentIntroVideoSeenId);
                            PlayBossVideo(BossVideoHook.SerpentIntro, LocalizationCatalog.T("SERPENTE CÓSMICA", "COSMIC SERPENT", Lang), () => { if (SerpentCombat == null) BeginSerpentCombat(DebugHeroFeet); }, null);
                        }
                        else if (SerpentCombat == null)
                        {
                            BeginSerpentCombat(DebugHeroFeet);
                        }
                    });
                    break;
            }
        }

        private static bool AnyHostileInput() =>
            GameInputBindings.WasPressed(GameInputAction.Attack) || GameInputBindings.WasPressed(GameInputAction.SprintDodge) ||
            GameInputBindings.WasPressed(GameInputAction.Skill1) || GameInputBindings.WasPressed(GameInputAction.Skill2) ||
            GameInputBindings.WasPressed(GameInputAction.Skill3) || GameInputBindings.WasPressed(GameInputAction.Skill4) ||
            GameInputBindings.WasPressed(GameInputAction.SurfaceDodge) || GameInputBindings.WasPressed(GameInputAction.WeaponCombo);

        private string HeadName(SerpentHead h) => h == SerpentHead.Passado ? LocalizationCatalog.T("Cabeça Esquerda", "Left Head", Lang)
            : h == SerpentHead.Presente ? LocalizationCatalog.T("Cabeça Central", "Central Head", Lang) : LocalizationCatalog.T("Cabeça Direita", "Right Head", Lang);

        private string FailReasonText(TribunalFailReason r) => Ui("vaelmora.ui.fail." + r.ToString().ToLowerInvariant());

        private void OnSerpentResolved()
        {
            if (!SerpentFight.CommitTo(Progress)) return;
            Progress.Grant(VaelMoraIds.PeleDeNevoaBuffId);
            bool wonByCombat = SerpentFight.Outcome == GuardianOutcome.VencidoEmCombate;
            _hud.RadialFlash(new Color(0.6f, 0.5f, 1f), 0.5f);
            foreach (var fx in _serpentFx) if (fx != null) fx.SetActive(false);
            var rig = World.SerpentRoot.GetComponent<VaelMoraSerpentRig>();
            for (int i = 0; i < 3; i++)
                rig.SetPose(i, wonByCombat ? VaelMoraSerpentRig.HeadPose.Down : VaelMoraSerpentRig.HeadPose.Idle,
                    wonByCombat ? HeadGround(i, VaelMoraVisuals.W(VaelMoraLayout.SerpentAltar)) : rig.RestPosition(i));
            SaveVaelMoraProgressToSession();
            RefreshWorldFromProgress();
            if (wonByCombat)
            {
                PlayLines(VaelMoraDialogueCatalog.Cena4SerpenteDerrotaLines, () => _hud.Banner(Ui("vaelmora.ui.key2_immunity"), 4f));
            }
            else
            {
                _hud.Banner(Ui("vaelmora.ui.key2_immunity"), 4f);
            }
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
            if (Progress != null && !Progress.GateArrivalDialogueSeen && Progress.KeysOwned == 0)
            {
                TriggerGateArrivalDialogue();
                return;
            }
            foreach (VaelMoraGuardian g in new[] { VaelMoraGuardian.GiganteArvore, VaelMoraGuardian.SerpenteTresCabecas, VaelMoraGuardian.SlimeCosmico })
            {
                if (Progress.TryInsertKey(g))
                {
                    _audio.Play(_audio.Chime);
                    SaveVaelMoraProgressToSession();
                    RefreshWorldFromProgress();
                    if (Progress.TryOpenGate())
                    {
                        SaveVaelMoraProgressToSession();
                        PlayScene(VaelMoraDialogueCatalog.Cena6Portao, false, () => { RefreshWorldFromProgress(); _hud.Banner(Ui("vaelmora.ui.gate_opened"), 3f); });
                    }
                    return;
                }
            }
            if (Progress != null && !Progress.GateOpened)
            {
                _hud?.Toast(string.Format(Ui("vaelmora.ui.gate_sealed_toast"), Progress.KeysOwned), 4.2f);
            }
        }

        private void EnterGate()
        {
            if (!Progress.GateOpened) return;
            Progress.EnteredCrystalGuardianArena = true;
            SaveVaelMoraProgressToSession();
            World.GuardianArenaRoot.gameObject.SetActive(true);
            var c = World.GuardianArenaCenter;
            var entry = ArenaEntryLocal; // com a arte: vestíbulo fora da câmara (checkpoint), nunca no chão da luta
            _hero.position = c + entry + new Vector3(0f, _heroFoot, 0f);
            if (IsAureliaActiveInParty && _aurelia != null) { _aurelia.position = c + entry + new Vector3(-2.5f, _aurFoot, -2f); PlaceOnGround(_aurelia, _aurFoot); }
            if (IsValeriusActiveInParty && _valerius != null) { _valerius.position = c + entry + new Vector3(2.5f, _valFoot, -2f); PlaceOnGround(_valerius, _valFoot); }
            _hero.rotation = Quaternion.identity; _heroVel = Vector3.zero; _vy = 0f; _valVy = 0f; _aurVy = 0f; _camYaw = 0f; _clickMoveGoal = null;
            _respawn = _hero.position;
            Mode = VmMode.Arena;
            _petController?.NotifyHeroTeleported();
            UpdatePetCompanion(0f, visible: true);
            SnapSurfaceCameraToHero();
            SetArenaAtmosphere(true);
            var mods = Progress.BuildCrystalGuardianModifiers();
            BeginArenaFight(mods);
            var lines = new List<string>();
            if (mods.LivingRootCoverAndHealPulses) lines.Add(Ui("vaelmora.ui.mod_roots"));
            if (mods.RingTemporalCooldownMultiplier < 1f) lines.Add(Ui("vaelmora.ui.mod_ring"));
            if (mods.PeriodicAcidWaveDissolvesShield) lines.Add(Ui("vaelmora.ui.mod_acid_wave"));
            foreach (var d in mods.CombatDropItemIds) lines.Add("+ " + d);
            _hud.Banner(Progress.VaelDefeated ? Ui("vaelmora.ui.chapter2_complete") : Ui("vaelmora.ui.crystal_guardian"), 4f);
            if (!Progress.VaelDefeated && lines.Count > 0) _hud.Toast(string.Join("  •  ", lines), 8f);
        }
    }
}
