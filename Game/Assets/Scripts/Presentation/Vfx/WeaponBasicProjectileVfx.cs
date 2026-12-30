using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Vfx
{
    /// <summary>
    /// Sistema 3D unificado de projéteis de ataque básico (Normal Hit) por tipo de arma:
    /// - Arco (<see cref="WeaponBasicProjectileKind.Arrow"/>): flecha 3D esculpida com ponta metálica, penas luminosas, rastro de vento e arco parabólico real.
    /// - Rifle / Pistolas Duplas (<see cref="WeaponBasicProjectileKind.PlasmaBolt"/>): feixe de luz de plasma incandescente ciano-branco, flash no cano, rastro energético e faíscas elétricas.
    /// - Cajados / Grimórios / Orbes (<see cref="WeaponBasicProjectileKind.ArcanePlasmaOrb"/>): bola de plasma energética arcano-cósmica (núcleo violeta-magenta + 2 anéis orbitais contra-rotativos + motes + onda helicoidal + nova arcana no impacto), 100% distinta da arma e do tiro balístico.
    /// - Chakram / Leques (<see cref="WeaponBasicProjectileKind.SpinningDisc"/>): disco/lâmina giratória em curva.
    /// - Tridente / Lança Orbital (<see cref="WeaponBasicProjectileKind.EnergySpear"/>): lança de energia arremessada.
    /// - Chicote (<see cref="WeaponBasicProjectileKind.PlasmaLash"/>): estalo de plasma de alcance médio.
    ///
    /// Reutilizado em Khar-Dûn, Vael-Mora (Mobs & Bosses), Mundo dos Sonhos e Arena 360°.
    /// </summary>
    public sealed class WeaponBasicProjectileRunner : MonoBehaviour
    {
        private sealed class ActiveProjectile
        {
            public WeaponBasicAttackProfile Profile;
            public Vector3 Origin;
            public Vector3 LastTargetPos;
            public Func<Vector3?> LiveTargetGetter;
            public Action<Vector3> OnImpact;
            public float LateralSign;
            public float Elapsed;
            public float Duration;
            public Vector3 PrevPos;
            public GameObject Root;
            public Transform SpinBody;
            public Transform RingA;
            public Transform RingB;
            public Transform MotesGroup;
            public VfxDynamicLightPool.SustainedLightHandle LightHandle;
            public ActiveCrimsonLightningBeam CrimsonBeam;
        }

        private sealed class ActiveCrimsonLightningBeam
        {
            public GameObject Root;
            public Vector3 Origin;
            public Vector3 TipPos;
            public Func<Vector3?> LiveTargetGetter;
            public float LateralSign;
            public float Elapsed;
            public float FadeElapsed;
            public float HoldDuration;
            public float JitterAccum;
            public float TimePhase;
            public bool Impacted;
            public bool BlockedByWall;
            public LineRenderer CoreLine;
            public LineRenderer AuraLine;
            public LineRenderer TwinLine;
            public LineRenderer[] LightningLines;
            public Vector3[] CoreBuffer;
            public Vector3[] TwinBuffer;
            public Vector3[][] LightningBuffers;
            public Transform[] SparkMotes;
            public float[] SparkSeeds;
            public VfxDynamicLightPool.SustainedLightHandle MidLightHandle;
            public Color CoreColor;
            public Color CrimsonColor;
            public Color GoldColor;
        }

        private sealed class QueuedShot
        {
            public float Delay;
            public Action Fire;
        }

        private sealed class TransientBurst
        {
            public GameObject Root;
            public Transform RingA;
            public Transform RingB;
            public Transform Core;
            public float Elapsed;
            public float Duration;
            public float MaxScale;
            public float SpinSpeedDeg;
        }

        private readonly struct TrailGradientKey : IEquatable<TrailGradientKey>
        {
            public readonly Color32 Start;
            public readonly Color32 End;

            public TrailGradientKey(Color32 start, Color32 end)
            {
                Start = start;
                End = end;
            }

            public bool Equals(TrailGradientKey other)
            {
                return Start.r == other.Start.r && Start.g == other.Start.g && Start.b == other.Start.b && Start.a == other.Start.a
                    && End.r == other.End.r && End.g == other.End.g && End.b == other.End.b && End.a == other.End.a;
            }

            public override bool Equals(object obj) => obj is TrailGradientKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = Start.r | (Start.g << 8) | (Start.b << 16) | (Start.a << 24);
                    int k = End.r | (End.g << 8) | (End.b << 16) | (End.a << 24);
                    return (h * 397) ^ k;
                }
            }
        }

        private const int MaxCachedTrailGradients = 128;
        private const int MaxCachedTrailCurves = 32;
        private const float SustainedLightVerticalOffset = 1.15f;
        private const float FlashLightVerticalOffset = 0.85f;
        private const int ProjectileSustainedLightHeadroom = 2;

        private readonly List<ActiveProjectile> _projectiles = new List<ActiveProjectile>(16);
        private readonly List<ActiveCrimsonLightningBeam> _crimsonBeams = new List<ActiveCrimsonLightningBeam>(16);
        private readonly List<QueuedShot> _queuedShots = new List<QueuedShot>(8);
        private readonly List<TransientBurst> _bursts = new List<TransientBurst>(16);

        // Recursos compartilhados em cache (zero alocação repetida de mesh/shader/material/curva/gradiente)
        private static Mesh _arrowHeadMesh;
        private static Mesh _ringMesh;
        private static Mesh _quadMesh;
        private static Texture2D _fallbackSoftTex;
        private static Texture2D _beamGlowTex;
        private static Texture2D _texMuzzleFlare;
        private static Texture2D _texPlasmaOrb;
        private static Texture2D _texPierceStreak;
        private static Texture2D _texSparkCyan;
        private static Texture2D _texImpactStar;
        private static Texture2D _texShockRing;
        private static Texture2D _texAnuCircle;
        private static Texture2D _texVortexSwirl;
        private static bool _texturesResolved;

        private static Shader _cachedAdditiveShader;
        private static Shader _cachedLitShader;
        private static Material _additiveDefaultMaterial;
        private static readonly Dictionary<Texture2D, Material> _additiveMaterialCache = new Dictionary<Texture2D, Material>(16);
        private static readonly Dictionary<int, Material> _litMaterialCache = new Dictionary<int, Material>(8);
        private static MaterialPropertyBlock _sharedMpb;

        private static readonly Dictionary<int, AnimationCurve> _trailWidthCurveCache = new Dictionary<int, AnimationCurve>(8);
        private static readonly Dictionary<TrailGradientKey, Gradient> _trailGradientCache = new Dictionary<TrailGradientKey, Gradient>(16);
        private static Gradient _scratchTrailGradient;
        private static readonly GradientColorKey[] _scratchTrailColorKeys = new GradientColorKey[3];
        private static readonly GradientAlphaKey[] _trailAlphaKeys =
        {
            new GradientAlphaKey(0.95f, 0f),
            new GradientAlphaKey(0.55f, 0.55f),
            new GradientAlphaKey(0f, 1f)
        };

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
        private static readonly int BlendId = Shader.PropertyToID("_Blend");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
        private static readonly int CullId = Shader.PropertyToID("_Cull");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        public int ActiveProjectileCount => _projectiles.Count;
        public int ActiveCrimsonBeamCount => _crimsonBeams.Count;
        public int QueuedShotCount => _queuedShots.Count;

        /// <summary>Obtém ou anexa um runner no controlador de cena informado.</summary>
        public static WeaponBasicProjectileRunner EnsureFor(Component host)
        {
            if (host == null) return null;
            var r = host.GetComponent<WeaponBasicProjectileRunner>();
            if (r == null) r = host.gameObject.AddComponent<WeaponBasicProjectileRunner>();
            return r;
        }

        /// <summary>
        /// Resolve o ponto mundial exato de saída do projétil na ponta da arma 3D equipada
        /// (ou na mão/peito do personagem como fallback seguro).
        /// </summary>
        public static Vector3 ResolveWeaponLaunchOrigin(
            Transform actorRoot,
            CharacterWeaponAttachmentController weaponCtrl,
            HeroAnimationController anim,
            WeaponBasicAttackProfile profile,
            Vector3 aimTargetPos,
            bool useOffHand = false)
        {
            Vector3 forward = actorRoot != null ? actorRoot.forward : Vector3.forward;
            if (actorRoot != null)
            {
                Vector3 toAim = aimTargetPos - actorRoot.position;
                toAim.y = 0f;
                if (toAim.sqrMagnitude > 0.01f) forward = toAim.normalized;
            }

            Vector3 basePos;
            bool gotWeaponPos = false;

            if (weaponCtrl != null)
            {
                GameObject wObj = (useOffHand && weaponCtrl.LeftHandWeaponOrShield != null)
                    ? weaponCtrl.LeftHandWeaponOrShield
                    : (weaponCtrl.RightHandWeapon != null ? weaponCtrl.RightHandWeapon : weaponCtrl.LeftHandWeaponOrShield);

                if (wObj != null)
                {
                    var rend = wObj.GetComponentInChildren<Renderer>();
                    if (rend != null && TryResolveGunMuzzle(wObj, weaponCtrl, out var muzzle))
                    {
                        // Armas de fogo: boca do cano real (ponta +Y do modelo), não o centro da arma deslocado para o alvo
                        basePos = muzzle;
                        gotWeaponPos = true;
                    }
                    else if (rend != null)
                    {
                        Bounds b = rend.bounds;
                        // Aproxima da ponta frontal da arma na direção do alvo
                        float extent = Mathf.Clamp(b.extents.magnitude * 0.55f, 0.12f, 0.75f);
                        basePos = b.center + forward * extent;
                        gotWeaponPos = true;
                    }
                    else
                    {
                        basePos = wObj.transform.position + forward * 0.25f;
                        gotWeaponPos = true;
                    }
                }
                else
                {
                    basePos = Vector3.zero;
                }
            }
            else
            {
                basePos = Vector3.zero;
            }

            if (!gotWeaponPos && anim != null)
            {
                basePos = anim.GetSkillMuzzleWorldPosition();
                gotWeaponPos = true;
            }

            if (!gotWeaponPos)
            {
                Vector3 rootPos = actorRoot != null ? actorRoot.position : Vector3.zero;
                Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
                float sideOffset = useOffHand ? -0.30f : 0.28f;
                basePos = rootPos + Vector3.up * 1.28f + forward * 0.62f + right * sideOffset;
            }

            // Para Bola de Plasma de Cajado/Grimório/Orbe: nasce nitidamente destacada à frente da ponta do cajado
            if (profile != null && profile.ProjectileKind == WeaponBasicProjectileKind.ArcanePlasmaOrb)
                basePos += forward * 0.34f + Vector3.up * 0.14f;
            else if (profile != null && profile.ProjectileKind == WeaponBasicProjectileKind.PlasmaBolt)
                basePos += forward * 0.06f; // boca do cano já resolvida: só um respiro à frente
            else if (profile != null && profile.ProjectileKind == WeaponBasicProjectileKind.Arrow)
                basePos += forward * 0.20f + Vector3.up * 0.06f;

            return basePos;
        }

        /// <summary>Boca do cano de pistola/rifle: ponta +Y local do modelo (todos os FBX de arma de fogo têm o cano em +Y),
        /// no centro X/Z da malha. False se a arma não é de fogo ou não tem malha legível.</summary>
        public static bool TryResolveGunMuzzle(GameObject wObj, CharacterWeaponAttachmentController weaponCtrl, out Vector3 muzzle)
        {
            muzzle = Vector3.zero;
            if (wObj == null) return false;
            string path = null;
            if (weaponCtrl != null)
                path = wObj == weaponCtrl.LeftHandWeaponOrShield ? weaponCtrl.ActiveLeftModelPath : weaponCtrl.ActiveRightModelPath;
            if (path == null) path = wObj.name;
            if (!GunAnimationRules.IsGun(GunAnimationRules.FamilyForModelPath(path))) return false;

            bool any = false;
            Bounds local = new Bounds();
            foreach (var mf in wObj.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    Vector3 inRoot = wObj.transform.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (!any) { local = new Bounds(inRoot, Vector3.zero); any = true; }
                    else local.Encapsulate(inRoot);
                }
            }
            if (!any)
            {
                foreach (var smr in wObj.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (smr.sharedMesh == null) continue;
                    Bounds mb = smr.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                        Vector3 inRoot = wObj.transform.InverseTransformPoint(smr.transform.TransformPoint(c));
                        if (!any) { local = new Bounds(inRoot, Vector3.zero); any = true; }
                        else local.Encapsulate(inRoot);
                    }
                }
            }
            if (!any) return false;
            muzzle = wObj.transform.TransformPoint(new Vector3(local.center.x, local.max.y, local.center.z));
            return true;
        }

        /// <summary>
        /// Dispara um único projétil de ataque básico com visual 3D específico da arma e callback no impacto.
        /// </summary>
        public void Launch(
            WeaponBasicAttackProfile profile,
            Vector3 origin,
            Vector3 fallbackTargetPos,
            Func<Vector3?> liveTargetGetter,
            Action<Vector3> onImpact,
            float lateralSign = 1f)
        {
            if (profile == null || !profile.IsRanged)
            {
                onImpact?.Invoke(fallbackTargetPos);
                return;
            }

            EnsureSharedAssets();
            Vector3 targetNow = liveTargetGetter != null ? (liveTargetGetter() ?? fallbackTargetPos) : fallbackTargetPos;
            float dist = Vector3.Distance(origin, targetNow);
            float duration = WeaponBasicAttackDynamics.ComputeFlightDuration(dist, profile);

            GameObject root = BuildProjectileVisual(profile, origin, targetNow, out Transform spinBody, out Transform ringA, out Transform ringB, out Transform motes, out VfxDynamicLightPool.SustainedLightHandle lightHandle);
            SpawnMuzzleEffect(profile, origin, targetNow);

            ActiveCrimsonLightningBeam crimsonBeam = null;
            if (profile.UsesCrimsonLightningBeam)
                crimsonBeam = SpawnCrimsonLightningBeam(profile, origin, targetNow, liveTargetGetter, lateralSign >= 0f ? 1f : -1f);

            _projectiles.Add(new ActiveProjectile
            {
                Profile = profile,
                Origin = origin,
                LastTargetPos = targetNow,
                LiveTargetGetter = liveTargetGetter,
                OnImpact = onImpact,
                LateralSign = lateralSign >= 0f ? 1f : -1f,
                Elapsed = 0f,
                Duration = duration,
                PrevPos = origin,
                Root = root,
                SpinBody = spinBody,
                RingA = ringA,
                RingB = ringB,
                MotesGroup = motes,
                LightHandle = lightHandle,
                CrimsonBeam = crimsonBeam
            });
        }

        /// <summary>
        /// Dispara a rajada completa do perfil (1 tiro para Arco/Rifle/Cajado; 2 tiros rápidos alternados para Pistolas Duplas).
        /// </summary>
        public void LaunchWeaponBurst(
            WeaponBasicAttackProfile profile,
            Func<bool, Vector3> originResolver,
            Vector3 fallbackTargetPos,
            Func<Vector3?> liveTargetGetter,
            Action<int, int, Vector3> onShotImpact,
            int comboStep = 0)
        {
            if (profile == null || !profile.IsRanged)
            {
                onShotImpact?.Invoke(0, 1, fallbackTargetPos);
                return;
            }

            int count = Mathf.Max(1, profile.BurstCount);
            float interval = Mathf.Max(0f, profile.BurstIntervalSeconds);

            for (int shotIdx = 0; shotIdx < count; shotIdx++)
            {
                int capturedIdx = shotIdx;
                bool useOffHand = (capturedIdx % 2) == 1;
                float sideSign = ((comboStep + capturedIdx) % 2 == 0) ? 1f : -1f;
                float delay = capturedIdx * interval;

                Action fireAction = () =>
                {
                    Vector3 curTarget = liveTargetGetter != null ? (liveTargetGetter() ?? fallbackTargetPos) : fallbackTargetPos;
                    Vector3 launchOrigin = originResolver != null ? originResolver(useOffHand) : curTarget;
                    Launch(profile, launchOrigin, curTarget, liveTargetGetter, impactPos => onShotImpact?.Invoke(capturedIdx, count, impactPos), sideSign);
                };

                if (delay <= 0.0001f)
                    fireAction();
                else
                    _queuedShots.Add(new QueuedShot { Delay = delay, Fire = fireAction });
            }
        }

        /// <summary>Limpa imediatamente todos os projéteis, feixes carmesim e explosões ativas (ex.: troca de cena ou morte).</summary>
        public void ClearAll()
        {
            _queuedShots.Clear();
            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                var p = _projectiles[i];
                ReleaseSustainedLightSafe(ref p.LightHandle);
                SafeDestroy(p.Root);
            }
            _projectiles.Clear();

            for (int i = _crimsonBeams.Count - 1; i >= 0; i--)
            {
                var b = _crimsonBeams[i];
                ReleaseSustainedLightSafe(ref b.MidLightHandle);
                SafeDestroy(b.Root);
            }
            _crimsonBeams.Clear();

            for (int i = _bursts.Count - 1; i >= 0; i--)
                SafeDestroy(_bursts[i].Root);
            _bursts.Clear();
        }

        private void Update()
        {
            Step(Time.deltaTime);
        }

        private void OnDestroy()
        {
            ClearAll();
        }

        /// <summary>
        /// Avança todos os projéteis e VFX em <paramref name="dt"/> segundos.
        /// Público para permitir simulação determinística em testes EditMode sem PlayMode.
        /// </summary>
        public void Step(float dt)
        {
            if (dt <= 0f) return;

            // 1. Dispara tiros agendados de rajada (ex.: 2ª pistola dupla)
            for (int i = _queuedShots.Count - 1; i >= 0; i--)
            {
                var q = _queuedShots[i];
                q.Delay -= dt;
                if (q.Delay > 0f) continue;
                _queuedShots.RemoveAt(i);
                q.Fire?.Invoke();
            }

            // 2. Atualiza voo de cada projétil 3D
            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                var p = _projectiles[i];
                p.Elapsed += dt;

                Vector3 targetPos = p.LiveTargetGetter != null ? (p.LiveTargetGetter() ?? p.LastTargetPos) : p.LastTargetPos;
                p.LastTargetPos = targetPos;

                float u = p.Duration > 0.0001f ? Mathf.Clamp01(p.Elapsed / p.Duration) : 1f;
                WeaponBasicAttackDynamics.EvaluateTrajectoryPoint(
                    p.Origin.x, p.Origin.y, p.Origin.z,
                    targetPos.x, targetPos.y, targetPos.z,
                    u,
                    p.Profile,
                    p.LateralSign,
                    out float nx, out float ny, out float nz);

                Vector3 nextPos = new Vector3(nx, ny, nz);
                Vector3 tangent = nextPos - p.PrevPos;

                // Trava física: projéteis básicos (pistola/arco/cajado/rifle) NUNCA atravessam paredes, raízes ou pilares!
                if (u < 0.96f && CombatLineOfSightAndDetour.SegmentHitsWorldObstacle(p.PrevPos, nextPos, out Vector3 wallHit))
                {
                    Vector3 incomingDir = tangent.sqrMagnitude > 0.0001f ? tangent.normalized : (nextPos - p.Origin).normalized;
                    var profile = p.Profile;
                    if (p.CrimsonBeam != null)
                    {
                        p.CrimsonBeam.TipPos = wallHit;
                        p.CrimsonBeam.Impacted = true;
                        p.CrimsonBeam.BlockedByWall = true;
                        p.CrimsonBeam.FadeElapsed = 0f;
                    }
                    ReleaseSustainedLightSafe(ref p.LightHandle);
                    SafeDestroy(p.Root);
                    _projectiles.RemoveAt(i);
                    SpawnImpactEffect(profile, wallHit, incomingDir);
                    continue;
                }

                if (p.CrimsonBeam != null)
                    p.CrimsonBeam.TipPos = nextPos;

                float lightMul = 1f;
                if (p.Root != null)
                {
                    p.Root.transform.position = nextPos;
                    if (p.Profile.ProjectileKind != WeaponBasicProjectileKind.ArcanePlasmaOrb && tangent.sqrMagnitude > 0.00001f)
                        p.Root.transform.rotation = Quaternion.LookRotation(tangent.normalized, Vector3.up);

                    lightMul = AnimateProjectileVisual(p, dt, u);
                }

                if (p.LightHandle != null && p.LightHandle.IsValid)
                {
                    // Compensa o offset vertical (+1.15f) interno do VfxDynamicLightPool
                    VfxDynamicLightPool.UpdateSustainedLight(p.LightHandle, nextPos - Vector3.up * SustainedLightVerticalOffset, lightMul);
                }

                p.PrevPos = nextPos;

                if (u >= 1f)
                {
                    Vector3 impactAt = targetPos;
                    Vector3 incomingDir = tangent.sqrMagnitude > 0.0001f ? tangent.normalized : (targetPos - p.Origin).normalized;
                    var profile = p.Profile;
                    var onImpact = p.OnImpact;

                    if (p.CrimsonBeam != null)
                    {
                        p.CrimsonBeam.TipPos = impactAt;
                        p.CrimsonBeam.Impacted = true;
                        p.CrimsonBeam.FadeElapsed = 0f;
                    }

                    ReleaseSustainedLightSafe(ref p.LightHandle);
                    SafeDestroy(p.Root);
                    _projectiles.RemoveAt(i);

                    SpawnImpactEffect(profile, impactAt, incomingDir);
                    onImpact?.Invoke(impactAt);
                }
            }

            // 2b. Atualiza feixes de raios vermelho-carmesim dos Rifles de 2 mãos
            UpdateCrimsonLightningBeams(dt);

            // 3. Atualiza flashes de boca e explosões de impacto
            for (int i = _bursts.Count - 1; i >= 0; i--)
            {
                var b = _bursts[i];
                b.Elapsed += dt;
                float u = b.Duration > 0.0001f ? Mathf.Clamp01(b.Elapsed / b.Duration) : 1f;
                if (b.Root == null || u >= 1f)
                {
                    SafeDestroy(b.Root);
                    _bursts.RemoveAt(i);
                    continue;
                }

                float easeOut = 1f - (1f - u) * (1f - u);
                if (b.RingA != null)
                {
                    float s = Mathf.Lerp(0.18f, b.MaxScale, easeOut);
                    b.RingA.localScale = Vector3.one * s;
                    b.RingA.Rotate(Vector3.forward, b.SpinSpeedDeg * dt, Space.Self);
                }
                if (b.RingB != null)
                {
                    float s2 = Mathf.Lerp(0.12f, b.MaxScale * 1.28f, easeOut);
                    b.RingB.localScale = Vector3.one * s2;
                    b.RingB.Rotate(Vector3.up, -b.SpinSpeedDeg * 1.3f * dt, Space.Self);
                }
                if (b.Core != null)
                {
                    float cs = Mathf.Lerp(b.MaxScale * 0.55f, 0.02f, u);
                    b.Core.localScale = Vector3.one * cs;
                }
            }
        }

        private static float AnimateProjectileVisual(ActiveProjectile p, float dt, float u)
        {
            switch (p.Profile.ProjectileKind)
            {
                case WeaponBasicProjectileKind.Arrow:
                    // Rotação sutil aerodinâmica do fuste da flecha em voo
                    if (p.SpinBody != null)
                        p.SpinBody.Rotate(Vector3.forward, 420f * dt, Space.Self);
                    return 1f;

                case WeaponBasicProjectileKind.PlasmaBolt:
                    // Pulsação incandescente de alta frequência do raio de plasma
                    if (p.SpinBody != null)
                    {
                        float pulse = 1f + Mathf.Sin(p.Elapsed * 65f) * 0.14f;
                        p.SpinBody.localScale = new Vector3(pulse, pulse, 1f + Mathf.Sin(p.Elapsed * 42f) * 0.08f);
                    }
                    return 1f + Mathf.Sin(p.Elapsed * 55f) * 0.21875f;

                case WeaponBasicProjectileKind.ArcanePlasmaOrb:
                    // Bola de plasma do cajado: núcleo pulsa vivo, casca gira em 3D e 2 anéis orbitais contra-rotacionam!
                    if (p.SpinBody != null)
                    {
                        p.SpinBody.Rotate(new Vector3(135f, 240f, 180f) * dt, Space.Self);
                        float breathe = 1f + Mathf.Sin(p.Elapsed * 22f) * 0.12f;
                        p.SpinBody.localScale = Vector3.one * breathe;
                    }
                    if (p.RingA != null)
                        p.RingA.Rotate(new Vector3(40f, 360f, 110f) * dt, Space.Self);
                    if (p.RingB != null)
                        p.RingB.Rotate(new Vector3(-160f, -290f, 95f) * dt, Space.Self);
                    if (p.MotesGroup != null)
                        p.MotesGroup.Rotate(new Vector3(90f, 440f, -130f) * dt, Space.Self);
                    return 1f + Mathf.Sin(p.Elapsed * 26f) * 0.2361f;

                case WeaponBasicProjectileKind.SpinningDisc:
                    if (p.SpinBody != null)
                        p.SpinBody.Rotate(Vector3.up, 1180f * dt, Space.Self);
                    return 1f;

                case WeaponBasicProjectileKind.EnergySpear:
                    if (p.SpinBody != null)
                        p.SpinBody.Rotate(Vector3.forward, 540f * dt, Space.Self);
                    return 1f;

                case WeaponBasicProjectileKind.PlasmaLash:
                    if (p.SpinBody != null)
                    {
                        float w = 1f + Mathf.Sin(p.Elapsed * 50f) * 0.18f;
                        p.SpinBody.localScale = new Vector3(w, w, 1.15f);
                    }
                    return 1f;
            }
            return 1f;
        }

        // =====================================================================
        // CONSTRUTORES VISUAIS 3D POR ARMA (ZERO MATERIAL ROSA / URP HDR)
        // =====================================================================

        private GameObject BuildProjectileVisual(
            WeaponBasicAttackProfile profile,
            Vector3 origin,
            Vector3 targetPos,
            out Transform spinBody,
            out Transform ringA,
            out Transform ringB,
            out Transform motes,
            out VfxDynamicLightPool.SustainedLightHandle lightHandle)
        {
            spinBody = null;
            ringA = null;
            ringB = null;
            motes = null;
            lightHandle = null;

            var root = new GameObject($"PD_WeaponProj_{profile.ProjectileKind}");
            root.transform.position = origin;
            Vector3 dir = targetPos - origin;
            if (dir.sqrMagnitude > 0.0001f)
                root.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            root.transform.localScale = Vector3.one * Mathf.Max(0.55f, profile.VisualScale);

            Color coreCol = new Color(profile.CoreR, profile.CoreG, profile.CoreB, 1f);
            Color primaryCol = new Color(profile.PrimaryR, profile.PrimaryG, profile.PrimaryB, 1f);
            Color secondaryCol = new Color(profile.SecondaryR, profile.SecondaryG, profile.SecondaryB, 1f);

            switch (profile.ProjectileKind)
            {
                case WeaponBasicProjectileKind.Arrow:
                    BuildArrowVisual(root.transform, coreCol, primaryCol, secondaryCol, out spinBody);
                    break;

                case WeaponBasicProjectileKind.PlasmaBolt:
                    BuildPlasmaBoltVisual(root.transform, coreCol, primaryCol, secondaryCol, out spinBody, out lightHandle);
                    break;

                case WeaponBasicProjectileKind.ArcanePlasmaOrb:
                    BuildArcanePlasmaOrbVisual(root.transform, coreCol, primaryCol, secondaryCol, out spinBody, out ringA, out ringB, out motes, out lightHandle);
                    break;

                case WeaponBasicProjectileKind.SpinningDisc:
                    BuildSpinningDiscVisual(root.transform, coreCol, primaryCol, secondaryCol, out spinBody, out lightHandle);
                    break;

                case WeaponBasicProjectileKind.EnergySpear:
                    BuildEnergySpearVisual(root.transform, coreCol, primaryCol, secondaryCol, out spinBody, out lightHandle);
                    break;

                case WeaponBasicProjectileKind.PlasmaLash:
                    BuildPlasmaLashVisual(root.transform, coreCol, primaryCol, secondaryCol, out spinBody, out lightHandle);
                    break;
            }

            return root;
        }

        private static void BuildArrowVisual(
            Transform root,
            Color coreCol,
            Color primaryCol,
            Color secondaryCol,
            out Transform spinBody)
        {
            var body = new GameObject("ArrowBody").transform;
            body.SetParent(root, false);
            spinBody = body;

            // 1. Fuste esculpido da flecha alinhado em +Z
            var shaft = CreateCleanPrimitive(PrimitiveType.Cylinder, "ArrowShaft", body);
            shaft.transform.localPosition = new Vector3(0f, 0f, -0.05f);
            shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shaft.transform.localScale = new Vector3(0.032f, 0.52f, 0.032f);
            ApplyLitMetallicMaterial(shaft.GetComponent<Renderer>(), new Color(0.55f, 0.36f, 0.16f), primaryCol * 0.45f, 0.55f, 0.65f);

            // 2. Ponta metálica de flecha (broadhead 4 faces) em +Z
            var headGo = new GameObject("ArrowHead");
            headGo.transform.SetParent(body, false);
            headGo.transform.localPosition = new Vector3(0f, 0f, 0.47f);
            headGo.transform.localScale = new Vector3(0.095f, 0.095f, 0.28f);
            headGo.AddComponent<MeshFilter>().sharedMesh = _arrowHeadMesh;
            ApplyLitMetallicMaterial(headGo.AddComponent<MeshRenderer>(), new Color(0.86f, 0.90f, 0.96f), EnchantedLookRules.MagicEmission(coreCol * 1.4f), 0.92f, 0.85f);

            // 3. Halo cortante ao redor da ponta (brilho cinético de flecha cósmica)
            var tipGlow = CreateCleanPrimitive(PrimitiveType.Sphere, "ArrowTipGlow", body);
            tipGlow.transform.localPosition = new Vector3(0f, 0f, 0.55f);
            tipGlow.transform.localScale = new Vector3(0.09f, 0.09f, 0.24f);
            ApplyAdditiveHdrMaterial(tipGlow.GetComponent<Renderer>(), coreCol, 2.8f, _texPlasmaOrb ?? _fallbackSoftTex);

            // 4. 3 penas de estabilização luminosas em 0° / 120° / 240° na traseira (-Z)
            Color fletchColor = Color.Lerp(primaryCol, secondaryCol, 0.35f);
            Texture2D fletchTex = _texPierceStreak ?? _fallbackSoftTex;
            for (int f = 0; f < 3; f++)
            {
                var fin = new GameObject($"Fletching_{f}");
                fin.transform.SetParent(body, false);
                fin.transform.localPosition = new Vector3(0f, 0f, -0.44f);
                fin.transform.localRotation = Quaternion.Euler(0f, 0f, f * 120f);
                var finPlane = CreateCleanQuad("FinMesh", fin.transform, fletchColor, 2.4f, fletchTex);
                finPlane.transform.localPosition = new Vector3(0f, 0.068f, 0f);
                finPlane.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                finPlane.transform.localScale = new Vector3(0.26f, 0.11f, 1f);
            }

            // 5. Rastro fino aerodinâmico de vento + brilho dourado
            AddTrail(root.gameObject, 0.18f, 0.075f, 0.006f, coreCol, primaryCol, 2.2f);
        }

        private static void BuildPlasmaBoltVisual(
            Transform root,
            Color coreCol,
            Color primaryCol,
            Color secondaryCol,
            out Transform spinBody,
            out VfxDynamicLightPool.SustainedLightHandle lightHandle)
        {
            var body = new GameObject("PlasmaBoltBody").transform;
            body.SetParent(root, false);
            spinBody = body;

            // 1. Núcleo incandescente branco-ciano alongado (luz de plasma concentrada)
            var core = CreateCleanPrimitive(PrimitiveType.Capsule, "PlasmaCore", body);
            core.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            core.transform.localScale = new Vector3(0.085f, 0.62f, 0.085f);
            ApplyAdditiveHdrMaterial(core.GetComponent<Renderer>(), coreCol, 4.6f, _fallbackSoftTex);

            // 2. Planos cruzados em '+' com textura de feixe energético (visível em 360°)
            Texture2D sheathTex = _texPierceStreak ?? _fallbackSoftTex;
            for (int k = 0; k < 2; k++)
            {
                var plane = CreateCleanQuad($"PlasmaSheath_{k}", body, primaryCol, 3.6f, sheathTex);
                plane.transform.localPosition = new Vector3(0f, 0f, -0.05f);
                plane.transform.localRotation = Quaternion.Euler(0f, 90f, k * 90f);
                plane.transform.localScale = new Vector3(1.55f, 0.34f, 1f);
            }

            // 3. Foco luminoso frontal na cabeça do tiro de plasma
            var nose = CreateCleanPrimitive(PrimitiveType.Sphere, "PlasmaNoseFlare", body);
            nose.transform.localPosition = new Vector3(0f, 0f, 0.50f);
            nose.transform.localScale = new Vector3(0.20f, 0.20f, 0.32f);
            ApplyAdditiveHdrMaterial(nose.GetComponent<Renderer>(), coreCol, 4.2f, _texPlasmaOrb ?? _fallbackSoftTex);

            // 4. Rastro veloz de luz de plasma
            AddTrail(root.gameObject, 0.14f, 0.16f, 0.01f, coreCol, secondaryCol, 3.4f);

            // 5. Luz dinâmica do pool ciano-branca iluminando o trajeto (flickerAmp 0: pulsação guiada por AnimateProjectileVisual)
            lightHandle = AcquireSustainedProjectileLight(root.position, primaryCol, 3.2f, 5.0f, 0f);
        }

        private static void BuildArcanePlasmaOrbVisual(
            Transform root,
            Color coreCol,
            Color primaryCol,
            Color secondaryCol,
            out Transform spinBody,
            out Transform ringA,
            out Transform ringB,
            out Transform motes,
            out VfxDynamicLightPool.SustainedLightHandle lightHandle)
        {
            // Bola de Plasma Energética Arcano-Cósmica para Cajados/Grimórios/Orbes:
            // Silhueta esférica multi-camada com anéis orbitais + motes (ZERO semelhança com tiro reto de rifle ou mesh da arma!)
            var body = new GameObject("ArcaneOrbCoreGroup").transform;
            body.SetParent(root, false);
            spinBody = body;

            // 1. Núcleo de plasma starlight-magenta pulsante
            var core = CreateCleanPrimitive(PrimitiveType.Sphere, "ArcaneCore", body);
            core.transform.localScale = Vector3.one * 0.30f;
            ApplyAdditiveHdrMaterial(core.GetComponent<Renderer>(), coreCol, 4.4f, _texPlasmaOrb ?? _fallbackSoftTex);

            // 2. Casca turbulenta externa de plasma violeta-cósmico
            var shell = CreateCleanPrimitive(PrimitiveType.Sphere, "ArcanePlasmaShell", body);
            shell.transform.localScale = Vector3.one * 0.48f;
            ApplyAdditiveHdrMaterial(shell.GetComponent<Renderer>(), primaryCol, 2.8f, _texVortexSwirl ?? _fallbackSoftTex);

            // 3. Anel Orbital A (ouro astral inclinado — gira em sentido horário)
            var ringAGo = new GameObject("ArcaneOrbitalRing_A");
            ringAGo.transform.SetParent(root, false);
            ringAGo.transform.localRotation = Quaternion.Euler(34f, 0f, 22f);
            ringAGo.transform.localScale = Vector3.one * 0.62f;
            ringAGo.AddComponent<MeshFilter>().sharedMesh = _ringMesh;
            ApplyAdditiveHdrMaterial(ringAGo.AddComponent<MeshRenderer>(), secondaryCol, 3.4f, _texAnuCircle ?? _texShockRing ?? _fallbackSoftTex);
            ringA = ringAGo.transform;

            // 4. Anel Orbital B (violeta energético contra-rotativo perpendicular)
            var ringBGo = new GameObject("ArcaneOrbitalRing_B");
            ringBGo.transform.SetParent(root, false);
            ringBGo.transform.localRotation = Quaternion.Euler(-48f, 35f, -26f);
            ringBGo.transform.localScale = Vector3.one * 0.76f;
            ringBGo.AddComponent<MeshFilter>().sharedMesh = _ringMesh;
            ApplyAdditiveHdrMaterial(ringBGo.AddComponent<MeshRenderer>(), primaryCol, 2.9f, _texShockRing ?? _fallbackSoftTex);
            ringB = ringBGo.transform;

            // 5. 3 partículas/motes orbitais dançando em torno da bola de plasma
            var motesRoot = new GameObject("ArcaneOrbitMotes").transform;
            motesRoot.SetParent(root, false);
            motes = motesRoot;
            for (int m = 0; m < 3; m++)
            {
                float rad = m * Mathf.PI * 2f / 3f;
                var mote = CreateCleanPrimitive(PrimitiveType.Sphere, $"Mote_{m}", motesRoot);
                mote.transform.localPosition = new Vector3(Mathf.Cos(rad) * 0.42f, Mathf.Sin(rad * 2f) * 0.14f, Mathf.Sin(rad) * 0.42f);
                mote.transform.localScale = Vector3.one * 0.085f;
                ApplyAdditiveHdrMaterial(mote.GetComponent<Renderer>(), secondaryCol, 4.0f, _fallbackSoftTex);
            }

            // 6. Rastro orgânico de energia arcana (violeta -> ouro cósmico)
            AddTrail(root.gameObject, 0.30f, 0.28f, 0.02f, primaryCol, secondaryCol, 2.8f);

            // 7. Luz dinâmica arcana do pool (flickerAmp 0: pulsação guiada por AnimateProjectileVisual)
            lightHandle = AcquireSustainedProjectileLight(root.position, Color.Lerp(primaryCol, secondaryCol, 0.35f), 3.6f, 5.8f, 0f);
        }

        private static void BuildSpinningDiscVisual(
            Transform root,
            Color coreCol,
            Color primaryCol,
            Color secondaryCol,
            out Transform spinBody,
            out VfxDynamicLightPool.SustainedLightHandle lightHandle)
        {
            var body = new GameObject("SpinningDiscBody").transform;
            body.SetParent(root, false);
            spinBody = body;

            var disc = new GameObject("EnergyBladeRing");
            disc.transform.SetParent(body, false);
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            disc.transform.localScale = Vector3.one * 0.78f;
            disc.AddComponent<MeshFilter>().sharedMesh = _ringMesh;
            ApplyAdditiveHdrMaterial(disc.AddComponent<MeshRenderer>(), primaryCol, 3.6f, _texShockRing ?? _fallbackSoftTex);

            var hub = CreateCleanPrimitive(PrimitiveType.Sphere, "DiscHub", body);
            hub.transform.localScale = new Vector3(0.24f, 0.07f, 0.24f);
            ApplyAdditiveHdrMaterial(hub.GetComponent<Renderer>(), coreCol, 3.8f, _fallbackSoftTex);

            AddTrail(root.gameObject, 0.22f, 0.22f, 0.015f, primaryCol, secondaryCol, 2.8f);
            lightHandle = AcquireSustainedProjectileLight(root.position, primaryCol, 2.4f, 4.2f);
        }

        private static void BuildEnergySpearVisual(
            Transform root,
            Color coreCol,
            Color primaryCol,
            Color secondaryCol,
            out Transform spinBody,
            out VfxDynamicLightPool.SustainedLightHandle lightHandle)
        {
            var body = new GameObject("EnergySpearBody").transform;
            body.SetParent(root, false);
            spinBody = body;

            var shaft = CreateCleanPrimitive(PrimitiveType.Cylinder, "SpearShaft", body);
            shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shaft.transform.localScale = new Vector3(0.055f, 0.68f, 0.055f);
            ApplyAdditiveHdrMaterial(shaft.GetComponent<Renderer>(), primaryCol, 3.6f, _fallbackSoftTex);

            var tip = new GameObject("SpearHead");
            tip.transform.SetParent(body, false);
            tip.transform.localPosition = new Vector3(0f, 0f, 0.62f);
            tip.transform.localScale = new Vector3(0.16f, 0.16f, 0.42f);
            tip.AddComponent<MeshFilter>().sharedMesh = _arrowHeadMesh;
            ApplyAdditiveHdrMaterial(tip.AddComponent<MeshRenderer>(), coreCol, 4.4f, _fallbackSoftTex);

            var ring = new GameObject("StabilizerRing");
            ring.transform.SetParent(body, false);
            ring.transform.localPosition = new Vector3(0f, 0f, 0.24f);
            ring.transform.localScale = Vector3.one * 0.34f;
            ring.AddComponent<MeshFilter>().sharedMesh = _ringMesh;
            ApplyAdditiveHdrMaterial(ring.AddComponent<MeshRenderer>(), secondaryCol, 3.2f, _texShockRing ?? _fallbackSoftTex);

            AddTrail(root.gameObject, 0.20f, 0.14f, 0.01f, coreCol, primaryCol, 3.0f);
            lightHandle = AcquireSustainedProjectileLight(root.position, primaryCol, 2.8f, 4.6f);
        }

        private static void BuildPlasmaLashVisual(
            Transform root,
            Color coreCol,
            Color primaryCol,
            Color secondaryCol,
            out Transform spinBody,
            out VfxDynamicLightPool.SustainedLightHandle lightHandle)
        {
            var body = new GameObject("PlasmaLashBody").transform;
            body.SetParent(root, false);
            spinBody = body;

            var core = CreateCleanPrimitive(PrimitiveType.Capsule, "LashCore", body);
            core.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            core.transform.localScale = new Vector3(0.075f, 0.48f, 0.075f);
            ApplyAdditiveHdrMaterial(core.GetComponent<Renderer>(), coreCol, 4.0f, _fallbackSoftTex);

            AddTrail(root.gameObject, 0.18f, 0.18f, 0.01f, primaryCol, secondaryCol, 3.2f);
            lightHandle = AcquireSustainedProjectileLight(root.position, primaryCol, 2.5f, 4.0f);
        }

        // =====================================================================
        // FEIXE CARMESIM COM RAIOS ELÉTRICOS — RIFLES DE 2 MÃOS (AAA HDR)
        // =====================================================================

        private ActiveCrimsonLightningBeam SpawnCrimsonLightningBeam(
            WeaponBasicAttackProfile profile,
            Vector3 origin,
            Vector3 initialTargetPos,
            Func<Vector3?> liveTargetGetter,
            float lateralSign)
        {
            var root = new GameObject("PD_Rifle2H_CrimsonLightningBeam");
            root.transform.position = origin;

            Color coreCol = new Color(profile.CoreR, profile.CoreG, profile.CoreB, 1f);
            Color crimsonCol = new Color(profile.PrimaryR, profile.PrimaryG, profile.PrimaryB, 1f);
            Color goldCol = new Color(profile.SecondaryR, profile.SecondaryG, profile.SecondaryB, 1f);

            int arcCount = CrimsonRifleBeamRules.ResolveArcCount(PerformanceProfile.IsLowSpec);
            int segs = CrimsonRifleBeamRules.SegmentsPerArc;

            // Camada 1: Aura ampla vermelho-carmesim envolvente do feixe
            var auraLine = CreateBeamLineRenderer(
                root.transform, "CrimsonBeamAura", 8,
                CrimsonRifleBeamRules.AuraBeamStartWidth,
                CrimsonRifleBeamRules.AuraBeamEndWidth,
                crimsonCol, new Color(crimsonCol.r, crimsonCol.g * 0.6f, crimsonCol.b * 0.5f, 1f),
                hdrGain: 3.4f, tex: _beamGlowTex ?? _fallbackSoftTex);

            // Camada 2: Núcleo laser incandescente branco-dourado-laranja
            var coreLine = CreateBeamLineRenderer(
                root.transform, "CrimsonBeamCore", 8,
                CrimsonRifleBeamRules.CoreBeamStartWidth,
                CrimsonRifleBeamRules.CoreBeamEndWidth,
                coreCol, Color.Lerp(coreCol, goldCol, 0.45f),
                hdrGain: 5.4f, tex: _beamGlowTex ?? _fallbackSoftTex);

            // Camada 3: Feixe gêmeo paralelo convergente (estética de disparo duplo incandescente)
            var twinLine = CreateBeamLineRenderer(
                root.transform, "CrimsonBeamTwin", 10,
                CrimsonRifleBeamRules.TwinBeamStartWidth,
                CrimsonRifleBeamRules.TwinBeamEndWidth,
                Color.Lerp(coreCol, goldCol, 0.35f), crimsonCol,
                hdrGain: 4.4f, tex: _beamGlowTex ?? _fallbackSoftTex);

            // Camada 4: 5 raios elétricos serpenteantes (3 vermelho-escarlate + 2 âmbar-dourado quente)
            var lightningLines = new LineRenderer[arcCount];
            var lightningBuffers = new Vector3[arcCount][];
            for (int a = 0; a < arcCount; a++)
            {
                bool isGoldFilament = a >= 3;
                Color arcStart = isGoldFilament
                    ? Color.Lerp(coreCol, goldCol, 0.45f)
                    : Color.Lerp(crimsonCol, goldCol, 0.18f);
                Color arcEnd = isGoldFilament
                    ? goldCol
                    : new Color(1.00f, 0.10f, 0.06f, 1f);
                float startW = isGoldFilament ? 0.042f : (0.056f - a * 0.006f);
                float endW = isGoldFilament ? 0.016f : 0.022f;
                float gain = isGoldFilament ? 5.2f : 4.8f;
                lightningLines[a] = CreateBeamLineRenderer(
                    root.transform, $"CrimsonLightningArc_{a}", segs,
                    startW, endW, arcStart, arcEnd, hdrGain: gain, tex: _beamGlowTex ?? _fallbackSoftTex);
                lightningBuffers[a] = new Vector3[segs];
            }

            // Camada 5: Centelhas incandescentes correndo ao longo do feixe
            int sparkCount = PerformanceProfile.IsLowSpec ? 2 : 4;
            var sparkMotes = new Transform[sparkCount];
            var sparkSeeds = new float[sparkCount];
            Color sparkColor = Color.Lerp(coreCol, goldCol, 0.5f);
            Texture2D sparkTex = _texPlasmaOrb ?? _fallbackSoftTex;
            for (int s = 0; s < sparkCount; s++)
            {
                var sp = CreateCleanPrimitive(PrimitiveType.Sphere, $"CrimsonBeamSpark_{s}", root.transform);
                sp.transform.localScale = Vector3.one * (0.065f + (s % 2) * 0.03f);
                ApplyAdditiveHdrMaterial(sp.GetComponent<Renderer>(), sparkColor, 4.6f, sparkTex);
                sparkMotes[s] = sp.transform;
                sparkSeeds[s] = s / (float)sparkCount;
            }

            // Camada 6: Luz dinâmica carmesim do pool no ponto médio do feixe
            var midLightHandle = AcquireSustainedProjectileLight(Vector3.Lerp(origin, initialTargetPos, 0.5f), crimsonCol, 4.2f, 6.2f, 0f);

            var beam = new ActiveCrimsonLightningBeam
            {
                Root = root,
                Origin = origin,
                TipPos = Vector3.Lerp(origin, initialTargetPos, 0.35f),
                LiveTargetGetter = liveTargetGetter,
                LateralSign = lateralSign,
                Elapsed = 0f,
                FadeElapsed = 0f,
                HoldDuration = CrimsonRifleBeamRules.BeamHoldAfterImpactSeconds,
                JitterAccum = 0f,
                TimePhase = (float)((origin.x * 1.37 + origin.z * 2.13) % 6.283),
                Impacted = false,
                BlockedByWall = false,
                CoreLine = coreLine,
                AuraLine = auraLine,
                TwinLine = twinLine,
                LightningLines = lightningLines,
                CoreBuffer = new Vector3[8],
                TwinBuffer = new Vector3[10],
                LightningBuffers = lightningBuffers,
                SparkMotes = sparkMotes,
                SparkSeeds = sparkSeeds,
                MidLightHandle = midLightHandle,
                CoreColor = coreCol,
                CrimsonColor = crimsonCol,
                GoldColor = goldCol
            };

            RefreshCrimsonBeamGeometry(beam, intensityScale: 1f);
            _crimsonBeams.Add(beam);
            return beam;
        }

        private void UpdateCrimsonLightningBeams(float dt)
        {
            for (int i = _crimsonBeams.Count - 1; i >= 0; i--)
            {
                var b = _crimsonBeams[i];
                if (b.Root == null)
                {
                    ReleaseSustainedLightSafe(ref b.MidLightHandle);
                    _crimsonBeams.RemoveAt(i);
                    continue;
                }

                b.Elapsed += dt;
                b.JitterAccum += dt;
                if (b.JitterAccum >= CrimsonRifleBeamRules.JitterIntervalSeconds)
                {
                    b.JitterAccum -= CrimsonRifleBeamRules.JitterIntervalSeconds;
                    b.TimePhase += 1.37f;
                }

                if (b.Impacted)
                {
                    b.FadeElapsed += dt;
                    if (!b.BlockedByWall && b.LiveTargetGetter != null)
                    {
                        var live = b.LiveTargetGetter();
                        if (live.HasValue) b.TipPos = live.Value;
                    }

                    float u = b.HoldDuration > 0.0001f ? Mathf.Clamp01(b.FadeElapsed / b.HoldDuration) : 1f;
                    if (u >= 1f)
                    {
                        ReleaseSustainedLightSafe(ref b.MidLightHandle);
                        SafeDestroy(b.Root);
                        _crimsonBeams.RemoveAt(i);
                        continue;
                    }

                    float intensity = Mathf.Pow(1f - u, 1.55f);
                    RefreshCrimsonBeamGeometry(b, intensity);
                }
                else
                {
                    // Durante o voo ultrarrápido: intensidade máxima com leve pulso elétrico
                    float pulse = 0.94f + 0.14f * Mathf.Sin(b.Elapsed * 72f);
                    RefreshCrimsonBeamGeometry(b, pulse);
                }
            }
        }

        private static void RefreshCrimsonBeamGeometry(ActiveCrimsonLightningBeam b, float intensityScale)
        {
            Vector3 start = b.Origin;
            Vector3 end = b.TipPos;
            Vector3 delta = end - start;
            float dist = delta.magnitude;
            if (dist < 0.05f)
            {
                delta = Vector3.forward * 0.25f;
                end = start + delta;
                dist = 0.25f;
            }

            Vector3 dir = delta / dist;
            Vector3 refUp = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.95f ? Vector3.right : Vector3.up;
            Vector3 right = Vector3.Cross(refUp, dir).normalized;
            Vector3 up = Vector3.Cross(dir, right).normalized;

            float widthFactor = Mathf.Clamp(intensityScale, 0.05f, 1.25f);
            float alpha = Mathf.Clamp01(intensityScale);

            // 1. Feixe central e aura carmesim
            int coreN = b.CoreBuffer.Length;
            for (int i = 0; i < coreN; i++)
            {
                float t = i / (float)(coreN - 1);
                float microSway = Mathf.Sin(t * 14f + b.TimePhase * 3.1f) * 0.015f * Mathf.Sin(t * Mathf.PI);
                b.CoreBuffer[i] = start + delta * t + right * microSway;
            }
            if (b.CoreLine != null)
            {
                b.CoreLine.SetPositions(b.CoreBuffer);
                ApplyBeamLineFade(b.CoreLine, CrimsonRifleBeamRules.CoreBeamStartWidth * widthFactor, CrimsonRifleBeamRules.CoreBeamEndWidth * widthFactor,
                    b.CoreColor, Color.Lerp(b.CoreColor, b.GoldColor, 0.45f), alpha);
            }
            if (b.AuraLine != null)
            {
                b.AuraLine.SetPositions(b.CoreBuffer);
                ApplyBeamLineFade(b.AuraLine, CrimsonRifleBeamRules.AuraBeamStartWidth * widthFactor, CrimsonRifleBeamRules.AuraBeamEndWidth * widthFactor,
                    b.CrimsonColor, new Color(b.CrimsonColor.r, b.CrimsonColor.g * 0.6f, b.CrimsonColor.b * 0.5f, 1f), alpha * 0.92f);
            }

            // 2. Feixe gêmeo paralelo convergente
            int twinN = b.TwinBuffer.Length;
            for (int i = 0; i < twinN; i++)
            {
                float t = i / (float)(twinN - 1);
                CrimsonRifleBeamRules.EvaluateTwinBeamOffset(t, b.LateralSign, out float rOff, out float uOff);
                b.TwinBuffer[i] = start + delta * t + right * rOff + up * uOff;
            }
            if (b.TwinLine != null)
            {
                b.TwinLine.SetPositions(b.TwinBuffer);
                ApplyBeamLineFade(b.TwinLine, CrimsonRifleBeamRules.TwinBeamStartWidth * widthFactor, CrimsonRifleBeamRules.TwinBeamEndWidth * widthFactor,
                    Color.Lerp(b.CoreColor, b.GoldColor, 0.35f), b.CrimsonColor, alpha * 0.95f);
            }

            // 3. 3–5 raios elétricos carmesim & dourado serpenteantes
            if (b.LightningLines != null)
            {
                for (int a = 0; a < b.LightningLines.Length; a++)
                {
                    var lr = b.LightningLines[a];
                    var buf = b.LightningBuffers[a];
                    if (lr == null || buf == null) continue;
                    int segs = buf.Length;
                    for (int s = 0; s < segs; s++)
                    {
                        float t = s / (float)(segs - 1);
                        CrimsonRifleBeamRules.EvaluateLightningArcOffset(a, t, dist, b.TimePhase, out float rOff, out float uOff);
                        buf[s] = start + delta * t + right * (rOff * b.LateralSign) + up * uOff;
                    }
                    lr.SetPositions(buf);

                    bool isGoldFilament = a >= 3;
                    Color c0 = isGoldFilament ? Color.Lerp(b.CoreColor, b.GoldColor, 0.45f) : Color.Lerp(b.CrimsonColor, b.GoldColor, 0.18f);
                    Color c1 = isGoldFilament ? b.GoldColor : new Color(1.00f, 0.10f, 0.06f, 1f);
                    float w0 = (isGoldFilament ? 0.042f : (0.056f - a * 0.006f)) * widthFactor;
                    float w1 = (isGoldFilament ? 0.016f : 0.022f) * widthFactor;
                    ApplyBeamLineFade(lr, w0, w1, c0, c1, alpha);
                }
            }

            // 4. Centelhas incandescentes correndo pelo raio
            if (b.SparkMotes != null)
            {
                for (int s = 0; s < b.SparkMotes.Length; s++)
                {
                    var tr = b.SparkMotes[s];
                    if (tr == null) continue;
                    float t = Mathf.Repeat(b.SparkSeeds[s] + b.Elapsed * 4.8f, 1f);
                    CrimsonRifleBeamRules.EvaluateLightningArcOffset(s % 3, t, dist, b.TimePhase, out float rOff, out float uOff);
                    tr.position = start + delta * t + right * (rOff * 1.15f * b.LateralSign) + up * (uOff * 1.15f);
                    float sc = (0.06f + (s % 2) * 0.03f) * alpha;
                    tr.localScale = Vector3.one * Mathf.Max(0.005f, sc);
                }
            }

            if (b.MidLightHandle != null && b.MidLightHandle.IsValid)
            {
                // Compensa o offset vertical (+1.15f) interno do VfxDynamicLightPool
                VfxDynamicLightPool.UpdateSustainedLight(b.MidLightHandle, (start + delta * 0.5f) - Vector3.up * SustainedLightVerticalOffset, alpha);
            }
        }

        private static LineRenderer CreateBeamLineRenderer(
            Transform parent,
            string name,
            int positionCount,
            float startWidth,
            float endWidth,
            Color startColor,
            Color endColor,
            float hdrGain,
            Texture2D tex)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = positionCount;
            lr.alignment = LineAlignment.View;
            lr.textureMode = LineTextureMode.Stretch;
            lr.numCornerVertices = 2;
            lr.numCapVertices = 2;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.startWidth = startWidth;
            lr.endWidth = endWidth;
            lr.startColor = startColor;
            lr.endColor = endColor;
            ApplyAdditiveHdrMaterial(lr, Color.white, hdrGain, tex);
            return lr;
        }

        private static void ApplyBeamLineFade(LineRenderer lr, float startW, float endW, Color startCol, Color endCol, float alpha)
        {
            lr.startWidth = startW;
            lr.endWidth = endW;
            startCol.a = alpha;
            endCol.a = alpha * 0.85f;
            lr.startColor = startCol;
            lr.endColor = endCol;
        }

        // =====================================================================
        // FLASH DE BOCA / CONJURAÇÃO & EXPLOSÃO DE IMPACTO POR ARMA
        // =====================================================================

        private void SpawnMuzzleEffect(WeaponBasicAttackProfile profile, Vector3 origin, Vector3 targetPos)
        {
            if (profile == null) return;
            Color primaryCol = new Color(profile.PrimaryR, profile.PrimaryG, profile.PrimaryB, 1f);
            Color secondaryCol = new Color(profile.SecondaryR, profile.SecondaryG, profile.SecondaryB, 1f);
            Color coreCol = new Color(profile.CoreR, profile.CoreG, profile.CoreB, 1f);
            bool isCrimsonRifle = profile.UsesCrimsonLightningBeam;

            var root = new GameObject($"PD_WeaponMuzzle_{profile.ProjectileKind}");
            root.transform.position = origin;
            Vector3 dir = targetPos - origin;
            if (dir.sqrMagnitude > 0.0001f)
                root.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);

            Texture2D ringTex = profile.ProjectileKind == WeaponBasicProjectileKind.ArcanePlasmaOrb
                ? (_texAnuCircle ?? _texShockRing ?? _fallbackSoftTex)
                : (_texMuzzleFlare ?? _texImpactStar ?? _fallbackSoftTex);

            float maxScale = isCrimsonRifle ? 1.12f
                : profile.ProjectileKind == WeaponBasicProjectileKind.ArcanePlasmaOrb ? 0.95f
                : profile.ProjectileKind == WeaponBasicProjectileKind.PlasmaBolt ? 0.82f
                : 0.56f;

            var ringA = CreateCleanQuad("MuzzleFlare", root.transform, primaryCol, isCrimsonRifle ? 4.4f : 3.6f, ringTex).transform;
            ringA.localScale = Vector3.one * 0.2f;

            Transform ringB = null;
            if (isCrimsonRifle)
            {
                var flareGold = CreateCleanQuad("MuzzleFlareGold", root.transform, secondaryCol, 4.6f, _texImpactStar ?? _fallbackSoftTex).transform;
                flareGold.localRotation = Quaternion.Euler(0f, 0f, 35f);
                flareGold.localScale = Vector3.one * 0.22f;
                ringB = flareGold;
            }

            var core = CreateCleanPrimitive(PrimitiveType.Sphere, "MuzzleCore", root.transform).transform;
            core.localScale = Vector3.one * (isCrimsonRifle ? 0.24f : 0.16f);
            ApplyAdditiveHdrMaterial(core.GetComponent<Renderer>(), coreCol, isCrimsonRifle ? 5.2f : 4.2f, _fallbackSoftTex);

            float duration = isCrimsonRifle ? 0.22f : (profile.ProjectileKind == WeaponBasicProjectileKind.ArcanePlasmaOrb ? 0.26f : 0.16f);
            float lightPower = isCrimsonRifle ? 5.4f : 4.0f;
            float lightRange = isCrimsonRifle ? 5.8f : 4.5f;
            // Compensa o offset vertical (+0.85f) interno do VfxDynamicLightPool
            VfxDynamicLightPool.SpawnFlashLight(
                origin - Vector3.up * FlashLightVerticalOffset,
                Color.Lerp(primaryCol, secondaryCol, 0.3f),
                lightPower,
                lightRange,
                duration,
                0.18f);

            _bursts.Add(new TransientBurst
            {
                Root = root,
                RingA = ringA,
                RingB = ringB,
                Core = core,
                Elapsed = 0f,
                Duration = duration,
                MaxScale = maxScale,
                SpinSpeedDeg = isCrimsonRifle ? 220f : (profile.ProjectileKind == WeaponBasicProjectileKind.ArcanePlasmaOrb ? 260f : 140f)
            });
        }

        private void SpawnImpactEffect(WeaponBasicAttackProfile profile, Vector3 impactPos, Vector3 incomingDir)
        {
            if (profile == null) return;
            Color primaryCol = new Color(profile.PrimaryR, profile.PrimaryG, profile.PrimaryB, 1f);
            Color secondaryCol = new Color(profile.SecondaryR, profile.SecondaryG, profile.SecondaryB, 1f);
            Color coreCol = new Color(profile.CoreR, profile.CoreG, profile.CoreB, 1f);

            var root = new GameObject($"PD_WeaponImpact_{profile.ProjectileKind}");
            root.transform.position = impactPos;
            if (incomingDir.sqrMagnitude > 0.0001f)
                root.transform.rotation = Quaternion.LookRotation(-incomingDir.normalized, Vector3.up);

            bool isArcane = profile.ProjectileKind == WeaponBasicProjectileKind.ArcanePlasmaOrb;
            bool isPlasma = profile.ProjectileKind == WeaponBasicProjectileKind.PlasmaBolt;
            bool isCrimsonRifle = profile.UsesCrimsonLightningBeam;

            Texture2D mainImpactTex = isCrimsonRifle
                ? (_texImpactStar ?? _fallbackSoftTex)
                : isPlasma
                    ? (_texSparkCyan ?? _texImpactStar ?? _fallbackSoftTex)
                    : isArcane
                        ? (_texAnuCircle ?? _texShockRing ?? _fallbackSoftTex)
                        : (_texImpactStar ?? _fallbackSoftTex);

            var ringA = CreateCleanQuad("ImpactStar", root.transform, primaryCol, isCrimsonRifle ? 4.8f : 4.0f, mainImpactTex).transform;
            ringA.localScale = Vector3.one * 0.25f;

            var ringBGo = new GameObject("ImpactShockRing");
            ringBGo.transform.SetParent(root.transform, false);
            ringBGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ringBGo.AddComponent<MeshFilter>().sharedMesh = _ringMesh;
            ApplyAdditiveHdrMaterial(ringBGo.AddComponent<MeshRenderer>(), secondaryCol, isCrimsonRifle ? 4.2f : 3.2f, _texShockRing ?? _fallbackSoftTex);

            var core = CreateCleanPrimitive(PrimitiveType.Sphere, "ImpactCore", root.transform).transform;
            core.localScale = Vector3.one * (isArcane ? 0.42f : (isCrimsonRifle ? 0.36f : 0.28f));
            ApplyAdditiveHdrMaterial(core.GetComponent<Renderer>(), coreCol, isCrimsonRifle ? 5.4f : 4.6f, _fallbackSoftTex);

            float duration = isArcane ? 0.34f : (isCrimsonRifle ? 0.28f : 0.22f);
            float lightPower = isCrimsonRifle ? 6.0f : (isArcane ? 5.2f : (isPlasma ? 4.8f : 3.2f));
            float lightRange = isCrimsonRifle || isArcane ? 6.5f : 5.0f;
            // Compensa o offset vertical (+0.85f) interno do VfxDynamicLightPool
            VfxDynamicLightPool.SpawnFlashLight(
                impactPos - Vector3.up * FlashLightVerticalOffset,
                primaryCol,
                lightPower,
                lightRange,
                duration,
                0.22f);

            _bursts.Add(new TransientBurst
            {
                Root = root,
                RingA = ringA,
                RingB = ringBGo.transform,
                Core = core,
                Elapsed = 0f,
                Duration = duration,
                MaxScale = isArcane ? 1.75f : (isCrimsonRifle ? 1.65f : (isPlasma ? 1.35f : 1.05f)),
                SpinSpeedDeg = isArcane ? 340f : (isCrimsonRifle ? 280f : 190f)
            });
        }

        // =====================================================================
        // UTILITÁRIOS PROCEDURAIS & MATERIAIS URP-SAFE
        // =====================================================================

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCaches()
        {
            ReleaseSharedAssets();
            _texturesResolved = false;
            _texMuzzleFlare = null;
            _texPlasmaOrb = null;
            _texSparkCyan = null;
            _texPierceStreak = null;
            _texImpactStar = null;
            _texShockRing = null;
            _texAnuCircle = null;
            _texVortexSwirl = null;
            _cachedAdditiveShader = null;
            _cachedLitShader = null;
            _sharedMpb = null;
            _trailWidthCurveCache.Clear();
            _trailGradientCache.Clear();
            _scratchTrailGradient = null;
        }

        /// <summary>Libera materiais, texturas e meshes procedurais compartilhados em cache.</summary>
        public static void ReleaseSharedAssets()
        {
            SafeDestroyObject(_additiveDefaultMaterial);
            _additiveDefaultMaterial = null;

            foreach (var kv in _additiveMaterialCache)
                SafeDestroyObject(kv.Value);
            _additiveMaterialCache.Clear();

            foreach (var kv in _litMaterialCache)
                SafeDestroyObject(kv.Value);
            _litMaterialCache.Clear();

            SafeDestroyObject(_fallbackSoftTex);
            _fallbackSoftTex = null;
            SafeDestroyObject(_beamGlowTex);
            _beamGlowTex = null;

            SafeDestroyObject(_arrowHeadMesh);
            _arrowHeadMesh = null;
            SafeDestroyObject(_ringMesh);
            _ringMesh = null;
            SafeDestroyObject(_quadMesh);
            _quadMesh = null;
        }

        private static void EnsureSharedAssets()
        {
            if (!_texturesResolved)
            {
                _texturesResolved = true;
                _texMuzzleFlare = Resources.Load<Texture2D>("Textures/VFX/Laser/vfx_laser_muzzle_flare");
                _texPlasmaOrb = Resources.Load<Texture2D>("Textures/VFX/Laser/vfx_laser_muzzle_plasma_orb");
                _texSparkCyan = Resources.Load<Texture2D>("Textures/VFX/Laser/vfx_laser_spark_cyan_burst");
                _texPierceStreak = Resources.Load<Texture2D>("Textures/VFX/vfx_01b_pierce_streak");
                _texImpactStar = Resources.Load<Texture2D>("Textures/VFX/vfx_07_impact_star");
                _texShockRing = Resources.Load<Texture2D>("Textures/VFX/vfx_07b_shockwave_ring");
                _texAnuCircle = Resources.Load<Texture2D>("Textures/VFX/vfx_05_anu_circle");
                _texVortexSwirl = Resources.Load<Texture2D>("Textures/VFX/vfx_vortex_swirl");
            }

            if (_fallbackSoftTex == null)
            {
                _fallbackSoftTex = new Texture2D(64, 64, TextureFormat.RGBA32, false)
                {
                    name = "PD_WeaponProj_FallbackSoftTex",
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                for (int y = 0; y < 64; y++)
                {
                    for (int x = 0; x < 64; x++)
                    {
                        float dx = (x / 63f - 0.5f) * 2f;
                        float dy = (y / 63f - 0.5f) * 2f;
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);
                        float r = Mathf.Clamp01(1f - dist);
                        float a = dist >= 0.96f ? 0f : Mathf.Pow(r, 2.2f);
                        _fallbackSoftTex.SetPixel(x, y, new Color(a, a, a, a));
                    }
                }
                _fallbackSoftTex.Apply(false, false);
            }

            if (_beamGlowTex == null)
            {
                // Textura de feixe volumétrico horizontal: centro incandescente suavizando para 0 nas bordas superior/inferior
                _beamGlowTex = new Texture2D(64, 64, TextureFormat.RGBA32, false)
                {
                    name = "PD_WeaponProj_BeamGlowTex",
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
                for (int y = 0; y < 64; y++)
                {
                    float ny = Mathf.Abs((y / 63f - 0.5f) * 2f);
                    float core = Mathf.Exp(-ny * ny * 10.0f);
                    float glow = Mathf.Pow(Mathf.Clamp01(1f - ny), 1.85f) * 0.72f;
                    float band = Mathf.Clamp01(core + glow);
                    for (int x = 0; x < 64; x++)
                    {
                        float nx = x / 63f;
                        float endFade = Mathf.Clamp01(nx * 14f) * Mathf.Clamp01((1f - nx) * 14f);
                        float a = band * (0.35f + 0.65f * endFade);
                        _beamGlowTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                }
                _beamGlowTex.Apply(false, false);
            }

            if (_arrowHeadMesh == null) _arrowHeadMesh = BuildArrowHeadMesh();
            if (_ringMesh == null) _ringMesh = BuildFlatRingMesh(24, 0.36f, 0.50f);
            if (_quadMesh == null) _quadMesh = BuildDoubleSidedQuadMesh();
        }

        private static GameObject CreateCleanPrimitive(PrimitiveType type, string name, Transform parent)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return go;
        }

        private static GameObject CreateCleanQuad(string name, Transform parent, Color color, float hdrGain, Texture2D tex)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = _quadMesh;
            var r = go.AddComponent<MeshRenderer>();
            ApplyAdditiveHdrMaterial(r, color, hdrGain, tex);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        private static void AddTrail(GameObject host, float time, float startWidth, float endWidth, Color startCol, Color endCol, float hdrIntensity)
        {
            var tr = host.AddComponent<TrailRenderer>();
            tr.time = time;
            tr.minVertexDistance = 0.08f;
            tr.autodestruct = false;
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.alignment = LineAlignment.View;
            tr.widthMultiplier = Mathf.Max(0.0001f, startWidth);
            tr.widthCurve = GetCachedTrailWidthCurve(startWidth, endWidth);
            tr.colorGradient = GetCachedTrailGradient(startCol, endCol);
            ApplyAdditiveHdrMaterial(tr, Color.white, hdrIntensity, _fallbackSoftTex);
        }

        private static AnimationCurve GetCachedTrailWidthCurve(float startWidth, float endWidth)
        {
            float ratio = startWidth > 0.0001f ? Mathf.Clamp01(endWidth / startWidth) : 0f;
            int key = Mathf.RoundToInt(ratio * 1000f);
            if (_trailWidthCurveCache.TryGetValue(key, out var cached))
                return cached;

            var curve = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.35f, 0.65f),
                new Keyframe(1f, key / 1000f));
            if (_trailWidthCurveCache.Count < MaxCachedTrailCurves)
                _trailWidthCurveCache[key] = curve;
            return curve;
        }

        private static Gradient GetCachedTrailGradient(Color startCol, Color endCol)
        {
            var key = new TrailGradientKey(startCol, endCol);
            if (_trailGradientCache.TryGetValue(key, out var cached))
                return cached;

            _scratchTrailColorKeys[0] = new GradientColorKey(startCol, 0f);
            _scratchTrailColorKeys[1] = new GradientColorKey(endCol, 0.55f);
            _scratchTrailColorKeys[2] = new GradientColorKey(endCol * 0.4f, 1f);

            if (_trailGradientCache.Count < MaxCachedTrailGradients)
            {
                var grad = new Gradient();
                grad.SetKeys(_scratchTrailColorKeys, _trailAlphaKeys);
                _trailGradientCache[key] = grad;
                return grad;
            }

            if (_scratchTrailGradient == null)
                _scratchTrailGradient = new Gradient();
            _scratchTrailGradient.SetKeys(_scratchTrailColorKeys, _trailAlphaKeys);
            return _scratchTrailGradient;
        }

        private static VfxDynamicLightPool.SustainedLightHandle AcquireSustainedProjectileLight(
            Vector3 worldPos,
            Color color,
            float intensity,
            float range,
            float flickerAmp = 0.14f)
        {
            // Mantém folga para clarões de boca/impacto e campos persistentes sem sobrescrever slot ativo
            if (VfxDynamicLightPool.ActiveLightCount >= VfxDynamicLightPool.MaxSimultaneousLights - ProjectileSustainedLightHeadroom)
                return null;

            // Compensa o offset vertical (+1.15f) interno do VfxDynamicLightPool
            return VfxDynamicLightPool.AcquireSustainedLight(
                worldPos - Vector3.up * SustainedLightVerticalOffset,
                color,
                intensity,
                range,
                flickerAmp);
        }

        private static void ReleaseSustainedLightSafe(ref VfxDynamicLightPool.SustainedLightHandle handle)
        {
            if (handle == null) return;
            VfxDynamicLightPool.ReleaseSustainedLight(handle);
            handle = null;
        }

        private static Shader ResolveAdditiveShader()
        {
            if (_cachedAdditiveShader != null) return _cachedAdditiveShader;
            _cachedAdditiveShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Sprites/Default");
            return _cachedAdditiveShader;
        }

        private static Shader ResolveLitShader()
        {
            if (_cachedLitShader != null) return _cachedLitShader;
            _cachedLitShader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            return _cachedLitShader;
        }

        private static Material GetOrCreateAdditiveBaseMaterial(Texture2D tex)
        {
            if (tex == null)
            {
                if (_additiveDefaultMaterial != null) return _additiveDefaultMaterial;
                _additiveDefaultMaterial = BuildAdditiveBaseMaterial(null);
                return _additiveDefaultMaterial;
            }

            if (_additiveMaterialCache.TryGetValue(tex, out var cached) && cached != null)
                return cached;

            var created = BuildAdditiveBaseMaterial(tex);
            if (created != null)
                _additiveMaterialCache[tex] = created;
            return created;
        }

        private static Material BuildAdditiveBaseMaterial(Texture2D tex)
        {
            Shader sh = ResolveAdditiveShader();
            if (sh == null) return null;

            string label = tex != null && !string.IsNullOrEmpty(tex.name) ? tex.name : "Default";
            var mat = new Material(sh)
            {
                name = $"PD_WeaponProj_Add_{label}",
                hideFlags = HideFlags.HideAndDontSave
            };
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, Color.white);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, Color.white);
            if (tex != null)
            {
                if (mat.HasProperty(BaseMapId)) mat.SetTexture(BaseMapId, tex);
                if (mat.HasProperty(MainTexId)) mat.SetTexture(MainTexId, tex);
            }
            if (mat.HasProperty(SurfaceId)) mat.SetFloat(SurfaceId, 1f); // Transparent
            if (mat.HasProperty(BlendId)) mat.SetFloat(BlendId, 2f);     // Additive
            if (mat.HasProperty(SrcBlendId)) mat.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
            if (mat.HasProperty(DstBlendId)) mat.SetFloat(DstBlendId, (float)BlendMode.One);
            if (mat.HasProperty(CullId)) mat.SetFloat(CullId, 0f);       // Double-sided
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_BLENDMODE_ADD");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
            if (mat.HasProperty(ZWriteId)) mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3020;
            return mat;
        }

        private static Material GetOrCreateLitMetallicBaseMaterial(float metallic, float smoothness)
        {
            int mQ = Mathf.Clamp(Mathf.RoundToInt(metallic * 100f), 0, 100);
            int sQ = Mathf.Clamp(Mathf.RoundToInt(smoothness * 100f), 0, 100);
            int key = (mQ << 8) | sQ;
            if (_litMaterialCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            Shader sh = ResolveLitShader();
            if (sh == null) return null;

            var mat = new Material(sh)
            {
                name = $"PD_WeaponProj_Lit_M{mQ}_S{sQ}",
                hideFlags = HideFlags.HideAndDontSave
            };
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, Color.white);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, Color.white);
            if (mat.HasProperty(MetallicId)) mat.SetFloat(MetallicId, mQ / 100f);
            if (mat.HasProperty(SmoothnessId)) mat.SetFloat(SmoothnessId, sQ / 100f);
            if (mat.HasProperty(EmissionColorId))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor(EmissionColorId, Color.black);
            }
            _litMaterialCache[key] = mat;
            return mat;
        }

        private static void ApplyAdditiveHdrMaterial(Renderer r, Color color, float hdrGain, Texture2D tex)
        {
            if (r == null) return;
            var mat = GetOrCreateAdditiveBaseMaterial(tex);
            if (mat == null) return;

            r.sharedMaterial = mat;
            if (_sharedMpb == null) _sharedMpb = new MaterialPropertyBlock();
            _sharedMpb.Clear();
            Color hdr = new Color(color.r * hdrGain, color.g * hdrGain, color.b * hdrGain, 1f);
            if (mat.HasProperty(BaseColorId)) _sharedMpb.SetColor(BaseColorId, hdr);
            if (mat.HasProperty(ColorId)) _sharedMpb.SetColor(ColorId, hdr);
            r.SetPropertyBlock(_sharedMpb);
        }

        private static void ApplyLitMetallicMaterial(Renderer r, Color baseColor, Color emission, float metallic, float smoothness)
        {
            if (r == null) return;
            var mat = GetOrCreateLitMetallicBaseMaterial(metallic, smoothness);
            if (mat == null) return;

            r.sharedMaterial = mat;
            if (_sharedMpb == null) _sharedMpb = new MaterialPropertyBlock();
            _sharedMpb.Clear();
            if (mat.HasProperty(BaseColorId)) _sharedMpb.SetColor(BaseColorId, baseColor);
            if (mat.HasProperty(ColorId)) _sharedMpb.SetColor(ColorId, baseColor);
            if (mat.HasProperty(EmissionColorId)) _sharedMpb.SetColor(EmissionColorId, emission);
            r.SetPropertyBlock(_sharedMpb);
        }

        private static Mesh BuildArrowHeadMesh()
        {
            // Ponta de flecha piramidal de 4 faces alinhada com a ponta em +Z
            var mesh = new Mesh { name = "PD_ArrowHead", hideFlags = HideFlags.HideAndDontSave };
            Vector3 tip = new Vector3(0f, 0f, 1.0f);
            Vector3 tail = new Vector3(0f, 0f, -0.35f);
            Vector3 top = new Vector3(0f, 0.5f, 0f);
            Vector3 bot = new Vector3(0f, -0.5f, 0f);
            Vector3 right = new Vector3(0.5f, 0f, 0f);
            Vector3 left = new Vector3(-0.5f, 0f, 0f);

            mesh.vertices = new[] { tip, top, right, bot, left, tail };
            mesh.triangles = new[]
            {
                0, 2, 1,
                0, 3, 2,
                0, 4, 3,
                0, 1, 4,
                5, 1, 2,
                5, 2, 3,
                5, 3, 4,
                5, 4, 1
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildFlatRingMesh(int segments, float innerR, float outerR)
        {
            var mesh = new Mesh { name = "PD_OrbitalRing", hideFlags = HideFlags.HideAndDontSave };
            int count = (segments + 1) * 2;
            var verts = new Vector3[count];
            var uvs = new Vector2[count];
            var tris = new int[segments * 12]; // frente e verso

            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float a = t * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                int vi = i * 2;
                verts[vi] = new Vector3(c * innerR, s * innerR, 0f);
                verts[vi + 1] = new Vector3(c * outerR, s * outerR, 0f);
                uvs[vi] = new Vector2(0.5f + c * 0.36f, 0.5f + s * 0.36f);
                uvs[vi + 1] = new Vector2(0.5f + c * 0.50f, 0.5f + s * 0.50f);
            }

            int ti = 0;
            for (int i = 0; i < segments; i++)
            {
                int v0 = i * 2;
                int v1 = v0 + 1;
                int v2 = v0 + 2;
                int v3 = v0 + 3;
                // Frente
                tris[ti++] = v0; tris[ti++] = v1; tris[ti++] = v2;
                tris[ti++] = v2; tris[ti++] = v1; tris[ti++] = v3;
                // Verso
                tris[ti++] = v0; tris[ti++] = v2; tris[ti++] = v1;
                tris[ti++] = v2; tris[ti++] = v3; tris[ti++] = v1;
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildDoubleSidedQuadMesh()
        {
            var mesh = new Mesh { name = "PD_DoubleQuad", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void SafeDestroy(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        private static void SafeDestroyObject(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
