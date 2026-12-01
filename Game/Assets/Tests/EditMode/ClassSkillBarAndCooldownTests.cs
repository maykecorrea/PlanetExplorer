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

        [Test]
        public void UnlearnedSkill_WithRankZero_RemainsLockedEvenWhenHeroMeetsLevelRequirement_UntilUnlockedInTree()
        {
            SkillTreeSystem.EnsureInitialized();
            var session = new GameSession(9015);
            var hero = session.PlayerSquad[0];

            // Herói já está no Nv.40 (acima de Passo Dimensional Nv.3 e todas as outras skills),
            // mas só possui Corte Soberano (1/5) e Lâmina do Destino (1/5) aprendidas na Árvore!
            hero.Level = 40;
            ExperienceSystem.GrantJobPoints(hero, JobType.Colonist, 1000);
            Assert.AreEqual(0, hero.GetSkillRank("anu_passo_dimensional"));

            var slotsBefore = session.GetActiveHeroSkillBarSlots(hero);
            Assert.IsTrue(slotsBefore[0].IsUnlocked, "Corte Soberano (básica) deve ficar liberada.");
            Assert.IsTrue(slotsBefore[1].IsUnlocked, "Lâmina do Destino (1/5) deve ficar liberada.");
            for (int i = 2; i < slotsBefore.Count; i++)
            {
                Assert.IsFalse(slotsBefore[i].IsUnlocked, $"Slot {i} ({slotsBefore[i].SkillId}) está 0/5 na árvore e NÃO pode liberar só por nível!");
                Assert.IsTrue(slotsBefore[i].RequiresSkillTreeUnlock, $"Slot {i} já cumpre o nível e deve indicar desbloqueio na aba Magias.");
            }

            var usableBefore = ExperienceSystem.GetUsableCombatSkills(hero);
            Assert.IsFalse(usableBefore.Exists(s => s.Id == "anu_passo_dimensional"), "Skill 0/5 não pode aparecer em GetUsableCombatSkills.");

            // Na Arena 360°, tentar usar o slot 2 (Passo Dimensional) deve ser bloqueado!
            session.StartFreeRoamArenaEncounter(isBossEncounter: false);
            var blockedCast = session.TryExecuteClassBarSlotInArena(2, out var slot2Before);
            Assert.IsFalse(blockedCast.Ok, "Skill não desbloqueada (0/5) não pode ser lançada na Arena!");
            Assert.IsFalse(slot2Before.IsUnlocked);
            StringAssert.Contains("Magias", blockedCast.Message);

            // Desbloqueia Passo Dimensional (1/5) na Árvore de Habilidades -> agora libera na barra!
            Assert.IsTrue(SkillTreeSystem.TryUnlockOrUpgrade(hero, "anu_passo_dimensional", out _));
            Assert.AreEqual(1, hero.GetSkillRank("anu_passo_dimensional"));

            var slotsAfter = session.GetActiveHeroSkillBarSlots(hero);
            Assert.IsTrue(slotsAfter[2].IsUnlocked, "Após desbloquear na árvore (1/5), Passo Dimensional deve liberar na barra.");
            Assert.IsFalse(slotsAfter[2].RequiresSkillTreeUnlock);
            Assert.IsFalse(slotsAfter[3].IsUnlocked, "Demais skills 0/5 continuam travadas.");
        }

        [Test]
        public void HoldSpacePrimaryAttack_ContinuouslyChainsStrikesAndAutoAcquiresNextTarget()
        {
            // Segurando Espaço sem alvo vivo -> adquire automaticamente o próximo inimigo próximo
            Assert.IsTrue(PlanetDiscover.Presentation.KharDunWorldCombatController.ShouldAcquireHoldAttackTarget(attackPressed: false, attackHeld: true, hasLivingTarget: false));
            Assert.IsFalse(PlanetDiscover.Presentation.KharDunWorldCombatController.ShouldAcquireHoldAttackTarget(attackPressed: false, attackHeld: true, hasLivingTarget: true));
            Assert.IsFalse(PlanetDiscover.Presentation.KharDunWorldCombatController.ShouldAcquireHoldAttackTarget(attackPressed: false, attackHeld: false, hasLivingTarget: false));

            // Segurando Espaço mantém combo contínuo mesmo em alvo ainda parado (sem precisar clicar repetidamente)
            Assert.IsTrue(PlanetDiscover.Presentation.KharDunWorldCombatController.ShouldChainContinuousBasicAttack(
                bufferedAttack: false, withinComboWindow: false, attackHeld: true, targetAlreadyAggro: false));
            Assert.IsFalse(PlanetDiscover.Presentation.KharDunWorldCombatController.ShouldChainContinuousBasicAttack(
                bufferedAttack: false, withinComboWindow: false, attackHeld: false, targetAlreadyAggro: false));
        }
    }
}
