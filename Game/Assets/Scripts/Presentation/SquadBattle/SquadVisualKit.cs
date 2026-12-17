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
        private static Texture2D _ring, _glow, _soft;

        public static Shader LitShader => _lit != null ? _lit : (_lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        public static Shader UnlitShader => _unlit != null ? _unlit : (_unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
        public static Shader ParticleShader => _particles != null ? _particles : (_particles = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default"));

        public static Material Lit(Color c, float metallic = 0.1f, float smooth = 0.35f, Color? emission = null)
        {
            string key = "L" + c + metallic + smooth + emission;
            if (_cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(LitShader) { name = "Squad_Lit" };
            m.SetColor("_BaseColor", c); m.color = c;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            _cache[key] = m;
            return m;
        }

        public static Material Transparent(Color c, Texture tex = null, bool additive = false, int queueOffset = 0)
        {
            var m = new Material(ParticleShader) { name = "Squad_Transparent" };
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

        /// <summary>Quad deitado no chão (anel de seleção, brilho de facção, marcadores).</summary>
        public static GameObject GroundQuad(string name, Transform parent, float size, Material mat, float y = 0.04f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, y, 0f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(size, size, 1f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        public static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (euler.HasValue) go.transform.localRotation = Quaternion.Euler(euler.Value);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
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

        // ── Placeholders de construções ─────────────────────────────────

        /// <summary>
        /// Carrega o modelo 3D real da estrutura:
        /// 1) def.ModelPath (Terra Nova Stage01Props / Áurea-Nexo para Base ANU, ou Models/ArchonBase/* para Base Arconde)
        /// 2) Models/SquadBattle/Buildings/{id}
        /// 3) def.FallbackModelPath
        /// 4) Arquitetura procedural gótica/cósmica detalhada como fallback 100% renderizável.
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

            float size = def.FootprintTiles * SquadGrid.TileSize;
            if (prefab != null)
            {
                var go = Object.Instantiate(prefab, root.transform);
                FitToFootprint(go.transform, size * 0.95f, def.ModelHeight);
                // Base de energia da facção sob o modelo real para leitura tática instantânea ANU vs Arconde
                var teamCol = FactionColor(def.Faction);
                var rimMat = Lit(teamCol, 0.2f, 0.85f, teamCol * 1.4f);
                Prim(PrimitiveType.Cylinder, "FactionTrim", root.transform, new Vector3(0f, 0.06f, 0f), new Vector3(size * 0.98f, 0.06f, size * 0.98f), rimMat);
                return root;
            }
            var team = FactionColor(def.Faction);
            bool isVoid = def.Faction == SquadFaction.Void;
            var hull = Lit(isVoid ? new Color(0.11f, 0.07f, 0.16f) : new Color(0.78f, 0.76f, 0.70f), 0.62f, 0.58f);
            var trim = Lit(isVoid ? new Color(0.36f, 0.08f, 0.28f) : new Color(0.66f, 0.50f, 0.22f), 0.82f, 0.64f);
            var glow = Lit(isVoid ? new Color(0.95f, 0.18f, 0.45f) : team, 0f, 0.85f, (isVoid ? new Color(0.95f, 0.18f, 0.45f) : team) * 2.6f);
            var t = root.transform;
            float s = size;
            // Plataforma comum
            Prim(PrimitiveType.Cylinder, "Plinth", t, new Vector3(0f, 0.12f, 0f), new Vector3(s * 0.98f, 0.12f, s * 0.98f), trim);
            switch (def.Id)
            {
                case SquadCatalog.ExpMain:
                case SquadCatalog.VoidMain:
                    Prim(PrimitiveType.Cylinder, "Core", t, new Vector3(0f, 1.6f, 0f), new Vector3(s * 0.72f, 1.5f, s * 0.72f), hull);
                    Prim(PrimitiveType.Cylinder, "Tier2", t, new Vector3(0f, 3.6f, 0f), new Vector3(s * 0.48f, 0.6f, s * 0.48f), trim);
                    Prim(PrimitiveType.Cylinder, "Spire", t, new Vector3(0f, 6.0f, 0f), new Vector3(0.9f, 2.4f, 0.9f), hull);
                    Prim(isVoid ? PrimitiveType.Sphere : PrimitiveType.Capsule, "CoreCrystal", t, new Vector3(0f, 8.8f, 0f), new Vector3(1.5f, 1.8f, 1.5f), glow, new Vector3(0f, 45f, 0f));
                    for (int i = 0; i < 4; i++)
                    {
                        float ang = i * 90f + 45f;
                        var off = Quaternion.Euler(0f, ang, 0f) * new Vector3(0f, 0f, s * 0.42f);
                        Prim(PrimitiveType.Cube, "Pylon" + i, t, off + new Vector3(0f, 1.8f, 0f), new Vector3(0.75f, 3.6f, 0.75f), trim, new Vector3(0f, ang, 0f));
                        Prim(PrimitiveType.Cube, "PylonGlow" + i, t, off + new Vector3(0f, 3.8f, 0f), new Vector3(0.45f, 0.45f, 0.45f), glow, new Vector3(45f, ang, 45f));
                    }
                    break;
                case SquadCatalog.ExpSupply:
                case SquadCatalog.VoidSupply:
                    Prim(PrimitiveType.Cylinder, "Silo", t, new Vector3(0f, 1.5f, 0f), new Vector3(s * 0.55f, 1.4f, s * 0.55f), hull);
                    Prim(PrimitiveType.Sphere, "Dome", t, new Vector3(0f, 2.9f, 0f), new Vector3(s * 0.55f, s * 0.3f, s * 0.55f), trim);
                    Prim(PrimitiveType.Cylinder, "Band", t, new Vector3(0f, 1.9f, 0f), new Vector3(s * 0.57f, 0.08f, s * 0.57f), glow);
                    break;
                case SquadCatalog.ExpBarracks:
                case SquadCatalog.VoidBarracks:
                    Prim(PrimitiveType.Cube, "Hall", t, new Vector3(0f, 1.7f, 0f), new Vector3(s * 0.85f, 3.2f, s * 0.6f), hull);
                    Prim(PrimitiveType.Cube, "Roof", t, new Vector3(0f, 3.7f, 0f), new Vector3(s * 0.9f, 0.5f, s * 0.68f), trim);
                    Prim(PrimitiveType.Cube, "Gate", t, new Vector3(0f, 1.1f, -s * 0.31f), new Vector3(s * 0.32f, 2f, 0.2f), glow);
                    Prim(PrimitiveType.Cube, "TowerL", t, new Vector3(-s * 0.42f, 2.6f, s * 0.2f), new Vector3(1f, 5f, 1f), trim);
                    Prim(PrimitiveType.Cube, "TowerR", t, new Vector3(s * 0.42f, 2.6f, s * 0.2f), new Vector3(1f, 5f, 1f), trim);
                    Prim(PrimitiveType.Cube, "BannerL", t, new Vector3(-s * 0.42f, 5.5f, s * 0.2f), new Vector3(0.5f, 0.5f, 0.5f), glow, new Vector3(45f, 45f, 0f));
                    Prim(PrimitiveType.Cube, "BannerR", t, new Vector3(s * 0.42f, 5.5f, s * 0.2f), new Vector3(0.5f, 0.5f, 0.5f), glow, new Vector3(45f, 45f, 0f));
                    break;
                case SquadConquestCatalog.ExpMonsterDen:
                case SquadConquestCatalog.VoidMonsterPit:
                    Prim(PrimitiveType.Cylinder, "CraterWall", t, new Vector3(0f, 0.9f, 0f), new Vector3(s * 0.82f, 0.85f, s * 0.82f), hull);
                    Prim(PrimitiveType.Sphere, "AbyssPool", t, new Vector3(0f, 0.55f, 0f), new Vector3(s * 0.58f, 0.25f, s * 0.58f), glow);
                    for (int i = 0; i < 6; i++)
                    {
                        float ang = i * 60f;
                        var off = Quaternion.Euler(0f, ang, 0f) * new Vector3(0f, 0f, s * 0.38f);
                        Prim(PrimitiveType.Cube, "Fang" + i, t, off + new Vector3(0f, 2.1f, 0f), new Vector3(0.55f, 3.6f, 0.55f), trim, new Vector3(16f, ang, 0f));
                    }
                    break;
                case SquadConquestCatalog.ExpShipHangar:
                case SquadConquestCatalog.VoidShipyard:
                    Prim(PrimitiveType.Cube, "Deck", t, new Vector3(0f, 0.5f, 0f), new Vector3(s * 0.92f, 0.8f, s * 0.92f), hull);
                    Prim(PrimitiveType.Cube, "GantryL", t, new Vector3(-s * 0.36f, 2.8f, 0f), new Vector3(0.8f, 4.6f, s * 0.72f), trim);
                    Prim(PrimitiveType.Cube, "GantryR", t, new Vector3(s * 0.36f, 2.8f, 0f), new Vector3(0.8f, 4.6f, s * 0.72f), trim);
                    Prim(PrimitiveType.Cube, "LaunchRail", t, new Vector3(0f, 0.98f, 0f), new Vector3(s * 0.35f, 0.12f, s * 0.86f), glow);
                    Prim(PrimitiveType.Cube, "Beacon", t, new Vector3(0f, 5.2f, s * 0.28f), new Vector3(s * 0.78f, 0.45f, 0.6f), glow);
                    break;
                case SquadConquestCatalog.ExpMineRefinery:
                case SquadConquestCatalog.VoidMineExtractor:
                    Prim(PrimitiveType.Cylinder, "DrillCore", t, new Vector3(0f, 2.1f, 0f), new Vector3(s * 0.46f, 2.0f, s * 0.46f), hull);
                    Prim(PrimitiveType.Cylinder, "Conduit", t, new Vector3(0f, 4.2f, 0f), new Vector3(s * 0.24f, 0.8f, s * 0.24f), glow);
                    Prim(PrimitiveType.Cube, "SiloA", t, new Vector3(-s * 0.3f, 1.3f, 0f), new Vector3(1.1f, 2.4f, 1.1f), trim);
                    Prim(PrimitiveType.Cube, "SiloB", t, new Vector3(s * 0.3f, 1.3f, 0f), new Vector3(1.1f, 2.4f, 1.1f), trim);
                    break;
                case SquadCatalog.ExpForge:
                case SquadCatalog.VoidForge:
                    Prim(PrimitiveType.Cube, "Forge", t, new Vector3(0f, 1.4f, 0f), new Vector3(s * 0.75f, 2.6f, s * 0.75f), hull, new Vector3(0f, 45f, 0f));
                    Prim(PrimitiveType.Cylinder, "Chimney", t, new Vector3(s * 0.2f, 3.6f, s * 0.2f), new Vector3(0.9f, 1.6f, 0.9f), trim);
                    Prim(PrimitiveType.Sphere, "Anvil", t, new Vector3(0f, 2.9f, 0f), new Vector3(1.6f, 0.9f, 1.6f), glow);
                    break;
                case SquadCatalog.ExpSanctum:
                case SquadCatalog.VoidSanctum:
                    Prim(PrimitiveType.Cylinder, "Base", t, new Vector3(0f, 0.9f, 0f), new Vector3(s * 0.7f, 0.8f, s * 0.7f), hull);
                    for (int i = 0; i < 3; i++)
                    {
                        var off = Quaternion.Euler(0f, i * 120f, 0f) * new Vector3(0f, 0f, s * 0.28f);
                        Prim(PrimitiveType.Cube, "Obelisk" + i, t, off + new Vector3(0f, 3.0f, 0f), new Vector3(0.7f, 4.4f, 0.7f), trim, new Vector3(0f, i * 120f, 0f));
                    }
                    Prim(PrimitiveType.Sphere, "Orb", t, new Vector3(0f, 5.6f, 0f), new Vector3(1.8f, 1.8f, 1.8f), glow);
                    break;
                case SquadCatalog.ExpTower:
                case SquadCatalog.VoidTower:
                    Prim(PrimitiveType.Cylinder, "Shaft", t, new Vector3(0f, 2.8f, 0f), new Vector3(1.4f, 2.8f, 1.4f), hull);
                    Prim(PrimitiveType.Cylinder, "Collar", t, new Vector3(0f, 5.4f, 0f), new Vector3(2.2f, 0.25f, 2.2f), trim);
                    Prim(isVoid ? PrimitiveType.Cube : PrimitiveType.Capsule, "Focus", t, new Vector3(0f, 6.6f, 0f), new Vector3(0.9f, 1.2f, 0.9f), glow, new Vector3(0f, 45f, isVoid ? 45f : 0f));
                    break;
                default:
                    Prim(PrimitiveType.Cube, "Block", t, new Vector3(0f, 1.5f, 0f), new Vector3(s * 0.8f, 3f, s * 0.8f), hull);
                    break;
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
