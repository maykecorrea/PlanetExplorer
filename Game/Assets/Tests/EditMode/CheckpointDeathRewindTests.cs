using System;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    public class CheckpointDeathRewindTests
    {
        [Test]
        public void ApplyRewoundPartyVitals_UsesSnapshot_AndNeverLeavesZeroHp()
        {
            var hero = Make("hero", hp: 0, mp: 2, maxHp: 100, maxMp: 40);
            hero.IsDowned = true;
            var ally = Make("ally", hp: 8, mp: 1, maxHp: 80, maxMp: 30);
            var snaps = new[]
            {
                new PartyVitalSnapshot { UnitId = "hero", CurrentHp = 0, CurrentMp = 11 },
                new PartyVitalSnapshot { UnitId = "ally", CurrentHp = 22, CurrentMp = 9 }
            };

            ConsumableAndFoodRules.ApplyRewoundPartyVitals(new[] { hero, ally }, snaps, hasCheckpointSnapshot: true);

            Assert.AreEqual(1, hero.CurrentHp, "Morte: caído gravado com 0 HP levanta com 1.");
            Assert.AreEqual(11, hero.CurrentMp);
            Assert.IsFalse(hero.IsDowned);
            Assert.AreEqual(22, ally.CurrentHp);
            Assert.AreEqual(9, ally.CurrentMp);
        }

        [Test]
        public void ApplyRewoundPartyVitals_WithoutSnapshot_FillsMax_LikeOldKharDun()
        {
            var hero = Make("hero", hp: 4, mp: 1, maxHp: 100, maxMp: 40);
            ConsumableAndFoodRules.ApplyRewoundPartyVitals(new[] { hero }, snapshots: null, hasCheckpointSnapshot: false);
            Assert.AreEqual(100, hero.CurrentHp);
            Assert.AreEqual(40, hero.CurrentMp);
            Assert.IsFalse(hero.IsDowned);
        }

        [Test]
        public void ApplyRewoundPartyVitals_MissingExplicitList_KeepsSquadHpFromDeserializedSave()
        {
            var hero = Make("hero", hp: 33, mp: 6, maxHp: 100, maxMp: 40);
            ConsumableAndFoodRules.ApplyRewoundPartyVitals(new[] { hero }, snapshots: null, hasCheckpointSnapshot: true);
            Assert.AreEqual(33, hero.CurrentHp, "Saves antigos (v3) já trazem HP no Squad — não encher.");
            Assert.AreEqual(6, hero.CurrentMp);
        }

        [Test]
        public void TryRewindToLastCheckpoint_RestoresFullSnapshot_NotJustVitals()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pd_rewind_" + Guid.NewGuid().ToString("N"));
            try
            {
                var session = new GameSession();
                session.Clock.SyncWithRealWorldClock = false;
                var hero = session.PlayerSquad[0];
                int hp = Math.Max(1, hero.MaxHp / 3);
                int mp = Math.Max(1, hero.MaxMp / 4);
                hero.CurrentHp = hp;
                hero.CurrentMp = mp;
                int gold = session.Inventory.Gold;
                int xp = hero.Experience;
                int potsAtSave = session.Inventory.GetCount("pot_heal");
                session.RememberCheckpointSnapshot("Socket_Checkpoint_C"); // disco de checkpoint (save manual NÃO grava mais o snapshot)

                hero.CurrentHp = 0;
                hero.IsDowned = true;
                hero.CurrentMp = 0;
                hero.Experience = xp + 777;
                session.Inventory.Gold = gold + 250;
                session.Inventory.AddItem("pot_heal", 3);
                session.TreasureChests.MarkOpened("chest_rewind_test", false);
                session.LastCheckpointSocketName = "Socket_Checkpoint_B";

                Assert.IsTrue(session.TryRewindToLastCheckpoint(out string status));
                var restored = session.PlayerSquad[0];
                Assert.AreEqual(hp, restored.CurrentHp);
                Assert.AreEqual(mp, restored.CurrentMp);
                Assert.IsFalse(restored.IsDowned);
                Assert.AreEqual(gold, session.Inventory.Gold, "Ouro gasto/ganho depois do checkpoint deve voltar.");
                Assert.AreEqual(xp, restored.Experience, "XP ganho depois do checkpoint deve voltar.");
                Assert.AreEqual(potsAtSave, session.Inventory.GetCount("pot_heal"), "Itens pegos depois do checkpoint devem sumir.");
                Assert.IsFalse(session.TreasureChests.IsOpened("chest_rewind_test"), "Baú aberto depois do checkpoint deve fechar.");
                Assert.AreEqual("Socket_Checkpoint_C", session.LastCheckpointSocketName);
                Assert.IsFalse(string.IsNullOrEmpty(status));
                StringAssert.DoesNotContain("checkpoint.rewind", status);
            }
            finally
            {
                if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);
            }
        }

        [Test]
        public void TryRewindToLastCheckpoint_WithoutAnySnapshot_FillsMaxVitals_LeavesInventory()
        {
            var session = new GameSession();
            session.Clock.SyncWithRealWorldClock = false;
            var hero = session.PlayerSquad[0];
            hero.CurrentHp = 5;
            hero.CurrentMp = 1;
            int gold = session.Inventory.Gold;
            session.Inventory.Gold = gold + 40;

            Assert.IsTrue(session.TryRewindToLastCheckpoint(out _));
            Assert.AreEqual(hero.MaxHp, session.PlayerSquad[0].CurrentHp);
            Assert.AreEqual(hero.MaxMp, session.PlayerSquad[0].CurrentMp);
            Assert.AreEqual(gold + 40, session.Inventory.Gold, "Sem snapshot, inventário não é rebobinado.");
        }

        [Test]
        public void ManualAndQuickSave_DoNotRecordRewindSnapshot_DeathFallsBackToFullVitals()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pd_rewind_qs_" + Guid.NewGuid().ToString("N"));
            try
            {
                var session = new GameSession();
                session.Clock.SyncWithRealWorldClock = false;
                var hero = session.PlayerSquad[0];
                hero.CurrentHp = Math.Max(1, hero.MaxHp / 2);
                int gold = session.Inventory.Gold;
                Assert.IsTrue(session.SaveToManualSlot(2, "Save Rápido", dir).Ok);
                Assert.IsFalse(session.HasCheckpointRewindSnapshot, "Save manual/rápido não grava snapshot de rewind.");

                session.Inventory.Gold = gold + 500;
                hero.CurrentHp = 0; hero.IsDowned = true;
                Assert.IsTrue(session.TryRewindToLastCheckpoint(out _));
                Assert.AreEqual(gold + 500, session.Inventory.Gold, "Sem snapshot o inventário não é rebobinado (salvar e morrer não volta no tempo).");
                Assert.AreEqual(hero.MaxHp, session.PlayerSquad[0].CurrentHp, "Sem snapshot: HP/MP cheios.");
                Assert.AreEqual(hero.MaxMp, session.PlayerSquad[0].CurrentMp);

                // carregar um slot também descarta snapshot antigo
                session.RememberCheckpointSnapshot("Socket_Checkpoint_A");
                Assert.IsTrue(session.HasCheckpointRewindSnapshot);
                Assert.IsTrue(session.LoadFromManualSlot(2, dir).Ok);
                Assert.IsFalse(session.HasCheckpointRewindSnapshot, "Carregar slot descarta o snapshot de outra partida.");
            }
            finally
            {
                if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);
            }
        }

        [Test]
        public void CampRestAndSleep_RecordRewindSnapshot()
        {
            var session = new GameSession();
            session.Clock.SyncWithRealWorldClock = false;
            Assert.IsFalse(session.HasCheckpointRewindSnapshot);
            Assert.IsTrue(session.RestAtCampOrShip("Acampamento de Khar-Dûn", "Socket_Camp_Shelter").Ok);
            Assert.IsTrue(session.HasCheckpointRewindSnapshot);
            Assert.AreEqual("Socket_Camp_Shelter", session.LastCheckpointSocketName);

            var s2 = new GameSession();
            s2.Clock.SyncWithRealWorldClock = false;
            Assert.IsTrue(s2.SleepAndAdvanceDay().Ok);
            Assert.IsTrue(s2.HasCheckpointRewindSnapshot);
        }

        [Test]
        public void AfterRewind_LeaderBelow25Percent_ReturnsWith25_AllyKeepsSnapshotHp_AboveFloorUntouched()
        {
            var session = new GameSession();
            session.Clock.SyncWithRealWorldClock = false;
            var hero = session.PlayerSquad[0];
            hero.CurrentHp = 3; // checkpoint gravado quase morto
            session.RememberCheckpointSnapshot("Socket_Checkpoint_A");
            int floor = (int)Math.Ceiling(hero.MaxHp * 0.25);
            hero.CurrentHp = 0; hero.IsDowned = true;
            Assert.IsTrue(session.TryRewindToLastCheckpoint(out _));
            Assert.AreEqual(floor, session.PlayerSquad[0].CurrentHp, "Líder volta com no mínimo 25% do HP máximo.");

            // puro: acima do piso não muda; aliado não é afetado
            var leader = Make("leader", 80, 5, 100, 20);
            var ally = Make("ally", 1, 1, 100, 20);
            ConsumableAndFoodRules.EnsureLeaderMinHpAfterRewind(new System.Collections.Generic.List<CombatUnitState> { leader, ally });
            Assert.AreEqual(80, leader.CurrentHp);
            Assert.AreEqual(1, ally.CurrentHp);
            leader.CurrentHp = 24;
            ConsumableAndFoodRules.EnsureLeaderMinHpAfterRewind(new System.Collections.Generic.List<CombatUnitState> { leader, ally });
            Assert.AreEqual(25, leader.CurrentHp);
            Assert.AreEqual(1, ally.CurrentHp, "Só o líder tem piso.");
        }

        [Test]
        public void OldSaveWithoutPartyVitalsAtSave_StillDeserializesSquadVitals()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pd_rewind_v3_" + Guid.NewGuid().ToString("N"));
            try
            {
                var repo = new LocalJsonSaveRepository(dir);
                var session = new GameSession();
                session.Clock.SyncWithRealWorldClock = false;
                var hero = session.PlayerSquad[0];
                int hp = Math.Max(1, hero.MaxHp / 2);
                int mp = Math.Max(1, hero.MaxMp / 3);
                hero.CurrentHp = hp;
                hero.CurrentMp = mp;
                string json = repo.SerializeToJson(session);
                json = StripJsonField(json, "PartyVitalsAtSave");
                json = json.Replace("\"Version\":4", "\"Version\":3");

                var loaded = new GameSession();
                loaded.Clock.SyncWithRealWorldClock = false;
                repo.DeserializeFromJson(loaded, json);
                Assert.AreEqual(hp, loaded.PlayerSquad[0].CurrentHp, "JSON v3 sem PartyVitalsAtSave ainda traz HP no Squad.");
                Assert.AreEqual(mp, loaded.PlayerSquad[0].CurrentMp);
                Assert.IsTrue(loaded.LastLoadedPartyVitals == null || loaded.LastLoadedPartyVitals.Count == 0);
            }
            finally
            {
                if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);
            }
        }

        [Test]
        public void Localization_RewindLinesExistInPtAndEn()
        {
            string pt = LocalizationCatalog.Get("checkpoint.rewind.line", GameLanguage.BR);
            string en = LocalizationCatalog.Get("checkpoint.rewind.line", GameLanguage.EN);
            Assert.IsTrue(pt.IndexOf("Éter", StringComparison.Ordinal) >= 0);
            Assert.IsTrue(en.IndexOf("Aether", StringComparison.Ordinal) >= 0);
            Assert.AreNotEqual(pt, en);
            Assert.IsTrue(LocalizationCatalog.Format("checkpoint.rewind", GameLanguage.BR, "Disco").IndexOf("Éter", StringComparison.Ordinal) >= 0);
            Assert.IsTrue(LocalizationCatalog.Get("checkpoint.rewind.nosave", GameLanguage.EN).IndexOf("Disc", StringComparison.Ordinal) >= 0);
        }

        [Test]
        public void NewGame_NeverPullsBossAutoCheckpointOrVaultFromAnotherCampaignOnDeath()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pd_cp_iso_" + Guid.NewGuid().ToString("N"));
            try
            {
                var repo = new LocalJsonSaveRepository(dir);

                // Campanha A entra na arena do Boss (grava boss_autocheckpoint.json) com 9999 ouro
                var campA = new GameSession();
                campA.Clock.SyncWithRealWorldClock = false;
                campA.ConfigureSaveRepository(repo);
                campA.ConfigureNewGameHero("AeliraAntiga", true);
                campA.Inventory.Gold = 9999;
                Assert.IsTrue(campA.EnterCenarioCBossArenaWithAutoCheckpoint(dir).Ok);
                string campAId = campA.CampaignId;

                // Campanha B começa um NOVO JOGO na mesma pasta, com 120 ouro, e morre sem tocar em nenhum disco
                var campB = new GameSession();
                campB.Clock.SyncWithRealWorldClock = false;
                campB.ConfigureSaveRepository(repo);
                campB.ConfigureNewGameAvatar(new PlanetDiscover.Core.Characters.AvatarCustomizationData
                {
                    DisplayName = "MaykeNovo",
                    BodyPresetId = "M04",
                    GenderArchetype = PlanetDiscover.Core.Characters.AvatarGenderArchetype.Male,
                    ArcanaClassId = PlanetDiscover.Core.Characters.AvatarCustomizationData.StarterClassSucateiro
                });
                campB.Inventory.Gold = 120;
                Assert.AreNotEqual(campAId, campB.CampaignId, "Nova campanha precisa de CampaignId único.");

                campB.PlayerSquad[0].CurrentHp = 0;
                campB.PlayerSquad[0].IsDowned = true;
                Assert.IsTrue(campB.TryRewindToLastCheckpoint(out _));

                Assert.AreEqual(120, campB.Inventory.Gold, "Morte em nova campanha JAMAIS pode puxar boss_autocheckpoint de outro jogo!");
                Assert.AreEqual("MaykeNovo", campB.PlayerSquad[0].Name, "Herói da nova campanha não pode virar o herói do jogo antigo.");
                Assert.AreNotEqual("Socket_Checkpoint_BossEntry", campB.LastCheckpointSocketName);
            }
            finally
            {
                if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);
            }
        }

        [Test]
        public void ActivateAndPersistCheckpoint_NeverClobbersAnotherCampaignsOccupiedSlot1()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pd_cp_slot_" + Guid.NewGuid().ToString("N"));
            try
            {
                var repo = new LocalJsonSaveRepository(dir);

                // Campanha A ocupa o Slot 1
                var campA = new GameSession();
                campA.Clock.SyncWithRealWorldClock = false;
                campA.ConfigureSaveRepository(repo);
                campA.ConfigureNewGameHero("AeliraSlot1", true);
                campA.Inventory.Gold = 7777;
                Assert.IsTrue(campA.SaveToManualSlot(1, "Nave-Mãe", dir).Ok);

                // Campanha B passa por um Disco de Checkpoint -> deve usar Slot 2 (vazio), preservando Slot 1 intacto!
                var campB = new GameSession();
                campB.Clock.SyncWithRealWorldClock = false;
                campB.ConfigureSaveRepository(repo);
                campB.ConfigureNewGameAvatar(new PlanetDiscover.Core.Characters.AvatarCustomizationData
                {
                    DisplayName = "Korrion",
                    BodyPresetId = "M04",
                    GenderArchetype = PlanetDiscover.Core.Characters.AvatarGenderArchetype.Male,
                    ArcanaClassId = PlanetDiscover.Core.Characters.AvatarCustomizationData.StarterClassSucateiro
                });
                campB.Inventory.Gold = 350;
                var cpRes = campB.ActivateAndPersistCheckpoint("Socket_Checkpoint_A", "Khar-Dûn · Entrada", "Scene_KharDun_CenarioA", out int slotB, dir);
                Assert.IsTrue(cpRes.Ok);
                Assert.AreEqual(2, slotB, "Deve escolher o 1º slot vazio em vez de sobrescrever o Slot 1 de outra campanha.");

                var summaries = repo.GetAllSlotSummaries();
                Assert.IsTrue(summaries[0].Exists);
                Assert.AreEqual("AeliraSlot1", summaries[0].HeroName, "Slot 1 da Campanha A deve permanecer intacto.");
                Assert.AreEqual(7777, summaries[0].Gold);
                Assert.IsTrue(summaries[1].Exists);
                Assert.AreEqual("Korrion", summaries[1].HeroName, "Resumo do slot deve exibir Avatar.DisplayName (nunca 'Aelira').");
                Assert.AreEqual("M04", summaries[1].AvatarBodyPresetId);
                Assert.AreEqual("Scene_KharDun_CenarioA", summaries[1].ActiveSceneName);

                // Ocupa slots 3 e 4 com outras campanhas; Campanha E com todos os 4 slots cheios não sobrescreve nenhum!
                var campC = new GameSession(); campC.Clock.SyncWithRealWorldClock = false; campC.ConfigureSaveRepository(repo); campC.ConfigureNewGameHero("Slot3Hero", false);
                Assert.IsTrue(campC.SaveToManualSlot(3, "Slot 3", dir).Ok);
                var campD = new GameSession(); campD.Clock.SyncWithRealWorldClock = false; campD.ConfigureSaveRepository(repo); campD.ConfigureNewGameHero("Slot4Hero", true);
                Assert.IsTrue(campD.SaveToManualSlot(4, "Slot 4", dir).Ok);

                var campE = new GameSession();
                campE.Clock.SyncWithRealWorldClock = false;
                campE.ConfigureSaveRepository(repo);
                campE.ConfigureNewGameHero("CampE", false);
                Assert.IsTrue(campE.ActivateAndPersistCheckpoint("Socket_Checkpoint_B", "Khar-Dûn · Sul", "Scene_KharDun_CenarioA", out int slotE, dir).Ok);
                Assert.AreEqual(0, slotE, "Com os 4 slots pertencendo a outras campanhas, auto-checkpoint não sobrescreve nenhum slot manual.");
                Assert.IsTrue(repo.Exists(LocalJsonSaveRepository.GetCampaignCheckpointSlotName(campE.CampaignId)), "Deve gravar o auto-checkpoint isolado cp_<campaignId>.");
                Assert.AreEqual("AeliraSlot1", repo.GetAllSlotSummaries()[0].HeroName, "Slot 1 continua 100% protegido.");

                // DeleteManualSlot apaga o slot e limpa ActiveSaveSlot / LastCheckpointSaveSlot
                Assert.IsTrue(campB.DeleteManualSlot(2, dir).Ok);
                Assert.IsFalse(repo.Exists("save_slot_2"));
                Assert.AreEqual(0, campB.ActiveSaveSlot);
                Assert.AreEqual(0, campB.LastCheckpointSaveSlot);
            }
            finally
            {
                if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);
            }
        }

        [Test]
        public void FirstPlanetEntryAutoSave_SavesToLastSaveSlot_OncePerPlanet_AndRespectsIsolationAndDreamGuard()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pd_first_entry_" + Guid.NewGuid().ToString("N"));
            try
            {
                var repo = new LocalJsonSaveRepository(dir);

                // Campanha A ocupa Slot 1; Campanha B salva manualmente no Slot 3 (último save spot do jogador)
                var campA = new GameSession();
                campA.Clock.SyncWithRealWorldClock = false;
                campA.ConfigureSaveRepository(repo);
                campA.ConfigureNewGameHero("CampAHero", true);
                Assert.IsTrue(campA.SaveToManualSlot(1, "Khar-Dûn · Slot 1", dir).Ok);

                var campB = new GameSession();
                campB.Clock.SyncWithRealWorldClock = false;
                campB.ConfigureSaveRepository(repo);
                campB.ConfigureNewGameHero("VesperaB", false);
                Assert.IsTrue(campB.SaveToManualSlot(3, "Nave-Mãe · Ponte", dir).Ok);
                Assert.AreEqual(3, campB.ActiveSaveSlot);

                // 1ª entrada em Vael-Mora deve salvar automaticamente no Slot 3 (último save spot do jogador!)
                var firstVm = campB.TryAutoSaveOnFirstPlanetEntry("planet_vael_mora", "Vael-Mora · Margem dos Destroços", "Scene_VaelMora", out int vmSlot, dir);
                Assert.IsTrue(firstVm.Ok, "1ª entrada em Vael-Mora deve salvar automaticamente.");
                Assert.AreEqual(3, vmSlot, "Deve sobrescrever o último save spot do jogador (Slot 3).");
                Assert.IsTrue(campB.HasAutoSavedFirstPlanetEntry("planet_vael_mora"));
                Assert.AreEqual("Scene_VaelMora", repo.GetAllSlotSummaries()[2].ActiveSceneName);
                Assert.AreEqual("CampAHero", repo.GetAllSlotSummaries()[0].HeroName, "Slot 1 de outra campanha jamais é tocado.");

                // 2ª entrada no mesmo planeta NÃO deve disparar novamente
                var secondVm = campB.TryAutoSaveOnFirstPlanetEntry("planet_vael_mora", "Vael-Mora · Margem dos Destroços", "Scene_VaelMora", out int vmSlot2, dir);
                Assert.IsFalse(secondVm.Ok, "2ª entrada no mesmo planeta não deve repetir o auto-save de 1ª entrada.");
                Assert.AreEqual(0, vmSlot2);

                // Recarregar o Slot 3 numa nova instância deve preservar AutoSavedFirstEntryPlanets
                var reloaded = new GameSession();
                reloaded.Clock.SyncWithRealWorldClock = false;
                reloaded.ConfigureSaveRepository(repo);
                Assert.IsTrue(reloaded.LoadFromManualSlot(3, dir).Ok);
                Assert.IsTrue(reloaded.HasAutoSavedFirstPlanetEntry("planet_vael_mora"), "Planeta já visitado deve persistir no JSON.");
                Assert.IsFalse(reloaded.TryAutoSaveOnFirstPlanetEntry("planet_vael_mora", "Vael-Mora", "Scene_VaelMora", out _, dir).Ok);

                // Entrar em um 2º planeta (Áurea-Nexo) dispara normalmente no mesmo último save spot (Slot 3)
                var firstAn = reloaded.TryAutoSaveOnFirstPlanetEntry("planet_aurea_nexo", "Áurea-Nexo · Cidade Estelar", "Scene_AureaNexo", out int anSlot, dir);
                Assert.IsTrue(firstAn.Ok, "1ª entrada em Áurea-Nexo deve salvar automaticamente.");
                Assert.AreEqual(3, anSlot);
                Assert.AreEqual("Scene_AureaNexo", repo.GetAllSlotSummaries()[2].ActiveSceneName);

                // Mundo dos Sonhos nunca dispara auto-save
                var dreamTicket = PlanetDiscover.Core.Dream.DreamWorldRules.MakeTicket("Scene_VaelMora", "vael_mora", "Camp", 0f, 0f, 0f, 0f);
                PlanetDiscover.Core.Dream.DreamWorldState.Begin(dreamTicket, 1);
                try
                {
                    var dreamRes = reloaded.TryAutoSaveOnFirstPlanetEntry("planet_dream_world", "Sonho", "Scene_DreamWorld", out int dreamSlot, dir);
                    Assert.IsFalse(dreamRes.Ok);
                    Assert.AreEqual(0, dreamSlot);
                }
                finally
                {
                    PlanetDiscover.Core.Dream.DreamWorldState.ForceAwake();
                }

                // ResetCampaignIdentityForNewGame limpa o histórico de 1ª entrada
                reloaded.ResetCampaignIdentityForNewGame();
                Assert.IsFalse(reloaded.HasAutoSavedFirstPlanetEntry("planet_vael_mora"));
            }
            finally
            {
                PlanetDiscover.Core.Dream.DreamWorldState.ForceAwake();
                if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);
            }
        }

        private static string StripJsonField(string json, string field)
        {
            string key = "\"" + field + "\":";
            int start = json.IndexOf(key, StringComparison.Ordinal);
            if (start < 0) return json;
            int i = start + key.Length;
            while (i < json.Length && char.IsWhiteSpace(json[i])) i++;
            if (i >= json.Length) return json;
            if (json[i] == '[')
            {
                int depth = 0;
                for (; i < json.Length; i++)
                {
                    if (json[i] == '[') depth++;
                    else if (json[i] == ']')
                    {
                        depth--;
                        if (depth == 0) { i++; break; }
                    }
                }
            }
            else if (json[i] == '"')
            {
                i++;
                while (i < json.Length && json[i] != '"') i++;
                if (i < json.Length) i++;
            }
            else
            {
                while (i < json.Length && json[i] != ',' && json[i] != '}') i++;
            }
            int end = i;
            int cutFrom = start;
            if (cutFrom > 0 && json[cutFrom - 1] == ',') cutFrom--;
            else if (end < json.Length && json[end] == ',') end++; // era o 1º campo do objeto: leva a vírgula seguinte
            return json.Remove(cutFrom, end - cutFrom);
        }

        private static CombatUnitState Make(string id, int hp, int mp, int maxHp, int maxMp)
        {
            return new CombatUnitState
            {
                UnitId = id,
                Name = id,
                IsPlayerTeam = true,
                ActiveJob = JobType.Colonist,
                BaseMaxHp = maxHp,
                CurrentHp = hp,
                BaseMaxMp = maxMp,
                CurrentMp = mp
            };
        }
    }
}
