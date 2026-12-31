using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.SquadBattle;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Validação EditMode AAA de Terra Nova (M4b / F15):
    /// - Carregamento, materiais válidos e bounds &lt; 24m de todos os 30 modelos em Resources/Models/TerraNova/*.
    /// - Hierarquia articulada de tn_collector_rig e DynamicBioCore em tn_ore_crystal_node.
    /// - Laje tn_rts_lane_tile nivelada em Y &lt;= 0.01m para não ocluir anéis/névoa.
    /// - PlanetSurfaceRenderer.Rebuild com GroundTile_*, ponte AAA, TerraNovaBuildingInteractable e InteractableVisualGuard 0 erros.
    /// - BaseBuildModeController ciclo Open/Select/Rotate/UpdateGhost/Close sem vazamento de raízes.
    /// - SquadVisualKit.BuildBuildingVisual para os 9 prédios Arcondes usando modelos AAA sem primitivas.
    /// </summary>
    public class TerraNovaAaaTerrainAndVisualGuardTests
    {
        private static readonly string[] All30Models =
        {
            "Models/TerraNova/tn_tile_grass",
            "Models/TerraNova/tn_tile_soil",
            "Models/TerraNova/tn_tile_sand",
            "Models/TerraNova/tn_tile_rock",
            "Models/TerraNova/tn_tile_water",
            "Models/TerraNova/tn_tile_mineral",
            "Models/TerraNova/tn_tile_lava",
            "Models/TerraNova/tn_colonial_bridge",
            "Models/TerraNova/tn_base_pad",
            "Models/TerraNova/tn_collector_rig",
            "Models/TerraNova/tn_magnetic_ore_pod",
            "Models/TerraNova/tn_ore_crystal_node",
            "Models/TerraNova/tn_colony_beacon",
            "Models/TerraNova/tn_whitebox_structure",
            "Models/TerraNova/tn_build_ghost_holo",
            "Models/TerraNova/tn_arena_plateau_round",
            "Models/TerraNova/tn_arena_ramp",
            "Models/TerraNova/tn_arena_border_pylon",
            "Models/TerraNova/tn_tile_highlight_frame",
            "Models/TerraNova/tn_rts_lane_tile",
            "Models/TerraNova/tn_rts_nexus_core",
            "Models/TerraNova/tn_rts_turret_pylon",
            "Models/TerraNova/tn_rts_archon_bastion",
            "Models/TerraNova/tn_rts_faction_plinth",
            "Models/TerraNova/tn_rts_command_marker",
            "Models/TerraNova/tn_rts_cliff_ridge",
            "Models/TerraNova/tn_rts_boulder_cluster",
            "Models/TerraNova/tn_rts_energy_bolt",
            "Models/TerraNova/tn_rts_ascension_pillar",
            "Models/TerraNova/tn_rts_unit_chassis"
        };

        [Test]
        public void All30TerraNovaPrefabsLoadWithValidMeshesMaterialsAndBoundsUnder24m()
        {
            for (int i = 0; i < All30Models.Length; i++)
            {
                string resPath = All30Models[i];
                var prefab = Resources.Load<GameObject>(resPath);
                Assert.IsNotNull(prefab, "Prefab Resources.Load falhou: " + resPath);

                var inst = Object.Instantiate(prefab);
                try
                {
                    var filters = inst.GetComponentsInChildren<MeshFilter>(true);
                    var renderers = inst.GetComponentsInChildren<MeshRenderer>(true);
                    Assert.GreaterOrEqual(filters.Length, 1, "Sem MeshFilter: " + resPath);
                    Assert.GreaterOrEqual(renderers.Length, 1, "Sem MeshRenderer: " + resPath);

                    bool hasMesh = false;
                    Bounds total = default;
                    bool hasBounds = false;
                    for (int r = 0; r < renderers.Length; r++)
                    {
                        var mr = renderers[r];
                        var mf = mr.GetComponent<MeshFilter>();
                        if (mf != null && mf.sharedMesh != null && mf.sharedMesh.vertexCount > 0)
                            hasMesh = true;
                        var mats = mr.sharedMaterials;
                        Assert.IsNotNull(mats, "sharedMaterials nulo em " + resPath);
                        Assert.GreaterOrEqual(mats.Length, 1, "Sem material em " + resPath);
                        for (int m = 0; m < mats.Length; m++)
                        {
                            Assert.IsNotNull(mats[m], "Slot de material nulo em " + resPath);
                            Assert.IsFalse(InteractableVisualGuard.IsErrorShader(mats[m].shader), "Shader de erro em " + resPath);
                        }
                        if (!hasBounds) { total = mr.bounds; hasBounds = true; }
                        else total.Encapsulate(mr.bounds);
                    }
                    Assert.IsTrue(hasMesh, "Nenhuma malha com vértices em " + resPath);
                    Assert.IsTrue(hasBounds, "Bounds inválidos em " + resPath);
                    Assert.Less(total.size.x, 24.0f, "Largura X >= 24m em " + resPath);
                    Assert.Less(total.size.y, 24.0f, "Altura Y >= 24m em " + resPath);
                    Assert.Less(total.size.z, 24.0f, "Profundidade Z >= 24m em " + resPath);
                }
                finally
                {
                    Object.DestroyImmediate(inst);
                }
            }
        }

        [Test]
        public void CollectorRigAndOreNodeExposeRequiredHierarchyNodes_AndLaneTileIsFlushAtZero()
        {
            var collectorPrefab = Resources.Load<GameObject>("Models/TerraNova/tn_collector_rig");
            Assert.IsNotNull(collectorPrefab);
            var colInst = Object.Instantiate(collectorPrefab);
            try
            {
                string[] required =
                {
                    "Collector_ChassisRoot", "Collector_DynamicMagneticSphere",
                    "Collector_Leg_FL_Hip", "Collector_Leg_FL_Knee",
                    "Collector_Leg_FR_Hip", "Collector_Leg_FR_Knee",
                    "Collector_Leg_RL_Hip", "Collector_Leg_RL_Knee",
                    "Collector_Leg_RR_Hip", "Collector_Leg_RR_Knee"
                };
                var allTransforms = colInst.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < required.Length; i++)
                {
                    bool found = false;
                    for (int t = 0; t < allTransforms.Length; t++)
                    {
                        if (allTransforms[t].name.IndexOf(required[i], System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            found = true;
                            break;
                        }
                    }
                    Assert.IsTrue(found, "Nó articulado ausente em tn_collector_rig: " + required[i]);
                }
            }
            finally
            {
                Object.DestroyImmediate(colInst);
            }

            var orePrefab = Resources.Load<GameObject>("Models/TerraNova/tn_ore_crystal_node");
            Assert.IsNotNull(orePrefab);
            var oreInst = Object.Instantiate(orePrefab);
            try
            {
                Transform bioCore = null;
                foreach (var tr in oreInst.GetComponentsInChildren<Transform>(true))
                {
                    if (tr.name.IndexOf("DynamicBioCore", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        bioCore = tr;
                        break;
                    }
                }
                Assert.IsNotNull(bioCore, "tn_ore_crystal_node deve conter filho DynamicBioCore.");
                Assert.Less(Quaternion.Angle(bioCore.localRotation, Quaternion.identity), 1.0f,
                    "DynamicBioCore deve estar em espaço Y-up com localRotation identidade para girar verticalmente em torno de +Y.");
            }
            finally
            {
                Object.DestroyImmediate(oreInst);
            }

            var lanePrefab = Resources.Load<GameObject>("Models/TerraNova/tn_rts_lane_tile");
            Assert.IsNotNull(lanePrefab);
            var laneInst = Object.Instantiate(lanePrefab);
            try
            {
                var r = laneInst.GetComponentInChildren<MeshRenderer>(true);
                Assert.IsNotNull(r);
                Assert.LessOrEqual(r.bounds.max.y, 0.01f, "tn_rts_lane_tile deve ter topo nivelado em Y <= 0.00m.");
            }
            finally
            {
                Object.DestroyImmediate(laneInst);
            }
        }

        [Test]
        public void PlanetSurfaceRenderer_BuildsGroundTilesBridgeAndInteractableBuildingsPassingVisualGuard()
        {
            var host = new GameObject("TerraNovaSurfaceTestHost");
            try
            {
                var renderer = host.AddComponent<PlanetSurfaceRenderer>();
                var art = new PixelArtGenerator();
                renderer.Initialize(art);

                var session = new GameSession(9401);
                Assert.IsTrue(session.ConfigureNewGameHero("Kael", false).Ok, "ConfigureNewGameHero deve suceder.");
                Assert.IsTrue(session.LandOnTerraNovaFromOrbit().Ok, "LandOnTerraNovaFromOrbit deve suceder.");
                Assert.IsTrue(session.PlanetConquest.MarkGroundConquestBattleWon(session.ActivePlanet, out _), "Vitoria na Batalha de Conquista deve liberar o pouso.");
                Assert.IsTrue(session.CompleteMothershipLandingConquest(9, -2).Ok, "Conquista/fundacao da base Terra Nova deve suceder.");
                var grid = session.ActiveGrid;
                Assert.IsNotNull(grid, "ActiveGrid deve existir apos conquista de Terra Nova.");
                Assert.IsTrue(grid.PlaceStructure("bridge", 0, 2, 1, 1, solid: false), "Colocacao da ponte colonial em (0, 2) deve suceder.");

                renderer.Rebuild(session, new TileCoord(0, 0), new TileCoord(0, 0), null, null, null);

                var terrainRoot = host.transform.Find("TerrainRoot");
                Assert.IsNotNull(terrainRoot);
                var groundTile = terrainRoot.Find("GroundTile_0_0");
                Assert.IsNotNull(groundTile, "Tile deve usar prefixo GroundTile_{x}_{z}.");
                Assert.IsNotNull(groundTile.GetComponent<BoxCollider>());
                Assert.IsNotNull(groundTile.GetComponent<TileColliderTag>());
                var groundRenderer = groundTile.GetComponent<Renderer>();
                Assert.IsNotNull(groundRenderer, "GroundTile_0_0 deve possuir Renderer.");
                Assert.IsTrue(InteractableVisualGuard.IsGroundLike(groundRenderer), "GroundTile_0_0 deve ser reconhecido como terreno pelo InteractableVisualGuard.");

                var entitiesRoot = host.transform.Find("EntitiesRoot");
                Assert.IsNotNull(entitiesRoot);
                var bridge = entitiesRoot.Find("Bridge_0_2");
                Assert.IsNotNull(bridge, "Ponte colonial AAA deve ser instanciada em Bridge_0_2.");

                var interactables = entitiesRoot.GetComponentsInChildren<TerraNovaBuildingInteractable>(true);
                Assert.GreaterOrEqual(interactables.Length, 1, "Prédios da base devem receber TerraNovaBuildingInteractable.");

                var problems = InteractableVisualGuard.AuditScene(host.scene);
                Assert.AreEqual(0, problems.Count, "InteractableVisualGuard encontrou problemas: " + string.Join("; ", problems));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void BaseBuildModeController_LifecycleAndGhostCleanupLeaveZeroOrphans()
        {
            var host = new GameObject("BaseBuildControllerTestHost");
            try
            {
                var session = new GameSession(9402);
                Assert.IsTrue(session.ConfigureNewGameHero("Kael", false).Ok, "ConfigureNewGameHero deve suceder.");
                Assert.IsTrue(session.LandOnTerraNovaFromOrbit().Ok, "LandOnTerraNovaFromOrbit deve suceder.");
                Assert.IsTrue(session.PlanetConquest.MarkGroundConquestBattleWon(session.ActivePlanet, out _), "Vitoria na Batalha de Conquista deve liberar o pouso.");
                Assert.IsTrue(session.CompleteMothershipLandingConquest(9, -2).Ok, "Conquista/fundacao da base Terra Nova deve suceder.");

                var ctrl = host.AddComponent<BaseBuildModeController>();
                ctrl.Initialize(session, null, null, null);
                ctrl.Open();
                Assert.IsTrue(ctrl.IsOpen);

                var palette = BaseBuildingCatalog.Palette();
                ctrl.Select(palette[0].Id);
                Assert.IsNotNull(ctrl.Selected);

                var eval = ctrl.UpdateGhostAtTile(2, 2);
                Assert.IsNotNull(eval);
                ctrl.Rotate();
                Assert.AreEqual(1, ctrl.RotationQuarterTurns);
                ctrl.Close();
                Assert.IsFalse(ctrl.IsOpen);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }

            Assert.IsNull(GameObject.Find("BaseBuildGhostRoot"), "OnDestroy deve limpar BaseBuildGhostRoot sem vazamentos.");
        }

        [Test]
        public void SquadVisualKit_BuildsAllNineArchonBuildingsWithValidRenderers()
        {
            string[] ids =
            {
                SquadCatalog.VoidMain, SquadCatalog.VoidBarracks, SquadCatalog.VoidForge,
                SquadCatalog.VoidSanctum, SquadCatalog.VoidSupply, SquadCatalog.VoidTower,
                SquadConquestCatalog.VoidMonsterPit, SquadConquestCatalog.VoidShipyard, SquadConquestCatalog.VoidMineExtractor
            };

            var root = new GameObject("ArchonBuildingsAuditHost");
            try
            {
                for (int i = 0; i < ids.Length; i++)
                {
                    var def = SquadCatalog.Building(ids[i]);
                    Assert.IsNotNull(def);
                    var vis = SquadVisualKit.BuildBuildingVisual(def, root.transform);
                    Assert.IsNotNull(vis);
                    var renderers = vis.GetComponentsInChildren<MeshRenderer>(true);
                    Assert.GreaterOrEqual(renderers.Length, 1, "Sem MeshRenderer em " + ids[i]);
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MothershipController_PreservesBoundHqAndMineAcrossRebuildAndPlanetSwitch_AndAbortsConquest()
        {
            var host = new GameObject("TerraNovaMothershipBindingTestHost");
            try
            {
                var renderer = host.AddComponent<PlanetSurfaceRenderer>();
                var art = new PixelArtGenerator();
                renderer.Initialize(art);

                var session = new GameSession(9403);
                Assert.IsTrue(session.ConfigureNewGameHero("Kael", false).Ok, "ConfigureNewGameHero deve suceder.");
                Assert.IsTrue(session.LandOnTerraNovaFromOrbit().Ok, "LandOnTerraNovaFromOrbit deve suceder.");
                Assert.IsTrue(session.PlanetConquest.MarkGroundConquestBattleWon(session.ActivePlanet, out _), "Vitoria na Batalha de Conquista deve liberar o pouso.");
                Assert.IsTrue(session.CompleteMothershipLandingConquest(2, -4).Ok, "Pouso da Nave-Mae deve suceder.");

                var grid = session.ActiveGrid;
                Assert.IsNotNull(grid, "ActiveGrid deve existir apos conquista de Terra Nova.");

                bool foundHq = false;
                int hqOriginX = 0;
                int hqOriginZ = 0;
                int hqWidth = 2;
                int hqHeight = 2;
                for (int z = -15; z <= 15 && !foundHq; z++)
                {
                    for (int x = -15; x <= 15; x++)
                    {
                        var st = grid.PeekTile(x, z).Structure;
                        if (st != null && st.Kind == StructureKind.Anchor && st.BuildingId == BaseBuildingCatalog.HeadquartersId)
                        {
                            hqOriginX = st.OriginX;
                            hqOriginZ = st.OriginZ;
                            hqWidth = st.Width;
                            hqHeight = st.Height;
                            foundHq = true;
                            break;
                        }
                    }
                }
                Assert.IsTrue(foundHq, "base_hub deve existir no ActiveGrid dentro do ViewRadius.");
                Assert.IsFalse(hqOriginX == 9 && hqOriginZ == -2, "base_hub deve estar fora do fallback padrao (9, -2) para validar preservacao de vinculo.");

                Assert.IsTrue(grid.PlaceStructure("planetary_mine", -4, 3, 2, 2, solid: true),
                    "Colocacao de planetary_mine em (-4, 3) deve suceder.");

                string terraNovaId = session.ActivePlanet.PlanetId;
                var ms = renderer.MothershipController;
                Assert.IsNotNull(ms, "PlanetSurfaceRenderer deve inicializar MothershipController.");
                ms.ConfigureConquestMode(planetAlreadyConquered: true);

                // 1) Carga inicial: Rebuild prepara o planeta ANTES do loop de estruturas e preserva HQ/Mina apos UpdateLive
                renderer.Rebuild(session, new TileCoord(0, 0), new TileCoord(0, 0), null, null, null);

                float expectedHqY = renderer.GetWorldSurfaceY(grid, hqOriginX, hqOriginZ);
                Vector3 expectedHqPos = PlanetSurfaceRenderer.TileToWorldPos(
                    hqOriginX + (hqWidth - 1) * 0.5f,
                    hqOriginZ + (hqHeight - 1) * 0.5f,
                    expectedHqY);
                float expectedMineY = renderer.GetWorldSurfaceY(grid, -4, 3);
                Vector3 expectedMinePos = PlanetSurfaceRenderer.TileToWorldPos(-3.5f, 3.5f, expectedMineY);
                float expectedNaturalCrystalY = renderer.GetWorldSurfaceY(grid, -11, 9);
                Vector3 expectedNaturalCrystalPos = PlanetSurfaceRenderer.TileToWorldPos(-11f, 9f, expectedNaturalCrystalY);

                Assert.AreEqual(terraNovaId, ms.BoundPlanetId, "BoundPlanetId deve corresponder a Terra Nova.");
                Assert.IsNotNull(ms.BoundGridBaseHub, "BoundGridBaseHub deve permanecer vinculado apos Rebuild inicial.");
                Assert.IsTrue(ms.HasMineWorldPos, "HasMineWorldPos deve permanecer true apos Rebuild inicial.");
                Assert.IsFalse(ms.IsNaturalCrystalNodeActive, "Jazida natural deve ficar inativa quando planetary_mine esta construida.");
                Assert.Less(Vector3.Distance(ms.CentralHqWorldPos, expectedHqPos), 0.05f,
                    "CentralHqWorldPos deve preservar o HQ real e nao regredir para o fallback (9.5, -1.5).");
                Assert.Less(Vector3.Distance(ms.MineWorldPos, expectedMinePos), 0.05f,
                    "MineWorldPos deve preservar planetary_mine real em (-4, 3) e nao regredir para (-11, 9).");
                Assert.Less(Vector3.Distance(ms.NaturalCrystalWorldPos, expectedNaturalCrystalPos), 0.05f,
                    "NaturalCrystalWorldPos deve permanecer fixo fora da FarmZone em (-11, 9), nunca em (-4, 3).");
                Assert.Greater(Vector3.Distance(ms.NaturalCrystalWorldPos, expectedMinePos), 5.0f,
                    "NaturalCrystalWorldPos nao pode coincidir com o lote da planetary_mine dentro da FarmZone.");

                // 2) Troca de planeta durante DescendingTouchdown ou SmokeLightningMetamorphosis deve abortar sem disparar callback no planeta errado
                bool firedOnWrongPlanet = false;
                ms.OnLandingMetamorphosisCompleted += _ => firedOnWrongPlanet = true;

                ms.BeginPlanetaryConquestHover(expectedHqPos);
                ms.ConfirmLandingAtSelectedLocation(expectedHqPos);
                Assert.AreEqual(MothershipConquestStage.DescendingTouchdown, ms.CurrentStage,
                    "Stage deve estar em DescendingTouchdown antes da troca de planeta.");

                ms.PrepareForPlanet("planet_other_test");
                Assert.AreEqual("planet_other_test", ms.BoundPlanetId);
                Assert.AreEqual(MothershipConquestStage.LandedHeadquartersActive, ms.CurrentStage,
                    "PrepareForPlanet deve abortar DescendingTouchdown de forma limpa.");
                Assert.AreEqual(0f, ms.FlightModelAlpha, 0.001f);
                Assert.AreEqual(0f, ms.SmokeAndLightningIntensity, 0.001f);
                Assert.IsFalse(ms.HasMineWorldPos, "Troca de planeta deve limpar vinculacao de mina anterior.");
                Assert.IsNull(ms.BoundGridBaseHub, "Troca de planeta deve limpar vinculacao do HQ anterior.");

                ms.StepConquest(MothershipLandingAndGravityCollectorController.DescentDuration + 0.2f);
                ms.StepConquest(MothershipLandingAndGravityCollectorController.MetamorphosisFadeDuration + 0.2f);
                Assert.IsFalse(firedOnWrongPlanet, "StepConquest nao pode disparar OnLandingMetamorphosisCompleted apos abortar troca de planeta.");

                // Tambem valida aborto durante SmokeLightningMetamorphosis
                ms.BeginPlanetaryConquestHover(expectedHqPos);
                ms.ConfirmLandingAtSelectedLocation(expectedHqPos);
                ms.StepConquest(MothershipLandingAndGravityCollectorController.DescentDuration + 0.05f);
                Assert.AreEqual(MothershipConquestStage.SmokeLightningMetamorphosis, ms.CurrentStage,
                    "Stage deve avancar para SmokeLightningMetamorphosis apos DescentDuration.");
                ms.PrepareForPlanet("planet_third_test");
                Assert.AreEqual(MothershipConquestStage.LandedHeadquartersActive, ms.CurrentStage,
                    "PrepareForPlanet deve abortar SmokeLightningMetamorphosis de forma limpa.");
                Assert.AreEqual(0f, ms.SmokeAndLightningIntensity, 0.001f);
                ms.StepConquest(MothershipLandingAndGravityCollectorController.MetamorphosisFadeDuration + 0.2f);
                Assert.IsFalse(firedOnWrongPlanet, "StepConquest nao pode disparar callback apos abortar SmokeLightningMetamorphosis.");

                // 3) Retorno para Terra Nova: PrepareForPlanet + Rebuild restauram HQ e Mina reais intactos
                ms.ConfigureConquestMode(planetAlreadyConquered: true);
                renderer.Rebuild(session, new TileCoord(0, 0), new TileCoord(0, 0), null, null, null);

                Assert.AreEqual(terraNovaId, ms.BoundPlanetId);
                Assert.IsNotNull(ms.BoundGridBaseHub, "BoundGridBaseHub deve ser restaurado ao retornar para Terra Nova.");
                Assert.IsTrue(ms.HasMineWorldPos, "HasMineWorldPos deve ser restaurado ao retornar para Terra Nova.");
                Assert.IsFalse(ms.IsNaturalCrystalNodeActive, "Jazida natural deve permanecer inativa apos retornar para Terra Nova.");
                Assert.Less(Vector3.Distance(ms.CentralHqWorldPos, expectedHqPos), 0.05f,
                    "CentralHqWorldPos deve ser restaurado apos retorno de outro planeta.");
                Assert.Less(Vector3.Distance(ms.MineWorldPos, expectedMinePos), 0.05f,
                    "MineWorldPos deve ser restaurado apos retorno de outro planeta.");

                // 4) REPRO-1F: Troca para Capitulo 01 Khar-Dun durante DescendingTouchdown e SmokeLightningMetamorphosis
                //    deve abortar conquista tanto via Rebuild quanto via UpdateLive direto, sem disparar callbacks!
                ms.BeginPlanetaryConquestHover(expectedHqPos);
                ms.ConfirmLandingAtSelectedLocation(expectedHqPos);
                Assert.AreEqual(MothershipConquestStage.DescendingTouchdown, ms.CurrentStage);

                Assert.IsTrue(session.StartChapter01KharDunCampaign().Ok, "StartChapter01KharDunCampaign deve suceder.");
                Assert.IsTrue(session.IsInChapter01KharDun, "Session deve reportar IsInChapter01KharDun == true.");
                renderer.Rebuild(session, new TileCoord(0, 0), new TileCoord(0, 0), null, null, null);
                Assert.AreEqual(PlanetDiscover.Core.Cosmos.PlanetConquestManager.Chapter01OriginPlanetId, ms.BoundPlanetId,
                    "Rebuild no Capitulo 01 deve transicionar BoundPlanetId para planet_khardun.");
                Assert.AreEqual(MothershipConquestStage.LandedHeadquartersActive, ms.CurrentStage,
                    "Entrada no Capitulo 01 via Rebuild deve abortar DescendingTouchdown.");
                Assert.AreEqual(0f, ms.FlightModelAlpha, 0.001f);
                Assert.AreEqual(0f, ms.SmokeAndLightningIntensity, 0.001f);
                ms.UpdateLive(session, renderer, 5.0f);
                Assert.AreEqual(MothershipConquestStage.LandedHeadquartersActive, ms.CurrentStage,
                    "UpdateLive durante Capitulo 01 deve manter conquista abortada.");
                Assert.IsFalse(firedOnWrongPlanet, "UpdateLive durante Capitulo 01 nao pode disparar callback.");

                session.ExitChapter01KharDunCampaign();
                ms.ConfigureConquestMode(planetAlreadyConquered: true);
                renderer.Rebuild(session, new TileCoord(0, 0), new TileCoord(0, 0), null, null, null);
                ms.StepConquest(5.0f);
                Assert.IsFalse(firedOnWrongPlanet, "Retorno do Capitulo 01 para Terra Nova nao pode disparar callback obsoleto.");

                // Tambem valida UpdateLive direto durante SmokeLightningMetamorphosis (sem Rebuild previo)
                ms.BeginPlanetaryConquestHover(expectedHqPos);
                ms.ConfirmLandingAtSelectedLocation(expectedHqPos);
                ms.StepConquest(MothershipLandingAndGravityCollectorController.DescentDuration + 0.05f);
                Assert.AreEqual(MothershipConquestStage.SmokeLightningMetamorphosis, ms.CurrentStage);

                Assert.IsTrue(session.StartChapter01KharDunCampaign().Ok, "Segunda entrada no Capitulo 01 deve suceder.");
                ms.UpdateLive(session, renderer, MothershipLandingAndGravityCollectorController.MetamorphosisFadeDuration + 1.0f);
                Assert.AreEqual(PlanetDiscover.Core.Cosmos.PlanetConquestManager.Chapter01OriginPlanetId, ms.BoundPlanetId,
                    "UpdateLive direto no Capitulo 01 deve vincular BoundPlanetId a planet_khardun.");
                Assert.AreEqual(MothershipConquestStage.LandedHeadquartersActive, ms.CurrentStage,
                    "UpdateLive direto no Capitulo 01 deve abortar SmokeLightningMetamorphosis imediatamente.");
                Assert.IsFalse(firedOnWrongPlanet, "UpdateLive direto no Capitulo 01 nunca pode disparar callback.");

                session.ExitChapter01KharDunCampaign();
                ms.ConfigureConquestMode(planetAlreadyConquered: true);
                renderer.Rebuild(session, new TileCoord(0, 0), new TileCoord(0, 0), null, null, null);
                ms.StepConquest(5.0f);
                Assert.IsFalse(firedOnWrongPlanet, "Retorno do Capitulo 01 apos UpdateLive direto nao pode disparar callback obsoleto.");

                // 5) REPRO-1H: ClearDynamicBuildingBindings (demolicao/saida de alcance da planetary_mine) restaura
                //    MineWorldPos para NaturalCrystalWorldPos (-11, 9) e reativa a jazida natural fora da FarmZone!
                Assert.IsTrue(ms.HasMineWorldPos, "planetary_mine deve estar vinculada antes de ClearDynamicBuildingBindings.");
                Assert.IsFalse(ms.IsNaturalCrystalNodeActive, "Jazida natural deve estar inativa enquanto planetary_mine existe.");
                ms.ClearDynamicBuildingBindings();
                Assert.IsFalse(ms.HasMineWorldPos, "ClearDynamicBuildingBindings deve limpar HasMineWorldPos.");
                Assert.IsTrue(ms.IsNaturalCrystalNodeActive, "ClearDynamicBuildingBindings deve reativar a jazida natural.");
                Assert.Less(Vector3.Distance(ms.NaturalCrystalWorldPos, expectedNaturalCrystalPos), 0.05f,
                    "NaturalCrystalWorldPos deve permanecer fixo em (-11, 9) fora da FarmZone.");
                Assert.Less(Vector3.Distance(ms.MineWorldPos, ms.NaturalCrystalWorldPos), 0.05f,
                    "MineWorldPos deve restaurar exatamente para NaturalCrystalWorldPos (-11, 9) apos limpar planetary_mine.");
                var natCrystalTransform = host.transform.Find("MothershipAndCollectorsRoot/Blender_ResourceSource_Crystals");
                if (natCrystalTransform != null)
                {
                    Assert.Less(Vector3.Distance(natCrystalTransform.position, expectedNaturalCrystalPos), 0.05f,
                        "Objeto 3D Blender_ResourceSource_Crystals deve permanecer posicionado fora da FarmZone em (-11, 9).");
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }
    }
}
