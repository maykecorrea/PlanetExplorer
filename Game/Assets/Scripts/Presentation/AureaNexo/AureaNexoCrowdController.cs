using System;
using System.Collections.Generic;
using PlanetDiscover.Core.World;
using UnityEngine;

namespace PlanetDiscover.Presentation.AureaNexo
{
    /// <summary>
    /// Driver procedural leve e expressivo para os 17 ossos de cada cidadão alienígena de Áurea-Nexo:
    /// - Passada natural sem escorregar os pés (frequência proporcional à velocidade);
    /// - Pulo/corrida alegre exclusiva para crianças em <see cref="AureaNexoCitizenState.PlayJog"/>;
    /// - Respiração suave, transferência de peso e olhar curioso em <see cref="AureaNexoCitizenState.IdleLookAround"/>;
    /// - Conversa realista: quem fala gesticula com mãos/antebraços e inclina levemente o tronco;
    ///   quem ouve balança a cabeça e acompanha a altura real dos olhos do parceiro (adulto olha p/ baixo p/ criança, criança olha p/ cima!).
    /// </summary>
    public sealed class AureaNexoCitizenRigDriver
    {
        private struct BoneRef
        {
            public Transform Tr;
            public Quaternion RestLocalRot;
            public Quaternion RestOffsetFromRoot;
            public Quaternion RestOffsetInv;
            public Vector3 RestLocalPos;
            public bool Valid;
        }

        private readonly Transform _root;
        private readonly bool _isChild;
        private readonly float _phaseSeed;

        private BoneRef _hips, _spine, _chest, _neck, _head;
        private BoneRef _uArmL, _fArmL, _handL;
        private BoneRef _uArmR, _fArmR, _handR;
        private BoneRef _thighL, _shinL, _footL;
        private BoneRef _thighR, _shinR, _footR;

        private float _blendWalk;
        private float _blendJog;
        private float _blendTalk;
        private float _blendListen;
        private float _curHeadYaw;
        private float _curHeadPitch;
        private readonly float _restArmOutDegL;
        private readonly float _restArmOutDegR;
        private readonly float _breathFreqHz;

        public int ValidBoneCount { get; private set; }

        public AureaNexoCitizenRigDriver(Transform root, bool isChild, float phaseSeed)
        {
            _root = root;
            _isChild = isChild;
            _phaseSeed = phaseSeed;

            float seedFrac = phaseSeed * 0.371f - Mathf.Floor(phaseSeed * 0.371f);
            _breathFreqHz = isChild ? Mathf.Lerp(0.30f, 0.34f, seedFrac) : Mathf.Lerp(0.26f, 0.31f, seedFrac);

            var byName = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || string.IsNullOrEmpty(t.name)) continue;
                if (!byName.ContainsKey(t.name))
                    byName[t.name] = t;
            }

            Quaternion invRoot = Quaternion.Inverse(root.rotation);
            BoneRef Bind(string name)
            {
                if (!byName.TryGetValue(name, out var tr) || tr == null)
                    return default;
                ValidBoneCount++;
                Quaternion rel = invRoot * tr.rotation;
                return new BoneRef
                {
                    Tr = tr,
                    RestLocalRot = tr.localRotation,
                    RestOffsetFromRoot = rel,
                    RestOffsetInv = Quaternion.Inverse(rel),
                    RestLocalPos = tr.localPosition,
                    Valid = true
                };
            }

            _hips = Bind("Hips");
            _spine = Bind("Spine");
            _chest = Bind("Chest");
            _neck = Bind("Neck");
            _head = Bind("Head");
            _uArmL = Bind("UpperArm_L");
            _fArmL = Bind("Forearm_L");
            _handL = Bind("Hand_L");
            _uArmR = Bind("UpperArm_R");
            _fArmR = Bind("Forearm_R");
            _handR = Bind("Hand_R");
            _thighL = Bind("Thigh_L");
            _shinL = Bind("Shin_L");
            _footL = Bind("Foot_L");
            _thighR = Bind("Thigh_R");
            _shinR = Bind("Shin_R");
            _footR = Bind("Foot_R");

            _restArmOutDegL = MeasureArmOutwardDeg(_uArmL, _fArmL, invRoot, isLeft: true);
            _restArmOutDegR = MeasureArmOutwardDeg(_uArmR, _fArmR, invRoot, isLeft: false);
        }

        private static float MeasureArmOutwardDeg(BoneRef upper, BoneRef forearm, Quaternion invRoot, bool isLeft)
        {
            if (!upper.Valid || !forearm.Valid) return 12f;
            Vector3 segRoot = invRoot * (forearm.Tr.position - upper.Tr.position);
            float down = -segRoot.y;
            if (down < 0.02f) return 12f;
            float outX = isLeft ? -segRoot.x : segRoot.x;
            return Mathf.Clamp(Mathf.Atan2(outX, down) * Mathf.Rad2Deg, -5f, 45f);
        }

        public void UpdatePose(AureaNexoCitizenAgent ag, float dt, float simTime)
        {
            UpdatePose(ag, dt, simTime, false);
        }

        public void UpdatePose(AureaNexoCitizenAgent ag, float dt, float simTime, bool snapBlend)
        {
            if (_root == null || ValidBoneCount == 0 || ag == null) return;

            float tMove = Mathf.Clamp01(ag.Speed / Mathf.Max(0.4f, ag.BaseWalkSpeed));
            bool isJog = ag.State == AureaNexoCitizenState.PlayJog && ag.Speed > 1.35f;
            bool isConv = ag.State == AureaNexoCitizenState.Conversing;

            float targetWalk = (tMove > 0.08f && !isJog) ? tMove : 0f;
            float targetJog = isJog ? 1f : 0f;
            float targetTalk = (isConv && ag.IsSpeaking) ? 1f : 0f;
            float targetListen = (isConv && !ag.IsSpeaking) ? 1f : 0f;

            float blendSpd = snapBlend ? 1f : Mathf.Clamp01(dt * 6.0f);
            _blendWalk = Mathf.Lerp(_blendWalk, targetWalk, blendSpd);
            _blendJog = Mathf.Lerp(_blendJog, targetJog, blendSpd);
            _blendTalk = Mathf.Lerp(_blendTalk, targetTalk, blendSpd);
            _blendListen = Mathf.Lerp(_blendListen, targetListen, blendSpd);

            float ph = ag.WalkCyclePhase;
            float breath = Mathf.Sin(simTime * (_breathFreqHz * Mathf.PI * 2f) + _phaseSeed);
            float loco = Mathf.Clamp01(_blendWalk + _blendJog);
            float conv = Mathf.Clamp01(_blendTalk + _blendListen);
            float idleWeight = Mathf.Clamp01(1f - loco - conv);

            // Quadril: 2x frequencia da passada (pico na passagem sobre a perna de apoio, vale no toque do calcanhar)
            float stride = Mathf.Sin(ph);
            float strideCos = Mathf.Cos(ph);
            float passingLift = Mathf.Cos(ph * 2f - 0.16f) * 0.5f + 0.5f;
            float bobAmp = (_isChild ? 0.028f : 0.032f) * _blendWalk + (_isChild ? 0.056f : 0.048f) * _blendJog;
            float hipBob = passingLift * bobAmp;

            // Ritmo alegre sutil de pequenos pulinhos para criancas em conversa/idle/corrida
            float kidBounceEnv = 0f;
            if (_isChild)
            {
                float burstGate = Mathf.Clamp01((Mathf.Sin(simTime * 0.92f + _phaseSeed * 2.3f) - 0.28f) * 2.2f);
                kidBounceEnv = burstGate * (_blendTalk * 0.85f + _blendListen * 0.45f + idleWeight * 0.35f);
                float kidHop = Mathf.Abs(Mathf.Sin(simTime * 5.2f + _phaseSeed)) * 0.022f * kidBounceEnv;
                hipBob += kidHop + (Mathf.Abs(stride) * 0.018f * _blendJog);
            }

            float idleSwayPhase = simTime * (_isChild ? 0.62f : 0.48f) + _phaseSeed * 1.7f;
            float idleSway = Mathf.Sin(idleSwayPhase) * 2.2f * idleWeight;
            float convSway = Mathf.Sin(simTime * 0.78f + _phaseSeed) * 1.3f * conv;
            // Em Unity LH (thumb +Z): +roll inclina o topo da pelve para -X (perna esquerda), -roll para +X (direita).
            float hipSwayRoll = strideCos * (2.4f * _blendWalk + 3.0f * _blendJog) + idleSway + convSway;
            float hipTwistYaw = stride * (5.0f * _blendWalk + 8.5f * _blendJog);
            float hipShiftX = (strideCos * (0.013f * _blendWalk + 0.015f * _blendJog))
                            - (Mathf.Sin(idleSwayPhase) * 0.012f * idleWeight);

            Quaternion hipsAcc = Quaternion.identity;
            if (_hips.Valid)
            {
                // Converte metros locais do personagem para o espaco real do pai (imune a escala de Arm_*)
                Vector3 localOffset = Vector3.up * hipBob + Vector3.right * hipShiftX;
                Vector3 deltaParent = _hips.Tr.parent != null
                    ? _hips.Tr.parent.InverseTransformVector(_root.TransformVector(localOffset))
                    : localOffset;
                _hips.Tr.localPosition = _hips.RestLocalPos + deltaParent;
                ApplyDeltaChained(_hips, Quaternion.identity, 0f, hipTwistYaw, hipSwayRoll, out hipsAcc);
            }

            // Pernas (Unity LH facing +Z: -X leva coxa/pe para FRENTE/+Z; +X flexiona joelho para TRAS/-Z)
            float legAmp = (_isChild ? 28f : 25f) * _blendWalk + (_isChild ? 40f : 36f) * _blendJog;
            float kneeSwingAmp = (_isChild ? 36f : 32f) * _blendWalk + (_isChild ? 58f : 50f) * _blendJog;

            float thighLPitch = -stride * legAmp;
            float thighRPitch = stride * legAmp;

            // Fase correta do joelho: dobra na fase de balanco (strideCos > 0 p/ esquerda), estende no apoio (strideCos < 0)
            float swingBendL = Mathf.Max(0f, strideCos * 0.80f + 0.20f);
            float swingBendR = Mathf.Max(0f, -strideCos * 0.80f + 0.20f);
            float cushionL = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(ph - 0.72f)), 4f) * (5f * _blendWalk + 11f * _blendJog);
            float cushionR = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(ph + Mathf.PI - 0.72f)), 4f) * (5f * _blendWalk + 11f * _blendJog);
            float kidKneeBounce = _isChild ? (Mathf.Abs(Mathf.Sin(simTime * 5.2f + _phaseSeed)) * 6.5f * kidBounceEnv) : 0f;

            float kneeLPitch = (swingBendL * kneeSwingAmp) + cushionL + (3.5f * loco) + kidKneeBounce;
            float kneeRPitch = (swingBendR * kneeSwingAmp) + cushionR + (3.5f * loco) + kidKneeBounce;

            // Tornozelo: dorsiflexao no ataque do calcanhar (stride > 0), plano no apoio, impulso no dedo (stride < 0)
            float footLPitch = (-kneeLPitch * 0.52f) + (stride * 9f * loco);
            float footRPitch = (-kneeRPitch * 0.52f) + (-stride * 9f * loco);

            // Contra-compensacao parcial da pelve nas coxas para os pes rastrearem retos sem abrir demais
            Quaternion hipLegCounter = Quaternion.Inverse(Quaternion.Slerp(Quaternion.identity, hipsAcc, 0.65f));
            ApplyRootDelta(_thighL, hipLegCounter * Quaternion.Euler(thighLPitch, 0f, 0f));
            ApplyDelta(_shinL, kneeLPitch, 0f, 0f);
            ApplyDelta(_footL, footLPitch, 0f, 0f);

            ApplyRootDelta(_thighR, hipLegCounter * Quaternion.Euler(thighRPitch, 0f, 0f));
            ApplyDelta(_shinR, kneeRPitch, 0f, 0f);
            ApplyDelta(_footR, footRPitch, 0f, 0f);

            // Tronco: inclinacao proporcional a velocidade (3..7 deg walk, 10..14 deg jog) + respiracao profunda + contra-torcao
            float walkLean = (3.0f + 4.0f * tMove) * _blendWalk;
            float jogLean = (10.0f + 4.0f * Mathf.Clamp01((ag.Speed - 1.35f) / 1.4f)) * _blendJog;
            float talkLean = _blendTalk * (3.5f + Mathf.Sin(simTime * 2.1f + _phaseSeed) * 2.0f)
                           + _blendListen * (1.8f + Mathf.Sin(simTime * 0.9f + _phaseSeed) * 0.8f);
            float talkYaw = _blendTalk * Mathf.Sin(simTime * 1.35f + _phaseSeed) * 5.2f;
            float talkShoulderTilt = _blendTalk * Mathf.Sin(simTime * 1.1f + _phaseSeed * 1.6f) * 3.0f
                                   + _blendListen * Mathf.Sin(simTime * 0.72f + _phaseSeed) * 2.0f;

            float idleLookRaw = (idleWeight > 0.02f && ag.LookAtWeight <= 0.02f)
                ? (ag.IdleScanAngleDeg + Mathf.Sin(simTime * 0.37f + _phaseSeed * 2.3f) * 14f)
                : 0f;
            float idleLookLeadYaw = idleLookRaw * idleWeight;

            float spinePitch = (walkLean + jogLean) * 0.55f + talkLean * 0.6f + breath * 1.2f;
            float spineYaw = -hipTwistYaw * 0.55f + talkYaw * 0.45f + idleLookLeadYaw * 0.14f;
            float spineRoll = -hipSwayRoll * 0.55f + talkShoulderTilt * 0.4f;

            float chestPitch = (walkLean + jogLean) * 0.45f + talkLean * 0.4f + breath * 2.1f;
            float chestYaw = -hipTwistYaw * 0.55f + talkYaw * 0.55f + idleLookLeadYaw * 0.22f;
            float chestRoll = -hipSwayRoll * 0.45f + talkShoulderTilt * 0.6f;

            ApplyDeltaChained(_spine, hipsAcc, spinePitch, spineYaw, spineRoll, out Quaternion spineAcc);
            ApplyDeltaChained(_chest, spineAcc, chestPitch, chestYaw, chestRoll, out Quaternion chestAcc);

            // Bracos: em Unity LH facing +Z, UpperArm_L fica em -X (abrir p/ fora = -Z roll)
            // e UpperArm_R fica em +X (abrir p/ fora = +Z roll).
            float armScale = Mathf.Clamp01(ag.Archetype.ArmSwingScale);
            float armWalkAmp = (24f * _blendWalk + 44f * _blendJog) * armScale;
            float leanArmGravityComp = -(walkLean + jogLean) * 0.45f * loco * armScale;
            float uArmLPitch = stride * armWalkAmp + leanArmGravityComp;
            float uArmRPitch = -stride * armWalkAmp + leanArmGravityComp;

            float fArmLPitch = -(14f * _blendWalk + 58f * _blendJog + Mathf.Max(0f, -stride) * (8f * _blendWalk + 16f * _blendJog)) * armScale;
            float fArmRPitch = -(14f * _blendWalk + 58f * _blendJog + Mathf.Max(0f, stride) * (8f * _blendWalk + 16f * _blendJog)) * armScale;

            // Respiracao alternada sutil nos bracos e mudanca gentil de postura das maos no idle
            float shiftWaveL = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(simTime * 0.78f + _phaseSeed * 1.9f)), 4f) * idleWeight;
            float shiftWaveR = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(simTime * 0.71f + _phaseSeed * 1.9f + 2.6f)), 4f) * idleWeight;
            uArmLPitch += (breath * 2.2f + Mathf.Sin(simTime * 0.72f + _phaseSeed) * 3.0f - 4.0f * shiftWaveL) * idleWeight * armScale;
            uArmRPitch += (breath * 2.2f + Mathf.Sin(simTime * 0.68f + _phaseSeed + 2.1f) * 3.0f - 4.0f * shiftWaveR) * idleWeight * armScale;
            fArmLPitch += -(6f + 2.4f * breath + 11f * shiftWaveL) * idleWeight * armScale;
            fArmRPitch += -(6f + 2.4f * breath + 11f * shiftWaveR) * idleWeight * armScale;

            // Gestos de fala alternados (mao direita, esquerda e enfase com ambas)
            float turnWave = Mathf.Sin(simTime * 1.15f + _phaseSeed * 0.9f);
            float empR = Mathf.Clamp01(0.50f + 0.50f * turnWave) * Mathf.Clamp01(0.42f + 0.58f * Mathf.Sin(simTime * 2.55f + _phaseSeed * 1.3f));
            float empL = Mathf.Clamp01(0.50f - 0.50f * turnWave) * Mathf.Clamp01(0.42f + 0.58f * Mathf.Sin(simTime * 2.25f + _phaseSeed * 0.8f + 1.5f));
            float bothWave = Mathf.Clamp01(Mathf.Sin(simTime * 0.85f + _phaseSeed * 2.4f)) * 0.45f;
            float gR = Mathf.Clamp01(empR + bothWave);
            float gL = Mathf.Clamp01(empL + bothWave);
            float gB = Mathf.Sin(simTime * 1.75f + _phaseSeed * 2.1f);

            uArmRPitch += (_blendTalk * (-20f - 24f * gR) + _blendListen * (-8f + 3f * breath)) * armScale;
            fArmRPitch += (_blendTalk * (-36f - 30f * gR) + _blendListen * (-16f - 4f * breath)) * armScale;
            float uArmRRoll = (_blendTalk * (7f + 9f * gR + 3f * gB) + _blendListen * (2.5f + 1.5f * breath) + (3.5f * loco + 2.0f * _blendJog) + breath * 1.4f * (1f - loco)) * armScale;
            float uArmRYaw = (_blendTalk * (-8f - 14f * gR)) * armScale;

            uArmLPitch += (_blendTalk * (-18f - 22f * gL) + _blendListen * (-7f - 3f * breath)) * armScale;
            fArmLPitch += (_blendTalk * (-32f - 28f * gL) + _blendListen * (-15f - 3.5f * breath)) * armScale;
            float uArmLRoll = (_blendTalk * (-7f - 8f * gL - 3f * gB) + _blendListen * (-2.5f - 1.5f * breath) - (3.5f * loco + 2.0f * _blendJog) - breath * 1.4f * (1f - loco)) * armScale;
            float uArmLYaw = (_blendTalk * (8f + 14f * gL)) * armScale;

            // Abertura natural de repouso (sempre p/ fora claro do tronco/casaco; relaxa A-poses muito abertas)
            float restDrop = ag.Archetype.ArmRestDropDeg;
            float targetOutL = restDrop > 0.1f ? Mathf.Clamp(restDrop, 12f, 18f) : _restArmOutDegL;
            float targetOutR = restDrop > 0.1f ? Mathf.Clamp(restDrop, 12f, 18f) : _restArmOutDegR;
            float outRollL = Mathf.Clamp(targetOutL - _restArmOutDegL, -4f, 16f);
            float outRollR = Mathf.Clamp(targetOutR - _restArmOutDegR, -4f, 16f);

            ApplyDelta(_uArmL, uArmLPitch, uArmLYaw, -outRollL + uArmLRoll);
            ApplyDelta(_fArmL, fArmLPitch, (_blendTalk * 12f * gL + 6f * shiftWaveL) * armScale, 0f);
            ApplyDelta(_handL, (_blendTalk * (-12f * gL + 6f * gB) - 6f * shiftWaveL) * armScale, (_blendTalk * 14f * gL + 8f * shiftWaveL) * armScale, 0f);

            ApplyDelta(_uArmR, uArmRPitch, uArmRYaw, outRollR + uArmRRoll);
            ApplyDelta(_fArmR, fArmRPitch, (_blendTalk * -12f * gR - 6f * shiftWaveR) * armScale, 0f);
            ApplyDelta(_handR, (_blendTalk * (-12f * gR - 6f * gB) - 6f * shiftWaveR) * armScale, (_blendTalk * -14f * gR - 8f * shiftWaveR) * armScale, 0f);

            // Cabeca e Pescoco: olhar natural com lideranca de altura dos olhos + estabilizacao sobre tronco
            float targetYaw = 0f;
            float targetPitch = 0f;
            if (ag.LookAtWeight > 0.02f)
            {
                Vector3 headWorld = _head.Valid ? _head.Tr.position : (_root.position + Vector3.up * ag.EyeHeightMeters);
                Vector3 toTarget = new Vector3(ag.LookAtWorldX, ag.LookAtWorldY, ag.LookAtWorldZ) - headWorld;
                if (toTarget.sqrMagnitude > 0.04f)
                {
                    Vector3 localDir = _root.InverseTransformDirection(toTarget.normalized);
                    float rawYaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
                    float rawPitch = -Mathf.Asin(Mathf.Clamp(localDir.y, -0.8f, 0.8f)) * Mathf.Rad2Deg;
                    targetYaw = Mathf.Clamp(rawYaw, -55f, 55f) * ag.LookAtWeight;
                    targetPitch = Mathf.Clamp(rawPitch, -28f, 28f) * ag.LookAtWeight;
                }
            }
            else if (ag.State == AureaNexoCitizenState.IdleLookAround)
            {
                targetYaw = ag.IdleScanAngleDeg + Mathf.Sin(simTime * 0.37f + _phaseSeed * 2.3f) * 14f;
                targetPitch = -4.5f + Mathf.Sin(simTime * 0.52f + _phaseSeed * 1.7f) * 9.5f;
            }
            else if (loco > 0.1f)
            {
                targetYaw = Mathf.Sin(simTime * 0.42f + _phaseSeed * 1.9f) * 6.5f * loco;
                targetPitch = -1.8f * loco;
            }

            float nod = _blendListen * (Mathf.Max(0f, Mathf.Sin(simTime * 2.9f + _phaseSeed)) * 7.5f)
                      + _blendTalk * (Mathf.Sin(simTime * 3.6f + _phaseSeed * 1.4f) * 3.8f)
                      + (_isChild ? kidBounceEnv * -3.5f : 0f);
            float headTilt = _blendListen * Mathf.Sin(simTime * 0.85f + _phaseSeed) * 6.0f
                           + _blendTalk * Mathf.Cos(simTime * 1.35f + _phaseSeed) * 4.0f
                           + idleWeight * Mathf.Sin(simTime * 0.41f + _phaseSeed) * 2.5f;

            float headLerp = snapBlend ? 1f : Mathf.Clamp01(dt * 4.8f);
            _curHeadYaw = Mathf.Lerp(_curHeadYaw, targetYaw, headLerp);
            _curHeadPitch = Mathf.Lerp(_curHeadPitch, targetPitch + nod, headLerp);

            // Contra-estabiliza a maioria da inclinacao/torcao do tronco para manter a cabeca serena e firme
            Quaternion desiredHeadRootDelta = Quaternion.Euler(_curHeadPitch, _curHeadYaw, headTilt);
            float stabFactor = Mathf.Lerp(0.72f, 0.88f, loco);
            Quaternion stabChest = Quaternion.Slerp(Quaternion.identity, chestAcc, stabFactor);
            Quaternion neckHeadDelta = Quaternion.Inverse(stabChest) * desiredHeadRootDelta;
            Quaternion neckDelta = Quaternion.Slerp(Quaternion.identity, neckHeadDelta, 0.38f);
            Quaternion headDelta = Quaternion.Inverse(neckDelta) * neckHeadDelta;

            ApplyRootDelta(_neck, neckDelta);
            ApplyRootDelta(_head, headDelta);
        }

        private static void ApplyDelta(BoneRef b, float rootPitchDeg, float rootYawDeg, float rootRollDeg)
        {
            if (!b.Valid) return;
            ApplyRootDelta(b, Quaternion.Euler(rootPitchDeg, rootYawDeg, rootRollDeg));
        }

        private static void ApplyDeltaChained(
            BoneRef b,
            Quaternion parentAccumDelta,
            float rootPitchDeg,
            float rootYawDeg,
            float rootRollDeg,
            out Quaternion outAccumDelta)
        {
            Quaternion localRootDelta = Quaternion.Euler(rootPitchDeg, rootYawDeg, rootRollDeg);
            outAccumDelta = parentAccumDelta * localRootDelta;
            if (!b.Valid) return;
            ApplyRootDelta(b, localRootDelta);
        }

        private static void ApplyRootDelta(BoneRef b, Quaternion rootDelta)
        {
            if (!b.Valid) return;
            // Sempre deriva de RestLocalRot (zero deriva acumulada entre frames) e respeita a cadeia pai em espaco root
            Quaternion localDelta = b.RestOffsetInv * rootDelta * b.RestOffsetFromRoot;
            b.Tr.localRotation = b.RestLocalRot * localDelta;
        }
    }

    /// <summary>
    /// Controlador de multidão viva de <b>Áurea-Nexo</b>:
    /// instancia os 9 modelos 3D PBR únicos (5 crianças alienígenas + 4 cidadãs alienígenas) distribuídos
    /// organicamente por todos os distritos da cidade, dirigidos por <see cref="AureaNexoCrowdRules"/>.
    /// Zero prompts [F] (não interfere no InteractableVisualGuard nem polui o HUD).
    /// </summary>
    public sealed class AureaNexoCrowdController : MonoBehaviour
    {
        private sealed class CitizenRuntimeView
        {
            public AureaNexoCitizenAgent Agent;
            public Transform Root;
            public AureaNexoCitizenRigDriver RigDriver;
            public float FarUpdateAccum;
        }

        private readonly List<AureaNexoCrowdWaypoint> _nodes = AureaNexoCrowdRules.BuildWaypointGraph();
        private readonly List<AureaNexoCitizenAgent> _agents = new List<AureaNexoCitizenAgent>();
        private readonly List<CitizenRuntimeView> _views = new List<CitizenRuntimeView>();
        private readonly List<Transform> _bodyTransforms = new List<Transform>();

        private float _simTime;
        private bool _initialized;

        public IReadOnlyList<Transform> BodyTransforms => _bodyTransforms;
        public int CitizenCount => _views.Count;

        public void Initialize(AureaNexoAssetSlotLoader loader)
        {
            if (_initialized) return;
            _initialized = true;

            _agents.Clear();
            _views.Clear();
            _bodyTransforms.Clear();

            var loadedPrefabs = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
            foreach (var arch in AureaNexoCrowdRules.Archetypes)
            {
                if (!loadedPrefabs.ContainsKey(arch.AssetFileName))
                    loadedPrefabs[arch.AssetFileName] = Resources.Load<GameObject>(arch.ResourcePath);
            }

            var spawned = AureaNexoCrowdRules.CreateAgents();
            int realCount = 0;
            int incompleteRigCount = 0;
            string firstIncompleteInfo = null;

            for (int i = 0; i < spawned.Count; i++)
            {
                var ag = spawned[i];
                loadedPrefabs.TryGetValue(ag.Archetype.AssetFileName, out var prefab);
                if (prefab == null)
                {
                    Debug.LogWarning($"[AureaNexoCrowd] Prefab 3D ausente em Resources: {ag.Archetype.ResourcePath}");
                    continue;
                }

                var citizenRoot = new GameObject(ag.Spec.CitizenId);
                citizenRoot.transform.SetParent(transform, false);
                citizenRoot.transform.position = new Vector3(ag.X, ag.Y, ag.Z);
                citizenRoot.transform.rotation = Quaternion.Euler(0f, ag.YawDeg, 0f);
                citizenRoot.transform.localScale = Vector3.one * ag.Spec.ScaleJitter;

                var model = Instantiate(prefab, citizenRoot.transform);
                model.name = ag.Archetype.AssetFileName;
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;

                if (loader != null)
                    loader.ApplyAssetMaterials(model, ag.Archetype.AssetFileName);

                ClampMirrorBlackFallbackMaterials(model);

                // Mantem sombra suave realista sem poluir batching estatico
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    r.receiveShadows = true;
                }

                var rigDriver = new AureaNexoCitizenRigDriver(citizenRoot.transform, ag.Archetype.IsChild, ag.Spec.PhaseSeed);
                if (rigDriver.ValidBoneCount < 17)
                {
                    incompleteRigCount++;
                    if (firstIncompleteInfo == null)
                        firstIncompleteInfo = $"{ag.Spec.CitizenId} ({ag.Archetype.AssetFileName}: {rigDriver.ValidBoneCount}/17)";
                }

                // Aplica blend completo (1f) imediatamente para evitar qualquer cidadao em A-pose no frame 0
                rigDriver.UpdatePose(ag, 0f, ag.Spec.PhaseSeed, true);

                _agents.Add(ag);
                _views.Add(new CitizenRuntimeView
                {
                    Agent = ag,
                    Root = citizenRoot.transform,
                    RigDriver = rigDriver
                });
                _bodyTransforms.Add(citizenRoot.transform);
                realCount++;
            }

            if (incompleteRigCount > 0)
            {
                Debug.LogWarning($"[AureaNexoCrowd] {incompleteRigCount} cidadao(s) carregado(s) com rig incompleto (<17 ossos); primeiro: {firstIncompleteInfo}.");
            }

            Debug.Log($"[AureaNexoCrowd] {realCount} cidadaos vivos ativos (9 arquetipos unicos: 5 criancas + 4 cidadas alienigenas) em todos os distritos.");
        }

        private static void ClampMirrorBlackFallbackMaterials(GameObject model)
        {
            if (model == null) return;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (mats == null) continue;
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null) continue;
                    bool hasMetTex = mat.HasProperty("_MetallicGlossMap") && mat.GetTexture("_MetallicGlossMap") != null;
                    if (hasMetTex) continue;

                    float met = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0f;
                    float sm = mat.HasProperty("_Smoothness")
                        ? mat.GetFloat("_Smoothness")
                        : (mat.HasProperty("_Glossiness") ? mat.GetFloat("_Glossiness") : 0f);
                    if (met >= 0.9f && sm >= 0.9f)
                    {
                        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.08f);
                        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.32f);
                        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.32f);
                    }
                }
            }
        }

        public void SetCrowdVisible(bool visible)
        {
            if (gameObject.activeSelf != visible)
                gameObject.SetActive(visible);
        }

        public void TickCrowd(float dt, Transform heroActor, Camera mainCamera)
        {
            if (!_initialized || !gameObject.activeInHierarchy || _views.Count == 0) return;
            dt = Mathf.Min(0.05f, Mathf.Max(0f, dt));
            _simTime += dt;

            bool hasHero = heroActor != null && heroActor.gameObject.activeInHierarchy;
            Vector3 hp = hasHero ? heroActor.position : Vector3.zero;
            AureaNexoCrowdRules.StepSimulation(_agents, _nodes, dt, _simTime, hasHero, hp.x, hp.y, hp.z);

            Vector3 camPos = mainCamera != null ? mainCamera.transform.position : hp;
            const float NearRigDistSq = 48f * 48f;
            const float MidRigDistSq = 110f * 110f;
            const float MidUpdateInterval = 0.05f; // 20 Hz entre 48m..110m
            const float FarUpdateInterval = 0.10f; // 10 Hz alem de 110m
            float rotT = dt > 0f ? (1f - Mathf.Exp(-14f * dt)) : 0f;

            for (int i = 0; i < _views.Count; i++)
            {
                var v = _views[i];
                if (v.Root == null) continue;
                var ag = v.Agent;
                Vector3 pos = new Vector3(ag.X, ag.Y, ag.Z);
                v.Root.position = pos;
                if (rotT > 0f)
                    v.Root.rotation = Quaternion.Slerp(v.Root.rotation, Quaternion.Euler(0f, ag.YawDeg, 0f), rotT);

                float distSq = (pos - camPos).sqrMagnitude;
                if (distSq <= NearRigDistSq)
                {
                    v.FarUpdateAccum = 0f;
                    v.RigDriver.UpdatePose(ag, dt, _simTime);
                }
                else
                {
                    float interval = distSq <= MidRigDistSq ? MidUpdateInterval : FarUpdateInterval;
                    v.FarUpdateAccum += dt;
                    if (v.FarUpdateAccum >= interval)
                    {
                        v.RigDriver.UpdatePose(ag, v.FarUpdateAccum, _simTime);
                        v.FarUpdateAccum = 0f;
                    }
                }
            }
        }
    }
}
