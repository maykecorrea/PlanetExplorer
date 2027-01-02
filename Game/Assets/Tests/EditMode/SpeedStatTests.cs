using System.IO;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.TimeEvents;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;
using CharacterModalTab = PlanetDiscover.Presentation.UI.CharacterModalTab;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>SPEED (t504u): matemática, persistência no fluxo de pontos, ligação com movimento/estudo/mina/fazenda e o modal.</summary>
    public sealed class SpeedStatTests
    {
        [TearDown]
        public void TearDown()
        {
            HudSafeArea.ResetForTests();
            GameCursorTheme.ResetUiPointerForTests();
        }

        private static CombatUnitState MakeHero(int unspent = 60) => new CombatUnitState
        {
            UnitId = "hero_speed",
            Name = "Kael",
            Level = 20,
            IsPlayerTeam = true,
            UnspentAttributePoints = unspent
        };

        private static void Spend(CombatUnitState u, int n)
        {
            for (int i = 0; i < n; i++)
                Assert.IsTrue(ExperienceSystem.SpendAttributePoint(u, CoreAttributeType.Speed, GameLanguage.BR, out _));
        }

        [Test]
        public void Rules_PerPointRatesAndCaps()
        {
            Assert.AreEqual(1f, SpeedStatRules.MovementMultiplier(0), 1e-5f);
            Assert.AreEqual(1.01f, SpeedStatRules.MovementMultiplier(1), 1e-5f);
            Assert.AreEqual(1.015f, SpeedStatRules.ArcaneStudyMultiplier(1), 1e-5f);
            Assert.AreEqual(1.02f, SpeedStatRules.HarvestMultiplier(1), 1e-5f);

            Assert.AreEqual(1.10f, SpeedStatRules.MovementMultiplier(10), 1e-5f);
            Assert.AreEqual(1.15f, SpeedStatRules.ArcaneStudyMultiplier(10), 1e-5f);
            Assert.AreEqual(1.20f, SpeedStatRules.HarvestMultiplier(10), 1e-5f);

            // Tetos: movimento +30% (passada do clip), estudo +60%, coleta +80%
            Assert.AreEqual(1.30f, SpeedStatRules.MovementMultiplier(30), 1e-5f);
            Assert.AreEqual(1.30f, SpeedStatRules.MovementMultiplier(999), 1e-5f);
            Assert.AreEqual(1.60f, SpeedStatRules.ArcaneStudyMultiplier(999), 1e-5f);
            Assert.AreEqual(1.80f, SpeedStatRules.HarvestMultiplier(999), 1e-5f);
            Assert.IsTrue(SpeedStatRules.IsMovementCapped(30));
            Assert.IsFalse(SpeedStatRules.IsMovementCapped(29));
            Assert.AreEqual(1f, SpeedStatRules.HarvestFill(40), 1e-5f);
            Assert.AreEqual(0.5f, SpeedStatRules.ArcaneStudyFill(20), 1e-5f);
            Assert.AreEqual(1f, SpeedStatRules.MovementMultiplier(-5), 1e-5f, "pontos negativos nunca reduzem");

            // Movimento no teto ainda cabe no playback máximo do clip (Sprint ×1,38 já usa o clip de sprint)
            Assert.LessOrEqual(SpeedStatRules.MovementMultiplier(999), HeroAnimationController.MaxGaitPlayback);

            Assert.AreEqual(115, SpeedStatRules.ApplyArcaneStudyToJp(100, 1.15f));
            Assert.AreEqual(15, SpeedStatRules.ApplyArcaneStudyToJp(15, 1f));
            Assert.AreEqual(0, SpeedStatRules.ApplyArcaneStudyToJp(0, 1.6f));
            Assert.AreEqual(12, SpeedStatRules.ScaleYield(10, 1.2f));
            Assert.AreEqual(1, SpeedStatRules.ScaleYield(1, 1.02f), "produção nunca cai abaixo da base");
        }

        [Test]
        public void Attribute_SpendRefundCommitOblivion_AndSaveRoundTrip()
        {
            var u = MakeHero(20);
            Assert.AreEqual(10, u.GetAttribute(CoreAttributeType.Speed));
            Spend(u, 5);
            Assert.AreEqual(15, u.SpeedStat);
            Assert.AreEqual(5, u.GetPendingDraftPoints(CoreAttributeType.Speed));
            Assert.AreEqual(5, u.TotalPendingAttributeDraftPoints);
            Assert.AreEqual(1.05f, u.SpeedMovementMultiplier, 1e-5f);
            Assert.AreEqual(1.075f, u.SpeedArcaneStudyMultiplier, 1e-5f);
            Assert.AreEqual(1.10f, u.SpeedHarvestMultiplier, 1e-5f);

            Assert.IsTrue(ExperienceSystem.RefundPendingAttributePoint(u, CoreAttributeType.Speed, GameLanguage.BR, out _));
            Assert.AreEqual(14, u.SpeedStat);
            Assert.AreEqual(16, u.UnspentAttributePoints);

            Assert.IsTrue(ExperienceSystem.CommitAllocatedAttributes(u, GameLanguage.BR, out int committed, out _));
            Assert.AreEqual(4, committed);
            Assert.AreEqual(14, u.CommittedSpeedStat);
            Assert.IsFalse(ExperienceSystem.RefundPendingAttributePoint(u, CoreAttributeType.Speed, GameLanguage.BR, out _), "salvo é permanente");

            // Rascunho revertido volta ao salvo
            Spend(u, 2);
            Assert.IsTrue(ExperienceSystem.RevertPendingAttributeDraft(u, GameLanguage.BR, out int reverted, out _));
            Assert.AreEqual(2, reverted);
            Assert.AreEqual(14, u.SpeedStat);

            // Persistência: JsonUtility (mesmo serializador do SaveRepository) preserva Speed
            var json = JsonUtility.ToJson(u);
            var back = JsonUtility.FromJson<CombatUnitState>(json);
            Assert.AreEqual(14, back.SpeedStat);
            Assert.AreEqual(14, back.CommittedSpeedStat);
            Assert.AreEqual(1.04f, back.SpeedMovementMultiplier, 1e-5f);

            // Save antigo sem o campo (desserializado como 0) volta para a base 10, sem pontos fantasmas
            var legacy = JsonUtility.FromJson<CombatUnitState>(json.Replace("\"SpeedStat\":14", "\"SpeedStat\":0").Replace("\"CommittedSpeedStat\":14", "\"CommittedSpeedStat\":0"));
            legacy.EnsureCommittedAttributesBaseline();
            Assert.AreEqual(10, legacy.SpeedStat);
            Assert.AreEqual(10, legacy.CommittedSpeedStat);

            // Poção do Esquecimento devolve os pontos de Speed também
            var inv = new InventorySystem(200f);
            inv.AddItem("pot_oblivion", 1);
            Assert.IsTrue(ExperienceSystem.UsePotionOfOblivion(u, null, inv, GameLanguage.BR, out int refunded, out _));
            Assert.AreEqual(4, refunded);
            Assert.AreEqual(10, u.SpeedStat);
            Assert.AreEqual(10, u.CommittedSpeedStat);
            Assert.AreEqual(1f, u.SpeedMovementMultiplier, 1e-5f);
        }

        [Test]
        public void ArcaneStudy_SpeedsUpAcademyHours_AndJpGain()
        {
            var slow = MakeHero(0);
            var fast = MakeHero(20);
            Spend(fast, 20); // +30% estudo
            slow.IsCurrentlyStudying = fast.IsCurrentlyStudying = true;
            slow.StudyHoursRemaining = fast.StudyHoursRemaining = 48f;
            slow.PendingStudyTargetJob = fast.PendingStudyTargetJob = JobType.Colonist;

            ExperienceSystem.AdvanceStudyHours(new[] { slow }, 10f);
            ExperienceSystem.AdvanceStudyHours(new[] { fast }, 10f);
            Assert.AreEqual(38f, slow.StudyHoursRemaining, 1e-3f);
            Assert.AreEqual(35f, fast.StudyHoursRemaining, 1e-3f);

            var a = MakeHero(0);
            var b = MakeHero(20);
            Spend(b, 20);
            ExperienceSystem.AwardExperience(a, 0, 100);
            ExperienceSystem.AwardExperience(b, 0, 100);
            int jpA = a.GetOrCreateJobProgress(a.ActiveJob).TotalJpEarned;
            int jpB = b.GetOrCreateJobProgress(b.ActiveJob).TotalJpEarned;
            Assert.AreEqual(100, jpA);
            Assert.AreEqual(130, jpB, "Sintonia Arcana +30% => 130 JP");
        }

        [Test]
        public void Harvest_SpeedsUpMiningTicks_DailyYield_AndCropGrowth()
        {
            var galaxy = new StarGalaxySystem();
            var planet = galaxy.Planets[0];
            Assert.IsTrue(planet.AvailableResources.Count > 0);

            var baseMine = new ResourceMineSystem();
            var fastMine = new ResourceMineSystem();
            baseMine.Workers.Add(new MinerWorker { WorkerId = "w1", Name = "R1", Kind = MinerKind.Robot, AssignedPlanetId = planet.PlanetId });
            fastMine.Workers.Add(new MinerWorker { WorkerId = "w1", Name = "R1", Kind = MinerKind.Robot, AssignedPlanetId = planet.PlanetId });
            var inv = new InventorySystem(9999f);
            baseMine.TickMining(galaxy, inv, 12f, out _);
            fastMine.TickMining(galaxy, inv, 12f, out _, 1.5f);
            float pBase = baseMine.GetOrCreateMine(planet.PlanetId).MiningProgress;
            float pFast = fastMine.GetOrCreateMine(planet.PlanetId).MiningProgress;
            Assert.Greater(pBase, 0f);
            Assert.AreEqual(pBase * 1.5f, pFast, 1e-4f, "ciclo de mineração 50% mais rápido");

            var dayBase = new ResourceMineSystem();
            var dayFast = new ResourceMineSystem();
            for (int i = 0; i < 4; i++)
            {
                dayBase.Workers.Add(new MinerWorker { WorkerId = "b" + i, Name = "B", Kind = MinerKind.Being, AssignedPlanetId = planet.PlanetId });
                dayFast.Workers.Add(new MinerWorker { WorkerId = "b" + i, Name = "B", Kind = MinerKind.Being, AssignedPlanetId = planet.PlanetId });
            }
            int yBase = dayBase.AdvanceDay(galaxy, new InventorySystem(9999f));
            int yFast = dayFast.AdvanceDay(galaxy, new InventorySystem(9999f), 1.5f);
            Assert.Greater(yFast, yBase);

            float GrowOneDay(float mult)
            {
                var grid = new WorldGrid3D(101, PlanetBiome.Temperate);
                var seeds = new InventorySystem();
                seeds.AddItem("seed_turnip", 1);
                Assert.IsTrue(FarmingEngine.TillSoil(grid, 0, 0, out _));
                Assert.IsTrue(FarmingEngine.PlantSeed(grid, 0, 0, "seed_turnip", seeds, out _));
                Assert.IsTrue(FarmingEngine.WaterPlot(grid, 0, 0, out _));
                FarmingEngine.AdvanceDay(grid, PlanetBiome.Temperate, Season.Spring, 0, 1f, mult);
                return grid.GetTile(0, 0).Crop.GrowthProgress;
            }
            float g1 = GrowOneDay(1f);
            float g2 = GrowOneDay(1.2f);
            Assert.Greater(g1, 0f);
            Assert.Less(g2, 1f);
            Assert.AreEqual(g1 * 1.2f, g2, 1e-4f, "plantação cresce 20% mais rápido com +10 Speed");
        }

        [Test]
        public void GameSession_ExposesLeaderMultipliers_FromPlayerSquadHero()
        {
            var session = new GameSession(5040);
            Assert.IsNotNull(session.PlayerSquad);
            Assert.Greater(session.PlayerSquad.Count, 0);
            var hero = session.PlayerSquad[0];
            Assert.AreEqual(1f, session.HeroMovementSpeedMultiplier, 1e-5f);
            hero.UnspentAttributePoints += 10;
            Spend(hero, 10);
            Assert.AreEqual(1.10f, session.HeroMovementSpeedMultiplier, 1e-5f);
            Assert.AreEqual(1.20f, session.HeroHarvestSpeedMultiplier, 1e-5f);
        }

        [Test]
        public void Wiring_MovementControllersFeedSpeedIntoVelocityAndAnimatorReference()
        {
            string root = Path.Combine(Application.dataPath, "Scripts");
            string khar = File.ReadAllText(Path.Combine(root, "Presentation/KharDunSceneRuntimeController.cs"));
            StringAssert.Contains("float spd = isSprinting ? EffectiveHeroMoveSpeed * 1.38f : EffectiveHeroMoveSpeed;", khar);
            StringAssert.Contains("DriveExplorationAnimation(_heroAnim, actualVelocity, _currentHeroGroundY, dt, isSprinting, EffectiveHeroMoveSpeed)", khar);
            StringAssert.Contains("Session.HeroMovementSpeedMultiplier", khar);

            string ship = File.ReadAllText(Path.Combine(root, "Presentation/MotherShipInteriorRuntimeController.cs"));
            StringAssert.Contains("float spd = EffectiveHeroMoveSpeed *", ship);

            string boot = File.ReadAllText(Path.Combine(root, "Presentation/GameBootstrapController.cs"));
            StringAssert.Contains("_lastStrideSpeedMult = waterMult * speedStatMult", boot);

            string party = File.ReadAllText(Path.Combine(root, "Presentation/Party/PartyCompanionDirector.cs"));
            StringAssert.Contains("speed *= Scene.Session.HeroMovementSpeedMultiplier", party);

            string session = File.ReadAllText(Path.Combine(root, "Backend/GameSession.cs"));
            StringAssert.Contains("HeroCombatMoveSpeed * (heroSrc != null ? heroSrc.SpeedMovementMultiplier : 1f)", session);
            StringAssert.Contains("TickMining(Galaxy, Inventory, deltaSeconds, out string mineLog, HeroHarvestSpeedMultiplier)", session);
            StringAssert.Contains("ResourceMine.AdvanceDay(Galaxy, Inventory, HeroHarvestSpeedMultiplier)", session);
            StringAssert.Contains("Events.CropGrowthMultiplier,\n                    HeroHarvestSpeedMultiplier)", session.Replace("\r\n", "\n"));
        }

        [Test]
        public void Localization_SpeedKeys_EnAndBr()
        {
            Assert.AreEqual("Speed", LocalizationCatalog.Get("attr.speed", GameLanguage.EN));
            Assert.AreEqual("Speed", LocalizationCatalog.Get("attr.speed", GameLanguage.BR));
            Assert.AreEqual("+1% Movimento · +1,5% Estudo Arcano · +2% Coleta & Fazenda", LocalizationCatalog.Get("attr.speed.card", GameLanguage.BR));
            Assert.AreEqual("+1% Movement · +1.5% Arcane Study · +2% Gathering & Farming", LocalizationCatalog.Get("attr.speed.card", GameLanguage.EN));
            Assert.AreEqual("Speed", SplitCharacterModalPanel.AttributeNamePt(CoreAttributeType.Speed));
        }

        [Test]
        public void Ui_SpeedCardOnLevelTab_OpensOrganicModalWithThreeBarsAndPreview()
        {
            var holder = new GameObject("SpeedStatUiTest");
            try
            {
                var uiMgr = holder.AddComponent<UIThemeAndPanelManager>();
                uiMgr.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(uiMgr);
                modal.Open(CharacterModalTab.Attributes);

                var panel = uiMgr.Root.Q("character_sidebar_panel");
                Assert.IsNotNull(panel.Q("levelup_speed_card_host"), "cartão SPEED na aba Nível");
                Assert.IsNotNull(panel.Q("attr_card_speed"));
                Assert.IsNotNull(panel.Q("attr_plus_speed"));
                Assert.IsNotNull(panel.Q("attr_card_wisdom"), "os 7 atributos continuam lá");
                var speedCard = panel.Q("attr_card_speed");
                var staminaCard = panel.Q("attr_card_vit");
                Assert.IsNotNull(staminaCard);
                Assert.AreEqual(76f, speedCard.style.height.value.value, 0.01f, "Cartão SPEED deve ter a mesma altura (76px) dos demais atributos.");
                Assert.AreEqual(staminaCard.style.height.value.value, speedCard.style.height.value.value, 0.01f, "Cartão SPEED deve alinhar com a altura de VITALIDADE.");
                var speedIcon = panel.Q("attr_icon_speed");
                var staminaIcon = panel.Q("attr_icon_vit");
                Assert.IsNotNull(speedIcon);
                Assert.IsNotNull(staminaIcon);
                Assert.AreEqual(42f, speedIcon.style.width.value.value, 0.01f, "Ícone SPEED deve ter a mesma largura (42px) dos demais.");
                Assert.AreEqual(42f, speedIcon.style.height.value.value, 0.01f, "Ícone SPEED deve ter a mesma altura (42px) dos demais.");
                Assert.AreEqual(staminaIcon.style.width.value.value, speedIcon.style.width.value.value, 0.01f);
                Assert.AreEqual(staminaIcon.style.height.value.value, speedIcon.style.height.value.value, 0.01f);

                modal.OpenSpeedStatModal();
                Assert.IsTrue(modal.IsSpeedStatModalOpen);
                var shell = modal.SpeedStatModalElement;
                Assert.IsNotNull(shell);
                Assert.IsNotNull(shell.Q("speed_total_value"));
                Assert.IsNotNull(shell.Q("speed_total_vortex"));
                Assert.IsNotNull(shell.Q("speed_bar_movement"));
                Assert.IsNotNull(shell.Q("speed_bar_arcane"));
                Assert.IsNotNull(shell.Q("speed_bar_harvest"));
                Assert.IsNotNull(shell.Q("speed_bar_preview_movement"));

                modal.CloseSpeedStatModal();
                Assert.IsFalse(modal.IsSpeedStatModalOpen);
                modal.Close();
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }
    }
}
