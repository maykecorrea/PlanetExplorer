using System;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    public enum AnatomicalHandGripMode
    {
        RelaxedHuman = 0,
        WeaponPowerGrip = 1,
        ShieldGrip = 2,
        CombatFist = 3
    }

    /// <summary>
    /// Matemática pura de biomecânica humana para braços, punhos e dedos (testável em EditMode):
    /// - Decomposição Swing-Twist (elimina torção "candy-wrapper" no punho redistribuindo pronação/supinação ao antebraço);
    /// - Cálculo automático do eixo palmar de flexão de qualquer dedo em qualquer rig Humanoid (independente do bone roll);
    /// - Perfis fisiológicos graduados de curvatura para empunhadura de arma, escudo, punho de combate e mão relaxada natural.
    /// </summary>
    public static class AnatomicalArmMath
    {
        public struct FingerCurlProfile
        {
            public float ProximalDeg;
            public float IntermediateDeg;
            public float DistalDeg;

            public FingerCurlProfile(float p, float i, float d)
            {
                ProximalDeg = p;
                IntermediateDeg = i;
                DistalDeg = d;
            }
        }

        /// <summary>Decompõe <paramref name="q"/> em Swing * Twist em torno de <paramref name="twistAxis"/> (unitário).</summary>
        public static void DecomposeSwingTwist(Quaternion q, Vector3 twistAxis, out Quaternion swing, out Quaternion twist)
        {
            if (twistAxis.sqrMagnitude < 1e-6f)
            {
                swing = q;
                twist = Quaternion.identity;
                return;
            }
            twistAxis.Normalize();
            Vector3 ra = new Vector3(q.x, q.y, q.z);
            Vector3 proj = Vector3.Project(ra, twistAxis);
            twist = new Quaternion(proj.x, proj.y, proj.z, q.w);
            float mag = Mathf.Sqrt(twist.x * twist.x + twist.y * twist.y + twist.z * twist.z + twist.w * twist.w);
            if (mag < 1e-6f)
                twist = Quaternion.identity;
            else
                twist = new Quaternion(twist.x / mag, twist.y / mag, twist.z / mag, twist.w / mag);

            swing = q * Quaternion.Inverse(twist);
        }

        /// <summary>Ângulo assinalado (graus, -180..180) de uma rotação pura em torno de <paramref name="axis"/>.</summary>
        public static float SignedTwistAngleDegrees(Quaternion twist, Vector3 axis)
        {
            twist.ToAngleAxis(out float angle, out Vector3 rotAxis);
            if (angle > 180f) angle -= 360f;
            if (Vector3.Dot(rotAxis, axis) < 0f) angle = -angle;
            return angle;
        }

        /// <summary>Limita a inclinação (swing) do punho a um cone fisiológico sem travar movimentos expressivos de golpe.</summary>
        public static Quaternion ClampSwingAngle(Quaternion swing, float maxSwingDeg)
        {
            float angle = Quaternion.Angle(Quaternion.identity, swing);
            if (angle <= maxSwingDeg || angle < 1e-4f) return swing;
            return Quaternion.Slerp(Quaternion.identity, swing, maxSwingDeg / angle);
        }

        /// <summary>
        /// Direção palmar unitária (para dentro da palma) a partir do vetor longitudinal do dedo médio
        /// e do vetor transversal Indicador -> Mindinho (sistema Left-Handed da Unity).
        /// </summary>
        public static Vector3 ComputePalmarDirection(Vector3 fingerDir, Vector3 indexToPinkyDir, bool isLeftHand)
        {
            Vector3 c = isLeftHand
                ? Vector3.Cross(fingerDir, indexToPinkyDir)
                : Vector3.Cross(indexToPinkyDir, fingerDir);
            return c.sqrMagnitude > 1e-6f ? c.normalized : Vector3.down;
        }

        /// <summary>
        /// Eixo de rotação local que dobra uma falange (<paramref name="boneDirLocal"/>) em direção à palma
        /// (<paramref name="palmarDirLocal"/>) por um ângulo POSITIVO em coordenadas Left-Handed da Unity.
        /// </summary>
        public static Vector3 ComputeFingerCurlAxisLocal(Vector3 boneDirLocal, Vector3 palmarDirLocal)
        {
            Vector3 ax = Vector3.Cross(boneDirLocal, palmarDirLocal);
            return ax.sqrMagnitude > 1e-6f ? ax.normalized : Vector3.right;
        }

        /// <summary>
        /// Ângulos fisiológicos graduados (proximal/medial/distal) para dedo 0=Polegar, 1=Indicador, 2=Médio, 3=Anelar, 4=Mindinho.
        /// Em uma mão humana real, a curvatura cresce progressivamente do indicador até o mindinho (cascata tendínea natural).
        /// </summary>
        public static FingerCurlProfile GetFingerCurlProfile(AnatomicalHandGripMode mode, int fingerIndex0To4)
        {
            switch (mode)
            {
                case AnatomicalHandGripMode.WeaponPowerGrip:
                    switch (fingerIndex0To4)
                    {
                        case 0: return new FingerCurlProfile(40f, 38f, 28f); // Polegar em oposição fechando o cabo
                        case 1: return new FingerCurlProfile(68f, 82f, 52f); // Indicador firme no guarda-mão
                        case 2: return new FingerCurlProfile(74f, 88f, 56f); // Médio abraçando o cabo
                        case 3: return new FingerCurlProfile(78f, 92f, 60f); // Anelar
                        default: return new FingerCurlProfile(82f, 94f, 62f); // Mindinho
                    }
                case AnatomicalHandGripMode.ShieldGrip:
                    switch (fingerIndex0To4)
                    {
                        case 0: return new FingerCurlProfile(32f, 28f, 20f);
                        case 1: return new FingerCurlProfile(56f, 66f, 40f);
                        case 2: return new FingerCurlProfile(64f, 74f, 44f);
                        case 3: return new FingerCurlProfile(68f, 78f, 48f);
                        default: return new FingerCurlProfile(72f, 80f, 50f);
                    }
                case AnatomicalHandGripMode.CombatFist:
                    switch (fingerIndex0To4)
                    {
                        case 0: return new FingerCurlProfile(42f, 44f, 30f);
                        case 1: return new FingerCurlProfile(82f, 92f, 62f);
                        case 2: return new FingerCurlProfile(86f, 96f, 66f);
                        case 3: return new FingerCurlProfile(88f, 98f, 68f);
                        default: return new FingerCurlProfile(90f, 98f, 70f);
                    }
                default: // RelaxedHuman — cascata tendínea humana natural (nunca mão espalmada rígida!)
                    switch (fingerIndex0To4)
                    {
                        case 0: return new FingerCurlProfile(14f, 12f,  8f);
                        case 1: return new FingerCurlProfile(16f, 20f, 11f);
                        case 2: return new FingerCurlProfile(23f, 29f, 15f);
                        case 3: return new FingerCurlProfile(31f, 37f, 19f);
                        default: return new FingerCurlProfile(39f, 45f, 23f);
                    }
            }
        }
    }

    /// <summary>
    /// Camada AAA de ergonomia anatômica em runtime para braços, cotovelos, punhos e mãos de qualquer personagem Humanoid:
    /// 1) Empunhadura realista dos 5 dedos ao redor do cabo da espada/cajado/escudo e cascata relaxada viva na mão livre;
    /// 2) Distribuição anatômica de torção rádio-ulna (elimina o esmagamento "candy-wrapper" no punho/bracelete);
    /// 3) Proteção fisiológica de punho quebrado e hiperextensão de cotovelo em idle/locomoção (liberada durante golpes).
    /// Zero alocações por frame.
    /// </summary>
    public sealed class HumanoidAnatomicalHandAndArmPose
    {
        private sealed class PhalanxRig
        {
            public Transform Bone;
            public Quaternion BindLocalRot;
            public Vector3 CurlAxisLocal;
        }

        private sealed class FingerChain
        {
            public int FingerIndex; // 0=Thumb, 1=Index, 2=Middle, 3=Ring, 4=Pinky
            public PhalanxRig Proximal;
            public PhalanxRig Intermediate;
            public PhalanxRig Distal;
        }

        private sealed class ArmRig
        {
            public bool IsLeft;
            public Transform UpperArm;
            public Transform ForeArm;
            public Transform Hand;
            public Quaternion ForeArmBindRot;
            public Quaternion HandBindRot;
            public Vector3 ForeArmAxisLocal;
            public Vector3 HandAxisLocal;
            public readonly FingerChain[] Fingers = new FingerChain[5];
            public bool HasAnyFingerBone;
            public float CurrentGripWeight;
            public AnatomicalHandGripMode LastGripMode = AnatomicalHandGripMode.RelaxedHuman;
            public bool HasLastWrittenArmPose;
            public Quaternion LastWrittenHandLocalRot;
            public Quaternion LastWrittenForeArmLocalRot;
            public Quaternion LastBaseForeArmLocalRot;
            public float LastAppliedForeArmShareDeg;
        }

        private readonly Animator _animator;
        private CharacterWeaponAttachmentController _weapons;
        private readonly ArmRig _left = new ArmRig { IsLeft = true };
        private readonly ArmRig _right = new ArmRig { IsLeft = false };
        private bool _initialized;
        private float _breathTime;

        private static readonly HumanBodyBones[,] LeftFingerBones =
        {
            { HumanBodyBones.LeftThumbProximal,  HumanBodyBones.LeftThumbIntermediate,  HumanBodyBones.LeftThumbDistal },
            { HumanBodyBones.LeftIndexProximal,  HumanBodyBones.LeftIndexIntermediate,  HumanBodyBones.LeftIndexDistal },
            { HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal },
            { HumanBodyBones.LeftRingProximal,   HumanBodyBones.LeftRingIntermediate,   HumanBodyBones.LeftRingDistal },
            { HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal },
        };

        private static readonly HumanBodyBones[,] RightFingerBones =
        {
            { HumanBodyBones.RightThumbProximal,  HumanBodyBones.RightThumbIntermediate,  HumanBodyBones.RightThumbDistal },
            { HumanBodyBones.RightIndexProximal,  HumanBodyBones.RightIndexIntermediate,  HumanBodyBones.RightIndexDistal },
            { HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal },
            { HumanBodyBones.RightRingProximal,   HumanBodyBones.RightRingIntermediate,   HumanBodyBones.RightRingDistal },
            { HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal },
        };

        private static readonly string[] MixamoFingerNames = { "Thumb", "Index", "Middle", "Ring", "Pinky" };

        public HumanoidAnatomicalHandAndArmPose(Animator animator, CharacterWeaponAttachmentController weapons)
        {
            _animator = animator;
            _weapons = weapons;
        }

        public Animator BoundAnimator => _animator;

        public void SetWeaponController(CharacterWeaponAttachmentController weapons)
        {
            if (weapons != null) _weapons = weapons;
        }

        public bool IsReady => _initialized && (_left.Hand != null || _right.Hand != null);

        public void EnsureInitialized()
        {
            if (_initialized || _animator == null) return;
            _initialized = true;

            ResolveArmRig(_left, isLeft: true);
            ResolveArmRig(_right, isLeft: false);
        }

        /// <summary>
        /// Chamado no LateUpdate do <see cref="HeroAnimationController"/> após o Animator avaliar o frame.
        /// Quando <paramref name="preserveUnarmedHands"/> é true (idle oficial puro por gênero ou idle autorado <c>PureClipIdle</c>),
        /// mãos livres sem arma/escudo preservam 100% a captura original Mixamo/autorada sem torção extra no antebraço/punho ou dobra adicional nos dedos;
        /// mãos empunhando arma ou escudo continuam recebendo ergonomia e empunhadura normalmente.
        /// </summary>
        public void ApplyLateUpdate(bool isFreeSwingAction, bool isDead, float dt, bool preserveUnarmedHands = false)
        {
            if (isDead || _animator == null) return;
            if (!_initialized) EnsureInitialized();

            _breathTime += Mathf.Clamp(dt, 0.001f, 0.05f);

            AnatomicalHandGripMode rightMode = ResolveHandGripMode(isLeft: false, isFreeSwingAction);
            AnatomicalHandGripMode leftMode = ResolveHandGripMode(isLeft: true, isFreeSwingAction);

            if (!preserveUnarmedHands || rightMode != AnatomicalHandGripMode.RelaxedHuman)
            {
                ApplyArmErgonomics(_right, isFreeSwingAction);
                ApplyFingerPose(_right, rightMode, dt);
            }
            if (!preserveUnarmedHands || leftMode != AnatomicalHandGripMode.RelaxedHuman)
            {
                ApplyArmErgonomics(_left, isFreeSwingAction);
                ApplyFingerPose(_left, leftMode, dt);
            }
        }

        private AnatomicalHandGripMode ResolveHandGripMode(bool isLeft, bool isFreeSwingAction)
        {
            if (_weapons != null)
            {
                if (!isLeft && _weapons.IsRightWeaponDrawnInHand)
                    return AnatomicalHandGripMode.WeaponPowerGrip;

                if (isLeft && _weapons.IsLeftWeaponDrawnInHand)
                {
                    bool isShield = _weapons.ActiveLeftIsShield
                        || (_weapons.LeftHandWeaponOrShield != null && _weapons.LeftHandWeaponOrShield.name.IndexOf("Shield", StringComparison.OrdinalIgnoreCase) >= 0);
                    return isShield ? AnatomicalHandGripMode.ShieldGrip : AnatomicalHandGripMode.WeaponPowerGrip;
                }
            }

            return isFreeSwingAction ? AnatomicalHandGripMode.CombatFist : AnatomicalHandGripMode.RelaxedHuman;
        }

        private void ApplyArmErgonomics(ArmRig arm, bool isFreeSwingAction)
        {
            if (arm.Hand == null || arm.ForeArm == null) return;

            bool handUnchanged = arm.HasLastWrittenArmPose
                && Quaternion.Angle(arm.Hand.localRotation, arm.LastWrittenHandLocalRot) < 0.01f;
            bool foreArmUnchanged = arm.HasLastWrittenArmPose
                && Quaternion.Angle(arm.ForeArm.localRotation, arm.LastWrittenForeArmLocalRot) < 0.01f;

            // Idempotência: se o Animator não reavaliou os ossos desde a última escrita (ex.: pause/manual render),
            // evita multiplicar rotação incremental no antebraço repetidamente.
            if (handUnchanged && foreArmUnchanged)
            {
                return;
            }

            Quaternion baseForeArmRot = foreArmUnchanged
                ? arm.LastBaseForeArmLocalRot
                : arm.ForeArm.localRotation;

            // 1) Decompõe a rotação do punho (relativa ao bind pose) em Swing + Twist axial
            Quaternion relHand = Quaternion.Inverse(arm.HandBindRot) * arm.Hand.localRotation;
            AnatomicalArmMath.DecomposeSwingTwist(relHand, arm.HandAxisLocal, out Quaternion handSwing, out Quaternion handTwist);

            // 2) Redistribuição anatômica Rádio-Ulna: compartilha excesso de torção axial do punho com o antebraço
            //    (evita punho/bracelete esmagado em espiral "candy-wrapper"!).
            float twistDeg = AnatomicalArmMath.SignedTwistAngleDegrees(handTwist, arm.HandAxisLocal);
            float maxWristTwist = isFreeSwingAction ? 62f : 26f;
            float appliedForeArmShare = 0f;
            if (handUnchanged)
            {
                // Se o Animator não reavaliou a mão neste frame, mantém o share já aplicado em vez de drenar o twist
                appliedForeArmShare = arm.LastAppliedForeArmShareDeg;
                float clampedTwist = Mathf.Clamp(twistDeg, -maxWristTwist, maxWristTwist);
                handTwist = Quaternion.AngleAxis(clampedTwist, arm.HandAxisLocal);
            }
            else if (Mathf.Abs(twistDeg) > 12f)
            {
                float shareToForearm = Mathf.Clamp(twistDeg * 0.34f, -24f, 24f);
                float remainWrist = Mathf.Clamp(twistDeg - shareToForearm, -maxWristTwist, maxWristTwist);
                handTwist = Quaternion.AngleAxis(remainWrist, arm.HandAxisLocal);
                appliedForeArmShare = shareToForearm;

                // Conjuga o swing pela fração transferida ao antebraço para manter o plano de flexão estável
                Quaternion foreDeltaInHand = Quaternion.AngleAxis(shareToForearm, arm.HandAxisLocal);
                handSwing = Quaternion.Inverse(foreDeltaInHand) * handSwing * foreDeltaInHand;
            }

            // Aplica a torção compartilhada sempre sobre a rotação base (sem acumular em ForeArm não reavaliado)
            if (Mathf.Abs(appliedForeArmShare) > 1e-4f)
            {
                arm.ForeArm.localRotation = baseForeArmRot * Quaternion.AngleAxis(appliedForeArmShare, arm.ForeArmAxisLocal);
            }
            else if (foreArmUnchanged && Mathf.Abs(arm.LastAppliedForeArmShareDeg) > 1e-4f)
            {
                arm.ForeArm.localRotation = baseForeArmRot;
            }

            // 3) Guarda de punho quebrado em Idle/Locomoção (evita mão dobrada 80-90° para dentro da saia/corpo)
            float maxWristSwing = isFreeSwingAction ? 74f : 30f;
            handSwing = AnatomicalArmMath.ClampSwingAngle(handSwing, maxWristSwing);

            arm.Hand.localRotation = arm.HandBindRot * handSwing * handTwist;
            arm.LastWrittenHandLocalRot = arm.Hand.localRotation;
            arm.LastWrittenForeArmLocalRot = arm.ForeArm.localRotation;
            arm.LastBaseForeArmLocalRot = baseForeArmRot;
            arm.LastAppliedForeArmShareDeg = appliedForeArmShare;
            arm.HasLastWrittenArmPose = true;
        }

        private void ApplyFingerPose(ArmRig arm, AnatomicalHandGripMode mode, float dt)
        {
            if (!arm.HasAnyFingerBone || arm.Hand == null) return;

            float blendSpeed = mode == AnatomicalHandGripMode.WeaponPowerGrip ? 16f : 10f;
            float targetBlend = 1f;
            if (arm.LastGripMode != mode)
            {
                arm.CurrentGripWeight = Mathf.MoveTowards(arm.CurrentGripWeight, 0.35f, dt * 8f);
                arm.LastGripMode = mode;
            }
            arm.CurrentGripWeight = Mathf.MoveTowards(arm.CurrentGripWeight, targetBlend, Mathf.Clamp(dt, 0.001f, 0.05f) * blendSpeed);

            // Micro-respiração orgânica apenas na mão livre relaxada (dá vida à mão sem soltar a arma)
            float breathWave = mode == AnatomicalHandGripMode.RelaxedHuman
                ? Mathf.Sin(_breathTime * 2.35f + (arm.IsLeft ? 0.65f : 0f)) * 2.1f
                : 0f;

            for (int f = 0; f < 5; f++)
            {
                var chain = arm.Fingers[f];
                if (chain == null) continue;
                var prof = AnatomicalArmMath.GetFingerCurlProfile(mode, f);
                float w = arm.CurrentGripWeight;

                ApplyPhalanxCurl(chain.Proximal, (prof.ProximalDeg + breathWave * 0.6f) * w);
                ApplyPhalanxCurl(chain.Intermediate, (prof.IntermediateDeg + breathWave) * w);
                ApplyPhalanxCurl(chain.Distal, (prof.DistalDeg + breathWave * 0.5f) * w);
            }
        }

        private static void ApplyPhalanxCurl(PhalanxRig ph, float targetDeg)
        {
            if (ph == null || ph.Bone == null || Mathf.Abs(targetDeg) < 0.05f) return;

            // Mede quanto a animação atual já dobrou esta falange para não somar em excesso (> 95° atravessando a palma)
            Quaternion rel = Quaternion.Inverse(ph.BindLocalRot) * ph.Bone.localRotation;
            AnatomicalArmMath.DecomposeSwingTwist(rel, ph.CurlAxisLocal, out _, out Quaternion curCurlQ);
            float curCurlDeg = AnatomicalArmMath.SignedTwistAngleDegrees(curCurlQ, ph.CurlAxisLocal);

            // Se o clipe já fechou a falange tanto ou mais que o perfil alvo, preserva a pose do clipe!
            float needed = targetDeg - curCurlDeg;
            if (needed <= 0.5f) return;
            float clampedAdd = Mathf.Clamp(needed, 0f, 94f - Mathf.Max(0f, curCurlDeg));
            if (clampedAdd <= 0.25f) return;

            ph.Bone.localRotation = ph.Bone.localRotation * Quaternion.AngleAxis(clampedAdd, ph.CurlAxisLocal);
        }

        private Quaternion ResolveBindLocalRotation(Transform bone)
        {
            if (bone == null) return Quaternion.identity;
            if (_animator != null && _animator.avatar != null && _animator.avatar.isValid)
            {
                var skel = _animator.avatar.humanDescription.skeleton;
                if (skel != null)
                {
                    for (int i = 0; i < skel.Length; i++)
                    {
                        if (string.Equals(skel[i].name, bone.name, StringComparison.Ordinal))
                            return skel[i].rotation;
                    }
                }
            }
            return bone.localRotation;
        }

        private void ResolveArmRig(ArmRig rig, bool isLeft)
        {
            bool isHuman = _animator != null && _animator.isHuman;
            rig.UpperArm = isHuman ? _animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm) : null;
            rig.ForeArm = isHuman ? _animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm) : null;
            rig.Hand = isHuman ? _animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand) : null;

            string sidePrefix = isLeft ? "mixamorig:Left" : "mixamorig:Right";
            if (rig.UpperArm == null) rig.UpperArm = FindDeep(_animator.transform, sidePrefix + "Arm");
            if (rig.ForeArm == null) rig.ForeArm = FindDeep(_animator.transform, sidePrefix + "ForeArm");
            if (rig.Hand == null) rig.Hand = FindDeep(_animator.transform, sidePrefix + "Hand");
            if (rig.Hand == null || rig.ForeArm == null) return;

            rig.ForeArmBindRot = ResolveBindLocalRotation(rig.ForeArm);
            rig.HandBindRot = ResolveBindLocalRotation(rig.Hand);

            // Eixo longitudinal local do antebraço (cotovelo -> punho), invariante à pose quando filho direto
            Vector3 faDir = rig.Hand.parent == rig.ForeArm
                ? rig.Hand.localPosition
                : rig.ForeArm.InverseTransformPoint(rig.Hand.position);
            rig.ForeArmAxisLocal = faDir.sqrMagnitude > 1e-6f ? faDir.normalized : Vector3.up;

            // Resolve os 5 dedos (15 falanges) via HumanBodyBones com fallback Mixamo
            var boneTable = isLeft ? LeftFingerBones : RightFingerBones;
            Transform index1 = null;
            Transform middle1 = null;
            Transform middle2 = null;
            Transform pinky1 = null;

            for (int f = 0; f < 5; f++)
            {
                Transform b1 = isHuman ? _animator.GetBoneTransform(boneTable[f, 0]) : null;
                Transform b2 = isHuman ? _animator.GetBoneTransform(boneTable[f, 1]) : null;
                Transform b3 = isHuman ? _animator.GetBoneTransform(boneTable[f, 2]) : null;

                string fPrefix = sidePrefix + "Hand" + MixamoFingerNames[f];
                if (b1 == null) b1 = FindDeep(rig.Hand, fPrefix + "1");
                if (b2 == null) b2 = FindDeep(b1 != null ? b1 : rig.Hand, fPrefix + "2");
                if (b3 == null) b3 = FindDeep(b2 != null ? b2 : rig.Hand, fPrefix + "3");

                if (b1 == null && b2 == null && b3 == null) continue;
                rig.HasAnyFingerBone = true;
                rig.Fingers[f] = new FingerChain
                {
                    FingerIndex = f,
                    Proximal = b1 != null ? new PhalanxRig { Bone = b1, BindLocalRot = ResolveBindLocalRotation(b1) } : null,
                    Intermediate = b2 != null ? new PhalanxRig { Bone = b2, BindLocalRot = ResolveBindLocalRotation(b2) } : null,
                    Distal = b3 != null ? new PhalanxRig { Bone = b3, BindLocalRot = ResolveBindLocalRotation(b3) } : null,
                };

                if (f == 1) index1 = b1;
                else if (f == 2) { middle1 = b1; middle2 = b2; }
                else if (f == 4) pinky1 = b1;
            }

            // Eixo longitudinal local da mão (punho -> nó do dedo médio; sem dedos, usa ForeArm -> Hand em bind pose)
            Vector3 handDirWorld = middle1 != null
                ? (middle1.position - rig.Hand.position)
                : (rig.Hand.position - rig.ForeArm.position);
            if (middle1 == null && rig.Hand.parent == rig.ForeArm)
            {
                // Converte ForeArm -> Hand do frame local do ForeArm para o frame local de bind da Hand
                // (invariante às rotações animadas de ForeArm e Hand).
                Vector3 handDirInForeArm = rig.Hand.localPosition.sqrMagnitude > 1e-6f
                    ? rig.Hand.localPosition.normalized
                    : rig.ForeArmAxisLocal;
                Vector3 bindHandAxis = Quaternion.Inverse(rig.HandBindRot) * handDirInForeArm;
                rig.HandAxisLocal = bindHandAxis.sqrMagnitude > 1e-6f ? bindHandAxis.normalized : Vector3.up;
            }
            else
            {
                Vector3 handDirLocal = rig.Hand.InverseTransformDirection(handDirWorld);
                rig.HandAxisLocal = handDirLocal.sqrMagnitude > 1e-6f ? handDirLocal.normalized : Vector3.up;
            }

            // Calcula a direção palmar verdadeira da mão a partir dos ossos rígidos da palma (Hand -> Middle1 e Index1 -> Pinky1).
            // Nunca depende de middle2 (que dobra durante o clipe!), garantindo eixo palmar 100% imutável mesmo se
            // EnsureInitialized rodar sobre um clipe já com dedos curvados (ex.: Idle_Authored_*).
            Vector3 palmDirWorld;
            if (index1 != null && pinky1 != null && middle1 != null)
            {
                Vector3 idxToPinky = pinky1.position - index1.position;
                palmDirWorld = AnatomicalArmMath.ComputePalmarDirection(handDirWorld, idxToPinky, isLeft);
            }
            else if (index1 != null && pinky1 != null)
            {
                Vector3 fDir = (middle2 != null && middle1 != null)
                    ? (middle2.position - middle1.position)
                    : handDirWorld;
                Vector3 idxToPinky = pinky1.position - index1.position;
                palmDirWorld = AnatomicalArmMath.ComputePalmarDirection(fDir, idxToPinky, isLeft);
            }
            else
            {
                palmDirWorld = -rig.Hand.up;
            }

            Vector3 palmInHand = rig.Hand.InverseTransformDirection(palmDirWorld);
            palmInHand = palmInHand.sqrMagnitude > 1e-6f ? palmInHand.normalized : Vector3.forward;
            Vector3 palmCenterInHand = middle1 != null
                ? Vector3.Lerp(Vector3.zero, rig.Hand.InverseTransformPoint(middle1.position), 0.55f) + palmInHand * 0.03f
                : rig.HandAxisLocal * 0.05f + palmInHand * 0.03f;

            Vector3 palmCenterWorld = middle1 != null
                ? Vector3.Lerp(rig.Hand.position, middle1.position, 0.55f) + palmDirWorld * 0.03f
                : rig.Hand.position + handDirWorld.normalized * 0.05f + palmDirWorld * 0.03f;

            // Calcula e armazena o eixo exato de flexão local (em espaço de bind pose) para cada uma das 15 falanges
            for (int f = 0; f < 5; f++)
            {
                var chain = rig.Fingers[f];
                if (chain == null) continue;
                bool isThumb = f == 0;

                bool directMixamoChain = chain.Proximal?.Bone != null && chain.Proximal.Bone.parent == rig.Hand
                    && (chain.Intermediate?.Bone == null || chain.Intermediate.Bone.parent == chain.Proximal.Bone)
                    && (chain.Distal?.Bone == null || chain.Intermediate?.Bone == null || chain.Distal.Bone.parent == chain.Intermediate.Bone);

                if (directMixamoChain)
                {
                    Quaternion bind1 = chain.Proximal.BindLocalRot;
                    Vector3 thumbTargetInHand = isThumb
                        ? ((palmCenterInHand - chain.Proximal.Bone.localPosition).normalized * 0.72f + palmInHand * 0.68f).normalized
                        : palmInHand;

                    SetupPhalanxAxisFromBind(chain.Proximal, chain.Intermediate?.Bone, bind1, thumbTargetInHand, rig.HandAxisLocal);
                    if (chain.Intermediate != null)
                    {
                        Quaternion bind2 = bind1 * chain.Intermediate.BindLocalRot;
                        SetupPhalanxAxisFromBind(chain.Intermediate, chain.Distal?.Bone, bind2, thumbTargetInHand, rig.HandAxisLocal);
                        if (chain.Distal != null)
                        {
                            Quaternion bind3 = bind2 * chain.Distal.BindLocalRot;
                            Transform tipChild = chain.Distal.Bone != null && chain.Distal.Bone.childCount > 0 ? chain.Distal.Bone.GetChild(0) : null;
                            SetupPhalanxAxisFromBind(chain.Distal, tipChild, bind3, thumbTargetInHand, rig.HandAxisLocal);
                        }
                    }
                    else if (chain.Distal != null)
                    {
                        SetupPhalanxAxis(chain.Distal, chain.Distal.Bone != null && chain.Distal.Bone.childCount > 0 ? chain.Distal.Bone.GetChild(0) : null, palmDirWorld, palmCenterWorld, isThumb, handDirWorld);
                    }
                }
                else
                {
                    SetupPhalanxAxis(chain.Proximal, chain.Intermediate?.Bone, palmDirWorld, palmCenterWorld, isThumb, handDirWorld);
                    SetupPhalanxAxis(chain.Intermediate, chain.Distal?.Bone, palmDirWorld, palmCenterWorld, isThumb, handDirWorld);
                    Transform tipChild = chain.Distal?.Bone != null && chain.Distal.Bone.childCount > 0 ? chain.Distal.Bone.GetChild(0) : null;
                    SetupPhalanxAxis(chain.Distal, tipChild, palmDirWorld, palmCenterWorld, isThumb, handDirWorld);
                }
            }
        }

        private static void SetupPhalanxAxisFromBind(
            PhalanxRig ph,
            Transform nextBone,
            Quaternion bindRotFromHand,
            Vector3 targetCurlInHand,
            Vector3 fallbackForwardInHand)
        {
            if (ph == null || ph.Bone == null) return;

            Vector3 boneDirLocal;
            if (nextBone != null && nextBone.parent == ph.Bone && nextBone.localPosition.sqrMagnitude > 1e-8f)
                boneDirLocal = nextBone.localPosition.normalized;
            else if (ph.Bone.localPosition.sqrMagnitude > 1e-8f)
                boneDirLocal = (Quaternion.Inverse(ph.BindLocalRot) * ph.Bone.localPosition).normalized;
            else
                boneDirLocal = (Quaternion.Inverse(bindRotFromHand) * fallbackForwardInHand).normalized;

            Vector3 targetLocal = (Quaternion.Inverse(bindRotFromHand) * targetCurlInHand).normalized;
            ph.CurlAxisLocal = AnatomicalArmMath.ComputeFingerCurlAxisLocal(boneDirLocal, targetLocal);
        }

        private static void SetupPhalanxAxis(
            PhalanxRig ph,
            Transform nextBone,
            Vector3 palmDirWorld,
            Vector3 palmCenterWorld,
            bool isThumb,
            Vector3 fallbackForwardWorld)
        {
            if (ph == null || ph.Bone == null) return;

            Vector3 boneDirWorld;
            if (nextBone != null && (nextBone.position - ph.Bone.position).sqrMagnitude > 1e-6f)
                boneDirWorld = (nextBone.position - ph.Bone.position).normalized;
            else if (ph.Bone.parent != null && (ph.Bone.position - ph.Bone.parent.position).sqrMagnitude > 1e-6f)
                boneDirWorld = (ph.Bone.position - ph.Bone.parent.position).normalized;
            else
                boneDirWorld = fallbackForwardWorld.sqrMagnitude > 1e-6f ? fallbackForwardWorld.normalized : ph.Bone.up;

            // Para o polegar, opõe em direção ao centro da palma + frente do cabo da espada (pinça humana real!)
            Vector3 targetCurlWorld = isThumb
                ? ((palmCenterWorld - ph.Bone.position).normalized * 0.72f + palmDirWorld * 0.68f).normalized
                : palmDirWorld;

            Vector3 boneDirLocal = ph.Bone.InverseTransformDirection(boneDirWorld).normalized;
            Vector3 targetLocal = ph.Bone.InverseTransformDirection(targetCurlWorld).normalized;
            ph.CurlAxisLocal = AnatomicalArmMath.ComputeFingerCurlAxisLocal(boneDirLocal, targetLocal);
        }

        private static Transform FindDeep(Transform root, string exactName)
        {
            if (root == null) return null;
            if (string.Equals(root.name, exactName, StringComparison.OrdinalIgnoreCase)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindDeep(root.GetChild(i), exactName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
