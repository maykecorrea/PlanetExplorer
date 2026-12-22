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

        private static Texture2D _softMistTex;
        private static Texture2D _softBubbleTex;

        /// <summary>Textura 128×128 de névoa orgânica (alfa rigorosamente 0 nas bordas do quad — nunca forma quadrados).</summary>
        public static Texture2D SoftMistTexture()
        {
            if (_softMistTex != null) return _softMistTex;
            const int n = 128;
            _softMistTex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "VM_SoftMist128"
            };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f;
                    float dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = Mathf.Clamp01(1f - d / 0.92f);
                    float falloff = edge * edge * (3f - 2f * edge);
                    float fbm = 0.62f
                              + 0.24f * Mathf.PerlinNoise(x * 0.085f + 3.1f, y * 0.085f + 1.7f)
                              + 0.14f * Mathf.PerlinNoise(x * 0.19f + 11.4f, y * 0.19f + 7.2f);
                    float a = Mathf.Clamp01(falloff * falloff * fbm);
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            }
            _softMistTex.SetPixels(px);
            _softMistTex.Apply(false, false);
            return _softMistTex;
        }

        /// <summary>Textura 128×128 de bolha aquática translúcida com brilho especular e borda 100% circular.</summary>
        public static Texture2D SoftBubbleTexture()
        {
            if (_softBubbleTex != null) return _softBubbleTex;
            const int n = 128;
            _softBubbleTex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "VM_SoftBubble128"
            };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f;
                    float dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d >= 0.90f)
                    {
                        px[y * n + x] = new Color(1f, 1f, 1f, 0f);
                        continue;
                    }
                    float outerMask = Mathf.Clamp01((0.90f - d) / 0.14f);
                    float rim = Mathf.Exp(-Mathf.Pow((d - 0.68f) / 0.14f, 2f)) * 0.82f;
                    float body = Mathf.Clamp01(1f - d / 0.86f) * 0.22f;
                    float specDist = Mathf.Sqrt((dx + 0.28f) * (dx + 0.28f) + (dy - 0.30f) * (dy - 0.30f));
                    float spec = Mathf.Exp(-Mathf.Pow(specDist / 0.16f, 2f)) * 0.95f;
                    float a = Mathf.Clamp01((rim + body + spec) * outerMask);
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            }
            _softBubbleTex.SetPixels(px);
            _softBubbleTex.Apply(false, false);
            return _softBubbleTex;
        }

        /// <summary>
        /// Material de partícula suave (respeita cor/alfa por vértice do ParticleSystem e máscara radial 100% orgânica).
        /// Substitui Transparent() em ParticleSystemRenderer para impedir quadrados sólidos sem textura.
        /// </summary>
        public static Material SoftParticle(string key, Color tint, float softness = 2.4f, bool bubbleStyle = false)
        {
            string cacheKey = "soft_pt_" + key;
            if (Cache.TryGetValue(cacheKey, out var m) && m != null) return m;

            var sh = Resources.Load<Shader>("Shaders/VFX/PD_SoftSteamParticle")
                  ?? Shader.Find("PlanetDiscover/VFX/SoftSteamParticle")
                  ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                  ?? Shader.Find("Sprites/Default");
            m = new Material(sh != null ? sh : UnlitShader) { name = "VM_Particle_" + key };

            var tex = bubbleStyle ? SoftBubbleTexture() : SoftMistTexture();
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            if (m.HasProperty("_Softness")) m.SetFloat("_Softness", softness);
            if (m.HasProperty("_WispStrength")) m.SetFloat("_WispStrength", bubbleStyle ? 0f : 1f);
            if (m.HasProperty("_Surface"))
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            m.renderQueue = 3050;
            Cache[cacheKey] = m;
            return m;
        }

        /// <summary>Água verde esmeralda realista padronizada (mesma física Gerstner/ótica do jogo inteiro, paleta esmeralda de Vael-Mora).</summary>
        public static Material Acid()
        {
            if (Cache.TryGetValue("acid", out var m) && m != null) return m;
            var sh = RealisticWaterSurfaceLibrary.LoadUnifiedShader();
            if (sh != null)
                m = RealisticWaterSurfaceLibrary.CreateWaterMaterial(RealisticWaterPreset.VaelMoraEmeraldGreen, "VM_AcidRiver");
            else
                m = Lit("acid_fallback", new Color(0.08f, 0.44f, 0.22f), 0.85f, 0f, new Color(0.04f, 0.30f, 0.14f));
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
            // URP 17.7 (Unity 6.7): Particles/Lit opaco sem vertex-stream de partícula renderiza preto em MeshRenderer;
            // usa URP/Lit PBR real com tiling fino de rocha musgosa/cristalina para o terreno 500x500.
            m = new Material(LitShader) { name = "VM_GroundVertexColor" };
            var bedrock = Resources.Load<Texture2D>("Textures/PBR/ground_pbr_03_crystal_vein_bedrock")
                       ?? Resources.Load<Texture2D>("Textures/PBR/ground_rock");
            var bedrockNorm = Resources.Load<Texture2D>("Textures/PBR/ground_pbr_03_crystal_vein_bedrock_normal")
                           ?? Resources.Load<Texture2D>("Textures/PBR/ground_rock_normal");
            Vector2 tile = new Vector2(46f, 46f);
            Color tint = new Color(0.54f, 0.68f, 0.56f, 1f);
            m.SetColor("_BaseColor", tint);
            m.color = tint;
            m.SetFloat("_Smoothness", 0.26f);
            m.SetFloat("_Metallic", 0.04f);
            if (bedrock != null)
            {
                m.SetTexture("_BaseMap", bedrock);
                m.SetTexture("_MainTex", bedrock);
                m.SetTextureScale("_BaseMap", tile);
                m.mainTextureScale = tile;
            }
            if (bedrockNorm != null)
            {
                m.SetTexture("_BumpMap", bedrockNorm);
                m.SetTextureScale("_BumpMap", tile);
                m.SetFloat("_BumpScale", 1.05f);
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
            if (!isFinalArt && !string.IsNullOrEmpty(slot.Fallback)
                && slot.Fallback.IndexOf("Models/KharDun/", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // FBXs de Models/KharDun usam texturas em Resources/Textures/KharDun e materiais em Resources/Materials/KharDun:
                // garante em runtime que a nave pousada (crashed_ship_anu) e demais props nunca fiquem brancos.
                PlanetDiscover.Presentation.KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(go, slot.Fallback);
            }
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

        private static readonly Dictionary<PrimitiveType, Mesh> SculptedMeshCache = new Dictionary<PrimitiveType, Mesh>();

        /// <summary>
        /// Construtor de malhas arquitetônicas esculpidas em cache (sem GameObject.CreatePrimitive),
        /// mantendo exatamente as dimensões canônicas e colisores andáveis de Vael-Mora.
        /// </summary>
        public static GameObject Sculpt(PrimitiveType t, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider = true, Quaternion? rot = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;

            Mesh mesh = GetOrBuildSculptedMesh(t);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;

            if (keepCollider)
            {
                switch (t)
                {
                    case PrimitiveType.Cube:
                        var bc = go.AddComponent<BoxCollider>();
                        bc.center = Vector3.zero;
                        bc.size = Vector3.one;
                        break;
                    case PrimitiveType.Cylinder:
                        if (IsFlattenedCylinder(scale))
                        {
                            go.AddComponent<MeshCollider>().sharedMesh = mesh;
                        }
                        else
                        {
                            var cc = go.AddComponent<CapsuleCollider>();
                            cc.radius = 0.5f;
                            cc.height = 2f;
                            cc.center = Vector3.zero;
                        }
                        break;
                    case PrimitiveType.Capsule:
                        var cap = go.AddComponent<CapsuleCollider>();
                        cap.radius = 0.5f;
                        cap.height = 2f;
                        cap.center = Vector3.zero;
                        break;
                    case PrimitiveType.Sphere:
                        var sc = go.AddComponent<SphereCollider>();
                        sc.radius = 0.5f;
                        sc.center = Vector3.zero;
                        break;
                    default:
                        go.AddComponent<MeshCollider>().sharedMesh = mesh;
                        break;
                }
            }
            return go;
        }

        private static Mesh GetOrBuildSculptedMesh(PrimitiveType t)
        {
            if (SculptedMeshCache.TryGetValue(t, out var cached) && cached != null)
                return cached;
            Mesh mesh;
            switch (t)
            {
                case PrimitiveType.Cube: mesh = BuildSculptedBlockMesh(); break;
                case PrimitiveType.Cylinder: mesh = BuildSculptedColumnMesh(24); break;
                case PrimitiveType.Sphere: mesh = BuildSculptedSphereMesh(16, 12); break;
                case PrimitiveType.Capsule: mesh = BuildSculptedCapsuleMesh(16, 6); break;
                case PrimitiveType.Plane: mesh = BuildSculptedPlaneMesh(4); break;
                default: mesh = BuildSculptedQuadMesh(); break;
            }
            SculptedMeshCache[t] = mesh;
            return mesh;
        }

        private static Mesh BuildSculptedBlockMesh()
        {
            var mesh = new Mesh { name = "Cube_Sculpted" };
            var verts = new Vector3[]
            {
                // +Z
                new Vector3(-0.5f,-0.5f, 0.5f), new Vector3( 0.5f,-0.5f, 0.5f), new Vector3( 0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f),
                // -Z
                new Vector3( 0.5f,-0.5f,-0.5f), new Vector3(-0.5f,-0.5f,-0.5f), new Vector3(-0.5f, 0.5f,-0.5f), new Vector3( 0.5f, 0.5f,-0.5f),
                // +Y
                new Vector3(-0.5f, 0.5f, 0.5f), new Vector3( 0.5f, 0.5f, 0.5f), new Vector3( 0.5f, 0.5f,-0.5f), new Vector3(-0.5f, 0.5f,-0.5f),
                // -Y
                new Vector3(-0.5f,-0.5f,-0.5f), new Vector3( 0.5f,-0.5f,-0.5f), new Vector3( 0.5f,-0.5f, 0.5f), new Vector3(-0.5f,-0.5f, 0.5f),
                // +X
                new Vector3( 0.5f,-0.5f, 0.5f), new Vector3( 0.5f,-0.5f,-0.5f), new Vector3( 0.5f, 0.5f,-0.5f), new Vector3( 0.5f, 0.5f, 0.5f),
                // -X
                new Vector3(-0.5f,-0.5f,-0.5f), new Vector3(-0.5f,-0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f,-0.5f),
            };
            var uvs = new Vector2[24];
            var tris = new int[36];
            for (int f = 0; f < 6; f++)
            {
                int v = f * 4;
                uvs[v + 0] = new Vector2(0f, 0f);
                uvs[v + 1] = new Vector2(1f, 0f);
                uvs[v + 2] = new Vector2(1f, 1f);
                uvs[v + 3] = new Vector2(0f, 1f);
                int ti = f * 6;
                tris[ti + 0] = v + 0; tris[ti + 1] = v + 1; tris[ti + 2] = v + 2;
                tris[ti + 3] = v + 0; tris[ti + 4] = v + 2; tris[ti + 5] = v + 3;
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildSculptedColumnMesh(int sides)
        {
            // Nome começa com "Cylinder" para compatibilidade com VaelMoraFlatCylinderTests
            var mesh = new Mesh { name = "Cylinder_Sculpted" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // Laterais (altura -1..+1, raio 0.5)
            int sideStart = 0;
            for (int i = 0; i <= sides; i++)
            {
                float u = i / (float)sides;
                float a = u * Mathf.PI * 2f;
                float cx = Mathf.Cos(a) * 0.5f;
                float cz = Mathf.Sin(a) * 0.5f;
                verts.Add(new Vector3(cx, -1f, cz)); uvs.Add(new Vector2(u, 0f));
                verts.Add(new Vector3(cx, 1f, cz)); uvs.Add(new Vector2(u, 1f));
            }
            for (int i = 0; i < sides; i++)
            {
                int b0 = sideStart + i * 2;
                int t0 = b0 + 1;
                int b1 = b0 + 2;
                int t1 = b0 + 3;
                tris.Add(b0); tris.Add(t0); tris.Add(b1);
                tris.Add(b1); tris.Add(t0); tris.Add(t1);
            }

            // Tampa superior (+Y = +1, perfeitamente plana e andável)
            int topCenter = verts.Count;
            verts.Add(new Vector3(0f, 1f, 0f)); uvs.Add(new Vector2(0.5f, 0.5f));
            int topRing = verts.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                verts.Add(new Vector3(ca * 0.5f, 1f, sa * 0.5f));
                uvs.Add(new Vector2(0.5f + ca * 0.5f, 0.5f + sa * 0.5f));
            }
            for (int i = 0; i < sides; i++)
            {
                tris.Add(topCenter); tris.Add(topRing + i + 1); tris.Add(topRing + i);
            }

            // Tampa inferior (-Y = -1)
            int botCenter = verts.Count;
            verts.Add(new Vector3(0f, -1f, 0f)); uvs.Add(new Vector2(0.5f, 0.5f));
            int botRing = verts.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                verts.Add(new Vector3(ca * 0.5f, -1f, sa * 0.5f));
                uvs.Add(new Vector2(0.5f + ca * 0.5f, 0.5f + sa * 0.5f));
            }
            for (int i = 0; i < sides; i++)
            {
                tris.Add(botCenter); tris.Add(botRing + i); tris.Add(botRing + i + 1);
            }

            mesh.vertices = verts.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildSculptedSphereMesh(int segs, int rings)
        {
            var mesh = new Mesh { name = "Sphere_Sculpted" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings;
                float phi = v * Mathf.PI;
                float y = Mathf.Cos(phi) * 0.5f;
                float rad = Mathf.Sin(phi) * 0.5f;
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float theta = u * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(theta) * rad, y, Mathf.Sin(theta) * rad));
                    uvs.Add(new Vector2(u, 1f - v));
                }
            }
            int stride = segs + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int a = r * stride + s;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            }
            mesh.vertices = verts.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildSculptedCapsuleMesh(int segs, int hemiRings)
        {
            var mesh = new Mesh { name = "Capsule_Sculpted" };
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            int totalRings = hemiRings * 2 + 1;
            for (int r = 0; r <= totalRings; r++)
            {
                float y, rad, v = r / (float)totalRings;
                if (r <= hemiRings)
                {
                    float phi = (r / (float)hemiRings) * (Mathf.PI * 0.5f);
                    y = 0.5f + Mathf.Cos(phi) * 0.5f;
                    rad = Mathf.Sin(phi) * 0.5f;
                }
                else
                {
                    float phi = ((r - hemiRings - 1) / (float)hemiRings) * (Mathf.PI * 0.5f);
                    y = -0.5f - Mathf.Sin(phi) * 0.5f;
                    rad = Mathf.Cos(phi) * 0.5f;
                }
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float theta = u * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(theta) * rad, y, Mathf.Sin(theta) * rad));
                    uvs.Add(new Vector2(u, 1f - v));
                }
            }
            int stride = segs + 1;
            for (int r = 0; r < totalRings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int a = r * stride + s;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            }
            mesh.vertices = verts.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildSculptedPlaneMesh(int grid)
        {
            var mesh = new Mesh { name = "Plane_Sculpted" };
            int n = grid + 1;
            var verts = new Vector3[n * n];
            var uvs = new Vector2[n * n];
            var tris = new int[grid * grid * 6];
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)grid, v = z / (float)grid;
                    verts[z * n + x] = new Vector3((u - 0.5f) * 10f, 0f, (v - 0.5f) * 10f);
                    uvs[z * n + x] = new Vector2(u, v);
                }
            int ti = 0;
            for (int z = 0; z < grid; z++)
                for (int x = 0; x < grid; x++)
                {
                    int a = z * n + x, b = a + 1, c = a + n, d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildSculptedQuadMesh()
        {
            var mesh = new Mesh { name = "Quad_Sculpted" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f),
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f),
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7 };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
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
