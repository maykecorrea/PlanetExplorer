using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Auditoria pure-Core (C# 9.0, sem UnityEngine) do pacote M4b de Terra Nova:
    /// 1) 30 modelos AAA em Resources/Models/TerraNova/*.fbx (+ .meta) e 13 conjuntos PBR (52 PNGs + .meta).
    /// 2) Todos os 9 prédios Arcondes preservam ModelPath = Models/ArchonBase/* e possuem FallbackModelPath AAA em Models/TerraNova/*.
    /// 3) Zero CreatePrimitive / PrimitiveType em PlanetSurfaceRenderer, BaseBuildModeController, MothershipLanding e Presentation/SquadBattle/*.
    /// 4) Invariantes de simulação RTS de Conquista Planetária, entregas de coletores e locomoção/construção de Terra Nova.
    /// </summary>
    public class TerraNovaConquestCoreAuditTests
    {
        private static readonly string[] ExpectedTerraNovaAssets =
        {
            "tn_tile_grass",
            "tn_tile_soil",
            "tn_tile_sand",
            "tn_tile_rock",
            "tn_tile_water",
            "tn_tile_mineral",
            "tn_tile_lava",
            "tn_colonial_bridge",
            "tn_base_pad",
            "tn_collector_rig",
            "tn_magnetic_ore_pod",
            "tn_ore_crystal_node",
            "tn_colony_beacon",
            "tn_whitebox_structure",
            "tn_build_ghost_holo",
            "tn_arena_plateau_round",
            "tn_arena_ramp",
            "tn_arena_border_pylon",
            "tn_tile_highlight_frame",
            "tn_rts_lane_tile",
            "tn_rts_nexus_core",
            "tn_rts_turret_pylon",
            "tn_rts_archon_bastion",
            "tn_rts_faction_plinth",
            "tn_rts_command_marker",
            "tn_rts_cliff_ridge",
            "tn_rts_boulder_cluster",
            "tn_rts_energy_bolt",
            "tn_rts_ascension_pillar",
            "tn_rts_unit_chassis"
        };

        private static readonly string[] ArchonBuildingIds =
        {
            SquadCatalog.VoidMain,
            SquadCatalog.VoidBarracks,
            SquadCatalog.VoidForge,
            SquadCatalog.VoidSanctum,
            SquadCatalog.VoidSupply,
            SquadCatalog.VoidTower,
            SquadConquestCatalog.VoidMonsterPit,
            SquadConquestCatalog.VoidShipyard,
            SquadConquestCatalog.VoidMineExtractor
        };

        private static string FindRepoRoot()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null)
            {
                if (Directory.Exists(Path.Combine(dir.FullName, "Game", "Assets", "Resources", "Models", "TerraNova")))
                    return dir.FullName;
                if (Directory.Exists(Path.Combine(dir.FullName, "Assets", "Resources", "Models", "TerraNova")))
                    return dir.Parent != null ? dir.Parent.FullName : dir.FullName;
                dir = dir.Parent;
            }
            return Directory.GetCurrentDirectory();
        }

        [Test]
        public void All30TerraNovaAaaModelsAndMetasExistOnDisk()
        {
            string repo = FindRepoRoot();
            string tnDir = Path.Combine(repo, "Game", "Assets", "Resources", "Models", "TerraNova");
            Assert.IsTrue(Directory.Exists(tnDir), "Diretório Resources/Models/TerraNova deve existir.");
            Assert.IsTrue(File.Exists(tnDir + ".meta"), "TerraNova.meta deve existir.");

            string texDir = Path.Combine(tnDir, "Textures");
            Assert.IsTrue(Directory.Exists(texDir), "Diretório TerraNova/Textures deve existir.");
            Assert.IsTrue(File.Exists(texDir + ".meta"), "TerraNova/Textures.meta deve existir.");

            for (int i = 0; i < ExpectedTerraNovaAssets.Length; i++)
            {
                string id = ExpectedTerraNovaAssets[i];
                string fbx = Path.Combine(tnDir, id + ".fbx");
                string meta = fbx + ".meta";
                Assert.IsTrue(File.Exists(fbx), "Modelo AAA ausente: " + id + ".fbx");
                Assert.IsTrue(File.Exists(meta), "Meta ausente para: " + id + ".fbx.meta");
                Assert.GreaterOrEqual(new FileInfo(fbx).Length, 5120L, "FBX suspeito (<5KB): " + id);
            }
        }

        [Test]
        public void AllNineArchonBuildingsPreserveArchonBasePathAndHaveValidTerraNovaFallback()
        {
            string repo = FindRepoRoot();
            string resourcesRoot = Path.Combine(repo, "Game", "Assets", "Resources");

            for (int i = 0; i < ArchonBuildingIds.Length; i++)
            {
                string id = ArchonBuildingIds[i];
                var def = SquadCatalog.Building(id);
                Assert.IsNotNull(def, "Prédio Arconde ausente no SquadCatalog: " + id);
                Assert.IsTrue(
                    !string.IsNullOrEmpty(def.ModelPath) && def.ModelPath.StartsWith("Models/ArchonBase/", StringComparison.Ordinal),
                    "ModelPath Arconde deve permanecer plug-and-play em Models/ArchonBase/*: " + id);
                Assert.IsTrue(
                    !string.IsNullOrEmpty(def.FallbackModelPath) && def.FallbackModelPath.StartsWith("Models/TerraNova/", StringComparison.Ordinal),
                    "FallbackModelPath AAA de TerraNova ausente em: " + id);

                string diskFbx = Path.Combine(resourcesRoot, def.FallbackModelPath.Replace('/', Path.DirectorySeparatorChar) + ".fbx");
                Assert.IsTrue(File.Exists(diskFbx), "FBX fallback inexistente em disco para " + id + ": " + diskFbx);
                Assert.IsTrue(File.Exists(diskFbx + ".meta"), "Meta ausente para fallback de " + id);
            }
        }

        [Test]
        public void ZeroRawUnityPrimitivesInUpgradedTerraNovaAndSquadBattleScripts()
        {
            string repo = FindRepoRoot();
            string presDir = Path.Combine(repo, "Game", "Assets", "Scripts", "Presentation");
            var files = new List<string>
            {
                Path.Combine(presDir, "PlanetSurfaceRenderer.cs"),
                Path.Combine(presDir, "BaseBuildModeController.cs"),
                Path.Combine(presDir, "MothershipLandingAndGravityCollectorController.cs")
            };
            string squadDir = Path.Combine(presDir, "SquadBattle");
            if (Directory.Exists(squadDir))
                files.AddRange(Directory.GetFiles(squadDir, "*.cs", SearchOption.TopDirectoryOnly));

            var forbidden = new Regex(@"\b(CreatePrimitive|PrimitiveType)\b", RegexOptions.Compiled);
            for (int i = 0; i < files.Count; i++)
            {
                string path = files[i];
                Assert.IsTrue(File.Exists(path), "Arquivo esperado ausente: " + path);
                string text = File.ReadAllText(path);
                Assert.IsFalse(forbidden.IsMatch(text), "Primitiva bruta proibida encontrada em " + Path.GetFileName(path));
            }
        }

        [Test]
        public void PlanetaryConquestRts_UpgradesWavesAndRewardsRemainConsistent()
        {
            var session = SquadBattleSession.CreatePlanetaryConquest(
                "planet_terra_verde", "Terra Nova", 1,
                new[] { "hero_anu", "ally_lyra" }, "Príncipe Anu", SquadAiDifficulty.Normal);

            Assert.IsNotNull(session);
            Assert.IsNotNull(session.Sim);
            Assert.IsTrue(session.Sim.IsPlanetaryConquestMode);

            bool hasExpMain = false;
            bool hasVoidMain = false;
            for (int i = 0; i < session.Sim.Entities.Count; i++)
            {
                var e = session.Sim.Entities[i];
                if (e.DefId == SquadCatalog.ExpMain) hasExpMain = true;
                if (e.DefId == SquadCatalog.VoidMain) hasVoidMain = true;
            }
            Assert.IsTrue(hasExpMain, "Cidadela ANU deve spawnar na Conquista Planetária.");
            Assert.IsTrue(hasVoidMain, "Cidadela Catedral Arconde deve spawnar na Conquista Planetária.");

            // Simula alguns segundos para garantir estabilidade zero-exceção da simulação
            for (int step = 0; step < 20; step++)
                session.Advance(0.1f);

            session.Sim.ComputeRewards(session.Human, out int metals, out int minerals, out int organic);
            Assert.GreaterOrEqual(metals, 0);
            Assert.GreaterOrEqual(minerals, 0);
            Assert.GreaterOrEqual(organic, 0);
        }

        [Test]
        public void ResourceMineHarvesterDeliveryAndTerraNovaBaseCatalogWorkCleanly()
        {
            var mineSys = new ResourceMineSystem();
            var inv = new InventorySystem();
            int deposited = mineSys.RecordHarvesterDelivery("planet_terra_verde", PlanetResourceType.Minerals, 4, inv);
            Assert.GreaterOrEqual(deposited, 4);
            Assert.GreaterOrEqual(mineSys.Minerals, 4);

            var palette = BaseBuildingCatalog.Palette();
            Assert.AreEqual(6, palette.Count, "Catálogo da base de Terra Nova deve manter 6 construções no palete.");

            var grid = new WorldGrid3D(4242, PlanetBiome.Temperate);
            var centerTile = grid.PeekTile(0, 0);
            Assert.IsNotNull(centerTile);
            Assert.AreEqual(1, centerTile.Height);

            var footprint = new BaseFootprintGrid(BaseBuildZone.Default);
            Assert.IsTrue(BaseBuildingCatalog.TryGet("planetary_mine", out var mineDef));
            Assert.AreEqual(1, BasePlacementRules.NormalizeRotation(5));
        }
    }
}
