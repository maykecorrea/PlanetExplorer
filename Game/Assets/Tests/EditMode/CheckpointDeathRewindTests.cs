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
