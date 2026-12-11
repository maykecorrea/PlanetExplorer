using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Valida todo o sistema de nuvens volumétricas 3D, bloqueio de luz solar (sombras móveis no chão),
    /// chuva sutil aleatória e modificadores elementais de ambientes molhados (+Raios/Água/Gelo, -Fogo/Luz).
    /// </summary>
    public sealed class DynamicCloudAndRainWeatherTests
    {
        private readonly List<GameObject> _created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            WorldWeatherCombatContext.Reset();
            for (int i = 0; i < _created.Count; i++)
                if (_created[i] != null) Object.DestroyImmediate(_created[i]);
            _created.Clear();
        }

        [Test]
        public void CloudShadowProjection_ProjectsSunRayAndDriftsSmoothlyWithWind()
        {
            var clusters = CloudShadowProjectionRules.BuildTileableCloudClusters(14, seed: 4207);
            Assert.AreEqual(14, clusters.Length);

            CloudShadowProjectionRules.ComputeSunShadowProjectionOffset(0.45f, -0.75f, 0.48f, 44f, 0f, out float sx, out float sz);
            Assert.Greater(sx, 10f, "Raio solar inclinado deve projetar a sombra no eixo X no chão.");
            Assert.Greater(sz, 10f, "Raio solar inclinado deve projetar a sombra no eixo Z no chão.");

            // Verifica que o tile gera TANTO zonas de sol aberto (0) quanto sombras de nuvem reais (> 0.6)
            float minShadow = 1f, maxShadow = 0f;
            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    float s = CloudShadowProjectionRules.EvaluateTileShadowMask01(x / 32f, y / 32f, clusters, 0.48f);
                    if (s < minShadow) minShadow = s;
                    if (s > maxShadow) maxShadow = s;
                }
            }
            Assert.Less(minShadow, 0.05f, "Céu aberto precisa ter clareiras reais de sol.");
            Assert.Greater(maxShadow, 0.65f, "Nuvens precisam bloquear a luz gerando sombras nítidas no chão.");
        }

        [Test]
        public void RandomSubtleRainCycle_TransitionsNaturallyAndAccumulatesWetness()
        {
            var state = new DynamicRainWeatherState(ScenarioWeatherPreset.VaelMoraSurface, seed: 1337);
            bool sawRain = false;
            float maxRain = 0f;
            float maxWet = 0f;

            // Simula ~180 segundos de exploração em passos de 0.5s
            for (int i = 0; i < 360; i++)
            {
                state.Tick(0.5f, outdoorSkyActive: true, standingInWater: false);
                if (state.IsRaining) sawRain = true;
                if (state.RainIntensity01 > maxRain) maxRain = state.RainIntensity01;
                if (state.EffectiveWetness01 > maxWet) maxWet = state.EffectiveWetness01;
            }

            Assert.IsTrue(sawRain, "Chuva sutil aleatória deve cair naturalmente em cenários externos.");
            Assert.Greater(maxRain, 0.35f);
            Assert.Greater(maxWet, 0.55f, "Chuva deve deixar o ambiente molhado.");
            Assert.Greater(state.WindOffsetX, 100f, "Nuvens e sombras devem deslizar continuamente pelo cenário.");
        }

        [Test]
        public void WetEnvironmentElementalRules_BoostsLightningWaterIce_AndReducesFireAndLight()
        {
            float wet = 0.85f;

            var lightning = WetEnvironmentElementalRules.EvaluateDamageModifier(ElementType.Lightning, null, wet);
            Assert.AreEqual(WetElementalAffinity.Boosted, lightning.Affinity);
            Assert.AreEqual(1.28f, lightning.DamageMultiplier, 0.01f, "Raios devem receber +28% de dano em ambiente molhado.");

            var water = WetEnvironmentElementalRules.EvaluateDamageModifier(ElementType.Water, null, wet);
            Assert.AreEqual(WetElementalAffinity.Boosted, water.Affinity);
            Assert.Greater(water.DamageMultiplier, 1.15f);

            var ice = WetEnvironmentElementalRules.EvaluateDamageModifier(ElementType.Ice, null, wet);
            Assert.AreEqual(WetElementalAffinity.Boosted, ice.Affinity);
            Assert.Greater(ice.DamageMultiplier, 1.14f);

            var fire = WetEnvironmentElementalRules.EvaluateDamageModifier(ElementType.Fire, null, wet);
            Assert.AreEqual(WetElementalAffinity.Dampened, fire.Affinity);
            Assert.AreEqual(0.74f, fire.DamageMultiplier, 0.01f, "Fogo deve sofrer -26% de dano em ambiente molhado.");

            var light = WetEnvironmentElementalRules.EvaluateDamageModifier(ElementType.Light, null, wet);
            Assert.AreEqual(WetElementalAffinity.Dampened, light.Affinity);
            Assert.Less(light.DamageMultiplier, 0.95f);

            var phys = WetEnvironmentElementalRules.EvaluateDamageModifier(ElementType.Physical, "basic_1", wet);
            Assert.AreEqual(WetElementalAffinity.None, phys.Affinity);
            Assert.AreEqual(1.0f, phys.DamageMultiplier, 0.0001f);

            // Também detecta tags de fogo/raio mesmo quando a skill chega como Physical
            var lavaTag = WetEnvironmentElementalRules.EvaluateDamageModifier(ElementType.Physical, "lava_cleave", wet);
            Assert.AreEqual(WetElementalAffinity.Dampened, lavaTag.Affinity);
            var voltTag = WetEnvironmentElementalRules.EvaluateDamageModifier(ElementType.Physical, "volt_strike", wet);
            Assert.AreEqual(WetElementalAffinity.Boosted, voltTag.Affinity);

            // Ambiente seco = 100% neutro
            var dryLightning = WetEnvironmentElementalRules.EvaluateDamageModifier(ElementType.Lightning, null, 0.0f);
            Assert.AreEqual(1.0f, dryLightning.DamageMultiplier, 0.0001f);
        }

        [Test]
        public void DynamicCloudAndRainController_Builds3DClouds_AppliesSunLightCookie_AndClearsIndoors()
        {
            var sunGo = new GameObject("TestDirectionalSun");
            _created.Add(sunGo);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);

            var hostGo = new GameObject("TestWeatherHost");
            _created.Add(hostGo);

            bool outdoor = true;
            bool inWater = false;
            var ctrl = DynamicCloudAndRainController.EnsureFor(
                hostGo.transform,
                ScenarioWeatherPreset.VaelMoraSurface,
                anchorGetter: () => Vector3.zero,
                sunLightGetter: () => sun,
                outdoorSkyActiveGetter: () => outdoor,
                standingInWaterGetter: () => inWater,
                seed: 777);

            Assert.AreEqual(14, ctrl.ActiveCloudCount, "Deve criar o deck completo de nuvens 3D estilizadas.");
            Assert.IsNotNull(ctrl.CloudShadowCookieTexture, "Deve gerar a textura Light Cookie de bloqueio de luz.");
            Assert.AreSame(ctrl.CloudShadowCookieTexture, sun.cookie, "Luz direcional deve receber o Light Cookie das nuvens para projetar sombra no chão.");
            Assert.IsTrue(ctrl.IsOutdoorSkyActive);

            // Força chuva sutil e verifica atualização global do WorldWeatherCombatContext
            ctrl.WeatherState.ForceRainPhase(WeatherRainPhase.SubtleRain, 30f, 0.8f);
            ctrl.Step(0.1f);
            Assert.IsTrue(WorldWeatherCombatContext.IsRaining);
            Assert.IsTrue(WorldWeatherCombatContext.IsEnvironmentWet);

            // Entra em caverna com poça d'água: limpa o cookie do sol e suprime chuva do céu, mas mantém ambiente molhado pela poça!
            outdoor = false;
            inWater = true;
            ctrl.Step(0.25f);
            Assert.IsFalse(ctrl.IsOutdoorSkyActive);
            Assert.IsNull(sun.cookie, "Dentro de caverna/interior o Light Cookie de nuvem deve ser removido do sol.");
            Assert.IsTrue(WorldWeatherCombatContext.IsEnvironmentWet, "Poça d'água em caverna ainda deve manter o ambiente molhado para combate elemental.");
        }
    }
}
