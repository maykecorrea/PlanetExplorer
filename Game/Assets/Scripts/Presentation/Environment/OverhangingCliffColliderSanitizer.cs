using System.Collections.Generic;
using PlanetDiscover.Core.Navigation;
using UnityEngine;

namespace PlanetDiscover.Presentation.Environment
{
    /// <summary>
    /// Ajusta em runtime os colisores <c>PD_SolidCollider</c> de falésias com beiral pronunciado e da
    /// moldura da caverna em <c>KharDun_Phase1_BiomeEnvironments/Biome_PhysicalColliders</c>,
    /// substituindo a caixa inteira de altura/base cheias pelas sub-caixas da base real calculadas por
    /// <see cref="OverhangingCliffFootprintRules"/>.
    /// Opera exclusivamente via <c>Mesh.bounds</c>, sem exigir permissão de leitura da malha.
    /// </summary>
    public static class OverhangingCliffColliderSanitizer
    {
        private const string BiomeRootObjectName = "KharDun_Phase1_BiomeEnvironments";
        private const string PhysicalCollidersRootName = "Biome_PhysicalColliders";

        /// <summary>
        /// Marcador idempotente anexado aos objetos <c>PD_SolidCollider</c> já recortados.
        /// </summary>
        private sealed class CliffFootprintSanitizedMarker : MonoBehaviour
        {
        }

        /// <summary>
        /// Percorre <c>Biome_PhysicalColliders</c> sob <paramref name="biomeRoot"/> (ou localiza
        /// <c>KharDun_Phase1_BiomeEnvironments</c> na cena ativa) e substitui caixas cheias de falésias
        /// com overhang por sub-caixas alinhadas ao yaw da base real.
        /// Deve ser executado logo após <c>KharDunPhase1BiomeEnvironmentBuilder.EnsureBuiltForCurrentScene</c>
        /// e antes de <c>RefreshPropNavigationBlocks()</c>.
        /// </summary>
        public static int SanitizeForCenarioA(Transform biomeRoot = null)
        {
            if (biomeRoot == null)
            {
                GameObject go = GameObject.Find(BiomeRootObjectName);
                if (go == null) return 0;
                biomeRoot = go.transform;
            }

            Transform collidersRoot = biomeRoot.Find(PhysicalCollidersRootName);
            if (collidersRoot == null) return 0;

            int sanitizedCount = 0;
            var childNodeNames = new List<string>(8);

            for (int i = 0; i < collidersRoot.childCount; i++)
            {
                Transform child = collidersRoot.GetChild(i);
                if (child == null) continue;
                if (child.GetComponent<CliffFootprintSanitizedMarker>() != null) continue;

                ColliderVisualRootLink link = child.GetComponent<ColliderVisualRootLink>();
                if (link == null || link.VisualRoot == null) continue;

                MeshFilter[] filters = link.VisualRoot.GetComponentsInChildren<MeshFilter>(false);
                childNodeNames.Clear();
                for (int f = 0; f < filters.Length; f++)
                {
                    MeshFilter mf = filters[f];
                    if (mf == null || mf.gameObject == null) continue;
                    string nodeName = mf.gameObject.name;
                    if (!string.IsNullOrEmpty(nodeName))
                        childNodeNames.Add(nodeName);
                }

                OverhangingCliffProfile profile = OverhangingCliffFootprintRules.ResolveProfile(
                    link.VisualRoot.name,
                    childNodeNames);
                if (profile == OverhangingCliffProfile.None) continue;

                BoxCollider[] existing = child.GetComponents<BoxCollider>();
                if (existing.Length != 1) continue;

                BoxCollider oldBox = existing[0];
                if (oldBox == null || oldBox.isTrigger) continue;

                if (!TryComputeYawLocalBounds(link.VisualRoot, filters, child.eulerAngles.y, out Bounds lb, out Vector3 origin))
                    continue;

                LocalColliderBoxSpec[] subBoxes = OverhangingCliffFootprintRules.ComputeLocalSubBoxes(
                    profile,
                    lb.min.x, lb.min.y, lb.min.z,
                    lb.size.x, lb.size.y, lb.size.z);
                if (subBoxes == null || subBoxes.Length == 0) continue;

                // Mantém rotação, escala unitária, layer (WorldObstacle), nome (PD_SolidCollider) e vínculo visual intactos.
                if ((child.position - origin).sqrMagnitude > 1e-8f)
                    child.position = origin;
                if (child.localScale != Vector3.one)
                    child.localScale = Vector3.one;

                // Desabilita imediatamente antes de destruir para que Physics.SyncTransforms() abaixo
                // e RefreshPropNavigationBlocks() no mesmo frame ignorem a caixa antiga gigante.
                oldBox.enabled = false;
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(oldBox);
                else
                    UnityEngine.Object.DestroyImmediate(oldBox);

                for (int b = 0; b < subBoxes.Length; b++)
                {
                    float stripMinFracY = OverhangingCliffFootprintRules.GetStripMinFracY(profile, b);
                    LocalColliderBoxSpec spec = OverhangingCliffFootprintRules.ApplyStripBaseElevation(subBoxes[b], stripMinFracY);
                    BoxCollider box = child.gameObject.AddComponent<BoxCollider>();
                    box.isTrigger = false;
                    box.center = new Vector3(spec.CenterX, spec.CenterY, spec.CenterZ);
                    box.size = new Vector3(spec.SizeX, spec.SizeY, spec.SizeZ);
                }

                child.gameObject.AddComponent<CliffFootprintSanitizedMarker>();
                sanitizedCount++;
            }

            if (sanitizedCount > 0)
            {
                Physics.SyncTransforms();
                Debug.Log($"[KharDunBiome] Colliders de falésia ajustados à base real: {sanitizedCount}");
            }

            return sanitizedCount;
        }

        private static bool TryComputeYawLocalBounds(
            Transform visualRoot,
            MeshFilter[] filters,
            float yawDeg,
            out Bounds localBounds,
            out Vector3 origin)
        {
            localBounds = default;
            origin = Vector3.zero;
            if (visualRoot == null || filters == null) return false;

            origin = visualRoot.position;
            if (!IsFinite(origin)) return false;

            float safeYaw = IsFinite(yawDeg) ? yawDeg : 0f;
            Quaternion invYaw = Quaternion.Inverse(Quaternion.Euler(0f, safeYaw, 0f));

            bool any = false;
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;

                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                if (mr != null && !mr.enabled) continue;
                if (SolidWorldPropColliders.IsStaticBatchedMesh(mf, mr)) continue;

                Bounds mb = mf.sharedMesh.bounds;
                if (!IsFinite(mb)) continue;

                Matrix4x4 l2w = mf.transform.localToWorldMatrix;
                for (int ix = -1; ix <= 1; ix += 2)
                for (int iy = -1; iy <= 1; iy += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3(ix, iy, iz));
                    Vector3 worldPt = l2w.MultiplyPoint3x4(corner);
                    if (!IsFinite(worldPt)) continue;

                    Vector3 localPt = invYaw * (worldPt - origin);
                    if (!IsFinite(localPt)) continue;

                    if (!any)
                    {
                        localBounds = new Bounds(localPt, Vector3.zero);
                        any = true;
                    }
                    else
                    {
                        localBounds.Encapsulate(localPt);
                    }
                }
            }

            return any && IsFinite(localBounds) && localBounds.size.sqrMagnitude > 1e-5f;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool IsFinite(Vector3 value) => IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);

        private static bool IsFinite(Bounds bounds) => IsFinite(bounds.center) && IsFinite(bounds.extents);
    }
}
