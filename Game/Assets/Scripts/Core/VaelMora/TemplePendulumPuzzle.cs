using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.VaelMora
{
    [Serializable]
    public struct VmVec3
    {
        public float X, Y, Z;
        public VmVec3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public override string ToString() => $"({X:0.##}, {Y:0.##}, {Z:0.##})";
    }

    public enum TimeShiftVerdict
    {
        Permitido = 0,
        PermitidoComEmpurrao = 1,  // alguém foi deslocado para o ponto livre mais próximo
        Negado = 2,                // anel pisca + som; ninguém troca
        AnelDormente = 3,
        EmRecarga = 4
    }

    public sealed class TimeShiftResult
    {
        public TimeShiftVerdict Verdict;
        public TimeLayer From, To;
        /// <summary>Posições finais do grupo (mesma ordem da entrada) — iguais às originais quando nada foi empurrado.</summary>
        public VmVec3[] FinalPositions;
        public int BlockedMemberIndex = -1;
        public bool Succeeded => Verdict == TimeShiftVerdict.Permitido || Verdict == TimeShiftVerdict.PermitidoComEmpurrao;
    }

    /// <summary>
    /// TimeShiftManager (lógica pura) com anti-travamento (Pass 2): antes de trocar de camada checa, na camada de destino,
    /// se cada membro do grupo está livre (sem sobreposição com geometria) E apoiado (não sobre o vazio).
    /// Bloqueado → tenta empurrar para o ponto livre mais próximo num raio pequeno; se não houver, nega.
    /// Exceção projetada: o truque de "trocar em cima da pedra firme" é naturalmente permitido porque a pedra existe nas 2 camadas.
    /// </summary>
    public sealed class TimeShiftManagerLogic
    {
        public const float DefaultCooldown = 0.6f;
        public const float NudgeMaxRadius = 1.6f;
        public const float NudgeStep = 0.4f;

        public TimeLayer Current { get; private set; } = TimeLayer.Presente;
        public bool Awakened { get; private set; }
        public float CooldownSeconds = DefaultCooldown;
        public float CooldownRemaining { get; private set; }
        public int TotalShifts { get; private set; }
        private readonly List<float> _recentShiftTimes = new List<float>();
        private float _clock;

        /// <summary>Banter "piscar no tempo": N trocas dentro da janela.</summary>
        public const int RapidShiftCount = 4;
        public const float RapidShiftWindow = 8f;

        public void Awaken() => Awakened = true;
        public void ForceLayer(TimeLayer l) => Current = l;

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            _clock += dt;
            CooldownRemaining = Math.Max(0f, CooldownRemaining - dt);
            _recentShiftTimes.RemoveAll(t => _clock - t > RapidShiftWindow);
        }

        public bool IsRapidShifting => _recentShiftTimes.Count >= RapidShiftCount;

        /// <param name="isFreeAndSupported">(camada destino, posição) → true se livre de geometria e com chão.</param>
        public TimeShiftResult TryShift(VmVec3[] party, Func<TimeLayer, VmVec3, bool> isFreeAndSupported)
        {
            var to = Current == TimeLayer.Presente ? TimeLayer.Passado : TimeLayer.Presente;
            var res = new TimeShiftResult { From = Current, To = to, FinalPositions = party != null ? (VmVec3[])party.Clone() : new VmVec3[0] };
            if (!Awakened) { res.Verdict = TimeShiftVerdict.AnelDormente; return res; }
            if (CooldownRemaining > 0f) { res.Verdict = TimeShiftVerdict.EmRecarga; return res; }

            bool nudged = false;
            for (int i = 0; i < res.FinalPositions.Length; i++)
            {
                var p = res.FinalPositions[i];
                if (isFreeAndSupported == null || isFreeAndSupported(to, p)) continue;
                if (TryFindNudge(to, p, isFreeAndSupported, out var q)) { res.FinalPositions[i] = q; nudged = true; continue; }
                res.Verdict = TimeShiftVerdict.Negado;
                res.BlockedMemberIndex = i;
                res.FinalPositions = (VmVec3[])party.Clone();
                return res;
            }

            Current = to;
            CooldownRemaining = CooldownSeconds;
            TotalShifts++;
            _recentShiftTimes.Add(_clock);
            res.Verdict = nudged ? TimeShiftVerdict.PermitidoComEmpurrao : TimeShiftVerdict.Permitido;
            return res;
        }

        private static bool TryFindNudge(TimeLayer to, VmVec3 p, Func<TimeLayer, VmVec3, bool> ok, out VmVec3 best)
        {
            for (float r = NudgeStep; r <= NudgeMaxRadius + 1e-4f; r += NudgeStep)
            {
                for (int k = 0; k < 8; k++)
                {
                    double a = k * Math.PI / 4.0;
                    var q = new VmVec3(p.X + (float)Math.Cos(a) * r, p.Y, p.Z + (float)Math.Sin(a) * r);
                    if (ok(to, q)) { best = q; return true; }
                }
            }
            best = p;
            return false;
        }
    }

    public enum TempleHazardKind { Nenhum = 0, OndaDeAcido = 1, AnelDeChoque = 2 }

    public enum TempleEventKind
    {
        RingAwakened, FirstShift, RapidShiftBanter, BarrierBlocked,
        Lock1ChainBroken, SentinelAttracted, Lock2ChannelProgress, Lock2SolarOverloaded, Lock2Interrupted,
        DefenseTelegraph, DefenseRetarget, DodgeSuccess, PlayerHitByDefense, Lock3Exposed, Lock3Closed, Lock3Broken,
        DomeDissolved, PendulumStabilized, MemoryAbsorbed, EastBridgeOpened, GoldenPathsLit
    }

    public sealed class TempleEvent
    {
        public TempleEventKind Kind;
        public TempleHazardKind Hazard;
        public float Value;
    }

    /// <summary>
    /// "A Sala dos Dois Tempos" (§2). Estados por camada + 3 travas + esquiva temporal.
    /// Presente: teto aberto (sol), ponte quebrada, ácido no piso baixo, barreiras mortas, sem sentinelas.
    /// Passado: teto fechado, ponte inteira, chão seco, barreiras ativas, Sentinelas de Cristal patrulhando.
    /// </summary>
    public sealed class TemplePendulumPuzzle
    {
        public const float Lock2ChannelSeconds = 4.0f;
        public const float Lock2DecayPerSecond = 1.5f;
        public const float DefenseTelegraphSeconds = 1.4f;
        /// <summary>Janela de esquiva = últimos X s do aviso. Trocar antes disso faz o mecanismo re-mirar na nova camada.</summary>
        public const float DodgeWindowSeconds = 0.6f;
        public const float DefenseRestSeconds = 1.2f;
        public const float Lock3ExposedSeconds = 3.5f;

        public readonly TimeShiftManagerLogic Time = new TimeShiftManagerLogic();
        public bool Lock1Broken { get; private set; }
        public bool Lock2Broken { get; private set; }
        public bool Lock3Broken { get; private set; }
        public bool Solved => Lock1Broken && Lock2Broken && Lock3Broken;
        public float Lock2Progress { get; private set; }
        public bool AureliaChanneling { get; private set; }
        public bool DefenseActive => Lock1Broken && Lock2Broken && !Lock3Broken;
        public TempleHazardKind PendingHazard { get; private set; }
        public TimeLayer PendingHazardLayer { get; private set; }
        public float TelegraphElapsed { get; private set; }
        public float Lock3ExposedRemaining { get; private set; }
        private float _defenseRest;
        private readonly HashSet<string> _deadBarriers = new HashSet<string>();
        private readonly List<TempleEvent> _events = new List<TempleEvent>();
        private bool _firstShiftDone;
        private bool _rapidBanterFired;

        public IReadOnlyList<TempleEvent> Events => _events;
        public void ClearEvents() => _events.Clear();
        private void Raise(TempleEventKind k, TempleHazardKind h = TempleHazardKind.Nenhum, float v = 0f) => _events.Add(new TempleEvent { Kind = k, Hazard = h, Value = v });

        public TimeLayer Layer => Time.Current;
        public bool IsPast => Time.Current == TimeLayer.Passado;

        /// <summary>Restaura o estado do Templo do Pêndulo a partir de um save carregado (sem disparar eventos repetidos).</summary>
        public void RestoreFromProgress(bool ringAwakened, bool firstShiftSeen, bool solved)
        {
            if (ringAwakened || solved) Time.Awaken();
            if (firstShiftSeen || solved) _firstShiftDone = true;
            if (solved)
            {
                Lock1Broken = true;
                Lock2Broken = true;
                Lock3Broken = true;
                AureliaChanneling = false;
                Lock3ExposedRemaining = 0f;
            }
            _events.Clear();
        }

        // --------- Estado do mundo por camada ---------
        public bool CeilingOpenSunbeam => !IsPast;
        public bool MainBridgeIntact => IsPast;
        public bool AcidOnLowFloor => !IsPast;
        public bool SentinelsActive => IsPast && !Solved;
        public bool IsBarrierActive(string barrierId) => IsPast && !Solved && !_deadBarriers.Contains(barrierId ?? "");
        public bool DomeActive => !Solved;
        /// <summary>Estátua de ANU: em pé no Passado (bloqueia passagem secreta), caída no Presente (vira rampa para um baú).</summary>
        public bool StatueStanding => IsPast;
        public bool StatueRampAvailable => !IsPast;
        /// <summary>A corrente só existe fisicamente no Passado (virou pó no Presente).</summary>
        public bool ChainPhysicallyPresent => IsPast && !Lock1Broken;

        /// <summary>Herói cruzou o pórtico: o Anel entra em ressonância e libera a Alternância Temporal.</summary>
        public bool EnterPortico()
        {
            if (Time.Awakened) return false;
            Time.Awaken();
            Raise(TempleEventKind.RingAwakened);
            return true;
        }

        public TimeShiftResult TryShift(VmVec3[] party, Func<TimeLayer, VmVec3, bool> isFreeAndSupported)
        {
            var r = Time.TryShift(party, isFreeAndSupported);
            if (!r.Succeeded) return r;
            if (!_firstShiftDone) { _firstShiftDone = true; Raise(TempleEventKind.FirstShift); }
            if (Time.IsRapidShifting && !_rapidBanterFired) { _rapidBanterFired = true; Raise(TempleEventKind.RapidShiftBanter); }
            if (AureliaChanneling && IsPast) { AureliaChanneling = false; Raise(TempleEventKind.Lock2Interrupted); }
            if (DefenseActive && PendingHazard != TempleHazardKind.Nenhum)
            {
                // Esquiva: só conta dentro da janela final do aviso; cedo demais = o mecanismo re-mira na nova realidade.
                if (TelegraphElapsed >= DefenseTelegraphSeconds - DodgeWindowSeconds)
                {
                    Raise(TempleEventKind.DodgeSuccess, PendingHazard);
                    PendingHazard = TempleHazardKind.Nenhum;
                    Lock3ExposedRemaining = Lock3ExposedSeconds;
                    Raise(TempleEventKind.Lock3Exposed);
                }
                else
                {
                    StartTelegraph();
                    Raise(TempleEventKind.DefenseRetarget, PendingHazard);
                }
            }
            return r;
        }

        /// <summary>Herói tentou atravessar uma barreira. No Presente ela está morta.</summary>
        public bool CanPassBarrier(string barrierId)
        {
            bool blocked = IsBarrierActive(barrierId);
            if (blocked) Raise(TempleEventKind.BarrierBlocked);
            return !blocked;
        }

        /// <summary>Trava 1: Valerius esmaga os elos com golpe de postura pesada — só no Passado.</summary>
        public bool TryValeriusHeavyStrikeOnChain(bool valeriusInRange)
        {
            if (Lock1Broken || !valeriusInRange || !ChainPhysicallyPresent) return false;
            Lock1Broken = true;
            Raise(TempleEventKind.Lock1ChainBroken);
            Raise(TempleEventKind.SentinelAttracted);
            return true;
        }

        /// <summary>Trava 2: Aurelia canaliza o feixe solar — só no Presente (teto aberto).</summary>
        public bool BeginAureliaChannel(bool aureliaOnPrismPedestal)
        {
            if (Lock2Broken || IsPast || !aureliaOnPrismPedestal) return false;
            AureliaChanneling = true;
            return true;
        }

        public void InterruptAurelia()
        {
            if (!AureliaChanneling) return;
            AureliaChanneling = false;
            Raise(TempleEventKind.Lock2Interrupted);
        }

        /// <summary>Trava 3: golpe final do [Portador] enquanto ela está exposta.</summary>
        public bool TryPortadorStrikeLock3()
        {
            if (!DefenseActive || Lock3ExposedRemaining <= 0f) return false;
            Lock3Broken = true;
            Lock3ExposedRemaining = 0f;
            PendingHazard = TempleHazardKind.Nenhum;
            Raise(TempleEventKind.Lock3Broken);
            Raise(TempleEventKind.DomeDissolved);
            Raise(TempleEventKind.PendulumStabilized);
            Raise(TempleEventKind.MemoryAbsorbed);
            Raise(TempleEventKind.EastBridgeOpened);
            Raise(TempleEventKind.GoldenPathsLit);
            return true;
        }

        public void Tick(float dt, bool partyOnHighSlabs = true)
        {
            if (dt <= 0f) return;
            Time.Tick(dt);

            if (!Lock2Broken)
            {
                if (AureliaChanneling && !IsPast && partyOnHighSlabs)
                {
                    Lock2Progress = Math.Min(Lock2ChannelSeconds, Lock2Progress + dt);
                    Raise(TempleEventKind.Lock2ChannelProgress, TempleHazardKind.Nenhum, Lock2Progress / Lock2ChannelSeconds);
                    if (Lock2Progress >= Lock2ChannelSeconds)
                    {
                        Lock2Broken = true;
                        AureliaChanneling = false;
                        Raise(TempleEventKind.Lock2SolarOverloaded);
                        _defenseRest = DefenseRestSeconds; // respiro antes da primeira onda de defesa
                        return;
                    }
                }
                else
                {
                    if (AureliaChanneling && !partyOnHighSlabs) InterruptAurelia();
                    Lock2Progress = Math.Max(0f, Lock2Progress - Lock2DecayPerSecond * dt);
                }
            }

            if (!DefenseActive) return;

            if (Lock3ExposedRemaining > 0f)
            {
                Lock3ExposedRemaining -= dt;
                if (Lock3ExposedRemaining <= 0f) { Lock3ExposedRemaining = 0f; Raise(TempleEventKind.Lock3Closed); _defenseRest = DefenseRestSeconds; }
                return;
            }

            if (PendingHazard == TempleHazardKind.Nenhum)
            {
                _defenseRest -= dt;
                if (_defenseRest <= 0f) { StartTelegraph(); Raise(TempleEventKind.DefenseTelegraph, PendingHazard); }
                return;
            }

            TelegraphElapsed += dt;
            if (TelegraphElapsed >= DefenseTelegraphSeconds)
            {
                // O ataque atinge a camada em que foi telegrafado; o jogador ainda está nela (não trocou na hora certa).
                if (PendingHazardLayer == Time.Current) Raise(TempleEventKind.PlayerHitByDefense, PendingHazard);
                PendingHazard = TempleHazardKind.Nenhum;
                _defenseRest = DefenseRestSeconds;
            }
        }

        private void StartTelegraph()
        {
            PendingHazardLayer = Time.Current;
            PendingHazard = IsPast ? TempleHazardKind.AnelDeChoque : TempleHazardKind.OndaDeAcido;
            TelegraphElapsed = 0f;
        }

        /// <summary>Herói no vão da ponte: no Presente não há apoio (cai no ácido).</summary>
        public bool HasSupportOverBridgeGap => MainBridgeIntact;
    }
}
