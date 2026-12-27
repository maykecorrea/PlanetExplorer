using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Characters;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Guarda Core EditMode (puro C# / NUnit, sem dependência de UnityEngine) cobrindo:
    /// - Blindagem contra regressão do bug de rosto do Kael em HeroModelAndAnimationImporter.cs e AAAVisualMaterialUpgrader.cs;
    /// - Integridade dos 18 personagens com rosto exposto (externalObjects de 2 slots, shader PD_ModularBodyPBR e texturas válidas);
    /// - Idle oficial AAA do Príncipe de ANU (Idle_Authored_hero_prince_anu.fbx + .meta + fiação em catálogos);
    /// - Existência e .meta válidos de todos os 23 idles de classe, Aelira, 10 Lendários, 34 ClassAnim_*, 48 CastAnim_* e 82 WeaponAnim_* (28 base + 54 Fase 2);
    /// - Zero referências a clips proibidos em ArcanaClassAnimationProfileCatalog.cs e CharacterActionProfileCatalog.cs.
    /// </summary>
    public class KaelFaceAndUniqueClassAnimsGuardTests
    {
        private const string ModularBodyPbrShaderGuid = "1a0870c8216b4a41aa3d2d63fa9cc204";

        private static readonly string[] ExposedFaceFbxRelPaths =
        {
            "Resources/Models/Characters/Hero_Male_Base.fbx",
            "Resources/Models/Characters/Hero_Female_Base.fbx",
            "Resources/Models/Characters/Legendaries/Legendary_09_DarianLocke.fbx",
            "Resources/Models/Characters/Classes/Class_17_TecelaNeon.fbx",
            "Resources/Models/Characters/Avatars/Avatar_M01.fbx",
            "Resources/Models/Characters/Avatars/Avatar_M02.fbx",
            "Resources/Models/Characters/Avatars/Avatar_M03.fbx",
            "Resources/Models/Characters/Avatars/Avatar_M04.fbx",
            "Resources/Models/Characters/Avatars/Avatar_M05.fbx",
            "Resources/Models/Characters/Avatars/Avatar_M06.fbx",
            "Resources/Models/Characters/Avatars/Avatar_M07.fbx",
            "Resources/Models/Characters/Avatars/Avatar_F01.fbx",
            "Resources/Models/Characters/Avatars/Avatar_F02.fbx",
            "Resources/Models/Characters/Avatars/Avatar_F03.fbx",
            "Resources/Models/Characters/Avatars/Avatar_F04.fbx",
            "Resources/Models/Characters/Avatars/Avatar_F05.fbx",
            "Resources/Models/Characters/Avatars/Avatar_F06.fbx",
            "Resources/Models/Characters/Avatars/Avatar_F07.fbx",
        };

        private static readonly string[] LegendaryIdleIds =
        {
            "paladina_solar",
            "grao_arquiteto_lamina",
            "engenheiro_balistico",
            "inquisidor_psionico",
            "hibrida_draconica",
            "quebradora_sistemas",
            "mercenario_dimensional",
            "gemea_celeste",
            "gemeo_abissal",
            "corsario_estelar",
        };

        private static readonly string[] ForbiddenClipLiterals =
        {
            "blessing",
            "PEGARITENSNASFABRICAS",
            "negociando",
            "MONSTROPARADO",
            "MONSTROPARADO2",
            "QUANDORECEBEACURA",
            "Longbow_Locomotion_Pack_standing run forward stop",
        };

        private static string ResolveGameAssetsDir()
        {
            string[] candidates =
            {
                Path.Combine("Game", "Assets"),
                "Assets",
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "Game", "Assets"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "Game", "Assets"),
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                string full = Path.GetFullPath(candidates[i]);
                if (Directory.Exists(Path.Combine(full, "Resources", "Animations", "Hero")))
                    return full;
            }
            return Path.GetFullPath(candidates[0]);
        }

        private static string ReadNormalized(string assetsDir, string relPath)
        {
            string full = Path.Combine(assetsDir, relPath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(full), $"Arquivo obrigatório ausente: {full}");
            return File.ReadAllText(full);
        }

        private static Dictionary<string, string> BuildGuidToMetaPathMap(string assetsDir)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var rx = new Regex(@"^guid:\s*([0-9a-fA-F]{32})\s*$", RegexOptions.Multiline);
            foreach (string metaPath in Directory.EnumerateFiles(assetsDir, "*.meta", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(metaPath);
                var m = rx.Match(text);
                if (!m.Success) continue;
                string guid = m.Groups[1].Value.ToLowerInvariant();
                if (!map.ContainsKey(guid))
                    map[guid] = metaPath;
            }
            return map;
        }

        [Test]
        public void HeroModelImporter_AndRuntimeUpgrader_PreserveFaceMaterialContract()
        {
            string assetsDir = ResolveGameAssetsDir();
            string importerSrc = ReadNormalized(assetsDir, "Scripts/Editor/HeroModelAndAnimationImporter.cs");

            Assert.IsTrue(importerSrc.Contains("HeroMaleFaceMatName"),
                "HeroModelAndAnimationImporter.cs deve declarar HeroMaleFaceMatName.");
            Assert.IsTrue(importerSrc.Contains("HeroFemaleFaceMatName"),
                "HeroModelAndAnimationImporter.cs deve declarar HeroFemaleFaceMatName.");
            Assert.IsTrue(importerSrc.Contains("ShouldPreserveFaceMaterial"),
                "HeroModelAndAnimationImporter.cs deve declarar ShouldPreserveFaceMaterial.");
            Assert.IsTrue(importerSrc.Contains("EnsureFaceSlotRemap"),
                "HeroModelAndAnimationImporter.cs deve declarar EnsureFaceSlotRemap.");
            Assert.IsTrue(importerSrc.Contains("IsFaceMaterialName"),
                "HeroModelAndAnimationImporter.cs deve declarar IsFaceMaterialName.");

            var assignMatch = Regex.Match(
                importerSrc,
                @"OnAssignMaterialModel\s*\([^)]*\)\s*\{(?<body>.*?)\n        \}",
                RegexOptions.Singleline);
            Assert.IsTrue(assignMatch.Success, "Método OnAssignMaterialModel não encontrado em HeroModelAndAnimationImporter.cs.");
            string assignBody = assignMatch.Groups["body"].Value;
            Assert.IsTrue(assignBody.Contains("IsFaceMaterialName") || assignBody.Contains("_Face"),
                "OnAssignMaterialModel precisa preservar explicitamente o slot *_Face.");
            Assert.IsTrue(assignBody.Contains("HeroMaleFaceMatName") && assignBody.Contains("HeroFemaleFaceMatName"),
                "OnAssignMaterialModel precisa resolver Mat_Hero_Male_Base_Face e Mat_Hero_Female_Base_Face.");

            string upgraderSrc = ReadNormalized(assetsDir, "Scripts/Presentation/AAAVisualMaterialUpgrader.cs");
            Assert.IsTrue(upgraderSrc.Contains("ShouldPreserveCharacterMaterialSlot"),
                "AAAVisualMaterialUpgrader.cs deve manter ShouldPreserveCharacterMaterialSlot.");
            Assert.IsTrue(upgraderSrc.Contains("RepairExposedFaceMaterialSlots"),
                "AAAVisualMaterialUpgrader.cs deve manter a rede de segurança RepairExposedFaceMaterialSlots.");
        }

        [Test]
        public void All18ExposedFaceCharacters_Have2SlotRemaps_ModularBodyPbrShader_AndValidTextures()
        {
            Assert.AreEqual(18, ExposedFaceFbxRelPaths.Length, "Devem existir exatamente 18 personagens com rosto exposto.");
            string assetsDir = ResolveGameAssetsDir();
            var guidMap = BuildGuidToMetaPathMap(assetsDir);

            var extBlockRx = new Regex(@"externalObjects:(?<block>.*?)(?=\n  [a-zA-Z]|\z)", RegexOptions.Singleline);
            var extEntryRx = new Regex(
                @"name:\s*(?<name>\S+)\s*\n\s*second:\s*\{fileID:\s*2100000,\s*guid:\s*(?<guid>[0-9a-fA-F]{32}),\s*type:\s*2\}",
                RegexOptions.Multiline);
            var shaderRx = new Regex(@"m_Shader:\s*\{fileID:\s*4800000,\s*guid:\s*([0-9a-fA-F]{32}),\s*type:\s*3\}");
            var texGuidRx = new Regex(@"m_Texture:\s*\{fileID:\s*2800000,\s*guid:\s*([0-9a-fA-F]{32}),\s*type:\s*3\}");

            foreach (string relFbx in ExposedFaceFbxRelPaths)
            {
                string fbxPath = Path.Combine(assetsDir, relFbx.Replace('/', Path.DirectorySeparatorChar));
                string metaPath = fbxPath + ".meta";
                Assert.IsTrue(File.Exists(fbxPath), $"FBX ausente: {relFbx}");
                Assert.IsTrue(File.Exists(metaPath), $"Meta ausente: {relFbx}.meta");

                string metaText = File.ReadAllText(metaPath).Replace("\r\n", "\n");
                var extMatch = extBlockRx.Match(metaText);
                Assert.IsTrue(extMatch.Success, $"{relFbx}.meta sem bloco externalObjects.");

                var entries = extEntryRx.Matches(extMatch.Groups["block"].Value);
                Assert.AreEqual(2, entries.Count,
                    $"{relFbx}.meta precisa ter exatamente 2 entradas em externalObjects (body + *_Face), encontrado {entries.Count}.");

                bool hasBody = false;
                bool hasFace = false;

                foreach (Match e in entries)
                {
                    string matName = e.Groups["name"].Value.Trim();
                    string matGuid = e.Groups["guid"].Value.ToLowerInvariant();
                    Assert.IsTrue(guidMap.TryGetValue(matGuid, out string matMetaPath),
                        $"{relFbx}.meta referencia material {matName} com GUID inexistente: {matGuid}");

                    string matPath = matMetaPath.Substring(0, matMetaPath.Length - ".meta".Length);
                    Assert.IsTrue(File.Exists(matPath), $"Arquivo .mat ausente para {matName}: {matPath}");

                    if (matName.EndsWith("_Face", StringComparison.OrdinalIgnoreCase))
                    {
                        hasFace = true;
                        string matText = File.ReadAllText(matPath);
                        var sm = shaderRx.Match(matText);
                        Assert.IsTrue(sm.Success, $"{matName}.mat sem m_Shader válido.");
                        Assert.AreEqual(ModularBodyPbrShaderGuid, sm.Groups[1].Value.ToLowerInvariant(),
                            $"{matName}.mat precisa usar PD_ModularBodyPBR.shader (GUID {ModularBodyPbrShaderGuid}).");

                        var texMatches = texGuidRx.Matches(matText);
                        Assert.Greater(texMatches.Count, 0, $"{matName}.mat precisa referenciar texturas PBR.");
                        foreach (Match tm in texMatches)
                        {
                            string tGuid = tm.Groups[1].Value.ToLowerInvariant();
                            Assert.IsTrue(guidMap.ContainsKey(tGuid),
                                $"{matName}.mat referencia textura com GUID inexistente: {tGuid}");
                        }
                    }
                    else
                    {
                        hasBody = true;
                    }
                }

                Assert.IsTrue(hasBody, $"{relFbx}.meta precisa remapear o material do corpo.");
                Assert.IsTrue(hasFace, $"{relFbx}.meta precisa remapear o material *_Face.");
            }
        }

        [Test]
        public void KaelAuthoredIdle_ExistsWithValidMeta_AndIsWiredInCatalogs()
        {
            string assetsDir = ResolveGameAssetsDir();
            string fbxPath = Path.Combine(assetsDir, "Resources", "Animations", "Hero", "Idle_Authored_hero_prince_anu.fbx");
            string metaPath = fbxPath + ".meta";

            Assert.IsTrue(File.Exists(fbxPath), "Idle_Authored_hero_prince_anu.fbx ausente.");
            Assert.IsTrue(File.Exists(metaPath), "Idle_Authored_hero_prince_anu.fbx.meta ausente.");
            Assert.Greater(new FileInfo(fbxPath).Length, 100 * 1024,
                "Idle_Authored_hero_prince_anu.fbx deve ter mais de 100KB.");

            string metaText = File.ReadAllText(metaPath);
            Assert.IsTrue(Regex.IsMatch(metaText, @"^guid:\s*[0-9a-f]{32}\s*$", RegexOptions.Multiline),
                "Idle_Authored_hero_prince_anu.fbx.meta sem GUID de 32 hex.");
            Assert.IsTrue(metaText.Contains("firstFrame: 1"), "Idle_Authored_hero_prince_anu.fbx.meta exige firstFrame: 1.");
            Assert.IsTrue(metaText.Contains("lastFrame: 204"), "Idle_Authored_hero_prince_anu.fbx.meta exige lastFrame: 204.");
            Assert.IsTrue(metaText.Contains("loopTime: 1"), "Idle_Authored_hero_prince_anu.fbx.meta exige loopTime: 1.");
            Assert.IsTrue(metaText.Contains("takeName: Scene"), "Idle_Authored_hero_prince_anu.fbx.meta exige takeName: Scene.");

            string idleCat = ReadNormalized(assetsDir, "Scripts/Presentation/CharacterIdlePersonalityCatalog.cs");
            Assert.IsTrue(idleCat.Contains("IdleAuthoredHeroPrinceAnu = \"Idle_Authored_hero_prince_anu\""),
                "CharacterIdlePersonalityCatalog.cs deve declarar IdleAuthoredHeroPrinceAnu.");
            Assert.IsTrue(Regex.IsMatch(idleCat, @"_map\[""hero_prince_anu""\]\s*,\s*IdleAuthoredHeroPrinceAnu"),
                "CharacterIdlePersonalityCatalog.cs deve ligar hero_prince_anu a IdleAuthoredHeroPrinceAnu.");

            string actionCat = ReadNormalized(assetsDir, "Scripts/Presentation/CharacterActionProfileCatalog.cs");
            var princeMatch = Regex.Match(
                actionCat,
                @"ProfileId\s*=\s*""hero_prince_anu""(?<body>.*?)\}\);",
                RegexOptions.Singleline);
            Assert.IsTrue(princeMatch.Success, "Perfil hero_prince_anu não encontrado em CharacterActionProfileCatalog.cs.");
            string princeBody = princeMatch.Groups["body"].Value;
            Assert.IsTrue(princeBody.Contains("IdleClip = CharacterIdlePersonalityCatalog.IdleAuthoredHeroPrinceAnu"),
                "CharacterActionProfileCatalog.cs deve ligar IdleClip de hero_prince_anu a IdleAuthoredHeroPrinceAnu.");
            Assert.IsTrue(princeBody.Contains("AfkClip = CharacterIdlePersonalityCatalog.IdleAuthoredHeroPrinceAnu"),
                "CharacterActionProfileCatalog.cs deve ligar AfkClip de hero_prince_anu a IdleAuthoredHeroPrinceAnu.");
            Assert.IsFalse(princeBody.Contains("HeroicIdleSword"),
                "Perfil hero_prince_anu não deve mais apontar para HeroicIdleSword.");

            string poseTests = ReadNormalized(assetsDir, "Tests/EditMode/HeroAuthoredPoseTests.cs");
            Assert.IsFalse(Regex.IsMatch(poseTests, @"\[TestCase\(""hero_prince_anu"",\s*CharacterIdlePersonalityCatalog\.HeroicIdleSword\)\]"),
                "HeroAuthoredPoseTests.cs não deve mais esperar HeroicIdleSword para hero_prince_anu.");
        }

        [Test]
        public void AllUniqueIdles_AndClassCastWeaponAnims_ExistOnDiskWithValidMeta()
        {
            string assetsDir = ResolveGameAssetsDir();
            string heroAnimDir = Path.Combine(assetsDir, "Resources", "Animations", "Hero");
            Assert.IsTrue(Directory.Exists(heroAnimDir), "Diretório Resources/Animations/Hero ausente.");

            var guidRx = new Regex(@"^guid:\s*[0-9a-f]{32}\s*$", RegexOptions.Multiline);

            void AssertValidFbxMeta(string fbxPath)
            {
                Assert.IsTrue(File.Exists(fbxPath), $"FBX ausente: {fbxPath}");
                Assert.Greater(new FileInfo(fbxPath).Length, 1024, $"FBX vazio/corrompido: {fbxPath}");
                string metaPath = fbxPath + ".meta";
                Assert.IsTrue(File.Exists(metaPath), $"Meta ausente: {metaPath}");
                string metaText = File.ReadAllText(metaPath);
                Assert.IsTrue(guidRx.IsMatch(metaText), $"Meta sem GUID 32-hex válido: {metaPath}");
            }

            // 23 playable class idles
            Assert.AreEqual(23, ArcanaClassAnimationProfileCatalog.All23PlayableClassIds.Length);
            foreach (string classId in ArcanaClassAnimationProfileCatalog.All23PlayableClassIds)
            {
                AssertValidFbxMeta(Path.Combine(heroAnimDir, $"Idle_Authored_{classId}.fbx"));
            }

            // Aelira (hero_princess_anu)
            AssertValidFbxMeta(Path.Combine(heroAnimDir, "Idle_Authored_hero_princess_anu.fbx"));

            // 10 Legendary idles
            Assert.AreEqual(10, LegendaryIdleIds.Length);
            foreach (string legId in LegendaryIdleIds)
            {
                AssertValidFbxMeta(Path.Combine(heroAnimDir, $"Idle_Authored_{legId}.fbx"));
            }

            // 34 ClassAnim_*, 48 CastAnim_*, 82 WeaponAnim_* (28 base + 54 Fase 2 4-hit)
            string[] classAnims = Directory.GetFiles(heroAnimDir, "ClassAnim_*.fbx");
            string[] castAnims = Directory.GetFiles(heroAnimDir, "CastAnim_*.fbx");
            string[] weaponAnims = Directory.GetFiles(heroAnimDir, "WeaponAnim_*.fbx");

            Assert.AreEqual(34, classAnims.Length, $"Esperados 34 ClassAnim_*.fbx, encontrados {classAnims.Length}.");
            Assert.AreEqual(48, castAnims.Length, $"Esperados 48 CastAnim_*.fbx, encontrados {castAnims.Length}.");
            Assert.AreEqual(82, weaponAnims.Length, $"Esperados 82 WeaponAnim_*.fbx, encontrados {weaponAnims.Length}.");

            foreach (string f in classAnims) AssertValidFbxMeta(f);
            foreach (string f in castAnims) AssertValidFbxMeta(f);
            foreach (string f in weaponAnims) AssertValidFbxMeta(f);
        }

        [Test]
        public void AnimationCatalogs_ContainZeroForbiddenClipLiteralReferences()
        {
            string assetsDir = ResolveGameAssetsDir();

            string arcanaSrc = ReadNormalized(assetsDir, "Scripts/Core/Characters/ArcanaClassAnimationProfileCatalog.cs");
            // Exclui apenas a própria lista de bloqueio ForbiddenCombatOrSpellClips
            string arcanaWithoutDenylist = Regex.Replace(
                arcanaSrc,
                @"private\s+static\s+readonly\s+HashSet<string>\s+ForbiddenCombatOrSpellClips\s*=\s*new\s+HashSet<string>\([^)]*\)\s*\{[^}]*\};",
                string.Empty,
                RegexOptions.Singleline);

            string actionSrc = ReadNormalized(assetsDir, "Scripts/Presentation/CharacterActionProfileCatalog.cs");

            foreach (string forb in ForbiddenClipLiterals)
            {
                string literal = "\"" + forb + "\"";
                Assert.IsFalse(arcanaWithoutDenylist.IndexOf(literal, StringComparison.OrdinalIgnoreCase) >= 0,
                    $"ArcanaClassAnimationProfileCatalog.cs referencia clip proibido: {literal}");
                Assert.IsFalse(actionSrc.IndexOf(literal, StringComparison.OrdinalIgnoreCase) >= 0,
                    $"CharacterActionProfileCatalog.cs referencia clip proibido: {literal}");
            }
        }
    }
}
