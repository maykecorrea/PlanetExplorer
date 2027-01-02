using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode regression guards for Fase 1/2 Wave 1:
    /// unified 1x vs 2x BossEncounterCatalog invariants, alias resolution,
    /// harmonized boss levels, Fase 2 model/emissive asset presence,
    /// CombatLineOfSightAndDetour placeholder-prefix exemptions, and
    /// zero forbidden Unicode/emoji icons in BossEncounterTier.cs.
    /// Runs both in Unity EditMode and inside PureCoreEditMode.dll.
    /// </summary>
    public sealed class Fase12PrimitivesHitregAndBossTierTests
    {
        private const float FloatDelta = 0.0001f;

        private static readonly string[] ExpectedFase2ModelFiles =
        {
            "monster_f2_colosso_dourado.fbx",
            "monster_f2_general_carapaca.fbx",
            "monster_f2_guerreiro_arvore.fbx",
            "monster_f2_mago_arvore.fbx",
            "monster_f2_robo_sentinela.fbx",
            "monster_f2_soldado_serpente.fbx"
        };

        private static string ResolveGameAssetsRoot()
        {
            string[] seeds = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            for (int s = 0; s < seeds.Length; s++)
            {
                string dir = seeds[s];
                for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(Path.Combine(candidate, "Scripts")))
                        return candidate;
                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts")))
                        return direct;
                    dir = Directory.GetParent(dir)?.FullName;
                }
            }
            Assert.Fail($"Could not locate Game/Assets root from CWD='{Directory.GetCurrentDirectory()}' or BaseDirectory='{AppContext.BaseDirectory}'.");
            return string.Empty;
        }

        private static bool IsForbiddenIconCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true;
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true;
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                return true;
            return false;
        }

        [Test]
        public void BossEncounterCatalog_ContainsAllSixCanonicalBosses()
        {
            string[] expectedIds =
            {
                BossEncounterCatalog.IdDragao3Cabecas,
                BossEncounterCatalog.IdKharDunCrabBoss,
                BossEncounterCatalog.IdVaelMoraTree,
                BossEncounterCatalog.IdVaelMoraGlob,
                BossEncounterCatalog.IdVaelMoraSerpent,
                BossEncounterCatalog.IdVaelMoraVael
            };

            Assert.AreEqual(6, expectedIds.Length);
            Assert.IsNotNull(BossEncounterCatalog.All);
            Assert.GreaterOrEqual(BossEncounterCatalog.All.Count, 6);

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < BossEncounterCatalog.All.Count; i++)
            {
                BossEncounterProfile p = BossEncounterCatalog.All[i];
                Assert.IsNotNull(p);
                Assert.IsNotEmpty(p.CanonicalId);
                Assert.IsTrue(seen.Add(p.CanonicalId), $"Duplicate canonical boss id '{p.CanonicalId}'.");
                Assert.IsNotNull(p.Encounter1x);
                Assert.IsNotNull(p.Rematch2x);
                Assert.AreEqual(BossEncounterTier.Encounter1x, p.Encounter1x.Tier);
                Assert.AreEqual(BossEncounterTier.Rematch2x, p.Rematch2x.Tier);
            }

            for (int i = 0; i < expectedIds.Length; i++)
            {
                string id = expectedIds[i];
                Assert.IsTrue(BossEncounterCatalog.TryGet(id, out BossEncounterProfile profile), $"Missing canonical boss '{id}'.");
                Assert.IsNotNull(profile);
                Assert.AreEqual(id, profile.CanonicalId);
                Assert.AreSame(profile, BossEncounterCatalog.GetRequired(id));
            }
        }

        [Test]
        public void BossEncounterCatalog_ResolvesAliasesCaseInsensitively()
        {
            var cases = new[]
            {
                ("vm_boss_tree", BossEncounterCatalog.IdVaelMoraTree),
                ("VM_BOSS_TREE", BossEncounterCatalog.IdVaelMoraTree),
                ("boss_gigante_arvore", BossEncounterCatalog.IdVaelMoraTree),
                ("BOSS_GIGANTE_ARVORE", BossEncounterCatalog.IdVaelMoraTree),
                ("boss_arvore_ancestral", BossEncounterCatalog.IdVaelMoraTree),
                ("Boss_Arvore_Ancestral", BossEncounterCatalog.IdVaelMoraTree),
                ("vm_boss_glob", BossEncounterCatalog.IdVaelMoraGlob),
                ("boss_slime_cosmico", BossEncounterCatalog.IdVaelMoraGlob),
                ("BOSS_SLIME_COSMICO", BossEncounterCatalog.IdVaelMoraGlob),
                ("boss_rei_glob", BossEncounterCatalog.IdVaelMoraGlob),
                ("Boss_Rei_Glob", BossEncounterCatalog.IdVaelMoraGlob),
                ("vm_boss_serpent", BossEncounterCatalog.IdVaelMoraSerpent),
                ("boss_serpente_tres_cabecas", BossEncounterCatalog.IdVaelMoraSerpent),
                ("BOSS_SERPENTE_TRES_CABECAS", BossEncounterCatalog.IdVaelMoraSerpent),
                ("boss_serpente_cosmica", BossEncounterCatalog.IdVaelMoraSerpent),
                ("boss_colosso", BossEncounterCatalog.IdKharDunCrabBoss),
                ("BOSS_COLOSSO", BossEncounterCatalog.IdKharDunCrabBoss),
                ("vm_boss_vael", BossEncounterCatalog.IdVaelMoraVael),
                ("boss_guardiao_cristal", BossEncounterCatalog.IdVaelMoraVael),
                ("CRYSTAL_GUARDIAN", BossEncounterCatalog.IdVaelMoraVael)
            };

            for (int i = 0; i < cases.Length; i++)
            {
                string alias = cases[i].Item1;
                string expectedCanonical = cases[i].Item2;

                Assert.IsTrue(BossEncounterCatalog.TryGet(alias, out BossEncounterProfile resolved),
                    $"Alias '{alias}' failed to resolve.");
                Assert.IsNotNull(resolved);
                Assert.AreEqual(expectedCanonical, resolved.CanonicalId,
                    $"Alias '{alias}' mapped to '{resolved.CanonicalId}' instead of '{expectedCanonical}'.");
                Assert.AreEqual(expectedCanonical, BossEncounterCatalog.Canonicalize(alias),
                    $"Canonicalize('{alias}') drifted.");
            }

            Assert.IsFalse(BossEncounterCatalog.TryGet("nonexistent_boss_id", out _));
            Assert.IsFalse(BossEncounterCatalog.TryGet("", out _));
            Assert.IsFalse(BossEncounterCatalog.TryGet(null, out _));
        }

        [Test]
        public void BossEncounterCatalog_AllSixBosses_EnforceRematch2xHpAndExactTiers()
        {
            var expected = new[]
            {
                (BossEncounterCatalog.IdDragao3Cabecas, 4950, 9900, 7),
                (BossEncounterCatalog.IdKharDunCrabBoss, 10214, 20428, 15),
                (BossEncounterCatalog.IdVaelMoraTree, 39000, 78000, 20),
                (BossEncounterCatalog.IdVaelMoraGlob, 67500, 135000, 25),
                (BossEncounterCatalog.IdVaelMoraSerpent, 81000, 162000, 22),
                (BossEncounterCatalog.IdVaelMoraVael, 39000, 105000, 26)
            };

            for (int i = 0; i < expected.Length; i++)
            {
                string id = expected[i].Item1;
                int hp1x = expected[i].Item2;
                int hp2x = expected[i].Item3;
                int lv = expected[i].Item4;

                BossEncounterProfile profile = BossEncounterCatalog.GetRequired(id);
                BossTierStats s1 = BossEncounterCatalog.GetStats(id, BossEncounterTier.Encounter1x);
                BossTierStats s2 = BossEncounterCatalog.GetStats(id, BossEncounterTier.Rematch2x);

                Assert.AreSame(profile.Encounter1x, profile.ForTier(BossEncounterTier.Encounter1x));
                Assert.AreSame(profile.Rematch2x, profile.ForTier(BossEncounterTier.Rematch2x));
                Assert.AreEqual(hp1x, s1.MaxHp, $"Unexpected 1x MaxHp for '{id}'.");
                Assert.AreEqual(hp2x, s2.MaxHp, $"Unexpected 2x MaxHp for '{id}'.");
                Assert.Greater(s2.MaxHp, s1.MaxHp, $"Rematch2x.MaxHp must exceed Encounter1x.MaxHp for '{id}'.");
                Assert.AreEqual(lv, s1.Level, $"Unexpected 1x Level for '{id}'.");
                Assert.AreEqual(lv, s2.Level, $"Unexpected 2x Level for '{id}'.");
            }

            // Dragao 3 Cabecas exact tuning
            BossTierStats dragon1 = BossEncounterCatalog.GetStats(BossEncounterCatalog.IdDragao3Cabecas, BossEncounterTier.Encounter1x);
            BossTierStats dragon2 = BossEncounterCatalog.GetStats(BossEncounterCatalog.IdDragao3Cabecas, BossEncounterTier.Rematch2x);
            Assert.AreEqual(120, dragon1.MaxMp);
            Assert.AreEqual(180, dragon2.MaxMp);
            Assert.AreEqual(68, dragon1.Atk);
            Assert.AreEqual(92, dragon2.Atk);
            Assert.AreEqual(58, dragon1.Mag);
            Assert.AreEqual(78, dragon2.Mag);
            Assert.AreEqual(32, dragon1.Def);
            Assert.AreEqual(42, dragon2.Def);
            Assert.AreEqual(720, dragon1.Ward);
            Assert.AreEqual(1440, dragon2.Ward);
            Assert.AreEqual(1.35f, dragon2.DamageMultiplier, FloatDelta);
            Assert.AreEqual(3.65f, dragon1.VisualScaleMultiplier, FloatDelta);
            Assert.AreEqual(4.15f, dragon2.VisualScaleMultiplier, FloatDelta);

            // Khar-Dun Crab Boss Ward and damage
            BossTierStats crab1 = BossEncounterCatalog.GetStats(BossEncounterCatalog.IdKharDunCrabBoss, BossEncounterTier.Encounter1x);
            BossTierStats crab2 = BossEncounterCatalog.GetStats(BossEncounterCatalog.IdKharDunCrabBoss, BossEncounterTier.Rematch2x);
            Assert.AreEqual(1800, crab1.Ward);
            Assert.AreEqual(3600, crab2.Ward);
            Assert.AreEqual(1.35f, crab2.DamageMultiplier, FloatDelta);

            // Vael-Mora Tree uses rigged ancestral model path and 2x rematch adds/recovery
            BossEncounterProfile tree = BossEncounterCatalog.GetRequired(BossEncounterCatalog.IdVaelMoraTree);
            Assert.AreEqual("Models/VaelMora/Bosses/boss_arvore_ancestral", tree.ModelResourcePath);
            Assert.AreEqual(1.0f, tree.Encounter1x.VisualScaleMultiplier, FloatDelta);
            Assert.AreEqual(1.35f, tree.Rematch2x.VisualScaleMultiplier, FloatDelta);
            Assert.AreEqual(1.45f, tree.Rematch2x.DamageMultiplier, FloatDelta);
            Assert.AreEqual(1.54f, tree.Rematch2x.RecoverySpeedMultiplier, FloatDelta);
            Assert.AreEqual(2.0f, tree.Rematch2x.ExtraAddsMultiplier, FloatDelta);

            // Vael-Mora Glob separates 12x visual scale from 2x HP multiplier explicitly
            BossTierStats glob1 = BossEncounterCatalog.GetStats(BossEncounterCatalog.IdVaelMoraGlob, BossEncounterTier.Encounter1x);
            BossTierStats glob2 = BossEncounterCatalog.GetStats(BossEncounterCatalog.IdVaelMoraGlob, BossEncounterTier.Rematch2x);
            Assert.AreEqual(1.0f, glob1.VisualScaleMultiplier, FloatDelta);
            Assert.AreEqual(12.0f, glob2.VisualScaleMultiplier, FloatDelta);
            Assert.AreEqual(2.0f, (float)glob2.MaxHp / glob1.MaxHp, FloatDelta,
                "Glob Form 2 must be exactly 2x HP, never 12x HP.");
            Assert.AreEqual(1.8f, glob2.DamageMultiplier, FloatDelta);
            Assert.AreEqual(1.45f, glob2.RecoverySpeedMultiplier, FloatDelta);

            // Vael-Mora Serpent avoids runaway 10x HP jump
            BossTierStats serpent1 = BossEncounterCatalog.GetStats(BossEncounterCatalog.IdVaelMoraSerpent, BossEncounterTier.Encounter1x);
            BossTierStats serpent2 = BossEncounterCatalog.GetStats(BossEncounterCatalog.IdVaelMoraSerpent, BossEncounterTier.Rematch2x);
            Assert.AreEqual(2.0f, (float)serpent2.MaxHp / serpent1.MaxHp, FloatDelta);
            Assert.AreEqual(1.6f, serpent2.DamageMultiplier, FloatDelta);
            Assert.AreEqual(1.5f, serpent2.VisualScaleMultiplier, FloatDelta);
            Assert.AreEqual(2.0f, serpent2.RecoverySpeedMultiplier, FloatDelta);

            // Vael-Mora Vael / Crystal Guardian
            BossTierStats vael1 = BossEncounterCatalog.GetStats(BossEncounterCatalog.IdVaelMoraVael, BossEncounterTier.Encounter1x);
            BossTierStats vael2 = BossEncounterCatalog.GetStats(BossEncounterCatalog.IdVaelMoraVael, BossEncounterTier.Rematch2x);
            Assert.AreEqual(900, vael1.Ward);
            Assert.AreEqual(1800, vael2.Ward);
            Assert.AreEqual(1.35f, vael2.DamageMultiplier, FloatDelta);
            Assert.AreEqual(1.15f, vael2.VisualScaleMultiplier, FloatDelta);
        }

        [Test]
        public void BossEncounterCatalog_HarmonizesLevelsAcrossKharDunAndVaelMora()
        {
            Assert.AreEqual(15, BossEncounterCatalog.GetStats("boss_colosso", BossEncounterTier.Encounter1x).Level);
            Assert.AreEqual(20, BossEncounterCatalog.GetStats("vm_boss_tree", BossEncounterTier.Encounter1x).Level);
            Assert.AreEqual(22, BossEncounterCatalog.GetStats("boss_serpente_tres_cabecas", BossEncounterTier.Encounter1x).Level);
            Assert.AreEqual(25, BossEncounterCatalog.GetStats("boss_rei_glob", BossEncounterTier.Encounter1x).Level);
            Assert.AreEqual(26, BossEncounterCatalog.GetStats("boss_guardiao_cristal", BossEncounterTier.Encounter1x).Level);
        }

        [Test]
        public void Fase2Assets_EmissiveTextureAndAllSixModelsExistOnDisk()
        {
            string assetsRoot = ResolveGameAssetsRoot();

            string emissivePath = Path.Combine(assetsRoot, "Resources", "Textures", "Fase2", "monster_f2_robo_sentinela_emissive.png");
            string emissiveMetaPath = emissivePath + ".meta";
            Assert.IsTrue(File.Exists(emissivePath), $"Missing emissive texture: '{emissivePath}'.");
            Assert.Greater(new FileInfo(emissivePath).Length, 0L, "Emissive texture file must be non-empty.");
            Assert.IsTrue(File.Exists(emissiveMetaPath), $"Missing emissive meta file: '{emissiveMetaPath}'.");
            string metaText = File.ReadAllText(emissiveMetaPath);
            Assert.IsTrue(Regex.IsMatch(metaText, @"^guid:\s*[0-9a-f]{32}\s*$", RegexOptions.Multiline),
                "Emissive texture .meta must contain a valid lowercase 32-hex GUID.");

            string modelsDir = Path.Combine(assetsRoot, "Resources", "Models", "Fase2");
            Assert.IsTrue(Directory.Exists(modelsDir), $"Missing Fase2 models directory: '{modelsDir}'.");
            for (int i = 0; i < ExpectedFase2ModelFiles.Length; i++)
            {
                string fbxPath = Path.Combine(modelsDir, ExpectedFase2ModelFiles[i]);
                Assert.IsTrue(File.Exists(fbxPath), $"Missing Fase2 model FBX: '{fbxPath}'.");
                Assert.Greater(new FileInfo(fbxPath).Length, 0L, $"Empty Fase2 model FBX: '{fbxPath}'.");
            }
        }

        [Test]
        public void CombatLineOfSightAndDetour_IncludesPlaceholderAndColossusExemptions()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string losPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "CombatLineOfSightAndDetour.cs");
            Assert.IsTrue(File.Exists(losPath), $"Missing CombatLineOfSightAndDetour.cs at '{losPath}'.");

            string src = File.ReadAllText(losPath);
            Assert.IsTrue(src.Contains("\"PROC_\""), "CombatLineOfSightAndDetour.cs must exempt \"PROC_\".");
            Assert.IsTrue(src.Contains("\"Serpent_Colossus\""), "CombatLineOfSightAndDetour.cs must exempt \"Serpent_Colossus\".");
            Assert.IsTrue(src.Contains("\"PH_GuardiaoDoCristal\""), "CombatLineOfSightAndDetour.cs must exempt \"PH_GuardiaoDoCristal\".");
        }

        [Test]
        public void BossEncounterTierSource_ContainsZeroForbiddenUnicodeOrEmoji()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string sourcePath = Path.Combine(assetsRoot, "Scripts", "Core", "Combat", "BossEncounterTier.cs");
            Assert.IsTrue(File.Exists(sourcePath), $"Missing BossEncounterTier.cs at '{sourcePath}'.");

            string[] lines = File.ReadAllLines(sourcePath);
            var violations = new List<string>();
            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                for (int k = 0; k < line.Length; k++)
                {
                    int cp = char.IsHighSurrogate(line, k) && k + 1 < line.Length && char.IsLowSurrogate(line, k + 1)
                        ? char.ConvertToUtf32(line, k++)
                        : line[k];
                    if (IsForbiddenIconCodePoint(cp))
                        violations.Add($"BossEncounterTier.cs:{lineIdx + 1} U+{cp:X4}");
                }
            }

            Assert.AreEqual(0, violations.Count,
                "Forbidden Unicode/emoji glyphs found in BossEncounterTier.cs: " + string.Join(", ", violations));
        }
    }
}
