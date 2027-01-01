using UnityEngine;

namespace PlanetDiscover.Presentation.Mounts
{
    /// <summary>
    /// Shared bounds measurement helper for mount prefabs.
    /// Unity stores SkinnedMeshRenderer.localBounds in rootBone local space when rootBone is set
    /// (not smr.transform local space), which matters for FBX rigs authored with bakeAxisConversion: 0.
    /// </summary>
    public static class MountBoundsUtility
    {
        public static Matrix4x4 ResolveSkinnedBoundsMatrix(SkinnedMeshRenderer smr)
        {
            if (smr == null)
            {
                return Matrix4x4.identity;
            }

            Transform boundsSpace = smr.rootBone != null ? smr.rootBone : smr.transform;
            return boundsSpace.localToWorldMatrix;
        }

        public static bool TryMeasureBoundsInSpace(GameObject modelGo, Transform targetSpace, out Bounds result)
        {
            return TryMeasureBoundsInSpace(
                modelGo,
                targetSpace,
                out result,
                out _,
                out _,
                out _);
        }

        public static bool TryMeasureBoundsInSpace(
            GameObject modelGo,
            Transform targetSpace,
            out Bounds result,
            out Vector3 leftmostPoint,
            out Vector3 rightmostPoint,
            out bool hasLateralPoints)
        {
            result = default;
            leftmostPoint = Vector3.zero;
            rightmostPoint = Vector3.zero;
            hasLateralPoints = false;

            if (modelGo == null || targetSpace == null)
            {
                return false;
            }

            Matrix4x4 targetInv = targetSpace.worldToLocalMatrix;
            bool hasBounds = false;
            Vector3 min = Vector3.zero;
            Vector3 max = Vector3.zero;
            Vector3 leftmost = Vector3.zero;
            Vector3 rightmost = Vector3.zero;

            MeshFilter[] meshFilters = modelGo.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                MeshFilter mf = meshFilters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Renderer mr = mf.GetComponent<Renderer>();
                if (mr == null || !mr.enabled) continue;
                AccumulateBounds(
                    targetInv * mf.transform.localToWorldMatrix,
                    mf.sharedMesh.bounds,
                    ref hasBounds,
                    ref min,
                    ref max,
                    ref leftmost,
                    ref rightmost);
            }

            SkinnedMeshRenderer[] skinned = modelGo.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinned.Length; i++)
            {
                SkinnedMeshRenderer smr = skinned[i];
                if (smr == null || !smr.enabled || smr.sharedMesh == null) continue;
                AccumulateBounds(
                    targetInv * ResolveSkinnedBoundsMatrix(smr),
                    smr.localBounds,
                    ref hasBounds,
                    ref min,
                    ref max,
                    ref leftmost,
                    ref rightmost);
            }

            if (!hasBounds)
            {
                return false;
            }

            result = new Bounds((min + max) * 0.5f, max - min);
            leftmostPoint = leftmost;
            rightmostPoint = rightmost;
            hasLateralPoints = true;
            return true;
        }

        public static bool TryMeasureMinYInSpace(GameObject modelGo, Transform targetSpace, out float minY)
        {
            minY = 0f;
            if (modelGo == null || targetSpace == null)
            {
                return false;
            }

            Matrix4x4 targetInv = targetSpace.worldToLocalMatrix;
            bool hasBounds = false;
            float lowestY = float.PositiveInfinity;

            MeshFilter[] meshFilters = modelGo.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                MeshFilter mf = meshFilters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Renderer mr = mf.GetComponent<Renderer>();
                if (mr == null || !mr.enabled) continue;
                AccumulateMinY(targetInv * mf.transform.localToWorldMatrix, mf.sharedMesh.bounds, ref hasBounds, ref lowestY);
            }

            SkinnedMeshRenderer[] skinned = modelGo.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinned.Length; i++)
            {
                SkinnedMeshRenderer smr = skinned[i];
                if (smr == null || !smr.enabled || smr.sharedMesh == null) continue;
                AccumulateMinY(targetInv * ResolveSkinnedBoundsMatrix(smr), smr.localBounds, ref hasBounds, ref lowestY);
            }

            if (!hasBounds)
            {
                return false;
            }

            minY = lowestY;
            return true;
        }

        private static void AccumulateBounds(
            Matrix4x4 toTarget,
            Bounds bounds,
            ref bool hasBounds,
            ref Vector3 min,
            ref Vector3 max,
            ref Vector3 leftmost,
            ref Vector3 rightmost)
        {
            Vector3 c = bounds.center;
            Vector3 e = bounds.extents;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 p = toTarget.MultiplyPoint3x4(new Vector3(c.x + e.x * sx, c.y + e.y * sy, c.z + e.z * sz));
                        if (!hasBounds)
                        {
                            min = p;
                            max = p;
                            leftmost = p;
                            rightmost = p;
                            hasBounds = true;
                        }
                        else
                        {
                            min = Vector3.Min(min, p);
                            max = Vector3.Max(max, p);
                            if (p.x < leftmost.x)
                            {
                                leftmost = p;
                            }

                            if (p.x > rightmost.x)
                            {
                                rightmost = p;
                            }
                        }
                    }
                }
            }
        }

        private static void AccumulateMinY(Matrix4x4 toTarget, Bounds bounds, ref bool hasBounds, ref float minY)
        {
            Vector3 c = bounds.center;
            Vector3 e = bounds.extents;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 corner = new Vector3(c.x + e.x * sx, c.y + e.y * sy, c.z + e.z * sz);
                        float y = toTarget.MultiplyPoint3x4(corner).y;
                        if (y < minY)
                        {
                            minY = y;
                            hasBounds = true;
                        }
                    }
                }
            }
        }
    }
}
