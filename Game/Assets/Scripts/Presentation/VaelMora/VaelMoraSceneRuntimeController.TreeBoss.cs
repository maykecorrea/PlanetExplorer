using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.Input;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Luta da Árvore Ancestral (GUARDIANS_DESIGN §1) na Clareira de Vidro: <see cref="AncestralTreeFight"/> + VFX do Mayke (<see cref="TreeVfx"/>)
    /// + <see cref="AncestralTreeHud"/>. Roteiro oficial: VO_Arvore_01_Abertura..VO_Arvore_07_Derrota.
    /// </summary>
    public sealed partial class VaelMoraSceneRuntimeController
    {
        public AncestralTreeFight TreeFight { get; private set; }
        /// <summary>Revanche ("Aquilo que é eterno, sempre volta"): o gatilho dos Frutos/Ganância ainda não existe neste branch.</summary>
        public bool TreeRematch;
        private TreeVfx _treeVfx;
        private AncestralTreeHud _treeHud;
        private readonly List<TreeEvent> _treeEv = new List<TreeEvent>();
        private readonly Dictionary<int, GameObject> _treeSoldierGo = new Dictionary<int, GameObject>();
        private Transform _treeArenaMin, _treeWall;
        private float _treeFloorY, _treeSunBase = -1f, _treeGolpeBarkCd;
        private Color _treeSunColor, _treeAmbient;
        private bool _treeChoiceOpen, _treeChoiceVoicePlayed;
        private Vector3 _treeBaseScale;

        private Vector3 TreeCenter => VaelMoraVisuals.W(VaelMoraLayout.GiantTreeArena, _treeFloorY);
        private Vector3 TreeW(float x, float z, float up = 0f) => TreeCenter + new Vector3(x, up, z);

        // ---------------------------------------------------------------- escolha [Curvar-se e escutar] / [Erguer a lâmina e atacar]
        private void OpenTreeChoice()
        {
            _treeChoiceOpen = true;
            _treeChoiceVoicePlayed = false;
        }

        private int _pendingTreeClickedOption = -1;

        private void HandleTreeDialogueOptionClicked(int idx)
        {
            if (!_treeChoiceOpen) return;
            _pendingTreeClickedOption = idx;
        }

        private void TickTreeChoice()
        {
            if (!_treeChoiceOpen) return;
            if (_hud != null)
            {
                _hud.OnDialogueOptionClicked -= HandleTreeDialogueOptionClicked;
                _hud.OnDialogueOptionClicked += HandleTreeDialogueOptionClicked;
            }
            var choiceLine = VaelMoraDialogueCatalog.Cena3ArvoreEscolhaLine;
            string speaker = choiceLine.SpeakerName(HeroName, Lang);
            string body = choiceLine.Text(Lang);
            var opts = new List<string>
            {
                LocalizationCatalog.T("[Curvar-se e escutar] Aceitar o pacto e purificar as raízes (Rota Pacífica)", "[Bow and listen] Accept the pact and purify the roots (Peaceful Route)", Lang),
                LocalizationCatalog.T("[Erguer a lâmina] Recusar e atacar a Árvore Ancestral (Rota de Ganância)", "[Raise blade] Refuse and attack the Ancestral Tree (Combat Route)", Lang)
            };
            _hud.ShowDialogue(speaker, choiceLine.Direction(Lang, HeroName), body, opts, -1f);
            if (!_treeChoiceVoicePlayed && Application.isPlaying)
            {
                _treeChoiceVoicePlayed = true;
                VoiceLineService.EnsureGlobal()?.PlayLine("enemy_boss", body, choiceLine.AudioId);
            }
            if (UIInputBlocker.IsModalOpen) return;
            int clicked = _pendingTreeClickedOption;
            _pendingTreeClickedOption = -1;
            if (clicked == 0 || GameInputBindings.WasPressed(GameInputAction.Skill1))
            {
                _treeChoiceOpen = false;
                if (_hud != null) _hud.OnDialogueOptionClicked -= HandleTreeDialogueOptionClicked;
                _hud.HideDialogue();
                Progress.SeenDialogueIds.Add(VaelMoraDialogueCatalog.Cena3GiganteArvore.Id);
                SaveVaelMoraProgressToSession();
                Tree.AcceptPeaceQuest();
                _hud.Toast(Ui("vaelmora.ui.tree_quest"), 4.5f);
            }
            else if (clicked == 1 || GameInputBindings.WasPressed(GameInputAction.Skill2))
            {
                _treeChoiceOpen = false;
                if (_hud != null) _hud.OnDialogueOptionClicked -= HandleTreeDialogueOptionClicked;
                _hud.HideDialogue();
                ChooseAttackTree();
            }
        }

        /// <summary>[Atacar] — também usado por testes/capturas.</summary>
        public void ChooseAttackTree()
        {
            _treeChoiceOpen = false;
            if (_hud != null) _hud.OnDialogueOptionClicked -= HandleTreeDialogueOptionClicked;
            if (Tree.IsResolved) return;
            Progress.SeenDialogueIds.Add(VaelMoraDialogueCatalog.Cena3GiganteArvore.Id);
            SaveVaelMoraProgressToSession();
            Tree.StartCombat();
            ShowBossCombatSubtitle(VaelMoraDialogueCatalog.Cena3ArvoreCombateInicioLine, 5.0f);
            // intro em vídeo antes da luta; nos últimos 0,4 s cruza para a pose viva do boss
            PlayBossVideo(BossVideoHook.TreeIntro, LocalizationCatalog.T("ÁRVORE ANCESTRAL", "ANCESTRAL TREE", Lang), () => { if (TreeFight == null) BeginTreeFight(DebugHeroFeet); }, null);
        }

        // ---------------------------------------------------------------- vídeo de boss (Árvore: intro; Glob: forma 12x)
        private BossVideoHook _bossVideo;
        public BossVideoHook BossVideo => _bossVideo;
        public bool BossVideoBlocking => _bossVideo != null && _bossVideo.Playing && !_bossVideo.CrossfadeStarted;
        private void PlayBossVideo(string file, string placeholderTitle, System.Action onCrossfade, System.Action onDone)
        {
            if (_bossVideo == null) _bossVideo = BossVideoHook.Create();
            _bossVideo.Play(file, placeholderTitle, onCrossfade, onDone);
        }

        // ---------------------------------------------------------------- debug (captura/testes em editor)
        public Vector3 DebugHeroFeet => _hero.position - Vector3.up * _heroFoot;
        public void DebugTickTreeBoss(float dt)
        {
            if (_bossVideo != null) _bossVideo.Step(dt);
            if (!BossVideoBlocking) TickTreeBoss(dt, DebugHeroFeet);
            if (_treeVfx != null) _treeVfx.Step(dt);
            DebugStepBossModels(dt);
        }
        public void DebugForceTreeSkill(TreeSkill s)
        {
            if (TreeFight == null) return;
            var l = DebugHeroFeet - TreeCenter; _treeEv.Clear();
            TreeFight.Force(s, l.x, l.z, _treeEv);
            foreach (var e in _treeEv) PresentTreeEvent(e, DebugHeroFeet);
        }

        // ---------------------------------------------------------------- luta
        private void BeginTreeFight(Vector3 feet)
        {
            _treeFloorY = feet.y;
            _treeGolpeBarkCd = 4f;
            TreeFight = new AncestralTreeFight(TreeRematch);
            if (_treeVfx == null) { _treeVfx = TreeVfx.Ensure(World.SurfaceRoot); _treeVfx.Cam = _cam; }
            if (_treeHud == null) _treeHud = AncestralTreeHud.Create(_cam);
            HideOtherBossHuds("tree");
            _treeHud.Show(true);
            BuildTreeArenaMinimum();
            if (RenderSettings.sun != null) { _treeSunColor = RenderSettings.sun.color; RenderSettings.sun.color = new Color(1f, 0.8f, 0.72f); } // crepúsculo do vídeo de intro
            _treeAmbient = RenderSettings.ambientLight; RenderSettings.ambientLight = new Color(0.42f, 0.4f, 0.5f);
            if (World.GiantTree != null)
            {
                if (_treeBaseScale == Vector3.zero) _treeBaseScale = World.GiantTree.localScale;
                World.GiantTree.localScale = _treeBaseScale * TreeFight.Scale; // revanche visivelmente maior (placeholder)
                var away = Flat(World.GiantTree.position - feet); // placeholder olha para o herói (frente do treant = −Z local)
                if (away.sqrMagnitude > 1f) World.GiantTree.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
            }
            TreeModelBegin();
        }

        private void EndTreeFight()
        {
            if (_lockedBossKind == VmBossTargetKind.AncestralTree || _lockedBossKind == VmBossTargetKind.TreeSoldier)
                ClearLockedBossTarget();
            if (_treeHud != null) _treeHud.Show(false);
            foreach (var go in _treeSoldierGo.Values) if (go != null) go.SetActive(false);
            if (_treeWall != null) _treeWall.gameObject.SetActive(false);
            if (RenderSettings.sun != null && _treeSunBase >= 0f) RenderSettings.sun.intensity = _treeSunBase;
            if (RenderSettings.sun != null && _treeSunColor.a > 0f) RenderSettings.sun.color = _treeSunColor;
            if (_treeAmbient.a > 0f) RenderSettings.ambientLight = _treeAmbient;
            if (World != null && World.GiantTree != null && _treeBaseScale != Vector3.zero)
                World.GiantTree.localScale = _treeBaseScale;
            if (TreeModel != null && !TreeModel.IsDead)
            {
                TreeModel.Rest = VaelMoraBossModels.Idle;
                TreeModel.Play(VaelMoraBossModels.Idle, 0.25f);
            }
            TreeFight = null;
        }

        private void TickTreeBoss(float dt, Vector3 feet)
        {
            TickTreeChoice();
            if (Tree.Phase != GuardianPhase.Combate || World.GiantTree == null)
            {
                if (TreeFight != null && Tree.IsResolved) EndTreeFight();
                else if (_treeHud != null && _treeHud.Visible) _treeHud.Show(false);
                return;
            }
            var local = feet - VaelMoraVisuals.W(VaelMoraLayout.GiantTreeArena, feet.y);
            if (local.magnitude > 48f)
            {
                if (_treeHud != null && _treeHud.Visible) _treeHud.Show(false);
                return;
            }
            if (TreeFight == null) BeginTreeFight(feet);
            if (_treeGolpeBarkCd > 0f) _treeGolpeBarkCd -= dt;
            HideOtherBossHuds("tree");
            if (_treeHud != null && !_treeHud.Visible) _treeHud.Show(true);
            // Acompanha o herói suavemente durante o combate (exceto quando o galho está cravado no chão)
            if (World.GiantTree != null && !TreeFight.BranchStuck)
            {
                var away = Flat(World.GiantTree.position - feet); // frente do treant = −Z local
                if (away.sqrMagnitude > 1f)
                    World.GiantTree.rotation = Quaternion.Slerp(World.GiantTree.rotation, Quaternion.LookRotation(away.normalized, Vector3.up), 1f - Mathf.Exp(-2.2f * dt));
            }
            bool elevated = feet.y > _treeFloorY + 0.9f;
            _treeEv.Clear();
            TreeFight.Tick(dt, local.x, local.z, _invulnT > 0f, elevated, Tree.Hp / (float)Tree.MaxHp, _treeEv);
            foreach (var e in _treeEv) PresentTreeEvent(e, feet);
            SyncTreeSoldiers();
            if (_treeWall != null) _treeWall.gameObject.SetActive(TreeFight.WallClosed);
            SetCanopyDark(TreeFight.CanopyDark);
            _treeHud.Set(Tree.Hp / (float)Tree.MaxHp, TreeFight.AliveSoldiers, TreeFight.SoldierDefenseActive,
                TreeRematch ? LocalizationCatalog.T("ÁRVORE ANCESTRAL — O QUE É ETERNO VOLTA", "ANCESTRAL TREE — WHAT IS ETERNAL RETURNS", Lang) : LocalizationCatalog.T("ÁRVORE ANCESTRAL", "ANCESTRAL TREE", Lang));
        }

        /// <summary>Golpe do herói: soldados no alcance e o tronco (casca / base exposta / cerne, −25% com soldados).</summary>
        private bool StrikeTreeBoss(Vector3 feet, float reach)
        {
            if (TreeFight == null) return false;
            bool hit = false;
            for (int i = 0; i < TreeFight.Soldiers.Count; i++)
            {
                var s = TreeFight.Soldiers[i];
                if (s == null || !s.Alive) continue;
                if (Vector3.Distance(Flat(feet), Flat(GetTreeSoldierWorldPos(s))) > reach + 1.25f * s.Scale) continue;
                if (ApplyHeroDamageToBoss(VmBossTargetKind.TreeSoldier, s.Id, _curPower, _atkHeavy, _atkHeavy, ElementType.Physical, isRanged: reach >= 6f, reachMeters: reach) > 0)
                    hit = true;
            }
            return hit;
        }

        private int TreeTrunkDamage(int raw) => TreeFight != null ? TreeFight.ModifyDamage(raw) : raw;

        private void PresentTreeEvent(TreeEvent e, Vector3 feet)
        {
            var v = _treeVfx; var p = TreeW(e.X, e.Z, 0.08f);
            var em = new Color(0.3f, 1.4f, 0.6f); var gold = new Color(1.4f, 1.1f, 0.4f); var glass = new Color(1.1f, 1.3f, 1.25f); var acid = new Color(0.55f, 1.4f, 0.2f);
            TreeModelEvent(e); TreeSoldierModelEvent(e);
            switch (e.Kind)
            {
                case TreeEventKind.SkillStart:
                    if (e.Skill == TreeSkill.ChamadoClareira) v.Spawn("tree_call_column", TreeW(0f, 0f, 6f), 14f, em, 1.4f, TreeVfx.Facing.Billboard, 1.4f);
                    if (e.Skill == TreeSkill.ChuvaFolhas) _audio.Play(_audio.Chime, 0.7f, 1.4f);
                    if (e.Skill == TreeSkill.AcoiteGalhos) v.Spawn("tree_lash_halo", TreeW(0f, 0f, 0.1f), 26f, gold, 1.7f, TreeVfx.Facing.Ground, 0.8f);
                    PlanetDiscover.Presentation.Audio.MysticAudioRuntimeService.PlayMonster("boss_arvore_ancestral", PlanetDiscover.Core.Audio.MysticMonsterAction.Skill, TreeW(0f, 0f, 3f), 0.92f);
                    break;
                case TreeEventKind.RootLine:
                {
                    if (_treeGolpeBarkCd <= 0f)
                    {
                        _treeGolpeBarkCd = 11f;
                        ShowBossCombatSubtitle(VaelMoraDialogueCatalog.Cena3ArvoreCombateGolpeLine, 3.8f);
                    }
                    v.SpawnBeam("tree_root_fissure", TreeW(0f, 0f, 0.1f), p, 2.2f, em, AncestralTreeFight.RootTelegraphSeconds + 1f, 1.2f);
                    v.Spawn("tree_root_veins", p, 4f, gold, AncestralTreeFight.RootTelegraphSeconds, TreeVfx.Facing.Ground, 1f);
                    break;
                }
                case TreeEventKind.RootSpike:
                    v.Spawn("tree_root_spire", TreeW(e.X, e.Z, 2f), 4.5f, glass, 0.9f, TreeVfx.Facing.Billboard, 1.6f);
                    v.Spawn("tree_root_scar", p, 4f, em, 2.5f, TreeVfx.Facing.Ground, 1f);
                    _audio.Play(_audio.DeepImpact, 0.5f, 1.2f);
                    break;
                case TreeEventKind.LeafCircle:
                    // leitura da copa alta: sombra cristalina + anel no solo 1,2 s antes
                    v.Spawn("tree_leaf_target", p, AncestralTreeFight.LeafCircleRadius * 2f, glass, e.Value, TreeVfx.Facing.Ground, 1.2f).UvFrom = 1.6f;
                    v.Spawn("tree_leaf_falling", TreeW(e.X, e.Z, 9f), 6f, glass, e.Value + 0.3f, TreeVfx.Facing.Billboard, 0.9f);
                    break;
                case TreeEventKind.LeafImpact:
                    v.Spawn("tree_leaf_impact", TreeW(e.X, e.Z, 1f), 5f, glass, 0.7f, TreeVfx.Facing.Billboard, 1.5f);
                    v.Spawn("tree_leaf_shards", p, AncestralTreeFight.LeafCircleRadius * 2f, new Color(0.9f, 1.3f, 1f), e.Value, TreeVfx.Facing.Ground, 0.9f);
                    break;
                case TreeEventKind.ShardFieldEnd:
                    v.Spawn("tree_leaf_decay", p, 4f, glass, 0.6f, TreeVfx.Facing.Ground, 0.6f);
                    break;
                case TreeEventKind.SoldierSpawn:
                    v.Spawn("tree_call_ring", p, 4f, em, 1.2f, TreeVfx.Facing.Ground, 1.3f);
                    v.Spawn("tree_call_burst", TreeW(e.X, e.Z, 1.5f), 4f, em, 0.8f, TreeVfx.Facing.Billboard, 1.4f);
                    v.Spawn("tree_call_seed", p, 2f, em, 0.8f, TreeVfx.Facing.Ground, 1f);
                    break;
                case TreeEventKind.SoldierAttack:
                    if (e.Value > 0.5f) v.SpawnBeam("tree_call_beam", TreeW(e.X, e.Z, 1.4f), feet + Vector3.up, 0.5f, glass, 0.35f, 1f);
                    else v.Spawn("tree_lash_glint", TreeW(e.X, e.Z, 1.2f), 1.6f, glass, 0.3f, TreeVfx.Facing.Billboard, 1f);
                    break;
                case TreeEventKind.SoldierDied:
                    v.Spawn("tree_root_spores", TreeW(e.X, e.Z, 1f), 3f, em, 1.2f, TreeVfx.Facing.Billboard, 0.9f);
                    break;
                case TreeEventKind.WaveStart:
                {
                    if (_treeGolpeBarkCd <= 0f)
                    {
                        _treeGolpeBarkCd = 11f;
                        ShowBossCombatSubtitle(VaelMoraDialogueCatalog.Cena3ArvoreCombateGolpeLine, 3.8f);
                    }
                    float x0 = -e.Value * AncestralTreeFight.ArenaRadius;
                    v.SpawnFlipbook(TreeVfx.TideSplashFrames, TreeW(x0, 0f, 1.5f), 6f, acid, 0.8f, TreeVfx.Facing.Billboard, 1.2f);
                    var w = v.SpawnBeam("tree_tide_wave", TreeW(x0, -AncestralTreeFight.ArenaRadius, 0.9f), TreeW(x0, AncestralTreeFight.ArenaRadius, 0.9f), 2.2f, acid, AncestralTreeFight.ArenaRadius * 2f / AncestralTreeFight.WaveSpeed, 1.3f);
                    _treeWaveFx.Add(new KeyValuePair<TreeVfx.Fx, int>(w, (int)e.Value));
                    break;
                }
                case TreeEventKind.BranchSweep:
                {
                    var dir = new Vector3(e.X, 0f, e.Z);
                    var fx = v.Spawn(e.Index == 0 ? "tree_lash_sweep" : "tree_lash_crescent", TreeW(e.X * 6f, e.Z * 6f, e.Index == 0 ? 0.8f : 3f), 13f, glass, 0.45f, TreeVfx.Facing.Billboard, 1.6f);
                    fx.Spin = e.Index == 0 ? 0f : 40f;
                    v.Spawn("tree_lash_mist", TreeW(e.X * 6f, e.Z * 6f, 1f), 10f, em, 0.8f, TreeVfx.Facing.Billboard, 0.7f);
                    _audio.Play(_audio.Impact, 0.8f, 0.7f);
                    PlanetDiscover.Presentation.Audio.MysticAudioRuntimeService.PlayMonster("boss_arvore_ancestral", PlanetDiscover.Core.Audio.MysticMonsterAction.Attack, TreeW(e.X * 6f, e.Z * 6f, 1f), 0.85f);
                    break;
                }
                case TreeEventKind.BranchStuck:
                    v.Spawn("tree_lash_decal", p, 7f, em, e.Value, TreeVfx.Facing.Ground, 1f);
                    v.Spawn("tree_lash_halo", TreeW(0f, 0f, 1.5f), 6f, gold, e.Value, TreeVfx.Facing.Billboard, 0.9f); // base exposta
                    _hud.Toast(LocalizationCatalog.T("O galho prendeu! Ataque a base do tronco.", "The branch is stuck! Strike the trunk's base.", Lang), 2.5f);
                    break;
                case TreeEventKind.SpecialStart:
                    _hud.Banner(LocalizationCatalog.T("MIL INVERNOS DE VIDRO", "A THOUSAND GLASS WINTERS", Lang), 3f);
                    v.Spawn("tree_esp_seismic", TreeW(0f, 0f, 0.1f), 12f, gold, 1.2f, TreeVfx.Facing.Ground, 1.4f);
                    PlanetDiscover.Presentation.Audio.MysticAudioRuntimeService.PlayMonster("boss_arvore_ancestral", PlanetDiscover.Core.Audio.MysticMonsterAction.Spawn, TreeW(0f, 0f, 3f), 1.0f);
                    break;
                case TreeEventKind.Pulse:
                {
                    float life = AncestralTreeFight.WallRadius / AncestralTreeFight.PulseSpeed;
                    var fx = v.Spawn("tree_esp_shock", TreeW(0f, 0f, 0.15f), 1f, Color.Lerp(em, gold, e.Index / 4f), life, TreeVfx.Facing.Ground, 1.5f);
                    fx.SizeTo = AncestralTreeFight.WallRadius * 2f;
                    _audio.Play(_audio.DeepImpact, 0.9f, 0.7f);
                    break;
                }
                case TreeEventKind.SpearWarn:
                {
                    // sombra cristalina da lança + anel de aviso no chão, 1,2 s antes (leitura da copa alta)
                    v.Spawn(TreeVfx.SpearWarnSlot, p, AncestralTreeFight.SpearRadius * 2.4f, gold, e.Value, TreeVfx.Facing.Ground, 1.1f).UvFrom = 1.5f;
                    var sh = v.Spawn(TreeVfx.SpearSlot, p, 1.1f, new Color(0.6f, 0.9f, 0.85f), e.Value, TreeVfx.Facing.Ground, 0.5f); sh.Aspect = TreeVfx.SpearAspect;
                    var fall = v.Spawn(TreeVfx.SpearSlot, TreeW(e.X, e.Z, 22f), 2.2f, glass, e.Value, TreeVfx.Facing.Billboard, 1.3f); fall.Aspect = TreeVfx.SpearAspect;
                    _treeSpearFx.Add(new KeyValuePair<TreeVfx.Fx, Vector3>(fall, TreeW(e.X, e.Z, 2f)));
                    break;
                }
                case TreeEventKind.SpearImpact:
                    v.Spawn(TreeVfx.SpearShatterSlot, TreeW(e.X, e.Z, 2.2f), 5f, glass, 0.6f, TreeVfx.Facing.Billboard, 1.6f);
                    v.Spawn("tree_esp_dust", TreeW(e.X, e.Z, 1f), 3f, glass, 0.8f, TreeVfx.Facing.Billboard, 0.8f);
                    break;
                case TreeEventKind.CoreOpen:
                    v.Spawn("tree_esp_core", TreeW(0f, 0f, 6f), 9f, gold, e.Value, TreeVfx.Facing.Billboard, 1.6f);
                    v.Spawn("tree_esp_supernova", TreeW(0f, 0f, 6f), 14f, gold, 0.9f, TreeVfx.Facing.Billboard, 1.8f);
                    _hud.Banner(LocalizationCatalog.T("O cerne está aberto!", "The heartwood is open!", Lang), 2.5f);
                    break;
                case TreeEventKind.HeroHit:
                    DamageHero(Hazard(e.Value), TreeW(e.X, e.Z, 1f));
                    break;
            }
        }

        private readonly List<KeyValuePair<TreeVfx.Fx, int>> _treeWaveFx = new List<KeyValuePair<TreeVfx.Fx, int>>();

        private readonly List<KeyValuePair<TreeVfx.Fx, Vector3>> _treeSpearFx = new List<KeyValuePair<TreeVfx.Fx, Vector3>>();

        private void LateUpdateTreeWaves()
        {
            if (TreeFight == null) return;
            for (int i = _treeSpearFx.Count - 1; i >= 0; i--)
            {
                var fx = _treeSpearFx[i].Key; if (fx == null || !fx.Alive) { _treeSpearFx.RemoveAt(i); continue; }
                float k = Mathf.Clamp01(fx.Age / Mathf.Max(1e-3f, fx.Life)); var end = _treeSpearFx[i].Value;
                fx.T.position = Vector3.Lerp(end + Vector3.up * 20f, end, k * k);
            }
            for (int i = _treeWaveFx.Count - 1; i >= 0; i--)
            {
                var fx = _treeWaveFx[i].Key; if (fx == null || !fx.Alive) { _treeWaveFx.RemoveAt(i); continue; }
                foreach (var w in TreeFight.Waves)
                    if (w.Dir == _treeWaveFx[i].Value) { fx.A = TreeW(w.Front, -AncestralTreeFight.ArenaRadius, 0.9f); fx.B = TreeW(w.Front, AncestralTreeFight.ArenaRadius, 0.9f); }
            }
        }

        private void SyncTreeSoldiers()
        {
            LateUpdateTreeWaves();
            foreach (var s in TreeFight.Soldiers)
            {
                if ((!_treeSoldierGo.TryGetValue(s.Id, out var go) || go == null) && (go = CreateTreeSoldierModel(s)) != null) _treeSoldierGo[s.Id] = go;
                if (go != null && go.GetComponentInChildren<VaelMoraBossModel>(true) != null)
                {   // modelo real: pés no chão, frente +Z para o herói
                    var feetPos = TreeW(s.X, s.Z, 0f);
                    if (!TreeSoldierModelTick(s, go, feetPos, Time.deltaTime > 0f ? Time.deltaTime : 1f / 30f)) continue;
                    go.transform.position = feetPos;
                    var toHero = Flat(_hero.position - feetPos);
                    if (toHero.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.LookRotation(toHero);
                    continue;
                }
                if (go == null)
                {
                    // placeholder: soldado de madeira-vidro (modelo do Mayke pendente)
                    go = VaelMoraVisuals.Prim(PrimitiveType.Capsule, (s.Archer ? "PH_SoldadoArqueiro_" : "PH_SoldadoLanceiro_") + s.Id, World.SurfaceRoot, Vector3.zero, new Vector3(0.9f, 1.1f, 0.9f) * s.Scale,
                        VaelMoraVisuals.Lit(s.Archer ? "ph_soldier_archer" : "ph_soldier_lancer", s.Archer ? new Color(0.45f, 0.8f, 0.75f) : new Color(0.35f, 0.55f, 0.3f), 0.6f, 0f, new Color(0.1f, 0.5f, 0.25f)), false);
                    if (s.Shielded) VaelMoraVisuals.Prim(PrimitiveType.Cube, "PH_EscudoDeVidro", go.transform, new Vector3(0f, 0f, 0.6f), new Vector3(1.2f, 1.2f, 0.12f), VaelMoraVisuals.Fresnel("ph_glass_shield", new Color(0.7f, 1f, 0.95f), 0.5f), false);
                    _treeSoldierGo[s.Id] = go;
                }
                go.SetActive(s.Alive);
                if (!s.Alive) continue;
                var pos = TreeW(s.X, s.Z, 1.1f * s.Scale);
                var to = Flat(_hero.position - pos);
                go.transform.position = pos;
                if (to.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.LookRotation(to);
            }
        }

        private void SetCanopyDark(bool dark)
        {
            var sun = RenderSettings.sun;
            if (sun == null) return;
            if (_treeSunBase < 0f) _treeSunBase = sun.intensity;
            sun.intensity = Mathf.MoveTowards(sun.intensity, dark ? _treeSunBase * 0.4f : _treeSunBase, Time.deltaTime * 1.5f + (dark ? 0f : 0.001f));
        }

        /// <summary>Arena da Árvore Ancestral: 3 platôs de raiz/rocha PBR (MeshCollider plano andável), 2 canais de água verde realista e muralha de raízes do Especial.</summary>
        private void BuildTreeArenaMinimum()
        {
            if (_treeArenaMin != null) return;
            _treeArenaMin = new GameObject("TreeFight_ArenaMin").transform; _treeArenaMin.SetParent(World.SurfaceRoot, false);
            var bark = VaelMoraVisuals.LitPbr("tree_root_plateau_pbr", "Textures/PBR/ground_rock", new Color(0.42f, 0.34f, 0.25f), new Vector2(2f, 2f), 0.24f, 0.04f, 1.15f);
            var mossCap = VaelMoraVisuals.LitPbr("tree_root_cap_pbr", "Textures/VaelMoraMap/T_Map_Layer_moss", new Color(0.42f, 0.56f, 0.36f), new Vector2(2f, 2f), 0.22f, 0f, 1.0f);
            foreach (float ang in new[] { 60f, 180f, 300f })
            {
                var dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                var c = TreeCenter + dir * 11.5f;
                var plat = VaelMoraVisuals.Prim(PrimitiveType.Cylinder, "PH_RootPlateau_" + (int)ang, _treeArenaMin, c + Vector3.up * 0.6f, new Vector3(5f, 0.6f, 5f), bark, true);
                // Troca CapsuleCollider achatado (que virava esfera gigante bloqueando a subida) por MeshCollider real plano
                var cap = plat.GetComponent<CapsuleCollider>();
                if (cap != null) Object.DestroyImmediate(cap);
                plat.AddComponent<MeshCollider>().sharedMesh = plat.GetComponent<MeshFilter>().sharedMesh;
                VaelMoraVisuals.Prim(PrimitiveType.Cylinder, "PH_RootPlateauCap_" + (int)ang, _treeArenaMin, c + Vector3.up * 1.19f, new Vector3(4.85f, 0.03f, 4.85f), mossCap, false);
                var rampMid = TreeCenter + dir * 7.6f + Vector3.up * 0.55f;
                VaelMoraVisuals.Prim(PrimitiveType.Cube, "PH_RootRamp_" + (int)ang, _treeArenaMin, rampMid, new Vector3(2.2f, 0.25f, 4.3f), bark, true, Quaternion.LookRotation(dir) * Quaternion.Euler(-16f, 0f, 0f));
            }
            var waterMat = VaelMoraVisuals.Acid();
            var channelMesh = RealisticWaterSurfaceLibrary.CreateSubdividedWaterMesh("TreeArena_AcidChannelMesh", 1.8f, 30f, 4, 24);
            foreach (float sx in new[] { -1f, 1f })
            {
                var ch = new GameObject(sx < 0 ? "PH_RiverChannel_W" : "PH_RiverChannel_E");
                ch.transform.SetParent(_treeArenaMin, false);
                ch.transform.position = TreeW(sx * (AncestralTreeFight.ArenaRadius - 0.8f), 0f, 0.04f);
                ch.layer = 4;
                ch.AddComponent<MeshFilter>().sharedMesh = channelMesh;
                var mr = ch.AddComponent<MeshRenderer>();
                mr.sharedMaterial = waterMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            _treeWall = new GameObject("PH_RootWall").transform; _treeWall.SetParent(_treeArenaMin, false);
            var wallMat = VaelMoraVisuals.LitPbr("tree_root_wall_pbr", "Textures/PBR/mat_basalt_ore", new Color(0.26f, 0.22f, 0.17f), new Vector2(1.5f, 2f), 0.25f, 0.08f, 1.2f, new Color(0.04f, 0.20f, 0.08f));
            for (int i = 0; i < 24; i++)
            {
                var d = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward;
                VaelMoraVisuals.Prim(PrimitiveType.Cube, "PH_RootWall_" + i, _treeWall, TreeCenter + d * AncestralTreeFight.WallRadius + Vector3.up * 2f, new Vector3(4.6f, 4f, 0.9f), wallMat, true, Quaternion.LookRotation(d));
            }
            _treeWall.gameObject.SetActive(false);
        }
    }
}
