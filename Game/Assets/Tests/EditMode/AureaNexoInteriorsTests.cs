using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class AureaNexoInteriorsTests
    {
        private static bool IsForbiddenIconCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true;
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true;
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                return true;
            return false;
        }

        [Test]
        public void Catalog_Has13UniqueRooms_UniquePocketSlots_AndZeroPocketOverlap()
        {
            var all = AureaNexoInteriorCatalog.GetAll();
            Assert.AreEqual(13, all.Count);
            Assert.GreaterOrEqual(AureaNexoInteriorCatalog.PocketBaseX, 3200f);

            var ids = new HashSet<string>(StringComparer.Ordinal);
            var assets = new HashSet<string>(StringComparer.Ordinal);
            var slots = new HashSet<int>();
            var ranges = new List<(string id, float minX, float maxX)>(all.Count);

            foreach (var spec in all)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.InteriorId));
                Assert.IsTrue(ids.Add(spec.InteriorId), $"InteriorId duplicado: {spec.InteriorId}");
                Assert.AreEqual("interior_" + spec.InteriorId, spec.AssetFileName);
                Assert.IsTrue(assets.Add(spec.AssetFileName), $"AssetFileName duplicado: {spec.AssetFileName}");
                Assert.IsTrue(spec.PocketSlotIndex >= 0 && spec.PocketSlotIndex <= 12,
                    $"PocketSlotIndex fora de 0..12 em {spec.InteriorId}: {spec.PocketSlotIndex}");
                Assert.IsTrue(slots.Add(spec.PocketSlotIndex), $"PocketSlotIndex duplicado: {spec.PocketSlotIndex}");

                Assert.IsTrue(AureaNexoInteriorCatalog.TryGetById(spec.InteriorId, out var fetched));
                Assert.AreSame(spec, fetched);

                float originX = AureaNexoInteriorCatalog.GetPocketOriginX(spec);
                Assert.AreEqual(AureaNexoInteriorCatalog.PocketBaseX + spec.PocketSlotIndex * AureaNexoInteriorCatalog.PocketSpacingX, originX, 0.001f);
                ranges.Add((spec.InteriorId, originX + spec.WalkMinX, originX + spec.WalkMaxX));
            }

            ranges.Sort((a, b) => a.minX.CompareTo(b.minX));
            for (int i = 1; i < ranges.Count; i++)
            {
                Assert.Greater(ranges[i].minX, ranges[i - 1].maxX + 10f,
                    $"Sobreposicao/folga insuficiente entre pocket rooms {ranges[i - 1].id} e {ranges[i].id}");
            }

            Assert.IsFalse(AureaNexoInteriorCatalog.TryGetById("sala_inexistente", out _));
            Assert.IsFalse(AureaNexoInteriorCatalog.TryGetById("", out _));
            Assert.IsFalse(AureaNexoInteriorCatalog.TryGetByEntryDoorSlotId("", out _));
            Assert.IsFalse(AureaNexoInteriorCatalog.TryGetByEntryDoorSlotId(null, out _));
        }

        [Test]
        public void EntryDoors_Map1To1To11EntrancesPlusDockLaunch_AndExistInWorldData()
        {
            var citySlots = AureaNexoWorldData.GetCityAssetSlots();
            var bySlotId = citySlots.ToDictionary(s => s.SlotId, StringComparer.Ordinal);
            var expectedDoors = citySlots
                .Where(s => s.SlotId.StartsWith("Door_Entrance_", StringComparison.Ordinal))
                .Select(s => s.SlotId)
                .Concat(new[] { "Door_Dock_Launch_Space" })
                .ToList();

            Assert.AreEqual(12, expectedDoors.Count);

            var all = AureaNexoInteriorCatalog.GetAll();
            var mappedDoors = new HashSet<string>(StringComparer.Ordinal);
            int emptyDoorCount = 0;

            foreach (var spec in all)
            {
                if (string.IsNullOrEmpty(spec.EntryDoorSlotId))
                {
                    emptyDoorCount++;
                    Assert.AreEqual("termas_imperiais", spec.InteriorId,
                        "Apenas termas_imperiais deve ter EntryDoorSlotId vazio.");
                    continue;
                }

                Assert.IsTrue(bySlotId.TryGetValue(spec.EntryDoorSlotId, out var doorSlot),
                    $"Porta externa ausente em AureaNexoWorldData: {spec.EntryDoorSlotId}");
                Assert.IsTrue(doorSlot.IsInteractable, $"Porta {spec.EntryDoorSlotId} deve ser interagivel.");
                Assert.AreEqual(spec.PrimaryStationKind, doorSlot.StationKind,
                    $"PrimaryStationKind divergente entre {spec.InteriorId} e {spec.EntryDoorSlotId}.");
                Assert.IsTrue(mappedDoors.Add(spec.EntryDoorSlotId),
                    $"EntryDoorSlotId duplicado: {spec.EntryDoorSlotId}");

                Assert.IsTrue(AureaNexoInteriorCatalog.TryGetByEntryDoorSlotId(spec.EntryDoorSlotId, out var lookup));
                Assert.AreSame(spec, lookup);
            }

            Assert.AreEqual(1, emptyDoorCount);
            Assert.AreEqual(12, mappedDoors.Count);
            foreach (string doorId in expectedDoors)
            {
                Assert.IsTrue(mappedDoors.Contains(doorId), $"Porta nao mapeada para interior: {doorId}");
            }

            Assert.AreEqual(1, all.Count(s => s.HasSecondaryDockConsoles));
            Assert.IsTrue(AureaNexoInteriorCatalog.TryGetById("terminal_docas", out var dock));
            Assert.IsTrue(dock.HasSecondaryDockConsoles);
        }

        [Test]
        public void TavernaAndTermas_HaveValidBidirectionalLink_AndNoOtherLinks()
        {
            Assert.IsTrue(AureaNexoInteriorCatalog.TryGetById("taverna_gale", out var taverna));
            Assert.IsTrue(AureaNexoInteriorCatalog.TryGetById("termas_imperiais", out var termas));

            Assert.AreEqual("termas_imperiais", taverna.LinkedInteriorId);
            Assert.AreEqual("", taverna.ParentInteriorId);
            Assert.AreEqual("taverna_gale", termas.ParentInteriorId);
            Assert.AreEqual("", termas.LinkedInteriorId);
            Assert.AreEqual("", termas.EntryDoorSlotId);

            foreach (var spec in AureaNexoInteriorCatalog.GetAll())
            {
                if (spec.InteriorId == "taverna_gale" || spec.InteriorId == "termas_imperiais")
                    continue;
                Assert.AreEqual("", spec.ParentInteriorId, $"ParentInteriorId inesperado em {spec.InteriorId}");
                Assert.AreEqual("", spec.LinkedInteriorId, $"LinkedInteriorId inesperado em {spec.InteriorId}");
            }
        }

        [Test]
        public void HostNpcs_ExistInWorldData_AndMatchAssetFileName()
        {
            foreach (var spec in AureaNexoInteriorCatalog.GetAll())
            {
                var npcSlot = AureaNexoWorldData.FindNpcSpecBySlotId(spec.HostNpcSlotId);
                Assert.IsNotNull(npcSlot,
                    $"HostNpcSlotId ausente em AureaNexoWorldData para {spec.InteriorId}: {spec.HostNpcSlotId}");
                Assert.AreEqual(AureaNexoAssetCategory.Npc, npcSlot.Category,
                    $"Slot {spec.HostNpcSlotId} deve ser categoria Npc.");
                Assert.AreEqual(spec.HostNpcAssetFileName, npcSlot.AssetFileName,
                    $"HostNpcAssetFileName divergente em {spec.InteriorId}.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.ConsoleAssetPath),
                    $"ConsoleAssetPath vazio em {spec.InteriorId}.");
            }
        }

        [Test]
        public void MerchantsAndOfficials_AreStrictlyInsideBuildings_NotDuplicatedOutside()
        {
            var citySlots = AureaNexoWorldData.GetCityAssetSlots();
            var cityById = citySlots.ToDictionary(s => s.SlotId, StringComparer.OrdinalIgnoreCase);
            var interiorNpcs = AureaNexoWorldData.GetInteriorHostNpcSpecs();
            var roomByNpcId = AureaNexoInteriorCatalog.GetAll()
                .ToDictionary(r => r.HostNpcSlotId, StringComparer.OrdinalIgnoreCase);

            Assert.AreEqual(12, interiorNpcs.Count,
                "Áurea-Nexo deve manter exatamente 12 mercadores/oficiais exclusivos de interior.");

            var seenInteriorIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var npc in interiorNpcs)
            {
                Assert.IsTrue(seenInteriorIds.Add(npc.SlotId), $"NPC interior duplicado: {npc.SlotId}");
                Assert.IsFalse(cityById.ContainsKey(npc.SlotId),
                    $"NPC de interior não pode estar duplicado na área externa: {npc.SlotId}");
                Assert.IsTrue(AureaNexoWorldData.IsInteriorOnlyNpcSlot(npc.SlotId),
                    $"IsInteriorOnlyNpcSlot deve retornar true para {npc.SlotId}.");
                Assert.IsNotNull(AureaNexoWorldData.FindNpcSpecBySlotId(npc.SlotId),
                    $"FindNpcSpecBySlotId deve resolver {npc.SlotId}.");
                Assert.IsTrue(roomByNpcId.TryGetValue(npc.SlotId, out var room),
                    $"NPC de interior {npc.SlotId} deve corresponder a uma sala em AureaNexoInteriorCatalog.");
                Assert.AreEqual(room.HostNpcAssetFileName, npc.AssetFileName,
                    $"AssetFileName divergente entre GetInteriorHostNpcSpecs e {room.InteriorId}.");
            }

            var exteriorNpcIds = citySlots
                .Where(s => s.Category == AureaNexoAssetCategory.Npc)
                .Select(s => s.SlotId)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();
            CollectionAssert.AreEqual(
                new[] { "Npc_Plaza_Guide_E", "Npc_Plaza_Sentinel_N" },
                exteriorNpcIds,
                "Apenas Npc_Plaza_Guide_E e Npc_Plaza_Sentinel_N devem permanecer na praça externa.");
            Assert.IsFalse(AureaNexoWorldData.IsInteriorOnlyNpcSlot("Npc_Plaza_Guide_E"));
            Assert.IsFalse(AureaNexoWorldData.IsInteriorOnlyNpcSlot("Npc_Plaza_Sentinel_N"));

            string[] decorativeBypassTerminals =
            {
                "Tech_Exchange_HoloTicker_Main",
                "Tech_Exchange_HoloTicker_N",
                "Tech_Bank_HoloConsole_NE",
                "Tech_Apothecary_AlchemyBasin",
            };
            foreach (string terminalId in decorativeBypassTerminals)
            {
                Assert.IsTrue(cityById.TryGetValue(terminalId, out var terminal),
                    $"Terminal decorativo externo esperado em GetCityAssetSlots: {terminalId}");
                Assert.AreEqual(AureaNexoStationKind.None, terminal.StationKind,
                    $"Terminal externo {terminalId} não pode servir como atalho de mercador fora do prédio.");
                Assert.IsFalse(terminal.IsInteractable,
                    $"Terminal externo {terminalId} deve permanecer não-interagível.");
            }
        }

        [Test]
        public void BoundsAndKeyPositions_ArePositiveAndWalkable_AndClampKeepsHeroInside()
        {
            foreach (var spec in AureaNexoInteriorCatalog.GetAll())
            {
                Assert.Greater(spec.WalkMaxX, spec.WalkMinX, $"Largura invalida em {spec.InteriorId}");
                Assert.Greater(spec.WalkMaxZ, spec.WalkMinZ, $"Profundidade invalida em {spec.InteriorId}");
                Assert.Greater(spec.CeilingY, spec.FloorY + 2.5f, $"Pe-direito invalido em {spec.InteriorId}");
                Assert.Greater(spec.CameraMinDist, 0f);
                Assert.GreaterOrEqual(spec.CameraDefaultDist, spec.CameraMinDist);
                Assert.LessOrEqual(spec.CameraDefaultDist, spec.CameraMaxDist);
                Assert.GreaterOrEqual(spec.SunMultiplier, 0f);
                Assert.LessOrEqual(spec.SunMultiplier, 0.35f);
                Assert.Greater(spec.KeyLightIntensity, 0f);
                Assert.Greater(spec.KeyLightRange, 0f);
                Assert.Greater(spec.AmbientIntensity, 0f);

                Assert.IsTrue(AureaNexoInteriorCatalog.SampleInteriorWalkable(spec, spec.EntrySpawnX, spec.EntrySpawnZ, out float spawnFloor),
                    $"EntrySpawn fora da area caminhavel em {spec.InteriorId}");
                Assert.AreEqual(spec.FloorY, spawnFloor, 0.001f);
                Assert.AreEqual(spec.FloorY, spec.EntrySpawnY, 0.001f);

                Assert.IsTrue(AureaNexoInteriorCatalog.SampleInteriorWalkable(spec, spec.ExitDoorX, spec.ExitDoorZ, out _),
                    $"ExitDoor fora da area caminhavel em {spec.InteriorId}");
                Assert.IsTrue(AureaNexoInteriorCatalog.SampleInteriorWalkable(spec, spec.NpcPosX, spec.NpcPosZ, out _),
                    $"NpcPos fora da area caminhavel em {spec.InteriorId}");
                Assert.IsTrue(AureaNexoInteriorCatalog.SampleInteriorWalkable(spec, spec.ConsolePosX, spec.ConsolePosZ, out _),
                    $"ConsolePos fora da area caminhavel em {spec.InteriorId}");

                Assert.GreaterOrEqual(Dist2D(spec.NpcPosX, spec.NpcPosZ, spec.ConsolePosX, spec.ConsolePosZ), 1.8f,
                    $"NpcPos e ConsolePos proximos demais em {spec.InteriorId}");
                Assert.GreaterOrEqual(Dist2D(spec.NpcPosX, spec.NpcPosZ, spec.ExitDoorX, spec.ExitDoorZ), 1.8f,
                    $"NpcPos e ExitDoor proximos demais em {spec.InteriorId}");
                Assert.GreaterOrEqual(Dist2D(spec.ConsolePosX, spec.ConsolePosZ, spec.ExitDoorX, spec.ExitDoorZ), 1.8f,
                    $"ConsolePos e ExitDoor proximos demais em {spec.InteriorId}");
                Assert.GreaterOrEqual(Dist2D(spec.EntrySpawnX, spec.EntrySpawnZ, spec.ExitDoorX, spec.ExitDoorZ), 1.5f,
                    $"EntrySpawn e ExitDoor proximos demais em {spec.InteriorId}");
                Assert.GreaterOrEqual(Dist2D(spec.EntrySpawnX, spec.EntrySpawnZ, spec.NpcPosX, spec.NpcPosZ), 1.5f,
                    $"EntrySpawn e NpcPos proximos demais em {spec.InteriorId}");
                Assert.GreaterOrEqual(Dist2D(spec.EntrySpawnX, spec.EntrySpawnZ, spec.ConsolePosX, spec.ConsolePosZ), 1.5f,
                    $"EntrySpawn e ConsolePos proximos demais em {spec.InteriorId}");

                if (!string.IsNullOrEmpty(spec.LinkedInteriorId) || !string.IsNullOrEmpty(spec.ParentInteriorId))
                {
                    Assert.IsTrue(AureaNexoInteriorCatalog.SampleInteriorWalkable(spec, spec.SecondaryPortalX, spec.SecondaryPortalZ, out _),
                        $"SecondaryPortal fora da area caminhavel em {spec.InteriorId}");
                    Assert.GreaterOrEqual(Dist2D(spec.SecondaryPortalX, spec.SecondaryPortalZ, spec.NpcPosX, spec.NpcPosZ), 1.8f,
                        $"SecondaryPortal e NpcPos proximos demais em {spec.InteriorId}");
                    Assert.GreaterOrEqual(Dist2D(spec.SecondaryPortalX, spec.SecondaryPortalZ, spec.ConsolePosX, spec.ConsolePosZ), 1.8f,
                        $"SecondaryPortal e ConsolePos proximos demais em {spec.InteriorId}");
                    Assert.GreaterOrEqual(Dist2D(spec.SecondaryPortalX, spec.SecondaryPortalZ, spec.EntrySpawnX, spec.EntrySpawnZ), 1.5f,
                        $"SecondaryPortal e EntrySpawn proximos demais em {spec.InteriorId}");
                    if (!string.IsNullOrEmpty(spec.LinkedInteriorId))
                    {
                        Assert.GreaterOrEqual(Dist2D(spec.SecondaryPortalX, spec.SecondaryPortalZ, spec.ExitDoorX, spec.ExitDoorZ), 1.8f,
                            $"SecondaryPortal e ExitDoor proximos demais em {spec.InteriorId}");
                    }
                }

                // Fora dos limites nao e caminhavel e ClampInteriorLocal traz de volta para dentro com margem
                Assert.IsFalse(AureaNexoInteriorCatalog.SampleInteriorWalkable(spec, spec.WalkMaxX + 5f, 0f, out _));
                Assert.IsFalse(AureaNexoInteriorCatalog.SampleInteriorWalkable(spec, 0f, spec.WalkMinZ - 5f, out _));
                Assert.IsFalse(AureaNexoInteriorCatalog.SampleInteriorWalkable(spec, float.NaN, 0f, out _));

                float tx = spec.WalkMaxX + 100f;
                float tz = spec.WalkMinZ - 100f;
                AureaNexoInteriorCatalog.ClampInteriorLocal(spec, ref tx, ref tz);
                Assert.AreEqual(spec.WalkMaxX - 0.65f, tx, 0.001f);
                Assert.AreEqual(spec.WalkMinZ + 0.65f, tz, 0.001f);
                Assert.IsTrue(AureaNexoInteriorCatalog.SampleInteriorWalkable(spec, tx, tz, out _));

                float lx = spec.WalkMinX - 10f;
                float lz = spec.WalkMaxZ + 10f;
                AureaNexoInteriorCatalog.ClampInteriorLocal(spec, ref lx, ref lz, 0.65f);
                Assert.AreEqual(spec.WalkMinX + 0.65f, lx, 0.001f);
                Assert.AreEqual(spec.WalkMaxZ - 0.65f, lz, 0.001f);
                Assert.IsTrue(AureaNexoInteriorCatalog.SampleInteriorWalkable(spec, lx, lz, out _));

                // Margem maior que metade da sala colapsa ao centro sem inverter min/max
                float mx = spec.WalkMaxX + 20f;
                float mz = spec.WalkMinZ - 20f;
                AureaNexoInteriorCatalog.ClampInteriorLocal(spec, ref mx, ref mz, 999f);
                Assert.AreEqual(0.5f * (spec.WalkMinX + spec.WalkMaxX), mx, 0.001f);
                Assert.AreEqual(0.5f * (spec.WalkMinZ + spec.WalkMaxZ), mz, 0.001f);
                Assert.IsTrue(AureaNexoInteriorCatalog.SampleInteriorWalkable(spec, mx, mz, out _));
            }
        }

        [Test]
        public void AllUiStrings_ContainZeroForbiddenUnicodeIconsOrEmojis()
        {
            var violations = new List<string>();
            foreach (var spec in AureaNexoInteriorCatalog.GetAll())
            {
                CheckText(spec.InteriorId, "DisplayNamePt", spec.DisplayNamePt, violations);
                CheckText(spec.InteriorId, "DisplayNameEn", spec.DisplayNameEn, violations);
                CheckText(spec.InteriorId, "DistrictBannerPt", spec.DistrictBannerPt, violations);
                CheckText(spec.InteriorId, "DistrictBannerEn", spec.DistrictBannerEn, violations);
                CheckText(spec.InteriorId, "ConsolePromptPt", spec.ConsolePromptPt, violations);
                CheckText(spec.InteriorId, "ConsolePromptEn", spec.ConsolePromptEn, violations);
            }

            Assert.IsEmpty(violations,
                "Glifos/emojis proibidos em AureaNexoInteriorCatalog:\n" + string.Join("\n", violations));
        }

        private static float Dist2D(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx;
            float dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private static void CheckText(string interiorId, string field, string value, List<string> violations)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(value), $"{interiorId}.{field} nao pode ser vazio.");
            for (int i = 0; i < value.Length; i++)
            {
                int cp = char.IsHighSurrogate(value, i) && i + 1 < value.Length && char.IsLowSurrogate(value, i + 1)
                    ? char.ConvertToUtf32(value, i++)
                    : value[i];
                if (IsForbiddenIconCodePoint(cp))
                    violations.Add($"{interiorId}.{field} U+{cp:X4}");
            }
        }
    }
}
