using System;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;

namespace PlanetDiscover.Tests.EditMode
{
    public class ClassSkillBarAndCooldownTests
    {
        [Test]
        public void Protagonist_StartsAsHerdeiroDeAnu_With8ExclusiveSkills_AndStrictlyScalingCooldowns()
        {
            var session = new GameSession(9001);
            var hero = session.PlayerSquad[0];

            Assert.AreEqual(ClassSkillBarAndCooldownSystem.ProtagonistClassId, hero.ArcanaClassId);
            var slots = session.GetActiveHeroSkillBarSlots(hero);
            Assert.AreEqual(8, slots.Count);

            // Somente o slot básico (Corte Soberano) tem CD = 0s!
            Assert.IsTrue(slots[0].HasSkill);
            Assert.AreEqual("anu_corte_soberano", slots[0].SkillId);
            Assert.IsTrue(slots[0].IsBasicFreeSkill);
            Assert.AreEqual(0f, slots[0].CooldownTotalSeconds, 0.001f);

            // Todas as outras 7 habilidades têm CD crescente pela força!
            float prevCd = 0f;
            for (int i = 1; i < 8; i++)
            {
                Assert.IsTrue(slots[i].HasSkill, $"Slot {i} do Herdeiro de ANU deve ter skill.");
                Assert.IsTrue(slots[i].SkillId.StartsWith("anu_"), $"Slot {i} deve pertencer somente à classe Herdeiro de ANU.");
                Assert.Greater(slots[i].CooldownTotalSeconds, prevCd, $"Skill {slots[i].SkillId} deve ter CD maior que a anterior.");
                prevCd = slots[i].CooldownTotalSeconds;
            }
        }

        [Test]
        public void SwitchingClass_ShowsOnlyThatClassSkills_ZeroCrossClassLeakage()
        {
            var session = new GameSession(9002);
            var hero = session.PlayerSquad[0];
            hero.Level = 90;
            hero.ArcanaClassId = "vanguarda";

            var slots = session.GetActiveHeroSkillBarSlots(hero);
            Assert.AreEqual(8, slots.Count);
            Assert.AreEqual("vanguarda", slots[0].OwnerClassId);

            // Nenhum vazamento de habilidades do Herdeiro de ANU, Oráculo ou Ninja!
            foreach (var sl in slots)
            {
                if (!sl.HasSkill) continue;
                Assert.IsFalse(sl.SkillId.StartsWith("anu_"), "Não pode vazar skill do Herdeiro de ANU para Vanguarda.");
                Assert.IsFalse(sl.SkillId.StartsWith("ora_"), "Não pode vazar skill do Oráculo para Vanguarda.");
                Assert.IsFalse(sl.SkillId.StartsWith("esp_"), "Não pode vazar skill de Espectro/Ninja para Vanguarda.");
            }

            // Vanguarda tem 1 golpe básico (CD 0s) + 6 skills da classe (CD > 0s) + 1 slot vazio limpo!
            Assert.AreEqual(0f, slots[0].CooldownTotalSeconds, 0.001f);
            for (int i = 1; i <= 6; i++)
            {
                Assert.IsTrue(slots[i].HasSkill);
                Assert.Greater(slots[i].CooldownTotalSeconds, 0f);
            }
            Assert.IsFalse(slots[7].HasSkill, "Slot excedente deve ficar vazio (nunca repetir 'GOLPE').");
        }

        [Test]
        public void ArenaCombat_EnforcesRealCooldowns_ForBothHeroesAndMonsters()
        {
            var session = new GameSession(9003);
            session.StartFreeRoamArenaEncounter(isBossEncounter: false);
            var arena = session.ArenaCombat;
            Assert.IsNotNull(arena);

            // Slot 0 (básica) pode ser usada sem CD; Slot 1 (Lâmina do Destino, CD 5s) bloqueia spam imediato!
            var leader = arena.Get(session.ArenaLeaderUnitId);
            var foe = arena.Combatants.Find(c => !c.IsPlayerTeam && c.IsAlive);
            Assert.IsNotNull(leader);
            Assert.IsNotNull(foe);
            leader.PositionX = foe.PositionX - 1.8f;
            leader.PositionZ = foe.PositionZ;

            var firstCast = session.TryExecuteClassBarSlotInArena(1, out var slot1);
            Assert.IsTrue(firstCast.Ok, firstCast.Message);
            Assert.IsTrue(leader.IsSkillOnCooldown(slot1.SkillId));

            var spamCast = session.TryExecuteClassBarSlotInArena(1, out _);
            Assert.IsFalse(spamCast.Ok, "Skill em recarga não pode ser spammada!");

            // Avança tempo da arena -> CD zera e libera novamente
            arena.Tick(slot1.CooldownTotalSeconds + 0.5f);
            Assert.IsFalse(leader.IsSkillOnCooldown(slot1.SkillId));

            // Valida também que todas as skills dos monstros têm Cooldown escalonado (>= 10s normal, >= 32s ultimate)
            var hydra = MonsterBattleCatalog.Get("monster_mechanical_dragon");
            Assert.IsNotNull(hydra);
            foreach (var msk in hydra.Skills)
                Assert.GreaterOrEqual(msk.CooldownSeconds, 10f, $"Skill de monstro {msk.SkillId} deve respeitar CD mínimo.");
            var ult = hydra.Skills.Find(s => s.SkillId == "ms_dragon_overdrive");
            Assert.GreaterOrEqual(ult.CooldownSeconds, 32f, "Ultimate de chefe monstro deve ter CD alto (>= 32s).");
        }

        [Test]
        public void ProtagonistClassTitle_IsGendered_HerdeiroAndHerdeira()
        {
            Assert.AreEqual("Herdeiro de ANU", ClassSkillBarAndCooldownSystem.ProtagonistClassDisplayNameFor(false));
            Assert.AreEqual("Herdeira de ANU", ClassSkillBarAndCooldownSystem.ProtagonistClassDisplayNameFor(true));
            Assert.AreEqual("✦ HERDEIRO DE ANU", ClassSkillBarAndCooldownSystem.ClassBadgeText(null, false));
            Assert.AreEqual("✦ HERDEIRA DE ANU", ClassSkillBarAndCooldownSystem.ClassBadgeText("Herdeiro de ANU", true));
            Assert.AreEqual("✦ HERDEIRA DE ANU", ClassSkillBarAndCooldownSystem.ClassBadgeText("herdeiro_anu", true));
            Assert.AreEqual("✦ VANGUARDA", ClassSkillBarAndCooldownSystem.ClassBadgeText("Vanguarda", true));
            Assert.AreEqual("Portador de ANU", ClassSkillBarAndCooldownSystem.BearerHonorific(false));
            Assert.AreEqual("Portadora de ANU", ClassSkillBarAndCooldownSystem.BearerHonorific(true));
        }
    }
}
