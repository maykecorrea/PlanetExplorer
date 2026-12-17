using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Ícones únicos por skill, árvore do herói criado = Raiz do Clone + classe escolhida, Kael/Aelira = Herdeiro de ANU
    /// (com migração/refund de saves antigos) e Valerius Korr com a espada única dele.
    /// </summary>
    public class HeirSkillsAssignmentTests
    {
        private static GameSession NewGame(int seed, string pathId = ClonePathCatalog.PathVazioId)
        {
            var session = new GameSession(seed);
            var avatar = new AvatarCustomizationData
            {
                IsConfigured = true,
                BodyPresetId = "M03",
                GenderArchetype = AvatarGenderArchetype.Male,
                DisplayName = "Vespera",
                ArcanaClassId = AvatarCustomizationData.StarterClassSucateiro,
                CanonicalAllyId = AvatarCustomizationData.CanonicalAllyKael,
                ClonePathId = pathId,
                PreferredSaveSlot = 1
            };
            Assert.IsTrue(session.ConfigureNewGameAvatar(avatar).Ok);
            return session;
        }

        [Test]
        public void EverySkillTreeNode_HasUniqueIcon()
        {
            var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var n in SkillTreeSystem.AllNodes)
            {
                string path = SkillTreeSystem.ResolveThumbnailResourcePath(n.SkillId);
                Assert.AreNotEqual(SkillTreeSystem.DefaultWhiteMockPath, path, n.SkillId + " sem ícone próprio");
                Assert.IsFalse(seen.TryGetValue(path, out var other), $"Ícone repetido: {n.SkillId} e {other} usam {path}");
                seen[path] = n.SkillId;
            }
            Assert.AreEqual("Textures/UI/Skills/anu_lamina_astral", SkillTreeSystem.ResolveThumbnailResourcePath("anu_lamina_astral"),
                "O X dourado é do Herdeiro de ANU.");
            Assert.AreNotEqual(SkillTreeSystem.ResolveThumbnailResourcePath("anu_lamina_astral"),
                SkillTreeSystem.ResolveThumbnailResourcePath("leg_orl_solar_cleave"));
        }

        [Test]
        public void CreatedHero_UsesOwnClonePathAndChosenClass_NeverHeirOrUnique()
        {
            var s = NewGame(8101);
            var hero = s.PlayerSquad[0];
            Assert.AreEqual(AvatarCustomizationData.AvatarLeaderUnitId, hero.UnitId);
            var tree = SkillTreeSystem.BuildDualTreeForUnit(hero);
            Assert.GreaterOrEqual(tree.Count, 1);
            foreach (var n in tree[0].Nodes)
                Assert.AreEqual(ClonePathCatalog.PathVazioId, n.ArcanaClassId, "Esquerda = Raiz do Clone escolhida: " + n.SkillId);
            if (tree.Count > 1)
                foreach (var n in tree[1].Nodes)
                    Assert.AreEqual(hero.ArcanaClassId, n.ArcanaClassId, "Direita = classe arcana escolhida: " + n.SkillId);

            // Save quebrado com a linhagem do Valerius (Grão-Arquiteto da Lâmina) no herói criado: continua Raiz do Clone
            hero.BaseLineageId = "grao_arquiteto_lamina";
            SkillTreeSystem.ResolveCharacterBaseTier(hero, false, out var kind, out _, out _, out _);
            Assert.AreEqual(CharacterBaseTierKind.ClonePath, kind);
            foreach (var n in SkillTreeSystem.BuildDualTreeForUnit(hero)[0].Nodes)
                Assert.IsTrue(string.IsNullOrEmpty(n.LegendaryId) && !ClassSkillBarAndCooldownSystem.IsProtagonistClassName(n.ArcanaClassId), n.SkillId);
        }

        [Test]
        public void CreatedHero_Migration_RefundsJpFromWrongTree()
        {
            var s = NewGame(8102);
            var hero = s.PlayerSquad[0];
            hero.SetSkillRank("leg_orl_void_siphon", 3);
            int jpBefore = hero.JobPoints;
            int cost = SkillTreeSystem.GetNode("leg_orl_void_siphon").JpCostPerRank;
            int refund = SkillTreeSystem.RefundOffLineageBaseTierRanks(hero);
            Assert.AreEqual(3 * cost, refund);
            Assert.AreEqual(jpBefore + refund, hero.JobPoints);
            Assert.AreEqual(0, hero.GetSkillRank("leg_orl_void_siphon"));
            Assert.AreEqual(0, SkillTreeSystem.RefundOffLineageBaseTierRanks(hero), "Idempotente");
        }

        [Test]
        public void Kael_TreeIsHeirOfAnu_AndOldCloneRanksAreRefunded()
        {
            var s = NewGame(8103);
            var kael = s.PlayerSquad.Find(u => u != null && u.UnitId == AvatarCustomizationData.CanonicalAllyUnitIdKael);
            Assert.IsNotNull(kael);
            SkillTreeSystem.ResolveCharacterBaseTier(kael, false, out var kind, out string lineage, out _, out _);
            Assert.AreEqual(CharacterBaseTierKind.Heir, kind);
            Assert.AreEqual(ClassSkillBarAndCooldownSystem.ProtagonistClassId, lineage);
            var left = SkillTreeSystem.BuildDualTreeForUnit(kael)[0];
            Assert.IsTrue(left.Nodes.Exists(n => n.SkillId == "anu_corte_soberano"));
            Assert.IsTrue(left.Nodes.Exists(n => n.SkillId == "anu_lamina_astral"));
            Assert.IsFalse(left.Nodes.Exists(n => n.SkillId == "skill_first_aid"), "Sem árvore CLONE · SOLDADO");

            // Save antigo: Kael como Clone/Soldado com Bio-Cura Nv.2 → vira Herdeiro e recebe o JP de volta
            kael.BaseLineageId = SkillTreeSystem.CloneSoldierBaseLineageId;
            kael.SetSkillRank("skill_first_aid", 2);
            int cost = SkillTreeSystem.GetNode("skill_first_aid").JpCostPerRank;
            int jpBefore = kael.JobPoints;
            s.EnsureProtagonistInParty();
            Assert.AreEqual(ClassSkillBarAndCooldownSystem.ProtagonistClassId, kael.BaseLineageId);
            Assert.AreEqual(0, kael.GetSkillRank("skill_first_aid"));
            Assert.AreEqual(jpBefore + 2 * cost, kael.JobPoints);
            Assert.GreaterOrEqual(kael.GetSkillRank("anu_corte_soberano"), 1);
        }

        [Test]
        public void Valerius_JoinsWithHisUniqueSword_NotDuplicatedNorSellable()
        {
            var s = NewGame(8104);
            var val = s.EnsureValeriusKorrInPlayerSquad();
            Assert.AreEqual(GameSession.ValeriusUniqueSwordItemId, val.EquippedWeaponId);
            var def = ItemCatalog.Get(GameSession.ValeriusUniqueSwordItemId);
            Assert.IsNotNull(def);
            Assert.AreEqual("grao_arquiteto_lamina", def.OwnerHeroOrClassId);
            Assert.IsFalse(HistoricalItemRules.CanSell(def));
            Assert.IsFalse(HistoricalItemRules.CanDiscard(def));

            // Save antigo: mão vazia e a espada na mochila → equipa a MESMA cópia (sem duplicar)
            val.EquippedWeaponId = null;
            s.Inventory.AddItem(GameSession.ValeriusUniqueSwordItemId, 1);
            s.EnsureValeriusKorrInPlayerSquad();
            Assert.AreEqual(GameSession.ValeriusUniqueSwordItemId, val.EquippedWeaponId);
            Assert.AreEqual(0, s.Inventory.GetCount(GameSession.ValeriusUniqueSwordItemId));

            // Arma escolhida pelo jogador não é substituída
            val.EquippedWeaponId = "wpn_ultra_foice_abissal";
            s.EnsureValeriusUniqueSword(val);
            Assert.AreEqual("wpn_ultra_foice_abissal", val.EquippedWeaponId);
        }

        [Test]
        public void Valerius_ExplicitUnequip_StaysUnequippedAcrossPartySync_AndDrops3DWeapon()
        {
            var s = NewGame(8105);
            var val = s.EnsureValeriusKorrInPlayerSquad();
            Assert.AreEqual(GameSession.ValeriusUniqueSwordItemId, val.EquippedWeaponId);
            Assert.IsFalse(val.WeaponManuallyUnequipped);

            Assert.IsTrue(EquipmentManager.UnequipSlot(val, EquipmentSlot.Weapon, s.Inventory, out string reason), reason);
            Assert.IsTrue(string.IsNullOrEmpty(val.EquippedWeaponId), "Mão direita do Valerius deve ficar vazia após desequipar.");
            Assert.IsTrue(val.WeaponManuallyUnequipped, "Desequipar deve marcar WeaponManuallyUnequipped.");
            Assert.GreaterOrEqual(s.Inventory.GetCount(GameSession.ValeriusUniqueSwordItemId), 1, "Espada única deve estar na mochila.");

            // Simula o RefreshActiveTabContent -> RefreshPartyRosterSwitcherBar -> SyncStoryPartySquadForChapter01!
            s.SyncStoryPartySquadForChapter01();
            s.EnsureValeriusKorrInPlayerSquad();
            s.EnsureValeriusUniqueSword(val);

            Assert.IsTrue(string.IsNullOrEmpty(val.EquippedWeaponId), "Sync da party NUNCA pode re-equipar a espada que o jogador acabou de desequipar!");
            Assert.GreaterOrEqual(s.Inventory.GetCount(GameSession.ValeriusUniqueSwordItemId), 1, "Espada única deve continuar na mochila.");

            // Palco 3D também não pode recolocar Espada de Lava fantasma na mão do Valerius desequipado
            PlanetDiscover.Presentation.CharacterWeaponAttachmentController.ResolveLoadoutForUnit(
                val, "party_valerius", s.WeaponEnchants,
                out _, out string mainPath, out string offPath, out bool dual, out _);
            Assert.IsNull(mainPath, "Valerius desequipado manualmente deve aparecer sem arma no palco 3D.");
            Assert.IsNull(offPath);
            Assert.IsFalse(dual);

            // Re-equipar pela mochila limpa o flag e devolve a arma normalmente
            Assert.IsTrue(EquipmentManager.EquipItem(val, GameSession.ValeriusUniqueSwordItemId, s.Inventory, out string eqMsg), eqMsg);
            Assert.AreEqual(GameSession.ValeriusUniqueSwordItemId, val.EquippedWeaponId);
            Assert.IsFalse(val.WeaponManuallyUnequipped);
        }

        [Test]
        public void Aurelia_ExplicitUnequip_StaysUnequippedAcrossEnsureSolarLance()
        {
            var s = NewGame(8106);
            var aurelia = new CombatUnitState
            {
                UnitId = "party_aurelia",
                Name = "Aurelia Solis",
                ArcanaClassId = "paladina_solar"
            };
            s.ReserveSquad.Add(aurelia);
            s.EnsureAureliaUniqueSolarLance(aurelia);
            Assert.AreEqual(GameSession.AureliaUniqueLanceItemId, aurelia.EquippedWeaponId);

            Assert.IsTrue(EquipmentManager.UnequipSlot(aurelia, EquipmentSlot.Weapon, s.Inventory, out string reason), reason);
            Assert.IsTrue(string.IsNullOrEmpty(aurelia.EquippedWeaponId));
            Assert.GreaterOrEqual(s.Inventory.GetCount(GameSession.AureliaUniqueLanceItemId), 1);

            s.EnsureAureliaUniqueSolarLance(aurelia);
            Assert.IsTrue(string.IsNullOrEmpty(aurelia.EquippedWeaponId), "EnsureAureliaUniqueSolarLance não pode re-equipar após desequipar manual.");
        }
    }
}
