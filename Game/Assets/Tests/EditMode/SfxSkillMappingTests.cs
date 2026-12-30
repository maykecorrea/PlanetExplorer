using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Audio;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Audio;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Skill → som: as 268 skills do SkillSfxCatalog (SKILL_SFX_MAP.csv e novas) e todos os nomes que o SfxEventRouter
    /// monta (monstros, Boss, armas, status, herói) resolvem para um WAV que existe em Resources/Audio/SFX.
    /// </summary>
    public class SfxSkillMappingTests
    {
        private static bool RefExists(string reference) =>
            SfxRef.TrySplit(reference, out var f, out var n) && SfxLibrary.Exists(f, n);

        private static bool AnyExists(string[] refs)
        {
            foreach (var r in refs) if (RefExists(r)) return true;
            return false;
        }

        [Test]
        public void Catalog_HasAll184SkillsOfTheCsv()
        {
            Assert.AreEqual(268, SkillSfxCatalog.ExpectedCount);
            Assert.AreEqual(SkillSfxCatalog.ExpectedCount, SkillSfxCatalog.All.Count);
        }

        [Test]
        public void EveryCsvSkill_EveryReference_ResolvesToExistingClip()
        {
            var missing = new List<string>();
            foreach (var kv in SkillSfxCatalog.All)
                foreach (var r in kv.Value.AllRefs())
                    if (!RefExists(r)) missing.Add(kv.Key + " → " + r);
            Assert.IsEmpty(missing, "clipes faltando:\n" + string.Join("\n", missing));
        }

        [Test]
        public void EveryCsvSkill_HasImpactAndCastOrSupport()
        {
            var bad = new List<string>();
            foreach (var kv in SkillSfxCatalog.All)
            {
                string id = kv.Key;
                if (!AnyExists(SfxSkillResolver.ImpactRefs(id, SkillDeliveryType.Single))) bad.Add(id + " sem impacto");
                string cast = SfxSkillResolver.CastRef(id);
                bool support = kv.Value.Impact != null && kv.Value.Impact.StartsWith("skills/support_", StringComparison.Ordinal);
                if (cast == null && !support) bad.Add(id + " sem cast e não é suporte");
                if (cast != null && !RefExists(cast)) bad.Add(id + " cast " + cast);
                if (!AnyExists(SfxSkillResolver.FlightLoopRefs(id))) bad.Add(id + " sem loop de voo");
                if (!Enum.TryParse(kv.Value.Element, true, out ElementType _)) bad.Add(id + " elemento " + kv.Value.Element);
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test]
        public void UnknownSkill_FallsBackToExistingPhysicalClips_ForEveryDeliveryType()
        {
            foreach (SkillDeliveryType t in Enum.GetValues(typeof(SkillDeliveryType)))
                Assert.IsTrue(AnyExists(SfxSkillResolver.ImpactRefs("skill_que_nao_existe", t)), t.ToString());
            Assert.IsTrue(RefExists(SfxSkillResolver.CastRef("skill_que_nao_existe")));
            Assert.IsTrue(AnyExists(SfxSkillResolver.FlightLoopRefs("skill_que_nao_existe")));
        }

        [Test]
        public void StatusFromCsv_ApplyResolves_AndTicksEndsExist()
        {
            foreach (var kv in SkillSfxCatalog.All)
            {
                if (string.IsNullOrEmpty(kv.Value.StatusSfx)) continue;
                Assert.IsTrue(RefExists(kv.Value.StatusSfx), kv.Key + " " + kv.Value.StatusSfx);
            }
            foreach (StatusEffectType t in Enum.GetValues(typeof(StatusEffectType)))
            {
                string tick = SfxSkillResolver.StatusTickRef(t);
                if (tick != null) Assert.IsTrue(RefExists(tick), tick);
                Assert.IsTrue(RefExists(SfxSkillResolver.StatusEndRef(t, true)), "fim de " + t);
                Assert.IsTrue(RefExists(SfxSkillResolver.StatusEndRef(t, false)), "fim de " + t);
            }
            Assert.IsTrue(RefExists("status/immune"));
        }

        [Test]
        public void BossMoves_MonsterKeys_Weapons_Hero_AllResolve()
        {
            foreach (CrabBossMoveKind m in Enum.GetValues(typeof(CrabBossMoveKind)))
            {
                string r = SfxSkillResolver.BossMoveRef(m);
                if (r != null) Assert.IsTrue(RefExists(r), m.ToString());
            }
            foreach (var b in new[] { "crab_roar", "crab_step", "crab_hit", "crab_charge_impact", "crab_orb_spawn", "crab_orb_loop", "crab_orb_explode", "crab_idle_loop" })
                Assert.IsTrue(SfxLibrary.Exists("boss", b), b);

            foreach (var sp in new[] { "khardun_scout_weak", "khardun_scout_strong", "monster_colosso_pedra_general", "especie_sem_som" })
            {
                string k = SfxSkillResolver.MonsterKeyOrFallback(sp);
                foreach (var s in new[] { "_aggro", "_attack", "_swing", "_hurt", "_death", "_footstep" })
                    Assert.IsTrue(SfxLibrary.Exists("monsters", k + s), sp + " " + k + s);
                if (k == "colosso_pedra") Assert.IsTrue(SfxLibrary.Exists("monsters", "colosso_pedra_idle_loop"));
                else Assert.IsTrue(SfxLibrary.Exists("monsters", k + "_idle"), k + "_idle");
            }
            Assert.IsTrue(SfxLibrary.Exists("monsters", "respawn"));
            Assert.IsTrue(SfxLibrary.Exists("monsters", "bodyfall"));

            foreach (WeaponMotionStyle w in Enum.GetValues(typeof(WeaponMotionStyle)))
            {
                for (int step = 0; step < 3; step++)
                    Assert.IsTrue(SfxLibrary.Exists("weapons", SfxLibrary.WeaponSwingName(w, step)), w + " golpe " + (step + 1));
                Assert.IsTrue(SfxLibrary.Exists("weapons", SfxLibrary.WeaponKey(w) + "_hit"), w + "_hit");
            }
            Assert.IsTrue(SfxLibrary.Exists("weapons", "hit_stone"));

            foreach (var h in new[] { "dodge", "death", "respawn", "hurt_light", "hurt_heavy", "footstep_terra", "footstep_pedra", "footstep_metal" })
                Assert.IsTrue(SfxLibrary.Exists("hero", h), h);
            foreach (var w in new[] { "death_sting", "chest_open", "chest_super_open", "quick_save", "campfire_loop", "checkpoint_hum_loop",
                                      "amb_khardun_crater_loop", "amb_cavern_loop", "amb_mothership_loop" })
                Assert.IsTrue(SfxLibrary.Exists("world", w), w);
            foreach (var u in new[] { "hover", "tab", "error", "skill_ready", "inventory_open", "notification", "quest_complete" })
                Assert.IsTrue(SfxLibrary.Exists("ui", u), u);
            foreach (var s in new[] { "dash_kinetic", "ground_incoming", "telegraph_loop", "chain_jump", "channel_beam_loop", "channel_tick", "blink_in", "blink_out" })
                Assert.IsTrue(SfxLibrary.Exists("skills", s), s);
        }

        [Test]
        public void HeroHurt_Below15PercentIsLight()
        {
            Assert.AreEqual("hero/hurt_light", SfxSkillResolver.HeroHurtRef(14, 100));
            Assert.AreEqual("hero/hurt_heavy", SfxSkillResolver.HeroHurtRef(15, 100));
        }

        [Test]
        public void Toast_ClassifiedAsErrorQuestOrNotification()
        {
            Assert.AreEqual("error", SfxSkillResolver.ToastSfxName("MP insuficiente para Golpe!"));
            Assert.AreEqual("error", SfxSkillResolver.ToastSfxName("Sem alvo para Golpe."));
            Assert.AreEqual("quest_complete", SfxSkillResolver.ToastSfxName("Missão concluída: Cratera"));
            Assert.IsNull(SfxSkillResolver.ToastSfxName("Sobrecarga de Núcleo ativado."));
            Assert.AreEqual("notification", SfxSkillResolver.ToastSfxName("Batedor derrotado! +10 XP"));
        }

        [Test]
        public void Toast_FalsePositiveSubstrings_DoNotReturnError_AndGenuineErrorsStillDo()
        {
            const string blueprintUnlocked =
                "Blueprint decodificado! Projeto de Escudo Defletor Aether Mk.II desbloqueado permanentemente na Forja Espacial.";
            Assert.AreNotEqual("error", SfxSkillResolver.ToastSfxName(blueprintUnlocked));
            Assert.AreEqual("notification", SfxSkillResolver.ToastSfxName(blueprintUnlocked));

            const string unlockPathHint = "Ative na ordem para desbloquear o caminho: 1, 2, 3.";
            Assert.AreNotEqual("error", SfxSkillResolver.ToastSfxName(unlockPathHint));

            const string warpTutorialStep =
                "Etapa 2/5 concluída! Motor de Dobra / Núcleo Quântico: Combustível, Modos (Econômico/Equilibrado/Sobrecarga) e Upgrades.";
            Assert.AreNotEqual("error", SfxSkillResolver.ToastSfxName(warpTutorialStep));

            Assert.AreEqual("error", SfxSkillResolver.ToastSfxName("Caminho bloqueado."));
            Assert.AreEqual("error", SfxSkillResolver.ToastSfxName("Habilidade em recarga."));
            Assert.AreEqual("error", SfxSkillResolver.ToastSfxName("Falha na decodificação do Blueprint."));
            Assert.AreEqual("error", SfxSkillResolver.ToastSfxName("MP insuficiente"));
        }

        [Test]
        public void MysticAudioCatalog_AllGeneralKeys_ContainsUiDecodeSuccess()
        {
            CollectionAssert.Contains(MysticAudioCatalog.AllGeneralKeys, "ui_decode_success");
        }
    }
}
