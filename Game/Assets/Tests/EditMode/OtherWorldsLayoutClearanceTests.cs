using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.CoracaoAnu;
using PlanetDiscover.Core.EclipsePerpetuo;
using PlanetDiscover.Core.FendaDestrocos;
using PlanetDiscover.Core.FerrumIX;
using PlanetDiscover.Core.MarDeNevoa;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.NoZero;
using PlanetDiscover.Core.SelvaVyr;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Validacoes pure-Core (compativeis com run_core_editmode.py) de folga horizontal OBB (SAT 2D)
    /// e sobreposicao vertical Y em todos os 9 planetas auditados + PortoLivreAnu:
    /// Vael-Mora, Ferrum-IX, No-Zero, Miragem de Vidro, Selva de Vyr, Fenda dos Destrocos,
    /// Eclipse Perpetuo, Mar de Nevoa Omega, Coracao de ANU e Porto Livre de ANU.
    /// </summary>
    public sealed class OtherWorldsLayoutClearanceTests
    {
        private readonly struct SolidBoxSpec
        {
            public readonly string Id;
            public readonly float X;
            public readonly float Y;
            public readonly float Z;
            public readonly float Yaw;
            public readonly float HalfX;
            public readonly float HeightY;
            public readonly float HalfZ;

            public SolidBoxSpec(string id, float x, float y, float z, float yaw, float sizeX, float sizeY, float sizeZ)
            {
                Id = id;
                X = x;
                Y = y;
                Z = z;
                Yaw = yaw;
                HalfX = sizeX * 0.5f;
                HeightY = sizeY;
                HalfZ = sizeZ * 0.5f;
            }
        }

        private readonly struct ActorPointSpec
        {
            public readonly string Kind;
            public readonly string Id;
            public readonly float X;
            public readonly float Y;
            public readonly float Z;
            public readonly float Radius;
            public readonly float HeightY;
            public readonly bool Walkable;

            public ActorPointSpec(string kind, string id, float x, float y, float z, float radius, float heightY, bool walkable)
            {
                Kind = kind;
                Id = id;
                X = x;
                Y = y;
                Z = z;
                Radius = radius;
                HeightY = heightY;
                Walkable = walkable;
            }
        }

        // Dimensoes brutas (X, Z) em metros medidas em Blender 4.0.2 para as pecas solidas de Vael-Mora/Map.
        private static readonly Dictionary<string, (float X, float Z)> VaelMoraMeasuredFootprints =
            new Dictionary<string, (float, float)>(StringComparer.Ordinal)
            {
                { "vm_crystal_mineral", (1.7849f, 1.2323f) },
                { "vm_debris_01", (2.6413f, 1.2472f) },
                { "vm_debris_02", (2.1043f, 0.6767f) },
                { "vm_debris_03", (2.0417f, 1.1959f) },
                { "vm_debris_04", (1.8706f, 1.1612f) },
                { "vm_debris_05", (2.4690f, 2.7131f) },
                { "vm_debris_06", (1.9894f, 4.2723f) },
                { "vm_debris_07", (1.6886f, 4.4729f) },
                { "vm_debris_08", (1.6959f, 1.7983f) },
                { "vm_debris_09", (2.6000f, 1.7045f) },
                { "vm_debris_10", (2.9534f, 2.4203f) },
                { "vm_debris_11", (1.3372f, 1.3020f) },
                { "vm_debris_12", (2.6167f, 0.6192f) },
                { "vm_debris_13", (2.6072f, 0.9775f) },
                { "vm_debris_14", (2.6173f, 0.5735f) },
                { "vm_debris_15", (1.9745f, 1.7859f) },
                { "vm_debris_16", (2.6134f, 2.2547f) },
                { "vm_debris_17", (1.9570f, 1.6907f) },
                { "vm_prism_pedestal", (2.1199f, 2.1199f) },
                { "vm_ruined_building", (11.1211f, 10.9932f) },
                { "vm_scanner_outpost", (2.5651f, 2.5651f) },
                { "vm_serpent_altar", (4.6335f, 4.5988f) },
                { "vm_serpent_pillar", (1.8952f, 2.0724f) },
                { "vm_serpent_ribs", (2.8035f, 6.2326f) },
                { "vm_serpent_skull", (3.6283f, 3.6114f) },
                { "vm_serpent_wall_arch", (5.0247f, 3.6081f) },
                { "vm_serpent_wall_broken", (4.8514f, 2.3470f) },
                { "vm_serpent_wall_straight", (4.8344f, 0.8437f) },
                { "vm_serpent_wall_tall", (4.0317f, 4.6411f) },
            };

        private static bool HasVerticalOverlap(float ay, float aHeight, float by, float bHeight)
        {
            return ay < by + bHeight && by < ay + aHeight;
        }

        private static float SpawnHalfExtent(float visualHeightMeters)
        {
            return Math.Max(0.75f, Math.Min(1.60f, visualHeightMeters * 0.35f));
        }

        [Test]
        public void SelvaVyr_CanopySpawns_ClearCrystalRootNodesAndRootArchesByAtLeast5Meters()
        {
            var slots = SelvaVyrWorldData.GetWorldAssetSlots().ToDictionary(s => s.SlotId, StringComparer.Ordinal);
            var spawns = SelvaVyrWorldData.GetEnemySpawns().ToDictionary(s => s.SpawnId, StringComparer.Ordinal);

            var pairs = new[]
            {
                ("vyr_mob_14", "Prop_CrystalRootNode_02", "RootArch_CanopyCenter_E"),
                ("vyr_mob_15", "Prop_CrystalRootNode_03", "RootArch_CanopyCenter_W"),
            };

            foreach (var (spawnId, crystalId, archId) in pairs)
            {
                Assert.IsTrue(spawns.TryGetValue(spawnId, out var mob), $"Spawn ausente: {spawnId}");
                Assert.IsTrue(slots.TryGetValue(crystalId, out var crystal), $"Slot ausente: {crystalId}");
                Assert.IsTrue(slots.TryGetValue(archId, out var arch), $"Slot ausente: {archId}");

                float floorY = SelvaVyrWorldData.SampleWalkableFloorY(mob.PosX, mob.PosZ, out bool walkable);
                Assert.IsTrue(walkable, $"{spawnId} ({mob.PosX:F1},{mob.PosZ:F1}) fora de piso caminhavel.");
                Assert.AreEqual(SelvaVyrWorldData.CanopyElevationY, floorY, 0.05f,
                    $"{spawnId} deve permanecer na rodovia elevada da Copa-Mae (Y={SelvaVyrWorldData.CanopyElevationY}m).");
                Assert.AreEqual(SelvaVyrZoneId.Zone06b_RaizesDaCopaMae, SelvaVyrWorldData.ClassifyZone(mob.PosX, mob.PosZ),
                    $"{spawnId} fora da zona canonica Zone06b_RaizesDaCopaMae.");

                float mobR = SpawnHalfExtent(mob.VisualHeightMeters);
                float gapCrystal = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                    mob.PosX, mob.PosZ, mobR, mobR, 0f,
                    crystal.PosX, crystal.PosZ, crystal.ExpectedSizeX * 0.5f, crystal.ExpectedSizeZ * 0.5f, crystal.YawDegrees);
                float gapArch = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                    mob.PosX, mob.PosZ, mobR, mobR, 0f,
                    arch.PosX, arch.PosZ, arch.ExpectedSizeX * 0.5f, arch.ExpectedSizeZ * 0.5f, arch.YawDegrees);

                Assert.GreaterOrEqual(gapCrystal, 5.0f,
                    $"{spawnId} muito proximo do solido {crystalId}: gap={gapCrystal:F2}m < 5.00m.");
                Assert.GreaterOrEqual(gapArch, 5.0f,
                    $"{spawnId} muito proximo do arco {archId}: gap={gapArch:F2}m < 5.00m.");
            }
        }

        [Test]
        public void VaelMora_NonCovilSolidPlacements_HaveZeroColliderOverlap_AndMargemCrystalClearsBuilding()
        {
            var placements = VaelMoraMapPlan.Build();
            Assert.Greater(placements.Count, 200);

            var solids = new List<(int Index, VmPlacement Pl, float ColHx, float ColHz, float VisHx, float VisHz)>();
            for (int i = 0; i < placements.Count; i++)
            {
                var p = placements[i];
                if (p.Collider != VmPieceCollider.Box && p.Collider != VmPieceCollider.Trunk) continue;

                var piece = VaelMoraMapPlan.GetPiece(p.Piece);
                Assert.IsNotNull(piece, $"Peca nao cadastrada: {p.Piece}");

                if (p.Collider == VmPieceCollider.Trunk)
                {
                    float baseR = (p.Piece == "vm_glass_tree_a" || p.Piece == "vm_glass_tree_b")
                        ? Math.Max(piece.TrunkRadius, 1.25f)
                        : piece.TrunkRadius;
                    float colR = baseR * Math.Max(p.ScaleX, p.ScaleZ);
                    solids.Add((i, p, colR, colR, colR, colR));
                }
                else
                {
                    Assert.IsTrue(VaelMoraMeasuredFootprints.TryGetValue(p.Piece, out var raw),
                        $"Footprint medido ausente para peca Box '{p.Piece}'.");
                    float visHx = raw.X * p.ScaleX * 0.5f;
                    float visHz = raw.Z * p.ScaleZ * 0.5f;
                    solids.Add((i, p, visHx * 0.82f, visHz * 0.82f, visHx, visHz));
                }
            }

            var overlaps = new List<string>();
            for (int a = 0; a < solids.Count; a++)
            {
                for (int b = a + 1; b < solids.Count; b++)
                {
                    var sa = solids[a];
                    var sb = solids[b];
                    // Preserva os encaixes modulares arquitetonicos intencionais no Covil da Serpente.
                    if (sa.Pl.Chunk == "covil" && sb.Pl.Chunk == "covil") continue;

                    float gapCol = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                        sa.Pl.Pos.X, sa.Pl.Pos.Z, sa.ColHx, sa.ColHz, sa.Pl.Yaw,
                        sb.Pl.Pos.X, sb.Pl.Pos.Z, sb.ColHx, sb.ColHz, sb.Pl.Yaw);
                    if (gapCol < 0.0f)
                    {
                        overlaps.Add(
                            $"{sa.Pl.Chunk}_{sa.Pl.Piece}_{sa.Index:000}@({sa.Pl.Pos.X:F1},{sa.Pl.Pos.Z:F1}) <-> " +
                            $"{sb.Pl.Chunk}_{sb.Pl.Piece}_{sb.Index:000}@({sb.Pl.Pos.X:F1},{sb.Pl.Pos.Z:F1}): gap_col={gapCol:F2}m");
                    }
                }
            }
            Assert.IsEmpty(overlaps, "Sobreposicao solido x solido fora do covil em Vael-Mora:\n" + string.Join("\n", overlaps));

            // Regressao especifica: nenhum cristal na margem invade ou encosta no predio arruinado (458, 98).
            var targetBuilding = solids.Single(s =>
                s.Pl.Chunk == "margem" && s.Pl.Piece == "vm_ruined_building"
                && Math.Abs(s.Pl.Pos.X - 458f) < 0.5f && Math.Abs(s.Pl.Pos.Z - 98f) < 0.5f);
            foreach (var s in solids)
            {
                if (s.Pl.Chunk != "margem" || s.Pl.Piece != "vm_crystal_mineral") continue;
                float gapCol = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                    s.Pl.Pos.X, s.Pl.Pos.Z, s.ColHx, s.ColHz, s.Pl.Yaw,
                    targetBuilding.Pl.Pos.X, targetBuilding.Pl.Pos.Z, targetBuilding.ColHx, targetBuilding.ColHz, targetBuilding.Pl.Yaw);
                float gapVis = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                    s.Pl.Pos.X, s.Pl.Pos.Z, s.VisHx, s.VisHz, s.Pl.Yaw,
                    targetBuilding.Pl.Pos.X, targetBuilding.Pl.Pos.Z, targetBuilding.VisHx, targetBuilding.VisHz, targetBuilding.Pl.Yaw);
                Assert.GreaterOrEqual(gapCol, 1.50f,
                    $"Cristal margem_{s.Index:000}@({s.Pl.Pos.X:F1},{s.Pl.Pos.Z:F1}) sem folga de colisor do predio (458,98): gap_col={gapCol:F2}m.");
                Assert.GreaterOrEqual(gapVis, 1.50f,
                    $"Cristal margem_{s.Index:000}@({s.Pl.Pos.X:F1},{s.Pl.Pos.Z:F1}) sem folga visual do predio (458,98): gap_vis={gapVis:F2}m.");
            }

            // Santuarios de lore e ancoras livres de solidos.
            foreach (var sh in VaelMoraLayout.GetLoreShrines())
            {
                foreach (var s in solids)
                {
                    float g = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                        sh.PosX, sh.PosZ, 1.0f, 1.0f, 0f,
                        s.Pl.Pos.X, s.Pl.Pos.Z, s.ColHx, s.ColHz, s.Pl.Yaw);
                    Assert.GreaterOrEqual(g, 1.0f,
                        $"Santuario {sh.ShrineId} bloqueado por {s.Pl.Chunk}_{s.Pl.Piece}_{s.Index}: gap={g:F2}m.");
                }
            }
            foreach (var an in VaelMoraMapPlan.Anchors)
            {
                foreach (var s in solids)
                {
                    float g = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                        an.Pos.X, an.Pos.Z, 1.0f, 1.0f, 0f,
                        s.Pl.Pos.X, s.Pl.Pos.Z, s.ColHx, s.ColHz, s.Pl.Yaw);
                    Assert.GreaterOrEqual(g, 1.0f,
                        $"Ancora {an.Id} bloqueada por {s.Pl.Chunk}_{s.Pl.Piece}_{s.Index}: gap={g:F2}m.");
                }
            }

            // Mobs de superficie e arredores da margem permanecem livres de obstaculos solidos.
            VaelMoraMobObstacles.ClearRuntimeObstacles();
            foreach (var m in VaelMoraMobPlacement.Surface.Concat(VaelMoraMobPlacement.MargemEarlyOutskirts))
            {
                float need = VaelMoraMobPlacement.BodyRadius(m.Kind);
                float c = VaelMoraMobObstacles.Clearance(m.Pos);
                Assert.GreaterOrEqual(c, need,
                    $"Mob Vael-Mora '{m.Id}' em ({m.Pos.X:F1},{m.Pos.Z:F1}) sem folga de obstaculos ({c:F2}m < {need:F2}m).");
            }

            // Garante preservacao integral dos encaixes modulares arquitetonicos do Covil da Serpente.
            var covil = placements.Where(p => p.Chunk == "covil").ToList();
            Assert.GreaterOrEqual(covil.Count(p => p.Piece == "vm_serpent_altar"), 4);
            Assert.GreaterOrEqual(covil.Count(p => p.Piece == "vm_serpent_wall_corner"), 1);
            Assert.GreaterOrEqual(covil.Count(p => p.Piece == "vm_serpent_pillar"), 12);
            Assert.GreaterOrEqual(covil.Count(p => p.Piece == "vm_serpent_ribs"), 8);
            Assert.GreaterOrEqual(covil.Count(p => p.Piece == "vm_serpent_wall_tall"), 6);
        }

        [Test]
        public void FerrumIX_SouthDomeLoreShrine_IsWalkableAndClearsShelterSouthDomeB()
        {
            var shrine = FerrumIXWorldData.GetLoreShrines().Single(s => s.ShrineId == "ferrum_shrine_05_dome");
            var shelter = FerrumIXWorldData.GetWorldAssetSlots().Single(s => s.SlotId == "Shelter_SouthDome_B");

            float floorY = FerrumIXWorldData.SampleWalkableFloorY(shrine.PosX, shrine.PosZ, out bool walkable);
            Assert.IsTrue(walkable, $"Santuario {shrine.ShrineId} ({shrine.PosX:F1},{shrine.PosZ:F1}) fora de piso caminhavel.");
            Assert.AreEqual(12.0f, floorY, 0.05f, "ferrum_shrine_05_dome deve repousar no plato plano da Cupula Sul (Y=12m).");
            Assert.AreEqual(FerrumIXZoneId.Zone03b_CupulasCivis, FerrumIXWorldData.ClassifyZone(shrine.PosX, shrine.PosZ));
            Assert.IsFalse(FerrumIXWorldData.IsMoltenLavaChannel(shrine.PosX, shrine.PosZ));
            Assert.IsFalse(FerrumIXWorldData.IsAcidTrench(shrine.PosX, shrine.PosZ));

            float gapShelter = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                shrine.PosX, shrine.PosZ, 1.2f, 1.2f, 0f,
                shelter.PosX, shelter.PosZ, shelter.ExpectedSizeX * 0.5f, shelter.ExpectedSizeZ * 0.5f, shelter.YawDegrees);
            Assert.GreaterOrEqual(gapShelter, 1.50f,
                $"ferrum_shrine_05_dome muito proximo de Shelter_SouthDome_B: gap={gapShelter:F2}m < 1.50m.");

            foreach (var s in FerrumIXWorldData.GetWorldAssetSlots())
            {
                if (!s.SolidCollider || !HasVerticalOverlap(floorY, 3.0f, s.PosY, s.ExpectedSizeY)) continue;
                float g = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                    shrine.PosX, shrine.PosZ, 1.2f, 1.2f, 0f,
                    s.PosX, s.PosZ, s.ExpectedSizeX * 0.5f, s.ExpectedSizeZ * 0.5f, s.YawDegrees);
                Assert.GreaterOrEqual(g, 1.50f,
                    $"ferrum_shrine_05_dome sem folga contra solido {s.SlotId}: gap={g:F2}m < 1.50m.");
            }
        }

        [Test]
        public void NoZero_FreqTowerHighAndPaladinMiniBoss_ClearServerRackAndTemporalGyro()
        {
            var slots = NoZeroWorldData.GetWorldAssetSlots().ToDictionary(s => s.SlotId, StringComparer.Ordinal);
            var tower = slots["Puzzle_FreqTower_High"];
            var rack = slots["ServerRack_Quantum_02"];
            var gyro = slots["Core_TemporalGyro_Center"];
            var paladin = NoZeroWorldData.GetEnemySpawns().Single(e => e.SpawnId == "nozero_miniboss_abyssal_paladin");

            float towerY = NoZeroWorldData.SampleWalkableFloorY(tower.PosX, tower.PosZ, out bool towerWalkable);
            Assert.IsTrue(towerWalkable, "Puzzle_FreqTower_High deve estar em piso caminhavel.");
            Assert.AreEqual(NoZeroWorldData.OuterRingY, towerY, 0.05f);
            Assert.IsFalse(NoZeroWorldData.IsTemporalRiftVoid(tower.PosX, tower.PosZ));

            float gapTowerRack = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                tower.PosX, tower.PosZ, tower.ExpectedSizeX * 0.5f, tower.ExpectedSizeZ * 0.5f, tower.YawDegrees,
                rack.PosX, rack.PosZ, rack.ExpectedSizeX * 0.5f, rack.ExpectedSizeZ * 0.5f, rack.YawDegrees);
            Assert.GreaterOrEqual(gapTowerRack, 1.50f,
                $"Puzzle_FreqTower_High <-> ServerRack_Quantum_02 sem folga confortavel: gap={gapTowerRack:F2}m < 1.50m.");

            float paladinY = NoZeroWorldData.SampleWalkableFloorY(paladin.PosX, paladin.PosZ, out bool paladinWalkable);
            Assert.IsTrue(paladinWalkable, "nozero_miniboss_abyssal_paladin deve nascer em piso caminhavel.");
            Assert.AreEqual(NoZeroWorldData.OuterRingY, paladinY, 0.05f);
            Assert.AreEqual(NoZeroZoneId.Zone04c_BastilhaServidores, NoZeroWorldData.ClassifyZone(paladin.PosX, paladin.PosZ));
            Assert.IsFalse(NoZeroWorldData.IsTemporalRiftVoid(paladin.PosX, paladin.PosZ));

            float paladinR = SpawnHalfExtent(paladin.VisualHeightMeters);
            float gapPaladinGyro = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                paladin.PosX, paladin.PosZ, paladinR, paladinR, 0f,
                gyro.PosX, gyro.PosZ, gyro.ExpectedSizeX * 0.5f, gyro.ExpectedSizeZ * 0.5f, gyro.YawDegrees);
            Assert.GreaterOrEqual(gapPaladinGyro, 1.50f,
                $"nozero_miniboss_abyssal_paladin <-> Core_TemporalGyro_Center sem folga confortavel: gap={gapPaladinGyro:F2}m < 1.50m.");
        }

        [Test]
        public void AllNinePlanetsAndPortoLivreAnu_ZeroSolidOverlap_AndZeroSpawnOrShrineInsideSolid()
        {
            var violations = new List<string>();

            void AuditWorld(string worldName, List<SolidBoxSpec> solids, List<ActorPointSpec> actors)
            {
                for (int i = 0; i < solids.Count; i++)
                {
                    var a = solids[i];
                    for (int j = i + 1; j < solids.Count; j++)
                    {
                        var b = solids[j];
                        if (!HasVerticalOverlap(a.Y, a.HeightY, b.Y, b.HeightY)) continue;

                        float gapExp = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                            a.X, a.Z, a.HalfX, a.HalfZ, a.Yaw,
                            b.X, b.Z, b.HalfX, b.HalfZ, b.Yaw);
                        if (gapExp < 0.0f)
                        {
                            violations.Add($"{worldName} SOLID-OVERLAP: {a.Id} <-> {b.Id} (gap_exp={gapExp:F2}m)");
                        }
                    }
                }

                for (int i = 0; i < actors.Count; i++)
                {
                    var act = actors[i];
                    if (!act.Walkable)
                        violations.Add($"{worldName} UNWALKABLE: {act.Kind}:{act.Id} em ({act.X:F1},{act.Z:F1})");

                    for (int j = 0; j < solids.Count; j++)
                    {
                        var s = solids[j];
                        if (!HasVerticalOverlap(act.Y, act.HeightY, s.Y, s.HeightY)) continue;

                        float gapExp = KharDunCenarioCEpicDressingCatalog.ComputeHorizontalObbGapMeters(
                            act.X, act.Z, act.Radius, act.Radius, 0f,
                            s.X, s.Z, s.HalfX, s.HalfZ, s.Yaw);
                        if (gapExp < 0.0f)
                        {
                            violations.Add($"{worldName} ACTOR-IN-SOLID: {act.Kind}:{act.Id} <-> {s.Id} (gap_exp={gapExp:F2}m)");
                        }
                    }
                }
            }

            void AuditStandardPlanet<TSlot, TSpawn>(
                string worldName,
                IEnumerable<TSlot> rawSlots,
                Func<TSlot, (string Id, float X, float Y, float Z, float Yaw, float Sx, float Sy, float Sz, bool Solid)> mapSlot,
                IEnumerable<HabitatLoreShrineDef> shrines,
                IEnumerable<TSpawn> rawSpawns,
                Func<TSpawn, (string Id, float X, float Z, float HeightY)> mapSpawn,
                Func<float, float, (float Y, bool Walkable)> sampleFloor)
            {
                var solids = new List<SolidBoxSpec>();
                foreach (var raw in rawSlots)
                {
                    var s = mapSlot(raw);
                    if (!s.Solid) continue;
                    solids.Add(new SolidBoxSpec(s.Id, s.X, s.Y, s.Z, s.Yaw, s.Sx, s.Sy, s.Sz));
                }

                var actors = new List<ActorPointSpec>();
                foreach (var sh in shrines)
                {
                    var f = sampleFloor(sh.PosX, sh.PosZ);
                    actors.Add(new ActorPointSpec("shrine", sh.ShrineId, sh.PosX, f.Y, sh.PosZ, 1.0f, 3.0f, f.Walkable));
                }
                foreach (var raw in rawSpawns)
                {
                    var sp = mapSpawn(raw);
                    var f = sampleFloor(sp.X, sp.Z);
                    actors.Add(new ActorPointSpec("spawn", sp.Id, sp.X, f.Y, sp.Z, SpawnHalfExtent(sp.HeightY), sp.HeightY, f.Walkable));
                }

                AuditWorld(worldName, solids, actors);
            }

            AuditStandardPlanet(
                "FerrumIX",
                FerrumIXWorldData.GetWorldAssetSlots(),
                s => (s.SlotId, s.PosX, s.PosY, s.PosZ, s.YawDegrees, s.ExpectedSizeX, s.ExpectedSizeY, s.ExpectedSizeZ, s.SolidCollider),
                FerrumIXWorldData.GetLoreShrines(),
                FerrumIXWorldData.GetEnemySpawns(),
                e => (e.SpawnId, e.PosX, e.PosZ, e.VisualHeightMeters),
                (x, z) => { float y = FerrumIXWorldData.SampleWalkableFloorY(x, z, out bool w); return (y, w); });

            AuditStandardPlanet(
                "NoZero",
                NoZeroWorldData.GetWorldAssetSlots(),
                s => (s.SlotId, s.PosX, s.PosY, s.PosZ, s.YawDegrees, s.ExpectedSizeX, s.ExpectedSizeY, s.ExpectedSizeZ, s.SolidCollider),
                NoZeroWorldData.GetLoreShrines(),
                NoZeroWorldData.GetEnemySpawns(),
                e => (e.SpawnId, e.PosX, e.PosZ, e.VisualHeightMeters),
                (x, z) => { float y = NoZeroWorldData.SampleWalkableFloorY(x, z, out bool w); return (y, w); });

            AuditStandardPlanet(
                "MiragemDeVidro",
                MiragemWorldData.GetWorldAssetSlots(),
                s => (s.SlotId, s.PosX, s.PosY, s.PosZ, s.YawDegrees, s.ExpectedSizeX, s.ExpectedSizeY, s.ExpectedSizeZ, s.SolidCollider),
                MiragemWorldData.GetLoreShrines(),
                MiragemWorldData.GetEnemySpawns(),
                e => (e.SpawnId, e.PosX, e.PosZ, e.VisualHeightMeters),
                (x, z) => { float y = MiragemWorldData.SampleWalkableFloorY(x, z, out bool w); return (y, w); });

            AuditStandardPlanet(
                "SelvaVyr",
                SelvaVyrWorldData.GetWorldAssetSlots(),
                s => (s.SlotId, s.PosX, s.PosY, s.PosZ, s.YawDegrees, s.ExpectedSizeX, s.ExpectedSizeY, s.ExpectedSizeZ, s.SolidCollider),
                SelvaVyrWorldData.GetLoreShrines(),
                SelvaVyrWorldData.GetEnemySpawns(),
                e => (e.SpawnId, e.PosX, e.PosZ, e.VisualHeightMeters),
                (x, z) => { float y = SelvaVyrWorldData.SampleWalkableFloorY(x, z, out bool w); return (y, w); });

            AuditStandardPlanet(
                "FendaDestrocos",
                FendaDestrocosWorldData.GetWorldAssetSlots(),
                s => (s.SlotId, s.PosX, s.PosY, s.PosZ, s.YawDegrees, s.ExpectedSizeX, s.ExpectedSizeY, s.ExpectedSizeZ, s.SolidCollider),
                FendaDestrocosWorldData.GetLoreShrines(),
                FendaDestrocosWorldData.GetEnemySpawns(),
                e => (e.SpawnId, e.PosX, e.PosZ, e.VisualHeightMeters),
                (x, z) => { float y = FendaDestrocosWorldData.SampleWalkableFloorY(x, z, out bool w); return (y, w); });

            AuditStandardPlanet(
                "EclipsePerpetuo",
                EclipsePerpetuoWorldData.GetWorldAssetSlots(),
                s => (s.SlotId, s.PosX, s.PosY, s.PosZ, s.YawDegrees, s.ExpectedSizeX, s.ExpectedSizeY, s.ExpectedSizeZ, s.SolidCollider),
                EclipsePerpetuoWorldData.GetLoreShrines(),
                EclipsePerpetuoWorldData.GetEnemySpawns(),
                e => (e.SpawnId, e.PosX, e.PosZ, e.VisualHeightMeters),
                (x, z) => { float y = EclipsePerpetuoWorldData.SampleWalkableFloorY(x, z, out bool w); return (y, w); });

            AuditStandardPlanet(
                "MarDeNevoa",
                MarDeNevoaWorldData.GetWorldAssetSlots(),
                s => (s.SlotId, s.PosX, s.PosY, s.PosZ, s.YawDegrees, s.ExpectedSizeX, s.ExpectedSizeY, s.ExpectedSizeZ, s.SolidCollider),
                MarDeNevoaWorldData.GetLoreShrines(),
                MarDeNevoaWorldData.GetEnemySpawns(),
                e => (e.SpawnId, e.PosX, e.PosZ, e.VisualHeightMeters),
                (x, z) => { float y = MarDeNevoaWorldData.SampleWalkableFloorY(x, z, out bool w); return (y, w); });

            AuditStandardPlanet(
                "CoracaoAnu",
                CoracaoAnuWorldData.GetWorldAssetSlots(),
                s => (s.SlotId, s.PosX, s.PosY, s.PosZ, s.YawDegrees, s.ExpectedSizeX, s.ExpectedSizeY, s.ExpectedSizeZ, s.SolidCollider),
                CoracaoAnuWorldData.GetLoreShrines(),
                CoracaoAnuWorldData.GetEnemySpawns(),
                e => (e.SpawnId, e.PosX, e.PosZ, e.VisualHeightMeters),
                (x, z) => { float y = CoracaoAnuWorldData.SampleWalkableFloorY(x, z, out bool w); return (y, w); });

            // Epilogo: Porto Livre de ANU (props solidos + santuarios + checkpoints + 10 herois + 11 ancoras).
            {
                var solids = new List<SolidBoxSpec>();
                foreach (var p in PortoLivreAnuWorldData.GetScenicProps())
                {
                    if (!p.SolidCollider) continue;
                    solids.Add(new SolidBoxSpec(p.SlotId, p.PosX, p.PosY, p.PosZ, p.YawDegrees, p.ExpectedSizeX, p.ExpectedSizeY, p.ExpectedSizeZ));
                }
                var actors = new List<ActorPointSpec>();
                foreach (var sh in PortoLivreAnuWorldData.GetLoreShrines())
                {
                    float y = PortoLivreAnuWorldData.SampleWalkableFloorY(sh.PosX, sh.PosZ, out bool w);
                    actors.Add(new ActorPointSpec("shrine", sh.ShrineId, sh.PosX, y, sh.PosZ, 1.0f, 3.0f, w));
                }
                foreach (var cp in PortoLivreAnuWorldData.GetCheckpoints())
                {
                    float y = PortoLivreAnuWorldData.SampleWalkableFloorY(cp.PosX, cp.PosZ, out bool w);
                    actors.Add(new ActorPointSpec("checkpoint", cp.CheckpointId, cp.PosX, y, cp.PosZ, 1.0f, 3.0f, w));
                }
                foreach (var h in PortoLivreAnuWorldData.GetTenCrewHeroes())
                {
                    float y = PortoLivreAnuWorldData.SampleWalkableFloorY(h.PosX, h.PosZ, out bool w);
                    actors.Add(new ActorPointSpec("hero", h.HeroKey, h.PosX, y, h.PosZ, 0.6f, 1.9f, w));
                }
                foreach (var a in PortoLivreAnuWorldData.GetAnchorVisualCatalog())
                {
                    float y = PortoLivreAnuWorldData.SampleWalkableFloorY(a.PosX, a.PosZ, out bool w);
                    actors.Add(new ActorPointSpec("anchor", a.AnchorNpcId, a.PosX, y, a.PosZ, 0.6f, 1.9f, w));
                }
                AuditWorld("PortoLivreAnu", solids, actors);
            }

            Assert.IsEmpty(violations,
                $"Encontradas {violations.Count} violacoes de layout/spawn nos mundos:\n" + string.Join("\n", violations));
        }
    }
}
