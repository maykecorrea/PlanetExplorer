using System;
using NUnit.Framework;
using PlanetDiscover.Core.CoracaoAnu;
using PlanetDiscover.Core.EclipsePerpetuo;
using PlanetDiscover.Core.FendaDestrocos;
using PlanetDiscover.Core.FerrumIX;
using PlanetDiscover.Core.MarDeNevoa;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.NoZero;
using PlanetDiscover.Core.SelvaVyr;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class EndlessHorizonAndGroundCarpetRulesTests
    {
        [Test]
        public void AllTwelveHorizonBiomes_HaveOrderedParallaxAerialHazeAndOpenProfiles()
        {
            var allBiomes = (EndlessHorizonBiome[])Enum.GetValues(typeof(EndlessHorizonBiome));
            Assert.AreEqual(12, allBiomes.Length, "Devem existir exatamente 12 biomas de horizonte sem fim (incl. Phase7..Epilogue).");
            Assert.AreEqual(6400f, EndlessHorizonVistaRules.MinFarClipMeters, 0.01f, "MinFarClipMeters deve ser 6400m.");

            foreach (EndlessHorizonBiome biome in allBiomes)
            {
                var spec = EndlessHorizonVistaRules.GetSpec(biome);
                Assert.NotNull(spec, $"{biome} spec missing");
                Assert.AreEqual(biome, spec.Biome, $"{biome} spec deve corresponder ao enum solicitado");
                Assert.AreEqual(4, spec.Layers.Length, $"{biome} deve ter 4 camadas de silhueta");
                Assert.AreEqual(3, spec.MistBands.Length, $"{biome} deve ter 3 faixas de bruma");
                Assert.GreaterOrEqual(spec.ExpanseInnerRadiusMeters, 1040f, $"{biome} raio interno da saia deve limpar o mundo 2000m");
                Assert.GreaterOrEqual(spec.ExpanseOuterRadiusMeters, 5600f, $"{biome} saia deve cobrir >= 5600m ate o horizonte");
                Assert.GreaterOrEqual(spec.Layers[0].RadiusMeters, 1480f, $"{biome} camada 0 deve liberar a diagonal de 1414.21m");
                Assert.Less(spec.Layers[3].RadiusMeters + 200f, 6400f,
                    $"{biome} ultima camada + 200m deve caber dentro do farClipPlane (6400m)");
                Assert.LessOrEqual(spec.GroundMist.Opacity01, EndlessHorizonVistaRules.MaxGroundMistOpacity,
                    $"{biome} neblina rasteira deve manter transparencia suave");
                Assert.LessOrEqual(spec.CloudVeil.Opacity01, EndlessHorizonVistaRules.MaxCloudVeilOpacity,
                    $"{biome} veu de nuvens 360 deve manter transparencia suave");

                float prevRadius = 0f;
                float prevHaze = -1f;
                float prevParallax = -1f;
                for (int i = 0; i < spec.Layers.Length; i++)
                {
                    var l = spec.Layers[i];
                    Assert.Greater(l.RadiusMeters, prevRadius, $"{biome} camada {i} raio crescente");
                    Assert.Greater(l.AerialHaze01, prevHaze, $"{biome} camada {i} perspectiva aerea crescente");
                    Assert.Greater(l.ParallaxFactor, prevParallax, $"{biome} camada {i} parallax crescente");
                    Assert.Less(l.ParallaxFactor, 1f, $"{biome} camada {i} parallax < 1");
                    Assert.LessOrEqual(l.MinHeightMeters / l.MaxHeightMeters, 0.65f, $"{biome} camada {i} nao pode ser paredao continuo");

                    // Perfil deve ser continuo/periodico em 0 e 2pi e variar (vales + cumes)
                    float h0 = EndlessHorizonVistaRules.EvaluateSilhouetteHeight01(l, 0f, spec.LandmarkAngleRad, out _);
                    float h2Pi = EndlessHorizonVistaRules.EvaluateSilhouetteHeight01(l, (float)(Math.PI * 2.0), spec.LandmarkAngleRad, out _);
                    Assert.AreEqual(h0, h2Pi, 1e-3f, $"{biome} camada {i} sem costura em 0/2pi");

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

                // Inclinacao acima de MaxRockSlopeDegrees nao planta nada
                var cliff = GroundFoliageAndRockRules.EvaluateCell(biome, 12, 34, 24f, 68f, 62f, 1f);
                Assert.AreEqual(GroundDetailPropKind.None, cliff.Kind, $"{biome} nao pode plantar em penhasco vertical");

                // Inclinacao entre MaxGrassSlopeDegrees e MaxRockSlopeDegrees nunca planta grama/samambaia (so rocha/seixo)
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
        public void Phases3To10AndPortoLivre_PerimeterTerrainDropsOpenlyAt515Meters()
        {
            // F3-F10 expandidos para 2000x2000m (borda aberta em ±1015m); Porto Livre permanece compacto (±515m).
            float[] expandedCoords = { -1015f, 1015f };
            foreach (float x in expandedCoords)
            foreach (float z in expandedCoords)
            {
                Assert.Less(FerrumIXWorldData.SampleTerrainVisualY(x, z), 0f, $"Ferrum-IX borda ({x},{z}) deve descer aberta sem paredao");
                Assert.Less(NoZeroWorldData.SampleTerrainVisualY(x, z), -3f, $"No-Zero borda ({x},{z}) deve descer aberta sem paredao");
                Assert.Less(MiragemWorldData.SampleTerrainVisualY(x, z), -2f, $"Miragem borda ({x},{z}) deve descer aberta sem paredao");
                Assert.Less(SelvaVyrWorldData.SampleTerrainVisualY(x, z), 0f, $"Selva Vyr borda ({x},{z}) deve descer aberta sem paredao");
                Assert.Less(FendaDestrocosWorldData.SampleTerrainVisualY(x, z), 0f, $"Fenda dos Destrocos borda ({x},{z}) deve descer aberta sem paredao");
                Assert.Less(EclipsePerpetuoWorldData.SampleTerrainVisualY(x, z), 0f, $"Eclipse Perpetuo borda ({x},{z}) deve descer aberta sem paredao");
                Assert.Less(MarDeNevoaWorldData.SampleTerrainVisualY(x, z), 0f, $"Mar de Nevoa borda ({x},{z}) deve descer aberta sem paredao");
                Assert.Less(CoracaoAnuWorldData.SampleTerrainVisualY(x, z), 0f, $"Coracao de ANU borda ({x},{z}) deve descer aberta sem paredao");
            }

            float[] compactCoords = { -515f, 515f };
            foreach (float x in compactCoords)
            foreach (float z in compactCoords)
            {
                Assert.Less(PortoLivreAnuWorldData.SampleTerrainVisualY(x, z), 0f, $"Porto Livre borda ({x},{z}) deve descer aberta sem paredao");
            }
        }

        [Test]
        public void ResponsiveHorizonMath_ProducesProportionalTileUAndAspectScaling()
        {
            float tileU = EndlessHorizonVistaRules.ComputeProportionalTileU(1520f, 290f, 2.704f);
            Assert.GreaterOrEqual(tileU, 5f, "ComputeProportionalTileU must clamp/stay >= 5f.");
            Assert.LessOrEqual(tileU, 10f, "ComputeProportionalTileU must clamp/stay <= 10f.");

            float refScale = EndlessHorizonVistaRules.ComputeResponsiveVerticalScale(16f / 9f, 52f);
            Assert.AreEqual(1.0f, refScale, 1e-3f, "Reference 16:9 @ 52deg FOV vertical scale must be 1.0f.");

            float narrowScale = EndlessHorizonVistaRules.ComputeResponsiveVerticalScale(4f / 3f, 52f);
            Assert.Less(narrowScale, 1.0f, "4:3 vertical scale should be < 1.0f.");
            Assert.GreaterOrEqual(narrowScale, 0.86f, "4:3 vertical scale must respect lower clamp 0.86f.");

            float ultraWideScale = EndlessHorizonVistaRules.ComputeResponsiveVerticalScale(21f / 9f, 52f);
            Assert.Greater(ultraWideScale, 1.0f, "21:9 vertical scale should be > 1.0f.");
            Assert.LessOrEqual(ultraWideScale, 1.18f, "21:9 vertical scale must respect upper clamp 1.18f.");

            Assert.Less(EndlessHorizonVistaRules.ComputeResponsiveVerticalScale(16f / 9f, 35f), 1.0f,
                "Narrower FOV (35deg) vertical scale should be < 1.0f.");
            Assert.Greater(EndlessHorizonVistaRules.ComputeResponsiveVerticalScale(16f / 9f, 75f), 1.0f,
                "Wider FOV (75deg) vertical scale should be > 1.0f.");

            float midOffset = EndlessHorizonVistaRules.ComputeResponsiveHorizonOffsetY(12f, 0f, 0.5f);
            Assert.Greater(midOffset, 0f, "Positive camera elevation should yield positive horizon Y offset.");
            Assert.LessOrEqual(midOffset, 28f, "Horizon Y offset must not exceed 28f.");

            Assert.AreEqual(0f, EndlessHorizonVistaRules.ComputeResponsiveHorizonOffsetY(0f, 0f, 0.5f), 1e-6f,
                "Zero delta elevation should yield 0f horizon Y offset.");

            Assert.AreEqual(-12f, EndlessHorizonVistaRules.ComputeResponsiveHorizonOffsetY(-1000f, 0f, 1.0f), 1e-6f,
                "Extreme negative elevation must clamp cleanly to -12f.");
            Assert.AreEqual(28f, EndlessHorizonVistaRules.ComputeResponsiveHorizonOffsetY(1000f, 0f, 1.0f), 1e-6f,
                "Extreme positive elevation must clamp cleanly to 28f.");
        }

        [Test]
        public void ResponsiveHorizonMath_GuardsNonFiniteInputs()
        {
            Assert.AreEqual(1f, EndlessHorizonVistaRules.ComputeResponsiveVerticalScale(float.NaN, 52f), 1e-6f);
            Assert.AreEqual(1f, EndlessHorizonVistaRules.ComputeResponsiveVerticalScale(16f / 9f, float.NaN), 1e-6f);
            Assert.AreEqual(1f, EndlessHorizonVistaRules.ComputeResponsiveVerticalScale(float.PositiveInfinity, 52f), 1e-6f);
            Assert.AreEqual(1f, EndlessHorizonVistaRules.ComputeResponsiveVerticalScale(float.NegativeInfinity, 52f), 1e-6f);
            Assert.AreEqual(1f, EndlessHorizonVistaRules.ComputeResponsiveVerticalScale(16f / 9f, float.PositiveInfinity), 1e-6f);
            Assert.AreEqual(1f, EndlessHorizonVistaRules.ComputeResponsiveVerticalScale(16f / 9f, float.NegativeInfinity), 1e-6f);

            Assert.AreEqual(0f, EndlessHorizonVistaRules.ComputeResponsiveHorizonOffsetY(float.NaN, 0f, 0.5f), 1e-6f);
            Assert.AreEqual(0f, EndlessHorizonVistaRules.ComputeResponsiveHorizonOffsetY(10f, float.NaN, 0.5f), 1e-6f);
            Assert.AreEqual(0f, EndlessHorizonVistaRules.ComputeResponsiveHorizonOffsetY(10f, 0f, float.NaN), 1e-6f);
            Assert.AreEqual(0f, EndlessHorizonVistaRules.ComputeResponsiveHorizonOffsetY(float.PositiveInfinity, 0f, 0.5f), 1e-6f);
            Assert.AreEqual(0f, EndlessHorizonVistaRules.ComputeResponsiveHorizonOffsetY(float.NegativeInfinity, 0f, 0.5f), 1e-6f);
            Assert.AreEqual(0f, EndlessHorizonVistaRules.ComputeResponsiveHorizonOffsetY(10f, float.PositiveInfinity, 0.5f), 1e-6f);
            Assert.AreEqual(0f, EndlessHorizonVistaRules.ComputeResponsiveHorizonOffsetY(10f, float.NegativeInfinity, 0.5f), 1e-6f);
            Assert.AreEqual(0f, EndlessHorizonVistaRules.ComputeResponsiveHorizonOffsetY(10f, 0f, float.PositiveInfinity), 1e-6f);
            Assert.AreEqual(0f, EndlessHorizonVistaRules.ComputeResponsiveHorizonOffsetY(10f, 0f, float.NegativeInfinity), 1e-6f);
            Assert.AreEqual(0f, EndlessHorizonVistaRules.ComputeResponsiveHorizonOffsetY(float.PositiveInfinity, 0f, 0f), 1e-6f);
            Assert.AreEqual(0f, EndlessHorizonVistaRules.ComputeResponsiveHorizonOffsetY(float.MaxValue, -float.MaxValue, 0f), 1e-6f);
            Assert.AreEqual(28f, EndlessHorizonVistaRules.ComputeResponsiveHorizonOffsetY(float.MaxValue, -float.MaxValue, 1f), 1e-6f);
            Assert.AreEqual(-12f, EndlessHorizonVistaRules.ComputeResponsiveHorizonOffsetY(-float.MaxValue, float.MaxValue, 1f), 1e-6f);
        }
    }
}
