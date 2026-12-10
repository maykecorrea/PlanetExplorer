using System.Collections.Generic;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Fábrica de materiais (shaders já existentes no projeto, com fallback URP Lit) e resolvedor de slots de arte.
    /// Slot: tenta Resources/Models/VaelMora/&lt;id&gt; (arte final do Mayke) → fallback do registro → null (chamador gera procedural).
    /// </summary>
    public static class VaelMoraVisuals
    {
        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

        public static Shader LitShader => Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        public static Shader UnlitShader => Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");

        public static Material Lit(string key, Color c, float smooth = 0.3f, float metal = 0f, Color? emission = null)
        {
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(LitShader) { name = "VM_" + key };
            m.SetColor("_BaseColor", c); m.color = c;
            m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            Cache[key] = m;
            return m;
        }

        public static Material Transparent(string key, Color c, Color? emission = null)
        {
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = Lit(key + "_base", c, 0.9f, 0f, emission);
            m = new Material(m) { name = "VM_" + key };
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            Cache[key] = m;
            return m;
        }

        /// <summary>Ácido vivo: shader de água realista do projeto tingido de verde, ou Lit emissivo.</summary>
        public static Material Acid()
        {
            if (Cache.TryGetValue("acid", out var m) && m != null) return m;
            var sh = Resources.Load<Shader>("Shaders/Environment/PD_RealisticWater")
                  ?? Shader.Find("PlanetDiscover/Environment/RealisticWater");
            if (sh != null)
            {
                m = new Material(sh) { name = "VM_AcidRiver" };
                m.SetColor("_ShallowColor", new Color(0.14f, 0.72f, 0.32f, 0.76f));
                m.SetColor("_DeepColor", new Color(0.02f, 0.16f, 0.08f, 0.94f));
                m.SetColor("_FoamColor", new Color(0.55f, 0.95f, 0.50f, 0.85f));
                m.SetColor("_FresnelColor", new Color(0.35f, 0.92f, 0.45f, 1f));
                m.SetFloat("_WaveAmp", 0.06f);
            }
            else m = Lit("acid_fallback", new Color(0.08f, 0.36f, 0.16f), 0.85f, 0f, new Color(0.04f, 0.28f, 0.10f));
            Cache["acid"] = m;
            return m;
        }

        /// <summary>Vidro/cristal facetado do projeto (árvores de vidro, cristais, nódulos).</summary>
        public static Material Crystal(string key, Color body, Color core)
        {
            if (Cache.TryGetValue("crys_" + key, out var m) && m != null) return m;
            var sh = Resources.Load<Shader>("Shaders/Environment/PD_KharDunCrystalFaceted")
                  ?? Shader.Find("PlanetDiscover/KharDun/CrystalFaceted");
            if (sh != null)
            {
                m = new Material(sh) { name = "VM_Crystal_" + key };
                m.SetColor("_BaseColor", body); m.SetColor("_CoreColor", core); m.SetColor("_RimColor", core * 1.3f);
            }
            else m = Lit("crys_fb_" + key, body, 0.95f, 0f, core);
            Cache["crys_" + key] = m;
            return m;
        }

        public static Material Fresnel(string key, Color color, float alpha = 0.6f)
        {
            if (Cache.TryGetValue("fr_" + key, out var m) && m != null) return m;
            var sh = Resources.Load<Shader>("Shaders/VFX/VFX_EnergyFresnel")
                  ?? Shader.Find("PlanetDiscover/VFX/EnergyFresnel");
            if (sh != null)
            {
                m = new Material(sh) { name = "VM_Fresnel_" + key };
                m.SetColor("_Color", color); m.SetColor("_RimColor", color * 2.2f); m.SetFloat("_Alpha", alpha);
            }
            else m = Transparent("fr_fb_" + key, new Color(color.r, color.g, color.b, alpha * 0.5f), color);
            Cache["fr_" + key] = m;
            return m;
        }

        public static Material Gold(bool lit) => lit
            ? Lit("gold_lit", new Color(1f, 0.82f, 0.35f), 0.8f, 1f, new Color(3.2f, 2.3f, 0.8f))
            : Lit("gold_dim", new Color(0.35f, 0.30f, 0.20f), 0.4f, 0.6f);

        /// <summary>Material URP Lit com texturas PBR reais (albedo + normal map) em cache; fallback suave para cor sólida.</summary>
        public static Material LitPbr(string key, string textureBasePath, Color tint, Vector2 tiling, float smooth = 0.3f, float metal = 0f, float bumpScale = 1.0f, Color? emission = null)
        {
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(LitShader) { name = "VM_" + key };
            m.SetColor("_BaseColor", tint);
            m.color = tint;
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (!string.IsNullOrEmpty(textureBasePath))
            {
                var albedo = Resources.Load<Texture2D>(textureBasePath);
                if (albedo != null)
                {
                    m.SetTexture("_BaseMap", albedo);
                    m.SetTexture("_MainTex", albedo);
                    m.SetTextureScale("_BaseMap", tiling);
                    m.mainTextureScale = tiling;
                }
                var normal = Resources.Load<Texture2D>(textureBasePath + "_normal");
                if (normal != null)
                {
                    m.SetTexture("_BumpMap", normal);
                    m.SetTextureScale("_BumpMap", tiling);
                    m.SetFloat("_BumpScale", bumpScale);
                    m.EnableKeyword("_NORMALMAP");
                }
            }
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            Cache[key] = m;
            return m;
        }

        public static Material Stone => LitPbr("stone_anu_pbr", "Textures/PBR/ground_rock", new Color(0.84f, 0.81f, 0.76f), new Vector2(2f, 2f), 0.28f, 0.04f, 1.05f);
        public static Material Marble => LitPbr("marble_anu_pbr", "Textures/PBR/ground_pbr_01_sovereign_plaza", new Color(0.96f, 0.94f, 0.90f), new Vector2(2f, 2f), 0.56f, 0.06f, 0.85f);
        public static Material Basalt => LitPbr("basalt_anu_pbr", "Textures/PBR/mat_basalt_ore", new Color(0.46f, 0.50f, 0.54f), new Vector2(2f, 2f), 0.34f, 0.12f, 1.15f);
        /// <summary>Lit que respeita cor de vértice (URP Particles/Lit, opaco) com detalhe PBR de rocha cristalina; fallback: Ground.</summary>
        public static Material VertexColorLit()
        {
            if (Cache.TryGetValue("vtxlit", out var m) && m != null) return m;
            var sh = Shader.Find("Universal Render Pipeline/Particles/Lit");
            if (sh == null) return Ground;
            m = new Material(sh) { name = "VM_GroundVertexColor" };
            var bedrock = Resources.Load<Texture2D>("Textures/PBR/ground_pbr_03_crystal_vein_bedrock");
            var bedrockNorm = Resources.Load<Texture2D>("Textures/PBR/ground_pbr_03_crystal_vein_bedrock_normal");
            if (bedrock != null)
            {
                m.SetTexture("_BaseMap", bedrock);
                m.SetTexture("_MainTex", bedrock);
                // Compensa a atenuação multiplicativa da textura escura sobre as cores de zona nos vértices
                m.SetColor("_BaseColor", new Color(1.65f, 1.65f, 1.65f, 1f));
                m.SetFloat("_Smoothness", 0.24f);
            }
            else
            {
                m.SetColor("_BaseColor", Color.white);
                m.SetFloat("_Smoothness", 0.12f);
            }
            if (bedrockNorm != null)
            {
                m.SetTexture("_BumpMap", bedrockNorm);
                m.SetFloat("_BumpScale", 0.95f);
                m.EnableKeyword("_NORMALMAP");
            }
            m.SetFloat("_Surface", 0f);
            Cache["vtxlit"] = m;
            return m;
        }

        public static Material Ground => LitPbr("ground_vael_pbr", "Textures/PBR/ground_pbr_03_crystal_vein_bedrock", new Color(0.55f, 0.60f, 0.52f), new Vector2(18f, 18f), 0.22f);

        /// <summary>Instancia o slot: arte final (drop-in) → fallback do repo → null.</summary>
        public static GameObject InstantiateSlot(string slotId, Transform parent, out bool isFinalArt)
        {
            isFinalArt = false;
            var slot = VaelMoraAssetSlots.Get(slotId);
            if (slot == null) return null;
            GameObject prefab = Resources.Load<GameObject>(slot.DropInResourcePath);
            if (prefab != null) isFinalArt = true;
            else if (slot.Fallback != VaelMoraAssetSlots.Procedural) prefab = Resources.Load<GameObject>(slot.Fallback);
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, parent, false);
            go.name = (isFinalArt ? "ART_" : "PH_") + slotId;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            return go;
        }

        /// <summary>Calcula limites exatos em espaço de mundo a partir da malha + matriz localToWorldMatrix (evita Renderer.bounds stale no Unity 6).</summary>
        public static bool TryComputeExactWorldBounds(GameObject go, out Bounds bounds)
        {
            bounds = default;
            if (go == null) return false;
            bool has = false;
            var filters = go.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null && !mr.enabled) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 m = mf.transform.localToWorldMatrix;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3(
                        (c & 1) == 0 ? -1f : 1f,
                        (c & 2) == 0 ? -1f : 1f,
                        (c & 4) == 0 ? -1f : 1f));
                    Vector3 w = m.MultiplyPoint3x4(corner);
                    if (!has) { bounds = new Bounds(w, Vector3.zero); has = true; }
                    else bounds.Encapsulate(w);
                }
            }
            if (has && bounds.size.sqrMagnitude > 1e-6f) return true;

            var rs = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rs.Length; i++)
            {
                var r = rs[i];
                if (r == null || !r.enabled) continue;
                if (!has) { bounds = r.bounds; has = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return has && bounds.size.sqrMagnitude > 1e-6f;
        }

        /// <summary>Escala uniformemente um objeto para caber numa altura alvo (usa limites exatos da malha no Unity 6).</summary>
        public static void FitHeight(GameObject go, float targetHeight)
        {
            if (go == null || targetHeight <= 1e-3f) return;
            float baseY = go.transform.position.y;
            if (!TryComputeExactWorldBounds(go, out Bounds b) || b.size.y < 1e-3f) return;
            go.transform.localScale *= targetHeight / b.size.y;
            if (TryComputeExactWorldBounds(go, out b))
                go.transform.position += Vector3.up * (baseY - b.min.y);
        }

        public static void OverrideMaterials(GameObject go, Material m)
        {
            if (go != null && go.name.StartsWith("ART_", System.StringComparison.Ordinal)) return; // arte final do Mayke mantém os próprios materiais
            if (go == null || m == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = m;
                r.sharedMaterials = mats;
            }
        }

        public static GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider = true, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(t);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            else if (t == PrimitiveType.Cylinder && IsFlattenedCylinder(scale))
            {
                // cilindro achatado: o CapsuleCollider do primitivo vira uma ESFERA de raio = metade do diâmetro (domo invisível
                // que barra/levanta o herói) → MeshCollider com a malha do cilindro (topo plano andável)
                Object.DestroyImmediate(go.GetComponent<CapsuleCollider>());
                go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            }
            return go;
        }

        /// <summary>Cilindro (primitivo: altura 2·sy, raio 0,5·max(sx,sz)) cujo CapsuleCollider degeneraria em esfera.</summary>
        public static bool IsFlattenedCylinder(Vector3 scale) => Mathf.Abs(scale.y) < 0.5f * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));

        public static Vector3 W(VmVec2 p, float y = 0f) => new Vector3(p.X, y, p.Z);

        private const string MapPieceTextureDir = "Textures/VaelMora/Map/";

        /// <summary>
        /// Configura um LODGroup automático em FBXs brutos que tenham filhos _LOD0/_LOD1 sem LODGroup no prefab,
        /// evitando renderização dupla de LOD0 + LOD1 sobrepostos.
        /// </summary>
        public static void SetupFbxLodGroupIfNeeded(GameObject go)
        {
            if (go == null || go.GetComponent<LODGroup>() != null) return;
            var lod0 = new List<Renderer>();
            var lod1 = new List<Renderer>();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.EndsWith("_LOD0", System.StringComparison.Ordinal)) lod0.Add(r);
                else if (r.name.EndsWith("_LOD1", System.StringComparison.Ordinal)) lod1.Add(r);
            }
            if (lod0.Count == 0 || lod1.Count == 0) return;
            var grp = go.AddComponent<LODGroup>();
            grp.SetLODs(new[]
            {
                new LOD(0.12f, lod0.ToArray()),
                new LOD(0.012f, lod1.ToArray())
            });
            grp.RecalculateBounds();
        }

        /// <summary>
        /// Aplica material URP Lit PBR em cache a partir de Resources/Textures/VaelMora/Map/&lt;pieceId&gt;_*
        /// (albedo, normal, mask [R=Metallic, A=Smoothness] e emit) quando as texturas existem.
        /// </summary>
        public static bool ApplyMapPiecePbr(GameObject go, string pieceId)
        {
            if (go == null || string.IsNullOrEmpty(pieceId)) return false;
            string key = "map_pbr_" + pieceId;
            if (!Cache.TryGetValue(key, out var mat) || mat == null)
            {
                var albedo = Resources.Load<Texture2D>(MapPieceTextureDir + pieceId + "_albedo");
                if (albedo == null) return false;
                mat = new Material(LitShader) { name = "VM_Map_" + pieceId };
                mat.SetTexture("_BaseMap", albedo);
                mat.SetTexture("_MainTex", albedo);
                mat.SetColor("_BaseColor", Color.white);

                var normal = Resources.Load<Texture2D>(MapPieceTextureDir + pieceId + "_normal");
                if (normal != null)
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.SetFloat("_BumpScale", 1f);
                    mat.EnableKeyword("_NORMALMAP");
                }
                var mask = Resources.Load<Texture2D>(MapPieceTextureDir + pieceId + "_mask");
                if (mask != null)
                {
                    mat.SetTexture("_MetallicGlossMap", mask);
                    mat.SetFloat("_Metallic", 1f);
                    mat.SetFloat("_Smoothness", 1f);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
                else
                {
                    mat.SetFloat("_Metallic", 0.08f);
                    mat.SetFloat("_Smoothness", 0.35f);
                }
                var emit = Resources.Load<Texture2D>(MapPieceTextureDir + pieceId + "_emit");
                if (emit != null)
                {
                    mat.SetTexture("_EmissionMap", emit);
                    mat.SetColor("_EmissionColor", new Color(1.4f, 1.5f, 1.5f, 1f));
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                Cache[key] = mat;
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }
            return true;
        }
    }
}
