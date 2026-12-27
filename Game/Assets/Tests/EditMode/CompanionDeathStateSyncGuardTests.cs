using System;
using System.IO;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Trava permanente para garantir que Valerius Korr e qualquer outro aliado/companheiro
    /// jamais fiquem em estado CAÍDO (IsDowned / CurrentHp &lt;= 0) de pé em idle no 3D:
    /// cobre dano de skills customizadas de monstros, carregamento/reativação da Reserva,
    /// travas IsDead no HeroAnimationController, sincronização contínua e revives/respawns.
    /// </summary>
    public sealed class CompanionDeathStateSyncGuardTests
    {
        private static string FindRepoRoot()
        {
            string[] seeds = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            foreach (string seed in seeds)
            {
                if (string.IsNullOrWhiteSpace(seed)) continue;
                var dir = new DirectoryInfo(seed);
                while (dir != null)
                {
                    if (File.Exists(Path.Combine(dir.FullName, "Game", "ProjectSettings", "ProjectVersion.txt")))
                        return dir.FullName;
                    dir = dir.Parent;
                }
            }

            Assert.Fail("Não foi possível localizar a raiz do repositório.");
            return null;
        }

        private static string Read(string relPath)
            => File.ReadAllText(Path.Combine(FindRepoRoot(), relPath));

        [Test]
        public void MonsterSkills_RouteDamageThroughApplyDamageToParty_NeverDirectIsDowned()
        {
            string src = Read("Game/Assets/Scripts/Presentation/KharDunWorldCombatController.MonsterSkills.cs");
            int start = src.IndexOf("private void ResolveCustomMonsterSkillImpact", StringComparison.Ordinal);
            Assert.Greater(start, -1, "ResolveCustomMonsterSkillImpact não encontrado.");
            string method = src.Substring(start);

            StringAssert.DoesNotContain(".IsDowned = true", method,
                "ResolveCustomMonsterSkillImpact não deve mutar IsDowned diretamente (isso ignora TriggerDeath, DownedRoundsRemaining e troca de líder).");
            StringAssert.Contains("ApplyDamageToParty(heroAtImpact, isPartner: false", method);
            StringAssert.Contains("ApplyDamageToParty(partner, isPartner: true", method);
        }

        [Test]
        public void KharDunWorldCombat_SetsDownedRoundsAndGuardsDownedDamageAndHeal()
        {
            string src = Read("Game/Assets/Scripts/Presentation/KharDunWorldCombatController.cs");
            StringAssert.Contains("if (unit == null || dmg <= 0 || unit.IsDowned || unit.CurrentHp <= 0) return;", src);
            StringAssert.Contains("unit.DownedRoundsRemaining = 3;", src);
            StringAssert.Contains("if (u == null || u.IsDowned || u.CurrentHp <= 0) return;", src);
        }

        [Test]
        public void HeroAnimationController_GuardsDeadStateAndSupportsInstantDeadPose()
        {
            string src = Read("Game/Assets/Scripts/Presentation/HeroAnimationController.cs");
            StringAssert.Contains("public void TriggerDeathInstant()", src);
            StringAssert.Contains("private AnimationClip EnsureDyingClipLoaded()", src);
            StringAssert.Contains("if (_graphInitialized && !IsDead)", src);

            AssertMethodStartsWithDeadGuard(src, "public bool PlayPersonalityIdle(", "if (IsDead) return false;");
            AssertMethodStartsWithDeadGuard(src, "public void TriggerActionAnimation(", "if (IsDead) return;");
            AssertMethodStartsWithDeadGuard(src, "public void TriggerActionById(", "if (IsDead) return;");
        }

        [Test]
        public void KharDunAndVaelMora_SyncCompanionDeathStateOnSpawnReactivationAndLoop()
        {
            string kd = Read("Game/Assets/Scripts/Presentation/KharDunSceneRuntimeController.cs");
            StringAssert.Contains("public void SyncCompanionBodyLifeStates(", kd);
            StringAssert.Contains("SyncCompanionBodyLifeStates(instantToDead: false);", kd);

            int syncStart = kd.IndexOf("public void SyncCompanionActorsWithActiveSquad()", StringComparison.Ordinal);
            Assert.Greater(syncStart, -1);
            int syncEnd = kd.IndexOf("private void RememberPartyBodyActors()", syncStart, StringComparison.Ordinal);
            Assert.Greater(syncEnd, syncStart);
            string syncMethod = kd.Substring(syncStart, syncEnd - syncStart);
            StringAssert.DoesNotContain("ResetAlive(true)", syncMethod,
                "SyncCompanionActorsWithActiveSquad nunca deve chamar ResetAlive(true) incondicionalmente.");
            StringAssert.Contains("SyncBodyLifeState(_partnerAnim,", syncMethod);
            StringAssert.Contains("SyncBodyLifeState(_extraAllyAnim,", syncMethod);

            string vm = Read("Game/Assets/Scripts/Presentation/VaelMora/VaelMoraSceneRuntimeController.cs");
            StringAssert.Contains("SyncVaelMoraAllyLifeState(_valAnim, ValeriusUnit, instantToDead: true);", vm);
            StringAssert.Contains("SyncVaelMoraAllyLifeState(_aurAnim, AureliaUnit, instantToDead: true);", vm);
            StringAssert.Contains("if (c == null || (anim != null && anim.IsDead)) return;", vm);
            StringAssert.Contains("bool rewound = Session.TryRewindToLastCheckpoint(out _);", vm);

            string vmCombat = Read("Game/Assets/Scripts/Presentation/VaelMora/VaelMoraSceneRuntimeController.Combat.cs");
            StringAssert.Contains("if (u.IsDowned || u.CurrentHp <= 0) { u.Statuses.Clear(); return; }", vmCombat);
            StringAssert.Contains("MapStatusRules.TickParty(u.Statuses, dt, u.MaxHp)", vmCombat);
        }

        private static void AssertMethodStartsWithDeadGuard(string src, string signature, string guard)
        {
            int idx = src.IndexOf(signature, StringComparison.Ordinal);
            Assert.Greater(idx, -1, $"Assinatura não encontrada: {signature}");
            int len = Math.Min(240, src.Length - idx);
            string head = src.Substring(idx, len);
            StringAssert.Contains(guard, head, $"{signature} precisa abortar imediatamente quando IsDead == true.");
        }
    }
}
