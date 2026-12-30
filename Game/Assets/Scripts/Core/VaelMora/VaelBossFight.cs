using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.VaelMora
{
    /// <summary>Kit do Vael — O Mestre do Tempo (design do Mayke, t569u). Porrada = perto; Cajado = longe.</summary>
    public enum VaelSkill { None = -1, EcoDoPassado = 0, SentencaDoFuturo = 1, PenduloDaMandala = 2, MaosDosNichos = 3, EstaseDasCostelas = 4, Especial = 5, Porrada = 6, Cajado = 7 }

    /// <summary>Rostos do medalhão: esquerdo dourado (Passado), central âmbar (Presente), direito violeta (Futuro).</summary>
    public enum VaelFace { None = -1, Passado = 0, Presente = 1, Futuro = 2 }

    public enum VaelEventKind
    {
        SkillStart, Line, HeroHit, Strike,
        EchoTrail, EchoStrike, EchoDissipated,
        SentenceCircle, SentenceLocked, SentenceExplode,
        PendulumPlant, RingLit, RingExplode, ClockHands,
        BeamWarning, BeamStart, BeamEnd, DilationApplied,
        StasisSpheres, StasisChargeStart, StasisShot, StasisEnd, StasisInterrupted,
        KneelStart, KneelEnd,
        SpecialStart, SpecialTier, SpecialSilhouette, SpecialSilhouetteDetonate, SpecialSpiralPulse, SpecialImpact, BowStart, BowEnd,
        SkillEnd, Defeated
    }

    public struct VaelEvent
    {
        public VaelEventKind Kind;
        public VaelSkill Skill;
        public int Index;
        public VmVec2 Pos;
        public float Value;      // dano "por mil" do HP do herói (HeroHit), raio, ângulo…
        public string LineId;    // falas (VaelLines)
        public bool Dilation;    // o golpe aplica Dilatação Temporal
    }

    /// <summary>Geometria da arena que a mecânica precisa (preenchida pela arena: ArenaRings/NicheCrystals/MandalaFloor).</summary>
    public sealed class VaelArenaGeometry
    {
        public VmVec2 Center;
        public float ArenaRadius = 26f;
        /// <summary>Anéis de bronze da mandala, de dentro para fora: (raio interno, raio externo).</summary>
        public readonly List<(float inner, float outer)> Rings = new List<(float, float)>();
        public readonly List<VmVec2> Niches = new List<VmVec2>();
        /// <summary>Faixa azul segura do T2 do Especial (anel intermediário).</summary>
        public int SafeRingIndex => Rings.Count / 2;

        public static VaelArenaGeometry Default(VmVec2 center, float radius = 26f, int rings = 5, int niches = 4)
        {
            var g = new VaelArenaGeometry { Center = center, ArenaRadius = radius };
            float r0 = 4f, w = (radius - r0) / rings;
            for (int i = 0; i < rings; i++) g.Rings.Add((r0 + i * w + 0.35f, r0 + (i + 1) * w - 0.35f));
            for (int i = 0; i < niches; i++)
            {
                double a = Math.PI * 0.25 + i * Math.PI * 2 / niches;
                g.Niches.Add(new VmVec2(center.X + (float)Math.Sin(a) * (radius + 2f), center.Z + (float)Math.Cos(a) * (radius + 2f)));
            }
            return g;
        }

        public int RingAt(VmVec2 p)
        {
            float r = VmVec2.Distance(p, Center);
            for (int i = 0; i < Rings.Count; i++) if (r >= Rings[i].inner && r <= Rings[i].outer) return i;
            return -1;
        }
    }

    /// <summary>Dilatação Temporal: −40% de movimento por 4 s (renova no contato).</summary>
    public sealed class VaelTemporalDilation
    {
        public const float Seconds = 4f, MoveMultiplierWhileActive = 0.6f;
        public float Remaining { get; private set; }
        public bool Active => Remaining > 0f;
        public float MoveMultiplier => Active ? MoveMultiplierWhileActive : 1f;
        public void Apply() => Remaining = Seconds;
        public void Tick(float dt) { if (Remaining > 0f) Remaining = Math.Max(0f, Remaining - dt); }
    }

    /// <summary>Barra fantasma: segura o valor anterior por 0,4 s e então desce até o HP real.</summary>
    public sealed class VaelGhostBar
    {
        public const float Delay = 0.4f, DrainPerSecond = 0.6f;
        public float Value { get; private set; } = 1f;
        public float Target { get; private set; } = 1f;
        private float _hold;
        public void Set(float fraction)
        {
            if (fraction < Target) { if (_hold <= 0f) _hold = Delay; }
            else Value = Math.Max(Value, fraction);
            Target = fraction;
        }
        public void Tick(float dt)
        {
            if (_hold > 0f) { _hold -= dt; return; }
            if (Value > Target) Value = Math.Max(Target, Value - DrainPerSecond * dt);
        }
    }

    /// <summary>
    /// Luta do Vael (lógica pura, testável): 5 skills + Especial em 65%/25% (ou Pêndulo 100%), porrada/cajado por distância,
    /// sem barra de postura/stagger (GUARDIANS_DESIGN, Consistência): punição só nas recuperações — estase interrompida no cristal (ajoelha 4 s) e tronco curvado 5 s pós-Especial, Dilatação Temporal, barra fantasma.
    /// A apresentação passa a posição do herói e a esquiva; recebe eventos (golpes no herói, VFX, falas).
    /// </summary>
    public sealed class VaelBossFight
    {
        // ---- números de design
        // +200% (3x) base HP aligned with BossEncounterCatalog (105k Vael 2x / 39k CrystalGuardian 1x).
        public const int BaseMaxHp = 105000;
        public const int Encounter1xHp = 39000;
        public const float EchoDelay = 2.5f, EchoTrailLinger = 0.6f, EcoWindup = 1.0f;
        public const float SentenceCircleSeconds = 1.8f, SentenceEarlyDashFraction = 0.7f, SentenceRadius = 3.5f; public const int SentenceCircles = 3;
        public const float PendulumPlant = 1.2f, RingStep = 0.6f, RingFuse = 0.9f, ClockHandDegPerSec = 40f, ClockHandHalfWidthDeg = 5f;
        public const float NicheWindup = 1.4f, BeamWarningLead = 1.2f, BeamSeconds = 4f, BeamHalfWidth = 1.2f, BeamTickInterval = 0.8f;
        public const float StasisWindup = 1.0f, StasisSeconds = 6f, StasisRadius = 3.5f, StasisCharge = 3.0f, StasisTimeScale = 0.12f, StasisShotHalfWidth = 2f;
        public const float KneelSeconds = 4f, BowSeconds = 5f;
        public const float SpecialSeconds = 11f, SpecialT2 = 3.5f, SpecialT3 = 7.5f, SpecialImpactAt = 10.6f, SpecialTrigger1 = 0.65f, SpecialTrigger2 = 0.25f;
        public const float MeleeRange = 9f, PorradaWindup = 0.9f, CajadoWindup = 1.0f;
        public static readonly Dictionary<string, float> Dmg = new Dictionary<string, float>
        {
            { "porrada", 160f }, { "cajado", 110f }, { "eco", 150f }, { "echo", 120f }, { "sentenca", 140f }, { "anel", 130f }, { "ponteiro", 90f },
            { "feixe", 70f }, { "estase", 260f }, { "t1", 120f }, { "t2", 150f }, { "t3", 350f },
        };

        public readonly BossEncounterTier Tier;
        public readonly BossTierStats TierStats;
        public int Level => TierStats.Level;
        public float Scale => TierStats.VisualScaleMultiplier;
        public readonly VaelArenaGeometry Arena;
        public int MaxHp { get; }
        public int Hp { get; private set; }
        public float HpFraction => Hp / (float)MaxHp;
        public float PendulumCharge { get; private set; }
        public bool Started { get; private set; }
        public bool Defeated => Hp <= 0;
        public VaelSkill Current { get; private set; } = VaelSkill.None;
        public float SkillTime { get; private set; }
        public VaelFace PreparedFace => FaceOf(Current);
        public float KneelRemaining { get; private set; }
        public float BowRemaining { get; private set; }
        public bool Kneeling => KneelRemaining > 0f;
        public bool Bowing => BowRemaining > 0f;
        /// <summary>Cristal do peito exposto (carga da estase, ajoelhado, curvado após o Especial).</summary>
        public bool CrystalVulnerable => Kneeling || Bowing || (Current == VaelSkill.EstaseDasCostelas && StasisCharging);
        public bool Channeling => Current == VaelSkill.MaosDosNichos && SkillTime >= NicheWindup && SkillTime < NicheWindup + BeamSeconds;
        public readonly VaelTemporalDilation Dilation = new VaelTemporalDilation();
        public readonly VaelGhostBar Ghost = new VaelGhostBar();
        public bool Special65Done { get; private set; }
        public bool Special25Done { get; private set; }
        public int SpecialTier { get; private set; } = -1;

        // estado das mecânicas (expostos para testes/apresentação)
        public float EchoStrikeAt { get; private set; } = -1f;   // tempo absoluto do golpe original
        public float EchoAngleDeg { get; private set; }
        /// <summary>Trajeto gravado no golpe original (o eco repete este, mesmo que um novo Eco já tenha mirado outro lado).</summary>
        public float EchoTrailAngleDeg { get; private set; }
        public bool EchoPending { get; private set; }
        public VmVec2 SentenceCenter { get; private set; }
        public int SentenceIndex { get; private set; } = -1;
        public float SentenceProgress { get; private set; }
        public bool SentenceLockArmed { get; private set; }
        public VmVec2 SentenceLockPos { get; private set; }
        public bool PendulumOutsideIn { get; private set; }
        public readonly List<int> RingOrder = new List<int>();
        public float ClockAngleDeg { get; private set; }
        public bool ClockActive { get; private set; }
        public readonly List<VmVec2> StasisSpheres = new List<VmVec2>();
        public bool StasisCharging { get; private set; }
        public float StasisChargeT { get; private set; }

        public float Time { get; private set; }
        private float _idleT = 1.5f, _beamIcd, _histT;
        private int _cycle, _fillerToggle;
        private bool _specialQueued, _sentenceExploded;
        private bool _malakorLineEmitted, _finalPhaseLineEmitted;
        private VmVec2 _hero, _vaelPos;
        private float _vaelFacingDeg;
        private readonly List<VmVec2> _history = new List<VmVec2>();
        private readonly List<VmVec2> _specialSil = new List<VmVec2>();
        private int _ringNextLit, _ringNextBoom, _silNext, _spiralNext;
        private bool _shotFired;
        private VmVec2 _shotAim;
        private static readonly VaelSkill[] Rotation = { VaelSkill.EcoDoPassado, VaelSkill.SentencaDoFuturo, VaelSkill.PenduloDaMandala, VaelSkill.MaosDosNichos, VaelSkill.EstaseDasCostelas };
        private readonly Random _rng;

        public VaelBossFight(VaelArenaGeometry arena, int maxHp = BaseMaxHp, int seed = 7)
        {
            Arena = arena ?? VaelArenaGeometry.Default(new VmVec2(0f, 0f));
            Tier = maxHp == Encounter1xHp ? BossEncounterTier.Encounter1x : BossEncounterTier.Rematch2x;
            TierStats = BossEncounterCatalog.GetStats(BossEncounterCatalog.IdVaelMoraVael, Tier);
            bool isCanonical = maxHp == BaseMaxHp || maxHp == Encounter1xHp;
            MaxHp = Hp = isCanonical ? TierStats.MaxHp : maxHp;
            _vaelPos = Arena.Center;
            _rng = new Random(seed);
        }

        public VaelBossFight(VaelArenaGeometry arena, BossEncounterTier tier, int seed = 7)
        {
            Arena = arena ?? VaelArenaGeometry.Default(new VmVec2(0f, 0f));
            Tier = tier;
            TierStats = BossEncounterCatalog.GetStats(BossEncounterCatalog.IdVaelMoraVael, tier);
            MaxHp = Hp = TierStats.MaxHp;
            _vaelPos = Arena.Center;
            _rng = new Random(seed);
        }

        public float HitDamage(float perThousand) => perThousand * TierStats.DamageMultiplier;

        public static VaelFace FaceOf(VaelSkill s)
        {
            switch (s)
            {
                case VaelSkill.EcoDoPassado: return VaelFace.Passado;
                case VaelSkill.SentencaDoFuturo: case VaelSkill.MaosDosNichos: return VaelFace.Futuro;
                case VaelSkill.PenduloDaMandala: case VaelSkill.EstaseDasCostelas: return VaelFace.Presente;
                default: return VaelFace.None;
            }
        }

        public static string LineFor(VaelSkill s)
        {
            switch (s)
            {
                case VaelSkill.EcoDoPassado: return "vael.eco";
                case VaelSkill.SentencaDoFuturo: return "vael.sentenca";
                case VaelSkill.PenduloDaMandala: return "vael.pendulo";
                case VaelSkill.MaosDosNichos: return "vael.maos";
                case VaelSkill.EstaseDasCostelas: return "vael.estase";
                case VaelSkill.Especial: return "vael.especial";
                default: return null;
            }
        }

        public void Begin(List<VaelEvent> ev) { if (Started) return; Started = true; ev?.Add(new VaelEvent { Kind = VaelEventKind.Line, LineId = "vael.intro" }); }

        /// <summary>Esquiva do herói. Antes dos últimos 30% do fechamento da Sentença, o próximo círculo trava no destino.</summary>
        public void NotifyDash(VmVec2 destination, List<VaelEvent> ev)
        {
            if (Current != VaelSkill.SentencaDoFuturo || SentenceIndex < 0 || _sentenceExploded) return;
            if (SentenceProgress < SentenceEarlyDashFraction && SentenceIndex < SentenceCircles - 1)
            {
                SentenceLockArmed = true; SentenceLockPos = destination;
                ev?.Add(new VaelEvent { Kind = VaelEventKind.SentenceLocked, Skill = Current, Index = SentenceIndex + 1, Pos = destination });
            }
        }

        /// <summary>Golpe do herói. atFeet = acerto nos pés (só dano, sem postura); ranged/cristal = acerto no Cristal do Peito.</summary>
        public void ApplyHit(int damage, bool heavy, bool atFeet, bool onCrystal, List<VaelEvent> ev)
        {
            if (!Started || Defeated) return;
            float mult = 1f;
            if (Kneeling) mult = 1.5f;
            if (Bowing && onCrystal) mult = 3f;          // janela de crítico massivo (Espada do Destino)
            if (Channeling) mult *= 1.3f;                 // punir enquanto canaliza os feixes
            int before = Hp;
            Hp = Math.Max(0, Hp - (int)Math.Round(damage * mult));
            Ghost.Set(HpFraction);
            // Única interrupção do Vael: dano no cristal durante a carga da Estase → recuperação da animação (ajoelha 4 s).
            if (Current == VaelSkill.EstaseDasCostelas && StasisCharging && onCrystal)
            {
                ev?.Add(new VaelEvent { Kind = VaelEventKind.StasisInterrupted, Skill = Current });
                EndSkill(ev); StartKneel(ev);
            }
            CheckSpecialThresholds(before, ev);
            if (Defeated) { EndSkill(ev); ev?.Add(new VaelEvent { Kind = VaelEventKind.Line, LineId = "vael.derrota" }); ev?.Add(new VaelEvent { Kind = VaelEventKind.Defeated }); }
        }

        private void CheckSpecialThresholds(int beforeHp, List<VaelEvent> ev)
        {
            float b = beforeHp / (float)MaxHp, a = HpFraction;
            if (!Special65Done && b > SpecialTrigger1 && a <= SpecialTrigger1) { Special65Done = true; _specialQueued = true; }
            if (!_finalPhaseLineEmitted && !Defeated && b > 0.30f && a <= 0.30f)
            {
                _finalPhaseLineEmitted = true;
                ev?.Add(new VaelEvent { Kind = VaelEventKind.Line, LineId = "vael.fasefinal" });
            }
            if (!Special25Done && b > SpecialTrigger2 && a <= SpecialTrigger2) { Special25Done = true; _specialQueued = true; }
        }

        private void StartKneel(List<VaelEvent> ev)
        {
            if (Current != VaelSkill.Especial) EndSkill(ev);
            KneelRemaining = KneelSeconds;
            ev?.Add(new VaelEvent { Kind = VaelEventKind.KneelStart, Value = KneelSeconds });
            ev?.Add(new VaelEvent { Kind = VaelEventKind.Line, LineId = "vael.ajoelha" });
        }

        /// <summary>Escala de tempo do herói (estase = câmera lenta extrema dentro das esferas).</summary>
        public float HeroTimeScaleAt(VmVec2 p)
        {
            if (Current != VaelSkill.EstaseDasCostelas) return 1f;
            foreach (var s in StasisSpheres) if (VmVec2.Distance(s, p) <= StasisRadius) return StasisTimeScale;
            return 1f;
        }

        public float HeroMoveMultiplier => Dilation.MoveMultiplier;

        public void Tick(float dt, VmVec2 hero, VmVec2 vaelPos, float vaelFacingDeg, List<VaelEvent> ev)
        {
            if (!Started || Defeated) return;
            Time += dt; _lastDt = dt; _hero = hero; _vaelPos = vaelPos; _vaelFacingDeg = vaelFacingDeg;
            Dilation.Tick(dt); Ghost.Tick(dt);
            if (!_malakorLineEmitted && Time >= 3.4f)
            {
                _malakorLineEmitted = true;
                ev?.Add(new VaelEvent { Kind = VaelEventKind.Line, LineId = "vael.malakor" });
            }
            _histT += dt; if (_histT >= 0.6f) { _histT = 0f; _history.Add(hero); if (_history.Count > 3) _history.RemoveAt(0); }
            if (_beamIcd > 0f) _beamIcd -= dt;
            if (PendulumCharge >= 100f && !Special65Done && !Special25Done && Current == VaelSkill.None) _specialQueued = true;

            TickEcho(ev);

            if (KneelRemaining > 0f) { KneelRemaining -= dt; if (KneelRemaining <= 0f) ev?.Add(new VaelEvent { Kind = VaelEventKind.KneelEnd }); return; }
            if (BowRemaining > 0f) { BowRemaining -= dt; if (BowRemaining <= 0f) ev?.Add(new VaelEvent { Kind = VaelEventKind.BowEnd }); return; }

            if (Current == VaelSkill.None)
            {
                if (_specialQueued) { _specialQueued = false; StartSkill(VaelSkill.Especial, ev); return; }
                _idleT -= dt;
                if (_idleT <= 0f) StartSkill(ChooseNext(), ev);
                return;
            }
            SkillTime += dt;
            switch (Current)
            {
                case VaelSkill.Porrada: TickPorrada(ev); break;
                case VaelSkill.Cajado: TickCajado(ev); break;
                case VaelSkill.EcoDoPassado: TickEco(ev); break;
                case VaelSkill.SentencaDoFuturo: TickSentenca(ev); break;
                case VaelSkill.PenduloDaMandala: TickPendulo(ev); break;
                case VaelSkill.MaosDosNichos: TickMaos(ev); break;
                case VaelSkill.EstaseDasCostelas: TickEstase(ev); break;
                case VaelSkill.Especial: TickEspecial(ev); break;
            }
        }

        private VaelSkill ChooseNext()
        {
            float d = VmVec2.Distance(_hero, _vaelPos);
            // entre skills, um golpe básico: porrada se perto, cajado se longe
            if ((_fillerToggle++ & 1) == 1) return d <= MeleeRange ? VaelSkill.Porrada : VaelSkill.Cajado;
            return Rotation[_cycle++ % Rotation.Length];
        }

        /// <summary>Força uma skill (testes/depuração).</summary>
        public void ForceSkill(VaelSkill s, List<VaelEvent> ev) { EndSkill(null); KneelRemaining = 0f; BowRemaining = 0f; StartSkill(s, ev); }

        private void StartSkill(VaelSkill s, List<VaelEvent> ev)
        {
            Current = s; SkillTime = 0f;
            ev?.Add(new VaelEvent { Kind = VaelEventKind.SkillStart, Skill = s, Index = (int)FaceOf(s) });
            var line = LineFor(s); if (line != null) ev?.Add(new VaelEvent { Kind = VaelEventKind.Line, Skill = s, LineId = line });
            if (s <= VaelSkill.EstaseDasCostelas && s >= VaelSkill.EcoDoPassado) PendulumCharge = Math.Min(100f, PendulumCharge + 12f);
            switch (s)
            {
                case VaelSkill.EcoDoPassado: EchoAngleDeg = AngleTo(_hero); break;
                case VaelSkill.SentencaDoFuturo: SentenceIndex = -1; SentenceLockArmed = false; _sentenceExploded = false; break;
                case VaelSkill.PenduloDaMandala:
                    PendulumOutsideIn = _rng.Next(2) == 0; RingOrder.Clear();
                    for (int i = 0; i < Arena.Rings.Count; i++) RingOrder.Add(PendulumOutsideIn ? Arena.Rings.Count - 1 - i : i);
                    _ringNextLit = 0; _ringNextBoom = 0; ClockActive = HpFraction < 0.5f; ClockAngleDeg = 0f;
                    break;
                case VaelSkill.MaosDosNichos: break;
                case VaelSkill.EstaseDasCostelas: StasisSpheres.Clear(); StasisCharging = false; StasisChargeT = 0f; _shotFired = false; break;
                case VaelSkill.Especial:
                    SpecialTier = -1; _specialSil.Clear(); _specialSil.AddRange(_history); _silNext = 0; _spiralNext = 0; PendulumCharge = 0f;
                    ev?.Add(new VaelEvent { Kind = VaelEventKind.SpecialStart });
                    break;
            }
        }

        private void EndSkill(List<VaelEvent> ev)
        {
            if (Current == VaelSkill.None) return;
            if (Current == VaelSkill.EstaseDasCostelas) { StasisSpheres.Clear(); StasisCharging = false; ev?.Add(new VaelEvent { Kind = VaelEventKind.StasisEnd }); }
            if (Current == VaelSkill.MaosDosNichos && SkillTime >= NicheWindup) ev?.Add(new VaelEvent { Kind = VaelEventKind.BeamEnd });
            ev?.Add(new VaelEvent { Kind = VaelEventKind.SkillEnd, Skill = Current });
            Current = VaelSkill.None; SkillTime = 0f; ClockActive = false;
            _idleT = HpFraction < 0.5f ? 0.8f : 1.2f;
        }

        // ---------- básicos
        private void TickPorrada(List<VaelEvent> ev)
        {
            if (Crossed(PorradaWindup))
            {
                ev?.Add(new VaelEvent { Kind = VaelEventKind.Strike, Skill = Current, Pos = _vaelPos, Value = MeleeRange });
                if (VmVec2.Distance(_hero, _vaelPos) <= MeleeRange && Math.Abs(DeltaDeg(AngleTo(_hero), _vaelFacingDeg)) <= 70f) Hit(ev, "porrada", _hero);
            }
            if (SkillTime >= PorradaWindup + 0.7f) EndSkill(ev);
        }

        private VmVec2 _boltTarget;
        private void TickCajado(List<VaelEvent> ev)
        {
            if (Crossed(0.05f)) _boltTarget = _hero;
            if (Crossed(CajadoWindup))
            {
                ev?.Add(new VaelEvent { Kind = VaelEventKind.Strike, Skill = Current, Pos = _boltTarget, Value = 2.5f });
                if (VmVec2.Distance(_hero, _boltTarget) <= 2.5f) Hit(ev, "cajado", _hero);
            }
            if (SkillTime >= CajadoWindup + 0.6f) EndSkill(ev);
        }

        // ---------- 1. Eco do Passado
        private void TickEco(List<VaelEvent> ev)
        {
            if (Crossed(EcoWindup))
            {
                EchoStrikeAt = Time; EchoPending = true; EchoTrailAngleDeg = EchoAngleDeg;
                ev?.Add(new VaelEvent { Kind = VaelEventKind.Strike, Skill = Current, Value = EchoAngleDeg });
                ev?.Add(new VaelEvent { Kind = VaelEventKind.EchoTrail, Skill = Current, Value = EchoAngleDeg });
                if (InHalf(_hero, EchoAngleDeg)) Hit(ev, "eco", _hero);
            }
            if (SkillTime >= EcoWindup + 0.8f) EndSkill(ev); // Vael já parte para outro movimento enquanto o eco espera
        }

        /// <summary>A silhueta repete o golpe 2,5 s depois no MESMO trajeto, independente do que Vael estiver fazendo.</summary>
        private void TickEcho(List<VaelEvent> ev)
        {
            if (!EchoPending) return;
            if (Time >= EchoStrikeAt + EchoDelay)
            {
                EchoPending = false;
                ev?.Add(new VaelEvent { Kind = VaelEventKind.EchoStrike, Skill = VaelSkill.EcoDoPassado, Value = EchoTrailAngleDeg });
                if (InHalf(_hero, EchoTrailAngleDeg)) Hit(ev, "echo", _hero, VaelSkill.EcoDoPassado);
                ev?.Add(new VaelEvent { Kind = VaelEventKind.EchoDissipated, Skill = VaelSkill.EcoDoPassado });
            }
        }

        public bool InHalf(VmVec2 p, float angleDeg) => VmVec2.Distance(p, _vaelPos) <= Arena.ArenaRadius && Math.Abs(DeltaDeg(AngleTo(p), angleDeg)) <= 90f;

        // ---------- 2. Sentença do Futuro
        private void TickSentenca(List<VaelEvent> ev)
        {
            float t = SkillTime - 0.6f; // braços apontam
            if (t < 0f) return;
            int idx = Math.Min(SentenceCircles - 1, (int)(t / SentenceCircleSeconds));
            if (idx != SentenceIndex)
            {
                SentenceIndex = idx; _sentenceExploded = false;
                SentenceCenter = SentenceLockArmed ? SentenceLockPos : _hero;
                SentenceLockArmed = false;
                ev?.Add(new VaelEvent { Kind = VaelEventKind.SentenceCircle, Skill = Current, Index = idx, Pos = SentenceCenter, Value = SentenceRadius });
            }
            SentenceProgress = Math.Min(1f, (t - idx * SentenceCircleSeconds) / SentenceCircleSeconds);
            if (!_sentenceExploded && t >= (idx + 1) * SentenceCircleSeconds - 1e-4f)
            {
                _sentenceExploded = true;
                ev?.Add(new VaelEvent { Kind = VaelEventKind.SentenceExplode, Skill = Current, Index = idx, Pos = SentenceCenter, Value = SentenceRadius });
                if (VmVec2.Distance(_hero, SentenceCenter) <= SentenceRadius) Hit(ev, "sentenca", _hero);
                if (idx == SentenceCircles - 1) EndSkill(ev);
            }
        }

        // ---------- 3. Pêndulo da Mandala
        public float RingLitTime(int seq) => PendulumPlant + seq * RingStep;
        public float RingExplodeTime(int seq) => RingLitTime(seq) + RingFuse;

        private void TickPendulo(List<VaelEvent> ev)
        {
            if (Crossed(PendulumPlant)) ev?.Add(new VaelEvent { Kind = VaelEventKind.PendulumPlant, Skill = Current, Pos = Arena.Center });
            while (_ringNextLit < RingOrder.Count && SkillTime >= RingLitTime(_ringNextLit))
            { ev?.Add(new VaelEvent { Kind = VaelEventKind.RingLit, Skill = Current, Index = RingOrder[_ringNextLit], Value = _ringNextLit }); _ringNextLit++; }
            while (_ringNextBoom < RingOrder.Count && SkillTime >= RingExplodeTime(_ringNextBoom))
            {
                int ring = RingOrder[_ringNextBoom];
                ev?.Add(new VaelEvent { Kind = VaelEventKind.RingExplode, Skill = Current, Index = ring, Value = _ringNextBoom });
                if (Arena.RingAt(_hero) == ring) Hit(ev, "anel", _hero);
                _ringNextBoom++;
            }
            float end = RingExplodeTime(RingOrder.Count - 1) + 0.6f;
            if (ClockActive && SkillTime >= PendulumPlant)
            {
                float prev = ClockAngleDeg;
                ClockAngleDeg = (SkillTime - PendulumPlant) * ClockHandDegPerSec; // horário
                ev?.Add(new VaelEvent { Kind = VaelEventKind.ClockHands, Skill = Current, Value = ClockAngleDeg });
                float a = AngleFromCenter(_hero), r = VmVec2.Distance(_hero, Arena.Center);
                if (r > 2f && _beamIcd <= 0f && (Math.Abs(DeltaDeg(a, ClockAngleDeg)) <= ClockHandHalfWidthDeg || Math.Abs(DeltaDeg(a, ClockAngleDeg + 180f)) <= ClockHandHalfWidthDeg))
                { _beamIcd = 0.6f; Hit(ev, "ponteiro", _hero); }
            }
            if (SkillTime >= end) EndSkill(ev);
        }

        // ---------- 4. Mãos dos Nichos
        private void TickMaos(List<VaelEvent> ev)
        {
            if (Crossed(NicheWindup - BeamWarningLead))
                for (int i = 0; i < Arena.Niches.Count; i++) ev?.Add(new VaelEvent { Kind = VaelEventKind.BeamWarning, Skill = Current, Index = i, Pos = Arena.Niches[i] });
            if (Crossed(NicheWindup))
                for (int i = 0; i < Arena.Niches.Count; i++) ev?.Add(new VaelEvent { Kind = VaelEventKind.BeamStart, Skill = Current, Index = i, Pos = Arena.Niches[i] });
            if (Channeling && _beamIcd <= 0f)
            {
                for (int i = 0; i < Arena.Niches.Count; i++)
                    if (SegDist(_hero, Arena.Niches[i], _vaelPos) <= BeamHalfWidth)
                    { _beamIcd = BeamTickInterval; Hit(ev, "feixe", _hero, Current, true); break; }
            }
            if (SkillTime >= NicheWindup + BeamSeconds) EndSkill(ev);
        }

        // ---------- 5. Estase das Costelas
        private void TickEstase(List<VaelEvent> ev)
        {
            if (Crossed(StasisWindup))
            {
                int n = HpFraction > 0.5f ? 3 : 4;
                StasisSpheres.Clear(); StasisSpheres.Add(_hero);
                for (int i = 1; i < n; i++)
                {
                    double a = _rng.NextDouble() * Math.PI * 2; float r = (float)(6 + _rng.NextDouble() * (Arena.ArenaRadius - 10));
                    StasisSpheres.Add(new VmVec2(Arena.Center.X + (float)Math.Sin(a) * r, Arena.Center.Z + (float)Math.Cos(a) * r));
                }
                for (int i = 0; i < StasisSpheres.Count; i++) ev?.Add(new VaelEvent { Kind = VaelEventKind.StasisSpheres, Skill = Current, Index = i, Pos = StasisSpheres[i], Value = StasisRadius });
                StasisCharging = true; StasisChargeT = 0f;
                ev?.Add(new VaelEvent { Kind = VaelEventKind.StasisChargeStart, Skill = Current, Value = StasisCharge });
            }
            if (StasisCharging)
            {
                StasisChargeT = SkillTime - StasisWindup;
                if (StasisChargeT <= StasisCharge - 0.6f) _shotAim = _hero; // mira trava 0,6 s antes: fora da estase dá para sair da linha
                if (!_shotFired && StasisChargeT >= StasisCharge)
                {
                    _shotFired = true; StasisCharging = false;
                    var dir = _shotAim - _vaelPos; float len = Math.Max(0.01f, dir.Length); var far = _vaelPos + dir * ((Arena.ArenaRadius * 2f) / len);
                    ev?.Add(new VaelEvent { Kind = VaelEventKind.StasisShot, Skill = Current, Pos = _shotAim, Value = AngleTo(_shotAim) });
                    if (SegDist(_hero, _vaelPos, far) <= StasisShotHalfWidth) Hit(ev, "estase", _hero); // disparo reto
                }
            }
            if (SkillTime >= StasisWindup + StasisSeconds) EndSkill(ev);
        }

        // ---------- Especial "O Tempo de Vocês Agora é Meu"
        private void TickEspecial(List<VaelEvent> ev)
        {
            int tier = SkillTime < SpecialT2 ? 0 : (SkillTime < SpecialT3 ? 1 : 2);
            if (tier != SpecialTier)
            {
                SpecialTier = tier; ev?.Add(new VaelEvent { Kind = VaelEventKind.SpecialTier, Skill = Current, Index = tier });
                if (tier == 0) for (int i = 0; i < _specialSil.Count; i++) ev?.Add(new VaelEvent { Kind = VaelEventKind.SpecialSilhouette, Skill = Current, Index = i, Pos = _specialSil[i] });
            }
            // T1: silhuetas douradas das 3 últimas posições detonam em cadeia
            while (_silNext < _specialSil.Count && SkillTime >= 1.5f + _silNext * 0.75f)
            {
                var p = _specialSil[_silNext];
                ev?.Add(new VaelEvent { Kind = VaelEventKind.SpecialSilhouetteDetonate, Skill = Current, Index = _silNext, Pos = p, Value = 2.5f });
                if (VmVec2.Distance(_hero, p) <= 2.5f) Hit(ev, "t1", _hero);
                _silNext++;
            }
            // T2: espiral dos nichos de fora para dentro; só o anel intermediário é seguro
            while (_spiralNext < 4 && SkillTime >= SpecialT2 + 0.8f + _spiralNext * 1.0f)
            {
                ev?.Add(new VaelEvent { Kind = VaelEventKind.SpecialSpiralPulse, Skill = Current, Index = _spiralNext, Value = Arena.SafeRingIndex });
                if (Arena.RingAt(_hero) != Arena.SafeRingIndex) Hit(ev, "t2", _hero);
                _spiralNext++;
            }
            // T3: impacto colossal no centro — onda no chão inteiro (só esquiva/pulo no instante salva)
            if (Crossed(SpecialImpactAt)) { ev?.Add(new VaelEvent { Kind = VaelEventKind.SpecialImpact, Skill = Current, Pos = Arena.Center }); Hit(ev, "t3", _hero); }
            if (SkillTime >= SpecialSeconds)
            {
                EndSkill(ev);
                BowRemaining = BowSeconds; ev?.Add(new VaelEvent { Kind = VaelEventKind.BowStart, Value = BowSeconds });
            }
        }

        // ---------- util
        private float _lastDt;
        /// <summary>true no primeiro tick em que SkillTime passa por t.</summary>
        private bool Crossed(float t) => SkillTime >= t && SkillTime - _lastDt < t;

        private void Hit(List<VaelEvent> ev, string key, VmVec2 at, VaelSkill skill = VaelSkill.None, bool dilation = false)
        {
            if (dilation) { Dilation.Apply(); ev?.Add(new VaelEvent { Kind = VaelEventKind.DilationApplied, Value = VaelTemporalDilation.Seconds }); }
            ev?.Add(new VaelEvent { Kind = VaelEventKind.HeroHit, Skill = skill == VaelSkill.None ? Current : skill, Pos = at, Value = Dmg[key], Dilation = dilation, LineId = key });
        }

        private float AngleTo(VmVec2 p) => (float)(Math.Atan2(p.X - _vaelPos.X, p.Z - _vaelPos.Z) * 180.0 / Math.PI);
        private float AngleFromCenter(VmVec2 p) => (float)(Math.Atan2(p.X - Arena.Center.X, p.Z - Arena.Center.Z) * 180.0 / Math.PI);
        public static float DeltaDeg(float a, float b) { float d = (a - b) % 360f; if (d > 180f) d -= 360f; if (d < -180f) d += 360f; return d; }
        public static float SegDist(VmVec2 p, VmVec2 a, VmVec2 b)
        {
            var ab = b - a; var ap = p - a; float l2 = ab.X * ab.X + ab.Z * ab.Z;
            float t = l2 < 1e-6f ? 0f : Math.Max(0f, Math.Min(1f, (ap.X * ab.X + ap.Z * ab.Z) / l2));
            return VmVec2.Distance(p, a + ab * t);
        }
    }
}
