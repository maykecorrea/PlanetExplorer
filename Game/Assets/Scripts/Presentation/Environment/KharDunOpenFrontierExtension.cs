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
        public const string FrontierShaderName = "PlanetDiscover/Environment/OpenWorldFrontierTerrain";
        public const int FrontierChunksPerSide = 6;
        public const int FrontierQuadsPerChunk = 48;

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

                if (def.TargetHeightMeters > 0.1f)
                    FitHeightAndGround(instance, def.TargetHeightMeters, groundY, def.EmbedMeters);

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
