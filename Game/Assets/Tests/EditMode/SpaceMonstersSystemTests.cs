using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Suite automatizada de auditoria e regras puras (Core EditMode, zero UnityEngine)
    /// para os 11 Monstros Espaciais Cosmicos, 33 habilidades unicas, 66 clipes FBX,
    /// 52 artes PNG de UI-UX, distribuicao aleatoria estratificada, anti-amontoamento
    /// e selecao justa de habilidades.
    /// </summary>
    public sealed class SpaceMonstersSystemTests
    {
        private static readonly string[] RequiredClipNames =
        {
            "Spawn", "Idle", "Move", "Attack", "Skill", "Death"
        };

        private static readonly string[] RequiredFrames =
        {
            "frame_sm_threat_castbar.png",
            "frame_sm_target_skills_tray.png",
            "frame_sm_portrait_bezel.png"
        };

        private static readonly string[] RequiredSigils =
        {
            "vfx_sm_sigil_abyssal.png",
            "vfx_sm_sigil_celestial.png",
            "vfx_sm_sigil_void.png",
            "vfx_sm_sigil_sakura.png",
            "vfx_sm_sigil_obsidian.png"
        };

        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate)) return Path.GetFullPath(candidate);
                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts"))) return Path.GetFullPath(direct);
                dir = Directory.GetParent(dir)?.FullName;
            }

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(baseDir); depth++)
            {
                string candidate = Path.Combine(baseDir, "Game", "Assets");
                if (Directory.Exists(candidate)) return Path.GetFullPath(candidate);
                baseDir = Directory.GetParent(baseDir)?.FullName;
            }

            return Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets"));
        }

        private static List<SpaceMonsterKeepOutZone> BuildRealisticKeepOutZones()
        {
            return new List<SpaceMonsterKeepOutZone>
            {
                // Sol central e orbita interna segura
                new SpaceMonsterKeepOutZone(CosmicVec3.Zero, 600f),
                // Hubs e planetas principais distribuidos pelo sistema
                new SpaceMonsterKeepOutZone(new CosmicVec3(2800f, 0f, 1200f), 420f),
                new SpaceMonsterKeepOutZone(new CosmicVec3(-3900f, 80f, 2400f), 460f),
                new SpaceMonsterKeepOutZone(new CosmicVec3(5600f, -120f, -3100f), 500f),
                new SpaceMonsterKeepOutZone(new CosmicVec3(-7200f, 140f, -4400f), 540f),
                new SpaceMonsterKeepOutZone(new CosmicVec3(9800f, 60f, 4200f), 520f),
                // 4 Buracos Negros profundos
                new SpaceMonsterKeepOutZone(new CosmicVec3(6500f, 220f, 6800f), 700f),
                new SpaceMonsterKeepOutZone(new CosmicVec3(-8400f, -180f, 5900f), 720f),
                new SpaceMonsterKeepOutZone(new CosmicVec3(-6100f, 250f, -8900f), 740f),
                new SpaceMonsterKeepOutZone(new CosmicVec3(10600f, -210f, -6400f), 760f)
            };
        }

        private static string ExtractGuidFromMeta(string metaPath)
        {
            foreach (string line in File.ReadLines(metaPath))
            {
                if (line.StartsWith("guid:", StringComparison.Ordinal))
                    return line.Substring(5).Trim();
            }
            return string.Empty;
        }

        private static void AssertValidRgbaPng(string fullPngPath, string label)
        {
            Assert.IsTrue(File.Exists(fullPngPath), $"PNG ausente: {fullPngPath}");
            long bytes = new FileInfo(fullPngPath).Length;
            Assert.Greater(bytes, 1024L, $"{label}: PNG <= 1 KB ({bytes} bytes).");

            byte[] header = new byte[26];
            using (var fs = File.OpenRead(fullPngPath))
            {
                int read = fs.Read(header, 0, header.Length);
                Assert.AreEqual(26, read, $"{label}: cabecalho PNG truncado.");
            }
            Assert.IsTrue(
                header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
                && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,
                $"{label}: assinatura PNG invalida.");
            uint width = (uint)((header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19]);
            uint height = (uint)((header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23]);
            byte colorType = header[25];
            Assert.Greater(width, 0u, $"{label}: largura PNG invalida.");
            Assert.Greater(height, 0u, $"{label}: altura PNG invalida.");
            Assert.AreEqual(6, colorType, $"{label}: PNG deve ser RGBA (color_type=6), obtido {colorType}.");
        }

        private static void AssertSpriteMeta(string metaPath, string label)
        {
            string metaTxt = File.ReadAllText(metaPath);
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

        private static string ExtractCaseBlock(string src, string enumTypeName, string caseName)
        {
            string token = $"case {enumTypeName}.{caseName}:";
            int start = src.IndexOf(token, StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, $"Case '{token}' nao encontrado.");
            int bodyStart = start + token.Length;
            int nextCase = src.IndexOf($"case {enumTypeName}.", bodyStart, StringComparison.Ordinal);
            int braceEnd = -1;
            int firstBrace = src.IndexOf('{', bodyStart);
            if (firstBrace >= 0 && (nextCase < 0 || firstBrace < nextCase))
            {
                int depth = 0;
                for (int i = firstBrace; i < src.Length; i++)
                {
                    if (src[i] == '{') depth++;
                    else if (src[i] == '}')
                    {
                        depth--;
                        if (depth == 0) { braceEnd = i + 1; break; }
                    }
                }
            }
            int end = braceEnd > bodyStart ? braceEnd : (nextCase > bodyStart ? nextCase : src.Length);
            return src.Substring(start, end - start);
        }

        private static List<(string[] args, string after)> ExtractArcCalls(string block)
        {
            var results = new List<(string[] args, string after)>();
            int searchIdx = 0;
            while (searchIdx < block.Length)
            {
                int callIdx = block.IndexOf(".Arc(", searchIdx, StringComparison.Ordinal);
                if (callIdx < 0) break;
                int openParen = callIdx + 4;
                int depth = 0;
                int closeParen = -1;
                for (int i = openParen; i < block.Length; i++)
                {
                    if (block[i] == '(') depth++;
                    else if (block[i] == ')')
                    {
                        depth--;
                        if (depth == 0) { closeParen = i; break; }
                    }
                }
                Assert.Greater(closeParen, openParen, "Chamada .Arc(...) sem parentese de fechamento.");
                string rawArgs = block.Substring(openParen + 1, closeParen - openParen - 1);
                var parts = new List<string>();
                int argStart = 0;
                int pDepth = 0;
                for (int i = 0; i < rawArgs.Length; i++)
                {
                    if (rawArgs[i] == '(') pDepth++;
                    else if (rawArgs[i] == ')') pDepth--;
                    else if (rawArgs[i] == ',' && pDepth == 0)
                    {
                        parts.Add(rawArgs.Substring(argStart, i - argStart).Trim());
                        argStart = i + 1;
                    }
                }
                parts.Add(rawArgs.Substring(argStart).Trim());

                int tailStart = closeParen + 1;
                int nextStroke = block.IndexOf(".Stroke(", tailStart, StringComparison.Ordinal);
                int nextFill = block.IndexOf(".Fill(", tailStart, StringComparison.Ordinal);
                int nextEnd = block.Length;
                if (nextStroke >= 0 && nextStroke < nextEnd) nextEnd = nextStroke;
                if (nextFill >= 0 && nextFill < nextEnd) nextEnd = nextFill;
                string after = block.Substring(tailStart, Math.Max(0, nextEnd - tailStart));

                results.Add((parts.ToArray(), after));
                searchIdx = closeParen + 1;
            }
            return results;
        }

        [Test]
        public void Catalog_HasAll11Species_And33UniqueSkills_WithValidStatsAndPaths()
        {
            var species = SpaceMonsterCatalog.AllSpecies;
            var allSkills = SpaceMonsterCatalog.AllSkills;

            Assert.AreEqual(11, species.Count, "O catalogo deve conter exatamente 11 especies espaciais.");
            Assert.AreEqual(33, allSkills.Count, "O catalogo deve conter exatamente 33 skills (3 por especie).");
            Assert.AreEqual(33, SpaceMonsterCatalog.TotalExpectedSpawnCount,
                "Populacao simultanea esperada: 3*4 (Normal) + 5*3 (Elite) + 3*2 (ApexBoss) = 33.");

            var seenSpecies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenSkills = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < species.Count; i++)
            {
                var def = species[i];
                Assert.IsNotNull(def);
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.SpeciesId), $"SpeciesId vazio no indice {i}.");
                Assert.IsTrue(seenSpecies.Add(def.SpeciesId), $"SpeciesId duplicado: {def.SpeciesId}");
                Assert.IsNotNull(SpaceMonsterCatalog.GetSpecies(def.SpeciesId));

                Assert.IsFalse(string.IsNullOrWhiteSpace(def.NamePt), $"{def.SpeciesId}: NamePt vazio.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.NameEn), $"{def.SpeciesId}: NameEn vazio.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.TitlePt), $"{def.SpeciesId}: TitlePt vazio.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.TitleEn), $"{def.SpeciesId}: TitleEn vazio.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.HabitatNotePt), $"{def.SpeciesId}: HabitatNotePt vazio.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.HabitatNoteEn), $"{def.SpeciesId}: HabitatNoteEn vazio.");

                Assert.Greater(def.MinLevel, 0, $"{def.SpeciesId}: MinLevel invalido.");
                Assert.GreaterOrEqual(def.MaxLevel, def.MinLevel, $"{def.SpeciesId}: MaxLevel < MinLevel.");
                Assert.Greater(def.MaxHp, 0f, $"{def.SpeciesId}: MaxHp deve ser positivo.");
                Assert.Greater(def.MaxBioShield, 0f, $"{def.SpeciesId}: MaxBioShield deve ser positivo.");
                Assert.Greater(def.ShieldRegenPerSec, 0f, $"{def.SpeciesId}: ShieldRegenPerSec deve ser positivo.");
                Assert.Greater(def.Attack, 0f, $"{def.SpeciesId}: Attack deve ser positivo.");
                Assert.Greater(def.SkillPower, 0f, $"{def.SpeciesId}: SkillPower deve ser positivo.");
                Assert.Greater(def.Defense, 0f, $"{def.SpeciesId}: Defense deve ser positivo.");
                Assert.Greater(def.MoveSpeed, 0f, $"{def.SpeciesId}: MoveSpeed deve ser positivo.");
                Assert.Greater(def.TurnRateRad, 0f, $"{def.SpeciesId}: TurnRateRad deve ser positivo.");
                Assert.Greater(def.ScaleMeters, 0f, $"{def.SpeciesId}: ScaleMeters deve ser positivo.");
                Assert.Greater(def.HitRadiusMeters, 0f, $"{def.SpeciesId}: HitRadiusMeters deve ser positivo.");
                Assert.Greater(def.SeparationRadiusMeters, def.HitRadiusMeters,
                    $"{def.SpeciesId}: SeparationRadiusMeters deve exceder HitRadiusMeters.");
                Assert.Greater(def.AggroRangeMeters, def.PreferredCombatRangeMeters,
                    $"{def.SpeciesId}: AggroRangeMeters deve exceder PreferredCombatRangeMeters.");
                Assert.GreaterOrEqual(def.MinZoneRadius, SpaceMonsterMovementRules.UniverseMinSpawnRadius,
                    $"{def.SpeciesId}: MinZoneRadius abaixo do limite do universo.");
                Assert.LessOrEqual(def.MaxZoneRadius, SpaceMonsterMovementRules.UniverseMaxSpawnRadius,
                    $"{def.SpeciesId}: MaxZoneRadius acima do limite do universo.");
                Assert.Greater(def.MaxZoneRadius, def.MinZoneRadius,
                    $"{def.SpeciesId}: MaxZoneRadius deve ser maior que MinZoneRadius.");

                Assert.IsFalse(string.IsNullOrWhiteSpace(def.ModelResourcePath), $"{def.SpeciesId}: ModelResourcePath vazio.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.PortraitResourcePath), $"{def.SpeciesId}: PortraitResourcePath vazio.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.SigilResourcePath), $"{def.SpeciesId}: SigilResourcePath vazio.");
                Assert.IsTrue(def.ModelResourcePath.StartsWith(SpaceMonsterCatalog.ModelsRoot + "/", StringComparison.Ordinal));
                Assert.IsTrue(def.PortraitResourcePath.StartsWith(SpaceMonsterCatalog.PortraitsRoot + "/", StringComparison.Ordinal));
                Assert.IsTrue(def.SigilResourcePath.StartsWith(SpaceMonsterCatalog.VfxRoot + "/", StringComparison.Ordinal));

                Assert.AreEqual(3, def.Skills.Count, $"{def.SpeciesId}: deve possuir exatamente 3 skills.");
                int ultimateCount = 0;
                for (int s = 0; s < def.Skills.Count; s++)
                {
                    var sk = def.GetSkill(s);
                    Assert.IsNotNull(sk);
                    Assert.AreEqual(s, sk.SlotIndex, $"{sk.SkillId}: SlotIndex incorreto.");
                    Assert.IsTrue(seenSkills.Add(sk.SkillId), $"SkillId duplicado: {sk.SkillId}");
                    Assert.IsNotNull(SpaceMonsterCatalog.GetSkill(sk.SkillId));
                    Assert.IsFalse(string.IsNullOrWhiteSpace(sk.NamePt), $"{sk.SkillId}: NamePt vazio.");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(sk.NameEn), $"{sk.SkillId}: NameEn vazio.");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(sk.DescriptionPt), $"{sk.SkillId}: DescriptionPt vazio.");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(sk.DescriptionEn), $"{sk.SkillId}: DescriptionEn vazio.");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(sk.CounterplayHintPt), $"{sk.SkillId}: CounterplayHintPt vazio.");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(sk.CounterplayHintEn), $"{sk.SkillId}: CounterplayHintEn vazio.");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(sk.IconResourcePath), $"{sk.SkillId}: IconResourcePath vazio.");
                    Assert.AreEqual($"{SpaceMonsterCatalog.SkillsRoot}/icon_{def.SpeciesId}_s{s + 1}", sk.IconResourcePath);
                    Assert.Greater(sk.CastTimeSec, 0f, $"{sk.SkillId}: CastTimeSec deve ser positivo.");
                    Assert.Greater(sk.CooldownSec, 0f, $"{sk.SkillId}: CooldownSec deve ser positivo.");
                    Assert.Greater(sk.RangeMeters, 0f, $"{sk.SkillId}: RangeMeters deve ser positivo.");
                    Assert.Greater(sk.DamageMultiplier, 0f, $"{sk.SkillId}: DamageMultiplier deve ser positivo.");
                    Assert.GreaterOrEqual(sk.ShieldPierce01, 0f);
                    Assert.LessOrEqual(sk.ShieldPierce01, 1f);
                    if (sk.IsUltimate) ultimateCount++;
                }
                Assert.AreEqual(1, ultimateCount, $"{def.SpeciesId}: deve ter exatamente 1 skill Ultimate.");
            }

            Assert.AreEqual(33, seenSkills.Count, "Devem existir 33 SkillIds unicos.");

            var codexEntries = MonsterBestiaryCodex.SpaceMonsterCodexEntries;
            Assert.AreEqual(11, codexEntries.Count, "MonsterBestiaryCodex.SpaceMonsterCodexEntries deve conter 11 entradas.");
            foreach (var def in species)
            {
                var entry = MonsterBestiaryCodex.GetSpaceMonster(def.SpeciesId);
                Assert.IsNotNull(entry, $"Entrada ausente no codex para {def.SpeciesId}.");
            }

            foreach (SpaceMonsterThreatTier tier in Enum.GetValues(typeof(SpaceMonsterThreatTier)))
            {
                string pt = SpaceMonsterCatalog.FormatThreatLabel(tier, true);
                string en = SpaceMonsterCatalog.FormatThreatLabel(tier, false);
                Assert.IsFalse(string.IsNullOrWhiteSpace(pt));
                Assert.IsFalse(string.IsNullOrWhiteSpace(en));
                Assert.AreNotEqual(pt, en, $"FormatThreatLabel deve localizar PT vs EN para {tier}.");
            }

            foreach (SpaceMonsterStatusEffect eff in Enum.GetValues(typeof(SpaceMonsterStatusEffect)))
            {
                string pt = SpaceMonsterCatalog.FormatStatusLabel(eff, true);
                string en = SpaceMonsterCatalog.FormatStatusLabel(eff, false);
                Assert.IsFalse(string.IsNullOrWhiteSpace(pt));
                Assert.IsFalse(string.IsNullOrWhiteSpace(en));
                Assert.AreNotEqual(pt, en, $"FormatStatusLabel deve localizar PT vs EN para {eff}.");
            }
        }

        [Test]
        public void AssetsOnDisk_All11Fbxs_66MetaClips_33SkillIcons_11Portraits_8UiArt_ExistWithUniqueGuids()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");
            Assert.IsTrue(Directory.Exists(resourcesRoot), $"Pasta Resources nao encontrada em '{resourcesRoot}'.");

            var species = SpaceMonsterCatalog.AllSpecies;
            Assert.AreEqual(11, species.Count);

            var metaGuids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            string RegisterMeta(string assetPath)
            {
                string metaPath = assetPath + ".meta";
                Assert.IsTrue(File.Exists(metaPath), $".meta ausente: {metaPath}");
                string guid = ExtractGuidFromMeta(metaPath);
                Assert.IsTrue(Regex.IsMatch(guid, "^[0-9a-fA-F]{32}$"), $"GUID invalido em {metaPath}: '{guid}'");
                if (metaGuids.TryGetValue(guid, out string existing))
                    Assert.Fail($"GUID duplicado '{guid}' entre '{existing}' e '{metaPath}'.");
                metaGuids[guid] = metaPath;
                return metaPath;
            }

            int totalClipsVerified = 0;
            for (int i = 0; i < species.Count; i++)
            {
                var def = species[i];
                string fbxPath = Path.Combine(resourcesRoot, def.ModelResourcePath.Replace('/', Path.DirectorySeparatorChar) + ".fbx");
                Assert.IsTrue(File.Exists(fbxPath), $"FBX ausente: {fbxPath}");
                long fbxBytes = new FileInfo(fbxPath).Length;
                Assert.Greater(fbxBytes, 500L * 1024L, $"{def.SpeciesId}: FBX menor que 500 KB ({fbxBytes} bytes).");
                RegisterMeta(fbxPath);

                string metaText = File.ReadAllText(fbxPath + ".meta");
                Assert.IsTrue(Regex.IsMatch(metaText, @"^\s*animationType:\s*2\s*$", RegexOptions.Multiline),
                    $"{def.SpeciesId}: .fbx.meta deve conter animationType: 2 (Generic).");
                Assert.IsTrue(Regex.IsMatch(metaText, @"^\s*importAnimation:\s*1\s*$", RegexOptions.Multiline),
                    $"{def.SpeciesId}: .fbx.meta deve conter importAnimation: 1.");

                int clipStart = metaText.IndexOf("clipAnimations:", StringComparison.Ordinal);
                Assert.GreaterOrEqual(clipStart, 0, $"{def.SpeciesId}: secao clipAnimations ausente em .fbx.meta.");
                string clipSection = metaText.Substring(clipStart);

                var parsedClips = new Dictionary<string, int>(StringComparer.Ordinal);
                var nameMatches = Regex.Matches(clipSection, @"^\s*name:\s*([A-Za-z0-9_]+)\s*$", RegexOptions.Multiline);
                for (int m = 0; m < nameMatches.Count; m++)
                {
                    string clipName = nameMatches[m].Groups[1].Value;
                    int blockStart = nameMatches[m].Index;
                    int blockEnd = (m + 1 < nameMatches.Count) ? nameMatches[m + 1].Index : clipSection.Length;
                    string block = clipSection.Substring(blockStart, blockEnd - blockStart);
                    var loopMatch = Regex.Match(block, @"^\s*loopTime:\s*(\d+)\s*$", RegexOptions.Multiline);
                    Assert.IsTrue(loopMatch.Success, $"{def.SpeciesId}/{clipName}: loopTime ausente.");
                    parsedClips[clipName] = int.Parse(loopMatch.Groups[1].Value);
                }

                for (int c = 0; c < RequiredClipNames.Length; c++)
                {
                    string reqClip = RequiredClipNames[c];
                    Assert.IsTrue(parsedClips.ContainsKey(reqClip), $"{def.SpeciesId}: clip '{reqClip}' ausente em .fbx.meta.");
                    if (reqClip == "Idle" || reqClip == "Move")
                        Assert.AreEqual(1, parsedClips[reqClip], $"{def.SpeciesId}/{reqClip}: deve ter loopTime: 1.");
                    totalClipsVerified++;
                }

                // Retrato PNG
                string portraitPath = Path.Combine(resourcesRoot, def.PortraitResourcePath.Replace('/', Path.DirectorySeparatorChar) + ".png");
                AssertValidRgbaPng(portraitPath, $"{def.SpeciesId} portrait");
                string portraitMeta = RegisterMeta(portraitPath);
                AssertSpriteMeta(portraitMeta, $"{def.SpeciesId} portrait");

                // 3 icones de skill PNG
                for (int s = 0; s < def.Skills.Count; s++)
                {
                    string iconPath = Path.Combine(resourcesRoot, def.Skills[s].IconResourcePath.Replace('/', Path.DirectorySeparatorChar) + ".png");
                    AssertValidRgbaPng(iconPath, def.Skills[s].SkillId);
                    string iconMeta = RegisterMeta(iconPath);
                    AssertSpriteMeta(iconMeta, def.Skills[s].SkillId);
                }
            }
            Assert.AreEqual(66, totalClipsVerified, "Devem existir 66 clipes explicitos (11 x 6) nos .fbx.meta.");

            // 3 molduras + 5 sigilos VFX
            string framesDir = Path.Combine(resourcesRoot, SpaceMonsterCatalog.FramesRoot.Replace('/', Path.DirectorySeparatorChar));
            foreach (string frameFile in RequiredFrames)
            {
                string full = Path.Combine(framesDir, frameFile);
                AssertValidRgbaPng(full, frameFile);
                string fMeta = RegisterMeta(full);
                AssertSpriteMeta(fMeta, frameFile);
            }

            string vfxDir = Path.Combine(resourcesRoot, SpaceMonsterCatalog.VfxRoot.Replace('/', Path.DirectorySeparatorChar));
            foreach (string sigilFile in RequiredSigils)
            {
                string full = Path.Combine(vfxDir, sigilFile);
                AssertValidRgbaPng(full, sigilFile);
                string sMeta = RegisterMeta(full);
                AssertSpriteMeta(sMeta, sigilFile);
            }

            Assert.AreEqual(52,
                Directory.GetFiles(Path.Combine(resourcesRoot, "Textures", "UI", "SpaceMonsters"), "*.png", SearchOption.AllDirectories).Length,
                "Devem existir exatamente 52 PNGs de UI em SpaceMonsters (3 frames + 5 sigils + 11 portraits + 33 skills).");

            // Texturas 3D dos monstros, USS e scripts C# novos
            string texDir = Path.Combine(resourcesRoot, SpaceMonsterCatalog.TexturesRoot.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(Directory.Exists(texDir), $"Pasta de texturas 3D ausente: {texDir}");
            foreach (string png in Directory.GetFiles(texDir, "*.png", SearchOption.AllDirectories))
                RegisterMeta(png);

            string[] extraAssets =
            {
                Path.Combine(resourcesRoot, "UI", "SpaceMonsterSkillUx.uss"),
                Path.Combine(assetsRoot, "Scripts", "Core", "Cosmos", "SpaceMonsterCatalog.cs"),
                Path.Combine(assetsRoot, "Scripts", "Core", "Cosmos", "SpaceMonsterMovementRules.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "Cosmos", "SpaceMonsterAnimationDriver.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "SpaceFlightWorld3DController.SpaceMonsters.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "SpaceMonsterSkillUxOverlay.cs"),
                Path.Combine(assetsRoot, "Tests", "EditMode", "SpaceMonstersSystemTests.cs")
            };
            foreach (string extra in extraAssets)
            {
                Assert.IsTrue(File.Exists(extra), $"Arquivo obrigatorio ausente: {extra}");
                RegisterMeta(extra);
            }

            Assert.GreaterOrEqual(metaGuids.Count, 11 + 11 + 33 + 8 + 7, "Total inesperado de assets verificados com GUID unico.");
        }

        [Test]
        public void UniverseSpawner_DistributesAll11SpeciesRandomly_RespectsKeepOuts_AndNeverClumps()
        {
            var keepOuts = BuildRealisticKeepOutZones();
            var playerStart = new CosmicVec3(2800f, 0f, 1950f);
            int[] seeds = { 101, 2027, 424242, -98765, 777777 };

            var layoutSignatures = new HashSet<string>(StringComparer.Ordinal);

            for (int sIdx = 0; sIdx < seeds.Length; sIdx++)
            {
                int seed = seeds[sIdx];
                var spawns = SpaceMonsterMovementRules.GenerateInitialUniverseSpawns(seed, keepOuts, playerStart);

                Assert.AreEqual(33, spawns.Count, $"Seed {seed}: deve gerar exatamente 33 spawns.");

                var speciesCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < spawns.Count; i++)
                {
                    var sp = spawns[i];
                    var def = SpaceMonsterCatalog.GetSpecies(sp.SpeciesId);
                    Assert.IsNotNull(def, $"Seed {seed}: especie desconhecida {sp.SpeciesId}.");

                    speciesCounts.TryGetValue(sp.SpeciesId, out int c);
                    speciesCounts[sp.SpeciesId] = c + 1;

                    Assert.GreaterOrEqual(sp.Level, def.MinLevel);
                    Assert.LessOrEqual(sp.Level, def.MaxLevel);
                    Assert.LessOrEqual(Math.Abs(sp.Position.Y), SpaceMonsterMovementRules.MaxVerticalOffsetMeters + 0.01f);

                    float playerDist = CosmicVec3.Distance(sp.Position, playerStart);
                    Assert.GreaterOrEqual(playerDist, SpaceMonsterMovementRules.InitialPlayerClearanceMeters - 0.01f,
                        $"Seed {seed}: monstro {sp.SpeciesId} spawnou muito perto do jogador ({playerDist:F1}m).");

                    for (int k = 0; k < keepOuts.Count; k++)
                    {
                        float d = CosmicVec3.Distance(sp.Position, keepOuts[k].Center);
                        float reqKeepOut = keepOuts[k].Radius + SpaceMonsterMovementRules.KeepOutClearanceMargin * 0.5f;
                        Assert.GreaterOrEqual(d, reqKeepOut - 0.01f,
                            $"Seed {seed}: monstro {sp.SpeciesId} violou keep-out {k} (dist={d:F1}m < {reqKeepOut:F1}m).");
                    }

                    for (int j = i + 1; j < spawns.Count; j++)
                    {
                        float pairDist = CosmicVec3.Distance(sp.Position, spawns[j].Position);
                        Assert.GreaterOrEqual(pairDist, SpaceMonsterMovementRules.MinPairwiseSpawnDistanceFloor - 0.01f,
                            $"Seed {seed}: par ({sp.SpeciesId}, {spawns[j].SpeciesId}) spawnou proximo demais ({pairDist:F1}m).");
                    }
                }

                Assert.AreEqual(11, speciesCounts.Count, $"Seed {seed}: todas as 11 especies devem estar presentes.");
                foreach (var def in SpaceMonsterCatalog.AllSpecies)
                {
                    int expected = SpaceMonsterCatalog.GetSpawnCountForSpecies(def);
                    Assert.AreEqual(expected, speciesCounts[def.SpeciesId],
                        $"Seed {seed}: contagem incorreta para {def.SpeciesId}.");
                }

                string sig = $"{spawns[0].Position.X:F1},{spawns[0].Position.Z:F1}|{spawns[15].Position.X:F1},{spawns[15].Position.Z:F1}|{spawns[32].Position.X:F1},{spawns[32].Position.Z:F1}";
                Assert.IsTrue(layoutSignatures.Add(sig), $"Seed {seed} gerou layout identico a outra seed.");
            }
        }

        [Test]
        public void AntiClumpingLocomotion_PreventsStackingOver600Ticks_EvenUnderConvergentAggro()
        {
            var keepOuts = new List<SpaceMonsterKeepOutZone>
            {
                new SpaceMonsterKeepOutZone(CosmicVec3.Zero, 600f),
                new SpaceMonsterKeepOutZone(new CosmicVec3(6500f, 0f, 1200f), 450f)
            };

            var target = new CosmicVec3(4200f, 0f, 0f);
            var species = SpaceMonsterCatalog.AllSpecies;
            const int count = 12;

            var states = new SpaceMonsterLocomotionState[count];
            var positions = new CosmicVec3[count];
            var sepRadii = new float[count];

            for (int i = 0; i < count; i++)
            {
                var def = species[i % species.Count];
                float angle = (i / (float)count) * 6.2831853f;
                float r = 120f + (i % 3) * 35f;
                var startPos = target + new CosmicVec3((float)Math.Cos(angle) * r, (i % 2 == 0 ? 15f : -15f), (float)Math.Sin(angle) * r);

                states[i] = new SpaceMonsterLocomotionState
                {
                    Position = startPos,
                    Velocity = CosmicVec3.Zero,
                    Forward = (target - startPos).Normalized,
                    WanderTarget = startPos,
                    WanderTimer = 2f,
                    BobPhase = i * 0.5f,
                    SeparationRadius = def.SeparationRadiusMeters,
                    MaxSpeed = def.MoveSpeed,
                    TurnRateRad = def.TurnRateRad,
                    MinZoneRadius = def.MinZoneRadius,
                    MaxZoneRadius = def.MaxZoneRadius,
                    InCombat = true,
                    CombatTargetPos = target,
                    PreferredCombatRange = def.PreferredCombatRangeMeters
                };
                positions[i] = startPos;
                sepRadii[i] = def.SeparationRadiusMeters;
            }

            uint rng = 0x13572468u;
            const float dt = 0.05f;
            int minRatioTick = 0;
            float worstRatio = float.MaxValue;

            for (int tick = 0; tick < 600; tick++)
            {
                for (int i = 0; i < count; i++)
                    positions[i] = states[i].Position;

                for (int i = 0; i < count; i++)
                {
                    CosmicVec3 antiClump = SpaceMonsterMovementRules.ComputeAntiClumpRepulsion(i, positions, sepRadii);
                    SpaceMonsterMovementRules.StepMonsterLocomotion(ref states[i], dt, antiClump, keepOuts, ref rng);
                }

                for (int i = 0; i < count; i++)
                    positions[i] = states[i].Position;

                SpaceMonsterMovementRules.EnforcePairwiseSeparation(positions, sepRadii);

                for (int i = 0; i < count; i++)
                    states[i].Position = positions[i];

                for (int i = 0; i < count; i++)
                {
                    for (int k = 0; k < keepOuts.Count; k++)
                    {
                        float d = CosmicVec3.Distance(states[i].Position, keepOuts[k].Center);
                        Assert.GreaterOrEqual(d, keepOuts[k].Radius,
                            $"Tick {tick}: monstro {i} penetrou keep-out {k} (dist={d:F1}m < {keepOuts[k].Radius:F1}m).");
                    }

                    for (int j = i + 1; j < count; j++)
                    {
                        float minAllowed = 0.95f * (sepRadii[i] + sepRadii[j]);
                        float dist = CosmicVec3.Distance(states[i].Position, states[j].Position);
                        float ratio = dist / (sepRadii[i] + sepRadii[j]);
                        if (ratio < worstRatio)
                        {
                            worstRatio = ratio;
                            minRatioTick = tick;
                        }
                        Assert.GreaterOrEqual(dist, minAllowed,
                            $"Tick {tick}: sobreposicao entre monstros {i} e {j} (dist={dist:F1}m < {minAllowed:F1}m).");
                    }
                }
            }

            Assert.GreaterOrEqual(worstRatio, 0.95f,
                $"Pior razao de separacao ({worstRatio:F3} no tick {minRatioTick}) abaixo de 0.95.");
        }

        [Test]
        public void SkillSelector_RotatesAll3Skills_RespectsCooldowns_AndLimitsSimultaneousTelegraphs()
        {
            var dragon = SpaceMonsterCatalog.GetSpecies("sm_cosmic_dragon");
            Assert.IsNotNull(dragon);
            uint rng = 0xCAFEBABEu;

            // 1) Trava de fairness: se outro monstro ja esta conjurando telegraph, nunca inicia outro
            float[] allReady = { 0f, 0f, 0f };
            int blocked = SpaceMonsterMovementRules.SelectNextReadySkill(
                dragon, hpRatio01: 0.20f, distToPlayer: 200f, allReady, anotherMonsterIsTelegraphing: true, ref rng);
            Assert.AreEqual(-1, blocked, "Fairness telegraph gate deve bloquear conjuracao simultanea.");

            // 2) Cooldown gating: todos em recarga -> -1
            float[] allCd = { 5f, 3f, 8f };
            Assert.AreEqual(-1, SpaceMonsterMovementRules.SelectNextReadySkill(
                dragon, 0.5f, 200f, allCd, false, ref rng));

            // 3) Somente slot 1 pronto -> deve selecionar slot 1
            float[] onlyS2 = { 4f, 0f, 9f };
            Assert.AreEqual(1, SpaceMonsterMovementRules.SelectNextReadySkill(
                dragon, 0.25f, 300f, onlyS2, false, ref rng));

            // 4) Range gating: fora do alcance de todas as skills -> -1
            float farDist = Math.Max(dragon.Skills[0].RangeMeters, Math.Max(dragon.Skills[1].RangeMeters, dragon.Skills[2].RangeMeters)) + 250f;
            Assert.AreEqual(-1, SpaceMonsterMovementRules.SelectNextReadySkill(
                dragon, 0.25f, farDist, allReady, false, ref rng));

            // Range gating parcial: distancia entre alcance da Ultimate (760m) e s1 (900m) exclui s3
            Assert.GreaterOrEqual(dragon.Skills[0].RangeMeters, 890f);
            float midDist = 830f; // dentro de s1/s2, fora de s3 (760m)
            for (int t = 0; t < 20; t++)
            {
                int pick = SpaceMonsterMovementRules.SelectNextReadySkill(
                    dragon, 0.15f, midDist, allReady, false, ref rng);
                Assert.AreNotEqual(2, pick, "Nao deve escolher Ultimate s3 fora do alcance.");
                Assert.IsTrue(pick == 0 || pick == 1);
            }

            // 5) Priorizacao de Ultimate (s3) quando HP <= 35% (deterministico) e maioria quando HP <= 65%
            Assert.AreEqual(2, SpaceMonsterMovementRules.SelectNextReadySkill(
                dragon, 0.30f, 300f, allReady, false, ref rng), "HP <= 35% deve priorizar Ultimate s3.");

            int ultPicksLow = 0;
            uint rngStat = 0x55AA55AAu;
            for (int t = 0; t < 200; t++)
            {
                int pick = SpaceMonsterMovementRules.SelectNextReadySkill(
                    dragon, 0.55f, 300f, allReady, false, ref rngStat);
                if (pick == 2) ultPicksLow++;
            }
            Assert.Greater(ultPicksLow, 100, $"HP <= 65% deve priorizar s3 na maioria dos casos (obtido {ultPicksLow}/200).");

            // 6) Rotacao completa seleciona todas as 3 skills (s1, s2, s3)
            var usedSlots = new HashSet<int>();
            float[] cds = { 0f, 0f, 0f };
            uint rngRot = 0x12345678u;
            for (int step = 0; step < 80; step++)
            {
                int chosen = SpaceMonsterMovementRules.SelectNextReadySkill(
                    dragon, step % 3 == 0 ? 0.50f : 0.90f, 300f, cds, false, ref rngRot);
                if (chosen >= 0)
                {
                    usedSlots.Add(chosen);
                    cds[chosen] = dragon.Skills[chosen].CooldownSec;
                }
                for (int i = 0; i < 3; i++)
                    cds[i] = Math.Max(0f, cds[i] - 2.0f);
            }
            Assert.IsTrue(usedSlots.Contains(0) && usedSlots.Contains(1) && usedSlots.Contains(2),
                "A rotacao de skills deve utilizar todas as 3 habilidades (s1, s2, s3).");
        }

        [Test]
        public void RespawnPicker_FindsFreshSeparatedCoordinates()
        {
            var keepOuts = BuildRealisticKeepOutZones();
            var playerPos = new CosmicVec3(4500f, 0f, -1200f);
            var initial = SpaceMonsterMovementRules.GenerateInitialUniverseSpawns(9090, keepOuts, playerPos);

            var existingPos = new List<CosmicVec3>(initial.Count);
            var existingSep = new List<float>(initial.Count);
            for (int i = 0; i < initial.Count; i++)
            {
                existingPos.Add(initial[i].Position);
                existingSep.Add(SpaceMonsterCatalog.GetSpecies(initial[i].SpeciesId).SeparationRadiusMeters);
            }

            string[] sampleSpecies = { "sm_alien_fish", "sm_whale_veil", "sm_sakura_dragon", "sm_cosmic_dragon" };
            for (int i = 0; i < sampleSpecies.Length; i++)
            {
                var def = SpaceMonsterCatalog.GetSpecies(sampleSpecies[i]);
                Assert.IsNotNull(def);

                bool ok = SpaceMonsterMovementRules.TryPickRespawnPosition(
                    seed: 5500 + i * 77,
                    species: def,
                    keepOutZones: keepOuts,
                    existingMonsterPositions: existingPos,
                    existingSepRadii: existingSep,
                    playerPos: playerPos,
                    out CosmicVec3 respawnPos);

                Assert.IsTrue(ok, $"Falha ao escolher respawn valido para {def.SpeciesId}.");

                float distPlayer = CosmicVec3.Distance(respawnPos, playerPos);
                Assert.GreaterOrEqual(distPlayer, SpaceMonsterMovementRules.RespawnPlayerClearanceMeters - 0.01f,
                    $"{def.SpeciesId}: respawn proximo demais do jogador ({distPlayer:F1}m).");

                float rHoriz = (float)Math.Sqrt(respawnPos.X * respawnPos.X + respawnPos.Z * respawnPos.Z);
                Assert.GreaterOrEqual(rHoriz, def.MinZoneRadius - 0.01f);
                Assert.LessOrEqual(rHoriz, def.MaxZoneRadius + 0.01f);

                for (int k = 0; k < keepOuts.Count; k++)
                {
                    float d = CosmicVec3.Distance(respawnPos, keepOuts[k].Center);
                    Assert.GreaterOrEqual(d, keepOuts[k].Radius + SpaceMonsterMovementRules.KeepOutClearanceMargin - 0.01f,
                        $"{def.SpeciesId}: respawn violou keep-out {k}.");
                }

                for (int j = 0; j < existingPos.Count; j++)
                {
                    float pairDist = CosmicVec3.Distance(respawnPos, existingPos[j]);
                    float minSep = def.SeparationRadiusMeters + existingSep[j];
                    Assert.GreaterOrEqual(pairDist, minSep - 0.01f,
                        $"{def.SpeciesId}: respawn proximo demais do monstro existente {j} ({pairDist:F1}m < {minSep:F1}m).");
                }

                existingPos.Add(respawnPos);
                existingSep.Add(def.SeparationRadiusMeters);
            }
        }

        [Test]
        public void SpaceVfxAndAnimationScripts_HaveZeroForbiddenBuiltInShaders_AndZeroObsoleteBlendModeAdd()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string[] shaderScripts =
            {
                Path.Combine(assetsRoot, "Scripts", "Presentation", "SpaceFlightWorld3DController.SpaceMonsters.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "Cosmos", "SpaceMonsterAnimationDriver.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "SpaceMonsterSkillUxOverlay.cs")
            };
            string[] blendKeywordScripts =
            {
                Path.Combine(assetsRoot, "Scripts", "Presentation", "SpaceFlightWorld3DController.SpaceMonsters.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "SpaceFlightWorld3DController.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "Cosmos", "SpaceMonsterAnimationDriver.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "SpaceMonsterSkillUxOverlay.cs")
            };

            var forbiddenShaderRx = new Regex(
                @"Shader\.Find\s*\(\s*""(Unlit/Transparent|Unlit/Color|Standard|Particles/Standard Unlit)""\s*\)",
                RegexOptions.Compiled);
            var blendAddEnableRx = new Regex(@"EnableKeyword\s*\(\s*""_BLENDMODE_ADD""\s*\)", RegexOptions.Compiled);
            var violations = new List<string>();

            foreach (string file in shaderScripts)
            {
                Assert.IsTrue(File.Exists(file), $"Script VFX espacial ausente: {file}");
                string code = StripCSharpLineComments(File.ReadAllText(file));
                foreach (Match m in forbiddenShaderRx.Matches(code))
                    violations.Add($"{Path.GetFileName(file)}: {m.Value}");
            }

            foreach (string file in blendKeywordScripts)
            {
                Assert.IsTrue(File.Exists(file), $"Script espacial ausente: {file}");
                string code = StripCSharpLineComments(File.ReadAllText(file));
                foreach (Match m in blendAddEnableRx.Matches(code))
                    violations.Add($"{Path.GetFileName(file)}: {m.Value}");
            }

            Assert.IsEmpty(violations,
                "Encontrados shaders Built-In proibidos ou EnableKeyword(\"_BLENDMODE_ADD\") em scripts espaciais:\n"
                + string.Join("\n", violations));
        }

        [Test]
        public void SpaceSkillUxOverlay_CelestialFeatherAndAllArcs_HaveNoInvertedOrUnclosedArcs()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string overlayPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "SpaceMonsterSkillUxOverlay.cs");
            Assert.IsTrue(File.Exists(overlayPath), $"Overlay espacial ausente: {overlayPath}");
            string src = StripCSharpLineComments(File.ReadAllText(overlayPath));

            var violations = new List<string>();

            // 1) CelestialFeather deve especificar ArcDirection ao desenhar a asa esquerda invertida (baseDeg -> baseDeg - 46f)
            string cfBlock = ExtractCaseBlock(src, "SpaceMonsterSkillUxArchetype", "CelestialFeather");
            string cfCompact = Regex.Replace(cfBlock, @"\s+", "");
            bool hasNegativeWingOffset = cfCompact.Contains(":-46f") || cfCompact.Contains("-46f");
            foreach (var (args, _) in ExtractArcCalls(cfBlock))
            {
                if (args.Length >= 4 && !(args[2] == "0f" && args[3] == "360f"))
                {
                    if (args.Length < 5 && hasNegativeWingOffset)
                        violations.Add("CelestialFeather: Arc() usa angulo invertido sem ArcDirection explicito.");
                }
            }

            // 2) Todo arco 0f..360f em SpaceMonsterSkillUxOverlay.cs deve fechar com ClosePath() antes de Stroke()/Fill()
            foreach (var (args, after) in ExtractArcCalls(src))
            {
                if (args.Length >= 4 && args[2] == "0f" && args[3] == "360f" && !after.Contains("ClosePath("))
                    violations.Add($"SpaceMonsterSkillUxOverlay: Arc({string.Join(", ", args)}) sem ClosePath() antes de Stroke()/Fill().");
            }

            Assert.IsEmpty(violations,
                "Encontrados problemas de Painter2D.Arc em SpaceMonsterSkillUxOverlay.cs:\n"
                + string.Join("\n", violations));
        }

        [Test]
        public void LeashConstantsAndDefaultState_MatchContractAndCatalogBounds()
        {
            Assert.AreEqual(1.85f, SpaceMonsterMovementRules.DefaultHomeLeashFactor, 0.0001f);
            Assert.AreEqual(900f, SpaceMonsterMovementRules.MinHomeLeashRadiusMeters, 0.0001f);
            Assert.AreEqual(1950f, SpaceMonsterMovementRules.MaxHomeLeashRadiusMeters, 0.0001f);
            Assert.AreEqual(1.15f, SpaceMonsterMovementRules.ReturnToHomeSpeedMultiplier, 0.0001f);
            Assert.AreEqual(140f, SpaceMonsterMovementRules.ReturnArriveRadiusMinMeters, 0.0001f);
            Assert.AreEqual(0.25f, SpaceMonsterMovementRules.ReturnArriveRadiusFactor, 0.0001f);
            Assert.AreEqual(1.65f, SpaceMonsterMovementRules.CombatDisengageRangeFactor, 0.0001f);
            Assert.AreEqual(2.4f, SpaceMonsterMovementRules.MaxHomingAgeSec, 0.0001f);
            Assert.AreEqual(1.10f, SpaceMonsterMovementRules.MaxHomingRangeFactor, 0.0001f);
            Assert.AreEqual(1.15f, SpaceMonsterMovementRules.MaxTravelRangeFactor, 0.0001f);
            Assert.AreEqual(-0.15f, SpaceMonsterMovementRules.HomingBreakDotThreshold, 0.0001f);
            Assert.AreEqual(0.45f, SpaceMonsterMovementRules.HomingBreakMinAgeSec, 0.0001f);
            Assert.AreEqual(4.0f, SpaceMonsterMovementRules.DisengageReaggroCooldownSec, 0.0001f);

            Assert.Greater(SpaceMonsterMovementRules.MaxHomeLeashRadiusMeters, SpaceMonsterMovementRules.MinHomeLeashRadiusMeters);
            Assert.Greater(SpaceMonsterMovementRules.ReturnToHomeSpeedMultiplier, 1f);
            Assert.Greater(SpaceMonsterMovementRules.CombatDisengageRangeFactor, 1f);
            Assert.GreaterOrEqual(SpaceMonsterMovementRules.MaxTravelRangeFactor, SpaceMonsterMovementRules.MaxHomingRangeFactor);
            Assert.Greater(SpaceMonsterMovementRules.MaxHomingAgeSec, SpaceMonsterMovementRules.HomingBreakMinAgeSec);

            var defaultState = new SpaceMonsterLocomotionState();
            Assert.AreEqual(0f, defaultState.HomePosition.X);
            Assert.AreEqual(0f, defaultState.HomePosition.Y);
            Assert.AreEqual(0f, defaultState.HomePosition.Z);
            Assert.AreEqual(0f, defaultState.MaxLeashRadius);
            Assert.IsFalse(defaultState.IsReturningHome);
        }

        [Test]
        public void ComputeHomeLeashRadius_ClampsToExpectedBounds_ForExtremesAndAllSpecies()
        {
            Assert.AreEqual(900f, SpaceMonsterMovementRules.ComputeHomeLeashRadius(-50f), 0.001f);
            Assert.AreEqual(900f, SpaceMonsterMovementRules.ComputeHomeLeashRadius(0f), 0.001f);
            Assert.AreEqual(900f, SpaceMonsterMovementRules.ComputeHomeLeashRadius(200f), 0.001f);
            Assert.AreEqual(900f, SpaceMonsterMovementRules.ComputeHomeLeashRadius(480f), 0.001f);

            Assert.AreEqual(962f, SpaceMonsterMovementRules.ComputeHomeLeashRadius(520f), 0.001f);
            Assert.AreEqual(1332f, SpaceMonsterMovementRules.ComputeHomeLeashRadius(720f), 0.001f);
            Assert.AreEqual(1480f, SpaceMonsterMovementRules.ComputeHomeLeashRadius(800f), 0.001f);
            Assert.AreEqual(1850f, SpaceMonsterMovementRules.ComputeHomeLeashRadius(1000f), 0.001f);

            Assert.AreEqual(1950f, SpaceMonsterMovementRules.ComputeHomeLeashRadius(1060f), 0.001f);
            Assert.AreEqual(1950f, SpaceMonsterMovementRules.ComputeHomeLeashRadius(1120f), 0.001f);
            Assert.AreEqual(1950f, SpaceMonsterMovementRules.ComputeHomeLeashRadius(5000f), 0.001f);

            var species = SpaceMonsterCatalog.AllSpecies;
            for (int i = 0; i < species.Count; i++)
            {
                var def = species[i];
                float leash = SpaceMonsterMovementRules.ComputeHomeLeashRadius(def.AggroRangeMeters);
                Assert.GreaterOrEqual(leash, SpaceMonsterMovementRules.MinHomeLeashRadiusMeters,
                    $"{def.SpeciesId}: leash abaixo do minimo.");
                Assert.LessOrEqual(leash, SpaceMonsterMovementRules.MaxHomeLeashRadiusMeters,
                    $"{def.SpeciesId}: leash acima do maximo.");
                Assert.Greater(leash, def.AggroRangeMeters,
                    $"{def.SpeciesId}: leash deve exceder AggroRangeMeters.");
            }
        }

        [Test]
        public void ShouldDisengageByLeash_EnforcesHomeRadiusAndTargetRange_AndRespectsDisabledFlags()
        {
            var home = new CosmicVec3(4000f, 50f, -1000f);
            const float maxLeash = 1200f;
            const float aggroRange = 700f;
            float disengageRange = aggroRange * SpaceMonsterMovementRules.CombatDisengageRangeFactor;

            // Dentro dos dois limites (incluindo borda exata)
            var nearHome = new CosmicVec3(4800f, 50f, -1000f);
            var nearTarget = new CosmicVec3(5200f, 50f, -1000f);
            Assert.IsFalse(SpaceMonsterMovementRules.ShouldDisengageByLeash(nearHome, home, maxLeash, nearTarget, aggroRange));

            var atHomeEdge = new CosmicVec3(home.X + maxLeash, home.Y, home.Z);
            var atTargetEdge = new CosmicVec3(atHomeEdge.X + disengageRange, atHomeEdge.Y, atHomeEdge.Z);
            Assert.IsFalse(SpaceMonsterMovementRules.ShouldDisengageByLeash(atHomeEdge, home, maxLeash, atTargetEdge, aggroRange));

            // Fora do raio de casa (horizontal e vertical), mesmo com alvo colado no monstro
            var pastHomeX = new CosmicVec3(home.X + maxLeash + 1f, home.Y, home.Z);
            Assert.IsTrue(SpaceMonsterMovementRules.ShouldDisengageByLeash(pastHomeX, home, maxLeash, pastHomeX, aggroRange),
                "Deve desengajar ao ultrapassar MaxLeashRadius mesmo com o alvo ao lado do monstro.");

            var pastHomeY = new CosmicVec3(home.X, home.Y + maxLeash + 2f, home.Z);
            Assert.IsTrue(SpaceMonsterMovementRules.ShouldDisengageByLeash(pastHomeY, home, maxLeash, pastHomeY, aggroRange),
                "Deve considerar distancia 3D (incluindo Y) no calculo do leash de casa.");

            // Em cima de casa, mas alvo alem de aggroRange * CombatDisengageRangeFactor
            var farTarget = new CosmicVec3(home.X + disengageRange + 1f, home.Y, home.Z);
            Assert.IsTrue(SpaceMonsterMovementRules.ShouldDisengageByLeash(home, home, maxLeash, farTarget, aggroRange),
                "Deve desengajar quando o alvo excede aggroRange * CombatDisengageRangeFactor.");

            // maxLeashRadius <= 0f desativa apenas o limite de casa, preservando o limite de distancia ao alvo
            var veryFarFromHome = new CosmicVec3(home.X + 5000f, home.Y, home.Z);
            var closeToFarMonster = new CosmicVec3(veryFarFromHome.X + 100f, home.Y, home.Z);
            var farFromFarMonster = new CosmicVec3(veryFarFromHome.X + disengageRange + 10f, home.Y, home.Z);

            Assert.IsFalse(SpaceMonsterMovementRules.ShouldDisengageByLeash(veryFarFromHome, home, 0f, closeToFarMonster, aggroRange));
            Assert.IsFalse(SpaceMonsterMovementRules.ShouldDisengageByLeash(veryFarFromHome, home, -250f, closeToFarMonster, aggroRange));
            Assert.IsTrue(SpaceMonsterMovementRules.ShouldDisengageByLeash(veryFarFromHome, home, 0f, farFromFarMonster, aggroRange));
            Assert.IsTrue(SpaceMonsterMovementRules.ShouldDisengageByLeash(veryFarFromHome, home, -250f, farFromFarMonster, aggroRange));

            // aggroRange <= 0f desativa apenas o limite do alvo; ambos <= 0f nunca desengaja
            var hugeTargetOffset = new CosmicVec3(home.X + 10000f, home.Y, home.Z);
            Assert.IsFalse(SpaceMonsterMovementRules.ShouldDisengageByLeash(home, home, maxLeash, hugeTargetOffset, 0f));
            Assert.IsTrue(SpaceMonsterMovementRules.ShouldDisengageByLeash(pastHomeX, home, maxLeash, hugeTargetOffset, 0f));
            Assert.IsFalse(SpaceMonsterMovementRules.ShouldDisengageByLeash(veryFarFromHome, home, 0f, hugeTargetOffset, 0f));
            Assert.IsFalse(SpaceMonsterMovementRules.ShouldDisengageByLeash(veryFarFromHome, home, -10f, hugeTargetOffset, -5f));
        }

        [Test]
        public void HasArrivedHome_AndStepMonsterLocomotion_ReturnHomeSteersFastClearsFlagAndRespectsCombatRing()
        {
            var home = new CosmicVec3(4500f, 0f, 1000f);

            // Piso minimo de chegada (140m) quando maxLeashRadius * 0.25f <= 140m
            Assert.IsTrue(SpaceMonsterMovementRules.HasArrivedHome(home + new CosmicVec3(140f, 0f, 0f), home, 0f));
            Assert.IsFalse(SpaceMonsterMovementRules.HasArrivedHome(home + new CosmicVec3(140.5f, 0f, 0f), home, 0f));
            Assert.IsTrue(SpaceMonsterMovementRules.HasArrivedHome(home + new CosmicVec3(0f, 140f, 0f), home, 400f));
            Assert.IsFalse(SpaceMonsterMovementRules.HasArrivedHome(home + new CosmicVec3(0f, 141f, 0f), home, 400f));

            // Raio proporcional quando maxLeashRadius * 0.25f > 140m
            Assert.IsTrue(SpaceMonsterMovementRules.HasArrivedHome(home + new CosmicVec3(300f, 0f, 0f), home, 1200f));
            Assert.IsFalse(SpaceMonsterMovementRules.HasArrivedHome(home + new CosmicVec3(301f, 0f, 0f), home, 1200f));
            Assert.IsTrue(SpaceMonsterMovementRules.HasArrivedHome(home + new CosmicVec3(487.5f, 0f, 0f), home, 1950f));
            Assert.IsFalse(SpaceMonsterMovementRules.HasArrivedHome(home + new CosmicVec3(488.5f, 0f, 0f), home, 1950f));

            // Retorno para casa deve ignorar alvo de combate oposto, usar velocidade acelerada e limpar IsReturningHome na chegada
            var start = home + new CosmicVec3(1500f, 200f, 40f);
            var state = new SpaceMonsterLocomotionState
            {
                Position = start,
                Velocity = CosmicVec3.Zero,
                Forward = new CosmicVec3(1f, 0f, 0f),
                WanderTarget = start + new CosmicVec3(500f, 0f, 0f),
                WanderTimer = 10f,
                BobPhase = 0f,
                SeparationRadius = 150f,
                MaxSpeed = 60f,
                TurnRateRad = 2.0f,
                MinZoneRadius = 2900f,
                MaxZoneRadius = 8200f,
                InCombat = true,
                CombatTargetPos = start + new CosmicVec3(2000f, 0f, 0f),
                PreferredCombatRange = 250f,
                HomePosition = home,
                MaxLeashRadius = 1200f,
                IsReturningHome = true
            };

            uint rng = 0x2468ACE1u;
            const float dt = 0.05f;
            float maxBoostedSpeed = state.MaxSpeed * SpaceMonsterMovementRules.ReturnToHomeSpeedMultiplier;
            float initialDistToHome = CosmicVec3.Distance(state.Position, home);
            float peakSpeedSeen = 0f;
            bool clearedFlag = false;

            for (int tick = 0; tick < 600; tick++)
            {
                SpaceMonsterMovementRules.StepMonsterLocomotion(ref state, dt, CosmicVec3.Zero, null, ref rng);
                float spd = state.Velocity.Magnitude;
                if (spd > peakSpeedSeen) peakSpeedSeen = spd;
                Assert.LessOrEqual(spd, maxBoostedSpeed + 0.01f,
                    $"Velocidade de retorno ({spd:F2}) excedeu MaxSpeed * ReturnToHomeSpeedMultiplier ({maxBoostedSpeed:F2}).");
                Assert.LessOrEqual(Math.Abs(state.Position.Y), SpaceMonsterMovementRules.MaxVerticalOffsetMeters + 0.01f);

                if (!state.IsReturningHome)
                {
                    clearedFlag = true;
                    break;
                }
            }

            Assert.IsTrue(clearedFlag, "StepMonsterLocomotion deve limpar IsReturningHome ao chegar em HomePosition.");
            Assert.IsTrue(SpaceMonsterMovementRules.HasArrivedHome(state.Position, home, state.MaxLeashRadius));
            Assert.Less(CosmicVec3.Distance(state.Position, home), initialDistToHome);
            Assert.Greater(peakSpeedSeen, state.MaxSpeed + 1f,
                $"Retorno para casa deve superar MaxSpeed ({state.MaxSpeed:F1}), obtido pico {peakSpeedSeen:F2}.");
            Assert.AreEqual(home.X, state.WanderTarget.X, 0.001f);
            Assert.AreEqual(home.Y, state.WanderTarget.Y, 0.001f);
            Assert.AreEqual(home.Z, state.WanderTarget.Z, 0.001f);

            // Se ja estiver dentro do raio de chegada, limpa IsReturningHome imediatamente no primeiro tick
            var alreadyHomeState = new SpaceMonsterLocomotionState
            {
                Position = home + new CosmicVec3(50f, 0f, 0f),
                Velocity = CosmicVec3.Zero,
                Forward = CosmicVec3.Forward,
                WanderTarget = home + new CosmicVec3(900f, 0f, 900f),
                MaxSpeed = 50f,
                TurnRateRad = 1.5f,
                MinZoneRadius = 2900f,
                MaxZoneRadius = 8200f,
                HomePosition = home,
                MaxLeashRadius = 1200f,
                IsReturningHome = true
            };
            SpaceMonsterMovementRules.StepMonsterLocomotion(ref alreadyHomeState, dt, CosmicVec3.Zero, null, ref rng);
            Assert.IsFalse(alreadyHomeState.IsReturningHome);
            Assert.AreEqual(home.X, alreadyHomeState.WanderTarget.X, 0.001f);
            Assert.AreEqual(home.Y, alreadyHomeState.WanderTarget.Y, 0.001f);
            Assert.AreEqual(home.Z, alreadyHomeState.WanderTarget.Z, 0.001f);

            // Fora dos aneis de habitat com MaxLeashRadius > 0 e InCombat = true, deve aplicar puxao de retorno ao anel
            var innerLegacy = new SpaceMonsterLocomotionState
            {
                Position = new CosmicVec3(2300f, 0f, 0f),
                Velocity = CosmicVec3.Zero,
                Forward = new CosmicVec3(-1f, 0f, 0f),
                MaxSpeed = 60f,
                TurnRateRad = 1.8f,
                MinZoneRadius = 2900f,
                MaxZoneRadius = 5600f,
                InCombat = true,
                CombatTargetPos = new CosmicVec3(1800f, 0f, 0f),
                PreferredCombatRange = 200f,
                MaxLeashRadius = 0f
            };
            var innerLeashed = innerLegacy;
            innerLeashed.MaxLeashRadius = 1000f;
            uint rngA = 0x11112222u;
            uint rngB = 0x11112222u;
            SpaceMonsterMovementRules.StepMonsterLocomotion(ref innerLegacy, dt, CosmicVec3.Zero, null, ref rngA);
            SpaceMonsterMovementRules.StepMonsterLocomotion(ref innerLeashed, dt, CosmicVec3.Zero, null, ref rngB);
            Assert.Greater(innerLeashed.Velocity.X, innerLegacy.Velocity.X,
                "Em combate com MaxLeashRadius > 0 abaixo de MinZoneRadius - 250m, deve empurrar radialmente para fora.");

            var outerLegacy = innerLegacy;
            outerLegacy.Position = new CosmicVec3(6200f, 0f, 0f);
            outerLegacy.Velocity = CosmicVec3.Zero;
            outerLegacy.CombatTargetPos = new CosmicVec3(6700f, 0f, 0f);
            outerLegacy.MaxLeashRadius = 0f;
            var outerLeashed = outerLegacy;
            outerLeashed.MaxLeashRadius = 1000f;
            SpaceMonsterMovementRules.StepMonsterLocomotion(ref outerLegacy, dt, CosmicVec3.Zero, null, ref rngA);
            SpaceMonsterMovementRules.StepMonsterLocomotion(ref outerLeashed, dt, CosmicVec3.Zero, null, ref rngB);
            Assert.Less(outerLeashed.Velocity.X, outerLegacy.Velocity.X,
                "Em combate com MaxLeashRadius > 0 acima de MaxZoneRadius + 250m, deve puxar radialmente para dentro.");
        }

        [Test]
        public void SelectNextReadySkill_HandlesNullAndShortCooldownArraysWithoutThrowing()
        {
            var bird = SpaceMonsterCatalog.GetSpecies("sm_celestial_bird");
            Assert.IsNotNull(bird);
            uint rng = 0x31415926u;

            Assert.AreEqual(-1, SpaceMonsterMovementRules.SelectNextReadySkill(
                null, 0.5f, 300f, null, false, ref rng));

            Assert.AreEqual(2, SpaceMonsterMovementRules.SelectNextReadySkill(
                bird, hpRatio01: 0.25f, distToPlayer: 300f, cooldownsRemaining: null, anotherMonsterIsTelegraphing: false, ref rng),
                "cooldownsRemaining null deve tratar todos os slots como prontos.");

            Assert.AreEqual(2, SpaceMonsterMovementRules.SelectNextReadySkill(
                bird, hpRatio01: 0.25f, distToPlayer: 300f, cooldownsRemaining: new float[0], anotherMonsterIsTelegraphing: false, ref rng),
                "cooldownsRemaining vazio deve tratar todos os slots como prontos.");

            Assert.AreEqual(-1, SpaceMonsterMovementRules.SelectNextReadySkill(
                bird, hpRatio01: 0.25f, distToPlayer: 300f, cooldownsRemaining: null, anotherMonsterIsTelegraphing: true, ref rng));

            Assert.AreEqual(-1, SpaceMonsterMovementRules.SelectNextReadySkill(
                bird, hpRatio01: 0.25f, distToPlayer: 5000f, cooldownsRemaining: null, anotherMonsterIsTelegraphing: false, ref rng));

            float[] onlySlot0Cooldown = { 5f };
            uint rngShort = 0x77778888u;
            for (int i = 0; i < 30; i++)
            {
                int pick = SpaceMonsterMovementRules.SelectNextReadySkill(
                    bird, hpRatio01: 0.90f, distToPlayer: 300f, cooldownsRemaining: onlySlot0Cooldown, anotherMonsterIsTelegraphing: false, ref rngShort);
                Assert.IsTrue(pick == 1 || pick == 2,
                    $"Com apenas cooldown[0]=5f, deve escolher slot 1 ou 2 sem lancar excecao (obtido {pick}).");
            }

            float[] slots0And1Cooldown = { 5f, 4f };
            Assert.AreEqual(2, SpaceMonsterMovementRules.SelectNextReadySkill(
                bird, hpRatio01: 0.90f, distToPlayer: 300f, cooldownsRemaining: slots0And1Cooldown, anotherMonsterIsTelegraphing: false, ref rng),
                "Com cooldowns length 2 bloqueando slots 0 e 1, slot 2 deve permanecer pronto.");
        }
    }
}
