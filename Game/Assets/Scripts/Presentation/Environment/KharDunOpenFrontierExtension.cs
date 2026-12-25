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
    /// Extensao de mundo aberto 1000m x 1000m de Khar-Dun ao redor do Cenario A preservado (0..230m x 0..141m).
    /// Constroi o anel desertico em chunks sem z-fighting sob o nucleo, instancia marcos 3D verificados em disco
    /// (sem MeshCollider pesado) e anexa o <see cref="PlanetaryHabitatRuntimeDirector"/> com os 7 habitats e 6 santuarios.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KharDunOpenFrontierExtension : MonoBehaviour, IKharDunFastTravelSource
    {
        public const string PlanetKey = "planet_khar_dun";
        public const string BaseCraterCheckpointId = "cp_kd_base_crater";
        public const string BaseCraterHabitatId = "khardun_cratera_nave";
        public const string FrontierAlbedoTexturePath = "Textures/ScenarioPhase1/cracked_red_ground_diff_2k";
        public const string FrontierNormalTexturePath = "Textures/ScenarioPhase1/cracked_red_ground_nor_gl_2k";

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

        public static KharDunOpenFrontierExtension Attach(
            Transform parent,
            GameSession session,
            Func<Vector3> heroPosProvider,
            Action<string, float> toastCallback = null,
            bool isEnglish = false)
        {
            var host = new GameObject("KharDun_OpenFrontier_1000x1000");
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

        private void Build(
            GameSession session,
            Func<Vector3> heroPosProvider,
            Action<string, float> toastCallback,
            bool isEnglish)
        {
            _session = session;
            _isEnglish = isEnglish;

            var cam = Camera.main;
            if (cam != null && cam.farClipPlane < EndlessHorizonVistaRules.MinFarClipMeters)
                cam.farClipPlane = EndlessHorizonVistaRules.MinFarClipMeters;

            TerrainResult = OpenWorldTerrainMeshBuilder.BuildChunkedTerrain(
                transform,
                "KD_Frontier",
                KharDunOpenFrontierWorldData.SpanMeters,
                KharDunOpenFrontierWorldData.SampleFrontierTerrainY,
                (x, z) =>
                {
                    var rgb = KharDunOpenFrontierWorldData.SampleGroundTint(x, z);
                    return new Color(rgb.R, rgb.G, rgb.B, 1f);
                },
                uvMetersPerTile: 14f,
                albedoTexPath: FrontierAlbedoTexturePath,
                normalTexPath: FrontierNormalTexturePath,
                metallic: 0.04f,
                smoothness: 0.20f,
                tint: new Color(0.92f, 0.80f, 0.68f, 1f),
                skipChunkPredicate: IsChunkFullyInsideCoreCenarioA,
                chunksPerSide: OpenWorldTerrainMeshBuilder.DefaultChunksPerSide,
                quadsPerChunk: OpenWorldTerrainMeshBuilder.DefaultQuadsPerChunk,
                addMeshColliders: false,
                originOffsetX: KharDunOpenFrontierWorldData.OriginOffsetX,
                originOffsetZ: KharDunOpenFrontierWorldData.OriginOffsetZ);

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
            SpawnedLandmarks = 0;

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
                instance.name = string.IsNullOrEmpty(def.Id) ? $"KD_Landmark_{i}" : def.Id;
                StripHeavyColliders(instance);

                float groundY = KharDunOpenFrontierWorldData.SampleFrontierTerrainY(def.PosX, def.PosZ);
                instance.transform.position = new Vector3(def.PosX, groundY, def.PosZ);
                instance.transform.rotation = Quaternion.Euler(0f, def.YawDegrees, 0f);

                if (def.TargetHeightMeters > 0.1f)
                    FitHeightAndGround(instance, def.TargetHeightMeters, groundY, def.EmbedMeters);

                foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = ShadowCastingMode.On;
                    r.receiveShadows = true;
                }

                SpawnedLandmarks++;
            }
        }

        private static void StripHeavyColliders(GameObject go)
        {
            var meshCols = go.GetComponentsInChildren<MeshCollider>(true);
            for (int i = 0; i < meshCols.Length; i++)
                DestroyImmediate(meshCols[i]);
        }

        private static void FitHeightAndGround(GameObject go, float targetHeightMeters, float groundY, float embedMeters)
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

            go.transform.position += Vector3.up * ((groundY - embedMeters) - b.min.y);
        }
    }
}
