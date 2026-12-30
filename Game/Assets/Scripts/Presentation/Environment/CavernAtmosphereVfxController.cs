using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Environment
{
    /// <summary>
    /// Sistema unificado AAA de Atmosfera, Luzes Volumétricas e Névoas de Caverna para os Cenários 1 (Khar-Dûn)
    /// e 2 (Vael-Mora — Grande Caverna da Serpente, Abismo Submerso e Clima de Superfície):
    /// 1) Feixes diagonais multi-raios de luz volumétrica (<c>PD_CavernVolumetricGodRay</c>) com 3 planos cruzados
    ///    suaves por Fresnel + poça de luz solar rebatida no chão/água abaixo de cada feixe;
    /// 2) Mantos rasteiros de névoa volumétrica ondulante (<c>PD_CavernVolumetricMist</c>) em camadas sobrepostas
    ///    (esmeralda sobre poças d'água, violeta-índigo místico junto aos paredões rochosos, brasa âmbar perto de magma);
    /// 3) Braseiros / tochas esculpidas de ferro escuro com núcleo HDR pulsante, halo quente no piso e luz pontual
    ///    controlada por orçamento (criando contraste chiaroscuro de 3 tons: rocha violeta × névoa esmeralda × fogo âmbar);
    /// 4) Campos GPU leves de vaga-lumes dourados, esporos bioluminescentes e poeira luminosa nos raios de luz.
    ///
    /// Zero GC por quadro no Update; todos os god-rays e névoas compartilham materiais via <see cref="MaterialPropertyBlock"/>
    /// preservando SRP Batcher e respeitando <see cref="PerformanceProfile.IsLowSpec"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CavernAtmosphereVfxController : MonoBehaviour
    {
        public const string GodRayShaderResource = "Shaders/Environment/PD_CavernVolumetricGodRay";
        public const string GodRayShaderName = "PlanetDiscover/Environment/CavernVolumetricGodRay";
        public const string MistShaderResource = "Shaders/Environment/PD_CavernVolumetricMist";
        public const string MistShaderName = "PlanetDiscover/Environment/CavernVolumetricMist";
        public const string StandingBrazierResourcePath = "Models/EnvironmentKit/Phase1/int_standing_brazier_fire";

        public const float SconceCombatSocketClearanceMeters = 6.0f;
        public const float SconceGameplaySocketClearanceMeters = 3.2f;
        public const float SconceSolidPropClearanceMeters = 1.8f;
        public const float SconceEnclosureWallClearanceMeters = 0.48f;
        public const float SconceInterSpacingMeters = 4.0f;
        public const float SconceMarginHalfExtentMeters = 0.45f;

        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropSecondaryColor = Shader.PropertyToID("_SecondaryColor");
        private static readonly int PropIntensity = Shader.PropertyToID("_Intensity");
        private static readonly int PropStreakCount = Shader.PropertyToID("_StreakCount");
        private static readonly int PropPhaseOffset = Shader.PropertyToID("_PhaseOffset");
        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropEdgeColor = Shader.PropertyToID("_EdgeColor");
        private static readonly int PropDensity = Shader.PropertyToID("_Density");
        private static readonly int PropNoiseScale = Shader.PropertyToID("_NoiseScale");
        private static readonly int PropDriftSpeed = Shader.PropertyToID("_DriftSpeed");

        private static Mesh s_unitQuadMesh;
        private static Mesh s_horizontalQuadMesh;
        private static Texture2D s_softGlowParticleTex;
        private static GameObject s_brazierPrefab;
        private static bool s_brazierLoadAttempted;
        private static readonly Collider[] s_sconceOverlapBuf = new Collider[96];

        private struct AnimatedSconce
        {
            public Light PointLight;
            public Transform FlameCore;
            public float BaseIntensity;
            public float BaseRange;
            public Vector3 BaseFlameScale;
            public float Seed;
        }

        private readonly List<AnimatedSconce> _animatedSconces = new List<AnimatedSconce>(16);
        private readonly List<Material> _ownedMaterials = new List<Material>(8);

        private Material _godRayMat;
        private Material _mistAlphaMat;
        private Material _glowAddMat;
        private Material _sconceIronMat;
        private Material _sconceFlameMat;
        private Material _particleGlowMat;
        private MaterialPropertyBlock _mpb;

        public int GodRayShaftCount { get; private set; }
        public int MistBlanketCount { get; private set; }
        public int SconceCount { get; private set; }
        public int AmbientParticleFieldCount { get; private set; }

        public Material SharedGodRayMaterial => _godRayMat;
        public Material SharedMistMaterial => _mistAlphaMat;
        public Material SharedBounceGlowMaterial => _glowAddMat;

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] == null) continue;
                if (Application.isPlaying) Destroy(_ownedMaterials[i]);
                else DestroyImmediate(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();
        }

        private void Update()
        {
            if (_animatedSconces.Count == 0) return;
            float t = Time.time;
            for (int i = 0; i < _animatedSconces.Count; i++)
            {
                var sc = _animatedSconces[i];
                float flicker = 0.88f
                    + 0.08f * Mathf.Sin(t * 4.7f + sc.Seed)
                    + 0.05f * Mathf.Sin(t * 11.3f + sc.Seed * 2.1f);
                if (sc.PointLight != null)
                {
                    sc.PointLight.intensity = sc.BaseIntensity * flicker;
                    sc.PointLight.range = sc.BaseRange * (0.97f + 0.03f * flicker);
                }
                if (sc.FlameCore != null)
                {
                    float fy = 0.90f + 0.18f * flicker;
                    sc.FlameCore.localScale = new Vector3(
                        sc.BaseFlameScale.x * (0.96f + 0.06f * flicker),
                        sc.BaseFlameScale.y * fy,
                        sc.BaseFlameScale.z * (0.96f + 0.06f * flicker));
                }
            }
        }

        // =========================================================================
        // 1. CENÁRIO 1 — KHAR-DÛN (CAVERNAS B & C)
        // =========================================================================
        public static CavernAtmosphereVfxController EnsureForKharDunCavern(
            Transform parent,
            bool isCenarioB,
            IReadOnlyList<Vector3> waterPoolCenters,
            Vector3 boundsMin,
            Vector3 boundsMax,
            Func<Vector3, bool> isWalkableGround = null)
        {
            if (parent == null) return null;
            var existing = parent.GetComponentInChildren<CavernAtmosphereVfxController>(true);
            if (existing != null) return existing;

            var go = new GameObject(isCenarioB ? "KharDun_CenB_CavernAtmosphereVFX" : "KharDun_CenC_CavernAtmosphereVFX");
            go.transform.SetParent(parent, false);
            var ctrl = go.AddComponent<CavernAtmosphereVfxController>();
            ctrl.BuildKharDunCavernAtmosphere(isCenarioB, waterPoolCenters, boundsMin, boundsMax, isWalkableGround);
            return ctrl;
        }

        /// <summary>
        /// Garante que cada braseiro/tocha fique apoiado em piso andável real (jamais flutuando sobre abismo
        /// ou incrustado em parede), buscando o anel radial mais próximo quando o ponto bruto não for válido.
        /// </summary>
        public static bool TrySnapSconceToWalkableTile(
            Vector3 poolCenter,
            Vector3 preferredOffset,
            float tileSize,
            Func<Vector3, bool> isWalkableGround,
            out Vector3 snappedPos)
        {
            Vector3 raw = poolCenter + preferredOffset;
            if (isWalkableGround == null || isWalkableGround(raw))
            {
                snappedPos = raw;
                return true;
            }

            float step = Mathf.Max(0.8f, tileSize);
            bool found = false;
            float bestDistSq = float.MaxValue;
            Vector3 best = raw;

            for (int ring = 1; ring <= 4; ring++)
            {
                for (int dx = -ring; dx <= ring; dx++)
                for (int dz = -ring; dz <= ring; dz++)
                {
                    if (Mathf.Abs(dx) != ring && Mathf.Abs(dz) != ring) continue;
                    Vector3 cand = new Vector3(raw.x + dx * step, raw.y, raw.z + dz * step);
                    if (!isWalkableGround(cand)) continue;
                    float poolDist = Vector2.Distance(new Vector2(cand.x, cand.z), new Vector2(poolCenter.x, poolCenter.z));
                    if (poolDist < 2.6f) continue; // mantém fora do centro da poça d'água
                    float dSq = (cand - raw).sqrMagnitude;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        best = cand;
                        found = true;
                    }
                }
                if (found) break;
            }

            snappedPos = best;
            return found;
        }

        private sealed class SconcePlacementContext
        {
            public struct PropObb
            {
                public float Wx;
                public float Wz;
                public float HalfX;
                public float HalfZ;
                public float YawDeg;
            }

            public bool IsCenarioB;
            public KharDunCenarioBGridData GridB;
            public KharDunCenarioCGridData GridC;
            public Vector3 BoundsMin;
            public Vector3 BoundsMax;
            public bool HasValidBounds;
            public readonly List<Vector2> CombatAndCheckpointSockets = new List<Vector2>(96);
            public readonly List<Vector2> OtherSockets = new List<Vector2>(24);
            public readonly List<PropObb> CatalogPropObbs = new List<PropObb>(192);
            public readonly List<Vector2> PoolCentersXZ = new List<Vector2>(24);
            public readonly List<Vector2> PlacedSconcesXZ = new List<Vector2>(16);
        }

        private static SconcePlacementContext BuildSconcePlacementContext(
            Transform vfxRoot,
            bool isCenarioB,
            IReadOnlyList<Vector3> waterPoolCenters,
            Vector3 boundsMin,
            Vector3 boundsMax)
        {
            var ctx = new SconcePlacementContext
            {
                IsCenarioB = isCenarioB,
                BoundsMin = boundsMin,
                BoundsMax = boundsMax,
                HasValidBounds = boundsMax.x > boundsMin.x + 4f && boundsMax.z > boundsMin.z + 4f
            };

            if (waterPoolCenters != null)
            {
                for (int i = 0; i < waterPoolCenters.Count; i++)
                    ctx.PoolCentersXZ.Add(new Vector2(waterPoolCenters[i].x, waterPoolCenters[i].z));
            }

            bool looksLikeCenarioC = !isCenarioB && (boundsMin.x < -100f || (boundsMax.x - boundsMin.x) > 150f);
            bool looksLikeCenarioB = isCenarioB && boundsMin.x >= -10f && boundsMax.x <= 90f;

            if (looksLikeCenarioC)
            {
                var gridC = KharDunCenarioCGridData.Build();
                ctx.GridC = gridC;
                for (int i = 0; i < gridC.Sockets.Count; i++)
                {
                    var s = gridC.Sockets[i];
                    if (s == null) continue;
                    var pos = new Vector2(
                        KharDunCenarioCGridData.GridToWorldX(s.GridX),
                        KharDunCenarioCGridData.GridToWorldZ(s.GridY));
                    bool isCombatOrCheckpoint =
                        s.Category == KharDunCenarioCSocketCategory.EncounterEnemy
                        || s.Category == KharDunCenarioCSocketCategory.MiniBoss
                        || s.Category == KharDunCenarioCSocketCategory.FinalBoss
                        || s.Category == KharDunCenarioCSocketCategory.Checkpoint;
                    AddUniqueSocketXZ(isCombatOrCheckpoint ? ctx.CombatAndCheckpointSockets : ctx.OtherSockets, pos);
                }

                var props = KharDunCenarioCEpicDressingCatalog.BuildAllProps();
                for (int i = 0; i < props.Count; i++)
                {
                    var spec = props[i];
                    if (spec == null || spec.Role == KharDunCenarioCPropRole.FloorInlay) continue;
                    string effPath = KharDunCenarioCEpicDressingCatalog.ResolveEffectiveResourcePath(spec);
                    if (KharDunCenarioCEpicDressingCatalog.IsWalkableFloraOrMushroomPath(effPath)
                        || KharDunCenarioCEpicDressingCatalog.IsWalkableFloraOrMushroomPath(spec.ResourcePath))
                        continue;

                    KharDunCenarioCEpicDressingCatalog.ComputePropFootprint(spec, out float hx, out float hz, out _);
                    ctx.CatalogPropObbs.Add(new SconcePlacementContext.PropObb
                    {
                        Wx = KharDunCenarioCGridData.GridToWorldX(spec.GridX),
                        Wz = KharDunCenarioCGridData.GridToWorldZ(spec.GridY),
                        HalfX = hx,
                        HalfZ = hz,
                        YawDeg = spec.YawDegrees
                    });
                }

                for (int g = 0; g < KharDunCenarioCGridData.BossArenaGateCount; g++)
                {
                    KharDunCenarioCGridData.GetBossArenaGate(g, out int gx0, out int gy0, out _, out int gy1);
                    KharDunCenarioCEpicDressingCatalog.GetBossGatePylonSpec(
                        g, out string resPath, out _, out float targetH, out float extraZ);
                    var pylonSpec = new KharDunCenarioCEpicPropSpec
                    {
                        Id = $"BossGate{g}_Pylon",
                        Role = KharDunCenarioCPropRole.CitadelSentinel,
                        ResourcePath = resPath,
                        TargetHeightMeters = targetH
                    };
                    KharDunCenarioCEpicDressingCatalog.ComputePropFootprint(pylonSpec, out float phx, out float phz, out _);
                    float gxW = KharDunCenarioCGridData.GridToWorldX(gx0) + 0.35f;
                    ctx.CatalogPropObbs.Add(new SconcePlacementContext.PropObb
                    {
                        Wx = gxW,
                        Wz = KharDunCenarioCGridData.GridToWorldZ(gy0) + extraZ,
                        HalfX = phx,
                        HalfZ = phz,
                        YawDeg = 180f
                    });
                    ctx.CatalogPropObbs.Add(new SconcePlacementContext.PropObb
                    {
                        Wx = gxW,
                        Wz = KharDunCenarioCGridData.GridToWorldZ(gy1) - extraZ,
                        HalfX = phx,
                        HalfZ = phz,
                        YawDeg = 0f
                    });
                }
            }
            else if (looksLikeCenarioB)
            {
                var gridB = KharDunCenarioBGridData.Build();
                ctx.GridB = gridB;
                for (int i = 0; i < gridB.Sockets.Count; i++)
                {
                    var s = gridB.Sockets[i];
                    if (s == null) continue;
                    var pos = new Vector2(
                        KharDunCenarioBGridData.GridToWorldX(s.GridX),
                        KharDunCenarioBGridData.GridToWorldZ(s.GridY));
                    bool isCriticalSocket =
                        s.Category == KharDunCenarioBSocketCategory.Checkpoint
                        || s.Category == KharDunCenarioBSocketCategory.PuzzlePillar
                        || s.Category == KharDunCenarioBSocketCategory.CrystalPedestal
                        || s.Category == KharDunCenarioBSocketCategory.CrystalBridge
                        || s.Category == KharDunCenarioBSocketCategory.InscriptionTablet
                        || s.Category == KharDunCenarioBSocketCategory.HiddenPortal
                        || s.Category == KharDunCenarioBSocketCategory.PortalTrigger
                        || s.Category == KharDunCenarioBSocketCategory.CavernEncounterEnemy
                        || s.Category == KharDunCenarioBSocketCategory.AmbushStoneMonster;
                    AddUniqueSocketXZ(isCriticalSocket ? ctx.CombatAndCheckpointSockets : ctx.OtherSockets, pos);
                }
            }

            CollectLiveSceneSockets(ctx, GameObject.Find("06_Gameplay_Sockets_And_Triggers")?.transform);
            CollectLiveSceneSockets(ctx, GameObject.Find("05_Gameplay_Sockets_And_Triggers")?.transform);
            if (vfxRoot != null)
                CollectLiveSceneSockets(ctx, vfxRoot.root);

            return ctx;
        }

        private static void AddUniqueSocketXZ(List<Vector2> list, Vector2 xz)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if ((list[i] - xz).sqrMagnitude < 0.25f * 0.25f)
                    return;
            }
            list.Add(xz);
        }

        private static void CollectLiveSceneSockets(SconcePlacementContext ctx, Transform root)
        {
            if (ctx == null || root == null) return;
            var children = root.GetComponentsInChildren<Transform>(false);
            for (int i = 0; i < children.Length; i++)
            {
                var tr = children[i];
                if (tr == null) continue;
                string n = tr.name;
                if (string.IsNullOrEmpty(n)) continue;
                bool isSocket = n.StartsWith("Socket_", StringComparison.Ordinal) || n.StartsWith("Trigger_", StringComparison.Ordinal);
                if (!isSocket) continue;

                var xz = new Vector2(tr.position.x, tr.position.z);
                bool isCombatOrCheckpoint =
                    n.StartsWith("Socket_Encounter_", StringComparison.Ordinal)
                    || n.StartsWith("Socket_MiniBoss_", StringComparison.Ordinal)
                    || n.StartsWith("Socket_General_", StringComparison.Ordinal)
                    || n.StartsWith("Socket_Boss_", StringComparison.Ordinal)
                    || n.StartsWith("Socket_Checkpoint_", StringComparison.Ordinal)
                    || n.StartsWith("Socket_PuzzlePillar_", StringComparison.Ordinal)
                    || n.StartsWith("Socket_CrystalPedestal", StringComparison.Ordinal)
                    || n.StartsWith("Socket_CrystalBridge", StringComparison.Ordinal)
                    || n.StartsWith("Trigger_ToCenarioC", StringComparison.Ordinal);

                AddUniqueSocketXZ(isCombatOrCheckpoint ? ctx.CombatAndCheckpointSockets : ctx.OtherSockets, xz);
            }
        }

        private static bool IsInsideExcludedOpenArenaCenter(SconcePlacementContext ctx, Vector3 worldPos)
        {
            if (ctx == null) return false;
            if (ctx.GridC != null && KharDunCenarioCGridData.TryWorldToCell(worldPos.x, worldPos.z, out int gx, out int gy))
            {
                // Centro aberto da arena do Besouro de Cristal Alfa (elev=2): grid=(25..34, 31..41)
                if (gx >= 25 && gx <= 34 && gy >= 31 && gy <= 41)
                    return true;
                // Miolo aberto da Cidadela do Boss Colosso Subterrâneo
                if (gx >= 6 && gx <= 16 && gy >= 25 && gy <= 46)
                    return true;
                // Portões de acesso da Cidadela
                if (KharDunCenarioCGridData.IsAnyBossArenaGateTile(gx, gy))
                    return true;
            }
            if (ctx.GridB != null)
            {
                int bx = Mathf.FloorToInt(worldPos.x / KharDunCenarioBGridData.TileSizeMeters);
                int by = (KharDunCenarioBGridData.Height - 1) - Mathf.FloorToInt(worldPos.z / KharDunCenarioBGridData.TileSizeMeters);
                if (bx >= 0 && bx < KharDunCenarioBGridData.Width && by >= 0 && by < KharDunCenarioBGridData.Height)
                {
                    var kind = ctx.GridB.Kinds[bx, by];
                    if (kind == KharDunCenarioBTileKind.TabletPlaza
                        || kind == KharDunCenarioBTileKind.CrystalBridge
                        || kind == KharDunCenarioBTileKind.EntryStairs
                        || kind == KharDunCenarioBTileKind.PortalAlcove)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool IsEnclosureWallCollider(Collider col)
        {
            if (col == null) return false;
            string n = col.gameObject.name;
            if (n.StartsWith("CavernWallChunkCol_", StringComparison.Ordinal)
                || n.StartsWith("ObsidianCliffCol_", StringComparison.Ordinal))
                return true;
            Transform p = col.transform.parent;
            while (p != null)
            {
                if (string.Equals(p.name, "Enclosure_PhysicalColliders", StringComparison.Ordinal))
                    return true;
                p = p.parent;
            }
            return false;
        }

        private static bool HasPhysicsPropAndWallClearance(Transform vfxSelfRoot, Vector3 worldCand, float worldFloorY)
        {
            int mask = CharacterCollisionSweep.ObstacleLayerMask;
            Vector3 boxCenter = new Vector3(worldCand.x, worldFloorY + 1.35f, worldCand.z);
            Vector3 boxHalf = new Vector3(SconceSolidPropClearanceMeters + 0.05f, 0.90f, SconceSolidPropClearanceMeters + 0.05f);
            int hits = Physics.OverlapBoxNonAlloc(boxCenter, boxHalf, s_sconceOverlapBuf, Quaternion.identity, mask, QueryTriggerInteraction.Ignore);
            bool hasNearbyEnclosureWall = false;

            for (int i = 0; i < hits; i++)
            {
                Collider col = s_sconceOverlapBuf[i];
                if (col == null || !col.enabled || col.isTrigger) continue;
                if (vfxSelfRoot != null && col.transform.IsChildOf(vfxSelfRoot)) continue;
                if (SolidWorldPropColliders.IsWalkableGroundCollider(col)) continue;
                if (col.gameObject.name.IndexOf("WalkableBridgeDeck", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (col.bounds.max.y <= worldFloorY + 0.50f) continue;

                if (IsEnclosureWallCollider(col))
                {
                    hasNearbyEnclosureWall = true;
                    continue;
                }

                if (col is MeshCollider mc && !mc.convex)
                {
                    Vector3 rayOrigin = new Vector3(worldCand.x, worldFloorY + 0.95f, worldCand.z);
                    if (col.bounds.Contains(rayOrigin))
                    {
                        float probeSpan = 0.45f;
                        if (col.Raycast(new Ray(rayOrigin, Vector3.down), out _, 1.5f)
                            && col.Raycast(new Ray(rayOrigin + Vector3.up * probeSpan, Vector3.down), out _, 1.5f))
                            return false;
                    }
                    for (int a = 0; a < 12; a++)
                    {
                        float rad = a * (Mathf.PI * 2f / 12f);
                        Vector3 dir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
                        if (col.Raycast(new Ray(rayOrigin, dir), out _, SconceSolidPropClearanceMeters))
                            return false;
                    }
                }
                else
                {
                    float py = Mathf.Clamp(worldFloorY + 1.0f, col.bounds.min.y, col.bounds.max.y);
                    Vector3 cp = col.ClosestPoint(new Vector3(worldCand.x, py, worldCand.z));
                    float dXZ = Vector2.Distance(new Vector2(worldCand.x, worldCand.z), new Vector2(cp.x, cp.z));
                    if (dXZ < SconceSolidPropClearanceMeters)
                        return false;
                }
            }

            if (hasNearbyEnclosureWall)
            {
                Vector3 capBot = new Vector3(worldCand.x, worldFloorY + 0.95f, worldCand.z);
                Vector3 capTop = new Vector3(worldCand.x, worldFloorY + 1.65f, worldCand.z);
                int wallHits = Physics.OverlapCapsuleNonAlloc(
                    capBot, capTop, SconceEnclosureWallClearanceMeters, s_sconceOverlapBuf, mask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < wallHits; i++)
                {
                    Collider col = s_sconceOverlapBuf[i];
                    if (col == null || !col.enabled || col.isTrigger) continue;
                    if (IsEnclosureWallCollider(col))
                        return false;
                }
            }

            return true;
        }

        private static bool IsCandidateSafeForSconce(
            SconcePlacementContext ctx,
            Transform vfxSelfRoot,
            Transform sconceRoot,
            Vector3 candLocal,
            Vector3 poolCenterLocal,
            float minCurrentPoolDist,
            float minOtherPoolDist,
            float minSconceSpacing,
            Func<Vector3, bool> isWalkableGround,
            out float resolvedLocalY)
        {
            resolvedLocalY = candLocal.y;
            Vector3 worldCand = sconceRoot != null ? sconceRoot.TransformPoint(candLocal) : candLocal;

            if (ctx.HasValidBounds)
            {
                if (candLocal.x < ctx.BoundsMin.x + 1.6f || candLocal.x > ctx.BoundsMax.x - 1.6f
                    || candLocal.z < ctx.BoundsMin.z + 1.6f || candLocal.z > ctx.BoundsMax.z - 1.6f)
                    return false;
            }

            if (isWalkableGround != null && !isWalkableGround(candLocal))
                return false;

            if (IsInsideExcludedOpenArenaCenter(ctx, worldCand))
                return false;

            float currentPoolDist = Vector2.Distance(new Vector2(candLocal.x, candLocal.z), new Vector2(poolCenterLocal.x, poolCenterLocal.z));
            if (currentPoolDist < minCurrentPoolDist)
                return false;

            var candXZ = new Vector2(worldCand.x, worldCand.z);
            float otherPoolSq = minOtherPoolDist * minOtherPoolDist;
            for (int i = 0; i < ctx.PoolCentersXZ.Count; i++)
            {
                if ((ctx.PoolCentersXZ[i] - candXZ).sqrMagnitude < otherPoolSq)
                    return false;
            }

            float sconceSpacingSq = minSconceSpacing * minSconceSpacing;
            for (int i = 0; i < ctx.PlacedSconcesXZ.Count; i++)
            {
                if ((ctx.PlacedSconcesXZ[i] - candXZ).sqrMagnitude < sconceSpacingSq)
                    return false;
            }

            float combatSq = SconceCombatSocketClearanceMeters * SconceCombatSocketClearanceMeters;
            for (int i = 0; i < ctx.CombatAndCheckpointSockets.Count; i++)
            {
                if ((ctx.CombatAndCheckpointSockets[i] - candXZ).sqrMagnitude < combatSq)
                    return false;
            }

            float otherSockSq = SconceGameplaySocketClearanceMeters * SconceGameplaySocketClearanceMeters;
            for (int i = 0; i < ctx.OtherSockets.Count; i++)
            {
                if ((ctx.OtherSockets[i] - candXZ).sqrMagnitude < otherSockSq)
                    return false;
            }

            for (int i = 0; i < ctx.CatalogPropObbs.Count; i++)
            {
                var obb = ctx.CatalogPropObbs[i];
                float gap = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                    worldCand.x, worldCand.z, SconceMarginHalfExtentMeters, SconceMarginHalfExtentMeters, 0f,
                    obb.Wx, obb.Wz, obb.HalfX, obb.HalfZ, obb.YawDeg);
                if (gap < SconceSolidPropClearanceMeters)
                    return false;
            }

            float gridFallbackY = candLocal.y;
            if (ctx.GridC != null && KharDunCenarioCGridData.TryWorldToCell(worldCand.x, worldCand.z, out int gx, out int gy))
                gridFallbackY = ctx.GridC.GetWorldYAt(gx, gy);
            else if (ctx.GridB != null)
            {
                int bx = Mathf.Clamp(Mathf.FloorToInt(worldCand.x / KharDunCenarioBGridData.TileSizeMeters), 0, KharDunCenarioBGridData.Width - 1);
                int by = Mathf.Clamp((KharDunCenarioBGridData.Height - 1) - Mathf.FloorToInt(worldCand.z / KharDunCenarioBGridData.TileSizeMeters), 0, KharDunCenarioBGridData.Height - 1);
                gridFallbackY = ctx.GridB.GetWorldYAt(bx, by);
            }

            resolvedLocalY = ProbeWalkableFloorY(sconceRoot, candLocal, gridFallbackY);
            Vector3 worldFloorProbe = sconceRoot != null
                ? sconceRoot.TransformPoint(new Vector3(candLocal.x, resolvedLocalY, candLocal.z))
                : new Vector3(worldCand.x, resolvedLocalY, worldCand.z);

            if (!HasPhysicsPropAndWallClearance(vfxSelfRoot, worldFloorProbe, worldFloorProbe.y))
                return false;

            return true;
        }

        private static float ScoreMarginCornerCandidate(
            SconcePlacementContext ctx,
            Vector3 candLocal,
            Vector3 poolCenterLocal,
            Vector3 rawLocal,
            float step,
            Func<Vector3, bool> isWalkableGround)
        {
            int cardinalWalls = 0;
            int diagWalls = 0;

            if (isWalkableGround != null)
            {
                if (!isWalkableGround(new Vector3(candLocal.x - step, candLocal.y, candLocal.z))) cardinalWalls++;
                if (!isWalkableGround(new Vector3(candLocal.x + step, candLocal.y, candLocal.z))) cardinalWalls++;
                if (!isWalkableGround(new Vector3(candLocal.x, candLocal.y, candLocal.z - step))) cardinalWalls++;
                if (!isWalkableGround(new Vector3(candLocal.x, candLocal.y, candLocal.z + step))) cardinalWalls++;

                if (!isWalkableGround(new Vector3(candLocal.x - step, candLocal.y, candLocal.z - step))) diagWalls++;
                if (!isWalkableGround(new Vector3(candLocal.x + step, candLocal.y, candLocal.z - step))) diagWalls++;
                if (!isWalkableGround(new Vector3(candLocal.x - step, candLocal.y, candLocal.z + step))) diagWalls++;
                if (!isWalkableGround(new Vector3(candLocal.x + step, candLocal.y, candLocal.z + step))) diagWalls++;
            }
            else if (ctx.GridC != null && KharDunCenarioCGridData.TryWorldToCell(candLocal.x, candLocal.z, out int cgx, out int cgy))
            {
                if (!ctx.GridC.InBounds(cgx - 1, cgy) || !ctx.GridC.Walkable[cgx - 1, cgy]) cardinalWalls++;
                if (!ctx.GridC.InBounds(cgx + 1, cgy) || !ctx.GridC.Walkable[cgx + 1, cgy]) cardinalWalls++;
                if (!ctx.GridC.InBounds(cgx, cgy - 1) || !ctx.GridC.Walkable[cgx, cgy - 1]) cardinalWalls++;
                if (!ctx.GridC.InBounds(cgx, cgy + 1) || !ctx.GridC.Walkable[cgx, cgy + 1]) cardinalWalls++;
                if (!ctx.GridC.InBounds(cgx - 1, cgy - 1) || !ctx.GridC.Walkable[cgx - 1, cgy - 1]) diagWalls++;
                if (!ctx.GridC.InBounds(cgx + 1, cgy - 1) || !ctx.GridC.Walkable[cgx + 1, cgy - 1]) diagWalls++;
                if (!ctx.GridC.InBounds(cgx - 1, cgy + 1) || !ctx.GridC.Walkable[cgx - 1, cgy + 1]) diagWalls++;
                if (!ctx.GridC.InBounds(cgx + 1, cgy + 1) || !ctx.GridC.Walkable[cgx + 1, cgy + 1]) diagWalls++;
            }
            else if (ctx.GridB != null)
            {
                int bx = Mathf.FloorToInt(candLocal.x / KharDunCenarioBGridData.TileSizeMeters);
                int by = (KharDunCenarioBGridData.Height - 1) - Mathf.FloorToInt(candLocal.z / KharDunCenarioBGridData.TileSizeMeters);
                if (bx > 0 && by >= 0 && by < KharDunCenarioBGridData.Height && !ctx.GridB.WalkableBase[bx - 1, by]) cardinalWalls++;
                if (bx + 1 < KharDunCenarioBGridData.Width && by >= 0 && by < KharDunCenarioBGridData.Height && !ctx.GridB.WalkableBase[bx + 1, by]) cardinalWalls++;
                if (by > 0 && bx >= 0 && bx < KharDunCenarioBGridData.Width && !ctx.GridB.WalkableBase[bx, by - 1]) cardinalWalls++;
                if (by + 1 < KharDunCenarioBGridData.Height && bx >= 0 && bx < KharDunCenarioBGridData.Width && !ctx.GridB.WalkableBase[bx, by + 1]) cardinalWalls++;
            }

            float dryBonus = 0f;
            if (ctx.GridC != null && KharDunCenarioCGridData.TryWorldToCell(candLocal.x, candLocal.z, out int gx, out int gy))
                dryBonus = ctx.GridC.ElevationSteps[gx, gy] >= 1 ? 5.5f : 0f;

            float poolDist = Vector2.Distance(new Vector2(candLocal.x, candLocal.z), new Vector2(poolCenterLocal.x, poolCenterLocal.z));
            float rawDist = Vector2.Distance(new Vector2(candLocal.x, candLocal.z), new Vector2(rawLocal.x, rawLocal.z));
            float marginBonus = cardinalWalls >= 2 ? 9.5f : (cardinalWalls == 1 ? 8.0f : (diagWalls > 0 ? 4.0f : 0f));

            return poolDist * 0.65f + rawDist * 0.35f - marginBonus - dryBonus;
        }

        private bool TrySnapSconceToSafeMargin(
            SconcePlacementContext ctx,
            Transform sconceRoot,
            Vector3 poolCenterLocal,
            Vector3 preferredOffset,
            float tileSize,
            Func<Vector3, bool> isWalkableGround,
            out Vector3 snappedPos)
        {
            float step = Mathf.Max(0.8f, tileSize);
            Vector3 rawLocal = poolCenterLocal + preferredOffset;
            float primaryPoolMin = ctx.IsCenarioB ? 3.2f : 5.0f;

            for (int pass = 0; pass < 2; pass++)
            {
                int maxRing = pass == 0 ? 10 : 14;
                float minCurrentPool = pass == 0 ? primaryPoolMin : 2.6f;
                float minOtherPool = pass == 0 ? (ctx.IsCenarioB ? 3.0f : 4.0f) : 2.6f;
                float minSconceSpacing = pass == 0 ? SconceInterSpacingMeters : 2.6f;

                bool found = false;
                float bestScore = float.MaxValue;
                Vector3 best = rawLocal;
                var visitedTiles = (ctx.GridC != null || ctx.GridB != null) ? new HashSet<int>() : null;

                void EvaluateCandidate(Vector3 cand)
                {
                    if (visitedTiles != null)
                    {
                        if (ctx.GridC != null && KharDunCenarioCGridData.TryWorldToCell(cand.x, cand.z, out int cgx, out int cgy))
                        {
                            int key = (cgx << 12) | cgy;
                            if (!visitedTiles.Add(key)) return;
                            cand.x = KharDunCenarioCGridData.GridToWorldX(cgx);
                            cand.z = KharDunCenarioCGridData.GridToWorldZ(cgy);
                        }
                        else if (ctx.GridB != null)
                        {
                            int bx = Mathf.FloorToInt(cand.x / KharDunCenarioBGridData.TileSizeMeters);
                            int by = (KharDunCenarioBGridData.Height - 1) - Mathf.FloorToInt(cand.z / KharDunCenarioBGridData.TileSizeMeters);
                            if (bx >= 0 && bx < KharDunCenarioBGridData.Width && by >= 0 && by < KharDunCenarioBGridData.Height)
                            {
                                int key = (bx << 12) | by;
                                if (!visitedTiles.Add(key)) return;
                                cand.x = KharDunCenarioBGridData.GridToWorldX(bx);
                                cand.z = KharDunCenarioBGridData.GridToWorldZ(by);
                            }
                        }
                    }

                    if (!IsCandidateSafeForSconce(
                            ctx, transform, sconceRoot, cand, poolCenterLocal,
                            minCurrentPool, minOtherPool, minSconceSpacing,
                            isWalkableGround, out float resolvedY))
                        return;

                    cand.y = resolvedY;
                    float score = ScoreMarginCornerCandidate(ctx, cand, poolCenterLocal, rawLocal, step, isWalkableGround);
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = cand;
                        found = true;
                    }
                }

                EvaluateCandidate(rawLocal);

                for (int ring = 1; ring <= maxRing; ring++)
                {
                    for (int dx = -ring; dx <= ring; dx++)
                    for (int dz = -ring; dz <= ring; dz++)
                    {
                        if (Mathf.Abs(dx) != ring && Mathf.Abs(dz) != ring) continue;
                        EvaluateCandidate(new Vector3(poolCenterLocal.x + dx * step, poolCenterLocal.y, poolCenterLocal.z + dz * step));
                    }
                }

                if (found)
                {
                    snappedPos = best;
                    return true;
                }
            }

            snappedPos = rawLocal;
            return false;
        }

        private void BuildKharDunCavernAtmosphere(
            bool isCenarioB,
            IReadOnlyList<Vector3> waterPoolCenters,
            Vector3 boundsMin,
            Vector3 boundsMax,
            Func<Vector3, bool> isWalkableGround = null)
        {
            EnsureSharedMaterials();
            bool lowSpec = PerformanceProfile.IsLowSpec;
            int poolCount = waterPoolCenters != null ? waterPoolCenters.Count : 0;

            var raysRoot = CreateChild("Cavern_VolumetricGodRays");
            var mistRoot = CreateChild("Cavern_VolumetricMistBlankets");
            var sconceRoot = CreateChild("Cavern_WarmTorchSconces");
            var fxRoot = CreateChild("Cavern_FirefliesAndSpores");
            var sconceCtx = BuildSconcePlacementContext(transform, isCenarioB, waterPoolCenters, boundsMin, boundsMax);

            // Paletas inspiradas no contraste 3-tons: feixe dourado-esmeralda + névoa verde/violeta + tochas âmbar
            Color emeraldMistCore = new Color(0.18f, 0.86f, 0.54f, 0.42f);
            Color emeraldMistEdge = new Color(0.08f, 0.34f, 0.36f, 0.16f);
            Color violetMistCore = new Color(0.46f, 0.24f, 0.84f, 0.34f);
            Color violetMistEdge = new Color(0.16f, 0.10f, 0.36f, 0.14f);
            Color magmaMistCore = new Color(0.96f, 0.44f, 0.14f, 0.34f);
            Color magmaMistEdge = new Color(0.42f, 0.14f, 0.24f, 0.14f);

            Color rayGreenGold = new Color(0.72f, 1.00f, 0.76f, 1f);
            Color rayWarmGold = new Color(1.00f, 0.94f, 0.70f, 1f);
            Color rayCyanViolet = new Color(0.56f, 0.92f, 1.00f, 1f);
            Color rayMagmaGold = new Color(1.00f, 0.74f, 0.42f, 1f);

            int maxGodRays = lowSpec ? (isCenarioB ? 4 : 8) : (isCenarioB ? 7 : 14);
            int maxSconces = lowSpec ? (isCenarioB ? 4 : 6) : (isCenarioB ? 6 : 10);

            var spawnedRayHits = new List<(Vector3 HitPos, Vector3 DiagOffset, Color Primary, Color Secondary)>(maxGodRays);

            // 1) Feixes diagonais volumétricos + névoa esmeralda + poças de rebote solar sobre as poças d'água
            for (int i = 0; i < poolCount; i++)
            {
                Vector3 pool = waterPoolCenters[i];
                bool isBossWestZone = !isCenarioB && pool.x < boundsMin.x + 56f;
                bool isCrystalMidZone = !isCenarioB && !isBossWestZone && pool.x < boundsMin.x + 145f;

                // Névoa esmeralda (ou brasa na Cidadela Oeste) rasteira abraçando cada poça d'água
                SpawnMistBlanket(
                    mistRoot,
                    $"PoolMist_{i}",
                    pool,
                    radiusX: isCenarioB ? 8.8f : 10.6f,
                    radiusZ: isCenarioB ? 7.6f : 9.2f,
                    coreColor: isBossWestZone ? magmaMistCore : emeraldMistCore,
                    edgeColor: isBossWestZone ? magmaMistEdge : emeraldMistEdge,
                    density: lowSpec ? 0.62f : 0.78f,
                    noiseScale: 2.3f,
                    seed: i * 11.7f + 2.3f,
                    stackedUpperLayer: !lowSpec);

                // Feixe de luz diagonal descendo de fendas do teto direto na poça (sem atravessar paredão sólido próximo)
                if (GodRayShaftCount < maxGodRays && (isCenarioB || i % 2 == 0 || isBossWestZone || i < 4))
                {
                    Color primary = isBossWestZone ? rayMagmaGold : (isCrystalMidZone ? rayCyanViolet : rayGreenGold);
                    Color secondary = isBossWestZone ? new Color(1.0f, 0.88f, 0.62f, 1f) : rayWarmGold;
                    Vector3 diagOffset = new Vector3(-7.5f + (i % 3) * 1.4f, 22.5f, 5.2f + (i % 2) * 1.6f);
                    Vector3 hitLocal = pool + new Vector3(0f, 0.04f, 0f);
                    Vector3 topLocal = ClampGodRayAgainstWalls(raysRoot, hitLocal, pool + diagOffset);
                    Vector3 effectiveOffset = topLocal - hitLocal;

                    SpawnDiagonalGodRay(
                        raysRoot,
                        $"CavernGodRay_{i}",
                        groundHitLocal: hitLocal,
                        topLocal: topLocal,
                        width: isCenarioB ? 5.2f : 6.4f,
                        primaryColor: primary,
                        coreStreakColor: secondary,
                        intensity: isCenarioB ? 0.86f : 0.92f,
                        streakCount: 2.8f + (i % 3) * 0.65f,
                        seed: i * 5.3f + 1.1f,
                        bounceRadius: isCenarioB ? 5.6f : 6.8f,
                        planeCount: lowSpec ? 2 : 3);
                    spawnedRayHits.Add((hitLocal, effectiveOffset, primary, secondary));
                }

                // Braseiro / tocha quente na margem ANDÁVEL externa da poça (fora de arenas/sockets e >=1.8m de props/arcos)
                if (SconceCount < maxSconces && (isCenarioB ? (i < 6) : (i % 2 == 1 || isBossWestZone)))
                {
                    float sideX = (i % 2 == 0) ? -4.8f : 4.8f;
                    float sideZ = (i % 3 == 0) ? 4.2f : -4.0f;
                    if (!TrySnapSconceToSafeMargin(
                            sconceCtx,
                            sconceRoot,
                            pool,
                            new Vector3(sideX, -0.02f, sideZ),
                            1.6f,
                            isWalkableGround,
                            out Vector3 sconcePos))
                    {
                        continue;
                    }
                    Vector3 worldSconce = sconceRoot != null ? sconceRoot.TransformPoint(sconcePos) : sconcePos;
                    sconceCtx.PlacedSconcesXZ.Add(new Vector2(worldSconce.x, worldSconce.z));
                    float poolShift = Vector2.Distance(new Vector2(sconcePos.x, sconcePos.z), new Vector2(pool.x, pool.z));
                    float baseRange = isCenarioB ? 10.5f : 13.5f;
                    float effectiveRange = baseRange + Mathf.Clamp(poolShift - 6.5f, 0f, 5.0f);
                    SpawnTorchSconce(
                        sconceRoot,
                        $"CavernTorchSconce_{SconceCount}",
                        sconcePos,
                        scale: 1.05f,
                        addPointLight: !lowSpec || SconceCount < 4,
                        lightIntensity: isBossWestZone ? 14.5f : (isCenarioB ? 6.5f : 12.5f),
                        lightRange: effectiveRange,
                        useKharDunLightBudget: true,
                        seed: i * 9.1f + 3.4f);
                }
            }

            // 2) Mantos de névoa violeta-índigo mística aterrados no piso andável real (nunca flutuando/enterrados em y=0.50 fixo)
            float spanX = Mathf.Max(20f, boundsMax.x - boundsMin.x);
            float spanZ = Mathf.Max(20f, boundsMax.z - boundsMin.z);
            int violetClusters = lowSpec ? (isCenarioB ? 3 : 6) : (isCenarioB ? 5 : 10);
            for (int i = 0; i < violetClusters; i++)
            {
                float tx = (i + 0.5f) / violetClusters;
                float tz = (i % 2 == 0) ? 0.24f : 0.76f;
                Vector3 rawPos = new Vector3(
                    Mathf.Lerp(boundsMin.x + 8f, boundsMax.x - 8f, tx),
                    0.45f,
                    Mathf.Lerp(boundsMin.z + 6f, boundsMax.z - 6f, tz));
                Vector3 mistPos = rawPos;
                if (isWalkableGround != null && !TrySnapSconceToWalkableTile(rawPos, Vector3.zero, 2.4f, isWalkableGround, out mistPos))
                    continue;
                mistPos.y = ProbeWalkableFloorY(mistRoot, mistPos, 0.45f) + 0.14f;

                SpawnMistBlanket(
                    mistRoot,
                    $"MysticVioletMist_{i}",
                    mistPos,
                    radiusX: isCenarioB ? 11.5f : 15.0f,
                    radiusZ: isCenarioB ? 9.5f : 12.5f,
                    coreColor: violetMistCore,
                    edgeColor: violetMistEdge,
                    density: 0.58f,
                    noiseScale: 1.85f,
                    seed: 41.2f + i * 7.9f,
                    stackedUpperLayer: false);
            }

            // 3) Campos GPU densos e localizados de poeira dourada / esporos / brasas (sem caixas gigantes ralas de 8.400 m²)
            Vector3 center = (boundsMin + boundsMax) * 0.5f;
            if (isCenarioB)
            {
                SpawnAmbientSporeField(
                    fxRoot, "Cavern_Fireflies_Center",
                    new Vector3(center.x, ProbeWalkableFloorY(fxRoot, center, 0.45f) + 3.2f, center.z),
                    new Vector3(Mathf.Min(spanX, 54f), 5.6f, Mathf.Min(spanZ, 44f)),
                    colorA: new Color(1.00f, 0.86f, 0.42f, 0.85f),
                    colorB: new Color(0.42f, 1.00f, 0.78f, 0.72f),
                    maxParticles: lowSpec ? 34 : 78,
                    rate: lowSpec ? 7f : 15f,
                    sizeRange: new Vector2(0.14f, 0.42f));
            }
            else
            {
                // 3a) Poeira luminosa densa DENTRO de cada cone de godray
                int maxRayDust = lowSpec ? 4 : 8;
                for (int i = 0; i < spawnedRayHits.Count && i < maxRayDust; i++)
                {
                    var ray = spawnedRayHits[i];
                    Vector3 coneCenter = ray.HitPos + ray.DiagOffset * 0.22f + new Vector3(0f, 1.8f, 0f);
                    Color dustA = Color.Lerp(ray.Secondary, new Color(1.00f, 0.90f, 0.52f, 0.90f), 0.5f);
                    Color dustB = Color.Lerp(ray.Primary, Color.white, 0.18f);
                    dustA.a = 0.88f;
                    dustB.a = 0.76f;
                    SpawnAmbientSporeField(
                        fxRoot, $"Cavern_GodRayDust_{i}",
                        coneCenter,
                        new Vector3(5.6f, 8.2f, 5.6f),
                        colorA: dustA,
                        colorB: dustB,
                        maxParticles: lowSpec ? 18 : 34,
                        rate: lowSpec ? 4.5f : 8.5f,
                        sizeRange: new Vector2(0.12f, 0.34f));
                }

                // 3b) Esporos bioluminescentes densos nos bosques de cristais / cogumelos (Salão das Águas, Abismo, Ecos)
                (string id, Vector3 anchor, Color cA, Color cB)[] grovePockets =
                {
                    ("EchoHall", new Vector3(13.6f, 0.45f, 36.0f), new Color(0.46f, 0.96f, 0.84f, 0.86f), new Color(0.68f, 0.60f, 1.00f, 0.78f)),
                    ("WatersCenter", new Vector3(-36.0f, 0.45f, 36.0f), new Color(0.36f, 0.98f, 0.86f, 0.88f), new Color(0.96f, 0.88f, 0.46f, 0.74f)),
                    ("CrystalAbyss", new Vector3(-100.8f, 0.45f, 36.0f), new Color(0.76f, 0.52f, 1.00f, 0.90f), new Color(0.42f, 0.90f, 1.00f, 0.82f)),
                };
                for (int g = 0; g < grovePockets.Length; g++)
                {
                    var pocket = grovePockets[g];
                    if (pocket.anchor.x < boundsMin.x + 4f || pocket.anchor.x > boundsMax.x - 4f
                        || pocket.anchor.z < boundsMin.z + 4f || pocket.anchor.z > boundsMax.z - 4f)
                        continue;
                    float gy = ProbeWalkableFloorY(fxRoot, pocket.anchor, 0.45f);
                    SpawnAmbientSporeField(
                        fxRoot, $"Cavern_CrystalGroveSpores_{pocket.id}",
                        new Vector3(pocket.anchor.x, gy + 2.2f, pocket.anchor.z),
                        new Vector3(11.0f, 3.8f, 11.0f),
                        colorA: pocket.cA,
                        colorB: pocket.cB,
                        maxParticles: lowSpec ? 16 : 30,
                        rate: lowSpec ? 3.5f : 7.0f,
                        sizeRange: new Vector2(0.14f, 0.38f));
                }

                // 3c) Brasas ascendentes densas na Fenda de Magma da Cidadela Final do Boss
                if (boundsMin.x < -140f)
                {
                    Vector3 riftCenter = new Vector3(-184.5f, 2.6f, 24.0f);
                    if (riftCenter.z >= boundsMin.z + 4f && riftCenter.z <= boundsMax.z - 4f)
                    {
                        SpawnAmbientSporeField(
                            fxRoot, "Cavern_BossMagmaRiftEmbers",
                            riftCenter,
                            new Vector3(7.0f, 6.2f, 18.0f),
                            colorA: new Color(1.00f, 0.52f, 0.14f, 0.94f),
                            colorB: new Color(1.00f, 0.86f, 0.34f, 0.82f),
                            maxParticles: lowSpec ? 20 : 42,
                            rate: lowSpec ? 5.5f : 11.0f,
                            sizeRange: new Vector2(0.14f, 0.36f));
                    }
                }

                // Fallback seguro para testes sintéticos sem poças ou âncoras dentro dos bounds
                if (AmbientParticleFieldCount == 0)
                {
                    SpawnAmbientSporeField(
                        fxRoot, "Cavern_AmbientSpores_Fallback",
                        new Vector3(center.x, 3.2f, center.z),
                        new Vector3(Mathf.Min(spanX * 0.4f, 24f), 5.0f, Mathf.Min(spanZ * 0.4f, 24f)),
                        colorA: new Color(1.00f, 0.86f, 0.44f, 0.84f),
                        colorB: new Color(0.42f, 0.98f, 0.80f, 0.74f),
                        maxParticles: lowSpec ? 18 : 34,
                        rate: lowSpec ? 4f : 8f,
                        sizeRange: new Vector2(0.14f, 0.38f));
                }
            }
        }

        // =========================================================================
        // 2. CENÁRIO 1 — KHAR-DÛN SUPERFÍCIE (ENTRADA DA CAVERNA & PENHASCO)
        // =========================================================================
        public static CavernAtmosphereVfxController BuildForKharDunZoneACavernMouth(
            Transform parent,
            Vector3 caveMouthPos,
            Vector3 campPos,
            float caveYawDegrees = 225f)
        {
            if (parent == null) return null;
            var existing = parent.GetComponentInChildren<CavernAtmosphereVfxController>(true);
            if (existing != null) return existing;

            var go = new GameObject("KharDun_ZoneA_AtmosphericGodRaysVFX");
            go.transform.SetParent(parent, false);
            var ctrl = go.AddComponent<CavernAtmosphereVfxController>();
            ctrl.BuildZoneAAtmosphere(caveMouthPos, campPos, caveYawDegrees);
            return ctrl;
        }

        private void BuildZoneAAtmosphere(Vector3 caveMouthPos, Vector3 campPos, float caveYawDegrees)
        {
            EnsureSharedMaterials();
            bool lowSpec = PerformanceProfile.IsLowSpec;
            var raysRoot = CreateChild("ZoneA_VolumetricSunShafts");
            var mistRoot = CreateChild("ZoneA_CanyonMist");
            var sconceRoot = CreateChild("ZoneA_CavernEntranceBraziers");
            var fxRoot = CreateChild("ZoneA_GoldenDustMotes");

            float yawRad = caveYawDegrees * Mathf.Deg2Rad;
            Vector3 outward = new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));
            Vector3 side = new Vector3(Mathf.Cos(yawRad), 0f, -Mathf.Sin(yawRad));

            Vector3 GroundAt(Vector3 p)
            {
                var terr = Terrain.activeTerrain;
                if (terr != null)
                    p.y = terr.SampleHeight(new Vector3(p.x, 0f, p.z)) + terr.transform.position.y;
                return p;
            }

            // 3 feixes de luz dourados que DESCEM DO CÉU, na vertical (sem inclinação), alinhados ao eixo real (225°) da boca da caverna.
            const float SkyBeamHeight = 56f;
            Vector3[] rayHits =
            {
                GroundAt(caveMouthPos + outward * 4.4f) + new Vector3(0f, 0.1f, 0f),
                GroundAt(caveMouthPos + outward * 10.6f + side * 3.0f) + new Vector3(0f, 0.1f, 0f),
                GroundAt(caveMouthPos + outward * 10.6f - side * 3.0f) + new Vector3(0f, 0.1f, 0f),
            };
            for (int i = 0; i < (lowSpec ? 2 : rayHits.Length); i++)
            {
                SpawnDiagonalGodRay(
                    raysRoot,
                    $"ZoneA_CaveSunShaft_{i}",
                    groundHitLocal: rayHits[i],
                    topLocal: rayHits[i] + new Vector3(0f, SkyBeamHeight, 0f),
                    width: 6.2f + i * 0.8f,
                    primaryColor: new Color(1.00f, 0.86f, 0.56f, 1f),
                    coreStreakColor: new Color(1.00f, 0.96f, 0.80f, 1f),
                    intensity: 0.74f,
                    streakCount: 3.1f + i * 0.45f,
                    seed: 14.2f + i * 4.7f,
                    bounceRadius: 6.4f,
                    planeCount: lowSpec ? 2 : 3);
            }

            // Névoa misteriosa esmeralda-ciano saindo da boca da caverna (simétrica no eixo real) + véu quente perto do acampamento
            SpawnMistBlanket(
                mistRoot, "ZoneA_CaveMouthCoolMist",
                GroundAt(caveMouthPos + outward * 5.0f) + new Vector3(0f, 0.15f, 0f),
                radiusX: 11.5f, radiusZ: 11.5f,
                coreColor: new Color(0.24f, 0.78f, 0.72f, 0.34f),
                edgeColor: new Color(0.20f, 0.28f, 0.48f, 0.14f),
                density: 0.65f, noiseScale: 2.1f, seed: 5.5f, stackedUpperLayer: !lowSpec);

            SpawnMistBlanket(
                mistRoot, "ZoneA_CampDesertHaze",
                campPos + new Vector3(1.5f, 0.10f, -1.0f),
                radiusX: 14.0f, radiusZ: 11.5f,
                coreColor: new Color(0.96f, 0.76f, 0.48f, 0.22f),
                edgeColor: new Color(0.72f, 0.48f, 0.34f, 0.08f),
                density: 0.50f, noiseScale: 1.7f, seed: 19.3f, stackedUpperLayer: false);

            // 2 braseiros antigos flanqueando simetricamente o arco da caverna no eixo 225°
            SpawnTorchSconce(sconceRoot, "CaveMouth_Brazier_L", GroundAt(caveMouthPos + outward * 4.6f - side * 3.9f), 1.15f, !lowSpec, 14f, 14f, useKharDunLightBudget: true, seed: 3.1f);
            SpawnTorchSconce(sconceRoot, "CaveMouth_Brazier_R", GroundAt(caveMouthPos + outward * 4.6f + side * 3.9f), 1.15f, !lowSpec, 14f, 14f, useKharDunLightBudget: true, seed: 7.4f);

            // Poeira dourada + partículas cintilantes na entrada da caverna
            SpawnAmbientSporeField(
                fxRoot, "ZoneA_CaveGoldenMotes",
                GroundAt(caveMouthPos + outward * 6.5f) + new Vector3(0f, 3.8f, 0f),
                new Vector3(20f, 6.8f, 20f),
                colorA: new Color(1.00f, 0.88f, 0.52f, 0.82f),
                colorB: new Color(0.45f, 0.96f, 1.00f, 0.72f),
                maxParticles: lowSpec ? 26 : 56,
                rate: lowSpec ? 5f : 11f,
                sizeRange: new Vector2(0.14f, 0.38f));
        }

        // =========================================================================
        // 3. CENÁRIO 2 — VAEL-MORA (GRANDE CAVERNA DA SERPENTE)
        // =========================================================================
        public static CavernAtmosphereVfxController BuildForVaelMoraSerpentCavern(
            Transform cavernRoot,
            Vector3[] poolLocalPositions)
        {
            if (cavernRoot == null) return null;
            var existing = cavernRoot.GetComponentInChildren<CavernAtmosphereVfxController>(true);
            if (existing != null) return existing;

            var go = new GameObject("VaelMora_SerpentCavern_AtmosphereVFX");
            go.transform.SetParent(cavernRoot, false);
            var ctrl = go.AddComponent<CavernAtmosphereVfxController>();
            ctrl.BuildVaelMoraSerpentCavernAtmosphere(poolLocalPositions);
            return ctrl;
        }

        private void BuildVaelMoraSerpentCavernAtmosphere(Vector3[] poolLocalPositions)
        {
            EnsureSharedMaterials();
            bool lowSpec = PerformanceProfile.IsLowSpec;

            var raysRoot = CreateChild("SerpentCavern_VolumetricGodRays");
            var mistRoot = CreateChild("SerpentCavern_VolumetricMist");
            var sconceRoot = CreateChild("SerpentCavern_FireSconces");
            var fxRoot = CreateChild("SerpentCavern_FirefliesAndSpores");

            Color emeraldCore = new Color(0.18f, 0.90f, 0.52f, 0.44f);
            Color emeraldEdge = new Color(0.08f, 0.36f, 0.34f, 0.16f);
            Color violetCore = new Color(0.48f, 0.22f, 0.86f, 0.36f);
            Color violetEdge = new Color(0.16f, 0.10f, 0.38f, 0.14f);

            // 1) Névoa esmeralda volumétrica + feixes diagonais sobre TODAS as 8 poças d'água da caverna
            if (poolLocalPositions != null)
            {
                for (int i = 0; i < poolLocalPositions.Length; i++)
                {
                    Vector3 p = poolLocalPositions[i];
                    SpawnMistBlanket(
                        mistRoot, $"SerpentPoolMist_{i}", p,
                        radiusX: 15.5f, radiusZ: 13.5f,
                        coreColor: emeraldCore, edgeColor: emeraldEdge,
                        density: lowSpec ? 0.65f : 0.82f,
                        noiseScale: 1.9f, seed: 3.7f + i * 8.3f,
                        stackedUpperLayer: !lowSpec);

                    if (!lowSpec || i % 2 == 0)
                    {
                        Vector3 top = p + new Vector3(-16f + (i % 3) * 3f, 52f, 12f);
                        SpawnDiagonalGodRay(
                            raysRoot, $"SerpentPoolGodRay_{i}",
                            groundHitLocal: p + new Vector3(0f, 0.05f, 0f),
                            topLocal: top,
                            width: 11.5f + (i % 2) * 2.5f,
                            primaryColor: new Color(0.70f, 1.00f, 0.74f, 1f),
                            coreStreakColor: new Color(1.00f, 0.95f, 0.72f, 1f),
                            intensity: 0.82f,
                            streakCount: 3.0f + (i % 3) * 0.55f,
                            seed: 2.1f + i * 6.4f,
                            bounceRadius: 11.0f,
                            planeCount: lowSpec ? 2 : 3);
                    }
                }
            }

            // 2) 4 feixes monumentais diagonais descendo da Claraboia diretamente sobre a Nave Central e o Trono da Serpente
            var heroShafts = new (Vector3 hit, Vector3 top, float width, Color primary)[]
            {
                (new Vector3(  0f, 0.2f, -44f), new Vector3(-18f, 74f, -28f), 15.0f, new Color(0.84f, 1.00f, 0.78f, 1f)),
                (new Vector3(  4f, 0.2f,  -8f), new Vector3(-16f, 82f,  10f), 17.5f, new Color(0.76f, 1.00f, 0.82f, 1f)),
                (new Vector3( -2f, 0.5f,  36f), new Vector3(-18f, 102f, 22f), 22.0f, new Color(0.95f, 0.98f, 0.78f, 1f)),
                (new Vector3(-48f, 0.2f,  16f), new Vector3(-30f, 48f,  26f), 12.5f, new Color(0.54f, 0.96f, 0.88f, 1f)),
            };
            for (int i = 0; i < heroShafts.Length; i++)
            {
                var hs = heroShafts[i];
                SpawnDiagonalGodRay(
                    raysRoot, $"SerpentHeroGodRay_{i}",
                    groundHitLocal: hs.hit, topLocal: hs.top, width: hs.width,
                    primaryColor: hs.primary,
                    coreStreakColor: new Color(1.00f, 0.96f, 0.80f, 1f),
                    intensity: 0.92f, streakCount: 3.6f, seed: 31.4f + i * 5.2f,
                    bounceRadius: hs.width * 0.75f, planeCount: lowSpec ? 2 : 3);
            }

            // 3) Mantos de névoa violeta-índigo mística junto aos contrafortes rochosos (contraste roxo × esmeralda!)
            Vector3[] violetSpots =
            {
                new Vector3(-46f, 0.55f, -52f), new Vector3( 46f, 0.55f, -48f),
                new Vector3(-48f, 0.55f,  -4f), new Vector3( 48f, 0.55f,   2f),
                new Vector3(-44f, 0.55f,  52f), new Vector3( 44f, 0.55f,  56f),
            };
            for (int i = 0; i < (lowSpec ? 4 : violetSpots.Length); i++)
            {
                SpawnMistBlanket(
                    mistRoot, $"SerpentVioletCliffMist_{i}", violetSpots[i],
                    radiusX: 19.0f, radiusZ: 17.5f,
                    coreColor: violetCore, edgeColor: violetEdge,
                    density: 0.62f, noiseScale: 1.55f, seed: 67.1f + i * 9.3f,
                    stackedUpperLayer: false);
            }

            // 4) 12 Braseiros / Tochas quentes laranja-douradas flanqueando portais, pilares da nave e altar
            Vector3[] sconceSpots =
            {
                new Vector3(-13.5f, 0f, -72f), new Vector3( 13.5f, 0f, -72f), // Portal Sul
                new Vector3(-20.0f, 0f, -44f), new Vector3( 20.0f, 0f, -44f), // Nave Sul
                new Vector3(-22.0f, 0f, -14f), new Vector3( 22.0f, 0f, -14f), // Nave Central
                new Vector3(-52.0f, 0f,   5f), new Vector3(-52.0f, 0f,  26f), // Boca do Túnel Oeste
                new Vector3(-22.0f, 0f,  18f), new Vector3( 22.0f, 0f,  18f), // Degraus do Altar
                new Vector3(-26.0f, 0f,  48f), new Vector3( 26.0f, 0f,  48f), // Trono da Serpente
            };
            for (int i = 0; i < sconceSpots.Length; i++)
            {
                // Mantém no máximo 8 PointLights ativos (espalhados 30–40 m entre si) — zero excesso de luzes por objeto no URP!
                bool hasLight = !lowSpec ? (i % 3 != 2 || i < 4) : (i % 3 == 0);
                SpawnTorchSconce(
                    sconceRoot, $"SerpentCavern_Torch_{i}", sconceSpots[i],
                    scale: 1.45f, addPointLight: hasLight,
                    lightIntensity: 18.0f, lightRange: 26.0f,
                    useKharDunLightBudget: false, seed: 12.5f + i * 4.3f);
            }

            // 5) Vaga-lumes dourados & esporos esmeralda-violeta flutuando em toda a Grande Caverna
            SpawnAmbientSporeField(
                fxRoot, "SerpentCavern_Fireflies_SouthNave",
                new Vector3(0f, 7.5f, -38f), new Vector3(92f, 14f, 74f),
                colorA: new Color(1.00f, 0.86f, 0.40f, 0.88f),
                colorB: new Color(0.36f, 1.00f, 0.68f, 0.76f),
                maxParticles: lowSpec ? 42 : 95, rate: lowSpec ? 8f : 18f,
                sizeRange: new Vector2(0.22f, 0.62f));

            SpawnAmbientSporeField(
                fxRoot, "SerpentCavern_Spores_AltarAndThrone",
                new Vector3(0f, 10.5f, 30f), new Vector3(96f, 18f, 84f),
                colorA: new Color(1.00f, 0.90f, 0.52f, 0.86f),
                colorB: new Color(0.68f, 0.46f, 1.00f, 0.74f),
                maxParticles: lowSpec ? 42 : 95, rate: lowSpec ? 8f : 18f,
                sizeRange: new Vector2(0.26f, 0.72f));
        }

        // =========================================================================
        // 4. CENÁRIO 2 — VAEL-MORA SUPERFÍCIE (NÉVOA DE MARGEM & VAGA-LUMES)
        // =========================================================================
        public static CavernAtmosphereVfxController BuildForVaelMoraSurface(
            Transform parent,
            IReadOnlyList<Vector3> acidBankPoints,
            Vector3 giantTreeCenter,
            Vector3 forestCenter)
        {
            if (parent == null) return null;
            var existing = parent.GetComponentInChildren<CavernAtmosphereVfxController>(true);
            if (existing != null) return existing;

            var go = new GameObject("VaelMora_Surface_MistAndFirefliesVFX");
            go.transform.SetParent(parent, false);
            var ctrl = go.AddComponent<CavernAtmosphereVfxController>();
            ctrl.BuildVaelMoraSurfaceAtmosphere(acidBankPoints, giantTreeCenter, forestCenter);
            return ctrl;
        }

        private void BuildVaelMoraSurfaceAtmosphere(
            IReadOnlyList<Vector3> acidBankPoints,
            Vector3 giantTreeCenter,
            Vector3 forestCenter)
        {
            EnsureSharedMaterials();
            bool lowSpec = PerformanceProfile.IsLowSpec;
            var mistRoot = CreateChild("VaelMora_SurfaceMistBlankets");
            var fxRoot = CreateChild("VaelMora_SurfaceFireflies");

            Color riverMistCore = new Color(0.24f, 0.92f, 0.58f, 0.32f);
            Color riverMistEdge = new Color(0.14f, 0.48f, 0.40f, 0.12f);

            // Mantos suaves de névoa esmeralda ao longo das margens do Rio Ácido (amostrado com espaçamento amplo)
            int bankTarget = lowSpec ? 8 : 16;
            if (acidBankPoints != null && acidBankPoints.Count > 0)
            {
                int stride = Mathf.Max(1, acidBankPoints.Count / bankTarget);
                int spawned = 0;
                for (int i = 0; i < acidBankPoints.Count && spawned < bankTarget; i += stride)
                {
                    Vector3 b = acidBankPoints[i];
                    SpawnMistBlanket(
                        mistRoot, $"AcidRiverMist_{spawned}",
                        b + new Vector3(0f, 0.25f, 0f),
                        radiusX: 16.5f, radiusZ: 14.5f,
                        coreColor: riverMistCore, edgeColor: riverMistEdge,
                        density: 0.54f, noiseScale: 1.65f, seed: 11.2f + spawned * 7.1f,
                        stackedUpperLayer: false);
                    spawned++;
                }
            }

            // Véu etéreo esmeralda-dourado na Clareira da Árvore Ancestral
            SpawnMistBlanket(
                mistRoot, "GiantTree_ClearingMist",
                giantTreeCenter + new Vector3(0f, 0.35f, 0f),
                radiusX: 28.0f, radiusZ: 28.0f,
                coreColor: new Color(0.42f, 0.96f, 0.68f, 0.26f),
                edgeColor: new Color(0.84f, 0.92f, 0.58f, 0.10f),
                density: 0.48f, noiseScale: 1.4f, seed: 91.5f, stackedUpperLayer: !lowSpec);

            // Vaga-lumes dourados & pólen esmeralda no Bosque de Vidro e na Clareira da Árvore
            SpawnAmbientSporeField(
                fxRoot, "VaelMora_ForestFireflies",
                forestCenter + new Vector3(0f, 4.5f, 0f), new Vector3(76f, 9f, 76f),
                colorA: new Color(1.00f, 0.92f, 0.46f, 0.85f),
                colorB: new Color(0.46f, 1.00f, 0.72f, 0.75f),
                maxParticles: lowSpec ? 32 : 76, rate: lowSpec ? 6f : 14f,
                sizeRange: new Vector2(0.18f, 0.48f));

            SpawnAmbientSporeField(
                fxRoot, "VaelMora_ClearingFireflies",
                giantTreeCenter + new Vector3(0f, 5.5f, 0f), new Vector3(64f, 11f, 64f),
                colorA: new Color(1.00f, 0.90f, 0.54f, 0.88f),
                colorB: new Color(0.55f, 1.00f, 0.86f, 0.74f),
                maxParticles: lowSpec ? 32 : 76, rate: lowSpec ? 6f : 14f,
                sizeRange: new Vector2(0.20f, 0.55f));
        }

        // =========================================================================
        // 5. CENÁRIO 2 — VAEL-MORA ABISMO SUBMERSO (LABIRINTO 2.5D & GLOB)
        // =========================================================================
        public static CavernAtmosphereVfxController BuildForVaelMoraAbyss(
            Transform abyssRoot,
            float labWidth,
            float labHeight)
        {
            if (abyssRoot == null) return null;
            var existing = abyssRoot.GetComponentInChildren<CavernAtmosphereVfxController>(true);
            if (existing != null) return existing;

            var go = new GameObject("VaelMora_Abyss_AtmosphereVFX");
            go.transform.SetParent(abyssRoot, false);
            var ctrl = go.AddComponent<CavernAtmosphereVfxController>();
            ctrl.BuildVaelMoraAbyssAtmosphere(labWidth, labHeight);
            return ctrl;
        }

        private void BuildVaelMoraAbyssAtmosphere(float labWidth, float labHeight)
        {
            EnsureSharedMaterials();
            bool lowSpec = PerformanceProfile.IsLowSpec;
            var raysRoot = CreateChild("Abyss_UnderwaterGodRays");
            var mistRoot = CreateChild("Abyss_BioluminescentMist");
            var fxRoot = CreateChild("Abyss_BioluminescentSpores");

            float w = Mathf.Max(40f, labWidth);
            float h = Mathf.Max(24f, labHeight);
            int rayCount = lowSpec ? 4 : 7;

            // Feixes diagonais subaquáticos ciano-esmeralda rasgando a profundidade do labirinto (plano XY, z = +3.5 atrás do herói)
            for (int i = 0; i < rayCount; i++)
            {
                float x = Mathf.Lerp(w * 0.08f, w * 1.18f, (i + 0.5f) / rayCount);
                float yBot = -h * (0.68f + (i % 2) * 0.20f);
                float yTop = 6.0f;
                SpawnDiagonalGodRay(
                    raysRoot, $"Abyss_WaterShaft_{i}",
                    groundHitLocal: new Vector3(x, yBot, 3.8f),
                    topLocal: new Vector3(x - 10.5f, yTop, 5.2f),
                    width: 8.5f + (i % 3) * 2.2f,
                    primaryColor: new Color(0.18f, 0.96f, 0.82f, 1f),
                    coreStreakColor: new Color(0.76f, 1.00f, 0.94f, 1f),
                    intensity: 0.68f,
                    streakCount: 3.4f,
                    seed: 22.1f + i * 5.7f,
                    bounceRadius: 0f,
                    planeCount: 2);
            }

            // Mantos verticais de névoa abissal bioluminescente (esmeralda + violeta profundo) no plano de fundo (+Z)
            int mistCount = lowSpec ? 4 : 8;
            for (int i = 0; i < mistCount; i++)
            {
                float x = Mathf.Lerp(w * 0.06f, w * 1.15f, (i + 0.5f) / mistCount);
                float y = -h * (0.28f + (i % 3) * 0.24f);
                bool violet = (i % 3 == 2);
                SpawnVerticalMistVeil(
                    mistRoot, $"Abyss_MistVeil_{i}",
                    new Vector3(x, y, 5.6f + (i % 2) * 2.4f),
                    width: 24f, height: 16f,
                    coreColor: violet ? new Color(0.40f, 0.20f, 0.80f, 0.30f) : new Color(0.10f, 0.78f, 0.64f, 0.32f),
                    edgeColor: violet ? new Color(0.10f, 0.08f, 0.28f, 0.12f) : new Color(0.04f, 0.26f, 0.28f, 0.12f),
                    density: 0.64f, seed: 51.3f + i * 6.8f);
            }

            SpawnAmbientSporeField(
                fxRoot, "Abyss_GlowSpores",
                new Vector3(w * 0.58f, -h * 0.50f, 1.5f),
                new Vector3(w * 1.15f, h * 0.95f, 12f),
                colorA: new Color(0.32f, 1.00f, 0.86f, 0.80f),
                colorB: new Color(0.72f, 0.52f, 1.00f, 0.72f),
                maxParticles: lowSpec ? 38 : 88, rate: lowSpec ? 7f : 16f,
                sizeRange: new Vector2(0.14f, 0.42f));
        }

        // =========================================================================
        // CONSTRUTORES MODULARES DE VFX (GOD RAYS · NÉVOA · TOCHAS · ESPOROS)
        // =========================================================================
        private Transform CreateChild(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.transform;
        }

        private void EnsureSharedMaterials()
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            if (_godRayMat == null)
            {
                Shader sh = Resources.Load<Shader>(GodRayShaderResource)
                            ?? Shader.Find(GodRayShaderName)
                            ?? Shader.Find("Universal Render Pipeline/Unlit")
                            ?? Shader.Find("Sprites/Default");
                _godRayMat = new Material(sh) { name = "Mat_PD_CavernGodRay_Shared", renderQueue = 3025 };
                _godRayMat.enableInstancing = true;
                _ownedMaterials.Add(_godRayMat);
            }

            if (_mistAlphaMat == null)
            {
                Shader sh = Resources.Load<Shader>(MistShaderResource)
                            ?? Shader.Find(MistShaderName)
                            ?? Shader.Find("Universal Render Pipeline/Unlit")
                            ?? Shader.Find("Sprites/Default");
                _mistAlphaMat = new Material(sh) { name = "Mat_PD_CavernMistAlpha_Shared", renderQueue = 3015 };
                if (_mistAlphaMat.HasProperty("_SrcBlend")) _mistAlphaMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (_mistAlphaMat.HasProperty("_DstBlend")) _mistAlphaMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                _mistAlphaMat.enableInstancing = true;
                _ownedMaterials.Add(_mistAlphaMat);
            }

            if (_glowAddMat == null)
            {
                Shader sh = Resources.Load<Shader>(MistShaderResource)
                            ?? Shader.Find(MistShaderName)
                            ?? Shader.Find("Universal Render Pipeline/Unlit")
                            ?? Shader.Find("Sprites/Default");
                _glowAddMat = new Material(sh) { name = "Mat_PD_CavernFloorGlowAdd_Shared", renderQueue = 3018 };
                if (_glowAddMat.HasProperty("_SrcBlend")) _glowAddMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (_glowAddMat.HasProperty("_DstBlend")) _glowAddMat.SetFloat("_DstBlend", (float)BlendMode.One);
                if (_glowAddMat.HasProperty("_RadialPower")) _glowAddMat.SetFloat("_RadialPower", 2.4f);
                if (_glowAddMat.HasProperty("_WarpStrength")) _glowAddMat.SetFloat("_WarpStrength", 0.14f);
                _glowAddMat.enableInstancing = true;
                _ownedMaterials.Add(_glowAddMat);
            }

            if (_sconceIronMat == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                _sconceIronMat = new Material(lit) { name = "Mat_PD_CavernSconceIron" };
                if (_sconceIronMat.HasProperty("_BaseColor")) _sconceIronMat.SetColor("_BaseColor", new Color(0.18f, 0.14f, 0.24f, 1f));
                if (_sconceIronMat.HasProperty("_Color")) _sconceIronMat.SetColor("_Color", new Color(0.18f, 0.14f, 0.24f, 1f));
                if (_sconceIronMat.HasProperty("_Metallic")) _sconceIronMat.SetFloat("_Metallic", 0.65f);
                if (_sconceIronMat.HasProperty("_Smoothness")) _sconceIronMat.SetFloat("_Smoothness", 0.42f);
                _ownedMaterials.Add(_sconceIronMat);
            }

            if (_sconceFlameMat == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                _sconceFlameMat = new Material(lit) { name = "Mat_PD_CavernSconceFlameHDR" };
                if (_sconceFlameMat.HasProperty("_BaseColor")) _sconceFlameMat.SetColor("_BaseColor", new Color(1.00f, 0.72f, 0.24f, 1f));
                if (_sconceFlameMat.HasProperty("_Color")) _sconceFlameMat.SetColor("_Color", new Color(1.00f, 0.72f, 0.24f, 1f));
                if (_sconceFlameMat.HasProperty("_EmissionColor"))
                {
                    _sconceFlameMat.EnableKeyword("_EMISSION");
                    _sconceFlameMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    _sconceFlameMat.SetColor("_EmissionColor", new Color(3.4f, 1.55f, 0.34f, 1f));
                }
                _ownedMaterials.Add(_sconceFlameMat);
            }

            if (_particleGlowMat == null)
            {
                var templateMat = Resources.Load<Material>("VFX/SkillVfxAdditive");
                Shader psh = (templateMat != null && templateMat.shader != null && templateMat.shader.isSupported)
                             ? templateMat.shader
                             : (Shader.Find("Universal Render Pipeline/Particles/Unlit")
                                ?? Shader.Find("Particles/Standard Unlit")
                                ?? Shader.Find("Sprites/Default"));
                _particleGlowMat = new Material(psh) { name = "Mat_PD_CavernSporeGlow" };
                var tex = GetSoftGlowParticleTexture();
                if (_particleGlowMat.HasProperty("_BaseMap")) _particleGlowMat.SetTexture("_BaseMap", tex);
                if (_particleGlowMat.HasProperty("_MainTex")) _particleGlowMat.SetTexture("_MainTex", tex);
                if (_particleGlowMat.HasProperty("_BaseColor")) _particleGlowMat.SetColor("_BaseColor", Color.white);
                if (_particleGlowMat.HasProperty("_Color")) _particleGlowMat.SetColor("_Color", Color.white);
                if (_particleGlowMat.HasProperty("_Surface")) _particleGlowMat.SetFloat("_Surface", 1f);
                if (_particleGlowMat.HasProperty("_Blend")) _particleGlowMat.SetFloat("_Blend", 2f); // Additive
                if (_particleGlowMat.HasProperty("_BlendOp")) _particleGlowMat.SetFloat("_BlendOp", (float)BlendOp.Add);
                if (_particleGlowMat.HasProperty("_AlphaClip")) _particleGlowMat.SetFloat("_AlphaClip", 0f);
                if (_particleGlowMat.HasProperty("_SrcBlend")) _particleGlowMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (_particleGlowMat.HasProperty("_DstBlend")) _particleGlowMat.SetFloat("_DstBlend", (float)BlendMode.One);
                if (_particleGlowMat.HasProperty("_ZWrite")) _particleGlowMat.SetFloat("_ZWrite", 0f);
                _particleGlowMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _particleGlowMat.DisableKeyword("_ALPHATEST_ON");
                _particleGlowMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                _particleGlowMat.SetOverrideTag("RenderType", "Transparent");
                _particleGlowMat.renderQueue = (int)RenderQueue.Transparent + 60;
                _ownedMaterials.Add(_particleGlowMat);
            }
        }

        private void SpawnDiagonalGodRay(
            Transform parent,
            string name,
            Vector3 groundHitLocal,
            Vector3 topLocal,
            float width,
            Color primaryColor,
            Color coreStreakColor,
            float intensity,
            float streakCount,
            float seed,
            float bounceRadius,
            int planeCount)
        {
            Vector3 span = topLocal - groundHitLocal;
            float len = span.magnitude;
            if (len < 1f) return;

            var shaftRoot = new GameObject(name).transform;
            shaftRoot.SetParent(parent, false);
            shaftRoot.localPosition = (topLocal + groundHitLocal) * 0.5f;

            Vector3 upDir = span / len;
            Vector3 orthoA = Vector3.Cross(upDir, Vector3.right);
            if (orthoA.sqrMagnitude < 1e-4f) orthoA = Vector3.Cross(upDir, Vector3.forward);
            orthoA.Normalize();

            var quad = GetUnitQuadMesh();
            int planes = Mathf.Clamp(planeCount, 1, 3);
            for (int p = 0; p < planes; p++)
            {
                float angleDeg = planes == 1 ? 0f : (p * (180f / planes));
                Vector3 fwd = Quaternion.AngleAxis(angleDeg, upDir) * orthoA;

                var planeGo = new GameObject($"BeamPlane_{p}");
                planeGo.transform.SetParent(shaftRoot, false);
                planeGo.transform.localPosition = Vector3.zero;
                planeGo.transform.localRotation = Quaternion.LookRotation(fwd, upDir);
                planeGo.transform.localScale = new Vector3(width * (p == 0 ? 1.0f : 0.88f), len, 1f);

                planeGo.AddComponent<MeshFilter>().sharedMesh = quad;
                var mr = planeGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _godRayMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

                _mpb.Clear();
                _mpb.SetColor(PropColor, primaryColor);
                _mpb.SetColor(PropSecondaryColor, coreStreakColor);
                _mpb.SetFloat(PropIntensity, intensity * (p == 0 ? 1.0f : 0.72f));
                _mpb.SetFloat(PropStreakCount, streakCount + p * 0.45f);
                _mpb.SetFloat(PropPhaseOffset, seed + p * 1.9f);
                mr.SetPropertyBlock(_mpb);
            }

            // Poça luminosa suave onde o feixe solar diagonal atinge a água / piso da caverna
            if (bounceRadius > 0.5f)
            {
                var bounceGo = new GameObject("SunlitBouncePool");
                bounceGo.transform.SetParent(parent, false);
                bounceGo.transform.localPosition = groundHitLocal + new Vector3(0f, 0.08f, 0f);
                bounceGo.transform.localRotation = Quaternion.Euler(0f, seed * 37f, 0f);
                bounceGo.transform.localScale = new Vector3(bounceRadius * 2.2f, 1f, bounceRadius * 1.75f);
                bounceGo.AddComponent<MeshFilter>().sharedMesh = GetHorizontalQuadMesh();
                var bmr = bounceGo.AddComponent<MeshRenderer>();
                bmr.sharedMaterial = _glowAddMat;
                bmr.shadowCastingMode = ShadowCastingMode.Off;
                bmr.receiveShadows = false;
                bmr.lightProbeUsage = LightProbeUsage.Off;
                bmr.reflectionProbeUsage = ReflectionProbeUsage.Off;

                _mpb.Clear();
                _mpb.SetColor(PropCoreColor, new Color(coreStreakColor.r, coreStreakColor.g, coreStreakColor.b, 0.42f));
                _mpb.SetColor(PropEdgeColor, new Color(primaryColor.r, primaryColor.g, primaryColor.b, 0.16f));
                _mpb.SetFloat(PropDensity, 0.85f);
                _mpb.SetFloat(PropNoiseScale, 2.2f);
                _mpb.SetFloat(PropPhaseOffset, seed);
                bmr.SetPropertyBlock(_mpb);
            }

            GodRayShaftCount++;
        }

        private void SpawnMistBlanket(
            Transform parent,
            string name,
            Vector3 localCenter,
            float radiusX,
            float radiusZ,
            Color coreColor,
            Color edgeColor,
            float density,
            float noiseScale,
            float seed,
            bool stackedUpperLayer)
        {
            CreateMistLayerQuad(
                parent, name + "_Low",
                localCenter + new Vector3(0f, 0.28f, 0f),
                Quaternion.Euler(0f, seed * 23f, 0f),
                new Vector3(radiusX * 2f, 1f, radiusZ * 2f),
                coreColor, edgeColor, density, noiseScale,
                new Vector4(0.045f, 0.024f, -0.030f, 0.038f),
                seed);
            MistBlanketCount++;

            if (stackedUpperLayer)
            {
                Color upperCore = new Color(coreColor.r, coreColor.g, coreColor.b, coreColor.a * 0.62f);
                Color upperEdge = new Color(edgeColor.r, edgeColor.g, edgeColor.b, edgeColor.a * 0.60f);
                CreateMistLayerQuad(
                    parent, name + "_High",
                    localCenter + new Vector3(0f, 1.25f, 0f),
                    Quaternion.Euler(0f, seed * 23f + 42f, 0f),
                    new Vector3(radiusX * 2.35f, 1f, radiusZ * 2.35f),
                    upperCore, upperEdge, density * 0.80f, noiseScale * 0.82f,
                    new Vector4(-0.036f, 0.030f, 0.028f, -0.034f),
                    seed + 13.7f);
                MistBlanketCount++;
            }
        }

        private void SpawnVerticalMistVeil(
            Transform parent,
            string name,
            Vector3 localCenter,
            float width,
            float height,
            Color coreColor,
            Color edgeColor,
            float density,
            float seed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(width, height, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = GetUnitQuadMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _mistAlphaMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            _mpb.Clear();
            _mpb.SetColor(PropCoreColor, coreColor);
            _mpb.SetColor(PropEdgeColor, edgeColor);
            _mpb.SetFloat(PropDensity, density);
            _mpb.SetFloat(PropNoiseScale, 1.45f);
            _mpb.SetVector(PropDriftSpeed, new Vector4(0.030f, 0.018f, -0.022f, 0.026f));
            _mpb.SetFloat(PropPhaseOffset, seed);
            mr.SetPropertyBlock(_mpb);
            MistBlanketCount++;
        }

        private void CreateMistLayerQuad(
            Transform parent,
            string name,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            Color coreColor,
            Color edgeColor,
            float density,
            float noiseScale,
            Vector4 driftSpeed,
            float seed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = GetHorizontalQuadMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _mistAlphaMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            _mpb.Clear();
            _mpb.SetColor(PropCoreColor, coreColor);
            _mpb.SetColor(PropEdgeColor, edgeColor);
            _mpb.SetFloat(PropDensity, density);
            _mpb.SetFloat(PropNoiseScale, noiseScale);
            _mpb.SetVector(PropDriftSpeed, driftSpeed);
            _mpb.SetFloat(PropPhaseOffset, seed);
            mr.SetPropertyBlock(_mpb);
        }

        private static float ProbeWalkableFloorY(Transform spaceRoot, Vector3 localPos, float fallbackLocalY)
        {
            Vector3 worldProbe = spaceRoot != null ? spaceRoot.TransformPoint(localPos) : localPos;
            int mask = Physics.DefaultRaycastLayers & ~(1 << 2) & ~(1 << 4);
            if (Physics.Raycast(
                new Vector3(worldProbe.x, worldProbe.y + 8.0f, worldProbe.z),
                Vector3.down,
                out RaycastHit hit,
                16.0f,
                mask,
                QueryTriggerInteraction.Ignore))
            {
                if (hit.normal.y > 0.65f && hit.point.y >= -1.0f && hit.point.y <= 6.5f)
                {
                    return spaceRoot != null ? spaceRoot.InverseTransformPoint(hit.point).y : hit.point.y;
                }
            }
            return fallbackLocalY;
        }

        private static Vector3 ClampGodRayAgainstWalls(Transform spaceRoot, Vector3 hitLocal, Vector3 topLocal)
        {
            Vector3 worldHit = spaceRoot != null ? spaceRoot.TransformPoint(hitLocal) : hitLocal;
            Vector3 worldTop = spaceRoot != null ? spaceRoot.TransformPoint(topLocal) : topLocal;
            Vector3 start = worldHit + Vector3.up * 0.45f;
            Vector3 delta = worldTop - start;
            float dist = delta.magnitude;
            if (dist < 1.0f) return topLocal;

            // Verifica paredões sólidos (layer 6 WorldObstacle ou layer 2 IgnoreRaycast chunks)
            int wallMask = (1 << 6) | (1 << 2);
            if (Physics.Raycast(start, delta / dist, out RaycastHit hit, dist, wallMask, QueryTriggerInteraction.Ignore)
                && hit.distance > 3.5f)
            {
                Vector3 clampedWorld = hit.point;
                return spaceRoot != null ? spaceRoot.InverseTransformPoint(clampedWorld) : clampedWorld;
            }
            return topLocal;
        }

        private static GameObject LoadStandingBrazierPrefab()
        {
            if (!s_brazierLoadAttempted)
            {
                s_brazierLoadAttempted = true;
                s_brazierPrefab = Resources.Load<GameObject>(StandingBrazierResourcePath);
            }
            return s_brazierPrefab;
        }

        private void SpawnTorchSconce(
            Transform parent,
            string name,
            Vector3 localPos,
            float scale,
            bool addPointLight,
            float lightIntensity,
            float lightRange,
            bool useKharDunLightBudget,
            float seed)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localScale = Vector3.one * scale;

            // Braseiro 3D real int_standing_brazier_fire (zero colisores!), com fallback em primitivas se o FBX faltar.
            float flameY = 1.88f;
            float lightY = 2.35f;
            GameObject brazierPrefab = LoadStandingBrazierPrefab();
            if (brazierPrefab != null)
            {
                var brazier = Instantiate(brazierPrefab, root, false);
                brazier.name = "StandingBrazier_FBX";
                brazier.transform.localPosition = Vector3.zero;
                brazier.transform.localRotation = Quaternion.Euler(0f, seed * 37.3f, 0f);
                brazier.transform.localScale = Vector3.one;

                // Garante 0 colliders dentro do CavernAtmosphereVfxController
                var cols = brazier.GetComponentsInChildren<Collider>(true);
                for (int ci = 0; ci < cols.Length; ci++)
                {
                    if (cols[ci] == null) continue;
                    cols[ci].enabled = false;
                    if (Application.isPlaying) Destroy(cols[ci]);
                    else DestroyImmediate(cols[ci]);
                }

                PlanetaryDriveKitDresserBase.EnsureEnvironmentKitMaterialsHaveTextures(brazier, StandingBrazierResourcePath);

                var rends = brazier.GetComponentsInChildren<Renderer>(true);
                bool hasBounds = false;
                Bounds bb = default;
                for (int ri = 0; ri < rends.Length; ri++)
                {
                    var r = rends[ri];
                    if (r == null) continue;
                    if (r.sharedMaterial == null) r.sharedMaterial = _sconceIronMat;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = true;
                    if (!hasBounds) { bb = r.bounds; hasBounds = true; }
                    else bb.Encapsulate(r.bounds);
                }

                if (hasBounds && bb.size.y > 0.05f)
                {
                    float targetH = 1.85f * Mathf.Max(0.1f, scale);
                    float sf = Mathf.Clamp(targetH / bb.size.y, 0.25f, 3.5f);
                    brazier.transform.localScale *= sf;
                    Physics.SyncTransforms();

                    hasBounds = false;
                    for (int ri = 0; ri < rends.Length; ri++)
                    {
                        if (rends[ri] == null) continue;
                        if (!hasBounds) { bb = rends[ri].bounds; hasBounds = true; }
                        else bb.Encapsulate(rends[ri].bounds);
                    }
                    if (hasBounds)
                    {
                        float rootWorldY = root.position.y;
                        brazier.transform.position += new Vector3(0f, rootWorldY - bb.min.y - 0.03f, 0f);
                    }
                }

                flameY = 1.58f;
                lightY = 2.15f;
            }
            else
            {
                // Fallback seguro caso o recurso não esteja disponível no ambiente de teste
                CreateVisualPrimitive(PrimitiveType.Cylinder, "PedestalBase", root, new Vector3(0f, 0.12f, 0f), new Vector3(0.56f, 0.12f, 0.56f), _sconceIronMat);
                CreateVisualPrimitive(PrimitiveType.Cylinder, "PedestalStem", root, new Vector3(0f, 0.76f, 0f), new Vector3(0.16f, 0.62f, 0.16f), _sconceIronMat);
                CreateVisualPrimitive(PrimitiveType.Cylinder, "BrazierNeck", root, new Vector3(0f, 1.32f, 0f), new Vector3(0.32f, 0.08f, 0.32f), _sconceIronMat);
                CreateVisualPrimitive(PrimitiveType.Cylinder, "BrazierCup", root, new Vector3(0f, 1.46f, 0f), new Vector3(0.62f, 0.11f, 0.62f), _sconceIronMat);
                CreateVisualPrimitive(PrimitiveType.Cylinder, "EmberBed", root, new Vector3(0f, 1.54f, 0f), new Vector3(0.46f, 0.04f, 0.46f), _sconceFlameMat);
            }

            // Chama suave em 2 planos cruzados aditivos com textura radial (sem esfera sólida branca!)
            var flame = new GameObject("FlameCoreHDR");
            flame.transform.SetParent(root, false);
            flame.transform.localPosition = new Vector3(0f, flameY, 0f);
            flame.transform.localScale = new Vector3(0.76f, 0.96f, 0.76f);
            for (int fp = 0; fp < 2; fp++)
            {
                var qgo = new GameObject($"FlameCard_{fp}");
                qgo.transform.SetParent(flame.transform, false);
                qgo.transform.localRotation = Quaternion.Euler(0f, fp * 90f, 0f);
                qgo.AddComponent<MeshFilter>().sharedMesh = GetUnitQuadMesh();
                var fmr = qgo.AddComponent<MeshRenderer>();
                fmr.sharedMaterial = _glowAddMat;
                fmr.shadowCastingMode = ShadowCastingMode.Off;
                fmr.receiveShadows = false;
                fmr.lightProbeUsage = LightProbeUsage.Off;
                fmr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                _mpb.Clear();
                _mpb.SetColor(PropCoreColor, new Color(1.00f, 0.72f, 0.24f, 0.95f));
                _mpb.SetColor(PropEdgeColor, new Color(1.00f, 0.30f, 0.06f, 0.38f));
                _mpb.SetFloat(PropDensity, 1.15f);
                _mpb.SetFloat(PropNoiseScale, 4.2f);
                _mpb.SetFloat(PropPhaseOffset, seed + fp * 2.1f);
                fmr.SetPropertyBlock(_mpb);
            }

            // Halo quente de luz de fogo pintando suavemente o piso/rocha ao redor do braseiro
            var floorHalo = new GameObject("TorchFloorGlowHalo");
            floorHalo.transform.SetParent(root, false);
            floorHalo.transform.localPosition = new Vector3(0f, 0.09f, 0f);
            floorHalo.transform.localScale = new Vector3(7.4f, 1f, 7.4f);
            floorHalo.AddComponent<MeshFilter>().sharedMesh = GetHorizontalQuadMesh();
            var hmr = floorHalo.AddComponent<MeshRenderer>();
            hmr.sharedMaterial = _glowAddMat;
            hmr.shadowCastingMode = ShadowCastingMode.Off;
            hmr.receiveShadows = false;
            hmr.lightProbeUsage = LightProbeUsage.Off;
            hmr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _mpb.Clear();
            _mpb.SetColor(PropCoreColor, new Color(1.00f, 0.56f, 0.16f, 0.52f));
            _mpb.SetColor(PropEdgeColor, new Color(0.86f, 0.26f, 0.08f, 0.16f));
            _mpb.SetFloat(PropDensity, 0.92f);
            _mpb.SetFloat(PropNoiseScale, 3.2f);
            _mpb.SetFloat(PropPhaseOffset, seed);
            hmr.SetPropertyBlock(_mpb);

            Light pt = null;
            if (addPointLight)
            {
                var lgo = new GameObject("SconceFireLight");
                lgo.transform.SetParent(root, false);
                lgo.transform.localPosition = new Vector3(0f, lightY, 0f);
                pt = lgo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(1.00f, 0.58f, 0.20f);
                pt.intensity = lightIntensity;
                pt.range = lightRange;
                pt.shadows = LightShadows.None;

                if (useKharDunLightBudget)
                {
                    var env = lgo.AddComponent<KharDunEnvLight>();
                    env.LightMode = KharDunEnvLight.Mode.Torch;
                    env.BaseIntensity = lightIntensity;
                    env.BaseRange = lightRange;
                    env.Priority = 1.9f;
                    env.AllowShadows = false;
                }
            }

            if (!useKharDunLightBudget || pt == null)
            {
                _animatedSconces.Add(new AnimatedSconce
                {
                    PointLight = useKharDunLightBudget ? null : pt,
                    FlameCore = flame != null ? flame.transform : null,
                    BaseIntensity = lightIntensity,
                    BaseRange = lightRange,
                    BaseFlameScale = flame != null ? flame.transform.localScale : Vector3.one,
                    Seed = seed
                });
            }

            SconceCount++;
        }

        private static GameObject CreateVisualPrimitive(
            PrimitiveType type,
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }
            return go;
        }

        private void SpawnAmbientSporeField(
            Transform parent,
            string name,
            Vector3 localCenter,
            Vector3 boxSize,
            Color colorA,
            Color colorB,
            int maxParticles,
            float rate,
            Vector2 sizeRange)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 10.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.28f);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeRange.x, sizeRange.y);
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
            main.maxParticles = Mathf.Max(8, maxParticles);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.cullingMode = ParticleSystemCullingMode.Automatic;

            var em = ps.emission;
            em.rateOverTime = rate;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = boxSize;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(-0.32f, 0.32f);
            vel.y = new ParticleSystem.MinMaxCurve(0.06f, 0.36f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.32f, 0.32f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.28f;
            noise.frequency = 0.32f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.95f, 0.22f),
                    new GradientAlphaKey(0.85f, 0.72f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = grad;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.sharedMaterial = _particleGlowMat;
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
                pr.lightProbeUsage = LightProbeUsage.Off;
                pr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                pr.maxParticleSize = 0.16f;
            }

            ps.Play();
            AmbientParticleFieldCount++;
        }

        // =========================================================================
        // MALHAS & TEXTURAS PROCEDURAIS COMPARTILHADAS (ZERO ARTEFATO QUADRADO)
        // =========================================================================
        private static Mesh GetUnitQuadMesh()
        {
            if (s_unitQuadMesh != null) return s_unitQuadMesh;
            s_unitQuadMesh = new Mesh { name = "PD_CavernVfx_UnitQuad" };
            s_unitQuadMesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
            };
            s_unitQuadMesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            s_unitQuadMesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            s_unitQuadMesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            s_unitQuadMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            s_unitQuadMesh.RecalculateBounds();
            return s_unitQuadMesh;
        }

        private static Mesh GetHorizontalQuadMesh()
        {
            if (s_horizontalQuadMesh != null) return s_horizontalQuadMesh;
            s_horizontalQuadMesh = new Mesh { name = "PD_CavernVfx_HorizQuad" };
            s_horizontalQuadMesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3(-0.5f, 0f,  0.5f),
            };
            s_horizontalQuadMesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            s_horizontalQuadMesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            s_horizontalQuadMesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            s_horizontalQuadMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            s_horizontalQuadMesh.RecalculateBounds();
            return s_horizontalQuadMesh;
        }

        private static Texture2D GetSoftGlowParticleTexture()
        {
            if (s_softGlowParticleTex != null) return s_softGlowParticleTex;
            const int N = 64;
            s_softGlowParticleTex = new Texture2D(N, N, TextureFormat.RGBA32, false)
            {
                name = "PD_CavernSoftFireflyGlowTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = ((x + 0.5f) / N) * 2f - 1f;
                float dy = ((y + 0.5f) / N) * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float core = Mathf.Exp(-r * r * 9.5f);
                float halo = Mathf.Pow(Mathf.Clamp01(1f - r), 2.4f) * 0.55f;
                float edgeFade = Mathf.Clamp01(1f - Mathf.InverseLerp(0.72f, 0.94f, r));
                float a = Mathf.Clamp01((core + halo) * edgeFade);
                px[y * N + x] = new Color(1f, 1f, 1f, a);
            }
            s_softGlowParticleTex.SetPixels(px);
            s_softGlowParticleTex.Apply(false, true);
            return s_softGlowParticleTex;
        }
    }
}
