using Enum = System.Enum;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// fix/monster-attack-speed (Mayke t386u/t404u): percepção por cone de visão + linha de visada, estado ATENTO
    /// (CombatIdle encarando o herói), engajar em &lt; 0,2 s por proximidade, perder aggro só sem ver por alguns s,
    /// e IA agressiva: correr colado de um monstro (até 9 m/s) não passa sem levar pelo menos 1 golpe.
    /// </summary>
    public class MonsterPerceptionAndAggressionTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();
        [TearDown] public void TearDown() { foreach (var g in _spawned) if (g != null) Object.DestroyImmediate(g); _spawned.Clear(); }

        private static MonsterSenseProfile Scout => MonsterPerceptionRules.ProfileFor(MonsterCombatRank.Soldier, false);

        [Test]
        public void SightCone_UsesAngleDistanceLineOfSightAndInvisibility()
        {
            var p = Scout;
            // monstro na origem olhando +Z (yaw 0)
            Assert.IsTrue(MonsterPerceptionRules.Sees(p, 0f, 0f, 0f, 0f, 8f, true, false), "à frente, no alcance");
            Assert.IsTrue(MonsterPerceptionRules.Sees(p, 0f, 0f, 0f, 4f, 6f, true, false), "dentro do cone (~34°)");
            Assert.IsFalse(MonsterPerceptionRules.Sees(p, 0f, 0f, 0f, 8f, 1f, true, false), "fora do cone (~83°)");
            Assert.IsFalse(MonsterPerceptionRules.Sees(p, 0f, 0f, 0f, 0f, -6f, true, false), "pelas costas não vê");
            Assert.IsFalse(MonsterPerceptionRules.Sees(p, 0f, 0f, 0f, 0f, p.SightRange + 0.5f, true, false), "longe demais");
            Assert.IsFalse(MonsterPerceptionRules.Sees(p, 0f, 0f, 0f, 0f, 6f, false, false), "parede no meio (raycast bloqueado)");
            Assert.IsFalse(MonsterPerceptionRules.Sees(p, 0f, 0f, 0f, 0f, 6f, true, true), "invisível");
            Assert.IsTrue(MonsterPerceptionRules.Sees(p, 0f, 0f, 90f, 6f, 0f, true, false), "yaw 90 olha para +X");
            Assert.AreEqual(90f, MonsterPerceptionRules.AngleToTargetDeg(0f, 0f, 0f, 5f, 0f), 0.01f);

            var crab = MonsterPerceptionRules.ProfileFor(MonsterCombatRank.Soldier, true);
            var gen = MonsterPerceptionRules.ProfileFor(MonsterCombatRank.General, false);
            Assert.Greater(crab.SightHalfAngleDeg, p.SightHalfAngleDeg, "caranguejo: olhos nos pedúnculos, cone mais largo");
            Assert.Greater(gen.SightRange, p.SightRange, "General enxerga mais longe");
            foreach (var s in new[] { p, crab, gen })
            {
                Assert.Less(s.ProximityRadius, s.EngageRadius);
                Assert.Less(s.EngageRadius, s.SightRange);
            }
        }

        [Test]
        public void Awareness_AlertThenEngage_ProximityInstant_LoseOnlyAfterSeconds()
        {
            var p = Scout;
            var U = MonsterAwareness.Unaware; var A = MonsterAwareness.Alert; var E = MonsterAwareness.Engaged;
            Assert.AreEqual(A, MonsterPerceptionRules.NextAwareness(U, p, 10f, false, true, 0f, 0f), "visto longe → atento (encara em CombatIdle)");
            Assert.AreEqual(A, MonsterPerceptionRules.NextAwareness(A, p, 10f, false, true, 5f, 0f), "longe continua só olhando");
            Assert.AreEqual(A, MonsterPerceptionRules.NextAwareness(A, p, 6f, false, true, 0.1f, 0f), "no raio de engajar: alerta curto primeiro");
            Assert.AreEqual(E, MonsterPerceptionRules.NextAwareness(A, p, 6f, false, true, p.AlertEngageDelaySeconds, 0f), "depois do alerta parte");
            Assert.AreEqual(E, MonsterPerceptionRules.NextAwareness(U, p, 2f, true, false, 0f, 0f), "colado (até pelas costas) engaja na hora");
            Assert.AreEqual(A, MonsterPerceptionRules.NextAwareness(A, p, 10f, false, false, 1f, 0.1f), "perdeu de vista há pouco: segue atento");
            Assert.AreEqual(E, MonsterPerceptionRules.NextAwareness(A, p, 10f, false, false, 1f, MonsterPerceptionRules.HuntAfterUnseenSeconds), "sumiu: vai caçar, não volta a patrulhar");
            Assert.AreEqual(U, MonsterPerceptionRules.NextAwareness(U, p, 10f, false, false, 0f, 0f), "nunca detectou: segue em patrulha");
            Assert.Less(MonsterPerceptionRules.SenseIntervalSeconds, 0.2f, "reação < 0,2 s");
        }

        [Test]
        public void SwingArc_AlignedByAttackDirection_CenteredOnChest_NotByBone()
        {
            var feet = new Vector3(3f, 1.5f, -2f);
            foreach (var dir in new[] { Vector3.forward, new Vector3(1f, 0.6f, 1f), new Vector3(-1f, -0.3f, 0.2f) })
                foreach (MonsterAttackMove move in Enum.GetValues(typeof(MonsterAttackMove)))
                    for (int hit = 0; hit < 2; hit++)
                    {
                        float roll = MonsterSwingArcFx.RollFor(move, hit, hit);
                        MonsterSwingArcFx.ArcPose(feet, dir, roll, 1.1f, out Vector3 c, out Quaternion rot);
                        Assert.AreEqual(feet.y + 1.1f, c.y, 1e-4f, "centro no peito");
                        Assert.AreEqual(feet.x, c.x, 1e-4f); Assert.AreEqual(feet.z, c.z, 1e-4f);
                        Vector3 belly = rot * Vector3.forward;
                        Vector3 flat = new Vector3(dir.x, 0f, dir.z).normalized;
                        Assert.Greater(Vector3.Dot(belly, flat), 0.97f, $"barriga da meia-lua para o ataque ({move}, roll {roll})");
                    }
            Assert.That(MonsterSwingArcFx.SweepSeconds + MonsterSwingArcFx.FadeSeconds, Is.LessThan(0.25f), "rastro curto: não suja a leitura");
        }

        [Test]
        public void Aggro_NeverExpires_OnlyHeroDeathTeleportOrMonsterDeathStopIt()
        {
            var p = Scout;
            var E = MonsterAwareness.Engaged;
            // Engajado: nenhum tempo sem visão, nenhuma distância faz voltar (Mayke t417u: "os bichos NUNCA DESISTEM")
            foreach (float unseen in new[] { 0f, 5f, 60f, 3600f, float.MaxValue })
                foreach (float dist in new[] { 1f, 30f, 500f, 1e6f })
                {
                    Assert.AreEqual(E, MonsterPerceptionRules.NextAwareness(E, p, dist, false, false, unseen, unseen), $"engajado, {unseen}s sem ver a {dist} m");
                    Assert.AreEqual(E, MonsterPerceptionRules.NextAwareness(E, p, dist, false, true, unseen, unseen));
                }
            Assert.IsFalse(MonsterPerceptionRules.ShouldDropAggro(false, false, false), "sem morte/teleporte o aggro nunca cai");
            Assert.IsTrue(MonsterPerceptionRules.ShouldDropAggro(true, false, false), "herói morreu");
            Assert.IsTrue(MonsterPerceptionRules.ShouldDropAggro(false, true, false), "herói teleportou / trocou de cena");
            Assert.IsTrue(MonsterPerceptionRules.ShouldDropAggro(false, false, true), "monstro morreu");
            // Atento que perde de vista também não volta a patrulhar: vira caça
            var a = MonsterAwareness.Alert;
            for (float t = 0f; t < 120f; t += 0.1f) a = MonsterPerceptionRules.NextAwareness(a, p, 20f, false, false, t, t);
            Assert.AreEqual(E, a, "após 2 min sem ver: caçando, nunca Unaware");
            // Andar normal não é teleporte; salto de checkpoint é
            Assert.IsFalse(MonsterPerceptionRules.IsTeleportJump(9f * 0.1f), "correndo 9 m/s num quadro lento");
            Assert.IsTrue(MonsterPerceptionRules.IsTeleportJump(40f));
        }

        [Test]
        public void Turn_IsSmoothSlerpWithRateCap_AndTakesShortestPath()
        {
            float y = 0f; float prevStep = float.MaxValue;
            for (int i = 0; i < 6; i++)
            {
                float n = MonsterPerceptionRules.TurnTowardsYaw(y, 90f, 1f / 60f);
                float step = n - y;
                Assert.Greater(step, 0f);
                Assert.LessOrEqual(step, MonsterPerceptionRules.MaxTurnDegPerSecond / 60f + 1e-3f, "teto de velocidade angular");
                Assert.LessOrEqual(step, prevStep + 1e-3f, "desacelera chegando (slerp)");
                prevStep = step; y = n;
            }
            for (int i = 0; i < 60; i++) y = MonsterPerceptionRules.TurnTowardsYaw(y, 90f, 1f / 60f);
            Assert.AreEqual(90f, y, 0.5f, "encara o alvo em < 1 s");
            float w = MonsterPerceptionRules.TurnTowardsYaw(170f, -170f, 1f / 60f);
            Assert.IsTrue(w > 170f || w < -170f, "170 → -170 passa por 180 (20°), não volta 340°");
        }

        [Test]
        public void RunningPastAMonster_AlwaysTakesAtLeastOneHit()
        {
            var p = Scout;
            foreach (float speed in new[] { 6.5f, 9.0f })
                foreach (float closest in new[] { 0.5f, 1.5f, 2.0f, 2.5f })
                    foreach (float phase in new[] { 0.001f, 0.05f, MonsterPerceptionRules.SenseIntervalSeconds })
                    {
                        float t = MonsterAggressionRules.SimulateRunPast(closest, speed, p, 2.2f, KharDunCrabRules.DefaultEnemyMoveSpeed,
                            MonsterAttackRules.RegularAttackIntervalSeconds, MonsterAttackRules.RegularImpactSeconds, phase);
                        Assert.Greater(t, 0f, $"herói a {speed} m/s passando a {closest} m (fase {phase}) saiu ileso");
                    }
            // caranguejo comum (mais lento) e General também pegam quem passa a 2,5 m correndo
            float crab = MonsterAggressionRules.SimulateRunPast(2.5f, 9f, MonsterPerceptionRules.ProfileFor(MonsterCombatRank.Soldier, true), 2.2f,
                KharDunCrabRules.CommonCrabMoveSpeed, MonsterAttackRules.RegularAttackIntervalSeconds, MonsterAttackRules.CommonCrabImpactSeconds);
            Assert.Greater(crab, 0f, "caranguejo comum");
            float gen = MonsterAggressionRules.SimulateRunPast(2.5f, 9f, MonsterPerceptionRules.ProfileFor(MonsterCombatRank.General, false), 2.8f,
                KharDunCrabRules.GeneralEnemyMoveSpeed, MonsterAttackRules.GeneralAttackIntervalSeconds, MonsterAttackRules.GeneralImpactSeconds);
            Assert.Greater(gen, 0f, "General");
            // longe (6 m) dá para passar: não é tiro teleguiado
            Assert.Less(MonsterAggressionRules.SimulateRunPast(6.5f, 9f, p, 2.2f, KharDunCrabRules.DefaultEnemyMoveSpeed,
                MonsterAttackRules.RegularAttackIntervalSeconds, MonsterAttackRules.RegularImpactSeconds), 0f, "a 6,5 m passa ileso");
        }

        [Test]
        public void Aggression_SprintLungeAndFlank()
        {
            float b = KharDunCrabRules.DefaultEnemyMoveSpeed;
            Assert.Greater(MonsterAggressionRules.ChaseSpeed(b, 8f), b, "arrancada longe");
            Assert.AreEqual(b, MonsterAggressionRules.ChaseSpeed(b, 3f), 1e-5f);
            Assert.IsTrue(MonsterAggressionRules.ShouldLunge(3.5f, 2.2f, 0f, 0f), "bote a 3,5 m");
            Assert.IsFalse(MonsterAggressionRules.ShouldLunge(3.5f, 2.2f, 0f, 1f), "bote em recarga");
            Assert.IsFalse(MonsterAggressionRules.ShouldLunge(1.5f, 2.2f, 0f, 0f), "no alcance: golpe normal");
            Assert.IsFalse(MonsterAggressionRules.ShouldLunge(6f, 2.2f, 0f, 0f), "longe: persegue");
            Assert.That(MonsterAggressionRules.LungeImpactSeconds, Is.InRange(0.15f, 0.25f), "antecipação curta e legível");
            Assert.AreEqual(MonsterAttackMove.Investida, MonsterAttackRules.ChooseMove(true, 0.9));
            Assert.AreEqual(MonsterAttackMove.ComboDuplo, MonsterAttackRules.ChooseMove(false, 0.1));
            Assert.AreEqual(MonsterAttackMove.Golpe, MonsterAttackRules.ChooseMove(false, 0.9));
            Assert.AreEqual(2, MonsterAttackRules.HitsFor(MonsterAttackMove.ComboDuplo));
            Assert.AreNotEqual(MonsterAttackRules.HumanoidClipFor(MonsterAttackMove.Golpe, 0, 0), MonsterAttackRules.HumanoidClipFor(MonsterAttackMove.Golpe, 0, 1), "golpe alterna");
            Assert.AreNotEqual(MonsterAttackRules.HumanoidClipFor(MonsterAttackMove.ComboDuplo, 0, 0), MonsterAttackRules.HumanoidClipFor(MonsterAttackMove.ComboDuplo, 1, 0), "combo: 2 golpes diferentes");
            foreach (var clipName in new[] { MonsterAttackRules.HumanoidStrikeClipA, MonsterAttackRules.HumanoidStrikeClipB, MonsterAttackRules.HumanoidComboClip2, MonsterAttackRules.HumanoidLungeClip })
                Assert.IsNotNull(HeroAnimationController.LoadClipByResourceName(clipName), clipName);
            Assert.IsTrue(MonsterAttackRules.ShouldApplyIncomingHitStop(1.6f, 0f));
            Assert.IsFalse(MonsterAttackRules.ShouldApplyIncomingHitStop(1.1f, 1f), "bando não trava o jogo");
            Assert.That(MonsterAttackRules.IncomingHitStopSeconds, Is.InRange(0.02f, 0.035f));
            Assert.AreEqual(0f, MonsterAggressionRules.StrikeStepMeters(0.8f, 0f, 2.6f, 0.016f), 1e-5f, "não entra dentro do alvo");
            Assert.AreEqual(0f, MonsterAggressionRules.StrikeStepMeters(1.6f, 0f, 2.6f, 0.016f), 1e-5f, "não cola peito a peito no herói");
            Assert.AreEqual(0f, MonsterAggressionRules.StrikeStepMeters(3f, 2.6f, 2.6f, 0.016f), 1e-5f, "teto do avanço");
            float commonStop = MonsterAggressionRules.PreferredStrikeStopMeters(2.75f, 0.45f, 0.55f);
            float generalStop = MonsterAggressionRules.PreferredStrikeStopMeters(3.35f, 0.70f, 0.55f);
            Assert.That(commonStop, Is.InRange(1.75f, 2.55f), "folga natural de melee comum");
            Assert.Greater(generalStop, commonStop, "General maior mantém ainda mais folga");
            Assert.AreEqual(0f, MonsterAggressionRules.StrikeStepMeters(commonStop - 0.05f, 0f, 2.6f, 0.016f, commonStop), 1e-5f, "respeita parada personalizada");
            float f = 0f;
            for (int i = 0; i < 10; i++)
            {
                f = MonsterAggressionRules.NextFlankOffset(f, i % 3 == 0 ? -1 : 1);
                Assert.LessOrEqual(Mathf.Abs(f), MonsterAggressionRules.MaxFlankOffsetRadians + 1e-4f);
            }
        }

        [Test]
        public void CrabCombatIdle_RaisesClawsFromIdleOnly_AndNeverFiresImpact()
        {
            const float scale = 1.5f;
            var calm = KharDunCrabClipRules.EvaluateMixWithAlert(0f, -1f, -1f, -1f, scale, 0f, out bool g0);
            Assert.IsFalse(g0); Assert.AreEqual(0f, calm.Attack, 1e-5f);
            var alert = KharDunCrabClipRules.EvaluateMixWithAlert(0f, -1f, -1f, -1f, scale, 1f, out bool g1);
            Assert.IsTrue(g1, "segura a pose de guarda");
            Assert.AreEqual(KharDunCrabClipRules.CombatIdlePoseWeight, alert.Attack, 1e-4f, "pinças erguidas (quadro de antecipação)");
            Assert.AreEqual(1f, alert.Sum, 1e-4f);
            Assert.AreEqual(0f, alert.SideYawTargetDeg, 1e-4f, "encara de frente");
            var walking = KharDunCrabClipRules.EvaluateMixWithAlert(KharDunCrabClipRules.WalkFullSpeed + 1f, -1f, -1f, -1f, scale, 1f, out _);
            var walkingCalm = KharDunCrabClipRules.EvaluateMix(KharDunCrabClipRules.WalkFullSpeed + 1f, -1f, -1f, -1f, scale);
            Assert.AreEqual(walkingCalm.Walk, walking.Walk, 1e-5f, "andando a passada fica intacta (pé não patina)");
            var atk = KharDunCrabClipRules.EvaluateMixWithAlert(0f, 0.3f, -1f, -1f, scale, 1f, out bool g2);
            Assert.IsFalse(g2, "no bote a guarda some");
            Assert.AreEqual(KharDunCrabClipRules.EvaluateMix(0f, 0.3f, -1f, -1f, scale).Attack, atk.Attack, 1e-5f);
            for (float c = 0f; c < 3f; c += 0.05f)
            {
                float h = KharDunCrabClipRules.CombatIdleHoldTime(c);
                Assert.Less(h, KharDunCrabClipRules.AttackImpactSeconds - 0.1f, "guarda nunca cruza o impacto (sem dano/evento)");
                Assert.Greater(h, 0.1f);
            }
        }

        [Test]
        public void CrabAnimator_CombatAlert_BlendsInAndRearsUp()
        {
            var parent = new GameObject("Actors"); _spawned.Add(parent);
            var visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = KharDunCrabRules.CommonCrabAssetId;
            visual.transform.SetParent(parent.transform, false);
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            var crab = KharDunCrabCreatureAnimator.Attach(visual.transform);
            Assert.IsNotNull(crab);
            for (int i = 0; i < 10; i++) crab.Step(1f / 30f);
            float calmPitch = visual.transform.localEulerAngles.x;
            crab.CombatAlert = true;
            for (int i = 0; i < 15; i++) crab.Step(1f / 30f);
            Assert.AreEqual(1f, crab.CombatAlertWeight, 1e-4f, "entra em guarda em ~0,2 s");
            float alertPitch = Mathf.DeltaAngle(0f, visual.transform.localEulerAngles.x);
            Assert.Less(alertPitch, Mathf.DeltaAngle(0f, calmPitch) - 4f, "empina (pinças para cima)");
            crab.CombatAlert = false;
            for (int i = 0; i < 15; i++) crab.Step(1f / 30f);
            Assert.AreEqual(0f, crab.CombatAlertWeight, 1e-4f, "sai da guarda suave");
        }

        [Test]
        public void HumanoidCombatIdleClip_Exists()
        {
            var clip = HeroAnimationController.LoadClipByResourceName("Pro_Melee_Axe_Pack_standing idle");
            Assert.IsNotNull(clip, "guarda dos humanoides (Pro Melee Axe standing idle)");
            Assert.IsTrue(clip.isLooping || clip.length > 0.5f);
        }

        [Test]
        public void VisionProbeHeights_KeepsWaistProbeAt072_AndClampsTallMonsterEyeHeight()
        {
            Assert.AreEqual(0.72f, MonsterPerceptionRules.WaistObstacleProbeHeightMeters, 1e-5f);

            // Besouro Alfa height (3.25m): waist stays at 0.72m while eye probe is clamped to [0.85, 1.75]m
            // so tall monsters do not look straight over medium-height arena pillars.
            MonsterPerceptionRules.ComputeVisionProbeHeights(3.25f, out float alfaWaistY, out float alfaEyeY);
            Assert.AreEqual(0.72f, alfaWaistY, 1e-5f);
            Assert.AreEqual(1.75f, alfaEyeY, 1e-5f);
            Assert.Greater(alfaEyeY, alfaWaistY);

            // Standard humanoid (1.80m -> 1.44m eye) stays unclipped within [0.85, 1.75]m
            MonsterPerceptionRules.ComputeVisionProbeHeights(1.80f, out float midWaistY, out float midEyeY);
            Assert.AreEqual(0.72f, midWaistY, 1e-5f);
            Assert.AreEqual(1.44f, midEyeY, 1e-5f);

            // Short or NaN heights clamp cleanly to lower bound 0.85m while waist remains 0.72m
            MonsterPerceptionRules.ComputeVisionProbeHeights(0.50f, out float lowWaistY, out float lowEyeY);
            Assert.AreEqual(0.72f, lowWaistY, 1e-5f);
            Assert.AreEqual(0.85f, lowEyeY, 1e-5f);

            MonsterPerceptionRules.ComputeVisionProbeHeights(float.NaN, out float nanWaistY, out float nanEyeY);
            Assert.AreEqual(0.72f, nanWaistY, 1e-5f);
            Assert.AreEqual(0.85f, nanEyeY, 1e-5f);
        }

        [Test]
        public void DirectChaseVisibility_RequiresBothPerceptionAndClearBodyLineOfSight()
        {
            // Wall or waist prop occluding body must prevent phantom proximity aggro
            Assert.IsFalse(MonsterPerceptionRules.ResolveDirectChaseVisibility(inProximity: true, coneSees: true, hasBodyClearLoS: false));
            Assert.IsFalse(MonsterPerceptionRules.ResolveDirectChaseVisibility(inProximity: true, coneSees: false, hasBodyClearLoS: false));
            Assert.IsFalse(MonsterPerceptionRules.ResolveDirectChaseVisibility(inProximity: false, coneSees: true, hasBodyClearLoS: false));
            Assert.IsFalse(MonsterPerceptionRules.ResolveDirectChaseVisibility(inProximity: false, coneSees: false, hasBodyClearLoS: true));
            Assert.IsFalse(MonsterPerceptionRules.ResolveDirectChaseVisibility(inProximity: false, coneSees: false, hasBodyClearLoS: false));

            // Clear body LoS combined with proximity or sight cone allows direct chase visibility
            Assert.IsTrue(MonsterPerceptionRules.ResolveDirectChaseVisibility(inProximity: true, coneSees: true, hasBodyClearLoS: true));
            Assert.IsTrue(MonsterPerceptionRules.ResolveDirectChaseVisibility(inProximity: true, coneSees: false, hasBodyClearLoS: true));
            Assert.IsTrue(MonsterPerceptionRules.ResolveDirectChaseVisibility(inProximity: false, coneSees: true, hasBodyClearLoS: true));
        }

        [Test]
        public void ShouldLungeSafe_RejectsBlockedBodySweepInsideTrigger_AndAllowsClearCorridor()
        {
            Assert.AreEqual(0.82f, MonsterAggressionRules.LungeSafeBodyRadiusFactor, 1e-5f);

            // Inside LungeTriggerMeters (3.5m > 2.2m attackRange) with ready cooldowns:
            Assert.IsTrue(MonsterAggressionRules.ShouldLunge(3.5f, 2.2f, 0f, 0f));
            Assert.IsFalse(MonsterAggressionRules.ShouldLungeSafe(3.5f, 2.2f, 0f, 0f, hasBodyClearLunge: false));
            Assert.IsTrue(MonsterAggressionRules.ShouldLungeSafe(3.5f, 2.2f, 0f, 0f, hasBodyClearLunge: true));

            // Even in open corridor, lunge cooldown, attack cooldown slack, and distance bounds apply
            Assert.IsFalse(MonsterAggressionRules.ShouldLungeSafe(3.5f, 2.2f, 0f, 0.5f, hasBodyClearLunge: true));
            Assert.IsFalse(MonsterAggressionRules.ShouldLungeSafe(3.5f, 2.2f, MonsterAggressionRules.LungeCdSlackSeconds + 0.05f, 0f, hasBodyClearLunge: true));
            Assert.IsTrue(MonsterAggressionRules.ShouldLungeSafe(3.5f, 2.2f, MonsterAggressionRules.LungeCdSlackSeconds, 0f, hasBodyClearLunge: true));
            Assert.IsFalse(MonsterAggressionRules.ShouldLungeSafe(1.9f, 2.2f, 0f, 0f, hasBodyClearLunge: true));
            Assert.IsFalse(MonsterAggressionRules.ShouldLungeSafe(MonsterAggressionRules.LungeTriggerMeters + 0.25f, 2.2f, 0f, 0f, hasBodyClearLunge: true));
        }
    }
}
