using System;
using PlanetDiscover.Core.Audio;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation.Input;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    public struct SpaceMissileLockUiSnapshot
    {
        public SpaceMissileLockPhase Phase;
        public SpaceMissileTargetKind TargetKind;
        public string TargetId;
        public int TargetIndex;
        public string TargetName;
        public Vector3 TargetWorldPos;
        public float TargetRadius;
        public float DistanceMeters;
        public float Progress01;
        public float HoldRemaining01;
        public bool HasTarget;
        public bool IsAcquiring;
        public bool IsLocked;
    }

    /// <summary>
    /// Controle de travamento estilo caca para misseis guiados ([2]) e alerta RWR remoto:
    /// - Segurar [2] (teclado ou botao HUD) entra em Acquiring (0 -> 1 em 0.95s) com seeker loop crescente.
    /// - Soltar antes de 100% cancela a aquisicao e para o audio imediatamente.
    /// - Ao atingir 100%, confirma Locked com chime unico e mantem o alvo travado mesmo soltando [2].
    /// - Pressionar [2] novamente em Locked dispara via TriggerShipSkill(MissileSalvo) e renova a sustentacao.
    /// - Alerta RWR (audio + estado de HUD) e estritamente filtrado para travamentos de jogadores remotos.
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        private const string MissileSeekerLoopSfxResource = MysticAudioCatalog.GeneralPrefix + "missile_seeker_loop";
        private const string MissileLockConfirmedSfxResource = MysticAudioCatalog.GeneralPrefix + "missile_lock_confirmed";
        private const string MissileLaunchSfxResource = MysticAudioCatalog.GeneralPrefix + "missile_launch";
        private const string MissileRwrWarningSfxResource = MysticAudioCatalog.GeneralPrefix + "missile_rwr_warning";

        private const float MissileTapHintMaxHoldSec = 0.28f;
        private const float MissileTapHintCooldownSec = 2.2f;
        private const float MissileOverloadToastCooldownSec = 1.4f;
        private const float MissileSeekerMinPitch = 0.88f;
        private const float MissileSeekerMaxPitch = 1.38f;
        private const float MissileSeekerBaseVolume = 0.42f;
        private const float MissileLockConfirmedVolume = 0.72f;
        private const float MissileLaunchVolume = 0.78f;
        private const float MissileRwrLockedIntervalSec = 0.62f;
        private const float MissileRwrLaunchedIntervalSec = 0.34f;
        private const float MissileRwrLockedVolume = 0.60f;
        private const float MissileRwrLaunchedVolume = 0.74f;
        private const float RemoteLockDefaultTtlSec = 2.2f;
        private const float RemoteLaunchDefaultTtlSec = 3.2f;

        private struct MissileLockCandidate
        {
            public bool Valid;
            public SpaceMissileTargetKind Kind;
            public string Id;
            public int Index;
            public string Name;
            public Vector3 WorldPos;
            public float Radius;
            public float Distance;
            public float ForwardDot;
            public bool IsBoss;
        }

        private SpaceMissileLockUiSnapshot _currentMissileLockSnapshot;
        private bool _hudMissileHeld;
        private bool _hudMissileTapFireQueued;
        private bool _missilePrevEffectiveHold;
        private bool _missileSuppressLockReleaseFire;
        private bool _missileSawLockedThisHold;
        private bool _missileRequireReleaseBeforeAcquire;
        private float _missileHoldElapsedSec;
        private float _missileTapHintCooldown;
        private float _missileOverloadFeedbackCooldown;
        private float _missileRwrPulseTimer;
        private float _lastRwrWarningPlayedUnscaledTime = -999f;

        private const float RwrMinePreemptWindowSec = 0.75f;

        private Transform _missileAudioRoot;
        private AudioSource _missileSeekerLoopSrc;
        private AudioSource _missileOneShotSrc;
        private AudioSource _missileRwrWarnSrc;
        private AudioClip _missileSeekerLoopClip;
        private AudioClip _missileLockConfirmedClip;
        private AudioClip _missileLaunchClip;
        private AudioClip _missileRwrWarningClip;
        private bool _missileClipsLoaded;
        private bool _missileSettingsSubscribed;

        public SpaceMissileLockUiSnapshot CurrentMissileLockSnapshot => _currentMissileLockSnapshot;
        public bool IsIncomingRemotePlayerLockActive => CombatState.IncomingMissileWarning.HasRemotePlayerLock;
        public float IncomingRemotePlayerLockUrgency01 => CombatState.IncomingMissileWarning.MaxUrgency01;
        public bool IncomingRemotePlayerMissileLaunched => CombatState.IncomingMissileWarning.HasRemotePlayerMissileLaunched;
        public float LastRwrWarningPlayedUnscaledTime => _lastRwrWarningPlayedUnscaledTime;
        public bool IsRwrPreemptingMineAlert =>
            IsIncomingRemotePlayerLockActive
            || (Time.unscaledTime - _lastRwrWarningPlayedUnscaledTime) < RwrMinePreemptWindowSec;

        internal bool TryConsumeSharedWarningBeep(float cooldownSec)
        {
            float now = Time.unscaledTime;
            if (IsIncomingRemotePlayerLockActive || (now - _lastRwrWarningPlayedUnscaledTime) < Mathf.Max(0f, cooldownSec))
                return false;
            _lastRwrWarningPlayedUnscaledTime = now;
            return true;
        }

        internal void NotifyRwrWarningPlayed()
        {
            _lastRwrWarningPlayedUnscaledTime = Time.unscaledTime;
        }

        public event Action<SpaceMissileLockEvent> OnRemoteMissileLockReceived;

        /// <summary>
        /// Ponto de entrada para eventos remotos de travamento/lancamento RWR.
        /// Gancho futuro: conectar aqui o relay WebSocket de PvP quando os pacotes de naves
        /// remotas estiverem replicados no cliente (sem lancar excecoes mortas enquanto offline).
        /// </summary>
        public void ReceiveRemoteMissileLock(SpaceMissileLockEvent evt)
        {
            if (evt.Phase == SpaceMissileLockEventPhase.Cleared)
            {
                ClearRemoteMissileLock(evt.AttackerShipId);
            }
            else if (evt.SourceKind != SpaceIncomingLockSourceKind.None)
            {
                float minTtl = evt.Phase == SpaceMissileLockEventPhase.Launched
                    ? RemoteLaunchDefaultTtlSec
                    : RemoteLockDefaultTtlSec;
                float ttl = (!float.IsNaN(evt.LockDurationSec) && !float.IsInfinity(evt.LockDurationSec) && evt.LockDurationSec > minTtl)
                    ? evt.LockDurationSec
                    : minTtl;
                CombatState.IncomingMissileWarning.NotifyLock(
                    evt.AttackerShipId,
                    evt.SourceKind,
                    evt.Phase == SpaceMissileLockEventPhase.Launched,
                    ttl);
            }

            OnRemoteMissileLockReceived?.Invoke(evt);
        }

        public void ClearRemoteMissileLock(string attackerShipId)
        {
            CombatState.IncomingMissileWarning.ClearLock(attackerShipId);
            if (!IsIncomingRemotePlayerLockActive)
            {
                _missileRwrPulseTimer = 0f;
                if (_missileRwrWarnSrc != null && _missileRwrWarnSrc.isPlaying)
                    _missileRwrWarnSrc.Stop();
            }
        }

        public void SetHudMissileHeld(bool held)
        {
            if (!held)
            {
                _hudMissileHeld = false;
                return;
            }

            if (!IsActive || _isSpaceShipDead || _shipRoot == null || PhysicsWorld == null || IsShipWarping() || IsMissileModalBlocked())
            {
                ResetMissileHoldAndLockState(clearIncomingWarning: true);
                return;
            }

            if (IsMissileWeaponUnavailable())
            {
                _hudMissileHeld = true;
                _hudMissileTapFireQueued = false;
                return;
            }

            if (!_hudMissileHeld && CombatState.MissileLock.IsLocked)
                _hudMissileTapFireQueued = true;

            _hudMissileHeld = true;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
                ClearMissileInputOnFocusLost();
        }

        private void OnApplicationPause(bool pause)
        {
            if (pause)
                ClearMissileInputOnFocusLost();
        }

        private void ClearMissileInputOnFocusLost()
        {
            _hudMissileHeld = false;
            _hudMissileTapFireQueued = false;
            _missilePrevEffectiveHold = false;
            _missileSuppressLockReleaseFire = false;
            _missileSawLockedThisHold = false;
            _missileRequireReleaseBeforeAcquire = false;
            _missileHoldElapsedSec = 0f;
            StopMissileSeekerLoop();
            if (CombatState?.MissileLock != null && CombatState.MissileLock.IsAcquiring)
            {
                CombatState.MissileLock.Reset();
                _currentMissileLockSnapshot = default;
            }
        }

        private bool IsShipWarping()
        {
            return PhysicsWorld != null && PhysicsWorld.Ship != null && PhysicsWorld.Ship.WarpActive;
        }

        private static bool IsMissileModalBlocked()
        {
            return UIInputBlocker.IsModalOpen;
        }

        private bool IsMissileWeaponUnavailable()
        {
            var missiles = CombatState?.WeaponCharges?.Missiles;
            return missiles == null || missiles.IsOverloaded || missiles.ReadyShots <= 0;
        }

        private void ResetMissileHoldAndLockState(bool clearIncomingWarning)
        {
            if (CombatState?.MissileLock != null && CombatState.MissileLock.HasActiveTarget)
                CombatState.MissileLock.Reset();

            if (clearIncomingWarning)
            {
                CombatState?.IncomingMissileWarning?.Reset();
                _missileRwrPulseTimer = 0f;
                if (_missileRwrWarnSrc != null && _missileRwrWarnSrc.isPlaying)
                    _missileRwrWarnSrc.Stop();
            }

            StopMissileSeekerLoop();
            _hudMissileHeld = false;
            _hudMissileTapFireQueued = false;
            _missilePrevEffectiveHold = false;
            _missileSuppressLockReleaseFire = false;
            _missileSawLockedThisHold = false;
            _missileRequireReleaseBeforeAcquire = false;
            _missileHoldElapsedSec = 0f;
            _currentMissileLockSnapshot = default;
        }

        private void ClearActiveMissileLockForUnavailableWeapon()
        {
            if (CombatState?.MissileLock != null && CombatState.MissileLock.HasActiveTarget)
                CombatState.MissileLock.Reset();
            StopMissileSeekerLoop();
            _missileSuppressLockReleaseFire = false;
            _missileSawLockedThisHold = false;
            _missileHoldElapsedSec = 0f;
            _currentMissileLockSnapshot = default;
        }

        private void EmitMissileUnavailableFeedback()
        {
            if (_missileOverloadFeedbackCooldown > 0f)
                return;

            CombatState.WeaponCharges.CanFirePeek(
                MothershipSkillId.MissileSalvo,
                out string failReason,
                out bool blockedByCadenceOnly);
            if (blockedByCadenceOnly)
                return;

            var ch = CombatState.WeaponCharges.GetChannel(MothershipSkillId.MissileSalvo);
            if (ch != null && ch.IsOverloaded)
            {
                _missileOverloadFeedbackCooldown = MissileOverloadToastCooldownSec;
                _lowEnergyToastCooldown = Mathf.Max(_lowEnergyToastCooldown, MissileOverloadToastCooldownSec);
                // Atualiza o alerta de sobrecarga apenas uma vez no pressionamento, nunca por frame.
                CombatState.WeaponCharges.CanFire(MothershipSkillId.MissileSalvo, out string overloadMsg, out _);
                string toast = !string.IsNullOrEmpty(overloadMsg) ? overloadMsg : failReason;
                if (!string.IsNullOrEmpty(toast))
                    OnToastMessage?.Invoke(toast);
            }
            else if (!string.IsNullOrEmpty(failReason))
            {
                _missileOverloadFeedbackCooldown = MissileOverloadToastCooldownSec;
                _lowEnergyToastCooldown = Mathf.Max(_lowEnergyToastCooldown, MissileOverloadToastCooldownSec);
                OnToastMessage?.Invoke(failReason);
            }
        }

        public bool ProcessMissileLockInput(
            float dt,
            bool keysAllowed,
            bool shiftHeld,
            bool readLiveInput,
            bool keyPressed,
            bool keyHeld,
            bool keyReleased)
        {
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt < 0f)
                dt = 0f;

            if (_missileTapHintCooldown > 0f)
                _missileTapHintCooldown = Mathf.Max(0f, _missileTapHintCooldown - dt);
            if (_missileOverloadFeedbackCooldown > 0f)
                _missileOverloadFeedbackCooldown = Mathf.Max(0f, _missileOverloadFeedbackCooldown - dt);

            bool keyboardAllowed = readLiveInput && keysAllowed && !shiftHeld;
            bool effectiveHold = _hudMissileHeld || (keyboardAllowed && keyHeld);
            bool firePressed = (keyboardAllowed && keyPressed) || _hudMissileTapFireQueued;
            _hudMissileTapFireQueued = false;

            bool prevHold = _missilePrevEffectiveHold;
            bool holdJustPressed = effectiveHold && !prevHold;
            bool holdJustReleased = !effectiveHold && prevHold;
            bool singleFrameTap = !effectiveHold && !prevHold && keyboardAllowed && keyPressed && keyReleased;
            _missilePrevEffectiveHold = effectiveHold;

            bool modalBlocked = IsMissileModalBlocked();
            bool shipDeadOrWarping = !IsActive
                || _isSpaceShipDead
                || _shipRoot == null
                || PhysicsWorld == null
                || IsShipWarping();

            if (shipDeadOrWarping || modalBlocked)
            {
                ResetMissileHoldAndLockState(clearIncomingWarning: true);
                return false;
            }

            // Bloqueia aquisicao e limpa travamento ativo quando sobrecarregado ou sem municao pronta
            // (evita tom de seeker e reticula de trava falsa durante 0.95s com 0 misseis).
            if (IsMissileWeaponUnavailable())
            {
                ClearActiveMissileLockForUnavailableWeapon();
                if (holdJustReleased)
                    _missileRequireReleaseBeforeAcquire = false;
                if (holdJustPressed || firePressed || singleFrameTap)
                    EmitMissileUnavailableFeedback();
                return false;
            }

            if (holdJustPressed)
            {
                _missileHoldElapsedSec = 0f;
                _missileSawLockedThisHold = CombatState.MissileLock.IsLocked;
            }
            else if (effectiveHold)
            {
                _missileHoldElapsedSec += dt;
            }

            bool acquireHoldAllowed = effectiveHold && !_missileRequireReleaseBeforeAcquire;
            bool wasLockedBeforeTick = CombatState.MissileLock.IsLocked;
            bool wasAcquiringBeforeTick = CombatState.MissileLock.IsAcquiring;

            MissileLockCandidate candidate = TrySelectMissileLockCandidate(allowMaintainExisting: true, holdActive: acquireHoldAllowed);
            bool canMaintainOrAcquire = wasLockedBeforeTick
                || (!_missileRequireReleaseBeforeAcquire && (_hudMissileHeld || (readLiveInput && keysAllowed)));

            var lockState = CombatState.MissileLock;
            if (acquireHoldAllowed && !firePressed && lockState.IsLocked && candidate.Valid)
            {
                bool targetChanged = candidate.Kind != lockState.TargetKind
                    || candidate.Index != lockState.TargetIndex
                    || (!string.IsNullOrEmpty(candidate.Id)
                        && !string.IsNullOrEmpty(lockState.TargetId)
                        && !string.Equals(candidate.Id, lockState.TargetId, StringComparison.Ordinal));
                if (targetChanged)
                    lockState.Reset();
            }

            lockState.Tick(
                dt,
                acquireHoldAllowed,
                canMaintainOrAcquire,
                candidate.Valid,
                candidate.Kind,
                candidate.Id,
                candidate.Index,
                candidate.Distance,
                candidate.ForwardDot,
                out bool justLocked,
                out bool justLost);

            if (justLocked)
            {
                _missileSawLockedThisHold = true;
                _missileSuppressLockReleaseFire = acquireHoldAllowed;
                StopMissileSeekerLoop();
                PlayMissileLockConfirmedSfx();
            }
            else if (justLost)
            {
                StopMissileSeekerLoop();
            }
            else if (wasAcquiringBeforeTick && !CombatState.MissileLock.IsAcquiring)
            {
                StopMissileSeekerLoop();
            }

            if (CombatState.MissileLock.IsLocked && acquireHoldAllowed && _missileSuppressLockReleaseFire)
                _missileSawLockedThisHold = true;

            bool firedThisFrame = false;
            if (wasLockedBeforeTick && CombatState.MissileLock.IsLocked && !justLocked && firePressed)
            {
                bool canFire = CombatState.WeaponCharges.CanFirePeek(
                    MothershipSkillId.MissileSalvo,
                    out _,
                    out bool blockedByCadenceOnly);

                if (canFire)
                {
                    if (TriggerShipSkill(MothershipSkillId.MissileSalvo))
                    {
                        firedThisFrame = true;
                        _missileSawLockedThisHold = true;
                        // Exige soltar e pressionar novamente antes de adquirir outro alvo apos disparar.
                        _missileRequireReleaseBeforeAcquire = effectiveHold;
                        CombatState.MissileLock.TryConsumeFire(out _, out _, out _);
                        if (IsMissileWeaponUnavailable())
                        {
                            CombatState.MissileLock.Reset();
                            StopMissileSeekerLoop();
                        }
                    }
                }
                else if (!blockedByCadenceOnly)
                {
                    if (IsMissileWeaponUnavailable())
                    {
                        CombatState.MissileLock.Reset();
                        StopMissileSeekerLoop();
                    }
                    EmitMissileUnavailableFeedback();
                }
            }

            if (holdJustReleased)
            {
                bool wasWaitingReleaseAfterFire = _missileRequireReleaseBeforeAcquire;
                bool shouldShowTapHint = !wasLockedBeforeTick
                    && !CombatState.MissileLock.IsLocked
                    && !_missileSawLockedThisHold
                    && !wasWaitingReleaseAfterFire
                    && !firedThisFrame
                    && _missileHoldElapsedSec < MissileTapHintMaxHoldSec
                    && !_missileSuppressLockReleaseFire;

                _missileRequireReleaseBeforeAcquire = false;
                _missileSuppressLockReleaseFire = false;
                _missileSawLockedThisHold = false;
                _missileHoldElapsedSec = 0f;

                if (shouldShowTapHint && _missileTapHintCooldown <= 0f)
                {
                    _missileTapHintCooldown = MissileTapHintCooldownSec;
                    OnToastMessage?.Invoke(TLocal(
                        "Segure [2] para travar a mira no alvo antes de disparar!",
                        "Hold [2] to lock onto a target before firing!"));
                }
            }
            else if (singleFrameTap && !wasLockedBeforeTick && !CombatState.MissileLock.IsLocked && !firedThisFrame && _missileTapHintCooldown <= 0f)
            {
                _missileTapHintCooldown = MissileTapHintCooldownSec;
                OnToastMessage?.Invoke(TLocal(
                    "Segure [2] para travar a mira no alvo antes de disparar!",
                    "Hold [2] to lock onto a target before firing!"));
            }

            RefreshMissileLockUiSnapshot();
            return firedThisFrame;
        }

        public void PlayMissileLaunchSfx()
        {
            if (!Application.isPlaying) return;
            EnsureMissileLockAudioSources();
            if (_missileOneShotSrc == null || _missileLaunchClip == null) return;
            float vol = Mathf.Clamp01(GameSettingsManager.SfxVolume * MissileLaunchVolume);
            if (vol <= 0.001f) return;
            _missileOneShotSrc.pitch = 1f;
            _missileOneShotSrc.PlayOneShot(_missileLaunchClip, vol);
        }

        public void StopMissileLockAudioAndReset()
        {
            if (_missileSeekerLoopSrc != null)
                _missileSeekerLoopSrc.Stop();
            if (_missileOneShotSrc != null)
                _missileOneShotSrc.Stop();
            if (_missileRwrWarnSrc != null)
                _missileRwrWarnSrc.Stop();

            if (_missileSettingsSubscribed)
            {
                GameSettingsManager.OnSettingsChanged -= HandleMissileAudioSettingsChanged;
                _missileSettingsSubscribed = false;
            }

            CombatState.MissileLock.Reset();
            CombatState.IncomingMissileWarning.Reset();

            _hudMissileHeld = false;
            _hudMissileTapFireQueued = false;
            _missilePrevEffectiveHold = false;
            _missileSuppressLockReleaseFire = false;
            _missileSawLockedThisHold = false;
            _missileRequireReleaseBeforeAcquire = false;
            _missileHoldElapsedSec = 0f;
            _missileTapHintCooldown = 0f;
            _missileOverloadFeedbackCooldown = 0f;
            _missileRwrPulseTimer = 0f;
            _currentMissileLockSnapshot = default;
        }

        public void TickMissileLockAudioAndWarning(float dt)
        {
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt < 0f)
                dt = 0f;

            if (!IsActive || _isSpaceShipDead || _shipRoot == null || PhysicsWorld == null || IsShipWarping() || IsMissileModalBlocked())
            {
                ResetMissileHoldAndLockState(clearIncomingWarning: true);
                return;
            }

            if (IsMissileWeaponUnavailable())
                ClearActiveMissileLockForUnavailableWeapon();

            RefreshMissileLockUiSnapshot();

            bool canPlaySpaceAudio = Application.isPlaying && IsActive && !_isSpaceShipDead;

            if (canPlaySpaceAudio && !IsMissileWeaponUnavailable() && CombatState.MissileLock.IsAcquiring)
            {
                EnsureMissileLockAudioSources();
                if (_missileSeekerLoopSrc != null && _missileSeekerLoopClip != null)
                {
                    float sfxVol = Mathf.Clamp01(GameSettingsManager.SfxVolume);
                    _missileSeekerLoopSrc.pitch = Mathf.Lerp(MissileSeekerMinPitch, MissileSeekerMaxPitch, CombatState.MissileLock.Progress01);
                    _missileSeekerLoopSrc.volume = MissileSeekerBaseVolume * sfxVol;
                    if (sfxVol > 0.001f)
                    {
                        if (!_missileSeekerLoopSrc.isPlaying)
                            _missileSeekerLoopSrc.Play();
                    }
                    else if (_missileSeekerLoopSrc.isPlaying)
                    {
                        _missileSeekerLoopSrc.Stop();
                    }
                }
            }
            else
            {
                StopMissileSeekerLoop();
            }

            if (canPlaySpaceAudio && IsIncomingRemotePlayerLockActive)
            {
                EnsureMissileLockAudioSources();
                bool launched = IncomingRemotePlayerMissileLaunched;
                float interval = launched ? MissileRwrLaunchedIntervalSec : MissileRwrLockedIntervalSec;
                if (_missileRwrPulseTimer > interval)
                    _missileRwrPulseTimer = interval;

                if (_missileRwrPulseTimer <= 0f)
                {
                    if (_missileRwrWarnSrc != null && _missileRwrWarningClip != null)
                    {
                        float gain = launched ? MissileRwrLaunchedVolume : MissileRwrLockedVolume;
                        float vol = Mathf.Clamp01(GameSettingsManager.SfxVolume * gain);
                        if (vol > 0.001f)
                        {
                            _missileRwrWarnSrc.pitch = 1f;
                            _missileRwrWarnSrc.PlayOneShot(_missileRwrWarningClip, vol);
                            NotifyRwrWarningPlayed();
                        }
                    }
                    _missileRwrPulseTimer = interval;
                }
                else
                {
                    _missileRwrPulseTimer = Mathf.Max(0f, _missileRwrPulseTimer - dt);
                }
            }
            else
            {
                _missileRwrPulseTimer = 0f;
                if (_missileRwrWarnSrc != null && _missileRwrWarnSrc.isPlaying)
                    _missileRwrWarnSrc.Stop();
            }
        }

        private void PlayMissileLockConfirmedSfx()
        {
            if (!Application.isPlaying) return;
            EnsureMissileLockAudioSources();
            if (_missileOneShotSrc == null || _missileLockConfirmedClip == null) return;
            float vol = Mathf.Clamp01(GameSettingsManager.SfxVolume * MissileLockConfirmedVolume);
            if (vol <= 0.001f) return;
            _missileOneShotSrc.pitch = 1f;
            _missileOneShotSrc.PlayOneShot(_missileLockConfirmedClip, vol);
        }

        private void StopMissileSeekerLoop()
        {
            if (_missileSeekerLoopSrc != null && _missileSeekerLoopSrc.isPlaying)
                _missileSeekerLoopSrc.Stop();
        }

        private void EnsureMissileLockAudioSources()
        {
            if (!Application.isPlaying) return;

            if (_missileAudioRoot == null)
            {
                var rootGo = new GameObject("MissileLockAudioRig");
                rootGo.transform.SetParent(transform, false);
                _missileAudioRoot = rootGo.transform;
            }

            if (_missileSeekerLoopSrc == null)
                _missileSeekerLoopSrc = CreateMissile2DAudioSource("MissileSeekerLoopAudio", loop: true);
            if (_missileOneShotSrc == null)
                _missileOneShotSrc = CreateMissile2DAudioSource("MissileOneShotAudio", loop: false);
            if (_missileRwrWarnSrc == null)
                _missileRwrWarnSrc = CreateMissile2DAudioSource("MissileRwrWarningAudio", loop: false);

            if (!_missileClipsLoaded)
            {
                _missileClipsLoaded = true;
                _missileSeekerLoopClip = Resources.Load<AudioClip>(MissileSeekerLoopSfxResource);
                _missileLockConfirmedClip = Resources.Load<AudioClip>(MissileLockConfirmedSfxResource);
                _missileLaunchClip = Resources.Load<AudioClip>(MissileLaunchSfxResource);
                _missileRwrWarningClip = Resources.Load<AudioClip>(MissileRwrWarningSfxResource);
                if (_missileSeekerLoopSrc != null)
                    _missileSeekerLoopSrc.clip = _missileSeekerLoopClip;
            }

            if (!_missileSettingsSubscribed)
            {
                GameSettingsManager.OnSettingsChanged -= HandleMissileAudioSettingsChanged;
                GameSettingsManager.OnSettingsChanged += HandleMissileAudioSettingsChanged;
                _missileSettingsSubscribed = true;
            }
        }

        private AudioSource CreateMissile2DAudioSource(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_missileAudioRoot, false);
            var src = go.AddComponent<AudioSource>();
            src.loop = loop;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.dopplerLevel = 0f;
            src.pitch = 1f;
            src.volume = Mathf.Clamp01(GameSettingsManager.SfxVolume);
            return src;
        }

        private void HandleMissileAudioSettingsChanged()
        {
            float sfxVol = Mathf.Clamp01(GameSettingsManager.SfxVolume);
            if (_missileSeekerLoopSrc != null)
            {
                _missileSeekerLoopSrc.volume = MissileSeekerBaseVolume * sfxVol;
                if (sfxVol <= 0.001f && _missileSeekerLoopSrc.isPlaying)
                    _missileSeekerLoopSrc.Stop();
            }

            if (_missileRwrWarnSrc != null && sfxVol <= 0.001f && _missileRwrWarnSrc.isPlaying)
                _missileRwrWarnSrc.Stop();
        }

        private bool TryResolveMissileAimRay(out Vector3 aimOrigin, out Vector3 aimDir)
        {
            if (_shipRoot == null)
            {
                aimOrigin = Vector3.zero;
                aimDir = Vector3.forward;
                return false;
            }

            if (TryGetCameraAimRay(out aimOrigin, out aimDir))
                return true;

            aimOrigin = _shipRoot.transform.position;
            aimDir = _shipRoot.transform.forward.sqrMagnitude > 0.0001f
                ? _shipRoot.transform.forward.normalized
                : Vector3.forward;
            return true;
        }

        private void RefreshMissileLockUiSnapshot()
        {
            var lockState = CombatState.MissileLock;
            if (!lockState.HasActiveTarget)
            {
                _currentMissileLockSnapshot = default;
                return;
            }

            if (!IsActive || _isSpaceShipDead || _shipRoot == null || PhysicsWorld == null || IsShipWarping() || IsMissileModalBlocked())
            {
                ResetMissileHoldAndLockState(clearIncomingWarning: true);
                return;
            }

            if (IsMissileWeaponUnavailable())
            {
                ClearActiveMissileLockForUnavailableWeapon();
                return;
            }

            if (!TryResolveMissileAimRay(out Vector3 aimOrigin, out Vector3 aimDir))
            {
                _currentMissileLockSnapshot = default;
                return;
            }

            MissileLockCandidate target = ResolveCandidateByKey(
                lockState.TargetKind,
                lockState.TargetIndex,
                aimOrigin,
                aimDir);

            if (!target.Valid)
            {
                lockState.NotifyTargetInvalidated(lockState.TargetKind, lockState.TargetId, lockState.TargetIndex);
                StopMissileSeekerLoop();
                _currentMissileLockSnapshot = default;
                return;
            }

            _currentMissileLockSnapshot = new SpaceMissileLockUiSnapshot
            {
                Phase = lockState.Phase,
                TargetKind = lockState.TargetKind,
                TargetId = lockState.TargetId,
                TargetIndex = lockState.TargetIndex,
                TargetName = target.Name,
                TargetWorldPos = target.WorldPos,
                TargetRadius = target.Radius,
                DistanceMeters = target.Distance,
                Progress01 = lockState.Progress01,
                HoldRemaining01 = lockState.HoldRemaining01,
                HasTarget = true,
                IsAcquiring = lockState.IsAcquiring,
                IsLocked = lockState.IsLocked
            };
        }

        private MissileLockCandidate TrySelectMissileLockCandidate(bool allowMaintainExisting, bool holdActive = false)
        {
            if (!TryResolveMissileAimRay(out Vector3 aimOrigin, out Vector3 aimDir))
                return default;

            var lockState = CombatState.MissileLock;
            MissileLockCandidate existing = default;
            bool hasValidExisting = false;
            if (allowMaintainExisting && lockState.HasActiveTarget)
            {
                existing = ResolveCandidateByKey(lockState.TargetKind, lockState.TargetIndex, aimOrigin, aimDir);
                if (!existing.Valid)
                {
                    lockState.NotifyTargetInvalidated(lockState.TargetKind, lockState.TargetId, lockState.TargetIndex);
                }
                else
                {
                    hasValidExisting = true;
                }
            }

            bool existingMaintainable = hasValidExisting && IsInMissileMaintainEnvelope(existing);

            MissileLockCandidate crosshairCandidate = default;
            if (TryGetCrosshairAimTarget(out SpaceAimCandidate crossCand, out _, out _) && crossCand.IsAlive)
            {
                MissileLockCandidate resolved = ResolveCandidateByKey(crossCand.Kind, crossCand.Index, aimOrigin, aimDir);
                if (IsInMissileAcquireEnvelope(resolved))
                    crosshairCandidate = resolved;
            }

            if (crosshairCandidate.Valid)
            {
                bool shouldSwitch = SpaceAimTargetingRules.ShouldSwitchMissileLockOnCrosshair(
                    hasCurrentLock: lockState.HasActiveTarget,
                    currentKind: lockState.TargetKind,
                    currentId: lockState.TargetId,
                    currentIndex: lockState.TargetIndex,
                    hasCrosshairTarget: true,
                    crosshairKind: crosshairCandidate.Kind,
                    crosshairId: crosshairCandidate.Id,
                    crosshairIndex: crosshairCandidate.Index);

                if (!existingMaintainable
                    || !shouldSwitch
                    || !allowMaintainExisting
                    || lockState.IsAcquiring
                    || (lockState.IsLocked && holdActive))
                {
                    return crosshairCandidate;
                }
            }

            if (existingMaintainable)
                return existing;

            MissileLockCandidate preferred = ResolvePreferredSoftLockCandidate(aimOrigin, aimDir);
            if (preferred.Valid && IsInMissileAcquireEnvelope(preferred))
                return preferred;

            MissileLockCandidate best = default;
            float bestScore = float.MaxValue;

            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                MissileLockCandidate cand = BuildGuardCandidate(i, aimOrigin, aimDir);
                ConsiderMissileCandidate(cand, ref best, ref bestScore);
            }

            for (int i = 0; i < _spaceMonsters.Count; i++)
            {
                MissileLockCandidate cand = BuildSpaceMonsterCandidate(i, aimOrigin, aimDir);
                ConsiderMissileCandidate(cand, ref best, ref bestScore);
            }

            if (_fleetEngine != null)
            {
                int count = _fleetEngine.AgentCount;
                for (int i = 0; i < count; i++)
                {
                    MissileLockCandidate cand = BuildFleetHostileCandidate(i, aimOrigin, aimDir);
                    ConsiderMissileCandidate(cand, ref best, ref bestScore);
                }
            }

            // Gancho futuro PvP: iterar alvos SpaceMissileTargetKind.RemotePlayer aqui quando
            // o relay WebSocket replicar naves remotas neste controlador.
            return best;
        }

        private MissileLockCandidate ResolvePreferredSoftLockCandidate(Vector3 aimOrigin, Vector3 aimDir)
        {
            if (_lockedEnemy != null && _lockedEnemy.IsAlive && _lockedEnemy.Root != null)
            {
                int guardIdx = _enemyGuards.IndexOf(_lockedEnemy);
                if (guardIdx >= 0)
                    return BuildGuardCandidate(guardIdx, aimOrigin, aimDir);
            }

            if (_lockedSpaceMonsterIndex >= 0 && _lockedSpaceMonsterIndex < _spaceMonsters.Count)
            {
                MissileLockCandidate monster = BuildSpaceMonsterCandidate(_lockedSpaceMonsterIndex, aimOrigin, aimDir);
                if (monster.Valid)
                    return monster;
            }

            if (_lockedFleetHostileIndex >= 0 && _fleetEngine != null && _lockedFleetHostileIndex < _fleetEngine.AgentCount)
            {
                MissileLockCandidate fleet = BuildFleetHostileCandidate(_lockedFleetHostileIndex, aimOrigin, aimDir);
                if (fleet.Valid)
                    return fleet;
            }

            return default;
        }

        private MissileLockCandidate ResolveCandidateByKey(
            SpaceMissileTargetKind kind,
            int index,
            Vector3 aimOrigin,
            Vector3 aimDir)
        {
            switch (kind)
            {
                case SpaceMissileTargetKind.Guard:
                    return BuildGuardCandidate(index, aimOrigin, aimDir);
                case SpaceMissileTargetKind.SpaceMonster:
                    return BuildSpaceMonsterCandidate(index, aimOrigin, aimDir);
                case SpaceMissileTargetKind.FleetHostile:
                    return BuildFleetHostileCandidate(index, aimOrigin, aimDir);
                case SpaceMissileTargetKind.RemotePlayer:
                    // Gancho futuro de relay WebSocket PvP: naves de jogadores remotos ainda
                    // nao sao replicadas neste controlador; retorna default sem excecoes mortas.
                    return default;
                case SpaceMissileTargetKind.None:
                default:
                    return default;
            }
        }

        private MissileLockCandidate BuildGuardCandidate(int index, Vector3 aimOrigin, Vector3 aimDir)
        {
            if (index < 0 || index >= _enemyGuards.Count) return default;
            EnemyGuardShip g = _enemyGuards[index];
            if (g == null || !g.IsAlive || g.Root == null) return default;

            Vector3 worldPos = g.Root.position;
            ComputeKinematics(aimOrigin, aimDir, worldPos, out float dist, out float dot);
            return new MissileLockCandidate
            {
                Valid = true,
                Kind = SpaceMissileTargetKind.Guard,
                Id = $"guard:{index}:{g.PlanetId ?? string.Empty}:{g.ShipRole ?? string.Empty}",
                Index = index,
                Name = TLocal(g.DisplayNamePt, g.DisplayNameEn),
                WorldPos = worldPos,
                Radius = g.IsBoss ? 6.8f : 4.3f,
                Distance = dist,
                ForwardDot = dot,
                IsBoss = g.IsBoss
            };
        }

        private MissileLockCandidate BuildSpaceMonsterCandidate(int index, Vector3 aimOrigin, Vector3 aimDir)
        {
            if (index < 0 || index >= _spaceMonsters.Count) return default;
            SpaceMonsterEntity m = _spaceMonsters[index];
            if (m == null || !m.IsAlive || m.Root == null) return default;

            Vector3 worldPos = m.Root.position;
            ComputeKinematics(aimOrigin, aimDir, worldPos, out float dist, out float dot);
            string speciesId = m.Species != null ? (m.Species.SpeciesId ?? string.Empty) : string.Empty;
            string name = m.Species != null
                ? TLocal(m.Species.NamePt, m.Species.NameEn)
                : TLocal("Criatura Cósmica", "Cosmic Creature");
            float radius = m.Species != null ? Mathf.Max(3.5f, m.Species.HitRadiusMeters) : 6f;
            bool isBoss = m.Species != null && m.Species.ThreatTier == SpaceMonsterThreatTier.ApexBoss;

            return new MissileLockCandidate
            {
                Valid = true,
                Kind = SpaceMissileTargetKind.SpaceMonster,
                Id = $"monster:{index}:{speciesId}:{m.InstanceIndex}",
                Index = index,
                Name = name,
                WorldPos = worldPos,
                Radius = radius,
                Distance = dist,
                ForwardDot = dot,
                IsBoss = isBoss
            };
        }

        private MissileLockCandidate BuildFleetHostileCandidate(int index, Vector3 aimOrigin, Vector3 aimDir)
        {
            if (_fleetEngine == null || index < 0 || index >= _fleetEngine.AgentCount) return default;
            var a = _fleetEngine.CurrentAgents[index];
            if (a.Alive == 0 || a.Faction != SpaceFleetFaction.HostileArchon) return default;

            Vector3 worldPos = SpaceOriginOffset + new Vector3(a.Position.X, a.Position.Y, a.Position.Z);
            ComputeKinematics(aimOrigin, aimDir, worldPos, out float dist, out float dot);
            FleetShipRuntimeMeta meta = index < _fleetShipMetas.Count ? _fleetShipMetas[index] : null;
            string catalogId = meta != null ? (meta.ShipCatalogId ?? string.Empty) : string.Empty;
            string callsign = meta != null ? (meta.Callsign ?? string.Empty) : string.Empty;
            float radius = meta != null ? Mathf.Max(3.5f, meta.VisualRadius) : 6f;
            bool isBoss = meta != null && meta.IsBoss;

            return new MissileLockCandidate
            {
                Valid = true,
                Kind = SpaceMissileTargetKind.FleetHostile,
                Id = $"fleet:{index}:{catalogId}:{callsign}",
                Index = index,
                Name = ResolveFleetAgentDisplayName(index),
                WorldPos = worldPos,
                Radius = radius,
                Distance = dist,
                ForwardDot = dot,
                IsBoss = isBoss
            };
        }

        private static void ComputeKinematics(Vector3 aimOrigin, Vector3 aimDir, Vector3 targetWorldPos, out float dist, out float dot)
        {
            Vector3 to = targetWorldPos - aimOrigin;
            dist = to.magnitude;
            dot = dist > 0.001f ? Vector3.Dot(aimDir, to / dist) : 1f;
        }

        private static bool IsInMissileAcquireEnvelope(MissileLockCandidate c)
        {
            return c.Valid
                && c.Distance >= 0f
                && c.Distance <= SpaceMissileLockState.DefaultMaxAcquireRangeMeters
                && c.ForwardDot >= SpaceMissileLockState.DefaultAcquireMinCos;
        }

        private static bool IsInMissileMaintainEnvelope(MissileLockCandidate c)
        {
            return c.Valid
                && c.Distance >= 0f
                && c.Distance <= SpaceMissileLockState.DefaultMaxMaintainRangeMeters
                && c.ForwardDot >= SpaceMissileLockState.DefaultMaintainMinCos;
        }

        private static void ConsiderMissileCandidate(MissileLockCandidate cand, ref MissileLockCandidate best, ref float bestScore)
        {
            if (!IsInMissileAcquireEnvelope(cand)) return;
            float coneSpan = Mathf.Max(0.001f, 1f - SpaceMissileLockState.DefaultAcquireMinCos);
            float anglePenalty = 1f - Mathf.Clamp01((cand.ForwardDot - SpaceMissileLockState.DefaultAcquireMinCos) / coneSpan);
            float score = cand.Distance * (0.55f + 1.15f * anglePenalty);
            if (score < bestScore)
            {
                bestScore = score;
                best = cand;
            }
        }
    }
}
