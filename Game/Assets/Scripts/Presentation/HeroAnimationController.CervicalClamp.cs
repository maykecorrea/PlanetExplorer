using PlanetDiscover.Core.Characters;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Proteção fisiológica cervical em runtime (LateUpdate pós-animação/LookAt):
    /// limita os ângulos relativos de Neck (±32° yaw / ±22° pitch / ±15° roll) e
    /// Head (±36° yaw / ±25° pitch / ±18° roll), redistribuindo qualquer giro amplo
    /// (como olhar para trás) naturalmente para Spine1 (Chest) e Spine2 (UpperChest).
    /// Garante que NENHUM clip ou LookAt consiga torcer e quebrar a nuca/pescoço.
    /// </summary>
    public partial class HeroAnimationController
    {
        /// <summary>Ativa/desativa o clamp fisiológico cervical nesta instância (padrão: true).</summary>
        public bool EnableCervicalClamp { get; set; } = true;

        /// <summary>Chave global para diagnóstico/testes (padrão: true).</summary>
        public static bool CervicalClampGlobalEnabled = true;

        private Transform _ccRoot;
        private Transform _ccSpine1;
        private Transform _ccSpine2;
        private Transform _ccNeck;
        private Transform _ccHead;

        private Quaternion _ccNeckBindLocal = Quaternion.identity;
        private Quaternion _ccHeadBindLocal = Quaternion.identity;
        private Quaternion _ccNeckSpace = Quaternion.identity;
        private Quaternion _ccHeadSpace = Quaternion.identity;
        private bool _ccBindCaptured;

        private bool _ccWrote;
        private Quaternion _ccLastWrittenNeck = Quaternion.identity;
        private Quaternion _ccLastWrittenHead = Quaternion.identity;

        // Telemetria para testes EditMode e QA runtime
        public bool LastFrameCervicalWasClamped { get; private set; }
        public float LastRawNeckYawDeg { get; private set; }
        public float LastRawHeadYawDeg { get; private set; }
        public float LastClampedNeckYawDeg { get; private set; }
        public float LastClampedHeadYawDeg { get; private set; }
        public float LastSpineAssistYawDeg { get; private set; }

        /// <summary>
        /// Captura os ossos cervicais/torácicos e suas rotações de bind-pose (T-pose) ANTES do PlayableGraph rodar.
        /// Seguro chamar múltiplas vezes; idempotente após a captura bem-sucedida.
        /// </summary>
        public void CaptureCervicalBindPose()
        {
            if (_ccBindCaptured && _ccNeck != null && _ccHead != null) return;
            var a = _animator != null ? _animator : GetComponentInChildren<Animator>(true);
            if (a == null || !a.isHuman) return;

            _ccRoot = a.transform;
            _ccNeck = a.GetBoneTransform(HumanBodyBones.Neck);
            _ccHead = a.GetBoneTransform(HumanBodyBones.Head);
            if (_ccNeck == null || _ccHead == null || _ccNeck.parent == null || _ccHead.parent == null)
                return;

            var upperChest = a.GetBoneTransform(HumanBodyBones.UpperChest);
            var chest = a.GetBoneTransform(HumanBodyBones.Chest);
            var spine = a.GetBoneTransform(HumanBodyBones.Spine);
            if (upperChest != null)
            {
                _ccSpine2 = upperChest;
                _ccSpine1 = chest ?? spine;
            }
            else
            {
                _ccSpine2 = chest;
                _ccSpine1 = spine;
            }

            _ccNeckBindLocal = _ccNeck.localRotation;
            _ccHeadBindLocal = _ccHead.localRotation;
            _ccNeckSpace = Quaternion.Inverse(_ccNeck.parent.rotation) * _ccRoot.rotation;
            _ccHeadSpace = Quaternion.Inverse(_ccHead.parent.rotation) * _ccRoot.rotation;
            _ccBindCaptured = true;
            _ccWrote = false;
        }

        /// <summary>
        /// Aplica o clamp fisiológico cervical pós-Animator/StanceYaw/LookAt, redistribuindo excesso de yaw
        /// para Spine1/Spine2. Não altera ossos quando o giro já está dentro dos limites humanos confortáveis.
        /// </summary>
        public void ApplyPhysiologicalCervicalClamp()
        {
            LastFrameCervicalWasClamped = false;
            LastSpineAssistYawDeg = 0f;

            if (!CervicalClampGlobalEnabled || !EnableCervicalClamp || IsDead)
            {
                _ccWrote = false;
                return;
            }

            if (!_ccBindCaptured)
                CaptureCervicalBindPose();
            if (!_ccBindCaptured || _ccNeck == null || _ccHead == null || _ccRoot == null)
                return;

            // Se o Animator não reavaliou desde a última escrita (ex.: pose congelada), não acumula rotação na coluna!
            if (_ccWrote
                && Quaternion.Angle(_ccNeck.localRotation, _ccLastWrittenNeck) < 0.01f
                && Quaternion.Angle(_ccHead.localRotation, _ccLastWrittenHead) < 0.01f)
            {
                return;
            }

            Quaternion qNeckDeltaParent = _ccNeck.localRotation * Quaternion.Inverse(_ccNeckBindLocal);
            Quaternion qNeckAnat = Quaternion.Inverse(_ccNeckSpace) * qNeckDeltaParent * _ccNeckSpace;
            DecomposeAnatomicalYXZ(qNeckAnat, out float rawNYaw, out float rawNPitch, out float rawNRoll);

            Quaternion qHeadDeltaParent = _ccHead.localRotation * Quaternion.Inverse(_ccHeadBindLocal);
            Quaternion qHeadAnat = Quaternion.Inverse(_ccHeadSpace) * qHeadDeltaParent * _ccHeadSpace;
            DecomposeAnatomicalYXZ(qHeadAnat, out float rawHYaw, out float rawHPitch, out float rawHRoll);

            LastRawNeckYawDeg = rawNYaw;
            LastRawHeadYawDeg = rawHYaw;

            var res = CervicalClampMath.ComputeClampedCervicalAngles(
                rawNYaw, rawNPitch, rawNRoll,
                rawHYaw, rawHPitch, rawHRoll);

            LastClampedNeckYawDeg = res.NeckYawDeg;
            LastClampedHeadYawDeg = res.HeadYawDeg;
            LastSpineAssistYawDeg = res.TotalSpineAssistYawDeg;
            LastFrameCervicalWasClamped = res.WasClamped;

            if (!res.WasClamped)
            {
                _ccWrote = false;
                return;
            }

            Quaternion qNeckClampedAnat = ComposeAnatomicalYXZ(res.NeckYawDeg, res.NeckPitchDeg, res.NeckRollDeg);
            Quaternion qHeadClampedAnat = ComposeAnatomicalYXZ(res.HeadYawDeg, res.HeadPitchDeg, res.HeadRollDeg);

            _ccNeck.localRotation = (_ccNeckSpace * qNeckClampedAnat * Quaternion.Inverse(_ccNeckSpace)) * _ccNeckBindLocal;
            _ccHead.localRotation = (_ccHeadSpace * qHeadClampedAnat * Quaternion.Inverse(_ccHeadSpace)) * _ccHeadBindLocal;

            // Redistribuição natural de giros amplos para a coluna torácica (Spine1/Spine2)
            Vector3 up = _ccRoot.up;
            if (_ccSpine1 != null && Mathf.Abs(res.Spine1YawAssistDeg) > 0.05f)
                _ccSpine1.rotation = Quaternion.AngleAxis(res.Spine1YawAssistDeg, up) * _ccSpine1.rotation;
            if (_ccSpine2 != null && Mathf.Abs(res.Spine2YawAssistDeg) > 0.05f)
                _ccSpine2.rotation = Quaternion.AngleAxis(res.Spine2YawAssistDeg, up) * _ccSpine2.rotation;

            _ccLastWrittenNeck = _ccNeck.localRotation;
            _ccLastWrittenHead = _ccHead.localRotation;
            _ccWrote = true;
        }

        /// <summary>Compõe rotação intrínseca Y (yaw) -> X (pitch) -> Z (roll) em graus.</summary>
        public static Quaternion ComposeAnatomicalYXZ(float yawDeg, float pitchDeg, float rollDeg)
        {
            return Quaternion.Euler(pitchDeg, yawDeg, rollDeg);
        }

        /// <summary>Decompõe exatamente um quaternion em (yaw, pitch, roll) intrínseco Y-X-Z (em graus).</summary>
        public static void DecomposeAnatomicalYXZ(Quaternion q, out float yawDeg, out float pitchDeg, out float rollDeg)
        {
            Matrix4x4 m = Matrix4x4.Rotate(q);
            float sinPitch = Mathf.Clamp(-m.m12, -1f, 1f);
            float pitchRad = Mathf.Asin(sinPitch);
            float cosPitch = Mathf.Cos(pitchRad);

            float yawRad;
            float rollRad;
            if (Mathf.Abs(cosPitch) > 1e-4f)
            {
                yawRad = Mathf.Atan2(m.m02, m.m22);
                rollRad = Mathf.Atan2(m.m10, m.m11);
            }
            else
            {
                yawRad = Mathf.Atan2(-m.m20, m.m00);
                rollRad = 0f;
            }

            yawDeg = yawRad * Mathf.Rad2Deg;
            pitchDeg = pitchRad * Mathf.Rad2Deg;
            rollDeg = rollRad * Mathf.Rad2Deg;
        }
    }
}
