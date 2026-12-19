using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Validação exaustiva de:
    /// 1. Motor de Fluidez AAA de Combate (Input Buffer TTL, Cancelamento, Weaving, Slow Fix, Combo Window, Perfect Dodge, Fluxo D→ANU).
    /// 2. Cobertura de 100% de TODAS as habilidades do jogo (zero skills esquecidas) com 5 a 7 estágios únicos,
    ///    17 arquétipos criativos de UI-UX, Ambiente + Clima + Solo, Distorção Temporal/Gravidade e artes reais em Resources.
    /// </summary>
    public sealed class CombatFluidityAndSkillUxTests
    {
        [TearDown]
        public void TearDown()
        {
            SkillMultiStageChoreographyDirector.AllowEditModeForTests = false;
            SkillMultiStageChoreographyDirector.ResetAll();
            var existing = GameObject.Find("_PlanetDiscover_SkillMultiStageDirector");
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);
        }

        [Test]
        public void CombatInputBuffer_RespectsPriorityAndTtl()
        {
            var buf = new CombatInputBuffer();
            Assert.IsFalse(buf.HasBufferedAction);

            Assert.IsTrue(buf.Queue(BufferedCombatActionKind.BasicAttack));
            Assert.IsTrue(buf.HasBufferedBasic);

            // Skill supera Basic
            Assert.IsTrue(buf.Queue(BufferedCombatActionKind.SkillSlot, slotIndex: 3));
            Assert.AreEqual(3, buf.BufferedSkillSlot);

            // Basic não sobrescreve Skill
            Assert.IsFalse(buf.Queue(BufferedCombatActionKind.BasicAttack));
            Assert.AreEqual(3, buf.BufferedSkillSlot);

            // Dodge supera tudo
            Assert.IsTrue(buf.Queue(BufferedCombatActionKind.Dodge));
            Assert.IsTrue(buf.HasBufferedDodge);

            // Expira após TTL
            buf.Tick(CombatInputBuffer.DefaultBufferTtlSeconds + 0.05f);
            Assert.IsFalse(buf.HasBufferedAction);
        }

        [Test]
        public void CombatFluidityRules_FixesCriticalSlowAndComboWindowBugs_AndSupportsCancels()
        {
            // Bug fix #1: Slow (0.5x) com _basicCd == 0 nunca pode empurrar cooldown para > 0
            Assert.AreEqual(0f, CombatFluidityRules.TickBasicCooldownWithHasteMultiplier(0f, 0.016f, 0.5f), 0.0001f);
            // Slow com _basicCd > 0 desacelera proporcionalmente sem travar
            float slowed = CombatFluidityRules.TickBasicCooldownWithHasteMultiplier(1.0f, 0.2f, 0.5f);
            Assert.AreEqual(0.90f, slowed, 0.001f);

            // Bug fix #2: Janela de combo SEMPRE excede o cooldown básico de 2.20s (evita combo 3-hit inalcançável!)
            float safeWin = CombatFluidityRules.ComputeSafeComboWindowSeconds(2.20f, 1.45f);
            Assert.Greater(safeWin, 2.20f + 1.0f);

            // Recovery Cancel: só libera após o impacto de um golpe básico
            Assert.IsFalse(CombatFluidityRules.CanSkillCancelBasicRecovery(true, true, 0.12f, 0.26f));
            Assert.IsTrue(CombatFluidityRules.CanSkillCancelBasicRecovery(true, true, 0.30f, 0.26f));
            Assert.IsFalse(CombatFluidityRules.CanSkillCancelBasicRecovery(true, false, 0.40f, 0.26f));

            // Emergency Dodge-Cancel: permitido no windup inicial (<= 0.16s) ou pós-impacto; bloqueado no pico e durante dodge
            Assert.IsTrue(CombatFluidityRules.CanDodgeCancelTimedAction(true, 0.10f, 0.28f, false));
            Assert.IsFalse(CombatFluidityRules.CanDodgeCancelTimedAction(true, 0.22f, 0.28f, false));
            Assert.IsTrue(CombatFluidityRules.CanDodgeCancelTimedAction(true, 0.30f, 0.28f, false));
            Assert.IsFalse(CombatFluidityRules.CanDodgeCancelTimedAction(true, 0.05f, 0.28f, true));

            // Weaving fluido: emendar básico após skill leva 0.34s..0.52s (nunca 2.20s inteiros)
            float weaveLowFlow = CombatFluidityRules.ComputePostSkillBasicCooldown(2.20f, 0f);
            float weaveHighFlow = CombatFluidityRules.ComputePostSkillBasicCooldown(2.20f, 1f);
            Assert.LessOrEqual(weaveLowFlow, 0.55f);
            Assert.GreaterOrEqual(weaveHighFlow, CombatFluidityRules.PostSkillWeaveBasicCooldownFloor);
            Assert.LessOrEqual(weaveHighFlow, weaveLowFlow);

            // Soft-lock aderente durante strafe WASD
            Assert.IsTrue(CombatFluidityRules.ShouldKeepSoftLockWhileMoving(true, 8.0f, false));
            Assert.IsFalse(CombatFluidityRules.ShouldKeepSoftLockWhileMoving(true, 8.0f, true));
            Assert.IsFalse(CombatFluidityRules.ShouldKeepSoftLockWhileMoving(true, 20.0f, false));
        }

        [Test]
        public void CombatFlowTracker_PerfectDodgeAndFinisherPayoff_WorkEndToEnd()
        {
            var flow = new CombatFlowTracker();
            Assert.AreEqual(CombatFlowRank.D, flow.CurrentRank);

            var pd = flow.RegisterPerfectDodge();
            Assert.IsTrue(pd.Triggered);
            Assert.AreEqual(2.0f, pd.SkillCooldownRefundSeconds, 0.01f);
            Assert.AreEqual(10, pd.MpRestored);
            Assert.IsTrue(flow.IsPerfectDodgeCounterActive);

            // Finisher (1.28x) + Perfect Dodge Counter (1.25x) = 1.60x
            float mult = flow.ComputeFlowWeaveMultiplier(isFinisher: true, consumeCounter: true);
            Assert.AreEqual(1.28f * 1.25f, mult, 0.01f);
            Assert.IsFalse(flow.IsPerfectDodgeCounterActive, "Contra-ataque deve ser consumido no primeiro acerto.");

            // Escalada de rank até ANU
            for (int i = 0; i < 8; i++)
            {
                flow.RegisterBasicHit(2, isCritical: true);
                flow.RegisterSkillCast("anu_nova_" + i, isUltimate: i == 7, cancelledRecovery: true);
            }
            Assert.AreEqual(CombatFlowRank.ANU, flow.CurrentRank);
            Assert.AreEqual("ANU", flow.CurrentRankLabel);

            float beforeHit = flow.Flow01;
            flow.RegisterHeroDamaged();
            Assert.Less(flow.Flow01, beforeHit);
        }

        [Test]
        public void WeaponSkillCatalog_RegistersPreviouslyDanglingWeaponSkills()
        {
            Assert.IsNotNull(WeaponSkillCatalog.Get("ws_victory_smite"), "ws_victory_smite deve estar registrada.");
            Assert.IsNotNull(WeaponSkillCatalog.Get("ws_torcleaver"), "ws_torcleaver deve estar registrada.");
            Assert.GreaterOrEqual(WeaponSkillCatalog.All.Count, 10);
        }

        [Test]
        public void SkillCinematicsAndUxCatalog_Covers100PercentOfAllGameSkills_With5To7StagesAndValidArt()
        {
            var allIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. Todas as 22 Classes Arcanas + Protagonista (anu_*) + Mago Cósmico (eter_*)
            foreach (var cls in AetherChroniclesCatalog.AllClasses)
            {
                if (cls?.ActiveSkills == null) continue;
                foreach (var s in cls.ActiveSkills)
                    if (!string.IsNullOrWhiteSpace(s.Id)) allIds.Add(s.Id);
            }

            // 2. Todos os 9 Lendários
            foreach (var leg in AetherChroniclesCatalog.AllLegendaries)
            {
                if (leg?.UniqueSkills == null) continue;
                foreach (var s in leg.UniqueSkills)
                    if (!string.IsNullOrWhiteSpace(s.Id)) allIds.Add(s.Id);
            }

            // 3. Todas as skills do JobCatalog (Core Jobs, Oráculo, Graduação, Passivas, Espécies)
            foreach (var s in JobCatalog.Skills)
                if (!string.IsNullOrWhiteSpace(s.Id)) allIds.Add(s.Id);

            // 4. Todas as Weapon Skills FFXI (10)
            foreach (var ws in WeaponSkillCatalog.All)
                if (!string.IsNullOrWhiteSpace(ws.Id)) allIds.Add(ws.Id);

            // 5. Relíquia Raízes da Gênese
            allIds.Add(GenesisRootsSkill.SkillId);

            // 6. Todas as Skills da Nave-Mãe (Espaço 3D)
            foreach (MothershipSkillId mid in Enum.GetValues(typeof(MothershipSkillId)))
                allIds.Add("space_" + mid);

            // 7. Storm Pilot (4), Frota Orbital (4) e Heranças Lendárias (9)
            string[] extraSkills =
            {
                "storm_fractal_arc", "storm_vortex_orb", "storm_sky_judgment", "storm_sovereign_field",
                "orbital_SolarCannonAnu", "orbital_QuantumShieldDome", "orbital_EmpGravityPulse", "orbital_EngineOverdrive",
                "skill_leg_supernova_sagrada", "skill_leg_arte_suprema", "skill_leg_tiro_cirurgico",
                "skill_leg_lamina_neural", "skill_leg_sopro_cosmico", "skill_leg_corte_desmontador",
                "skill_leg_onicorte", "skill_leg_tempestade_anomalia", "skill_leg_pirataria_espacial"
            };
            foreach (var id in extraSkills) allIds.Add(id);

            Assert.GreaterOrEqual(allIds.Count, 240, "Inventário consolidado deve cobrir mais de 240 skills.");

            var validArtKeys = new HashSet<string>(SkillCinematicsAndUxCatalog.MasterArtKeys, StringComparer.OrdinalIgnoreCase);
            var missing = new List<string>();
            var invalidStages = new List<string>();

            foreach (var id in allIds)
            {
                if (!SkillCinematicsAndUxCatalog.HasExplicitProfile(id))
                {
                    missing.Add(id);
                    continue;
                }

                var p = SkillCinematicsAndUxCatalog.GetProfile(id);
                if (p == null || p.StageCount < 5 || p.StageCount > 7)
                {
                    invalidStages.Add($"{id} (stages={p?.StageCount ?? 0})");
                    continue;
                }

                Assert.IsNotNull(p.Environment, $"Environment nulo em {id}");
                Assert.IsNotNull(p.Weather, $"Weather nulo em {id}");
                Assert.IsNotNull(p.Ground, $"Ground nulo em {id}");
                Assert.IsNotNull(p.TemporalGravity, $"TemporalGravity nulo em {id}");
                Assert.IsTrue(validArtKeys.Contains(p.Ground.GroundArtKey), $"GroundArtKey inválido '{p.Ground.GroundArtKey}' em {id}");

                float prevEnd = 0f;
                for (int i = 0; i < p.Stages.Length; i++)
                {
                    var st = p.Stages[i];
                    Assert.AreEqual(i + 1, st.StageIndex, $"StageIndex fora de ordem em {id}");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(st.TitlePt), $"TitlePt vazio em {id} estágio {i + 1}");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(st.TitleEn), $"TitleEn vazio em {id} estágio {i + 1}");
                    Assert.IsTrue(validArtKeys.Contains(st.StageArtKey), $"StageArtKey inválido '{st.StageArtKey}' em {id} estágio {i + 1}");
                    Assert.GreaterOrEqual(st.NormalizedStartT, prevEnd - 0.001f, $"Sobreposição de estágios em {id}");
                    Assert.Greater(st.NormalizedEndT, st.NormalizedStartT, $"Duração nula de estágio em {id}");
                    prevEnd = st.NormalizedEndT;
                }
                Assert.AreEqual(1.0f, prevEnd, 0.02f, $"Estágios de {id} devem fechar até 1.0");
            }

            Assert.IsEmpty(missing, "Skills SEM perfil explícito em SkillCinematicsAndUxCatalog: " + string.Join(", ", missing));
            Assert.IsEmpty(invalidStages, "Skills fora da faixa de 5..7 estágios: " + string.Join(", ", invalidStages));
        }

        [Test]
        public void TimeAndGravitySkills_HaveRealTemporalAndGravityDistortionProfiles()
        {
            string[] timeAndGravitySkills =
            {
                "cro_haste", "cro_slow", "cro_float", "cro_reflect", "cro_gravity", "cro_meteor",
                "ora_chrono_dart", "ora_echo_cast", "ora_time_dilation", "ora_stasis_prison",
                "ora_accelerate_pulse", "ora_rollback", "ora_temporal_collapse",
                "eter_campo_gravidade", "eter_cadeia_entropia", "eter_meteoro_dual",
                "anu_espiral_borboleta", "anu_passo_dimensional",
                "cav_colap", "nuc_big_bang", "leg_pal_stasis", "leg_cld_omnislash", "leg_gem_eclipse",
                "ws_void_torcleaver", "ws_cataclysm", "space_QuantumWarp", "orbital_EmpGravityPulse",
                "passive_ct_quick"
            };

            foreach (var id in timeAndGravitySkills)
            {
                var p = SkillCinematicsAndUxCatalog.GetProfile(id);
                Assert.IsNotNull(p, $"Perfil nulo para {id}");
                Assert.IsTrue(p.TemporalGravity.HasTemporalOrGravityEffect,
                    $"Skill temporal/gravitacional '{id}' precisa de TemporalGravity ativo!");
                Assert.Greater(p.TemporalGravity.RefractionStrength, 0.01f,
                    $"Skill temporal/gravitacional '{id}' precisa de distorção/lenteamento real!");
                bool changesPhysicsOrTime =
                    Math.Abs(p.TemporalGravity.GravityMultiplier - 1.0f) > 0.15f ||
                    Math.Abs(p.TemporalGravity.LocalTimeScale - 1.0f) > 0.15f;
                Assert.IsTrue(changesPhysicsOrTime,
                    $"Skill '{id}' deve alterar gravidade ({p.TemporalGravity.GravityMultiplier}G) ou fluxo temporal ({p.TemporalGravity.LocalTimeScale}x)!");
            }
        }

        [Test]
        public void All17UiUxArchetypes_AndAll20StageArtworksAndShaders_ExistInResources()
        {
            var usedStyles = new HashSet<SkillUiUxStyle>();
            foreach (var kv in SkillCinematicsAndUxCatalog.AllProfiles)
                usedStyles.Add(kv.Value.UiUxStyle);

            foreach (SkillUiUxStyle style in Enum.GetValues(typeof(SkillUiUxStyle)))
                Assert.IsTrue(usedStyles.Contains(style), $"Arquétipo UI-UX não utilizado: {style}");

            foreach (var key in SkillCinematicsAndUxCatalog.MasterArtKeys)
            {
                var tex = Resources.Load<Texture2D>(SkillCinematicsAndUxCatalog.StageArtResourceFolder + key);
                Assert.IsNotNull(tex, $"Arte de estágio não encontrada em Resources: {key}");
            }

            var hudFrame = Resources.Load<Texture2D>(SkillCinematicsAndUxCatalog.HudFrameResourcePath);
            Assert.IsNotNull(hudFrame, "Moldura panorâmica ui_frame_skill_stage_hud não encontrada em Resources!");
            var emblemRing = Resources.Load<Texture2D>(SkillCinematicsAndUxCatalog.HudEmblemRingResourcePath);
            Assert.IsNotNull(emblemRing, "Anel de medalhão ui_emblem_ring_skill_stage não encontrado em Resources!");
            var flowFrame = Resources.Load<Texture2D>(SkillCinematicsAndUxCatalog.CombatFlowFrameResourcePath);
            Assert.IsNotNull(flowFrame, "Moldura de Fluxo de Combate ui_frame_combat_flow_hud não encontrada em Resources!");

            string shaderDir = Path.Combine(Application.dataPath, "Resources", "Shaders", "VFX");
            Assert.IsTrue(File.Exists(Path.Combine(shaderDir, "VFX_TemporalGravityDistortion.shader")),
                "Shader VFX_TemporalGravityDistortion.shader ausente!");
            Assert.IsTrue(File.Exists(Path.Combine(shaderDir, "VFX_SkillGroundDynamicLayer.shader")),
                "Shader VFX_SkillGroundDynamicLayer.shader ausente!");
        }

        [Test]
        public void ChoreographyDirector_AndTooltipFormatter_RunMultiStageLifecycleCleanly()
        {
            var slot = new ClassSkillBarSlotData
            {
                HasSkill = true,
                SkillId = "ora_temporal_collapse",
                DisplayName = "Colapso da Ampulheta",
                MpCost = 45,
                CooldownTotalSeconds = 30f,
                Element = ElementType.Cosmic
            };
            string cineLine = SkillTooltipFormatter.CinematicsLine(slot, english: false);
            Assert.IsTrue(cineLine.Contains("Estágios"), $"Tooltip deve mostrar estágios: {cineLine}");
            Assert.IsTrue(cineLine.Contains("Astrolábio"), $"Tooltip deve mostrar arquétipo UI-UX: {cineLine}");

            SkillMultiStageChoreographyDirector.AllowEditModeForTests = true;
            SkillMultiStageChoreographyDirector.ResetAll();
            SkillMultiStageChoreographyDirector.TriggerSkillChoreography("ora_temporal_collapse", Vector3.zero, new Vector3(0f, 0f, 4f), 0f);

            Assert.AreEqual(1, SkillMultiStageChoreographyDirector.ActiveSequenceCount);
            Assert.IsTrue(SkillMultiStageChoreographyDirector.FeaturedSnapshot.IsActive);
            Assert.AreEqual("ora_temporal_collapse", SkillMultiStageChoreographyDirector.FeaturedSnapshot.Profile.SkillId);

            var dir = SkillMultiStageChoreographyDirector.EnsureInstance();
            int maxStageSeen = 0;
            for (int step = 0; step < 60; step++)
            {
                dir.StepSimulation(0.08f);
                if (SkillMultiStageChoreographyDirector.FeaturedSnapshot.IsActive)
                    maxStageSeen = Math.Max(maxStageSeen, SkillMultiStageChoreographyDirector.FeaturedSnapshot.CurrentStageIndex);
            }

            Assert.GreaterOrEqual(maxStageSeen, 5, "Diretor deve percorrer os múltiplos estágios até o clímax/eco.");
            Assert.AreEqual(0, SkillMultiStageChoreographyDirector.ActiveSequenceCount, "Sequência deve concluir e reciclar.");
            Assert.IsFalse(SkillStageAndCombatFlowHud.IsActive, "Coreografia 3D não deve mais montar o HUD removido de estágio/combo.");
            Assert.IsNull(GameObject.Find("_PlanetDiscover_SkillStageAndCombatFlowHud"), "Nenhum objeto do HUD removido de estágio/combo deve existir.");
        }

        [Test]
        public void MicroParticleShader_PremultipliedGlow_AndAllSkillVfx_HaveZeroSquareParticles()
        {
            // 1. Shader procedural dedicado existe em Resources/Shaders/VFX/
            string shaderPath = Path.Combine(Application.dataPath, "Resources", "Shaders", "VFX", "VFX_SkillMicroParticle.shader");
            Assert.IsTrue(File.Exists(shaderPath), "VFX_SkillMicroParticle.shader deve existir em Resources/Shaders/VFX/.");

            // 2. GetSoftGlowTexture DEVE ser pré-multiplicada com cantos (0,0,0,0) para nunca gerar quadrado em Blend One One
            var softTex = PlanetDiscover.Presentation.AetherMagicArtEffect3DController.GetSoftGlowTexture();
            Assert.IsNotNull(softTex, "GetSoftGlowTexture não pode retornar null.");
            Assert.AreEqual(TextureWrapMode.Clamp, softTex.wrapMode, "GetSoftGlowTexture deve usar Clamp.");
            Color c00 = softTex.GetPixel(0, 0);
            Color cMax = softTex.GetPixel(softTex.width - 1, softTex.height - 1);
            Color cMid = softTex.GetPixel(softTex.width / 2, softTex.height / 2);
            Assert.AreEqual(0f, c00.r, 0.001f, "Canto (0,0) precisa ter R=0 (pré-multiplicado) para impedir quadrados em Blend One One!");
            Assert.AreEqual(0f, c00.g, 0.001f, "Canto (0,0) precisa ter G=0!");
            Assert.AreEqual(0f, c00.b, 0.001f, "Canto (0,0) precisa ter B=0!");
            Assert.AreEqual(0f, c00.a, 0.001f, "Canto (0,0) precisa ter A=0!");
            Assert.AreEqual(0f, cMax.r, 0.001f, "Canto oposto precisa ter R=0!");
            Assert.Greater(cMid.r, 0.65f, "Centro do glow precisa ser brilhante.");
            Assert.Greater(cMid.a, 0.65f, "Alfa central precisa ser forte.");

            // 3. Todos os 5 modos do shader procedural e todos os 14 modos de clima mapeiam para materiais válidos
            for (int mode = 0; mode <= 4; mode++)
                Assert.IsNotNull(PlanetDiscover.Presentation.VfxObjectPoolAndLibrary.GetMicroParticleMaterial(mode), $"Modo {mode} sem material!");
            foreach (SkillWeatherMode wm in Enum.GetValues(typeof(SkillWeatherMode)))
            {
                int mapped = SkillMultiStageChoreographyDirector.ResolveMicroWeatherShapeMode(wm);
                Assert.GreaterOrEqual(mapped, 0);
                Assert.LessOrEqual(mapped, 4);
                Assert.IsNotNull(SkillMultiStageChoreographyDirector.ResolveMicroWeatherMaterial(wm), $"Clima {wm} sem material!");
            }

            // 4. SpawnHdrSparkBurst não pode mais usar ShockwaveRing (evita barras amarelas esticadas) e precisa de sizeOverLifetime
            PlanetDiscover.Presentation.SkillWorldVfx.AllowEditModeForTests = true;
            try
            {
                var sparkPs = PlanetDiscover.Presentation.VfxObjectPoolAndLibrary.SpawnHdrSparkBurst(null, Vector3.zero, Color.yellow, 12);
                Assert.IsNotNull(sparkPs);
                Assert.IsTrue(sparkPs.sizeOverLifetime.enabled, "Faíscas HDR devem afinar ao longo da vida.");
                var sparkRend = sparkPs.GetComponent<ParticleSystemRenderer>();
                Assert.IsNotNull(sparkRend.sharedMaterial);
                Assert.AreNotEqual("PlanetDiscover/VFX/ShockwaveRing", sparkRend.sharedMaterial.shader != null ? sparkRend.sharedMaterial.shader.name : "",
                    "SpawnHdrSparkBurst não pode usar ShockwaveRing (que distorcia ImpactStar em barras)!");

                // 5. Projétil (Glow) nunca pode ficar sem textura/shader procedural (antes passava tex=null -> quadrado sólido!)
                var proj = PlanetDiscover.Presentation.SkillWorldVfx.SpawnProjectile(Vector3.zero, Vector3.forward, Color.cyan, Color.yellow, 1f);
                Assert.IsNotNull(proj);
                var glowPs = proj.transform.Find("Glow")?.GetComponent<ParticleSystem>();
                Assert.IsNotNull(glowPs);
                var glowMat = glowPs.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                Assert.IsNotNull(glowMat, "Glow do projétil precisa de material válido.");
                bool glowIsSafe = (glowMat.shader != null && glowMat.shader.name.Contains("SkillMicroParticle")) || glowMat.mainTexture != null;
                Assert.IsTrue(glowIsSafe, "Glow do projétil não pode renderizar quad sem textura!");
                PlanetDiscover.Presentation.SkillWorldVfx.EndProjectile(proj);

                // 6. Investida Cinética (suc_rush): coreografia multi-estágio + VFX 3D AAA sem quadrados
                SkillMultiStageChoreographyDirector.AllowEditModeForTests = true;
                SkillMultiStageChoreographyDirector.ResetAll();
                SkillMultiStageChoreographyDirector.TriggerSkillChoreography("suc_rush", Vector3.zero, new Vector3(0f, 0f, 5f), 0f);
                Assert.AreEqual(1, SkillMultiStageChoreographyDirector.ActiveSequenceCount);
                var dir = SkillMultiStageChoreographyDirector.EnsureInstance();
                var microPs = dir.GetComponentInChildren<ParticleSystem>(true);
                Assert.IsNotNull(microPs, "suc_rush deve ativar micro-clima direcional.");
                Assert.IsTrue(microPs.colorOverLifetime.enabled, "Micro-clima deve ter fade suave por colorOverLifetime.");
                Assert.IsTrue(microPs.sizeOverLifetime.enabled, "Micro-clima deve ter curva de tamanho.");
                var microMat = microPs.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                Assert.IsNotNull(microMat);
                bool microIsSafe = (microMat.shader != null && microMat.shader.name.Contains("SkillMicroParticle"))
                    || (microMat.mainTexture is Texture2D t2d && t2d.GetPixel(0, 0).r < 0.01f);
                Assert.IsTrue(microIsSafe, "Micro-clima de suc_rush nunca pode renderizar quadrados!");

                var spec = PlanetDiscover.Presentation.CharacterActionProfileCatalog.GetSkillChoreography("suc_rush");
                Assert.IsNotNull(spec, "suc_rush deve ter SkillChoreographySpec.");
                var artGo = PlanetDiscover.Presentation.AetherMagicArtEffect3DController.SpawnNow(spec, Vector3.zero, new Vector3(0f, 0f, 4f));
                Assert.IsNotNull(artGo, "suc_rush deve gerar o runner de KineticDustRush AAA.");
                UnityEngine.Object.DestroyImmediate(artGo);
            }
            finally
            {
                PlanetDiscover.Presentation.SkillWorldVfx.AllowEditModeForTests = false;
                PlanetDiscover.Presentation.VfxPool.Clear();
            }
        }

        [Test]
        public void LuminarRestoreAndRegen_HaveCompletelyDistinctUxTooltipDynamicLightsAnd3dVfx()
        {
            AetherChroniclesCatalog.EnsureInitialized();
            var restoreSlot = new ClassSkillBarSlotData { HasSkill = true, SkillId = "lum_restore", DisplayName = "Luz Restauradora", Element = ElementType.Light, IsHeal = true };
            var regenSlot = new ClassSkillBarSlotData { HasSkill = true, SkillId = "lum_regen", DisplayName = "Campo de Nanoregeneração", Element = ElementType.Light, IsSelfOrPartyBuff = true };

            string restoreLinePt = SkillTooltipFormatter.CinematicsLine(restoreSlot, english: false);
            string regenLinePt = SkillTooltipFormatter.CinematicsLine(regenSlot, english: false);
            Assert.IsFalse(string.IsNullOrWhiteSpace(restoreLinePt));
            Assert.IsFalse(string.IsNullOrWhiteSpace(regenLinePt));
            Assert.AreNotEqual(restoreLinePt, regenLinePt,
                "Tooltip UI-UX de lum_restore (Slot 5 RESTAURADORA) e lum_regen (Slot 6 CAMPO) nunca podem ser idênticos!");

            string restoreLineEn = SkillTooltipFormatter.CinematicsLine(restoreSlot, english: true);
            string regenLineEn = SkillTooltipFormatter.CinematicsLine(regenSlot, english: true);
            Assert.AreNotEqual(restoreLineEn, regenLineEn, "Tooltip UI-UX EN de lum_restore e lum_regen precisa ser distinto!");

            var restoreSpec = PlanetDiscover.Presentation.CharacterActionProfileCatalog.GetSkillChoreography("lum_restore");
            var regenSpec = PlanetDiscover.Presentation.CharacterActionProfileCatalog.GetSkillChoreography("lum_regen");
            var retroSpec = PlanetDiscover.Presentation.CharacterActionProfileCatalog.GetSkillChoreography("lum_sol_retrogrado");
            Assert.IsNotNull(restoreSpec);
            Assert.IsNotNull(regenSpec);
            Assert.IsNotNull(retroSpec);
            Assert.AreNotEqual(restoreSpec.VfxPattern, regenSpec.VfxPattern);
            Assert.AreNotEqual(restoreSpec.VfxPattern, retroSpec.VfxPattern);
            Assert.AreNotEqual(restoreSpec.PrimaryColor, regenSpec.PrimaryColor);
            Assert.AreNotEqual(restoreSpec.SecondaryColor, regenSpec.SecondaryColor);

            var restoreSchool = PlanetDiscover.Presentation.VfxElementalPresetBuilder.ResolveSchool(restoreSpec);
            var regenSchool = PlanetDiscover.Presentation.VfxElementalPresetBuilder.ResolveSchool(regenSpec);
            var retroSchool = PlanetDiscover.Presentation.VfxElementalPresetBuilder.ResolveSchool(retroSpec);
            Assert.AreEqual(PlanetDiscover.Presentation.ElementalVfxPresetSchool.LightAnu, restoreSchool);
            Assert.AreEqual(PlanetDiscover.Presentation.ElementalVfxPresetSchool.PoisonAcid, regenSchool);
            Assert.AreEqual(PlanetDiscover.Presentation.ElementalVfxPresetSchool.QuantumTime, retroSchool);

            var goRestore = PlanetDiscover.Presentation.AetherMagicArtEffect3DController.SpawnNow(restoreSpec, Vector3.zero, Vector3.zero);
            var goRegen = PlanetDiscover.Presentation.AetherMagicArtEffect3DController.SpawnNow(regenSpec, Vector3.zero, Vector3.zero);
            try
            {
                Assert.IsNotNull(goRestore);
                Assert.IsNotNull(goRegen);
                var rRestore = goRestore.GetComponent<PlanetDiscover.Presentation.MagicArtEffectRunner>();
                var rRegen = goRegen.GetComponent<PlanetDiscover.Presentation.MagicArtEffectRunner>();
                Assert.IsNotNull(rRestore);
                Assert.IsNotNull(rRegen);
                rRestore.SanitizeAntiTornadoAndScaleLimits("lum_restore");
                rRegen.SanitizeAntiTornadoAndScaleLimits("lum_regen");
                Assert.IsFalse(rRestore.ContainsBannedFunnelMeshForTests());
                Assert.IsFalse(rRegen.ContainsBannedFunnelMeshForTests());
                Assert.LessOrEqual(rRestore.GetMaxPooledMeshVerticalExtentForTests(), SkillVfxArchetypeCatalog.StandardImpactMaxHeightMeters + 0.05f);
                Assert.LessOrEqual(rRegen.GetMaxPooledMeshVerticalExtentForTests(), SkillVfxArchetypeCatalog.StandardImpactMaxHeightMeters + 0.05f);
            }
            finally
            {
                if (goRestore != null) UnityEngine.Object.DestroyImmediate(goRestore);
                if (goRegen != null) UnityEngine.Object.DestroyImmediate(goRegen);
            }
        }
    }
}
