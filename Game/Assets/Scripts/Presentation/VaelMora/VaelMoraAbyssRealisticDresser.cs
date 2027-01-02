using System;
using System.Collections.Generic;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Lightweight ambient pulse for underwater bioluminescent pylon/altar point lights.
    /// Zero allocations, zero UI glyphs.
    /// </summary>
    public sealed class AbyssBiolumPulse : MonoBehaviour
    {
        public Light TargetLight;
        public float BaseIntensity = 2.4f;
        public float Amplitude = 0.45f;
        public float Speed = 1.6f;
        public float Phase;

        private void Awake()
        {
            if (TargetLight == null) TargetLight = GetComponent<Light>();
        }

        private void Update()
        {
            if (TargetLight == null || !TargetLight.enabled) return;
            float wave = Mathf.Sin(Time.time * Speed + Phase)
                       + 0.35f * Mathf.Sin(Time.time * (Speed * 2.13f) + Phase * 1.7f);
            TargetLight.intensity = Mathf.Max(0f, BaseIntensity + Amplitude * wave * 0.74f);
        }
    }

    /// <summary>
    /// Transforms Fase 2 Aquatic Mode (20_Labirinto_Abismo_Acido_2_5D and 21_Camara_Boss_SlimeCosmico)
    /// into a cohesive AAA underwater sunken-temple diorama using the 12 official aq_* Google Drive
    /// assets, curated Phase 2 accents, and the PD_VaelMoraAbyssRockAAA shader.
    /// Strictly idempotent and preserves every playable BoxCollider and breakable crystal wall intact.
    /// </summary>
    public static class VaelMoraAbyssRealisticDresser
    {
        public const string RootObjectName = "Abyss_DriveAAA_Root";
        public const string BossRootObjectName = "BossChamber_DriveAAA_Root";
        public const string AbyssRockShaderName = "PlanetDiscover/VaelMora/PD_VaelMoraAbyssRockAAA";

        // Official Drive Phase 2 Aquatic IDs (12/12)
        private const string IdHydroPylon = "aq_abyssal_hydro_pylon";
        private const string IdAmphoraClutter = "aq_amphora_shells_clutter";
        private const string IdArchVault = "aq_arch_flooded_vault";
        private const string IdCoralHero = "aq_coral_reef_cluster_hero";
        private const string IdFloorTile = "aq_floor_coral_tile_4m";
        private const string IdGiantClam = "aq_giant_clam_pearl_altar";
        private const string IdHydroVent = "aq_hydrothermal_vent";
        private const string IdKelpColumn = "aq_kelp_anemone_column";
        private const string IdShipwreck = "aq_shipwreck_ribs_anchor";
        private const string IdSunkenStairs = "aq_sunken_stairs_4m";
        private const string IdWallCorner = "aq_wall_corner_reef_4m";
        private const string IdWallTemple = "aq_wall_sunken_temple_4m";

        // Curated Phase 2 accent IDs
        private const string IdCrystalTeal = "vm_crystal_cluster_teal";
        private const string IdVineHanging = "vm_vine_hanging";
        private const string IdRockMoss = "vm_rock_moss_set";
        private const string IdAncientRotunda = "vm_ancient_rotunda";
        private const string IdCaveGrotto = "vm_cave_grotto_arch";

        // Wave 4 boss arena hero assets (loaded directly from Models/EnvironmentKit/Phase2/ to preserve Phase 2 catalog count = 43)
        private const string ArenaModelsResourceRoot = "Models/EnvironmentKit/Phase2/";
        private const string IdGlobAbyssDomeFrame = "vm_arena_glob_abyss_dome_frame";
        private const string IdGlobThroneSanctum = "vm_arena_glob_throne_sanctum";

        private enum AnchorMode
        {
            Bottom,
            Top,
            Center
        }

        private const float MinCorridorPropSpacing = 2.8f;

        private sealed class KitCache
        {
            public readonly Dictionary<string, GameObject> Prefabs = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            public readonly Dictionary<string, string> ResourcePaths = new Dictionary<string, string>(StringComparer.Ordinal);
            public readonly HashSet<string> MissingLogged = new HashSet<string>(StringComparer.Ordinal);
            public readonly Dictionary<string, Bounds> LocalBounds = new Dictionary<string, Bounds>(StringComparer.Ordinal);
            public readonly List<Vector3> OccupiedLabyrinthProps = new List<Vector3>();
            public int SpawnedCount;
            public int MissingCount;
            public bool LoadedAnyFloor;
            public bool LoadedAnyWall;
            public bool LoadedAnyForeground;
            public bool LoadedAnyBackground;
            public Material RockMaterial;
            public Material BreakableWallMaterial;
        }

        /// <summary>
        /// Dresses the abyss labyrinth and cosmic slime boss chamber using the Phase 2 Drive kit.
        /// Strictly idempotent: returns immediately if Abyss_DriveAAA_Root already exists.
        /// </summary>
        public static void EnsureDressed(VaelMoraWorld w)
        {
            if (w == null || w.LabyrinthRoot == null) return;
            var lab = w.LabyrinthRoot;
            if (lab.Find(RootObjectName) != null) return;

            var kit = new KitCache();
            var abyssRoot = new GameObject(RootObjectName).transform;
            abyssRoot.SetParent(lab, false);

            var floorGroup = CreateGroup(abyssRoot, "Abyss_CoralFloors");
            var wallGroup = CreateGroup(abyssRoot, "Abyss_SunkenWalls");
            var archGroup = CreateGroup(abyssRoot, "Abyss_VaultArchesAndStairs");
            var narrativeGroup = CreateGroup(abyssRoot, "Abyss_NarrativeZones");
            var fgGroup = CreateGroup(abyssRoot, "Abyss_ForegroundReef");
            var bgGroup = CreateGroup(abyssRoot, "Abyss_BackgroundRuins");
            var lightGroup = CreateGroup(abyssRoot, "Abyss_BiolumLights");

            int W = VaelMoraAbyssLabyrinth.Width;
            int H = VaelMoraAbyssLabyrinth.Height;
            float cs = VaelMoraAbyssLabyrinth.CellSize;

            kit.RockMaterial = BuildAbyssRockMaterial(w.LabyrinthOrigin.y, H * cs, isBreakableWall: false);
            kit.BreakableWallMaterial = BuildAbyssRockMaterial(w.LabyrinthOrigin.y, H * cs, isBreakableWall: true);

            // 1. Apply PD_VaelMoraAbyssRockAAA to solid structural rock blocks & breakable crystal walls
            //    (NEVER disables, removes, resizes, or modifies any BoxCollider!)
            UpgradeStructuralRockMaterials(lab, w, kit, H, cs);

            var rng = new System.Random(20261225);

            // 2. Modular 4x4m architecture driven by VaelMoraAbyssLabyrinth.Map topology
            BuildModularArchitecture(floorGroup, wallGroup, archGroup, W, H, cs, kit, rng);

            // 3. Key passages, thermal shafts, breakable doorway, anchor shrine & boss tunnel
            BuildLandmarkPortalsAndShrines(archGroup, narrativeGroup, lightGroup, cs, kit, rng);

            // 4. Narrative zone dressing (low trench, secret top pocket, chests, corridors)
            BuildNarrativeZones(narrativeGroup, lightGroup, W, H, cs, kit, rng);

            // 5. Foreground parallax reef framing (replaces ugly FG_Rock_* spheres)
            BuildForegroundParallaxReef(fgGroup, W, H, cs, kit, rng);

            // 6. Background deep sunken temple parallax (replaces plain cylinders)
            BuildBackgroundTempleParallax(bgGroup, W, H, cs, kit, rng);

            // 7. Hide superseded primitive visuals ONLY where real Drive meshes loaded
            HideSupersededPrimitives(lab, kit);

            // 8. Boss Chamber (21_Camara_Boss_SlimeCosmico) perimeter sanctuary dressing
            if (w.BossChamberRoot != null)
            {
                BuildBossChamberSanctuary(w.BossChamberRoot, kit, rng);
            }

            if (w.PlaceholderLog != null)
            {
                w.PlaceholderLog.Add(
                    "abyss_drive_aaa: spawned=" + kit.SpawnedCount +
                    " missing_ids=" + kit.MissingCount +
                    " shader=" + (kit.RockMaterial != null && kit.RockMaterial.shader != null ? kit.RockMaterial.shader.name : "none"));
            }
        }

        private static Transform CreateGroup(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        // ------------------------------------------------------------------ Shader & Materials
        private static Shader ResolveAbyssRockShader()
        {
            return Resources.Load<Shader>("Shaders/VaelMoraMap/PD_VaelMoraAbyssRockAAA")
                ?? Shader.Find(AbyssRockShaderName)
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");
        }

        private static Material BuildAbyssRockMaterial(float depthRefY, float labHeight, bool isBreakableWall)
        {
            var shader = ResolveAbyssRockShader();
            if (shader == null) return null;

            bool isCustom = string.Equals(shader.name, AbyssRockShaderName, StringComparison.Ordinal);
            var mat = new Material(shader)
            {
                name = isBreakableWall ? "VM_AbyssBreakableCrystalAAA" : "VM_AbyssRockAAA"
            };

            // Load existing verified PBR maps as rock/coral/sediment/algae layers
            var basaltTex = Resources.Load<Texture2D>("Textures/PBR/mat_basalt_ore");
            var basaltNor = Resources.Load<Texture2D>("Textures/PBR/mat_basalt_ore_normal");
            var stoneTex = Resources.Load<Texture2D>("Textures/VaelMoraMap/T_Map_Layer_stone");
            var stoneNor = Resources.Load<Texture2D>("Textures/VaelMoraMap/T_Map_Layer_stone_N");
            var sandTex = Resources.Load<Texture2D>("Textures/VaelMoraMap/T_Map_Layer_sand");
            var sandNor = Resources.Load<Texture2D>("Textures/VaelMoraMap/T_Map_Layer_sand_N");
            var mossTex = Resources.Load<Texture2D>("Textures/VaelMoraMap/T_Map_Layer_moss");
            var mossNor = Resources.Load<Texture2D>("Textures/VaelMoraMap/T_Map_Layer_moss_N");

            var baseDiff = isBreakableWall ? (stoneTex ?? basaltTex) : (basaltTex ?? stoneTex);
            var baseNor = isBreakableWall ? (stoneNor ?? basaltNor) : (basaltNor ?? stoneNor);

            if (isCustom)
            {
                // Keep _BaseColor white on custom shader so Layer0..3 tints drive color (per-block MPB modulates depth)
                var baseColor = isBreakableWall
                    ? new Color(0.72f, 1.0f, 1.0f, 1f)
                    : Color.white;
                SetColorSafe(mat, "_BaseColor", baseColor);
                SetTexSafe(mat, "_BaseMap", baseDiff);

                // Leave _Control0 unbound (black) so PD_VaelMoraAbyssRockAAA uses seamless world-space triplanar
                // 4-layer blending across merged horizontal Rock_r*_c* boxes without UV0 seam repetition.
                SetTexSafe(mat, "_Layer0Map", basaltTex ?? stoneTex);
                SetTexSafe(mat, "_Layer0Normal", basaltNor ?? stoneNor);
                SetColorSafe(mat, "_Layer0Tint", isBreakableWall ? new Color(0.28f, 0.72f, 0.80f, 1f) : new Color(0.22f, 0.32f, 0.34f, 1f));
                SetFloatSafe(mat, "_Layer0Scale", 4.4f);
                SetFloatSafe(mat, "_Layer0Smoothness", isBreakableWall ? 0.74f : 0.60f);

                SetTexSafe(mat, "_Layer1Map", stoneTex ?? basaltTex);
                SetTexSafe(mat, "_Layer1Normal", stoneNor ?? basaltNor);
                SetColorSafe(mat, "_Layer1Tint", isBreakableWall ? new Color(0.45f, 0.90f, 0.92f, 1f) : new Color(0.36f, 0.56f, 0.52f, 1f));
                SetFloatSafe(mat, "_Layer1Scale", 3.6f);
                SetFloatSafe(mat, "_Layer1Smoothness", isBreakableWall ? 0.78f : 0.48f);

                SetTexSafe(mat, "_Layer2Map", sandTex ?? stoneTex);
                SetTexSafe(mat, "_Layer2Normal", sandNor ?? stoneNor);
                SetColorSafe(mat, "_Layer2Tint", isBreakableWall ? new Color(0.32f, 0.82f, 0.86f, 1f) : new Color(0.26f, 0.34f, 0.33f, 1f));
                SetFloatSafe(mat, "_Layer2Scale", 5.2f);
                SetFloatSafe(mat, "_Layer2Smoothness", 0.34f);

                SetTexSafe(mat, "_Layer3Map", mossTex ?? basaltTex);
                SetTexSafe(mat, "_Layer3Normal", mossNor ?? basaltNor);
                SetColorSafe(mat, "_Layer3Tint", isBreakableWall ? new Color(0.28f, 1.0f, 0.92f, 1f) : new Color(0.16f, 0.64f, 0.54f, 1f));
                SetFloatSafe(mat, "_Layer3Scale", 4.0f);
                SetFloatSafe(mat, "_Layer3Smoothness", 0.74f);

                SetFloatSafe(mat, "_NormalStrength", isBreakableWall ? 1.25f : 1.08f);
                SetFloatSafe(mat, "_HeightBlend", 1.45f);
                SetFloatSafe(mat, "_BlendDepth", 0.22f);
                SetFloatSafe(mat, "_TriplanarSharpness", 4.0f);
                SetFloatSafe(mat, "_WetSmoothnessBoost", isBreakableWall ? 0.22f : 0.14f);

                // Dual-wave underwater caustics
                SetColorSafe(mat, "_CausticsColor", new Color(0.42f, 0.98f, 0.88f, 1f));
                SetFloatSafe(mat, "_CausticsScale", 0.24f);
                SetFloatSafe(mat, "_CausticsSpeed", 0.55f);
                SetFloatSafe(mat, "_CausticsIntensity", isBreakableWall ? 1.35f : 0.92f);
                SetFloatSafe(mat, "_CausticsSharpness", 3.4f);

                // Bioluminescent teal Fresnel rim & algae vein emission + labyrinth depth fade
                SetColorSafe(mat, "_BioRimColor", isBreakableWall ? new Color(0.40f, 1.0f, 0.94f, 1f) : new Color(0.16f, 0.90f, 0.78f, 1f));
                SetFloatSafe(mat, "_BioRimPower", isBreakableWall ? 1.9f : 2.8f);
                SetFloatSafe(mat, "_BioRimIntensity", isBreakableWall ? 1.65f : 0.56f);
                SetFloatSafe(mat, "_BioVeinIntensity", isBreakableWall ? 1.25f : 0.38f);
                SetFloatSafe(mat, "_BioPulseSpeed", isBreakableWall ? 2.1f : 1.15f);
                SetFloatSafe(mat, "_DepthRefY", depthRefY);
                SetFloatSafe(mat, "_DepthFadeDistance", Mathf.Max(40f, labHeight));
                SetColorSafe(mat, "_DeepTintColor", new Color(0.06f, 0.20f, 0.23f, 1f));
                SetFloatSafe(mat, "_DepthTintStrength", isBreakableWall ? 0.12f : 0.40f);
            }
            else
            {
                // Graceful URP Lit / Standard fallback
                var baseColor = isBreakableWall
                    ? new Color(0.28f, 0.74f, 0.80f, 1f)
                    : new Color(0.16f, 0.28f, 0.28f, 1f);
                SetColorSafe(mat, "_BaseColor", baseColor);
                SetColorSafe(mat, "_Color", baseColor);
                SetTexSafe(mat, "_BaseMap", baseDiff);
                SetTexSafe(mat, "_MainTex", baseDiff);
                SetTexSafe(mat, "_BumpMap", baseNor);
                SetFloatSafe(mat, "_BumpScale", isBreakableWall ? 1.25f : 1.15f);
                SetFloatSafe(mat, "_Smoothness", isBreakableWall ? 0.68f : 0.42f);
                SetFloatSafe(mat, "_Metallic", isBreakableWall ? 0.14f : 0.06f);
                SetFloatSafe(mat, "_Glossiness", isBreakableWall ? 0.68f : 0.42f);
                if (baseNor != null && mat.HasProperty("_BumpMap"))
                    mat.EnableKeyword("_NORMALMAP");
                var em = isBreakableWall ? new Color(0.26f, 1.15f, 1.25f, 1f) : new Color(0.015f, 0.08f, 0.08f, 1f);
                SetColorSafe(mat, "_EmissionColor", em);
                if (mat.HasProperty("_EmissionColor")) mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", new Vector2(0.35f, 0.35f));
            }

            return mat;
        }

        private static void SetColorSafe(Material mat, string prop, Color val)
        {
            if (mat != null && mat.HasProperty(prop)) mat.SetColor(prop, val);
        }

        private static void SetFloatSafe(Material mat, string prop, float val)
        {
            if (mat != null && mat.HasProperty(prop)) mat.SetFloat(prop, val);
        }

        private static void SetTexSafe(Material mat, string prop, Texture tex)
        {
            if (mat != null && tex != null && mat.HasProperty(prop)) mat.SetTexture(prop, tex);
        }

        // ------------------------------------------------------------------ Upgrade Existing Rock Surfaces
        private static void UpgradeStructuralRockMaterials(
            Transform lab,
            VaelMoraWorld w,
            KitCache kit,
            int H,
            float cs)
        {
            var mid = lab.Find("Midground_Playable_BoxColliders");
            if (mid != null && kit.RockMaterial != null)
            {
                var mpb = new MaterialPropertyBlock();
                for (int i = 0; i < mid.childCount; i++)
                {
                    var child = mid.GetChild(i);
                    if (!child.name.StartsWith("Rock_r", StringComparison.Ordinal)) continue;

                    // Visual-only swap: BoxCollider is untouched
                    var mr = child.GetComponent<MeshRenderer>();
                    if (mr == null) continue;
                    mr.sharedMaterial = kit.RockMaterial;

                    float depth01 = Mathf.Clamp01((-child.localPosition.y) / (H * cs));
                    float shade = Mathf.Lerp(1.12f, 0.62f, depth01);
                    VaelMoraTerrainSculptRules.ComputeAbyssRockWeights(
                        child.localPosition.x, child.localPosition.y, child.localPosition.z,
                        out float wStone, out float wCoral, out float wSed, out float wBio);

                    var tint = new Color(
                        (0.16f * wStone + 0.24f * wCoral + 0.20f * wSed + 0.12f * wBio) * shade * 1.45f,
                        (0.28f * wStone + 0.36f * wCoral + 0.28f * wSed + 0.42f * wBio) * shade * 1.45f,
                        (0.30f * wStone + 0.34f * wCoral + 0.26f * wSed + 0.38f * wBio) * shade * 1.45f,
                        1f);

                    mpb.Clear();
                    mpb.SetColor("_BaseColor", tint);
                    mpb.SetColor("_Color", tint);
                    mr.SetPropertyBlock(mpb);
                }
            }

            // Breakable crystal wall pieces: remain visible with bright teal-cyan shader so piece-by-piece break works cleanly
            if (w.AbyssWallPieces != null && kit.BreakableWallMaterial != null)
            {
                for (int i = 0; i < w.AbyssWallPieces.Count; i++)
                {
                    var piece = w.AbyssWallPieces[i];
                    if (piece == null) continue;
                    var mr = piece.GetComponent<MeshRenderer>();
                    if (mr != null)
                    {
                        mr.enabled = true;
                        mr.sharedMaterial = kit.BreakableWallMaterial;
                    }
                }
            }

            // Subtle bioluminescent fog mask tint over secret pocket
            var fog = lab.Find("Foreground_NoCollision/SecretPocket_FogMask");
            if (fog != null)
            {
                var mr = fog.GetComponent<MeshRenderer>();
                if (mr != null && kit.RockMaterial != null)
                {
                    var fogMat = new Material(kit.RockMaterial) { name = "VM_AbyssSecretFogAAA" };
                    SetColorSafe(fogMat, "_BaseColor", new Color(0.08f, 0.22f, 0.24f, 1f));
                    SetColorSafe(fogMat, "_Color", new Color(0.08f, 0.22f, 0.24f, 1f));
                    SetFloatSafe(fogMat, "_CausticsIntensity", 0.14f);
                    SetFloatSafe(fogMat, "_BioRimIntensity", 0.18f);
                    SetFloatSafe(fogMat, "_BioVeinIntensity", 0.08f);
                    mr.sharedMaterial = fogMat;
                }
            }
        }

        // ------------------------------------------------------------------ Modular 4x4m Labyrinth Architecture
        private static void BuildModularArchitecture(
            Transform floorGroup,
            Transform wallGroup,
            Transform archGroup,
            int W,
            int H,
            float cs,
            KitCache kit,
            System.Random rng)
        {
            for (int r = 0; r < H; r++)
            {
                for (int c = 0; c < W; c++)
                {
                    bool solid = VaelMoraWorldBuilder.IsBuiltRock(c, r);
                    char ch = VaelMoraAbyssLabyrinth.CharAt(c, r);
                    float cx = (c + 0.5f) * cs;
                    float yTop = -r * cs;
                    float yBot = -(r + 1) * cs;
                    float yMid = (yTop + yBot) * 0.5f;

                    if (solid)
                    {
                        bool openUp = r > 0 && !VaelMoraWorldBuilder.IsBuiltRock(c, r - 1);
                        bool openDown = r < H - 1 && !VaelMoraWorldBuilder.IsBuiltRock(c, r + 1);
                        bool openLeft = c > 0 && !VaelMoraWorldBuilder.IsBuiltRock(c - 1, r);
                        bool openRight = c < W - 1 && !VaelMoraWorldBuilder.IsBuiltRock(c + 1, r);

                        // Walkable floor top: flush coral-stone slab with bronze medallion right under player feet
                        if (openUp)
                        {
                            var go = SpawnFitted(
                                IdFloorTile,
                                floorGroup,
                                "FloorTile_r" + r + "_c" + c,
                                new Vector3(cx, yTop + 0.03f, -1.6f),
                                Quaternion.Euler(0f, (rng.Next(4)) * 90f, 0f),
                                new Vector3(cs + 0.08f, 0.36f, 5.2f),
                                AnchorMode.Top,
                                uniformScale: false,
                                kit);
                            if (go != null) kit.LoadedAnyFloor = true;
                        }

                        // Ceiling underside: inverted coral stone lintel + occasional hanging vines
                        if (openDown)
                        {
                            var ceil = SpawnFitted(
                                IdFloorTile,
                                floorGroup,
                                "CeilTile_r" + r + "_c" + c,
                                new Vector3(cx, yBot - 0.03f, -1.5f),
                                Quaternion.Euler(180f, (rng.Next(4)) * 90f, 0f),
                                new Vector3(cs + 0.08f, 0.34f, 5.0f),
                                AnchorMode.Top,
                                uniformScale: false,
                                kit);
                            if (ceil != null) kit.LoadedAnyFloor = true;

                            if (rng.NextDouble() < 0.24)
                            {
                                SpawnFitted(
                                    IdVineHanging,
                                    wallGroup,
                                    "CeilVine_r" + r + "_c" + c,
                                    new Vector3(cx + (float)(rng.NextDouble() - 0.5) * 1.8f, yBot + 0.05f, -2.8f + (float)rng.NextDouble() * 4.4f),
                                    Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f),
                                    new Vector3(1.8f, 2.2f + (float)rng.NextDouble() * 1.8f, 1.8f),
                                    AnchorMode.Top,
                                    uniformScale: true,
                                    kit);
                            }
                        }

                        // Outer reef L-corners on protruding rock corners
                        if ((openUp && openLeft) || (openUp && openRight))
                        {
                            float cornerYaw = openLeft ? 0f : 90f;
                            SpawnFitted(
                                IdWallCorner,
                                wallGroup,
                                "OuterCorner_r" + r + "_c" + c,
                                new Vector3(cx, yBot - 0.1f, -3.1f),
                                Quaternion.Euler(0f, cornerYaw, 0f),
                                new Vector3(cs + 0.12f, cs + 0.2f, cs * 0.55f),
                                AnchorMode.Bottom,
                                uniformScale: false,
                                kit);
                        }
                        continue;
                    }

                    // Open water cells: dress carved sunken temple backdrop & inner L-corners!
                    if (ch == 'B') continue; // keep boss exit opening clear for grand tunnel arch

                    bool solidUp = r > 0 && VaelMoraWorldBuilder.IsBuiltRock(c, r - 1);
                    bool solidDown = r < H - 1 && VaelMoraWorldBuilder.IsBuiltRock(c, r + 1);
                    bool solidLeft = c > 0 && VaelMoraWorldBuilder.IsBuiltRock(c - 1, r);
                    bool solidRight = c < W - 1 && VaelMoraWorldBuilder.IsBuiltRock(c + 1, r);

                    // Skip recessed wall panels on some upper-row mid-spans for dramatic parallax openings to deep ruins
                    bool isInteriorCorridorWall = solidDown || solidUp || solidLeft || solidRight;
                    bool isPocket = ch == 'S';
                    bool skipForWindow = !isPocket && !solidLeft && !solidRight && (c % 5 == 2) && (r == 3 || r == 4 || r == 8 || r == 9 || r == 13 || r == 14);

                    if ((isInteriorCorridorWall || (c % 2 == 0)) && !skipForWindow)
                    {
                        float wallZ = isPocket ? 3.5f : (skipForWindow ? 6.4f : (solidDown || solidUp ? 3.7f : 4.8f));
                        bool placeCorner = (solidDown && solidLeft) || (solidDown && solidRight) || (solidUp && solidLeft) || (solidUp && solidRight);

                        if (placeCorner)
                        {
                            float yaw = 0f;
                            if (solidDown && solidLeft) yaw = 0f;
                            else if (solidDown && solidRight) yaw = 90f;
                            else if (solidUp && solidRight) yaw = 180f;
                            else yaw = 270f;

                            var wc = SpawnFitted(
                                IdWallCorner,
                                wallGroup,
                                "InnerCorner_r" + r + "_c" + c,
                                new Vector3(cx, yBot, wallZ - 0.3f),
                                Quaternion.Euler(0f, yaw, 0f),
                                new Vector3(cs + 0.15f, cs + 0.25f, cs * 0.9f),
                                AnchorMode.Bottom,
                                uniformScale: false,
                                kit);
                            if (wc != null) kit.LoadedAnyWall = true;
                        }
                        else
                        {
                            // Keep yaw locked at 0° to avoid 0/180 checkerboard relief seams; break repetition via subtle scale/depth/UV shifts.
                            float hash = Mathf.Abs(Mathf.Sin(c * 12.9898f + r * 78.233f) * 43758.5453f);
                            float frac = hash - Mathf.Floor(hash);
                            float scaleJitterX = 1f + (frac - 0.5f) * 0.04f;
                            float scaleJitterY = 1f + ((frac * 1.73f) % 1f - 0.5f) * 0.06f;
                            float zJitter = (frac - 0.5f) * 0.08f;
                            var wt = SpawnFitted(
                                IdWallTemple,
                                wallGroup,
                                "BackWall_r" + r + "_c" + c,
                                new Vector3(cx, yBot, wallZ + zJitter),
                                Quaternion.identity,
                                new Vector3((cs + 0.18f) * scaleJitterX, (cs + 0.48f) * scaleJitterY, 1.65f),
                                AnchorMode.Bottom,
                                uniformScale: false,
                                kit);
                            if (wt != null)
                            {
                                kit.LoadedAnyWall = true;
                                ApplySubtleUvOffset(wt, frac);
                            }
                        }
                    }

                    // Recessed grotto silhouette behind parallax window openings
                    if (skipForWindow && c % 10 == 2)
                    {
                        SpawnFitted(
                            IdCaveGrotto,
                            wallGroup,
                            "WindowGrotto_r" + r + "_c" + c,
                            new Vector3(cx, yMid - 2.4f, 8.8f),
                            Quaternion.Euler(0f, (c % 2 == 0) ? 0f : 180f, 0f),
                            new Vector3(9.5f, 7.6f, 4.5f),
                            AnchorMode.Bottom,
                            uniformScale: true,
                            kit);
                    }
                }
            }

            // Key vertical/horizontal elevation transitions framed with sunken stairs
            float[] stairCoords =
            {
                // Landing at bottom of dive shaft (col 2-3, row 15)
                12f, -64f, 0f,
                // Approach down toward lower trench west opening (col 12-13, row 15)
                50f, -64f, 90f,
                // Trench center step down into secret low pocket (col 31, row 15->16)
                126f, -68f, 0f,
                // Pre-boss climb transition east floor (col 52, row 15)
                210f, -64f, 270f,
                // Pre-boss threshold stair (col 54, row 12)
                218f, -52f, 270f,
            };
            for (int i = 0; i < stairCoords.Length; i += 3)
            {
                SpawnFitted(
                    IdSunkenStairs,
                    archGroup,
                    "SunkenStairs_" + (i / 3),
                    new Vector3(stairCoords[i], stairCoords[i + 1] - 0.05f, 1.9f),
                    Quaternion.Euler(0f, stairCoords[i + 2], 0f),
                    new Vector3(4.2f, 2.1f, 3.4f),
                    AnchorMode.Bottom,
                    uniformScale: true,
                    kit,
                    trackOccupancy: true);
            }
        }

        // ------------------------------------------------------------------ Portals, Thermal Shafts, Anchor & Boss Tunnel
        private static void BuildLandmarkPortalsAndShrines(
            Transform archGroup,
            Transform narrativeGroup,
            Transform lightGroup,
            float cs,
            KitCache kit,
            System.Random rng)
        {
            // 1. Dive Entrance Shaft (col 2-3, row 2)
            SpawnArchFrame(archGroup, "Arch_DiveEntry", 12f, -12f, 1.8f, 7.6f, 6.2f, kit);
            SpawnPylonWithLight(narrativeGroup, lightGroup, "Pylon_DiveEntry_L", new Vector3(8.5f, -12f, 1.6f), 3.6f, new Color(0.28f, 0.96f, 0.86f), 2.3f, 13f, kit, 0.1f);
            SpawnPylonWithLight(narrativeGroup, lightGroup, "Pylon_DiveEntry_R", new Vector3(15.5f, -12f, 1.6f), 3.6f, new Color(0.28f, 0.96f, 0.86f), 2.3f, 13f, kit, 1.4f);

            // 2. Thermal Updraft Shafts (col 20-21 row 6-7, col 36-37 row 6-7)
            float[] thermalX = { 84f, 148f };
            for (int i = 0; i < thermalX.Length; i++)
            {
                float tx = thermalX[i];
                SpawnArchFrame(archGroup, "Arch_ThermalTop_" + i, tx, -24f, 1.6f, 7.8f, 6.2f, kit);
                SpawnArchFrame(archGroup, "Arch_ThermalBot_" + i, tx, -36f, 1.6f, 7.8f, 6.2f, kit);
                SpawnFitted(IdHydroVent, narrativeGroup, "ThermalVent_L_" + i, new Vector3(tx - 3.8f, -44f, 1.8f), Quaternion.Euler(0f, 15f + i * 28f, 0f), new Vector3(2.8f, 4.4f, 2.6f), AnchorMode.Bottom, true, kit, trackOccupancy: true);
                SpawnFitted(IdHydroVent, narrativeGroup, "ThermalVent_R_" + i, new Vector3(tx + 3.8f, -44f, 1.9f), Quaternion.Euler(0f, -22f + i * 40f, 0f), new Vector3(2.6f, 3.8f, 2.4f), AnchorMode.Bottom, true, kit, trackOccupancy: true);
                AddBiolumLight(lightGroup, "ThermalGlow_" + i, new Vector3(tx, -30f, 0.5f), new Color(0.22f, 0.95f, 0.80f), 2.2f, 14f, 1.3f, i * 2.1f);
            }

            // 3. Mid-to-low vertical drop doorways (col 12-13, col 40-41, col 44-45 at row 11-12)
            float[] dropX = { 52f, 164f, 180f };
            for (int i = 0; i < dropX.Length; i++)
            {
                SpawnArchFrame(archGroup, "Arch_Drop_" + i, dropX[i], -52f, 1.7f, 7.2f, 6.2f, kit);
            }

            // 4. Breakable Crystal Wall doorway (col 47, row 3-5 -> x = 190, y = -12..-24)
            SpawnArchFrame(archGroup, "Arch_BreakableSecretGate", 190f, -24f, 2.1f, 8.2f, 11.8f, kit);
            SpawnPylonWithLight(narrativeGroup, lightGroup, "Pylon_BreakableHint", new Vector3(183.2f, -24f, 1.7f), 3.8f, new Color(0.32f, 1.0f, 0.92f), 2.8f, 14f, kit, 0.8f);
            SpawnFitted(IdCrystalTeal, narrativeGroup, "Crystal_BreakableHint_Top", new Vector3(186.5f, -12.1f, 1.9f), Quaternion.Euler(0f, 28f, 175f), new Vector3(2.6f, 2.4f, 2.4f), AnchorMode.Bottom, true, kit, trackOccupancy: true);
            SpawnFitted(IdCrystalTeal, narrativeGroup, "Crystal_BreakableHint_Bot", new Vector3(186.6f, -24f, 1.9f), Quaternion.Euler(0f, 65f, 0f), new Vector3(2.4f, 2.4f, 2.2f), AnchorMode.Bottom, true, kit, trackOccupancy: true);

            // 5. Secret one-way down-current shaft (col 52, row 6-12 -> x = 210)
            SpawnArchFrame(archGroup, "Arch_DownCurrentTop", 210f, -28f, 1.9f, 5.2f, 5.4f, kit);
            SpawnArchFrame(archGroup, "Arch_DownCurrentBot", 210f, -52f, 1.9f, 5.2f, 5.4f, kit);
            SpawnFitted(IdVineHanging, archGroup, "Vine_DownCurrent", new Vector3(210f, -24f, 1.2f), Quaternion.identity, new Vector3(2.6f, 5.0f, 2.4f), AnchorMode.Top, true, kit, trackOccupancy: true);

            // 6. Light Anchor Hero Shrine (col 26, row 10 -> x = 106, y floor = -44)
            SpawnArchFrame(archGroup, "Arch_LightAnchorShrine", 106f, -44f, 2.2f, 8.6f, 7.2f, kit);
            SpawnFitted(IdGiantClam, narrativeGroup, "Altar_LightAnchorClam", new Vector3(106f, -44f, 2.15f), Quaternion.Euler(0f, 0f, 0f), new Vector3(3.4f, 3.3f, 3.0f), AnchorMode.Bottom, true, kit, trackOccupancy: true);
            SpawnPylonWithLight(narrativeGroup, lightGroup, "Pylon_LightAnchor_L", new Vector3(100.5f, -44f, 1.8f), 4.4f, new Color(1.0f, 0.86f, 0.48f), 2.8f, 16f, kit, 0.0f);
            SpawnPylonWithLight(narrativeGroup, lightGroup, "Pylon_LightAnchor_R", new Vector3(111.5f, -44f, 1.8f), 4.4f, new Color(1.0f, 0.86f, 0.48f), 2.8f, 16f, kit, 2.4f);
            SpawnFitted(IdAmphoraClutter, narrativeGroup, "Amphora_LightAnchor_L", new Vector3(103.2f, -44f, 1.5f), Quaternion.Euler(0f, 18f, 0f), new Vector3(2.2f, 1.3f, 2.0f), AnchorMode.Bottom, true, kit, trackOccupancy: true);
            SpawnFitted(IdAmphoraClutter, narrativeGroup, "Amphora_LightAnchor_R", new Vector3(108.8f, -44f, 1.5f), Quaternion.Euler(0f, -24f, 0f), new Vector3(2.2f, 1.3f, 2.0f), AnchorMode.Bottom, true, kit, trackOccupancy: true);

            // 7. Grand Boss Tunnel Approach (col 56..58, row 12 -> x = 224..234, y floor = -52)
            SpawnArchFrame(archGroup, "Arch_BossTunnel_0", 226f, -52f, 1.6f, 7.6f, 7.4f, kit);
            SpawnArchFrame(archGroup, "Arch_BossTunnel_1", 234f, -52f, 1.7f, 8.6f, 8.2f, kit);
            SpawnPylonWithLight(narrativeGroup, lightGroup, "Pylon_BossApproach_L", new Vector3(222.5f, -52f, 1.6f), 4.5f, new Color(0.55f, 0.45f, 1.0f), 2.9f, 16f, kit, 0.5f);
            SpawnPylonWithLight(narrativeGroup, lightGroup, "Pylon_BossApproach_R", new Vector3(231.0f, -52f, 1.6f), 4.5f, new Color(0.55f, 0.45f, 1.0f), 2.9f, 16f, kit, 2.9f);
        }

        private static void SpawnArchFrame(
            Transform parent,
            string name,
            float x,
            float floorY,
            float z,
            float targetWidth,
            float targetHeight,
            KitCache kit)
        {
            SpawnFitted(
                IdArchVault,
                parent,
                name,
                new Vector3(x, floorY - 0.08f, z),
                Quaternion.identity,
                new Vector3(targetWidth, targetHeight, 2.6f),
                AnchorMode.Bottom,
                uniformScale: false,
                kit,
                trackOccupancy: true);
        }

        // ------------------------------------------------------------------ Narrative & Environmental Zones
        private static void BuildNarrativeZones(
            Transform group,
            Transform lightGroup,
            int W,
            int H,
            float cs,
            KitCache kit,
            System.Random rng)
        {
            // Secret Top Pocket (col 48..52, row 2..5, chest at (50,5) -> (202, -22), floor at y = -24)
            SpawnFitted(IdGiantClam, group, "Clam_SecretPocket", new Vector3(202f, -24f, 2.25f), Quaternion.identity, new Vector3(3.1f, 3.0f, 2.8f), AnchorMode.Bottom, true, kit, trackOccupancy: true);
            SpawnFitted(IdAmphoraClutter, group, "Amphora_SecretPocket_L", new Vector3(198f, -24f, 1.6f), Quaternion.Euler(0f, 25f, 0f), new Vector3(2.3f, 1.4f, 2.0f), AnchorMode.Bottom, true, kit, trackOccupancy: true);
            SpawnFitted(IdAmphoraClutter, group, "Amphora_SecretPocket_R", new Vector3(205.2f, -24f, 1.6f), Quaternion.Euler(0f, -35f, 0f), new Vector3(2.3f, 1.4f, 2.0f), AnchorMode.Bottom, true, kit, trackOccupancy: true);
            SpawnFitted(IdCoralHero, group, "Coral_SecretPocket", new Vector3(208f, -24f, 2.0f), Quaternion.Euler(0f, 15f, 0f), new Vector3(3.8f, 2.4f, 2.4f), AnchorMode.Bottom, true, kit, trackOccupancy: true);
            SpawnFitted(IdCrystalTeal, group, "Crystal_SecretPocket", new Vector3(195f, -24f, 1.8f), Quaternion.Euler(0f, 40f, 0f), new Vector3(2.5f, 2.8f, 2.4f), AnchorMode.Bottom, true, kit, trackOccupancy: true);
            AddBiolumLight(lightGroup, "SecretPocket_PearlGlow", new Vector3(202f, -20.5f, 0.8f), new Color(0.42f, 1.0f, 0.88f), 2.8f, 16f, 1.2f, 1.9f);

            // Mid-left Ruins Chest Vignette (col 7, row 10 -> (30, -42), floor at y = -44)
            SpawnFitted(IdGiantClam, group, "Clam_RuinsChest", new Vector3(30f, -44f, 1.9f), Quaternion.Euler(0f, 12f, 0f), new Vector3(2.8f, 2.7f, 2.5f), AnchorMode.Bottom, true, kit, trackOccupancy: true);
            SpawnFitted(IdAmphoraClutter, group, "Amphora_RuinsChest", new Vector3(34f, -44f, 1.6f), Quaternion.Euler(0f, -18f, 0f), new Vector3(2.2f, 1.3f, 2.0f), AnchorMode.Bottom, true, kit, trackOccupancy: true);

            // Low Trench Chest Vignette (col 31, row 18 -> (126, -74), floor at y = -76)
            SpawnFitted(IdGiantClam, group, "Clam_LowTrenchChest", new Vector3(126f, -76f, 2.25f), Quaternion.identity, new Vector3(3.2f, 3.0f, 2.8f), AnchorMode.Bottom, true, kit, trackOccupancy: true);
            SpawnPylonWithLight(group, lightGroup, "Pylon_LowTrench_L", new Vector3(119f, -76f, 1.7f), 4.0f, new Color(0.24f, 0.94f, 0.88f), 2.5f, 14f, kit, 1.1f);
            SpawnPylonWithLight(group, lightGroup, "Pylon_LowTrench_R", new Vector3(133f, -76f, 1.7f), 4.0f, new Color(0.24f, 0.94f, 0.88f), 2.5f, 14f, kit, 3.4f);
            SpawnFitted(IdAmphoraClutter, group, "Amphora_LowTrench", new Vector3(122.5f, -76f, 1.5f), Quaternion.Euler(0f, 20f, 0f), new Vector3(2.2f, 1.3f, 2.0f), AnchorMode.Bottom, true, kit, trackOccupancy: true);

            // Pre-Boss Chest Vignette (col 53, row 15 -> (214, -62), floor at y = -64)
            SpawnFitted(IdGiantClam, group, "Clam_PreBossChest", new Vector3(214f, -64f, 1.9f), Quaternion.Euler(0f, -15f, 0f), new Vector3(2.8f, 2.7f, 2.5f), AnchorMode.Bottom, true, kit, trackOccupancy: true);
            SpawnFitted(IdAmphoraClutter, group, "Amphora_PreBossChest", new Vector3(217.6f, -64f, 1.6f), Quaternion.Euler(0f, 30f, 0f), new Vector3(2.2f, 1.3f, 2.0f), AnchorMode.Bottom, true, kit, trackOccupancy: true);

            // Hero Shipwreck Ribs & Anchors in the Low Trench (row 15 floor y = -64)
            float[] wreckX = { 34f, 94f, 152f, 194f };
            for (int i = 0; i < wreckX.Length; i++)
            {
                SpawnFitted(
                    IdShipwreck,
                    group,
                    "Shipwreck_Trench_" + i,
                    new Vector3(wreckX[i], -64f, 1.9f + (i % 2) * 0.4f),
                    Quaternion.Euler(0f, i % 2 == 0 ? 12f : -16f, 0f),
                    new Vector3(5.6f, 4.2f, 3.2f),
                    AnchorMode.Bottom,
                    uniformScale: true,
                    kit,
                    trackOccupancy: true);
            }

            // Hydrothermal Vents & Teal Crystal Clusters along Lower Trench Floor (y = -64)
            float[] ventX = { 22f, 64f, 110f, 138f, 174f };
            for (int i = 0; i < ventX.Length; i++)
            {
                SpawnFitted(
                    IdHydroVent,
                    group,
                    "HydroVent_Trench_" + i,
                    new Vector3(ventX[i], -64f, 2.0f),
                    Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f),
                    new Vector3(2.7f, 4.1f + (i % 2) * 0.7f, 2.5f),
                    AnchorMode.Bottom,
                    uniformScale: true,
                    kit,
                    trackOccupancy: true);
                SpawnFitted(
                    IdCrystalTeal,
                    group,
                    "Crystal_Trench_" + i,
                    new Vector3(ventX[i] + 4.5f, -64f, 2.1f),
                    Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f),
                    new Vector3(2.2f, 2.6f, 2.2f),
                    AnchorMode.Bottom,
                    uniformScale: true,
                    kit,
                    trackOccupancy: true);
            }

            // Organic corridor floor dressing (coral reefs, kelp columns, mossy boulders, amphora vignettes)
            for (int r = 1; r < H - 1; r++)
            {
                for (int c = 2; c < W - 2; c++)
                {
                    if (VaelMoraWorldBuilder.IsBuiltRock(c, r)) continue;
                    if (!VaelMoraWorldBuilder.IsBuiltRock(c, r + 1)) continue;
                    char ch = VaelMoraAbyssLabyrinth.CharAt(c, r);
                    if (ch == 'S' || ch == 'A' || ch == 'C' || ch == 'B' || ch == 'W') continue;

                    double roll = rng.NextDouble();
                    float x = (c + 0.5f) * cs + (float)(rng.NextDouble() - 0.5) * 1.6f;
                    float floorY = -(r + 1) * cs;

                    if (roll < 0.22)
                    {
                        var pos = new Vector3(x, floorY, 1.85f);
                        if (IsTooCloseToOccupied(kit.OccupiedLabyrinthProps, pos, MinCorridorPropSpacing)) continue;
                        SpawnFitted(
                            IdCoralHero,
                            group,
                            "Coral_Floor_r" + r + "_c" + c,
                            pos,
                            Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f),
                            new Vector3(3.4f, 2.2f, 2.2f) * (0.8f + (float)rng.NextDouble() * 0.45f),
                            AnchorMode.Bottom,
                            uniformScale: true,
                            kit,
                            trackOccupancy: true);
                    }
                    else if (roll < 0.36)
                    {
                        var pos = new Vector3(x, floorY, 2.25f);
                        if (IsTooCloseToOccupied(kit.OccupiedLabyrinthProps, pos, MinCorridorPropSpacing)) continue;
                        SpawnFitted(
                            IdKelpColumn,
                            group,
                            "Kelp_Floor_r" + r + "_c" + c,
                            pos,
                            Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f),
                            new Vector3(2.4f, 4.8f, 2.4f) * (0.78f + (float)rng.NextDouble() * 0.45f),
                            AnchorMode.Bottom,
                            uniformScale: true,
                            kit,
                            trackOccupancy: true);
                    }
                    else if (roll < 0.46)
                    {
                        var pos = new Vector3(x, floorY, 1.65f);
                        if (IsTooCloseToOccupied(kit.OccupiedLabyrinthProps, pos, MinCorridorPropSpacing)) continue;
                        SpawnFitted(
                            IdAmphoraClutter,
                            group,
                            "Amphora_Floor_r" + r + "_c" + c,
                            pos,
                            Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f),
                            new Vector3(2.1f, 1.25f, 1.9f),
                            AnchorMode.Bottom,
                            uniformScale: true,
                            kit,
                            trackOccupancy: true);
                    }
                    else if (roll < 0.54)
                    {
                        var pos = new Vector3(x, floorY - 0.12f, 2.15f);
                        if (IsTooCloseToOccupied(kit.OccupiedLabyrinthProps, pos, MinCorridorPropSpacing)) continue;
                        SpawnFitted(
                            IdRockMoss,
                            group,
                            "MossRock_Floor_r" + r + "_c" + c,
                            pos,
                            Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f),
                            new Vector3(2.8f, 1.8f, 2.4f),
                            AnchorMode.Bottom,
                            uniformScale: true,
                            kit,
                            trackOccupancy: true);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ Foreground Parallax Reef (Replaces Ugly Spheres!)
        private static void BuildForegroundParallaxReef(
            Transform fgGroup,
            int W,
            int H,
            float cs,
            KitCache kit,
            System.Random rng)
        {
            float maxW = W * cs;
            float maxH = H * cs;

            // Bottom parallax framing silhouettes (below walkable edge, framing camera beautifully)
            for (int i = 0; i < 22; i++)
            {
                float x = Mathf.Lerp(4f, maxW - 4f, i / 21f) + (float)(rng.NextDouble() - 0.5) * 4f;
                float z = -4.2f - (float)rng.NextDouble() * 1.4f;
                float scale = 0.85f + (float)rng.NextDouble() * 0.55f;

                int pick = i % 3;
                if (pick == 0)
                {
                    var kelp = SpawnFitted(
                        IdKelpColumn,
                        fgGroup,
                        "FG_Kelp_" + i,
                        new Vector3(x, -maxH - 1.2f, z),
                        Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f),
                        new Vector3(2.8f, 6.2f, 2.8f) * scale,
                        AnchorMode.Bottom,
                        uniformScale: true,
                        kit);
                    if (kelp != null) kit.LoadedAnyForeground = true;
                }
                else if (pick == 1)
                {
                    var coral = SpawnFitted(
                        IdCoralHero,
                        fgGroup,
                        "FG_Coral_" + i,
                        new Vector3(x, -maxH - 0.8f, z),
                        Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f),
                        new Vector3(4.4f, 2.8f, 2.8f) * scale,
                        AnchorMode.Bottom,
                        uniformScale: true,
                        kit);
                    if (coral != null) kit.LoadedAnyForeground = true;
                }
                else
                {
                    var clutter = SpawnFitted(
                        IdAmphoraClutter,
                        fgGroup,
                        "FG_Amphora_" + i,
                        new Vector3(x, -maxH - 0.2f, z + 0.3f),
                        Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f),
                        new Vector3(2.6f, 1.55f, 2.3f) * scale,
                        AnchorMode.Bottom,
                        uniformScale: true,
                        kit);
                    if (clutter != null) kit.LoadedAnyForeground = true;
                }
            }

            // Upper parallax edge framing (hanging kelp/coral silhouettes along ceiling rim)
            for (int i = 0; i < 14; i++)
            {
                float x = Mathf.Lerp(10f, maxW - 10f, i / 13f) + (float)(rng.NextDouble() - 0.5) * 5f;
                float z = -4.1f - (float)rng.NextDouble() * 1.2f;
                var topCoral = SpawnFitted(
                    i % 2 == 0 ? IdCoralHero : IdVineHanging,
                    fgGroup,
                    "FG_TopFrame_" + i,
                    new Vector3(x, 0.4f, z),
                    Quaternion.Euler(i % 2 == 0 ? 180f : 0f, (float)rng.NextDouble() * 360f, 0f),
                    i % 2 == 0 ? new Vector3(4.2f, 2.4f, 2.6f) : new Vector3(2.8f, 4.2f, 2.4f),
                    i % 2 == 0 ? AnchorMode.Bottom : AnchorMode.Top,
                    uniformScale: true,
                    kit);
                if (topCoral != null) kit.LoadedAnyForeground = true;
            }
        }

        // ------------------------------------------------------------------ Deep Sunken Temple Parallax (Replaces Plain Cylinders!)
        private static void BuildBackgroundTempleParallax(
            Transform bgGroup,
            int W,
            int H,
            float cs,
            KitCache kit,
            System.Random rng)
        {
            float maxW = W * cs;
            float maxH = H * cs;

            // Towering sunken temple ruins silhouetted in deep emerald-teal fog
            for (int i = 0; i < 16; i++)
            {
                float x = Mathf.Lerp(8f, maxW + 12f, i / 15f) + (float)(rng.NextDouble() - 0.5) * 8f;
                float z = 16f + (float)rng.NextDouble() * 18f;
                float scale = 3.2f + (float)rng.NextDouble() * 1.8f;

                string id;
                Vector3 size;
                if (i % 4 == 0)
                {
                    id = IdAncientRotunda;
                    size = new Vector3(12f, 16f, 12f) * (scale * 0.35f);
                }
                else if (i % 4 == 1)
                {
                    id = IdArchVault;
                    size = new Vector3(4.4f, 4.8f, 2.0f) * scale;
                }
                else if (i % 4 == 2)
                {
                    id = IdWallTemple;
                    size = new Vector3(4.0f, 4.5f, 1.6f) * scale;
                }
                else
                {
                    id = IdCaveGrotto;
                    size = new Vector3(9.0f, 7.5f, 5.0f) * (scale * 0.52f);
                }

                var ruin = SpawnFitted(
                    id,
                    bgGroup,
                    "BG_TempleRuin_" + i,
                    new Vector3(x, -maxH * 0.92f + (float)rng.NextDouble() * 10f, z),
                    Quaternion.Euler(0f, ((float)rng.NextDouble() - 0.5f) * 32f, 0f),
                    size,
                    AnchorMode.Bottom,
                    uniformScale: true,
                    kit);

                if (ruin != null)
                {
                    kit.LoadedAnyBackground = true;
                    foreach (var r in ruin.GetComponentsInChildren<Renderer>(true))
                    {
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        r.receiveShadows = false;
                    }
                }
            }
        }

        // ------------------------------------------------------------------ Hide Ugly Primitives Safely
        private static void HideSupersededPrimitives(Transform lab, KitCache kit)
        {
            if (kit.LoadedAnyForeground)
            {
                var fg = lab.Find("Foreground_NoCollision");
                if (fg != null)
                {
                    for (int i = 0; i < fg.childCount; i++)
                    {
                        var child = fg.GetChild(i);
                        if (child.name.StartsWith("FG_Rock_", StringComparison.Ordinal))
                        {
                            DisableRenderersOnly(child.gameObject);
                        }
                    }
                }
            }

            if (kit.LoadedAnyBackground)
            {
                var bg = lab.Find("Background_DeepRuins");
                if (bg != null)
                {
                    for (int i = 0; i < bg.childCount; i++)
                    {
                        var child = bg.GetChild(i);
                        if (child.name.Contains("fundo_ruinas"))
                        {
                            DisableRenderersOnly(child.gameObject);
                        }
                    }
                }
            }

            // Hide harsh flat neon rim strips only when carved Drive stonework successfully loaded
            if (kit.LoadedAnyFloor && kit.LoadedAnyWall)
            {
                var rimFloor = lab.Find("Rock_RimEdges_Floor");
                if (rimFloor != null) DisableRenderersOnly(rimFloor.gameObject);
                var rimSides = lab.Find("Rock_RimEdges_Sides");
                if (rimSides != null) DisableRenderersOnly(rimSides.gameObject);
            }
        }

        private static void DisableRenderersOnly(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                r.enabled = false;
        }

        // ------------------------------------------------------------------ Boss Chamber (21_Camara_Boss_SlimeCosmico)
        private static void BuildBossChamberSanctuary(
            Transform bossRoot,
            KitCache kit,
            System.Random rng)
        {
            if (bossRoot.Find(BossRootObjectName) != null) return;

            var bRoot = new GameObject(BossRootObjectName).transform;
            bRoot.SetParent(bossRoot, false);

            var lightGroup = CreateGroup(bRoot, "BossChamber_BiolumLights");

            float fl = GlobKingFight.FloorY; // -11f
            float ce = GlobKingFight.CeilY;  // +13f
            float minX = GlobKingFight.MinX; // -21f
            float maxX = GlobKingFight.MaxX; // +23f

            // West entrance tunnel framed with monumental flooded vaults (tunnel spans x = -28..-21)
            SpawnArchFrame(bRoot, "Boss_TunnelArch_Outer", -27.5f, -4.5f, 1.4f, 8.2f, 9.2f, kit);
            SpawnArchFrame(bRoot, "Boss_TunnelArch_Inner", -21.2f, -4.5f, 1.5f, 8.8f, 9.6f, kit);

            // Floor coral pavers along perimeter (flush to fl = -11f, clear of combat center volume!)
            for (float x = minX + 2f; x <= maxX - 2f; x += 4f)
            {
                SpawnFitted(IdFloorTile, bRoot, "Boss_FloorTile_Back_" + Mathf.RoundToInt(x),
                    new Vector3(x, fl + 0.04f, 2.8f), Quaternion.Euler(0f, ((int)x & 3) * 90f, 0f),
                    new Vector3(4.08f, 0.36f, 4.4f), AnchorMode.Top, false, kit);
                SpawnFitted(IdFloorTile, bRoot, "Boss_FloorTile_Front_" + Mathf.RoundToInt(x),
                    new Vector3(x, fl + 0.04f, -3.4f), Quaternion.Euler(0f, (((int)x + 1) & 3) * 90f, 0f),
                    new Vector3(4.08f, 0.36f, 3.6f), AnchorMode.Top, false, kit);
            }

            // Ceiling stone rim & hanging vines (flush to ce = +13f)
            for (float x = minX + 2f; x <= maxX - 2f; x += 4f)
            {
                SpawnFitted(IdFloorTile, bRoot, "Boss_CeilTile_" + Mathf.RoundToInt(x),
                    new Vector3(x, ce - 0.04f, 2.6f), Quaternion.Euler(180f, ((int)x & 3) * 90f, 0f),
                    new Vector3(4.08f, 0.34f, 4.2f), AnchorMode.Top, false, kit);
                if (rng.NextDouble() < 0.35)
                {
                    SpawnFitted(IdVineHanging, bRoot, "Boss_CeilVine_" + Mathf.RoundToInt(x),
                        new Vector3(x, ce - 0.1f, 3.4f), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f),
                        new Vector3(2.4f, 3.2f + (float)rng.NextDouble() * 2.0f, 2.2f), AnchorMode.Top, true, kit);
                }
            }

            // Perimeter walls framing West/East edges and far back corner bays (keeping central silhouette clean!)
            float backWallZ = 4.6f;
            for (float y = fl; y <= ce - 4f; y += 4.5f)
            {
                if (y < 4f && y > -6f) continue; // leave west entrance tunnel mouth unobstructed
                SpawnFitted(IdWallTemple, bRoot, "Boss_WestWall_" + Mathf.RoundToInt(y),
                    new Vector3(minX - 0.4f, y, backWallZ - 0.8f), Quaternion.Euler(0f, 90f, 0f),
                    new Vector3(4.2f, 4.6f, 1.7f), AnchorMode.Bottom, false, kit);
            }
            for (float y = fl; y <= ce - 4f; y += 4.5f)
            {
                SpawnFitted(IdWallTemple, bRoot, "Boss_EastWall_" + Mathf.RoundToInt(y),
                    new Vector3(maxX + 0.2f, y, backWallZ - 0.8f), Quaternion.Euler(0f, -90f, 0f),
                    new Vector3(4.2f, 4.6f, 1.7f), AnchorMode.Bottom, false, kit);
            }

            // 4 reef corners anchoring the Boss Chamber rectangle
            SpawnFitted(IdWallCorner, bRoot, "Boss_Corner_SW", new Vector3(minX + 1.0f, fl, backWallZ - 0.6f), Quaternion.Euler(0f, 0f, 0f), new Vector3(4.5f, 4.9f, 4.5f), AnchorMode.Bottom, false, kit);
            SpawnFitted(IdWallCorner, bRoot, "Boss_Corner_SE", new Vector3(maxX - 1.0f, fl, backWallZ - 0.6f), Quaternion.Euler(0f, 90f, 0f), new Vector3(4.5f, 4.9f, 4.5f), AnchorMode.Bottom, false, kit);
            SpawnFitted(IdWallCorner, bRoot, "Boss_Corner_NW", new Vector3(minX + 1.0f, ce - 4.8f, backWallZ - 0.6f), Quaternion.Euler(0f, 270f, 0f), new Vector3(4.5f, 4.9f, 4.5f), AnchorMode.Bottom, false, kit);
            SpawnFitted(IdWallCorner, bRoot, "Boss_Corner_NE", new Vector3(maxX - 1.0f, ce - 4.8f, backWallZ - 0.6f), Quaternion.Euler(0f, 180f, 0f), new Vector3(4.5f, 4.9f, 4.5f), AnchorMode.Bottom, false, kit);

            // Wave 4 boss arena hero backdrops (strictly behind props at z in [2.9, 3.4] and in front of GlobMidZ = 12.0f)
            SpawnFitted(
                IdGlobAbyssDomeFrame,
                bRoot,
                "Boss_AbyssDomeFrame",
                new Vector3((minX + maxX) * 0.5f, fl, 9.0f),
                Quaternion.identity,
                new Vector3(maxX - minX - 2f, ce - fl - 0.5f, 4.8f),
                AnchorMode.Bottom,
                uniformScale: false,
                kit);
            SpawnFitted(
                IdGlobThroneSanctum,
                bRoot,
                "Boss_ThroneSanctum",
                new Vector3(GlobKingFight.HomeX, fl, 6.2f),
                Quaternion.Euler(0f, 180f, 0f),
                new Vector3(11.0f, 9.6f, 3.0f),
                AnchorMode.Bottom,
                uniformScale: false,
                kit);

            // 4 Bioluminescent aq_abyssal_hydro_pylon beacons grounded along perimeter (zero floating!)
            Vector3[] pylonPos =
            {
                new Vector3(minX + 2.0f, fl, 3.1f), // -19.0f
                new Vector3(-6.6f, fl, 3.4f),
                new Vector3(8.6f, fl, 3.4f),
                new Vector3(maxX - 2.0f, fl, 3.1f)  // +21.0f
            };
            Color[] pylonColors =
            {
                new Color(0.24f, 0.96f, 0.88f),
                new Color(0.58f, 0.42f, 1.00f),
                new Color(0.58f, 0.42f, 1.00f),
                new Color(0.24f, 0.96f, 0.88f)
            };
            for (int i = 0; i < pylonPos.Length; i++)
            {
                SpawnPylonWithLight(bRoot, lightGroup, "Boss_HydroPylon_" + i, pylonPos[i], 4.8f, pylonColors[i], 3.0f, 20f, kit, i * 1.55f);
            }

            // Corner hydrothermal vents
            SpawnFitted(IdHydroVent, bRoot, "Boss_Vent_W", new Vector3(minX + 5.1f, fl, 3.3f), Quaternion.Euler(0f, 20f, 0f), new Vector3(3.0f, 4.6f, 2.7f), AnchorMode.Bottom, true, kit);
            SpawnFitted(IdHydroVent, bRoot, "Boss_Vent_E", new Vector3(maxX - 5.1f, fl, 3.3f), Quaternion.Euler(0f, -25f, 0f), new Vector3(3.0f, 4.6f, 2.7f), AnchorMode.Bottom, true, kit);

            // Flanking giant clam pearl altars, corals, kelp, shipwreck & amphoras on outer perimeter
            SpawnFitted(IdGiantClam, bRoot, "Boss_ClamAltar_W", new Vector3(-12.8f, fl, 3.0f), Quaternion.Euler(0f, 22f, 0f), new Vector3(3.2f, 3.1f, 2.9f), AnchorMode.Bottom, true, kit);
            SpawnFitted(IdGiantClam, bRoot, "Boss_ClamAltar_E", new Vector3(14.8f, fl, 3.0f), Quaternion.Euler(0f, -22f, 0f), new Vector3(3.2f, 3.1f, 2.9f), AnchorMode.Bottom, true, kit);
            SpawnFitted(IdShipwreck, bRoot, "Boss_Shipwreck_W", new Vector3(-17.0f, fl, -3.5f), Quaternion.Euler(0f, 18f, 0f), new Vector3(4.8f, 3.6f, 2.8f), AnchorMode.Bottom, true, kit);
            SpawnFitted(IdCoralHero, bRoot, "Boss_Coral_FG_W", new Vector3(-12.0f, fl, -3.8f), Quaternion.Euler(0f, 35f, 0f), new Vector3(4.2f, 2.6f, 2.6f), AnchorMode.Bottom, true, kit);
            SpawnFitted(IdCoralHero, bRoot, "Boss_Coral_FG_E", new Vector3(14.0f, fl, -3.8f), Quaternion.Euler(0f, -40f, 0f), new Vector3(4.2f, 2.6f, 2.6f), AnchorMode.Bottom, true, kit);
            SpawnFitted(IdKelpColumn, bRoot, "Boss_Kelp_W", new Vector3(-20.4f, fl, -3.6f), Quaternion.Euler(0f, 12f, 0f), new Vector3(2.8f, 6.0f, 2.8f), AnchorMode.Bottom, true, kit);
            SpawnFitted(IdKelpColumn, bRoot, "Boss_Kelp_E", new Vector3(21.4f, fl, -3.6f), Quaternion.Euler(0f, -15f, 0f), new Vector3(2.8f, 6.0f, 2.8f), AnchorMode.Bottom, true, kit);
            SpawnFitted(IdAmphoraClutter, bRoot, "Boss_Amphora_W", new Vector3(-9.7f, fl, 2.9f), Quaternion.Euler(0f, 15f, 0f), new Vector3(2.3f, 1.35f, 2.1f), AnchorMode.Bottom, true, kit);
            SpawnFitted(IdAmphoraClutter, bRoot, "Boss_Amphora_E", new Vector3(11.7f, fl, 2.9f), Quaternion.Euler(0f, -20f, 0f), new Vector3(2.3f, 1.35f, 2.1f), AnchorMode.Bottom, true, kit);
            SpawnFitted(IdCrystalTeal, bRoot, "Boss_Crystal_W", new Vector3(-8.6f, fl, -3.6f), Quaternion.Euler(0f, 25f, 0f), new Vector3(2.6f, 3.2f, 2.5f), AnchorMode.Bottom, true, kit);
            SpawnFitted(IdCrystalTeal, bRoot, "Boss_Crystal_E", new Vector3(10.6f, fl, -3.6f), Quaternion.Euler(0f, -30f, 0f), new Vector3(2.6f, 3.2f, 2.5f), AnchorMode.Bottom, true, kit);

            // Soft violet cosmic bounce lights framing the upper Boss Chamber sanctuary
            AddBiolumLight(lightGroup, "Boss_VioletBounce_W", new Vector3(-14f, 6.5f, -4f), new Color(0.56f, 0.36f, 1.0f), 2.6f, 28f, 0.9f, 0.7f);
            AddBiolumLight(lightGroup, "Boss_VioletBounce_E", new Vector3(14f, 6.5f, -4f), new Color(0.28f, 0.88f, 0.96f), 2.6f, 28f, 0.9f, 3.1f);
        }

        // ------------------------------------------------------------------ Spawn & Safe Non-Colliding Helpers
        private static void SpawnPylonWithLight(
            Transform propParent,
            Transform lightParent,
            string name,
            Vector3 floorPos,
            float height,
            Color lightColor,
            float intensity,
            float range,
            KitCache kit,
            float phase)
        {
            SpawnFitted(
                IdHydroPylon,
                propParent,
                name,
                floorPos - new Vector3(0f, 0.06f, 0f),
                Quaternion.identity,
                new Vector3(height * 0.52f, height, height * 0.52f),
                AnchorMode.Bottom,
                uniformScale: true,
                kit,
                trackOccupancy: true);

            AddBiolumLight(
                lightParent,
                name + "_Light",
                floorPos + new Vector3(0f, height * 0.76f, -0.9f),
                lightColor,
                intensity,
                range,
                1.35f,
                phase);
        }

        private static bool IsTooCloseToOccupied(List<Vector3> occupied, Vector3 candidate, float minDist)
        {
            float minSq = minDist * minDist;
            for (int i = 0; i < occupied.Count; i++)
            {
                if ((occupied[i] - candidate).sqrMagnitude < minSq)
                    return true;
            }
            return false;
        }

        private static void AddBiolumLight(
            Transform parent,
            string name,
            Vector3 localPos,
            Color color,
            float intensity,
            float range,
            float speed,
            float phase)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;

            var pulse = go.AddComponent<AbyssBiolumPulse>();
            pulse.TargetLight = l;
            pulse.BaseIntensity = intensity;
            pulse.Amplitude = intensity * 0.16f;
            pulse.Speed = speed;
            pulse.Phase = phase;
        }

        private static GameObject LoadPrefab(string id, KitCache kit, out string resourcePath)
        {
            if (kit.Prefabs.TryGetValue(id, out var cached))
            {
                kit.ResourcePaths.TryGetValue(id, out resourcePath);
                return cached;
            }
            resourcePath = id.StartsWith("vm_arena_", StringComparison.Ordinal)
                ? ArenaModelsResourceRoot + id
                : VaelMoraPhase2DriveAssetCatalog.GetResourcePath(id);
            var prefab = Resources.Load<GameObject>(resourcePath);
            kit.Prefabs[id] = prefab;
            kit.ResourcePaths[id] = resourcePath;
            if (prefab == null && kit.MissingLogged.Add(id))
                kit.MissingCount++;
            return prefab;
        }

        private static GameObject SpawnFitted(
            string id,
            Transform parent,
            string name,
            Vector3 targetLocalPos,
            Quaternion localRot,
            Vector3 targetSize,
            AnchorMode anchor,
            bool uniformScale,
            KitCache kit,
            bool trackOccupancy = false)
        {
            var prefab = LoadPrefab(id, kit, out string resourcePath);
            if (prefab == null) return null;

            var go = Object.Instantiate(prefab, parent, false);
            go.name = name;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            // Runtime PBR safety net: ensures Phase 2 EnvironmentKit FBXs never render white
            // if a meta/material slot is missing, unsupported, or untextured default-white.
            PlanetDiscover.Presentation.Environment.PlanetaryDriveKitDresserBase.EnsureEnvironmentKitMaterialsHaveTextures(go, resourcePath);

            // CRITICAL: Strip/disable ALL imported colliders immediately so Aquatic2DLocomotion stays razor-smooth
            StripAllColliders(go);

            // Compute unrotated local mesh bounds (cache per asset ID for speed)
            if (!kit.LocalBounds.TryGetValue(id, out var meshBounds))
            {
                if (!TryGetLocalMeshBounds(go, out meshBounds))
                {
                    meshBounds = new Bounds(Vector3.zero, Vector3.one);
                }
                kit.LocalBounds[id] = meshBounds;
            }

            Vector3 sz = meshBounds.size;
            float sx = sz.x > 0.001f ? targetSize.x / sz.x : 1f;
            float sy = sz.y > 0.001f ? targetSize.y / sz.y : 1f;
            float szScale = sz.z > 0.001f ? targetSize.z / sz.z : 1f;

            Vector3 finalScale;
            if (uniformScale)
            {
                float u = Mathf.Min(sx, Mathf.Min(sy, szScale));
                if (float.IsNaN(u) || float.IsInfinity(u) || u <= 0.001f) u = 1f;
                finalScale = Vector3.one * u;
            }
            else
            {
                finalScale = new Vector3(
                    !float.IsNaN(sx) && !float.IsInfinity(sx) && sx > 0.001f ? sx : 1f,
                    !float.IsNaN(sy) && !float.IsInfinity(sy) && sy > 0.001f ? sy : 1f,
                    !float.IsNaN(szScale) && !float.IsInfinity(szScale) && szScale > 0.001f ? szScale : 1f);
            }

            Vector3 pivotLocalOffset;
            switch (anchor)
            {
                case AnchorMode.Bottom:
                    pivotLocalOffset = new Vector3(meshBounds.center.x, meshBounds.min.y, meshBounds.center.z);
                    break;
                case AnchorMode.Top:
                    pivotLocalOffset = new Vector3(meshBounds.center.x, meshBounds.max.y, meshBounds.center.z);
                    break;
                default:
                    pivotLocalOffset = meshBounds.center;
                    break;
            }

            go.transform.localScale = finalScale;
            go.transform.localRotation = localRot;
            go.transform.localPosition = targetLocalPos - localRot * Vector3.Scale(pivotLocalOffset, finalScale);

            if (trackOccupancy)
                kit.OccupiedLabyrinthProps.Add(targetLocalPos);

            kit.SpawnedCount++;
            return go;
        }

        private static void StripAllColliders(GameObject go)
        {
            var cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                var c = cols[i];
                if (c == null) continue;
                c.enabled = false;
                if (Application.isPlaying) Object.Destroy(c);
                else Object.DestroyImmediate(c);
            }
        }

        private static void ApplySubtleUvOffset(GameObject go, float seed01)
        {
            if (go == null) return;
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return;

            float uOff = Mathf.Floor(seed01 * 4f) * 0.125f;
            float vOff = Mathf.Floor(((seed01 * 3.17f) % 1f) * 3f) * 0.08f;
            var mpb = new MaterialPropertyBlock();

            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var mat = r.sharedMaterial;
                if (mat == null) continue;

                bool hasBase = mat.HasProperty("_BaseMap");
                bool hasMain = mat.HasProperty("_MainTex");
                if (!hasBase && !hasMain) continue;

                mpb.Clear();
                r.GetPropertyBlock(mpb);
                if (hasBase)
                {
                    Vector2 sc = mat.GetTextureScale("_BaseMap");
                    Vector2 of = mat.GetTextureOffset("_BaseMap");
                    mpb.SetVector("_BaseMap_ST", new Vector4(sc.x, sc.y, of.x + uOff, of.y + vOff));
                }
                if (hasMain)
                {
                    Vector2 sc = mat.GetTextureScale("_MainTex");
                    Vector2 of = mat.GetTextureOffset("_MainTex");
                    mpb.SetVector("_MainTex_ST", new Vector4(sc.x, sc.y, of.x + uOff, of.y + vOff));
                }
                r.SetPropertyBlock(mpb);
            }
        }

        private static bool TryGetLocalMeshBounds(GameObject root, out Bounds bounds)
        {
            bounds = default;
            bool hasBounds = false;
            var rootToLocal = root.transform.worldToLocalMatrix;
            var filters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                var m = rootToLocal * mf.transform.localToWorldMatrix;
                for (int k = 0; k < 8; k++)
                {
                    var corner = new Vector3(
                        mb.center.x + ((k & 1) == 0 ? -mb.extents.x : mb.extents.x),
                        mb.center.y + ((k & 2) == 0 ? -mb.extents.y : mb.extents.y),
                        mb.center.z + ((k & 4) == 0 ? -mb.extents.z : mb.extents.z));
                    var p = m.MultiplyPoint3x4(corner);
                    if (!hasBounds)
                    {
                        bounds = new Bounds(p, Vector3.zero);
                        hasBounds = true;
                    }
                    else
                    {
                        bounds.Encapsulate(p);
                    }
                }
            }
            return hasBounds;
        }
    }
}
