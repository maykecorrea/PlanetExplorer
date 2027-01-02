using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Mobs comuns da fase 3 + Aracnídeos da Grande Caverna da Serpente (rig por script <see cref="VaelMoraMobRig"/>):
    /// visual pelo slot (arte final / FBX rigged → procedural), ronda por waypoints, comportamentos do Slime Bruto / Atirador / Rápido,
    /// Guardião de Cristal, Aracnídeo Ósseo (Salto Ósseo + Teia Venenosa) e Matriarca Abissal (Erupção de Espinhos + Rajada de Ácido),
    /// com barra de conjuração UI-UX, telegraphs de chão, poças/teias persistentes, espinhos 3D e morte animada.
    /// </summary>
    public sealed partial class VaelMoraSceneRuntimeController
    {
        public const float MobRigCullDistance = 90f;
        public const float BrutoSlamTelegraph = 0.8f, BrutoSlamRadius = 4f, BrutoSlamCooldown = 2.4f;
        public const float AtiradorTelegraph = 0.7f, AtiradorMinRange = 6.5f, AtiradorMaxRange = 13f, AtiradorCooldown = 2.6f, AtiradorShotSpeed = 15f;
        public const float RapidoTelegraph = 0.35f, RapidoDashSpeed = 12f, RapidoDashTime = 0.4f, RapidoDashCooldown = 2.2f;
        public const float GuardiaoTelegraph = 0.55f, GuardiaoReach = 4.1f;

        // ---- Constantes das 4 habilidades dos Aracnídeos da Grande Caverna
        public const float OsseoPounceTelegraph = 0.65f, OsseoPounceSpeed = 15.5f, OsseoPounceDuration = 0.42f, OsseoPounceCooldown = 3.2f;
        public const float OsseoWebTelegraph = 0.75f, OsseoWebCooldown = 6.2f, OsseoWebRadius = 3.8f, OsseoWebDuration = 4.5f, OsseoWebSpeed = 14.5f;
        public const float VenenoSpikesTelegraph = 0.95f, VenenoSpikesCooldown = 5.0f, VenenoSpikesRadius = 5.8f;
        public const float VenenoBarrageTelegraph = 0.85f, VenenoBarrageCooldown = 5.8f, VenenoBarrageHalfAngleDeg = 22f, VenenoBarrageSpeed = 16.5f;
        public const float VenenoAcidPoolRadius = 2.7f, VenenoAcidPoolDuration = 4.2f;

        // ---- Caminhos Resources dos assets AAA 2D (ícones de skill UI-UX + decals VFX no chão)
        public const string CavernIconBonePounce = "Textures/UI/Abilities/Cavern/skill_cavern_bone_pounce";
        public const string CavernIconVenomWeb = "Textures/UI/Abilities/Cavern/skill_cavern_venom_web";
        public const string CavernIconBoneSpikes = "Textures/UI/Abilities/Cavern/skill_cavern_bone_spikes";
        public const string CavernIconVenomBarrage = "Textures/UI/Abilities/Cavern/skill_cavern_venom_barrage";
        public const string CavernVfxWebTrap = "Textures/VFX/Cavern/vfx_cavern_web_trap";
        public const string CavernVfxBoneNova = "Textures/VFX/Cavern/vfx_cavern_bone_nova";
        public const string CavernVfxAcidPool = "Textures/VFX/Cavern/vfx_cavern_acid_pool";

        private enum CavernHazardKind { None, WebTrap, AcidPool, VmAcidCrater }
        private enum TransientVfxAnimKind { GroundDecalExpand, EruptingSpikeRing, CrystalPrisonRing, SweepingCleaveWave, CrystalShardBurst }

        private sealed class MobShot
        {
            public Transform T;
            public Vector3 Vel;
            public float Life;
            public VaelMoraMobDef Def;
            public int DepthLevelBonus;
            public float DmgMul = 1.2f;
            public CavernHazardKind SpawnHazard = CavernHazardKind.None;
            public float HazardRadius = 2.7f;
            public float HazardDuration = 4.2f;
            public Vector3 TargetPos;
            public bool ExplodeAtTarget;
            // Extensões AAA Fase 2: arco parabólico balístico (Morteiro Ácido) + VFX/debuff de impacto
            public bool IsParabolic;
            public Vector3 StartPos;
            public float FlightElapsed;
            public float FlightDuration;
            public float ArcHeight;
            public float SplashRadius;
            public StatusEffectType ImpactStatus = StatusEffectType.None;
            public float ImpactStatusDuration;
            public string ToastPt;
            public string ToastEn;
            public string ImpactVfxPath;
            public Color ImpactColor = Color.white;
        }

        private sealed class CavernHazardZone
        {
            public CavernHazardKind Kind;
            public GameObject Go;
            public Material Mat;
            public Vector3 Pos;
            public float Radius;
            public float Remaining;
            public float Duration;
            public float TickTimer;
            public VaelMoraMobDef Def;
            public int DepthLevelBonus;
            public Color BaseTint;
        }

        private sealed class CavernTransientVfx
        {
            public GameObject Go;
            public Material Mat;
            public float Age;
            public float Duration;
            public float BaseScale;
            public float EndScale;
            public TransientVfxAnimKind AnimKind;
            public Vector3 BasePos;
            public Vector3 TravelDir;
            public float TravelDistance;
            public Color BaseTint;
        }

        private readonly List<MobShot> _mobShots = new List<MobShot>();
        private readonly List<CavernHazardZone> _cavernHazards = new List<CavernHazardZone>();
        private readonly List<CavernTransientVfx> _cavernVfx = new List<CavernTransientVfx>();

        private static readonly Dictionary<string, Material> _runtimeArachnidBaseMats = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Material> _runtimeArachnidGlowMats = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Texture2D> _cavernDecalTexCache = new Dictionary<string, Texture2D>();

        public static bool IsCavernArachnidMob(VaelMoraMobKind k) =>
            k == VaelMoraMobKind.AracnideoOsseo || k == VaelMoraMobKind.AracnideoVenenoCaverna;

        public static bool IsPhase3SurfaceMob(VaelMoraMobKind k) =>
            k == VaelMoraMobKind.SlimeBruto || k == VaelMoraMobKind.SlimeAtirador || k == VaelMoraMobKind.SlimeRapido
            || k == VaelMoraMobKind.GuardiaoCristalBosque || IsCavernArachnidMob(k);

        /// <summary>Visual do mob: prefab/FBX do slot (arte final com rig) ou procedural. Ajusta a altura e devolve o rig, se houver.</summary>
        public static GameObject CreateMobVisual(VaelMoraMobKind k, Transform parent, out VaelMoraMobRig rig)
        {
            rig = null;
            var def = VaelMoraMobCatalog.Get(k);
            var go = def != null ? VaelMoraVisuals.InstantiateSlot(def.AssetSlotId, parent, out _) : null;
            if (go == null) return ProceduralMob(k, parent);
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            rig = go.GetComponent<VaelMoraMobRig>();
            if (rig == null && IsCavernArachnidMob(k))
                ConfigureRuntimeArachnidVisual(k, go, out rig);

            if (rig != null)
            {
                // prefab/FBX já vem em metros com os pés na origem; escala pela altura declarada
                go.transform.localScale = Vector3.one * (MobHeight(k) / Mathf.Max(0.1f, rig.Height));
                rig.Bind();
            }
            else
            {
                VaelMoraVisuals.FitHeight(go, MobHeight(k));
                go.transform.localPosition = new Vector3(0f, go.transform.localPosition.y, 0f);
            }
            return go;
        }

        private static void SafeDestroyObj(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        /// <summary>
        /// Configura em runtime os FBXs rigged dos 2 Aracnídeos da Caverna (materiais PBR 1K + MobGlow aditivo +
        /// LODGroup em 3 níveis + orientação frontal +Z + VaelMoraMobRig com marcha hexápode e mandíbulas).
        /// Funciona tanto direto do FBX em Resources quanto com prefabs pré-processados no Editor.
        /// </summary>
        private static void ConfigureRuntimeArachnidVisual(VaelMoraMobKind k, GameObject go, out VaelMoraMobRig rig)
        {
            string texId = k == VaelMoraMobKind.AracnideoVenenoCaverna ? "vm_mob_aracnideo_veneno" : "vm_mob_aracnideo_osseo";
            bool isMatriarch = k == VaelMoraMobKind.AracnideoVenenoCaverna;

            foreach (var anim in go.GetComponentsInChildren<Animator>(true)) SafeDestroyObj(anim);
            foreach (var oldLg in go.GetComponentsInChildren<LODGroup>(true)) SafeDestroyObj(oldLg);

            Material baseMat = GetRuntimeArachnidMaterial(texId, isMatriarch);
            Material glowMat = GetRuntimeArachnidGlowMaterial(texId, isMatriarch);

            var lods = new SkinnedMeshRenderer[3];
            var smrs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                var r = smrs[i];
                if (r == null) continue;
                bool isLod2 = r.name.EndsWith("_LOD2");
                r.sharedMaterials = (glowMat != null && !isLod2) ? new[] { baseMat, glowMat } : new[] { baseMat };
                r.updateWhenOffscreen = false;
                r.skinnedMotionVectors = false;
                r.quality = SkinQuality.Bone4;
                r.shadowCastingMode = isLod2 ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                var lb = r.localBounds;
                lb.Expand(Mathf.Max(0.6f, lb.size.magnitude * 0.35f));
                r.localBounds = lb;
                for (int l = 0; l < 3; l++)
                    if (r.name.EndsWith("_LOD" + l)) lods[l] = r;
            }

            // Fallback caso o FBX contenha MeshRenderer estático em algum submesh
            if (smrs.Length == 0)
            {
                foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true))
                    mr.sharedMaterial = baseMat;
            }

            // Garante que a cabeça aponte para +Z local (mesma checagem de VaelMoraMobArtSetup)
            Transform headTf = null;
            foreach (var tf in go.GetComponentsInChildren<Transform>(true))
                if (tf.name == "head") { headTf = tf; break; }
            if (headTf != null && go.transform.InverseTransformPoint(headTf.position).z < 0f)
                go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            if (lods[0] != null && lods[1] != null && lods[2] != null)
            {
                var lg = go.AddComponent<LODGroup>();
                lg.SetLODs(new[]
                {
                    new LOD(0.22f, new Renderer[] { lods[0] }),
                    new LOD(0.07f, new Renderer[] { lods[1] }),
                    new LOD(0.012f, new Renderer[] { lods[2] }),
                });
                lg.fadeMode = LODFadeMode.None;
                lg.RecalculateBounds();
            }

            rig = go.AddComponent<VaelMoraMobRig>();
            rig.Archetype = MobRigArchetype.Quadruped;
            rig.Height = MobHeight(k);
            rig.Stride = isMatriarch ? 1.25f : 1.15f;
        }

        private static Material GetRuntimeArachnidMaterial(string texId, bool isMatriarch)
        {
            if (_runtimeArachnidBaseMats.TryGetValue(texId, out var cached) && cached != null) return cached;

            var sh = VaelMoraVisuals.LitShader;
            var m = new Material(sh) { name = "VM_RT_" + texId };
            string basePath = "Textures/VaelMora/Mobs/" + texId;
            var alb = Resources.Load<Texture2D>(basePath + "_albedo");
            var nrm = Resources.Load<Texture2D>(basePath + "_normal");
            var msk = Resources.Load<Texture2D>(basePath + "_mask");
            var emis = Resources.Load<Texture2D>(basePath + "_emis");

            if (alb != null) m.SetTexture("_BaseMap", alb);
            m.SetColor("_BaseColor", alb != null ? Color.white : (isMatriarch ? new Color(0.14f, 0.16f, 0.22f) : new Color(0.76f, 0.72f, 0.62f)));
            m.SetFloat("_Smoothness", isMatriarch ? 0.68f : 0.44f);
            m.SetFloat("_Metallic", isMatriarch ? 0.25f : 0.08f);

            if (nrm != null)
            {
                m.SetTexture("_BumpMap", nrm);
                m.SetFloat("_BumpScale", 1.1f);
                m.EnableKeyword("_NORMALMAP");
            }
            if (msk != null)
            {
                m.SetTexture("_MetallicGlossMap", msk);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Smoothness", isMatriarch ? 0.85f : 0.72f);
                m.SetFloat("_SmoothnessTextureChannel", 0f);
            }
            if (emis != null)
            {
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", emis);
                m.SetColor("_EmissionColor", isMatriarch ? new Color(0.45f, 0.85f, 0.58f) : new Color(0.32f, 0.50f, 0.36f));
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            m.enableInstancing = false;
            _runtimeArachnidBaseMats[texId] = m;
            return m;
        }

        private static Material GetRuntimeArachnidGlowMaterial(string texId, bool isMatriarch)
        {
            if (_runtimeArachnidGlowMats.TryGetValue(texId, out var cached) && cached != null) return cached;

            var emis = Resources.Load<Texture2D>("Textures/VaelMora/Mobs/" + texId + "_emis");
            var sh = Resources.Load<Shader>("Shaders/VaelMoraMap/VM_MobGlow") ?? Shader.Find("PlanetDiscover/VaelMora/MobGlow");
            if (emis == null || sh == null) return null;

            var m = new Material(sh) { name = "VM_RT_" + texId + "_glow" };
            m.SetTexture("_GlowMap", emis);
            if (isMatriarch)
            {
                m.SetColor("_GlowColor", new Color(0.65f, 1.65f, 1.05f));
                m.SetFloat("_GlowBase", 0.75f);
                m.SetFloat("_PulseAmp", 1.15f);
                m.SetFloat("_PulseSpeed", 2.1f);
                m.SetColor("_RimColor", new Color(0.55f, 0.18f, 0.95f) * 0.95f);
                m.SetFloat("_RimPower", 2.6f);
                m.SetFloat("_RimPulse", 0.55f);
            }
            else
            {
                m.SetColor("_GlowColor", new Color(0.75f, 1.35f, 0.95f));
                m.SetFloat("_GlowBase", 0.45f);
                m.SetFloat("_PulseAmp", 0.70f);
                m.SetFloat("_PulseSpeed", 1.6f);
                m.SetColor("_RimColor", new Color(0.18f, 0.65f, 0.42f) * 0.65f);
                m.SetFloat("_RimPower", 3.5f);
                m.SetFloat("_RimPulse", 0.35f);
            }
            _runtimeArachnidGlowMats[texId] = m;
            return m;
        }

        // ---------------------------------------------------------------- ronda / volta pra casa
        private void TickMobIdle(SurfaceMob m, Vector3 mp, float dt)
        {
            if (m != null && m.T != null && TryEjectMobFromSolidOverlap(m, mp, 0.75f, out Vector3 ejectedIdle))
            {
                mp = ejectedIdle;
                m.T.position = mp;
            }
            Vector3 target; float speed;
            if (m.Patrol != null && m.Patrol.Length > 1)
            {
                if (m.PatrolWait > 0f) { m.PatrolWait -= dt; m.Rig?.SetMove(0f, 0f); return; }
                target = m.Patrol[m.PatrolIdx % m.Patrol.Length];
                if (Vector3.Distance(Flat(target), Flat(mp)) < 1.2f) { m.PatrolIdx++; m.PatrolWait = 1.2f + (m.PatrolIdx % 3) * 0.6f; m.Rig?.SetMove(0f, 0f); return; }
                speed = m.Def.MoveSpeed * (m.Kind == VaelMoraMobKind.SlimeRapido ? 0.42f : 0.52f);
            }
            else
            {
                target = m.Home;
                if (Vector3.Distance(Flat(target), Flat(mp)) < 1.5f) { m.Rig?.SetMove(0f, 0f); return; }
                speed = m.Def.MoveSpeed * 0.6f;
            }
            float prevYaw = m.T.eulerAngles.y;
            m.MoveDir = Vector3.zero;
            var to = Flat(target - mp);
            bool moved = StepMob(m, mp, to.normalized * speed * dt, target);
            Vector3 face = moved && m.MoveDir.sqrMagnitude > 0.0001f ? m.MoveDir : to;
            if (face.sqrMagnitude > 0.001f)
                m.T.rotation = Quaternion.Slerp(m.T.rotation, Quaternion.LookRotation(face.normalized, Vector3.up), 1f - Mathf.Exp(-5.5f * dt));
            float curYaw = m.T.eulerAngles.y;
            m.YawRateDeg = dt > 0.001f ? Mathf.DeltaAngle(prevYaw, curYaw) / dt : 0f;
            float actualSpeed = moved && dt > 0.0001f ? m.MoveDir.magnitude / dt : 0f;
            m.Rig?.SetMove(actualSpeed, m.YawRateDeg);
        }

        private bool StepMobWithRig(SurfaceMob m, Vector3 mp, Vector3 step, float dt, Vector3? goal = null, bool steer = true)
        {
            bool moved = StepMob(m, mp, step, goal, steer);
            float actualSpeed = moved && dt > 0.0001f ? m.MoveDir.magnitude / dt : 0f;
            m.Rig?.SetMove(actualSpeed, m.YawRateDeg);
            return moved;
        }

        private float UpdatePersistentFlankDir(SurfaceMob m, float dt)
        {
            if (m.FlankDir == 0f) m.FlankDir = (Mathf.Sin(m.Home.x * 1.7f + m.Home.z) >= 0f) ? 1f : -1f;
            m.FlankSwitchTimer -= dt;
            if (m.FlankSwitchTimer <= 0f)
            {
                m.FlankDir = -m.FlankDir;
                m.FlankSwitchTimer = 3.6f + Mathf.Abs(Mathf.Sin(Time.time + m.Home.x)) * 2.4f;
            }
            return m.FlankDir;
        }

        private const float MobNavBodyHeight = 1.8f;
        private const float MobNavMaxStepUp = CharacterCollisionSweep.DefaultMaxStepUpMeters;
        private const int MobAStarMaxPhysicsProbes = 192;
        private const float MobAStarPhysicsRange = 14f;
        private const float MobStuckFlipSeconds = 0.35f;

        private static int _navAStarFrame = -1;
        private static readonly Collider[] _mobOverlapBuffer = new Collider[64];
        private static readonly RaycastHit[] _mobGroundHits = new RaycastHit[24];
        private static readonly float[] _mobEscapeAnglesDeg = { 0f, 35f, -35f, 70f, -70f, 110f, -110f, 145f, -145f, 180f };

        private readonly Transform[] _mobSelfIgnoreScratch = new Transform[4];
        private readonly HashSet<Transform> _mobRootSet = new HashSet<Transform>();
        private readonly Dictionary<Transform, float> _mobStuckSeconds = new Dictionary<Transform, float>();
        private int _mobRootSetFrame = -1;
        private int _mobRootSetCount = -1;

        private SurfaceMob _activeAvoidMob;
        private float _activeAvoidFromY;
        private bool _hasAvoidFloorCache;
        private float _avoidFloorCacheX;
        private float _avoidFloorCacheZ;
        private float _avoidFloorCacheY;
        private System.Func<float, float, bool> _mobAvoidWalkableFn;
        private System.Func<float, float, float> _mobAvoidSampleFloorFn;

        private static bool IsFiniteValue(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        private static bool IsFiniteVec3(Vector3 v) => IsFiniteValue(v.x) && IsFiniteValue(v.y) && IsFiniteValue(v.z);
        private static bool IsFiniteVmVec2(VmVec2 p) => IsFiniteValue(p.X) && IsFiniteValue(p.Z);

        private static float GetMobCollisionRadius(SurfaceMob m)
        {
            float body = (m != null && IsFiniteValue(m.Body)) ? m.Body : 0.5f;
            return Mathf.Clamp(body, 0.25f, 0.8f);
        }

        private static Vector3 RotateDirXZ(Vector3 dirXZ, float deg)
        {
            float rad = deg * Mathf.Deg2Rad;
            float c = Mathf.Cos(rad);
            float s = Mathf.Sin(rad);
            return new Vector3(dirXZ.x * c + dirXZ.z * s, 0f, -dirXZ.x * s + dirXZ.z * c);
        }

        private Transform[] RefreshMobSelfIgnore(Transform selfTransform)
        {
            _mobSelfIgnoreScratch[0] = selfTransform;
            _mobSelfIgnoreScratch[1] = _hero;
            _mobSelfIgnoreScratch[2] = _valerius;
            _mobSelfIgnoreScratch[3] = _aurelia;
            return _mobSelfIgnoreScratch;
        }

        private void EnsureMobRootSetFresh()
        {
            if (Application.isPlaying && _mobRootSetFrame == Time.frameCount && _mobRootSetCount == SurfaceMobs.Count)
                return;
            _mobRootSetFrame = Time.frameCount;
            _mobRootSetCount = SurfaceMobs.Count;
            _mobRootSet.Clear();
            for (int i = 0; i < SurfaceMobs.Count; i++)
            {
                var sm = SurfaceMobs[i];
                if (sm != null && sm.T != null)
                    _mobRootSet.Add(sm.T);
            }
        }

        private bool IsOtherMobNonObstacleCollider(Collider col)
        {
            if (col == null) return false;
            int obstacleLayer = SolidWorldPropColliders.ObstacleLayerIndex;
            if (obstacleLayer > 0 && col.gameObject.layer == obstacleLayer)
                return false;
            EnsureMobRootSetFresh();
            for (Transform cur = col.transform; cur != null; cur = cur.parent)
            {
                if (_mobRootSet.Contains(cur))
                    return true;
            }
            return false;
        }

        /// <summary>Sonda o piso caminhável real para mobs, ignorando triggers, outros atores e topos de props sólidos (altar, rochas, caixas).</summary>
        private float ProbeMobWalkableGround(Transform selfTransform, Vector3 feet, out bool found)
        {
            found = false;
            if (!IsFiniteVec3(feet)) return 0f;
            var selfIgnore = RefreshMobSelfIgnore(selfTransform);
            int n = Physics.RaycastNonAlloc(
                feet + Vector3.up * 1.2f, Vector3.down, _mobGroundHits, 80f,
                CharacterCollisionSweep.ObstacleLayerMask, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < n; i++)
            {
                RaycastHit hit = _mobGroundHits[i];
                Collider col = hit.collider;
                if (col == null || !col.enabled || col.isTrigger) continue;
                if (CharacterCollisionSweep.ShouldIgnore(hit.transform, selfIgnore)) continue;
                if (IsOtherMobNonObstacleCollider(col)) continue;
                if (CharacterCollisionSweep.IsSolidPropObstacleForGrounding(col)) continue;
                if (hit.normal.y < CharacterCollisionSweep.MinWalkableNormalY) continue;
                float y = hit.point.y;
                if (!IsFiniteValue(y) || y > feet.y + 1.2f) continue;
                if (y > best) { best = y; found = true; }
            }
            return found ? best : feet.y;
        }

        /// <summary>Testa ocupação da cápsula completa desde <c>groundY + skin</c> até <c>1.8 m</c> (sem banda cega baixa), ignorando o próprio mob e outros mobs não-obstáculos.</summary>
        private bool IsMobCapsuleBlockedAt(SurfaceMob m, Vector3 posXZ, float groundY, float radius)
        {
            if (m == null || !IsFiniteVec3(posXZ) || !IsFiniteValue(groundY)) return true;
            float r = Mathf.Max(0.05f, radius);
            var selfIgnore = RefreshMobSelfIgnore(m.T);
            CharacterCollisionSweep.GetCapsulePoints(
                posXZ, groundY, r, MobNavBodyHeight, CharacterCollisionSweep.DefaultSkinMeters,
                out Vector3 bottom, out Vector3 top);
            int n = Physics.OverlapCapsuleNonAlloc(
                bottom, top, r, _mobOverlapBuffer, CharacterCollisionSweep.ObstacleLayerMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider col = _mobOverlapBuffer[i];
                if (!CharacterCollisionSweep.ColliderBlocksStanding(col, groundY, MobNavMaxStepUp, selfIgnore))
                    continue;
                if (IsOtherMobNonObstacleCollider(col))
                    continue;
                if (CharacterCollisionSweep.IsWalkableSurfaceUnder(col, posXZ, groundY, r, MobNavBodyHeight, MobNavMaxStepUp))
                    continue;
                return true;
            }
            return false;
        }

        private static float ComputeCavernClearance(VmVec2 p, float bodyRadius)
        {
            var loc = VaelMoraLayout.WorldToSerpentLocal(p);
            float wallX = (53.5f - bodyRadius) - Mathf.Abs(loc.X);
            float wallZMin = loc.Z - (-72.5f + bodyRadius);
            float wallZMax = (35.0f - bodyRadius) - loc.Z;
            float altar = loc.Length - (10.5f + bodyRadius);
            return Mathf.Min(Mathf.Min(wallX, altar), Mathf.Min(wallZMin, wallZMax));
        }

        private bool IsActiveAvoidMobWalkableXZ(float x, float z)
        {
            var m = _activeAvoidMob;
            if (m == null || !IsFiniteValue(x) || !IsFiniteValue(z)) return false;
            var p2 = new VmVec2(x, z);
            if (m.CoreBlocked != null && m.CoreBlocked(p2)) return false;
            float gy = ProbeMobWalkableGround(m.T, new Vector3(x, _activeAvoidFromY, z), out bool gf);
            if (!gf || !IsFiniteValue(gy) || gy - _activeAvoidFromY > 1f || _activeAvoidFromY - gy > 3f)
                return false;
            _hasAvoidFloorCache = true;
            _avoidFloorCacheX = x;
            _avoidFloorCacheZ = z;
            _avoidFloorCacheY = gy;
            return true;
        }

        private float SampleActiveAvoidMobFloorY(float x, float z)
        {
            if (_hasAvoidFloorCache
                && Mathf.Abs(x - _avoidFloorCacheX) <= 1e-4f
                && Mathf.Abs(z - _avoidFloorCacheZ) <= 1e-4f)
            {
                return _avoidFloorCacheY;
            }
            var m = _activeAvoidMob;
            if (m == null || !IsFiniteValue(x) || !IsFiniteValue(z)) return _activeAvoidFromY;
            float gy = ProbeMobWalkableGround(m.T, new Vector3(x, _activeAvoidFromY, z), out bool gf);
            return (gf && IsFiniteValue(gy)) ? gy : _activeAvoidFromY;
        }

        private bool TryMobAvoidanceFallback(SurfaceMob m, Vector3 mp, Vector3 desiredDirXZ, float stepLen, bool startedPhysOverlap, out Vector3 outFeet)
        {
            outFeet = mp;
            if (m == null || m.T == null || !IsFiniteVec3(mp) || !IsFiniteValue(stepLen) || stepLen <= 0.0001f)
                return false;
            Vector3 flatDir = Flat(desiredDirXZ);
            if (flatDir.sqrMagnitude < 1e-6f) return false;
            flatDir.Normalize();

            if (_mobAvoidWalkableFn == null) _mobAvoidWalkableFn = IsActiveAvoidMobWalkableXZ;
            if (_mobAvoidSampleFloorFn == null) _mobAvoidSampleFloorFn = SampleActiveAvoidMobFloorY;

            int side = m.SteerSide != 0 ? m.SteerSide : ((Unity67IdCompat.LegacyInstanceId(m.T) & 1) == 0 ? 1 : -1);
            float r = GetMobCollisionRadius(m);
            var selfIgnore = RefreshMobSelfIgnore(m.T);

            _activeAvoidMob = m;
            _activeAvoidFromY = mp.y;
            _hasAvoidFloorCache = false;
            bool ok;
            Vector3 candFeet;
            try
            {
                ok = CombatLineOfSightAndDetour.TryComputeObstacleAvoidanceStep(
                    mp,
                    flatDir,
                    stepLen,
                    r,
                    MobNavBodyHeight,
                    MobNavMaxStepUp,
                    ref side,
                    _mobAvoidWalkableFn,
                    _mobAvoidSampleFloorFn,
                    out candFeet,
                    out _,
                    selfIgnore);
            }
            finally
            {
                _activeAvoidMob = null;
                _hasAvoidFloorCache = false;
            }

            m.SteerSide = side >= 0 ? 1 : -1;
            if (!ok || !IsFiniteVec3(candFeet)) return false;

            var cand2 = new VmVec2(candFeet.x, candFeet.z);
            if (m.CoreBlocked != null && m.CoreBlocked(cand2)) return false;
            if (candFeet.y - mp.y > 1f || mp.y - candFeet.y > 3f) return false;
            if (!startedPhysOverlap && IsMobCapsuleBlockedAt(m, candFeet, candFeet.y, r)) return false;

            outFeet = candFeet;
            return true;
        }

        private bool TryEjectMobFromSolidOverlap(SurfaceMob m, Vector3 mp, float maxStepDist, out Vector3 escapedPos)
        {
            escapedPos = mp;
            if (m == null || m.T == null || !IsFiniteVec3(mp)) return false;
            if (m.CellBlocked == null) InitMobNav(m);

            var pos2 = new VmVec2(mp.x, mp.z);
            float r = GetMobCollisionRadius(m);
            var selfIgnore = RefreshMobSelfIgnore(m.T);
            bool physOverlap = IsMobCapsuleBlockedAt(m, mp, mp.y, r);
            bool coreOverlap = m.CoreBlocked(pos2) && !VaelMoraLayout.IsAcidWater(pos2);
            if (!physOverlap && !coreOverlap) return false;

            bool isCavern = IsCavernArachnidMob(m.Kind);
            Vector3 baseEscape = Vector3.zero;

            if (physOverlap)
            {
                if (CharacterCollisionSweep.TryGetOverlapEscapeDirectionXZ(
                        mp, mp.y, out Vector3 escDir, r, MobNavBodyHeight, MobNavMaxStepUp, selfIgnore)
                    && IsFiniteVec3(escDir) && escDir.sqrMagnitude > 1e-6f)
                {
                    baseEscape = new Vector3(escDir.x, 0f, escDir.z).normalized;
                }
            }

            if (baseEscape.sqrMagnitude < 1e-6f && coreOverlap)
            {
                if (isCavern)
                {
                    var loc = VaelMoraLayout.WorldToSerpentLocal(pos2);
                    float safeLx = Mathf.Clamp(loc.X, -53.5f + m.Body + 0.5f, 53.5f - m.Body - 0.5f);
                    float safeLz = Mathf.Clamp(loc.Z, -72.5f + m.Body + 0.5f, 35.0f - m.Body - 0.5f);
                    if (loc.Length < 10.5f + m.Body)
                    {
                        float lenLoc = loc.Length;
                        float nx = lenLoc > 0.05f ? loc.X / lenLoc : 0f;
                        float nz = lenLoc > 0.05f ? loc.Z / lenLoc : 1f;
                        safeLx = nx * (10.5f + m.Body + 0.5f);
                        safeLz = nz * (10.5f + m.Body + 0.5f);
                    }
                    var safeWorld = VaelMoraLayout.SerpentLocalToWorld(safeLx, safeLz);
                    baseEscape = Flat(new Vector3(safeWorld.X - mp.x, 0f, safeWorld.Z - mp.z));
                    if (baseEscape.sqrMagnitude < 1e-6f)
                        baseEscape = Flat(m.Home - mp);
                }
                else if (VaelMoraMobObstacles.TryEjectFromObstacles(pos2, m.Body, out VmVec2 ejected))
                {
                    baseEscape = Flat(new Vector3(ejected.X - mp.x, 0f, ejected.Z - mp.z));
                }
            }

            if (baseEscape.sqrMagnitude < 1e-6f)
                baseEscape = Flat(m.Home - mp);
            if (baseEscape.sqrMagnitude < 1e-6f)
                baseEscape = Vector3.forward;
            baseEscape.Normalize();

            float curClearance = isCavern ? ComputeCavernClearance(pos2, m.Body) : VaelMoraMobObstacles.Clearance(pos2);
            float probeDist = Mathf.Clamp(maxStepDist, 0.35f, 1.15f);
            int sideSign = m.SteerSide >= 0 ? 1 : -1;

            for (int di = 0; di < 2; di++)
            {
                float dTry = di == 0 ? probeDist : 0.85f;
                if (di == 1 && probeDist >= 0.70f) break;

                for (int ai = 0; ai < _mobEscapeAnglesDeg.Length; ai++)
                {
                    float ang = _mobEscapeAnglesDeg[ai] * sideSign;
                    Vector3 candXZ = mp + RotateDirXZ(baseEscape, ang) * dTry;
                    var cand2 = new VmVec2(candXZ.x, candXZ.z);
                    if (!IsFiniteVmVec2(cand2)) continue;
                    if (VaelMoraLayout.IsAcidWater(cand2) || VaelMoraLayout.IsChasm(cand2)) continue;
                    if (!isCavern && VaelMoraMobPlacement.IsForbidden(cand2)) continue;

                    float gy = ProbeMobWalkableGround(m.T, new Vector3(candXZ.x, mp.y, candXZ.z), out bool gf);
                    if (!gf || !IsFiniteValue(gy) || gy - mp.y > 1f || mp.y - gy > 3f) continue;

                    if (coreOverlap)
                    {
                        float candClearance = isCavern ? ComputeCavernClearance(cand2, m.Body) : VaelMoraMobObstacles.Clearance(cand2);
                        if (m.CoreBlocked(cand2) && candClearance <= curClearance + 0.02f)
                            continue;
                    }

                    Vector3 cand = new Vector3(candXZ.x, gy, candXZ.z);
                    if (physOverlap)
                    {
                        if (CharacterCollisionSweep.IsMoveBlockedBySolid(mp, cand, mp.y, r, MobNavBodyHeight, MobNavMaxStepUp, selfIgnore))
                            continue;
                    }
                    else if (IsMobCapsuleBlockedAt(m, cand, gy, r))
                    {
                        continue;
                    }

                    escapedPos = cand;
                    return true;
                }
            }
            return false;
        }

        private bool MobAStarBlocked(SurfaceMob m, VmVec2 pos, VmVec2 p, ref int physBudget)
        {
            if (m.CoreBlocked(p)) return true;
            if (physBudget <= 0) return false;
            if (VmVec2.Distance(pos, p) > MobAStarPhysicsRange) return false;
            physBudget--;
            var w = new Vector3(p.X, m.NavY, p.Z);
            float gy = ProbeMobWalkableGround(m.T, w, out bool f);
            if (!f || !IsFiniteValue(gy)) return false;
            if (Mathf.Abs(gy - m.NavY) > 1.2f) return false;
            return IsMobCapsuleBlockedAt(m, new Vector3(p.X, gy, p.Z), gy, GetMobCollisionRadius(m));
        }

        private void ClearMobStuck(Transform t)
        {
            if (t != null) _mobStuckSeconds.Remove(t);
        }

        private void RegisterMobStuckAndFlipIfNeeded(SurfaceMob m)
        {
            if (m == null || m.T == null) return;
            float dt = Time.deltaTime > 0.0001f ? Mathf.Min(Time.deltaTime, 0.2f) : 0.05f;
            float stuck = _mobStuckSeconds.TryGetValue(m.T, out float prev) ? prev + dt : dt;
            if (stuck >= MobStuckFlipSeconds)
            {
                m.SteerSide = m.SteerSide >= 0 ? -1 : 1;
                m.Path = null;
                _mobStuckSeconds[m.T] = 0f;
            }
            else
            {
                _mobStuckSeconds[m.T] = stuck;
            }
        }

        /// <summary>Limite navegável interno da Grande Caverna da Serpente (mantém os 36 aracnídeos dentro do salão 112×112 m e fora do Altar central).</summary>
        public static bool IsCavernMobBlocked(VmVec2 p, float bodyRadius)
        {
            if (VaelMoraLayout.IsAcidWater(p) || VaelMoraLayout.IsChasm(p)) return true;
            var loc = VaelMoraLayout.WorldToSerpentLocal(p);
            if (Mathf.Abs(loc.X) > 53.5f - bodyRadius || loc.Z < -72.5f + bodyRadius || loc.Z > 35.0f - bodyRadius)
                return true;
            // Mantém o estrado central do Altar de Julgamento limpo para o encontro com a Serpente
            if (loc.Length < 10.5f + bodyRadius)
                return true;
            return false;
        }

        /// <summary>Prepara a navegação do mob (raio do corpo + predicados sem alocação por quadro).</summary>
        private void InitMobNav(SurfaceMob m)
        {
            m.Body = VaelMoraMobPlacement.BodyRadius(m.Kind);
            float body = m.Body;
            if (IsCavernArachnidMob(m.Kind))
                m.CoreBlocked = p => IsCavernMobBlocked(p, body);
            else
                m.CoreBlocked = p => VaelMoraMobObstacles.Blocked(p, body);
            m.CellBlocked = p => MobCellBlocked(m, p);
        }

        /// <summary>Célula proibida para este mob agora: regras do mapa + degrau/queda + colisores reais (troncos, colunas, rochas baixas e destroços).</summary>
        private bool MobCellBlocked(SurfaceMob m, VmVec2 p)
        {
            if (m == null || !IsFiniteVmVec2(p) || !IsFiniteValue(m.NavY)) return true;
            if (m.CoreBlocked(p)) return true;
            var w = new Vector3(p.X, m.NavY, p.Z);
            float gy = ProbeMobWalkableGround(m.T, w, out bool f);
            if (!f || !IsFiniteValue(gy) || gy - m.NavY > 1f || m.NavY - gy > 3f) return true;
            float r = GetMobCollisionRadius(m);
            return IsMobCapsuleBlockedAt(m, new Vector3(p.X, gy, p.Z), gy, r);
        }

        /// <summary>
        /// Anda no chão; com <paramref name="goal"/> (perseguição/ronda) e linha reta bloqueada, segue um caminho A* (refeito a cada 0,75 s
        /// ou se o alvo andou 3 m) — contorna a Trilha Elevada de Raízes, destroços e pilares da Caverna (com orçamento de sondagem física por busca).
        /// Sempre passa pelo desvio local (leque) e fallback <see cref="CombatLineOfSightAndDetour.TryComputeObstacleAvoidanceStep"/> antes de pisar.
        /// <paramref name="steer"/> = false (investida): só reto. Devolve false se não andou.
        /// </summary>
        private bool StepMob(SurfaceMob m, Vector3 mp, Vector3 step, Vector3? goal = null, bool steer = true)
        {
            if (m == null || m.T == null || !IsFiniteVec3(mp) || !IsFiniteVec3(step)) return false;
            if (m.CellBlocked == null) InitMobNav(m);
            var fs = Flat(step); float len = fs.magnitude;
            if (len < 1e-5f) return false;
            m.NavY = mp.y;
            var pos = new VmVec2(mp.x, mp.z);
            var desired = new VmVec2(fs.x, fs.z);
            var rawDesiredDir = fs / len;
            float colR = GetMobCollisionRadius(m);
            bool startedPhysOverlap = IsMobCapsuleBlockedAt(m, mp, mp.y, colR);
            bool recoveringFromObstacle = startedPhysOverlap || (m.CoreBlocked(pos) && !VaelMoraLayout.IsAcidWater(pos));
            m.Detouring = false;

            if (steer && recoveringFromObstacle && TryEjectMobFromSolidOverlap(m, mp, Mathf.Max(len, 0.35f), out Vector3 ejectedPos))
            {
                m.MoveDir = Flat(ejectedPos - mp);
                m.T.position = ejectedPos;
                m.Detouring = true;
                ClearMobStuck(m.T);
                return true;
            }

            if (goal.HasValue && steer)
            {
                var g = new VmVec2(goal.Value.x, goal.Value.z);
                if (Time.time - m.LineT > 0.25f)
                {
                    m.LineT = Time.time;
                    m.LineOk = VaelMoraMobSteering.LineClear(pos, g, m.CoreBlocked)
                        && CombatLineOfSightAndDetour.HasClearBodyStep(mp, goal.Value, m.T, Mathf.Clamp(m.Body * 0.45f, 0.25f, 0.65f));
                }
                if (!m.LineOk && !m.CoreBlocked(g))
                {
                    float retry = m.PathReached ? 0.75f : 2.5f;
                    bool stale = m.Path == null || Time.time - m.PathTime > retry || VmVec2.Distance(m.PathGoal, g) > 3f;
                    if (stale && _navAStarFrame != Time.frameCount)
                    {   // no máximo 1 A* por quadro no mapa todo (com orçamento de sondagem física local)
                        _navAStarFrame = Time.frameCount;
                        int physBudget = MobAStarMaxPhysicsProbes;
                        m.Path = VaelMoraMobSteering.FindPath(pos, g, p => MobAStarBlocked(m, pos, p, ref physBudget));
                        m.PathIdx = 0;
                        m.PathTime = Time.time;
                        m.PathGoal = g;
                        m.PathReached = VaelMoraMobSteering.LastReached;
                    }
                    if (m.Path != null && m.Path.Count > 0)
                    {
                        while (m.PathIdx < m.Path.Count - 1 && VmVec2.Distance(pos, m.Path[m.PathIdx]) < 1.0f) m.PathIdx++;
                        var wp = m.Path[m.PathIdx] - pos;
                        if (wp.Length > 0.05f) { desired = wp * (len / wp.Length); m.Detouring = true; }
                    }
                }
                else if (m.LineOk) m.Path = null;
            }

            Vector3 desiredDir = desired.Length > 1e-5f
                ? new Vector3(desired.X / desired.Length, 0f, desired.Z / desired.Length)
                : rawDesiredDir;

            VmVec2 next;
            if (m.CoreBlocked(pos) && !VaelMoraLayout.IsAcidWater(pos))
            {   // começou encostado num obstáculo/parede (empurrão/hit): só aceita passo que recupere posição válida
                next = pos + desired;
                if (IsCavernArachnidMob(m.Kind))
                {
                    if (IsCavernMobBlocked(next, m.Body) && ComputeCavernClearance(next, m.Body) <= ComputeCavernClearance(pos, m.Body) + 0.02f)
                    {
                        var home2 = new VmVec2(m.Home.x, m.Home.z);
                        var back = home2 - pos;
                        if (back.Length > 0.05f) next = pos + back * (len / back.Length);
                        else { RegisterMobStuckAndFlipIfNeeded(m); return false; }
                    }
                    if (VaelMoraLayout.IsAcidWater(next) || VaelMoraLayout.IsChasm(next)) { RegisterMobStuckAndFlipIfNeeded(m); return false; }
                }
                else
                {
                    if (VaelMoraMobObstacles.Clearance(next) < VaelMoraMobObstacles.Clearance(pos)) next = pos + VaelMoraMobSteering.Rotate(desired, 180f);
                    if (VaelMoraLayout.IsAcidWater(next) || VaelMoraLayout.IsChasm(next) || VaelMoraMobPlacement.IsForbidden(next)) { RegisterMobStuckAndFlipIfNeeded(m); return false; }
                }
            }
            else if (steer)
            {
                int side = m.SteerSide;
                bool ok = VaelMoraMobSteering.Choose(pos, desired, len, Mathf.Max(len, 1.4f), ref side, m.CellBlocked, out next);
                m.SteerSide = side;
                if (!ok)
                {
                    if (TryMobAvoidanceFallback(m, mp, desiredDir, len, startedPhysOverlap, out Vector3 fallbackFeet))
                    {
                        m.MoveDir = Flat(fallbackFeet - mp);
                        m.Detouring = true;
                        m.T.position = fallbackFeet;
                        if (m.MoveDir.sqrMagnitude > 0.0001f) ClearMobStuck(m.T);
                        return true;
                    }
                    RegisterMobStuckAndFlipIfNeeded(m);
                    return false;
                }
            }
            else
            {
                next = pos + desired;
                if (m.CellBlocked(next)) return false;
            }

            float gy = ProbeMobWalkableGround(m.T, new Vector3(next.X, mp.y, next.Z), out bool f);
            if (!f || !IsFiniteValue(gy)) { if (steer) RegisterMobStuckAndFlipIfNeeded(m); return false; }
            var np = new Vector3(next.X, gy, next.Z);
            float bodyProbe = Mathf.Clamp(m.Body * 0.45f, 0.30f, 0.65f);
            bool allowRecoveryStep = m.CoreBlocked(pos) && !VaelMoraLayout.IsAcidWater(pos)
                && !IsMobCapsuleBlockedAt(m, np, gy, colR)
                && (IsCavernArachnidMob(m.Kind)
                    ? ComputeCavernClearance(next, m.Body) > ComputeCavernClearance(pos, m.Body) + 0.02f
                    : VaelMoraMobObstacles.Clearance(next) > VaelMoraMobObstacles.Clearance(pos) + 0.02f);

            var selfIgnore = RefreshMobSelfIgnore(m.T);
            bool stepBlocked = !allowRecoveryStep
                && (!CombatLineOfSightAndDetour.HasClearBodyStep(mp, np, m.T, bodyProbe)
                    || (!steer && CharacterCollisionSweep.IsMoveBlockedBySolid(mp, np, mp.y, colR, MobNavBodyHeight, MobNavMaxStepUp, selfIgnore)));
            if (stepBlocked)
            {
                if (!steer) return false;
                int detourSide = m.SteerSide != 0 ? m.SteerSide : 1;
                Vector3 detourDir = CombatLineOfSightAndDetour.ChooseDetourDirection(
                    mp,
                    goal ?? (mp + Flat(step)),
                    Mathf.Max(len, 1.45f),
                    ref detourSide,
                    pt => m.CellBlocked(new VmVec2(pt.x, pt.z)),
                    m.T,
                    _hero);
                m.SteerSide = detourSide;

                bool detourOk = false;
                if (detourDir.sqrMagnitude >= 0.001f)
                {
                    Vector3 candPos = mp + detourDir * len;
                    if (!m.CellBlocked(new VmVec2(candPos.x, candPos.z)))
                    {
                        float dgy = ProbeMobWalkableGround(m.T, new Vector3(candPos.x, mp.y, candPos.z), out bool df);
                        if (df && IsFiniteValue(dgy))
                        {
                            Vector3 dnp = new Vector3(candPos.x, dgy, candPos.z);
                            if (CombatLineOfSightAndDetour.HasClearBodyStep(mp, dnp, m.T, Mathf.Clamp(m.Body * 0.40f, 0.26f, 0.58f))
                                && !IsMobCapsuleBlockedAt(m, dnp, dgy, colR))
                            {
                                np = dnp;
                                detourOk = true;
                            }
                        }
                    }
                }
                if (!detourOk)
                {
                    if (TryMobAvoidanceFallback(m, mp, desiredDir, len, startedPhysOverlap, out Vector3 avoidFeet))
                    {
                        np = avoidFeet;
                        detourOk = true;
                    }
                    else
                    {
                        RegisterMobStuckAndFlipIfNeeded(m);
                        return false;
                    }
                }
                m.Detouring = true;
            }
            m.MoveDir = Flat(np - mp);
            if ((new VmVec2(np.x, np.z) - (pos + desired)).Length > 0.01f) m.Detouring = true;
            m.T.position = np;
            if (steer && m.MoveDir.sqrMagnitude > 0.0001f) ClearMobStuck(m.T);
            return true;
        }

        // ---------------------------------------------------------------- comportamento em combate (Fase 2 Superfície + Caverna da Serpente)
        private void TickPhase3Mob(SurfaceMob m, float d, Vector3 to, Vector3 mp, Vector3 feet, float dt)
        {
            if (m != null && m.T != null && !m.IsLeaping && m.DashT <= 0f && !m.Telegraph
                && TryEjectMobFromSolidOverlap(m, mp, 0.75f, out Vector3 ejectedCombat))
            {
                mp = ejectedCombat;
                m.T.position = mp;
                to = Flat(feet - mp);
                d = to.magnitude;
            }
            m.AtkCd -= dt;
            m.SkillCd2 -= dt;
            var dir = to.sqrMagnitude > 0.01f ? to.normalized : m.T.forward;
            switch (m.Kind)
            {
                case VaelMoraMobKind.AracnideoOsseo:
                    TickAracnideoOsseo(m, d, dir, mp, feet, dt);
                    return;

                case VaelMoraMobKind.AracnideoVenenoCaverna:
                    TickAracnideoVenenoCaverna(m, d, dir, mp, feet, dt);
                    return;

                case VaelMoraMobKind.SlimeRapido:
                    TickSlimeRapido(m, d, dir, mp, feet, dt);
                    return;

                case VaelMoraMobKind.SlimeAtirador:
                    TickSlimeAtirador(m, d, dir, mp, feet, dt);
                    return;

                case VaelMoraMobKind.SlimeBruto:
                    TickSlimeBruto(m, d, dir, mp, feet, dt);
                    return;

                default: // Guardião de Cristal do Bosque
                    TickGuardiaoCristal(m, d, dir, mp, feet, dt);
                    return;
            }
        }

        // ---------------------------------------------------------------- Slime Rápido (Predador Cristalino Veloz — Salto Predatório + Estilhaços de Cristal)
        private void TickSlimeRapido(SurfaceMob m, float d, Vector3 dir, Vector3 mp, Vector3 feet, float dt)
        {
            // 1. Execução do Salto Predatório (voo parabólico suave sem sobrepor ciclo de caminhada!)
            if (m.IsLeaping)
            {
                m.LeapElapsed += dt;
                float leapSpeed = Vector3.Distance(Flat(m.LeapStartPos), Flat(m.LeapEndPos)) / Mathf.Max(0.2f, m.LeapDuration);
                bool leapStepped = StepMob(m, mp, m.DashDir * leapSpeed * dt, null, false);
                m.Rig?.SetMove(0f, 0f);
                if (!leapStepped)
                {
                    m.IsLeaping = false;
                    m.DashT = 0f;
                    return;
                }

                bool hitNow = !m.DashHit
                    && Vector3.Distance(Flat(m.T.position), Flat(feet)) < 2.05f
                    && CombatLineOfSightAndDetour.HasCombatLineOfSight(m.T.position, feet, m.T, _hero);
                if (hitNow)
                {
                    m.DashHit = true;
                    var pounce = VaelMoraMobCombatRules.GetSkill(VaelMoraMobSkillId.RapidoPredatorPounce);
                    DamageHero(MobHitOnHero(m, pounce.DamageMultiplier), m.T.position);
                    ApplyCavernDebuffToHero(pounce.StatusEffect, pounce.StatusDurationSeconds, pounce.ToastPt, pounce.ToastEn);
                    SpawnDirectionalSlashBurst(pounce.VfxDecalResourcePath, m.T.position + m.DashDir * 0.5f, m.DashDir, 2.4f, 3.9f, 0.48f, new Color(0.26f, 0.96f, 0.92f, 0.96f));
                    SpawnCrystalShardBurst(m.T.position, new Color(0.22f, 0.95f, 0.90f), new Color(0.68f, 0.42f, 1.0f), 7);
                    _audio?.Play(_audio.Impact, 0.82f, 1.25f);
                }
                if (m.LeapElapsed >= m.LeapDuration)
                {
                    m.IsLeaping = false;
                    m.DashT = 0f;
                    if (!m.DashHit)
                    {
                        SpawnDirectionalSlashBurst(VaelMoraMobCombatRules.VfxClawSlash, m.T.position, m.DashDir, 1.9f, 3.1f, 0.42f, new Color(0.26f, 0.96f, 0.92f, 0.85f));
                        SpawnCrystalShardBurst(m.T.position, new Color(0.22f, 0.95f, 0.90f), new Color(0.68f, 0.42f, 1.0f), 5);
                    }
                }
                return;
            }

            // 2. Conjuração / Telegrafia ativa
            if (m.Telegraph)
            {
                m.Timer -= dt;
                m.Rig?.SetMove(0f, 0f);
                if (m.Timer <= 0f)
                {
                    m.Telegraph = false;
                    m.ActiveSkillName = null;
                    if (m.ActiveSkillId == VaelMoraMobSkillId.RapidoCrystalSpines)
                    {
                        var spines = VaelMoraMobCombatRules.GetSkill(VaelMoraMobSkillId.RapidoCrystalSpines);
                        m.SkillCd2 = spines.CooldownSeconds;
                        m.AtkCd = Mathf.Max(m.AtkCd, 1.2f);
                        Vector3 aimDir = Flat(m.CastTargetPos - mp);
                        if (aimDir.sqrMagnitude < 0.04f) aimDir = dir;
                        FireCrystalSpineVolley(m, aimDir.normalized, spines);
                        m.Rig?.PlayRecoil(0.85f);
                    }
                    else
                    {
                        var pounce = VaelMoraMobCombatRules.GetSkill(VaelMoraMobSkillId.RapidoPredatorPounce);
                        m.AtkCd = pounce.CooldownSeconds;
                        Vector3 leapVec = Flat(m.CastTargetPos - mp);
                        float leapDist = Mathf.Clamp(leapVec.magnitude, 3.2f, 8.6f);
                        m.DashDir = leapVec.sqrMagnitude > 0.04f ? leapVec.normalized : dir;
                        m.LeapStartPos = mp;
                        m.LeapEndPos = mp + m.DashDir * leapDist;
                        m.LeapDuration = pounce.LeapDurationSeconds;
                        m.LeapArcHeight = pounce.LeapArcHeightMeters;
                        m.LeapElapsed = 0f;
                        m.IsLeaping = true;
                        m.DashT = pounce.LeapDurationSeconds;
                        m.DashHit = false;
                        m.T.rotation = Quaternion.LookRotation(m.DashDir, Vector3.up);
                        m.Rig?.PlayLeap(m.LeapDuration, m.LeapArcHeight);
                        _audio?.Play(_audio.Impact, 0.52f, 1.65f);
                    }
                    m.ActiveSkillId = VaelMoraMobSkillId.None;
                }
                return;
            }

            bool hasLos = CombatLineOfSightAndDetour.HasCombatLineOfSight(mp, feet, m.T, _hero);
            if (!hasLos)
            {
                // Obstáculo/raiz entre o predador e o herói: contorna antes de atacar ou pular!
                StepMobWithRig(m, mp, dir * (m.Def.MoveSpeed * dt), dt, feet);
                return;
            }

            // 3. Skill 1: Estilhaços de Cristal (leque de 5 agulhas cristalinas — 3.6m .. 12.5m)
            var skSpines = VaelMoraMobCombatRules.GetSkill(VaelMoraMobSkillId.RapidoCrystalSpines);
            if (m.SkillCd2 <= 0f && d >= skSpines.MinRangeMeters && d <= skSpines.MaxRangeMeters)
            {
                BeginVmSurfaceSkill(m, skSpines, feet, mp, dir);
                return;
            }

            // 4. Skill 0: Salto Predatório (bote aéreo parabólico telegrafado — até 9.2m)
            var skPounce = VaelMoraMobCombatRules.GetSkill(VaelMoraMobSkillId.RapidoPredatorPounce);
            if (m.AtkCd <= 0f && d <= skPounce.MaxRangeMeters)
            {
                Vector3 end = mp + dir * Mathf.Clamp(d + 1.5f, 3.6f, 8.2f);
                BeginVmSurfaceSkill(m, skPounce, end, mp, dir);
                return;
            }

            // 5. Movimentação predatória AAA: persegue em galope ou flanqueia em arco amplo (NUNCA anda de costas!)
            float flankSign = UpdatePersistentFlankDir(m, dt);
            Vector3 side = Vector3.Cross(Vector3.up, dir) * flankSign;
            Vector3 want;
            float speedMul;
            if (d > 6.2f)
            {
                want = (dir * 0.90f + side * 0.25f).normalized;
                speedMul = 1.02f;
            }
            else if (d < 2.9f)
            {
                // Em vez de andar de ré (moonwalk), abre em curva tangencial ágil para recuar de frente!
                want = (side * 0.85f - dir * 0.35f).normalized;
                speedMul = 0.84f;
            }
            else
            {
                want = (side * 0.82f + dir * 0.45f).normalized;
                speedMul = 0.88f;
            }
            StepMobWithRig(m, mp, want * (m.Def.MoveSpeed * speedMul * dt), dt, d > 6.2f ? feet : (Vector3?)null);
        }

        // ---------------------------------------------------------------- Slime Atirador (Morteiro Biológico — Morteiro Ácido + Vórtice Corrosivo)
        private void TickSlimeAtirador(SurfaceMob m, float d, Vector3 dir, Vector3 mp, Vector3 feet, float dt)
        {
            if (m.Telegraph)
            {
                m.Timer -= dt;
                m.Rig?.SetMove(0f, 0f);
                if (m.Timer <= 0f)
                {
                    m.Telegraph = false;
                    m.ActiveSkillName = null;
                    if (m.ActiveSkillId == VaelMoraMobSkillId.AtiradorAcidMortar)
                    {
                        var mortar = VaelMoraMobCombatRules.GetSkill(VaelMoraMobSkillId.AtiradorAcidMortar);
                        m.SkillCd2 = mortar.CooldownSeconds;
                        m.AtkCd = Mathf.Max(m.AtkCd, 1.4f);
                        FireParabolicAcidMortar(m, m.CastTargetPos, mortar);
                        m.Rig?.PlayRecoil(1.35f);
                    }
                    else
                    {
                        var volley = VaelMoraMobCombatRules.GetSkill(VaelMoraMobSkillId.AtiradorCorrosiveVolley);
                        m.AtkCd = volley.CooldownSeconds;
                        Vector3 aimDir = Flat(m.CastTargetPos - mp);
                        if (aimDir.sqrMagnitude < 0.04f) aimDir = dir;
                        FireCorrosiveVolley(m, aimDir.normalized, volley);
                        m.Rig?.PlayRecoil(0.95f);
                    }
                    m.ActiveSkillId = VaelMoraMobSkillId.None;
                }
                return;
            }

            bool hasLos = CombatLineOfSightAndDetour.HasCombatLineOfSight(mp, feet, m.T, _hero);
            if (!hasLos)
            {
                // Sem visão limpa: contorna a raiz/obstáculo até obter ângulo de tiro real!
                StepMobWithRig(m, mp, dir * (m.Def.MoveSpeed * dt), dt, feet);
                return;
            }

            // Skill 0 (Pesada): Morteiro Ácido parabólico com cratera tóxica persistente
            var skMortar = VaelMoraMobCombatRules.GetSkill(VaelMoraMobSkillId.AtiradorAcidMortar);
            if (m.SkillCd2 <= 0f && d >= skMortar.MinRangeMeters && d <= skMortar.MaxRangeMeters)
            {
                BeginVmSurfaceSkill(m, skMortar, feet, mp, dir);
                return;
            }

            // Skill 1 (Cadência): Vórtice Corrosivo (3 projéteis em leque + Corrosão de Armadura)
            var skVolley = VaelMoraMobCombatRules.GetSkill(VaelMoraMobSkillId.AtiradorCorrosiveVolley);
            if (m.AtkCd <= 0f && d <= skVolley.MaxRangeMeters)
            {
                BeginVmSurfaceSkill(m, skVolley, feet, mp, dir);
                return;
            }

            // Reposicionamento orgânico de rastejo (gira para onde rasteja, nunca patina de costas!)
            if (d < AtiradorMinRange)
            {
                float flankSign = UpdatePersistentFlankDir(m, dt);
                Vector3 retreat = (-dir * 0.78f + Vector3.Cross(Vector3.up, dir) * (flankSign * 0.45f)).normalized;
                StepMobWithRig(m, mp, retreat * (m.Def.MoveSpeed * 0.92f * dt), dt);
            }
            else if (d > AtiradorMaxRange)
            {
                StepMobWithRig(m, mp, dir * (m.Def.MoveSpeed * dt), dt, feet);
            }
            else
            {
                m.Rig?.SetMove(0f, 0f);
            }
        }

        // ---------------------------------------------------------------- Slime Bruto (Colosso Sísmico — Esmagamento Sísmico + Pulso Solar Prismático)
        private void TickSlimeBruto(SurfaceMob m, float d, Vector3 dir, Vector3 mp, Vector3 feet, float dt)
        {
            if (m.Telegraph)
            {
                m.Timer -= dt;
                m.Rig?.SetMove(0f, 0f);
                if (m.Timer <= 0f)
                {
                    m.Telegraph = false;
                    m.ActiveSkillName = null;
                    if (m.ActiveSkillId == VaelMoraMobSkillId.BrutoPrismaticNova)
                    {
                        var nova = VaelMoraMobCombatRules.GetSkill(VaelMoraMobSkillId.BrutoPrismaticNova);
                        m.SkillCd2 = nova.CooldownSeconds;
                        m.AtkCd = Mathf.Max(m.AtkCd, 1.5f);
                        var center = m.T.position;
                        SpawnCavernDecalBurst(nova.VfxDecalResourcePath, center, nova.RadiusOrWidthMeters * 0.65f, nova.RadiusOrWidthMeters * 2.15f, 0.85f, new Color(1.0f, 0.84f, 0.34f, 0.96f));
                        SpawnCrystalShardBurst(center + Vector3.up * 1.1f, new Color(1.0f, 0.80f, 0.25f), new Color(0.84f, 0.42f, 1.0f), 10);
                        _audio?.Play(_audio.Impact, 0.98f, 0.58f);
                        if (Vector3.Distance(Flat(center), Flat(feet)) <= nova.RadiusOrWidthMeters
                            && CombatLineOfSightAndDetour.HasCombatLineOfSight(center, feet, m.T, _hero))
                        {
                            DamageHero(MobHitOnHero(m, nova.DamageMultiplier), center);
                            ApplyCavernDebuffToHero(nova.StatusEffect, nova.StatusDurationSeconds, nova.ToastPt, nova.ToastEn);
                        }
                    }
                    else
                    {
                        var slam = VaelMoraMobCombatRules.GetSkill(VaelMoraMobSkillId.BrutoSeismicSlam);
                        m.AtkCd = slam.CooldownSeconds;
                        var c = m.T.position + m.T.forward * 1.25f;
                        SpawnCavernDecalBurst(slam.VfxDecalResourcePath, c, slam.RadiusOrWidthMeters * 1.25f, slam.RadiusOrWidthMeters * 2.08f, 0.90f, new Color(1.0f, 0.72f, 0.36f, 0.96f));
                        SpawnSeismicFissureRing(c, slam.RadiusOrWidthMeters);
                        _audio?.Play(_audio.Impact, 0.95f, 0.52f);
                        if (Vector3.Distance(Flat(c), Flat(feet)) <= slam.RadiusOrWidthMeters
                            && CombatLineOfSightAndDetour.HasCombatLineOfSight(mp, feet, m.T, _hero))
                        {
                            DamageHero(MobHitOnHero(m, slam.DamageMultiplier), c);
                            ApplyCavernDebuffToHero(slam.StatusEffect, slam.StatusDurationSeconds, slam.ToastPt, slam.ToastEn);
                        }
                    }
                    m.ActiveSkillId = VaelMoraMobSkillId.None;
                }
                return;
            }

            bool hasLos = CombatLineOfSightAndDetour.HasCombatLineOfSight(mp, feet, m.T, _hero);

            // Skill 1 (Nova Solar 360°): quando o herói entra em alcance de pressão (<= 6.4m) com linha de visão livre
            var skNova = VaelMoraMobCombatRules.GetSkill(VaelMoraMobSkillId.BrutoPrismaticNova);
            if (hasLos && m.SkillCd2 <= 0f && d <= skNova.MaxRangeMeters)
            {
                BeginVmSurfaceSkill(m, skNova, mp, mp, dir);
                return;
            }

            // Skill 0 (Esmagamento Sísmico): golpe brutal frontal com fissuras 3D e Atordoamento
            var skSlam = VaelMoraMobCombatRules.GetSkill(VaelMoraMobSkillId.BrutoSeismicSlam);
            if (hasLos && m.AtkCd <= 0f && d <= skSlam.MaxRangeMeters)
            {
                BeginVmSurfaceSkill(m, skSlam, mp + dir * 1.25f, mp, dir);
                return;
            }

            // Marcha colossal pesada (contorna raízes/paredes se estiver sem visão!)
            if (d > 3.25f || !hasLos)
                StepMobWithRig(m, mp, dir * (m.Def.MoveSpeed * dt), dt, feet);
            else
                m.Rig?.SetMove(0f, 0f);
        }

        // ---------------------------------------------------------------- Guardião de Cristal (Corte de Garras Glaciais + Prisão de Cristais Ancestrais)
        private void TickGuardiaoCristal(SurfaceMob m, float d, Vector3 dir, Vector3 mp, Vector3 feet, float dt)
        {
            if (m.Telegraph)
            {
                m.Timer -= dt;
                m.Rig?.SetMove(0f, 0f);
                if (m.Timer <= 0f)
                {
                    m.Telegraph = false;
                    m.ActiveSkillName = null;
                    if (m.ActiveSkillId == VaelMoraMobSkillId.GuardiaoCrystalPrison)
                    {
                        var prison = VaelMoraMobCombatRules.GetSkill(VaelMoraMobSkillId.GuardiaoCrystalPrison);
                        m.SkillCd2 = prison.CooldownSeconds;
                        m.AtkCd = Mathf.Max(m.AtkCd, 1.4f);
                        Vector3 prisonCenter = m.CastTargetPos;
                        SpawnCavernDecalBurst(prison.VfxDecalResourcePath, prisonCenter, prison.RadiusOrWidthMeters * 1.85f, prison.RadiusOrWidthMeters * 2.15f, 1.85f, new Color(0.55f, 0.90f, 1.0f, 0.96f));
                        SpawnCrystalPrisonMonoliths(prisonCenter, prison.RadiusOrWidthMeters);
                        _audio?.Play(_audio.Impact, 0.92f, 0.85f);
                        if (Vector3.Distance(Flat(prisonCenter), Flat(feet)) <= prison.RadiusOrWidthMeters
                            && CombatLineOfSightAndDetour.HasCombatLineOfSight(prisonCenter, feet, m.T, _hero))
                        {
                            DamageHero(MobHitOnHero(m, prison.DamageMultiplier), prisonCenter);
                            ApplyCavernDebuffToHero(prison.StatusEffect, prison.StatusDurationSeconds, prison.ToastPt, prison.ToastEn);
                        }
                    }
                    else
                    {
                        var cleave = VaelMoraMobCombatRules.GetSkill(VaelMoraMobSkillId.GuardiaoGlacialCleave);
                        m.AtkCd = cleave.CooldownSeconds;
                        Vector3 cleaveDir = Flat(m.CastTargetPos - mp);
                        if (cleaveDir.sqrMagnitude < 0.04f) cleaveDir = m.T.forward;
                        cleaveDir.Normalize();
                        SpawnSweepingFrostCleaveWave(cleave.VfxDecalResourcePath, m.T.position + cleaveDir * 1.1f, cleaveDir, cleave.RadiusOrWidthMeters);
                        SpawnCrystalShardBurst(m.T.position + cleaveDir * 2.1f + Vector3.up * 1.2f, new Color(0.32f, 0.92f, 1.0f), new Color(0.75f, 0.95f, 1.0f), 8);
                        _audio?.Play(_audio.Impact, 0.88f, 0.92f);
                        if (d <= cleave.RadiusOrWidthMeters
                            && Vector3.Angle(cleaveDir, dir) <= cleave.ConeHalfAngleDeg + 8f
                            && CombatLineOfSightAndDetour.HasCombatLineOfSight(mp, feet, m.T, _hero))
                        {
                            DamageHero(MobHitOnHero(m, cleave.DamageMultiplier), mp);
                            ApplyCavernDebuffToHero(cleave.StatusEffect, cleave.StatusDurationSeconds, cleave.ToastPt, cleave.ToastEn);
                        }
                    }
                    m.ActiveSkillId = VaelMoraMobSkillId.None;
                }
                return;
            }

            bool hasLos = CombatLineOfSightAndDetour.HasCombatLineOfSight(mp, feet, m.T, _hero);

            // Skill 1 (Prisão de Cristais Ancestrais): conjura 6 monolitos de safira sob o herói (3.2m .. 13.5m)
            var skPrison = VaelMoraMobCombatRules.GetSkill(VaelMoraMobSkillId.GuardiaoCrystalPrison);
            if (hasLos && m.SkillCd2 <= 0f && d >= skPrison.MinRangeMeters && d <= skPrison.MaxRangeMeters)
            {
                BeginVmSurfaceSkill(m, skPrison, feet, mp, dir);
                return;
            }

            // Skill 0 (Corte de Garras Glaciais): varredura glacial em cone frontal (<= 4.9m)
            var skCleave = VaelMoraMobCombatRules.GetSkill(VaelMoraMobSkillId.GuardiaoGlacialCleave);
            if (hasLos && m.AtkCd <= 0f && d <= skCleave.MaxRangeMeters)
            {
                BeginVmSurfaceSkill(m, skCleave, feet, mp, dir);
                return;
            }

            // Avanço imponente de guardião (contorna cobertura quando bloqueado)
            if (d > 3.15f || !hasLos)
                StepMobWithRig(m, mp, dir * (m.Def.MoveSpeed * dt), dt, feet);
            else
                m.Rig?.SetMove(0f, 0f);
        }

        // ---------------------------------------------------------------- Aracnídeo Ósseo (Flanqueador Ágil da Caverna)
        private void TickAracnideoOsseo(SurfaceMob m, float d, Vector3 dir, Vector3 mp, Vector3 feet, float dt)
        {
            if (m.DashT > 0f)
            {
                m.DashT -= dt;
                bool dashStepped = StepMob(m, mp, m.DashDir * OsseoPounceSpeed * dt, null, false);
                m.Rig?.SetMove(0f, 0f);
                if (!dashStepped)
                {
                    m.DashT = 0f;
                    return;
                }
                if (!m.DashHit
                    && Vector3.Distance(Flat(m.T.position), Flat(feet)) < 2.2f
                    && CombatLineOfSightAndDetour.HasCombatLineOfSight(m.T.position, feet, m.T, _hero))
                {
                    m.DashHit = true;
                    DamageHero(MobHitOnHero(m, 1.45f), m.T.position);
                    SpawnCavernDecalBurst(CavernVfxBoneNova, m.T.position, 2.4f, 3.8f, 0.55f, new Color(0.95f, 0.85f, 0.52f, 0.95f));
                    _audio?.Play(_audio.Impact, 0.78f, 1.15f);
                }
                if (m.DashT <= 0f && !m.DashHit)
                    SpawnCavernDecalBurst(CavernVfxBoneNova, m.T.position, 1.8f, 3.0f, 0.45f, new Color(0.88f, 0.76f, 0.44f, 0.80f));
                return;
            }

            if (m.Telegraph)
            {
                m.Timer -= dt;
                m.Rig?.SetMove(0f, 0f);
                if (m.Timer <= 0f)
                {
                    m.Telegraph = false;
                    m.ActiveSkillName = null;
                    if (m.ActiveSkillSlot == 1)
                    {
                        m.SkillCd2 = OsseoWebCooldown;
                        m.AtkCd = Mathf.Max(m.AtkCd, 1.1f);
                        FireCavernShot(m, m.CastTargetPos, OsseoWebSpeed, 1.05f, new Color(0.32f, 1.0f, 0.55f), 0.58f,
                            CavernHazardKind.WebTrap, OsseoWebRadius, OsseoWebDuration, explodeAtTarget: true);
                    }
                    else
                    {
                        m.AtkCd = OsseoPounceCooldown;
                        Vector3 pounceDir = Flat(m.CastTargetPos - mp);
                        m.DashDir = pounceDir.sqrMagnitude > 0.05f ? pounceDir.normalized : dir;
                        m.DashT = OsseoPounceDuration;
                        m.DashHit = false;
                        m.T.rotation = Quaternion.LookRotation(m.DashDir, Vector3.up);
                        m.Rig?.PlayLeap(OsseoPounceDuration, 1.25f);
                        _audio?.Play(_audio.Impact, 0.55f, 1.55f);
                    }
                }
                return;
            }

            bool hasLos = CombatLineOfSightAndDetour.HasCombatLineOfSight(mp, feet, m.T, _hero);
            if (!hasLos)
            {
                // Obstáculo bloqueando visão: contorna ao invés de pular/atirar na parede!
                StepMobWithRig(m, mp, dir * (m.Def.MoveSpeed * dt), dt, feet);
                return;
            }

            // Skill 1: Teia Venenosa (alcance médio: 5 m .. 14 m) — cria zona de lentidão + veneno no chão
            if (m.SkillCd2 <= 0f && d >= 5.0f && d <= 14.5f)
            {
                var webCol = new Color(0.28f, 0.96f, 0.54f, 0.96f);
                m.CastTargetPos = feet;
                BeginSkillTelegraph(m, OsseoWebTelegraph, 1, "Teia Venenosa", "Venom Web", CavernIconVenomWeb, webCol);
                ShowCavernEnemyRingTelegraph(feet, OsseoWebRadius, OsseoWebTelegraph, webCol, new Color(0.65f, 1.0f, 0.78f));
                return;
            }

            // Skill 0: Salto Ósseo (bote linear telegráfico)
            if (m.AtkCd <= 0f && d <= 9.2f)
            {
                var boneCol = new Color(0.98f, 0.72f, 0.24f, 0.96f);
                Vector3 end = mp + dir * Mathf.Clamp(d + 1.8f, 3.8f, OsseoPounceSpeed * OsseoPounceDuration + 1.2f);
                m.CastTargetPos = end;
                BeginSkillTelegraph(m, OsseoPounceTelegraph, 0, "Salto Ósseo", "Bone Pounce", CavernIconBonePounce, boneCol);
                ShowCavernEnemyLineTelegraph(mp, end, 1.1f, OsseoPounceTelegraph, boneCol);
                return;
            }

            // Movimentação de flanqueamento ágil em torno do herói (sem troca abrupta nem moonwalk)
            var flank = Vector3.Cross(Vector3.up, dir) * UpdatePersistentFlankDir(m, dt);
            Vector3 moveVec = d > 6.5f ? dir : (d < 3.4f ? flank * 0.85f - dir * 0.30f : dir * 0.50f + flank * 0.86f);
            float spd = m.Def.MoveSpeed * (d > 6.5f ? 1.0f : 0.84f);
            StepMobWithRig(m, mp, moveVec.normalized * spd * dt, dt, d > 6.5f ? feet : (Vector3?)null);
        }

        // ---------------------------------------------------------------- Matriarca Abissal (Elite Caster de Obsidiana)
        private void TickAracnideoVenenoCaverna(SurfaceMob m, float d, Vector3 dir, Vector3 mp, Vector3 feet, float dt)
        {
            if (m.Telegraph)
            {
                m.Timer -= dt;
                m.Rig?.SetMove(0f, 0f);
                if (m.Timer <= 0f)
                {
                    m.Telegraph = false;
                    m.ActiveSkillName = null;
                    if (m.ActiveSkillSlot == 0)
                    {
                        // Erupção de Espinhos Ósseos em anel 360° (8 espinhos físicos 3D + nova no chão + Veneno)
                        m.AtkCd = VenenoSpikesCooldown;
                        m.SkillCd2 = Mathf.Max(m.SkillCd2, 1.3f);
                        var center = m.T.position;
                        SpawnBoneSpikeRing(center, VenenoSpikesRadius);
                        SpawnCavernDecalBurst(CavernVfxBoneNova, center, VenenoSpikesRadius * 1.1f, VenenoSpikesRadius * 2.15f, 0.85f, new Color(0.76f, 0.34f, 1.0f, 0.95f));
                        _audio?.Play(_audio.Impact, 0.95f, 0.62f);
                        if (Vector3.Distance(Flat(center), Flat(feet)) <= VenenoSpikesRadius
                            && CombatLineOfSightAndDetour.HasCombatLineOfSight(center, feet, m.T, _hero))
                        {
                            DamageHero(MobHitOnHero(m, 1.75f), center);
                            ApplyCavernDebuffToHero(StatusEffectType.Poison, 4.5f, "ENVENENADO!", "POISONED!");
                        }
                    }
                    else
                    {
                        // Rajada de Ácido em leque (-18° / 0° / +18°) gerando 3 poças cáusticas
                        m.SkillCd2 = VenenoBarrageCooldown;
                        m.AtkCd = Mathf.Max(m.AtkCd, 1.2f);
                        Vector3 baseDir = Flat(m.CastTargetPos - mp);
                        if (baseDir.sqrMagnitude < 0.05f) baseDir = dir;
                        baseDir.Normalize();
                        float[] angles = { -18f, 0f, 18f };
                        float dist = Mathf.Clamp(Vector3.Distance(Flat(mp), Flat(m.CastTargetPos)), 6.5f, 13.5f);
                        for (int i = 0; i < angles.Length; i++)
                        {
                            Vector3 ray = Quaternion.Euler(0f, angles[i], 0f) * baseDir;
                            Vector3 land = mp + ray * dist;
                            FireCavernShot(m, land, VenenoBarrageSpeed, 1.25f, new Color(0.24f, 1.0f, 0.44f), 0.65f,
                                CavernHazardKind.AcidPool, VenenoAcidPoolRadius, VenenoAcidPoolDuration, explodeAtTarget: true);
                        }
                    }
                }
                return;
            }

            bool hasLos = CombatLineOfSightAndDetour.HasCombatLineOfSight(mp, feet, m.T, _hero);

            // Skill 0: Erupção de Espinhos quando o herói entra em curto/médio alcance (<= 6.2 m)
            if (hasLos && m.AtkCd <= 0f && d <= 6.2f)
            {
                var spikeCol = new Color(0.74f, 0.32f, 1.0f, 0.96f);
                m.CastTargetPos = mp;
                BeginSkillTelegraph(m, VenenoSpikesTelegraph, 0, "Erupção de Espinhos", "Bone Spike Nova", CavernIconBoneSpikes, spikeCol);
                ShowCavernEnemyRingTelegraph(mp, VenenoSpikesRadius, VenenoSpikesTelegraph, spikeCol, new Color(0.95f, 0.72f, 1.0f));
                return;
            }

            // Skill 1: Rajada de Ácido em cone (4 m .. 15 m)
            if (hasLos && m.SkillCd2 <= 0f && d >= 4.0f && d <= 15.5f)
            {
                var acidCol = new Color(0.22f, 0.98f, 0.46f, 0.96f);
                m.CastTargetPos = feet;
                BeginSkillTelegraph(m, VenenoBarrageTelegraph, 1, "Rajada de Ácido", "Venom Barrage", CavernIconVenomBarrage, acidCol);
                ShowCavernEnemyConeTelegraph(mp, dir, Mathf.Clamp(d + 2.5f, 8.5f, 14.5f), Mathf.Cos(VenenoBarrageHalfAngleDeg * Mathf.Deg2Rad), VenenoBarrageTelegraph, acidCol);
                return;
            }

            // Posicionamento tático: aproxima-se e contorna paredes/pilares quando bloqueada
            if (d > 4.6f || !hasLos)
                StepMobWithRig(m, mp, dir * (m.Def.MoveSpeed * dt), dt, feet);
            else
                m.Rig?.SetMove(0f, 0f);
        }

        private void BeginTelegraph(SurfaceMob m, float seconds)
        {
            m.Telegraph = true; m.Timer = seconds;
            m.Rig?.PlayAttack(seconds);
        }

        private void BeginSkillTelegraph(SurfaceMob m, float seconds, int skillSlot, string namePt, string nameEn, string iconResourcePath, Color barColor)
        {
            m.Telegraph = true;
            m.Timer = seconds;
            m.ActiveSkillSlot = skillSlot;
            m.ActiveSkillName = LocalizationCatalog.T(namePt, nameEn, Lang);
            m.ActiveSkillDuration = seconds;
            m.ActiveSkillIconPath = iconResourcePath;
            m.ActiveSkillColor = barColor;
            m.Rig?.PlayCast(seconds, barColor, skillSlot);
        }

        /// <summary>
        /// Inicia conjuração completa AAA para as 8 habilidades dos monstros de superfície da Fase 2 (Vael-Mora):
        /// popula barra de cast com moldura cristalina Vael-Mora + ícone 2D, aciona animação dedicada + brilho cristalino no rig
        /// e projeta telegrafia fiel de linha/cone/anel no chão.
        /// </summary>
        private void BeginVmSurfaceSkill(SurfaceMob m, VaelMoraMobSkillDef skill, Vector3 targetPos, Vector3 mp, Vector3 dir)
        {
            if (skill == null) return;
            var barColor = new Color(skill.AccentR, skill.AccentG, skill.AccentB, 0.96f);
            var hiColor = Color.Lerp(barColor, Color.white, 0.42f);
            m.CastTargetPos = targetPos;
            m.ActiveSkillId = skill.Id;
            BeginSkillTelegraph(m, skill.TelegraphSeconds, skill.SlotIndex, skill.NamePt, skill.NameEn, skill.IconResourcePath, barColor);

            switch (skill.Shape)
            {
                case VaelMoraSkillTelegraphShape.Line:
                    ShowCavernEnemyLineTelegraph(mp, targetPos, skill.RadiusOrWidthMeters, skill.TelegraphSeconds, barColor);
                    break;
                case VaelMoraSkillTelegraphShape.Cone:
                    ShowCavernEnemyConeTelegraph(mp, dir, skill.RadiusOrWidthMeters, Mathf.Cos(skill.ConeHalfAngleDeg * Mathf.Deg2Rad), skill.TelegraphSeconds, barColor);
                    break;
                case VaelMoraSkillTelegraphShape.RingSelf:
                    ShowCavernEnemyRingTelegraph(targetPos, skill.RadiusOrWidthMeters, skill.TelegraphSeconds, barColor, hiColor);
                    break;
                case VaelMoraSkillTelegraphShape.RingTarget:
                    ShowCavernEnemyRingTelegraph(targetPos, skill.RadiusOrWidthMeters, skill.TelegraphSeconds, barColor, hiColor);
                    break;
            }
        }

        private void ShowCavernEnemyRingTelegraph(Vector3 center, float radius, float seconds, Color primary, Color secondary)
        {
            if (!Application.isPlaying) return;
            var lr = TakeVmLine("cavern_enemy_ring", true);
            if (lr != null)
            {
                lr.startColor = lr.endColor = primary;
                lr.widthMultiplier = 0.11f;
                PlaceVmRing(lr, center, radius);
                _vmTelegraphs.Add(new VmTelegraph { Lr = lr, Left = Mathf.Max(0.15f, seconds) });
            }
            SkillWorldVfx.GroundTelegraph(center, radius, primary, secondary, Mathf.Max(0.18f, seconds));
        }

        private void ShowCavernEnemyLineTelegraph(Vector3 from, Vector3 to, float halfWidth, float seconds, Color color)
        {
            if (!Application.isPlaying) return;
            var lr = TakeVmLine("cavern_enemy_line", true);
            if (lr == null) return;
            lr.startColor = lr.endColor = color;
            lr.widthMultiplier = 0.11f;
            Vector3 d = to - from; d.y = 0f;
            Vector3 side = d.sqrMagnitude > 0.0001f ? new Vector3(-d.z, 0f, d.x).normalized * halfWidth : Vector3.right * halfWidth;
            Vector3 up = Vector3.up * 0.10f;
            VfxGroundAlign.LayLineFlat(lr, Vector3.up);
            lr.positionCount = 4;
            lr.SetPosition(0, from + side + up);
            lr.SetPosition(1, new Vector3(to.x, from.y, to.z) + side + up);
            lr.SetPosition(2, new Vector3(to.x, from.y, to.z) - side + up);
            lr.SetPosition(3, from - side + up);
            _vmTelegraphs.Add(new VmTelegraph { Lr = lr, Left = Mathf.Max(0.15f, seconds) });
        }

        private void ShowCavernEnemyConeTelegraph(Vector3 origin, Vector3 dir, float length, float cosHalf, float seconds, Color color)
        {
            if (!Application.isPlaying) return;
            var lr = TakeVmLine("cavern_enemy_cone", true);
            if (lr == null) return;
            lr.startColor = lr.endColor = color;
            lr.widthMultiplier = 0.11f;
            VfxGroundAlign.LayLineFlat(lr, Vector3.up);
            float half = Mathf.Acos(Mathf.Clamp(cosHalf, -1f, 1f));
            float baseYaw = Mathf.Atan2(dir.x, dir.z);
            int arcPts = lr.positionCount - 1;
            lr.SetPosition(0, origin + Vector3.up * 0.10f);
            for (int i = 0; i < arcPts; i++)
            {
                float a = baseYaw - half + (2f * half) * i / Mathf.Max(1, arcPts - 1);
                lr.SetPosition(i + 1, origin + new Vector3(Mathf.Sin(a) * length, 0.10f, Mathf.Cos(a) * length));
            }
            _vmTelegraphs.Add(new VmTelegraph { Lr = lr, Left = Mathf.Max(0.15f, seconds) });
        }

        private void FireMobShot(SurfaceMob m, Vector3 feet)
        {
            float h = MobHeight(m.Kind);
            var from = m.T.position + Vector3.up * h * 0.72f + m.T.forward * h * 0.4f;
            var aim = (feet + Vector3.up * 1.1f - from).normalized;
            var go = VaelMoraVisuals.Prim(PrimitiveType.Sphere, "FX_AcidGlob", World.SurfaceRoot, from, Vector3.one * 0.55f, VaelMoraVisuals.Fresnel("mob_acid_glob", new Color(0.4f, 1f, 0.35f), 0.85f), false);
            _mobShots.Add(new MobShot { T = go.transform, Vel = aim * AtiradorShotSpeed, Life = 1.6f, Def = m.Def, DepthLevelBonus = m.DepthLevelBonus });
            _audio?.Play(_audio.AcidHiss, 0.5f, 1.3f);
        }

        /// <summary>Slime Rápido — Estilhaços de Cristal: 5 agulhas 3D de cristal turquesa/violeta em leque veloz.</summary>
        private void FireCrystalSpineVolley(SurfaceMob m, Vector3 baseDir, VaelMoraMobSkillDef skill)
        {
            if (World == null || World.SurfaceRoot == null) return;
            float h = MobHeight(m.Kind);
            Vector3 from = m.T.position + Vector3.up * (h * 0.78f) + baseDir * 0.65f;
            float[] angles = { -24f, -12f, 0f, 12f, 24f };
            var needleMat = VaelMoraVisuals.Crystal("vm_rapido_crystal_needle", new Color(0.32f, 0.96f, 0.94f), new Color(0.68f, 0.42f, 1.0f));
            for (int i = 0; i < angles.Length; i++)
            {
                Vector3 ray = Quaternion.Euler(0f, angles[i], 0f) * baseDir;
                var rot = Quaternion.LookRotation(ray, Vector3.up) * Quaternion.Euler(0f, 0f, 45f);
                var go = VaelMoraVisuals.Prim(PrimitiveType.Cube, "FX_VmCrystalSpine_" + i, World.SurfaceRoot, from, new Vector3(0.16f, 0.16f, 0.95f), needleMat, false, rot);
                _mobShots.Add(new MobShot
                {
                    T = go.transform,
                    Vel = ray * 18.5f,
                    Life = 0.85f,
                    Def = m.Def,
                    DepthLevelBonus = m.DepthLevelBonus,
                    DmgMul = skill.DamageMultiplier,
                    ImpactStatus = skill.StatusEffect,
                    ImpactStatusDuration = skill.StatusDurationSeconds,
                    ToastPt = skill.ToastPt,
                    ToastEn = skill.ToastEn,
                    ImpactColor = new Color(0.58f, 0.78f, 1.0f, 0.95f)
                });
            }
            SpawnCrystalShardBurst(from, new Color(0.26f, 0.96f, 0.94f), new Color(0.68f, 0.42f, 1.0f), 5);
            _audio?.Play(_audio.Impact, 0.56f, 1.82f);
        }

        /// <summary>Slime Atirador — Morteiro Ácido: projétil balístico em arco alto que cria cratera ácida persistente.</summary>
        private void FireParabolicAcidMortar(SurfaceMob m, Vector3 targetPos, VaelMoraMobSkillDef skill)
        {
            if (World == null || World.SurfaceRoot == null) return;
            float h = MobHeight(m.Kind);
            Vector3 from = m.T.position + Vector3.up * (h * 0.86f) + m.T.forward * (h * 0.44f);
            float gy = ProbeGround(targetPos + Vector3.up * 2f, out bool found);
            Vector3 land = new Vector3(targetPos.x, found ? gy : targetPos.y, targetPos.z);
            var mat = VaelMoraVisuals.Fresnel("vm_acid_mortar_orb", new Color(0.32f, 1.0f, 0.42f), 0.95f);
            var go = VaelMoraVisuals.Prim(PrimitiveType.Sphere, "FX_VmAcidMortar", World.SurfaceRoot, from, Vector3.one * 0.72f, mat, false);

            _mobShots.Add(new MobShot
            {
                T = go.transform,
                IsParabolic = true,
                StartPos = from,
                TargetPos = land,
                FlightElapsed = 0f,
                FlightDuration = Mathf.Max(0.45f, skill.LeapDurationSeconds),
                ArcHeight = Mathf.Max(2.6f, skill.LeapArcHeightMeters),
                Life = skill.LeapDurationSeconds + 0.35f,
                Def = m.Def,
                DepthLevelBonus = m.DepthLevelBonus,
                DmgMul = skill.DamageMultiplier,
                SplashRadius = skill.RadiusOrWidthMeters,
                SpawnHazard = CavernHazardKind.VmAcidCrater,
                HazardRadius = skill.RadiusOrWidthMeters,
                HazardDuration = 4.8f,
                ExplodeAtTarget = true,
                ImpactStatus = skill.StatusEffect,
                ImpactStatusDuration = skill.StatusDurationSeconds,
                ToastPt = skill.ToastPt,
                ToastEn = skill.ToastEn,
                ImpactVfxPath = skill.VfxDecalResourcePath,
                ImpactColor = new Color(0.42f, 1.0f, 0.48f, 0.96f)
            });
            _audio?.Play(_audio.AcidHiss, 0.78f, 0.88f);
        }

        /// <summary>Slime Atirador — Vórtice Corrosivo: rajada de 3 esferas cáusticas esmeralda-violeta em leque (-16° / 0° / +16°).</summary>
        private void FireCorrosiveVolley(SurfaceMob m, Vector3 baseDir, VaelMoraMobSkillDef skill)
        {
            if (World == null || World.SurfaceRoot == null) return;
            float h = MobHeight(m.Kind);
            Vector3 from = m.T.position + Vector3.up * (h * 0.74f) + baseDir * (h * 0.45f);
            float[] angles = { -16f, 0f, 16f };
            var boltMat = VaelMoraVisuals.Fresnel("vm_corrosive_bolt", new Color(0.70f, 0.38f, 1.0f), 0.92f);
            for (int i = 0; i < angles.Length; i++)
            {
                Vector3 ray = Quaternion.Euler(0f, angles[i], 0f) * baseDir;
                var go = VaelMoraVisuals.Prim(PrimitiveType.Sphere, "FX_VmCorrosiveBolt_" + i, World.SurfaceRoot, from, new Vector3(0.46f, 0.46f, 0.68f), boltMat, false, Quaternion.LookRotation(ray, Vector3.up));
                _mobShots.Add(new MobShot
                {
                    T = go.transform,
                    Vel = ray * 16.5f,
                    Life = 1.05f,
                    Def = m.Def,
                    DepthLevelBonus = m.DepthLevelBonus,
                    DmgMul = skill.DamageMultiplier,
                    ImpactStatus = skill.StatusEffect,
                    ImpactStatusDuration = skill.StatusDurationSeconds,
                    ToastPt = skill.ToastPt,
                    ToastEn = skill.ToastEn,
                    ImpactVfxPath = skill.VfxDecalResourcePath,
                    ImpactColor = new Color(0.72f, 0.44f, 1.0f, 0.90f)
                });
            }
            _audio?.Play(_audio.AcidHiss, 0.68f, 1.25f);
        }

        private void FireCavernShot(SurfaceMob m, Vector3 targetPos, float speed, float dmgMul, Color color, float orbSize,
            CavernHazardKind hazard, float hazardRadius, float hazardDuration, bool explodeAtTarget)
        {
            float h = MobHeight(m.Kind);
            var from = m.T.position + Vector3.up * (h * 0.62f) + m.T.forward * (h * 0.42f);
            Vector3 toTarget = (targetPos + Vector3.up * 0.85f) - from;
            float dist = Mathf.Max(0.5f, toTarget.magnitude);
            Vector3 vel = (toTarget / dist) * speed;
            float life = Mathf.Clamp(dist / Mathf.Max(1f, speed) + 0.08f, 0.25f, 1.8f);
            string key = hazard == CavernHazardKind.WebTrap ? "cavern_web_orb" : "cavern_acid_bolt";
            var go = VaelMoraVisuals.Prim(PrimitiveType.Sphere, "FX_" + key, World.SurfaceRoot, from, Vector3.one * orbSize,
                VaelMoraVisuals.Fresnel(key, color, 0.92f), false);
            _mobShots.Add(new MobShot
            {
                T = go.transform,
                Vel = vel,
                Life = life,
                Def = m.Def,
                DepthLevelBonus = m.DepthLevelBonus,
                DmgMul = dmgMul,
                SpawnHazard = hazard,
                HazardRadius = hazardRadius,
                HazardDuration = hazardDuration,
                TargetPos = targetPos,
                ExplodeAtTarget = explodeAtTarget
            });
            _audio?.Play(_audio.AcidHiss, 0.58f, hazard == CavernHazardKind.WebTrap ? 1.45f : 1.05f);
        }

        private void TickMobShots(float dt, Vector3 feet)
        {
            for (int i = _mobShots.Count - 1; i >= 0; i--)
            {
                var s = _mobShots[i];
                if (s.T == null) { _mobShots.RemoveAt(i); continue; }
                s.Life -= dt;

                Vector3 prevPos = s.T.position;
                bool reachedTarget;
                bool hitWorldObstacle = false;
                Vector3 wallHit = prevPos;
                if (s.IsParabolic)
                {
                    s.FlightElapsed += dt;
                    float t01 = Mathf.Clamp01(s.FlightElapsed / Mathf.Max(0.15f, s.FlightDuration));
                    Vector3 flatPos = Vector3.Lerp(s.StartPos, s.TargetPos, t01);
                    float arcY = VaelMoraMobCombatRules.ComputeParabolicArcHeight(t01, s.ArcHeight);
                    s.T.position = new Vector3(flatPos.x, flatPos.y + arcY, flatPos.z);
                    s.T.Rotate(160f * dt, 220f * dt, 0f, Space.Self);
                    reachedTarget = t01 >= 1f;
                }
                else
                {
                    s.T.position += s.Vel * dt;
                    hitWorldObstacle = CombatLineOfSightAndDetour.SegmentHitsWorldObstacle(prevPos, s.T.position, out wallHit, _hero, null);
                    if (hitWorldObstacle)
                        s.T.position = wallHit;
                    reachedTarget = !hitWorldObstacle && s.ExplodeAtTarget && Vector3.Distance(Flat(s.T.position), Flat(s.TargetPos)) < 0.85f;
                }

                if (hitWorldObstacle)
                {
                    if (!string.IsNullOrEmpty(s.ImpactVfxPath))
                        SpawnCavernDecalBurst(s.ImpactVfxPath, wallHit, 0.9f, 1.8f, 0.35f, s.ImpactColor);
                    Destroy(s.T.gameObject);
                    _mobShots.RemoveAt(i);
                    continue;
                }

                bool directHit = !s.IsParabolic && Vector3.Distance(s.T.position, feet + Vector3.up * 1f) < 1.15f;
                bool splashHit = s.IsParabolic && reachedTarget && Vector3.Distance(Flat(s.TargetPos), Flat(feet)) <= Mathf.Max(1.6f, s.SplashRadius);

                if (directHit || splashHit)
                {
                    DamageHero(MobHitOnHero(s.Def, s.DmgMul, s.DepthLevelBonus), s.T.position);
                    if (s.ImpactStatus != StatusEffectType.None && s.ImpactStatusDuration > 0f)
                        ApplyCavernDebuffToHero(s.ImpactStatus, s.ImpactStatusDuration, s.ToastPt ?? "DEBUFF!", s.ToastEn ?? "DEBUFF!");
                    else if (s.SpawnHazard == CavernHazardKind.WebTrap)
                        ApplyCavernDebuffToHero(StatusEffectType.Slow, 2.8f, "PRESO NA TEIA!", "WEBBED!");
                    else if (s.SpawnHazard == CavernHazardKind.AcidPool || s.SpawnHazard == CavernHazardKind.VmAcidCrater)
                        ApplyCavernDebuffToHero(StatusEffectType.Poison, 3.8f, "ÁCIDO CÁUSTICO!", "ACID BURN!");
                }

                if (directHit || reachedTarget || s.Life <= 0f)
                {
                    Vector3 impactPos = directHit ? feet : (reachedTarget ? s.TargetPos : s.T.position);
                    if (s.SpawnHazard != CavernHazardKind.None)
                    {
                        SpawnCavernHazardZone(s.SpawnHazard, impactPos, s.HazardRadius, s.HazardDuration, s.Def, s.DepthLevelBonus);
                    }
                    else if (!string.IsNullOrEmpty(s.ImpactVfxPath) && (directHit || reachedTarget))
                    {
                        SpawnCavernDecalBurst(s.ImpactVfxPath, impactPos, 1.2f, 2.6f, 0.42f, s.ImpactColor);
                    }
                    if (s.IsParabolic)
                    {
                        SpawnCrystalShardBurst(impactPos + Vector3.up * 0.4f, new Color(0.32f, 1.0f, 0.42f), new Color(0.75f, 1.0f, 0.35f), 6);
                        _audio?.Play(_audio.AcidHiss, 0.82f, 0.76f);
                    }
                    Destroy(s.T.gameObject);
                    _mobShots.RemoveAt(i);
                }
            }
        }

        private void ApplyCavernDebuffToHero(StatusEffectType status, float seconds, string ptToast, string enToast)
        {
            if (InvulnerabilityGuard.IsInvulnerable) return;
            if (_heroUnit == null) return;
            MapStatusRules.ApplyOrRefresh(_heroUnit.Statuses, status, seconds);
            if (_hero != null)
                FloatingDamageNumberSystem.Spawn(_hero.position + Vector3.up * 2.0f, 0, DamagePopupKind.Status, false, false,
                    LocalizationCatalog.T(ptToast, enToast, Lang));
        }

        private static Texture2D LoadCavernDecalTexture(string resourcePath)
        {
            if (_cavernDecalTexCache.TryGetValue(resourcePath, out var cached)) return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            _cavernDecalTexCache[resourcePath] = tex;
            return tex;
        }

        private static Material CreateCavernDecalMaterial(string resourcePath, Color tint)
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit")
                  ?? Shader.Find("Sprites/Default")
                  ?? VaelMoraVisuals.UnlitShader;
            var mat = new Material(sh) { name = "VM_CavernDecal" };
            var tex = LoadCavernDecalTexture(resourcePath);
            if (tex != null)
            {
                tex.wrapMode = TextureWrapMode.Clamp;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            mat.renderQueue = 3040;
            return mat;
        }

        private void SpawnCavernHazardZone(CavernHazardKind kind, Vector3 pos, float radius, float duration, VaelMoraMobDef def, int depthLevelBonus = 0)
        {
            if (!Application.isPlaying || World == null || World.SurfaceRoot == null) return;
            float gy = ProbeGround(pos + Vector3.up * 2f, out bool found);
            Vector3 gp = new Vector3(pos.x, (found ? gy : pos.y) + 0.08f, pos.z);
            string texPath = kind == CavernHazardKind.WebTrap
                ? CavernVfxWebTrap
                : (kind == CavernHazardKind.VmAcidCrater ? VaelMoraMobCombatRules.VfxAcidCrater : CavernVfxAcidPool);
            Color tint = kind == CavernHazardKind.WebTrap
                ? new Color(0.75f, 1.0f, 0.85f, 0.92f)
                : (kind == CavernHazardKind.VmAcidCrater ? new Color(0.86f, 1.0f, 0.82f, 0.96f) : new Color(0.55f, 1.0f, 0.62f, 0.94f));
            var mat = CreateCavernDecalMaterial(texPath, tint);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = kind == CavernHazardKind.WebTrap ? "FX_CavernWebTrap" : (kind == CavernHazardKind.VmAcidCrater ? "FX_VmAcidCrater" : "FX_CavernAcidPool");
            quad.transform.SetParent(World.SurfaceRoot, false);
            quad.transform.position = gp;
            quad.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            quad.transform.localScale = Vector3.one * (radius * 2.05f);
            var col = quad.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            _cavernHazards.Add(new CavernHazardZone
            {
                Kind = kind,
                Go = quad,
                Mat = mat,
                Pos = gp,
                Radius = radius,
                Remaining = duration,
                Duration = duration,
                TickTimer = 0.25f,
                Def = def,
                DepthLevelBonus = depthLevelBonus,
                BaseTint = tint
            });
        }

        private void SpawnCavernDecalBurst(string texPath, Vector3 pos, float startDiameter, float endDiameter, float duration, Color tint)
        {
            if (!Application.isPlaying || World == null || World.SurfaceRoot == null) return;
            float gy = ProbeGround(pos + Vector3.up * 2f, out bool found);
            Vector3 gp = new Vector3(pos.x, (found ? gy : pos.y) + 0.11f, pos.z);
            var mat = CreateCavernDecalMaterial(texPath, tint);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "FX_CavernBurstDecal";
            quad.transform.SetParent(World.SurfaceRoot, false);
            quad.transform.position = gp;
            quad.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            quad.transform.localScale = Vector3.one * startDiameter;
            var col = quad.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            _cavernVfx.Add(new CavernTransientVfx
            {
                Go = quad,
                Mat = mat,
                Age = 0f,
                Duration = duration,
                BaseScale = startDiameter,
                EndScale = endDiameter,
                AnimKind = TransientVfxAnimKind.GroundDecalExpand,
                BasePos = gp,
                BaseTint = tint
            });
        }

        /// <summary>VFX direcional de rasgo de garra cristalina (Salto Predatório do Slime Rápido).</summary>
        private void SpawnDirectionalSlashBurst(string texPath, Vector3 pos, Vector3 forwardDir, float startDiameter, float endDiameter, float duration, Color tint)
        {
            if (!Application.isPlaying || World == null || World.SurfaceRoot == null) return;
            float gy = ProbeGround(pos + Vector3.up * 2f, out bool found);
            Vector3 gp = new Vector3(pos.x, (found ? gy : pos.y) + 0.65f, pos.z);
            var mat = CreateCavernDecalMaterial(texPath, tint);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "FX_VmClawSlash";
            quad.transform.SetParent(World.SurfaceRoot, false);
            quad.transform.position = gp;
            float yaw = Mathf.Atan2(forwardDir.x, forwardDir.z) * Mathf.Rad2Deg;
            quad.transform.rotation = Quaternion.Euler(58f, yaw, 0f);
            quad.transform.localScale = Vector3.one * startDiameter;
            var col = quad.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            _cavernVfx.Add(new CavernTransientVfx
            {
                Go = quad,
                Mat = mat,
                Age = 0f,
                Duration = duration,
                BaseScale = startDiameter,
                EndScale = endDiameter,
                AnimKind = TransientVfxAnimKind.GroundDecalExpand,
                BasePos = gp,
                BaseTint = tint
            });
        }

        /// <summary>Onda crescente glacial que avança pelo arco frontal (Corte de Garras Glaciais do Guardião de Cristal).</summary>
        private void SpawnSweepingFrostCleaveWave(string texPath, Vector3 origin, Vector3 dir, float reach)
        {
            if (!Application.isPlaying || World == null || World.SurfaceRoot == null) return;
            float gy = ProbeGround(origin + Vector3.up * 2f, out bool found);
            Vector3 gp = new Vector3(origin.x, (found ? gy : origin.y) + 0.85f, origin.z);
            var tint = new Color(0.68f, 0.96f, 1.0f, 0.96f);
            var mat = CreateCavernDecalMaterial(texPath, tint);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "FX_VmFrostCleaveWave";
            quad.transform.SetParent(World.SurfaceRoot, false);
            quad.transform.position = gp;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            quad.transform.rotation = Quaternion.Euler(78f, yaw, 0f);
            quad.transform.localScale = Vector3.one * 2.8f;
            var col = quad.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            _cavernVfx.Add(new CavernTransientVfx
            {
                Go = quad,
                Mat = mat,
                Age = 0f,
                Duration = 0.46f,
                BaseScale = 2.8f,
                EndScale = reach * 1.45f,
                AnimKind = TransientVfxAnimKind.SweepingCleaveWave,
                BasePos = gp,
                TravelDir = dir,
                TravelDistance = reach * 0.65f,
                BaseTint = tint
            });
        }

        /// <summary>Explosão radial de estilhaços 3D cristalinos para impacto de habilidades da Fase 2.</summary>
        private void SpawnCrystalShardBurst(Vector3 center, Color primary, Color secondary, int count)
        {
            if (!Application.isPlaying || World == null || World.SurfaceRoot == null) return;
            var rootGo = new GameObject("FX_VmCrystalShardBurst");
            rootGo.transform.SetParent(World.SurfaceRoot, false);
            rootGo.transform.position = center;
            var matA = VaelMoraVisuals.Crystal("vm_shard_a", primary, primary * 1.5f);
            var matB = VaelMoraVisuals.Crystal("vm_shard_b", secondary, secondary * 1.5f);

            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + 0.3f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0.35f + (i % 3) * 0.18f, Mathf.Sin(ang)).normalized;
                Quaternion rot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, 45f);
                VaelMoraVisuals.Prim(PrimitiveType.Cube, "Shard_" + i, rootGo.transform,
                    dir * 0.45f, new Vector3(0.14f, 0.14f, 0.58f), (i % 2 == 0) ? matA : matB, false, rot);
            }

            _cavernVfx.Add(new CavernTransientVfx
            {
                Go = rootGo,
                Age = 0f,
                Duration = 0.52f,
                BaseScale = 0.85f,
                EndScale = 2.85f,
                AnimKind = TransientVfxAnimKind.CrystalShardBurst,
                BasePos = center,
                BaseTint = Color.white
            });
        }

        /// <summary>Erige 6 fissuras prismáticas 3D em obsidiana-âmbar ao redor do impacto (Esmagamento Sísmico do Slime Bruto).</summary>
        private void SpawnSeismicFissureRing(Vector3 center, float radius)
        {
            if (!Application.isPlaying || World == null || World.SurfaceRoot == null) return;
            float gy = ProbeGround(center + Vector3.up * 2f, out bool found);
            Vector3 rootPos = new Vector3(center.x, found ? gy : center.y, center.z);
            var ringGo = new GameObject("FX_VmSeismicFissureRing");
            ringGo.transform.SetParent(World.SurfaceRoot, false);
            ringGo.transform.position = rootPos;

            var rockMat = VaelMoraVisuals.Lit("vm_seismic_rock_3d", new Color(0.15f, 0.13f, 0.20f), 0.38f, 0.18f, new Color(0.55f, 0.25f, 0.08f));
            var crystalMat = VaelMoraVisuals.Crystal("vm_seismic_prism_3d", new Color(1.0f, 0.68f, 0.22f), new Color(1.4f, 0.85f, 0.28f));

            const int count = 6;
            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)count) * Mathf.PI * 2f + 0.15f;
                float r = radius * 0.72f;
                Vector3 localOffset = new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                Quaternion tilt = Quaternion.Euler(Mathf.Sin(ang) * -22f, -ang * Mathf.Rad2Deg, Mathf.Cos(ang) * 22f);
                VaelMoraVisuals.Prim(PrimitiveType.Cube, "Slab_" + i, ringGo.transform,
                    localOffset + Vector3.up * 0.95f, new Vector3(0.55f, 1.85f, 0.38f), rockMat, false, tilt);
                VaelMoraVisuals.Prim(PrimitiveType.Cube, "Prism_" + i, ringGo.transform,
                    localOffset + Vector3.up * 1.95f, new Vector3(0.28f, 1.05f, 0.28f), crystalMat, false, tilt * Quaternion.Euler(0f, 45f, 0f));
            }

            _cavernVfx.Add(new CavernTransientVfx
            {
                Go = ringGo,
                Age = 0f,
                Duration = 1.15f,
                BaseScale = 1f,
                EndScale = 1f,
                AnimKind = TransientVfxAnimKind.EruptingSpikeRing,
                BasePos = rootPos,
                BaseTint = Color.white
            });
        }

        /// <summary>Erige 6 monolitos de cristal safira ao redor do alvo (Prisão de Cristais Ancestrais do Guardião de Cristal).</summary>
        private void SpawnCrystalPrisonMonoliths(Vector3 center, float radius)
        {
            if (!Application.isPlaying || World == null || World.SurfaceRoot == null) return;
            float gy = ProbeGround(center + Vector3.up * 2f, out bool found);
            Vector3 rootPos = new Vector3(center.x, found ? gy : center.y, center.z);
            var ringGo = new GameObject("FX_VmCrystalPrisonMonoliths");
            ringGo.transform.SetParent(World.SurfaceRoot, false);
            ringGo.transform.position = rootPos;

            var pillarMat = VaelMoraVisuals.Crystal("vm_prison_sapphire_3d", new Color(0.26f, 0.72f, 1.0f), new Color(0.45f, 1.15f, 1.65f));
            var coreMat = VaelMoraVisuals.Crystal("vm_prison_icecore_3d", new Color(0.76f, 0.96f, 1.0f), new Color(1.0f, 1.45f, 1.8f));

            const int count = 6;
            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)count) * Mathf.PI * 2f;
                float r = radius * 0.76f;
                Vector3 localOffset = new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                // Inclinados levemente para dentro formando uma jaula cristalina!
                Quaternion inwardTilt = Quaternion.Euler(Mathf.Sin(ang) * 16f, -ang * Mathf.Rad2Deg, -Mathf.Cos(ang) * 16f);
                VaelMoraVisuals.Prim(PrimitiveType.Cube, "Monolith_" + i, ringGo.transform,
                    localOffset + Vector3.up * 1.45f, new Vector3(0.44f, 2.85f, 0.44f), pillarMat, false, inwardTilt * Quaternion.Euler(0f, 45f, 0f));
                VaelMoraVisuals.Prim(PrimitiveType.Cube, "Spire_" + i, ringGo.transform,
                    localOffset + Vector3.up * 2.85f, new Vector3(0.22f, 0.95f, 0.22f), coreMat, false, inwardTilt * Quaternion.Euler(0f, 45f, 0f));
            }

            _cavernVfx.Add(new CavernTransientVfx
            {
                Go = ringGo,
                Age = 0f,
                Duration = 2.15f,
                BaseScale = 1f,
                EndScale = 1f,
                AnimKind = TransientVfxAnimKind.CrystalPrisonRing,
                BasePos = rootPos,
                BaseTint = Color.white
            });
        }

        /// <summary>Erige um anel físico de 8 espinhos 3D de obsidiana-osso ao redor da Matriarca durante Erupção de Espinhos.</summary>
        private void SpawnBoneSpikeRing(Vector3 center, float radius)
        {
            if (!Application.isPlaying || World == null || World.SurfaceRoot == null) return;
            float gy = ProbeGround(center + Vector3.up * 2f, out bool found);
            Vector3 rootPos = new Vector3(center.x, found ? gy : center.y, center.z);
            var ringGo = new GameObject("FX_CavernBoneSpikeRing");
            ringGo.transform.SetParent(World.SurfaceRoot, false);
            ringGo.transform.position = rootPos;

            var spikeMat = VaelMoraVisuals.Lit("cavern_bone_spike_3d", new Color(0.16f, 0.13f, 0.22f), 0.72f, 0.25f, new Color(0.45f, 0.18f, 0.85f));
            var tipMat = VaelMoraVisuals.Crystal("cavern_bone_spike_tip", new Color(0.35f, 0.95f, 0.62f), new Color(0.45f, 1.45f, 0.88f));

            const int count = 8;
            for (int i = 0; i < count; i++)
            {
                float ang = (i / (float)count) * Mathf.PI * 2f + 0.2f;
                float r = radius * 0.78f;
                Vector3 localOffset = new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                Quaternion tilt = Quaternion.Euler(Mathf.Sin(ang) * -18f, -ang * Mathf.Rad2Deg, Mathf.Cos(ang) * 18f);
                VaelMoraVisuals.Prim(PrimitiveType.Cylinder, "Spike_" + i, ringGo.transform,
                    localOffset + Vector3.up * 1.15f, new Vector3(0.42f, 1.35f, 0.42f), spikeMat, false, tilt);
                VaelMoraVisuals.Prim(PrimitiveType.Cube, "SpikeTip_" + i, ringGo.transform,
                    localOffset + Vector3.up * 2.25f, new Vector3(0.24f, 0.85f, 0.24f), tipMat, false, tilt * Quaternion.Euler(0f, 45f, 0f));
            }

            _cavernVfx.Add(new CavernTransientVfx
            {
                Go = ringGo,
                Age = 0f,
                Duration = 1.05f,
                BaseScale = 1f,
                EndScale = 1f,
                AnimKind = TransientVfxAnimKind.EruptingSpikeRing,
                BasePos = rootPos,
                BaseTint = Color.white
            });
        }

        private void TickCavernHazards(float dt, Vector3 feet)
        {
            // 1. Zonas persistentes (Teia Venenosa + Poças de Ácido da Caverna + Crateras Ácidas do Slime Atirador)
            for (int i = _cavernHazards.Count - 1; i >= 0; i--)
            {
                var h = _cavernHazards[i];
                h.Remaining -= dt;
                if (h.Remaining <= 0f || h.Go == null)
                {
                    if (h.Go != null) Destroy(h.Go);
                    if (h.Mat != null) Destroy(h.Mat);
                    _cavernHazards.RemoveAt(i);
                    continue;
                }

                // Pulso orgânico + fade-out nos últimos 0.8 s
                float fade = Mathf.Clamp01(h.Remaining / 0.8f);
                float pulse = 1f + 0.035f * Mathf.Sin(Time.time * 5.2f + i);
                h.Go.transform.localScale = Vector3.one * (h.Radius * 2.05f * pulse);
                if (h.Mat != null)
                {
                    Color c = h.BaseTint;
                    c.a = h.BaseTint.a * fade;
                    if (h.Mat.HasProperty("_BaseColor")) h.Mat.SetColor("_BaseColor", c);
                    if (h.Mat.HasProperty("_Color")) h.Mat.SetColor("_Color", c);
                }

                h.TickTimer -= dt;
                if (h.TickTimer <= 0f && Mode == VmMode.Surface)
                {
                    bool inZone = Vector3.Distance(Flat(feet), Flat(h.Pos)) <= h.Radius;
                    if (inZone)
                    {
                        h.TickTimer = h.Kind == CavernHazardKind.WebTrap ? 1.0f : 0.85f;
                        float mult = h.Kind == CavernHazardKind.WebTrap ? 0.35f : 0.42f;
                        if (h.Def != null) DamageHero(MobHitOnHero(h.Def, mult, h.DepthLevelBonus), h.Pos);
                        if (h.Kind == CavernHazardKind.WebTrap)
                            ApplyCavernDebuffToHero(StatusEffectType.Slow, 2.4f, "LENTIDÃO (TEIA)", "WEB SLOW");
                        else
                            ApplyCavernDebuffToHero(StatusEffectType.Poison, 3.2f, "VENENO ÁCIDO", "ACID POISON");
                    }
                    else
                    {
                        h.TickTimer = 0.15f;
                    }
                }
            }

            // 2. VFX transitórios AAA (Decals explosivos, Espinhos/Fissuras 3D, Prisão de Cristal, Onda Glacial e Estilhaços)
            for (int i = _cavernVfx.Count - 1; i >= 0; i--)
            {
                var v = _cavernVfx[i];
                v.Age += dt;
                if (v.Age >= v.Duration || v.Go == null)
                {
                    if (v.Go != null) Destroy(v.Go);
                    if (v.Mat != null) Destroy(v.Mat);
                    _cavernVfx.RemoveAt(i);
                    continue;
                }

                float t = Mathf.Clamp01(v.Age / Mathf.Max(0.05f, v.Duration));
                switch (v.AnimKind)
                {
                    case TransientVfxAnimKind.EruptingSpikeRing:
                    case TransientVfxAnimKind.CrystalPrisonRing:
                    {
                        float holdEnd = v.AnimKind == TransientVfxAnimKind.CrystalPrisonRing ? 0.82f : 0.72f;
                        float rise = t < 0.16f ? Mathf.SmoothStep(0f, 1f, t / 0.16f)
                                   : (t > holdEnd ? Mathf.SmoothStep(1f, 0f, (t - holdEnd) / (1f - holdEnd)) : 1f);
                        float depth = v.AnimKind == TransientVfxAnimKind.CrystalPrisonRing ? 2.6f : 2.2f;
                        v.Go.transform.position = v.BasePos + Vector3.down * ((1f - rise) * depth);
                        v.Go.transform.localScale = new Vector3(1f, Mathf.Max(0.05f, rise), 1f);
                        break;
                    }

                    case TransientVfxAnimKind.SweepingCleaveWave:
                    {
                        float ease = 1f - (1f - t) * (1f - t);
                        v.Go.transform.position = v.BasePos + v.TravelDir * (v.TravelDistance * ease);
                        v.Go.transform.localScale = Vector3.one * Mathf.Lerp(v.BaseScale, v.EndScale, ease);
                        if (v.Mat != null)
                        {
                            Color c = v.BaseTint;
                            c.a = v.BaseTint.a * (1f - t * t);
                            if (v.Mat.HasProperty("_BaseColor")) v.Mat.SetColor("_BaseColor", c);
                            if (v.Mat.HasProperty("_Color")) v.Mat.SetColor("_Color", c);
                        }
                        break;
                    }

                    case TransientVfxAnimKind.CrystalShardBurst:
                    {
                        float ease = 1f - (1f - t) * (1f - t);
                        float sc = Mathf.Lerp(v.BaseScale, v.EndScale, ease);
                        float shrink = t > 0.65f ? Mathf.Clamp01(1f - (t - 0.65f) / 0.35f) : 1f;
                        v.Go.transform.position = v.BasePos + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.65f);
                        v.Go.transform.localScale = Vector3.one * (sc * Mathf.Max(0.05f, shrink));
                        v.Go.transform.Rotate(0f, 120f * dt, 0f, Space.World);
                        break;
                    }

                    default: // GroundDecalExpand
                    {
                        float ease = 1f - (1f - t) * (1f - t);
                        v.Go.transform.localScale = Vector3.one * Mathf.Lerp(v.BaseScale, v.EndScale, ease);
                        if (v.Mat != null)
                        {
                            Color c = v.BaseTint;
                            c.a = v.BaseTint.a * (1f - t);
                            if (v.Mat.HasProperty("_BaseColor")) v.Mat.SetColor("_BaseColor", c);
                            if (v.Mat.HasProperty("_Color")) v.Mat.SetColor("_Color", c);
                        }
                        break;
                    }
                }
            }
        }

        private void SlamFx(Vector3 c, float r)
        {
            float gy = ProbeGround(c, out bool f);
            var fx = VaelMoraVisuals.Prim(PrimitiveType.Cylinder, "FX_BrutoSlam", World.SurfaceRoot, new Vector3(c.x, (f ? gy : c.y) + 0.05f, c.z), new Vector3(r * 2f, 0.04f, r * 2f), VaelMoraVisuals.Transparent("bruto_slam", new Color(0.5f, 1f, 0.4f, 0.35f), new Color(0.3f, 0.9f, 0.3f)), false);
            Destroy(fx, 0.35f);
            _audio?.Play(_audio.Impact, 0.8f, 0.6f);
        }

        /// <summary>Mortos com rig tocam a morte e só então somem.</summary>
        private void TickMobDeaths(float dt)
        {
            foreach (var m in SurfaceMobs)
            {
                if (m.Alive || m.DeathT <= 0f) continue;
                m.DeathT -= dt;
                if (m.DeathT <= 0f) m.T.gameObject.SetActive(false);
            }
        }

        /// <summary>Luz local da Criatura da Fossa: verde-água, do lado da câmera do labirinto (−Z), sem sombra — recorta a silhueta contra as rochas.</summary>
        public static Light AddFossaLight(Transform root)
        {
            var lgo = new GameObject("FossaBioluz");
            lgo.transform.SetParent(root, false);
            lgo.transform.localPosition = new Vector3(0f, 0.6f, -2.2f);
            var l = lgo.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(0.30f, 1f, 0.85f); l.range = 8f; l.intensity = 5f;
            l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel;
            return l;
        }
    }
}
