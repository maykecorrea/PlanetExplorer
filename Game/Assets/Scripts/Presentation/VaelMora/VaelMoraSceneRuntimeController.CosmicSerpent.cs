using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Serpente Cósmica (GUARDIANS_DESIGN §2): o combate da fase Combate de <see cref="SerpentBossFight"/> é dirigido por
    /// <see cref="CosmicSerpentFight"/> (5 skills + Juízo das Três Bocas, HP compartilhado). Corpo/cabeças = rig procedural
    /// existente (placeholder até o modelo do Mayke); VFX = serp_z1..z6 via <see cref="TreeVfx"/>; HUD = <see cref="CosmicSerpentHud"/>.
    /// Frame local: origem no altar, +Z rumo ao penhasco das cabeças, +X rumo à cabeça Direita.
    /// </summary>
    public sealed partial class VaelMoraSceneRuntimeController
    {
        public CosmicSerpentFight SerpentCombat { get; private set; }
        public bool SerpentRematch { get; set; }
        private CosmicSerpentHud _serpHud;
        private readonly List<CosmicSerpentEvent> _serpEv = new List<CosmicSerpentEvent>();
        private float _serpFloorY, _serpDodgeLockT, _serpLitT, _serpEdgeT;
        private int _serpLit = -1, _serpEdgeSide;
        private Vector3 _serpX = Vector3.right, _serpZ = Vector3.forward;
        private bool _serpDodgedNow;
        private const string SV = "Textures/VFX/Serpent/";
        /// <summary>Slots serp_* usados pelo presenter (teste garante que todos carregam).</summary>
        public static readonly string[] SerpentVfxSlots = { "serp_z1_emerald_danger_corridor", "serp_z1_energy_fangs_snapping", "serp_z1_serpent_eye_game", "serp_z2_downward_pressure_column", "serp_z2_dust_particles_dissolving", "serp_z2_glowing_silver_circular", "serp_z2_marble_slam_impact", "serp_z2_shattered_marble_crater", "serp_z2_shockwave_ring_expanding", "serp_z3_corrosive_venom_pool", "serp_z3_dark_vapor_dissolving", "serp_z3_toxic_splash_crown", "serp_z3_venom_stream_falling", "serp_z4_frost_vapor_torrent", "serp_z4_ground_decal_breath", "serp_z4_ozone_cloud_bank", "serp_z5_dual_energy_slash", "serp_z5_glowing_serpent_lanes", "serp_z5_serpent_pincer_attack", "serp_z6_icewhite_energy_pillar", "serp_z6_iridescent_venom_flooding", "serp_z6_spectral_serpent_rings" };

        /// <summary>Bote Seco: esquivar na finta trava a esquiva até o bote real.</summary>
        public bool SerpentDodgeLocked => SerpentCombat != null && _serpDodgeLockT > 0f;
        public float SerpentDodgeCooldownScale => SerpentCombat != null ? SerpentCombat.DodgeCooldownScale : 1f;
        public CosmicSerpentHud DebugSerpentHud => _serpHud;
        internal void NotifySerpentDodge() { _serpDodgedNow = true; }

        private Vector3 SerpAltarW => VaelMoraVisuals.W(VaelMoraLayout.SerpentAltar, _serpFloorY);
        private Vector3 SW(float x, float z, float up = 0f) => SerpAltarW + _serpX * x + _serpZ * z + Vector3.up * up;
        /// <summary>Topo do altar de julgamento (3 cilindros: raios 9 / 6,5 / 4) acima do chão — os decais iam por baixo dele e sumiam.</summary>
        public static float SerpentAltarTop(float d) => d < 4f ? 2.45f : d < 6.5f ? 1.65f : d < 9f ? 0.85f : 0f;
        /// <summary>Ponto de chão para decal: em cima do degrau do altar que estiver ali.</summary>
        private Vector3 SWg(float x, float z, float up) => SW(x, z, SerpentAltarTop(Mathf.Sqrt(x * x + z * z)) + up);
        /// <summary>Feixe de chão nivelado no ponto mais alto (pontas e meio) para não atravessar os degraus do altar.</summary>
        private TreeVfx.Fx GBeam(TreeVfx v, string slot, Vector3 a, Vector3 b, float width, Color tint, float life, float intensity = 1f)
        {
            var m = SL((a + b) * 0.5f); float y = Mathf.Max(Mathf.Max(a.y, b.y), _serpFloorY + SerpentAltarTop(m.magnitude) + 0.05f);
            if (Mathf.Abs(a.y - b.y) < 3f) { a.y = y; b.y = y; }
            return v.SpawnBeam(slot, a, b, width, tint, life, intensity);
        }
        private Vector2 SL(Vector3 w) { var d = w - SerpAltarW; return new Vector2(Vector3.Dot(d, _serpX), Vector3.Dot(d, _serpZ)); }
        private static readonly int[] SideToRig = { 0, 1, 2 }; // Esquerda→cabeça 0, Meio→1, Direita→2 (rig)

        private void BeginSerpentCombat(Vector3 feet)
        {
            _serpFloorY = ProbeGround(VaelMoraVisuals.W(VaelMoraLayout.SerpentAltar, feet.y + 30f), out bool f); if (!f) _serpFloorY = feet.y;
            var rig = World.SerpentRoot != null ? World.SerpentRoot.GetComponent<VaelMoraSerpentRig>() : null;
            if (rig != null)
            {
                _serpX = Flat(rig.RestPosition(2) - rig.RestPosition(0)).normalized;
                _serpZ = Flat(rig.RestPosition(1) - VaelMoraVisuals.W(VaelMoraLayout.SerpentAltar)).normalized;
            }
            SerpentCombat = new CosmicSerpentFight(SerpentRematch);
            if (_treeVfx == null) { _treeVfx = TreeVfx.Ensure(World.SurfaceRoot); _treeVfx.Cam = _cam; }
            if (_serpHud == null) _serpHud = CosmicSerpentHud.Create(_cam);
            _serpHud.Show(true);
            // contraste: decais/feixes da Serpente ganham sub-brilho escuro + ganho; mármore da praça escurecido durante a luta
            _treeVfx.UnderlayPrefix = SV; _treeVfx.UnderlayDarkness = SerpentUnderlayDarkness; _treeVfx.UnderlayBoost = SerpentVfxBoost; _treeVfx.UnderlayBillboards = false;
            GradeSerpentPlaza(true);
            if (World.SerpentRoot != null && SerpentRematch) World.SerpentRoot.localScale = Vector3.one * Mathf.Min(CosmicSerpentFight.RematchScale, 3f); // placeholder: escala limitada para caber no covil
        }

        public const float SerpentUnderlayDarkness = 0.6f, SerpentVfxBoost = 1.35f, SerpentPlazaGrade = 0.5f;
        private readonly List<Renderer> _serpGraded = new List<Renderer>();
        public int SerpentGradedCount => _serpGraded.Count;

        /// <summary>Escurece o albedo do chão claro da praça (só renderers pequenos atingidos por raios dentro da arena), restaurando ao fim.</summary>
        private void GradeSerpentPlaza(bool on)
        {
            var mpb = new MaterialPropertyBlock();
            foreach (var r in _serpGraded) if (r != null) r.SetPropertyBlock(null);
            _serpGraded.Clear();
            if (!on) return;
            float R = CosmicSerpentFight.ArenaRadiusStart + 6f; var c0 = SW(0f, 0f);
            var area = new Bounds(c0, new Vector3(R * 2f, 6f, R * 2f));
            foreach (var r in World.SurfaceRoot.GetComponentsInChildren<Renderer>())
            {   // chão claro da praça/covil (malhas sem colisor incluídas); terreno inteiro, Serpente e VFX ficam de fora
                if (r is ParticleSystemRenderer || !r.enabled || r.sharedMaterial == null || r.bounds.size.magnitude > 400f || r.bounds.size.magnitude < 8f || !area.Intersects(r.bounds)) continue;
                if (World.SerpentRoot != null && r.transform.IsChildOf(World.SerpentRoot)) continue;
                if (_treeVfx != null && r.transform.IsChildOf(_treeVfx.transform)) continue;
                var b = r.bounds; if (b.size.y > Mathf.Max(b.size.x, b.size.z) * 0.6f) continue; // só pisos (chatos), não paredes/colunas
                var m = r.sharedMaterial; string prop = m.HasProperty("_BaseColor") ? "_BaseColor" : (m.HasProperty("_Color") ? "_Color" : null);
                if (prop == null) continue;
                var c = m.GetColor(prop); if (c.r + c.g + c.b < 1.2f) continue; // só superfícies claras
                mpb.Clear(); mpb.SetColor(prop, new Color(c.r * SerpentPlazaGrade, c.g * SerpentPlazaGrade * 1.02f, c.b * SerpentPlazaGrade * 1.08f, c.a));
                r.SetPropertyBlock(mpb); _serpGraded.Add(r);
            }
        }

        private void EndSerpentCombat()
        {
            if (_serpHud != null) _serpHud.Show(false);
            if (_treeVfx != null && _treeVfx.UnderlayPrefix == SV) _treeVfx.UnderlayPrefix = null;
            GradeSerpentPlaza(false);
            SerpentCombat = null; _serpDodgeLockT = 0f;
        }

        private void TickCosmicSerpent(float dt, Vector3 feet)
        {
            if (SerpentFight.Phase != GuardianPhase.Combate) { if (SerpentCombat != null) EndSerpentCombat(); return; }
            if (World.SerpentRoot == null) return;
            if (SerpentCombat == null) BeginSerpentCombat(feet);
            var rig = World.SerpentRoot.GetComponent<VaelMoraSerpentRig>();
            var l = SL(feet);
            _serpEv.Clear();
            SerpentCombat.Tick(dt, l.x, l.y, _invulnT > 0f, _serpDodgedNow, Progress.HasAcidImmunity, _serpEv);
            _serpDodgedNow = false;
            foreach (var e in _serpEv) PresentSerpentEvent(e, feet, rig);
            _serpDodgeLockT -= dt; _serpLitT -= dt; _serpEdgeT -= dt;
            if (_serpLitT <= 0f) _serpLit = -1;
            for (int i = 0; i < 3; i++)
            {
                if (i == 1 && SerpentCombat.MidHeadDown) continue;
                if (_headDownT[i] > 0f) { _headDownT[i] -= dt; if (_headDownT[i] <= 0f && !SerpentCombat.HeadsHidden) rig.SetPose(i, VaelMoraSerpentRig.HeadPose.Idle, rig.RestPosition(i)); }
            }
            // revanche: borda que desaba — fora do raio = queda
            if (SerpentCombat.Rematch && l.magnitude > SerpentCombat.ArenaRadius + 0.5f && l.magnitude < CosmicSerpentFight.ArenaRadiusStart + 6f) DamageHero(Hazard(1000f), feet);
            _serpHud.Edges(_serpEdgeT > 0f && _serpEdgeSide < 0, _serpEdgeT > 0f && _serpEdgeSide > 0);
            _serpHud.Set(SerpentCombat.Hp / (float)SerpentCombat.MaxHp, SerpentCombat.WarnHead.HasValue ? (int)SerpentCombat.WarnHead.Value : _serpLit,
                SerpentRematch ? LocalizationCatalog.T("SERPENTE CÓSMICA — DEZ VEZES MAIOR", "COSMIC SERPENT — TENFOLD", Lang) : LocalizationCatalog.T("SERPENTE CÓSMICA", "COSMIC SERPENT", Lang));
            if (SerpentCombat.Defeated) ResolveSerpentCombat();
        }

        /// <summary>Golpe do herói numa cabeça no alcance: HP compartilhado; escamas ×0,4 fora da janela (cabeça do meio abaixada).</summary>
        private bool StrikeSerpentCombat(Vector3 feet, float reach, int raw)
        {
            if (SerpentCombat == null || World.SerpentRoot == null) return false;
            var rig = World.SerpentRoot.GetComponent<VaelMoraSerpentRig>();
            bool hit = false;
            for (int i = 0; i < 3; i++)
            {
                if (Vector3.Distance(rig.Heads[i].position, feet + Vector3.up) > reach + 4.5f * Mathf.Max(1f, World.SerpentRoot.localScale.x)) continue;
                SerpentCombat.Damage((SerpentSide)i, raw); hit = true;
            }
            if (hit && SerpentCombat.Defeated) ResolveSerpentCombat();
            return hit;
        }

        private void ResolveSerpentCombat()
        {
            for (int i = 0; i < 3; i++) SerpentFight.DamageHead((SerpentHead)i, 1 << 24);
            EndSerpentCombat();
            if (SerpentFight.IsResolved) OnSerpentResolved();
        }

        private void HeadDown(VaelMoraSerpentRig rig, int i, Vector3 at, float t)
        {
            rig.SetPose(i, VaelMoraSerpentRig.HeadPose.Down, new Vector3(at.x, _serpFloorY + 3.4f, at.z)); _headDownT[i] = t;
        }

        private void EdgeWarnIfOffscreen(Vector3 w, float t)
        {
            var cam = _cam != null ? _cam : Camera.main; if (cam == null) return;
            var vp = cam.WorldToViewportPoint(w);
            if (vp.z > 0f && vp.x >= 0f && vp.x <= 1f) return;
            _serpEdgeSide = (vp.z > 0f ? vp.x > 0.5f : vp.x < 0.5f) ? 1 : -1; _serpEdgeT = t;
        }

        private void PresentSerpentEvent(CosmicSerpentEvent e, Vector3 feet, VaelMoraSerpentRig rig)
        {
            var v = _treeVfx; float s = SerpentCombat.Scale > 1f ? 1.5f : 1f;
            var green = new Color(0.35f, 1.4f, 0.6f); var white = new Color(1.0f, 1.25f, 1.6f); /* gelo azulado: contraste de matiz com o mármore */ var violet = new Color(0.9f, 0.5f, 1.4f);
            var p = SWg(e.X, e.Z, 0.05f);
            switch (e.Kind)
            {
                case CosmicSerpentEventKind.HeadWarn:
                    _serpLit = (int)e.Head; _serpLitT = e.Value + 0.6f;
                    v.Spawn(SV + "serp_z1_serpent_eye_game", rig.Heads[SideToRig[(int)e.Head]].position + Vector3.up * 4f, 6f, CosmicSerpentHud.HeadTint[(int)e.Head] * 1.3f, e.Value, TreeVfx.Facing.Billboard, 1.2f);
                    if (e.Head == SerpentSide.Direita) EdgeWarnIfOffscreen(rig.Heads[2].position, e.Value + 1f);
                    break;
                case CosmicSerpentEventKind.SkillStart:
                    _serpLit = (int)e.Head; _serpLitT = 1.5f;
                    switch (e.Skill)
                    {
                        case CosmicSerpentSkill.BoteSeco:
                            rig.SetPose(2, VaelMoraSerpentRig.HeadPose.SlamWindup, feet + Vector3.up * 10f);
                            GBeam(v, SV + "serp_z1_emerald_danger_corridor", SWg(e.X * 0.2f, CosmicSerpentFight.ArenaRadiusStart, 0.05f), p, CosmicSerpentFight.StrikeHalfWidth * 2f * s, green, CosmicSerpentFight.StrikeAt, 1f);
                            break;
                        case CosmicSerpentSkill.MarteloDePedra:
                            rig.SetPose(1, VaelMoraSerpentRig.HeadPose.SlamWindup, SW(0f, 0f, 16f));
                            v.Spawn(SV + "serp_z2_glowing_silver_circular", SWg(0f, 0f, 0.05f), CosmicSerpentFight.SlamRadius * 2f * s, white, CosmicSerpentFight.SlamAt, TreeVfx.Facing.Ground, 1.1f);
                            v.Spawn(SV + "serp_z2_downward_pressure_column", SW(0f, 0f, 7f), 14f, white, CosmicSerpentFight.SlamAt, TreeVfx.Facing.Billboard, 0.8f);
                            break;
                        case CosmicSerpentSkill.GotejoCorrosivo:
                            rig.SetPose(0, VaelMoraSerpentRig.HeadPose.Spit, feet + Vector3.up * 16f);
                            break;
                        case CosmicSerpentSkill.SoproDeOzonio:
                            rig.SetPose(1, VaelMoraSerpentRig.HeadPose.Lean, SW(0f, CosmicSerpentFight.ArenaRadiusStart * 0.8f, 9f));
                            GBeam(v, SV + "serp_z4_ground_decal_breath", SWg(0f, SerpentCombat.ArenaRadius, 0.05f), SWg(e.X * 1.5f, e.Z - 6f, 0.05f), 12f * s, white, CosmicSerpentFight.BreathAt, 0.9f);
                            break;
                        case CosmicSerpentSkill.CercoTresLinguas:
                            for (int i = 0; i < 3; i += 2) rig.SetPose(i, VaelMoraSerpentRig.HeadPose.Sweep, SW(i == 0 ? -14f : 14f, 6f, 6f));
                            float R = SerpentCombat.ArenaRadius, gi = CosmicSerpentFight.PincerGapInner, go = CosmicSerpentFight.PincerGapOuter;
                            GBeam(v, SV + "serp_z5_glowing_serpent_lanes", SWg(0f, R, 0.05f), SWg(0f, -R, 0.05f), gi * 2f, green, CosmicSerpentFight.PincerAt, 1f);
                            foreach (float sg in new[] { -1f, 1f }) GBeam(v, SV + "serp_z5_glowing_serpent_lanes", SWg(sg * (go + R) * 0.5f, R, 0.05f), SWg(sg * (go + R) * 0.5f, -R, 0.05f), R - go, green, CosmicSerpentFight.PincerAt, 1f);
                            EdgeWarnIfOffscreen(rig.Heads[0].position, CosmicSerpentFight.PincerAt); EdgeWarnIfOffscreen(rig.Heads[2].position, CosmicSerpentFight.PincerAt);
                            break;
                    }
                    break;
                case CosmicSerpentEventKind.FeintRecoil:
                    rig.SetPose(2, VaelMoraSerpentRig.HeadPose.Lean, rig.RestPosition(2) + Vector3.up * 4f);
                    v.Spawn(SV + "serp_z1_energy_fangs_snapping", rig.Heads[2].position, 8f, green, e.Value + 0.2f, TreeVfx.Facing.Billboard, 1.1f);
                    break;
                case CosmicSerpentEventKind.DodgeLocked:
                    _serpDodgeLockT = e.Value; _hud.Banner(LocalizationCatalog.T("Finta! Esquiva travada", "Feint! Dodge locked", Lang), 0.8f);
                    break;
                case CosmicSerpentEventKind.StrikeLine:
                {
                    var a = SWg(e.X, e.Z, 0.05f); var b = SWg(e.X2, e.Z2, 0.05f);
                    GBeam(v, SV + (e.Skill == CosmicSerpentSkill.JuizoTresBocas ? "serp_z6_green_energy_strike" : "serp_z1_green_windline_game"), a, b, CosmicSerpentFight.StrikeHalfWidth * 2.4f * s, green, 0.6f, 1.4f);
                    HeadDown(rig, 2, b, 0.8f);
                    _audio.Play(_audio.DeepImpact, 0.9f, 1.2f);
                    break;
                }
                case CosmicSerpentEventKind.SlamImpact:
                    HeadDown(rig, 1, p, CosmicSerpentFight.MidDownSeconds);
                    v.Spawn(SV + "serp_z2_marble_slam_impact", p + Vector3.up * 2f, e.Value * 2.4f * s, white, 0.7f, TreeVfx.Facing.Billboard, 1.4f);
                    v.Spawn(SV + "serp_z2_shattered_marble_crater", p, e.Value * 2.2f * s, white, CosmicSerpentFight.MidDownSeconds, TreeVfx.Facing.Ground, 0.9f);
                    _audio.Play(_audio.DeepImpact, 1f, 0.8f);
                    break;
                case CosmicSerpentEventKind.ShardRing:
                {
                    var fx = v.Spawn(SV + "serp_z2_shockwave_ring_expanding", p, 2f * CosmicSerpentFight.SlamRadius, white, 1.8f, TreeVfx.Facing.Ground, 1.2f);
                    fx.SizeTo = 2f * (CosmicSerpentFight.SlamRadius + e.Value * 1.8f);
                    break;
                }
                case CosmicSerpentEventKind.MidHeadDown:
                    HeadDown(rig, 1, p, e.Value);
                    if (SerpentCombat.MidDownIsSpecialWindow) _hud.Banner(LocalizationCatalog.T("A cabeça do meio caiu! (×2)", "The middle head is down! (×2)", Lang), 1.6f);
                    break;
                case CosmicSerpentEventKind.MidHeadUp:
                    rig.SetPose(1, VaelMoraSerpentRig.HeadPose.Idle, rig.RestPosition(1));
                    break;
                case CosmicSerpentEventKind.PoolSpawn:
                    v.Spawn(SV + "serp_z3_venom_stream_falling", p + Vector3.up * 7f, 14f, violet, 0.8f, TreeVfx.Facing.Billboard, 1f);
                    v.Spawn(SV + "serp_z3_corrosive_venom_pool", p, CosmicSerpentFight.PoolRadius * 2.2f * s, violet, e.Value, TreeVfx.Facing.Ground, 1f);
                    v.Spawn(SV + "serp_z3_toxic_splash_crown", p + Vector3.up * 1.2f, 4f, violet, 0.6f, TreeVfx.Facing.Billboard, 0.9f);
                    _audio.Play(_audio.AcidHiss, 0.7f);
                    break;
                case CosmicSerpentEventKind.PoolEnd:
                    v.Spawn(SV + "serp_z3_dark_vapor_dissolving", p + Vector3.up * 1.5f, 5f, violet, 1f, TreeVfx.Facing.Billboard, 0.6f);
                    break;
                case CosmicSerpentEventKind.BreathStart:
                {
                    var o = SW(0f, SerpentCombat.ArenaRadius, 4f); var dir = (_serpX * e.X + _serpZ * e.Z).normalized;
                    v.SpawnBeam(SV + "serp_z4_frost_vapor_torrent", o, o + dir * CosmicSerpentFight.BreathRange, 14f * s, white, e.Value, 1.2f);
                    v.Spawn(SV + "serp_z4_ozone_cloud_bank", o + dir * 10f, 12f, white, e.Value, TreeVfx.Facing.Billboard, 0.7f);
                    break;
                }
                case CosmicSerpentEventKind.Push:
                    if (TryMove(feet, _serpX * e.X + _serpZ * e.Z, out var np)) _hero.position = np + Vector3.up * _heroFoot;
                    break;
                case CosmicSerpentEventKind.BreathEnd:
                    rig.SetPose(1, VaelMoraSerpentRig.HeadPose.Idle, rig.RestPosition(1));
                    break;
                case CosmicSerpentEventKind.PincerStrike:
                    foreach (float sg in new[] { -1f, 1f })
                    {
                        float x = sg * (e.X2 + SerpentCombat.ArenaRadius) * 0.5f;
                        GBeam(v, SV + "serp_z5_dual_energy_slash", SWg(x, SerpentCombat.ArenaRadius, 0.05f), SWg(x, -SerpentCombat.ArenaRadius, 0.05f), SerpentCombat.ArenaRadius - e.X2, green, 0.5f, 1.3f);
                        HeadDown(rig, sg < 0 ? 0 : 2, SW(x, 2f), 0.9f);
                    }
                    GBeam(v, SV + "serp_z5_serpent_pincer_attack", SWg(0f, SerpentCombat.ArenaRadius, 0.05f), SWg(0f, -SerpentCombat.ArenaRadius, 0.05f), e.X * 2f, green, 0.5f, 1.3f);
                    _audio.Play(_audio.DeepImpact, 1f, 1.1f);
                    break;
                case CosmicSerpentEventKind.HeadsHidden:
                    for (int i = 0; i < 3; i++) rig.SetPose(i, VaelMoraSerpentRig.HeadPose.Idle, rig.RestPosition(i) + Vector3.up * 30f + _serpZ * 25f);
                    _hud.Banner(LocalizationCatalog.T("JUÍZO DAS TRÊS BOCAS", "JUDGMENT OF THE THREE MOUTHS", Lang), 2.2f);
                    v.Spawn(SV + "serp_z6_spectral_serpent_rings", SW(0f, 0f, 10f), 30f, white, 1.4f, TreeVfx.Facing.Billboard, 1f);
                    break;
                case CosmicSerpentEventKind.SpecialStage:
                    _serpLit = (int)e.Head; _serpLitT = 1.2f;
                    if (e.Index == 3)
                    {
                        rig.SetPose(1, VaelMoraSerpentRig.HeadPose.SlamWindup, SW(0f, e.Z, 18f));
                        v.Spawn(SV + "serp_z6_icewhite_energy_pillar", SW(0f, e.Z, 8f), 16f, white, 1f, TreeVfx.Facing.Billboard, 1.2f);
                    }
                    if (e.Index == 1) EdgeWarnIfOffscreen(rig.Heads[2].position, 1.5f);
                    break;
                case CosmicSerpentEventKind.FloodHalf:
                {   // metade inundada: z·sinal > 0
                    float R = SerpentCombat.ArenaRadius; float zc = e.Index * R * 0.5f;
                    GBeam(v, SV + "serp_z6_iridescent_venom_flooding", SWg(-R, zc, 0.05f), SWg(R, zc, 0.05f), R, violet, e.Value, 1.1f);
                    rig.SetPose(0, VaelMoraSerpentRig.HeadPose.Spit, SW(-8f, zc, 18f));
                    break;
                }
                case CosmicSerpentEventKind.EdgeCollapsed:
                    for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4f; v.Spawn(SV + "serp_z2_dust_particles_dissolving", SW(Mathf.Cos(a) * e.Value, Mathf.Sin(a) * e.Value, 1.5f), 6f, white, 1.2f, TreeVfx.Facing.Billboard, 0.7f); }
                    _hud.Banner(LocalizationCatalog.T("A borda desaba!", "The edge collapses!", Lang), 1.2f);
                    break;
                case CosmicSerpentEventKind.HeroHit:
                    DamageHero(Hazard(SerpentCombat.HitDamage(e.Value)), SW(e.X, e.Z));
                    break;
            }
        }

        // ---------------------------------------------------------------- debug (captura/testes em editor)
        public void DebugTickSerpent(float dt) { TickCosmicSerpent(dt, DebugHeroFeet); if (_treeVfx != null) _treeVfx.Step(dt); var r = World.SerpentRoot != null ? World.SerpentRoot.GetComponent<VaelMoraSerpentRig>() : null; if (r != null) r.Step(dt); }
        public void DebugForceSerpentSkill(CosmicSerpentSkill s)
        {
            if (SerpentCombat == null || World.SerpentRoot == null) return;
            var l = SL(DebugHeroFeet); _serpEv.Clear();
            SerpentCombat.Force(s, l.x, l.y, _serpEv);
            var rig = World.SerpentRoot.GetComponent<VaelMoraSerpentRig>();
            foreach (var e in _serpEv) PresentSerpentEvent(e, DebugHeroFeet, rig);
        }
        public Vector3 DebugSerpentLocalToWorld(float x, float z, float up = 0f) => SW(x, z, up);
    }
}
