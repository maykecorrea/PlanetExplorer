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
        public void EnchantGlowRules_ZeroIsClean_OneAwakensWhisperSubtleFilaments_AndAlwaysStaysTransparent()
        {
            var p0 = WeaponEnchantGlowRules.Evaluate(0);
            var p1 = WeaponEnchantGlowRules.Evaluate(1);
            var p2 = WeaponEnchantGlowRules.Evaluate(2);

            Assert.AreEqual(WeaponEnchantGlowStage.None, p0.Stage, "+0 não deve despertar aura!");
            Assert.IsFalse(p0.IsGlowVisible, "+0 não deve ter brilho visível!");
            Assert.IsFalse(p0.HasBladeParticles, "+0 não deve emitir partículas!");
            Assert.IsFalse(p0.HasGeometricFilaments, "+0 não deve emitir fios geométricos!");
            Assert.IsFalse(p0.HasOrbitingSparks, "+0 não deve emitir centelhas orbitais!");
            Assert.IsFalse(p0.HasPermanentHiltRing, "+0 não deve exibir anel rúnico!");
            Assert.AreEqual(0f, p0.BaseEmission);
            Assert.AreEqual(0f, p0.BaseAlpha);
            Assert.AreEqual(0f, p0.BladeSurfaceEmission);
            Assert.AreEqual(0f, p0.ParticleRate);
            Assert.AreEqual(0f, p0.GeometricFilamentRate);
            Assert.AreEqual(0f, p0.TotalParticleRate);
            Assert.AreEqual(0f, p0.LightIntensity);

            // +1: desperta bem fraquinho com aura suave translúcida + partículas finas + pequenos fios geométricos saindo!
            Assert.AreEqual(WeaponEnchantGlowStage.Awakened, p1.Stage);
            Assert.IsTrue(p1.IsGlowVisible, "+1 deve ativar aura translúcida bem sutil!");
            Assert.IsTrue(p1.HasBladeParticles, "+1 deve soltar partículas suaves bem fracas!");
            Assert.IsTrue(p1.HasGeometricFilaments, "+1 deve emitir pequenos fios geométricos saindo da arma!");
            Assert.Greater(p1.ParticleRate, 0f);
            Assert.Greater(p1.GeometricFilamentRate, 0f);
            Assert.LessOrEqual(p1.BaseAlpha, 0.12f, "+1 deve ser bem fraquinho/translúcido!");
            Assert.LessOrEqual(p1.BladeSurfaceEmission, 0.12f, "+1 deve preservar 100% da leitura da arma!");
            Assert.IsFalse(p1.HasOrbitingSparks, "+1 ainda não ativa centelhas orbitais (+4+)");
            Assert.IsFalse(p1.HasPermanentHiltRing, "+1 ainda não ativa anel rúnico permanente (+8+)");

            // +2 claramente mais vivo que +1
            Assert.Greater(p2.BaseEmission, p1.BaseEmission);
            Assert.Greater(p2.BaseAlpha, p1.BaseAlpha);
            Assert.Greater(p2.ParticleRate, p1.ParticleRate);
            Assert.Greater(p2.GeometricFilamentRate, p1.GeometricFilamentRate);
        }

        [Test]
        public void EnchantGlowRules_EscalateStrictlyMonotonically_AndRespectTransparencyCeilingThroughPlus17()
        {
            // Verifica estrita monotonicidade em TODOS os degraus de +1 até +17 + teto rígido de transparência
            for (int lv = 1; lv < WeaponEnchantGlowRules.MaxGlowEnhanceLevel; lv++)
            {
                var cur = WeaponEnchantGlowRules.Evaluate(lv);
                var nxt = WeaponEnchantGlowRules.Evaluate(lv + 1);

                Assert.IsTrue(cur.IsGlowVisible && nxt.IsGlowVisible);
                Assert.IsTrue(cur.HasBladeParticles && nxt.HasBladeParticles);
                Assert.IsTrue(cur.HasGeometricFilaments && nxt.HasGeometricFilaments);
                Assert.Less(cur.BaseEmission, nxt.BaseEmission, $"BaseEmission deve subir de +{lv} para +{lv + 1}");
                Assert.Less(cur.BaseAlpha, nxt.BaseAlpha, $"BaseAlpha deve subir de +{lv} para +{lv + 1}");
                Assert.Less(cur.SheathWidthMultiplier, nxt.SheathWidthMultiplier, $"SheathWidthMultiplier deve subir de +{lv} para +{lv + 1}");
                Assert.Less(cur.BladeSurfaceEmission, nxt.BladeSurfaceEmission, $"BladeSurfaceEmission deve subir de +{lv} para +{lv + 1}");
                Assert.Less(cur.ParticleRate, nxt.ParticleRate, $"ParticleRate deve subir de +{lv} para +{lv + 1}");
                Assert.Less(cur.GeometricFilamentRate, nxt.GeometricFilamentRate, $"GeometricFilamentRate deve subir de +{lv} para +{lv + 1}");
                Assert.Less(cur.TotalParticleRate, nxt.TotalParticleRate, $"TotalParticleRate deve subir de +{lv} para +{lv + 1}");
                Assert.Less(cur.ParticleSize, nxt.ParticleSize, $"ParticleSize deve subir de +{lv} para +{lv + 1}");
                Assert.Less(cur.LightIntensity, nxt.LightIntensity, $"LightIntensity deve subir de +{lv} para +{lv + 1}");
                Assert.Less(cur.LightRange, nxt.LightRange, $"LightRange deve subir de +{lv} para +{lv + 1}");

                // Trava absoluta de transparência: arma 3D SEMPRE visível mesmo no +17!
                Assert.LessOrEqual(nxt.BaseAlpha, WeaponEnchantGlowRules.MaxTransparentBaseAlpha + 0.001f,
                    $"BaseAlpha de +{lv + 1} jamais pode ofuscar a arma 3D!");
                Assert.LessOrEqual(nxt.BladeSurfaceEmission, WeaponEnchantGlowRules.MaxTransparentBladeSurfaceEmission + 0.001f,
                    $"BladeSurfaceEmission de +{lv + 1} jamais pode estourar a textura da arma!");
                Assert.LessOrEqual(nxt.BaseEmission, WeaponEnchantGlowRules.MaxTransparentBaseEmission + 0.001f,
                    $"BaseEmission de +{lv + 1} jamais pode virar bloco branco ofuscante!");
            }

            // Verifica marcos explícitos +1 < +2 < +4 < +5 < +7 < +11 < +17
            int[] milestones = { 1, 2, 4, 5, 7, 11, 17 };
            for (int i = 0; i < milestones.Length - 1; i++)
            {
                var a = WeaponEnchantGlowRules.Evaluate(milestones[i]);
                var b = WeaponEnchantGlowRules.Evaluate(milestones[i + 1]);
                Assert.Less(a.BaseEmission, b.BaseEmission, $"+{milestones[i]} < +{milestones[i + 1]} BaseEmission");
                Assert.Less(a.BladeSurfaceEmission, b.BladeSurfaceEmission, $"+{milestones[i]} < +{milestones[i + 1]} BladeSurfaceEmission");
                Assert.Less(a.ParticleRate, b.ParticleRate, $"+{milestones[i]} < +{milestones[i + 1]} ParticleRate");
                Assert.Less(a.GeometricFilamentRate, b.GeometricFilamentRate, $"+{milestones[i]} < +{milestones[i + 1]} GeometricFilamentRate");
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
                "Filigrana da adaga deve envolver POR FORA da largura da lâmina sem Z-oclusão!");
            Assert.Greater(dsy * WeaponEnchantGlowRules.ShardSpikeLength, 0.55f,
                "Filigrana da adaga deve cobrir o comprimento inteiro da lâmina no eixo Y!");
            Assert.Greater(dsz * WeaponEnchantGlowRules.ShardSpikeHalfDepth, 0.09f * 0.5f,
                "Filigrana da adaga deve envolver POR FORA da espessura Z da lâmina!");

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
        public void WeaponBladeAuraController_RuntimeComponents_ActivateSubtlyAtPlus1_AndEscalateThroughPlus17()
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

                // +0: ZERO brilho, ZERO partículas, ZERO fios geométricos, ZERO luz
                Assert.IsTrue(aura.IsConfigured);
                Assert.IsFalse(aura.IsAuraCurrentlyVisible, "+0 não deve ter aura!");
                Assert.IsFalse(aura.AreBladeParticlesActive, "+0 não deve ter partículas!");
                Assert.IsFalse(aura.AreGeometricFilamentsActive, "+0 não deve ter fios geométricos!");
                Assert.AreEqual(0f, aura.ActiveParticleRate);
                Assert.AreEqual(0f, aura.ActiveGeometricFilamentRate);
                Assert.AreEqual(0f, aura.ActiveLightIntensity);
                Assert.AreEqual(Quaternion.identity, aura.SheathTransform.localRotation);
                Assert.AreEqual(Quaternion.identity, aura.HiltRingTransform.localRotation);

                // +1: desperta bem fraquinho — névoa suave + pequenos fios geométricos + transparência alta!
                aura.SetEnhanceLevel(1);
                Assert.AreEqual(1, aura.CurrentEnhanceLevel);
                Assert.IsTrue(aura.IsAuraCurrentlyVisible, "+1 deve ativar aura translúcida suave!");
                Assert.IsTrue(aura.AreBladeParticlesActive, "+1 deve ativar partículas suaves!");
                Assert.IsTrue(aura.AreGeometricFilamentsActive, "+1 deve ativar fios geométricos saindo da arma!");
                Assert.IsFalse(aura.AreOrbitSparksActive, "+1 ainda não ativa centelhas orbitais (+4+)");
                Assert.Greater(aura.ActiveParticleRate, 0f);
                Assert.Greater(aura.ActiveGeometricFilamentRate, 0f);
                Assert.LessOrEqual(aura.CurrentGlowProfile.BaseAlpha, 0.12f);
                Assert.AreEqual(ParticleSystemScalingMode.Shape, aura.BladeParticles.main.scalingMode);
                Assert.AreEqual(ParticleSystemScalingMode.Shape, aura.GeometricFilaments.main.scalingMode);
                var psr = aura.BladeParticles.GetComponent<ParticleSystemRenderer>();
                Assert.IsNotNull(psr.sharedMaterial, "Partículas precisam de material URP válido!");
                var fpsr = aura.GeometricFilaments.GetComponent<ParticleSystemRenderer>();
                Assert.AreEqual(ParticleSystemRenderMode.Stretch, fpsr.renderMode, "Fios geométricos devem renderizar esticados!");

                if (baseMat != null && baseMat.HasProperty("_EmissionColor"))
                {
                    Assert.Greater(aura.EnhancedWeaponMaterialCount, 0);
                    Assert.IsTrue(mr.sharedMaterial.IsKeywordEnabled("_EMISSION"));
                }

                // Marcos +1 < +2 < +4 < +5 < +7 < +11 < +17 no componente real (sempre translúcido!)
                int[] milestones = { 1, 2, 4, 5, 7, 11, 17 };
                float prevEm = -1f, prevSurf = -1f, prevRate = -1f, prevFil = -1f, prevTotal = -1f, prevLight = -1f;
                for (int i = 0; i < milestones.Length; i++)
                {
                    int lv = milestones[i];
                    aura.SetEnhanceLevel(lv);
                    Assert.AreEqual(lv, aura.CurrentEnhanceLevel, $"SetEnhanceLevel({lv}) não deve truncar!");
                    Assert.Greater(aura.CurrentGlowProfile.BaseEmission, prevEm, $"BaseEmission +{lv}");
                    Assert.Greater(aura.ActiveBladeSurfaceEmission, prevSurf, $"BladeSurfaceEmission +{lv}");
                    Assert.Greater(aura.ActiveParticleRate, prevRate, $"ActiveParticleRate +{lv}");
                    Assert.Greater(aura.ActiveGeometricFilamentRate, prevFil, $"ActiveGeometricFilamentRate +{lv}");
                    Assert.Greater(aura.ActiveTotalParticleRate, prevTotal, $"ActiveTotalParticleRate +{lv}");
                    Assert.Greater(aura.ActiveLightIntensity, prevLight, $"ActiveLightIntensity +{lv}");
                    Assert.LessOrEqual(aura.CurrentGlowProfile.BaseAlpha, WeaponEnchantGlowRules.MaxTransparentBaseAlpha + 0.001f);

                    if (lv >= 4) Assert.IsTrue(aura.AreOrbitSparksActive, $"+{lv} deve ativar centelhas orbitais!");
                    if (lv >= 8) Assert.IsTrue(aura.IsPermanentHiltRingVisible, $"+{lv} deve exibir anel rúnico permanente!");

                    prevEm = aura.CurrentGlowProfile.BaseEmission;
                    prevSurf = aura.ActiveBladeSurfaceEmission;
                    prevRate = aura.ActiveParticleRate;
                    prevFil = aura.ActiveGeometricFilamentRate;
                    prevTotal = aura.ActiveTotalParticleRate;
                    prevLight = aura.ActiveLightIntensity;
                }

                // Queda para +0 desliga tudo e restaura keyword _EMISSION original
                aura.SetEnhanceLevel(0);
                Assert.IsFalse(aura.IsAuraCurrentlyVisible);
                Assert.IsFalse(aura.AreBladeParticlesActive);
                Assert.IsFalse(aura.AreGeometricFilamentsActive);
                Assert.IsFalse(aura.AreOrbitSparksActive);
                Assert.IsFalse(aura.IsPermanentHiltRingVisible);
                Assert.AreEqual(0f, aura.ActiveLightIntensity);
                if (baseMat != null && baseMat.HasProperty("_EmissionColor"))
                    Assert.IsFalse(mr.sharedMaterial.IsKeywordEnabled("_EMISSION"),
                        "Voltar para +0 deve desligar _EMISSION quando o material original não era emissivo!");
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
