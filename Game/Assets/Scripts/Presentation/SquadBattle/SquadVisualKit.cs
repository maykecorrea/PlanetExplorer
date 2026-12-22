using System.Collections.Generic;
using PlanetDiscover.Core.SquadBattle;
using UnityEngine;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Kit visual do modo esquadrão: materiais URP, cores de facção, texturas procedurais (chão, anel, brilho)
    /// e placeholders limpos das construções até os modelos AAA chegarem (Resources/Models/SquadBattle/...).
    /// </summary>
    public static class SquadVisualKit
    {
        public static readonly Color ExpeditionColor = new Color(0.25f, 0.85f, 1f);
        public static readonly Color ExpeditionAccent = new Color(1f, 0.78f, 0.32f);
        public static readonly Color VoidColor = new Color(0.86f, 0.22f, 0.95f);
        public static readonly Color VoidAccent = new Color(0.35f, 0.05f, 0.55f);
        public static readonly Color NeutralColor = new Color(1f, 0.82f, 0.25f);
        public static readonly Color CrystalColor = new Color(0.35f, 0.95f, 1f);
        public static readonly Color MetalColor = new Color(1f, 0.55f, 0.2f);

        public static Color FactionColor(SquadFaction f) => f == SquadFaction.Expedition ? ExpeditionColor : f == SquadFaction.Void ? VoidColor : NeutralColor;
        public static Color FactionAccent(SquadFaction f) => f == SquadFaction.Expedition ? ExpeditionAccent : f == SquadFaction.Void ? VoidAccent : new Color(0.6f, 0.5f, 0.2f);

        private static Shader _lit, _unlit, _particles;
        private static readonly Dictionary<string, Material> _cache = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Material> _transparentCache = new Dictionary<string, Material>();
        private static Texture2D _ring, _glow;
        private static Mesh _unitQuadMesh;
        private static Mesh _unitBoxMesh;

        public const string TnRtsFactionPlinthPath = "Models/TerraNova/tn_rts_faction_plinth";
        public const string TnRtsNexusCorePath = "Models/TerraNova/tn_rts_nexus_core";
        public const string TnRtsTurretPylonPath = "Models/TerraNova/tn_rts_turret_pylon";
        public const string TnRtsArchonBastionPath = "Models/TerraNova/tn_rts_archon_bastion";
        public const string TnColonyBeaconPath = "Models/TerraNova/tn_colony_beacon";
        public const string TnCollectorRigPath = "Models/TerraNova/tn_collector_rig";
        public const string TnBasePadPath = "Models/TerraNova/tn_base_pad";
        public const string TnMagneticOrePodPath = "Models/TerraNova/tn_magnetic_ore_pod";
        public const string TnAscensionPillarPath = "Models/TerraNova/tn_rts_ascension_pillar";
        public const string TnBuildGhostHoloPath = "Models/TerraNova/tn_build_ghost_holo";
        public const string HangarShipForgePath = "Models/Hangar/Props/hangar_ship_forge";

        public static Shader LitShader
        {
            get
            {
                if (_lit != null && !InteractableVisualGuard.IsErrorShader(_lit)) return _lit;
                var tmpl = Resources.Load<Material>("HD2D_PBRNormalTemplate") ?? Resources.Load<Material>("HD2D_LitTemplate");
                if (tmpl != null && !InteractableVisualGuard.IsErrorShader(tmpl.shader))
                    _lit = tmpl.shader;
                else
                    _lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
                return _lit;
            }
        }

        public static Shader UnlitShader => _unlit != null && !InteractableVisualGuard.IsErrorShader(_unlit)
            ? _unlit
            : (_unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default"));

        public static Shader ParticleShader => _particles != null && !InteractableVisualGuard.IsErrorShader(_particles)
            ? _particles
            : (_particles = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default") ?? UnlitShader);

        public static Mesh SharedUnitQuadMesh
        {
            get
            {
                if (_unitQuadMesh != null) return _unitQuadMesh;
                var m = new Mesh { name = "SquadSharedUnitQuad" };
                m.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3(-0.5f,  0.5f, 0f),
                    new Vector3( 0.5f,  0.5f, 0f),
                    new Vector3( 0.5f, -0.5f, 0f)
                };
                m.uv = new[]
                {
                    new Vector2(0f, 0f),
                    new Vector2(0f, 1f),
                    new Vector2(1f, 1f),
                    new Vector2(1f, 0f)
                };
                m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                m.RecalculateNormals();
                m.RecalculateBounds();
                _unitQuadMesh = m;
                return _unitQuadMesh;
            }
        }

        public static Mesh SharedUnitBoxMesh
        {
            get
            {
                if (_unitBoxMesh != null) return _unitBoxMesh;
                var verts = new List<Vector3>(24);
                var uvs = new List<Vector2>(24);
                var tris = new List<int>(36);
                void AddFace(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
                {
                    int s = verts.Count;
                    verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                    uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(0f, 1f));
                    uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(1f, 0f));
                    tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
                    tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
                }
                AddFace(new Vector3(-0.5f, 1f, -0.5f), new Vector3(-0.5f, 1f, 0.5f), new Vector3(0.5f, 1f, 0.5f), new Vector3(0.5f, 1f, -0.5f));
                AddFace(new Vector3(-0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f));
                AddFace(new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 1f, -0.5f), new Vector3(0.5f, 1f, -0.5f), new Vector3(0.5f, 0f, -0.5f));
                AddFace(new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 1f, 0.5f), new Vector3(-0.5f, 1f, 0.5f), new Vector3(-0.5f, 0f, 0.5f));
                AddFace(new Vector3(-0.5f, 0f, 0.5f), new Vector3(-0.5f, 1f, 0.5f), new Vector3(-0.5f, 1f, -0.5f), new Vector3(-0.5f, 0f, -0.5f));
                AddFace(new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 1f, -0.5f), new Vector3(0.5f, 1f, 0.5f), new Vector3(0.5f, 0f, 0.5f));
                var m = new Mesh { name = "SquadSharedUnitBox" };
                m.SetVertices(verts);
                m.SetUVs(0, uvs);
                m.SetTriangles(tris, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                _unitBoxMesh = m;
                return _unitBoxMesh;
            }
        }

        public static void SafeDestroy(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        public static Material Lit(Color c, float metallic = 0.1f, float smooth = 0.35f, Color? emission = null)
        {
            string key = $"L_{c.r:F3}_{c.g:F3}_{c.b:F3}_{c.a:F3}_{metallic:F2}_{smooth:F2}_{(emission.HasValue ? emission.Value.ToString() : "none")}";
            if (_cache.TryGetValue(key, out var m) && m != null) return m;
            var tmpl = Resources.Load<Material>("HD2D_PBRNormalTemplate") ?? Resources.Load<Material>("HD2D_LitTemplate");
            m = (tmpl != null && !InteractableVisualGuard.IsErrorShader(tmpl.shader))
                ? new Material(tmpl) { name = "Squad_Lit" }
                : new Material(LitShader) { name = "Squad_Lit" };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.color = c;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            m.enableInstancing = true;
            _cache[key] = m;
            return m;
        }

        public static Material CreateOwnedTransparent(Color c, Texture tex = null, bool additive = false, int queueOffset = 0)
        {
            Material m = null;
            if (!additive)
            {
                var tmpl = Resources.Load<Material>("HD2D_TransparentTemplate");
                if (tmpl != null && tmpl.shader != null && !InteractableVisualGuard.IsErrorShader(tmpl.shader))
                    m = new Material(tmpl) { name = "Squad_Transparent" };
            }
            if (m == null)
            {
                var sh = ParticleShader;
                if (sh == null || InteractableVisualGuard.IsErrorShader(sh))
                    sh = UnlitShader;
                if (sh == null || InteractableVisualGuard.IsErrorShader(sh))
                    sh = LitShader;
                if (sh == null || InteractableVisualGuard.IsErrorShader(sh))
                    return null;
                m = new Material(sh) { name = "Squad_Transparent" };
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.color = c;
            if (tex != null) { if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex); m.mainTexture = tex; }
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", additive ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.renderQueue = 3000 + queueOffset;
            m.enableInstancing = true;
            return m;
        }

        public static Material Transparent(Color c, Texture tex = null, bool additive = false, int queueOffset = 0)
        {
            int texId = tex != null ? Unity67IdCompat.LegacyInstanceId(tex) : 0;
            string key = $"T_{c.r:F3}_{c.g:F3}_{c.b:F3}_{c.a:F3}_{texId}_{(additive ? 1 : 0)}_{queueOffset}";
            if (_transparentCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            var m = CreateOwnedTransparent(c, tex, additive, queueOffset);
            if (m != null)
                _transparentCache[key] = m;
            return m;
        }

        public static Texture2D RingTexture
        {
            get
            {
                if (_ring != null) return _ring;
                const int n = 128;
                _ring = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "SquadRing", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.86f) / 0.07f);
                        float inner = Mathf.Clamp01(1f - r) * 0.18f;
                        float a = Mathf.Max(ring, r < 1f ? inner : 0f);
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                    }
                _ring.SetPixels32(px); _ring.Apply(false, true);
                return _ring;
            }
        }

        public static Texture2D GlowTexture
        {
            get
            {
                if (_glow != null) return _glow;
                const int n = 64;
                _glow = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "SquadGlow", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                        float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)), 2.2f);
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                    }
                _glow.SetPixels32(px); _glow.Apply(false, true);
                return _glow;
            }
        }

        /// <summary>Cria um GameObject de malha plana 4-vértices sem colisor.</summary>
        public static GameObject CreateQuadObject(string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material mat, bool castShadows = false, bool receiveShadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = SharedUnitQuadMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = receiveShadows;
            return go;
        }

        /// <summary>Quad deitado no chão (anel de seleção, brilho de facção, marcadores).</summary>
        public static GameObject GroundQuad(string name, Transform parent, float size, Material mat, float y = 0.04f)
        {
            return CreateQuadObject(name, parent, new Vector3(0f, y, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(size, size, 1f), mat, false, false);
        }

        public static GameObject CreateFallbackMeshObject(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = SharedUnitBoxMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }

        // ── Terreno ──────────────────────────────────────────────────

        /// <summary>Textura procedural do planalto de Terra Nova: grama alienígena turquesa, terra ocre, veios de cristal e trilhas.</summary>
        public static Texture2D BuildGroundTexture(SquadBattleSim sim, SquadMapLayout map, int size = 1024)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "SquadGround", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            var px = new Color32[size * size];
            float world = map.WorldSize;
            var grassA = new Color(0.16f, 0.30f, 0.27f);
            var grassB = new Color(0.24f, 0.40f, 0.30f);
            var dirt = new Color(0.42f, 0.33f, 0.24f);
            var rock = new Color(0.22f, 0.21f, 0.24f);
            var crystalDust = new Color(0.30f, 0.52f, 0.62f);
            var voidDust = new Color(0.30f, 0.16f, 0.36f);
            var a = map.ExpeditionStart; var b = map.VoidStart;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float wx = (x + 0.5f) / size * world, wz = (y + 0.5f) / size * world;
                    float n1 = Mathf.PerlinNoise(wx * 0.045f, wz * 0.045f);
                    float n2 = Mathf.PerlinNoise(wx * 0.18f + 31f, wz * 0.18f + 7f);
                    float n3 = Mathf.PerlinNoise(wx * 0.9f + 5f, wz * 0.9f + 13f);
                    var c = Color.Lerp(grassA, grassB, n1 * 0.8f + n2 * 0.2f);
                    // Trilha principal diagonal (base a base) + trilhas laterais
                    float dDiag = DistToSegment(new Vector2(wx, wz), new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));
                    float dLeft = Mathf.Min(DistToSegment(new Vector2(wx, wz), new Vector2(a.X, a.Z), new Vector2(30f, 130f)), DistToSegment(new Vector2(wx, wz), new Vector2(30f, 130f), new Vector2(b.X, b.Z)));
                    float dRight = Mathf.Min(DistToSegment(new Vector2(wx, wz), new Vector2(a.X, a.Z), new Vector2(130f, 30f)), DistToSegment(new Vector2(wx, wz), new Vector2(130f, 30f), new Vector2(b.X, b.Z)));
                    float path = Mathf.Clamp01(1f - (Mathf.Min(dDiag, Mathf.Min(dLeft, dRight)) - 2.5f + (n2 - 0.5f) * 5f) / 4f);
                    c = Color.Lerp(c, dirt * (0.85f + n3 * 0.3f), path * 0.85f);
                    // Pátios das bases
                    float da = Vector2.Distance(new Vector2(wx, wz), new Vector2(a.X, a.Z));
                    float db = Vector2.Distance(new Vector2(wx, wz), new Vector2(b.X, b.Z));
                    c = Color.Lerp(c, crystalDust * (0.8f + n3 * 0.3f), Mathf.Clamp01(1f - (da - 10f + n2 * 6f) / 8f) * 0.55f);
                    c = Color.Lerp(c, voidDust * (0.8f + n3 * 0.3f), Mathf.Clamp01(1f - (db - 10f + n2 * 6f) / 8f) * 0.65f);
                    // Rochas / bloqueios
                    int tx = sim.Grid.TileX(wx), tz = sim.Grid.TileZ(wz);
                    if (sim.Grid.IsTerrainBlocked(tx, tz)) c = Color.Lerp(c, rock * (0.7f + n3 * 0.5f), 0.55f);
                    c *= 0.88f + n3 * 0.22f;
                    c.a = 1f;
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }

        // ── Estruturas 3D AAA (Base ANU + Base Arconde via Models/TerraNova/tn_rts_*) ──

        private static string ResolveDefaultTerraNovaBuildingPath(SquadBuildingDef def)
        {
            if (def == null) return TnRtsArchonBastionPath;
            switch (def.Id)
            {
                case SquadCatalog.ExpMain:
                case SquadCatalog.VoidMain:
                    return TnRtsNexusCorePath;
                case SquadCatalog.ExpBarracks:
                case SquadCatalog.VoidBarracks:
                    return TnRtsArchonBastionPath;
                case SquadCatalog.ExpTower:
                case SquadCatalog.VoidTower:
                    return TnRtsTurretPylonPath;
                case SquadCatalog.ExpSupply:
                case SquadCatalog.VoidSupply:
                    return TnColonyBeaconPath;
                case SquadCatalog.ExpForge:
                case SquadCatalog.VoidForge:
                    return HangarShipForgePath;
                case SquadCatalog.ExpSanctum:
                case SquadCatalog.VoidSanctum:
                    return TnAscensionPillarPath;
                case SquadConquestCatalog.ExpMineRefinery:
                case SquadConquestCatalog.VoidMineExtractor:
                    return TnCollectorRigPath;
                case SquadConquestCatalog.ExpShipHangar:
                case SquadConquestCatalog.VoidShipyard:
                    return TnBasePadPath;
                case SquadConquestCatalog.ExpMonsterDen:
                case SquadConquestCatalog.VoidMonsterPit:
                    return TnMagneticOrePodPath;
                default:
                    return TnRtsArchonBastionPath;
            }
        }

        /// <summary>
        /// Carrega o modelo 3D real da estrutura:
        /// 1) def.ModelPath (Terra Nova Stage01Props / Áurea-Nexo para Base ANU, ou Models/ArchonBase/* para Base Arconde)
        /// 2) Models/SquadBattle/Buildings/{id}
        /// 3) def.FallbackModelPath (Models/TerraNova/tn_rts_*)
        /// 4) Modelo AAA padrão de TerraNova (tn_rts_nexus_core / tn_rts_turret_pylon / tn_rts_archon_bastion).
        /// </summary>
        public static GameObject BuildBuildingVisual(SquadBuildingDef def, Transform parent)
        {
            var root = new GameObject("Visual_" + def.Id);
            root.transform.SetParent(parent, false);
            GameObject prefab = null;
            if (!string.IsNullOrEmpty(def.ModelPath))
                prefab = Resources.Load<GameObject>(def.ModelPath);
            if (prefab == null)
                prefab = Resources.Load<GameObject>("Models/SquadBattle/Buildings/" + def.Id);
            if (prefab == null && !string.IsNullOrEmpty(def.FallbackModelPath))
                prefab = Resources.Load<GameObject>(def.FallbackModelPath);
            if (prefab == null)
                prefab = Resources.Load<GameObject>(ResolveDefaultTerraNovaBuildingPath(def));

            float size = def.FootprintTiles * SquadGrid.TileSize;
            var teamCol = FactionColor(def.Faction);
            if (prefab != null)
            {
                var go = Object.Instantiate(prefab, root.transform);
                foreach (var col in go.GetComponentsInChildren<Collider>(true)) SafeDestroy(col);
                FitToFootprint(go.transform, size * 0.95f, def.ModelHeight);
            }
            else
            {
                bool isVoid = def.Faction == SquadFaction.Void;
                var hull = Lit(isVoid ? new Color(0.11f, 0.07f, 0.16f) : new Color(0.78f, 0.76f, 0.70f), 0.62f, 0.58f);
                CreateFallbackMeshObject("FallbackHull", root.transform, Vector3.zero, new Vector3(size * 0.78f, Mathf.Max(2.5f, def.ModelHeight), size * 0.78f), hull);
            }

            // Plinto octogonal AAA de leitura de facção ANU vs Arconde sob a construção
            var plinthPrefab = Resources.Load<GameObject>(TnRtsFactionPlinthPath);
            if (plinthPrefab != null)
            {
                var plinth = Object.Instantiate(plinthPrefab, root.transform);
                plinth.name = "FactionTrim";
                foreach (var col in plinth.GetComponentsInChildren<Collider>(true)) SafeDestroy(col);
                plinth.transform.localPosition = Vector3.zero;
                plinth.transform.localScale = new Vector3(size * 0.98f, 1.0f, size * 0.98f);
                var mpb = new MaterialPropertyBlock();
                foreach (var mr in plinth.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (mr == null) continue;
                    mr.GetPropertyBlock(mpb);
                    mpb.SetColor("_EmissionColor", teamCol * 1.4f);
                    mr.SetPropertyBlock(mpb);
                }
            }
            else
            {
                GroundQuad("FactionTrim", root.transform, size * 0.98f, Transparent(new Color(teamCol.r, teamCol.g, teamCol.b, 0.55f), RingTexture, true, 1), 0.03f);
            }

            return root;
        }

        public static void FitToFootprint(Transform t, float maxSize, float targetHeight)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float k = Mathf.Min(maxSize / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z)), targetHeight / Mathf.Max(0.01f, b.size.y) * 1.3f);
            t.localScale *= k;
            rs = t.GetComponentsInChildren<Renderer>();
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            t.position += new Vector3(t.parent.position.x - b.center.x, t.parent.position.y - b.min.y, t.parent.position.z - b.center.z);
        }

        public static void FitToHeight(Transform t, float targetHeight)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float k = targetHeight / Mathf.Max(0.01f, b.size.y);
            t.localScale *= k;
            rs = t.GetComponentsInChildren<Renderer>();
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            t.position += new Vector3(t.parent.position.x - b.center.x, t.parent.position.y - b.min.y, t.parent.position.z - b.center.z);
        }

        public static Texture2D LoadIcon(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (key.StartsWith("Textures/", System.StringComparison.OrdinalIgnoreCase) || key.StartsWith("UI/", System.StringComparison.OrdinalIgnoreCase))
            {
                var direct = Resources.Load<Texture2D>(key);
                if (direct != null) return direct;
            }
            var tex = Resources.Load<Texture2D>("UI/SquadBattle/Icons/" + key);
            if (tex != null || key.StartsWith("squad_", System.StringComparison.Ordinal)) return tex;
            // Habilidades de campeão reaproveitam os ícones das skills da campanha.
            try { return PlanetDiscover.Presentation.UI.CombatSkillIconResolver.Resolve(key); } catch { return null; }
        }
    }
}
