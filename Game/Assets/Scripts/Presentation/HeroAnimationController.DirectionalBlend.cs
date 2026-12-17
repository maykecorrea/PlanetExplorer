using PlanetDiscover.Core.Monsters;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Blend direcional 2D de verdade (freeform directional) para o andar: frente / ré / esquerda / direita tocam
    /// JUNTOS num sub-mixer, com pesos pela direção local da velocidade (diagonais = mistura dos dois vizinhos),
    /// todos na MESMA fase do passo (contato do pé esquerdo alinhado por ClipMotionTable.LeftContactT) e com um
    /// único playback que casa a passada misturada com a velocidade real no chão. Substitui a troca seca
    /// (crossfade) entre clips direcionais enquanto a velocidade cabe no andar; acima disso volta às corridas.
    ///
    /// Grafo: saída ← _root(2) ← [0] pool de crossfade (_mixer)  [1] _dirMixer(4) ← F, B, L, R.
    /// </summary>
    public partial class HeroAnimationController
    {
        private static readonly HeroMotionState[] DirStates =
            { HeroMotionState.HeroWalk1, HeroMotionState.WalkBackward, HeroMotionState.WalkStrafeLeft, HeroMotionState.WalkStrafeRight };
        private static readonly Vector2[] DirAxes = { new Vector2(0f, 1f), new Vector2(0f, -1f), new Vector2(-1f, 0f), new Vector2(1f, 0f) };

        /// <summary>Tempo de entrada/saída do blend direcional (s).</summary>
        public const float DirectionalBlendFadeSeconds = 0.18f;

        private AnimationMixerPlayable _root;
        private AnimationMixerPlayable _dirMixer;
        private readonly AnimationClipPlayable[] _dirClips = new AnimationClipPlayable[4];
        private readonly AnimationClip[] _dirClipSrc = new AnimationClip[4];
        private readonly float[] _dirW = new float[4];
        private readonly float[] _dirTargetW = new float[4];
        private float _dirRootWeight;
        private float _dirFadeSeconds = DirectionalBlendFadeSeconds;
        private float _dirPhase;
        private float _dirPlayback = 1f;
        private int _dirRequestFrame = -100;
        private bool _dirRequested;
        private bool _insideDirectionalBlend;

        /// <summary>Peso atual do blend direcional na saída (0 = só o pool de crossfade).</summary>
        public float DirectionalBlendWeight => _dirRootWeight;
        /// <summary>Pesos F/B/L/R atuais do blend direcional.</summary>
        public float DirectionalBlendWeightOf(int i) => i >= 0 && i < 4 ? _dirW[i] : 0f;
        public float DirectionalBlendPlayback => _dirPlayback;

        /// <summary>Monta a raiz do grafo com o sub-mixer direcional (chamado em InitializePlayableGraph).</summary>
        private Playable BuildDirectionalRoot()
        {
            _root = AnimationMixerPlayable.Create(_graph, 2);
            _root.ConnectInput(0, _mixer, 0);
            _root.SetInputWeight(0, 1f);
            _dirMixer = AnimationMixerPlayable.Create(_graph, 4);
            _root.ConnectInput(1, _dirMixer, 0);
            _root.SetInputWeight(1, 0f);
            _dirRootWeight = 0f;
            for (int i = 0; i < 4; i++) { _dirClips[i] = default; _dirClipSrc[i] = null; _dirW[i] = 0f; }
            return _root;
        }

        /// <summary>Liga/desliga o blend 2D (capturas antes/depois; diagnóstico).</summary>
        public static bool DirectionalBlendEnabled = true;
        /// <summary>Liga/desliga a marcha de trote na faixa morta andar↔corrida (capturas antes/depois).</summary>
        public static bool JogGaitEnabled = false;

        private HumanoidFootPlanting _footPlanting;
        public HumanoidFootPlanting FootPlanting => _footPlanting;

        /// <summary>
        /// Pés podem ficar presos? Só em pose parada (idle / guarda / bloqueio / agachado parado), sem golpe nem
        /// ação temporizada, vivo, e sem o blend direcional ativo. Golpes com passo, esquivas e danças ficam livres.
        /// </summary>
        /// <summary>Andando/correndo em ciclo (ou no blend 2D), sem ação por cima: o IK pode travar o pé de apoio.</summary>
        public bool StanceLockAllowed =>
            !IsDead && (StanceLockIsStagger
                        || (_actionOverrideTimer <= 0f && !_timedActive && (IsCyclicGaitState(CurrentState) || _dirRootWeight > 0.5f)));

        /// <summary>Reação a golpe: o empurrão é do corpo — o pé no chão fica travado até o clip levantá-lo ou a perna esticar.</summary>
        public bool StanceLockIsStagger => !IsDead && IsStaggerState(CurrentState);

        public bool FootPinAllowed
        {
            get
            {
                if (IsDead || _actionOverrideTimer > 0f || _timedActive || _dirRootWeight > 0.01f) return false;
                switch (CurrentState)
                {
                    case HeroMotionState.IdleOrStop:
                    case HeroMotionState.SoldierIdle:
                    case HeroMotionState.MonsterIdle1:
                    case HeroMotionState.MonsterIdle2:
                    case HeroMotionState.BlockIdle:
                    case HeroMotionState.CrouchIdle:
                        return true;
                    default:
                        return false;
                }
            }
        }

        /// <summary>Pesos freeform direcionais (4 cardeais) para a direção local (x = direita, y = frente).</summary>
        public static void ComputeDirectionalWeights(Vector2 localDir, float[] w)
        {
            float sum = 0f;
            for (int i = 0; i < 4; i++) { w[i] = Mathf.Max(0f, Vector2.Dot(localDir.normalized, DirAxes[i])); sum += w[i]; }
            if (sum < 1e-5f) { w[0] = 1f; w[1] = w[2] = w[3] = 0f; return; }
            for (int i = 0; i < 4; i++) w[i] /= sum;
        }

        /// <summary>Velocidade máxima sem patinar do blend nesta direção (m/s); -1 se faltar clip medido.</summary>
        public float DirectionalBlendMaxSpeed(Vector2 localDir)
        {
            ComputeDirectionalWeights(localDir, _scratchW);
            if (!TryBlendStride(_scratchW, out float v, out _)) return -1f;
            return LocomotionGaitRules.MaxSlideFreeSpeed(v);
        }
        private readonly float[] _scratchW = new float[4];

        /// <summary>
        /// Passada misturada: |Σ wᵢ·eixoᵢ·vᵢ·(lenᵢ/L)| (pé apoiado no blend anda isso por unidade de playback) e L = Σ wᵢ·lenᵢ.
        /// </summary>
        private bool TryBlendStride(float[] w, out float strideSpeed, out float blendLen)
        {
            strideSpeed = 0f; blendLen = 0f;
            Vector2 foot = Vector2.zero;
            for (int i = 0; i < 4; i++)
            {
                if (w[i] <= 1e-4f) continue;
                if (!_loadedClips.TryGetValue(DirStates[i], out var c) || c == null || c.length < 0.1f) return false;
                float v = GetStateGroundSpeedAtUnitPlayback(DirStates[i]);
                if (v <= 0f) return false;
                blendLen += w[i] * c.length;
            }
            if (blendLen <= 0f) return false;
            for (int i = 0; i < 4; i++)
            {
                if (w[i] <= 1e-4f) continue;
                var c = _loadedClips[DirStates[i]];
                foot += w[i] * DirAxes[i] * GetStateGroundSpeedAtUnitPlayback(DirStates[i]) * (c.length / blendLen);
            }
            strideSpeed = foot.magnitude;
            return strideSpeed > 0.05f;
        }

        private float LeftContactOffset(AnimationClip c) =>
            TryGetClipMotion(c, out var d) && d.LeftContactT >= 0f ? d.LeftContactT : 0f;

        /// <summary>
        /// Pede o blend direcional neste quadro. Retorna false (e não faz nada) se a velocidade passa do andar ou falta clip.
        /// </summary>
        public bool TryDriveDirectionalBlend(Vector2 localDir, float groundSpeed, float dt)
        {
            if (!_graphInitialized) InitializePlayableGraph();
            if (!_graphInitialized || !_dirMixer.IsValid() || groundSpeed < 0.05f) return false;
            ComputeDirectionalWeights(localDir, _dirTargetW);
            if (!TryBlendStride(_dirTargetW, out float stride, out _)) return false;
            if (groundSpeed > LocomotionGaitRules.MaxSlideFreeSpeed(stride)) return false;

            // Liga os clips que faltam (ou que trocaram por preset de arma)
            bool entering = _dirRootWeight <= 0.001f;
            for (int i = 0; i < 4; i++)
            {
                var c = _loadedClips[DirStates[i]];
                if (_dirClipSrc[i] == c && _dirClips[i].IsValid()) continue;
                if (_dirClips[i].IsValid()) { _dirMixer.DisconnectInput(i); _dirClips[i].Destroy(); }
                var pl = AnimationClipPlayable.Create(_graph, c);
                pl.SetApplyFootIK(false);
                pl.SetSpeed(0.0); // tempo dirigido à mão pela fase comum
                _dirMixer.ConnectInput(i, pl, 0);
                _dirClips[i] = pl; _dirClipSrc[i] = c;
            }
            if (entering)
            {
                // continua a fase do clip que estava tocando (pé esquerdo no mesmo ponto do passo)
                var ap = ActivePlayable;
                if (ap.IsValid() && ap.GetAnimationClip() != null && ap.GetAnimationClip().length > 0.05f)
                {
                    var pc = ap.GetAnimationClip();
                    float pt = (float)(ap.GetTime() / pc.length);
                    _dirPhase = Mathf.Repeat(pt - LeftContactOffset(pc), 1f);
                }
                for (int i = 0; i < 4; i++) _dirW[i] = _dirTargetW[i];
            }
            _dirPlayback = LocomotionGaitRules.StrideMatchedPlayback(groundSpeed, stride);
            CurrentPlaybackSpeed = _dirPlayback;
            _dirRequested = true;
            _dirRequestFrame = Time.frameCount;
            _dirFadeSeconds = DirectionalBlendFadeSeconds;
            return true;
        }

        /// <summary>Blend 2D + estado dominante no pool (para consultas de estado/fase); false = fora da faixa do andar.</summary>
        private bool TryEnterDirectionalBlend(Vector2 local, float speed, float dt)
        {
            if (!DirectionalBlendEnabled || !TryDriveDirectionalBlend(local, speed, dt)) return false;
            LastGroundSpeed = speed;
            int best = 0;
            for (int i = 1; i < 4; i++) if (_dirTargetW[i] > _dirTargetW[best]) best = i;
            var dom = DirStates[best];
            if (dom != CurrentState)
            {
                var prevSt = CurrentState;
                CurrentState = dom;
                _insideDirectionalBlend = true;
                try { PlayClipForCurrentState(instant: false, previousState: prevSt, startNormalizedTime: ComputeGaitSyncStartTime(prevSt, dom)); }
                finally { _insideDirectionalBlend = false; }
            }
            var ap0 = ActivePlayable;
            if (ap0.IsValid()) ap0.SetSpeed(0.0); // o pool segue a fase do blend (TickDirectionalBlend)
            return true;
        }

        /// <summary>Um clip que não é locomoção começou: o blend direcional sai junto com o crossfade dele.</summary>
        private void CancelDirectionalBlendForClip(float blendSeconds)
        {
            if (_insideDirectionalBlend) return;
            _dirRequested = false;
            _dirRequestFrame = -100;
            _dirFadeSeconds = Mathf.Max(0.02f, blendSeconds);
        }

        /// <summary>Avança a fase comum, pesos e a mistura raiz (chamado em UpdateCrossfadeAndLoop).</summary>
        private void TickDirectionalBlend(float dt)
        {
            if (!_root.IsValid() || !_dirMixer.IsValid()) return;
            bool requested = Application.isPlaying ? _dirRequestFrame >= Time.frameCount - 1 : _dirRequested;
            _dirRequested = false;
            float target = requested ? 1f : 0f;
            _dirRootWeight = Mathf.MoveTowards(_dirRootWeight, target, dt / Mathf.Max(0.02f, _dirFadeSeconds));
            float sw = Mathf.SmoothStep(0f, 1f, _dirRootWeight);
            _root.SetInputWeight(0, 1f - sw);
            _root.SetInputWeight(1, sw);
            if (_dirRootWeight <= 0f) return;

            // pesos suaves (≈0,12 s) para a diagonal não pular
            float k = Mathf.Clamp01(dt * 9f);
            float sum = 0f;
            for (int i = 0; i < 4; i++) { _dirW[i] = Mathf.Lerp(_dirW[i], _dirTargetW[i], k); sum += _dirW[i]; }
            if (sum > 1e-5f) for (int i = 0; i < 4; i++) _dirW[i] /= sum;

            float blendLen = 0f;
            for (int i = 0; i < 4; i++) if (_dirClipSrc[i] != null) blendLen += _dirW[i] * _dirClipSrc[i].length;
            if (!_playbackFrozen && blendLen > 0.05f) _dirPhase = Mathf.Repeat(_dirPhase + dt * _dirPlayback / blendLen, 1f);
            // o clip ativo do pool acompanha a fase (sair do blend para o andar puro não troca de pé)
            if (requested)
            {
                var ap = ActivePlayable;
                var pc = ap.IsValid() ? ap.GetAnimationClip() : null;
                if (pc != null && pc.length > 0.05f) ap.SetTime(Mathf.Repeat(_dirPhase + LeftContactOffset(pc), 1f) * pc.length);
            }
            for (int i = 0; i < 4; i++)
            {
                if (!_dirClips[i].IsValid()) continue;
                _dirMixer.SetInputWeight(i, _dirW[i]);
                var c = _dirClipSrc[i];
                _dirClips[i].SetTime(Mathf.Repeat(_dirPhase + LeftContactOffset(c), 1f) * c.length);
            }
        }
    }
}
