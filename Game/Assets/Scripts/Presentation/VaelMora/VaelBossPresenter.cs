using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Core.World;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>Quem hospeda a luta (controlador da cena): herói, dano e câmera.</summary>
    public interface IVaelBossHost
    {
        Vector3 HeroFeet { get; }
        bool HeroInvulnerable { get; }
        void DamageHero(float perThousand, Vector3 from);
        Camera Camera { get; }
        GameLanguage Language { get; }
    }

    public enum VaelLockTarget { Feet = 0, Chest = 1 }

    /// <summary>
    /// Luta completa do Vael na cena: VaelBossFight (lógica) + modelo 17 m (VaelMoraCrystalGuardianBoss) + VFX com a arte do Mayke
    /// + HUD + câmera de boss colossal com lock-on de 2 pontos + Dilatação Temporal (vinheta, ampulheta, low-pass) + legendas.
    /// Hook: <see cref="Create"/>(arena, host, parent) e o host chama Tick/HeroStrike/NotifyDash.
    /// </summary>
    public sealed class VaelBossPresenter : MonoBehaviour
    {
        public VaelBossFight Fight { get; private set; }
        public VaelMoraCrystalGuardianBoss Model { get; private set; }
        public IVaelArena Arena { get; private set; }
        public VaelBossHud Hud { get; private set; }
        public VaelVfx Vfx { get; private set; }
        public VaelBossCamera Cam { get; private set; }
        public VaelLockTarget Lock => Cam != null ? Cam.Lock : VaelLockTarget.Feet;
        public float HeroMoveMultiplier => Fight != null ? Fight.HeroMoveMultiplier : 1f;
        public float HeroTimeScale => Fight != null ? Fight.HeroTimeScaleAt(VaelArenaUtil.Flat(_host.HeroFeet)) : 1f;
        public bool Defeated => Fight != null && Fight.Defeated;
        public event System.Action OnDefeated;
        public readonly List<VaelEvent> LastEvents = new List<VaelEvent>();

        private IVaelBossHost _host;
        private readonly List<VaelEvent> _ev = new List<VaelEvent>();
        private float Y => Arena.MandalaFloor != null ? Arena.MandalaFloor.position.y : 0f;
        private readonly Dictionary<int, VaelVfx.Fx> _beams = new Dictionary<int, VaelVfx.Fx>();
        private readonly List<VaelVfx.Fx> _sentence = new List<VaelVfx.Fx>();
        private VaelVfx.Fx _echoTrail, _chargeFx, _crystalFx, _clockFx, _vortexFx;
        private readonly List<VaelVfx.Fx> _stasis = new List<VaelVfx.Fx>();
        private AudioLowPassFilter _lowPass;
        private VaelMoraAudio _vmAudio;
        private Transform _crystal;
        public CrystalGuardianFightModifiers Modifiers { get; private set; }
        public System.Action<float> OnRootHealPulse;
        public float RingSlowRemaining { get; private set; }
        public float RingSlowCooldownRemaining { get; private set; }
        public float RingCooldownSeconds => 12f * (Modifiers != null ? Mathf.Max(0.3f, Modifiers.RingTemporalCooldownMultiplier) : 1f);
        private float _rootHealTimer;
        private float _acidWaveTimer;

        public bool TryRingSlow()
        {
            if (Fight == null || Fight.Defeated || !Fight.Started || RingSlowCooldownRemaining > 0f)
                return false;
            RingSlowRemaining = 4.5f;
            RingSlowCooldownRemaining = RingCooldownSeconds;
            if (Vfx != null)
                Vfx.Spawn("vael_est_bubble", BossPosition, 18f, new Color(0.45f, 0.80f, 1f), 1.4f, VaelVfx.Facing.Ground, 1.0f);
            return true;
        }

        public static VaelBossPresenter Create(IVaelArena arena, IVaelBossHost host, Transform parent, int maxHp = VaelBossFight.BaseMaxHp, CrystalGuardianFightModifiers mods = null)
        {
            var go = new GameObject("Vael_Boss"); if (parent != null) go.transform.SetParent(parent, false);
            var p = go.AddComponent<VaelBossPresenter>();
            p._host = host; p.Arena = arena;
            p.Modifiers = mods ?? new CrystalGuardianFightModifiers();
            p._rootHealTimer = 10f;
            p._acidWaveTimer = p.Modifiers.AcidWaveIntervalSeconds > 1f ? p.Modifiers.AcidWaveIntervalSeconds : VaelMoraProgress.SlimeAcidWaveInterval;
            if (host?.Camera != null) p._vmAudio = host.Camera.GetComponent<VaelMoraAudio>();
            p.Fight = new VaelBossFight(VaelArenaUtil.ToGeometry(arena), maxHp);
            var spawn = arena.BossSpawn != null ? arena.BossSpawn : arena.MandalaFloor;
            p.Model = VaelMoraCrystalGuardianBoss.Spawn(spawn, Vector3.zero, Quaternion.identity);
            if (p.Model != null) p._crystal = FindDeep(p.Model.transform, "chest");
            p.Vfx = VaelVfx.Ensure(go.transform); p.Vfx.Cam = host.Camera;
            p.Hud = VaelBossHud.Create(host.Camera);
            p.Cam = VaelBossCamera.Create(host, p, go.transform);
            return p;
        }

        static Transform FindDeep(Transform r, string n) { foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }

        public Vector3 BossPosition => Model != null ? Model.transform.position : (Arena.MandalaFloor != null ? Arena.MandalaFloor.position : Vector3.zero);
        public Vector3 CrystalPosition => _crystal != null ? _crystal.position + Vector3.up * 1.5f : BossPosition + Vector3.up * VaelMoraCrystalGuardianBoss.TargetHeightMeters * 0.66f;
        public Vector3 FeetLockPosition => BossPosition + Vector3.up * 1.2f;

        public void Begin()
        {
            _ev.Clear(); Fight.Begin(_ev);
            Hud.SetVisible(true); Cam.Activate();
            if (Model != null) Model.PlayIntro();
            Dispatch();
        }

        public void NotifyDash(Vector3 destination) { _ev.Clear(); Fight.NotifyDash(VaelArenaUtil.Flat(destination), _ev); Dispatch(); }

        /// <summary>Golpe do herói. Pés/corpo = corpo-a-corpo ou à distância no alcance; cristal = lock no peito com o cristal exposto ou golpe à distância na carga.</summary>
        public bool HeroStrike(int damage, bool heavy, Vector3 heroFeet, float reach, bool ranged)
        {
            if (Fight == null || Fight.Defeated) return false;
            float bodyR = VaelMoraCrystalGuardianBoss.TargetHeightMeters * 0.26f;
            float d = Vector3.Distance(new Vector3(heroFeet.x, 0f, heroFeet.z), new Vector3(BossPosition.x, 0f, BossPosition.z));
            bool atFeet = d <= reach + bodyR;
            bool crystalReach = Fight.CrystalVulnerable && (ranged || Lock == VaelLockTarget.Chest || Fight.Kneeling || Fight.Bowing) && d <= reach + bodyR + (ranged ? 30f : 2f);
            if (!atFeet && !crystalReach) return false;
            int hpBefore = Fight.Hp;
            _ev.Clear(); Fight.ApplyHit(damage, heavy, atFeet, crystalReach, _ev);
            int dealt = Mathf.Max(0, hpBefore - Fight.Hp);
            if (dealt > 0)
            {
                float bossYaw = Model != null ? Model.transform.eulerAngles.y : 0f;
                var bossArc = TacticalTerrainRules.ComputeArc(heroFeet.x, heroFeet.z, BossPosition.x, BossPosition.z, bossYaw);
                Vector3 popPos = crystalReach ? CrystalPosition : (BossPosition + Vector3.up * 2.6f);
                FloatingDamageNumberSystem.Spawn(popPos, dealt,
                    crystalReach ? DamagePopupKind.Cosmic : DamagePopupKind.Physical,
                    crystalReach || heavy,
                    attackArc: bossArc);
            }
            // sem flinch/stagger: o Vael não reage a golpes (fluxo contínuo; Consistência)
            if (crystalReach && Vfx != null) Vfx.Spawn("vael_est_crystal", CrystalPosition, 6f, VaelBossHud.Amber, 0.5f, VaelVfx.Facing.Billboard, 1.6f);
            Dispatch();
            return true;
        }

        public void Tick(float dt)
        {
            if (Fight == null) return;
            if (RingSlowCooldownRemaining > 0f) RingSlowCooldownRemaining = Mathf.Max(0f, RingSlowCooldownRemaining - dt);
            if (RingSlowRemaining > 0f) RingSlowRemaining = Mathf.Max(0f, RingSlowRemaining - dt);
            if (!Fight.Defeated)
            {
                if (Fight.Started && Modifiers != null)
                {
                    if (Modifiers.LivingRootCoverAndHealPulses)
                    {
                        _rootHealTimer -= dt;
                        if (_rootHealTimer <= 0f)
                        {
                            _rootHealTimer = 10f;
                            OnRootHealPulse?.Invoke(0.06f);
                        }
                    }
                    if (Modifiers.PeriodicAcidWaveDissolvesShield)
                    {
                        _acidWaveTimer -= dt;
                        if (_acidWaveTimer <= 0f)
                        {
                            _acidWaveTimer = Modifiers.AcidWaveIntervalSeconds > 1f ? Modifiers.AcidWaveIntervalSeconds : VaelMoraProgress.SlimeAcidWaveInterval;
                            int acidDmg = Mathf.Max(150, Mathf.RoundToInt(Fight.MaxHp * 0.03f));
                            _ev.Clear();
                            Fight.ApplyHit(acidDmg, true, true, true, _ev);
                            if (Vfx != null)
                                Vfx.Spawn("vael_est_shatter", BossPosition + Vector3.up * 3.5f, 16f, new Color(0.45f, 1f, 0.35f), 0.9f, VaelVfx.Facing.Ground, 1.4f);
                            FloatingDamageNumberSystem.Spawn(BossPosition + Vector3.up * 4.5f, acidDmg, DamagePopupKind.Cosmic, true);
                            Dispatch();
                        }
                    }
                }
                float fightDt = RingSlowRemaining > 0f ? dt * 0.45f : dt;
                var hero = _host.HeroFeet;
                var toHero = new Vector3(hero.x - BossPosition.x, 0f, hero.z - BossPosition.z);
                if (Model != null && toHero.sqrMagnitude > 1f && Fight.Current != VaelSkill.Especial && !Fight.Kneeling && !Fight.Bowing)
                    Model.transform.rotation = Quaternion.Slerp(Model.transform.rotation, Quaternion.LookRotation(toHero), 1f - Mathf.Exp(-1.6f * fightDt));
                float facing = Model != null ? Model.transform.eulerAngles.y : 0f;
                _ev.Clear(); Fight.Tick(fightDt, VaelArenaUtil.Flat(hero), VaelArenaUtil.Flat(BossPosition), facing, _ev);
                Dispatch();
            }
            TickPersistentVfx(dt);
            Hud.Bind(Fight, dt, Fight.Dilation.Active, Fight.Dilation.Remaining);
            Cam.Tick(dt);
            ApplyLowPass();
        }

        private void ApplyLowPass()
        {
            if (_vmAudio != null)
            {
                _vmAudio.SetBossLowPassOverride(Fight != null && Fight.Dilation.Active, 2200f);
                return;
            }
            var cam = _host.Camera; if (cam == null) return;
            _vmAudio = cam.GetComponent<VaelMoraAudio>();
            if (_vmAudio != null)
            {
                _vmAudio.SetBossLowPassOverride(Fight != null && Fight.Dilation.Active, 2200f);
                return;
            }
            if (_lowPass == null) { var l = cam.GetComponent<AudioListener>(); if (l == null) return; _lowPass = cam.gameObject.GetComponent<AudioLowPassFilter>(); if (_lowPass == null) _lowPass = cam.gameObject.AddComponent<AudioLowPassFilter>(); }
            float target = Fight.Dilation.Active ? 2200f : 22000f;
            _lowPass.cutoffFrequency = Mathf.Lerp(_lowPass.cutoffFrequency, target, 0.15f);
            _lowPass.enabled = _lowPass.cutoffFrequency < 21000f;
        }

        private Vector3 W(VmVec2 p, float up = 0.06f) => VaelArenaUtil.World(p, Y + up);
        private float S => VaelMoraCrystalGuardianBoss.TargetHeightMeters / 17f;

        private void Dispatch()
        {
            LastEvents.Clear(); LastEvents.AddRange(_ev);
            foreach (var e in _ev) Handle(e);
        }

        private void Handle(VaelEvent e)
        {
            var vfx = Vfx; var boss = BossPosition;
            switch (e.Kind)
            {
                case VaelEventKind.Line:
                {
                    string lineText = VaelLines.Get(e.LineId, _host.Language);
                    Hud.Subtitle(VaelLines.Speaker, lineText);
                    if (Application.isPlaying && !string.IsNullOrEmpty(lineText))
                        VoiceLineService.EnsureGlobal()?.PlayLine("enemy_boss", lineText, VaelLines.AudioIdFor(e.LineId));
                    break;
                }
                case VaelEventKind.SkillStart:
                    if (Model != null) Model.PlaySkill(e.Skill);
                    if (e.Skill == VaelSkill.EcoDoPassado) vfx.Spawn("vael_eco_charge", boss + Vector3.up * 9f * S, 7f, VaelBossHud.Gold, VaelBossFight.EcoWindup, VaelVfx.Facing.Billboard, 1.4f);
                    if (e.Skill == VaelSkill.SentencaDoFuturo) vfx.Spawn("vael_sent_lock", boss + Vector3.up * 14f * S, 5f, VaelBossHud.Violet, 0.8f, VaelVfx.Facing.Billboard, 1.4f);
                    if (e.Skill == VaelSkill.Cajado) vfx.Spawn("vael_pend_plant", boss + Vector3.up * 10f * S, 4f, VaelBossHud.Amber, VaelBossFight.CajadoWindup, VaelVfx.Facing.Billboard, 1.2f);
                    break;
                case VaelEventKind.Strike:
                    if (e.Skill == VaelSkill.Porrada) { vfx.Spawn("vael_pend_shock", boss + (Model != null ? Model.transform.forward : Vector3.forward) * 6f + Vector3.up * 0.08f, 2f, VaelBossHud.Amber, 0.6f, VaelVfx.Facing.Ground, 1.6f).SizeTo = 20f; Cam.Shake(0.6f); }
                    if (e.Skill == VaelSkill.Cajado) { var t = W(e.Pos); vfx.SpawnBeam("vael_est_beam", boss + Vector3.up * 11f * S, t + Vector3.up, 1.6f, VaelBossHud.Amber, 0.35f, 1.6f); vfx.Spawn("vael_eco_detonation", t + Vector3.up, 6f, VaelBossHud.Amber, 0.6f, VaelVfx.Facing.Billboard, 1.6f); }
                    if (e.Skill == VaelSkill.EcoDoPassado) EcoArc(e.Value, 1f);
                    break;
                case VaelEventKind.EchoTrail:
                    _echoTrail = vfx.Spawn("vael_eco_trail", boss + Vector3.up * 0.1f, Fight.Arena.ArenaRadius * 2f, new Color(1f, 0.82f, 0.4f), VaelBossFight.EchoDelay + VaelBossFight.EchoTrailLinger, VaelVfx.Facing.Ground, 0.9f);
                    _echoTrail.T.rotation = Quaternion.Euler(90f, e.Value - 90f, 0f);
                    vfx.Spawn("vael_eco_silhouette", boss + Quaternion.Euler(0f, e.Value, 0f) * Vector3.forward * 10f + Vector3.up * 6f, 10f, new Color(1f, 0.8f, 0.4f, 0.8f), VaelBossFight.EchoDelay, VaelVfx.Facing.Billboard, 0.8f);
                    break;
                case VaelEventKind.EchoStrike:
                    EcoArc(e.Value, 0.85f);
                    vfx.Spawn("vael_eco_shatter", boss + Quaternion.Euler(0f, e.Value, 0f) * Vector3.forward * 10f + Vector3.up * 6f, 12f, VaelBossHud.Gold, 0.7f, VaelVfx.Facing.Billboard, 1.3f);
                    break;
                case VaelEventKind.EchoDissipated:
                    if (_echoTrail != null) vfx.Kill(_echoTrail);
                    vfx.Spawn("vael_eco_embers", boss + Vector3.up * 2f, 18f, VaelBossHud.Gold, 1.2f, VaelVfx.Facing.Billboard, 0.8f);
                    break;
                case VaelEventKind.SentenceCircle:
                {
                    var p = W(e.Pos);
                    var seal = vfx.Spawn("vael_sent_seal", p, e.Value * 2f, VaelBossHud.Violet, VaelBossFight.SentenceCircleSeconds, VaelVfx.Facing.Ground, 1.1f);
                    var ring = vfx.Spawn("vael_sent_circle", p + Vector3.up * 0.02f, e.Value * 2f * 1.9f, VaelBossHud.Violet, VaelBossFight.SentenceCircleSeconds, VaelVfx.Facing.Ground, 1.4f);
                    ring.SizeTo = e.Value * 2f; // anel externo fechando
                    _sentence.Add(seal); _sentence.Add(ring);
                    break;
                }
                case VaelEventKind.SentenceLocked:
                    vfx.Spawn("vael_sent_warning", W(e.Pos), 9f, VaelBossHud.Violet, 0.6f, VaelVfx.Facing.Ground, 1.6f);
                    break;
                case VaelEventKind.SentenceExplode:
                    vfx.Spawn("vael_sent_shatter", W(e.Pos), e.Value * 2.4f, VaelBossHud.Violet, 0.5f, VaelVfx.Facing.Ground, 1.8f);
                    vfx.Spawn("vael_sent_eruption", W(e.Pos, 3f), 7f, VaelBossHud.Violet, 0.6f, VaelVfx.Facing.Billboard, 1.6f);
                    vfx.Spawn("vael_sent_mist", W(e.Pos, 1f), 8f, VaelBossHud.Violet, 1.3f, VaelVfx.Facing.Billboard, 0.6f);
                    break;
                case VaelEventKind.PendulumPlant:
                    vfx.Spawn("vael_pend_plant", W(e.Pos, 1.5f), 10f, VaelBossHud.Amber, 0.6f, VaelVfx.Facing.Billboard, 1.8f);
                    vfx.Spawn("vael_pend_shock", W(e.Pos), 4f, new Color(0.5f, 0.85f, 1f), 0.9f, VaelVfx.Facing.Ground, 1.4f).SizeTo = 18f;
                    Cam.Shake(0.8f);
                    break;
                case VaelEventKind.RingLit:
                {
                    var r = Fight.Arena.Rings[e.Index]; float mid = (r.inner + r.outer);
                    Arena.SetRingGlow(e.Index, VaelBossHud.Amber, 1f);
                    vfx.Spawn("vael_pend_ring_over", W(Fight.Arena.Center), mid, new Color(1f, 0.7f, 0.35f), VaelBossFight.RingFuse, VaelVfx.Facing.Ground, 1.2f);
                    break;
                }
                case VaelEventKind.RingExplode:
                {
                    var r = Fight.Arena.Rings[e.Index]; float mid = (r.inner + r.outer);
                    Arena.SetRingGlow(e.Index, new Color(0.5f, 0.85f, 1f), 0.25f);
                    vfx.Spawn("vael_pend_ring_lit", W(Fight.Arena.Center), mid, new Color(0.55f, 0.9f, 1f), 0.5f, VaelVfx.Facing.Ground, 1.8f);
                    vfx.Spawn("vael_pend_ring_cool", W(Fight.Arena.Center, 0.03f), mid, new Color(0.4f, 0.75f, 1f), 1.4f, VaelVfx.Facing.Ground, 0.7f);
                    for (int k = 0; k < 6; k++)
                    {
                        float a = k / 6f * Mathf.PI * 2f + e.Index; float rr = mid * 0.5f;
                        vfx.Spawn("vael_pend_flames", W(Fight.Arena.Center + new VmVec2(Mathf.Sin(a) * rr, Mathf.Cos(a) * rr), 3.5f), 7f, new Color(0.6f, 0.85f, 1f), 0.7f, VaelVfx.Facing.Billboard, 1.0f);
                    }
                    break;
                }
                case VaelEventKind.ClockHands:
                    if (_clockFx == null || !_clockFx.Alive) _clockFx = vfx.Spawn("vael_pend_hands", W(Fight.Arena.Center, 0.12f), Fight.Arena.ArenaRadius * 2f, new Color(1f, 0.8f, 0.45f), 6f, VaelVfx.Facing.Ground, 1.2f);
                    _clockFx.Age = Mathf.Min(_clockFx.Age, 1f);
                    _clockFx.T.rotation = Quaternion.Euler(90f, e.Value, 0f);
                    break;
                case VaelEventKind.BeamWarning:
                    Hud.OffscreenWarning(_host.Camera, W(e.Pos, 3f), VaelBossFight.BeamWarningLead);
                    Arena.SetNicheGlow(e.Index, new Color(0.75f, 0.6f, 1f), 1f);
                    vfx.Spawn("vael_maos_resonance", W(e.Pos, 4f), 6f, new Color(0.8f, 0.7f, 1f), VaelBossFight.BeamWarningLead, VaelVfx.Facing.Billboard, 1.0f);
                    break;
                case VaelEventKind.BeamStart:
                {
                    var a = W(e.Pos, 4f); var b = boss + Vector3.up * 3f;
                    _beams[e.Index] = vfx.SpawnBeam("vael_maos_beam", a, b, VaelBossFight.BeamHalfWidth * 2f, new Color(0.8f, 0.75f, 1f), VaelBossFight.BeamSeconds, 1.3f);
                    vfx.Spawn("vael_maos_focus", a, 5f, new Color(0.8f, 0.75f, 1f), VaelBossFight.BeamSeconds, VaelVfx.Facing.Billboard, 1.0f);
                    break;
                }
                case VaelEventKind.BeamEnd:
                    foreach (var kv in _beams) vfx.Kill(kv.Value);
                    foreach (var kv in _beams) vfx.Spawn("vael_maos_collapse", kv.Value.A, 6f, new Color(0.8f, 0.75f, 1f), 0.6f, VaelVfx.Facing.Billboard, 1.0f);
                    _beams.Clear();
                    for (int i = 0; i < Fight.Arena.Niches.Count; i++) Arena.SetNicheGlow(i, new Color(0.7f, 0.6f, 1f), 0.3f);
                    break;
                case VaelEventKind.DilationApplied:
                    vfx.Spawn("vael_maos_mist", _host.HeroFeet + Vector3.up, 4f, new Color(0.7f, 0.6f, 1f), 1.2f, VaelVfx.Facing.Billboard, 0.8f);
                    break;
                case VaelEventKind.StasisSpheres:
                {
                    var f = vfx.Spawn("vael_est_dome", W(e.Pos, e.Value), e.Value * 2.2f, VaelBossHud.Amber, VaelBossFight.StasisSeconds, VaelVfx.Facing.Billboard, 0.9f);
                    f.SizeFrom = 0.5f; _stasis.Add(f);
                    vfx.Spawn("vael_est_bubble", W(e.Pos), e.Value * 2f, VaelBossHud.Amber, VaelBossFight.StasisSeconds, VaelVfx.Facing.Ground, 0.7f);
                    break;
                }
                case VaelEventKind.StasisChargeStart:
                    _chargeFx = vfx.Spawn("vael_est_vortex", CrystalPosition, 8f, VaelBossHud.Amber, e.Value, VaelVfx.Facing.Billboard, 1.2f); _chargeFx.Spin = 90f; _chargeFx.SizeTo = 3f;
                    _crystalFx = vfx.Spawn("vael_est_crystal", CrystalPosition, 5f, VaelBossHud.Amber, e.Value, VaelVfx.Facing.Billboard, 1.4f);
                    break;
                case VaelEventKind.StasisShot:
                    vfx.SpawnBeam("vael_est_beam", CrystalPosition, W(e.Pos, 1f) + (W(e.Pos, 1f) - CrystalPosition).normalized * 20f, 2.4f, VaelBossHud.Amber, 0.5f, 1.8f);
                    Cam.Shake(0.5f);
                    break;
                case VaelEventKind.StasisEnd:
                case VaelEventKind.StasisInterrupted:
                    foreach (var f in _stasis) { vfx.Kill(f); vfx.Spawn("vael_est_shatter", f.T.position, f.SizeFrom * 2f, VaelBossHud.Amber, 0.5f, VaelVfx.Facing.Billboard, 1.2f); }
                    _stasis.Clear(); if (_chargeFx != null) vfx.Kill(_chargeFx); if (_crystalFx != null) vfx.Kill(_crystalFx);
                    break;
                case VaelEventKind.KneelStart:
                    if (Model != null) Model.PlayKneel();
                    Cam.AutoChest(e.Value);
                    break;
                case VaelEventKind.SpecialStart:
                    for (int i = 0; i < Fight.Arena.Niches.Count; i++) Arena.SetNicheGlow(i, Color.black, 0f); // luzes dos nichos apagam
                    _vortexFx = vfx.Spawn("vael_esp_vortex", boss + Vector3.up * 45f, 90f, new Color(0.75f, 0.7f, 1f), VaelBossFight.SpecialSeconds, VaelVfx.Facing.Ground, 0.9f); _vortexFx.Spin = 25f;
                    vfx.Spawn("vael_esp_diagram", W(Fight.Arena.Center, 0.1f), Fight.Arena.ArenaRadius * 2f, new Color(0.9f, 0.75f, 1f), VaelBossFight.SpecialSeconds, VaelVfx.Facing.Ground, 0.8f);
                    break;
                case VaelEventKind.SpecialSilhouette:
                    vfx.Spawn("vael_esp_footprint", W(e.Pos), 5f, VaelBossHud.Gold, 1.5f + e.Index * 0.75f + 0.2f, VaelVfx.Facing.Ground, 1.2f);
                    break;
                case VaelEventKind.SpecialSilhouetteDetonate:
                    vfx.Spawn("vael_eco_detonation", W(e.Pos, 2f), 7f, VaelBossHud.Gold, 0.6f, VaelVfx.Facing.Billboard, 1.6f);
                    break;
                case VaelEventKind.SpecialSpiralPulse:
                {
                    int safe = (int)e.Value; var r = Fight.Arena.Rings[safe];
                    Arena.SetRingGlow(safe, new Color(0.45f, 0.75f, 1f), 1f); // única faixa azul segura
                    vfx.Spawn("vael_pend_ring_lit", W(Fight.Arena.Center), r.inner + r.outer, new Color(0.4f, 0.7f, 1f), 1f, VaelVfx.Facing.Ground, 0.9f);
                    for (int i = 0; i < Fight.Arena.Niches.Count; i++)
                        vfx.SpawnBeam("vael_maos_line", W(Fight.Arena.Niches[i], 3f), W(Fight.Arena.Center, 3f), 2f, new Color(0.85f, 0.7f, 1f), 0.6f, 1.2f);
                    vfx.Spawn("vael_esp_pull", W(Fight.Arena.Center, 4f), Fight.Arena.ArenaRadius * 1.6f, new Color(0.8f, 0.7f, 1f), 0.9f, VaelVfx.Facing.Billboard, 0.9f).SizeTo = 6f;
                    break;
                }
                case VaelEventKind.SpecialImpact:
                    vfx.Spawn("vael_esp_shock", W(e.Pos), 6f, VaelBossHud.Amber, 0.9f, VaelVfx.Facing.Ground, 1.8f).SizeTo = Fight.Arena.ArenaRadius * 2.4f;
                    vfx.Spawn("vael_esp_shards", W(e.Pos, 4f), 20f, VaelBossHud.Amber, 1.2f, VaelVfx.Facing.Billboard, 1.2f);
                    Cam.Shake(1.4f);
                    if (Model != null) Model.Play(VaelMoraCrystalGuardianBoss.AttackOnda, 0.1f, 2.2f);
                    break;
                case VaelEventKind.BowStart:
                    if (Model != null) Model.PlayBow();
                    vfx.Spawn("vael_esp_vuln", CrystalPosition, 9f, VaelBossHud.Amber, e.Value, VaelVfx.Facing.Billboard, 1.3f);
                    for (int i = 0; i < Fight.Arena.Niches.Count; i++) Arena.SetNicheGlow(i, new Color(0.7f, 0.6f, 1f), 0.3f);
                    for (int i = 0; i < Fight.Arena.Rings.Count; i++) Arena.SetRingGlow(i, Color.white, 0f);
                    Cam.AutoChest(e.Value);
                    break;
                case VaelEventKind.HeroHit:
                    if (!_host.HeroInvulnerable) _host.DamageHero(e.Value, boss);
                    break;
                case VaelEventKind.SkillEnd:
                    foreach (var f in _sentence) vfx.Kill(f); _sentence.Clear();
                    if (e.Skill == VaelSkill.PenduloDaMandala) for (int i = 0; i < Fight.Arena.Rings.Count; i++) Arena.SetRingGlow(i, Color.white, 0f);
                    if (_clockFx != null) { vfx.Kill(_clockFx); _clockFx = null; }
                    break;
                case VaelEventKind.Defeated:
                    if (Model != null) Model.PlayDeath();
                    if (Application.isPlaying)
                    {
                        PlanetDiscover.Presentation.Vfx.EnemyBloodFluidVfxController.EnsureForScene(gameObject.scene)
                            .TriggerDeathFluidExplosionByArchetype(
                                BossPosition, 5.5f,
                                PlanetDiscover.Core.Combat.EnemyBloodArchetype.CrystalAndAlien,
                                isBoss: true, isElite: true,
                                hitDirection: _host != null ? (BossPosition - _host.HeroFeet) : Vector3.forward);
                    }
                    Hud.SetVisible(false); Cam.Deactivate();
                    OnDefeated?.Invoke();
                    break;
            }
        }

        private void EcoArc(float angleDeg, float intensity)
        {
            var boss = BossPosition;
            for (int k = -2; k <= 2; k++)
            {
                var dir = Quaternion.Euler(0f, angleDeg + k * 36f, 0f) * Vector3.forward;
                var f = Vfx.Spawn("vael_eco_slash", boss + dir * Fight.Arena.ArenaRadius * 0.55f + Vector3.up * 2.5f, Fight.Arena.ArenaRadius * 0.55f, VaelBossHud.Gold, 0.45f, VaelVfx.Facing.Ground, 1.5f * intensity);
                f.T.rotation = Quaternion.Euler(90f, angleDeg + k * 36f, 0f);
            }
            Cam.Shake(0.4f);
        }

        private void TickPersistentVfx(float dt)
        {
            if (_chargeFx != null && _chargeFx.Alive) _chargeFx.T.position = CrystalPosition;
            if (_crystalFx != null && _crystalFx.Alive) _crystalFx.T.position = CrystalPosition;
            foreach (var kv in _beams) { kv.Value.B = BossPosition + Vector3.up * 3f; }
        }

        private void OnDestroy()
        {
            if (_vmAudio != null) _vmAudio.ClearBossLowPassOverride();
            else if (_lowPass != null) { _lowPass.cutoffFrequency = 22000f; _lowPass.enabled = false; }
            if (Hud != null) Destroy(Hud.gameObject);
        }
    }

    /// <summary>
    /// Câmera de boss colossal (§C): transição de 1,5 s com recuo +40% e FOV 60→70°, LookAt acima do ombro, enquadrando
    /// pés+mandala+tronco/cristal. Lock-on de 2 pontos (scroll/analógico direito): Pés (padrão) e Cristal do Peito
    /// (automático à distância e nas janelas de ajoelhar/curvar).
    /// </summary>
    public sealed class VaelBossCamera : MonoBehaviour
    {
        public const float TransitionSeconds = 1.5f, PullBack = 1.4f, FovFrom = 60f, FovTo = 70f, AutoChestDistance = 22f;
        public VaelLockTarget Lock { get; private set; } = VaelLockTarget.Feet;
        public VaelLockTarget ManualLock { get; private set; } = VaelLockTarget.Feet;
        public float Blend { get; private set; }
        public bool Active { get; private set; }
        private CinemachineCamera _v; private CinemachineFollow _follow; private CinemachineRotationComposer _rot;
        private Transform _pivot, _look; private IVaelBossHost _host; private VaelBossPresenter _p;
        private float _autoChestT, _shake;

        public static VaelBossCamera Create(IVaelBossHost host, VaelBossPresenter p, Transform parent)
        {
            var go = new GameObject("VCam_Vael_Colossal"); go.transform.SetParent(parent, false);
            var c = go.AddComponent<VaelBossCamera>(); c._host = host; c._p = p;
            c._pivot = new GameObject("Vael_CamPivot").transform; c._pivot.SetParent(parent, false);
            c._look = new GameObject("Vael_LockPoint").transform; c._look.SetParent(parent, false);
            c._v = go.AddComponent<CinemachineCamera>();
            c._v.Target.TrackingTarget = c._pivot; c._v.Target.LookAtTarget = c._look; c._v.Target.CustomLookAtTarget = true;
            c._v.Lens = LensSettings.Default; c._v.Lens.FieldOfView = FovFrom; c._v.Lens.FarClipPlane = 1500f;
            c._follow = go.AddComponent<CinemachineFollow>(); c._follow.FollowOffset = new Vector3(0f, 7.5f, -11.5f);
            c._follow.TrackerSettings.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.LockToTargetWithWorldUp;
            c._rot = go.AddComponent<CinemachineRotationComposer>();
            c._v.Priority = 0;
            return c;
        }

        public void Activate()
        {
            Active = true; Blend = 0f; _v.Priority = 40;
            if (_host != null && _p != null)
            {
                var hero = _host.HeroFeet;
                var boss = _p.BossPosition;
                var toBoss = boss - hero; toBoss.y = 0f; if (toBoss.sqrMagnitude < 0.01f) toBoss = Vector3.forward;
                _pivot.position = hero + Vector3.up * 1.6f;
                _pivot.rotation = Quaternion.LookRotation(toBoss.normalized);
                _look.position = Lock == VaelLockTarget.Chest ? _p.CrystalPosition : _p.FeetLockPosition;
                _v.PreviousStateIsValid = false;
            }
            var brain = _host.Camera != null ? _host.Camera.GetComponent<CinemachineBrain>() : null;
            if (brain != null) brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, TransitionSeconds);
        }
        public void Deactivate() { Active = false; _v.Priority = 0; }
        public void Shake(float amount)
        {
            if (!GameSettingsManager.ScreenShakeEnabled) return;
            _shake = Mathf.Max(_shake, amount);
        }
        public void AutoChest(float seconds) => _autoChestT = Mathf.Max(_autoChestT, seconds);
        public void ToggleLock() => ManualLock = ManualLock == VaelLockTarget.Feet ? VaelLockTarget.Chest : VaelLockTarget.Feet;

        /// <summary>Regra pura do lock (testável): cristal automático à distância e nas janelas de ajoelhar/curvar.</summary>
        public static VaelLockTarget ResolveLock(VaelLockTarget manual, float distance, bool kneelOrBow)
            => (kneelOrBow || distance > AutoChestDistance) ? VaelLockTarget.Chest : manual;

        public void Tick(float dt)
        {
            if (!Active) return;
            var m = Mouse.current; var g = Gamepad.current;
            if ((m != null && Mathf.Abs(m.scroll.ReadValue().y) > 0.1f && _scrollCd <= 0f) || (g != null && g.rightStickButton.wasPressedThisFrame)) { ToggleLock(); _scrollCd = 0.3f; }
            _scrollCd -= dt;
            Blend = Mathf.MoveTowards(Blend, 1f, dt / TransitionSeconds);
            float e = Blend * Blend * (3f - 2f * Blend);
            var hero = _host.HeroFeet; var boss = _p.BossPosition;
            float dist = Vector3.Distance(new Vector3(hero.x, 0, hero.z), new Vector3(boss.x, 0, boss.z));
            if (_autoChestT > 0f) _autoChestT -= dt;
            Lock = ResolveLock(ManualLock, dist, _autoChestT > 0f || (_p.Fight != null && (_p.Fight.Kneeling || _p.Fight.Bowing)));
            var target = Lock == VaelLockTarget.Chest ? _p.CrystalPosition : _p.FeetLockPosition;
            _look.position = Vector3.Lerp(_look.position, target, 1f - Mathf.Exp(-5f * dt));
            // pivô atrás do herói, voltado ao boss; um pouco acima do ombro
            var toBoss = boss - hero; toBoss.y = 0f; if (toBoss.sqrMagnitude < 0.01f) toBoss = Vector3.forward;
            _pivot.position = hero + Vector3.up * 1.6f;
            _pivot.rotation = Quaternion.LookRotation(toBoss.normalized);
            float pull = Mathf.Lerp(1f, PullBack, e);
            Vector3 desiredOffset = new Vector3(1.2f * e, 7.5f * pull + (Lock == VaelLockTarget.Chest ? 2f : 0f), -11.5f * pull);
            // Evita que a câmera da Arena do Vael atravesse a muralha circular externa
            Vector3 worldCam = _pivot.position + _pivot.rotation * desiredOffset;
            Vector3 arenaCenter = (_p.Arena != null && _p.Arena.MandalaFloor != null)
                ? _p.Arena.MandalaFloor.position
                : VaelMoraWorldBuilder.GuardianArenaWorld;
            float maxCamR = (_p.Fight != null && _p.Fight.Arena.ArenaRadius > 1f)
                ? Mathf.Max(12f, _p.Fight.Arena.ArenaRadius - 0.8f)
                : (VaelMoraWorldBuilder.ArenaWallRadius - 2.2f);
            Vector2 relArena = new Vector2(worldCam.x - arenaCenter.x, worldCam.z - arenaCenter.z);
            if (relArena.magnitude > maxCamR)
            {
                Vector3 worldDir = _pivot.rotation * desiredOffset;
                float len = worldDir.magnitude;
                if (len > 1f)
                {
                    float over = relArena.magnitude - maxCamR;
                    float safeLen = Mathf.Clamp(len - over, 4.5f, len);
                    desiredOffset *= (safeLen / len);
                }
            }
            _follow.FollowOffset = desiredOffset;
            _v.Lens.FieldOfView = Mathf.Lerp(FovFrom, FovTo, e);
            if (_shake > 0f)
            {
                if (!GameSettingsManager.ScreenShakeEnabled) _shake = 0f;
                else { _shake = Mathf.MoveTowards(_shake, 0f, dt * 2.5f); _pivot.position += Random.insideUnitSphere * _shake * 0.35f; }
            }
        }
        private float _scrollCd;
    }
}
