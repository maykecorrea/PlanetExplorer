using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Stagger dirigido pela animação: o empurrão do golpe (knockback) não é mais aplicado em 0,12 s com os pés
    /// parados — ele acompanha a curva de deslocamento EXTRAÍDA do próprio clip de reação: em cada instante,
    /// o pé apoiado (o mais baixo) se move em relação ao quadril; o corpo anda o inverso disso (equivalente a root
    /// motion de um clip in-place). O knockback do jogo é distribuído nessa curva → o corpo só desliza quando o clip
    /// dá o passo de recuo.
    /// </summary>
    public partial class HeroAnimationController
    {
        private const int StaggerSamples = 32;
        private readonly Dictionary<AnimationClip, float[]> _staggerCurves = new Dictionary<AnimationClip, float[]>();

        public static bool IsStaggerState(HeroMotionState st) =>
            st == HeroMotionState.HitReactGut || st == HeroMotionState.HitReactLeft || st == HeroMotionState.HitReactRight ||
            st == HeroMotionState.ReactionHit || st == HeroMotionState.ReceiveDamage || st == HeroMotionState.BlockReactLarge;

        /// <summary>
        /// Progresso [0..1] do deslocamento do stagger dentro da janela que a reação toca (curva do clip).
        /// false = não está numa reação (o chamador aplica o empurrão do jeito antigo).
        /// </summary>
        public bool TryGetStaggerProgress(out float progress01)
        {
            progress01 = 1f;
            if (!_timedActive || !IsStaggerState(CurrentState)) return false;
            var ap = ActivePlayable;
            var clip = ap.IsValid() ? ap.GetAnimationClip() : null;
            if (clip == null || clip.length < 0.05f) return false;
            var curve = GetStaggerCurve(clip);
            float t0 = _timed.StartNormalized;
            float t1 = Mathf.Min(1f, t0 + _timed.DurationSeconds * Mathf.Max(0.05f, _timed.Playback) / clip.length);
            float tn = Mathf.Clamp01((float)(ap.GetTime() / clip.length));
            float d0 = Sample(curve, t0), d1 = Sample(curve, t1), d = Sample(curve, Mathf.Clamp(tn, t0, t1));
            if (d1 - d0 < 1e-4f) { progress01 = Mathf.Clamp01(_timedElapsed / Mathf.Max(0.05f, _timed.DurationSeconds)); return true; }
            progress01 = Mathf.Clamp01((d - d0) / (d1 - d0));
            return true;
        }

        private static float Sample(float[] c, float t01)
        {
            float x = Mathf.Clamp01(t01) * (c.Length - 1);
            int i = Mathf.Min(c.Length - 2, (int)x);
            return Mathf.Lerp(c[i], c[i + 1], x - i);
        }

        /// <summary>Deslocamento acumulado (normalizado 0..1) que o pé apoiado do clip imprime no corpo.</summary>
        private float[] GetStaggerCurve(AnimationClip clip)
        {
            if (_staggerCurves.TryGetValue(clip, out var c)) return c;
            c = new float[StaggerSamples + 1];
            bool ok = false;
            var animator = _animator;
            if (animator != null && animator.isHuman)
            {
                var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                var lt = animator.GetBoneTransform(HumanBodyBones.LeftToes) ?? animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                var rt = animator.GetBoneTransform(HumanBodyBones.RightToes) ?? animator.GetBoneTransform(HumanBodyBones.RightFoot);
                if (hips != null && lt != null && rt != null)
                {
                    var go = animator.gameObject;
                    Vector3 prevRel = Vector3.zero; int prevFoot = -1; float acc = 0f;
                    for (int i = 0; i <= StaggerSamples; i++)
                    {
                        clip.SampleAnimation(go, clip.length * i / StaggerSamples);
                        int foot = lt.position.y <= rt.position.y ? 0 : 1;
                        Vector3 rel = (foot == 0 ? lt.position : rt.position) - hips.position; rel.y = 0f;
                        if (i > 0 && foot == prevFoot) acc += (rel - prevRel).magnitude;
                        c[i] = acc; prevRel = rel; prevFoot = foot;
                    }
                    if (acc > 0.01f) { for (int i = 0; i <= StaggerSamples; i++) c[i] /= acc; ok = true; }
                    // a pose amostrada é sobrescrita pelo grafo na próxima avaliação
                    if (_graphInitialized && _graph.IsValid() && !Application.isPlaying) _graph.Evaluate(0f);
                }
            }
            if (!ok) for (int i = 0; i <= StaggerSamples; i++) { float u = (float)i / StaggerSamples; c[i] = 1f - (1f - u) * (1f - u); }
            _staggerCurves[clip] = c;
            return c;
        }
    }
}
