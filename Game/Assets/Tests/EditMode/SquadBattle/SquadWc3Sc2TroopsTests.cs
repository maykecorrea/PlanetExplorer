using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using NUnit.Framework;
using PlanetDiscover.Core.ArchonBase;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.SquadBattle;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Suite EditMode completa das mecanicas WC3 + SC2 introduzidas no modo RTS / Conquista Planetaria:
    /// matriz 7x7, armadura positiva/negativa, bonus SC2 pre-armadura, dominio Ar/Solo, Ensnare, Cloak/Detector/Reveal,
    /// Dispel, centro de Heal, Autocast 4 prioridades, Taunt vs Heroic, SuicideDetonate, Summon (bounty/supply),
    /// Shield, PoisonDoT, SiegeToggle, ManaBurn, Stimpack, BlinkStrike, Creep tiers/leash, Upkeep e integridade FBX.
    /// </summary>
    public class SquadWc3Sc2TroopsTests
    {
        private static SquadBattleSim EmptySim(int size = 48)
        {
            var sim = new SquadBattleSim(size, size);
            sim.FogEnabled = false;
            return sim;
        }

        private static void Run(SquadBattleSim sim, float seconds)
        {
            for (float t = 0f; t < seconds; t += SquadBattleSim.FixedStep)
                sim.Tick(SquadBattleSim.FixedStep);
        }

        private static SquadEntity SpawnCustomUnit(
            SquadBattleSim sim,
            string id,
            SquadFaction faction,
            Vec2 pos,
            SquadUnitDef def)
        {
            // Registra via SpawnHero em corpo customizado ou reaproveita SpawnUnit caso exista no catalogo;
            // para unidades sinteticas de teste usamos SquadHeroDef com Kind trocado para Unit apenas quando preciso.
            def.Id = id;
            def.Faction = faction;
            if (def.MaxHp <= 0) def.MaxHp = 500;
            if (def.Radius <= 0f) def.Radius = 0.55f;
            if (def.SightRange <= 0f) def.SightRange = 14f;
            if (def.AttackCooldown <= 0f) def.AttackCooldown = 1.2f;
            if (def.AttackRange <= 0f) def.AttackRange = 1.6f;
            if (def.Role == SquadUnitRole.Worker)
                def.Role = def.AttackRange > 3f ? SquadUnitRole.Ranged : SquadUnitRole.Melee;

            var heroWrap = new SquadHeroDef
            {
                HeroId = id,
                NamePt = def.NamePt ?? id,
                ClassId = id,
                Faction = faction,
                Body = def
            };
            var e = sim.SpawnHero(heroWrap, pos);
            e.Kind = SquadEntityKind.Unit;
            e.Hero = null;
            e.Level = Math.Max(1, def.Level);
            e.Mana = e.MaxMana;
            return e;
        }

        private static SquadEntity SpawnCustomHero(
            SquadBattleSim sim,
            string id,
            SquadFaction faction,
            Vec2 pos,
            SquadUnitDef body,
            params SquadAbilityDef[] abilities)
        {
            body.Id = id;
            body.Faction = faction;
            body.Role = SquadUnitRole.Hero;
            if (body.MaxHp <= 0) body.MaxHp = 800;
            if (body.MaxMana <= 0) body.MaxMana = 300;
            if (body.SightRange <= 0f) body.SightRange = 14f;
            if (body.AttackCooldown <= 0f) body.AttackCooldown = 1.2f;
            if (body.AttackRange <= 0f) body.AttackRange = 2.0f;

            var heroDef = new SquadHeroDef
            {
                HeroId = id,
                NamePt = body.NamePt ?? id,
                ClassId = id,
                Faction = faction,
                Body = body
            };
            for (int i = 0; i < abilities.Length; i++)
            {
                abilities[i].RequiredHeroLevel = 1;
                heroDef.Abilities.Add(abilities[i]);
            }
            var h = sim.SpawnHero(heroDef, pos);
            h.Mana = h.MaxMana;
            return h;
        }

        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts"))) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        // ── 1. Matriz 7x7 WC3 + Spell + Divine ──────────────────────────

        [Test]
        public void DamageMatrix_7x7_MatchesExactWc3AndSpellDivineValues()
        {
            float[,] expected =
            {
                // Light, Medium, Heavy, Fortified, Hero, Unarmored, Divine
                { 1.00f, 1.50f, 1.00f, 0.70f, 1.00f, 1.00f, 0.05f }, // Normal
                { 2.00f, 0.75f, 0.90f, 0.35f, 0.50f, 1.50f, 0.05f }, // Pierce
                { 1.00f, 0.50f, 1.00f, 1.50f, 0.50f, 1.50f, 0.05f }, // Siege
                { 1.25f, 0.75f, 2.00f, 0.35f, 0.50f, 1.00f, 0.05f }, // Magic
                { 1.00f, 1.00f, 1.00f, 1.00f, 1.00f, 1.00f, 1.00f }, // Chaos
                { 1.00f, 1.00f, 1.00f, 0.50f, 1.00f, 1.00f, 0.05f }, // Hero
                { 1.00f, 1.00f, 1.00f, 0.60f, 0.70f, 1.00f, 0.05f }, // Spell
            };

            Assert.AreEqual(7, Enum.GetValues(typeof(SquadAttackType)).Length);
            Assert.AreEqual(7, Enum.GetValues(typeof(SquadArmorType)).Length);

            for (int a = 0; a < 7; a++)
            {
                for (int r = 0; r < 7; r++)
                {
                    var atk = (SquadAttackType)a;
                    var arm = (SquadArmorType)r;
                    Assert.AreEqual(expected[a, r], SquadCombatRules.TypeMultiplier(atk, arm), 1e-4f,
                        $"Mismatch em {atk} vs {arm}");
                }
            }

            // Explicitos exigidos pela spec
            Assert.AreEqual(0.90f, SquadCombatRules.TypeMultiplier(SquadAttackType.Pierce, SquadArmorType.Heavy), 1e-4f);
            Assert.AreEqual(0.70f, SquadCombatRules.TypeMultiplier(SquadAttackType.Spell, SquadArmorType.Hero), 1e-4f);
            Assert.AreEqual(0.60f, SquadCombatRules.TypeMultiplier(SquadAttackType.Spell, SquadArmorType.Fortified), 1e-4f);
            Assert.AreEqual(1.00f, SquadCombatRules.TypeMultiplier(SquadAttackType.Chaos, SquadArmorType.Divine), 1e-4f);
            foreach (SquadAttackType atk in Enum.GetValues(typeof(SquadAttackType)))
            {
                if (atk == SquadAttackType.Chaos) continue;
                Assert.AreEqual(0.05f, SquadCombatRules.TypeMultiplier(atk, SquadArmorType.Divine), 1e-4f,
                    $"{atk} vs Divine deve ser 0.05f");
            }
        }

        // ── 2. Armadura positiva e negativa via ArmorShred ──────────────

        [Test]
        public void ArmorFormula_PositiveReduces_NegativeViaArmorShredAmplifies()
        {
            Assert.AreEqual(1f, SquadCombatRules.ArmorDamageFactor(0f), 1e-4f);
            Assert.AreEqual(1f - 0.6f / 1.6f, SquadCombatRules.ArmorDamageFactor(10f), 1e-4f);
            Assert.AreEqual(2f - (float)Math.Pow(0.94, 5.0), SquadCombatRules.ArmorDamageFactor(-5f), 1e-4f);
            Assert.Greater(SquadCombatRules.ArmorDamageFactor(-5f), 1.25f);

            var sim = EmptySim();
            var caster = SpawnCustomHero(sim, "test_shred_caster", SquadFaction.Expedition, new Vec2(10f, 10f),
                new SquadUnitDef { Damage = 10, AttackRange = 6f, MaxHp = 600, MaxMana = 200 },
                new SquadAbilityDef
                {
                    SkillId = "shred_bolt", NamePt = "Rasga Armadura", Kind = SquadAbilityKind.ArmorShred,
                    ManaCost = 10, Cooldown = 4f, Range = 8f, DurationSeconds = 6f, EffectValue = 6f
                });
            var target = SpawnCustomUnit(sim, "test_shred_target", SquadFaction.Void, new Vec2(14f, 10f),
                new SquadUnitDef { Armor = 2, ArmorType = SquadArmorType.Medium, MaxHp = 800, MoveSpeed = 0f });

            Assert.AreEqual(2f, sim.EffectiveArmor(target), 1e-3f);
            int beforeDmg = SquadCombatRules.ResolveDamage(40, SquadAttackType.Normal, SquadArmorType.Medium, sim.EffectiveArmor(target));

            Assert.AreEqual(SquadCommandResult.Ok, sim.OrderCast(caster, 0, target.Id, target.Pos));
            Run(sim, 0.5f);

            Assert.Greater(target.ArmorShredTimer, 0f);
            Assert.AreEqual(-4f, sim.EffectiveArmor(target), 1e-3f);
            int afterDmg = SquadCombatRules.ResolveDamage(40, SquadAttackType.Normal, SquadArmorType.Medium, sim.EffectiveArmor(target));
            Assert.Greater(afterDmg, beforeDmg, "Armadura negativa por ArmorShred deve amplificar o dano.");

            // Expira apos duracao
            Run(sim, 6.2f);
            Assert.AreEqual(0f, target.ArmorShredTimer, 1e-3f);
            Assert.AreEqual(2f, sim.EffectiveArmor(target), 1e-3f);
        }

        // ── 3. Bonus SC2 antes da armadura + MagicImmune + SpellResist ──

        [Test]
        public void ResolveDamageWithTags_AppliesSc2BonusBeforeArmor_AndRespectsMagicImmuneAndSpellResist()
        {
            // (20 + 20) * 1.5 (Normal vs Medium) * ArmorDamageFactor(10)
            float factor10 = SquadCombatRules.ArmorDamageFactor(10f);
            int expectedBeforeArmor = (int)Math.Round(40f * 1.5f * factor10);
            int wrongAfterArmor = (int)Math.Round(20f * 1.5f * factor10) + 20;
            Assert.AreNotEqual(expectedBeforeArmor, wrongAfterArmor, "Caso de teste deve distinguir pre vs pos armadura.");

            int actual = SquadCombatRules.ResolveDamageWithTags(
                20, SquadAttackType.Normal, SquadArmorType.Medium, 10f,
                SquadUnitTags.ArmoredTag, 20, SquadUnitTags.ArmoredTag, isMagicImmune: false);
            Assert.AreEqual(expectedBeforeArmor, actual);

            // Sem tag correspondente, sem bonus
            int noBonus = SquadCombatRules.ResolveDamageWithTags(
                20, SquadAttackType.Normal, SquadArmorType.Medium, 10f,
                SquadUnitTags.Biological, 20, SquadUnitTags.ArmoredTag, isMagicImmune: false);
            Assert.AreEqual((int)Math.Round(20f * 1.5f * factor10), noBonus);

            // MagicImmune bloqueia Magic, mas NAO bloqueia Chaos/Normal/Siege/Spell
            Assert.AreEqual(0, SquadCombatRules.ResolveDamageWithTags(
                100, SquadAttackType.Magic, SquadArmorType.Heavy, 0f,
                SquadUnitTags.MagicImmune, 0, SquadUnitTags.None, isMagicImmune: false));
            Assert.Greater(SquadCombatRules.ResolveDamageWithTags(
                100, SquadAttackType.Chaos, SquadArmorType.Heavy, 0f,
                SquadUnitTags.MagicImmune, 0, SquadUnitTags.None, isMagicImmune: true), 0);
            Assert.Greater(SquadCombatRules.ResolveDamageWithTags(
                100, SquadAttackType.Normal, SquadArmorType.Medium, 0f,
                SquadUnitTags.MagicImmune, 0, SquadUnitTags.None, isMagicImmune: true), 0);
            Assert.Greater(SquadCombatRules.ResolveDamageWithTags(
                100, SquadAttackType.Siege, SquadArmorType.Fortified, 0f,
                SquadUnitTags.MagicImmune, 0, SquadUnitTags.None, isMagicImmune: true), 0);
            Assert.AreEqual(0, SquadCombatRules.ResolveDamageWithTags(
                100, SquadAttackType.Spell, SquadArmorType.Light, 0f,
                SquadUnitTags.MagicImmune, 0, SquadUnitTags.None, isMagicImmune: true, spellResistanceFactor: 0.7f));
            Assert.AreEqual(70, SquadCombatRules.ResolveDamageWithTags(
                100, SquadAttackType.Spell, SquadArmorType.Light, 0f,
                SquadUnitTags.None, 0, SquadUnitTags.None, isMagicImmune: false, spellResistanceFactor: 0.7f));
        }

        // ── 4. CanTargetAir / CanTargetGround ───────────────────────────

        [Test]
        public void DomainTargeting_BlocksSiegeVsAir_AndRestrictsScourgeToAirOnly()
        {
            var lancadorDef = SquadCatalog.Unit("anu_cls_lancador_orbital");
            var bombardierDef = SquadCatalog.Unit("arc_inf_bombardier");
            var scourgeDef = SquadCatalog.Unit("arc_sw_scourge");
            var volatileDef = SquadCatalog.Unit("arc_sw_volatile");

            Assert.IsNotNull(lancadorDef);
            Assert.IsNotNull(bombardierDef);
            Assert.IsNotNull(scourgeDef);
            Assert.IsNotNull(volatileDef);

            Assert.IsFalse(lancadorDef.CanTargetAir, "lancador_orbital nao pode mirar ar.");
            Assert.IsFalse(bombardierDef.CanTargetAir, "Morteiro de Obsidiana nao pode mirar ar.");
            Assert.IsFalse(scourgeDef.CanTargetGround, "Scourge nao pode mirar solo.");
            Assert.IsTrue(scourgeDef.CanTargetAir && scourgeDef.IsFlying);
            Assert.IsFalse(volatileDef.CanTargetAir, "Semente Volatil nao pode mirar ar.");

            // Lancador vs voador: nao causa dano nem mira
            var sim1 = EmptySim();
            var lanc = sim1.SpawnUnit("anu_cls_lancador_orbital", SquadFaction.Expedition, new Vec2(10f, 20f));
            var flyer = SpawnCustomUnit(sim1, "test_flyer", SquadFaction.Void, new Vec2(16f, 20f),
                new SquadUnitDef { MaxHp = 500, IsFlying = true, FlightAltitude = 5f, MoveSpeed = 0f, Damage = 0, AttackRange = 1f });
            sim1.IssueOrder(lanc, SquadOrder.AttackMove(flyer.Pos));
            Run(sim1, 6f);
            Assert.AreEqual(flyer.MaxHp, flyer.Hp, 0.1f, "lancador_orbital nao pode causar dano em voador.");

            // Morteiro vs voador: tambem bloqueado
            var sim2 = EmptySim();
            var mort = sim2.SpawnUnit("arc_inf_bombardier", SquadFaction.Void, new Vec2(10f, 20f));
            var flyer2 = SpawnCustomUnit(sim2, "test_flyer2", SquadFaction.Expedition, new Vec2(16f, 20f),
                new SquadUnitDef { MaxHp = 500, IsFlying = true, FlightAltitude = 5f, MoveSpeed = 0f, Damage = 0, AttackRange = 1f });
            sim2.IssueOrder(mort, SquadOrder.AttackMove(flyer2.Pos));
            Run(sim2, 6f);
            Assert.AreEqual(flyer2.MaxHp, flyer2.Hp, 0.1f, "arc_inf_bombardier nao pode causar dano em voador.");

            // Scourge vs solo: ignorado e nao detona em unidade terrestre
            var sim3 = EmptySim();
            var scg = sim3.SpawnUnit("arc_sw_scourge", SquadFaction.Void, new Vec2(15f, 20f));
            var ground = SpawnCustomUnit(sim3, "test_ground", SquadFaction.Expedition, new Vec2(15.8f, 20f),
                new SquadUnitDef { MaxHp = 500, IsFlying = false, MoveSpeed = 0f, Damage = 0, AttackRange = 1f });
            Run(sim3, 2f);
            Assert.IsTrue(scg.Alive, "Scourge nao deve detonar em unidade terrestre.");
            Assert.AreEqual(ground.MaxHp, ground.Hp, 0.1f, "Scourge nao pode causar dano em unidade terrestre.");
        }

        // ── 5. Ensnare derrubando voador para ataque melee ───────────────

        [Test]
        public void Ensnare_GroundsFlyingUnit_AllowingMeleeAttackAndZeroingSpeed()
        {
            var sim = EmptySim();
            var melee = SpawnCustomUnit(sim, "test_melee", SquadFaction.Expedition, new Vec2(10f, 20f),
                new SquadUnitDef { MaxHp = 600, Damage = 35, AttackRange = 1.8f, AttackCooldown = 0.8f, MoveSpeed = 5f });
            var flyer = SpawnCustomUnit(sim, "test_ensnare_flyer", SquadFaction.Void, new Vec2(12f, 20f),
                new SquadUnitDef { MaxHp = 500, IsFlying = true, FlightAltitude = 5f, Damage = 0, MoveSpeed = 5f });

            Assert.IsTrue(flyer.IsEffectivelyFlying);
            sim.IssueOrder(melee, SquadOrder.AttackMove(flyer.Pos));
            Run(sim, 3f);
            Assert.AreEqual(flyer.MaxHp, flyer.Hp, 0.1f, "Melee terrestre nao pode atingir voador livre.");

            // Aplica Ensnare via caster
            var webber = SpawnCustomHero(sim, "test_webber", SquadFaction.Expedition, new Vec2(8f, 20f),
                new SquadUnitDef { MaxHp = 500, MaxMana = 200, Damage = 5, AttackRange = 9f },
                new SquadAbilityDef
                {
                    SkillId = "test_web", NamePt = "Teia", Kind = SquadAbilityKind.Ensnare,
                    ManaCost = 10, Cooldown = 4f, Range = 10f, DurationSeconds = 5f
                });
            Assert.AreEqual(SquadCommandResult.Ok, sim.OrderCast(webber, 0, flyer.Id, flyer.Pos));
            Run(sim, 0.4f);

            Assert.Greater(flyer.EnsnareTimer, 0f);
            Assert.IsFalse(flyer.IsEffectivelyFlying, "Ensnare precisa derrubar voador.");
            Assert.AreEqual(0f, flyer.EffectiveMoveSpeed, 1e-4f, "Ensnare precisa imobilizar.");

            sim.IssueOrder(melee, SquadOrder.Attack(flyer.Id));
            Run(sim, 2.5f);
            Assert.Less(flyer.Hp, flyer.MaxHp, "Melee terrestre deve acertar voador sob Ensnare.");

            // Apos expirar Ensnare, volta a voar
            Run(sim, 3.0f);
            Assert.AreEqual(0f, flyer.EnsnareTimer, 1e-3f);
            Assert.IsTrue(flyer.IsEffectivelyFlying);
        }

        // ── 6. Cloak vs Detector + Reveal spell ─────────────────────────

        [Test]
        public void Cloak_IsInvisibleWithoutDetector_RevealedByDetectorAndRevealSpell_AndBreaksOnAttack()
        {
            var sim = EmptySim();
            var stalker = sim.SpawnUnit("arc_inf_stalker", SquadFaction.Void, new Vec2(20f, 20f));
            stalker.AbilityAutocast[0] = false;
            stalker.AbilityAutocast[1] = false;
            sim.IssueOrder(stalker, SquadOrder.Hold());
            var rifle = SpawnCustomUnit(sim, "test_rifle", SquadFaction.Expedition, new Vec2(25f, 20f),
                new SquadUnitDef { MaxHp = 500, Damage = 25, AttackRange = 8f, AttackCooldown = 0.8f, MoveSpeed = 0f });

            Assert.IsTrue(stalker.IsCurrentlyCloaked);
            Assert.IsFalse(sim.IsVisibleTo(SquadFaction.Expedition, stalker), "Cloaked deve ficar invisivel mesmo com FogEnabled=false.");
            sim.IssueOrder(rifle, SquadOrder.AttackMove(stalker.Pos));
            Run(sim, 2f);
            Assert.AreEqual(stalker.MaxHp, stalker.Hp, 0.1f, "Sem Detector ou Reveal, unidade nao deve ser atacada.");

            // Detector aliado revela automaticamente
            var detector = sim.SpawnUnit("anu_det_probe", SquadFaction.Expedition, new Vec2(24f, 20f));
            Assert.IsTrue(sim.IsDetectedBy(SquadFaction.Expedition, stalker));
            Assert.IsTrue(sim.IsVisibleTo(SquadFaction.Expedition, stalker));
            Run(sim, 1.5f);
            Assert.Less(stalker.Hp, stalker.MaxHp, "Com Detector proximo, alvo furtivo deve ser atingido.");

            // Remove Detector e limpa eventual Reveal ativo lancado pelo proprio probe para testar remocao da deteccao passiva
            sim.Entities.Remove(detector);
            stalker.RevealedTimer = 0f;
            stalker.CloakDelayTimer = 0f;
            Assert.IsFalse(sim.IsVisibleTo(SquadFaction.Expedition, stalker));
            var revealer = SpawnCustomHero(sim, "test_rev_hero", SquadFaction.Expedition, new Vec2(10f, 20f),
                new SquadUnitDef { MaxHp = 600, MaxMana = 200, AttackRange = 10f },
                new SquadAbilityDef
                {
                    SkillId = "test_reveal", NamePt = "Revelar", Kind = SquadAbilityKind.Reveal,
                    ManaCost = 10, Cooldown = 6f, Range = 15f, Radius = 10f, DurationSeconds = 6f
                });
            Assert.AreEqual(SquadCommandResult.Ok, sim.OrderCast(revealer, 0, 0, new Vec2(22f, 20f)));
            Run(sim, 0.4f);
            Assert.Greater(stalker.RevealedTimer, 0f);
            Assert.IsTrue(sim.IsVisibleTo(SquadFaction.Expedition, stalker));

            // Quebra de furtividade por 1.5s ao atacar
            stalker.RevealedTimer = 0f;
            stalker.CloakDelayTimer = 0f;
            var victim = SpawnCustomUnit(sim, "test_cloak_victim", SquadFaction.Expedition, new Vec2(21f, 20f),
                new SquadUnitDef { MaxHp = 500, Damage = 0, MoveSpeed = 0f });
            sim.IssueOrder(stalker, SquadOrder.Attack(victim.Id));
            Run(sim, 0.35f);
            Assert.Greater(stalker.CloakDelayTimer, 0.5f, "Atacar deve quebrar cloak brevemente (CloakDelayTimer).");
            Assert.IsFalse(stalker.IsCurrentlyCloaked);
        }

        // ── 7. Dispel limpa buffs/debuffs e da dano bonus em Summoned ───

        [Test]
        public void Dispel_ClearsEnemyBuffs_CleansesAllyDebuffs_AndDamagesSummonedUnits()
        {
            var sim = EmptySim();
            var caster = SpawnCustomHero(sim, "test_dispel_hero", SquadFaction.Expedition, new Vec2(15f, 20f),
                new SquadUnitDef { MaxHp = 600, MaxMana = 300, AttackRange = 9f },
                new SquadAbilityDef
                {
                    SkillId = "test_dispel", NamePt = "Purificar", Kind = SquadAbilityKind.Dispel,
                    ManaCost = 10, Cooldown = 4f, Range = 10f, Radius = 5f, Power = 150, EffectValue = 160f
                });

            var enemyBuffed = SpawnCustomUnit(sim, "test_enemy_buffed", SquadFaction.Void, new Vec2(18f, 20f),
                new SquadUnitDef { MaxHp = 600, Armor = 0, ArmorType = SquadArmorType.Light, MoveSpeed = 0f });
            enemyBuffed.RallyBuffTimer = 8f;
            enemyBuffed.ShieldHp = 120f;
            enemyBuffed.ShieldTimer = 8f;
            enemyBuffed.StimpackTimer = 8f;

            var enemySummon = SpawnCustomUnit(sim, "test_enemy_summon", SquadFaction.Void, new Vec2(19f, 20f),
                new SquadUnitDef { MaxHp = 500, Armor = 0, ArmorType = SquadArmorType.Light, Tags = SquadUnitTags.Summoned, MoveSpeed = 0f });
            enemySummon.IsSummoned = true;
            enemySummon.SummonLifeTimer = 25f;

            var allyDebuffed = SpawnCustomUnit(sim, "test_ally_debuffed", SquadFaction.Expedition, new Vec2(17f, 20f),
                new SquadUnitDef { MaxHp = 600, MoveSpeed = 4f });
            allyDebuffed.StunTimer = 4f;
            allyDebuffed.SlowTimer = 4f;
            allyDebuffed.SlowFactor = 0.4f;
            allyDebuffed.AttackSlowTimer = 4f;
            allyDebuffed.AttackSlowFactor = 0.3f;
            allyDebuffed.ArmorShredTimer = 4f;
            allyDebuffed.ArmorShredAmount = 5f;
            allyDebuffed.SilenceTimer = 4f;
            allyDebuffed.PoisonTimer = 4f;
            allyDebuffed.PoisonDps = 20f;
            allyDebuffed.EnsnareTimer = 4f;
            allyDebuffed.TauntTimer = 4f;
            allyDebuffed.TauntTargetId = enemyBuffed.Id;

            Assert.AreEqual(SquadCommandResult.Ok, sim.OrderCast(caster, 0, 0, new Vec2(18f, 20f)));
            Run(sim, 0.35f);

            // Buffs inimigos limpos
            Assert.AreEqual(0f, enemyBuffed.RallyBuffTimer, 1e-3f);
            Assert.AreEqual(0f, enemyBuffed.ShieldHp, 1e-3f);
            Assert.AreEqual(0f, enemyBuffed.ShieldTimer, 1e-3f);
            Assert.AreEqual(0f, enemyBuffed.StimpackTimer, 1e-3f);

            // Dano bonus em Summoned
            Assert.LessOrEqual(enemySummon.Hp, enemySummon.MaxHp - 100f, "Dispel deve causar dano bonus >= 100 em Summoned.");

            // Debuffs aliados limpos
            Assert.AreEqual(0f, allyDebuffed.StunTimer, 1e-3f);
            Assert.AreEqual(0f, allyDebuffed.SlowTimer, 1e-3f);
            Assert.AreEqual(0f, allyDebuffed.AttackSlowTimer, 1e-3f);
            Assert.AreEqual(0f, allyDebuffed.ArmorShredTimer, 1e-3f);
            Assert.AreEqual(0f, allyDebuffed.SilenceTimer, 1e-3f);
            Assert.AreEqual(0f, allyDebuffed.PoisonTimer, 1e-3f);
            Assert.AreEqual(0f, allyDebuffed.EnsnareTimer, 1e-3f);
            Assert.AreEqual(0f, allyDebuffed.TauntTimer, 1e-3f);
            Assert.AreEqual(0, allyDebuffed.TauntTargetId);
        }

        // ── 8. Heal centrado no aliado ferido distante ──────────────────

        [Test]
        public void Heal_CentersOnDistantInjuredAlly_NotOnCaster()
        {
            var sim = EmptySim();
            var healer = SpawnCustomUnit(sim, "test_healer", SquadFaction.Expedition, new Vec2(10f, 20f),
                new SquadUnitDef
                {
                    MaxHp = 500, MaxMana = 200, MoveSpeed = 0f, Damage = 0, AttackRange = 6f,
                    UnitAbilities = new[]
                    {
                        new SquadAbilityDef
                        {
                            SkillId = "test_heal", NamePt = "Cura", Kind = SquadAbilityKind.Heal,
                            Power = 120, ManaCost = 20, Cooldown = 6f, Range = 12f, Radius = 4.0f,
                            AutocastHpThreshold = 0.65f, AutocastPriority = 3
                        }
                    }
                });

            var allyNearCaster = SpawnCustomUnit(sim, "test_ally_near", SquadFaction.Expedition, new Vec2(10.5f, 20f),
                new SquadUnitDef { MaxHp = 500, MoveSpeed = 0f, Damage = 0 });
            allyNearCaster.Hp = 300f; // 60%

            var allyDistantA = SpawnCustomUnit(sim, "test_ally_far_a", SquadFaction.Expedition, new Vec2(20f, 20f),
                new SquadUnitDef { MaxHp = 500, MoveSpeed = 0f, Damage = 0 });
            allyDistantA.Hp = 150f; // 30% (mais ferido)

            var allyDistantB = SpawnCustomUnit(sim, "test_ally_far_b", SquadFaction.Expedition, new Vec2(22f, 20f),
                new SquadUnitDef { MaxHp = 500, MoveSpeed = 0f, Damage = 0 });
            allyDistantB.Hp = 250f; // 50% (ao lado de A, longe do caster)

            Assert.IsTrue(SquadUnitAutocastAi.TryPickAutocast(sim, healer, out int slot, out var target, out var point));
            Assert.AreEqual(0, slot);
            Assert.AreEqual(allyDistantA, target);
            Assert.AreEqual(allyDistantA.Pos, point, "Autocast de Heal deve retornar a posicao do aliado ferido.");

            Run(sim, 0.5f);
            Assert.Greater(allyDistantA.Hp, 250f, "Aliado distante A deve ter sido curado.");
            Assert.Greater(allyDistantB.Hp, 350f, "Aliado distante B perto de A deve ter sido curado.");
            Assert.AreEqual(300f, allyNearCaster.Hp, 2f, "Aliado proximo do caster (fora do raio de A) NAO deve receber cura.");
        }

        // ── 9. Autocast 4 prioridades + Kiting ──────────────────────────

        [Test]
        public void Autocast_AvoidsWastingAoEAndRally_PrioritizesHealAndEnsnare_AndRespectsSilenceAndReserve()
        {
            var sim = EmptySim();
            var caster = SpawnCustomUnit(sim, "test_ac_caster", SquadFaction.Expedition, new Vec2(10f, 20f),
                new SquadUnitDef
                {
                    MaxHp = 500, MaxMana = 120, MoveSpeed = 0f, AttackRange = 10f,
                    UnitAbilities = new[]
                    {
                        new SquadAbilityDef
                        {
                            SkillId = "aoe2", NamePt = "AoE", Kind = SquadAbilityKind.AreaDamage,
                            Power = 80, ManaCost = 20, Cooldown = 6f, Range = 10f, Radius = 3f, AutocastMinEnemies = 2
                        },
                        new SquadAbilityDef
                        {
                            SkillId = "rally", NamePt = "Rally", Kind = SquadAbilityKind.Rally,
                            ManaCost = 20, Cooldown = 10f, Radius = 6f
                        },
                        new SquadAbilityDef
                        {
                            SkillId = "dmg", NamePt = "Bolt", Kind = SquadAbilityKind.Damage,
                            Power = 40, ManaCost = 20, Cooldown = 4f, Range = 10f, AutocastManaReserve = 105f
                        }
                    }
                });

            // 1 unico inimigo: NAO desperdicara AoE (minEnemies=2), NAO joga Rally (1 aliado), e reserva de mana segura Bolt
            var e1 = SpawnCustomUnit(sim, "test_ac_e1", SquadFaction.Void, new Vec2(16f, 20f),
                new SquadUnitDef { MaxHp = 500, MoveSpeed = 0f, Damage = 0 });
            Assert.IsFalse(SquadUnitAutocastAi.TryPickAutocast(sim, caster, out _, out _, out _),
                "Nao deve desperdicer AoE em 1 alvo, Rally sem 3 aliados ou quebrar reserva de mana com HP cheio.");

            // Com 2 inimigos juntos -> escolhe AoE (slot 0) se tiver mana suficiente
            caster.Unit.UnitAbilities[2].AutocastManaReserve = 0f;
            var e2 = SpawnCustomUnit(sim, "test_ac_e2", SquadFaction.Void, new Vec2(17f, 20f),
                new SquadUnitDef { MaxHp = 500, MoveSpeed = 0f, Damage = 0 });
            Assert.IsTrue(SquadUnitAutocastAi.TryPickAutocast(sim, caster, out int sAoe, out _, out _));
            Assert.AreEqual(0, sAoe, "Com 2 inimigos agrupados, deve escolher AoE.");

            // Silence bloqueia autocast
            caster.SilenceTimer = 2f;
            Assert.IsFalse(SquadUnitAutocastAi.TryPickAutocast(sim, caster, out _, out _, out _));
            caster.SilenceTimer = 0f;

            // AbilityAutocast[0] = false desativa AoE e cai para Bolt
            caster.AbilityAutocast[0] = false;
            Assert.IsTrue(SquadUnitAutocastAi.TryPickAutocast(sim, caster, out int sDmg, out _, out _));
            Assert.AreEqual(2, sDmg);

            // HP < 35% ignora reserva de mana
            caster.AbilityAutocast[0] = true;
            caster.Unit.UnitAbilities[0].AutocastManaReserve = 110f;
            caster.Hp = caster.MaxHp * 0.30f;
            Assert.IsTrue(SquadUnitAutocastAi.TryPickAutocast(sim, caster, out int sEmerg, out _, out _));
            Assert.AreEqual(0, sEmerg, "Com HP < 35%, AutocastManaReserve deve ser ignorada.");

            // Rally so ativa com >= 3 aliados em combate
            var simR = EmptySim();
            var bard = SpawnCustomUnit(simR, "test_bard", SquadFaction.Expedition, new Vec2(10f, 20f),
                new SquadUnitDef
                {
                    MaxHp = 500, MaxMana = 200, MoveSpeed = 0f,
                    UnitAbilities = new[]
                    {
                        new SquadAbilityDef { SkillId = "rally_only", NamePt = "Hino", Kind = SquadAbilityKind.Rally, ManaCost = 20, Cooldown = 10f, Radius = 7f }
                    }
                });
            var a1 = SpawnCustomUnit(simR, "t_a1", SquadFaction.Expedition, new Vec2(11f, 20f), new SquadUnitDef { MaxHp = 400, MoveSpeed = 0f });
            var foeR = SpawnCustomUnit(simR, "t_fr", SquadFaction.Void, new Vec2(16f, 20f), new SquadUnitDef { MaxHp = 400, MoveSpeed = 0f });
            a1.TargetId = foeR.Id;
            bard.TargetId = foeR.Id;
            Assert.IsFalse(SquadUnitAutocastAi.TryPickAutocast(simR, bard, out _, out _, out _), "Nao deve jogar Rally em 2 aliados (scout).");
            var a2 = SpawnCustomUnit(simR, "t_a2", SquadFaction.Expedition, new Vec2(12f, 20f), new SquadUnitDef { MaxHp = 400, MoveSpeed = 0f });
            a2.TargetId = foeR.Id;
            Assert.IsTrue(SquadUnitAutocastAi.TryPickAutocast(simR, bard, out int sRally, out _, out _), "Com 3 aliados em combate, deve ativar Rally.");
            Assert.AreEqual(0, sRally);

            // Prioridade P1 (Heal) > P2 (Ensnare) > P4 (Damage)
            var simP = EmptySim();
            var prio = SpawnCustomUnit(simP, "test_prio", SquadFaction.Expedition, new Vec2(10f, 20f),
                new SquadUnitDef
                {
                    MaxHp = 500, MaxMana = 200, MoveSpeed = 0f, AttackRange = 10f,
                    UnitAbilities = new[]
                    {
                        new SquadAbilityDef { SkillId = "p_dmg", Kind = SquadAbilityKind.Damage, Power = 50, ManaCost = 10, Cooldown = 4f, Range = 10f },
                        new SquadAbilityDef { SkillId = "p_ens", Kind = SquadAbilityKind.Ensnare, ManaCost = 10, Cooldown = 4f, Range = 10f, DurationSeconds = 5f },
                        new SquadAbilityDef { SkillId = "p_heal", Kind = SquadAbilityKind.Heal, Power = 100, ManaCost = 10, Cooldown = 4f, Range = 10f, Radius = 4f }
                    }
                });
            SpawnCustomUnit(simP, "test_prio_flyer", SquadFaction.Void, new Vec2(15f, 20f),
                new SquadUnitDef { MaxHp = 400, IsFlying = true, FlightAltitude = 5f, MoveSpeed = 0f });
            prio.Hp = prio.MaxHp * 0.4f;
            Assert.IsTrue(SquadUnitAutocastAi.TryPickAutocast(simP, prio, out int p1, out _, out _));
            Assert.AreEqual(2, p1, "P1 Heal deve vencer Ensnare e Damage.");
            prio.Hp = prio.MaxHp;
            Assert.IsTrue(SquadUnitAutocastAi.TryPickAutocast(simP, prio, out int p2, out _, out _));
            Assert.AreEqual(1, p2, "P2 Ensnare deve vencer P4 Damage contra voador.");

            // Kiting leve para ranged fragil
            var rangedFragile = SpawnCustomUnit(simP, "test_kite_ranged", SquadFaction.Expedition, new Vec2(30f, 30f),
                new SquadUnitDef { MaxHp = 200, ArmorType = SquadArmorType.Light, AttackRange = 8f, Tags = SquadUnitTags.LightTag });
            var meleeThreat = SpawnCustomUnit(simP, "test_kite_melee", SquadFaction.Void, new Vec2(31.8f, 30f),
                new SquadUnitDef { MaxHp = 300, AttackRange = 1.5f });
            rangedFragile.AttackTimer = 0.8f;
            Assert.IsTrue(SquadUnitAutocastAi.ShouldKite(rangedFragile, meleeThreat, out Vec2 retreatDir));
            Assert.Less(retreatDir.X, 0f, "Direcao de fuga deve apontar para longe da ameaca.");
            rangedFragile.AttackTimer = 0.0f;
            Assert.IsFalse(SquadUnitAutocastAi.ShouldKite(rangedFragile, meleeThreat, out _));
        }

        // ── 10. Taunt redireciona nao-Heroicos e ignora Herois ──────────

        [Test]
        public void Taunt_RedirectsNonHeroicEnemies_AndIgnoresPartyHeroesAndHeroicUnits()
        {
            var sim = EmptySim();
            var tank = SpawnCustomHero(sim, "test_tank", SquadFaction.Expedition, new Vec2(20f, 20f),
                new SquadUnitDef { MaxHp = 1200, MaxMana = 200, Armor = 5, MoveSpeed = 0f },
                new SquadAbilityDef
                {
                    SkillId = "test_taunt", NamePt = "Provocar", Kind = SquadAbilityKind.Taunt,
                    ManaCost = 10, Cooldown = 6f, Range = 0f, Radius = 6.5f, DurationSeconds = 4f
                });
            var decoy = SpawnCustomUnit(sim, "test_decoy", SquadFaction.Expedition, new Vec2(23f, 20f),
                new SquadUnitDef { MaxHp = 500, MoveSpeed = 0f });
            var grunt = SpawnCustomUnit(sim, "test_grunt", SquadFaction.Void, new Vec2(23.5f, 20f),
                new SquadUnitDef { MaxHp = 500, Damage = 10, MoveSpeed = 4f, AttackRange = 1.8f });
            var heroicUnit = SpawnCustomUnit(sim, "test_heroic_unit", SquadFaction.Void, new Vec2(23.5f, 21f),
                new SquadUnitDef { MaxHp = 900, Damage = 15, Tags = SquadUnitTags.Heroic, MoveSpeed = 4f });
            var partyHero = sim.SpawnHero(SquadHeroFactory.BuildFromParty("party_valerius", SquadFaction.Void), new Vec2(23f, 21.5f));
            Assert.IsTrue((partyHero.Tags & SquadUnitTags.Heroic) != 0, "SquadHeroFactory.BuildHero deve marcar SquadUnitTags.Heroic.");

            grunt.TargetId = decoy.Id;
            heroicUnit.TargetId = decoy.Id;
            partyHero.TargetId = decoy.Id;

            Assert.AreEqual(SquadCommandResult.Ok, sim.OrderCast(tank, 0, 0, tank.Pos));
            Run(sim, 0.35f);

            Assert.Greater(grunt.TauntTimer, 0f);
            Assert.AreEqual(tank.Id, grunt.TauntTargetId);
            Assert.AreEqual(tank.Id, grunt.TargetId, "Inimigo nao-Heroico deve trocar alvo para o tank.");
            Assert.AreEqual(100000f, SquadUnitAutocastAi.ScoreTargetForRole(grunt, tank), 1f);

            Assert.AreEqual(0f, heroicUnit.TauntTimer, 1e-3f);
            Assert.AreEqual(decoy.Id, heroicUnit.TargetId, "Unidade com tag Heroic nao pode sofrer Taunt.");

            Assert.AreEqual(0f, partyHero.TauntTimer, 1e-3f);
            Assert.AreEqual(decoy.Id, partyHero.TargetId, "Heroi da party nao pode sofrer Taunt.");

            // Mesmo se alguem setar TauntTimer manualmente em um heroi, ScoreTargetForRole nao deve retornar 100000f
            partyHero.TauntTimer = 3f;
            partyHero.TauntTargetId = tank.Id;
            Assert.Less(SquadUnitAutocastAi.ScoreTargetForRole(partyHero, tank), 10000f,
                "ScoreTargetForRole deve ignorar Taunt para IsHero mesmo com TauntTimer manual.");
        }

        // ── 11. SuicideDetonate ─────────────────────────────────────────

        [Test]
        public void SuicideDetonate_TriggersOnContact_WithDomainAndEmpEffects_AndNoEnemyKillCredit()
        {
            // Terrestre acida (arc_sw_volatile)
            var sim1 = EmptySim();
            var volatileUnit = sim1.SpawnUnit("arc_sw_volatile", SquadFaction.Void, new Vec2(10f, 20f));
            var victim = SpawnCustomUnit(sim1, "test_vol_victim", SquadFaction.Expedition, new Vec2(12f, 20f),
                new SquadUnitDef { MaxHp = 600, Armor = 3, ArmorType = SquadArmorType.Light, MoveSpeed = 0f, Damage = 0 });
            sim1.IssueOrder(volatileUnit, SquadOrder.Move(victim.Pos));
            Run(sim1, 1.5f);
            Assert.IsFalse(volatileUnit.Alive, "Semente Volatil deve se autodestruir ao encostar.");
            Assert.Less(victim.Hp, victim.MaxHp, "Detonacao deve causar dano em area.");
            Assert.Greater(victim.ArmorShredTimer, 0f, "Detonacao acida deve aplicar ArmorShred.");
            Assert.AreEqual(0, sim1.Player(SquadFaction.Expedition).Kills, "Autodestruicao nao deve dar kill ao inimigo.");

            // Scourge anti-ar detona ao encostar em voador
            var sim2 = EmptySim();
            var scourge = sim2.SpawnUnit("arc_sw_scourge", SquadFaction.Void, new Vec2(10f, 20f));
            var airTarget = SpawnCustomUnit(sim2, "test_scg_air", SquadFaction.Expedition, new Vec2(11.6f, 20f),
                new SquadUnitDef { MaxHp = 600, IsFlying = true, FlightAltitude = 5.4f, ArmorType = SquadArmorType.Heavy, MoveSpeed = 0f, Damage = 0 });
            Run(sim2, 1.0f);
            Assert.IsFalse(scourge.Alive, "Scourge deve detonar ao encostar em alvo aereo.");
            Assert.Less(airTarget.Hp, airTarget.MaxHp);

            // Vespa EMP drena mana e atordoa
            var sim3 = EmptySim();
            var spark = sim3.SpawnUnit("anu_sw_spark", SquadFaction.Expedition, new Vec2(10f, 20f));
            var psionic = SpawnCustomUnit(sim3, "test_emp_target", SquadFaction.Void, new Vec2(11.5f, 20f),
                new SquadUnitDef { MaxHp = 600, MaxMana = 150, Tags = SquadUnitTags.Psionic, MoveSpeed = 0f, Damage = 0 });
            Run(sim3, 1.0f);
            Assert.IsFalse(spark.Alive, "Vespa EMP deve detonar ao encostar.");
            Assert.Less(psionic.Mana, 150f, "Detonacao EMP deve drenar mana.");
            Assert.Greater(psionic.StunTimer, 0f, "Detonacao EMP deve atordoar.");
        }

        // ── 12. Summon: supply livre, expiracao e abate sem bounty/XP ───

        [Test]
        public void Summon_DoesNotConsumeSupply_AndGivesNoBountyOrXpOnExpireOrKill()
        {
            var sim = EmptySim();
            sim.IsPlanetaryConquestMode = true;
            var summoner = SpawnCustomHero(sim, "test_summoner", SquadFaction.Expedition, new Vec2(20f, 20f),
                new SquadUnitDef { MaxHp = 600, MaxMana = 200 },
                new SquadAbilityDef
                {
                    SkillId = "test_sum", NamePt = "Invocar", Kind = SquadAbilityKind.Summon,
                    ManaCost = 20, Cooldown = 10f, Range = 5f, DurationSeconds = 4f,
                    SummonUnitId = "sum_interceptor_drone", SummonCount = 2
                });
            var enemyHero = SpawnCustomHero(sim, "test_sum_killer", SquadFaction.Void, new Vec2(35f, 35f),
                new SquadUnitDef { MaxHp = 1000, Damage = 30 });

            sim.RecomputeSupply();
            int supplyBefore = sim.GetSupplyUsed(SquadFaction.Expedition);
            Assert.AreEqual(SquadCommandResult.Ok, sim.OrderCast(summoner, 0, 0, new Vec2(22f, 20f)));
            Run(sim, 0.35f);

            var summons = sim.Entities.Where(e => e.IsSummoned && e.Faction == SquadFaction.Expedition).ToList();
            Assert.AreEqual(2, summons.Count, "Summon deve invocar 2 unidades.");
            Assert.AreEqual(supplyBefore, sim.GetSupplyUsed(SquadFaction.Expedition), "Summons nao devem travar supply.");

            // Testa abate de summon com BountyMinerals/XpValue artificiais: NAO deve dar bounty nem XP
            summons[0].Unit = new SquadUnitDef
            {
                Id = "sum_bounty_check", MaxHp = 100, BountyMinerals = 99, XpValue = 250,
                Tags = SquadUnitTags.Summoned
            };
            enemyHero.Pos = summons[0].Pos;
            int minBefore = sim.Player(SquadFaction.Void).Minerals;
            int xpBefore = enemyHero.Xp;
            sim.DealDamage(enemyHero, summons[0], 5000);
            Assert.AreEqual(minBefore, sim.Player(SquadFaction.Void).Minerals, "Matar Summon nao pode conceder bounty.");
            Assert.AreEqual(xpBefore, enemyHero.Xp, "Matar Summon nao pode conceder XP.");

            // Segundo summon expira pelo SummonLifeTimer sem dar kill/bounty
            int killsBefore = sim.Player(SquadFaction.Void).Kills;
            Run(sim, 4.2f);
            Assert.IsFalse(sim.Entities.Contains(summons[1]), "Summon expirado deve ser removido.");
            Assert.AreEqual(killsBefore, sim.Player(SquadFaction.Void).Kills);
        }

        // ── 13. Shield absorve dano antes de HP ─────────────────────────

        [Test]
        public void Shield_AbsorbsDamageBeforeHp_AndExpiresCleanly()
        {
            var sim = EmptySim();
            var unit = SpawnCustomUnit(sim, "test_shielded", SquadFaction.Expedition, new Vec2(10f, 10f),
                new SquadUnitDef { MaxHp = 500, MoveSpeed = 0f });
            unit.ShieldHp = 100f;
            unit.ShieldTimer = 5f;

            sim.DealDamage(null, unit, 60);
            Assert.AreEqual(500f, unit.Hp, 0.1f, "Escudo deve absorver integralmente 60 de dano.");
            Assert.AreEqual(40f, unit.ShieldHp, 0.1f);

            sim.DealDamage(null, unit, 70);
            Assert.AreEqual(0f, unit.ShieldHp, 0.1f);
            Assert.AreEqual(0f, unit.ShieldTimer, 0.1f);
            Assert.AreEqual(470f, unit.Hp, 0.1f, "Excedente de 30 de dano deve atingir HP.");

            // Expiracao por tempo
            unit.ShieldHp = 80f;
            unit.ShieldTimer = 1.0f;
            Run(sim, 1.3f);
            Assert.AreEqual(0f, unit.ShieldHp, 0.1f);
            Assert.AreEqual(0f, unit.ShieldTimer, 0.1f);
        }

        // ── 14. PoisonDoT, SiegeToggle, ManaBurn, Stimpack, BlinkStrike ─

        [Test]
        public void AdditionalAbilities_PoisonSiegeManaBurnStimpackBlinkStrike_WorkAsSpecified()
        {
            var sim = EmptySim();
            var caster = SpawnCustomHero(sim, "test_multi_hero", SquadFaction.Expedition, new Vec2(10f, 20f),
                new SquadUnitDef { MaxHp = 500, MaxMana = 300, MoveSpeed = 4f, AttackRange = 8f, AttackCooldown = 1.0f },
                new SquadAbilityDef { SkillId = "p_dot", Kind = SquadAbilityKind.PoisonDoT, ManaCost = 5, Cooldown = 4f, Range = 10f, DurationSeconds = 4f, EffectValue = 25f },
                new SquadAbilityDef { SkillId = "p_burn", Kind = SquadAbilityKind.ManaBurn, ManaCost = 5, Cooldown = 4f, Range = 10f, EffectValue = 80f },
                new SquadAbilityDef { SkillId = "p_stim", Kind = SquadAbilityKind.Stimpack, ManaCost = 0, Cooldown = 6f, DurationSeconds = 5f },
                new SquadAbilityDef { SkillId = "p_blink", Kind = SquadAbilityKind.BlinkStrike, ManaCost = 5, Cooldown = 5f, Range = 10f, Power = 60 });

            var victim = SpawnCustomUnit(sim, "test_multi_victim", SquadFaction.Void, new Vec2(16f, 20f),
                new SquadUnitDef { MaxHp = 1000, MaxMana = 200, MoveSpeed = 0f, Damage = 0 });

            // PoisonDoT
            Assert.AreEqual(SquadCommandResult.Ok, sim.OrderCast(caster, 0, victim.Id, victim.Pos));
            Run(sim, 2.2f);
            Assert.Less(victim.Hp, 960f, "PoisonDoT deve causar dano continuo.");

            // ManaBurn
            float hpBeforeBurn = victim.Hp;
            Assert.AreEqual(SquadCommandResult.Ok, sim.OrderCast(caster, 1, victim.Id, victim.Pos));
            Run(sim, 0.3f);
            Assert.AreEqual(120f, victim.Mana, 1.5f, "ManaBurn deve drenar 80 de mana.");
            Assert.Less(victim.Hp, hpBeforeBurn - 70f, "ManaBurn deve causar dano igual a mana drenada.");

            // Stimpack
            float hpBeforeStim = caster.Hp;
            float spdBeforeStim = sim.MoveSpeedOf(caster);
            float cdBeforeStim = sim.AttackCooldownOf(caster);
            Assert.AreEqual(SquadCommandResult.Ok, sim.OrderCast(caster, 2, 0, caster.Pos));
            Run(sim, 0.2f);
            Assert.AreEqual(hpBeforeStim * 0.90f, caster.Hp, 2.0f, "Stimpack custa 10% do HP atual.");
            Assert.Greater(sim.MoveSpeedOf(caster), spdBeforeStim * 1.3f);
            Assert.Less(sim.AttackCooldownOf(caster), cdBeforeStim * 0.8f);

            // BlinkStrike ofensivo
            float hpBeforeBlink = victim.Hp;
            Assert.AreEqual(SquadCommandResult.Ok, sim.OrderCast(caster, 3, victim.Id, victim.Pos));
            Run(sim, 0.2f);
            Assert.Less(Vec2.Distance(caster.Pos, victim.Pos), 3.0f, "BlinkStrike deve teleportar perto do alvo.");
            Assert.Less(victim.Hp, hpBeforeBlink, "BlinkStrike deve causar dano ao chegar.");

            // SiegeToggle: +2.5m alcance e +30% vs Fortified apos 2s estacionario
            var simS = EmptySim();
            var siegeHero = SpawnCustomHero(simS, "test_siege_hero", SquadFaction.Expedition, new Vec2(10f, 20f),
                new SquadUnitDef { MaxHp = 500, MaxMana = 100, AttackRange = 10f, MoveSpeed = 4f },
                new SquadAbilityDef { SkillId = "p_siege", Kind = SquadAbilityKind.SiegeToggle, ManaCost = 0, Cooldown = 2f });
            Assert.AreEqual(10f, simS.AttackRangeOf(siegeHero), 1e-3f);
            Assert.AreEqual(SquadCommandResult.Ok, simS.OrderCast(siegeHero, 0, 0, siegeHero.Pos));
            Run(simS, 0.3f);
            Assert.IsTrue(siegeHero.SiegeModeActive);
            Assert.IsFalse(simS.IsSiegeDeployed(siegeHero), "Nao deve estar implantado antes de 2s parado.");
            Assert.AreEqual(10f, simS.AttackRangeOf(siegeHero), 1e-3f);
            Run(simS, 2.1f);
            Assert.IsTrue(simS.IsSiegeDeployed(siegeHero), "Apos 2s parado deve implantar.");
            Assert.AreEqual(12.5f, simS.AttackRangeOf(siegeHero), 1e-3f);
        }

        // ── 15. Creep Tier Rules & Anti-Kite Leash ──────────────────────

        [Test]
        public void Creeps_FollowWc3TierRules_AndLeashBackWithHighRegen()
        {
            Assert.AreEqual(18, SquadExpandedRosterCatalog.CoreNeutralCreeps.Count);
            foreach (var c in SquadExpandedRosterCatalog.CoreNeutralCreeps)
            {
                if (c.Level >= 6)
                    Assert.LessOrEqual(c.SpellResistanceFactor, 0.7f + 1e-4f, $"{c.Id} Lv.{c.Level} precisa SpellResistanceFactor <= 0.7f.");
                if (c.Level >= 7)
                    Assert.AreEqual(SquadAttackType.Chaos, c.AttackType, $"{c.Id} Lv.{c.Level} precisa ataque Chaos.");
            }

            Assert.IsTrue(SquadCatalog.Unit("creep_wyvern").IsFlying);
            Assert.IsTrue(SquadCatalog.Unit("creep_espreitador").StartsCloaked);
            Assert.IsTrue(SquadCatalog.Unit("creep_farol").IsDetector);
            Assert.IsTrue((SquadCatalog.Unit("creep_cosmo_hierof").Tags & SquadUnitTags.MagicImmune) != 0);
            Assert.AreEqual(SquadArmorType.Divine, SquadCatalog.Unit("creep_cosmo_dragon").ArmorType);
            Assert.IsTrue((SquadCatalog.Unit("creep_cosmo_dragon").Tags & SquadUnitTags.Heroic) != 0);

            // Anti-kite leash + 25x regen
            var sim = EmptySim(64);
            var camp = sim.AddCreepCamp("LeashTest", new Vec2(30f, 30f), "creep_cao");
            var creep = sim.Entities.First(e => e.CampId == camp.Id);
            creep.Hp = creep.MaxHp * 0.4f;
            float baseRegen = creep.Unit.HpRegen;
            // Afasta o creep para alem de CreepLeashRadius (15m)
            creep.Pos = new Vec2(30f + SquadBattleSim.CreepLeashRadius + 3f, 30f);
            float hpStart = creep.Hp;
            Run(sim, 1.0f);
            Assert.IsTrue(creep.Leashing, "Creep afastado alem do leash deve voltar para casa.");
            float gained = creep.Hp - hpStart;
            Assert.Greater(gained, baseRegen * 10f, "Creep em leash deve regenerar muito acima da taxa normal (25x).");
        }

        // ── 16. Upkeep WC3 ──────────────────────────────────────────────

        [Test]
        public void Upkeep_MatchesWc3Bands_AndDefaultsDisabledInSim()
        {
            Assert.AreEqual(1.0f, SquadCombatRules.UpkeepMultiplier(0, true), 1e-4f);
            Assert.AreEqual(1.0f, SquadCombatRules.UpkeepMultiplier(50, true), 1e-4f);
            Assert.AreEqual(0.7f, SquadCombatRules.UpkeepMultiplier(51, true), 1e-4f);
            Assert.AreEqual(0.7f, SquadCombatRules.UpkeepMultiplier(80, true), 1e-4f);
            Assert.AreEqual(0.4f, SquadCombatRules.UpkeepMultiplier(81, true), 1e-4f);
            Assert.AreEqual(0.4f, SquadCombatRules.UpkeepMultiplier(120, true), 1e-4f);

            // Flag desabilitada mantem 1.0 mesmo em 120 supply
            Assert.AreEqual(1.0f, SquadCombatRules.UpkeepMultiplier(120, false), 1e-4f);
            Assert.IsFalse(new SquadBattleSim(40, 40).UpkeepEnabled, "UpkeepEnabled deve iniciar false para compatibilidade.");

            // Teste integrado em TickWorker (51..80 => 0.7; 81+ => 0.4)
            int DeliveredFor(int supplyTarget, bool upkeepOn)
            {
                var sim = EmptySim(64);
                sim.UpkeepEnabled = upkeepOn;
                sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(20f, 20f), true);
                var w = sim.SpawnUnit(SquadCatalog.ExpWorker, SquadFaction.Expedition, new Vec2(22.5f, 20f));
                // Adiciona supply virtual com tropas de custo 5 fora da rota
                int spawnedSupply = 1;
                int idx = 0;
                while (spawnedSupply < supplyTarget)
                {
                    var dummy = SpawnCustomUnit(sim, "upk_" + idx++, SquadFaction.Expedition, new Vec2(50f, 50f),
                        new SquadUnitDef { Supply = Math.Min(5, supplyTarget - spawnedSupply), MaxHp = 100 });
                    spawnedSupply += dummy.Unit.Supply;
                }
                sim.RecomputeSupply();
                w.Carry = 100;
                w.CarryType = PlanetResourceType.Minerals;
                sim.IssueOrder(w, SquadOrder.Return());
                Run(sim, 1.5f);
                return sim.Player(SquadFaction.Expedition).Minerals;
            }

            int offHigh = DeliveredFor(90, upkeepOn: false);
            int onMid = DeliveredFor(60, upkeepOn: true);
            int onHigh = DeliveredFor(90, upkeepOn: true);
            Assert.AreEqual(100, offHigh);
            Assert.AreEqual(70, onMid);
            Assert.AreEqual(40, onHigh);
        }

        // ── 17. Integridade 100% ModelPath / FallbackModelPath / PNGs ──

        private static bool ExistsNonEmptyModelInResources(string resourcesRoot, string relPath)
        {
            if (string.IsNullOrWhiteSpace(relPath)) return false;
            string norm = relPath.Replace('\\', '/');
            string fbxPath = Path.Combine(resourcesRoot, norm + ".fbx");
            if (File.Exists(fbxPath) && new FileInfo(fbxPath).Length > 0) return true;
            string prefabPath = Path.Combine(resourcesRoot, norm + ".prefab");
            return File.Exists(prefabPath) && new FileInfo(prefabPath).Length > 0;
        }

        private static bool TryReadValidPngSha256(string resourcesRoot, string relPath, out string sha256Hex, out string reason)
        {
            sha256Hex = null;
            reason = null;
            if (string.IsNullOrWhiteSpace(relPath))
            {
                reason = "path vazio";
                return false;
            }
            string norm = relPath.Replace('\\', '/');
            string fullPath = Path.Combine(resourcesRoot, norm + ".png");
            if (!File.Exists(fullPath))
            {
                reason = $"arquivo ausente ({fullPath})";
                return false;
            }
            byte[] bytes = File.ReadAllBytes(fullPath);
            if (bytes.Length < 24
                || bytes[0] != 0x89 || bytes[1] != 0x50 || bytes[2] != 0x4E || bytes[3] != 0x47
                || bytes[4] != 0x0D || bytes[5] != 0x0A || bytes[6] != 0x1A || bytes[7] != 0x0A)
            {
                reason = $"assinatura PNG invalida ({bytes.Length} bytes)";
                return false;
            }
            using (var sha = SHA256.Create())
            {
                byte[] digest = sha.ComputeHash(bytes);
                sha256Hex = BitConverter.ToString(digest).Replace("-", "").ToLowerInvariant();
            }
            return true;
        }

        private static void AssertExactPathSetMatch(
            string label,
            HashSet<string> expected,
            HashSet<string> observed)
        {
            var unexpected = observed.Where(p => !expected.Contains(p)).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
            var stale = expected.Where(p => !observed.Contains(p)).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
            Assert.IsTrue(
                unexpected.Count == 0 && stale.Count == 0,
                $"{label} divergiu da allowlist exata.\n"
                + $"  Inesperados ausentes ({unexpected.Count}): [{string.Join(", ", unexpected)}]\n"
                + $"  Stale/ja presentes ({stale.Count}): [{string.Join(", ", stale)}]");
        }

        [Test]
        public void AllCatalogUnitsBuildingsAndGenerals_HaveValidModelOrFallbackOnDisk()
        {
            SquadConquestCatalog.EnsureInitialized();
            string resourcesRoot = Path.Combine(ResolveGameAssetsRoot(), "Resources");

            bool ExistsInResources(string relPath) => ExistsNonEmptyModelInResources(resourcesRoot, relPath);

            // Allowlists EXATAS (zero isencao generica por prefixo Models/ArchonBase/):
            // 5 unidades + 0 generais = 5 + 1 interagivel (archon_war_table) = 6 FBXs primarios ausentes,
            // TODOS com FallbackModelPath real (>0 bytes) em disco.
            var pendingDropInUnitModels = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                // 5 drop-ins pendentes Arconde base em SquadConquestCatalog.SetArchonBaseUnitPath (void_drone ja existe em disco)
                "Models/ArchonBase/Units/void_saqueador",
                "Models/ArchonBase/Units/void_espectro",
                "Models/ArchonBase/Units/void_tecela",
                "Models/ArchonBase/Units/void_arcanista",
                "Models/ArchonBase/Units/void_holografico",
            };

            var pendingDropInGeneralModels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var pendingDropInInteractableModels = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                // 1 drop-in pendente interagivel (ArchonBaseWorldData.GetInteractables)
                "Models/ArchonBase/archon_war_table",
            };

            Assert.AreEqual(5, pendingDropInUnitModels.Count, "Allowlist de unidades pendentes deve conter exatamente 5 paths.");
            Assert.AreEqual(0, pendingDropInGeneralModels.Count, "Allowlist de generais pendentes deve conter exatamente 0 paths (6/6 presentes em disco).");
            Assert.AreEqual(1, pendingDropInInteractableModels.Count, "Allowlist de interagiveis pendentes deve conter exatamente 1 path.");

            var observedMissingUnitModels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var observedMissingGeneralModels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var observedMissingInteractableModels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var errors = new List<string>();
            int checkedCount = 0;

            foreach (var u in SquadCatalog.AllUnits)
            {
                checkedCount++;
                bool hasModel = ExistsInResources(u.ModelPath);
                bool hasFallback = ExistsInResources(u.FallbackModelPath);
                if (!string.IsNullOrWhiteSpace(u.FallbackModelPath) && !hasFallback)
                    errors.Add($"UNIT {u.Id}: FallbackModelPath ausente -> {u.FallbackModelPath}");
                if (!string.IsNullOrWhiteSpace(u.ModelPath) && !hasModel)
                {
                    observedMissingUnitModels.Add(u.ModelPath);
                    bool allowedPending = !string.IsNullOrWhiteSpace(u.FallbackModelPath)
                        && hasFallback
                        && pendingDropInUnitModels.Contains(u.ModelPath);
                    if (!allowedPending)
                        errors.Add($"UNIT {u.Id}: ModelPath ausente sem allowlist/fallback valido -> Model={u.ModelPath}, Fallback={u.FallbackModelPath}");
                }
                if (!hasModel && !hasFallback)
                    errors.Add($"UNIT {u.Id}: nenhum modelo/fallback valido em disco (Model={u.ModelPath}, Fallback={u.FallbackModelPath})");
            }

            // 18/18 predios RTS (9 ANU + 9 Arconde): ZERO isencoes — todos os ModelPath primarios precisam existir em disco!
            Assert.AreEqual(18, SquadCatalog.AllBuildings.Count(), "Catalogo RTS deve conter exatamente 18 predios (9 ANU + 9 Arconde).");
            int verifiedRtsBuildingsOnDisk = 0;
            foreach (var b in SquadCatalog.AllBuildings)
            {
                checkedCount++;
                bool hasModel = ExistsInResources(b.ModelPath);
                bool hasFallback = ExistsInResources(b.FallbackModelPath);
                if (!string.IsNullOrWhiteSpace(b.FallbackModelPath) && !hasFallback)
                    errors.Add($"BLD {b.Id}: FallbackModelPath ausente -> {b.FallbackModelPath}");
                if (string.IsNullOrWhiteSpace(b.ModelPath) || !hasModel)
                    errors.Add($"BLD {b.Id}: ModelPath primario ausente em disco (sem isencao) -> {b.ModelPath}");
                else
                    verifiedRtsBuildingsOnDisk++;
                if (!hasModel && !hasFallback)
                    errors.Add($"BLD {b.Id}: nenhum modelo/fallback valido em disco (Model={b.ModelPath}, Fallback={b.FallbackModelPath})");
            }
            Assert.AreEqual(18, verifiedRtsBuildingsOnDisk, "Todos os 18/18 predios RTS precisam ter ModelPath valido em disco.");

            // 6/6 Generais Arcondes: ZERO isencoes — todos os ModelPath primarios precisam existir em disco!
            Assert.AreEqual(6, SquadConquestCatalog.ArchonGenerals.Count, "Catalogo deve conter exatamente 6 Generais Arcondes.");
            int verifiedGeneralsOnDisk = 0;
            foreach (var g in SquadConquestCatalog.ArchonGenerals)
            {
                checkedCount++;
                bool hasModel = ExistsInResources(g.ModelPath);
                bool hasFallback = ExistsInResources(g.FallbackModelPath);
                if (!string.IsNullOrWhiteSpace(g.FallbackModelPath) && !hasFallback)
                    errors.Add($"GEN {g.GeneralId}: FallbackModelPath ausente -> {g.FallbackModelPath}");
                if (string.IsNullOrWhiteSpace(g.ModelPath) || !hasModel)
                {
                    if (!string.IsNullOrWhiteSpace(g.ModelPath))
                        observedMissingGeneralModels.Add(g.ModelPath);
                    errors.Add($"GEN {g.GeneralId}: ModelPath primario ausente em disco (sem isencao) -> {g.ModelPath}");
                }
                else
                    verifiedGeneralsOnDisk++;
                if (!hasModel && !hasFallback)
                    errors.Add($"GEN {g.GeneralId}: nenhum modelo/fallback valido em disco (Model={g.ModelPath}, Fallback={g.FallbackModelPath})");
            }
            Assert.AreEqual(6, verifiedGeneralsOnDisk, "Todos os 6/6 Generais Arcondes precisam ter ModelPath valido em disco.");

            // Verifica tambem os predios e interagiveis de ArchonBaseWorldData (garante que apenas archon_war_table falta como primario).
            var archonBuildings = ArchonBaseWorldData.GetBuildings();
            Assert.AreEqual(9, archonBuildings.Count, "ArchonBaseWorldData deve listar exatamente 9 predios imperiais.");
            foreach (var ab in archonBuildings)
            {
                checkedCount++;
                bool hasModel = ExistsInResources(ab.PrimaryModelResourcePath);
                bool hasFallback = ExistsInResources(ab.FallbackModelResourcePath);
                if (!string.IsNullOrWhiteSpace(ab.FallbackModelResourcePath) && !hasFallback)
                    errors.Add($"ARCHON_BLD {ab.AssetKey}: FallbackModelResourcePath ausente -> {ab.FallbackModelResourcePath}");
                if (string.IsNullOrWhiteSpace(ab.PrimaryModelResourcePath) || !hasModel)
                    errors.Add($"ARCHON_BLD {ab.AssetKey}: PrimaryModelResourcePath ausente em disco (sem isencao) -> {ab.PrimaryModelResourcePath}");
            }

            var archonInteractables = ArchonBaseWorldData.GetInteractables();
            Assert.Greater(archonInteractables.Count, 0, "ArchonBaseWorldData.GetInteractables() nao pode ser vazio.");
            foreach (var st in archonInteractables)
            {
                checkedCount++;
                bool hasModel = ExistsInResources(st.PrimaryModelResourcePath);
                bool hasFallback = ExistsInResources(st.FallbackModelResourcePath);
                if (!string.IsNullOrWhiteSpace(st.FallbackModelResourcePath) && !hasFallback)
                    errors.Add($"ARCHON_INT {st.StationId}: FallbackModelResourcePath ausente -> {st.FallbackModelResourcePath}");
                if (!string.IsNullOrWhiteSpace(st.PrimaryModelResourcePath) && !hasModel)
                {
                    observedMissingInteractableModels.Add(st.PrimaryModelResourcePath);
                    bool allowedPending = !string.IsNullOrWhiteSpace(st.FallbackModelResourcePath)
                        && hasFallback
                        && pendingDropInInteractableModels.Contains(st.PrimaryModelResourcePath);
                    if (!allowedPending)
                        errors.Add($"ARCHON_INT {st.StationId}: PrimaryModelResourcePath ausente sem allowlist/fallback valido -> Model={st.PrimaryModelResourcePath}, Fallback={st.FallbackModelResourcePath}");
                }
                if (!hasModel && !hasFallback)
                    errors.Add($"ARCHON_INT {st.StationId}: nenhum modelo/fallback valido em disco (Model={st.PrimaryModelResourcePath}, Fallback={st.FallbackModelResourcePath})");
            }

            Assert.Greater(checkedCount, 160, "Catalogo deve ter mais de 160 definicoes checadas.");
            Assert.IsEmpty(errors, "Paths 3D quebrados detectados:\n" + string.Join("\n", errors));

            AssertExactPathSetMatch("pendingDropInUnitModels", pendingDropInUnitModels, observedMissingUnitModels);
            AssertExactPathSetMatch("pendingDropInGeneralModels", pendingDropInGeneralModels, observedMissingGeneralModels);
            AssertExactPathSetMatch("pendingDropInInteractableModels", pendingDropInInteractableModels, observedMissingInteractableModels);
            Assert.AreEqual(
                5,
                observedMissingUnitModels.Count + observedMissingGeneralModels.Count,
                "Total de unidades + generais com FBX primario pendente deve ser exatamente 5.");
            Assert.AreEqual(
                6,
                observedMissingUnitModels.Count + observedMissingGeneralModels.Count + observedMissingInteractableModels.Count,
                "Total de FBXs primarios ausentes (5 unidades Void base + archon_war_table) deve ser exatamente 6.");

            // Valida presenca fisica dos novos FBXs AAA instalados por @drive-assets (#695)
            string[] driveRequiredModels =
            {
                "Models/ArchonBase/archon_cathedral_citadel",
                "Models/ArchonBase/archon_legion_crypt",
                "Models/ArchonBase/archon_generals_altar",
                "Models/ArchonBase/archon_war_obelisk",
                "Models/ArchonBase/archon_void_pylon",
                "Models/ArchonBase/archon_crimson_spire_tower",
                "Models/ArchonBase/archon_monster_abyss_pit",
                "Models/ArchonBase/archon_starship_dock",
                "Models/ArchonBase/archon_dark_extractor",
                "Models/ArchonBase/archon_citadel_portal",
                "Models/ArchonBase/archon_dock_beacon",
                "Models/ArchonBase/Units/void_drone",
                "Models/SquadBattle/Units/exp_coletor",
                "Models/SquadBattle/Units/exp_coletor_drone",
                "Models/SquadBattle/Units/exp_coletor_golem",
                "Models/SquadBattle/Base/anu_citadel",
                "Models/SquadBattle/Base/anu_barracks",
                "Models/SquadBattle/Base/anu_forge",
                "Models/SquadBattle/Base/anu_astral_lyceum",
                "Models/SquadBattle/Base/anu_supply_pylon",
                "Models/SquadBattle/Base/anu_defense_turret",
                "Models/SquadBattle/Base/anu_monster_sanctuary",
                "Models/SquadBattle/Base/anu_ship_hangar",
                "Models/SquadBattle/Base/anu_mine_refinery",
            };
            var missingDrive = driveRequiredModels.Where(p => !ExistsInResources(p)).ToList();
            Assert.IsEmpty(missingDrive, "FBXs do Drive ausentes em disco:\n" + string.Join("\n", missingDrive));

            // Valida presenca fisica dos 18 FBXs entregues no PR #76 (12 unidades + 6 generais)
            string[] pr76RequiredModels =
            {
                "Models/SquadBattle/Units/anu_det_probe",
                "Models/SquadBattle/Units/anu_inf_stealth",
                "Models/ArchonBase/Units/arc_inf_acolyte",
                "Models/ArchonBase/Units/arc_inf_bombardier",
                "Models/ArchonBase/Units/arc_inf_marksman",
                "Models/ArchonBase/Units/arc_inf_stalker",
                "Models/ArchonBase/Units/arc_inf_templar",
                "Models/ArchonBase/Units/arc_inf_warlock",
                "Models/ArchonBase/Units/archon_aa_orbital_flak",
                "Models/ArchonBase/Units/archon_air_siphon_frigate",
                "Models/ArchonBase/Units/archon_cosmic_harpoon_corvette",
                "Models/ArchonBase/Units/archon_cosmic_wraith_fighter",
                "Models/ArchonBase/Generals/gen_archon_vorath",
                "Models/ArchonBase/Generals/gen_archon_nyxara",
                "Models/ArchonBase/Generals/gen_archon_kralox",
                "Models/ArchonBase/Generals/gen_archon_zephyra",
                "Models/ArchonBase/Generals/gen_archon_morthael",
                "Models/ArchonBase/Generals/gen_archon_malakor_avatar",
            };
            var missingPr76 = pr76RequiredModels.Where(p => !ExistsInResources(p)).ToList();
            Assert.IsEmpty(missingPr76, "FBXs do PR #76 ausentes em disco:\n" + string.Join("\n", missingPr76));
        }

        [Test]
        public void BaseBuildingCatalog_All14Thumbnails_AreUniqueValidPngsOnDisk()
        {
            string resourcesRoot = Path.Combine(ResolveGameAssetsRoot(), "Resources");
            var allBuildings = BaseBuildingCatalog.AllIncludingDefenses();
            Assert.AreEqual(14, allBuildings.Count, "BaseBuildingCatalog.AllIncludingDefenses() deve conter exatamente 14 predios.");

            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenHashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var registeredPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var errors = new List<string>();

            foreach (var def in allBuildings)
            {
                string thumbPath = def.ThumbnailResourcePath;
                if (string.IsNullOrWhiteSpace(thumbPath))
                {
                    errors.Add($"{def.Id}: ThumbnailResourcePath vazio.");
                    continue;
                }
                string norm = thumbPath.Replace('\\', '/');
                registeredPaths.Add(norm);
                if (!seenPaths.Add(norm))
                    errors.Add($"{def.Id}: ThumbnailResourcePath duplicado -> {norm}");

                if (!TryReadValidPngSha256(resourcesRoot, norm, out string sha, out string reason))
                {
                    errors.Add($"{def.Id}: PNG invalido/ausente para {norm} -> {reason}");
                    continue;
                }

                if (seenHashes.TryGetValue(sha, out string otherId))
                    errors.Add($"{def.Id}: PNG identico (SHA-256 duplicado) ao de {otherId} -> {norm}");
                else
                    seenHashes[sha] = def.Id;
            }

            string[] requiredNewAnuDefenseIcons =
            {
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_defense_turret",
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_wall_straight",
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_gatehouse",
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_bridge",
            };
            foreach (string requiredPath in requiredNewAnuDefenseIcons)
            {
                if (!registeredPaths.Contains(requiredPath))
                    errors.Add($"Icone obrigatorio ausente no BaseBuildingCatalog: {requiredPath}");
            }

            Assert.IsEmpty(errors, "Falhas nos thumbnails PNG de BaseBuildingCatalog:\n" + string.Join("\n", errors));
            Assert.AreEqual(14, seenPaths.Count, "Todos os 14 paths de thumbnail devem ser unicos.");
            Assert.AreEqual(14, seenHashes.Count, "Todos os 14 arquivos PNG de thumbnail devem ter conteudo unico.");
        }

        // ── 18. Secao 9: 3 Camadas Verticais (Ground / Air / Cosmic) ────

        [Test]
        public void VerticalLayers_GroundAirCosmic_EnforceReachAndSeparation()
        {
            var sim = EmptySim(64);
            var lancador = sim.SpawnUnit("anu_cls_lancador_orbital", SquadFaction.Expedition, new Vec2(10f, 20f));
            var flak = sim.SpawnUnit("anu_aa_orbital_flak", SquadFaction.Expedition, new Vec2(10f, 24f));
            var archonFlak = sim.SpawnUnit("archon_aa_orbital_flak", SquadFaction.Void, new Vec2(40f, 24f));

            var groundEnemy = SpawnCustomUnit(sim, "v_ground", SquadFaction.Void, new Vec2(14f, 24f),
                new SquadUnitDef { MaxHp = 500, AltitudeLayer = SquadAltitudeLayer.Ground, MoveSpeed = 0f, Damage = 0 });
            var airEnemy = SpawnCustomUnit(sim, "v_air", SquadFaction.Void, new Vec2(14f, 20f),
                new SquadUnitDef { MaxHp = 500, AltitudeLayer = SquadAltitudeLayer.Air, IsFlying = true, FlightAltitude = 5.5f, MoveSpeed = 0f, Damage = 0 });
            var cosmicEnemy = SpawnCustomUnit(sim, "v_cosmic", SquadFaction.Void, new Vec2(16f, 24f),
                new SquadUnitDef { MaxHp = 500, AltitudeLayer = SquadAltitudeLayer.Cosmic, IsFlying = true, FlightAltitude = 14.0f, MoveSpeed = 0f, Damage = 0 });

            // Camadas e dominio
            Assert.AreEqual(SquadAltitudeLayer.Ground, groundEnemy.EffectiveAltitudeLayer);
            Assert.AreEqual(SquadAltitudeLayer.Air, airEnemy.EffectiveAltitudeLayer);
            Assert.AreEqual(SquadAltitudeLayer.Cosmic, cosmicEnemy.EffectiveAltitudeLayer);
            Assert.IsFalse(SquadUnitAutocastAi.CanHitDomain(lancador, airEnemy));
            Assert.IsFalse(SquadUnitAutocastAi.CanHitDomain(lancador, cosmicEnemy));
            Assert.IsTrue(SquadUnitAutocastAi.CanHitDomain(lancador, groundEnemy));

            Assert.IsFalse(SquadUnitAutocastAi.CanHitDomain(flak, groundEnemy), "Flak Orbital nao atinge solo.");
            Assert.IsTrue(SquadUnitAutocastAi.CanHitDomain(flak, airEnemy), "Flak Orbital atinge Air.");
            Assert.IsTrue(SquadUnitAutocastAi.CanHitDomain(flak, cosmicEnemy), "Flak Orbital atinge Cosmic.");
            Assert.AreEqual(SquadAltitudeLayer.Air | SquadAltitudeLayer.Cosmic, archonFlak.EffectiveTargetLayers);

            // Flak nao causa dano em groundEnemy (desliga lancador p/ isolar o teste), mas causa dano em cosmicEnemy
            sim.Entities.Remove(lancador);
            sim.IssueOrder(flak, SquadOrder.Attack(groundEnemy.Id));
            Run(sim, 2.0f);
            Assert.AreEqual(groundEnemy.MaxHp, groundEnemy.Hp, 0.1f, "Flak Orbital nao deve ferir Ground.");

            sim.IssueOrder(flak, SquadOrder.Attack(cosmicEnemy.Id));
            Run(sim, 2.5f);
            Assert.Less(cosmicEnemy.Hp, cosmicEnemy.MaxHp, "Flak Orbital deve ferir Cosmic.");

            // Cosmic passa livre sobre Air na mesma coordenada (sem separacao fisica)
            var simSep = EmptySim(64);
            var airMid = SpawnCustomUnit(simSep, "sep_air", SquadFaction.Expedition, new Vec2(20f, 20f),
                new SquadUnitDef { MaxHp = 400, AltitudeLayer = SquadAltitudeLayer.Air, IsFlying = true, FlightAltitude = 5.5f, Radius = 1.0f, MoveSpeed = 0f });
            var cosmicTop = SpawnCustomUnit(simSep, "sep_cosmic", SquadFaction.Expedition, new Vec2(20.1f, 20f),
                new SquadUnitDef { MaxHp = 400, AltitudeLayer = SquadAltitudeLayer.Cosmic, IsFlying = true, FlightAltitude = 14.0f, Radius = 1.0f, MoveSpeed = 0f });
            Run(simSep, 1.0f);
            Assert.AreEqual(0.1f, Vec2.Distance(airMid.Pos, cosmicTop.Pos), 0.05f,
                "Unidade Cosmic deve sobrevoar Air sem empurrar nem ser empurrada por ResolveSeparation.");
        }

        // ── 19. Secao 9: GravityPull vs Ensnare em Cosmic ───────────────

        [Test]
        public void GravityPull_PullsCosmicToAir_WhileEnsnareIgnoresCosmicDirectly()
        {
            var sim = EmptySim(64);
            var cosmic = sim.SpawnUnit("anu_cosmic_seraph_fighter", SquadFaction.Expedition, new Vec2(20f, 20f));
            var harpoon = sim.SpawnUnit("archon_cosmic_harpoon_corvette", SquadFaction.Void, new Vec2(26f, 20f));
            var webber = sim.SpawnUnit("arc_aa_webber", SquadFaction.Void, new Vec2(23f, 20f));
            harpoon.AbilityAutocast[0] = false; harpoon.AbilityAutocast[1] = false;
            webber.AbilityAutocast[0] = false; webber.AbilityAutocast[1] = false;
            Assert.AreEqual(SquadAltitudeLayer.Cosmic, cosmic.EffectiveAltitudeLayer);
            Assert.IsFalse(SquadUnitAutocastAi.CanHitDomain(webber, cosmic), "Webber (Ground|Air) nao pode mirar Cosmic livre.");

            // Ensnare direto em Cosmic nao faz nada (sem GravityPull previo)
            var ensHero = SpawnCustomHero(sim, "g_ens_hero", SquadFaction.Void, new Vec2(18f, 20f),
                new SquadUnitDef { MaxHp = 600, MaxMana = 200, AttackRange = 10f },
                new SquadAbilityDef
                {
                    SkillId = "g_ens", Kind = SquadAbilityKind.Ensnare, ManaCost = 10, Cooldown = 4f,
                    Range = 12f, DurationSeconds = 5f
                });
            Assert.AreEqual(SquadCommandResult.Invalid, sim.OrderCast(ensHero, 0, cosmic.Id, cosmic.Pos));
            Run(sim, 0.35f);
            Assert.AreEqual(0f, cosmic.EnsnareTimer, 1e-3f, "Ensnare nao pode prender Cosmic diretamente.");
            Assert.AreEqual(SquadAltitudeLayer.Cosmic, cosmic.EffectiveAltitudeLayer);

            // Reativa autocast do harpoon: P2 escolhe GravityPull contra Cosmic
            harpoon.AbilityAutocast[0] = true;
            Assert.IsTrue(SquadUnitAutocastAi.TryPickAutocast(sim, harpoon, out int pullSlot, out var pullTarget, out _));
            Assert.AreEqual(SquadAbilityKind.GravityPull, harpoon.Unit.UnitAbilities[pullSlot].Kind);
            Assert.AreEqual(cosmic, pullTarget);

            // Deixa harpoon executar GravityPull -> cosmic cai para camada Air + Slow 35%
            Run(sim, 0.6f);
            Assert.Greater(cosmic.GravityPulledTimer, 0f, "GravityPull deve ativar GravityPulledTimer.");
            Assert.AreEqual(SquadAltitudeLayer.Air, cosmic.EffectiveAltitudeLayer, "Cosmic puxado deve cair para Air.");
            Assert.Greater(cosmic.SlowTimer, 0f, "Corveta Arpao deve aplicar Slow 35% junto com GravityPull.");
            Assert.IsTrue(SquadUnitAutocastAi.CanHitDomain(webber, cosmic), "Webber (Ground|Air) deve poder atacar Cosmic enquanto puxado para Air.");

            // Apos expirar GravityPull, volta a Cosmic
            Run(sim, 6.0f);
            Assert.AreEqual(0f, cosmic.GravityPulledTimer, 1e-3f);
            Assert.AreEqual(SquadAltitudeLayer.Cosmic, cosmic.EffectiveAltitudeLayer);
        }

        // ── 20. Secao 9: Torre Nv.4+ anti-Cosmic e Hangar/Doca Nv.3+ ────

        [Test]
        public void TowerLevel4_UnlocksAntiCosmic_AndShipyardLevel3_GatesCosmicTraining()
        {
            Assert.IsTrue((SquadStructureUpgradeRules.GetTowerTargetLayersForLevel(3) & SquadAltitudeLayer.Cosmic) == 0);
            Assert.IsTrue((SquadStructureUpgradeRules.GetTowerTargetLayersForLevel(4) & SquadAltitudeLayer.Cosmic) != 0);
            Assert.IsTrue((SquadStructureUpgradeRules.GetTowerTargetLayersForLevel(5) & SquadAltitudeLayer.Cosmic) != 0);

            var sim = EmptySim(64);
            var p = sim.Player(SquadFaction.Expedition);
            p.Minerals = 50000;
            p.Metals = 50000;
            var main = sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(16f, 16f), true);
            sim.PlaceBuilding(SquadCatalog.ExpSupply, SquadFaction.Expedition, new Vec2(24f, 16f), true);
            sim.PlaceBuilding(SquadCatalog.ExpSupply, SquadFaction.Expedition, new Vec2(28f, 16f), true);
            sim.PlaceBuilding(SquadCatalog.ExpSupply, SquadFaction.Expedition, new Vec2(32f, 16f), true);
            var tower = sim.PlaceBuilding(SquadCatalog.ExpTower, SquadFaction.Expedition, new Vec2(24f, 24f), true);
            tower.StructureLevel = 3;
            p.SetStructureLevel(SquadStructureBranch.Tower, 3);

            var cosmic = sim.SpawnUnit("archon_cosmic_wraith_fighter", SquadFaction.Void, new Vec2(30f, 24f));
            cosmic.AbilityAutocast[0] = false; cosmic.AbilityAutocast[1] = false;
            cosmic.RevealedTimer = 10f; // visivel para testar alcance vertical da torre
            Assert.IsFalse(SquadUnitAutocastAi.CanHitDomain(tower, cosmic), "Torre Nv.3 nao deve mirar Cosmic.");
            Run(sim, 2.5f);
            Assert.AreEqual(cosmic.MaxHp, cosmic.Hp, 0.1f, "Torre Nv.3 nao pode causar dano em Cosmic.");

            tower.StructureLevel = 4;
            p.SetStructureLevel(SquadStructureBranch.Tower, 4);
            Assert.IsTrue(SquadUnitAutocastAi.CanHitDomain(tower, cosmic), "Torre Nv.4 deve mirar Cosmic.");
            Run(sim, 2.5f);
            Assert.Less(cosmic.Hp, cosmic.MaxHp, "Torre Nv.4 deve causar dano em Cosmic.");

            // Gate de treino Nv.3+ para Cosmic em ShipHangar e VoidShipyard
            var hangar = sim.PlaceBuilding(SquadConquestCatalog.ExpShipHangar, SquadFaction.Expedition, new Vec2(40f, 16f), true);
            p.SetStructureLevel(SquadStructureBranch.Citadel, 3);
            p.SetStructureLevel(SquadStructureBranch.ShipHangar, 1);
            Assert.AreEqual(SquadCommandResult.MissingRequirement, sim.CanTrain(hangar, "anu_cosmic_seraph_fighter"));
            Assert.AreEqual(SquadCommandResult.MissingRequirement, sim.CanTrain(hangar, "anu_cosmic_grav_corvette"));
            p.SetStructureLevel(SquadStructureBranch.ShipHangar, 2);
            Assert.AreEqual(SquadCommandResult.MissingRequirement, sim.CanTrain(hangar, "anu_cosmic_seraph_fighter"));
            p.SetStructureLevel(SquadStructureBranch.ShipHangar, 3);
            Assert.AreEqual(SquadCommandResult.Ok, sim.CanTrain(hangar, "anu_cosmic_seraph_fighter"));
            Assert.AreEqual(SquadCommandResult.Ok, sim.CanTrain(hangar, "anu_cosmic_grav_corvette"));

            var pv = sim.Player(SquadFaction.Void);
            pv.Minerals = 50000;
            pv.Metals = 50000;
            sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(48f, 48f), true);
            sim.PlaceBuilding(SquadCatalog.VoidSupply, SquadFaction.Void, new Vec2(56f, 48f), true);
            sim.PlaceBuilding(SquadCatalog.VoidSupply, SquadFaction.Void, new Vec2(56f, 40f), true);
            var shipyard = sim.PlaceBuilding(SquadConquestCatalog.VoidShipyard, SquadFaction.Void, new Vec2(40f, 48f), true);
            pv.SetStructureLevel(SquadStructureBranch.ShipHangar, 2);
            Assert.AreEqual(SquadCommandResult.MissingRequirement, sim.CanTrain(shipyard, "archon_cosmic_wraith_fighter"));
            Assert.AreEqual(SquadCommandResult.MissingRequirement, sim.CanTrain(shipyard, "archon_cosmic_harpoon_corvette"));
            pv.SetStructureLevel(SquadStructureBranch.ShipHangar, 3);
            Assert.AreEqual(SquadCommandResult.Ok, sim.CanTrain(shipyard, "archon_cosmic_wraith_fighter"));
            Assert.AreEqual(SquadCommandResult.Ok, sim.CanTrain(shipyard, "archon_cosmic_harpoon_corvette"));
            Assert.IsNotNull(main);
        }

        // ── 21. Secao 9: Integridade das 8 tropas Lote D ────────────────

        [Test]
        public void LotD_VerticalCombatUnits_All8RegisteredWiredAndConfigured()
        {
            Assert.AreEqual(8, SquadExpandedRosterCatalog.LotDVerticalCombatUnits.Count);

            string[] expectedIds =
            {
                "anu_aa_orbital_flak",
                "archon_aa_orbital_flak",
                "anu_cosmic_seraph_fighter",
                "archon_cosmic_wraith_fighter",
                "anu_cosmic_grav_corvette",
                "archon_cosmic_harpoon_corvette",
                "anu_air_kamikaze_dart",
                "archon_air_siphon_frigate"
            };
            foreach (var id in expectedIds)
                Assert.IsNotNull(SquadCatalog.Unit(id), $"Lote D ausente em SquadCatalog: {id}");

            CollectionAssert.Contains(SquadCatalog.Building(SquadCatalog.ExpBarracks).Trains, "anu_aa_orbital_flak");
            CollectionAssert.Contains(SquadCatalog.Building(SquadCatalog.VoidBarracks).Trains, "archon_aa_orbital_flak");
            CollectionAssert.Contains(SquadCatalog.Building(SquadConquestCatalog.ExpShipHangar).Trains, "anu_cosmic_seraph_fighter");
            CollectionAssert.Contains(SquadCatalog.Building(SquadConquestCatalog.ExpShipHangar).Trains, "anu_cosmic_grav_corvette");
            CollectionAssert.Contains(SquadCatalog.Building(SquadConquestCatalog.ExpShipHangar).Trains, "anu_air_kamikaze_dart");
            CollectionAssert.Contains(SquadCatalog.Building(SquadConquestCatalog.VoidShipyard).Trains, "archon_cosmic_wraith_fighter");
            CollectionAssert.Contains(SquadCatalog.Building(SquadConquestCatalog.VoidShipyard).Trains, "archon_cosmic_harpoon_corvette");
            CollectionAssert.Contains(SquadCatalog.Building(SquadConquestCatalog.VoidShipyard).Trains, "archon_air_siphon_frigate");

            Assert.AreEqual(SquadAltitudeLayer.Cosmic, SquadCatalog.Unit("creep_cosmo_dragon").ResolveAltitudeLayer());
            Assert.AreEqual(SquadAltitudeLayer.Air, SquadCatalog.Unit("creep_wyvern").ResolveAltitudeLayer());
            Assert.AreEqual(SquadAltitudeLayer.Air, SquadCatalog.Unit("creep_dragao_3cab").ResolveAltitudeLayer());
            Assert.IsTrue(SquadCatalog.Unit("anu_cosmic_grav_corvette").IsDetector);
            Assert.IsTrue(SquadCatalog.Unit("archon_cosmic_harpoon_corvette").IsDetector);
            Assert.IsTrue(SquadCatalog.Unit("archon_cosmic_wraith_fighter").StartsCloaked);
        }
    }
}
