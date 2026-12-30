using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Rei Glob (GUARDIANS_DESIGN §3): o combate do Slime/Glob na câmara do abismo é dirigido por <see cref="GlobKingFight"/>
    /// (coordenadas da arena = labirinto − centro da câmara). Arena 2.5D (arte glob_ref) em <see cref="VaelMoraWorldBuilder"/>.
    /// Forma 12x: <see cref="BossVideoHook.GlobForm12x"/> com crossfade nos últimos 0,4 s; modelo continua ciano-cristal (último quadro do vídeo),
    /// só ataques e UI ganham violeta-carmesim; o corpo gigante fica ao fundo (z), a área de acerto é a da forma 1 ×1,5.
    /// </summary>
    public sealed partial class VaelMoraSceneRuntimeController
    {
        public GlobKingFight GlobCombat { get; private set; }
        private GlobKingHud _globHud; private float _globDashWarnT, _globDashWarnSide = 1f, _globSmashBarkCd;
        private int _globHalfHpBarkForm;
        public GlobKingHud DebugGlobHud => _globHud;
        private readonly List<GlobEvent> _globEv = new List<GlobEvent>();
        private bool _globVideoDone;
        private const string GV = "Textures/VFX/Glob/";
        public static readonly Color GlobCrimson = new Color(1.4f, 0.25f, 0.7f);
        public const float Glob12xBodyZ = 40f;
        /// <summary>Slots glob_* usados pelo presenter (teste garante que carregam).</summary>
        public static readonly string[] GlobVfxSlots =
        {
            "glob_z1_underwater_warning_column", "glob_z1_underwater_debris_energy", "glob_z1_underwater_explosion_coin", "glob_z1_underwater_silt_cloud", "glob_z2_spring_compression_vfx",
            "glob_z2_slime_dash_game", "glob_z2_slime_trail_game", "glob_z2_neon_green_wall", "glob_z3_vfx_suction_funnel", "glob_z3_devourer_vortex_core", "glob_z3_acid_orb_projectile",
            "glob_z3_hydrocurrent_lines_spiraling", "glob_z4_toxic_orb_rising", "glob_z4_acid_bubble_pop", "glob_z4_acid_cloud_sprite", "glob_z5_seabed_slam_impact", "glob_z5_acid_sludge_waves",
            "glob_z1_underwater_bubbles_and", "glob_z6_warning_beams_fanning", "glob_z6_blazing_golden_metalbeam", "glob_z6_game_ricochet_burst", "glob_z6_pressure_rings_expanding",
            "glob_z6_game_vfx_belly", "glob_z6_crystal_fracture_lines", "glob_warning_silhouette"
        };

        private Vector2 GlobCenterLab { get { VaelMoraAbyssLabyrinth.BossExitPoint(out float ex, out float ey); return new Vector2(ex + 26f, ey); } }
        private Vector3 GW(float x, float y, float z = 0f) { var c = GlobCenterLab; return LabToWorld(c.x + x, c.y + y, z); }
        private Vector2 GL => new Vector2(SwimX, SwimY) - GlobCenterLab;
        private Color GlobTint(Color c) => GlobCombat != null && GlobCombat.Form == 2 ? GlobCrimson : c;

        private void BeginGlobCombat()
        {
            int form1Hp = BossEncounterCatalog.GetStats(BossEncounterCatalog.IdVaelMoraGlob, BossEncounterTier.Encounter1x).MaxHp;
            GlobCombat = new GlobKingFight(form1Hp) { TransitionLength = BossVideoHook.KnownLength(BossVideoHook.GlobForm12x) };
            _globHasLastPos = false;
            _globSmashBarkCd = 4f;
            _globHalfHpBarkForm = 0;
            if (_treeVfx == null) { _treeVfx = TreeVfx.Ensure(World.Root); _treeVfx.Cam = _cam; }
            if (_globHud == null) _globHud = GlobKingHud.Create(_cam);
            HideOtherBossHuds("glob");
            _globHud.Show(true); _globVideoDone = false;
            if (_vBoss != null) { var pc = _vBoss.GetComponent<Unity.Cinemachine.CinemachinePositionComposer>(); if (pc != null) pc.CameraDistance = 44f; } // arena inteira no quadro (como a referência)
        }

        private void EndGlobCombat()
        {
            if (_globHud != null) _globHud.Show(false);
            foreach (var kv in _globProj) if (kv.Value != null && kv.Value.Alive) kv.Value.Age = kv.Value.Life;
            _globProj.Clear();
            for (int i = 0; i < _globWaves.Count; i++) if (_globWaves[i] != null && _globWaves[i].Alive) _globWaves[i].Age = _globWaves[i].Life;
            _globWaves.Clear();
            _globDashWarnT = 0f;
            _globHasLastPos = false;
            _globWasDefeated = false;
            _globHalfHpBarkForm = 0;
            _globVideoDone = false;
            ApplyGlobTitanLook(false);
            if (World != null && World.GlobTitanBackdrop != null) World.GlobTitanBackdrop.SetActive(false);
            if (GlobModel != null)
            {
                GlobModel.SetInflate(0f);
                if (!Slime.IsResolved)
                {
                    GlobModel.Revive();
                    GlobModel.SetVisible(true);
                    GlobModel.SetTint(VaelMoraBossModels.GlobArenaTint);
                    GlobModel.SetRimEnabled(true);
                }
            }
            if (_treeVfx != null && _treeVfx.UnderlayPrefix == GV) _treeVfx.UnderlayPrefix = null;
            GlobCombat = null;
        }

        // Profundidade 3D real (5,0 m centrado em z = 2,8 m): frente em z = +0,30 m (atrás do plano de jogo e dos VFX em z ≤ -0,3 m)
        // e fundo em z = +5,30 m (à frente de GlobMidZ = 6,0 m) — elimina o achatamento 4,4× em panqueca e o cisalhamento diagonal!
        public const float Glob1BodyZ = 2.8f, Glob1BodyDepth = 5.0f, GlobUnderlay1 = 0.35f, GlobUnderlay2 = 0.6f;
        private bool _globTitan;
        public bool GlobTitanLook => _globTitan;

        /// <summary>12x: titã de fundo como o último quadro do vídeo — corpo escuro/dessaturado (a névoa teal faz o fade de profundidade),
        /// cristais apagados, só o cerne mantém o brilho ciano. Ataques ganham sub-brilho escuro para ler por cima dele.</summary>
        private void ApplyGlobTitanLook(bool on)
        {
            if (_treeVfx != null && GlobCombat != null) { _treeVfx.UnderlayPrefix = GV; _treeVfx.UnderlayDarkness = on ? GlobUnderlay2 : GlobUnderlay1; _treeVfx.UnderlayBoost = on ? 1.3f : 1.1f; _treeVfx.UnderlayBillboards = true; }
            if (on == _globTitan || World.CosmicSlime == null) return;
            _globTitan = on;
            var mpb = new MaterialPropertyBlock();
            foreach (var r in World.CosmicSlime.GetComponentsInChildren<Renderer>(true))
            {
                if (!on || r.sharedMaterial == null) { r.SetPropertyBlock(null); continue; }
                string n = r.sharedMaterial.name; mpb.Clear();
                if (n.Contains("glob_core")) { mpb.SetColor("_BaseColor", new Color(0.3f, 0.6f, 0.65f)); mpb.SetColor("_EmissionColor", new Color(0.5f, 1.3f, 1.5f)); }
                else if (n.Contains("violet")) { mpb.SetColor("_BaseColor", new Color(0.12f, 0.08f, 0.2f)); mpb.SetColor("_EmissionColor", new Color(0.22f, 0.1f, 0.38f)); }
                else if (n.Contains("crystal")) { mpb.SetColor("_BaseColor", new Color(0.08f, 0.16f, 0.2f)); mpb.SetColor("_EmissionColor", new Color(0.1f, 0.35f, 0.42f)); }
                else { mpb.SetColor("_BaseColor", new Color(0.03f, 0.07f, 0.09f)); mpb.SetColor("_EmissionColor", new Color(0.015f, 0.07f, 0.09f)); }
                r.SetPropertyBlock(mpb);
            }
        }

        /// <summary>Herói ancorado atrás de um casco/plataforma (lado oposto à boca, encostado) → o Vórtice não puxa.</summary>
        public static bool GlobSheltered(float hx, float hy)
        {
            foreach (var l in VaelMoraWorldBuilder.GlobLedges)
                if (hx < l[0] && l[0] - hx < 2.5f && hy <= l[2] + 0.6f && hy >= l[2] - l[3] - 0.6f) return true;
            return false;
        }

        private void TickGlobKing(float dt)
        {
            if (GlobCombat == null) BeginGlobCombat();
            if (_globSmashBarkCd > 0f) _globSmashBarkCd -= dt;
            var l = GL;
            if (GlobCombat.Transitioning && _globVideoDone) { _globEv.Clear(); GlobCombat.Tick(GlobCombat.TransitionLength + 1f, l.x, l.y, true, false, _globEv); foreach (var e in _globEv) PresentGlobEvent(e); }
            _globEv.Clear();
            GlobCombat.Tick(dt, l.x, l.y, _swimInvulnT > 0f || _invulnT > 0f, GlobSheltered(l.x, l.y), _globEv);
            foreach (var e in _globEv) PresentGlobEvent(e);
            if (!GlobCombat.Defeated && GlobCombat.Hp > 0 && GlobCombat.Hp * 2 <= GlobCombat.MaxHp && _globHalfHpBarkForm != GlobCombat.Form)
            {
                _globHalfHpBarkForm = GlobCombat.Form;
                ShowBossCombatSubtitle(VaelMoraDialogueCatalog.Cena5GlobCombateFomeLine, 4.2f);
            }
            PlaceGlobBody(dt);
            GlobModelPlace(dt);
            // câmera: puxa para o centro da arena (referência mostra a câmara inteira)
            _sideTarget.position = Vector3.Lerp(LabToWorld(SwimX, SwimY), GW(1f, 0f), 0.7f);
            if (_inBossChamber && Mode == VmMode.Abyss)
            {
                RenderSettings.fog = true;
                RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, new Color(0.05f, 0.24f, 0.26f), 1f - Mathf.Exp(-6f * Mathf.Max(dt, 0.016f)));
            }
            _globHud.Arrows(GlobCombat.VortexActive, Mathf.Sign(GlobCombat.BossX - l.x));
            _globDashWarnT -= dt; _globHud.DashEdge(_globDashWarnT > 0f, _globDashWarnSide);
            bool f2 = GlobCombat.Form == 2;
            _globHud.Set(GlobCombat.Hp / (float)GlobCombat.MaxHp, f2, f2 ? LocalizationCatalog.T("REI GLOB — O FUNDO DO RIO", "KING GLOB — THE RIVERBED", Lang) : LocalizationCatalog.T("GLOB — O GRANDE COMEDOR", "GLOB — THE GREAT DEVOURER", Lang));
            if (GlobCombat.Defeated) { Slime.ApplyDamageToBody(1 << 24); EndGlobCombat(); if (Slime.IsResolved) OnSlimeResolved(); }
        }

        private void TrySpeakGlobSmashBark()
        {
            if (_globSmashBarkCd > 0f) return;
            _globSmashBarkCd = 11f;
            ShowBossCombatSubtitle(VaelMoraDialogueCatalog.Cena5GlobCombateEsmagarLine, 3.8f);
        }

        private void PlaceGlobBody(float dt)
        {
            if (World.CosmicSlime == null) return;
            var t = World.CosmicSlime; // filho da raiz da câmara (origem = centro da arena)
            if (GlobCombat.Form == 2)
            {   // 12x visual / 2x HP (135000): mantém Z ao fundo para leitura dos avisos, mas alinha XY exatamente à hurtbox (sem desync BossX*0.5 / 6+BossY*0.3).
                var goal = new Vector3(GlobCombat.BossX, GlobCombat.BossY, Glob12xBodyZ);
                t.localPosition = Vector3.Lerp(t.localPosition, goal, 1f - Mathf.Exp(-8f * dt));
                t.localScale = Vector3.Lerp(t.localScale, new Vector3(7f, 7f, 5f) * GlobKingFight.Form2VisualScale * 0.55f, 1f - Mathf.Exp(-4f * dt));
                ApplyGlobTitanLook(true);
            }
            else
            {
                float r = GlobCombat.BodyRadius / 4f;
                // corpo achatado em z e recuado para trás do plano de jogo: feixes/bolhas/avisos (z −0,3…−1) ficam sempre na frente, mesmo inflado
                t.localPosition = Vector3.Lerp(t.localPosition, new Vector3(GlobCombat.BossX, GlobCombat.BossY, Glob1BodyZ), 1f - Mathf.Exp(-10f * dt));
                t.localScale = Vector3.Lerp(t.localScale, new Vector3(7f * r, 7f * r, Glob1BodyDepth), 1f - Mathf.Exp(-8f * dt));
                ApplyGlobTitanLook(false);
            }
        }

        /// <summary>
        /// Segmento vertical da hurtbox na arena 2D (alinhado ao X/Y real do Glob):
        /// - Forma 1: cobre até próximo do piso em HomeY (-3) e na subida/silhueta de Esmagamento (BossY=7) para acerto corpo a corpo limpo.
        /// - Forma 2 (12x visual / 2x HP = 135000): cobre do leito (FloorY + 2) até BossY com raio generoso.
        /// </summary>
        private void GetGlobHurtboxSegment(out Vector2 segBottom, out Vector2 segTop, out float radius)
        {
            float g = GlobCombat != null ? GlobCombat.GeoScale : 1f;
            bool f2 = GlobCombat != null && GlobCombat.Form >= 2;
            float bx = GlobCombat != null ? GlobCombat.BossX : GlobKingFight.HomeX;
            float by = GlobCombat != null ? GlobCombat.BossY : GlobKingFight.HomeY;
            float coreOrBodyR = (GlobCombat != null && GlobCombat.CoreExposed ? 6.0f : 5.2f) * g;
            float inflatedR = GlobCombat != null ? GlobCombat.BodyRadius * 0.85f : 0f;
            float baseR = Mathf.Max(coreOrBodyR, inflatedR);

            float bottomY = f2
                ? Mathf.Min(by, GlobKingFight.FloorY + 2.0f)
                : Mathf.Min(by, by <= GlobKingFight.HomeY + 1.0f ? GlobKingFight.FloorY + 2.5f : by - 4.0f);
            if (!f2 && GlobCombat != null && GlobCombat.Current == GlobSkill.Esmagamento)
                bottomY = Mathf.Min(bottomY, GlobKingFight.FloorY + 4.5f);

            segBottom = new Vector2(bx, bottomY);
            segTop = new Vector2(bx, Mathf.Max(bottomY, by));
            radius = f2 ? Mathf.Max(baseR, 7.5f) : baseR;
        }

        private Vector2 ClosestGlobHurtboxPoint(Vector2 heroArenaPos, out float radius)
        {
            GetGlobHurtboxSegment(out Vector2 bot, out Vector2 top, out radius);
            return new Vector2(bot.x, Mathf.Clamp(heroArenaPos.y, bot.y, top.y));
        }

        private int ApplyGlobHit(int raw, Vector2 hitArenaPos)
        {
            if (GlobCombat == null) return 0;
            int d = GlobCombat.Damage(raw);
            if (d > 0)
            {
                GlobModel?.PlayHit();
                Vector3 hitPop = GW(hitArenaPos.x, hitArenaPos.y, -1.2f) + Vector3.up * 1.4f;
                FloatingDamageNumberSystem.Spawn(hitPop, d,
                    GlobCombat.CoreExposed ? DamagePopupKind.Cosmic : DamagePopupKind.Physical,
                    _lastHitWasCrit || GlobCombat.CoreExposed);
                if (World != null && World.CosmicSlime != null && Application.isPlaying)
                    TargetHitFlash.Flash(World.CosmicSlime, _lastHitWasCrit ? TargetHitFlash.EnemyCritColor : TargetHitFlash.EnemyHitColor, 0.10f);
                if (GlobCombat.CoreExposed && _treeVfx != null)
                    _treeVfx.Spawn(GV + "glob_z6_crystal_fracture_lines", GW(hitArenaPos.x, hitArenaPos.y, -1f), 5f, new Color(0.7f, 1.4f, 1.5f), 0.4f, TreeVfx.Facing.Billboard, 1.2f);
            }
            return d;
        }

        private bool StrikeGlob(float reach, int raw)
        {
            if (GlobCombat == null) return false;
            var l = GL;
            Vector2 closest = ClosestGlobHurtboxPoint(l, out float hr);
            if ((closest - l).magnitude > reach + hr) return false;
            ApplyGlobHit(raw, closest);
            return true;
        }

        private void PresentGlobEvent(GlobEvent e)
        {
            var v = _treeVfx; float g = GlobCombat.GeoScale; var p = GW(e.X, e.Y, -0.5f);
            var green = GlobTint(new Color(0.4f, 1.4f, 0.5f)); var cyan = GlobTint(new Color(0.5f, 1.3f, 1.4f)); var violet = GlobTint(new Color(0.9f, 0.5f, 1.4f)); var gold = GlobTint(new Color(1.4f, 1.1f, 0.4f));
            float floor = GlobKingFight.FloorY, ceil = GlobKingFight.CeilY;
            GlobModelEvent(e);
            switch (e.Kind)
            {
                case GlobEventKind.WallSlam:
                    TrySpeakGlobSmashBark();
                    v.Spawn(GV + "glob_z2_neon_green_wall", GW(GlobKingFight.MaxX - 1f, e.Y, -0.5f), 9f * g, green, 0.6f, TreeVfx.Facing.Billboard, 1.2f);
                    _audio.Play(_audio.DeepImpact, 1f, 0.7f); _hud.Banner(LocalizationCatalog.T("Chuva de Sucata e SOB!", "Rain of Scrap and SOB!", Lang), 1.2f);
                    break;
                case GlobEventKind.LaneWarn:
                    v.SpawnBeam(GV + "glob_z1_underwater_warning_column", GW(e.X, ceil, -0.3f), GW(e.X, floor, -0.3f), e.X2 * 2f, gold, e.Value, 1f);
                    break;
                case GlobEventKind.LaneDrop:
                    v.SpawnBeam(GV + "glob_z1_underwater_debris_energy", GW(e.X, ceil, -0.4f), GW(e.X, floor, -0.4f), e.X2 * 2.4f, gold, 0.6f, 1.3f);
                    v.Spawn(GV + "glob_z1_underwater_explosion_coin", GW(e.X, floor + 1f, -0.5f), 5f * g, gold, 0.6f, TreeVfx.Facing.Billboard, 1.2f);
                    v.Spawn(GV + "glob_z1_underwater_silt_cloud", GW(e.X, floor + 1f, -0.4f), 7f * g, new Color(0.6f, 0.8f, 0.75f), 1.4f, TreeVfx.Facing.Billboard, 0.6f);
                    break;
                case GlobEventKind.Compress:
                    v.Spawn(GV + "glob_z2_spring_compression_vfx", p, 9f * g, green, e.Value, TreeVfx.Facing.Billboard, 1f);
                    if (GlobCombat.Form == 2)
                    {   // titã fora do quadro: faixa inteira da investida no chão (estilo dos avisos da forma 1, escalado) + seta na borda
                        float band = GlobKingFight.CrestHeight * g;
                        // faixa: o mesmo rastro da investida da forma 1, cobrindo o caminho inteiro; postes de aviso (colunas da Chuva) a cada ~6 m
                        for (int k = 0; k < 3; k++)
                        {   // em 3 trechos: o rastro esticado num quad só concentra o brilho no meio
                            float xa = Mathf.Lerp(e.X, e.X2, k / 3f), xb = Mathf.Lerp(e.X, e.X2, (k + 1) / 3f);
                            v.SpawnBeam(GV + "glob_z2_slime_trail_game", GW(xa, floor + band * 0.5f, -0.3f), GW(xb, floor + band * 0.5f, -0.3f), band, green, e.Value, 0.9f);
                        }
                        int posts = Mathf.Max(3, Mathf.RoundToInt(Mathf.Abs(e.X - e.X2) / 6f));
                        for (int k = 0; k <= posts; k++)
                        {
                            float x = Mathf.Lerp(e.X, e.X2, k / (float)posts);
                            v.SpawnBeam(GV + "glob_z1_underwater_warning_column", GW(x, floor + band, -0.35f), GW(x, floor, -0.35f), 1.6f * g, green, e.Value, 0.7f);
                        }
                        _globDashWarnT = e.Value + 0.35f; _globDashWarnSide = e.X >= GL.x ? 1f : -1f;
                    }
                    break;
                case GlobEventKind.DashStart:
                    v.SpawnBeam(GV + "glob_z2_slime_trail_game", GW(e.X, floor + 1f, -0.2f), GW(e.X2, floor + 1f, -0.2f), GlobKingFight.CrestHeight * g, green, e.Value + 0.6f, 0.8f);
                    v.Spawn(GV + "glob_z2_slime_dash_game", p, 10f * g, green, e.Value, TreeVfx.Facing.Billboard, 1.2f).Follow = World.CosmicSlime;
                    break;
                case GlobEventKind.VortexStart:
                    v.Spawn(GV + "glob_z3_vfx_suction_funnel", p, 14f * g, violet, e.Value, TreeVfx.Facing.Billboard, 1.1f);
                    v.Spawn(GV + "glob_z3_devourer_vortex_core", p, 8f * g, violet, e.Value, TreeVfx.Facing.Billboard, 1.2f);
                    v.Spawn(GV + "glob_z3_hydrocurrent_lines_spiraling", GW(-4f, 0f, -0.3f), 34f, cyan, e.Value, TreeVfx.Facing.Billboard, 0.5f);
                    _hud.Banner(LocalizationCatalog.T("Vórtice do Comedor — ancore atrás dos cascos!", "Devourer's Vortex — anchor behind the hulls!", Lang), 1.6f);
                    break;
                case GlobEventKind.Pull:
                    _swim.VelX += e.X; _swim.VelY += e.Y;
                    break;
                case GlobEventKind.OrbSpawn:
                    TrackProjectile(e.Index, v.Spawn(GV + "glob_z3_acid_orb_projectile", p, 2.4f * e.X2, green, e.Value + 0.2f, TreeVfx.Facing.Billboard, 1.1f));
                    break;
                case GlobEventKind.BubbleSpawn:
                    TrackProjectile(e.Index, v.Spawn(GV + "glob_z4_toxic_orb_rising", p, 2.6f * e.X2, green, e.Value + 0.2f, TreeVfx.Facing.Billboard, 1f));
                    break;
                case GlobEventKind.RicochetSpawn:
                    TrackProjectile(e.Index, v.Spawn(GV + "glob_z6_game_ricochet_burst", p, 2.8f * e.X2, gold, e.Value + 0.2f, TreeVfx.Facing.Billboard, 1.1f));
                    break;
                case GlobEventKind.BubblePop:
                    if (_globProj.TryGetValue(e.Index, out var fx) && fx != null && fx.Alive) fx.Age = fx.Life; _globProj.Remove(e.Index);
                    v.Spawn(GV + "glob_z4_acid_bubble_pop", p, 3.4f * g, green, 0.45f, TreeVfx.Facing.Billboard, 1.2f);
                    break;
                case GlobEventKind.CloudSpawn:
                    v.Spawn(GV + "glob_z4_acid_cloud_sprite", p, e.X2 * 2.4f, green, e.Value, TreeVfx.Facing.Billboard, 0.8f);
                    break;
                case GlobEventKind.SilhouetteWarn:
                    v.Spawn(GV + "glob_warning_silhouette", GW(e.X, floor + 4f * g, -1f), 9f * g, GlobTint(Color.white), e.Value, TreeVfx.Facing.Billboard, 1.1f);
                    v.Spawn(GV + "glob_z1_underwater_bubbles_and", GW(e.X, floor + 1.5f, -0.8f), 8f * g, cyan, e.Value, TreeVfx.Facing.Billboard, 0.8f);
                    break;
                case GlobEventKind.CrashImpact:
                    TrySpeakGlobSmashBark();
                    v.Spawn(GV + "glob_z5_seabed_slam_impact", GW(e.X, floor + 2f, -0.6f), e.X2 * 3f, violet, 0.8f, TreeVfx.Facing.Billboard, 1.4f);
                    _audio.Play(_audio.DeepImpact, 1f, 0.6f);
                    break;
                case GlobEventKind.WaveSpawn:
                {
                    var w = v.Spawn(GV + "glob_z5_acid_sludge_waves", GW(e.X, floor + e.X2 * 0.5f, -0.4f), e.X2 * 2.2f, green, 3.5f, TreeVfx.Facing.Billboard, 1f);
                    _globWaves.Add(w);
                    break;
                }
                case GlobEventKind.Inflate:
                    v.Spawn(GV + "glob_z6_game_vfx_belly", p, e.X2 * 2.2f, cyan, e.Value + 4f, TreeVfx.Facing.Billboard, 0.9f);
                    _hud.Banner(LocalizationCatalog.T("TUDO QUE AFUNDA É MEU", "ALL THAT SINKS IS MINE", Lang), 2.2f);
                    break;
                case GlobEventKind.BeamWarn:
                case GlobEventKind.BeamFire:
                {
                    float a = e.X2 * Mathf.Deg2Rad; var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    bool fire = e.Kind == GlobEventKind.BeamFire;
                    v.SpawnBeam(GV + (fire ? "glob_z6_blazing_golden_metalbeam" : "glob_z6_warning_beams_fanning"), p, p + dir * GlobKingFight.BeamRange, e.Y2 * (fire ? 2.6f : 1.6f), fire ? gold : GlobTint(new Color(1.2f, 0.8f, 0.3f)), fire ? 0.5f : e.Value, fire ? 1.4f : 0.8f);
                    break;
                }
                case GlobEventKind.Expel:
                    _swim.VelX += e.X; _swim.VelY += e.Y;
                    v.Spawn(GV + "glob_z6_pressure_rings_expanding", GW(GlobCombat.BossX, GlobCombat.BossY, -0.5f), 26f, cyan, 0.7f, TreeVfx.Facing.Billboard, 1.2f);
                    break;
                case GlobEventKind.CoreOpen:
                    v.Spawn(GV + "glob_z6_crystal_fracture_lines", p, 8f * g, new Color(0.7f, 1.4f, 1.5f), e.Value, TreeVfx.Facing.Billboard, 1f);
                    _hud.Banner(LocalizationCatalog.T("O núcleo está exposto! (×2)", "The core is exposed! (×2)", Lang), 1.8f);
                    break;
                case GlobEventKind.FormDefeated:
                    ShowBossCombatSubtitle(VaelMoraDialogueCatalog.Cena5GlobGanancia12xLine, 6.0f);
                    _hud.Banner(LocalizationCatalog.T("O Glob afunda… e algo maior acorda.", "The Glob sinks… and something bigger wakes.", Lang), 2f);
                    break;
                case GlobEventKind.VideoStart:
                    ShowBossCombatSubtitle(VaelMoraDialogueCatalog.Cena5GlobGanancia12xLine, 6.0f);
                    PlayBossVideo(BossVideoHook.GlobForm12x, LocalizationCatalog.T("REI GLOB — O FUNDO DO RIO", "KING GLOB — THE RIVERBED", Lang), () => _globVideoDone = true, null);
                    GlobCombat.TransitionLength = _bossVideo.Length;
                    break;
                case GlobEventKind.Form2Begin:
                    _hud.Banner(LocalizationCatalog.T("REI GLOB — O FUNDO DO RIO", "KING GLOB — THE RIVERBED", Lang), 2.5f);
                    break;
                case GlobEventKind.HeroHit:
                    DamageHero(Hazard(GlobCombat.HitDamage(e.Value)), GW(GlobCombat.BossX, GlobCombat.BossY));
                    break;
            }
        }

        private readonly Dictionary<int, TreeVfx.Fx> _globProj = new Dictionary<int, TreeVfx.Fx>();
        private readonly List<TreeVfx.Fx> _globWaves = new List<TreeVfx.Fx>();
        private void TrackProjectile(int id, TreeVfx.Fx fx) { _globProj[id] = fx; }

        /// <summary>Projéteis/ondas da luta seguem o core (LateUpdate do presenter).</summary>
        private void SyncGlobProjectiles()
        {
            if (GlobCombat == null) return;
            foreach (var p in GlobCombat.Projectiles) if (_globProj.TryGetValue(p.Id, out var fx) && fx != null && fx.Alive) fx.T.position = GW(p.X, p.Y, -0.6f);
            for (int i = 0; i < _globWaves.Count && i < GlobCombat.Waves.Count; i++) if (_globWaves[_globWaves.Count - 1 - i].Alive)
                    _globWaves[_globWaves.Count - 1 - i].T.position = GW(GlobCombat.Waves[GlobCombat.Waves.Count - 1 - i].X, GlobKingFight.FloorY + 1.2f, -0.4f);
            if (GlobCombat.Waves.Count == 0) _globWaves.Clear();
        }

        // ---------------------------------------------------------------- debug (captura/testes em editor)
        public void DebugEnterGlobArena(float x, float y)
        {
            var c = GlobCenterLab; EnterAbyssAt(c.x + x, c.y + y); _inBossChamber = true; _slimeIntroDone = true; SetActiveCam(_vBoss);
            if (Slime.Phase != GuardianPhase.Combate) Slime.ApplyDamageToBody(1);
        }
        public void DebugTickGlob(float dt)
        {
            if (_bossVideo != null) _bossVideo.Step(dt);
            if (!BossVideoBlocking) { TickGlobKing(dt); SyncGlobProjectiles(); PlaceSwimmers(dt); }
            if (_treeVfx != null) _treeVfx.Step(dt);
            DebugStepBossModels(dt);
        }
        public void DebugForceGlobSkill(GlobSkill s)
        {
            if (GlobCombat == null) BeginGlobCombat();
            var l = GL; _globEv.Clear(); GlobCombat.Force(s, l.x, l.y, _globEv);
            foreach (var e in _globEv) PresentGlobEvent(e);
        }
        public Vector3 DebugGlobWorld(float x, float y, float z = 0f) => GW(x, y, z);
        public Vector3 DebugGlobArenaPos => new Vector3(GL.x, GL.y, 0f);
    }
}
