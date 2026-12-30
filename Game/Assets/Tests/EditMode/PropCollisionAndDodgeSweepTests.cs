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
            Assert.AreEqual(SolidWorldPropColliders.ColliderStyle.ConvexColMesh, SolidWorldPropColliders.StyleFor("prop_basalt_columns"));
            Assert.IsFalse(SolidWorldPropColliders.UsesNonConvexMeshCollider("prop_basalt_columns"));
            Assert.IsTrue(SolidWorldPropColliders.UsesColMesh("prop_basalt_columns"));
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
            // Aglomerado sólido único de basalto (1 componente estanque, sem vão caminhável):
            // usa UM MeshCollider CONVEXO com o _col decimado para bloquear também no interior do casco.
            var a = CreateMeshColumn(cluster.transform, "col_a", new Vector3(-1.2f, 1.0f, 0f), new Vector3(0.5f, 2.0f, 0.5f));
            var b = CreateMeshColumn(cluster.transform, "col_b", new Vector3(0f, 1.0f, 0f), new Vector3(0.5f, 2.0f, 0.5f));
            var c = CreateMeshColumn(cluster.transform, "col_c", new Vector3(1.2f, 1.0f, 0f), new Vector3(0.5f, 2.0f, 0.5f));

            int added = SolidWorldPropColliders.EnsureOn(cluster);
            Assert.AreEqual(1, added);
            Assert.IsNull(cluster.GetComponent<Collider>(), "O raiz do conjunto não recebe uma caixa única.");
            var mc = a.GetComponent<MeshCollider>();
            Assert.IsNotNull(mc);
            Assert.IsTrue(mc.convex, "prop_basalt_columns é um aglomerado sólido: MeshCollider deve ser convexo.");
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
                    // Arco/passagem/escada/entrada: non-convex; pedra maciça (cluster, colunas de basalto, sword_rock, fissured): casco convexo.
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

        [Test]
        public void BasaltColumns_ConvexMeshCollider_BlocksCapsuleAtRimAndDeepInside()
        {
            // Escala 2.5× (mesma ordem dos clusters âncora da Fase 2): um MeshCollider não-convexo oco
            // deixaria a cápsula central (r=0.25m) inteiramente dentro da casca com 0 acertos no PhysX.
            var go = CreateMeshColumn(null, "prop_basalt_columns", Vector3.zero, new Vector3(2.5f, 2.5f, 2.5f));
            Mesh visual = go.GetComponent<MeshFilter>().sharedMesh;

            int added = SolidWorldPropColliders.EnsureOn(go);
            Assert.AreEqual(1, added);
            Physics.SyncTransforms();

            var mc = go.GetComponentInChildren<MeshCollider>();
            Collider activeCol = mc != null ? (Collider)mc : go.GetComponentInChildren<BoxCollider>();
            Assert.IsNotNull(activeCol, "prop_basalt_columns precisa ter collider sólido (MeshCollider convexo ou BoxCollider fallback).");
            if (mc != null)
            {
                Assert.IsTrue(mc.convex, "prop_basalt_columns deve usar MeshCollider convexo (volume sólido).");
                Assert.AreNotSame(visual, mc.sharedMesh, "Nunca usa a malha visual no MeshCollider.");
            }

            Bounds b = activeCol.bounds;
            Vector3 deepInside = new Vector3(b.center.x, 0f, b.center.z);
            Vector3 deepBottom = new Vector3(b.center.x, b.min.y + Mathf.Min(1.0f, b.size.y * 0.30f), b.center.z);
            Vector3 deepTop = new Vector3(b.center.x, b.min.y + Mathf.Min(2.0f, b.size.y * 0.60f), b.center.z);

            var hits = new Collider[8];
            int deepHits = Physics.OverlapCapsuleNonAlloc(
                deepBottom, deepTop, 0.25f, hits, CharacterCollisionSweep.ObstacleLayerMask, QueryTriggerInteraction.Ignore);
            Assert.Greater(deepHits, 0, "OverlapCapsuleNonAlloc precisa retornar acerto PROFUNDAMENTE dentro de prop_basalt_columns.");

            Assert.IsTrue(CharacterCollisionSweep.IsBlockedAt(deepInside, 0f),
                "Cápsula no interior profundo de prop_basalt_columns precisa ser bloqueada.");

            Vector3 rim = new Vector3(b.max.x - 0.15f, 0f, b.center.z);
            Assert.IsTrue(CharacterCollisionSweep.IsBlockedAt(rim, 0f),
                "Cápsula na borda de prop_basalt_columns precisa ser bloqueada.");

            Vector3 outside = new Vector3(b.max.x + 2.5f, 0f, b.center.z);
            Assert.IsFalse(CharacterCollisionSweep.IsBlockedAt(outside, 0f),
                "Ponto fora do aglomerado de basalto permanece livre.");
        }

        [Test]
        public void EnsureOn_StaticBatchedStalagmite_ValidRendererBounds_BuildsUprightWorldCapsule()
        {
            var combinedLocal = new Mesh { name = "Combined Mesh (root: scene) 42" };
            combinedLocal.vertices = new[]
            {
                new Vector3(-1f, 0f, -1f), new Vector3(1f, 0f, -1f),
                new Vector3(1f, 0f, 1f), new Vector3(-1f, 3f, 1f)
            };
            combinedLocal.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            combinedLocal.RecalculateBounds();

            var stalag = new GameObject("ZA_prop_stalagmite_a");
            stalag.transform.position = new Vector3(3f, 0f, 4f);
            stalag.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            var mf = stalag.AddComponent<MeshFilter>();
            mf.sharedMesh = combinedLocal;
            stalag.AddComponent<MeshRenderer>();

            Assert.IsTrue(SolidWorldPropColliders.IsStaticBatchedMesh(mf));
            int added = SolidWorldPropColliders.EnsureOn(stalag);
            Assert.AreEqual(1, added, "ZA_prop_stalagmite_a com Static Batching e bounds válidos não pode perder o collider.");
            Physics.SyncTransforms();

            Transform child = stalag.transform.Find(SolidWorldPropColliders.StaticBatchColliderChildName);
            Assert.IsNotNull(child, "Deve criar filho upright PD_StaticBatchCol sem distorção de rotação.");
            Assert.AreEqual(Quaternion.identity, child.rotation, "Cápsula fallback de Static Batching permanece vertical no mundo.");
            var cap = child.GetComponent<CapsuleCollider>();
            Assert.IsNotNull(cap);
            Assert.AreEqual(1, cap.direction);
            Assert.IsTrue(CharacterCollisionSweep.IsBlockedAt(new Vector3(3f, 0f, 4f), 0f));
            Assert.AreEqual(0, SolidWorldPropColliders.EnsureOn(stalag), "Idempotente: não duplica PD_StaticBatchCol.");
        }

        [Test]
        public void EnsureOn_StaticBatchedStalagmite_OversizedCombinedMesh_DoesNotCreateGiantColliderOrCorruptWorldBounds()
        {
            var giant = new Mesh { name = "Combined Mesh (root: scene) 99" };
            giant.vertices = new[] { new Vector3(-60f, 0f, -60f), new Vector3(60f, 20f, 60f), new Vector3(60f, 0f, -60f) };
            giant.triangles = new[] { 0, 1, 2 };
            giant.RecalculateBounds();

            var stalag = new GameObject("ZA_prop_stalagmite_a");
            stalag.transform.position = new Vector3(10f, 0f, 10f);
            var mf = stalag.AddComponent<MeshFilter>();
            mf.sharedMesh = giant;
            stalag.AddComponent<MeshRenderer>();

            Bounds wb = SolidWorldPropColliders.WorldBoundsOf(mf);
            Assert.AreEqual(Vector3.zero, wb.size, "WorldBoundsOf nunca pode vazar os bounds do Combined Mesh gigante.");

            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new Regex("Combined Mesh"));
            int added = SolidWorldPropColliders.EnsureOn(stalag);
            Assert.AreEqual(0, added, "Nunca cria collider gigante quando renderer bounds excedem MaxStaticBatchPropExtentMeters.");
            Assert.AreEqual(0, stalag.GetComponentsInChildren<Collider>(true).Length);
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

        private static GameObject CreateBoxProp(Transform parent, string name, Vector3 pos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            return go;
        }

        [Test]
        public void WalkableBridgeDeck_IsGroundCollider_AndEnsureOnDoesNotTreatBridgeChildrenAsWallBlockers()
        {
            var bridge = CreateBoxProp(null, "arch_bridge_ornate", new Vector3(0f, 0.8f, 0f), new Vector3(4f, 1.6f, 8f));
            var deckGo = new GameObject("PD_WalkableBridgeDeck");
            deckGo.transform.SetParent(bridge.transform, false);
            deckGo.layer = 0;
            var deckCol = deckGo.AddComponent<BoxCollider>();
            deckCol.center = Vector3.zero;
            deckCol.size = Vector3.one;

            var nestedGo = new GameObject("DeckNestedSurface");
            nestedGo.transform.SetParent(deckGo.transform, false);
            var nestedCol = nestedGo.AddComponent<BoxCollider>();
            nestedCol.center = Vector3.zero;
            nestedCol.size = new Vector3(0.5f, 0.5f, 0.5f);

            var namedDeck = new GameObject("WalkableBridgeDeck");
            var namedDeckCol = namedDeck.AddComponent<BoxCollider>();

            var stairs = CreateBoxProp(null, "prop_stone_stairs", new Vector3(20f, 0.6f, 0f), new Vector3(3f, 1.2f, 4f));
            var stairsDeck = new GameObject("PD_WalkableBridgeDeck");
            stairsDeck.transform.SetParent(stairs.transform, false);
            stairsDeck.layer = 0;
            stairsDeck.AddComponent<BoxCollider>();

            var solidWall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            solidWall.name = "prop_cliff_ledge_block";
            solidWall.transform.position = new Vector3(40f, 1.0f, 0f);
            solidWall.transform.localScale = new Vector3(2f, 2f, 2f);
            var solidCol = solidWall.GetComponent<BoxCollider>();

            Physics.SyncTransforms();

            Assert.IsFalse(SolidWorldPropColliders.IsWalkableGroundCollider(null));
            Assert.IsTrue(SolidWorldPropColliders.IsWalkableGroundCollider(deckCol));
            Assert.IsTrue(SolidWorldPropColliders.IsWalkableGroundCollider(nestedCol));
            Assert.IsTrue(SolidWorldPropColliders.IsWalkableGroundCollider(namedDeckCol));
            Assert.IsFalse(SolidWorldPropColliders.IsWalkableGroundCollider(solidCol));

            // Even though the deck collider extends above maxStepUp (1.6m > 0.6m), it never acts as a wall blocker.
            Assert.IsFalse(CharacterCollisionSweep.ColliderBlocksStanding(deckCol, 0f, CharacterCollisionSweep.DefaultMaxStepUpMeters));
            Assert.IsFalse(CharacterCollisionSweep.IsBlockedAt(new Vector3(0f, 0f, 0f), 0f));

            Assert.AreEqual(0, SolidWorldPropColliders.EnsureOn(bridge),
                "Walkable bridge with PD_WalkableBridgeDeck child must not receive solid obstacle colliders.");
            Assert.AreEqual(0, deckGo.layer, "PD_WalkableBridgeDeck must remain on Default layer (0).");
            Assert.IsNull(bridge.GetComponent<BoxCollider>());
            Assert.IsNull(bridge.GetComponent<MeshCollider>());

            Assert.AreEqual(0, SolidWorldPropColliders.EnsureOn(stairs),
                "Catalog stair/bridge with PD_WalkableBridgeDeck child must not receive solid obstacle colliders.");
            Assert.IsNull(stairs.GetComponent<BoxCollider>());
            Assert.IsNull(stairs.GetComponent<MeshCollider>());
        }

        [Test]
        public void EnsureOn_ElongatedAsymmetricProps_GetFittedBoxInsteadOfCapsule_AndCenarioCExpansionIsGuarded()
        {
            Assert.AreEqual(1.35f, SolidWorldPropColliders.AnisotropicCapsuleAspectThreshold, 1e-4f);
            Assert.AreEqual(0.90f, SolidWorldPropColliders.AnisotropicBoxInset, 1e-4f);

            // Elongated Capsule-style catalog prop (3.0 x 1.2 => aspect 2.50 > 1.35) gets fitted BoxCollider instead of giant CapsuleCollider.
            var elongatedLantern = CreateBoxProp(null, "prop_crystal_lantern", new Vector3(0f, 1.2f, 0f), new Vector3(3.0f, 2.4f, 1.2f));
            Assert.AreEqual(1, SolidWorldPropColliders.EnsureOn(elongatedLantern));
            var lanternBox = elongatedLantern.GetComponent<BoxCollider>();
            Assert.IsNotNull(lanternBox, "Elongated Capsule-style prop (aspect > 1.35) must fit a BoxCollider.");
            Assert.IsNull(elongatedLantern.GetComponent<CapsuleCollider>(),
                "Elongated prop must NOT get an oversized circular CapsuleCollider.");
            Assert.AreEqual(0.90f, lanternBox.size.x, 0.02f);
            Assert.AreEqual(0.90f, lanternBox.size.z, 0.02f);

            Physics.SyncTransforms();
            Assert.IsFalse(CharacterCollisionSweep.IsBlockedAt(new Vector3(0f, 0f, 1.15f), 0f),
                "Fitted narrow Z side (1.08m total, half=0.54m) must not phantom-block at z=1.15m.");
            Assert.IsTrue(CharacterCollisionSweep.IsBlockedAt(new Vector3(1.10f, 0f, 0f), 0f),
                "Wide X axis (2.70m total, half=1.35m) must block at x=1.10m.");

            // Symmetric Capsule-style prop (aspect 1.07 <= 1.35) retains CapsuleCollider.
            var symLantern = CreateBoxProp(null, "prop_crystal_lantern", new Vector3(12f, 1.2f, 0f), new Vector3(1.6f, 2.4f, 1.5f));
            Assert.AreEqual(1, SolidWorldPropColliders.EnsureOn(symLantern));
            Assert.IsNotNull(symLantern.GetComponent<CapsuleCollider>());
            Assert.IsNull(symLantern.GetComponent<BoxCollider>());

            // Elongated holo pillar structure (2.357 x 1.626 => aspect 1.45 > 1.35) receives fitted BoxCollider.
            var holoPillar = CreateBoxProp(null, "tech_prismatic_exchange_holo_pillar", new Vector3(24f, 1.2f, 0f), new Vector3(2.357f, 2.4f, 1.626f));
            Assert.AreEqual(1, SolidWorldPropColliders.EnsureOn(holoPillar));
            Assert.IsNotNull(holoPillar.GetComponent<BoxCollider>());
            Assert.IsNull(holoPillar.GetComponent<CapsuleCollider>());

            // EnsureOnCategory, EnsureOnProp, and EnsureOn skip props under KharDun_CenarioC_5xExpansion and managed child colliders.
            var expRoot = new GameObject("KharDun_CenarioC_5xExpansion");
            var expHolo = CreateBoxProp(expRoot.transform, "tech_prismatic_exchange_holo_pillar", new Vector3(36f, 1.2f, 0f), new Vector3(2.357f, 2.4f, 1.626f));
            var expRock = CreateBoxProp(expRoot.transform, "Boulder_UnderCenarioC", new Vector3(42f, 1.0f, 0f), new Vector3(2f, 2f, 2f));
            var expCatalog = CreateBoxProp(expRoot.transform, "prop_cliff_ledge_block", new Vector3(48f, 1.0f, 0f), new Vector3(2f, 2f, 2f));

            Assert.AreEqual(0, SolidWorldPropColliders.EnsureOnCategory(expHolo, SolidWorldPropColliders.PropCollisionCategory.SolidStructure));
            Assert.AreEqual(0, SolidWorldPropColliders.EnsureOnCategory(expRock, SolidWorldPropColliders.PropCollisionCategory.SolidRock));
            Assert.AreEqual(0, SolidWorldPropColliders.EnsureOnProp(expCatalog));
            Assert.AreEqual(0, SolidWorldPropColliders.EnsureOn(expRoot));
            Assert.AreEqual(0, expRoot.GetComponentsInChildren<Collider>(true).Length);

            var managed = CreateBoxProp(null, "arch_managed_test", new Vector3(60f, 1.5f, 0f), new Vector3(2f, 3f, 2f));
            var managedChild = new GameObject("PD_SolidPropCol");
            managedChild.transform.SetParent(managed.transform, false);
            managedChild.AddComponent<BoxCollider>();
            Assert.AreEqual(0, SolidWorldPropColliders.EnsureOnCategory(managed, SolidWorldPropColliders.PropCollisionCategory.SolidStructure));
            Assert.IsNull(managed.GetComponent<Collider>());
        }

        [Test]
        public void Occupancy_OffCenterLamp_RegistersClearance_WideAgentSteersAroundWhileHeroPathIntact()
        {
            const float tile = 1.6f;
            var nav = new WalkGridNavGraph(9, 7, tile, 0.45f, (x, y) => true, (x, y) => 0);

            // Off-center lamp inside cell (4,3) near its +X rim (center + 0.62m, half-width 0.16m => edge at +0.46m > hero 0.34m).
            float cx = nav.CellCenterX(4);
            float cz = nav.CellCenterZ(3);
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lamp.name = "prop_imperial_gold_street_lamp";
            lamp.transform.position = new Vector3(cx + 0.62f, 1.5f, cz + 0.10f);
            lamp.transform.localScale = new Vector3(0.32f, 3.0f, 0.32f);
            int obsLayer = SolidWorldPropColliders.ObstacleLayerIndex;
            if (obsLayer > 0) lamp.layer = obsLayer;

            Physics.SyncTransforms();
            WalkGridPropOccupancy.Refresh(nav);

            Assert.IsFalse(nav.IsPropBlocked(4, 3), "Off-center lamp must not binary-block the 1.6m cell for narrow heroes.");
            Assert.IsTrue(nav.IsWalkable(4, 3));
            Assert.Less(nav.GetPropClearance(4, 3), 0.60f,
                "Off-center lamp must register tight clearance on (4,3) so wide monsters avoid it.");
            Assert.GreaterOrEqual(nav.GetPropClearance(4, 1), 1.45f);
            Assert.GreaterOrEqual(nav.GetPropClearance(4, 5), 1.45f);

            var heroPath = new List<NavPoint>();
            Assert.IsTrue(nav.FindPath(1, 3, 7, 3, heroPath), "Narrow hero path remains intact.");
            Assert.GreaterOrEqual(heroPath.Count, 2);

            var widePath = new List<NavPoint>();
            Assert.IsTrue(nav.FindPathWithClearance(1, 3, 7, 3, 1.45f, widePath),
                "Wide-radius (1.45m) agent must find a smooth clearance-aware route around off-center prop.");
            Assert.GreaterOrEqual(widePath.Count, 3, "Wide path must detour instead of cutting straight through (4,3).");

            for (int i = 0; i < widePath.Count; i++)
            {
                var pt = widePath[i];
                Assert.IsFalse(pt.GridX == 4 && pt.GridY == 3,
                    "Wide-radius (1.45m) agent must steer around off-center prop cell (4,3).");
                Assert.GreaterOrEqual(nav.GetPropClearance(pt.GridX, pt.GridY), 1.35f,
                    $"Wide-radius waypoint ({pt.GridX},{pt.GridY}) clearance too tight ({nav.GetPropClearance(pt.GridX, pt.GridY):F2}m).");
            }
            for (int i = 0; i < widePath.Count - 1; i++)
            {
                var a = widePath[i];
                var b = widePath[i + 1];
                Assert.IsTrue(
                    EnemyCrowdSteering.HasWorldLineOfSight(nav, a.X, a.Z, b.X, b.Z, 0f, (gx, gy) => nav.GetPropClearance(gx, gy) < 0.80f),
                    "Smoothed wide-radius segment must not cut through tight off-center prop clearance cells.");
            }

            // Narrow 1-tile doorway with off-center lamp on edge keeps hero passage open.
            var doorNav = new WalkGridNavGraph(
                9, 5, tile, 0.45f,
                (x, y) => x != 4 || y == 2,
                (x, y) => 0);
            float dcx = doorNav.CellCenterX(4);
            float dcz = doorNav.CellCenterZ(2);
            var doorLamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            doorLamp.name = "prop_crystal_lantern_cage";
            doorLamp.transform.position = new Vector3(dcx, 1.5f, dcz + 0.62f);
            doorLamp.transform.localScale = new Vector3(0.32f, 3.0f, 0.32f);
            if (obsLayer > 0) doorLamp.layer = obsLayer;

            Physics.SyncTransforms();
            WalkGridPropOccupancy.Refresh(doorNav);

            Assert.IsFalse(doorNav.IsPropBlocked(4, 2));
            Assert.IsTrue(doorNav.IsWalkable(4, 2));
            Assert.Less(doorNav.GetPropClearance(4, 2), 1.45f);
            var doorHeroPath = new List<NavPoint>();
            Assert.IsTrue(doorNav.FindPath(1, 2, 7, 2, doorHeroPath),
                "Narrow hero must still pass through 1-tile doorway with off-center lamp.");
        }

        [Test]
        public void CombatLineOfSight_AndSmartDetour_RejectWaistHighPropsAndSelectClearDetour()
        {
            int obsLayer = SolidWorldPropColliders.ObstacleLayerIndex;

            // 0.85m waist-high prop (above 0.72m waist probe, below 0.95m chest ray) at (0, 0, 0).
            var waistProp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            waistProp.name = "Z5_WaistProp_LowCrystal";
            waistProp.transform.position = new Vector3(0f, 0.425f, 0f);
            waistProp.transform.localScale = new Vector3(1.10f, 0.85f, 2.40f);
            if (obsLayer > 0) waistProp.layer = obsLayer;

            // 1.15m waist-to-chest prop in separate test lane z=12m.
            var midProp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            midProp.name = "Z5_WaistProp_115cm";
            midProp.transform.position = new Vector3(0f, 0.575f, 12f);
            midProp.transform.localScale = new Vector3(1.10f, 1.15f, 2.40f);
            if (obsLayer > 0) midProp.layer = obsLayer;

            // 0.45m low curb in lane z=24m (below 0.65m floor clearance cutoff).
            var lowCurb = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lowCurb.name = "Z5_LowCurb_45cm";
            lowCurb.transform.position = new Vector3(0f, 0.225f, 24f);
            lowCurb.transform.localScale = new Vector3(1.10f, 0.45f, 2.40f);
            if (obsLayer > 0) lowCurb.layer = obsLayer;

            Physics.SyncTransforms();

            Assert.IsFalse(
                CombatLineOfSightAndDetour.HasFullBodyCombatLineOfSight(
                    new Vector3(-3.5f, 0f, 0f), new Vector3(3.5f, 0f, 0f), 1.45f, 3.25f),
                "0.85m waist-high prop must block HasFullBodyCombatLineOfSight.");
            Assert.IsFalse(
                CombatLineOfSightAndDetour.HasFullBodyCombatLineOfSight(
                    new Vector3(-3.5f, 0f, 12f), new Vector3(3.5f, 0f, 12f), 1.45f, 3.25f),
                "1.15m waist-high prop must block HasFullBodyCombatLineOfSight.");
            Assert.IsTrue(
                CombatLineOfSightAndDetour.HasFullBodyCombatLineOfSight(
                    new Vector3(-3.5f, 0f, 5f), new Vector3(3.5f, 0f, 5f), 1.45f, 3.25f),
                "Open lane must preserve full-body combat LoS.");
            Assert.IsTrue(
                CombatLineOfSightAndDetour.HasFullBodyCombatLineOfSight(
                    new Vector3(-3.5f, 0f, 24f), new Vector3(3.5f, 0f, 24f), 1.45f, 3.25f),
                "0.45m low curb (<= 0.65m) must not falsely block full-body combat LoS.");

            // HasClearBodyStepForRadius rejects direct step and long anti-tunneling step across waist-high prop.
            Assert.IsFalse(
                CombatLineOfSightAndDetour.HasClearBodyStepForRadius(
                    new Vector3(-2.5f, 0f, 0f), new Vector3(2.5f, 0f, 0f), 0f, 1.45f, 3.25f),
                "Long step through 0.85m waist-high prop must be rejected.");
            Assert.IsTrue(
                CombatLineOfSightAndDetour.HasClearBodyStepForRadius(
                    new Vector3(-2.5f, 0f, 5f), new Vector3(2.5f, 0f, 5f), 0f, 1.45f, 3.25f),
                "Open lane step must be clear.");

            // ChooseSmartBodyDetourDirection steers around the waist-high prop and respects blocked flanks.
            Vector3 origin = new Vector3(-2.8f, 0f, 0f);
            Vector3 target = new Vector3(3.5f, 0f, 0f);
            int preferredSide = 1;
            Vector3 detour = CombatLineOfSightAndDetour.ChooseSmartBodyDetourDirection(
                origin, 0f, target, 1.45f, 3.25f, 2.6f, ref preferredSide);
            Assert.AreEqual(1.0f, detour.magnitude, 0.02f);
            Assert.AreEqual(0f, detour.y, 1e-4f);
            Assert.Greater(Mathf.Abs(detour.z), 0.30f, "Detour must steer laterally around waist-high prop.");
            Assert.IsTrue(
                CombatLineOfSightAndDetour.HasClearBodyStepForRadius(origin, origin + detour * 1.6f, 0f, 1.45f, 3.25f),
                "Selected detour direction must yield a clear body step.");

            int sidePosBlocked = 1;
            Vector3 detourNegZ = CombatLineOfSightAndDetour.ChooseSmartBodyDetourDirection(
                origin, 0f, target, 1.45f, 3.25f, 2.6f, ref sidePosBlocked,
                pt => pt.z > 0.3f);
            Assert.Less(detourNegZ.z, -0.30f, "When +Z flank is grid-blocked, detour must select clear -Z flank.");

            int sideNegBlocked = -1;
            Vector3 detourPosZ = CombatLineOfSightAndDetour.ChooseSmartBodyDetourDirection(
                origin, 0f, target, 1.45f, 3.25f, 2.6f, ref sideNegBlocked,
                pt => pt.z < -0.3f);
            Assert.Greater(detourPosZ.z, 0.30f, "When -Z flank is grid-blocked, detour must select clear +Z flank.");
        }
    }
}
