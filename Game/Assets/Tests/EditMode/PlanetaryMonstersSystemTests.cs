using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.EclipsePerpetuo;
using PlanetDiscover.Core.FendaDestrocos;
using PlanetDiscover.Core.FerrumIX;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.MarDeNevoa;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.NoZero;
using PlanetDiscover.Core.SelvaVyr;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Suite automatizada de auditoria e regras puras (Core EditMode, zero UnityEngine)
    /// para os 60 Monstros Planetarios AAA articulados (Mapas 3 a 9: Ferrum-IX, No-Zero,
    /// Miragem de Vidro, Selva de Vyr, Fenda dos Destrocos, Eclipse Perpetuo e Mar de Nevoa Omega),
    /// 207 habilidades unicas (51 Normal/Elite x 3 + 9 Apex x 6), 480 clipes FBX, 240 texturas PBR, 255 artes PNG de UI-UX,
    /// distribuicao estratificada Poisson-Disc, simulacao anti-amontoamento de 600 ticks,
    /// regras de animacao de 8 clipes, seletor justo de skills e trava zero-emoji.
    /// </summary>
    public sealed class PlanetaryMonstersSystemTests
    {
        private static readonly string[] RequiredClipNames =
        {
            "Spawn", "Idle", "Walk", "Attack", "Defend", "CastMagic", "Skill", "Death"
        };

        private static readonly string[] RequiredPbrSuffixes =
        {
            "albedo", "normal", "roughness", "emissive"
        };

        private static readonly string[] RequiredFrames =
        {
            "frame_pm_threat_castbar.png",
            "frame_pm_target_skills_tray.png",
            "frame_pm_portrait_bezel.png"
        };

        private static readonly string[] RequiredSigils =
        {
            "vfx_pm_sigil_volcanic.png",
            "vfx_pm_sigil_amber.png",
            "vfx_pm_sigil_ossuary.png",
            "vfx_pm_sigil_crystal.png",
            "vfx_pm_sigil_mist.png",
            "vfx_pm_sigil_biomech.png",
            "vfx_pm_sigil_psychic.png",
            "vfx_pm_sigil_mirage.png",
            "vfx_pm_sigil_jungle.png",
            "vfx_pm_sigil_rift.png",
            "vfx_pm_sigil_eclipse.png",
            "vfx_pm_sigil_storm.png"
        };

        private static readonly Regex HexColorRegex = new Regex("^#[0-9a-fA-F]{6}$", RegexOptions.Compiled);
        private static readonly Regex GuidRegex = new Regex("^[0-9a-f]{32}$", RegexOptions.Compiled);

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

        private static string ExtractGuidFromMeta(string metaPath)
        {
            foreach (string line in File.ReadLines(metaPath))
            {
                if (line.StartsWith("guid:", StringComparison.Ordinal))
                    return line.Substring(5).Trim();
            }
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

        private static int FindFirstForbiddenCodePoint(string text)
        {
            if (string.IsNullOrEmpty(text)) return -1;
            for (int k = 0; k < text.Length; k++)
            {
                int cp = char.IsHighSurrogate(text, k) && k + 1 < text.Length && char.IsLowSurrogate(text, k + 1)
                    ? char.ConvertToUtf32(text, k++)
                    : text[k];
                if (IsForbiddenIconCodePoint(cp))
                    return cp;
            }
            return -1;
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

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
        public void Catalog_HasAll60Species_207UniqueSkills_111Spawns_60UniqueArchetypes_AndValidCopyAndHex()
        {
            var allSpecies = PlanetaryMonsterCatalog.AllSpecies;
            var ferrumSpecies = PlanetaryMonsterCatalog.GetSpeciesForMap(PlanetaryMonsterMapId.FerrumIX);
            var noZeroSpecies = PlanetaryMonsterCatalog.GetSpeciesForMap(PlanetaryMonsterMapId.NoZero);
            var miragemSpecies = PlanetaryMonsterCatalog.GetSpeciesForMap(PlanetaryMonsterMapId.MiragemDeVidro);
            var selvaSpecies = PlanetaryMonsterCatalog.GetSpeciesForMap(PlanetaryMonsterMapId.SelvaVyr);
            var fendaSpecies = PlanetaryMonsterCatalog.GetSpeciesForMap(PlanetaryMonsterMapId.FendaDestrocos);
            var eclipseSpecies = PlanetaryMonsterCatalog.GetSpeciesForMap(PlanetaryMonsterMapId.EclipsePerpetuo);
            var marSpecies = PlanetaryMonsterCatalog.GetSpeciesForMap(PlanetaryMonsterMapId.MarDeNevoa);
            var allSkills = PlanetaryMonsterCatalog.AllSkills;

            Assert.AreEqual(60, allSpecies.Count, "O catalogo deve conter exatamente 60 especies planetarias.");
            Assert.AreEqual(18, ferrumSpecies.Count, "Ferrum-IX deve conter exatamente 18 especies.");
            Assert.AreEqual(17, noZeroSpecies.Count, "No-Zero deve conter exatamente 17 especies.");
            Assert.AreEqual(4, miragemSpecies.Count, "Miragem de Vidro deve conter exatamente 4 especies.");
            Assert.AreEqual(6, selvaSpecies.Count, "Selva de Vyr deve conter exatamente 6 especies.");
            Assert.AreEqual(7, fendaSpecies.Count, "Fenda dos Destrocos deve conter exatamente 7 especies.");
            Assert.AreEqual(4, eclipseSpecies.Count, "Eclipse Perpetuo deve conter exatamente 4 especies.");
            Assert.AreEqual(4, marSpecies.Count, "Mar de Nevoa Omega deve conter exatamente 4 especies.");
            Assert.AreEqual(207, allSkills.Count, "O catalogo deve conter exatamente 207 skills (51 Normal/Elite x 3 + 9 Apex x 6).");

            int ferrumSpawns = PlanetaryMonsterCatalog.GetTotalSpawnCountForMap(PlanetaryMonsterMapId.FerrumIX);
            int noZeroSpawns = PlanetaryMonsterCatalog.GetTotalSpawnCountForMap(PlanetaryMonsterMapId.NoZero);
            int miragemSpawns = PlanetaryMonsterCatalog.GetTotalSpawnCountForMap(PlanetaryMonsterMapId.MiragemDeVidro);
            int selvaSpawns = PlanetaryMonsterCatalog.GetTotalSpawnCountForMap(PlanetaryMonsterMapId.SelvaVyr);
            int fendaSpawns = PlanetaryMonsterCatalog.GetTotalSpawnCountForMap(PlanetaryMonsterMapId.FendaDestrocos);
            int eclipseSpawns = PlanetaryMonsterCatalog.GetTotalSpawnCountForMap(PlanetaryMonsterMapId.EclipsePerpetuo);
            int marSpawns = PlanetaryMonsterCatalog.GetTotalSpawnCountForMap(PlanetaryMonsterMapId.MarDeNevoa);
            Assert.AreEqual(34, ferrumSpawns, "Ferrum-IX deve totalizar exatamente 34 spawns simultaneos.");
            Assert.AreEqual(32, noZeroSpawns, "No-Zero deve totalizar exatamente 32 spawns simultaneos.");
            Assert.AreEqual(7, miragemSpawns, "Miragem de Vidro deve totalizar exatamente 7 spawns simultaneos.");
            Assert.AreEqual(11, selvaSpawns, "Selva de Vyr deve totalizar exatamente 11 spawns simultaneos.");
            Assert.AreEqual(13, fendaSpawns, "Fenda dos Destrocos deve totalizar exatamente 13 spawns simultaneos.");
            Assert.AreEqual(7, eclipseSpawns, "Eclipse Perpetuo deve totalizar exatamente 7 spawns simultaneos.");
            Assert.AreEqual(7, marSpawns, "Mar de Nevoa Omega deve totalizar exatamente 7 spawns simultaneos.");
            Assert.AreEqual(111, ferrumSpawns + noZeroSpawns + miragemSpawns + selvaSpawns + fendaSpawns + eclipseSpawns + marSpawns,
                "Os sete mapas devem totalizar 111 spawns simultaneos.");

            var seenSpecies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenSkills = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenArchetypes = new HashSet<PlanetaryMonsterSkillUxArchetype>();
            int normalEliteCount = 0;
            int apexCount = 0;

            for (int i = 0; i < allSpecies.Count; i++)
            {
                var def = allSpecies[i];
                Assert.IsNotNull(def);
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.SpeciesId), $"SpeciesId vazio no indice {i}.");
                Assert.IsTrue(seenSpecies.Add(def.SpeciesId), $"SpeciesId duplicado: {def.SpeciesId}");
                Assert.IsNotNull(PlanetaryMonsterCatalog.GetSpecies(def.SpeciesId));

                Assert.IsFalse(string.IsNullOrWhiteSpace(def.PlanetId), $"{def.SpeciesId}: PlanetId vazio.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.NamePt), $"{def.SpeciesId}: NamePt vazio.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.NameEn), $"{def.SpeciesId}: NameEn vazio.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.TitlePt), $"{def.SpeciesId}: TitlePt vazio.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.TitleEn), $"{def.SpeciesId}: TitleEn vazio.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.HabitatNotePt), $"{def.SpeciesId}: HabitatNotePt vazio.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.HabitatNoteEn), $"{def.SpeciesId}: HabitatNoteEn vazio.");

                Assert.IsTrue(HexColorRegex.IsMatch(def.PrimaryHex ?? string.Empty), $"{def.SpeciesId}: PrimaryHex invalido '{def.PrimaryHex}'.");
                Assert.IsTrue(HexColorRegex.IsMatch(def.SecondaryHex ?? string.Empty), $"{def.SpeciesId}: SecondaryHex invalido '{def.SecondaryHex}'.");

                Assert.Greater(def.MinLevel, 0, $"{def.SpeciesId}: MinLevel invalido.");
                Assert.GreaterOrEqual(def.MaxLevel, def.MinLevel, $"{def.SpeciesId}: MaxLevel < MinLevel.");
                Assert.Greater(def.MaxHp, 0f, $"{def.SpeciesId}: MaxHp deve ser positivo.");
                Assert.GreaterOrEqual(def.MaxWard, 0f, $"{def.SpeciesId}: MaxWard negativo.");
                Assert.Greater(def.Attack, 0f, $"{def.SpeciesId}: Attack deve ser positivo.");
                Assert.Greater(def.SkillPower, 0f, $"{def.SpeciesId}: SkillPower deve ser positivo.");
                Assert.GreaterOrEqual(def.Defense, 0f, $"{def.SpeciesId}: Defense negativo.");
                Assert.Greater(def.MoveSpeed, 0f, $"{def.SpeciesId}: MoveSpeed deve ser positivo.");
                Assert.Greater(def.TurnRateRad, 0f, $"{def.SpeciesId}: TurnRateRad deve ser positivo.");
                Assert.Greater(def.ScaleMeters, 0f, $"{def.SpeciesId}: ScaleMeters deve ser positivo.");
                Assert.Greater(def.HitRadiusMeters, 0f, $"{def.SpeciesId}: HitRadiusMeters deve ser positivo.");
                Assert.GreaterOrEqual(def.SeparationRadiusMeters, def.HitRadiusMeters,
                    $"{def.SpeciesId}: SeparationRadiusMeters deve ser >= HitRadiusMeters.");
                Assert.Greater(def.AggroRangeMeters, def.PreferredCombatRangeMeters,
                    $"{def.SpeciesId}: AggroRangeMeters deve exceder PreferredCombatRangeMeters.");
                Assert.Greater(def.SpawnCountPerMap, 0, $"{def.SpeciesId}: SpawnCountPerMap deve ser positivo.");
                Assert.AreEqual(PlanetaryMonsterCatalog.GetSpawnCountForTier(def.ThreatTier), def.SpawnCountPerMap,
                    $"{def.SpeciesId}: SpawnCountPerMap diverge do tier {def.ThreatTier}.");

                Assert.AreEqual($"{PlanetaryMonsterCatalog.ModelsRoot}/{def.SpeciesId}", def.ModelResourcePath);
                Assert.AreEqual($"{PlanetaryMonsterCatalog.TexturesRoot}/tex_{def.SpeciesId}", def.TexturePrefix);
                Assert.AreEqual($"{PlanetaryMonsterCatalog.PortraitsRoot}/portrait_{def.SpeciesId}", def.PortraitResourcePath);
                Assert.IsTrue((def.SigilResourcePath ?? string.Empty).StartsWith(PlanetaryMonsterCatalog.VfxRoot + "/", StringComparison.Ordinal),
                    $"{def.SpeciesId}: SigilResourcePath invalido '{def.SigilResourcePath}'.");

                bool isApex = def.ThreatTier == PlanetaryMonsterThreatTier.Apex;
                int expectedSkillCount = isApex ? 6 : 3;
                int expectedUltSlot = isApex ? 5 : 2;
                if (isApex) apexCount++; else normalEliteCount++;

                Assert.AreEqual(expectedSkillCount, def.Skills.Count,
                    $"{def.SpeciesId} ({def.ThreatTier}): deve possuir exatamente {expectedSkillCount} skills.");
                int ultimateCount = 0;
                var speciesArchetypes = new HashSet<PlanetaryMonsterSkillUxArchetype>();

                for (int s = 0; s < def.Skills.Count; s++)
                {
                    var sk = def.GetSkill(s);
                    Assert.IsNotNull(sk);
                    Assert.AreEqual(s, sk.SlotIndex, $"{sk.SkillId}: SlotIndex incorreto.");
                    Assert.IsTrue(seenSkills.Add(sk.SkillId), $"SkillId duplicado: {sk.SkillId}");
                    Assert.IsNotNull(PlanetaryMonsterCatalog.GetSkill(sk.SkillId), $"Lookup falhou para {sk.SkillId}.");

                    Assert.IsFalse(string.IsNullOrWhiteSpace(sk.NamePt), $"{sk.SkillId}: NamePt vazio.");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(sk.NameEn), $"{sk.SkillId}: NameEn vazio.");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(sk.DescriptionPt), $"{sk.SkillId}: DescriptionPt vazio.");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(sk.DescriptionEn), $"{sk.SkillId}: DescriptionEn vazio.");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(sk.CounterplayHintPt), $"{sk.SkillId}: CounterplayHintPt vazio.");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(sk.CounterplayHintEn), $"{sk.SkillId}: CounterplayHintEn vazio.");

                    Assert.IsTrue(HexColorRegex.IsMatch(sk.PrimaryHex ?? string.Empty), $"{sk.SkillId}: PrimaryHex invalido '{sk.PrimaryHex}'.");
                    Assert.IsTrue(HexColorRegex.IsMatch(sk.SecondaryHex ?? string.Empty), $"{sk.SkillId}: SecondaryHex invalido '{sk.SecondaryHex}'.");
                    if (s < 3)
                        Assert.AreEqual($"{PlanetaryMonsterCatalog.SkillsRoot}/icon_{def.SpeciesId}_s{s + 1}", sk.IconResourcePath);
                    else
                        Assert.IsTrue(string.IsNullOrEmpty(sk.IconResourcePath),
                            $"{sk.SkillId}: slot {s} (s4..s6 Apex) deve manter IconResourcePath vazio.");

                    Assert.Greater(sk.CastTimeSec, 0f, $"{sk.SkillId}: CastTimeSec deve ser positivo.");
                    Assert.Greater(sk.CooldownSec, 0f, $"{sk.SkillId}: CooldownSec deve ser positivo.");
                    Assert.Greater(sk.RangeMeters, 0f, $"{sk.SkillId}: RangeMeters deve ser positivo.");
                    Assert.GreaterOrEqual(sk.DamageMultiplier, 0f, $"{sk.SkillId}: DamageMultiplier negativo.");
                    Assert.GreaterOrEqual(sk.GrantsWardPct, 0f, $"{sk.SkillId}: GrantsWardPct negativo.");
                    if (sk.DeliveryKind == PlanetaryMonsterSkillDelivery.WardBastion)
                        Assert.IsTrue(sk.GrantsWardPct > 0f || sk.DamageMultiplier > 0f,
                            $"{sk.SkillId}: WardBastion deve conceder escudo (GrantsWardPct > 0) ou causar dano.");
                    else
                        Assert.Greater(sk.DamageMultiplier, 0f, $"{sk.SkillId}: skill ofensiva deve ter DamageMultiplier positivo.");

                    speciesArchetypes.Add(sk.UxArchetype);
                    seenArchetypes.Add(sk.UxArchetype);

                    if (sk.IsUltimate)
                    {
                        ultimateCount++;
                        Assert.AreEqual(expectedUltSlot, s,
                            $"{sk.SkillId}: IsUltimate deve estar exclusivamente no slot {expectedUltSlot}.");
                    }
                }

                Assert.AreEqual(1, ultimateCount, $"{def.SpeciesId}: deve ter exatamente 1 Ultimate no slot {expectedUltSlot}.");
                Assert.IsTrue(def.Skills[expectedUltSlot].IsUltimate, $"{def.SpeciesId}: slot {expectedUltSlot} deve ser Ultimate.");
                Assert.AreEqual(1, speciesArchetypes.Count,
                    $"{def.SpeciesId}: as {expectedSkillCount} skills da especie devem compartilhar um unico UxArchetype.");
            }

            Assert.AreEqual(60, seenSpecies.Count);
            Assert.AreEqual(51, normalEliteCount, "Devem existir exatamente 51 especies Normal/Elite com 3 skills.");
            Assert.AreEqual(9, apexCount, "Devem existir exatamente 9 especies Apex com 6 skills.");
            Assert.AreEqual(207, seenSkills.Count);
            Assert.AreEqual(60, seenArchetypes.Count, "As 60 especies devem cobrir exatamente 60 UxArchetypes unicos.");
            for (int arch = 16; arch <= 19; arch++)
            {
                Assert.IsFalse(seenArchetypes.Contains((PlanetaryMonsterSkillUxArchetype)arch),
                    $"UxArchetype {arch} deve permanecer reservado aos Mini-Bosses Estrategicos.");
            }
            Assert.IsFalse(seenArchetypes.Contains((PlanetaryMonsterSkillUxArchetype)39),
                "UxArchetype 39 (TriHeadForgeHydra) deve permanecer reservado aos Mini-Bosses Estrategicos.");
            for (int arch = 0; arch <= 15; arch++)
            {
                Assert.IsTrue(seenArchetypes.Contains((PlanetaryMonsterSkillUxArchetype)arch),
                    $"UxArchetype {arch} da Wave-1 deve estar coberto.");
            }
            for (int arch = 20; arch <= 38; arch++)
            {
                Assert.IsTrue(seenArchetypes.Contains((PlanetaryMonsterSkillUxArchetype)arch),
                    $"UxArchetype {arch} da Wave-2 deve estar coberto.");
            }
            for (int arch = 40; arch <= 64; arch++)
            {
                Assert.IsTrue(seenArchetypes.Contains((PlanetaryMonsterSkillUxArchetype)arch),
                    $"UxArchetype {arch} da Wave-3 deve estar coberto.");
            }

            foreach (PlanetaryMonsterThreatTier tier in Enum.GetValues(typeof(PlanetaryMonsterThreatTier)))
            {
                string pt = PlanetaryMonsterCatalog.FormatThreatLabel(tier, true);
                string en = PlanetaryMonsterCatalog.FormatThreatLabel(tier, false);
                Assert.IsFalse(string.IsNullOrWhiteSpace(pt));
                Assert.IsFalse(string.IsNullOrWhiteSpace(en));
                Assert.AreNotEqual(pt, en, $"FormatThreatLabel deve localizar PT vs EN para {tier}.");
            }

            foreach (StatusEffectType eff in Enum.GetValues(typeof(StatusEffectType)))
            {
                string pt = PlanetaryMonsterCatalog.FormatStatusLabel(eff, true);
                string en = PlanetaryMonsterCatalog.FormatStatusLabel(eff, false);
                Assert.IsFalse(string.IsNullOrWhiteSpace(pt));
                Assert.IsFalse(string.IsNullOrWhiteSpace(en));
            }
        }

        [Test]
        public void BestiaryCodex_AndDrops_AreComplete_ValidInItemCatalog_AndRollCleanly()
        {
            var entries = MonsterBestiaryCodex.PlanetaryMonsterCodexEntries;
            Assert.AreEqual(60, entries.Count, "MonsterBestiaryCodex.PlanetaryMonsterCodexEntries deve conter 60 entradas.");

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var rng = new Random(20261226);
            int totalNonEmptyRolls = 0;

            foreach (var def in PlanetaryMonsterCatalog.AllSpecies)
            {
                var entry = MonsterBestiaryCodex.GetPlanetaryMonster(def.SpeciesId);
                Assert.IsNotNull(entry, $"GetPlanetaryMonster falhou para '{def.SpeciesId}'.");
                Assert.IsTrue(seen.Add(entry.SpeciesId), $"Codex duplicou SpeciesId '{entry.SpeciesId}'.");
                Assert.AreEqual(def.SpeciesId, entry.SpeciesId);
                Assert.AreEqual(def.PlanetId, entry.PlanetId);
                Assert.AreEqual(def.PortraitResourcePath, entry.PortraitResourcePath);
                Assert.IsFalse(string.IsNullOrWhiteSpace(entry.Name));
                Assert.IsFalse(string.IsNullOrWhiteSpace(entry.HabitatNote));

                Assert.IsNotNull(entry.Drops, $"{def.SpeciesId}: lista de drops nula.");
                Assert.IsNotEmpty(entry.Drops, $"{def.SpeciesId}: lista de drops vazia.");

                for (int d = 0; d < entry.Drops.Count; d++)
                {
                    var drop = entry.Drops[d];
                    Assert.IsNotNull(drop);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(drop.ItemId), $"{def.SpeciesId}: drop[{d}] sem ItemId.");
                    var itemDef = ItemCatalog.Get(drop.ItemId);
                    Assert.IsNotNull(itemDef, $"{def.SpeciesId}: drop ItemId '{drop.ItemId}' nao existe em ItemCatalog.");
                    Assert.Greater(drop.DropChance, 0f, $"{def.SpeciesId}/{drop.ItemId}: DropChance deve ser > 0.");
                    Assert.LessOrEqual(drop.DropChance, 1f, $"{def.SpeciesId}/{drop.ItemId}: DropChance deve ser <= 1.");
                    Assert.GreaterOrEqual(drop.MinQty, 1, $"{def.SpeciesId}/{drop.ItemId}: MinQty deve ser >= 1.");
                    Assert.GreaterOrEqual(drop.MaxQty, drop.MinQty, $"{def.SpeciesId}/{drop.ItemId}: MaxQty < MinQty.");
                }

                // Rola drops multiplas vezes garantindo validade e ao menos alguns sucessos
                bool speciesGotDrop = false;
                for (int roll = 0; roll < 12; roll++)
                {
                    var rolled = MonsterBestiaryCodex.RollMonsterDrops(def.SpeciesId, rng, 1.5f);
                    Assert.IsNotNull(rolled);
                    if (rolled.Count > 0)
                    {
                        speciesGotDrop = true;
                        totalNonEmptyRolls++;
                    }
                    foreach (var r in rolled)
                    {
                        Assert.IsNotNull(ItemCatalog.Get(r.ItemId),
                            $"{def.SpeciesId}: RollMonsterDrops retornou item invalido '{r.ItemId}'.");
                        Assert.GreaterOrEqual(r.Quantity, 1);
                    }
                }
                Assert.IsTrue(speciesGotDrop, $"{def.SpeciesId}: nenhum drop retornado em 12 rolagens.");
            }

            Assert.Greater(totalNonEmptyRolls, 60, "RollMonsterDrops deve produzir drops validos com frequencia.");
            Assert.IsNull(MonsterBestiaryCodex.GetPlanetaryMonster("pm_inexistente"));
        }

        [Test]
        public void AssetsOnDisk_All60Fbxs_480MetaClips_240PbrTextures_255UiPngs_AndUss_ExistWithUniqueGuids()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");
            Assert.IsTrue(Directory.Exists(resourcesRoot), $"Resources nao encontrado em '{resourcesRoot}'.");

            var metaGuids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            string RegisterMeta(string assetPath)
            {
                string metaPath = assetPath + ".meta";
                Assert.IsTrue(File.Exists(metaPath), $".meta ausente: {metaPath}");
                string guid = ExtractGuidFromMeta(metaPath);
                Assert.IsTrue(GuidRegex.IsMatch(guid), $"GUID invalido (esperado 32 hex lowercase) em {metaPath}: '{guid}'");
                if (metaGuids.TryGetValue(guid, out string existing))
                    Assert.Fail($"GUID duplicado '{guid}' entre '{existing}' e '{metaPath}'.");
                metaGuids[guid] = metaPath;
                return File.ReadAllText(metaPath);
            }

            var species = PlanetaryMonsterCatalog.AllSpecies;
            Assert.AreEqual(60, species.Count);

            int totalClipsVerified = 0;
            int totalPbrVerified = 0;
            int totalUiPngVerified = 0;

            for (int i = 0; i < species.Count; i++)
            {
                var def = species[i];

                // 1) FBX (> 200 KB) + .fbx.meta com 8 clipes exatos
                string fbxPath = Path.Combine(resourcesRoot, def.ModelResourcePath.Replace('/', Path.DirectorySeparatorChar) + ".fbx");
                Assert.IsTrue(File.Exists(fbxPath), $"FBX ausente: {fbxPath}");
                long fbxBytes = new FileInfo(fbxPath).Length;
                Assert.Greater(fbxBytes, 200L * 1024L, $"{def.SpeciesId}: FBX <= 200 KB ({fbxBytes} bytes).");

                string fbxMeta = RegisterMeta(fbxPath);
                Assert.IsTrue(Regex.IsMatch(fbxMeta, @"^\s*animationType:\s*2\s*$", RegexOptions.Multiline),
                    $"{def.SpeciesId}: .fbx.meta deve conter animationType: 2.");
                Assert.IsTrue(Regex.IsMatch(fbxMeta, @"^\s*importAnimation:\s*1\s*$", RegexOptions.Multiline),
                    $"{def.SpeciesId}: .fbx.meta deve conter importAnimation: 1.");
                Assert.IsTrue(Regex.IsMatch(fbxMeta, @"^\s*legacyGenerateAnimations:\s*4\s*$", RegexOptions.Multiline),
                    $"{def.SpeciesId}: .fbx.meta deve conter legacyGenerateAnimations: 4.");

                int clipStart = fbxMeta.IndexOf("clipAnimations:", StringComparison.Ordinal);
                Assert.GreaterOrEqual(clipStart, 0, $"{def.SpeciesId}: clipAnimations ausente em .fbx.meta.");
                string clipSection = fbxMeta.Substring(clipStart);
                var nameMatches = Regex.Matches(clipSection, @"^\s*name:\s*([A-Za-z0-9_]+)\s*$", RegexOptions.Multiline);

                var parsedClips = new Dictionary<string, (int loopTime, int wrapMode)>(StringComparer.Ordinal);
                for (int m = 0; m < nameMatches.Count; m++)
                {
                    string clipName = nameMatches[m].Groups[1].Value;
                    int blkStart = nameMatches[m].Index;
                    int blkEnd = (m + 1 < nameMatches.Count) ? nameMatches[m + 1].Index : clipSection.Length;
                    string block = clipSection.Substring(blkStart, blkEnd - blkStart);
                    var loopMatch = Regex.Match(block, @"^\s*loopTime:\s*(\d+)\s*$", RegexOptions.Multiline);
                    var wrapMatch = Regex.Match(block, @"^\s*wrapMode:\s*(\d+)\s*$", RegexOptions.Multiline);
                    Assert.IsTrue(loopMatch.Success, $"{def.SpeciesId}/{clipName}: loopTime ausente.");
                    Assert.IsTrue(wrapMatch.Success, $"{def.SpeciesId}/{clipName}: wrapMode ausente.");
                    parsedClips[clipName] = (int.Parse(loopMatch.Groups[1].Value), int.Parse(wrapMatch.Groups[1].Value));
                }

                foreach (string reqClip in RequiredClipNames)
                {
                    Assert.IsTrue(parsedClips.ContainsKey(reqClip), $"{def.SpeciesId}: clip '{reqClip}' ausente em .fbx.meta.");
                    var (loopTime, wrapMode) = parsedClips[reqClip];
                    if (reqClip == "Idle" || reqClip == "Walk")
                    {
                        Assert.AreEqual(1, loopTime, $"{def.SpeciesId}/{reqClip}: deve ter loopTime: 1.");
                        Assert.AreEqual(2, wrapMode, $"{def.SpeciesId}/{reqClip}: deve ter wrapMode: 2 (Loop).");
                    }
                    else
                    {
                        Assert.AreEqual(0, loopTime, $"{def.SpeciesId}/{reqClip}: deve ter loopTime: 0.");
                        Assert.AreEqual(1, wrapMode, $"{def.SpeciesId}/{reqClip}: deve ter wrapMode: 1 (Once).");
                    }
                    totalClipsVerified++;
                }

                // 2) 4 Texturas PBR (albedo, normal, roughness, emissive)
                for (int t = 0; t < RequiredPbrSuffixes.Length; t++)
                {
                    string suffix = RequiredPbrSuffixes[t];
                    string texPath = Path.Combine(resourcesRoot, $"{def.TexturePrefix}_{suffix}.png".Replace('/', Path.DirectorySeparatorChar));
                    Assert.IsTrue(File.Exists(texPath), $"Textura PBR ausente: {texPath}");
                    Assert.Greater(new FileInfo(texPath).Length, 1024L, $"Textura PBR <= 1 KB: {texPath}");
                    string texMeta = RegisterMeta(texPath);
                    if (suffix == "normal")
                    {
                        Assert.IsTrue(Regex.IsMatch(texMeta, @"^\s*textureType:\s*1\s*$", RegexOptions.Multiline),
                            $"{def.SpeciesId} normal: textureType deve ser 1.");
                        Assert.IsTrue(Regex.IsMatch(texMeta, @"^\s*sRGBTexture:\s*0\s*$", RegexOptions.Multiline),
                            $"{def.SpeciesId} normal: sRGBTexture deve ser 0.");
                        Assert.IsTrue(Regex.IsMatch(texMeta, @"^\s*convertToNormalMap:\s*0\s*$", RegexOptions.Multiline),
                            $"{def.SpeciesId} normal: convertToNormalMap deve ser 0.");
                    }
                    totalPbrVerified++;
                }

                // 3) Retrato UI PNG
                string portraitPath = Path.Combine(resourcesRoot, def.PortraitResourcePath.Replace('/', Path.DirectorySeparatorChar) + ".png");
                AssertValidRgbaPng(portraitPath, $"{def.SpeciesId} portrait");
                string portraitMeta = RegisterMeta(portraitPath);
                Assert.IsTrue(Regex.IsMatch(portraitMeta, @"^\s*textureType:\s*8\s*$", RegexOptions.Multiline),
                    $"{def.SpeciesId} portrait: textureType deve ser 8 (Sprite).");
                Assert.IsTrue(Regex.IsMatch(portraitMeta, @"^\s*alphaIsTransparency:\s*1\s*$", RegexOptions.Multiline),
                    $"{def.SpeciesId} portrait: alphaIsTransparency deve ser 1.");
                totalUiPngVerified++;

                // 4) 3 icones de skill UI PNG existentes (slots 3..5 Apex usam UI procedural sem PNG)
                for (int s = 0; s < def.Skills.Count; s++)
                {
                    if (s >= 3)
                    {
                        Assert.IsTrue(string.IsNullOrEmpty(def.Skills[s].IconResourcePath),
                            $"{def.Skills[s].SkillId}: slot {s} (s4..s6 Apex) nao deve referenciar PNG.");
                        continue;
                    }
                    string iconPath = Path.Combine(resourcesRoot, def.Skills[s].IconResourcePath.Replace('/', Path.DirectorySeparatorChar) + ".png");
                    AssertValidRgbaPng(iconPath, def.Skills[s].SkillId);
                    string iconMeta = RegisterMeta(iconPath);
                    Assert.IsTrue(Regex.IsMatch(iconMeta, @"^\s*textureType:\s*8\s*$", RegexOptions.Multiline),
                        $"{def.Skills[s].SkillId}: textureType deve ser 8 (Sprite).");
                    Assert.IsTrue(Regex.IsMatch(iconMeta, @"^\s*alphaIsTransparency:\s*1\s*$", RegexOptions.Multiline),
                        $"{def.Skills[s].SkillId}: alphaIsTransparency deve ser 1.");
                    totalUiPngVerified++;
                }
            }

            Assert.AreEqual(480, totalClipsVerified, "Devem existir exatamente 480 clipes (60 x 8).");
            Assert.AreEqual(240, totalPbrVerified, "Devem existir exatamente 240 texturas PBR (60 x 4).");

            // 5) 3 molduras + 12 sigilos VFX
            string framesDir = Path.Combine(resourcesRoot, PlanetaryMonsterCatalog.FramesRoot.Replace('/', Path.DirectorySeparatorChar));
            foreach (string frameFile in RequiredFrames)
            {
                string full = Path.Combine(framesDir, frameFile);
                AssertValidRgbaPng(full, frameFile);
                string fMeta = RegisterMeta(full);
                Assert.IsTrue(Regex.IsMatch(fMeta, @"^\s*textureType:\s*8\s*$", RegexOptions.Multiline), $"{frameFile}: textureType deve ser 8.");
                Assert.IsTrue(Regex.IsMatch(fMeta, @"^\s*alphaIsTransparency:\s*1\s*$", RegexOptions.Multiline), $"{frameFile}: alphaIsTransparency deve ser 1.");
                totalUiPngVerified++;
            }

            string vfxDir = Path.Combine(resourcesRoot, PlanetaryMonsterCatalog.VfxRoot.Replace('/', Path.DirectorySeparatorChar));
            foreach (string sigilFile in RequiredSigils)
            {
                string full = Path.Combine(vfxDir, sigilFile);
                AssertValidRgbaPng(full, sigilFile);
                string sMeta = RegisterMeta(full);
                Assert.IsTrue(Regex.IsMatch(sMeta, @"^\s*textureType:\s*8\s*$", RegexOptions.Multiline), $"{sigilFile}: textureType deve ser 8.");
                Assert.IsTrue(Regex.IsMatch(sMeta, @"^\s*alphaIsTransparency:\s*1\s*$", RegexOptions.Multiline), $"{sigilFile}: alphaIsTransparency deve ser 1.");
                totalUiPngVerified++;
            }

            Assert.AreEqual(255, totalUiPngVerified, "Devem existir exatamente 255 PNGs de UI (3 frames + 12 sigils + 60 portraits + 180 skills).");

            // 6) USS + Scripts + Testes (todos os 7 mapas)
            string[] extraAssets =
            {
                Path.Combine(resourcesRoot, "UI", "PlanetaryMonsterSkillUx.uss"),
                Path.Combine(assetsRoot, "Scripts", "Core", "Monsters", "PlanetaryMonsterCatalog.cs"),
                Path.Combine(assetsRoot, "Scripts", "Core", "Monsters", "PlanetaryMonsterAnimRules.cs"),
                Path.Combine(assetsRoot, "Scripts", "Core", "Monsters", "PlanetaryMonsterMovementRules.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "Combat", "PlanetaryMonsterAnimationDriver.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "Combat", "PlanetaryMonsterVfxFactory.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "Combat", "PlanetaryMonsterFieldDirector.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "PlanetaryMonsterSkillUxOverlay.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "FerrumIX", "FerrumIXRuntimeController.PlanetaryMonsters.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "NoZero", "NoZeroRuntimeController.PlanetaryMonsters.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "MiragemDeVidro", "MiragemRuntimeController.PlanetaryMonsters.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "SelvaVyr", "SelvaVyrRuntimeController.PlanetaryMonsters.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "FendaDestrocos", "FendaDestrocosRuntimeController.PlanetaryMonsters.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "EclipsePerpetuo", "EclipsePerpetuoRuntimeController.PlanetaryMonsters.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "MarDeNevoa", "MarDeNevoaRuntimeController.PlanetaryMonsters.cs"),
                Path.Combine(assetsRoot, "Tests", "EditMode", "PlanetaryMonstersSystemTests.cs")
            };

            foreach (string extra in extraAssets)
            {
                Assert.IsTrue(File.Exists(extra), $"Arquivo obrigatorio ausente: {extra}");
                RegisterMeta(extra);
            }

            // Verifica contagem exata de arquivos nas pastas de asset (sem lixo extra ou arquivos sem .meta)
            Assert.AreEqual(60, Directory.GetFiles(Path.Combine(resourcesRoot, PlanetaryMonsterCatalog.ModelsRoot.Replace('/', Path.DirectorySeparatorChar)), "*.fbx").Length);
            Assert.AreEqual(240, Directory.GetFiles(Path.Combine(resourcesRoot, PlanetaryMonsterCatalog.TexturesRoot.Replace('/', Path.DirectorySeparatorChar)), "*.png").Length);
            Assert.AreEqual(255, Directory.GetFiles(Path.Combine(resourcesRoot, "Textures", "UI", "PlanetaryMonsters"), "*.png", SearchOption.AllDirectories).Length);
        }

        [Test]
        public void PoissonDiscSpawner_5Seeds_OnAll7Maps_IsSafe_Separated_AndRespectsKeepOutsAndClearance()
        {
            int[] seeds = { 101, 2027, 424242, -98765, 777777 };

            VerifyMapSpawns(
                PlanetaryMonsterMapId.FerrumIX,
                seeds,
                PlanetaryMonsterMovementRules.BuildFerrumIXKeepOutZones(),
                FerrumIXWorldData.DefaultSpawnX,
                FerrumIXWorldData.DefaultSpawnZ,
                FerrumIXWorldData.SampleWalkableFloorY,
                FerrumIXWorldData.IsCrossingBlastGate);

            VerifyMapSpawns(
                PlanetaryMonsterMapId.NoZero,
                seeds,
                PlanetaryMonsterMovementRules.BuildNoZeroKeepOutZones(),
                NoZeroWorldData.DefaultSpawnX,
                NoZeroWorldData.DefaultSpawnZ,
                NoZeroWorldData.SampleWalkableFloorY,
                NoZeroWorldData.IsCrossingPhaseBarrier);

            VerifyMapSpawns(
                PlanetaryMonsterMapId.MiragemDeVidro,
                seeds,
                PlanetaryMonsterMovementRules.BuildMiragemKeepOutZones(),
                MiragemWorldData.DefaultSpawnX,
                MiragemWorldData.DefaultSpawnZ,
                MiragemWorldData.SampleWalkableFloorY,
                (cx, cz, nx, nz) => MiragemWorldData.IsBlockedByBlindSpotSeal(false, cx, cz, nx, nz));

            VerifyMapSpawns(
                PlanetaryMonsterMapId.SelvaVyr,
                seeds,
                PlanetaryMonsterMovementRules.BuildSelvaVyrKeepOutZones(),
                SelvaVyrWorldData.DefaultSpawnX,
                SelvaVyrWorldData.DefaultSpawnZ,
                SelvaVyrWorldData.SampleWalkableFloorY,
                null);

            VerifyMapSpawns(
                PlanetaryMonsterMapId.FendaDestrocos,
                seeds,
                PlanetaryMonsterMovementRules.BuildFendaDestrocosKeepOutZones(),
                FendaDestrocosWorldData.DefaultSpawnX,
                FendaDestrocosWorldData.DefaultSpawnZ,
                FendaDestrocosWorldData.SampleWalkableFloorY,
                null);

            VerifyMapSpawns(
                PlanetaryMonsterMapId.EclipsePerpetuo,
                seeds,
                PlanetaryMonsterMovementRules.BuildEclipsePerpetuoKeepOutZones(),
                EclipsePerpetuoWorldData.DefaultSpawnX,
                EclipsePerpetuoWorldData.DefaultSpawnZ,
                EclipsePerpetuoWorldData.SampleWalkableFloorY,
                null);

            VerifyMapSpawns(
                PlanetaryMonsterMapId.MarDeNevoa,
                seeds,
                PlanetaryMonsterMovementRules.BuildMarDeNevoaKeepOutZones(),
                MarDeNevoaWorldData.DefaultSpawnX,
                MarDeNevoaWorldData.DefaultSpawnZ,
                MarDeNevoaWorldData.SampleWalkableFloorY,
                null);
        }

        private static void VerifyMapSpawns(
            PlanetaryMonsterMapId mapId,
            int[] seeds,
            List<PlanetaryKeepOutZone> keepOuts,
            float heroStartX,
            float heroStartZ,
            PlanetaryFloorSampler sampleFloor,
            PlanetaryBoundaryBlocker isGateBlocked)
        {
            var layoutSignatures = new HashSet<string>(StringComparer.Ordinal);
            var expectedSpecies = PlanetaryMonsterCatalog.GetSpeciesForMap(mapId);

            int expectedSpawns = PlanetaryMonsterCatalog.GetTotalSpawnCountForMap(mapId);
            int expectedSpeciesCount = expectedSpecies.Count;

            foreach (int seed in seeds)
            {
                var spawns = PlanetaryMonsterMovementRules.GenerateInitialMapSpawns(
                    mapId, seed, keepOuts, heroStartX, heroStartZ, sampleFloor, isGateBlocked);

                Assert.AreEqual(expectedSpawns, spawns.Count, $"{mapId} seed {seed}: deve gerar exatamente {expectedSpawns} spawns.");

                var speciesCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                float minPairDist = float.MaxValue;

                for (int i = 0; i < spawns.Count; i++)
                {
                    var sp = spawns[i];
                    var def = PlanetaryMonsterCatalog.GetSpecies(sp.SpeciesId);
                    Assert.IsNotNull(def, $"{mapId} seed {seed}: especie invalida '{sp.SpeciesId}'.");
                    Assert.AreEqual(mapId, def.MapId, $"{mapId} seed {seed}: especie '{sp.SpeciesId}' pertence a outro mapa.");

                    speciesCounts.TryGetValue(sp.SpeciesId, out int c);
                    speciesCounts[sp.SpeciesId] = c + 1;

                    Assert.IsTrue(IsFinite(sp.X) && IsFinite(sp.Y) && IsFinite(sp.Z) && IsFinite(sp.FloorY),
                        $"{mapId} seed {seed}: coordenadas nao finitas em {sp.SpeciesId}.");
                    Assert.GreaterOrEqual(sp.Level, def.MinLevel);
                    Assert.LessOrEqual(sp.Level, def.MaxLevel);

                    // IsSafeWalkableSpot inclui margem +-3.5m, |dY| <= 1.25m e zero keep-out violations
                    bool safe = PlanetaryMonsterMovementRules.IsSafeWalkableSpot(
                        sp.X, sp.Z, keepOuts, sampleFloor, out float checkedFloorY);
                    Assert.IsTrue(safe, $"{mapId} seed {seed}: spawn inseguro para {sp.SpeciesId} em ({sp.X:F2}, {sp.Z:F2}).");
                    Assert.LessOrEqual(Math.Abs(checkedFloorY - sp.FloorY), 0.01f);

                    float playerDist = Dist2D(sp.X, sp.Z, heroStartX, heroStartZ);
                    Assert.GreaterOrEqual(playerDist, PlanetaryMonsterMovementRules.InitialPlayerClearanceMeters - 0.01f,
                        $"{mapId} seed {seed}: {sp.SpeciesId} spawnou muito perto do jogador ({playerDist:F1}m < 42.0m).");

                    if (isGateBlocked != null)
                    {
                        Assert.IsFalse(isGateBlocked(heroStartX, heroStartZ, sp.X, sp.Z),
                            $"{mapId} seed {seed}: {sp.SpeciesId} spawnou alem do portao/barreira bloqueada.");
                    }

                    for (int k = 0; k < keepOuts.Count; k++)
                    {
                        float d = Dist2D(sp.X, sp.Z, keepOuts[k].X, keepOuts[k].Z);
                        float req = keepOuts[k].Radius + PlanetaryMonsterMovementRules.KeepOutClearanceMargin;
                        Assert.GreaterOrEqual(d, req - 0.01f,
                            $"{mapId} seed {seed}: {sp.SpeciesId} violou keep-out {k} (dist={d:F2}m < {req:F2}m).");
                    }

                    for (int j = i + 1; j < spawns.Count; j++)
                    {
                        float pairDist = Dist2D(sp.X, sp.Z, spawns[j].X, spawns[j].Z);
                        if (pairDist < minPairDist) minPairDist = pairDist;
                        Assert.GreaterOrEqual(pairDist, PlanetaryMonsterMovementRules.MinPairwiseSpawnDistanceMeters - 0.01f,
                            $"{mapId} seed {seed}: par ({sp.SpeciesId}, {spawns[j].SpeciesId}) muito proximo ({pairDist:F2}m < 28.0m).");
                    }
                }

                Assert.AreEqual(expectedSpeciesCount, speciesCounts.Count, $"{mapId} seed {seed}: todas as {expectedSpeciesCount} especies devem aparecer.");
                foreach (var def in expectedSpecies)
                {
                    Assert.AreEqual(def.SpawnCountPerMap, speciesCounts[def.SpeciesId],
                        $"{mapId} seed {seed}: contagem incorreta para {def.SpeciesId}.");
                }

                string sig = $"{spawns[0].X:F1},{spawns[0].Z:F1}|{spawns[expectedSpawns / 2].X:F1},{spawns[expectedSpawns / 2].Z:F1}|{spawns[expectedSpawns - 1].X:F1},{spawns[expectedSpawns - 1].Z:F1}";
                Assert.IsTrue(layoutSignatures.Add(sig), $"{mapId} seed {seed} repetiu o layout de outra seed.");
            }
        }

        [Test]
        public void AntiClumpingSimulation_600Ticks_AggroedConvergence_AndFreeRoamWander_OnAll7Maps()
        {
            Run600TickSimPair(
                PlanetaryMonsterMapId.FerrumIX,
                PlanetaryMonsterMovementRules.BuildFerrumIXKeepOutZones(),
                FerrumIXWorldData.DefaultSpawnX, FerrumIXWorldData.DefaultSpawnZ,
                20f, 380f,
                FerrumIXWorldData.SampleWalkableFloorY,
                FerrumIXWorldData.IsCrossingBlastGate);

            Run600TickSimPair(
                PlanetaryMonsterMapId.NoZero,
                PlanetaryMonsterMovementRules.BuildNoZeroKeepOutZones(),
                NoZeroWorldData.DefaultSpawnX, NoZeroWorldData.DefaultSpawnZ,
                0f, -240f,
                NoZeroWorldData.SampleWalkableFloorY,
                NoZeroWorldData.IsCrossingPhaseBarrier);

            Run600TickSimPair(
                PlanetaryMonsterMapId.MiragemDeVidro,
                PlanetaryMonsterMovementRules.BuildMiragemKeepOutZones(),
                MiragemWorldData.DefaultSpawnX, MiragemWorldData.DefaultSpawnZ,
                MiragemWorldData.OasisCenterX, MiragemWorldData.OasisCenterZ,
                MiragemWorldData.SampleWalkableFloorY,
                (cx, cz, nx, nz) => MiragemWorldData.IsBlockedByBlindSpotSeal(false, cx, cz, nx, nz));

            Run600TickSimPair(
                PlanetaryMonsterMapId.SelvaVyr,
                PlanetaryMonsterMovementRules.BuildSelvaVyrKeepOutZones(),
                SelvaVyrWorldData.DefaultSpawnX, SelvaVyrWorldData.DefaultSpawnZ,
                SelvaVyrWorldData.SpringCenterX, SelvaVyrWorldData.SpringCenterZ,
                SelvaVyrWorldData.SampleWalkableFloorY,
                null);

            Run600TickSimPair(
                PlanetaryMonsterMapId.FendaDestrocos,
                PlanetaryMonsterMovementRules.BuildFendaDestrocosKeepOutZones(),
                FendaDestrocosWorldData.DefaultSpawnX, FendaDestrocosWorldData.DefaultSpawnZ,
                0f, 0f,
                FendaDestrocosWorldData.SampleWalkableFloorY,
                null);

            Run600TickSimPair(
                PlanetaryMonsterMapId.EclipsePerpetuo,
                PlanetaryMonsterMovementRules.BuildEclipsePerpetuoKeepOutZones(),
                EclipsePerpetuoWorldData.DefaultSpawnX, EclipsePerpetuoWorldData.DefaultSpawnZ,
                0f, 0f,
                EclipsePerpetuoWorldData.SampleWalkableFloorY,
                null);

            Run600TickSimPair(
                PlanetaryMonsterMapId.MarDeNevoa,
                PlanetaryMonsterMovementRules.BuildMarDeNevoaKeepOutZones(),
                MarDeNevoaWorldData.DefaultSpawnX, MarDeNevoaWorldData.DefaultSpawnZ,
                MarDeNevoaWorldData.LighthouseCenterX, MarDeNevoaWorldData.LighthouseCenterZ,
                MarDeNevoaWorldData.SampleWalkableFloorY,
                null);
        }

        private static void Run600TickSimPair(
            PlanetaryMonsterMapId mapId,
            List<PlanetaryKeepOutZone> keepOuts,
            float heroStartX,
            float heroStartZ,
            float heroTargetX,
            float heroTargetZ,
            PlanetaryFloorSampler sampleFloor,
            PlanetaryBoundaryBlocker isGateBlocked)
        {
            Run600TickSim(mapId, aggroed: true, keepOuts, heroStartX, heroStartZ, heroTargetX, heroTargetZ, sampleFloor, isGateBlocked);
            Run600TickSim(mapId, aggroed: false, keepOuts, heroStartX, heroStartZ, heroTargetX, heroTargetZ, sampleFloor, isGateBlocked);
        }

        private static void Run600TickSim(
            PlanetaryMonsterMapId mapId,
            bool aggroed,
            List<PlanetaryKeepOutZone> keepOuts,
            float heroStartX,
            float heroStartZ,
            float heroTargetX,
            float heroTargetZ,
            PlanetaryFloorSampler sampleFloor,
            PlanetaryBoundaryBlocker isGateBlocked)
        {
            var spawns = PlanetaryMonsterMovementRules.GenerateInitialMapSpawns(
                mapId, 4242, keepOuts, heroStartX, heroStartZ, sampleFloor, isGateBlocked);
            int expectedSpawns = PlanetaryMonsterCatalog.GetTotalSpawnCountForMap(mapId);
            Assert.AreEqual(expectedSpawns, spawns.Count);

            var agents = new List<PlanetaryMotionAgent>(spawns.Count);
            for (int i = 0; i < spawns.Count; i++)
            {
                var sp = spawns[i];
                var def = PlanetaryMonsterCatalog.GetSpecies(sp.SpeciesId);
                agents.Add(new PlanetaryMotionAgent
                {
                    X = sp.X,
                    Y = sp.Y,
                    Z = sp.Z,
                    FloorY = sp.FloorY,
                    YawRad = sp.YawRad,
                    AnchorX = sp.AnchorX,
                    AnchorZ = sp.AnchorZ,
                    WanderTargetX = sp.X,
                    WanderTargetZ = sp.Z,
                    WanderTimerSec = 1.0f + (i % 5) * 0.4f,
                    SeparationRadius = def.SeparationRadiusMeters,
                    MoveSpeed = def.MoveSpeed,
                    HoverHeight = def.HoverHeightMeters,
                    BobPhase = i * 0.35f,
                    LocomotionMode = def.LocomotionMode,
                    PreferredRange = def.PreferredCombatRangeMeters,
                    Alive = true
                });
            }

            uint rng = 0x13579BDFu;
            const float dt = 0.05f;
            float worstMargin = float.MaxValue;
            float worstPairDist = float.MaxValue;
            int worstTick = -1;
            string mode = aggroed ? "Aggroed" : "Wander";

            for (int tick = 0; tick < 600; tick++)
            {
                var prevX = new float[agents.Count];
                var prevZ = new float[agents.Count];
                for (int i = 0; i < agents.Count; i++)
                {
                    prevX[i] = agents[i].X;
                    prevZ[i] = agents[i].Z;
                }

                for (int i = 0; i < agents.Count; i++)
                {
                    PlanetaryMonsterMovementRules.StepPlanetaryLocomotion(
                        agents, i, dt, heroTargetX, heroTargetZ,
                        combatActive: aggroed, isAggroed: aggroed,
                        keepOuts, sampleFloor, isGateBlocked, ref rng);
                }

                PlanetaryMonsterMovementRules.EnforcePlanetaryPairwiseSeparation(
                    agents, sampleFloor, isGateBlocked, iterations: 6);

                for (int i = 0; i < agents.Count; i++)
                {
                    var a = agents[i];
                    Assert.IsTrue(IsFinite(a.X) && IsFinite(a.Y) && IsFinite(a.Z) && IsFinite(a.Vx) && IsFinite(a.Vz) && IsFinite(a.YawRad) && IsFinite(a.RollDeg),
                        $"{mapId}/{mode} tick {tick}: NaN/Inf no agente {i}.");

                    sampleFloor(a.X, a.Z, out bool walkable);
                    Assert.IsTrue(walkable,
                        $"{mapId}/{mode} tick {tick}: agente {i} saiu do piso caminhavel em ({a.X:F2}, {a.Z:F2}).");

                    if (isGateBlocked != null)
                    {
                        Assert.IsFalse(isGateBlocked(prevX[i], prevZ[i], a.X, a.Z),
                            $"{mapId}/{mode} tick {tick}: agente {i} atravessou portao/barreira de ({prevX[i]:F2},{prevZ[i]:F2}) para ({a.X:F2},{a.Z:F2}).");
                    }

                    for (int j = i + 1; j < agents.Count; j++)
                    {
                        var b = agents[j];
                        float distXZ = Dist2D(a.X, a.Z, b.X, b.Z);
                        float req = a.SeparationRadius + b.SeparationRadius - 0.15f;
                        float margin = distXZ - req;
                        if (margin < worstMargin)
                        {
                            worstMargin = margin;
                            worstPairDist = distXZ;
                            worstTick = tick;
                        }
                        Assert.GreaterOrEqual(distXZ, req,
                            $"{mapId}/{mode} tick {tick}: clumping entre {i} e {j} (distXZ={distXZ:F2}m < {req:F2}m).");
                    }
                }
            }

            Assert.GreaterOrEqual(worstMargin, 0f,
                $"{mapId}/{mode}: menor folga pairwise ({worstMargin:F2}m, dist={worstPairDist:F2}m no tick {worstTick}).");
        }

        [Test]
        public void PlanetaryMonsterAnimRules_ClipCount_Parsing_Looping_Fallback_AndEvaluateMix8Priority()
        {
            Assert.AreEqual(8, PlanetaryMonsterAnimRules.ClipCount);

            // Parse canonico + prefixos Armature| / Object_5| + sufixo .001 + aliases + preview rejeitado
            Assert.IsTrue(PlanetaryMonsterAnimRules.TryParseClipName("Armature|Idle", out var st) && st == PlanetaryMonsterAnimState.Idle);
            Assert.IsTrue(PlanetaryMonsterAnimRules.TryParseClipName("Object_5|Walk", out st) && st == PlanetaryMonsterAnimState.Walk);
            Assert.IsTrue(PlanetaryMonsterAnimRules.TryParseClipName("Armature|CastMagic.001", out st) && st == PlanetaryMonsterAnimState.CastMagic);
            Assert.IsTrue(PlanetaryMonsterAnimRules.TryParseClipName("Armature|Spawn", out st) && st == PlanetaryMonsterAnimState.Spawn);
            Assert.IsTrue(PlanetaryMonsterAnimRules.TryParseClipName("Armature|Attack", out st) && st == PlanetaryMonsterAnimState.Attack);
            Assert.IsTrue(PlanetaryMonsterAnimRules.TryParseClipName("Armature|Defend", out st) && st == PlanetaryMonsterAnimState.Defend);
            Assert.IsTrue(PlanetaryMonsterAnimRules.TryParseClipName("Armature|Skill", out st) && st == PlanetaryMonsterAnimState.Skill);
            Assert.IsTrue(PlanetaryMonsterAnimRules.TryParseClipName("Armature|Death", out st) && st == PlanetaryMonsterAnimState.Death);
            Assert.IsFalse(PlanetaryMonsterAnimRules.TryParseClipName("__preview__Idle", out _));
            Assert.IsFalse(PlanetaryMonsterAnimRules.TryParseClipName("", out _));

            // IsLooping apenas Idle & Walk
            foreach (PlanetaryMonsterAnimState state in Enum.GetValues(typeof(PlanetaryMonsterAnimState)))
            {
                bool expectedLoop = state == PlanetaryMonsterAnimState.Idle || state == PlanetaryMonsterAnimState.Walk;
                Assert.AreEqual(expectedLoop, PlanetaryMonsterAnimRules.IsLooping(state),
                    $"IsLooping incorreto para {state}.");

                var fallback = PlanetaryMonsterAnimRules.GetRedirectFallback(state);
                Assert.IsTrue(Enum.IsDefined(typeof(PlanetaryMonsterAnimState), fallback),
                    $"Fallback invalido para {state}.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(PlanetaryMonsterAnimRules.GetClipName(state)));
                Assert.Greater(PlanetaryMonsterAnimRules.GetReferenceDurationSec(state), 0f);
            }

            Assert.AreEqual(PlanetaryMonsterAnimState.Skill, PlanetaryMonsterAnimRules.GetRedirectFallback(PlanetaryMonsterAnimState.CastMagic));
            Assert.AreEqual(PlanetaryMonsterAnimState.Attack, PlanetaryMonsterAnimRules.GetRedirectFallback(PlanetaryMonsterAnimState.Skill));
            Assert.AreEqual(PlanetaryMonsterAnimState.Idle, PlanetaryMonsterAnimRules.GetRedirectFallback(PlanetaryMonsterAnimState.Attack));

            // EvaluateMix8 prioridade estrita: Death > Spawn > Skill > CastMagic > Defend > Attack > Walk/Idle
            float[] w = new float[8];
            void AssertSum1(string label)
            {
                float sum = 0f;
                for (int i = 0; i < 8; i++)
                {
                    Assert.IsTrue(IsFinite(w[i]) && w[i] >= 0f, $"{label}: peso[{i}] invalido ({w[i]}).");
                    sum += w[i];
                }
                Assert.AreEqual(1f, sum, 0.0005f, $"{label}: soma dos pesos != 1.0 ({sum}).");
            }

            PlanetaryMonsterAnimRules.EvaluateMix8(1f, 1f, 1f, 1f, 1f, 1f, 1f, w);
            AssertSum1("DeathPriority");
            Assert.AreEqual(1f, w[(int)PlanetaryMonsterAnimState.Death], 0.0005f);

            PlanetaryMonsterAnimRules.EvaluateMix8(1f, 1f, 1f, 1f, 1f, 1f, 0f, w);
            AssertSum1("SpawnPriority");
            Assert.AreEqual(1f, w[(int)PlanetaryMonsterAnimState.Spawn], 0.0005f);

            PlanetaryMonsterAnimRules.EvaluateMix8(1f, 0f, 1f, 1f, 1f, 1f, 0f, w);
            AssertSum1("SkillPriority");
            Assert.AreEqual(1f, w[(int)PlanetaryMonsterAnimState.Skill], 0.0005f);

            PlanetaryMonsterAnimRules.EvaluateMix8(1f, 0f, 1f, 1f, 1f, 0f, 0f, w);
            AssertSum1("CastMagicPriority");
            Assert.AreEqual(1f, w[(int)PlanetaryMonsterAnimState.CastMagic], 0.0005f);

            PlanetaryMonsterAnimRules.EvaluateMix8(1f, 0f, 1f, 1f, 0f, 0f, 0f, w);
            AssertSum1("DefendPriority");
            Assert.AreEqual(1f, w[(int)PlanetaryMonsterAnimState.Defend], 0.0005f);

            PlanetaryMonsterAnimRules.EvaluateMix8(1f, 0f, 1f, 0f, 0f, 0f, 0f, w);
            AssertSum1("AttackPriority");
            Assert.AreEqual(1f, w[(int)PlanetaryMonsterAnimState.Attack], 0.0005f);

            PlanetaryMonsterAnimRules.EvaluateMix8(0.65f, 0f, 0f, 0f, 0f, 0f, 0f, w);
            AssertSum1("WalkIdleBlend");
            Assert.AreEqual(0.65f, w[(int)PlanetaryMonsterAnimState.Walk], 0.0005f);
            Assert.AreEqual(0.35f, w[(int)PlanetaryMonsterAnimState.Idle], 0.0005f);

            PlanetaryMonsterAnimRules.EvaluateMix8(0f, 0f, 0f, 0f, 0f, 0f, 0f, w);
            AssertSum1("PureIdle");
            Assert.AreEqual(1f, w[(int)PlanetaryMonsterAnimState.Idle], 0.0005f);
        }

        [Test]
        public void SelectNextReadySkill_EnforcesSingleTelegraphFairnessGate_Cooldowns_Range_AndPriorities()
        {
            var sapo = PlanetaryMonsterCatalog.GetSpecies("pm_sapo_caldeira");
            var serafim = PlanetaryMonsterCatalog.GetSpecies("pm_serafim_coral");
            Assert.IsNotNull(sapo);
            Assert.IsNotNull(serafim);

            float[] allReady = { 0f, 0f, 0f };

            // 1) Fairness gate: qualquer outro monstro telegrafando -> sempre -1
            Assert.AreEqual(-1, PlanetaryMonsterMovementRules.SelectNextReadySkill(
                sapo, allReady, 5f, anyOtherMonsterTelegraphing: true, hpPct: 0.25f));
            Assert.AreEqual(-1, PlanetaryMonsterMovementRules.SelectNextReadySkill(
                serafim, allReady, 5f, anyOtherMonsterTelegraphing: true, hpPct: 0.90f));

            // 2) Todos em cooldown -> -1
            float[] allCd = { 4f, 6f, 10f };
            Assert.AreEqual(-1, PlanetaryMonsterMovementRules.SelectNextReadySkill(
                sapo, allCd, 5f, anyOtherMonsterTelegraphing: false, hpPct: 0.50f));

            // 3) Fora de alcance -> -1
            float farDist = Math.Max(sapo.Skills[0].RangeMeters, Math.Max(sapo.Skills[1].RangeMeters, sapo.Skills[2].RangeMeters)) + 20f;
            Assert.AreEqual(-1, PlanetaryMonsterMovementRules.SelectNextReadySkill(
                sapo, allReady, farDist, anyOtherMonsterTelegraphing: false, hpPct: 0.30f));

            // 4) Somente slot 0 pronto -> retorna 0
            float[] only0 = { 0f, 5f, 9f };
            Assert.AreEqual(0, PlanetaryMonsterMovementRules.SelectNextReadySkill(
                sapo, only0, 5f, anyOtherMonsterTelegraphing: false, hpPct: 0.90f));

            // 5) HP <= 45% prioriza Ultimate (slot 2)
            Assert.AreEqual(2, PlanetaryMonsterMovementRules.SelectNextReadySkill(
                sapo, allReady, 5f, anyOtherMonsterTelegraphing: false, hpPct: 0.40f));

            // 6) Sem gate e dentro do alcance -> retorna indice valido [0..2]
            int normalPick = PlanetaryMonsterMovementRules.SelectNextReadySkill(
                serafim, allReady, 5f, anyOtherMonsterTelegraphing: false, hpPct: 0.95f);
            Assert.GreaterOrEqual(normalPick, 0);
            Assert.LessOrEqual(normalPick, 2);

            // 7) Habilidade defensiva priorizada com HP <= 72% (acima do limite de 45% da ultimate)
            float[] defCheck = { 0f, 0f, 0f };
            int defPick = PlanetaryMonsterMovementRules.SelectNextReadySkill(
                sapo, defCheck, 5f, anyOtherMonsterTelegraphing: false, hpPct: 0.68f);
            Assert.AreEqual(1, defPick, "pm_sapo_caldeira slot 1 (Couraca de Cinza Densa / Defend) deve ser priorizado em HP <= 72%.");

            // 8) Apex 6 skills (pm_serafim_coral) com array length-6
            float[] allReady6 = { 0f, 0f, 0f, 0f, 0f, 0f };
            Assert.AreEqual(-1, PlanetaryMonsterMovementRules.SelectNextReadySkill(
                serafim, allReady6, 5f, anyOtherMonsterTelegraphing: true, hpPct: 0.25f));

            float[] allCd6 = { 4f, 6f, 8f, 5f, 7f, 12f };
            Assert.AreEqual(-1, PlanetaryMonsterMovementRules.SelectNextReadySkill(
                serafim, allCd6, 5f, anyOtherMonsterTelegraphing: false, hpPct: 0.50f));

            float farDist6 = serafim.AggroRangeMeters + 10f;
            Assert.AreEqual(-1, PlanetaryMonsterMovementRules.SelectNextReadySkill(
                serafim, allReady6, farDist6, anyOtherMonsterTelegraphing: false, hpPct: 0.30f));

            Assert.AreEqual(5, PlanetaryMonsterMovementRules.SelectNextReadySkill(
                serafim, allReady6, 5f, anyOtherMonsterTelegraphing: false, hpPct: 0.40f),
                "Apex length-6 deve priorizar Ultimate (slot 5) em HP <= 45%.");

            Assert.AreEqual(1, PlanetaryMonsterMovementRules.SelectNextReadySkill(
                serafim, allReady6, 5f, anyOtherMonsterTelegraphing: false, hpPct: 0.68f),
                "Apex length-6 deve priorizar WardBastion/Defend (slot 1) em HP <= 72%.");

            Assert.AreEqual(4, PlanetaryMonsterMovementRules.SelectNextReadySkill(
                serafim, allReady6, 5f, anyOtherMonsterTelegraphing: false, hpPct: 0.95f),
                "Apex length-6 em HP alto deve preferir maior slot tatico pronto (slot 4) sem gastar Ward nem Ultimate.");

            // Slot 5 em cooldown + slot 1 em cooldown em HP <= 45%: NAO promove slot 4 como ultimate falsa
            float[] ultAndWardCd6 = { 0f, 10f, 0f, 0f, 0f, 10f };
            Assert.AreEqual(4, PlanetaryMonsterMovementRules.SelectNextReadySkill(
                serafim, ultAndWardCd6, 5f, anyOtherMonsterTelegraphing: false, hpPct: 0.40f));

            // Apenas slots 0 e 5 prontos em HP <= 65% -> escolhe Ultimate (slot 5)
            float[] only0And5Ready = { 0f, 8f, 8f, 8f, 8f, 0f };
            Assert.AreEqual(5, PlanetaryMonsterMovementRules.SelectNextReadySkill(
                serafim, only0And5Ready, 5f, anyOtherMonsterTelegraphing: false, hpPct: 0.55f));
        }

        [Test]
        public void ZeroEmojiScan_AllPlanetaryMonsterScripts_Uss_AndCatalogStrings_HaveNoForbiddenGlyphs()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            var violations = new List<string>();

            // 1) Strings vivas do catalogo
            foreach (var def in PlanetaryMonsterCatalog.AllSpecies)
            {
                void CheckField(string field, string value)
                {
                    int cp = FindFirstForbiddenCodePoint(value);
                    if (cp >= 0) violations.Add($"Catalog/{def.SpeciesId}.{field} U+{cp:X4}");
                }

                CheckField("NamePt", def.NamePt);
                CheckField("NameEn", def.NameEn);
                CheckField("TitlePt", def.TitlePt);
                CheckField("TitleEn", def.TitleEn);
                CheckField("HabitatNotePt", def.HabitatNotePt);
                CheckField("HabitatNoteEn", def.HabitatNoteEn);

                foreach (var sk in def.Skills)
                {
                    CheckField($"{sk.SkillId}.NamePt", sk.NamePt);
                    CheckField($"{sk.SkillId}.NameEn", sk.NameEn);
                    CheckField($"{sk.SkillId}.DescriptionPt", sk.DescriptionPt);
                    CheckField($"{sk.SkillId}.DescriptionEn", sk.DescriptionEn);
                    CheckField($"{sk.SkillId}.CounterplayHintPt", sk.CounterplayHintPt);
                    CheckField($"{sk.SkillId}.CounterplayHintEn", sk.CounterplayHintEn);
                }
            }

            // 2) Arquivos .cs e .uss de PlanetaryMonsters
            string[] files =
            {
                Path.Combine(assetsRoot, "Resources", "UI", "PlanetaryMonsterSkillUx.uss"),
                Path.Combine(assetsRoot, "Scripts", "Core", "Monsters", "PlanetaryMonsterCatalog.cs"),
                Path.Combine(assetsRoot, "Scripts", "Core", "Monsters", "PlanetaryMonsterAnimRules.cs"),
                Path.Combine(assetsRoot, "Scripts", "Core", "Monsters", "PlanetaryMonsterMovementRules.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "Combat", "PlanetaryMonsterAnimationDriver.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "Combat", "PlanetaryMonsterVfxFactory.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "Combat", "PlanetaryMonsterFieldDirector.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "PlanetaryMonsterSkillUxOverlay.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "FerrumIX", "FerrumIXRuntimeController.PlanetaryMonsters.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "NoZero", "NoZeroRuntimeController.PlanetaryMonsters.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "MiragemDeVidro", "MiragemRuntimeController.PlanetaryMonsters.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "SelvaVyr", "SelvaVyrRuntimeController.PlanetaryMonsters.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "FendaDestrocos", "FendaDestrocosRuntimeController.PlanetaryMonsters.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "EclipsePerpetuo", "EclipsePerpetuoRuntimeController.PlanetaryMonsters.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "MarDeNevoa", "MarDeNevoaRuntimeController.PlanetaryMonsters.cs")
            };

            foreach (string file in files)
            {
                Assert.IsTrue(File.Exists(file), $"Arquivo nao encontrado para scan zero-emoji: {file}");
                string[] lines = File.ReadAllLines(file);
                for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
                {
                    int cp = FindFirstForbiddenCodePoint(lines[lineIdx]);
                    if (cp >= 0)
                        violations.Add($"{Path.GetFileName(file)}:{lineIdx + 1} U+{cp:X4}");
                }
            }

            Assert.IsEmpty(violations,
                "Encontrados glifos emoji/tofu proibidos nos arquivos/strings PlanetaryMonsters:\n"
                + string.Join("\n", violations));
        }

        [Test]
        public void SkillUxOverlay_CoversAll65Painter2DArchetypes_AndWave3FallbackSigils()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string overlayPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "PlanetaryMonsterSkillUxOverlay.cs");
            Assert.IsTrue(File.Exists(overlayPath), $"Overlay ausente: {overlayPath}");

            string src = File.ReadAllText(overlayPath);
            int fbStart = src.IndexOf("ResolveFallbackSigilPath", StringComparison.Ordinal);
            Assert.Greater(fbStart, 0, "Metodo ResolveFallbackSigilPath nao encontrado em PlanetaryMonsterSkillUxOverlay.cs.");
            int fbEnd = src.IndexOf("private static string CompactSkillLabel", fbStart, StringComparison.Ordinal);
            Assert.Greater(fbEnd, fbStart, "Fim de ResolveFallbackSigilPath nao encontrado.");

            string paintBody = src.Substring(0, fbStart);
            string fbBody = src.Substring(fbStart, fbEnd - fbStart);

            foreach (PlanetaryMonsterSkillUxArchetype arch in Enum.GetValues(typeof(PlanetaryMonsterSkillUxArchetype)))
            {
                int val = (int)arch;
                string token = $"case PlanetaryMonsterSkillUxArchetype.{arch}:";
                Assert.IsTrue(paintBody.Contains(token),
                    $"Painter2D ausente em PlanetaryMonsterSkillUxOverlay.cs para {arch} ({val}).");

                Assert.IsTrue(fbBody.Contains(token),
                    $"ResolveFallbackSigilPath ausente em PlanetaryMonsterSkillUxOverlay.cs para {arch} ({val}).");
            }

            PlanetaryMonsterSkillUxArchetype[] miniBossArchetypes =
            {
                PlanetaryMonsterSkillUxArchetype.MawCrownDevourer,
                PlanetaryMonsterSkillUxArchetype.TwinSkullOssuary,
                PlanetaryMonsterSkillUxArchetype.CrimsonScorpionArchon,
                PlanetaryMonsterSkillUxArchetype.VolcanicBasaltHound,
                PlanetaryMonsterSkillUxArchetype.TriHeadForgeHydra
            };
            foreach (var mbArch in miniBossArchetypes)
            {
                string mbToken = $"case PlanetaryMonsterSkillUxArchetype.{mbArch}:";
                int caseIdx = fbBody.IndexOf(mbToken, StringComparison.Ordinal);
                Assert.GreaterOrEqual(caseIdx, 0, $"ResolveFallbackSigilPath deve mapear {mbArch}.");
                string after = fbBody.Substring(caseIdx + mbToken.Length);
                var retMatch = Regex.Match(after, @"return\s+([^;]+);");
                Assert.IsTrue(retMatch.Success, $"ResolveFallbackSigilPath sem retorno para {mbArch}.");
                int defaultIdx = after.IndexOf("default:", StringComparison.Ordinal);
                Assert.IsTrue(defaultIdx < 0 || retMatch.Index < defaultIdx,
                    $"Mini-Boss {mbArch} nao pode cair em default: em ResolveFallbackSigilPath.");
                string retExpr = retMatch.Groups[1].Value.Trim();
                Assert.AreNotEqual("PlanetaryMonsterCatalog.SigilMist", retExpr,
                    $"Mini-Boss {mbArch} nao deve cair no sigilo generico SigilMist.");
            }

            string[] requiredFallbackSigils =
            {
                "PlanetaryMonsterCatalog.SigilMirage",
                "PlanetaryMonsterCatalog.SigilJungle",
                "PlanetaryMonsterCatalog.SigilRift",
                "PlanetaryMonsterCatalog.SigilEclipse",
                "PlanetaryMonsterCatalog.SigilStorm"
            };
            foreach (string sigilConst in requiredFallbackSigils)
            {
                Assert.IsTrue(fbBody.Contains($"return {sigilConst};"),
                    $"ResolveFallbackSigilPath deve retornar {sigilConst} para o bioma correspondente.");
            }
        }

        [Test]
        public void VfxAndAnimationScripts_HaveZeroForbiddenBuiltInShaders_AndZeroObsoleteBlendModeAdd()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string[] scripts =
            {
                Path.Combine(assetsRoot, "Scripts", "Presentation", "Combat", "PlanetaryMonsterVfxFactory.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "Combat", "PlanetaryMonsterAnimationDriver.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "Combat", "PlanetaryMonsterFieldDirector.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "KharDunWorldCombatController.StrategicMiniBosses.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "Vfx", "MonsterSkillVfxChoreographyController.cs"),
                Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "PlanetaryMonsterSkillUxOverlay.cs")
            };

            var forbiddenShaderRx = new Regex(
                @"Shader\.Find\s*\(\s*""(Unlit/Transparent|Unlit/Color|Standard|Particles/Standard Unlit)""\s*\)",
                RegexOptions.Compiled);
            var blendAddRx = new Regex(@"EnableKeyword\s*\(\s*""_BLENDMODE_ADD""\s*\)", RegexOptions.Compiled);
            var violations = new List<string>();

            foreach (string file in scripts)
            {
                Assert.IsTrue(File.Exists(file), $"Script VFX ausente: {file}");
                string code = StripCSharpLineComments(File.ReadAllText(file));
                foreach (Match m in forbiddenShaderRx.Matches(code))
                    violations.Add($"{Path.GetFileName(file)}: {m.Value}");
                foreach (Match m in blendAddRx.Matches(code))
                    violations.Add($"{Path.GetFileName(file)}: {m.Value}");
            }

            Assert.IsEmpty(violations,
                "Encontrados shaders Built-In proibidos ou _BLENDMODE_ADD em scripts VFX/Animacao de Planetary/Mini-Boss:\n"
                + string.Join("\n", violations));
        }

        [Test]
        public void SkillUxOverlay_CriticalArcArchetypes_HaveNoInvertedOrUnclosedArcs()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string overlayPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "PlanetaryMonsterSkillUxOverlay.cs");
            Assert.IsTrue(File.Exists(overlayPath), $"Overlay ausente: {overlayPath}");
            string src = StripCSharpLineComments(File.ReadAllText(overlayPath));

            string[] targetArchetypes =
            {
                "SixEyeSeraph",
                "CoralScythe",
                "TwinSkullOssuary",
                "CrimsonScorpionArchon",
                "CyclopsRibForge"
            };

            var violations = new List<string>();

            // 1) SixEyeSeraph nao pode passar span negativo sem ArcDirection ou ordenacao start <= end
            string seraphBlock = ExtractCaseBlock(src, "PlanetaryMonsterSkillUxArchetype", "SixEyeSeraph");
            string seraphCompact = Regex.Replace(seraphBlock, @"\s+", "");
            bool seraphHasSignedSpan = seraphCompact.Contains("?-52f") || seraphCompact.Contains(":-52f");
            foreach (var (args, _) in ExtractArcCalls(seraphBlock))
            {
                if (args.Length >= 4 && !(args[2] == "0f" && args[3] == "360f"))
                {
                    string arg3Compact = Regex.Replace(args[3], @"\s+", "");
                    if (args.Length < 5 && seraphHasSignedSpan && arg3Compact.Contains("span"))
                        violations.Add("SixEyeSeraph: Arc() usa span negativo sem ArcDirection.");
                }
            }

            // 2) Verificacao das 4 inversoes bilaterais de sinal nos arcos esquerdos
            var badPatterns = new (string arch, string[] compactNeedles)[]
            {
                ("CoralScythe", new[] { "118f-sweep-blade*8f", "242f+sweep+blade*8f" }),
                ("TwinSkullOssuary", new[] { "124f-close-rib*6f", "236f+close+rib*6f" }),
                ("CrimsonScorpionArchon", new[] { "110f-sweep", "250f+sweep" }),
                ("CyclopsRibForge", new[] { "130f-close-rib*5f", "230f+close+rib*4f" })
            };
            foreach (var (arch, needles) in badPatterns)
            {
                string blockCompact = Regex.Replace(
                    ExtractCaseBlock(src, "PlanetaryMonsterSkillUxArchetype", arch), @"\s+", "");
                foreach (string needle in needles)
                {
                    if (blockCompact.Contains(needle))
                        violations.Add($"{arch}: sinal bilateral invertido '{needle}'.");
                }
            }

            // 3) Todo arco 0f..360f nos 5 arquetipos criticos deve fechar com ClosePath() antes de Stroke()/Fill()
            foreach (string arch in targetArchetypes)
            {
                string block = ExtractCaseBlock(src, "PlanetaryMonsterSkillUxArchetype", arch);
                foreach (var (args, after) in ExtractArcCalls(block))
                {
                    if (args.Length >= 4 && args[2] == "0f" && args[3] == "360f" && !after.Contains("ClosePath("))
                        violations.Add($"{arch}: Arc(0f, 360f) sem ClosePath() antes de Stroke()/Fill().");
                }
            }

            Assert.IsEmpty(violations,
                "Encontrados problemas de Painter2D.Arc em PlanetaryMonsterSkillUxOverlay.cs:\n"
                + string.Join("\n", violations));
        }

        [Test]
        public void AggroedMonster_AgainstKeepOutObstacle_SlidesTangentiallyInsteadOfStalling()
        {
            var obstacle = new PlanetaryKeepOutZone(0f, 0f, 4.0f);
            float coreRadius = obstacle.Radius + PlanetaryMonsterMovementRules.KeepOutClearanceMargin;
            var keepOuts = new List<PlanetaryKeepOutZone> { obstacle };

            PlanetaryFloorSampler flatFloor = (float x, float z, out bool walkable) =>
            {
                walkable = true;
                return 0f;
            };

            const float startX = 0f;
            const float startZ = -8.5f;
            const float targetSlotX = 0f;
            const float targetSlotZ = 14.0f;
            const float preferredRange = 4.2f;
            // index 0 usa flankAngle = 0 (+PreferredRange, 0), alinhando o slot de ataque em (0, 14) no lado oposto do obstaculo
            const float heroX = targetSlotX - preferredRange;
            const float heroZ = targetSlotZ;

            var agents = new List<PlanetaryMotionAgent>
            {
                new PlanetaryMotionAgent
                {
                    X = startX,
                    Y = 0f,
                    Z = startZ,
                    FloorY = 0f,
                    AnchorX = startX,
                    AnchorZ = startZ,
                    SeparationRadius = 2.0f,
                    MoveSpeed = 5.0f,
                    PreferredRange = preferredRange,
                    LocomotionMode = PlanetaryMonsterLocomotionMode.Grounded,
                    Alive = true
                }
            };

            uint rng = 0x2468ACE1u;
            const float dt = 0.05f;
            float maxAbsX = 0f;
            float maxZ = startZ;
            float totalPathDist = 0f;
            int reversalCount = 0;
            float prevStepDirX = 0f;
            float prevStepDirZ = 0f;
            bool hasPrevStepDir = false;

            for (int tick = 0; tick < 200; tick++)
            {
                float prevX = agents[0].X;
                float prevZ = agents[0].Z;

                PlanetaryMonsterMovementRules.StepPlanetaryLocomotion(
                    agents, 0, dt, heroX, heroZ,
                    combatActive: true, isAggroed: true,
                    keepOuts, flatFloor, isGateBlocked: null, ref rng);

                var a = agents[0];
                Assert.IsTrue(
                    IsFinite(a.X) && IsFinite(a.Y) && IsFinite(a.Z) && IsFinite(a.FloorY)
                    && IsFinite(a.Vx) && IsFinite(a.Vz) && IsFinite(a.YawRad) && IsFinite(a.RollDeg),
                    $"Tick {tick}: estado nao finito ao contornar keep-out circular.");

                float obsDist = Dist2D(a.X, a.Z, obstacle.X, obstacle.Z);
                Assert.GreaterOrEqual(obsDist, coreRadius - 0.05f,
                    $"Tick {tick}: monstro entrou no nucleo do keep-out (dist={obsDist:F2}m < {coreRadius:F2}m).");

                float absX = Math.Abs(a.X);
                if (absX > maxAbsX) maxAbsX = absX;
                if (a.Z > maxZ) maxZ = a.Z;

                float sdx = a.X - prevX;
                float sdz = a.Z - prevZ;
                float stepLen = (float)Math.Sqrt(sdx * sdx + sdz * sdz);
                totalPathDist += stepLen;
                if (stepLen > 0.01f)
                {
                    float nx = sdx / stepLen;
                    float nz = sdz / stepLen;
                    if (hasPrevStepDir && (nx * prevStepDirX + nz * prevStepDirZ) < -0.5f)
                        reversalCount++;
                    prevStepDirX = nx;
                    prevStepDirZ = nz;
                    hasPrevStepDir = true;
                }
            }

            float initialTargetDist = Dist2D(startX, startZ, targetSlotX, targetSlotZ);
            float finalTargetDist = Dist2D(agents[0].X, agents[0].Z, targetSlotX, targetSlotZ);

            Assert.GreaterOrEqual(maxAbsX, coreRadius * 0.75f,
                $"Monstro nao deslizou tangencialmente ao redor do keep-out (maxAbsX={maxAbsX:F2}m, coreR={coreRadius:F2}m).");
            Assert.Greater(maxZ, coreRadius,
                $"Monstro nao ultrapassou o lado oposto do keep-out (maxZ={maxZ:F2}m, coreR={coreRadius:F2}m).");
            Assert.LessOrEqual(finalTargetDist, initialTargetDist * 0.25f,
                $"Progresso insuficiente rumo ao slot do heroi (inicial={initialTargetDist:F2}m, final={finalTargetDist:F2}m, pos=({agents[0].X:F2},{agents[0].Z:F2})).");
            Assert.Greater(totalPathDist, initialTargetDist * 0.75f,
                $"Monstro travou com deslocamento total insuficiente ({totalPathDist:F2}m).");
            Assert.LessOrEqual(reversalCount, 8,
                $"Monstro oscilou excessivamente contra o keep-out ({reversalCount} inversoes de direcao).");
        }

        [Test]
        public void CanRelaxTo_AndApplyRelaxedPosition_IgnoreNonFiniteFloorAndAllowEscape()
        {
            PlanetaryFloorSampler flatFloor = (float x, float z, out bool walkable) =>
            {
                walkable = true;
                return 0f;
            };

            // 1) Sampler retornando NaN / +Inf / -Inf (mesmo com walkable=true) nunca corrompe X/Y/Z/FloorY
            PlanetaryFloorSampler[] badSamplers =
            {
                (float x, float z, out bool walkable) => { walkable = true; return float.NaN; },
                (float x, float z, out bool walkable) => { walkable = true; return float.PositiveInfinity; },
                (float x, float z, out bool walkable) => { walkable = true; return float.NegativeInfinity; },
                (float x, float z, out bool walkable) =>
                {
                    walkable = true;
                    return (Math.Abs(x) > 1.5f || Math.Abs(z) > 1.5f) ? float.NaN : 0f;
                }
            };

            for (int s = 0; s < badSamplers.Length; s++)
            {
                var agents = new List<PlanetaryMotionAgent>
                {
                    new PlanetaryMotionAgent
                    {
                        X = 0f, Y = 0f, Z = 0f, FloorY = 0f,
                        SeparationRadius = 3.0f,
                        LocomotionMode = PlanetaryMonsterLocomotionMode.Grounded,
                        Alive = true
                    },
                    new PlanetaryMotionAgent
                    {
                        X = 1.0f, Y = 1.5f, Z = 0f, FloorY = 0f,
                        HoverHeight = 1.5f,
                        BobPhase = 0f,
                        SeparationRadius = 3.0f,
                        LocomotionMode = PlanetaryMonsterLocomotionMode.Floating3D,
                        Alive = true
                    }
                };

                PlanetaryMonsterMovementRules.EnforcePlanetaryPairwiseSeparation(
                    agents, null, badSamplers[s], null, iterations: 6);

                Assert.IsTrue(
                    IsFinite(agents[0].X) && IsFinite(agents[0].Y) && IsFinite(agents[0].Z) && IsFinite(agents[0].FloorY),
                    $"Sampler invalido[{s}] escreveu NaN/Inf no agente 0.");
                Assert.IsTrue(
                    IsFinite(agents[1].X) && IsFinite(agents[1].Y) && IsFinite(agents[1].Z) && IsFinite(agents[1].FloorY),
                    $"Sampler invalido[{s}] escreveu NaN/Inf no agente 1.");
                Assert.AreEqual(0f, agents[0].X, 1e-6f, $"Sampler invalido[{s}] deslocou agente 0 em X.");
                Assert.AreEqual(0f, agents[0].Z, 1e-6f, $"Sampler invalido[{s}] deslocou agente 0 em Z.");
                Assert.AreEqual(1.0f, agents[1].X, 1e-6f, $"Sampler invalido[{s}] deslocou agente 1 em X.");
                Assert.AreEqual(0f, agents[1].Z, 1e-6f, $"Sampler invalido[{s}] deslocou agente 1 em Z.");
            }

            // 2) Keep-outs com campos NaN/Inf sao ignorados sem impedir separacao segura
            var badKeepOuts = new List<PlanetaryKeepOutZone>
            {
                new PlanetaryKeepOutZone(float.NaN, 0f, 5.0f),
                new PlanetaryKeepOutZone(0f, float.PositiveInfinity, 5.0f)
            };
            var badKoAgents = new List<PlanetaryMotionAgent>
            {
                new PlanetaryMotionAgent { X = 0f, Y = 0f, Z = 0f, FloorY = 0f, SeparationRadius = 3.0f, Alive = true },
                new PlanetaryMotionAgent { X = 1.0f, Y = 0f, Z = 0f, FloorY = 0f, SeparationRadius = 3.0f, Alive = true }
            };
            PlanetaryMonsterMovementRules.EnforcePlanetaryPairwiseSeparation(
                badKoAgents, badKeepOuts, flatFloor, null, iterations: 6);
            Assert.IsTrue(IsFinite(badKoAgents[0].X) && IsFinite(badKoAgents[0].Z)
                && IsFinite(badKoAgents[1].X) && IsFinite(badKoAgents[1].Z));
            Assert.GreaterOrEqual(
                Dist2D(badKoAgents[0].X, badKoAgents[0].Z, badKoAgents[1].X, badKoAgents[1].Z),
                6.0f - 0.05f,
                "Keep-out com NaN/Inf bloqueou separacao valida.");

            // 3) Iniciando dentro de keep-out: agente externo escapa para fora e interno nao afunda mais
            var keepOuts = new List<PlanetaryKeepOutZone> { new PlanetaryKeepOutZone(0f, 0f, 10.0f) };
            var asymmetric = new List<PlanetaryMotionAgent>
            {
                new PlanetaryMotionAgent
                {
                    X = 4.0f, Y = 1.5f, Z = 0f, FloorY = 0f,
                    HoverHeight = 1.5f, BobPhase = 0f,
                    SeparationRadius = 3.0f,
                    LocomotionMode = PlanetaryMonsterLocomotionMode.Floating3D,
                    Alive = true
                },
                new PlanetaryMotionAgent
                {
                    X = 2.0f, Y = 0f, Z = 0f, FloorY = 0f,
                    SeparationRadius = 3.0f,
                    LocomotionMode = PlanetaryMonsterLocomotionMode.Grounded,
                    Alive = true
                }
            };

            PlanetaryMonsterMovementRules.EnforcePlanetaryPairwiseSeparation(
                asymmetric, keepOuts, flatFloor, null, iterations: 6);

            Assert.IsTrue(
                IsFinite(asymmetric[0].X) && IsFinite(asymmetric[0].Y) && IsFinite(asymmetric[0].Z) && IsFinite(asymmetric[0].FloorY)
                && IsFinite(asymmetric[1].X) && IsFinite(asymmetric[1].Y) && IsFinite(asymmetric[1].Z) && IsFinite(asymmetric[1].FloorY));

            float outerDist = Dist2D(asymmetric[0].X, asymmetric[0].Z, 0f, 0f);
            float innerDist = Dist2D(asymmetric[1].X, asymmetric[1].Z, 0f, 0f);
            Assert.Greater(outerDist, 4.5f,
                $"Agente externo deveria escapar para fora do keep-out (dist={outerDist:F2}m).");
            Assert.GreaterOrEqual(innerDist, 2.0f - 1e-4f,
                $"Agente interno nao deveria afundar mais no keep-out (dist={innerDist:F2}m).");
            Assert.GreaterOrEqual(
                Dist2D(asymmetric[0].X, asymmetric[0].Z, asymmetric[1].X, asymmetric[1].Z),
                6.0f - 0.05f,
                "Separacao nao foi concluida via escape para fora do keep-out.");

            // 4) Par simetrico dentro do keep-out: ambos escapam para fora simultaneamente
            var symmetric = new List<PlanetaryMotionAgent>
            {
                new PlanetaryMotionAgent { X = -2.0f, Y = 0f, Z = 0f, FloorY = 0f, SeparationRadius = 3.5f, Alive = true },
                new PlanetaryMotionAgent { X = 2.0f, Y = 0f, Z = 0f, FloorY = 0f, SeparationRadius = 3.5f, Alive = true }
            };

            PlanetaryMonsterMovementRules.EnforcePlanetaryPairwiseSeparation(
                symmetric, keepOuts, flatFloor, null, iterations: 6);

            Assert.IsTrue(IsFinite(symmetric[0].X) && IsFinite(symmetric[0].Z)
                && IsFinite(symmetric[1].X) && IsFinite(symmetric[1].Z));
            Assert.Greater(Dist2D(symmetric[0].X, symmetric[0].Z, 0f, 0f), 2.5f,
                "Agente simetrico 0 deveria escapar para fora do keep-out.");
            Assert.Greater(Dist2D(symmetric[1].X, symmetric[1].Z, 0f, 0f), 2.5f,
                "Agente simetrico 1 deveria escapar para fora do keep-out.");
            Assert.GreaterOrEqual(
                Dist2D(symmetric[0].X, symmetric[0].Z, symmetric[1].X, symmetric[1].Z),
                7.0f - 0.05f,
                "Par simetrico dentro do keep-out nao alcancou separacao minima.");
        }

        private static float Dist2D(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx;
            float dz = az - bz;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
