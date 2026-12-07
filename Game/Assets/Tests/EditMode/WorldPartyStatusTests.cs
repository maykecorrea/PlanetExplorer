using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Golpe de monstro do mapa aplica o InflictsStatus no herói/parceiro (chance, resistência, imunidade, duração)
    /// e Burn/Poison causam dano por tick no herói/parceiro (balanceado, nunca nocauteia).
    /// </summary>
    public class WorldPartyStatusTests
    {
        private static CombatUnitState NewHero(int maxHp = 110)
        {
            return new CombatUnitState { UnitId = "hero_t", Name = "Teste", BaseMaxHp = maxHp, CurrentHp = maxHp };
        }

        private static WorldMonsterStatusRules.Offer Offer(StatusEffectType t, float chance, float seconds = 6f)
            => new WorldMonsterStatusRules.Offer { Type = t, BaseChance = chance, Seconds = seconds, Element = WorldMonsterStatusRules.ElementOf(t) };

        // ---------- Resolução do status por espécie ----------

        [Test]
        public void Crab_Soldier_Inflicts_Burn_6s_At_Soldier_Chance()
        {
            var o = WorldMonsterStatusRules.Resolve(KharDunCrabRules.CommonCrabSpeciesId, MonsterCombatRank.Soldier, 0.5);
            Assert.AreEqual(StatusEffectType.Burn, o.Type);
            Assert.AreEqual(WorldMonsterStatusRules.FireBurnSeconds, o.Seconds, 1e-4f);
            Assert.AreEqual(WorldMonsterStatusRules.SoldierBaseChance, o.BaseChance, 1e-4f);
            Assert.AreEqual(ElementType.Fire, o.Element);
        }

        [Test]
        public void Earth_Soldier_Has_No_Status_But_Earth_General_Slows()
        {
            Assert.IsTrue(WorldMonsterStatusRules.Resolve("khardun_scout_weak", MonsterCombatRank.Soldier, 0.5).IsNone);
            var g = WorldMonsterStatusRules.Resolve("monster_colosso_pedra_general", MonsterCombatRank.General, 0.5);
            Assert.AreEqual(StatusEffectType.Slow, g.Type);
            Assert.AreEqual(WorldMonsterStatusRules.GeneralBaseChance, g.BaseChance, 1e-4f);
        }

        [Test]
        public void Unknown_Or_Empty_Species_Has_No_Status()
        {
            Assert.IsTrue(WorldMonsterStatusRules.Resolve(null, MonsterCombatRank.Soldier, 0.5).IsNone);
            Assert.IsTrue(WorldMonsterStatusRules.Resolve("", MonsterCombatRank.Soldier, 0.5).IsNone);
            Assert.IsTrue(WorldMonsterStatusRules.Resolve("especie_que_nao_existe_xyz", MonsterCombatRank.Soldier, 0.5).IsNone);
        }

        [Test]
        public void BattleProfile_InflictsStatus_Is_Used_For_Species_With_Profile()
        {
            var o = WorldMonsterStatusRules.Resolve("mecha_bee_sentinel", MonsterCombatRank.Soldier, 0.0);
            Assert.AreEqual(StatusEffectType.Poison, o.Type);
            Assert.AreEqual(8f, o.Seconds, 1e-4f);
        }

        [Test]
        public void Every_BattleProfile_Offer_Is_A_Debuff_With_Clamped_Duration_And_Chance()
        {
            double[] rolls = { 0.0, 0.5, 0.999 };
            foreach (var kv in MonsterBattleCatalog.All)
            foreach (var roll in rolls)
            {
                var o = WorldMonsterStatusRules.Resolve(kv.Key, MonsterCombatRank.General, roll);
                if (o.IsNone) continue;
                Assert.IsTrue(PotionBuffSystem.IsDebuff(o.Type) || WorldMonsterStatusRules.IsHeavyControl(o.Type), $"{kv.Key}: {o.Type} não é debuff");
                Assert.GreaterOrEqual(o.Seconds, 1f, kv.Key);
                Assert.LessOrEqual(o.Seconds, WorldMonsterStatusRules.MaxSeconds, kv.Key);
                Assert.LessOrEqual(o.BaseChance, WorldMonsterStatusRules.GeneralBaseChance + 1e-4f, kv.Key);
                if (WorldMonsterStatusRules.IsHeavyControl(o.Type))
                    Assert.LessOrEqual(o.Seconds, WorldMonsterStatusRules.HeavyControlMaxSeconds + 1e-4f, $"{kv.Key}: controle pesado longo demais");
            }
        }

        // ---------- Chance, resistência, imunidade ----------

        [Test]
        public void Resistance_Reduces_Chance_Fire_For_Burn_Poison_For_Poison()
        {
            var u = NewHero();
            var burn = Offer(StatusEffectType.Burn, 0.4f);
            Assert.AreEqual(0.4f, WorldMonsterStatusRules.EffectiveChance(u, burn), 1e-4f);
            u.Resistances.Fire = 50;
            Assert.AreEqual(0.2f, WorldMonsterStatusRules.EffectiveChance(u, burn), 1e-4f);
            u.Resistances.Fire = 100;
            Assert.AreEqual(0f, WorldMonsterStatusRules.EffectiveChance(u, burn), 1e-4f);
            var poison = Offer(StatusEffectType.Poison, 0.4f);
            Assert.AreEqual(0.4f, WorldMonsterStatusRules.EffectiveChance(u, poison), 1e-4f, "Fogo não protege de Veneno");
            u.Resistances.Poison = 25;
            Assert.AreEqual(0.3f, WorldMonsterStatusRules.EffectiveChance(u, poison), 1e-4f);
        }

        [Test]
        public void TryInflict_Applies_Then_Refreshes_And_Keeps_Longest_Duration()
        {
            var u = NewHero();
            var rng = new System.Random(1);
            Assert.AreEqual(WorldMonsterStatusRules.Outcome.Applied, WorldMonsterStatusRules.TryInflict(u, Offer(StatusEffectType.Burn, 1f, 6f), rng));
            Assert.IsTrue(MapStatusRules.Has(u.Statuses, StatusEffectType.Burn));
            u.Statuses[0].RemainingSeconds = 2f;
            Assert.AreEqual(WorldMonsterStatusRules.Outcome.Refreshed, WorldMonsterStatusRules.TryInflict(u, Offer(StatusEffectType.Burn, 1f, 6f), rng));
            Assert.AreEqual(1, u.Statuses.Count);
            Assert.AreEqual(6f, u.Statuses[0].RemainingSeconds, 1e-4f);
        }

        [Test]
        public void TryInflict_Zero_Chance_Or_Full_Resistance_Never_Applies()
        {
            var u = NewHero();
            var rng = new System.Random(2);
            for (int i = 0; i < 50; i++)
                Assert.AreEqual(WorldMonsterStatusRules.Outcome.NotRolled, WorldMonsterStatusRules.TryInflict(u, Offer(StatusEffectType.Slow, 0f), rng));
            u.Resistances.Fire = 100;
            for (int i = 0; i < 50; i++)
                Assert.AreEqual(WorldMonsterStatusRules.Outcome.NotRolled, WorldMonsterStatusRules.TryInflict(u, Offer(StatusEffectType.Burn, 1f), rng));
            Assert.AreEqual(0, u.Statuses.Count);
        }

        [Test]
        public void TryInflict_Debuff_Immunity_Potion_Blocks()
        {
            var u = NewHero();
            u.ActivePotionBuffs.Add(new ActivePotionBuff { GrantsDebuffImmunity = true, RemainingSeconds = 30f });
            Assert.IsTrue(u.HasDebuffImmunity);
            Assert.AreEqual(WorldMonsterStatusRules.Outcome.Immune, WorldMonsterStatusRules.TryInflict(u, Offer(StatusEffectType.Poison, 1f), new System.Random(3)));
            Assert.AreEqual(0, u.Statuses.Count);
        }

        [Test]
        public void TryInflict_Ignores_Downed_Or_Dead_Targets_And_Null_Rng()
        {
            var u = NewHero();
            u.IsDowned = true;
            Assert.AreEqual(WorldMonsterStatusRules.Outcome.NoOffer, WorldMonsterStatusRules.TryInflict(u, Offer(StatusEffectType.Burn, 1f), new System.Random(4)));
            var v = NewHero();
            v.CurrentHp = 0;
            Assert.AreEqual(WorldMonsterStatusRules.Outcome.NoOffer, WorldMonsterStatusRules.TryInflict(v, Offer(StatusEffectType.Burn, 1f), new System.Random(4)));
            var w = NewHero();
            Assert.AreEqual(WorldMonsterStatusRules.Outcome.NotRolled, WorldMonsterStatusRules.TryInflict(w, Offer(StatusEffectType.Burn, 1f), null));
            Assert.AreEqual(WorldMonsterStatusRules.Outcome.NoOffer, WorldMonsterStatusRules.TryInflict(w, default, new System.Random(4)));
        }

        [Test]
        public void TryInflict_Hit_Rate_Matches_Chance_Statistically()
        {
            var rng = new System.Random(12345);
            int hits = 0, n = 4000;
            var offer = Offer(StatusEffectType.Burn, WorldMonsterStatusRules.SoldierBaseChance);
            for (int i = 0; i < n; i++)
            {
                var u = NewHero();
                if (WorldMonsterStatusRules.TryInflict(u, offer, rng) == WorldMonsterStatusRules.Outcome.Applied) hits++;
            }
            Assert.AreEqual(WorldMonsterStatusRules.SoldierBaseChance, hits / (float)n, 0.03f);
        }

        // ---------- DoT no herói/parceiro ----------

        [Test]
        public void PartyDot_Damage_Per_Tick_Is_Percent_Of_MaxHp_With_Minimum_1()
        {
            Assert.AreEqual(5, MapStatusRules.PartyDotDamage(StatusEffectType.Burn, 200, 0f));   // 2,5%
            Assert.AreEqual(7, MapStatusRules.PartyDotDamage(StatusEffectType.Poison, 200, 0f)); // 3,5%
            Assert.AreEqual(1, MapStatusRules.PartyDotDamage(StatusEffectType.Burn, 10, 0f));
            Assert.AreEqual(4, MapStatusRules.PartyDotDamage(StatusEffectType.Poison, 200, 50f)); // 7 * 0,5 = 3,5 → 4
            Assert.AreEqual(0, MapStatusRules.PartyDotDamage(StatusEffectType.Burn, 200, 100f), "imunidade total");
        }

        [Test]
        public void TickParty_Burn_Ticks_Every_2s_For_Duration()
        {
            var list = new List<ActiveStatusEffect> { new ActiveStatusEffect { Type = StatusEffectType.Burn, RemainingSeconds = 6f } };
            int ticks = 0;
            for (int i = 0; i < 61; i++) ticks += MapStatusRules.TickParty(list, 0.1f, 110).BurnDamage; // 61 passos: float de 0,1 s não soma exatamente 6,0
            Assert.AreEqual(3, ticks, "6 s de Queimadura = 3 ticks de 2 s");
            Assert.AreEqual(0, list.Count, "expirou");
        }

        [Test]
        public void TickParty_Poison_Reports_Ticks_And_Regen_Still_Uses_4s()
        {
            var list = new List<ActiveStatusEffect>
            {
                new ActiveStatusEffect { Type = StatusEffectType.Poison, RemainingSeconds = 10f },
                new ActiveStatusEffect { Type = StatusEffectType.Regen, RemainingSeconds = 10f }
            };
            var r = MapStatusRules.TickParty(list, 4f, 100);
            Assert.AreEqual(2, r.Damage, "4 s = 2 ticks de Veneno");
            Assert.AreEqual(10, r.Heal, "Regen: 1 tick de 10% a cada 4 s");
        }

        [Test]
        public void Enemy_Tick_Is_Unchanged_4s_Percent_Damage()
        {
            var list = new List<ActiveStatusEffect> { new ActiveStatusEffect { Type = StatusEffectType.Burn, RemainingSeconds = 10f } };
            var r = MapStatusRules.Tick(list, 4f, 100);
            Assert.AreEqual((int)Math.Round(100 * MapStatusRules.BurnMaxHpFractionPerTick), r.BurnDamage);
        }

        [Test]
        public void Dot_Never_Knocks_Out_Keeps_One_Hp()
        {
            int hp = 5;
            Assert.AreEqual(4, MapStatusRules.ApplyDotKeepingOneHp(ref hp, 9));
            Assert.AreEqual(1, hp);
            Assert.AreEqual(0, MapStatusRules.ApplyDotKeepingOneHp(ref hp, 3));
            Assert.AreEqual(1, hp);
            int h2 = 50;
            Assert.AreEqual(7, MapStatusRules.ApplyDotKeepingOneHp(ref h2, 7));
            Assert.AreEqual(43, h2);
        }

        [Test]
        public void Dot_Balance_Full_Duration_Is_Under_Fifteen_Percent_Of_MaxHp()
        {
            foreach (var t in new[] { StatusEffectType.Burn, StatusEffectType.Poison })
            {
                int maxHp = 400;
                var list = new List<ActiveStatusEffect> { new ActiveStatusEffect { Type = t, RemainingSeconds = 8f } };
                int ticks = 0;
                for (int i = 0; i < 80; i++)
                {
                    var r = MapStatusRules.TickParty(list, 0.1f, maxHp);
                    ticks += r.Damage + r.BurnDamage;
                }
                int total = ticks * MapStatusRules.PartyDotDamage(t, maxHp, 0f);
                Assert.Greater(total, 0, t.ToString());
                Assert.Less(total, maxHp * 0.15f, $"{t}: {total} de {maxHp}");
            }
        }

        [Test]
        public void Slow_And_Freeze_Scale_Hero_Move_Speed()
        {
            var list = new List<ActiveStatusEffect>();
            Assert.AreEqual(1f, MapStatusRules.MoveSpeedMultiplier(list), 1e-4f);
            list.Add(new ActiveStatusEffect { Type = StatusEffectType.Slow, RemainingSeconds = 5f });
            Assert.AreEqual(MapStatusRules.SlowActionMultiplier, MapStatusRules.MoveSpeedMultiplier(list), 1e-4f);
            list.Add(new ActiveStatusEffect { Type = StatusEffectType.Stun, RemainingSeconds = 2f });
            Assert.AreEqual(0f, MapStatusRules.MoveSpeedMultiplier(list), 1e-4f);
        }
    }
}
