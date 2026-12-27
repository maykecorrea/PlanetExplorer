using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// M2 — cada tipo de arma (WeaponKind + subtipo) tem ≥3 ataques básicos visualmente distintos, por gênero (M/F),
    /// o passo visual cicla mesmo quando o combo de dano tem 1 golpe só, e todas as 22 Classes Arcanas possuem
    /// 0 repetições intra-classe de animações de skill com variantes M ≠ F distintas.
    /// </summary>
    public class WeaponThreeComboAndClassZeroRepeatTests
    {
        private static readonly string[] ForbiddenTokens = { "blessing", "kneel", "pray", "sitting", "dying", "death", "ataquecriticalandaumacasapratras" };

        [Test]
        public void EveryWeaponCategory_HasThreeDistinctBasicClips_ForBothGenders()
        {
            var problems = new List<string>();
            foreach (var cat in WeaponMotionStyleCatalog.AllComboCategories)
            {
                foreach (bool female in new[] { false, true })
                {
                    var clips = WeaponMotionStyleCatalog.GetWeaponComboClips(cat, female);
                    var set = new HashSet<string>();
                    foreach (var c in clips)
                    {
                        if (string.IsNullOrWhiteSpace(c)) { problems.Add(cat + (female ? "/F" : "/M") + ": clip vazio"); continue; }
                        set.Add(c);
                        string low = c.ToLowerInvariant();
                        foreach (var bad in ForbiddenTokens)
                            if (low.Contains(bad)) problems.Add(cat + (female ? "/F" : "/M") + ": clip proibido " + c);
                    }
                    if (set.Count < AttackTimingRules.MinVisualComboVariants)
                        problems.Add(cat + (female ? "/F" : "/M") + ": só " + set.Count + " clips distintos");
                }
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void Subtypes_PistolVsDualPistols_And_ShieldVsTowerShield_AreDifferentSets()
        {
            CollectionAssert.AreNotEquivalent(
                WeaponMotionStyleCatalog.GetWeaponComboClips(WeaponMotionStyleCatalog.WeaponComboCategory.Pistol1H, false),
                WeaponMotionStyleCatalog.GetWeaponComboClips(WeaponMotionStyleCatalog.WeaponComboCategory.DualPistols, false));
            CollectionAssert.AreNotEquivalent(
                WeaponMotionStyleCatalog.GetWeaponComboClips(WeaponMotionStyleCatalog.WeaponComboCategory.Shield1H, false),
                WeaponMotionStyleCatalog.GetWeaponComboClips(WeaponMotionStyleCatalog.WeaponComboCategory.TowerShield, false));
            Assert.AreEqual(WeaponMotionStyleCatalog.WeaponComboCategory.Greatsword, WeaponMotionStyleCatalog.CategoryFor(WeaponKind.Sword, true));
            Assert.AreEqual(WeaponMotionStyleCatalog.WeaponComboCategory.TowerShield, WeaponMotionStyleCatalog.CategoryFor(WeaponKind.Shield, true));
            Assert.AreEqual(WeaponMotionStyleCatalog.WeaponComboCategory.Pistol1H, WeaponMotionStyleCatalog.CategoryFor(WeaponKind.DualPistols, false, GunFamily.Pistol));
        }

        [Test]
        public void GunFamilies_HaveFourDistinctFireClips_AndCycle()
        {
            foreach (var fam in new[] { GunFamily.Rifle, GunFamily.Pistol, GunFamily.DualPistol, GunFamily.Bow })
            {
                foreach (bool female in new[] { false, true })
                {
                    var clips = GunAnimationRules.GetFireComboClips(fam, female);
                    Assert.AreEqual(4, clips.Count, fam + (female ? "/F" : "/M") + " deve ter 4 tiros encadeados estilo Jhin");
                    var set = new HashSet<string>();
                    for (int v = 0; v < 4; v++) set.Add(GunAnimationRules.ResolveFireComboClip(fam, v, female));
                    Assert.AreEqual(4, set.Count, fam + (female ? "/F" : "/M"));
                    Assert.AreEqual(GunAnimationRules.ResolveFireComboClip(fam, 0, female), GunAnimationRules.ResolveFireComboClip(fam, 4, female));
                }
            }
            Assert.IsNull(GunAnimationRules.ResolveFireComboClip(GunFamily.None, 0, false));
        }

        [Test]
        public void DeletedIdleParadoMasculino_NotReferenced_AndEveryWeaponHasUniqueStandingIdle()
        {
            Assert.AreNotEqual("Idle_Parado_Masculino", CharacterIdlePersonalityCatalog.IdleParadoMasculino);
            var gunIdles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var fam in new[] { GunFamily.Pistol, GunFamily.DualPistol, GunFamily.Rifle, GunFamily.Bow })
            {
                string idle = GunAnimationRules.RelaxedIdleClip(fam);
                Assert.IsFalse(string.IsNullOrWhiteSpace(idle), fam + " sem idle parado");
                Assert.AreNotEqual("Idle_Parado_Masculino", idle);
                Assert.IsTrue(gunIdles.Add(idle), fam + " repete idle parado de outra família: " + idle);
            }
            foreach (WeaponMotionStyle st in Enum.GetValues(typeof(WeaponMotionStyle)))
            {
                var p = WeaponMotionStyleCatalog.GetPreset(st);
                Assert.IsNotNull(p, st.ToString());
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.RelaxedIdleClip), st + " sem RelaxedIdleClip");
                Assert.AreNotEqual("Idle_Parado_Masculino", p.RelaxedIdleClip, st + " ainda referencia Idle_Parado_Masculino");
            }
        }

        [Test]
        public void SingleHitWeapons_StillCycleFourVisualSteps()
        {
            // Passo de dano pode ser 0 (ComboLength 1) — o passo visual precisa andar 0→1→2→3→0 e voltar a 0 após pausa.
            int s = -1;
            var seq = new List<int>();
            for (int i = 0; i < 5; i++) { s = AttackTimingRules.NextVisualComboStep(s, 0.8f, 1.0f); seq.Add(s); }
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 0 }, seq);
            Assert.AreEqual(0, AttackTimingRules.NextVisualComboStep(1, 5f, 1.0f));
        }

        [Test]
        public void All22ArcanaClasses_ZeroIntraClassSkillAnimRepeats_AndDistinctMaleFemaleClips()
        {
            AetherChroniclesCatalog.EnsureInitialized();
            var problems = new List<string>();
            foreach (var cls in AetherChroniclesCatalog.AllClasses)
            {
                var seenM = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var seenF = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var sk in cls.ActiveSkills)
                {
                    var specM = ArcanaClassAnimationProfileCatalog.ResolveSpellAnimation(sk.Id, cls.Id, false);
                    var specF = ArcanaClassAnimationProfileCatalog.ResolveSpellAnimation(sk.Id, cls.Id, true);
                    if (specM == null || string.IsNullOrWhiteSpace(specM.ClipName) || !specM.Timing.IsValidThreePhase)
                        problems.Add(cls.Id + "/" + sk.Id + "/M invalid");
                    if (specF == null || string.IsNullOrWhiteSpace(specF.ClipName) || !specF.Timing.IsValidThreePhase)
                        problems.Add(cls.Id + "/" + sk.Id + "/F invalid");
                    if (specM != null && specF != null && string.Equals(specM.ClipName, specF.ClipName, StringComparison.OrdinalIgnoreCase))
                        problems.Add(cls.Id + "/" + sk.Id + " identical M/F: " + specM.ClipName);
                    if (specM != null && !seenM.Add(specM.ClipName))
                        problems.Add(cls.Id + "/" + sk.Id + " duplicate M: " + specM.ClipName);
                    if (specF != null && !seenF.Add(specF.ClipName))
                        problems.Add(cls.Id + "/" + sk.Id + " duplicate F: " + specF.ClipName);
                }

                var prof = ArcanaClassAnimationProfileCatalog.GetProfile(cls.Id);
                for (int st = 0; st < 3; st++)
                {
                    string mc = prof.GetComboStep(st, false).ClipName;
                    string fc = prof.GetComboStep(st, true).ClipName;
                    if (string.Equals(mc, fc, StringComparison.OrdinalIgnoreCase))
                        problems.Add(cls.Id + "/combo#" + st + " identical M/F: " + mc);
                }
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }
    }
}
