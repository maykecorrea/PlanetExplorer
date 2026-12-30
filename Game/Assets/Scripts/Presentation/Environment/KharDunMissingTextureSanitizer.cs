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

        private const string CavernWallShaderName = "PlanetDiscover/KharDun/CavernWallAAA";
        private const string CavernWallShaderResource = "Shaders/Environment/PD_KharDunCavernWallAAA";
        private const string CavernFloorShaderName = "PlanetDiscover/KharDun/CavernFloorAAA";
        private const string CavernFloorShaderResource = "Shaders/Environment/PD_KharDunCavernFloorAAA";

        private static readonly string[] ProtectedSlotTokens =
        {
            "chalcedony", "crystal", "cristal", "cristal_destino", "facet",
            "glow", "water", "agua", "água", "puddle", "pool",
            "barrier", "barreira", "forcefield", "flame", "ember", "lantern"
        };

        private static Material _floorMat;
        private static Material _wallMat;
        private static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();

        public static Material FloorMaterial
        {
            get
            {
                if (_floorMat == null)
                    _floorMat = BuildFloorMaterial();
                return _floorMat;
            }
        }

        public static Material WallMaterial
        {
            get
            {
                if (_wallMat == null)
                    _wallMat = BuildWallMaterial();
                return _wallMat;
            }
        }

        private static Material BuildFloorMaterial()
        {
            Shader custom = Resources.Load<Shader>(CavernFloorShaderResource) ?? Shader.Find(CavernFloorShaderName);
            Shader sh = custom ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (sh == null) return null;

            var mat = new Material(sh) { name = "Mat_KoorSanitizer_StoneFloor", enableInstancing = true };
            var alb = Resources.Load<Texture2D>("Textures/KharDun/khardun_cavern_floor_stone_albedo");
            var nrm = Resources.Load<Texture2D>("Textures/KharDun/khardun_cavern_floor_stone_normal");
            var strataAlb = Resources.Load<Texture2D>(KharDunCavernEnclosureController.WallStrataAlbedoResource);
            var strataNrm = Resources.Load<Texture2D>(KharDunCavernEnclosureController.WallStrataNormalResource);
            var primaryAlb = alb != null ? alb : strataAlb;
            var secondaryAlb = strataAlb != null ? strataAlb : alb;
            var primaryNrm = nrm != null ? nrm : strataNrm;
            var secondaryNrm = strataNrm != null ? strataNrm : nrm;

            if (primaryAlb != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", primaryAlb);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", primaryAlb);
                if (mat.HasProperty("_DryStoneMap")) mat.SetTexture("_DryStoneMap", primaryAlb);
                if (mat.HasProperty("_WetMossMap")) mat.SetTexture("_WetMossMap", primaryAlb);
            }
            if (secondaryAlb != null)
            {
                if (mat.HasProperty("_RubbleMap")) mat.SetTexture("_RubbleMap", secondaryAlb);
                if (mat.HasProperty("_ScorchMap")) mat.SetTexture("_ScorchMap", secondaryAlb);
            }
            if (primaryNrm != null)
            {
                if (mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", primaryNrm);
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.35f);
                    mat.EnableKeyword("_NORMALMAP");
                }
                if (mat.HasProperty("_DryStoneNormal")) mat.SetTexture("_DryStoneNormal", primaryNrm);
                if (mat.HasProperty("_WetMossNormal")) mat.SetTexture("_WetMossNormal", primaryNrm);
            }
            if (secondaryNrm != null)
            {
                if (mat.HasProperty("_RubbleNormal")) mat.SetTexture("_RubbleNormal", secondaryNrm);
                if (mat.HasProperty("_ScorchNormal")) mat.SetTexture("_ScorchNormal", secondaryNrm);
            }

            // Tom levemente elevado para não esmagar para preto em cantos sem luz direta.
            var tint = new Color(0.90f, 0.92f, 0.96f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            // CavernFloorAAA multiplica _BaseColor * _CavernTint: mantém _CavernTint branco para não escurecer ao quadrado.
            if (mat.HasProperty("_CavernTint")) mat.SetColor("_CavernTint", Color.white);
            if (mat.HasProperty("_CavernAmbientFill")) mat.SetColor("_CavernAmbientFill", new Color(0.045f, 0.050f, 0.065f, 0f));
            ApplyCommonOpaqueDefaults(mat, 0.32f);
            return mat;
        }

        private static Material BuildWallMaterial()
        {
            Shader custom = Resources.Load<Shader>(CavernWallShaderResource) ?? Shader.Find(CavernWallShaderName);
            Shader sh = custom ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (sh == null) return null;

            var mat = new Material(sh) { name = "Mat_KoorSanitizer_WallStrata", enableInstancing = true };
            var alb = Resources.Load<Texture2D>(KharDunCavernEnclosureController.WallStrataAlbedoResource);
            var nrm = Resources.Load<Texture2D>(KharDunCavernEnclosureController.WallStrataNormalResource);
            var emissive = Resources.Load<Texture2D>(KharDunCavernEnclosureController.WallStrataEmissiveResource);

            if (alb != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alb);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", alb);
            }
            if (nrm != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", nrm);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.65f);
                mat.EnableKeyword("_NORMALMAP");
            }

            // Tom levemente elevado para casar com os paredões e evitar cantos apagados.
            var tint = new Color(0.92f, 0.88f, 0.98f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_TriplanarScale")) mat.SetFloat("_TriplanarScale", 0.20f);
            if (mat.HasProperty("_AmbientFloorColor")) mat.SetColor("_AmbientFloorColor", new Color(0.15f, 0.15f, 0.24f, 1f));
            if (mat.HasProperty("_FloorAOBaseY")) mat.SetFloat("_FloorAOBaseY", 0.85f);
            if (mat.HasProperty("_FloorAOHeight")) mat.SetFloat("_FloorAOHeight", 1.95f);
            if (mat.HasProperty("_FloorAOStrength")) mat.SetFloat("_FloorAOStrength", 0.52f);
            if (mat.HasProperty("_TopRimColor")) mat.SetColor("_TopRimColor", new Color(0.05f, 0.04f, 0.10f, 1f));
            if (custom != null && emissive != null && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", emissive);
                mat.SetColor("_EmissionColor", new Color(0.48f, 0.30f, 0.68f, 1f));
            }
            ApplyCommonOpaqueDefaults(mat, 0.28f);
            return mat;
        }

        private static void ApplyCommonOpaqueDefaults(Material mat, float smoothness)
        {
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 2f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", Mathf.Min(smoothness, 0.35f));
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        }

        private static bool IsTriplanarCavernShader(Material m)
        {
            if (m == null || m.shader == null) return false;
            string sn = m.shader.name ?? string.Empty;
            return sn == CavernWallShaderName || sn == CavernFloorShaderName;
        }

        private static bool HasAlbedo(Material m)
        {
            if (m == null) return false;
            if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) return true;
            if (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null) return true;
            if (m.HasProperty("_DryStoneMap") && m.GetTexture("_DryStoneMap") != null) return true;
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

        private static bool ShouldSkipSlot(Material sm, bool isError, bool hasAlbedo, bool isTransparent, bool isEmissive)
        {
            if (sm == null) return false;
            if (isTransparent) return true;
            if (isError) return false;

            // Preserva qualquer slot já mapeado com albedo ou _EMISSION (incluindo cristal_destino, serpent, água, barreira).
            if (hasAlbedo || isEmissive) return true;

            string smn = (sm.name ?? string.Empty).ToLowerInvariant();
            for (int i = 0; i < ProtectedSlotTokens.Length; i++)
                if (smn.Contains(ProtectedSlotTokens[i])) return true;

            // Preserva acabamentos metálicos intencionais em props multi-material (ex.: anéis/hastes sem textura).
            if (sm.HasProperty("_Metallic") && sm.GetFloat("_Metallic") >= 0.5f) return true;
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
                string path = null;
                Vector3 boundsSize = default;
                bool hasBounds = false;
                Material[] outMats = null;
                Material chosenReplacement = null;
                int replacedSlots = 0;
                FixKind lastKind = FixKind.None;
                Material probe = null;

                if (mats == null || mats.Length == 0)
                {
                    path = PathOf(mr.transform);
                    boundsSize = mr.bounds.size;
                    var kind = Classify(path, true, false, false, false, false, boundsSize);
                    if (kind == FixKind.None) continue;

                    var replacement = kind == FixKind.Floor ? FloorMaterial : WallMaterial;
                    if (replacement == null) continue;

                    outMats = new[] { replacement };
                    chosenReplacement = replacement;
                    replacedSlots = 1;
                    lastKind = kind;
                }
                else
                {
                    for (int m = 0; m < mats.Length; m++)
                    {
                        var sm = mats[m];
                        bool isNull = sm == null;
                        bool isError = !isNull && IsErrorShader(sm);
                        bool hasAlbedo = !isNull && HasAlbedo(sm);
                        bool isTransparent = !isNull && IsTransparent(sm);
                        bool isEmissive = !isNull && IsEmissive(sm);

                        if (ShouldSkipSlot(sm, isError, hasAlbedo, isTransparent, isEmissive))
                            continue;

                        if (path == null) path = PathOf(mr.transform);
                        if (!hasBounds) { boundsSize = mr.bounds.size; hasBounds = true; }

                        var kind = Classify(path, isNull, isError, hasAlbedo, isTransparent, isEmissive, boundsSize);
                        if (kind == FixKind.None) continue;

                        var replacement = kind == FixKind.Floor ? FloorMaterial : WallMaterial;
                        if (replacement == null) continue;

                        if (outMats == null)
                        {
                            outMats = new Material[mats.Length];
                            Array.Copy(mats, outMats, mats.Length);
                            probe = sm;
                        }
                        outMats[m] = replacement;
                        chosenReplacement = replacement;
                        replacedSlots++;
                        lastKind = kind;
                    }
                }

                if (outMats == null || replacedSlots == 0) continue;
                mr.sharedMaterials = outMats;

                if (!IsTriplanarCavernShader(chosenReplacement))
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null)
                    {
                        EnsureProjectedUvs(mf, fixedMeshes);
                        for (int m = 0; m < outMats.Length; m++)
                        {
                            bool slotChanged = mats == null || m >= mats.Length || !ReferenceEquals(mats[m], outMats[m]);
                            if (slotChanged && !IsTriplanarCavernShader(outMats[m]))
                                ApplyTiling(mr, mf.sharedMesh, m);
                        }
                    }
                }

                fixedCount++;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                int totalSlots = outMats.Length;
                Debug.Log($"[KoorTexFix] {lastKind}: {path} (slots={replacedSlots}/{totalSlots}, mat={(probe != null ? probe.name : "null")}, shader={(probe != null && probe.shader != null ? probe.shader.name : "-")}, size={boundsSize})");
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
        /// Malhas com UV 0..1 (quads/planos/cubos padrão) recebem escala de textura proporcional ao tamanho apenas no
        /// slot corrigido, para a textura não esticar nem alterar slots saudáveis do mesmo renderer.
        /// </summary>
        private static void ApplyTiling(MeshRenderer mr, Mesh mesh, int materialIndex)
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
            Block.Clear();
            mr.GetPropertyBlock(Block, materialIndex);
            var st = new Vector4(su, sv, 0f, 0f);
            Block.SetVector("_BaseMap_ST", st);
            Block.SetVector("_MainTex_ST", st);
            mr.SetPropertyBlock(Block, materialIndex);
        }
    }
}
