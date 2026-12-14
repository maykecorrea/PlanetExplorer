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

        private enum CavernHazardKind { None, WebTrap, AcidPool }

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
            public bool IsSpikeRing;
            public Vector3 BasePos;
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
            Vector3 target; float speed;
            if (m.Patrol != null && m.Patrol.Length > 1)
            {
                if (m.PatrolWait > 0f) { m.PatrolWait -= dt; m.Rig?.SetMove(0f); return; }
                target = m.Patrol[m.PatrolIdx % m.Patrol.Length];
                if (Vector3.Distance(Flat(target), Flat(mp)) < 1.2f) { m.PatrolIdx++; m.PatrolWait = 1.2f + (m.PatrolIdx % 3) * 0.6f; m.Rig?.SetMove(0f); return; }
                speed = m.Def.MoveSpeed * (m.Kind == VaelMoraMobKind.SlimeRapido ? 0.35f : 0.5f);
            }
            else
            {
                target = m.Home;
                if (Vector3.Distance(Flat(target), Flat(mp)) < 1.5f) { m.Rig?.SetMove(0f); return; }
                speed = m.Def.MoveSpeed * 0.6f;
            }
            var to = Flat(target - mp);
            if (to.sqrMagnitude > 0.01f) m.T.rotation = Quaternion.Slerp(m.T.rotation, Quaternion.LookRotation(to.normalized), 1f - Mathf.Exp(-4f * dt));
            float moved = StepMob(m, mp, to.normalized * speed * dt, target) ? speed : 0f;
            m.Rig?.SetMove(moved);
        }

        private static int _navAStarFrame = -1;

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

        /// <summary>Célula proibida para este mob agora: regras do mapa + degrau/queda + colisores reais (troncos, colunas, destroços).</summary>
        private bool MobCellBlocked(SurfaceMob m, VmVec2 p)
        {
            if (m.CoreBlocked(p)) return true;
            var w = new Vector3(p.X, m.NavY, p.Z);
            float gy = ProbeGround(w, out bool f);
            if (!f || gy - m.NavY > 1f || m.NavY - gy > 3f) return true;
            float r = Mathf.Min(m.Body, 0.8f);
            return Physics.CheckCapsule(new Vector3(p.X, gy + 0.6f + r, p.Z), new Vector3(p.X, gy + 1.8f, p.Z), r, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        /// <summary>
        /// Anda no chão; com <paramref name="goal"/> (perseguição/ronda) e linha reta bloqueada, segue um caminho A* (refeito a cada 0,75 s
        /// ou se o alvo andou 3 m) — contorna a Trilha Elevada de Raízes, destroços e pilares da Caverna. Sempre passa pelo desvio local (leque) antes de pisar.
        /// <paramref name="steer"/> = false (investida): só reto. Devolve false se não andou.
        /// </summary>
        private bool StepMob(SurfaceMob m, Vector3 mp, Vector3 step, Vector3? goal = null, bool steer = true)
        {
            if (m.CellBlocked == null) InitMobNav(m);
            var fs = Flat(step); float len = fs.magnitude;
            if (len < 1e-5f) return false;
            m.NavY = mp.y;
            var pos = new VmVec2(mp.x, mp.z);
            var desired = new VmVec2(fs.x, fs.z);
            m.Detouring = false;
            if (goal.HasValue && steer)
            {
                var g = new VmVec2(goal.Value.x, goal.Value.z);
                if (Time.time - m.LineT > 0.25f) { m.LineT = Time.time; m.LineOk = VaelMoraMobSteering.LineClear(pos, g, m.CoreBlocked); }
                if (!m.LineOk && !m.CoreBlocked(g))
                {
                    float retry = m.PathReached ? 0.75f : 2.5f;
                    bool stale = m.Path == null || Time.time - m.PathTime > retry || VmVec2.Distance(m.PathGoal, g) > 3f;
                    if (stale && _navAStarFrame != Time.frameCount)
                    {   // no máximo 1 A* por quadro no mapa todo
                        _navAStarFrame = Time.frameCount;
                        m.Path = VaelMoraMobSteering.FindPath(pos, g, m.CoreBlocked); m.PathIdx = 0; m.PathTime = Time.time; m.PathGoal = g;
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
            VmVec2 next;
            if (m.CoreBlocked(pos) && !VaelMoraLayout.IsAcidWater(pos))
            {   // começou encostado num obstáculo/parede (empurrão/hit): só aceita passo que recupere posição válida
                next = pos + desired;
                if (IsCavernArachnidMob(m.Kind))
                {
                    if (IsCavernMobBlocked(next, m.Body))
                    {
                        var home2 = new VmVec2(m.Home.x, m.Home.z);
                        var back = home2 - pos;
                        if (back.Length > 0.05f) next = pos + back * (len / back.Length);
                        else return false;
                    }
                    if (VaelMoraLayout.IsAcidWater(next) || VaelMoraLayout.IsChasm(next)) return false;
                }
                else
                {
                    if (VaelMoraMobObstacles.Clearance(next) < VaelMoraMobObstacles.Clearance(pos)) next = pos + VaelMoraMobSteering.Rotate(desired, 180f);
                    if (VaelMoraLayout.IsAcidWater(next) || VaelMoraLayout.IsChasm(next) || VaelMoraMobPlacement.IsForbidden(next)) return false;
                }
            }
            else if (steer)
            {
                int side = m.SteerSide;
                bool ok = VaelMoraMobSteering.Choose(pos, desired, len, Mathf.Max(len, 1.4f), ref side, m.CellBlocked, out next);
                m.SteerSide = side;
                if (!ok) return false;
            }
            else
            {
                next = pos + desired;
                if (m.CellBlocked(next)) return false;
            }
            float gy = ProbeGround(new Vector3(next.X, mp.y, next.Z), out bool f);
            if (!f) return false;
            var np = new Vector3(next.X, gy, next.Z);
            m.MoveDir = Flat(np - mp);
            if ((next - (pos + desired)).Length > 0.01f) m.Detouring = true;
            m.T.position = np;
            return true;
        }

        // ---------------------------------------------------------------- comportamento em combate (fase 3 + Caverna da Serpente)
        private void TickPhase3Mob(SurfaceMob m, float d, Vector3 to, Vector3 mp, Vector3 feet, float dt)
        {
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
                    if (m.DashT > 0f)
                    {
                        m.DashT -= dt;
                        StepMob(m, mp, m.DashDir * RapidoDashSpeed * dt, null, false);
                        m.Rig?.SetMove(RapidoDashSpeed);
                        if (!m.DashHit && Vector3.Distance(m.T.position, feet) < 1.7f) { m.DashHit = true; DamageHero(MobHitOnHero(m, 1.5f), m.T.position); }
                        return;
                    }
                    if (m.Telegraph)
                    {
                        m.Timer -= dt; m.Rig?.SetMove(0f);
                        if (m.Timer <= 0f) { m.Telegraph = false; m.ActiveSkillName = null; m.DashT = RapidoDashTime; m.DashDir = dir; m.DashHit = false; m.AtkCd = RapidoDashCooldown; }
                        return;
                    }
                    if (m.AtkCd <= 0f && d > 2.5f && d < 8f) { BeginSkillTelegraph(m, RapidoTelegraph, 0, "Investida Veloz", "Swift Lunge", null, new Color(0.42f, 0.96f, 0.52f)); return; }
                    if (m.AtkCd <= 0f && d <= 2.5f) { BeginSkillTelegraph(m, RapidoTelegraph * 0.8f, 0, "Investida Veloz", "Swift Lunge", null, new Color(0.42f, 0.96f, 0.52f)); return; }
                    var side = Vector3.Cross(Vector3.up, dir) * (Mathf.Sin(Time.time * 0.7f + m.Home.x) > 0f ? 1f : -1f);
                    var want = d > 6f ? dir : (d < 4f ? -dir * 0.6f + side : side);
                    m.Rig?.SetMove(StepMob(m, mp, want.normalized * m.Def.MoveSpeed * 0.8f * dt, d > 6f ? feet : (Vector3?)null) ? m.Def.MoveSpeed * 0.8f : 0f);
                    return;

                case VaelMoraMobKind.SlimeAtirador:
                    if (m.Telegraph)
                    {
                        m.Timer -= dt; m.Rig?.SetMove(0f);
                        if (m.Timer <= 0f) { m.Telegraph = false; m.ActiveSkillName = null; m.AtkCd = AtiradorCooldown; FireMobShot(m, feet); }
                        return;
                    }
                    if (d < AtiradorMinRange) { m.Rig?.SetMove(StepMob(m, mp, -dir * m.Def.MoveSpeed * dt) ? m.Def.MoveSpeed : 0f); }
                    else if (d > AtiradorMaxRange) { m.Rig?.SetMove(StepMob(m, mp, dir * m.Def.MoveSpeed * dt, feet) ? m.Def.MoveSpeed : 0f); }
                    else m.Rig?.SetMove(0f);
                    if (m.AtkCd <= 0f && d <= AtiradorMaxRange + 2f)
                        BeginSkillTelegraph(m, AtiradorTelegraph, 0, "Disparo Ácido", "Acid Spit", null, new Color(0.32f, 0.96f, 0.42f));
                    return;

                case VaelMoraMobKind.SlimeBruto:
                    if (m.Telegraph)
                    {
                        m.Timer -= dt; m.Rig?.SetMove(0f);
                        if (m.Timer <= 0f)
                        {
                            m.Telegraph = false; m.ActiveSkillName = null; m.AtkCd = BrutoSlamCooldown;
                            var c = m.T.position + m.T.forward * 1.2f;
                            SlamFx(c, BrutoSlamRadius);
                            if (Vector3.Distance(Flat(c), Flat(feet)) < BrutoSlamRadius) DamageHero(MobHitOnHero(m, 1.6f), c);
                        }
                        return;
                    }
                    if (d > 3.40f) m.Rig?.SetMove(StepMob(m, mp, dir * m.Def.MoveSpeed * dt, feet) ? m.Def.MoveSpeed : 0f);
                    else if (d < 2.65f) m.Rig?.SetMove(StepMob(m, mp, -dir * (m.Def.MoveSpeed * 0.45f * dt)) ? m.Def.MoveSpeed * 0.45f : 0f);
                    else m.Rig?.SetMove(0f);
                    if (m.AtkCd <= 0f && d < 4.10f)
                        BeginSkillTelegraph(m, BrutoSlamTelegraph, 0, "Esmagamento Bruto", "Brute Slam", null, new Color(0.95f, 0.56f, 0.18f));
                    return;

                default: // Guardião de Cristal: garras em arco à frente
                    if (m.Telegraph)
                    {
                        m.Timer -= dt; m.Rig?.SetMove(0f);
                        if (m.Timer <= 0f)
                        {
                            m.Telegraph = false; m.ActiveSkillName = null; m.AtkCd = CombatTuning.FasterSeconds(1.9f);
                            if (d < GuardiaoReach && Vector3.Angle(m.T.forward, dir) < 70f) DamageHero(MobHitOnHero(m, 1.25f), mp);
                        }
                        return;
                    }
                    if (d > 3.15f) m.Rig?.SetMove(StepMob(m, mp, dir * m.Def.MoveSpeed * dt, feet) ? m.Def.MoveSpeed : 0f);
                    else if (d < 2.50f) m.Rig?.SetMove(StepMob(m, mp, -dir * (m.Def.MoveSpeed * 0.45f * dt)) ? m.Def.MoveSpeed * 0.45f : 0f);
                    else m.Rig?.SetMove(0f);
                    if (m.AtkCd <= 0f && d < GuardiaoReach - 0.3f)
                        BeginSkillTelegraph(m, GuardiaoTelegraph, 0, "Corte Cristalino", "Crystal Cleave", null, new Color(0.32f, 0.88f, 1.0f));
                    return;
            }
        }

        // ---------------------------------------------------------------- Aracnídeo Ósseo (Flanqueador Ágil da Caverna)
        private void TickAracnideoOsseo(SurfaceMob m, float d, Vector3 dir, Vector3 mp, Vector3 feet, float dt)
        {
            if (m.DashT > 0f)
            {
                m.DashT -= dt;
                StepMob(m, mp, m.DashDir * OsseoPounceSpeed * dt, null, false);
                m.Rig?.SetMove(OsseoPounceSpeed);
                if (!m.DashHit && Vector3.Distance(Flat(m.T.position), Flat(feet)) < 2.2f)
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
                m.Rig?.SetMove(0f);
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
                        _audio?.Play(_audio.Impact, 0.55f, 1.55f);
                    }
                }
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

            // Movimentação de flanqueamento ágil em torno do herói
            var flank = Vector3.Cross(Vector3.up, dir) * (Mathf.Sin(Time.time * 0.95f + m.Home.x * 0.2f) >= 0f ? 1f : -1f);
            Vector3 moveVec = d > 6.5f ? dir : (d < 3.4f ? -dir * 0.45f + flank : dir * 0.55f + flank * 0.85f);
            float spd = m.Def.MoveSpeed * (d > 6.5f ? 1.0f : 0.82f);
            m.Rig?.SetMove(StepMob(m, mp, moveVec.normalized * spd * dt, d > 6.5f ? feet : (Vector3?)null) ? spd : 0f);
        }

        // ---------------------------------------------------------------- Matriarca Abissal (Elite Caster de Obsidiana)
        private void TickAracnideoVenenoCaverna(SurfaceMob m, float d, Vector3 dir, Vector3 mp, Vector3 feet, float dt)
        {
            if (m.Telegraph)
            {
                m.Timer -= dt;
                m.Rig?.SetMove(0f);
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
                        if (Vector3.Distance(Flat(center), Flat(feet)) <= VenenoSpikesRadius)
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

            // Skill 0: Erupção de Espinhos quando o herói entra em curto/médio alcance (<= 6.2 m)
            if (m.AtkCd <= 0f && d <= 6.2f)
            {
                var spikeCol = new Color(0.74f, 0.32f, 1.0f, 0.96f);
                m.CastTargetPos = mp;
                BeginSkillTelegraph(m, VenenoSpikesTelegraph, 0, "Erupção de Espinhos", "Bone Spike Nova", CavernIconBoneSpikes, spikeCol);
                ShowCavernEnemyRingTelegraph(mp, VenenoSpikesRadius, VenenoSpikesTelegraph, spikeCol, new Color(0.95f, 0.72f, 1.0f));
                return;
            }

            // Skill 1: Rajada de Ácido em cone (4 m .. 15 m)
            if (m.SkillCd2 <= 0f && d >= 4.0f && d <= 15.5f)
            {
                var acidCol = new Color(0.22f, 0.98f, 0.46f, 0.96f);
                m.CastTargetPos = feet;
                BeginSkillTelegraph(m, VenenoBarrageTelegraph, 1, "Rajada de Ácido", "Venom Barrage", CavernIconVenomBarrage, acidCol);
                ShowCavernEnemyConeTelegraph(mp, dir, Mathf.Clamp(d + 2.5f, 8.5f, 14.5f), Mathf.Cos(VenenoBarrageHalfAngleDeg * Mathf.Deg2Rad), VenenoBarrageTelegraph, acidCol);
                return;
            }

            // Posicionamento tático: aproxima-se para pressionar sem colar demais
            if (d > 4.6f)
                m.Rig?.SetMove(StepMob(m, mp, dir * m.Def.MoveSpeed * dt, feet) ? m.Def.MoveSpeed : 0f);
            else
                m.Rig?.SetMove(0f);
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
            m.Rig?.PlayAttack(seconds);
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
                s.T.position += s.Vel * dt;
                bool hit = Vector3.Distance(s.T.position, feet + Vector3.up * 1f) < 1.15f;
                bool reachedTarget = s.ExplodeAtTarget && Vector3.Distance(Flat(s.T.position), Flat(s.TargetPos)) < 0.85f;
                if (hit)
                {
                    DamageHero(MobHitOnHero(s.Def, s.DmgMul, s.DepthLevelBonus), s.T.position);
                    if (s.SpawnHazard == CavernHazardKind.WebTrap)
                        ApplyCavernDebuffToHero(StatusEffectType.Slow, 2.8f, "PRESO NA TEIA!", "WEBBED!");
                    else if (s.SpawnHazard == CavernHazardKind.AcidPool)
                        ApplyCavernDebuffToHero(StatusEffectType.Poison, 3.8f, "ÁCIDO CÁUSTICO!", "ACID BURN!");
                }
                if (hit || reachedTarget || s.Life <= 0f)
                {
                    if (s.SpawnHazard != CavernHazardKind.None)
                    {
                        Vector3 groundPos = hit ? feet : (reachedTarget ? s.TargetPos : s.T.position);
                        SpawnCavernHazardZone(s.SpawnHazard, groundPos, s.HazardRadius, s.HazardDuration, s.Def, s.DepthLevelBonus);
                    }
                    Destroy(s.T.gameObject);
                    _mobShots.RemoveAt(i);
                }
            }
        }

        private void ApplyCavernDebuffToHero(StatusEffectType status, float seconds, string ptToast, string enToast)
        {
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
            string texPath = kind == CavernHazardKind.WebTrap ? CavernVfxWebTrap : CavernVfxAcidPool;
            Color tint = kind == CavernHazardKind.WebTrap
                ? new Color(0.75f, 1.0f, 0.85f, 0.92f)
                : new Color(0.55f, 1.0f, 0.62f, 0.94f);
            var mat = CreateCavernDecalMaterial(texPath, tint);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = kind == CavernHazardKind.WebTrap ? "FX_CavernWebTrap" : "FX_CavernAcidPool";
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
                IsSpikeRing = false,
                BasePos = gp,
                BaseTint = tint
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
                IsSpikeRing = true,
                BasePos = rootPos,
                BaseTint = Color.white
            });
        }

        private void TickCavernHazards(float dt, Vector3 feet)
        {
            // 1. Zonas persistentes (Teia Venenosa + Poças de Ácido)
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

            // 2. VFX transitórios (Explosão de Nova Óssea + Anel de 8 Espinhos 3D)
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
                if (v.IsSpikeRing)
                {
                    // Erupção explosiva (0..0.18s) -> sustentação (0.18..0.72s) -> retração ao solo (0.72..1.0s)
                    float rise = t < 0.18f ? Mathf.SmoothStep(0f, 1f, t / 0.18f)
                               : (t > 0.72f ? Mathf.SmoothStep(1f, 0f, (t - 0.72f) / 0.28f) : 1f);
                    v.Go.transform.position = v.BasePos + Vector3.down * ((1f - rise) * 2.2f);
                    v.Go.transform.localScale = new Vector3(1f, Mathf.Max(0.05f, rise), 1f);
                }
                else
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
