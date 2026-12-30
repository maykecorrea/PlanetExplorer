using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.VaelMora
{
    public enum SerpentSide { Esquerda = 0, Meio = 1, Direita = 2 }
    public enum CosmicSerpentSkill { Nenhuma = 0, BoteSeco = 1, MarteloDePedra = 2, GotejoCorrosivo = 3, SoproDeOzonio = 4, CercoTresLinguas = 5, JuizoTresBocas = 6 }
    public enum CosmicSerpentEventKind
    {
        SkillStart, HeadWarn, FeintRecoil, DodgeLocked, StrikeLine, SlamImpact, ShardRing, MidHeadDown, MidHeadUp, PoolSpawn, PoolEnd,
        BreathStart, Push, BreathEnd, PincerStrike, HeadsHidden, SpecialStage, FloodHalf, EdgeCollapsed, HeroHit
    }

    public struct CosmicSerpentEvent
    {
        public CosmicSerpentEventKind Kind; public CosmicSerpentSkill Skill; public SerpentSide Head; public float X, Z, X2, Z2, Value; public int Index;
        public override string ToString() => $"{Kind}/{Skill}/{Head} #{Index} ({X:0.#},{Z:0.#}) v={Value:0.##}";
    }

    public sealed class SerpentPool { public float X, Z, Radius, Remaining, TickCd; public bool HalfFlood; public int HalfSign; }

    /// <summary>
    /// Boss 2 — Serpente Cósmica (GUARDIANS_DESIGN §2): falésia vertical, 3 cabeças independentes (Esquerda veneno, Meio peso/ozônio,
    /// Direita botes), sem adds, HP único compartilhado. Coordenadas locais: altar/centro do mármore em (0,0), a falésia (corpo) em +Z.
    /// SEM postura e SEM stagger: punição só na cabeça do Meio no chão (3,5 s após o Martelo; 5 s após o Especial, crítico).
    /// Fora das janelas as escamas absorvem (×0,4, mesma regra aprovada da casca da Árvore).
    /// Revanche (2x via BossEncounterCatalog): mesmas skills, HP ×2 (162.000), escala visual ×1,5, dano ×1,6, cabeças sem revezamento e cada Martelo derruba um trecho da borda.
    /// </summary>
    public sealed class CosmicSerpentFight
    {
        public const float ArenaRadiusStart = 18f, ArenaRadiusMin = 9f, CollapsePerSlam = 1.5f;
        public const float HeadWarnSeconds = 1f;
        public const float FeintSeconds = 0.4f, StrikeAt = 1f, StrikeHalfWidth = 1.6f;
        public const float SlamAt = 1.2f, SlamRadius = 4.5f, ShardSpeed = 10f, ShardHalf = 1f, MidDownSeconds = 3.5f, MidDownSpecialSeconds = 5f;
        public const float PoolSeconds = 10f, PoolRadius = 2.6f, PoolTick = 0.5f;
        public const float BreathAt = 1f, BreathSeconds = 1.6f, BreathHalfAngle = 35f, BreathRange = 30f, BreathPush = 6f, DodgeSlowSeconds = 4f, DodgeSlowScale = 1.8f;
        public const float PincerAt = 1.3f, PincerGapInner = 2.5f, PincerGapOuter = 6.5f;
        public const float SpecialHp1 = 0.65f, SpecialHp2 = 0.25f, FloodSeconds = 6f;
        public const float ScaleArmor = 0.4f, WindowMultiplier = 1f, SpecialWindowMultiplier = 2f, RecoverSeconds = 1.4f;
        public const float RematchScale = 1.5f, RematchHpMultiplier = 2f, RematchDamageMultiplier = 1.6f;
        public const float DmgStrike = 260f, DmgSlam = 300f, DmgShard = 160f, DmgPool = 70f, DmgBreath = 90f, DmgPincer = 280f, DmgFlood = 80f, DmgCrash = 320f;

        public readonly BossEncounterTier Tier;
        public readonly BossTierStats TierStats;
        public readonly bool Rematch;
        public int Level => TierStats.Level;
        public float Scale => TierStats.VisualScaleMultiplier;
        public int MaxHp { get; }
        public int Hp { get; private set; }
        public bool Defeated => Hp <= 0;
        public float ArenaRadius { get; private set; } = ArenaRadiusStart;
        public int CollapsedSegments { get; private set; }
        public CosmicSerpentSkill Current { get; private set; }
        public float SkillT { get; private set; }
        public float Recover { get; private set; } = 1.5f;
        public bool DodgeLocked { get; private set; }
        public float DodgeCooldownScale => _dodgeSlowT > 0f ? DodgeSlowScale : 1f;
        public bool MidHeadDown => _midDownT > 0f;
        public float MidHeadDownRemaining => Math.Max(0f, _midDownT);
        public bool MidDownIsSpecialWindow { get; private set; }
        public bool HeadsHidden { get; private set; }
        public int SpecialsDone { get; private set; }
        public int SpecialStage { get; private set; }
        public int FloodHalfSign { get; private set; }
        public readonly List<SerpentPool> Pools = new List<SerpentPool>();
        /// <summary>Qual cabeça vai atacar (o ícone acende <see cref="HeadWarnSeconds"/> antes).</summary>
        public SerpentSide? WarnHead { get; private set; }

        private readonly Random _rng;
        private int _cycle;
        private float _midDownT, _dodgeSlowT, _shardFront = -1f, _aimX, _aimZ, _lx, _lz, _lx2, _lz2;
        private bool _aimed, _feintDodged, _struck, _slammed, _shardHit, _breathHit, _queued;
        private int _stageStep;
        private float _stageT;
        private static readonly CosmicSerpentSkill[] Rotation = { CosmicSerpentSkill.BoteSeco, CosmicSerpentSkill.GotejoCorrosivo, CosmicSerpentSkill.MarteloDePedra, CosmicSerpentSkill.SoproDeOzonio, CosmicSerpentSkill.BoteSeco, CosmicSerpentSkill.CercoTresLinguas, CosmicSerpentSkill.MarteloDePedra };

        // 1x (81.000) and 2x rematch (162.000, replacing old 810.000 10x jump) driven by BossEncounterCatalog.
        public CosmicSerpentFight(bool rematch = false, int baseHp = 81000, int seed = 11)
            : this(rematch ? BossEncounterTier.Rematch2x : BossEncounterTier.Encounter1x, baseHp, seed)
        {
        }

        public CosmicSerpentFight(BossEncounterTier tier, int seed = 11)
            : this(tier, 0, seed)
        {
        }

        private CosmicSerpentFight(BossEncounterTier tier, int baseHpOverride, int seed)
        {
            Tier = tier;
            Rematch = tier == BossEncounterTier.Rematch2x;
            TierStats = BossEncounterCatalog.GetStats(BossEncounterCatalog.IdVaelMoraSerpent, tier);
            var baseStats = BossEncounterCatalog.GetStats(BossEncounterCatalog.IdVaelMoraSerpent, BossEncounterTier.Encounter1x);
            if (baseHpOverride > 0 && baseHpOverride != baseStats.MaxHp)
            {
                float hpMult = TierStats.MaxHp / (float)Math.Max(1, baseStats.MaxHp);
                MaxHp = Hp = (int)Math.Round(baseHpOverride * hpMult);
            }
            else
            {
                MaxHp = Hp = TierStats.MaxHp;
            }
            _rng = new Random(seed);
        }

        public static SerpentSide HeadOf(CosmicSerpentSkill s) =>
            s == CosmicSerpentSkill.BoteSeco ? SerpentSide.Direita : s == CosmicSerpentSkill.GotejoCorrosivo ? SerpentSide.Esquerda : SerpentSide.Meio;

        // ================================================================ dano nas cabeças (HP compartilhado)
        public float DamageMultiplier(SerpentSide head)
        {
            if (head == SerpentSide.Meio && MidHeadDown) return MidDownIsSpecialWindow ? SpecialWindowMultiplier : WindowMultiplier;
            return ScaleArmor;
        }
        public int Damage(SerpentSide head, int raw)
        {
            if (raw <= 0 || Defeated) return 0;
            int d = Math.Min(Hp, Math.Max(1, (int)Math.Round(raw * DamageMultiplier(head))));
            Hp -= d; return d;
        }

        public void Force(CosmicSerpentSkill s, float hx, float hz, List<CosmicSerpentEvent> ev) { if (Current != CosmicSerpentSkill.JuizoTresBocas) Start(s, hx, hz, ev); }

        // ================================================================ tick
        public void Tick(float dt, float hx, float hz, bool heroInvulnerable, bool heroDodgedNow, bool heroWaterProtection, List<CosmicSerpentEvent> ev)
        {
            if (dt <= 0f || Defeated) return;
            if (_midDownT > 0f) { _midDownT -= dt; if (_midDownT <= 0f) { MidDownIsSpecialWindow = false; ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.MidHeadUp, Head = SerpentSide.Meio }); } }
            if (_dodgeSlowT > 0f) _dodgeSlowT -= dt;
            float hp = Hp / (float)MaxHp;
            if (Current != CosmicSerpentSkill.JuizoTresBocas && !MidHeadDown && ((SpecialsDone == 0 && hp <= SpecialHp1) || (SpecialsDone == 1 && hp <= SpecialHp2))) _queued = true;
            TickPools(dt, hx, hz, heroInvulnerable, heroWaterProtection, ev);

            if (Current == CosmicSerpentSkill.Nenhuma)
            {
                if (_queued) { _queued = false; Start(CosmicSerpentSkill.JuizoTresBocas, hx, hz, ev); return; }
                if (MidHeadDown) return;
                Recover -= dt * TierStats.RecoverySpeedMultiplier; // revanche: sem revezamento
                if (Recover <= HeadWarnSeconds && WarnHead == null) { var nx = Rotation[_cycle % Rotation.Length]; WarnHead = HeadOf(nx); ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.HeadWarn, Head = WarnHead.Value, Skill = nx, Value = HeadWarnSeconds }); }
                if (Recover <= 0f) Start(Rotation[_cycle++ % Rotation.Length], hx, hz, ev);
                return;
            }
            SkillT += dt;
            switch (Current)
            {
                case CosmicSerpentSkill.BoteSeco: TickStrike(hx, hz, heroInvulnerable, heroDodgedNow, ev); break;
                case CosmicSerpentSkill.MarteloDePedra: TickSlam(dt, hx, hz, heroInvulnerable, ev, 0f, 0f, MidDownSeconds, false); break;
                case CosmicSerpentSkill.GotejoCorrosivo: if (SkillT >= 1.2f) End(); break;
                case CosmicSerpentSkill.SoproDeOzonio: TickBreath(dt, hx, hz, heroInvulnerable, ev); break;
                case CosmicSerpentSkill.CercoTresLinguas: TickPincer(hx, hz, heroInvulnerable, ev); break;
                case CosmicSerpentSkill.JuizoTresBocas: TickSpecial(dt, hx, hz, heroInvulnerable, heroDodgedNow, ev); break;
            }
        }

        private void Start(CosmicSerpentSkill s, float hx, float hz, List<CosmicSerpentEvent> ev)
        {
            Current = s; SkillT = 0f; WarnHead = null; _aimed = false; _feintDodged = _struck = _slammed = _shardHit = _breathHit = false; _shardFront = -1f; DodgeLocked = false;
            ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.SkillStart, Skill = s, Head = HeadOf(s), X = hx, Z = hz });
            switch (s)
            {
                case CosmicSerpentSkill.BoteSeco:
                    ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.FeintRecoil, Skill = s, Head = SerpentSide.Direita, Value = FeintSeconds });
                    break;
                case CosmicSerpentSkill.GotejoCorrosivo:
                {
                    int n = 3 + _rng.Next(2);
                    for (int i = 0; i < n; i++)
                    {
                        float x = hx, z = hz;
                        if (i > 0) { double a = _rng.NextDouble() * Math.PI * 2, r = 3 + _rng.NextDouble() * 6; x = hx + (float)(Math.Cos(a) * r); z = hz + (float)(Math.Sin(a) * r); Clamp(ref x, ref z); }
                        Pools.Add(new SerpentPool { X = x, Z = z, Radius = PoolRadius * (Rematch ? 1.4f : 1f), Remaining = PoolSeconds, TickCd = PoolTick });
                        ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.PoolSpawn, Skill = s, Head = SerpentSide.Esquerda, X = x, Z = z, Value = PoolSeconds });
                    }
                    break;
                }
                case CosmicSerpentSkill.SoproDeOzonio:
                {
                    float l = (float)Math.Sqrt(hx * hx + (hz - ArenaRadius) * (hz - ArenaRadius));
                    _aimX = l > 0.01f ? hx / l : 0f; _aimZ = l > 0.01f ? (hz - ArenaRadius) / l : -1f;
                    break;
                }
                case CosmicSerpentSkill.JuizoTresBocas:
                    HeadsHidden = true; SpecialStage = 0; _stageStep = 0; _stageT = 0f; _aimed = false; FloodHalfSign = hz >= 0f ? 1 : -1; // inunda a metade onde o herói está
                    ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.HeadsHidden, Skill = s, Index = SpecialsDone + 1 });
                    break;
            }
        }

        private void End() { Current = CosmicSerpentSkill.Nenhuma; SkillT = 0f; Recover = RecoverSeconds + HeadWarnSeconds; DodgeLocked = false; }

        // ---- Bote Seco: recuo falso 0,4 s; esquivar no recuo tira a stamina até o bote real (1,0 s)
        private void TickStrike(float hx, float hz, bool inv, bool dodged, List<CosmicSerpentEvent> ev)
        {
            if (SkillT <= FeintSeconds && dodged && !_feintDodged) { _feintDodged = true; DodgeLocked = true; ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.DodgeLocked, Skill = CosmicSerpentSkill.BoteSeco, Value = StrikeAt - SkillT }); }
            if (!_struck && !_aimed && SkillT >= FeintSeconds) { _aimed = true; AimLine(hx, hz); }
            if (!_struck && SkillT >= StrikeAt)
            {
                _struck = true;
                ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.StrikeLine, Skill = CosmicSerpentSkill.BoteSeco, Head = SerpentSide.Direita, X = _lx, Z = _lz, X2 = _lx2, Z2 = _lz2 });
                if (!(inv && !DodgeLocked) && SegDist(hx, hz, _lx, _lz, _lx2, _lz2) <= StrikeHalfWidth * (Rematch ? 1.5f : 1f)) Hit(ev, CosmicSerpentSkill.BoteSeco, DmgStrike, hx, hz);
                DodgeLocked = false;
            }
            if (SkillT >= StrikeAt + 0.4f) End();
        }

        /// <summary>Linha de ponta a ponta da plataforma, da cabeça Direita (+X, +Z) passando pelo herói.</summary>
        private void AimLine(float hx, float hz)
        {
            float sx = ArenaRadius, sz = ArenaRadius * 0.5f, dx = hx - sx, dz = hz - sz, l = (float)Math.Sqrt(dx * dx + dz * dz);
            if (l < 0.01f) { dx = -1f; dz = 0f; l = 1f; }
            _lx = sx; _lz = sz; _lx2 = sx + dx / l * ArenaRadius * 2.2f; _lz2 = sz + dz / l * ArenaRadius * 2.2f;
        }

        // ---- Martelo de Pedra: esmaga o centro, anel de estilhaços; cabeça do Meio no chão 3,5 s
        private void TickSlam(float dt, float hx, float hz, bool inv, List<CosmicSerpentEvent> ev, float cx, float cz, float downFor, bool special)
        {
            if (!_slammed && SkillT >= SlamAt)
            {
                _slammed = true; _shardFront = 0f;
                ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.SlamImpact, Skill = Current, Head = SerpentSide.Meio, X = cx, Z = cz, Value = SlamRadius });
                if (!inv && Dist(hx, hz, cx, cz) <= SlamRadius) Hit(ev, Current, special ? DmgCrash : DmgSlam, hx, hz);
                ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.ShardRing, Skill = Current, X = cx, Z = cz, Value = ShardSpeed });
                _midDownT = downFor; MidDownIsSpecialWindow = special;
                ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.MidHeadDown, Skill = Current, Head = SerpentSide.Meio, X = cx, Z = cz, Value = downFor });
                if (Rematch && !special && ArenaRadius > ArenaRadiusMin)
                {
                    CollapsedSegments++; ArenaRadius = Math.Max(ArenaRadiusMin, ArenaRadius - CollapsePerSlam);
                    ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.EdgeCollapsed, Skill = Current, Index = CollapsedSegments, Value = ArenaRadius });
                }
            }
            if (_shardFront >= 0f)
            {
                float prev = _shardFront; _shardFront += ShardSpeed * dt;
                float r = Dist(hx, hz, cx, cz);
                if (!_shardHit && !inv && r > SlamRadius && r >= prev - ShardHalf && r <= _shardFront + ShardHalf) { _shardHit = true; Hit(ev, Current, DmgShard, hx, hz); }
                if (_shardFront > ArenaRadius * 2f) { _shardFront = -1f; if (!special) End(); }
            }
        }

        // ---- Gotejo Corrosivo: 3–4 poças 10 s; a proteção aquática NÃO bloqueia
        private void TickPools(float dt, float hx, float hz, bool inv, bool waterProtection, List<CosmicSerpentEvent> ev)
        {
            for (int i = Pools.Count - 1; i >= 0; i--)
            {
                var p = Pools[i]; p.Remaining -= dt; p.TickCd -= dt;
                if (p.Remaining <= 0f) { Pools.RemoveAt(i); ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.PoolEnd, X = p.X, Z = p.Z, Index = p.HalfFlood ? 1 : 0 }); continue; }
                if (p.TickCd > 0f) continue;
                p.TickCd = PoolTick;
                bool inside = p.HalfFlood ? (hz * p.HalfSign > 0f) : Dist(hx, hz, p.X, p.Z) <= p.Radius;
                _ = waterProtection; // design: o veneno negro ignora a proteção aquática
                if (inside && !inv) Hit(ev, CosmicSerpentSkill.GotejoCorrosivo, p.HalfFlood ? DmgFlood : DmgPool, hx, hz);
            }
        }

        public bool InPool(float x, float z) { foreach (var p in Pools) if (p.HalfFlood ? z * p.HalfSign > 0f : Dist(x, z, p.X, p.Z) <= p.Radius) return true; return false; }

        // ---- Sopro de Ozônio: cone horizontal da cabeça do Meio; empurra para a borda, neblina, esquiva recarrega mais devagar
        private void TickBreath(float dt, float hx, float hz, bool inv, List<CosmicSerpentEvent> ev)
        {
            if (SkillT < BreathAt) return;
            if (SkillT - dt < BreathAt) ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.BreathStart, Skill = Current, Head = SerpentSide.Meio, X = _aimX, Z = _aimZ, Value = BreathSeconds });
            float ox = 0f, oz = ArenaRadius, dx = hx - ox, dz = hz - oz, d = (float)Math.Sqrt(dx * dx + dz * dz);
            bool inCone = d <= BreathRange && d > 0.01f && (dx * _aimX + dz * _aimZ) / d >= Math.Cos(BreathHalfAngle * Math.PI / 180.0);
            if (inCone)
            {
                ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.Push, Skill = Current, X = dx / d * BreathPush * dt, Z = dz / d * BreathPush * dt });
                _dodgeSlowT = DodgeSlowSeconds;
                if (!_breathHit && !inv) { _breathHit = true; Hit(ev, Current, DmgBreath, hx, hz); }
            }
            if (SkillT >= BreathAt + BreathSeconds) { ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.BreathEnd, Skill = Current }); End(); }
        }

        // ---- Cerco das Três Línguas: pinça E+D pelas laterais e M no centro; brecha diagonal entre os pescoços
        public static bool InPincerGap(float x) { float a = Math.Abs(x); return a >= PincerGapInner && a <= PincerGapOuter; }
        private void TickPincer(float hx, float hz, bool inv, List<CosmicSerpentEvent> ev)
        {
            if (!_struck && SkillT >= PincerAt)
            {
                _struck = true;
                ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.PincerStrike, Skill = Current, X = PincerGapInner, X2 = PincerGapOuter });
                if (!inv && !InPincerGap(hx)) Hit(ev, Current, DmgPincer, hx, hz);
            }
            if (SkillT >= PincerAt + 0.5f) End();
        }

        // ---- Juízo das Três Bocas (65% / 25%): E1 3 botes diagonais (D) → E2 veneno numa metade (E) → E3 o Meio despenca na metade limpa, 5 s no chão
        private void TickSpecial(float dt, float hx, float hz, bool inv, bool dodged, List<CosmicSerpentEvent> ev)
        {
            _stageT += dt;
            if (SpecialStage == 0 && _stageT >= 1f) { SpecialStage = 1; _stageT = 0f; _stageStep = 0; ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.SpecialStage, Skill = Current, Index = 1, Head = SerpentSide.Direita }); }
            if (SpecialStage == 1)
            {
                // 3 botes diagonais: mira em 0,1 s, golpe 0,7 s depois (sem finta)
                float at = 0.7f + _stageStep * 0.9f;
                if (_stageStep < 3 && _stageT >= at - 0.6f && !_aimed)
                {
                    float sgn = _stageStep % 2 == 0 ? 1f : -1f;
                    _aimed = true; _lx = hx - sgn * ArenaRadius; _lz = hz + ArenaRadius; _lx2 = hx + sgn * ArenaRadius; _lz2 = hz - ArenaRadius;
                }
                if (_stageStep < 3 && _stageT >= at)
                {
                    ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.StrikeLine, Skill = Current, Head = SerpentSide.Direita, X = _lx, Z = _lz, X2 = _lx2, Z2 = _lz2, Index = _stageStep });
                    if (!inv && SegDist(hx, hz, _lx, _lz, _lx2, _lz2) <= StrikeHalfWidth) Hit(ev, Current, DmgStrike, hx, hz);
                    _aimed = false; _stageStep++;
                }
                if (_stageStep >= 3 && _stageT >= at - 0.5f)
                {
                    SpecialStage = 2; _stageT = 0f;
                    ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.SpecialStage, Skill = Current, Index = 2, Head = SerpentSide.Esquerda });
                    Pools.Add(new SerpentPool { HalfFlood = true, HalfSign = FloodHalfSign, Remaining = FloodSeconds, TickCd = 0.8f });
                    ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.FloodHalf, Skill = Current, Head = SerpentSide.Esquerda, Index = FloodHalfSign, Value = FloodSeconds });
                }
            }
            else if (SpecialStage == 2 && _stageT >= 1.6f)
            {
                SpecialStage = 3; _stageT = 0f; SkillT = 0f; _slammed = false; _shardHit = false;
                ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.SpecialStage, Skill = Current, Index = 3, Head = SerpentSide.Meio, Z = -FloodHalfSign * ArenaRadius * 0.5f });
            }
            else if (SpecialStage == 3)
            {
                float cz = -FloodHalfSign * ArenaRadius * 0.5f;
                TickSlam(dt, hx, hz, inv, ev, 0f, cz, MidDownSpecialSeconds, true);
                if (_slammed && SpecialStage == 3 && HeadsHidden) { HeadsHidden = false; SpecialsDone++; } // a cabeça do Meio já está no chão
                if (_slammed && _shardFront < 0f)
                {
                    SpecialStage = 0;
                    Current = CosmicSerpentSkill.Nenhuma; SkillT = 0f; Recover = RecoverSeconds + HeadWarnSeconds;
                }
            }
        }

        private static void Hit(List<CosmicSerpentEvent> ev, CosmicSerpentSkill s, float dmg, float x, float z) => ev.Add(new CosmicSerpentEvent { Kind = CosmicSerpentEventKind.HeroHit, Skill = s, Value = dmg, X = x, Z = z });
        public float HitDamage(float perThousand) => perThousand * TierStats.DamageMultiplier;
        private static float Dist(float ax, float az, float bx, float bz) { float dx = ax - bx, dz = az - bz; return (float)Math.Sqrt(dx * dx + dz * dz); }
        private static float SegDist(float px, float pz, float ax, float az, float bx, float bz)
        {
            float abx = bx - ax, abz = bz - az, l2 = abx * abx + abz * abz; float t = l2 < 1e-6f ? 0f : Math.Max(0f, Math.Min(1f, ((px - ax) * abx + (pz - az) * abz) / l2));
            return Dist(px, pz, ax + abx * t, az + abz * t);
        }
        private void Clamp(ref float x, ref float z) { float l = (float)Math.Sqrt(x * x + z * z), m = ArenaRadius - 1.5f; if (l > m) { x *= m / l; z *= m / l; } }
    }
}
