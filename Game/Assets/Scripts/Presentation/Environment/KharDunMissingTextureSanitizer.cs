using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Environment
{
    /// <summary>
    /// Saneador de texturas em runtime do Khar-Dûn (Cenário C "Cidade do Koor" e Cenário B). Roda UMA vez, depois que
    /// todos os construtores da cena (expansão 5×, paredões, água, props, cristais) terminaram: percorre os MeshRenderers
    /// ativos e, quando uma superfície grande e estática do cenário está sem material, com shader de erro (rosa), com o
    /// Lit/Standard padrão sem albedo, ou sem textura (_BaseMap/_MainTex), aplica o material texturizado da caverna:
    /// piso de pedra (cobblestone) para superfícies horizontais/lajes e estratos rochosos (tijolo de pedra) para
    /// superfícies verticais/blocos. Água, névoa, VFX, UI, personagens, cristais/emissores e materiais transparentes
    /// nunca são tocados. Também dá UV de projeção por mundo às malhas legíveis sem UV (senão a textura vira cor chapada).
    /// </summary>
    public static class KharDunMissingTextureSanitizer
    {
        public enum FixKind { None = 0, Floor = 1, Wall = 2 }

        /// <summary>Maior dimensão (m) mínima para considerar a superfície "grande" do cenário.</summary>
        public const float MinLargeExtentMeters = 1.5f;

        /// <summary>Metros por repetição da textura na projeção por mundo.</summary>
        public const float MetersPerTile = 4.0f;

        private static readonly string[] ExcludedNameTokens =
        {
            "water", "agua", "água", "poca", "poça", "pool", "puddle", "lake", "lago", "wetrock", "rim",
            "mist", "fog", "nevoa", "névoa", "vfx", "fx_", "_fx", "particle", "godray", "ray", "beam", "glow",
            "shadow", "sombra", "decal", "rune", "ui", "canvas", "hud", "marker", "ring", "anel",
            "crystal", "cristal", "lantern", "lanterna", "pedestal", "flame", "fire", "fogo", "ember", "brasa",
            "lava", "magma", "smoke", "fumaca", "hero", "player", "character", "monster", "monstro", "npc",
            "enemy", "inimigo", "weapon", "arma", "sword", "espada",
            "loot", "drop", "preview", "portrait", "sky", "cloud", "nuvem", "barrier", "barreira", "telegraph",
            "indicator", "cursor", "selection", "target", "aura", "shield", "escudo", "projectile"
        };

        /// <summary>
        /// Regra pura de classificação (testável em EditMode sem cena).
        /// </summary>
        public static FixKind Classify(
            string objectPathLower,
            bool materialIsNull,
            bool shaderIsErrorOrMissing,
            bool materialHasAlbedoTexture,
            bool materialIsTransparent,
            bool materialIsEmissive,
            Vector3 boundsSize,
            bool isMeshRenderer = true)
        {
            if (!isMeshRenderer) return FixKind.None;
            if (materialIsTransparent) return FixKind.None;

            bool untextured = materialIsNull || shaderIsErrorOrMissing || !materialHasAlbedoTexture;
            if (!untextured) return FixKind.None;

            // Emissores sem albedo costumam ser cristais/luzes de propósito; não viram pedra.
            if (materialIsEmissive && !materialIsNull && !shaderIsErrorOrMissing) return FixKind.None;

            if (!string.IsNullOrEmpty(objectPathLower))
            {
                string p = objectPathLower.ToLowerInvariant();
                for (int i = 0; i < ExcludedNameTokens.Length; i++)
                    if (p.Contains(ExcludedNameTokens[i])) return FixKind.None;
            }

            float maxExtent = Mathf.Max(boundsSize.x, Mathf.Max(boundsSize.y, boundsSize.z));
            if (maxExtent < MinLargeExtentMeters) return FixKind.None;

            float footprint = Mathf.Max(boundsSize.x, boundsSize.z);
            // Horizontal (piso, laje, plataforma): altura bem menor que a pegada.
            if (boundsSize.y <= 0.35f * footprint) return FixKind.Floor;
            return FixKind.Wall;
        }

        private static Material _floorMat;
        private static Material _wallMat;
        private static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();

        public static Material FloorMaterial
        {
            get
            {
                if (_floorMat == null)
                    _floorMat = BuildLit("Mat_KoorSanitizer_StoneFloor",
                        "Textures/KharDun/khardun_cavern_floor_stone_albedo",
                        "Textures/KharDun/khardun_cavern_floor_stone_normal",
                        new Color(0.84f, 0.86f, 0.92f, 1f));
                return _floorMat;
            }
        }

        public static Material WallMaterial
        {
            get
            {
                if (_wallMat == null)
                    _wallMat = BuildLit("Mat_KoorSanitizer_WallStrata",
                        KharDunCavernEnclosureController.WallStrataAlbedoResource,
                        KharDunCavernEnclosureController.WallStrataNormalResource,
                        new Color(0.88f, 0.80f, 0.96f, 1f));
                return _wallMat;
            }
        }

        private static Material BuildLit(string name, string albedoPath, string normalPath, Color tint)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (sh == null) return null;
            var mat = new Material(sh) { name = name, enableInstancing = true };
            var alb = Resources.Load<Texture2D>(albedoPath);
            var nrm = Resources.Load<Texture2D>(normalPath);
            if (alb != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alb);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", alb);
            }
            if (nrm != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", nrm);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.34f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.08f);
            return mat;
        }

        private static bool HasAlbedo(Material m)
        {
            if (m == null) return false;
            if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) return true;
            if (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null) return true;
            return false;
        }

        private static bool IsErrorShader(Material m)
        {
            if (m == null || m.shader == null) return true;
            string n = m.shader.name ?? string.Empty;
            return n.Contains("InternalErrorShader") || n.Contains("Hidden/InternalError");
        }

        private static bool IsTransparent(Material m)
        {
            if (m == null) return false;
            if (m.renderQueue >= 2450) return true;
            if (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f) return true;
            string tag = m.GetTag("RenderType", false, string.Empty);
            if (tag == "Transparent" || tag == "TransparentCutout") return true;
            string sn = m.shader != null ? m.shader.name : string.Empty;
            return sn.Contains("Particle") || sn.Contains("Unlit") || sn.Contains("VFX") || sn.Contains("Water")
                   || sn.Contains("Mist") || sn.Contains("Sprite");
        }

        private static bool IsEmissive(Material m)
        {
            if (m == null) return false;
            if (m.IsKeywordEnabled("_EMISSION")) return true;
            if (m.HasProperty("_EmissionMap") && m.GetTexture("_EmissionMap") != null) return true;
            return false;
        }

        private static string PathOf(Transform t)
        {
            var sb = new System.Text.StringBuilder(t.name);
            var p = t.parent;
            int depth = 0;
            while (p != null && depth < 8)
            {
                sb.Insert(0, '/').Insert(0, p.name);
                p = p.parent;
                depth++;
            }
            return sb.ToString();
        }

        /// <summary>Percorre a cena e corrige superfícies sem textura. Retorna quantos renderers foram corrigidos.</summary>
        public static int RunOnce()
        {
            int fixedCount = 0, scanned = 0;
            var renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var fixedMeshes = new HashSet<int>();
            for (int i = 0; i < renderers.Length; i++)
            {
                var mr = renderers[i];
                if (mr == null || !mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                if (mr.GetComponentInParent<Animator>() != null) continue;
                if (mr.GetComponentInParent<Canvas>() != null) continue;
                scanned++;

                var mats = mr.sharedMaterials;
                bool anyBad = false;
                bool allNull = mats == null || mats.Length == 0;
                if (!allNull)
                {
                    for (int m = 0; m < mats.Length; m++)
                    {
                        var sm = mats[m];
                        if (sm == null) { anyBad = true; continue; }
                        if (IsTransparent(sm)) { anyBad = false; break; }
                        // Slot de cristal (facetas) num prop: não é superfície de cenário.
                        string smn = (sm.name ?? string.Empty).ToLowerInvariant();
                        if (smn.Contains("chalcedony") || smn.Contains("crystal") || smn.Contains("cristal") || smn.Contains("facet")) { anyBad = false; break; }
                        if (IsErrorShader(sm)) { anyBad = true; continue; }
                        if (!HasAlbedo(sm) && !IsEmissive(sm)) anyBad = true;
                    }
                }
                else anyBad = true;
                if (!anyBad) continue;

                Material probe = null;
                if (mats != null) for (int m = 0; m < mats.Length; m++) if (mats[m] != null) { probe = mats[m]; break; }

                var kind = Classify(
                    PathOf(mr.transform),
                    probe == null,
                    probe != null && IsErrorShader(probe),
                    probe != null && HasAlbedo(probe),
                    probe != null && IsTransparent(probe),
                    probe != null && IsEmissive(probe),
                    mr.bounds.size);
                if (kind == FixKind.None) continue;

                var replacement = kind == FixKind.Floor ? FloorMaterial : WallMaterial;
                if (replacement == null) continue;

                int slots = mats != null && mats.Length > 0 ? mats.Length : 1;
                var outMats = new Material[slots];
                for (int m = 0; m < slots; m++) outMats[m] = replacement;
                mr.sharedMaterials = outMats;

                var mf = mr.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    EnsureProjectedUvs(mf, fixedMeshes);
                    ApplyTiling(mr, mf.sharedMesh);
                }
                fixedCount++;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Debug.Log($"[KoorTexFix] {kind}: {PathOf(mr.transform)} (mat={(probe != null ? probe.name : "null")}, shader={(probe != null && probe.shader != null ? probe.shader.name : "-")}, size={mr.bounds.size})");
#endif
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log($"[KoorTexFix] saneador de texturas: {fixedCount} superfície(s) sem textura corrigida(s) de {scanned} MeshRenderers.");
#endif
            return fixedCount;
        }

        /// <summary>Malha legível sem UV recebe projeção por mundo (eixos dominantes), senão a textura sai chapada.</summary>
        private static void EnsureProjectedUvs(MeshFilter mf, HashSet<int> done)
        {
            var mesh = mf.sharedMesh;
            if (mesh == null || !mesh.isReadable) return;
            if (mesh.uv != null && mesh.uv.Length == mesh.vertexCount && mesh.vertexCount > 0) return;
            if (!done.Add(Unity67IdCompat.LegacyInstanceId(mesh))) return;
            var verts = mesh.vertices;
            var norms = mesh.normals;
            var uvs = new Vector2[verts.Length];
            var l2w = mf.transform.localToWorldMatrix;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 w = l2w.MultiplyPoint3x4(verts[i]);
                Vector3 n = norms != null && norms.Length == verts.Length ? l2w.MultiplyVector(norms[i]) : Vector3.up;
                float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
                if (ay >= ax && ay >= az) uvs[i] = new Vector2(w.x, w.z) / MetersPerTile;
                else if (ax >= az) uvs[i] = new Vector2(w.z, w.y) / MetersPerTile;
                else uvs[i] = new Vector2(w.x, w.y) / MetersPerTile;
            }
            mesh.uv = uvs;
        }

        /// <summary>
        /// Malhas com UV 0..1 (quads/planos/cubos padrão) recebem escala de textura proporcional ao tamanho, para a
        /// textura não esticar. Malhas com UV já em espaço de mundo (faixa de UV grande) ficam como estão.
        /// </summary>
        private static void ApplyTiling(MeshRenderer mr, Mesh mesh)
        {
            if (mesh == null || !mesh.isReadable) return;
            var uv = mesh.uv;
            if (uv == null || uv.Length == 0) return;
            Vector2 mn = uv[0], mx = uv[0];
            for (int i = 1; i < uv.Length; i++) { mn = Vector2.Min(mn, uv[i]); mx = Vector2.Max(mx, uv[i]); }
            float span = Mathf.Max(mx.x - mn.x, mx.y - mn.y);
            if (span > 1.5f) return; // já tileado
            Vector3 s = mr.bounds.size;
            float su = Mathf.Max(1f, Mathf.Max(s.x, s.z) / MetersPerTile);
            float sv = Mathf.Max(1f, (s.y > 0.35f * Mathf.Max(s.x, s.z) ? s.y : Mathf.Min(s.x, s.z)) / MetersPerTile);
            mr.GetPropertyBlock(Block);
            var st = new Vector4(su, sv, 0f, 0f);
            Block.SetVector("_BaseMap_ST", st);
            Block.SetVector("_MainTex_ST", st);
            mr.SetPropertyBlock(Block);
        }
    }
}
