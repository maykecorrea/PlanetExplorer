using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Environment
{
    /// <summary>
    /// Construtor modular camada-por-camada dos biomas da 1ª Fase (Khar-Dûn Cenário A) no padrão WoW / Aion 2:
    /// - Terreno PBR 2K com blend suave entre biomas (areia, areia úmida, grama rala, cascalho, rocha, terra vermelha rachada, barro seco)
    /// - Oásis da Miragem: lagoa turquesa com normal map, espuma de margem, pedras musgosas, palmeiras modeladas (tamareiras, coqueiros, touceira), juncos e samambaias
    /// - Pedreira do General (Dragão de 3 Cabeças Lv. 7): paredões em degraus (modular_fort_01 + cliffs + rock_face), blocos, entulho, picaretas, marretas e escadas
    /// - Jardim Hostil, Clareira de Esporos, Pináculos de Cristal, Praça do Obelisco Cósmico, Bastião Quebrado
    /// - Céu HDRI 4K (Skybox/Panoramic), nuvens PNG com alpha e luz de dia clara e legível
    /// ZERO primitivos de cenário (CreatePrimitive removido) e ZERO pastas vinish_*.
    /// </summary>
    public sealed class KharDunPhase1BiomeEnvironmentBuilder : MonoBehaviour
    {
        public const string RootObjectName = "KharDun_Phase1_BiomeEnvironments";
        public const string SculptedSoilRootName = "KharDun_Phase1_SculptedSoil";
        public const string SculptedSoilChunkPrefix = "KharDun_Phase1_SculptedSoil_Ground_";
        public const string ExternalScenarioPropsPrefix = "Models/ScenarioPhase1/";
        public const string ExternalScenarioTexPrefix = "Textures/ScenarioPhase1/";
        public const int SoilChunkCountX = 6;
        public const int SoilChunkCountZ = 4;
        public const int SoilControlTexRes = 512;
        public const float ShipCrystalExclusionRadiusMeters = 28f;
        public const string PhysicalCollidersRootName = "Biome_PhysicalColliders";
        public const float SpawnColliderClearanceRadiusMeters = 2.8f;
        public const float MaxSanitizedColliderExtentMeters = 60f;

        private static KharDunCenarioAGridData _activeGrid;

        private readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Texture2D> _texCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private readonly List<Mesh> _ownedSoilMeshes = new List<Mesh>(SoilChunkCountX * SoilChunkCountZ);
        private readonly List<Texture2D> _ownedSoilTextures = new List<Texture2D>(2);
        private readonly List<Material> _ownedSoilMaterials = new List<Material>(2);
        private Transform _collidersRoot;
        private readonly HashSet<int> _collidedPropIds = new HashSet<int>();
        private Shader _shLit;
        private Shader _shUnlit;

        public enum BiomeColliderKind
        {
            None,
            SolidBox,
            TrunkOrPoleCapsule,
            CrystalCapsule,
            OpenArchJambs
        }

        private struct BiomePropRecord
        {
            public GameObject Go;
            public string Model;
            public bool IsFlushSlab;
            public bool IsFoliage;
        }

        private readonly List<BiomePropRecord> _spawnedProps = new List<BiomePropRecord>(512);
        public int ActiveBiomeColliderCount { get; private set; }
        public int RetiredLegacyGroundCount { get; private set; }
        public int DriveAssetSpawnedCount { get; private set; }

        /// <summary>
        /// Fonte única determinística de altura do Cenário A (delega para KharDunTerrainSculptRules).
        /// Mantém terrain, props, decals, VFX, combate e runtime 100% sincronizados.
        /// </summary>
        public static float SampleUnifiedGroundY(KharDunCenarioAGridData grid, float x, float z)
        {
            KharDunCenarioAGridData target = grid ?? _activeGrid;
            if (target == null)
            {
                target = KharDunCenarioAGridData.Build();
                _activeGrid = target;
            }
            return KharDunTerrainSculptRules.SampleCenarioASculptedHeight(target, x, z);
        }

        public static float SampleUnifiedGroundY(float x, float z)
            => SampleUnifiedGroundY(_activeGrid, x, z);

        public static bool EnsureBuiltForCurrentScene(KharDunCenarioAGridData grid)
        {
            if (grid == null) return false;
            _activeGrid = grid;
            if (GameObject.Find(RootObjectName) != null) return false;
            var root = new GameObject(RootObjectName);
            var builder = root.AddComponent<KharDunPhase1BiomeEnvironmentBuilder>();
            builder.BuildAllBiomes(grid);
            return true;
        }

        public void BuildAllBiomes(KharDunCenarioAGridData grid)
        {
            _activeGrid = grid;
            _gridRef = grid;
            _spawnedProps.Clear();
            _collidedPropIds.Clear();
            var oldRoot = transform.Find(PhysicalCollidersRootName);
            if (oldRoot != null)
                SafeDestroyObject(oldRoot.gameObject);
            _collidersRoot = null;
            ActiveBiomeColliderCount = 0;
            RetiredLegacyGroundCount = 0;
            DriveAssetSpawnedCount = 0;

            bool isUrp = GraphicsSettings.currentRenderPipeline != null;
            _shLit = isUrp
                ? (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"))
                : Shader.Find("Standard");
            _shUnlit = isUrp
                ? (Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"))
                : (Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default"));

            BuildSculptedSoilTerrain(grid);
            RetireConflictingLegacyZoneAGround();
            BuildOasis(grid);
            BuildWorldCompositionWoW(grid);
            BuildDriveEnvironmentKitDressing(grid);
            AttachBiomeColliders();
            EnsureSkyCloudsAndBrightDaylight(grid);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedSoilMeshes.Count; i++)
                if (_ownedSoilMeshes[i] != null) SafeDestroyObject(_ownedSoilMeshes[i]);
            _ownedSoilMeshes.Clear();

            for (int i = 0; i < _ownedSoilTextures.Count; i++)
                if (_ownedSoilTextures[i] != null) SafeDestroyObject(_ownedSoilTextures[i]);
            _ownedSoilTextures.Clear();

            for (int i = 0; i < _ownedSoilMaterials.Count; i++)
                if (_ownedSoilMaterials[i] != null) SafeDestroyObject(_ownedSoilMaterials[i]);
            _ownedSoilMaterials.Clear();
        }

        private static void SafeDestroyObject(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private static Vector3 TilePos(KharDunCenarioAGridData grid, float gx, float gy, float yOffset = 0f)
        {
            float wx = KharDunCenarioAGridData.GridToWorldX(gx);
            float wz = KharDunCenarioAGridData.GridToWorldZ(gy);
            float wy = SampleUnifiedGroundY(grid, wx, wz);
            return new Vector3(wx, wy + yOffset, wz);
        }

        private Texture2D LoadTex(string nameNoExt)
        {
            if (string.IsNullOrEmpty(nameNoExt)) return null;
            if (_texCache.TryGetValue(nameNoExt, out var cached)) return cached;
            var t = Resources.Load<Texture2D>(ExternalScenarioTexPrefix + nameNoExt);
            _texCache[nameNoExt] = t;
            return t;
        }

        private Material GetOrCreateRachisMat(bool coco)
        {
            string key = coco ? "Mat_CocoRachis" : "Mat_DateRachis";
            if (_matCache.TryGetValue(key, out var c) && c != null) return c;
            var m = new Material(_shLit) { name = key };
            var diff = LoadTex(coco ? "coconut_palm_frond_diff_2k" : "date_palm_frond_diff_2k");
            if (diff != null) { if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", diff); if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", diff); }
            Color tint = new Color(1.24f, 1.26f, 0.98f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.22f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            m.enableInstancing = true;
            _matCache[key] = m;
            return m;
        }

        private Material GetOrCreatePbrMat(
            string key,
            string diffTexName,
            string norTexName = null,
            Color? tint = null,
            float smoothness = 0.25f,
            float metallic = 0.0f,
            bool alphaClip = false,
            bool doubleSided = false,
            float tiling = 1f)
        {
            if (_matCache.TryGetValue(key, out var cached) && cached != null) return cached;
            var m = new Material(_shLit) { name = key };
            var diff = LoadTex(diffTexName);
            var nor = LoadTex(norTexName);
            Color baseCol = tint ?? Color.white;

            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
            if (m.HasProperty("_Color")) m.SetColor("_Color", baseCol);
            if (diff != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", diff);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", diff);
                if (Mathf.Abs(tiling - 1f) > 0.01f)
                {
                    if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
                    if (m.HasProperty("_MainTex")) m.SetTextureScale("_MainTex", new Vector2(tiling, tiling));
                }
            }
            if (nor != null)
            {
                if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", nor);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1.0f);
                m.EnableKeyword("_NORMALMAP");
            }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);

            if (alphaClip)
            {
                if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 1f); // Cutout for Standard
                if (m.HasProperty("_AlphaClip")) m.SetFloat("_AlphaClip", 1f);
                if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", 0.40f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)RenderQueue.AlphaTest;
            }
            if (doubleSided && m.HasProperty("_Cull"))
            {
                m.SetFloat("_Cull", 0f);
            }
            m.enableInstancing = true;
            _matCache[key] = m;
            return m;
        }

        private static float ExpectedModelDim(string modelName)
        {
            switch (modelName.ToLowerInvariant())
            {
                case "cliff_coastal_01": return 92f;
                case "cliff_namaqualand_01": return 8.3f;
                case "cliff_namaqualand_02": return 20.2f;
                case "quarry_modular_fort_01": return 8.5f;
                case "quarry_pickaxe_01": return 1.1f;
                case "quarry_rock_face_01": return 7.1f;
                case "quarry_rock_face_02": return 4.9f;
                case "quarry_sledgehammer_01": return 1.0f;
                case "quarry_wooden_ladder": return 1.3f;
                case "rock_07": return 0.32f;
                case "rock_09": return 0.15f;
                case "rock_boulder_01": return 1.8f;
                case "rock_boulder_02": return 2.5f;
                case "rock_boulder_03": return 3.1f;
                case "rock_boulder_04": return 2.5f;
                case "rock_rubble_small_01": return 4.6f;
                case "rock_stone_01": return 0.15f;
                case "shore_rock_moss_set_01": return 8.0f;
                default: return 0f;
            }
        }


        // =========================================================================
        // ASSETS DO MAYKE (drive_prop_01..16): props estilizados, ~2 unidades no maior eixo
        // =========================================================================
        // Texturas dos props do Mayke sao escuras (media ~35-80); sem ganho viravam "caixas pretas" no sol do deserto.
        private static Color DriveTint(string id)
        {
            switch (id)
            {
                case "01": return new Color(1.30f, 1.28f, 1.25f); // iron gantry
                case "02": return new Color(1.22f, 1.18f, 1.12f); // lantern
                case "03": return new Color(1.18f, 1.22f, 1.28f); // crystal cluster
                case "04": return new Color(1.38f, 1.35f, 1.32f); // basalt columns
                case "05": return new Color(1.12f, 1.12f, 1.06f); // mossy boulders
                case "06": return new Color(1.08f, 1.00f, 0.90f); // desert stalagmite mounds
                case "07": case "10": case "11":
                    return new Color(1.95f, 1.80f, 1.58f); // lajes/plataformas escuras -> arenito
                case "08": case "09":
                    return new Color(1.75f, 1.64f, 1.48f); // weathered dark sandstone/basalt slabs & stairs
                case "12": return new Color(1.02f, 0.96f, 0.88f); // tall desert spire stalagmites
                case "13": return new Color(1.05f, 0.95f, 1.28f); // mystic blue-violet mushrooms
                case "14": return new Color(1.08f, 1.22f, 0.98f); // lush alien ferns & roots
                case "15": return new Color(1.15f, 1.12f, 1.06f); // carved stone water basin
                case "16": return new Color(1.28f, 1.24f, 1.18f); // ceremonial hexagonal altar
                default: return new Color(1.15f, 1.12f, 1.08f);
            }
        }

        private static readonly string[] DriveFlatProps = { "drive_prop_07", "drive_prop_08", "drive_prop_10", "drive_prop_11", "drive_prop_15" };
        private KharDunCenarioAGridData _gridRef;

        private Material GetOrCreateDriveTankWater()
        {
            const string key = "Mat_Drive15_TankWater";
            if (_matCache.TryGetValue(key, out var c) && c != null) return c;
            var m = new Material(_shLit) { name = key };
            Color col = new Color(0.05f, 0.34f, 0.40f, 1f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.95f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.05f);
            var nor = LoadTex("water_lake_nor");
            if (nor != null && m.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", nor); m.SetTextureScale("_BumpMap", new Vector2(2f, 2f)); m.EnableKeyword("_NORMALMAP"); }
            _matCache[key] = m;
            return m;
        }

        private static Bounds ActiveBounds(GameObject inst)
        {
            var rs = inst.GetComponentsInChildren<Renderer>(false);
            Bounds b = new Bounds(inst.transform.position, Vector3.zero);
            bool first = true;
            foreach (var r in rs)
            {
                if (!r.enabled) continue;
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        /// <summary>Coloca um prop do Mayke: escala pelo maior eixo até targetDim metros e apoia a base no terreno.</summary>
        private GameObject DriveProp(Transform parent, int id, string tag, float gx, float gy, float yaw, float targetDim, float sink = 0.06f, bool byHeight = false, bool lanternLight = false)
        {
            string model = $"drive_prop_{id:00}";
            Vector3 pos = TilePos(_gridRef, gx, gy, 0f);
            var inst = SpawnModel(parent, model, $"Drive{id:00}_{tag}", pos, yaw, Vector3.one);
            if (inst == null) { Debug.LogWarning("[DriveProps] modelo ausente: " + model); return null; }
            Bounds b = ActiveBounds(inst);
            float cur = byHeight ? b.size.y : Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (cur > 0.0001f) inst.transform.localScale *= targetDim / cur;
            b = ActiveBounds(inst);
            float gy0 = SampleUnifiedGroundY(_gridRef, b.center.x, b.center.z);
            inst.transform.position += new Vector3(0f, gy0 - b.min.y - sink + 0.0f, 0f);
            b = ActiveBounds(inst);
            if (lanternLight)
            {
                var lgo = new GameObject("Drive02_LanternLight_" + tag);
                lgo.transform.SetParent(inst.transform, true);
                lgo.transform.position = new Vector3(b.center.x, b.max.y - b.size.y * 0.28f, b.center.z) + inst.transform.right * 0f;
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.72f, 0.38f);
                l.intensity = 3.2f;
                l.range = 9f;
                l.shadows = LightShadows.None;
            }
            return inst;
        }

        /// <summary>Coloca uma laje de piso (drive_prop_10/11/07) rente ao chao, expondo apenas a face pavimentada superior.</summary>
        private GameObject DriveSlabFlush(Transform parent, int id, string tag, float gx, float gy, float yaw, float targetDim, float topAboveGround = 0.11f)
        {
            string model = $"drive_prop_{id:00}";
            Vector3 pos = TilePos(_gridRef, gx, gy, 0f);
            var inst = SpawnModel(parent, model, $"Drive{id:00}_{tag}", pos, yaw, Vector3.one);
            if (inst == null) return null;
            Bounds b = ActiveBounds(inst);
            float cur = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (cur > 0.0001f) inst.transform.localScale *= targetDim / cur;
            b = ActiveBounds(inst);
            float gy0 = SampleUnifiedGroundY(_gridRef, b.center.x, b.center.z);
            inst.transform.position += new Vector3(0f, gy0 + topAboveGround - b.max.y, 0f);
            MarkLastSpawnedAsFlushSlab(inst);
            return inst;
        }

        private GameObject DriveWalkableStair(Transform parent, int id, string tag, float gx, float gy, float yaw, float targetDim, float sink = 0.06f)
        {
            var inst = DriveProp(parent, id, tag, gx, gy, yaw, targetDim, sink);
            if (inst != null) MarkLastSpawnedAsFlushSlab(inst);
            return inst;
        }

        /// <summary>Empilha blocos cortados de pedra (drive_prop_09) em uma torre/baluarte quadrado de topo quebrado com escombros na base.</summary>
        private void BuildStoneBastionTower(Transform parent, string tag, float gx, float gy, float yaw, float heightScale = 1.0f)
        {
            var g = new GameObject(tag).transform;
            g.SetParent(parent, false);
            float rad = yaw * Mathf.Deg2Rad;
            float cx = Mathf.Cos(rad), sx = Mathf.Sin(rad);
            // Base 2x2 de blocos de pedra cortada
            var b1 = DriveProp(g, 9, tag + "_BaseA", gx - cx * 0.55f, gy - sx * 0.55f, yaw,        3.0f * heightScale, 0.20f);
            var b2 = DriveProp(g, 9, tag + "_BaseB", gx + cx * 0.55f, gy + sx * 0.55f, yaw + 90f,  2.9f * heightScale, 0.20f);
            var b3 = DriveProp(g, 9, tag + "_BaseC", gx - sx * 0.55f, gy + cx * 0.55f, yaw + 180f, 2.8f * heightScale, 0.20f);
            var b4 = DriveProp(g, 9, tag + "_BaseD", gx + sx * 0.55f, gy - cx * 0.55f, yaw + 270f, 2.8f * heightScale, 0.20f);
            // Camada superior irregular (topo quebrado / ameias)
            float lift1 = 1.45f * heightScale;
            float lift2 = 2.65f * heightScale;
            var t1 = DriveProp(g, 9, tag + "_MidA", gx - cx * 0.35f, gy - sx * 0.35f, yaw + 15f,  2.7f * heightScale, 0.0f);
            if (t1 != null) t1.transform.position += new Vector3(0f, lift1, 0f);
            var t2 = DriveProp(g, 9, tag + "_MidB", gx + cx * 0.35f, gy + sx * 0.35f, yaw + 105f, 2.5f * heightScale, 0.0f);
            if (t2 != null) t2.transform.position += new Vector3(0f, lift1 * 0.92f, 0f);
            var t3 = DriveProp(g, 9, tag + "_TopA", gx - cx * 0.20f, gy - sx * 0.20f, yaw + 45f,  2.1f * heightScale, 0.0f);
            if (t3 != null) t3.transform.position += new Vector3(0f, lift2, 0f);
            // Escombros naturais na base
            PlaceGrounded(g, "rock_rubble_small_01", tag + "_Rubble", gx + sx * 1.0f, gy - cx * 1.0f, yaw + 35f, Vector3.one * 1.75f, sink: 0.14f);
            if (b1 == null && b2 == null && b3 == null && b4 == null) return;
        }


        /// <summary>Coloca uma peca de parede ruin_vm_serpent_* com escala uniforme derivada da ALTURA, apoiando a base em (terreno + baseAbove).</summary>
        private GameObject PlaceWallCourse(Transform parent, string model, string name, float gx, float gy, float yaw, float targetH, float baseAbove, float uniformScale = 0f, float heightMul = 1f)
        {
            Vector3 pos = TilePos(_gridRef, gx, gy, 0f);
            var inst = SpawnModel(parent, model, name, pos, yaw, Vector3.one);
            if (inst == null) return null;
            Bounds b = ActiveBounds(inst);
            if (uniformScale > 0f)
            {
                // mesma planta da fiada de baixo; altura reduzida so no eixo vertical local (malha Z-up)
                inst.transform.localScale *= uniformScale;
                if (Mathf.Abs(heightMul - 1f) > 0.001f) { var ls = inst.transform.localScale; ls.z *= heightMul; inst.transform.localScale = ls; }
            }
            else if (b.size.y > 0.01f) inst.transform.localScale *= targetH / b.size.y;
            b = ActiveBounds(inst);
            float g = SampleUnifiedGroundY(_gridRef, b.center.x, b.center.z);
            inst.transform.position += new Vector3(pos.x - b.center.x, g + baseAbove - b.min.y, pos.z - b.center.z);
            return inst;
        }

        /// <summary>Torre quadrada de ruina: 2 fiadas de paredes retas de pedra (ruin_vm_serpent_wall_straight) em planta quadrada, topo quebrado so no alto.</summary>
        private void BuildSquareRuinTower(Transform parent, string tag, float gx, float gy, int brokenCorner)
        {
            var g = new GameObject(tag).transform;
            g.SetParent(parent, false);
            const float h1 = 3.3f;
            const float s = h1 / 2.85f;
            float len = 4.83f * s;
            float th = 0.84f * s;
            float half = (len - th) * 0.5f;
            float d = half / KharDunCenarioAGridData.TileSizeMeters;
            const string W = "ruin_vm_serpent_wall_straight";
            PlaceWallCourse(g, W, tag + "_L1_N", gx, gy - d, 0f,  h1, -0.35f);
            PlaceWallCourse(g, W, tag + "_L1_S", gx, gy + d, 0f,  h1, -0.35f);
            PlaceWallCourse(g, W, tag + "_L1_W", gx - d, gy, 90f, h1, -0.35f);
            PlaceWallCourse(g, W, tag + "_L1_E", gx + d, gy, 90f, h1, -0.35f);
            float top1 = -0.35f + h1 - 0.06f;
            float[] hs;
            switch (brokenCorner)
            {
                case 0: hs = new[] { 2.5f, 1.35f, 2.5f, 1.35f }; break;
                case 1: hs = new[] { 2.5f, 1.35f, 1.35f, 2.5f }; break;
                case 2: hs = new[] { 1.35f, 2.5f, 1.35f, 2.5f }; break;
                default: hs = new[] { 1.35f, 2.5f, 2.5f, 1.35f }; break;
            }
            PlaceWallCourse(g, W, tag + "_L2_N", gx, gy - d, 0f,  hs[0], top1, s, hs[0] / h1);
            PlaceWallCourse(g, W, tag + "_L2_S", gx, gy + d, 0f,  hs[1], top1, s, hs[1] / h1);
            PlaceWallCourse(g, W, tag + "_L2_W", gx - d, gy, 90f, hs[2], top1, s, hs[2] / h1);
            PlaceWallCourse(g, W, tag + "_L2_E", gx + d, gy, 90f, hs[3], top1, s, hs[3] / h1);
            PlaceGrounded(g, "rock_rubble_small_01", tag + "_RubbleA", gx - d - 0.55f, gy + d + 0.45f, 35f, Vector3.one * 1.7f, sink: 0.14f);
            PlaceGrounded(g, "rock_rubble_small_01", tag + "_RubbleB", gx + d + 0.5f, gy + d + 0.35f, 200f, Vector3.one * 1.45f, sink: 0.14f);
        }

        /// <summary>Patio continuo de pedra: laje retangular com topo levemente acima do terreno e borda fina, textura de pedra das ruinas.</summary>
        private void BuildStonePatio(Transform parent, string tag, float gx, float gy, float widthM, float depthM, float yaw, float topAbove = 0.14f, float thickness = 0.55f)
        {
            var go = new GameObject(tag);
            go.transform.SetParent(parent, false);
            Vector3 c = TilePos(_gridRef, gx, gy, 0f);
            float g = SampleUnifiedGroundY(_gridRef, c.x, c.z);
            go.transform.position = new Vector3(c.x, g + topAbove, c.z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildPatioBoxMesh(widthM, depthM, thickness, 4.2f);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreatePbrMat("Mat_RuinPatioStone", "patio_stone_diff_2k", "patio_stone_nor_2k", new Color(1.0f, 0.98f, 0.95f), 0.16f);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static Mesh BuildPatioBoxMesh(float w, float d, float t, float uvMeters)
        {
            float hw = w * 0.5f, hd = d * 0.5f;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var n = new List<Vector3>(); var tri = new List<int>();
            System.Action<Vector3, Vector3, Vector3, Vector3, Vector3, bool> quad = (a, b, c, e, nrm, top) =>
            {
                int i0 = v.Count;
                foreach (var p in new[] { a, b, c, e })
                {
                    v.Add(p); n.Add(nrm);
                    uv.Add(top ? new Vector2(p.x / uvMeters, p.z / uvMeters) : new Vector2((Mathf.Abs(nrm.x) > 0.5f ? p.z : p.x) / uvMeters, p.y / uvMeters));
                }
                tri.AddRange(new[] { i0, i0 + 1, i0 + 2, i0, i0 + 2, i0 + 3 });
            };
            float y0 = 0f, y1 = -t;
            quad(new Vector3(-hw, y0, -hd), new Vector3(-hw, y0, hd), new Vector3(hw, y0, hd), new Vector3(hw, y0, -hd), Vector3.up, true);
            quad(new Vector3(-hw, y1, -hd), new Vector3(hw, y1, -hd), new Vector3(hw, y0, -hd), new Vector3(-hw, y0, -hd), Vector3.back, false);
            quad(new Vector3(hw, y1, hd), new Vector3(-hw, y1, hd), new Vector3(-hw, y0, hd), new Vector3(hw, y0, hd), Vector3.forward, false);
            quad(new Vector3(-hw, y1, hd), new Vector3(-hw, y1, -hd), new Vector3(-hw, y0, -hd), new Vector3(-hw, y0, hd), Vector3.left, false);
            quad(new Vector3(hw, y1, -hd), new Vector3(hw, y1, hd), new Vector3(hw, y0, hd), new Vector3(hw, y0, -hd), Vector3.right, false);
            var mesh = new Mesh { name = "StonePatioBox" };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetNormals(n); mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private void BuildDriveProps(KharDunCenarioAGridData grid)
        {
            _gridRef = grid;
            var root = new GameObject("Biome_DriveProps_Mayke");
            root.transform.SetParent(transform, false);
            var t = root.transform;

            // 1: cavalete/forca de madeira -> estrutura de içamento na pedreira
            DriveProp(t, 1, "Icamento_Pedreira", 47.5f, 33.5f, 25f, 5.2f, 0.08f, true);
            DriveProp(t, 1, "Icamento_Bastiao", 43.5f, 38.5f, 110f, 4.6f, 0.08f, true);

            // 2: postes com lanterna acesa -> entradas do oásis, caminhos e entrada da pedreira
            DriveProp(t, 2, "Oasis_Entrada", 18.6f, 10.2f, 0f, 3.4f, 0.06f, true, true);
            DriveProp(t, 2, "Oasis_Norte", 29.6f, 4.0f, 40f, 3.3f, 0.06f, true, true);
            DriveProp(t, 2, "Caminho_Meio", 34.0f, 16.5f, 10f, 3.4f, 0.06f, true, true);
            DriveProp(t, 2, "Pedreira_Entrada_A", 57.2f, 30.2f, 300f, 3.5f, 0.06f, true, true);
            DriveProp(t, 2, "Pedreira_Entrada_B", 59.6f, 27.0f, 120f, 3.5f, 0.06f, true, true);
            DriveProp(t, 2, "Cosmico_Entrada", 47.5f, 11.5f, 200f, 3.3f, 0.06f, true, true);

            // 3: ninho de cristais -> pináculos de cristal e ruínas cósmicas
            DriveProp(t, 3, "Cristal_Pinaculos", 31.5f, 19.0f, 30f, 2.6f);
            DriveProp(t, 3, "Cristal_Cosmico", 40.0f, 5.5f, 200f, 2.2f);

            // 4: colunas de basalto -> bordas e encostas
            DriveProp(t, 4, "Basalto_Oasis_Norte", 31.0f, 2.8f, 15f, 4.2f, 0.2f);
            DriveProp(t, 4, "Basalto_Pinaculos", 29.0f, 24.5f, 70f, 3.6f, 0.2f);
            DriveProp(t, 4, "Basalto_Pedreira_Borda", 62.5f, 37.5f, 140f, 4.8f, 0.2f);
            DriveProp(t, 4, "Basalto_Leste", 55.0f, 12.0f, 250f, 4.0f, 0.2f);

            // 5: pedras arredondadas com musgo -> margem do oásis
            DriveProp(t, 5, "Oasis_Margem_A", 20.0f, 9.3f, 20f, 2.2f, 0.15f);
            DriveProp(t, 5, "Oasis_Margem_B", 28.4f, 9.2f, 160f, 1.9f, 0.15f);
            DriveProp(t, 5, "Oasis_Margem_C", 24.0f, 2.6f, 80f, 2.4f, 0.15f);

            // 6 e 12: estalagmites claras e cinza -> bordas rochosas da pedreira e pináculos
            DriveProp(t, 6, "Estalag_Pedreira_A", 47.5f, 40.5f, 10f, 3.2f, 0.12f);
            DriveProp(t, 6, "Estalag_Pinaculos", 38.5f, 18.0f, 120f, 2.8f, 0.12f);
            DriveProp(t, 12, "EstalagCinza_Pedreira_A", 58.5f, 40.5f, 200f, 3.4f, 0.12f);
            DriveProp(t, 12, "EstalagCinza_Pedreira_B", 49.0f, 31.0f, 60f, 2.6f, 0.12f);
            DriveProp(t, 12, "EstalagCinza_Pinaculos", 31.0f, 23.5f, 300f, 3.0f, 0.12f);

            // 7: plataforma de pedra escura rachada -> ruína na pedreira
            DriveProp(t, 7, "Plataforma_Pedreira", 55.8f, 39.2f, 20f, 5.2f, 0.12f);

            // 8: degraus de pedra -> entrada e terraço da pedreira
            DriveProp(t, 8, "Degraus_Entrada", 56.8f, 32.6f, 215f, 3.4f, 0.10f);
            DriveProp(t, 8, "Degraus_Terraco", 49.6f, 37.8f, 60f, 3.2f, 0.10f);

            // 9: blocos cortados -> pedreira
            DriveProp(t, 9, "Bloco_A", 48.6f, 32.6f, 15f, 2.6f, 0.10f);
            DriveProp(t, 9, "Bloco_B", 49.4f, 33.1f, 32f, 2.2f, 0.10f);
            DriveProp(t, 9, "Bloco_C", 57.0f, 39.6f, 110f, 2.6f, 0.10f);
            DriveProp(t, 9, "Bloco_D", 57.7f, 39.1f, 125f, 2.0f, 0.10f);

            // 10 e 11: lajes -> piso de ruína (praça cósmica e pináculos)
            DriveProp(t, 10, "Laje_Cosmica_A", 40.6f, 10.2f, 10f, 3.4f, 0.05f);
            DriveProp(t, 10, "Laje_Cosmica_B", 45.6f, 6.2f, 35f, 3.2f, 0.05f);
            DriveProp(t, 11, "LajeFuro_Pinaculos", 37.8f, 23.4f, 25f, 3.4f, 0.05f);
            DriveProp(t, 11, "LajeFuro_Cosmica", 45.8f, 10.0f, 60f, 3.0f, 0.05f);

            // 13: cogumelos azuis e roxos -> território do golem-cogumelo
            DriveProp(t, 13, "Cogumelos_A", 17.5f, 38.5f, 0f, 1.6f, 0.05f);
            DriveProp(t, 13, "Cogumelos_B", 23.5f, 34.0f, 80f, 1.3f, 0.05f);
            DriveProp(t, 13, "Cogumelos_C", 18.5f, 34.5f, 160f, 1.8f, 0.05f);
            DriveProp(t, 13, "Cogumelos_D", 24.5f, 39.5f, 240f, 1.4f, 0.05f);

            // 14: plantas alienígenas com samambaias -> vegetação do oásis
            DriveProp(t, 14, "Oasis_Plantas_A", 19.6f, 5.0f, 20f, 2.4f, 0.05f);
            DriveProp(t, 14, "Oasis_Plantas_B", 28.8f, 6.2f, 140f, 2.1f, 0.05f);
            DriveProp(t, 14, "Oasis_Plantas_C", 21.5f, 11.2f, 260f, 2.6f, 0.05f);

            // 15: tanque de pedra com água -> bacia da praça cósmica
            DriveProp(t, 15, "Bacia_Cosmica", 46.8f, 8.2f, 15f, 3.8f, 0.10f);

            // 16: altar octogonal -> marco perto do General (pedreira) e praça cósmica
            // Altar_Pinaculos ja colocado em Pinaculos de Cristal
        }

        /// <summary>Preenche áreas vazias com rochas, cascalho e vegetação seca em grupos esparsos (determinístico).</summary>
        private void BuildScatterDressing(KharDunCenarioAGridData grid)
        {
            _gridRef = grid;
            var root = new GameObject("Biome_ScatterDressing");
            root.transform.SetParent(transform, false);
            var rng = new System.Random(2321);
            string[] rocks = { "rock_boulder_01", "rock_boulder_02", "rock_boulder_03", "rock_boulder_04" };
            string[] dry = { "veg_didelta_spinosa", "veg_didelta_spinosa", "veg_shrub_03", "veg_dead_branch_01" };
            int n = 0;
            for (int gx = 3; gx < 60; gx += 3)
            {
                for (int gy = 2; gy < 43; gy += 3)
                {
                    float jx = gx + (float)rng.NextDouble() * 2.2f - 1.1f;
                    float jy = gy + (float)rng.NextDouble() * 2.2f - 1.1f;
                    // evita oásis (água/margem), acampamento/nave e interior da pedreira
                    float dOasis = Mathf.Sqrt((jx - 24f) * (jx - 24f) + (jy - 7f) * (jy - 7f));
                    if (dOasis < 9.5f) continue;
                    if (jx < 12f && jy > 14f && jy < 34f) continue;
                    float dQ = Mathf.Sqrt((jx - 53f) * (jx - 53f) + (jy - 36f) * (jy - 36f));
                    if (dQ < 5.0f) continue;
                    int ix = Mathf.Clamp(Mathf.RoundToInt(jx), 0, KharDunCenarioAGridData.Width - 1);
                    int iy = Mathf.Clamp(Mathf.RoundToInt(jy), 0, KharDunCenarioAGridData.Height - 1);
                    if (grid.Kinds[ix, iy] == KharDunTileKind.CliffRock) continue;
                    double roll = rng.NextDouble();
                    Vector3 p = TilePos(grid, jx, jy, 0f);
                    float yaw = (float)rng.NextDouble() * 360f;
                    if (roll < 0.34)
                    {
                        string rk = rocks[rng.Next(rocks.Length)];
                        float sc = 0.7f + (float)rng.NextDouble() * 0.9f;
                        SpawnModel(root.transform, rk, $"Scatter_Rock_{n++}", p, yaw, Vector3.one * sc);
                    }
                    else if (roll < 0.62)
                    {
                        SpawnModel(root.transform, "rock_rubble_small_01", $"Scatter_Rubble_{n++}", p, yaw, Vector3.one * (0.6f + (float)rng.NextDouble() * 0.5f));
                    }
                    else if (roll < 0.88)
                    {
                        string vg = dry[rng.Next(dry.Length)];
                        SpawnModel(root.transform, vg, $"Scatter_Dry_{n++}", p, yaw, Vector3.one * (1.1f + (float)rng.NextDouble() * 0.8f), null, false, true);
                    }
                }
            }
        }

        private GameObject SpawnModel(
            Transform parent,
            string modelName,
            string instanceName,
            Vector3 pos,
            float yawDeg,
            Vector3 scale,
            Material overrideMat = null,
            bool isPalm = false,
            bool isFoliage = false,
            float pitchDeg = 0f,
            float rollDeg = 0f)
        {
            var prefab = Resources.Load<GameObject>(ExternalScenarioPropsPrefix + modelName);
            if (prefab == null) return null;

            var inst = Instantiate(prefab, parent);
            inst.name = instanceName;
            inst.transform.position = pos;
            bool isDriveProp = modelName.StartsWith("drive_prop_", StringComparison.OrdinalIgnoreCase);
            // FBX Z-up: o importador do Unity poe -90 em X na raiz do prefab. Sobrescrever a rotacao apagava isso e deitava o modelo.
            // Mantem a rotacao de importacao e aplica o yaw por cima. Excecao: drive_prop_16 (altar) e Z-up com raiz identidade.
            Quaternion importRot = inst.transform.localRotation;
            // drive_prop_16 ja importa em pe com rotacao identidade
            inst.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f) * importRot * Quaternion.Euler(pitchDeg, 0f, rollDeg);
            inst.transform.localScale = scale;

            foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                SafeDestroyComp(col, isCollider: true);
            // LODGroup do FBX reativava LOD1..3 (material importado sem textura) conforme a distância
            foreach (var lg in inst.GetComponentsInChildren<LODGroup>(true))
                SafeDestroyComp(lg, isCollider: false);
            foreach (var rr in inst.GetComponentsInChildren<Renderer>(true))
            {
                string rn = rr.name;
                if (rn == "Cube" || ((rn.Contains("_LOD1") || rn.Contains("_LOD2") || rn.Contains("_LOD3")) && !OnlyLodIsLod1(inst)))
                    rr.gameObject.SetActive(false);
            }

            ApplyScenarioMaterials(inst, modelName, overrideMat, isPalm, isFoliage);

            // Garante orientação em pé (corrige eventuais FBX exportados Z-up) e apoia firmemente no solo
            var rs = inst.GetComponentsInChildren<Renderer>(true);
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                // Props do Mayke: FBX Z-up; pecas baixas (lajes, plataforma, degraus, tanque) tem Y >= 0.72*max e escapavam da heuristica, ficando de lado
                bool driveUpright = false;
                // (heuristica de proporcao removida: a orientacao vem da rotacao de importacao do prefab)
                // Corrige FBX importados 100x menores (unidade cm gravada como metro em parte dos assets Poly Haven):
                // usa a maior dimensão esperada do modelo; se o bounds ficar bem abaixo, multiplica por 100.
                float expDim = ExpectedModelDim(modelName);
                float curDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                if (expDim > 0f && curDim > 0.0001f && curDim < expDim * scale.x * 0.15f)
                {
                    inst.transform.localScale *= 100f;
                    b = rs[0].bounds;
                    for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                }
                // Normaliza altura realista para palmeiras e paredes de pedreira
                float targetH = 0f;
                string mn = modelName.ToLowerInvariant();
                if (mn.Contains("coqueiro")) targetH = 11.5f * scale.y;
                else if (mn.Contains("tamareira_alta")) targetH = 10.2f * scale.y;
                else if (mn.Contains("tamareira_inclinada")) targetH = 9.0f * scale.y;
                else if (mn.Contains("tamareira_jovem")) targetH = 6.2f * scale.y;
                else if (mn.Contains("touceira")) targetH = 8.4f * scale.y;
                else if (mn.Contains("reeds_juncos")) targetH = 2.0f * scale.y;
                else if (mn.Contains("modular_fort")) targetH = 5.4f * scale.y;
                else if (mn.Contains("island_tree")) targetH = 9.5f * scale.y;
                if (targetH > 0.1f && b.size.y > 0.05f)
                {
                    float factor = targetH / b.size.y;
                    inst.transform.localScale *= factor;
                    b = rs[0].bounds;
                    for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                }
                inst.transform.position += new Vector3(0f, pos.y - b.min.y - 0.08f, 0f);
            }
            _spawnedProps.Add(new BiomePropRecord
            {
                Go = inst,
                Model = modelName,
                IsFlushSlab = false,
                IsFoliage = isFoliage
            });
            return inst;
        }

        /// <summary>coqueiro_alto v2 tem um unico mesh chamado *_LOD1; nesse caso ele e o mesh principal.</summary>
        private static bool OnlyLodIsLod1(GameObject inst)
        {
            bool hasLod0 = false, hasLod1 = false;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                string n = mf.name;
                if (n.Contains("_LOD1")) hasLod1 = true;
                else if (!n.Contains("_LOD2") && !n.Contains("_LOD3") && n != "Cube") hasLod0 = true;
            }
            return hasLod1 && !hasLod0;
        }

        private void ApplyScenarioMaterials(GameObject inst, string modelName, Material overrideMat, bool isPalm, bool isFoliage)
        {
            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
                // FBX Poly Haven trazem LOD1..LOD3 (e às vezes um Cube de preview) junto do LOD0; sem LODGroup todos desenham sobrepostos
                string rn = r.name;
                if (rn == "Cube" || ((rn.Contains("_LOD1") || rn.Contains("_LOD2") || rn.Contains("_LOD3")) && !OnlyLodIsLod1(inst)))
                {
                    r.enabled = false;
                    continue;
                }

                if (overrideMat != null)
                {
                    var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int k = 0; k < arr.Length; k++) arr[k] = overrideMat;
                    r.sharedMaterials = arr;
                    continue;
                }

                var mats = r.sharedMaterials;
                var newMats = new Material[Mathf.Max(1, mats.Length)];
                for (int k = 0; k < newMats.Length; k++)
                {
                    string mName = (k < mats.Length && mats[k] != null ? mats[k].name : r.name).ToLowerInvariant();
                    newMats[k] = ResolveMaterialForModel(modelName, mName, isPalm, isFoliage);
                }
                r.sharedMaterials = newMats;
            }
        }

        private Material ResolveMaterialForModel(string modelName, string matName, bool isPalm, bool isFoliage)
        {
            string m = modelName.ToLowerInvariant();

            if (m.StartsWith("ruin_vm_"))
                return GetOrCreatePbrMat("Mat_RuinSandstone", "modular_fort_01_wall_diff_2k", "modular_fort_01_wall_nor_gl_2k", new Color(1.02f, 0.94f, 0.80f), 0.20f);

            if (m.StartsWith("drive_prop_"))
            {
                string id = m.Substring("drive_prop_".Length);
                if (matName.Contains("water") || matName.Contains("teal"))
                    return GetOrCreateDriveTankWater();
                bool crystal = matName.Contains("chalcedony");
                var dm = GetOrCreatePbrMat("Mat_Drive_" + id + (crystal ? "_crystal" : ""), "drive" + id + "_diff", "drive" + id + "_nor", DriveTint(id), crystal ? 0.72f : (id == "13" || id == "14" ? 0.32f : 0.24f), id == "01" ? 0.35f : 0f);
                if (id == "02" || id == "03")
                {
                    var em = LoadTex("drive" + id + "_emis");
                    if (em != null && dm.HasProperty("_EmissionMap"))
                    {
                        dm.SetTexture("_EmissionMap", em);
                        dm.EnableKeyword("_EMISSION");
                        dm.SetColor("_EmissionColor", id == "02" ? new Color(2.2f, 1.5f, 0.8f) : new Color(0.9f, 1.2f, 1.6f));
                        dm.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    }
                }
                return dm;
            }

            if (isPalm)
            {
                // Rachis/Stalk das palmeiras: UV unico em (0,0). Sao tubos finos entre foliolos; com SSAO + sombra propria
                // ficavam pretos. Material proprio sem normal map, sem receber sombra e com leve emissao da cor da folha.
                if (matName.Contains("rachis") || matName.Contains("stalk"))
                    return GetOrCreateRachisMat(m.Contains("coqueiro"));
                bool isFrond = matName.Contains("frond") || matName.Contains("leaf") || matName.Contains("folha") || matName.Contains("crown") || matName.Contains("blade")
                               || matName.Contains("rachis") || matName.Contains("stalk");
                if (m.Contains("coqueiro"))
                {
                    return isFrond
                        ? GetOrCreatePbrMat("Mat_CocoFrond", "coconut_palm_frond_diff_2k", "coconut_palm_frond_nor_gl_2k", new Color(1.08f, 1.15f, 0.90f), 0.26f, 0f, false, true)
                        : GetOrCreatePbrMat("Mat_CocoBark", "palm_tree_bark_diff_2k", "palm_tree_bark_nor_gl_2k", Color.white, 0.18f);
                }
                return isFrond
                    ? GetOrCreatePbrMat("Mat_DateFrond", "date_palm_frond_diff_2k", "date_palm_frond_nor_gl_2k", new Color(1.08f, 1.15f, 0.90f), 0.26f, 0f, false, true)
                    : GetOrCreatePbrMat("Mat_DateBark", "palm_bark_diff_2k", "palm_bark_nor_gl_2k", Color.white, 0.18f);
            }

            if (m.Contains("reeds_juncos"))
                return GetOrCreatePbrMat("Mat_ReedBlade", "reed_blade_diff_2k", "reed_blade_nor_gl_2k", Color.white, 0.25f, 0f, false, true);

            if (m.Contains("fern_02"))
                return GetOrCreatePbrMat("Mat_Fern02", "fern_02_diff_2k", "fern_02_nor_gl_2k", Color.white, 0.26f, 0f, true, true);

            if (m.Contains("grass_bermuda"))
                return GetOrCreatePbrMat("Mat_GrassBermuda", "grass_bermuda_01_diff_2k", "grass_bermuda_01_nor_gl_2k", Color.white, 0.24f, 0f, true, true);

            if (m.Contains("shrub_02"))
                return GetOrCreatePbrMat("Mat_Shrub02", "shrub_02_diff_2k", "shrub_02_nor_gl_2k", Color.white, 0.25f, 0f, true, true);

            if (m.Contains("shrub_03"))
                return GetOrCreatePbrMat("Mat_Shrub03", "shrub_03_diff_2k", "shrub_03_nor_gl_2k", Color.white, 0.25f, 0f, true, true);

            if (m.Contains("shrub_04"))
                return GetOrCreatePbrMat("Mat_Shrub04", "shrub_04_diff_2k", "shrub_04_nor_gl_2k", Color.white, 0.25f, 0f, true, true);

            if (m.Contains("rooibos"))
                return GetOrCreatePbrMat("Mat_Rooibos", "wild_rooibos_bush_diff_2k", "wild_rooibos_bush_nor_gl_2k", Color.white, 0.22f, 0f, true, true);

            if (m.Contains("succulent"))
                return GetOrCreatePbrMat("Mat_Succulent", "cheiridopsis_succulent_diff_2k", "cheiridopsis_succulent_nor_gl_2k", Color.white, 0.30f);

            if (m.Contains("iceplant"))
                return GetOrCreatePbrMat("Mat_Iceplant", "crystalline_iceplant_diff_2k", "crystalline_iceplant_nor_gl_2k", Color.white, 0.34f);

            if (m.Contains("didelta"))
                return GetOrCreatePbrMat("Mat_Didelta", "didelta_spinosa_diff_2k", "didelta_spinosa_nor_gl_2k", Color.white, 0.24f, 0f, true, true);

            if (m.Contains("quiver_tree_01"))
                return matName.Contains("leaf")
                    ? GetOrCreatePbrMat("Mat_Quiver01Leaf", "quiver_tree_01_leaf_diff_2k", "quiver_tree_01_leaf_nor_gl_2k", Color.white, 0.25f, 0f, true, true)
                    : GetOrCreatePbrMat("Mat_Quiver01Trunk", "quiver_tree_01_trunk_diff_2k", "quiver_tree_01_trunk_nor_gl_2k", Color.white, 0.20f);

            if (m.Contains("quiver_tree_02"))
                return GetOrCreatePbrMat("Mat_Quiver02", "quiver_tree_02_diff_2k", "quiver_tree_02_nor_gl_2k", Color.white, 0.22f);

            if (m.Contains("dead_branch"))
                return GetOrCreatePbrMat("Mat_DeadBranch", "dead_quiver_branch_01_diff_2k", "dead_quiver_branch_01_nor_gl_2k", Color.white, 0.18f);

            if (m.Contains("island_tree_02"))
                return matName.Contains("leaf") || matName.Contains("foliage")
                    ? GetOrCreatePbrMat("Mat_IslandTreeLeaf", "island_tree_02_leaves_diff_2k", "island_tree_02_leaves_nor_gl_2k", new Color(0.40f, 0.72f, 0.26f), 0.28f, 0f, true, true)
                    : GetOrCreatePbrMat("Mat_IslandTreeBark", "island_tree_02_branches_diff_2k", "island_tree_02_bark_nor_gl_2k", Color.white, 0.20f);

            if (m.Contains("modular_fort"))
            {
                if (matName.Contains("trim"))
                    return GetOrCreatePbrMat("Mat_FortTrim", "modular_fort_01_trim_diff_2k", "modular_fort_01_trim_nor_gl_2k", new Color(0.95f, 0.90f, 0.82f), 0.22f);
                if (matName.Contains("plaster"))
                    return GetOrCreatePbrMat("Mat_FortPlaster", "modular_fort_01_plaster_diff_2k", "modular_fort_01_plaster_nor_gl_2k", new Color(0.92f, 0.86f, 0.78f), 0.20f);
                return GetOrCreatePbrMat("Mat_FortWall", "modular_fort_01_wall_diff_2k", "modular_fort_01_wall_nor_gl_2k", new Color(0.94f, 0.88f, 0.80f), 0.24f);
            }

            if (m.Contains("cliff_namaqualand_01"))
                return GetOrCreatePbrMat("Mat_CliffNamaq01", "namaqualand_cliff_01_diff_2k", "namaqualand_cliff_01_nor_gl_2k", new Color(1.06f, 0.98f, 0.90f), 0.18f, 0f, false, true);
            if (m.Contains("cliff_namaqualand_02"))
                return GetOrCreatePbrMat("Mat_CliffNamaq02", "namaqualand_cliff_02_diff_2k", "namaqualand_cliff_02_nor_gl_2k", new Color(1.06f, 0.98f, 0.90f), 0.18f, 0f, false, true);
            if (m.Contains("cliff_coastal"))
                return GetOrCreatePbrMat("Mat_CliffCoastal", "coastal_cliff_01_diff_2k", "coastal_cliff_01_nor_gl_2k", new Color(1.06f, 0.98f, 0.90f), 0.20f, 0f, false, true);
            if (m.Contains("rock_face_01"))
                return GetOrCreatePbrMat("Mat_RockFace01", "rock_face_01_diff_2k", "rock_face_01_nor_gl_2k", new Color(1.05f, 0.98f, 0.90f), 0.22f, 0f, false, true);
            if (m.Contains("rock_face_02"))
                return GetOrCreatePbrMat("Mat_RockFace02", "rock_face_02_diff_2k", "rock_face_02_nor_gl_2k", new Color(1.05f, 0.98f, 0.90f), 0.22f, 0f, false, true);
            if (m.Contains("rock_boulder_01"))
                return GetOrCreatePbrMat("Mat_Boulder01", "boulder_01_diff_2k", "boulder_01_nor_gl_2k", Color.white, 0.22f);
            if (m.Contains("rock_boulder_02"))
                return GetOrCreatePbrMat("Mat_Boulder02", "namaqualand_boulder_02_diff_2k", "namaqualand_boulder_02_nor_gl_2k", Color.white, 0.20f);
            if (m.Contains("rock_boulder_03"))
                return GetOrCreatePbrMat("Mat_Boulder03", "namaqualand_boulder_03_diff_2k", "namaqualand_boulder_03_nor_gl_2k", Color.white, 0.20f);
            if (m.Contains("rock_boulder_04"))
                return GetOrCreatePbrMat("Mat_Boulder04", "namaqualand_boulder_04_diff_2k", "namaqualand_boulder_04_nor_gl_2k", Color.white, 0.20f);
            if (m.Contains("rock_07"))
                return GetOrCreatePbrMat("Mat_Rock07", "rock_07_diff_2k", "rock_07_nor_gl_2k", Color.white, 0.20f);
            if (m.Contains("rock_09"))
                return GetOrCreatePbrMat("Mat_Rock09", "rock_09_diff_2k", "rock_09_nor_gl_2k", Color.white, 0.20f);
            if (m.Contains("rock_stone_01"))
                return GetOrCreatePbrMat("Mat_Stone01", "stone_01_diff_2k", "stone_01_nor_gl_2k", Color.white, 0.22f);
            if (m.Contains("rock_rubble_small"))
                return GetOrCreatePbrMat("Mat_RubbleSmall", "sand_rocks_small_01_diff_2k", "sand_rocks_small_01_nor_gl_2k", Color.white, 0.20f);
            if (m.Contains("shore_rock_moss"))
                return GetOrCreatePbrMat("Mat_ShoreRockMoss", "rock_moss_set_01_diff_2k", null, Color.white, 0.28f);
            if (m.Contains("pickaxe"))
                return GetOrCreatePbrMat("Mat_Pickaxe", "picke_dirty_01_diff_2k", "picke_dirty_01_nor_gl_2k", Color.white, 0.35f, 0.35f);
            if (m.Contains("sledgehammer"))
                return GetOrCreatePbrMat("Mat_Sledgehammer", "sledgehammer_01_diff_2k", "sledgehammer_01_nor_gl_2k", Color.white, 0.35f, 0.40f);
            if (m.Contains("wooden_ladder"))
                return GetOrCreatePbrMat("Mat_WoodenLadder", "wooden_ladder_diff_2k", "wooden_ladder_nor_gl_2k", Color.white, 0.20f);

            return GetOrCreatePbrMat("Mat_FallbackRock", "rock_face_diff_2k", "rock_face_nor_gl_2k", Color.white, 0.22f, 0f, isFoliage, isFoliage);
        }

        // =========================================================================
        // CAMADA 1: SOLO ÚNICO ESCULPIDO DE ALTA RESOLUÇÃO (6×4 chunks, ~0.5m)
        // Shader: PlanetDiscover/KharDun/RealisticSoil (fallback PD_KharDunGroundBiomeBlend)
        // =========================================================================
        private void BuildSculptedSoilTerrain(KharDunCenarioAGridData grid)
        {
            float mapW = KharDunCenarioAGridData.Width * KharDunCenarioAGridData.TileSizeMeters;
            float mapD = KharDunCenarioAGridData.Height * KharDunCenarioAGridData.TileSizeMeters;

            // Resolução ~0.5m por vértice dividida em 6×4 chunks sem emendas
            const int cellsPerChunkX = 77; // 6 * 77 = 462 -> 0.4987m por vértice
            const int cellsPerChunkZ = 70; // 4 * 70 = 280 -> 0.5029m por vértice
            int totalCellsX = SoilChunkCountX * cellsPerChunkX;
            int totalCellsZ = SoilChunkCountZ * cellsPerChunkZ;
            float stepX = mapW / totalCellsX;
            float stepZ = mapD / totalCellsZ;

            BakeSoilControlMaps(grid, mapW, mapD, SoilControlTexRes, out Texture2D ctrl0, out Texture2D ctrl1);
            Material soilMat = BuildSculptedSoilMaterial(ctrl0, ctrl1);

            var soilRoot = new GameObject(SculptedSoilRootName);
            soilRoot.transform.SetParent(transform, false);
            soilRoot.transform.position = Vector3.zero;
            soilRoot.layer = 0;

            int chunkIdx = 0;
            for (int cz = 0; cz < SoilChunkCountZ; cz++)
            for (int cx = 0; cx < SoilChunkCountX; cx++)
            {
                int startX = cx * cellsPerChunkX;
                int startZ = cz * cellsPerChunkZ;
                Mesh mesh = BuildSculptedSoilChunkMesh(
                    grid, startX, startZ, cellsPerChunkX, cellsPerChunkZ,
                    stepX, stepZ, mapW, mapD, chunkIdx);
                _ownedSoilMeshes.Add(mesh);

                // Inclui token "Ground" no nome para SolidWorldPropColliders.IsWalkableGroundCollider
                var chunkGo = new GameObject($"{SculptedSoilChunkPrefix}{chunkIdx:00}");
                chunkGo.transform.SetParent(soilRoot.transform, false);
                chunkGo.transform.localPosition = Vector3.zero;
                chunkGo.layer = 0;

                var mf = chunkGo.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;

                var mr = chunkGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = soilMat;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;

                var mc = chunkGo.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
                mc.convex = false;
                mc.enabled = true;

                chunkIdx++;
            }

            Physics.SyncTransforms();
        }

        private void BakeSoilControlMaps(
            KharDunCenarioAGridData grid,
            float mapW,
            float mapD,
            int res,
            out Texture2D ctrl0,
            out Texture2D ctrl1)
        {
            ctrl0 = new Texture2D(res, res, TextureFormat.RGBA32, false, true)
            {
                name = "KharDun_Phase1_SoilControl0",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            ctrl1 = new Texture2D(res, res, TextureFormat.RGBA32, false, true)
            {
                name = "KharDun_Phase1_SoilControl1",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var p0 = new Color32[res * res];
            var p1 = new Color32[res * res];
            const float eps = 0.5f;

            for (int py = 0; py < res; py++)
            {
                float v = (py + 0.5f) / res;
                float wz = v * mapD;
                int row = py * res;
                for (int px = 0; px < res; px++)
                {
                    float u = (px + 0.5f) / res;
                    float wx = u * mapW;

                    float hL = KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, wx - eps, wz);
                    float hR = KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, wx + eps, wz);
                    float hD = KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, wx, wz - eps);
                    float hU = KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, wx, wz + eps);
                    Vector3 n = new Vector3(hL - hR, 2f * eps, hD - hU).normalized;
                    float slope01 = Mathf.Clamp01(1f - Mathf.Clamp01(n.y));

                    KharDunTerrainSculptRules.ComputeCenarioASoilWeights(grid, wx, wz, slope01, out float[] w);

                    p0[row + px] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(w[0] * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(w[1] * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(w[2] * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(w[3] * 255f), 0, 255));
                    p1[row + px] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(w[4] * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(w[5] * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(w[6] * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(w[7] * 255f), 0, 255));
                }
            }

            ctrl0.SetPixels32(p0);
            ctrl0.Apply(false, false);
            ctrl1.SetPixels32(p1);
            ctrl1.Apply(false, false);
            _ownedSoilTextures.Add(ctrl0);
            _ownedSoilTextures.Add(ctrl1);
        }

        private Material BuildSculptedSoilMaterial(Texture2D ctrl0, Texture2D ctrl1)
        {
            Shader soilShader = Shader.Find("PlanetDiscover/KharDun/RealisticSoil")
                             ?? Resources.Load<Shader>("Shaders/Environment/PD_KharDunRealisticSoil")
                             ?? Shader.Find("PlanetDiscover/KharDun/GroundBiomeBlend")
                             ?? Resources.Load<Shader>("Shaders/Environment/PD_KharDunGroundBiomeBlend")
                             ?? _shLit
                             ?? Shader.Find("Standard");

            var mat = new Material(soilShader) { name = "Mat_KharDun_Phase1_SculptedSoil" };
            bool isRealisticSoil = soilShader != null
                && soilShader.name.IndexOf("RealisticSoil", StringComparison.OrdinalIgnoreCase) >= 0;

            // Ordem EXATA de KharDunTerrainSculptRules:
            // 0=SandDry, 1=CrackedEarth, 2=Gravel, 3=CliffRock, 4=WetSand, 5=AridGrass, 6=SporeAsh, 7=VolcanicDark
            string[] diffNames =
            {
                "sand_01_diff_2k",
                "cracked_red_ground_diff_2k",
                "gravel_ground_01_diff_2k",
                "rock_face_diff_2k",
                "damp_sand_diff_2k",
                "sparse_grass_diff_2k",
                "dry_mud_field_001_diff_2k",
                "dry_ground_rocks_diff_2k"
            };
            string[] norNames =
            {
                "sand_01_nor_gl_2k",
                "cracked_red_ground_nor_gl_2k",
                "gravel_ground_01_nor_gl_2k",
                "rock_face_nor_gl_2k",
                "damp_sand_nor_gl_2k",
                "sparse_grass_nor_gl_2k",
                "dry_mud_field_001_nor_gl_2k",
                "dry_ground_rocks_nor_gl_2k"
            };

            Texture2D baseSand = LoadTex(diffNames[0]);
            if (baseSand != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", baseSand);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", baseSand);
            }

            if (isRealisticSoil)
            {
                if (mat.HasProperty("_Control0")) mat.SetTexture("_Control0", ctrl0);
                if (mat.HasProperty("_Control1")) mat.SetTexture("_Control1", ctrl1);

                for (int i = 0; i < 8; i++)
                {
                    var d = LoadTex(diffNames[i]);
                    var n = LoadTex(norNames[i]);
                    if (d != null && mat.HasProperty($"_Layer{i}Map")) mat.SetTexture($"_Layer{i}Map", d);
                    if (n != null && mat.HasProperty($"_Layer{i}Normal")) mat.SetTexture($"_Layer{i}Normal", n);
                }

                if (mat.HasProperty("_NormalStrength")) mat.SetFloat("_NormalStrength", 0.96f);
                if (mat.HasProperty("_HeightBlend")) mat.SetFloat("_HeightBlend", 1.70f);
                if (mat.HasProperty("_BlendDepth")) mat.SetFloat("_BlendDepth", 0.18f);
                if (mat.HasProperty("_AntiTileMix")) mat.SetFloat("_AntiTileMix", 0.48f);
                if (mat.HasProperty("_MacroStrength")) mat.SetFloat("_MacroStrength", 0.24f);
                if (mat.HasProperty("_WetnessDarken")) mat.SetFloat("_WetnessDarken", 0.28f);
                if (mat.HasProperty("_WetnessSmoothness")) mat.SetFloat("_WetnessSmoothness", 0.30f);
                if (mat.HasProperty("_AOStrength")) mat.SetFloat("_AOStrength", 0.72f);
            }
            else
            {
                // Fallback limpo para PD_KharDunGroundBiomeBlend (testes headless / sem RealisticSoil)
                if (baseSand != null && mat.HasProperty("_SandMap")) mat.SetTexture("_SandMap", baseSand);
                var sandN = LoadTex(norNames[0]);
                if (sandN != null && mat.HasProperty("_SandNormal")) mat.SetTexture("_SandNormal", sandN);
                var rockD = LoadTex(diffNames[3]);
                var rockN = LoadTex(norNames[3]);
                if (rockD != null && mat.HasProperty("_RockMap")) mat.SetTexture("_RockMap", rockD);
                if (rockN != null && mat.HasProperty("_RockNormal")) mat.SetTexture("_RockNormal", rockN);
                var caveD = LoadTex(diffNames[7]);
                var caveN = LoadTex(norNames[7]);
                if (caveD != null && mat.HasProperty("_CaveMap")) mat.SetTexture("_CaveMap", caveD);
                if (caveN != null && mat.HasProperty("_CaveNormal")) mat.SetTexture("_CaveNormal", caveN);
            }

            _ownedSoilMaterials.Add(mat);
            return mat;
        }

        private static Mesh BuildSculptedSoilChunkMesh(
            KharDunCenarioAGridData grid,
            int startX,
            int startZ,
            int cellsX,
            int cellsZ,
            float stepX,
            float stepZ,
            float mapW,
            float mapD,
            int chunkIdx)
        {
            int vxCount = cellsX + 1;
            int vzCount = cellsZ + 1;
            int vertTotal = vxCount * vzCount;
            var verts = new Vector3[vertTotal];
            var norms = new Vector3[vertTotal];
            var tangs = new Vector4[vertTotal];
            var uvs = new Vector2[vertTotal];
            var cols = new Color32[vertTotal];
            var tris = new int[cellsX * cellsZ * 6];

            const float eps = 0.5f;
            float invW = 1f / mapW;
            float invD = 1f / mapD;

            int vIdx = 0;
            for (int lz = 0; lz < vzCount; lz++)
            {
                float wz = (startZ + lz) * stepZ;
                float v = Mathf.Clamp01(wz * invD);
                for (int lx = 0; lx < vxCount; lx++)
                {
                    float wx = (startX + lx) * stepX;
                    float u = Mathf.Clamp01(wx * invW);
                    float wy = KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, wx, wz);

                    float hL = KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, wx - eps, wz);
                    float hR = KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, wx + eps, wz);
                    float hD = KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, wx, wz - eps);
                    float hU = KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, wx, wz + eps);
                    Vector3 n = new Vector3(hL - hR, 2f * eps, hD - hU).normalized;
                    Vector3 t = Vector3.Cross(Vector3.forward, n);
                    if (t.sqrMagnitude < 1e-4f) t = Vector3.right;
                    else t.Normalize();

                    // AO suave em cavidades/encostas (canal Alpha usado por PD_KharDunRealisticSoil)
                    float slope = Mathf.Clamp01(1f - Mathf.Clamp01(n.y));
                    float ao = Mathf.Clamp01(1f - slope * 0.28f);
                    byte aoB = (byte)Mathf.RoundToInt(ao * 255f);

                    verts[vIdx] = new Vector3(wx, wy, wz);
                    norms[vIdx] = n;
                    tangs[vIdx] = new Vector4(t.x, t.y, t.z, 1f);
                    uvs[vIdx] = new Vector2(u, v);
                    cols[vIdx] = new Color32(255, 255, 255, aoB);
                    vIdx++;
                }
            }

            int tIdx = 0;
            for (int lz = 0; lz < cellsZ; lz++)
            for (int lx = 0; lx < cellsX; lx++)
            {
                int i0 = lz * vxCount + lx;
                int i1 = i0 + 1;
                int i2 = i0 + vxCount;
                int i3 = i2 + 1;
                tris[tIdx++] = i0;
                tris[tIdx++] = i2;
                tris[tIdx++] = i1;
                tris[tIdx++] = i1;
                tris[tIdx++] = i2;
                tris[tIdx++] = i3;
            }

            var mesh = new Mesh { name = $"{SculptedSoilChunkPrefix}{chunkIdx:00}_Mesh" };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.tangents = tangs;
            mesh.uv = uvs;
            mesh.colors32 = cols;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Desativa o chão baked legado (ZA_Chao_* e TerrainA_*) SOMENTE APÓS o novo solo esculpido
        /// possuir MeshColliders ativos, evitando duplo chão/z-fighting.
        /// PRESERVA intactos: ZA_Montanhas_ForaDoGrid, sockets, colina de Valerius, CrashedShip,
        /// CaveEntrance_Arch e todos os objetos interagíveis [F] (InteractableVisualGuard).
        /// </summary>
        public int RetireConflictingLegacyZoneAGround()
        {
            var soilRoot = transform.Find(SculptedSoilRootName);
            if (soilRoot == null) return 0;

            int activeSoilColliders = 0;
            var soilCols = soilRoot.GetComponentsInChildren<MeshCollider>(false);
            for (int i = 0; i < soilCols.Length; i++)
                if (soilCols[i] != null && soilCols[i].enabled && soilCols[i].sharedMesh != null)
                    activeSoilColliders++;

            if (activeSoilColliders <= 0)
            {
                Debug.LogWarning("[KharDunPhase1] Solo esculpido sem MeshColliders ativos — chão legado preservado.");
                return 0;
            }

            int retired = 0;
            var scene = gameObject.scene;
            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var candidates = new List<GameObject>(48);

            for (int i = 0; i < allTransforms.Length; i++)
            {
                var tr = allTransforms[i];
                if (tr == null) continue;
                var go = tr.gameObject;
                if (go.scene != scene) continue;
                if (tr.IsChildOf(transform)) continue;

                string n = go.name;
                if (n.StartsWith("ZA_Montanhas_ForaDoGrid", StringComparison.OrdinalIgnoreCase)) continue;
                if (!n.StartsWith("ZA_Chao_", StringComparison.OrdinalIgnoreCase) &&
                    !n.StartsWith("TerrainA_", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (ContainsProtectedAncestorOrDescendant(tr)) continue;
                candidates.Add(go);
            }

            for (int i = 0; i < candidates.Count; i++)
            {
                var go = candidates[i];
                if (go == null || !go.activeSelf) continue;

                var mrs = go.GetComponentsInChildren<MeshRenderer>(true);
                for (int r = 0; r < mrs.Length; r++)
                    if (mrs[r] != null) mrs[r].enabled = false;

                var cols = go.GetComponentsInChildren<Collider>(true);
                for (int c = 0; c < cols.Length; c++)
                    if (cols[c] != null) cols[c].enabled = false;

                go.SetActive(false);
                retired++;
            }

            RetiredLegacyGroundCount = retired;
            if (retired > 0)
                Physics.SyncTransforms();
            return retired;
        }

        private static bool IsProtectedObjectName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf("ZA_Montanhas_ForaDoGrid", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Socket_", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Valerius", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("MeditationHill", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("CrashedShip", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("CaveEntrance_Arch", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Interactable", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool ContainsProtectedAncestorOrDescendant(Transform tr)
        {
            for (Transform cur = tr; cur != null; cur = cur.parent)
                if (IsProtectedObjectName(cur.name)) return true;

            foreach (var child in tr.GetComponentsInChildren<Transform>(true))
            {
                if (child != tr && IsProtectedObjectName(child.name)) return true;
                var mbs = child.GetComponents<MonoBehaviour>();
                for (int i = 0; i < mbs.Length; i++)
                {
                    if (mbs[i] == null) continue;
                    string tn = mbs[i].GetType().Name;
                    if (tn.IndexOf("Interactable", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        tn.IndexOf("MeditationHill", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        tn.IndexOf("Chest", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        tn.IndexOf("Checkpoint", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        tn.IndexOf("Shrine", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        tn.IndexOf("Portal", StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
            }
            return false;
        }

        // =========================================================================
        // CAMADA 2: OÁSIS DA MIRAGEM (Água, Espuma, Palmeiras Modeladas, Juncos)
        // =========================================================================
        private void BuildOasis(KharDunCenarioAGridData grid)
        {
            var oasis = new GameObject("Biome_Oasis_Miragem");
            oasis.transform.SetParent(transform, false);
            float ox = KharDunCenarioAGridData.GridToWorldX(24f);
            float oz = KharDunCenarioAGridData.GridToWorldZ(7f);
            float centerSoilY = SampleUnifiedGroundY(grid, ox, oz);
            float rimWaterY = Mathf.Max(centerSoilY + 0.14f, grid.GetWorldYAt(24, 7) - 0.04f);
            Vector3 center = new Vector3(ox, rimWaterY, oz);

            // Superfície de água orgânica (malha radial, sem CreatePrimitive)
            var waterGo = new GameObject("Oasis_TurquoiseWater");
            waterGo.transform.SetParent(oasis.transform, false);
            waterGo.transform.position = center;
            var wf = waterGo.AddComponent<MeshFilter>();
            wf.sharedMesh = BuildOrganicDiscMesh(10.5f, 8.6f, 48, 0.14f);
            var wr = waterGo.AddComponent<MeshRenderer>();
            wr.sharedMaterial = BuildWaterMaterial();
            wr.shadowCastingMode = ShadowCastingMode.Off;
            wr.receiveShadows = true;

            // Reflexo: probe local sobre o lago
            var probeGo = new GameObject("Oasis_ReflectionProbe");
            probeGo.transform.SetParent(oasis.transform, false);
            probeGo.transform.position = center + new Vector3(0f, 2.5f, 0f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(30f, 16f, 26f);
            probe.resolution = 256;
            probe.intensity = 1f;
            probe.nearClipPlane = 0.3f;
            probe.farClipPlane = 400f;
            probe.RenderProbe();

            // Faixa de areia molhada escura na margem
            var wetGo = new GameObject("Oasis_WetShore");
            wetGo.transform.SetParent(oasis.transform, false);
            wetGo.transform.position = center + new Vector3(0f, 0.012f, 0f);
            var wetf = wetGo.AddComponent<MeshFilter>();
            wetf.sharedMesh = BuildOrganicRingMesh(10.0f, 12.6f, 8.1f, 10.5f, 48, 0.14f);
            var wetr = wetGo.AddComponent<MeshRenderer>();
            var wetM = new Material(_shLit) { name = "Mat_Oasis_WetShore_URP" };
            Color wetCol = new Color(0.30f, 0.24f, 0.17f, 0.62f);
            if (wetM.HasProperty("_BaseColor")) wetM.SetColor("_BaseColor", wetCol);
            if (wetM.HasProperty("_Smoothness")) wetM.SetFloat("_Smoothness", 0.72f);
            if (wetM.HasProperty("_Surface")) wetM.SetFloat("_Surface", 1f);
            if (wetM.HasProperty("_SrcBlend")) wetM.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (wetM.HasProperty("_DstBlend")) wetM.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (wetM.HasProperty("_ZWrite")) wetM.SetFloat("_ZWrite", 0f);
            wetM.SetOverrideTag("RenderType", "Transparent");
            wetM.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            wetM.renderQueue = (int)RenderQueue.Transparent - 1;
            wetr.sharedMaterial = wetM;
            wetr.shadowCastingMode = ShadowCastingMode.Off;

            // Anel de espuma na margem úmida
            var foamGo = new GameObject("Oasis_ShoreFoam");
            foamGo.transform.SetParent(oasis.transform, false);
            foamGo.transform.position = center + new Vector3(0f, 0.02f, 0f);
            var ff = foamGo.AddComponent<MeshFilter>();
            ff.sharedMesh = BuildOrganicRingMesh(8.8f, 11.4f, 7.1f, 9.5f, 48, 0.14f);
            var fr = foamGo.AddComponent<MeshRenderer>();
            fr.sharedMaterial = BuildFoamMaterial();
            fr.shadowCastingMode = ShadowCastingMode.Off;
            fr.receiveShadows = true;

            // Palmeiras modeladas de alta qualidade (/var/tmp/assets_cenario_fase1/palmeiras_modeladas/)
            (string model, float gx, float gy, float yaw, float scale)[] palms =
            {
                ("palm_tamareira_alta_reta",  19.4f, 4.2f,  25f, 1.05f),
                ("palm_tamareira_inclinada",  21.5f, 3.3f, 145f, 1.00f),
                ("palm_coqueiro_alto",        25.2f, 3.0f, 210f, 1.08f),
                ("palm_tamareira_alta_reta",  28.4f, 4.4f, 300f, 0.98f),
                ("palm_touceira",             29.5f, 6.8f,  60f, 0.95f),
                ("palm_tamareira_inclinada",  28.8f, 9.6f, 325f, 1.02f),
                ("palm_coqueiro_alto",        26.5f, 11.2f, 10f, 1.04f),
                ("palm_tamareira_jovem",      22.2f, 11.4f, 80f, 1.00f),
                ("palm_tamareira_inclinada",  18.8f, 9.8f,  50f, 0.96f),
                ("palm_touceira",             18.2f, 6.5f, 115f, 0.92f),
                ("palm_tamareira_jovem",      27.8f, 2.8f, 185f, 0.90f),
                ("palm_tamareira_alta_reta",  17.6f, 4.8f,  70f, 0.95f)
            };
            for (int i = 0; i < palms.Length; i++)
            {
                var p = palms[i];
                SpawnModel(oasis.transform, p.model, $"Oasis_Palm_{i + 1:00}_{p.model}",
                    TilePos(grid, p.gx, p.gy, -0.05f), p.yaw, Vector3.one * p.scale, isPalm: true);
            }

            // Árvores frondosas extras no fundo do oásis (decimated Poly Haven island_tree_02)
            SpawnModel(oasis.transform, "veg_island_tree_02", "Oasis_IslandTree_01",
                TilePos(grid, 18.2f, 2.8f, -0.1f), 40f, Vector3.one * 0.72f, isFoliage: true);
            SpawnModel(oasis.transform, "veg_island_tree_02", "Oasis_IslandTree_02",
                TilePos(grid, 29.8f, 3.2f, -0.1f), 195f, Vector3.one * 0.68f, isFoliage: true);

            // Juncos modelados na margem da lagoa (juncos_clump_01..03)
            (string model, float gx, float gy, float yaw, float sc)[] reeds =
            {
                ("reeds_juncos_01", 21.0f, 5.2f,  15f, 1.15f),
                ("reeds_juncos_02", 22.8f, 4.5f,  75f, 1.20f),
                ("reeds_juncos_03", 25.4f, 4.6f, 140f, 1.10f),
                ("reeds_juncos_01", 27.1f, 5.6f, 210f, 1.15f),
                ("reeds_juncos_02", 27.4f, 7.8f, 275f, 1.25f),
                ("reeds_juncos_03", 26.2f, 9.3f, 330f, 1.15f),
                ("reeds_juncos_01", 24.0f, 9.7f,  45f, 1.20f),
                ("reeds_juncos_02", 21.6f, 9.1f, 120f, 1.15f),
                ("reeds_juncos_03", 20.6f, 7.3f, 195f, 1.10f),
                ("reeds_juncos_01", 23.8f, 4.3f, 250f, 1.05f),
                ("reeds_juncos_02", 26.8f, 8.6f, 310f, 1.15f),
                ("reeds_juncos_03", 20.9f, 6.2f,  90f, 1.10f)
            };
            for (int i = 0; i < reeds.Length; i++)
            {
                var r = reeds[i];
                SpawnModel(oasis.transform, r.model, $"Oasis_Reeds_{i + 1:00}",
                    TilePos(grid, r.gx, r.gy, -0.04f), r.yaw, Vector3.one * r.sc, isFoliage: true);
            }

            // Pedras musgosas na margem do oásis
            (float gx, float gy, float yaw, float sc)[] shoreRocks =
            {
                (20.5f, 4.9f,  30f, 0.95f),
                (26.8f, 4.8f, 140f, 1.05f),
                (27.6f, 8.8f, 255f, 0.90f),
                (21.2f, 9.4f, 345f, 1.00f),
                (24.6f, 4.3f,  85f, 0.80f),
                (20.4f, 7.9f, 200f, 0.88f)
            };
            for (int i = 0; i < shoreRocks.Length; i++)
            {
                var sr = shoreRocks[i];
                SpawnModel(oasis.transform, "shore_rock_moss_set_01", $"Oasis_ShoreRock_{i + 1:00}",
                    TilePos(grid, sr.gx, sr.gy, -0.08f), sr.yaw, Vector3.one * sr.sc);
            }

            // Samambaias, grama bermuda e arbustos verdes nas bordas do oásis (sem obstruir arena)
            (string model, float gx, float gy, float yaw, float sc)[] oasisFlora =
            {
                ("veg_fern_02",           19.6f, 5.8f,  20f, 1.45f),
                ("veg_fern_02",           28.0f, 6.0f, 165f, 1.40f),
                ("veg_fern_02",           25.5f, 10.6f, 90f, 1.35f),
                ("veg_fern_02",           21.8f, 10.5f, 240f, 1.35f),
                ("veg_fern_02",  20.0f, 8.4f,  45f, 1.80f),
                ("veg_fern_02",  27.8f, 7.4f, 130f, 1.80f),
                ("veg_fern_02",  23.4f, 3.8f, 210f, 1.75f),
                ("veg_fern_02",  25.8f, 3.9f, 315f, 1.75f),
                ("veg_shrub_02",          18.8f, 8.2f,  60f, 1.10f),
                ("veg_shrub_02",          28.6f, 8.4f, 200f, 1.15f),
                ("veg_shrub_02",          23.2f, 11.1f, 330f, 1.05f)
            };
            for (int i = 0; i < oasisFlora.Length; i++)
            {
                var fl = oasisFlora[i];
                SpawnModel(oasis.transform, fl.model, $"Oasis_Flora_{i + 1:00}",
                    TilePos(grid, fl.gx, fl.gy, -0.02f), fl.yaw, Vector3.one * fl.sc, isFoliage: true);
            }
        }

        // =========================================================================
        // CAMADA 3..9: COMPOSICAO DE MUNDO PADRAO WOW / AION 2 (DS-232)
        // =========================================================================
        private GameObject PlaceGrounded(Transform parent, string model, string name, float gx, float gy, float yaw, Vector3 scale, float sink = 0.35f, bool isPalm = false, bool isFoliage = false, float pitch = 0f, float roll = 0f)
        {
            var inst = SpawnModel(parent, model, name, TilePos(_gridRef, gx, gy, 0f), yaw, scale, null, isPalm, isFoliage, pitch, roll);
            if (inst == null) return null;
            Bounds b = ActiveBounds(inst);
            float g = SampleUnifiedGroundY(_gridRef, b.center.x, b.center.z);
            inst.transform.position += new Vector3(0f, g - b.min.y - sink, 0f);
            return inst;
        }

        private GameObject PlaceByHeight(Transform parent, string model, string name, float gx, float gy, float yaw, float targetH, float sink = 0.2f, float pitch = 0f)
        {
            var inst = SpawnModel(parent, model, name, TilePos(_gridRef, gx, gy, 0f), yaw, Vector3.one, null, false, false, pitch, 0f);
            if (inst == null) return null;
            Bounds b = ActiveBounds(inst);
            if (b.size.y > 0.01f) inst.transform.localScale *= targetH / b.size.y;
            b = ActiveBounds(inst);
            float g = SampleUnifiedGroundY(_gridRef, b.center.x, b.center.z);
            inst.transform.position += new Vector3(0f, g - b.min.y - sink, 0f);
            return inst;
        }

        private void PlaceRockCluster(Transform parent, string tag, float gx, float gy, int seed, float sc, bool addQuiver = false, bool addSucculent = false)
        {
            var rng = new System.Random(seed);
            string[] bigs = { "rock_boulder_04", "rock_boulder_02", "rock_boulder_03", "rock_07", "rock_09" };
            float yaw = (float)rng.NextDouble() * 360f;
            PlaceGrounded(parent, bigs[rng.Next(bigs.Length)], tag + "_Main", gx, gy, yaw, new Vector3(sc, sc * 0.92f, sc), sink: 0.45f * sc);
            PlaceGrounded(parent, bigs[rng.Next(bigs.Length)], tag + "_SubA", gx + 1.25f, gy + 0.55f, yaw + 85f, Vector3.one * (sc * 0.62f), sink: 0.30f * sc);
            PlaceGrounded(parent, "rock_boulder_01", tag + "_SubB", gx - 1.05f, gy + 0.75f, yaw - 50f, Vector3.one * (sc * 0.55f), sink: 0.25f * sc);
            if (addQuiver)
                PlaceGrounded(parent, (seed % 2 == 0) ? "veg_quiver_tree_01" : "veg_quiver_tree_02", tag + "_Quiver", gx + 0.35f, gy - 1.35f, yaw + 30f, Vector3.one * 1.15f, sink: 0.12f, isFoliage: true);
            if (addSucculent)
            {
                PlaceGrounded(parent, "veg_succulent", tag + "_Succ", gx - 0.5f, gy - 1.1f, yaw, Vector3.one * 2.1f, sink: 0.08f);
                PlaceGrounded(parent, "veg_iceplant", tag + "_Ice", gx + 0.9f, gy - 0.9f, yaw + 120f, Vector3.one * 2.0f, sink: 0.08f);
            }
        }

        private static float WorldToGridFX(float wx)
            => wx / KharDunCenarioAGridData.TileSizeMeters - 0.5f;

        private static float WorldToGridFZ(float wz)
            => (KharDunCenarioAGridData.Height - 1) - (wz / KharDunCenarioAGridData.TileSizeMeters - 0.5f);

        private static bool TryGetCaveSocketWorld(KharDunCenarioAGridData grid, out Vector2 caveXZ, out float caveYawDeg)
        {
            caveXZ = new Vector2(KharDunCenarioAGridData.GridToWorldX(67f), KharDunCenarioAGridData.GridToWorldZ(10f));
            caveYawDeg = 225f;
            if (grid?.Sockets == null) return false;
            for (int i = 0; i < grid.Sockets.Count; i++)
            {
                var s = grid.Sockets[i];
                if (s.Category == KharDunSocketCategory.CaveEntrance)
                {
                    caveXZ = new Vector2(KharDunCenarioAGridData.GridToWorldX(s.GridX), KharDunCenarioAGridData.GridToWorldZ(s.GridY));
                    caveYawDeg = s.YawDegrees;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Corredor sagrado de aproximação da caverna real (`Socket_CaveEntrance_Arch`, yaw 225° -> sudoeste).
        /// Fonte única de verdade compartilhada entre o construtor de bioma e o espalhamento GPU-instanciado.
        /// </summary>
        public static bool IsInCaveForecourtCorridor(
            Vector2 caveXZ,
            float caveYawDeg,
            float wx,
            float wz,
            float fwdMin = -14.0f,
            float fwdMax = 29.0f,
            float halfWidth = 12.5f,
            float archRadius = 13.5f)
        {
            float dx = wx - caveXZ.x;
            float dz = wz - caveXZ.y;
            if (dx * dx + dz * dz <= archRadius * archRadius) return true;
            float rad = caveYawDeg * Mathf.Deg2Rad;
            float ox = Mathf.Sin(rad), oz = Mathf.Cos(rad);
            float sx = Mathf.Cos(rad), sz = -Mathf.Sin(rad);
            float fwd = dx * ox + dz * oz;
            float lat = dx * sx + dz * sz;
            return fwd >= fwdMin && fwd <= fwdMax && Mathf.Abs(lat) <= halfWidth;
        }

        private static bool IsBlockedForWorldProp(
            KharDunCenarioAGridData grid,
            float gx,
            float gy,
            int clearanceTiles = 0,
            bool checkCaveForecourt = true,
            bool checkValeriusHill = true,
            float socketClearTiles = 3.0f)
        {
            int ix = Mathf.RoundToInt(gx);
            int iy = Mathf.RoundToInt(gy);
            if (ix < 0 || ix >= KharDunCenarioAGridData.Width || iy < 0 || iy >= KharDunCenarioAGridData.Height)
                return true;

            for (int dy = -clearanceTiles; dy <= clearanceTiles; dy++)
            for (int dx = -clearanceTiles; dx <= clearanceTiles; dx++)
            {
                int nx = ix + dx, ny = iy + dy;
                if (nx < 0 || nx >= KharDunCenarioAGridData.Width || ny < 0 || ny >= KharDunCenarioAGridData.Height) continue;
                if (grid.Walkable[nx, ny]) return true;
            }

            if (checkValeriusHill && gx >= 61.5f && gx <= 71.5f && gy >= 22.0f && gy <= 34.5f)
                return true;

            float ejDx = gx - 60f, ejDy = gy - 21f;
            if (ejDx * ejDx + ejDy * ejDy <= 4.5f * 4.5f) return true;

            float wx = KharDunCenarioAGridData.GridToWorldX(gx);
            float wz = KharDunCenarioAGridData.GridToWorldZ(gy);
            if (checkCaveForecourt)
            {
                TryGetCaveSocketWorld(grid, out Vector2 caveXZ, out float caveYaw);
                if (IsInCaveForecourtCorridor(caveXZ, caveYaw, wx, wz)) return true;
            }

            if (socketClearTiles > 0f && grid.Sockets != null)
            {
                float r2 = socketClearTiles * socketClearTiles;
                for (int i = 0; i < grid.Sockets.Count; i++)
                {
                    var s = grid.Sockets[i];
                    float sdx = gx - s.GridX, sdy = gy - s.GridY;
                    if (sdx * sdx + sdy * sdy <= r2) return true;
                }
            }
            return false;
        }

        private static bool TrySnapCliffToRock(KharDunCenarioAGridData grid, ref float gx, ref float gy, int maxRadiusTiles = 6)
        {
            if (!IsBlockedForWorldProp(grid, gx, gy, clearanceTiles: 0, checkCaveForecourt: true, checkValeriusHill: true, socketClearTiles: 3.6f))
                return true;

            int bx = Mathf.RoundToInt(gx), by = Mathf.RoundToInt(gy);
            float bestD2 = float.MaxValue;
            int bestX = -1, bestY = -1;
            for (int r = 1; r <= maxRadiusTiles; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r) continue;
                    int nx = bx + dx, ny = by + dy;
                    if (nx < 1 || nx >= KharDunCenarioAGridData.Width - 1 || ny < 1 || ny >= KharDunCenarioAGridData.Height - 1) continue;
                    if (IsBlockedForWorldProp(grid, nx, ny, clearanceTiles: 0, checkCaveForecourt: true, checkValeriusHill: true, socketClearTiles: 4.0f)) continue;
                    float d2 = (nx - gx) * (nx - gx) + (ny - gy) * (ny - gy);
                    if (d2 < bestD2) { bestD2 = d2; bestX = nx; bestY = ny; }
                }
                if (bestX >= 0) { gx = bestX; gy = bestY; return true; }
            }
            return false;
        }

        private GameObject PlaceCliffSafe(Transform parent, string model, string name, float gx, float gy, float yaw, Vector3 scale, float sink = 1.0f)
        {
            if (!TrySnapCliffToRock(_gridRef, ref gx, ref gy, maxRadiusTiles: 6)) return null;
            return PlaceGrounded(parent, model, name, gx, gy, yaw, scale, sink: sink);
        }

        private GameObject PlaceGroundedWorld(Transform parent, string model, string name, Vector3 worldPos, float yaw, Vector3 scale, float sink = 0.35f, bool isFoliage = false)
            => PlaceGrounded(parent, model, name, WorldToGridFX(worldPos.x), WorldToGridFZ(worldPos.z), yaw, scale, sink: sink, isFoliage: isFoliage);

        private GameObject PlaceByHeightWorld(Transform parent, string model, string name, Vector3 worldPos, float yaw, float targetH, float sink = 0.25f)
            => PlaceByHeight(parent, model, name, WorldToGridFX(worldPos.x), WorldToGridFZ(worldPos.z), yaw, targetH, sink: sink);

        private GameObject DrivePropWorld(Transform parent, int id, string tag, Vector3 worldPos, float yaw, float targetDim, float sink = 0.14f, bool byHeight = true, bool lanternLight = false)
            => DriveProp(parent, id, tag, WorldToGridFX(worldPos.x), WorldToGridFZ(worldPos.z), yaw, targetDim, sink, byHeight, lanternLight);

        private void BuildStonePatioWorld(Transform parent, string tag, Vector3 worldPos, float widthM, float depthM, float yaw, float topAbove = 0.06f, float thickness = 0.50f)
            => BuildStonePatio(parent, tag, WorldToGridFX(worldPos.x), WorldToGridFZ(worldPos.z), widthM, depthM, yaw, topAbove, thickness);

        private void BuildWorldCompositionWoW(KharDunCenarioAGridData grid)
        {
            _gridRef = grid;
            var root = new GameObject("Biome_WorldComposition_WoW");
            root.transform.SetParent(transform, false);
            var t = root.transform;

            // -----------------------------------------------------------------
            // 1. BORDA DE CANION CONTINUA + DIVISORIAS INTERNAS (estritamente fora de estradas, caverna e morro do Valerius!)
            // -----------------------------------------------------------------
            var cliffs = new GameObject("Canyon_Cliffs_And_Ridges").transform;
            cliffs.SetParent(t, false);
            (string m, float gx, float gy, float yaw, float sx, float sy, float sz)[] canyonWalls =
            {
                // Borda Norte continua
                ("cliff_namaqualand_02",  5.5f,  1.8f,  165f, 2.1f, 1.9f, 1.9f),
                ("cliff_namaqualand_01", 13.0f,  1.5f,  175f, 2.2f, 1.9f, 1.9f),
                ("cliff_namaqualand_02", 20.5f,  1.4f,  182f, 2.2f, 1.9f, 1.9f),
                ("cliff_namaqualand_01", 28.5f,  1.6f,  178f, 2.2f, 1.9f, 1.9f),
                ("cliff_namaqualand_02", 36.5f,  1.8f,  185f, 2.2f, 1.9f, 1.9f),
                ("cliff_namaqualand_01", 44.5f,  1.7f,  176f, 2.3f, 2.0f, 1.9f),
                ("cliff_namaqualand_02", 52.5f,  1.9f,  188f, 2.3f, 2.0f, 1.9f),
                ("cliff_namaqualand_01", 60.5f,  2.4f,  198f, 2.2f, 1.9f, 1.9f),
                ("cliff_namaqualand_02", 67.5f,  5.0f,  218f, 2.2f, 1.9f, 1.9f),

                // Borda Oeste continua
                ("cliff_namaqualand_01",  3.0f,  9.0f,  140f, 2.0f, 1.7f, 1.8f),
                ("cliff_namaqualand_02",  3.0f, 17.5f,  135f, 2.0f, 1.7f, 1.8f),
                ("cliff_namaqualand_01",  3.0f, 26.5f,  138f, 2.0f, 1.7f, 1.8f),
                ("cliff_namaqualand_02",  3.6f, 35.5f,  148f, 2.0f, 1.7f, 1.8f),

                // Borda Leste continua (EastCave e ValPlat filtrados/encaixados fora da caverna e do morro)
                ("cliff_namaqualand_02", 68.0f, 13.5f,  228f, 2.1f, 1.8f, 1.9f),
                ("cliff_namaqualand_01", 68.2f, 27.5f,  235f, 2.1f, 1.8f, 1.9f),
                ("cliff_namaqualand_02", 67.2f, 37.5f,  220f, 2.2f, 1.9f, 1.9f),

                // Cristas divisorias internas (sem bloquear nenhuma camera de area ou trilha)
                ("cliff_namaqualand_01", 28.8f, 12.6f,  165f, 1.9f, 1.7f, 1.8f),
                ("cliff_namaqualand_02", 33.2f, 11.4f,  192f, 1.7f, 1.5f, 1.6f),
                ("cliff_namaqualand_02", 29.5f, 30.8f,  158f, 1.6f, 1.4f, 1.5f),
                ("cliff_namaqualand_01", 25.2f, 27.5f,  175f, 1.7f, 1.5f, 1.6f),
                ("cliff_namaqualand_01", 46.2f, 27.2f,  178f, 1.9f, 1.6f, 1.7f),
                ("cliff_namaqualand_02", 52.2f, 27.6f,  190f, 1.8f, 1.6f, 1.7f),
                ("cliff_namaqualand_01", 12.2f, 25.8f,  152f, 1.8f, 1.5f, 1.7f),
                ("cliff_namaqualand_02", 12.2f,  9.2f,  148f, 1.7f, 1.5f, 1.6f),
                ("cliff_namaqualand_01", 55.2f,  9.8f,  198f, 1.9f, 1.6f, 1.8f),
                ("cliff_namaqualand_02", 61.2f, 12.8f,  212f, 1.8f, 1.6f, 1.7f),
            };
            for (int i = 0; i < canyonWalls.Length; i++)
            {
                var c = canyonWalls[i];
                PlaceCliffSafe(cliffs, c.m, $"CanyonCliff_{i + 1:00}", c.gx, c.gy, c.yaw, new Vector3(c.sx, c.sy, c.sz), sink: 1.15f);
            }

            // Afloramentos de rocha e vegetacao seca somente em zonas de rocha fora de trilhas, caverna e morro do Valerius
            var outcrops = new GameObject("Desert_Outcrops_And_Mesas").transform;
            outcrops.SetParent(t, false);
            (float gx, float gy, float sc, bool qv, bool suc)[] desertClusters =
            {
                ( 6.8f,  6.5f, 2.3f, true,  true),
                ( 8.5f, 14.2f, 2.1f, true,  true),
                ( 6.5f, 22.8f, 2.2f, true,  true),
                ( 7.5f, 30.8f, 2.3f, true,  true),
                (11.5f, 37.5f, 2.1f, true,  true),
                (14.0f,  5.5f, 2.0f, true,  true),
                (31.5f,  5.5f, 2.0f, true,  true),
                (36.2f,  6.2f, 1.8f, false, true),
                (52.5f,  6.0f, 2.2f, true,  true),
                (58.5f,  7.5f, 2.1f, true,  true),
                (64.5f,  9.5f, 2.1f, true,  false),
                (53.0f, 15.2f, 2.0f, true,  true),
                (44.2f, 25.0f, 1.9f, true,  true),
                (33.0f, 31.8f, 2.0f, true,  true),
                (28.5f, 39.2f, 2.0f, true,  true),
                (14.5f, 29.8f, 1.9f, true,  true),
                (65.0f, 31.5f, 2.1f, true,  true),
                (46.0f, 41.2f, 1.8f, false, true),
                (14.5f, 22.5f, 1.8f, true,  true),
                (30.5f,  7.0f, 1.9f, true,  true),
                (34.5f,  6.2f, 1.8f, false, true),
                (47.0f, 14.5f, 2.0f, true,  true),
                (52.0f, 15.0f, 1.9f, true,  false),
                (46.0f, 22.5f, 1.9f, true,  true),
                (53.0f, 23.0f, 2.0f, true,  true),
                (31.5f, 36.0f, 1.8f, true,  true),
                (10.5f, 19.5f, 2.1f, true,  true),
                (10.0f, 33.5f, 2.0f, true,  true),
                (17.5f, 25.5f, 1.9f, true,  true),
                (27.5f, 22.5f, 1.9f, true,  true),
                (42.0f, 17.5f, 2.0f, true,  true),
                (48.5f, 18.0f, 2.1f, true,  true),
                (51.0f, 21.5f, 2.0f, true,  true),
                (55.5f, 25.0f, 1.9f, true,  true),
                (37.5f, 29.0f, 2.0f, true,  true),
                (41.5f, 28.5f, 1.9f, true,  true),
                (25.0f, 40.5f, 2.0f, true,  true),
                (34.0f, 41.2f, 1.9f, false, true),
                ( 9.5f, 10.5f, 2.0f, true,  true),
                (11.0f, 16.5f, 1.9f, true,  true),
                ( 8.8f, 26.8f, 2.1f, true,  true),
                (13.5f, 39.5f, 1.9f, true,  true),
                (19.5f, 26.8f, 1.8f, true,  true),
                (29.8f, 18.5f, 1.7f, false, true),
                (31.8f, 28.2f, 1.9f, true,  true),
                (35.8f, 29.8f, 1.8f, true,  true),
                (45.5f, 16.5f, 1.9f, true,  true),
                (50.2f, 13.8f, 2.0f, true,  true),
                (55.5f, 13.5f, 1.9f, true,  true),
                (49.5f, 24.5f, 1.9f, true,  true),
                (54.2f, 24.8f, 1.9f, true,  true),
                (58.5f, 27.5f, 1.8f, true,  true),
                (63.2f, 29.5f, 1.9f, true,  true),
                (47.2f, 38.8f, 1.7f, false, true),
                (30.2f, 40.2f, 1.8f, true,  true),
            };
            for (int i = 0; i < desertClusters.Length; i++)
            {
                var d = desertClusters[i];
                if (IsBlockedForWorldProp(grid, d.gx, d.gy, clearanceTiles: 0, checkCaveForecourt: true, checkValeriusHill: true, socketClearTiles: 3.0f))
                    continue;
                PlaceRockCluster(outcrops, $"DesertCluster_{i + 1:00}", d.gx, d.gy, 4100 + i * 37, d.sc, d.qv, d.suc);
                if (i % 2 == 0 && !IsBlockedForWorldProp(grid, d.gx + 1.4f, d.gy - 0.8f, clearanceTiles: 0, checkCaveForecourt: true, checkValeriusHill: true, socketClearTiles: 2.5f))
                    PlaceGrounded(outcrops, "veg_rooibos_bush", $"DesertBush_{i + 1:00}", d.gx + 1.4f, d.gy - 0.8f, i * 47f, Vector3.one * 1.55f, sink: 0.08f, isFoliage: true);
            }
            // Transicoes naturais de bioma fora das arenas: cristais pequenos perto de Pinaculos/Ruinas + cogumelos pequenos perto de Esporos
            (float gx, float gy, float dim)[] bleedCrystals = {
                (30.5f, 14.2f, 2.6f), (42.8f, 15.2f, 2.8f), (46.8f, 19.5f, 2.5f),
                (37.2f, 28.2f, 2.7f), (49.2f, 22.8f, 2.4f), (54.2f, 16.4f, 2.6f),
            };
            for (int i = 0; i < bleedCrystals.Length; i++)
            {
                if (IsBlockedForWorldProp(grid, bleedCrystals[i].gx, bleedCrystals[i].gy, clearanceTiles: 0, checkCaveForecourt: true, checkValeriusHill: true, socketClearTiles: 2.8f)) continue;
                DriveProp(outcrops, 3, $"BleedCrystal_{i + 1:00}", bleedCrystals[i].gx, bleedCrystals[i].gy, i * 65f, bleedCrystals[i].dim, 0.14f, true);
            }

            (float gx, float gy, float dim)[] bleedShrooms = {
                (13.2f, 33.8f, 2.6f), (15.0f, 28.6f, 2.4f), (27.8f, 37.8f, 2.5f),
                (26.4f, 40.4f, 2.3f), (14.2f, 39.2f, 2.7f),
            };
            for (int i = 0; i < bleedShrooms.Length; i++)
            {
                if (IsBlockedForWorldProp(grid, bleedShrooms[i].gx, bleedShrooms[i].gy, clearanceTiles: 0, checkCaveForecourt: true, checkValeriusHill: true, socketClearTiles: 2.8f)) continue;
                DriveProp(outcrops, 13, $"BleedShroom_{i + 1:00}", bleedShrooms[i].gx, bleedShrooms[i].gy, i * 75f, bleedShrooms[i].dim, 0.12f, true);
                PlaceGrounded(outcrops, "veg_fern_02", $"BleedFern_{i + 1:00}", bleedShrooms[i].gx + 0.8f, bleedShrooms[i].gy - 0.6f, i * 50f, Vector3.one * 1.9f, sink: 0.06f, isFoliage: true);
            }

            // -----------------------------------------------------------------
            // 2. ACABAMENTO DO OASIS (mantem o Oasis aprovado + musgo, samambaias e lanternas)
            // -----------------------------------------------------------------
            var oasisTrim = new GameObject("Area_Oasis_Trim").transform;
            oasisTrim.SetParent(t, false);
            DriveProp(oasisTrim, 5,  "Oasis_Margem_A", 20.0f, 9.3f, 20f, 2.2f, 0.16f);
            DriveProp(oasisTrim, 5,  "Oasis_Margem_B", 28.4f, 9.2f, 160f, 2.0f, 0.16f);
            DriveProp(oasisTrim, 5,  "Oasis_Margem_C", 24.0f, 2.8f, 80f, 2.4f, 0.16f);
            DriveProp(oasisTrim, 14, "Oasis_Plantas_A", 19.6f, 5.0f, 20f, 2.5f, 0.08f);
            DriveProp(oasisTrim, 14, "Oasis_Plantas_B", 28.8f, 6.2f, 140f, 2.2f, 0.08f);
            DriveProp(oasisTrim, 14, "Oasis_Plantas_C", 21.5f, 11.2f, 260f, 2.6f, 0.08f);
            DriveProp(oasisTrim, 2,  "Oasis_Entrada", 18.6f, 10.2f, 0f, 3.4f, 0.08f, true, true);
            DriveProp(oasisTrim, 2,  "Oasis_Norte", 29.6f, 4.2f, 40f, 3.3f, 0.08f, true, true);

            // -----------------------------------------------------------------
            // 3. JARDIM HOSTIL (21, 18) — Canteiros densos de flora alienigena viva (caminho jogavel livre!)
            // -----------------------------------------------------------------
            var jardim = new GameObject("Area_Jardim_Hostil").transform;
            jardim.SetParent(t, false);
            PlaceCliffSafe(jardim, "cliff_namaqualand_01", "Jardim_Cliff_W", 13.8f, 17.2f, 142f, new Vector3(1.45f, 1.30f, 1.40f), sink: 0.9f);
            PlaceRockCluster(jardim, "Jardim_Outcrop_NW", 15.8f, 13.8f, 5101, 1.7f, false, true);
            PlaceRockCluster(jardim, "Jardim_Outcrop_NE", 26.2f, 14.2f, 5102, 1.6f, false, true);
            PlaceRockCluster(jardim, "Jardim_Outcrop_SE", 26.5f, 21.5f, 5103, 1.6f, false, true);

            // Fonte central com pedras musgosas, lajes rentes ao chao e juncos exuberantes
            DriveProp(jardim, 15, "Jardim_FonteCentral", 21.0f, 18.0f, 15f, 3.8f, 0.14f);
            DriveProp(jardim, 5,  "Jardim_FontePedra_A", 19.6f, 17.0f, 40f, 2.3f, 0.18f);
            DriveProp(jardim, 5,  "Jardim_FontePedra_B", 22.5f, 18.9f, 210f, 2.2f, 0.18f);
            DriveSlabFlush(jardim, 10, "Jardim_Laje_S",  21.0f, 19.8f, 10f, 2.8f, 0.09f);
            DriveSlabFlush(jardim, 11, "Jardim_Laje_N",  21.0f, 16.2f, 95f, 2.6f, 0.09f);
            PlaceGrounded(jardim, "reeds_juncos_01", "Jardim_Reed_1", 19.4f, 18.4f,  25f, Vector3.one * 1.55f, sink: 0.06f, isFoliage: true);
            PlaceGrounded(jardim, "reeds_juncos_02", "Jardim_Reed_2", 22.5f, 17.2f, 145f, Vector3.one * 1.60f, sink: 0.06f, isFoliage: true);
            PlaceGrounded(jardim, "reeds_juncos_03", "Jardim_Reed_3", 20.8f, 16.5f, 255f, Vector3.one * 1.50f, sink: 0.06f, isFoliage: true);
            PlaceGrounded(jardim, "reeds_juncos_02", "Jardim_Reed_4", 21.6f, 19.3f, 320f, Vector3.one * 1.45f, sink: 0.06f, isFoliage: true);

            // 14 grupos densos e GRANDES de flora alienigena (drive_prop_14, 3.6..4.8m!) formando canteiros cheios
            (float gx, float gy, float yaw, float dim)[] jFerns = {
                (17.8f, 15.8f,  35f, 4.4f), (18.8f, 15.2f, 125f, 3.6f),
                (23.8f, 16.0f, 150f, 4.3f), (24.8f, 16.8f, 230f, 3.5f),
                (24.2f, 20.2f, 240f, 4.5f), (23.2f, 21.2f, 320f, 3.6f),
                (17.6f, 20.4f, 310f, 4.3f), (18.8f, 21.4f,  45f, 3.5f),
                (21.2f, 14.2f,  90f, 4.0f), (21.4f, 21.8f, 195f, 4.1f),
                (16.4f, 18.0f,  15f, 4.2f), (25.4f, 18.2f, 180f, 4.2f),
                (16.8f, 22.0f, 265f, 3.8f), (25.2f, 22.0f,  75f, 3.8f),
            };
            for (int i = 0; i < jFerns.Length; i++)
                DriveProp(jardim, 14, $"Jardim_FloraAlien_{i + 1:00}", jFerns[i].gx, jFerns[i].gy, jFerns[i].yaw, jFerns[i].dim, 0.12f);

            // Palmeiras vivas emoldurando o jardim (ZERO arvores secas ou de copa rala!)
            PlaceGrounded(jardim, "palm_touceira",            "Jardim_Palm_NW", 16.4f, 14.6f,  40f, Vector3.one * 0.95f, sink: 0.10f, isPalm: true);
            PlaceGrounded(jardim, "palm_tamareira_jovem",     "Jardim_Palm_NE", 25.4f, 15.2f, 170f, Vector3.one * 0.90f, sink: 0.10f, isPalm: true);
            PlaceGrounded(jardim, "palm_touceira",            "Jardim_Palm_SE", 25.2f, 21.4f, 260f, Vector3.one * 0.92f, sink: 0.10f, isPalm: true);
            PlaceGrounded(jardim, "palm_tamareira_jovem",     "Jardim_Palm_SW", 16.4f, 21.8f, 315f, Vector3.one * 0.88f, sink: 0.10f, isPalm: true);
            PlaceGrounded(jardim, "palm_tamareira_inclinada", "Jardim_Palm_N",  21.5f, 13.6f, 120f, Vector3.one * 0.80f, sink: 0.10f, isPalm: true);
            PlaceGrounded(jardim, "palm_touceira",            "Jardim_Palm_W",  15.6f, 18.6f,  55f, Vector3.one * 0.94f, sink: 0.10f, isPalm: true);
            PlaceGrounded(jardim, "palm_tamareira_jovem",     "Jardim_Palm_E",  26.0f, 18.0f, 215f, Vector3.one * 0.90f, sink: 0.10f, isPalm: true);
            PlaceGrounded(jardim, "palm_touceira",            "Jardim_Palm_S",  19.8f, 22.8f, 145f, Vector3.one * 0.82f, sink: 0.10f, isPalm: true);

            // Canteiros densos de samambaias grandes, arbustos verdes (shrub_02), grama viva e suculentas (sem iceplant solto!)
            string[] livePlants = { "veg_fern_02", "veg_fern_02", "veg_shrub_02", "veg_grass_bermuda_01", "veg_succulent" };
            var rngJ = new System.Random(5200);
            (float gx, float gy)[] gardenBeds = {
                (17.4f, 17.6f), (24.6f, 18.0f), (19.6f, 15.0f), (22.6f, 21.0f),
                (18.2f, 21.8f), (24.0f, 14.6f), (16.4f, 19.6f), (23.6f, 22.2f),
                (18.2f, 15.0f), (24.8f, 19.8f), (22.8f, 15.2f), (17.8f, 19.2f),
                (20.6f, 22.4f), (23.8f, 17.0f)
            };
            for (int b = 0; b < gardenBeds.Length; b++)
            {
                for (int k = 0; k < 7; k++)
                {
                    float a = (float)rngJ.NextDouble() * Mathf.PI * 2f;
                    float d = 0.25f + (float)rngJ.NextDouble() * 1.40f;
                    string pm = livePlants[rngJ.Next(livePlants.Length)];
                    float sc = (pm == "veg_succulent") ? 2.4f : (pm == "veg_fern_02" ? 2.55f : (pm == "veg_grass_bermuda_01" ? 2.15f : 1.75f));
                    PlaceGrounded(jardim, pm, $"Jardim_Bed_{b}_{k}", gardenBeds[b].gx + Mathf.Cos(a) * d, gardenBeds[b].gy + Mathf.Sin(a) * d,
                        (float)rngJ.NextDouble() * 360f, Vector3.one * sc, sink: 0.06f, isFoliage: pm != "veg_succulent");
                }
            }
            DriveProp(jardim, 2, "Jardim_Lanterna_N", 19.2f, 14.2f,  25f, 3.4f, 0.08f, true, true);
            DriveProp(jardim, 2, "Jardim_Lanterna_S", 23.4f, 21.8f, 205f, 3.4f, 0.08f, true, true);
            DriveProp(jardim, 2, "Jardim_Lanterna_E", 25.0f, 16.5f, 130f, 3.3f, 0.08f, true, true);

            // -----------------------------------------------------------------
            // 4. CLAREIRA DE ESPOROS (21, 35) — Bosque de cogumelos GIGANTES + poco central + raizes (mantido!)
            // -----------------------------------------------------------------
            var esporos = new GameObject("Area_Clareira_Esporos").transform;
            esporos.SetParent(t, false);
            PlaceCliffSafe(esporos, "cliff_namaqualand_02", "Esporos_Cliff_N",  21.5f, 28.6f, 182f, new Vector3(1.70f, 1.48f, 1.60f), sink: 1.0f);
            PlaceCliffSafe(esporos, "cliff_namaqualand_01", "Esporos_Cliff_NW", 14.2f, 30.5f, 152f, new Vector3(1.58f, 1.42f, 1.52f), sink: 0.9f);
            PlaceCliffSafe(esporos, "cliff_namaqualand_02", "Esporos_Cliff_E",  28.2f, 34.0f, 228f, new Vector3(1.50f, 1.35f, 1.45f), sink: 1.0f);

            DriveProp(esporos, 15, "Esporos_PocoCentral", 21.4f, 35.6f, 25f, 4.2f, 0.14f);
            DriveProp(esporos, 14, "Esporos_PocoRaiz_1",  19.9f, 35.2f,  30f, 3.2f, 0.10f);
            DriveProp(esporos, 14, "Esporos_PocoRaiz_2",  22.9f, 35.9f, 195f, 3.1f, 0.10f);
            DriveProp(esporos, 14, "Esporos_PocoRaiz_3",  21.5f, 37.1f, 110f, 2.9f, 0.10f);
            PlaceGrounded(esporos, "reeds_juncos_01", "Esporos_Reed_1", 20.3f, 36.4f,  40f, Vector3.one * 1.35f, sink: 0.06f, isFoliage: true);
            PlaceGrounded(esporos, "reeds_juncos_02", "Esporos_Reed_2", 22.6f, 34.8f, 165f, Vector3.one * 1.35f, sink: 0.06f, isFoliage: true);
            PlaceGrounded(esporos, "reeds_juncos_03", "Esporos_Reed_3", 21.8f, 36.9f, 280f, Vector3.one * 1.30f, sink: 0.06f, isFoliage: true);

            (float gx, float gy, float yaw, float hHero, float hMid, float hSmall)[] shroomGroves = {
                (16.8f, 32.0f,  20f, 6.8f, 4.5f, 2.6f),
                (24.8f, 31.8f, 145f, 6.4f, 4.2f, 2.4f),
                (16.6f, 38.2f, 275f, 7.2f, 4.6f, 2.7f),
                (25.2f, 38.0f, 195f, 6.5f, 4.3f, 2.5f),
                (21.2f, 30.8f,  65f, 6.0f, 4.0f, 2.3f),
                (15.6f, 35.2f, 330f, 5.8f, 3.8f, 2.2f),
            };
            for (int i = 0; i < shroomGroves.Length; i++)
            {
                var sg = shroomGroves[i];
                float rad = sg.yaw * Mathf.Deg2Rad;
                DriveProp(esporos, 13, $"Esporos_Giant_{i + 1:00}",  sg.gx, sg.gy, sg.yaw, sg.hHero, 0.14f, true);
                DriveProp(esporos, 13, $"Esporos_Mid_{i + 1:00}",    sg.gx + Mathf.Cos(rad) * 1.45f, sg.gy + Mathf.Sin(rad) * 1.45f, sg.yaw + 115f, sg.hMid, 0.12f, true);
                DriveProp(esporos, 13, $"Esporos_Small_{i + 1:00}",  sg.gx - Mathf.Sin(rad) * 1.25f, sg.gy + Mathf.Cos(rad) * 1.25f, sg.yaw + 235f, sg.hSmall, 0.10f, true);
                DriveProp(esporos, 14, $"Esporos_RootsA_{i + 1:00}", sg.gx + 0.5f, sg.gy - 1.0f, sg.yaw + 200f, 3.4f, 0.10f);
                DriveProp(esporos, 5,  $"Esporos_MossBase_{i + 1:00}", sg.gx - 0.9f, sg.gy + 0.7f, sg.yaw + 45f, 2.1f, 0.22f);
                PlaceGrounded(esporos, "veg_fern_02",          $"Esporos_FernA_{i + 1:00}",  sg.gx - 0.7f, sg.gy - 1.1f, sg.yaw,       Vector3.one * 2.1f, sink: 0.06f, isFoliage: true);
                PlaceGrounded(esporos, "veg_fern_02",          $"Esporos_FernB_{i + 1:00}",  sg.gx + 1.4f, sg.gy - 0.4f, sg.yaw + 95f, Vector3.one * 1.95f, sink: 0.06f, isFoliage: true);
                PlaceGrounded(esporos, "veg_grass_bermuda_01", $"Esporos_Grass_{i + 1:00}",  sg.gx + 0.2f, sg.gy + 1.3f, sg.yaw + 50f, Vector3.one * 1.8f, sink: 0.06f, isFoliage: true);
            }
            DriveProp(esporos, 2, "Esporos_Lanterna_N", 19.2f, 31.8f,  20f, 3.5f, 0.08f, true, true);
            DriveProp(esporos, 2, "Esporos_Lanterna_L", 25.0f, 35.2f, 260f, 3.5f, 0.08f, true, true);
            DriveProp(esporos, 2, "Esporos_Lanterna_S", 20.4f, 38.6f, 160f, 3.5f, 0.08f, true, true);

            // -----------------------------------------------------------------
            // 5. PINACULOS DE CRISTAL (35, 21) — Formacoes monumentais em anel + chao com lajes rentes e pedras
            // -----------------------------------------------------------------
            var pinaculos = new GameObject("Area_Pinaculos_Cristal").transform;
            pinaculos.SetParent(t, false);
            PlaceCliffSafe(pinaculos, "cliff_namaqualand_01", "Pinaculos_Cliff_N",  34.2f, 14.8f, 182f, new Vector3(1.55f, 1.38f, 1.48f), sink: 1.1f);
            PlaceCliffSafe(pinaculos, "cliff_namaqualand_02", "Pinaculos_Cliff_NW", 29.0f, 15.5f, 150f, new Vector3(1.55f, 1.42f, 1.50f), sink: 0.9f);
            PlaceCliffSafe(pinaculos, "cliff_namaqualand_01", "Pinaculos_Cliff_E",  43.8f, 19.2f, 225f, new Vector3(1.60f, 1.45f, 1.50f), sink: 1.1f);

            // Altar cerimonial hexagonal + piso de lajes rentes ao chao + degraus + pedras agrupadas
            DriveProp(pinaculos, 16, "Pinaculos_AltarCentral", 35.0f, 20.8f,   0f, 5.2f, 0.14f);
            DriveWalkableStair(pinaculos, 8,  "Pinaculos_Degraus",      35.0f, 22.8f, 180f, 3.6f, 0.16f);
            DriveSlabFlush(pinaculos, 10, "Pinaculos_Laje_O",  32.8f, 21.0f,  15f, 3.2f, 0.10f);
            DriveSlabFlush(pinaculos, 11, "Pinaculos_Laje_L",  37.2f, 21.0f, 105f, 3.2f, 0.10f);
            DriveSlabFlush(pinaculos, 11, "Pinaculos_Laje_N",  35.0f, 18.8f,  45f, 3.0f, 0.10f);
            PlaceGrounded(pinaculos, "rock_rubble_small_01", "Pinaculos_Rubble_1", 33.4f, 18.8f,  30f, Vector3.one * 1.65f, sink: 0.14f);
            PlaceGrounded(pinaculos, "rock_rubble_small_01", "Pinaculos_Rubble_2", 37.0f, 19.0f, 160f, Vector3.one * 1.65f, sink: 0.14f);
            PlaceGrounded(pinaculos, "rock_rubble_small_01", "Pinaculos_Rubble_3", 33.6f, 23.2f, 260f, Vector3.one * 1.55f, sink: 0.14f);

            (float gx, float gy, float yaw, float heroDim)[] crystalAnchors = {
                (30.8f, 17.4f,  35f, 6.6f),
                (39.0f, 17.2f, 130f, 6.8f),
                (39.6f, 23.6f, 225f, 6.2f),
                (30.8f, 24.2f, 315f, 6.0f),
                (35.0f, 16.4f,  85f, 7.0f),
                (40.8f, 20.4f, 175f, 5.8f),
            };
            string[] pinRocks = { "rock_boulder_04", "rock_boulder_03", "rock_boulder_02", "rock_09", "rock_07", "rock_boulder_04" };
            for (int i = 0; i < crystalAnchors.Length; i++)
            {
                var ca = crystalAnchors[i];
                float rad = ca.yaw * Mathf.Deg2Rad;
                PlaceGrounded(pinaculos, pinRocks[i], $"Pinaculos_RockAnchor_{i + 1:00}", ca.gx, ca.gy, ca.yaw, Vector3.one * 1.85f, sink: 0.55f);
                PlaceGrounded(pinaculos, (i % 2 == 0) ? "rock_09" : "rock_07", $"Pinaculos_RockSpire_{i + 1:00}",
                    ca.gx + Mathf.Cos(rad) * 1.45f, ca.gy + Mathf.Sin(rad) * 1.45f, ca.yaw + 40f,
                    new Vector3(1.70f, 2.55f + (i % 2) * 0.45f, 1.70f), sink: 0.60f);
                DriveProp(pinaculos, 3, $"Pinaculos_HeroCrystal_{i + 1:00}",  ca.gx - Mathf.Cos(rad) * 0.85f, ca.gy - Mathf.Sin(rad) * 0.85f, ca.yaw + 180f, ca.heroDim, 0.18f, true);
                DriveProp(pinaculos, 3, $"Pinaculos_MidCrystalA_{i + 1:00}",  ca.gx - Mathf.Sin(rad) * 1.45f, ca.gy + Mathf.Cos(rad) * 1.45f, ca.yaw + 85f,  ca.heroDim * 0.64f, 0.14f, true);
                DriveProp(pinaculos, 3, $"Pinaculos_MidCrystalB_{i + 1:00}",  ca.gx + Mathf.Sin(rad) * 1.35f, ca.gy - Mathf.Cos(rad) * 1.35f, ca.yaw + 265f, ca.heroDim * 0.56f, 0.14f, true);
                DriveProp(pinaculos, 3, $"Pinaculos_SmallCrystal_{i + 1:00}", ca.gx - Mathf.Cos(rad) * 1.85f, ca.gy - Mathf.Sin(rad) * 1.85f, ca.yaw + 40f,  2.3f, 0.10f);
            }
            DriveProp(pinaculos, 2, "Pinaculos_Lanterna_W",  30.4f, 21.0f,  90f, 3.5f, 0.08f, true, true);
            DriveProp(pinaculos, 2, "Pinaculos_Lanterna_S",  35.6f, 25.0f, 190f, 3.5f, 0.08f, true, true);
            DriveProp(pinaculos, 2, "Pinaculos_Lanterna_NE", 38.6f, 18.8f, 240f, 3.5f, 0.08f, true, true);
            DriveProp(pinaculos, 2, "Pinaculos_Lanterna_NW", 32.0f, 18.6f,  45f, 3.5f, 0.08f, true, true);

            // -----------------------------------------------------------------
            // 6. RUINAS COSMICAS (43.5, 8.8) — Patio pavimentado CONTINUO rente ao chao + paredes de serpente + altar
            // -----------------------------------------------------------------
            var ruinas = new GameObject("Area_Ruinas_Cosmicas").transform;
            ruinas.SetParent(t, false);
            PlaceCliffSafe(ruinas, "cliff_namaqualand_01", "Ruinas_Cliff_NW", 36.8f,  4.4f, 155f, new Vector3(1.70f, 1.55f, 1.60f), sink: 1.1f);
            PlaceCliffSafe(ruinas, "cliff_namaqualand_02", "Ruinas_Cliff_NE", 50.0f,  4.6f, 205f, new Vector3(1.75f, 1.58f, 1.62f), sink: 1.1f);
            PlaceCliffSafe(ruinas, "cliff_namaqualand_01", "Ruinas_Cliff_E",  52.0f, 10.8f, 225f, new Vector3(1.60f, 1.48f, 1.52f), sink: 1.1f);

            float rcx = 43.5f, rcy = 8.8f;
            // Patio pavimentado CONTINUO: grade 3x3 de lajes drive_prop_10/11 enterradas rentes ao chao (topAboveGround=0.10m!)
            // Patio pavimentado CONTINUO de pedra (malha propria, rente ao chao) em volta do altar, sem vaos nem buracos
            BuildStonePatio(ruinas, "Ruinas_PatioContinuo", rcx, rcy - 0.55f, 14.6f, 13.6f, 0f, 0.14f, 0.55f);
            BuildStonePatio(ruinas, "Ruinas_Passarela_S",   rcx, rcy + 2.35f, 5.2f, 5.6f, 0f, 0.13f, 0.55f);

            // Santuario central: altar cerimonial + degraus de entrada + bacia sagrada + reliquia
            DriveProp(ruinas, 16, "Ruinas_AltarCentral", rcx,        rcy - 2.4f,   0f, 4.8f, 0.12f);
            DriveWalkableStair(ruinas, 8,  "Ruinas_Degraus_Sul",  rcx,        rcy + 4.1f, 180f, 4.2f, 0.16f);
            DriveProp(ruinas, 15, "Ruinas_BaciaSagrada", rcx + 4.8f, rcy + 1.2f,  15f, 3.8f, 0.16f);
            DriveProp(ruinas, 5,  "Ruinas_BaciaPedra",   rcx + 5.7f, rcy + 0.2f, 120f, 2.2f, 0.18f);
            PlaceByHeight(ruinas, "ruin_vm_serpent_altar", "Ruinas_Reliquia_W", rcx - 3.6f, rcy + 1.2f, 35f, 2.4f, sink: 0.14f);

            // Paredes de serpente em ferradura (aprovadas)
            PlaceByHeight(ruinas, "ruin_vm_serpent_wall_arch",     "Ruinas_ArcoNorte",   rcx,        rcy - 4.3f,   0f, 6.2f, sink: 0.35f);
            PlaceByHeight(ruinas, "ruin_vm_serpent_wall_tall",     "Ruinas_MuroNW",      rcx - 3.4f, rcy - 4.0f,  18f, 5.6f, sink: 0.35f);
            PlaceByHeight(ruinas, "ruin_vm_serpent_wall_tall",     "Ruinas_MuroNE",      rcx + 3.4f, rcy - 4.0f, -18f, 5.6f, sink: 0.35f);
            PlaceByHeight(ruinas, "ruin_vm_serpent_wall_corner",   "Ruinas_CantoNW",     rcx - 5.2f, rcy - 2.4f,  70f, 5.0f, sink: 0.35f);
            PlaceByHeight(ruinas, "ruin_vm_serpent_wall_corner",   "Ruinas_CantoNE",     rcx + 5.2f, rcy - 2.4f, -70f, 5.0f, sink: 0.35f);
            PlaceByHeight(ruinas, "ruin_vm_serpent_wall_broken",   "Ruinas_MuroQueb_W",  rcx - 5.4f, rcy + 0.6f,  92f, 4.6f, sink: 0.35f);
            PlaceByHeight(ruinas, "ruin_vm_serpent_wall_broken",   "Ruinas_MuroQueb_E",  rcx + 5.6f, rcy - 0.2f, -88f, 4.6f, sink: 0.35f);
            PlaceByHeight(ruinas, "ruin_vm_serpent_wall_straight", "Ruinas_MuroSul_W",   rcx - 3.4f, rcy + 3.8f,  12f, 4.0f, sink: 0.35f);

            (float px, float py, float yaw)[] obelisks = {
                (rcx - 4.2f, rcy - 2.8f,  20f),
                (rcx + 4.2f, rcy - 2.8f, 160f),
                (rcx - 4.4f, rcy + 2.8f, 300f),
                (rcx + 4.4f, rcy + 2.8f, 220f),
            };
            for (int i = 0; i < obelisks.Length; i++)
            {
                var ob = obelisks[i];
                PlaceByHeight(ruinas, "ruin_vm_serpent_pillar", $"Ruinas_Pilar_{i + 1:00}", ob.px, ob.py, ob.yaw, 6.4f, sink: 0.30f);
                PlaceGrounded(ruinas, (i % 2 == 0) ? "rock_boulder_03" : "rock_boulder_02", $"Ruinas_PilarRock_{i + 1:00}",
                    ob.px + (i % 2 == 0 ? -1.0f : 1.0f), ob.py - 0.5f, ob.yaw + 50f, Vector3.one * 1.35f, sink: 0.45f);
                PlaceGrounded(ruinas, "rock_rubble_small_01", $"Ruinas_Rubble_{i + 1:00}",
                    ob.px + (i % 2 == 0 ? 0.9f : -0.9f), ob.py - 0.7f, ob.yaw + 120f, Vector3.one * 1.55f, sink: 0.14f);
                DriveProp(ruinas, 3, $"Ruinas_Cristal_{i + 1:00}", ob.px + (i % 2 == 0 ? 1.1f : -1.1f), ob.py + 0.6f, ob.yaw + 90f, 3.4f, 0.12f, true);
            }
            PlaceByHeight(ruinas, "ruin_vm_serpent_pillar", "Ruinas_PilarCaido_W", rcx - 3.4f, rcy + 2.2f,  62f, 3.2f, sink: 0.95f, pitch: 88f);
            PlaceByHeight(ruinas, "ruin_vm_serpent_pillar", "Ruinas_PilarCaido_E", rcx + 4.6f, rcy + 2.6f, 128f, 2.8f, sink: 0.95f, pitch: 88f);
            PlaceGrounded(ruinas, "rock_rubble_small_01", "Ruinas_Escombro_W", rcx - 4.2f, rcy + 1.8f,  35f, Vector3.one * 1.75f, sink: 0.15f);
            PlaceGrounded(ruinas, "rock_rubble_small_01", "Ruinas_Escombro_N", rcx - 1.6f, rcy - 3.8f, 145f, Vector3.one * 1.65f, sink: 0.15f);
            PlaceGrounded(ruinas, "rock_rubble_small_01", "Ruinas_Escombro_S", rcx + 2.4f, rcy + 3.2f, 230f, Vector3.one * 1.55f, sink: 0.15f);
            DriveProp(ruinas, 2, "Ruinas_Lanterna_O",  rcx - 2.6f, rcy + 3.6f,  35f, 3.5f, 0.08f, true, true);
            DriveProp(ruinas, 2, "Ruinas_Lanterna_L",  rcx + 2.8f, rcy + 3.6f, 215f, 3.5f, 0.08f, true, true);
            DriveProp(ruinas, 2, "Ruinas_Lanterna_NO", rcx - 2.6f, rcy - 2.8f,  15f, 3.5f, 0.08f, true, true);
            DriveProp(ruinas, 2, "Ruinas_Lanterna_NL", rcx + 2.8f, rcy - 2.8f, 185f, 3.5f, 0.08f, true, true);

            // -----------------------------------------------------------------
            // 7. BASTIAO QUEBRADO (39, 37) — Portao de pedra quebrado + torres quadradas empilhadas (ZERO drive_prop_01 / ZERO tubos lisos!)
            // -----------------------------------------------------------------
            var bastiao = new GameObject("Area_Bastiao_Quebrado").transform;
            bastiao.SetParent(t, false);
            PlaceCliffSafe(bastiao, "cliff_namaqualand_01", "Bastiao_Cliff_NW", 32.4f, 32.2f, 150f, new Vector3(1.65f, 1.50f, 1.55f), sink: 1.1f);
            PlaceCliffSafe(bastiao, "cliff_namaqualand_02", "Bastiao_Cliff_NE", 44.6f, 32.0f, 208f, new Vector3(1.55f, 1.42f, 1.48f), sink: 1.1f);
            PlaceCliffSafe(bastiao, "cliff_namaqualand_02", "Bastiao_Cliff_E",  44.8f, 34.8f, 222f, new Vector3(1.25f, 1.15f, 1.25f), sink: 1.0f);

            // Entrada de pedra de verdade ao Norte: arco quebrado ladeado por 2 torres quadradas de blocos empilhados e muralhas quebradas!
            PlaceByHeight(bastiao, "ruin_vm_serpent_wall_arch",     "Bastiao_PortaoPedra_N", 39.0f, 32.8f,   0f, 6.2f, sink: 0.35f);
            BuildSquareRuinTower(bastiao, "Bastiao_Torre_NW",     35.8f, 33.2f, 3);
            BuildSquareRuinTower(bastiao, "Bastiao_Torre_NE",     42.2f, 33.2f, 2);
            BuildSquareRuinTower(bastiao, "Bastiao_Torre_E",      43.5f, 37.6f, 1);
            BuildSquareRuinTower(bastiao, "Bastiao_Torre_SW",     34.6f, 37.8f, 0);

            // Muralhas de pedra quebradas conectando as torres em volta da cidadela
            PlaceByHeight(bastiao, "ruin_vm_serpent_wall_broken",   "Bastiao_Muralha_W",     34.4f, 35.6f,  86f, 4.8f, sink: 0.35f);
            PlaceByHeight(bastiao, "ruin_vm_serpent_wall_tall",     "Bastiao_Muralha_E",     43.6f, 35.4f, -85f, 5.0f, sink: 0.35f);
            PlaceByHeight(bastiao, "ruin_vm_serpent_wall_broken",   "Bastiao_Muralha_SE",    42.0f, 39.8f, 145f, 4.2f, sink: 0.35f);
            PlaceByHeight(bastiao, "ruin_vm_serpent_wall_corner",   "Bastiao_Canto_NW",      37.2f, 32.8f,  12f, 4.8f, sink: 0.35f);
            PlaceByHeight(bastiao, "ruin_vm_serpent_wall_corner",   "Bastiao_Canto_NE",      40.8f, 32.8f, -12f, 4.8f, sink: 0.35f);

            // Patio pavimentado com lajes rentes ao chao + laje quebrada sul (drive_prop_07 enterrada rente e cercada de escombros!)
            DriveSlabFlush(bastiao, 10, "Bastiao_Piso_N",           39.0f, 34.4f,   0f, 4.6f, 0.10f);
            DriveSlabFlush(bastiao, 11, "Bastiao_Piso_C",           39.0f, 36.2f,  90f, 4.8f, 0.10f);
            DriveSlabFlush(bastiao, 10, "Bastiao_Piso_W",           37.2f, 36.2f, 180f, 4.0f, 0.10f);
            DriveSlabFlush(bastiao, 11, "Bastiao_Piso_E",           40.8f, 36.2f, 270f, 4.0f, 0.10f);
            DriveSlabFlush(bastiao, 7,  "Bastiao_LajeQuebradaSul",  39.2f, 39.4f,   0f, 4.8f, 0.16f);
            DriveWalkableStair(bastiao, 8,       "Bastiao_DegrausSul",       39.2f, 37.8f, 180f, 3.6f, 0.16f);

            // Barricadas de blocos cortados + escombros agrupados + escadas + ferramentas + 4 lanternas
            DriveProp(bastiao, 9, "Bastiao_Barricada_E1", 41.8f, 38.0f,  25f, 2.7f, 0.16f);
            DriveProp(bastiao, 9, "Bastiao_Barricada_W1", 36.4f, 37.6f,  65f, 2.6f, 0.16f);
            DriveProp(bastiao, 9, "Bastiao_Barricada_S1", 37.4f, 39.8f,  12f, 2.4f, 0.16f);
            PlaceGrounded(bastiao, "rock_rubble_small_01",  "Bastiao_Escombro_1",  37.2f, 34.4f,  40f, Vector3.one * 1.85f, sink: 0.14f);
            PlaceGrounded(bastiao, "rock_rubble_small_01",  "Bastiao_Escombro_2",  41.6f, 35.0f, 165f, Vector3.one * 1.85f, sink: 0.14f);
            PlaceGrounded(bastiao, "rock_rubble_small_01",  "Bastiao_Escombro_3",  38.0f, 39.2f, 250f, Vector3.one * 1.85f, sink: 0.14f);
            PlaceGrounded(bastiao, "rock_rubble_small_01",  "Bastiao_Escombro_4",  40.6f, 39.4f,  95f, Vector3.one * 1.80f, sink: 0.14f);
            PlaceGrounded(bastiao, "quarry_wooden_ladder",  "Bastiao_Escada_E",    42.6f, 36.4f, -75f, Vector3.one * 1.55f, sink: 0.08f, pitch: -16f);
            PlaceGrounded(bastiao, "quarry_wooden_ladder",  "Bastiao_Escada_NW",   36.2f, 34.0f,  20f, Vector3.one * 1.50f, sink: 0.08f, pitch: -16f);
            PlaceGrounded(bastiao, "quarry_sledgehammer_01","Bastiao_Hammer",      41.2f, 38.2f, 120f, Vector3.one * 1.75f, sink: 0.02f, pitch: 82f);
            PlaceGrounded(bastiao, "quarry_pickaxe_01",     "Bastiao_Pickaxe",     36.8f, 37.2f,  45f, Vector3.one * 1.75f, sink: 0.02f, pitch: 78f);
            DriveProp(bastiao, 2, "Bastiao_Lanterna_NO",  36.8f, 34.4f,  30f, 3.5f, 0.08f, true, true);
            DriveProp(bastiao, 2, "Bastiao_Lanterna_NL",  41.2f, 34.4f, 210f, 3.5f, 0.08f, true, true);
            DriveProp(bastiao, 2, "Bastiao_Lanterna_SO",  36.0f, 39.0f,  80f, 3.5f, 0.08f, true, true);
            DriveProp(bastiao, 2, "Bastiao_Lanterna_SL",  41.6f, 39.2f, 290f, 3.5f, 0.08f, true, true);

            // -----------------------------------------------------------------
            // 8. PEDREIRA DO GENERAL (53, 36) — Acampamento de mineracao (mantido + lajes rentes + sem cilindros!)
            // -----------------------------------------------------------------
            var pedreira = new GameObject("Area_Pedreira_General").transform;
            pedreira.SetParent(t, false);
            (string m, float gx, float gy, float yaw, float sx, float sy, float sz)[] qCliffs = {
                ("cliff_namaqualand_01", 49.0f, 29.2f,  172f, 1.75f, 1.60f, 1.65f),
                ("cliff_namaqualand_02", 56.5f, 29.4f,  192f, 1.80f, 1.62f, 1.65f),
                ("cliff_namaqualand_01", 61.5f, 35.6f,  232f, 1.82f, 1.68f, 1.68f),
                ("cliff_namaqualand_02", 59.2f, 41.8f,  215f, 1.70f, 1.55f, 1.60f),
            };
            for (int i = 0; i < qCliffs.Length; i++)
            {
                var qc = qCliffs[i];
                PlaceGrounded(pedreira, qc.m, $"Quarry_Cliff_{i + 1:00}", qc.gx, qc.gy, qc.yaw, new Vector3(qc.sx, qc.sy, qc.sz), sink: 1.15f);
            }

            // Baia de Mineracao Oeste: cavalete/guindaste #1 (aqui faz sentido!), plataforma, degraus, blocos empilhados
            DriveProp(pedreira, 1, "Quarry_Guindaste_O",  50.0f, 34.6f,  35f, 5.8f, 0.14f, true);
            DriveSlabFlush(pedreira, 7, "Quarry_Plataforma_O", 49.6f, 37.8f,  15f, 4.8f, 0.14f);
            DriveWalkableStair(pedreira, 8, "Quarry_Degraus_O",    51.0f, 37.8f,  90f, 3.6f, 0.14f);
            DriveProp(pedreira, 9, "Quarry_Bloco_O1",     49.6f, 32.8f,  18f, 3.0f, 0.14f);
            DriveProp(pedreira, 9, "Quarry_Bloco_O2",     50.6f, 33.4f,  48f, 2.5f, 0.14f);
            DriveProp(pedreira, 9, "Quarry_Bloco_O3",     48.6f, 36.2f, 105f, 2.4f, 0.14f);
            BuildStoneBastionTower(pedreira, "Quarry_PilhaBlocos_NW", 48.6f, 32.0f, 25f, 0.78f);
            PlaceGrounded(pedreira, "rock_rubble_small_01", "Quarry_Rubble_O", 50.2f, 34.6f, 40f, Vector3.one * 1.85f, sink: 0.14f);

            // Baia de Escavacao Norte-Leste: cavalete/guindaste #2, blocos cortados, veio de cristais grande
            DriveProp(pedreira, 1, "Quarry_Guindaste_NE", 55.8f, 32.6f, -30f, 5.6f, 0.14f, true);
            DriveWalkableStair(pedreira, 8, "Quarry_Degraus_NE",   54.4f, 32.4f, 180f, 3.5f, 0.14f);
            DriveProp(pedreira, 9, "Quarry_Bloco_NE1",    56.4f, 34.2f,  75f, 2.9f, 0.14f);
            DriveProp(pedreira, 9, "Quarry_Bloco_NE2",    57.2f, 34.8f, 120f, 2.3f, 0.14f);
            PlaceGrounded(pedreira, "rock_07", "Quarry_RockSpire_NE", 58.6f, 32.6f, 210f, new Vector3(1.7f, 2.4f, 1.7f), sink: 0.55f);
            DriveProp(pedreira, 3, "Quarry_Veio_NE1",     57.4f, 33.2f, 190f, 4.8f, 0.14f, true);
            DriveProp(pedreira, 3, "Quarry_Veio_NE2",     58.2f, 34.4f, 250f, 3.2f, 0.12f, true);

            // Patio de Corte Sudeste: plataforma #2, degraus, pilhas de pedra cortada, veio de cristais
            DriveSlabFlush(pedreira, 7, "Quarry_Plataforma_SE",56.2f, 39.0f, -20f, 4.6f, 0.14f);
            DriveWalkableStair(pedreira, 8, "Quarry_Degraus_SE",   54.8f, 38.6f, -90f, 3.4f, 0.14f);
            DriveProp(pedreira, 9, "Quarry_Bloco_SE1",    57.4f, 37.6f, 110f, 2.9f, 0.14f);
            DriveProp(pedreira, 9, "Quarry_Bloco_SE2",    58.2f, 38.2f, 140f, 2.4f, 0.14f);
            PlaceGrounded(pedreira, "rock_09", "Quarry_RockSpire_SE", 58.6f, 39.8f, 145f, new Vector3(1.6f, 2.2f, 1.6f), sink: 0.55f);
            DriveProp(pedreira, 3, "Quarry_Veio_SE1",     57.4f, 39.8f, 110f, 4.2f, 0.14f, true);
            DriveProp(pedreira, 3, "Quarry_Veio_SE2",     56.4f, 40.4f,  45f, 2.8f, 0.12f, true);

            // Detalhe de chao na Pedreira: lajes rentes de carga + grupos de pedras/cascalho
            DriveSlabFlush(pedreira, 10, "Quarry_Laje_1", 52.0f, 34.6f,  20f, 3.4f, 0.09f);
            DriveSlabFlush(pedreira, 11, "Quarry_Laje_2", 54.6f, 36.8f, 110f, 3.2f, 0.09f);
            PlaceGrounded(pedreira, "rock_rubble_small_01", "Quarry_Rubble_SE",  56.8f, 37.2f, 210f, Vector3.one * 1.85f, sink: 0.14f);
            PlaceGrounded(pedreira, "rock_rubble_small_01", "Quarry_Rubble_N",   53.4f, 33.4f,  85f, Vector3.one * 1.75f, sink: 0.14f);
            PlaceGrounded(pedreira, "rock_rubble_small_01", "Quarry_Rubble_SW",  51.4f, 39.0f, 145f, Vector3.one * 1.70f, sink: 0.14f);

            DriveProp(pedreira, 2, "Quarry_Lanterna_O",  49.8f, 36.2f,  60f, 3.6f, 0.08f, true, true);
            DriveProp(pedreira, 2, "Quarry_Lanterna_N",  54.8f, 33.0f, 220f, 3.6f, 0.08f, true, true);
            DriveProp(pedreira, 2, "Quarry_Lanterna_E",  57.6f, 36.0f, 270f, 3.6f, 0.08f, true, true);
            DriveProp(pedreira, 2, "Quarry_Lanterna_S",  53.8f, 39.4f, 320f, 3.6f, 0.08f, true, true);
            PlaceRockCluster(pedreira, "Quarry_Talus_N",  52.6f, 31.2f, 5401, 1.50f);
            PlaceRockCluster(pedreira, "Quarry_Talus_E",  59.2f, 36.2f, 5402, 1.65f);
            PlaceGrounded(pedreira, "quarry_wooden_ladder",  "Quarry_Ladder_01", 49.0f, 32.4f,  25f, Vector3.one * 1.55f, sink: 0.08f, pitch: -14f);
            PlaceGrounded(pedreira, "quarry_wooden_ladder",  "Quarry_Ladder_02", 57.0f, 32.4f, -45f, Vector3.one * 1.55f, sink: 0.08f, pitch: -14f);
            PlaceGrounded(pedreira, "quarry_pickaxe_01",     "Quarry_Pickaxe_1", 50.6f, 34.0f,  45f, Vector3.one * 1.8f,  sink: 0.02f, pitch: 78f);
            PlaceGrounded(pedreira, "quarry_pickaxe_01",     "Quarry_Pickaxe_2", 55.6f, 38.0f, 165f, Vector3.one * 1.8f,  sink: 0.02f, pitch: 78f);
            PlaceGrounded(pedreira, "quarry_sledgehammer_01","Quarry_Hammer_1",  56.8f, 34.8f, 140f, Vector3.one * 1.8f,  sink: 0.02f, pitch: 82f);
            PlaceGrounded(pedreira, "quarry_sledgehammer_01","Quarry_Hammer_2",  50.2f, 37.2f, 220f, Vector3.one * 1.8f,  sink: 0.02f, pitch: 82f);

            // -----------------------------------------------------------------
            // 9. ATRIO SAGRADO DA CAVERNA REAL (ancorado a Socket_CaveEntrance_Arch, yaw 225° -> sudoeste!)
            //    Remove a antiga boca falsa (65.4, 20.0) e o entulho atravessado no caminho leste.
            // -----------------------------------------------------------------
            BuildSanctifiedCavernForecourt(t, grid);

            // Lanternas de sinalizacao nos cruzamentos das trilhas principais
            var trails = new GameObject("Trail_Landmarks").transform;
            trails.SetParent(t, false);
            DriveProp(trails, 2, "Trilha_Centro",   34.0f, 16.5f,  15f, 3.4f, 0.08f, true, true);
            DriveProp(trails, 2, "Trilha_LesteMid", 49.5f, 19.0f, 110f, 3.4f, 0.08f, true, true);
            DriveProp(trails, 2, "Trilha_SulMid",   29.0f, 36.2f,  45f, 3.4f, 0.08f, true, true);
        }

        /// <summary>
        /// Constrói o átrio processional simétrico estilo Path of Exile / Diablo 5 em frente ao arco real
        /// <c>cave_entrance_arch_khardun</c> (<c>Socket_CaveEntrance_Arch</c>, yaw 225°):
        /// - Contraforte montanhoso e ombros atrás do arco (soldam o portal à falésia nordeste);
        /// - Monólitos de basalto e estalagmites nas margens externas (corredor central 8,4 m 100% livre);
        /// - 3 pares simétricos de lanternas quentes + cristais ladeando a passarela `KD_Boardwalk_CaveApproach`;
        /// - Dois pilares de templo arruinados e patamares de pedra rentes marcando o limiar da avenida.
        /// </summary>
        private void BuildSanctifiedCavernForecourt(Transform worldRoot, KharDunCenarioAGridData grid)
        {
            TryGetCaveSocketWorld(grid, out Vector2 caveXZ, out float caveYaw);
            float rad = caveYaw * Mathf.Deg2Rad;
            Vector3 archOrigin = new Vector3(caveXZ.x, 0f, caveXZ.y);
            Vector3 outward = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
            Vector3 side = new Vector3(Mathf.Cos(rad), 0f, -Mathf.Sin(rad));

            Vector3 At(float fwd, float lat) => archOrigin + outward * fwd + side * lat;

            var fc = new GameObject("Area_Cavern_SanctifiedForecourt").transform;
            fc.SetParent(worldRoot, false);

            // 1) Contraforte montanhoso e ombros atrás do arco (sem vazar para a boca do portal)
            PlaceGroundedWorld(fc, "cliff_namaqualand_02", "Forecourt_CliffBack_C", At(-10.8f, 0.0f), caveYaw, new Vector3(1.25f, 1.25f, 1.25f), sink: 1.40f);
            PlaceGroundedWorld(fc, "cliff_namaqualand_01", "Forecourt_CliffShoulder_L", At(-6.8f, -12.8f), caveYaw - 25f, new Vector3(1.55f, 1.55f, 1.55f), sink: 1.20f);
            PlaceGroundedWorld(fc, "cliff_namaqualand_01", "Forecourt_CliffShoulder_R", At(-6.8f, 12.8f), caveYaw + 25f, new Vector3(1.55f, 1.55f, 1.55f), sink: 1.20f);

            // 2) Monólitos de basalto negro emoldurando o portal e abrindo em funil para a praça
            DrivePropWorld(fc, 4, "Forecourt_BasaltInner_L", At(-0.4f, -9.6f), caveYaw - 12f, 5.8f, sink: 0.25f, byHeight: true);
            DrivePropWorld(fc, 4, "Forecourt_BasaltInner_R", At(-0.4f, 9.6f), caveYaw + 12f, 5.8f, sink: 0.25f, byHeight: true);
            DrivePropWorld(fc, 4, "Forecourt_BasaltOuter_L", At(5.0f, -11.8f), caveYaw + 42f, 4.6f, sink: 0.25f, byHeight: true);
            DrivePropWorld(fc, 4, "Forecourt_BasaltOuter_R", At(5.0f, 11.8f), caveYaw - 42f, 4.6f, sink: 0.25f, byHeight: true);

            // 3) Estalagmites cinzas externas e ninhos de cristal simétricos fora da passarela (|lat| <= 1.7 livre)
            DrivePropWorld(fc, 12, "Forecourt_StalagSpire_L", At(8.6f, -11.0f), caveYaw + 115f, 4.8f, sink: 0.20f, byHeight: true);
            DrivePropWorld(fc, 12, "Forecourt_StalagSpire_R", At(8.6f, 11.0f), caveYaw - 115f, 4.8f, sink: 0.20f, byHeight: true);
            DrivePropWorld(fc, 3, "Forecourt_Crystal_L", At(11.0f, -7.4f), caveYaw + 20f, 3.2f, sink: 0.14f, byHeight: true);
            DrivePropWorld(fc, 3, "Forecourt_Crystal_R", At(11.0f, 7.4f), caveYaw + 200f, 3.2f, sink: 0.14f, byHeight: true);

            // 4) Ritmo processional de luz âmbar quente (3 pares) contrastando com o neon ciano/roxo da caverna
            DrivePropWorld(fc, 2, "Forecourt_Lantern_01_L", At(8.4f, -4.6f), caveYaw - 90f, 3.6f, sink: 0.08f, byHeight: true, lanternLight: true);
            DrivePropWorld(fc, 2, "Forecourt_Lantern_01_R", At(8.4f, 4.6f), caveYaw + 90f, 3.6f, sink: 0.08f, byHeight: true, lanternLight: true);
            DrivePropWorld(fc, 2, "Forecourt_Lantern_02_L", At(15.2f, -4.6f), caveYaw - 90f, 3.6f, sink: 0.08f, byHeight: true, lanternLight: true);
            DrivePropWorld(fc, 2, "Forecourt_Lantern_02_R", At(15.2f, 4.6f), caveYaw + 90f, 3.6f, sink: 0.08f, byHeight: true, lanternLight: true);
            DrivePropWorld(fc, 2, "Forecourt_Lantern_03_L", At(26.2f, -5.4f), caveYaw - 90f, 3.7f, sink: 0.08f, byHeight: true, lanternLight: true);
            DrivePropWorld(fc, 2, "Forecourt_Lantern_03_R", At(26.2f, 5.4f), caveYaw + 90f, 3.7f, sink: 0.08f, byHeight: true, lanternLight: true);

            // 5) Pilares arruinados de templo ANU marcando o portal externo da avenida (folga >= 3,5 m de ZK1)
            PlaceByHeightWorld(fc, "ruin_vm_serpent_pillar", "Forecourt_GatePillar_L", At(26.2f, -8.8f), caveYaw, 6.2f, sink: 0.35f);
            PlaceByHeightWorld(fc, "ruin_vm_serpent_pillar", "Forecourt_GatePillar_R", At(26.2f, 8.8f), caveYaw + 180f, 6.2f, sink: 0.35f);

            // 6) Patamares de pedra rentes ao solo (sem colisor e sem sombra dura) no pé da passarela e no portal externo
            BuildStonePatioWorld(fc, "Forecourt_BoardwalkLanding", At(16.6f, 0.0f), 6.2f, 4.2f, caveYaw, topAbove: 0.06f, thickness: 0.50f);
            BuildStonePatioWorld(fc, "Forecourt_AvenueThreshold", At(26.2f, 0.0f), 7.4f, 3.2f, caveYaw, topAbove: 0.06f, thickness: 0.50f);

            // 7) Cascalho baixo e contido apenas junto à base dos monólitos e pilares (nunca na avenida!)
            PlaceGroundedWorld(fc, "rock_rubble_small_01", "Forecourt_Rubble_L1", At(5.8f, -9.8f), caveYaw + 35f, Vector3.one * 0.62f, sink: 0.12f);
            PlaceGroundedWorld(fc, "rock_rubble_small_01", "Forecourt_Rubble_R1", At(5.8f, 9.8f), caveYaw - 145f, Vector3.one * 0.62f, sink: 0.12f);
            PlaceGroundedWorld(fc, "rock_rubble_small_01", "Forecourt_Rubble_L2", At(25.6f, -10.6f), caveYaw + 120f, Vector3.one * 0.58f, sink: 0.12f);
            PlaceGroundedWorld(fc, "rock_rubble_small_01", "Forecourt_Rubble_R2", At(25.6f, 10.6f), caveYaw - 60f, Vector3.one * 0.58f, sink: 0.12f);
        }

        // =========================================================================
        // CAMADA 9B: RECOMPOSIÇÃO AAA COM CATÁLOGO DRIVE (10 SETORES, FALLBACK GRACIOSO)
        // =========================================================================
        private Vector2 GetShipWorldXZ(KharDunCenarioAGridData grid)
        {
            if (grid?.Sockets != null)
            {
                for (int i = 0; i < grid.Sockets.Count; i++)
                {
                    var s = grid.Sockets[i];
                    if (s.Category == KharDunSocketCategory.CrashedShip || s.Name == "Socket_CrashedShip")
                        return new Vector2(KharDunCenarioAGridData.GridToWorldX(s.GridX), KharDunCenarioAGridData.GridToWorldZ(s.GridY));
                }
            }
            return new Vector2(KharDunCenarioAGridData.GridToWorldX(6f), KharDunCenarioAGridData.GridToWorldZ(16f));
        }

        private GameObject SpawnDriveCatalogAsset(
            Transform parent,
            string catalogId,
            string instanceName,
            float gx,
            float gy,
            float yawDeg,
            float targetHeightMeters,
            float sink = 0.08f,
            bool byHeight = true,
            bool isFoliage = false,
            bool isFlushDetail = false,
            float pitchDeg = 0f,
            float rollDeg = 0f,
            bool lanternLight = false)
        {
            if (parent == null || string.IsNullOrEmpty(catalogId)) return null;
            if (!KharDunPhase1DriveAssetCatalog.TryGet(catalogId, out Phase1DriveAssetEntry entry))
                return null;

            float wx = KharDunCenarioAGridData.GridToWorldX(gx);
            float wz = KharDunCenarioAGridData.GridToWorldZ(gy);

            // Regra sagrada: ZERO cristais a <= 28m da Nave Acidentada
            if (catalogId.IndexOf("crystal", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Vector2 shipXZ = GetShipWorldXZ(_gridRef);
                if (Vector2.Distance(new Vector2(wx, wz), shipXZ) <= ShipCrystalExclusionRadiusMeters)
                    return null;
            }

            bool usedFallback = false;
            GameObject prefab = !string.IsNullOrEmpty(entry.ResourcesModelPath)
                ? Resources.Load<GameObject>(entry.ResourcesModelPath)
                : null;
            if (prefab == null && !string.IsNullOrEmpty(entry.FallbackResourcesPath))
            {
                prefab = Resources.Load<GameObject>(entry.FallbackResourcesPath);
                usedFallback = prefab != null;
            }
            if (prefab == null) return null;

            var inst = Instantiate(prefab, parent);
            inst.name = instanceName;
            float wy = SampleUnifiedGroundY(_gridRef, wx, wz);
            inst.transform.position = new Vector3(wx, wy, wz);
            Quaternion importRot = inst.transform.localRotation;
            inst.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f) * importRot * Quaternion.Euler(pitchDeg, 0f, rollDeg);

            foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                SafeDestroyComp(col, isCollider: true);
            foreach (var lg in inst.GetComponentsInChildren<LODGroup>(true))
                SafeDestroyComp(lg, isCollider: false);
            foreach (var rr in inst.GetComponentsInChildren<Renderer>(true))
            {
                string rn = rr.name;
                if (rn == "Cube" || ((rn.Contains("_LOD1") || rn.Contains("_LOD2") || rn.Contains("_LOD3")) && !OnlyLodIsLod1(inst)))
                    rr.gameObject.SetActive(false);
            }

            if (usedFallback)
            {
                string fallbackModelName = System.IO.Path.GetFileName(entry.FallbackResourcesPath);
                ApplyScenarioMaterials(inst, fallbackModelName, null, false, isFoliage);
            }
            else
            {
                EnsureDriveCatalogMaterialsValid(inst, catalogId, isFoliage);
            }

            Bounds b = ActiveBounds(inst);
            float scaleTarget = targetHeightMeters * Mathf.Max(0.1f, entry.NominalScale);
            float cur = byHeight ? b.size.y : Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (cur > 0.001f && scaleTarget > 0.01f)
            {
                inst.transform.localScale *= scaleTarget / cur;
                b = ActiveBounds(inst);
            }

            if (b.size.sqrMagnitude > 1e-6f)
            {
                float groundY = SampleUnifiedGroundY(_gridRef, b.center.x, b.center.z);
                inst.transform.position += new Vector3(0f, groundY - b.min.y - sink, 0f);
                b = ActiveBounds(inst);
            }

            if (lanternLight)
            {
                var lgo = new GameObject($"DriveLight_{instanceName}");
                lgo.transform.SetParent(inst.transform, true);
                lgo.transform.position = new Vector3(b.center.x, b.max.y - b.size.y * 0.25f, b.center.z);
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1.0f, 0.72f, 0.36f);
                l.intensity = 2.8f;
                l.range = 9.5f;
                l.shadows = LightShadows.None;
            }

            _spawnedProps.Add(new BiomePropRecord
            {
                Go = inst,
                Model = catalogId,
                IsFlushSlab = isFlushDetail,
                IsFoliage = isFoliage
            });
            DriveAssetSpawnedCount++;
            return inst;
        }

        private GameObject SpawnDriveCatalogAssetWorld(
            Transform parent,
            string catalogId,
            string instanceName,
            Vector3 worldPos,
            float yawDeg,
            float targetHeightMeters,
            float sink = 0.08f,
            bool byHeight = true,
            bool isFoliage = false,
            bool isFlushDetail = false,
            bool lanternLight = false)
            => SpawnDriveCatalogAsset(
                parent, catalogId, instanceName,
                WorldToGridFX(worldPos.x), WorldToGridFZ(worldPos.z),
                yawDeg, targetHeightMeters, sink, byHeight, isFoliage, isFlushDetail, 0f, 0f, lanternLight);

        private Dictionary<string, Material> _envKitPhase1Mats;

        private Material TryResolvePhase1EnvKitMaterial(string catalogId, Material originalMat)
        {
            if (_envKitPhase1Mats == null)
            {
                _envKitPhase1Mats = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
                var loaded = Resources.LoadAll<Material>("Materials/EnvironmentKit/Phase1");
                if (loaded != null)
                {
                    for (int i = 0; i < loaded.Length; i++)
                    {
                        if (loaded[i] != null && !string.IsNullOrEmpty(loaded[i].name))
                            _envKitPhase1Mats[loaded[i].name] = loaded[i];
                    }
                }
            }

            string origName = originalMat != null ? originalMat.name : string.Empty;
            if (!string.IsNullOrEmpty(origName))
            {
                int instIdx = origName.IndexOf(" (Instance)", StringComparison.Ordinal);
                if (instIdx >= 0) origName = origName.Substring(0, instIdx);
                origName = origName.Trim();

                if (_envKitPhase1Mats.TryGetValue(origName, out var exactDirect) && exactDirect != null)
                    return exactDirect;

                string sanitized = System.Text.RegularExpressions.Regex.Replace(origName, @"[^A-Za-z0-9._-]+", "_").Trim('.', '_');
                if (_envKitPhase1Mats.TryGetValue($"{catalogId}__{sanitized}", out var exactPrefixed) && exactPrefixed != null)
                    return exactPrefixed;
            }

            string prefix = catalogId + "__";
            Material singleCandidate = null;
            int matchCount = 0;
            foreach (var kv in _envKitPhase1Mats)
            {
                if (!kv.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                singleCandidate = kv.Value;
                matchCount++;
                if (matchCount > 1) break;
            }
            if (matchCount == 1 && singleCandidate != null)
                return singleCandidate;

            string texRoot = $"Textures/EnvironmentKit/Phase1/{catalogId}";
            var alb = Resources.Load<Texture2D>(texRoot + "_albedo");
            if (alb == null) return null;

            string cacheKey = $"Mat_DriveKit_EnvKit_{catalogId}";
            if (_matCache.TryGetValue(cacheKey, out var cached) && cached != null)
                return cached;

            var m = new Material(_shLit) { name = cacheKey };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", alb);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", alb);

            var nor = Resources.Load<Texture2D>(texRoot + "_normal");
            if (nor != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", nor);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1.0f);
                m.EnableKeyword("_NORMALMAP");
            }

            var em = Resources.Load<Texture2D>(texRoot + "_emissive");
            if (em != null && m.HasProperty("_EmissionMap"))
            {
                m.SetTexture("_EmissionMap", em);
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", new Color(1.4f, 1.4f, 1.4f, 1f));
                m.EnableKeyword("_EMISSION");
            }

            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            m.enableInstancing = true;
            _matCache[cacheKey] = m;
            return m;
        }

        private static bool IsUntexturedWhiteMaterial(Material sm)
        {
            if (sm == null) return false;
            Texture baseTex = sm.HasProperty("_BaseMap") ? sm.GetTexture("_BaseMap") : null;
            Texture mainTex = sm.HasProperty("_MainTex") ? sm.GetTexture("_MainTex") : null;
            if (baseTex != null || mainTex != null) return false;
            Color c = sm.HasProperty("_BaseColor")
                ? sm.GetColor("_BaseColor")
                : (sm.HasProperty("_Color") ? sm.GetColor("_Color") : Color.white);
            return c.r > 0.85f && c.g > 0.85f && c.b > 0.85f;
        }

        private void EnsureDriveCatalogMaterialsValid(GameObject inst, string catalogId, bool isFoliage)
        {
            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            bool isCrystal = catalogId.IndexOf("crystal", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isFlora = isFoliage
                || catalogId.IndexOf("flower", StringComparison.OrdinalIgnoreCase) >= 0
                || catalogId.IndexOf("grass", StringComparison.OrdinalIgnoreCase) >= 0
                || catalogId.IndexOf("shrub", StringComparison.OrdinalIgnoreCase) >= 0
                || catalogId.IndexOf("mushroom", StringComparison.OrdinalIgnoreCase) >= 0;

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || !r.enabled) continue;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;

                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0)
                {
                    r.sharedMaterial = TryResolvePhase1EnvKitMaterial(catalogId, null)
                        ?? GetOrCreatePbrMat("Mat_DriveKit_DefaultRock", "rock_face_diff_2k", "rock_face_nor_gl_2k", Color.white, 0.22f, 0f, isFlora, isFlora);
                    continue;
                }

                bool dirty = false;
                var upgraded = new Material[mats.Length];
                for (int k = 0; k < mats.Length; k++)
                {
                    var sm = mats[k];
                    bool missingShader = sm == null || sm.shader == null
                        || sm.shader.name == "Hidden/InternalErrorShader"
                        || (!sm.shader.isSupported);
                    bool missingTex = !missingShader && IsUntexturedWhiteMaterial(sm);
                    if (!missingShader && !missingTex)
                    {
                        upgraded[k] = sm;
                        continue;
                    }

                    dirty = true;
                    var resolved = TryResolvePhase1EnvKitMaterial(catalogId, sm);
                    if (resolved != null)
                    {
                        upgraded[k] = resolved;
                        continue;
                    }

                    string texBase = isCrystal ? "drive03_diff" : (isFlora ? "sparse_grass_diff_2k" : "rock_face_diff_2k");
                    string norBase = isCrystal ? "drive03_nor" : (isFlora ? "sparse_grass_nor_gl_2k" : "rock_face_nor_gl_2k");
                    var fm = GetOrCreatePbrMat($"Mat_DriveKit_Safe_{catalogId}_{k}", texBase, norBase, Color.white, isCrystal ? 0.78f : 0.24f, isCrystal ? 0.14f : 0f, isFlora, isFlora);
                    upgraded[k] = fm;
                }
                if (dirty) r.sharedMaterials = upgraded;
            }
        }

        private void BuildDriveEnvironmentKitDressing(KharDunCenarioAGridData grid)
        {
            _gridRef = grid;
            var root = new GameObject("Biome_DriveEnvironmentKit_Phase1").transform;
            root.SetParent(transform, false);

            // 1) Cratera da Nave & Acampamento (ZERO cristais <= 28m da nave!)
            var camp = new GameObject("DriveKit_CrashSite_And_Camp").transform;
            camp.SetParent(root, false);
            SpawnDriveCatalogAsset(camp, "kd_colony_ship_wreck", "Drive_ShipWreck_Flank", 4.6f, 18.8f, 118f, 4.4f, sink: 0.22f, byHeight: true);
            SpawnDriveCatalogAsset(camp, "kd_crashed_scout_pod", "Drive_ScoutPod_01", 9.8f, 16.4f, 65f, 2.2f, sink: 0.14f, byHeight: true);
            SpawnDriveCatalogAsset(camp, "clt_explorer_camp_tent", "Drive_CampTent_01", 11.4f, 14.2f, 145f, 3.1f, sink: 0.10f, byHeight: true);
            SpawnDriveCatalogAsset(camp, "clt_supply_barrels_crates", "Drive_CampSupplies_01", 12.6f, 15.8f, 25f, 1.45f, sink: 0.06f, byHeight: true);
            SpawnDriveCatalogAsset(camp, "kd_stone_fire_pit", "Drive_CampFirePit_01", 10.8f, 15.1f, 0f, 0.95f, sink: 0.06f, byHeight: true);
            SpawnDriveCatalogAsset(camp, "clt_waystone_signpost", "Drive_Waystone_Bif", 14.8f, 19.4f, 215f, 2.6f, sink: 0.08f, byHeight: true);

            // 2) Oásis da Miragem
            var oasis = new GameObject("DriveKit_Oasis_Miragem").transform;
            oasis.SetParent(root, false);
            SpawnDriveCatalogAsset(oasis, "kd_old_gnarled_tree", "Drive_Oasis_GnarledTree_W", 17.8f, 8.2f, 35f, 6.4f, sink: 0.16f, byHeight: true);
            SpawnDriveCatalogAsset(oasis, "kd_old_gnarled_tree", "Drive_Oasis_GnarledTree_E", 30.2f, 8.0f, 215f, 5.8f, sink: 0.16f, byHeight: true);
            SpawnDriveCatalogAsset(oasis, "kd_boulder_mossy", "Drive_Oasis_MossyBoulder_A", 19.2f, 7.6f, 40f, 2.0f, sink: 0.18f, byHeight: true);
            SpawnDriveCatalogAsset(oasis, "kd_boulder_mossy", "Drive_Oasis_MossyBoulder_B", 29.0f, 7.2f, 175f, 1.8f, sink: 0.18f, byHeight: true);
            (float gx, float gy, float yaw)[] oasisFlowers =
            {
                (20.6f, 10.6f, 15f), (23.8f, 11.2f, 95f), (26.8f, 10.4f, 170f),
                (28.2f, 5.2f, 240f), (20.2f, 4.4f, 310f), (24.4f, 3.2f, 60f)
            };
            for (int i = 0; i < oasisFlowers.Length; i++)
            {
                SpawnDriveCatalogAsset(oasis, "kd_flower_gazania", $"Drive_Oasis_Gazania_{i + 1:00}", oasisFlowers[i].gx, oasisFlowers[i].gy, oasisFlowers[i].yaw, 0.72f, sink: 0.04f, byHeight: true, isFoliage: true);
                SpawnDriveCatalogAsset(oasis, "kd_grass_dry_tuft", $"Drive_Oasis_GrassTuft_{i + 1:00}", oasisFlowers[i].gx + 0.65f, oasisFlowers[i].gy - 0.35f, oasisFlowers[i].yaw + 45f, 0.68f, sink: 0.04f, byHeight: true, isFoliage: true);
            }

            // 3) Jardim Hostil & Clareira de Esporos
            var flora = new GameObject("DriveKit_Garden_And_Spores").transform;
            flora.SetParent(root, false);
            SpawnDriveCatalogAsset(flora, "kd_dead_tree_trunk", "Drive_Garden_DeadTrunk_01", 15.2f, 16.4f, 35f, 4.4f, sink: 0.18f, byHeight: true);
            SpawnDriveCatalogAsset(flora, "kd_dead_tree_trunk", "Drive_Spores_DeadTrunk_02", 26.8f, 33.4f, 145f, 4.8f, sink: 0.18f, byHeight: true);
            SpawnDriveCatalogAsset(flora, "kd_tree_stump", "Drive_Garden_Stump_01", 18.6f, 22.4f, 110f, 1.35f, sink: 0.12f, byHeight: true);
            SpawnDriveCatalogAsset(flora, "kd_tree_stump", "Drive_Spores_Stump_02", 24.4f, 38.6f, 265f, 1.45f, sink: 0.12f, byHeight: true);
            (float gx, float gy, float h)[] sporeClusters =
            {
                (17.8f, 33.8f, 2.2f), (23.8f, 32.8f, 2.5f), (18.4f, 37.8f, 1.9f), (25.6f, 36.8f, 2.4f)
            };
            for (int i = 0; i < sporeClusters.Length; i++)
            {
                SpawnDriveCatalogAsset(flora, "kd_mushroom_cluster", $"Drive_Spore_Cluster_{i + 1:00}", sporeClusters[i].gx, sporeClusters[i].gy, i * 87f, sporeClusters[i].h, sink: 0.08f, byHeight: true, isFoliage: sporeClusters[i].h < 2.2f);
                SpawnDriveCatalogAsset(flora, "kd_flower_ember_lotus", $"Drive_EmberLotus_{i + 1:00}", sporeClusters[i].gx + 0.9f, sporeClusters[i].gy - 0.7f, i * 62f + 20f, 0.85f, sink: 0.04f, byHeight: true, isFoliage: true);
            }
            (float gx, float gy, float yaw)[] thornShrubs =
            {
                (16.8f, 17.0f, 20f), (24.6f, 17.6f, 130f), (23.8f, 20.6f, 225f),
                (17.4f, 20.8f, 310f), (19.4f, 30.8f, 80f), (26.2f, 35.0f, 195f)
            };
            for (int i = 0; i < thornShrubs.Length; i++)
                SpawnDriveCatalogAsset(flora, "kd_desert_shrub_thorn", $"Drive_ThornShrub_{i + 1:00}", thornShrubs[i].gx, thornShrubs[i].gy, thornShrubs[i].yaw, 1.25f, sink: 0.06f, byHeight: true, isFoliage: true);

            // 4) Pináculos de Cristal & Ruínas Cósmicas (todos > 28m da Nave!)
            var cosmic = new GameObject("DriveKit_Crystals_And_CosmicRuins").transform;
            cosmic.SetParent(root, false);
            SpawnDriveCatalogAsset(cosmic, "kd_crystal_iridescent", "Drive_Pinaculos_Iridescent_01", 31.8f, 18.2f, 40f, 4.6f, sink: 0.16f, byHeight: true);
            SpawnDriveCatalogAsset(cosmic, "kd_crystal_violet", "Drive_Pinaculos_Violet_01", 38.4f, 22.8f, 195f, 4.2f, sink: 0.16f, byHeight: true);
            SpawnDriveCatalogAsset(cosmic, "kd_crystal_anu_prism", "Drive_Pinaculos_AnuPrism_01", 35.6f, 17.6f, 115f, 5.1f, sink: 0.16f, byHeight: true);
            SpawnDriveCatalogAsset(cosmic, "kd_crystal_iridescent", "Drive_Ruinas_Iridescent_02", 40.4f, 11.4f, 250f, 3.6f, sink: 0.14f, byHeight: true);
            SpawnDriveCatalogAsset(cosmic, "kd_crystal_violet", "Drive_Ruinas_Violet_02", 46.8f, 11.2f, 65f, 3.4f, sink: 0.14f, byHeight: true);

            float rcx = 43.5f, rcy = 8.8f;
            var ruinsMonolith = SpawnDriveCatalogAsset(cosmic, "eg_rock_celestial_monolith", "Drive_Ruinas_Monolith_N", rcx - 6.0f, rcy - 3.6f, 18f, 7.2f, sink: 0.25f, byHeight: true);
            TintInstanceMaterials(ruinsMonolith, new Color(0.96f, 0.85f, 0.72f, 1f));
            var ruinsArch = SpawnDriveCatalogAsset(cosmic, "mv_rock_sandstone_arch", "Drive_Ruinas_SandstoneArch", rcx, rcy + 5.2f, 0f, 5.8f, sink: 0.25f, byHeight: true);
            TintInstanceMaterials(ruinsArch, new Color(0.96f, 0.85f, 0.72f, 1f));
            SpawnDriveCatalogAsset(cosmic, "kd_obelisk_xulazar", "Drive_Ruinas_ObeliskXulazar", rcx + 6.2f, rcy - 2.6f, 210f, 6.8f, sink: 0.20f, byHeight: true);
            SpawnDriveCatalogAsset(cosmic, "kd_sanctuary_braziers", "Drive_Ruinas_Brazier_L", rcx - 2.2f, rcy + 2.8f, 0f, 1.85f, sink: 0.08f, byHeight: true, lanternLight: true);
            SpawnDriveCatalogAsset(cosmic, "kd_sanctuary_braziers", "Drive_Ruinas_Brazier_R", rcx + 2.2f, rcy + 2.8f, 180f, 1.85f, sink: 0.08f, byHeight: true, lanternLight: true);
            SpawnDriveCatalogAsset(cosmic, "clt_mystic_amphora_candles", "Drive_Ruinas_Amphora_L", rcx - 3.2f, rcy - 1.2f, 30f, 1.35f, sink: 0.06f, byHeight: true);
            SpawnDriveCatalogAsset(cosmic, "clt_mystic_amphora_candles", "Drive_Ruinas_Amphora_R", rcx + 3.2f, rcy - 1.2f, 195f, 1.35f, sink: 0.06f, byHeight: true);
            SpawnDriveCatalogAsset(cosmic, "clt_cobble_curb_trim_4m", "Drive_Ruinas_Curb_W", rcx - 3.8f, rcy + 4.4f, 0f, 4.0f, sink: 0.06f, byHeight: false, isFlushDetail: true);
            SpawnDriveCatalogAsset(cosmic, "clt_cobble_curb_trim_4m", "Drive_Ruinas_Curb_E", rcx + 3.8f, rcy + 4.4f, 0f, 4.0f, sink: 0.06f, byHeight: false, isFlushDetail: true);
            SpawnDriveCatalogAsset(cosmic, "clt_wall_rubble_skirt_4m", "Drive_Ruinas_Skirt_NW", rcx - 5.2f, rcy - 3.8f, 25f, 4.0f, sink: 0.12f, byHeight: false, isFlushDetail: true);
            SpawnDriveCatalogAsset(cosmic, "clt_wall_rubble_skirt_4m", "Drive_Ruinas_Skirt_NE", rcx + 5.2f, rcy - 3.8f, -25f, 4.0f, sink: 0.12f, byHeight: false, isFlushDetail: true);

            // 5) Bastião / Pedreira & Átrio da Caverna
            var quarryCave = new GameObject("DriveKit_Bastion_Quarry_Cave").transform;
            quarryCave.SetParent(root, false);
            SpawnDriveCatalogAsset(quarryCave, "clt_iron_lantern_post", "Drive_Quarry_LanternPost_A", 54.0f, 32.0f, 200f, 3.6f, sink: 0.08f, byHeight: true, lanternLight: true);
            SpawnDriveCatalogAsset(quarryCave, "clt_iron_lantern_post", "Drive_Bastion_LanternPost_B", 38.4f, 33.4f, 180f, 3.6f, sink: 0.08f, byHeight: true, lanternLight: true);
            SpawnDriveCatalogAsset(quarryCave, "cav_timber_mine_brace", "Drive_Quarry_MineBrace_01", 55.2f, 33.4f, 15f, 3.8f, sink: 0.10f, byHeight: true);
            SpawnDriveCatalogAsset(quarryCave, "cav_mine_rail_straight_4m", "Drive_Quarry_Rail_01", 53.2f, 34.4f, 20f, 4.0f, sink: 0.04f, byHeight: false, isFlushDetail: true);
            SpawnDriveCatalogAsset(quarryCave, "cav_mine_rail_straight_4m", "Drive_Quarry_Rail_02", 54.4f, 36.2f, 20f, 4.0f, sink: 0.04f, byHeight: false, isFlushDetail: true);
            SpawnDriveCatalogAsset(quarryCave, "cav_mine_cart_derailed", "Drive_Quarry_MineCart", 55.6f, 36.6f, 138f, 1.55f, sink: 0.08f, byHeight: true);

            TryGetCaveSocketWorld(grid, out Vector2 caveXZ, out float caveYaw);
            float caveRad = caveYaw * Mathf.Deg2Rad;
            Vector3 caveOrigin = new Vector3(caveXZ.x, 0f, caveXZ.y);
            Vector3 caveOut = new Vector3(Mathf.Sin(caveRad), 0f, Mathf.Cos(caveRad));
            Vector3 caveSide = new Vector3(Mathf.Cos(caveRad), 0f, -Mathf.Sin(caveRad));
            SpawnDriveCatalogAssetWorld(quarryCave, "kd_mountain_cave_entrance", "Drive_Cave_MountainFrame", caveOrigin - caveOut * 6.5f, caveYaw, 10.5f, sink: 0.8f, byHeight: true);
            // Maciços laterais assimétricos fundindo a entrada da caverna ao paredão rochoso
            SpawnDriveCatalogAssetWorld(quarryCave, "kd_canyon_cliff_01", "Drive_Cave_FlankCliff_L", caveOrigin - caveOut * 4.2f - caveSide * 10.5f, caveYaw - 18f, 11.4f, sink: 0.9f, byHeight: true);
            SpawnDriveCatalogAssetWorld(quarryCave, "kd_canyon_cliff_02", "Drive_Cave_FlankCliff_R", caveOrigin - caveOut * 3.4f + caveSide * 11.2f, caveYaw + 24f, 12.1f, sink: 0.9f, byHeight: true);
            SpawnDriveCatalogAssetWorld(quarryCave, "kd_cave_arch_wide", "Drive_Cave_ArchWide_Flank", caveOrigin + caveOut * 2.0f, caveYaw, 7.6f, sink: 0.35f, byHeight: true);
            // Saias de entulho assimétricas com tint terracota compatível com o arco
            var caveSkirtL = SpawnDriveCatalogAssetWorld(quarryCave, "cav_rubble_cavein_skirt", "Drive_Cave_RubbleSkirt_L", caveOrigin + caveOut * 3.5f - caveSide * 7.8f, caveYaw - 32f, 4.4f, sink: 0.16f, byHeight: false, isFlushDetail: true);
            TintInstanceMaterials(caveSkirtL, new Color(0.95f, 0.72f, 0.56f, 1f));
            var caveSkirtR = SpawnDriveCatalogAssetWorld(quarryCave, "cav_rubble_cavein_skirt", "Drive_Cave_RubbleSkirt_R", caveOrigin + caveOut * 4.4f + caveSide * 8.9f, caveYaw + 14f, 3.6f, sink: 0.14f, byHeight: false, isFlushDetail: true);
            TintInstanceMaterials(caveSkirtR, new Color(0.92f, 0.69f, 0.53f, 1f));

            // 6) Falésias & Perímetro (somente em terreno de rocha fora de trilhas, caverna e colina de Valerius)
            var perim = new GameObject("DriveKit_Cliffs_And_Perimeter").transform;
            perim.SetParent(root, false);
            (string id, float gx, float gy, float yaw, float h)[] perimCliffs =
            {
                ("kd_canyon_cliff_01", 8.0f, 2.2f, 175f, 9.5f),
                ("kd_canyon_cliff_02", 40.0f, 2.0f, 185f, 10.2f),
                ("kd_basalt_column_wall", 58.0f, 3.0f, 200f, 8.8f),
                ("kd_layered_rock_01", 3.4f, 13.5f, 138f, 7.8f),
                ("kd_layered_rock_02", 3.8f, 31.0f, 145f, 8.2f),
                ("kd_rock_spire_mesa", 66.8f, 39.2f, 225f, 11.0f),
                ("kd_boulder_namaq_02", 31.0f, 29.2f, 65f, 3.1f),
                ("kd_boulder_namaq_05", 47.0f, 25.8f, 195f, 3.4f),
                // Saias extras de talus quebrando degraus expostos no perímetro
                ("kd_boulder_namaq_02", 14.5f, 3.2f, 128f, 2.8f),
                ("kd_boulder_namaq_05", 28.5f, 2.8f, 240f, 3.2f),
                ("kd_boulder_namaq_02", 49.0f, 3.4f, 312f, 2.9f),
                ("kd_boulder_namaq_05", 11.8f, 36.2f, 48f, 3.0f),
                ("kd_boulder_namaq_02", 62.5f, 16.4f, 190f, 3.1f)
            };
            for (int i = 0; i < perimCliffs.Length; i++)
            {
                var pc = perimCliffs[i];
                float gx = pc.gx, gy = pc.gy;
                if (!TrySnapCliffToRock(grid, ref gx, ref gy, maxRadiusTiles: 5)) continue;
                SpawnDriveCatalogAsset(perim, pc.id, $"Drive_Perim_{pc.id}_{i + 1:00}", gx, gy, pc.yaw, pc.h, sink: 0.65f, byHeight: true);
            }
        }

        private static void TintInstanceMaterials(GameObject inst, Color tint)
        {
            if (inst == null) return;
            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;
                bool changed = false;
                var cloned = new Material[mats.Length];
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] == null) continue;
                    var copy = new Material(mats[m]);
                    if (copy.HasProperty("_BaseColor"))
                        copy.SetColor("_BaseColor", copy.GetColor("_BaseColor") * tint);
                    if (copy.HasProperty("_Color"))
                        copy.SetColor("_Color", copy.GetColor("_Color") * tint);
                    cloned[m] = copy;
                    changed = true;
                }
                if (changed) r.sharedMaterials = cloned;
            }
        }

        // =========================================================================
        // CAMADA 10: CÉU HDRI 4K, NUVENS PNG COM ALPHA E LUZ DE DIA CLARA
        // =========================================================================
        private void EnsureSkyCloudsAndBrightDaylight(KharDunCenarioAGridData grid)
        {
            // Se KharDunPhase1Skyline (ou KharDunZoneAtmosphere) já controla o céu/névoa/sol da cena,
            // não sobrescreve o skybox HDR nem o fogColor global.
            bool skylineOwnsLook = FindFirstObjectByType<KharDunPhase1Skyline>() != null
                || FindFirstObjectByType<KharDunZoneAtmosphere>() != null;
            if (!skylineOwnsLook)
            {
                // Skybox HDRI Panoramic 4K
                var hdri = LoadTex("sky_clarens_midday_4k") ?? LoadTex("sky_kloofendal_partly_cloudy_4k");
                var skyShader = Shader.Find("Skybox/Panoramic");
                if (hdri != null && skyShader != null)
                {
                    var skyMat = new Material(skyShader) { name = "Mat_KharDun_Phase1_HDRI_Sky" };
                    if (skyMat.HasProperty("_MainTex")) skyMat.SetTexture("_MainTex", hdri);
                    if (skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", 1.15f);
                    if (skyMat.HasProperty("_Rotation")) skyMat.SetFloat("_Rotation", 35f);
                    RenderSettings.skybox = skyMat;
                }

                // Iluminação de dia clara e legível (padrão WoW / Aion 2)
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.68f, 0.80f, 0.95f, 1f);
                RenderSettings.ambientEquatorColor = new Color(0.64f, 0.58f, 0.50f, 1f);
                RenderSettings.ambientGroundColor = new Color(0.40f, 0.35f, 0.30f, 1f);
                RenderSettings.ambientIntensity = 1.15f;

                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = new Color(0.76f, 0.83f, 0.90f, 1f);
                RenderSettings.fogDensity = 0.0014f;

                // Garante luz direcional solar forte e limpa
                Light sun = null;
                var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i].type == LightType.Directional)
                    {
                        sun = lights[i];
                        break;
                    }
                }
                if (sun == null)
                {
                    var sunGo = new GameObject("Sun_KharDun_Daylight");
                    sunGo.transform.SetParent(transform, false);
                    sun = sunGo.AddComponent<Light>();
                    sun.type = LightType.Directional;
                }
                sun.color = new Color(1.0f, 0.95f, 0.86f, 1f);
                sun.intensity = Mathf.Max(sun.intensity, 1.65f);
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.58f;
                sun.transform.rotation = Quaternion.Euler(46f, -38f, 0f);
            }

            // Nuvens PNG com alpha flutuando no horizonte alto (malha quad própria, sem CreatePrimitive)
            var cloudsRoot = new GameObject("Sky_Clouds_Horizon");
            cloudsRoot.transform.SetParent(transform, false);
            var quadMesh = BuildQuadMesh();
            (string tex, Vector3 pos, Vector3 sc, float yaw)[] clouds =
            {
                ("sky_cloud_01", new Vector3( 45f, 52f, 185f), new Vector3(72f, 30f, 1f),   5f),
                ("sky_cloud_02", new Vector3(135f, 58f, 195f), new Vector3(85f, 34f, 1f),  -8f),
                ("sky_cloud_03", new Vector3(220f, 54f, 175f), new Vector3(76f, 32f, 1f), -18f),
                ("sky_cloud_04", new Vector3(275f, 48f,  95f), new Vector3(70f, 28f, 1f), -85f),
                ("sky_cloud_05", new Vector3(-40f, 50f,  95f), new Vector3(70f, 28f, 1f),  85f),
                ("sky_cloud_06", new Vector3(115f, 64f, -45f), new Vector3(82f, 32f, 1f), 175f)
            };
            for (int i = 0; i < clouds.Length; i++)
            {
                var c = clouds[i];
                var tex = LoadTex(c.tex);
                if (tex == null) continue;
                var go = new GameObject($"HorizonCloud_{i + 1:00}");
                go.transform.SetParent(cloudsRoot.transform, false);
                go.transform.position = c.pos;
                go.transform.rotation = Quaternion.Euler(12f, c.yaw, 0f);
                go.transform.localScale = c.sc;
                go.AddComponent<MeshFilter>().sharedMesh = quadMesh;
                var mr = go.AddComponent<MeshRenderer>();
                var cm = new Material(_shUnlit) { name = "Mat_Cloud_" + c.tex };
                if (cm.HasProperty("_BaseMap")) cm.SetTexture("_BaseMap", tex);
                if (cm.HasProperty("_MainTex")) cm.SetTexture("_MainTex", tex);
                if (cm.HasProperty("_BaseColor")) cm.SetColor("_BaseColor", new Color(1f, 0.99f, 0.96f, 0.78f));
                if (cm.HasProperty("_Surface")) cm.SetFloat("_Surface", 1f);
                if (cm.HasProperty("_Blend")) cm.SetFloat("_Blend", 0f);
                if (cm.HasProperty("_SrcBlend")) cm.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (cm.HasProperty("_DstBlend")) cm.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (cm.HasProperty("_ZWrite")) cm.SetFloat("_ZWrite", 0f);
                if (cm.HasProperty("_Cull")) cm.SetFloat("_Cull", 0f);
                cm.DisableKeyword("_BLENDMODE_ADD");
                cm.DisableKeyword("_BLENDMODE_ADDITIVE");
                cm.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                cm.SetOverrideTag("RenderType", "Transparent");
                cm.renderQueue = (int)RenderQueue.Transparent;
                mr.sharedMaterial = cm;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        // =========================================================================
        // MATERIAIS & MALHAS AUXILIARES (ZERO CreatePrimitive)
        // =========================================================================
        private Material BuildWaterMaterial()
        {
            var m = new Material(_shLit) { name = "Mat_Oasis_TurquoiseWater_URP" };
            var nor = LoadTex("water_lake_nor");
            // Gradiente radial de profundidade: borda rasa turquesa translúcida -> centro profundo azul-petróleo
            const int WS = 256;
            var depthTex = new Texture2D(WS, WS, TextureFormat.RGBA32, true) { name = "OasisWaterDepthGradient", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[WS * WS];
            for (int y = 0; y < WS; y++)
            for (int x = 0; x < WS; x++)
            {
                float dx = (x + 0.5f) / WS * 2f - 1f, dy = (y + 0.5f) / WS * 2f - 1f;
                float rr = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                float edgeFade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - rr) / 0.24f));
                float depth = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - rr) / 0.58f));
                Color shallow = new Color(0.28f, 0.72f, 0.64f, 0.06f);
                Color deep = new Color(0.02f, 0.20f, 0.30f, 0.94f);
                Color c = Color.Lerp(shallow, deep, depth);
                c.a *= edgeFade;
                px[y * WS + x] = c;
            }
            depthTex.SetPixels(px); depthTex.Apply(true);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", depthTex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", depthTex);
            Color waterCol = Color.white;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", waterCol);
            if (m.HasProperty("_Color")) m.SetColor("_Color", waterCol);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.94f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.94f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.0f);
            if (m.HasProperty("_SpecularHighlights")) m.SetFloat("_SpecularHighlights", 1f);
            if (m.HasProperty("_EnvironmentReflections")) m.SetFloat("_EnvironmentReflections", 1f);
            // transparente
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            if (nor != null)
            {
                if (m.HasProperty("_BumpMap"))
                {
                    m.SetTexture("_BumpMap", nor);
                    m.SetTextureScale("_BumpMap", new Vector2(6f, 6f));
                }
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1.0f);
                m.EnableKeyword("_NORMALMAP");
            }
            return m;
        }

        private Material BuildFoamMaterial()
        {
            var m = new Material(_shLit) { name = "Mat_Oasis_ShoreFoam_URP" };
            var foamTex = LoadTex("water_foam_diff");
            if (foamTex != null)
            {
                if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", foamTex); m.SetTextureScale("_BaseMap", new Vector2(8f, 8f)); }
                if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", foamTex); m.SetTextureScale("_MainTex", new Vector2(8f, 8f)); }
            }
            Color foamCol = new Color(0.86f, 0.94f, 0.94f, 0.22f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", foamCol);
            if (m.HasProperty("_Color")) m.SetColor("_Color", foamCol);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.35f);
            if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 3f);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        private static Mesh BuildOrganicDiscMesh(float rx, float rz, int segs, float wobble)
        {
            var mesh = new Mesh { name = "OasisWaterDisc" };
            var verts = new Vector3[segs + 1];
            var uvs = new Vector2[segs + 1];
            var tris = new int[segs * 3];
            verts[0] = Vector3.zero;
            uvs[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float mod = 1f + wobble * (Mathf.Sin(a * 3f + 0.5f) * 0.6f + Mathf.Cos(a * 5f) * 0.4f);
                float x = Mathf.Cos(a) * rx * mod;
                float z = Mathf.Sin(a) * rz * mod;
                verts[i + 1] = new Vector3(x, 0f, z);
                uvs[i + 1] = new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f);
                int next = (i + 1) % segs;
                tris[i * 3] = 0;
                tris[i * 3 + 1] = next + 1;
                tris[i * 3 + 2] = i + 1;
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildOrganicRingMesh(float rInX, float rOutX, float rInZ, float rOutZ, int segs, float wobble)
        {
            var mesh = new Mesh { name = "OasisFoamRing" };
            var verts = new Vector3[segs * 2];
            var uvs = new Vector2[segs * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float mod = 1f + wobble * (Mathf.Sin(a * 3f + 0.5f) * 0.6f + Mathf.Cos(a * 5f) * 0.4f);
                verts[i * 2] = new Vector3(Mathf.Cos(a) * rInX * mod, 0f, Mathf.Sin(a) * rInZ * mod);
                verts[i * 2 + 1] = new Vector3(Mathf.Cos(a) * rOutX * mod, 0f, Mathf.Sin(a) * rOutZ * mod);
                float u = i / (float)segs;
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);

                int next = (i + 1) % segs;
                int i0 = i * 2, i1 = i * 2 + 1, n0 = next * 2, n1 = next * 2 + 1;
                tris[i * 6] = i0; tris[i * 6 + 1] = n0; tris[i * 6 + 2] = i1;
                tris[i * 6 + 3] = i1; tris[i * 6 + 4] = n0; tris[i * 6 + 5] = n1;
            }
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildQuadMesh()
        {
            var mesh = new Mesh { name = "HorizonCloudQuad" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // =========================================================================
        // COLISORES FÍSICOS DOS BIOMAS DA FASE 1 (idempotente, pós-escala e pouso)
        // =========================================================================
        private static void SafeDestroyComp(Component comp, bool isCollider)
        {
            if (comp == null) return;
            if (isCollider && comp is Collider c) c.enabled = false;
            if (Application.isPlaying) Destroy(comp);
            else DestroyImmediate(comp);
        }

        private void MarkLastSpawnedAsFlushSlab(GameObject inst)
        {
            for (int i = _spawnedProps.Count - 1; i >= 0; i--)
            {
                if (_spawnedProps[i].Go == inst)
                {
                    var rec = _spawnedProps[i];
                    rec.IsFlushSlab = true;
                    _spawnedProps[i] = rec;
                    return;
                }
            }
        }

        /// <summary>
        /// Classificação pura (testável em EditMode) do tipo de colisão física para cada modelo instanciado
        /// em Khar-Dûn Fase 1: vegetação, detritos rasteiros, ferramentas no chão e lajes rentes nunca bloqueiam;
        /// arcos mantêm vão central livre; árvores/palmeiras/cogumelos gigantes/postes usam cápsula justa no tronco/base.
        /// </summary>
        public static BiomeColliderKind ClassifyBiomeModelCollider(
            string modelName,
            float visibleHeightMeters,
            bool isFlushSlab = false,
            bool isFoliage = false)
        {
            if (isFlushSlab || string.IsNullOrEmpty(modelName)) return BiomeColliderKind.None;
            string m = modelName.ToLowerInvariant();

            if (m.StartsWith("veg_fern", StringComparison.Ordinal)
                || m.StartsWith("veg_grass", StringComparison.Ordinal)
                || m.StartsWith("veg_shrub", StringComparison.Ordinal)
                || m.StartsWith("veg_rooibos", StringComparison.Ordinal)
                || m.StartsWith("veg_didelta", StringComparison.Ordinal)
                || m.StartsWith("veg_succulent", StringComparison.Ordinal)
                || m.StartsWith("veg_iceplant", StringComparison.Ordinal)
                || m.StartsWith("veg_dead_branch", StringComparison.Ordinal)
                || m.StartsWith("reeds_juncos", StringComparison.Ordinal)
                || m.Contains("rubble_small")
                || m.Contains("pickaxe")
                || m.Contains("sledgehammer")
                || m.Contains("wooden_ladder")
                || m == "drive_prop_10"
                || m == "drive_prop_11"
                || m == "drive_prop_14"
                || m == "kd_grass_dry_tuft"
                || m == "kd_desert_shrub_thorn"
                || m == "kd_flower_ember_lotus"
                || m == "kd_flower_gazania"
                || m == "cav_floor_cracked_4m"
                || m == "cav_mine_rail_straight_4m"
                || m == "cav_rubble_cavein_skirt"
                || m == "clt_cobble_curb_trim_4m"
                || m == "clt_wall_rubble_skirt_4m"
                || m == "kd_magma_cascade_fall")
                return BiomeColliderKind.None;

            if (m.StartsWith("palm_", StringComparison.Ordinal)
                || m.Contains("island_tree")
                || m.Contains("quiver_tree")
                || m == "drive_prop_01"
                || m == "drive_prop_02"
                || m == "kd_old_gnarled_tree"
                || m == "kd_dead_tree_trunk"
                || m == "clt_iron_lantern_post"
                || m == "clt_waystone_signpost"
                || m == "cav_timber_mine_brace")
                return BiomeColliderKind.TrunkOrPoleCapsule;

            if (m == "drive_prop_13" || m == "kd_mushroom_cluster")
                return visibleHeightMeters >= 2.8f ? BiomeColliderKind.TrunkOrPoleCapsule : BiomeColliderKind.None;

            if (m == "drive_prop_03" || m == "drive_prop_06" || m == "drive_prop_12"
                || m == "kd_crystal_iridescent"
                || m == "kd_crystal_violet"
                || m == "kd_crystal_anu_prism"
                || m == "kd_crystal_amber"
                || m == "cav_crystal_wall_vein")
                return BiomeColliderKind.CrystalCapsule;

            if (m == "ruin_vm_serpent_wall_arch"
                || m == "kd_cave_arch_wide"
                || m == "mv_rock_sandstone_arch"
                || m == "eg_cave_sanctuary_arch")
                return BiomeColliderKind.OpenArchJambs;

            if (isFoliage) return BiomeColliderKind.None;

            if (m.StartsWith("rock_", StringComparison.Ordinal)
                || m.StartsWith("cliff_", StringComparison.Ordinal)
                || m.StartsWith("quarry_rock_face", StringComparison.Ordinal)
                || m.StartsWith("quarry_modular_fort", StringComparison.Ordinal)
                || m.StartsWith("shore_rock_moss", StringComparison.Ordinal)
                || m.StartsWith("ruin_vm_serpent_", StringComparison.Ordinal)
                || m == "drive_prop_04"
                || m == "drive_prop_05"
                || m == "drive_prop_07"
                || m == "drive_prop_08"
                || m == "drive_prop_09"
                || m == "drive_prop_15"
                || m == "drive_prop_16"
                || m.StartsWith("kd_canyon_cliff_", StringComparison.Ordinal)
                || m.StartsWith("kd_layered_rock_", StringComparison.Ordinal)
                || m.StartsWith("kd_boulder_", StringComparison.Ordinal)
                || m.StartsWith("cav_wall_", StringComparison.Ordinal)
                || m.StartsWith("int_", StringComparison.Ordinal)
                || m == "kd_basalt_column_wall"
                || m == "kd_cliff_mountainside"
                || m == "kd_rock_spire_mesa"
                || m == "kd_mountain_cave_entrance"
                || m == "cav_pillar_stalactite_col"
                || m == "cav_mine_cart_derailed"
                || m == "cav_bone_fossil_shrine"
                || m == "kd_colony_ship_wreck"
                || m == "kd_crashed_scout_pod"
                || m == "clt_explorer_camp_tent"
                || m == "clt_supply_barrels_crates"
                || m == "kd_stone_fire_pit"
                || m == "kd_tree_stump"
                || m == "kd_obelisk_xulazar"
                || m == "eg_rock_celestial_monolith"
                || m == "kd_sanctuary_braziers"
                || m == "clt_mystic_amphora_candles")
                return BiomeColliderKind.SolidBox;

            return BiomeColliderKind.None;
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool IsFinite(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);

        private static bool IsFinite(Bounds b) => IsFinite(b.center) && IsFinite(b.extents);

        public static Vector3 ComputeSanitizedWorldBoxSize(
            Vector3 measuredWorldSize,
            float shrinkXZ,
            float minDim = 0.25f,
            float maxWorldExtent = MaxSanitizedColliderExtentMeters)
        {
            float safeMin = (IsFinite(minDim) && minDim > 0f) ? minDim : 0.25f;
            float safeMax = (IsFinite(maxWorldExtent) && maxWorldExtent >= safeMin)
                ? maxWorldExtent
                : Mathf.Max(safeMin, MaxSanitizedColliderExtentMeters);
            float safeShrink = IsFinite(shrinkXZ) ? Mathf.Clamp(shrinkXZ, 0.1f, 1.0f) : 1.0f;

            float rawX = (IsFinite(measuredWorldSize.x) && measuredWorldSize.x > 0f) ? measuredWorldSize.x : safeMin;
            float rawY = (IsFinite(measuredWorldSize.y) && measuredWorldSize.y > 0f) ? measuredWorldSize.y : safeMin;
            float rawZ = (IsFinite(measuredWorldSize.z) && measuredWorldSize.z > 0f) ? measuredWorldSize.z : safeMin;

            return new Vector3(
                Mathf.Clamp(rawX * safeShrink, safeMin, safeMax),
                Mathf.Clamp(rawY, safeMin, safeMax),
                Mathf.Clamp(rawZ * safeShrink, safeMin, safeMax));
        }

        public static bool IsColliderOverlappingSpawnClearance(
            Bounds colliderWorldBounds,
            Vector3 spawnWorldPos,
            float clearanceRadiusMeters = SpawnColliderClearanceRadiusMeters)
        {
            if (!IsFinite(colliderWorldBounds) || !IsFinite(spawnWorldPos)) return false;
            if (colliderWorldBounds.size.sqrMagnitude <= 1e-6f) return false;
            if (colliderWorldBounds.max.y < spawnWorldPos.y + 0.15f || colliderWorldBounds.min.y > spawnWorldPos.y + 2.15f)
                return false;

            float dx = 0f;
            if (spawnWorldPos.x < colliderWorldBounds.min.x) dx = colliderWorldBounds.min.x - spawnWorldPos.x;
            else if (spawnWorldPos.x > colliderWorldBounds.max.x) dx = spawnWorldPos.x - colliderWorldBounds.max.x;

            float dz = 0f;
            if (spawnWorldPos.z < colliderWorldBounds.min.z) dz = colliderWorldBounds.min.z - spawnWorldPos.z;
            else if (spawnWorldPos.z > colliderWorldBounds.max.z) dz = spawnWorldPos.z - colliderWorldBounds.max.z;

            float radius = IsFinite(clearanceRadiusMeters)
                ? Mathf.Max(0.1f, clearanceRadiusMeters)
                : SpawnColliderClearanceRadiusMeters;
            return (dx * dx + dz * dz) < (radius * radius);
        }

        private static Vector3 ResolveSpawnClearancePoint(KharDunCenarioAGridData grid)
        {
            if (grid?.Sockets != null)
            {
                for (int i = 0; i < grid.Sockets.Count; i++)
                {
                    var s = grid.Sockets[i];
                    if (s != null && string.Equals(s.Name, "Socket_PlayerSpawn", StringComparison.Ordinal))
                    {
                        float wx = KharDunCenarioAGridData.GridToWorldX(s.GridX);
                        float wz = KharDunCenarioAGridData.GridToWorldZ(s.GridY);
                        return new Vector3(wx, SampleUnifiedGroundY(grid, wx, wz), wz);
                    }
                }
            }
            return new Vector3(36.8f, 0.45f, 72.0f);
        }

        private static Bounds ComputeYawBoxWorldAabb(Vector3 worldCenter, Vector3 size, float yawDeg)
        {
            float rad = yawDeg * Mathf.Deg2Rad;
            float c = Mathf.Abs(Mathf.Cos(rad));
            float s = Mathf.Abs(Mathf.Sin(rad));
            return new Bounds(worldCenter, new Vector3(size.x * c + size.z * s, size.y, size.x * s + size.z * c));
        }

        private static Bounds ComputeUprightCapsuleWorldAabb(Vector3 worldBasePos, float radius, float height)
        {
            return new Bounds(
                new Vector3(worldBasePos.x, worldBasePos.y + height * 0.5f, worldBasePos.z),
                new Vector3(radius * 2f, height, radius * 2f));
        }

        private Transform EnsurePhysicalCollidersRoot()
        {
            transform.localScale = Vector3.one;
            if (_collidersRoot == null)
            {
                var existing = transform.Find(PhysicalCollidersRootName);
                if (existing != null)
                {
                    _collidersRoot = existing;
                }
                else
                {
                    var rootGo = new GameObject(PhysicalCollidersRootName);
                    rootGo.transform.SetParent(transform, false);
                    _collidersRoot = rootGo.transform;
                }
            }
            _collidersRoot.localPosition = Vector3.zero;
            _collidersRoot.localRotation = Quaternion.identity;
            _collidersRoot.localScale = Vector3.one;
            return _collidersRoot;
        }

        private void AttachBiomeColliders()
        {
            Transform collidersRoot = EnsurePhysicalCollidersRoot();
            Vector3 spawnPos = ResolveSpawnClearancePoint(_gridRef ?? _activeGrid);
            int obstacleLayer = SolidWorldPropColliders.ObstacleLayerIndex;
            int added = 0;

            for (int i = 0; i < _spawnedProps.Count; i++)
            {
                var rec = _spawnedProps[i];
                if (rec.Go == null) continue;
                int propId = Unity67IdCompat.LegacyInstanceId(rec.Go);
                if (_collidedPropIds.Contains(propId)) continue;
                if (rec.Go.transform.Find("PD_SolidCollider") != null || rec.Go.transform.Find("PD_TrunkCollider") != null)
                    continue;

                Bounds wb = ActiveBounds(rec.Go);
                if (!IsFinite(wb) || wb.size.sqrMagnitude <= 1e-5f) continue;

                var kind = ClassifyBiomeModelCollider(rec.Model, wb.size.y, rec.IsFlushSlab, rec.IsFoliage);
                if (kind == BiomeColliderKind.None) continue;

                bool created = false;
                if (kind == BiomeColliderKind.TrunkOrPoleCapsule)
                {
                    created = AddTrunkOrPoleCollider(collidersRoot, rec.Go, rec.Model, wb, obstacleLayer, spawnPos);
                }
                else if (kind == BiomeColliderKind.CrystalCapsule)
                {
                    created = AddCrystalCapsuleCollider(collidersRoot, rec.Go, wb, obstacleLayer, spawnPos);
                }
                else if (kind == BiomeColliderKind.OpenArchJambs)
                {
                    created = AddOpenArchJambColliders(collidersRoot, rec.Go, obstacleLayer, spawnPos);
                }
                else if (kind == BiomeColliderKind.SolidBox)
                {
                    float shrinkXZ = IsMasonryOrSolidStructure(rec.Model) ? 0.92f : 0.82f;
                    created = AddYawAlignedBoxCollider(collidersRoot, rec.Go, shrinkXZ, obstacleLayer, spawnPos);
                }

                if (created)
                {
                    _collidedPropIds.Add(propId);
                    added++;
                }
            }

            ActiveBiomeColliderCount = added;
            Physics.SyncTransforms();
        }

        private static bool IsMasonryOrSolidStructure(string modelName)
        {
            if (string.IsNullOrEmpty(modelName)) return false;
            string m = modelName.ToLowerInvariant();
            return m.StartsWith("ruin_vm_serpent_", StringComparison.Ordinal)
                || m == "drive_prop_07"
                || m == "drive_prop_08"
                || m == "drive_prop_15"
                || m == "drive_prop_16"
                || m.StartsWith("quarry_modular_fort", StringComparison.Ordinal);
        }

        private static bool TryComputeYawLocalBounds(GameObject go, out Bounds localBounds, out float yawDeg)
        {
            localBounds = default;
            yawDeg = go != null ? go.transform.eulerAngles.y : 0f;
            if (go == null) return false;
            if (!IsFinite(yawDeg)) yawDeg = 0f;

            Quaternion invYaw = Quaternion.Inverse(Quaternion.Euler(0f, yawDeg, 0f));
            Vector3 origin = go.transform.position;
            if (!IsFinite(origin)) return false;

            bool any = false;
            var filters = go.GetComponentsInChildren<MeshFilter>(false);
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null && !mr.enabled) continue;
                if (SolidWorldPropColliders.IsStaticBatchedMesh(mf, mr)) continue;

                Bounds mb = mf.sharedMesh.bounds;
                if (!IsFinite(mb)) continue;

                Matrix4x4 l2w = mf.transform.localToWorldMatrix;
                for (int ix = -1; ix <= 1; ix += 2)
                for (int iy = -1; iy <= 1; iy += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    Vector3 worldPt = l2w.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3(ix, iy, iz)));
                    if (!IsFinite(worldPt)) continue;
                    Vector3 localPt = invYaw * (worldPt - origin);
                    if (!IsFinite(localPt)) continue;
                    if (!any) { localBounds = new Bounds(localPt, Vector3.zero); any = true; }
                    else localBounds.Encapsulate(localPt);
                }
            }
            return any && IsFinite(localBounds) && localBounds.size.sqrMagnitude > 1e-5f;
        }

        private static bool AddYawAlignedBoxCollider(
            Transform collidersRoot, GameObject go, float shrinkXZ, int obstacleLayer, Vector3 spawnPos)
        {
            if (!TryComputeYawLocalBounds(go, out Bounds lb, out float yawDeg)) return false;
            if (lb.size.y < 0.25f) return false;

            Vector3 sanitizedSize = ComputeSanitizedWorldBoxSize(lb.size, shrinkXZ);
            Quaternion yawRot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 worldCenter = go.transform.position + yawRot * lb.center;
            Bounds worldAabb = ComputeYawBoxWorldAabb(worldCenter, sanitizedSize, yawDeg);
            if (!IsFinite(worldAabb)) return false;
            if (IsColliderOverlappingSpawnClearance(worldAabb, spawnPos))
            {
                Debug.LogWarning($"[KharDunBiome] Collider ignorado por sobrepor área de spawn: {go.name} ({worldAabb.size})");
                return false;
            }

            var child = new GameObject("PD_SolidCollider");
            child.transform.SetParent(collidersRoot, false);
            child.transform.position = go.transform.position;
            child.transform.rotation = yawRot;
            child.transform.localScale = Vector3.one;
            if (obstacleLayer > 0) child.layer = obstacleLayer;
            var link = child.AddComponent<ColliderVisualRootLink>();
            link.VisualRoot = go.transform;

            var box = child.AddComponent<BoxCollider>();
            box.center = lb.center;
            box.size = sanitizedSize;
            return true;
        }

        private static bool AddOpenArchJambColliders(
            Transform collidersRoot, GameObject go, int obstacleLayer, Vector3 spawnPos)
        {
            if (!TryComputeYawLocalBounds(go, out Bounds lb, out float yawDeg)) return false;

            // Deixa o vão central de ~48% completamente aberto para passagem do jogador e monstros.
            const float jambFrac = 0.26f;
            Vector3 clampedSize = ComputeSanitizedWorldBoxSize(lb.size, 1.0f, 0.35f, MaxSanitizedColliderExtentMeters);
            Vector3 c0;
            Vector3 c1;
            Vector3 jambSize;
            if (clampedSize.x >= clampedSize.z)
            {
                float jambW = Mathf.Clamp(clampedSize.x * jambFrac, 0.35f, MaxSanitizedColliderExtentMeters);
                float jambD = Mathf.Clamp(clampedSize.z * 0.90f, 0.35f, MaxSanitizedColliderExtentMeters);
                float off = Mathf.Max(0f, clampedSize.x * 0.5f - jambW * 0.5f);
                c0 = new Vector3(lb.center.x - off, lb.center.y, lb.center.z);
                c1 = new Vector3(lb.center.x + off, lb.center.y, lb.center.z);
                jambSize = new Vector3(jambW, clampedSize.y, jambD);
            }
            else
            {
                float jambD = Mathf.Clamp(clampedSize.z * jambFrac, 0.35f, MaxSanitizedColliderExtentMeters);
                float jambW = Mathf.Clamp(clampedSize.x * 0.90f, 0.35f, MaxSanitizedColliderExtentMeters);
                float off = Mathf.Max(0f, clampedSize.z * 0.5f - jambD * 0.5f);
                c0 = new Vector3(lb.center.x, lb.center.y, lb.center.z - off);
                c1 = new Vector3(lb.center.x, lb.center.y, lb.center.z + off);
                jambSize = new Vector3(jambW, clampedSize.y, jambD);
            }

            Quaternion yawRot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 origin = go.transform.position;
            Bounds worldAabb = ComputeYawBoxWorldAabb(origin + yawRot * c0, jambSize, yawDeg);
            worldAabb.Encapsulate(ComputeYawBoxWorldAabb(origin + yawRot * c1, jambSize, yawDeg));
            if (!IsFinite(worldAabb)) return false;
            if (IsColliderOverlappingSpawnClearance(worldAabb, spawnPos))
            {
                Debug.LogWarning($"[KharDunBiome] Collider ignorado por sobrepor área de spawn: {go.name} ({worldAabb.size})");
                return false;
            }

            var child = new GameObject("PD_SolidCollider");
            child.transform.SetParent(collidersRoot, false);
            child.transform.position = origin;
            child.transform.rotation = yawRot;
            child.transform.localScale = Vector3.one;
            if (obstacleLayer > 0) child.layer = obstacleLayer;
            var link = child.AddComponent<ColliderVisualRootLink>();
            link.VisualRoot = go.transform;

            var first = child.AddComponent<BoxCollider>();
            first.center = c0;
            first.size = jambSize;
            var second = child.AddComponent<BoxCollider>();
            second.center = c1;
            second.size = jambSize;
            return true;
        }

        private static bool AddTrunkOrPoleCollider(
            Transform collidersRoot, GameObject go, string modelName, Bounds wb, int obstacleLayer, Vector3 spawnPos)
        {
            if (!IsFinite(wb)) return false;
            string m = modelName.ToLowerInvariant();
            float foot = Mathf.Max(wb.size.x, wb.size.z);
            float minXZ = Mathf.Min(wb.size.x, wb.size.z);
            float radius;
            float height;
            if (m == "drive_prop_02" || m == "clt_iron_lantern_post" || m == "clt_waystone_signpost")
            {
                radius = 0.22f;
                height = Mathf.Max(wb.size.y, 1.8f);
            }
            else if (m == "drive_prop_01" || m == "cav_timber_mine_brace")
            {
                radius = Mathf.Clamp(minXZ * 0.22f, 0.35f, 0.68f);
                height = Mathf.Max(wb.size.y * 0.65f, 1.6f);
            }
            else if (m == "drive_prop_13" || m == "kd_mushroom_cluster")
            {
                radius = Mathf.Clamp(minXZ * 0.14f, 0.22f, 0.62f);
                height = Mathf.Max(wb.size.y * 0.55f, 1.4f);
            }
            else
            {
                radius = Mathf.Clamp(foot * 0.10f, 0.22f, 0.55f);
                height = Mathf.Clamp(wb.size.y * 0.55f, 1.2f, 4.2f);
            }

            float maxRadius = MaxSanitizedColliderExtentMeters * 0.5f;
            radius = IsFinite(radius) ? Mathf.Clamp(radius, 0.22f, maxRadius) : 0.22f;
            float minHeight = radius * 2f + 0.05f;
            height = IsFinite(height)
                ? Mathf.Clamp(height, minHeight, MaxSanitizedColliderExtentMeters)
                : minHeight;

            Vector3 basePos = new Vector3(wb.center.x, wb.min.y, wb.center.z);
            Bounds worldAabb = ComputeUprightCapsuleWorldAabb(basePos, radius, height);
            if (!IsFinite(worldAabb)) return false;
            if (IsColliderOverlappingSpawnClearance(worldAabb, spawnPos))
            {
                Debug.LogWarning($"[KharDunBiome] Collider ignorado por sobrepor área de spawn: {go.name} ({worldAabb.size})");
                return false;
            }

            var child = new GameObject("PD_TrunkCollider");
            child.transform.SetParent(collidersRoot, false);
            child.transform.position = basePos;
            child.transform.rotation = Quaternion.identity;
            child.transform.localScale = Vector3.one;
            if (obstacleLayer > 0) child.layer = obstacleLayer;
            var link = child.AddComponent<ColliderVisualRootLink>();
            link.VisualRoot = go.transform;

            var cap = child.AddComponent<CapsuleCollider>();
            cap.direction = 1;
            cap.radius = radius;
            cap.height = height;
            cap.center = new Vector3(0f, height * 0.5f, 0f);
            return true;
        }

        private static bool AddCrystalCapsuleCollider(
            Transform collidersRoot, GameObject go, Bounds wb, int obstacleLayer, Vector3 spawnPos)
        {
            if (!IsFinite(wb)) return false;
            float maxXZ = Mathf.Max(wb.size.x, wb.size.z);
            float maxRadius = Mathf.Min(1.80f, MaxSanitizedColliderExtentMeters * 0.5f);
            float radius = IsFinite(maxXZ) ? Mathf.Clamp(maxXZ * 0.30f, 0.25f, maxRadius) : 0.25f;
            float minHeight = radius * 2f + 0.05f;
            float height = IsFinite(wb.size.y)
                ? Mathf.Clamp(wb.size.y, minHeight, MaxSanitizedColliderExtentMeters)
                : minHeight;

            Vector3 basePos = new Vector3(wb.center.x, wb.min.y, wb.center.z);
            Bounds worldAabb = ComputeUprightCapsuleWorldAabb(basePos, radius, height);
            if (!IsFinite(worldAabb)) return false;
            if (IsColliderOverlappingSpawnClearance(worldAabb, spawnPos))
            {
                Debug.LogWarning($"[KharDunBiome] Collider ignorado por sobrepor área de spawn: {go.name} ({worldAabb.size})");
                return false;
            }

            var child = new GameObject("PD_SolidCollider");
            child.transform.SetParent(collidersRoot, false);
            child.transform.position = basePos;
            child.transform.rotation = Quaternion.identity;
            child.transform.localScale = Vector3.one;
            if (obstacleLayer > 0) child.layer = obstacleLayer;
            var link = child.AddComponent<ColliderVisualRootLink>();
            link.VisualRoot = go.transform;

            var cap = child.AddComponent<CapsuleCollider>();
            cap.direction = 1;
            cap.radius = radius;
            cap.height = height;
            cap.center = new Vector3(0f, height * 0.5f, 0f);
            return true;
        }
    }
}
