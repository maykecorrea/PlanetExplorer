using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Colliders dos props sólidos (catálogo + binder) e varredura da esquiva:
    /// o destino não atravessa uma parede física.
    /// </summary>
    public class PropCollisionAndDodgeSweepTests
    {
        private Scene _scene;

        [SetUp]
        public void SetUp()
        {
#if UNITY_EDITOR
            _scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
#else
            _scene = SceneManager.CreateScene("PropCollisionTest");
            SceneManager.SetActiveScene(_scene);
#endif
        }

        [TearDown]
        public void TearDown()
        {
            var roots = _scene.IsValid() ? _scene.GetRootGameObjects() : new GameObject[0];
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null) Object.DestroyImmediate(roots[i]);
            }
        }

        [Test]
        public void Catalog_BasaltColumnsAreSolidMeshAccurate_FloraIsDecoration()
        {
            Assert.IsTrue(SolidWorldPropColliders.IsSolidPropName("prop_basalt_columns"));
            Assert.AreEqual(SolidWorldPropColliders.ColliderStyle.MeshAccurate, SolidWorldPropColliders.StyleFor("prop_basalt_columns"));
            Assert.IsTrue(SolidWorldPropColliders.IsSolidPropName("prop_cliff_ledge_block"));
            Assert.AreEqual(SolidWorldPropColliders.ColliderStyle.Box, SolidWorldPropColliders.StyleFor("prop_cliff_ledge_block"));
            Assert.AreEqual(SolidWorldPropColliders.ColliderStyle.Capsule, SolidWorldPropColliders.StyleFor("prop_stalagmite_a"));
            Assert.AreEqual(SolidWorldPropColliders.ColliderStyle.MeshAccurate, SolidWorldPropColliders.StyleFor("prop_mine_support_arch"));
            Assert.IsTrue(SolidWorldPropColliders.IsDecorationName("prop_cave_flora"));
            Assert.IsFalse(SolidWorldPropColliders.IsSolidPropName("prop_cave_flora"));
            Assert.IsFalse(SolidWorldPropColliders.IsSolidPropName("prop_cave_mushrooms"));
            Assert.IsFalse(SolidWorldPropColliders.IsSolidPropName("Decal_IronDust"));
            Assert.IsFalse(SolidWorldPropColliders.IsSolidPropName("floor_inscription_tablet"));
            Assert.IsFalse(SolidWorldPropColliders.IsSolidPropName("cavern_crystal_bridge"));
            Assert.Contains("prop_basalt_columns", SolidWorldPropColliders.CatalogSolidNames);
        }

        [Test]
        public void EnsureOn_ColumnsUseDecimatedColMesh_NotAGiantParentBox()
        {
            var cluster = new GameObject("prop_basalt_columns");
            // Três colunas separadas. Com o _col decimado (cb3bde5) o conjunto ganha UM MeshCollider não convexo com a
            // malha de colisão — os vãos entre as colunas continuam livres — e nunca uma caixa única no raiz.
            var a = CreateMeshColumn(cluster.transform, "col_a", new Vector3(-1.2f, 1.0f, 0f), new Vector3(0.5f, 2.0f, 0.5f));
            var b = CreateMeshColumn(cluster.transform, "col_b", new Vector3(0f, 1.0f, 0f), new Vector3(0.5f, 2.0f, 0.5f));
            var c = CreateMeshColumn(cluster.transform, "col_c", new Vector3(1.2f, 1.0f, 0f), new Vector3(0.5f, 2.0f, 0.5f));

            int added = SolidWorldPropColliders.EnsureOn(cluster);
            Assert.AreEqual(1, added);
            Assert.IsNull(cluster.GetComponent<Collider>(), "O raiz do conjunto não recebe uma caixa única.");
            var mc = a.GetComponent<MeshCollider>();
            Assert.IsNotNull(mc);
            Assert.IsFalse(mc.convex);
            Assert.IsNotNull(mc.sharedMesh);
            Assert.AreNotSame(a.GetComponent<MeshFilter>().sharedMesh, mc.sharedMesh, "Usa o _col decimado, não a malha visual.");
            Assert.IsNull(b.GetComponent<Collider>());
            Assert.IsNull(c.GetComponent<Collider>());
            Assert.AreEqual(0, SolidWorldPropColliders.EnsureOn(cluster), "Idempotente: não duplica.");
        }

        [Test]
        public void EnsureOn_CliffBlockGetsBox_FloraGetsNothing_IdempotentOnExisting()
        {
            var block = CreateMeshColumn(null, "prop_cliff_ledge_block", new Vector3(0f, 1f, 0f), new Vector3(2f, 2f, 1.2f));
            Assert.AreEqual(1, SolidWorldPropColliders.EnsureOn(block));
            Assert.IsNotNull(block.GetComponent<BoxCollider>());

            var flora = CreateMeshColumn(null, "prop_cave_flora", new Vector3(4f, 0.4f, 0f), new Vector3(0.6f, 0.8f, 0.6f));
            Assert.AreEqual(0, SolidWorldPropColliders.EnsureOn(flora));
            Assert.IsNull(flora.GetComponent<Collider>());

            var already = GameObject.CreatePrimitive(PrimitiveType.Cube);
            already.name = "prop_cliff_ledge_block";
            already.transform.position = new Vector3(8f, 1f, 0f);
            int before = already.GetComponents<Collider>().Length;
            Assert.AreEqual(0, SolidWorldPropColliders.EnsureOn(already));
            Assert.AreEqual(before, already.GetComponents<Collider>().Length);
        }

        [Test]
        public void Sweep_StopsBeforeAWall_FloorIsNotAnObstacle()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            floor.transform.position = new Vector3(0f, -0.05f, 0f);
            floor.transform.localScale = new Vector3(20f, 0.1f, 20f);

            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Wall";
            wall.transform.position = new Vector3(2f, 1.0f, 0f);
            wall.transform.localScale = new Vector3(0.4f, 2.0f, 4.0f);

            Physics.SyncTransforms();

            Vector3 start = new Vector3(0f, 0f, 0f);
            Assert.IsFalse(CharacterCollisionSweep.IsBlockedAt(start, 0f));
            Assert.IsFalse(CharacterCollisionSweep.IsBlockedAt(new Vector3(0.5f, 0f, 0f), 0f), "O chão baixo não bloqueia.");

            Vector3 pastWall = new Vector3(3.2f, 0f, 0f);
            bool free = CharacterCollisionSweep.TrySweep(start, pastWall, 0f, out Vector3 stopped);
            Assert.IsFalse(free, "A varredura deve parar na parede.");
            Assert.Less(stopped.x, 2.0f - 0.15f, "Não atravessa a parede.");
            Assert.Greater(stopped.x, 0.4f, "Anda até perto da parede.");
            Assert.AreEqual(0f, stopped.z, 0.001f);
        }

        [Test]
        public void DodgeResolve_DoesNotCrossAPhysicsWall()
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Wall";
            wall.transform.position = new Vector3(1.2f, 1.0f, 0f);
            wall.transform.localScale = new Vector3(0.3f, 2.0f, 6.0f);
            Physics.SyncTransforms();

            const float groundY = 0f;
            System.Func<float, float, float, float, bool> canMove =
                (fx, fz, tx, tz) => CharacterCollisionSweep.CanTraverseForDodge(fx, fz, tx, tz, groundY, (a, b, c, d) => true);

            Vector3 end = SkillDeliveryRules.ResolveDodgeEnd(
                Vector3.zero, Vector3.right, DodgeRollState.DistanceMeters, SkillDeliveryRules.GridProbeStepMeters,
                canMove, out Vector3 used);

            Assert.Less(end.x, 1.2f - 0.1f, "A esquiva não atravessa a parede.");
            float moved = SkillDeliveryRules.FlatDistance(Vector3.zero, end);
            Assert.GreaterOrEqual(moved, SkillDeliveryRules.DodgeMinUsefulMeters, "Com a frente bloqueada, cai para outra direção útil.");
            Assert.Less(used.x, 0.5f, "A direção usada não é a da parede.");
        }

        [Test]
        public void DodgeResolve_OpenGround_StillGoesFullDistance()
        {
            System.Func<float, float, float, float, bool> canMove =
                (fx, fz, tx, tz) => CharacterCollisionSweep.CanTraverseForDodge(fx, fz, tx, tz, 0f, (a, b, c, d) => true);
            Vector3 end = SkillDeliveryRules.ResolveDodgeEnd(
                Vector3.zero, Vector3.right, DodgeRollState.DistanceMeters, SkillDeliveryRules.GridProbeStepMeters,
                canMove, out _);
            Assert.AreEqual(DodgeRollState.DistanceMeters, end.x, 0.05f);
            Assert.AreEqual(0f, end.z, 0.05f);
        }

        [Test]
        public void ShipAndWreckage_GetCompoundBoxes_NotNonConvexMeshCollider()
        {
            Assert.IsFalse(SolidWorldPropColliders.UsesNonConvexMeshCollider("crashed_ship_anu"));
            Assert.IsFalse(SolidWorldPropColliders.UsesNonConvexMeshCollider("wreckage_debris_03"));
            Assert.IsFalse(SolidWorldPropColliders.UsesNonConvexMeshCollider("wreckage_debris_04"));
            Assert.AreEqual(SolidWorldPropColliders.ColliderStyle.CompoundPrimitives, SolidWorldPropColliders.StyleFor("crashed_ship_anu"));

            foreach (string name in new[] { "crashed_ship_anu", "wreckage_debris_03", "wreckage_debris_04" })
            {
                var go = CreateMeshColumn(null, name, new Vector3(0f, 1.2f, 0f), new Vector3(3f, 2.4f, 2f));
                int added = SolidWorldPropColliders.EnsureOn(go);
                Assert.Greater(added, 0, name);
                Assert.AreEqual(0, go.GetComponentsInChildren<MeshCollider>(true).Length, name + " não pode ter MeshCollider.");
                Assert.Greater(go.GetComponentsInChildren<BoxCollider>(true).Length, 0, name);
            }
        }

        [Test]
        public void CollisionColMeshes_ExistReadable_VisualsAreNotReadable_AndStayUnder1500Tris()
        {
            string[] names = SolidWorldPropColliders.CatalogMeshColliderModelNames;
            Assert.Greater(names.Length, 0);
            Assert.Contains("prop_basalt_columns", names);
            Assert.False(System.Array.IndexOf(names, "crashed_ship_anu") >= 0);
            Assert.False(System.Array.IndexOf(names, "wreckage_debris_03") >= 0);

            var missingVisual = new List<string>();
            var missingCol = new List<string>();
            var visualStillReadable = new List<string>();
            var colUnreadable = new List<string>();
            var overBudget = new List<string>();

            foreach (string name in names)
            {
                if (!TryReadModelIsReadable(name, out bool visReadable, out string visSrc))
                    missingVisual.Add(name);
                else if (visReadable)
                    visualStillReadable.Add(name + " @ " + visSrc);

                string colName = name + "_col";
                if (!TryReadModelIsReadable(colName, out bool colReadable, out string colSrc))
                    missingCol.Add(colName);
                else if (!colReadable)
                    colUnreadable.Add(colName + " @ " + colSrc);

                if (!TryFindCollisionFbx(colName, out string fbxPath))
                    missingCol.Add(colName + ".fbx");
                else
                    Assert.IsTrue(File.Exists(fbxPath), fbxPath);

                if (TryReadColTris(name, out int tris))
                {
                    Assert.LessOrEqual(tris, 1500, name + " _col tem " + tris + " tris");
                    if (tris > 1500) overBudget.Add(name + "=" + tris);
                }
                else
                    overBudget.Add(name + " (sem contagem de tris)");
            }

            Assert.IsEmpty(missingVisual, "Visual .meta ausente: " + string.Join(", ", missingVisual));
            Assert.IsEmpty(missingCol, "_col ausente: " + string.Join(", ", missingCol));
            Assert.IsEmpty(visualStillReadable, "Visual deve ter isReadable 0: " + string.Join(", ", visualStillReadable));
            Assert.IsEmpty(colUnreadable, "_col deve ter isReadable 1: " + string.Join(", ", colUnreadable));
            Assert.IsEmpty(overBudget, "_col acima de 1500 tris: " + string.Join(", ", overBudget));
        }

        [Test]
        public void MeshCollider_UsesColMesh_NeverTheVisualMesh()
        {
            string[] names = SolidWorldPropColliders.CatalogMeshColliderModelNames;
            Assert.Contains("prop_basalt_columns", names);

#if UNITY_EDITOR
            int checkedMeshes = 0;
            foreach (string name in names)
            {
                string assetPath = SolidWorldPropColliders.CollisionAssetFolder + "/" + name + "_col.fbx";
                var assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
                Mesh colMesh = null;
                if (assets != null)
                {
                    for (int i = 0; i < assets.Length; i++)
                    {
                        colMesh = assets[i] as Mesh;
                        if (colMesh != null) break;
                    }
                }
                if (colMesh == null)
                {
                    var goAsset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                    if (goAsset != null)
                    {
                        var mfAsset = goAsset.GetComponentInChildren<MeshFilter>();
                        if (mfAsset != null) colMesh = mfAsset.sharedMesh;
                    }
                }
                if (colMesh == null) continue;
                checkedMeshes++;
                Assert.IsTrue(
                    colMesh.name.IndexOf("_col", System.StringComparison.OrdinalIgnoreCase) >= 0,
                    "Malha de colisão deve chamar *_col: " + colMesh.name);
                Assert.LessOrEqual(colMesh.triangles.Length / 3, 1500, name);

                var prop = CreateMeshColumn(null, name, new Vector3(checkedMeshes * 3f, 1f, 0f), new Vector3(0.5f, 2f, 0.5f));
                Mesh visual = prop.GetComponent<MeshFilter>().sharedMesh;
                SolidWorldPropColliders.EnsureOn(prop);
                var mc = prop.GetComponentInChildren<MeshCollider>();
                if (mc != null)
                {
                    Assert.IsNotNull(mc.sharedMesh);
                    Assert.AreNotSame(visual, mc.sharedMesh, name + " não pode usar a malha visual no collider.");
                    Assert.IsTrue(
                        mc.sharedMesh.name.IndexOf("_col", System.StringComparison.OrdinalIgnoreCase) >= 0,
                        name + " MeshCollider deve usar a malha _col, veio " + mc.sharedMesh.name);
                    // Arco/passagem/escada/colunas: non-convex; pedra maciça (cluster, sword_rock, fissured): casco convexo.
                    Assert.AreEqual(!SolidWorldPropColliders.UsesNonConvexMeshCollider(name), mc.convex, name);
                }
            }
            // Se os assets ainda não foram importados neste Editor, o teste de arquivo acima já cobre o disco.
            if (checkedMeshes == 0)
                Assert.IsTrue(TryFindCollisionFbx("prop_basalt_columns_col", out _), "O FBX _col precisa existir no disco.");
#else
            Assert.IsTrue(TryFindCollisionFbx("prop_basalt_columns_col", out _), "O FBX _col precisa existir no disco.");
#endif
        }

        [Test]
        public void MissingColMesh_FallsBackToBox_NeverAssignsVisualToMeshCollider()
        {
            // Nome MeshAccurate (passage/arch) que não tem asset _col.
            var go = CreateMeshColumn(null, "prop_sword_rock_missing_col_test", new Vector3(0f, 1f, 0f), new Vector3(1.2f, 2f, 0.6f));
            Mesh visual = go.GetComponent<MeshFilter>().sharedMesh;
            Assert.IsTrue(SolidWorldPropColliders.UsesColMesh(go.name));
            int added = SolidWorldPropColliders.EnsureOn(go);
            Assert.Greater(added, 0);
            var meshCols = go.GetComponentsInChildren<MeshCollider>(true);
            for (int i = 0; i < meshCols.Length; i++)
                Assert.AreNotSame(visual, meshCols[i].sharedMesh);
            if (meshCols.Length == 0)
                Assert.IsNotNull(go.GetComponent<BoxCollider>());
        }

        [Test]
        public void GroundPickMask_ExcludesWorldObstacleLayer()
        {
            int world = SolidWorldPropColliders.ObstacleLayerIndex;
            if (world > 0)
                Assert.AreEqual(0, SolidWorldPropColliders.GroundPickLayerMask & (1 << world));
            Assert.AreNotEqual(0, SolidWorldPropColliders.GroundPickLayerMask);
        }

        [Test]
        public void NavGraph_PropBlockedCell_PathGoesAround()
        {
            var nav = new WalkGridNavGraph(5, 3, 1.6f, 0.45f, (x, y) => true, (x, y) => 0);
            nav.SetPropBlocked(2, 1, true);
            Assert.IsFalse(nav.IsWalkable(2, 1));
            Assert.IsTrue(nav.IsTerrainWalkable(2, 1));
            var path = new List<NavPoint>();
            Assert.IsTrue(nav.FindPath(0, 1, 4, 1, path), "Deve existir rota em volta da célula bloqueada.");
            foreach (var p in path)
                Assert.IsFalse(p.GridX == 2 && p.GridY == 1, "O caminho não pode passar pela célula do prop.");
            Assert.GreaterOrEqual(path.Count, 2);
        }

        [Test]
        public void Occupancy_CenterCapsule_BlocksOccupiedCellAndLeavesGapWalkable_PathGoesAround()
        {
            const float tile = 1.6f;
            var nav = new WalkGridNavGraph(5, 3, tile, 0.45f, (x, y) => true, (x, y) => 0);

            // Prop no centro da célula (2,1): a cápsula no centro bloqueia essa célula.
            Vector3 blockedCenter = new Vector3(nav.CellCenterX(2), 1.0f, nav.CellCenterZ(1));
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "prop_cliff_ledge_block";
            wall.transform.position = blockedCenter;
            wall.transform.localScale = new Vector3(0.8f, 2.0f, 0.8f);
            wall.layer = SolidWorldPropColliders.ObstacleLayerIndex > 0
                ? SolidWorldPropColliders.ObstacleLayerIndex
                : wall.layer;

            // Dois pilares nas laterais da célula (2,0), centro livre (vão andável).
            Vector3 gapCenter = new Vector3(nav.CellCenterX(2), 0f, nav.CellCenterZ(0));
            var left = GameObject.CreatePrimitive(PrimitiveType.Cube);
            left.name = "col_left";
            left.transform.position = gapCenter + new Vector3(-0.65f, 1.0f, 0f);
            left.transform.localScale = new Vector3(0.25f, 2.0f, 0.25f);
            var right = GameObject.CreatePrimitive(PrimitiveType.Cube);
            right.name = "col_right";
            right.transform.position = gapCenter + new Vector3(0.65f, 1.0f, 0f);
            right.transform.localScale = new Vector3(0.25f, 2.0f, 0.25f);
            int obs = SolidWorldPropColliders.ObstacleLayerIndex;
            if (obs > 0)
            {
                left.layer = obs;
                right.layer = obs;
            }

            Physics.SyncTransforms();
            WalkGridPropOccupancy.Refresh(nav);

            Assert.IsTrue(nav.IsPropBlocked(2, 1), "Célula com prop no centro fica bloqueada.");
            Assert.IsFalse(nav.IsWalkable(2, 1));
            Assert.IsFalse(nav.IsPropBlocked(2, 0), "Vão no centro da célula permanece andável (não usa o AABB conjunto).");
            Assert.IsTrue(nav.IsWalkable(2, 0));

            var path = new List<NavPoint>();
            Assert.IsTrue(nav.FindPath(0, 1, 4, 1, path), "O A* contorna a célula ocupada.");
            foreach (var p in path)
                Assert.IsFalse(p.GridX == 2 && p.GridY == 1, "Não atravessa a célula do prop.");
        }

        private static bool TryReadModelIsReadable(string modelName, out bool readable, out string source)
        {
            readable = false;
            source = null;
#if UNITY_EDITOR
            string[] guids = AssetDatabase.FindAssets(modelName);
            if (guids != null)
            {
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (string.IsNullOrEmpty(path) || !path.EndsWith(modelName + ".fbx")) continue;
                    var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                    if (importer != null)
                    {
                        readable = importer.isReadable;
                        source = path;
                        return true;
                    }
                    string metaFromAsset = path + ".meta";
                    if (TryParseMetaReadable(metaFromAsset, out readable))
                    {
                        source = metaFromAsset;
                        return true;
                    }
                }
            }
#endif
            foreach (string candidate in EnumerateMetaCandidates(modelName))
            {
                if (TryParseMetaReadable(candidate, out readable))
                {
                    source = candidate;
                    return true;
                }
            }
            return false;
        }

        private static IEnumerable<string> EnumerateSearchRoots()
        {
            if (!string.IsNullOrEmpty(Application.dataPath))
                yield return Path.Combine(Application.dataPath, "Resources/Models/KharDun");
            yield return Path.Combine("Game/Assets/Resources/Models/KharDun");
            yield return "/var/tmp/PE_propcol_wt/Game/Assets/Resources/Models/KharDun";
            string env = System.Environment.GetEnvironmentVariable("PE_PROPCOL_WT");
            if (!string.IsNullOrEmpty(env))
                yield return Path.Combine(env, "Game/Assets/Resources/Models/KharDun");
        }

        private static IEnumerable<string> EnumerateMetaCandidates(string modelName)
        {
            string file = modelName + ".fbx.meta";
            foreach (string root in EnumerateSearchRoots())
            {
                yield return Path.Combine(root, file);
                yield return Path.Combine(root, "Collision", file);
            }
        }

        private static bool TryFindCollisionFbx(string colModelName, out string path)
        {
            path = null;
            string file = colModelName + ".fbx";
            foreach (string root in EnumerateSearchRoots())
            {
                string candidate = Path.Combine(root, "Collision", file);
                if (File.Exists(candidate)) { path = candidate; return true; }
                candidate = Path.Combine(root, file);
                if (File.Exists(candidate)) { path = candidate; return true; }
            }
            return false;
        }

        private static bool TryReadColTris(string propName, out int tris)
        {
            tris = 0;
            foreach (string root in EnumerateSearchRoots())
            {
                string stats = Path.Combine(root, "Collision", "collision_mesh_stats.json");
                if (!File.Exists(stats)) continue;
                string json = File.ReadAllText(stats);
                var m = Regex.Match(json,
                    "\"name\"\\s*:\\s*\"" + Regex.Escape(propName) + "\"[\\s\\S]*?\"col_tris\"\\s*:\\s*(\\d+)");
                if (!m.Success) continue;
                tris = int.Parse(m.Groups[1].Value);
                return true;
            }
            return false;
        }

        private static bool TryParseMetaReadable(string metaPath, out bool readable)
        {
            readable = false;
            if (string.IsNullOrEmpty(metaPath) || !File.Exists(metaPath)) return false;
            string text = File.ReadAllText(metaPath);
            var m = Regex.Match(text, @"clipAnimations:\s*\[\]\s*\n\s*isReadable:\s*(\d)");
            if (!m.Success) m = Regex.Match(text, @"isReadable:\s*(\d)");
            if (!m.Success) return false;
            readable = m.Groups[1].Value == "1";
            return true;
        }

        private static GameObject CreateMeshColumn(Transform parent, string name, Vector3 pos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            return go;
        }
    }
}
