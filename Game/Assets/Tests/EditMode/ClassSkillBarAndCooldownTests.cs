using System;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;

namespace PlanetDiscover.Tests.EditMode
{
    public class ClassSkillBarAndCooldownTests
    {
        /// <summary>Barra livre (hotbar): só skill aprendida ocupa slot. Aprende todas as skills da classe para testar o catálogo inteiro.</summary>
        private static void LearnWholePool(CombatUnitState unit)
        {
            var pool = ClassSkillBarAndCooldownSystem.ResolveSkillPool(unit, null, out _, out _);
            foreach (var e in pool) unit.SetSkillRank(e.Id, 1);
        }

        [Test]
        public void Protagonist_StartsAsHerdeiroDeAnu_With8ExclusiveSkills_AndStrictlyScalingCooldowns()
        {
            var session = new GameSession(9001);
            var hero = session.PlayerSquad[0];

            Assert.AreEqual(ClassSkillBarAndCooldownSystem.ProtagonistClassId, hero.ArcanaClassId);
            // Barra livre: no início só as skills aprendidas ocupam slot (as outras entram sozinhas ao aprender).
            var startSlots = session.GetActiveHeroSkillBarSlots(hero);
            Assert.AreEqual(8, startSlots.Count);
            Assert.AreEqual("anu_corte_soberano", startSlots[0].SkillId);
            Assert.AreEqual("anu_lamina_astral", startSlots[1].SkillId);
            for (int i = 2; i < 8; i++) Assert.IsFalse(startSlots[i].HasSkill, $"Slot {i} começa vazio (skill não aprendida).");

            LearnWholePool(hero);
            var slots = session.GetActiveHeroSkillBarSlots(hero);
            Assert.AreEqual(8, slots.Count);

            // O slot básico (Corte Soberano) tem CD mínimo de 1s e custo mínimo de 5 MP!
            Assert.IsTrue(slots[0].HasSkill);
            Assert.AreEqual("anu_corte_soberano", slots[0].SkillId);
            Assert.IsTrue(slots[0].IsBasicFreeSkill);
            Assert.AreEqual(ClassSkillBarAndCooldownSystem.MinBasicCooldownSeconds, slots[0].CooldownTotalSeconds, 0.001f);
            Assert.GreaterOrEqual(slots[0].MpCost, ClassSkillBarAndCooldownSystem.MinBasicMpCost);

            // Todas as outras 7 habilidades têm CD crescente pela força!
            float prevCd = slots[0].CooldownTotalSeconds;
            for (int i = 1; i < 8; i++)
            {
                Assert.IsTrue(slots[i].HasSkill, $"Slot {i} do Herdeiro de ANU deve ter skill.");
                Assert.IsTrue(slots[i].SkillId.StartsWith("anu_"), $"Slot {i} deve pertencer somente à classe Herdeiro de ANU.");
                Assert.Greater(slots[i].CooldownTotalSeconds, prevCd, $"Skill {slots[i].SkillId} deve ter CD maior que a anterior.");
                Assert.GreaterOrEqual(slots[i].MpCost, ClassSkillBarAndCooldownSystem.MinBasicMpCost);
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
            LearnWholePool(hero);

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

            // Vanguarda tem 1 golpe básico (CD 1s, 5 MP) + 6 skills da classe (CD >= 5s, >= 5 MP) + 1 slot vazio limpo!
            Assert.AreEqual(ClassSkillBarAndCooldownSystem.MinBasicCooldownSeconds, slots[0].CooldownTotalSeconds, 0.001f);
            Assert.GreaterOrEqual(slots[0].MpCost, ClassSkillBarAndCooldownSystem.MinBasicMpCost);
            for (int i = 1; i <= 6; i++)
            {
                Assert.IsTrue(slots[i].HasSkill);
                Assert.GreaterOrEqual(slots[i].CooldownTotalSeconds, 5f);
                Assert.GreaterOrEqual(slots[i].MpCost, ClassSkillBarAndCooldownSystem.MinBasicMpCost);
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

            // Slot 0 (básica, CD 1s / 5 MP) e Slot 1 (Lâmina do Destino, CD 5s) bloqueiam spam imediato!
            var leader = arena.Get(session.ArenaLeaderUnitId);
            var foe = arena.Combatants.Find(c => !c.IsPlayerTeam && c.IsAlive);
            Assert.IsNotNull(leader);
            Assert.IsNotNull(foe);
            leader.PositionX = foe.PositionX - 1.8f;
            leader.PositionZ = foe.PositionZ;

            var basicCast = session.TryExecuteClassBarSlotInArena(0, out var slot0);
            Assert.IsTrue(basicCast.Ok, basicCast.Message);
            Assert.IsTrue(leader.IsSkillOnCooldown(slot0.SkillId), "Habilidade básica (slot 0) também deve entrar em recarga de 1s!");
            var basicSpam = session.TryExecuteClassBarSlotInArena(0, out _);
            Assert.IsFalse(basicSpam.Ok, "Habilidade básica em recarga de 1s não pode ser spammada!");
            arena.Tick(slot0.CooldownTotalSeconds + 0.2f);
            Assert.IsFalse(leader.IsSkillOnCooldown(slot0.SkillId));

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
                Assert.IsFalse(slotsBefore[i].HasSkill, $"Slot {i} está 0/5 na árvore: não entra na barra só por nível!");

            var usableBefore = ExperienceSystem.GetUsableCombatSkills(hero);
            Assert.IsFalse(usableBefore.Exists(s => s.Id == "anu_passo_dimensional"), "Skill 0/5 não pode aparecer em GetUsableCombatSkills.");

            // Na Arena 360°, tentar usar o slot 2 (Passo Dimensional) deve ser bloqueado!
            session.StartFreeRoamArenaEncounter(isBossEncounter: false);
            var blockedCast = session.TryExecuteClassBarSlotInArena(2, out var slot2Before);
            Assert.IsFalse(blockedCast.Ok, "Skill não desbloqueada (0/5) não pode ser lançada na Arena!");
            Assert.IsFalse(slot2Before.HasSkill, "Slot 3 está vazio: nada para lançar.");

            // Desbloqueia Passo Dimensional (1/5) na Árvore de Habilidades -> agora libera na barra!
            Assert.IsTrue(SkillTreeSystem.TryUnlockOrUpgrade(hero, "anu_passo_dimensional", out _));
            Assert.AreEqual(1, hero.GetSkillRank("anu_passo_dimensional"));

            var slotsAfter = session.GetActiveHeroSkillBarSlots(hero);
            Assert.IsTrue(slotsAfter[2].IsUnlocked, "Após desbloquear na árvore (1/5), Passo Dimensional deve liberar na barra.");
            Assert.IsFalse(slotsAfter[2].RequiresSkillTreeUnlock);
            Assert.AreEqual("anu_passo_dimensional", slotsAfter[2].SkillId, "Skill aprendida entra sozinha no próximo slot livre.");
            Assert.IsFalse(slotsAfter[3].HasSkill, "Demais skills 0/5 continuam fora da barra.");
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

        [Test]
        public void AllClassesLegendariesAndSpecialMage_HaveValidCalibratedCooldowns_AndMinimum5MpAnd1sCooldown()
        {
            AetherChroniclesCatalog.EnsureInitialized();
            SkillTreeSystem.EnsureInitialized();
            var unit = new CombatUnitState { UnitId = "audit_hero", Level = 95 };

            // 1. Audita todas as 22 Classes Arcanas + Herdeiro de ANU + Classe Especial Arconte do Éter + 9 Lendários
            var classIds = new System.Collections.Generic.List<string>
            {
                ClassSkillBarAndCooldownSystem.ProtagonistClassId,
                SpecialCosmicMageClassSystem.ClassId
            };
            foreach (var c in AetherChroniclesCatalog.AllClasses) classIds.Add(c.Id);
            foreach (var l in AetherChroniclesCatalog.AllLegendaries) classIds.Add(l.Id);

            foreach (string cid in classIds)
            {
                unit.ArcanaClassId = cid;
                LearnWholePool(unit);
                var slots = ClassSkillBarAndCooldownSystem.ResolveSkillBarSlots(unit);
                Assert.AreEqual(8, slots.Count, $"Classe {cid} deve gerar 8 slots.");
                Assert.IsTrue(slots[0].IsBasicFreeSkill, $"Slot 0 de {cid} deve ser golpe básico inicial.");
                Assert.AreEqual(ClassSkillBarAndCooldownSystem.MinBasicCooldownSeconds, slots[0].CooldownTotalSeconds, 0.001f, $"Slot 0 de {cid} deve ter CD mínimo de 1s.");
                Assert.GreaterOrEqual(slots[0].MpCost, ClassSkillBarAndCooldownSystem.MinBasicMpCost, $"Slot 0 de {cid} deve custar no mínimo 5 MP.");

                for (int i = 1; i < slots.Count; i++)
                {
                    if (!slots[i].HasSkill) continue;
                    Assert.IsFalse(slots[i].IsBasicFreeSkill, $"Slot {i} ({slots[i].SkillId}) em {cid} NÃO pode ser básico inicial.");
                    Assert.GreaterOrEqual(slots[i].CooldownTotalSeconds, 5f,
                        $"Skill {slots[i].SkillId} em {cid} deve ter CD >= 5s.");
                    Assert.GreaterOrEqual(slots[i].MpCost, ClassSkillBarAndCooldownSystem.MinBasicMpCost,
                        $"Skill {slots[i].SkillId} em {cid} deve custar >= 5 MP.");
                }
            }

            // 2. Audita JobCatalog.Skills (TODA skill ativa tem >= 5 MP e >= 1s CD; especiais têm >= 5s CD)
            foreach (var sk in JobCatalog.Skills)
            {
                if (sk == null || sk.Kind != SkillKind.Active) continue;
                Assert.GreaterOrEqual(sk.MpCost, ClassSkillBarAndCooldownSystem.MinBasicMpCost, $"JobCatalog.Skill {sk.Id} deve custar >= 5 MP!");
                if (ClassSkillBarAndCooldownSystem.IsBasicFreeSkill(sk.Id))
                    Assert.AreEqual(ClassSkillBarAndCooldownSystem.MinBasicCooldownSeconds, sk.CooldownSeconds, 0.001f);
                else
                    Assert.GreaterOrEqual(sk.CooldownSeconds, 5f, $"JobCatalog.Skill {sk.Id} sem cooldown válido!");
            }

            // 3. Audita TODOS os nós ativos da Árvore de Habilidades (incluindo suc_rush / todas as skills iniciais)
            foreach (var node in SkillTreeSystem.AllNodes)
            {
                if (node == null || node.Kind != SkillKind.Active) continue;
                Assert.GreaterOrEqual(node.MpCost, ClassSkillBarAndCooldownSystem.MinBasicMpCost,
                    $"SkillTree node {node.SkillId} ({node.TitlePt}) deve custar >= 5 MP!");
                Assert.GreaterOrEqual(node.CooldownSeconds, ClassSkillBarAndCooldownSystem.MinBasicCooldownSeconds,
                    $"SkillTree node {node.SkillId} ({node.TitlePt}) deve ter recarga >= 1s!");
            }
        }

        [Test]
        public void SpecialCosmicMage_ArconteDoEter_HasPlanetaryResist_Pressagio_Ground_TwoChains_And5MinSingleTargetMeteor()
        {
            AetherChroniclesCatalog.EnsureInitialized();
            var unit = new CombatUnitState
            {
                UnitId = "hero_eter",
                Level = 50,
                ArcanaClassId = SpecialCosmicMageClassSystem.ClassId
            };

            LearnWholePool(unit);
            // 1. Barra: Básico (0s) + Chão (14s) + Chain 1 (16s) + Chain 2 (24s) + Meteoro Luz/Escuridão (300s = 5 min)
            var slots = ClassSkillBarAndCooldownSystem.ResolveSkillBarSlots(unit);
            Assert.AreEqual(SpecialCosmicMageClassSystem.SkillGroundId, slots[1].SkillId);
            Assert.AreEqual(14f, slots[1].CooldownTotalSeconds, 0.01f);
            Assert.AreEqual(PlanetDiscover.Presentation.SkillDeliveryType.GroundTarget, PlanetDiscover.Presentation.SkillDeliveryRules.ForSlot(slots[1]).Type);

            Assert.AreEqual(SpecialCosmicMageClassSystem.SkillChain1Id, slots[2].SkillId);
            Assert.AreEqual(16f, slots[2].CooldownTotalSeconds, 0.01f);
            Assert.AreEqual(PlanetDiscover.Presentation.SkillDeliveryType.Projectile, PlanetDiscover.Presentation.SkillDeliveryRules.ForSlot(slots[2]).Type);
            Assert.AreEqual(5, PlanetDiscover.Presentation.SkillHitRules.ParseChainTargets(slots[2].Description));

            Assert.AreEqual(SpecialCosmicMageClassSystem.SkillChain2Id, slots[3].SkillId);
            Assert.AreEqual(24f, slots[3].CooldownTotalSeconds, 0.01f);
            Assert.AreEqual(PlanetDiscover.Presentation.SkillDeliveryType.Projectile, PlanetDiscover.Presentation.SkillDeliveryRules.ForSlot(slots[3]).Type);
            Assert.AreEqual(6, PlanetDiscover.Presentation.SkillHitRules.ParseChainTargets(slots[3].Description));

            Assert.AreEqual(SpecialCosmicMageClassSystem.SkillMeteorUltId, slots[4].SkillId);
            Assert.AreEqual(300f, slots[4].CooldownTotalSeconds, 0.01f, "Meteoro de Luz e Escuridão deve levar 5 minutos (300s) para recarregar.");
            Assert.IsFalse(slots[4].IsAreaOfEffect, "Meteoro de Luz e Escuridão deve acertar apenas 1 único inimigo marcado.");
            Assert.AreEqual(PlanetDiscover.Presentation.SkillDeliveryType.Single, PlanetDiscover.Presentation.SkillDeliveryRules.ForSlot(slots[4]).Type);
            Assert.AreEqual("5m00s", PlanetDiscover.Presentation.UI.SkillCooldownRadialModel.FormatRemaining(300f));

            // 2. Passiva 1 — Sintonia Vital Planetária (+35% resistência natural ao ambiente atual)
            Assert.AreEqual(0.65f, SpecialCosmicMageClassSystem.ComputePlanetaryIncomingDamageMultiplier(
                unit, ElementType.Fire, "planet_khardun", PlanetDiscover.Core.World.PlanetBiome.Volcanic), 0.001f);
            Assert.AreEqual(0.65f, SpecialCosmicMageClassSystem.ComputePlanetaryIncomingDamageMultiplier(
                unit, ElementType.Water, "planet_oceania", PlanetDiscover.Core.World.PlanetBiome.Oceanic), 0.001f);
            Assert.AreEqual(1.00f, SpecialCosmicMageClassSystem.ComputePlanetaryIncomingDamageMultiplier(
                unit, ElementType.Ice, "planet_khardun", PlanetDiscover.Core.World.PlanetBiome.Volcanic), 0.001f);

            // 3. Passiva 2 — Presságio reduz DEF Física e DEF Mágica (comuns, Generais e Chefes!)
            var statuses = new System.Collections.Generic.List<ActiveStatusEffect>
            {
                new ActiveStatusEffect { Type = StatusEffectType.Pressagio, RemainingSeconds = 5f }
            };
            Assert.AreEqual(0.75f, PlanetDiscover.Presentation.MapStatusRules.DefenseMultiplierForRank(statuses, PlanetDiscover.Presentation.StatusTargetRank.Common), 0.001f);
            Assert.AreEqual(0.75f, PlanetDiscover.Presentation.MapStatusRules.MagicDefenseMultiplierForRank(statuses, PlanetDiscover.Presentation.StatusTargetRank.Common), 0.001f);
            Assert.AreEqual(0.85f, PlanetDiscover.Presentation.MapStatusRules.DefenseMultiplierForRank(statuses, PlanetDiscover.Presentation.StatusTargetRank.Boss), 0.001f);
            Assert.AreEqual(0.85f, PlanetDiscover.Presentation.MapStatusRules.MagicDefenseMultiplierForRank(statuses, PlanetDiscover.Presentation.StatusTargetRank.Boss), 0.001f);
        }

        [Test]
        public void PartyAndClassSwap_AreStrictlyBlocked_WhileAnySkillIsOnCooldown()
        {
            var session = new GameSession(9099);
            var mage = new CombatUnitState
            {
                UnitId = "ally_eter",
                Name = "Mago Cósmico",
                Level = 30,
                ArcanaClassId = SpecialCosmicMageClassSystem.ClassId
            };
            Assert.IsTrue(session.AddRecruitToRoster(mage).Ok);
            Assert.IsTrue(session.IsUnitActiveInParty(mage.UnitId));

            // Lança Meteoro de Luz e Escuridão (300s cooldown) -> NÃO pode ser tirado do grupo nem trocar de classe!
            mage.SetSkillCooldown(SpecialCosmicMageClassSystem.SkillMeteorUltId, 300f);
            Assert.IsTrue(mage.HasAnySkillOnCooldown());

            var removeRes = session.SetUnitActiveInParty(mage.UnitId, false);
            Assert.IsFalse(removeRes.Ok, "Não pode retirar personagem da party enquanto houver qualquer magia em cooldown!");
            Assert.IsTrue(session.IsUnitActiveInParty(mage.UnitId));

            var swapClassRes = session.SwitchUnitArcanaClass(mage.UnitId, "sucateiro");
            Assert.IsFalse(swapClassRes.Ok, "Não pode trocar classe do personagem enquanto houver qualquer magia em cooldown!");
            Assert.IsFalse(ArcanaProfessionCatalog.ApplyProfessionToUnit(mage, "sucateiro"));

            // Zera o cooldown -> volta a permitir retirar do grupo e trocar de classe normalmente
            mage.SkillCooldowns.Clear();
            Assert.IsFalse(mage.HasAnySkillOnCooldown());
            Assert.IsTrue(session.SetUnitActiveInParty(mage.UnitId, false).Ok);
            Assert.IsFalse(session.IsUnitActiveInParty(mage.UnitId));
        }
    }
}
