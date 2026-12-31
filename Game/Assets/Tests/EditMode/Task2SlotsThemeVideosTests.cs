using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.VaelMora;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode regression suite (zero UnityEngine/UnityEditor references)
    /// verifying all Task 2 deliverables:
    /// 1) 24 newly built Vael-Mora assets (23 FBX + env_rio_acido.mat + 3 PBR PNGs) + .meta unique GUIDs
    ///    and 0 VaelMoraAssetSlots remaining Procedural with existing drop-in files on disk.
    /// 2) 4 KharDun + 6 EclipsePerpetuo FBXs + .fbx.meta unique GUIDs.
    /// 3) 20 flat DreamAssets/dream_*.fbx files documented in DreamAssetSlots.cs (incl. dream_aura_orb &amp; dream_nightmare_boss).
    /// 4) icon_ui_star_ornament.png + .meta, Settings removed from CosmicThemeApplier.Deferred, and 0 U+2726 in 6 T03 UI files.
    /// 5) All 22 StreamingAssets/Videos/Loading/*.mp4 + .mp4.meta exist, non-empty, unique GUIDs, and moov atom before mdat.
    /// </summary>
    public sealed class Task2SlotsThemeVideosTests
    {
        private static readonly byte[] FbxBinarySignature =
        {
            (byte)'K', (byte)'a', (byte)'y', (byte)'d', (byte)'a', (byte)'r', (byte)'a', (byte)' ',
            (byte)'F', (byte)'B', (byte)'X', (byte)' ', (byte)'B', (byte)'i', (byte)'n', (byte)'a',
            (byte)'r', (byte)'y', (byte)' ', (byte)' ', 0x00, 0x1A, 0x00
        };

        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        private static readonly Regex MetaGuidRx = new Regex(
            @"(?m)^guid:\s*([0-9a-f]{32})\s*$",
            RegexOptions.Compiled);

        private static readonly string[] VaelMoraNew23FbxPaths =
        {
            "Models/VaelMora/env_terreno_vaelmora.fbx",
            "Models/VaelMora/env_ponte_principal.fbx",
            "Models/VaelMora/trilha_raizes_elevada.fbx",
            "Models/VaelMora/templo_salao_octogonal.fbx",
            "Models/VaelMora/templo_teto_marmore.fbx",
            "Models/VaelMora/templo_ponte_intacta.fbx",
            "Models/VaelMora/templo_ponte_quebrada.fbx",
            "Models/VaelMora/templo_corrente_pesada.fbx",
            "Models/VaelMora/templo_redoma_energetica.fbx",
            "Models/VaelMora/ponte_colossal_raizes.fbx",
            "Models/VaelMora/bolsa_acido_raizes.fbx",
            "Models/VaelMora/veios_cristal_solo.fbx",
            "Models/VaelMora/boss_serpente_corpo.fbx",
            "Models/VaelMora/boss_serpente_cabeca_passado.fbx",
            "Models/VaelMora/boss_serpente_cabeca_presente.fbx",
            "Models/VaelMora/boss_serpente_cabeca_futuro.fbx",
            "Models/VaelMora/covil_penhasco_pilar.fbx",
            "Models/VaelMora/covil_altar_tres_niveis.fbx",
            "Models/VaelMora/covil_ossos_antigos.fbx",
            "Models/VaelMora/boss_slime_cosmico.fbx",
            "Models/VaelMora/abismo_bolha_pressao.fbx",
            "Models/VaelMora/labirinto_modulo_rocha_4x4.fbx",
            "Models/VaelMora/portao_encaixe_chave.fbx"
        };

        private const string VaelMoraAcidRiverMatPath = "Models/VaelMora/env_rio_acido.mat";

        private static readonly string[] VaelMoraAcidRiverTexPaths =
        {
            "Textures/VaelMora/Map/env_rio_acido_albedo.png",
            "Textures/VaelMora/Map/env_rio_acido_normal.png",
            "Textures/VaelMora/Map/env_rio_acido_roughness.png"
        };

        private static readonly string[] KharDunNew4FbxPaths =
        {
            "Models/KharDun/korr_shelter_crias_feridos.fbx",
            "Models/KharDun/wreckage_debris_01.fbx",
            "Models/KharDun/wreckage_debris_02.fbx",
            "Models/KharDun/wreckage_debris_05.fbx"
        };

        private static readonly string[] EclipsePerpetuoNew6FbxPaths =
        {
            "Models/EclipsePerpetuo/Bosses/boss_eclipse_bicephalous_vanguard.fbx",
            "Models/EclipsePerpetuo/Bosses/boss_eclipse_shadow_warden.fbx",
            "Models/EclipsePerpetuo/Monsters/monster_abyssal_paladin.fbx",
            "Models/EclipsePerpetuo/Monsters/monster_eclipse_hollow_knight.fbx",
            "Models/EclipsePerpetuo/Monsters/monster_obsidian_hound.fbx",
            "Models/EclipsePerpetuo/Monsters/monster_shadow_inquisitor.fbx"
        };

        private static readonly string[] Expected20DreamFlatFbxNames =
        {
            "dream_abyss_pillar.fbx",
            "dream_astral_avatar_fallback.fbx",
            "dream_astral_portal.fbx",
            "dream_aura_orb.fbx",
            "dream_chest.fbx",
            "dream_crystal_beam.fbx",
            "dream_door_leaf.fbx",
            "dream_escher_stairway.fbx",
            "dream_ethereal_jellyfish.fbx",
            "dream_floating_tome.fbx",
            "dream_giant_astral_key.fbx",
            "dream_hall_platform.fbx",
            "dream_hourglass_frame.fbx",
            "dream_labyrinth_wall.fbx",
            "dream_lucid_archway_door.fbx",
            "dream_nightmare_boss.fbx",
            "dream_sky_monolith.fbx",
            "dream_stair_step.fbx",
            "dream_tome_closed.fbx",
            "dream_veil_membrane.fbx"
        };

        private static readonly string[] T03UnlockedUiFiles =
        {
            "Scripts/Presentation/UI/VitalCrystalHintOverlay.cs",
            "Scripts/Presentation/UI/GameplayTutorialOverlay.cs",
            "Scripts/Presentation/UI/LootFeedOverlay.cs",
            "Scripts/Presentation/UI/ShipForgeModalView.cs",
            "Scripts/Presentation/UI/ClanManagementModalPanel.cs",
            "Scripts/Presentation/UI/DwarfMerchantAndBlacksmithModal.cs"
        };

        private static readonly string[] Expected22LoadingMp4Names =
        {
            "dream_errante.mp4",
            "dream_lucido.mp4",
            "dream_pesadelo.mp4",
            "dream_wake.mp4",
            "hangar_360_banner_art.mp4",
            "loading_arena_combat.mp4",
            "loading_aurea_nexo.mp4",
            "loading_coracao_anu.mp4",
            "loading_cosmic_map.mp4",
            "loading_default.mp4",
            "loading_fenda_destrocos.mp4",
            "loading_ferrum_ix.mp4",
            "loading_khardun_cavern.mp4",
            "loading_khardun_surface.mp4",
            "loading_mar_nevoa_omega.mp4",
            "loading_miragem_vidro.mp4",
            "loading_no_zero.mp4",
            "loading_prologue_anu.mp4",
            "loading_santuario_eclipse.mp4",
            "loading_selva_vyr.mp4",
            "loading_terra_nova.mp4",
            "loading_vael_mora.mp4"
        };

        private static string ResolveGameAssetsRoot()
        {
            string assemblyDir = null;
            try
            {
                string loc = typeof(Task2SlotsThemeVideosTests).Assembly.Location;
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

        private static string ResolvePath(string root, string relForwardSlashes)
        {
            return Path.Combine(root, relForwardSlashes.Replace('/', Path.DirectorySeparatorChar));
        }

        private static string ExtractValidLowercaseGuid(string metaPath)
        {
            Assert.IsTrue(File.Exists(metaPath), "Meta file missing: " + metaPath);
            string text = File.ReadAllText(metaPath, Encoding.UTF8);
            Match m = MetaGuidRx.Match(text);
            Assert.IsTrue(m.Success, "Meta file missing valid 32-hex lowercase guid: " + metaPath);
            return m.Groups[1].Value;
        }

        private static void TrackGuid(
            Dictionary<string, string> seenGuids,
            List<string> duplicates,
            string guid,
            string label)
        {
            if (seenGuids.TryGetValue(guid, out string existing))
                duplicates.Add(guid + " (" + existing + " <-> " + label + ")");
            else
                seenGuids[guid] = label;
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

        private static void ValidateFbxAndMeta(
            string resourcesRoot,
            string relPath,
            Dictionary<string, string> seenGuids,
            List<string> duplicates)
        {
            string fullPath = ResolvePath(resourcesRoot, relPath);
            Assert.IsTrue(File.Exists(fullPath), "FBX missing: " + relPath);
            Assert.Greater(new FileInfo(fullPath).Length, 100L * 1024L, "FBX unexpectedly small: " + relPath);
            AssertMagicBytes(fullPath, FbxBinarySignature, "Binary FBX " + relPath);

            string metaPath = fullPath + ".meta";
            string guid = ExtractValidLowercaseGuid(metaPath);
            TrackGuid(seenGuids, duplicates, guid, relPath + ".meta");

            string metaText = File.ReadAllText(metaPath, Encoding.UTF8);
            Assert.IsTrue(Regex.IsMatch(metaText, @"(?m)^ModelImporter:\s*$"),
                "FBX meta missing ModelImporter: " + relPath);
            Assert.IsTrue(Regex.IsMatch(metaText, @"(?m)^\s*bakeAxisConversion:\s*0\s*$"),
                "FBX meta must set bakeAxisConversion: 0: " + relPath);
        }

        private static bool HasResourceFileOnDisk(string resourcesRoot, string resourcePathWithoutExt)
        {
            string fullWithoutExt = ResolvePath(resourcesRoot, resourcePathWithoutExt);
            string dir = Path.GetDirectoryName(fullWithoutExt);
            string stem = Path.GetFileName(fullWithoutExt);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                return false;

            string[] files = Directory.GetFiles(dir, stem + ".*", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < files.Length; i++)
            {
                if (!files[i].EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static uint ReadUInt32BigEndian(byte[] buf, int offset)
        {
            return ((uint)buf[offset] << 24)
                 | ((uint)buf[offset + 1] << 16)
                 | ((uint)buf[offset + 2] << 8)
                 | buf[offset + 3];
        }

        private static ulong ReadUInt64BigEndian(byte[] buf, int offset)
        {
            return ((ulong)ReadUInt32BigEndian(buf, offset) << 32)
                 | ReadUInt32BigEndian(buf, offset + 4);
        }

        private static List<string> ReadTopLevelMp4Atoms(string filePath)
        {
            var atoms = new List<string>();
            var header = new byte[8];
            var extSize = new byte[8];

            using (FileStream fs = File.OpenRead(filePath))
            {
                long totalLen = fs.Length;
                long pos = 0;
                while (pos + 8 <= totalLen)
                {
                    fs.Position = pos;
                    if (fs.Read(header, 0, 8) != 8)
                        break;

                    uint size32 = ReadUInt32BigEndian(header, 0);
                    string type = Encoding.ASCII.GetString(header, 4, 4);
                    ulong boxSize;
                    if (size32 == 1)
                    {
                        if (pos + 16 > totalLen || fs.Read(extSize, 0, 8) != 8)
                            break;
                        boxSize = ReadUInt64BigEndian(extSize, 0);
                    }
                    else if (size32 == 0)
                    {
                        boxSize = (ulong)(totalLen - pos);
                    }
                    else
                    {
                        boxSize = size32;
                    }

                    atoms.Add(type);
                    if (boxSize < 8 || boxSize > (ulong)(totalLen - pos))
                        break;
                    pos += (long)boxSize;
                }
            }

            return atoms;
        }

        [Test]
        public void VaelMora_All24NewAssetsAndMetasExist_UniqueGuids_AndZeroProceduralWithDropInOnDisk()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            Assert.AreEqual(23, VaelMoraNew23FbxPaths.Length);
            Assert.AreEqual(3, VaelMoraAcidRiverTexPaths.Length);

            var seenGuids = new Dictionary<string, string>(StringComparer.Ordinal);
            var duplicates = new List<string>();

            for (int i = 0; i < VaelMoraNew23FbxPaths.Length; i++)
                ValidateFbxAndMeta(resourcesRoot, VaelMoraNew23FbxPaths[i], seenGuids, duplicates);

            string matFull = ResolvePath(resourcesRoot, VaelMoraAcidRiverMatPath);
            Assert.IsTrue(File.Exists(matFull), "Missing Vael-Mora material: " + VaelMoraAcidRiverMatPath);
            Assert.Greater(new FileInfo(matFull).Length, 0L, "Empty Vael-Mora material: " + VaelMoraAcidRiverMatPath);
            TrackGuid(seenGuids, duplicates, ExtractValidLowercaseGuid(matFull + ".meta"), VaelMoraAcidRiverMatPath + ".meta");

            for (int i = 0; i < VaelMoraAcidRiverTexPaths.Length; i++)
            {
                string texRel = VaelMoraAcidRiverTexPaths[i];
                string texFull = ResolvePath(resourcesRoot, texRel);
                AssertMagicBytes(texFull, PngSignature, "Acid river PNG " + texRel);
                TrackGuid(seenGuids, duplicates, ExtractValidLowercaseGuid(texFull + ".meta"), texRel + ".meta");
            }

            Assert.AreEqual(27, seenGuids.Count, "Expected 27 distinct GUIDs (23 FBX + 1 mat + 3 acid river PNGs).");
            Assert.IsEmpty(duplicates, "Duplicate Vael-Mora asset GUIDs: " + string.Join("; ", duplicates));

            var proceduralWithDropIn = new List<string>();
            var missingFallbacks = new List<string>();

            for (int i = 0; i < VaelMoraAssetSlots.All.Length; i++)
            {
                VaelMoraAssetSlot slot = VaelMoraAssetSlots.All[i];
                bool hasDropIn = HasResourceFileOnDisk(resourcesRoot, slot.DropInResourcePath);
                if (slot.Fallback == VaelMoraAssetSlots.Procedural)
                {
                    if (hasDropIn)
                        proceduralWithDropIn.Add(slot.Id + " -> " + slot.DropInResourcePath);
                }
                else if (!HasResourceFileOnDisk(resourcesRoot, slot.Fallback))
                {
                    missingFallbacks.Add(slot.Id + " -> " + slot.Fallback);
                }
            }

            Assert.IsEmpty(proceduralWithDropIn,
                "VaelMoraAssetSlots still marked Procedural despite existing drop-in files: " + string.Join("; ", proceduralWithDropIn));
            Assert.IsEmpty(missingFallbacks,
                "VaelMoraAssetSlots with missing Fallback on disk: " + string.Join("; ", missingFallbacks));
        }

        [Test]
        public void KharDunAndEclipsePerpetuo_TenNewFbxAndMetasExist_UniqueGuids()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            Assert.AreEqual(4, KharDunNew4FbxPaths.Length);
            Assert.AreEqual(6, EclipsePerpetuoNew6FbxPaths.Length);

            var seenGuids = new Dictionary<string, string>(StringComparer.Ordinal);
            var duplicates = new List<string>();

            for (int i = 0; i < KharDunNew4FbxPaths.Length; i++)
                ValidateFbxAndMeta(resourcesRoot, KharDunNew4FbxPaths[i], seenGuids, duplicates);

            for (int i = 0; i < EclipsePerpetuoNew6FbxPaths.Length; i++)
                ValidateFbxAndMeta(resourcesRoot, EclipsePerpetuoNew6FbxPaths[i], seenGuids, duplicates);

            Assert.AreEqual(10, seenGuids.Count, "Expected 10 distinct GUIDs across 4 KharDun + 6 EclipsePerpetuo FBXs.");
            Assert.IsEmpty(duplicates, "Duplicate KharDun/EclipsePerpetuo GUIDs: " + string.Join("; ", duplicates));
        }

        [Test]
        public void DreamAssetSlots_DocumentsExact20FlatFbxFilesOnDisk()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string dreamDir = Path.Combine(assetsRoot, "Resources", "DreamAssets");
            Assert.IsTrue(Directory.Exists(dreamDir), "DreamAssets directory missing: " + dreamDir);

            string slotsSource = File.ReadAllText(
                ResolvePath(assetsRoot, "Scripts/Presentation/Dream/DreamAssetSlots.cs"),
                Encoding.UTF8);

            Assert.AreEqual(20, Expected20DreamFlatFbxNames.Length);
            var seenGuids = new Dictionary<string, string>(StringComparer.Ordinal);
            var duplicates = new List<string>();

            for (int i = 0; i < Expected20DreamFlatFbxNames.Length; i++)
            {
                string fn = Expected20DreamFlatFbxNames[i];
                string full = Path.Combine(dreamDir, fn);
                Assert.IsTrue(File.Exists(full), "Missing DreamAssets FBX: " + fn);
                AssertMagicBytes(full, FbxBinarySignature, "Dream FBX " + fn);
                TrackGuid(seenGuids, duplicates, ExtractValidLowercaseGuid(full + ".meta"), fn + ".meta");
                StringAssert.Contains("\"DreamAssets/" + fn + "\"", slotsSource,
                    "DreamAssetSlots.cs missing flat FBX entry: " + fn);
            }

            Assert.IsEmpty(duplicates, "Duplicate DreamAssets GUIDs: " + string.Join("; ", duplicates));
            StringAssert.Contains("dream_aura_orb.fbx", slotsSource);
            StringAssert.Contains("dream_nightmare_boss.fbx", slotsSource);
        }

        [Test]
        public void CosmicThemeAndStarIcon_SettingsThemed_AndZeroStarGlyphInSixT03Files()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string starRel = "Resources/Textures/UI/Common/icon_ui_star_ornament.png";
            string starFull = ResolvePath(assetsRoot, starRel);
            AssertMagicBytes(starFull, PngSignature, "Star ornament PNG");
            Assert.Greater(new FileInfo(starFull).Length, 0L, "Star ornament PNG empty.");
            ExtractValidLowercaseGuid(starFull + ".meta");

            string applierTxt = File.ReadAllText(
                ResolvePath(assetsRoot, "Scripts/Presentation/UI/CosmicTheme/CosmicThemeApplier.cs"),
                Encoding.UTF8);
            Match mDeferred = Regex.Match(applierTxt, @"Deferred\s*=\s*new[^{]*\{([^}]*)\}", RegexOptions.Singleline);
            Assert.IsTrue(mDeferred.Success, "Could not locate Deferred collection in CosmicThemeApplier.cs.");
            Assert.IsFalse(mDeferred.Groups[1].Value.Contains("Settings"),
                "CosmicThemeApplier.Deferred must no longer list Settings.");

            Assert.AreEqual(6, T03UnlockedUiFiles.Length);
            var remaining = new List<string>();
            for (int i = 0; i < T03UnlockedUiFiles.Length; i++)
            {
                string rel = T03UnlockedUiFiles[i];
                string full = ResolvePath(assetsRoot, rel);
                Assert.IsTrue(File.Exists(full), "Missing T03 UI file: " + rel);
                string txt = File.ReadAllText(full, Encoding.UTF8);
                if (txt.IndexOf('\u2726') >= 0)
                    remaining.Add(rel);
            }

            Assert.IsEmpty(remaining,
                "Forbidden U+2726 star glyph still present in T03 UI files: " + string.Join(", ", remaining));
        }

        [Test]
        public void LoadingVideos_All22Mp4sAndMetasExist_NonEmpty_MoovBeforeMdat()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string videoDir = ResolvePath(assetsRoot, "StreamingAssets/Videos/Loading");
            Assert.IsTrue(Directory.Exists(videoDir), "Loading videos directory missing: " + videoDir);

            string[] diskMp4s = Directory.GetFiles(videoDir, "*.mp4", SearchOption.TopDirectoryOnly);
            Assert.AreEqual(22, diskMp4s.Length, "Expected exactly 22 MP4 files in StreamingAssets/Videos/Loading.");
            Assert.AreEqual(22, Expected22LoadingMp4Names.Length);

            var seenGuids = new Dictionary<string, string>(StringComparer.Ordinal);
            var duplicates = new List<string>();
            var errors = new List<string>();

            for (int i = 0; i < Expected22LoadingMp4Names.Length; i++)
            {
                string fn = Expected22LoadingMp4Names[i];
                string full = Path.Combine(videoDir, fn);
                if (!File.Exists(full))
                {
                    errors.Add(fn + ": MP4 missing");
                    continue;
                }

                long len = new FileInfo(full).Length;
                if (len <= 0)
                {
                    errors.Add(fn + ": MP4 empty");
                    continue;
                }

                string metaPath = full + ".meta";
                string guid = ExtractValidLowercaseGuid(metaPath);
                TrackGuid(seenGuids, duplicates, guid, fn + ".meta");

                List<string> atoms = ReadTopLevelMp4Atoms(full);
                int moovIdx = atoms.IndexOf("moov");
                int mdatIdx = atoms.IndexOf("mdat");
                if (moovIdx < 0 || mdatIdx < 0 || moovIdx >= mdatIdx)
                {
                    errors.Add(fn + ": invalid faststart atom order (moov=" + moovIdx + ", mdat=" + mdatIdx + ", atoms=" + string.Join(",", atoms) + ")");
                }
            }

            Assert.IsEmpty(duplicates, "Duplicate MP4 meta GUIDs: " + string.Join("; ", duplicates));
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }
    }
}
