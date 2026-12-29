using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class BasePlacementRulesTests
    {
        private static BaseFootprintGrid GridWithHq(int hqX = 0, int hqZ = 0)
        {
            var fp = new BaseFootprintGrid(BaseBuildZone.Default);
            fp.AddBuilding(new PlacedBaseBuilding { BuildingId = BaseBuildingCatalog.HeadquartersId, OriginX = hqX, OriginZ = hqZ, Width = 2, Depth = 2 });
            return fp;
        }

        private static BaseBuildingDefinition Def(string id)
        {
            Assert.IsTrue(BaseBuildingCatalog.TryGet(id, out var d), id);
            return d;
        }

        [Test]
        public void Catalog_PaletteExcludesHeadquarters_AndEveryBuildingHasModelAndThumbnail()
        {
            var palette = BaseBuildingCatalog.Palette();
            Assert.AreEqual(6, palette.Count);
            foreach (var d in palette)
            {
                Assert.IsFalse(d.IsHeadquarters);
                Assert.IsFalse(string.IsNullOrEmpty(d.ModelResourcePath), d.Id);
                Assert.IsFalse(string.IsNullOrEmpty(d.ThumbnailResourcePath), d.Id);
                Assert.Greater(d.Cost.Sovereigns, 0, d.Id);
            }
            Assert.IsTrue(BaseBuildingCatalog.TryGet("barracks_factory", out var q));
            Assert.AreEqual("Quartel", q.NamePt);
        }

        [Test]
        public void Rotation_SwapsFootprint_AndCursorStaysCentered()
        {
            var pad = Def("starship_pad");
            BasePlacementRules.RotatedSize(pad, 0, out int w0, out int d0);
            BasePlacementRules.RotatedSize(pad, 1, out int w1, out int d1);
            BasePlacementRules.RotatedSize(pad, 6, out int w2, out int d2);
            Assert.AreEqual((3, 2), (w0, d0));
            Assert.AreEqual((2, 3), (w1, d1));
            Assert.AreEqual((3, 2), (w2, d2));
            Assert.AreEqual(3, BasePlacementRules.NormalizeRotation(-1));
            var o = BasePlacementRules.OriginFromCursor(10, 5, 3, 2);
            Assert.AreEqual(9, o.X);
            Assert.AreEqual(5, o.Z);
        }

        [Test]
        public void Valid_NearHeadquarters_GreenTiles()
        {
            var ev = BasePlacementRules.Evaluate(Def("barracks_factory"), 4, 0, 0, GridWithHq(), colonyFounded: true, canAfford: true);
            Assert.IsTrue(ev.IsValid, ev.Message);
            Assert.AreEqual(4, ev.Tiles.Count);
            Assert.IsTrue(ev.TileValid.TrueForAll(v => v));
        }

        [Test]
        public void Overlap_IsRejected_RedOnlyOnOverlappingTiles()
        {
            var fp = GridWithHq();
            var ev = BasePlacementRules.Evaluate(Def("barracks_factory"), 1, 1, 0, fp, true, true);
            Assert.IsFalse(ev.IsValid);
            Assert.AreEqual(BasePlacementFailure.Overlap, ev.Failure);
            Assert.AreEqual(1, ev.TileValid.FindAll(v => !v).Count, "Só o tile (1,1) cruza o QG.");
        }

        [Test]
        public void Unrevealed_OutOfZone_BlockedGround_AreRejected()
        {
            var fp = GridWithHq(-14, -14);
            var far = BasePlacementRules.Evaluate(Def("hangar_building"), 12, 12, 0, fp, true, true);
            Assert.AreEqual(BasePlacementFailure.NotRevealed, far.Failure);

            var outZone = BasePlacementRules.Evaluate(Def("hangar_building"), -16, -14, 0, fp, true, true);
            Assert.AreEqual(BasePlacementFailure.OutOfZone, outZone.Failure);

            fp.MarkGroundBlocked(-10, -14);
            var water = BasePlacementRules.Evaluate(Def("hangar_building"), -10, -14, 0, fp, true, true);
            Assert.AreEqual(BasePlacementFailure.BlockedGround, water.Failure);
        }

        [Test]
        public void ColonyAndHeadquarters_LimitAndCost_AreEnforced()
        {
            var empty = new BaseFootprintGrid(BaseBuildZone.Default);
            Assert.AreEqual(BasePlacementFailure.ColonyNotFounded,
                BasePlacementRules.Evaluate(Def("planetary_mine"), 4, 0, 0, empty, false, true).Failure);
            Assert.AreEqual(BasePlacementFailure.HeadquartersMissing,
                BasePlacementRules.Evaluate(Def("planetary_mine"), 4, 0, 0, empty, true, true).Failure);

            var fp = GridWithHq();
            Assert.AreEqual(BasePlacementFailure.CannotAfford,
                BasePlacementRules.Evaluate(Def("planetary_mine"), 4, 0, 0, fp, true, false).Failure);

            fp.AddBuilding(new PlacedBaseBuilding { BuildingId = "planetary_mine", OriginX = -4, OriginZ = 0, Width = 2, Depth = 2 });
            Assert.AreEqual(BasePlacementFailure.LimitReached,
                BasePlacementRules.Evaluate(Def("planetary_mine"), 4, 0, 0, fp, true, true).Failure);
        }

        [Test]
        public void PlacedBuildings_RevealMoreGround()
        {
            var fp = GridWithHq();
            Assert.IsFalse(BasePlacementRules.IsRevealed(fp, 0, 14));
            fp.AddBuilding(new PlacedBaseBuilding { BuildingId = "hangar_building", OriginX = 0, OriginZ = 9, Width = 2, Depth = 2 });
            Assert.IsTrue(BasePlacementRules.IsRevealed(fp, 0, 14));
        }

        [Test]
        public void Headquarters_FindsNearestFreeOrigin()
        {
            var fp = new BaseFootprintGrid(BaseBuildZone.Default);
            fp.MarkOccupied(9, -2);
            Assert.IsTrue(BasePlacementRules.TryFindHeadquartersOrigin(fp, 9, -2, out var o));
            var ev = BasePlacementRules.Evaluate(Def(BaseBuildingCatalog.HeadquartersId), o.X, o.Z, 0, fp, true, true);
            Assert.IsTrue(ev.IsValid);
            Assert.LessOrEqual(System.Math.Abs(o.X - 9) + System.Math.Abs(o.Z + 2), 3);
        }

        [Test]
        public void FootprintFromWorldGrid_BlocksFarmZone_AndReadsBuildings()
        {
            var grid = new WorldGrid3D(1234, PlanetBiome.Temperate);
            Assert.IsTrue(grid.PlaceStructure("embassy_comms", 10, -11, 2, 2, true, false, 1));
            var fp = BaseFootprintGrid.FromWorldGrid(grid, BaseBuildZone.Default);
            Assert.AreEqual(1, fp.CountOf("embassy_comms"));
            Assert.AreEqual(1, fp.Buildings[0].RotationQuarterTurns);
            Assert.IsTrue(fp.IsOccupied(11, -10));
            Assert.IsFalse(fp.IsGroundBuildable(0, 0), "A fazenda central não é chão de construção.");
        }

        [Test]
        public void Session_LandBuildAndSave_PersistsPlacedBuildingsAndSpendsCost()
        {
            var session = new GameSession(7742);
            session.ConfigureNewGameHero("Kael", isFemale: false);
            Assert.IsTrue(session.LandOnTerraNovaFromOrbit().Ok);

            var early = session.PlaceBaseBuilding("barracks_factory", 12, 2, 0);
            Assert.IsFalse(early.Ok, "Sem colônia fundada não se constrói.");

            Assert.IsTrue(session.PlanetConquest.MarkGroundConquestBattleWon(session.ActivePlanet, out _));
            Assert.IsTrue(session.CompleteMothershipLandingConquest(9, -2).Ok);
            var fp = session.GetActiveBaseFootprint();
            Assert.IsTrue(fp.HasHeadquarters);
            var hq = fp.Buildings[0];

            session.Inventory.Gold += 10000;
            session.ResourceMine.AddResource(PlanetResourceType.Metals, 200, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.Minerals, 200, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.OrganicMatter, 200, session.Inventory);
            int gold = session.Inventory.Gold;
            int metals = session.ResourceMine.Metals;

            int ox = hq.OriginX, oz = hq.OriginZ - 4;
            var ok = session.PlaceBaseBuilding("barracks_factory", ox, oz, 1);
            Assert.IsTrue(ok.Ok, ok.Message);
            Assert.IsTrue(BaseBuildingCatalog.TryGet("barracks_factory", out var q));
            Assert.AreEqual(gold - q.Cost.Sovereigns, session.Inventory.Gold);
            Assert.AreEqual(metals - q.Cost.Metals, session.ResourceMine.Metals);

            Assert.IsFalse(session.PlaceBaseBuilding("barracks_factory", ox + 4, oz, 0).Ok, "Limite de 1 Quartel.");

            var repo = new LocalJsonSaveRepository();
            var restored = new GameSession(1);
            repo.DeserializeFromJson(restored, repo.SerializeToJson(session));
            var rfp = BaseFootprintGrid.FromWorldGrid(restored.PlanetGrids["planet_terra_verde"], BaseBuildZone.Default);
            Assert.AreEqual(1, rfp.CountOf("barracks_factory"));
            Assert.AreEqual(1, rfp.CountOf(BaseBuildingCatalog.HeadquartersId));
            foreach (var b in rfp.Buildings)
                if (b.BuildingId == "barracks_factory") Assert.AreEqual(1, b.RotationQuarterTurns);
        }

        [Test]
        public void RetiredGuardianStage_MigratesToMothershipLanding()
        {
            var mgr = new PlanetConquestManager();
            mgr.Records.Add(new PlanetConquestRecord { PlanetId = "planet_x", Stage = (PlanetConquestStage)PlanetConquestManager.RetiredGuardianStageValue });
            mgr.MigrateRetiredGuardianStage();
            Assert.AreEqual(PlanetConquestStage.ReadyForMothershipLanding, mgr.Records[0].Stage);
            Assert.IsTrue(mgr.Records[0].OrbitCleared);
        }

        [Test]
        public void BuildMode_RotateKey_DoesNotConflictWithTab()
        {
            Assert.AreNotEqual(Key.Tab, BaseBuildModeController.RotateKey, "Rotação não pode conflitar com [Tab] (troca de líder da party).");
            Assert.AreEqual(Key.Space, BaseBuildModeController.RotateKey);
        }

        [Test]
        public void Catalog_AllThumbnailsAndAudioSfx_ExistInResources()
        {
            foreach (var def in BaseBuildingCatalog.All)
            {
                var tex = Resources.Load<Texture2D>(def.ThumbnailResourcePath);
                Assert.IsNotNull(tex, $"Miniatura ausente em Resources: {def.ThumbnailResourcePath}");
            }
            Assert.IsNotNull(Resources.Load<AudioClip>(BaseBuildModeController.ConfirmBuildSfxResource), "SFX de obra erguida ausente.");
            Assert.IsNotNull(Resources.Load<AudioClip>(TerraNovaBaseWorldController.AmbientLoopResourcePath), "Loop ambiente de Terra Nova ausente.");
        }

        [Test]
        public void TerraNovaWorld_HideablePlateauDoodads_HideUnderBuildingsAndFarm()
        {
            Assert.IsTrue(TerraNovaBaseWorldController.IsHideablePlateauDoodad("tuft"));
            Assert.IsTrue(TerraNovaBaseWorldController.IsHideablePlateauDoodad("flower_01"));
            Assert.IsTrue(TerraNovaBaseWorldController.IsHideablePlateauDoodad("mushroom_02"));
            Assert.IsFalse(TerraNovaBaseWorldController.IsHideablePlateauDoodad("cliff_rock"));
            Assert.IsFalse(TerraNovaBaseWorldController.IsHideablePlateauDoodad("tree_lush_01"));

            var grid = new WorldGrid3D(1234, PlanetBiome.Temperate);
            Assert.IsTrue(TerraNovaBaseWorldController.ShouldHideDoodadAtTile(grid, 0, 0), "Zona de fazenda deve ocultar tufos.");
            Assert.IsFalse(TerraNovaBaseWorldController.ShouldHideDoodadAtTile(grid, 11, -10), "Grama livre mantém flora.");
            Assert.IsTrue(grid.PlaceStructure("embassy_comms", 10, -11, 2, 2, true, false, 0));
            Assert.IsTrue(TerraNovaBaseWorldController.ShouldHideDoodadAtTile(grid, 11, -10), "Prédio construído oculta flora sob a pegada.");
        }

        [Test]
        public void TerraNovaWorld_LayoutJson_HasLushTreesPlateauFloraRailingsAndNoDeadTrees()
        {
            var json = Resources.Load<TextAsset>(TerraNovaBaseWorldController.WorldDataResourcePath);
            Assert.IsNotNull(json, "tnb_world.json ausente em Resources.");
            string text = json.text;
            Assert.IsFalse(text.Contains("\"asset\":\"dead_tree\""), "Árvores secas devem estar substituídas por árvores verdes.");
            Assert.IsTrue(text.Contains("\"asset\":\"tree_lush_01\""), "Faltam árvores verdes tree_lush_01.");
            Assert.IsTrue(text.Contains("\"asset\":\"tree_lush_02\""), "Faltam árvores verdes tree_lush_02.");
            Assert.IsTrue(text.Contains("\"asset\":\"tuft\""), "Faltam tufos de vegetação no platô.");
            Assert.IsTrue(text.Contains("\"asset\":\"flower_01\""), "Faltam flores alienígenas no platô.");
            Assert.IsTrue(text.Contains("\"asset\":\"mushroom_01\""), "Faltam cogumelos no platô.");
            Assert.IsTrue(text.Contains("\"asset\":\"railing\""), "Falta cerca delimitando a fazenda.");
            Assert.IsTrue(text.Contains("\"asset\":\"basalt_boulder\""), "Falta variação de rocha basalto.");
            Assert.IsNotNull(Resources.Load<GameObject>("Models/Stage01Props/prop_tree_lush_01"));
            Assert.IsNotNull(Resources.Load<GameObject>("Models/Stage01Props/prop_tree_lush_02"));
            Assert.IsNotNull(Resources.Load<GameObject>("Models/Stage01Props/prop_flower_alien_01"));
            Assert.IsNotNull(Resources.Load<GameObject>("Models/Stage01Props/prop_mushroom_bio_01"));
            Assert.IsNotNull(Resources.Load<GameObject>("Models/Stage01Props/prop_basalt_boulder"));
        }

        [Test]
        public void Session_MoveAndDemolishBuilding_Refunds50Percent_ProtectsHq_AndPersists()
        {
            var session = new GameSession(8821);
            session.ConfigureNewGameHero("Kael", isFemale: false);
            Assert.IsTrue(session.LandOnTerraNovaFromOrbit().Ok);
            Assert.IsTrue(session.PlanetConquest.MarkGroundConquestBattleWon(session.ActivePlanet, out _));
            Assert.IsTrue(session.CompleteMothershipLandingConquest(9, -2).Ok);

            session.Inventory.Gold += 10000;
            session.ResourceMine.AddResource(PlanetResourceType.Metals, 200, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.Minerals, 200, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.OrganicMatter, 200, session.Inventory);

            var hq = session.GetActiveBaseFootprint().Buildings[0];
            int ox = hq.OriginX, oz = hq.OriginZ - 4;
            Assert.IsTrue(session.PlaceBaseBuilding("barracks_factory", ox, oz, 0).Ok);

            // Realocar/girar no mesmo lugar (sem conflitar consigo mesmo) e sem gastar recursos
            int goldBeforeMove = session.Inventory.Gold;
            var moveRes = session.MoveBaseBuilding("barracks_factory", ox, oz, 1);
            Assert.IsTrue(moveRes.Ok, moveRes.Message);
            Assert.AreEqual(goldBeforeMove, session.Inventory.Gold, "Realocação deve ser gratuita.");

            // Verificar persistência da nova rotação após Save/Load
            var repo = new LocalJsonSaveRepository();
            var restored = new GameSession(2);
            repo.DeserializeFromJson(restored, repo.SerializeToJson(session));
            var rfp = BaseFootprintGrid.FromWorldGrid(restored.PlanetGrids["planet_terra_verde"], BaseBuildZone.Default);
            bool foundMoved = false;
            foreach (var b in rfp.Buildings)
                if (b.BuildingId == "barracks_factory") { Assert.AreEqual(1, b.RotationQuarterTurns); foundMoved = true; }
            Assert.IsTrue(foundMoved);

            // Quartel General não pode ser movido nem demolido
            Assert.IsFalse(session.MoveBaseBuilding(BaseBuildingCatalog.HeadquartersId, ox, oz - 3, 0).Ok);
            Assert.IsFalse(session.DemolishBaseBuilding(BaseBuildingCatalog.HeadquartersId).Ok);

            // Demolir Quartel devolve 50% e libera o tile para reconstrução
            Assert.IsTrue(BaseBuildingCatalog.TryGet("barracks_factory", out var def));
            var expectedRefund = BasePlacementRules.ComputeDemolishRefund(def);
            int goldBeforeDemolish = session.Inventory.Gold;
            int metalsBeforeDemolish = session.ResourceMine.Metals;
            var demRes = session.DemolishBaseBuilding("barracks_factory");
            Assert.IsTrue(demRes.Ok, demRes.Message);
            Assert.AreEqual(goldBeforeDemolish + expectedRefund.Sovereigns, session.Inventory.Gold);
            Assert.AreEqual(metalsBeforeDemolish + expectedRefund.Metals, session.ResourceMine.Metals);
            Assert.AreEqual(0, session.GetActiveBaseFootprint().CountOf("barracks_factory"));
            Assert.IsFalse(TerraNovaBaseWorldController.ShouldHideDoodadAtTile(session.ActiveGrid, ox, oz), "Flora deve voltar a aparecer após demolição.");

            // Reconstruir depois da demolição funciona normalmente
            Assert.IsTrue(session.PlaceBaseBuilding("barracks_factory", ox, oz, 2).Ok);
        }

        [Test]
        public void TerraNovaUi_AaaStylesheetExists_AndToggleKeyIsFree()
        {
            Assert.IsNotNull(Resources.Load<UnityEngine.UIElements.StyleSheet>(BaseBuildModeController.StylesheetResourcePath),
                "TerraNovaBaseAaa.uss ausente em Resources/UI/.");
            Assert.AreEqual(Key.B, BaseBuildModeController.ToggleKey);
            Assert.AreNotEqual(Key.Tab, BaseBuildModeController.ToggleKey);
        }
    }
}
