using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Audio;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode regression suite (zero UnityEngine/UnityEditor references)
    /// verifying all Task 1 3D, portrait, audio, catalog, and UI-hook deliverables:
    /// 1) 5 ArchonBase void_* conquest unit FBXs.
    /// 2) 18 new Phase 3-6 FBXs + existing boss_escudo_fornalha_kargos.fbx + 3 folder metas
    ///    + BossUniqueItemRules ResourceModelPath updates.
    /// 3) 20/20 Bestiary species FBXs (15 new under Models/Monsters/ + 5 existing phase-folder FBXs).
    /// 4) 3 new Bestiary PNG portraits + 5 existing Portraits/ boss portraits + CharacterPortraitCatalog aliases.
    /// 5) Audio/BGM/bgm_glacial.ogg + 5 gem SFX under Audio/SFX/mystic_general/ + MysticAudioCatalog.AllGeneralKeys.
    /// 6) Gem-socket UI callers wired to GameAudioManager.PlaySfxResourceGlobal.
    /// </summary>
    public sealed class Task1AssetsAndAudioCompletionTests
    {
        private const long MinVoidModelBytes = 500L * 1024L;
        private const long MinPhaseModelBytes = 100L * 1024L;
        private const long MinBestiaryModelBytes = 400L * 1024L;
        private const long MinPortraitBytes = 16L * 1024L;
        private const long MinBgmBytes = 100L * 1024L;
        private const long MinSfxBytes = 4L * 1024L;

        private static readonly byte[] FbxBinarySignature =
        {
            (byte)'K', (byte)'a', (byte)'y', (byte)'d', (byte)'a', (byte)'r', (byte)'a', (byte)' ',
            (byte)'F', (byte)'B', (byte)'X', (byte)' ', (byte)'B', (byte)'i', (byte)'n', (byte)'a',
            (byte)'r', (byte)'y', (byte)' ', (byte)' ', 0x00, 0x1A, 0x00
        };

        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        private static readonly byte[] JpegSignature = { 0xFF, 0xD8, 0xFF };
        private static readonly byte[] OggSignature = { (byte)'O', (byte)'g', (byte)'g', (byte)'S' };

        private static readonly Regex MetaGuidRx = new Regex(
            @"(?m)^guid:\s*([0-9a-f]{32})\s*$",
            RegexOptions.Compiled);

        private static readonly string[] VoidUnitFbxPaths =
        {
            "Models/ArchonBase/Units/void_saqueador.fbx",
            "Models/ArchonBase/Units/void_espectro.fbx",
            "Models/ArchonBase/Units/void_tecela.fbx",
            "Models/ArchonBase/Units/void_arcanista.fbx",
            "Models/ArchonBase/Units/void_holografico.fbx"
        };

        private static readonly string[] Phase3To6NewFbxPaths =
        {
            "Models/NoZero/Bosses/miniboss_nozero_abyssal_paladin.fbx",
            "Models/MiragemDeVidro/Monsters/monster_miragem_void_beetle.fbx",
            "Models/MiragemDeVidro/Monsters/monster_miragem_photon_scorpion.fbx",
            "Models/MiragemDeVidro/Monsters/monster_miragem_abyssal_eye.fbx",
            "Models/SelvaVyr/Monsters/monster_vyr_carnivore_bloom.fbx",
            "Models/SelvaVyr/Monsters/monster_vyr_venom_stalker.fbx",
            "Models/SelvaVyr/Monsters/monster_vyr_crystal_wyvern.fbx",
            "Models/FerrumIX/NPCs/npc_ferrum_dante_ferros.fbx",
            "Models/FerrumIX/Crystals/cristal_destino_03.fbx",
            "Models/NoZero/NPCs/npc_nozero_rhea_voss.fbx",
            "Models/NoZero/Props/altar_nozero_crystal_04.fbx",
            "Models/MiragemDeVidro/NPCs/npc_miragem_lucien_vey.fbx",
            "Models/MiragemDeVidro/Puzzle/altar_miragem_future_crystal.fbx",
            "Models/SelvaVyr/NPCs/npc_vyr_nyra_astria.fbx",
            "Models/SelvaVyr/Props/prop_vyr_life_crystal_altar.fbx",
            "Models/Equipment/boss_diadema_prisma_nozero.fbx",
            "Models/Equipment/boss_coroa_oraculo_miragem.fbx",
            "Models/Equipment/boss_manoplas_soberana_vyr.fbx"
        };

        private const string ExistingKargosShieldFbxPath = "Models/Weapons/boss_escudo_fornalha_kargos.fbx";

        private static readonly string[] Phase3To6NewFolderMetaPaths =
        {
            "Models/FerrumIX/Crystals.meta",
            "Models/MiragemDeVidro/Monsters.meta",
            "Models/SelvaVyr/Monsters.meta"
        };

        private static readonly string[] BestiaryNewMonsterFbxPaths =
        {
            "Models/Monsters/slime_sprout.fbx",
            "Models/Monsters/tide_weaver.fbx",
            "Models/Monsters/vaelmora_glass_hydra.fbx",
            "Models/Monsters/nozero_prism_architect.fbx",
            "Models/Monsters/magma_stalker.fbx",
            "Models/Monsters/pyros_ember_seraph.fbx",
            "Models/Monsters/mirage_oracle_sphinx.fbx",
            "Models/Monsters/rift_corsair_raider.fbx",
            "Models/Monsters/rift_chrono_golem.fbx",
            "Models/Monsters/rift_void_dreadnought.fbx",
            "Models/Monsters/eclipse_twin_seraph.fbx",
            "Models/Monsters/eclipse_umbral_warden.fbx",
            "Models/Monsters/anu_omega_sentinel.fbx",
            "Models/Monsters/anu_twilight_herald.fbx",
            "Models/Monsters/malakor_sovereign_eclipse.fbx"
        };

        private static readonly string[] BestiaryPhaseFolderFbxPaths =
        {
            "Models/FerrumIX/Monsters/monster_ferrum_smog_drone.fbx",
            "Models/FerrumIX/Monsters/monster_ferrum_rail_trooper.fbx",
            "Models/NoZero/Monsters/monster_nozero_crystal_crab.fbx",
            "Models/NoZero/Monsters/monster_nozero_loop_wraith.fbx",
            "Models/SelvaVyr/Bosses/boss_vyr_bio_sovereign.fbx"
        };

        private static readonly string[] NewBestiaryPortraitPaths =
        {
            "Textures/UI/Bestiary/khardun_lava_wolf.png",
            "Textures/UI/Bestiary/soldado_lanceiro.png",
            "Textures/UI/Bestiary/soldado_mago.png"
        };

        private static readonly string[] ExistingBossPortraitPaths =
        {
            "Textures/UI/Portraits/portrait_boss_colosso_subterraneo.png",
            "Textures/UI/Portraits/portrait_boss_guardiao_cristal.jpg",
            "Textures/UI/Portraits/portrait_boss_gigante_arvore.jpg",
            "Textures/UI/Portraits/portrait_boss_serpente_cosmica.jpg",
            "Textures/UI/Portraits/portrait_boss_glob_king.jpg"
        };

        private const string GlacialBgmPath = "Audio/BGM/bgm_glacial.ogg";

        private static readonly string[] GemAudioKeys =
        {
            "ui_gem_socket",
            "ui_gem_unsocket",
            "ui_gem_destiny_socket",
            "ui_gem_fuse_success",
            "ui_gem_fuse_fail"
        };

        private static readonly string[] GuidScanResourceFolders =
        {
            "Models/ArchonBase",
            "Models/Monsters",
            "Models/FerrumIX",
            "Models/NoZero",
            "Models/MiragemDeVidro",
            "Models/SelvaVyr",
            "Models/Equipment",
            "Models/Weapons",
            "Textures/UI/Bestiary",
            "Textures/UI/Portraits",
            "Audio/BGM",
            "Audio/SFX/mystic_general"
        };

        private static string ResolveGameAssetsRoot()
        {
            string assemblyDir = null;
            try
            {
                string loc = typeof(Task1AssetsAndAudioCompletionTests).Assembly.Location;
                if (!string.IsNullOrEmpty(loc))
                    assemblyDir = Path.GetDirectoryName(loc);
            }
            catch
            {
                assemblyDir = null;
            }

            string[] startDirs =
            {
                Directory.GetCurrentDirectory(),
                AppDomain.CurrentDomain.BaseDirectory,
                assemblyDir
            };

            for (int s = 0; s < startDirs.Length; s++)
            {
                string dir = startDirs[s];
                for (int depth = 0; depth < 10 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(Path.Combine(candidate, "Scripts")))
                        return candidate;

                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts")))
                        return direct;

                    DirectoryInfo parent = Directory.GetParent(dir);
                    dir = parent != null ? parent.FullName : null;
                }
            }

            Assert.Fail("Could not locate Game/Assets directory from cwd, BaseDirectory, or assembly location.");
            return string.Empty;
        }

        private static string ResolveResourcePath(string resourcesRoot, string relativeForwardSlashes)
        {
            return Path.Combine(resourcesRoot, relativeForwardSlashes.Replace('/', Path.DirectorySeparatorChar));
        }

        private static string ReadAssetText(string assetsRoot, string relativeForwardSlashes)
        {
            string fullPath = Path.Combine(assetsRoot, relativeForwardSlashes.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(fullPath), "Expected asset file missing: " + fullPath);
            return File.ReadAllText(fullPath, Encoding.UTF8);
        }

        private static string ExtractValidLowercaseGuid(string metaPath)
        {
            Assert.IsTrue(File.Exists(metaPath), "Meta file missing: " + metaPath);
            string text = File.ReadAllText(metaPath, Encoding.UTF8);
            Match m = MetaGuidRx.Match(text);
            Assert.IsTrue(m.Success, "Meta file missing valid 32-hex lowercase guid: " + metaPath);
            return m.Groups[1].Value;
        }

        private static void AssertMagicBytes(string filePath, byte[] expectedSignature, string label)
        {
            Assert.IsTrue(File.Exists(filePath), label + " missing: " + filePath);
            long length = new FileInfo(filePath).Length;
            Assert.GreaterOrEqual(length, (long)expectedSignature.Length, label + " truncated: " + filePath);

            var header = new byte[expectedSignature.Length];
            using (FileStream fs = File.OpenRead(filePath))
            {
                int read = fs.Read(header, 0, header.Length);
                Assert.AreEqual(header.Length, read, label + " failed to read header: " + filePath);
            }

            for (int i = 0; i < expectedSignature.Length; i++)
            {
                Assert.AreEqual(expectedSignature[i], header[i],
                    label + " invalid header byte at index " + i + " for " + filePath);
            }
        }

        private static void ValidateFbxAsset(
            string resourcesRoot,
            string relPath,
            long minBytes,
            Dictionary<string, string> seenGuids,
            List<string> duplicateGuids)
        {
            string fullPath = ResolveResourcePath(resourcesRoot, relPath);
            Assert.IsTrue(File.Exists(fullPath), "FBX missing: " + relPath);

            long sizeBytes = new FileInfo(fullPath).Length;
            Assert.Greater(sizeBytes, minBytes,
                "FBX unexpectedly small: " + relPath + " (" + sizeBytes + " bytes)");

            AssertMagicBytes(fullPath, FbxBinarySignature, "Binary FBX " + relPath);

            string metaPath = fullPath + ".meta";
            string guid = ExtractValidLowercaseGuid(metaPath);
            TrackGuid(seenGuids, duplicateGuids, guid, relPath + ".meta");

            string metaText = File.ReadAllText(metaPath, Encoding.UTF8);
            Assert.IsTrue(Regex.IsMatch(metaText, @"(?m)^ModelImporter:\s*$"),
                "FBX meta missing ModelImporter header: " + relPath);
            Assert.IsTrue(Regex.IsMatch(metaText, @"(?m)^\s*bakeAxisConversion:\s*0\s*$"),
                "FBX meta must set bakeAxisConversion: 0 for " + relPath);
        }

        private static void TrackGuid(
            Dictionary<string, string> seenGuids,
            List<string> duplicateGuids,
            string guid,
            string label)
        {
            if (seenGuids.TryGetValue(guid, out string existing))
            {
                duplicateGuids.Add(guid + " (" + existing + " <-> " + label + ")");
            }
            else
            {
                seenGuids[guid] = label;
            }
        }

        private static string StripCSharpComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            int i = 0;
            int len = source.Length;

            while (i < len)
            {
                char ch = source[i];
                char next = i + 1 < len ? source[i + 1] : '\0';

                if (ch == '/' && next == '/')
                {
                    i += 2;
                    while (i < len && source[i] != '\n') i++;
                    continue;
                }

                if (ch == '/' && next == '*')
                {
                    i += 2;
                    while (i < len)
                    {
                        if (source[i] == '*' && i + 1 < len && source[i + 1] == '/')
                        {
                            i += 2;
                            break;
                        }

                        if (source[i] == '\n') sb.Append('\n');
                        i++;
                    }

                    continue;
                }

                if (ch == '"')
                {
                    bool isVerbatim = (i >= 1 && source[i - 1] == '@')
                        || (i >= 2 && ((source[i - 2] == '@' && source[i - 1] == '$')
                            || (source[i - 2] == '$' && source[i - 1] == '@')));
                    sb.Append(ch);
                    i++;
                    while (i < len)
                    {
                        if (isVerbatim)
                        {
                            if (source[i] == '"' && i + 1 < len && source[i + 1] == '"')
                            {
                                sb.Append("\"\"");
                                i += 2;
                                continue;
                            }

                            sb.Append(source[i]);
                            if (source[i] == '"') { i++; break; }
                            i++;
                        }
                        else
                        {
                            if (source[i] == '\\' && i + 1 < len)
                            {
                                sb.Append(source[i]);
                                sb.Append(source[i + 1]);
                                i += 2;
                                continue;
                            }

                            sb.Append(source[i]);
                            if (source[i] == '"') { i++; break; }
                            i++;
                        }
                    }

                    continue;
                }

                if (ch == '\'')
                {
                    sb.Append(ch);
                    i++;
                    while (i < len)
                    {
                        if (source[i] == '\\' && i + 1 < len)
                        {
                            sb.Append(source[i]);
                            sb.Append(source[i + 1]);
                            i += 2;
                            continue;
                        }

                        sb.Append(source[i]);
                        if (source[i] == '\'') { i++; break; }
                        i++;
                    }

                    continue;
                }

                sb.Append(ch);
                i++;
            }

            return sb.ToString();
        }

        // =====================================================================
        // 1) 5 ArchonBase void_* Conquest Unit FBXs
        // =====================================================================

        [Test]
        public void VoidConquestUnits_AllFiveFbxAndMetasExist_ValidBinaryAndUniqueGuids()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            Assert.AreEqual(5, VoidUnitFbxPaths.Length);

            var seenGuids = new Dictionary<string, string>(StringComparer.Ordinal);
            var duplicateGuids = new List<string>();

            for (int i = 0; i < VoidUnitFbxPaths.Length; i++)
            {
                ValidateFbxAsset(resourcesRoot, VoidUnitFbxPaths[i], MinVoidModelBytes, seenGuids, duplicateGuids);
            }

            Assert.IsEmpty(duplicateGuids, "Duplicate void_* GUIDs: " + string.Join("; ", duplicateGuids));
        }

        // =====================================================================
        // 2) 18 New Phase 3-6 FBXs + Existing Kargos Shield + 3 Folder Metas
        // =====================================================================

        [Test]
        public void Phase3To6Assets_AllEighteenNewFbxAndFolderMetasExist_ValidBinaryAndUniqueGuids()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            Assert.AreEqual(18, Phase3To6NewFbxPaths.Length);
            Assert.AreEqual(3, Phase3To6NewFolderMetaPaths.Length);

            var seenGuids = new Dictionary<string, string>(StringComparer.Ordinal);
            var duplicateGuids = new List<string>();

            for (int i = 0; i < Phase3To6NewFbxPaths.Length; i++)
            {
                ValidateFbxAsset(resourcesRoot, Phase3To6NewFbxPaths[i], MinPhaseModelBytes, seenGuids, duplicateGuids);
            }

            ValidateFbxAsset(resourcesRoot, ExistingKargosShieldFbxPath, MinPhaseModelBytes, seenGuids, duplicateGuids);

            for (int i = 0; i < Phase3To6NewFolderMetaPaths.Length; i++)
            {
                string relMeta = Phase3To6NewFolderMetaPaths[i];
                string fullMeta = ResolveResourcePath(resourcesRoot, relMeta);
                string guid = ExtractValidLowercaseGuid(fullMeta);
                TrackGuid(seenGuids, duplicateGuids, guid, relMeta);

                string metaText = File.ReadAllText(fullMeta, Encoding.UTF8);
                Assert.IsTrue(Regex.IsMatch(metaText, @"(?m)^folderAsset:\s*yes\s*$"),
                    "Folder meta must set folderAsset: yes for " + relMeta);
            }

            Assert.IsEmpty(duplicateGuids, "Duplicate Phase 3-6 GUIDs: " + string.Join("; ", duplicateGuids));
        }

        [Test]
        public void BossUniqueItemRules_FourBossEquipModels_AreRegisteredAndExistOnDisk()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            var itemsById = new Dictionary<string, ItemDefinition>(StringComparer.Ordinal);
            BossUniqueItemRules.RegisterCuratedBossUniqueItems(def =>
            {
                if (def != null && !string.IsNullOrEmpty(def.Id))
                {
                    itemsById[def.Id] = def;
                }
            });

            var expectedPaths = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { BossUniqueItemRules.EscudoFornalhaKargosId, "Models/Weapons/boss_escudo_fornalha_kargos" },
                { BossUniqueItemRules.DiademaPrismaNoZeroId, "Models/Equipment/boss_diadema_prisma_nozero" },
                { BossUniqueItemRules.CoroaOraculoMiragemId, "Models/Equipment/boss_coroa_oraculo_miragem" },
                { BossUniqueItemRules.ManoplasSoberanaVyrId, "Models/Equipment/boss_manoplas_soberana_vyr" }
            };

            foreach (KeyValuePair<string, string> pair in expectedPaths)
            {
                Assert.IsTrue(itemsById.TryGetValue(pair.Key, out ItemDefinition def),
                    "BossUniqueItemRules missing curated item: " + pair.Key);
                Assert.AreEqual(pair.Value, def.ResourceModelPath,
                    "Unexpected ResourceModelPath for " + pair.Key);

                string fbxRel = pair.Value + ".fbx";
                string fbxFull = ResolveResourcePath(resourcesRoot, fbxRel);
                Assert.IsTrue(File.Exists(fbxFull), "Boss equip FBX missing: " + fbxRel);
                Assert.Greater(new FileInfo(fbxFull).Length, MinPhaseModelBytes,
                    "Boss equip FBX unexpectedly small: " + fbxRel);
                ExtractValidLowercaseGuid(fbxFull + ".meta");
            }
        }

        // =====================================================================
        // 3) 20/20 Bestiary Species FBXs (15 New + 5 Existing Phase-Folder)
        // =====================================================================

        [Test]
        public void BestiaryTwentySpecies_FifteenNewMonstersAndFivePhaseFolderFbxExist_UniqueGuids()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            Assert.AreEqual(15, BestiaryNewMonsterFbxPaths.Length);
            Assert.AreEqual(5, BestiaryPhaseFolderFbxPaths.Length);

            var seenGuids = new Dictionary<string, string>(StringComparer.Ordinal);
            var duplicateGuids = new List<string>();

            for (int i = 0; i < BestiaryNewMonsterFbxPaths.Length; i++)
            {
                ValidateFbxAsset(resourcesRoot, BestiaryNewMonsterFbxPaths[i], MinBestiaryModelBytes, seenGuids, duplicateGuids);
            }

            for (int i = 0; i < BestiaryPhaseFolderFbxPaths.Length; i++)
            {
                ValidateFbxAsset(resourcesRoot, BestiaryPhaseFolderFbxPaths[i], MinBestiaryModelBytes, seenGuids, duplicateGuids);
            }

            Assert.AreEqual(20, seenGuids.Count, "Expected 20 distinct Bestiary FBX GUIDs.");
            Assert.IsEmpty(duplicateGuids, "Duplicate Bestiary GUIDs: " + string.Join("; ", duplicateGuids));
        }

        // =====================================================================
        // 4) 3 New Bestiary PNGs + 5 Existing Boss Portraits + Catalog Aliases
        // =====================================================================

        [Test]
        public void BestiaryPortraits_ThreeNewPngsAndFiveExistingPortraits_AndCatalogAliasesAreValid()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            Assert.AreEqual(3, NewBestiaryPortraitPaths.Length);
            Assert.AreEqual(5, ExistingBossPortraitPaths.Length);

            var seenGuids = new Dictionary<string, string>(StringComparer.Ordinal);
            var duplicateGuids = new List<string>();

            for (int i = 0; i < NewBestiaryPortraitPaths.Length; i++)
            {
                string rel = NewBestiaryPortraitPaths[i];
                string full = ResolveResourcePath(resourcesRoot, rel);
                AssertMagicBytes(full, PngSignature, "Bestiary PNG " + rel);
                Assert.Greater(new FileInfo(full).Length, MinPortraitBytes,
                    "Bestiary PNG unexpectedly small: " + rel);

                string metaPath = full + ".meta";
                string guid = ExtractValidLowercaseGuid(metaPath);
                TrackGuid(seenGuids, duplicateGuids, guid, rel + ".meta");

                string metaText = File.ReadAllText(metaPath, Encoding.UTF8);
                Assert.IsTrue(Regex.IsMatch(metaText, @"(?m)^TextureImporter:\s*$"),
                    "Portrait meta missing TextureImporter header: " + rel);
            }

            for (int i = 0; i < ExistingBossPortraitPaths.Length; i++)
            {
                string rel = ExistingBossPortraitPaths[i];
                string full = ResolveResourcePath(resourcesRoot, rel);
                byte[] sig = rel.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? PngSignature : JpegSignature;
                AssertMagicBytes(full, sig, "Boss portrait " + rel);
                Assert.Greater(new FileInfo(full).Length, MinPortraitBytes,
                    "Boss portrait unexpectedly small: " + rel);

                string metaPath = full + ".meta";
                string guid = ExtractValidLowercaseGuid(metaPath);
                TrackGuid(seenGuids, duplicateGuids, guid, rel + ".meta");
            }

            Assert.IsEmpty(duplicateGuids, "Duplicate portrait GUIDs: " + string.Join("; ", duplicateGuids));

            Assert.AreEqual("portrait_boss_gigante_arvore", CharacterPortraitCatalog.ResolveAssetName("boss_arvore_ancestral"));
            Assert.AreEqual("portrait_boss_glob_king", CharacterPortraitCatalog.ResolveAssetName("boss_rei_glob"));
            Assert.AreEqual("portrait_boss_colosso_subterraneo", CharacterPortraitCatalog.ResolveAssetName("boss_colosso_subterraneo"));
            Assert.AreEqual("portrait_boss_guardiao_cristal", CharacterPortraitCatalog.ResolveAssetName("guardiao_cristal"));
            Assert.AreEqual("portrait_boss_serpente_cosmica", CharacterPortraitCatalog.ResolveAssetName("serpente_cosmica"));
            Assert.AreEqual("Textures/UI/Bestiary/khardun_lava_wolf", CharacterPortraitCatalog.ResolveAssetName("khardun_lava_wolf"));
            Assert.AreEqual("Textures/UI/Bestiary/soldado_lanceiro", CharacterPortraitCatalog.ResolveAssetName("soldado_lanceiro"));
            Assert.AreEqual("Textures/UI/Bestiary/soldado_mago", CharacterPortraitCatalog.ResolveAssetName("soldado_mago"));
        }

        // =====================================================================
        // 5) Audio/BGM/bgm_glacial.ogg + 5 Gem SFX + MysticAudioCatalog
        // =====================================================================

        [Test]
        public void Task1Audio_GlacialBgmAndFiveGemSfxExist_ValidOggUniqueGuids_AndRegisteredInCatalog()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            Assert.AreEqual(5, GemAudioKeys.Length);

            var seenGuids = new Dictionary<string, string>(StringComparer.Ordinal);
            var duplicateGuids = new List<string>();

            // Glacial BGM (stereo Streaming)
            string bgmFull = ResolveResourcePath(resourcesRoot, GlacialBgmPath);
            AssertMagicBytes(bgmFull, OggSignature, "bgm_glacial");
            Assert.Greater(new FileInfo(bgmFull).Length, MinBgmBytes, "bgm_glacial.ogg unexpectedly small.");
            string bgmMetaPath = bgmFull + ".meta";
            TrackGuid(seenGuids, duplicateGuids, ExtractValidLowercaseGuid(bgmMetaPath), GlacialBgmPath + ".meta");
            string bgmMeta = File.ReadAllText(bgmMetaPath, Encoding.UTF8);
            Assert.IsTrue(Regex.IsMatch(bgmMeta, @"(?m)^AudioImporter:\s*$"), "bgm_glacial meta missing AudioImporter.");
            Assert.IsTrue(Regex.IsMatch(bgmMeta, @"(?m)^\s*forceToMono:\s*0\s*$"), "bgm_glacial must be stereo.");
            Assert.IsTrue(Regex.IsMatch(bgmMeta, @"(?m)^\s*loadType:\s*2\s*$"), "bgm_glacial must use Streaming loadType: 2.");

            var catalogKeys = new HashSet<string>(MysticAudioCatalog.AllGeneralKeys, StringComparer.Ordinal);

            for (int i = 0; i < GemAudioKeys.Length; i++)
            {
                string key = GemAudioKeys[i];
                Assert.IsTrue(catalogKeys.Contains(key),
                    "MysticAudioCatalog.AllGeneralKeys missing gem audio key: " + key);

                string rel = MysticAudioCatalog.GeneralPrefix + key + ".ogg";
                string expectedRel = "Audio/SFX/mystic_general/gen_" + key + ".ogg";
                Assert.AreEqual(expectedRel, rel, "Unexpected GeneralPrefix path for key: " + key);

                string full = ResolveResourcePath(resourcesRoot, rel);
                AssertMagicBytes(full, OggSignature, "Gem SFX " + key);
                Assert.Greater(new FileInfo(full).Length, MinSfxBytes,
                    "Gem SFX unexpectedly small: " + rel);

                string metaPath = full + ".meta";
                TrackGuid(seenGuids, duplicateGuids, ExtractValidLowercaseGuid(metaPath), rel + ".meta");
                string meta = File.ReadAllText(metaPath, Encoding.UTF8);
                Assert.IsTrue(Regex.IsMatch(meta, @"(?m)^AudioImporter:\s*$"),
                    "Gem SFX meta missing AudioImporter: " + key);
                Assert.IsTrue(Regex.IsMatch(meta, @"(?m)^\s*forceToMono:\s*0\s*$"),
                    "Gem SFX must be stereo (forceToMono: 0): " + key);
            }

            Assert.AreEqual(6, seenGuids.Count, "Expected 6 distinct audio GUIDs (1 BGM + 5 gem SFX).");
            Assert.IsEmpty(duplicateGuids, "Duplicate Task 1 audio GUIDs: " + string.Join("; ", duplicateGuids));
        }

        // =====================================================================
        // 6) Gem-Socket UI Callers Hooked to PlaySfxResourceGlobal
        // =====================================================================

        [Test]
        public void GemSocketUiCallers_ContainPlaySfxResourceGlobalHooks()
        {
            string assetsRoot = ResolveGameAssetsRoot();

            string splitSockets = StripCSharpComments(ReadAssetText(
                assetsRoot,
                "Scripts/Presentation/UI/SplitCharacterModalPanel.GemSockets.cs"));
            StringAssert.Contains("PlaySfxResourceGlobal", splitSockets);
            StringAssert.Contains("Audio/SFX/mystic_general/gen_ui_gem_socket", splitSockets);
            StringAssert.Contains("Audio/SFX/mystic_general/gen_ui_gem_unsocket", splitSockets);
            StringAssert.Contains("Audio/SFX/mystic_general/gen_ui_gem_destiny_socket", splitSockets);

            string sanctuary = StripCSharpComments(ReadAssetText(
                assetsRoot,
                "Scripts/Presentation/UI/DwarfMerchantAndBlacksmithModal.GemSanctuary.cs"));
            StringAssert.Contains("PlaySfxResourceGlobal", sanctuary);
            for (int i = 0; i < GemAudioKeys.Length; i++)
            {
                StringAssert.Contains("Audio/SFX/mystic_general/gen_" + GemAudioKeys[i], sanctuary);
            }

            string blacksmith = StripCSharpComments(ReadAssetText(
                assetsRoot,
                "Scripts/Presentation/UI/DwarfMerchantAndBlacksmithModal.cs"));
            StringAssert.Contains("PlaySfxResourceGlobal", blacksmith);
            for (int i = 0; i < GemAudioKeys.Length; i++)
            {
                StringAssert.Contains("Audio/SFX/mystic_general/gen_" + GemAudioKeys[i], blacksmith);
            }
        }

        // =====================================================================
        // 7) Cross-Folder GUID Uniqueness Across All Task 1 Touched Directories
        // =====================================================================

        [Test]
        public void Task1Assets_AllMetaGuidsAreUniqueWithinTaskSetAndParentFolders()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            var guidOwners = new Dictionary<string, string>(StringComparer.Ordinal);
            var dupes = new List<string>();

            for (int i = 0; i < GuidScanResourceFolders.Length; i++)
            {
                string folder = ResolveResourcePath(resourcesRoot, GuidScanResourceFolders[i]);
                Assert.IsTrue(Directory.Exists(folder), "Expected Resources subfolder missing: " + folder);

                string[] metas = Directory.GetFiles(folder, "*.meta", SearchOption.AllDirectories);
                for (int m = 0; m < metas.Length; m++)
                {
                    string guid = ExtractValidLowercaseGuid(metas[m]);
                    TrackGuid(guidOwners, dupes, guid, metas[m]);
                }
            }

            Assert.IsEmpty(dupes,
                "Duplicate GUIDs found across Task 1 resource folders: " + string.Join("; ", dupes));
        }
    }
}
