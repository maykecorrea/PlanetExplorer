using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Atlas Estelar AAA: seções, Vael-Mora como Cap. II, layout esquemático sem sobreposição e planetas secretos.</summary>
    public sealed class StarMapAtlasRulesTests
    {
        private static List<StarMapLayoutInput> BuildInputs(SpaceFlightPhysicsWorld world)
        {
            var list = new List<StarMapLayoutInput>();
            foreach (var b in world.Bodies)
            {
                if (b == null || b.IsStar) continue;
                list.Add(new StarMapLayoutInput
                {
                    BodyId = b.BodyId,
                    Section = StarMapAtlasRules.SectionOf(b.BodyId),
                    ChapterOrder = StarMapAtlasRules.Describe(b.BodyId, b.Name, false).ChapterOrder,
                    RealX = b.Position.X, RealZ = b.Position.Z, RealOrbitRadius = b.SemiMajorAxis
                });
            }
            return list;
        }

        [Test]
        public void VaelMora_IsStoryChapterTwo_WithItsGuardians()
        {
            var e = StarMapAtlasRules.Describe("planet_oceania", "Oceania Prime", false);
            Assert.AreEqual(StarMapSection.Story, e.Section);
            Assert.AreEqual("Vael-Mora", e.DisplayName);
            Assert.AreEqual("CAP. II", e.ChapterLabel);
            Assert.AreEqual("Oceania Prime", e.Subtitle);
            StringAssert.Contains("Serpente", e.GuardiansPt);
            Assert.AreEqual("planet_oceania", TerraNovaOrbitalEntryRules.VaelMoraSpacePlanetId, "o Atlas e a entrada da cena precisam usar o mesmo id");
        }

        [Test]
        public void StoryPlanets_ListInChapterOrder_EndgameLast()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            var story = new List<StarMapPlanetEntry>();
            foreach (var b in world.Bodies)
            {
                if (b == null || b.IsStar) continue;
                var e = StarMapAtlasRules.Describe(b.BodyId, b.Name, false);
                if (e.Section == StarMapSection.Story) story.Add(e);
            }
            story.Sort(StarMapAtlasRules.CompareForList);
            var labels = story.ConvertAll(s => s.ChapterLabel);
            CollectionAssert.AreEqual(
                new[] { "INÍCIO", "CAP. I", "CAP. II", "CAP. III", "CAP. IV", "CAP. V", "CAP. VI", "CAP. VII", "CAP. VIII", "ENDGAME" },
                labels);
            Assert.AreEqual("Khar-Dûn", story[1].DisplayName, "o rótulo (Cap. I) sai do nome e vira selo");
            Assert.AreEqual("Ferrum-IX", story[3].DisplayName);
            Assert.AreEqual("Nó-Zero", story[4].DisplayName);
            Assert.AreEqual("Miragem de Vidro", story[5].DisplayName);
            Assert.AreEqual("Selva de Vyr", story[6].DisplayName);
            Assert.AreEqual("Coração de ANU", story[9].DisplayName);
        }

        [Test]
        public void SecretPlanets_ExistInTheWorld_AndAreSecretSection()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            foreach (var id in StarMapAtlasRules.SecretPlanetIds)
            {
                Assert.IsNotNull(world.GetBody(id), id + " precisa existir no Voo Espacial");
                Assert.AreEqual(StarMapSection.Secret, StarMapAtlasRules.SectionOf(id));
            }
            Assert.IsFalse(StarMapAtlasRules.IsSecretPlanet("planet_oceania"));
            Assert.IsTrue(StarMapAtlasRules.ShouldRevealSecret(900f, 600f));
            Assert.IsFalse(StarMapAtlasRules.ShouldRevealSecret(5000f, 600f));
        }

        [Test]
        public void SchematicLayout_KeepsPlanetsApart_InsideTheFrame()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            var inputs = BuildInputs(world);
            var pos = StarMapAtlasRules.ComputeSchematicLayout(inputs);
            float minD = float.MaxValue;
            for (int i = 0; i < pos.Length; i++)
            {
                float r = (float)Math.Sqrt(pos[i].X * pos[i].X + pos[i].Y * pos[i].Y);
                Assert.Less(r, StarMapAtlasRules.LayoutExtent, inputs[i].BodyId + " fora do quadro");
                Assert.Greater(r, StarMapAtlasRules.HubRing, inputs[i].BodyId + " em cima do Sol");
                for (int j = i + 1; j < pos.Length; j++)
                {
                    float dx = pos[i].X - pos[j].X, dy = pos[i].Y - pos[j].Y;
                    minD = Math.Min(minD, (float)Math.Sqrt(dx * dx + dy * dy));
                }
            }
            Assert.Greater(minD, 0.5f, "planetas do esquema não podem se amontoar");

            // história: Terra Nova no topo, capítulos em sentido horário
            int terra = inputs.FindIndex(x => x.BodyId == "planet_terra_verde");
            Assert.AreEqual(StarMapAtlasRules.StoryRing, pos[terra].Y, 0.001f);
        }

        [Test]
        public void Anomalies_GoToDistinctDiagonals()
        {
            var world = new SpaceFlightPhysicsWorld(new StarGalaxySystem(7742), 7742);
            var real = new List<CosmicVec3>();
            foreach (var bh in world.BlackHoles) real.Add(bh.Position);
            var pos = StarMapAtlasRules.SchematicAnomalies(real);
            var seen = new HashSet<string>();
            foreach (var p in pos)
            {
                float r = (float)Math.Sqrt(p.X * p.X + p.Y * p.Y);
                Assert.AreEqual(StarMapAtlasRules.AnomalyRing, r, 0.01f);
                Assert.IsTrue(seen.Add($"{Math.Sign(p.X)}{Math.Sign(p.Y)}"), "duas anomalias na mesma diagonal");
            }
        }

        [Test]
        public void RealToSchematic_SnapsToAnchors_AndStaysInFrame()
        {
            var real = new List<StarMapPoint> { new StarMapPoint(0f, 0f), new StarMapPoint(5000f, 0f), new StarMapPoint(0f, 8000f) };
            var sch = new List<StarMapPoint> { new StarMapPoint(0f, 0f), new StarMapPoint(1.15f, 0f), new StarMapPoint(0f, 2.5f) };
            var a = StarMapAtlasRules.RealToSchematic(5000f, 0f, real, sch, 3500f);
            Assert.AreEqual(1.15f, a.X, 0.001f);
            var near = StarMapAtlasRules.RealToSchematic(5100f, 0f, real, sch, 3500f);
            Assert.AreEqual(1.15f, near.X, 0.08f, "perto de um planeta a nave fica colada nele");
            var far = StarMapAtlasRules.RealToSchematic(900000f, 900000f, real, sch, 3500f);
            Assert.LessOrEqual(Math.Sqrt(far.X * far.X + far.Y * far.Y), StarMapAtlasRules.LayoutExtent);
        }

        [Test]
        public void Search_IgnoresAccentsAndCase()
        {
            Assert.IsTrue(StarMapAtlasRules.MatchesSearch("khar dun", "Khar-Dûn", "", "CAP. I"));
            Assert.IsTrue(StarMapAtlasRules.MatchesSearch("oceania", "Vael-Mora", "Oceania Prime", "CAP. II"));
            Assert.IsTrue(StarMapAtlasRules.MatchesSearch("cap ii", "Vael-Mora", "", "CAP. II"));
            Assert.IsFalse(StarMapAtlasRules.MatchesSearch("jupiter", "Vael-Mora", "Oceania Prime", "CAP. II"));
            Assert.IsTrue(StarMapAtlasRules.MatchesSearch("  ", "x", "", ""));
        }

        [Test]
        public void StarMapSun3D_StylesheetAndOffscreenStage_BuildTickAndDisposeCleanly()
        {
            var uss = UnityEngine.Resources.Load<UnityEngine.UIElements.StyleSheet>(
                PlanetDiscover.Presentation.UI.SpaceStarMapSun3DStage.SunCssUssResource);
            Assert.IsNotNull(uss, "SpaceStarMapSun.uss precisa carregar de Resources/UI/SpaceStarMapSun");

            using (var stage = new PlanetDiscover.Presentation.UI.SpaceStarMapSun3DStage())
            {
                stage.EnsureBuilt();
                Assert.IsTrue(stage.IsBuilt, "Estúdio 3D do Sol precisa construir esfera, câmera e RenderTexture");
                Assert.IsNotNull(stage.StageTexture, "RenderTexture 3D do Sol não pode ser nulo");
                Assert.AreEqual(PlanetDiscover.Presentation.UI.SpaceStarMapSun3DStage.StageTextureSize, stage.StageTexture.width);
                Assert.AreEqual(PlanetDiscover.Presentation.UI.SpaceStarMapSun3DStage.StageTextureSize, stage.StageTexture.height);
                Assert.AreEqual(4, stage.ProminenceLoopCount, "Sol 3D precisa ter 4 arcos magnéticos de proeminência 3D");
                Assert.IsTrue(stage.Has3DParticleSystem, "Sol 3D precisa de sistema de partículas 3D de erupções");
                Assert.Greater(PlanetDiscover.Presentation.UI.SpaceStarMapSun3DStage.SunRadiusToHalfExtentRatio, 0.35f);
                Assert.Less(PlanetDiscover.Presentation.UI.SpaceStarMapSun3DStage.SunRadiusToHalfExtentRatio, 0.65f);

                stage.SetStageVisible(true);
                Assert.IsTrue(stage.IsStageVisible);
                stage.Tick(0.016f, 0.016f);
                stage.Tick(0.016f, 0.032f);

                using (var expandedMap = new PlanetDiscover.Presentation.UI.SpaceUniverseStarMapView(
                    () => null, () => null, expanded: true, sharedSunStage: stage))
                {
                    Assert.IsTrue(expandedMap.HasLive3DSunLayer, "Atlas Estelar expandido precisa montar camada 3D + partículas CSS do Sol");
                    Assert.AreEqual(44, expandedMap.SunCssParticleCount, "Atlas expandido precisa ter 44 partículas CSS vivas (4 arquétipos)");
                    Assert.IsNotNull(expandedMap.Root.Q("StarMapSun3DLayer"));
                    Assert.IsNotNull(expandedMap.Root.Q("StarMapSun3DViewport"));
                }

                stage.SetStageVisible(false);
                Assert.IsFalse(stage.IsStageVisible);
            }
        }
    }
}
