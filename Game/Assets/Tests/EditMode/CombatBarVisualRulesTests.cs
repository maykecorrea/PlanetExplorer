using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Quests;

namespace PlanetDiscover.Tests.EditMode
{
    public class CombatBarVisualRulesTests
    {
        [Test]
        public void MobShimmer_StaysInReadableRange_AndVariesOverTime()
        {
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < 400; i++)
            {
                float time = i * 0.037f;
                for (int j = 0; j <= 10; j++)
                {
                    float v = CombatBarVisualRules.MobShimmer(j / 10f, time, 0.3f);
                    Assert.GreaterOrEqual(v, 0.6f);
                    Assert.LessOrEqual(v, 1.4f);
                    min = System.Math.Min(min, v); max = System.Math.Max(max, v);
                }
            }
            Assert.Greater(max - min, 0.25f, "o efeito precisa variar de forma visível");
        }

        [Test]
        public void PhaseOffset_IsStableAndNormalized()
        {
            for (int s = -50; s < 50; s++)
            {
                float a = CombatBarVisualRules.PhaseOffsetFor(s);
                Assert.AreEqual(a, CombatBarVisualRules.PhaseOffsetFor(s));
                Assert.GreaterOrEqual(a, 0f);
                Assert.LessOrEqual(a, 1f);
            }
        }

        [Test]
        public void BossIntro_StartsHiddenAndEndsNeutral()
        {
            Assert.AreEqual(0f, CombatBarVisualRules.BossIntroAlpha(0f), 1e-4f);
            Assert.AreEqual(1f, CombatBarVisualRules.BossIntroAlpha(CombatBarVisualRules.BossIntroSeconds), 1e-4f);
            Assert.AreEqual(0.35f, CombatBarVisualRules.BossIntroScaleX(0f), 1e-3f);
            Assert.AreEqual(1f, CombatBarVisualRules.BossIntroScaleX(CombatBarVisualRules.BossIntroSeconds), 1e-3f);
            Assert.AreEqual(0f, CombatBarVisualRules.BossIntroFillReveal(0f), 1e-4f);
            Assert.AreEqual(1f, CombatBarVisualRules.BossIntroFillReveal(CombatBarVisualRules.BossIntroSeconds), 1e-4f);
            Assert.AreEqual(1f, CombatBarVisualRules.BossOutroAlpha(0f), 1e-4f);
            Assert.AreEqual(0f, CombatBarVisualRules.BossOutroAlpha(CombatBarVisualRules.BossOutroSeconds), 1e-4f);
        }

        [Test]
        public void BossLowHpPulse_OnlyBelowThreshold_AndPhaseMarks()
        {
            Assert.AreEqual(0f, CombatBarVisualRules.BossLowHpPulse(0.5f, 1f));
            Assert.AreEqual(0f, CombatBarVisualRules.BossLowHpPulse(0f, 1f));
            Assert.Greater(CombatBarVisualRules.BossLowHpPulse(0.1f, 1f), 0f);
            Assert.IsFalse(CombatBarVisualRules.PhaseMarkPassed(0.8f, CrabGenesisTuning.Phase2HpFraction));
            Assert.IsTrue(CombatBarVisualRules.PhaseMarkPassed(0.5f, CrabGenesisTuning.Phase2HpFraction));
            Assert.IsTrue(CombatBarVisualRules.PhaseMarkPassed(0.2f, CrabGenesisTuning.Phase3HpFraction));
        }

        [Test]
        public void LuminarAll8Skills_HaveDistinctUiUxGroundWeatherAndArchetypes()
        {
            AetherChroniclesCatalog.EnsureInitialized();
            var luminarIds = new[]
            {
                "lum_restore", "lum_regen", "lum_protect", "lum_shell",
                "lum_purify", "lum_sol_retrogrado", "lum_resurrect", "lum_holy"
            };

            var seenUiStyles = new System.Collections.Generic.HashSet<SkillUiUxStyle>();
            var seenGroundArt = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            var seenArchetypes = new System.Collections.Generic.HashSet<SkillVfxArchetype>();
            var validArtKeys = new System.Collections.Generic.HashSet<string>(
                SkillCinematicsAndUxCatalog.MasterArtKeys, System.StringComparer.OrdinalIgnoreCase);

            foreach (var id in luminarIds)
            {
                Assert.IsTrue(SkillCinematicsAndUxCatalog.HasExplicitProfile(id), $"Perfil explícito ausente para {id}");
                var p = SkillCinematicsAndUxCatalog.GetProfile(id);
                Assert.IsNotNull(p, id);
                Assert.IsTrue(seenUiStyles.Add(p.UiUxStyle), $"Skill Luminar '{id}' repetiu UiUxStyle {p.UiUxStyle}!");
                Assert.IsTrue(validArtKeys.Contains(p.Ground.GroundArtKey), $"GroundArtKey inválido em {id}: {p.Ground.GroundArtKey}");
                Assert.IsTrue(seenGroundArt.Add(p.Ground.GroundArtKey), $"Skill Luminar '{id}' repetiu GroundArtKey '{p.Ground.GroundArtKey}'!");
                var arch = SkillVfxArchetypeCatalog.ResolveForSkill(id);
                Assert.IsTrue(seenArchetypes.Add(arch), $"Skill Luminar '{id}' repetiu SkillVfxArchetype {arch}!");
            }

            // Garante contraste total entre Slot 5 (lum_restore / RESTAURADORA) e Slot 6 (lum_regen / CAMPO)
            var restore = SkillCinematicsAndUxCatalog.GetProfile("lum_restore");
            var regen = SkillCinematicsAndUxCatalog.GetProfile("lum_regen");
            Assert.AreEqual(SkillUiUxStyle.SolarCathedralHalo, restore.UiUxStyle);
            Assert.AreEqual(SkillUiUxStyle.BioAlchemyCentrifuge, regen.UiUxStyle);
            Assert.AreNotEqual(restore.Ground.Mode, regen.Ground.Mode);
            Assert.AreNotEqual(restore.Ground.GroundArtKey, regen.Ground.GroundArtKey);
            Assert.AreNotEqual(restore.Weather.Mode, regen.Weather.Mode);
            Assert.AreNotEqual(restore.PrimaryHex, regen.PrimaryHex);
            Assert.AreNotEqual(restore.SecondaryHex, regen.SecondaryHex);
            Assert.AreNotEqual(restore.PrimaryHex, regen.SecondaryHex);
            Assert.AreNotEqual(restore.SecondaryHex, regen.PrimaryHex);
            Assert.AreEqual(SkillVfxArchetype.AetherSanctuaryBloom, SkillVfxArchetypeCatalog.ResolveForSkill("lum_restore"));
            Assert.AreEqual(SkillVfxArchetype.AlchemicalCapsuleBurst, SkillVfxArchetypeCatalog.ResolveForSkill("lum_regen"));

            // Sol Retrógrado possui perfil explícito temporal (TimeRewindReverse)
            var retro = SkillCinematicsAndUxCatalog.GetProfile("lum_sol_retrogrado");
            Assert.AreEqual(TemporalDistortionMode.TimeRewindReverse, retro.TemporalGravity.Mode);
            Assert.IsTrue(retro.TemporalGravity.HasTemporalOrGravityEffect);
        }

        [Test]
        public void ProfessionsConstellation_ReadinessAndIsolatedClassMastery_NeverFalselyEnableLockedClasses()
        {
            AetherChroniclesCatalog.EnsureInitialized();
            var sideQuests = new SideQuestProgressState();
            sideQuests.UnlockClass("vanguarda");
            sideQuests.UnlockClass("luminar");

            // Herói nível 15 que acabou de ativar Luminar sem jamais ter ganhado JP em Luminar:
            // NÃO pode inflar maestria de Luminar para 15 nem vazar BioMage para Psiônico (bloqueado) ou Bio-Alquimista!
            var hero = new CombatUnitState
            {
                UnitId = "hero_constellation_test",
                Name = "Kael",
                Level = 15,
                ArcanaClassId = "sucateiro",
                ActiveJob = JobType.Colonist
            };
            ExperienceSystem.GrantJobPoints(hero, JobType.Colonist, 150); // Sucateiro -> Nv. 2
            Assert.IsTrue(ArcanaProfessionCatalog.ApplyProfessionToUnit(hero, "luminar"));

            var luminarDef = AetherChroniclesCatalog.GetClass("luminar");
            var psionicoDef = AetherChroniclesCatalog.GetClass("psionico");
            var bioDef = AetherChroniclesCatalog.GetClass("bio_alquimista");
            var sucDef = AetherChroniclesCatalog.GetClass("sucateiro");

            Assert.AreEqual(1, ArcanaProfessionCatalog.GetUnitClassLevel(hero, "luminar", luminarDef, sideQuests),
                "Classe avançada recém-ativada deve iniciar no Nv. 1, sem inflar para unit.Level.");
            Assert.AreEqual(0, ArcanaProfessionCatalog.GetUnitClassLevel(hero, "psionico", psionicoDef, sideQuests),
                "Classe bloqueada nunca pode herdar JobLevel de outra classe com mesmo MappedCoreJob.");
            Assert.GreaterOrEqual(ArcanaProfessionCatalog.GetUnitClassLevel(hero, "sucateiro", sucDef, sideQuests), 2,
                "Domínio real ganho em Sucateiro deve permanecer preservado após trocar para Luminar.");

            // Ganhar JP como Luminar eleva APENAS Luminar, preservando o isolamento de Bio-Alquimista e Psiônico
            ExperienceSystem.GrantJobPoints(hero, JobType.BioMage, 1200);
            int lumLv = ArcanaProfessionCatalog.GetUnitClassLevel(hero, "luminar", luminarDef, sideQuests);
            Assert.GreaterOrEqual(lumLv, 5, "JP ganho enquanto Luminar ativo deve elevar a maestria de Luminar.");
            Assert.AreEqual(0, ArcanaProfessionCatalog.GetUnitClassLevel(hero, "psionico", psionicoDef, sideQuests),
                "Psiônico continua bloqueado e com Nv. 0 mesmo com Luminar Nv. 5+ (mesmo JobType.BioMage).");
            Assert.AreEqual(0, ArcanaProfessionCatalog.GetUnitClassLevel(hero, "bio_alquimista", bioDef, sideQuests),
                "Bio-Alquimista sem treino próprio não herda JP de Luminar.");

            // No Capítulo 0, Arcanista de Plasma (Cap. 2), Atirador de Fótons (Cap. 1) e Psiônico (Cap. 1) DEVEM ser Locked!
            var snapCh0 = ArcanaProfessionConstellationRules.BuildSnapshot(hero, sideQuests, currentChapterIndex: 0, devOverride: false);
            var plasmaCh0 = snapCh0.GetNode("arcanista_plasma");
            var fotonsCh0 = snapCh0.GetNode("atirador_fotons");
            var psionicoCh0 = snapCh0.GetNode("psionico");
            Assert.AreEqual(ArcanaUnlockReadiness.Locked, plasmaCh0.Readiness, "Arcanista de Plasma requer Cap. 2 — nunca pronto no Cap. 0.");
            Assert.AreEqual(ArcanaUnlockReadiness.Locked, fotonsCh0.Readiness, "Atirador de Fótons requer Cap. 1 — nunca pronto no Cap. 0.");
            Assert.AreEqual(ArcanaUnlockReadiness.Locked, psionicoCh0.Readiness, "Psiônico requer Cap. 1 e Bio-Alquimista — nunca pronto no Cap. 0.");
            Assert.IsFalse(plasmaCh0.UnlockEvaluation.CanAcceptTrial);
            Assert.IsFalse(fotonsCh0.UnlockEvaluation.CanClaimUnlock);

            // Ao avançar para Cap. 1 com Sucateiro Nv.2: Atirador de Fótons transita por todo o ciclo de vida honesto!
            var fotonsAvail = ArcanaProfessionCatalog.EvaluateUnlock("atirador_fotons", sideQuests, hero, currentChapterIndex: 1);
            Assert.AreEqual(ArcanaUnlockReadiness.TrialAvailable, fotonsAvail.Readiness);
            Assert.IsTrue(fotonsAvail.CanAcceptTrial);
            Assert.IsFalse(fotonsAvail.CanClaimUnlock);

            Assert.IsTrue(SideQuestCatalog.AcceptQuest(sideQuests, "sq_class_atirador_fotons", 1, out _));
            var fotonsActive = ArcanaProfessionCatalog.EvaluateUnlock("atirador_fotons", sideQuests, hero, currentChapterIndex: 1);
            Assert.AreEqual(ArcanaUnlockReadiness.TrialInProgress, fotonsActive.Readiness);

            SideQuestCatalog.NotifyProgress(sideQuests, SideQuestObjectiveType.VisitPlanets, 1);
            var fotonsReady = ArcanaProfessionCatalog.EvaluateUnlock("atirador_fotons", sideQuests, hero, currentChapterIndex: 1);
            Assert.AreEqual(ArcanaUnlockReadiness.ReadyToClaim, fotonsReady.Readiness);
            Assert.IsTrue(fotonsReady.CanClaimUnlock);

            // Cavaleiro do Vazio valida unit.CrystallizedKills real (19 -> falso, 20 -> verdadeiro)
            hero.CrystallizedKills = 19;
            var void19 = ArcanaProfessionCatalog.EvaluateUnlock("cavaleiro_vazio", sideQuests, hero, currentChapterIndex: 3);
            Assert.IsFalse(void19.CrystallizedKillsMet, "19 abates cristalizados não devem satisfazer o requisito de 20.");

            hero.CrystallizedKills = 20;
            var void20 = ArcanaProfessionCatalog.EvaluateUnlock("cavaleiro_vazio", sideQuests, hero, currentChapterIndex: 3);
            Assert.IsTrue(void20.CrystallizedKillsMet, "20 abates cristalizados devem satisfazer o requisito de Cavaleiro do Vazio.");
        }

        [Test]
        public void CriticalHitImpactBannerRules_All7Languages_HardcoreCurveAndTriggerGating()
        {
            var seenPaths = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            var seenHeadlines = new System.Collections.Generic.HashSet<string>(System.StringComparer.Ordinal);
            var allLangs = (PlanetDiscover.Core.GameLanguage[])System.Enum.GetValues(typeof(PlanetDiscover.Core.GameLanguage));
            Assert.AreEqual(7, allLangs.Length, "O jogo deve manter exatamente 7 idiomas oficiais.");

            foreach (var lang in allLangs)
            {
                string resPath = CriticalHitImpactBannerRules.GetBannerResourcePath(lang);
                string headline = CriticalHitImpactBannerRules.GetLocalizedHeadline(lang);
                Assert.IsTrue(seenPaths.Add(resPath), $"Caminho de arte de crítico duplicado para {lang}: {resPath}");
                Assert.IsTrue(seenHeadlines.Add(headline), $"Texto de arte de crítico duplicado para {lang}: {headline}");

                string diskPng = System.IO.Path.Combine("Game", "Assets", "Resources", resPath + ".png");
                Assert.IsTrue(System.IO.File.Exists(diskPng), $"Arte localizada ausente em disco para {lang}: {diskPng}");
                Assert.IsTrue(System.IO.File.Exists(diskPng + ".meta"), $"Arquivo .meta ausente para {diskPng}");
                Assert.Greater(new System.IO.FileInfo(diskPng).Length, 50_000, $"PNG de {lang} muito pequeno/corrompido.");
            }

            // Gating rigoroso: somente dano crítico/headshot real (>0, sem rótulo de status) dispara
            Assert.IsTrue(CriticalHitImpactBannerRules.ShouldTriggerForHit(true, false, 450, false, false));
            Assert.IsTrue(CriticalHitImpactBannerRules.ShouldTriggerForHit(false, true, 900, false, false));
            Assert.IsFalse(CriticalHitImpactBannerRules.ShouldTriggerForHit(false, false, 450, false, false));
            Assert.IsFalse(CriticalHitImpactBannerRules.ShouldTriggerForHit(true, false, 0, true, true));
            Assert.IsFalse(CriticalHitImpactBannerRules.ShouldTriggerForHit(true, false, 200, true, false));

            // Coalesce anti-spam e combo chain
            Assert.IsTrue(CriticalHitImpactBannerRules.ShouldCoalesce(0.02f));
            Assert.IsFalse(CriticalHitImpactBannerRules.ShouldCoalesce(0.12f));
            Assert.AreEqual(2, CriticalHitImpactBannerRules.ComputeNextComboCount(1, 0.5f));
            Assert.AreEqual(1, CriticalHitImpactBannerRules.ComputeNextComboCount(4, 2.5f));
            Assert.AreEqual(CriticalHitImpactBannerRules.MaxComboStack, CriticalHitImpactBannerRules.ComputeNextComboCount(99, 0.2f));

            // Supressão respeita configuração, cutscene, rewind e loading
            Assert.IsFalse(CriticalHitImpactBannerRules.ShouldSuppress(true, false, false, false));
            Assert.IsTrue(CriticalHitImpactBannerRules.ShouldSuppress(false, false, false, false));
            Assert.IsTrue(CriticalHitImpactBannerRules.ShouldSuppress(true, true, false, false));
            Assert.IsTrue(CriticalHitImpactBannerRules.ShouldSuppress(true, false, true, false));
            Assert.IsTrue(CriticalHitImpactBannerRules.ShouldSuppress(true, false, false, true));

            // Coreografia hardcore em 4 estágios (Slam Fade-In -> Rebound/Shake -> Hold -> Stretch Fade-Out)
            var before = CriticalHitImpactBannerRules.Evaluate(-0.01f);
            Assert.IsFalse(before.Active);
            Assert.AreEqual(0f, before.MainAlpha);

            var fStart = CriticalHitImpactBannerRules.Evaluate(0.01f, comboCount: 1);
            var fMidIn = CriticalHitImpactBannerRules.Evaluate(0.055f, comboCount: 1);
            var fPeak = CriticalHitImpactBannerRules.Evaluate(0.14f, comboCount: 1);
            var fHold = CriticalHitImpactBannerRules.Evaluate(0.45f, comboCount: 1);
            var fFadeOut1 = CriticalHitImpactBannerRules.Evaluate(0.80f, comboCount: 1);
            var fFadeOut2 = CriticalHitImpactBannerRules.Evaluate(0.96f, comboCount: 1);
            var fEnd = CriticalHitImpactBannerRules.Evaluate(CriticalHitImpactBannerRules.TotalDurationSeconds + 0.01f);

            Assert.IsTrue(fStart.Active);
            Assert.Greater(fMidIn.MainAlpha, fStart.MainAlpha, "Fade-in deve subir rapidamente.");
            Assert.Greater(fStart.ScaleX, 1.7f, "Slam inicial deve entrar grande para impacto hardcore.");
            Assert.Greater(fStart.FlashAlpha, 0.5f, "Flash de lâmina deve acender no início do slam.");

            Assert.AreEqual(1f, fPeak.MainAlpha, 1e-4f);
            Assert.Greater(fPeak.GhostAlpha, 0.1f, "Ghost afterimage deve disparar logo após o slam.");
            Assert.Greater(fPeak.GhostScale, 1.05f, "Ghost afterimage deve expandir para fora.");

            Assert.AreEqual(1f, fHold.MainAlpha, 1e-4f);
            Assert.Less(fFadeOut1.MainAlpha, 1f, "Fade-out deve começar após HoldEndSeconds.");
            Assert.Less(fFadeOut2.MainAlpha, fFadeOut1.MainAlpha, "Fade-out deve ser monotonicamente decrescente.");
            Assert.Greater(fFadeOut2.ScaleX, fFadeOut2.ScaleY, "Saída hardcore deve esticar horizontalmente (razor stretch).");
            Assert.Greater(fFadeOut2.DriftY, fHold.DriftY, "Banner deve deslizar para cima ao dissolver.");
            Assert.IsFalse(fEnd.Active);
            Assert.AreEqual(0f, fEnd.MainAlpha);
        }
    }
}
