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
        public static readonly Color OrganicColor = new Color(0.24f, 0.92f, 0.48f);

        public static Color FactionColor(SquadFaction f) => f == SquadFaction.Expedition ? ExpeditionColor : f == SquadFaction.Void ? VoidColor : NeutralColor;
        public static Color FactionAccent(SquadFaction f) => f == SquadFaction.Expedition ? ExpeditionAccent : f == SquadFaction.Void ? VoidAccent : new Color(0.6f, 0.5f, 0.2f);

        private static Shader _lit, _unlit, _particles;
        private static readonly Dictionary<string, Material> _cache = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Material> _transparentCache = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Material> _emissionMaterialCache = new Dictionary<string, Material>();
        private static ulong _cachedGroundFieldKey;
        private static int _cachedGroundFieldRes;
        private static float[] _cachedGroundHeight;
        private static Texture2D _ring, _glow;
        private static Mesh _unitQuadMesh;
        private static Mesh _unitBoxMesh;
        private static Mesh _unitSphereMesh;

        public static void ClearStaticCaches()
        {
            foreach (var kv in _cache)
            {
                if (kv.Value != null) SafeDestroy(kv.Value);
            }
            _cache.Clear();

            foreach (var kv in _transparentCache)
            {
                if (kv.Value != null) SafeDestroy(kv.Value);
            }
            _transparentCache.Clear();

            foreach (var kv in _emissionMaterialCache)
            {
                if (kv.Value != null) SafeDestroy(kv.Value);
            }
            _emissionMaterialCache.Clear();

            _cachedGroundFieldKey = 0;
            _cachedGroundFieldRes = 0;
            _cachedGroundHeight = null;

            if (_ring != null) { SafeDestroy(_ring); _ring = null; }
            if (_glow != null) { SafeDestroy(_glow); _glow = null; }
            if (_unitQuadMesh != null) { SafeDestroy(_unitQuadMesh); _unitQuadMesh = null; }
            if (_unitBoxMesh != null) { SafeDestroy(_unitBoxMesh); _unitBoxMesh = null; }
            if (_unitSphereMesh != null) { SafeDestroy(_unitSphereMesh); _unitSphereMesh = null; }
            _lit = null;
            _unlit = null;
            _particles = null;
            SquadBattleModelVisuals.ClearStaticCaches();
        }

        public static Mesh SharedUnitSphereMesh
        {
            get
            {
                if (_unitSphereMesh != null) return _unitSphereMesh;
                const int rings = 10;
                const int segs = 16;
                var verts = new List<Vector3>((rings + 1) * (segs + 1));
                var norms = new List<Vector3>((rings + 1) * (segs + 1));
                var uvs = new List<Vector2>((rings + 1) * (segs + 1));
                var tris = new List<int>(rings * segs * 6);
                for (int r = 0; r <= rings; r++)
                {
                    float v = r / (float)rings;
                    float phi = v * Mathf.PI;
                    float sp = Mathf.Sin(phi);
                    float cp = Mathf.Cos(phi);
                    for (int s = 0; s <= segs; s++)
                    {
                        float u = s / (float)segs;
                        float theta = u * Mathf.PI * 2f;
                        var n = new Vector3(sp * Mathf.Cos(theta), cp, sp * Mathf.Sin(theta));
                        verts.Add(n * 0.5f);
                        norms.Add(n);
                        uvs.Add(new Vector2(u, v));
                    }
                }
                int stride = segs + 1;
                for (int r = 0; r < rings; r++)
                {
                    for (int s = 0; s < segs; s++)
                    {
                        int a = r * stride + s;
                        int b = a + stride;
                        tris.Add(a); tris.Add(a + 1); tris.Add(b);
                        tris.Add(a + 1); tris.Add(b + 1); tris.Add(b);
                    }
                }
                var m = new Mesh { name = "SquadSharedUnitSphere" };
                m.SetVertices(verts);
                m.SetNormals(norms);
                m.SetUVs(0, uvs);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                _unitSphereMesh = m;
                return _unitSphereMesh;
            }
        }

        // ── Modelos Drive PBR ANU (Models/SquadBattle/Base/) ──
        public const string AnuCitadelPath = "Models/SquadBattle/Base/anu_citadel";
        public const string AnuBarracksPath = "Models/SquadBattle/Base/anu_barracks";
        public const string AnuDefenseTurretPath = "Models/SquadBattle/Base/anu_defense_turret";
        public const string AnuSupplyPylonPath = "Models/SquadBattle/Base/anu_supply_pylon";
        public const string AnuForgePath = "Models/SquadBattle/Base/anu_forge";
        public const string AnuAstralLyceumPath = "Models/SquadBattle/Base/anu_astral_lyceum";
        public const string AnuMineRefineryPath = "Models/SquadBattle/Base/anu_mine_refinery";
        public const string AnuShipHangarPath = "Models/SquadBattle/Base/anu_ship_hangar";
        public const string AnuMonsterSanctuaryPath = "Models/SquadBattle/Base/anu_monster_sanctuary";
        public const string AnuRelayBeaconPath = "Models/SquadBattle/Base/anu_relay_beacon";
        public const string AnuSpireTowerPath = "Models/SquadBattle/Base/anu_spire_tower";
        public const string AnuAstralShrinePath = "Models/SquadBattle/Base/anu_astral_shrine";

        public const string AnuBarricadePath = "Models/SquadBattle/Base/Props/anu_barricade";
        public const string AnuBridgePath = "Models/SquadBattle/Base/Props/anu_bridge";
        public const string AnuCrystalBrazierPath = "Models/SquadBattle/Base/Props/anu_crystal_brazier";
        public const string AnuFloorTilePath = "Models/SquadBattle/Base/Props/anu_floor_tile";
        public const string AnuGatehousePath = "Models/SquadBattle/Base/Props/anu_gatehouse";
        public const string AnuGuardianStatuePath = "Models/SquadBattle/Base/Props/anu_guardian_statue";
        public const string AnuWallCornerTowerPath = "Models/SquadBattle/Base/Props/anu_wall_corner_tower";
        public const string AnuWallStraightPath = "Models/SquadBattle/Base/Props/anu_wall_straight";
        public const string AnuWarBannerPath = "Models/SquadBattle/Base/Props/anu_war_banner";

        // ── Modelos Drive PBR Arconde & Props Neutros (Models/ArchonBase/) ──
        public const string ArchonCathedralCitadelPath = "Models/ArchonBase/archon_cathedral_citadel";
        public const string ArchonLegionCryptPath = "Models/ArchonBase/archon_legion_crypt";
        public const string ArchonCrimsonSpireTowerPath = "Models/ArchonBase/archon_crimson_spire_tower";
        public const string ArchonVoidPylonPath = "Models/ArchonBase/archon_void_pylon";
        public const string ArchonWarObeliskPath = "Models/ArchonBase/archon_war_obelisk";
        public const string ArchonGeneralsAltarPath = "Models/ArchonBase/archon_generals_altar";
        public const string ArchonDarkExtractorPath = "Models/ArchonBase/archon_dark_extractor";
        public const string ArchonStarshipDockPath = "Models/ArchonBase/archon_starship_dock";
        public const string ArchonMonsterAbyssPitPath = "Models/ArchonBase/archon_monster_abyss_pit";
        public const string ArchonCitadelPortalPath = "Models/ArchonBase/archon_citadel_portal";
        public const string ArchonDockBeaconPath = "Models/ArchonBase/archon_dock_beacon";

        public const string ArchonBarricadePath = "Models/ArchonBase/Props/archon_barricade";
        public const string ArchonBridgePath = "Models/ArchonBase/Props/archon_bridge";
        public const string ArchonCrimsonBrazierPath = "Models/ArchonBase/Props/archon_crimson_brazier";
        public const string ArchonCrimsonCrystalNodePath = "Models/ArchonBase/Props/archon_crimson_crystal_node";
        public const string ArchonDarkCitadelSpirePath = "Models/ArchonBase/Props/archon_dark_citadel_spire";
        public const string ArchonDefenseTurretPath = "Models/ArchonBase/Props/archon_defense_turret";
        public const string ArchonFloorTilePath = "Models/ArchonBase/Props/archon_floor_tile";
        public const string ArchonGuardianStatuePath = "Models/ArchonBase/Props/archon_guardian_statue";
        public const string ArchonWallStraightPath = "Models/ArchonBase/Props/archon_wall_straight";
        public const string ArchonWallTowerPath = "Models/ArchonBase/Props/archon_wall_tower";
        public const string ArchonWarBannerPath = "Models/ArchonBase/Props/archon_war_banner";

        public const string PropCreepCampRingPath = "Models/ArchonBase/Props/prop_creep_camp_ring";
        public const string PropRuinedMonolithPath = "Models/ArchonBase/Props/prop_ruined_monolith";
        public const string ResourceOrganicSporeNodePath = "Models/ArchonBase/Props/resource_organic_spore_node";

        // ── Fallbacks legados Terra Nova / Hangar ──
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

        private struct GroundBiomeColors
        {
            public Color GroundA;
            public Color GroundB;
            public Color Road;
            public Color RoadShoulder;
            public Color Rock;
            public Color Basin;
            public Color AnuDust;
            public Color VoidDust;
            public Color AccentFleck;
        }

        private struct GroundCrater
        {
            public Vector2 Center;
            public float Radius;
            public float Depth;
        }

        private static Color ToUnityColor(SquadRgbFloat rgb) => new Color(rgb.R, rgb.G, rgb.B, 1f);

        private static int StableGroundSeed(SquadBattleSim sim, SquadMapLayout map)
        {
            string key = (sim?.ActiveTheater?.PlanetId ?? "default") + "_" + (sim?.ActiveTheater?.LayoutKind.ToString() ?? "Fenda");
            unchecked
            {
                uint h = 2166136261u;
                for (int i = 0; i < key.Length; i++) { h ^= key[i]; h *= 16777619u; }
                h ^= (uint)Mathf.RoundToInt(map != null ? map.WorldSize : 168f) * 397u;
                return (int)(h & 0x7FFFFFFFu);
            }
        }

        private static GroundBiomeColors ResolveGroundBiomeColors(SquadPlanetTheaterSpec theater)
        {
            var layout = theater != null ? theater.LayoutKind : SquadTheaterLayoutKind.FendaDeAurora;
            var p = theater != null ? theater.Palette : null;
            Color ga = p != null ? ToUnityColor(p.Ground) : new Color(0.18f, 0.31f, 0.25f);
            Color gb = p != null ? ToUnityColor(p.GroundAlt) : new Color(0.26f, 0.40f, 0.28f);
            Color rock = p != null ? ToUnityColor(p.Rock) : new Color(0.25f, 0.26f, 0.29f);
            Color crys = p != null ? ToUnityColor(p.Crystal) : new Color(0.30f, 0.78f, 0.80f);
            Color fog = p != null ? ToUnityColor(p.Fog) : new Color(0.16f, 0.24f, 0.26f);
            Color light = p != null ? ToUnityColor(p.Light) : new Color(0.95f, 0.94f, 0.86f);

            Color road;
            Color basin;
            Color accent = crys;
            switch (layout)
            {
                case SquadTheaterLayoutKind.ArquipelagoAbissal:
                    road = Color.Lerp(rock, new Color(0.46f, 0.56f, 0.58f), 0.52f);
                    basin = Color.Lerp(fog, crys, 0.42f) * 0.72f;
                    break;
                case SquadTheaterLayoutKind.CaldeiraVulcanica:
                    road = Color.Lerp(rock, new Color(0.36f, 0.26f, 0.22f), 0.50f);
                    basin = Color.Lerp(new Color(0.10f, 0.06f, 0.06f), crys, 0.24f);
                    accent = new Color(1.00f, 0.38f, 0.14f);
                    break;
                case SquadTheaterLayoutKind.LabirintoPrismas:
                    road = Color.Lerp(rock, light, 0.34f);
                    basin = Color.Lerp(fog, crys, 0.22f) * 0.65f;
                    break;
                case SquadTheaterLayoutKind.CanyonDunas:
                    road = Color.Lerp(gb, new Color(0.68f, 0.54f, 0.36f), 0.58f);
                    basin = Color.Lerp(gb, rock, 0.55f) * 0.74f;
                    break;
                case SquadTheaterLayoutKind.CidadelaEclipse:
                    road = Color.Lerp(rock, new Color(0.30f, 0.26f, 0.36f), 0.45f);
                    basin = Color.Lerp(fog, new Color(0.24f, 0.10f, 0.22f), 0.55f) * 0.68f;
                    accent = new Color(0.86f, 0.24f, 0.44f);
                    break;
                default: // FendaDeAurora
                    road = Color.Lerp(new Color(0.44f, 0.35f, 0.25f), gb, 0.24f);
                    basin = Color.Lerp(ga, fog, 0.48f) * 0.70f;
                    break;
            }

            return new GroundBiomeColors
            {
                GroundA = ga,
                GroundB = gb,
                Road = road,
                RoadShoulder = Color.Lerp(road, rock, 0.52f) * 0.88f,
                Rock = rock,
                Basin = basin,
                AnuDust = Color.Lerp(crys, new Color(0.34f, 0.66f, 0.76f), 0.40f),
                VoidDust = Color.Lerp(new Color(0.34f, 0.14f, 0.36f), rock, 0.30f),
                AccentFleck = accent
            };
        }

        private static List<(Vector2 A, Vector2 B)> BuildRoadSegments(SquadBattleSim sim, SquadMapLayout map)
        {
            var segs = new List<(Vector2, Vector2)>(48);
            if (map == null) return segs;
            float w = map.WorldSize;
            var a = new Vector2(map.ExpeditionStart.X, map.ExpeditionStart.Z);
            var b = new Vector2(map.VoidStart.X, map.VoidStart.Z);
            var mid = new Vector2(w * 0.5f, w * 0.5f);

            void AddQuadratic(Vector2 p0, Vector2 ctrl, Vector2 p2, int steps)
            {
                Vector2 prev = p0;
                for (int i = 1; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    float u = 1f - t;
                    Vector2 cur = u * u * p0 + 2f * u * t * ctrl + t * t * p2;
                    segs.Add((prev, cur));
                    prev = cur;
                }
            }

            // Estrada central ligeiramente curvada ligando as bases reais
            Vector2 midBias = new Vector2((b.y - a.y), -(b.x - a.x)).normalized * (w * 0.03f);
            AddQuadratic(a, mid + midBias, b, 14);

            // Estradas laterais em spline passando pelas coordenadas REAIS dos relés
            bool usedRelays = false;
            if (sim != null && sim.Relays != null && sim.Relays.Count > 0)
            {
                for (int i = 0; i < sim.Relays.Count; i++)
                {
                    var r = sim.Relays[i];
                    if (r == null) continue;
                    usedRelays = true;
                    var rp = new Vector2(r.Pos.X, r.Pos.Z);
                    Vector2 outDir = (rp - mid).sqrMagnitude > 1f ? (rp - mid).normalized : Vector2.up;
                    Vector2 ctrlA = Vector2.Lerp(a, rp, 0.5f) + outDir * (w * 0.06f);
                    Vector2 ctrlB = Vector2.Lerp(rp, b, 0.5f) + outDir * (w * 0.06f);
                    AddQuadratic(a, ctrlA, rp, 10);
                    AddQuadratic(rp, ctrlB, b, 10);
                }
            }

            if (!usedRelays)
            {
                Vector2 left = new Vector2(w * 0.20f, w * 0.78f);
                Vector2 right = new Vector2(w * 0.78f, w * 0.20f);
                AddQuadratic(a, Vector2.Lerp(a, left, 0.5f) + new Vector2(-w * 0.05f, w * 0.04f), left, 8);
                AddQuadratic(left, Vector2.Lerp(left, b, 0.5f) + new Vector2(-w * 0.04f, w * 0.05f), b, 8);
                AddQuadratic(a, Vector2.Lerp(a, right, 0.5f) + new Vector2(w * 0.04f, -w * 0.05f), right, 8);
                AddQuadratic(right, Vector2.Lerp(right, b, 0.5f) + new Vector2(w * 0.05f, -w * 0.04f), b, 8);
            }
            return segs;
        }

        private static float[] BuildRoadDistanceGrid(List<(Vector2 A, Vector2 B)> segs, float worldW, float worldH, int gridRes)
        {
            var grid = new float[gridRes * gridRes];
            for (int y = 0; y < gridRes; y++)
            {
                float wz = (y + 0.5f) / gridRes * worldH;
                for (int x = 0; x < gridRes; x++)
                {
                    float wx = (x + 0.5f) / gridRes * worldW;
                    var p = new Vector2(wx, wz);
                    float minSqr = float.MaxValue;
                    for (int i = 0; i < segs.Count; i++)
                    {
                        float dSqr = SqrDistToSegment(p, segs[i].A, segs[i].B);
                        if (dSqr < minSqr) minSqr = dSqr;
                    }
                    grid[y * gridRes + x] = segs.Count > 0 ? Mathf.Sqrt(minSqr) : 9999f;
                }
            }
            return grid;
        }

        private static float SampleGridBilinear(float[] grid, int res, float u, float v)
        {
            float fx = Mathf.Clamp(u * res - 0.5f, 0f, res - 1.001f);
            float fy = Mathf.Clamp(v * res - 0.5f, 0f, res - 1.001f);
            int x0 = (int)fx, y0 = (int)fy;
            int x1 = Mathf.Min(res - 1, x0 + 1), y1 = Mathf.Min(res - 1, y0 + 1);
            float tx = fx - x0, ty = fy - y0;
            float a = Mathf.Lerp(grid[y0 * res + x0], grid[y0 * res + x1], tx);
            float b = Mathf.Lerp(grid[y1 * res + x0], grid[y1 * res + x1], tx);
            return Mathf.Lerp(a, b, ty);
        }

        private static List<GroundCrater> BuildGroundCraters(SquadMapLayout map, int seed)
        {
            var list = new List<GroundCrater>(7);
            if (map == null) return list;
            float w = map.WorldSize;
            float h = map.HeightTiles > 0 ? map.HeightTiles * SquadGrid.TileSize : w;
            var a = new Vector2(map.ExpeditionStart.X, map.ExpeditionStart.Z);
            var b = new Vector2(map.VoidStart.X, map.VoidStart.Z);
            var rng = new System.Random(seed ^ 0x51C39);
            int attempts = 0;
            while (list.Count < 7 && attempts++ < 80)
            {
                var c = new Vector2(
                    Mathf.Lerp(w * 0.14f, w * 0.86f, (float)rng.NextDouble()),
                    Mathf.Lerp(h * 0.14f, h * 0.86f, (float)rng.NextDouble()));
                if (Vector2.Distance(c, a) < 26f || Vector2.Distance(c, b) < 26f) continue;
                list.Add(new GroundCrater
                {
                    Center = c,
                    Radius = Mathf.Lerp(6.5f, 13.5f, (float)rng.NextDouble()),
                    Depth = Mathf.Lerp(0.45f, 0.90f, (float)rng.NextDouble())
                });
            }
            return list;
        }

        private static float SampleCraterDelta(List<GroundCrater> craters, Vector2 p, out float rimMask, out float basinMask)
        {
            float delta = 0f;
            rimMask = 0f;
            basinMask = 0f;
            for (int i = 0; i < craters.Count; i++)
            {
                var cr = craters[i];
                float maxR = cr.Radius * 1.45f;
                float dx = p.x - cr.Center.x;
                float dy = p.y - cr.Center.y;
                float sqr = dx * dx + dy * dy;
                if (sqr >= maxR * maxR) continue;
                float d = Mathf.Sqrt(sqr) / cr.Radius;
                float pit = Mathf.Clamp01(1f - d * d);
                float rimT = (d - 1.0f) / 0.22f;
                float rim = Mathf.Exp(-(rimT * rimT));
                delta += (-pit * cr.Depth + rim * cr.Depth * 0.42f);
                if (pit > basinMask) basinMask = pit;
                if (rim > rimMask) rimMask = rim;
            }
            return delta;
        }

        private static float Fbm3(float x, float y, float seedOffset)
        {
            float a = Mathf.PerlinNoise(x + seedOffset, y + seedOffset * 0.37f);
            float b = Mathf.PerlinNoise(x * 2.13f + 19.7f + seedOffset, y * 2.13f + 7.3f);
            float c = Mathf.PerlinNoise(x * 4.7f + 53.1f, y * 4.7f + 31.9f + seedOffset);
            return a * 0.56f + b * 0.30f + c * 0.14f;
        }

        private const string GroundTexturesDir = "Textures/SquadBattle/";

        /// <summary>Caminho em Resources da textura difusa PBR autorada para o layout (sem extensão .png).</summary>
        public static string GroundTextureResourcePath(SquadTheaterLayoutKind layout)
            => GroundTexturesDir + "Ground_" + layout;

        /// <summary>Caminho em Resources do normal map PBR autorado para o layout (sem extensão .png).</summary>
        public static string GroundNormalResourcePath(SquadTheaterLayoutKind layout)
            => GroundTexturesDir + "Ground_" + layout + "_normal";

        /// <summary>Carrega a textura difusa PBR autorada em Resources/Textures/SquadBattle/Ground_&lt;Layout&gt;.png, se existir.</summary>
        public static Texture2D LoadAuthoredGroundTexture(SquadTheaterLayoutKind layout)
            => Resources.Load<Texture2D>(GroundTextureResourcePath(layout));

        /// <summary>Carrega o normal map PBR autorado em Resources/Textures/SquadBattle/Ground_&lt;Layout&gt;_normal.png, se existir.</summary>
        public static Texture2D LoadAuthoredGroundNormalMap(SquadTheaterLayoutKind layout)
            => Resources.Load<Texture2D>(GroundNormalResourcePath(layout));

        /// <summary>Indica se existe textura difusa PBR autorada em Resources para o layout.</summary>
        public static bool HasAuthoredGroundTexture(SquadTheaterLayoutKind layout)
            => LoadAuthoredGroundTexture(layout) != null;

        private static SquadTheaterLayoutKind ResolveGroundLayout(SquadBattleSim sim)
            => sim?.ActiveTheater != null ? sim.ActiveTheater.LayoutKind : SquadTheaterLayoutKind.FendaDeAurora;

        private static void ResolveGroundWorldSize(SquadBattleSim sim, SquadMapLayout map, out float worldW, out float worldH)
        {
            if (sim?.Grid != null)
            {
                worldW = Mathf.Max(1f, sim.Grid.WorldWidth);
                worldH = Mathf.Max(1f, sim.Grid.WorldHeight);
                return;
            }
            worldW = map != null ? Mathf.Max(1f, map.WorldSize) : 168f;
            worldH = (map != null && map.HeightTiles > 0) ? Mathf.Max(1f, map.HeightTiles * SquadGrid.TileSize) : worldW;
        }

        private static Texture2D CloneGroundTextureOwned(Texture2D source, string cloneName, bool linear, bool allowGpuBlit)
        {
            if (source == null) return null;
            if (source.isReadable
                && (source.format == TextureFormat.RGBA32 || source.format == TextureFormat.RGB24 || source.format == TextureFormat.ARGB32))
            {
                var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, true, linear)
                {
                    name = cloneName,
                    wrapMode = source.wrapMode,
                    anisoLevel = 4
                };
                copy.SetPixels32(source.GetPixels32());
                copy.Apply(true, false);
                return copy;
            }

            if (allowGpuBlit && !linear && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                int w = source.width;
                int h = source.height;
                var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                var prev = RenderTexture.active;
                try
                {
                    Graphics.Blit(source, rt);
                    RenderTexture.active = rt;
                    var copy = new Texture2D(w, h, TextureFormat.RGBA32, true, false)
                    {
                        name = cloneName,
                        wrapMode = source.wrapMode,
                        anisoLevel = 4
                    };
                    copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    copy.Apply(true, false);
                    return copy;
                }
                finally
                {
                    RenderTexture.active = prev;
                    RenderTexture.ReleaseTemporary(rt);
                }
            }

            return null;
        }

        private static ulong ComputeGroundFieldKey(SquadBattleSim sim, SquadMapLayout map, int seed, float worldW, float worldH)
        {
            unchecked
            {
                ulong h = 14695981039346656037ul;
                void Mix(int v) { h ^= (ulong)(uint)v; h *= 1099511628211ul; }
                Mix(seed);
                Mix(Mathf.RoundToInt(worldW * 100f));
                Mix(Mathf.RoundToInt(worldH * 100f));
                if (map != null)
                {
                    Mix(Mathf.RoundToInt(map.ExpeditionStart.X * 100f));
                    Mix(Mathf.RoundToInt(map.ExpeditionStart.Z * 100f));
                    Mix(Mathf.RoundToInt(map.VoidStart.X * 100f));
                    Mix(Mathf.RoundToInt(map.VoidStart.Z * 100f));
                }
                if (sim?.Relays != null)
                {
                    Mix(sim.Relays.Count);
                    for (int i = 0; i < sim.Relays.Count; i++)
                    {
                        var r = sim.Relays[i];
                        if (r == null) continue;
                        Mix(Mathf.RoundToInt(r.Pos.X * 100f));
                        Mix(Mathf.RoundToInt(r.Pos.Z * 100f));
                    }
                }
                if (sim?.Grid != null)
                {
                    int gw = sim.Grid.Width;
                    int gh = sim.Grid.Height;
                    Mix(gw);
                    Mix(gh);
                    for (int z = 0; z < gh; z++)
                        for (int x = 0; x < gw; x++)
                            if (sim.Grid.IsTerrainBlocked(x, z))
                                Mix((z << 12) ^ x);
                }
                return h;
            }
        }

        private static float[] BuildProceduralGroundField(
            SquadBattleSim sim,
            SquadMapLayout map,
            int fieldRes,
            int seed,
            float worldW,
            float worldH,
            ulong fieldKey,
            bool buildDiffuse,
            out Color32[] baseDiffuse)
        {
            float seedOff = (seed % 1000) * 0.17f;
            var cols = buildDiffuse ? ResolveGroundBiomeColors(sim?.ActiveTheater) : default;
            var segs = BuildRoadSegments(sim, map);
            const int distRes = 128;
            var distGrid = BuildRoadDistanceGrid(segs, worldW, worldH, distRes);
            var craters = BuildGroundCraters(map, seed);

            var a = map != null ? new Vector2(map.ExpeditionStart.X, map.ExpeditionStart.Z) : new Vector2(24f, 24f);
            var b = map != null ? new Vector2(map.VoidStart.X, map.VoidStart.Z) : new Vector2(worldW - 24f, worldH - 24f);

            var height = new float[fieldRes * fieldRes];
            baseDiffuse = buildDiffuse ? new Color32[fieldRes * fieldRes] : null;
            var grid = sim?.Grid;

            for (int y = 0; y < fieldRes; y++)
            {
                float v = (y + 0.5f) / fieldRes;
                float wz = v * worldH;
                int row = y * fieldRes;
                for (int x = 0; x < fieldRes; x++)
                {
                    float u = (x + 0.5f) / fieldRes;
                    float wx = u * worldW;
                    var wp = new Vector2(wx, wz);

                    float warpX = (Mathf.PerlinNoise(wx * 0.032f + seedOff, wz * 0.032f) - 0.5f) * 9.0f;
                    float warpZ = (Mathf.PerlinNoise(wx * 0.032f + 41.3f, wz * 0.032f + seedOff) - 0.5f) * 9.0f;
                    float macro = Fbm3((wx + warpX) * 0.038f, (wz + warpZ) * 0.038f, seedOff);
                    float detail = Fbm3(wx * 0.22f, wz * 0.22f, seedOff + 13.7f);
                    float strata = 0.5f + 0.5f * Mathf.Sin((wx * 0.11f + wz * 0.09f) + macro * 6.0f);
                    float rockMask = Mathf.Clamp01((detail - 0.58f) * 1.45f);

                    float craterDelta = SampleCraterDelta(craters, wp, out float rimMask, out float basinMask);

                    float roadDist = SampleGridBilinear(distGrid, distRes, u, v) + (detail - 0.5f) * 2.4f;
                    float shoulder = Mathf.Clamp01(1f - (roadDist - 4.2f) / 3.4f);
                    float roadCore = Mathf.Clamp01(1f - (roadDist - 2.1f) / 2.2f);

                    float da = Vector2.Distance(wp, a);
                    float db = Vector2.Distance(wp, b);
                    float anuPad = Mathf.Clamp01(1f - (da - 10.5f + detail * 5.2f) / 9.5f);
                    float voidPad = Mathf.Clamp01(1f - (db - 10.5f + detail * 5.2f) / 9.5f);

                    float vein = Mathf.Clamp01(1f - Mathf.Abs(detail - 0.50f) / 0.032f) * Mathf.Clamp01((macro - 0.46f) * 3.0f);
                    bool isBlocked = grid != null && grid.IsTerrainBlocked(grid.TileX(wx), grid.TileZ(wz));

                    float h = macro * 0.52f
                        + detail * 0.18f
                        + rockMask * (0.18f + strata * 0.12f)
                        + craterDelta
                        - roadCore * 0.28f
                        - shoulder * 0.08f
                        + (anuPad + voidPad) * 0.06f
                        - vein * 0.08f;
                    if (isBlocked) h += 0.48f + strata * 0.18f;
                    height[row + x] = h;

                    if (buildDiffuse)
                    {
                        var c = Color.Lerp(cols.GroundA, cols.GroundB, Mathf.Clamp01(macro * 0.78f + detail * 0.22f));
                        c = Color.Lerp(c, cols.Rock * (0.85f + strata * 0.28f), rockMask);
                        c = Color.Lerp(c, cols.Basin, basinMask * 0.58f);
                        c = Color.Lerp(c, cols.Rock * 1.18f, rimMask * 0.42f);
                        c = Color.Lerp(c, cols.RoadShoulder, shoulder * 0.55f);
                        c = Color.Lerp(c, cols.Road, roadCore * 0.86f);
                        c = Color.Lerp(c, cols.AnuDust, anuPad * 0.58f);
                        c = Color.Lerp(c, cols.VoidDust, voidPad * 0.65f);
                        c = Color.Lerp(c, cols.AccentFleck * 0.90f, vein * 0.22f);
                        if (isBlocked)
                            c = Color.Lerp(c, cols.Rock * (0.68f + strata * 0.35f), 0.68f);
                        c.a = 1f;
                        baseDiffuse[row + x] = c;
                    }
                }
            }

            _cachedGroundFieldKey = fieldKey;
            _cachedGroundFieldRes = fieldRes;
            _cachedGroundHeight = height;
            return height;
        }

        /// <summary>
        /// Retorna a textura difusa do terreno (prioriza PBR autorado em Resources/Textures/SquadBattle/Ground_&lt;Layout&gt;.png).
        /// Esta sobrecarga transfere propriedade ao chamador (seguro para SafeDestroy e GetPixelBilinear).
        /// </summary>
        public static Texture2D BuildGroundTexture(SquadBattleSim sim, SquadMapLayout map, int size = 1024)
            => BuildGroundTextureInternal(sim, map, size, allowBorrowedAsset: false, out _);

        /// <summary>
        /// Retorna a textura difusa do terreno (prioriza PBR autorado). Quando <paramref name="ownsTexture"/> for false,
        /// o retorno é um asset compartilhado de Resources e NÃO deve ser destruído pelo chamador.
        /// </summary>
        public static Texture2D BuildGroundTexture(SquadBattleSim sim, SquadMapLayout map, int size, out bool ownsTexture)
            => BuildGroundTextureInternal(sim, map, size, allowBorrowedAsset: true, out ownsTexture);

        private static Texture2D BuildGroundTextureInternal(SquadBattleSim sim, SquadMapLayout map, int size, bool allowBorrowedAsset, out bool ownsTexture)
        {
            size = Mathf.Max(16, size);
            var layout = ResolveGroundLayout(sim);
            var authored = LoadAuthoredGroundTexture(layout);
            if (authored != null)
            {
                if (allowBorrowedAsset && authored.isReadable)
                {
                    ownsTexture = false;
                    return authored;
                }
                var clone = CloneGroundTextureOwned(authored, "SquadGround_" + layout, linear: false, allowGpuBlit: true);
                if (clone != null)
                {
                    ownsTexture = true;
                    return clone;
                }
            }

            ownsTexture = true;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "SquadGround", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            var px = new Color32[size * size];
            ResolveGroundWorldSize(sim, map, out float worldW, out float worldH);
            int seed = StableGroundSeed(sim, map);
            ulong fieldKey = ComputeGroundFieldKey(sim, map, seed, worldW, worldH);
            int fieldRes = Mathf.Clamp(size, 64, 512);

            BuildProceduralGroundField(sim, map, fieldRes, seed, worldW, worldH, fieldKey, buildDiffuse: true, out var baseDiffuse);

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                float wz = v * worldH;
                float fy = Mathf.Clamp(v * fieldRes - 0.5f, 0f, fieldRes - 1.001f);
                int y0 = (int)fy;
                int y1 = Mathf.Min(fieldRes - 1, y0 + 1);
                float ty = fy - y0;
                int row0 = y0 * fieldRes;
                int row1 = y1 * fieldRes;
                int outRow = y * size;
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float wx = u * worldW;
                    float fx = Mathf.Clamp(u * fieldRes - 0.5f, 0f, fieldRes - 1.001f);
                    int x0 = (int)fx;
                    int x1 = Mathf.Min(fieldRes - 1, x0 + 1);
                    float tx = fx - x0;

                    Color32 c00 = baseDiffuse[row0 + x0];
                    Color32 c10 = baseDiffuse[row0 + x1];
                    Color32 c01 = baseDiffuse[row1 + x0];
                    Color32 c11 = baseDiffuse[row1 + x1];

                    float r0 = c00.r + (c10.r - c00.r) * tx;
                    float g0 = c00.g + (c10.g - c00.g) * tx;
                    float b0 = c00.b + (c10.b - c00.b) * tx;
                    float r1 = c01.r + (c11.r - c01.r) * tx;
                    float g1 = c01.g + (c11.g - c01.g) * tx;
                    float b1 = c01.b + (c11.b - c01.b) * tx;

                    float r = r0 + (r1 - r0) * ty;
                    float g = g0 + (g1 - g0) * ty;
                    float b = b0 + (b1 - b0) * ty;

                    float micro = Mathf.PerlinNoise(wx * 0.95f + 5.1f, wz * 0.95f + 17.3f);
                    float edgeDist = Mathf.Min(Mathf.Min(wx, worldW - wx), Mathf.Min(wz, worldH - wz));
                    float borderShade = Mathf.Clamp01(edgeDist / 12f);
                    float shade = Mathf.Lerp(0.70f, 1.0f, borderShade) * (0.90f + micro * 0.18f);

                    px[outRow + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(r * shade), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(g * shade), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(b * shade), 0, 255),
                        255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        /// <summary>
        /// Retorna o normal map em espaço tangente do terreno (prioriza Resources/Textures/SquadBattle/Ground_&lt;Layout&gt;_normal.png;
        /// fallback procedural reutiliza o mesmo campo de altura do difuso para alinhamento exato).
        /// </summary>
        public static Texture2D BuildGroundNormalMap(SquadBattleSim sim, SquadMapLayout map, int size = 512, float strength = 2.4f)
            => BuildGroundNormalMapInternal(sim, map, size, strength, allowBorrowedAsset: false, out _);

        /// <summary>
        /// Retorna o normal map do terreno (prioriza PBR autorado). Quando <paramref name="ownsTexture"/> for false,
        /// o retorno é um asset compartilhado de Resources (preserva compressão DXT5nm/NormalMap) e NÃO deve ser destruído.
        /// </summary>
        public static Texture2D BuildGroundNormalMap(SquadBattleSim sim, SquadMapLayout map, int size, float strength, out bool ownsTexture)
            => BuildGroundNormalMapInternal(sim, map, size, strength, allowBorrowedAsset: true, out ownsTexture);

        private static Texture2D BuildGroundNormalMapInternal(SquadBattleSim sim, SquadMapLayout map, int size, float strength, bool allowBorrowedAsset, out bool ownsTexture)
        {
            size = Mathf.Max(16, size);
            var layout = ResolveGroundLayout(sim);
            var authored = LoadAuthoredGroundNormalMap(layout);
            if (authored != null)
            {
                if (allowBorrowedAsset)
                {
                    ownsTexture = false;
                    return authored;
                }
                var clone = CloneGroundTextureOwned(authored, "SquadGroundNormal_" + layout, linear: true, allowGpuBlit: false);
                if (clone != null)
                {
                    ownsTexture = true;
                    return clone;
                }
            }

            ownsTexture = true;
            ResolveGroundWorldSize(sim, map, out float worldW, out float worldH);
            int seed = StableGroundSeed(sim, map);
            ulong fieldKey = ComputeGroundFieldKey(sim, map, seed, worldW, worldH);

            float[] fieldHeight;
            int fieldRes;
            if (_cachedGroundHeight != null && _cachedGroundFieldKey == fieldKey && _cachedGroundFieldRes > 0)
            {
                fieldHeight = _cachedGroundHeight;
                fieldRes = _cachedGroundFieldRes;
            }
            else
            {
                fieldRes = Mathf.Clamp(size, 64, 512);
                fieldHeight = BuildProceduralGroundField(sim, map, fieldRes, seed, worldW, worldH, fieldKey, buildDiffuse: false, out _);
            }

            var height = new float[size * size];
            bool exactMatch = fieldRes == size;
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                float wz = v * worldH;
                int row = y * size;
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float wx = u * worldW;
                    float baseH = exactMatch ? fieldHeight[row + x] : SampleGridBilinear(fieldHeight, fieldRes, u, v);
                    float micro = Mathf.PerlinNoise(wx * 0.95f + 5.1f, wz * 0.95f + 17.3f);
                    height[row + x] = baseH + micro * 0.035f;
                }
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, linear: true) { name = "SquadGroundNormal", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                int ym = Mathf.Max(0, y - 1);
                int yp = Mathf.Min(size - 1, y + 1);
                int row = y * size;
                int rowM = ym * size;
                int rowP = yp * size;
                for (int x = 0; x < size; x++)
                {
                    int xm = Mathf.Max(0, x - 1);
                    int xp = Mathf.Min(size - 1, x + 1);
                    float dx = (height[row + xp] - height[row + xm]) * strength;
                    float dy = (height[rowP + x] - height[rowM + x]) * strength;
                    var n = new Vector3(-dx, -dy, 1f).normalized;
                    px[row + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255f), 0, 255),
                        255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        private static float SqrDistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            var d = p - (a + ab * t);
            return d.sqrMagnitude;
        }

        // ── Estruturas 3D AAA (Base ANU + Base Arconde via Models/TerraNova/tn_rts_*) ──

        private static string ResolveDefaultTerraNovaBuildingPath(SquadBuildingDef def)
        {
            if (def == null) return AnuCitadelPath;
            switch (def.Id)
            {
                case SquadCatalog.ExpMain: return AnuCitadelPath;
                case SquadCatalog.VoidMain: return ArchonCathedralCitadelPath;
                case SquadCatalog.ExpBarracks: return AnuBarracksPath;
                case SquadCatalog.VoidBarracks: return ArchonLegionCryptPath;
                case SquadCatalog.ExpTower: return AnuDefenseTurretPath;
                case SquadCatalog.VoidTower: return ArchonCrimsonSpireTowerPath;
                case SquadCatalog.ExpSupply: return AnuSupplyPylonPath;
                case SquadCatalog.VoidSupply: return ArchonVoidPylonPath;
                case SquadCatalog.ExpForge: return AnuForgePath;
                case SquadCatalog.VoidForge: return ArchonGeneralsAltarPath;
                case SquadCatalog.ExpSanctum: return AnuAstralLyceumPath;
                case SquadCatalog.VoidSanctum: return ArchonWarObeliskPath;
                case SquadConquestCatalog.ExpMineRefinery: return AnuMineRefineryPath;
                case SquadConquestCatalog.VoidMineExtractor: return ArchonDarkExtractorPath;
                case SquadConquestCatalog.ExpShipHangar: return AnuShipHangarPath;
                case SquadConquestCatalog.VoidShipyard: return ArchonStarshipDockPath;
                case SquadConquestCatalog.ExpMonsterDen: return AnuMonsterSanctuaryPath;
                case SquadConquestCatalog.VoidMonsterPit: return ArchonMonsterAbyssPitPath;
                default: return def.Faction == SquadFaction.Void ? ArchonLegionCryptPath : AnuCitadelPath;
            }
        }

        private static string ResolveLegacyTerraNovaBuildingPath(SquadBuildingDef def)
        {
            if (def == null) return TnRtsNexusCorePath;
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
        /// Resolve o caminho de modelo evoluído por nível em Resources:
        /// - level &gt;= 5: tenta "&lt;baseModelPath&gt;_t5" (e depois "&lt;baseModelPath&gt;_t3" se "_t5" não existir)
        /// - level &gt;= 3: tenta "&lt;baseModelPath&gt;_t3"
        /// - Sem sufixo "_t5"/"_t3", aplica fallbacks explícitos já existentes em Resources para torres:
        ///   - ".../anu_defense_turret" (level &gt;= 5) -&gt; "Models/SquadBattle/Base/anu_spire_tower"
        ///   - ".../archon_crimson_spire_tower" (level &gt;= 5) -&gt; "Models/ArchonBase/Props/archon_dark_citadel_spire"
        ///   - ".../archon_crimson_spire_tower" (level &gt;= 3) -&gt; "Models/ArchonBase/Props/archon_defense_turret"
        /// Retorna null quando nenhum modelo de tier existe em Resources (o chamador deve manter o baseModelPath).
        /// </summary>
        public static string TryResolveBuildingTierModelPath(string baseModelPath, int level)
        {
            if (string.IsNullOrWhiteSpace(baseModelPath) || level < 3) return null;
            string trimmed = baseModelPath.Trim();
            if (level >= 5)
            {
                string t5 = trimmed + "_t5";
                if (Resources.Load<GameObject>(t5) != null) return t5;
            }
            string t3 = trimmed + "_t3";
            if (Resources.Load<GameObject>(t3) != null) return t3;

            if (MatchesBuildingModelPath(trimmed, AnuDefenseTurretPath, "/anu_defense_turret"))
            {
                if (level >= 5 && Resources.Load<GameObject>(AnuSpireTowerPath) != null)
                    return AnuSpireTowerPath;
            }
            else if (MatchesBuildingModelPath(trimmed, ArchonCrimsonSpireTowerPath, "/archon_crimson_spire_tower"))
            {
                if (level >= 5 && Resources.Load<GameObject>(ArchonDarkCitadelSpirePath) != null)
                    return ArchonDarkCitadelSpirePath;
                if (level >= 3 && Resources.Load<GameObject>(ArchonDefenseTurretPath) != null)
                    return ArchonDefenseTurretPath;
            }
            return null;
        }

        private static bool MatchesBuildingModelPath(string trimmedPath, string exactPath, string suffix)
        {
            return string.Equals(trimmedPath, exactPath, System.StringComparison.OrdinalIgnoreCase)
                || trimmedPath.EndsWith(suffix, System.StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Retorna def.ModelPath quando preenchido, ou o caminho PBR padrão ANU/Arconde da estrutura.</summary>
        public static string ResolveBuildingBaseModelPath(SquadBuildingDef def)
        {
            if (def == null) return AnuCitadelPath;
            return !string.IsNullOrEmpty(def.ModelPath) ? def.ModelPath : ResolveDefaultTerraNovaBuildingPath(def);
        }

        private static GameObject LoadBuildingPrefabWithTier(string basePath, int level, out string usedPath)
        {
            usedPath = null;
            if (string.IsNullOrWhiteSpace(basePath)) return null;
            string tierPath = TryResolveBuildingTierModelPath(basePath, level);
            if (!string.IsNullOrEmpty(tierPath))
            {
                var tierPrefab = Resources.Load<GameObject>(tierPath);
                if (tierPrefab != null)
                {
                    usedPath = tierPath;
                    return tierPrefab;
                }
            }
            var basePrefab = Resources.Load<GameObject>(basePath);
            if (basePrefab != null)
                usedPath = basePath;
            return basePrefab;
        }

        private static Material GetOrCreateEmissiveMaterial(Material src, Color emissionColor)
        {
            if (src == null || InteractableVisualGuard.IsErrorShader(src.shader)) return src;
            if (src.IsKeywordEnabled("_EMISSION")) return src;
            int id = Unity67IdCompat.LegacyInstanceId(src);
            string key = $"{id}_{emissionColor.r:F2}_{emissionColor.g:F2}_{emissionColor.b:F2}";
            if (_emissionMaterialCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            var clone = new Material(src) { name = src.name + "_SquadEmission" };
            clone.EnableKeyword("_EMISSION");
            clone.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            if (clone.HasProperty("_EmissionColor"))
                clone.SetColor("_EmissionColor", emissionColor);
            clone.enableInstancing = src.enableInstancing;
            _emissionMaterialCache[key] = clone;
            return clone;
        }

        /// <summary>
        /// Carrega o modelo 3D real da estrutura (nível 1):
        /// 1) def.ModelPath (Models/SquadBattle/Base/* ou Models/ArchonBase/*)
        /// 2) Modelo Drive PBR padrão da facção
        /// 3) def.FallbackModelPath
        /// 4) Fallback legado TerraNova.
        /// </summary>
        public static GameObject BuildBuildingVisual(SquadBuildingDef def, Transform parent)
            => BuildBuildingVisual(def, parent, 1);

        /// <summary>
        /// Carrega o modelo 3D real da estrutura considerando sufixos de tier em Resources (_t3 para lv&gt;=3, _t5 para lv&gt;=5).
        /// </summary>
        public static GameObject BuildBuildingVisual(SquadBuildingDef def, Transform parent, int level)
        {
            if (def == null) return null;
            var root = new GameObject("Visual_" + def.Id);
            root.transform.SetParent(parent, false);
            GameObject prefab = null;
            string usedModelPath = null;
            if (!string.IsNullOrEmpty(def.ModelPath))
                prefab = LoadBuildingPrefabWithTier(def.ModelPath, level, out usedModelPath);
            if (prefab == null)
                prefab = LoadBuildingPrefabWithTier(ResolveDefaultTerraNovaBuildingPath(def), level, out usedModelPath);
            if (prefab == null && !string.IsNullOrEmpty(def.FallbackModelPath))
            {
                prefab = Resources.Load<GameObject>(def.FallbackModelPath);
                if (prefab != null)
                    usedModelPath = def.FallbackModelPath;
            }
            if (prefab == null)
            {
                string legacyPath = ResolveLegacyTerraNovaBuildingPath(def);
                prefab = Resources.Load<GameObject>(legacyPath);
                if (prefab != null)
                    usedModelPath = legacyPath;
            }

            float size = def.FootprintTiles * SquadGrid.TileSize;
            var teamCol = FactionColor(def.Faction);
            if (prefab != null)
            {
                var go = Object.Instantiate(prefab, root.transform);
                SquadBattleModelVisuals.ApplyTexturesIfUntextured(go, usedModelPath);
                foreach (var col in go.GetComponentsInChildren<Collider>(true)) SafeDestroy(col);
                bool isImposing = def.IsMain
                    || def.StructureBranch == SquadStructureBranch.Citadel
                    || def.StructureBranch == SquadStructureBranch.GroundBarracks
                    || def.StructureBranch == SquadStructureBranch.MonsterDen
                    || def.StructureBranch == SquadStructureBranch.ShipHangar
                    || def.Id == SquadCatalog.ExpBarracks || def.Id == SquadCatalog.VoidBarracks
                    || def.Id == SquadConquestCatalog.ExpMonsterDen || def.Id == SquadConquestCatalog.VoidMonsterPit
                    || def.Id == SquadConquestCatalog.ExpShipHangar || def.Id == SquadConquestCatalog.VoidShipyard;
                float footprintScale = isImposing ? 1.0f : 0.95f;
                float heightScale = isImposing ? 1.12f : 1.0f;
                FitToFootprint(go.transform, size * footprintScale, def.ModelHeight * heightScale, clampTopZero: false);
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
                plinth.transform.localRotation = Quaternion.identity;
                float targetPlinthSize = size * 0.98f;
                var allRenderers = plinth.GetComponentsInChildren<Renderer>(true);
                var pRenderers = new List<Renderer>(allRenderers.Length);
                for (int ri = 0; ri < allRenderers.Length; ri++)
                {
                    var r = allRenderers[ri];
                    if (r is MeshRenderer || r is SkinnedMeshRenderer)
                        pRenderers.Add(r);
                }
                if (pRenderers.Count > 0)
                {
                    var pb = pRenderers[0].bounds;
                    for (int ri = 1; ri < pRenderers.Count; ri++) pb.Encapsulate(pRenderers[ri].bounds);
                    float maxHoriz = Mathf.Max(0.01f, Mathf.Max(pb.size.x, pb.size.z));
                    float k = targetPlinthSize / maxHoriz;
                    plinth.transform.localScale = new Vector3(
                        plinth.transform.localScale.x * k,
                        plinth.transform.localScale.y,
                        plinth.transform.localScale.z * k);
                    pb = pRenderers[0].bounds;
                    for (int ri = 1; ri < pRenderers.Count; ri++) pb.Encapsulate(pRenderers[ri].bounds);
                    plinth.transform.position += new Vector3(root.transform.position.x - pb.center.x, root.transform.position.y - pb.min.y, root.transform.position.z - pb.center.z);
                }
                else
                {
                    plinth.transform.localScale = new Vector3(targetPlinthSize, 1.0f, targetPlinthSize);
                }
                Color emissionCol = teamCol * 1.4f;
                var mpb = new MaterialPropertyBlock();
                for (int ri = 0; ri < pRenderers.Count; ri++)
                {
                    var r = pRenderers[ri];
                    if (r == null) continue;
                    var mats = r.sharedMaterials;
                    if (mats != null && mats.Length > 0)
                    {
                        bool changed = false;
                        for (int mi = 0; mi < mats.Length; mi++)
                        {
                            var srcMat = mats[mi];
                            var emissiveMat = GetOrCreateEmissiveMaterial(srcMat, emissionCol);
                            if (emissiveMat != srcMat)
                            {
                                mats[mi] = emissiveMat;
                                changed = true;
                            }
                        }
                        if (changed) r.sharedMaterials = mats;
                    }
                    mpb.Clear();
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor("_EmissionColor", emissionCol);
                    r.SetPropertyBlock(mpb);
                }
            }
            else
            {
                GroundQuad("FactionTrim", root.transform, size * 0.98f, Transparent(new Color(teamCol.r, teamCol.g, teamCol.b, 0.55f), RingTexture, true, 1), 0.03f);
            }

            return root;
        }

        public static void FitToFootprint(Transform t, float maxSize, float targetHeight, bool clampTopZero = false, float maxHeightMultiplier = 1.0f)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float heightFactor = Mathf.Max(0.1f, maxHeightMultiplier);
            float k = Mathf.Min(
                maxSize / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z)),
                (targetHeight / Mathf.Max(0.01f, b.size.y)) * heightFactor);
            t.localScale *= k;
            rs = t.GetComponentsInChildren<Renderer>();
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float targetY = t.parent != null ? t.parent.position.y : 0f;
            float targetX = t.parent != null ? t.parent.position.x : t.position.x;
            float targetZ = t.parent != null ? t.parent.position.z : t.position.z;
            float dy = clampTopZero ? (targetY - b.max.y) : (targetY - b.min.y);
            t.position += new Vector3(targetX - b.center.x, dy, targetZ - b.center.z);
        }

        public static void FitToHeight(Transform t, float targetHeight)
        {
            Vector3 anchor = t.parent != null ? t.parent.position : t.position;
            FitToHeightAt(t, anchor, targetHeight);
        }

        public static void FitToHeightAt(Transform t, Vector3 targetPos, float targetHeight)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float k = targetHeight / Mathf.Max(0.01f, b.size.y);
            t.localScale *= k;
            rs = t.GetComponentsInChildren<Renderer>();
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            t.position += new Vector3(targetPos.x - b.center.x, targetPos.y - b.min.y, targetPos.z - b.center.z);
        }

        private const string PcIconsDir = "Textures/UI/PlanetaryConquest/Icons/";
        private const string PcModulesDir = "Textures/UI/PlanetaryConquest/Modules/";
        private const string PcUnitsDir = "Textures/UI/PlanetaryConquest/Units/";
        private const string ProfCardsDir = "Textures/UI/Professions/Cards/";
        private const string ProfPortraitsDir = "Textures/UI/Portraits/";

        private static Texture2D TryLoadFirst(params string[] paths)
        {
            for (int i = 0; i < paths.Length; i++)
            {
                if (string.IsNullOrEmpty(paths[i])) continue;
                var t = Resources.Load<Texture2D>(paths[i]);
                if (t != null) return t;
            }
            return null;
        }

        public static Texture2D LoadIcon(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (key.StartsWith("Textures/", System.StringComparison.OrdinalIgnoreCase) || key.StartsWith("UI/", System.StringComparison.OrdinalIgnoreCase))
            {
                var direct = Resources.Load<Texture2D>(key);
                if (direct != null) return direct;
            }

            if (key.StartsWith("icon_pc_", System.StringComparison.OrdinalIgnoreCase))
                return Resources.Load<Texture2D>(PcIconsDir + key);
            if (key.StartsWith("icon_mod_", System.StringComparison.OrdinalIgnoreCase))
                return Resources.Load<Texture2D>(PcModulesDir + key);

            if (key.StartsWith("squad_", System.StringComparison.OrdinalIgnoreCase))
                return ResolveSquadIconFromPlanetaryConquest(key);

            if (key.StartsWith("arc_", System.StringComparison.OrdinalIgnoreCase)
                || key.StartsWith("anu_", System.StringComparison.OrdinalIgnoreCase)
                || key.StartsWith("archon_", System.StringComparison.OrdinalIgnoreCase)
                || key.StartsWith("sum_", System.StringComparison.OrdinalIgnoreCase)
                || key.StartsWith("creep_", System.StringComparison.OrdinalIgnoreCase))
            {
                var unitTex = TryLoadFirst(PcUnitsDir + key, PcIconsDir + key, PcModulesDir + key);
                if (unitTex != null) return unitTex;
            }

            // Habilidades de campeão reaproveitam os ícones das skills da campanha.
            try { return PlanetDiscover.Presentation.UI.CombatSkillIconResolver.Resolve(key); } catch { return null; }
        }

        private static Texture2D ResolveSquadIconFromPlanetaryConquest(string key)
        {
            switch (key)
            {
                case "squad_exp_bastiao": return TryLoadFirst(PcModulesDir + "icon_mod_anu_citadel", PcIconsDir + "icon_pc_build");
                case "squad_exp_silo": return TryLoadFirst(PcModulesDir + "icon_mod_anu_supply_pylon", PcIconsDir + "icon_pc_supply");
                case "squad_exp_quartel": return TryLoadFirst(PcModulesDir + "icon_mod_barracks_classes", PcIconsDir + "icon_pc_army");
                case "squad_exp_forja": return TryLoadFirst(PcModulesDir + "icon_mod_anu_forge", PcModulesDir + "icon_mod_barracks_classes", PcIconsDir + "icon_pc_upgrade");
                case "squad_exp_santuario": return TryLoadFirst(PcModulesDir + "icon_mod_anu_astral_lyceum", PcModulesDir + "icon_mod_anu_astral_shrine", PcModulesDir + "icon_mod_anu_citadel");
                case "squad_exp_torre": return TryLoadFirst(PcModulesDir + "icon_mod_tower_upgrade", PcIconsDir + "icon_pc_attack_move");

                case "squad_void_nucleo": return TryLoadFirst(PcModulesDir + "icon_mod_archon_citadel", PcIconsDir + "icon_pc_archon_gate");
                case "squad_void_pilar": return TryLoadFirst(PcModulesDir + "icon_mod_archon_pylon", PcModulesDir + "icon_mod_archon_citadel", PcIconsDir + "icon_pc_supply");
                case "squad_void_covil": return TryLoadFirst(PcModulesDir + "icon_mod_archon_barracks", PcModulesDir + "icon_mod_archon_citadel");
                case "squad_void_altar": return TryLoadFirst(PcModulesDir + "icon_mod_archon_altar", PcModulesDir + "icon_mod_archon_citadel");
                case "squad_void_obelisco": return TryLoadFirst(PcModulesDir + "icon_mod_archon_obelisk", PcModulesDir + "icon_mod_archon_citadel");
                case "squad_void_espinho": return TryLoadFirst(PcModulesDir + "icon_mod_archon_tower", PcModulesDir + "icon_mod_tower_upgrade");

                case "squad_exp_coletor":
                case "squad_void_drone":
                    return Resources.Load<Texture2D>(PcIconsDir + "icon_pc_worker");

                case "squad_exp_vanguarda": return TryLoadFirst(ProfCardsDir + "card_vanguarda", ProfPortraitsDir + "vanguarda", PcIconsDir + "icon_pc_army");
                case "squad_exp_atirador": return TryLoadFirst(ProfCardsDir + "card_atirador_fotons", PcIconsDir + "icon_pc_attack_move");
                case "squad_exp_ronin": return TryLoadFirst(ProfCardsDir + "card_ronin_cristal", PcIconsDir + "icon_pc_army");
                case "squad_exp_luminar": return TryLoadFirst(ProfCardsDir + "card_luminar", PcIconsDir + "icon_pc_star");
                case "squad_exp_lancador": return TryLoadFirst(ProfCardsDir + "card_lancador_orbital", PcIconsDir + "icon_pc_orbital");

                case "squad_void_saqueador": return TryLoadFirst(ProfCardsDir + "card_saqueador", PcUnitsDir + "arc_inf_stalker", PcIconsDir + "icon_pc_army");
                case "squad_void_espectro": return TryLoadFirst(ProfCardsDir + "card_espectro_fase", PcUnitsDir + "arc_inf_marksman", PcIconsDir + "icon_pc_attack_move");
                case "squad_void_holografico": return TryLoadFirst(ProfCardsDir + "card_holografico", PcUnitsDir + "arc_inf_templar", PcIconsDir + "icon_pc_army");
                case "squad_void_tecela": return TryLoadFirst(ProfCardsDir + "card_tecela_neon", PcUnitsDir + "arc_inf_acolyte", PcIconsDir + "icon_pc_star");
                case "squad_void_arcanista": return TryLoadFirst(ProfCardsDir + "card_arcanista_plasma", PcUnitsDir + "arc_inf_warlock", PcIconsDir + "icon_pc_orbital");

                case "squad_up_coleta":
                case "squad_up_sifao":
                    return TryLoadFirst(PcIconsDir + "icon_pc_crystal", PcIconsDir + "icon_pc_upgrade");
                case "squad_up_laminas":
                case "squad_up_fotons":
                case "squad_up_couraca":
                case "squad_up_luz":
                case "squad_up_garras":
                case "squad_up_rajadas":
                case "squad_up_carapaca":
                case "squad_up_neon":
                    return TryLoadFirst(PcIconsDir + "icon_pc_upgrade", PcIconsDir + "icon_pc_tech_tree");
            }

            if (key.StartsWith("squad_creep_", System.StringComparison.OrdinalIgnoreCase))
            {
                string creepKey = key.Substring("squad_".Length);
                return TryLoadFirst(PcUnitsDir + creepKey, PcIconsDir + "icon_pc_attack_move");
            }

            string trimmed = key.Substring("squad_".Length);
            return TryLoadFirst(
                PcIconsDir + "icon_pc_" + trimmed,
                PcModulesDir + "icon_mod_" + trimmed,
                PcUnitsDir + trimmed,
                PcIconsDir + "icon_pc_army");
        }
    }
}
