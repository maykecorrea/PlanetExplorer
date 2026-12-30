using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Extensao de mundo aberto 2000m x 2000m de Khar-Dun ao redor do Cenario A preservado (0..230m x 0..141m).
    /// Constroi o anel desertico em chunks sem z-fighting sob o nucleo, instancia marcos 3D verificados em disco
    /// (sem MeshCollider pesado) e anexa o <see cref="PlanetaryHabitatRuntimeDirector"/> com os 7 habitats e 6 santuarios.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KharDunOpenFrontierExtension : MonoBehaviour, IKharDunFastTravelSource
    {
        public const string PlanetKey = "planet_khar_dun";
        public const string BaseCraterCheckpointId = "cp_kd_base_crater";
        public const string BaseCraterHabitatId = "khardun_cratera_nave";
        public const string FrontierShaderName = "PlanetDiscover/Environment/OpenWorldFrontierTerrain";
        public const int FrontierChunksPerSide = 10;
        public const int FrontierQuadsPerChunk = 48;
        /// <summary>
        /// Resolucao desktop reservada (parity com os demais mundos 2000m). O shader PD_OpenWorldFrontierTerrain
        /// consome splat RGBA por vertice atualmente, evitando alocacao ociosa de textura GPU.
        /// </summary>
        public const int SplatResolution = 1024;
        private const float MinDesktopFarClipMeters = 6400f;

        public const string FrontierSandAlbedoPath = "Textures/ScenarioPhase1/sand_01_diff_2k";
        public const string FrontierSandNormalPath = "Textures/ScenarioPhase1/sand_01_nor_gl_2k";
        public const string FrontierAlbedoTexturePath = "Textures/ScenarioPhase1/cracked_red_ground_diff_2k";
        public const string FrontierNormalTexturePath = "Textures/ScenarioPhase1/cracked_red_ground_nor_gl_2k";
        public const string FrontierGravelAlbedoPath = "Textures/ScenarioPhase1/gravel_ground_01_diff_2k";
        public const string FrontierGravelNormalPath = "Textures/ScenarioPhase1/gravel_ground_01_nor_gl_2k";
        public const string FrontierRockAlbedoPath = "Textures/ScenarioPhase1/namaqualand_cliff_01_diff_2k";
        public const string FrontierRockNormalPath = "Textures/ScenarioPhase1/namaqualand_cliff_01_nor_gl_2k";

        private GameSession _session;
        private bool _isEnglish;
        private Func<Vector3> _baseCraterPosProvider;
        private Vector3 _baseCraterFallbackPos;
        private bool _hasBaseCraterFallback;
        private Func<string, Vector3, bool> _fastTravelTeleportHandler;

        public OpenWorldTerrainBuildResult TerrainResult { get; private set; }
        public PlanetaryHabitatRuntimeDirector HabitatDirector { get; private set; }
        public Transform LandmarksRoot { get; private set; }
        public Transform ShrinesRoot { get; private set; }
        public int SpawnedLandmarks { get; private set; }
        public int SpawnedLandmarkColliders { get; private set; }

        private const float MaxColliderExtentMeters = 80f;
        private const float MinSolidBoxExtentMeters = 0.30f;
        private const float SolidBoxShrinkXZ = 0.85f;
        private const float OpenArchJambFraction = 0.26f;

        private enum FrontierColliderKind
        {
            None,
            SolidBox,
            TrunkOrPoleCapsule,
            CrystalCapsule,
            OpenArchJambs
        }

        public static KharDunOpenFrontierExtension Attach(
            Transform parent,
            GameSession session,
            Func<Vector3> heroPosProvider,
            Action<string, float> toastCallback = null,
            bool isEnglish = false)
        {
            var host = new GameObject("KharDun_OpenFrontier_2000x2000");
            if (parent != null)
                host.transform.SetParent(parent, false);

            var ext = host.AddComponent<KharDunOpenFrontierExtension>();
            ext.Build(session, heroPosProvider, toastCallback, isEnglish);
            return ext;
        }

        public void BindFastTravel(
            Func<Vector3> baseCraterPosProvider,
            Vector3 fallbackBasePos,
            Func<string, Vector3, bool> teleportHandler = null)
        {
            _baseCraterPosProvider = baseCraterPosProvider;
            _baseCraterFallbackPos = fallbackBasePos;
            _hasBaseCraterFallback = true;
            if (teleportHandler != null)
                _fastTravelTeleportHandler = teleportHandler;
        }

        public void SetFastTravelTeleportHandler(Func<string, Vector3, bool> handler)
        {
            _fastTravelTeleportHandler = handler;
        }

        public void CollectFastTravelPoints(List<FastTravelMapPoint> into)
        {
            if (into == null) return;

            Vector3 basePos = ResolveBaseCraterPosition();
            into.Add(new FastTravelMapPoint
            {
                CheckpointId = BaseCraterCheckpointId,
                Label = _isEnglish ? "Crater Base" : "Base da Cratera",
                WorldX = basePos.x,
                WorldZ = basePos.z,
                Unlocked = true
            });

            var habitats = KharDunOpenFrontierWorldData.GetPlanetaryHabitats();
            if (habitats == null) return;

            for (int i = 0; i < habitats.Count; i++)
            {
                var h = habitats[i];
                if (h == null || string.IsNullOrEmpty(h.Id)) continue;
                if (string.Equals(h.Id, "khardun_cratera_nave", StringComparison.OrdinalIgnoreCase)) continue;

                into.Add(new FastTravelMapPoint
                {
                    CheckpointId = h.Id,
                    Label = h.GetName(_isEnglish),
                    WorldX = h.CenterX,
                    WorldZ = h.CenterZ,
                    Unlocked = IsHabitatUnlocked(h)
                });
            }
        }

        public bool TryFastTravelTo(string checkpointId)
        {
            if (string.IsNullOrEmpty(checkpointId) || _fastTravelTeleportHandler == null)
                return false;

            if (string.Equals(checkpointId, BaseCraterCheckpointId, StringComparison.OrdinalIgnoreCase))
            {
                return _fastTravelTeleportHandler(BaseCraterCheckpointId, ResolveBaseCraterPosition());
            }

            var habitats = KharDunOpenFrontierWorldData.GetPlanetaryHabitats();
            if (habitats == null) return false;

            for (int i = 0; i < habitats.Count; i++)
            {
                var h = habitats[i];
                if (h == null || !string.Equals(h.Id, checkpointId, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!IsHabitatUnlocked(h))
                    return false;
                if (!TryResolveFastTravelTargetPosition(h, out Vector3 targetPos))
                    return false;
                return _fastTravelTeleportHandler(h.Id, targetPos);
            }

            return false;
        }

        private bool IsHabitatUnlocked(PlanetaryHabitatDef habitat)
        {
            if (habitat == null) return false;
            if (habitat.IsSafeSanctuary || string.Equals(habitat.Id, BaseCraterHabitatId, StringComparison.OrdinalIgnoreCase))
                return true;
            return _session?.HabitatDiscovery != null && _session.HabitatDiscovery.HasDiscovered(habitat.Id);
        }

        private Vector3 ResolveBaseCraterPosition()
        {
            if (_baseCraterPosProvider != null)
            {
                Vector3 provided = _baseCraterPosProvider();
                if (IsFiniteVector(provided))
                    return provided;
            }
            if (_hasBaseCraterFallback && IsFiniteVector(_baseCraterFallbackPos))
                return _baseCraterFallbackPos;
            return new Vector3(115f, 1.2f, 70f);
        }

        private bool TryResolveFastTravelTargetPosition(PlanetaryHabitatDef habitat, out Vector3 targetPos)
        {
            targetPos = Vector3.zero;
            if (habitat == null) return false;

            if (habitat.IsSafeSanctuary
                || string.Equals(habitat.Id, BaseCraterHabitatId, StringComparison.OrdinalIgnoreCase))
            {
                targetPos = ResolveBaseCraterPosition();
                return true;
            }

            if (KharDunOpenFrontierWorldData.IsInsideCoreCenarioA(habitat.CenterX, habitat.CenterZ, 0f))
            {
                targetPos = new Vector3(habitat.CenterX, habitat.PrimaryElevationY, habitat.CenterZ);
                return true;
            }

            float[] radii = { 0f, 4f, 8f, 12f, 16f };
            const int angleSteps = 8;
            for (int ri = 0; ri < radii.Length; ri++)
            {
                float r = radii[ri];
                int steps = r <= 0.01f ? 1 : angleSteps;
                for (int ai = 0; ai < steps; ai++)
                {
                    float rad = (ai / (float)steps) * Mathf.PI * 2f;
                    float cx = habitat.CenterX + (r > 0.01f ? Mathf.Cos(rad) * r : 0f);
                    float cz = habitat.CenterZ + (r > 0.01f ? Mathf.Sin(rad) * r : 0f);
                    if (!KharDunOpenFrontierWorldData.IsInsideFrontierBounds(cx, cz)) continue;
                    if (KharDunOpenFrontierWorldData.IsInsideCoreCenarioA(cx, cz, 2f)) continue;

                    float cy = KharDunOpenFrontierWorldData.SampleFrontierTerrainY(cx, cz);
                    Vector3 candidate = new Vector3(cx, cy, cz);
                    if (IsExternalTargetClearOfObstacles(candidate))
                    {
                        targetPos = candidate;
                        return true;
                    }
                }
            }

            if (!KharDunOpenFrontierWorldData.IsInsideFrontierBounds(habitat.CenterX, habitat.CenterZ))
                return false;

            float fallbackY = KharDunOpenFrontierWorldData.SampleFrontierTerrainY(habitat.CenterX, habitat.CenterZ);
            targetPos = new Vector3(habitat.CenterX, fallbackY, habitat.CenterZ);
            return true;
        }

        private static bool IsExternalTargetClearOfObstacles(Vector3 groundPos)
        {
            Vector3 p0 = groundPos + Vector3.up * 0.65f;
            Vector3 p1 = groundPos + Vector3.up * 1.65f;
            var cols = Physics.OverlapCapsule(p0, p1, 0.45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (cols == null || cols.Length == 0)
                return true;

            for (int i = 0; i < cols.Length; i++)
            {
                var c = cols[i];
                if (c == null || c.isTrigger) continue;
                if (SolidWorldPropColliders.IsWalkableGroundCollider(c)) continue;
                return false;
            }
            return true;
        }

        private static bool IsFiniteVector(Vector3 v)
        {
            return !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z)
                && !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);
        }

        private static bool IsFiniteFloat(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private void Build(
            GameSession session,
            Func<Vector3> heroPosProvider,
            Action<string, float> toastCallback,
            bool isEnglish)
        {
            _session = session;
            _isEnglish = isEnglish;

            var cam = Camera.main;
            float requiredFarClip = Mathf.Max(EndlessHorizonVistaRules.MinFarClipMeters, MinDesktopFarClipMeters);
            if (cam != null && cam.farClipPlane < requiredFarClip)
                cam.farClipPlane = requiredFarClip;

            Material frontierMaterial = CreateFrontierTerrainMaterial(out bool usesSplatShader);

            TerrainResult = OpenWorldTerrainMeshBuilder.BuildChunkedTerrain(
                transform,
                "KD_Frontier",
                KharDunOpenFrontierWorldData.SpanMeters,
                KharDunOpenFrontierWorldData.SampleFrontierTerrainY,
                usesSplatShader
                    ? (Func<float, float, Color>)SampleFrontierSplatColor
                    : (x, z) =>
                    {
                        var rgb = KharDunOpenFrontierWorldData.SampleGroundTint(x, z);
                        return new Color(rgb.R, rgb.G, rgb.B, 1f);
                    },
                uvMetersPerTile: 14f,
                albedoTexPath: FrontierSandAlbedoPath,
                normalTexPath: FrontierSandNormalPath,
                metallic: 0.04f,
                smoothness: 0.20f,
                tint: new Color(0.92f, 0.80f, 0.68f, 1f),
                skipChunkPredicate: IsChunkFullyInsideCoreCenarioA,
                chunksPerSide: FrontierChunksPerSide,
                quadsPerChunk: FrontierQuadsPerChunk,
                addMeshColliders: false,
                originOffsetX: KharDunOpenFrontierWorldData.OriginOffsetX,
                originOffsetZ: KharDunOpenFrontierWorldData.OriginOffsetZ,
                customMaterialOverride: frontierMaterial);

            LandmarksRoot = new GameObject("KD_Frontier_Landmarks").transform;
            LandmarksRoot.SetParent(transform, false);
            BuildLandmarks(LandmarksRoot);

            ShrinesRoot = new GameObject("KD_Frontier_LoreShrines").transform;
            ShrinesRoot.SetParent(transform, false);

            HabitatDirector = gameObject.AddComponent<PlanetaryHabitatRuntimeDirector>();
            HabitatDirector.Initialize(
                session,
                PlanetKey,
                KharDunOpenFrontierWorldData.GetPlanetaryHabitats(),
                KharDunOpenFrontierWorldData.GetLoreShrines(),
                heroPosProvider,
                toastCallback,
                isEnglish,
                ShrinesRoot,
                KharDunOpenFrontierWorldData.SampleFrontierTerrainY);

            BuildWestOasisWaterMistAndPalms(transform);
            BuildEastFissuresMagmaPoolAndSteam(transform);
            BuildFrontierHabitatFoliageCarpets(transform);

            var skyline = FindFirstObjectByType<KharDunPhase1Skyline>();
            if (skyline != null) skyline.ApplyFrontierCompatibilityMode();

            var veg = FindFirstObjectByType<KharDunZoneAVegetation>();
            if (veg != null) veg.RefreshForFrontier();
        }

        private const float WestOasisPondCenterX = -210f;
        private const float WestOasisPondCenterZ = 70f;
        private const float WestOasisPondRadiusX = 24f;
        private const float WestOasisPondRadiusZ = 30f;

        private const float EastMagmaPoolCenterX = 496f;
        private const float EastMagmaPoolCenterZ = 76f;
        private const float EastMagmaPoolRadius = 11.5f;

        private readonly List<UnityEngine.Object> _frontierVfxOwned = new List<UnityEngine.Object>(16);

        private void BuildFrontierHabitatFoliageCarpets(Transform parent)
        {
            var habitats = KharDunOpenFrontierWorldData.GetPlanetaryHabitats();
            var shrines = KharDunOpenFrontierWorldData.GetLoreShrines();
            if (habitats == null || habitats.Count == 0) return;

            var carpetsRoot = new GameObject("KD_Frontier_FoliageCarpets").transform;
            carpetsRoot.SetParent(parent, false);

            var shrineKeepOut = new List<Vector2>(shrines != null ? shrines.Count : 0);
            if (shrines != null)
            {
                for (int i = 0; i < shrines.Count; i++)
                {
                    if (shrines[i] != null)
                        shrineKeepOut.Add(new Vector2(shrines[i].PosX, shrines[i].PosZ));
                }
            }

            // 1 ProceduralFoliageCarpetController por habitat externo (6) garante cobertura uniforme
            // nos 6 habitats principais da fronteira 2000x2000 m sem truncar o orcamento no sul antes de chegar ao norte.
            for (int i = 0; i < habitats.Count; i++)
            {
                var hab = habitats[i];
                if (hab == null || hab.IsSafeSanctuary
                    || string.Equals(hab.Id, BaseCraterHabitatId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                bool isOasis = string.Equals(hab.Id, "khardun_oasis_sal", StringComparison.OrdinalIgnoreCase);
                bool isThermal = string.Equals(hab.Id, "khardun_fissuras_geotermicas", StringComparison.OrdinalIgnoreCase);
                var habGo = new GameObject("CarpetHost_" + hab.Id);
                habGo.transform.SetParent(carpetsRoot, false);

                var bounds = new Bounds(
                    new Vector3(hab.CenterX, hab.PrimaryElevationY, hab.CenterZ),
                    new Vector3(hab.RadiusX * 1.65f, 36f, hab.RadiusZ * 1.65f));

                float cx = hab.CenterX;
                float cz = hab.CenterZ;
                float rx = Mathf.Max(40f, hab.RadiusX * 0.92f);
                float rz = Mathf.Max(40f, hab.RadiusZ * 0.92f);

                ProceduralFoliageCarpetController.AttachAndPopulate(
                    habGo.transform,
                    GroundCarpetBiome.KharDunSteppe,
                    bounds,
                    KharDunOpenFrontierWorldData.SampleFrontierTerrainY,
                    isExcluded: (x, z) =>
                    {
                        if (!KharDunOpenFrontierWorldData.IsInsideFrontierBounds(x, z)) return true;
                        if (KharDunOpenFrontierWorldData.IsInsideCoreCenarioA(x, z, 3f)) return true;
                        float dxO = (x - WestOasisPondCenterX) / (WestOasisPondRadiusX * 0.86f);
                        float dzO = (z - WestOasisPondCenterZ) / (WestOasisPondRadiusZ * 0.86f);
                        if (dxO * dxO + dzO * dzO < 1.0f) return true;
                        float dxM = x - EastMagmaPoolCenterX;
                        float dzM = z - EastMagmaPoolCenterZ;
                        if (dxM * dxM + dzM * dzM < (EastMagmaPoolRadius + 2.5f) * (EastMagmaPoolRadius + 2.5f)) return true;
                        for (int s = 0; s < shrineKeepOut.Count; s++)
                        {
                            float sx = x - shrineKeepOut[s].x;
                            float sz = z - shrineKeepOut[s].y;
                            if (sx * sx + sz * sz < 22f) return true;
                        }
                        return false;
                    },
                    localDensityBoost: (x, z) =>
                    {
                        float nx = (x - cx) / rx;
                        float nz = (z - cz) / rz;
                        float d2 = nx * nx + nz * nz;
                        if (d2 > 1.25f) return 0f;
                        KharDunOpenFrontierWorldData.SampleFrontierSplatWeights(
                            x, z, out float wSand, out float wCracked, out float wGravel, out float wBasalt);
                        float falloff = Mathf.Clamp01(1.15f - d2 * 0.65f);
                        float weight = isOasis
                            ? (0.95f + wGravel * 0.45f + wSand * 0.25f)
                            : isThermal
                                ? (0.42f + wBasalt * 0.35f + wCracked * 0.28f)
                                : (0.62f + wGravel * 0.35f + wCracked * 0.28f + wSand * 0.22f);
                        return falloff * weight;
                    },
                    maxTotalInstances: isOasis ? 2800 : (isThermal ? 1800 : 2200));
            }
        }

        private void BuildWestOasisWaterMistAndPalms(Transform parent)
        {
            var root = new GameObject("KD_Frontier_WestOasis_Alive").transform;
            root.SetParent(parent, false);

            float centerY = KharDunOpenFrontierWorldData.SampleFrontierTerrainY(WestOasisPondCenterX, WestOasisPondCenterZ);
            float waterY = Mathf.Max(centerY + 0.36f, -1.68f);
            Vector3 pondCenter = new Vector3(WestOasisPondCenterX, waterY, WestOasisPondCenterZ);

            RealisticWaterSurfaceLibrary.EnsureCameraWaterFeatures(Camera.main);
            Mesh waterMesh = RealisticWaterSurfaceLibrary.CreateSubdividedDiscMesh(
                "Mesh_Frontier_WestOasis_Water", WestOasisPondRadiusX, rings: 12, sectors: 48);
            _frontierVfxOwned.Add(waterMesh);

            Material waterMat = RealisticWaterSurfaceLibrary.CreateWaterMaterial(
                RealisticWaterPreset.OasisTeal, "Mat_Frontier_WestOasis_Water", useUvEdgeFallback: true);
            _frontierVfxOwned.Add(waterMat);

            var waterGo = new GameObject("WestOasis_CrystallineWater");
            waterGo.transform.SetParent(root, false);
            waterGo.transform.position = pondCenter;
            waterGo.transform.localScale = new Vector3(1f, 1f, WestOasisPondRadiusZ / WestOasisPondRadiusX);
            waterGo.AddComponent<MeshFilter>().sharedMesh = waterMesh;
            var wr = waterGo.AddComponent<MeshRenderer>();
            wr.sharedMaterial = waterMat;
            wr.shadowCastingMode = ShadowCastingMode.Off;
            wr.receiveShadows = true;

            // Névoa mineral suave sobre a bacia cristalina do Oásis Oeste
            SpawnAmbientPlumeParticles(
                root,
                "WestOasis_MineralMist",
                pondCenter + new Vector3(0f, 0.45f, 0f),
                new Vector3(WestOasisPondRadiusX * 0.72f, 0.4f, WestOasisPondRadiusZ * 0.72f),
                new Color(0.68f, 0.90f, 0.88f, 0.24f),
                new Color(0.76f, 0.94f, 0.92f, 0.0f),
                startSizeMin: 4.5f, startSizeMax: 9.0f,
                lifeMin: 4.0f, lifeMax: 7.5f,
                speedUp: 0.32f, rate: 4.2f, maxParticles: 36, additive: false);

            // Palmeiras texturizadas na margem para acompanhar a bacia cristalina e a névoa
            (string model, float x, float z, float yaw, float scale)[] palms =
            {
                ("Models/ScenarioPhase1/palm_tamareira_alta_reta", -189f, 76f, 25f, 1.15f),
                ("Models/ScenarioPhase1/palm_tamareira_inclinada", -196f, 95f, 140f, 1.08f),
                ("Models/ScenarioPhase1/palm_coqueiro_alto",       -225f, 92f, 215f, 1.18f),
                ("Models/ScenarioPhase1/palm_tamareira_jovem",     -233f, 64f, 305f, 1.02f),
                ("Models/ScenarioPhase1/palm_touceira",            -220f, 44f, 65f, 0.98f),
                ("Models/ScenarioPhase1/palm_tamareira_inclinada", -196f, 46f, 330f, 1.05f),
            };
            var palmCache = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            var palmMatCache = new Dictionary<string, Material>(StringComparer.Ordinal);
            int obstacleLayer = SolidWorldPropColliders.ObstacleLayerIndex;
            for (int i = 0; i < palms.Length; i++)
            {
                var p = palms[i];
                if (!palmCache.TryGetValue(p.model, out var prefab))
                    palmCache[p.model] = prefab = Resources.Load<GameObject>(p.model);
                if (prefab == null) continue;

                float gy = KharDunOpenFrontierWorldData.SampleFrontierTerrainY(p.x, p.z);
                var go = Instantiate(prefab, root, false);
                go.name = $"WestOasis_Palm_{i + 1:00}";
                StripHeavyColliders(go);
                go.transform.position = new Vector3(p.x, gy - 0.08f, p.z);
                go.transform.localRotation = Quaternion.Euler(0f, p.yaw, 0f) * go.transform.localRotation;
                go.transform.localScale *= p.scale;
                ApplyOasisPalmMaterials(go, p.model, palmMatCache);
                if (obstacleLayer > 0)
                {
                    var colGo = new GameObject($"FrontierCol_{go.name}");
                    colGo.layer = obstacleLayer;
                    colGo.transform.SetParent(go.transform, false);
                    colGo.transform.position = new Vector3(p.x, gy + 1.8f, p.z);
                    colGo.transform.rotation = Quaternion.identity;
                    float invS = 1f / Mathf.Max(0.05f, go.transform.lossyScale.y);
                    colGo.transform.localScale = Vector3.one * invS;
                    var cap = colGo.AddComponent<CapsuleCollider>();
                    cap.direction = 1;
                    cap.radius = 0.34f;
                    cap.height = 3.6f;
                }
            }
        }

        private void ApplyOasisPalmMaterials(GameObject inst, string modelPath, Dictionary<string, Material> cache)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (lit == null || inst == null) return;
            bool isCoco = modelPath.IndexOf("coqueiro", StringComparison.OrdinalIgnoreCase) >= 0;

            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;
                for (int i = 0; i < mats.Length; i++)
                {
                    string mn = mats[i] != null ? (mats[i].name ?? string.Empty).ToLowerInvariant() : string.Empty;
                    bool isRachis = mn.Contains("rachis") || mn.Contains("stalk");
                    bool isFrond = isRachis || mn.Contains("frond") || mn.Contains("leaf") || mn.Contains("folha") || mn.Contains("crown") || mn.Contains("blade");
                    string key = isRachis ? (isCoco ? "coco_rachis" : "date_rachis")
                        : isFrond ? (isCoco ? "coco_frond" : "date_frond")
                        : (isCoco ? "coco_bark" : "date_bark");

                    if (!cache.TryGetValue(key, out var mat))
                    {
                        mat = new Material(lit) { name = "Mat_Frontier_" + key, enableInstancing = true };
                        string diffPath = "Textures/ScenarioPhase1/" + (isFrond
                            ? (isCoco ? "coconut_palm_frond_diff_2k" : "date_palm_frond_diff_2k")
                            : (isCoco ? "palm_tree_bark_diff_2k" : "palm_bark_diff_2k"));
                        var diff = Resources.Load<Texture2D>(diffPath);
                        if (diff != null)
                        {
                            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", diff);
                            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", diff);
                        }
                        if (!isRachis)
                        {
                            string norPath = "Textures/ScenarioPhase1/" + (isFrond
                                ? (isCoco ? "coconut_palm_frond_nor_gl_2k" : "date_palm_frond_nor_gl_2k")
                                : (isCoco ? "palm_tree_bark_nor_gl_2k" : "palm_bark_nor_gl_2k"));
                            var nor = Resources.Load<Texture2D>(norPath);
                            if (nor != null && mat.HasProperty("_BumpMap"))
                            {
                                mat.SetTexture("_BumpMap", nor);
                                mat.EnableKeyword("_NORMALMAP");
                            }
                        }
                        Color c = isFrond ? new Color(0.94f, 1.00f, 0.78f, 1f) : Color.white;
                        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                        if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
                        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", isFrond ? 0.26f : 0.18f);
                        if (isFrond && mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
                        cache[key] = mat;
                        _frontierVfxOwned.Add(mat);
                    }
                    mats[i] = mat;
                }
                r.sharedMaterials = mats;
            }
        }

        private void BuildEastFissuresMagmaPoolAndSteam(Transform parent)
        {
            var root = new GameObject("KD_Frontier_EastFissures_Magma").transform;
            root.SetParent(parent, false);

            float groundY = KharDunOpenFrontierWorldData.SampleFrontierTerrainY(EastMagmaPoolCenterX, EastMagmaPoolCenterZ);
            Vector3 poolPos = new Vector3(EastMagmaPoolCenterX, groundY + 0.18f, EastMagmaPoolCenterZ);

            Mesh poolMesh = RealisticWaterSurfaceLibrary.CreateSubdividedDiscMesh(
                "Mesh_Frontier_EastMagma_Pool", EastMagmaPoolRadius, rings: 8, sectors: 40);
            _frontierVfxOwned.Add(poolMesh);

            Shader magmaShader = Resources.Load<Shader>("Shaders/Environment/PD_KharDunMagma")
                ?? Shader.Find("PlanetDiscover/KharDun/Magma")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");

            var magmaMat = new Material(magmaShader) { name = "Mat_Frontier_EastMagma_Pool", enableInstancing = true };
            var magmaAlb = Resources.Load<Texture2D>("Textures/StrategicMiniBosses/tex_mb_cao_basalto_magma_albedo")
                ?? Resources.Load<Texture2D>("Textures/ScenarioPhase1/namaqualand_cliff_01_diff_2k");
            if (magmaAlb != null)
            {
                if (magmaMat.HasProperty("_BaseMap")) magmaMat.SetTexture("_BaseMap", magmaAlb);
                if (magmaMat.HasProperty("_MainTex")) magmaMat.SetTexture("_MainTex", magmaAlb);
            }
            if (magmaMat.HasProperty("_CrustColor")) magmaMat.SetColor("_CrustColor", new Color(0.09f, 0.06f, 0.055f, 1f));
            if (magmaMat.HasProperty("_HotColor")) magmaMat.SetColor("_HotColor", new Color(3.6f, 1.15f, 0.22f, 1f));
            if (magmaMat.HasProperty("_WarmColor")) magmaMat.SetColor("_WarmColor", new Color(0.95f, 0.22f, 0.04f, 1f));
            if (magmaMat.HasProperty("_MoltenAmount")) magmaMat.SetFloat("_MoltenAmount", 0.62f);
            if (magmaMat.HasProperty("_FlowSpeed")) magmaMat.SetFloat("_FlowSpeed", 0.08f);
            if (magmaMat.HasProperty("_PulseAmp")) magmaMat.SetFloat("_PulseAmp", 0.16f);
            if (magmaMat.HasProperty("_EmissionColor"))
            {
                var magmaEm = Resources.Load<Texture2D>("Textures/StrategicMiniBosses/tex_mb_cao_basalto_magma_emissive");
                if (magmaEm != null && magmaMat.HasProperty("_EmissionMap")) magmaMat.SetTexture("_EmissionMap", magmaEm);
                magmaMat.SetColor("_EmissionColor", new Color(2.8f, 0.85f, 0.18f, 1f));
                magmaMat.EnableKeyword("_EMISSION");
            }
            _frontierVfxOwned.Add(magmaMat);

            var poolGo = new GameObject("EastFissures_MagmaGlowPool");
            poolGo.transform.SetParent(root, false);
            poolGo.transform.position = poolPos;
            poolGo.AddComponent<MeshFilter>().sharedMesh = poolMesh;
            var mr = poolGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = magmaMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // Luz quente local sem sombra para iluminar a base da cascata de magma e colunas de basalto
            if (!PerformanceProfile.IsLowSpec)
            {
                var lightGo = new GameObject("EastFissures_MagmaGlowLight");
                lightGo.transform.SetParent(root, false);
                lightGo.transform.position = poolPos + Vector3.up * 2.4f;
                var l = lightGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1.00f, 0.44f, 0.14f, 1f);
                l.intensity = 6.2f;
                l.range = 26f;
                l.shadows = LightShadows.None;
            }

            // Vapor geotérmico ascendente
            SpawnAmbientPlumeParticles(
                root,
                "EastFissures_GeothermalSteam",
                poolPos + new Vector3(0f, 0.6f, 0f),
                new Vector3(EastMagmaPoolRadius * 0.65f, 0.5f, EastMagmaPoolRadius * 0.65f),
                new Color(0.86f, 0.72f, 0.62f, 0.28f),
                new Color(0.45f, 0.36f, 0.34f, 0.0f),
                startSizeMin: 3.0f, startSizeMax: 6.5f,
                lifeMin: 3.5f, lifeMax: 6.2f,
                speedUp: 1.65f, rate: 5.5f, maxParticles: 40, additive: false);

            // Brasas/faíscas subindo da poça de magma
            SpawnAmbientPlumeParticles(
                root,
                "EastFissures_MagmaEmbers",
                poolPos + new Vector3(0f, 0.4f, 0f),
                new Vector3(EastMagmaPoolRadius * 0.75f, 0.4f, EastMagmaPoolRadius * 0.75f),
                new Color(1.00f, 0.68f, 0.20f, 0.90f),
                new Color(1.00f, 0.24f, 0.04f, 0.0f),
                startSizeMin: 0.14f, startSizeMax: 0.32f,
                lifeMin: 2.0f, lifeMax: 4.2f,
                speedUp: 2.2f, rate: 8.0f, maxParticles: 42, additive: true);
        }

        private void SpawnAmbientPlumeParticles(
            Transform parent,
            string goName,
            Vector3 worldPos,
            Vector3 boxSize,
            Color colorStart,
            Color colorEnd,
            float startSizeMin,
            float startSizeMax,
            float lifeMin,
            float lifeMax,
            float speedUp,
            float rate,
            int maxParticles,
            bool additive)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = maxParticles;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSize = new ParticleSystem.MinMaxCurve(startSizeMin, startSizeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedUp * 0.65f, speedUp * 1.25f);
            main.startColor = colorStart;
            main.gravityModifier = -0.02f;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxSize;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(colorStart, 0f), new GradientColorKey(colorEnd, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(colorStart.a, 0.25f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Sprites/Default");
            if (psr != null && pShader != null)
            {
                var pMat = new Material(pShader) { name = "Mat_Frontier_" + goName };
                Texture2D puffTex = Resources.Load<Texture2D>(
                    additive ? "Textures/KharDun/EnvFase1/LightsPass/fx_ls_ember_dot_v2"
                             : "Textures/KharDun/EnvFase1/LightsPass/fx_ls_smoke_puff_v2");
                if (puffTex != null)
                {
                    if (pMat.HasProperty("_BaseMap")) pMat.SetTexture("_BaseMap", puffTex);
                    if (pMat.HasProperty("_MainTex")) pMat.SetTexture("_MainTex", puffTex);
                }
                if (pMat.HasProperty("_BaseColor")) pMat.SetColor("_BaseColor", colorStart);
                if (pMat.HasProperty("_Color")) pMat.SetColor("_Color", colorStart);
                if (pMat.HasProperty("_Surface")) pMat.SetFloat("_Surface", 1f);
                if (pMat.HasProperty("_Blend")) pMat.SetFloat("_Blend", additive ? 2f : 0f);
                if (pMat.HasProperty("_SrcBlend")) pMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (pMat.HasProperty("_DstBlend")) pMat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                if (pMat.HasProperty("_ZWrite")) pMat.SetFloat("_ZWrite", 0f);
                pMat.renderQueue = (int)RenderQueue.Transparent + 2;
                psr.sharedMaterial = pMat;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
                _frontierVfxOwned.Add(pMat);
            }
            ps.Play();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _frontierVfxOwned.Count; i++)
            {
                var obj = _frontierVfxOwned[i];
                if (obj == null) continue;
                if (Application.isPlaying) Destroy(obj);
                else DestroyImmediate(obj);
            }
            _frontierVfxOwned.Clear();
        }

        private static Color SampleFrontierSplatColor(float x, float z)
        {
            KharDunOpenFrontierWorldData.SampleFrontierSplatWeights(
                x, z, out float wSand, out float wCracked, out float wGravel, out float wBasalt);
            return new Color(wSand, wCracked, wGravel, wBasalt);
        }

        private static Material CreateFrontierTerrainMaterial(out bool usesSplatShader)
        {
            Shader shader = Resources.Load<Shader>("Shaders/Environment/PD_OpenWorldFrontierTerrain") ?? Shader.Find(FrontierShaderName);
            if (shader == null)
            {
                usesSplatShader = false;
                return null;
            }

            usesSplatShader = true;
            var mat = new Material(shader)
            {
                name = "MAT_KD_Frontier_OpenWorldAAA"
            };

            BindRepeatTexture(mat, "_SandMap", FrontierSandAlbedoPath);
            BindRepeatTexture(mat, "_SandNormal", FrontierSandNormalPath);
            BindRepeatTexture(mat, "_CrackedMap", FrontierAlbedoTexturePath);
            BindRepeatTexture(mat, "_CrackedNormal", FrontierNormalTexturePath);
            BindRepeatTexture(mat, "_GravelMap", FrontierGravelAlbedoPath);
            BindRepeatTexture(mat, "_GravelNormal", FrontierGravelNormalPath);
            BindRepeatTexture(mat, "_RockMap", FrontierRockAlbedoPath);
            BindRepeatTexture(mat, "_RockNormal", FrontierRockNormalPath);

            BindRepeatTexture(mat, "_BaseMap", FrontierSandAlbedoPath);

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_SandTint")) mat.SetColor("_SandTint", new Color(0.96f, 0.84f, 0.66f, 1f));
            if (mat.HasProperty("_CrackedTint")) mat.SetColor("_CrackedTint", new Color(0.90f, 0.72f, 0.60f, 1f));
            if (mat.HasProperty("_GravelTint")) mat.SetColor("_GravelTint", new Color(0.90f, 0.82f, 0.72f, 1f));
            if (mat.HasProperty("_RockTint")) mat.SetColor("_RockTint", new Color(0.68f, 0.60f, 0.56f, 1f));

            if (mat.HasProperty("_SandScale")) mat.SetFloat("_SandScale", 13.5f);
            if (mat.HasProperty("_CrackedScale")) mat.SetFloat("_CrackedScale", 16.0f);
            if (mat.HasProperty("_GravelScale")) mat.SetFloat("_GravelScale", 11.5f);
            if (mat.HasProperty("_RockScale")) mat.SetFloat("_RockScale", 17.5f);

            if (mat.HasProperty("_AntiTileMix")) mat.SetFloat("_AntiTileMix", 0.56f);
            if (mat.HasProperty("_MacroScale")) mat.SetFloat("_MacroScale", 0.0085f);
            if (mat.HasProperty("_MacroStrength")) mat.SetFloat("_MacroStrength", 0.28f);
            if (mat.HasProperty("_NormalStrength")) mat.SetFloat("_NormalStrength", 0.90f);
            if (mat.HasProperty("_HeightBlend")) mat.SetFloat("_HeightBlend", 1.50f);
            if (mat.HasProperty("_BlendDepth")) mat.SetFloat("_BlendDepth", 0.20f);
            if (mat.HasProperty("_DetailFadeDistance")) mat.SetFloat("_DetailFadeDistance", 260f);

            if (mat.HasProperty("_CoreBlendEnable")) mat.SetFloat("_CoreBlendEnable", 1f);
            if (mat.HasProperty("_CoreBlendRect"))
            {
                mat.SetVector("_CoreBlendRect", new Vector4(
                    KharDunOpenFrontierWorldData.InnerCoreMinX,
                    KharDunOpenFrontierWorldData.InnerCoreMinZ,
                    KharDunOpenFrontierWorldData.InnerCoreMaxX,
                    KharDunOpenFrontierWorldData.InnerCoreMaxZ));
            }
            if (mat.HasProperty("_CoreBlendFade")) mat.SetFloat("_CoreBlendFade", 52f);
            if (mat.HasProperty("_CoreBlendColor")) mat.SetColor("_CoreBlendColor", new Color(0.82f, 0.68f, 0.54f, 1f));
            if (mat.HasProperty("_CoreBlendStrength")) mat.SetFloat("_CoreBlendStrength", 0.62f);

            return mat;
        }

        private static void BindRepeatTexture(Material mat, string propName, string resourcePath)
        {
            if (mat == null || string.IsNullOrEmpty(propName) || !mat.HasProperty(propName) || string.IsNullOrEmpty(resourcePath))
                return;
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null)
            {
                tex.wrapMode = TextureWrapMode.Repeat;
                mat.SetTexture(propName, tex);
            }
        }

        private static bool IsChunkFullyInsideCoreCenarioA(float minX, float minZ, float maxX, float maxZ)
        {
            return minX >= KharDunOpenFrontierWorldData.InnerCoreMinX
                && maxX <= KharDunOpenFrontierWorldData.InnerCoreMaxX
                && minZ >= KharDunOpenFrontierWorldData.InnerCoreMinZ
                && maxZ <= KharDunOpenFrontierWorldData.InnerCoreMaxZ;
        }

        private void BuildLandmarks(Transform parent)
        {
            var landmarks = KharDunOpenFrontierWorldData.GetFrontierLandmarks();
            if (landmarks == null) return;

            var cache = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            int obstacleLayer = SolidWorldPropColliders.ObstacleLayerIndex;
            SpawnedLandmarks = 0;
            SpawnedLandmarkColliders = 0;

            for (int i = 0; i < landmarks.Count; i++)
            {
                var def = landmarks[i];
                if (def == null || string.IsNullOrEmpty(def.ResourcePath)) continue;
                if (KharDunOpenFrontierWorldData.IsInsideCoreCenarioA(def.PosX, def.PosZ, 6f)) continue;

                if (!cache.TryGetValue(def.ResourcePath, out var prefab))
                {
                    prefab = Resources.Load<GameObject>(def.ResourcePath);
                    cache[def.ResourcePath] = prefab;
                }

                if (prefab == null) continue;

                var instance = Instantiate(prefab, parent, false);
                string rawId = string.IsNullOrEmpty(def.Id) ? $"KD_Landmark_{i}" : def.Id;
                string safeId = SanitizeObstacleToken(rawId);
                instance.name = safeId;
                StripHeavyColliders(instance);
                PlanetDiscover.Presentation.Environment.PlanetaryDriveKitDresserBase.EnsureEnvironmentKitMaterialsHaveTextures(
                    instance, def.ResourcePath);

                float groundY = KharDunOpenFrontierWorldData.SampleFrontierTerrainY(def.PosX, def.PosZ);
                instance.transform.position = new Vector3(def.PosX, groundY, def.PosZ);

                float pitch = 0f;
                float roll = 0f;
                if (ShouldAllowTerrainTilt(def.ResourcePath))
                {
                    int h = ComputeDeterministicHash(def.Id, i);
                    pitch = (((h & 0xFF) / 255f) * 2f - 1f) * 3f;
                    roll = ((((h >> 8) & 0xFF) / 255f) * 2f - 1f) * 3f;
                }
                instance.transform.rotation = Quaternion.Euler(pitch, def.YawDegrees, roll);

                float extraSlopeEmbed = ComputeSlopeExtraEmbed(def.ResourcePath, def.PosX, def.PosZ, groundY, def.TargetHeightMeters);
                if (def.TargetHeightMeters > 0.1f)
                    FitHeightAndGround(instance, def.TargetHeightMeters, groundY, def.EmbedMeters, extraSlopeEmbed);

                if (AttachLandmarkCollider(instance, safeId, def.ResourcePath, def.YawDegrees, obstacleLayer))
                    SpawnedLandmarkColliders++;

                Color habTint = ResolveHabitatLandmarkTint(def.HabitatId);
                var mpb = new MaterialPropertyBlock();
                foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    r.shadowCastingMode = ShadowCastingMode.On;
                    r.receiveShadows = true;
                    ApplyGentleHabitatTint(r, habTint, mpb);
                }

                SpawnedLandmarks++;
            }

            Physics.SyncTransforms();
        }

        private static string SanitizeObstacleToken(string id)
        {
            if (string.IsNullOrEmpty(id)) return id;
            // SolidWorldPropColliders.StrongGroundTokens trata "mountain" como piso pisavel
            // ao subir a hierarquia, o que ignoraria paredoes cliff_mountainside na colisao.
            return id.Replace("mountainside", "mtn_side")
                     .Replace("Mountainside", "Mtn_Side")
                     .Replace("mountain", "mtn")
                     .Replace("Mountain", "Mtn");
        }

        private static string ExtractModelName(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return string.Empty;
            string p = resourcePath.Replace('\\', '/');
            int slash = p.LastIndexOf('/');
            if (slash >= 0 && slash < p.Length - 1)
                p = p.Substring(slash + 1);
            int dot = p.LastIndexOf('.');
            if (dot > 0)
                p = p.Substring(0, dot);
            return p.Trim().ToLowerInvariant();
        }

        private static FrontierColliderKind ClassifyFrontierLandmarkCollider(string resourcePath)
        {
            string m = ExtractModelName(resourcePath);
            if (m.Length == 0) return FrontierColliderKind.None;

            // Visual-only VFX cascade
            if (m == "kd_magma_cascade_fall" || m.IndexOf("magma_cascade", StringComparison.Ordinal) >= 0)
                return FrontierColliderKind.None;

            // Explicit solid models checked before any foliage/moss tokens (e.g. kd_boulder_mossy)
            if (m == "kd_boulder_mossy"
                || m == "clt_waystone_signpost"
                || m == "kd_obelisk_xulazar"
                || m == "kd_sanctuary_braziers"
                || m == "kd_crashed_scout_pod"
                || m == "int_ritual_altar_dais"
                || m == "eg_rock_celestial_monolith"
                || m == "kd_colony_ship_wreck"
                || m == "clt_explorer_camp_tent")
            {
                if (m == "clt_waystone_signpost" || m == "kd_obelisk_xulazar")
                    return FrontierColliderKind.TrunkOrPoleCapsule;
                return FrontierColliderKind.SolidBox;
            }

            // Open arch: two side jamb colliders so the central span stays walkable
            if (m == "mv_rock_sandstone_arch" || m.IndexOf("arch", StringComparison.Ordinal) >= 0)
                return FrontierColliderKind.OpenArchJambs;

            // Upright trunks, poles, signposts and obelisks
            if (m == "kd_old_gnarled_tree"
                || m == "kd_dead_tree_trunk"
                || m.IndexOf("signpost", StringComparison.Ordinal) >= 0
                || m.IndexOf("obelisk", StringComparison.Ordinal) >= 0
                || m.IndexOf("tree", StringComparison.Ordinal) >= 0
                || m.IndexOf("lantern_post", StringComparison.Ordinal) >= 0)
                return FrontierColliderKind.TrunkOrPoleCapsule;

            // Exempt foliage and small ground clutter
            if (m.IndexOf("grass", StringComparison.Ordinal) >= 0
                || m.IndexOf("shrub", StringComparison.Ordinal) >= 0
                || m.IndexOf("bush", StringComparison.Ordinal) >= 0
                || m.IndexOf("flower", StringComparison.Ordinal) >= 0
                || m.IndexOf("fern", StringComparison.Ordinal) >= 0
                || m.IndexOf("reed", StringComparison.Ordinal) >= 0
                || m.IndexOf("mushroom", StringComparison.Ordinal) >= 0
                || m.IndexOf("flora", StringComparison.Ordinal) >= 0
                || m.IndexOf("pebble", StringComparison.Ordinal) >= 0
                || m.IndexOf("decal", StringComparison.Ordinal) >= 0)
                return FrontierColliderKind.None;

            // Crystals use upright capsule colliders matching KharDunPhase1BiomeEnvironmentBuilder
            if (m.IndexOf("crystal", StringComparison.Ordinal) >= 0)
                return FrontierColliderKind.CrystalCapsule;

            // Solid geological & structural models
            if (m.IndexOf("rock", StringComparison.Ordinal) >= 0
                || m.IndexOf("cliff", StringComparison.Ordinal) >= 0
                || m.IndexOf("basalt", StringComparison.Ordinal) >= 0
                || m.IndexOf("boulder", StringComparison.Ordinal) >= 0
                || m.IndexOf("wreck", StringComparison.Ordinal) >= 0
                || m.IndexOf("pod", StringComparison.Ordinal) >= 0
                || m.IndexOf("monolith", StringComparison.Ordinal) >= 0
                || m.IndexOf("pillar", StringComparison.Ordinal) >= 0
                || m.IndexOf("mesa", StringComparison.Ordinal) >= 0
                || m.IndexOf("spire", StringComparison.Ordinal) >= 0
                || m.IndexOf("altar", StringComparison.Ordinal) >= 0
                || m.IndexOf("brazier", StringComparison.Ordinal) >= 0
                || m.IndexOf("tent", StringComparison.Ordinal) >= 0
                || m.IndexOf("wall", StringComparison.Ordinal) >= 0)
                return FrontierColliderKind.SolidBox;

            return FrontierColliderKind.None;
        }

        private static bool AttachLandmarkCollider(
            GameObject instance,
            string safeId,
            string resourcePath,
            float yawDeg,
            int obstacleLayer)
        {
            if (instance == null) return false;
            var kind = ClassifyFrontierLandmarkCollider(resourcePath);
            if (kind == FrontierColliderKind.None) return false;

            string modelName = ExtractModelName(resourcePath);
            Vector3 parentScale = instance.transform.lossyScale;
            float sx = Mathf.Abs(parentScale.x) > 1e-4f ? Mathf.Abs(parentScale.x) : 1f;
            float sy = Mathf.Abs(parentScale.y) > 1e-4f ? Mathf.Abs(parentScale.y) : 1f;
            float sz = Mathf.Abs(parentScale.z) > 1e-4f ? Mathf.Abs(parentScale.z) : 1f;
            bool isUniformScale = Mathf.Abs(sx - sy) <= 1e-3f && Mathf.Abs(sx - sz) <= 1e-3f;

            Quaternion basisRot = isUniformScale ? Quaternion.Euler(0f, yawDeg, 0f) : instance.transform.rotation;
            if (!TryComputeBoundsInBasis(instance, basisRot, out Bounds lb)) return false;
            if (lb.size.y < 0.25f) return false;

            var colGo = new GameObject($"FrontierCol_{safeId}");
            colGo.transform.SetParent(instance.transform, false);
            colGo.transform.position = instance.transform.position;
            colGo.transform.rotation = basisRot;
            colGo.transform.localScale = new Vector3(1f / sx, 1f / sy, 1f / sz);
            if (obstacleLayer > 0) colGo.layer = obstacleLayer;

            if (kind == FrontierColliderKind.OpenArchJambs)
            {
                Vector3 fullSize = ClampBoxSize(lb.size, 1.0f, 0.35f);
                Vector3 c0;
                Vector3 c1;
                Vector3 jambSize;
                if (fullSize.x >= fullSize.z)
                {
                    float jambW = Mathf.Clamp(fullSize.x * OpenArchJambFraction, 0.35f, MaxColliderExtentMeters);
                    float jambD = Mathf.Clamp(fullSize.z * 0.90f, 0.35f, MaxColliderExtentMeters);
                    float off = Mathf.Max(0f, fullSize.x * 0.5f - jambW * 0.5f);
                    c0 = new Vector3(lb.center.x - off, lb.center.y, lb.center.z);
                    c1 = new Vector3(lb.center.x + off, lb.center.y, lb.center.z);
                    jambSize = new Vector3(jambW, fullSize.y, jambD);
                }
                else
                {
                    float jambD = Mathf.Clamp(fullSize.z * OpenArchJambFraction, 0.35f, MaxColliderExtentMeters);
                    float jambW = Mathf.Clamp(fullSize.x * 0.90f, 0.35f, MaxColliderExtentMeters);
                    float off = Mathf.Max(0f, fullSize.z * 0.5f - jambD * 0.5f);
                    c0 = new Vector3(lb.center.x, lb.center.y, lb.center.z - off);
                    c1 = new Vector3(lb.center.x, lb.center.y, lb.center.z + off);
                    jambSize = new Vector3(jambW, fullSize.y, jambD);
                }

                var first = colGo.AddComponent<BoxCollider>();
                first.center = c0;
                first.size = jambSize;
                var second = colGo.AddComponent<BoxCollider>();
                second.center = c1;
                second.size = jambSize;
                return true;
            }

            if (kind == FrontierColliderKind.TrunkOrPoleCapsule)
            {
                float foot = Mathf.Max(lb.size.x, lb.size.z);
                float minXZ = Mathf.Min(lb.size.x, lb.size.z);

                // A horizontal fallen log uses a fitted box so its full length remains solid
                if (modelName == "kd_dead_tree_trunk" && foot > lb.size.y * 1.8f)
                {
                    var logBox = colGo.AddComponent<BoxCollider>();
                    logBox.center = lb.center;
                    logBox.size = ClampBoxSize(lb.size, SolidBoxShrinkXZ, MinSolidBoxExtentMeters);
                    return true;
                }

                float radius;
                float height;
                if (modelName == "clt_waystone_signpost" || modelName.IndexOf("signpost", StringComparison.Ordinal) >= 0)
                {
                    radius = Mathf.Clamp(minXZ * 0.28f, 0.22f, 0.55f);
                    height = Mathf.Max(lb.size.y, radius * 2f + 0.05f);
                }
                else if (modelName == "kd_obelisk_xulazar" || modelName.IndexOf("obelisk", StringComparison.Ordinal) >= 0)
                {
                    radius = Mathf.Clamp(minXZ * 0.36f, 0.35f, 1.80f);
                    height = Mathf.Max(lb.size.y, radius * 2f + 0.05f);
                }
                else if (modelName == "kd_dead_tree_trunk")
                {
                    radius = Mathf.Clamp(foot * 0.12f, 0.22f, 0.65f);
                    height = Mathf.Clamp(lb.size.y * 0.60f, Mathf.Max(1.6f, radius * 2f + 0.05f), 4.5f);
                }
                else
                {
                    radius = Mathf.Clamp(foot * 0.10f, 0.22f, 0.70f);
                    height = Mathf.Clamp(lb.size.y * 0.55f, Mathf.Max(1.6f, radius * 2f + 0.05f), 4.2f);
                }

                var cap = colGo.AddComponent<CapsuleCollider>();
                cap.direction = 1;
                cap.radius = radius;
                cap.height = Mathf.Clamp(height, radius * 2f + 0.05f, MaxColliderExtentMeters);
                cap.center = new Vector3(lb.center.x, lb.min.y + cap.height * 0.5f, lb.center.z);
                return true;
            }

            if (kind == FrontierColliderKind.CrystalCapsule)
            {
                float minXZ = Mathf.Min(lb.size.x, lb.size.z);
                bool wideBase = (minXZ / Mathf.Max(0.1f, lb.size.y)) >= 0.75f;
                float radius = Mathf.Clamp(minXZ * (wideBase ? 0.42f : 0.34f), 0.30f, 3.60f);
                float height = Mathf.Clamp(lb.size.y, radius * 2f + 0.05f, MaxColliderExtentMeters);

                var cap = colGo.AddComponent<CapsuleCollider>();
                cap.direction = 1;
                cap.radius = radius;
                cap.height = height;
                cap.center = new Vector3(lb.center.x, lb.min.y + height * 0.5f, lb.center.z);
                return true;
            }

            var box = colGo.AddComponent<BoxCollider>();
            box.center = lb.center;
            box.size = ClampBoxSize(lb.size, SolidBoxShrinkXZ, MinSolidBoxExtentMeters);
            return true;
        }

        private static Vector3 ClampBoxSize(Vector3 size, float shrinkXZ, float minExtent)
        {
            return new Vector3(
                Mathf.Clamp(size.x * shrinkXZ, minExtent, MaxColliderExtentMeters),
                Mathf.Clamp(size.y, minExtent, MaxColliderExtentMeters),
                Mathf.Clamp(size.z * shrinkXZ, minExtent, MaxColliderExtentMeters));
        }

        private static bool TryComputeBoundsInBasis(GameObject go, Quaternion basisRot, out Bounds localBounds)
        {
            localBounds = default;
            if (go == null) return false;

            Quaternion invBasis = Quaternion.Inverse(basisRot);
            Vector3 origin = go.transform.position;
            if (!IsFiniteVector(origin)) return false;

            bool any = false;
            var filters = go.GetComponentsInChildren<MeshFilter>(false);
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null && !mr.enabled) continue;
                if (SolidWorldPropColliders.IsStaticBatchedMesh(mf, mr)) continue;

                Bounds mb = mf.sharedMesh.bounds;
                if (!IsFiniteVector(mb.center) || !IsFiniteVector(mb.extents)) continue;

                Matrix4x4 l2w = mf.transform.localToWorldMatrix;
                for (int ix = -1; ix <= 1; ix += 2)
                for (int iy = -1; iy <= 1; iy += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    Vector3 worldPt = l2w.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3(ix, iy, iz)));
                    if (!IsFiniteVector(worldPt)) continue;
                    Vector3 localPt = invBasis * (worldPt - origin);
                    if (!IsFiniteVector(localPt)) continue;
                    if (!any) { localBounds = new Bounds(localPt, Vector3.zero); any = true; }
                    else localBounds.Encapsulate(localPt);
                }
            }

            if (!any)
            {
                var renderers = go.GetComponentsInChildren<Renderer>(false);
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null || !r.enabled) continue;
                    Bounds wb = r.bounds;
                    if (!IsFiniteVector(wb.center) || !IsFiniteVector(wb.extents)) continue;
                    for (int ix = -1; ix <= 1; ix += 2)
                    for (int iy = -1; iy <= 1; iy += 2)
                    for (int iz = -1; iz <= 1; iz += 2)
                    {
                        Vector3 worldPt = wb.center + Vector3.Scale(wb.extents, new Vector3(ix, iy, iz));
                        Vector3 localPt = invBasis * (worldPt - origin);
                        if (!IsFiniteVector(localPt)) continue;
                        if (!any) { localBounds = new Bounds(localPt, Vector3.zero); any = true; }
                        else localBounds.Encapsulate(localPt);
                    }
                }
            }

            return any
                && IsFiniteVector(localBounds.center)
                && IsFiniteVector(localBounds.extents)
                && IsFiniteFloat(localBounds.size.x)
                && localBounds.size.sqrMagnitude > 1e-5f;
        }

        private static float ComputeSlopeExtraEmbed(
            string resourcePath, float posX, float posZ, float groundY, float targetHeightMeters)
        {
            string m = ExtractModelName(resourcePath);
            if (m.IndexOf("boulder", StringComparison.Ordinal) < 0
                && m.IndexOf("dead_tree", StringComparison.Ordinal) < 0)
            {
                return 0f;
            }

            float sampleRadius = Mathf.Clamp(targetHeightMeters * 0.65f, 1.5f, 6.0f);
            float maxDrop = 0f;
            for (int k = 0; k < 4; k++)
            {
                float sx = posX + (k == 0 ? sampleRadius : (k == 1 ? -sampleRadius : 0f));
                float sz = posZ + (k == 2 ? sampleRadius : (k == 3 ? -sampleRadius : 0f));
                if (!KharDunOpenFrontierWorldData.IsInsideFrontierBounds(sx, sz)) continue;
                if (KharDunOpenFrontierWorldData.IsInsideCoreCenarioA(sx, sz, 0f)) continue;
                float rimY = KharDunOpenFrontierWorldData.SampleFrontierTerrainY(sx, sz);
                float drop = groundY - rimY;
                if (drop > maxDrop) maxDrop = drop;
            }

            return Mathf.Clamp(Mathf.Max(0.30f, maxDrop), 0.30f, 0.45f);
        }

        private static bool ShouldAllowTerrainTilt(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return false;
            // Mantem estruturas, arvores nobres, cristais, magma e acampamento alinhados na vertical
            if (resourcePath.IndexOf("arch", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("obelisk", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("altar", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("wreck", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("pod", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("brazier", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("monolith", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("tent", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("signpost", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("magma", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("crystal", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("gnarled_tree", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }

            return resourcePath.IndexOf("rock", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("cliff", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("boulder", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("basalt", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("spire", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("mesa", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("shrub", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("grass", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("flower", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("mushroom", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("dead_tree", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static int ComputeDeterministicHash(string id, int index)
        {
            unchecked
            {
                int hash = 17 + index * 31;
                if (!string.IsNullOrEmpty(id))
                {
                    for (int i = 0; i < id.Length; i++)
                        hash = hash * 31 + id[i];
                }
                hash ^= hash << 13;
                hash ^= hash >> 17;
                hash ^= hash << 5;
                return hash & 0x7FFFFFFF;
            }
        }

        private static Color ResolveHabitatLandmarkTint(string habitatId)
        {
            switch (habitatId)
            {
                case "khardun_mar_dunas_ferrosas": return new Color(1.00f, 0.90f, 0.80f, 1f);
                case "khardun_oasis_sal": return new Color(0.95f, 0.98f, 0.94f, 1f);
                case "khardun_cemiterio_megalitos": return new Color(0.94f, 0.90f, 0.92f, 1f);
                case "khardun_fissuras_geotermicas": return new Color(0.88f, 0.80f, 0.76f, 1f);
                case "khardun_canion_escaravelhos": return new Color(0.98f, 0.86f, 0.76f, 1f);
                case "khardun_mirante_tempestade": return new Color(1.00f, 0.93f, 0.82f, 1f);
                default: return new Color(0.98f, 0.92f, 0.86f, 1f);
            }
        }

        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropColor = Shader.PropertyToID("_Color");

        private static void ApplyGentleHabitatTint(Renderer renderer, Color habTint, MaterialPropertyBlock mpb)
        {
            var mats = renderer.sharedMaterials;
            if (mats == null || mats.Length == 0) return;

            for (int slot = 0; slot < mats.Length; slot++)
            {
                var mat = mats[slot];
                if (mat == null) continue;
                string mName = mat.name ?? string.Empty;
                if (mName.IndexOf("Glow", StringComparison.OrdinalIgnoreCase) >= 0
                    || mName.IndexOf("Flame", StringComparison.OrdinalIgnoreCase) >= 0
                    || mName.IndexOf("Ember", StringComparison.OrdinalIgnoreCase) >= 0
                    || mName.IndexOf("MagmaFlow", StringComparison.OrdinalIgnoreCase) >= 0
                    || mName.IndexOf("Lightrays", StringComparison.OrdinalIgnoreCase) >= 0
                    || mName.IndexOf("Orb", StringComparison.OrdinalIgnoreCase) >= 0
                    || mName.IndexOf("Rune", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }

                bool hasBase = mat.HasProperty(PropBaseColor);
                bool hasColor = mat.HasProperty(PropColor);
                if (!hasBase && !hasColor) continue;

                Color src = hasBase ? mat.GetColor(PropBaseColor) : mat.GetColor(PropColor);
                Color tinted = new Color(src.r * habTint.r, src.g * habTint.g, src.b * habTint.b, src.a);

                mpb.Clear();
                renderer.GetPropertyBlock(mpb, slot);
                if (hasBase) mpb.SetColor(PropBaseColor, tinted);
                if (hasColor) mpb.SetColor(PropColor, tinted);
                renderer.SetPropertyBlock(mpb, slot);
            }
        }

        private static void StripHeavyColliders(GameObject go)
        {
            if (go == null) return;
            var cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                var c = cols[i];
                if (c == null) continue;
                c.enabled = false;
                if (Application.isPlaying) Destroy(c);
                else DestroyImmediate(c);
            }
        }

        private static void FitHeightAndGround(
            GameObject go, float targetHeightMeters, float groundY, float embedMeters, float extraSlopeEmbed = 0f)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return;

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);

            if (b.size.y > 0.001f)
            {
                float scale = Mathf.Clamp(targetHeightMeters / b.size.y, 0.05f, 40f);
                go.transform.localScale *= scale;
            }

            b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);

            float finalEmbed = extraSlopeEmbed > 0f
                ? Mathf.Min(embedMeters + extraSlopeEmbed, targetHeightMeters * 0.25f)
                : embedMeters;

            go.transform.position += Vector3.up * ((groundY - finalEmbed) - b.min.y);
        }
    }
}
