using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Suíte Core EditMode (zero UnityEngine) dos 4 Mini-Bosses Estratégicos AAA em Khar-Dûn Cenário A:
    /// catálogo (4 Mini-Bosses x 3 habilidades = 12 únicas), respawn exato de 15m (900 s), tracker,
    /// posicionamento estratégico sem conflito, fairness gate de IA, trava zero-emoji e integridade de
    /// todos os assets em disco (4 FBXs + 32 clipes .meta, 16 PBR, 4 retratos, 12 ícones e 4 sigilos).
    /// </summary>
    public sealed class StrategicMiniBossSystemTests
    {
        private static readonly string[] RequiredClips =
        {
            "Spawn", "Idle", "Walk", "Attack", "Defend", "CastMagic", "Skill", "Death"
        };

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

        private static bool ContainsForbiddenIconCodePoint(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.ConvertToUtf32(text, i);
                if (char.IsSurrogatePair(text, i)) i++;
                if (cp >= 0x1F000) return true;
                if (cp == 0xFE0F) return true;
                if (cp >= 0x2300 && cp <= 0x23FF) return true;
                if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true;
                if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true;
                if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
                if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                    || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                    return true;
            }
            return false;
        }

        [Test]
        public void Catalog_HasFourMiniBosses_TwelveUniqueSkills_AndZeroBrokenUnicode()
        {
            var placements = StrategicMiniBossCatalog.AllPlacements;
            var allSkills = StrategicMiniBossCatalog.AllSkills;

            Assert.AreEqual(4, placements.Count, "Esperados exatamente 4 Mini-Bosses estratégicos.");
            Assert.AreEqual(12, allSkills.Count, "Esperadas exatamente 12 habilidades (3 por Mini-Boss).");

            var speciesIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var skillIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var iconPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var p in placements)
            {
                Assert.IsNotNull(p);
                Assert.IsNotNull(p.Species);
                Assert.IsTrue(speciesIds.Add(p.SpeciesId), $"SpeciesId duplicado: {p.SpeciesId}");
                Assert.AreEqual(3, p.Species.Skills.Count, $"{p.SpeciesId} deve ter 3 skills.");
                Assert.AreEqual(900f, p.RespawnSeconds, 0.01f, $"{p.SpeciesId} deve ter respawn de 900s.");

                Assert.IsFalse(ContainsForbiddenIconCodePoint(p.ArenaNamePt), $"Emoji/glifo em ArenaNamePt de {p.SpeciesId}");
                Assert.IsFalse(ContainsForbiddenIconCodePoint(p.ArenaNameEn), $"Emoji/glifo em ArenaNameEn de {p.SpeciesId}");
                Assert.IsFalse(ContainsForbiddenIconCodePoint(p.MinimapShortLabelPt), $"Emoji/glifo em MinimapShortLabelPt de {p.SpeciesId}");
                Assert.IsFalse(ContainsForbiddenIconCodePoint(p.MinimapShortLabelEn), $"Emoji/glifo em MinimapShortLabelEn de {p.SpeciesId}");
                Assert.IsFalse(ContainsForbiddenIconCodePoint(p.Species.NamePt), $"Emoji/glifo em NamePt de {p.SpeciesId}");
                Assert.IsFalse(ContainsForbiddenIconCodePoint(p.Species.NameEn), $"Emoji/glifo em NameEn de {p.SpeciesId}");
                Assert.IsFalse(ContainsForbiddenIconCodePoint(p.Species.TitlePt), $"Emoji/glifo em TitlePt de {p.SpeciesId}");
                Assert.IsFalse(ContainsForbiddenIconCodePoint(p.Species.TitleEn), $"Emoji/glifo em TitleEn de {p.SpeciesId}");
                Assert.IsFalse(ContainsForbiddenIconCodePoint(p.Species.HabitatNotePt), $"Emoji/glifo em HabitatNotePt de {p.SpeciesId}");
                Assert.IsFalse(ContainsForbiddenIconCodePoint(p.Species.HabitatNoteEn), $"Emoji/glifo em HabitatNoteEn de {p.SpeciesId}");

                for (int s = 0; s < 3; s++)
                {
                    var sk = p.Species.Skills[s];
                    Assert.IsNotNull(sk);
                    Assert.IsTrue(skillIds.Add(sk.SkillId), $"SkillId duplicado: {sk.SkillId}");
                    Assert.IsTrue(iconPaths.Add(sk.IconResourcePath), $"IconResourcePath duplicado: {sk.IconResourcePath}");
                    Assert.AreEqual(s == 2, sk.IsUltimate, $"{sk.SkillId}: apenas o slot 2 deve ser Ultimate.");
                    Assert.IsFalse(ContainsForbiddenIconCodePoint(sk.NamePt), $"Emoji/glifo em NamePt de {sk.SkillId}");
                    Assert.IsFalse(ContainsForbiddenIconCodePoint(sk.NameEn), $"Emoji/glifo em NameEn de {sk.SkillId}");
                    Assert.IsFalse(ContainsForbiddenIconCodePoint(sk.DescriptionPt), $"Emoji/glifo em DescriptionPt de {sk.SkillId}");
                    Assert.IsFalse(ContainsForbiddenIconCodePoint(sk.DescriptionEn), $"Emoji/glifo em DescriptionEn de {sk.SkillId}");
                    Assert.IsFalse(ContainsForbiddenIconCodePoint(sk.CounterplayHintPt), $"Emoji/glifo em CounterplayHintPt de {sk.SkillId}");
                    Assert.IsFalse(ContainsForbiddenIconCodePoint(sk.CounterplayHintEn), $"Emoji/glifo em CounterplayHintEn de {sk.SkillId}");
                }
            }
        }

        [Test]
        public void RespawnRules_ExactFifteenMinutes_AndTrackerCountdown()
        {
            Assert.AreEqual(900f, StrategicMiniBossCatalog.RespawnSeconds, 0.001f);
            Assert.AreEqual(900f, StrategicMiniBossRules.RespawnDelaySeconds, 0.001f);

            var tracker = new StrategicMiniBossRespawnTracker();
            tracker.RecordDefeat(StrategicMiniBossCatalog.IdDevoradorFauces, 100f);

            Assert.AreEqual(900f, tracker.GetRemainingRespawnSeconds(StrategicMiniBossCatalog.IdDevoradorFauces, 100f), 0.001f);
            Assert.AreEqual(450f, tracker.GetRemainingRespawnSeconds(StrategicMiniBossCatalog.IdDevoradorFauces, 550f), 0.001f);
            Assert.IsTrue(tracker.IsRespawning(StrategicMiniBossCatalog.IdDevoradorFauces, 550f));
            Assert.AreEqual(0f, tracker.GetRemainingRespawnSeconds(StrategicMiniBossCatalog.IdDevoradorFauces, 1000f), 0.001f);
            Assert.IsFalse(tracker.IsRespawning(StrategicMiniBossCatalog.IdDevoradorFauces, 1000f));

            Assert.AreEqual("15:00", StrategicMiniBossRules.FormatRespawnCountdown(900f));
            Assert.AreEqual("07:30", StrategicMiniBossRules.FormatRespawnCountdown(450f));
            Assert.AreEqual("00:05", StrategicMiniBossRules.FormatRespawnCountdown(5f));
            Assert.AreEqual("00:00", StrategicMiniBossRules.FormatRespawnCountdown(0f));
        }

        [Test]
        public void StrategicPlacements_AreWalkableReachableAndConflictFree()
        {
            var grid = KharDunCenarioAGridData.Build();
            bool valid = StrategicMiniBossRules.ValidateStrategicPlacements(grid, out var errors);
            Assert.IsTrue(valid, "Erros de posicionamento:\n" + string.Join("\n", errors));
            Assert.AreEqual(0, errors.Count);
        }

        [Test]
        public void SkillSelection_RespectsTelegraphFairnessGate_AndPrioritizesWardWhenLow()
        {
            var ossario = StrategicMiniBossCatalog.GetBySpeciesId(StrategicMiniBossCatalog.IdCerberoOssario).Species;
            float[] allReady = { 0f, 0f, 0f };

            // Trava de telégrafo único entre os 4 mini-bosses
            Assert.AreEqual(-1, StrategicMiniBossRules.SelectNextMiniBossSkillIndex(
                ossario, allReady, 6.0f, 540f, 540f, anotherMiniBossTelegraphing: true));

            // Ward baixo (<45%) prioriza habilidade defensiva (slot 1: Muralha de Costelas)
            Assert.AreEqual(1, StrategicMiniBossRules.SelectNextMiniBossSkillIndex(
                ossario, allReady, 6.0f, 100f, 540f, anotherMiniBossTelegraphing: false));

            // Ward cheio prioriza Suprema (slot 2) quando no alcance
            Assert.AreEqual(2, StrategicMiniBossRules.SelectNextMiniBossSkillIndex(
                ossario, allReady, 6.0f, 540f, 540f, anotherMiniBossTelegraphing: false));

            // Suprema em cooldown com ward cheio (>=90%) pula Muralha de Costelas e cai para Mordida Gêmea (slot 0)
            float[] ultCd = { 0f, 0f, 12f };
            Assert.AreEqual(0, StrategicMiniBossRules.SelectNextMiniBossSkillIndex(
                ossario, ultCd, 6.0f, 540f, 540f, anotherMiniBossTelegraphing: false));

            // Suprema em cooldown com ward abaixo de 90% (50%) prioriza habilidade defensiva (slot 1: Muralha de Costelas)
            Assert.AreEqual(1, StrategicMiniBossRules.SelectNextMiniBossSkillIndex(
                ossario, ultCd, 6.0f, 540f * 0.50f, 540f, anotherMiniBossTelegraphing: false));
        }

        private static void AssertValidRgbaPngAndSpriteMeta(string fullPngPath, string metaTxt, string label)
        {
            Assert.IsTrue(File.Exists(fullPngPath), $"PNG ausente: {fullPngPath}");
            long bytes = new FileInfo(fullPngPath).Length;
            Assert.Greater(bytes, 1024L, $"{label}: PNG <= 1 KB ({bytes} bytes).");

            byte[] header = new byte[26];
            using (var fs = File.OpenRead(fullPngPath))
            {
                int read = fs.Read(header, 0, header.Length);
                Assert.AreEqual(26, read, $"{label}: cabeçalho PNG truncado.");
            }
            Assert.IsTrue(
                header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
                && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,
                $"{label}: assinatura PNG inválida.");
            uint width = (uint)((header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19]);
            uint height = (uint)((header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23]);
            byte colorType = header[25];
            Assert.Greater(width, 0u, $"{label}: largura PNG inválida.");
            Assert.Greater(height, 0u, $"{label}: altura PNG inválida.");
            Assert.AreEqual(6, colorType, $"{label}: PNG deve ser RGBA (color_type=6), obtido {colorType}.");

            Assert.IsTrue(Regex.IsMatch(metaTxt, @"^\s*textureType:\s*8\s*$", RegexOptions.Multiline),
                $"{label}: .png.meta deve conter textureType: 8 (Sprite).");
            Assert.IsTrue(Regex.IsMatch(metaTxt, @"^\s*alphaIsTransparency:\s*1\s*$", RegexOptions.Multiline),
                $"{label}: .png.meta deve conter alphaIsTransparency: 1.");
        }

        private static string StripCSharpLineComments(string src)
        {
            var sb = new System.Text.StringBuilder(src.Length);
            string[] lines = src.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("*", StringComparison.Ordinal))
                    continue;
                int commentIdx = line.IndexOf("//", StringComparison.Ordinal);
                sb.AppendLine(commentIdx >= 0 ? line.Substring(0, commentIdx) : line);
            }
            return sb.ToString();
        }

        [Test]
        public void AssetsOnDisk_AllModelsClipsTexturesPortraitsIconsAndSigilsExistWithUniqueGuids()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resRoot = Path.Combine(assetsRoot, "Resources");
            var guids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void AssertAssetAndMeta(string relFromResources, bool checkClips = false, bool checkSpritePng = false)
            {
                string full = Path.Combine(resRoot, relFromResources.Replace('/', Path.DirectorySeparatorChar));
                string meta = full + ".meta";
                Assert.IsTrue(File.Exists(full), $"Asset ausente: {full}");
                Assert.IsTrue(File.Exists(meta), $"Meta ausente: {meta}");

                string metaTxt = File.ReadAllText(meta);
                var m = Regex.Match(metaTxt, @"^guid:\s*([0-9a-f]{32})", RegexOptions.Multiline);
                Assert.IsTrue(m.Success, $"GUID inválido em {meta}");
                Assert.IsTrue(guids.Add(m.Groups[1].Value), $"GUID duplicado em {meta}: {m.Groups[1].Value}");

                if (checkSpritePng)
                    AssertValidRgbaPngAndSpriteMeta(full, metaTxt, relFromResources);

                if (checkClips)
                {
                    foreach (string clip in RequiredClips)
                        Assert.IsTrue(metaTxt.Contains($"name: {clip}"), $"Clipe '{clip}' ausente em {meta}");
                }
            }

            foreach (var p in StrategicMiniBossCatalog.AllPlacements)
            {
                var sp = p.Species;
                AssertAssetAndMeta(sp.ModelResourcePath + ".fbx", checkClips: true);
                AssertAssetAndMeta(sp.TexturePrefix + "_albedo.png");
                AssertAssetAndMeta(sp.TexturePrefix + "_normal.png");
                AssertAssetAndMeta(sp.TexturePrefix + "_roughness.png");
                AssertAssetAndMeta(sp.TexturePrefix + "_emissive.png");
                AssertAssetAndMeta(sp.PortraitResourcePath + ".png", checkSpritePng: true);
                AssertAssetAndMeta(sp.SigilResourcePath + ".png", checkSpritePng: true);

                for (int s = 0; s < 3; s++)
                    AssertAssetAndMeta(sp.Skills[s].IconResourcePath + ".png", checkSpritePng: true);
            }
        }

        [Test]
        public void QuarryHydraMiniBoss_IsStrongFullyWired_Has3Skills_8Clips_And5UiAssets()
        {
            var hydra = StrategicMiniBossCatalog.QuarryHydraPlacement;
            Assert.IsNotNull(hydra, "QuarryHydraPlacement não pode ser nulo.");
            Assert.AreEqual(StrategicMiniBossCatalog.IdHydraGeneral, hydra.SpeciesId);
            Assert.IsTrue(StrategicMiniBossCatalog.IsStrategicMiniBossId(hydra.SpeciesId));
            Assert.AreSame(hydra, StrategicMiniBossCatalog.GetBySpeciesId(hydra.SpeciesId));
            Assert.AreEqual(5, StrategicMiniBossCatalog.AllCenarioAMiniBosses.Count, "Esperados 5 Mini-Bosses ativos em Cenário A.");

            // Status fortes de Mini-Boss (Lv. 7) + respawn 15m
            var sp = hydra.Species;
            Assert.IsNotNull(sp);
            Assert.AreEqual(7, hydra.Level);
            Assert.AreEqual(4950f, sp.MaxHp, 0.01f);
            Assert.AreEqual(720f, sp.MaxWard, 0.01f);
            Assert.AreEqual(68f, sp.Attack, 0.01f);
            Assert.AreEqual(58f, sp.SkillPower, 0.01f);
            Assert.AreEqual(32f, sp.Defense, 0.01f);
            Assert.AreEqual(900f, hydra.RespawnSeconds, 0.01f);

            // Socket_General_ deve ser sempre spawnado ao carregar o mapa
            Assert.IsTrue(
                EnemyRespawnRules.AlwaysSpawnOnMapLoad(StrategicMiniBossCatalog.QuarryHydraSocketName),
                "Socket_General_Pedreira_Dragao3Cabecas precisa estar em AlwaysSpawnOnMapLoad.");

            // Posicionamento válido e alcançável em (53, 37)
            Assert.AreEqual(53, hydra.GridX);
            Assert.AreEqual(37, hydra.GridY);
            var grid = KharDunCenarioAGridData.Build();
            Assert.IsTrue(grid.Walkable[hydra.GridX, hydra.GridY], "Pedreira (53,37) deve ser caminhável.");

            // 3 habilidades únicas, arquétipo TriHeadForgeHydra, slot 2 Ultimate e zero emoji
            Assert.AreEqual(3, sp.Skills.Count);
            Assert.IsFalse(ContainsForbiddenIconCodePoint(sp.NamePt));
            Assert.IsFalse(ContainsForbiddenIconCodePoint(sp.NameEn));
            Assert.IsFalse(ContainsForbiddenIconCodePoint(sp.TitlePt));
            Assert.IsFalse(ContainsForbiddenIconCodePoint(sp.TitleEn));

            var skillIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var iconPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int s = 0; s < 3; s++)
            {
                var sk = sp.Skills[s];
                Assert.IsTrue(skillIds.Add(sk.SkillId), $"SkillId duplicado: {sk.SkillId}");
                Assert.IsTrue(iconPaths.Add(sk.IconResourcePath), $"IconResourcePath duplicado: {sk.IconResourcePath}");
                Assert.AreEqual(PlanetaryMonsterSkillUxArchetype.TriHeadForgeHydra, sk.UxArchetype);
                Assert.AreEqual(s == 2, sk.IsUltimate, $"{sk.SkillId}: apenas o slot 2 deve ser Ultimate.");
                Assert.IsFalse(ContainsForbiddenIconCodePoint(sk.NamePt));
                Assert.IsFalse(ContainsForbiddenIconCodePoint(sk.NameEn));
                Assert.IsFalse(ContainsForbiddenIconCodePoint(sk.DescriptionPt));
                Assert.IsFalse(ContainsForbiddenIconCodePoint(sk.DescriptionEn));
                Assert.IsFalse(ContainsForbiddenIconCodePoint(sk.CounterplayHintPt));
                Assert.IsFalse(ContainsForbiddenIconCodePoint(sk.CounterplayHintEn));
            }

            // Integridade de disco: FBX < 4.5 MB, 8 clipes explícitos e 5 UI PNGs com .meta únicos
            string assetsRoot = ResolveGameAssetsRoot();
            string resRoot = Path.Combine(assetsRoot, "Resources");
            var guids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void AssertFileAndMeta(string relFromResources, bool checkClips = false, bool checkSizeGuard = false, bool checkSpritePng = false)
            {
                string full = Path.Combine(resRoot, relFromResources.Replace('/', Path.DirectorySeparatorChar));
                string meta = full + ".meta";
                Assert.IsTrue(File.Exists(full), $"Asset ausente: {full}");
                Assert.IsTrue(File.Exists(meta), $"Meta ausente: {meta}");
                if (checkSizeGuard)
                {
                    long bytes = new FileInfo(full).Length;
                    Assert.Less(bytes, (long)(4.5 * 1024 * 1024), $"FBX excedeu 4.5 MB: {bytes} bytes");
                }
                string metaTxt = File.ReadAllText(meta);
                var m = Regex.Match(metaTxt, @"^guid:\s*([0-9a-f]{32})", RegexOptions.Multiline);
                Assert.IsTrue(m.Success, $"GUID inválido em {meta}");
                Assert.IsTrue(guids.Add(m.Groups[1].Value), $"GUID duplicado em {meta}");
                if (checkSpritePng)
                    AssertValidRgbaPngAndSpriteMeta(full, metaTxt, relFromResources);
                if (checkClips)
                {
                    foreach (string clip in RequiredClips)
                        Assert.IsTrue(metaTxt.Contains($"name: {clip}"), $"Clipe '{clip}' ausente em {meta}");
                }
            }

            AssertFileAndMeta(sp.ModelResourcePath + ".fbx", checkClips: true, checkSizeGuard: true);
            AssertFileAndMeta(sp.PortraitResourcePath + ".png", checkSpritePng: true);
            AssertFileAndMeta(sp.SigilResourcePath + ".png", checkSpritePng: true);
            for (int s = 0; s < 3; s++)
                AssertFileAndMeta(sp.Skills[s].IconResourcePath + ".png", checkSpritePng: true);
        }

        [Test]
        public void StrategicMiniBossUiAssets_All25PngsExistWithValidRgbaAndSpriteMeta()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string uiRoot = Path.Combine(assetsRoot, "Resources", "Textures", "UI", "StrategicMiniBosses");
            Assert.IsTrue(Directory.Exists(uiRoot), $"Diretório ausente: {uiRoot}");

            string[] pngs = Directory.GetFiles(uiRoot, "*.png", SearchOption.AllDirectories);
            Assert.AreEqual(25, pngs.Length,
                $"Esperados exatamente 25 PNGs em StrategicMiniBosses (5 retratos + 15 ícones + 5 sigilos), encontrados {pngs.Length}.");

            var guids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string png in pngs)
            {
                string metaPath = png + ".meta";
                Assert.IsTrue(File.Exists(metaPath), $".meta ausente: {metaPath}");
                string metaTxt = File.ReadAllText(metaPath);
                var m = Regex.Match(metaTxt, @"^guid:\s*([0-9a-f]{32})", RegexOptions.Multiline);
                Assert.IsTrue(m.Success, $"GUID inválido em {metaPath}");
                Assert.IsTrue(guids.Add(m.Groups[1].Value), $"GUID duplicado em {metaPath}: {m.Groups[1].Value}");
                AssertValidRgbaPngAndSpriteMeta(png, metaTxt, Path.GetFileName(png));
            }
        }

        [Test]
        public void StrategicPlacements_IncludesQuarryHydra_AndAll5ResolveNonMistFallbackSigils()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string rulesPath = Path.Combine(assetsRoot, "Scripts", "Core", "Monsters", "StrategicMiniBossRules.cs");
            Assert.IsTrue(File.Exists(rulesPath), $"Arquivo ausente: {rulesPath}");
            string rulesSrc = File.ReadAllText(rulesPath);
            int valStart = rulesSrc.IndexOf("ValidateStrategicPlacements(", StringComparison.Ordinal);
            Assert.Greater(valStart, 0, "Método ValidateStrategicPlacements não encontrado.");
            int valEnd = rulesSrc.IndexOf("private static float FlatDist", valStart, StringComparison.Ordinal);
            Assert.Greater(valEnd, valStart, "Fim de ValidateStrategicPlacements não encontrado.");
            string valBody = rulesSrc.Substring(valStart, valEnd - valStart);
            Assert.IsTrue(
                valBody.Contains("AllCenarioAMiniBosses")
                || valBody.Contains("QuarryHydraPlacement")
                || valBody.Contains("IdHydraGeneral"),
                "ValidateStrategicPlacements deve validar também a Hidra da Pedreira (AllCenarioAMiniBosses / QuarryHydraPlacement).");

            var grid = KharDunCenarioAGridData.Build();
            Assert.IsTrue(StrategicMiniBossRules.ValidateStrategicPlacements(grid, out var errors),
                "Erros em ValidateStrategicPlacements:\n" + string.Join("\n", errors));

            string overlayPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "PlanetaryMonsterSkillUxOverlay.cs");
            Assert.IsTrue(File.Exists(overlayPath), $"Overlay ausente: {overlayPath}");
            string overlaySrc = File.ReadAllText(overlayPath);
            int fbStart = overlaySrc.IndexOf("ResolveFallbackSigilPath", StringComparison.Ordinal);
            Assert.Greater(fbStart, 0, "ResolveFallbackSigilPath não encontrado.");
            int fbEnd = overlaySrc.IndexOf("private static string CompactSkillLabel", fbStart, StringComparison.Ordinal);
            Assert.Greater(fbEnd, fbStart, "Fim de ResolveFallbackSigilPath não encontrado.");
            string fbBody = overlaySrc.Substring(fbStart, fbEnd - fbStart);

            PlanetaryMonsterSkillUxArchetype[] miniBossArchetypes =
            {
                PlanetaryMonsterSkillUxArchetype.MawCrownDevourer,
                PlanetaryMonsterSkillUxArchetype.TwinSkullOssuary,
                PlanetaryMonsterSkillUxArchetype.CrimsonScorpionArchon,
                PlanetaryMonsterSkillUxArchetype.VolcanicBasaltHound,
                PlanetaryMonsterSkillUxArchetype.TriHeadForgeHydra
            };

            foreach (var arch in miniBossArchetypes)
            {
                string caseToken = $"case PlanetaryMonsterSkillUxArchetype.{arch}:";
                int caseIdx = fbBody.IndexOf(caseToken, StringComparison.Ordinal);
                Assert.GreaterOrEqual(caseIdx, 0, $"ResolveFallbackSigilPath deve tratar explicitamente {arch}.");
                string after = fbBody.Substring(caseIdx + caseToken.Length);
                var retMatch = Regex.Match(after, @"return\s+([^;]+);");
                Assert.IsTrue(retMatch.Success, $"ResolveFallbackSigilPath não retorna sigilo válido para {arch}.");
                int defaultIdx = after.IndexOf("default:", StringComparison.Ordinal);
                Assert.IsTrue(defaultIdx < 0 || retMatch.Index < defaultIdx,
                    $"{arch} não pode cair em default: dentro de ResolveFallbackSigilPath.");
                string retExpr = retMatch.Groups[1].Value.Trim();
                Assert.AreNotEqual("PlanetaryMonsterCatalog.SigilMist", retExpr,
                    $"{arch} não deve usar fallback genérico SigilMist.");
                Assert.IsTrue(retExpr.Contains("Sigil"), $"{arch}: retorno inesperado '{retExpr}'.");
            }

            // Verifica zero shaders built-in proibidos ou _BLENDMODE_ADD ativo nos scripts de VFX de Mini-Boss
            string[] mbVfxFiles =
            {
                Path.Combine(assetsRoot, "Scripts", "Presentation", "KharDunWorldCombatController.StrategicMiniBosses.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "Vfx", "MonsterSkillVfxChoreographyController.cs")
            };
            var forbiddenShaderRx = new Regex(
                @"Shader\.Find\s*\(\s*""(Unlit/Transparent|Unlit/Color|Standard|Particles/Standard Unlit)""\s*\)",
                RegexOptions.Compiled);
            var blendAddRx = new Regex(@"EnableKeyword\s*\(\s*""_BLENDMODE_ADD""\s*\)", RegexOptions.Compiled);
            foreach (string file in mbVfxFiles)
            {
                Assert.IsTrue(File.Exists(file), $"Script VFX ausente: {file}");
                string code = StripCSharpLineComments(File.ReadAllText(file));
                Assert.IsFalse(forbiddenShaderRx.IsMatch(code),
                    $"{Path.GetFileName(file)} não pode usar fallback Built-In proibido em Shader.Find(...).");
                Assert.IsFalse(blendAddRx.IsMatch(code),
                    $"{Path.GetFileName(file)} não pode usar keyword obsoleta _BLENDMODE_ADD.");
            }
        }
    }
}
