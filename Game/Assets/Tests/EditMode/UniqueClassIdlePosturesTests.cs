using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valida o contrato AAA de postura idle única para todas as 23 classes jogáveis
    /// (22 Classes Arcanas oficiais + 23ª Classe Especial Secreta `arconte_eter`):
    /// - 23 clips `Idle_Authored_<classId>.fbx` + `.fbx.meta` existentes e únicos no disco (0 duplicatas);
    /// - Ambos os gêneros (M/F) em `ArcanaClassAnimationProfileCatalog` usam o idle único da classe;
    /// - `AllProfiles.Count == 22` preservado para compatibilidade, com `arconte_eter` resolvido via `GetProfile` / `SpecialCosmicMageProfile`.
    /// </summary>
    public class UniqueClassIdlePosturesTests
    {
        private static string ResolveHeroAnimationsDir()
        {
            string[] candidates =
            {
                Path.Combine("Game", "Assets", "Resources", "Animations", "Hero"),
                Path.Combine("Assets", "Resources", "Animations", "Hero"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "Game", "Assets", "Resources", "Animations", "Hero"),
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                if (Directory.Exists(candidates[i]))
                    return Path.GetFullPath(candidates[i]);
            }
            return Path.GetFullPath(candidates[0]);
        }

        [Test]
        public void All23PlayableClasses_HaveDistinctUniqueExplorationIdleClips_AndPreserve22CanonicalCount()
        {
            Assert.AreEqual(23, ArcanaClassAnimationProfileCatalog.All23PlayableClassIds.Length,
                "Devem existir exatamente 23 classes jogáveis (22 Arcanas + arconte_eter).");
            Assert.AreEqual(ArcanaClassAnimationProfileCatalog.ExpectedArcanaClassCount,
                ArcanaClassAnimationProfileCatalog.AllProfiles.Count,
                "AllProfiles deve continuar com exatamente 22 Classes Arcanas canônicas.");
            Assert.IsNotNull(ArcanaClassAnimationProfileCatalog.SpecialCosmicMageProfile,
                "SpecialCosmicMageProfile (arconte_eter) deve estar inicializado.");

            var seenClips = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenSignatures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string classId in ArcanaClassAnimationProfileCatalog.All23PlayableClassIds)
            {
                Assert.IsTrue(ArcanaClassAnimationProfileCatalog.IsKnownArcanaClass(classId),
                    $"Classe {classId} deve ser reconhecida por IsKnownArcanaClass.");

                var prof = ArcanaClassAnimationProfileCatalog.GetProfile(classId);
                Assert.IsNotNull(prof, $"Perfil de animação ausente para {classId}.");
                Assert.IsNotNull(prof.Male, $"{classId}: perfil masculino ausente.");
                Assert.IsNotNull(prof.Female, $"{classId}: perfil feminino ausente.");

                string expectedClip = "Idle_Authored_" + classId;
                Assert.AreEqual(expectedClip, prof.Male.ExplorationIdleClip,
                    $"{classId} (M) deve usar seu idle único autorado {expectedClip}.");
                Assert.AreEqual(expectedClip, prof.Female.ExplorationIdleClip,
                    $"{classId} (F) deve usar seu idle único autorado {expectedClip}.");

                Assert.IsTrue(seenClips.Add(expectedClip),
                    $"Clip de idle duplicado entre classes: {expectedClip}");

                Assert.IsTrue(seenSignatures.Add(prof.Male.ComputeSignatureKey(classId)),
                    $"Assinatura M duplicada para {classId}.");
                Assert.IsTrue(seenSignatures.Add(prof.Female.ComputeSignatureKey(classId)),
                    $"Assinatura F duplicada para {classId}.");
            }

            Assert.AreEqual(23, seenClips.Count, "Todas as 23 classes devem ter 23 clips Idle_Authored_* distintos.");
            Assert.AreEqual(46, seenSignatures.Count, "Todas as 23 classes x 2 gêneros devem ter 46 assinaturas únicas.");
        }

        [Test]
        public void All23UniqueClassIdleFbxAndMetaFiles_ExistOnDisk_WithNonEmptyPayloads()
        {
            string heroAnimDir = ResolveHeroAnimationsDir();
            Assert.IsTrue(Directory.Exists(heroAnimDir),
                "Diretório Resources/Animations/Hero não encontrado: " + heroAnimDir);

            foreach (string classId in ArcanaClassAnimationProfileCatalog.All23PlayableClassIds)
            {
                string fbxPath = Path.Combine(heroAnimDir, $"Idle_Authored_{classId}.fbx");
                string metaPath = fbxPath + ".meta";

                Assert.IsTrue(File.Exists(fbxPath), $"FBX de postura única ausente: {fbxPath}");
                Assert.IsTrue(File.Exists(metaPath), $"Meta de postura única ausente: {metaPath}");

                var fi = new FileInfo(fbxPath);
                Assert.Greater(fi.Length, 100 * 1024, $"FBX {fbxPath} parece vazio/corrompido ({fi.Length} bytes).");

                string metaText = File.ReadAllText(metaPath);
                Assert.IsTrue(metaText.Contains("firstFrame: 1") && metaText.Contains("lastFrame: 204"),
                    $"{metaPath} precisa manter take Frames 1..204.");
                Assert.IsTrue(metaText.Contains("loopTime: 1"),
                    $"{metaPath} precisa estar configurado em loop (loopTime: 1).");
            }
        }

        [Test]
        public void SpecialCosmicMageClassId_MatchesAnimationProfile()
        {
            var prof = ArcanaClassAnimationProfileCatalog.GetProfile(SpecialCosmicMageClassSystem.ClassId);
            Assert.IsNotNull(prof);
            Assert.AreEqual(SpecialCosmicMageClassSystem.ClassId, prof.ClassId);
            Assert.AreEqual("Idle_Authored_arconte_eter", prof.Male.ExplorationIdleClip);
            Assert.AreEqual("Idle_Authored_arconte_eter", prof.Female.ExplorationIdleClip);
            Assert.AreEqual(3, prof.ComboSteps.Length);
            Assert.AreEqual(3, prof.FemaleComboSteps.Length);
        }
    }
}
