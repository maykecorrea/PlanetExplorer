using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Suite EditMode completa do Pilar 2 (Conquista Planetária RTS Warcraft/StarCraft):
    /// catálogo de teatros, simulação determinística dos 6 layouts, captura de Relés Táticos,
    /// Ataque Orbital da Nave-Mãe, Perigos Ambientais de Bioma, Match Report,
    /// Cercos/Bônus Galácticos/Null-Safety de saves v1-v8 e compatibilidade de Fenda de Aurora.
    /// </summary>
    public sealed class PlanetConquestRtsCompleteTests
    {
        private static void Run(SquadBattleSim sim, float seconds)
        {
            int steps = Math.Max(1, (int)Math.Ceiling(seconds / SquadBattleSim.FixedStep));
            for (int i = 0; i < steps; i++)
            {
                if (sim.IsOver) break;
                sim.Tick(SquadBattleSim.FixedStep);
            }
        }

        private static List<SquadHeroDef> BuildDefaultExpeditionHeroes()
        {
            var list = new List<SquadHeroDef>();
            foreach (var id in SquadHeroFactory.DefaultPartyIds)
            {
                var h = SquadHeroFactory.BuildFromParty(id, SquadFaction.Expedition, "Kael");
                if (h != null) list.Add(h);
            }
            return list;
        }

        private static void AssertValidPalette(SquadTheaterPalette palette, string context)
        {
            Assert.IsNotNull(palette, $"Paleta nula em {context}.");
            SquadRgbFloat[] channels =
            {
                palette.Ground, palette.GroundAlt, palette.Fog,
                palette.Light, palette.Rock, palette.Crystal
            };
            foreach (var c in channels)
            {
                Assert.IsFalse(float.IsNaN(c.R) || float.IsInfinity(c.R), $"R invalido em {context}");
                Assert.IsFalse(float.IsNaN(c.G) || float.IsInfinity(c.G), $"G invalido em {context}");
                Assert.IsFalse(float.IsNaN(c.B) || float.IsInfinity(c.B), $"B invalido em {context}");
                Assert.GreaterOrEqual(c.R, 0f, $"R < 0 em {context}");
                Assert.LessOrEqual(c.R, 1f, $"R > 1 em {context}");
                Assert.GreaterOrEqual(c.G, 0f, $"G < 0 em {context}");
                Assert.LessOrEqual(c.G, 1f, $"G > 1 em {context}");
                Assert.GreaterOrEqual(c.B, 0f, $"B < 0 em {context}");
                Assert.LessOrEqual(c.B, 1f, $"B > 1 em {context}");
            }
        }

        private static void AssertFinite(float value, string label)
        {
            Assert.IsFalse(float.IsNaN(value) || float.IsInfinity(value), $"{label} nao e finito: {value}");
        }

        private static void AssertSimHasZeroNaN(SquadBattleSim sim, string context)
        {
            foreach (var e in sim.Entities)
            {
                AssertFinite(e.Pos.X, $"{context} entity {e.Id} ({e.DefId}) Pos.X");
                AssertFinite(e.Pos.Z, $"{context} entity {e.Id} ({e.DefId}) Pos.Z");
                AssertFinite(e.Velocity.X, $"{context} entity {e.Id} ({e.DefId}) Vel.X");
                AssertFinite(e.Velocity.Z, $"{context} entity {e.Id} ({e.DefId}) Vel.Z");
                AssertFinite(e.Hp, $"{context} entity {e.Id} ({e.DefId}) Hp");
                AssertFinite(e.MaxHp, $"{context} entity {e.Id} ({e.DefId}) MaxHp");
                AssertFinite(e.Mana, $"{context} entity {e.Id} ({e.DefId}) Mana");
            }
            foreach (var r in sim.Relays)
            {
                AssertFinite(r.Pos.X, $"{context} relay {r.Id} Pos.X");
                AssertFinite(r.Pos.Z, $"{context} relay {r.Id} Pos.Z");
                AssertFinite(r.CaptureProgress01, $"{context} relay {r.Id} CaptureProgress01");
            }
        }

        // ── 1. SquadPlanetTheaterCatalog ─────────────────────────────────────

        [Test]
        public void TheaterCatalog_MapsAll10ConquerablePlanets_ExcludesKharDun_All5Biomes_AndCosmosExtras()
        {
            SquadConquestCatalog.EnsureInitialized();
            var galaxy = new StarGalaxySystem(7742);

            Assert.IsFalse(SquadPlanetTheaterCatalog.IsConquerablePlanetId("planet_khardun"));
            Assert.IsFalse(SquadPlanetTheaterCatalog.IsConquerablePlanetId(""));
            Assert.IsFalse(SquadPlanetTheaterCatalog.IsConquerablePlanetId(null));

            var conquerable = galaxy.Planets
                .Where(p => p != null && SquadPlanetTheaterCatalog.IsConquerablePlanetId(p.PlanetId))
                .ToList();
            Assert.AreEqual(10, conquerable.Count, "Esperados exatamente 10 planetas conquistaveis em StarGalaxySystem (excluindo planet_khardun).");

            var mappedCampaign = SquadPlanetTheaterCatalog.GetAllMappedCampaignTheaters();
            Assert.AreEqual(10, mappedCampaign.Count);

            var layoutsSeen = new HashSet<SquadTheaterLayoutKind>();
            foreach (var planet in conquerable)
            {
                var spec = SquadPlanetTheaterCatalog.GetForPlanet(planet);
                Assert.IsNotNull(spec, planet.PlanetId);
                Assert.AreEqual(planet.PlanetId, spec.PlanetId);
                Assert.IsFalse(string.IsNullOrWhiteSpace(spec.PlanetNamePt), planet.PlanetId);
                AssertValidPalette(spec.Palette, planet.PlanetId);
                Assert.IsNotNull(spec.CreepPool);
                Assert.GreaterOrEqual(spec.CreepPool.Length, 3, $"CreepPool incompleto em {planet.PlanetId}");
                foreach (var cid in spec.CreepPool)
                    Assert.IsNotNull(SquadCatalog.Unit(cid), $"Creep '{cid}' ausente no SquadCatalog ({planet.PlanetId})");
                Assert.IsNotNull(SquadCatalog.Unit(spec.BossCreepId), $"Boss '{spec.BossCreepId}' ausente ({planet.PlanetId})");

                var gens = spec.BuildDefendingGenerals();
                Assert.GreaterOrEqual(gens.Count, 1, $"Nenhum general em {planet.PlanetId}");
                foreach (var gen in gens)
                {
                    Assert.IsNotNull(gen, $"General nulo em {planet.PlanetId}");
                    Assert.IsNotNull(gen.HeroDef, $"HeroDef nulo em {gen.GeneralId}");
                }

                if (spec.IsEndgame || spec.Rarity == PlanetRarity.Legendary)
                    Assert.AreEqual(2, gens.Count, $"Planeta Endgame/Legendary '{planet.PlanetId}' deve ter 2 Generais Arcondes.");

                layoutsSeen.Add(spec.LayoutKind);
            }

            Assert.AreEqual(6, layoutsSeen.Count, "Os 10 planetas conquistaveis devem cobrir todos os 6 layouts de teatro.");

            // Todos os 5 biomas suportados
            var allBiomes = new[]
            {
                PlanetBiome.Temperate,
                PlanetBiome.Oceanic,
                PlanetBiome.Volcanic,
                PlanetBiome.Crystalline,
                PlanetBiome.Arid
            };
            foreach (var biome in allBiomes)
            {
                var fallback = SquadPlanetTheaterCatalog.GetForPlanetId(
                    "unknown_" + biome.ToString().ToLowerInvariant(),
                    fallbackBiome: biome,
                    dangerLevel: 4,
                    rarity: PlanetRarity.Legendary,
                    displayName: "Teste " + biome);
                Assert.IsNotNull(fallback);
                AssertValidPalette(fallback.Palette, biome.ToString());
                Assert.AreEqual(2, fallback.BuildDefendingGenerals().Count, $"Fallback Endgame/Legendary ({biome}) deve ter 2 Generais.");
                Assert.GreaterOrEqual(fallback.CreepPool.Length, 3);
            }

            // Todos os 15 mundos Cosmos Extra
            var extras = SquadPlanetTheaterCatalog.GetAllCosmosExtraTheaters();
            Assert.AreEqual(15, extras.Count, "Esperados 15 mundos Cosmos Extra mapeados.");
            foreach (var ex in extras)
            {
                Assert.IsNotNull(ex);
                Assert.IsTrue(ex.PlanetId.StartsWith("cosmos_planet_", StringComparison.OrdinalIgnoreCase));
                AssertValidPalette(ex.Palette, ex.PlanetId);
                var gens = ex.BuildDefendingGenerals();
                Assert.GreaterOrEqual(gens.Count, 1);
                if (ex.IsEndgame || ex.Rarity == PlanetRarity.Legendary)
                    Assert.AreEqual(2, gens.Count, $"Cosmos Extra Endgame/Legendary '{ex.PlanetId}' deve ter 2 Generais.");
            }
        }

        // ── 2. BuildForPlanet nos 6 Layouts (determinismo + 2 relés + coleta) ─

        [Test]
        public void BuildForPlanet_All6Layouts_Deterministic_TwoWalkableRelays_ValidBases_ZeroNaN_AndGatheringWorks()
        {
            SquadConquestCatalog.EnsureInitialized();
            var representativePlanets = new Dictionary<SquadTheaterLayoutKind, string>
            {
                { SquadTheaterLayoutKind.FendaDeAurora, "planet_terra_verde" },
                { SquadTheaterLayoutKind.ArquipelagoAbissal, "planet_oceania" },
                { SquadTheaterLayoutKind.CaldeiraVulcanica, "planet_ferrum" },
                { SquadTheaterLayoutKind.LabirintoPrismas, "planet_cristal" },
                { SquadTheaterLayoutKind.CanyonDunas, "planet_duna" },
                { SquadTheaterLayoutKind.CidadelaEclipse, "planet_anu_core" }
            };

            Assert.AreEqual(6, Enum.GetValues(typeof(SquadTheaterLayoutKind)).Length);

            foreach (var kv in representativePlanets)
            {
                var spec = SquadPlanetTheaterCatalog.GetForPlanetId(kv.Value);
                Assert.AreEqual(kv.Key, spec.LayoutKind, $"Planeta '{kv.Value}' deveria usar layout {kv.Key}.");

                var heroesA = BuildDefaultExpeditionHeroes();
                var mapA = SquadMapCatalog.LayoutForTheater(spec);
                var simA = new SquadBattleSim(mapA.WidthTiles, mapA.HeightTiles, 2026);
                var idsA = SquadMapCatalog.BuildForPlanet(simA, spec, heroesA);

                Assert.IsTrue(simA.IsPlanetaryConquestMode, $"{kv.Key}: IsPlanetaryConquestMode");
                Assert.AreEqual(kv.Value, simA.TargetPlanetId, $"{kv.Key}: TargetPlanetId");
                Assert.AreEqual(3, idsA.Count, $"{kv.Key}: 3 herois spawnados");

                var expMain = simA.GetMainBase(SquadFaction.Expedition);
                var voidMain = simA.GetMainBase(SquadFaction.Void);
                Assert.IsNotNull(expMain, $"{kv.Key}: Base ANU ausente");
                Assert.IsNotNull(voidMain, $"{kv.Key}: Base Arconde ausente");
                Assert.IsTrue(expMain.IsCompleteBuilding, $"{kv.Key}: Base ANU deve iniciar completa");
                Assert.IsTrue(voidMain.IsCompleteBuilding, $"{kv.Key}: Base Arconde deve iniciar completa");

                Assert.AreEqual(2, simA.Relays.Count, $"{kv.Key}: deve possuir exatamente 2 Reles Taticos neutros");
                foreach (var relay in simA.Relays)
                {
                    Assert.AreEqual(SquadFaction.Neutral, relay.Owner, $"{kv.Key}: rele deve iniciar neutro");
                    Assert.AreEqual(0f, relay.CaptureProgress01, 1e-4f);
                    Assert.IsTrue(simA.Grid.IsWalkableWorld(relay.Pos), $"{kv.Key}: rele '{relay.NamePt}' deve estar em tile caminhavel ({relay.Pos.X}, {relay.Pos.Z})");
                }

                int initMin = simA.Player(SquadFaction.Expedition).Minerals;
                int initMet = simA.Player(SquadFaction.Expedition).Metals;
                int initOrg = simA.Player(SquadFaction.Expedition).Organic;

                AssertSimHasZeroNaN(simA, kv.Key + " t=0");
                Run(simA, 22f);
                AssertSimHasZeroNaN(simA, kv.Key + " t=22");

                var pA = simA.Player(SquadFaction.Expedition);
                int totalGathered = pA.MineralsGathered + pA.MetalsGathered + pA.OrganicGathered;
                Assert.Greater(totalGathered, 0, $"{kv.Key}: trabalhadores devem coletar recursos em 22s");
                Assert.GreaterOrEqual(pA.Minerals, initMin, $"{kv.Key}: minerais aumentaram");
                Assert.GreaterOrEqual(pA.Metals, initMet, $"{kv.Key}: metais aumentaram");
                Assert.GreaterOrEqual(pA.Organic, initOrg, $"{kv.Key}: organicos aumentaram");

                // Determinismo: segunda execucao com mesmo seed produz estado identico
                var heroesB = BuildDefaultExpeditionHeroes();
                var mapB = SquadMapCatalog.LayoutForTheater(spec);
                var simB = new SquadBattleSim(mapB.WidthTiles, mapB.HeightTiles, 2026);
                SquadMapCatalog.BuildForPlanet(simB, spec, heroesB);
                Run(simB, 22f);

                var pB = simB.Player(SquadFaction.Expedition);
                Assert.AreEqual(pA.Minerals, pB.Minerals, $"{kv.Key}: determinismo Minerais");
                Assert.AreEqual(pA.Metals, pB.Metals, $"{kv.Key}: determinismo Metais");
                Assert.AreEqual(pA.Organic, pB.Organic, $"{kv.Key}: determinismo Organicos");
                Assert.AreEqual(simA.Entities.Count, simB.Entities.Count, $"{kv.Key}: determinismo Entities.Count");
            }
        }

        // ── 3. Captura de Relé Tático (+25% renda / -30% CD Orbital 60s -> 42s) ─

        [Test]
        public void TacticalRelays_CaptureProgression_WorkerIgnored_Contested_PassiveBonus_AndDualOrbitalCooldown()
        {
            SquadConquestCatalog.EnsureInitialized();
            var sim = new SquadBattleSim(64, 64, 77);
            sim.FogEnabled = false;
            sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(16f, 16f), true);
            sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(110f, 110f), true);

            var relayA = sim.AddControlRelay("Rele Alfa", new Vec2(45f, 45f), 8.5f);
            var relayB = sim.AddControlRelay("Rele Beta", new Vec2(75f, 45f), 8.5f);

            Assert.AreEqual(1.0f, sim.GetPassiveIncomeBonusMultiplier(SquadFaction.Expedition), 1e-4f);
            Assert.AreEqual(60f, sim.GetOrbitalStrikeCooldownForFaction(SquadFaction.Expedition), 1e-4f);

            // Trabalhadores nao capturam rele
            var worker = sim.SpawnUnit(SquadCatalog.ExpWorker, SquadFaction.Expedition, relayA.Pos);
            Run(sim, 3f);
            Assert.AreEqual(SquadFaction.Neutral, relayA.Owner);
            Assert.AreEqual(0f, relayA.CaptureProgress01, 1e-4f);
            Assert.IsNotNull(worker);

            // Unidade de combate progride captura 0..100%
            sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, relayA.Pos);
            Run(sim, 2.0f);
            Assert.Greater(relayA.CaptureProgress01, 0.25f);
            Assert.Less(relayA.CaptureProgress01, 1.0f);
            Assert.AreEqual(SquadFaction.Neutral, relayA.Owner);

            // Inimigo entrando na area disputa e pausa a captura
            var enemy = sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, relayA.Pos + new Vec2(4f, 0f));
            float frozenProgress = relayA.CaptureProgress01;
            sim.Tick(SquadBattleSim.FixedStep);
            Assert.IsTrue(relayA.Contested, "Rele com tropas de ambos os lados deve ficar em disputa.");
            Assert.AreEqual(frozenProgress, relayA.CaptureProgress01, 1e-4f);

            // Remover inimigo e concluir captura de Rele A
            sim.DealDamage(null, enemy, 99999);
            sim.Player(SquadFaction.Expedition).Minerals = 0;
            sim.Player(SquadFaction.Expedition).Metals = 0;
            Run(sim, 6.0f);

            Assert.AreEqual(SquadFaction.Expedition, relayA.Owner);
            Assert.AreEqual(1f, relayA.CaptureProgress01, 1e-4f);
            Assert.AreEqual(1, sim.CountRelaysOwnedBy(SquadFaction.Expedition));
            Assert.AreEqual(1, sim.RelaysCapturedCount[(int)SquadFaction.Expedition]);
            Assert.IsTrue(sim.TacticalEvents.Any(ev => ev.Type == SquadTacticalEventType.RelayCaptured && ev.RelayId == relayA.Id));

            // Com 1 rele: +25% geracao passiva; CD Orbital ainda 60s
            Assert.AreEqual(1.25f, sim.GetPassiveIncomeBonusMultiplier(SquadFaction.Expedition), 1e-4f);
            Assert.AreEqual(60f, sim.GetOrbitalStrikeCooldownForFaction(SquadFaction.Expedition), 1e-4f);
            Assert.Greater(sim.Player(SquadFaction.Expedition).Minerals, 0, "1 rele deve gerar minerais passivamente.");
            Assert.Greater(sim.Player(SquadFaction.Expedition).Metals, 0, "1 rele deve gerar metais passivamente.");

            // Capturar 2o rele -> -30% cooldown Orbital (60s -> 42s)
            sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, relayB.Pos);
            Run(sim, 6.0f);
            Assert.AreEqual(SquadFaction.Expedition, relayB.Owner);
            Assert.AreEqual(2, sim.CountRelaysOwnedBy(SquadFaction.Expedition));
            Assert.AreEqual(42f, sim.GetOrbitalStrikeCooldownForFaction(SquadFaction.Expedition), 1e-3f);
            Assert.IsTrue(sim.TryCallOrbitalStrike(SquadFaction.Expedition, new Vec2(90f, 90f)));
            Assert.AreEqual(42f, sim.GetOrbitalStrikeCooldownRemaining(SquadFaction.Expedition), 0.1f);
        }

        // ── 4. TryCallOrbitalStrike (telegraph 1.8s, dano AoE, cooldown) ─────

        [Test]
        public void OrbitalStrike_Telegraph1_8s_AppliesAoEDamageOnlyToEnemies_AndBlocksByCooldown()
        {
            SquadConquestCatalog.EnsureInitialized();
            var sim = new SquadBattleSim(64, 64, 99);
            sim.FogEnabled = false;
            sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(16f, 16f), true);
            sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(110f, 110f), true);

            var targetPos = new Vec2(60f, 60f);
            var allyNear = sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, targetPos + new Vec2(1f, 0f));
            var enemyCenter = sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, targetPos);
            var enemyFar = sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, targetPos + new Vec2(28f, 0f));
            // Isola o teste de fogo amigo: impede ataque corpo a corpo mutuo durante os 1.8s de telegraph
            allyNear.StunTimer = 5f;
            enemyCenter.StunTimer = 5f;
            float allyHpBefore = allyNear.Hp;
            float farHpBefore = enemyFar.Hp;

            Assert.IsTrue(sim.CanCallOrbitalStrike(SquadFaction.Expedition));
            Assert.IsTrue(sim.TryCallOrbitalStrike(SquadFaction.Expedition, targetPos, out string okReason));
            Assert.IsFalse(string.IsNullOrWhiteSpace(okReason));
            Assert.AreEqual(1, sim.PendingOrbitalStrikes.Count);
            Assert.AreEqual(1.8f, sim.PendingOrbitalStrikes[0].TimeRemaining, 1e-4f);
            Assert.IsTrue(sim.TacticalEvents.Any(ev => ev.Type == SquadTacticalEventType.OrbitalStrikeTelegraph));

            // Bloqueado imediatamente por cooldown
            Assert.IsFalse(sim.CanCallOrbitalStrike(SquadFaction.Expedition));
            Assert.IsFalse(sim.TryCallOrbitalStrike(SquadFaction.Expedition, targetPos, out string cdReason));
            StringAssert.Contains("recarga", cdReason);
            Assert.AreEqual(60f, sim.GetOrbitalStrikeCooldownRemaining(SquadFaction.Expedition), 0.1f);

            // Antes de 1.8s, dano ainda nao aplicado
            Run(sim, 1.2f);
            Assert.AreEqual(1, sim.PendingOrbitalStrikes.Count);
            Assert.IsTrue(enemyCenter.Alive);

            // Apos completar 1.8s, impacto AoE ocorre
            Run(sim, 0.8f);
            Assert.AreEqual(0, sim.PendingOrbitalStrikes.Count);
            Assert.IsTrue(sim.TacticalEvents.Any(ev => ev.Type == SquadTacticalEventType.OrbitalStrikeImpact));
            Assert.IsFalse(enemyCenter.Alive, "Inimigo no centro do Ataque Orbital (480 dano) deve ser abatido.");
            Assert.AreEqual(allyHpBefore, allyNear.Hp, 1e-2f, "Ataque Orbital nao deve causar fogo amigo em aliados.");
            Assert.AreEqual(farHpBefore, enemyFar.Hp, 1e-2f, "Inimigo fora do raio nao deve sofrer dano.");
            Assert.GreaterOrEqual(sim.Player(SquadFaction.Expedition).Kills, 1, "Abate orbital deve creditar kill para a faccao.");
        }

        // ── 5. SquadBiomeHazard & BuildMatchReport() ─────────────────────────

        [Test]
        public void BiomeHazard_TelegraphsAndStrikes_AllHazardTypes_AndMatchReportCapturesStats()
        {
            SquadConquestCatalog.EnsureInitialized();
            var kinds = new[]
            {
                SquadBiomeHazardKind.MagmaPulse,
                SquadBiomeHazardKind.IonicTide,
                SquadBiomeHazardKind.SporeStorm,
                SquadBiomeHazardKind.AetherFissure,
                SquadBiomeHazardKind.CryoStorm
            };

            var talassa = SquadPlanetTheaterCatalog.GetForPlanetId("cosmos_planet_18");
            Assert.IsNotNull(talassa);
            Assert.AreEqual(SquadBiomeHazardKind.CryoStorm, talassa.HazardKind,
                "cosmos_planet_18 (Talassa Gelada) deve usar SquadBiomeHazardKind.CryoStorm.");

            foreach (var kind in kinds)
            {
                var sim = new SquadBattleSim(64, 64, 55);
                sim.FogEnabled = false;
                sim.IsPlanetaryConquestMode = true;
                sim.ActiveHazardKind = kind;
                sim.ActiveHazardIntervalSeconds = 10f;
                sim.ActiveHazardRadius = 90f; // garante atingir unidade de teste independente da posicao aleatoria
                sim.ActiveHazardDamage = 80;
                sim.BiomeHazardTimer = 0.25f;

                var unit = sim.SpawnUnit(SquadCatalog.ExpRanged, SquadFaction.Expedition, new Vec2(64f, 64f));
                unit.MaxMana = 100f;
                unit.Mana = 100f;
                float hpBefore = unit.Hp;
                float mpBefore = unit.Mana;

                Run(sim, 0.4f);
                Assert.IsTrue(sim.BiomeHazardTelegraphActive, $"{kind}: telegraph deveria ativar");
                Assert.IsTrue(sim.TacticalEvents.Any(ev => ev.Type == SquadTacticalEventType.BiomeHazardTelegraph && ev.HazardKind == kind));

                Run(sim, 2.2f);
                Assert.IsFalse(sim.BiomeHazardTelegraphActive, $"{kind}: telegraph deveria encerrar apos impacto");
                Assert.IsTrue(sim.TacticalEvents.Any(ev => ev.Type == SquadTacticalEventType.BiomeHazardStrike && ev.HazardKind == kind));
                Assert.Less(unit.Hp, hpBefore, $"{kind}: deve causar dano em unidades no raio");

                if (kind == SquadBiomeHazardKind.IonicTide || kind == SquadBiomeHazardKind.AetherFissure)
                    Assert.Greater(unit.StunTimer, 0f, $"{kind}: deve aplicar atordoamento");
                if (kind == SquadBiomeHazardKind.SporeStorm)
                    Assert.Less(unit.Mana, mpBefore, $"{kind}: deve drenar mana");
                if (kind == SquadBiomeHazardKind.CryoStorm)
                {
                    Assert.Greater(unit.SlowTimer, 0f, $"{kind}: deve aplicar lentidao");
                    Assert.Greater(unit.SlowFactor, 0f, $"{kind}: deve definir fator de lentidao");
                }
            }

            // BuildMatchReport()
            var spec = SquadPlanetTheaterCatalog.GetForPlanetId("planet_anu_core");
            var map = SquadMapCatalog.LayoutForTheater(spec);
            var reportSim = new SquadBattleSim(map.WidthTiles, map.HeightTiles, 303);
            SquadMapCatalog.BuildForPlanet(reportSim, spec, BuildDefaultExpeditionHeroes());

            reportSim.TroopsTrained[(int)SquadFaction.Expedition] = 7;
            reportSim.CreepsKilled[(int)SquadFaction.Expedition] = 4;
            reportSim.GeneralsDefeated[(int)SquadFaction.Expedition] = 2;
            reportSim.RelaysCapturedCount[(int)SquadFaction.Expedition] = 2;
            reportSim.Player(SquadFaction.Expedition).Kills = 9;
            reportSim.Player(SquadFaction.Expedition).Losses = 3;
            Run(reportSim, 5f);
            reportSim.Surrender(SquadFaction.Void);

            var report = reportSim.BuildMatchReport(SquadFaction.Expedition);
            Assert.IsNotNull(report);
            Assert.AreEqual("planet_anu_core", report.PlanetId);
            Assert.AreEqual(spec.PlanetNamePt, report.PlanetNamePt);
            Assert.AreEqual(7, report.TroopsTrained);
            Assert.AreEqual(4, report.CreepsKilled);
            Assert.AreEqual(2, report.GeneralsDefeated);
            Assert.AreEqual(2, report.RelaysCaptured);
            Assert.AreEqual(9, report.Kills);
            Assert.AreEqual(3, report.Losses);
            Assert.Greater(report.DurationSeconds, 4.5f);
            Assert.Greater(report.RewardSovereigns, 0);
            Assert.Greater(report.RewardMetals, 0);
            Assert.Greater(report.RewardMinerals, 0);
            Assert.Greater(report.RewardOrganic, 0);
            Assert.Greater(report.RewardCrystalDust, 0);
        }

        // ── 6. PlanetConquestManager: Cerco, Bônus Galácticos e Null-Safety ───

        [Test]
        public void PlanetConquestManager_SiegeRules_GalacticBonuses_AndLegacyNullSafety()
        {
            var galaxy = new StarGalaxySystem(7742);
            var terra = galaxy.GetPlanet("planet_terra_verde");
            var oceania = galaxy.GetPlanet("planet_oceania");
            var ferrum = galaxy.GetPlanet("planet_ferrum");
            var cristal = galaxy.GetPlanet("planet_cristal");
            var vulcan = galaxy.GetPlanet("planet_vulcan");
            var duna = galaxy.GetPlanet("planet_duna");
            var vyr = galaxy.GetPlanet("planet_vyr");
            var fenda = galaxy.GetPlanet("planet_fenda");

            var mgr = new PlanetConquestManager();
            // Simula save legado v1-v8 onde ActiveSieges veio null da desserializacao
            mgr.ActiveSieges = null;
            Assert.IsNull(mgr.GetActiveSiege(terra.PlanetId));
            Assert.IsFalse(mgr.IsPlanetUnderSiege(terra.PlanetId));
            mgr.EnsureInitializedForGalaxy(galaxy);
            Assert.IsNotNull(mgr.ActiveSieges);

            // Conquistar Terra Nova (Nv. 1)
            Assert.IsTrue(mgr.MarkOrbitalPhaseCleared(terra.PlanetId, galaxy, out _));
            Assert.IsTrue(mgr.MarkGroundConquestBattleWon(terra, out _));
            Assert.IsTrue(mgr.CompleteMothershipLanding(terra, 10, 10, out _, out _));
            Assert.IsTrue(mgr.IsPlanetConquered(terra.PlanetId));

            // Colonia Nv. 1 NAO sofre cerco
            Assert.IsFalse(mgr.TriggerOrCheckColonySiege(terra.PlanetId, galaxy, out var lv1Alert));
            Assert.IsNull(lv1Alert);

            // Ciclo normal (100% tributo) em Nv. 2
            var terraRec = mgr.GetRecord(terra.PlanetId);
            terraRec.ColonyLevel = 2;
            mgr.TickColonyProduction(PlanetConquestManager.ProductionCycleSeconds, galaxy);
            int fullSov = terraRec.AccumulatedSovereigns;
            Assert.Greater(fullSov, 0);
            terraRec.AccumulatedSovereigns = 0;

            // Com ActiveSieges = null novamente, TriggerOrCheckColonySiege deve ser null-safe e disparar cerco em Nv. 2+
            mgr.ActiveSieges = null;
            Assert.IsTrue(mgr.TriggerOrCheckColonySiege(terra.PlanetId, galaxy, out var siegeAlert));
            Assert.IsNotNull(siegeAlert);
            Assert.IsTrue(siegeAlert.Active);
            Assert.AreEqual(PlanetConquestManager.SiegeTributeMultiplier, siegeAlert.TributePenaltyFactor, 1e-4f);
            Assert.IsTrue(mgr.IsPlanetUnderSiege(terra.PlanetId));
            Assert.IsTrue(mgr.IsPlanetConquered(terra.PlanetId), "Colonia sob cerco NUNCA e apagada.");

            // Tributo cai pela metade (-50%) enquanto cercada
            mgr.TickColonyProduction(PlanetConquestManager.ProductionCycleSeconds, galaxy);
            int siegeSov = terraRec.AccumulatedSovereigns;
            Assert.AreEqual((int)Math.Round(fullSov * 0.5f), siegeSov, 1, "Tributo sob cerco deve ser ~50% do normal.");
            Assert.IsTrue(mgr.IsPlanetConquered(terra.PlanetId));

            // ResolveColonySiegeVictory recompensa e restaura tributo integral
            Assert.IsTrue(mgr.ResolveColonySiegeVictory(terra.PlanetId, out var siegeReward, out _));
            Assert.IsNotNull(siegeReward);
            Assert.Greater(siegeReward.Sovereigns, 0);
            Assert.Greater(siegeReward.CrystalDust, 0);
            Assert.Greater(siegeReward.Metals, 0);
            Assert.Greater(siegeReward.Minerals, 0);
            Assert.Greater(siegeReward.Organic, 0);
            Assert.IsFalse(mgr.IsPlanetUnderSiege(terra.PlanetId));
            Assert.IsTrue(mgr.IsPlanetConquered(terra.PlanetId));

            terraRec.AccumulatedSovereigns = 0;
            mgr.TickColonyProduction(PlanetConquestManager.ProductionCycleSeconds, galaxy);
            Assert.AreEqual(fullSov, terraRec.AccumulatedSovereigns, "Apos repelir cerco, tributo integral deve voltar a 100%.");

            // Bônus Galácticos: +4%/colônia, warp fuel -5%/colônia (cap -25%), +2 supply/colônia
            var b1 = mgr.GetGalacticConquestBonuses();
            Assert.AreEqual(1, b1.ConqueredColonyCount);
            Assert.AreEqual(4f, b1.PassiveProductionBonusPct, 1e-3f);
            Assert.AreEqual(5f, b1.WarpFuelDiscountPct, 1e-3f);
            Assert.AreEqual(2, b1.InitialRtsSupplyBonus);

            PlanetNode[] more = { oceania, ferrum, cristal, vulcan, duna, vyr, fenda };
            foreach (var p in more)
            {
                Assert.IsTrue(mgr.MarkOrbitalPhaseCleared(p.PlanetId, galaxy, out _));
                Assert.IsTrue(mgr.MarkGroundConquestBattleWon(p, out _));
                Assert.IsTrue(mgr.CompleteMothershipLanding(p, 8, 8, out _, out _));
            }
            var b8 = mgr.GetGalacticConquestBonuses();
            Assert.AreEqual(8, b8.ConqueredColonyCount);
            Assert.AreEqual(32f, b8.PassiveProductionBonusPct, 1e-3f, "8 colonias * +4% = +32% producao passiva.");
            Assert.AreEqual(1.32f, b8.PassiveProductionMultiplier, 1e-3f);
            Assert.AreEqual(25f, b8.WarpFuelDiscountPct, 1e-3f, "Desconto de warp fuel deve travar em cap -25%.");
            Assert.AreEqual(0.75f, b8.WarpFuelCostMultiplier, 1e-3f);
            Assert.AreEqual(16, b8.InitialRtsSupplyBonus, "8 colonias * +2 = +16 suprimento inicial RTS.");

            // Null-safety final em ResolveColonySiegeVictory com ActiveSieges == null
            mgr.ActiveSieges = null;
            Assert.IsFalse(mgr.ResolveColonySiegeVictory(terra.PlanetId, out _, out _));
        }

        // ── 7. Compatibilidade preservada de BuildAuroraRift ─────────────────

        [Test]
        public void BuildAuroraRift_PreservesClassicSkirmishCompatibility()
        {
            var layout = SquadMapCatalog.AuroraRiftLayout();
            Assert.AreEqual(SquadMapCatalog.AuroraRiftId, layout.Id);
            Assert.AreEqual(84, layout.WidthTiles);
            Assert.AreEqual(84, layout.HeightTiles);

            var sim = new SquadBattleSim(layout.WidthTiles, layout.HeightTiles, 1337);
            var heroes = BuildDefaultExpeditionHeroes();
            var voidHero = SquadHeroFactory.BuildVoidChampion();
            var heroIds = SquadMapCatalog.BuildAuroraRift(sim, layout, heroes, voidHero);

            Assert.IsFalse(sim.IsPlanetaryConquestMode);
            Assert.AreEqual(3, heroIds.Count);
            Assert.IsNotNull(sim.GetMainBase(SquadFaction.Expedition));
            Assert.IsNotNull(sim.GetMainBase(SquadFaction.Void));
            Assert.AreEqual(0, sim.Relays.Count, "Fenda de Aurora classica nao adiciona reles de Conquista Planetaria.");
            Assert.IsTrue(sim.Camps.Any(c => c.NamePt.Contains("Drag")));

            Run(sim, 10f);
            AssertSimHasZeroNaN(sim, "BuildAuroraRift");
            Assert.Greater(sim.Player(SquadFaction.Expedition).MineralsGathered, 0);
        }
    }
}
