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

        /// <summary>
        /// Clears cached Resources prefabs, measured native bounds, and missing-asset tracking.
        /// </summary>
        public static void ClearCache()
        {
            s_prefabCache.Clear();
            s_boundsCache.Clear();
            s_missingPaths.Clear();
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
            float groundY = sampleGroundY != null ? SafeFinite(sampleGroundY(safeX, safeZ), 0f) : 0f;
            float groundedY = groundY - safeEmbed - bounds.MinLocalY * scale;

            go.transform.localScale = Vector3.one * scale;
            go.transform.rotation = Quaternion.Euler(
                SafeFinite(pitchDeg, 0f),
                SafeFinite(yawDeg, 0f),
                SafeFinite(rollDeg, 0f));
            go.transform.position = new Vector3(safeX, groundedY, safeZ);

            if (tint.HasValue)
                TintInstanceMaterials(go, tint.Value);

            if (emissiveClamp >= 0f && !float.IsNaN(emissiveClamp) && !float.IsInfinity(emissiveClamp))
                ClampEmission(go, emissiveClamp);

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

        /// <summary>
        /// Deterministically scatters up to <paramref name="count"/> DriveKit instances in a ring annulus
        /// around (<paramref name="centerX"/>, <paramref name="centerZ"/>), skipping any point where
        /// <paramref name="keepClearPredicate"/> returns true.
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
            Color? tint = null)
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

            float rMinSq = rMin * rMin;
            float rMaxSq = rMax * rMax;

            var rng = new System.Random(seed);
            int spawned = 0;
            int maxAttempts = count > int.MaxValue / 4 ? count : count * 4;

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
                    tint);

                if (instance != null)
                    spawned++;
            }

            return spawned;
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
        /// <paramref name="tint"/> (preserving alpha) without ever mutating shared prefab materials.
        /// Safe in both EditMode and PlayMode.
        /// </summary>
        public static void TintInstanceMaterials(GameObject go, Color tint)
        {
            if (go == null)
                return;

            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            Dictionary<Material, Material> cloned = null;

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
                    Material src = shared[m];
                    if (src == null)
                        continue;

                    bool hasBase = src.HasProperty(PropBaseColor);
                    bool hasColor = src.HasProperty(PropColor);
                    if (!hasBase && !hasColor)
                        continue;

                    if (cloned == null)
                        cloned = new Dictionary<Material, Material>();
                    if (replacement == null)
                        replacement = (Material[])shared.Clone();

                    Material inst = GetOrCloneMaterial(src, cloned);
                    if (hasBase)
                    {
                        Color orig = inst.GetColor(PropBaseColor);
                        inst.SetColor(PropBaseColor, MultiplyRgbPreserveAlpha(orig, tint));
                    }
                    if (hasColor)
                    {
                        Color orig = inst.GetColor(PropColor);
                        inst.SetColor(PropColor, MultiplyRgbPreserveAlpha(orig, tint));
                    }

                    replacement[m] = inst;
                    modified = true;
                }

                if (modified)
                    r.sharedMaterials = replacement;
            }
        }

        /// <summary>
        /// Clamps <c>_EmissionColor</c> peak RGB intensity to <paramref name="maxIntensity"/> on any
        /// emissive instance material without mutating shared prefab materials.
        /// Safe in both EditMode and PlayMode.
        /// </summary>
        public static void ClampEmission(GameObject go, float maxIntensity)
        {
            if (go == null)
                return;

            float maxVal = Mathf.Max(0f, SafeFinite(maxIntensity, 0f));
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            Dictionary<Material, Material> cloned = null;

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
                    Material src = shared[m];
                    if (src == null || !src.HasProperty(PropEmissionColor))
                        continue;

                    Color em = src.GetColor(PropEmissionColor);
                    float peak = Mathf.Max(em.r, Mathf.Max(em.g, em.b));
                    if (float.IsNaN(peak) || float.IsInfinity(peak))
                        continue;
                    if (peak <= maxVal)
                        continue;

                    if (cloned == null)
                        cloned = new Dictionary<Material, Material>();
                    if (replacement == null)
                        replacement = (Material[])shared.Clone();

                    Material inst = GetOrCloneMaterial(src, cloned);
                    if (maxVal <= 0f)
                    {
                        inst.SetColor(PropEmissionColor, Color.black);
                        inst.DisableKeyword("_EMISSION");
                    }
                    else
                    {
                        float factor = maxVal / peak;
                        inst.SetColor(
                            PropEmissionColor,
                            new Color(em.r * factor, em.g * factor, em.b * factor, em.a));
                    }

                    replacement[m] = inst;
                    modified = true;
                }

                if (modified)
                    r.sharedMaterials = replacement;
            }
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

        private static Material GetOrCloneMaterial(Material src, Dictionary<Material, Material> cloned)
        {
            if (cloned.TryGetValue(src, out Material existing))
                return existing;

            var inst = new Material(src)
            {
                name = src.name + "_DKInst"
            };
            cloned[src] = inst;
            return inst;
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
