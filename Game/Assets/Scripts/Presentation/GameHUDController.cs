using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.PvP;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    public enum HudTab
    {
        None = 0,
        InventoryCraft = 1,
        JobsAndExp = 2,
        BaseUpgrades = 3,
        TradeAndDiplomacy = 4,
        Animals = 5,
        StoryCampaign = 6,
        PvPArena = 7,
        Hangar = 8
    }

    /// <summary>
    /// Interface Full HD completa construída em UGUI:
    /// Barra Superior, Hotbar da Fazenda, HUD Tático CT, Painel do Mapa Estelar,
    /// Drawer de Sistemas (Inventário/Crafting, Jobs/EXP, Upgrades, Negociação, Animais) e Log ao vivo.
    /// </summary>
    public class GameHUDController : MonoBehaviour
    {
        private GameBootstrapController _ctrl;
        private Font _font;

        private Text _topStatusText;
        private Text _eventBannerText;
        private Text _logText;
        private Text _tileInspectText;

        private GameObject _combatBar;
        private GameObject _starMapPanel;
        private GameObject _orbitalPanel;
        private GameObject _drawerPanel;
        private Transform _drawerContent;
        private Text _drawerTitle;
        private Text _combatOrderText;
        private Text _starMapDetailText;
        private Text _orbitalDetailText;
        private Text _pauseBtnText;
        private Text _sigSkillBtnText;
        private GameObject _forfeitPvpBtn;
        private GameObject _interactPromptPanel;
        private Text _interactPromptText;

        private HudTab _openTab = HudTab.None;
        public CharacterSheetModal CharacterModal { get; private set; }
        public HudHeaderBar HeaderBar { get; private set; }

        public void Initialize(GameBootstrapController controller)
        {
            _ctrl = controller;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Font.CreateDynamicFontFromOSFont("Arial", 16);

            EnsureEventSystem();
            BuildCanvasHierarchy();
            RefreshAll();
        }

        private static void EnsureEventSystem()
        {
            var es = FindFirstObjectByType<EventSystem>();
            if (es == null)
            {
                var go = new GameObject("EventSystem");
                es = go.AddComponent<EventSystem>();
            }
            if (es.GetComponent<InputSystemUIInputModule>() == null)
            {
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }

        private void BuildCanvasHierarchy()
        {
            var canvasGo = new GameObject("HD2D_HUD_Canvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            BuildEventBanner(canvasGo.transform);
            BuildBottomCombatBar(canvasGo.transform);
            BuildStarMapPanel(canvasGo.transform);
            BuildOrbitalMarshalPanel(canvasGo.transform);
            BuildSideDrawer(canvasGo.transform);
            BuildLogAndInspector(canvasGo.transform);
            BuildInteractPrompt(canvasGo.transform);
            BuildTopBar(canvasGo.transform);

            CharacterModal = gameObject.AddComponent<CharacterSheetModal>();
            CharacterModal.Initialize(_ctrl, canvasGo.transform, _font);
        }

        private void BuildTopBar(Transform root)
        {
            HeaderBar = gameObject.AddComponent<HudHeaderBar>();
            HeaderBar.Initialize(_ctrl, this, root, _font);
        }

        private void BuildEventBanner(Transform root)
        {
            var banner = CreatePanel(root, "EventBanner", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -82f), new Vector2(760f, 36f), new Color(0.18f, 0.12f, 0.32f, 0.9f));
            _eventBannerText = CreateText(banner.transform, "BannerTxt", "", 17, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        private void BuildBottomCombatBar(Transform root)
        {
            _combatBar = CreatePanel(root, "CombatBar", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(1140f, 112f), new Color(0.10f, 0.06f, 0.12f, 0.94f));

            _combatOrderText = CreateText(_combatBar.transform, "CTOrder", "Barra CT...", 17, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.55f), new Vector2(1f, 1f), new Vector2(14f, 0f), new Vector2(-14f, -4f));

            var actions = new GameObject("CombatActions", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            actions.transform.SetParent(_combatBar.transform, false);
            var rt = (RectTransform)actions.transform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0.55f);
            rt.offsetMin = new Vector2(12f, 8f);
            rt.offsetMax = new Vector2(-12f, -4f);
            var hl = actions.GetComponent<HorizontalLayoutGroup>();
            hl.spacing = 8f;
            hl.childForceExpandWidth = true;
            hl.childForceExpandHeight = true;

            var pauseBtn = CreateButton(actions.transform, "Pausa Tática (Espaço)", new Color(0.45f, 0.32f, 0.12f), () => _ctrl.ToggleTacticalPause());
            _pauseBtnText = pauseBtn.GetComponentInChildren<Text>();
            CreateButton(actions.transform, "Modo: Mover", new Color(0.18f, 0.38f, 0.62f), () => _ctrl.SetCombatActionMode("move", null));
            CreateButton(actions.transform, "Golpe Tático", new Color(0.58f, 0.22f, 0.18f), () => _ctrl.SetCombatActionMode("skill", "skill_basic_strike"));
            var sigBtn = CreateButton(actions.transform, "Skill Classe/Sub", new Color(0.45f, 0.20f, 0.58f), () => _ctrl.SelectUnitSignatureSkill());
            _sigSkillBtnText = sigBtn.GetComponentInChildren<Text>();
            CreateButton(actions.transform, "Mochila / Poção", new Color(0.18f, 0.48f, 0.34f), () => _ctrl.OpenCharacterModal(_ctrl.ActiveCombatUnitId));
            CreateButton(actions.transform, "Trocar Unidade (Tab)", new Color(0.24f, 0.28f, 0.36f), () => _ctrl.CycleActiveCombatUnit());
            CreateButton(actions.transform, "Esperar (CT=40)", new Color(0.24f, 0.24f, 0.28f), () => _ctrl.WaitActiveUnit());
            _forfeitPvpBtn = CreateButton(actions.transform, "Sair PvP", new Color(0.44f, 0.12f, 0.18f), () => _ctrl.ForfeitPvP()).gameObject;

            _combatBar.SetActive(false);
        }

        private void BuildStarMapPanel(Transform root)
        {
            _starMapPanel = CreatePanel(root, "StarMapPanel", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(920f, 150f), new Color(0.05f, 0.08f, 0.16f, 0.94f));

            _starMapDetailText = CreateText(_starMapPanel.transform, "PlanetDetail", "Selecione um planeta para viajar...", 18, TextAnchor.UpperLeft,
                new Vector2(0f, 0.36f), new Vector2(1f, 1f), new Vector2(16f, 4f), new Vector2(-16f, -10f));

            var row = new GameObject("StarButtons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(_starMapPanel.transform, false);
            var rt = (RectTransform)row.transform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0.36f);
            rt.offsetMin = new Vector2(12f, 8f);
            rt.offsetMax = new Vector2(-12f, -4f);
            var hl = row.GetComponent<HorizontalLayoutGroup>();
            hl.spacing = 8f;
            hl.childForceExpandWidth = true;
            hl.childForceExpandHeight = true;

            CreateButton(row.transform, "Terra Nova", new Color(0.18f, 0.42f, 0.26f), () => _ctrl.SelectPlanetOnMap("planet_terra_verde"));
            CreateButton(row.transform, "Oceania", new Color(0.16f, 0.38f, 0.62f), () => _ctrl.SelectPlanetOnMap("planet_oceania"));
            CreateButton(row.transform, "Aetherion", new Color(0.26f, 0.28f, 0.62f), () => _ctrl.SelectPlanetOnMap("planet_cristal"));
            CreateButton(row.transform, "Pyros IV", new Color(0.56f, 0.22f, 0.16f), () => _ctrl.SelectPlanetOnMap("planet_vulcan"));
            CreateButton(row.transform, "Kharak Duna", new Color(0.52f, 0.36f, 0.16f), () => _ctrl.SelectPlanetOnMap("planet_duna"));
            CreateButton(row.transform, "Reabastecer Nave", new Color(0.26f, 0.34f, 0.42f), () => _ctrl.RefuelStarship());
            CreateButton(row.transform, "VIAJAR / POUSAR", new Color(0.18f, 0.56f, 0.34f), () => _ctrl.TravelToSelectedPlanet());

            _starMapPanel.SetActive(false);
        }

        private void BuildOrbitalMarshalPanel(Transform root)
        {
            _orbitalPanel = CreatePanel(root, "OrbitalMarshalPanel", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(980f, 156f), new Color(0.06f, 0.08f, 0.16f, 0.94f));

            _orbitalDetailText = CreateText(_orbitalPanel.transform, "OrbitalDetail", "Órbita do Planeta...", 17, TextAnchor.UpperLeft,
                new Vector2(0f, 0.38f), new Vector2(1f, 1f), new Vector2(16f, 4f), new Vector2(-16f, -10f));

            var row = new GameObject("OrbitalButtons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(_orbitalPanel.transform, false);
            var rt = (RectTransform)row.transform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0.38f);
            rt.offsetMin = new Vector2(12f, 8f);
            rt.offsetMax = new Vector2(-12f, -4f);
            var hl = row.GetComponent<HorizontalLayoutGroup>();
            hl.spacing = 8f;
            hl.childForceExpandWidth = true;
            hl.childForceExpandHeight = true;

            CreateButton(row.transform, "Configurar Frota (Hangar)", new Color(0.22f, 0.32f, 0.50f), () => ToggleTab(HudTab.Hangar));
            CreateButton(row.transform, "Assistir Batalha 3D (Autônoma)", new Color(0.20f, 0.50f, 0.36f), () => _ctrl.StartOrbitalSimulation3D());
            CreateButton(row.transform, "Pular Direto p/ Resultado", new Color(0.56f, 0.32f, 0.16f), () => _ctrl.SkipOrbitalToResult());
            CreateButton(row.transform, "Pousar no Planeta / Concluir", new Color(0.28f, 0.44f, 0.64f), () => _ctrl.ConfirmOrbitalLandingOrRetreat());

            _orbitalPanel.SetActive(false);
        }

        private void BuildSideDrawer(Transform root)
        {
            _drawerPanel = CreatePanel(root, "SideDrawer", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(460f, 660f), new Color(0.06f, 0.09f, 0.15f, 0.95f));

            _drawerTitle = CreateText(_drawerPanel.transform, "DrawerTitle", "Painel", 22, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0.82f, 1f), new Vector2(16f, -48f), new Vector2(0f, -6f));

            CreateButton(_drawerPanel.transform, "X", new Color(0.45f, 0.18f, 0.20f), () => ToggleTab(HudTab.None),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-44f, -44f), new Vector2(-10f, -10f));

            var scrollGo = new GameObject("ScrollArea", typeof(RectTransform), typeof(RectMask2D), typeof(ScrollRect));
            scrollGo.transform.SetParent(_drawerPanel.transform, false);
            var srt = (RectTransform)scrollGo.transform;
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(1f, 1f);
            srt.offsetMin = new Vector2(12f, 12f);
            srt.offsetMax = new Vector2(-12f, -54f);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            var crt = (RectTransform)contentGo.transform;
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.offsetMin = Vector2.zero;
            crt.offsetMax = Vector2.zero;
            var vl = contentGo.GetComponent<VerticalLayoutGroup>();
            vl.spacing = 6f;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            var fitter = contentGo.GetComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.content = crt;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 28f;

            _drawerContent = contentGo.transform;
            _drawerPanel.SetActive(false);
        }

        private void BuildLogAndInspector(Transform root)
        {
            var insp = CreatePanel(root, "TileInspector", new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(1f, 1f), new Vector2(-16f, -76f), new Vector2(360f, 130f), new Color(0.05f, 0.08f, 0.14f, 0.88f));
            _tileInspectText = CreateText(insp.transform, "InspectTxt", "Passe o mouse no grid 3D...", 16, TextAnchor.UpperLeft,
                Vector2.zero, Vector2.one, new Vector2(12f, 8f), new Vector2(-12f, -8f));

            var logBox = CreatePanel(root, "EventLog", new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(1f, 0f), new Vector2(-16f, 140f), new Vector2(380f, 180f), new Color(0.05f, 0.08f, 0.14f, 0.88f));
            _logText = CreateText(logBox.transform, "LogTxt", "", 15, TextAnchor.LowerLeft,
                Vector2.zero, Vector2.one, new Vector2(12f, 8f), new Vector2(-12f, -8f));
        }

        private void BuildInteractPrompt(Transform root)
        {
            _interactPromptPanel = CreatePanel(root, "InteractPromptF", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(540f, 48f), new Color(0.05f, 0.14f, 0.24f, 0.94f));
            var btn = _interactPromptPanel.AddComponent<Button>();
            btn.onClick.AddListener(() => _ctrl.InteractWithNearbyBuilding());
            _interactPromptText = CreateText(_interactPromptPanel.transform, "InteractTxt", "[F] Interagir", 18, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(12f, 4f), new Vector2(-12f, -4f));
            _interactPromptText.color = new Color(0.28f, 0.95f, 1.0f);
            _interactPromptPanel.SetActive(false);
        }

        public void RefreshInteractPrompt()
        {
            if (_interactPromptPanel == null || _ctrl == null || _ctrl.Session == null) return;
            bool show = _ctrl.Session.CurrentMode == GameModeState.FarmAndExplore && !string.IsNullOrEmpty(_ctrl.NearbyBuildingId);
            _interactPromptPanel.SetActive(show);
            if (show && _interactPromptText != null)
            {
                _interactPromptText.text = $"[F] Interagir com {_ctrl.NearbyBuildingDisplayName}";
            }
        }

        public void OpenTabIfClosed(HudTab tab)
        {
            if (tab == HudTab.None) return;
            if (_openTab != tab)
            {
                _openTab = tab;
                _drawerPanel.SetActive(true);
            }
            RefreshDrawerContent();
        }

        public void ToggleTab(HudTab tab)
        {
            _openTab = (_openTab == tab || tab == HudTab.None) ? HudTab.None : tab;
            _drawerPanel.SetActive(_openTab != HudTab.None);
            RefreshDrawerContent();
        }

        public void RefreshAll()
        {
            if (_ctrl == null || _ctrl.Session == null) return;
            var s = _ctrl.Session;
            var p = s.ActivePlanet;

            if (HeaderBar != null)
                HeaderBar.Refresh(s);
            else if (_topStatusText != null)
            {
                string phaseTag = PlanetDiscover.Core.TimeEvents.GalacticClock.GetPhaseDisplayName(s.Clock.CurrentPhase);
                string realTag = s.Clock.SyncWithRealWorldClock ? "24h Real" : "Sim";
                _topStatusText.text = $"{p.Name} [{ResourceMineSystem.GetRarityDisplayName(p.Rarity)}] · Dia {s.Clock.Day} · {s.Clock.Hour:00}:{s.Clock.Minute:00}:{s.Clock.Second:00} ({realTag} · {phaseTag}) · {s.Inventory.Gold}G · Metais:{s.ResourceMine.Metals} Org:{s.ResourceMine.OrganicMatter} Min:{s.ResourceMine.Minerals}";
            }

            var ev = s.Events.CurrentEvent;
            _eventBannerText.transform.parent.gameObject.SetActive(ev != null);
            if (ev != null)
            {
                _eventBannerText.text = $"[EVENTO] {ev.Title}: {ev.Description}";
            }

            bool isBattleMode = s.CurrentMode == GameModeState.TacticalCombat || s.CurrentMode == GameModeState.PvPArena;
            _combatBar.SetActive(isBattleMode);
            if (_forfeitPvpBtn != null) _forfeitPvpBtn.SetActive(s.CurrentMode == GameModeState.PvPArena);
            _starMapPanel.SetActive(s.CurrentMode == GameModeState.StarMap);
            if (_orbitalPanel != null) _orbitalPanel.SetActive(s.CurrentMode == GameModeState.OrbitalCombat);
            RefreshInteractPrompt();

            if (isBattleMode)
            {
                if (_pauseBtnText != null)
                    _pauseBtnText.text = s.Combat.IsTacticalPaused ? "PAUSADO (Espaço)" : "Tempo Real (Espaço)";
                if (_sigSkillBtnText != null)
                {
                    var selSk = JobCatalog.GetSkill(_ctrl.SelectedCombatSkillId);
                    _sigSkillBtnText.text = _ctrl.CombatActionMode == "skill" && selSk != null
                        ? $"Skill: {selSk.Name} (MP {selSk.MpCost})"
                        : "Ciclar Skill (Classe/Sub)";
                }

                var parts = new List<string>();
                foreach (var u in s.Combat.Units)
                {
                    if (!u.IsAlive) continue;
                    string marker = u.UnitId == _ctrl.ActiveCombatUnitId ? "*" : "";
                    parts.Add($"{marker}{u.Name}: HP {u.CurrentHp}/{u.MaxHp} CT {(int)u.ChargeTime}%");
                }
                _combatOrderText.text = string.Join("  |  ", parts);
            }

            if (s.CurrentMode == GameModeState.StarMap)
            {
                var target = s.Galaxy.GetPlanet(_ctrl.SelectedStarMapPlanetId) ?? p;
                s.Galaxy.CanTravelTo(target.PlanetId, s.Upgrades.WarpDockLevel, s.Upgrades.PlanetaryShieldLevel, out int fuel, out string reason);
                int rep = s.Trade.GetReputation(target.ControllingFaction);
                string resList = ResourceMineSystem.FormatPlanetResources(target.AvailableResources);
                int defenders = ResourceMineSystem.GetDefenderMonsterCount(target.Rarity, target.DangerLevel);
                string orbitalTag = (target.IsColonized && !target.OrbitalDefenseCleared) ? " [FROTA ORBITAL ATIVA]" : " [Órbita Livre]";
                _starMapDetailText.text = $"{target.Name} ({target.Biome}){orbitalTag} · Raridade: {ResourceMineSystem.GetRarityDisplayName(target.Rarity)} · Monstros: {defenders}\n" +
                                          $"Recursos da Mina (1–3): {resList} | Facção: {target.ControllingFaction} (Rep {rep})\nStatus: {reason}";
            }

            if (s.CurrentMode == GameModeState.OrbitalCombat && s.ActiveOrbitalBattle != null && _orbitalDetailText != null)
            {
                var ob = s.ActiveOrbitalBattle;
                int pAlive = ob.Actors.FindAll(a => a.IsPlayerFleet && a.IsAlive).Count;
                int eAlive = ob.Actors.FindAll(a => !a.IsPlayerFleet && a.IsAlive).Count;
                string phaseTxt = ob.Phase == OrbitalBattlePhase.MarshalBriefing
                    ? "MARECHAL: Configure suas naves no Hangar e inicie a simulação 3D ou pule para o resultado!"
                    : ob.Phase == OrbitalBattlePhase.Simulating3D
                        ? $"COMBATE AUTÔNOMO 3D EM ANDAMENTO ({ob.ElapsedSeconds:0.0}s)..."
                        : (ob.PlayerVictory ? "VITÓRIA ORBITAL! Pouso em terra liberado!" : "DERROTA ORBITAL! Frota recuando...");
                _orbitalDetailText.text = $"Órbita de {ob.TargetPlanetName} · Aliadas Vivas: {pAlive} vs Inimigas Vivas: {eAlive}\n" +
                                          $"Triângulo: Caça (Infantaria) > Bombardeiro (Tanque) > Artilharia (Longo Alcance) > Caça\n{phaseTxt}";
            }

            int start = Math.Max(0, s.RecentLogs.Count - 6);
            _logText.text = string.Join("\n", s.RecentLogs.GetRange(start, s.RecentLogs.Count - start));

            RefreshTileInspector();
            if (_drawerPanel.activeSelf) RefreshDrawerContent();
            if (CharacterModal != null && CharacterModal.IsOpen) CharacterModal.Refresh();
        }

        public void RefreshTileInspector()
        {
            if (_ctrl == null || _ctrl.Session == null || _tileInspectText == null) return;
            var s = _ctrl.Session;
            var t = _ctrl.HoverTile;
            var cell = s.ActiveCombatOrSurfaceGrid.PeekTile(t.X, t.Z);
            string cropInfo = cell.Crop != null && cell.Crop.HasSeed
                ? $"{cell.Crop.CropId} ({(int)(cell.Crop.GrowthProgress * 100)}%{(cell.Crop.IsWatered ? " Regada" : "")})"
                : (cell.Crop != null && cell.Crop.IsTilled ? "Solo Arado" : "Nenhum");
            string structInfo = cell.Structure != null ? cell.Structure.BuildingId : (cell.ResourceNode != Core.World.ResourceNodeType.None ? cell.ResourceNode.ToString() : "Livre");
            _tileInspectText.text = $"Quadrado ({t.X}, {t.Z}) · Altura: {cell.Height}\n" +
                                    $"Solo: {cell.Ground} | Estrutura: {structInfo}\n" +
                                    $"Cultivo: {cropInfo}\n" +
                                    $"Chunks RAM: {s.ActiveCombatOrSurfaceGrid.LoadedChunkCount} · Modificados: {s.ActiveCombatOrSurfaceGrid.ModifiedChunkCount}";
        }

        private void RefreshDrawerContent()
        {
            if (_drawerContent == null) return;
            foreach (Transform c in _drawerContent) Destroy(c.gameObject);

            var s = _ctrl.Session;
            switch (_openTab)
            {
                case HudTab.InventoryCraft:
                    var activeHero = s.PlayerSquad.Find(x => x.UnitId == _ctrl.SelectedJobsUnitId) ?? s.PlayerSquad[0];
                    _drawerTitle.text = $"Inventário ({s.Inventory.Stacks.Count}/{s.Inventory.MaxSlots}) & Equipamentos";
                    AddDrawerLabel($"Mochila Médica Nv.{s.MedicalBackpack.Tier} [{s.MedicalBackpack.UsedCount}/{s.MedicalBackpack.Capacity} itens de cura] · Alvo: {activeHero.Name}");
                    foreach (var mb in s.MedicalBackpack.StoredItems)
                    {
                        var mbDef = ItemCatalog.Get(mb.ItemId);
                        string mid = mb.ItemId;
                        CreateButton(_drawerContent, $"Usar da Mochila: {mbDef?.Name ?? mid} (×{mb.Quantity}) em {activeHero.Name}",
                            new Color(0.18f, 0.44f, 0.30f), () => _ctrl.UseMedicalItemOnUnit(activeHero.UnitId, mid));
                    }

                    AddDrawerLabel("─── Itens no Inventário ───");
                    foreach (var st in s.Inventory.Stacks)
                    {
                        var def = ItemCatalog.Get(st.ItemId);
                        AddDrawerLabel($"• {def?.Name ?? st.ItemId} [{st.Quality}] ×{st.Quantity}");
                        string sid = st.ItemId;
                        if (def != null && def.EquipSlot == EquipmentSlot.Backpack)
                        {
                            CreateButton(_drawerContent, $"  Equipar {def.Name} ({def.BackpackCapacity} itens)",
                                new Color(0.28f, 0.42f, 0.24f), () => _ctrl.EquipBackpack(sid));
                        }
                        else if (def != null && def.Category == ItemCategory.Equipment)
                        {
                            CreateButton(_drawerContent, $"  Equipar em {activeHero.Name} [{EquipmentManager.GetSlotDisplayName(def.EquipSlot)}]",
                                new Color(0.24f, 0.38f, 0.56f), () => _ctrl.EquipUnitItem(activeHero.UnitId, sid));
                        }
                        else if (def != null && def.Category == ItemCategory.Food)
                        {
                            CreateButton(_drawerContent, $"  Comer Buff ({activeHero.Name}): {def.Name}",
                                new Color(0.46f, 0.30f, 0.16f), () => _ctrl.EatFoodBuffOnUnit(activeHero.UnitId, sid));
                        }
                        else if (def != null && def.IsMedicalSupply)
                        {
                            CreateButton(_drawerContent, $"  Guardar 1x na Mochila ({s.MedicalBackpack.UsedCount}/{s.MedicalBackpack.Capacity})",
                                new Color(0.18f, 0.42f, 0.36f), () => _ctrl.StoreMedicalItem(sid, 1));
                        }
                    }
                    AddDrawerLabel("─── Receitas (Forja / Cozinha / Lab) ───");
                    foreach (var r in CraftingEngine.Recipes)
                    {
                        var resDef = ItemCatalog.Get(r.ResultItemId);
                        string recId = r.RecipeId;
                        string baseTag = r.RequiresMainBasePlanet ? " [SÓ BASE]" : "";
                        CreateButton(_drawerContent, $"Fabricar {r.ResultQuantity}x {resDef?.Name} (Nv.{r.RequiredArmoryLevel}{baseTag})",
                            r.RequiresMainBasePlanet ? new Color(0.42f, 0.26f, 0.48f) : new Color(0.20f, 0.34f, 0.48f),
                            () => _ctrl.CraftRecipe(recId));
                    }
                    break;

                case HudTab.JobsAndExp:
                    _drawerTitle.text = "Árvore de Classes · Jobs, EXP & JP";
                    foreach (var u in s.PlayerSquad)
                    {
                        string uid = u.UnitId;
                        bool sel = uid == _ctrl.SelectedJobsUnitId;
                        CreateButton(_drawerContent,
                            $"{(sel ? "▶ " : "")}{u.Name} · Nv.{u.Level} · {JobCatalog.Get(u.ActiveJob).Name}",
                            sel ? new Color(0.24f, 0.44f, 0.62f) : new Color(0.18f, 0.22f, 0.30f),
                            () => _ctrl.SelectJobsUnit(uid));
                    }

                    var unit = s.PlayerSquad.Find(x => x.UnitId == _ctrl.SelectedJobsUnitId) ?? s.PlayerSquad[0];
                    string passiveName = string.IsNullOrEmpty(unit.EquippedPassiveId)
                        ? "Nenhuma"
                        : (JobCatalog.GetSkill(unit.EquippedPassiveId)?.Name ?? unit.EquippedPassiveId);
                    AddDrawerLabel($"EXP {unit.Experience}/{ExperienceSystem.XpForNextLevel(unit.Level)} · Sub: {JobCatalog.Get(unit.SecondaryJob).Name} · Passiva: {passiveName}");
                    AddDrawerLabel($"HP {unit.CurrentHp}/{unit.MaxHp} · MP {unit.CurrentMp}/{unit.MaxMp} · ATK {unit.EffectiveAtk} · MAG (Int) {unit.EffectiveMag} · DEF {unit.EffectiveDef} · SPD {unit.EffectiveSpeed} · Crit +{(int)(unit.BonusCritChance * 100)}%");

                    AddDrawerLabel("─── Equipamentos (Armas, Armaduras & Acessórios) ───");
                    foreach (var eqSlot in EquipmentManager.CharacterArmorAndAccessorySlots)
                    {
                        string eqId = EquipmentManager.GetEquippedItemId(unit, eqSlot);
                        if (string.IsNullOrEmpty(eqId))
                        {
                            AddDrawerLabel($"  • {EquipmentManager.GetSlotDisplayName(eqSlot)}: [Vazio]");
                        }
                        else
                        {
                            var eqDef = ItemCatalog.Get(eqId);
                            EquipmentSlot capturedSlot = eqSlot;
                            CreateButton(_drawerContent, $"Desequipar {EquipmentManager.GetSlotDisplayName(eqSlot)}: {eqDef?.Name ?? eqId}",
                                new Color(0.32f, 0.28f, 0.22f), () => _ctrl.UnequipUnitSlot(unit.UnitId, capturedSlot));
                        }
                    }

                    if (unit.ActiveFoodBuffs != null && unit.ActiveFoodBuffs.Count > 0)
                    {
                        AddDrawerLabel("─── Buffs de Comida Ativos ───");
                        foreach (var fb in unit.ActiveFoodBuffs)
                            AddDrawerLabel($"  ★ {fb.Name} ({fb.RemainingCombats} combates / {fb.RemainingDays} dias)");
                    }

                    AddDrawerLabel("─── Árvore de Classes (Tier 1 → Tier 4) ───");
                    foreach (JobType jt in Enum.GetValues(typeof(JobType)))
                    {
                        var jDef = JobCatalog.Get(jt);
                        var prog = unit.GetOrCreateJobProgress(jt);
                        bool unlocked = ExperienceSystem.IsJobUnlocked(unit, jt, out string missing);
                        string badge = prog.IsMastered ? " [MESTRE]" : "";
                        string statusLine = unlocked
                            ? $"T{jDef.Tier} {jDef.Name} · Nv.{prog.JobLevel} · {prog.AvailableJp} JP{badge}"
                            : $"[BLOQ] T{jDef.Tier} {jDef.Name} — {missing}";

                        AddDrawerLabel(statusLine);
                        if (unlocked)
                        {
                            JobType capturedJob = jt;
                            if (unit.ActiveJob != jt)
                            {
                                CreateButton(_drawerContent, $"  Definir Primária: {jDef.Name}",
                                    new Color(0.24f, 0.36f, 0.56f), () => _ctrl.SwitchUnitJob(unit.UnitId, capturedJob));
                            }
                            if (unit.ActiveJob != jt && unit.SecondaryJob != jt)
                            {
                                CreateButton(_drawerContent, $"  Definir Secundária (Sub-Job): {jDef.Name}",
                                    new Color(0.28f, 0.24f, 0.48f), () => _ctrl.SetUnitSecondaryJob(unit.UnitId, capturedJob));
                            }
                        }
                    }

                    AddDrawerLabel($"─── Habilidades de {JobCatalog.Get(unit.ActiveJob).Name} & Passivas ───");
                    foreach (var sk in JobCatalog.Skills)
                    {
                        if (sk.JpCost == 0) continue;
                        if (sk.OwnerJob != unit.ActiveJob && sk.OwnerJob != unit.SecondaryJob && !unit.UnlockedSkillIds.Contains(sk.Id))
                            continue;

                        string sid = sk.Id;
                        bool learned = unit.UnlockedSkillIds.Contains(sid);
                        if (!learned)
                        {
                            CreateButton(_drawerContent, $"Aprender {sk.Name} ({JobCatalog.Get(sk.OwnerJob).Name}) — {sk.JpCost} JP",
                                new Color(0.28f, 0.34f, 0.20f), () => _ctrl.UnlockSkillForUnit(unit.UnitId, sid));
                        }
                        else if (sk.Kind == SkillKind.Passive)
                        {
                            bool equipped = unit.EquippedPassiveId == sid;
                            CreateButton(_drawerContent, equipped ? $"Passiva Equipada: {sk.Name}" : $"Equipar Passiva: {sk.Name}",
                                equipped ? new Color(0.20f, 0.48f, 0.30f) : new Color(0.26f, 0.32f, 0.42f),
                                () => _ctrl.EquipPassiveForUnit(unit.UnitId, sid));
                        }
                        else
                        {
                            AddDrawerLabel($"  ✓ {sk.Name} (MP {sk.MpCost}) — {sk.Description}");
                        }
                    }
                    break;

                case HudTab.BaseUpgrades:
                    _drawerTitle.text = "Mina Planetária, Base & Nave";
                    var activePlanet = s.ActivePlanet;
                    var mine = s.ResourceMine.GetOrCreateMine(activePlanet.PlanetId);
                    var workers = s.ResourceMine.GetWorkersOnPlanet(activePlanet.PlanetId);
                    int maxWorkers = s.ResourceMine.GetMaxWorkersForMine(mine.MineLevel);

                    AddDrawerLabel($"═══ Mina de {activePlanet.Name} (Nv.{mine.MineLevel}/5) ═══");
                    AddDrawerLabel($"Raridade: {ResourceMineSystem.GetRarityDisplayName(activePlanet.Rarity)} · Monstros Defendendo: {ResourceMineSystem.GetDefenderMonsterCount(activePlanet.Rarity, activePlanet.DangerLevel)}");
                    AddDrawerLabel($"Produz na Mina: {ResourceMineSystem.FormatPlanetResources(activePlanet.AvailableResources)}");
                    AddDrawerLabel($"Estoque Global: Metais {s.ResourceMine.Metals} | Mat. Orgânica {s.ResourceMine.OrganicMatter} | Minerais {s.ResourceMine.Minerals}");
                    AddDrawerLabel($"Mineradores Ativos no Planeta: {workers.Count}/{maxWorkers}");

                    CreateButton(_drawerContent, $"Contratar Robô Minerador ({s.ResourceMine.GetRecruitCostGold(MinerKind.Robot)}G) — Bônus Metais/Minerais",
                        new Color(0.20f, 0.42f, 0.54f), () => _ctrl.RecruitMiner(MinerKind.Robot));
                    CreateButton(_drawerContent, $"Contratar Ser Bio-Minerador ({s.ResourceMine.GetRecruitCostGold(MinerKind.Being)}G) — Bônus Mat. Orgânica/Minerais",
                        new Color(0.20f, 0.48f, 0.32f), () => _ctrl.RecruitMiner(MinerKind.Being));
                    CreateButton(_drawerContent, $"Evoluir Mina de {activePlanet.Name} [Nv.{mine.MineLevel}/5] → {200 * mine.MineLevel}G",
                        new Color(0.44f, 0.34f, 0.18f), () => _ctrl.UpgradePlanetMine());
                    CreateButton(_drawerContent, "Minerar Manualmente na Mina Agora (-2 Energia)",
                        new Color(0.36f, 0.28f, 0.46f), () => _ctrl.MineDirectlyNow());

                    foreach (var w in workers)
                    {
                        AddDrawerLabel($"  • {w.Name} ({(w.Kind == MinerKind.Robot ? "Robô" : "Ser")}) · Eficiência {(int)(w.Efficiency * 100)}%");
                    }

                    AddDrawerLabel("─── Módulos da Base & Nave ───");
                    foreach (var kv in BaseUpgradeManager.Catalog)
                    {
                        var mod = kv.Key;
                        var def = kv.Value;
                        int lv = s.Upgrades.GetLevel(mod);
                        var (gold, met, org, min) = s.Upgrades.GetNextUpgradeCost(mod);
                        CreateButton(_drawerContent, $"{def.Name} [Nv.{lv}/{def.MaxLevel}] → {gold}G + {met}M/{org}O/{min}Min",
                            new Color(0.24f, 0.34f, 0.44f), () => _ctrl.UpgradeBase(mod));
                    }
                    break;

                case HudTab.TradeAndDiplomacy:
                    var planet = s.ActivePlanet;
                    bool discount = s.Events.IsNomadMerchantActive;
                    _drawerTitle.text = $"Mercado: {planet.Name} (Rep {s.Trade.GetReputation(planet.ControllingFaction)})";
                    CreateButton(_drawerContent, $"Presente Diplomático (50G → +2 Rep {planet.ControllingFaction})",
                        new Color(0.32f, 0.24f, 0.44f), () => _ctrl.SendDiplomaticGift());

                    AddDrawerLabel("─── Comprar Sementes & Suprimentos ───");
                    string[] shopIds = { "seed_turnip", "seed_moonwheat", "seed_solarpepper", "seed_crystalberry", "item_animal_feed", "item_warp_fuel", "pot_heal" };
                    foreach (var sid in shopIds)
                    {
                        int price = s.Trade.GetBuyPrice(sid, planet, discount);
                        string itemId = sid;
                        CreateButton(_drawerContent, $"Comprar {ItemCatalog.Get(sid)?.Name} — {price}G",
                            new Color(0.18f, 0.38f, 0.28f), () => _ctrl.BuyMarketItem(itemId));
                    }

                    AddDrawerLabel("─── Vender Colheitas / Produtos / Minérios ───");
                    foreach (var st in s.Inventory.Stacks)
                    {
                        var def = ItemCatalog.Get(st.ItemId);
                        if (def == null || def.Category == ItemCategory.Seed) continue;
                        int sell = s.Trade.GetSellPrice(st.ItemId, st.Quality, planet);
                        string sid = st.ItemId;
                        var qual = st.Quality;
                        CreateButton(_drawerContent, $"Vender 1x {def.Name} [{qual}] — +{sell}G",
                            new Color(0.46f, 0.34f, 0.16f), () => _ctrl.SellMarketItem(sid, qual));
                    }

                    AddDrawerLabel("─── Contratos Comerciais ───");
                    foreach (var c in s.Trade.ActiveContracts)
                    {
                        if (c.Completed) continue;
                        string cid = c.ContractId;
                        var reqDef = ItemCatalog.Get(c.RequiredItemId);
                        CreateButton(_drawerContent, $"Entregar {c.RequiredQuantity}x {reqDef?.Name} em {c.TargetPlanetId} (+{c.RewardGold}G)",
                            new Color(0.22f, 0.40f, 0.50f), () => _ctrl.CompleteTradeContract(cid));
                    }
                    break;

                case HudTab.Animals:
                    _drawerTitle.text = $"Celeiro ({s.Livestock.Animals.Count}/{s.Livestock.MaxCapacity(s.Upgrades.BarnLevel)})";
                    CreateButton(_drawerContent, "Comprar Moowarp (220G)", new Color(0.22f, 0.40f, 0.28f), () => _ctrl.BuyAnimal(AnimalSpecies.Moowarp));
                    CreateButton(_drawerContent, "Comprar Galinha-Cristal (130G)", new Color(0.22f, 0.40f, 0.28f), () => _ctrl.BuyAnimal(AnimalSpecies.CrystalHen));
                    CreateButton(_drawerContent, "Comprar Ovelha Nebulosa (280G)", new Color(0.22f, 0.40f, 0.28f), () => _ctrl.BuyAnimal(AnimalSpecies.NebulaSheep));

                    foreach (var a in s.Livestock.Animals)
                    {
                        string aid = a.InstanceId;
                        AddDrawerLabel($"{a.Name} ({a.Species}) · Fome {a.Hunger}% · Afeição {a.Affection}% {(a.IsSick ? "[DOENTE]" : "")}");
                        CreateButton(_drawerContent, $"Alimentar / Carinho / Coletar ({a.Name})",
                            new Color(0.36f, 0.30f, 0.18f), () => _ctrl.CareAndCollectAnimal(aid));
                    }
                    break;

                case HudTab.StoryCampaign:
                    _drawerTitle.text = "Modo História · Campanha Galáctica";
                    var quest = StoryCampaignCatalog.GetCurrentQuest(s.Story);
                    if (quest == null)
                    {
                        AddDrawerLabel("★ CAMPANHA CONCLUÍDA! Você salvou o Setor Estelar!");
                        AddDrawerLabel($"Missões completas: {s.Story.CompletedQuestIds.Count} · Colheitas: {s.Story.TotalHarvests} · Vitórias: {s.Story.TotalCombatsWon}");
                        break;
                    }

                    var (qCurr, qReq, qReady) = StoryCampaignCatalog.GetObjectiveProgress(s.Story, s.GetHighestBaseUpgradeLevel());
                    AddDrawerLabel($"═══ {quest.ChapterTitle} ═══");
                    AddDrawerLabel($"{quest.SpeakerName}: \"{quest.DialogueText}\"");
                    AddDrawerLabel($"Objetivo: {quest.ObjectiveSummary} ({qCurr}/{qReq})");
                    AddDrawerLabel($"Recompensa: {quest.RewardGold}G + {quest.RewardXp} XP + {quest.RewardJp} JP");

                    if (quest.ObjectiveType == StoryObjectiveType.DefeatStoryBoss && !qReady)
                    {
                        CreateButton(_drawerContent, "Desafiar Chefe da História (Titã Ígneo)",
                            new Color(0.62f, 0.16f, 0.18f), () => _ctrl.StartStoryBossBattle());
                    }

                    if (qReady)
                    {
                        if (quest.Choices.Count > 0)
                        {
                            AddDrawerLabel("Escolha sua decisão narrativa:");
                            foreach (var ch in quest.Choices)
                            {
                                string cid = ch.ChoiceId;
                                CreateButton(_drawerContent, ch.Label, new Color(0.24f, 0.44f, 0.30f), () => _ctrl.ClaimStoryQuest(cid));
                            }
                        }
                        else
                        {
                            CreateButton(_drawerContent, "Reivindicar Recompensa & Avançar",
                                new Color(0.20f, 0.52f, 0.30f), () => _ctrl.ClaimStoryQuest());
                        }
                    }
                    else
                    {
                        AddDrawerLabel("Conclua o objetivo acima para liberar o próximo capítulo.");
                    }

                    AddDrawerLabel("─── Capítulos Concluídos ───");
                    foreach (var doneId in s.Story.CompletedQuestIds)
                        AddDrawerLabel($"  ✓ {doneId}");
                    break;

                case HudTab.PvPArena:
                    var prof = s.PvPProfile;
                    _drawerTitle.text = $"Modo PvP · {prof.RankTitle} (ELO {prof.EloRating})";
                    AddDrawerLabel($"Jogador: {prof.DisplayName} · V {prof.Wins} / D {prof.Losses} · Sequência: {prof.WinStreak}");

                    CreateButton(_drawerContent,
                        _ctrl.PvPBalancedLevel10 ? "Regras: Nv.10 Balanceado (Clique p/ Livre)" : "Regras: Nível Livre da História (Clique p/ Nv.10)",
                        new Color(0.22f, 0.30f, 0.42f), () => _ctrl.TogglePvPBalancedRules());

                    AddDrawerLabel("─── Modos de Batalha PvP ───");
                    CreateButton(_drawerContent, "Duelo Rankeado (vs Esquadrão IA Tático)",
                        new Color(0.52f, 0.18f, 0.28f), () => _ctrl.StartPvPRankedBot());
                    CreateButton(_drawerContent, "PvP Local 2 Jogadores (Hotseat Mesmo PC)",
                        new Color(0.26f, 0.34f, 0.58f), () => _ctrl.StartPvPHotseat());

                    AddDrawerLabel("─── PvP Online & Cloud (Servidor :4180) ───");
                    CreateButton(_drawerContent, "Entrar na Fila PvP Online (Matchmaking)",
                        new Color(0.18f, 0.46f, 0.36f), () => _ctrl.StartPvPOnline(""));
                    CreateButton(_drawerContent, "Criar / Entrar Sala Privada (Código: ARENA1)",
                        new Color(0.20f, 0.38f, 0.50f), () => _ctrl.StartPvPOnline("ARENA1"));
                    CreateButton(_drawerContent, "Salvar Progresso na Nuvem",
                        new Color(0.32f, 0.28f, 0.16f), () => _ctrl.OnlineClient.SaveToCloud());
                    CreateButton(_drawerContent, "Carregar Progresso da Nuvem",
                        new Color(0.26f, 0.24f, 0.18f), () => _ctrl.OnlineClient.LoadFromCloud());
                    CreateButton(_drawerContent, "Atualizar Ranking Global",
                        new Color(0.24f, 0.28f, 0.36f), () => _ctrl.OnlineClient.FetchLeaderboard());

                    if (_ctrl.CachedLeaderboard.Count > 0)
                    {
                        AddDrawerLabel("─── Top Ranking Global ───");
                        foreach (var row in _ctrl.CachedLeaderboard)
                            AddDrawerLabel($"  {row.name} · ELO {row.elo} ({row.wins}V/{row.losses}D)");
                    }
                    break;

                case HudTab.Hangar:
                    _drawerTitle.text = $"Hangar ({s.Hangar.HangarLevel}º Andar) · Pátio {s.Hangar.UsedPadSquares}/{s.Hangar.MaxPadSquares} quad.";
                    AddDrawerLabel("Limites: Caça = 1 quad. | Pesada = 3 quad. | Longa = 3 quad.");
                    AddDrawerLabel("Triângulo: Caça (Inf.) > Bombardeiro (Tanque) > Artilharia (Longo Alc.) > Caça");
                    if (s.Hangar.HangarLevel < 3)
                    {
                        int hLv = s.Hangar.HangarLevel;
                        CreateButton(_drawerContent, $"Subir p/ {hLv + 1}º Andar do Hangar ({450 * hLv}G + {18 * hLv}M/{8 * hLv}O/{14 * hLv}Min)",
                            new Color(0.46f, 0.24f, 0.56f), () => _ctrl.UpgradeHangarFloor());
                    }

                    // Construção das 3 Naves de Combate
                    foreach (CombatShipRole role in Enum.GetValues(typeof(CombatShipRole)))
                    {
                        var (met, org, min, g, secs, lbl) = HangarFleetManager.GetCombatShipBuildCost(role);
                        CombatShipRole capturedRole = role;
                        CreateButton(_drawerContent, $"Construir {lbl} ({g}G + {met}M/{org}O/{min}Min · {secs:0}s)",
                            new Color(0.18f, 0.42f, 0.56f), () => _ctrl.BuildCombatShipInHangar(capturedRole));
                    }

                    if (s.Hangar.ProductionQueue.Count > 0)
                    {
                        AddDrawerLabel("─── Fila de Construção do Hangar ───");
                        foreach (var ord in s.Hangar.ProductionQueue)
                            AddDrawerLabel($"  ⏳ {ord.ShipName}: {ord.RemainingSeconds:0.0}s restantes");
                    }

                    AddDrawerLabel("─── Naves no Hangar (Upgrades & Equipamentos) ───");
                    foreach (var ship in s.Hangar.CombatShips)
                    {
                        if (ship.IsDestroyed) continue;
                        string sid = ship.ShipId;
                        string wName = string.IsNullOrEmpty(ship.EquippedWeaponId) ? "Sem Arma" : (ItemCatalog.Get(ship.EquippedWeaponId)?.Name ?? ship.EquippedWeaponId);
                        string aName = string.IsNullOrEmpty(ship.EquippedArmorId) ? "Sem Casco" : (ItemCatalog.Get(ship.EquippedArmorId)?.Name ?? ship.EquippedArmorId);
                        string mName = string.IsNullOrEmpty(ship.EquippedModuleId) ? "Sem Módulo" : (ItemCatalog.Get(ship.EquippedModuleId)?.Name ?? ship.EquippedModuleId);

                        AddDrawerLabel($"★ {ship.Name} · {OrbitalBattleSimulation.GetRoleDisplayName(ship.Role)} [Tier {ship.UpgradeTier}/3]");
                        AddDrawerLabel($"   HP {ship.MaxHp} | ATK {ship.AttackPower} | DEF {ship.DefensePower} | SPD {ship.Speed} | [{(ship.AssignedToMarshalFleet ? "NA FROTA" : "RESERVA")}]");
                        AddDrawerLabel($"   Equip: {wName} / {aName} / {mName}");

                        CreateButton(_drawerContent, ship.AssignedToMarshalFleet ? $"  Recolher {ship.Name} p/ Reserva" : $"  Enviar {ship.Name} p/ Frota Marechal",
                            ship.AssignedToMarshalFleet ? new Color(0.24f, 0.46f, 0.30f) : new Color(0.28f, 0.30f, 0.38f),
                            () => _ctrl.ToggleMarshalShipAssignment(sid));

                        if (ship.UpgradeTier < 3)
                        {
                            var (um, uo, umin, ug) = HangarFleetManager.GetShipUpgradeCost(ship.UpgradeTier);
                            CreateButton(_drawerContent, $"  Upgrade Tier {ship.UpgradeTier + 1} ({ug}G + {um}M/{uo}O/{umin}Min)",
                                new Color(0.46f, 0.34f, 0.16f), () => _ctrl.UpgradeShipInHangar(sid));
                        }

                        // Botões para equipar partes de nave disponíveis no inventário
                        foreach (var st in s.Inventory.Stacks)
                        {
                            var pDef = ItemCatalog.Get(st.ItemId);
                            if (pDef == null || (pDef.EquipSlot != EquipmentSlot.ShipWeapon &&
                                                 pDef.EquipSlot != EquipmentSlot.ShipArmor &&
                                                 pDef.EquipSlot != EquipmentSlot.ShipModule))
                                continue;
                            string partId = st.ItemId;
                            CreateButton(_drawerContent, $"  Equipar {pDef.Name} em {ship.Name}",
                                new Color(0.22f, 0.34f, 0.48f), () => _ctrl.EquipPartOnHangarShip(sid, partId));
                        }
                    }
                    break;
            }
        }

        private void AddDrawerLabel(string text)
        {
            var go = new GameObject("Lbl", typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(_drawerContent, false);
            go.GetComponent<LayoutElement>().preferredHeight = 26f;
            var txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.fontSize = 15;
            txt.color = new Color(0.85f, 0.90f, 0.96f);
            txt.text = text;
            txt.alignment = TextAnchor.MiddleLeft;
        }

        private GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta, Color bgColor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            go.GetComponent<Image>().color = bgColor;
            return go;
        }

        private Text CreateText(Transform parent, string name, string content, int fontSize, TextAnchor align,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            var txt = go.GetComponent<Text>();
            txt.font = _font;
            txt.fontSize = fontSize;
            txt.alignment = align;
            txt.color = Color.white;
            txt.text = content;
            return txt;
        }

        private Button CreateButton(Transform parent, string label, Color bgColor, Action onClick,
            Vector2? anchorMin = null, Vector2? anchorMax = null, Vector2? offsetMin = null, Vector2? offsetMax = null)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredHeight = 34f;

            if (anchorMin.HasValue)
            {
                var rt = (RectTransform)go.transform;
                rt.anchorMin = anchorMin.Value;
                rt.anchorMax = anchorMax.Value;
                rt.offsetMin = offsetMin.Value;
                rt.offsetMax = offsetMax.Value;
            }

            go.GetComponent<Image>().color = bgColor;
            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            CreateText(go.transform, "Label", label, 15, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one,
                new Vector2(6f, 2f), new Vector2(-6f, -2f));
            return btn;
        }
    }
}
