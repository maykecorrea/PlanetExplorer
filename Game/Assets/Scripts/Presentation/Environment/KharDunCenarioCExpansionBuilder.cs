using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Construtor runtime AAA da expansão 5× do Cenário C de Khar-Dûn (180×74 = 288 m × 118,4 m):
    /// 1) Remove o Boss do antigo ponto curto (antiga câmara oeste vira "Salão dos Ecos" abrindo passagem ampla);
    /// 2) Remove paredes/rochas assadas da antiga borda oeste que bloqueavam a passagem para as profundezas 5×;
    /// 3) Gera pisos 3D de pedra detalhada (albedo + normal + tangentes + MeshCollider + degraus) para toda a
    ///    área expandida 5× e a nova Fenda de Magma na Cidadela Final;
    /// 4) Reposiciona os sockets do Boss, Auto-Checkpoint de entrada, Fenda de Magma, Galeria Desabando,
    ///    luzes de luta e pilares dos 2 portões lá no EXTREMO FINAL Oeste da fase;
    /// 5) Instancia todos os novos sockets (E6..E15, Generais Profundos, 4 novos Baús), visuais 3D dos inimigos
    ///    e ambientação AAA (arcos monumentais, cristais luminosos com textura, lanternas e luzes de caverna).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KharDunCenarioCExpansionBuilder : MonoBehaviour
    {
        public const string RootName = "KharDun_CenarioC_5xExpansion";
        public const int FloorChunkCells = 24;

        public int BuiltFloorChunkCount { get; private set; }
        public int SpawnedExpansionEnemyCount { get; private set; }
        public int SpawnedExpansionPropCount { get; private set; }
        public bool BossRelocatedToFarEnd { get; private set; }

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
            // 1. Abre a antiga parede oeste da cena assada e desativa qualquer Boss assado no ponto antigo
            ClearLegacyWesternBoundaryAndOldBoss(grid);

            // 2. Constrói pisos 3D detalhados + degraus + Fenda de Magma no extremo final da caverna 5×
            Material floorMat = CreateCavernStoneFloorMaterial();
            Material bossFloorMat = CreateBossCitadelFloorMaterial();
            Material magmaMat = CreateMagmaRiftMaterial();
            BuildExpandedFloorChunks(grid, floorMat, bossFloorMat);
            BuildFinalMagmaRiftFloor(grid, magmaMat);

            // 3. Reposiciona sockets do Boss / Checkpoint / Magma / Galeria para o EXTREMO OESTE e cria os novos sockets 5×
            Transform socketsRoot = runtime != null ? runtime.GetSocketsRoot()?.transform : null;
            if (socketsRoot == null)
            {
                var srGo = GameObject.Find("06_Gameplay_Sockets_And_Triggers") ?? new GameObject("06_Gameplay_Sockets_And_Triggers");
                socketsRoot = srGo.transform;
            }
            SyncSocketsAndSpawnExpansionEnemies(socketsRoot, grid);

            // 4. Reposiciona luzes da arena do Boss e pilares dos 2 portões para a nova Cidadela Final
            RelocateAndRebuildBossCitadelLightingAndPylons(grid);

            // 5. Ambientação AAA nas novas galerias 5× (arcos, cristais luminosos, lanternas, pilares e pontos de luz)
            DressExpandedCavernGalleries(grid);

            Physics.SyncTransforms();
        }

        private static void ClearLegacyWesternBoundaryAndOldBoss(KharDunCenarioCGridData grid)
        {
            // Esconde malhas assadas de parede/magma da planta antiga 60×44:
            // o KharDunCavernEnclosureController recria TODOS os paredões (detalhados, com tangentes e textura seamless)
            // para toda a planta 180×74, e este construtor cria a nova Fenda de Magma lá no final oeste!
            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                var tr = allTransforms[i];
                if (tr == null || !tr.gameObject.activeInHierarchy) continue;
                string n = tr.name;

                // Desativa estáticos assados de CavernRock e MagmaRift antigos
                if (n.StartsWith("CavC_CavernRock_", StringComparison.Ordinal) ||
                    n.StartsWith("CavC_MagmaRift", StringComparison.Ordinal))
                {
                    tr.gameObject.SetActive(false);
                    continue;
                }

                // Desativa o visual assado do Boss que estava no ponto antigo (X≈13.6, Z≈36.0)
                if (KharDunCrabRules.IsBossCrabName(n) && tr.position.x > -40f)
                {
                    tr.gameObject.SetActive(false);
                    continue;
                }

                // Anel de bordas assado da planta 60×44 (Edge_*): são blocos de 12-14 m esticados na vertical (escala não
                // uniforme) pensados para ficar FORA do mapa antigo. Na planta 5× (X -192..96, Z -24..94) o anel antigo cai
                // dentro das galerias novas: o bloco gigante escuro com fendas brilhantes. Os paredões novos já são
                // recriados pelo KharDunCavernEnclosureController, então o anel antigo some se tocar chão andável.
                if (IsLegacyBakedEdgeRing(n) && LegacyEdgeIntrudesWalkable(tr, grid))
                {
                    tr.gameObject.SetActive(false);
                    continue;
                }

                // Desativa props de parede/pilares antigos que agora ficam dentro de passagens andáveis abertas
                bool isLegacyBlockerProp =
                    n.StartsWith("cave_wall_", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("prop_fissured_cliff_block", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("prop_cliff_ledge_block", StringComparison.OrdinalIgnoreCase) ||
                    n.StartsWith("BossGate0_Pylon", StringComparison.Ordinal) ||
                    n.StartsWith("BossGate1_Pylon", StringComparison.Ordinal);

                if (isLegacyBlockerProp)
                {
                    Vector3 p = tr.position;
                    // Antiga borda oeste aberta para a expansão 5× (X <= 6.5m) ou qualquer prop que agora caia sobre chão andável
                    if (p.x <= 6.5f)
                    {
                        tr.gameObject.SetActive(false);
                        continue;
                    }
                    if (KharDunCenarioCGridData.TryWorldToCell(p.x, p.z, out int gx, out int gy))
                    {
                        if (grid.Walkable[gx, gy] || n.StartsWith("BossGate", StringComparison.Ordinal))
                            tr.gameObject.SetActive(false);
                    }
                }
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

        private static bool LegacyEdgeIntrudesWalkable(Transform root, KharDunCenarioCGridData grid)
        {
            if (root == null || grid == null) return false;
            var renderers = root.GetComponentsInChildren<Renderer>(false);
            if (renderers.Length == 0) return false;
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return BoundsTouchWalkable(b, grid, LegacyEdgeWalkableMarginMeters);
        }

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
                TryEmitFloorChunk(root, grid, x0, x1, y0, y1, bossOnly: false, floorMat, $"Floor5x_{cx:00}_{cy:00}");
                TryEmitFloorChunk(root, grid, x0, x1, y0, y1, bossOnly: true, bossFloorMat, $"BossFloor5x_{cx:00}_{cy:00}");
            }
        }

        private void TryEmitFloorChunk(
            Transform parent,
            KharDunCenarioCGridData grid,
            int x0, int x1, int y0, int y1,
            bool bossOnly,
            Material mat,
            string goName)
        {
            var verts = new List<Vector3>(1024);
            var uvs = new List<Vector2>(1024);
            var tris = new List<int>(2048);

            const float ts = KharDunCenarioCGridData.TileSizeMeters;
            const float uvScale = 0.24f;
            const float skirtDepth = 1.6f;

            for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
            {
                if (!grid.Walkable[x, y]) continue;
                if (KharDunCenarioCGridData.IsInsideLegacyBakedFloor(x, y)) continue;

                bool isBossTile = grid.Kinds[x, y] == KharDunCenarioCTileKind.BossArena;
                if (isBossTile != bossOnly) continue;

                float wx0 = KharDunCenarioCGridData.WorldOriginX + x * ts;
                float wx1 = wx0 + ts;
                float wz0 = KharDunCenarioCGridData.WorldOriginZ + (KharDunCenarioCGridData.Height - 1 - y) * ts;
                float wz1 = wz0 + ts;
                float topY = grid.GetWorldYAt(x, y);

                // Face superior do piso andável
                AddQuad(verts, uvs, tris,
                    new Vector3(wx0, topY, wz0),
                    new Vector3(wx0, topY, wz1),
                    new Vector3(wx1, topY, wz1),
                    new Vector3(wx1, topY, wz0),
                    uvScale, horizontal: true);

                // Saias verticais em degraus e bordas de precipício (zero frestas entre níveis!)
                EmitStepSkirtIfLower(verts, uvs, tris, grid, x, y, x - 1, y,
                    new Vector3(wx0, topY, wz1), new Vector3(wx0, topY, wz0), topY, skirtDepth, uvScale);
                EmitStepSkirtIfLower(verts, uvs, tris, grid, x, y, x + 1, y,
                    new Vector3(wx1, topY, wz0), new Vector3(wx1, topY, wz1), topY, skirtDepth, uvScale);
                EmitStepSkirtIfLower(verts, uvs, tris, grid, x, y, x, y - 1,
                    new Vector3(wx1, topY, wz1), new Vector3(wx0, topY, wz1), topY, skirtDepth, uvScale);
                EmitStepSkirtIfLower(verts, uvs, tris, grid, x, y, x, y + 1,
                    new Vector3(wx0, topY, wz0), new Vector3(wx1, topY, wz0), topY, skirtDepth, uvScale);
            }

            if (verts.Count == 0) return;

            var mesh = new Mesh
            {
                name = goName + "_Mesh",
                indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            var go = new GameObject(goName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            BuiltFloorChunkCount++;
        }

        private static void EmitStepSkirtIfLower(
            List<Vector3> verts, List<Vector2> uvs, List<int> tris,
            KharDunCenarioCGridData grid, int x, int y, int nx, int ny,
            Vector3 topA, Vector3 topB, float topY, float skirtDepth, float uvScale)
        {
            float neighborY;
            if (!grid.InBounds(nx, ny))
                neighborY = topY - skirtDepth;
            else if (grid.Kinds[nx, ny] == KharDunCenarioCTileKind.CavernRock)
                return; // Parede rochosa alta já fecha este lado
            else
                neighborY = grid.GetWorldYAt(nx, ny);

            if (neighborY >= topY - 0.02f) return;
            float botY = Mathf.Min(neighborY - 0.15f, topY - 0.55f);
            AddQuad(verts, uvs, tris,
                new Vector3(topA.x, botY, topA.z),
                topA,
                topB,
                new Vector3(topB.x, botY, topB.z),
                uvScale, horizontal: false);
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
                      ?? Resources.Load<GameObject>("Models/Props/treasure_chest_anu")
                      ?? Resources.Load<GameObject>("Models/Stage01Props/treasure_chest_anu");
            if (prefab == null) return;

            var inst = Instantiate(prefab, pos, rot, parent);
            inst.name = "treasure_chest_anu";
            TreasureChestModelFit.ApplyUniformWorldScale(inst.transform, TreasureChestModelFit.CommonWorldScale);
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

            float targetH = def.Category == KharDunCenarioCSocketCategory.MiniBoss
                ? (KharDunCrabRules.IsScarabGeneralName(assetId) ? 2.85f : 3.25f)
                : (KharDunCrabRules.IsCommonCrabName(assetId) ? 1.55f : 2.15f);
            HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(inst.transform, targetH);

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

            // Cria pilares monumentais ladeando os 2 portões da nova Cidadela Final
            var pylonsRoot = new GameObject("Cavern5x_FinalBossGatePylons").transform;
            pylonsRoot.SetParent(transform, false);
            var pillarPrefab = Resources.Load<GameObject>("Models/KharDun/prop_crystal_pedestal")
                               ?? Resources.Load<GameObject>("Models/KharDun/prop_crystal_lantern");
            for (int i = 0; i < KharDunCenarioCGridData.BossArenaGateCount; i++)
            {
                KharDunCenarioCGridData.GetBossArenaGate(i, out int gx0, out int gy0, out int gx1, out int gy1);
                float gxW = KharDunCenarioCGridData.GridToWorldX(gx0) + 0.35f;
                float zNorth = KharDunCenarioCGridData.GridToWorldZ(gy0) + 1.15f;
                float zSouth = KharDunCenarioCGridData.GridToWorldZ(gy1) - 1.15f;
                float py = grid.GetWorldYAt(gx0, (gy0 + gy1) / 2);

                SpawnGatePylon(pylonsRoot, pillarPrefab, $"BossGate{i}_Pylon_North", new Vector3(gxW, py, zNorth));
                SpawnGatePylon(pylonsRoot, pillarPrefab, $"BossGate{i}_Pylon_South", new Vector3(gxW, py, zSouth));
            }
        }

        private static void MoveNamedLight(string lightName, Vector3 newPos)
        {
            var go = GameObject.Find(lightName);
            if (go != null) go.transform.position = newPos;
        }

        private void SpawnGatePylon(Transform parent, GameObject prefab, string name, Vector3 pos)
        {
            GameObject go;
            if (prefab != null)
            {
                go = Instantiate(prefab, pos, Quaternion.identity, parent);
                go.name = name;
                HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(go.transform, 3.6f);
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = name;
                go.transform.SetParent(parent, false);
                go.transform.position = pos + Vector3.up * 1.8f;
                go.transform.localScale = new Vector3(0.85f, 1.8f, 0.85f);
            }
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
                if (c != null) c.enabled = false;
            SpawnedExpansionPropCount++;
        }

        private void DressExpandedCavernGalleries(KharDunCenarioCGridData grid)
        {
            var dressRoot = new GameObject("Cavern5x_EnvironmentalDressing").transform;
            dressRoot.SetParent(transform, false);

            var crystalPrefab = Resources.Load<GameObject>("Models/KharDun/prop_crystal_cluster");
            var lanternPrefab = Resources.Load<GameObject>("Models/KharDun/prop_crystal_lantern");
            var pedestalPrefab = Resources.Load<GameObject>("Models/KharDun/prop_crystal_pedestal");
            var archPrefab = Resources.Load<GameObject>("Models/KharDun/cave_entrance_arch_khardun");

            // 1) Arcos monumentais nas 2 grandes travessias (saída do Salão dos Ecos e entrada da Cidadela Final)
            if (archPrefab != null)
            {
                SpawnMonumentalArch(dressRoot, archPrefab, "Arch_GatewayToDeepCaverns", grid, 118, 36, 90f, 8.5f);
                SpawnMonumentalArch(dressRoot, archPrefab, "Arch_GatewayToCrystalAbyss", grid, 72, 36, 90f, 8.2f);
                SpawnMonumentalArch(dressRoot, archPrefab, "Arch_GatewayToFinalCitadel", grid, 26, 35, 90f, 9.2f);
            }

            // 2) Aglomerados de cristais brilhantes encostados nas paredes (NUNCA bloqueando caminhos!)
            var crystalSpots = new (int gx, int gy, float scale, string variant)[]
            {
                // Transição do Salão dos Ecos -> Galerias das Águas
                (117, 31, 2.3f, "cyan"), (117, 41, 2.1f, "cyan"),
                (112, 27, 2.5f, "cyan"), (112, 45, 2.4f, "cyan"),
                // Ala Norte Alagada
                (108,  9, 2.6f, "cyan"), ( 92,  9, 2.4f, "cyan"), ( 80, 10, 2.2f, "violet"),
                (108, 22, 2.0f, "cyan"), ( 84, 22, 2.2f, "cyan"),
                // Salão Central das Águas Subterrâneas
                ( 90, 28, 2.5f, "cyan"), (110, 44, 2.3f, "cyan"), ( 89, 44, 2.4f, "violet"),
                // Ala Sul Submersa
                (108, 50, 2.4f, "cyan"), ( 92, 64, 2.6f, "violet"), ( 78, 51, 2.3f, "cyan"),
                (108, 64, 2.1f, "amber"),
                // Ponte & Câmara dos Cristais Gigantes
                ( 65, 29, 2.9f, "violet"), ( 47, 29, 2.8f, "cyan"), ( 65, 43, 2.7f, "cyan"), ( 47, 43, 2.9f, "violet"),
                // Galeria Cristalina Norte
                ( 62,  9, 2.8f, "violet"), ( 48,  9, 2.6f, "cyan"), ( 34, 10, 2.5f, "violet"),
                ( 62, 23, 2.3f, "cyan"),
                // Lago Subterrâneo Sul
                ( 62, 49, 2.5f, "cyan"), ( 48, 64, 2.7f, "cyan"), ( 34, 63, 2.5f, "violet"),
                // Avenida do Colosso & Vestíbulo Final
                ( 32, 32, 2.6f, "violet"), ( 32, 40, 2.6f, "violet"),
                ( 24, 30, 2.4f, "amber"),  ( 24, 41, 2.4f, "amber"),
                // Bordas da Cidadela Final do Boss
                ( 18, 17, 2.8f, "violet"), (  5, 17, 2.8f, "cyan"),
                ( 18, 55, 2.8f, "violet"), (  6, 55, 2.6f, "amber"),
            };

            if (crystalPrefab != null)
            {
                for (int i = 0; i < crystalSpots.Length; i++)
                {
                    var sp = crystalSpots[i];
                    if (!grid.InBounds(sp.gx, sp.gy)) continue;
                    Vector3 pos = new Vector3(
                        KharDunCenarioCGridData.GridToWorldX(sp.gx),
                        grid.GetWorldYAt(sp.gx, sp.gy) - 0.08f,
                        KharDunCenarioCGridData.GridToWorldZ(sp.gy));
                    var inst = Instantiate(crystalPrefab, pos, Quaternion.Euler(0f, (i * 53f) % 360f, 0f), dressRoot);
                    inst.name = $"prop_crystal_cluster_5x_{i:00}";
                    HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(inst.transform, sp.scale);
                    foreach (var c in inst.GetComponentsInChildren<Collider>(true))
                        if (c != null) c.enabled = false;
                    var pbr = KharDunSceneRuntimeController.ResolveCrystalClusterPbrMaterial(sp.variant);
                    if (pbr != null)
                    {
                        foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                            if (mr != null) mr.sharedMaterial = pbr;
                    }
                    SpawnedExpansionPropCount++;
                }
            }

            // 3) Lanternas de cristal & pedestais luminosos iluminando as galerias e poças d'água
            var lanternSpots = new (int gx, int gy, Color glow)[]
            {
                (114, 36, new Color(0.38f, 0.88f, 1.00f)),
                (100, 36, new Color(0.45f, 0.92f, 1.00f)),
                ( 96, 15, new Color(0.36f, 0.90f, 1.00f)),
                ( 96, 57, new Color(0.42f, 0.86f, 1.00f)),
                ( 78, 36, new Color(0.70f, 0.62f, 1.00f)),
                ( 57, 36, new Color(0.68f, 0.56f, 1.00f)),
                ( 50, 16, new Color(0.42f, 0.92f, 1.00f)),
                ( 48, 56, new Color(0.36f, 0.90f, 1.00f)),
                ( 38, 36, new Color(0.84f, 0.54f, 1.00f)),
                ( 25, 36, new Color(1.00f, 0.72f, 0.34f)),
            };

            for (int i = 0; i < lanternSpots.Length; i++)
            {
                var lp = lanternSpots[i];
                Vector3 pos = new Vector3(
                    KharDunCenarioCGridData.GridToWorldX(lp.gx),
                    grid.GetWorldYAt(lp.gx, lp.gy),
                    KharDunCenarioCGridData.GridToWorldZ(lp.gy));

                // Coloca lanterna/pedestal 2.2m deslocado do centro para nunca atrapalhar combate
                GameObject propPrefab = (i % 2 == 0) ? lanternPrefab : pedestalPrefab;
                if (propPrefab != null)
                {
                    Vector3 propPos = pos + new Vector3(0f, 0f, (i % 2 == 0 ? 3.2f : -3.2f));
                    var pInst = Instantiate(propPrefab, propPos, Quaternion.Euler(0f, i * 45f, 0f), dressRoot);
                    pInst.name = (i % 2 == 0 ? "prop_crystal_lantern_5x_" : "prop_crystal_pedestal_5x_") + i;
                    HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(pInst.transform, 2.2f);
                    foreach (var c in pInst.GetComponentsInChildren<Collider>(true))
                        if (c != null) c.enabled = false;
                    SpawnedExpansionPropCount++;
                }

                // Luz ampla sem sombra iluminando as paredes rochosas e as poças d'água próximas
                var lg = new GameObject($"Light_Cavern5x_Gallery_{i:00}");
                lg.transform.SetParent(dressRoot, false);
                lg.transform.position = pos + Vector3.up * 5.2f;
                var light = lg.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = lp.glow;
                light.intensity = 13.5f;
                light.range = 28f;
                light.shadows = LightShadows.None;
                var env = lg.AddComponent<KharDunEnvLight>();
                env.LightMode = KharDunEnvLight.Mode.CrystalPulse;
                env.BaseIntensity = 13.5f;
                env.BaseRange = 28f;
                env.PulseAmount = 0.14f;
                env.Priority = 2.0f;
            }
        }

        private void SpawnMonumentalArch(Transform parent, GameObject prefab, string name, KharDunCenarioCGridData grid, int gx, int gy, float yaw, float targetHeight)
        {
            Vector3 pos = new Vector3(
                KharDunCenarioCGridData.GridToWorldX(gx),
                grid.GetWorldYAt(gx, gy) - 0.15f,
                KharDunCenarioCGridData.GridToWorldZ(gy));
            var inst = Instantiate(prefab, pos, Quaternion.Euler(0f, yaw, 0f), parent);
            inst.name = name;
            HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(inst.transform, targetHeight);
            // Arco puramente decorativo no alto: desativa colisores internos para o herói e a party passarem livremente
            foreach (var c in inst.GetComponentsInChildren<Collider>(true))
                if (c != null) c.enabled = false;
            SpawnedExpansionPropCount++;
        }

        private static Material CreateCavernStoneFloorMaterial()
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(sh) { name = "Mat_Cavern5x_StoneFloor", enableInstancing = true };
            var alb = Resources.Load<Texture2D>("Textures/KharDun/khardun_cavern_floor_stone_albedo");
            var nrm = Resources.Load<Texture2D>("Textures/KharDun/khardun_cavern_floor_stone_normal");
            if (alb != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alb);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", alb);
            }
            if (nrm != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", nrm);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.35f);
                mat.EnableKeyword("_NORMALMAP");
            }
            Color tint = new Color(0.84f, 0.86f, 0.92f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.34f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.08f);
            return mat;
        }

        private static Material CreateBossCitadelFloorMaterial()
        {
            var mat = CreateCavernStoneFloorMaterial();
            mat.name = "Mat_Cavern5x_BossCitadelFloor";
            Color tint = new Color(0.80f, 0.74f, 0.88f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.42f);
            return mat;
        }

        private static Material CreateMagmaRiftMaterial()
        {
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
