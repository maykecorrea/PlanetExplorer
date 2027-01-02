using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.FerrumIX;
using PlanetDiscover.Presentation.MiragemDeVidro;
using PlanetDiscover.Presentation.NoZero;
using PlanetDiscover.Presentation.SelvaVyr;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class EndlessHorizonAndGroundCarpetPresentationTests
    {
        private readonly List<GameObject> _created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _created.Count; i++)
            {
                if (_created[i] != null) Object.DestroyImmediate(_created[i]);
            }
            _created.Clear();
        }

        [Test]
        public void EndlessHorizonVistaController_BuildsFullVistaAndTogglesVisibilityForUnderground()
        {
            var host = new GameObject("TestVistaHost");
            _created.Add(host);

            var vista = EndlessHorizonVistaController.Attach(
                host.transform,
                EndlessHorizonBiome.Phase2_VaelMoraEmeraldValley,
                new Vector3(250f, 0f, 250f),
                applySkybox: false,
                addSkyFillLight: true);

            Assert.NotNull(vista);
            Assert.AreEqual(4, vista.SilhouetteLayerCount);
            Assert.AreEqual(3, vista.MistBandCount);
            Assert.IsTrue(vista.IsVistaVisible);

            vista.SetVistaVisible(false);
            Assert.IsFalse(vista.IsVistaVisible);
            foreach (var r in vista.GetComponentsInChildren<Renderer>(true))
                Assert.IsFalse(r.enabled, "Todos os renderers do horizonte externo devem desligar em cavernas/abismos");

            vista.SetVistaVisible(true);
            Assert.IsTrue(vista.IsVistaVisible);
        }

        [Test]
        public void ProceduralFoliageCarpetController_GeneratesSculptedMultiBladeGrassFernsRocksAndPebbles()
        {
            var pal = GroundFoliageAndRockRules.GetPalette(GroundCarpetBiome.VaelMoraEmerald);
            var grass = ProceduralFoliageCarpetController.BuildLushGrassTuftMesh(pal);
            var fern = ProceduralFoliageCarpetController.BuildWildFernPlantMesh(pal);
            var rock = ProceduralFoliageCarpetController.BuildSculptedGroundRockMesh(pal);
            var pebble = ProceduralFoliageCarpetController.BuildShorePebbleClusterMesh(pal);

            try
            {
                // 18 lâminas curvas × 7 vértices = 126 vértices por tufo!
                Assert.GreaterOrEqual(grass.vertexCount, 120);
                Assert.Greater(fern.vertexCount, 50);
                Assert.Greater(rock.vertexCount, 20);
                Assert.Greater(pebble.vertexCount, 80);

                // Rocha deve ser 100% rígida (alpha == 0) para nunca balançar no vento
                foreach (var c in rock.colors)
                    Assert.AreEqual(0f, c.a, 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(grass);
                Object.DestroyImmediate(fern);
                Object.DestroyImmediate(rock);
                Object.DestroyImmediate(pebble);
            }

            var host = new GameObject("TestCarpetHost");
            _created.Add(host);
            var carpet = ProceduralFoliageCarpetController.AttachAndPopulate(
                host.transform,
                GroundCarpetBiome.VaelMoraEmerald,
                new Bounds(Vector3.zero, new Vector3(60f, 10f, 60f)),
                (x, z) => Mathf.Sin(x * 0.05f) * 0.4f,
                isExcluded: (x, z) => x * x + z * z < 16f,
                maxTotalInstances: 1500);

            Assert.NotNull(carpet);
            Assert.Greater(carpet.TotalGrassInstances, 50);
            Assert.Greater(carpet.TotalRockInstances + carpet.TotalPebbleInstances, 15);
            Assert.Greater(carpet.ChunkCount, 0);
        }

        [Test]
        public void WeatheredTimberWalkwayBuilder_BuildsIndividualPlanksRailingsAndSoftSoilTransitions()
        {
            var host = new GameObject("TestWalkwayHost");
            _created.Add(host);

            var built = WeatheredTimberWalkwayBuilder.BuildBoardwalk(
                host.transform,
                "Test_RusticBoardwalk",
                new Vector3(0f, 0f, 0f),
                new Vector3(0f, 0f, 10f),
                widthMeters: 3.6f,
                GroundCarpetBiome.VaelMoraEmerald,
                (x, z) => 0f,
                addLowRailings: true,
                addEndAprons: true,
                addSideAprons: true,
                addWalkableCollider: true);

            Assert.NotNull(built.Root);
            Assert.GreaterOrEqual(built.PlankCount, 20, "Passarela de 10m deve ter tábuas individuais rústicas");
            Assert.Greater(built.SeamDetailCount, 6, "Deve posicionar tufos de grama e seixos na junção madeira-terra");
            Assert.NotNull(built.Root.transform.Find("Timber_Planks"));
            Assert.NotNull(built.Root.transform.Find("Timber_RusticRailings"));

            Assert.AreEqual(2, built.RailingColliderCount, "Passarela com corrimãos deve criar 2 colisores laterais sólidos.");
            var leftRail = built.Root.transform.Find("Test_RusticBoardwalk_RailingCollider_L");
            var rightRail = built.Root.transform.Find("Test_RusticBoardwalk_RailingCollider_R");
            Assert.NotNull(leftRail);
            Assert.NotNull(rightRail);

            var railTransforms = new[] { leftRail, rightRail };
            foreach (var railTransform in railTransforms)
            {
                var railCol = railTransform.GetComponent<BoxCollider>();
                Assert.NotNull(railCol, $"{railTransform.name} deve possuir BoxCollider sólido.");
                Assert.IsFalse(railCol.isTrigger, $"{railTransform.name} não pode ser trigger.");
                Assert.IsFalse(
                    CharacterCollisionSweep.IsRealWalkableRampOrStairCollider(railCol),
                    "Corrimão deve bloquear como obstáculo sólido, nunca ser piso pisável.");
            }
        }

        [Test]
        public void BoardwalkRailingsUnderZA_HorizonteAAA_StillBlockStandingAndAreNotWalkableGround()
        {
            var horizonRoot = new GameObject("ZA_HorizonteAAA");
            _created.Add(horizonRoot);
            var walkwaysRoot = new GameObject("ZA_TimberWalkways_AAA");
            walkwaysRoot.transform.SetParent(horizonRoot.transform, false);

            var built = WeatheredTimberWalkwayBuilder.BuildBoardwalk(
                walkwaysRoot.transform,
                "KD_Boardwalk_ExpeditionTrail",
                new Vector3(0f, 0f, 0f),
                new Vector3(0f, 0f, 10f),
                widthMeters: 3.4f,
                GroundCarpetBiome.KharDunSteppe,
                (x, z) => 0f,
                addLowRailings: true,
                addEndAprons: true,
                addSideAprons: true,
                addWalkableCollider: true,
                deckElevationAboveGround: 0.045f,
                addRailingColliders: true);

            Physics.SyncTransforms();

            float deckY = built.Root.transform.position.y;
            var floor = built.Root.transform.Find("KD_Boardwalk_ExpeditionTrail_Floor");
            Assert.NotNull(floor);
            var floorCol = floor.GetComponent<BoxCollider>();
            Assert.NotNull(floorCol);
            Assert.IsTrue(
                SolidWorldPropColliders.IsWalkableGroundCollider(floorCol),
                "O piso da passarela sob ZA_HorizonteAAA deve continuar sendo piso caminhável.");
            Assert.IsFalse(
                CharacterCollisionSweep.ColliderBlocksStanding(floorCol, deckY, 0.55f),
                "O piso da passarela não pode bloquear o personagem.");

            var railTransforms = new[]
            {
                built.Root.transform.Find("KD_Boardwalk_ExpeditionTrail_RailingCollider_L"),
                built.Root.transform.Find("KD_Boardwalk_ExpeditionTrail_RailingCollider_R")
            };
            foreach (var railTransform in railTransforms)
            {
                Assert.NotNull(railTransform);
                var railCol = railTransform.GetComponent<BoxCollider>();
                Assert.NotNull(railCol);
                Assert.IsFalse(
                    SolidWorldPropColliders.IsWalkableGroundCollider(railCol),
                    $"{railTransform.name} sob ZA_HorizonteAAA nunca deve ser classificado como piso.");
                Assert.IsFalse(
                    CharacterCollisionSweep.IsRealWalkableRampOrStairCollider(railCol),
                    $"{railTransform.name} sob ZA_HorizonteAAA nunca deve ser classificado como rampa/escada caminhável.");
                Assert.IsTrue(
                    CharacterCollisionSweep.ColliderBlocksStanding(railCol, deckY, 0.55f),
                    $"{railTransform.name} sob ZA_HorizonteAAA deve bloquear o personagem em pé.");
            }
        }

        [Test]
        public void VaelMoraTerrainEdge_SlopesOpenlyIntoLakeInsteadOf10mBoxWall()
        {
            float borderY = VaelMoraWorldBuilder.TerrainHeight(-499f, 500f);
            Assert.Less(borderY, 0.2f, "Borda oeste de Vael-Mora não pode mais ter paredão de 10m fechando a visão");
            float northBorderY = VaelMoraWorldBuilder.TerrainHeight(500f, 1499f);
            Assert.Less(northBorderY, 0.2f, "Borda norte de Vael-Mora deve abrir para o horizonte sem fim");
        }

        [Test]
        public void Phases3To6WorldBuilders_WireEndlessHorizonAndGroundFoliageCarpet()
        {
            var host = new GameObject("TestPhases3To6Host");
            _created.Add(host);

            var f3 = new FerrumIXWorldBuilder().Build(host.transform);
            Assert.NotNull(f3.HorizonVista);
            Assert.NotNull(f3.FoliageCarpet);
            Assert.AreEqual(EndlessHorizonBiome.Phase3_FerrumIXVolcanicHorizon, f3.HorizonVista.Biome);
            Assert.Greater(f3.FoliageCarpet.TotalInstances, 200);

            var f4 = new NoZeroWorldBuilder().Build(host.transform);
            Assert.NotNull(f4.HorizonVista);
            Assert.NotNull(f4.FoliageCarpet);
            Assert.AreEqual(EndlessHorizonBiome.Phase4_NoZeroChronoHorizon, f4.HorizonVista.Biome);

            var f5 = new MiragemWorldBuilder().Build(host.transform);
            Assert.NotNull(f5.HorizonVista);
            Assert.NotNull(f5.FoliageCarpet);
            Assert.AreEqual(EndlessHorizonBiome.Phase5_MiragemMirrorHorizon, f5.HorizonVista.Biome);

            var f6 = new SelvaVyrWorldBuilder().Build(host.transform);
            Assert.NotNull(f6.HorizonVista);
            Assert.NotNull(f6.FoliageCarpet);
            Assert.AreEqual(EndlessHorizonBiome.Phase6_SelvaVyrCanopyHorizon, f6.HorizonVista.Biome);
        }
    }
}
