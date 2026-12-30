using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.VaelMora
{
    public enum GlobSkill { Nenhuma = 0, ChuvaSucata = 1, Arrancada = 2, Vortice = 3, JatoBolhas = 4, Esmagamento = 5, TudoQueAfunda = 6 }
    public enum GlobEventKind
    {
        SkillStart, WallSlam, LaneWarn, LaneDrop, Compress, DashStart, DashEnd, VortexStart, Pull, VortexEnd, OrbSpawn, BubbleSpawn, BubblePop, CloudSpawn, CloudEnd,
        SilhouetteWarn, Rise, CrashImpact, WaveSpawn, WaveEnd, Inflate, BeamWarn, BeamFire, RicochetSpawn, Expel, CoreOpen, CoreClose, BossMove,
        FormDefeated, VideoStart, Form2Begin, Defeated, HeroHit
    }
    public struct GlobEvent
    {
        public GlobEventKind Kind; public GlobSkill Skill; public float X, Y, X2, Y2, Value; public int Index;
        public override string ToString() => $"{Kind}/{Skill} #{Index} ({X:0.#},{Y:0.#}) v={Value:0.##}";
    }
    public sealed class GlobProjectile { public int Id; public float X, Y, Vx, Vy, Age, Life, Radius; public bool Ricochet, Orb; }
    public sealed class GlobCloud { public float X, Y, Radius, Remaining, TickCd; }
    public sealed class GlobWave { public float X, Dir; }

    /// <summary>
    /// Rei Glob, O Grande Comedor (GUARDIANS_DESIGN §3) — 2D submerso, coordenadas da arena (x → direita, y ↑; origem no centro da câmara).
    /// 5 skills + Especial "Tudo Que Afunda é Meu" (50%), núcleo exposto 4 s (×2); fora dele a gelatina cristalina dá ×0,4. Sem postura.
    /// Forma 12x: ao zerar a forma 1 → VideoStart (Video_04_GlobForma12x); nos últimos 0,4 s do vídeo começa a forma 2 = MESMAS skills,
    /// escala visual 12x (somente visual!), HP ×2 (135.000 via BossEncounterCatalog), geometria ×1,5, dano ×1,8, recuperação mais curta, núcleo 5 s.
    /// </summary>
    public sealed class GlobKingFight
    {
        public const float MinX = -21f, MaxX = 23f, FloorY = -11f, CeilY = 13f, HomeX = 16.5f, HomeY = -3f; // casam com a arte glob_ref (caverna à direita)
        public const float LaneWarn = 1.1f, LaneHalf = 1.6f, LaneEnd = 1.8f;
        /// <summary>12x: o titã está fora do quadro — aviso de faixa no chão mais longo (≥1 s antes do impacto mais cedo).</summary>
        public const float Compress12xSeconds = 1.3f;
        public float CompressNow => Form == 2 ? Compress12xSeconds : CompressSeconds;
        public const float CompressSeconds = 0.8f, DashSeconds = 1.0f, CrestHeight = 5f, BodyHalf = 3f, DashEnd = 2.6f;
        public const float VortexSeconds = 4f, PullForce = 5f, MouthRadius = 3f, OrbSpeed = 4f, OrbRadius = 1f;
        public const float BubbleLife = 4f, BubbleRadius = 1.1f, CloudSeconds = 3f, CloudRadius = 2.2f, CloudTick = 0.5f;
        public const float SilhouetteSeconds = 1.2f, CrashHalf = 4f, CrashHeight = 8f, WaveSpeed = 8f, WaveHeight = 2.2f, WaveHalf = 1f, CrashEnd = 3f;
        public const float SpecialHp = 0.5f, InflateSeconds = 1.5f, InflateRadius = 12f, BeamWarnSeconds = 1f, BeamHalf = 1.4f, BeamRange = 40f;
        public const float RicochetSpeed = 7f, RicochetLife = 4f, SuckFrom = 3.5f, ExpelAt = 5.5f, SuckForce = 6f, ExpelImpulse = 14f;
        public const float CoreSeconds1 = 4f, CoreSeconds2 = 5f, ArmorMultiplier = 0.4f, CoreMultiplier = 2f;
        /// <summary>12x = escala visual apenas; HP da forma 2 é 2.0x (135.000) e dano é 1.8x (via BossEncounterCatalog).</summary>
        public const float Form2VisualScale = 12f, Form2GeometryScale = 1.5f, Form2DamageMultiplier = 1.8f, Form2HpMultiplier = 2f, CrossfadeSeconds = 0.4f;
        public const float DmgLane = 240f, DmgDash = 300f, DmgOrb = 150f, DmgMouth = 260f, DmgBubble = 180f, DmgCloud = 60f, DmgCrash = 320f, DmgWave = 200f,
            DmgInflate = 220f, DmgBeam = 280f, DmgRicochet = 160f;
        public static readonly GlobSkill[] Rotation = { GlobSkill.ChuvaSucata, GlobSkill.Arrancada, GlobSkill.Vortice, GlobSkill.JatoBolhas, GlobSkill.Esmagamento };
        public static readonly float[] BeamAngles = { 150f, 170f, 190f, 210f, 230f };

        public static BossTierStats Form1Stats => BossEncounterCatalog.GetStats(BossEncounterCatalog.IdVaelMoraGlob, BossEncounterTier.Encounter1x);
        public static BossTierStats Form2Stats => BossEncounterCatalog.GetStats(BossEncounterCatalog.IdVaelMoraGlob, BossEncounterTier.Rematch2x);
        public BossEncounterTier Tier => Form == 2 ? BossEncounterTier.Rematch2x : BossEncounterTier.Encounter1x;
        public BossTierStats TierStats => Form == 2 ? Form2Stats : Form1Stats;
        public int Level => TierStats.Level;
        public float Form2HpScale => Form2Stats.MaxHp / (float)Math.Max(1, Form1Stats.MaxHp);

        public int Form { get; private set; } = 1;
        public float VisualScale => TierStats.VisualScaleMultiplier;
        public float GeoScale => Form == 2 ? Form2GeometryScale : 1f;
        public float CoreSeconds => Form == 2 ? CoreSeconds2 : CoreSeconds1;
        public int BaseHp { get; }
        public int MaxHp { get; private set; }
        public int Hp { get; private set; }
        public bool Defeated { get; private set; }
        public bool Transitioning { get; private set; }
        public float TransitionLength = 10.03f; // presenter troca pela duração real do vídeo (ou do placeholder)
        public float TransitionT { get; private set; }
        public GlobSkill Current { get; private set; }
        public float SkillT { get; private set; }
        public float Recover { get; private set; } = 1.5f;
        public float BossX { get; private set; } = HomeX;
        public float BossY { get; private set; } = HomeY;
        public float BodyRadius { get; private set; } = 4f;
        public bool CoreExposed => _coreT > 0f;
        public bool VortexActive => (Current == GlobSkill.Vortice && SkillT < VortexSeconds) || (Current == GlobSkill.TudoQueAfunda && SkillT >= SuckFrom && SkillT < ExpelAt);
        public int SpecialsDone { get; private set; }
        public readonly List<float> Lanes = new List<float>();
        public readonly List<GlobProjectile> Projectiles = new List<GlobProjectile>();
        public readonly List<GlobCloud> Clouds = new List<GlobCloud>();
        public readonly List<GlobWave> Waves = new List<GlobWave>();

        private readonly Random _rng; private readonly int _form2HpOverride; private int _cycle, _nextId; private float _coreT, _mouthCd, _crashX, _inflateHitCd; private bool _struck, _hit, _specialQueued;

        // Form 1 (67.500) and Form 2 (135.000, 2.0x HP / 1.8x dmg / 12.0x visual scale) driven by BossEncounterCatalog.
        public GlobKingFight(int baseHp = 67500, int seed = 7)
        {
            var f1 = Form1Stats;
            var f2 = Form2Stats;
            bool isDefault = baseHp <= 0 || baseHp == f1.MaxHp;
            BaseHp = isDefault ? f1.MaxHp : baseHp;
            _form2HpOverride = isDefault
                ? f2.MaxHp
                : (int)Math.Round(baseHp * (f2.MaxHp / (float)Math.Max(1, f1.MaxHp)));
            MaxHp = Hp = BaseHp;
            _rng = new Random(seed);
        }

        public GlobKingFight(BossEncounterTier tier, int seed = 7)
        {
            var f1 = Form1Stats;
            var f2 = Form2Stats;
            BaseHp = f1.MaxHp;
            _form2HpOverride = f2.MaxHp;
            Form = tier == BossEncounterTier.Rematch2x ? 2 : 1;
            MaxHp = Hp = Form == 2 ? _form2HpOverride : BaseHp;
            _rng = new Random(seed);
        }

        public float DamageMultiplier => CoreExposed ? CoreMultiplier : ArmorMultiplier;
        public int Damage(int raw)
        {
            if (raw <= 0 || Defeated || Transitioning) return 0;
            int d = Math.Min(Hp, Math.Max(1, (int)Math.Round(raw * DamageMultiplier)));
            Hp -= d; return d;
        }
        public float HitDamage(float perThousand) => perThousand * TierStats.DamageMultiplier;
        public void Force(GlobSkill s, float hx, float hy, List<GlobEvent> ev) { if (!Transitioning && !Defeated && Current != GlobSkill.TudoQueAfunda) Start(s, hx, hy, ev); }

        public void Tick(float dt, float hx, float hy, bool heroInvulnerable, bool heroSheltered, List<GlobEvent> ev)
        {
            if (dt <= 0f || Defeated) return;
            if (Transitioning)
            {
                TransitionT += dt;
                if (TransitionT >= Math.Max(0f, TransitionLength - CrossfadeSeconds)) BeginForm2(ev);
                return;
            }
            if (Hp <= 0)
            {
                Clear(ev);
                if (Form == 1) { Transitioning = true; TransitionT = 0f; ev.Add(new GlobEvent { Kind = GlobEventKind.FormDefeated }); ev.Add(new GlobEvent { Kind = GlobEventKind.VideoStart, Value = TransitionLength }); }
                else { Defeated = true; ev.Add(new GlobEvent { Kind = GlobEventKind.Defeated }); }
                return;
            }
            bool inv = heroInvulnerable;
            if (_coreT > 0f) { _coreT -= dt; if (_coreT <= 0f) ev.Add(new GlobEvent { Kind = GlobEventKind.CoreClose }); }
            if (!_specialQueued && SpecialsDone < 1 && Hp <= MaxHp * SpecialHp && Current != GlobSkill.TudoQueAfunda && !CoreExposed) _specialQueued = true;
            TickHazards(dt, hx, hy, inv, ev);
            if (Current == GlobSkill.Nenhuma)
            {
                if (CoreExposed) return;
                Recover -= dt;
                if (Recover > 0f) return;
                if (_specialQueued) { _specialQueued = false; Start(GlobSkill.TudoQueAfunda, hx, hy, ev); }
                else Start(Rotation[_cycle++ % Rotation.Length], hx, hy, ev);
                return;
            }
            float prev = SkillT; SkillT += dt;
            switch (Current)
            {
                case GlobSkill.ChuvaSucata: TickRain(prev, hx, hy, inv, ev); break;
                case GlobSkill.Arrancada: TickDash(prev, hx, hy, inv, ev); break;
                case GlobSkill.Vortice: TickVortex(dt, prev, hx, hy, inv, heroSheltered, ev); break;
                case GlobSkill.JatoBolhas: if (SkillT >= BubbleLife + 0.3f) End(); break;
                case GlobSkill.Esmagamento: TickCrash(prev, hx, hy, inv, ev); break;
                case GlobSkill.TudoQueAfunda: TickSpecial(dt, prev, hx, hy, inv, heroSheltered, ev); break;
            }
        }

        private void Start(GlobSkill s, float hx, float hy, List<GlobEvent> ev)
        {
            Current = s; SkillT = 0f; _struck = _hit = false; Lanes.Clear();
            ev.Add(new GlobEvent { Kind = GlobEventKind.SkillStart, Skill = s, X = BossX, Y = BossY });
            float g = GeoScale;
            switch (s)
            {
                case GlobSkill.ChuvaSucata:
                {
                    ev.Add(new GlobEvent { Kind = GlobEventKind.WallSlam, Skill = s, X = MaxX, Y = BossY });
                    Lanes.Add(Clamp(hx, MinX + 2f, MaxX - 2f));
                    while (Lanes.Count < 4) { float x = MinX + 2f + (float)_rng.NextDouble() * (MaxX - MinX - 4f); bool ok = true; foreach (var l in Lanes) if (Math.Abs(l - x) < 5f * g) ok = false; if (ok) Lanes.Add(x); }
                    for (int i = 0; i < Lanes.Count; i++) ev.Add(new GlobEvent { Kind = GlobEventKind.LaneWarn, Skill = s, X = Lanes[i], Y = CeilY, X2 = LaneHalf * g, Value = LaneWarn, Index = i });
                    break;
                }
                case GlobSkill.Arrancada:
                    BossX = HomeX; BossY = FloorY + CrestHeight * g * 0.5f; Move(ev);
                    ev.Add(new GlobEvent { Kind = GlobEventKind.Compress, Skill = s, X = BossX, Y = BossY, X2 = MinX + 2f, Value = CompressNow }); break;
                case GlobSkill.Vortice:
                    ev.Add(new GlobEvent { Kind = GlobEventKind.VortexStart, Skill = s, X = MouthX, Y = BossY, Value = VortexSeconds });
                    int n = 3 + _rng.Next(2);
                    for (int i = 0; i < n; i++) Spawn(ev, MinX + 1f + (float)_rng.NextDouble() * 10f, FloorY + 3f + (float)_rng.NextDouble() * (CeilY - FloorY - 6f), 0f, 0f, VortexSeconds, OrbRadius * g, false, true);
                    break;
                case GlobSkill.JatoBolhas:
                    for (int i = 0; i < 5; i++) Spawn(ev, MouthX, BossY + 1f, -(2f + i * 1.1f) * g, 1.2f + i * 0.25f, BubbleLife, BubbleRadius * g, false, false);
                    break;
                case GlobSkill.Esmagamento:
                    _crashX = Clamp(hx, MinX + 4f, MaxX - 4f); BossX = _crashX; BossY = CeilY - 6f; Move(ev);
                    ev.Add(new GlobEvent { Kind = GlobEventKind.Rise, Skill = s, X = BossX, Y = BossY });
                    ev.Add(new GlobEvent { Kind = GlobEventKind.SilhouetteWarn, Skill = s, X = _crashX, Y = FloorY, Value = SilhouetteSeconds, X2 = CrashHalf * g });
                    break;
                case GlobSkill.TudoQueAfunda:
                    BossX = (MinX + MaxX) * 0.5f; BossY = 0f; Move(ev);
                    ev.Add(new GlobEvent { Kind = GlobEventKind.Inflate, Skill = s, X = BossX, Y = BossY, Value = InflateSeconds, X2 = InflateRadius });
                    _inflateHitCd = 0f; break;
            }
        }

        private float MouthX => BossX - 3f * GeoScale;
        private void Move(List<GlobEvent> ev) => ev.Add(new GlobEvent { Kind = GlobEventKind.BossMove, Skill = Current, X = BossX, Y = BossY });
        private void End() { Current = GlobSkill.Nenhuma; SkillT = 0f; Lanes.Clear(); Recover = 1.6f / Math.Max(0.1f, TierStats.RecoverySpeedMultiplier); BodyRadius = 4f; }
        private void Home(List<GlobEvent> ev) { BossX = HomeX; BossY = HomeY; BodyRadius = 4f; Move(ev); }

        private void TickRain(float prev, float hx, float hy, bool inv, List<GlobEvent> ev)
        {
            if (prev < LaneWarn && SkillT >= LaneWarn)
            {
                for (int i = 0; i < Lanes.Count; i++) ev.Add(new GlobEvent { Kind = GlobEventKind.LaneDrop, Skill = Current, X = Lanes[i], Y = CeilY, X2 = LaneHalf * GeoScale, Index = i });
                if (!inv) foreach (var l in Lanes) if (Math.Abs(hx - l) <= LaneHalf * GeoScale) { Hit(ev, DmgLane, hx, hy); break; }
            }
            if (SkillT >= LaneEnd) End();
        }

        private void TickDash(float prev, float hx, float hy, bool inv, List<GlobEvent> ev)
        {
            float g = GeoScale, c = CompressNow;
            if (prev < c && SkillT >= c) ev.Add(new GlobEvent { Kind = GlobEventKind.DashStart, Skill = Current, X = BossX, Y = BossY, X2 = MinX + 2f, Value = DashSeconds });
            if (SkillT >= c && SkillT < c + DashSeconds)
            {
                float k = (SkillT - c) / DashSeconds; BossX = HomeX + (MinX + 2f - HomeX) * k; Move(ev);
                if (!_hit && !inv && Math.Abs(hx - BossX) <= BodyHalf * g && hy <= FloorY + CrestHeight * g) { _hit = true; Hit(ev, DmgDash, hx, hy); }
            }
            if (prev < c + DashSeconds && SkillT >= c + DashSeconds) ev.Add(new GlobEvent { Kind = GlobEventKind.DashEnd, Skill = Current, X = BossX, Y = BossY });
            if (SkillT >= DashEnd) { Home(ev); End(); }
        }

        private void TickVortex(float dt, float prev, float hx, float hy, bool inv, bool sheltered, List<GlobEvent> ev)
        {
            PullTowards(dt, MouthX, BossY, PullForce, hx, hy, inv, sheltered, ev);
            float dx = hx - MouthX, dy = hy - BossY;
            _mouthCd -= dt;
            if (!inv && _mouthCd <= 0f && dx * dx + dy * dy <= MouthRadius * MouthRadius * GeoScale * GeoScale) { _mouthCd = 1f; Hit(ev, DmgMouth, hx, hy); }
            if (SkillT >= VortexSeconds) { ev.Add(new GlobEvent { Kind = GlobEventKind.VortexEnd, Skill = Current }); End(); }
        }

        /// <summary>Puxa (ou empurra, força negativa) o herói; ancorado atrás de um casco = sem efeito; braçada contra (i-frames) = metade.</summary>
        private void PullTowards(float dt, float tx, float ty, float force, float hx, float hy, bool inv, bool sheltered, List<GlobEvent> ev)
        {
            if (sheltered) return;
            float dx = tx - hx, dy = ty - hy, d = (float)Math.Sqrt(dx * dx + dy * dy); if (d < 0.05f) return;
            float f = force * (inv ? 0.5f : 1f) * dt;
            ev.Add(new GlobEvent { Kind = GlobEventKind.Pull, Skill = Current, X = dx / d * f, Y = dy / d * f });
        }

        private void TickCrash(float prev, float hx, float hy, bool inv, List<GlobEvent> ev)
        {
            float g = GeoScale;
            if (prev < SilhouetteSeconds && SkillT >= SilhouetteSeconds)
            {
                BossY = FloorY + 3f; Move(ev);
                ev.Add(new GlobEvent { Kind = GlobEventKind.CrashImpact, Skill = Current, X = _crashX, Y = FloorY, X2 = CrashHalf * g });
                if (!inv && Math.Abs(hx - _crashX) <= CrashHalf * g && hy <= FloorY + CrashHeight * g) Hit(ev, DmgCrash, hx, hy);
                for (int s = -1; s <= 1; s += 2) { Waves.Add(new GlobWave { X = _crashX, Dir = s }); ev.Add(new GlobEvent { Kind = GlobEventKind.WaveSpawn, Skill = Current, X = _crashX, Y = FloorY, Value = s, X2 = WaveHeight * g }); }
            }
            if (SkillT >= CrashEnd && Waves.Count == 0) { Home(ev); End(); }
        }

        private void TickSpecial(float dt, float prev, float hx, float hy, bool inv, bool sheltered, List<GlobEvent> ev)
        {
            float g = GeoScale, t = SkillT;
            BodyRadius = t < InflateSeconds ? 4f + (InflateRadius - 4f) * t / InflateSeconds : (t < ExpelAt ? InflateRadius : 4f);
            _inflateHitCd -= dt;
            if (t < ExpelAt && !inv && _inflateHitCd <= 0f && Dist(hx, hy, BossX, BossY) <= BodyRadius) { _inflateHitCd = 1f; Hit(ev, DmgInflate, hx, hy); }
            if (prev < InflateSeconds && t >= InflateSeconds)
                for (int i = 0; i < BeamAngles.Length; i++) ev.Add(new GlobEvent { Kind = GlobEventKind.BeamWarn, Skill = Current, X = BossX, Y = BossY, Value = BeamWarnSeconds, X2 = BeamAngles[i], Y2 = BeamHalf * g, Index = i });
            if (prev < InflateSeconds + BeamWarnSeconds && t >= InflateSeconds + BeamWarnSeconds)
            {
                bool hitBeam = false;
                for (int i = 0; i < BeamAngles.Length; i++)
                {
                    ev.Add(new GlobEvent { Kind = GlobEventKind.BeamFire, Skill = Current, X = BossX, Y = BossY, X2 = BeamAngles[i], Y2 = BeamHalf * g, Index = i });
                    double a = BeamAngles[i] * Math.PI / 180.0; float ux = (float)Math.Cos(a), uy = (float)Math.Sin(a);
                    float px = hx - BossX, py = hy - BossY, along = px * ux + py * uy, perp = Math.Abs(-px * uy + py * ux);
                    if (along > 0f && along < BeamRange && perp <= BeamHalf * g) hitBeam = true;
                }
                if (hitBeam && !inv) Hit(ev, DmgBeam, hx, hy);
                for (int i = 0; i < 3; i++) { double a = (200 + i * 40) * Math.PI / 180.0; Spawn(ev, BossX, BossY, (float)Math.Cos(a) * RicochetSpeed, (float)Math.Sin(a) * RicochetSpeed, RicochetLife, BubbleRadius * g, true, false); }
            }
            if (t >= SuckFrom && t < ExpelAt) PullTowards(dt, BossX, BossY, SuckForce, hx, hy, inv, sheltered, ev);
            if (prev < ExpelAt && t >= ExpelAt)
            {
                float dx = hx - BossX, dy = hy - BossY, d = Math.Max(0.1f, (float)Math.Sqrt(dx * dx + dy * dy));
                ev.Add(new GlobEvent { Kind = GlobEventKind.Expel, Skill = Current, X = dx / d * ExpelImpulse, Y = dy / d * ExpelImpulse });
                SpecialsDone++; _coreT = CoreSeconds;
                ev.Add(new GlobEvent { Kind = GlobEventKind.CoreOpen, Skill = Current, X = BossX, Y = BossY, Value = CoreSeconds });
                End();
            }
        }

        private void TickHazards(float dt, float hx, float hy, bool inv, List<GlobEvent> ev)
        {
            for (int i = Projectiles.Count - 1; i >= 0; i--)
            {
                var p = Projectiles[i]; p.Age += dt;
                if (p.Orb) { float dx = MouthX - p.X, dy = BossY - p.Y, d = Math.Max(0.1f, (float)Math.Sqrt(dx * dx + dy * dy)); p.Vx = dx / d * OrbSpeed; p.Vy = dy / d * OrbSpeed; }
                else if (!p.Ricochet) { p.Vx *= (float)Math.Exp(-0.6f * dt); }
                p.X += p.Vx * dt; p.Y += p.Vy * dt;
                if (p.Ricochet)
                {
                    if (p.X < MinX + p.Radius || p.X > MaxX - p.Radius) { p.Vx = -p.Vx; p.X = Clamp(p.X, MinX + p.Radius, MaxX - p.Radius); }
                    if (p.Y < FloorY + p.Radius || p.Y > CeilY - p.Radius) { p.Vy = -p.Vy; p.Y = Clamp(p.Y, FloorY + p.Radius, CeilY - p.Radius); }
                }
                bool touch = Dist(hx, hy, p.X, p.Y) <= p.Radius + 0.4f;
                bool expired = p.Age >= p.Life || (!p.Ricochet && (p.Y > CeilY - 0.5f || p.X < MinX)) || (p.Orb && Dist(p.X, p.Y, MouthX, BossY) < 1f);
                if (touch || expired)
                {
                    if (touch && !inv) Hit(ev, p.Orb ? DmgOrb : p.Ricochet ? DmgRicochet : DmgBubble, hx, hy);
                    ev.Add(new GlobEvent { Kind = GlobEventKind.BubblePop, Skill = Current, X = p.X, Y = p.Y, Index = p.Id, Value = p.Orb ? 1 : p.Ricochet ? 2 : 0 });
                    if (!p.Orb && !p.Ricochet) { Clouds.Add(new GlobCloud { X = p.X, Y = p.Y, Radius = CloudRadius * GeoScale, Remaining = CloudSeconds, TickCd = 0f }); ev.Add(new GlobEvent { Kind = GlobEventKind.CloudSpawn, X = p.X, Y = p.Y, Value = CloudSeconds, X2 = CloudRadius * GeoScale }); }
                    Projectiles.RemoveAt(i);
                }
            }
            for (int i = Clouds.Count - 1; i >= 0; i--)
            {
                var c = Clouds[i]; c.Remaining -= dt; c.TickCd -= dt;
                if (c.Remaining <= 0f) { Clouds.RemoveAt(i); ev.Add(new GlobEvent { Kind = GlobEventKind.CloudEnd, X = c.X, Y = c.Y }); continue; }
                if (!inv && c.TickCd <= 0f && Dist(hx, hy, c.X, c.Y) <= c.Radius) { c.TickCd = CloudTick; Hit(ev, DmgCloud, hx, hy); }
            }
            for (int i = Waves.Count - 1; i >= 0; i--)
            {
                var w = Waves[i]; float before = w.X; w.X += w.Dir * WaveSpeed * dt;
                if (!inv && !_struck && Math.Abs(hx - w.X) <= WaveHalf + Math.Abs(w.X - before) && hy <= FloorY + WaveHeight * GeoScale) { _struck = true; Hit(ev, DmgWave, hx, hy); }
                if (w.X < MinX || w.X > MaxX) { Waves.RemoveAt(i); ev.Add(new GlobEvent { Kind = GlobEventKind.WaveEnd, X = w.X, Y = FloorY }); }
            }
        }

        private void Spawn(List<GlobEvent> ev, float x, float y, float vx, float vy, float life, float r, bool ricochet, bool orb)
        {
            var p = new GlobProjectile { Id = _nextId++, X = x, Y = y, Vx = vx, Vy = vy, Life = life, Radius = r, Ricochet = ricochet, Orb = orb };
            Projectiles.Add(p);
            ev.Add(new GlobEvent { Kind = orb ? GlobEventKind.OrbSpawn : ricochet ? GlobEventKind.RicochetSpawn : GlobEventKind.BubbleSpawn, Skill = Current, X = x, Y = y, Index = p.Id, Value = life, X2 = r });
        }

        private void Clear(List<GlobEvent> ev)
        {
            Projectiles.Clear(); Clouds.Clear(); Waves.Clear(); Lanes.Clear(); Current = GlobSkill.Nenhuma; SkillT = 0f; _coreT = 0f; _specialQueued = false; BodyRadius = 4f;
            BossX = HomeX; BossY = HomeY; Move(ev);
        }

        private void BeginForm2(List<GlobEvent> ev)
        {
            Transitioning = false; Form = 2; MaxHp = Hp = _form2HpOverride; SpecialsDone = 0; _cycle = 0; Recover = 1.5f;
            ev.Add(new GlobEvent { Kind = GlobEventKind.Form2Begin, Value = Form2Stats.VisualScaleMultiplier });
        }

        private void Hit(List<GlobEvent> ev, float dmg, float x, float y) => ev.Add(new GlobEvent { Kind = GlobEventKind.HeroHit, Skill = Current, Value = dmg, X = x, Y = y });
        private static float Dist(float ax, float ay, float bx, float by) { float dx = ax - bx, dy = ay - by; return (float)Math.Sqrt(dx * dx + dy * dy); }
        private static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
    }
}
