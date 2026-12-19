using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Testes puros de Core + contratos de código garantindo que TODAS as comidas e bebidas
    /// (<see cref="ItemCategory.Food"/>, incluindo pratos de buff, provisões e as 14+ bebidas)
    /// consomem imediatamente no duplo-clique (2×) do inventário — idêntico às poções.
    /// </summary>
    public sealed class FoodAndDrinkDoubleClickTests
    {
        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts"))) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        private static CombatUnitState CreateHero(float hunger = 60f, float thirst = 60f)
        {
            var unit = new CombatUnitState
            {
                UnitId = "hero_test_food_2x",
                Name = "Kael",
                BaseMaxHp = 300,
                CurrentHp = 220,
                BaseMaxMp = 120,
                CurrentMp = 80
            };
            SurvivalNeedsSystem.EnsureInitialized(unit);
            unit.Hunger = hunger;
            unit.Thirst = thirst;
            return unit;
        }

        [Test]
        public void AllCatalogFoodsAndDrinks_AreEligibleForDirectDoubleClick_WhileOblivionAndGearAreExcluded()
        {
            var allFoodsAndDrinks = ItemCatalog.All
                .Where(d => d != null && d.Category == ItemCategory.Food)
                .ToList();

            Assert.GreaterOrEqual(allFoodsAndDrinks.Count, 20,
                "Catálogo deve conter todas as comidas sólidas, pratos culinários e bebidas.");

            int drinkCount = 0;
            int solidFoodCount = 0;
            foreach (var def in allFoodsAndDrinks)
            {
                Assert.IsTrue(ConsumableAndFoodRules.IsDirectDoubleClickFoodOrDrink(def),
                    $"Item culinário/bebida '{def.Id}' ({def.Name}) precisa ser elegível para duplo-clique direto.");
                Assert.IsTrue(ConsumableAndFoodRules.IsDirectDoubleClickConsumable(def),
                    $"Item culinário/bebida '{def.Id}' ({def.Name}) precisa estar incluído em IsDirectDoubleClickConsumable.");
                if (def.IsDrink) drinkCount++;
                else solidFoodCount++;
            }

            Assert.GreaterOrEqual(drinkCount, 14, "Todas as 14+ bebidas do catálogo precisam ser reconhecidas.");
            Assert.GreaterOrEqual(solidFoodCount, 10, "Todas as comidas sólidas e pratos precisam ser reconhecidos.");

            var steak = ItemCatalog.Get("food_atk_steak");
            Assert.IsNotNull(steak);
            Assert.IsTrue(ConsumableAndFoodRules.IsDirectDoubleClickFoodOrDrink(steak));

            var water = ItemCatalog.Get("drink_purified_water");
            Assert.IsNotNull(water);
            Assert.IsTrue(water.IsDrink);
            Assert.IsTrue(ConsumableAndFoodRules.IsDirectDoubleClickFoodOrDrink(water));

            var manaPot = ItemCatalog.Get("pot_mana");
            Assert.IsNotNull(manaPot);
            Assert.IsFalse(ConsumableAndFoodRules.IsDirectDoubleClickFoodOrDrink(manaPot));
            Assert.IsTrue(ConsumableAndFoodRules.IsDirectDoubleClickConsumable(manaPot));

            var oblivion = ItemCatalog.Get("pot_oblivion");
            if (oblivion != null)
            {
                Assert.IsFalse(ConsumableAndFoodRules.IsDirectDoubleClickFoodOrDrink(oblivion));
                Assert.IsFalse(ConsumableAndFoodRules.IsDirectDoubleClickConsumable(oblivion),
                    "Poção do Esquecimento nunca pode ser ativada acidentalmente por duplo-clique.");
            }

            var anyEquipment = ItemCatalog.All.FirstOrDefault(d => d != null && d.Category == ItemCategory.Equipment);
            Assert.IsNotNull(anyEquipment);
            Assert.IsFalse(ConsumableAndFoodRules.IsDirectDoubleClickFoodOrDrink(anyEquipment));
            Assert.IsFalse(ConsumableAndFoodRules.IsDirectDoubleClickConsumable(anyEquipment));
        }

        [Test]
        public void TryGetActiveSameFamilyFoodBuff_TracksSolidFoodAndDrinkIndependently_AndBlocksDuplicateWhenFull()
        {
            var hero = CreateHero(hunger: 100f, thirst: 100f);
            var inv = new InventorySystem();
            inv.AddItem("food_atk_steak", 2);
            inv.AddItem("drink_koor_spiced_ale", 2);

            Assert.IsFalse(ConsumableAndFoodRules.TryGetActiveSameFamilyFoodBuff(hero, "food_atk_steak", out _));
            Assert.IsFalse(ConsumableAndFoodRules.TryGetActiveSameFamilyFoodBuff(hero, "drink_koor_spiced_ale", out _));

            // 1º consumo de Bife Tostado de Nabo Estelar (comida de buff)
            Assert.IsTrue(ConsumableAndFoodRules.EatBuffFood(hero, "food_atk_steak", inv, out string eatMsg), eatMsg);
            Assert.AreEqual(1, inv.GetCount("food_atk_steak"));
            Assert.IsTrue(ConsumableAndFoodRules.TryGetActiveSameFamilyFoodBuff(hero, "food_atk_steak", out var steakBuff));
            Assert.IsNotNull(steakBuff);
            Assert.IsFalse(steakBuff.IsDrink);
            Assert.Greater(steakBuff.RemainingSeconds, 0f);

            // 2º consumo imediato com herói satisfeito e buff ativo: bloqueia sem desperdiçar estoque
            Assert.IsFalse(ConsumableAndFoodRules.EatBuffFood(hero, "food_atk_steak", inv, out string dupFoodMsg));
            Assert.AreEqual(1, inv.GetCount("food_atk_steak"), "Não deve consumir comida duplicada quando já ativa e satisfeito.");
            Assert.IsTrue(dupFoodMsg.Contains("já está sob efeito") || dupFoodMsg.Contains("already under"), dupFoodMsg);

            // Bebida artesanal coexiste livremente com comida sólida
            Assert.IsTrue(ConsumableAndFoodRules.EatBuffFood(hero, "drink_koor_spiced_ale", inv, out string drinkMsg), drinkMsg);
            Assert.AreEqual(1, inv.GetCount("drink_koor_spiced_ale"));
            Assert.IsTrue(ConsumableAndFoodRules.TryGetActiveSameFamilyFoodBuff(hero, "drink_koor_spiced_ale", out var aleBuff));
            Assert.IsNotNull(aleBuff);
            Assert.IsTrue(aleBuff.IsDrink);

            // 2º consumo da mesma bebida com herói 100% hidratado e buff ativo: bloqueia sem desperdiçar
            Assert.IsFalse(ConsumableAndFoodRules.EatBuffFood(hero, "drink_koor_spiced_ale", inv, out string dupDrinkMsg));
            Assert.AreEqual(1, inv.GetCount("drink_koor_spiced_ale"));
            Assert.IsTrue(dupDrinkMsg.Contains("já está sob efeito") || dupDrinkMsg.Contains("already under"), dupDrinkMsg);
        }

        [Test]
        public void SplitCharacterModalAndAlertModal_WireDirectDoubleClickForFoodsAndDrinks()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string splitSrc = File.ReadAllText(Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "SplitCharacterModalPanel.cs"));
            string alertSrc = File.ReadAllText(Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "PotionActivationAlertModal.cs"));

            StringAssert.Contains("if (IsDirectDoubleClickFoodOrDrink(def))", splitSrc,
                "HandleBagItemDoubleClick deve interceptar comidas e bebidas para uso imediato no 2×.");
            StringAssert.Contains("TryUseFoodOrDrinkWithModal(", splitSrc,
                "SplitCharacterModalPanel deve expor e invocar TryUseFoodOrDrinkWithModal.");
            StringAssert.Contains("2× para comer agora", splitSrc,
                "Tooltip de comida deve indicar explicitamente '2× para comer agora'.");
            StringAssert.Contains("2× para beber agora", splitSrc,
                "Tooltip de bebida deve indicar explicitamente '2× para beber agora'.");

            StringAssert.Contains("ShowFoodOrDrinkActivated", alertSrc,
                "PotionActivationAlertModal deve oferecer feedback dedicado para comida/bebida consumida.");
            StringAssert.Contains("ShowFoodOrDrinkAlreadyActive", alertSrc,
                "PotionActivationAlertModal deve oferecer alerta dedicado com timer ao vivo para comida/bebida já ativa.");
            StringAssert.Contains("ShowFoodOrDrinkUnavailable", alertSrc,
                "PotionActivationAlertModal deve oferecer aviso anti-desperdício para comida/bebida indisponível.");
        }

        [Test]
        public void AllFoodDrinkCropAndCulinaryIcons_AreTransparentRgbaPngs_WithZeroLegacyJpgs()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string itemsDir = Path.Combine(assetsRoot, "Resources", "Textures", "UI", "Items");
            Assert.IsTrue(Directory.Exists(itemsDir), $"Pasta de ícones de itens não encontrada: '{itemsDir}'.");

            var culinaryItems = ItemCatalog.All
                .Where(d => d != null
                            && (d.Category == ItemCategory.Food
                                || d.Category == ItemCategory.Crop
                                || d.Category == ItemCategory.AnimalProduct)
                            && !ItemCatalog.IsSuperiorFoodId(d.Id))
                .ToList();

            Assert.GreaterOrEqual(culinaryItems.Count, 34,
                "Catálogo deve conter todas as comidas, bebidas, colheitas e produtos animais base.");

            foreach (var def in culinaryItems)
            {
                string pngPath = Path.Combine(itemsDir, def.Id + ".png");
                string jpgPath = Path.Combine(itemsDir, def.Id + ".jpg");
                string metaPath = pngPath + ".meta";

                Assert.IsFalse(File.Exists(jpgPath),
                    $"Ícone culinário '{def.Id}' não pode usar .jpg opaco (fundo bugado): {jpgPath}");
                Assert.IsTrue(File.Exists(pngPath),
                    $"Ícone culinário PNG transparente obrigatório ausente: {pngPath}");
                Assert.IsTrue(File.Exists(metaPath),
                    $"Arquivo .meta obrigatório ausente: {metaPath}");

                byte[] hdr = new byte[26];
                using (var fs = File.OpenRead(pngPath))
                {
                    int read = fs.Read(hdr, 0, hdr.Length);
                    Assert.AreEqual(26, read, $"PNG inválido/truncado: {def.Id}.png");
                }

                // Assinatura PNG + IHDR: bytes 16..19 = width (BE), 20..23 = height (BE), byte 25 = colorType (6 = RGBA)
                Assert.AreEqual(0x89, hdr[0], $"{def.Id}.png precisa ter cabeçalho PNG válido.");
                Assert.AreEqual((byte)'P', hdr[1]);
                Assert.AreEqual((byte)'N', hdr[2]);
                Assert.AreEqual((byte)'G', hdr[3]);
                int width = (hdr[16] << 24) | (hdr[17] << 16) | (hdr[18] << 8) | hdr[19];
                int height = (hdr[20] << 24) | (hdr[21] << 16) | (hdr[22] << 8) | hdr[23];
                byte colorType = hdr[25];

                Assert.GreaterOrEqual(width, 256, $"{def.Id}.png deve ter largura >= 256px (encontrado {width}px).");
                Assert.GreaterOrEqual(height, 256, $"{def.Id}.png deve ter altura >= 256px (encontrado {height}px).");
                Assert.AreEqual(6, colorType,
                    $"Ícone culinário '{def.Id}.png' precisa ser RGBA com canal alfa (colorType=6, encontrado {colorType}).");

                string metaTxt = File.ReadAllText(metaPath);
                StringAssert.Contains("alphaIsTransparency: 1", metaTxt,
                    $"Meta de '{def.Id}.png' precisa habilitar alphaIsTransparency: 1 para fundo 100% transparente.");
            }
        }
    }
}
