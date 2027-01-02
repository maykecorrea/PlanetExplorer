using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Brilho/Enigma dos 4 Pilares + nascimento das trevas (sigilo de 7 pontas invertido + desenterrar).</summary>
    public class PillarPuzzleAndDarkSpawnTests
    {
        // ───────────── Sigilo ─────────────
        [Test]
        public void Sigil_IsInvertedSevenPointStar_7over3_ClosedAndVisitsEveryVertexOnce()
        {
            Assert.AreEqual(7, HeptagramSigilGeometry.Points);
            Assert.That(HeptagramSigilGeometry.Step == 2 || HeptagramSigilGeometry.Step == 3, "{7/2} ou {7/3}");
            Assert.IsTrue(HeptagramSigilGeometry.IsInverted(), "uma ponta tem que apontar para -Z (para a câmera/quem chega)");
            HeptagramSigilGeometry.Vertex(0, out float x0, out float z0);
            Assert.AreEqual(0f, x0, 1e-4f);
            Assert.Less(z0, 0f);

            var xs = new float[16]; var zs = new float[16];
            int n = HeptagramSigilGeometry.FillStarPolyline(xs, zs);
            Assert.AreEqual(8, n, "7 arestas = 8 pontos (fecha no início)");
            Assert.AreEqual(xs[0], xs[7], 1e-4f); Assert.AreEqual(zs[0], zs[7], 1e-4f);

            var seen = new HashSet<string>();
            for (int i = 0; i < 7; i++)
            {
                seen.Add($"{Math.Round(xs[i], 3)}|{Math.Round(zs[i], 3)}");
                float r = (float)Math.Sqrt(xs[i] * xs[i] + zs[i] * zs[i]);
                Assert.AreEqual(HeptagramSigilGeometry.StarRadius, r, 1e-3f);
                // aresta pula (Step-1) vértices: ângulo central = Step * 360/7
                float a0 = (float)Math.Atan2(zs[i], xs[i]), a1 = (float)Math.Atan2(zs[i + 1], xs[i + 1]);
                float d = Math.Abs(a1 - a0); if (d > Math.PI) d = (float)(2 * Math.PI - d);
                float expected = (float)(Math.Min(HeptagramSigilGeometry.Step, 7 - HeptagramSigilGeometry.Step) * 2 * Math.PI / 7);
                Assert.AreEqual(expected, d, 1e-3f);
            }
            Assert.AreEqual(7, seen.Count, "visita os 7 vértices distintos");
            Assert.Greater(HeptagramSigilGeometry.OuterCircleRadius, HeptagramSigilGeometry.InnerCircleRadius, "círculo duplo");
            Assert.Greater(HeptagramSigilGeometry.InnerCircleRadius, HeptagramSigilGeometry.StarRadius, "estrela dentro do círculo");
            Assert.AreEqual(0, HeptagramSigilGeometry.RuneTicks % 7, "runas distribuídas por ponta");
        }

        [Test]
        public void Sigil_GlowMask_LightsTheLinesAndKeepsTheCenterDark()
        {
            const int size = 128;
            var m = HeptagramSigilGeometry.RasterizeGlowMask(size);
            Assert.AreEqual(size * size, m.Length);
            HeptagramSigilGeometry.Vertex(0, out float vx, out float vz);
            int px = (int)((vx * 0.5f + 0.5f) * (size - 1)), pz = (int)((vz * 0.5f + 0.5f) * (size - 1));
            float best = 0f;
            for (int dz = -2; dz <= 2; dz++) for (int dx = -2; dx <= 2; dx++)
            {
                int x = Math.Max(0, Math.Min(size - 1, px + dx)), z = Math.Max(0, Math.Min(size - 1, pz + dz));
                best = Math.Max(best, m[z * size + x]);
            }
            Assert.Greater(best, 0.5f, "ponta da estrela acesa");
            Assert.Less(m[(size / 2) * size + size / 2], 0.35f, "centro (onde o monstro sai) não é um borrão");
            Assert.Less(m[0], 0.05f, "canto fora do círculo apagado");
        }

        // ───────────── Tabela de estilos ─────────────
        [Test]
        public void EmergenceStyles_CoverEveryBestiaryMonster_AndBossesAreBosses()
        {
            int count = 0;
            foreach (var m in MonsterBestiaryCodex.AllMonsters)
            {
                count++;
                Assert.IsTrue(MonsterEmergenceStyleCatalog.HasExplicit(m.SpeciesId), $"sem estilo explícito: {m.SpeciesId}");
                var p = MonsterEmergenceStyleCatalog.Resolve(m.SpeciesId);
                Assert.IsTrue(p.IsExplicit);
                if (m.IsBoss) Assert.IsTrue(p.IsBoss, $"{m.SpeciesId} é chefe no codex");
            }
            Assert.GreaterOrEqual(count, 40);
        }

        [Test]
        public void EmergenceStyles_KharDunModels_And_BodyTypes()
        {
            string[] models = { "cavern_stone_monster", "khardun_scout_weak", "khardun_scout_strong", "monster_colosso_pedra_general",
                "monster_besta_crosta", "monster_devorador_crosta", "khardun_lava_crab", "boss_colosso_caranguejo_cosmico", "boss_colosso_subterraneo" };
            foreach (var id in models) Assert.IsTrue(MonsterEmergenceStyleCatalog.HasExplicit(id), id);

            Assert.AreEqual(MonsterEmergenceBody.HumanoidClaw, MonsterEmergenceStyleCatalog.Resolve("cavern_stone_monster").Body);
            Assert.AreEqual(MonsterEmergenceBody.QuadrupedScramble, MonsterEmergenceStyleCatalog.Resolve("monster_besta_crosta").Body);
            Assert.AreEqual(MonsterEmergenceBody.CrabBurst, MonsterEmergenceStyleCatalog.Resolve("khardun_lava_crab").Body);
            Assert.AreEqual(MonsterEmergenceBody.CrabBurst, MonsterEmergenceStyleCatalog.Resolve("monster_devorador_crosta").Body);
            Assert.AreEqual(MonsterEmergenceBody.FlyingPortal, MonsterEmergenceStyleCatalog.Resolve("mecha_bee_sentinel").Body);
            Assert.AreEqual(MonsterEmergenceBody.SerpentCoil, MonsterEmergenceStyleCatalog.Resolve("vaelmora_glass_hydra").Body);
            Assert.IsFalse(MonsterEmergenceStyleCatalog.Resolve("mecha_bee_sentinel").UsesDirt, "voador sai por portal, sem terra");
            Assert.IsTrue(MonsterEmergenceStyleCatalog.Resolve("boss_colosso_subterraneo").IsBoss);

            // Desconhecido = genérico (ou palpite pelo nome), nunca quebra
            var unk = MonsterEmergenceStyleCatalog.Resolve("monstro_que_nao_existe_xyz");
            Assert.IsFalse(unk.IsExplicit);
            Assert.AreEqual(MonsterEmergenceBody.GenericRise, unk.Body);
            Assert.AreEqual(MonsterEmergenceBody.CrabBurst, MonsterEmergenceStyleCatalog.Resolve(null, "Some_Crab_Variant").Body);
        }

        [Test]
        public void EmergenceDurations_NonBossBetween0_6And1s_BossLongerAndBigger()
        {
            foreach (MonsterEmergenceBody b in Enum.GetValues(typeof(MonsterEmergenceBody)))
            {
                float s = MonsterEmergenceStyleCatalog.EmergeSecondsFor(b, boss: false);
                Assert.That(s, Is.InRange(0.6f, 1.0f), b + " (Mayke t410u: sobe da terra em 0,6–1,0 s)");
                Assert.Greater(MonsterEmergenceStyleCatalog.EmergeSecondsFor(b, boss: true), 2.0f, b + " chefe");
            }
            Assert.Greater(MonsterEmergenceStyleCatalog.Resolve("boss_colosso_subterraneo").SigilRadiusMeters,
                MonsterEmergenceStyleCatalog.Resolve("cavern_stone_monster").SigilRadiusMeters);
        }

        // ───────────── Invulnerável enquanto sai ─────────────
        [Test]
        public void EmergenceClock_InvulnerableAndNoAi_UntilFullyOut()
        {
            var clock = new MonsterEmergenceClock();
            Assert.IsFalse(clock.IsInvulnerable);
            clock.Begin(MonsterEmergenceStyleCatalog.Resolve("cavern_stone_monster"));
            Assert.IsTrue(clock.IsInvulnerable); Assert.IsFalse(clock.AiEnabled); Assert.IsFalse(clock.CanTakeDamage);
            Assert.AreEqual(MonsterEmergencePhase.SigilDraw, clock.Phase);

            float total = clock.TotalSeconds;
            var phases = new List<MonsterEmergencePhase>();
            float lastRise = 0f;
            for (float t = 0f; t < total - 0.05f; t += 0.05f)
            {
                bool done = clock.Advance(0.05f);
                if (clock.Elapsed < total - 1e-3f)
                {
                    Assert.IsFalse(done);
                    Assert.IsTrue(clock.IsInvulnerable, $"tem que ser invulnerável em t={clock.Elapsed:0.00}");
                    Assert.IsFalse(clock.AiEnabled);
                }
                if (phases.Count == 0 || phases[phases.Count - 1] != clock.Phase) phases.Add(clock.Phase);
                Assert.GreaterOrEqual(clock.Rise01, lastRise - 1e-5f, "subida monotônica");
                lastRise = clock.Rise01;
            }
            clock.Advance(1f);
            Assert.AreEqual(MonsterEmergencePhase.Done, clock.Phase);
            Assert.IsFalse(clock.IsInvulnerable); Assert.IsTrue(clock.AiEnabled); Assert.IsTrue(clock.CanTakeDamage);
            CollectionAssert.IsSubsetOf(new[] { MonsterEmergencePhase.SigilDraw, MonsterEmergencePhase.Rising, MonsterEmergencePhase.RoarBeat }, phases);
            Assert.AreEqual(1f, clock.Rise01, 1e-4f);
        }

        [Test]
        public void EmergencePose_StartsUnderground_EndsStandingOnGround()
        {
            foreach (MonsterEmergenceBody b in Enum.GetValues(typeof(MonsterEmergenceBody)))
            {
                KharDunWorldCombatController.ComputeEmergencePose(b, false, 0f, 0f, 2f, out float dy0, out _, out _, out _, out _, out float s0);
                KharDunWorldCombatController.ComputeEmergencePose(b, false, 1f, 2f, 2f, out float dy1, out float p1, out float r1, out _, out _, out float s1);
                if (b == MonsterEmergenceBody.FlyingPortal) Assert.Less(s0, 1f, "voador começa pequeno no portal");
                else Assert.Less(dy0, -0.5f, b + " começa enterrado");
                Assert.AreEqual(0f, dy1, 0.02f, b + " termina no chão");
                Assert.AreEqual(1f, s1, 0.02f);
                Assert.AreEqual(0f, p1, 0.5f); Assert.AreEqual(0f, r1, 0.5f);
            }
        }

        [Test]
        public void PillarStoneEmission_MaterialSlotsMapToParts()
        {
            Assert.AreEqual(PillarActivationGlow.StoneEmissionPart.Crystal, PillarActivationGlow.ClassifyPart("turquoise"));
            Assert.AreEqual(PillarActivationGlow.StoneEmissionPart.Trim, PillarActivationGlow.ClassifyPart("gilt (Instance)"));
            Assert.AreEqual(PillarActivationGlow.StoneEmissionPart.Trim, PillarActivationGlow.ClassifyPart("electrum"));
            Assert.AreEqual(PillarActivationGlow.StoneEmissionPart.Trim, PillarActivationGlow.ClassifyPart("collars"));
            Assert.AreEqual(PillarActivationGlow.StoneEmissionPart.Recess, PillarActivationGlow.ClassifyPart("graphite"));
            Assert.AreEqual(PillarActivationGlow.StoneEmissionPart.Body, PillarActivationGlow.ClassifyPart("stone.001"));
            Assert.AreEqual(PillarActivationGlow.StoneEmissionPart.Body, PillarActivationGlow.ClassifyPart("Prop_cavern_light_pillar_4sides_em_6000"));
            Assert.AreEqual(PillarActivationGlow.StoneEmissionPart.Body, PillarActivationGlow.ClassifyPart(null));
        }

        [Test]
        public void PillarClimbGlow_ShaderInResources_AndFrontClimbsBottomToTop()
        {
            var sh = UnityEngine.Resources.Load<UnityEngine.Shader>(PillarActivationGlow.ClimbShaderResourcePath);
            Assert.IsNotNull(sh, "shader da subida tem que estar em Resources (entra no build)");
            Assert.GreaterOrEqual(sh.FindPropertyIndex("_GlowHeight"), 0);
            Assert.GreaterOrEqual(sh.FindPropertyIndex("_GlowColor"), 0);

            const float baseY = 10f, h = 4f;
            Assert.Less(PillarActivationGlow.ClimbFrontY(baseY, h, 0f), baseY, "começa abaixo da base");
            Assert.Greater(PillarActivationGlow.ClimbFrontY(baseY, h, 1f), baseY + h, "termina acima do topo (tudo aceso)");
            float prev = float.MinValue;
            for (float t = 0f; t <= 1f; t += 0.1f)
            {
                float f = PillarActivationGlow.ClimbFrontY(baseY, h, t);
                Assert.Greater(f, prev); prev = f;
            }
            // meio da subida: em baixo aceso, em cima apagado, anel na frente mais forte que o aceso
            float mid = PillarActivationGlow.ClimbFrontY(baseY, h, 0.5f);
            Assert.Greater(PillarActivationGlow.ClimbGlowAt(baseY + 0.3f, mid), 0.6f);
            Assert.Less(PillarActivationGlow.ClimbGlowAt(baseY + h - 0.2f, mid), 0.05f);
            Assert.Greater(PillarActivationGlow.ClimbGlowAt(mid, mid), PillarActivationGlow.ClimbGlowAt(baseY + 0.3f, mid));
        }

        [Test]
        public void DarkSpawn_ScorchReachesPastOuterRing_AndInnerGlowIsDimmed()
        {
            Assert.Greater(DarkSpawnSigilFx.ScorchScale * 0.78f, HeptagramSigilGeometry.OuterCircleRadius, "chão queimado passa do anel externo");
            Assert.AreEqual(0.9f * 0.6f, DarkSpawnSigilFx.GlowInsideCircle, 0.01f, "brilho dentro do círculo −40%");
        }

        // ───────────── Enigma dos 4 Pilares ─────────────
        private static readonly CavernPillarSymbol[] Wrong = { CavernPillarSymbol.JaggedC, CavernPillarSymbol.DestinyArrow, CavernPillarSymbol.DiamondPrism, CavernPillarSymbol.ArcC };

        private static PillarChoiceOutcome ChooseAll(Chapter01TrilogyProgressState s, CavernPillarSymbol[] syms)
        {
            var last = PillarChoiceOutcome.Rejected;
            for (int i = 0; i < 4; i++) last = KharDunPillarPuzzle.Choose(s, i, syms[i]);
            return last;
        }

        [Test]
        public void Puzzle_SolutionComesFromLoreTablet_NE_SE_NW_SW()
        {
            CollectionAssert.AreEqual(Chapter01KharDunState.SolutionRightToLeft, KharDunPillarPuzzleData.Solution);
            CollectionAssert.AreEqual(new[] { CavernPillarSymbol.ArcC, CavernPillarSymbol.DiamondPrism, CavernPillarSymbol.DestinyArrow, CavernPillarSymbol.JaggedC },
                KharDunPillarPuzzleData.Solution);
            Assert.AreEqual(0, KharDunPillarPuzzleData.PillarIndexOfSocket("Socket_PuzzlePillar_NE"));
            Assert.AreEqual(3, KharDunPillarPuzzleData.PillarIndexOfSocket("Socket_PuzzlePillar_SW"));
            Assert.AreEqual(-1, KharDunPillarPuzzleData.PillarIndexOfSocket("Socket_Chest_X"));
            Assert.AreEqual("Qual você quer ativar?", KharDunPillarPuzzleData.ModalQuestion);
            Assert.AreEqual("Ative na ordem para desbloquear o caminho.", KharDunPillarPuzzleData.TabletOrderInstruction);
            Assert.AreEqual("Dupla Seta", KharDunPillarPuzzleData.SymbolName(CavernPillarSymbol.DestinyArrow));
            Assert.AreEqual("^^", KharDunPillarPuzzleData.SymbolGlyph(CavernPillarSymbol.DestinyArrow));
            Assert.AreEqual("C Espinhoso", KharDunPillarPuzzleData.SymbolName(CavernPillarSymbol.JaggedC));
            Assert.AreEqual("C*", KharDunPillarPuzzleData.SymbolGlyph(CavernPillarSymbol.JaggedC));
            StringAssert.EndsWith("icon_pillar_arc_c", KharDunPillarPuzzleData.SymbolIconResourcePath(CavernPillarSymbol.ArcC));
            StringAssert.EndsWith("icon_pillar_jagged_c_glyph", KharDunPillarPuzzleData.SymbolGlyphResourcePath(CavernPillarSymbol.JaggedC));
        }

        [Test]
        public void PillarModal_ShowsTabletOrderInstruction_AndBothSocketVariantsUsePromptText()
        {
            Assert.AreEqual(
                "Ler — Ative na ordem para desbloquear o caminho",
                PlanetDiscover.Presentation.Input.WorldInteractPromptLogic.VerbForSocket("Socket_FloorInscription_Tablet"));
            Assert.AreEqual(
                "Ler — Ative na ordem para desbloquear o caminho",
                PlanetDiscover.Presentation.Input.WorldInteractPromptLogic.VerbForSocket("Socket_FloorInscriptionTablet"));

            var go = new UnityEngine.GameObject("PillarModalTabletTest");
            try
            {
                var modal = go.AddComponent<PlanetDiscover.Presentation.UI.PillarSymbolChoiceModal>();
                modal.OpenTabletInscription();
                Assert.IsTrue(modal.IsOpen);
                Assert.IsTrue(modal.IsTabletOpen);
                modal.CloseTabletInscription();
                Assert.IsFalse(modal.IsTabletOpen);
                Assert.IsFalse(modal.IsOpen);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Puzzle_Wrong_TurnsRedAndStartsWar_ThenWarClearedResets()
        {
            var s = new Chapter01TrilogyProgressState();
            Assert.AreEqual(PillarChoiceOutcome.PillarSet, KharDunPillarPuzzle.Choose(s, 0, CavernPillarSymbol.JaggedC));
            Assert.AreEqual(PillarGlowState.Activated, KharDunPillarPuzzle.GlowStateOf(s, 0));
            Assert.AreEqual(PillarGlowState.Dormant, KharDunPillarPuzzle.GlowStateOf(s, 1));

            Assert.AreEqual(PillarChoiceOutcome.WrongCombination, ChooseAll(s, Wrong));
            Assert.AreEqual(1, s.CenarioBPillarWrongAttempts);
            Assert.IsTrue(s.CenarioBPillarWarActive);
            for (int i = 0; i < 4; i++) Assert.AreEqual(PillarGlowState.Wrong, KharDunPillarPuzzle.GlowStateOf(s, i));
            Assert.IsFalse(KharDunPillarPuzzle.CanChoose(s, 0), "durante a guerra não mexe nos pilares");
            Assert.AreEqual(PillarChoiceOutcome.Rejected, KharDunPillarPuzzle.Choose(s, 0, CavernPillarSymbol.ArcC));
            Assert.IsFalse(s.CenarioBCrystalBridgeMaterialized);
            Assert.GreaterOrEqual(KharDunPillarPuzzleData.WarMonsterCount, 20);
            Assert.AreEqual(PlanetDiscover.Core.Combat.MapDepthLevelRules.CenarioBMinLevel, KharDunPillarPuzzleData.WarMinLevel);
            Assert.AreEqual(PlanetDiscover.Core.Combat.MapDepthLevelRules.CenarioBMaxLevel, KharDunPillarPuzzleData.WarMaxLevel);

            KharDunPillarPuzzle.OnWarCleared(s);
            Assert.IsFalse(s.CenarioBPillarWarActive);
            Assert.AreEqual(1, s.CenarioBPillarWrongAttempts);
            for (int i = 0; i < 4; i++) Assert.AreEqual(PillarGlowState.Dormant, KharDunPillarPuzzle.GlowStateOf(s, i));
        }

        [Test]
        public void Puzzle_Correct_TurnsGreenThenSolved_AndOpensBridge()
        {
            var s = new Chapter01TrilogyProgressState();
            Assert.AreEqual(PillarChoiceOutcome.CorrectCombination, ChooseAll(s, KharDunPillarPuzzleData.Solution));
            Assert.IsTrue(s.CenarioBPillarPuzzleSolved);
            Assert.IsFalse(s.CenarioBPillarSolvedByPartner);
            Assert.IsTrue(s.CenarioBCrystalBridgeMaterialized, "caminho liberado");
            Assert.AreEqual(0, s.CenarioBPillarWrongAttempts);
            for (int i = 0; i < 4; i++) Assert.AreEqual(PillarGlowState.Solved, KharDunPillarPuzzle.GlowStateOf(s, i));
            Assert.AreEqual(PillarChoiceOutcome.Rejected, KharDunPillarPuzzle.Choose(s, 0, CavernPillarSymbol.JaggedC), "resolvido fica resolvido");
        }

        [Test]
        public void Puzzle_SecondWrong_ValeriusTakesOverAndSolves()
        {
            var s = new Chapter01TrilogyProgressState();
            Assert.AreEqual(PillarChoiceOutcome.WrongCombination, ChooseAll(s, Wrong), "1º erro dispara guerra de monstros");
            Assert.AreEqual(1, s.CenarioBPillarWrongAttempts);
            KharDunPillarPuzzle.OnWarCleared(s);

            Assert.AreEqual(PillarChoiceOutcome.PartnerTakesOver, ChooseAll(s, Wrong), "2º erro já ativa a ajuda do Valerius");
            Assert.AreEqual(2, s.CenarioBPillarWrongAttempts);
            Assert.IsFalse(s.CenarioBPillarWarActive, "no 2º erro não tem guerra: o Valerius resolve");
            Assert.IsFalse(s.CenarioBPillarPuzzleSolved, "só resolve depois da fala");
            StringAssert.Contains("Deixa que eu resolvo", KharDunPillarPuzzleData.PartnerLine);

            KharDunPillarPuzzle.ApplyPartnerSolve(s);
            Assert.IsTrue(s.CenarioBPillarPuzzleSolved);
            Assert.IsTrue(s.CenarioBPillarSolvedByPartner);
            Assert.IsTrue(s.CenarioBCrystalBridgeMaterialized);
            Assert.IsTrue(KharDunPillarPuzzle.IsCorrect(s));
            Assert.AreEqual(PillarGlowState.Solved, KharDunPillarPuzzle.GlowStateOf(s, 2));
        }

        [Test]
        public void Puzzle_HeroDeath_ResetsPillars_KeepsAttemptsEvenIfCheckpointWasOlder()
        {
            var s = new Chapter01TrilogyProgressState();
            ChooseAll(s, Wrong);
            Assert.IsTrue(s.CenarioBPillarWarActive);
            int before = s.CenarioBPillarWrongAttempts;

            // o rewind carrega um snapshot do checkpoint (antes do erro)
            var rewound = new Chapter01TrilogyProgressState();
            KharDunPillarPuzzle.OnHeroDeathReset(rewound, before);
            Assert.AreEqual(1, rewound.CenarioBPillarWrongAttempts);
            Assert.IsFalse(rewound.CenarioBPillarWarActive);
            for (int i = 0; i < 4; i++) Assert.AreEqual(-1, rewound.CenarioBPillarChosenSymbols[i]);
            Assert.IsTrue(KharDunPillarPuzzle.CanChoose(rewound, 0), "pode tentar de novo");

            // rewind de um snapshot que já tinha a guerra ativa também reseta
            KharDunPillarPuzzle.OnHeroDeathReset(s, before);
            Assert.IsFalse(s.CenarioBPillarWarActive);
            Assert.AreEqual(PillarGlowState.Dormant, KharDunPillarPuzzle.GlowStateOf(s, 3));
        }

        [Test]
        public void Puzzle_PersistsAttemptsChoicesAndSolved_InSave()
        {
            var session = new GameSession(1234);
            var p = session.Chapter01Trilogy;
            KharDunPillarPuzzle.Choose(p, 0, CavernPillarSymbol.JaggedC);
            KharDunPillarPuzzle.Choose(p, 1, CavernPillarSymbol.DestinyArrow);
            p.CenarioBPillarWrongAttempts = 2;

            var repo = new LocalJsonSaveRepository();
            string json = repo.SerializeToJson(session);
            var restored = new GameSession(999);
            repo.DeserializeFromJson(restored, json);
            var r = restored.Chapter01Trilogy;
            Assert.AreEqual(2, r.CenarioBPillarWrongAttempts);
            Assert.AreEqual((int)CavernPillarSymbol.JaggedC, r.CenarioBPillarChosenSymbols[0]);
            Assert.AreEqual((int)CavernPillarSymbol.DestinyArrow, r.CenarioBPillarChosenSymbols[1]);
            Assert.AreEqual(-1, r.CenarioBPillarChosenSymbols[2]);
            Assert.AreEqual(PillarGlowState.Activated, KharDunPillarPuzzle.GlowStateOf(r, 0), "pilar aceso continua aceso depois de carregar");

            KharDunPillarPuzzle.ApplyPartnerSolve(r);
            string json2 = repo.SerializeToJson(restored);
            var again = new GameSession(5);
            repo.DeserializeFromJson(again, json2);
            Assert.IsTrue(again.Chapter01Trilogy.CenarioBPillarPuzzleSolved);
            Assert.IsTrue(again.Chapter01Trilogy.CenarioBPillarSolvedByPartner);
            Assert.IsTrue(again.Chapter01Trilogy.CenarioBCrystalBridgeMaterialized);
        }

        [Test]
        public void Puzzle_OldSaveWithBridge_CountsAsSolved_AndMissingArrayIsRepaired()
        {
            var s = new Chapter01TrilogyProgressState { CenarioBCrystalBridgeMaterialized = true, CenarioBPillarChosenSymbols = null };
            KharDunPillarPuzzle.Normalize(s);
            Assert.IsTrue(s.CenarioBPillarPuzzleSolved);
            Assert.AreEqual(4, s.CenarioBPillarChosenSymbols.Length);
            Assert.AreEqual(PillarGlowState.Solved, KharDunPillarPuzzle.GlowStateOf(s, 0));

            var fresh = new Chapter01TrilogyProgressState { CenarioBPillarChosenSymbols = new[] { 9, -5 } };
            KharDunPillarPuzzle.Normalize(fresh);
            CollectionAssert.AreEqual(new[] { -1, -1, -1, -1 }, fresh.CenarioBPillarChosenSymbols);
        }

        [Test]
        public void PillarWar_NeverSpawnsInUnreachableCentralIslandOrAbyss_AndAllSpawnsHavePathToHero()
        {
            var gridB = KharDunCenarioBGridData.Build();
            var nav = new PlanetDiscover.Core.Navigation.WalkGridNavGraph(
                KharDunCenarioBGridData.Width,
                KharDunCenarioBGridData.Height,
                KharDunCenarioBGridData.TileSizeMeters,
                KharDunCenarioBGridData.HeightStepMeters,
                (x, y) => gridB.IsWalkable(x, y, bridgeMaterialized: false),
                (x, y) => gridB.ElevationSteps[x, y]);

            // Centro da praça (20, 15.5) fica na Ilha Central isolada — exatamente como PlazaCenter
            float plazaCenterX = KharDunCenarioBGridData.GridToWorldX(20f);
            float plazaCenterZ = KharDunCenarioBGridData.GridToWorldZ(15.5f);

            // Testa ativação com o herói na Placa (34,15) e em cada um dos 4 Pilares
            var heroAnchors = new[]
            {
                (34, 15),
                (30, 5),
                (30, 26),
                (10, 6),
                (10, 25)
            };

            bool ExtraAllowed(int gx, int gy)
            {
                var k = gridB.Kinds[gx, gy];
                return k != KharDunCenarioBTileKind.AbyssPrecipice
                    && k != KharDunCenarioBTileKind.CrystalBridge
                    && k != KharDunCenarioBTileKind.CentralIsland
                    && k != KharDunCenarioBTileKind.CavernWall;
            }

            foreach (var (hx, hy) in heroAnchors)
            {
                float heroX = KharDunCenarioBGridData.GridToWorldX(hx);
                float heroZ = KharDunCenarioBGridData.GridToWorldZ(hy);
                var spawns = PlanetDiscover.Core.Monsters.EnemyRespawnRules.BuildReachableRingSpawnPositions(
                    nav,
                    heroX,
                    heroZ,
                    plazaCenterX,
                    plazaCenterZ,
                    KharDunPillarPuzzleData.WarMonsterCount,
                    ExtraAllowed,
                    minHeroSeparationMeters: 4.2f,
                    minRingRadiusMeters: 18.5f,
                    ringStepMeters: 1.8f);

                Assert.AreEqual(KharDunPillarPuzzleData.WarMonsterCount, spawns.Count);
                var path = new System.Collections.Generic.List<PlanetDiscover.Core.Navigation.NavPoint>(64);
                for (int i = 0; i < spawns.Count; i++)
                {
                    Assert.IsTrue(nav.WorldToCell(spawns[i].x, spawns[i].z, out int gx, out int gy));
                    var kind = gridB.Kinds[gx, gy];
                    Assert.AreNotEqual(KharDunCenarioBTileKind.CentralIsland, kind, $"Mob {i} caiu na Ilha Central isolada!");
                    Assert.AreNotEqual(KharDunCenarioBTileKind.AbyssPrecipice, kind, $"Mob {i} caiu no Precipício!");
                    Assert.AreNotEqual(KharDunCenarioBTileKind.CrystalBridge, kind, $"Mob {i} caiu na Ponte inativa!");
                    Assert.IsTrue(nav.FindPathWorld(heroX, heroZ, spawns[i].x, spawns[i].z, path),
                        $"Mob {i} em ({gx},{gy}) não tem caminho A* até o herói em ({hx},{hy})!");
                }
            }
        }

        [Test]
        public void CrystalBridge_DeactivatedOnStart_ReappearsActiveWhenPuzzleSolved()
        {
            var host = new UnityEngine.GameObject("CenBBridgeTestHost");
            var bridge = new UnityEngine.GameObject("cavern_crystal_bridge");
            var lightCenter = new UnityEngine.GameObject("Light_CrystalBridge_Center");
            try
            {
                var ctrl = host.AddComponent<PlanetDiscover.Presentation.KharDunSceneRuntimeController>();
                ctrl.SceneKind = PlanetDiscover.Presentation.KharDunSceneKind.CenarioB_CavernaDos4Pilares;
                var session = new GameSession(9090);
                session.Chapter01Trilogy.CenarioBCrystalBridgeMaterialized = false;
                session.Chapter01Trilogy.CenarioBPillarPuzzleSolved = false;
                ctrl.BindSession(session);

                // 1. Antes do enigma: esconde a ponte e a luz (fica inativa na cena)
                ctrl.SyncCenarioBCrystalBridgeVisibility(false);
                Assert.IsFalse(bridge.activeSelf, "Antes de resolver o enigma, a Ponte de Cristal deve ficar oculta.");
                Assert.IsFalse(lightCenter.activeSelf);

                // 2. Ao resolver o enigma: mesmo estando inativa (GameObject.Find retornaria null!), deve reaparecer ativa!
                ctrl.OnPillarPuzzleSolved();
                Assert.IsTrue(session.Chapter01Trilogy.CenarioBCrystalBridgeMaterialized);
                Assert.IsTrue(bridge.activeSelf, "Após resolver o enigma, a Ponte de Cristal precisa voltar a ficar ativa e visível!");
                Assert.IsTrue(lightCenter.activeSelf, "Luz da Ponte de Cristal deve acender junto com a ponte.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                UnityEngine.Object.DestroyImmediate(bridge);
                UnityEngine.Object.DestroyImmediate(lightCenter);
            }
        }

        [Test]
        public void PartnerEnigmaDialogueBar_UsesNewAaaGlobalCosmicTheme_FramelessPortrait_AndNamePlate()
        {
            var go = new UnityEngine.GameObject("PartnerEnigmaDialogueAaaTest");
            try
            {
                var modal = go.AddComponent<PlanetDiscover.Presentation.UI.PillarSymbolChoiceModal>();
                modal.ShowPartnerLine(KharDunPillarPuzzleData.PartnerLine, 3.4f, () => { });

                Assert.IsTrue(modal.IsDialogueShowing, "A barra de diálogo do Valerius deve ficar ativa ao resolver o enigma.");
                Assert.IsNotNull(modal.Canvas);

                var partnerRoot = modal.Canvas.transform.Find("PartnerLine");
                Assert.IsNotNull(partnerRoot, "Raiz PartnerLine deve existir.");
                Assert.IsNotNull(partnerRoot.GetComponent<UnityEngine.CanvasGroup>(), "CanvasGroup cinematográfico para fade-in AAA.");

                var dialogueBox = partnerRoot.Find("DialogueBox");
                Assert.IsNotNull(dialogueBox, "Nova barra DialogueBox no padrão PartyDialogueBoxPanel deve existir.");
                Assert.IsNotNull(dialogueBox.Find("GlobalChat_BodyBg"), "Fundo cósmico-obsidiana AAA deve estar aplicado.");
                Assert.IsNotNull(dialogueBox.Find("GlobalChat_CosmicFrameArt"), "Moldura 9-slice AAA dialogue_balloon_cosmic_frame deve estar aplicada.");
                Assert.IsNotNull(dialogueBox.Find("GlobalChat_TopCrestAAA"), "Crista estelar AAA dialogue_top_crest_aaa deve coroar a barra.");

                var namePlate = dialogueBox.Find("NamePlate");
                Assert.IsNotNull(namePlate, "Placa flutuante NamePlate obsidiana-ouro deve existir.");
                var nameText = namePlate.Find("Name")?.GetComponent<UnityEngine.UI.Text>();
                Assert.IsNotNull(nameText);
                StringAssert.Contains("Valerius", nameText.text);

                var lineText = dialogueBox.Find("Line")?.GetComponent<UnityEngine.UI.Text>();
                Assert.IsNotNull(lineText);
                StringAssert.Contains("Deixa que eu resolvo", lineText.text);

                var portrait = dialogueBox.Find("PortraitLeft");
                Assert.IsNotNull(portrait, "Retrato frameless do Valerius à esquerda deve existir.");
                Assert.AreEqual(0, portrait.GetComponentsInChildren<UnityEngine.UI.Image>(true).Length,
                    "Retrato do Valerius deve ser sem moldura/quadro (regra PartyDialogueBoxPanel).");
                var raw = portrait.GetComponentInChildren<UnityEngine.UI.RawImage>(true);
                Assert.IsNotNull(raw);
                Assert.IsNotNull(raw.texture, "Retrato 2D oficial do Valerius Korr deve estar carregado.");

                var hints = dialogueBox.Find("Hints");
                Assert.IsNotNull(hints, "Barra de keycaps F/Clique deve existir.");
                Assert.IsNotNull(hints.Find("Key_F"), "Keycap [F] deve existir.");
                Assert.IsNotNull(hints.Find("Key_Clique"), "Keycap [Clique] deve existir.");

                modal.Close();
                Assert.IsFalse(modal.IsDialogueShowing, "Close() deve encerrar a barra de diálogo limpa.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void KharDunToastBanner_ContextualPalette_DistinguishesEnigmaStates()
        {
            PlanetDiscover.Presentation.KharDunSceneRuntimeController.ResolveToastVisualPalette(
                "Os 4 Pilares ressoam em verde!", out var greenAccent, out _);
            Assert.Greater(greenAccent.g, greenAccent.r, "Toast dos 4 pilares verdes deve pulsar em esmeralda.");

            PlanetDiscover.Presentation.KharDunSceneRuntimeController.ResolveToastVisualPalette(
                "COMBINAÇÃO ERRADA! A caverna sangra em vermelho — os mortos se levantam!", out var redAccent, out _);
            Assert.AreEqual(PlanetDiscover.Presentation.UI.GlobalCosmicChatTheme.BossAccentCrimson, redAccent);

            PlanetDiscover.Presentation.KharDunSceneRuntimeController.ResolveToastVisualPalette(
                "Valerius gira os pilares um a um: [C] → [◇] → [^^] → [C*].", out var goldAccent, out _);
            Assert.AreEqual(PlanetDiscover.Presentation.UI.GlobalCosmicChatTheme.MentorAccentGold, goldAccent);

            PlanetDiscover.Presentation.KharDunSceneRuntimeController.ResolveToastVisualPalette(
                "Mensagem padrão de exploração.", out var cyanAccent, out _);
            Assert.AreEqual(PlanetDiscover.Presentation.UI.GlobalCosmicChatTheme.HeroAccentCyan, cyanAccent);
        }

        [Test]
        public void PillarCardSelectionState_HoverEnterAndExit_NeverSticksAndDecaysToZero()
        {
            var state = new PillarCardSelectionState();
            state.Reset(currentSymbolIndex: -1);

            for (int i = 0; i < PillarCardSelectionState.CardCount; i++)
            {
                Assert.AreEqual(0f, state.GetHoverIntensity(i), 0.0001f);
                Assert.IsFalse(state.IsCurrentActiveSymbol(i));
            }

            // Passa o mouse por todos os 4 cartões em sequência e sai de cada um
            for (int i = 0; i < PillarCardSelectionState.CardCount; i++)
            {
                Assert.IsTrue(state.OnPointerEnter(i));
                for (int step = 0; step < 5; step++)
                {
                    bool done = state.Tick(0.05f, out int completed);
                    Assert.IsFalse(done, "Passar o mouse jamais deve confirmar seleção.");
                    Assert.AreEqual(-1, completed);
                }
                Assert.Greater(state.GetHoverIntensity(i), 0.9f);
                state.OnPointerExit(i);
            }

            // Deixa o fade-out completar — NENHUM cartão pode ficar preso aceso (regressão do antigo Mathf.Min(a, 0.28f))
            for (int step = 0; step < 12; step++)
                Assert.IsFalse(state.Tick(0.05f, out _));

            Assert.AreEqual(-1, state.HoveredIndex);
            Assert.IsFalse(state.IsConfirming);
            for (int i = 0; i < PillarCardSelectionState.CardCount; i++)
                Assert.AreEqual(0f, state.GetHoverIntensity(i), 0.0001f, $"Cartão {i} ficou preso aceso após saída do mouse!");

            // Clique inicia pulso cósmico de confirmação, bloqueia duplo clique e conclui no índice correto
            Assert.IsTrue(state.TryBeginConfirm(2));
            Assert.IsTrue(state.IsConfirming);
            Assert.IsFalse(state.TryBeginConfirm(1), "Segundo clique durante confirmação deve ser ignorado.");
            int finalIdx = -1;
            bool finished = false;
            for (int step = 0; step < 10 && !finished; step++)
                finished = state.Tick(0.05f, out finalIdx);
            Assert.IsTrue(finished, "Confirmação deve concluir ao fim de ConfirmBurstSeconds.");
            Assert.AreEqual(2, finalIdx);
            Assert.IsFalse(state.IsConfirming);
        }

        [Test]
        public void PillarModal_CosmicSelectionVfx_HoverNeverSticks_HollowRim_AndClickSelectsCleanly()
        {
            var go = new UnityEngine.GameObject("PillarModalCosmicHoverTest");
            try
            {
                var modal = go.AddComponent<PlanetDiscover.Presentation.UI.PillarSymbolChoiceModal>();
                CavernPillarSymbol? chosen = null;
                modal.Open(3, currentSymbol: -1, wrongAttempts: 0, sym => chosen = sym, () => { });

                // Todos os 4 cartões começam apagados e com camadas cósmicas AAA sem raycast bloqueante
                var cardRoot = modal.Canvas.transform.Find("PillarModal/Card");
                Assert.IsNotNull(cardRoot);
                for (int i = 0; i < 4; i++)
                {
                    Assert.AreEqual(0f, modal.GetCardHighlightAlpha(i), 0.0001f, $"Cartão {i} deve iniciar sem highlight.");
                    var slot = cardRoot.Find("Symbol_" + i);
                    Assert.IsNotNull(slot);
                    Assert.IsNotNull(slot.Find("OuterCosmicHalo"), "Halo cósmico externo AAA deve existir.");
                    Assert.IsNotNull(slot.Find("MedallionAura"), "Aura radial cósmica do medalhão deve existir.");
                    Assert.IsNotNull(slot.Find("MedallionRing"), "Anel rúnico giratório deve existir.");
                    Assert.IsNotNull(slot.Find("OrbitComets"), "Cometas orbitais devem existir.");
                    Assert.IsNotNull(slot.Find("CrestFlare"), "Estrela na gema superior deve existir.");
                    var particles = slot.Find("CosmicParticles");
                    Assert.IsNotNull(particles);
                    Assert.GreaterOrEqual(particles.childCount, 14, "Cartão precisa de partículas cósmicas.");

                    var hiImg = slot.Find("HoverGlow")?.GetComponent<UnityEngine.UI.Image>();
                    Assert.IsNotNull(hiImg);
                    Assert.IsNotNull(hiImg.sprite, "HoverGlow deve usar sprite cósmico oco em vez de retângulo chapado.");
                    var tex = hiImg.sprite.texture;
                    Assert.Less(tex.GetPixel(tex.width / 2, tex.height / 2).a, 0.01f,
                        "Centro do HoverGlow deve ser 100% transparente (zero retângulo ciano cobrindo o cartão).");
                }

                // Passa o mouse nos cartões 0 e 1 e sai — ambos voltam rigorosamente a alpha 0 e NÃO disparam escolha
                modal.SimulateCardHoverEnter(0);
                modal.TickModalVisuals(0.10f);
                modal.TickModalVisuals(0.10f);
                Assert.Greater(modal.GetCardHighlightAlpha(0), 0.5f, "Cartão em hover deve acender a borda cósmica.");
                Assert.AreEqual(0f, modal.GetCardHighlightAlpha(1), 0.0001f, "Outros cartões devem permanecer limpos.");

                modal.SimulateCardHoverExit(0);
                modal.SimulateCardHoverEnter(1);
                modal.TickModalVisuals(0.10f);
                modal.SimulateCardHoverExit(1);
                for (int s = 0; s < 10; s++) modal.TickModalVisuals(0.05f);

                Assert.IsNull(chosen, "Passar o mouse jamais deve selecionar o símbolo.");
                for (int i = 0; i < 4; i++)
                    Assert.AreEqual(0f, modal.GetCardHighlightAlpha(i), 0.0001f, $"Cartão {i} ficou preso aceso após sair do hover!");

                // Clique explícito no cartão 2 escolhe DestinyArrow e fecha o modal
                modal.SimulateCardClick(2);
                Assert.AreEqual(CavernPillarSymbol.DestinyArrow, chosen);
                Assert.IsFalse(modal.IsOpen);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
