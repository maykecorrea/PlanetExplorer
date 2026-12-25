using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes das correções de troca de personagem ([TAB]), morte/rewind, EnmityTable,
    /// equipamentos na Reserva e EnsureProtagonistStarterGear após salvar com líder trocado.
    /// </summary>
    public class PartySwitchBodyMapAndDeathLogicTests
    {
        [Test]
        public void EnmityTable_SwapUnitIds_SwapsBothAndSingleSidedEntries()
        {
            var table = new EnmityTable();
            table.AddEnmity("hero", 400f, 900f);
            table.AddEnmity("partner", 100f, 200f);

            table.SwapUnitIds("hero", "partner");
            Assert.AreEqual("partner", table.GetTopHateUnitId());
            Assert.AreEqual(100f, table.GetOrCreate("hero").CumulativeEnmity, 0.01f);
            Assert.AreEqual(200f, table.GetOrCreate("hero").VolatileEnmity, 0.01f);
            Assert.AreEqual(400f, table.GetOrCreate("partner").CumulativeEnmity, 0.01f);
            Assert.AreEqual(900f, table.GetOrCreate("partner").VolatileEnmity, 0.01f);

            var single = new EnmityTable();
            single.AddEnmity("hero", 500f, 0f);
            single.SwapUnitIds("hero", "partner");
            Assert.AreEqual("partner", single.GetTopHateUnitId());
            Assert.IsFalse(single.Entries.Any(e => e.UnitId == "hero"), "Entrada vazia antiga deve ser removida no swap unilateral.");
        }

        [Test]
        public void EquipAndUnequip_WorkForReserveSquadUnit_WithoutLosingOrDuplicatingItems()
        {
            var session = new GameSession();
            var reserveUnit = new CombatUnitState
            {
                UnitId = "party_reserve_test",
                Name = "Reserva Teste",
                IsPlayerTeam = true,
                Level = 10,
                BaseMaxHp = 200,
                CurrentHp = 200
            };
            session.ReserveSquad.Add(reserveUnit);

            var weaponDef = ItemCatalog.All.FirstOrDefault(d =>
                d != null
                && d.Category == ItemCategory.Equipment
                && d.EquipSlot == EquipmentSlot.Weapon
                && !d.IsTwoHanded
                && !string.IsNullOrEmpty(d.Id));
            Assert.IsNotNull(weaponDef, "Deve existir ao menos uma arma de 1 mão no catálogo.");

            int beforeCount = session.Inventory.GetCount(weaponDef.Id);
            session.Inventory.AddItem(weaponDef.Id, 1);

            var equipRes = session.EquipUnitItem(reserveUnit.UnitId, weaponDef.Id);
            Assert.IsTrue(equipRes.Ok, $"Equipar unidade da Reserva deve funcionar: {equipRes.Message}");
            Assert.AreEqual(weaponDef.Id, reserveUnit.EquippedWeaponId);
            Assert.AreEqual(beforeCount, session.Inventory.GetCount(weaponDef.Id));

            var unequipRes = session.UnequipUnitSlot(reserveUnit.UnitId, EquipmentSlot.Weapon);
            Assert.IsTrue(unequipRes.Ok, $"Desequipar unidade da Reserva deve funcionar: {unequipRes.Message}");
            Assert.IsTrue(string.IsNullOrEmpty(reserveUnit.EquippedWeaponId));
            Assert.AreEqual(beforeCount + 1, session.Inventory.GetCount(weaponDef.Id));
        }

        [Test]
        public void EnsureProtagonistStarterGear_TargetsActualProtagonist_WhenValeriusIsLeader()
        {
            var session = new GameSession();
            var protagonist = session.PlayerSquad[0];
            protagonist.EquippedWeaponId = "";
            protagonist.EquippedShieldOrOffhandId = "";
            protagonist.EquippedPetId = "";
            protagonist.WeaponManuallyUnequipped = false;
            protagonist.OffhandManuallyUnequipped = false;

            var valerius = new CombatUnitState
            {
                UnitId = "party_valerius",
                Name = "Valerius Korr",
                IsPlayerTeam = true,
                BaseLineageId = "grao_arquiteto_lamina",
                ArcanaClassId = "grao_arquiteto_lamina",
                BaseMaxHp = 300,
                CurrentHp = 300,
                EquippedWeaponId = "",
                EquippedShieldOrOffhandId = "",
                EquippedPetId = ""
            };
            session.PlayerSquad.Insert(0, valerius);

            // Remove quaisquer cópias de escudo/espada/pet da mochila ou outros membros para acionar o restore do starter gear
            foreach (var st in session.Inventory.Stacks.Where(s => s != null && ItemCatalog.Get(s.ItemId) is ItemDefinition def && (def.EquipSlot == EquipmentSlot.Shield || def.EquipSlot == EquipmentSlot.Pet)).ToList())
                session.Inventory.RemoveItem(st.ItemId, st.Quantity);
            session.Inventory.RemoveItem(DestinyCrystalGems.SwordOfDestinyItemId, 99);
            session.Inventory.RemoveItem(GameSession.StarterShieldItemId, 99);
            session.Inventory.RemoveItem(GameSession.StarterPetItemId, 99);

            session.EnsureProtagonistStarterGear();

            Assert.IsTrue(string.IsNullOrEmpty(valerius.EquippedWeaponId), "Valerius não pode receber Espada do Destino do protagonista.");
            Assert.IsTrue(string.IsNullOrEmpty(valerius.EquippedShieldOrOffhandId), "Valerius não pode receber Escudo do Destino do protagonista.");
            Assert.IsTrue(string.IsNullOrEmpty(valerius.EquippedPetId), "Valerius não pode receber Pet inicial do protagonista.");
            Assert.AreEqual(DestinyCrystalGems.SwordOfDestinyItemId, protagonist.EquippedWeaponId);
            Assert.AreEqual(GameSession.StarterShieldItemId, protagonist.EquippedShieldOrOffhandId);
            Assert.AreEqual(GameSession.StarterPetItemId, protagonist.EquippedPetId);
        }

        [Test]
        public void EnsureProtagonistStarterGear_WithConfiguredAvatar_AssignsPetToAvatar_NotSwappedLeader()
        {
            var session = new GameSession();
            session.Avatar.IsConfigured = true;
            session.Avatar.BodyPresetId = "M01";
            var avatarUnit = new CombatUnitState
            {
                UnitId = AvatarCustomizationData.AvatarLeaderUnitId,
                Name = "Herói Customizado",
                IsPlayerTeam = true,
                BaseMaxHp = 250,
                CurrentHp = 250,
                EquippedPetId = ""
            };
            var valerius = new CombatUnitState
            {
                UnitId = "party_valerius",
                Name = "Valerius Korr",
                IsPlayerTeam = true,
                BaseLineageId = "grao_arquiteto_lamina",
                ArcanaClassId = "grao_arquiteto_lamina",
                BaseMaxHp = 300,
                CurrentHp = 300,
                EquippedPetId = ""
            };
            session.PlayerSquad.Clear();
            session.PlayerSquad.Add(valerius);
            session.PlayerSquad.Add(avatarUnit);
            session.ReserveSquad.Clear();
            foreach (var st in session.Inventory.Stacks.Where(s => s != null && ItemCatalog.Get(s.ItemId) is ItemDefinition def && def.EquipSlot == EquipmentSlot.Pet).ToList())
                session.Inventory.RemoveItem(st.ItemId, st.Quantity);
            session.Inventory.RemoveItem(GameSession.StarterPetItemId, 99);

            session.EnsureProtagonistStarterGear();

            Assert.IsTrue(string.IsNullOrEmpty(valerius.EquippedPetId), "Pet inicial não deve cair no Valerius quando ele está em slot 0.");
            Assert.AreEqual(GameSession.StarterPetItemId, avatarUnit.EquippedPetId);
        }

        [Test]
        public void DeathRewind_RestoresCheckpointSquadOrder_AndPreservesItems()
        {
            var session = new GameSession();
            var hero = session.PlayerSquad[0];
            var valerius = new CombatUnitState
            {
                UnitId = "party_valerius",
                Name = "Valerius Korr",
                IsPlayerTeam = true,
                BaseLineageId = "grao_arquiteto_lamina",
                ArcanaClassId = "grao_arquiteto_lamina",
                BaseMaxHp = 300,
                CurrentHp = 300
            };
            session.PlayerSquad.Add(valerius);
            var weaponDef = ItemCatalog.All.First(d => d != null && d.Category == ItemCategory.Equipment && d.EquipSlot == EquipmentSlot.Weapon && !d.IsTwoHanded);
            session.Inventory.AddItem(weaponDef.Id, 1);
            int expectedTotal = session.Inventory.GetCount(weaponDef.Id);
            Assert.IsTrue(session.EquipUnitItem(valerius.UnitId, weaponDef.Id).Ok);
            session.RememberCheckpointSnapshot();

            // Após checkpoint: troca líder via [TAB] e simula morte total
            Assert.IsTrue(PartyLeaderSwitchRules.TryCycleNextAliveLeader(session.PlayerSquad, out _, out var switched, out _));
            Assert.AreEqual("party_valerius", switched.UnitId);

            bool rewound = session.TryRewindToLastCheckpoint(out _);
            Assert.IsTrue(rewound);
            Assert.AreEqual(hero.UnitId, session.PlayerSquad[0].UnitId, "Ordem do esquadrão deve voltar à do checkpoint.");
            var restoredVal = session.FindRosterUnit("party_valerius");
            Assert.IsNotNull(restoredVal);
            Assert.AreEqual(weaponDef.Id, restoredVal.EquippedWeaponId, "Equipamento do companheiro deve ser restaurado intacto.");
            Assert.AreEqual(expectedTotal - 1, session.Inventory.GetCount(weaponDef.Id), "Sem duplicação nem sumiço na mochila.");
        }

        [Test]
        public void ResolveMissingWorldBodyUnit_FindsKaelOrionOrSeasonalAlly_WithoutDuplicates()
        {
            var orion = new CombatUnitState
            {
                UnitId = AvatarCustomizationData.AvatarLeaderUnitId,
                Name = "Orion",
                BodyPresetId = "M03",
                IsPlayerTeam = true,
                BaseLineageId = "clone_soldado_vanguarda",
                ArcanaClassId = AvatarCustomizationData.StarterClassSucateiro,
                Level = 12,
                BaseMaxHp = 300,
                CurrentHp = 300
            };
            var valerius = new CombatUnitState
            {
                UnitId = "party_valerius",
                Name = "Valerius Korr",
                IsPlayerTeam = true,
                BaseLineageId = "grao_arquiteto_lamina",
                ArcanaClassId = "grao_arquiteto_lamina",
                Level = 7,
                BaseMaxHp = 200,
                CurrentHp = 200
            };
            var kaelPermanent = new CombatUnitState
            {
                UnitId = AvatarCustomizationData.CanonicalAllyUnitIdKael,
                Name = "Kael",
                IsCanonicalAlly = true,
                IsSeasonalEventMember = false,
                SeasonalEventId = GameSession.ProtagonistPartyEventId,
                IsPlayerTeam = true,
                BaseLineageId = ClassSkillBarAndCooldownSystem.ProtagonistClassId,
                ArcanaClassId = ClassSkillBarAndCooldownSystem.ProtagonistClassId,
                Level = 11,
                BaseMaxHp = 250,
                CurrentHp = 250
            };

            // Caso 1: [Orion, Valerius, Kael] -> Kael falta corpo e é priorizado
            var squad1 = new List<CombatUnitState> { orion, valerius, kaelPermanent };
            var missing1 = PartyLeaderSwitchRules.ResolveMissingWorldBodyUnit(squad1, orion.UnitId, valerius.UnitId, null);
            Assert.AreSame(kaelPermanent, missing1);

            // Todos os 3 mapeados -> nada falta
            Assert.IsNull(PartyLeaderSwitchRules.ResolveMissingWorldBodyUnit(squad1, orion.UnitId, valerius.UnitId, kaelPermanent.UnitId));

            // Caso 2: Kael sazonal/sem SeasonalEventId -> AINDA precisa ganhar corpo próprio (nunca some!)
            var kaelSeasonal = new CombatUnitState
            {
                UnitId = AvatarCustomizationData.CanonicalAllyUnitIdKael,
                Name = "Kael",
                IsCanonicalAlly = true,
                IsSeasonalEventMember = true,
                SeasonalEventId = "story_canonical_ally",
                IsPlayerTeam = true,
                BaseLineageId = ClassSkillBarAndCooldownSystem.ProtagonistClassId,
                ArcanaClassId = ClassSkillBarAndCooldownSystem.ProtagonistClassId,
                Level = 11,
                BaseMaxHp = 250,
                CurrentHp = 250
            };
            var squadSeasonal = new List<CombatUnitState> { orion, valerius, kaelSeasonal };
            Assert.AreSame(kaelSeasonal, PartyLeaderSwitchRules.ResolveMissingWorldBodyUnit(squadSeasonal, orion.UnitId, valerius.UnitId, null));

            // Caso 3: save carregado após TAB com [Kael, Valerius, Orion] -> Orion precisa ganhar o 3º corpo!
            var squadKaelFirst = new List<CombatUnitState> { kaelPermanent, valerius, orion };
            Assert.AreSame(orion, PartyLeaderSwitchRules.ResolveMissingWorldBodyUnit(squadKaelFirst, kaelPermanent.UnitId, valerius.UnitId, null));

            // Identidade de protagonista/aliado canônico nunca se mistura
            Assert.IsTrue(PartyLeaderSwitchRules.IsProtagonistUnit(orion));
            Assert.IsFalse(PartyLeaderSwitchRules.IsProtagonistUnit(kaelPermanent));
            Assert.IsTrue(PartyLeaderSwitchRules.IsCanonicalAllyUnit(kaelPermanent, out bool kaelFemale));
            Assert.IsFalse(kaelFemale);

            // IsUnitInRoster reconhece Ativo e Reserva, e só libera quem saiu do elenco inteiro
            var reserve = new List<CombatUnitState> { kaelPermanent };
            Assert.IsTrue(PartyLeaderSwitchRules.IsUnitInRoster(orion.UnitId, new List<CombatUnitState> { orion, valerius }, reserve));
            Assert.IsTrue(PartyLeaderSwitchRules.IsUnitInRoster(kaelPermanent.UnitId, new List<CombatUnitState> { orion, valerius }, reserve));
            Assert.IsFalse(PartyLeaderSwitchRules.IsUnitInRoster("party_removed", new List<CombatUnitState> { orion, valerius }, reserve));
        }

        [Test]
        public void ResolveUnitIsFemale_RespectsCanonicalAllyAndAvatarPreset_OverSessionFallback()
        {
            var kael = new CombatUnitState
            {
                UnitId = AvatarCustomizationData.CanonicalAllyUnitIdKael,
                Name = "Kael",
                IsCanonicalAlly = true,
                BodyPresetId = ""
            };
            var aelira = new CombatUnitState
            {
                UnitId = AvatarCustomizationData.CanonicalAllyUnitIdAelira,
                Name = "Aelira",
                IsCanonicalAlly = true,
                BodyPresetId = ""
            };
            var avatarMale = new CombatUnitState
            {
                UnitId = AvatarCustomizationData.AvatarLeaderUnitId,
                Name = "Orion",
                BodyPresetId = "M03"
            };
            var avatarFemale = new CombatUnitState
            {
                UnitId = AvatarCustomizationData.AvatarLeaderUnitId,
                Name = "Aurelia",
                BodyPresetId = "F02"
            };
            var legacyKael = new CombatUnitState
            {
                UnitId = "hero_lead",
                Name = "Kael",
                BodyPresetId = ""
            };

            Assert.IsFalse(PartyLeaderSwitchRules.ResolveUnitIsFemale(kael, fallbackHeroIsFemale: true), "Kael canônico em sessão feminina continua masculino (HERDEIRO DE ANU).");
            Assert.IsTrue(PartyLeaderSwitchRules.ResolveUnitIsFemale(aelira, fallbackHeroIsFemale: false), "Aelira canônica em sessão masculina continua feminina (HERDEIRA DE ANU).");
            Assert.IsFalse(PartyLeaderSwitchRules.ResolveUnitIsFemale(avatarMale, fallbackHeroIsFemale: true));
            Assert.IsTrue(PartyLeaderSwitchRules.ResolveUnitIsFemale(avatarFemale, fallbackHeroIsFemale: false));
            Assert.IsFalse(PartyLeaderSwitchRules.ResolveUnitIsFemale(legacyKael, fallbackHeroIsFemale: true));
            Assert.IsTrue(PartyLeaderSwitchRules.ResolveUnitIsFemale(null, fallbackHeroIsFemale: true));
            Assert.IsFalse(PartyLeaderSwitchRules.ResolveUnitIsFemale(null, fallbackHeroIsFemale: false));
        }

        [Test]
        public void CanCompleteControlledSwap_RejectsSilentMismatchWhenBodyMapActive()
        {
            Assert.IsFalse(
                PlanetDiscover.Presentation.Party.PartyBodySwapRules.CanCompleteControlledSwap(
                    bodiesAlreadyRotated: false,
                    hasBodyMap: true,
                    heroBodyIsNewLeader: false,
                    partnerBodyIsNewLeader: false,
                    extraBodyIsNewLeader: false),
                "Com mapa de corpos ativo, não deve trocar a HUD se nenhum corpo 3D pertencer ao novo líder.");
            Assert.IsTrue(
                PlanetDiscover.Presentation.Party.PartyBodySwapRules.CanCompleteControlledSwap(false, true, true, false, false));
            Assert.IsTrue(
                PlanetDiscover.Presentation.Party.PartyBodySwapRules.CanCompleteControlledSwap(false, true, false, true, false));
            Assert.IsTrue(
                PlanetDiscover.Presentation.Party.PartyBodySwapRules.CanCompleteControlledSwap(false, true, false, false, true));
            Assert.IsTrue(
                PlanetDiscover.Presentation.Party.PartyBodySwapRules.CanCompleteControlledSwap(true, true, false, false, false));
            Assert.IsTrue(
                PlanetDiscover.Presentation.Party.PartyBodySwapRules.CanCompleteControlledSwap(false, false, false, false, false));
        }

        [Test]
        public void ZeroGDreadlockPhysics_SafeTanh_NeverProducesNaNOrInfinity()
        {
            float[] inputs = { float.NaN, float.NegativeInfinity, -1000f, -50f, -10f, -1f, 0f, 1f, 10f, 43.22f, 50f, 1000f, float.PositiveInfinity };
            for (int i = 0; i < inputs.Length; i++)
            {
                float y = PlanetDiscover.Presentation.ZeroGDreadlockPhysics.SafeTanh(inputs[i]);
                Assert.IsFalse(float.IsNaN(y), $"SafeTanh({inputs[i]}) retornou NaN");
                Assert.IsFalse(float.IsInfinity(y), $"SafeTanh({inputs[i]}) retornou Infinity");
                Assert.That(y, Is.InRange(-1f, 1f));
            }
            Assert.AreEqual(0f, PlanetDiscover.Presentation.ZeroGDreadlockPhysics.SafeTanh(0f), 1e-5f);
            Assert.AreEqual(1f, PlanetDiscover.Presentation.ZeroGDreadlockPhysics.SafeTanh(43.22f), 1e-5f);
            Assert.AreEqual(-1f, PlanetDiscover.Presentation.ZeroGDreadlockPhysics.SafeTanh(-43.22f), 1e-5f);
        }
    }
}
