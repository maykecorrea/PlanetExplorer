using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    public class PoE2SkillsFieldAndVfxTests
    {
        [Test]
        public void DesktopVfxPipeline_All8Shaders_Templates_And3NewFlowTextures_LoadCleanly()
        {
            Assert.AreEqual(9, VfxObjectPoolAndLibrary.ShaderNames.Length);
            Assert.AreEqual(9, VfxObjectPoolAndLibrary.MaterialTemplatePaths.Length);

            foreach (VfxShaderKind sk in Enum.GetValues(typeof(VfxShaderKind)))
            {
                var mat = VfxObjectPoolAndLibrary.GetTemplateMaterial(sk);
                Assert.IsNotNull(mat, $"Template material ausente para {sk}");
                Assert.IsNotNull(mat.shader, $"Shader nulo em {sk}");
                Assert.IsTrue(mat.shader.isSupported, $"Shader nao suportado: {mat.shader.name}");
            }

            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/VFX/vfx_tactical_field_ring"), "Faltando vfx_tactical_field_ring.png");
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/VFX/vfx_vortex_swirl"), "Faltando vfx_vortex_swirl.png");
            Assert.IsNotNull(Resources.Load<Texture2D>("Textures/VFX/vfx_fractal_lightning_atlas"), "Faltando vfx_fractal_lightning_atlas.png");
        }

        [Test]
        public void CombatFieldEntitySystem_Synergies_Empowerment_Resonance_Detonation_AndCleanExpiry()
        {
            var arena = new RealTimeTacticalCombatEngine(new System.Random(42));
            var hero = new FFXICombatant
            {
                UnitId = "hero_1",
                Name = "Kael",
                IsPlayerTeam = true,
                MaxHp = 3000,
                CurrentHp = 3000,
                MaxMp = 800,
                CurrentMp = 800,
                Int = 140,
                PositionX = 0f,
                PositionZ = 0f
            };
            var mob1 = new FFXICombatant
            {
                UnitId = "mob_1",
                Name = "Caçador de Orbe",
                IsPlayerTeam = false,
                MaxHp = 4500,
                CurrentHp = 4500,
                PositionX = 3.2f,
                PositionZ = 0f
            };
            var mob2 = new FFXICombatant
            {
                UnitId = "mob_2",
                Name = "Sentinela Abissal",
                IsPlayerTeam = false,
                MaxHp = 4500,
                CurrentHp = 4500,
                PositionX = 5.4f,
                PositionZ = 1.6f
            };
            arena.AddCombatant(hero);
            arena.AddCombatant(mob1);
            arena.AddCombatant(mob2);

            // 1. Tempestade Soberana -> cria GroundField e amplifica herói dentro dele
            int fieldDmg = arena.CastStormPilotSkill("hero_1", "mob_1", "storm_sovereign_field");
            Assert.Greater(fieldDmg, 0);
            Assert.IsTrue(arena.FieldEntities.IsUnitEmpoweredByField(hero, out var activeField));
            Assert.IsNotNull(activeField);

            // 2. Orbe Vórtice -> cria FloatingOrb detonável sobre mob_1
            int orbInitDmg = arena.CastStormPilotSkill("hero_1", "mob_1", "storm_vortex_orb");
            Assert.Greater(orbInitDmg, 0);
            Assert.IsTrue(arena.FieldEntities.HasDetonatableOrbForTeam(true, out _));

            // 3. Arco Fractal dentro do Campo -> encadeia em múltiplos inimigos + dispara ressonância do Orbe!
            int mob2HpBefore = mob2.CurrentHp;
            int arcDmg = arena.CastStormPilotSkill("hero_1", "mob_1", "storm_fractal_arc");
            Assert.Greater(arcDmg, 0);
            Assert.Less(mob2.CurrentHp, mob2HpBefore, "Arco Fractal amplificado deveria saltar para mob_2!");

            // 4. Juízo Celestial sobre o Orbe Vórtice -> DETONA o Orbe em 1.85x AoE + Stun + consome o Orbe!
            int judgDmg = arena.CastStormPilotSkill("hero_1", "mob_1", "storm_sky_judgment");
            Assert.Greater(judgDmg, 350, "Juízo Celestial + Detonação de Orbe deveria causar dano massivo!");
            Assert.IsFalse(arena.FieldEntities.HasDetonatableOrbForTeam(true, out _), "Orbe deveria ser consumido na detonação!");
            Assert.IsTrue(mob1.HasStatus(StatusEffectType.Stun), "Detonação de Orbe deveria aplicar Stun!");

            // 5. Expiração limpa após 10s sem entidades órfãs
            for (int i = 0; i < 20; i++)
                arena.Tick(0.6f);
            Assert.AreEqual(0, arena.FieldEntities.ActiveEntities.Count, "Todas as entidades deveriam expirar após 12s.");
        }

        [Test]
        public void ShadowlessLightPool_FractalLightningFlipbook_AndField3DController_ZeroExceptions()
        {
            VfxDynamicLightPool.ReleaseAll();
            for (int i = 0; i < 12; i++)
                VfxDynamicLightPool.SpawnFlashLight(new Vector3(i, 0f, 0f), Color.cyan, 10f, 8f, 0.3f);
            Assert.LessOrEqual(VfxDynamicLightPool.ActiveLightCount, VfxDynamicLightPool.MaxSimultaneousLights);

            var sustained = VfxDynamicLightPool.AcquireSustainedLight(Vector3.zero, Color.blue, 6f, 9f);
            Assert.IsTrue(sustained.IsValid);
            VfxDynamicLightPool.UpdateSustainedLight(sustained, Vector3.one, 1.2f);
            VfxDynamicLightPool.ReleaseSustainedLight(sustained);

            ProceduralFractalLightningRenderer.SpawnSkyStrike(Vector3.zero, Color.cyan, 16f, 3, 0.3f);
            ProceduralFractalLightningRenderer.SpawnChainArc(Vector3.zero, new Vector3(4f, 1f, 2f), Color.cyan, 2, 0.2f, 0.25f);
            ProceduralFractalLightningRenderer.SpawnPerimeterCrawlers(Vector3.zero, 6f, Color.blue, 4, 0.25f);
            ProceduralFractalLightningRenderer.SpawnRadialImpactStreaks(Vector3.zero, 6f, Color.white, 8, 0.3f);
            Assert.IsTrue(ProceduralFractalLightningRenderer.HasCustomFlipbookAtlas, "Flipbook 4x2 deve ser detectado automaticamente!");
            Assert.Greater(ProceduralFractalLightningRenderer.ActiveBoltCount, 0);

            var host = new GameObject("TestField3DHost");
            var ctrl = host.AddComponent<CombatFieldEntity3DController>();
            var arena = new RealTimeTacticalCombatEngine(new System.Random(7));
            var h = new FFXICombatant { UnitId = "h", Name = "H", IsPlayerTeam = true, MaxHp = 2000, CurrentHp = 2000, MaxMp = 500, CurrentMp = 500 };
            var m = new FFXICombatant { UnitId = "m", Name = "M", IsPlayerTeam = false, MaxHp = 2000, CurrentHp = 2000, PositionX = 2f };
            arena.AddCombatant(h);
            arena.AddCombatant(m);
            arena.CastStormPilotSkill("h", "m", "storm_sovereign_field");
            arena.CastStormPilotSkill("h", "m", "storm_vortex_orb");

            ctrl.SyncWithEngine(arena, (x, z, y) => new Vector3(x, y, z), _ => Vector3.up, 0.016f);
            Assert.AreEqual(2, ctrl.ActiveVisualFieldCount, "GroundField + FloatingOrb devem renderizar simultaneamente em 3D!");
            ctrl.ClearAll();
            Assert.AreEqual(0, ctrl.ActiveVisualFieldCount);
            VfxDynamicLightPool.ReleaseAll();
            UnityEngine.Object.DestroyImmediate(host);
        }

        [Test]
        public void OverheadDebuffSigils_All18DebuffsSpawnAndClear_AndTargetHeaderHudRefreshes()
        {
            Assert.AreEqual(18, AetherStatusVfx3DController.All18DebuffTypes.Length);

            var unitGo = new GameObject("TestDebuffTarget");
            var statusCtrl = unitGo.AddComponent<AetherStatusVfx3DController>();
            var unit = new CombatUnitState { UnitId = "enemy_test", Name = "Alvo", BaseMaxHp = 1000, CurrentHp = 1000 };
            statusCtrl.BindUnit(unit);

            foreach (var debuff in AetherStatusVfx3DController.All18DebuffTypes)
            {
                unit.Statuses.Clear();
                unit.Statuses.Add(new ActiveStatusEffect { Type = debuff, RemainingSeconds = 5f });
                statusCtrl.SyncActiveStatuses();
                Assert.AreEqual(1, statusCtrl.ActiveOverheadDebuffSigilCount, $"Sigilo acima da cabeça não nasceu para o debuff {debuff}");
            }

            unit.Statuses.Clear();
            statusCtrl.SyncActiveStatuses();
            Assert.AreEqual(0, statusCtrl.ActiveOverheadDebuffSigilCount, "Sigilos acima da cabeça devem sumir ao expirar!");

            // Target Header HUD minimalista no topo
            var canvasGo = new GameObject("TestHudCanvas", typeof(RectTransform), typeof(Canvas));
            var targetHud = canvasGo.AddComponent<CombatTargetHeaderHud>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Font.CreateDynamicFontFromOSFont("Arial", 14);
            targetHud.Initialize(canvasGo.transform, font);

            var arena = new RealTimeTacticalCombatEngine(new System.Random(11));
            var p = new FFXICombatant { UnitId = "p1", Name = "Príncipe", IsPlayerTeam = true, MaxHp = 2000, CurrentHp = 2000, EngagedTargetId = "e1" };
            var e = new FFXICombatant { UnitId = "e1", Name = "Light Orb Hunter", IsPlayerTeam = false, Level = 24, MaxHp = 3500, CurrentHp = 2100, PositionX = 3f };
            e.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Slow, RemainingSeconds = 6f });
            arena.AddCombatant(p);
            arena.AddCombatant(e);

            targetHud.RefreshForArena(arena, "p1");
            Assert.IsTrue(targetHud.IsVisible, "CombatTargetHeaderHud deve ficar visível com alvo vivo na Arena.");
            Assert.AreEqual("Light Orb Hunter", targetHud.DisplayedTargetName);
            Assert.IsTrue(targetHud.TargetOfTargetVisible, "Lifebar do aliado focado/aggro deve aparecer ao lado da vida do monstro.");
            Assert.Greater(targetHud.FocusedAllyBarColor.b, targetHud.FocusedAllyBarColor.r, "Lifebar do aliado focado ao lado do monstro deve ser AZUL.");
            Assert.IsFalse(targetHud.IsHitShaking, "Antes de tomar dano não deve estar tremendo.");

            // Testa foco explícito em aliado da Party ao lado da barra do monstro
            var ally2 = new FFXICombatant { UnitId = "p2", Name = "Angelica Solis", IsPlayerTeam = true, Level = 45, MaxHp = 1800, CurrentHp = 1500 };
            arena.AddCombatant(ally2);
            targetHud.SetFocusedAlly("p2");
            targetHud.RefreshForArena(arena, "p1");
            Assert.AreEqual("Angelica Solis", targetHud.DisplayedAggroHolderName);

            // Simula o monstro tomando dano -> deve disparar automaticamente tremidinha + flash CSS/Tailwind!
            e.CurrentHp -= 450;
            targetHud.RefreshForArena(arena, "p1");
            Assert.IsTrue(targetHud.IsHitShaking, "Barra do monstro deve tremer automaticamente ao receber dano.");
            Assert.IsTrue(targetHud.IsHitFlashing, "Barra do monstro deve piscar automaticamente ao receber dano.");

            targetHud.Hide();
            Assert.IsFalse(targetHud.IsVisible);

            // Valida também o HUD Unificado AAA padrão (Cartão do Herói, Recursos, Barra de EXP/Skills e Party Frame)
            var compactHud = canvasGo.AddComponent<CompactSceneVitalsAndClassBarHud>();
            var session = new PlanetDiscover.Backend.GameSession(7711);
            compactHud.Initialize(canvasGo.transform, session, font, showSkillSlots: true);
            compactHud.Refresh(session);
            Assert.IsNotNull(compactHud.ExpBarView);
            Assert.GreaterOrEqual(compactHud.ResourceChips.Count, 3);
            var partyFrame = PlanetDiscover.Presentation.Party.HudPartyFrame.Build(canvasGo.transform);
            Assert.IsNotNull(partyFrame);
            Assert.IsNotNull(partyFrame.Root);

            UnityEngine.Object.DestroyImmediate(unitGo);
            UnityEngine.Object.DestroyImmediate(canvasGo);
        }

        [Test]
        public void VisceralCombatFeel_Staggered4StageImpact_SwingDecelerationCurve_RealityDistortion_AndSwordBladeAura()
        {
            // 1. Curva Biomecânica de Golpe Realista (versão atual suavizada, sem câmera lenta):
            //    snap ~1.38x ao atingir, desacelera para ~0.85x no fim do arco e retoma ~1.16x no retorno.
            float strikePeak = HeroAnimationController.EvaluateRealisticSwingVelocityCurve(0.32f);
            float endApexDecel = HeroAnimationController.EvaluateRealisticSwingVelocityCurve(0.76f);
            float returnSpeed = HeroAnimationController.EvaluateRealisticSwingVelocityCurve(0.98f);
            Assert.Greater(strikePeak, 1.30f, "Golpe deve acelerar explosivamente ao atingir o alvo!");
            Assert.Less(endApexDecel, 0.90f, "Extremo final do golpe deve desacelerar para dar peso/realismo!");
            Assert.Greater(strikePeak - endApexDecel, 0.40f, "Contraste snap → desaceleração deve ser perceptível!");
            Assert.Greater(returnSpeed, 1.00f, "Retorno do golpe deve retomar fluidez para o contra-ataque!");

            // 2. Distorção da Realidade no início de cast + Impacto Visceral em 4 estágios (Flash -> Recoil -> Sparks -> Blood)
            int prevDist = VisceralCombatImpactController.TotalRealityDistortionsSpawned;
            int prevBlood = VisceralCombatImpactController.TotalBloodBurstsSpawned;
            VisceralCombatImpactController.SpawnRealityDistortionCastStart(Vector3.zero, Color.cyan, 4.5f, 0.35f);
            Assert.AreEqual(prevDist + 1, VisceralCombatImpactController.TotalRealityDistortionsSpawned);
            Assert.Greater(VisceralCombatImpactController.ActiveDistortionWaveCount, 0);

            VisceralCombatImpactController.PlayStaggeredHitSequence(new Vector3(2f, 0f, 0f), Vector3.zero, ElementType.Physical, isCritical: true, spawnBlood: true);
            Assert.Greater(VisceralCombatImpactController.ActiveImpactSequenceCount, 0);
            Assert.AreEqual(prevBlood, VisceralCombatImpactController.TotalBloodBurstsSpawned, "Sangue só deve explodir no Estágio 4 (+105ms), após explosão e faíscas!");

            var inst = VisceralCombatImpactController.EnsureInstance();
            inst.StepSimulation(0.05f);
            Assert.AreEqual(prevBlood, VisceralCombatImpactController.TotalBloodBurstsSpawned, "Em 50ms ainda está antes do Estágio 4!");
            inst.StepSimulation(0.07f); // total 120ms -> disparou Stage 2, Stage 3 (sparks) e Stage 4 (blood)!
            Assert.AreEqual(prevBlood + 1, VisceralCombatImpactController.TotalBloodBurstsSpawned, "Sangue deve explodir após 105ms!");

            // 3. Aura Translúcida + Fios Geométricos da Espada conectada ao Encantamento (+0 aço puro -> +1 bem fraquinho -> +17 sempre translúcido!)
            var swordGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            swordGo.transform.localScale = new Vector3(0.12f, 1.25f, 0.06f);
            var aura = swordGo.AddComponent<WeaponBladeAuraController>();
            aura.ConfigureForWeapon(swordGo.transform, "Models/Weapons/wpn_t4_espada_1m", initialEnhanceLevel: 0);
            Assert.IsTrue(aura.IsConfigured, "Aura viva da espada deve estar configurada!");
            Assert.IsFalse(aura.IsAuraCurrentlyVisible, "+0 NÃO deve ter brilho na lâmina!");
            aura.TriggerCombatAuraFlare(0.5f);
            Assert.IsFalse(aura.IsCombatFlareActive, "+0 não deve inflamar aura de encantamento!");

            aura.SetEnhanceLevel(1);
            Assert.IsTrue(aura.IsAuraCurrentlyVisible, "+1 deve despertar aura translúcida bem sutil!");
            Assert.AreEqual(WeaponEnchantGlowTier.Awakened, aura.CurrentGlowProfile.Tier);
            Assert.IsTrue(aura.CurrentGlowProfile.HasBladeParticles, "+1 já deve soltar partículas suaves!");
            Assert.IsTrue(aura.CurrentGlowProfile.HasGeometricFilaments, "+1 já deve soltar fios geométricos sutis!");
            Assert.LessOrEqual(aura.CurrentGlowProfile.BaseAlpha, 0.12f, "+1 deve ser bem fraquinho!");
            float em1 = aura.CurrentGlowProfile.BaseEmission;
            float rate1 = aura.CurrentGlowProfile.TotalParticleRate;

            aura.SetEnhanceLevel(2);
            Assert.IsTrue(aura.IsAuraCurrentlyVisible, "+2 deve escalar a aura suave!");
            Assert.Greater(aura.CurrentGlowProfile.BaseEmission, em1);
            Assert.Greater(aura.CurrentGlowProfile.TotalParticleRate, rate1);
            float em2 = aura.CurrentGlowProfile.BaseEmission;
            float rate2 = aura.CurrentGlowProfile.TotalParticleRate;

            aura.SetEnhanceLevel(4);
            Assert.Greater(aura.CurrentGlowProfile.BaseEmission, em2, "+4 deve brilhar mais forte que +2!");
            Assert.Greater(aura.CurrentGlowProfile.TotalParticleRate, rate2, "+4 deve emitir mais partículas que +2!");

            aura.SetEnhanceLevel(6);
            Assert.AreEqual(WeaponEnchantGlowTier.Vibrant, aura.CurrentGlowProfile.Tier);
            Assert.Greater(aura.CurrentGlowProfile.BaseEmission, em2, "+6 deve brilhar mais forte que +2!");
            Assert.IsTrue(aura.CurrentGlowProfile.HasBladeParticles, "+5..+7 deve ativar faíscas na lâmina!");

            aura.SetEnhanceLevel(11);
            Assert.AreEqual(WeaponEnchantGlowTier.Transcendent, aura.CurrentGlowProfile.Tier);
            Assert.IsTrue(aura.IsPermanentHiltRingVisible, "+8..+11 deve ativar anel rúnico permanente na guarda!");
            Assert.LessOrEqual(aura.CurrentGlowProfile.BaseAlpha, WeaponEnchantGlowRules.MaxTransparentBaseAlpha + 0.001f, "+11 sempre translúcido!");
            float em11 = aura.CurrentGlowProfile.BaseEmission;
            float rate11 = aura.CurrentGlowProfile.TotalParticleRate;

            aura.SetEnhanceLevel(17);
            Assert.AreEqual(17, aura.CurrentEnhanceLevel, "+17 não deve ser truncado para +11!");
            Assert.Greater(aura.CurrentGlowProfile.BaseEmission, em11, "+17 deve brilhar mais forte que +11!");
            Assert.Greater(aura.CurrentGlowProfile.TotalParticleRate, rate11, "+17 deve emitir mais partículas que +11!");
            Assert.LessOrEqual(aura.CurrentGlowProfile.BaseAlpha, WeaponEnchantGlowRules.MaxTransparentBaseAlpha + 0.001f, "+17 nunca pode ofuscar a arma 3D!");
            aura.TriggerCombatAuraFlare(0.5f);
            Assert.IsTrue(aura.IsCombatFlareActive, "Aura da espada encantada deve inflamar durante o ataque!");

            UnityEngine.Object.DestroyImmediate(swordGo);
        }
    }
}
