using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PlanetDiscover.Presentation.Environment
{
    /// <summary>
    /// Reusable, deterministic, strictly idempotent DriveKit environment dressing helpers
    /// shared across Fases 3-10 and the Epilogue.
    /// Zero UI glyphs, zero shared-material mutation, safe NaN/Inf guards.
    /// </summary>
    public static class PlanetaryDriveKitDresserBase
    {
        private const float MinScaleMultiplier = 0.05f;
        private const float MaxScaleMultiplier = 25f;
        private const float MinBoundsHeight = 0.001f;

        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropEmissionColor = Shader.PropertyToID("_EmissionColor");

        private struct CachedPrefabBounds
        {
            public float Height;
            public float MinLocalY;
        }

        private static readonly Dictionary<string, GameObject> s_prefabCache =
            new Dictionary<string, GameObject>(StringComparer.Ordinal);
        private static readonly Dictionary<string, CachedPrefabBounds> s_boundsCache =
            new Dictionary<string, CachedPrefabBounds>(StringComparer.Ordinal);
        private static readonly HashSet<string> s_missingPaths =
            new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// Returns an existing direct child named <paramref name="rootName"/> if present
        /// (<paramref name="alreadyExists"/> = true), otherwise creates a fresh child transform.
        /// Returns null when <paramref name="parent"/> is null.
        /// </summary>
        public static Transform EnsureChildRoot(Transform parent, string rootName, out bool alreadyExists)
        {
            if (parent == null)
            {
                alreadyExists = false;
                return null;
            }

            string resolvedName = string.IsNullOrEmpty(rootName) ? "DriveKit_Root" : rootName;
            Transform existing = parent.Find(resolvedName);
            if (existing != null)
            {
                alreadyExists = true;
                return existing;
            }

            var go = new GameObject(resolvedName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            alreadyExists = false;
            return go.transform;
        }

        /// <summary>
        /// Immediately disables and removes all imported colliders on <paramref name="go"/>
        /// and its descendants so visual kit meshes never block gameplay navigation.
        /// </summary>
        public static void StripColliders(GameObject go)
        {
            if (go == null)
                return;

            Collider[] colliders = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider col = colliders[i];
                if (col == null)
                    continue;

                col.enabled = false;
                if (Application.isPlaying)
                    Object.Destroy(col);
                else
                    Object.DestroyImmediate(col);
            }
        }

        private readonly struct MaterialVariantKey : IEquatable<MaterialVariantKey>
        {
            public readonly int SrcInstanceId;
            public readonly int TintKey;
            public readonly int ClampKey;

            public MaterialVariantKey(int srcInstanceId, int tintKey, int clampKey)
            {
                SrcInstanceId = srcInstanceId;
                TintKey = tintKey;
                ClampKey = clampKey;
            }

            public bool Equals(MaterialVariantKey other)
            {
                return SrcInstanceId == other.SrcInstanceId
                    && TintKey == other.TintKey
                    && ClampKey == other.ClampKey;
            }

            public override bool Equals(object obj) => obj is MaterialVariantKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = SrcInstanceId;
                    h = (h * 397) ^ TintKey;
                    h = (h * 397) ^ ClampKey;
                    return h;
                }
            }
        }

        private readonly struct MaterialVariantOrigin
        {
            public readonly Material Source;
            public readonly int TintKey;
            public readonly int ClampKey;
            public readonly Color Tint;
            public readonly float ClampValue;

            public MaterialVariantOrigin(Material source, int tintKey, int clampKey, Color tint, float clampValue)
            {
                Source = source;
                TintKey = tintKey;
                ClampKey = clampKey;
                Tint = tint;
                ClampValue = clampValue;
            }
        }

        private static readonly Dictionary<string, Dictionary<string, Material>> s_envKitMatCache =
            new Dictionary<string, Dictionary<string, Material>>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<MaterialVariantKey, Material> s_variantMatCache =
            new Dictionary<MaterialVariantKey, Material>();
        private static readonly Dictionary<int, MaterialVariantOrigin> s_variantOrigins =
            new Dictionary<int, MaterialVariantOrigin>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCaches()
        {
            ClearCache();
        }

        /// <summary>
        /// Clears cached Resources prefabs, measured native bounds, missing-asset tracking,
        /// and disposes cached tinted/clamped DriveKit material clones.
        /// </summary>
        public static void ClearCache()
        {
            foreach (var kv in s_variantMatCache)
            {
                Material m = kv.Value;
                if (m == null) continue;
                if (Application.isPlaying) Object.Destroy(m);
                else Object.DestroyImmediate(m);
            }
            s_variantMatCache.Clear();
            s_variantOrigins.Clear();

            s_prefabCache.Clear();
            s_boundsCache.Clear();
            s_missingPaths.Clear();
            s_envKitMatCache.Clear();
        }

        /// <summary>
        /// Loads, caches, instantiates, collider-strips, uniformly scales by target height,
        /// grounds by cached bottom offset, and optionally tints/clamps emission on a DriveKit asset.
        /// </summary>
        public static GameObject SpawnFitted(
            Transform parent,
            PlanetaryDriveAssetSpec spec,
            float x,
            float z,
            Func<float, float, float> sampleGroundY,
            float yawDeg,
            float targetHeightMeters = 0f,
            float embedMeters = 0.08f,
            float pitchDeg = 0f,
            float rollDeg = 0f,
            Color? tint = null,
            float emissiveClamp = -1f,
            bool disableShadowsOnSmallFlora = true)
        {
            if (parent == null || string.IsNullOrEmpty(spec.ResourcePath))
                return null;

            GameObject prefab = LoadPrefabCached(spec.ResourcePath);
            if (prefab == null)
                return null;

            string instanceName = string.IsNullOrEmpty(spec.Id)
                ? "DK_" + prefab.name
                : "DK_" + spec.Id;

            GameObject go = Object.Instantiate(prefab, parent, false);
            go.name = instanceName;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            StripColliders(go);
            EnsureEnvironmentKitMaterialsHaveTextures(go, spec.ResourcePath);

            CachedPrefabBounds bounds = GetOrMeasureBounds(spec.ResourcePath, go);

            float desiredHeight = IsFinitePositive(targetHeightMeters)
                ? targetHeightMeters
                : (IsFinitePositive(spec.NominalHeightMeters) ? spec.NominalHeightMeters : 1f);

            float rawScale = bounds.Height > MinBoundsHeight
                ? desiredHeight / bounds.Height
                : 1f;
            float scale = ClampFinite(rawScale, MinScaleMultiplier, MaxScaleMultiplier, 1f);

            float safeX = SafeFinite(x, 0f);
            float safeZ = SafeFinite(z, 0f);
            float safeEmbed = SafeFinite(embedMeters, 0f);
            float safePitch = SafeFinite(pitchDeg, 0f);
            float safeYaw = SafeFinite(yawDeg, 0f);
            float safeRoll = SafeFinite(rollDeg, 0f);
            float groundY = sampleGroundY != null ? SafeFinite(sampleGroundY(safeX, safeZ), 0f) : 0f;

            go.transform.localScale = Vector3.one * scale;
            go.transform.rotation = Quaternion.Euler(safePitch, safeYaw, safeRoll);

            float groundedY;
            if (Mathf.Abs(safePitch) > 0.01f || Mathf.Abs(safeRoll) > 0.01f)
            {
                go.transform.position = new Vector3(safeX, groundY, safeZ);
                float rotatedMinLocalY = MeasureWorldMinY(go) - groundY;
                groundedY = float.IsNaN(rotatedMinLocalY) || float.IsInfinity(rotatedMinLocalY)
                    ? (groundY - safeEmbed - bounds.MinLocalY * scale)
                    : (groundY - safeEmbed - rotatedMinLocalY);
            }
            else
            {
                groundedY = groundY - safeEmbed - bounds.MinLocalY * scale;
            }
            go.transform.position = new Vector3(safeX, groundedY, safeZ);

            bool hasClamp = emissiveClamp >= 0f && !float.IsNaN(emissiveClamp) && !float.IsInfinity(emissiveClamp);
            if (tint.HasValue || hasClamp)
                ApplyMaterialVariants(go, tint, hasClamp ? emissiveClamp : -1f);

            if (disableShadowsOnSmallFlora && spec.IsSmallFlora)
            {
                Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer r = renderers[i];
                    if (r != null)
                        r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            return go;
        }

        public const float DefaultScatterMinSpacing = 2.6f;
        public const float DefaultEmissiveClamp = 1.95f;

        /// <summary>
        /// Deterministically scatters up to <paramref name="count"/> DriveKit instances in a ring annulus
        /// around (<paramref name="centerX"/>, <paramref name="centerZ"/>), skipping any point where
        /// <paramref name="keepClearPredicate"/> returns true or that lies closer than
        /// <paramref name="minSpacing"/> meters (XZ) to an already placed DriveKit prop.
        /// </summary>
        public static int ScatterRing(
            Transform parent,
            IReadOnlyList<PlanetaryDriveAssetSpec> specs,
            float centerX,
            float centerZ,
            float minRadius,
            float maxRadius,
            int count,
            int seed,
            Func<float, float, float> sampleGroundY,
            Func<float, float, bool> keepClearPredicate,
            float heightScaleMin = 0.8f,
            float heightScaleMax = 1.25f,
            float embedMeters = 0.08f,
            float maxTiltDeg = 6f,
            Color? tint = null,
            float minSpacing = DefaultScatterMinSpacing,
            float emissiveClamp = DefaultEmissiveClamp)
        {
            if (parent == null || specs == null || specs.Count == 0 || count <= 0)
                return 0;

            float cx = SafeFinite(centerX, 0f);
            float cz = SafeFinite(centerZ, 0f);
            float rMin = Mathf.Max(0f, SafeFinite(minRadius, 0f));
            float rMax = Mathf.Max(rMin, SafeFinite(maxRadius, rMin));
            float hMin = Mathf.Max(MinScaleMultiplier, SafeFinite(heightScaleMin, 1f));
            float hMax = Mathf.Max(hMin, SafeFinite(heightScaleMax, hMin));
            float tilt = Mathf.Max(0f, SafeFinite(maxTiltDeg, 0f));
            float spacing = Mathf.Max(0f, SafeFinite(minSpacing, DefaultScatterMinSpacing));
            float minSpacingSq = spacing * spacing;

            float rMinSq = rMin * rMin;
            float rMaxSq = rMax * rMax;

            List<Vector2> placedPositions = null;
            if (spacing > 0f)
            {
                placedPositions = new List<Vector2>();
                CollectExistingSpawnPositions(parent, placedPositions);
            }

            var rng = new System.Random(seed);
            int spawned = 0;
            int maxAttempts = count > int.MaxValue / 12 ? count : count * 12;

            for (int attempt = 0; attempt < maxAttempts && spawned < count; attempt++)
            {
                float radiusT = (float)rng.NextDouble();
                float radius = Mathf.Sqrt(rMinSq + (rMaxSq - rMinSq) * radiusT);
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float px = cx + Mathf.Cos(angle) * radius;
                float pz = cz + Mathf.Sin(angle) * radius;

                PlanetaryDriveAssetSpec spec = specs[rng.Next(specs.Count)];
                float yaw = (float)rng.NextDouble() * 360f;
                float pitch = tilt > 0f ? ((float)rng.NextDouble() * 2f - 1f) * tilt : 0f;
                float roll = tilt > 0f ? ((float)rng.NextDouble() * 2f - 1f) * tilt : 0f;
                float heightMul = hMin + (hMax - hMin) * (float)rng.NextDouble();

                if (keepClearPredicate != null && keepClearPredicate(px, pz))
                    continue;

                if (placedPositions != null && IsTooCloseToAny(px, pz, placedPositions, minSpacingSq))
                    continue;

                float baseHeight = IsFinitePositive(spec.NominalHeightMeters) ? spec.NominalHeightMeters : 1f;
                GameObject instance = SpawnFitted(
                    parent,
                    spec,
                    px,
                    pz,
                    sampleGroundY,
                    yaw,
                    baseHeight * heightMul,
                    embedMeters,
                    pitch,
                    roll,
                    tint,
                    emissiveClamp: emissiveClamp);

                if (instance != null)
                {
                    spawned++;
                    if (placedPositions != null)
                        placedPositions.Add(new Vector2(px, pz));
                }
            }

            return spawned;
        }

        /// <summary>
        /// Collects world-space XZ positions of all existing <c>DK_*</c> DriveKit instances
        /// under the dressed root owning <paramref name="parent"/> (or under <paramref name="parent"/>
        /// itself when no dressed root ancestor is found).
        /// </summary>
        public static void CollectExistingSpawnPositions(Transform parent, List<Vector2> outPositions)
        {
            if (parent == null || outPositions == null)
                return;

            Transform scopeRoot = ResolveDressedScope(parent);
            if (scopeRoot == null)
                return;

            CollectSpawnPositionsRecursive(scopeRoot, outPositions);
        }

        /// <summary>
        /// Returns true when (<paramref name="x"/>, <paramref name="z"/>) lies strictly closer
        /// than <c>sqrt(minSpacingSq)</c> in XZ to any position in <paramref name="existingPositions"/>.
        /// </summary>
        public static bool IsTooCloseToAny(float x, float z, List<Vector2> existingPositions, float minSpacingSq)
        {
            if (existingPositions == null || minSpacingSq <= 0f)
                return false;

            for (int i = 0; i < existingPositions.Count; i++)
            {
                Vector2 p = existingPositions[i];
                float dx = x - p.x;
                float dz = z - p.y;
                if (dx * dx + dz * dz < minSpacingSq)
                    return true;
            }

            return false;
        }

        private static Transform ResolveDressedScope(Transform parent)
        {
            Transform cur = parent;
            while (cur != null)
            {
                string name = cur.name;
                if (!string.IsNullOrEmpty(name) &&
                    (name.EndsWith("_DriveKit_Dressed", StringComparison.Ordinal) ||
                     name.EndsWith("_DriveAAA_Root", StringComparison.Ordinal)))
                {
                    return cur;
                }
                cur = cur.parent;
            }

            return parent;
        }

        private static void CollectSpawnPositionsRecursive(Transform node, List<Vector2> outPositions)
        {
            int childCount = node.childCount;
            for (int i = 0; i < childCount; i++)
            {
                Transform child = node.GetChild(i);
                if (child == null)
                    continue;

                string name = child.name;
                if (!string.IsNullOrEmpty(name) && name.StartsWith("DK_", StringComparison.Ordinal))
                {
                    Vector3 pos = child.position;
                    if (!float.IsNaN(pos.x) && !float.IsInfinity(pos.x) &&
                        !float.IsNaN(pos.z) && !float.IsInfinity(pos.z))
                    {
                        outPositions.Add(new Vector2(pos.x, pos.z));
                    }
                    continue;
                }

                CollectSpawnPositionsRecursive(child, outPositions);
            }
        }

        /// <summary>
        /// Deterministically frames a corridor segment from (<paramref name="ax"/>, <paramref name="az"/>)
        /// to (<paramref name="bx"/>, <paramref name="bz"/>) with DriveKit assets offset laterally
        /// on one or both sides, skipping any point where <paramref name="keepClearPredicate"/> returns true.
        /// </summary>
        public static int FrameCorridor(
            Transform parent,
            IReadOnlyList<PlanetaryDriveAssetSpec> specs,
            float ax,
            float az,
            float bx,
            float bz,
            float lateralOffset,
            float spacing,
            int seed,
            Func<float, float, float> sampleGroundY,
            Func<float, float, bool> keepClearPredicate,
            bool bothSides = true,
            float heightScaleMin = 0.85f,
            float heightScaleMax = 1.2f,
            float embedMeters = 0.15f)
        {
            if (parent == null || specs == null || specs.Count == 0)
                return 0;

            float sx = SafeFinite(ax, 0f);
            float sz = SafeFinite(az, 0f);
            float ex = SafeFinite(bx, 0f);
            float ez = SafeFinite(bz, 0f);

            float dx = ex - sx;
            float dz = ez - sz;
            float length = Mathf.Sqrt(dx * dx + dz * dz);
            if (!IsFinitePositive(length) || length < 0.01f)
                return 0;

            float fwdX = dx / length;
            float fwdZ = dz / length;
            float rightX = -fwdZ;
            float rightZ = fwdX;
            float baseYaw = Mathf.Atan2(fwdX, fwdZ) * Mathf.Rad2Deg;

            float step = Mathf.Max(0.5f, SafeFinite(spacing, 4f));
            float lateral = Mathf.Max(0f, SafeFinite(lateralOffset, 0f));
            float hMin = Mathf.Max(MinScaleMultiplier, SafeFinite(heightScaleMin, 1f));
            float hMax = Mathf.Max(hMin, SafeFinite(heightScaleMax, hMin));

            var rng = new System.Random(seed);
            int sideCount = bothSides ? 2 : 1;
            int spawned = 0;

            for (float dist = 0f; dist <= length + 0.001f; dist += step)
            {
                float d = Mathf.Min(dist, length);
                float cx = sx + fwdX * d;
                float cz = sz + fwdZ * d;

                for (int side = 0; side < sideCount; side++)
                {
                    float sideSign = side == 0 ? 1f : -1f;
                    float px = cx + rightX * (lateral * sideSign);
                    float pz = cz + rightZ * (lateral * sideSign);

                    PlanetaryDriveAssetSpec spec = specs[rng.Next(specs.Count)];
                    float heightMul = hMin + (hMax - hMin) * (float)rng.NextDouble();
                    float yawJitter = ((float)rng.NextDouble() * 2f - 1f) * 18f;
                    float facingOffset = sideSign > 0f ? -90f : 90f;
                    float yaw = baseYaw + facingOffset + yawJitter;

                    if (keepClearPredicate != null && keepClearPredicate(px, pz))
                        continue;

                    float baseHeight = IsFinitePositive(spec.NominalHeightMeters) ? spec.NominalHeightMeters : 1f;
                    GameObject instance = SpawnFitted(
                        parent,
                        spec,
                        px,
                        pz,
                        sampleGroundY,
                        yaw,
                        baseHeight * heightMul,
                        embedMeters);

                    if (instance != null)
                        spawned++;
                }
            }

            return spawned;
        }

        /// <summary>
        /// Softly multiplies instance material <c>_BaseColor</c> / <c>_Color</c> RGB channels by
        /// <paramref name="tint"/> (preserving alpha) using a shared variant cache keyed by
        /// <c>(src.GetInstanceID(), tintKey, clampKey)</c> without mutating shared prefab materials.
        /// </summary>
        public static void TintInstanceMaterials(GameObject go, Color tint)
        {
            ApplyMaterialVariants(go, tint, -1f);
        }

        /// <summary>
        /// Clamps <c>_EmissionColor</c> peak RGB intensity to <paramref name="maxIntensity"/> using a
        /// shared variant cache keyed by <c>(src.GetInstanceID(), tintKey, clampKey)</c> without mutating
        /// shared prefab materials.
        /// </summary>
        public static void ClampEmission(GameObject go, float maxIntensity)
        {
            float maxVal = Mathf.Max(0f, SafeFinite(maxIntensity, 0f));
            ApplyMaterialVariants(go, null, maxVal);
        }

        private static void ApplyMaterialVariants(GameObject go, Color? requestedTint, float requestedClamp)
        {
            if (go == null)
                return;

            bool applyTint = requestedTint.HasValue;
            bool applyClamp = requestedClamp >= 0f && !float.IsNaN(requestedClamp) && !float.IsInfinity(requestedClamp);
            if (!applyTint && !applyClamp)
                return;

            Color tintVal = applyTint ? requestedTint.Value : Color.white;
            float clampVal = applyClamp ? Mathf.Max(0f, SafeFinite(requestedClamp, 0f)) : -1f;

            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null)
                    continue;

                Material[] shared = r.sharedMaterials;
                if (shared == null || shared.Length == 0)
                    continue;

                bool modified = false;
                Material[] replacement = null;

                for (int m = 0; m < shared.Length; m++)
                {
                    Material current = shared[m];
                    if (current == null)
                        continue;

                    Material rootSrc = current;
                    int effTintKey = 0;
                    Color effTint = Color.white;
                    int effClampKey = -1;
                    float effClamp = -1f;

                    if (s_variantOrigins.TryGetValue(Unity67IdCompat.LegacyInstanceId(current), out MaterialVariantOrigin origin) && origin.Source != null)
                    {
                        rootSrc = origin.Source;
                        effTintKey = origin.TintKey;
                        effTint = origin.Tint;
                        effClampKey = origin.ClampKey;
                        effClamp = origin.ClampValue;
                    }

                    if (applyTint)
                    {
                        bool hasBase = rootSrc.HasProperty(PropBaseColor);
                        bool hasColor = rootSrc.HasProperty(PropColor);
                        if (hasBase || hasColor)
                        {
                            effTint = effTintKey != 0 ? MultiplyRgbPreserveAlpha(effTint, tintVal) : tintVal;
                            effTintKey = QuantizeTintKey(effTint);
                        }
                    }

                    if (applyClamp && rootSrc.HasProperty(PropEmissionColor))
                    {
                        Color em = rootSrc.GetColor(PropEmissionColor);
                        float peak = Mathf.Max(em.r, Mathf.Max(em.g, em.b));
                        if (!float.IsNaN(peak) && !float.IsInfinity(peak) && peak > clampVal)
                        {
                            if (effClampKey < 0 || clampVal < effClamp)
                            {
                                effClamp = clampVal;
                                effClampKey = QuantizeClampKey(clampVal);
                            }
                        }
                    }

                    if (effTintKey == 0 && effClampKey < 0)
                        continue;

                    var key = new MaterialVariantKey(Unity67IdCompat.LegacyInstanceId(rootSrc), effTintKey, effClampKey);
                    Material variant = GetOrCreateVariantMaterial(rootSrc, key, effTint, effClamp);
                    if (variant == current)
                        continue;

                    if (replacement == null)
                        replacement = (Material[])shared.Clone();
                    replacement[m] = variant;
                    modified = true;
                }

                if (modified)
                    r.sharedMaterials = replacement;
            }
        }

        private static Material GetOrCreateVariantMaterial(Material rootSrc, MaterialVariantKey key, Color effTint, float effClamp)
        {
            if (s_variantMatCache.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            var inst = new Material(rootSrc)
            {
                name = rootSrc.name + "_DKInst",
                hideFlags = HideFlags.DontSave
            };

            if (key.TintKey != 0)
            {
                if (inst.HasProperty(PropBaseColor))
                {
                    Color orig = inst.GetColor(PropBaseColor);
                    inst.SetColor(PropBaseColor, MultiplyRgbPreserveAlpha(orig, effTint));
                }
                if (inst.HasProperty(PropColor))
                {
                    Color orig = inst.GetColor(PropColor);
                    inst.SetColor(PropColor, MultiplyRgbPreserveAlpha(orig, effTint));
                }
            }

            if (key.ClampKey >= 0 && inst.HasProperty(PropEmissionColor))
            {
                Color em = inst.GetColor(PropEmissionColor);
                float peak = Mathf.Max(em.r, Mathf.Max(em.g, em.b));
                if (!float.IsNaN(peak) && !float.IsInfinity(peak) && peak > effClamp)
                {
                    if (effClamp <= 0f)
                    {
                        inst.SetColor(PropEmissionColor, Color.black);
                        inst.DisableKeyword("_EMISSION");
                    }
                    else
                    {
                        float factor = effClamp / peak;
                        inst.SetColor(
                            PropEmissionColor,
                            new Color(em.r * factor, em.g * factor, em.b * factor, em.a));
                    }
                }
            }

            s_variantMatCache[key] = inst;
            s_variantOrigins[Unity67IdCompat.LegacyInstanceId(inst)] = new MaterialVariantOrigin(rootSrc, key.TintKey, key.ClampKey, effTint, effClamp);
            return inst;
        }

        private static int QuantizeTintKey(Color c)
        {
            unchecked
            {
                int r = Mathf.Clamp(Mathf.RoundToInt(SafeFinite(c.r, 1f) * 100f), 0, 1000);
                int g = Mathf.Clamp(Mathf.RoundToInt(SafeFinite(c.g, 1f) * 100f), 0, 1000);
                int b = Mathf.Clamp(Mathf.RoundToInt(SafeFinite(c.b, 1f) * 100f), 0, 1000);
                if (r == 100 && g == 100 && b == 100) return 0;
                uint h = 2166136261u;
                h = (h ^ (uint)r) * 16777619u;
                h = (h ^ (uint)g) * 16777619u;
                h = (h ^ (uint)b) * 16777619u;
                int key = (int)(h & 0x7FFFFFFFu);
                return key == 0 ? 1 : key;
            }
        }

        private static int QuantizeClampKey(float maxIntensity)
        {
            return Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(0f, SafeFinite(maxIntensity, 0f)) * 1000f), 0, 100000);
        }

        private static GameObject LoadPrefabCached(string resourcePath)
        {
            if (s_prefabCache.TryGetValue(resourcePath, out GameObject cached))
                return cached;

            if (s_missingPaths.Contains(resourcePath))
                return null;

            GameObject loaded = Resources.Load<GameObject>(resourcePath);
            if (loaded != null)
            {
                s_prefabCache[resourcePath] = loaded;
            }
            else
            {
                s_missingPaths.Add(resourcePath);
            }

            return loaded;
        }

        private static CachedPrefabBounds GetOrMeasureBounds(string resourcePath, GameObject instance)
        {
            if (s_boundsCache.TryGetValue(resourcePath, out CachedPrefabBounds cached))
                return cached;

            CachedPrefabBounds measured = MeasureLocalBounds(instance);
            s_boundsCache[resourcePath] = measured;
            return measured;
        }

        private static float MeasureWorldMinY(GameObject root)
        {
            bool hasBounds = false;
            float minY = 0f;
            float maxY = 0f;

            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || mf.sharedMesh == null)
                    continue;

                EncapsulateMeshBounds(mf.sharedMesh.bounds, mf.transform.localToWorldMatrix, ref hasBounds, ref minY, ref maxY);
            }

            if (!hasBounds)
            {
                SkinnedMeshRenderer[] skinned = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < skinned.Length; i++)
                {
                    SkinnedMeshRenderer smr = skinned[i];
                    if (smr == null || smr.sharedMesh == null)
                        continue;

                    EncapsulateMeshBounds(smr.sharedMesh.bounds, smr.transform.localToWorldMatrix, ref hasBounds, ref minY, ref maxY);
                }
            }

            return hasBounds ? SafeFinite(minY, float.NaN) : float.NaN;
        }

        private static CachedPrefabBounds MeasureLocalBounds(GameObject root)
        {
            bool hasBounds = false;
            float minY = 0f;
            float maxY = 0f;

            Matrix4x4 rootToLocal = root.transform.worldToLocalMatrix;

            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || mf.sharedMesh == null)
                    continue;

                EncapsulateMeshBounds(mf.sharedMesh.bounds, rootToLocal * mf.transform.localToWorldMatrix, ref hasBounds, ref minY, ref maxY);
            }

            if (!hasBounds)
            {
                SkinnedMeshRenderer[] skinned = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int i = 0; i < skinned.Length; i++)
                {
                    SkinnedMeshRenderer smr = skinned[i];
                    if (smr == null || smr.sharedMesh == null)
                        continue;

                    EncapsulateMeshBounds(smr.sharedMesh.bounds, rootToLocal * smr.transform.localToWorldMatrix, ref hasBounds, ref minY, ref maxY);
                }
            }

            if (!hasBounds)
            {
                return new CachedPrefabBounds
                {
                    Height = 1f,
                    MinLocalY = 0f
                };
            }

            float height = maxY - minY;
            if (!IsFinitePositive(height))
            {
                return new CachedPrefabBounds
                {
                    Height = 1f,
                    MinLocalY = 0f
                };
            }

            return new CachedPrefabBounds
            {
                Height = height,
                MinLocalY = SafeFinite(minY, 0f)
            };
        }

        private static void EncapsulateMeshBounds(
            Bounds meshBounds,
            Matrix4x4 toRootLocal,
            ref bool hasBounds,
            ref float minY,
            ref float maxY)
        {
            Vector3 c = meshBounds.center;
            Vector3 e = meshBounds.extents;

            for (int k = 0; k < 8; k++)
            {
                var corner = new Vector3(
                    c.x + ((k & 1) == 0 ? -e.x : e.x),
                    c.y + ((k & 2) == 0 ? -e.y : e.y),
                    c.z + ((k & 4) == 0 ? -e.z : e.z));
                Vector3 p = toRootLocal.MultiplyPoint3x4(corner);
                if (float.IsNaN(p.y) || float.IsInfinity(p.y))
                    continue;

                if (!hasBounds)
                {
                    minY = p.y;
                    maxY = p.y;
                    hasBounds = true;
                }
                else
                {
                    if (p.y < minY) minY = p.y;
                    if (p.y > maxY) maxY = p.y;
                }
            }
        }

        private static Color MultiplyRgbPreserveAlpha(Color orig, Color tint)
        {
            float r = SafeFinite(orig.r * tint.r, orig.r);
            float g = SafeFinite(orig.g * tint.g, orig.g);
            float b = SafeFinite(orig.b * tint.b, orig.b);
            return new Color(r, g, b, orig.a);
        }

        private static bool IsFinitePositive(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && value > 0f;
        }

        private static float SafeFinite(float value, float fallback)
        {
            return (float.IsNaN(value) || float.IsInfinity(value)) ? fallback : value;
        }

        private static readonly int PropBaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");

        /// <summary>
        /// Safety net for EnvironmentKit FBXs: if any renderer slot carries a missing/error/unsupported shader
        /// or an untextured default-white material, resolves the matching pre-wired URP/Lit material from
        /// Resources/Materials/EnvironmentKit/&lt;Phase&gt;/. Explicitly colored untextured materials
        /// (e.g. vm_willow_tree leaf/wood) and already-textured materials are never overwritten.
        /// </summary>
        public static void EnsureEnvironmentKitMaterialsHaveTextures(GameObject go, string resourcePath)
        {
            if (go == null || string.IsNullOrEmpty(resourcePath))
                return;

            string norm = resourcePath.Replace('\\', '/');
            const string marker = "Models/EnvironmentKit/";
            int idx = norm.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
                return;

            string rest = norm.Substring(idx + marker.Length);
            int slash = rest.IndexOf('/');
            if (slash <= 0 || slash >= rest.Length - 1)
                return;

            string phase = rest.Substring(0, slash);
            string stem = rest.Substring(slash + 1);
            int lastSlash = stem.LastIndexOf('/');
            if (lastSlash >= 0) stem = stem.Substring(lastSlash + 1);
            int dot = stem.LastIndexOf('.');
            if (dot > 0) stem = stem.Substring(0, dot);

            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0)
                return;

            Dictionary<string, Material> phaseMats = null;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                bool dirty = false;
                Material[] updated = null;
                for (int k = 0; k < mats.Length; k++)
                {
                    Material sm = mats[k];
                    bool missingShader = sm == null || sm.shader == null
                        || string.Equals(sm.shader.name, "Hidden/InternalErrorShader", StringComparison.Ordinal)
                        || !sm.shader.isSupported;
                    bool missingTex = !missingShader && IsUntexturedWhiteMaterial(sm);
                    if (!missingShader && !missingTex)
                        continue;

                    if (phaseMats == null)
                        phaseMats = GetPhaseEnvKitMaterials(phase);

                    Material replacement = TryResolveEnvKitMaterial(phaseMats, stem, sm);
                    if (replacement == null)
                        continue;

                    if (!dirty)
                    {
                        updated = new Material[mats.Length];
                        Array.Copy(mats, updated, mats.Length);
                        dirty = true;
                    }
                    updated[k] = replacement;
                }

                if (dirty && updated != null)
                    r.sharedMaterials = updated;
            }
        }

        private static Dictionary<string, Material> GetPhaseEnvKitMaterials(string phase)
        {
            if (s_envKitMatCache.TryGetValue(phase, out Dictionary<string, Material> cached))
                return cached;

            var map = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            Material[] loaded = Resources.LoadAll<Material>("Materials/EnvironmentKit/" + phase);
            if (loaded != null)
            {
                for (int i = 0; i < loaded.Length; i++)
                {
                    Material m = loaded[i];
                    if (m != null && !string.IsNullOrEmpty(m.name))
                        map[m.name] = m;
                }
            }
            s_envKitMatCache[phase] = map;
            return map;
        }

        private static Material TryResolveEnvKitMaterial(Dictionary<string, Material> phaseMats, string stem, Material originalMat)
        {
            if (phaseMats == null || phaseMats.Count == 0)
                return null;

            string origName = originalMat != null ? originalMat.name : string.Empty;
            if (!string.IsNullOrEmpty(origName))
            {
                int instIdx = origName.IndexOf(" (Instance)", StringComparison.Ordinal);
                if (instIdx >= 0) origName = origName.Substring(0, instIdx);
                int dkIdx = origName.IndexOf("_DKInst", StringComparison.Ordinal);
                if (dkIdx >= 0) origName = origName.Substring(0, dkIdx);
                origName = origName.Trim();

                if (phaseMats.TryGetValue(origName, out Material exactDirect) && exactDirect != null)
                    return exactDirect;

                string sanitized = SanitizeMatKey(origName);
                if (phaseMats.TryGetValue(stem + "__" + sanitized, out Material exactPrefixed) && exactPrefixed != null)
                    return exactPrefixed;
            }

            string prefix = stem + "__";
            Material singleCandidate = null;
            int matchCount = 0;
            foreach (KeyValuePair<string, Material> kv in phaseMats)
            {
                if (!kv.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                singleCandidate = kv.Value;
                matchCount++;
                if (matchCount > 1) break;
            }
            return matchCount == 1 ? singleCandidate : null;
        }

        private static bool IsUntexturedWhiteMaterial(Material sm)
        {
            if (sm == null) return false;
            Texture baseTex = sm.HasProperty(PropBaseMap) ? sm.GetTexture(PropBaseMap) : null;
            Texture mainTex = sm.HasProperty(PropMainTex) ? sm.GetTexture(PropMainTex) : null;
            if (baseTex != null || mainTex != null) return false;

            Color c = sm.HasProperty(PropBaseColor)
                ? sm.GetColor(PropBaseColor)
                : (sm.HasProperty(PropColor) ? sm.GetColor(PropColor) : Color.white);
            return c.r > 0.85f && c.g > 0.85f && c.b > 0.85f;
        }

        private static string SanitizeMatKey(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "mat";
            var chars = new char[raw.Length];
            int len = 0;
            bool lastUnderscore = false;
            for (int i = 0; i < raw.Length; i++)
            {
                char ch = raw[i];
                bool valid = (ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z')
                          || (ch >= '0' && ch <= '9') || ch == '.' || ch == '_' || ch == '-';
                if (valid)
                {
                    chars[len++] = ch;
                    lastUnderscore = false;
                }
                else if (!lastUnderscore)
                {
                    chars[len++] = '_';
                    lastUnderscore = true;
                }
            }
            return new string(chars, 0, len).Trim('.', '_');
        }

        private static float ClampFinite(float value, float min, float max, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                return fallback;
            if (value < min)
                return min;
            if (value > max)
                return max;
            return value;
        }
    }
}
