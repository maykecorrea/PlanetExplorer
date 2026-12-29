using System;
using PlanetDiscover.Core.Monsters;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Toca os clipes do caranguejo rigado (idle, walk, attack, hit, death) num PlayableGraph próprio, sem
    /// AnimatorController (funciona igual no Editor e no player): um mixer de 5 entradas avaliado à mão
    /// (DirectorUpdateMode.Manual) no mesmo passo da IA, com os pesos de KharDunCrabClipRules.
    /// </summary>
    public sealed class KharDunCrabClipRig : IDisposable
    {
        public const string ResourcesModelPath = "Models/KharDun/" + KharDunCrabRules.CommonCrabAssetId;

        /// <summary>Fonte dos clipes (testes podem trocar). Padrão: sub-assets do FBX em Resources.</summary>
        public static Func<AnimationClip[]> ClipProvider = LoadClipsFromResources;

        private static AnimationClip[] _cached;
        private static bool _cacheLoaded;
        private static readonly System.Collections.Generic.Dictionary<string, AnimationClip[]> _cachedByPath =
            new System.Collections.Generic.Dictionary<string, AnimationClip[]>(System.StringComparer.OrdinalIgnoreCase);

        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private readonly AnimationClipPlayable[] _playables = new AnimationClipPlayable[KharDunCrabClipRules.ClipCount];
        public Animator Animator { get; private set; }
        public bool IsValid => _graph.IsValid();
        public CrabClipMix LastMix { get; private set; }

        public static AnimationClip[] LoadClipsFromResources()
        {
            if (_cacheLoaded) return _cached;
            _cacheLoaded = true;
            var all = Resources.LoadAll<AnimationClip>(ResourcesModelPath);
            _cached = ResolveClips(all);
            return _cached;
        }

        public static AnimationClip[] LoadClipsFromResources(string resourcesModelPath)
        {
            if (string.IsNullOrEmpty(resourcesModelPath)
                || string.Equals(resourcesModelPath, ResourcesModelPath, StringComparison.OrdinalIgnoreCase))
                return ClipProvider != null ? ClipProvider() : LoadClipsFromResources();

            if (_cachedByPath.TryGetValue(resourcesModelPath, out var existing)) return existing;
            var resolved = ResolveClips(Resources.LoadAll<AnimationClip>(resourcesModelPath));
            _cachedByPath[resourcesModelPath] = resolved;
            return resolved;
        }

        /// <summary>Limpa o cache dos clipes (testes / troca do provider).</summary>
        public static void ResetCache()
        {
            _cached = null;
            _cacheLoaded = false;
            _cachedByPath.Clear();
            ClipProvider = LoadClipsFromResources;
        }

        /// <summary>
        /// Organiza os clipes por estado (índice = CrabClip). Retorna nulo se faltar qualquer um dos 5:
        /// rig incompleto não liga (o caranguejo fica no movimento por código).
        /// </summary>
        public static AnimationClip[] ResolveClips(AnimationClip[] clips)
        {
            if (clips == null || clips.Length == 0) return null;
            var byState = new AnimationClip[KharDunCrabClipRules.ClipCount];
            foreach (var c in clips)
            {
                if (c == null) continue;
                if (!KharDunCrabClipRules.TryParseClipName(c.name, out CrabClip s)) continue;
                if (byState[(int)s] == null) byState[(int)s] = c;
            }
            foreach (var c in byState) if (c == null) return null;
            return byState;
        }

        /// <summary>Cria o rig se o visual tem Animator e há os 5 clipes; senão nulo (fallback procedural).</summary>
        public static KharDunCrabClipRig TryCreate(Transform visual, string graphName, string resourcesModelPath = null)
        {
            if (visual == null) return null;
            var animator = visual.GetComponentInChildren<Animator>(true);
            if (animator == null) return null;
            AnimationClip[] clips = null;
            try { clips = ResolveClips(LoadClipsFromResources(resourcesModelPath)); }
            catch (Exception ex) { Debug.LogWarning("[KharDunCrab] clipes indisponíveis: " + ex.Message); }
            if (clips == null) return null;

            var rig = new KharDunCrabClipRig();
            rig.Build(animator, clips, graphName);
            return rig.IsValid ? rig : null;
        }

        private void Build(Animator animator, AnimationClip[] clips, string graphName)
        {
            Animator = animator;
            animator.enabled = true;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.runtimeAnimatorController = null;

            _graph = PlayableGraph.Create(string.IsNullOrEmpty(graphName) ? "KharDunCrab" : graphName);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(_graph, "Crab", animator);
            _mixer = AnimationMixerPlayable.Create(_graph, KharDunCrabClipRules.ClipCount);
            output.SetSourcePlayable(_mixer);
            for (int i = 0; i < KharDunCrabClipRules.ClipCount; i++)
            {
                var p = AnimationClipPlayable.Create(_graph, clips[i]);
                p.SetApplyFootIK(false);
                _graph.Connect(p, 0, _mixer, i);
                _mixer.SetInputWeight(i, i == (int)CrabClip.Idle ? 1f : 0f);
                _playables[i] = p;
            }
            _graph.Play();
            _graph.Evaluate(0f);
        }

        /// <summary>Recomeça um clipe do quadro 0 (renascer no idle).</summary>
        public void Restart(CrabClip clip)
        {
            if (!IsValid) return;
            SetTimeNoEvents(_playables[(int)clip], 0d);
        }

        public double ClipTime(CrabClip clip) => IsValid ? _playables[(int)clip].GetTime() : 0d;

        // SetTime duas vezes zera também o "tempo anterior": não dispara eventos do trecho pulado.
        private static void SetTimeNoEvents(AnimationClipPlayable p, double t) { p.SetTime(t); p.SetTime(t); }

        /// <summary>
        /// Aplica a mistura e avalia o grafo avançando dt. Os one-shots (attack, hit, death) seguem o relógio do
        /// animator (segundos desde o início, negativo = inativo): o clipe é posto em t-dt e avança dt, então o
        /// quadro mostrado é exatamente o do relógio e o evento "Impact" dispara quando o bote cruza 0,45 s.
        /// </summary>
        public void Evaluate(CrabClipMix mix, float dt, float attackT, float hitT, float deathT, float attackRate = 1f)
        {
            if (!IsValid) return;
            LastMix = mix;
            dt = Mathf.Max(0f, dt);
            float atkDt = dt * Mathf.Max(0.1f, attackRate);
            for (int i = 0; i < KharDunCrabClipRules.ClipCount; i++)
            {
                var c = (CrabClip)i;
                float weight = mix.Get(c);
                _mixer.SetInputWeight(i, weight);
                var p = _playables[i];
                if (KharDunCrabClipRules.IsLooping(c))
                {
                    p.SetSpeed(c == CrabClip.Walk ? mix.WalkRate : 1f);
                    continue;
                }
                float t = c == CrabClip.Attack ? attackT : (c == CrabClip.Hit ? hitT : deathT);
                if (t < 0f)
                {
                    // Só zera o one-shot depois que o peso realmente zerou (evita corte seco de 1 quadro no fade-out).
                    if (weight <= 0.01f) SetTimeNoEvents(p, 0d);
                    p.SetSpeed(0d);
                    continue;
                }
                float now = KharDunCrabClipRules.OneShotTime(c, t);
                // O quadro é amostrado exatamente em "now" (sem atraso de 1 quadro). O AnimationEvent Impact só pode
                // disparar no quadro em que o relógio cruza 0,45 s (a mesma regra do AttackImpact do código), uma vez:
                // nesse quadro o tempo anterior fica em prev e o atual um pouco depois de 0,45; nos outros, sem eventos.
                if (c == CrabClip.Attack && KharDunCrabClipRules.CrossesImpact(t - atkDt, t))
                {
                    float prev = Mathf.Max(0f, Mathf.Min(KharDunCrabClipRules.AttackImpactSeconds - 1e-4f, t - atkDt));
                    SetTimeNoEvents(p, prev);
                    p.SetTime(Mathf.Max(now, KharDunCrabClipRules.AttackImpactSeconds + 1e-4f));
                }
                else SetTimeNoEvents(p, now);
                p.SetSpeed(0d);
            }
            _graph.Evaluate(dt);
        }

        public void Dispose()
        {
            if (_graph.IsValid()) _graph.Destroy();
        }
    }
}
