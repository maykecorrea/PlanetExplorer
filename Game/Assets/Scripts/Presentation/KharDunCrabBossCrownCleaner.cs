using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Remove o "cacho" de espadas/cristais verdes no alto do casco do Colosso, que acabava
    /// com a silhueta (Mayke t527u). Prioriza leitura: casco, pinças e pernas ficam; no máximo
    /// um par de lâminas baixas e discretas pode restar se não passar do corte.
    /// </summary>
    public static class KharDunCrabBossCrownCleaner
    {
        public static void Apply(GameObject bossRoot)
        {
            if (bossRoot == null) return;
            HideNamedCrownParts(bossRoot.transform);
            var skins = bossRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skins.Length; i++)
                TrimCrownFromSkinned(skins[i]);
            var filters = bossRoot.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
                TrimCrownFromFilter(filters[i]);
        }

        static void HideNamedCrownParts(Transform root)
        {
            var all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                var t = all[i];
                if (t == null || t == root) continue;
                string n = t.name ?? "";
                if (LooksLikeCrownName(n))
                    t.gameObject.SetActive(false);
            }
        }

        static bool LooksLikeCrownName(string n)
        {
            string s = n.ToLowerInvariant();
            return s.Contains("sword") || s.Contains("espada") || s.Contains("blade")
                   || s.Contains("spike") || s.Contains("crown") || s.Contains("cristal")
                   || (s.Contains("crystal") && (s.Contains("back") || s.Contains("head") || s.Contains("spine")));
        }

        static void TrimCrownFromSkinned(SkinnedMeshRenderer smr)
        {
            if (smr == null || smr.sharedMesh == null || !smr.sharedMesh.isReadable) return;
            var src = smr.sharedMesh;
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            var local = baked.vertices;
            if (local == null || local.Length == 0) { Object.Destroy(baked); return; }

            var keep = MarkKeepVertices(local);
            int removed = 0;
            for (int i = 0; i < keep.Length; i++) if (!keep[i]) removed++;
            if (removed < 8) { Object.Destroy(baked); return; }

            var dst = Object.Instantiate(src);
            dst.name = src.name + "_NoCrown";
            var bind = src.vertices;
            if (bind != null && bind.Length == keep.Length)
            {
                // Recolhe os vértices da coroa no bind pose, puxando-os para o casco (não some o skinning).
                CollapseRejected(bind, keep);
                dst.vertices = bind;
                dst.RecalculateBounds();
                smr.sharedMesh = dst;
            }
            Object.Destroy(baked);
        }

        static void TrimCrownFromFilter(MeshFilter mf)
        {
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return;
            var src = mf.sharedMesh;
            var verts = src.vertices;
            if (verts == null || verts.Length == 0) return;
            var keep = MarkKeepVertices(verts);
            int removed = 0;
            for (int i = 0; i < keep.Length; i++) if (!keep[i]) removed++;
            if (removed < 8) return;
            var dst = Object.Instantiate(src);
            dst.name = src.name + "_NoCrown";
            CollapseRejected(verts, keep);
            dst.vertices = verts;
            dst.RecalculateBounds();
            mf.sharedMesh = dst;
        }

        static void CollapseRejected(Vector3[] verts, bool[] keep)
        {
            // Puxa o cacho para o ponto mais alto que ainda é "casco", em vez de apagar índices
            // (preserva bone weights / submeshes).
            Vector3 fallback = Vector3.zero;
            int kept = 0;
            float maxKeepY = float.NegativeInfinity;
            for (int i = 0; i < verts.Length; i++)
            {
                if (!keep[i]) continue;
                kept++;
                fallback += verts[i];
                if (verts[i].y > maxKeepY) maxKeepY = verts[i].y;
            }
            if (kept == 0) return;
            fallback /= kept;
            fallback.y = maxKeepY;
            for (int i = 0; i < verts.Length; i++)
            {
                if (keep[i]) continue;
                var v = verts[i];
                v.y = maxKeepY;
                float hx = v.x, hz = v.z;
                float r = Mathf.Sqrt(hx * hx + hz * hz);
                if (r > 0.001f)
                {
                    float shrink = 0.45f;
                    v.x *= shrink;
                    v.z *= shrink;
                }
                verts[i] = v;
            }
        }

        /// <summary>
        /// A coroa é o cacho alto e central (Y elevado, raio horizontal pequeno).
        /// Pinças ficam à frente e mais abertas no XZ; pernas são baixas.
        /// </summary>
        static bool[] MarkKeepVertices(Vector3[] verts)
        {
            var keep = new bool[verts.Length];
            float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
            float maxR = 0f;
            for (int i = 0; i < verts.Length; i++)
            {
                var v = verts[i];
                if (v.y < minY) minY = v.y;
                if (v.y > maxY) maxY = v.y;
                float r = Mathf.Sqrt(v.x * v.x + v.z * v.z);
                if (r > maxR) maxR = r;
            }
            float height = Mathf.Max(0.01f, maxY - minY);
            float yCut = minY + height * 0.72f;      // terço superior
            float rCut = Mathf.Max(0.12f, maxR * 0.38f); // cacho central, não as pinças abertas
            float zFront = maxR * 0.55f;             // pinças à frente (Z local típico)
            for (int i = 0; i < verts.Length; i++)
            {
                var v = verts[i];
                float r = Mathf.Sqrt(v.x * v.x + v.z * v.z);
                bool crown = v.y >= yCut && r <= rCut && v.z < zFront;
                keep[i] = !crown;
            }
            return keep;
        }
    }
}
