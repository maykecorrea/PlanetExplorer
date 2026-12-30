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
    }
}
