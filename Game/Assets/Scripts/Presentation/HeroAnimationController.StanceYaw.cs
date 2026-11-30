using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Tronco alinhado ao rumo no parado em guarda e na parada da corrida (fix/hero-run-collision, pedido do Mayke).
    /// A guarda do pack Sword &amp; Shield (idle, idle (2/3/4), block idle) foi gravada com o corpo inteiro virado ~50°
    /// (escudo à frente) e a parada "masculinocorreepara" com o quadril a 22°: do parado para a corrida o corpo girava
    /// meia volta. Não há clip de guarda reto no projeto, então a pose é a mesma, só que girada no osso raiz (Hips) em
    /// torno do eixo vertical do personagem, o equivalente a um offset de rotação de raiz por clip, medido ao vivo:
    /// o rumo do corpo é a média do quadril (coxas) e dos ombros, e a correção entra com o peso desses clips no mixer
    /// (a troca para corrida/ataque continua suave). Só vale para personagens do catálogo (herói, heroína, lendários e
    /// classes); monstros e bosses não têm perfil e ficam como estão.
    /// </summary>
    public partial class HeroAnimationController
    {
        /// <summary>Clips com o corpo gravado virado em relação ao rumo do personagem.</summary>
        public static readonly string[] StanceYawCorrectedClipNames =
        {
            "Sword_and_Shield_Pack_sword and shield idle",
            "Sword_and_Shield_Pack_sword and shield idle (2)",
            "Sword_and_Shield_Pack_sword and shield idle (3)",
            "Sword_and_Shield_Pack_sword and shield idle (4)",
            "Sword_and_Shield_Pack_sword and shield block idle",
            "masculinocorreepara",
        };

        private const float MaxStanceYawCorrectionDeg = 80f;

        /// <summary>Chave global (medição antes/depois no editor). Em jogo fica sempre ligada.</summary>
        public static bool StanceYawCorrectionGlobalEnabled = true;

        private static HashSet<AnimationClip> _stanceClips;
        private Transform _syRoot, _syHips, _syLUL, _syRUL, _syLUA, _syRUA;
        private bool _syResolved;
        private bool _syWrote;
        private Quaternion _syLastWrittenHipsLocal;

        /// <summary>Correção aplicada no último quadro (graus, para testes/medição).</summary>
        public float LastStanceYawCorrectionDeg { get; private set; }

        /// <summary>Peso somado dos clips de guarda/parada no mixer no último quadro.</summary>
        public float LastStanceClipWeight { get; private set; }

        public static bool IsStanceYawCorrectedClip(AnimationClip clip)
        {
            if (clip == null) return false;
            if (_stanceClips == null)
            {
                var set = new HashSet<AnimationClip>();
                foreach (var n in StanceYawCorrectedClipNames)
                {
                    var c = LoadClipByResourceName(n);
                    if (c != null) set.Add(c);
                }
                if (set.Count == 0) return false; // Resources ainda não prontos: tenta de novo depois
                _stanceClips = set;
            }
            return _stanceClips.Contains(clip);
        }

        /// <summary>Rumo do corpo (graus, com sinal) relativo ao forward do personagem: média do quadril e dos ombros.</summary>
        public static float MeasureBodyYawDeg(Transform root, Transform lUpperLeg, Transform rUpperLeg, Transform lUpperArm, Transform rUpperArm)
        {
            if (root == null || lUpperLeg == null || rUpperLeg == null || lUpperArm == null || rUpperArm == null) return 0f;
            Vector3 up = root.up;
            Vector3 hr = Vector3.ProjectOnPlane(rUpperLeg.position - lUpperLeg.position, up);
            Vector3 sr = Vector3.ProjectOnPlane(rUpperArm.position - lUpperArm.position, up);
            if (hr.sqrMagnitude < 1e-6f || sr.sqrMagnitude < 1e-6f) return 0f;
            Vector3 hf = Vector3.Cross(hr, up), cf = Vector3.Cross(sr, up);
            Vector3 fwd = Vector3.ProjectOnPlane(root.forward, up);
            float hy = Vector3.SignedAngle(fwd, hf, up), cy = Vector3.SignedAngle(fwd, cf, up);
            return Mathf.DeltaAngle(0f, hy + Mathf.DeltaAngle(hy, cy) * 0.5f);
        }

        private bool ResolveStanceBones()
        {
            if (_syResolved) return _syHips != null;
            var a = _animator != null ? _animator : UnityAnimator;
            if (a == null || !a.isHuman) return false;
            _syResolved = true;
            _syRoot = a.transform;
            _syHips = a.GetBoneTransform(HumanBodyBones.Hips);
            _syLUL = a.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            _syRUL = a.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            _syLUA = a.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _syRUA = a.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (_syLUL == null || _syRUL == null || _syLUA == null || _syRUA == null) _syHips = null;
            return _syHips != null;
        }

        /// <summary>
        /// Gira a pose avaliada pelo peso dos clips de guarda/parada para o tronco olhar para o rumo.
        /// Chamado depois da avaliação da animação (LateUpdate em jogo; EvaluateGraphStepForBatch no editor).
        /// </summary>
        public void ApplyStanceBodyYawCorrection()
        {
            LastStanceYawCorrectionDeg = 0f;
            LastStanceClipWeight = 0f;
            if (!StanceYawCorrectionGlobalEnabled || ActiveProfile == null || IsDead || !_graphInitialized || !_mixer.IsValid()) { _syWrote = false; return; }
            if (!ResolveStanceBones()) return;
            // Sem nova avaliação desde a última escrita (ex.: animação congelada): não acumula a correção.
            if (_syWrote && Quaternion.Angle(_syHips.localRotation, _syLastWrittenHipsLocal) < 0.01f) return;

            float w = 0f;
            for (int i = 0; i < MixerSlotCount; i++)
            {
                if (!_pool[i].IsValid()) continue;
                float wi = _mixer.GetInputWeight(i);
                if (wi > 0.0001f && IsStanceYawCorrectedClip(_pool[i].GetAnimationClip())) w += wi;
            }
            w = Mathf.Clamp01(w);
            LastStanceClipWeight = w;
            if (w < 0.01f) { _syWrote = false; return; }

            float yaw = MeasureBodyYawDeg(_syRoot, _syLUL, _syRUL, _syLUA, _syRUA);
            float corr = Mathf.Clamp(-yaw * w, -MaxStanceYawCorrectionDeg, MaxStanceYawCorrectionDeg);
            if (Mathf.Abs(corr) < 0.05f) { _syWrote = false; return; }

            Quaternion q = Quaternion.AngleAxis(corr, _syRoot.up);
            Vector3 pivot = _syRoot.position;
            _syHips.SetPositionAndRotation(pivot + q * (_syHips.position - pivot), q * _syHips.rotation);
            _syLastWrittenHipsLocal = _syHips.localRotation;
            _syWrote = true;
            LastStanceYawCorrectionDeg = corr;
        }
    }
}
