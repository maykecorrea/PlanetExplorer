namespace PlanetDiscover.Presentation.Audio
{
    /// <summary>
    /// Clique de botão que abre painel: toca SÓ o som de abrir. O clique é adiado até o fim do frame (LateUpdate) e
    /// descartado se um painel abriu no mesmo frame, antes OU depois do clique, ou há ≤ 0,1 s. Lógica pura (testável).
    /// </summary>
    public sealed class SfxClickGate
    {
        /// <summary>Janela em que um clique é considerado "o clique que abriu o painel".</summary>
        public const float SuppressSeconds = 0.1f;

        private bool _pending;
        private bool _pendingTab;
        private float _lastOpenAt = float.NegativeInfinity;

        public bool HasPending => _pending;

        /// <summary>Clique de botão (qualquer ordem em relação ao NoteOpen no mesmo frame). Vários no frame viram um só.</summary>
        public void NoteClick(bool tab)
        {
            _pending = true;
            _pendingTab = tab;
        }

        /// <summary>Um painel abriu agora (SfxBus.PanelChanged com open = true).</summary>
        public void NoteOpen(float now) => _lastOpenAt = now;

        /// <summary>Fim do frame: true = toque o clique (tab diz qual); false = nada ou suprimido pelo som de abrir.</summary>
        public bool TryFlush(float now, out bool tab)
        {
            tab = _pendingTab;
            if (!_pending) return false;
            _pending = false;
            return now - _lastOpenAt > SuppressSeconds;
        }
    }

    /// <summary>
    /// Investida do Boss: diz se ela ACERTOU o herói. O cérebro do Boss decide o golpe quando MoveStateTimer ≤ 0,35 s
    /// e aplica o dano no mesmo frame; sem evento público, o acerto é lido pela queda de HP do herói na janela do golpe
    /// (MoveStateTimer ≤ 0,4 s). Resolve ~0,1 s depois de a janela abrir (cobre a ordem Update do som × combate).
    /// </summary>
    public sealed class SfxChargeTracker
    {
        public enum Result { None, Hit, Miss }

        public const float StrikeWindowTimer = 0.4f;
        public const float ResolveAfterSeconds = 0.1f;

        private bool _active;
        private bool _resolved;
        private bool _hit;
        private int _lastHp;
        private float _windowAt;

        public Result Tick(bool charging, float moveTimer, int heroHp, float now)
        {
            if (!charging) { _active = false; return Result.None; }
            if (!_active)
            {
                _active = true;
                _resolved = false;
                _hit = false;
                _lastHp = heroHp;
                _windowAt = -1f;
            }
            if (_resolved) { _lastHp = heroHp; return Result.None; }

            bool inWindow = moveTimer <= StrikeWindowTimer;
            if (inWindow)
            {
                if (_windowAt < 0f) _windowAt = now;
                if (heroHp < _lastHp) _hit = true;
            }
            _lastHp = heroHp;

            if (inWindow && now - _windowAt >= ResolveAfterSeconds)
            {
                _resolved = true;
                return _hit ? Result.Hit : Result.Miss;
            }
            return Result.None;
        }
    }

    /// <summary>Quando tocar ground_incoming / telegraph_loop de uma skill de chão.</summary>
    public static class SfxTelegraphRules
    {
        public const float LeadSeconds = 1f;

        /// <summary>
        /// Atraso desde o cast para o aviso tocar ~1 s antes do impacto. impactIn = segundos até o impacto
        /// (HeroAnimationController.CurrentTimedAction.ImpactSeconds − TimedActionElapsed); ≤ 0 ou desconhecido = toca no cast.
        /// Impacto em ≤ 1 s (o caso das skills do herói, ~0,34 s) = 0: toca no cast.
        /// </summary>
        public static float DelayFromCast(float impactIn) => impactIn > LeadSeconds ? impactIn - LeadSeconds : 0f;
    }

    /// <summary>
    /// Janela de retry do Find da cena: depois de um evento de cena, tenta na hora e, se não ligou
    /// (InitializeRuntime ainda não rodou / WorldCombat nulo), de 1 em 1 s até no máximo 10 s. Aí desiste
    /// até o próximo evento, que reabre a janela.
    /// </summary>
    public sealed class SfxSceneBindRetry
    {
        public const float IntervalSeconds = 1f;
        public const float WindowSeconds = 10f;

        private bool _pending;
        private float _windowStart = float.NegativeInfinity;
        private float _nextTryAt = float.NegativeInfinity;

        public bool IsPending => _pending;

        /// <summary>Novo evento de cena (ou o nascimento do router): reabre a janela e libera um Find imediato.</summary>
        public void NoteSceneEvent(float now)
        {
            _pending = true;
            _windowStart = now;
            _nextTryAt = now;
        }

        /// <summary>Este frame deve fazer o Find? No máximo 1× por segundo, só dentro dos 10 s.</summary>
        public bool ShouldTry(float now)
        {
            if (!_pending) return false;
            if (now - _windowStart > WindowSeconds)
            {
                _pending = false;
                return false;
            }
            return now >= _nextTryAt;
        }

        /// <summary>Ligou a cena de combate ou a Nave-Mãe: para até o próximo evento.</summary>
        public void NoteBound() => _pending = false;

        /// <summary>Não ligou (Find vazio ou WorldCombat ainda nulo): espera 1 s. No fim da janela, desiste.</summary>
        public void NoteMiss(float now)
        {
            if (!_pending) return;
            if (now - _windowStart >= WindowSeconds)
            {
                _pending = false;
                return;
            }
            _nextTryAt = now + IntervalSeconds;
        }
    }

    /// <summary>Fogueira (Socket_Camp_*) e disco de checkpoint (Socket_Checkpoint_*): qual loop 3D prender ao socket.</summary>
    public static class SfxWorldSocketRules
    {
        public static string LoopName(string objectName)
        {
            if (string.IsNullOrEmpty(objectName) || !objectName.StartsWith("Socket_", System.StringComparison.Ordinal))
                return null;
            if (objectName.StartsWith("Socket_Camp_", System.StringComparison.Ordinal)) return "campfire_loop";
            if (objectName.StartsWith("Socket_Checkpoint_", System.StringComparison.Ordinal)) return "checkpoint_hum_loop";
            return null;
        }
    }
}
