using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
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
        public void EnsureOn_AddsOneColliderPerColumnMesh_NotAGiantParentBox()
        {
            var cluster = new GameObject("prop_basalt_columns");
            // Três colunas separadas: o binder precisa de um collider por malha, senão o vão some.
            var a = CreateMeshColumn(cluster.transform, "col_a", new Vector3(-1.2f, 1.0f, 0f), new Vector3(0.5f, 2.0f, 0.5f));
            var b = CreateMeshColumn(cluster.transform, "col_b", new Vector3(0f, 1.0f, 0f), new Vector3(0.5f, 2.0f, 0.5f));
            var c = CreateMeshColumn(cluster.transform, "col_c", new Vector3(1.2f, 1.0f, 0f), new Vector3(0.5f, 2.0f, 0.5f));

            int added = SolidWorldPropColliders.EnsureOn(cluster);
            Assert.AreEqual(3, added);
            Assert.IsNull(cluster.GetComponent<Collider>(), "O raiz do conjunto não recebe uma caixa única.");
            Assert.IsNotNull(a.GetComponent<MeshCollider>());
            Assert.IsNotNull(b.GetComponent<MeshCollider>());
            Assert.IsNotNull(c.GetComponent<MeshCollider>());
            Assert.IsFalse(a.GetComponent<MeshCollider>().convex);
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
