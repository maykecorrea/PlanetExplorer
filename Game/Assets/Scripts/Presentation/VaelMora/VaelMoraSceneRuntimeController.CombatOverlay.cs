using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Camada visual e de HUD de combate global de Vael-Mora — 100% idêntica ao padrão da Fase 1 (Khar-Dûn):
    /// - Overlay de barras de HP compactas (74×9 px) + nameplate formatado (LevelGapRewardPolicy) sobre inimigos
    ///   (em hover, travados ou atingidos recentemente), eliminando TextMesh branco solto;
    /// - Cursor contextual de espada/mão/movimento (GameCursorTheme + CelestialManaCursorOverlay);
    /// - Anéis de hover (vermelho), alvo travado (laranja) e clique no chão (ciano) conformados ao terreno (VfxGroundAlign);
    /// - Telegraphs no chão para habilidades (anel, cone, feixe/linha);
    /// - Prompt [F] flutuante sobre o objeto interagível no mundo (WorldInteractPromptView);
    /// - Barra lateral da party (HudPartyFrame) + Controle da IA dos Parceiros ([Y], PartnerAiControlPanel).
    /// </summary>
    public sealed partial class VaelMoraSceneRuntimeController
    {
        private sealed class VmDebuffBadgeSlot
        {
            public GameObject Root;
            public Image Bg;
            public Outline Border;
            public RawImage Icon;
            public Text Timer;
        }

        private sealed class VmOverheadBarSlot
        {
            public PlanetDiscover.Presentation.UI.StyledEnemyOverheadBar Styled;
            public GameObject Root;
            public Outline Border;
            public Image Fill;
            public Text Name;
            public GameObject DebuffRow;
            public readonly List<VmDebuffBadgeSlot> Debuffs = new List<VmDebuffBadgeSlot>(EnemyCombatBarRules.MaxOverheadDebuffSlots);
        }

        private struct VmOverheadCandidate
        {
            public object Owner;
            public string Name;
            public int Level;
            public bool GrayLevel;
            public float Hp01;
            public EnemyBarRank Rank;
            public bool InCombat;
            public bool Hovered;
            public List<ActiveStatusEffect> Statuses;
        }

        private Canvas _vmCombatOverlayCanvas;
        private readonly List<VmOverheadBarSlot> _vmBarPool = new List<VmOverheadBarSlot>();
        private readonly List<VmOverheadCandidate> _vmCandidatesScratch = new List<VmOverheadCandidate>(16);
        private readonly List<EnemyOverheadLayoutItem> _vmLayoutScratch = new List<EnemyOverheadLayoutItem>(16);
        private readonly List<ActiveStatusEffect> _vmUiStatusScratch = new List<ActiveStatusEffect>(EnemyCombatBarRules.MaxOverheadDebuffSlots);
        private LineRenderer _vmHoverRing;
        private LineRenderer _vmTargetRing;
        private LineRenderer _vmClickMarker;
        private float _vmClickMarkerTimer;
        private Vector3 _vmClickMarkerPos;
        private static Material _vmLineMat;
        private static Sprite _vmWhiteSprite;

        private readonly Stack<LineRenderer> _vmLinePool = new Stack<LineRenderer>();
        private sealed class VmTelegraph { public LineRenderer Lr; public float Left; }
        private readonly List<VmTelegraph> _vmTelegraphs = new List<VmTelegraph>();

        private SurfaceMob _hoveredMob;
        private bool _hoverInteractable;

        private readonly WorldInteractPromptView _vmWorldPrompt = new WorldInteractPromptView();
        private HudPartyFrame _vmPartyFrame;
        private PartnerAiControlPanel _vmAiPanel;
        private float _vmPartyHudRefreshTimer;

        public HudPartyFrame VaelMoraPartyFrame => _vmPartyFrame;
        public PartnerAiControlPanel VaelMoraAiPanel => _vmAiPanel;
        public bool IsSurfaceCombatOverlayActive => _vmCombatOverlayCanvas != null;
        public SurfaceMob HoveredMobThisFrame => _hoveredMob;

        private PartnerAiSettings ActivePartnerAiSettings
        {
            get
            {
                if (Session?.Chapter01Trilogy == null) return null;
                Session.Chapter01Trilogy.EnsurePartyData();
                return Session.Chapter01Trilogy.PartnerAi;
            }
        }

        private void EnsureSurfaceCombatOverlay()
        {
            if (_vmCombatOverlayCanvas == null)
            {
                var go = new GameObject("VaelMora_WorldCombatOverlay");
                go.transform.SetParent(transform, false);
                _vmCombatOverlayCanvas = go.AddComponent<Canvas>();
                _vmCombatOverlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _vmCombatOverlayCanvas.sortingOrder = 45;
                go.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

                _vmHoverRing = MakeVmRing("VmHoverRing", new Color(1f, 0.25f, 0.2f, 0.9f));
                _vmTargetRing = MakeVmRing("VmTargetRing", new Color(1f, 0.62f, 0.15f, 0.95f));
                _vmClickMarker = MakeVmRing("VmClickMarker", new Color(0.35f, 0.9f, 1f, 0.95f));
            }

            if (Application.isPlaying)
            {
                SkillWorldVfx.PrewarmCombatPools();
                GameCursorTheme.SetSoftwareCursorDesired(true);
                CelestialManaCursorOverlay.Ensure();
            }

            // Oculta labels TextMesh legados dos mobs já spawnados na superfície
            for (int i = 0; i < SurfaceMobs.Count; i++)
            {
                var m = SurfaceMobs[i];
                if (m?.Label != null)
                {
                    m.Label.text = "";
                    m.Label.gameObject.SetActive(false);
                }
            }
        }

        private void EnsureVaelMoraPartyUiAndPrompt(Transform unifiedHudRoot, Font font)
        {
            if (unifiedHudRoot == null) return;

            // Prompt [F] flutuante oficial (mesmo componente da Fase 1 / Nave-Mãe)
            _vmWorldPrompt.Ensure(unifiedHudRoot, font, () =>
            {
                if (IsVaelMoraMenuOpen) return;
                if (Mode == VmMode.Abyss)
                {
                    TryTriggerAbyssFocusedInteract();
                    return;
                }
                if (Mode != VmMode.Surface && Mode != VmMode.Arena) return;
                if (_focusLootDrop != null)
                    TryCollectFocusedVaelMoraLoot();
                else if (_focus != null)
                    HandleInteract(_focus);
                else if (_nearestShrine != null)
                    _habitatDirector?.TryReadShrine(_nearestShrine, out _);
            });
            if (_hud != null)
                _hud.SuppressLegacyPrompt = true;

            // Barra lateral da party (Valerius + Aurelia) logo abaixo do cartão do herói
            if (_vmPartyFrame == null)
            {
                _vmPartyFrame = HudPartyFrame.Build(unifiedHudRoot);
                _vmPartyFrame.Clicked += ToggleVaelMoraPartnerAiPanel;
            }

            // Painel oficial "Controle da IA dos Parceiros" ([Y] ou clique no cartão da party)
            if (_vmAiPanel == null)
            {
                _vmAiPanel = gameObject.GetComponent<PartnerAiControlPanel>() ?? gameObject.AddComponent<PartnerAiControlPanel>();
                _vmAiPanel.Build(transform);
                _vmAiPanel.SettingsChanged += _ => RefreshVaelMoraPartyHud(force: true);
            }

            RefreshVaelMoraPartyHud(force: true);
        }

        private void EnsureVaelMoraPartySquad()
        {
            if (Session == null) return;
            Session.Chapter01Trilogy?.EnsurePartyData();

            // Valerius Korr já acompanha o herói desde Khar-Dûn / Nave-Mãe
            var val = Session.EnsureValeriusKorrInPlayerSquad();
            if (val != null)
            {
                int targetLv = _heroUnit != null ? Mathf.Max(1, _heroUnit.Level) : 1;
                if (val.Level < targetLv) val.Level = targetLv;
                KharDunWorldCombatController.ApplyCurveTo(val);
                if (val.CurrentHp <= 0) val.CurrentHp = val.MaxHp;
                if (val.CurrentMp <= 0) val.CurrentMp = val.MaxMp;
            }

            if (IsAureliaRecruited)
                EnsureAureliaInPlayerSquad();
        }

        private CombatUnitState EnsureAureliaInPlayerSquad()
        {
            if (Session == null || Session.PlayerSquad == null) return null;
            if (Session.MainStory != null && Session.MainStory.RecruitedLegendaryIds != null
                && !Session.MainStory.RecruitedLegendaryIds.Contains("paladina_solar"))
                Session.MainStory.RecruitedLegendaryIds.Add("paladina_solar");

            CombatUnitState existing = FindSquadUnitByTag("aurelia", "paladina_solar")
                                       ?? FindReserveUnitByTag("aurelia", "paladina_solar");
            if (existing != null)
            {
                if (string.IsNullOrWhiteSpace(existing.BaseLineageId))
                    existing.BaseLineageId = "paladina_solar";
                Session.EnsureAureliaUniqueSolarLance(existing);
                KharDunWorldCombatController.ApplyCurveTo(existing);
                if (existing.CurrentHp <= 0) existing.CurrentHp = existing.MaxHp;
                return existing;
            }

            if (Session.Party != null && !Session.Party.Contains("party_aurelia"))
                Session.Party.TryAddMember("party_aurelia", out _);

            int lv = _heroUnit != null ? Mathf.Max(1, _heroUnit.Level) : 1;
            var aurelia = new CombatUnitState
            {
                UnitId = "party_aurelia",
                Name = "Aurelia Solis",
                IsPlayerTeam = true,
                Level = lv,
                ActiveJob = JobType.StarPaladin,
                SecondaryJob = JobType.BioMage,
                ArcanaClassId = "paladina_solar",
                BaseLineageId = "paladina_solar",
                BaseMaxHp = 130,
                CurrentHp = 130,
                BaseMaxMp = 64,
                CurrentMp = 64,
                BaseAtk = 24,
                BaseMag = 24,
                BaseDef = 16,
                BaseSpeed = 14,
                UnlockedSkillIds = new List<string> { "skill_basic_strike", "skill_leg_supernova_sagrada" }
            };
            Session.EnsureAureliaUniqueSolarLance(aurelia);
            KharDunWorldCombatController.ApplyCurveTo(aurelia);
            aurelia.CurrentHp = aurelia.MaxHp;
            aurelia.CurrentMp = aurelia.MaxMp;

            if (Session.PlayerSquad.Count < GameSession.MaxActivePartySize)
                Session.PlayerSquad.Add(aurelia);
            else if (Session.ReserveSquad != null)
                Session.ReserveSquad.Add(aurelia);

            RefreshVaelMoraPartyHud(force: true);
            return aurelia;
        }

        private CombatUnitState FindSquadUnitByTag(string tokenA, string tokenB)
            => FindUnitInListByTag(Session?.PlayerSquad, tokenA, tokenB);

        private CombatUnitState FindReserveUnitByTag(string tokenA, string tokenB)
            => FindUnitInListByTag(Session?.ReserveSquad, tokenA, tokenB);

        private static CombatUnitState FindUnitInListByTag(List<CombatUnitState> list, string tokenA, string tokenB)
        {
            if (list == null) return null;
            for (int i = 0; i < list.Count; i++)
            {
                var u = list[i];
                if (u == null) continue;
                string hay = ((u.UnitId ?? "") + " " + (u.ArcanaClassId ?? "") + " " + (u.BaseLineageId ?? "") + " " + (u.Name ?? "")).ToLowerInvariant();
                if ((!string.IsNullOrEmpty(tokenA) && hay.Contains(tokenA))
                    || (!string.IsNullOrEmpty(tokenB) && hay.Contains(tokenB)))
                    return u;
            }
            return null;
        }

        private CombatUnitState ValeriusUnit => FindSquadUnitByTag("valerius", "grao_arquiteto");
        private CombatUnitState AureliaUnit => IsAureliaRecruited ? FindSquadUnitByTag("aurelia", "paladina_solar") : null;

        public void ToggleVaelMoraPartnerAiPanel()
        {
            if (_vmAiPanel == null) return;
            if (_vmAiPanel.IsOpen)
            {
                _vmAiPanel.Close();
                return;
            }
            var settings = ActivePartnerAiSettings ?? new PartnerAiSettings();
            var members = BuildVaelMoraPartyMemberViews(includeLeader: true);
            if (members.Count <= 1)
            {
                _hud?.Toast(LocalizationCatalog.T("Nenhum parceiro no grupo ainda.", "No partner in the party yet.", Lang), 2f);
                return;
            }
            GetComponent<GameplayUiRuntime>()?.CloseAllExclusivePanels();
            _vmAiPanel.Open(settings, members);
        }

        private List<PartyMemberView> BuildVaelMoraPartyMemberViews(bool includeLeader)
        {
            var list = new List<PartyMemberView>(4);
            var squad = Session?.PlayerSquad;
            if (squad == null || squad.Count == 0) return list;

            bool female = Session?.Journey != null && Session.Journey.HeroIsFemale;
            string heroPortraitId = Session != null
                ? Session.HeroPortraitId
                : CharacterPortraitCatalog.SanitizePortraitId(null, female);

            int start = includeLeader ? 0 : 1;
            for (int i = start; i < squad.Count; i++)
            {
                var u = squad[i];
                if (u == null) continue;
                bool isLeader = i == 0;
                bool isProtag = PartyLeaderSwitchRules.IsProtagonistUnit(u);
                string portraitKey = PlanetDiscover.Presentation.UI.PartyPortraitResolver.ResolveKey(u, heroPortraitId, female, Session?.Avatar, i);
                string name = isProtag ? HeroName : (!string.IsNullOrWhiteSpace(u.Name) ? u.Name.Trim() : PartyCompanionIds.ValeriusDisplayName);
                string role = isProtag
                    ? ClassSkillBarAndCooldownSystem.ProtagonistClassDisplayNameFor(female)
                    : (!string.IsNullOrWhiteSpace(u.ArcanaClassId) ? PartyCompanionLore.Title(u.ArcanaClassId) : u.ActiveJob.ToString());
                if (isLeader) role = LocalizationCatalog.T("Líder", "Leader", Lang) + " · " + role;

                Texture portraitTex = CharacterPortraitView.LoadForDialogueSpeaker(portraitKey, name, fallbackToHero: false);
                string roleIcon = PartyLeaderSwitchRules.ResolveRoleIconForUnit(u);
                if (string.Equals(u.ArcanaClassId, "paladina_solar", StringComparison.OrdinalIgnoreCase))
                    roleIcon = "healer";

                list.Add(new PartyMemberView
                {
                    MemberId = !string.IsNullOrWhiteSpace(u.UnitId) ? u.UnitId : ("member_" + i),
                    Name = name,
                    Role = role,
                    Hp = Mathf.Max(0, u.CurrentHp),
                    MaxHp = Mathf.Max(1, u.MaxHp),
                    Mp = Mathf.Max(0, u.CurrentMp),
                    MaxMp = Mathf.Max(1, u.MaxMp),
                    IsLeader = isLeader,
                    IsDowned = u.IsDowned || u.CurrentHp <= 0,
                    Portrait = portraitTex,
                    PortraitKey = portraitKey,
                    RoleIcon = roleIcon,
                    Hunger01 = isLeader ? u.Hunger01 : 1f,
                    Thirst01 = isLeader ? u.Thirst01 : 1f,
                    HasSurvivalData = isLeader,
                    DiedFromSurvival = isLeader && u.DiedFromStarvationOrDehydration,
                    Level = u != null ? u.Level : 0,
                    Buffs = PlanetDiscover.Presentation.Party.HudPartyFrame.CollectBuffs(u)
                });
            }
            return list;
        }

        private void RefreshVaelMoraPartyHud(bool force = false)
        {
            if (_vmPartyFrame == null) return;
            if (!force)
            {
                _vmPartyHudRefreshTimer -= Time.unscaledDeltaTime;
                if (_vmPartyHudRefreshTimer > 0f) return;
            }
            _vmPartyHudRefreshTimer = 0.12f;

            var settings = ActivePartnerAiSettings ?? new PartnerAiSettings();
            var companions = BuildVaelMoraPartyMemberViews(includeLeader: false);
            bool show = companions.Count > 0 && Mode != VmMode.Dialogue && Mode != VmMode.Tribunal && !BossVideoBlocking;
            _vmPartyFrame.SetVisible(show);
            if (show)
                _vmPartyFrame.Refresh(companions, settings.Mode);

            if (_vmAiPanel != null && _vmAiPanel.IsOpen)
                _vmAiPanel.RefreshMembers(BuildVaelMoraPartyMemberViews(includeLeader: true));
        }

        private Action<WorldLootDrop3D> _vmOnPickLootDrop;

        private void CollectVaelMoraLootDrop(WorldLootDrop3D drop)
        {
            if (drop == null || Session == null || IsVaelMoraMenuOpen) return;
            if (Mode != VmMode.Surface && Mode != VmMode.Arena) return;
            var lootMgr = WorldLootDropManager.FindForScene(gameObject.scene);
            if (lootMgr == null) return;

            lootMgr.TryCollect(
                drop,
                Session,
                _hero,
                msg => _hud?.Toast(msg, 2.8f));
            if (_focusLootDrop == drop)
                _focusLootDrop = null;
            if (_hero != null)
                UpdateInteractFocus(_hero.position - Vector3.up * _heroFoot);
        }

        private void UpdateWorldInteractPrompt(float dt)
        {
            if (_vmWorldPrompt == null) return;
            bool isAbyss = Mode == VmMode.Abyss && !IsVaelMoraMenuOpen;
            bool canShow = (Mode == VmMode.Surface || isAbyss) && !IsVaelMoraMenuOpen;
            string promptText = null;
            Vector3 worldPos = Vector3.zero;
            Color? promptAccent = null;
            if (isAbyss && !string.IsNullOrEmpty(_abyssPromptText))
            {
                promptText = _abyssPromptText;
                worldPos = _abyssPromptWorldPos;
                promptAccent = new Color(0.28f, 0.96f, 0.84f, 1f);
            }
            else if (!isAbyss && canShow && _focusLootDrop != null && _focusLootDrop.CanCollect)
            {
                var lootMgr = WorldLootDropManager.FindForScene(gameObject.scene);
                if (lootMgr != null)
                {
                    Vector3 feet = _hero != null ? _hero.position - Vector3.up * _heroFoot : Vector3.zero;
                    if (_vmOnPickLootDrop == null)
                        _vmOnPickLootDrop = CollectVaelMoraLootDrop;
                    lootMgr.ConfigureLateralLootPrompt(
                        _vmWorldPrompt,
                        _focusLootDrop,
                        feet,
                        WorldLootDropRules.DefaultInteractRadiusMeters,
                        Lang,
                        _vmOnPickLootDrop);
                    return;
                }
                promptAccent = _focusLootDrop.PromptAccentColor;
                promptText = WorldInteractPromptView.CurrentInteractText(_focusLootDrop.BuildPromptText(Lang), socketIsName: false);
                worldPos = _focusLootDrop.GetPromptAnchorWorldPosition();
            }
            else if (!isAbyss && canShow && _focus != null)
            {
                promptText = PromptFor(_focus);
                worldPos = _focus.transform.position + Vector3.up * WorldInteractPromptView.WorldHeightOffset;
            }
            else if (!isAbyss && canShow && _nearestShrine != null)
            {
                promptAccent = new Color(0.42f, 0.88f, 1.00f, 1f);
                promptText = WorldInteractPromptView.CurrentInteractText(_nearestShrine.GetTitle(Lang == GameLanguage.EN), socketIsName: false);
                worldPos = _nearestShrine.transform.position + Vector3.up * (WorldInteractPromptView.WorldHeightOffset + 0.8f);
            }
            bool show = canShow && !string.IsNullOrEmpty(promptText);
            _vmWorldPrompt.SetDockMode(WorldPromptDockMode.WorldProjected);
            _vmWorldPrompt.SetAccentOverride(promptAccent);
            _vmWorldPrompt.Tick(_cam != null ? _cam : Camera.main, worldPos, promptText, show, dt);
        }

        // ================================================================ Hover por elipse projetada + Cursor + Anéis + Barras HP
        private void UpdateSurfaceHoverAndCursor()
        {
            _hoveredMob = null;
            _hoveredBossKind = VmBossTargetKind.None;
            _hoveredBossIndex = -1;
            _hoverInteractable = false;

            var mouse = Mouse.current;
            Camera cam = _cam != null ? _cam : Camera.main;
            if (mouse == null || cam == null || (Mode != VmMode.Surface && Mode != VmMode.Arena))
            {
                GameCursorTheme.SetHoverKind(CursorHoverKind.Default);
                return;
            }

            if (UIInputBlocker.IsWorldPointerBlocked || IsVaelMoraMenuOpen)
            {
                GameCursorTheme.SetHoverKind(CursorHoverKind.Default);
                return;
            }

            Vector2 mp = mouse.position.ReadValue();
            float best = float.MaxValue;
            for (int i = 0; i < SurfaceMobs.Count; i++)
            {
                var m = SurfaceMobs[i];
                if (m == null || !m.Alive || m.T == null || !m.T.gameObject.activeInHierarchy) continue;
                float h = MobHeight(m.Kind);
                Vector3 basePos = m.T.position;
                Vector3 mid = basePos + Vector3.up * (h * 0.5f);
                Vector3 s = cam.WorldToScreenPoint(mid);
                if (s.z <= 0f || s.z > 85f) continue;

                float radius = Mathf.Max(0.75f, m.Body * 1.15f);
                Vector3 sEdge = cam.WorldToScreenPoint(mid + cam.transform.right * radius);
                Vector3 sTop = cam.WorldToScreenPoint(basePos + Vector3.up * h);
                float rx = Mathf.Max(28f, Mathf.Abs(sEdge.x - s.x));
                float ry = Mathf.Max(36f, Mathf.Abs(sTop.y - s.y) * 1.1f);
                float nx = (mp.x - s.x) / rx;
                float ny = (mp.y - s.y) / ry;
                float d = nx * nx + ny * ny;
                if (d <= 1f && d < best)
                {
                    best = d;
                    _hoveredMob = m;
                }
            }

            if (_hoveredMob == null && FindBossUnderScreenPoint(mp, cam, out var bKind, out int bIdx))
            {
                _hoveredBossKind = bKind;
                _hoveredBossIndex = bIdx;
            }

            if (_hoveredMob == null && _hoveredBossKind == VmBossTargetKind.None)
                _hoverInteractable = IsPointerOverVaelMoraInteractable(mp, cam);

            if (!GameCursorTheme.IsUiPointerRequired && !UIInputBlocker.IsWorldPointerBlocked)
            {
                if (_hoveredMob != null || _hoveredBossKind != VmBossTargetKind.None) GameCursorTheme.SetHoverKind(CursorHoverKind.Attack);
                else if (_hoverInteractable) GameCursorTheme.SetHoverKind(CursorHoverKind.Interact);
                else GameCursorTheme.SetHoverKind(CursorHoverKind.Default);
            }
            else
            {
                GameCursorTheme.SetHoverKind(CursorHoverKind.Default);
            }
        }

        private bool IsPointerOverVaelMoraInteractable(Vector2 screenPos, Camera cam)
        {
            if (cam == null) return false;
            for (int i = 0; i < _interactables.Count; i++)
            {
                var it = _interactables[i];
                if (it == null || it.Consumed || !it.enabled || !it.gameObject.activeInHierarchy) continue;
                if (string.IsNullOrEmpty(PromptFor(it))) continue;
                Vector3 s = cam.WorldToScreenPoint(it.transform.position + Vector3.up * 1.0f);
                if (s.z <= 0f || s.z > 40f) continue;
                if (Vector2.Distance(screenPos, new Vector2(s.x, s.y)) <= 56f)
                    return true;
            }
            return false;
        }

        private void ShowVmClickMarker(Vector3 p)
        {
            if (_vmClickMarker == null) return;
            _vmClickMarkerTimer = 0.6f;
            _vmClickMarkerPos = p;
            _vmClickMarker.gameObject.SetActive(true);
        }

        private void UpdateSurfaceCombatOverlayUi(float dt)
        {
            TickVmTelegraphs(dt);
            if (_vmCombatOverlayCanvas == null) return;
            Camera cam = _cam != null ? _cam : Camera.main;
            Vector3 heroFeet = _hero != null ? _hero.position - Vector3.up * _heroFoot : Vector3.zero;

            if (_vmHoverRing != null)
            {
                bool showHoverMob = _hoveredMob != null && _hoveredMob.Alive && _hoveredMob != _lockedTarget && _hoveredMob.T != null;
                Vector3 hbPos = Vector3.zero;
                float hbRadius = 1f;
                bool showHoverBoss = !showHoverMob && _hoveredBossKind != VmBossTargetKind.None
                    && !(_hoveredBossKind == _lockedBossKind && _hoveredBossIndex == _lockedBossIndex)
                    && TryGetBossTargetInfo(_hoveredBossKind, _hoveredBossIndex, heroFeet, out hbPos, out _, out hbRadius, out _, out _);
                _vmHoverRing.gameObject.SetActive(showHoverMob || showHoverBoss);
                if (showHoverMob) PlaceVmRing(_vmHoverRing, _hoveredMob.T.position, Mathf.Max(0.9f, _hoveredMob.Body * 1.15f));
                else if (showHoverBoss) PlaceVmRing(_vmHoverRing, hbPos, Mathf.Max(1.1f, hbRadius * 1.05f));

                bool showTargetMob = _lockedTarget != null && _lockedTarget.Alive && _lockedTarget.T != null && _lockedTarget.T.gameObject.activeInHierarchy;
                Vector3 tbPos = Vector3.zero;
                float tbRadius = 1f;
                bool showTargetBoss = !showTargetMob && _lockedBossKind != VmBossTargetKind.None
                    && TryGetBossTargetInfo(_lockedBossKind, _lockedBossIndex, heroFeet, out tbPos, out _, out tbRadius, out _, out _);
                _vmTargetRing.gameObject.SetActive(showTargetMob || showTargetBoss);
                if (showTargetMob) PlaceVmRing(_vmTargetRing, _lockedTarget.T.position, Mathf.Max(1.0f, _lockedTarget.Body * 1.25f));
                else if (showTargetBoss) PlaceVmRing(_vmTargetRing, tbPos, Mathf.Max(1.2f, tbRadius * 1.10f));
            }

            if (_vmClickMarker != null && _vmClickMarkerTimer > 0f)
            {
                _vmClickMarkerTimer -= dt;
                PlaceVmRing(_vmClickMarker, _vmClickMarkerPos, Mathf.Lerp(0.15f, 0.7f, Mathf.Clamp01(_vmClickMarkerTimer / 0.6f)));
                if (_vmClickMarkerTimer <= 0f) _vmClickMarker.gameObject.SetActive(false);
            }

            // Ícone AAA de Alvo Selecionado (asas ciano ◀ [Nome] ▶ + HP + Nível + Retícula no corpo)
            int vmPlayerLv = LevelGapRewardPolicy.ResolvePlayerLevel(_heroUnit);
            bool vmTargetPushed = false;
            if (Mode == VmMode.Surface || Mode == VmMode.Arena)
            {
                if (_lockedTarget != null && _lockedTarget.Alive && _lockedTarget.T != null && _lockedTarget.T.gameObject.activeInHierarchy)
                {
                    int effLv = EffectiveMobLevel(_lockedTarget);
                    var rank = _lockedTarget.Def.IsElite ? MonsterCombatRank.General : MonsterCombatRank.Soldier;
                    bool gray = LevelGapRewardPolicy.ShouldGrayOutLevel(vmPlayerLv, effLv, false, rank);
                    string mobName = LocalizationCatalog.T(_lockedTarget.Def.NamePt, _lockedTarget.Def.NameEn, Lang);
                    float hpPct = Mathf.Clamp01((float)_lockedTarget.Hp / Mathf.Max(1, MobMaxHp(_lockedTarget)));
                    float dist = _hero != null ? Vector3.Distance(_hero.position, _lockedTarget.T.position) : 0f;
                    PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.SetActiveSelectedTarget(
                        _lockedTarget.T, mobName, effLv, hpPct, MobHeight(_lockedTarget.Kind), dist, _lockedTarget.Def.IsElite, gray);
                    vmTargetPushed = true;
                }
                else if (_lockedBossKind != VmBossTargetKind.None && _hero != null)
                {
                    if (TryGetBossTargetInfo(_lockedBossKind, _lockedBossIndex, heroFeet, out Vector3 tbPos, out _, out _, out float tbH, out Transform tbT))
                    {
                        float dist = Vector3.Distance(heroFeet, tbPos);
                        string bName = LocalizationCatalog.T("Guardião de Vael-Mora", "Vael-Mora Guardian", Lang);
                        int bLv = VaelMoraCombatRules.TreeLevel;
                        float bHpPct = 1f;
                        bool isBoss = _lockedBossKind != VmBossTargetKind.TreeSoldier;
                        if (_lockedBossKind == VmBossTargetKind.TreeSoldier && TreeFight != null)
                        {
                            for (int si = 0; si < TreeFight.Soldiers.Count; si++)
                            {
                                var s0 = TreeFight.Soldiers[si];
                                if (s0 != null && s0.Alive && s0.Id == _lockedBossIndex)
                                {
                                    bName = s0.Archer
                                        ? LocalizationCatalog.T("Mago da Clareira", "Glade Mage", Lang)
                                        : LocalizationCatalog.T("Lanceiro da Clareira", "Glade Lancer", Lang);
                                    bLv = VaelMoraCombatRules.TreeLevel;
                                    bHpPct = Mathf.Clamp01(s0.Hp / (float)Mathf.Max(1, s0.MaxHp));
                                    break;
                                }
                            }
                        }
                        else if (_lockedBossKind == VmBossTargetKind.AncestralTree && Tree != null)
                        {
                            bName = LocalizationCatalog.T("Árvore Ancestral", "Ancestral Tree", Lang);
                            bLv = VaelMoraCombatRules.TreeLevel;
                            bHpPct = Mathf.Clamp01(Tree.Hp / (float)Mathf.Max(1, Tree.MaxHp));
                        }
                        else if (_lockedBossKind == VmBossTargetKind.CosmicSerpent && SerpentFight != null)
                        {
                            bName = LocalizationCatalog.T("Serpente Cósmica", "Cosmic Serpent", Lang);
                            bLv = VaelMoraCombatRules.SerpentLevel;
                            bHpPct = Mathf.Clamp01(SerpentFight.Hp / (float)Mathf.Max(1, SerpentFight.MaxHp));
                        }
                        else if (_lockedBossKind == VmBossTargetKind.ArenaBoss)
                        {
                            bName = LocalizationCatalog.T("Vael — O Mestre do Tempo", "Vael — Master of Time", Lang);
                            bLv = VaelMoraCombatRules.CrystalGuardianLevel;
                            if (Vael?.Fight != null)
                                bHpPct = Mathf.Clamp01(Vael.Fight.Hp / (float)Mathf.Max(1, Vael.Fight.MaxHp));
                            else if (ArenaFight != null)
                                bHpPct = Mathf.Clamp01(ArenaFight.Hp / (float)Mathf.Max(1, ArenaFight.MaxHp));
                        }
                        if (tbT != null)
                            PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.SetActiveSelectedTarget(tbT, bName, bLv, bHpPct, tbH, dist, isBoss, false);
                        else
                            PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.SetActiveSelectedWorldPosTarget(tbPos, bName, bLv, bHpPct, tbH, dist, isBoss, false);
                        vmTargetPushed = true;
                    }
                }
            }
            if (!vmTargetPushed)
                PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.ClearActiveSelectedTarget();

            // Barras de HP + pílulas + debuffs sobre a cabeça dos monstros em Vael-Mora, com anti-sobreposição e área segura da HUD
            int used = 0;
            _vmCandidatesScratch.Clear();
            _vmLayoutScratch.Clear();
            bool heroUnavailableOrMenuOpen = Mode == VmMode.Dead
                || _hero == null
                || (_heroUnit != null && (_heroUnit.IsDowned || _heroUnit.CurrentHp <= 0))
                || IsVaelMoraMenuOpen
                || MenuOpenState.IsAnyFullMenuOpen
                || UIInputBlocker.IsModalOpen
                || BossBuffWarningModalOverlay.IsAnyOpen
                || _treeChoiceOpen
                || BossVideoBlocking
                || CutsceneVideoOverlayController.AnyPlaying
                || TimeLoopRewindOverlay.IsPlaying;
            if (cam != null && (Mode == VmMode.Surface || Mode == VmMode.Arena) && !heroUnavailableOrMenuOpen)
            {
                int playerLv = vmPlayerLv;
                Vector3 heroPosNow = _hero.position;
                for (int i = 0; i < SurfaceMobs.Count; i++)
                {
                    var m = SurfaceMobs[i];
                    if (m == null || !m.Alive || m.T == null) continue;
                    bool isActiveInHierarchy = m.T.gameObject.activeInHierarchy;
                    if (!isActiveInHierarchy) continue;
                    if (m.ShowBarTimer > 0f) m.ShowBarTimer = Mathf.Max(0f, m.ShowBarTimer - dt);
                    bool isHovered = m == _hoveredMob;
                    bool isTargeted = m == _lockedTarget;
                    float dist = Vector3.Distance(heroPosNow, m.T.position);
                    if (!EnemyCombatBarRules.ShouldShowOverheadBarWithContext(
                        m.Alive,
                        isActiveInHierarchy,
                        heroUnavailableOrMenuOpen,
                        m.Aggro,
                        m.ShowBarTimer,
                        isHovered,
                        isTargeted,
                        dist)) continue;
                    if (isTargeted && PlanetDiscover.Presentation.UI.WorldOverheadVitalsAndTargetOverlay.IsDisplayingTarget(m.T)) continue;

                    Vector3 worldTop = m.T.position + Vector3.up * (MobHeight(m.Kind) + 0.38f);
                    Vector3 s = cam.WorldToScreenPoint(worldTop);
                    if (!EnemyCombatBarRules.IsScreenAnchorVisible(
                        s.x, s.y, s.z, Screen.width, Screen.height,
                        marginPx: 0f,
                        minDepth: 0.1f,
                        maxDepth: 75f)) continue;

                    int maxHp = Mathf.Max(1, MobMaxHp(m));
                    int effLv = EffectiveMobLevel(m);
                    var rank = m.Def.IsElite ? MonsterCombatRank.General : MonsterCombatRank.Soldier;
                    var barRank = m.Def.IsElite ? EnemyBarRank.EliteOrGeneral : EnemyBarRank.Normal;
                    bool gray = LevelGapRewardPolicy.ShouldGrayOutLevel(playerLv, effLv, false, rank);
                    string mobName = LocalizationCatalog.T(m.Def.NamePt, m.Def.NameEn, Lang);
                    bool showName = EnemyCombatBarRules.ShouldShowOverheadNameplate(m.Aggro, isHovered, isTargeted);
                    bool hasDebuffs = m.Statuses != null && m.Statuses.Count > 0;

                    _vmCandidatesScratch.Add(new VmOverheadCandidate
                    {
                        Owner = m,
                        Name = mobName,
                        Level = effLv,
                        GrayLevel = gray,
                        Hp01 = Mathf.Clamp01((float)m.Hp / maxHp),
                        Rank = barRank,
                        InCombat = m.Aggro,
                        Hovered = isHovered,
                        Statuses = m.Statuses
                    });
                    _vmLayoutScratch.Add(new EnemyOverheadLayoutItem
                    {
                        AnchorScreenPos = new Vector2(s.x, s.y),
                        HalfWidth = showName ? Mathf.Clamp(mobName.Length * 3.8f + 16f, 68f, 118f) : 72f,
                        ExtentUp = showName ? 27f : 7f,
                        ExtentDown = hasDebuffs ? 26f : 7f,
                        Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(isHovered, barRank, m.Aggro, dist),
                        ShowNameplate = showName,
                        Visible = true
                    });
                }

                // Barras compactas sobre os Soldados vivos da Árvore Ancestral
                if (Mode == VmMode.Surface && Tree.Phase == GuardianPhase.Combate && !Tree.IsResolved && TreeFight != null)
                {
                    for (int i = 0; i < TreeFight.Soldiers.Count; i++)
                    {
                        var sol = TreeFight.Soldiers[i];
                        if (sol == null || !sol.Alive) continue;
                        bool solActive = _treeSoldierGo.TryGetValue(sol.Id, out var solGo) && solGo != null && solGo.activeInHierarchy;
                        bool lockedSol = _lockedBossKind == VmBossTargetKind.TreeSoldier && _lockedBossIndex == sol.Id;
                        bool focused = (_hoveredBossKind == VmBossTargetKind.TreeSoldier && _hoveredBossIndex == sol.Id) || lockedSol;
                        Vector3 solWorld = GetTreeSoldierWorldPos(sol);
                        float dist = Vector3.Distance(heroPosNow, solWorld);
                        if (!EnemyCombatBarRules.ShouldShowOverheadBarWithContext(
                            sol.Alive,
                            solActive,
                            heroUnavailableOrMenuOpen,
                            true,
                            0f,
                            focused,
                            lockedSol,
                            dist,
                            maxCombatDistance: 40f,
                            maxTargetedDistance: 48f)) continue;
                        if (lockedSol && vmTargetPushed) continue;
                        Vector3 worldTop = solWorld + Vector3.up * (2.8f * sol.Scale + 0.45f);
                        Vector3 sp = cam.WorldToScreenPoint(worldTop);
                        if (!EnemyCombatBarRules.IsScreenAnchorVisible(
                            sp.x, sp.y, sp.z, Screen.width, Screen.height,
                            marginPx: 0f,
                            minDepth: 0.1f,
                            maxDepth: 80f)) continue;

                        string sName = sol.Archer
                            ? LocalizationCatalog.T("Mago da Clareira", "Glade Mage", Lang)
                            : LocalizationCatalog.T("Lanceiro da Clareira", "Glade Lancer", Lang);

                        _vmCandidatesScratch.Add(new VmOverheadCandidate
                        {
                            Owner = sol,
                            Name = sName,
                            Level = VaelMoraCombatRules.TreeLevel,
                            GrayLevel = false,
                            Hp01 = Mathf.Clamp01(sol.Hp / (float)Mathf.Max(1, sol.MaxHp)),
                            Rank = EnemyBarRank.Normal,
                            InCombat = true,
                            Hovered = focused,
                            Statuses = null
                        });
                        _vmLayoutScratch.Add(new EnemyOverheadLayoutItem
                        {
                            AnchorScreenPos = new Vector2(sp.x, sp.y),
                            HalfWidth = Mathf.Clamp(sName.Length * 3.8f + 16f, 68f, 118f),
                            ExtentUp = 27f,
                            ExtentDown = 7f,
                            Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(focused, EnemyBarRank.Normal, true, dist),
                            ShowNameplate = true,
                            Visible = true
                        });
                    }
                }

                if (_vmLayoutScratch.Count > 0)
                {
                    Rect safeRect = EnemyOverheadBarStyleAndLayout.ComputeSafeViewportRect(Screen.width, Screen.height);
                    bool hasTargetObs = WorldOverheadVitalsAndTargetOverlay.TryGetActiveTargetScreenRect(out Rect targetObs);
                    EnemyOverheadBarStyleAndLayout.ResolveLayout(_vmLayoutScratch, safeRect, hasTargetObs, targetObs);

                    for (int i = 0; i < _vmCandidatesScratch.Count; i++)
                    {
                        var item = _vmLayoutScratch[i];
                        if (!item.Visible) continue;
                        var cand = _vmCandidatesScratch[i];
                        var bar = GetVmBar(used++);
                        bar.Root.transform.position = new Vector3(item.ResolvedScreenPos.x, item.ResolvedScreenPos.y, 0f);
                        if (bar.Styled != null)
                        {
                            bar.Styled.ApplyState(
                                cand.Owner,
                                cand.Name,
                                cand.Level,
                                cand.GrayLevel,
                                cand.Hp01,
                                dt,
                                cand.Rank,
                                cand.InCombat,
                                cand.Hovered,
                                item.ShowNameplate);
                        }
                        if (cand.Statuses != null) RefreshVmDebuffRow(bar, cand.Statuses);
                        else if (bar.DebuffRow != null) bar.DebuffRow.SetActive(false);
                    }
                }
            }
            for (int i = used; i < _vmBarPool.Count; i++)
            {
                var bar = _vmBarPool[i];
                if (bar == null) continue;
                bar.Styled?.ClearBinding();
                if (bar.DebuffRow != null) bar.DebuffRow.SetActive(false);
                if (bar.Root != null) bar.Root.SetActive(false);
            }
        }

        private void RefreshVmDebuffRow(VmOverheadBarSlot bar, List<ActiveStatusEffect> statuses)
        {
            if (bar == null || bar.DebuffRow == null) return;
            EnemyCombatBarRules.CollectActiveStatusesForHud(statuses, _vmUiStatusScratch, bar.Debuffs.Count, debuffsOnly: true);
            int count = _vmUiStatusScratch.Count;
            bar.DebuffRow.SetActive(count > 0);
            if (count == 0) return;

            for (int i = 0; i < count; i++)
            {
                var st = _vmUiStatusScratch[i];
                var slot = bar.Debuffs[i];
                slot.Root.SetActive(true);
                Texture2D tex = CombatTargetHeaderHud.LoadDebuffSigilTexture(st.Type);
                slot.Icon.texture = tex;
                Color rim = StatusEffectIconCatalog.RimColor(st.Type);
                bool expiring = st.RemainingSeconds <= 2.0f;
                float rimAlpha = expiring ? (0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 9f))) : 0.96f;
                slot.Icon.color = tex != null
                    ? new Color(1f, 1f, 1f, expiring ? (0.72f + 0.28f * rimAlpha) : 1f)
                    : new Color(rim.r * 0.6f, rim.g * 0.6f, rim.b * 0.6f, 0.92f);
                slot.Bg.color = new Color(rim.r * 0.16f, rim.g * 0.16f, rim.b * 0.16f, 0.94f);
                if (slot.Border != null)
                    slot.Border.effectColor = new Color(rim.r, rim.g, rim.b, rimAlpha);
                slot.Timer.text = Mathf.CeilToInt(Mathf.Max(1f, st.RemainingSeconds)).ToString();
                slot.Timer.color = expiring ? new Color(1f, 0.78f, 0.44f, 1f) : Color.white;
            }
            for (int i = count; i < bar.Debuffs.Count; i++)
                bar.Debuffs[i].Root.SetActive(false);
        }

        private VmOverheadBarSlot GetVmBar(int index)
        {
            while (_vmBarPool.Count <= index)
            {
                var styled = PlanetDiscover.Presentation.UI.StyledEnemyOverheadBar.Build(
                    _vmCombatOverlayCanvas.transform,
                    PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont,
                    "EnemyHpBar",
                    PlanetDiscover.Presentation.UI.EnemyBarRank.Normal);
                var root = styled.Root;
                var slot = new VmOverheadBarSlot
                {
                    Styled = styled,
                    Root = root,
                    Border = styled.BarOutline,
                    Fill = styled.BarFill,
                    Name = styled.NameLabel
                };

                var rowGo = new GameObject("OverheadDebuffs", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                rowGo.transform.SetParent(root.transform, false);
                var rrt = (RectTransform)rowGo.transform;
                rrt.anchorMin = rrt.anchorMax = new Vector2(0.5f, 0f);
                rrt.pivot = new Vector2(0.5f, 1f);
                rrt.anchoredPosition = new Vector2(0f, -4f);
                rrt.sizeDelta = new Vector2(EnemyCombatBarRules.MaxOverheadDebuffSlots * 21f, 20f);
                var hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
                hlg.spacing = 3f;
                hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.childControlWidth = false;
                hlg.childControlHeight = false;

                for (int d = 0; d < EnemyCombatBarRules.MaxOverheadDebuffSlots; d++)
                {
                    var sq = new GameObject($"Debuff_{d}", typeof(RectTransform), typeof(Image));
                    sq.transform.SetParent(rowGo.transform, false);
                    ((RectTransform)sq.transform).sizeDelta = new Vector2(18f, 18f);
                    var bg = sq.GetComponent<Image>();
                    bg.color = new Color(0.05f, 0.04f, 0.09f, 0.94f);
                    bg.raycastTarget = false;
                    var sqOut = sq.AddComponent<Outline>();
                    sqOut.effectColor = new Color(0.90f, 0.36f, 0.36f, 0.92f);
                    sqOut.effectDistance = new Vector2(1.1f, -1.1f);

                    var icGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                    icGo.transform.SetParent(sq.transform, false);
                    var icRt = (RectTransform)icGo.transform;
                    icRt.anchorMin = Vector2.zero; icRt.anchorMax = Vector2.one;
                    icRt.offsetMin = new Vector2(1f, 1f); icRt.offsetMax = new Vector2(-1f, -1f);
                    var rImg = icGo.GetComponent<RawImage>();
                    rImg.raycastTarget = false;

                    var pill = new GameObject("TimerBg", typeof(RectTransform), typeof(Image));
                    pill.transform.SetParent(sq.transform, false);
                    var prt = (RectTransform)pill.transform;
                    prt.anchorMin = new Vector2(0f, 0f); prt.anchorMax = new Vector2(1f, 0f);
                    prt.pivot = new Vector2(0.5f, 0f);
                    prt.anchoredPosition = Vector2.zero;
                    prt.sizeDelta = new Vector2(0f, 8f);
                    var pImg = pill.GetComponent<Image>();
                    pImg.color = new Color(0.02f, 0.02f, 0.05f, 0.80f);
                    pImg.raycastTarget = false;

                    var tm = MakeVmText("Sec", pill.transform, 8, new Vector2(18f, 8f));
                    var tmRt = (RectTransform)tm.transform;
                    tmRt.anchorMin = Vector2.zero; tmRt.anchorMax = Vector2.one;
                    tmRt.offsetMin = tmRt.offsetMax = Vector2.zero;
                    tm.fontStyle = FontStyle.Bold;

                    sq.SetActive(false);
                    slot.Debuffs.Add(new VmDebuffBadgeSlot { Root = sq, Bg = bg, Border = sqOut, Icon = rImg, Timer = tm });
                }
                rowGo.SetActive(false);
                slot.DebuffRow = rowGo;

                _vmBarPool.Add(slot);
            }
            var b = _vmBarPool[index];
            b.Root.SetActive(true);
            return b;
        }

        private static void SetupVmFill(Image img)
        {
            if (_vmWhiteSprite == null)
                _vmWhiteSprite = Sprite.Create(Texture2D.whiteTexture,
                    new Rect(0, 0, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height),
                    new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            img.sprite = _vmWhiteSprite;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = 0;
        }

        private static GameObject MakeVmRect(string name, Transform parent, Vector2 size, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = col;
            img.raycastTarget = false;
            return go;
        }

        private static Text MakeVmText(string name, Transform parent, int size, Vector2 dims)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            ((RectTransform)go.transform).sizeDelta = dims;
            var t = go.AddComponent<Text>();
            t.font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            t.fontSize = size;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.supportRichText = true;
            t.raycastTarget = false;
            go.AddComponent<Shadow>().effectDistance = new Vector2(1f, -1f);
            return t;
        }

        private static Material VmLineMaterial()
        {
            if (_vmLineMat == null)
            {
                var sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (sh != null) _vmLineMat = new Material(sh) { name = "VaelMoraCombatRings" };
            }
            return _vmLineMat;
        }

        private LineRenderer MakeVmRing(string name, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = VmLineMaterial();
            lr.loop = true;
            lr.useWorldSpace = true;
            lr.positionCount = 40;
            lr.widthMultiplier = 0.07f;
            lr.startColor = lr.endColor = col;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            go.SetActive(false);
            return lr;
        }

        private static void PlaceVmRing(LineRenderer lr, Vector3 center, float radius)
        {
            if (lr == null) return;
            Vector3 n = Vector3.up;
            if (Application.isPlaying)
                n = VfxGroundAlign.PlaceOnGround(lr.transform, center, Vector3.forward, 0.08f, null, null, radius);
            VfxGroundAlign.ConformLineRing(lr, center, radius, n, 0.08f);
        }

        // ================================================================ Telegraphs de skills no chão (mesmo sistema da Fase 1)
        private LineRenderer TakeVmLine(string skillId, bool loop, bool secondaryColor = false)
        {
            if (!Application.isPlaying) return null;
            LineRenderer lr = null;
            while (_vmLinePool.Count > 0 && lr == null) lr = _vmLinePool.Pop();
            if (lr == null) lr = MakeVmRing("VmSkillTelegraph", Color.white);
            var spec = CharacterActionProfileCatalog.GetSkillChoreography(skillId);
            Color c = spec != null ? (secondaryColor ? spec.SecondaryColor : spec.PrimaryColor) : new Color(0.35f, 0.92f, 1f);
            c.a = 0.9f;
            lr.startColor = lr.endColor = c;
            lr.widthMultiplier = 0.07f * Mathf.Clamp(spec != null ? spec.Scale : 1f, 0.6f, 1.6f);
            lr.loop = loop;
            lr.positionCount = 40;
            lr.alignment = LineAlignment.View;
            lr.transform.rotation = Quaternion.identity;
            lr.gameObject.SetActive(true);
            return lr;
        }

        private void ReturnVmLine(LineRenderer lr)
        {
            if (lr == null) return;
            lr.gameObject.SetActive(false);
            _vmLinePool.Push(lr);
        }

        private void ShowVmRingTelegraph(string skillId, Vector3 center, float radius, float seconds)
        {
            var lr = TakeVmLine(skillId, true);
            if (lr != null)
            {
                PlaceVmRing(lr, center, radius);
                _vmTelegraphs.Add(new VmTelegraph { Lr = lr, Left = Mathf.Max(0.12f, seconds) });
            }
            var spec = CharacterActionProfileCatalog.GetSkillChoreography(skillId);
            Color primary = spec != null ? spec.PrimaryColor : new Color(0.35f, 0.92f, 1f);
            Color secondary = spec != null ? spec.SecondaryColor : Color.white;
            if (Application.isPlaying)
                SkillWorldVfx.GroundTelegraph(center, radius, primary, secondary, Mathf.Max(0.15f, seconds));
        }

        private void ShowVmConeTelegraph(string skillId, Vector3 origin, Vector3 dir, float length, float cosHalf, float seconds)
        {
            var lr = TakeVmLine(skillId, true);
            if (lr == null) return;
            VfxGroundAlign.LayLineFlat(lr, Vector3.up);
            float half = Mathf.Acos(Mathf.Clamp(cosHalf, -1f, 1f));
            float baseYaw = Mathf.Atan2(dir.x, dir.z);
            int arcPts = lr.positionCount - 1;
            lr.SetPosition(0, origin + Vector3.up * 0.08f);
            for (int i = 0; i < arcPts; i++)
            {
                float a = baseYaw - half + (2f * half) * i / Mathf.Max(1, arcPts - 1);
                lr.SetPosition(i + 1, origin + new Vector3(Mathf.Sin(a) * length, 0.08f, Mathf.Cos(a) * length));
            }
            _vmTelegraphs.Add(new VmTelegraph { Lr = lr, Left = Mathf.Max(0.12f, seconds) });
        }

        private void ShowVmLineTelegraph(string skillId, Vector3 from, Vector3 to, float halfWidth, float seconds, bool secondary = false)
        {
            var lr = TakeVmLine(skillId, true, secondary);
            if (lr == null) return;
            Vector3 d = to - from; d.y = 0f;
            Vector3 side = d.sqrMagnitude > 0.0001f ? new Vector3(-d.z, 0f, d.x).normalized * halfWidth : Vector3.right * halfWidth;
            Vector3 up = Vector3.up * 0.08f;
            VfxGroundAlign.LayLineFlat(lr, Vector3.up);
            lr.positionCount = 4;
            lr.SetPosition(0, from + side + up);
            lr.SetPosition(1, new Vector3(to.x, from.y, to.z) + side + up);
            lr.SetPosition(2, new Vector3(to.x, from.y, to.z) - side + up);
            lr.SetPosition(3, from - side + up);
            _vmTelegraphs.Add(new VmTelegraph { Lr = lr, Left = Mathf.Max(0.12f, seconds) });
        }

        private void TickVmTelegraphs(float dt)
        {
            for (int i = _vmTelegraphs.Count - 1; i >= 0; i--)
            {
                var t = _vmTelegraphs[i];
                t.Left -= dt;
                if (t.Left > 0f) continue;
                _vmTelegraphs.RemoveAt(i);
                ReturnVmLine(t.Lr);
            }
        }
    }
}
