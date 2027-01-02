using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Security;
using UnityEngine;

namespace PlanetDiscover.Backend
{
    [Serializable]
    public sealed class VpsGameCurrenciesDto
    {
        public int sovereigns;
        public int crystalDust;
        public int minerals;
        public int organicMatter;
        public int metals;
        public int destinyCrystals;
    }

    [Serializable]
    public sealed class VpsGameItemDto
    {
        public string itemId;
        public string name;
        public string category;
        public string rarity;
        public string quality;
        public int quantity;
        public int requiredLevel;
        public int bonusAtk;
        public int bonusMag;
        public int bonusDef;
        public bool isHistorical;
        public bool isGem;
        public string description;
    }

    [Serializable]
    public sealed class VpsGameEquippedDto
    {
        public string heroName;
        public string slot;
        public string itemId;
        public string name;
        public string category;
        public string rarity;
        public int bonusAtk;
        public int bonusMag;
        public int bonusDef;
        public bool isHistorical;
        public List<string> socketedGems = new List<string>();
    }

    [Serializable]
    public sealed class VpsGameHeroDto
    {
        public string unitId;
        public string name;
        public string className;
        public int level;
        public int combatPower;
        public int hp;
        public int maxHp;
        public int mp;
        public int maxMp;
        public bool isReserve;
    }

    [Serializable]
    public sealed class VpsGameShipDto
    {
        public string instanceId;
        public string shipId;
        public string name;
        public string shipClass;
        public string wingRole;
        public int upgradeLevel;
        public bool deployed;
        public int kills;
    }

    [Serializable]
    public sealed class VpsGamePlanetDto
    {
        public string planetId;
        public string name;
        public int colonyLevel;
        public bool isFirstBase;
        public string defendingArchonGeneralId;
    }

    [Serializable]
    public sealed class VpsGameProfilePayload
    {
        public string heroName;
        public int heroLevel;
        public string heroClass;
        public int combatPower;
        public string planetName;
        public string locationLabel;
        public int cosmicDay;
        public int stamina;
        public int maxStamina;
        public int conqueredPlanetsCount;
        public bool secretPlanetAetherUnlocked;
        public bool terraNovaConquered;
        public string defendingArchonGeneralId;
        public string sourceSlot;
        public VpsGameCurrenciesDto currencies = new VpsGameCurrenciesDto();
        public List<VpsGameItemDto> items = new List<VpsGameItemDto>();
        public List<VpsGameEquippedDto> equipped = new List<VpsGameEquippedDto>();
        public List<VpsGameItemDto> gems = new List<VpsGameItemDto>();
        public List<VpsGameHeroDto> squad = new List<VpsGameHeroDto>();
        public List<VpsGameHeroDto> reserveSquad = new List<VpsGameHeroDto>();
        public List<VpsGameShipDto> ships = new List<VpsGameShipDto>();
        public List<VpsGamePlanetDto> planets = new List<VpsGamePlanetDto>();
    }

    [Serializable]
    public sealed class VpsGameProfileSyncResponseDto
    {
        public bool ok;
        public string error;
        public string syncedAt;
    }

    [Serializable]
    public sealed class VpsClaimedGrantsDto
    {
        public int sovereigns;
        public int minerals;
        public int organic;
    }

    [Serializable]
    public sealed class VpsPortalTitleDto
    {
        public string titleId;
        public string label;
        public string unlockedAt;
    }

    [Serializable]
    public sealed class VpsClaimEntitlementsResponseDto
    {
        public bool ok;
        public string error;
        public int claimedCount;
        public string deliveredAt;
        public List<string> orderIds = new List<string>();
        public List<string> receiptCodes = new List<string>();
        public VpsClaimedGrantsDto grants = new VpsClaimedGrantsDto();
        public List<VpsPortalTitleDto> titles = new List<VpsPortalTitleDto>();
    }

    /// <summary>
    /// Extrai um resumo completo e legível (Soberanos, Cristais/Pó de Estrela, Minerais, Matéria Orgânica,
    /// Metais, Mochila, Equipamentos, Gemas, Esquadrão, Naves e Planetas) tanto de um save cifrado (ENC1/CHK1)
    /// quanto de uma GameSession ativa, para alimentar o Dashboard do Usuário no Portal Launcher.
    /// </summary>
    public static class GameProfileSummaryBuilder
    {
        [Serializable]
        private sealed class SaveLightSnapshot
        {
            public string LocationLabel;
            public string CurrentSaveLocationLabel;
            public bool SecretPlanetAetherUnlocked;
            public int Stamina = 100;
            public int CrystalDust;
            public InventorySystem Inventory;
            public ResourceMineSystem ResourceMine;
            public HangarFleetManager Hangar;
            public PlanetConquestManager PlanetConquest;
            public List<CombatUnitState> Squad = new List<CombatUnitState>();
            public List<CombatUnitState> ReserveSquad = new List<CombatUnitState>();
        }

        public static VpsGameProfilePayload TryBuildFromRaw(string raw, string slot, VpsSaveMetaDto meta = null)
        {
            try
            {
                string json = TryExtractJson(raw, slot);
                if (string.IsNullOrEmpty(json)) return null;
                var snap = JsonUtility.FromJson<SaveLightSnapshot>(json);
                if (snap == null) return null;
                string loc = !string.IsNullOrWhiteSpace(meta?.locationLabel) ? meta.locationLabel
                    : !string.IsNullOrWhiteSpace(snap.LocationLabel) ? snap.LocationLabel
                    : (snap.CurrentSaveLocationLabel ?? "");

                return BuildCore(
                    snap.Inventory,
                    snap.ResourceMine,
                    snap.Hangar,
                    snap.PlanetConquest,
                    snap.Squad,
                    snap.ReserveSquad,
                    snap.CrystalDust,
                    snap.Stamina,
                    100,
                    1,
                    loc,
                    loc,
                    slot ?? "",
                    snap.SecretPlanetAetherUnlocked);
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static VpsGameProfilePayload BuildFromSession(GameSession session, string sourceSlot = "")
        {
            if (session == null) return null;
            string planetName = session.ActivePlanet != null ? session.ActivePlanet.Name : "";
            string location = !string.IsNullOrWhiteSpace(session.CurrentSaveLocationLabel)
                ? session.CurrentSaveLocationLabel
                : planetName;
            int cosmicDay = session.Clock != null ? Math.Max(1, session.Clock.Day) : 1;
            return BuildCore(
                session.Inventory,
                session.ResourceMine,
                session.Hangar,
                session.PlanetConquest,
                session.PlayerSquad,
                session.ReserveSquad,
                session.CrystalDust,
                session.Stamina,
                session.MaxStamina,
                cosmicDay,
                planetName,
                location,
                sourceSlot,
                session.SecretPlanetAetherUnlocked);
        }

        private static VpsGameProfilePayload BuildCore(
            InventorySystem inv,
            ResourceMineSystem mine,
            HangarFleetManager hangar,
            PlanetConquestManager conquest,
            List<CombatUnitState> squad,
            List<CombatUnitState> reserveSquad,
            int crystalDust,
            int stamina,
            int maxStamina,
            int cosmicDay,
            string planetName,
            string locationLabel,
            string sourceSlot,
            bool secretPlanetAetherUnlocked = false)
        {
            string activeGeneralId = "";
            if (conquest != null && conquest.Records != null && !string.IsNullOrWhiteSpace(conquest.ActiveConquestPlanetId))
            {
                var activeRec = conquest.GetRecord(conquest.ActiveConquestPlanetId);
                if (activeRec != null && !string.IsNullOrWhiteSpace(activeRec.DefendingArchonGeneralId))
                    activeGeneralId = activeRec.DefendingArchonGeneralId;
            }
            var payload = new VpsGameProfilePayload
            {
                planetName = planetName ?? "",
                locationLabel = locationLabel ?? "",
                cosmicDay = Math.Max(1, cosmicDay),
                stamina = Math.Max(0, stamina),
                maxStamina = Math.Max(1, maxStamina),
                secretPlanetAetherUnlocked = secretPlanetAetherUnlocked,
                terraNovaConquered = conquest != null && (conquest.TerraNovaConquered || conquest.IsPlanetConquered(PlanetConquestManager.RecommendedFirstBasePlanetId)),
                defendingArchonGeneralId = activeGeneralId,
                sourceSlot = sourceSlot ?? "",
            };

            int invMinerals = inv != null ? inv.GetCount("res_minerals") : 0;
            int invOrganic = inv != null ? inv.GetCount("res_organic") : 0;
            int invMetals = inv != null ? inv.GetCount("res_metals") : 0;

            payload.currencies = new VpsGameCurrenciesDto
            {
                sovereigns = inv != null ? Math.Max(0, inv.Gold) : 0,
                crystalDust = Math.Max(0, crystalDust),
                minerals = Math.Max(0, (mine != null ? mine.Minerals : 0) + invMinerals),
                organicMatter = Math.Max(0, (mine != null ? mine.OrganicMatter : 0) + invOrganic),
                metals = Math.Max(0, (mine != null ? mine.Metals : 0) + invMetals),
                destinyCrystals = 0,
            };

            int gemAndCrystalCount = 0;

            // Inventário completo da mochila (itens, armas, armaduras, consumíveis, recursos, gemas e cristais)
            if (inv != null && inv.Stacks != null)
            {
                for (int i = 0; i < inv.Stacks.Count && payload.items.Count < 350; i++)
                {
                    var st = inv.Stacks[i];
                    if (st == null || string.IsNullOrEmpty(st.ItemId) || st.Quantity <= 0) continue;
                    var def = ItemCatalog.Get(st.ItemId);
                    bool isGem = IsGemOrCrystal(st.ItemId, def);
                    var dto = BuildInventoryItemDto(st.ItemId, def, st.Quality, st.Quantity, isGem);
                    payload.items.Add(dto);
                    if (isGem)
                    {
                        payload.gems.Add(dto);
                        gemAndCrystalCount += st.Quantity;
                    }
                }
            }

            // Armazenamento exclusivo da Fazenda (sementes, colheitas, produtos animais e insumos agrícolas/pecuários)
            if (inv != null && inv.FarmStacks != null)
            {
                for (int i = 0; i < inv.FarmStacks.Count && payload.items.Count < 350; i++)
                {
                    var st = inv.FarmStacks[i];
                    if (st == null || string.IsNullOrEmpty(st.ItemId) || st.Quantity <= 0) continue;
                    var def = ItemCatalog.Get(st.ItemId) ?? ItemCatalog.Get(st.ItemId.ToLowerInvariant());
                    string canonicalId = def != null && !string.IsNullOrEmpty(def.Id) ? def.Id : st.ItemId;
                    bool isGem = IsGemOrCrystal(canonicalId, def);
                    var dto = BuildInventoryItemDto(canonicalId, def, st.Quality, st.Quantity, isGem);
                    payload.items.Add(dto);
                    if (isGem)
                    {
                        payload.gems.Add(dto);
                        gemAndCrystalCount += st.Quantity;
                    }
                }
            }

            // Armazenamento exclusivo de Itens Históricos / Únicos de Missão (peso 0 / espaço 0)
            if (inv != null && inv.HistoricalStacks != null)
            {
                for (int i = 0; i < inv.HistoricalStacks.Count && payload.items.Count < 350; i++)
                {
                    var st = inv.HistoricalStacks[i];
                    if (st == null || string.IsNullOrEmpty(st.ItemId) || st.Quantity <= 0) continue;
                    var def = ItemCatalog.Get(st.ItemId) ?? ItemCatalog.Get(st.ItemId.ToLowerInvariant());
                    string canonicalId = def != null && !string.IsNullOrEmpty(def.Id) ? def.Id : st.ItemId;
                    bool isGem = IsGemOrCrystal(canonicalId, def);
                    var dto = BuildInventoryItemDto(canonicalId, def, st.Quality, st.Quantity, isGem);
                    payload.items.Add(dto);
                    if (isGem)
                    {
                        payload.gems.Add(dto);
                        gemAndCrystalCount += st.Quantity;
                    }
                }
            }

            // Pets companheiros fora da mochila (OwnedPetIds, peso 0 / espaço 0)
            if (inv != null && inv.OwnedPetIds != null && inv.OwnedPetIds.Count > 0)
            {
                var petCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                var petOrder = new List<string>();
                for (int i = 0; i < inv.OwnedPetIds.Count; i++)
                {
                    string rawId = inv.OwnedPetIds[i];
                    if (string.IsNullOrWhiteSpace(rawId)) continue;
                    string trimmed = rawId.Trim();
                    var def = ItemCatalog.Get(trimmed);
                    if (def != null && !HistoricalItemRules.IsPet(def)) continue;
                    string canonicalId = def != null && !string.IsNullOrEmpty(def.Id) ? def.Id : trimmed;
                    if (petCounts.TryGetValue(canonicalId, out int existingCount))
                    {
                        petCounts[canonicalId] = existingCount + 1;
                    }
                    else
                    {
                        petOrder.Add(canonicalId);
                        petCounts[canonicalId] = 1;
                    }
                }
                petOrder.Sort(StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < petOrder.Count; i++)
                {
                    string petId = petOrder[i];
                    int count = petCounts[petId];
                    if (count <= 0) continue;

                    VpsGameItemDto existingDto = null;
                    for (int j = 0; j < payload.items.Count; j++)
                    {
                        if (string.Equals(payload.items[j].itemId, petId, StringComparison.OrdinalIgnoreCase))
                        {
                            existingDto = payload.items[j];
                            break;
                        }
                    }
                    if (existingDto != null)
                    {
                        existingDto.quantity += count;
                        continue;
                    }
                    if (payload.items.Count >= 350) break;

                    var def = ItemCatalog.Get(petId);
                    payload.items.Add(new VpsGameItemDto
                    {
                        itemId = petId,
                        name = def != null && !string.IsNullOrEmpty(def.Name) ? def.Name : petId,
                        category = def != null ? ResolveCategoryLabel(def, false) : "Pet",
                        rarity = ResolveRarityLabel(def),
                        quality = ItemQuality.Normal.ToString(),
                        quantity = count,
                        requiredLevel = def != null ? Math.Max(1, def.RequiredLevel) : 1,
                        bonusAtk = def != null ? def.BonusAtk : 0,
                        bonusMag = def != null ? def.BonusMag : 0,
                        bonusDef = def != null ? def.BonusDef : 0,
                        isHistorical = def != null && def.IsHistorical,
                        isGem = false,
                        description = def != null && !string.IsNullOrEmpty(def.Description)
                            ? (def.Description.Length > 160 ? def.Description.Substring(0, 160) : def.Description)
                            : "",
                    });
                }
            }

            // Esquadrão ativo + reserva + equipamentos vestidos e gemas engastadas
            AppendUnits(squad, isReserve: false, payload, ref gemAndCrystalCount);
            AppendUnits(reserveSquad, isReserve: true, payload, ref gemAndCrystalCount);

            payload.currencies.destinyCrystals = gemAndCrystalCount;

            if (payload.squad.Count > 0)
            {
                var leader = payload.squad[0];
                payload.heroName = leader.name;
                payload.heroLevel = leader.level;
                payload.heroClass = leader.className;
                payload.combatPower = leader.combatPower;
            }
            else
            {
                payload.heroName = "Explorador";
                payload.heroLevel = 1;
            }

            // Naves da Frota (BattleFleet + CombatShips)
            if (hangar != null)
            {
                if (hangar.BattleFleet != null)
                {
                    for (int i = 0; i < hangar.BattleFleet.Count && payload.ships.Count < 60; i++)
                    {
                        var ship = hangar.BattleFleet[i];
                        if (ship == null) continue;
                        payload.ships.Add(new VpsGameShipDto
                        {
                            instanceId = ship.InstanceId ?? "",
                            shipId = ship.ShipCatalogId ?? "",
                            name = !string.IsNullOrWhiteSpace(ship.CustomCallsign) ? ship.CustomCallsign : (ship.ShipCatalogId ?? "Nave ANU"),
                            shipClass = ship.WingRole.ToString(),
                            wingRole = ship.WingRole.ToString(),
                            upgradeLevel = Math.Max(1, ship.UpgradeLevel),
                            deployed = ship.DeployedInSpaceFleet,
                            kills = Math.Max(0, ship.TotalKills),
                        });
                    }
                }
                if (hangar.CombatShips != null)
                {
                    for (int i = 0; i < hangar.CombatShips.Count && payload.ships.Count < 60; i++)
                    {
                        var ship = hangar.CombatShips[i];
                        if (ship == null || ship.IsDestroyed) continue;
                        payload.ships.Add(new VpsGameShipDto
                        {
                            instanceId = ship.ShipId ?? "",
                            shipId = ship.ShipId ?? "",
                            name = !string.IsNullOrWhiteSpace(ship.Name) ? ship.Name : (ship.ShipId ?? "Nave de Combate"),
                            shipClass = ship.Role.ToString(),
                            wingRole = ship.Role.ToString(),
                            upgradeLevel = Math.Max(1, ship.UpgradeTier),
                            deployed = ship.AssignedToMarshalFleet,
                            kills = Math.Max(0, ship.BattlesWon),
                        });
                    }
                }
            }

            // Planetas conquistados
            if (conquest != null && conquest.Records != null)
            {
                for (int i = 0; i < conquest.Records.Count && payload.planets.Count < 40; i++)
                {
                    var rec = conquest.Records[i];
                    if (rec == null || !rec.IsConquered) continue;
                    payload.planets.Add(new VpsGamePlanetDto
                    {
                        planetId = rec.PlanetId ?? "",
                        name = rec.PlanetId ?? "",
                        colonyLevel = Math.Max(1, rec.ColonyLevel),
                        isFirstBase = rec.IsFirstBase,
                        defendingArchonGeneralId = rec.DefendingArchonGeneralId ?? "",
                    });
                }
                payload.conqueredPlanetsCount = payload.planets.Count;
            }

            return payload;
        }

        private static void AppendUnits(
            List<CombatUnitState> units,
            bool isReserve,
            VpsGameProfilePayload payload,
            ref int gemAndCrystalCount)
        {
            if (units == null) return;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null) continue;
                string classLabel = !string.IsNullOrWhiteSpace(u.ArcanaClassId)
                    ? u.ArcanaClassId
                    : u.ActiveJob.ToString();
                var heroDto = new VpsGameHeroDto
                {
                    unitId = u.UnitId ?? "",
                    name = !string.IsNullOrWhiteSpace(u.Name) ? u.Name : "Herói",
                    className = classLabel,
                    level = Math.Max(1, u.Level),
                    combatPower = CombatPowerCalculator.Compute(u),
                    hp = Math.Max(0, u.CurrentHp),
                    maxHp = Math.Max(1, u.MaxHp),
                    mp = Math.Max(0, u.CurrentMp),
                    maxMp = Math.Max(0, u.MaxMp),
                    isReserve = isReserve,
                };
                if (isReserve) payload.reserveSquad.Add(heroDto);
                else payload.squad.Add(heroDto);

                AddEquipped(payload.equipped, u, "Arma Principal", EquipmentSlot.Weapon, u.EquippedWeaponId, ref gemAndCrystalCount);
                AddEquipped(payload.equipped, u, "Mão Esquerda", EquipmentSlot.Shield, u.EquippedShieldOrOffhandId, ref gemAndCrystalCount);
                AddEquipped(payload.equipped, u, "Armadura", EquipmentSlot.Armor, u.EquippedArmorId, ref gemAndCrystalCount);
                AddEquipped(payload.equipped, u, "Cabeça", EquipmentSlot.Headpiece, u.EquippedHeadpieceId, ref gemAndCrystalCount);
                AddEquipped(payload.equipped, u, "Luvas", EquipmentSlot.Gloves, u.EquippedGlovesId, ref gemAndCrystalCount);
                AddEquipped(payload.equipped, u, "Pernas", EquipmentSlot.LegShinKnee, u.EquippedLegShinKneeId, ref gemAndCrystalCount);
                AddEquipped(payload.equipped, u, "Botas", EquipmentSlot.Feet, u.EquippedFeetId, ref gemAndCrystalCount);
                AddEquipped(payload.equipped, u, "Colar", EquipmentSlot.Necklace, u.EquippedNecklaceId, ref gemAndCrystalCount);
                AddEquipped(payload.equipped, u, "Anel 1", EquipmentSlot.Ring, u.EquippedRingId, ref gemAndCrystalCount);
                AddEquipped(payload.equipped, u, "Anel 2", EquipmentSlot.Ring2, u.EquippedRing2Id, ref gemAndCrystalCount);
                AddEquipped(payload.equipped, u, "Pet Companheiro", EquipmentSlot.Pet, u.EquippedPetId, ref gemAndCrystalCount);
            }
        }

        private static void AddEquipped(
            List<VpsGameEquippedDto> target,
            CombatUnitState unit,
            string slotLabel,
            EquipmentSlot slotEnum,
            string itemId,
            ref int gemAndCrystalCount)
        {
            if (unit == null || string.IsNullOrEmpty(itemId) || target.Count >= 160) return;
            var def = ItemCatalog.Get(itemId);
            var socketed = new List<string>();
            if (unit.SocketedGems != null)
            {
                for (int i = 0; i < unit.SocketedGems.Count; i++)
                {
                    var g = unit.SocketedGems[i];
                    if (g == null || string.IsNullOrEmpty(g.GemItemId)) continue;
                    bool match = (!string.IsNullOrEmpty(g.HostItemId) && string.Equals(g.HostItemId, itemId, StringComparison.OrdinalIgnoreCase))
                                 || (string.IsNullOrEmpty(g.HostItemId) && g.Slot == slotEnum);
                    if (!match) continue;
                    var gemDef = ItemCatalog.Get(g.GemItemId);
                    socketed.Add(gemDef != null && !string.IsNullOrEmpty(gemDef.Name) ? gemDef.Name : g.GemItemId);
                    gemAndCrystalCount++;
                }
            }
            target.Add(new VpsGameEquippedDto
            {
                heroName = !string.IsNullOrWhiteSpace(unit.Name) ? unit.Name : "Herói",
                slot = slotLabel,
                itemId = itemId,
                name = def != null && !string.IsNullOrEmpty(def.Name) ? def.Name : itemId,
                category = ResolveCategoryLabel(def, false),
                rarity = ResolveRarityLabel(def),
                bonusAtk = def != null ? UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusAtk, unit.Level) : 0,
                bonusMag = def != null ? UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusMag, unit.Level) : 0,
                bonusDef = def != null ? UniqueWeaponScalingSystem.ScaleIntBonus(def, def.BonusDef, unit.Level) : 0,
                isHistorical = def != null && def.IsHistorical,
                socketedGems = socketed,
            });
        }

        private static bool IsGemOrCrystal(string itemId, ItemDefinition def)
        {
            if (!string.IsNullOrEmpty(itemId))
            {
                string low = itemId.ToLowerInvariant();
                if (low.StartsWith("gem_") || low.Contains("crystal") || low.Contains("cristal"))
                    return true;
            }
            return def != null && (def.Name != null && (def.Name.IndexOf("Gema", StringComparison.OrdinalIgnoreCase) >= 0
                                                        || def.Name.IndexOf("Cristal", StringComparison.OrdinalIgnoreCase) >= 0));
        }

        private static VpsGameItemDto BuildInventoryItemDto(
            string itemId,
            ItemDefinition def,
            ItemQuality quality,
            int quantity,
            bool isGem)
        {
            return new VpsGameItemDto
            {
                itemId = itemId,
                name = def != null && !string.IsNullOrEmpty(def.Name) ? def.Name : itemId,
                category = ResolveCategoryLabel(def, isGem),
                rarity = ResolveRarityLabel(def),
                quality = quality.ToString(),
                quantity = quantity,
                requiredLevel = def != null ? Math.Max(1, def.RequiredLevel) : 1,
                bonusAtk = def != null ? def.BonusAtk : 0,
                bonusMag = def != null ? def.BonusMag : 0,
                bonusDef = def != null ? def.BonusDef : 0,
                isHistorical = def != null && def.IsHistorical,
                isGem = isGem,
                description = def != null && !string.IsNullOrEmpty(def.Description)
                    ? (def.Description.Length > 160 ? def.Description.Substring(0, 160) : def.Description)
                    : "",
            };
        }

        private static string ResolveCategoryLabel(ItemDefinition def, bool isGem)
        {
            if (isGem) return "Gem";
            if (def == null) return "Misc";
            if (def.EquipSlot == EquipmentSlot.Pet) return "Pet";
            if (def.EquipSlot == EquipmentSlot.Weapon || def.EquipSlot == EquipmentSlot.Shield) return "Weapon";
            if (def.EquipSlot != EquipmentSlot.None) return "Armor";
            if (InventorySystem.IsFarmSupplyConsumable(def.Id))
            {
                if (string.Equals(def.Id, "item_animal_feed", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(def.Id, "item_medkit", StringComparison.OrdinalIgnoreCase))
                    return "Insumo Pecuário";
                return "Insumo Agrícola";
            }
            if (InventorySystem.IsShipFuelItem(def.Id))
                return "Combustível de Nave";
            return def.Category.ToString();
        }

        private static string ResolveRarityLabel(ItemDefinition def)
        {
            if (def == null) return "Normal";
            if (def.IsHistorical) return "Histórico";
            return def.RarityTier.ToString();
        }

        private static string TryExtractJson(string raw, string slot)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            if (raw.StartsWith("ENC1:", StringComparison.Ordinal))
                return CryptoVault.VerifyAndDecryptPayload(raw.Substring(5), out string json, slot) ? json : null;
            if (raw.StartsWith("CHK1:", StringComparison.Ordinal))
            {
                string acc = GemSaveManifestBuilder.CheckpointAccountIdProvider?.Invoke();
                if (string.IsNullOrWhiteSpace(acc)) acc = "DEFAULT_ACC";
                if (!CryptoVault.VerifyAndDecryptPayload(raw.Substring(5).Trim(), out string unwrapped, acc) || string.IsNullOrEmpty(unwrapped))
                    return null;
                string[] parts = unwrapped.Split(new[] { '|' }, 4);
                return parts.Length == 4 ? parts[3] : null;
            }
            string t = raw.TrimStart();
            return t.StartsWith("{", StringComparison.Ordinal) ? raw : null;
        }
    }

    /// <summary>Aplica compras resgatadas da Loja do Portal diretamente na sessão ativa do jogo.</summary>
    public static class PortalEntitlementsApplier
    {
        public static bool ApplyClaimedGrants(GameSession session, VpsClaimEntitlementsResponseDto response, out string summaryMessage)
        {
            summaryMessage = string.Empty;
            if (session == null || response == null || !response.ok || response.claimedCount <= 0 || response.grants == null)
                return false;

            int sob = Math.Max(0, response.grants.sovereigns);
            int min = Math.Max(0, response.grants.minerals);
            int org = Math.Max(0, response.grants.organic);

            if (sob > 0 && session.Inventory != null)
            {
                long nextGold = (long)session.Inventory.Gold + sob;
                session.Inventory.Gold = nextGold > int.MaxValue ? int.MaxValue : (int)nextGold;
            }
            if (min > 0 && session.ResourceMine != null)
                session.ResourceMine.AddResource(PlanetResourceType.Minerals, min, session.Inventory);
            if (org > 0 && session.ResourceMine != null)
                session.ResourceMine.AddResource(PlanetResourceType.OrganicMatter, org, session.Inventory);

            var parts = new List<string>();
            if (sob > 0) parts.Add($"+{sob:N0} Soberanos");
            if (min > 0) parts.Add($"+{min:N0} Minerais");
            if (org > 0) parts.Add($"+{org:N0} Mat. Orgânica");
            summaryMessage = parts.Count > 0
                ? $"Compra do Portal entregue no jogo: {string.Join(" · ", parts)}!"
                : "Compra do Portal sincronizada com sucesso!";

            session.Log(summaryMessage);
            session.NotifyStateChanged();
            session.TryAutoPersistActiveCampaignSlot();
            return true;
        }
    }
}
