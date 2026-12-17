using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests
{
    public sealed class WeaponEnchantGlowVfxTests
    {
        [Test]
        public void EnchantGlowRules_ZeroAndOneHaveNoGlowOrParticles_AndTwoAwakensSubtleParticlesAndGlow()
        {
            var p0 = WeaponEnchantGlowRules.Evaluate(0);
            var p1 = WeaponEnchantGlowRules.Evaluate(1);
            var p2 = WeaponEnchantGlowRules.Evaluate(2);

            foreach (var p in new[] { p0, p1 })
            {
                Assert.AreEqual(WeaponEnchantGlowStage.None, p.Stage, $"+{p.EnhanceLevel} não deve despertar aura!");
                Assert.IsFalse(p.IsGlowVisible, $"+{p.EnhanceLevel} não deve ter brilho visível!");
                Assert.IsFalse(p.HasBladeParticles, $"+{p.EnhanceLevel} não deve emitir partículas!");
                Assert.IsFalse(p.HasOrbitingSparks, $"+{p.EnhanceLevel} não deve emitir centelhas orbitais!");
                Assert.IsFalse(p.HasPermanentHiltRing, $"+{p.EnhanceLevel} não deve exibir anel rúnico!");
                Assert.AreEqual(0f, p.BaseEmission);
                Assert.AreEqual(0f, p.BaseAlpha);
                Assert.AreEqual(0f, p.BladeSurfaceEmission);
                Assert.AreEqual(0f, p.ParticleRate);
                Assert.AreEqual(0f, p.TotalParticleRate);
                Assert.AreEqual(0f, p.LightIntensity);
            }

            Assert.AreEqual(WeaponEnchantGlowStage.Awakened, p2.Stage);
            Assert.IsTrue(p2.IsGlowVisible, "+2 já deve ativar brilho sutil visível na lâmina!");
            Assert.IsTrue(p2.HasBladeParticles, "+2 já deve soltar partículas luminosas sutis na arma!");
            Assert.Greater(p2.ParticleRate, 0f, "+2 deve ter taxa positiva de partículas!");
            Assert.Greater(p2.BaseEmission, 0f, "+2 deve ter emissão positiva na bainha!");
            Assert.Greater(p2.BaseAlpha, 0f, "+2 deve ter opacidade positiva na bainha!");
            Assert.Greater(p2.BladeSurfaceEmission, 0f, "+2 deve aplicar brilho emissivo sutil na superfície da arma!");
            Assert.Greater(p2.LightIntensity, 0f, "+2 deve acender luz local suave na arma!");
            Assert.IsFalse(p2.HasPermanentHiltRing, "+2 ainda não deve ter anel rúnico permanente!");
        }

        [Test]
        public void EnchantGlowRules_EscalateStrictlyMonotonically_AcrossEveryLevelAndKeyMilestones()
        {
            // Verifica estrita monotonicidade em TODOS os degraus de +2 até +17
            for (int lv = 2; lv < WeaponEnchantGlowRules.MaxGlowEnhanceLevel; lv++)
            {
                var cur = WeaponEnchantGlowRules.Evaluate(lv);
                var nxt = WeaponEnchantGlowRules.Evaluate(lv + 1);

                Assert.IsTrue(cur.IsGlowVisible && nxt.IsGlowVisible);
                Assert.IsTrue(cur.HasBladeParticles && nxt.HasBladeParticles);
                Assert.Less(cur.BaseEmission, nxt.BaseEmission, $"BaseEmission deve subir de +{lv} para +{lv + 1}");
                Assert.Less(cur.BaseAlpha, nxt.BaseAlpha, $"BaseAlpha deve subir de +{lv} para +{lv + 1}");
                Assert.Less(cur.SheathWidthMultiplier, nxt.SheathWidthMultiplier, $"SheathWidthMultiplier deve subir de +{lv} para +{lv + 1}");
                Assert.Less(cur.BladeSurfaceEmission, nxt.BladeSurfaceEmission, $"BladeSurfaceEmission deve subir de +{lv} para +{lv + 1}");
                Assert.Less(cur.ParticleRate, nxt.ParticleRate, $"ParticleRate deve subir de +{lv} para +{lv + 1}");
                Assert.Less(cur.TotalParticleRate, nxt.TotalParticleRate, $"TotalParticleRate deve subir de +{lv} para +{lv + 1}");
                Assert.Less(cur.ParticleSize, nxt.ParticleSize, $"ParticleSize deve subir de +{lv} para +{lv + 1}");
                Assert.Less(cur.LightIntensity, nxt.LightIntensity, $"LightIntensity deve subir de +{lv} para +{lv + 1}");
                Assert.Less(cur.LightRange, nxt.LightRange, $"LightRange deve subir de +{lv} para +{lv + 1}");
            }

            // Verifica marcos explícitos +2 < +4 < +5 < +7 < +11 < +17
            int[] milestones = { 2, 4, 5, 7, 11, 17 };
            for (int i = 0; i < milestones.Length - 1; i++)
            {
                var a = WeaponEnchantGlowRules.Evaluate(milestones[i]);
                var b = WeaponEnchantGlowRules.Evaluate(milestones[i + 1]);
                Assert.Less(a.BaseEmission, b.BaseEmission, $"+{milestones[i]} < +{milestones[i + 1]} BaseEmission");
                Assert.Less(a.BladeSurfaceEmission, b.BladeSurfaceEmission, $"+{milestones[i]} < +{milestones[i + 1]} BladeSurfaceEmission");
                Assert.Less(a.ParticleRate, b.ParticleRate, $"+{milestones[i]} < +{milestones[i + 1]} ParticleRate");
                Assert.Less(a.TotalParticleRate, b.TotalParticleRate, $"+{milestones[i]} < +{milestones[i + 1]} TotalParticleRate");
                Assert.Less(a.LightIntensity, b.LightIntensity, $"+{milestones[i]} < +{milestones[i + 1]} LightIntensity");
            }

            // Marcos de camadas adicionais: centelhas orbitais no +4+, anel rúnico permanente no +8+
            Assert.IsFalse(WeaponEnchantGlowRules.Evaluate(3).HasOrbitingSparks);
            Assert.IsTrue(WeaponEnchantGlowRules.Evaluate(4).HasOrbitingSparks);
            Assert.Greater(WeaponEnchantGlowRules.Evaluate(4).OrbitSparkRate, 0f);
            Assert.Less(WeaponEnchantGlowRules.Evaluate(4).OrbitSparkRate, WeaponEnchantGlowRules.Evaluate(5).OrbitSparkRate);
            Assert.Less(WeaponEnchantGlowRules.Evaluate(5).OrbitSparkRate, WeaponEnchantGlowRules.Evaluate(7).OrbitSparkRate);
            Assert.Less(WeaponEnchantGlowRules.Evaluate(7).OrbitSparkRate, WeaponEnchantGlowRules.Evaluate(11).OrbitSparkRate);
            Assert.Less(WeaponEnchantGlowRules.Evaluate(11).OrbitSparkRate, WeaponEnchantGlowRules.Evaluate(17).OrbitSparkRate);

            Assert.IsFalse(WeaponEnchantGlowRules.Evaluate(7).HasPermanentHiltRing);
            Assert.IsTrue(WeaponEnchantGlowRules.Evaluate(8).HasPermanentHiltRing);
            Assert.IsTrue(WeaponEnchantGlowRules.Evaluate(17).HasPermanentHiltRing);
        }

        [Test]
        public void SheathFitScale_AlwaysWrapsOutsideBladeMesh_ForShortDaggerAndGreatsword()
        {
            // Adaga curta (ex.: w1m_t1_adaga_obsidiana: 0.22 x 0.55 x 0.09)
            WeaponEnchantGlowRules.ComputeSheathFitScale(0.22f, 0.55f, 0.09f, usesShardSpikeMesh: true,
                out float dsx, out float dsy, out float dsz);
            Assert.Greater(dsx * WeaponEnchantGlowRules.ShardSpikeHalfWidth, 0.22f * 0.5f,
                "Bainha da adaga deve envolver POR FORA da largura da lâmina sem Z-oclusão!");
            Assert.Greater(dsy * WeaponEnchantGlowRules.ShardSpikeLength, 0.55f,
                "Bainha da adaga deve cobrir o comprimento inteiro da lâmina no eixo Y!");
            Assert.Greater(dsz * WeaponEnchantGlowRules.ShardSpikeHalfDepth, 0.09f * 0.5f,
                "Bainha da adaga deve envolver POR FORA da espessura Z da lâmina!");

            // Espadão 2M (ex.: void_greatsword: 0.35 x 1.35 x 0.35)
            WeaponEnchantGlowRules.ComputeSheathFitScale(0.35f, 1.35f, 0.35f, usesShardSpikeMesh: true,
                out float gsx, out float gsy, out float gsz);
            Assert.Greater(gsx * WeaponEnchantGlowRules.ShardSpikeHalfWidth, 0.35f * 0.5f);
            Assert.Greater(gsy * WeaponEnchantGlowRules.ShardSpikeLength, 1.35f);
            Assert.Greater(gsz * WeaponEnchantGlowRules.ShardSpikeHalfDepth, 0.35f * 0.5f);

            // Fallback Capsule (radius 0.5, height 2.0)
            WeaponEnchantGlowRules.ComputeSheathFitScale(0.22f, 0.55f, 0.09f, usesShardSpikeMesh: false,
                out float csx, out float csy, out float csz);
            Assert.Greater(csx * 0.5f, 0.22f * 0.5f);
            Assert.Greater(csy * 2.0f, 0.55f);
            Assert.Greater(csz * 0.5f, 0.09f * 0.5f);
        }

        [Test]
        public void WeaponBladeAuraController_RuntimeComponents_ActivateAtPlus2_AndEscalateThroughPlus17()
        {
            var swordGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            swordGo.name = "TestEnchantedDagger";
            swordGo.transform.localScale = new Vector3(0.14f, 0.65f, 0.06f);
            var mr = swordGo.GetComponent<MeshRenderer>();
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material baseMat = litShader != null ? new Material(litShader) : null;
            if (baseMat != null)
            {
                if (baseMat.HasProperty("_EmissionColor")) baseMat.SetColor("_EmissionColor", Color.black);
                baseMat.DisableKeyword("_EMISSION");
                mr.sharedMaterial = baseMat;
            }

            try
            {
                var aura = swordGo.AddComponent<WeaponBladeAuraController>();
                aura.ConfigureForWeapon(swordGo.transform, "Models/Weapons/w1m_t1_adaga_obsidiana", initialEnhanceLevel: 0);

                // +0 e +1: ZERO brilho, ZERO partículas, ZERO luz, ZERO emissão na superfície
                Assert.IsTrue(aura.IsConfigured);
                Assert.IsFalse(aura.IsAuraCurrentlyVisible, "+0 não deve ter aura!");
                Assert.IsFalse(aura.AreBladeParticlesActive, "+0 não deve ter partículas!");
                Assert.AreEqual(0f, aura.ActiveParticleRate);
                Assert.AreEqual(0f, aura.ActiveLightIntensity);
                Assert.AreEqual(Quaternion.identity, aura.SheathTransform.localRotation,
                    "Sheath root deve manter localRotation = identity (correção Z-up isolada no filho MeshAxis)!");
                Assert.AreEqual(Quaternion.identity, aura.HiltRingTransform.localRotation,
                    "Hilt ring root deve manter localRotation = identity para girar limpo ao redor do eixo Y!");

                aura.SetEnhanceLevel(1);
                Assert.IsFalse(aura.IsAuraCurrentlyVisible, "+1 não deve ter aura!");
                Assert.IsFalse(aura.AreBladeParticlesActive, "+1 não deve ter partículas!");
                Assert.AreEqual(0f, aura.ActiveParticleRate);

                // +2: já desperta aura + partículas + emissão na lâmina + luz local!
                aura.SetEnhanceLevel(2);
                Assert.AreEqual(2, aura.CurrentEnhanceLevel);
                Assert.IsTrue(aura.IsAuraCurrentlyVisible, "+2 deve ativar aura visível!");
                Assert.IsTrue(aura.AreBladeParticlesActive, "+2 deve ativar partículas visíveis!");
                Assert.IsFalse(aura.AreOrbitSparksActive, "+2 ainda não ativa centelhas orbitais (+4+)");
                Assert.Greater(aura.ActiveParticleRate, 0f);
                Assert.Greater(aura.ActiveBladeSurfaceEmission, 0f);
                Assert.Greater(aura.ActiveLightIntensity, 0f);
                Assert.AreEqual(ParticleSystemScalingMode.Shape, aura.BladeParticles.main.scalingMode,
                    "ScalingMode.Shape evita deformação de partículas em rigs Mixamo 0.01/76!");
                var psr = aura.BladeParticles.GetComponent<ParticleSystemRenderer>();
                Assert.IsNotNull(psr.sharedMaterial, "Partículas precisam de material URP válido!");

                if (baseMat != null && baseMat.HasProperty("_EmissionColor"))
                {
                    Assert.Greater(aura.EnhancedWeaponMaterialCount, 0, "Deve preparar material emissivo da superfície da arma!");
                    Assert.IsTrue(mr.sharedMaterial.IsKeywordEnabled("_EMISSION"),
                        "URP Lit _EMISSION keyword DEVE estar habilitada em +2 para o brilho na lâmina funcionar!");
                }

                // Marcos +2 < +4 < +5 < +7 < +11 < +17 no componente real (sem clamp em +11!)
                int[] milestones = { 2, 4, 5, 7, 11, 17 };
                float prevEm = -1f, prevSurf = -1f, prevRate = -1f, prevTotal = -1f, prevLight = -1f;
                for (int i = 0; i < milestones.Length; i++)
                {
                    int lv = milestones[i];
                    aura.SetEnhanceLevel(lv);
                    Assert.AreEqual(lv, aura.CurrentEnhanceLevel, $"SetEnhanceLevel({lv}) não deve truncar!");
                    Assert.Greater(aura.CurrentGlowProfile.BaseEmission, prevEm, $"BaseEmission +{lv}");
                    Assert.Greater(aura.ActiveBladeSurfaceEmission, prevSurf, $"BladeSurfaceEmission +{lv}");
                    Assert.Greater(aura.ActiveParticleRate, prevRate, $"ActiveParticleRate +{lv}");
                    Assert.Greater(aura.ActiveTotalParticleRate, prevTotal, $"ActiveTotalParticleRate +{lv}");
                    Assert.Greater(aura.ActiveLightIntensity, prevLight, $"ActiveLightIntensity +{lv}");

                    if (lv >= 4) Assert.IsTrue(aura.AreOrbitSparksActive, $"+{lv} deve ativar centelhas orbitais!");
                    if (lv >= 8) Assert.IsTrue(aura.IsPermanentHiltRingVisible, $"+{lv} deve exibir anel rúnico permanente!");

                    prevEm = aura.CurrentGlowProfile.BaseEmission;
                    prevSurf = aura.ActiveBladeSurfaceEmission;
                    prevRate = aura.ActiveParticleRate;
                    prevTotal = aura.ActiveTotalParticleRate;
                    prevLight = aura.ActiveLightIntensity;
                }

                // Queda para +1 / +0 desliga tudo e restaura keyword _EMISSION original
                aura.SetEnhanceLevel(1);
                Assert.IsFalse(aura.IsAuraCurrentlyVisible);
                Assert.IsFalse(aura.AreBladeParticlesActive);
                Assert.IsFalse(aura.AreOrbitSparksActive);
                Assert.IsFalse(aura.IsPermanentHiltRingVisible);
                Assert.AreEqual(0f, aura.ActiveLightIntensity);
                if (baseMat != null && baseMat.HasProperty("_EmissionColor"))
                    Assert.IsFalse(mr.sharedMaterial.IsKeywordEnabled("_EMISSION"),
                        "Voltar para +1 deve desligar _EMISSION quando o material original não era emissivo!");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(swordGo);
                if (baseMat != null) UnityEngine.Object.DestroyImmediate(baseMat);
            }
        }

        [Test]
        public void CharacterWeaponAttachmentController_DualWieldAndLiveEnchantRefresh_SyncBothHands()
        {
            var heroGo = new GameObject("TestDualWieldHero");
            var rightHand = new GameObject("mixamorig:RightHand");
            rightHand.transform.SetParent(heroGo.transform, false);
            var leftHand = new GameObject("mixamorig:LeftHand");
            leftHand.transform.SetParent(heroGo.transform, false);
            var leftForeArm = new GameObject("mixamorig:LeftForeArm");
            leftForeArm.transform.SetParent(heroGo.transform, false);

            try
            {
                var ctrl = heroGo.AddComponent<CharacterWeaponAttachmentController>();
                var unit = new CombatUnitState
                {
                    UnitId = "hero_captain",
                    Name = "Hero",
                    EquippedWeaponId = "eq_sword_iron",
                    EquippedShieldOrOffhandId = "eq_plasmablade"
                };
                var enchants = new WeaponEnchantProgressState();
                enchants.GetOrCreate("eq_sword_iron").EnhanceLevel = 2;
                enchants.GetOrCreate("eq_plasmablade").EnhanceLevel = 5;

                ctrl.ApplyLoadoutForUnit(unit, "hero_captain", enchants);

                Assert.IsNotNull(ctrl.RightHandWeapon, "Arma direita deve ser acoplada!");
                Assert.IsNotNull(ctrl.LeftHandWeaponOrShield, "2ª arma na mão esquerda (dual-wield) deve ser acoplada!");
                Assert.IsFalse(ctrl.ActiveLeftIsShield, "Mão esquerda está com 2ª arma 1M, não escudo!");
                Assert.IsNotNull(ctrl.RightBladeAura);
                Assert.IsNotNull(ctrl.LeftBladeAura);

                Assert.AreEqual(2, ctrl.RightBladeAura.CurrentEnhanceLevel);
                Assert.IsTrue(ctrl.RightBladeAura.IsAuraCurrentlyVisible);
                Assert.IsTrue(ctrl.RightBladeAura.AreBladeParticlesActive, "Mão direita +2 já deve emitir partículas!");

                Assert.AreEqual(5, ctrl.LeftBladeAura.CurrentEnhanceLevel);
                Assert.IsTrue(ctrl.LeftBladeAura.IsAuraCurrentlyVisible);
                Assert.IsTrue(ctrl.LeftBladeAura.AreOrbitSparksActive, "Mão esquerda +5 deve ter partículas + centelhas orbitais!");
                Assert.Greater(ctrl.LeftBladeAura.ActiveTotalParticleRate, ctrl.RightBladeAura.ActiveTotalParticleRate);

                Assert.IsTrue(ctrl.IsShowingLoadoutOf(unit), "Loadout e níveis de encantamento acabaram de ser aplicados!");

                // Simula encantamento ao vivo (+2 -> +7 na direita e +5 -> +14 na esquerda)
                enchants.GetOrCreate("eq_sword_iron").EnhanceLevel = 7;
                enchants.GetOrCreate("eq_plasmablade").EnhanceLevel = 14;
                Assert.IsFalse(ctrl.IsShowingLoadoutOf(unit),
                    "IsShowingLoadoutOf deve detectar alteração no nível de encantamento das armas!");

                bool refreshed = ctrl.RefreshBoundWeaponEnchants();
                Assert.IsTrue(refreshed, "RefreshBoundWeaponEnchants deve detectar e aplicar os novos níveis!");
                Assert.AreEqual(7, ctrl.RightBladeAura.CurrentEnhanceLevel);
                Assert.AreEqual(14, ctrl.LeftBladeAura.CurrentEnhanceLevel);
                Assert.IsTrue(ctrl.RightBladeAura.AreOrbitSparksActive);
                Assert.IsTrue(ctrl.LeftBladeAura.IsPermanentHiltRingVisible);
                Assert.IsTrue(ctrl.IsShowingLoadoutOf(unit));

                // Par acoplado em ambas as mãos (eq_dual_pistols, AttachToBothSides = true)
                unit.EquippedWeaponId = "eq_dual_pistols";
                unit.EquippedShieldOrOffhandId = null;
                enchants.GetOrCreate("eq_dual_pistols").EnhanceLevel = 4;
                ctrl.ApplyLoadoutForUnit(unit, "hero_captain", enchants);

                Assert.IsNotNull(ctrl.RightBladeAura);
                Assert.IsNotNull(ctrl.LeftBladeAura);
                Assert.AreEqual(4, ctrl.RightBladeAura.CurrentEnhanceLevel);
                Assert.AreEqual(4, ctrl.LeftBladeAura.CurrentEnhanceLevel);
                Assert.IsTrue(ctrl.RightBladeAura.AreOrbitSparksActive);
                Assert.IsTrue(ctrl.LeftBladeAura.AreOrbitSparksActive);

                // Escudo na esquerda NÃO deve receber aura de lâmina
                unit.EquippedWeaponId = "eq_sword_iron";
                unit.EquippedShieldOrOffhandId = "eq_shield_aegis";
                ctrl.ApplyLoadoutForUnit(unit, "hero_captain", enchants);
                Assert.IsTrue(ctrl.ActiveLeftIsShield);
                Assert.IsNull(ctrl.LeftBladeAura, "Escudo não deve receber WeaponBladeAuraController!");
                Assert.AreEqual(7, ctrl.RightBladeAura.CurrentEnhanceLevel);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(heroGo);
            }
        }
    }
}
