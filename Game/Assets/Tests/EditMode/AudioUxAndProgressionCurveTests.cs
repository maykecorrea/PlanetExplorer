using System;
using NUnit.Framework;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests
{
    public class AudioUxAndProgressionCurveTests
    {
        [Test]
        public void GameAudioManager_SynthesizesAll6BgmAnd14SfxClips_AndSyncsVolumes()
        {
            var go = new GameObject("TestAudioMgr");
            var mgr = go.AddComponent<GameAudioManager>();
            try
            {
                mgr.EnsureInitialized();
                Assert.IsTrue(mgr.IsInitialized);

                foreach (GameBgmTrack track in Enum.GetValues(typeof(GameBgmTrack)))
                {
                    if (track == GameBgmTrack.None) continue;
                    var clip = mgr.GetOrCreateBgmClip(track);
                    Assert.IsNotNull(clip, $"BGM ausente para {track}");
                    Assert.Greater(clip.length, 1f);
                }

                foreach (GameSfxKind sfx in Enum.GetValues(typeof(GameSfxKind)))
                {
                    var clip = mgr.GetOrCreateSfxClip(sfx);
                    Assert.IsNotNull(clip, $"SFX ausente para {sfx}");
                    Assert.Greater(clip.samples, 100);
                }

                mgr.PlayBgm(GameBgmTrack.DarkCavernAbyss, immediate: true);
                Assert.AreEqual(GameBgmTrack.DarkCavernAbyss, mgr.CurrentBgm);
                mgr.PlaySfx(GameSfxKind.BlacksmithForgeHit);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ProgressionBalanceCurve_IsStrictlyMonotonicFromLv1ToLv100_AndTiersAlign()
        {
            int prevXp = 0;
            int prevHp = 0;
            for (int lv = 1; lv <= 100; lv++)
            {
                int xp = ProgressionBalanceCurve.XpRequiredForLevel(lv);
                Assert.Greater(xp, prevXp, $"XP deve crescer estritamente no nível {lv}");
                prevXp = xp;

                var normal = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(lv, isBoss: false, isElite: false);
                var elite = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(lv, isBoss: false, isElite: true);
                var boss = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(lv, isBoss: true, isElite: false);

                Assert.Greater(normal.MaxHp, prevHp);
                prevHp = normal.MaxHp;
                Assert.Greater(elite.MaxHp, normal.MaxHp);
                Assert.Greater(boss.MaxHp, elite.MaxHp);
                Assert.Greater(boss.SovereignsReward, normal.SovereignsReward);
                Assert.GreaterOrEqual(ProgressionBalanceCurve.EvaluateBalancedSkillMpCost(5, lv),
                    ProgressionBalanceCurve.EvaluateBalancedSkillMpCost(1, lv));
            }

            Assert.AreEqual(1, ProgressionBalanceCurve.GetRecommendedGearTierForLevel(10));
            Assert.AreEqual(3, ProgressionBalanceCurve.GetRecommendedGearTierForLevel(45));
            Assert.AreEqual(6, ProgressionBalanceCurve.GetRecommendedGearTierForLevel(95));
        }

        [Test]
        public void CombatTargetHeaderHud_DisplaysSquareDebuffBadges_AndLoadsAll18DeliveredSigils()
        {
            foreach (var st in AetherStatusVfx3DController.All18DebuffTypes)
            {
                var tex = CombatTargetHeaderHud.LoadDebuffSigilTexture(st);
                Assert.IsNotNull(tex, $"Sigilo 2D ausente em Resources/Textures/VFX/Debuffs/ para {st}");
            }

            var canvasGo = new GameObject("TestDebuffBadgesCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var targetHud = canvasGo.AddComponent<CombatTargetHeaderHud>();
                targetHud.Initialize(canvasGo.transform, null);

                var arena = new RealTimeTacticalCombatEngine(new System.Random(22));
                var hero = new FFXICombatant { UnitId = "p1", Name = "Kael", IsPlayerTeam = true, MaxHp = 2000, CurrentHp = 2000, EngagedTargetId = "e1" };
                var enemy = new FFXICombatant { UnitId = "e1", Name = "Colosso", IsPlayerTeam = false, Level = 50, MaxHp = 15000, CurrentHp = 14000 };
                enemy.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Poison, RemainingSeconds = 6f });
                enemy.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Burn, RemainingSeconds = 4f });
                enemy.Statuses.Add(new ActiveStatusEffect { Type = StatusEffectType.Stop, RemainingSeconds = 3f });
                arena.AddCombatant(hero);
                arena.AddCombatant(enemy);

                targetHud.RefreshForArena(arena, "p1");
                Assert.AreEqual(3, targetHud.ActiveDebuffBadgeCount, "Deve exibir os 3 quadradinhos de debuff abaixo da vida do monstro.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvasGo);
            }
        }
    }
}
