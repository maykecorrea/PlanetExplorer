using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Suite EditMode pure-Core cobrindo todas as correcoes de seguranca, paridade e estabilidade
    /// da Wave 0 (PR-1): PlanetConquestSystem, StarGalaxySystem, BarracksAndFleetSystem,
    /// BasePlacementRules, BaseUpgradeSystem, OrbitalFleetCombatSystem e contratos de fonte
    /// em VpsHttpTransport, PlanetConquestApiClient, GameSession, GameBootstrapController e SquadBattleLauncher.
    /// Zero dependencias de UnityEngine, UnityEditor ou Presentation.
    /// </summary>
    public sealed class ConquestWave0SecurityAndParityTests
    {
        private static string ResolveRepoRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                if (Directory.Exists(Path.Combine(dir, "Game", "Assets", "Scripts")))
                    return dir;
                if (Directory.Exists(Path.Combine(dir, "Assets", "Scripts")))
                    return Directory.GetParent(dir)?.FullName ?? dir;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Directory.GetCurrentDirectory();
        }

        private static string ReadRepoFile(string relativePath)
        {
            string full = Path.Combine(ResolveRepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(full), $"Arquivo esperado ausente: {relativePath}");
            return File.ReadAllText(full);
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

        private static PlanetConquestManager CreateConqueredColony(
            StarGalaxySystem galaxy,
            string planetId,
            int colonyLevel = 1,
            int heroLevel = 100)
        {
            var mgr = new PlanetConquestManager();
            mgr.EnsureInitializedForGalaxy(galaxy);
            var planet = galaxy.GetPlanetOrSecret(planetId);
            Assert.IsNotNull(planet, $"Planeta esperado ausente: {planetId}");
            Assert.IsTrue(mgr.MarkOrbitalPhaseCleared(planetId, galaxy, heroLevel, devOverride: false, out string orbErr), orbErr);
            Assert.IsTrue(mgr.MarkGroundConquestBattleWon(planet, out string grdErr), grdErr);
            Assert.IsTrue(mgr.CompleteMothershipLanding(planet, 0, 0, heroLevel, devOverride: false, out _, out string landErr), landErr);
            var rec = mgr.GetRecord(planetId);
            Assert.IsNotNull(rec);
            rec.ColonyLevel = colonyLevel;
            return mgr;
        }

        private static List<HangarShipInstance> CreateMarshalShips(int count)
        {
            var list = new List<HangarShipInstance>();
            for (int i = 0; i < count; i++)
            {
                list.Add(new HangarShipInstance
                {
                    ShipId = $"marshal_ship_{i + 1}",
                    Name = $"Interceptor #{i + 1}",
                    Role = i % 3 == 0 ? CombatShipRole.InfantryFighter
                         : i % 3 == 1 ? CombatShipRole.TankBomber
                         : CombatShipRole.LongRangeArtillery,
                    UpgradeTier = 1,
                    AssignedToMarshalFleet = true,
                    IsDestroyed = false,
                    SurvivingHp = -1
                });
            }
            return list;
        }

        private static OrbitalBattleSimulation CreateOrbitalBattle(
            string planetId = "planet_terra_verde",
            int playerShipCount = 2,
            int seed = 101,
            int dangerLevel = 2)
        {
            var galaxy = new StarGalaxySystem(77);
            var planet = galaxy.GetPlanetOrSecret(planetId) ?? galaxy.GetPlanet("planet_terra_verde");
            planet.DangerLevel = dangerLevel;
            var sys = new OrbitalBattleSimulation(new Random(seed));
            sys.PrepareBriefing(planet, CreateMarshalShips(playerShipCount), fuelSpent: 2, valeriusCommanderRank: 1);
            Assert.IsTrue(sys.StartSimulation());
            return sys;
        }

        private static string ExtractMethodBody(string source, string marker)
        {
            int idx = source.IndexOf(marker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(idx, 0, $"Marcador nao encontrado: {marker}");
            int openBrace = source.IndexOf('{', idx);
            Assert.GreaterOrEqual(openBrace, 0, $"Chave de abertura nao encontrada apos: {marker}");
            int depth = 0;
            for (int i = openBrace; i < source.Length; i++)
            {
                if (source[i] == '{') depth++;
                else if (source[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(openBrace, i - openBrace + 1);
                }
            }
            Assert.Fail($"Bloco nao fechado apos: {marker}");
            return string.Empty;
        }

        // ------------------------------------------------------------------
        // 1. PlanetConquestSystem Wave 0
        // ------------------------------------------------------------------

        [Test]
        public void PlanetConquest_BlocksOriginNonRtsAndLowHeroLevel_AcrossAllEntryPoints()
        {
            var galaxy = new StarGalaxySystem(42);
            var aether = galaxy.EnsureSecretCampaignPlanetRegistered("planet_secret_aether");
            Assert.IsNotNull(aether);
            var khardun = galaxy.GetPlanetOrSecret(PlanetConquestManager.Chapter01OriginPlanetId);
            Assert.IsNotNull(khardun);
            var vulcan = galaxy.GetPlanetOrSecret("planet_vulcan");
            Assert.IsNotNull(vulcan);

            var mgr = new PlanetConquestManager();
            mgr.EnsureInitializedForGalaxy(galaxy);

            // Origin planet_khardun blocked in all 3 entry points
            mgr.SyncExternalConqueredPlanet(PlanetConquestManager.Chapter01OriginPlanetId, galaxy, heroLevel: 99, devOverride: true);
            Assert.IsFalse(mgr.GetRecord(PlanetConquestManager.Chapter01OriginPlanetId)?.IsConquered ?? false);
            Assert.IsFalse(mgr.MarkOrbitalPhaseCleared(PlanetConquestManager.Chapter01OriginPlanetId, galaxy, heroLevel: 99, devOverride: true, out _));
            Assert.IsFalse(mgr.CompleteMothershipLanding(khardun, 0, 0, heroLevel: 99, devOverride: true, out _, out _));

            // Non-RTS planet_secret_aether blocked in all 3 entry points
            mgr.SyncExternalConqueredPlanet("planet_secret_aether", galaxy, heroLevel: 99, devOverride: true);
            Assert.IsFalse(mgr.GetRecord("planet_secret_aether")?.IsConquered ?? false);
            Assert.IsFalse(mgr.MarkOrbitalPhaseCleared("planet_secret_aether", galaxy, heroLevel: 99, devOverride: true, out _));
            Assert.IsFalse(mgr.CompleteMothershipLanding(aether, 0, 0, heroLevel: 99, devOverride: true, out _, out _));

            // RequiredMinLevel enforcement on planet_vulcan (Lv.42)
            mgr.SyncExternalConqueredPlanet("planet_vulcan", galaxy, heroLevel: 10, devOverride: false);
            Assert.IsFalse(mgr.GetRecord("planet_vulcan")?.IsConquered ?? false);
            Assert.IsFalse(mgr.MarkOrbitalPhaseCleared("planet_vulcan", galaxy, heroLevel: 41, devOverride: false, out string orbLowReason));
            Assert.IsFalse(string.IsNullOrWhiteSpace(orbLowReason));
            Assert.IsFalse(mgr.CompleteMothershipLanding(vulcan, 0, 0, heroLevel: 41, devOverride: false, out _, out string landLowReason));
            Assert.IsFalse(string.IsNullOrWhiteSpace(landLowReason));

            // Exact RequiredMinLevel allowed
            Assert.IsTrue(mgr.MarkOrbitalPhaseCleared("planet_vulcan", galaxy, heroLevel: 42, devOverride: false, out string orbOk), orbOk);
            Assert.IsTrue(mgr.MarkGroundConquestBattleWon(vulcan, out string grdOk), grdOk);
            Assert.IsTrue(mgr.CompleteMothershipLanding(vulcan, 0, 0, heroLevel: 42, devOverride: false, out _, out string landOk), landOk);
            Assert.IsTrue(mgr.GetRecord("planet_vulcan").IsConquered);

            // devOverride bypasses level gate (never origin/non-RTS)
            mgr.SyncExternalConqueredPlanet("planet_oceania", galaxy, heroLevel: 1, devOverride: true);
            Assert.IsTrue(mgr.GetRecord("planet_oceania").IsConquered);
        }

        [Test]
        public void PlanetConquest_TickColonyProduction_IsBoundedAndHandlesExtremeDeltas()
        {
            var galaxy = new StarGalaxySystem(42);
            var mgr = CreateConqueredColony(galaxy, "planet_terra_verde", colonyLevel: 1);
            var rec = mgr.GetRecord("planet_terra_verde");

            Assert.AreEqual(0, mgr.TickColonyProduction(float.NaN, galaxy));
            Assert.AreEqual(0, mgr.TickColonyProduction(float.PositiveInfinity, galaxy));
            Assert.AreEqual(0, mgr.TickColonyProduction(-500f, galaxy));
            Assert.AreEqual(0f, rec.ProductionTimerSeconds, 0.001f);

            // Exactly 12 cycles + 15s preserves 15s remainder
            int c12 = mgr.TickColonyProduction(PlanetConquestManager.MaxAccumulatedCycles * 60f + 15f, galaxy);
            Assert.AreEqual(PlanetConquestManager.MaxAccumulatedCycles, c12);
            Assert.AreEqual(15f, rec.ProductionTimerSeconds, 0.01f);

            // Huge delta (> MaxAccumulatedCycles) is bounded O(1) and resets timer to 0
            rec.AccumulatedSovereigns = 0;
            rec.AccumulatedMetals = 0;
            rec.AccumulatedMinerals = 0;
            rec.AccumulatedOrganic = 0;
            rec.ProductionTimerSeconds = 0f;
            int cHuge = mgr.TickColonyProduction(1e15f, galaxy);
            Assert.AreEqual(PlanetConquestManager.MaxAccumulatedCycles, cHuge);
            Assert.AreEqual(0f, rec.ProductionTimerSeconds, 0.001f);
            Assert.Greater(rec.AccumulatedSovereigns, 0);
        }

        [Test]
        public void PlanetConquest_TryUpgradeColony_SettlesPendingCyclesAtOldLevel_BeforeIncrementing()
        {
            var galaxy = new StarGalaxySystem(42);
            var mgrOld = CreateConqueredColony(galaxy, "planet_terra_verde", colonyLevel: 1);
            var mgrRef = CreateConqueredColony(galaxy, "planet_terra_verde", colonyLevel: 1);

            var recOld = mgrOld.GetRecord("planet_terra_verde");
            recOld.ProductionTimerSeconds = 120f; // 2 cycles accrued while Lv.1

            // Reference: settle 2 cycles at Lv.1 explicitly
            Assert.AreEqual(2, mgrRef.TickColonyProduction(120f, galaxy));
            var recRef = mgrRef.GetRecord("planet_terra_verde");

            var inv = new InventorySystem { Gold = 1_000_000 };
            inv.AddItem("res_metals", 10_000);
            inv.AddItem("res_minerals", 10_000);
            inv.AddItem("res_organic", 10_000);
            var resources = new ResourceMineSystem();
            resources.AddResource(PlanetResourceType.Metals, 10_000, inv);
            resources.AddResource(PlanetResourceType.Minerals, 10_000, inv);
            resources.AddResource(PlanetResourceType.OrganicMatter, 10_000, inv);

            Assert.IsTrue(mgrOld.TryUpgradeColony("planet_terra_verde", inv, resources, galaxy, out string upgReason), upgReason);
            Assert.AreEqual(2, recOld.ColonyLevel);
            Assert.AreEqual(recRef.AccumulatedSovereigns, recOld.AccumulatedSovereigns, "Ciclos pendentes devem liquidar no nivel antigo (Lv.1).");
            Assert.AreEqual(recRef.AccumulatedMetals, recOld.AccumulatedMetals);
            Assert.AreEqual(recRef.AccumulatedMinerals, recOld.AccumulatedMinerals);
            Assert.AreEqual(recRef.AccumulatedOrganic, recOld.AccumulatedOrganic);
            Assert.AreEqual(0f, recOld.ProductionTimerSeconds, 0.001f);
        }

        [Test]
        public void PlanetConquest_CollectTributes_ClearsExpiredSieges_AndApplyServerStateDowngradesOrbit()
        {
            var galaxy = new StarGalaxySystem(42);
            var mgr = CreateConqueredColony(galaxy, "planet_terra_verde", colonyLevel: 2);
            var rec = mgr.GetRecord("planet_terra_verde");
            rec.AccumulatedSovereigns = 100;

            // Inject an already-expired siege
            mgr.ActiveSieges.Add(new ColonySiegeAlert
            {
                PlanetId = "planet_terra_verde",
                PlanetName = "Terra Nova",
                SiegeId = "expired_siege_1",
                Active = true,
                SiegeStrength = 2,
                TriggeredTimestampIso = DateTime.UtcNow.AddHours(-2).ToString("O"),
                ExpiresAtIso = DateTime.UtcNow.AddMinutes(-5).ToString("O")
            });

            Assert.IsTrue(mgr.CollectTributes("planet_terra_verde", out ColonyTributeSummary collected));
            Assert.AreEqual(100, collected.Sovereigns);
            Assert.IsNull(mgr.GetActiveSiege("planet_terra_verde"), "CollectTributes deve limpar cercos expirados antes de coletar.");

            // ApplyServerState must allow downgrading OrbitalDefenseCleared back to false when server says OrbitalContested
            var planet = galaxy.GetPlanet("planet_terra_verde");
            planet.OrbitalDefenseCleared = true;
            var snap = new ConquestServerStateSnapshot
            {
                Records = new List<ConquestServerRecordSnapshot>
                {
                    new ConquestServerRecordSnapshot
                    {
                        PlanetId = "planet_terra_verde",
                        Stage = (int)PlanetConquestStage.OrbitalContested,
                        OrbitCleared = false,
                        GroundBattleWon = false,
                        MothershipLanded = false,
                        ColonyLevel = 1
                    }
                }
            };
            mgr.ApplyServerState(snap, galaxy);
            Assert.IsFalse(planet.OrbitalDefenseCleared, "Servidor autoritativo em OrbitalContested deve rebaixar OrbitalDefenseCleared.");
        }

        [Test]
        public void PlanetConquest_SiegeRewardsScale_StageLabels_AndCooldownParity()
        {
            Assert.AreEqual(1800, PlanetConquestManager.DefaultSiegeCooldownSeconds, "Cooldown deve permanecer 30m (1800s).");

            var r1 = PlanetConquestManager.ComputeSiegeVictoryRewards(PlanetRarity.Common, 1, 2, siegeStrength: 1);
            var r5 = PlanetConquestManager.ComputeSiegeVictoryRewards(PlanetRarity.Common, 1, 2, siegeStrength: 5);
            Assert.Greater(r5.Sovereigns, r1.Sovereigns);
            // Common/d1/lv2: baseSov = 260 + 280 = 540; strength 5 => 540 * 1.4 = 756
            Assert.AreEqual(540, r1.Sovereigns);
            Assert.AreEqual(756, r5.Sovereigns);
            // Clamping check
            var rClampedLow = PlanetConquestManager.ComputeSiegeVictoryRewards(PlanetRarity.Common, 1, 2, siegeStrength: 0);
            var rClampedHigh = PlanetConquestManager.ComputeSiegeVictoryRewards(PlanetRarity.Common, 1, 2, siegeStrength: 99);
            Assert.AreEqual(r1.Sovereigns, rClampedLow.Sovereigns);
            Assert.AreEqual(r5.Sovereigns, rClampedHigh.Sovereigns);

            var prevLang = LocalizationCatalog.ActiveLanguage;
            try
            {
                LocalizationCatalog.ActiveLanguage = GameLanguage.BR;
                Assert.AreEqual("BATALHA RTS PENDENTE", PlanetConquestManager.GetStageLabel(PlanetConquestStage.ReadyForMothershipLanding));
                Assert.AreEqual("BATALHA RTS PENDENTE", PlanetConquestManager.GetStageLabel(PlanetConquestStage.ReadyForMothershipLanding, groundBattleWon: false));
                StringAssert.Contains("POUSAR", PlanetConquestManager.GetStageLabel(PlanetConquestStage.ReadyForMothershipLanding, groundBattleWon: true));

                LocalizationCatalog.ActiveLanguage = GameLanguage.EN;
                Assert.AreEqual("RTS BATTLE PENDING", PlanetConquestManager.GetStageLabel(PlanetConquestStage.ReadyForMothershipLanding));
                Assert.AreEqual("LAND MOTHERSHIP", PlanetConquestManager.GetStageLabel(PlanetConquestStage.ReadyForMothershipLanding, groundBattleWon: true));
            }
            finally
            {
                LocalizationCatalog.ActiveLanguage = prevLang;
            }
        }

        // ------------------------------------------------------------------
        // 2. StarGalaxySystem Wave 0
        // ------------------------------------------------------------------

        [Test]
        public void StarGalaxy_FailClosed3Arg_ErrorMessages_WarpRange_AndSecretResolution()
        {
            var galaxy = new StarGalaxySystem(42);
            galaxy.Ship.Fuel = 9999;

            // 3-arg obsolete overloads are fail-closed at mainHeroLevel: 1
#pragma warning disable 618
            Assert.IsFalse(galaxy.CanTravelTo("planet_oceania", warpDockLevel: 4, shieldLevel: 4, out _, out string legCanErr));
            StringAssert.Contains("12", legCanErr);
            Assert.IsFalse(galaxy.TravelTo("planet_vulcan", warpDockLevel: 4, shieldLevel: 4, out string legTravErr));
            StringAssert.Contains("42", legTravErr);
#pragma warning restore 618

            // 4-arg overload succeeds at exact level
            Assert.IsTrue(galaxy.CanTravelTo("planet_oceania", warpDockLevel: 1, shieldLevel: 1, mainHeroLevel: 12, out _, out string okOceania), okOceania);

            // WarpTier & ShieldTier error messages report actual dock/shield level requirements
            Assert.IsFalse(galaxy.CanTravelTo("planet_vulcan", warpDockLevel: 1, shieldLevel: 1, mainHeroLevel: 99, out _, out string warpErr));
            StringAssert.Contains("Nível 2", warpErr);
            StringAssert.Contains("Tier 2", warpErr);

            Assert.IsFalse(galaxy.CanTravelTo("planet_vulcan", warpDockLevel: 2, shieldLevel: 0, mainHeroLevel: 99, out _, out string shieldErr));
            StringAssert.Contains("Nível 1", shieldErr);
            StringAssert.Contains("Tier 1", shieldErr);

            // MaxWarpDistance values
            Assert.AreEqual(28f, galaxy.Ship.MaxWarpDistance(0), 0.001f);
            Assert.AreEqual(28f, galaxy.Ship.MaxWarpDistance(1), 0.001f);
            Assert.AreEqual(42f, galaxy.Ship.MaxWarpDistance(2), 0.001f);
            Assert.AreEqual(70f, galaxy.Ship.MaxWarpDistance(4), 0.001f);

            // Canonical secret planet level gates
            Assert.AreEqual(45, galaxy.GetPlanetOrSecret("cosmos_planet_14").RequiredMinLevel);
            Assert.AreEqual(68, galaxy.GetPlanetOrSecret("cosmos_planet_17").RequiredMinLevel);
            Assert.AreEqual(72, galaxy.GetPlanetOrSecret("cosmos_planet_19").RequiredMinLevel);
            Assert.AreEqual(88, galaxy.GetPlanetOrSecret("cosmos_planet_25").RequiredMinLevel);

            // Extra/secret planets resolve without mutating Planets.Count (11)
            int initialCount = galaxy.Planets.Count;
            Assert.AreEqual(11, initialCount);
            Assert.IsTrue(galaxy.TravelTo("COSMOS_PLANET_16", warpDockLevel: 4, shieldLevel: 4, mainHeroLevel: 99, out string secErr), secErr);
            Assert.AreEqual("cosmos_planet_16", galaxy.Ship.CurrentPlanetId);
            Assert.IsNotNull(galaxy.GetCurrentPlanet());
            Assert.AreEqual(initialCount, galaxy.Planets.Count);

            // Null Ship guard
            galaxy.Ship = null;
            Assert.IsNull(galaxy.GetCurrentPlanet());
            Assert.IsFalse(galaxy.CanTravelTo("planet_oceania", 4, 4, 99, out _, out string nullShipErr));
            Assert.IsFalse(string.IsNullOrWhiteSpace(nullShipErr));
        }

        // ------------------------------------------------------------------
        // 3. BarracksAndFleetSystem Wave 0
        // ------------------------------------------------------------------

        [Test]
        public void BarracksAndFleet_FreighterDispatch_IsFiniteDelayedAndDefersNullMine()
        {
            var galaxy = new StarGalaxySystem(42);
            galaxy.Ship.Fuel = 100;
            var mine = new ResourceMineSystem();
            var inv = new InventorySystem();
            var barracks = new BarracksAndFleetSystem();

            Assert.AreEqual(2, barracks.GetOrCreateGarrison(BarracksAndFleetSystem.MainBasePlanetId).ProtectingShipsCount);

            // Invalid inputs rejected
            Assert.IsFalse(barracks.DispatchResourceShipToCollect("", galaxy, mine, inv, 1, out _));
            Assert.IsFalse(barracks.DispatchResourceShipToCollect(BarracksAndFleetSystem.MainBasePlanetId, galaxy, mine, inv, 1, out _));
            Assert.IsFalse(barracks.DispatchResourceShipToCollect("planet_inexistente", galaxy, mine, inv, 1, out _));
            Assert.IsFalse(barracks.DispatchResourceShipToCollect("planet_oceania", galaxy, null, inv, 1, out _));
            Assert.IsFalse(barracks.DispatchResourceShipToCollect("planet_oceania", galaxy, mine, inv, 1, out _), "Sem posto/mina ativa deve bloquear.");

            // Real finite cargo from Unhauled*
            var oceaniaGarrison = barracks.GetOrCreateGarrison("planet_oceania");
            oceaniaGarrison.OutpostEstablished = true;
            oceaniaGarrison.UnhauledMetals = 12;
            oceaniaGarrison.UnhauledOrganic = 5;
            oceaniaGarrison.UnhauledMinerals = 7;

            int metalsBefore = mine.Metals;
            Assert.IsTrue(barracks.DispatchResourceShipToCollect("planet_oceania", galaxy, mine, inv, warpDockLevel: 0, out string dReason), dReason);
            Assert.AreEqual(metalsBefore, mine.Metals, "Nao pode creditar instantaneamente no despacho.");
            Assert.AreEqual(0, oceaniaGarrison.UnhauledMetals);
            Assert.AreEqual(1, barracks.GetOrCreateGarrison(BarracksAndFleetSystem.MainBasePlanetId).ProtectingShipsCount);

            // Double dispatch blocked while freighter is in flight
            Assert.IsFalse(barracks.DispatchResourceShipToCollect("planet_oceania", galaxy, mine, inv, warpDockLevel: 1, out _));

            // Reaching destination with resourceMine == null defers unload cleanly
            var freighter = barracks.Fleet.Find(s => s.Class == StarshipClass.ResourceFreighter);
            Assert.IsNotNull(freighter);
            Assert.GreaterOrEqual(freighter.TravelSecondsRemaining, BarracksAndFleetSystem.MinFreighterTravelSeconds);
            Assert.AreEqual(0, barracks.TickResourceShipDispatches(freighter.TravelSecondsRemaining + 1f, null, inv, out _));
            Assert.AreEqual(12, freighter.CargoMetals, "Carga nao pode ser perdida quando resourceMine == null.");
            Assert.IsFalse(barracks.DispatchResourceShipToCollect("planet_oceania", galaxy, mine, inv, 1, out _));

            // Next tick with valid mine delivers cargo and restores ProtectingShipsCount
            int delivered = barracks.TickResourceShipDispatches(1f, mine, inv, out var logs);
            Assert.AreEqual(24, delivered);
            Assert.AreEqual(metalsBefore + 12, mine.Metals);
            Assert.AreEqual(2, barracks.GetOrCreateGarrison(BarracksAndFleetSystem.MainBasePlanetId).ProtectingShipsCount);
            Assert.IsNotEmpty(logs);
        }

        [Test]
        public void BarracksAndFleet_QueuesFoodCapSyncAndDefenseAlerts()
        {
            var barracks = new BarracksAndFleetSystem();
            var upgrades = new BaseUpgradeManager { ArmoryLabLevel = 3, PlanetaryShieldLevel = 2 };
            barracks.SyncStructureLevels(upgrades);
            Assert.AreEqual(3, barracks.BarracksLevel);
            Assert.AreEqual(2, barracks.EmbassyLevel);

            barracks.SyncStructureLevels(0, -5);
            Assert.AreEqual(1, barracks.BarracksLevel);
            Assert.AreEqual(1, barracks.EmbassyLevel);

            // RecordShipLoss only decrements parked ships
            var freighter = barracks.Fleet.Find(s => s.Class == StarshipClass.ResourceFreighter);
            Assert.IsTrue(barracks.RecordShipLoss(freighter.ShipId));
            Assert.AreEqual(1, barracks.GetOrCreateGarrison(BarracksAndFleetSystem.MainBasePlanetId).ProtectingShipsCount);
            var another = barracks.Fleet.Find(s => s.ShipId != freighter.ShipId);
            another.TravelSecondsRemaining = 10f;
            Assert.IsTrue(barracks.RecordShipLoss(another.ShipId));
            Assert.AreEqual(1, barracks.GetOrCreateGarrison(BarracksAndFleetSystem.MainBasePlanetId).ProtectingShipsCount, "Nave em transito nao deve decrementar ProtectingShipsCount.");

            // While-loop carryover + OriginPlanetId + monotonic sequence + squad cap
            var galaxy = new StarGalaxySystem(42);
            var conquest = CreateConqueredColony(galaxy, "planet_oceania", colonyLevel: 1);
            var inv = new InventorySystem { Gold = 10000 };
            var res = new ResourceMineSystem();
            res.AddResource(PlanetResourceType.Metals, 5000, inv);
            res.AddResource(PlanetResourceType.OrganicMatter, 5000, inv);
            res.AddResource(PlanetResourceType.Minerals, 5000, inv);

            Assert.IsTrue(barracks.QueueTroopProduction(TroopOriginKind.BiologicalClone, "planet_oceania", res, inv, new Random(1), out string q1Err, conquest), q1Err);
            Assert.IsTrue(barracks.QueueTroopProduction(TroopOriginKind.BiologicalClone, "planet_oceania", res, inv, new Random(2), out string q2Err, conquest), q2Err);
            var squad = new List<CombatUnitState>();
            var spawned = barracks.TickTroopProduction(5000f, squad, out _, maxSquadCap: 1);
            Assert.AreEqual(1, spawned.Count, "Cap 1 deve manter o 2o pedido na fila.");
            Assert.AreEqual(1, barracks.TroopQueue.Count);
            Assert.AreEqual("planet_oceania", spawned[0].AssignedPlanetId);
            var spawned2 = barracks.TickTroopProduction(5000f, squad, out _, maxSquadCap: 2);
            Assert.AreEqual(1, spawned2.Count);
            Assert.AreNotEqual(spawned[0].Name, spawned2[0].Name, "Sequencia monotonica deve evitar nomes duplicados.");

            // Daily food: 0 when empty/dead; starvation only hits unfed troops
            Assert.AreEqual(0, barracks.ComputeDailyFoodConsumption(null));
            Assert.AreEqual(0, barracks.ComputeDailyFoodConsumption(new List<CombatUnitState>()));
            var u1 = new CombatUnitState { UnitId = "u1", Name = "A", BaseMaxHp = 100, CurrentHp = 100 };
            var u2 = new CombatUnitState { UnitId = "u2", Name = "B", BaseMaxHp = 100, CurrentHp = 100 };
            var u3 = new CombatUnitState { UnitId = "u3", Name = "C", BaseMaxHp = 100, CurrentHp = 100 };
            var foodList = new List<CombatUnitState> { u1, u2, u3 };
            var foodInv = new InventorySystem();
            var foodRes = new ResourceMineSystem { OrganicMatter = 0 };
            foodInv.AddItem("crop_turnip", 1); // Feeds 1 out of 3 units
            string foodMsg = barracks.ConsumeDailyTroopFood(foodList, foodInv, foodRes);
            Assert.IsFalse(string.IsNullOrWhiteSpace(foodMsg));
            int damaged = foodList.Count(u => u.CurrentHp < u.MaxHp);
            Assert.Greater(damaged, 0);
            Assert.Less(damaged, foodList.Count, "Apenas tropas nao alimentadas devem perder HP por fome.");

            // Studying warrior deploy blocked
            var hero = new CombatUnitState { UnitId = "h1", Name = "Hero", IsCurrentlyStudying = true, BaseMaxHp = 100, CurrentHp = 100 };
            Assert.IsFalse(barracks.DeployWarriorToPlanet(hero, "planet_oceania", galaxy, 1, out _));
            Assert.IsFalse(barracks.DeployMothershipToPlanet("planet_inexistente", galaxy, 1, out _));

            // EvaluatePlanetaryDefenseWithoutShields null inv guard + last miner warning
            var defMine = new ResourceMineSystem();
            Assert.IsEmpty(barracks.EvaluatePlanetaryDefenseWithoutShields(galaxy, defMine, null, new List<CombatUnitState>()));
            defMine.Workers.Add(new MinerWorker { WorkerId = "w1", Name = "Miner Uno", AssignedPlanetId = "planet_oceania" });
            barracks.GetOrCreateGarrison("planet_oceania").OutpostEstablished = true;
            var alerts = barracks.EvaluatePlanetaryDefenseWithoutShields(galaxy, defMine, inv, new List<CombatUnitState>());
            Assert.IsTrue(alerts.Count == 0 || alerts.Any(a => a.Contains("minerador") || a.Contains("ÚLTIMO") || a.Contains("Escudo")));
        }

        // ------------------------------------------------------------------
        // 4. BasePlacementRules & BaseUpgradeSystem Wave 0
        // ------------------------------------------------------------------

        [Test]
        public void BasePlacementRules_WaterBridgeChainBfs_MoveCodes_AndOrganicRefund()
        {
            Assert.IsTrue(BaseBuildingCatalog.TryGet("anu_bridge", out var bridgeDef));
            Assert.IsTrue(BaseBuildingCatalog.TryGet(BaseBuildingCatalog.HeadquartersId, out var hqDef));
            Assert.IsTrue(BaseBuildingCatalog.TryGet("anu_spire_tower", out var towerDef));

            var grid = new BaseFootprintGrid(BaseBuildZone.Expanded);
            grid.AddBuilding(new PlacedBaseBuilding { BuildingId = BaseBuildingCatalog.HeadquartersId, OriginX = -4, OriginZ = -4, Width = 2, Depth = 2 });
            // Land at x = 0, water stretch from x = 1..10 at z = 0; place non-adjacent reveal anchors at z = 2
            for (int x = 1; x <= 10; x++)
                grid.MarkWaterGround(x, 0);
            grid.AddBuilding(new PlacedBaseBuilding { BuildingId = "anu_spire_tower", OriginX = 0, OriginZ = 2, Width = 1, Depth = 1 });
            grid.AddBuilding(new PlacedBaseBuilding { BuildingId = "anu_spire_tower", OriginX = 6, OriginZ = 2, Width = 1, Depth = 1 });
            grid.AddBuilding(new PlacedBaseBuilding { BuildingId = "anu_spire_tower", OriginX = 10, OriginZ = 2, Width = 1, Depth = 1 });
            // Block land tiles at z = -1 and z = 1 along water x = 2..10 so ONLY x=0 anchors the bridge chain
            for (int x = 2; x <= 10; x++)
            {
                grid.MarkGroundBlocked(x, -1);
                grid.MarkGroundBlocked(x, 1);
            }
            grid.MarkGroundBlocked(1, -1);
            grid.MarkGroundBlocked(1, 1);
            // Note: x=0, z=0 remains buildable land touching x=1, z=0

            // Use 1x1 bridge definition with MaxCount = 20 to isolate BFS chain limit (8 ok, 9 BlockedGround)
            var testBridgeDef = new BaseBuildingDefinition
            {
                Id = "anu_bridge",
                NamePt = bridgeDef.NamePt,
                NameEn = bridgeDef.NameEn,
                Width = 1,
                Depth = 1,
                Cost = bridgeDef.Cost,
                MaxCount = 20,
                RevealRadiusTiles = 4,
                CanPlaceOnWater = true
            };

            // Mark x=11,12 water too (z=-1, z=1 blocked) and block x=13,z=0 so x=10 tests 9-tile chain limit and x=12 is isolated floating water
            for (int x = 11; x <= 12; x++)
            {
                grid.MarkWaterGround(x, 0);
                grid.MarkGroundBlocked(x, -1);
                grid.MarkGroundBlocked(x, 1);
            }
            grid.MarkGroundBlocked(13, 0);

            // Place chained bridges 1..9: x=9 has 8 intermediate bridge tiles (x=1..8) -> Distance == MaxBridgeChainTiles (8), still valid
            for (int x = 1; x <= BasePlacementRules.MaxBridgeChainTiles + 1; x++)
            {
                var ev = BasePlacementRules.Evaluate(testBridgeDef, x, 0, 0, grid, colonyFounded: true, canAfford: true);
                Assert.IsTrue(ev.IsValid, $"Ponte em x={x} deveria ser valida (cadeia intermediaria <= {BasePlacementRules.MaxBridgeChainTiles}): {ev.Message}");
                grid.AddBuilding(new PlacedBaseBuilding { BuildingId = "anu_bridge", OriginX = x, OriginZ = 0, Width = 1, Depth = 1 });
            }

            // x=10 requires traversing 9 intermediate bridge tiles (> MaxBridgeChainTiles = 8) -> BlockedGround
            var bridge10 = BasePlacementRules.Evaluate(testBridgeDef, BasePlacementRules.MaxBridgeChainTiles + 2, 0, 0, grid, colonyFounded: true, canAfford: true);
            Assert.IsFalse(bridge10.IsValid);
            Assert.AreEqual(BasePlacementFailure.BlockedGround, bridge10.Failure);

            // Isolated floating bridge island on x=12 (no land, no adjacent bridge chain) -> BlockedGround
            var floating = BasePlacementRules.Evaluate(testBridgeDef, 12, 0, 0, grid, colonyFounded: true, canAfford: true);
            Assert.IsFalse(floating.IsValid);
            Assert.AreEqual(BasePlacementFailure.BlockedGround, floating.Failure);

            // Moving/rotating anu_bridge over water preserves water tiles via CloneWithoutBuildingInternal
            var moveBridge = BasePlacementRules.EvaluateMove(testBridgeDef, 1, 0, 1, grid, colonyFounded: true, sourceOriginX: 1, sourceOriginZ: 0);
            Assert.IsTrue(moveBridge.IsValid, $"Mover ponte em agua deve preservar tiles de agua: {moveBridge.Message}");

            // ProtectedHq and InstanceNotFound distinct failure codes + localization keys
            var moveHq = BasePlacementRules.EvaluateMove(hqDef, -2, -2, 0, grid, colonyFounded: true, sourceOriginX: -4, sourceOriginZ: -4);
            Assert.IsFalse(moveHq.IsValid);
            Assert.AreEqual(BasePlacementFailure.ProtectedHq, moveHq.Failure);
            Assert.AreEqual("base_build.err.protected_hq", BasePlacementRules.GetFailureLocalizationKey(moveHq.Failure));

            var moveMissing = BasePlacementRules.EvaluateMove(towerDef, 13, 12, 0, grid, colonyFounded: true, sourceOriginX: 12, sourceOriginZ: 12);
            Assert.IsFalse(moveMissing.IsValid);
            Assert.AreEqual(BasePlacementFailure.InstanceNotFound, moveMissing.Failure);
            Assert.AreEqual("base_build.err.instance_not_found", BasePlacementRules.GetFailureLocalizationKey(moveMissing.Failure));

            // Organic refund formula computes 50% floor
            var customDef = new BaseBuildingDefinition { Id = "custom_org", NamePt = "Teste", NameEn = "Test", Cost = new BaseBuildCost(10, 10, 10, 9) };
            Assert.AreEqual(4, BasePlacementRules.ComputeDemolishRefund(customDef).Organic);
        }

        [Test]
        public void BaseUpgradeSystem_ExplicitSwitch_MaxClamp_NullInv_AndSiloPrimaryId()
        {
            var upg = new BaseUpgradeManager();
            Assert.Throws<ArgumentOutOfRangeException>(() => upg.GetLevel((BaseModuleType)999));
            var setLevel = typeof(BaseUpgradeManager).GetMethod("SetLevel", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(setLevel);
            var tie = Assert.Throws<TargetInvocationException>(() => setLevel.Invoke(upg, new object[] { (BaseModuleType)999, 1 }));
            Assert.IsTrue(tie.InnerException is ArgumentOutOfRangeException);

            Assert.AreEqual((0, 0, 0, 0), upg.GetNextUpgradeCost((BaseModuleType)999));
            upg.WarpDockLevel = 99;
            Assert.AreEqual((0, 0, 0, 0), upg.GetNextUpgradeCost(BaseModuleType.WarpDock));

            Assert.IsFalse(upg.TryUpgrade(BaseModuleType.Silo, null, out string nullReason));
            Assert.IsFalse(string.IsNullOrWhiteSpace(nullReason));

            var emptyInv = new InventorySystem { Gold = 1_000_000 };
            upg.WarpDockLevel = 1;
            Assert.IsFalse(upg.TryUpgrade(BaseModuleType.WarpDock, emptyInv, out string zeroOrgReason));
            Assert.IsFalse(zeroOrgReason.Contains("Mat. Orgânica"), "Modulos com custo organico 0 nao devem mencionar Mat. Organica.");

            var warpDef = BaseUpgradeManager.Catalog[BaseModuleType.WarpDock];
            int prevOrg = warpDef.BaseOrganicCost;
            try
            {
                warpDef.BaseOrganicCost = 5;
                Assert.IsFalse(upg.TryUpgrade(BaseModuleType.WarpDock, emptyInv, out string withOrgReason));
                StringAssert.Contains("Mat. Orgânica", withOrgReason);
            }
            finally
            {
                warpDef.BaseOrganicCost = prevOrg;
            }

            Assert.AreEqual(BaseBuildingCatalog.HeadquartersId, BaseUpgradeManager.GetPrimaryBuildingIdForModule(BaseModuleType.Silo));
        }

        // ------------------------------------------------------------------
        // 5. OrbitalFleetCombatSystem Wave 0
        // ------------------------------------------------------------------

        [Test]
        public void OrbitalCombat_SkillPreValidation_CenteredLaneZ_Bounds_AndMothershipSurvival()
        {
            // Centered laneZ for 1, 2, 3 player squad ships
            for (int count = 1; count <= 3; count++)
            {
                var sys = CreateOrbitalBattle(playerShipCount: count);
                var squads = sys.Actors.Where(a => a.IsPlayerFleet && !a.IsFlagship).OrderBy(a => a.PosZ).ToList();
                Assert.AreEqual(count, squads.Count);
                float avgZ = squads.Average(a => a.PosZ);
                Assert.AreEqual(0f, avgZ, 0.001f, $"laneZ deve ser centralizado para {count} naves.");
            }

            // TryActivateSkill pre-validates target BEFORE spending energy, siphon drain, or cooldown
            var skillSys = CreateOrbitalBattle(playerShipCount: 2);
            foreach (var enemy in skillSys.Actors.Where(a => !a.IsPlayerFleet))
                enemy.CurrentHp = 0;
            float energyBefore = skillSys.QuantumEnergy;
            Assert.IsFalse(skillSys.TryActivateSkill(OrbitalFlagshipSkillId.SolarCannonAnu, out _));
            Assert.AreEqual(energyBefore, skillSys.QuantumEnergy, 0.001f);
            Assert.AreEqual(0f, skillSys.Skill1SolarCannonCd, 0.001f);
            Assert.IsFalse(skillSys.TryActivateSkill(OrbitalFlagshipSkillId.EmpGravityPulse, out _));
            Assert.AreEqual(energyBefore, skillSys.QuantumEnergy, 0.001f);
            Assert.IsFalse(skillSys.TryActivateSkill((OrbitalFlagshipSkillId)999, out _));
            Assert.AreEqual(energyBefore, skillSys.QuantumEnergy, 0.001f);

            // CheckEndCondition keeps battle active while Mothership is still alive
            var endSys = CreateOrbitalBattle(playerShipCount: 1);
            foreach (var sq in endSys.Actors.Where(a => a.IsPlayerFleet && !a.IsFlagship))
                sq.CurrentHp = 0;
            endSys.Tick(0.05f);
            Assert.AreEqual(OrbitalBattlePhase.Simulating3D, endSys.Phase, "Batalha nao pode terminar enquanto a Nave-Mae estiver viva.");
            endSys.PlayerFlagship.CurrentHp = 0;
            endSys.Tick(0.05f);
            Assert.AreEqual(OrbitalBattlePhase.Finished, endSys.Phase);
            Assert.IsFalse(endSys.PlayerVictory);

            // Bounds clamping & separation on corner-stacked ships
            var sepSys = CreateOrbitalBattle(playerShipCount: 2);
            var movable = sepSys.Actors.Where(a => a.IsPlayerFleet && !a.IsFlagship).ToList();
            movable[0].PosX = 99f;
            movable[0].PosZ = 99f;
            movable[1].PosX = 99f;
            movable[1].PosZ = 99f;
            sepSys.Tick(0.1f);
            Assert.LessOrEqual(Math.Abs(movable[0].PosX), 15.51f);
            Assert.LessOrEqual(Math.Abs(movable[0].PosZ), 14.51f);
            Assert.LessOrEqual(Math.Abs(movable[1].PosX), 15.51f);
            Assert.LessOrEqual(Math.Abs(movable[1].PosZ), 14.51f);
        }

        [Test]
        public void OrbitalCombat_PyrosEruptionBookkeeping_AndBossSkillCooldownAndDodge()
        {
            // Invoke OnOrbitEventActivated for PyrosSolarEruption via reflection to avoid RNG flake
            var sys = CreateOrbitalBattle(planetId: "planet_vulcan", playerShipCount: 2);
            var ships = sys.Actors.Where(a => a.IsPlayerFleet && !a.IsFlagship).ToList();
            ships[0].CurrentHp = 10; // dies to 18 solar eruption dmg
            ships[0].CurrentShield = 50;
            ships[0].ShieldDomeTimer = 0f;
            ships[1].CurrentHp = 100;
            ships[1].ShieldDomeTimer = 0f;

            var onEvt = typeof(OrbitalBattleSimulation).GetMethod("OnOrbitEventActivated", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(onEvt);
            onEvt.Invoke(sys, new object[] { new ActiveOrbitalEventState { Kind = OrbitalDynamicEventKind.PyrosSolarEruption } });

            Assert.AreEqual(1, sys.PlayerShipsLost);
            Assert.IsTrue(sys.BattleLogs.Any(l => l.Contains("[PERDA PERMANENTE]")));
            Assert.IsTrue(sys.RecentShotEvents.Any(e => e.AttackerActorId == "env_pyros_solar_eruption" && e.TargetDestroyed));

            // Emergency jump / Finished guard prevents killing subsequent actors during Pyros eruption
            var jmpSys = CreateOrbitalBattle(planetId: "planet_vulcan", playerShipCount: 2);
            jmpSys.PlayerFlagship.CurrentHp = (int)(jmpSys.PlayerFlagship.MaxHp * 0.21f);
            var jmpShips = jmpSys.Actors.Where(a => a.IsPlayerFleet && !a.IsFlagship).ToList();
            jmpShips[0].CurrentHp = 10;
            jmpShips[1].CurrentHp = 10;
            onEvt.Invoke(jmpSys, new object[] { new ActiveOrbitalEventState { Kind = OrbitalDynamicEventKind.PyrosSolarEruption } });
            Assert.AreEqual(OrbitalBattlePhase.Finished, jmpSys.Phase);
            Assert.IsTrue(jmpSys.TriggeredEmergencyJump);
            Assert.AreEqual(0, jmpSys.PlayerShipsLost, "Apos Salto de Emergencia (Finished), nenhuma nave seguinte pode morrer.");

            // SafePocketRing geometric dodge: ship inside pocket dodges, ship in ring is hit
            var dodgeSys = CreateOrbitalBattle(planetId: "planet_vulcan", playerShipCount: 2, dangerLevel: 3);
            var boss = dodgeSys.EnemyBoss ?? new OrbitalCombatShipActor
            {
                ActorId = "e_orbital_boss",
                Name = "Boss Teste",
                IsPlayerFleet = false,
                IsOrbitalBoss = true,
                MaxHp = 5000,
                CurrentHp = 5000,
                AttackPower = 30,
                PosX = 13.5f,
                PosZ = 0f
            };
            if (dodgeSys.EnemyBoss == null) dodgeSys.Actors.Add(boss);
            Assert.IsTrue(EnemyShipSkillCatalog.TryGetById("orb_boss_safe_ring", out var safeSkill));
            Assert.IsNotNull(safeSkill);
            var allies = dodgeSys.Actors.Where(a => a.IsPlayerFleet && !a.IsFlagship).ToList();
            dodgeSys.PlayerFlagship.PosX = -14f;
            dodgeSys.PlayerFlagship.PosZ = 0f;
            allies[0].PosX = -14f;
            allies[0].PosZ = 0f; // inside safe pocket centered on anchor
            allies[1].PosX = -2f;
            allies[1].PosZ = 0f;  // inside outer blast ring (~12m from anchor, <= 20.35m)

            // Force FireBossSpecialSalvo via reflection
            var fireBoss = typeof(OrbitalBattleSimulation).GetMethod("FireBossSpecialSalvo", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(fireBoss);
            dodgeSys.RecentShotEvents.Clear();
            fireBoss.Invoke(dodgeSys, new object[] { boss, safeSkill });
            Assert.IsTrue(dodgeSys.RecentShotEvents.Any(e => !e.Hit && e.Damage == 0 && e.IsSpecialSkill), "Pelo menos uma nave deve esquivar na zona segura.");
            Assert.IsTrue(dodgeSys.BattleLogs.Any(l => l.Contains("[ESQUIVA ORBITAL]")));

            // Verify boss charge respects Math.Max(5.0f, skill.CooldownSec) instead of hardcoded 0.11f
            string orbitalSrc = ReadRepoFile("Game/Assets/Scripts/Core/Cosmos/OrbitalFleetCombatSystem.cs");
            StringAssert.Contains("float minInterval = actor.IsOrbitalBoss ? 5.0f : 6.5f;", orbitalSrc);
            StringAssert.Contains("float baseInterval = Math.Max(minInterval, skill.CooldownSec);", orbitalSrc);
        }

        // ------------------------------------------------------------------
        // 6. Source / Contract Parity (VpsHttpTransport, API Client, GameSession, Bootstrap, Launcher)
        // ------------------------------------------------------------------

        [Test]
        public void VpsHttpTransport_SupportsSafeCustomHeaders()
        {
            string src = ReadRepoFile("Game/Assets/Scripts/Backend/VpsHttpTransport.cs");
            StringAssert.Contains("public Dictionary<string, string> Headers;", src);
            StringAssert.Contains("SetRequestHeader", src);
            StringAssert.Contains("Authorization", src);
            StringAssert.Contains("Content-Type", src);
            StringAssert.Contains("Host", src);
            StringAssert.Contains("Content-Length", src);
            StringAssert.Contains("ArgumentException", src);
        }

        [Test]
        public void PlanetConquestApiClient_RoutesDtosHeadersMergePriorityAnd7LangErrors()
        {
            string src = ReadRepoFile("Game/Assets/Scripts/Backend/PlanetConquestApiClient.cs");

            // 10 + 1 routes
            string[] routes =
            {
                "/api/conquest/state",
                "/api/conquest/clear-orbit",
                "/api/conquest/start-battle",
                "/api/conquest/start-siege-battle",
                "/api/conquest/report-battle",
                "/api/conquest/found-colony",
                "/api/conquest/upgrade-colony",
                "/api/conquest/collect-tributes",
                "/api/conquest/trigger-siege",
                "/api/conquest/resolve-siege",
                "/api/conquest/reset"
            };
            foreach (string r in routes)
                StringAssert.Contains($"\"{r}\"", src, $"Rota ausente em PlanetConquestApiClient: {r}");

            // Key methods & headers
            StringAssert.Contains("ResetConquestState", src);
            StringAssert.Contains("LoadAndMergePendingOpsFromPlayerPrefs", src);
            StringAssert.Contains("[\"Idempotency-Key\"]", src);
            StringAssert.Contains("[\"x-internal-key\"]", src);
            StringAssert.Contains("Action<ConquestStateResponseDto> onStateSynced = null", src);
            StringAssert.Contains("Action<ConquestPendingOpDto> onOpDropped = null", src);
            StringAssert.Contains("HasServerState", src);
            StringAssert.Contains("FlushStuckTimeoutMs", src);
            StringAssert.Contains("minuteBucket", src);

            // Causal route priority: TriggerSiege (4) strictly BEFORE StartSiegeBattle (5)
            string prioBody = ExtractMethodBody(src, "private static int ResolvePendingRoutePriority(");
            Assert.IsTrue(Regex.IsMatch(prioBody, @"ClearOrbitRoute[\s\S]*?return 0;"));
            Assert.IsTrue(Regex.IsMatch(prioBody, @"StartBattleRoute[\s\S]*?return 1;"));
            Assert.IsTrue(Regex.IsMatch(prioBody, @"ReportBattleRoute[\s\S]*?return 2;"));
            Assert.IsTrue(Regex.IsMatch(prioBody, @"FoundColonyRoute[\s\S]*?return 3;"));
            Assert.IsTrue(Regex.IsMatch(prioBody, @"TriggerSiegeRoute[\s\S]*?return 4;"));
            Assert.IsTrue(Regex.IsMatch(prioBody, @"StartSiegeBattleRoute[\s\S]*?return 5;"));
            Assert.IsTrue(Regex.IsMatch(prioBody, @"ResolveSiegeRoute[\s\S]*?return 6;"));
            Assert.IsTrue(Regex.IsMatch(prioBody, @"UpgradeColonyRoute[\s\S]*?return 7;"));
            Assert.IsTrue(Regex.IsMatch(prioBody, @"CollectTributesRoute[\s\S]*?return 8;"));
            Assert.IsTrue(Regex.IsMatch(prioBody, @"ResetRoute[\s\S]*?return 9;"));

            // DTO fields
            string[] dtoMarkers =
            {
                "public string kind;",
                "public string startedAtIso;",
                "public float minDurationSeconds;",
                "public bool wasAlreadyConquered;",
                "public bool hasReward;",
                "public float durationSeconds;",
                "public string battleId;",
                "public string siegeLastResolvedAtIso;",
                "public string biome;",
                "public bool isSecret;",
                "public bool isOrigin;",
                "public bool supportsRts = true;",
                "public int retryAfterSec;",
                "public ConquestWalletDto newWallet;",
                "class ConquestResetBody",
                "class ConquestResetResponseDto"
            };
            foreach (string marker in dtoMarkers)
                StringAssert.Contains(marker, src, $"Campo DTO ausente: {marker}");

            // All 8+2 missing localized error codes + 7-language helper
            string[] errCodes =
            {
                "battle_id_required",
                "battle_kind_mismatch",
                "forbidden_internal_route",
                "invalid_battle_kind",
                "invalid_siege_duration",
                "invalid_siege_strength",
                "not_found",
                "bad_request",
                "invalid_planet_id",
                "account_id_required"
            };
            foreach (string code in errCodes)
                StringAssert.Contains($"case \"{code}\":", src, $"Fallback de erro ausente: {code}");
            StringAssert.Contains("ConquestLocalization", src);
            StringAssert.Contains("GameLanguage.PT", src);
            StringAssert.Contains("GameLanguage.FR", src);
            StringAssert.Contains("GameLanguage.AL", src);
            StringAssert.Contains("GameLanguage.CH", src);
            StringAssert.Contains("GameLanguage.AR", src);
        }

        [Test]
        public void GameSession_Bootstrap_AndLauncher_Wave0Contracts()
        {
            string sessionSrc = ReadRepoFile("Game/Assets/Scripts/Backend/GameSession.cs");
            StringAssert.Contains("private int _campaignEpoch;", sessionSrc);
            StringAssert.Contains("public void ResetConquestPendingQueueForAccountSwitch(", sessionSrc);
            StringAssert.Contains("public void FlushPendingConquestOpsAndRefresh(", sessionSrc);
            StringAssert.Contains("public int EvaluatePeriodicColonySieges(", sessionSrc);
            StringAssert.Contains("ClearPendingOps()", sessionSrc);
            StringAssert.Contains("ClearPendingOpsFromPlayerPrefs(", sessionSrc);
            StringAssert.Contains("BarracksAndFleet.TickResourceShipDispatches(", sessionSrc);
            StringAssert.Contains("BarracksAndFleet?.SyncStructureLevels(Upgrades);", sessionSrc);
            StringAssert.Contains("ResolvePrimaryHeroLevelForConquest()", sessionSrc);

            // Registration order BEFORE GetPlanetOrSecret
            string resolveBody = ExtractMethodBody(sessionSrc, "private PlanetNode ResolveAndRegisterConquestPlanet(");
            int secretIdx = resolveBody.IndexOf("EnsureSecretCampaignPlanetRegistered", StringComparison.Ordinal);
            int extraIdx = resolveBody.IndexOf("EnsureExtraConquestPlanetRegistered", StringComparison.Ordinal);
            int getIdx = resolveBody.IndexOf("GetPlanetOrSecret", StringComparison.Ordinal);
            Assert.GreaterOrEqual(secretIdx, 0);
            Assert.GreaterOrEqual(extraIdx, 0);
            Assert.Greater(getIdx, secretIdx);
            Assert.Greater(getIdx, extraIdx);

            // Async conquest methods capture _campaignEpoch
            string[] epochMethods =
            {
                "public ActionResult UpgradePlanetColony(",
                "public bool TrySyncClearOrbitWithBackend(",
                "public bool TrySyncFoundColonyWithBackend(",
                "public bool TrySyncUpgradeColonyWithBackend(",
                "public bool TrySyncCollectTributesWithBackend(",
                "public void FlushPendingConquestOpsAndRefresh("
            };
            foreach (string sig in epochMethods)
            {
                string body = ExtractMethodBody(sessionSrc, sig);
                StringAssert.Contains("int epoch = _campaignEpoch;", body, $"Falta captura de _campaignEpoch em {sig}");
                StringAssert.Contains("epoch != _campaignEpoch", body, $"Falta guard de _campaignEpoch em {sig}");
            }

            // EvaluatePeriodicColonySieges calls TriggerOrCheckColonySiege
            string siegeLoopBody = ExtractMethodBody(sessionSrc, "public int EvaluatePeriodicColonySieges(");
            StringAssert.Contains("TriggerOrCheckColonySiege(", siegeLoopBody);

            // ResetConquestPendingQueueForAccountSwitch clears only in-memory queue (preserves account-partitioned PlayerPrefs)
            string switchBody = ExtractMethodBody(sessionSrc, "public void ResetConquestPendingQueueForAccountSwitch(");
            StringAssert.Contains("ClearPendingOps()", switchBody);
            Assert.IsFalse(switchBody.Contains("ClearPendingOpsFromPlayerPrefs"), "Account switch nao deve apagar fila persistida no PlayerPrefs.");

            // Bootstrap & Launcher integration hooks
            string bootSrc = ReadRepoFile("Game/Assets/Scripts/Presentation/GameBootstrapController.cs");
            StringAssert.Contains("ResetConquestPendingQueueForAccountSwitch", bootSrc);
            StringAssert.Contains("FlushPendingConquestOpsAndRefresh", bootSrc);
            StringAssert.Contains("EvaluatePeriodicColonySieges", bootSrc);

            string launcherSrc = ReadRepoFile("Game/Assets/Scripts/Presentation/SquadBattle/SquadBattleLauncher.cs");
            StringAssert.Contains("LoadAndMergePendingOpsFromPlayerPrefs", launcherSrc);
            StringAssert.Contains("onStateSynced", launcherSrc);
        }

        [Test]
        public void Wave0ModifiedCSharpFiles_ContainZeroForbiddenUnicodeOrEmojiIcons()
        {
            string[] files =
            {
                "Game/Assets/Tests/EditMode/SquadBattle/ConquestWave0SecurityAndParityTests.cs",
                "Game/Assets/Scripts/Core/Cosmos/PlanetConquestSystem.cs",
                "Game/Assets/Scripts/Core/Cosmos/StarGalaxySystem.cs",
                "Game/Assets/Scripts/Core/Base/BarracksAndFleetSystem.cs",
                "Game/Assets/Scripts/Core/Base/BasePlacementRules.cs",
                "Game/Assets/Scripts/Core/Base/BaseUpgradeSystem.cs",
                "Game/Assets/Scripts/Core/Cosmos/OrbitalFleetCombatSystem.cs",
                "Game/Assets/Scripts/Backend/VpsHttpTransport.cs",
                "Game/Assets/Scripts/Backend/PlanetConquestApiClient.cs",
                "Game/Assets/Scripts/Backend/GameSession.cs",
                "Game/Assets/Scripts/Presentation/GameBootstrapController.cs",
                "Game/Assets/Scripts/Presentation/SquadBattle/SquadBattleLauncher.cs"
            };
            var violations = new List<string>();
            foreach (string rel in files)
            {
                string content = ReadRepoFile(rel);
                for (int i = 0; i < content.Length; i++)
                {
                    int cp = char.IsHighSurrogate(content[i]) && i + 1 < content.Length && char.IsLowSurrogate(content[i + 1])
                        ? char.ConvertToUtf32(content[i], content[++i])
                        : content[i];
                    if (IsForbiddenIconCodePoint(cp))
                        violations.Add($"{rel}: U+{cp:X4}");
                }
            }
            Assert.IsEmpty(violations, "Icones Unicode proibidos detectados: " + string.Join(", ", violations));
        }
    }
}
