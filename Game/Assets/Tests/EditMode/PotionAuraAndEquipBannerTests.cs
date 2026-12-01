using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class PotionAuraAndEquipBannerTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _spawned.Count; i++)
                if (_spawned[i] != null) Object.DestroyImmediate(_spawned[i]);
            _spawned.Clear();
        }

        [Test]
        public void QuickBar_ExcludesNonDrinkableFarmAndShipConsumables_OnlyShowsRealPotions()
        {
            Assert.IsFalse(HudConsumableQuickBar.IsUsableConsumable("item_animal_feed"), "Ração Espacial não pode ir para R/T/G/V.");
            Assert.IsFalse(HudConsumableQuickBar.IsUsableConsumable("item_fertilizer"), "Adubo não pode ir para R/T/G/V.");
            Assert.IsFalse(HudConsumableQuickBar.IsUsableConsumable("item_warp_fuel"), "Célula de Dobra não pode ir para R/T/G/V.");
            Assert.IsTrue(HudConsumableQuickBar.IsUsableConsumable("pot_heal"));
            Assert.IsTrue(HudConsumableQuickBar.IsUsableConsumable("pot_mana"));
            Assert.IsTrue(HudConsumableQuickBar.IsUsableConsumable("pot_fury_t1"));
            Assert.IsTrue(HudConsumableQuickBar.IsUsableConsumable("pot_arcane_t1"));

            var session = new GameSession(909);
            var list = HudConsumableQuickBar.ListUsableConsumables(session);
            Assert.GreaterOrEqual(list.Count, 4, "Sessão inicial deve preencher os 4 slots com poções reais.");
            Assert.IsFalse(list.Contains("item_animal_feed"));
            Assert.IsFalse(list.Contains("item_fertilizer"));
            Assert.IsFalse(list.Contains("item_warp_fuel"));
        }

        [Test]
        public void UnifiedPotionAura_SupportsInfiniteStackedPotions_HarmonicWithoutOverflow()
        {
            var unit = new CombatUnitState { UnitId = "hero_1", BaseMaxHp = 100, CurrentHp = 80, BaseMaxMp = 50, CurrentMp = 50 };
            for (int i = 0; i < 15; i++)
            {
                var pot = PotionBuffSystem.AllPotions[i % PotionBuffSystem.AllPotions.Count];
                unit.ActivePotionBuffs.Add(new ActivePotionBuff
                {
                    PotionId = pot.ItemId,
                    Name = pot.DisplayName,
                    Category = pot.Category,
                    RemainingSeconds = 120f,
                    TotalSeconds = 120f
                });
            }

            var palette = new List<Color>();
            PotionLiquidPalette.CollectActivePalette(unit, null, palette, out int count);
            Assert.AreEqual(15, count, "Todas as 15 poções ativas devem compor a paleta harmônica.");
            Assert.AreEqual(15, palette.Count);

            // Amostragem circular contínua nunca retorna NaN nem estoura canais
            for (int s = 0; s < 32; s++)
            {
                Color c = PotionLiquidPalette.SampleHarmonicColor(palette, s / 32f);
                Assert.That(c.r, Is.InRange(0f, 1f));
                Assert.That(c.g, Is.InRange(0f, 1f));
                Assert.That(c.b, Is.InRange(0f, 1f));
            }

            // Emissão e intensidade permanecem normalizadas mesmo com 100 poções empilhadas
            float rate1 = PotionLiquidPalette.ComputeNormalizedMoteRate(1);
            float rate100 = PotionLiquidPalette.ComputeNormalizedMoteRate(100);
            Assert.Greater(rate100, rate1);
            Assert.LessOrEqual(rate100, 40f, "Taxa de partículas deve ser normalizada para nunca saturar/lagar.");

            float light100 = PotionLiquidPalette.ComputeNormalizedLightIntensity(100, 1.0f, 0f);
            Assert.LessOrEqual(light100, 2.0f, "Luz da aura deve ficar controlada mesmo com infinitas auras.");

            // Controlador 3D executa chuva líquida e sincroniza aura sem erros
            var heroGo = new GameObject("HeroAuraTest");
            _spawned.Add(heroGo);
            var ctrl = PotionLiquidAuraController.BindHero(heroGo.transform, () => unit);
            _spawned.Add(ctrl.gameObject);
            ctrl.PlayPotionLiquidRain("pot_fury_t1");
            ctrl.Step(0.25f);
            Assert.AreEqual(15, ctrl.ActiveEffectCount);
            Assert.Greater(ctrl.MasterAuraAlpha, 0f);
            Assert.IsTrue(ctrl.IsRainActive);
        }

        [Test]
        public void EquipBanner_ComputesExactGainsAndLosses_AndFormatsSuccessHeader()
        {
            var session = new GameSession(777);
            var hero = session.PlayerSquad[0];
            session.Inventory.AddItem("wpn_t1_espada_ferro", 1);
            session.Inventory.AddItem("wpn_t2_machado_guerra", 1);

            Assert.IsTrue(EquipmentManager.EquipItem(hero, "wpn_t1_espada_ferro", session.Inventory, out _));
            var before = EquipStatSnapshot.Capture(hero);
            Assert.IsTrue(EquipmentManager.EquipItem(hero, "wpn_t2_machado_guerra", session.Inventory, out _));
            var after = EquipStatSnapshot.Capture(hero);

            var deltas = EquipStatSnapshot.ComputeDeltas(before, after);
            Assert.IsNotNull(deltas);

            var def = ItemCatalog.Get("wpn_t2_machado_guerra");
            var banner = EquipmentEquipBannerOverlay.Ensure();
            _spawned.Add(banner.gameObject);
            banner.Present(def, deltas);

            Assert.IsTrue(banner.IsShowing);
            Assert.AreEqual($"Equipamento {def.Name} foi equipado com sucesso!", banner.LastTitleText);
            Assert.AreEqual(deltas.Count, banner.LastRenderedDeltaCount);
        }

        [Test]
        public void ContextualCursor_DistinguishesUiHand_Grab_Move_Combat_AndInteract()
        {
            // UI / Menus / HUD -> Mãozinha aberta (ou fechada ao segurar/arrastar)
            Assert.AreEqual(CursorVisualMode.UiHand, GameCursorTheme.ResolveVisualMode(true, false, true, CursorHoverKind.Attack, false, false));
            Assert.AreEqual(CursorVisualMode.UiHand, GameCursorTheme.ResolveVisualMode(false, true, true, CursorHoverKind.Default, false, false));
            Assert.AreEqual(CursorVisualMode.UiHandGrab, GameCursorTheme.ResolveVisualMode(true, true, true, CursorHoverKind.Default, false, true));
            Assert.AreEqual(CursorVisualMode.UiHandGrab, GameCursorTheme.ResolveVisualMode(false, false, true, CursorHoverKind.Default, true, false));

            // Mundo 3D: Inimigo -> Espada | Interagível (baú/NPC) -> Mão de interação | Chão -> Movimento
            Assert.AreEqual(CursorVisualMode.Combat, GameCursorTheme.ResolveVisualMode(false, false, true, CursorHoverKind.Attack, false, false));
            Assert.AreEqual(CursorVisualMode.Interact, GameCursorTheme.ResolveVisualMode(false, false, true, CursorHoverKind.Interact, false, false));
            Assert.AreEqual(CursorVisualMode.Move, GameCursorTheme.ResolveVisualMode(false, false, true, CursorHoverKind.Default, false, false));

            // Telas sem mundo 3D (Login/Menu) -> Mãozinha aberta
            Assert.AreEqual(CursorVisualMode.UiHand, GameCursorTheme.ResolveVisualMode(false, false, false, CursorHoverKind.Default, false, false));

            // Todos os modos retornam texturas válidas (arte oficial ou fallback procedural)
            foreach (CursorVisualMode m in new[] { CursorVisualMode.Move, CursorVisualMode.Combat, CursorVisualMode.UiHand, CursorVisualMode.UiHandGrab, CursorVisualMode.Interact })
                Assert.IsNotNull(GameCursorTheme.LoadCursorTextureForMode(m), "Textura ausente para modo " + m);
        }
    }
}
