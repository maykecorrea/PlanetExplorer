using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>Revisão Maestro rodada 2: tribunal, nomes, ID do Cristal da Gênese, amuleto, nuvem ácida, combate real, nado, arena.</summary>
    public class VaelMoraRound2Tests
    {
        [Test]
        public void Tribunal_HasFiveRounds_AndCena4TextSaysFive()
        {
            Assert.AreEqual(5, new SerpentTribunal().Rounds.Count);
            var abertura = VaelMoraDialogueCatalog.AllLines().First(x => x.Key == "vaelmora.cena4.01");
            StringAssert.Contains("Olhem só o que se arrastou até a minha pedra", abertura.TextPt);
            var tribunal = VaelMoraDialogueCatalog.AllLines().First(x => x.Key == "vaelmora.cena4.03");
            StringAssert.Contains("Vael-Mora", tribunal.TextPt);
            StringAssert.Contains("Vael-Mora", tribunal.TextEn);
            Assert.IsFalse(VaelMoraDialogueCatalog.AllLines().Any(x => (x.TextPt + x.TextEn).Contains("Três rodadas") || (x.TextPt + x.TextEn).Contains("Three rounds")));
        }

        [Test]
        public void Naming_AureliaEverywhere_NoAngelicaInAnyText()
        {
            foreach (var l in VaelMoraDialogueCatalog.AllLines())
            {
                Assert.IsFalse((l.Speaker + l.TextPt + l.TextEn + l.DirectionPt).IndexOf("Angel", StringComparison.OrdinalIgnoreCase) >= 0, l.Key);
            }
            foreach (var kv in VaelMoraDialogueCatalog.Ui) Assert.IsFalse((kv.Value.pt + kv.Value.en).IndexOf("Angel", StringComparison.OrdinalIgnoreCase) >= 0, kv.Key);
            var slot = VaelMoraAssetSlots.All.First(s => s.Id == "party_aurelia_solis");
            StringAssert.Contains("DEDICADO", slot.ExpectedPt);
        }

        [Test]
        public void GenesisCrystalId_MatchesBossGeneseRelicId()
        {
            // feat/boss-genese fba4f4b5: GenesisRootsSkill.RelicItemId = "relic_cristal_genese_viva"
            Assert.AreEqual("relic_cristal_genese_viva", VaelMoraIds.CristalDaGeneseVivaItemId);
        }

        [Test]
        public void AcidCloud_NoDamageWithImmunity_DamageWithout()
        {
            Assert.AreEqual(0f, AcidCloudRules.DamagePerSecondFor(true));
            Assert.Greater(AcidCloudRules.DamagePerSecondFor(false), 0f);
            Assert.AreEqual(0f, VaelMoraCombatRules.HazardDamage(AcidCloudRules.DamagePerSecondFor(true), 1341f));
            var p = new VaelMoraProgress();
            p.ResolveGuardian(VaelMoraGuardian.SerpenteTresCabecas, GuardianOutcome.ConvencidoEmPaz);
            Assert.IsTrue(p.HasAcidImmunity);
            Assert.AreEqual(0f, AcidCloudRules.DamagePerSecondFor(p.HasAcidImmunity));
        }

        [Test]
        public void Amulet_IsNecklaceEquipment_EffectsOnlyWhenEquipped()
        {
            var def = ItemCatalog.Get(VaelMoraIds.AmuletoCorrenteAbissalItemId);
            Assert.IsNotNull(def);
            Assert.AreEqual(ItemCategory.Equipment, def.Category);
            Assert.AreEqual(EquipmentSlot.Necklace, def.EquipSlot);
            Assert.IsFalse(AbyssAmuletRules.IsEquipped(null));
            Assert.IsTrue(AbyssAmuletRules.IsEquipped(VaelMoraIds.AmuletoCorrenteAbissalItemId));
            Assert.AreEqual(1.15f, AbyssAmuletRules.SwimSpeedMultiplier(true), 1e-4f);
            Assert.AreEqual(1f, AbyssAmuletRules.SwimSpeedMultiplier(false), 1e-4f);
            Assert.AreEqual(TimeShiftManagerLogic.DefaultCooldown * 0.9f, AbyssAmuletRules.RingCooldownSeconds(TimeShiftManagerLogic.DefaultCooldown, true), 1e-4f);
            Assert.IsTrue(AbyssAmuletRules.ShouldAutoEquip(""));
            Assert.IsFalse(AbyssAmuletRules.ShouldAutoEquip("colar_qualquer"));
        }

        [Test]
        public void Amulet_EquipThroughRealEquipmentManager_AndSwimIsFaster()
        {
            var hero = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(18);
            var inv = new InventorySystem();
            inv.AddItem(VaelMoraIds.AmuletoCorrenteAbissalItemId, 1);
            Assert.IsTrue(EquipmentManager.EquipItem(hero, VaelMoraIds.AmuletoCorrenteAbissalItemId, inv, out var reason), reason);
            Assert.AreEqual(VaelMoraIds.AmuletoCorrenteAbissalItemId, hero.EquippedNecklaceId);
            bool eq = AbyssAmuletRules.IsEquipped(hero.EquippedNecklaceId);

            float TopSpeed(float mult)
            {
                var s = new Aquatic2DLocomotion { SpeedMultiplier = mult };
                for (int i = 0; i < 240; i++) s.Tick(1f / 60f, 1f, 0f, false, 0f, 0f);
                return s.Speed;
            }
            float baseline = TopSpeed(1f), withAmulet = TopSpeed(AbyssAmuletRules.SwimSpeedMultiplier(eq));
            Assert.AreEqual(baseline * 1.15f, withAmulet, baseline * 0.03f);
            var t = new TimeShiftManagerLogic();
            t.CooldownSeconds = AbyssAmuletRules.RingCooldownSeconds(TimeShiftManagerLogic.DefaultCooldown, eq);
            Assert.Less(t.CooldownSeconds, TimeShiftManagerLogic.DefaultCooldown);
        }

        [Test]
        public void Combat_UsesRealBalanceFormula()
        {
            var h = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(22);
            var mob = VaelMoraMobCatalog.Get(VaelMoraMobKind.SlimeDivisorMeduso);
            var u = VaelMoraCombatRules.MobUnit(mob);
            Assert.AreEqual(mob.Level, u.Level);
            int ours = VaelMoraCombatRules.HeroHit(h.Level, h.EffectiveAtk, u.Level, u.EffectiveDef, 1f, false);
            int real = CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(h.Level, u.Level, h.EffectiveAtk, u.EffectiveDef, false, 1f, 1f);
            Assert.AreEqual(real, ours);
            Assert.Greater(VaelMoraCombatRules.HeroHit(h.Level, h.EffectiveAtk, u.Level, u.EffectiveDef, VaelMoraCombatRules.HeavyPower, false), ours);
            Assert.AreEqual(CombatEarlyGameBalanceSystem.ComputeBalancedEarlyHitDamage(u.Level, h.Level, u.EffectiveAtk, h.EffectiveDef, false, 1f, 1f),
                VaelMoraCombatRules.MobHit(u.Level, u.EffectiveAtk, h.Level, h.EffectiveDef));
            // tanques/elite têm mais vida que o comum; todos dentro da faixa tática (+150% HP base × 3.0x HP / +50% DEF → ≤ 255 golpes leves)
            foreach (var d in VaelMoraMobCatalog.All)
            {
                var mu = VaelMoraCombatRules.MobUnit(d);
                int hit = VaelMoraCombatRules.HeroHit(h.Level, h.EffectiveAtk, mu.Level, mu.EffectiveDef, 1f, false);
                Assert.LessOrEqual(Mathf.CeilToInt(VaelMoraCombatRules.MobMaxHp(d) / (float)hit), 255, d.Kind.ToString());
            }
            Assert.Greater(VaelMoraCombatRules.MobMaxHp(VaelMoraMobCatalog.Get(VaelMoraMobKind.SentinelaEliteDeAnu)), VaelMoraCombatRules.MobMaxHp(VaelMoraMobCatalog.Get(VaelMoraMobKind.SlimeAcidoComum)));
            Assert.IsTrue(VaelMoraCombatRules.IsHeavySkill(1.6f));
            Assert.IsFalse(VaelMoraCombatRules.IsHeavySkill(1.0f));
        }

        [Test]
        public void SwimCycle_ArmsOppositePhase_LegsKick_BodyHorizontalWhenMoving()
        {
            var l0 = SwimStrokeCycle.ArmDirection(0f, -1, 1f); var r0 = SwimStrokeCycle.ArmDirection(0f, +1, 1f);
            Assert.Greater(l0.Y, 0.8f);  // braço esquerdo estendido acima da cabeça
            Assert.Less(r0.Y, -0.5f);    // direito no fim da puxada (quadril)
            var l25 = SwimStrokeCycle.ArmDirection(0.25f, -1, 1f);
            Assert.Greater(l25.Z, 0.8f); // puxada por baixo do peito
            var l75 = SwimStrokeCycle.ArmDirection(0.75f, -1, 1f);
            Assert.Less(l75.Z, 0f); Assert.Less(l75.X, -0.3f); // recuperação por fora/atrás
            var legL = SwimStrokeCycle.LegDirection(0.125f, -1, 1f); var legR = SwimStrokeCycle.LegDirection(0.125f, +1, 1f);
            Assert.Less(legL.Y, -0.9f);
            Assert.Less(legL.Z * legR.Z, 0f); // pernas alternadas
            Assert.Greater(SwimStrokeCycle.BodyPitchDegrees(Aquatic2DParams.MaxSpeed, 0f, Aquatic2DParams.MaxSpeed), 80f);
            Assert.Less(SwimStrokeCycle.BodyPitchDegrees(0f, 0f, Aquatic2DParams.MaxSpeed), 15f);
            Assert.Less(SwimStrokeCycle.BodyPitchDegrees(0f, Aquatic2DParams.MaxSpeed, Aquatic2DParams.MaxSpeed), 20f); // subindo: cabeça para cima
            Assert.Greater(SwimStrokeCycle.CyclesPerSecond(1f), SwimStrokeCycle.CyclesPerSecond(0f));
        }

        private static CrystalGuardianFight Fight(Action<VaelMoraProgress> setup)
        {
            var p = new VaelMoraProgress(); setup?.Invoke(p);
            var f = new CrystalGuardianFight(p.BuildCrystalGuardianModifiers()); f.Begin(); return f;
        }

        [Test]
        public void CrystalGuardian_ShieldBreaksOnHeavyHits_ThenTakesDamage_AndReforms()
        {
            var f = Fight(null);
            Assert.IsTrue(f.ShieldUp);
            Assert.AreEqual(0, f.ApplyHit(60, false));
            Assert.AreEqual(f.MaxHp, f.Hp);
            for (int i = 0; i < CrystalGuardianFight.HeavyHitsToBreakShield; i++) f.ApplyHit(100, true);
            Assert.IsFalse(f.ShieldUp);
            Assert.AreEqual(100, f.ApplyHit(100, false));
            var ev = new List<CrystalGuardianEvent>();
            bool reformed = false;
            for (int i = 0; i < 600 && !reformed; i++) { f.Tick(1f / 30f, ev); reformed = ev.Any(e => e.Kind == CrystalGuardianEventKind.ShieldReformed); }
            Assert.IsTrue(reformed); Assert.IsTrue(f.ShieldUp);
        }

        [Test]
        public void CrystalGuardian_AttacksRotateWithTelegraph_StageTwoAtHalf()
        {
            var f = Fight(null);
            var ev = new List<CrystalGuardianEvent>();
            var tele = new List<CrystalGuardianAttack>(); int lands = 0;
            for (int i = 0; i < 30 * 20; i++) { f.Tick(1f / 30f, ev); foreach (var e in ev) { if (e.Kind == CrystalGuardianEventKind.Telegraph) tele.Add(e.Attack); if (e.Kind == CrystalGuardianEventKind.AttackLands) lands++; } }
            Assert.GreaterOrEqual(tele.Count, 3);
            Assert.AreEqual(CrystalGuardianAttack.ChuvaDeCristais, tele[0]);
            Assert.AreEqual(CrystalGuardianAttack.FeixePrismatico, tele[1]);
            Assert.AreEqual(CrystalGuardianAttack.OndaDeChoque, tele[2]);
            Assert.GreaterOrEqual(lands, tele.Count - 1);
            for (int i = 0; i < 3; i++) f.ApplyHit(100, true);
            f.ApplyHit(f.MaxHp / 2 + 1, false);
            Assert.AreEqual(2, f.Stage);
            f.Tick(0.01f, ev);
            Assert.IsTrue(ev.Any(e => e.Kind == CrystalGuardianEventKind.StageTwo));
        }

        [Test]
        public void CrystalGuardian_Consequences_RootsHeal_AcidWave_RingCooldown()
        {
            var ev = new List<CrystalGuardianEvent>();
            var tree = Fight(p => p.ResolveGuardian(VaelMoraGuardian.GiganteArvore, GuardianOutcome.ConvencidoEmPaz));
            bool heal = false; for (int i = 0; i < 30 * 12; i++) { tree.Tick(1f / 30f, ev); heal |= ev.Any(e => e.Kind == CrystalGuardianEventKind.RootHealPulse && e.Value > 0f); }
            Assert.IsTrue(heal);
            var slime = Fight(p => p.ResolveGuardian(VaelMoraGuardian.SlimeCosmico, GuardianOutcome.ConvencidoEmPaz));
            bool acid = false; for (int i = 0; i < 30 * 30 && !acid; i++) { slime.Tick(1f / 30f, ev); acid = ev.Any(e => e.Kind == CrystalGuardianEventKind.AcidWaveDissolvesShield); }
            Assert.IsTrue(acid); Assert.IsFalse(slime.ShieldUp);
            var none = Fight(null);
            var serp = Fight(p => p.ResolveGuardian(VaelMoraGuardian.SerpenteTresCabecas, GuardianOutcome.ConvencidoEmPaz));
            Assert.Less(serp.RingCooldownSeconds, none.RingCooldownSeconds);
            serp.AmuletEquipped = true;
            Assert.AreEqual(CrystalGuardianFight.RingSlowBaseCooldown * VaelMoraProgress.RingCooldownMultiplierWithSerpentPeace * AbyssAmuletRules.RingCooldownFactor, serp.RingCooldownSeconds, 1e-3f);
            Assert.IsTrue(serp.TryRingSlow()); Assert.IsFalse(serp.TryRingSlow());
            Assert.Greater(serp.SlowRemaining, 0f);
            var combat = Fight(p => p.ResolveGuardian(VaelMoraGuardian.GiganteArvore, GuardianOutcome.VencidoEmCombate));
            CollectionAssert.Contains(combat.Mods.CombatDropItemIds, VaelMoraIds.NucleoCascaDeVidroItemId);
        }

        [Test]
        public void Arena_BeamRule_AndLayout()
        {
            var c = Vector3.zero; var dir = Vector3.back;
            Assert.IsTrue(VaelMoraSceneRuntimeController.InsideBeam(c, dir, new Vector3(0.5f, 0f, -10f), 1.4f, 34f));
            Assert.IsFalse(VaelMoraSceneRuntimeController.InsideBeam(c, dir, new Vector3(3f, 0f, -10f), 1.4f, 34f));
            Assert.IsFalse(VaelMoraSceneRuntimeController.InsideBeam(c, dir, new Vector3(0f, 0f, 10f), 1.4f, 34f));
            var go = new GameObject("VM_ArenaTest");
            try
            {
                var w = VaelMoraWorldBuilder.Build(go.transform);
                Assert.AreEqual(VaelMoraWorldBuilder.ArenaPillarCount, w.ArenaPillars.Count);
                Assert.AreEqual(3, w.ArenaRootCovers.Count);
                Assert.IsNotNull(w.CrystalGuardian); Assert.IsNotNull(w.CrystalGuardianShield);
                foreach (var p in w.ArenaPillars) Assert.IsNotNull(p.GetComponentInChildren<Collider>(true));
                Assert.IsNotNull(w.GuardianArenaRoot.Find("Arena_Portal"));
                Assert.IsNotNull(w.GuardianArenaRoot.Find("Arena_Dais"));
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        private static string WorldSignature()
        {
            var go = new GameObject("VM_Det");
            try
            {
                VaelMoraWorldBuilder.Build(go.transform);
                var sb = new System.Text.StringBuilder();
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    sb.Append(t.name).Append('|').Append(t.position.ToString("F3")).Append('|').Append(t.rotation.eulerAngles.ToString("F2")).Append('|').Append(t.localScale.ToString("F3")).Append('\n');
                return sb.ToString();
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void World_RebuildIsDeterministic_AndSceneFileIsNotRewritten()
        {
            Assert.AreEqual(WorldSignature(), WorldSignature());
            var scene = System.IO.Path.Combine(System.IO.Directory.GetParent(Application.dataPath).FullName, VaelMoraIds.ScenePath);
            Assert.IsTrue(System.IO.File.Exists(scene));
            StringAssert.Contains("AutoInitialize: 1", System.IO.File.ReadAllText(scene));
        }

        [Test]
        public void Gate_DefaultOffInPlayer_OnInEditor_FlagAndEnvEnable()
        {
            Assert.IsFalse(VaelMoraFeatureRules.Resolve(false, new[] { "game.exe", "-batchmode" }, null), "player normal: desligado");
            Assert.IsFalse(VaelMoraFeatureRules.Resolve(false, null, ""));
            Assert.IsFalse(VaelMoraFeatureRules.Resolve(false, new[] { "-vaelmora2" }, "0"));
            Assert.IsTrue(VaelMoraFeatureRules.Resolve(true, null, null), "editor: ligado");
            Assert.IsTrue(VaelMoraFeatureRules.Resolve(false, new[] { "game.exe", "-VaelMora" }, null), "flag de linha de comando");
            Assert.IsTrue(VaelMoraFeatureRules.Resolve(false, null, "1"), "variável de ambiente");
            try
            {
                VaelMoraFeature.SetOverrideForTests(null);
                Assert.IsTrue(VaelMoraFeature.Enabled, "editor/testes: ligado por padrão");
                VaelMoraFeature.SetOverrideForTests(false);
                Assert.IsFalse(VaelMoraFeature.Enabled);
                UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(@"\[VaelMora\]"));
                UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(@"\[VaelMora\]"));
                Assert.IsFalse(VaelMoraFeature.TryLaunch(), "desligado: não carrega a cena");
                var go = new GameObject("VM_Gate");
                try
                {
                    var c = go.AddComponent<VaelMoraSceneRuntimeController>(); c.AutoInitialize = false;
                    c.InitializeRuntime();
                    Assert.IsFalse(c.Initialized, "portão desligado: controlador não inicializa o mundo");
                }
                finally { UnityEngine.Object.DestroyImmediate(go); }
            }
            finally { VaelMoraFeature.SetOverrideForTests(null); }
        }

        [Test]
        public void Audio_EnsureListener_NoMissingComponentException_AndSingleListener()
        {
            foreach (var l in UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(l);
            var camGo = new GameObject("VM_AudioCam"); var cam = camGo.AddComponent<Camera>(); camGo.tag = "MainCamera";
            var mgrGo = new GameObject("VM_AudioMgrHost");
            try
            {
                // sem listener nenhum: câmera recebe um (antes: MissingComponentException em set_enabled)
                AudioListener l1 = null;
                Assert.DoesNotThrow(() => l1 = PlanetDiscover.Presentation.Audio.GameAudioManager.EnsureAudioListener(cam));
                Assert.IsNotNull(l1); Assert.AreSame(camGo, l1.gameObject);
                // sem câmera: cai no gerenciador, também sem exceção
                UnityEngine.Object.DestroyImmediate(camGo);
                foreach (var l in UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None)) UnityEngine.Object.DestroyImmediate(l);
                Assert.DoesNotThrow(() => PlanetDiscover.Presentation.Audio.GameAudioManager.EnsureAudioListener());
                int enabledCount = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Count(x => x.enabled);
                Assert.LessOrEqual(enabledCount, 1, "no máximo 1 AudioListener ativo");
            }
            finally
            {
                if (camGo != null) UnityEngine.Object.DestroyImmediate(camGo);
                UnityEngine.Object.DestroyImmediate(mgrGo);
            }
        }
    }
}
