using System;

namespace PlanetDiscover.Core.Monsters
{
    /// <summary>Vetor 3D mínimo (Core não referencia a Unity). Y = altura.</summary>
    public struct GaitVec
    {
        public float X, Y, Z;
        public GaitVec(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static GaitVec operator +(GaitVec a, GaitVec b) => new GaitVec(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static GaitVec operator -(GaitVec a, GaitVec b) => new GaitVec(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static GaitVec operator *(GaitVec a, float s) => new GaitVec(a.X * s, a.Y * s, a.Z * s);
        public float FlatLength => (float)Math.Sqrt(X * X + Z * Z);
        public static float FlatDistance(GaitVec a, GaitVec b) => (a - b).FlatLength;
        public static GaitVec Lerp(GaitVec a, GaitVec b, float t) => a + (b - a) * t;
    }

    /// <summary>Direção local do deslocamento em relação ao rosto do personagem.</summary>
    public enum LocalMoveDirection { Idle, Forward, Backward, Left, Right }

    /// <summary>Como recuar antes do próximo ataque (nunca deslizar de costas).</summary>
    public enum RetreatStyle { None, BackStep, TurnAndWalk }

    /// <summary>
    /// Regras puras de locomoção sem foot sliding (testáveis sem a Unity):
    /// direção local (F/T/E/D) com histerese, playback casado com a passada do clip, quando girar no lugar
    /// e como recuar (passos curtos para trás ou virar e andar).
    /// </summary>
    public static class LocomotionGaitRules
    {
        public const float IdleSpeed = 0.15f;
        /// <summary>Acima disso o personagem deve virar no lugar com passos (não girar como pião).</summary>
        public const float TurnInPlaceThresholdDeg = 45f;
        /// <summary>Recuo maior que isso: vira de costas e anda; menor: passos curtos para trás.</summary>
        public const float TurnAndWalkMinMeters = 1.8f;
        /// <summary>Velocidade máxima de passo para trás de um quadrúpede/bípede (m/s) — passos curtos.</summary>
        public const float BackStepSpeedFraction = 0.42f;
        public const float MinPlayback = 0.30f;
        public const float MaxPlayback = 1.75f;

        /// <summary>
        /// Classifica a velocidade (x,z no mundo) em relação ao rosto (fx,fz normalizado).
        /// prev = direção do quadro anterior (histerese ~10° para não piscar entre clips).
        /// </summary>
        public static LocalMoveDirection Classify(float vx, float vz, float fx, float fz, LocalMoveDirection prev = LocalMoveDirection.Idle)
        {
            float speed = (float)Math.Sqrt(vx * vx + vz * vz);
            float idleCut = prev == LocalMoveDirection.Idle ? IdleSpeed : IdleSpeed * 0.6f;
            if (speed < idleCut) return LocalMoveDirection.Idle;
            float fl = (float)Math.Sqrt(fx * fx + fz * fz);
            if (fl < 1e-4f) return LocalMoveDirection.Forward;
            fx /= fl; fz /= fl;
            float dx = vx / speed, dz = vz / speed;
            float fwd = dx * fx + dz * fz;
            float right = dx * fz - dz * fx; // direita = (fz, -fx) para Y para cima (mão esquerda da Unity)
            const float h = 0.08f;
            float fwdBias = prev == LocalMoveDirection.Forward ? h : 0f;
            float backBias = prev == LocalMoveDirection.Backward ? h : 0f;
            float sideBias = (prev == LocalMoveDirection.Left || prev == LocalMoveDirection.Right) ? h : 0f;
            float aF = fwd + fwdBias, aB = -fwd + backBias, aS = Math.Abs(right) + sideBias;
            if (aF >= aB && aF >= aS) return LocalMoveDirection.Forward;
            if (aB >= aS) return LocalMoveDirection.Backward;
            return right < 0f ? LocalMoveDirection.Left : LocalMoveDirection.Right;
        }

        /// <summary>Playback que faz o pé apoiado andar exatamente à velocidade do chão (clamp contra slow-mo/hiper).</summary>
        public static float StrideMatchedPlayback(float groundSpeed, float clipStrideSpeed)
        {
            if (clipStrideSpeed <= 0.05f) return 1f;
            float r = groundSpeed / clipStrideSpeed;
            return r < MinPlayback ? MinPlayback : (r > MaxPlayback ? MaxPlayback : r);
        }

        /// <summary>Velocidade máxima no chão sem patinar para um clip (playback máximo).</summary>
        /// <summary>
        /// Há uma faixa de velocidades sem marcha que não patina? (teto do andar &lt; piso da corrida).
        /// Ex.: herói andar 0,94 m/s × 1,75 = 1,64 m/s; corrida 5,34 m/s × 0,60 = 3,2 m/s → precisa de trote.
        /// </summary>
        public static bool NeedsIntermediateGait(float walkStride, float runStride) =>
            walkStride > 0f && runStride > 0f && walkStride * MaxPlayback < runStride * GaitMinPlayback;

        /// <summary>Piso de playback das marchas de corrida no HeroAnimationController (MinGaitPlayback).</summary>
        public const float GaitMinPlayback = 0.60f;

        /// <summary>
        /// Blend 1D com fase única entre andar e correr para a faixa morta (andar já no teto de playback, correr
        /// ainda abaixo do piso). Peso do correr cresce linearmente na faixa; passada do ciclo misturado
        /// Sb = lerp(Sw, Sr, w) e ciclos/s = v / Sb, então o pé apoiado anda exatamente v. playbackWalk/Run
        /// = ciclos/s × duração de cada clip (os dois avançam o mesmo tempo normalizado).
        /// Retorna false fora da faixa (use o clip puro).
        /// </summary>
        public static bool PhaseSyncedWalkRunBlend(float speed, float walkNative, float walkLen, float runNative, float runLen,
            out float runWeight, out float walkPlayback, out float runPlayback)
        {
            runWeight = 0f; walkPlayback = 0f; runPlayback = 0f;
            if (walkNative <= 0f || runNative <= walkNative || walkLen <= 0f || runLen <= 0f) return false;
            float walkMax = walkNative * MaxPlayback, runMin = runNative * GaitMinPlayback;
            if (runMin <= walkMax || speed <= walkMax || speed >= runMin) return false;
            runWeight = (speed - walkMax) / (runMin - walkMax);
            float sw = walkNative * walkLen, sr = runNative * runLen;
            float sb = sw + (sr - sw) * runWeight;
            float cps = speed / Math.Max(1e-4f, sb);
            walkPlayback = cps * walkLen; runPlayback = cps * runLen;
            return true;
        }

        public static float MaxSlideFreeSpeed(float clipStrideSpeed) => Math.Max(0f, clipStrideSpeed) * MaxPlayback;

        /// <summary>Velocidade do pé apoiado em relação ao chão (m/s) = |chão − clip × playback|.</summary>
        public static float PlantedFootSlip(float groundSpeed, float clipStrideSpeed, float playback) =>
            Math.Abs(groundSpeed - clipStrideSpeed * playback);

        /// <summary>Parado e precisando girar mais que o limiar: toca virada no lugar (passos), não pião.</summary>
        public static bool ShouldTurnInPlace(float yawDeltaDeg, float groundSpeed) =>
            groundSpeed < IdleSpeed && Math.Abs(yawDeltaDeg) > TurnInPlaceThresholdDeg;

        /// <summary>Como recuar `neededMeters` (distância que falta até a distância preferida).</summary>
        public static RetreatStyle PlanRetreat(float neededMeters)
        {
            if (neededMeters <= 0.15f) return RetreatStyle.None;
            return neededMeters >= TurnAndWalkMinMeters ? RetreatStyle.TurnAndWalk : RetreatStyle.BackStep;
        }

        /// <summary>Curva de aceleração/frenagem suave (m/s) — vai de `current` a `target` sem degrau.</summary>
        public static float Approach(float current, float target, float accel, float decel, float dt)
        {
            float rate = target > current ? accel : decel;
            float d = rate * dt;
            if (Math.Abs(target - current) <= d) return target;
            return current + Math.Sign(target - current) * d;
        }
    }

    /// <summary>
    /// Planejador de pisadas de quadrúpede (trote em pares diagonais) com TRAVA DE PÉ:
    /// cada pé apoiado fica parado no mundo (velocidade zero = sem deslizar); quando o pé fica para trás
    /// da "casa" (projeção do quadril no chão) além do limiar, o par diagonal levanta e pousa à frente
    /// na direção do movimento — vale para frente, ré, lado, virada no lugar (as casas giram) e freio.
    /// Pernas: 0 = dianteira esq., 1 = dianteira dir., 2 = traseira esq., 3 = traseira dir.
    /// Pares: A = {0,3}, B = {1,2}.
    /// </summary>
    public sealed class QuadrupedFootPlanner
    {
        public const int LegCount = 4;
        /// <summary>Máximo de pernas (round 5: bípedes 2, quadrúpedes 4, multípedes até 8).</summary>
        public const int MaxLegs = 8;
        /// <summary>Trote diagonal do quadrúpede (ordem FL, FR, BL, BR).</summary>
        public static int PairOf(int leg) => (leg == 0 || leg == 3) ? 0 : 1;
        /// <summary>Pernas ativas.</summary>
        public int Legs { get; }
        /// <summary>Grupo que pisa junto: 4 pernas = diagonais; 2 = um pé por vez; 6/8 (ordem E,D por fileira) = tripé/
        /// alternado (fileira + lado par/ímpar).</summary>
        public int Group(int leg) => Legs == 4 ? PairOf(leg) : Legs == 2 ? leg : ((leg / 2) + (leg % 2)) % 2;

        public float LegLength { get; }
        public float RestStepThreshold { get; }   // parado/girando: passo quando o pé se afasta disso da casa
        public float MaxStride { get; }
        public float MinSwingSeconds { get; set; } = 0.10f;
        public float MaxSwingSeconds { get; set; } = 0.30f;
        public float LiftHeight { get; }
        public float DutyFactor { get; set; } = 0.58f;
        /// <summary>Fração de apoio cai ao correr (trote → galope com fase de voo curta).</summary>
        public float DutyForSpeed(float speed) => Clamp(DutyFactor - 0.035f * speed, 0.38f, DutyFactor);
        /// <summary>Casa andando mais rápido que isso por quadro = teleporte (replanta sem passos).</summary>
        public const float TeleportSpeed = 25f;
        /// <summary>false = quem usa o planner detecta o teleporte pela raiz (o rig de Unity): um tranco do corpo
        /// (recuo de golpe) move as casas rápido sem a raiz ter teleportado — os pés apoiados ficam, a perna absorve.</summary>
        public bool TeleportFromHomes { get; set; } = true;

        private readonly GaitVec[] _planted = new GaitVec[MaxLegs];
        private readonly GaitVec[] _foot = new GaitVec[MaxLegs];
        private readonly GaitVec[] _swingFrom = new GaitVec[MaxLegs];
        private readonly float[] _swingT = new float[MaxLegs];
        private readonly float[] _swingDur = new float[MaxLegs];
        private readonly bool[] _swinging = new bool[MaxLegs];
        private readonly GaitVec[] _prevHomes = new GaitVec[MaxLegs];
        private readonly GaitVec[] _homeVel = new GaitVec[MaxLegs];
        private float _settleTimer;
        private int _lastPair = 1;
        private bool _initialized;

        public QuadrupedFootPlanner(float legLength, int legs = 4)
        {
            Legs = Math.Max(2, Math.Min(MaxLegs, legs));
            LegLength = Math.Max(0.05f, legLength);
            RestStepThreshold = 0.30f * LegLength;
            MaxStride = 2.6f * LegLength;
            LiftHeight = 0.30f * LegLength;
        }

        public bool Initialized => _initialized;
        /// <summary>Velocidade da casa mais rápida no último Step (m/s): girando no lugar com o pivô fora do corpo, as
        /// casas andam mesmo com o corpo lógico parado.</summary>
        public float HomeSpeedMax { get; private set; }
        /// <summary>Alcance máximo do pé a partir da casa (m); além disso o pé derrapa (só em empurrões).</summary>
        public float MaxReach => MaxReachOverride > 0f ? Math.Min(MaxReachOverride, MaxReachFrac * LegLength) : MaxReachFrac * LegLength;
        /// <summary>Alcance geométrico real da perna (rigs com perna quase esticada na pose de bind); ≤0 = só a fração.</summary>
        public float MaxReachOverride { get; set; } = -1f;
        /// <summary>Alcance horizontal do pé (fração da perna) que o IK de 1 osso cobre sem esticar mais que ~16%
        /// com o corpo abaixado <see cref="CrouchFrac"/> em movimento.</summary>
        public const float MaxReachFrac = 0.65f;
        /// <summary>Quanto o corpo abaixa andando/correndo (fração da perna): dá folga às pernas como um bicho de verdade.</summary>
        public const float CrouchFrac = 0.07f;
        public const float MaxStretchFrac = 0.16f;
        /// <summary>True no quadro em que algum pé derrapou por exceder o alcance (knockback forte).</summary>
        public bool SkidThisFrame { get; private set; }
        public GaitVec Foot(int leg) => _foot[leg];
        public bool IsSwinging(int leg) => _swinging[leg];
        /// <summary>Round 6: muda o ponto de apoio de um pé plantado (o rig avisa onde o pé realmente pousou quando a perna
        /// não alcançou o alvo; senão o pé escorrega até o alvo quando o corpo chega perto).</summary>
        public void Replant(int leg, GaitVec p) { if (leg < 0 || leg >= Legs || _swinging[leg]) return; _planted[leg] = p; _foot[leg] = p; }
        private readonly bool[] _stepRequest = new bool[2];
        /// <summary>Pede um passo do par desta perna no próximo Step (ex.: pata torcida além do limite girando no lugar).</summary>
        public void RequestStep(int leg) { _stepRequest[Group(leg)] = true; }
        /// <summary>Trava de apoio com passagem direta (como o passo de recuperação do stagger): pé apoiado que passaria do
        /// alcance levanta NA HORA se o outro par está no chão, em vez de ser arrastado. Só arrasta se não houver como dar o passo.</summary>
        public bool StepInsteadOfSkid { get; set; }
        public float SwingProgress(int leg) => _swinging[leg] ? Clamp01(_swingT[leg] / Math.Max(1e-4f, _swingDur[leg])) : 0f;
        public int SwingingCount { get { int n = 0; for (int i = 0; i < Legs; i++) if (_swinging[i]) n++; return n; } }

        /// <summary>Sobe/desce do corpo sincronizado com as pisadas (0..1): máximo no meio do balanço.</summary>
        public float GaitBob
        {
            get
            {
                float b = 0f;
                for (int i = 0; i < Legs; i++) if (_swinging[i]) b = Math.Max(b, (float)Math.Sin(Math.PI * SwingProgress(i)));
                return b;
            }
        }

        public void Reset(GaitVec[] homes)
        {
            for (int i = 0; i < Legs; i++)
            {
                _planted[i] = homes[i];
                _foot[i] = homes[i];
                _swinging[i] = false;
                _swingT[i] = 0f;
                _prevHomes[i] = homes[i];
                _homeVel[i] = default;
            }
            _initialized = true;
        }

        /// <summary>Maior passada cuja meia varredura de apoio cabe em 80% do alcance (stride warping no IK).</summary>
        public float ReachStrideCap(float duty) => 1.6f * MaxReach / Math.Max(0.2f, duty);

        /// <summary>Passada (m) e cadência coerentes com a velocidade: passos mais longos ao correr, limitados.</summary>
        public float StrideForSpeed(float speed)
        {
            // cadência natural: ~2 Hz andando, ~3,6 Hz correndo a 5,6 m/s (cada par pisa uma vez por ciclo)
            float s = speed / (2.0f + 0.28f * speed);
            float min = RestStepThreshold * 1.6f;
            return s < min ? min : (s > MaxStride ? MaxStride : s);
        }

        /// <summary>
        /// Avança o planejador. homes = projeção atual de cada quadril no chão (já com a altura do chão sob ela);
        /// velocity = velocidade do corpo no mundo (m/s).
        /// </summary>
        public void Step(float dt, GaitVec[] homes, GaitVec velocity)
        {
            if (!_initialized) { Reset(homes); return; }
            if (dt <= 0f) return;
            // Velocidade de cada casa (inclui a rotação do corpo: virar no lugar move as casas dos quadris)
            float homeSpeedMax = 0f;
            for (int i = 0; i < Legs; i++)
            {
                GaitVec hv = (homes[i] - _prevHomes[i]) * (1f / dt);
                hv.Y = 0f;
                _homeVel[i] = hv;
                _prevHomes[i] = homes[i];
                homeSpeedMax = Math.Max(homeSpeedMax, hv.FlatLength);
            }
            if (TeleportFromHomes && homeSpeedMax > TeleportSpeed) { Reset(homes); return; } // teleporte/respawn: replanta
            HomeSpeedMax = homeSpeedMax;
            float speed = Math.Max(velocity.FlatLength, homeSpeedMax);
            float duty = DutyForSpeed(speed);
            // stride warping pelo alcance: meia varredura de apoio (passada·apoio/2) cabe em 80% do alcance da perna —
            // passada mais curta e cadência maior, em vez de pousar no limite e levantar o par logo em seguida
            float stride = Math.Min(StrideForSpeed(speed), ReachStrideCap(duty));
            bool moving = speed > 0.12f;
            float cycle = moving ? stride / speed : 0.6f;
            float swingDur = Clamp(cycle * (1f - duty), MinSwingSeconds, MaxSwingSeconds);
            // pouso adiantado: o pé apoiado varre ±meia passada de apoio em torno da casa
            float leadT = moving ? (cycle * duty * 0.5f) : 0f;

            // 1) balanço em andamento: alvo recalculado a cada quadro (o corpo segue andando)
            for (int i = 0; i < Legs; i++)
            {
                if (!_swinging[i]) continue;
                _swingT[i] += dt;
                GaitVec target = LandingTarget(homes[i], _homeVel[i], leadT);
                float t = Clamp01(_swingT[i] / _swingDur[i]);
                float e = t * t * (3f - 2f * t);
                GaitVec p = GaitVec.Lerp(_swingFrom[i], target, e);
                float stepLen = GaitVec.FlatDistance(_swingFrom[i], target);
                float lift = LiftHeight * Clamp(stepLen / Math.Max(1e-3f, RestStepThreshold * 2f), 0.35f, 1f);
                p.Y = _swingFrom[i].Y + (target.Y - _swingFrom[i].Y) * t + lift * (float)Math.Sin(Math.PI * t);
                _foot[i] = p;
                if (t >= 1f)
                {
                    _swinging[i] = false;
                    _planted[i] = target;
                    _foot[i] = target;
                }
            }

            // 2) quanto cada pé apoiado "ficou para trás" da casa
            float trigger = moving ? Math.Max(RestStepThreshold, stride * duty * 0.5f) : RestStepThreshold;
            float[] err = new float[MaxLegs];
            SkidThisFrame = false;
            for (int i = 0; i < Legs; i++)
            {
                if (_swinging[i]) continue;
                GaitVec desired = LandingTarget(homes[i], _homeVel[i], leadT);
                // Empurrão violento (knockback) além do alcance da perna: o pé ARRASTA (derrapagem real), nunca estica
                float reach = GaitVec.FlatDistance(_planted[i], homes[i]);
                if (reach > MaxReach && StepInsteadOfSkid && !PairSwinging(Group(i)))
                {
                    int otherPair = Group(i) == 0 ? 1 : 0;
                    // passagem direta: o par sai do chão já se o outro está apoiado (ou terminando o passo, ≥85%)
                    if (!PairSwinging(otherPair) || PairProgress(otherPair) >= 0.85f)
                    {
                        LiftPair(Group(i), swingDur); _stepRequest[Group(i)] = false;
                        continue;
                    }
                    // o outro par está no ar: segura a trava (perna estica um pouco) e passa o passo assim que ele pousar;
                    // só arrasta se o empurrão passar de 35% além do alcance
                    if (reach <= MaxReach * 1.35f) { _stepRequest[Group(i)] = true; err[i] = 0f; _foot[i] = _planted[i]; continue; }
                }
                if (reach > MaxReach)
                {
                    GaitVec dir = (_planted[i] - homes[i]) * (1f / reach);
                    GaitVec np = homes[i] + dir * MaxReach;
                    np.Y = _planted[i].Y;
                    _planted[i] = np;
                    SkidThisFrame = true;
                }
                err[i] = GaitVec.FlatDistance(_planted[i], desired);
                // apoiado: altura acompanha o chão sob o pé só quando o chão muda muito (sem afundar)
                _foot[i] = _planted[i];
            }

            // 3) trote: o par diagonal que mais precisa levanta, se o outro par já estiver no chão
            //    (correndo, aceita sobreposição quando o outro par passou de 60% — fase de voo curta)
            float pairErr0 = 0f, pairErr1 = 0f;
            for (int i = 0; i < Legs; i++) { if (Group(i) == 0) pairErr0 = Math.Max(pairErr0, err[i]); else pairErr1 = Math.Max(pairErr1, err[i]); }
            int want = -1;
            float threshold = trigger * 0.98f;
            if (pairErr0 >= threshold || pairErr1 >= threshold)
            {
                if (pairErr0 >= threshold && pairErr1 >= threshold) want = _lastPair == 0 ? 1 : 0;
                else want = pairErr0 >= pairErr1 ? 0 : 1;
            }
            else if (!moving)
            {
                // assentar: parado com um pé torto por um tempo → passo curto para a casa
                float worst = Math.Max(pairErr0, pairErr1);
                if (worst > RestStepThreshold * 0.35f) _settleTimer += dt; else _settleTimer = 0f;
                if (_settleTimer > 0.35f) { want = pairErr0 >= pairErr1 ? 0 : 1; _settleTimer = 0f; }
            }

            if (want < 0 && (_stepRequest[0] || _stepRequest[1]))
                want = _stepRequest[0] && _stepRequest[1] ? (_lastPair == 0 ? 1 : 0) : (_stepRequest[0] ? 0 : 1);
            if (want >= 0 && !PairSwinging(want))
            {
                int other = want == 0 ? 1 : 0;
                bool otherDown = !PairSwinging(other) || (speed > 3.0f && PairProgress(other) > 0.6f);
                float emergency = MaxReach * 0.8f;
                if (!otherDown && Math.Max(want == 0 ? pairErr0 : pairErr1, 0f) > emergency) otherDown = true;
                if (otherDown) { LiftPair(want, swingDur); _stepRequest[want] = false; }
            }
        }

        private GaitVec LandingTarget(GaitVec home, GaitVec velocity, float leadT)
        {
            GaitVec t = home;
            t.X += velocity.X * leadT;
            t.Z += velocity.Z * leadT;
            return t;
        }

        private void LiftPair(int pair, float swingDur)
        {
            for (int i = 0; i < Legs; i++)
            {
                if (Group(i) != pair || _swinging[i]) continue;
                _swinging[i] = true;
                _swingT[i] = 0f;
                _swingDur[i] = swingDur;
                _swingFrom[i] = _planted[i];
            }
            _lastPair = pair;
        }

        private bool PairSwinging(int pair)
        {
            for (int i = 0; i < Legs; i++) if (Group(i) == pair && _swinging[i]) return true;
            return false;
        }

        private float PairProgress(int pair)
        {
            float p = 1f;
            for (int i = 0; i < Legs; i++) if (Group(i) == pair && _swinging[i]) p = Math.Min(p, SwingProgress(i));
            return p;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Clamp(float v, float a, float b) => v < a ? a : (v > b ? b : v);
    }
}
