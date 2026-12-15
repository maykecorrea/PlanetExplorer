using NUnit.Framework;
using PlanetDiscover.Presentation;

namespace PlanetDiscover.Tests
{
    /// <summary>Formacoes de rocha da caverna: sem esticar o UV (parede preta com risco ciano) e escala coerente com os paredoes.</summary>
    public class CavernRockAccentTests
    {
        [Test]
        public void CliffScale_IsNearlyUniform_SoUvIsNotSmeared()
        {
            Assert.LessOrEqual(KharDunCavernEnclosureController.CliffMaxVerticalStretch, 1.25f);
            Assert.GreaterOrEqual(KharDunCavernEnclosureController.CliffMaxVerticalStretch, 1.0f);
            Assert.Less(KharDunCavernEnclosureController.CliffUniformScaleMin, KharDunCavernEnclosureController.CliffUniformScaleMax);
        }

        [Test]
        public void CliffTiling_MatchesWallStrataDensity()
        {
            Assert.GreaterOrEqual(KharDunCavernEnclosureController.CliffTextureTiling, 1.5f);
            Assert.LessOrEqual(KharDunCavernEnclosureController.CliffTextureTiling, 3.5f);
        }
    }
}
