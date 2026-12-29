using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.AureaNexo;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class AureaNexoHubTests
    {
        [Test]
        public void OrbitalMacroSlots_MatchExact5UserAssetsAnd28Instances()
        {
            var slots = AureaNexoWorldData.GetOrbitalMacroAssetSlots();
            Assert.AreEqual(28, slots.Count, "Vista Cósmica deve conter exatamente 28 instâncias Macro (1+1+6+8+12).");

            Assert.AreEqual(1, slots.Count(s => s.AssetFileName == "building_macro_central_citadel_conclave_gothic_gold_obsidian_giant_cyan_crystal_spire"));
            Assert.AreEqual(1, slots.Count(s => s.AssetFileName == "building_macro_astral_lyceum_rotunda_obsidian_gold_cosmic_purple_stained_glass_dome"));
            Assert.AreEqual(6, slots.Count(s => s.AssetFileName == "building_macro_imperial_trade_hall_gothic_arch_hangar_obsidian_gold_glass_roof"));
            Assert.AreEqual(8, slots.Count(s => s.AssetFileName == "prop_macro_obelisk_pylon_obsidian_gold_frame_floating_glowing_cyan_crystal_spire"));
            Assert.AreEqual(12, slots.Count(s => s.AssetFileName == "vehicle_macro_imperial_merchant_frigate_spaceship_lowpoly_dark_metal_gold_trim_cyan_thrusters"));

            foreach (var s in slots)
                Assert.IsNotNull(Resources.Load<GameObject>(s.ResourcePath), $"Macro FBX real faltando em Resources: {s.ResourcePath}");
        }

        [Test]
        public void CityDropInSlots_CoverAllCategories_UniqueIds_AndAllRealModelsExist()
        {
            var slots = AureaNexoWorldData.GetCityAssetSlots();
            Assert.GreaterOrEqual(slots.Count, 180, "A Capital Circular Estelar deve conter todos os prédios, entradas, casas, arquitetura, naves, veículos, NPCs, props e fauna.");

            var ids = new HashSet<string>();
            foreach (var s in slots)
            {
                Assert.IsTrue(ids.Add(s.SlotId), $"SlotId duplicado: {s.SlotId}");
                Assert.IsNotNull(
                    Resources.Load<GameObject>(s.ResourcePath) ?? Resources.Load<GameObject>(s.FlatFallbackResourcePath),
                    $"Modelo 3D real faltando em Resources para slot {s.SlotId}: {s.ResourcePath}");
            }

            Assert.GreaterOrEqual(slots.Count(s => s.Category == AureaNexoAssetCategory.Building), 35);
            Assert.GreaterOrEqual(slots.Count(s => s.Category == AureaNexoAssetCategory.Architecture), 50);
            Assert.GreaterOrEqual(slots.Count(s => s.Category == AureaNexoAssetCategory.Ship), 5);
            Assert.GreaterOrEqual(slots.Count(s => s.Category == AureaNexoAssetCategory.Vehicle), 7);
            Assert.GreaterOrEqual(slots.Count(s => s.Category == AureaNexoAssetCategory.Tech), 18);
            Assert.AreEqual(2, slots.Count(s => s.Category == AureaNexoAssetCategory.Npc),
                "Apenas os 2 NPCs da praça externa devem permanecer fora dos prédios.");
            Assert.AreEqual(12, AureaNexoWorldData.GetInteriorHostNpcSpecs().Count,
                "Os 12 mercadores e oficiais devem estar exclusivamente nos interiores dos prédios.");
            Assert.GreaterOrEqual(slots.Count(s => s.Category == AureaNexoAssetCategory.Fauna), 16);
            Assert.GreaterOrEqual(slots.Count(s => s.Category == AureaNexoAssetCategory.Prop), 55);
            Assert.AreEqual(31, slots.Count(s => s.IsInteractable),
                "Estações externas interativas: 14 portas + 2 NPCs da praça + 8 waypoints + 7 terminais/monumentos não-mercantes.");
            Assert.GreaterOrEqual(slots.Count(s => s.SlotId.StartsWith("Door_") && s.IsInteractable), 14,
                "Todos os prédios funcionais e píeres devem possuir entradas 3D interativas dedicadas [F].");
        }

        [Test]
        public void WalkableFloor_ConnectsCentralPlazaSmoothlyToAllFourCardinalDistricts()
        {
            // Spawn na Praça Central
            float ySpawn = AureaNexoWorldData.SampleWalkableFloorY(AureaNexoWorldData.DefaultSpawnX, AureaNexoWorldData.DefaultSpawnZ, out bool okSpawn);
            Assert.IsTrue(okSpawn);
            Assert.AreEqual(0f, ySpawn, 0.01f);

            // Caminho contínuo Norte (Praça -> Ponte -> Rampa -> Cidadela +4.5m)
            for (float z = 12f; z <= 104f; z += 4f)
            {
                AureaNexoWorldData.SampleWalkableFloorY(0f, z, out bool ok);
                Assert.IsTrue(ok, $"Caminho Norte interrompido em z={z}");
            }
            Assert.AreEqual(4.5f, AureaNexoWorldData.SampleWalkableFloorY(0f, 100f, out _), 0.05f);

            // Caminho contínuo Leste (Docas +1.5m), Oeste (Liceu +2.5m), Sul (Contratos +2.5m)
            for (float x = 12f; x <= 176f; x += 4f)
                Assert.IsTrue(AureaNexoWorldData.SampleWalkableFloorY(x, 0f, out bool okE) >= 0f && okE, $"Caminho Leste interrompido em x={x}");
            for (float x = -12f; x >= -166f; x -= 4f)
            {
                if (Mathf.Abs(x - (-118f)) < 7.5f) continue; // plinto central da Esfera Celeste
                AureaNexoWorldData.SampleWalkableFloorY(x, 0f, out bool okW);
                Assert.IsTrue(okW, $"Caminho Oeste interrompido em x={x}");
            }
            for (float z = -12f; z >= -112f; z -= 4f)
            {
                AureaNexoWorldData.SampleWalkableFloorY(0f, z, out bool okS);
                Assert.IsTrue(okS, $"Caminho Sul interrompido em z={z}");
            }
        }

        [Test]
        public void WalkableFloor_ConnectsAllFourDiagonalStarDistrictsAndOuterCircularPromenade()
        {
            // 4 Avenidas Radiais Diagonais da Estrela (NE 45°, NW 135°, SW 225°, SE 315°)
            float[] diagAngles = { 45f, 135f, 225f, 315f };
            foreach (float deg in diagAngles)
            {
                float rad = deg * Mathf.Deg2Rad;
                for (float r = 14f; r <= 172f; r += 6f)
                {
                    float x = r * Mathf.Cos(rad);
                    float z = r * Mathf.Sin(rad);
                    float y = AureaNexoWorldData.SampleWalkableFloorY(x, z, out bool ok);
                    Assert.IsTrue(ok, $"Avenida Estelar {deg}° interrompida em r={r}");
                    Assert.GreaterOrEqual(y, 0f);
                }
            }

            // Grande Avenida Circular Externa (R = 172m, fora das aberturas dos píeres Leste e Observatório Oeste)
            for (int deg = 20; deg <= 165; deg += 15)
            {
                float rad = deg * Mathf.Deg2Rad;
                AureaNexoWorldData.SampleWalkableFloorY(172f * Mathf.Cos(rad), 172f * Mathf.Sin(rad), out bool okN);
                Assert.IsTrue(okN, $"Avenida Circular Norte interrompida em {deg}°");
                AureaNexoWorldData.SampleWalkableFloorY(172f * Mathf.Cos(-rad), 172f * Mathf.Sin(-rad), out bool okS);
                Assert.IsTrue(okS, $"Avenida Circular Sul interrompida em -{deg}°");
            }

            // Classificação correta dos 4 novos distritos estelares diagonais
            Assert.AreEqual(AureaNexoDistrict.BancoCofreQuantico, AureaNexoWorldData.ClassifyDistrict(83.4f, 83.4f));
            Assert.AreEqual(AureaNexoDistrict.BoticaReliquiasCosmicas, AureaNexoWorldData.ClassifyDistrict(-83.4f, 83.4f));
            Assert.AreEqual(AureaNexoDistrict.TavernaTermasImperiais, AureaNexoWorldData.ClassifyDistrict(-83.4f, -83.4f));
            Assert.AreEqual(AureaNexoDistrict.ForjaEstaleiroAether, AureaNexoWorldData.ClassifyDistrict(83.4f, -83.4f));
        }

        [Test]
        public void HubServices_BankApothecaryAndContracts_UseValidCatalogItems()
        {
            var bankRates = AureaNexoHubRules.BuildQuantumBankRates();
            Assert.AreEqual(4, bankRates.Count);
            foreach (var r in bankRates)
            {
                Assert.Greater(r.BundleAmount, 0);
                Assert.Greater(r.SellToBankSob, 0);
                Assert.Greater(r.BuyFromBankSob, r.SellToBankSob);
            }

            var apoth = AureaNexoHubRules.BuildCosmicApothecaryCatalog();
            Assert.GreaterOrEqual(apoth.Count, 8);
            foreach (var offer in apoth)
            {
                Assert.IsNotNull(ItemCatalog.Get(offer.ItemId), $"Item da Botica ausente no ItemCatalog: {offer.ItemId}");
                Assert.Greater(offer.PriceSob, 0);
            }

            var contracts = AureaNexoHubRules.BuildDefaultContracts();
            Assert.GreaterOrEqual(contracts.Count, 6);
        }

        [Test]
        public void SpaceFlightPhysics_ExposesAureaNexoOrbitalHubWithoutBreaking27BodiesCount()
        {
            var galaxy = new StarGalaxySystem(7742);
            var world = new SpaceFlightPhysicsWorld(galaxy, 7742);

            Assert.AreEqual(27, world.Bodies.Count, "Contagem canônica de 27 corpos planetários/estelar preservada.");
            Assert.GreaterOrEqual(world.OrbitalHubs.Count, 2, "Hubs orbitais incluem Planeta Confederado Galáctico (Áurea-Nexo) e a Nave-Mãe Planetária (Base Central).");
            var hub = world.GetBody(AureaNexoWorldData.HubBodyId);
            Assert.IsNotNull(hub);
            Assert.AreEqual(AureaNexoWorldData.HubBodyId, hub.BodyId);
            Assert.AreEqual(AureaNexoWorldData.ConfederatedPlanetNamePt, hub.Name);
            Assert.GreaterOrEqual(hub.SurfaceRadius, 800f, "Planeta Confederado Galáctico deve estar em escala planetária real (Super-Terra Ecumenópole ~873,6m).");
            Assert.Greater(hub.AtmosphereRadius, hub.SurfaceRadius);
            Assert.Greater(hub.DockingOrbitRadius, hub.AtmosphereRadius);
            Assert.IsTrue(StarMapAtlasRules.IsConfederatedCapitalPlanet(hub.BodyId));
            var descPt = StarMapAtlasRules.Describe(hub.BodyId, hub.Name, english: false);
            Assert.AreEqual(AureaNexoWorldData.ConfederatedPlanetNamePt, descPt.DisplayName);
            Assert.AreEqual("CAPITAL", descPt.ChapterLabel);
            Assert.IsTrue(world.TryFindBodyContainingPoint(hub.Position, out var solidHit) && solidHit.BodyId == hub.BodyId,
                "Rematerializar dentro do Planeta Confederado Galáctico deve ser detectado como corpo planetário sólido.");

            world.SpawnShipNearPlanet(AureaNexoWorldData.HubBodyId);
            Assert.AreEqual(AureaNexoWorldData.HubBodyId, world.SelectedTargetBodyId);
        }

        [Test]
        public void Resources_ContainAll6MasterTextures_BothBaseFbxs_Manifests_AndLoadingBanner()
        {
            string[] textures =
            {
                "Textures/AureaNexo/tex_floor_obsidian_gold_inlay",
                "Textures/AureaNexo/tex_wall_dark_imperial_stone",
                "Textures/AureaNexo/tex_trim_antique_gold_filigree",
                "Textures/AureaNexo/tex_energy_crystal_cyan_veins",
                "Textures/AureaNexo/tex_dome_cosmic_stained_glass",
                "Textures/AureaNexo/tex_floor_dock_heavy_metal",
                "Textures/AureaNexo/tex_floor_obsidian_gold_inlay_normal",
                "Textures/AureaNexo/tex_wall_dark_imperial_stone_normal",
                "Textures/AureaNexo/tex_trim_antique_gold_filigree_normal",
                "Textures/AureaNexo/tex_energy_crystal_cyan_veins_normal",
                "Textures/AureaNexo/tex_dome_cosmic_stained_glass_normal",
                "Textures/AureaNexo/tex_floor_dock_heavy_metal_normal",
                "Textures/UI/Loading/loading_aurea_nexo",
                "Textures/Planets/planet_confederado_galactico_albedo",
                "Textures/Planets/planet_confederado_galactico_emissive",
                "Textures/Planets/planet_confederado_galactico_normal",
                "Textures/Planets/planet_confederado_galactico_tex"
            };
            foreach (string t in textures)
                Assert.IsNotNull(Resources.Load<Texture2D>(t), $"Textura faltando em Resources: {t}");

            Assert.IsNotNull(Resources.Load<GameObject>(AureaNexoWorldData.OrbitalMacroModelPath), "FBX orbital macro faltando.");
            Assert.IsNotNull(Resources.Load<GameObject>(AureaNexoWorldData.CityBaseModelPath), "FBX cidade base faltando.");
            Assert.IsNotNull(Resources.Load<TextAsset>(AureaNexoWorldData.OrbitalMacroManifestPath), "Manifesto PBR orbital faltando.");
            Assert.IsNotNull(Resources.Load<TextAsset>(AureaNexoWorldData.CityBaseManifestPath), "Manifesto PBR cidade faltando.");
            Assert.IsNotNull(Resources.Load<TextAsset>(AureaNexoWorldData.AssetsMaterialManifestPath), "Manifesto PBR dos 62 assets 3D reais faltando.");
        }

        [Test]
        public void AssetLoader_PopulatesAllSlotsWithRealModelsAndPassesInteractableVisualGuard()
        {
            var host = new GameObject("TestAureaSlotsHost");
            try
            {
                var loader = new AureaNexoAssetSlotLoader();
                var report = loader.PopulateSlots(host.transform, AureaNexoWorldData.GetCityAssetSlots(), addColliders: false);
                Assert.AreEqual(AureaNexoWorldData.GetCityAssetSlots().Count, report.Slots.Count);
                Assert.AreEqual(0, report.ProxyActiveCount, "Todos os slots da capital devem carregar modelos 3D reais (zero proxies).");

                foreach (var s in report.Slots)
                {
                    if (!s.Spec.IsInteractable) continue;
                    var renderers = s.RootObject.GetComponentsInChildren<Renderer>(true);
                    Assert.Greater(renderers.Length, 0, $"Slot interativo sem Renderer 3D: {s.Spec.SlotId}");
                    Assert.Less(s.Spec.ExpectedSizeX, 30f, $"Slot interativo excede limite horizontal de 30m do InteractableVisualGuard: {s.Spec.SlotId}");
                    Assert.Less(s.Spec.ExpectedSizeZ, 30f, $"Slot interativo excede limite horizontal de 30m do InteractableVisualGuard: {s.Spec.SlotId}");
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void ContractValidation_BlocksPrematureTurnIn_AndConsumesCostsWhenMet()
        {
            var contracts = AureaNexoHubRules.BuildDefaultContracts();
            Assert.GreaterOrEqual(contracts.Count, 6);
            foreach (var c in contracts)
            {
                int totalReqs = (c.RequiredItems?.Count ?? 0)
                    + (c.RequiredResources?.Count ?? 0)
                    + (c.RequiredVisits?.Count ?? 0)
                    + (c.RequiredKills?.Count ?? 0);
                Assert.GreaterOrEqual(totalReqs, 1, $"Contrato {c.ContractId} deve possuir pelo menos 1 requisito real.");
            }

            // 1) Item delivery contract (ore_crystal x3)
            var supply = contracts.First(c => c.ContractId == "ctr_aurea_crystal_supply");
            var unaccepted = AureaNexoHubRules.EvaluateContractCompletion(supply, new PlanetDiscover.Core.World.AureaNexoContractProgressSnapshot
            {
                LeaderLevel = 5,
                IsAccepted = false,
                GetItemCount = _ => 10
            });
            Assert.IsFalse(unaccepted.CanComplete);
            Assert.AreEqual(AureaNexoContractValidationStatus.NotAccepted, unaccepted.Status);

            supply.Accepted = true;
            var missingItem = AureaNexoHubRules.EvaluateContractCompletion(supply, new AureaNexoContractProgressSnapshot
            {
                LeaderLevel = 5,
                IsAccepted = true,
                GetItemCount = _ => 2
            });
            Assert.IsFalse(missingItem.CanComplete);
            Assert.AreEqual(AureaNexoContractValidationStatus.MissingItems, missingItem.Status);
            Assert.AreEqual(1, missingItem.MissingRequirements.Count);

            var ready = AureaNexoHubRules.EvaluateContractCompletion(supply, new AureaNexoContractProgressSnapshot
            {
                LeaderLevel = 5,
                IsAccepted = true,
                GetItemCount = id => id == "ore_crystal" ? 3 : 0
            });
            Assert.IsTrue(ready.CanComplete);
            Assert.AreEqual(AureaNexoContractValidationStatus.Ready, ready.Status);

            int deductedCrystals = 0;
            AureaNexoHubRules.ConsumeContractTurnInCosts(supply,
                (id, qty) => { if (id == "ore_crystal") deductedCrystals += qty; },
                null);
            Assert.AreEqual(3, deductedCrystals);

            // 2) Hunt + visit contract (Khar-Dun)
            var hunt = contracts.First(c => c.ContractId == "ctr_aurea_khardun_patrol");
            hunt.Accepted = true;
            var lowLv = AureaNexoHubRules.EvaluateContractCompletion(hunt, new AureaNexoContractProgressSnapshot
            {
                LeaderLevel = 1,
                IsAccepted = true,
                HasVisitedPlanet = _ => false,
                GetKillCountForPlanet = _ => 0
            });
            Assert.IsFalse(lowLv.CanComplete);
            Assert.AreEqual(AureaNexoContractValidationStatus.LevelTooLow, lowLv.Status);
            Assert.AreEqual(3, lowLv.MissingRequirements.Count);

            var bestiary = new PlanetDiscover.Core.Monsters.BestiaryDiscoveryState();
            bestiary.RecordKill("khardun_scout_weak", 1);
            bestiary.RecordKill("khardun_scout_strong", 1);
            int kdKills = AureaNexoHubRules.CountBestiaryKillsForPlanet(bestiary, "planet_khardun");
            Assert.AreEqual(2, kdKills);

            var huntReady = AureaNexoHubRules.EvaluateContractCompletion(hunt, new AureaNexoContractProgressSnapshot
            {
                LeaderLevel = 5,
                IsAccepted = true,
                HasVisitedPlanet = pid => pid == "planet_khardun",
                GetKillCountForPlanet = pid => AureaNexoHubRules.CountBestiaryKillsForPlanet(bestiary, pid)
            });
            Assert.IsTrue(huntReady.CanComplete);

            // 3) Resource + item contract (Forja Aether)
            var forge = contracts.First(c => c.ContractId == "ctr_aurea_aether_conduits");
            forge.Accepted = true;
            var missingRes = AureaNexoHubRules.EvaluateContractCompletion(forge, new AureaNexoContractProgressSnapshot
            {
                LeaderLevel = 5,
                IsAccepted = true,
                GetItemCount = id => id == "ore_iron" ? 3 : 0,
                GetResourceCount = _ => 4
            });
            Assert.IsFalse(missingRes.CanComplete);
            Assert.AreEqual(AureaNexoContractValidationStatus.MissingResources, missingRes.Status);
            int deductedMetals = 0;
            AureaNexoHubRules.ConsumeContractTurnInCosts(forge, null, (res, delta) => { if (res == AureaNexoBankResourceKind.Metals) deductedMetals += delta; return true; });
            Assert.AreEqual(-10, deductedMetals);
        }

        [Test]
        public void ContractBoardRefresh_EnforcesCooldownAndDailyCap()
        {
            var state = new AureaNexoContractBoardRefreshState();
            long t0 = new System.DateTimeOffset(2026, 12, 27, 10, 0, 0, System.TimeSpan.Zero).ToUnixTimeSeconds();

            Assert.IsTrue(AureaNexoHubRules.TryConsumeContractBoardRefresh(state, t0, out long rem1, out bool cap1));
            Assert.AreEqual(AureaNexoHubRules.ContractBoardRefreshCooldownSeconds, rem1);
            Assert.IsFalse(cap1);

            // Immediate retry blocked by cooldown
            Assert.IsFalse(AureaNexoHubRules.TryConsumeContractBoardRefresh(state, t0 + 60, out long remWait, out bool capWait));
            Assert.AreEqual(AureaNexoHubRules.ContractBoardRefreshCooldownSeconds - 60, remWait);
            Assert.IsFalse(capWait);

            // Refresh #2 and #3 after cooldown pass
            Assert.IsTrue(AureaNexoHubRules.TryConsumeContractBoardRefresh(state, t0 + 1800, out _, out bool cap2));
            Assert.IsFalse(cap2);
            Assert.IsTrue(AureaNexoHubRules.TryConsumeContractBoardRefresh(state, t0 + 3600, out _, out bool cap3));
            Assert.IsTrue(cap3);

            // Refresh #4 same UTC day blocked by daily cap even after cooldown
            Assert.IsFalse(AureaNexoHubRules.CanRefreshContractBoard(state, t0 + 7200, out long remCap, out bool capHit));
            Assert.IsTrue(capHit);
            Assert.Greater(remCap, 0);

            // Next UTC day resets cap
            long nextDay = t0 + 86400;
            Assert.IsTrue(AureaNexoHubRules.TryConsumeContractBoardRefresh(state, nextDay, out _, out bool capNextDay));
            Assert.IsFalse(capNextDay);
        }

        [Test]
        public void PrismaticExchange_Provides24PointHistory_AndSafeBatchMath()
        {
            var galaxy = new StarGalaxySystem(7742);
            var quotesA = AureaNexoHubRules.BuildExchangeQuotes(galaxy, 14);
            var quotesB = AureaNexoHubRules.BuildExchangeQuotes(galaxy, 14);
            Assert.GreaterOrEqual(quotesA.Count, 7);

            for (int i = 0; i < quotesA.Count; i++)
            {
                var qa = quotesA[i];
                var qb = quotesB[i];
                Assert.AreEqual(AureaNexoHubRules.ExchangeHistoryPointCount, qa.PriceHistorySob.Count);
                Assert.AreEqual(24, qa.PriceHistorySob.Count);
                Assert.LessOrEqual(qa.HistoryMinSob, qa.HistoryMaxSob);
                CollectionAssert.AreEqual(qa.PriceHistorySob, qb.PriceHistorySob, $"Serie 24h deve ser deterministica para {qa.ItemId}.");
                foreach (int px in qa.PriceHistorySob)
                    Assert.GreaterOrEqual(px, 10);
            }

            var q = quotesA[0];
            var buy1 = AureaNexoHubRules.CalculateBatchBuy(q, 1, q.BuyPriceSob * 6);
            Assert.IsTrue(buy1.Allowed);
            Assert.AreEqual(q.BuyPriceSob, buy1.TotalSob);

            var buy5 = AureaNexoHubRules.CalculateBatchBuy(q, 5, q.BuyPriceSob * 6);
            Assert.IsTrue(buy5.Allowed);
            Assert.AreEqual(q.BuyPriceSob * 5, buy5.TotalSob);

            var buy10 = AureaNexoHubRules.CalculateBatchBuy(q, 10, q.BuyPriceSob * 6);
            Assert.IsFalse(buy10.Allowed);
            Assert.AreEqual("insufficient_sob", buy10.FailReasonKey);

            var buyMax = AureaNexoHubRules.CalculateMaxBatchBuy(q, q.BuyPriceSob * 6 + 7);
            Assert.IsTrue(buyMax.Allowed);
            Assert.AreEqual(6, buyMax.Quantity);
            Assert.AreEqual(q.BuyPriceSob * 6, buyMax.TotalSob);

            var buyZero = AureaNexoHubRules.CalculateBatchBuy(q, 0, 100000);
            Assert.IsFalse(buyZero.Allowed);

            var overflowBuy = AureaNexoHubRules.CalculateBatchBuy(q, int.MaxValue, int.MaxValue);
            Assert.IsFalse(overflowBuy.Allowed);
            Assert.AreEqual(int.MaxValue, overflowBuy.TotalSob);

            var sellMax = AureaNexoHubRules.CalculateMaxBatchSell(q, 8);
            Assert.IsTrue(sellMax.Allowed);
            Assert.AreEqual(8, sellMax.Quantity);
            Assert.AreEqual(q.SellPriceSob * 8, sellMax.TotalSob);

            var sellTooMany = AureaNexoHubRules.CalculateBatchSell(q, 9, 8);
            Assert.IsFalse(sellTooMany.Allowed);
            Assert.AreEqual("insufficient_stock", sellTooMany.FailReasonKey);
        }

        [Test]
        public void LocalizationCatalog_All7Languages_ReturnNonEmptyZeroEmojiStrings()
        {
            var langs = PlanetDiscover.Core.AureaNexoLocalizationCatalog.AllLanguages;
            Assert.AreEqual(7, langs.Count);
            Assert.IsTrue(PlanetDiscover.Core.AureaNexoLocalizationCatalog.RequiresUnicodeFallbackFont(PlanetDiscover.Core.GameLanguage.CH));
            Assert.IsTrue(PlanetDiscover.Core.AureaNexoLocalizationCatalog.RequiresUnicodeFallbackFont(PlanetDiscover.Core.GameLanguage.AR));
            Assert.IsFalse(PlanetDiscover.Core.AureaNexoLocalizationCatalog.RequiresUnicodeFallbackFont(PlanetDiscover.Core.GameLanguage.EN));

            var contracts = AureaNexoHubRules.BuildDefaultContracts();
            var quotes = AureaNexoHubRules.BuildExchangeQuotes(null, 12);
            var apoth = AureaNexoHubRules.BuildCosmicApothecaryCatalog();
            var bank = AureaNexoHubRules.BuildQuantumBankRates();
            var factions = AureaNexoHubRules.BuildConclaveFactionBriefs();

            foreach (var lang in langs)
            {
                var samples = new List<string>
                {
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetDistrictBannerSubtitle(lang),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetTruceNoticeTitle(lang),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetTruceNoticeBody(lang),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetHolsteredWeaponBadge(lang),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetTruceCombatSuppressedToast(lang),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetExchangeModalTitle(lang),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetExchangeHeader(lang, 500),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetExchangeHistoryLabel(lang),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetExchangeBatchLabel(lang, 1, false),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetExchangeBatchLabel(lang, 10, true),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetBankModalTitle(lang),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetBankHeader(lang, 100, 50, 10, 20, 30),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetApothecaryModalTitle(lang),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetApothecaryHeader(lang, 200),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetContractsModalTitle(lang),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetContractRenewButton(lang),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetContractRenewCooldownButton(lang, "15:00"),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetContractRenewCapReachedButton(lang, 3, 3),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetContractRenewedToast(lang),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetConclaveModalTitle(lang),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetConclaveIntro(lang),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetTavernModalTitle(lang),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetTavernBody(lang, 4),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetLyceumModalTitle(lang),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetLyceumBody(lang, 11, 20),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetFastTravelModalTitle(lang),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetFastTravelBody(lang, 200, 200, 40),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetMotherShipTravelToAureaNexoButton(lang),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetMotherShipTravelToAureaNexoHint(lang),
                    PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetModalCloseButton(lang),
                };

                foreach (AureaNexoDistrict d in System.Enum.GetValues(typeof(AureaNexoDistrict)))
                {
                    samples.Add(AureaNexoWorldData.GetDistrictDisplayName(d, lang));
                    samples.Add(PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetDistrictSubtitle(d, lang));
                }
                foreach (AureaNexoStationKind k in System.Enum.GetValues(typeof(AureaNexoStationKind)))
                {
                    if (k == AureaNexoStationKind.None || k == AureaNexoStationKind.NpcDialogue) continue;
                    string tag = AureaNexoHubRules.GetShortStationTag(k, lang);
                    Assert.AreEqual(PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetShortStationTag(k, lang), tag);
                    samples.Add(tag);
                }
                foreach (AureaNexoContractValidationStatus st in System.Enum.GetValues(typeof(AureaNexoContractValidationStatus)))
                {
                    if (st == AureaNexoContractValidationStatus.Ready) continue;
                    samples.Add(PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetContractValidationError(lang, st));
                }
                foreach (var q in quotes)
                    samples.Add(PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetExchangeCommodityName(q.ItemId, lang));
                foreach (var a in apoth)
                {
                    samples.Add(PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetApothecaryItemName(a.ItemId, lang));
                    samples.Add(PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetApothecaryItemBenefit(a.ItemId, lang));
                }
                foreach (var b in bank)
                    samples.Add(PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetBankResourceName(b.Resource, lang));
                foreach (var c in contracts)
                {
                    samples.Add(PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetContractTitle(c.ContractId, lang));
                    samples.Add(PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetContractDescription(c.ContractId, lang));
                }
                foreach (var f in factions)
                {
                    samples.Add(PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetFactionName(f.Faction, lang));
                    samples.Add(PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetFactionSeat(f.Faction, lang));
                    samples.Add(PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetFactionSpecialty(f.Faction, lang));
                }

                foreach (string str in samples)
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(str), $"Texto vazio em {lang}.");
                    for (int i = 0; i < str.Length; i++)
                    {
                        int cp = char.IsHighSurrogate(str, i) && i + 1 < str.Length
                            ? char.ConvertToUtf32(str, i++)
                            : str[i];
                        Assert.IsFalse(cp >= 0x1F000 || cp == 0xFE0F
                            || (cp >= 0x2300 && cp <= 0x23FF)
                            || (cp >= 0x2600 && cp <= 0x26FF)
                            || (cp >= 0x2700 && cp <= 0x27BF)
                            || (cp >= 0x27F0 && cp <= 0x27FF)
                            || (cp >= 0x2900 && cp <= 0x2BFF)
                            || cp == 0x2190 || cp == 0x2192 || cp == 0x25B6 || cp == 0x25BE || cp == 0x00D7,
                            $"Glifo/emoji proibido U+{cp:X4} encontrado em {lang}: '{str}'");
                    }
                }
            }
        }

        [Test]
        public void LayoutClearance_DiagonalCorridorsUnobstructed_SpacingGenerous_AndQuartersEnriched()
        {
            var slots = AureaNexoWorldData.GetCityAssetSlots();
            var byId = slots.ToDictionary(s => s.SlotId);

            // 4 District Fountains must be off diagonal center axis and on walkable floor
            var ftnAngles = new (string id, float deg)[]
            {
                ("Prop_DistrictFountain_NE", 45f),
                ("Prop_DistrictFountain_NW", 135f),
                ("Prop_DistrictFountain_SW", 225f),
                ("Prop_DistrictFountain_SE", 315f),
            };
            foreach (var f in ftnAngles)
            {
                var slot = byId[f.id];
                float rad = f.deg * Mathf.Deg2Rad;
                float ca = Mathf.Cos(rad), sa = Mathf.Sin(rad);
                float perp = Mathf.Abs(-slot.PosX * sa + slot.PosZ * ca);
                Assert.GreaterOrEqual(perp, 10f, $"{f.id} ainda obstrui eixo central da avenida diagonal (perp={perp:F2}m).");
                float fy = AureaNexoWorldData.SampleWalkableFloorY(slot.PosX, slot.PosZ, out bool ok);
                Assert.IsTrue(ok, $"{f.id} deve estar sobre piso caminhavel.");
                Assert.AreEqual(2.0f, fy, 0.05f);
            }

            // Tight spacing fixes >= 10m center-to-center
            float DistXZ(string a, string b)
            {
                var sa = byId[a]; var sb = byId[b];
                return Mathf.Sqrt((sa.PosX - sb.PosX) * (sa.PosX - sb.PosX) + (sa.PosZ - sb.PosZ) * (sa.PosZ - sb.PosZ));
            }
            Assert.GreaterOrEqual(DistXZ("Prop_DistrictFountain_SW", "Bld_MarketStall_SW_01"), 10f);
            Assert.GreaterOrEqual(DistXZ("Prop_DistrictFountain_NW", "Bld_MarketStall_NW_01"), 10f);
            Assert.GreaterOrEqual(DistXZ("Tech_Bank_HoloConsole_NE", "Door_Entrance_Quantum_Bank"), 10f);
            Assert.GreaterOrEqual(DistXZ("Tech_Apothecary_AlchemyBasin", "Door_Entrance_Cosmic_Apothecary"), 10f);

            // All 24 residential quarter props walkable, inside outer ring, and clear of houses
            var quarterProps = slots.Where(s => s.SlotId.StartsWith("Prop_Quarter_")).ToList();
            var quarterHouses = slots.Where(s => s.SlotId.StartsWith("Bld_Quarter_")).ToList();
            Assert.AreEqual(24, quarterProps.Count);
            foreach (var p in quarterProps)
            {
                float r = Mathf.Sqrt(p.PosX * p.PosX + p.PosZ * p.PosZ);
                Assert.Less(r, AureaNexoWorldData.OuterRingMinRadius, $"{p.SlotId} ultrapassou o anel externo.");
                float fy = AureaNexoWorldData.SampleWalkableFloorY(p.PosX, p.PosZ, out bool ok);
                Assert.IsTrue(ok, $"{p.SlotId} fora do piso caminhavel.");
                Assert.AreEqual(1.82f, fy, 0.05f);
                foreach (var h in quarterHouses)
                {
                    float d = Mathf.Sqrt((p.PosX - h.PosX) * (p.PosX - h.PosX) + (p.PosZ - h.PosZ) * (p.PosZ - h.PosZ));
                    Assert.GreaterOrEqual(d, 15f, $"{p.SlotId} muito perto de {h.SlotId} ({d:F2}m).");
                }
            }
        }

        [Test]
        public void DistrictLandmarksAndNpcs_UseDistinctModels_And14NpcsSpan8UniqueModels()
        {
            var slots = AureaNexoWorldData.GetCityAssetSlots();
            var byId = slots.ToDictionary(s => s.SlotId);

            // 4 formerly cloned district buildings now use 4 distinct hero landmark FBXs
            string[] heroLandmarkSlots =
            {
                "Bld_Conclave_Citadel",
                "Bld_Chamber_Contracts_Hall",
                "Bld_Hydro_Aether_Forge_SE",
                "Bld_Grand_Emporium_East",
                "Bld_Prismatic_Exchange_East",
                "Bld_Quantum_Bank_NE",
                "Bld_Imperial_Tavern_SW",
            };
            var landmarkModels = heroLandmarkSlots.Select(id => byId[id].AssetFileName).ToList();
            Assert.AreEqual(heroLandmarkSlots.Length, landmarkModels.Distinct().Count(),
                "Todos os predios monumentais/clonados devem usar FBXs distintos: " + string.Join(", ", landmarkModels));
            Assert.AreEqual("building_grand_emporium_hall", byId["Bld_Grand_Emporium_East"].AssetFileName);
            Assert.AreEqual("building_prismatic_exchange_spire", byId["Bld_Prismatic_Exchange_East"].AssetFileName);
            Assert.AreEqual("building_quantum_bank_vault", byId["Bld_Quantum_Bank_NE"].AssetFileName);
            Assert.AreEqual("building_imperial_tavern_salon", byId["Bld_Imperial_Tavern_SW"].AssetFileName);
            Assert.AreEqual("tech_quantum_vault_terminal", byId["Tech_Bank_HoloConsole_NE"].AssetFileName);
            Assert.AreEqual("tech_apothecary_aether_cauldron", byId["Tech_Apothecary_AlchemyBasin"].AssetFileName);

            // 2 exterior plaza NPCs + 12 interior host NPCs = 14 NPCs spanning 14 distinct FBX models
            var exteriorNpcs = slots.Where(s => s.Category == AureaNexoAssetCategory.Npc).ToList();
            var interiorNpcs = AureaNexoWorldData.GetInteriorHostNpcSpecs();
            Assert.AreEqual(2, exteriorNpcs.Count);
            Assert.AreEqual(12, interiorNpcs.Count);
            CollectionAssert.AreEquivalent(
                new[] { "Npc_Plaza_Guide_E", "Npc_Plaza_Sentinel_N" },
                exteriorNpcs.Select(n => n.SlotId).ToList(),
                "Apenas Npc_Plaza_Guide_E e Npc_Plaza_Sentinel_N devem permanecer na praça externa.");

            var npcs = exteriorNpcs.Concat(interiorNpcs).ToList();
            Assert.AreEqual(14, npcs.Count);
            Assert.AreEqual(14, npcs.Select(n => n.SlotId).Distinct(System.StringComparer.OrdinalIgnoreCase).Count(),
                "Zero duplicidade entre NPCs externos e internos.");
            var npcGroups = npcs.GroupBy(n => n.AssetFileName).ToList();
            Assert.AreEqual(14, npcGroups.Count, "Os 14 NPCs de Aurea-Nexo devem usar 14 modelos 3D distintos.");
            foreach (var g in npcGroups)
                Assert.LessOrEqual(g.Count(), 2, $"Modelo NPC {g.Key} repetido demais ({g.Count()}x).");
        }
    }
}


