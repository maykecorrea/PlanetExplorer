using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class Weapons3DAndSixTierEquipmentTests
    {
        [Test]
        public void All23Calibrated3DWeapons_LoadFromResources_AndEveryWeaponIsMappedToCharacters()
        {
            Assert.AreEqual(23, CharacterWeaponAttachmentController.All23CalibratedWeaponResourcePaths.Length,
                "Deve existir exatamente 23 modelos 3D de armas/escudos calibrados (incluindo a nova Espada Cósmica do Cavaleiro do Vazio).");

            var allExpected = new HashSet<string>(
                CharacterWeaponAttachmentController.All23CalibratedWeaponResourcePaths,
                StringComparer.OrdinalIgnoreCase);

            foreach (var path in allExpected)
            {
                var prefab = Resources.Load<GameObject>(path);
                Assert.IsNotNull(prefab, $"Modelo 3D de arma não encontrado em Resources: {path}");
                Assert.IsTrue(prefab.GetComponentsInChildren<Renderer>(true).Length > 0,
                    $"Modelo 3D sem Renderer válido: {path}");
            }

            // Verifica cobertura completa: 2 Protagonistas + 9 Lendários + 22 Classes Arcanas usam TODAS as 23 armas (zero sobrando!)
            string[] allProfiles =
            {
                "hero_prince_anu", "hero_princess_anu",
                "paladina_solar", "grao_arquiteto_lamina", "engenheiro_balistico", "inquisidor_psionico",
                "hibrida_draconica", "quebradora_sistemas", "mercenario_dimensional", "gemeos_anomalia", "corsario_estelar",
                "sucateiro", "bio_alquimista", "luminar", "terraformador", "vanguarda", "emissario",
                "sintetizador", "lancador_orbital", "cibermonge", "psionico", "cronomante_estelar",
                "ronin_cristal", "saqueador", "cavaleiro_vazio", "oraculo_quantico", "arcanista_plasma",
                "atirador_fotons", "tecela_neon", "espectro_fase", "invocador_cosmico", "holografico", "nucleo_primordial"
            };

            var usedWeapons = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pid in allProfiles)
            {
                CharacterWeaponAttachmentController.ResolveDefaultLoadoutForProfile(
                    pid, out string mainPath, out string offPath, out bool _);

                Assert.IsFalse(string.IsNullOrEmpty(mainPath), $"Perfil {pid} ficou sem arma principal.");
                Assert.IsTrue(allExpected.Contains(mainPath), $"Perfil {pid} aponta para arma fora do catálogo calibrado: {mainPath}");
                usedWeapons.Add(mainPath);

                if (!string.IsNullOrEmpty(offPath))
                {
                    Assert.IsTrue(allExpected.Contains(offPath), $"Perfil {pid} aponta para off-hand inválido: {offPath}");
                    usedWeapons.Add(offPath);
                }
            }

            foreach (var expected in allExpected)
            {
                Assert.IsTrue(usedWeapons.Contains(expected),
                    $"Arma 3D parada sem uso em nenhum personagem/classe: {expected}");
            }
        }

        [Test]
        public void CharacterWeaponAttachment_MountsOnMixamoBones_WithScaleCompensation()
        {
            var heroPrefab = Resources.Load<GameObject>("Models/Characters/Hero_Male_Base");
            Assert.IsNotNull(heroPrefab, "Hero_Male_Base.fbx precisa estar em Resources/Models/Characters/");

            var go = UnityEngine.Object.Instantiate(heroPrefab);
            try
            {
                var ctrl = go.AddComponent<CharacterWeaponAttachmentController>();

                // Paladina Solar (Aurelia / Angelica Solis): Lança Solar de 2 Mãos na mão direita, SEM escudo na mão esquerda!
                ctrl.ApplyLoadoutForProfile("paladina_solar");
                Assert.IsNotNull(ctrl.RightHandWeapon, "Lança Solar de 2 Mãos da Paladina não instanciada.");
                Assert.IsNull(ctrl.LeftHandWeaponOrShield, "Paladina Solar usa Lança de 2 Mãos — não deve carregar escudo na mão esquerda.");
                Assert.IsTrue(ctrl.RightHandWeapon.transform.parent.name.IndexOf("RightHand", StringComparison.OrdinalIgnoreCase) >= 0,
                    "Lança Solar deve estar acoplada ao osso RightHand.");
                Assert.Greater(ctrl.RightHandWeapon.transform.lossyScale.y, 0.5f,
                    "Escala mundial da arma não foi compensada para o Armature 0.01 Mixamo!");

                // Vanguarda: Espada na mão direita + Escudo Lendário no antebraço esquerdo
                ctrl.ApplyLoadoutForProfile("vanguarda");
                Assert.IsNotNull(ctrl.RightHandWeapon, "Espada do Vanguarda não instanciada.");
                Assert.IsNotNull(ctrl.LeftHandWeaponOrShield, "Escudo do Vanguarda não instanciado.");
                Assert.IsTrue(ctrl.LeftHandWeaponOrShield.transform.parent.name.IndexOf("LeftForeArm", StringComparison.OrdinalIgnoreCase) >= 0,
                    "Escudo deve estar acoplado ao osso LeftForeArm.");

                // Tecelã de Néon: Leques Gêmeos em ambas as mãos
                ctrl.ApplyLoadoutForProfile("tecela_neon");
                Assert.IsNotNull(ctrl.RightHandWeapon);
                Assert.IsNotNull(ctrl.LeftHandWeaponOrShield);
                Assert.IsTrue(ctrl.LeftHandWeaponOrShield.transform.parent.name.IndexOf("LeftHand", StringComparison.OrdinalIgnoreCase) >= 0,
                    "Leque da mão esquerda deve estar em LeftHand.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void UniqueWeaponScaling_AndTieredGearAndSkillNecklaces_WorkAsDesigned()
        {
            var uniqueWpn = ItemCatalog.Get("wpn_leg_paladina_solar");
            Assert.IsNotNull(uniqueWpn);
            Assert.IsTrue(UniqueWeaponScalingSystem.IsDynamicUniqueWeapon(uniqueWpn));

            // Escalonamento exclusivo de Arma Única T6 por nível do portador + abertura de Gemas 0 -> 5
            Assert.AreEqual(0, UniqueWeaponScalingSystem.GetUnlockedGemSlots(uniqueWpn, 1));
            Assert.AreEqual(1, UniqueWeaponScalingSystem.GetUnlockedGemSlots(uniqueWpn, 15));
            Assert.AreEqual(2, UniqueWeaponScalingSystem.GetUnlockedGemSlots(uniqueWpn, 30));
            Assert.AreEqual(3, UniqueWeaponScalingSystem.GetUnlockedGemSlots(uniqueWpn, 50));
            Assert.AreEqual(4, UniqueWeaponScalingSystem.GetUnlockedGemSlots(uniqueWpn, 70));
            Assert.AreEqual(5, UniqueWeaponScalingSystem.GetUnlockedGemSlots(uniqueWpn, 85));

            int atkLv1 = UniqueWeaponScalingSystem.ScaleIntBonus(uniqueWpn, uniqueWpn.BonusAtk, 1);
            int atkLv50 = UniqueWeaponScalingSystem.ScaleIntBonus(uniqueWpn, uniqueWpn.BonusAtk, 50);
            int atkLv100 = UniqueWeaponScalingSystem.ScaleIntBonus(uniqueWpn, uniqueWpn.BonusAtk, 100);
            Assert.Less(atkLv1, atkLv50);
            Assert.Less(atkLv50, atkLv100);
            Assert.AreEqual(uniqueWpn.BonusAtk, atkLv100);

            // Recrutamento na party na média do herói principal (+/- 1)
            for (int lv = 5; lv <= 50; lv += 15)
            {
                int recLv = UniqueWeaponScalingSystem.ResolveRecruitedAllyLevel(lv, "valerius_korr");
                Assert.That(recLv, Is.InRange(lv - 1, lv + 1));
            }

            // Colar de Habilidade: 1 colar por Skill em TODAS as 6 Tiers + todas as 169 skills únicas ordenadas por nível (Lv. 1 -> 85..92)
            SkillTreeSystem.EnsureInitialized();
            Assert.GreaterOrEqual(SkillTreeSystem.AllNodes.Count, 200, "SkillTreeSystem deve possuir todas as ~202 skills desmembradas.");

            AetherChroniclesCatalog.EnsureInitialized();
            foreach (var cls in AetherChroniclesCatalog.AllClasses)
            {
                Assert.GreaterOrEqual(cls.ActiveSkills.Count, 6, $"Classe {cls.Id} deve ter >= 6 habilidades individuais.");
                int prevLv = 0;
                foreach (var sk in cls.ActiveSkills)
                {
                    Assert.Greater(sk.RequiredLevel, prevLv, $"Habilidades de {cls.Id} devem estar em ordem crescente de nível.");
                    prevLv = sk.RequiredLevel;
                    Assert.IsNotNull(Resources.Load<Texture2D>($"Textures/UI/Skills/{sk.Id}"),
                        $"Ícone único ausente em Resources/Textures/UI/Skills/{sk.Id}.png");
                }
                Assert.GreaterOrEqual(prevLv, 85, $"Última habilidade (Ultimate) de {cls.Id} deve liberar no endgame (>= Lv. 85).");
            }

            foreach (var leg in AetherChroniclesCatalog.AllLegendaries)
            {
                Assert.GreaterOrEqual(leg.UniqueSkills.Count, 4, $"Lendário {leg.Id} deve ter >= 4 habilidades individuais.");
                int prevLv = 0;
                foreach (var sk in leg.UniqueSkills)
                {
                    Assert.Greater(sk.RequiredLevel, prevLv, $"Habilidades do Lendário {leg.Id} devem estar em ordem crescente de nível.");
                    prevLv = sk.RequiredLevel;
                    Assert.IsNotNull(Resources.Load<Texture2D>($"Textures/UI/Skills/{sk.Id}"),
                        $"Ícone único ausente em Resources/Textures/UI/Skills/{sk.Id}.png");
                }
                Assert.GreaterOrEqual(prevLv, 85, $"Ultimate do Lendário {leg.Id} deve liberar no endgame (>= Lv. 85).");
            }

            foreach (var node in SkillTreeSystem.AllNodes)
            {
                string expectedAmuletPath = TieredGearAndJewelrySystem.ResolveSkillAmuletTexturePath(node.SkillId);
                Assert.IsNotNull(Resources.Load<Texture2D>(expectedAmuletPath),
                    $"Arte T6 de amuleto ausente para skill {node.SkillId}: {expectedAmuletPath}");

                float prevBonus = 0f;
                for (int t = 1; t <= 6; t++)
                {
                    string neckId = TieredGearAndJewelrySystem.BuildSkillNecklaceId(node.SkillId, t);
                    var neck = ItemCatalog.Get(neckId);
                    Assert.IsNotNull(neck, $"Colar de skill não encontrado: {neckId}");
                    Assert.AreEqual((EquipmentRarityTier)t, neck.RarityTier);
                    Assert.AreEqual(node.SkillId, neck.BoostedSkillId);
                    Assert.AreEqual(expectedAmuletPath, neck.ThumbnailResourcePath,
                        $"Todos os Tiers (T1..T6) de {node.SkillId} devem compartilhar a mesma arte T6.");
                    Assert.Greater(neck.BoostedSkillPowerBonusPercent, prevBonus,
                        $"Bônus do colar {neckId} deve crescer a cada tier.");
                    prevBonus = neck.BoostedSkillPowerBonusPercent;
                }
            }
        }

        [Test]
        public void AllEquipmentItems_AndAll23Weapons_ResolveValid2DThumbnails_ZeroMissing()
        {
            // 1) Todas as 23 armas/escudos 3D possuem sua própria miniatura 2D PNG renderizada em Resources/Textures/UI/Items/
            foreach (string path in CharacterWeaponAttachmentController.All23CalibratedWeaponResourcePaths)
            {
                string id = path.Substring(path.LastIndexOf('/') + 1);
                var tex = Resources.Load<Texture2D>($"Textures/UI/Items/{id}");
                Assert.IsNotNull(tex, $"Miniatura 2D ausente para arma/escudo 3D: Textures/UI/Items/{id}.png");
            }

            // 2) 100% de TODOS os equipamentos registrados em ItemCatalog (armaduras, anéis, colares, armas, escudos, luvas, botas, elmos)
            //    resolvem uma Texture2D real via SplitCharacterModalPanel.ResolveItemIconTexture (zero slot vazio/quebrado!)
            var missing = new System.Collections.Generic.List<string>();
            foreach (var item in ItemCatalog.All)
            {
                if (item == null || item.EquipSlot == EquipmentSlot.None) continue;
                var icon = PlanetDiscover.Presentation.UI.SplitCharacterModalPanel.ResolveItemIconTexture(item.Id);
                if (icon == null) missing.Add(item.Id);
            }
            Assert.IsEmpty(missing, $"Equipamentos sem miniatura 2D: {string.Join(", ", missing)}");
        }
    }
}
