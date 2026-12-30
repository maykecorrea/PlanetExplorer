using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.VaelMora
{
    public enum TreeSkill { Nenhuma = 0, ErupcaoRaizes = 1, ChuvaFolhas = 2, ChamadoClareira = 3, MareRio = 4, AcoiteGalhos = 5, MilInvernos = 6 }

    public enum TreeEventKind
    {
        SkillStart, RootLine, RootSpike, TrackingBroken, LeafCircle, LeafImpact, ShardFieldEnd, SoldierSpawn, SoldierAttack, SoldierDied,
        WaveStart, BranchSweep, BranchStuck, BranchFree, SpecialStart, WallClose, Pulse, SpearWarn, SpearImpact, CoreOpen, CoreClose, HeroHit
    }

    public struct TreeEvent
    {
        public TreeEventKind Kind; public TreeSkill Skill; public float X, Z, Value; public int Index;
        public override string ToString() => $"{Kind}/{Skill} #{Index} ({X:0.#},{Z:0.#}) v={Value:0.##}";
    }

    public sealed class TreeSoldier
    {
        public int Id; public bool Archer, Shielded; public float X, Z, Scale = 1f; public int MaxHp, Hp; public float AtkCd = 1.5f;
        public bool Alive => Hp > 0;
    }

    public sealed class TreeShardField { public float X, Z, Remaining, TickCd; }

    public sealed class TreeWave { public int Dir; public float Front, Delay; public bool Done, HitHero; }

    public sealed class TreeRootTrail
    {
        public float DirX, DirZ, LastX, LastZ; public bool Broken; public int Fired;
    }

    /// <summary>
    /// Boss 1 — Árvore Ancestral (Clareira de Vidro), design do Mayke (GUARDIANS_DESIGN §1). C# puro, coordenadas
    /// locais com o tronco em (0,0). Colosso enraizado: 5 skills + Especial "Mil Invernos de Vidro" (60% e 25% HP).
    /// SEM postura e SEM stagger: a punição é só nas recuperações — galho preso 3 s (base exposta) e cerne aberto 5 s.
    /// Fora das janelas a casca absorve parte do golpe (<see cref="BarkMultiplier"/>); soldados vivos dão −25%.
    /// </summary>
    public sealed class AncestralTreeFight
    {
        // ---- constantes do design
        public const float ArenaRadius = 18f, WallRadius = 17f;
        public const float RootTelegraphSeconds = 1f, RootSpikeInterval = 0.45f, RootSpikeRadius = 1.8f, RootBreakLateral = 2.2f, RootStepOnBreak = 3.5f;
        public const float OverheadWarnSeconds = 1.2f, LeafCircleRadius = 2.6f, ShardSeconds = 5f, ShardSecondsRematch = 9f, ShardTick = 0.5f;
        public const float SoldierDamageReduction = 0.25f;
        public const float WaveSpeed = 12f, WaveSecondDelay = 1.6f, WaveHalfThickness = 1.2f;
        public const float SweepLowAt = 0.9f, SweepHighAt = 1.7f, SweepRange = 13f, SweepHalfAngle = 70f, BranchStuckSeconds = 3f;
        public const float SpecialHp1 = 0.60f, SpecialHp2 = 0.25f, PulseInterval = 2f, PulseIntervalRematch = 1.3f, PulseSpeed = 11f, PulseHalfThickness = 1.1f;
        public const float SpearWarn = 1.2f, SpearRadius = 1.6f, SpearEvery = 0.45f, CoreOpenSeconds = 5f;
        public const float BarkMultiplier = 0.4f, ExposedMultiplier = 1f, CoreCritMultiplier = 2f, RecoverSeconds = 1.6f;
        public const float RematchScale = 1.35f;

        // ---- dano em ‰ da vida do herói (o controller converte com Hazard)
        public const float DmgSpike = 220f, DmgLeaf = 200f, DmgShard = 45f, DmgWave = 260f, DmgSweep = 300f, DmgPulse = 240f, DmgSpear = 280f, DmgLancer = 110f, DmgArcher = 80f;

        public readonly BossEncounterTier Tier;
        public readonly BossTierStats TierStats;
        public readonly bool Rematch;
        public int Level => TierStats.Level;
        public int MaxHp { get; }
        public float Scale => TierStats.VisualScaleMultiplier;
        public int PulseCount => Rematch ? 5 : 3;
        public float PulseEvery => Rematch ? PulseIntervalRematch : PulseInterval;
        public float ShardLife => Rematch ? ShardSecondsRematch : ShardSeconds;
        public int RootTrailCount => Rematch ? 2 : 1;

        public TreeSkill Current { get; private set; }
        public float SkillT { get; private set; }
        public float Recover { get; private set; } = 2f;
        public bool BranchStuck => _stuckT > 0f;
        public float BranchStuckRemaining => Math.Max(0f, _stuckT);
        public bool CoreOpen => _coreT > 0f;
        public float CoreOpenRemaining => Math.Max(0f, _coreT);
        public bool WallClosed { get; private set; }
        public bool CanopyDark => Current == TreeSkill.MilInvernos;
        public int SpecialsDone { get; private set; }
        public int PulsesFired { get; private set; }
        public float StuckBranchAngleDeg { get; private set; }

        public readonly List<TreeSoldier> Soldiers = new List<TreeSoldier>();
        public readonly List<TreeShardField> ShardFields = new List<TreeShardField>();
        public readonly List<TreeWave> Waves = new List<TreeWave>();
        public readonly List<TreeRootTrail> Trails = new List<TreeRootTrail>();
        public int WaveAxis { get; private set; } // 0 = X (canais oeste/leste), 1 = Z
        public int AliveSoldiers { get { int n = 0; foreach (var s in Soldiers) if (s.Alive) n++; return n; } }
        public bool SoldierDefenseActive => AliveSoldiers > 0;

        private readonly Random _rng;
        private int _cycle, _soldierId;
        private float _stuckT, _coreT, _spearCd, _sweepAimX, _sweepAimZ;
        private bool _lowDone, _highDone, _queuedSpecial;
        private readonly List<float[]> _pendingSpears = new List<float[]>(); // x,z,t
        private readonly List<float[]> _leafCircles = new List<float[]>();
        private float _pulseFront = -1f; private int _pulseIdx; private float _pulseNext; private bool _pulseHit;
        private static readonly TreeSkill[] Rotation = { TreeSkill.ErupcaoRaizes, TreeSkill.ChuvaFolhas, TreeSkill.ChamadoClareira, TreeSkill.MareRio, TreeSkill.ErupcaoRaizes, TreeSkill.ChuvaFolhas, TreeSkill.MareRio };

        public AncestralTreeFight(bool rematch = false, int seed = 7)
            : this(rematch ? BossEncounterTier.Rematch2x : BossEncounterTier.Encounter1x, seed)
        {
        }

        public AncestralTreeFight(BossEncounterTier tier, int seed = 7)
        {
            Tier = tier;
            Rematch = tier == BossEncounterTier.Rematch2x;
            TierStats = BossEncounterCatalog.GetStats(BossEncounterCatalog.IdVaelMoraTree, tier);
            MaxHp = TierStats.MaxHp;
            _rng = new Random(seed);
        }

        public float HitDamage(float perThousand) => perThousand * TierStats.DamageMultiplier;

        // ================================================================ dano no tronco
        /// <summary>Multiplicador do golpe do herói no tronco agora (casca / base exposta / cerne crítico, −25% com soldados).</summary>
        public float DamageMultiplier()
        {
            float m = CoreOpen ? CoreCritMultiplier : BranchStuck ? ExposedMultiplier : BarkMultiplier;
            if (SoldierDefenseActive) m *= 1f - SoldierDamageReduction;
            return m;
        }
        public int ModifyDamage(int raw) => raw <= 0 ? 0 : Math.Max(1, (int)Math.Round(raw * DamageMultiplier()));

        public void DamageSoldier(TreeSoldier s, int dmg, List<TreeEvent> ev)
        {
            if (s == null || !s.Alive || dmg <= 0) return;
            if (s.Shielded) dmg = Math.Max(1, dmg / 2);
            s.Hp -= dmg;
            if (!s.Alive) ev?.Add(new TreeEvent { Kind = TreeEventKind.SoldierDied, X = s.X, Z = s.Z, Index = s.Id });
        }

        /// <summary>Debug/testes: força a próxima skill (não interrompe o Especial).</summary>
        public void Force(TreeSkill s, float heroX, float heroZ, List<TreeEvent> ev)
        {
            if (Current == TreeSkill.MilInvernos) return;
            Start(s, heroX, heroZ, ev);
        }

        // ================================================================ tick
        public void Tick(float dt, float heroX, float heroZ, bool heroInvulnerable, bool heroElevated, float hpFrac, List<TreeEvent> ev)
        {
            if (dt <= 0f) return;
            if (_stuckT > 0f) { _stuckT -= dt; if (_stuckT <= 0f) ev.Add(new TreeEvent { Kind = TreeEventKind.BranchFree }); }
            if (_coreT > 0f) { _coreT -= dt; if (_coreT <= 0f) ev.Add(new TreeEvent { Kind = TreeEventKind.CoreClose }); }
            if (Current != TreeSkill.MilInvernos && !CoreOpen && ((SpecialsDone == 0 && hpFrac <= SpecialHp1) || (SpecialsDone == 1 && hpFrac <= SpecialHp2))) _queuedSpecial = true;

            TickShards(dt, heroX, heroZ, heroInvulnerable, ev);
            TickSoldiers(dt, heroX, heroZ, heroInvulnerable, ev);

            if (Current == TreeSkill.Nenhuma)
            {
                if (_queuedSpecial) { _queuedSpecial = false; Start(TreeSkill.MilInvernos, heroX, heroZ, ev); }
                else if (!BranchStuck && !CoreOpen)
                {
                    Recover -= dt;
                    if (Recover <= 0f) Start(PickNext(heroX, heroZ), heroX, heroZ, ev);
                }
                return;
            }
            SkillT += dt;
            switch (Current)
            {
                case TreeSkill.ErupcaoRaizes: TickRoots(heroX, heroZ, heroInvulnerable, ev); break;
                case TreeSkill.ChuvaFolhas: TickLeaves(heroX, heroZ, heroInvulnerable, ev); break;
                case TreeSkill.ChamadoClareira: if (SkillT >= 1.4f) End(); break;
                case TreeSkill.MareRio: TickWaves(dt, heroX, heroZ, heroInvulnerable, heroElevated, ev); break;
                case TreeSkill.AcoiteGalhos: TickSweep(heroX, heroZ, heroInvulnerable, ev); break;
                case TreeSkill.MilInvernos: TickSpecial(dt, heroX, heroZ, heroInvulnerable, ev); break;
            }
        }

        private TreeSkill PickNext(float hx, float hz)
        {
            float d = (float)Math.Sqrt(hx * hx + hz * hz);
            if (d <= SweepRange - 1f && _cycle % 2 == 0) { _cycle++; return TreeSkill.AcoiteGalhos; }
            var s = Rotation[_cycle++ % Rotation.Length];
            if (s == TreeSkill.ChamadoClareira && SoldierDefenseActive) s = TreeSkill.ErupcaoRaizes;
            return s;
        }

        private void Start(TreeSkill s, float hx, float hz, List<TreeEvent> ev)
        {
            Current = s; SkillT = 0f;
            ev.Add(new TreeEvent { Kind = TreeEventKind.SkillStart, Skill = s, X = hx, Z = hz });
            switch (s)
            {
                case TreeSkill.ErupcaoRaizes:
                {
                    Trails.Clear();
                    float baseAng = (float)Math.Atan2(hx, hz);
                    for (int i = 0; i < RootTrailCount; i++)
                    {
                        float a = baseAng + (RootTrailCount == 1 ? 0f : (i == 0 ? -0.42f : 0.42f));
                        var t = new TreeRootTrail { DirX = (float)Math.Sin(a), DirZ = (float)Math.Cos(a) };
                        float d = Math.Max(4f, (float)Math.Sqrt(hx * hx + hz * hz));
                        t.LastX = t.DirX * d; t.LastZ = t.DirZ * d;
                        Trails.Add(t);
                        ev.Add(new TreeEvent { Kind = TreeEventKind.RootLine, Skill = s, X = t.LastX, Z = t.LastZ, Index = i, Value = RootTelegraphSeconds });
                    }
                    break;
                }
                case TreeSkill.ChuvaFolhas:
                {
                    _leafCircles.Clear();
                    int n = Rematch ? 7 : 5;
                    for (int i = 0; i < n; i++)
                    {
                        float x = hx, z = hz;
                        if (i > 0) { double a = _rng.NextDouble() * Math.PI * 2, r = 3.5 + _rng.NextDouble() * 6; x = hx + (float)(Math.Cos(a) * r); z = hz + (float)(Math.Sin(a) * r); ClampArena(ref x, ref z); }
                        _leafCircles.Add(new[] { x, z });
                        ev.Add(new TreeEvent { Kind = TreeEventKind.LeafCircle, Skill = s, X = x, Z = z, Index = i, Value = OverheadWarnSeconds });
                    }
                    break;
                }
                case TreeSkill.ChamadoClareira:
                {
                    int n = 2 + _rng.Next(2);
                    for (int i = 0; i < n; i++)
                    {
                        double a = Math.Atan2(hz, hx) + (i - (n - 1) * 0.5) * 0.9; float r = 7f;
                        var so = new TreeSoldier { Id = ++_soldierId, Archer = i % 2 == 1, X = (float)Math.Cos(a) * r, Z = (float)Math.Sin(a) * r };
                        if (Rematch) { so.Shielded = true; so.Scale = 1.5f; }
                        // +200% (3x) HP aligned with ProgressionBalanceCurve.MonsterHpScaleMultiplier (1950/2700 normal, 3900/5400 rematch).
                        int addMult = Math.Max(1, (int)Math.Round(TierStats.ExtraAddsMultiplier));
                        so.MaxHp = so.Hp = (so.Archer ? 650 : 900) * (int)Math.Round(ProgressionBalanceCurve.MonsterHpScaleMultiplier) * addMult;
                        Soldiers.Add(so);
                        ev.Add(new TreeEvent { Kind = TreeEventKind.SoldierSpawn, Skill = s, X = so.X, Z = so.Z, Index = so.Id, Value = so.Scale });
                    }
                    break;
                }
                case TreeSkill.MareRio:
                {
                    Waves.Clear(); WaveAxis = 0; // canais do rio a oeste/leste da clareira
                    int first = _rng.Next(2) == 0 ? 1 : -1;
                    Waves.Add(new TreeWave { Dir = first, Front = -first * ArenaRadius, Delay = 0.6f });
                    Waves.Add(new TreeWave { Dir = -first, Front = first * ArenaRadius, Delay = 0.6f + WaveSecondDelay });
                    break;
                }
                case TreeSkill.AcoiteGalhos:
                    _lowDone = _highDone = false;
                    float l = (float)Math.Sqrt(hx * hx + hz * hz); _sweepAimX = l > 0.01f ? hx / l : 0f; _sweepAimZ = l > 0.01f ? hz / l : 1f;
                    StuckBranchAngleDeg = (float)(Math.Atan2(_sweepAimX, _sweepAimZ) * 180.0 / Math.PI);
                    break;
                case TreeSkill.MilInvernos:
                    WallClosed = true; PulsesFired = 0; _pulseIdx = 0; _pulseNext = 1.2f; _pulseFront = -1f; _spearCd = 0.3f; _pendingSpears.Clear();
                    _stuckT = 0f;
                    ev.Add(new TreeEvent { Kind = TreeEventKind.SpecialStart, Skill = s, Index = SpecialsDone + 1, Value = PulseCount });
                    ev.Add(new TreeEvent { Kind = TreeEventKind.WallClose, Skill = s, Value = WallRadius });
                    break;
            }
        }

        private void End() { Current = TreeSkill.Nenhuma; SkillT = 0f; Recover = RecoverSeconds; }

        // ---- Erupção de Raízes: 1 s de linha, 3 espinhos; esquiva lateral quebra o rastreamento
        private void TickRoots(float hx, float hz, bool inv, List<TreeEvent> ev)
        {
            for (int k = 0; k < 3; k++)
            {
                float at = RootTelegraphSeconds + k * RootSpikeInterval;
                if (SkillT < at) break;
                foreach (var t in Trails)
                {
                    if (t.Fired > k) continue;
                    t.Fired = k + 1;
                    if (!t.Broken && k > 0)
                    {
                        // desvio do herói perpendicular ao rastro
                        float lat = Math.Abs((hx - t.LastX) * t.DirZ - (hz - t.LastZ) * t.DirX);
                        if (lat > RootBreakLateral) { t.Broken = true; ev.Add(new TreeEvent { Kind = TreeEventKind.TrackingBroken, Skill = TreeSkill.ErupcaoRaizes, X = hx, Z = hz, Index = Trails.IndexOf(t) }); }
                    }
                    float x, z;
                    if (t.Broken) { x = t.LastX + t.DirX * RootStepOnBreak; z = t.LastZ + t.DirZ * RootStepOnBreak; }
                    else if (k == 0) { x = t.LastX; z = t.LastZ; }
                    else { x = hx; z = hz; float l = (float)Math.Sqrt(x * x + z * z); if (l > 0.01f) { t.DirX = x / l; t.DirZ = z / l; } }
                    t.LastX = x; t.LastZ = z;
                    ev.Add(new TreeEvent { Kind = TreeEventKind.RootSpike, Skill = TreeSkill.ErupcaoRaizes, X = x, Z = z, Index = k });
                    if (!inv && Dist(hx, hz, x, z) <= RootSpikeRadius) Hit(ev, TreeSkill.ErupcaoRaizes, DmgSpike, x, z);
                }
            }
            if (SkillT >= RootTelegraphSeconds + 2f * RootSpikeInterval + 0.6f) End();
        }

        // ---- Chuva de Folhas: aviso 1,2 s; estilhaços ficam 5 s (9 s na revanche)
        private void TickLeaves(float hx, float hz, bool inv, List<TreeEvent> ev)
        {
            if (SkillT >= OverheadWarnSeconds && _leafCircles.Count > 0)
            {
                foreach (var c in _leafCircles)
                {
                    ev.Add(new TreeEvent { Kind = TreeEventKind.LeafImpact, Skill = TreeSkill.ChuvaFolhas, X = c[0], Z = c[1], Value = ShardLife });
                    if (!inv && Dist(hx, hz, c[0], c[1]) <= LeafCircleRadius) Hit(ev, TreeSkill.ChuvaFolhas, DmgLeaf, c[0], c[1]);
                    ShardFields.Add(new TreeShardField { X = c[0], Z = c[1], Remaining = ShardLife, TickCd = ShardTick });
                }
                _leafCircles.Clear();
            }
            if (SkillT >= OverheadWarnSeconds + 0.8f) End();
        }

        private void TickShards(float dt, float hx, float hz, bool inv, List<TreeEvent> ev)
        {
            for (int i = ShardFields.Count - 1; i >= 0; i--)
            {
                var f = ShardFields[i];
                f.Remaining -= dt; f.TickCd -= dt;
                if (f.Remaining <= 0f) { ShardFields.RemoveAt(i); ev.Add(new TreeEvent { Kind = TreeEventKind.ShardFieldEnd, X = f.X, Z = f.Z }); continue; }
                if (f.TickCd <= 0f) { f.TickCd = ShardTick; if (!inv && Dist(hx, hz, f.X, f.Z) <= LeafCircleRadius) Hit(ev, TreeSkill.ChuvaFolhas, DmgShard, f.X, f.Z); }
            }
        }

        public bool InShardField(float x, float z) { foreach (var f in ShardFields) if (Dist(x, z, f.X, f.Z) <= LeafCircleRadius) return true; return false; }

        // ---- Soldados da floresta: lanceiro corpo a corpo, arqueiro de estilhaço
        private void TickSoldiers(float dt, float hx, float hz, bool inv, List<TreeEvent> ev)
        {
            foreach (var s in Soldiers)
            {
                if (!s.Alive) continue;
                float d = Dist(hx, hz, s.X, s.Z), range = s.Archer ? 9f : 2.5f * s.Scale;
                if (d > range * 0.84f) { float step = Math.Min((s.Archer ? 2.2f : 3.2f) * dt, d - range * 0.84f); s.X += (hx - s.X) / d * step; s.Z += (hz - s.Z) / d * step; }
                s.AtkCd -= dt;
                if (s.AtkCd <= 0f && d <= range)
                {
                    s.AtkCd = s.Archer ? 2.6f : 2f;
                    ev.Add(new TreeEvent { Kind = TreeEventKind.SoldierAttack, X = s.X, Z = s.Z, Index = s.Id, Value = s.Archer ? 1f : 0f });
                    if (!inv) Hit(ev, TreeSkill.ChamadoClareira, (s.Archer ? DmgArcher : DmgLancer) * s.Scale, s.X, s.Z);
                }
            }
        }

        // ---- Maré do Rio Verde: duas ondas em direções alternadas; platô (elevado) ou pulo/esquiva evitam
        private void TickWaves(float dt, float hx, float hz, bool inv, bool elevated, List<TreeEvent> ev)
        {
            bool all = true;
            for (int i = 0; i < Waves.Count; i++)
            {
                var w = Waves[i];
                if (w.Done) continue;
                all = false;
                if (w.Delay > 0f) { w.Delay -= dt; if (w.Delay <= 0f) ev.Add(new TreeEvent { Kind = TreeEventKind.WaveStart, Skill = TreeSkill.MareRio, Index = i, Value = w.Dir, X = WaveAxis }); continue; }
                float prev = w.Front; w.Front += w.Dir * WaveSpeed * dt;
                float hc = WaveAxis == 0 ? hx : hz;
                float lo = Math.Min(prev, w.Front) - WaveHalfThickness, hi = Math.Max(prev, w.Front) + WaveHalfThickness;
                if (!w.HitHero && hc >= lo && hc <= hi && !inv && !elevated) { w.HitHero = true; Hit(ev, TreeSkill.MareRio, DmgWave, hx, hz); }
                if (Math.Abs(w.Front) > ArenaRadius + 0.5f && Math.Sign(w.Front) == w.Dir) w.Done = true;
            }
            if (all) End();
        }

        // ---- Açoite de Galhos: baixo (0,9 s) → diagonal (1,7 s); galho preso 3 s = base exposta
        private void TickSweep(float hx, float hz, bool inv, List<TreeEvent> ev)
        {
            if (!_lowDone && SkillT >= SweepLowAt) { _lowDone = true; Sweep(0, hx, hz, inv, ev); }
            if (!_highDone && SkillT >= SweepHighAt)
            {
                _highDone = true; Sweep(1, hx, hz, inv, ev);
                _stuckT = BranchStuckSeconds;
                ev.Add(new TreeEvent { Kind = TreeEventKind.BranchStuck, Skill = TreeSkill.AcoiteGalhos, X = _sweepAimX * 7f, Z = _sweepAimZ * 7f, Value = BranchStuckSeconds });
                End(); Recover = 0.4f; // a recuperação é o galho preso
            }
        }

        private void Sweep(int idx, float hx, float hz, bool inv, List<TreeEvent> ev)
        {
            ev.Add(new TreeEvent { Kind = TreeEventKind.BranchSweep, Skill = TreeSkill.AcoiteGalhos, X = _sweepAimX, Z = _sweepAimZ, Index = idx });
            float d = (float)Math.Sqrt(hx * hx + hz * hz);
            if (inv || d > SweepRange * Scale) return;
            float cos = d < 0.01f ? 1f : (hx * _sweepAimX + hz * _sweepAimZ) / d;
            if (cos >= Math.Cos(SweepHalfAngle * Math.PI / 180.0)) Hit(ev, TreeSkill.AcoiteGalhos, DmgSweep, hx, hz);
        }

        // ---- Mil Invernos de Vidro: muralha, 3 pulsos (5 rápidos na revanche) + lanças nos espaços livres; cerne 5 s
        private void TickSpecial(float dt, float hx, float hz, bool inv, List<TreeEvent> ev)
        {
            if (_pulseIdx < PulseCount && SkillT >= _pulseNext && _pulseFront < 0f)
            {
                _pulseFront = 0f; _pulseHit = false; PulsesFired++;
                ev.Add(new TreeEvent { Kind = TreeEventKind.Pulse, Skill = TreeSkill.MilInvernos, Index = _pulseIdx, Value = PulseSpeed });
            }
            if (_pulseFront >= 0f)
            {
                float prev = _pulseFront; _pulseFront += PulseSpeed * dt;
                float r = (float)Math.Sqrt(hx * hx + hz * hz);
                if (!_pulseHit && !inv && r >= prev - PulseHalfThickness && r <= _pulseFront + PulseHalfThickness) { _pulseHit = true; Hit(ev, TreeSkill.MilInvernos, DmgPulse, hx, hz); }
                if (_pulseFront > WallRadius) { _pulseFront = -1f; _pulseIdx++; _pulseNext = SkillT + PulseEvery - WallRadius / PulseSpeed * 0.5f; }
            }
            // lanças de vidro nos espaços livres (longe dos pulsos e do tronco)
            if (_pulseIdx < PulseCount) { _spearCd -= dt; if (_spearCd <= 0f) { _spearCd = SpearEvery; SpawnSpear(hx, hz, ev); } }
            for (int i = _pendingSpears.Count - 1; i >= 0; i--)
            {
                var sp = _pendingSpears[i]; sp[2] -= dt;
                if (sp[2] > 0f) continue;
                _pendingSpears.RemoveAt(i);
                ev.Add(new TreeEvent { Kind = TreeEventKind.SpearImpact, Skill = TreeSkill.MilInvernos, X = sp[0], Z = sp[1] });
                if (!inv && Dist(hx, hz, sp[0], sp[1]) <= SpearRadius) Hit(ev, TreeSkill.MilInvernos, DmgSpear, sp[0], sp[1]);
            }
            if (_pulseIdx >= PulseCount && _pendingSpears.Count == 0)
            {
                SpecialsDone++; WallClosed = false; _coreT = CoreOpenSeconds;
                ev.Add(new TreeEvent { Kind = TreeEventKind.CoreOpen, Skill = TreeSkill.MilInvernos, Value = CoreOpenSeconds, Index = SpecialsDone });
                End(); Recover = 0.4f;
            }
        }

        private void SpawnSpear(float hx, float hz, List<TreeEvent> ev)
        {
            float x, z;
            if (_rng.Next(3) == 0) { x = hx; z = hz; } // uma em cada três mira o herói
            else { double a = _rng.NextDouble() * Math.PI * 2, r = 4 + _rng.NextDouble() * (WallRadius - 5); x = (float)(Math.Cos(a) * r); z = (float)(Math.Sin(a) * r); }
            _pendingSpears.Add(new[] { x, z, SpearWarn });
            ev.Add(new TreeEvent { Kind = TreeEventKind.SpearWarn, Skill = TreeSkill.MilInvernos, X = x, Z = z, Value = SpearWarn });
        }

        private static void Hit(List<TreeEvent> ev, TreeSkill s, float dmg, float x, float z) => ev.Add(new TreeEvent { Kind = TreeEventKind.HeroHit, Skill = s, Value = dmg, X = x, Z = z });
        private static float Dist(float ax, float az, float bx, float bz) { float dx = ax - bx, dz = az - bz; return (float)Math.Sqrt(dx * dx + dz * dz); }
        private static void ClampArena(ref float x, ref float z) { float l = (float)Math.Sqrt(x * x + z * z), m = WallRadius - 1.5f; if (l > m) { x *= m / l; z *= m / l; } }
    }
}
