using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.AureaNexo
{
    public enum NpcIdlePersonality
    {
        Sentinel,
        Scholar,
        Merchant,
        Noble,
        TavernKeeper,
        Alchemist
    }

    /// <summary>
    /// Rest-pose-safe procedural living driver for unrigged static Aurea-Nexo NPCs.
    /// Applies deterministic personality-based breathing, posture sway, subtle weight shifts,
    /// greeting bow/nod pulses, talking cadence, and smooth turn-to-hero yaw without ever
    /// accumulating transform drift or wobbling colliders on the host GameObject.
    /// </summary>
    public sealed class AureaNexoStaticNpcLivingDriver : MonoBehaviour
    {
        private const float TwoPi = Mathf.PI * 2f;
        private const float MaxDeltaTime = 0.1f;
        private const float CullStartDistance = 80f;
        private const float CullEndDistance = 95f;
        private const float HeroProximityRange = 5.0f;
        private const float HeroProximityMaxDy = 2.5f;
        private const float TurnSpeedDegPerSec = 135f;
        private const float ProximityMaxYawDeg = 75f;
        private const float TalkingMaxYawDeg = 170f;
        private const float GreetingDurationSec = 0.55f;
        private const float GreetingPeakFraction = 0.35f;
        private const float TalkBlendSpeed = 6.0f;
        private const float FocusBlendSpeed = 5.5f;
        private const string VisualPivotName = "NpcVisualPivot";

        private Transform _visualTransform;
        private Vector3 _restLocalPos;
        private Quaternion _restLocalRot = Quaternion.identity;
        private bool _hasCachedRest;

        private float _baseYawDeg;
        private float _heightScale = 1f;
        private float _phase;
        private float _freqJitter = 1f;
        private float _animTime;

        private Transform _heroTarget;
        private bool _isTalking;
        private float _talkBlend;
        private float _focusBlend;
        private bool _greetingActive;
        private float _greetingElapsed;
        private bool _wasCulled;

        public NpcIdlePersonality Personality { get; private set; }
        public bool IsTalking => _isTalking;
        public float CurrentYawOffsetDeg { get; private set; }

        /// <summary>
        /// Resolves the idle personality archetype from an NPC slot ID or asset filename.
        /// </summary>
        public static NpcIdlePersonality ResolvePersonality(string slotIdOrAssetName)
        {
            if (string.IsNullOrWhiteSpace(slotIdOrAssetName))
                return NpcIdlePersonality.Scholar;

            if (ContainsAnyOrdinalIgnoreCase(slotIdOrAssetName, "alquimista", "alchemist", "lyria", "apothecary"))
                return NpcIdlePersonality.Alchemist;

            if (ContainsAnyOrdinalIgnoreCase(slotIdOrAssetName, "tavern", "mestre_cuca", "thalor"))
                return NpcIdlePersonality.TavernKeeper;

            if (ContainsAnyOrdinalIgnoreCase(slotIdOrAssetName, "sentinel", "kora", "guard", "admiral"))
                return NpcIdlePersonality.Sentinel;

            if (ContainsAnyOrdinalIgnoreCase(slotIdOrAssetName, "mercador", "merchant", "corretor", "broker", "banker", "contractor", "artifice"))
                return NpcIdlePersonality.Merchant;

            if (ContainsAnyOrdinalIgnoreCase(slotIdOrAssetName, "chanceler", "chancellor", "magistrada", "magistrate", "valerius", "diplomat", "herald"))
                return NpcIdlePersonality.Noble;

            if (ContainsAnyOrdinalIgnoreCase(slotIdOrAssetName, "scholar", "orion", "selene", "observatorio", "erudito", "archivist", "arquivista", "magister"))
                return NpcIdlePersonality.Scholar;

            return NpcIdlePersonality.Scholar;
        }

        /// <summary>
        /// Idempotently attaches and configures the living driver on a static NPC host GameObject.
        /// If the host carries a Collider, motion is applied strictly to a child visual transform so
        /// the collider never wobbles. Rest pose is cached only once to prevent drift across re-attaches.
        /// </summary>
        public static AureaNexoStaticNpcLivingDriver Attach(
            GameObject host,
            string slotIdOrAssetName,
            float baseYawDeg,
            float heightMeters = 1.85f)
        {
            if (host == null)
                return null;

            var driver = host.GetComponent<AureaNexoStaticNpcLivingDriver>();
            if (driver == null)
                driver = host.AddComponent<AureaNexoStaticNpcLivingDriver>();

            driver.Configure(slotIdOrAssetName, baseYawDeg, heightMeters);
            return driver;
        }

        public void SetHeroTarget(Transform heroTarget)
        {
            _heroTarget = heroTarget;
        }

        public void SetTalking(bool isTalking)
        {
            _isTalking = isTalking;
        }

        public void TriggerGreetingPulse()
        {
            _greetingActive = true;
            _greetingElapsed = 0f;
        }

        private void Configure(string slotIdOrAssetName, float baseYawDeg, float heightMeters)
        {
            Personality = ResolvePersonality(slotIdOrAssetName);
            _baseYawDeg = baseYawDeg;
            _heightScale = Mathf.Clamp(Mathf.Max(0.25f, heightMeters) / 1.85f, 0.4f, 2.0f);

            uint hash = ComputeStableHash(slotIdOrAssetName ?? gameObject.name);
            _phase = (hash & 0xFFFFu) / 65536f * TwoPi;
            _freqJitter = 0.94f + (((hash >> 16) & 0xFFu) / 255f) * 0.12f;

            if (!_hasCachedRest)
            {
                _visualTransform = ResolveVisualTransform(gameObject);
                if (_visualTransform != null)
                {
                    _restLocalPos = _visualTransform.localPosition;
                    _restLocalRot = _visualTransform.localRotation;
                    _hasCachedRest = true;
                }
            }
        }

        private static Transform ResolveVisualTransform(GameObject host)
        {
            if (host.GetComponent<Collider>() == null)
                return host.transform;

            Transform hostTr = host.transform;
            Transform existingPivot = hostTr.Find(VisualPivotName);
            if (existingPivot != null)
                return existingPivot;

            int childCount = hostTr.childCount;
            if (childCount == 0)
                return null;

            if (childCount == 1)
            {
                Transform soleChild = hostTr.GetChild(0);
                return soleChild.GetComponent<Collider>() == null ? soleChild : null;
            }

            var movableChildren = new List<Transform>(childCount);
            for (int i = 0; i < childCount; i++)
            {
                Transform child = hostTr.GetChild(i);
                if (child != null && child.GetComponent<Collider>() == null)
                    movableChildren.Add(child);
            }

            if (movableChildren.Count == 0)
                return null;

            var pivotGo = new GameObject(VisualPivotName);
            Transform pivotTr = pivotGo.transform;
            pivotTr.SetParent(hostTr, false);
            pivotTr.localPosition = Vector3.zero;
            pivotTr.localRotation = Quaternion.identity;
            pivotTr.localScale = Vector3.one;

            for (int i = 0; i < movableChildren.Count; i++)
                movableChildren[i].SetParent(pivotTr, false);

            return pivotTr;
        }

        private void LateUpdate()
        {
            if (!_hasCachedRest || _visualTransform == null)
                return;

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, MaxDeltaTime);
            _animTime += dt;

            float cullWeight = 1f;
            Camera mainCam = Camera.main;
            if (!_isTalking && mainCam != null)
            {
                float dist = Vector3.Distance(mainCam.transform.position, _visualTransform.position);
                if (dist > CullEndDistance)
                {
                    if (!_wasCulled)
                    {
                        RestoreRestPose();
                        _wasCulled = true;
                    }
                    return;
                }
                cullWeight = Mathf.InverseLerp(CullEndDistance, CullStartDistance, dist);
            }
            _wasCulled = false;

            float targetYawOffsetDeg = 0f;
            bool hasHeroFocus = false;

            if (_heroTarget != null)
            {
                Vector3 toHero = _heroTarget.position - _visualTransform.position;
                float absDy = Mathf.Abs(toHero.y);
                toHero.y = 0f;
                float distSq = toHero.sqrMagnitude;

                bool inProximity = absDy < HeroProximityMaxDy && distSq <= HeroProximityRange * HeroProximityRange && distSq > 0.0004f;
                if ((_isTalking && distSq > 0.0004f) || inProximity)
                {
                    hasHeroFocus = true;
                    float restYawWorld = ComputeRestWorldYaw();
                    float heroYawWorld = Mathf.Atan2(toHero.x, toHero.z) * Mathf.Rad2Deg;
                    float deltaYaw = Mathf.DeltaAngle(restYawWorld, heroYawWorld);
                    float maxYaw = _isTalking ? TalkingMaxYawDeg : ProximityMaxYawDeg;
                    targetYawOffsetDeg = Mathf.Clamp(deltaYaw, -maxYaw, maxYaw);
                }
            }

            CurrentYawOffsetDeg = Mathf.DeltaAngle(
                0f,
                Mathf.MoveTowardsAngle(CurrentYawOffsetDeg, targetYawOffsetDeg, TurnSpeedDegPerSec * dt));

            float talkTarget = _isTalking ? 1f : 0f;
            float focusTarget = (hasHeroFocus || _isTalking) ? 1f : 0f;
            _talkBlend = Mathf.MoveTowards(_talkBlend, talkTarget, TalkBlendSpeed * dt);
            _focusBlend = Mathf.MoveTowards(_focusBlend, focusTarget, FocusBlendSpeed * dt);

            float greetingPitchDeg = 0f;
            if (_greetingActive)
            {
                _greetingElapsed += dt;
                if (_greetingElapsed >= GreetingDurationSec)
                {
                    _greetingActive = false;
                    _greetingElapsed = 0f;
                }
                else
                {
                    float u = Mathf.Clamp01(_greetingElapsed / GreetingDurationSec);
                    float bell = EvaluateGreetingBell(u);
                    greetingPitchDeg = bell * GetGreetingPitchDeg(Personality);
                }
            }

            EvaluatePersonalityPose(
                Personality,
                _animTime,
                _phase,
                _freqJitter,
                _heightScale,
                out float verticalLift,
                out float lateralShift,
                out float idlePitchDeg,
                out float idleRollDeg,
                out float idleYawDeg);

            float talkBob = 0f;
            float talkPitchDeg = 0f;
            float talkRollDeg = 0f;
            float talkYawDeg = 0f;
            if (_talkBlend > 0.0001f)
            {
                float tTalk = _animTime * _freqJitter;
                talkBob = 0.0038f * _heightScale * (0.5f + 0.5f * Mathf.Sin(tTalk * TwoPi * 1.15f + _phase)) * _talkBlend;
                talkPitchDeg = (2.1f + 1.35f * Mathf.Sin(tTalk * TwoPi * 0.92f + _phase * 1.3f)) * _talkBlend;
                talkRollDeg = 1.1f * Mathf.Sin(tTalk * TwoPi * 0.54f + _phase * 1.7f) * _talkBlend;
                talkYawDeg = 2.6f * Mathf.Sin(tTalk * TwoPi * 0.68f + _phase * 0.7f) * _talkBlend;
            }

            float idleYawWeight = 1f - _focusBlend;
            float finalYawDeg = (CurrentYawOffsetDeg + idleYawDeg * idleYawWeight + talkYawDeg) * cullWeight;
            float finalPitchDeg = (idlePitchDeg + talkPitchDeg + greetingPitchDeg) * cullWeight;
            float finalRollDeg = (idleRollDeg + talkRollDeg) * cullWeight;

            float parentScaleX = 1f;
            float parentScaleY = 1f;
            if (_visualTransform.parent != null)
            {
                Vector3 ps = _visualTransform.parent.lossyScale;
                parentScaleX = Mathf.Max(0.1f, Mathf.Abs(ps.x));
                parentScaleY = Mathf.Max(0.1f, Mathf.Abs(ps.y));
            }

            Vector3 localShift = new Vector3(
                (lateralShift * cullWeight) / parentScaleX,
                ((verticalLift + talkBob) * cullWeight) / parentScaleY,
                0f);

            Quaternion yawRot = Quaternion.Euler(0f, finalYawDeg, 0f);
            Vector3 worldLikeOffset = yawRot * (_restLocalRot * localShift);

            _visualTransform.localPosition = _restLocalPos + worldLikeOffset;
            _visualTransform.localRotation = yawRot * _restLocalRot * Quaternion.Euler(finalPitchDeg, 0f, finalRollDeg);
        }

        private void OnDisable()
        {
            if (_hasCachedRest && _visualTransform != null)
                RestoreRestPose();
        }

        private void RestoreRestPose()
        {
            _visualTransform.localPosition = _restLocalPos;
            _visualTransform.localRotation = _restLocalRot;
            CurrentYawOffsetDeg = 0f;
            _talkBlend = 0f;
            _focusBlend = 0f;
            _greetingActive = false;
            _greetingElapsed = 0f;
        }

        private float ComputeRestWorldYaw()
        {
            Quaternion parentWorldRot = _visualTransform.parent != null
                ? _visualTransform.parent.rotation
                : Quaternion.identity;
            Vector3 restForward = parentWorldRot * (_restLocalRot * Vector3.forward);
            restForward.y = 0f;
            if (restForward.sqrMagnitude > 1e-6f)
                return Mathf.Atan2(restForward.x, restForward.z) * Mathf.Rad2Deg;

            return _baseYawDeg;
        }

        private static float EvaluateGreetingBell(float u)
        {
            if (u < GreetingPeakFraction)
            {
                float t = u / GreetingPeakFraction;
                return t * t * (3f - 2f * t);
            }

            float r = (1f - u) / (1f - GreetingPeakFraction);
            return r * r * (3f - 2f * r);
        }

        private static float GetGreetingPitchDeg(NpcIdlePersonality personality)
        {
            switch (personality)
            {
                case NpcIdlePersonality.Sentinel:
                    return 3.2f;
                case NpcIdlePersonality.Noble:
                    return 4.0f;
                case NpcIdlePersonality.Scholar:
                    return 5.0f;
                case NpcIdlePersonality.Alchemist:
                    return 5.5f;
                case NpcIdlePersonality.TavernKeeper:
                    return 6.8f;
                case NpcIdlePersonality.Merchant:
                    return 7.2f;
                default:
                    return 4.5f;
            }
        }

        private static void EvaluatePersonalityPose(
            NpcIdlePersonality personality,
            float animTime,
            float phase,
            float freqJitter,
            float heightScale,
            out float verticalLift,
            out float lateralShift,
            out float pitchDeg,
            out float rollDeg,
            out float yawDeg)
        {
            float t = animTime * freqJitter;

            switch (personality)
            {
                case NpcIdlePersonality.Sentinel:
                {
                    float w = t * TwoPi * 0.22f + phase;
                    float breath = Mathf.Sin(w);
                    verticalLift = 0.0025f * heightScale * (0.5f + 0.5f * breath);
                    lateralShift = 0.0020f * heightScale * Mathf.Sin(t * TwoPi * 0.11f + phase * 0.8f);
                    pitchDeg = -0.55f * breath;
                    rollDeg = 0.45f * Mathf.Sin(t * TwoPi * 0.11f + phase * 0.8f);
                    float scan = 0.82f * Mathf.Sin(t * TwoPi * 0.13f + phase) +
                                 0.18f * Mathf.Sin(t * TwoPi * 0.05f + phase * 1.4f);
                    yawDeg = Mathf.Clamp(scan * 7.0f, -7.0f, 7.0f);
                    break;
                }
                case NpcIdlePersonality.Scholar:
                {
                    float w = t * TwoPi * 0.28f + phase;
                    float doubleWave = 0.72f * Mathf.Sin(w) + 0.28f * Mathf.Sin(w * 2f + 0.45f);
                    verticalLift = 0.0032f * heightScale * Mathf.Clamp01(0.5f + 0.5f * doubleWave);
                    lateralShift = 0.0050f * heightScale * Mathf.Sin(t * TwoPi * 0.15f + phase * 1.1f);
                    float nod = Mathf.Sin(t * TwoPi * 0.19f + phase * 0.6f);
                    pitchDeg = 0.60f + 1.35f * nod + 0.75f * doubleWave;
                    rollDeg = 1.10f * Mathf.Sin(t * TwoPi * 0.15f + phase * 1.1f);
                    yawDeg = 2.2f * Mathf.Sin(t * TwoPi * 0.11f + phase * 0.9f);
                    break;
                }
                case NpcIdlePersonality.Merchant:
                {
                    float w = t * TwoPi * 0.36f + phase;
                    float breath = Mathf.Sin(w);
                    float shiftWave = Mathf.Sin(t * TwoPi * 0.22f + phase * 0.9f);
                    verticalLift = 0.0045f * heightScale * (0.5f + 0.5f * breath);
                    lateralShift = 0.0110f * heightScale * shiftWave;
                    pitchDeg = 0.50f + 1.15f * breath;
                    rollDeg = 2.10f * shiftWave;
                    yawDeg = 3.5f * Mathf.Sin(t * TwoPi * 0.18f + phase * 1.2f);
                    break;
                }
                case NpcIdlePersonality.Noble:
                {
                    float w = t * TwoPi * 0.20f + phase;
                    float breath = Mathf.Sin(w);
                    float sway = Mathf.Sin(t * TwoPi * 0.12f + phase * 0.7f);
                    verticalLift = 0.0028f * heightScale * (0.5f + 0.5f * breath);
                    lateralShift = 0.0045f * heightScale * sway;
                    pitchDeg = -0.35f + 0.60f * breath;
                    rollDeg = 1.05f * sway;
                    yawDeg = 1.8f * Mathf.Sin(t * TwoPi * 0.09f + phase * 1.3f);
                    break;
                }
                case NpcIdlePersonality.TavernKeeper:
                {
                    float w = t * TwoPi * 0.42f + phase;
                    float bob = Mathf.Sin(w);
                    float rock = Mathf.Sin(t * TwoPi * 0.28f + phase * 0.85f);
                    verticalLift = 0.0055f * heightScale * (0.5f + 0.5f * bob);
                    lateralShift = 0.0120f * heightScale * rock;
                    pitchDeg = 0.60f + 1.25f * bob;
                    rollDeg = 2.25f * rock;
                    yawDeg = 3.0f * Mathf.Sin(t * TwoPi * 0.21f + phase * 1.15f);
                    break;
                }
                case NpcIdlePersonality.Alchemist:
                {
                    float w = t * TwoPi * 0.31f + phase;
                    float microBreath = 0.78f * Mathf.Sin(w) + 0.22f * Mathf.Sin(w * 2.3f + 0.3f);
                    float sway = Mathf.Sin(t * TwoPi * 0.16f + phase * 1.05f);
                    verticalLift = 0.0030f * heightScale * Mathf.Clamp01(0.5f + 0.5f * microBreath);
                    lateralShift = 0.0045f * heightScale * sway;
                    float inspect = Mathf.Sin(t * TwoPi * 0.23f + phase * 0.5f);
                    pitchDeg = 1.40f + 1.00f * inspect + 0.65f * microBreath;
                    rollDeg = 0.95f * sway;
                    yawDeg = 2.4f * Mathf.Sin(t * TwoPi * 0.14f + phase * 1.25f);
                    break;
                }
                default:
                {
                    verticalLift = 0f;
                    lateralShift = 0f;
                    pitchDeg = 0f;
                    rollDeg = 0f;
                    yawDeg = 0f;
                    break;
                }
            }
        }

        private static uint ComputeStableHash(string value)
        {
            const uint fnvOffset = 2166136261u;
            const uint fnvPrime = 16777619u;

            uint hash = fnvOffset;
            if (string.IsNullOrEmpty(value))
                return hash;

            for (int i = 0; i < value.Length; i++)
            {
                char c = char.ToLowerInvariant(value[i]);
                if (char.IsWhiteSpace(c))
                    continue;
                hash ^= c;
                hash *= fnvPrime;
            }
            return hash;
        }

        private static bool ContainsAnyOrdinalIgnoreCase(string source, params string[] needles)
        {
            for (int i = 0; i < needles.Length; i++)
            {
                if (source.IndexOf(needles[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }
    }
}
