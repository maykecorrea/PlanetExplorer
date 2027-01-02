using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Bake PERMANENTE da câmara ampliada do Colosso no Scene_KharDun_CenarioC (substitui o remodelador de runtime):
    ///  - regenera in-place os lotes de piso/rocha (CavC_{tipo}_Lv{n}) a partir do grid novo (malhas persistidas + MeshCollider);
    ///  - remove props de parede que ficaram em cima do chão novo e planta props nas paredes novas (seed própria, determinística);
    ///  - reposiciona sockets, luzes e props presos aos sockets que mudaram de lugar;
    ///  - luzes de luta cobrindo a câmara toda e dois pilares de cristal marcando o portão;
    ///  - reaplica o passe de Ambiente Fase 1 (bordas, teto, brilho, luzes AAA) como o Dresser faz.
    /// Idempotente: pode rodar de novo sem duplicar nada. Batch: -executeMethod PlanetDiscover.EditorTools.KharDunFullSceneDresser.RebakeCenarioCBossArenaBatch
    /// </summary>
    public static partial class KharDunFullSceneDresser
    {
        const string BossFightLightsRoot = "BossArena_FightLights";
        const string BossArenaWallPropsRoot = "BossArena_WallProps";
        static string BossGatePylonName(int gate, bool north) => $"BossGate{gate}_Pylon_{(north ? "North" : "South")}";

        public static void RebakeCenarioCBossArenaBatch()
        {
            int code = 0;
            try { RebakeCenarioCBossArena(); }
            catch (Exception e) { Debug.LogError("[BossArenaBake] falhou: " + e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        [MenuItem("Planet Discover/Khar-Dûn/3C. Bake da câmara ampliada do Colosso (Cenário C, incremental)")]
        public static void RebakeCenarioCBossArenaMenu() => RebakeCenarioCBossArena();

        static Transform SceneRoot(UnityEngine.SceneManagement.Scene scene, string name)
        {
            foreach (var go in scene.GetRootGameObjects())
                if (go != null && go.name == name) return go.transform;
            return null;
        }

        static void DestroyChildrenNamed(Transform parent, string name)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var c = parent.GetChild(i);
                if (c.name == name) UnityEngine.Object.DestroyImmediate(c.gameObject);
            }
        }

        /// <summary>Acha um filho em qualquer profundidade por nome e proximidade XZ.</summary>
        static Transform FindDeepNear(Transform root, string name, Vector3 near, float maxXZ)
        {
            Transform best = null; float bestD = maxXZ;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != name) continue;
                float d = Vector2.Distance(new Vector2(t.position.x, t.position.z), new Vector2(near.x, near.z));
                if (d < bestD) { bestD = d; best = t; }
            }
            return best;
        }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        static Transform FindInScene(UnityEngine.SceneManagement.Scene scene, string name)
        {
            foreach (var go in scene.GetRootGameObjects())
            {
                var t = FindDeep(go.transform, name);
                if (t != null) return t;
            }
            return null;
        }

        static void PlaceOrCreateLight(UnityEngine.SceneManagement.Scene scene, Transform fallbackParent, string name, Vector3 pos, Color color, float range, float intensity)
        {
            var t = FindInScene(scene, name);
            if (t != null) { t.position = pos; return; }
            CreateCrystalPointLight(fallbackParent, name, pos, color, range, intensity);
        }

        /// <summary>Luzes de luta e rim do Colosso, distribuídas pela câmara inteira (usado pelo bake e pelo Dresser completo).</summary>
        static void BuildBossArenaLights(Transform rootBoss, KharDunCenarioCGridData grid)
        {
            DestroyChildrenNamed(rootBoss, BossFightLightsRoot);
            var root = new GameObject(BossFightLightsRoot);
            root.transform.SetParent(rootBoss, false);
            // 2 colunas × 4 fileiras cobrindo x 1..15, y 3..40; o Diretor de luz (orçamento) acende só as mais próximas do herói.
            int[] cols = { 4, 12 };
            int[] rows = { 7, 17, 27, 36 };
            Color[] pal =
            {
                new Color(0.62f, 0.40f, 1.00f), new Color(0.40f, 0.86f, 1.00f),
                new Color(1.00f, 0.50f, 0.74f), new Color(0.74f, 0.52f, 1.00f),
                new Color(0.40f, 0.86f, 1.00f), new Color(1.00f, 0.56f, 0.40f),
                new Color(0.62f, 0.40f, 1.00f), new Color(0.40f, 0.86f, 1.00f)
            };
            int k = 0;
            for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < cols.Length; c++, k++)
            {
                Vector3 p = WorldPosC(grid, cols[c], rows[r]) + Vector3.up * 3.8f;
                var go = new GameObject($"FightLight_{r}{c}");
                go.transform.SetParent(root.transform, false);
                go.transform.position = p;
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = pal[k % pal.Length];
                l.range = 20f;
                l.intensity = 4.6f;
                l.shadows = LightShadows.None;
            }
        }

        /// <summary>A parede entre câmara e vestíbulo tem só 1 tile: diminui o pilar (3,4 → 1,9 m) até caber sem invadir o chão do herói.</summary>
        static GameObject SpawnPylonThatFits(AssetLib lib, Transform parent, KharDunCenarioCGridData grid, Vector3 pos, float yaw, Color glow)
        {
            GameObject last = null;
            foreach (float h in new[] { 3.4f, 2.9f, 2.5f, 2.1f, 1.8f })
            {
                if (last != null) UnityEngine.Object.DestroyImmediate(last);
                last = lib.SpawnProp("prop_crystal_cluster", parent, pos, yaw, h, true, true, glow);
                if (last == null) return null;
                if (TryNudgeOffFightFloor(grid, last.transform, out _)) return last;
            }
            // A parede entre câmara e vestíbulo tem 1 tile: o pilar é só decoração nesse caso (a barreira é a colisão do portão);
            // sem colisor ele nunca prende o herói, já que o nav-grid não conhece props.
            foreach (var col in last.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(col);
            Debug.Log("[BossArenaBake] pilar do portão decorativo (sem colisor): não coube na parede de 1 tile.");
            return last;
        }

        /// <summary>Dois pilares de cristal roxos nas laterais de cada acesso (portão e boca da galeria): a barreira aparece entre eles.</summary>
        static void BuildBossGatePylons(AssetLib lib, Transform rootBoss, KharDunCenarioCGridData grid)
        {
            // limpa nomes legados (um portão só) e os atuais
            DestroyChildrenNamed(rootBoss, "BossGate_Pylon_North");
            DestroyChildrenNamed(rootBoss, "BossGate_Pylon_South");
            var glow = new Color(0.62f, 0.26f, 1.0f) * 1.5f;
            for (int i = 0; i < KharDunCenarioCGridData.BossArenaGateCount; i++)
            {
                KharDunCenarioCGridData.GetBossArenaGate(i, out var gx0, out var gy0, out var gx1, out var gy1);
                DestroyChildrenNamed(rootBoss, BossGatePylonName(i, true));
                DestroyChildrenNamed(rootBoss, BossGatePylonName(i, false));
                float x = KharDunCenarioCGridData.GridToWorldX(gx0);
                float zN = KharDunCenarioCGridData.GridToWorldZ(gy1) - KharDunCenarioCGridData.TileSizeMeters * 0.5f;
                float zS = KharDunCenarioCGridData.GridToWorldZ(gy0) + KharDunCenarioCGridData.TileSizeMeters * 0.5f;
                var pn = SpawnPylonThatFits(lib, rootBoss, grid, WorldPosCAtWorldXZ(grid, x, zN - 0.15f), 20f + 40f * i, glow);
                var ps = SpawnPylonThatFits(lib, rootBoss, grid, WorldPosCAtWorldXZ(grid, x, zS + 0.15f), -35f - 25f * i, glow);
                if (pn != null) pn.name = BossGatePylonName(i, true);
                if (ps != null) ps.name = BossGatePylonName(i, false);
            }
        }

        static bool IsFightOrGateFloor(KharDunCenarioCGridData grid, int x, int y) =>
            x >= 0 && y >= 0 && x < KharDunCenarioCGridData.Width && y < KharDunCenarioCGridData.Height
            && grid.Walkable[x, y] && (grid.IsBossFightCell(x, y) || KharDunCenarioCGridData.IsAnyBossArenaGateTile(x, y));

        /// <summary>
        /// O herói (cápsula 0,35 m, 0,7..1,9 m acima do piso) encosta num colisor do prop em algum tile andável da luta/portões?
        /// Mesma consulta física do teste de cena; <paramref name="shift"/> move o prop só durante a medição.
        /// </summary>
        static bool PropBlocksFightFloor(KharDunCenarioCGridData grid, Transform prop, Vector2 shift)
        {
            if (prop.GetComponentInChildren<Collider>(false) == null) return false; // prop sem colisor nunca trava
            var saved = prop.position;
            prop.position = saved + new Vector3(shift.x, 0f, shift.y);
            Physics.SyncTransforms();
            bool hit = false;
            try
            {
                if (!KharDunCenarioCGridData.TryWorldToCell(prop.position.x, prop.position.z, out int cx, out int cy)) return false;
                for (int gx = cx - 5; gx <= cx + 5 && !hit; gx++)
                for (int gy = cy - 5; gy <= cy + 5 && !hit; gy++)
                {
                    if (!IsFightOrGateFloor(grid, gx, gy)) continue;
                    var p = new Vector3(KharDunCenarioCGridData.GridToWorldX(gx), grid.GetWorldYAt(gx, gy), KharDunCenarioCGridData.GridToWorldZ(gy));
                    var cols = Physics.OverlapCapsule(p + Vector3.up * 0.7f, p + Vector3.up * 1.9f, 0.35f, ~0, QueryTriggerInteraction.Ignore);
                    foreach (var c in cols) if (c.transform.IsChildOf(prop)) { hit = true; break; }
                }
            }
            finally { prop.position = saved; Physics.SyncTransforms(); }
            return hit;
        }

        /// <summary>true se o prop já está fora do chão da luta ou foi afastado (até 3,2 m) para a rocha.</summary>
        static bool TryNudgeOffFightFloor(KharDunCenarioCGridData grid, Transform p, out bool moved)
        {
            moved = false;
            if (!PropBlocksFightFloor(grid, p, Vector2.zero)) return true;
            for (float d = 0.4f; d <= 3.21f; d += 0.4f)
            for (int a = 0; a < 8; a++)
            {
                float ang = a * 45f * Mathf.Deg2Rad;
                var sh = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * d;
                if (PropBlocksFightFloor(grid, p, sh)) continue;
                var np = p.position + new Vector3(sh.x, 0f, sh.y);
                if (!KharDunCenarioCGridData.TryWorldToCell(np.x, np.z, out int gx, out int gy) || grid.Walkable[gx, gy]) continue;
                p.position = np; moved = true;
                return true;
            }
            return false;
        }

        static void ClearOrNudgeOffFightFloor(KharDunCenarioCGridData grid, List<Transform> props, bool allowDestroy, string label)
        {
            int moved = 0, removed = 0;
            for (int n = props.Count - 1; n >= 0; n--)
            {
                var p = props[n];
                if (p == null) continue;
                if (TryNudgeOffFightFloor(grid, p, out bool m)) { if (m) moved++; continue; }
                if (allowDestroy) { UnityEngine.Object.DestroyImmediate(p.gameObject); removed++; }
                else Debug.LogWarning($"[BossArenaBake] {label}: '{p.name}' não saiu do chão andável.");
            }
            Debug.Log($"[BossArenaBake] {label}: {moved} afastado(s) do chão da luta, {removed} removido(s).");
        }

        public static void RebakeCenarioCBossArena()
        {
            var grid = KharDunCenarioCGridData.Build();
            var scene = EditorSceneManager.OpenScene(KharDunCenarioCBuilder.ScenePath, OpenSceneMode.Single);
            var rootFloor = SceneRoot(scene, "01_Cavern_TiledStone_60x44");
            var rootWalls = SceneRoot(scene, "02_CavernWalls_Rocks_MagmaRift");
            var rootBoss = SceneRoot(scene, "04_BossChamber_Colosso_And_Dilemma");
            var rootActors = SceneRoot(scene, "05_Encounters_Chests_MiniBoss");
            var rootSockets = SceneRoot(scene, "06_Gameplay_Sockets_And_Triggers");
            if (rootFloor == null || rootWalls == null || rootBoss == null || rootActors == null || rootSockets == null)
                throw new InvalidOperationException("Raízes do Cenário C não encontradas na cena.");

            System.IO.Directory.CreateDirectory(Application.dataPath + "/Resources/Meshes/KharDun");
            var lib = new AssetLib();

            // 1) Lotes de piso/rocha regenerados do grid novo (malha persistida atualizada in-place)
            var batches = new Dictionary<(KharDunCenarioCTileKind kind, int elev), List<(int x, int y)>>();
            for (int x = 0; x < KharDunCenarioCGridData.Width; x++)
            for (int y = 0; y < KharDunCenarioCGridData.Height; y++)
            {
                var k = (grid.Kinds[x, y], grid.ElevationSteps[x, y]);
                if (!batches.TryGetValue(k, out var list)) batches[k] = list = new List<(int, int)>();
                list.Add((x, y));
            }
            var wanted = new HashSet<string>();
            foreach (var kv in batches)
            {
                var kind = kv.Key.kind; int elev = kv.Key.elev;
                bool rockOrMagma = kind == KharDunCenarioCTileKind.CavernRock || kind == KharDunCenarioCTileKind.MagmaRift;
                string name = $"CavC_{kind}_Lv{elev}";
                wanted.Add(name);
                Transform parent = rockOrMagma ? rootWalls : rootFloor;
                Material mat = null; int sib = -1;
                var old = parent.Find(name);
                if (old != null)
                {
                    var mr = old.GetComponent<MeshRenderer>();
                    if (mr != null) mat = mr.sharedMaterial;
                    sib = old.GetSiblingIndex();
                    UnityEngine.Object.DestroyImmediate(old.gameObject);
                }
                if (mat == null)
                {
                    mat = kind == KharDunCenarioCTileKind.MagmaRift
                        ? lib.GetVolcanicMagmaBedrockMaterial("MagmaRiftLava")
                        : lib.GetTiledStoneFloorMaterial($"CenC_{kind}_{elev}", ResolveCenarioCFloorTint(kind, elev), kind == KharDunCenarioCTileKind.CavernRock ? 0.16f : 0.26f);
                }
                BuildPlanarTiledBlockMesh(name, parent, kv.Value, KharDunCenarioCGridData.Width, KharDunCenarioCGridData.Height,
                    KharDunCenarioCGridData.TileSizeMeters, KharDunCenarioCGridData.HeightStepMeters, elev, -3.6f, mat, rockOrMagma);
                if (sib >= 0 && sib < parent.childCount) parent.Find(name).SetSiblingIndex(sib);
            }
            // lotes que não existem mais no grid (tipo/elevação sem tile): remove o objeto
            foreach (var parent in new[] { rootFloor, rootWalls })
                for (int i = parent.childCount - 1; i >= 0; i--)
                {
                    var c = parent.GetChild(i);
                    if (c.name.StartsWith("CavC_", StringComparison.Ordinal) && !wanted.Contains(c.name))
                    {
                        Debug.Log("[BossArenaBake] removendo lote obsoleto " + c.name);
                        UnityEngine.Object.DestroyImmediate(c.gameObject);
                    }
                }

            // 2) Props de parede: tira os que estão em cima de chão andável; planta os da parede nova
            int removedProps = 0;
            for (int i = rootWalls.childCount - 1; i >= 0; i--)
            {
                var c = rootWalls.GetChild(i);
                if (c.name.StartsWith("CavC_", StringComparison.Ordinal) || c.name == BossArenaWallPropsRoot) continue;
                if (KharDunCenarioCGridData.TryWorldToCell(c.position.x, c.position.z, out int gx, out int gy)
                    && grid.Walkable[gx, gy])
                {
                    UnityEngine.Object.DestroyImmediate(c.gameObject);
                    removedProps++;
                }
            }
            DestroyChildrenNamed(rootWalls, BossArenaWallPropsRoot);
            var wallProps = new GameObject(BossArenaWallPropsRoot);
            wallProps.transform.SetParent(rootWalls, false);
            var existing = new List<Vector2>();
            foreach (var t in rootWalls.GetComponentsInChildren<Transform>(false))
                if (t.parent == rootWalls && !t.name.StartsWith("CavC_", StringComparison.Ordinal) && t.name != BossArenaWallPropsRoot)
                    existing.Add(new Vector2(t.position.x, t.position.z));
            var rng = new System.Random(3031);
            int added = 0;
            for (int x = 1; x < 28; x += 2)
            for (int y = 1; y < KharDunCenarioCGridData.Height - 1; y += 2)
            {
                if (grid.Kinds[x, y] != KharDunCenarioCTileKind.CavernRock) continue;
                bool nearBossRegion = (x <= 17) || (x <= 27 && ((y >= 8 && y <= 23) || (y >= 31 && y <= 39)));
                if (!nearBossRegion) continue;
                bool touches = grid.Walkable[x - 1, y] || grid.Walkable[x + 1, y] || grid.Walkable[x, y - 1] || grid.Walkable[x, y + 1];
                if (!touches || rng.NextDouble() > 0.5) continue;
                Vector3 wp = WorldPosC(grid, x, y); wp.y -= 0.45f;
                var p2 = new Vector2(wp.x, wp.z);
                bool crowded = false;
                for (int i = 0; i < existing.Count; i++) if ((existing[i] - p2).sqrMagnitude < 3.2f * 3.2f) { crowded = true; break; }
                int pick = rng.Next(0, 4); float h = (float)(2.6 + rng.NextDouble() * 2.2); float yaw = rng.Next(0, 4) * 90f;
                if (crowded) continue;
                string asset = pick == 0 ? "prop_basalt_columns" : pick == 1 ? "prop_stalagmite_a" : pick == 2 ? "prop_fissured_cliff_block" : "prop_stalagmite_b";
                lib.SpawnProp(asset, wallProps.transform, wp, yaw, h, true, true);
                existing.Add(p2); added++;
            }
            Debug.Log($"[BossArenaBake] props de parede: -{removedProps} sobre o chão novo, +{added} nas paredes novas.");

            // 2b) Nenhum prop sólido da parede pode invadir o chão andável da câmara (o nav-grid não sabe de props: o herói travaria):
            //     empurra para dentro da rocha (até 3,2 m); se não couber, remove.
            var wallPropList = new List<Transform>();
            for (int i = 0; i < rootWalls.childCount; i++)
            {
                var c = rootWalls.GetChild(i);
                if (c.name.StartsWith("CavC_", StringComparison.Ordinal)) continue;
                if (c.name == BossArenaWallPropsRoot) { for (int k = 0; k < c.childCount; k++) wallPropList.Add(c.GetChild(k)); }
                else wallPropList.Add(c);
            }
            ClearOrNudgeOffFightFloor(grid, wallPropList, allowDestroy: true, "props de parede");

            // 3) Sockets e tudo que está preso a eles
            foreach (var s in grid.Sockets)
            {
                var t = FindDeep(rootSockets, s.Name);
                if (t == null) continue;
                t.position = WorldPosC(grid, s.GridX, s.GridY);
                t.rotation = Quaternion.Euler(0f, s.YawDegrees, 0f);
            }
            RebakeMovedSocketProps(lib, grid, scene, rootBoss, rootActors, rootSockets);

            // 4) Luzes de luta (câmara inteira) + portão
            BuildBossArenaLights(rootBoss, grid);
            BuildBossGatePylons(lib, rootBoss, grid);
            var pylons = new List<Transform>();
            for (int i = 0; i < KharDunCenarioCGridData.BossArenaGateCount; i++)
                foreach (var north in new[] { true, false })
                {
                    var pt = rootBoss.Find(BossGatePylonName(i, north));
                    if (pt != null) pylons.Add(pt);
                }
            ClearOrNudgeOffFightFloor(grid, pylons, allowDestroy: false, "pilares do portão");

            // 5) Ambiente Fase 1 (bordas/teto/brilho/luzes AAA) reaplicado como no Dresser
            ApplyPhase1EnvironmentSafe(KharDunPhase1EnvironmentPass.Cenario.C);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, KharDunCenarioCBuilder.ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BossArenaBake] Cenário C: câmara ampliada assada e cena salva.");
        }

        /// <summary>Props/luzes ligados a sockets que mudaram de lugar: apaga o antigo (perto da posição velha) e planta no novo.</summary>
        static void RebakeMovedSocketProps(AssetLib lib, KharDunCenarioCGridData grid, UnityEngine.SceneManagement.Scene scene,
            Transform rootBoss, Transform rootActors, Transform rootSockets)
        {
            Vector3 OldPos(int gx, int gy) => new Vector3(KharDunCenarioCGridData.GridToWorldX(gx), 0f, KharDunCenarioCGridData.GridToWorldZ(gy));
            void Respawn(Transform searchRoot, string asset, Vector3 oldPos, Vector3 newPos, Transform parent, float yaw, float height, bool isStatic, bool lod, Color? em)
            {
                var old = FindDeepNear(searchRoot, asset, oldPos, 2.4f);
                if (old != null && Vector2.Distance(new Vector2(old.position.x, old.position.z), new Vector2(newPos.x, newPos.z)) > 0.5f)
                    UnityEngine.Object.DestroyImmediate(old.gameObject);
                if (FindDeepNear(searchRoot, asset, newPos, 1.2f) != null) return; // já está no lugar novo
                lib.SpawnProp(asset, parent, newPos, yaw, height, isStatic, lod, em);
            }

            foreach (var s in grid.Sockets)
            {
                Vector3 pos = WorldPosC(grid, s.GridX, s.GridY);
                switch (s.Category)
                {
                    case KharDunCenarioCSocketCategory.MiniBoss:
                        Respawn(rootActors, "monster_colosso_pedra_general", OldPos(13, 13), pos, rootActors, s.YawDegrees, 3.35f, false, true, null);
                        PlaceOrCreateLight(scene, rootActors, "Light_MiniBossGate", pos + Vector3.up * 4.0f, new Color(0.95f, 0.34f, 0.48f), 24f, 10.5f);
                        break;
                    case KharDunCenarioCSocketCategory.Checkpoint:
                        if (s.Name == "Socket_Checkpoint_BossEntry")
                            PlaceOrCreateLight(scene, rootActors, "Light_" + s.Name, pos + Vector3.up * 3.0f, new Color(0.26f, 0.92f, 1.0f), 20f, 8.5f);
                        break;
                    case KharDunCenarioCSocketCategory.FinalBoss:
                    {
                        var marker = FindDeep(rootBoss, "BossArena_Colosso_Caranguejo_Cosmico");
                        if (marker != null) { marker.position = pos; marker.rotation = Quaternion.Euler(0f, s.YawDegrees, 0f); }
                        PlaceOrCreateLight(scene, rootBoss, "Light_Boss_Colosso_Key", pos + new Vector3(3.8f, 6.2f, -2.2f), new Color(0.52f, 0.88f, 1.0f), 42f, 22.0f);
                        PlaceOrCreateLight(scene, rootBoss, "Light_Boss_Colosso_VioletRim", pos + new Vector3(-2.0f, 5.5f, 3.0f), new Color(0.76f, 0.48f, 1.0f), 36f, 16.0f);
                        PlaceOrCreateLight(scene, rootBoss, "Light_Boss_Colosso_MagmaRim", pos + new Vector3(-2.6f, 4.4f, -4.5f), new Color(1.0f, 0.44f, 0.14f), 38f, 20.0f);
                        break;
                    }
                    case KharDunCenarioCSocketCategory.MagmaRiftCrystal:
                    {
                        Vector3 oldS = OldPos(4, 32);
                        Respawn(rootBoss, "cristal_destino_02", oldS, pos + Vector3.up * 2.4f, rootBoss, 0f, 2.3f, false, true, new Color(0.28f, 1.0f, 0.88f) * 1.65f);
                        Vector3 cl = WorldPosCAtWorldXZ(grid, pos.x + 2.4f, pos.z + 2.6f);
                        Respawn(rootBoss, "prop_crystal_cluster", new Vector3(oldS.x + 2.4f, 0f, oldS.z + 2.6f), cl, rootBoss, 35f, 1.8f, true, true, new Color(1.0f, 0.42f, 0.12f) * 1.25f);
                        PlaceOrCreateLight(scene, rootBoss, "Light_MagmaRift_Glow", pos + new Vector3(1.8f, 3.6f, 0f), new Color(1.0f, 0.36f, 0.10f), 36f, 24.0f);
                        PlaceOrCreateLight(scene, rootBoss, "Light_MagmaRift_North", WorldPosC(grid, 2, 30) + Vector3.up * 2.6f, new Color(1.0f, 0.34f, 0.08f), 26f, 18.0f);
                        PlaceOrCreateLight(scene, rootBoss, "Light_MagmaRift_South", WorldPosC(grid, 2, 36) + Vector3.up * 2.6f, new Color(1.0f, 0.34f, 0.08f), 26f, 18.0f);
                        break;
                    }
                    case KharDunCenarioCSocketCategory.TreasureChest:
                    {
                        var chest = FindDeepNear(rootActors, "treasure_chest_anu", pos, 2.4f);
                        if (chest != null)
                        {
                            chest.position = pos;
                            var socketTr = FindDeep(rootSockets, s.Name);
                            PlanetDiscover.Presentation.TreasureChestFacingTransforms.Orient(socketTr, chest, s.YawDegrees);
                            PlanetDiscover.Presentation.TreasureChestModelFit.ApplyUniformWorldScale(chest, PlanetDiscover.Presentation.TreasureChestModelFit.CommonWorldScale);
                            PlanetDiscover.Presentation.TreasureChestModelFit.SeatModelBaseOnFloor(chest, chest);
                        }
                        var light = FindInScene(scene, "Light_" + s.Name);
                        if (light != null)
                            light.position = pos + Vector3.up * 2.4f;
                        break;
                    }
                    case KharDunCenarioCSocketCategory.CollapsingGalleryTrigger:
                        Respawn(rootBoss, "prop_mine_support_arch", OldPos(13, 35), pos, rootBoss, 90f, 4.2f, true, true, null);
                        break;
                }
            }
        }
    }
}
