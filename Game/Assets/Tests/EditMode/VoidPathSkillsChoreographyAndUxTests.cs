using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class VoidPathSkillsChoreographyAndUxTests
    {
        private static readonly string[] AllVoidSkillIds =
        {
            ClonePathCatalog.VazToqueEntropia,
            ClonePathCatalog.VazNevoaVenenosa,
            ClonePathCatalog.VazInvocarEspectro,
            ClonePathCatalog.VazMaldicaoAbissal,
            ClonePathCatalog.VazChuvaMeteoros,
            ClonePathCatalog.VazBuracoNegro,
            ClonePathCatalog.VazColapsoApocalipse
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

        private static int ReadBigEndianInt32(byte[] buffer, int offset)
        {
            return (buffer[offset] << 24)
                 | (buffer[offset + 1] << 16)
                 | (buffer[offset + 2] << 8)
                 | buffer[offset + 3];
        }

        private static string ExtractMethodBody(string source, string methodSignatureToken)
        {
            int sigIdx = source.IndexOf(methodSignatureToken, StringComparison.Ordinal);
            Assert.GreaterOrEqual(sigIdx, 0, $"Assinatura de método não encontrada: {methodSignatureToken}");
            int openIdx = source.IndexOf('{', sigIdx);
            Assert.Greater(openIdx, sigIdx, $"Chave de abertura não encontrada para: {methodSignatureToken}");

            int depth = 0;
            for (int i = openIdx; i < source.Length; i++)
            {
                if (source[i] == '{') depth++;
                else if (source[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(openIdx, i - openIdx + 1);
                }
            }
            Assert.Fail($"Chave de fechamento não encontrada para: {methodSignatureToken}");
            return string.Empty;
        }

        private static string ExtractSwitchCaseBlock(string source, string caseToken)
        {
            int caseIdx = source.IndexOf(caseToken, StringComparison.Ordinal);
            Assert.GreaterOrEqual(caseIdx, 0, $"Case não encontrado: {caseToken}");
            int openIdx = source.IndexOf('{', caseIdx);
            Assert.Greater(openIdx, caseIdx, $"Bloco de chaves não encontrado para: {caseToken}");

            int depth = 0;
            for (int i = openIdx; i < source.Length; i++)
            {
                if (source[i] == '{') depth++;
                else if (source[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(openIdx, i - openIdx + 1);
                }
            }
            Assert.Fail($"Chave de fechamento não encontrada para case: {caseToken}");
            return string.Empty;
        }

        [Test]
        public void VoidPathController_ResolvesAll7Skills_AndRejectsUnrelatedIds()
        {
            Assert.AreEqual(VoidPathSkillsChoreographyController.VoidPathSkillKind.EntropyTouch,
                VoidPathSkillsChoreographyController.ResolveKind(ClonePathCatalog.VazToqueEntropia));
            Assert.AreEqual(VoidPathSkillsChoreographyController.VoidPathSkillKind.PlagueMist,
                VoidPathSkillsChoreographyController.ResolveKind(ClonePathCatalog.VazNevoaVenenosa));
            Assert.AreEqual(VoidPathSkillsChoreographyController.VoidPathSkillKind.SummonSpecter,
                VoidPathSkillsChoreographyController.ResolveKind(ClonePathCatalog.VazInvocarEspectro));
            Assert.AreEqual(VoidPathSkillsChoreographyController.VoidPathSkillKind.AbyssalCurse,
                VoidPathSkillsChoreographyController.ResolveKind(ClonePathCatalog.VazMaldicaoAbissal));
            Assert.AreEqual(VoidPathSkillsChoreographyController.VoidPathSkillKind.DarkMeteorRain,
                VoidPathSkillsChoreographyController.ResolveKind(ClonePathCatalog.VazChuvaMeteoros));
            Assert.AreEqual(VoidPathSkillsChoreographyController.VoidPathSkillKind.BlackHoleSingularity,
                VoidPathSkillsChoreographyController.ResolveKind(ClonePathCatalog.VazBuracoNegro));
            Assert.AreEqual(VoidPathSkillsChoreographyController.VoidPathSkillKind.SupremeEclipse,
                VoidPathSkillsChoreographyController.ResolveKind(ClonePathCatalog.VazColapsoApocalipse));

            foreach (string id in AllVoidSkillIds)
            {
                Assert.IsTrue(VoidPathSkillsChoreographyController.IsVoidPathChoreographySkill(id),
                    $"IsVoidPathChoreographySkill deveria aceitar {id}.");
            }

            string[] rejected = { null, "", "   ", "unknown_skill", ClonePathCatalog.SolChamaAurora, ClonePathCatalog.EteLaminaCronos };
            foreach (string bad in rejected)
            {
                Assert.AreEqual(VoidPathSkillsChoreographyController.VoidPathSkillKind.None,
                    VoidPathSkillsChoreographyController.ResolveKind(bad),
                    $"ResolveKind deveria retornar None para '{bad ?? "<null>"}'.");
                Assert.IsFalse(VoidPathSkillsChoreographyController.IsVoidPathChoreographySkill(bad),
                    $"IsVoidPathChoreographySkill deveria rejeitar '{bad ?? "<null>"}'.");
            }
        }

        [Test]
        public void VoidPathAssets_All76SpritesExist_Are512x512RgbaTransparent_WithMetas()
        {
            string[] names = VoidPathSkillsChoreographyController.AllRequiredSpriteNames;
            Assert.IsNotNull(names);
            Assert.AreEqual(76, names.Length, "AllRequiredSpriteNames deve listar exatamente 76 sprites.");

            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenGuids = new HashSet<string>(StringComparer.Ordinal);
            var guidRegex = new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline);
            byte[] pngSig = { 137, 80, 78, 71, 13, 10, 26, 10 };

            string assetsRoot = ResolveGameAssetsRoot();
            string vfxDir = Path.Combine(assetsRoot, "Resources", "VFX", "VoidPathSkills");
            Assert.IsTrue(Directory.Exists(vfxDir), $"Pasta de sprites ausente: {vfxDir}");
            Assert.IsTrue(File.Exists(vfxDir + ".meta"), $"Meta da pasta ausente: {vfxDir}.meta");

            foreach (string spriteName in names)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(spriteName), "Nome de sprite vazio em AllRequiredSpriteNames.");
                Assert.IsTrue(seenNames.Add(spriteName), $"Nome de sprite duplicado em AllRequiredSpriteNames: {spriteName}");

                string pngPath = Path.Combine(vfxDir, spriteName + ".png");
                string metaPath = pngPath + ".meta";

                Assert.IsTrue(File.Exists(pngPath), $"Sprite PNG ausente: {spriteName}.png");
                Assert.IsTrue(File.Exists(metaPath), $"Meta ausente: {spriteName}.png.meta");

                var fi = new FileInfo(pngPath);
                Assert.Greater(fi.Length, 5 * 1024, $"Sprite {spriteName}.png suspeitamente pequeno ({fi.Length} bytes).");

                byte[] header = new byte[26];
                using (var fs = File.OpenRead(pngPath))
                {
                    int read = fs.Read(header, 0, header.Length);
                    Assert.AreEqual(header.Length, read, $"Cabeçalho PNG truncado em {spriteName}.png");
                }

                for (int i = 0; i < 8; i++)
                    Assert.AreEqual(pngSig[i], header[i], $"Assinatura PNG inválida em {spriteName}.png");

                Assert.AreEqual((byte)'I', header[12], $"Chunk IHDR inválido em {spriteName}.png");
                Assert.AreEqual((byte)'H', header[13], $"Chunk IHDR inválido em {spriteName}.png");
                Assert.AreEqual((byte)'D', header[14], $"Chunk IHDR inválido em {spriteName}.png");
                Assert.AreEqual((byte)'R', header[15], $"Chunk IHDR inválido em {spriteName}.png");

                int width = ReadBigEndianInt32(header, 16);
                int height = ReadBigEndianInt32(header, 20);
                byte bitDepth = header[24];
                byte colorType = header[25];

                Assert.AreEqual(512, width, $"Largura inválida em {spriteName}.png (esperado 512).");
                Assert.AreEqual(512, height, $"Altura inválida em {spriteName}.png (esperado 512).");
                Assert.AreEqual(8, bitDepth, $"Bit depth inválido em {spriteName}.png (esperado 8).");
                Assert.AreEqual(6, colorType, $"Color type inválido em {spriteName}.png (esperado 6 = RGBA).");

                string metaContent = File.ReadAllText(metaPath);
                Match guidMatch = guidRegex.Match(metaContent);
                Assert.IsTrue(guidMatch.Success, $"GUID 32-hex minúsculo ausente ou inválido em {spriteName}.png.meta");
                Assert.IsTrue(seenGuids.Add(guidMatch.Groups[1].Value),
                    $"GUID duplicado entre sprites do Vazio: {spriteName}.png.meta ({guidMatch.Groups[1].Value})");
            }
        }

        [Test]
        public void VoidPathHud_MapsAll7Skills_AndExposesScreenSpaceEclipseAndSpecterApis()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");

            foreach (string id in AllVoidSkillIds)
            {
                string res = CompactSceneVitalsAndClassBarHud.ResolveVoidHudFrameResource(id);
                Assert.IsFalse(string.IsNullOrEmpty(res), $"ResolveVoidHudFrameResource retornou vazio para {id}.");
                StringAssert.StartsWith("VFX/VoidPathSkills/", res, $"Recurso HUD fora da pasta VoidPathSkills para {id}.");
                string fullPng = Path.Combine(resourcesRoot, res.Replace('/', Path.DirectorySeparatorChar) + ".png");
                Assert.IsTrue(File.Exists(fullPng), $"PNG de moldura HUD não encontrado em disco para {id}: {fullPng}");
            }

            Assert.IsNull(CompactSceneVitalsAndClassBarHud.ResolveVoidHudFrameResource(null));
            Assert.IsNull(CompactSceneVitalsAndClassBarHud.ResolveVoidHudFrameResource(""));
            Assert.IsNull(CompactSceneVitalsAndClassBarHud.ResolveVoidHudFrameResource(ClonePathCatalog.SolChamaAurora));

            string hudPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "CompactSceneVitalsAndClassBarHud.cs");
            string hudSrc = File.ReadAllText(hudPath);

            StringAssert.Contains("public static void TriggerVoidPathSlotFeedback(", hudSrc);
            StringAssert.Contains("public static void TriggerVoidEclipseHudSequence(", hudSrc);
            StringAssert.Contains("public static void NotifyVoidEclipseMeteor(", hudSrc);
            StringAssert.Contains("public static void TriggerVoidEclipseClosingSweep(", hudSrc);
            StringAssert.Contains("public static void NotifyVoidSpecterActive(", hudSrc);
            StringAssert.Contains("VoidEclipseScreenSpaceHud", hudSrc);

            int voidSectionStart = hudSrc.IndexOf("public static string ResolveVoidHudFrameResource(", StringComparison.Ordinal);
            Assert.Greater(voidSectionStart, 0);
            int voidSectionEnd = hudSrc.IndexOf("private static void ApplyReadyFlash(", voidSectionStart, StringComparison.Ordinal);
            Assert.Greater(voidSectionEnd, voidSectionStart);
            string voidSection = hudSrc.Substring(voidSectionStart, voidSectionEnd - voidSectionStart);

            for (int i = 0; i < voidSection.Length; i++)
            {
                int cp = char.IsHighSurrogate(voidSection, i) && i + 1 < voidSection.Length && char.IsLowSurrogate(voidSection, i + 1)
                    ? char.ConvertToUtf32(voidSection, i++)
                    : voidSection[i];
                Assert.IsFalse(IsForbiddenIconCodePoint(cp),
                    $"Glifo/emoji Unicode proibido U+{cp:X4} encontrado na seção do Vazio em CompactSceneVitalsAndClassBarHud.cs.");
            }
        }

        [Test]
        public void VoidPathEffects_ZeroCreatePrimitive_AndFullRuntimeWiring()
        {
            string assetsRoot = ResolveGameAssetsRoot();

            string effectsPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "ClonePathWorldEffectsController.cs");
            string effectsSrc = File.ReadAllText(effectsPath);

            string[] voidEffectMethods =
            {
                "public static VoidSpecterVisualHandle SpawnVoidSpecterVisual(",
                "public static GameObject SpawnBlackHoleSingularityVisual(",
                "public static GameObject SpawnDarkMeteorDropVisual("
            };

            foreach (string sig in voidEffectMethods)
            {
                string body = ExtractMethodBody(effectsSrc, sig);
                StringAssert.DoesNotContain("CreatePrimitive(", body, $"{sig} não pode usar CreatePrimitive.");
                StringAssert.DoesNotContain("CreateNoColliderPrimitive(", body, $"{sig} não pode usar CreateNoColliderPrimitive.");
                StringAssert.DoesNotContain("CreateOrbitRing(", body, $"{sig} não pode usar CreateOrbitRing.");
                StringAssert.Contains("CreateVoidQuadLayer(", body, $"{sig} deve usar CreateVoidQuadLayer com sprites AAA do Vazio.");
            }

            string directorPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "Vfx", "SkillMultiStageChoreographyDirector.cs");
            string directorSrc = File.ReadAllText(directorPath);
            StringAssert.Contains("VoidPathSkillsChoreographyController.IsVoidPathChoreographySkill(", directorSrc);
            StringAssert.Contains("VoidPathSkillsChoreographyController.Trigger(", directorSrc);

            string aetherPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "AetherMagicArtEffect3DController.cs");
            string aetherSrc = File.ReadAllText(aetherPath);
            StringAssert.Contains("VoidPathSkillsChoreographyController.IsVoidPathChoreographySkill(", aetherSrc);
            StringAssert.Contains("VoidPathSkillsChoreographyController.Trigger(", aetherSrc);

            string combatPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "KharDunWorldCombatController.ClonePathLogic.cs");
            string combatSrc = File.ReadAllText(combatPath);
            StringAssert.Contains("VoidPathSkillsChoreographyController.Trigger(", combatSrc);
            StringAssert.Contains("VoidPathSkillsChoreographyController.TriggerPlagueMist(", combatSrc);
            StringAssert.Contains("VoidPathSkillsChoreographyController.TriggerAbyssalCurse(", combatSrc);
            StringAssert.Contains("VoidPathSkillsChoreographyController.TriggerDarkMeteorRain(", combatSrc);
            StringAssert.Contains("VoidPathSkillsChoreographyController.TriggerSupremeEclipse(", combatSrc);
            StringAssert.Contains("VoidPathSkillsChoreographyController.PlaySpecterStrike(", combatSrc);
            StringAssert.Contains("VoidPathSkillsChoreographyController.PlaySpecterDismiss(", combatSrc);
            StringAssert.Contains("VoidPathSkillsChoreographyController.PlayPlagueMistTickPulse(", combatSrc);
            StringAssert.Contains("CompactSceneVitalsAndClassBarHud.NotifyVoidEclipseMeteor(", combatSrc);
            StringAssert.Contains("CompactSceneVitalsAndClassBarHud.NotifyVoidSpecterActive(", combatSrc);

            string[] voidCases =
            {
                "case ClonePathCatalog.VazInvocarEspectro:",
                "case ClonePathCatalog.VazToqueEntropia:",
                "case ClonePathCatalog.VazNevoaVenenosa:",
                "case ClonePathCatalog.VazMaldicaoAbissal:",
                "case ClonePathCatalog.VazChuvaMeteoros:",
                "case ClonePathCatalog.VazBuracoNegro:",
                "case ClonePathCatalog.VazColapsoApocalipse:"
            };
            foreach (string c in voidCases)
            {
                string caseBody = ExtractSwitchCaseBlock(combatSrc, c);
                StringAssert.DoesNotContain("\u2726", caseBody,
                    $"Glifo '✦' deve permanecer removido dos toasts/feedbacks de {c}.");
            }
        }

        [Test]
        public void VoidPathProfiles_Have7DistinctUiUxStyles_AndValidMasterArtKeys()
        {
            var masterKeys = new HashSet<string>(SkillCinematicsAndUxCatalog.MasterArtKeys, StringComparer.Ordinal);
            var styles = new HashSet<SkillUiUxStyle>();

            foreach (string id in AllVoidSkillIds)
            {
                Assert.IsTrue(SkillCinematicsAndUxCatalog.HasExplicitProfile(id),
                    $"Perfil explícito ausente em SkillCinematicsAndUxCatalog para {id}.");

                SkillMasterUxProfile profile = SkillCinematicsAndUxCatalog.GetProfile(id);
                Assert.IsNotNull(profile, $"GetProfile retornou null para {id}.");
                Assert.AreEqual(id, profile.SkillId, $"SkillId divergente no perfil de {id}.");
                Assert.AreEqual(7, profile.StageCount, $"Perfil do Vazio {id} deve ter 7 estágios.");
                Assert.IsTrue(styles.Add(profile.UiUxStyle),
                    $"SkillUiUxStyle duplicado entre as skills do Vazio: {profile.UiUxStyle} ({id}).");

                Assert.IsNotNull(profile.Ground, $"Ground cue nulo para {id}.");
                Assert.IsTrue(masterKeys.Contains(profile.Ground.GroundArtKey),
                    $"GroundArtKey inválido '{profile.Ground.GroundArtKey}' em {id} (não está em MasterArtKeys).");

                foreach (SkillStageCue stage in profile.Stages)
                {
                    Assert.IsNotNull(stage, $"Stage cue nulo em {id}.");
                    Assert.IsTrue(masterKeys.Contains(stage.StageArtKey),
                        $"StageArtKey inválido '{stage.StageArtKey}' no estágio {stage.StageIndex} de {id} (não está em MasterArtKeys).");
                }
            }

            Assert.AreEqual(7, styles.Count, "As 7 habilidades do Caminho do Vazio devem possuir 7 SkillUiUxStyle distintos.");
        }

        private static void AssertContainsAllTokens(string source, string fileLabel, params string[] requiredTokens)
        {
            for (int i = 0; i < requiredTokens.Length; i++)
            {
                string token = requiredTokens[i];
                StringAssert.Contains(token, source,
                    $"{fileLabel} deve referenciar '{token}' para a invocacao real do Espectro do Vazio.");
            }
        }

        [Test]
        public void VoidSpecter_IsOffensiveDespiteBuffFlag_NeverReclassifiesToOffensive_AndForSlotResolvesSupport()
        {
            ClonePathCatalog.EnsureInitialized();
            SkillTreeSystem.EnsureInitialized();

            using (var session = new GameSession(9401))
            {
                var avatar = new AvatarCustomizationData
                {
                    IsConfigured = true,
                    BodyPresetId = "M01",
                    GenderArchetype = AvatarGenderArchetype.Male,
                    DisplayName = "Orion",
                    ArcanaClassId = AvatarCustomizationData.StarterClassSucateiro,
                    ClonePathId = ClonePathCatalog.PathVazioId,
                    CanonicalAllyId = AvatarCustomizationData.CanonicalAllyKael
                };
                var cfg = session.ConfigureNewGameAvatar(avatar);
                Assert.IsTrue(cfg.Ok, cfg.Message);

                var leader = session.PlayerSquad[0];
                leader.Level = Math.Max(leader.Level, 10);
                leader.SetSkillRank(ClonePathCatalog.VazInvocarEspectro, 1);

                List<ClassSkillBarSlotData> barSlots = session.GetActiveHeroSkillBarSlots(leader);
                ClassSkillBarSlotData specterSlot = barSlots.Find(s =>
                    s != null && s.HasSkill && string.Equals(s.SkillId, ClonePathCatalog.VazInvocarEspectro, StringComparison.OrdinalIgnoreCase));
                if (specterSlot == null)
                {
                    List<ClassSkillBarSlotData> unlockedSlots = ClassSkillBarAndCooldownSystem.ResolveUnlockedSkills(leader);
                    specterSlot = unlockedSlots.Find(s =>
                        s != null && s.HasSkill && string.Equals(s.SkillId, ClonePathCatalog.VazInvocarEspectro, StringComparison.OrdinalIgnoreCase));
                }

                Assert.IsNotNull(specterSlot, "VazInvocarEspectro deve existir em ClassSkillBarSlotData quando desbloqueada.");
                Assert.AreEqual(ClonePathCatalog.VazInvocarEspectro, specterSlot.SkillId);
                Assert.IsFalse(specterSlot.IsHeal, "VazInvocarEspectro nao deve ser marcada como cura.");
                Assert.IsTrue(specterSlot.IsSelfOrPartyBuff, "VazInvocarEspectro deve manter IsSelfOrPartyBuff == true.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(specterSlot.Description), "Description real de VazInvocarEspectro nao pode estar vazia.");

                Assert.IsFalse(
                    SkillDeliveryRules.IsOffensiveDespiteBuffFlag(specterSlot.IsHeal, specterSlot.IsSelfOrPartyBuff, specterSlot.Description),
                    "IsOffensiveDespiteBuffFlag(3 args) nunca deve retornar true para a descricao real de VazInvocarEspectro.");
                Assert.IsFalse(
                    SkillDeliveryRules.IsOffensiveDespiteBuffFlag(specterSlot.IsHeal, specterSlot.IsSelfOrPartyBuff, specterSlot.Description, specterSlot.SkillId),
                    "IsOffensiveDespiteBuffFlag(4 args) nunca deve retornar true para VazInvocarEspectro.");
                Assert.IsFalse(
                    SkillDeliveryRules.IsOffensiveDespiteBuffFlag(false, true, "Invoca entidade sombria com cortes que ataca e devasta inimigos.", ClonePathCatalog.VazInvocarEspectro),
                    "Com skillId VazInvocarEspectro, IsOffensiveDespiteBuffFlag nunca pode retornar true mesmo com texto ofensivo.");
                Assert.IsFalse(
                    SkillDeliveryRules.IsOffensiveDespiteBuffFlag(false, true, "Invoca entidade com cortes sombrios.", "VAZ_INVOCAR_ESPECTRO"),
                    "IsOffensiveDespiteBuffFlag(4 args) deve tratar skillId de forma case-insensitive.");

                Assert.IsTrue(
                    ClonePathCatalog.TryGetSkill(ClonePathCatalog.VazInvocarEspectro, out ClonePathSkillSpec catalogSpec),
                    "ClonePathCatalog deve registrar VazInvocarEspectro.");
                Assert.IsFalse(
                    SkillDeliveryRules.IsOffensiveDespiteBuffFlag(catalogSpec.IsSupportHeal, catalogSpec.IsPureSupport, catalogSpec.DescriptionPt, catalogSpec.SkillId),
                    "DescriptionPt do catalogo para VazInvocarEspectro nunca deve ser reclassificada como ofensiva.");
                Assert.IsFalse(
                    SkillDeliveryRules.IsOffensiveDespiteBuffFlag(catalogSpec.IsSupportHeal, catalogSpec.IsPureSupport, catalogSpec.DescriptionEn, catalogSpec.SkillId),
                    "DescriptionEn do catalogo para VazInvocarEspectro nunca deve ser reclassificada como ofensiva.");

                Assert.IsTrue(
                    SkillDeliveryRules.IsOffensiveDespiteBuffFlag(false, true, "Avanco relampago: ataca rapido e concede Haste.", "test_offensive_buff"),
                    "Buffs ofensivos reais sem invocacao devem continuar retornando true.");

                SkillDeliverySpec deliverySpec = SkillDeliveryRules.ForSlot(specterSlot);
                Assert.IsNotNull(deliverySpec, "SkillDeliveryRules.ForSlot(specterSlot) nao pode retornar null.");
                Assert.AreEqual(ClonePathCatalog.VazInvocarEspectro, deliverySpec.SkillId);
                Assert.AreEqual(SkillDeliveryType.AreaAroundSelf, deliverySpec.Type);
                Assert.AreEqual("clone_support", deliverySpec.Keyword);
                Assert.AreEqual(
                    SupportGesture.Summon,
                    SkillDeliveryRules.ClassifySupportGesture(specterSlot.IsHeal, specterSlot.Description, specterSlot.SkillId));
                Assert.IsTrue(VoidSpecterSummonRules.IsVoidSpecterSkill(specterSlot.SkillId));
            }
        }

        [Test]
        public void VoidSpecterVisual_LoadsReal3DFbxModel_ImplementsPowerCasting_AndKeepsZeroPrimitives()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string resourcesRoot = Path.Combine(assetsRoot, "Resources");
            string effectsPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "ClonePathWorldEffectsController.cs");
            Assert.IsTrue(File.Exists(effectsPath), $"Arquivo ausente: {effectsPath}");
            string effectsSrc = File.ReadAllText(effectsPath);

            string spawnBody = ExtractMethodBody(effectsSrc, "public static VoidSpecterVisualHandle SpawnVoidSpecterVisual(");
            StringAssert.Contains("CreateVoidQuadLayer(", spawnBody,
                "SpawnVoidSpecterVisual deve preservar CreateVoidQuadLayer para aura/halo/foice.");
            StringAssert.DoesNotContain("CreatePrimitive(", spawnBody,
                "SpawnVoidSpecterVisual nao pode usar CreatePrimitive.");
            StringAssert.DoesNotContain("CreateNoColliderPrimitive(", spawnBody,
                "SpawnVoidSpecterVisual nao pode usar CreateNoColliderPrimitive.");
            StringAssert.DoesNotContain("CreateOrbitRing(", spawnBody,
                "SpawnVoidSpecterVisual nao pode usar CreateOrbitRing.");
            StringAssert.Contains("Resources.Load<GameObject>(", spawnBody,
                "SpawnVoidSpecterVisual deve carregar modelo 3D real via Resources.Load.");
            StringAssert.Contains("Models/Monsters/monster_rift_reaper", spawnBody);
            StringAssert.Contains("Models/Monsters/monster_shadow_inquisitor", spawnBody);
            StringAssert.Contains("Models/NoZero/Monsters/monster_nozero_loop_wraith", spawnBody);
            StringAssert.Contains("Models/Characters/Classes/Class_18_EspectroFase", spawnBody);

            string castOriginBody = ExtractMethodBody(effectsSrc, "public Vector3 GetCastOriginWorldPos(");
            Assert.IsFalse(string.IsNullOrWhiteSpace(castOriginBody), "GetCastOriginWorldPos deve estar implementado.");

            string powerCastBody = ExtractMethodBody(effectsSrc, "public void TriggerPowerCast(");
            StringAssert.Contains("TriggerAttackSlash(", powerCastBody,
                "TriggerPowerCast deve disparar animacao/giro de ataque do espectro.");

            string[] modelRelPaths =
            {
                "Models/Monsters/monster_rift_reaper.fbx",
                "Models/Monsters/monster_shadow_inquisitor.fbx",
                "Models/NoZero/Monsters/monster_nozero_loop_wraith.fbx",
                "Models/Characters/Classes/Class_18_EspectroFase.fbx"
            };
            for (int i = 0; i < modelRelPaths.Length; i++)
            {
                string fullFbx = Path.Combine(resourcesRoot, modelRelPaths[i].Replace('/', Path.DirectorySeparatorChar));
                Assert.IsTrue(File.Exists(fullFbx), $"Modelo 3D FBX do Espectro ausente: {fullFbx}");
                Assert.IsTrue(File.Exists(fullFbx + ".meta"), $"Meta do modelo 3D FBX ausente: {fullFbx}.meta");
            }

            ClonePathWorldEffectsController.VoidSpecterVisualHandle editModeHandle =
                ClonePathWorldEffectsController.SpawnVoidSpecterVisual(Vector3.zero);
            Assert.IsNotNull(editModeHandle);
            Vector3 castOrigin = editModeHandle.GetCastOriginWorldPos();
            Assert.Greater(castOrigin.y, 0f);
            editModeHandle.TriggerPowerCast(new Vector3(0f, 0f, 5f));
            Assert.Greater(editModeHandle.AttackSpinTimer, 0f);
        }

        [Test]
        public void VoidSpecter_CrossSceneRuntimeWiring_CoversDirectorAndAllFiveSceneControllers()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string scriptsRoot = Path.Combine(assetsRoot, "Scripts");

            string directorPath = Path.Combine(scriptsRoot, "Presentation", "Combat", "VoidSpecterSummonDirector.cs");
            string directorMetaPath = directorPath + ".meta";
            Assert.IsTrue(File.Exists(directorPath), $"VoidSpecterSummonDirector.cs ausente: {directorPath}");
            Assert.IsTrue(File.Exists(directorMetaPath), $"VoidSpecterSummonDirector.cs.meta ausente: {directorMetaPath}");

            string directorMeta = File.ReadAllText(directorMetaPath);
            Assert.IsTrue(
                Regex.IsMatch(directorMeta, @"^guid:\s*[0-9a-f]{32}\s*$", RegexOptions.Multiline),
                "VoidSpecterSummonDirector.cs.meta deve conter GUID 32-hex minusculo valido.");

            string directorSrc = File.ReadAllText(directorPath);
            AssertContainsAllTokens(
                directorSrc,
                "VoidSpecterSummonDirector.cs",
                "public sealed class VoidSpecterSummonDirector",
                "EnsureForScene(",
                "SpawnSpecter(",
                "Tick(",
                "ClearAll(",
                "SkillWorldVfx.SpawnProjectile",
                "SkillWorldVfx.MoveProjectile",
                "SkillWorldVfx.EndProjectile",
                "PlaySpecterStrike",
                "PlaySpecterDismiss",
                "NotifyVoidSpecterActive",
                "SpawnVoidSpecterVisual",
                "TriggerPowerCast",
                "GetCastOriginWorldPos",
                "VoidSpecterSummonRules.");

            string kharDunClonePath = Path.Combine(scriptsRoot, "Presentation", "KharDunWorldCombatController.ClonePathLogic.cs");
            Assert.IsTrue(File.Exists(kharDunClonePath), $"Arquivo ausente: {kharDunClonePath}");
            AssertContainsAllTokens(
                File.ReadAllText(kharDunClonePath),
                "KharDunWorldCombatController.ClonePathLogic.cs",
                "VoidSpecterSummonDirector",
                "VoidSpecterSummonRules",
                "VoidSpecterHostAdapter",
                "ClonePathCatalog.VazInvocarEspectro",
                "VoidSpecterSummonDirector.EnsureForScene(",
                "SpawnVoidSpecterEntity(");

            string kharDunSkillsPath = Path.Combine(scriptsRoot, "Presentation", "KharDunWorldCombatController.Skills.cs");
            Assert.IsTrue(File.Exists(kharDunSkillsPath), $"Arquivo ausente: {kharDunSkillsPath}");
            AssertContainsAllTokens(
                File.ReadAllText(kharDunSkillsPath),
                "KharDunWorldCombatController.Skills.cs",
                "VoidSpecterSummonRules.IsVoidSpecterSkill(",
                "SkillDeliveryRules.IsOffensiveDespiteBuffFlag(");

            string vaelMoraPath = Path.Combine(scriptsRoot, "Presentation", "VaelMora", "VaelMoraSceneRuntimeController.Combat.cs");
            Assert.IsTrue(File.Exists(vaelMoraPath), $"Arquivo ausente: {vaelMoraPath}");
            AssertContainsAllTokens(
                File.ReadAllText(vaelMoraPath),
                "VaelMoraSceneRuntimeController.Combat.cs",
                "VoidSpecterSummonDirector",
                "VoidSpecterSummonRules",
                "VoidSpecterHostAdapter",
                "ClonePathCatalog.VazInvocarEspectro",
                "VoidSpecterSummonDirector.EnsureForScene(",
                "VoidSpecterSummonRules.IsVoidSpecterSkill(",
                "SkillDeliveryRules.IsOffensiveDespiteBuffFlag(");

            string unifiedPath = Path.Combine(scriptsRoot, "Presentation", "Combat", "UnifiedWorldCombatService.cs");
            Assert.IsTrue(File.Exists(unifiedPath), $"Arquivo ausente: {unifiedPath}");
            AssertContainsAllTokens(
                File.ReadAllText(unifiedPath),
                "UnifiedWorldCombatService.cs",
                "VoidSpecterSummonDirector",
                "VoidSpecterSummonRules",
                "VoidSpecterHostAdapter",
                "ClonePathCatalog.VazInvocarEspectro",
                "VoidSpecterSummonDirector.EnsureForScene(",
                "VoidSpecterSummonRules.IsVoidSpecterSkill(",
                "SkillDeliveryRules.IsOffensiveDespiteBuffFlag(");

            string dreamPath = Path.Combine(scriptsRoot, "Presentation", "Dream", "DreamWorldSceneRuntimeController.UnifiedHud.cs");
            Assert.IsTrue(File.Exists(dreamPath), $"Arquivo ausente: {dreamPath}");
            AssertContainsAllTokens(
                File.ReadAllText(dreamPath),
                "DreamWorldSceneRuntimeController.UnifiedHud.cs",
                "VoidSpecterSummonDirector",
                "VoidSpecterSummonRules",
                "VoidSpecterHostAdapter",
                "VoidSpecterSummonDirector.EnsureForScene(",
                "VoidSpecterSummonRules.IsVoidSpecterSkill(",
                "ClonePathCatalog.VazInvocarEspectro");

            string bootstrapPath = Path.Combine(scriptsRoot, "Presentation", "GameBootstrapController.cs");
            Assert.IsTrue(File.Exists(bootstrapPath), $"Arquivo ausente: {bootstrapPath}");
            AssertContainsAllTokens(
                File.ReadAllText(bootstrapPath),
                "GameBootstrapController.cs",
                "VoidSpecterSummonRules",
                "VoidSpecterSummonRules.IsVoidSpecterSkill(",
                "VoidSpecterSummonRules.ResolveDurationForUnit(",
                "ClonePathWorldEffectsController.SpawnVoidSpecterVisual(",
                "TriggerPowerCast(",
                "GetCastOriginWorldPos(",
                "SkillWorldVfx.SpawnProjectile(",
                "PlaySpecterStrike(",
                "PlaySpecterDismiss(",
                "NotifyVoidSpecterActive(",
                "PendingVoidSpecterEvents",
                "GetActiveVoidSpectersSnapshot(");
        }
    }
}
