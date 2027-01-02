using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.AureaNexo;
using PlanetDiscover.Presentation.Environment;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Construtor runtime AAA da expansão 5× do Cenário C de Khar-Dûn (180×74 = 288 m × 118,4 m):
    /// 1) Remove o Boss do antigo ponto curto (antiga câmara oeste vira "Salão dos Ecos" abrindo passagem ampla);
    /// 2) Revisa/remove props legados mal posicionados ou duplicados (ex.: pedestais brancos amontoados em checkpoints)
    ///    e garante PBR real em props assados restantes;
    /// 3) Gera pisos 3D de pedra detalhada (albedo + normal + tangentes + MeshCollider + degraus) para toda a
    ///    planta 180×74 contínua (aposentando os pisos legados CavC_* e EnvF1_ChaoForaDoGrid) e a nova Fenda de Magma na Cidadela Final;
    /// 4) Reposiciona os sockets do Boss, Auto-Checkpoint de entrada, Fenda de Magma, Galeria Desabando,
    ///    luzes de luta e pilares monumentais AAA dos 2 portões (Obeliscos Flutuantes de Áurea-Nexo + Pilares da Serpente);
    /// 5) Instancia todos os novos sockets (E6..E15, Generais Profundos, 4 novos Baús), visuais 3D dos inimigos
    ///    e ambientação épica AAA nas 6 zonas integrando Cidade (Áurea-Nexo), Ruínas (Vael-Mora), Forja/Bazar do Anão
    ///    (Ship/Hangar), Caverna Nativa (Khar-Dûn) e Flora Bioluminescente (Stage01Props).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KharDunCenarioCExpansionBuilder : MonoBehaviour
    {
        public const string RootName = "KharDun_CenarioC_5xExpansion";
        public const string VisualOnlyDressingRootName = "Cavern5x_EnvironmentalDressing_CavernVisualOnly";
        public const string StructuralDriveRootName = "Cavern5x_StructuralDrive_CavernVisualOnly";
        public const string StructuralCollidersRootName = "Cavern5x_StructuralColliders";
        public const string CavernFloorShaderName = "PlanetDiscover/KharDun/CavernFloorAAA";
        public const int FloorChunkCells = 24;
        public const int FloorSubCellsPerTile = 2;
        public const float FloorSubStepMeters = KharDunCenarioCGridData.TileSizeMeters / FloorSubCellsPerTile; // 0.8m
        public const float StepBevelDropMeters = 0.22f;
        public const float StepBevelOutsetMeters = 0.02f;
        public const float FloorSkirtBottomY = -4.2f;

        private static readonly string[] LegacyCavCFloorPrefixes =
        {
            "CavC_BossArena_",
            "CavC_CidadeDoKoor_",
            "CavC_Corridor_",
            "CavC_EncounterArena_",
            "CavC_MiniBossArena_",
            "CavC_ChestPocket_",
            "CavC_EntryPortal_",
            "CavC_CollapsingGallery_",
            "CavC_CavernRock_",
            "CavC_MagmaRift"
        };

        private static readonly int PropBaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropColor = Shader.PropertyToID("_Color");

        public int BuiltFloorChunkCount { get; private set; }
        public int DeactivatedLegacyFloorCount { get; private set; }
        public int SpawnedExpansionEnemyCount { get; private set; }
        public int SpawnedExpansionPropCount { get; private set; }
        public int SpawnedStructuralDriveCount { get; private set; }
        public int SpawnedStructuralColliderCount { get; private set; }
        public int DistinctDressingAssetCount { get; private set; }
        public int RetiredLegacyPropCount { get; private set; }
        public bool BossRelocatedToFarEnd { get; private set; }
        public bool UsingCavernFloorShader { get; private set; }

        private AureaNexoAssetSlotLoader _aureaLoader;
        private readonly Dictionary<string, Material> _pbrMatCache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<Material, Material> _normalizedStoneMatCache = new Dictionary<Material, Material>();
        private readonly Dictionary<Material, Material> _clampedMagmaMatCache = new Dictionary<Material, Material>();
        private readonly List<Material> _runtimeOwnedMaterials = new List<Material>();
        private static readonly Color CavernWallStoneTint = new Color(0.94f, 0.90f, 1.00f, 1f);
        private static readonly Color CavernWallAmbientFloorColor = new Color(0.15f, 0.15f, 0.24f, 1f);

        private Material TrackRuntimeMaterial(Material mat)
        {
            if (mat != null)
                _runtimeOwnedMaterials.Add(mat);
            return mat;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _runtimeOwnedMaterials.Count; i++)
            {
                var mat = _runtimeOwnedMaterials[i];
                if (mat == null) continue;
                if (Application.isPlaying) Destroy(mat);
                else DestroyImmediate(mat);
            }
            _runtimeOwnedMaterials.Clear();
            if (_cachedLanternCageEmissionMask != null)
            {
                if (Application.isPlaying) Destroy(_cachedLanternCageEmissionMask);
                else DestroyImmediate(_cachedLanternCageEmissionMask);
                _cachedLanternCageEmissionMask = null;
            }
            _clampedMagmaMatCache.Clear();
            _normalizedStoneMatCache.Clear();
            _pbrMatCache.Clear();
        }

        public static KharDunCenarioCExpansionBuilder EnsureInScene(KharDunSceneRuntimeController runtime, KharDunCenarioCGridData grid)
        {
            if (grid == null || (runtime != null && runtime.SceneKind != KharDunSceneKind.CenarioC_CidadeDoKoorEColosso))
                return null;

            var existing = FindFirstObjectByType<KharDunCenarioCExpansionBuilder>();
            if (existing != null) return existing;

            var go = new GameObject(RootName);
            var builder = go.AddComponent<KharDunCenarioCExpansionBuilder>();
            builder.Build(runtime, grid);
            return builder;
        }

        private void Build(KharDunSceneRuntimeController runtime, KharDunCenarioCGridData grid)
        {
            _aureaLoader = new AureaNexoAssetSlotLoader();

            // 1. Abre a antiga parede oeste, desativa o Boss/cristal quebrado antigo, EnvF1_ChaoForaDoGrid e revisa/repara props assados
            ClearLegacyWesternBoundaryAndOldBoss(grid);

            // 2. Constrói pisos 3D esculpidos contínuos (0.8m sub-grid) para 100% da planta 180×74 + Fenda de Magma no extremo oeste
            Material floorMat = TrackRuntimeMaterial(CreateCavernStoneFloorMaterial(out bool usedCustomFloor));
            Material bossFloorMat = TrackRuntimeMaterial(CreateBossCitadelFloorMaterial(out bool usedCustomBossFloor));
            UsingCavernFloorShader = usedCustomFloor || usedCustomBossFloor;
            Material magmaMat = TrackRuntimeMaterial(CreateMagmaRiftMaterial());
            BuildExpandedFloorChunks(grid, floorMat, bossFloorMat);
            BuildFinalMagmaRiftFloor(grid, magmaMat);
            Physics.SyncTransforms();

            // 2b. SOMENTE DEPOIS dos novos MeshColliders contínuos 180×74 prontos e sincronizados, aposenta TODOS os pisos legados CavC_* e EnvF1_ChaoForaDoGrid
            DeactivateLegacyCavCFloorMeshes();
            Physics.SyncTransforms();

            // 3. Reposiciona sockets do Boss / Checkpoint / Magma / Galeria para o EXTREMO OESTE e cria os novos sockets 5×
            Transform socketsRoot = runtime != null ? runtime.GetSocketsRoot()?.transform : null;
            if (socketsRoot == null)
            {
                var srGo = GameObject.Find("06_Gameplay_Sockets_And_Triggers") ?? new GameObject("06_Gameplay_Sockets_And_Triggers");
                socketsRoot = srGo.transform;
            }
            SyncSocketsAndSpawnExpansionEnemies(socketsRoot, grid);

            // 4. Reposiciona luzes da arena do Boss e pilares monumentais AAA dos 2 portões na Cidadela Final
            RelocateAndRebuildBossCitadelLightingAndPylons(grid);

            // 5. Ambientação épica AAA em todas as 6 zonas (Cidade do Koor, Entrada, Ruínas, Águas, Abismo & Cidadela Final)
            DressExpandedCavernGalleries(grid);

            // 6. Kit estrutural Drive (saias de desabamento, veios de cristal, colunas de estalactites, paredes/esquinas e cascata de magma)
            SpawnCavernStructuralDriveDressings(grid);

            Physics.SyncTransforms();
        }

        private void ClearLegacyWesternBoundaryAndOldBoss(KharDunCenarioCGridData grid)
        {
            // Esconde malhas assadas de parede/magma/solo externo da planta antiga 60×44 (inclusive inativas):
            // o KharDunCavernEnclosureController recria TODOS os paredões (detalhados, com tangentes e textura seamless)
            // para toda a planta 180×74, este construtor gera 100% do piso contínuo + nova Fenda de Magma no extremo oeste,
            // e aposenta todos os 13 pisos CavC_* legados em DeactivateLegacyCavCFloorMeshes() logo após Physics.SyncTransforms().
            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                var tr = allTransforms[i];
                // Nunca toca em objetos criados por este builder (checar ANTES de qualquer desativação!)
                if (tr == null || tr.IsChildOf(transform)) continue;

                string n = tr.name;
                bool wasActive = tr.gameObject.activeSelf;

                // Desativa estáticos assados de CavernRock, MagmaRift e solo externo EnvF1_ChaoForaDoGrid antigos
                if (IsLegacyNonWalkableCavCMesh(n))
                {
                    if (wasActive)
                    {
                        tr.gameObject.SetActive(false);
                        RetiredLegacyPropCount++;
                    }
                    continue;
                }

                // Oculta cristal_destino_02 legado (malha sem textura sobre o antigo ponto da fenda de magma, agora corredor)
                if (n.StartsWith("cristal_destino_02", StringComparison.OrdinalIgnoreCase)
                    && tr.GetComponentInParent<CheckpointMonolithVisual>() == null)
                {
                    if (wasActive)
                    {
                        tr.gameObject.SetActive(false);
                        RetiredLegacyPropCount++;
                    }
                    continue;
                }

                // Desativa o visual assado do Boss que estava no ponto antigo (X≈13.6, Z≈36.0)
                if (KharDunCrabRules.IsBossCrabName(n) && tr.position.x > -40f)
                {
                    if (wasActive)
                        tr.gameObject.SetActive(false);
                    continue;
                }

                // Retira props legados duplicados/errados próximos a checkpoints ou no antigo Salão dos Ecos
                if (tr.GetComponentInParent<CheckpointMonolithVisual>() == null
                    && KharDunCenarioCEpicDressingCatalog.ShouldRetireLegacyBakedProp(n, tr.position.x, tr.position.z, grid))
                {
                    // Só age na raiz do prop legado (evita contar sub-malhas)
                    if (tr.parent == null || !KharDunCenarioCEpicDressingCatalog.ShouldRetireLegacyBakedProp(tr.parent.name, tr.parent.position.x, tr.parent.position.z, grid))
                    {
                        if (wasActive)
                        {
                            tr.gameObject.SetActive(false);
                            RetiredLegacyPropCount++;
                        }
                    }
                    continue;
                }

                // Remove TODOS os blocos legados de borda (Edge_*), teto preto, fake glows, lanternas primitivas
                // e o braseiro assado sobreposto da Cidade do Koor — o KharDunCavernEnclosureController + catálogo limpo
                // substituem tudo isso sem massas pretas esticadas nem poluição visual na Cidade do Koor.
                if (IsLegacyBakedEdgeRing(n)
                    || n.Equals("EnvF1_Bordas", StringComparison.Ordinal)
                    || n.Equals("EnvF1_TetoEscuroDaCaverna", StringComparison.Ordinal)
                    || n.Equals("EnvF1_FakeGlow", StringComparison.Ordinal)
                    || n.Equals("EnvF1_GlowCristais", StringComparison.Ordinal)
                    || n.Equals("LuzAAA_Lanternas", StringComparison.Ordinal)
                    || n.Equals("EnvF1_Braseiro_CidadeDoKoor", StringComparison.Ordinal))
                {
                    if (wasActive)
                    {
                        tr.gameObject.SetActive(false);
                        RetiredLegacyPropCount++;
                    }
                    continue;
                }

                // Remove entulho/construções bugadas e props aleatórios assados da cena antiga 60×44
                // (preservando 100% de NPCs, sockets, baús, checkpoints, abrigo de Korr e portal de entrada)
                bool isLegacyRandomClutter =
                    n.StartsWith("cave_wall_", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("prop_fissured_cliff_block", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("prop_cliff_ledge_block", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("prop_stalagmite_", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("prop_basalt_columns", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("prop_crystal_cluster", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("prop_crystal_pedestal", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("prop_mine_support_arch", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("camp_supplies_khardun", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("prop_water_basin", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("BossGate0_Pylon", StringComparison.Ordinal) ||
                    n.StartsWith("BossGate1_Pylon", StringComparison.Ordinal);

                if (isLegacyRandomClutter && tr.GetComponentInParent<CheckpointMonolithVisual>() == null)
                {
                    if (wasActive)
                    {
                        tr.gameObject.SetActive(false);
                        RetiredLegacyPropCount++;
                    }
                    continue;
                }

                // Garante textura PBR em props legados assados que permaneceram ativos na cena (nunca branco liso!)
                if (tr.gameObject.activeInHierarchy)
                    RepairUntexturedLegacyKharDunPropIfNeeded(tr);
            }
        }

        private static bool IsLegacyNonWalkableCavCMesh(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return false;
            return objectName.StartsWith("CavC_CavernRock_", StringComparison.Ordinal)
                || objectName.StartsWith("CavC_MagmaRift", StringComparison.Ordinal)
                || objectName.Equals("EnvF1_ChaoForaDoGrid", StringComparison.Ordinal);
        }

        public static bool IsLegacyCavCFloorMeshName(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return false;
            if (objectName.Equals("EnvF1_ChaoForaDoGrid", StringComparison.Ordinal)) return true;
            for (int i = 0; i < LegacyCavCFloorPrefixes.Length; i++)
            {
                if (objectName.StartsWith(LegacyCavCFloorPrefixes[i], StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        private void DeactivateLegacyCavCFloorMeshes()
        {
            if (BuiltFloorChunkCount <= 0) return;

            var all = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int deactivated = 0;
            for (int i = 0; i < all.Length; i++)
            {
                var tr = all[i];
                if (tr == null || tr.IsChildOf(transform)) continue;
                if (!IsLegacyCavCFloorMeshName(tr.name)) continue;

                // Segurança extra: só desativa objetos com MeshRenderer/MeshCollider de chão/rocha (nunca containers/sockets/triggers)
                if (tr.GetComponent<MeshRenderer>() == null && tr.GetComponent<MeshCollider>() == null) continue;
                if (tr.gameObject.activeSelf)
                {
                    tr.gameObject.SetActive(false);
                    deactivated++;
                }
            }
            DeactivatedLegacyFloorCount = deactivated;
        }

        private void RepairUntexturedLegacyKharDunPropIfNeeded(Transform tr)
        {
            if (tr == null) return;
            string low = tr.name.ToLowerInvariant();
            string stem = null;
            if (low.StartsWith("cave_entrance_arch_khardun", StringComparison.Ordinal)) stem = "cave_entrance_arch_khardun";
            else if (low.StartsWith("prop_mine_support_arch", StringComparison.Ordinal)) stem = "prop_mine_support_arch";
            else if (low.StartsWith("prop_water_basin", StringComparison.Ordinal)) stem = "prop_water_basin";
            else if (low.StartsWith("camp_shelter_khardun", StringComparison.Ordinal)) stem = "camp_shelter_khardun";
            else if (low.StartsWith("camp_supplies_khardun", StringComparison.Ordinal)) stem = "camp_supplies_khardun";
            else if (low.StartsWith("prop_crystal_pedestal", StringComparison.Ordinal)) stem = "prop_crystal_pedestal";
            if (stem == null) return;

            Material pbr = null;
            var renderers = tr.GetComponentsInChildren<MeshRenderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                var mr = renderers[r];
                if (mr == null) continue;
                var mats = mr.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                bool dirty = false;
                Material[] updated = null;
                for (int m = 0; m < mats.Length; m++)
                {
                    var cur = mats[m];
                    bool missingShader = cur == null
                        || cur.shader == null
                        || cur.shader.name.Contains("Error")
                        || !cur.shader.isSupported;
                    if (!missingShader && !IsUntexturedWhiteMaterial(cur)) continue;

                    if (pbr == null)
                    {
                        pbr = stem == "prop_crystal_pedestal"
                            ? KharDunSceneRuntimeController.ResolveCrystalPedestalBasePbrMaterial()
                            : ResolveKharDunNativePropPbr(stem);
                    }
                    if (pbr == null) break;

                    if (!dirty)
                    {
                        updated = new Material[mats.Length];
                        Array.Copy(mats, updated, mats.Length);
                        dirty = true;
                    }
                    updated[m] = pbr;
                }
                if (dirty)
                    mr.sharedMaterials = updated;
            }
        }

        /// <summary>Raiz de prop do anel de bordas assado pelo passe de ambiente da Fase 1 (<c>Edge_prop_*</c>, <c>Edge_cave_wall_*</c>).</summary>
        public static bool IsLegacyBakedEdgeRing(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return false;
            if (!objectName.StartsWith("Edge_", StringComparison.Ordinal)) return false;
            return objectName.StartsWith("Edge_prop_", StringComparison.Ordinal)
                   || objectName.StartsWith("Edge_cave_wall_", StringComparison.Ordinal);
        }

        /// <summary>Margem (m) além da pegada do prop em que ainda conta como "tocando" chão andável.</summary>
        public const float LegacyEdgeWalkableMarginMeters = 0.8f;

        /// <summary>O retângulo XZ de <paramref name="b"/> (+margem) cobre alguma célula andável do grid?</summary>
        public static bool BoundsTouchWalkable(Bounds b, KharDunCenarioCGridData grid, float margin)
        {
            const float ts = KharDunCenarioCGridData.TileSizeMeters;
            float x0 = b.min.x - margin, x1 = b.max.x + margin;
            float z0 = b.min.z - margin, z1 = b.max.z + margin;
            for (float x = x0; x <= x1 + ts * 0.5f; x += ts * 0.5f)
            for (float z = z0; z <= z1 + ts * 0.5f; z += ts * 0.5f)
            {
                if (KharDunCenarioCGridData.TryWorldToCell(Mathf.Min(x, x1), Mathf.Min(z, z1), out int gx, out int gy)
                    && grid.Walkable[gx, gy])
                    return true;
            }
            return false;
        }

        private void BuildExpandedFloorChunks(KharDunCenarioCGridData grid, Material floorMat, Material bossFloorMat)
        {
            var root = new GameObject("Cavern5x_StoneFloorChunks").transform;
            root.SetParent(transform, false);

            // Pré-calcula a malha contínua esculpida em sub-grid de 0.8m (2×2 por tile) para toda a planta 180×74
            BuildSculptedFloorLattice(grid, out float[,] latticeY, out int[,] countY, out bool[,] nearWaterOrMagmaMap);

            int chunksX = Mathf.CeilToInt(KharDunCenarioCGridData.Width / (float)FloorChunkCells);
            int chunksY = Mathf.CeilToInt(KharDunCenarioCGridData.Height / (float)FloorChunkCells);

            for (int cy = 0; cy < chunksY; cy++)
            for (int cx = 0; cx < chunksX; cx++)
            {
                int x0 = cx * FloorChunkCells;
                int x1 = Mathf.Min(KharDunCenarioCGridData.Width - 1, x0 + FloorChunkCells - 1);
                int y0 = cy * FloorChunkCells;
                int y1 = Mathf.Min(KharDunCenarioCGridData.Height - 1, y0 + FloorChunkCells - 1);

                // Emite 2 malhas opcionais por chunk: piso geral da caverna e piso da Cidadela Final do Boss
                TryEmitFloorChunk(root, grid, latticeY, countY, nearWaterOrMagmaMap, x0, x1, y0, y1, bossOnly: false, floorMat, $"Floor5x_{cx:00}_{cy:00}");
                TryEmitFloorChunk(root, grid, latticeY, countY, nearWaterOrMagmaMap, x0, x1, y0, y1, bossOnly: true, bossFloorMat, $"BossFloor5x_{cx:00}_{cy:00}");
            }
        }

        private static void BuildSculptedFloorLattice(
            KharDunCenarioCGridData grid,
            out float[,] latticeY,
            out int[,] countY,
            out bool[,] nearWaterOrMagmaMap)
        {
            const int w = KharDunCenarioCGridData.Width;
            const int h = KharDunCenarioCGridData.Height;
            const float elevStep = KharDunCenarioCGridData.HeightStepMeters;

            int latW = w * FloorSubCellsPerTile + 1;
            int latZ = h * FloorSubCellsPerTile + 1;
            var sumY = new float[latW, latZ];
            countY = new int[latW, latZ];
            var touchedBoss = new bool[latW, latZ];
            var bossUniform = new bool[latW, latZ];
            var bossBaseY = new float[latW, latZ];
            nearWaterOrMagmaMap = new bool[w, h];

            // Marca células próximas à água subterrânea (elev <= 0) ou à Fenda de Magma
            for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
            {
                bool isSpecial = grid.Kinds[x, y] == KharDunCenarioCTileKind.MagmaRift
                    || (grid.Walkable[x, y] && grid.ElevationSteps[x, y] <= 0);
                if (!isSpecial) continue;

                for (int dx = -3; dx <= 3; dx++)
                for (int dy = -3; dy <= 3; dy++)
                {
                    int nx = x + dx;
                    int ny = y + dy;
                    if (nx >= 0 && nx < w && ny >= 0 && ny < h)
                        nearWaterOrMagmaMap[nx, ny] = true;
                }
            }

            // Acumula alturas esculpidas em todos os sub-vértices (0.8m) de 100% dos tiles caminháveis (180×74 contínuo)
            for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
            {
                if (!grid.Walkable[x, y]) continue;

                var kind = grid.Kinds[x, y];
                int elev = grid.ElevationSteps[x, y];
                float baseY = elev * elevStep;
                bool nearWall = HasNeighborRockOrOutOfBounds(grid, x, y);
                bool nearStep = HasWalkableNeighborWithDifferentElev(grid, x, y, elev);
                bool isBossFightCell = grid.IsBossFightCell(x, y);

                int ixBase = x * FloorSubCellsPerTile;
                int izBase = (h - 1 - y) * FloorSubCellsPerTile;

                for (int dz = 0; dz <= FloorSubCellsPerTile; dz++)
                for (int dx = 0; dx <= FloorSubCellsPerTile; dx++)
                {
                    int ix = ixBase + dx;
                    int iz = izBase + dz;
                    float wx = KharDunCenarioCGridData.WorldOriginX + ix * FloorSubStepMeters;
                    float wz = KharDunCenarioCGridData.WorldOriginZ + iz * FloorSubStepMeters;

                    float sy = KharDunTerrainSculptRules.SampleCavernCSculptedFloorY(
                        x, y, (byte)kind, elev, elevStep, wx, wz, nearWall, nearStep);

                    // Suaviza micro-relevo junto a sockets interativos (0.9..2.8m) para props, NPCs e monólitos assentarem sem flutuar
                    float socketDamp = KharDunTerrainSculptRules.ComputeSocketFlattenFactor(wx, wz, grid);
                    sy = Mathf.Lerp(baseY, sy, socketDamp);

                    // Na arena de combate do Boss, garante estritamente |y - grid.GetWorldYAt| <= 0.08m (< 0.12m dos testes/telegraphs)
                    if (isBossFightCell)
                    {
                        sy = baseY + Mathf.Clamp((sy - baseY) * 0.28f, -0.08f, 0.08f);
                        if (!touchedBoss[ix, iz])
                        {
                            touchedBoss[ix, iz] = true;
                            bossUniform[ix, iz] = true;
                            bossBaseY[ix, iz] = baseY;
                        }
                        else if (!Mathf.Approximately(bossBaseY[ix, iz], baseY))
                        {
                            bossUniform[ix, iz] = false;
                        }
                    }

                    sumY[ix, iz] += sy;
                    countY[ix, iz]++;
                }
            }

            latticeY = new float[latW, latZ];
            for (int ix = 0; ix < latW; ix++)
            for (int iz = 0; iz < latZ; iz++)
            {
                if (countY[ix, iz] > 0)
                {
                    latticeY[ix, iz] = sumY[ix, iz] / countY[ix, iz];
                    if (touchedBoss[ix, iz] && bossUniform[ix, iz])
                        latticeY[ix, iz] = bossBaseY[ix, iz] + Mathf.Clamp(latticeY[ix, iz] - bossBaseY[ix, iz], -0.08f, 0.08f);
                }
            }
        }

        private static bool HasNeighborRockOrOutOfBounds(KharDunCenarioCGridData grid, int gx, int gy)
        {
            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                int nx = gx + dx, ny = gy + dy;
                if (!grid.InBounds(nx, ny) || grid.Kinds[nx, ny] == KharDunCenarioCTileKind.CavernRock)
                    return true;
            }
            return false;
        }

        private static bool HasWalkableNeighborWithDifferentElev(KharDunCenarioCGridData grid, int gx, int gy, int elev)
        {
            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                int nx = gx + dx, ny = gy + dy;
                if (!grid.InBounds(nx, ny) || !grid.Walkable[nx, ny]) continue;
                if (grid.ElevationSteps[nx, ny] != elev) return true;
            }
            return false;
        }

        private void TryEmitFloorChunk(
            Transform parent,
            KharDunCenarioCGridData grid,
            float[,] latticeY,
            int[,] countY,
            bool[,] nearWaterOrMagmaMap,
            int x0, int x1, int y0, int y1,
            bool bossOnly,
            Material mat,
            string goName)
        {
            var verts = new List<Vector3>(4096);
            var uvs = new List<Vector2>(4096);
            var colors = new List<Color>(4096);
            var tris = new List<int>(8192);

            const float uvScale = 0.24f;
            const float skirtDepth = 1.8f;
            const int h = KharDunCenarioCGridData.Height;
            int latW = KharDunCenarioCGridData.Width * FloorSubCellsPerTile + 1;
            int latZ = h * FloorSubCellsPerTile + 1;

            for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
            {
                if (!grid.Walkable[x, y]) continue;

                bool isBossTile = grid.Kinds[x, y] == KharDunCenarioCTileKind.BossArena;
                if (isBossTile != bossOnly) continue;

                byte kindByte = (byte)grid.Kinds[x, y];
                bool nearSpecial = nearWaterOrMagmaMap[x, y];
                int ixBase = x * FloorSubCellsPerTile;
                int izBase = (h - 1 - y) * FloorSubCellsPerTile;

                // Malha contínua subdividida em sub-grid 0.8m (2×2 por tile) com pesos geológicos em COLOR RGBA
                for (int dz = 0; dz < FloorSubCellsPerTile; dz++)
                for (int dx = 0; dx < FloorSubCellsPerTile; dx++)
                {
                    int ix0 = ixBase + dx;
                    int iz0 = izBase + dz;
                    int ix1 = ix0 + 1;
                    int iz1 = iz0 + 1;

                    float wx0 = KharDunCenarioCGridData.WorldOriginX + ix0 * FloorSubStepMeters;
                    float wx1 = KharDunCenarioCGridData.WorldOriginX + ix1 * FloorSubStepMeters;
                    float wz0 = KharDunCenarioCGridData.WorldOriginZ + iz0 * FloorSubStepMeters;
                    float wz1 = KharDunCenarioCGridData.WorldOriginZ + iz1 * FloorSubStepMeters;

                    var v0 = new Vector3(wx0, latticeY[ix0, iz0], wz0);
                    var v1 = new Vector3(wx0, latticeY[ix0, iz1], wz1);
                    var v2 = new Vector3(wx1, latticeY[ix1, iz1], wz1);
                    var v3 = new Vector3(wx1, latticeY[ix1, iz0], wz0);

                    Color c0 = SampleCavernCVertexColor(latticeY, countY, latW, latZ, ix0, iz0, kindByte, wx0, wz0, nearSpecial);
                    Color c1 = SampleCavernCVertexColor(latticeY, countY, latW, latZ, ix0, iz1, kindByte, wx0, wz1, nearSpecial);
                    Color c2 = SampleCavernCVertexColor(latticeY, countY, latW, latZ, ix1, iz1, kindByte, wx1, wz1, nearSpecial);
                    Color c3 = SampleCavernCVertexColor(latticeY, countY, latW, latZ, ix1, iz0, kindByte, wx1, wz0, nearSpecial);

                    AddQuadWithColors(verts, uvs, colors, tris, v0, v1, v2, v3, c0, c1, c2, c3, uvScale, horizontal: true);
                }

                // Saias sólidas verticais (topY -> -4.2f) e chanfros externos em toda aresta exposta, troca de malha BossFloor5x/Floor5x (gx=19|20) ou degrau
                EmitBeveledEdgeIfDrop(verts, uvs, colors, tris, grid, latticeY, x, y, x - 1, y,
                    ixBase, izBase + FloorSubCellsPerTile, 0, -1, Vector3.left, skirtDepth, uvScale, kindByte, nearSpecial);
                EmitBeveledEdgeIfDrop(verts, uvs, colors, tris, grid, latticeY, x, y, x + 1, y,
                    ixBase + FloorSubCellsPerTile, izBase, 0, 1, Vector3.right, skirtDepth, uvScale, kindByte, nearSpecial);
                EmitBeveledEdgeIfDrop(verts, uvs, colors, tris, grid, latticeY, x, y, x, y - 1,
                    ixBase + FloorSubCellsPerTile, izBase + FloorSubCellsPerTile, -1, 0, Vector3.forward, skirtDepth, uvScale, kindByte, nearSpecial);
                EmitBeveledEdgeIfDrop(verts, uvs, colors, tris, grid, latticeY, x, y, x, y + 1,
                    ixBase, izBase, 1, 0, Vector3.back, skirtDepth, uvScale, kindByte, nearSpecial);
            }

            if (verts.Count == 0) return;

            var mesh = new Mesh
            {
                name = goName + "_Mesh",
                indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            var go = new GameObject(goName);
            go.layer = 0; // Layer Default (colisão caminhável)
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            mc.convex = false;
            BuiltFloorChunkCount++;
        }

        private static void EmitBeveledEdgeIfDrop(
            List<Vector3> verts, List<Vector2> uvs, List<Color> colors, List<int> tris,
            KharDunCenarioCGridData grid, float[,] latticeY,
            int x, int y, int nx, int ny,
            int ixStart, int izStart, int dix, int diz,
            Vector3 outwardDir, float skirtDepth, float uvScale,
            byte kindByte, bool nearSpecial)
        {
            bool inBounds = grid.InBounds(nx, ny);
            bool neighborWalkable = inBounds && grid.Walkable[nx, ny];
            bool isBossBoundary = neighborWalkable &&
                ((grid.Kinds[nx, ny] == KharDunCenarioCTileKind.BossArena) != (grid.Kinds[x, y] == KharDunCenarioCTileKind.BossArena));
            bool isStepDrop = neighborWalkable && grid.ElevationSteps[nx, ny] != grid.ElevationSteps[x, y];

            if (neighborWalkable && !isBossBoundary && !isStepDrop)
                return;

            bool isMagmaNeighbor = inBounds && grid.Kinds[nx, ny] == KharDunCenarioCTileKind.MagmaRift;
            float neighborY = inBounds ? grid.GetWorldYAt(nx, ny) : grid.GetWorldYAt(x, y) - skirtDepth;
            byte edgeKind = isMagmaNeighbor ? (byte)KharDunCenarioCTileKind.MagmaRift : kindByte;

            // Costuras caminháveis (BossFloor5x/Floor5x em gx=19|20 e degraus) usam queda puramente vertical;
            // arestas externas (rocha/magma/borda) usam chanfro externo suave (+outwardDir) sem undercut escuro.
            Vector3 chamferDir = neighborWalkable ? Vector3.zero : outwardDir * StepBevelOutsetMeters;

            for (int s = 0; s < FloorSubCellsPerTile; s++)
            {
                int ixA = ixStart + s * dix;
                int izA = izStart + s * diz;
                int ixB = ixA + dix;
                int izB = izA + diz;

                float wxA = KharDunCenarioCGridData.WorldOriginX + ixA * FloorSubStepMeters;
                float wzA = KharDunCenarioCGridData.WorldOriginZ + izA * FloorSubStepMeters;
                float wxB = KharDunCenarioCGridData.WorldOriginX + ixB * FloorSubStepMeters;
                float wzB = KharDunCenarioCGridData.WorldOriginZ + izB * FloorSubStepMeters;

                var topA = new Vector3(wxA, latticeY[ixA, izA], wzA);
                var topB = new Vector3(wxB, latticeY[ixB, izB], wzB);
                float botY = Mathf.Min(FloorSkirtBottomY, Mathf.Min(neighborY - 0.25f, Mathf.Min(topA.y, topB.y) - 0.70f));

                Color cTop = ComputeCavernCSlopeColor(edgeKind, (wxA + wxB) * 0.5f, (wzA + wzB) * 0.5f, 0.70f, nearSpecial || isMagmaNeighbor);
                Color cBot = ComputeCavernCSlopeColor(edgeKind, (wxA + wxB) * 0.5f, (wzA + wzB) * 0.5f, 0.96f, nearSpecial || isMagmaNeighbor);

                if (neighborWalkable)
                {
                    var botA = new Vector3(topA.x, botY, topA.z);
                    var botB = new Vector3(topB.x, botY, topB.z);
                    AddQuadWithColors(verts, uvs, colors, tris, botA, topA, topB, botB, cBot, cTop, cTop, cBot, uvScale, horizontal: false);
                }
                else
                {
                    var bevA = new Vector3(topA.x + chamferDir.x, topA.y - StepBevelDropMeters, topA.z + chamferDir.z);
                    var bevB = new Vector3(topB.x + chamferDir.x, topB.y - StepBevelDropMeters, topB.z + chamferDir.z);
                    var botA = new Vector3(bevA.x, botY, bevA.z);
                    var botB = new Vector3(bevB.x, botY, bevB.z);

                    AddQuadWithColors(verts, uvs, colors, tris, bevA, topA, topB, bevB, cTop, cTop, cTop, cTop, uvScale, horizontal: false);
                    AddQuadWithColors(verts, uvs, colors, tris, botA, bevA, bevB, botB, cBot, cTop, cTop, cBot, uvScale, horizontal: false);
                }
            }
        }

        private static Color SampleCavernCVertexColor(
            float[,] latticeY, int[,] countY, int latW, int latZ,
            int ix, int iz, byte kindByte, float wx, float wz, bool nearWaterOrMagma)
        {
            float hc = latticeY[ix, iz];
            float hL = (ix > 0 && countY[ix - 1, iz] > 0) ? latticeY[ix - 1, iz] : hc;
            float hR = (ix < latW - 1 && countY[ix + 1, iz] > 0) ? latticeY[ix + 1, iz] : hc;
            float hD = (iz > 0 && countY[ix, iz - 1] > 0) ? latticeY[ix, iz - 1] : hc;
            float hU = (iz < latZ - 1 && countY[ix, iz + 1] > 0) ? latticeY[ix, iz + 1] : hc;

            float dx = (hR - hL) / (2f * FloorSubStepMeters);
            float dz = (hU - hD) / (2f * FloorSubStepMeters);
            float slope01 = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dz * dz) * 1.15f);
            return ComputeCavernCSlopeColor(kindByte, wx, wz, slope01, nearWaterOrMagma);
        }

        private static Color ComputeCavernCSlopeColor(byte kindByte, float wx, float wz, float slope01, bool nearWaterOrMagma)
        {
            KharDunTerrainSculptRules.ComputeCavernFloorWeights(
                kindByte, wx, wz, slope01, nearWaterOrMagma,
                out float wDry, out float wWet, out float wRubble, out float wScorch);

            float sum = wDry + wWet + wRubble + wScorch;
            if (sum <= 1e-4f) return new Color(1f, 0f, 0f, 0f);
            return new Color(wDry / sum, wWet / sum, wRubble / sum, wScorch / sum);
        }

        private static void AddQuadWithColors(
            List<Vector3> verts, List<Vector2> uvs, List<Color> colors, List<int> tris,
            Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3,
            Color c0, Color c1, Color c2, Color c3,
            float uvScale, bool horizontal)
        {
            int i0 = verts.Count;
            verts.Add(v0); verts.Add(v1); verts.Add(v2); verts.Add(v3);
            colors.Add(c0); colors.Add(c1); colors.Add(c2); colors.Add(c3);
            if (horizontal)
            {
                uvs.Add(new Vector2(v0.x * uvScale, v0.z * uvScale));
                uvs.Add(new Vector2(v1.x * uvScale, v1.z * uvScale));
                uvs.Add(new Vector2(v2.x * uvScale, v2.z * uvScale));
                uvs.Add(new Vector2(v3.x * uvScale, v3.z * uvScale));
            }
            else
            {
                float u0 = (v0.x + v0.z) * uvScale;
                float u1 = (v3.x + v3.z) * uvScale;
                uvs.Add(new Vector2(u0, v0.y * uvScale));
                uvs.Add(new Vector2(u0, v1.y * uvScale));
                uvs.Add(new Vector2(u1, v2.y * uvScale));
                uvs.Add(new Vector2(u1, v3.y * uvScale));
            }
            tris.Add(i0 + 0); tris.Add(i0 + 1); tris.Add(i0 + 2);
            tris.Add(i0 + 0); tris.Add(i0 + 2); tris.Add(i0 + 3);
        }

        private void BuildFinalMagmaRiftFloor(KharDunCenarioCGridData grid, Material magmaMat)
        {
            var verts = new List<Vector3>(128);
            var uvs = new List<Vector2>(128);
            var tris = new List<int>(256);
            const float ts = KharDunCenarioCGridData.TileSizeMeters;
            Vector3 sum = Vector3.zero;
            int count = 0;

            for (int x = 0; x < KharDunCenarioCGridData.Width; x++)
            for (int y = 0; y < KharDunCenarioCGridData.Height; y++)
            {
                if (grid.Kinds[x, y] != KharDunCenarioCTileKind.MagmaRift) continue;
                float wx0 = KharDunCenarioCGridData.WorldOriginX + x * ts;
                float wx1 = wx0 + ts;
                float wz0 = KharDunCenarioCGridData.WorldOriginZ + (KharDunCenarioCGridData.Height - 1 - y) * ts;
                float wz1 = wz0 + ts;
                float my = grid.GetWorldYAt(x, y);

                AddQuad(verts, uvs, tris,
                    new Vector3(wx0, my, wz0),
                    new Vector3(wx0, my, wz1),
                    new Vector3(wx1, my, wz1),
                    new Vector3(wx1, my, wz0),
                    0.35f, horizontal: true);
                sum += new Vector3((wx0 + wx1) * 0.5f, my, (wz0 + wz1) * 0.5f);
                count++;
            }
            if (verts.Count == 0) return;

            var mesh = new Mesh { name = "Cavern5x_FinalMagmaRift_Mesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            var go = new GameObject("Cavern5x_FinalMagmaRift");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = magmaMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // Luz incandescente da Fenda de Magma no extremo oeste da Cidadela Final
            Vector3 center = sum / Mathf.Max(1, count);
            var lg = new GameObject("Light_FinalMagmaRift_Glow");
            lg.transform.SetParent(go.transform, false);
            lg.transform.position = center + Vector3.up * 3.4f;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.00f, 0.42f, 0.14f);
            l.intensity = 14f;
            l.range = 24f;
            l.shadows = LightShadows.None;
        }

        private void SyncSocketsAndSpawnExpansionEnemies(Transform socketsRoot, KharDunCenarioCGridData grid)
        {
            var enemiesRoot = new GameObject("Cavern5x_ExpansionEnemies").transform;
            enemiesRoot.SetParent(transform, false);

            var existingByName = new Dictionary<string, Transform>(StringComparer.Ordinal);
            foreach (Transform child in socketsRoot)
            {
                if (child != null && !existingByName.ContainsKey(child.name))
                    existingByName[child.name] = child;
            }

            for (int i = 0; i < grid.Sockets.Count; i++)
            {
                var def = grid.Sockets[i];
                if (def == null) continue;

                Vector3 worldPos = new Vector3(
                    KharDunCenarioCGridData.GridToWorldX(def.GridX),
                    grid.GetWorldYAt(def.GridX, def.GridY),
                    KharDunCenarioCGridData.GridToWorldZ(def.GridY));
                Quaternion rot = Quaternion.Euler(0f, def.YawDegrees, 0f);

                bool existed = existingByName.TryGetValue(def.Name, out Transform sockTr) && sockTr != null;
                if (!existed)
                {
                    var go = new GameObject(def.Name);
                    go.transform.SetParent(socketsRoot, false);
                    go.transform.position = worldPos;
                    go.transform.rotation = rot;
                    sockTr = go.transform;
                    existingByName[def.Name] = sockTr;
                }
                else
                {
                    // Reloca sockets que mudaram de lugar (Boss, Checkpoint_BossEntry, MagmaRift, CollapsingGallery)
                    if (Vector2.Distance(new Vector2(sockTr.position.x, sockTr.position.z), new Vector2(worldPos.x, worldPos.z)) > 0.25f)
                    {
                        sockTr.position = worldPos;
                        sockTr.rotation = rot;
                    }
                }

                if (def.Category == KharDunCenarioCSocketCategory.FinalBoss && worldPos.x < -100f)
                    BossRelocatedToFarEnd = true;

                // Para cada novo socket de inimigo comum ou General (E6..E15, DeepGolem, AbyssScarab), instancia o modelo 3D real!
                bool isNewCombatSocket = !existed &&
                    (def.Category == KharDunCenarioCSocketCategory.EncounterEnemy ||
                     def.Category == KharDunCenarioCSocketCategory.MiniBoss);
                if (isNewCombatSocket)
                {
                    SpawnEnemyVisualForSocket(enemiesRoot, def, worldPos, rot);
                }

                // Para cada novo baú da expansão 5× (DeepNorth/South, AbyssNorth/South), instancia o baú 3D fechado
                // (garante conformidade com InteractableVisualGuard e adoção automática pelo TreasureChestModelFit).
                if (!existed && def.Category == KharDunCenarioCSocketCategory.TreasureChest)
                {
                    SpawnChestVisualForSocket(enemiesRoot, worldPos, rot);
                }
            }
        }

        private void SpawnChestVisualForSocket(Transform parent, Vector3 pos, Quaternion rot)
        {
            // Models/KharDun/ primeiro: só esse FBX tem o remap de material do importer (o de Props/ vinha branco liso).
            var prefab = Resources.Load<GameObject>("Models/KharDun/treasure_chest_anu")
                      ?? Resources.Load<GameObject>("Models/Props/treasure_chest_anu");
            if (prefab == null) return;

            float floorY = ProbeWalkableFloorY(pos.x, pos.z, pos.y);
            Vector3 groundedPos = new Vector3(pos.x, floorY, pos.z);
            var inst = Instantiate(prefab, groundedPos, rot, parent);
            inst.name = "treasure_chest_anu";
            TreasureChestModelFit.ApplyUniformWorldScale(inst.transform, TreasureChestModelFit.CommonWorldScale);
            TreasureChestModelFit.SeatModelBaseOnFloor(inst.transform, inst.transform);
            AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, TreasureChestCatalog.CommonClosedChestModelName);
            SpawnedExpansionPropCount++;
        }

        private void SpawnEnemyVisualForSocket(Transform parent, KharDunCenarioCSocketDef def, Vector3 pos, Quaternion rot)
        {
            string assetId = string.IsNullOrWhiteSpace(def.SuggestedAssetId) ? "khardun_scout_strong" : def.SuggestedAssetId;
            string resPath = "Models/KharDun/" + assetId;
            var prefab = Resources.Load<GameObject>(resPath);
            if (prefab == null) return;

            var inst = Instantiate(prefab, pos, rot, parent);
            inst.name = assetId + "_" + def.Name;
            KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(inst, resPath);

            bool isCrystalBeetle = KharDunCrabRules.IsCrystalBeetleName(assetId);
            bool isCrystalBeetleBrood = KharDunCrabRules.IsCrystalBeetleBroodSocketOrSpecies(def.Name)
                                        || KharDunCrabRules.IsCrystalBeetleBroodSocketOrSpecies(assetId);
            float targetH = def.Category == KharDunCenarioCSocketCategory.MiniBoss
                ? (isCrystalBeetle
                    ? KharDunCrabRules.CrystalBeetleAlphaHeightMeters
                    : (KharDunCrabRules.IsScarabGeneralName(assetId) ? 2.85f : 3.25f))
                : (isCrystalBeetleBrood
                    ? KharDunCrabRules.CrystalBeetleBroodHeightMeters
                    : (isCrystalBeetle
                        ? KharDunCrabRules.CrystalBeetleCommonHeightMeters
                        : (KharDunCrabRules.IsCommonCrabName(assetId) ? 1.55f : 2.15f)));
            HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(inst.transform, targetH);

            if (isCrystalBeetle && def.Category == KharDunCenarioCSocketCategory.MiniBoss)
            {
                // Aura cristalina ametista dedicada destacando o Mini-Chefe gigante no fundo da caverna
                var auraGo = new GameObject("CrystalBeetleAlphaAuraLight");
                auraGo.transform.SetParent(inst.transform, false);
                auraGo.transform.localPosition = new Vector3(0f, 1.35f, 0.25f);
                var auraLight = auraGo.AddComponent<Light>();
                auraLight.type = LightType.Point;
                auraLight.color = new Color(0.78f, 0.36f, 1.00f);
                auraLight.intensity = 4.2f;
                auraLight.range = 8.5f;
                auraLight.shadows = LightShadows.None;
            }

            foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                if (col != null) col.isTrigger = true;

            SpawnedExpansionEnemyCount++;
        }

        private void RelocateAndRebuildBossCitadelLightingAndPylons(KharDunCenarioCGridData grid)
        {
            grid.GetBossArenaWorldAabb(out float minX, out float minZ, out float maxX, out float maxZ);
            float midX = (minX + maxX) * 0.5f;
            float midZ = (minZ + maxZ) * 0.5f;

            // Reposiciona ou cria o bloco BossArena_FightLights dentro da nova Cidadela Final no extremo Oeste
            var fightLightsGo = GameObject.Find("BossArena_FightLights");
            if (fightLightsGo != null)
            {
                for (int i = fightLightsGo.transform.childCount - 1; i >= 0; i--)
                {
                    var ch = fightLightsGo.transform.GetChild(i).gameObject;
                    if (Application.isPlaying) Destroy(ch);
                    else DestroyImmediate(ch);
                }
            }
            else
            {
                fightLightsGo = new GameObject("BossArena_FightLights");
                fightLightsGo.transform.SetParent(transform, false);
            }

            // 10 luzes táticas sem sombra cobrindo 100% da Cidadela Final (toda célula <= 11.9 m de uma luz)
            float[] xFracs = { 0.24f, 0.76f };
            float[] zFracs = { 0.10f, 0.30f, 0.50f, 0.70f, 0.90f };
            int lightIdx = 0;
            for (int iz = 0; iz < zFracs.Length; iz++)
            for (int ix = 0; ix < xFracs.Length; ix++)
            {
                float lx = Mathf.Lerp(minX + 2.5f, maxX - 2.5f, xFracs[ix]);
                float lz = Mathf.Lerp(minZ + 3.0f, maxZ - 3.0f, zFracs[iz]);
                var lg = new GameObject($"BossFightLight_{lightIdx:00}");
                lg.transform.SetParent(fightLightsGo.transform, false);
                lg.transform.position = new Vector3(lx, 7.2f, lz);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                bool magmaSide = ix == 0 && iz <= 1;
                l.color = magmaSide
                    ? new Color(1.00f, 0.56f, 0.30f)
                    : ((iz % 2 == 0) ? new Color(0.58f, 0.78f, 1.00f) : new Color(0.76f, 0.56f, 1.00f));
                l.intensity = 14.5f;
                l.range = 24f;
                l.shadows = LightShadows.None;
                lightIdx++;
            }

            // Move as 3 luzes-chave antigas do Colosso para a nova Cidadela Final
            MoveNamedLight("Light_Boss_Colosso_Key", new Vector3(midX + 4f, 8.2f, midZ));
            MoveNamedLight("Light_Boss_Colosso_MagmaRim", new Vector3(minX + 4.5f, 5.8f, minZ + 12f));
            MoveNamedLight("Light_Boss_Colosso_VioletRim", new Vector3(midX - 3f, 7.0f, maxZ - 14f));

            // Cria pilares monumentais AAA ladeando os 2 portões da nova Cidadela Final
            // (Obeliscos Flutuantes de Cristal de Áurea-Nexo no Portão 0 + Pilares da Serpente de Vael-Mora no Portão 1,
            // substituindo definitivamente os antigos pedestais brancos sem textura!)
            var pylonsRoot = new GameObject("Cavern5x_FinalBossGatePylons").transform;
            pylonsRoot.SetParent(transform, false);
            var pylonsVisualContainer = new GameObject("GatePylons_CavernVisualOnly").transform;
            pylonsVisualContainer.SetParent(pylonsRoot, false);

            for (int i = 0; i < KharDunCenarioCGridData.BossArenaGateCount; i++)
            {
                KharDunCenarioCGridData.GetBossArenaGate(i, out int gx0, out int gy0, out int gx1, out int gy1);
                KharDunCenarioCEpicDressingCatalog.GetBossGatePylonSpec(
                    i, out string resPath, out var lib, out float targetH, out float extraZ);

                var pillarPrefab = Resources.Load<GameObject>(resPath);
                string actualResPath = resPath;
                var actualLib = lib;
                if (pillarPrefab == null)
                {
                    actualResPath = "Models/KharDun/cavern_light_pillar_4sides";
                    actualLib = KharDunCenarioCAssetLibrary.KharDunNative;
                    pillarPrefab = Resources.Load<GameObject>(actualResPath);
                }
                float gxW = KharDunCenarioCGridData.GridToWorldX(gx0) + 0.35f;
                float zNorth = KharDunCenarioCGridData.GridToWorldZ(gy0) + extraZ;
                float zSouth = KharDunCenarioCGridData.GridToWorldZ(gy1) - extraZ;
                float py = grid.GetWorldYAt(gx0, (gy0 + gy1) / 2);

                SpawnGatePylon(pylonsVisualContainer, pillarPrefab, actualResPath, actualLib, $"BossGate{i}_Pylon_North", new Vector3(gxW, py, zNorth), 180f, targetH, i == 0 ? 8f : 0f);
                SpawnGatePylon(pylonsVisualContainer, pillarPrefab, actualResPath, actualLib, $"BossGate{i}_Pylon_South", new Vector3(gxW, py, zSouth), 0f, targetH, i == 0 ? -8f : 0f);
            }
        }

        private static void MoveNamedLight(string lightName, Vector3 newPos)
        {
            var go = GameObject.Find(lightName);
            if (go != null) go.transform.position = newPos;
        }

        private void SpawnGatePylon(
            Transform parent,
            GameObject prefab,
            string resourcePath,
            KharDunCenarioCAssetLibrary library,
            string name,
            Vector3 pos,
            float yawDeg,
            float targetHeight,
            float spinDegPerSec)
        {
            GameObject go;
            if (prefab != null)
            {
                go = Instantiate(prefab, pos, Quaternion.Euler(0f, yawDeg, 0f), parent);
                go.name = name;
                string fileName = Path.GetFileNameWithoutExtension(resourcePath);
                ApplyCuratedPropPbr(go, library, fileName, "cyan");
                ScaleAndGroundProp(go.transform, pos.y - 0.06f, targetHeight, KharDunCenarioCPropRole.CitadelSentinel);
                if (Mathf.Abs(spinDegPerSec) > 0.01f)
                {
                    var spinner = go.AddComponent<AureaNexoAmbientSpinner>();
                    spinner.DegreesPerSecond = spinDegPerSec;
                    spinner.BobVertically = false;
                }
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = name;
                go.transform.SetParent(parent, false);
                go.transform.position = pos + Vector3.up * 1.8f;
                go.transform.localScale = new Vector3(0.85f, 1.8f, 0.85f);

                var fallbackMat = ResolveKharDunNativePropPbr("cavern_light_pillar_4sides")
                                  ?? KharDunSceneRuntimeController.ResolveCrystalPedestalBasePbrMaterial();
                if (fallbackMat == null)
                {
                    fallbackMat = TrackRuntimeMaterial(BuildLitMaterial(
                        "KD_GatePylonFallback_Mat",
                        Resources.Load<Texture2D>("Textures/KharDun/khardun_cavern_wall_strata_albedo"),
                        Resources.Load<Texture2D>("Textures/KharDun/khardun_cavern_wall_strata_normal"),
                        null,
                        null,
                        new Color(0.74f, 0.78f, 0.90f, 1f),
                        metallic: 0.14f,
                        smoothness: 0.34f,
                        bumpScale: 1.1f,
                        emissionColor: null));
                }
                var mr = go.GetComponent<MeshRenderer>();
                if (mr != null && fallbackMat != null)
                {
                    mr.sharedMaterial = fallbackMat;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                    mr.receiveShadows = true;
                }
            }
            ApplySmartSolidPropCollider(go, KharDunCenarioCPropRole.CitadelSentinel, resourcePath);
            AttachCavernLightPillarTipLightIfNeeded(go, resourcePath, "cyan");
            SpawnedExpansionPropCount++;
        }

        private void DressExpandedCavernGalleries(KharDunCenarioCGridData grid)
        {
            var dressRoot = new GameObject(VisualOnlyDressingRootName).transform;
            dressRoot.SetParent(transform, false);

            var props = KharDunCenarioCEpicDressingCatalog.BuildAllProps();
            var prefabCache = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
            var distinctLoaded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < props.Count; i++)
            {
                var spec = props[i];
                if (spec == null || string.IsNullOrWhiteSpace(spec.ResourcePath)) continue;

                int gx = Mathf.Clamp(Mathf.RoundToInt(spec.GridX), 0, KharDunCenarioCGridData.Width - 1);
                int gy = Mathf.Clamp(Mathf.RoundToInt(spec.GridY), 0, KharDunCenarioCGridData.Height - 1);

                string activePath = spec.ResourcePath;
                bool loadedFromDrive = false;
                GameObject prefab = null;

                if (!string.IsNullOrEmpty(spec.DriveAssetId))
                {
                    string drivePath = KharDunPhase1DriveAssetCatalog.GetResourcesPath(spec.DriveAssetId);
                    if (!string.IsNullOrEmpty(drivePath))
                    {
                        if (!prefabCache.TryGetValue(drivePath, out prefab))
                        {
                            prefab = Resources.Load<GameObject>(drivePath);
                            prefabCache[drivePath] = prefab;
                        }
                        if (prefab != null)
                        {
                            activePath = drivePath;
                            loadedFromDrive = true;
                        }
                    }
                }

                if (prefab == null)
                {
                    if (!prefabCache.TryGetValue(spec.ResourcePath, out prefab))
                    {
                        prefab = Resources.Load<GameObject>(spec.ResourcePath);
                        prefabCache[spec.ResourcePath] = prefab;
                    }
                }
                if (prefab == null) continue;

                float wx = KharDunCenarioCGridData.GridToWorldX(spec.GridX);
                float wz = KharDunCenarioCGridData.GridToWorldZ(spec.GridY);
                float floorY = ProbeWalkableFloorY(wx, wz, grid.GetWorldYAt(gx, gy));
                Vector3 pos = new Vector3(wx, floorY + spec.VerticalOffsetMeters, wz);

                var inst = Instantiate(prefab, pos, Quaternion.Euler(0f, spec.YawDegrees, 0f), dressRoot);
                inst.name = spec.Id;

                string fileName = Path.GetFileNameWithoutExtension(activePath);
                if (loadedFromDrive)
                {
                    PlanetaryDriveKitDresserBase.EnsureEnvironmentKitMaterialsHaveTextures(inst, activePath);
                    EnsureNoMissingOrPinkMaterial(inst, fileName);
                }
                else
                {
                    ApplyCuratedPropPbr(inst, spec.Library, fileName, spec.ColorVariant);
                }
                ScaleAndGroundProp(inst.transform, floorY + spec.VerticalOffsetMeters, spec.TargetHeightMeters, spec.Role);
                ApplySmartSolidPropCollider(inst, spec.Role, activePath);
                AttachCavernLightPillarTipLightIfNeeded(inst, activePath, spec.ColorVariant);
                AttachCrystalLanternCageInnerLightIfNeeded(inst, activePath, spec.ColorVariant);
                AttachCrystalBounceLightIfNeeded(inst, activePath, spec.ColorVariant);

                if (activePath.IndexOf("door_cosmic_portal_arch", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    CosmicPortalArchVfx.AttachIfNeeded(inst);
                }

                if (Mathf.Abs(spec.GentleSpinDegPerSec) > 0.01f)
                {
                    var spinner = inst.AddComponent<AureaNexoAmbientSpinner>();
                    spinner.DegreesPerSecond = spec.GentleSpinDegPerSec;
                    spinner.BobVertically = false;
                }

                distinctLoaded.Add(activePath);
                SpawnedExpansionPropCount++;
            }

            DistinctDressingAssetCount = distinctLoaded.Count;

            // Iluminação cênica sem sombra nas 6 zonas (bazar quente de Koor, aqueduto ciano, catedral violeta, vestíbulo dourado)
            var lights = KharDunCenarioCEpicDressingCatalog.BuildAccentLights();
            for (int i = 0; i < lights.Count; i++)
            {
                var ls = lights[i];
                int gx = Mathf.Clamp(Mathf.RoundToInt(ls.GridX), 0, KharDunCenarioCGridData.Width - 1);
                int gy = Mathf.Clamp(Mathf.RoundToInt(ls.GridY), 0, KharDunCenarioCGridData.Height - 1);
                Vector3 pos = new Vector3(
                    KharDunCenarioCGridData.GridToWorldX(ls.GridX),
                    grid.GetWorldYAt(gx, gy) + ls.HeightAboveFloor,
                    KharDunCenarioCGridData.GridToWorldZ(ls.GridY));

                var lg = new GameObject(ls.Name);
                lg.transform.SetParent(dressRoot, false);
                lg.transform.position = pos;
                var light = lg.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(ls.R, ls.G, ls.B);
                light.intensity = ls.Intensity;
                light.range = ls.Range;
                light.shadows = LightShadows.None;

                var env = lg.AddComponent<KharDunEnvLight>();
                env.LightMode = ls.PulseCrystal ? KharDunEnvLight.Mode.CrystalPulse : KharDunEnvLight.Mode.Torch;
                env.BaseIntensity = ls.Intensity;
                env.BaseRange = ls.Range;
                env.PulseAmount = ls.PulseCrystal ? 0.14f : 0.07f;
                env.Priority = 2.0f;
            }
        }

        private void SpawnCavernStructuralDriveDressings(KharDunCenarioCGridData grid)
        {
            if (grid == null) return;

            Transform existingVisual = transform.Find(StructuralDriveRootName);
            if (existingVisual != null)
            {
                existingVisual.gameObject.SetActive(false);
                existingVisual.SetParent(null, false);
                if (Application.isPlaying) Destroy(existingVisual.gameObject);
                else DestroyImmediate(existingVisual.gameObject);
            }

            Transform existingCols = transform.Find(StructuralCollidersRootName);
            if (existingCols != null)
            {
                existingCols.gameObject.SetActive(false);
                existingCols.SetParent(null, false);
                if (Application.isPlaying) Destroy(existingCols.gameObject);
                else DestroyImmediate(existingCols.gameObject);
            }

            var root = new GameObject(StructuralDriveRootName).transform;
            root.SetParent(transform, false);

            var colRoot = new GameObject(StructuralCollidersRootName).transform;
            colRoot.SetParent(transform, false);

            var prefabCache = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
            int spawned = 0;
            int colliderCount = 0;

            var reservedEpicSpots = BuildStructuralClearanceList();

            bool IsClearOfEpicPropsAndBossGatePylons(float gx, float gy, float extraClearMeters = 0f)
            {
                float wx = KharDunCenarioCGridData.GridToWorldX(gx);
                float wz = KharDunCenarioCGridData.GridToWorldZ(gy);
                for (int i = 0; i < reservedEpicSpots.Count; i++)
                {
                    var spot = reservedEpicSpots[i];
                    float clearM = spot.ClearM + extraClearMeters;
                    float dx = wx - spot.Wx;
                    float dz = wz - spot.Wz;
                    if (dx * dx + dz * dz < clearM * clearM) return false;
                }
                return true;
            }

            GameObject SpawnDrivePiece(string assetId, string name, float gx, float gy, float yawDeg, float targetH, float yOff, bool allowNearMagma = false, int baseTileX = -1, int baseTileY = -1)
            {
                int ix = Mathf.Clamp(baseTileX >= 0 ? baseTileX : Mathf.RoundToInt(gx), 0, KharDunCenarioCGridData.Width - 1);
                int iy = Mathf.Clamp(baseTileY >= 0 ? baseTileY : Mathf.RoundToInt(gy), 0, KharDunCenarioCGridData.Height - 1);

                GameObject prefab = ResolveDriveAssetWithFallback(assetId, prefabCache, out string resolvedPath);
                if (prefab == null) return null;

                float wx = KharDunCenarioCGridData.GridToWorldX(gx);
                float wz = KharDunCenarioCGridData.GridToWorldZ(gy);
                float baseY = grid.GetWorldYAt(ix, iy);
                float floorY = allowNearMagma ? baseY : ProbeWalkableFloorY(wx, wz, baseY);

                var inst = Instantiate(prefab, new Vector3(wx, floorY + yOff, wz), Quaternion.Euler(0f, yawDeg, 0f), root);
                inst.name = name;
                StripCollidersSafe(inst);
                string stem = string.IsNullOrEmpty(resolvedPath) ? assetId : Path.GetFileNameWithoutExtension(resolvedPath);
                PlanetaryDriveKitDresserBase.EnsureEnvironmentKitMaterialsHaveTextures(inst, resolvedPath);
                EnsureNoMissingOrPinkMaterial(inst, stem);
                if (IsCavernStoneDriveAsset(assetId))
                    NormalizeCavernWallStoneMaterial(inst, IsModularCavernWallAsset(assetId));
                ScaleAndGroundProp(inst.transform, floorY + yOff, targetH, KharDunCenarioCPropRole.WallPerimeter);
                if (string.Equals(assetId, "cav_rubble_cavein_skirt", StringComparison.OrdinalIgnoreCase)
                    && TryComputeLocalMeshBounds(inst.transform, out Bounds rubbleLocal))
                {
                    // cav_rubble_cavein_skirt tem proporcao larga (~3.8 x 1.3 x 1.6m): limita largura maxima para nao invadir o meio do corredor.
                    const float maxRubbleHorizontalMeters = 3.85f;
                    Vector3 rls = inst.transform.lossyScale;
                    float rwx = rubbleLocal.size.x * Mathf.Abs(rls.x);
                    float rwz = rubbleLocal.size.z * Mathf.Abs(rls.z);
                    float maxSpan = Mathf.Max(rwx, rwz);
                    if (maxSpan > maxRubbleHorizontalMeters && maxSpan > 0.05f)
                    {
                        inst.transform.localScale *= (maxRubbleHorizontalMeters / maxSpan);
                        Physics.SyncTransforms();
                        if (TryComputeRendererBounds(inst.transform, out Bounds groundedRubble))
                            inst.transform.position += new Vector3(0f, (floorY + yOff) - groundedRubble.min.y, 0f);
                    }
                }
                if (IsSolidStructuralDriveAsset(assetId))
                    colliderCount += AddStructuralProxyCollider(colRoot, inst, assetId, resolvedPath);
                spawned++;
                return inst;
            }

            // 1. Cascatas de Magma monumentais caindo na Fenda de Magma da Cidadela Final do Boss (extremo Oeste!)
            float[] magmaCascadeYs = { 45.8f, 49.0f, 52.2f };
            for (int i = 0; i < magmaCascadeYs.Length; i++)
            {
                var cascade = SpawnDrivePiece(
                    "kd_magma_cascade_fall",
                    $"MagmaCascade_BossRift_{i}",
                    3.25f, magmaCascadeYs[i],
                    yawDeg: 90f,
                    targetH: 10.5f,
                    yOff: -0.35f,
                    allowNearMagma: true);

                if (cascade != null)
                {
                    ClampMagmaCascadeEmission(cascade, maxEmissionIntensity: 1.55f);
                }

                if (cascade != null && !PerformanceProfile.IsLowSpec)
                {
                    var lg = new GameObject($"Light_MagmaCascade_{i}");
                    lg.transform.SetParent(cascade.transform, true);
                    lg.transform.position = cascade.transform.position + new Vector3(1.6f, 4.0f, 0f);
                    var light = lg.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.color = new Color(1.00f, 0.38f, 0.10f);
                    light.intensity = 7.2f;
                    light.range = 16f;
                    light.shadows = LightShadows.None;
                    var env = lg.AddComponent<KharDunEnvLight>();
                    env.LightMode = KharDunEnvLight.Mode.Torch;
                    env.BaseIntensity = 7.2f;
                    env.BaseRange = 16f;
                    env.PulseAmount = 0.14f;
                    env.Priority = 1.9f;
                }
            }

            // 2. Percorre o perímetro das galerias expandidas (Setores 2, 3 e 4) em stride-4 (6,4 m) determinístico
            //    encostando saias de desabamento, veios de cristal, colunas de estalactites e paredes/esquinas na face da rocha.
            bool IsClearOfSocketsAndBossCenter(float gx, float gy, float minClearMeters)
            {
                int rgx = Mathf.RoundToInt(gx);
                int rgy = Mathf.RoundToInt(gy);
                if (!grid.InBounds(rgx, rgy) || !grid.Walkable[rgx, rgy]) return false;
                // Nunca fecha nenhuma célula de combate da Cidadela do Boss nem os portões de acesso
                if (grid.IsBossFightCell(rgx, rgy)) return false;
                if (gx >= 5.5f && gx <= 16.5f && gy >= 25.0f && gy <= 46.5f) return false;
                if (KharDunCenarioCGridData.IsAnyBossArenaGateTile(rgx, rgy)) return false;
                // Evita poluir a Cidade do Koor e o túnel inicial leste
                if (gx >= 145f && gy >= 26f && gy <= 56f) return false;

                float wx = KharDunCenarioCGridData.GridToWorldX(gx);
                float wz = KharDunCenarioCGridData.GridToWorldZ(gy);
                for (int s = 0; s < grid.Sockets.Count; s++)
                {
                    var sock = grid.Sockets[s];
                    if (sock == null) continue;
                    bool isBossOrMiniBoss = sock.Category == KharDunCenarioCSocketCategory.FinalBoss
                                         || sock.Category == KharDunCenarioCSocketCategory.MiniBoss;
                    float reqClear = isBossOrMiniBoss ? Mathf.Max(minClearMeters, 5.0f) : minClearMeters;
                    float sx = KharDunCenarioCGridData.GridToWorldX(sock.GridX);
                    float sz = KharDunCenarioCGridData.GridToWorldZ(sock.GridY);
                    float dx = wx - sx;
                    float dz = wz - sz;
                    if (dx * dx + dz * dz < reqClear * reqClear) return false;
                }
                return true;
            }

            var placedCrystalLights = new List<Vector3>(32);
            const float minStructuralVeinLightDistSq = 11.0f * 11.0f;

            const int w = KharDunCenarioCGridData.Width;
            const int h = KharDunCenarioCGridData.Height;
            for (int x = 3; x < w - 3; x += 4)
            for (int y = 3; y < h - 3; y += 4)
            {
                if (!grid.Walkable[x, y]) continue;
                bool inLegacyEast = KharDunCenarioCGridData.IsInsideLegacyBakedFloor(x, y);
                if (!IsClearOfSocketsAndBossCenter(x, y, 3.0f)) continue;
                if (!IsClearOfEpicPropsAndBossGatePylons(x, y)) continue;

                bool rockW = grid.Kinds[x - 1, y] == KharDunCenarioCTileKind.CavernRock;
                bool rockE = grid.Kinds[x + 1, y] == KharDunCenarioCTileKind.CavernRock;
                bool rockN = grid.Kinds[x, y - 1] == KharDunCenarioCTileKind.CavernRock;
                bool rockS = grid.Kinds[x, y + 1] == KharDunCenarioCTileKind.CavernRock;
                int rockCount = (rockW ? 1 : 0) + (rockE ? 1 : 0) + (rockN ? 1 : 0) + (rockS ? 1 : 0);
                if (rockCount == 0) continue;

                // Nos setores leste (Salão dos Ecos / Loops E1..E5 onde baked props foram aposentados),
                // evita estreitar passagens opostas estreitas (parede nos dois lados).
                if (inLegacyEast && ((rockW && rockE) || (rockN && rockS))) continue;

                float yaw;
                if (rockN && rockW) yaw = 135f;
                else if (rockN && rockE) yaw = 225f;
                else if (rockS && rockW) yaw = 45f;
                else if (rockS && rockE) yaw = 315f;
                else if (rockN) yaw = 180f;
                else if (rockS) yaw = 0f;
                else if (rockW) yaw = 90f;
                else yaw = 270f;

                int hash = ((x * 73856093) ^ (y * 19349663)) & 0x7FFFFFFF;
                float jScale = 0.80f + ((hash >> 8) % 401) / 1000f;          // ±20% determinístico
                float jSlide = (((hash >> 14) % 1001) / 1000f - 0.5f) * 0.52f; // ±0.26 tile tangente
                float jYawWall = (((hash >> 20) % 1001) / 1000f - 0.5f) * 16f; // ±8°
                float jYawAccent = (((hash >> 20) % 1001) / 1000f - 0.5f) * 48f; // ±24°
                float jYawFree = ((hash >> 16) % 360) - 180f;

                // Encosta o módulo contra a face de CavernRock (com leve deslize tangente para quebrar a grade stride-4)
                float nudgeX = (rockE ? 1f : 0f) - (rockW ? 1f : 0f);
                float nudgeY = (rockS ? 1f : 0f) - (rockN ? 1f : 0f);
                float nudgeMag = (Mathf.Abs(nudgeX) > 0.01f && Mathf.Abs(nudgeY) > 0.01f) ? 0.28f : 0.40f;
                float slideX = (rockCount == 1 && (rockN || rockS)) ? jSlide : 0f;
                float slideY = (rockCount == 1 && (rockW || rockE)) ? jSlide : 0f;
                float spawnGx = Mathf.Clamp(x + nudgeX * nudgeMag + slideX, 2f, w - 3f);
                float spawnGy = Mathf.Clamp(y + nudgeY * nudgeMag + slideY, 2f, h - 3f);

                if (!grid.Walkable[Mathf.RoundToInt(spawnGx), Mathf.RoundToInt(spawnGy)])
                {
                    spawnGx = x + nudgeX * nudgeMag;
                    spawnGy = y + nudgeY * nudgeMag;
                }

                if (!IsClearOfSocketsAndBossCenter(spawnGx, spawnGy, 3.0f)) continue;
                if (!IsClearOfEpicPropsAndBossGatePylons(spawnGx, spawnGy)) continue;

                if (inLegacyEast)
                {
                    // No leste (paredes expostas aposentadas), favorece peças baixas/orgânicas junto à parede
                    int rollEast = hash % 3;
                    if (rollEast == 0)
                    {
                        if (IsClearOfSocketsAndBossCenter(spawnGx, spawnGy, 3.6f)
                            && IsClearOfEpicPropsAndBossGatePylons(spawnGx, spawnGy, 0.6f))
                        {
                            SpawnDrivePiece("cav_rubble_cavein_skirt", $"CavRubble_{x}_{y}", spawnGx, spawnGy, yaw + jYawAccent, 1.45f * jScale, -0.14f, baseTileX: x, baseTileY: y);
                        }
                    }
                    else if (rollEast == 1)
                    {
                        var vein = SpawnDrivePiece("cav_crystal_wall_vein", $"CavVein_{x}_{y}", spawnGx, spawnGy, yaw + jYawAccent, 3.8f * jScale, -0.12f, baseTileX: x, baseTileY: y);
                        TryAttachMergedStructuralCrystalLight(vein, placedCrystalLights, minStructuralVeinLightDistSq, "cyan");
                    }
                    else
                        SpawnDrivePiece("cav_wall_straight_4m", $"CavWall_{x}_{y}", spawnGx, spawnGy, yaw + jYawWall, 5.4f * jScale, -0.18f, baseTileX: x, baseTileY: y);
                }
                else if (rockCount >= 2)
                {
                    if ((hash & 1) == 0)
                        SpawnDrivePiece("cav_wall_corner_4m", $"CavCorner_{x}_{y}", spawnGx, spawnGy, yaw + jYawWall, 5.6f * jScale, -0.18f, baseTileX: x, baseTileY: y);
                    else
                        SpawnDrivePiece("cav_pillar_stalactite_col", $"CavStalCol_{x}_{y}", spawnGx, spawnGy, jYawFree, 8.2f * jScale, -0.18f, baseTileX: x, baseTileY: y);
                }
                else
                {
                    int roll = hash % 3;
                    if (roll == 0)
                    {
                        if (IsClearOfSocketsAndBossCenter(spawnGx, spawnGy, 3.6f)
                            && IsClearOfEpicPropsAndBossGatePylons(spawnGx, spawnGy, 0.6f))
                        {
                            SpawnDrivePiece("cav_rubble_cavein_skirt", $"CavRubble_{x}_{y}", spawnGx, spawnGy, yaw + jYawAccent, 1.45f * jScale, -0.14f, baseTileX: x, baseTileY: y);
                        }
                    }
                    else if (roll == 1)
                    {
                        var vein = SpawnDrivePiece("cav_crystal_wall_vein", $"CavVein_{x}_{y}", spawnGx, spawnGy, yaw + jYawAccent, 3.8f * jScale, -0.12f, baseTileX: x, baseTileY: y);
                        TryAttachMergedStructuralCrystalLight(vein, placedCrystalLights, minStructuralVeinLightDistSq, spawnGx < 72f ? "violet" : "cyan");
                    }
                    else
                        SpawnDrivePiece("cav_wall_straight_4m", $"CavWall_{x}_{y}", spawnGx, spawnGy, yaw + jYawWall, 5.4f * jScale, -0.18f, baseTileX: x, baseTileY: y);
                }
            }

            // 3. Colunas de estalactites monumentais emoldurando as grandes câmaras (sem invadir combate, passagens ou props épicos)
            (float gx, float gy, float height, float yaw)[] stalactiteAnchors =
            {
                (112.0f, 27.6f, 9.2f,  25f),
                ( 88.8f, 27.8f, 8.8f, -35f),
                ( 88.8f, 44.2f, 8.8f,  75f),
                ( 78.6f,  9.2f, 9.0f, 120f),
                ( 77.6f, 63.6f, 9.0f, 210f),
                ( 65.8f, 28.8f, 9.5f, -15f),
                ( 47.2f, 28.8f, 9.2f,  45f),
                ( 47.2f, 43.2f, 9.2f, -65f),
                ( 18.8f, 17.6f, 10.2f, 15f),
                (  4.2f, 17.6f, 10.2f, -20f),
                ( 18.8f, 54.4f, 10.2f, 130f),
            };
            for (int i = 0; i < stalactiteAnchors.Length; i++)
            {
                var a = stalactiteAnchors[i];
                int agx = Mathf.RoundToInt(a.gx);
                int agy = Mathf.RoundToInt(a.gy);
                if (!grid.InBounds(agx, agy) || !grid.Walkable[agx, agy]) continue;
                var aKind = grid.Kinds[agx, agy];
                if (aKind == KharDunCenarioCTileKind.MiniBossArena || aKind == KharDunCenarioCTileKind.EncounterArena) continue;
                if (grid.ElevationSteps[agx, agy] <= 0) continue;
                if (!IsClearOfSocketsAndBossCenter(a.gx, a.gy, 5.0f)) continue;
                if (!IsClearOfEpicPropsAndBossGatePylons(a.gx, a.gy, 0.25f)) continue;
                SpawnDrivePiece("cav_pillar_stalactite_col", $"CavHeroStalactite_{i}", a.gx, a.gy, a.yaw, a.height, -0.20f);
            }

            SpawnedStructuralDriveCount = spawned;
            SpawnedStructuralColliderCount = colliderCount;
            Physics.SyncTransforms();
        }

        private static List<(float Wx, float Wz, float ClearM)> BuildStructuralClearanceList()
        {
            const float minStructuralClearMeters = 3.0f;
            var spots = new List<(float Wx, float Wz, float ClearM)>();

            var epicProps = KharDunCenarioCEpicDressingCatalog.BuildAllProps();
            for (int i = 0; i < epicProps.Count; i++)
            {
                var spec = epicProps[i];
                if (spec == null || spec.Role == KharDunCenarioCPropRole.FloorInlay) continue;
                KharDunCenarioCEpicDressingCatalog.ComputePropFootprint(spec, out float hx, out float hz, out _);
                float clearM = Mathf.Max(minStructuralClearMeters, Mathf.Max(hx, hz) + 1.0f);
                spots.Add((
                    KharDunCenarioCGridData.GridToWorldX(spec.GridX),
                    KharDunCenarioCGridData.GridToWorldZ(spec.GridY),
                    clearM));
            }

            for (int g = 0; g < KharDunCenarioCGridData.BossArenaGateCount; g++)
            {
                KharDunCenarioCGridData.GetBossArenaGate(g, out int gx0, out int gy0, out _, out int gy1);
                KharDunCenarioCEpicDressingCatalog.GetBossGatePylonSpec(
                    g, out string resPath, out _, out float targetH, out float extraZ);
                var pylonSpec = new KharDunCenarioCEpicPropSpec
                {
                    Id = $"BossGate{g}_Pylon",
                    Role = KharDunCenarioCPropRole.CitadelSentinel,
                    ResourcePath = resPath,
                    TargetHeightMeters = targetH
                };
                KharDunCenarioCEpicDressingCatalog.ComputePropFootprint(pylonSpec, out float phx, out float phz, out _);
                float clearM = Mathf.Max(minStructuralClearMeters, Mathf.Max(phx, phz) + 1.0f);

                float gxW = KharDunCenarioCGridData.GridToWorldX(gx0) + 0.35f;
                float zNorth = KharDunCenarioCGridData.GridToWorldZ(gy0) + extraZ;
                float zSouth = KharDunCenarioCGridData.GridToWorldZ(gy1) - extraZ;
                spots.Add((gxW, zNorth, clearM));
                spots.Add((gxW, zSouth, clearM));
            }

            return spots;
        }

        private static bool IsSolidStructuralDriveAsset(string assetId)
        {
            if (string.IsNullOrEmpty(assetId)) return false;
            if (string.Equals(assetId, "kd_magma_cascade_fall", StringComparison.OrdinalIgnoreCase))
                return false;
            if (KharDunPhase1DriveAssetCatalog.TryGet(assetId, out var entry) && entry != null)
                return entry.IsSolidProp;
            return true;
        }

        private static string SanitizeColliderHostName(string instanceId)
        {
            string safe = string.IsNullOrEmpty(instanceId) ? "SolidProp" : instanceId;
            // Evita o token "skirt" de SolidWorldPropColliders.StrongGroundTokens para que
            // CharacterCollisionSweep nao trate as saias de desabamento como piso caminhavel.
            safe = safe.Replace("Skirt", "CaveIn").Replace("skirt", "cavein");
            return "Col_" + safe;
        }

        private static int AddStructuralProxyCollider(Transform colRoot, GameObject inst, string assetId, string resourcePath)
        {
            if (colRoot == null || inst == null) return 0;
            if (!TryComputeLocalMeshBounds(inst.transform, out Bounds lb)) return 0;

            Vector3 ls = inst.transform.lossyScale;
            float sx = Mathf.Max(1e-4f, Mathf.Abs(ls.x));
            float sy = Mathf.Max(1e-4f, Mathf.Abs(ls.y));
            float sz = Mathf.Max(1e-4f, Mathf.Abs(ls.z));
            float wx = lb.size.x * sx;
            float wy = lb.size.y * sy;
            float wz = lb.size.z * sz;
            if (wx < 0.08f && wz < 0.08f) return 0;

            var proxy = new GameObject(SanitizeColliderHostName(inst.name));
            proxy.transform.SetParent(colRoot, false);
            proxy.transform.SetPositionAndRotation(inst.transform.position, inst.transform.rotation);
            proxy.transform.localScale = Vector3.one;
            proxy.layer = SolidWorldPropColliders.ObstacleLayerIndex;

            Vector3 worldLocalCenter = new Vector3(lb.center.x * ls.x, lb.center.y * ls.y, lb.center.z * ls.z);
            float bottomY = Mathf.Min(lb.min.y * ls.y, lb.max.y * ls.y);
            float effectiveWorldH = Mathf.Max(1.45f, wy);

            string low = ((assetId ?? string.Empty) + "|" + (resourcePath ?? string.Empty)).ToLowerInvariant();
            bool isWall = low.Contains("wall");
            bool useCapsule = !isWall && (low.Contains("pillar") || low.Contains("stalactite"));
            float minHorizontal = Mathf.Min(wx, wz);
            float maxHorizontal = Mathf.Max(wx, wz);

            if (useCapsule && minHorizontal > 0.05f && maxHorizontal <= minHorizontal * 1.28f)
            {
                float worldRadius = Mathf.Clamp(minHorizontal * 0.43f, 0.28f, 3.40f);
                float worldCapH = Mathf.Max(effectiveWorldH, worldRadius * 2f + 0.08f);
                var cap = proxy.AddComponent<CapsuleCollider>();
                cap.direction = 1;
                cap.radius = worldRadius;
                cap.height = worldCapH;
                cap.center = new Vector3(worldLocalCenter.x, bottomY + worldCapH * 0.5f, worldLocalCenter.z);
                return 1;
            }

            float inset = isWall ? 0.88f : 0.86f;
            var box = proxy.AddComponent<BoxCollider>();
            box.size = new Vector3(
                Mathf.Max(0.32f, wx * inset),
                effectiveWorldH,
                Mathf.Max(0.32f, wz * inset));
            box.center = new Vector3(worldLocalCenter.x, bottomY + effectiveWorldH * 0.5f, worldLocalCenter.z);
            return 1;
        }

        private void ClampMagmaCascadeEmission(GameObject cascade, float maxEmissionIntensity)
        {
            if (cascade == null) return;
            var renderers = cascade.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;
                bool changed = false;
                var updated = new Material[mats.Length];
                for (int m = 0; m < mats.Length; m++)
                {
                    var src = mats[m];
                    if (src == null) continue;
                    if (!_clampedMagmaMatCache.TryGetValue(src, out var copy) || copy == null)
                    {
                        string mn = src.name ?? string.Empty;
                        bool isLavaSlot =
                            mn.IndexOf("magma", StringComparison.OrdinalIgnoreCase) >= 0
                            || mn.IndexOf("lava", StringComparison.OrdinalIgnoreCase) >= 0
                            || mn.IndexOf("ember", StringComparison.OrdinalIgnoreCase) >= 0
                            || mn.IndexOf("glow", StringComparison.OrdinalIgnoreCase) >= 0
                            || mn.IndexOf("molten", StringComparison.OrdinalIgnoreCase) >= 0;
                        copy = TrackRuntimeMaterial(new Material(src)
                        {
                            name = (src.name ?? "MagmaCascade") + "_Clamped"
                        });
                        if (copy.HasProperty("_EmissionColor"))
                        {
                            if (isLavaSlot)
                            {
                                Color ec = copy.GetColor("_EmissionColor");
                                float peak = Mathf.Max(ec.r, Mathf.Max(ec.g, ec.b));
                                if (peak > maxEmissionIntensity && peak > 0.001f)
                                {
                                    float s = maxEmissionIntensity / peak;
                                    copy.SetColor("_EmissionColor", new Color(ec.r * s, ec.g * s, ec.b * s, ec.a));
                                }
                            }
                            else
                            {
                                copy.SetColor("_EmissionColor", Color.black);
                                copy.DisableKeyword("_EMISSION");
                            }
                        }
                        _clampedMagmaMatCache[src] = copy;
                        _clampedMagmaMatCache[copy] = copy;
                    }
                    updated[m] = copy;
                    if (copy != src) changed = true;
                }
                if (changed) r.sharedMaterials = updated;
            }
        }

        private static bool IsModularCavernWallAsset(string assetId)
        {
            return string.Equals(assetId, "cav_wall_straight_4m", StringComparison.OrdinalIgnoreCase)
                || string.Equals(assetId, "cav_wall_corner_4m", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsCavernStoneDriveAsset(string assetId)
        {
            return IsModularCavernWallAsset(assetId)
                || string.Equals(assetId, "cav_pillar_stalactite_col", StringComparison.OrdinalIgnoreCase)
                || string.Equals(assetId, "cav_rubble_cavein_skirt", StringComparison.OrdinalIgnoreCase);
        }

        private void NormalizeCavernWallStoneMaterial(GameObject go, bool matchCavernWallAaa = false)
        {
            if (go == null) return;
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                bool changed = false;
                var updated = new Material[mats.Length];
                for (int m = 0; m < mats.Length; m++)
                {
                    var src = mats[m];
                    if (src == null) continue;
                    if (!_normalizedStoneMatCache.TryGetValue(src, out var normalized) || normalized == null)
                    {
                        normalized = TrackRuntimeMaterial(BuildNormalizedCavernWallStoneMaterial(src, matchCavernWallAaa));
                        _normalizedStoneMatCache[src] = normalized;
                        _normalizedStoneMatCache[normalized] = normalized;
                    }
                    updated[m] = normalized;
                    if (normalized != src) changed = true;
                }
                if (changed) r.sharedMaterials = updated;
            }
        }

        private static Material BuildNormalizedCavernWallStoneMaterial(Material src, bool matchCavernWallAaa = false)
        {
            bool isEmissive = src.IsKeywordEnabled("_EMISSION")
                              && src.HasProperty("_EmissionColor")
                              && src.GetColor("_EmissionColor").maxColorComponent > 0.01f;

            Material copy = null;
            bool usingCavernWallAaa = false;
            if (matchCavernWallAaa && !isEmissive)
            {
                Shader wallSh = Resources.Load<Shader>("Shaders/Environment/PD_KharDunCavernWallAAA")
                                ?? Shader.Find("PlanetDiscover/KharDun/CavernWallAAA");
                var strataAlb = Resources.Load<Texture2D>(KharDunCavernEnclosureController.WallStrataAlbedoResource);
                if (wallSh != null && strataAlb != null)
                {
                    var strataNrm = Resources.Load<Texture2D>(KharDunCavernEnclosureController.WallStrataNormalResource);
                    var strataEm = Resources.Load<Texture2D>(KharDunCavernEnclosureController.WallStrataEmissiveResource);
                    copy = new Material(wallSh)
                    {
                        name = (src.name ?? "CavernWall") + "_CavStoneNorm",
                        enableInstancing = true
                    };
                    if (copy.HasProperty("_BaseMap")) copy.SetTexture("_BaseMap", strataAlb);
                    if (copy.HasProperty("_MainTex")) copy.SetTexture("_MainTex", strataAlb);
                    if (strataNrm != null && copy.HasProperty("_BumpMap"))
                    {
                        copy.SetTexture("_BumpMap", strataNrm);
                        if (copy.HasProperty("_BumpScale")) copy.SetFloat("_BumpScale", 1.65f);
                        copy.EnableKeyword("_NORMALMAP");
                    }
                    if (copy.HasProperty("_TriplanarScale")) copy.SetFloat("_TriplanarScale", 0.20f);
                    if (copy.HasProperty("_FloorAOBaseY")) copy.SetFloat("_FloorAOBaseY", 0.85f);
                    if (copy.HasProperty("_FloorAOHeight")) copy.SetFloat("_FloorAOHeight", 1.95f);
                    if (copy.HasProperty("_FloorAOStrength")) copy.SetFloat("_FloorAOStrength", 0.52f);
                    if (copy.HasProperty("_TopRimColor")) copy.SetColor("_TopRimColor", new Color(0.05f, 0.04f, 0.10f, 1f));
                    if (strataEm != null && copy.HasProperty("_EmissionColor"))
                    {
                        copy.EnableKeyword("_EMISSION");
                        copy.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                        if (copy.HasProperty("_EmissionMap")) copy.SetTexture("_EmissionMap", strataEm);
                        copy.SetColor("_EmissionColor", new Color(0.48f, 0.30f, 0.68f, 1f));
                    }
                    usingCavernWallAaa = true;
                }
            }

            if (copy == null)
            {
                copy = new Material(src)
                {
                    name = (src.name ?? "CavernStone") + "_CavStoneNorm"
                };
            }

            bool hadMetallicGlossMap = copy.HasProperty("_MetallicGlossMap") && copy.GetTexture("_MetallicGlossMap") != null;
            if (hadMetallicGlossMap)
            {
                copy.DisableKeyword("_METALLICSPECGLOSSMAP");
                copy.SetTexture("_MetallicGlossMap", null);
            }
            if (copy.HasProperty("_Metallic"))
            {
                float maxMetallic = (usingCavernWallAaa || hadMetallicGlossMap) ? 0.08f : 0.12f;
                float curMetallic = usingCavernWallAaa ? 0.08f : copy.GetFloat("_Metallic");
                copy.SetFloat("_Metallic", Mathf.Min(curMetallic, maxMetallic));
            }
            if (copy.HasProperty("_Smoothness"))
            {
                float maxSmoothness = (usingCavernWallAaa || hadMetallicGlossMap) ? 0.28f : 0.36f;
                float curSmoothness = usingCavernWallAaa ? 0.28f : copy.GetFloat("_Smoothness");
                copy.SetFloat("_Smoothness", Mathf.Min(curSmoothness, maxSmoothness));
            }

            if (!isEmissive && copy.HasProperty("_BaseColor"))
                copy.SetColor("_BaseColor", CavernWallStoneTint);
            if (!isEmissive && copy.HasProperty("_Color"))
                copy.SetColor("_Color", CavernWallStoneTint);
            if (copy.HasProperty("_AmbientFloorColor"))
                copy.SetColor("_AmbientFloorColor", CavernWallAmbientFloorColor);

            return copy;
        }

        private static GameObject ResolveDriveAssetWithFallback(
            string assetId,
            Dictionary<string, GameObject> cache,
            out string resolvedPath)
        {
            resolvedPath = null;
            if (string.IsNullOrEmpty(assetId)) return null;

            string primary = null;
            string fallback = null;
            if (KharDunPhase1DriveAssetCatalog.TryGet(assetId, out var entry) && entry != null)
            {
                primary = entry.ResourcesModelPath;
                fallback = entry.FallbackResourcesPath;
            }
            else
            {
                primary = KharDunPhase1DriveAssetCatalog.GetResourcesPath(assetId);
                fallback = KharDunPhase1DriveAssetCatalog.GetFallbackResourcesPath(assetId);
            }

            if (!string.IsNullOrEmpty(primary))
            {
                if (!cache.TryGetValue(primary, out var p))
                {
                    p = Resources.Load<GameObject>(primary);
                    cache[primary] = p;
                }
                if (p != null) { resolvedPath = primary; return p; }
            }
            if (!string.IsNullOrEmpty(fallback))
            {
                if (!cache.TryGetValue(fallback, out var fb))
                {
                    fb = Resources.Load<GameObject>(fallback);
                    cache[fallback] = fb;
                }
                if (fb != null) { resolvedPath = fallback; return fb; }
            }
            return null;
        }

        private static float ProbeWalkableFloorY(float worldX, float worldZ, float fallbackGridY)
        {
            if (Physics.Raycast(
                new Vector3(worldX, fallbackGridY + 2.8f, worldZ),
                Vector3.down,
                out RaycastHit hit,
                5.6f,
                SolidWorldPropColliders.GroundPickLayerMask,
                QueryTriggerInteraction.Ignore))
            {
                if (hit.normal.y > 0.65f && Mathf.Abs(hit.point.y - fallbackGridY) <= 1.25f)
                    return hit.point.y;
            }
            return fallbackGridY;
        }

        /// <summary>
        /// Aplica colisão sólida sob medida nos itens/props do cenário (Cidade do Koor, Galerias 5× e Cidadela):
        /// - FloorInlay e flora rasteira/cogumelos: permanecem 100% andáveis (zero colisão);
        /// - OverheadArch (portões/arcos): 2 BoxColliders finos APENAS nas colunas laterais externas (vão central 100% livre!);
        /// - Demais itens sólidos (fonte, postes, casas, bancas, balcão, bigorna, bancos, caixotes, estátuas, pilares, cristais):
        ///   CapsuleCollider suave (itens redondos/altos) ou BoxCollider orientado ao giro do prop (edifícios/móveis),
        ///   na layer <see cref="SolidWorldPropColliders.ObstacleLayerName"/> para bloquear corpo sem atrapalhar clique no piso.
        /// </summary>
        public static int ApplySmartSolidPropCollider(GameObject go, KharDunCenarioCPropRole role, string resourcePath)
        {
            if (go == null) return 0;
            StripCollidersSafe(go);

            if (role == KharDunCenarioCPropRole.FloorInlay
                || KharDunCenarioCEpicDressingCatalog.IsWalkableFloraOrMushroomPath(resourcePath))
                return 0;

            if (!TryComputeLocalMeshBounds(go.transform, out Bounds lb))
                return 0;

            Vector3 ls = go.transform.lossyScale;
            float sx = Mathf.Max(1e-4f, Mathf.Abs(ls.x));
            float sy = Mathf.Max(1e-4f, Mathf.Abs(ls.y));
            float sz = Mathf.Max(1e-4f, Mathf.Abs(ls.z));
            float wx = lb.size.x * sx;
            float wy = lb.size.y * sy;
            float wz = lb.size.z * sz;
            if (wx < 0.08f && wz < 0.08f) return 0;

            int obstacleLayer = SolidWorldPropColliders.ObstacleLayerIndex;

            // Pontes/escadas/rampas nunca podem virar OverheadArch oco (só batentes laterais sem deck) nem Box sólido:
            // isso deixava herói, parceiro e inimigos enterrados dentro dos degraus. Cria superfície caminhável na layer 0.
            if (KharDunCenarioCEpicDressingCatalog.IsBridgeOrStairAssetPath(resourcePath))
            {
                if (role == KharDunCenarioCPropRole.OverheadArch)
                {
                    Debug.LogWarning($"[KharDunCenarioCExpansionBuilder] '{go.name}' ({resourcePath}) é ponte/escada/rampa mas veio como OverheadArch — gerando deck caminhável seguro.");
                }
                return AddWalkableBridgeOrStairColliders(go);
            }

            if (role == KharDunCenarioCPropRole.OverheadArch)
            {
                // Arcos e portões monumentais: colisão SOMENTE nas duas colunas externas, deixando ≥60% do vão livre!
                bool wideAlongX = wx >= wz;
                float spanW = wideAlongX ? wx : wz;
                if (spanW < 1.85f) return 0;

                float jambWorldW = Mathf.Clamp(spanW * 0.19f, 0.32f, 0.90f);
                float jambWorldD = Mathf.Clamp((wideAlongX ? wz : wx) * 0.78f, 0.32f, 1.35f);
                float jambWorldH = Mathf.Max(2.2f, wy);

                var jambHost = new GameObject("PD_ArchSideJambs");
                jambHost.transform.SetParent(go.transform, false);
                jambHost.transform.localPosition = Vector3.zero;
                jambHost.transform.localRotation = Quaternion.identity;
                jambHost.transform.localScale = Vector3.one;
                jambHost.layer = obstacleLayer;

                float localH = jambWorldH / sy;
                float centerY = lb.min.y + localH * 0.5f;

                for (int side = -1; side <= 1; side += 2)
                {
                    var box = jambHost.AddComponent<BoxCollider>();
                    if (wideAlongX)
                    {
                        float localW = jambWorldW / sx;
                        float localD = jambWorldD / sz;
                        float offsetX = side * (lb.extents.x - localW * 0.5f);
                        box.size = new Vector3(localW, localH, localD);
                        box.center = new Vector3(lb.center.x + offsetX, centerY, lb.center.z);
                    }
                    else
                    {
                        float localW = jambWorldD / sx;
                        float localD = jambWorldW / sz;
                        float offsetZ = side * (lb.extents.z - localD * 0.5f);
                        box.size = new Vector3(localW, localH, localD);
                        box.center = new Vector3(lb.center.x, centerY, lb.center.z + offsetZ);
                    }
                }
                return 2;
            }

            string low = (resourcePath ?? string.Empty).ToLowerInvariant();
            bool isWall = low.Contains("wall");
            bool isBlockyRockCluster = low.Contains("basalt_columns") || low.Contains("sword_rock");
            bool useCapsule = !isWall && !isBlockyRockCluster && (
                low.Contains("fountain") || low.Contains("lamp") || low.Contains("lantern")
                || low.Contains("pillar") || low.Contains("column") || low.Contains("statue")
                || low.Contains("obelisk") || low.Contains("monument") || low.Contains("astrolabe")
                || low.Contains("armillary") || low.Contains("beacon") || low.Contains("telescope")
                || low.Contains("signpost") || low.Contains("crystal")
                || low.Contains("planter") || low.Contains("basin") || low.Contains("ore_pile"));

            var colHost = new GameObject("PD_SolidPropCol");
            colHost.transform.SetParent(go.transform, false);
            colHost.transform.localPosition = Vector3.zero;
            colHost.transform.localRotation = Quaternion.identity;
            colHost.transform.localScale = Vector3.one;
            colHost.layer = obstacleLayer;

            float effectiveWorldH = Mathf.Max(1.45f, wy);
            float localColH = effectiveWorldH / sy;
            float minHorizontal = Mathf.Min(wx, wz);
            float maxHorizontal = Mathf.Max(wx, wz);

            if (useCapsule && minHorizontal > 0.05f && maxHorizontal <= minHorizontal * 1.28f)
            {
                float footprintFactor = (low.Contains("lamp") || low.Contains("signpost")) ? 0.24f : 0.43f;
                float worldRadius = Mathf.Clamp(minHorizontal * footprintFactor, 0.22f, 3.40f);
                float maxXZ = Mathf.Max(sx, sz);
                var cap = colHost.AddComponent<CapsuleCollider>();
                cap.direction = 1;
                cap.radius = worldRadius / maxXZ;
                float worldCapH = Mathf.Max(effectiveWorldH, worldRadius * 2f + 0.08f);
                cap.height = worldCapH / sy;
                cap.center = new Vector3(lb.center.x, lb.min.y + (worldCapH * 0.5f) / sy, lb.center.z);
                return 1;
            }

            float inset = (low.Contains("building") || low.Contains("stall") || low.Contains("buttress") || low.Contains("ruined"))
                ? 0.80f
                : (isWall ? 0.88f : 0.86f);
            var solidBox = colHost.AddComponent<BoxCollider>();
            solidBox.size = new Vector3(
                Mathf.Max(0.32f / sx, lb.size.x * inset),
                localColH,
                Mathf.Max(0.32f / sz, lb.size.z * inset));
            solidBox.center = new Vector3(lb.center.x, lb.min.y + localColH * 0.5f, lb.center.z);
            return 1;
        }

        private static int AddWalkableBridgeOrStairColliders(GameObject go)
        {
            if (go == null) return 0;
            var filters = go.GetComponentsInChildren<MeshFilter>(true);
            int added = 0;
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                if (mf.GetComponent<SkinnedMeshRenderer>() != null) continue;
                var deckHost = new GameObject("PD_WalkableBridgeDeck");
                deckHost.transform.SetParent(mf.transform, false);
                deckHost.transform.localPosition = Vector3.zero;
                deckHost.transform.localRotation = Quaternion.identity;
                deckHost.transform.localScale = Vector3.one;
                deckHost.layer = 0;
                var mc = deckHost.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = false;
                added++;
            }
            return added;
        }

        private static bool TryComputeLocalMeshBounds(Transform root, out Bounds localBounds)
        {
            localBounds = default;
            if (root == null) return false;
            var filters = root.GetComponentsInChildren<MeshFilter>(true);
            bool any = false;
            Matrix4x4 invRoot = root.worldToLocalMatrix;
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                if (mf.transform.name.IndexOf("PortalVortex", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 toRoot = invRoot * mf.transform.localToWorldMatrix;
                Vector3 c = mb.center;
                Vector3 e = mb.extents;
                for (int ix = -1; ix <= 1; ix += 2)
                for (int iy = -1; iy <= 1; iy += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    Vector3 p = toRoot.MultiplyPoint3x4(new Vector3(c.x + ix * e.x, c.y + iy * e.y, c.z + iz * e.z));
                    if (!any) { localBounds = new Bounds(p, Vector3.zero); any = true; }
                    else localBounds.Encapsulate(p);
                }
            }
            return any && localBounds.size.sqrMagnitude > 1e-6f;
        }

        private static void ScaleAndGroundProp(Transform tr, float targetBottomY, float targetHeightMeters, KharDunCenarioCPropRole role)
        {
            if (tr == null) return;

            if (role == KharDunCenarioCPropRole.FloorInlay)
            {
                // Placas/mosaicos de piso são rasos: escala pela largura horizontal (~3,2 m) em vez da altura Y!
                Physics.SyncTransforms();
                if (TryComputeRendererBounds(tr, out Bounds preB))
                {
                    float curSpan = Mathf.Max(preB.size.x, preB.size.z);
                    if (curSpan > 0.05f)
                    {
                        float factor = Mathf.Clamp(3.2f / curSpan, 0.25f, 3.5f);
                        tr.localScale *= factor;
                    }
                    Physics.SyncTransforms();
                    if (TryComputeRendererBounds(tr, out Bounds postB))
                    {
                        // Nao achata malhas 3D altas (> 0.65m) em panquecas de 14cm; preserva proporcao vertical
                        // e aplica apenas compressao suave (>= 0.55f) em relevos rasos (0.22..0.65m).
                        if (postB.size.y > 0.22f && postB.size.y <= 0.65f)
                        {
                            Vector3 ls = tr.localScale;
                            ls.y *= Mathf.Max(0.55f, 0.22f / postB.size.y);
                            tr.localScale = ls;
                            Physics.SyncTransforms();
                            TryComputeRendererBounds(tr, out postB);
                        }
                        tr.position += new Vector3(0f, targetBottomY - postB.min.y, 0f);
                    }
                }
                return;
            }

            HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(tr, targetHeightMeters);
            Physics.SyncTransforms();
            if (TryComputeRendererBounds(tr, out Bounds b))
                tr.position += new Vector3(0f, targetBottomY - b.min.y, 0f);
        }

        private static bool TryComputeRendererBounds(Transform root, out Bounds bounds)
        {
            bounds = default;
            var rends = root.GetComponentsInChildren<Renderer>(true);
            bool any = false;
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                if (!any) { bounds = rends[i].bounds; any = true; }
                else bounds.Encapsulate(rends[i].bounds);
            }
            return any;
        }

        private static void StripCollidersSafe(GameObject go)
        {
            if (go == null) return;
            var cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                var c = cols[i];
                if (c == null) continue;
                c.enabled = false;
                if (Application.isPlaying) Destroy(c);
                else DestroyImmediate(c);
            }
        }

        private void ApplyCuratedPropPbr(GameObject inst, KharDunCenarioCAssetLibrary library, string assetFileName, string variant)
        {
            if (inst == null || string.IsNullOrEmpty(assetFileName)) return;

            switch (library)
            {
                case KharDunCenarioCAssetLibrary.AureaNexo:
                {
                    if (_aureaLoader == null) _aureaLoader = new AureaNexoAssetSlotLoader();
                    if (!_aureaLoader.ApplyAssetMaterials(inst, assetFileName))
                        AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, assetFileName);
                    EnsureNoMissingOrPinkMaterial(inst, assetFileName);
                    if (assetFileName.Equals("prop_crystal_lantern_cage", StringComparison.OrdinalIgnoreCase))
                        ApplyCrystalLanternCageMaterialOverride(inst, variant);
                    break;
                }

                case KharDunCenarioCAssetLibrary.VaelMoraMapFbx:
                {
                    SetupFbxLodGroupIfNeeded(inst);
                    if (!ApplyVaelMoraMapPiecePbr(inst, assetFileName))
                        AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, assetFileName);
                    break;
                }

                case KharDunCenarioCAssetLibrary.VaelMoraPrefab:
                {
                    SetupFbxLodGroupIfNeeded(inst);
                    EnsureNoMissingOrPinkMaterial(inst, assetFileName);
                    break;
                }

                case KharDunCenarioCAssetLibrary.KharDunNative:
                {
                    string v = string.IsNullOrEmpty(variant) ? "cyan" : variant;
                    if (assetFileName.Equals("prop_crystal_cluster", StringComparison.OrdinalIgnoreCase))
                    {
                        AssignSingleMaterial(inst, KharDunSceneRuntimeController.ResolveCrystalClusterPbrMaterial(v));
                    }
                    else if (assetFileName.Equals("prop_crystal_lantern", StringComparison.OrdinalIgnoreCase))
                    {
                        AssignSingleMaterial(inst, KharDunSceneRuntimeController.ResolveCrystalLanternPbrMaterial(v));
                    }
                    else if (assetFileName.Equals("prop_crystal_pedestal", StringComparison.OrdinalIgnoreCase))
                    {
                        AssignSingleMaterial(inst, KharDunSceneRuntimeController.ResolveCrystalPedestalBasePbrMaterial());
                    }
                    else if (assetFileName.Equals("cavern_light_pillar_4sides", StringComparison.OrdinalIgnoreCase))
                    {
                        ApplyCavernLightPillarMultiSlotPbr(inst, v);
                    }
                    else
                    {
                        var mat = ResolveKharDunNativePropPbr(assetFileName);
                        if (mat != null) AssignSingleMaterial(inst, mat);
                        else AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, assetFileName);
                    }
                    break;
                }

                case KharDunCenarioCAssetLibrary.ShipOrHangar:
                {
                    var mat = ResolveShipOrHangarPropPbr(assetFileName);
                    if (mat != null) AssignSingleMaterial(inst, mat);
                    else AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, assetFileName);
                    break;
                }

                case KharDunCenarioCAssetLibrary.Stage01OrProps:
                {
                    if (assetFileName.StartsWith("prop_orange_crystal", StringComparison.OrdinalIgnoreCase))
                    {
                        AssignSingleMaterial(inst, KharDunSceneRuntimeController.ResolveFacetedCrystalGemPbrMaterial("amber"));
                    }
                    else
                    {
                        var mat = ResolveStage01PropPbr(assetFileName, variant);
                        if (mat != null) AssignSingleMaterial(inst, mat);
                        else AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, assetFileName);
                    }
                    break;
                }
            }
        }

        private void ApplyCavernLightPillarMultiSlotPbr(GameObject inst, string crystalVariant)
        {
            if (inst == null) return;
            var bodyMat = GetOrBuildLightPillarSlotMat(
                "kd_lp_body",
                "Textures/KharDun/khardun_cavern_wall_strata_albedo",
                "Textures/KharDun/cavern_light_pillar_4sides_normal",
                new Color(0.88f, 0.86f, 0.96f, 1f),
                metallic: 0.12f, smoothness: 0.36f, bumpScale: 1.25f);
            var basaltMat = GetOrBuildLightPillarSlotMat(
                "kd_lp_basalt",
                "Textures/KharDun/khardun_cavern_wall_strata_albedo",
                "Textures/KharDun/cavern_light_pillar_4sides_normal",
                new Color(0.56f, 0.54f, 0.66f, 1f),
                metallic: 0.14f, smoothness: 0.32f, bumpScale: 1.25f);
            var recessMat = GetOrBuildLightPillarSlotMat(
                "kd_lp_recess",
                "Textures/KharDun/khardun_cavern_wall_strata_albedo",
                "Textures/KharDun/cavern_light_pillar_4sides_normal",
                new Color(0.46f, 0.48f, 0.58f, 1f),
                metallic: 0.22f, smoothness: 0.40f, bumpScale: 1.15f);
            var giltMat = GetOrBuildLightPillarSlotMat(
                "kd_lp_gilt",
                "Textures/AureaNexo/tex_trim_antique_gold_filigree",
                "Textures/AureaNexo/tex_trim_antique_gold_filigree_normal",
                new Color(1.00f, 0.92f, 0.72f, 1f),
                metallic: 0.86f, smoothness: 0.64f, bumpScale: 1.05f);
            var collarMat = GetOrBuildLightPillarSlotMat(
                "kd_lp_collar",
                "Textures/AureaNexo/tex_trim_antique_gold_filigree",
                "Textures/AureaNexo/tex_trim_antique_gold_filigree_normal",
                new Color(0.88f, 0.86f, 0.80f, 1f),
                metallic: 0.84f, smoothness: 0.62f, bumpScale: 0.95f);
            var crystalMat = KharDunSceneRuntimeController.ResolveFacetedCrystalGemPbrMaterial(
                string.IsNullOrEmpty(crystalVariant) ? "cyan" : crystalVariant);

            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var shared = r.sharedMaterials;
                if (shared == null || shared.Length == 0)
                {
                    if (bodyMat != null) r.sharedMaterial = bodyMat;
                }
                else
                {
                    for (int m = 0; m < shared.Length; m++)
                    {
                        string mn = shared[m] != null ? shared[m].name : string.Empty;
                        string low = mn.ToLowerInvariant();
                        var part = PillarActivationGlow.ClassifyPart(mn);
                        if (part == PillarActivationGlow.StoneEmissionPart.Crystal && crystalMat != null)
                        {
                            shared[m] = crystalMat;
                        }
                        else if (part == PillarActivationGlow.StoneEmissionPart.Trim)
                        {
                            shared[m] = low.Contains("collar") ? collarMat : giltMat;
                        }
                        else if (part == PillarActivationGlow.StoneEmissionPart.Recess && recessMat != null)
                        {
                            shared[m] = recessMat;
                        }
                        else if (low.Contains("basalt") && basaltMat != null)
                        {
                            shared[m] = basaltMat;
                        }
                        else if (bodyMat != null)
                        {
                            shared[m] = bodyMat;
                        }
                    }
                    r.sharedMaterials = shared;
                }
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
        }

        private Material GetOrBuildLightPillarSlotMat(
            string key,
            string albedoRes,
            string normalRes,
            Color baseTint,
            float metallic,
            float smoothness,
            float bumpScale)
        {
            if (_pbrMatCache.TryGetValue(key, out var cached) && cached != null) return cached;
            var alb = Resources.Load<Texture2D>(albedoRes) ?? Resources.Load<Texture2D>("Textures/KharDun/cavern_light_pillar_4sides_albedo");
            var nrm = Resources.Load<Texture2D>(normalRes);
            var mat = TrackRuntimeMaterial(BuildLitMaterial(
                "KD_LightPillar_" + key,
                alb, nrm, null, null,
                baseTint: baseTint,
                metallic: metallic,
                smoothness: smoothness,
                bumpScale: bumpScale,
                emissionColor: null));
            _pbrMatCache[key] = mat;
            return mat;
        }

        private static void AttachCavernLightPillarTipLightIfNeeded(GameObject inst, string resourcePath, string variant)
        {
            if (inst == null || string.IsNullOrEmpty(resourcePath)) return;
            if (resourcePath.IndexOf("cavern_light_pillar_4sides", StringComparison.OrdinalIgnoreCase) < 0) return;
            if (PerformanceProfile.IsLowSpec) return;
            if (inst.transform.Find("Light_LightPillarTipGlow") != null) return;

            if (!TryComputeRendererBounds(inst.transform, out Bounds b)) return;

            bool isViolet = string.Equals(variant, "violet", StringComparison.OrdinalIgnoreCase);
            bool isAmber = string.Equals(variant, "amber", StringComparison.OrdinalIgnoreCase);
            var lg = new GameObject("Light_LightPillarTipGlow");
            lg.transform.SetParent(inst.transform, true);
            lg.transform.position = new Vector3(b.center.x, b.max.y + 0.35f, b.center.z);

            var light = lg.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = isViolet
                ? new Color(0.76f, 0.50f, 1.00f)
                : (isAmber ? new Color(1.00f, 0.72f, 0.34f) : new Color(0.38f, 0.88f, 1.00f));
            light.intensity = 9.5f;
            light.range = 13.5f;
            light.shadows = LightShadows.None;

            var env = lg.AddComponent<KharDunEnvLight>();
            env.LightMode = KharDunEnvLight.Mode.CrystalPulse;
            env.BaseIntensity = 9.5f;
            env.BaseRange = 13.5f;
            env.PulseAmount = 0.14f;
            env.PulseAnchor = inst.transform;
            env.Priority = 1.85f;
            env.AllowShadows = false;
            env.CullDistance = 34f;
        }

        private Texture2D _cachedLanternCageEmissionMask;

        private void ApplyCrystalLanternCageMaterialOverride(GameObject inst, string variant)
        {
            if (inst == null) return;
            string v = string.IsNullOrEmpty(variant) ? "cyan" : variant.ToLowerInvariant();
            string cacheKey = "an_lantern_cage_" + v;
            if (!_pbrMatCache.TryGetValue(cacheKey, out var mat) || mat == null)
            {
                var albedo = Resources.Load<Texture2D>("Textures/AureaNexo/Assets/prop_crystal_lantern_cage_albedo");
                if (albedo == null) return;
                var normal = Resources.Load<Texture2D>("Textures/AureaNexo/Assets/prop_crystal_lantern_cage_normal");
                if (_cachedLanternCageEmissionMask == null)
                    _cachedLanternCageEmissionMask = BuildCrystalLanternEmissionMask(albedo);

                bool isViolet = string.Equals(v, "violet", StringComparison.OrdinalIgnoreCase);
                bool isAmber = string.Equals(v, "amber", StringComparison.OrdinalIgnoreCase);
                bool hasMask = _cachedLanternCageEmissionMask != null;

                // Com _EmissionMap mascarado apenas no frasco/reflexos internos, aplicamos HDR limpo sem lavar o ferro escuro!
                // Em fallback sem ReadPixels (ex.: -nographics), mantém emissão sutil segura para não estourar a gaiola metálica.
                Color emCol = hasMask
                    ? (isViolet
                        ? new Color(1.45f, 0.78f, 2.25f, 1f)
                        : (isAmber ? new Color(2.15f, 1.25f, 0.45f, 1f) : new Color(0.68f, 1.75f, 2.25f, 1f)))
                    : (isViolet
                        ? new Color(0.28f, 0.22f, 0.42f, 1f)
                        : (isAmber ? new Color(0.38f, 0.26f, 0.14f, 1f) : new Color(0.20f, 0.38f, 0.50f, 1f)));

                mat = TrackRuntimeMaterial(BuildLitMaterial(
                    "AN_Epic_CrystalLanternCage_" + v,
                    albedo,
                    normal,
                    metallicGloss: null,
                    emissive: hasMask ? _cachedLanternCageEmissionMask : null,
                    baseTint: Color.white,
                    metallic: 0.28f,
                    smoothness: 0.66f,
                    bumpScale: 1.10f,
                    emissionColor: emCol));

                if (mat != null && mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    mat.SetColor("_EmissionColor", emCol);
                }

                _pbrMatCache[cacheKey] = mat;
            }

            if (mat != null)
                AssignSingleMaterial(inst, mat);
        }

        private static Texture2D BuildCrystalLanternEmissionMask(Texture2D sourceAlbedo)
        {
            if (sourceAlbedo == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return null;

            int w = sourceAlbedo.width;
            int h = sourceAlbedo.height;
            if (w <= 0 || h <= 0) return null;

            RenderTexture prevActive = RenderTexture.active;
            RenderTexture rt = null;
            Texture2D readable = null;
            try
            {
                rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(sourceAlbedo, rt);
                RenderTexture.active = rt;

                readable = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false, linear: false);
                readable.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                var pixels = readable.GetPixels32();

                for (int i = 0; i < pixels.Length; i++)
                {
                    var p = pixels[i];
                    float r = p.r / 255f;
                    float g = p.g / 255f;
                    float b = p.b / 255f;
                    float maxCh = Mathf.Max(r, Mathf.Max(g, b));

                    // Isola tanto o cristal ciano/ametista quanto o núcleo quente-água sem vazar para ferro escuro ou bronze.
                    float satCool = Mathf.Clamp01((b - r - 0.03f) / 0.18f) * Mathf.Clamp01((maxCh - 0.42f) / 0.25f);
                    float iceCore = Mathf.Clamp01((Mathf.Min(g, b) - 0.70f) / 0.18f) * Mathf.Clamp01((b - r + 0.02f) / 0.08f);
                    float mask = Mathf.Max(satCool, iceCore);

                    pixels[i] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(p.r * mask), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(p.g * mask), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(p.b * mask), 0, 255),
                        255);
                }

                var maskTex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: true, linear: false)
                {
                    name = "PD_LanternCage_CrystalEmissionMask",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                maskTex.SetPixels32(pixels);
                maskTex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
                return maskTex;
            }
            catch
            {
                return null;
            }
            finally
            {
                RenderTexture.active = prevActive;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (readable != null)
                {
                    if (Application.isPlaying) Destroy(readable);
                    else DestroyImmediate(readable);
                }
            }
        }

        private static void AttachCrystalLanternCageInnerLightIfNeeded(GameObject inst, string resourcePath, string variant)
        {
            if (inst == null || string.IsNullOrEmpty(resourcePath)) return;
            if (resourcePath.IndexOf("prop_crystal_lantern_cage", StringComparison.OrdinalIgnoreCase) < 0) return;
            if (PerformanceProfile.IsLowSpec) return;
            if (inst.transform.Find("Light_LanternCageCore") != null) return;

            if (!TryComputeRendererBounds(inst.transform, out Bounds b)) return;

            bool isViolet = string.Equals(variant, "violet", StringComparison.OrdinalIgnoreCase);
            bool isAmber = string.Equals(variant, "amber", StringComparison.OrdinalIgnoreCase);
            var lg = new GameObject("Light_LanternCageCore");
            lg.transform.SetParent(inst.transform, true);
            // Núcleo real do frasco cristalino medido em Blender 4.0.2 (z ∈ [0.20, 1.15] sobre altura bruta 2.40m => ~0.30).
            lg.transform.position = new Vector3(b.center.x, b.min.y + b.size.y * 0.30f, b.center.z);

            var light = lg.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = isViolet
                ? new Color(0.76f, 0.54f, 1.00f)
                : (isAmber ? new Color(1.00f, 0.74f, 0.36f) : new Color(0.50f, 0.90f, 1.00f));
            light.intensity = 5.4f;
            light.range = 8.5f;
            light.shadows = LightShadows.None;

            var env = lg.AddComponent<KharDunEnvLight>();
            env.LightMode = KharDunEnvLight.Mode.CrystalPulse;
            env.BaseIntensity = 5.4f;
            env.BaseRange = 8.5f;
            env.PulseAmount = 0.10f;
            env.PulseAnchor = inst.transform;
            env.Priority = 1.65f;
            env.AllowShadows = false;
            env.CullDistance = 30f;
        }

        private static bool IsCrystalBounceAssetPath(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return false;
            return resourcePath.IndexOf("prop_crystal_cluster", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("kd_crystal_iridescent", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("kd_crystal_violet", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("kd_crystal_amber", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("kd_crystal_anu_prism", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("cav_crystal_wall_vein", StringComparison.OrdinalIgnoreCase) >= 0
                || resourcePath.IndexOf("prop_orange_crystal_", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static Color ResolveCrystalBounceColor(string resourcePath, string variant)
        {
            if (string.Equals(variant, "violet", StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrEmpty(resourcePath) && resourcePath.IndexOf("kd_crystal_violet", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return new Color(0.72f, 0.42f, 1.00f);
            }
            if (string.Equals(variant, "amber", StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrEmpty(resourcePath)
                    && (resourcePath.IndexOf("kd_crystal_amber", StringComparison.OrdinalIgnoreCase) >= 0
                        || resourcePath.IndexOf("prop_orange_crystal_", StringComparison.OrdinalIgnoreCase) >= 0)))
            {
                return new Color(1.00f, 0.56f, 0.22f);
            }
            if (!string.IsNullOrEmpty(resourcePath)
                && (resourcePath.IndexOf("kd_crystal_iridescent", StringComparison.OrdinalIgnoreCase) >= 0
                    || resourcePath.IndexOf("kd_crystal_anu_prism", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return new Color(0.48f, 0.86f, 1.00f);
            }
            return new Color(0.36f, 0.86f, 1.00f);
        }

        private static void AttachCrystalBounceLightIfNeeded(
            GameObject inst,
            string resourcePath,
            string variant,
            float intensity = 6.2f,
            float range = 13.0f,
            float priority = 1.55f,
            float cullDistance = 32f)
        {
            if (inst == null || !IsCrystalBounceAssetPath(resourcePath)) return;
            if (PerformanceProfile.IsLowSpec) return;
            if (inst.transform.Find("Light_CrystalBounce") != null) return;
            if (!TryComputeRendererBounds(inst.transform, out Bounds b)) return;

            var lg = new GameObject("Light_CrystalBounce");
            lg.transform.SetParent(inst.transform, true);
            lg.transform.position = new Vector3(b.center.x, Mathf.Max(b.center.y, b.min.y + 1.45f), b.center.z);

            var light = lg.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = ResolveCrystalBounceColor(resourcePath, variant);
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;

            var env = lg.AddComponent<KharDunEnvLight>();
            env.LightMode = KharDunEnvLight.Mode.CrystalPulse;
            env.BaseIntensity = intensity;
            env.BaseRange = range;
            env.PulseAmount = 0.14f;
            env.PulseAnchor = inst.transform;
            env.Priority = priority;
            env.AllowShadows = false;
            env.CullDistance = cullDistance;
        }

        private static void TryAttachMergedStructuralCrystalLight(
            GameObject inst,
            List<Vector3> placedCrystalLights,
            float minDistSq,
            string variant)
        {
            if (inst == null || PerformanceProfile.IsLowSpec) return;
            Vector3 p = inst.transform.position;
            for (int i = 0; i < placedCrystalLights.Count; i++)
            {
                float dx = p.x - placedCrystalLights[i].x;
                float dz = p.z - placedCrystalLights[i].z;
                if (dx * dx + dz * dz < minDistSq) return;
            }
            placedCrystalLights.Add(p);
            AttachCrystalBounceLightIfNeeded(
                inst,
                "cav_crystal_wall_vein",
                variant,
                intensity: 4.5f,
                range: 10.5f,
                priority: 1.25f,
                cullDistance: 30f);
        }

        private Material ResolveKharDunNativePropPbr(string assetFileName)
        {
            string key = "kd_" + assetFileName;
            if (_pbrMatCache.TryGetValue(key, out var cached) && cached != null) return cached;

            var albedo = Resources.Load<Texture2D>("Textures/KharDun/" + assetFileName + "_albedo");
            if (albedo == null) return null;
            var normal = Resources.Load<Texture2D>("Textures/KharDun/" + assetFileName + "_normal");
            var emissive = Resources.Load<Texture2D>("Textures/KharDun/" + assetFileName + "_emissive")
                        ?? Resources.Load<Texture2D>("Textures/KharDun/" + assetFileName + "_emission");
            var metallicMap = Resources.Load<Texture2D>("Textures/KharDun/" + assetFileName + "_metallic_smoothness");

            bool isBioFlora = assetFileName.Contains("mushroom") || assetFileName.Contains("flora");
            // Nunca aplica _EMISSION chapada sem _EmissionMap (deixava o pilar/flora inteiro chapado sem sombra nem textura).
            Texture2D effectiveEmissive = emissive ?? (isBioFlora ? albedo : null);
            Color? emColor = emissive != null
                ? new Color(1.35f, 1.45f, 1.65f, 1f)
                : (isBioFlora ? new Color(0.14f, 0.42f, 0.50f, 1f) : (Color?)null);

            var mat = TrackRuntimeMaterial(BuildLitMaterial(
                "KD_Epic_" + assetFileName,
                albedo, normal, metallicMap, effectiveEmissive,
                baseTint: new Color(0.92f, 0.92f, 0.96f, 1f),
                metallic: isBioFlora ? 0.04f : 0.16f,
                smoothness: isBioFlora ? 0.42f : 0.36f,
                bumpScale: 1.15f,
                emissionColor: emColor));

            _pbrMatCache[key] = mat;
            return mat;
        }

        private Material ResolveShipOrHangarPropPbr(string assetFileName)
        {
            string key = "sh_" + assetFileName;
            if (_pbrMatCache.TryGetValue(key, out var cached) && cached != null) return cached;

            string prefix = null;
            if (Resources.Load<Texture2D>("Textures/Ship/" + assetFileName + "_albedo") != null)
            {
                prefix = "Textures/Ship/" + assetFileName;
            }
            else if (assetFileName.StartsWith("hangar_", StringComparison.OrdinalIgnoreCase))
            {
                string shortName = assetFileName.Substring("hangar_".Length);
                if (Resources.Load<Texture2D>("Textures/Hangar/hangar_prop_" + shortName + "_albedo") != null)
                    prefix = "Textures/Hangar/hangar_prop_" + shortName;
                else if (Resources.Load<Texture2D>("Textures/Hangar/" + assetFileName + "_albedo") != null)
                    prefix = "Textures/Hangar/" + assetFileName;
            }

            if (prefix == null) return null;

            var albedo = Resources.Load<Texture2D>(prefix + "_albedo");
            var normal = Resources.Load<Texture2D>(prefix + "_normal");
            var metallic = Resources.Load<Texture2D>(prefix + "_metallic");
            var emissive = Resources.Load<Texture2D>(prefix + "_emissive");

            var mat = TrackRuntimeMaterial(BuildLitMaterial(
                "SH_Epic_" + assetFileName,
                albedo, normal, metallic, emissive,
                baseTint: new Color(0.94f, 0.92f, 0.90f, 1f),
                metallic: metallic != null ? 0.78f : 0.45f,
                smoothness: 0.54f,
                bumpScale: 1.05f,
                emissionColor: emissive != null ? new Color(1.45f, 1.15f, 0.75f, 1f) : (Color?)null));

            _pbrMatCache[key] = mat;
            return mat;
        }

        private Material ResolveStage01PropPbr(string assetFileName, string variant)
        {
            string key = "s1_" + assetFileName + "_" + (variant ?? "");
            if (_pbrMatCache.TryGetValue(key, out var cached) && cached != null) return cached;

            var albedo = Resources.Load<Texture2D>("Textures/Stage01Props/" + assetFileName + "_albedo");
            if (albedo == null) return null;

            bool isViolet = string.Equals(variant, "violet", StringComparison.OrdinalIgnoreCase);
            bool isBio = assetFileName.Contains("mushroom") || assetFileName.Contains("flower");
            Color? em = isBio
                ? (isViolet ? new Color(0.42f, 0.16f, 0.65f, 1f) : new Color(0.10f, 0.45f, 0.52f, 1f))
                : (Color?)null;

            var mat = TrackRuntimeMaterial(BuildLitMaterial(
                "S1_Epic_" + assetFileName,
                albedo, null, null, isBio ? albedo : null,
                baseTint: Color.white,
                metallic: 0.06f,
                smoothness: isBio ? 0.52f : 0.34f,
                bumpScale: 1.0f,
                emissionColor: em));

            _pbrMatCache[key] = mat;
            return mat;
        }

        private bool ApplyVaelMoraMapPiecePbr(GameObject go, string pieceId)
        {
            string key = "vm_" + pieceId;
            if (!_pbrMatCache.TryGetValue(key, out var mat) || mat == null)
            {
                const string dir = "Textures/VaelMora/Map/";
                var albedo = Resources.Load<Texture2D>(dir + pieceId + "_albedo");
                if (albedo == null) return false;
                var normal = Resources.Load<Texture2D>(dir + pieceId + "_normal");
                var mask = Resources.Load<Texture2D>(dir + pieceId + "_mask");
                var emit = Resources.Load<Texture2D>(dir + pieceId + "_emit");

                // Pedra esculpida fosca (<= 0.36f) — evita brilho plastico quando ha *_mask
                mat = TrackRuntimeMaterial(BuildLitMaterial(
                    "VM_Epic_" + pieceId,
                    albedo, normal, mask, emit,
                    baseTint: new Color(0.90f, 0.90f, 0.95f, 1f),
                    metallic: mask != null ? 0.22f : 0.12f,
                    smoothness: 0.34f,
                    bumpScale: 1.05f,
                    emissionColor: emit != null ? new Color(1.35f, 1.45f, 1.55f, 1f) : (Color?)null));

                _pbrMatCache[key] = mat;
            }
            AssignSingleMaterial(go, mat);
            return true;
        }

        private static Material BuildLitMaterial(
            string matName,
            Texture2D albedo,
            Texture2D normal,
            Texture2D metallicGloss,
            Texture2D emissive,
            Color baseTint,
            float metallic,
            float smoothness,
            float bumpScale,
            Color? emissionColor)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(sh) { name = matName, enableInstancing = true };

            if (albedo != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseTint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseTint);

            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (metallicGloss != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", metallicGloss);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

            if (emissionColor.HasValue && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (emissive != null && mat.HasProperty("_EmissionMap"))
                    mat.SetTexture("_EmissionMap", emissive);
                mat.SetColor("_EmissionColor", emissionColor.Value);
            }

            return mat;
        }

        private static void AssignSingleMaterial(GameObject go, Material mat)
        {
            if (go == null || mat == null) return;
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var shared = r.sharedMaterials;
                if (shared == null || shared.Length <= 1)
                {
                    r.sharedMaterial = mat;
                }
                else
                {
                    for (int m = 0; m < shared.Length; m++) shared[m] = mat;
                    r.sharedMaterials = shared;
                }
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
        }

        private static bool IsUntexturedWhiteMaterial(Material sm)
        {
            if (sm == null) return false;
            Texture baseTex = sm.HasProperty(PropBaseMap) ? sm.GetTexture(PropBaseMap) : null;
            Texture mainTex = sm.HasProperty(PropMainTex) ? sm.GetTexture(PropMainTex) : null;
            if (baseTex != null || mainTex != null) return false;

            Color c = sm.HasProperty(PropBaseColor)
                ? sm.GetColor(PropBaseColor)
                : (sm.HasProperty(PropColor) ? sm.GetColor(PropColor) : Color.white);
            return c.r >= 0.80f && c.g >= 0.80f && c.b >= 0.80f;
        }

        private static void EnsureNoMissingOrPinkMaterial(GameObject go, string hint)
        {
            if (go == null) return;
            bool anyBroken = false;
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) { anyBroken = true; break; }
                for (int m = 0; m < mats.Length; m++)
                {
                    Material sm = mats[m];
                    bool missingShader = sm == null || sm.shader == null
                        || sm.shader.name.Contains("Error")
                        || !sm.shader.isSupported;
                    if (missingShader || IsUntexturedWhiteMaterial(sm))
                    {
                        anyBroken = true;
                        break;
                    }
                }
                if (anyBroken) break;
            }
            if (anyBroken)
                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(go, hint);
        }

        private static void SetupFbxLodGroupIfNeeded(GameObject go)
        {
            if (go == null || go.GetComponent<LODGroup>() != null) return;
            var lod0 = new List<Renderer>();
            var lod1 = new List<Renderer>();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (r.name.EndsWith("_LOD0", StringComparison.Ordinal)) lod0.Add(r);
                else if (r.name.EndsWith("_LOD1", StringComparison.Ordinal)) lod1.Add(r);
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

        private static Material CreateCavernStoneFloorMaterial(out bool usedCustomShader)
        {
            Shader custom = Resources.Load<Shader>("Shaders/Environment/PD_KharDunCavernFloorAAA") ?? Shader.Find(CavernFloorShaderName);
            usedCustomShader = custom != null;
            Shader sh = custom ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(sh) { name = custom != null ? "Mat_Cavern5x_StoneFloor_AAA" : "Mat_Cavern5x_StoneFloor", enableInstancing = true };

            var alb = Resources.Load<Texture2D>("Textures/KharDun/khardun_cavern_floor_stone_albedo");
            var nrm = Resources.Load<Texture2D>("Textures/KharDun/khardun_cavern_floor_stone_normal");
            var strataAlb = Resources.Load<Texture2D>("Textures/KharDun/khardun_cavern_wall_strata_albedo");
            var strataNrm = Resources.Load<Texture2D>("Textures/KharDun/khardun_cavern_wall_strata_normal");
            var mossAlb = Resources.Load<Texture2D>("Textures/Environment/HorizonAAA/tex_aaa_mossy_shore_earth");
            var mossNrm = Resources.Load<Texture2D>("Textures/Environment/HorizonAAA/tex_aaa_mossy_shore_earth_normal");
            var scorchAlb = Resources.Load<Texture2D>("Textures/Environment/HorizonAAA/tex_aaa_volcanic_slag_ash");
            var scorchNrm = Resources.Load<Texture2D>("Textures/Environment/HorizonAAA/tex_aaa_volcanic_slag_ash_normal");

            if (alb != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alb);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", alb);
                if (mat.HasProperty("_DryStoneMap")) mat.SetTexture("_DryStoneMap", alb);
            }
            if (nrm != null && mat.HasProperty("_DryStoneNormal"))
                mat.SetTexture("_DryStoneNormal", nrm);

            var resolvedMossAlb = mossAlb ?? alb;
            var resolvedMossNrm = mossNrm ?? nrm;
            if (resolvedMossAlb != null && mat.HasProperty("_WetMossMap"))
                mat.SetTexture("_WetMossMap", resolvedMossAlb);
            if (resolvedMossNrm != null && mat.HasProperty("_WetMossNormal"))
                mat.SetTexture("_WetMossNormal", resolvedMossNrm);

            var resolvedRubbleAlb = strataAlb ?? alb;
            var resolvedRubbleNrm = strataNrm ?? nrm;
            if (resolvedRubbleAlb != null && mat.HasProperty("_RubbleMap"))
                mat.SetTexture("_RubbleMap", resolvedRubbleAlb);
            if (resolvedRubbleNrm != null && mat.HasProperty("_RubbleNormal"))
                mat.SetTexture("_RubbleNormal", resolvedRubbleNrm);

            var resolvedScorchAlb = scorchAlb ?? strataAlb ?? alb;
            var resolvedScorchNrm = scorchNrm ?? strataNrm ?? nrm;
            if (resolvedScorchAlb != null && mat.HasProperty("_ScorchMap"))
                mat.SetTexture("_ScorchMap", resolvedScorchAlb);
            if (resolvedScorchNrm != null && mat.HasProperty("_ScorchNormal"))
                mat.SetTexture("_ScorchNormal", resolvedScorchNrm);

            Color tint = new Color(0.84f, 0.86f, 0.92f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (usedCustomShader)
            {
                if (mat.HasProperty("_CavernTint")) mat.SetColor("_CavernTint", Color.white);
                if (mossAlb != null && mat.HasProperty("_WetMossTint"))
                    mat.SetColor("_WetMossTint", new Color(0.76f, 0.88f, 0.72f, 1f));
                if (scorchAlb != null && mat.HasProperty("_ScorchTint"))
                    mat.SetColor("_ScorchTint", new Color(0.86f, 0.80f, 0.84f, 1f));
                if (mat.HasProperty("_PuddleMaxY")) mat.SetFloat("_PuddleMaxY", 0.56f);
            }
            else
            {
                if (nrm != null && mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", nrm);
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.35f);
                    mat.EnableKeyword("_NORMALMAP");
                }
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.34f);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.08f);
            }
            return mat;
        }

        private static Material CreateBossCitadelFloorMaterial(out bool usedCustomShader)
        {
            var mat = CreateCavernStoneFloorMaterial(out usedCustomShader);
            mat.name = usedCustomShader ? "Mat_Cavern5x_BossCitadelFloor_AAA" : "Mat_Cavern5x_BossCitadelFloor";
            Color tint = new Color(0.80f, 0.74f, 0.88f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (usedCustomShader)
            {
                if (mat.HasProperty("_CavernTint")) mat.SetColor("_CavernTint", Color.white);
                if (mat.HasProperty("_MineralGlowColor")) mat.SetColor("_MineralGlowColor", new Color(0.92f, 0.34f, 0.16f, 1f));
                if (mat.HasProperty("_MineralGlowStrength")) mat.SetFloat("_MineralGlowStrength", 0.62f);
                if (mat.HasProperty("_ScorchSmoothness")) mat.SetFloat("_ScorchSmoothness", 0.40f);
                if (mat.HasProperty("_PuddleStrength")) mat.SetFloat("_PuddleStrength", 0.46f);
            }
            else
            {
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.42f);
            }
            return mat;
        }

        private static Material CreateMagmaRiftMaterial()
        {
            Shader magmaSh = Resources.Load<Shader>("Shaders/Environment/PD_KharDunMagma") ?? Shader.Find("PlanetDiscover/KharDun/Magma");
            if (magmaSh != null)
            {
                var magmaMat = new Material(magmaSh) { name = "Mat_Cavern5x_MagmaRift_AAA", enableInstancing = true };
                var rockAlb = Resources.Load<Texture2D>("Textures/KharDun/khardun_cavern_wall_strata_albedo");
                if (rockAlb != null && magmaMat.HasProperty("_BaseMap"))
                    magmaMat.SetTexture("_BaseMap", rockAlb);
                return magmaMat;
            }

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(sh) { name = "Mat_Cavern5x_MagmaRift", enableInstancing = true };
            Color baseCol = new Color(0.45f, 0.12f, 0.04f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseCol);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.72f);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                mat.SetColor("_EmissionColor", new Color(2.60f, 0.78f, 0.14f, 1f));
            }
            return mat;
        }

        private static void AddQuad(
            List<Vector3> verts, List<Vector2> uvs, List<int> tris,
            Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3,
            float uvScale, bool horizontal)
        {
            int i0 = verts.Count;
            verts.Add(v0); verts.Add(v1); verts.Add(v2); verts.Add(v3);
            if (horizontal)
            {
                uvs.Add(new Vector2(v0.x * uvScale, v0.z * uvScale));
                uvs.Add(new Vector2(v1.x * uvScale, v1.z * uvScale));
                uvs.Add(new Vector2(v2.x * uvScale, v2.z * uvScale));
                uvs.Add(new Vector2(v3.x * uvScale, v3.z * uvScale));
            }
            else
            {
                float u0 = (v0.x + v0.z) * uvScale;
                float u1 = (v3.x + v3.z) * uvScale;
                uvs.Add(new Vector2(u0, v0.y * uvScale));
                uvs.Add(new Vector2(u0, v1.y * uvScale));
                uvs.Add(new Vector2(u1, v2.y * uvScale));
                uvs.Add(new Vector2(u1, v3.y * uvScale));
            }
            tris.Add(i0 + 0); tris.Add(i0 + 1); tris.Add(i0 + 2);
            tris.Add(i0 + 0); tris.Add(i0 + 2); tris.Add(i0 + 3);
        }
    }
}
