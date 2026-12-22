using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valida o sistema completo de:
    /// 1) 100% dos itens em 3D (modelo real quando presente, mock 3D procedural quando ainda não existe);
    /// 2) Drops físicos 3D no chão (apenas XP vai direto; SOB + itens caem no chão e só entram na bolsa/carteira ao coletar);
    /// 3) Pilhas dinâmicas de moedas SOB 3D escalando monotonicamente conforme a quantia dropada pelo monstro;
    /// 4) Conformidade obrigatória com <see cref="IWorldInteractable"/> e <see cref="InteractableVisualGuard"/>;
    /// 5) Moeda oficial renomeada para "SOB".
    /// </summary>
    public class WorldLootDropAnd3DItemsTests
    {
        [TearDown]
        public void TearDown()
        {
            Item3DModelResolver.ClearCache();
            var mgr = WorldLootDropManager.FindForScene(SceneManager.GetActiveScene());
            if (mgr != null)
            {
                mgr.ClearAllDrops();
                Object.DestroyImmediate(mgr.gameObject);
            }
        }

        [Test]
        public void EveryCatalogItem_ResolvesTo3D_RealOrProceduralMock()
        {
            Item3DModelResolver.ClearCache();
            int total = 0;
            int realCount = 0;
            int mockCount = 0;

            foreach (var def in ItemCatalog.All)
            {
                total++;
                Assert.IsTrue(Item3DModelResolver.TryResolve(def, out var resolved),
                    $"Item '{def.Id}' deveria resolver para 3D (real ou mock).");
                Assert.IsTrue(resolved.IsValid, def.Id);
                if (resolved.HasRealAsset) realCount++;
                else
                {
                    mockCount++;
                    Assert.IsTrue(resolved.IsProceduralMock, def.Id);
                }
            }

            Assert.Greater(total, 200, "Catálogo deve conter centenas de itens.");
            Assert.Greater(realCount, 75, "Armas, pets e cristais com FBX devem continuar usando seus modelos 3D reais.");
            Assert.Greater(mockCount, 100, "Itens sem FBX próprio devem cair automaticamente no Mock 3D procedural.");
        }

        [Test]
        public void ProceduralMocks_BuildRenderableVisualsPassingVisualGuard_ForEveryMockShape()
        {
            var sampleIds = new[]
            {
                "pot_heal", "pot_mana", "arm_t1_traje_orbital", "elm_t1_visor_tatico",
                "luv_t1_luvas_taticas", "cal_t1_calcas_reforcadas", "bot_t1_botas_campo",
                "ane_t1_anel_estelar", "col_t1_colar_solar", "res_metals",
                "seed_turnip", "food_travel_ration", "gem_rubi_t1"
            };

            foreach (string id in sampleIds)
            {
                var def = ItemCatalog.Get(id);
                var go = Item3DModelResolver.InstantiateItemVisual(def, id, null, out var resolved);
                try
                {
                    Assert.IsNotNull(go, id);
                    Assert.IsTrue(resolved.IsValid, id);
                    var check = InteractableVisualGuard.CheckOwnVisual(go, requireActive: false);
                    Assert.IsTrue(check.Ok, $"Mock 3D de '{id}' reprovou no InteractableVisualGuard: {check.Reason}");
                }
                finally
                {
                    if (go != null) Object.DestroyImmediate(go);
                }
            }
        }

        [Test]
        public void SobCoinPilePlan_ScalesMonotonicallyWithAmount_FromSingleCoinToDragonMountain()
        {
            Assert.LessOrEqual(WorldLootDropRules.StandardCoinDiameterMeters, 0.07f,
                "A moeda SOB deve ter tamanho real de moeda (~5,8 cm), nunca tamanho de prato.");

            int[] amounts = { 1, 5, 15, 25, 80, 150, 249, 250, 500, 750, 1200, 1500, 2500, 4000, 10000 };
            int prevCoins = 0;
            float prevRadius = 0f;
            float prevHeight = 0f;

            for (int i = 0; i < amounts.Length; i++)
            {
                var plan = WorldLootDropRules.BuildSobCoinPilePlan(amounts[i], seed: 42);
                Assert.AreEqual(amounts[i], plan.SobAmount);
                Assert.AreEqual(plan.CoinCount, plan.Coins.Length);
                Assert.GreaterOrEqual(plan.CoinCount, prevCoins,
                    $"Quantia maior ({amounts[i]} SOB) não pode gerar menos moedas que a anterior.");
                Assert.GreaterOrEqual(plan.FootprintRadiusMeters + 0.015f, prevRadius,
                    $"Quantia maior ({amounts[i]} SOB) não pode encolher significativamente a pilha.");
                Assert.GreaterOrEqual(plan.PileHeightMeters + 0.008f, prevHeight,
                    $"Quantia maior ({amounts[i]} SOB) não pode achatar a pilha.");
                Assert.LessOrEqual(plan.CoinCount, WorldLootDropRules.MaxCoinsPerPile);
                Assert.GreaterOrEqual(plan.AnimationWaveCount, 1);
                Assert.LessOrEqual(plan.AnimationWaveCount, WorldLootDropRules.MaxStackingWaves);

                for (int c = 0; c < plan.Coins.Length; c++)
                {
                    var coin = plan.Coins[c];
                    Assert.AreEqual(1f, coin.Scale, 0.001f, "Todas as moedas devem manter escala real 1:1.");
                    Assert.GreaterOrEqual(coin.Y, WorldLootDropRules.StandardCoinThicknessMeters * 0.45f,
                        "Nenhuma moeda pode afundar abaixo do piso y=0.");
                    Assert.LessOrEqual(Mathf.Abs(coin.PitchDeg), 36f,
                        "Inclinação de repouso da moeda deve permanecer fisicamente estável.");
                    Assert.GreaterOrEqual(coin.StackLayer, 0);
                    Assert.Less(coin.StackLayer, plan.AnimationWaveCount);
                }

                prevCoins = plan.CoinCount;
                prevRadius = plan.FootprintRadiusMeters;
                prevHeight = plan.PileHeightMeters;
            }

            // Faixas oficiais: <=250 monte de moedas, 250+ morrinho, 750+ morrinho maior, 1500+ monte maior, 3000+ montanha
            Assert.AreEqual(1, WorldLootDropRules.BuildSobCoinPilePlan(1).CoinCount);
            Assert.AreEqual(5, WorldLootDropRules.BuildSobCoinPilePlan(5).CoinCount);
            Assert.AreEqual(SobCoinPileTier.SingleCoin, WorldLootDropRules.ResolvePileTier(10));
            Assert.AreEqual(SobCoinPileTier.Handful, WorldLootDropRules.ResolvePileTier(150));
            Assert.AreEqual(SobCoinPileTier.Handful, WorldLootDropRules.ResolvePileTier(249));
            Assert.AreEqual(SobCoinPileTier.SmallMound, WorldLootDropRules.ResolvePileTier(250));
            Assert.AreEqual(SobCoinPileTier.RichPile, WorldLootDropRules.ResolvePileTier(750));
            Assert.AreEqual(SobCoinPileTier.TreasureHoard, WorldLootDropRules.ResolvePileTier(1500));
            Assert.AreEqual(SobCoinPileTier.DragonMountain, WorldLootDropRules.ResolvePileTier(3000));

            var p150 = WorldLootDropRules.BuildSobCoinPilePlan(150, 42);
            var p250 = WorldLootDropRules.BuildSobCoinPilePlan(250, 42);
            var p750 = WorldLootDropRules.BuildSobCoinPilePlan(750, 42);
            var p1500 = WorldLootDropRules.BuildSobCoinPilePlan(1500, 42);
            var p4000 = WorldLootDropRules.BuildSobCoinPilePlan(4000, 42);

            Assert.Greater(p250.CoinCount, p150.CoinCount);
            Assert.Greater(p750.CoinCount, p250.CoinCount);
            Assert.Greater(p1500.CoinCount, p750.CoinCount);
            Assert.Greater(p4000.CoinCount, p1500.CoinCount);
            Assert.Greater(p1500.PileHeightMeters, p250.PileHeightMeters,
                "Monte de 1500+ SOB deve ser visivelmente mais alto que o morrinho de 250 SOB.");
            Assert.Greater(p4000.TallestStackCoins, p250.TallestStackCoins,
                "Coluna central empilhada deve crescer conforme sobe a quantia de SOB.");
        }

        [Test]
        public void SobCoin3DAsset_LoadsRealFbxWith1KPbrTextures_AndBuildsCombinedWaveMound()
        {
            Item3DMockFactory.ClearCaches();
            Assert.IsTrue(Item3DMockFactory.TryLoadRealSobCoinPrefab(out var coinPrefab, out var coinPath),
                "A moeda 3D oficial Resources/Models/Currency/sob_coin.fbx deve carregar.");
            Assert.IsNotNull(coinPrefab);
            StringAssert.Contains("sob_coin", coinPath);

            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/Currency/sob_coin_albedo"), "Falta sob_coin_albedo.");
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/Currency/sob_coin_normal"), "Falta sob_coin_normal.");
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/Currency/sob_coin_metallic"), "Falta sob_coin_metallic.");
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/Currency/sob_coin_emissive"), "Falta sob_coin_emissive.");

            var mgr = WorldLootDropManager.EnsureForScene(SceneManager.GetActiveScene());
            var drops = mgr.SpawnMonsterLootDrops(new Vector3(2f, 0f, 2f), sobAmount: 1500, itemDrops: null);
            Assert.AreEqual(1, drops.Count);

            var mound = drops[0];
            Assert.IsTrue(mound.UsedRealSobCoinAsset, "O morro de SOB deve usar o modelo 3D real sob_coin.fbx.");
            Assert.AreEqual(SobCoinPileTier.TreasureHoard, mound.PilePlan.Tier);
            Assert.GreaterOrEqual(mound.PilePlan.CoinCount, 180);

            var renderers = mound.ModelRoot.GetComponentsInChildren<MeshRenderer>(true);
            Assert.GreaterOrEqual(renderers.Length, 1);
            Assert.LessOrEqual(renderers.Length, WorldLootDropRules.MaxStackingWaves,
                "As 180+ moedas devem ser combinadas por onda de empilhamento (<= 6 draw calls).");

            var check = InteractableVisualGuard.CheckOwnVisual(mound.gameObject, requireActive: false);
            Assert.IsTrue(check.Ok, $"Morro 3D de 1500 SOB reprovou no InteractableVisualGuard: {check.Reason}");
        }

        [Test]
        public void WorldLootDrops_StayOnGroundUntilCollected_PassVisualGuard_AndRespectFullInventory()
        {
            var session = new GameSession(5050);
            int goldBefore = session.Inventory.Gold;
            int potBefore = session.Inventory.GetCount("pot_heal");

            var mgr = WorldLootDropManager.EnsureForScene(SceneManager.GetActiveScene());
            var rolled = new List<RolledDropResult>
            {
                new RolledDropResult { ItemId = "pot_heal", Quantity = 2, RarityTier = EquipmentRarityTier.Normal },
                new RolledDropResult { ItemId = "w2m_t1_machado_orbital", Quantity = 1, RarityTier = EquipmentRarityTier.Normal }
            };

            var spawned = mgr.SpawnMonsterLootDrops(new Vector3(4f, 0f, 4f), sobAmount: 820, itemDrops: rolled);
            Assert.AreEqual(3, spawned.Count, "1 pilha de SOB + 2 itens 3D devem cair no chão.");

            // NADA foi creditado direto antes de coletar!
            Assert.AreEqual(goldBefore, session.Inventory.Gold, "SOB deve cair no chão e só creditar ao coletar.");
            Assert.AreEqual(potBefore, session.Inventory.GetCount("pot_heal"), "Item deve cair no chão e só entrar na bolsa ao coletar.");

            // Todos implementam IWorldInteractable e passam no InteractableVisualGuard
            for (int i = 0; i < spawned.Count; i++)
            {
                var d = spawned[i];
                Assert.IsInstanceOf<IWorldInteractable>(d);
                var check = InteractableVisualGuard.CheckOwnVisual(d.gameObject, requireActive: false);
                Assert.IsTrue(check.Ok, $"Drop 3D '{d.name}' reprovou no InteractableVisualGuard: {check.Reason}");
                var col = d.GetComponent<SphereCollider>();
                Assert.IsNotNull(col);
                Assert.IsTrue(col.isTrigger, "Collider do drop deve ser trigger para não travar o movimento do herói.");
            }

            // Pilha de SOB deve formar morrinho maior (tier RichPile para 820 SOB -> 120+ moedas reais empilhadas)
            var sobDrop = spawned[0];
            Assert.AreEqual(WorldLootKind.SobCoins, sobDrop.Kind);
            Assert.AreEqual(SobCoinPileTier.RichPile, sobDrop.PilePlan.Tier);
            Assert.GreaterOrEqual(sobDrop.PilePlan.CoinCount, 118);
            StringAssert.Contains("SOB", sobDrop.BuildPromptText(GameLanguage.BR));

            // Coleta pilha de SOB -> credita exatamente 820 SOB
            Assert.IsTrue(mgr.TryCollect(sobDrop, session, collectorTransform: null));
            Assert.AreEqual(goldBefore + 820, session.Inventory.Gold);

            // Coleta poção -> entra no inventário
            Assert.IsTrue(mgr.TryCollect(spawned[1], session, collectorTransform: null));
            Assert.AreEqual(potBefore + 2, session.Inventory.GetCount("pot_heal"));

            // Inventário cheio -> item permanece seguro no chão sem ser destruído
            session.Inventory.MaxWeight = 0.01f;
            string toast = null;
            Assert.IsFalse(mgr.TryCollect(spawned[2], session, collectorTransform: null, onToast: m => toast = m));
            Assert.IsTrue(spawned[2].CanCollect, "Com inventário cheio, o item deve continuar coletável no chão.");
            Assert.IsFalse(string.IsNullOrEmpty(toast));
        }

        [Test]
        public void CurrencyDisplayName_IsSobAcrossLocalizationAndLootFeed()
        {
            Assert.AreEqual("SOB", LocalizationCatalog.Get("inventory.gold", GameLanguage.BR));
            Assert.AreEqual("SOB", LocalizationCatalog.Get("inventory.gold", GameLanguage.EN));
            Assert.AreEqual("SOB", LootFeedFactory.Sovereigns(120).DisplayName);
            Assert.AreEqual("68 SOB", ShopText.Price(68));
            Assert.AreEqual("SOB", ShopText.SovereignsUpper);
        }

        [Test]
        public void WorldLootDropManager_SupportsNegativeUnitySceneHandles_AndChainsMultiDropFKeyPickup()
        {
            Assert.IsTrue(WorldLootDropManager.IsValidSceneHandle(true, -63240),
                "Unity 6 atribui handles negativos a cenas carregadas em runtime; handle negativo válido nunca pode ser rejeitado.");
            Assert.IsTrue(WorldLootDropManager.IsValidSceneHandle(true, -1074));
            Assert.IsFalse(WorldLootDropManager.IsValidSceneHandle(false, -1074));
            Assert.IsFalse(WorldLootDropManager.IsValidSceneHandle(true, 0));

            var scene = SceneManager.GetActiveScene();
            var mgr1 = WorldLootDropManager.EnsureForScene(scene);
            var mgr2 = WorldLootDropManager.EnsureForScene(scene);
            var found = WorldLootDropManager.FindForScene(scene);
            Assert.IsNotNull(found, "FindForScene precisa encontrar o WorldLootDropManager da cena ativa.");
            Assert.AreSame(mgr1, mgr2, "EnsureForScene não pode duplicar gerenciadores por cena.");
            Assert.AreSame(mgr1, found);

            // Simula explicitamente registro com handle negativo típico de Unity 6 LoadScene (-63240)
            int originalHandle = scene.handle.LegacyHandle();
            mgr1.RegisterForSceneHandle(-63240);
            Assert.AreSame(mgr1, WorldLootDropManager.FindForSceneHandle(-63240),
                "FindForSceneHandle precisa resolver managers registrados com handle negativo de cena.");
            mgr1.RegisterForSceneHandle(originalHandle);
            Assert.IsNull(WorldLootDropManager.FindForSceneHandle(-63240),
                "Ao re-registrar para outro handle, o handle antigo não deve ficar vazando.");

            // Simula jogador parado entre 3 drops (1 pilha SOB + 2 itens) apertando [F] repetidamente
            var session = new GameSession(9090);
            int goldBefore = session.Inventory.Gold;
            int potBefore = session.Inventory.GetCount("pot_heal");
            int oreBefore = session.Inventory.GetCount("ore_iron");

            var heroPos = new Vector3(10f, 0f, 10f);
            var spawned = mgr1.SpawnMonsterLootDrops(
                heroPos,
                sobAmount: 140,
                itemDrops: new List<RolledDropResult>
                {
                    new RolledDropResult { ItemId = "pot_heal", Quantity = 1, RarityTier = EquipmentRarityTier.Normal },
                    new RolledDropResult { ItemId = "ore_iron", Quantity = 2, RarityTier = EquipmentRarityTier.Normal }
                });
            Assert.AreEqual(3, spawned.Count);

            int picked = 0;
            while (mgr1.TryCollectNearest(heroPos, collectorTransform: null, session))
                picked++;

            Assert.AreEqual(3, picked, "Apertar [F] em sequência perto dos 3 drops deve coletar todos sem travar.");
            Assert.AreEqual(0, mgr1.ActiveDrops.Count);
            Assert.AreEqual(goldBefore + 140, session.Inventory.Gold);
            Assert.AreEqual(potBefore + 1, session.Inventory.GetCount("pot_heal"));
            Assert.AreEqual(oreBefore + 2, session.Inventory.GetCount("ore_iron"));
        }

        [Test]
        public void BestiaryDrops_EveryDropIdExistsInItemCatalog_SoFKeyPickupNeverFailsAsInvalidItem()
        {
            MonsterBestiaryCodex.EnsureInitialized();
            var missing = new List<string>();
            foreach (var monster in MonsterBestiaryCodex.AllMonsters)
            {
                if (monster?.Drops == null) continue;
                for (int i = 0; i < monster.Drops.Count; i++)
                {
                    string id = monster.Drops[i]?.ItemId;
                    if (string.IsNullOrWhiteSpace(id)) continue;
                    if (ItemCatalog.Get(id) == null)
                        missing.Add($"{monster.SpeciesId}->{id}");
                }
            }
            Assert.AreEqual(0, missing.Count,
                "Todos os ItemIds dropados por monstros precisam existir no ItemCatalog para coleta [F]: " + string.Join(", ", missing));
        }

        [Test]
        public void SobCoinPile_BuildsWhiteAndGoldRadiantAuraShaderLayers_EvenForSmallPiles()
        {
            var shader = Resources.Load<Shader>(WorldLootDrop3D.SobAuraShaderResourcePath);
            Assert.IsNotNull(shader, "Shader VFX_SobCoinRadiantAura precisa existir em Resources/Shaders/VFX/.");
            Assert.AreEqual(WorldLootDrop3D.SobAuraShaderName, shader.name);

            var mgr = WorldLootDropManager.EnsureForScene(SceneManager.GetActiveScene());
            var drops = mgr.SpawnMonsterLootDrops(new Vector3(1f, 0f, 1f), sobAmount: 28, itemDrops: null);
            Assert.AreEqual(1, drops.Count);

            var sob = drops[0];
            Assert.IsTrue(sob.HasSobRadiantAura, "Pilha de moedas SOB precisa montar a aura radiante branca e dourada completa.");
            Assert.IsNotNull(sob.transform.Find("SobAuraGroundHalo"), "Falta o halo sedoso branco-dourado no solo.");
            Assert.IsNotNull(sob.transform.Find("SobAuraInnerWhiteVeil"), "Falta o véu interno branco-dourado.");
            Assert.IsNotNull(sob.transform.Find("SobAuraOuterGoldVeil"), "Falta o véu externo dourado.");
            Assert.IsNotNull(sob.transform.Find("SobAuraSparkleMotes")?.GetComponent<ParticleSystem>(), "Faltam as partículas estelares brancas e douradas.");
            Assert.IsNotNull(sob.transform.Find("LootGlowLight")?.GetComponent<Light>(), "Mesmo pilhas pequenas de SOB devem ter luz champanhe-ouro suave.");

            var innerMr = sob.transform.Find("SobAuraInnerWhiteVeil").GetComponent<MeshRenderer>();
            Assert.IsNotNull(innerMr);
            Assert.AreEqual(WorldLootDrop3D.SobAuraShaderName, innerMr.sharedMaterial.shader.name);

            var check = InteractableVisualGuard.CheckOwnVisual(sob.gameObject, requireActive: false);
            Assert.IsTrue(check.Ok, $"Pilha SOB com aura branca e dourada reprovou no InteractableVisualGuard: {check.Reason}");
        }
    }
}
