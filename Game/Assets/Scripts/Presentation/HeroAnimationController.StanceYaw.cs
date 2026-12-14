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
    /// (a troca para corrida/ataque continua suave). Se a torção quadril↔ombros do clip passar de 10°, o excesso é
    /// desfeito na coluna (Spine/Chest/UpperChest), para quadril e tronco ficarem a no máximo 5° do rumo. Só vale para personagens do catálogo (herói, heroína, lendários e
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
            // Varredura do catálogo inteiro (idle/guarda de herói, lendário, classe e NPC): poses paradas com quadril ou
            // tronco a mais de 8° do rumo também entram (ex.: IdleSOLDADOPARADO do inquisidor_psionico, tronco -18°).
            CharacterIdlePersonalityCatalog.IdleParadoMasculino,
            CharacterIdlePersonalityCatalog.IdleParadoFeminino,
            HeroCombatReadyRules.GuardClipName, // guarda de combate (Drive do Mayke): gravada com o corpo ~65° virado
            "parado",
            "IdleSOLDADOPARADO",
            "MONSTROPARADO",
            "blessing",
            "Longbow_Locomotion_Pack_standing idle 01",
            "Pro_Melee_Axe_Pack_standing idle",
            "Pro_Melee_Axe_Pack_standing idle looking ver. 1",
            "Pro_Melee_Axe_Pack_standing idle looking ver. 2",
            "Pro_Melee_Axe_Pack_unarmed idle",
            "Pro_Melee_Axe_Pack_unarmed idle looking ver. 1",
            "Pro_Melee_Axe_Pack_unarmed idle looking ver. 2",
            "Pro_Melee_Axe_Pack_standing block idle",
            "Capoeira_Pack_ginga variation 1",
            "Capoeira_Pack_ginga variation 2",
            "Capoeira_Pack_ginga variation 3",
            "Capoeira_Pack_capoeira",
        };

        /// <summary>
        /// NPC humanoide sem perfil do catálogo (mineradores, sucateiros, anão...): liga a correção por opt-in.
        /// Monstros/bosses nunca ligam (ficam como estão).
        /// </summary>
        public bool StanceYawCorrectionNpcOptIn { get; set; }

        /// <summary>
        /// Desliga a contra-rotação de quadril/coluna nesta instância (ex.: palco 3D do menu,
        /// onde o personagem gira os ombros/cabeça livremente se olhando sem brigar com StanceYaw).
        /// </summary>
        public bool BypassStanceYawCorrection { get; set; }

        private const float MaxStanceYawCorrectionDeg = 80f;
        /// <summary>Torção quadril↔ombros que a guarda pode manter (±5° para cada lado do rumo); o excesso sai na coluna.</summary>
        public const float MaxKeptStanceTwistDeg = 10f;

        /// <summary>Chave global (medição antes/depois no editor). Em jogo fica sempre ligada.</summary>
        public static bool StanceYawCorrectionGlobalEnabled = true;

        private static HashSet<AnimationClip> _stanceClips;
        private Transform _syRoot, _syHips, _syLUL, _syRUL, _syLUA, _syRUA;
        private Transform[] _sySpine;
        private bool _syResolved;
        private bool _syWrote;
        private Quaternion _syLastWrittenHipsLocal;

        /// <summary>Correção aplicada no último quadro (graus, para testes/medição).</summary>
        public float LastStanceYawCorrectionDeg { get; private set; }

        /// <summary>Contra-torção aplicada na coluna no último quadro (graus).</summary>
        public float LastStanceSpineTwistDeg { get; private set; }

        private void Measure(out float hip, out float chest)
        {
            Vector3 up = _syRoot.up, fwd = Vector3.ProjectOnPlane(_syRoot.forward, up);
            Vector3 hf = Vector3.Cross(Vector3.ProjectOnPlane(_syRUL.position - _syLUL.position, up), up);
            Vector3 cf = Vector3.Cross(Vector3.ProjectOnPlane(_syRUA.position - _syLUA.position, up), up);
            hip = Vector3.SignedAngle(fwd, hf, up);
            chest = Vector3.SignedAngle(fwd, cf, up);
        }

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
            var sp = new List<Transform>();
            foreach (var b in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest })
            {
                var t = a.GetBoneTransform(b);
                if (t != null) sp.Add(t);
            }
            _sySpine = sp.ToArray();
            return _syHips != null;
        }

        /// <summary>
        /// Gira a pose avaliada pelo peso dos clips de guarda/parada para o tronco olhar para o rumo.
        /// Chamado depois da avaliação da animação (LateUpdate em jogo; EvaluateGraphStepForBatch no editor).
        /// </summary>
        public void ApplyStanceBodyYawCorrection()
        {
            LastStanceYawCorrectionDeg = 0f;
            LastStanceSpineTwistDeg = 0f;
            LastStanceClipWeight = 0f;
            if (!StanceYawCorrectionGlobalEnabled || BypassStanceYawCorrection || (ActiveProfile == null && !StanceYawCorrectionNpcOptIn) || IsDead || !_graphInitialized || !_mixer.IsValid()) { _syWrote = false; return; }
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

            // Quadril h e ombros c relativos ao rumo; torção t = c - h. Alvo: quadril -t'/2 e ombros +t'/2, com
            // t' = t limitado a ±MaxKeptStanceTwistDeg (a guarda mantém um pouco de torção, nunca passa de 5° do rumo).
            // Gira o corpo inteiro (raiz/Hips) por A e só a coluna por S, ambos pesados pelo peso dos clips de guarda.
            Measure(out float h, out float c);
            float t = Mathf.DeltaAngle(h, c);
            float tKeep = Mathf.Clamp(t, -MaxKeptStanceTwistDeg, MaxKeptStanceTwistDeg);
            float corr = Mathf.Clamp(w * (-tKeep * 0.5f - h), -MaxStanceYawCorrectionDeg, MaxStanceYawCorrectionDeg);
            float spine = w * (tKeep - t);
            if (Mathf.Abs(corr) < 0.05f && Mathf.Abs(spine) < 0.05f) { _syWrote = false; return; }

            Vector3 up = _syRoot.up;
            Quaternion q = Quaternion.AngleAxis(corr, up);
            Vector3 pivot = _syRoot.position;
            _syHips.SetPositionAndRotation(pivot + q * (_syHips.position - pivot), q * _syHips.rotation);
            if (_sySpine != null && _sySpine.Length > 0 && Mathf.Abs(spine) >= 0.05f)
            {
                Quaternion qs = Quaternion.AngleAxis(spine / _sySpine.Length, up);
                for (int i = 0; i < _sySpine.Length; i++) _sySpine[i].rotation = qs * _sySpine[i].rotation;
            }
            LastStanceSpineTwistDeg = spine;
            _syLastWrittenHipsLocal = _syHips.localRotation;
            _syWrote = true;
            LastStanceYawCorrectionDeg = corr;
        }
    }
}
