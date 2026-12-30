using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Tests.VaelMora
{
    /// <summary>
    /// Regressão da unificação de combate e interface da Fase 2 (Vael-Mora) ao Padrão Global da Fase 1 (Khar-Dûn):
    /// 1) VaelMoraCombatRules.MobUnit mantém BaseMaxHp == MaxHp == CurrentHp == MobMaxHp(d) (sem divergência ao escalar);
    /// 2) Ofensa física/mágica (ATK/MAG) e crítico real (22% frente, 32% costas + bônus de equipamentos) batem 1:1 com a Fase 1;
    /// 3) Alcance de skill (SlotRangeMeters) segue a mesma regra de tiles de Khar-Dûn;
    /// 4) CombatTargetHeaderHud.RefreshForWorldTarget exibe badges de debuffs aplicados nos inimigos do mundo.
    /// </summary>
    public sealed class VaelMoraGlobalStandardParityTests
    {
        [Test]
        public void MobUnit_MaxHpMatchesCurrentHpAndScaledRoleCurve()
        {
            foreach (var def in VaelMoraMobCatalog.All)
            {
                var unit = VaelMoraCombatRules.MobUnit(def);
                int expected = VaelMoraCombatRules.MobMaxHp(def);
                Assert.AreEqual(expected, unit.MaxHp, $"MaxHp de {def.Kind} deve bater com MobMaxHp");
                Assert.AreEqual(expected, unit.CurrentHp, $"CurrentHp inicial de {def.Kind} deve bater com MobMaxHp");
            }

            // Escalado para nível 8 (ex.: Slime Bruto contra herói Lv.7): MaxHp precisa ser proporcional, não 1213 de Lv.16!
            var brute = VaelMoraMobCatalog.Get(VaelMoraMobKind.SlimeBruto);
            var scaledBruteDef = new VaelMoraMobDef
            {
                Kind = brute.Kind, NamePt = brute.NamePt, NameEn = brute.NameEn,
                Level = 8, MaxHp = brute.MaxHp, Atk = brute.Atk, Def = brute.Def,
                MoveSpeed = brute.MoveSpeed, IsElite = brute.IsElite
            };
            var scaledUnit = VaelMoraCombatRules.MobUnit(scaledBruteDef);
            Assert.AreEqual(scaledUnit.MaxHp, scaledUnit.CurrentHp);
            Assert.Less(scaledUnit.MaxHp, VaelMoraCombatRules.MobMaxHp(brute));
            Assert.Less(scaledUnit.MaxHp, 2100, "Slime Bruto escalado para Lv.8 não pode ser esponja acima de 2100 HP (+200% / 3.0x HP scale) contra herói Lv.7");
        }

        [Test]
        public void HeroOffenseAndCritChance_MatchPhase1GlobalRules()
        {
            var mage = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(10);
            mage.BaseAtk = 40;
            mage.BaseMag = 95;
            mage.Dexterity = CombatUnitState.BaseAttributeBaseline + 30; // +0.15f BonusCritChance

            Assert.AreEqual(mage.EffectiveAtk, VaelMoraSceneRuntimeController.ResolveHeroOffenseStat(mage, ElementType.Physical));
            Assert.AreEqual(mage.EffectiveMag, VaelMoraSceneRuntimeController.ResolveHeroOffenseStat(mage, ElementType.Fire),
                "Skills elementais/mágicas devem usar MAG efetivo, igual à Fase 1");
            Assert.GreaterOrEqual(mage.BonusCritChance, 0.15f);

            Assert.AreEqual(0.22f + mage.BonusCritChance, VaelMoraSceneRuntimeController.ResolveHeroCritChance(mage, RelativeArc.Front), 0.001f);
            Assert.AreEqual(0.32f + mage.BonusCritChance, VaelMoraSceneRuntimeController.ResolveHeroCritChance(mage, RelativeArc.Back), 0.001f);
        }

        [Test]
        public void SkillSlotRangeMeters_MatchesKharDunTileDeliveryScale()
        {
            var melee = new ClassSkillBarSlotData { RangeMax = 1 };
            var ranged = new ClassSkillBarSlotData { RangeMax = 5 };

            Assert.AreEqual(2.4f, VaelMoraSceneRuntimeController.SlotRangeMeters(melee), 0.001f);
            Assert.AreEqual(5 * SkillDeliveryRules.TileMeters, VaelMoraSceneRuntimeController.SlotRangeMeters(ranged), 0.001f);
        }

        [Test]
        public void CombatTargetHeaderHud_WorldTarget_ShowsActiveDebuffBadges()
        {
            var canvasGo = new GameObject("TestCanvas_VMTargetHeader");
            canvasGo.AddComponent<Canvas>();
            var hud = canvasGo.AddComponent<CombatTargetHeaderHud>();
            try
            {
                hud.Initialize(canvasGo.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                var statuses = new List<ActiveStatusEffect>
                {
                    new ActiveStatusEffect { Type = StatusEffectType.Burn, RemainingSeconds = 6f },
                    new ActiveStatusEffect { Type = StatusEffectType.Slow, RemainingSeconds = 4f }
                };

                hud.RefreshForWorldTarget("mob_bruto_1", "Slime Bruto", 8, 320, 460, 4.2f, false, "Aelira", 7, 0.85f, statuses);

                Assert.IsTrue(hud.IsVisible);
                Assert.AreEqual("Slime Bruto", hud.DisplayedTargetName);
                Assert.AreEqual("Aelira", hud.DisplayedAggroHolderName);
                Assert.AreEqual(2, hud.ActiveDebuffBadgeCount, "Debuffs aplicados no mob devem aparecer na barra de alvo do topo");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void CombatTargetHeaderHud_ModernLayout_HasNoBackdropShadow_ThickBar_RightLevelCrest_AndSmoothShader()
        {
            Assert.IsNotNull(Resources.Load<Texture2D>(CombatTargetHeaderHud.ModernFrameResource), "Moldura moderna da barra de alvo ausente");
            Assert.IsNotNull(Resources.Load<Texture2D>(CombatTargetHeaderHud.LevelCrestResource), "Arte do brasão de nível da criatura ausente");
            Assert.IsNotNull(Resources.Load<Material>(CombatTargetHeaderHud.ModernBarMaterialResource), "Material UI/TargetVitalBarModern ausente");

            var canvasGo = new GameObject("TestCanvas_ModernTargetHud");
            canvasGo.AddComponent<Canvas>();
            var hud = canvasGo.AddComponent<CombatTargetHeaderHud>();
            try
            {
                hud.Initialize(canvasGo.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
                hud.RefreshForWorldTarget("mob_guardiao_1", "Guardião de Cristal", 8, 571, 571, 4.8f, false);

                Assert.IsTrue(hud.IsVisible);
                Assert.IsFalse(hud.HasBackdropShadow, "Não deve existir sombra/caixa escura retangular atrás da barra de vida");
                Assert.GreaterOrEqual(hud.BarFrameHeight, 40f, "Barra de vida deve ser mais grossa (>= 40px)");
                Assert.IsTrue(hud.IsLevelBadgeOnRightSide, "Brasão de nível da criatura deve ficar no lado direito da barra");
                Assert.IsTrue(hud.HasLevelCrestSprite, "Brasão de nível deve carregar a arte dedicada");
                Assert.IsTrue(hud.HasModernFrameSprite, "Barra deve usar a nova moldura moderna 9-slice");
                Assert.AreEqual(1f, hud.DisplayedFrontHpPct, 0.001f);

                // Toma dano: barra deve acionar queda suave (não teleportar instantaneamente no Front) + impacto
                hud.RefreshForWorldTarget("mob_guardiao_1", "Guardião de Cristal", 8, 300, 571, 4.8f, false);
                Assert.IsTrue(hud.IsHitShaking, "Deve acionar tremor suave no impacto");
                Assert.IsTrue(hud.IsHitFlashing, "Deve acionar flash local limpo na fronteira do dano");
                Assert.Greater(hud.DisplayedFrontHpPct, 300f / 571f, "Queda de vida deve interpolar suavemente ao invés de dar salto seco");
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void VaelMora_PetCompanion_SpawnsAndSyncsEquippedPetChanges()
        {
            var go = new GameObject("TestVaelMoraPetCtrl");
            var heroGo = new GameObject("TestVaelMoraHero");
            try
            {
                var session = new PlanetDiscover.Backend.GameSession(8181);
                var heroUnit = session.PlayerSquad[0];
                Assert.AreEqual("pet_partoralemao", heroUnit.EquippedPetId);

                var ctrl = go.AddComponent<VaelMoraSceneRuntimeController>();
                ctrl.AutoInitialize = false;
                ctrl.Session = session;

                // Injeta apenas o transform do herói (sem precisar montar todo o mundo 500x500 em EditMode)
                var heroField = typeof(VaelMoraSceneRuntimeController).GetField("_hero", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.IsNotNull(heroField);
                heroGo.transform.position = new Vector3(250f, 1.5f, 62f);
                heroField.SetValue(ctrl, heroGo.transform);

                ctrl.UpdatePetCompanion(0f, visible: true);
                Assert.IsNotNull(ctrl.PetController, "Vael-Mora deve criar e gerenciar PetCompanionController.");
                Assert.AreEqual(1, ctrl.PetController.PetCount, "Pet equipado deve aparecer imediatamente em Vael-Mora.");
                Assert.AreEqual("partoralemao", ctrl.PetController.ActivePetId);
                Assert.IsTrue(ctrl.PetController.ActivePetObject.activeInHierarchy, "Pet deve estar visível na superfície.");

                // Troca para Nave-Abelha via inventário -> troca o modelo 3D imediatamente
                Assert.IsTrue(PlanetDiscover.Core.Items.EquipmentManager.EquipItem(heroUnit, "pet_spacesgip", session.Inventory, out _));
                ctrl.UpdatePetCompanion(0.05f, visible: true);
                Assert.AreEqual("spacesgip", ctrl.PetController.ActivePetId);

                // Ao mergulhar no Abismo 2.5D, o pet fica oculto com segurança e volta na superfície
                ctrl.UpdatePetCompanion(0f, visible: false);
                Assert.IsFalse(ctrl.PetController.ActivePetObject.activeInHierarchy, "No Abismo 2.5D o pet deve ficar oculto.");
                ctrl.UpdatePetCompanion(0.05f, visible: true);
                Assert.IsTrue(ctrl.PetController.ActivePetObject.activeInHierarchy, "Ao voltar para a superfície o pet deve reaparecer.");
            }
            finally
            {
                Object.DestroyImmediate(heroGo);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void VaelMora_SoftParticles_HaveCircularTransparentBorders_AndNeverRenderAsSolidSquares()
        {
            var mistMat = VaelMoraVisuals.SoftParticle("vapor", Color.white, softness: 2.4f, bubbleStyle: false);
            var bubbleMat = VaelMoraVisuals.SoftParticle("bubble", Color.white, softness: 0.65f, bubbleStyle: true);

            Assert.IsNotNull(mistMat);
            Assert.IsNotNull(bubbleMat);
            Assert.AreNotEqual("Universal Render Pipeline/Lit", mistMat.shader.name,
                "Partículas de vapor ácido nunca podem usar URP/Lit sem textura (causa quadrados verdes).");
            Assert.AreNotEqual("Universal Render Pipeline/Lit", bubbleMat.shader.name,
                "Partículas de bolhas nunca podem usar URP/Lit sem textura.");

            var mistTex = VaelMoraVisuals.SoftMistTexture();
            var bubbleTex = VaelMoraVisuals.SoftBubbleTexture();
            Assert.IsNotNull(mistTex);
            Assert.IsNotNull(bubbleTex);

            // Cantos do quad precisam ter alfa 0 absoluto (impede borda quadrada) e o centro/anel precisa ser visível
            Assert.AreEqual(0f, mistTex.GetPixel(0, 0).a, 0.001f, "Canto da textura de névoa deve ser 100% transparente.");
            Assert.Greater(mistTex.GetPixel(mistTex.width / 2, mistTex.height / 2).a, 0.45f, "Centro da névoa deve ser visível.");
            Assert.AreEqual(0f, bubbleTex.GetPixel(0, 0).a, 0.001f, "Canto da textura de bolha deve ser 100% transparente.");
            Assert.Greater(bubbleTex.GetPixel(bubbleTex.width / 2, bubbleTex.height / 2).a, 0.10f, "Interior da bolha deve ser translúcido.");
        }

        [Test]
        public void VaelMora_WorldStructures_RespectPhysics_DivePier_PitRamp_Bubble_AndSolidProps()
        {
            var root = new GameObject("TestVaelMoraPhysicsAudit");
            try
            {
                var w = VaelMoraWorldBuilder.Build(root.transform);
                Physics.SyncTransforms();

                // 1) DivePier: conectado à margem seca com rampa/escada, acima da terra (nunca cortado por morro) e com pilares no leito
                var pier = VaelMoraMapDresser.FindDeep(root.transform, "DivePier");
                var entryRamp = VaelMoraMapDresser.FindDeep(root.transform, "DivePier_EntryRamp");
                Assert.IsNotNull(pier, "DivePier ausente");
                Assert.IsNotNull(entryRamp, "DivePier_EntryRamp (escada de entrada na margem) ausente");
                float pierTopY = pier.position.y + pier.lossyScale.y * 0.5f;
                Assert.GreaterOrEqual(pierTopY, 0.70f, "Topo do DivePier deve ficar acima das ondulações da margem seca");
                Assert.IsNotNull(VaelMoraMapDresser.FindDeep(root.transform, "DivePier_Support_74_L"), "DivePier deve ter pilares ancorados no leito do rio");

                // 2) PressureBubble_Glimpse: submersa abaixo da superfície do rio ácido (não pode sair da água)
                var bubble = VaelMoraMapDresser.FindDeep(root.transform, "PressureBubble_Glimpse");
                Assert.IsNotNull(bubble);
                float bubbleTopY = bubble.position.y + bubble.lossyScale.y * 0.5f;
                Assert.Less(bubbleTopY, VaelMoraWorldBuilder.AcidSurfaceY - 0.5f,
                    $"PressureBubble_Glimpse não pode emergir acima do rio ácido (topo={bubbleTopY:F2} vs rio={VaelMoraWorldBuilder.AcidSurfaceY:F2}).");

                // 3) PitRamp_West: ponta alta precisa alcançar o HallFloor (r >= 20 m) sem vão de queda
                var pitRamp = VaelMoraMapDresser.FindDeep(root.transform, "PitRamp_West");
                Assert.IsNotNull(pitRamp);
                Vector3 highEnd = pitRamp.TransformPoint(new Vector3(0f, 0.5f, -0.5f));
                float rHigh = Vector2.Distance(
                    new Vector2(highEnd.x, highEnd.z),
                    new Vector2(VaelMoraLayout.TempleHallCenter.X, VaelMoraLayout.TempleHallCenter.Z));
                Assert.GreaterOrEqual(rHigh, VaelMoraWorldBuilder.TemplePitOuterRadius,
                    $"Ponta alta de PitRamp_West deve alcançar o piso do salão (r={rHigh:F2} < {VaelMoraWorldBuilder.TemplePitOuterRadius}).");

                // 4) Prismas das Ruínas: cada prisma apoiado em um pedestal sólido no chão (não flutuando no ar)
                for (int i = 0; i < 3; i++)
                    Assert.IsNotNull(VaelMoraMapDresser.FindDeep(root.transform, "PrismBase_" + i), $"PrismBase_{i} ausente");

                // 5) Nave pousada e Ponto de Descanso: possuem colisor físico sólido (não atravessa como fantasma)
                var shipIt = System.Array.Find(w.GetComponentsInChildren<VaelMoraInteractable>(true), it => it.Kind == VmInteractKind.BoardLandingShip);
                Assert.IsNotNull(shipIt);
                Assert.IsNotNull(shipIt.GetComponentInChildren<Collider>(true), "Nave pousada deve ter colisor sólido");
            }
            finally
            {
                Object.DestroyImmediate(root);
                Physics.SyncTransforms();
            }
        }
    }
}
