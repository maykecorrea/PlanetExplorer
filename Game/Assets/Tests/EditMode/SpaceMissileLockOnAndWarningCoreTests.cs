using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode test suite covering:
    /// - SpaceMissileLockState (fighter-jet hold-to-lock, silent early cancel, hold persistence,
    ///   salvo TryConsumeFire + SpaceWeaponChargeBank 5-shot overload, grace loss, target switch,
    ///   NotifyTargetInvalidated, Reset);
    /// - SpaceWeaponChargeBank.CanFirePeek (zero mutation when overloaded);
    /// - SpaceIncomingLockWarningState (RemotePlayer-only RWR warning, launched missile urgency,
    ///   TTL expiry, concurrent lockers, MothershipCombatState.Tick + hull breach reset);
    /// - SpaceMissileLockEvent DTO round-trip sanity.
    /// </summary>
    public sealed class SpaceMissileLockOnAndWarningCoreTests
    {
        [Test]
        public void MissileLock_IdleToAcquiring_HoldAdvancesProgress()
        {
            var lockState = new SpaceMissileLockState();
            Assert.AreEqual(SpaceMissileLockPhase.Idle, lockState.Phase);
            Assert.IsFalse(lockState.IsAcquiring);
            Assert.IsFalse(lockState.IsLocked);
            Assert.IsFalse(lockState.HasActiveTarget);
            Assert.AreEqual(0f, lockState.Progress01, 0.0001f);

            // Out-of-cone or out-of-range candidate must not begin acquiring
            bool outOfRange = lockState.Tick(
                0.20f,
                holdActive: true,
                canMaintainOrAcquire: true,
                hasCandidate: true,
                candidateKind: SpaceMissileTargetKind.Guard,
                candidateId: "guard_far",
                candidateIndex: 0,
                candidateDistance: SpaceMissileLockState.DefaultMaxAcquireRangeMeters + 10f,
                candidateForwardDot: 0.99f,
                out bool justLockedFar,
                out bool justLostFar);
            Assert.IsFalse(outOfRange);
            Assert.AreEqual(SpaceMissileLockPhase.Idle, lockState.Phase);
            Assert.IsFalse(justLockedFar);
            Assert.IsFalse(justLostFar);

            bool outOfCone = lockState.Tick(
                0.20f,
                holdActive: true,
                canMaintainOrAcquire: true,
                hasCandidate: true,
                candidateKind: SpaceMissileTargetKind.Guard,
                candidateId: "guard_side",
                candidateIndex: 1,
                candidateDistance: 300f,
                candidateForwardDot: SpaceMissileLockState.DefaultAcquireMinCos - 0.05f,
                out _,
                out _);
            Assert.IsFalse(outOfCone);
            Assert.AreEqual(SpaceMissileLockPhase.Idle, lockState.Phase);

            // Valid forward candidate starts Acquiring and progresses with hold
            bool active1 = lockState.Tick(
                0.20f,
                holdActive: true,
                canMaintainOrAcquire: true,
                hasCandidate: true,
                candidateKind: SpaceMissileTargetKind.Guard,
                candidateId: "guard_alpha",
                candidateIndex: 2,
                candidateDistance: 320f,
                candidateForwardDot: 0.95f,
                out bool justLocked1,
                out bool justLost1);
            Assert.IsTrue(active1);
            Assert.IsTrue(lockState.IsAcquiring);
            Assert.IsFalse(lockState.IsLocked);
            Assert.IsTrue(lockState.HasActiveTarget);
            Assert.IsFalse(justLocked1);
            Assert.IsFalse(justLost1);
            Assert.AreEqual(SpaceMissileTargetKind.Guard, lockState.TargetKind);
            Assert.AreEqual("guard_alpha", lockState.TargetId);
            Assert.AreEqual(2, lockState.TargetIndex);
            float p1 = lockState.Progress01;
            Assert.Greater(p1, 0f);
            Assert.Less(p1, 1f);

            lockState.Tick(
                0.25f,
                holdActive: true,
                canMaintainOrAcquire: true,
                hasCandidate: true,
                candidateKind: SpaceMissileTargetKind.Guard,
                candidateId: "guard_alpha",
                candidateIndex: 2,
                candidateDistance: 315f,
                candidateForwardDot: 0.94f,
                out bool justLocked2,
                out bool justLost2);
            Assert.IsTrue(lockState.IsAcquiring);
            Assert.IsFalse(justLocked2);
            Assert.IsFalse(justLost2);
            Assert.Greater(lockState.Progress01, p1);
        }

        [Test]
        public void MissileLock_ReleaseBeforeFull_CancelsCleanlyToIdle()
        {
            var lockState = new SpaceMissileLockState();
            lockState.Tick(
                0.45f,
                holdActive: true,
                canMaintainOrAcquire: true,
                hasCandidate: true,
                candidateKind: SpaceMissileTargetKind.SpaceMonster,
                candidateId: "leviathan_1",
                candidateIndex: 0,
                candidateDistance: 410f,
                candidateForwardDot: 0.90f,
                out _,
                out _);
            Assert.IsTrue(lockState.IsAcquiring);
            Assert.Greater(lockState.Progress01, 0.40f);

            bool stillActive = lockState.Tick(
                0.05f,
                holdActive: false,
                canMaintainOrAcquire: true,
                hasCandidate: true,
                candidateKind: SpaceMissileTargetKind.SpaceMonster,
                candidateId: "leviathan_1",
                candidateIndex: 0,
                candidateDistance: 410f,
                candidateForwardDot: 0.90f,
                out bool justLocked,
                out bool justLost);

            Assert.IsFalse(stillActive);
            Assert.AreEqual(SpaceMissileLockPhase.Idle, lockState.Phase);
            Assert.IsFalse(lockState.IsAcquiring);
            Assert.IsFalse(lockState.IsLocked);
            Assert.IsFalse(lockState.HasActiveTarget);
            Assert.AreEqual(0f, lockState.Progress01, 0.0001f);
            Assert.IsFalse(justLocked);
            Assert.IsFalse(justLost);
        }

        [Test]
        public void MissileLock_FullHoldTransitionsToLocked_AndReleaseKeepsTargetLocked()
        {
            var lockState = new SpaceMissileLockState();
            Assert.AreEqual(0.95f, SpaceMissileLockState.DefaultAcquireDurationSec, 0.001f);

            bool lockedTriggered = false;
            for (int i = 0; i < 10; i++)
            {
                lockState.Tick(
                    0.10f,
                    holdActive: true,
                    canMaintainOrAcquire: true,
                    hasCandidate: true,
                    candidateKind: SpaceMissileTargetKind.FleetHostile,
                    candidateId: "dread_07",
                    candidateIndex: 3,
                    candidateDistance: 500f,
                    candidateForwardDot: 0.88f,
                    out bool justLocked,
                    out bool loopJustLost);
                Assert.IsFalse(loopJustLost);
                if (justLocked)
                {
                    lockedTriggered = true;
                    break;
                }
            }

            Assert.IsTrue(lockedTriggered, "Holding for >= 0.95s must trigger justLocked.");
            Assert.AreEqual(SpaceMissileLockPhase.Locked, lockState.Phase);
            Assert.IsTrue(lockState.IsLocked);
            Assert.AreEqual(1f, lockState.Progress01, 0.0001f);
            Assert.AreEqual(1f, lockState.HoldRemaining01, 0.0001f);

            // Releasing hold while Locked must keep the target locked and count down HoldTimeRemaining
            bool stillActive = lockState.Tick(
                1.5f,
                holdActive: false,
                canMaintainOrAcquire: true,
                hasCandidate: true,
                candidateKind: SpaceMissileTargetKind.FleetHostile,
                candidateId: "dread_07",
                candidateIndex: 3,
                candidateDistance: 520f,
                candidateForwardDot: 0.60f,
                out bool justLockedAgain,
                out bool justLost);

            Assert.IsTrue(stillActive);
            Assert.IsTrue(lockState.IsLocked);
            Assert.IsFalse(justLockedAgain);
            Assert.IsFalse(justLost);
            Assert.Greater(lockState.HoldRemaining01, 0f);
            Assert.Less(lockState.HoldRemaining01, 1f);
            Assert.AreEqual(
                SpaceMissileLockState.DefaultLockHoldDurationSec - 1.5f,
                lockState.HoldTimeRemaining,
                0.01f);
        }

        [Test]
        public void MissileLock_TryConsumeFire_RequiresLocked_RefreshesHold_AndIntegratesWithChargeBankSalvo()
        {
            var lockState = new SpaceMissileLockState();
            var baseStats = MothershipLoadoutSystem.ComputeStats(null);
            var chargeBank = new SpaceWeaponChargeBank();
            chargeBank.RefillAll();

            // Idle: TryConsumeFire must fail
            Assert.IsFalse(lockState.TryConsumeFire(out _, out _, out _));

            // Acquiring: TryConsumeFire must fail
            lockState.Tick(
                0.40f,
                holdActive: true,
                canMaintainOrAcquire: true,
                hasCandidate: true,
                candidateKind: SpaceMissileTargetKind.RemotePlayer,
                candidateId: "pilot_vega",
                candidateIndex: 5,
                candidateDistance: 350f,
                candidateForwardDot: 0.92f,
                out _,
                out _);
            Assert.IsTrue(lockState.IsAcquiring);
            Assert.IsFalse(lockState.TryConsumeFire(out _, out _, out _));

            // Complete lock
            lockState.Tick(
                0.60f,
                holdActive: true,
                canMaintainOrAcquire: true,
                hasCandidate: true,
                candidateKind: SpaceMissileTargetKind.RemotePlayer,
                candidateId: "pilot_vega",
                candidateIndex: 5,
                candidateDistance: 350f,
                candidateForwardDot: 0.92f,
                out bool justLocked,
                out _);
            Assert.IsTrue(justLocked);
            Assert.IsTrue(lockState.IsLocked);

            // Let hold decay partway so we can verify TryConsumeFire refreshes hold duration
            lockState.Tick(
                2.50f,
                holdActive: false,
                canMaintainOrAcquire: true,
                hasCandidate: true,
                candidateKind: SpaceMissileTargetKind.RemotePlayer,
                candidateId: "pilot_vega",
                candidateIndex: 5,
                candidateDistance: 360f,
                candidateForwardDot: 0.85f,
                out _,
                out _);
            Assert.Less(lockState.HoldRemaining01, 0.75f);

            // Fire 5-shot homing salvo (20% each; 5th shot triggers thermal overload)
            bool hitOverloadOnFifth = false;
            for (int shot = 1; shot <= 5; shot++)
            {
                Assert.IsTrue(chargeBank.CanFirePeek(MothershipSkillId.MissileSalvo, out _, out _));
                Assert.IsTrue(lockState.TryConsumeFire(
                    out SpaceMissileTargetKind targetKind,
                    out string targetId,
                    out int targetIndex));
                Assert.AreEqual(SpaceMissileTargetKind.RemotePlayer, targetKind);
                Assert.AreEqual("pilot_vega", targetId);
                Assert.AreEqual(5, targetIndex);
                Assert.AreEqual(1f, lockState.HoldRemaining01, 0.0001f);

                Assert.IsTrue(chargeBank.TryConsumeShot(
                    MothershipSkillId.MissileSalvo,
                    out bool triggeredOverload,
                    out _));
                Assert.AreEqual(100f - shot * 20f, chargeBank.Missiles.ChargePercent, 0.05f);

                if (shot < 5)
                {
                    Assert.IsFalse(triggeredOverload);
                    chargeBank.Tick(
                        SpaceWeaponChargeBank.MissileFireCadenceSeconds + 0.02f,
                        baseStats,
                        regenAiPulseActive: false,
                        isHullBreached: false);
                }
                else
                {
                    hitOverloadOnFifth = triggeredOverload;
                }
            }

            Assert.IsTrue(hitOverloadOnFifth);
            Assert.IsTrue(chargeBank.Missiles.IsOverloaded);
            Assert.IsFalse(chargeBank.CanFirePeek(MothershipSkillId.MissileSalvo, out string peekReason, out bool cadenceOnly));
            Assert.IsFalse(cadenceOnly);
            Assert.IsFalse(string.IsNullOrEmpty(peekReason));
        }

        private static bool AcquireFullLock(
            SpaceMissileLockState state,
            SpaceMissileTargetKind kind,
            string id,
            int index,
            float distance,
            float forwardDot)
        {
            for (int i = 0; i < 12; i++)
            {
                state.Tick(
                    0.10f,
                    holdActive: true,
                    canMaintainOrAcquire: true,
                    hasCandidate: true,
                    candidateKind: kind,
                    candidateId: id,
                    candidateIndex: index,
                    candidateDistance: distance,
                    candidateForwardDot: forwardDot,
                    out bool justLocked,
                    out _);
                if (justLocked)
                    return true;
            }
            return state.IsLocked;
        }

        [Test]
        public void MissileLock_OutsideMaintainRangeOrCone_ExpiresAfterLossGrace()
        {
            // Case 1: outside DefaultMaxMaintainRangeMeters
            var rangeState = new SpaceMissileLockState();
            Assert.IsTrue(AcquireFullLock(rangeState, SpaceMissileTargetKind.Guard, "g_range", 0, 400f, 0.95f));

            // Brief loss inside DefaultLossGraceSec (0.35s) keeps lock alive
            rangeState.Tick(
                0.20f,
                holdActive: false,
                canMaintainOrAcquire: true,
                hasCandidate: true,
                candidateKind: SpaceMissileTargetKind.Guard,
                candidateId: "g_range",
                candidateIndex: 0,
                candidateDistance: SpaceMissileLockState.DefaultMaxMaintainRangeMeters + 25f,
                candidateForwardDot: 0.95f,
                out _,
                out bool earlyLostRange);
            Assert.IsTrue(rangeState.IsLocked);
            Assert.IsFalse(earlyLostRange);

            // Exceeding DefaultLossGraceSec clears lock with justLost = true
            rangeState.Tick(
                0.20f,
                holdActive: false,
                canMaintainOrAcquire: true,
                hasCandidate: true,
                candidateKind: SpaceMissileTargetKind.Guard,
                candidateId: "g_range",
                candidateIndex: 0,
                candidateDistance: SpaceMissileLockState.DefaultMaxMaintainRangeMeters + 25f,
                candidateForwardDot: 0.95f,
                out _,
                out bool finalLostRange);
            Assert.IsFalse(rangeState.IsLocked);
            Assert.AreEqual(SpaceMissileLockPhase.Idle, rangeState.Phase);
            Assert.IsTrue(finalLostRange);

            // Case 2: outside DefaultMaintainMinCos
            var coneState = new SpaceMissileLockState();
            Assert.IsTrue(AcquireFullLock(coneState, SpaceMissileTargetKind.Guard, "g_cone", 1, 400f, 0.95f));

            coneState.Tick(
                0.20f,
                holdActive: false,
                canMaintainOrAcquire: true,
                hasCandidate: true,
                candidateKind: SpaceMissileTargetKind.Guard,
                candidateId: "g_cone",
                candidateIndex: 1,
                candidateDistance: 400f,
                candidateForwardDot: SpaceMissileLockState.DefaultMaintainMinCos - 0.10f,
                out _,
                out bool earlyLostCone);
            Assert.IsTrue(coneState.IsLocked);
            Assert.IsFalse(earlyLostCone);

            coneState.Tick(
                0.20f,
                holdActive: false,
                canMaintainOrAcquire: true,
                hasCandidate: true,
                candidateKind: SpaceMissileTargetKind.Guard,
                candidateId: "g_cone",
                candidateIndex: 1,
                candidateDistance: 400f,
                candidateForwardDot: SpaceMissileLockState.DefaultMaintainMinCos - 0.10f,
                out _,
                out bool finalLostCone);
            Assert.IsFalse(coneState.IsLocked);
            Assert.AreEqual(SpaceMissileLockPhase.Idle, coneState.Phase);
            Assert.IsTrue(finalLostCone);
        }

        [Test]
        public void MissileLock_NotifyTargetInvalidated_AndReset_ClearLockCleanly()
        {
            var lockState = new SpaceMissileLockState();
            Assert.IsTrue(AcquireFullLock(lockState, SpaceMissileTargetKind.FleetHostile, "cruiser_9", 4, 300f, 0.92f));

            // Non-matching target must leave lock intact
            Assert.IsFalse(lockState.NotifyTargetInvalidated(SpaceMissileTargetKind.Guard, "cruiser_9", 4));
            Assert.IsFalse(lockState.NotifyTargetInvalidated(SpaceMissileTargetKind.FleetHostile, "other", 4));
            Assert.IsFalse(lockState.NotifyTargetInvalidated(SpaceMissileTargetKind.FleetHostile, "cruiser_9", 9));
            Assert.IsTrue(lockState.IsLocked);

            // Matching target invalidation clears lock cleanly
            Assert.IsTrue(lockState.NotifyTargetInvalidated(SpaceMissileTargetKind.FleetHostile, "cruiser_9", 4));
            Assert.AreEqual(SpaceMissileLockPhase.Idle, lockState.Phase);
            Assert.IsFalse(lockState.HasActiveTarget);
            Assert.AreEqual(0f, lockState.Progress01, 0.0001f);
            Assert.AreEqual(0f, lockState.HoldRemaining01, 0.0001f);

            // Reset clears active acquiring lock
            lockState.Tick(
                0.50f,
                holdActive: true,
                canMaintainOrAcquire: true,
                hasCandidate: true,
                candidateKind: SpaceMissileTargetKind.Guard,
                candidateId: "guard_reset",
                candidateIndex: 0,
                candidateDistance: 250f,
                candidateForwardDot: 0.98f,
                out _,
                out _);
            Assert.IsTrue(lockState.IsAcquiring);
            lockState.Reset();
            Assert.AreEqual(SpaceMissileLockPhase.Idle, lockState.Phase);
            Assert.AreEqual(SpaceMissileTargetKind.None, lockState.TargetKind);
            Assert.IsFalse(lockState.HasActiveTarget);
            Assert.AreEqual(0f, lockState.Progress01, 0.0001f);
            Assert.AreEqual(0f, lockState.HoldRemaining01, 0.0001f);
        }

        [Test]
        public void MissileLock_SwitchingCandidateWhileAcquiring_PreservesFrameDtProgress()
        {
            var lockState = new SpaceMissileLockState();
            lockState.Tick(
                0.55f,
                holdActive: true,
                canMaintainOrAcquire: true,
                hasCandidate: true,
                candidateKind: SpaceMissileTargetKind.Guard,
                candidateId: "guard_a",
                candidateIndex: 0,
                candidateDistance: 300f,
                candidateForwardDot: 0.95f,
                out _,
                out _);
            Assert.IsTrue(lockState.IsAcquiring);
            Assert.Greater(lockState.Progress01, 0.50f);

            // Switch to a different valid forward target while still holding
            lockState.Tick(
                0.15f,
                holdActive: true,
                canMaintainOrAcquire: true,
                hasCandidate: true,
                candidateKind: SpaceMissileTargetKind.SpaceMonster,
                candidateId: "monster_b",
                candidateIndex: 2,
                candidateDistance: 340f,
                candidateForwardDot: 0.90f,
                out bool justLocked,
                out bool justLost);

            Assert.IsTrue(lockState.IsAcquiring);
            Assert.IsFalse(justLocked);
            Assert.IsFalse(justLost);
            Assert.AreEqual(SpaceMissileTargetKind.SpaceMonster, lockState.TargetKind);
            Assert.AreEqual("monster_b", lockState.TargetId);
            Assert.AreEqual(2, lockState.TargetIndex);
            Assert.AreEqual(0.15f / 0.95f, lockState.Progress01, 0.0001f);
        }

        [Test]
        public void MissileLock_ShouldAllowMissileLockAcquisition_RespectsOverloadAndAmmo()
        {
            Assert.IsTrue(SpaceMissileLockState.ShouldAllowMissileLockAcquisition(isOverloaded: false, readyShots: 1));
            Assert.IsTrue(SpaceMissileLockState.ShouldAllowMissileLockAcquisition(isOverloaded: false, readyShots: 5));
            Assert.IsFalse(SpaceMissileLockState.ShouldAllowMissileLockAcquisition(isOverloaded: true, readyShots: 5));
            Assert.IsFalse(SpaceMissileLockState.ShouldAllowMissileLockAcquisition(isOverloaded: true, readyShots: 0));
            Assert.IsFalse(SpaceMissileLockState.ShouldAllowMissileLockAcquisition(isOverloaded: false, readyShots: 0));
            Assert.IsFalse(SpaceMissileLockState.ShouldAllowMissileLockAcquisition(isOverloaded: false, readyShots: -1));
        }

        [Test]
        public void WeaponChargeBank_CanFirePeek_OverloadedMissiles_ReturnsFalseWithoutMutatingTimersOrLastWeapon()
        {
            var baseStats = MothershipLoadoutSystem.ComputeStats(null);
            var bank = new SpaceWeaponChargeBank();
            bank.RefillAll();

            // Drive Missiles to overload (5 shots * 20% = 100%)
            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(bank.TryConsumeShot(MothershipSkillId.MissileSalvo, out _, out _));
                if (i < 4)
                    bank.Tick(SpaceWeaponChargeBank.MissileFireCadenceSeconds + 0.02f, baseStats, false, false);
            }
            Assert.IsTrue(bank.Missiles.IsOverloaded);

            // Drive Laser to overload afterward so LastOverloadedWeapon == LaserTwin
            bool laserHitOverload = false;
            for (int i = 0; i < 120 && !laserHitOverload; i++)
            {
                bank.ConsumeContinuousLaser(0.10f, baseStats, out laserHitOverload, out _);
                if (!laserHitOverload)
                    bank.Tick(0.10f, baseStats, false, false);
            }
            Assert.IsTrue(laserHitOverload);
            Assert.IsTrue(bank.Laser.IsOverloaded);
            Assert.AreEqual(MothershipSkillId.LaserTwin, bank.LastOverloadedWeapon);

            // Tick alert timer down so we can detect any unwanted boost to 2.2s
            bank.Tick(3.50f, baseStats, false, false);
            Assert.IsTrue(bank.Missiles.IsOverloaded);
            float timerBefore = bank.OverloadAlertTimer;
            MothershipSkillId lastWeaponBefore = bank.LastOverloadedWeapon;
            string lastMessageBefore = bank.LastOverloadMessage;
            Assert.Less(timerBefore, 1.0f);

            // Frame-polled CanFirePeek on overloaded Missiles must NOT mutate alert state
            bool canFire = bank.CanFirePeek(MothershipSkillId.MissileSalvo, out string failReason, out bool blockedByCadenceOnly);
            Assert.IsFalse(canFire);
            Assert.IsFalse(blockedByCadenceOnly);
            Assert.IsFalse(string.IsNullOrEmpty(failReason));
            Assert.AreEqual(timerBefore, bank.OverloadAlertTimer, 0.0001f);
            Assert.AreEqual(lastWeaponBefore, bank.LastOverloadedWeapon);
            Assert.AreEqual(lastMessageBefore, bank.LastOverloadMessage);

            // Contrast: normal CanFire DOES mutate LastOverloadedWeapon and boosts OverloadAlertTimer
            Assert.IsFalse(bank.CanFire(MothershipSkillId.MissileSalvo, out _, out _));
            Assert.AreEqual(MothershipSkillId.MissileSalvo, bank.LastOverloadedWeapon);
            Assert.GreaterOrEqual(bank.OverloadAlertTimer, 2.19f);
        }

        [Test]
        public void IncomingLockWarning_RemotePlayerOnly_LaunchedUrgency_TtlExpiry_AndConcurrentLockers()
        {
            var warning = new SpaceIncomingLockWarningState();
            Assert.IsFalse(warning.HasAnyLock);
            Assert.IsFalse(warning.HasRemotePlayerLock);
            Assert.IsFalse(warning.HasLaunchedMissile);
            Assert.AreEqual(0, warning.ActiveLockCount);
            Assert.AreEqual(0f, warning.MaxUrgency01, 0.0001f);

            // AiEnemy and SpaceMonster locks must NOT trigger HasRemotePlayerLock
            warning.NotifyLock("ai_guard_1", SpaceIncomingLockSourceKind.AiEnemy, missileLaunched: false, ttlSeconds: 3.0f);
            warning.NotifyLock("monster_1", SpaceIncomingLockSourceKind.SpaceMonster, missileLaunched: true, ttlSeconds: 3.0f);
            Assert.IsTrue(warning.HasAnyLock);
            Assert.AreEqual(2, warning.ActiveLockCount);
            Assert.IsFalse(warning.HasRemotePlayerLock);
            Assert.IsFalse(warning.HasLaunchedMissile);
            Assert.AreEqual(0f, warning.MaxUrgency01, 0.0001f);

            // RemotePlayer acquiring/locked sets HasRemotePlayerLock and urgency > 0
            warning.NotifyLock("pilot_red", SpaceIncomingLockSourceKind.RemotePlayer, missileLaunched: false, ttlSeconds: 2.0f);
            Assert.IsTrue(warning.HasRemotePlayerLock);
            Assert.IsTrue(warning.HasAnyLock);
            Assert.IsFalse(warning.HasLaunchedMissile);
            Assert.Greater(warning.MaxUrgency01, 0f);
            Assert.Less(warning.MaxUrgency01, 1f);
            Assert.AreEqual("pilot_red", warning.PrimaryAttackerId);

            // Second concurrent remote player with launched missile sets HasLaunchedMissile and MaxUrgency01 == 1f
            warning.NotifyLock("pilot_ace", SpaceIncomingLockSourceKind.RemotePlayer, missileLaunched: true, ttlSeconds: 2.5f);
            Assert.AreEqual(4, warning.ActiveLockCount);
            Assert.IsTrue(warning.HasLaunchedMissile);
            Assert.AreEqual(1f, warning.MaxUrgency01, 0.0001f);
            Assert.AreEqual("pilot_ace", warning.PrimaryAttackerId);

            // Clearing one remote player keeps the other active
            warning.ClearLock("pilot_ace");
            Assert.AreEqual(3, warning.ActiveLockCount);
            Assert.IsTrue(warning.HasRemotePlayerLock);
            Assert.IsFalse(warning.HasLaunchedMissile);
            Assert.Greater(warning.MaxUrgency01, 0f);
            Assert.Less(warning.MaxUrgency01, 1f);
            Assert.AreEqual("pilot_red", warning.PrimaryAttackerId);

            // TTL expiry auto-clears disconnected remote player lock
            warning.Tick(2.10f);
            Assert.IsFalse(warning.HasRemotePlayerLock);
            Assert.IsFalse(warning.HasLaunchedMissile);
            Assert.AreEqual(0f, warning.MaxUrgency01, 0.0001f);
            Assert.AreEqual(2, warning.ActiveLockCount); // AI & monster still have 0.9s remaining

            warning.Tick(1.00f);
            Assert.IsFalse(warning.HasAnyLock);
            Assert.AreEqual(0, warning.ActiveLockCount);
        }

        [Test]
        public void MothershipCombatState_TicksIncomingMissileWarning_AndResetsBothOnHullBreach()
        {
            var stats = MothershipLoadoutSystem.ComputeStats(null);
            var combat = new MothershipCombatState();
            combat.SyncCaps(stats, refillAll: true);

            // Acquire a player missile lock and receive a remote player lock warning
            Assert.IsTrue(AcquireFullLock(combat.MissileLock, SpaceMissileTargetKind.Guard, "guard_combat", 0, 300f, 0.95f));

            combat.IncomingMissileWarning.NotifyLock("pilot_rival", SpaceIncomingLockSourceKind.RemotePlayer, missileLaunched: false, ttlSeconds: 1.5f);
            Assert.IsTrue(combat.IncomingMissileWarning.HasRemotePlayerLock);
            float initialUrgency = combat.IncomingMissileWarning.MaxUrgency01;

            // Tick advances IncomingMissileWarning TTL
            combat.Tick(0.80f, stats);
            Assert.IsTrue(combat.IncomingMissileWarning.HasRemotePlayerLock);
            Assert.Less(combat.IncomingMissileWarning.MaxUrgency01, initialUrgency);

            combat.Tick(0.80f, stats);
            Assert.IsFalse(combat.IncomingMissileWarning.HasRemotePlayerLock);

            // Re-add warning, then breach hull -> Tick resets both MissileLock and IncomingMissileWarning
            combat.IncomingMissileWarning.NotifyLock("pilot_rival", SpaceIncomingLockSourceKind.RemotePlayer, missileLaunched: true, ttlSeconds: 4.0f);
            Assert.IsTrue(combat.MissileLock.IsLocked);
            Assert.IsTrue(combat.IncomingMissileWarning.HasRemotePlayerLock);

            combat.HullBreachTimer = 3.0f;
            Assert.IsTrue(combat.IsHullBreached);
            combat.Tick(0.10f, stats);

            Assert.AreEqual(SpaceMissileLockPhase.Idle, combat.MissileLock.Phase);
            Assert.IsFalse(combat.MissileLock.HasActiveTarget);
            Assert.IsFalse(combat.IncomingMissileWarning.HasAnyLock);
            Assert.IsFalse(combat.IncomingMissileWarning.HasRemotePlayerLock);
            Assert.AreEqual(0, combat.IncomingMissileWarning.ActiveLockCount);
        }

        [Test]
        public void SpaceMissileLockEvent_DtoFieldRoundTripSanity()
        {
            var pos = new CosmicVec3(120.5f, -45.25f, 880.0f);
            var heading = new CosmicVec3(0f, 0f, 2f); // non-unit input normalized by Create

            SpaceMissileLockEvent created = SpaceMissileLockEvent.Create(
                attackerShipId: "ship_attacker_01",
                targetShipId: "ship_target_02",
                phase: SpaceMissileLockEventPhase.Launched,
                sourceKind: SpaceIncomingLockSourceKind.RemotePlayer,
                attackerWorldPos: pos,
                headingDir: heading,
                missileId: "msl_99",
                lockDurationSec: 0.95f);

            Assert.AreEqual("ship_attacker_01", created.AttackerShipId);
            Assert.AreEqual("ship_target_02", created.TargetShipId);
            Assert.AreEqual("msl_99", created.MissileId);
            Assert.AreEqual(SpaceMissileLockEventPhase.Launched, created.Phase);
            Assert.AreEqual(SpaceIncomingLockSourceKind.RemotePlayer, created.SourceKind);
            Assert.AreEqual(120.5f, created.AttackerWorldPos.X, 0.001f);
            Assert.AreEqual(-45.25f, created.AttackerWorldPos.Y, 0.001f);
            Assert.AreEqual(880.0f, created.AttackerWorldPos.Z, 0.001f);
            Assert.AreEqual(0f, created.HeadingDir.X, 0.001f);
            Assert.AreEqual(0f, created.HeadingDir.Y, 0.001f);
            Assert.AreEqual(1f, created.HeadingDir.Z, 0.001f);
            Assert.AreEqual(0.95f, created.LockDurationSec, 0.001f);
            Assert.Greater(created.TimestampMs, 0L);

            var manual = new SpaceMissileLockEvent
            {
                AttackerShipId = "ship_a",
                TargetShipId = "ship_b",
                MissileId = "m_1",
                Phase = SpaceMissileLockEventPhase.Acquiring,
                SourceKind = SpaceIncomingLockSourceKind.AiEnemy,
                AttackerWorldPos = new CosmicVec3(1f, 2f, 3f),
                HeadingDir = CosmicVec3.Forward,
                LockDurationSec = 0.75f,
                TimestampMs = 1700000000000L
            };
            Assert.AreEqual(SpaceMissileLockEventPhase.Acquiring, manual.Phase);
            Assert.AreEqual(SpaceIncomingLockSourceKind.AiEnemy, manual.SourceKind);
            Assert.AreEqual(1700000000000L, manual.TimestampMs);
            Assert.AreNotEqual(SpaceMissileLockEventPhase.Locked, SpaceMissileLockEventPhase.Cleared);
        }
    }
}
