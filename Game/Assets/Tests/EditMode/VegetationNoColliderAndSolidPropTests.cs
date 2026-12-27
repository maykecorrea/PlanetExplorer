using System.Collections.Generic;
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
    /// Regra do Mayke: "mato é mato" (capim, grama, arbusto, planta: SEM collider) e
    /// "pesado bloqueia" (pedra, árvore, cristal grande, estrutura: COM collider primitivo/convexo).
    /// Também: o chão não é parede invisível, a célula de prop do A* não trava o WASD e o monstro tem corpo sólido.
    /// </summary>
    public class VegetationNoColliderAndSolidPropTests
    {
        private Scene _scene;

        [SetUp]
        public void SetUp()
        {
#if UNITY_EDITOR
            _scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
#else
            _scene = SceneManager.CreateScene("VegColTest");
            SceneManager.SetActiveScene(_scene);
#endif
        }

        [TearDown]
        public void TearDown()
        {
            if (!_scene.IsValid()) return;
            foreach (var r in _scene.GetRootGameObjects()) if (r != null) Object.DestroyImmediate(r);
        }

        private static GameObject MeshObj(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = size;
            return go;
        }

        [Test]
        public void Category_PlantsAreVisualOnly_HeavyPropsAreSolid()
        {
            var big = new Vector3(2f, 2.5f, 2f);
            foreach (var n in new[] { "prop_cave_flora", "ZA_Veg_GrassShort_Palha", "ZA_Veg_GrassTall_Oliva", "ZA_Veg_DryShrub_A",
                                      "bush_01", "prop_cave_mushrooms", "Fern_Big", "plant_small" })
                Assert.AreEqual(SolidWorldPropColliders.PropCollisionCategory.PlantVisualOnly, SolidWorldPropColliders.CategoryFor(n, big), n);
            foreach (var n in new[] { "ZA_Veg_Pebbles", "ZA_Veg_Twig", "Decal_IronDust" })
                Assert.IsTrue(SolidWorldPropColliders.IsVisualOnlyCategory(SolidWorldPropColliders.CategoryFor(n, big)), n);

            Assert.AreEqual(SolidWorldPropColliders.PropCollisionCategory.SolidRock, SolidWorldPropColliders.CategoryFor("ZA_prop_rock_cluster", big));
            Assert.AreEqual(SolidWorldPropColliders.PropCollisionCategory.SolidRock, SolidWorldPropColliders.CategoryFor("Boulder_A", big));
            Assert.AreEqual(SolidWorldPropColliders.PropCollisionCategory.SolidTree, SolidWorldPropColliders.CategoryFor("prop_tree_ancient_dead", new Vector3(4f, 6f, 4f)));
            Assert.AreEqual(SolidWorldPropColliders.PropCollisionCategory.SolidCrystal, SolidWorldPropColliders.CategoryFor("ZA_prop_crystal_cluster", big));
            Assert.AreEqual(SolidWorldPropColliders.PropCollisionCategory.SolidStructure, SolidWorldPropColliders.CategoryFor("crashed_ship_anu", big));
            Assert.AreEqual(SolidWorldPropColliders.PropCollisionCategory.Ground, SolidWorldPropColliders.CategoryFor("ZA_Chao_03", new Vector3(60f, 6f, 60f)));

            // Pedra pequena / cristalzinho = rasteiro (passa por cima), sem collider.
            Assert.AreEqual(SolidWorldPropColliders.PropCollisionCategory.SmallClutter, SolidWorldPropColliders.CategoryFor("ZA_prop_rock_cluster", new Vector3(0.6f, 0.3f, 0.5f)));
            Assert.AreEqual(SolidWorldPropColliders.PropCollisionCategory.SmallClutter, SolidWorldPropColliders.CategoryFor("prop_crystal_cluster", new Vector3(0.4f, 0.6f, 0.4f)));

            // O prefixo do gerador da zona A não esconde mais o prop do catálogo.
            Assert.IsTrue(SolidWorldPropColliders.IsSolidPropName("ZA_prop_rock_cluster"));
            Assert.IsTrue(SolidWorldPropColliders.IsSolidPropName("ZA_prop_basalt_columns"));
            Assert.IsFalse(SolidWorldPropColliders.IsSolidPropName("ZA_Veg_DryShrub_A"));
        }

        [Test]
        public void EnsureOn_StripsEveryColliderFromPlants_KeepsTriggers()
        {
            var shrub = MeshObj(null, "ZA_Veg_DryShrub_B", new Vector3(0f, 0.6f, 0f), new Vector3(1.4f, 1.2f, 1.4f));
            shrub.AddComponent<BoxCollider>();
            var grass = MeshObj(null, "grass_patch_tall", new Vector3(3f, 0.4f, 0f), new Vector3(2f, 0.8f, 2f));
            var mc = grass.AddComponent<MeshCollider>();
            mc.sharedMesh = grass.GetComponent<MeshFilter>().sharedMesh;
            var trig = grass.AddComponent<SphereCollider>(); trig.isTrigger = true;

            SolidWorldPropColliders.EnsureOn(shrub);
            SolidWorldPropColliders.EnsureOn(grass);
            Assert.AreEqual(0, CountSolid(shrub), "Arbusto não pode ter collider.");
            Assert.AreEqual(0, CountSolid(grass), "Capim não pode ter collider (nem MeshCollider esquecido).");
            Assert.IsNotNull(grass.GetComponent<SphereCollider>(), "Trigger de interação continua.");
        }

        [Test]
        public void EnsureOn_RockAndTreeGetOneSimpleCollider_SizedToVisibleMass_OnObstacleLayer()
        {
            var rock = MeshObj(null, "Boulder_Desert_A", new Vector3(0f, 1f, 0f), new Vector3(2f, 2f, 2f));
            Assert.Greater(SolidWorldPropColliders.EnsureOn(rock), 0);
            var box = rock.GetComponent<BoxCollider>();
            Assert.IsNotNull(box, "Pedra ganha caixa.");
            Assert.LessOrEqual(box.size.x, 1.0f, "Caixa na massa visível (85%), não maior que a malha.");
            Assert.AreEqual(0, rock.GetComponentsInChildren<MeshCollider>(true).Length);
            int obstacle = LayerMask.NameToLayer(SolidWorldPropColliders.ObstacleLayerName);
            if (obstacle > 0) Assert.AreEqual(obstacle, rock.layer);

            var tree = new GameObject("ZA_prop_tree_ancient_dead");
            MeshObj(tree.transform, "trunk", new Vector3(10f, 2f, 0f), new Vector3(0.5f, 4f, 0.5f));
            MeshObj(tree.transform, "crown_leaves", new Vector3(10f, 5f, 0f), new Vector3(4f, 2f, 4f));
            Assert.AreEqual(1, SolidWorldPropColliders.EnsureOn(tree));
            var caps = tree.GetComponentsInChildren<CapsuleCollider>(true);
            Assert.AreEqual(1, caps.Length, "Árvore = UMA cápsula no tronco.");
            Assert.AreEqual(1, CountSolid(tree));
            Assert.Less(caps[0].radius * caps[0].transform.lossyScale.x, 1.0f, "Raio do tronco, não da copa (4 m).");
            Assert.AreEqual(0, SolidWorldPropColliders.EnsureOn(tree), "Idempotente.");
        }

        [Test]
        public void TerrainMesh_IsNotAnInvisibleWall_ButARockIs()
        {
            // Rampa de terreno (duna): bounds até 8 m. Subindo, o piso à frente fica um pouco acima do pé atual;
            // antes o MeshCollider do chão contava como obstáculo = parede invisível no campo aberto.
            var ramp = new Mesh();
            ramp.vertices = new[] { new Vector3(-20f, 0f, -5f), new Vector3(-20f, 0f, 5f), new Vector3(20f, 8f, 5f), new Vector3(20f, 8f, -5f) };
            ramp.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            ramp.RecalculateBounds(); ramp.RecalculateNormals();
            var ground = new GameObject("ZA_Chao_07");
            ground.AddComponent<MeshFilter>().sharedMesh = ramp;
            ground.AddComponent<MeshRenderer>();
            ground.AddComponent<MeshCollider>().sharedMesh = ramp;
            Physics.SyncTransforms();
            Assert.IsFalse(CharacterCollisionSweep.IsBlockedAt(new Vector3(0f, 3.9f, 0f), 3.9f), "Terreno (rampa) não é parede.");

            var rock = MeshObj(null, "Boulder_B", new Vector3(0f, 1f, 30f), new Vector3(2f, 2f, 2f));
            SolidWorldPropColliders.EnsureOn(rock);
            Physics.SyncTransforms();
            Assert.IsTrue(CharacterCollisionSweep.IsBlockedAt(new Vector3(0f, 0f, 30f), 0f), "Pedra bloqueia.");
        }

        [Test]
        public void Wasd_IgnoresWholeCellPropBlock_AStarStillAvoidsIt()
        {
            var nav = new WalkGridNavGraph(6, 6, 3.2f, 0.45f, (x, y) => true, (x, y) => 0);
            nav.SetPropBlocked(3, 3, true);
            float ax = nav.CellCenterX(2), az = nav.CellCenterZ(3), bx = nav.CellCenterX(3), bz = nav.CellCenterZ(3);
            Assert.IsFalse(nav.CanMoveWorld(ax, az, bx, bz), "A*/IA: célula de prop continua evitada.");
            Assert.IsTrue(nav.CanMoveWorld(ax, az, bx, bz, terrainOnly: true), "WASD: só a cápsula decide (sem parede de 3,2 m).");
            Assert.IsTrue(nav.CanMoveWorld(bx, bz, bx + 0.5f, bz, terrainOnly: true), "Dentro da célula de prop o herói não fica preso.");
        }

        [Test]
        public void MonsterBody_BlocksHero_ButStepAwayIsFree()
        {
            Vector3 body = Vector3.zero;
            float r = 0.45f + KharDunWorldCombatController.HeroBodyRadiusForEnemies;
            Assert.IsTrue(KharDunWorldCombatController.StepPenetratesBody(new Vector3(-1.2f, 0, 0), new Vector3(-0.5f, 0, 0), body, r));
            Assert.IsFalse(KharDunWorldCombatController.StepPenetratesBody(new Vector3(-1.2f, 0, 0), new Vector3(-1.0f, 0, 0), body, r));
            Assert.IsFalse(KharDunWorldCombatController.StepPenetratesBody(new Vector3(-0.5f, 0, 0), new Vector3(-0.7f, 0, 0), body, r), "Sair do corpo é livre.");
            Assert.IsTrue(KharDunWorldCombatController.StepPenetratesBody(new Vector3(-0.6f, 0, 0), new Vector3(-0.3f, 0, 0), body, r), "Afundar mais é bloqueado.");
        }

        [Test]
        public void EnsureOn_EdgeRockInsideFireContainer_GetsNoCollider()
        {
            // Reproduz exatamente a hierarquia real da Zona A (07_ZoneA_DryEarth_v2/ZA_Nave_Queda/ZA_Fogo_Nave_0/Edge_prop_rock_cluster)
            // que no Player Build recebia BoxCollider gigante de Combined Mesh e travava o movimento do herói.
            var shipArea = new GameObject("ZA_Nave_Queda");
            var fire = new GameObject("ZA_Fogo_Nave_0");
            fire.transform.SetParent(shipArea.transform, false);
            var edgeRock = MeshObj(fire.transform, "Edge_prop_rock_cluster", new Vector3(1f, 0.5f, 1f), new Vector3(1.5f, 1.2f, 1.5f));

            Assert.AreEqual(SolidWorldPropColliders.PropCollisionCategory.Other,
                SolidWorldPropColliders.CategoryFor("ZA_Fogo_Nave_0", new Vector3(3f, 3f, 3f)));
            Assert.IsTrue(SolidWorldPropColliders.IsExcludedSubtreeName("Edge_prop_rock_cluster"));

            int added = SolidWorldPropColliders.EnsureOn(shipArea);
            Assert.AreEqual(0, added, "Fogueira e Edge_prop_rock_cluster não devem ganhar collider sólido.");
            Assert.AreEqual(0, CountSolid(edgeRock));
            Assert.AreEqual(0, CountSolid(fire));
        }

        [Test]
        public void EnsureOn_StaticBatchedCombinedMesh_NeverCreatesGiantBoxCollider()
        {
            // Simula o Static Batching do Player Build: sharedMesh substituído por "Combined Mesh (root: scene) 8"
            // com bounds cobrindo o mapa inteiro (120×20×120 m).
            var giant = new Mesh { name = "Combined Mesh (root: scene) 8" };
            giant.vertices = new[] { new Vector3(-60f, 0f, -60f), new Vector3(60f, 20f, 60f), new Vector3(60f, 0f, -60f) };
            giant.triangles = new[] { 0, 1, 2 };
            giant.RecalculateBounds();

            var rock = new GameObject("Boulder_StaticBatched_Test");
            rock.transform.position = new Vector3(0f, 0f, 0f);
            var mf = rock.AddComponent<MeshFilter>();
            mf.sharedMesh = giant;
            rock.AddComponent<MeshRenderer>();

            Assert.IsTrue(SolidWorldPropColliders.IsStaticBatchedMesh(mf));
            Assert.IsFalse(SolidWorldPropColliders.TryGetLocalMeshBounds(mf, out _),
                "Bounds gigante (> 40 m) de Combined Mesh deve ser recusado.");

            int added = SolidWorldPropColliders.EnsureOn(rock);
            Assert.AreEqual(0, added, "Nunca cria BoxCollider do tamanho do Combined Mesh da cena.");
            Assert.AreEqual(0, CountSolid(rock));
            Physics.SyncTransforms();
            Assert.IsFalse(CharacterCollisionSweep.IsBlockedAt(new Vector3(15f, 0f, 15f), 0f),
                "O herói em campo aberto não pode ficar preso por um collider gigante de static batch.");
        }

        [Test]
        public void IsMoveBlockedBySolid_HeroStuckInsideCollider_CanStepOutButNotDeeper()
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "Wall_EscapeTest";
            box.transform.position = new Vector3(0f, 1.0f, 0f);
            box.transform.localScale = new Vector3(2.0f, 2.0f, 2.0f);
            Physics.SyncTransforms();

            // De fora para dentro: bloqueado.
            Assert.IsTrue(CharacterCollisionSweep.IsMoveBlockedBySolid(
                new Vector3(2.0f, 0f, 0f), new Vector3(1.1f, 0f, 0f), 0f));

            // Já preso dentro (x = 0.6): ir mais fundo (x = 0.4) continua bloqueado, mas sair (x = 0.85) é livre!
            Assert.IsTrue(CharacterCollisionSweep.IsMoveBlockedBySolid(
                new Vector3(0.6f, 0f, 0f), new Vector3(0.4f, 0f, 0f), 0f),
                "Afundar mais no obstáculo continua bloqueado.");
            Assert.IsFalse(CharacterCollisionSweep.IsMoveBlockedBySolid(
                new Vector3(0.6f, 0f, 0f), new Vector3(0.85f, 0f, 0f), 0f),
                "Dar passo para sair de dentro de um obstáculo deve destravar o herói.");
        }

        [Test]
        public void EnsureOn_CapsuleCrystalAndStalagmite_UsesTightRadiusMatchingVisibleSilhouette()
        {
            var stalag = MeshObj(null, "prop_stalagmite_a", new Vector3(5f, 1.5f, 5f), new Vector3(2.0f, 3.0f, 2.0f));
            Assert.AreEqual(1, SolidWorldPropColliders.EnsureOn(stalag));
            var cap = stalag.GetComponent<CapsuleCollider>();
            Assert.IsNotNull(cap, "Estalagmite usa CapsuleCollider.");
            // Diâmetro horizontal local = 1.0 (escala 2.0 -> 2.0 m no mundo): raio 0.34 local = 0.68 m no mundo (~68% da largura).
            Assert.AreEqual(0.34f, cap.radius, 0.02f);
        }

        [Test]
        public void BiomeEnvironmentBuilder_ClassifyBiomeModelCollider_MatchesRules()
        {
            var none = PlanetDiscover.Presentation.Environment.KharDunPhase1BiomeEnvironmentBuilder.BiomeColliderKind.None;
            var trunk = PlanetDiscover.Presentation.Environment.KharDunPhase1BiomeEnvironmentBuilder.BiomeColliderKind.TrunkOrPoleCapsule;
            var crystal = PlanetDiscover.Presentation.Environment.KharDunPhase1BiomeEnvironmentBuilder.BiomeColliderKind.CrystalCapsule;
            var arch = PlanetDiscover.Presentation.Environment.KharDunPhase1BiomeEnvironmentBuilder.BiomeColliderKind.OpenArchJambs;
            var solid = PlanetDiscover.Presentation.Environment.KharDunPhase1BiomeEnvironmentBuilder.BiomeColliderKind.SolidBox;

            System.Func<string, float, bool, bool, PlanetDiscover.Presentation.Environment.KharDunPhase1BiomeEnvironmentBuilder.BiomeColliderKind> classify =
                PlanetDiscover.Presentation.Environment.KharDunPhase1BiomeEnvironmentBuilder.ClassifyBiomeModelCollider;

            // Vegetação, detritos rasteiros, ferramentas, lajes rentes e cogumelos pequenos -> None
            Assert.AreEqual(none, classify("drive_prop_08", 1.2f, true, false));
            Assert.AreEqual(none, classify("veg_fern_01", 0.8f, false, true));
            Assert.AreEqual(none, classify("veg_grass_tuft", 0.5f, false, false));
            Assert.AreEqual(none, classify("veg_shrub_dry", 1.1f, false, false));
            Assert.AreEqual(none, classify("veg_rooibos_bush", 1.4f, false, false));
            Assert.AreEqual(none, classify("veg_didelta_01", 0.9f, false, false));
            Assert.AreEqual(none, classify("veg_succulent_01", 0.4f, false, false));
            Assert.AreEqual(none, classify("veg_iceplant_01", 0.3f, false, false));
            Assert.AreEqual(none, classify("veg_dead_branch", 0.6f, false, false));
            Assert.AreEqual(none, classify("reeds_juncos", 1.2f, false, false));
            Assert.AreEqual(none, classify("quarry_rubble_small", 0.4f, false, false));
            Assert.AreEqual(none, classify("prop_pickaxe", 0.9f, false, false));
            Assert.AreEqual(none, classify("prop_sledgehammer", 1.0f, false, false));
            Assert.AreEqual(none, classify("prop_wooden_ladder", 2.5f, false, false));
            Assert.AreEqual(none, classify("drive_prop_10", 0.8f, false, false));
            Assert.AreEqual(none, classify("drive_prop_11", 0.5f, false, false));
            Assert.AreEqual(none, classify("drive_prop_14", 0.6f, false, false));
            Assert.AreEqual(none, classify("drive_prop_13", 1.9f, false, false));
            Assert.AreEqual(none, classify("custom_foliage_prop", 2.0f, false, true));

            // Troncos, postes, lanternas e cogumelos gigantes -> TrunkOrPoleCapsule
            Assert.AreEqual(trunk, classify("palm_date_01", 7.0f, false, false));
            Assert.AreEqual(trunk, classify("veg_island_tree_02", 6.5f, false, false));
            Assert.AreEqual(trunk, classify("veg_quiver_tree_01", 5.0f, false, false));
            Assert.AreEqual(trunk, classify("drive_prop_02", 3.5f, false, false));
            Assert.AreEqual(trunk, classify("drive_prop_13", 3.2f, false, false));

            // Cristais -> CrystalCapsule + raio proporcional à base rochosa (sem trava 1.80 m em drive_prop_03)
            Assert.AreEqual(crystal, classify("drive_prop_03", 4.0f, false, false));
            Assert.AreEqual(crystal, classify("drive_prop_06", 3.0f, false, false));
            Assert.AreEqual(crystal, classify("drive_prop_12", 2.8f, false, false));
            float wideCrystalR = PlanetDiscover.Presentation.Environment.KharDunPhase1BiomeEnvironmentBuilder
                .ComputeCrystalColliderRadius(new Vector3(5.85f, 4.80f, 5.56f), "drive_prop_03");
            Assert.GreaterOrEqual(wideCrystalR, 2.2f);
            Assert.LessOrEqual(wideCrystalR, 2.6f);

            // Arcos, pórtico/guindaste e escora de mina com vão livre -> OpenArchJambs
            Assert.AreEqual(arch, classify("ruin_vm_serpent_wall_arch", 4.5f, false, false));
            Assert.AreEqual(arch, classify("drive_prop_01", 8.0f, false, false));
            Assert.AreEqual(arch, classify("cav_timber_mine_brace", 4.0f, false, false));

            // Pedras, paredões, ruínas, degraus e altar -> SolidBox
            Assert.AreEqual(solid, classify("rock_boulder_04", 2.5f, false, false));
            Assert.AreEqual(solid, classify("cliff_namaqualand_01", 9.0f, false, false));
            Assert.AreEqual(solid, classify("quarry_rock_face_a", 7.0f, false, false));
            Assert.AreEqual(solid, classify("quarry_modular_fort_01", 6.0f, false, false));
            Assert.AreEqual(solid, classify("shore_rock_moss_01", 1.8f, false, false));
            Assert.AreEqual(solid, classify("drive_prop_08", 3.4f, false, false));
            Assert.AreEqual(solid, classify("drive_prop_16", 4.2f, false, false));
            Assert.AreEqual(solid, classify("ruin_vm_serpent_wall_straight", 4.0f, false, false));
        }

#if UNITY_EDITOR
        [Test]
        public void NoVegetationPrefabOrModel_HasACollider()
        {
            var bad = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:GameObject", new[] { "Assets/Resources", "Assets/Prefabs" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) continue;
                var cat = SolidWorldPropColliders.CategoryFor(go.name, new Vector3(2f, 2f, 2f));
                if (cat != SolidWorldPropColliders.PropCollisionCategory.PlantVisualOnly) continue;
                foreach (var c in go.GetComponentsInChildren<Collider>(true))
                    if (c != null && !c.isTrigger) { bad.Add(path + " -> " + c.GetType().Name + " em " + c.name); break; }
                if (AssetImporter.GetAtPath(path) is ModelImporter mi && mi.addCollider)
                    bad.Add(path + " -> ModelImporter.addCollider = true");
            }
            Assert.IsEmpty(bad, "Vegetação com collider:\n" + string.Join("\n", bad));
        }

        [Test]
        public void KharDunScenes_AfterRuntimeBinder_NoPlantHasCollider_AndHeavyPropsDo()
        {
            var report = new List<string>();
            foreach (var sp in new[] { "Assets/Scenes/Scene_KharDun_CenarioA.unity", "Assets/Scenes/Scene_KharDun_CenarioB.unity", "Assets/Scenes/Scene_KharDun_CenarioC.unity" })
            {
                if (!System.IO.File.Exists(sp)) continue;
                _scene = EditorSceneManager.OpenScene(sp, OpenSceneMode.Single);
                SolidWorldPropColliders.EnsureOnScene(_scene);
                int solidUnits = 0, solidWithCol = 0;
                var seen = new HashSet<GameObject>();
                foreach (var root in _scene.GetRootGameObjects())
                foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(false))
                {
                    if (!mr.enabled) continue;
                    var unit = PrefabUtility.GetOutermostPrefabInstanceRoot(mr.gameObject) ?? mr.gameObject;
                    if (!seen.Add(unit)) continue;
                    var cat = SolidWorldPropColliders.CategoryFor(unit);
                    if (SolidWorldPropColliders.IsVisualOnlyCategory(cat) && CountSolid(unit) > 0)
                        report.Add(sp + ": " + unit.name + " (" + cat + ") tem collider");
                    if (SolidWorldPropColliders.IsSolidCategory(cat))
                    {
                        solidUnits++;
                        if (CountSolid(unit) > 0) solidWithCol++;
                    }
                }
                if (solidUnits > 0)
                    Assert.GreaterOrEqual(solidWithCol, solidUnits * 9 / 10, sp + ": props sólidos sem collider " + (solidUnits - solidWithCol) + "/" + solidUnits);
            }
            Assert.IsEmpty(report, string.Join("\n", report));
        }
#endif

        private static int CountSolid(GameObject go)
        {
            int n = 0;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) if (c != null && c.enabled && !c.isTrigger) n++;
            return n;
        }
    }
}
