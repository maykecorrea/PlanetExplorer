using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.SquadBattle;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Parity and hygiene guard for Conquest RTS skill icons (77 pre-existing + 137 new = 214 verified IDs).
    /// Pure-Core EditMode test (no engine or editor dependencies) so E2EHarness.dll runs it on .NET.
    /// </summary>
    public sealed class ConquestSkillIcons137ParityTests
    {
        private const int ExpectedPreExistingCount = 77;
        private const int ExpectedNewConquestIconCount = 137;
        private const int ExpectedTotalVerifiedCount = ExpectedPreExistingCount + ExpectedNewConquestIconCount;
        private const long MinSkillPngBytes = 1024L;
        private const int ExpectedIconWidth = 256;
        private const int ExpectedIconHeight = 256;
        private const byte ExpectedBitDepth = 8;
        private const byte ExpectedColorTypeRgba = 6;

        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        private static readonly Regex GuidRegex =
            new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline);
        private static readonly Regex TextureTypeSpriteRegex =
            new Regex(@"^\s*textureType:\s*8\s*$", RegexOptions.Multiline);
        private static readonly Regex SpriteModeSingleRegex =
            new Regex(@"^\s*spriteMode:\s*1\s*$", RegexOptions.Multiline);
        private static readonly Regex AlphaIsTransparencyRegex =
            new Regex(@"^\s*alphaIsTransparency:\s*1\s*$", RegexOptions.Multiline);
        private static readonly Regex VerifiedSetHeaderRegex =
            new Regex(@"VerifiedSkillIconIds\s*=\s*new\s+HashSet<string>\s*\([^)]*\)\s*\{", RegexOptions.Singleline);
        private static readonly Regex StringLiteralRegex =
            new Regex(@"""([^""\\]*)""");
        private static readonly Regex DirectSkillIdRegex =
            new Regex(@"\bSkillId\s*=\s*""([^""]+)""");
        private static readonly Regex IconIdNamedArgRegex =
            new Regex(@"\biconId\s*:\s*""([^""]+)""");

        private static readonly string[] PreExisting77SkillIconIds =
        {
            "alq_acid_flask", "alq_nanosoro", "anu_corte_soberano", "anu_espiral_borboleta",
            "anu_julgamento_anu", "anu_lamina_astral", "arc_fire", "arc_flare",
            "ati_headshot_aim", "ati_photon_rain", "cav_abis", "cav_armor_pact",
            "cav_colap", "cav_onda", "cav_rupt", "cav_sang",
            "cro_haste", "cro_meteor", "emi_alpha_sleep", "emi_inspire",
            "esp_phase_barrage", "esp_venom_blade", "eter_campo_gravidade", "eter_meteoro_dual",
            "hol_prism_beam", "hol_singularity_clone", "inv_bahamut", "inv_titan_solar",
            "lan_meteor_lance", "lan_orbital_drop", "leg_bal_barrage", "leg_bal_star_salvo",
            "leg_beo_petrify_blade", "leg_beo_shock", "leg_cld_meteorain", "leg_cld_omnislash",
            "leg_gem_abissal", "leg_gem_asura", "leg_gem_celeste", "leg_gem_eclipse",
            "leg_mel_break_armor", "leg_mel_system_crash", "leg_mus_arm", "leg_mus_head",
            "leg_orl_solar_cleave", "leg_orl_trinity_blade", "leg_pal_nova", "leg_pal_stasis",
            "leg_rei_holy", "leg_rei_solar_breath", "lum_holy", "lum_restore",
            "mon_chakra", "mon_shock", "nuc_big_bang", "nuc_stellar_pulse",
            "ora_stasis_prison", "ora_temporal_collapse", "psi_drain", "psi_petrify",
            "ron_ashura", "ron_masamune", "saq_backstab", "saq_phantom_heist",
            "sin_cosmic_symphony", "sin_vital_pulse", "suc_rush", "suc_shrapnel",
            "tec_entropy_dance", "tec_siphon_dance", "ter_cryo_bloom", "ter_tectonic",
            "van_bastion_taunt", "van_titan_slam", "vaz_buraco_negro", "vaz_chuva_meteoros",
            "vaz_colapso_apocalipse",
        };

        private readonly struct ParsedAbilityCall
        {
            public readonly string SourceLabel;
            public readonly string SkillId;
            public readonly string IconId;

            public ParsedAbilityCall(string sourceLabel, string skillId, string iconId)
            {
                SourceLabel = sourceLabel;
                SkillId = skillId;
                IconId = iconId;
            }

            public string EffectiveIconId => string.IsNullOrEmpty(IconId) ? SkillId : IconId;
        }

        private static string FindRepoRoot()
        {
            string[] startCandidates =
            {
                Directory.GetCurrentDirectory(),
                AppContext.BaseDirectory,
            };

            foreach (string start in startCandidates)
            {
                string dir = start;
                for (int depth = 0; depth < 10 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string marker = Path.Combine(dir, "Game", "Assets", "Scripts", "Core", "SquadBattle", "SquadConquestCatalog.cs");
                    if (File.Exists(marker))
                        return dir;

                    string gameMarker = Path.Combine(dir, "Assets", "Scripts", "Core", "SquadBattle", "SquadConquestCatalog.cs");
                    if (File.Exists(gameMarker))
                        return Directory.GetParent(dir)?.FullName ?? dir;

                    dir = Directory.GetParent(dir)?.FullName;
                }
            }

            Assert.Fail($"Nao foi possivel localizar a raiz do repositorio a partir de '{Directory.GetCurrentDirectory()}'.");
            return string.Empty;
        }

        private static string GetSkillsDir(string repoRoot)
        {
            return Path.Combine(repoRoot, "Game", "Assets", "Resources", "Textures", "UI", "Skills");
        }

        private static string GetConquestCatalogPath(string repoRoot)
        {
            return Path.Combine(repoRoot, "Game", "Assets", "Scripts", "Core", "SquadBattle", "SquadConquestCatalog.cs");
        }

        private static string GetExpandedRosterCatalogPath(string repoRoot)
        {
            return Path.Combine(repoRoot, "Game", "Assets", "Scripts", "Core", "SquadBattle", "SquadExpandedRosterCatalog.cs");
        }

        private static HashSet<string> GetRuntimeVerifiedSkillIconIds()
        {
            FieldInfo field = typeof(SquadConquestCatalog).GetField(
                "VerifiedSkillIconIds",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(field, "Campo privado estatico SquadConquestCatalog.VerifiedSkillIconIds nao encontrado.");

            var set = field.GetValue(null) as HashSet<string>;
            Assert.IsNotNull(set, "SquadConquestCatalog.VerifiedSkillIconIds deve ser HashSet<string> nao nulo.");
            return set;
        }

        private static string InvokeResolveCatalogAbilityIconKey(string id, SquadAbilityKind kind)
        {
            MethodInfo method = typeof(SquadConquestCatalog).GetMethod(
                "ResolveCatalogAbilityIconKey",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(method, "Metodo SquadConquestCatalog.ResolveCatalogAbilityIconKey nao encontrado.");

            return method.Invoke(null, new object[] { id, kind }) as string;
        }

        private static string StripCSharpCommentsPreservingStrings(string source)
        {
            var sb = new System.Text.StringBuilder(source.Length);
            bool inString = false;
            bool inChar = false;
            bool inVerbatim = false;
            bool inLineComment = false;
            bool inBlockComment = false;

            for (int i = 0; i < source.Length; i++)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n')
                    {
                        inLineComment = false;
                        sb.Append(c);
                    }
                    continue;
                }

                if (inBlockComment)
                {
                    if (c == '*' && next == '/')
                    {
                        inBlockComment = false;
                        i++;
                    }
                    else if (c == '\n')
                    {
                        sb.Append(c);
                    }
                    continue;
                }

                if (inString)
                {
                    sb.Append(c);
                    if (inVerbatim)
                    {
                        if (c == '"' && next == '"')
                        {
                            sb.Append(next);
                            i++;
                        }
                        else if (c == '"')
                        {
                            inString = false;
                            inVerbatim = false;
                        }
                    }
                    else
                    {
                        if (c == '\\' && i + 1 < source.Length)
                        {
                            sb.Append(next);
                            i++;
                        }
                        else if (c == '"')
                        {
                            inString = false;
                        }
                    }
                    continue;
                }

                if (inChar)
                {
                    sb.Append(c);
                    if (c == '\\' && i + 1 < source.Length)
                    {
                        sb.Append(next);
                        i++;
                    }
                    else if (c == '\'')
                    {
                        inChar = false;
                    }
                    continue;
                }

                if (c == '/' && next == '/')
                {
                    inLineComment = true;
                    i++;
                    continue;
                }

                if (c == '/' && next == '*')
                {
                    inBlockComment = true;
                    i++;
                    continue;
                }

                if (c == '@' && next == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    sb.Append(c);
                    sb.Append(next);
                    i++;
                    continue;
                }

                if (c == '"')
                {
                    inString = true;
                    sb.Append(c);
                    continue;
                }

                if (c == '\'')
                {
                    inChar = true;
                    sb.Append(c);
                    continue;
                }

                sb.Append(c);
            }

            return sb.ToString();
        }

        private static List<string> ParseSourceVerifiedSkillIconIds(string catalogSourceWithoutComments)
        {
            Match header = VerifiedSetHeaderRegex.Match(catalogSourceWithoutComments);
            Assert.IsTrue(header.Success, "Declaracao de VerifiedSkillIconIds nao encontrada em SquadConquestCatalog.cs.");

            int braceStart = header.Index + header.Length;
            int braceEnd = catalogSourceWithoutComments.IndexOf('}', braceStart);
            Assert.Greater(braceEnd, braceStart, "Fechamento '}' de VerifiedSkillIconIds nao encontrado.");

            string body = catalogSourceWithoutComments.Substring(braceStart, braceEnd - braceStart);
            var ids = new List<string>();
            foreach (Match m in StringLiteralRegex.Matches(body))
                ids.Add(m.Groups[1].Value);

            return ids;
        }

        private static List<ParsedAbilityCall> ExtractAbilityCalls(string sourceWithoutComments, string methodName, string label)
        {
            var calls = new List<ParsedAbilityCall>();
            var callRegex = new Regex(@"\b" + Regex.Escape(methodName) + @"\s*\(");

            foreach (Match m in callRegex.Matches(sourceWithoutComments))
            {
                int i = m.Index + m.Length;
                int depth = 1;
                bool inString = false;
                bool escaped = false;
                int argStart = i;

                while (i < sourceWithoutComments.Length && depth > 0)
                {
                    char c = sourceWithoutComments[i];
                    if (inString)
                    {
                        if (escaped) escaped = false;
                        else if (c == '\\') escaped = true;
                        else if (c == '"') inString = false;
                    }
                    else
                    {
                        if (c == '"') inString = true;
                        else if (c == '(') depth++;
                        else if (c == ')') depth--;
                    }
                    i++;
                }

                if (depth != 0)
                    continue;

                string args = sourceWithoutComments.Substring(argStart, (i - 1) - argStart);
                Match firstArg = Regex.Match(args, @"^\s*""([^""]+)""");
                if (!firstArg.Success)
                    continue;

                string skillId = firstArg.Groups[1].Value;
                Match iconMatch = IconIdNamedArgRegex.Match(args);
                string iconId = iconMatch.Success ? iconMatch.Groups[1].Value : null;
                calls.Add(new ParsedAbilityCall(label, skillId, iconId));
            }

            return calls;
        }

        private static uint ReadBigEndianUInt32(byte[] buffer, int offset)
        {
            return ((uint)buffer[offset] << 24)
                 | ((uint)buffer[offset + 1] << 16)
                 | ((uint)buffer[offset + 2] << 8)
                 | buffer[offset + 3];
        }

        [Test]
        public void VerifiedSkillIconIds_HasExact214UniqueEntries_AndAllExistWithMetaOnDisk()
        {
            string repoRoot = FindRepoRoot();
            string skillsDir = GetSkillsDir(repoRoot);
            Assert.IsTrue(Directory.Exists(skillsDir), $"Pasta ausente: {skillsDir}");

            string rawSource = File.ReadAllText(GetConquestCatalogPath(repoRoot));
            string cleanSource = StripCSharpCommentsPreservingStrings(rawSource);
            List<string> sourceIds = ParseSourceVerifiedSkillIconIds(cleanSource);

            Assert.AreEqual(ExpectedTotalVerifiedCount, sourceIds.Count,
                $"SquadConquestCatalog.VerifiedSkillIconIds deve conter exatamente {ExpectedTotalVerifiedCount} literais (77 + 137), encontrado {sourceIds.Count}.");

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var duplicates = new List<string>();
            var blanks = new List<string>();
            for (int i = 0; i < sourceIds.Count; i++)
            {
                string id = sourceIds[i];
                if (string.IsNullOrWhiteSpace(id))
                    blanks.Add($"index {i}");
                else if (!seen.Add(id))
                    duplicates.Add(id);
            }

            Assert.IsEmpty(blanks, "Entradas vazias/em branco em VerifiedSkillIconIds: " + string.Join(", ", blanks));
            Assert.IsEmpty(duplicates, "IDs duplicados em VerifiedSkillIconIds: " + string.Join(", ", duplicates));

            HashSet<string> runtimeSet = GetRuntimeVerifiedSkillIconIds();
            Assert.AreEqual(ExpectedTotalVerifiedCount, runtimeSet.Count,
                $"HashSet runtime VerifiedSkillIconIds deve ter exatamente {ExpectedTotalVerifiedCount} entradas, encontrado {runtimeSet.Count}.");
            Assert.IsTrue(runtimeSet.SetEquals(seen),
                "Conjunto runtime VerifiedSkillIconIds diverge da lista declarada no codigo-fonte.");

            var problems = new List<string>();
            foreach (string id in sourceIds)
            {
                string pngPath = Path.Combine(skillsDir, id + ".png");
                string metaPath = pngPath + ".meta";
                if (!File.Exists(pngPath))
                    problems.Add($"{id}: PNG ausente");
                else if (new FileInfo(pngPath).Length <= MinSkillPngBytes)
                    problems.Add($"{id}: PNG <= {MinSkillPngBytes} bytes ({new FileInfo(pngPath).Length})");

                if (!File.Exists(metaPath))
                    problems.Add($"{id}: .png.meta ausente");
            }

            Assert.IsEmpty(problems, "Problemas nos 214 icones verificados:\n" + string.Join("\n", problems));
        }

        [Test]
        public void New137ConquestSkillIcons_Are256x256RgbaPngs_WithSpriteAlphaMeta()
        {
            string repoRoot = FindRepoRoot();
            string skillsDir = GetSkillsDir(repoRoot);
            Assert.IsTrue(Directory.Exists(skillsDir), $"Pasta ausente: {skillsDir}");

            var preExistingSet = new HashSet<string>(PreExisting77SkillIconIds, StringComparer.OrdinalIgnoreCase);
            Assert.AreEqual(ExpectedPreExistingCount, PreExisting77SkillIconIds.Length,
                $"Lista base de icones pre-existentes deve ter {ExpectedPreExistingCount} itens.");
            Assert.AreEqual(ExpectedPreExistingCount, preExistingSet.Count,
                "Lista base PreExisting77SkillIconIds nao deve ter duplicatas.");

            HashSet<string> runtimeSet = GetRuntimeVerifiedSkillIconIds();
            Assert.AreEqual(ExpectedTotalVerifiedCount, runtimeSet.Count,
                $"Esperados {ExpectedTotalVerifiedCount} IDs em VerifiedSkillIconIds antes de extrair os {ExpectedNewConquestIconCount} novos.");

            var missingPreExisting = preExistingSet.Where(id => !runtimeSet.Contains(id)).OrderBy(id => id).ToList();
            Assert.IsEmpty(missingPreExisting,
                "IDs pre-existentes removidos de VerifiedSkillIconIds: " + string.Join(", ", missingPreExisting));

            var new137Ids = runtimeSet.Where(id => !preExistingSet.Contains(id)).OrderBy(id => id, StringComparer.OrdinalIgnoreCase).ToList();
            Assert.AreEqual(ExpectedNewConquestIconCount, new137Ids.Count,
                $"Esperados exatamente {ExpectedNewConquestIconCount} novos icones Conquest (214 - 77), encontrado {new137Ids.Count}.");

            var problems = new List<string>();
            byte[] header = new byte[33];

            foreach (string id in new137Ids)
            {
                string pngPath = Path.Combine(skillsDir, id + ".png");
                string metaPath = pngPath + ".meta";

                if (!File.Exists(pngPath))
                {
                    problems.Add($"{id}: PNG ausente");
                    continue;
                }

                long length = new FileInfo(pngPath).Length;
                if (length <= MinSkillPngBytes)
                {
                    problems.Add($"{id}: PNG pequeno demais ({length} bytes)");
                    continue;
                }

                int read;
                using (FileStream fs = File.OpenRead(pngPath))
                    read = fs.Read(header, 0, header.Length);

                if (read < 26)
                {
                    problems.Add($"{id}: header PNG truncado ({read} bytes)");
                    continue;
                }

                bool sigOk = true;
                for (int s = 0; s < PngSignature.Length; s++)
                {
                    if (header[s] != PngSignature[s])
                    {
                        sigOk = false;
                        break;
                    }
                }

                if (!sigOk)
                {
                    problems.Add($"{id}: assinatura PNG invalida");
                    continue;
                }

                uint ihdrLen = ReadBigEndianUInt32(header, 8);
                bool isIhdr = header[12] == (byte)'I' && header[13] == (byte)'H' && header[14] == (byte)'D' && header[15] == (byte)'R';
                if (ihdrLen != 13 || !isIhdr)
                {
                    problems.Add($"{id}: chunk IHDR invalido (len={ihdrLen})");
                    continue;
                }

                uint width = ReadBigEndianUInt32(header, 16);
                uint height = ReadBigEndianUInt32(header, 20);
                byte bitDepth = header[24];
                byte colorType = header[25];

                if (width != ExpectedIconWidth || height != ExpectedIconHeight || bitDepth != ExpectedBitDepth || colorType != ExpectedColorTypeRgba)
                {
                    problems.Add($"{id}: formato PNG inesperado {width}x{height} bitDepth={bitDepth} colorType={colorType} (esperado 256x256 8-bit RGBA colorType=6)");
                }

                if (!File.Exists(metaPath))
                {
                    problems.Add($"{id}: .png.meta ausente");
                    continue;
                }

                string metaText = File.ReadAllText(metaPath);
                if (!GuidRegex.IsMatch(metaText))
                    problems.Add($"{id}: guid lowercase 32-hex ausente/invalido no .meta");
                if (!TextureTypeSpriteRegex.IsMatch(metaText))
                    problems.Add($"{id}: textureType: 8 ausente no .meta");
                if (!SpriteModeSingleRegex.IsMatch(metaText))
                    problems.Add($"{id}: spriteMode: 1 ausente no .meta");
                if (!AlphaIsTransparencyRegex.IsMatch(metaText))
                    problems.Add($"{id}: alphaIsTransparency: 1 ausente no .meta");
            }

            Assert.IsEmpty(problems,
                $"Falhas de validacao PNG/meta nos {ExpectedNewConquestIconCount} novos icones Conquest:\n" + string.Join("\n", problems));
        }

        [Test]
        public void AllConquestAndExpandedRosterSkillIds_ResolveToDedicatedExistingPng()
        {
            SquadConquestCatalog.EnsureInitialized();
            string repoRoot = FindRepoRoot();
            string resourcesRoot = Path.Combine(repoRoot, "Game", "Assets", "Resources");
            string skillsDir = GetSkillsDir(repoRoot);

            string sccClean = StripCSharpCommentsPreservingStrings(File.ReadAllText(GetConquestCatalogPath(repoRoot)));
            string serClean = StripCSharpCommentsPreservingStrings(File.ReadAllText(GetExpandedRosterCatalogPath(repoRoot)));

            var parsedCalls = new List<ParsedAbilityCall>();
            parsedCalls.AddRange(ExtractAbilityCalls(sccClean, "Ab", "SquadConquestCatalog.Ab"));
            parsedCalls.AddRange(ExtractAbilityCalls(serClean, "MakeAb", "SquadExpandedRosterCatalog.MakeAb"));

            Assert.Greater(parsedCalls.Count, 200,
                $"Esperadas >200 chamadas Ab()/MakeAb() combinadas, encontrado {parsedCalls.Count}.");

            var directIds = new List<string>();
            foreach (Match m in DirectSkillIdRegex.Matches(sccClean))
                directIds.Add(m.Groups[1].Value);
            foreach (Match m in DirectSkillIdRegex.Matches(serClean))
                directIds.Add(m.Groups[1].Value);

            foreach (string id in directIds)
                parsedCalls.Add(new ParsedAbilityCall("DirectSkillId", id, null));

            HashSet<string> verifiedSet = GetRuntimeVerifiedSkillIconIds();
            var missingOrUnresolved = new List<string>();

            foreach (ParsedAbilityCall call in parsedCalls)
            {
                string effectiveId = call.EffectiveIconId;
                if (!verifiedSet.Contains(effectiveId))
                    missingOrUnresolved.Add($"{call.SourceLabel}({call.SkillId} -> {effectiveId}): ausente em VerifiedSkillIconIds");

                string resolved = InvokeResolveCatalogAbilityIconKey(effectiveId, SquadAbilityKind.Damage);
                if (!string.Equals(resolved, effectiveId, StringComparison.OrdinalIgnoreCase))
                    missingOrUnresolved.Add($"{call.SourceLabel}({call.SkillId} -> {effectiveId}): ResolveCatalogAbilityIconKey retornou '{resolved}'");

                string pngPath = Path.Combine(skillsDir, effectiveId + ".png");
                if (!File.Exists(pngPath) || new FileInfo(pngPath).Length <= MinSkillPngBytes)
                    missingOrUnresolved.Add($"{call.SourceLabel}({call.SkillId} -> {effectiveId}): PNG ausente ou <= {MinSkillPngBytes} bytes em Textures/UI/Skills/");
            }

            // Runtime verification over all registered units and Archon generals.
            foreach (SquadUnitDef unit in SquadCatalog.AllUnits)
            {
                if (unit?.UnitAbilities == null) continue;
                for (int i = 0; i < unit.UnitAbilities.Length; i++)
                {
                    SquadAbilityDef ab = unit.UnitAbilities[i];
                    if (ab == null) continue;
                    ValidateRuntimeAbilityIcon(resourcesRoot, skillsDir, verifiedSet, $"Unit[{unit.Id}].{ab.SkillId}", ab.IconKey, missingOrUnresolved);
                }
            }

            foreach (SquadArchonGeneralDef gen in SquadConquestCatalog.ArchonGenerals)
            {
                if (gen?.HeroDef?.Abilities != null)
                {
                    for (int i = 0; i < gen.HeroDef.Abilities.Count; i++)
                    {
                        SquadAbilityDef ab = gen.HeroDef.Abilities[i];
                        if (ab == null) continue;
                        ValidateRuntimeAbilityIcon(resourcesRoot, skillsDir, verifiedSet, $"General[{gen.GeneralId}].{ab.SkillId}", ab.IconKey, missingOrUnresolved);
                    }
                }

                if (gen?.HeroDef?.Body?.UnitAbilities != null)
                {
                    for (int i = 0; i < gen.HeroDef.Body.UnitAbilities.Length; i++)
                    {
                        SquadAbilityDef ab = gen.HeroDef.Body.UnitAbilities[i];
                        if (ab == null) continue;
                        ValidateRuntimeAbilityIcon(resourcesRoot, skillsDir, verifiedSet, $"GeneralBody[{gen.GeneralId}].{ab.SkillId}", ab.IconKey, missingOrUnresolved);
                    }
                }
            }

            Assert.IsEmpty(missingOrUnresolved,
                "Habilidades sem icone dedicado valido em Textures/UI/Skills/:\n" + string.Join("\n", missingOrUnresolved));
        }

        private static void ValidateRuntimeAbilityIcon(
            string resourcesRoot,
            string skillsDir,
            HashSet<string> verifiedSet,
            string owner,
            string iconKey,
            List<string> problems)
        {
            if (string.IsNullOrWhiteSpace(iconKey))
            {
                problems.Add($"{owner}: IconKey vazio em runtime");
                return;
            }

            if (iconKey.IndexOf('/') >= 0)
            {
                string fullPath = Path.Combine(resourcesRoot, iconKey.Replace('/', Path.DirectorySeparatorChar) + ".png");
                if (!File.Exists(fullPath) || new FileInfo(fullPath).Length <= MinSkillPngBytes)
                    problems.Add($"{owner}: path IconKey '{iconKey}' ausente ou <= {MinSkillPngBytes} bytes");
                return;
            }

            if (!verifiedSet.Contains(iconKey))
                problems.Add($"{owner}: IconKey '{iconKey}' nao consta em VerifiedSkillIconIds");

            string pngPath = Path.Combine(skillsDir, iconKey + ".png");
            if (!File.Exists(pngPath) || new FileInfo(pngPath).Length <= MinSkillPngBytes)
                problems.Add($"{owner}: PNG '{iconKey}.png' ausente ou <= {MinSkillPngBytes} bytes");
        }

        [Test]
        public void AllSkillIconMetas_HaveValidUniqueGuids()
        {
            string repoRoot = FindRepoRoot();
            string skillsDir = GetSkillsDir(repoRoot);
            Assert.IsTrue(Directory.Exists(skillsDir), $"Pasta ausente: {skillsDir}");

            string[] topPngs = Directory.GetFiles(skillsDir, "*.png", SearchOption.TopDirectoryOnly);
            Assert.GreaterOrEqual(topPngs.Length, ExpectedTotalVerifiedCount,
                $"Esperados ao menos {ExpectedTotalVerifiedCount} PNGs em Textures/UI/Skills/, encontrado {topPngs.Length}.");

            string[] allMetas = Directory.GetFiles(skillsDir, "*.png.meta", SearchOption.AllDirectories);
            Assert.GreaterOrEqual(allMetas.Length, topPngs.Length,
                $"Esperados ao menos {topPngs.Length} arquivos .png.meta em Textures/UI/Skills/, encontrado {allMetas.Length}.");

            var guidToFile = new Dictionary<string, string>(StringComparer.Ordinal);
            var problems = new List<string>();

            foreach (string metaPath in allMetas)
            {
                string rel = metaPath.Substring(skillsDir.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                Match m = GuidRegex.Match(File.ReadAllText(metaPath));
                if (!m.Success)
                {
                    problems.Add($"GUID ausente/invalido: {rel}");
                    continue;
                }

                string guid = m.Groups[1].Value;
                if (guidToFile.TryGetValue(guid, out string existingRel))
                    problems.Add($"GUID duplicado {guid}: '{existingRel}' vs '{rel}'");
                else
                    guidToFile[guid] = rel;
            }

            Assert.IsEmpty(problems, "Problemas de GUID em Textures/UI/Skills/*.png.meta:\n" + string.Join("\n", problems));
        }
    }
}
