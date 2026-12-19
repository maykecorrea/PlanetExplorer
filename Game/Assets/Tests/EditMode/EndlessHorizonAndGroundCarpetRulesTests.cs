using System;
using NUnit.Framework;
using PlanetDiscover.Core.FerrumIX;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.NoZero;
using PlanetDiscover.Core.SelvaVyr;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class EndlessHorizonAndGroundCarpetRulesTests
    {
        [Test]
        public void AllSevenHorizonBiomes_HaveOrderedParallaxAerialHazeAndOpenProfiles()
        {
            foreach (EndlessHorizonBiome biome in Enum.GetValues(typeof(EndlessHorizonBiome)))
            {
                var spec = EndlessHorizonVistaRules.GetSpec(biome);
                Assert.NotNull(spec, $"{biome} spec missing");
                Assert.AreEqual(4, spec.Layers.Length, $"{biome} deve ter 4 camadas de silhueta");
                Assert.AreEqual(3, spec.MistBands.Length, $"{biome} deve ter 3 faixas de bruma");
                Assert.Greater(spec.ExpanseOuterRadiusMeters, 1500f, $"{biome} saia deve cobrir o horizonte");
                Assert.Less(spec.Layers[spec.Layers.Length - 1].RadiusMeters + 200f, EndlessHorizonVistaRules.MinFarClipMeters,
                    $"{biome} última camada deve caber dentro do farClipPlane");
                Assert.LessOrEqual(spec.GroundMist.Opacity01, EndlessHorizonVistaRules.MaxGroundMistOpacity,
                    $"{biome} neblina rasteira deve manter transparência suave");
                Assert.LessOrEqual(spec.CloudVeil.Opacity01, EndlessHorizonVistaRules.MaxCloudVeilOpacity,
                    $"{biome} véu de nuvens 360 deve manter transparência suave");

                float prevRadius = 0f;
                float prevHaze = -1f;
                float prevParallax = -1f;
                for (int i = 0; i < spec.Layers.Length; i++)
                {
                    var l = spec.Layers[i];
                    Assert.Greater(l.RadiusMeters, prevRadius, $"{biome} camada {i} raio crescente");
                    Assert.Greater(l.AerialHaze01, prevHaze, $"{biome} camada {i} perspectiva aérea crescente");
                    Assert.Greater(l.ParallaxFactor, prevParallax, $"{biome} camada {i} parallax crescente");
                    Assert.Less(l.ParallaxFactor, 1f, $"{biome} camada {i} parallax < 1");
                    Assert.LessOrEqual(l.MinHeightMeters / l.MaxHeightMeters, 0.65f, $"{biome} camada {i} não pode ser paredão contínuo");

                    // Perfil deve ser contínuo/periódico em 0 e 2π e variar (vales + cumes)
                    float h0 = EndlessHorizonVistaRules.EvaluateSilhouetteHeight01(l, 0f, spec.LandmarkAngleRad, out _);
                    float h2Pi = EndlessHorizonVistaRules.EvaluateSilhouetteHeight01(l, (float)(Math.PI * 2.0), spec.LandmarkAngleRad, out _);
                    Assert.AreEqual(h0, h2Pi, 1e-3f, $"{biome} camada {i} sem costura em 0/2π");

                    float mn = 1f, mx = 0f;
                    for (int s = 0; s < 72; s++)
                    {
                        float a = s / 72f * (float)(Math.PI * 2.0);
                        float v = EndlessHorizonVistaRules.EvaluateSilhouetteHeight01(l, a, spec.LandmarkAngleRad, out _);
                        Assert.GreaterOrEqual(v, 0f);
                        Assert.LessOrEqual(v, 1f);
                        if (v < mn) mn = v;
                        if (v > mx) mx = v;
                    }
                    Assert.Greater(mx - mn, 0.22f, $"{biome} camada {i} precisa de vales e picos variados");

                    prevRadius = l.RadiusMeters;
                    prevHaze = l.AerialHaze01;
                    prevParallax = l.ParallaxFactor;
                }
            }
        }

        [Test]
        public void AllSixGroundCarpetBiomes_HaveDistinctNaturalPalettesAndRespectSlopeLimits()
        {
            foreach (GroundCarpetBiome biome in Enum.GetValues(typeof(GroundCarpetBiome)))
            {
                var pal = GroundFoliageAndRockRules.GetPalette(biome);
                Assert.Greater(pal.GrassCellSpacingMeters, 1.0f);
                Assert.Greater(pal.GrassCoverageChance, 0.1f);
                Assert.Greater(pal.GrassMaxScale, pal.GrassMinScale);
                Assert.IsFalse(string.IsNullOrEmpty(pal.SoilApronTextureResource));
                Assert.IsFalse(string.IsNullOrEmpty(pal.SoilApronNormalResource));

                // Inclinação acima de MaxRockSlopeDegrees não planta nada
                var cliff = GroundFoliageAndRockRules.EvaluateCell(biome, 12, 34, 24f, 68f, 62f, 1f);
                Assert.AreEqual(GroundDetailPropKind.None, cliff.Kind, $"{biome} não pode plantar em penhasco vertical");

                // Inclinação entre MaxGrassSlopeDegrees e MaxRockSlopeDegrees nunca planta grama/samambaia (só rocha/seixo)
                for (int x = 0; x < 40; x++)
                {
                    var steep = GroundFoliageAndRockRules.EvaluateCell(biome, x, 7, x * 2.5f, 17f, 42f, 1.5f);
                    Assert.AreNotEqual(GroundDetailPropKind.LushGrassTuft, steep.Kind);
                    Assert.AreNotEqual(GroundDetailPropKind.WildFernPlant, steep.Kind);
                }

                // Em terreno plano produz variedade completa (grama + samambaia + rocha + seixos)
                int grass = 0, ferns = 0, rocks = 0, pebbles = 0;
                for (int ix = -20; ix < 20; ix++)
                for (int iz = -20; iz < 20; iz++)
                {
                    var s = GroundFoliageAndRockRules.EvaluateCell(biome, ix, iz, ix * 2.5f, iz * 2.5f, 6f, 1f);
                    if (s.Kind == GroundDetailPropKind.LushGrassTuft) grass++;
                    else if (s.Kind == GroundDetailPropKind.WildFernPlant) ferns++;
                    else if (s.Kind == GroundDetailPropKind.SculptedRock) rocks++;
                    else if (s.Kind == GroundDetailPropKind.ShorePebbleCluster) pebbles++;
                }
                Assert.Greater(grass, 100, $"{biome} deve gerar cobertura densa de grama 3D");
                Assert.Greater(ferns, 10, $"{biome} deve gerar samambaias/plantas silvestres");
                Assert.Greater(rocks, 15, $"{biome} deve gerar rochas esculpidas");
                Assert.Greater(pebbles, 50, $"{biome} deve gerar cascalhos/seixos");
            }
        }

        [Test]
        public void Phases3To6_PerimeterTerrainDropsOpenlyInsteadOfBlockingBoxWalls()
        {
            // Antes os 4 mundos subiam paredões de +30m..+45m na borda (±215m). Agora abrem em declive suave para o horizonte sem fim!
            Assert.Less(FerrumIXWorldData.SampleTerrainVisualY(215f, 215f), 0f, "Ferrum-IX borda deve descer aberta sem paredão");
            Assert.Less(NoZeroWorldData.SampleTerrainVisualY(215f, 215f), -3f, "Nó-Zero borda deve descer aberta sem paredão");
            Assert.Less(MiragemWorldData.SampleTerrainVisualY(215f, 215f), -2f, "Miragem borda deve descer aberta sem paredão");
            Assert.Less(SelvaVyrWorldData.SampleTerrainVisualY(215f, 215f), 0f, "Selva Vyr borda deve descer aberta sem paredão");
        }
    }
}
