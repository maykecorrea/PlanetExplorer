using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Valida toda a dinâmica de armas de longo alcance e projéteis 3D por família de arma:
    /// - Arco -> Flecha 3D em arco parabólico;
    /// - Rifle / Pistolas Duplas -> Tiro de luz de plasma retilíneo (e rajada dupla nas pistolas);
    /// - Cajados / Grimórios / Orbes -> Bola de plasma energética arcano-cósmica distinta do rifle e da arma, escalando com MAG;
    /// - Chakram / Leques -> Disco giratório; Tridente ranged -> Lança de energia; Chicote -> Estalo de plasma;
    /// - Alcance real em metros, sync da Arena 360° (FFXICombatant), seleção de clip e voo + impacto determinístico do runner 3D.
    /// </summary>
    public sealed class WeaponBasicAttackDynamicsTests
    {
        private readonly List<GameObject> _created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _created.Count; i++)
                if (_created[i] != null) Object.DestroyImmediate(_created[i]);
            _created.Clear();
        }

        private static CombatUnitState CreateUnitWithWeaponKind(WeaponKind kind, int atk = 30, int mag = 90)
        {
            var unit = new CombatUnitState
            {
                UnitId = "test_hero",
                Name = "TestHero",
                Level = 10,
                BaseMaxHp = 500,
                CurrentHp = 500,
                BaseMaxMp = 200,
                CurrentMp = 200,
                BaseAtk = atk,
                BaseMag = mag
            };

            foreach (var item in ItemCatalog.All)
            {
                if (item != null && item.EquipSlot == EquipmentSlot.Weapon && BlacksmithEnchantAndDismantleSystem.ResolveWeaponKind(item) == kind)
                {
                    unit.EquippedWeaponId = item.Id;
                    break;
                }
            }
            return unit;
        }

        [Test]
        public void Bow_ResolvesToFlyingParabolicArrow_WithLongReach()
        {
            var hero = CreateUnitWithWeaponKind(WeaponKind.Bow, atk: 65, mag: 15);
            Assert.IsFalse(string.IsNullOrEmpty(hero.EquippedWeaponId), "Catálogo deve conter pelo menos um Arco.");

            var profile = WeaponBasicAttackDynamics.ResolveForUnit(hero);
            Assert.AreEqual(WeaponKind.Bow, profile.WeaponKind);
            Assert.AreEqual(WeaponBasicProjectileKind.Arrow, profile.ProjectileKind);
            Assert.IsTrue(profile.IsRanged);
            Assert.GreaterOrEqual(profile.ReachMeters, 13.5f);
            Assert.Greater(profile.ArcHeightFactor, 0.04f, "Flecha de arco deve voar em arco parabólico.");
            Assert.AreEqual(ElementType.Physical, profile.ImpactElement);

            // Verifica que o ponto médio (t=0.5) sobe acima da linha reta (parábola real)
            WeaponBasicAttackDynamics.EvaluateTrajectoryPoint(0f, 1f, 0f, 0f, 1f, 12f, 0.5f, profile, 1f, out _, out float midY, out _);
            Assert.Greater(midY, 1.3f, "Flecha deve descrever arco parabólico visível no meio do voo.");

            float slotReach = WeaponBasicAttackDynamics.ResolveBasicOrSlotRangeMeters(null, hero);
            Assert.GreaterOrEqual(slotReach, 13.5f, "Ataque básico de arco nunca pode cair no antigo limite melee de 2.4m.");
        }

        [Test]
        public void RifleAndDualPistols_ResolveToStraightPlasmaLightBolts_WithDualBurstForPistols()
        {
            var rifleHero = CreateUnitWithWeaponKind(WeaponKind.Rifle, atk: 80, mag: 20);
            var rifleProfile = WeaponBasicAttackDynamics.ResolveForUnit(rifleHero);
            Assert.AreEqual(WeaponBasicProjectileKind.PlasmaBolt, rifleProfile.ProjectileKind);
            Assert.IsTrue(rifleProfile.IsRanged);
            Assert.GreaterOrEqual(rifleProfile.ReachMeters, 14.0f);
            Assert.AreEqual(0f, rifleProfile.ArcHeightFactor, 0.0001f, "Tiro de plasma deve viajar em linha reta.");
            Assert.Greater(rifleProfile.ProjectileSpeed, 38f);
            Assert.AreEqual(1, rifleProfile.BurstCount);

            var pistolHero = CreateUnitWithWeaponKind(WeaponKind.DualPistols, atk: 70, mag: 20);
            var pistolProfile = WeaponBasicAttackDynamics.ResolveForUnit(pistolHero);
            Assert.AreEqual(WeaponBasicProjectileKind.PlasmaBolt, pistolProfile.ProjectileKind);
            Assert.IsTrue(pistolProfile.IsRanged);
            Assert.GreaterOrEqual(pistolProfile.ReachMeters, 11.0f);
            Assert.AreEqual(2, pistolProfile.BurstCount, "Pistolas Duplas devem disparar rajada dupla de plasma.");
            Assert.Greater(pistolProfile.BurstIntervalSeconds, 0.05f);
        }

        [Test]
        public void StaffSpellbookAndOrb_ResolveToDistinctArcanePlasmaOrb_ScalingWithMagic()
        {
            var rifleProfile = WeaponBasicAttackDynamics.ResolveForWeaponKind(WeaponKind.Rifle, WeaponCombatCategory.TwoHandRanged, 4);

            foreach (var kind in new[] { WeaponKind.Staff, WeaponKind.Spellbook, WeaponKind.AntimatterOrb })
            {
                var mage = CreateUnitWithWeaponKind(kind, atk: 20, mag: 120);
                var profile = WeaponBasicAttackDynamics.ResolveForUnit(mage);

                Assert.AreEqual(WeaponBasicProjectileKind.ArcanePlasmaOrb, profile.ProjectileKind, $"Esperado ArcanePlasmaOrb para {kind}.");
                Assert.IsTrue(profile.IsRanged);
                Assert.IsTrue(profile.UsesMagicStat, $"Normal hit de {kind} deve escalar com MAG.");
                Assert.AreEqual(ElementType.Cosmic, profile.ImpactElement);
                Assert.GreaterOrEqual(profile.ReachMeters, 11.5f);
                Assert.Greater(profile.HelixAmplitude, 0.1f, "Bola de plasma arcana do cajado deve ter ondulação energética própria.");

                // Garante que a cor/dinâmica da bola do cajado (violeta-magenta) é claramente diferente do feixe carmesim do rifle de 2 mãos
                float colorDiff = Mathf.Abs(profile.PrimaryR - rifleProfile.PrimaryR)
                                + Mathf.Abs(profile.PrimaryG - rifleProfile.PrimaryG)
                                + Mathf.Abs(profile.PrimaryB - rifleProfile.PrimaryB);
                Assert.Greater(colorDiff, 0.8f, "Bola de plasma do cajado deve ter paleta nitidamente distinta do feixe carmesim do rifle.");

                int offense = WeaponBasicAttackDynamics.ResolveOffenseStat(mage, profile.ImpactElement, profile.UsesMagicStat);
                Assert.GreaterOrEqual(offense, mage.EffectiveMag, "Mago com cajado deve usar MAG no ataque normal à distância.");
            }
        }

        [Test]
        public void MeleeWeapons_StayMelee_WhileChakramAndWhipHaveRangedDynamics()
        {
            var swordProfile = WeaponBasicAttackDynamics.ResolveForWeaponKind(WeaponKind.Sword, WeaponCombatCategory.OneHandMelee, 0);
            Assert.IsFalse(swordProfile.IsRanged);
            Assert.AreEqual(WeaponBasicProjectileKind.None, swordProfile.ProjectileKind);
            Assert.LessOrEqual(swordProfile.ReachMeters, 3.6f);

            var chakram = WeaponBasicAttackDynamics.ResolveForWeaponKind(WeaponKind.Chakram, WeaponCombatCategory.OneHandRanged, 2);
            Assert.IsTrue(chakram.IsRanged);
            Assert.AreEqual(WeaponBasicProjectileKind.SpinningDisc, chakram.ProjectileKind);

            var whip = WeaponBasicAttackDynamics.ResolveForWeaponKind(WeaponKind.Whip, WeaponCombatCategory.OneHandRanged, 1);
            Assert.IsTrue(whip.IsRanged);
            Assert.AreEqual(WeaponBasicProjectileKind.PlasmaLash, whip.ProjectileKind);
        }

        [Test]
        public void FFXICombatant_SyncFromCombatUnit_ActivatesRangedReachForEquippedBowRifleOrStaff()
        {
            foreach (var kind in new[] { WeaponKind.Bow, WeaponKind.Rifle, WeaponKind.Staff })
            {
                var unit = CreateUnitWithWeaponKind(kind, atk: 40, mag: 95);
                var combatant = new FFXICombatant();
                combatant.SyncFromCombatUnit(unit);

                Assert.IsTrue(combatant.IsRangedArchetype, $"FFXICombatant deve ativar IsRangedArchetype ao equipar {kind}.");
                Assert.GreaterOrEqual(combatant.AttackRange, 11.5f, $"AttackRange na Arena 360° deve refletir alcance real de {kind}.");
            }
        }

        [Test]
        public void MotionStyleAndComboClips_RecognizeAllRangedWeapons()
        {
            Assert.AreEqual(WeaponMotionStyle.RangedRifleOrBow, WeaponMotionStyleCatalog.ResolveStyleForWeapon("Models/Weapons/wpn_arco_cosmico", false));
            Assert.AreEqual(WeaponMotionStyle.RangedRifleOrBow, WeaponMotionStyleCatalog.ResolveStyleForWeapon("Models/Weapons/wpn_dual_pistols", false));
            Assert.AreEqual(WeaponMotionStyle.ArcaneStaffOrOrb, WeaponMotionStyleCatalog.ResolveStyleForWeapon("Models/Weapons/wpn_t4_cajado_lendario", false));
            Assert.AreEqual(WeaponMotionStyle.ArcaneStaffOrOrb, WeaponMotionStyleCatalog.ResolveStyleForWeapon("Models/Weapons/wpn_antimatter_orb", false));
            Assert.AreEqual(WeaponMotionStyle.ArcaneStaffOrOrb, WeaponMotionStyleCatalog.ResolveStyleForWeapon("Models/Weapons/wpn_spellbook", false));

            var bowProfile = WeaponBasicAttackDynamics.ResolveForWeaponKind(WeaponKind.Bow);
            string bowClip = KharDunWorldCombatController.ResolveWeaponAwareComboClip(null, 0, bowProfile, out _);
            Assert.AreEqual(GunAnimationRules.BowShootClip, bowClip);

            var staffProfile = WeaponBasicAttackDynamics.ResolveForWeaponKind(WeaponKind.Staff);
            string staffClip = KharDunWorldCombatController.ResolveWeaponAwareComboClip(null, 0, staffProfile, out _);
            Assert.AreEqual(WeaponMotionStyleCatalog.ResolveWeaponComboClip(WeaponMotionStyleCatalog.WeaponComboCategory.Staff, 0, false), staffClip);

            // 3 golpes básicos visualmente distintos por passo visual (M2)
            var seen = new HashSet<string>();
            for (int v = 0; v < 3; v++)
                seen.Add(KharDunWorldCombatController.ResolveWeaponAwareComboClip(null, v, staffProfile, out _));
            Assert.AreEqual(3, seen.Count, "O cajado precisa de 3 golpes básicos distintos.");
        }

        [Test]
        public void ProjectileRunner_SimulatesArrowPlasmaAndStaffOrbFlightAndTriggersImpact()
        {
            var host = new GameObject("TestWeaponProjectileHost");
            _created.Add(host);
            var runner = WeaponBasicProjectileRunner.EnsureFor(host.transform);

            // Testa Arco (1 flecha), Pistolas Duplas (rajada de 2 tiros de plasma) e Cajado (1 bola arcana de plasma)
            var cases = new[]
            {
                (WeaponBasicAttackDynamics.ResolveForWeaponKind(WeaponKind.Bow, WeaponCombatCategory.TwoHandRanged, 4), 1),
                (WeaponBasicAttackDynamics.ResolveForWeaponKind(WeaponKind.DualPistols, WeaponCombatCategory.OneHandRanged, 2), 2),
                (WeaponBasicAttackDynamics.ResolveForWeaponKind(WeaponKind.Staff, WeaponCombatCategory.TwoHandRanged, 4), 1)
            };

            foreach (var (profile, expectedImpacts) in cases)
            {
                int impacts = 0;
                Vector3 lastImpactPos = Vector3.zero;
                Vector3 target = new Vector3(0f, 1.4f, 13.5f);

                runner.LaunchWeaponBurst(
                    profile,
                    offHand => new Vector3(offHand ? -0.3f : 0.3f, 1.3f, 0.5f),
                    target,
                    () => target,
                    (_, __, pos) => { impacts++; lastImpactPos = pos; });

                Assert.Greater(runner.ActiveProjectileCount, 0, $"Projétil 3D de {profile.WeaponKind} deve estar ativo em voo.");

                // Avança a simulação determinística em passos de 0.05s até completar todo o voo e rajada
                for (int step = 0; step < 50; step++)
                    runner.Step(0.05f);

                Assert.AreEqual(expectedImpacts, impacts, $"Esperados {expectedImpacts} impacto(s) para {profile.WeaponKind}.");
                Assert.Less(Vector3.Distance(lastImpactPos, target), 0.1f);
                Assert.AreEqual(0, runner.ActiveProjectileCount);
                Assert.AreEqual(0, runner.ActiveCrimsonBeamCount, $"Arma {profile.WeaponKind} não deve gerar feixe carmesim exclusivo de Rifle 2M.");
            }
        }

        [Test]
        public void TwoHandedRifle_SpawnsCrimsonLightningBeam_HoldsOnImpact_AndCleansUp()
        {
            var host = new GameObject("TestTwoHandedRifleCrimsonBeamHost");
            _created.Add(host);
            var runner = WeaponBasicProjectileRunner.EnsureFor(host.transform);

            var rifleProfile = WeaponBasicAttackDynamics.ResolveForItem(ItemCatalog.Get("w2r_t3_rifle_pulso_pesado"));
            Assert.IsTrue(rifleProfile.UsesCrimsonLightningBeam);

            int impacts = 0;
            Vector3 target = new Vector3(0f, 1.4f, 12.0f);
            runner.LaunchWeaponBurst(
                rifleProfile,
                _ => new Vector3(0.25f, 1.35f, 0.6f),
                target,
                () => target,
                (_, __, ___) => impacts++);

            Assert.AreEqual(1, runner.ActiveProjectileCount);
            Assert.AreEqual(1, runner.ActiveCrimsonBeamCount, "Rifle de 2 mãos deve ativar o feixe de raios vermelho-carmesim.");

            // Avança até completar o voo do projétil (~0.25s) — feixe deve continuar crepitando durante o hold pós-impacto
            for (int step = 0; step < 6; step++)
                runner.Step(0.05f);
            Assert.AreEqual(1, impacts);
            Assert.AreEqual(0, runner.ActiveProjectileCount);
            Assert.AreEqual(1, runner.ActiveCrimsonBeamCount, "Feixe carmesim deve permanecer visível crepitando durante o hold pós-impacto.");

            // Avança além do hold (0.24s) — feixe deve limpar 100%
            for (int step = 0; step < 8; step++)
                runner.Step(0.05f);
            Assert.AreEqual(0, runner.ActiveCrimsonBeamCount, "Feixe carmesim deve encerrar e destruir objetos após o fade.");
        }
    }
}
