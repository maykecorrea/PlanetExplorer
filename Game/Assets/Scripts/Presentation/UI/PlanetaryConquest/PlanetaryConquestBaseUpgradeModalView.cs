using System;
using System.Collections.Generic;
using PlanetDiscover.Core.SquadBattle;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI.PlanetaryConquest
{
    public enum ConquestCommandModalTab
    {
        BaseUpgrades = 0,
        GroundClasses = 1,
        MonstersAndShips = 2,
        ArchonIntel = 3
    }

    /// <summary>
    /// Modal AAA Interativo em Partida da Conquista Planetária (UI Toolkit, sortingOrder 430):
    /// - Aba 1: Upgrades da Base Nv.1->5 (Cidadela, Torres, Quartel, Santuário de Monstros, Hangar Estelar, Refinaria Warcraft).
    /// - Aba 2: 22 Classes Arcanas + 13 Heróis Únicos (com filtros, skills reais, Treinar Agora e Toggle Onda Automática LoL).
    /// - Aba 3: 9 Monstros ANU + 9 Naves Estelares Aéreas + 3 Coletores Warcraft (Treinar + Toggle Onda Automática).
    /// - Aba 4: Base Arconde & 6 Generais Especiais do Arconde (status ao vivo, retratos 2D e 4 skills cada).
    /// </summary>
    public sealed class PlanetaryConquestBaseUpgradeModalView : MonoBehaviour
    {
        public const string StylesheetPath = "UI/PlanetaryConquestModals";

        private UIDocument _document;
        private VisualElement _root;
        private SquadBattleSim _sim;
        private SquadFaction _human = SquadFaction.Expedition;
        private ConquestCommandModalTab _activeTab = ConquestCommandModalTab.BaseUpgrades;
        private string _classFilter = "ALL"; // ALL, ORDEM, EQUILIBRIO, CAOS, UNICOS
        private string _feedbackBanner = "";
        private bool _isOpen;
        private float _refreshTimer;

        public bool IsOpen => _isOpen;

        public static PlanetaryConquestBaseUpgradeModalView Create(Transform parent)
        {
            var go = new GameObject("PlanetaryConquestBaseUpgradeModalView");
            go.transform.SetParent(parent, false);
            return go.AddComponent<PlanetaryConquestBaseUpgradeModalView>();
        }

        public void Open(SquadBattleSim sim, SquadFaction human, ConquestCommandModalTab tab = ConquestCommandModalTab.BaseUpgrades)
        {
            _sim = sim;
            _human = human;
            _activeTab = tab;
            _isOpen = true;
            _feedbackBanner = "";
            EnsureDocument();
            RebuildUi();
            _root.style.display = DisplayStyle.Flex;
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            if (_root != null)
                _root.style.display = DisplayStyle.None;
        }

        private void Update()
        {
            if (!_isOpen || _sim == null) return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Close();
                return;
            }
            _refreshTimer -= Time.unscaledDeltaTime;
            if (_refreshTimer <= 0f)
            {
                _refreshTimer = 0.75f;
                RebuildUi();
            }
        }

        private void EnsureDocument()
        {
            if (_document != null && _root != null) return;
            _document = gameObject.GetComponent<UIDocument>() ?? gameObject.AddComponent<UIDocument>();
            var ps = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
            if (ps == null)
            {
                ps = ScriptableObject.CreateInstance<PanelSettings>();
                ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                ps.referenceResolution = new Vector2Int(1920, 1080);
                ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                ps.match = 0.5f;
            }
            _document.panelSettings = ps;
            _document.sortingOrder = 430;
            _root = _document.rootVisualElement;
            _root.AddToClassList("pd-cosmic-skip");
            var ss = Resources.Load<StyleSheet>(StylesheetPath);
            if (ss != null && !_root.styleSheets.Contains(ss))
                _root.styleSheets.Add(ss);
        }

        private void RebuildUi()
        {
            if (_root == null || _sim == null) return;
            _root.Clear();
            SquadConquestCatalog.EnsureInitialized();

            var p = _sim.Player(_human);

            var overlay = new VisualElement();
            overlay.AddToClassList("pc-overlay-root");
            _root.Add(overlay);

            var backdrop = new VisualElement();
            backdrop.AddToClassList("pc-war-room-backdrop");
            backdrop.pickingMode = PickingMode.Ignore;
            overlay.Add(backdrop);

            var shell = new VisualElement();
            shell.AddToClassList("pc-modal-shell");
            overlay.Add(shell);

            var frame = new VisualElement();
            frame.AddToClassList(_activeTab == ConquestCommandModalTab.ArchonIntel ? "pc-modal-frame-archon" : "pc-modal-frame-anu");
            frame.pickingMode = PickingMode.Ignore;
            shell.Add(frame);

            // Header + Resources
            var header = new VisualElement();
            header.AddToClassList("pc-header-bar");
            shell.Add(header);

            var hLeft = new VisualElement();
            hLeft.AddToClassList("pc-header-left");
            header.Add(hLeft);

            string planetTitle = string.IsNullOrEmpty(_sim.TargetPlanetName) ? "CONQUISTA PLANETÁRIA" : $"CONQUISTA DE {_sim.TargetPlanetName.ToUpperInvariant()}";
            var kicker = new Label("✦ CENTRAL TÁTICA DA BASE ANU · STARCRAFT + LOL + WARCRAFT ✦");
            kicker.AddToClassList("pc-kicker");
            hLeft.Add(kicker);

            var title = new Label(planetTitle);
            title.AddToClassList("pc-title");
            hLeft.Add(title);

            var resStrip = new VisualElement();
            resStrip.AddToClassList("pc-resources-strip");
            header.Add(resStrip);

            AddResPill(resStrip, $"◆ Cristais: {p.Minerals}", "pc-res-pill--crystal");
            AddResPill(resStrip, $"⬢ Metal: {p.Metals}", "pc-res-pill--metal");
            AddResPill(resStrip, $"⚑ Suprimento: {p.SupplyUsed}/{p.SupplyCap}", "pc-res-pill--supply");
            AddResPill(resStrip, $"🌊 Onda #{p.WaveConfig.WavesDispatched + 1} em {Mathf.CeilToInt(Mathf.Max(0f, p.WaveConfig.WaveTimer))}s", null);

            var closeBtn = new Button(Close) { text = "✕" };
            closeBtn.AddToClassList("pc-close-btn");
            resStrip.Add(closeBtn);

            // Navigation Tabs + Lane Focus Bar
            var tabsRow = new VisualElement();
            tabsRow.AddToClassList("pc-tabs-row");
            shell.Add(tabsRow);

            var tabsGroup = new VisualElement();
            tabsGroup.AddToClassList("pc-tabs-group");
            tabsRow.Add(tabsGroup);

            AddTabBtn(tabsGroup, "UPGRADES DA BASE (Nv.1→5)", ConquestCommandModalTab.BaseUpgrades);
            AddTabBtn(tabsGroup, $"22 CLASSES + 13 ÚNICOS ({SquadConquestCatalog.AnuGroundClasses.Count + SquadConquestCatalog.AnuUniqueClasses.Count})", ConquestCommandModalTab.GroundClasses);
            AddTabBtn(tabsGroup, $"MONSTROS, NAVES & COLETORES ({SquadConquestCatalog.AnuMonsters.Count + SquadConquestCatalog.AnuShips.Count + 3})", ConquestCommandModalTab.MonstersAndShips);
            AddTabBtn(tabsGroup, "BASE ARCONDE & 6 GENERAIS", ConquestCommandModalTab.ArchonIntel, archonStyle: true);

            // Lane Focus Quick Controls (LoL Top / Mid / Bot / Todas)
            var laneGroup = new VisualElement();
            laneGroup.AddToClassList("pc-tabs-group");
            tabsRow.Add(laneGroup);

            AddLaneBtn(laneGroup, "3 ROTAS", SquadLaneId.All);
            AddLaneBtn(laneGroup, "TOPO", SquadLaneId.Top);
            AddLaneBtn(laneGroup, "MEIO", SquadLaneId.Mid);
            AddLaneBtn(laneGroup, "BAIXO", SquadLaneId.Bot);

            if (!string.IsNullOrEmpty(_feedbackBanner))
            {
                var fb = new Label(_feedbackBanner);
                fb.AddToClassList("pc-status-banner");
                shell.Add(fb);
            }

            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("pc-scroll");
            shell.Add(scroll);

            switch (_activeTab)
            {
                case ConquestCommandModalTab.BaseUpgrades:
                    BuildBaseUpgradesTab(scroll, p);
                    break;
                case ConquestCommandModalTab.GroundClasses:
                    BuildGroundClassesTab(scroll, p);
                    break;
                case ConquestCommandModalTab.MonstersAndShips:
                    BuildMonstersAndShipsTab(scroll, p);
                    break;
                case ConquestCommandModalTab.ArchonIntel:
                    BuildArchonIntelTab(scroll);
                    break;
            }
        }

        // ── ABA 1: UPGRADES DA BASE Nv.1 → Nv.5 ────────────────────────────

        private void BuildBaseUpgradesTab(VisualElement parent, SquadPlayerState p)
        {
            var grid = new VisualElement();
            grid.AddToClassList("pc-grid-2");
            parent.Add(grid);

            var branches = new (SquadStructureBranch br, string title, string thumb, string summary)[]
            {
                (SquadStructureBranch.Citadel, "CIDADELA ANU (Bastião Central)", "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_citadel",
                    "Eleva HP e Armadura da Cidadela e desbloqueia níveis mais altos para todas as outras estruturas."),
                (SquadStructureBranch.Tower, "TORRES DE DEFESA (3 Rotas)", "Textures/UI/PlanetaryConquest/Modules/icon_mod_tower_upgrade",
                    "Aumenta Dano, Alcance, Cadência de Tiro e ativa Dano em Área (Splash) a partir do Nv.3!"),
                (SquadStructureBranch.GroundBarracks, "QUARTEL DAS 22 CLASSES + ÚNICOS", "Textures/UI/PlanetaryConquest/Modules/icon_mod_barracks_classes",
                    "Desbloqueia Classes Arcanas de tiers mais altos + Heróis Únicos e fortalece as ondas terrenas (+18% HP/Dano por nível)."),
                (SquadStructureBranch.MonsterDen, "SANTUÁRIO DE MONSTROS ANU", "Textures/UI/PlanetaryConquest/Modules/icon_mod_monster_den",
                    "Desbloqueia criaturas poderosas (Lobo Magma, Serpe, Guardião Cristal, Dragão Mecânico) para treino e ondas automáticas."),
                (SquadStructureBranch.ShipHangar, "HANGAR ESTELAR (NAVES AÉREAS)", "Textures/UI/PlanetaryConquest/Modules/icon_mod_ship_hangar",
                    "Desbloqueia Caças, Fragatas, Cruzadores e o Colosso Leviatã ANU para bombardeio aéreo sobre as rotas!"),
                (SquadStructureBranch.MineRefinery, "REFINARIA & COLETORES WARCRAFT", "Textures/UI/PlanetaryConquest/Modules/icon_mod_harvester_mine",
                    "Aumenta a carga carregada e velocidade de viagem dos Rovers Aranha, Hover Drones e Golens Coletores!")
            };

            foreach (var item in branches)
            {
                int lv = p.GetStructureLevel(item.br);
                bool max = lv >= SquadStructureUpgradeRules.MaxLevel;
                var upSpec = SquadStructureUpgradeRules.GetUpgradeSpec(p, item.br);
                int cMin = upSpec.CostMinerals;
                int cMet = upSpec.CostMetals;
                var canRes = _sim.CanUpgradeStructure(_human, item.br);

                var card = new VisualElement();
                card.AddToClassList("pc-card");
                card.AddToClassList("pc-card--upgrade");
                grid.Add(card);

                var tw = new VisualElement();
                tw.AddToClassList("pc-card-thumb-wrap");
                var img = new VisualElement();
                img.AddToClassList("pc-card-thumb");
                var tex = Resources.Load<Texture2D>(item.thumb);
                if (tex != null) img.style.backgroundImage = new StyleBackground(tex);
                tw.Add(img);
                card.Add(tw);

                var body = new VisualElement();
                body.AddToClassList("pc-card-body");
                card.Add(body);

                var lbl = new Label($"{item.title}  [Nv.{lv}/{SquadStructureUpgradeRules.MaxLevel}]");
                lbl.AddToClassList("pc-card-title");
                body.Add(lbl);

                var pips = new VisualElement();
                pips.AddToClassList("pc-pips-row");
                for (int i = 1; i <= SquadStructureUpgradeRules.MaxLevel; i++)
                {
                    var pip = new VisualElement();
                    pip.AddToClassList("pc-pip");
                    if (i <= lv) pip.AddToClassList("pc-pip--filled");
                    pips.Add(pip);
                }
                body.Add(pips);

                var desc = new Label(item.summary);
                desc.AddToClassList("pc-card-desc");
                body.Add(desc);

                var stat = new Label(FormatBranchBonusLine(item.br, lv));
                stat.AddToClassList("pc-card-meta");
                body.Add(stat);

                var actions = new VisualElement();
                actions.AddToClassList("pc-actions-row");
                body.Add(actions);

                var branchLocal = item.br;
                string btnText = max
                    ? "★ NÍVEL MÁXIMO ATINGIDO"
                    : $"▲ EVOLUIR Nv.{lv} → Nv.{lv + 1}  (◆{cMin}  ⬢{cMet})";
                var btn = new Button(() =>
                {
                    var res = _sim.TryUpgradeStructure(_human, branchLocal);
                    _feedbackBanner = res == SquadCommandResult.Ok
                        ? $"✦ {item.title} evoluído para Nível {_sim.Player(_human).GetStructureLevel(branchLocal)}!"
                        : $"⚠ {SquadCommandResultText.Pt(res)}";
                    RebuildUi();
                })
                { text = btnText };
                btn.AddToClassList("pc-btn");
                btn.AddToClassList(canRes == SquadCommandResult.Ok ? "pc-btn--gold" : "pc-btn--disabled");
                btn.SetEnabled(canRes == SquadCommandResult.Ok);
                actions.Add(btn);
            }
        }

        private static string FormatBranchBonusLine(SquadStructureBranch br, int lv)
        {
            switch (br)
            {
                case SquadStructureBranch.Tower:
                    return $"Atual: Dano x{SquadStructureUpgradeRules.TowerDamageMultiplier(lv):0.00} · +{SquadStructureUpgradeRules.TowerRangeBonus(lv):0.#}m alcance · Splash {SquadStructureUpgradeRules.TowerSplashRadius(lv):0.#}m";
                case SquadStructureBranch.MineRefinery:
                    return $"Atual: +{SquadStructureUpgradeRules.HarvesterCarryBonus(lv)} carga/viagem · Velocidade x{SquadStructureUpgradeRules.HarvesterSpeedMultiplier(lv):0.00}";
                case SquadStructureBranch.Citadel:
                    return $"Atual: HP Estruturas x{SquadStructureUpgradeRules.BuildingHpMultiplier(lv):0.00} · +{SquadStructureUpgradeRules.BuildingArmorBonus(lv):0} Armadura";
                default:
                    return $"Atual: Tropas do Ramo +{(SquadStructureUpgradeRules.TroopWaveStatScale(lv) - 1f) * 100f:0}% HP/Dano · Desbloqueia Tier {lv}";
            }
        }

        // ── ABA 2: 22 CLASSES ARCANAS + 13 HERÓIS ÚNICOS ───────────────────

        private void BuildGroundClassesTab(VisualElement parent, SquadPlayerState p)
        {
            var filterRow = new VisualElement();
            filterRow.AddToClassList("pc-filter-row");
            parent.Add(filterRow);

            AddFilterBtn(filterRow, "TODAS (35)", "ALL");
            AddFilterBtn(filterRow, "ORDEM", "ORDEM");
            AddFilterBtn(filterRow, "EQUILÍBRIO", "EQUILIBRIO");
            AddFilterBtn(filterRow, "CAOS", "CAOS");
            AddFilterBtn(filterRow, "HERÓIS ÚNICOS (13)", "UNICOS");

            int barracksLv = p.GetStructureLevel(SquadStructureBranch.GroundBarracks);
            var barracks = FindPlayerBuilding(SquadStructureBranch.GroundBarracks);

            var list = new List<SquadUnitDef>();
            if (_classFilter != "UNICOS")
            {
                foreach (var u in SquadConquestCatalog.AnuGroundClasses)
                {
                    if (_classFilter == "ALL" || MatchesAlignment(u, _classFilter))
                        list.Add(u);
                }
            }
            if (_classFilter == "ALL" || _classFilter == "UNICOS")
            {
                list.AddRange(SquadConquestCatalog.AnuUniqueClasses);
            }

            var grid = new VisualElement();
            grid.AddToClassList("pc-grid-3");
            parent.Add(grid);

            foreach (var u in list)
            {
                BuildTroopCard(grid, u, barracks, barracksLv, p.WaveConfig.GroundLineup);
            }
        }

        private static bool MatchesAlignment(SquadUnitDef u, string filter)
        {
            string d = (u.DescriptionPt ?? "").ToUpperInvariant();
            if (filter == "ORDEM") return d.Contains("ORDEM");
            if (filter == "EQUILIBRIO") return d.Contains("EQUILÍBRIO") || d.Contains("EQUILIBRIO");
            if (filter == "CAOS") return d.Contains("CAOS");
            return true;
        }

        // ── ABA 3: MONSTROS, NAVES AÉREAS & COLETORES WARCRAFT ─────────────

        private void BuildMonstersAndShipsTab(VisualElement parent, SquadPlayerState p)
        {
            // 1) Monstros Aliados ANU
            var monHead = new Label($"SANTUÁRIO DE MONSTROS ANU ({SquadConquestCatalog.AnuMonsters.Count} CRIATURAS COM SKILLS REAIS)");
            monHead.AddToClassList("pc-section-heading");
            parent.Add(monHead);

            int monLv = p.GetStructureLevel(SquadStructureBranch.MonsterDen);
            var monDen = FindPlayerBuilding(SquadStructureBranch.MonsterDen);
            var monGrid = new VisualElement();
            monGrid.AddToClassList("pc-grid-3");
            parent.Add(monGrid);
            foreach (var m in SquadConquestCatalog.AnuMonsters)
                BuildTroopCard(monGrid, m, monDen, monLv, p.WaveConfig.MonsterLineup);

            // 2) Naves Aéreas ANU
            var shipHead = new Label($"HANGAR ESTELAR ANU ({SquadConquestCatalog.AnuShips.Count} NAVES AÉREAS — SOBREVOAM OBSTÁCULOS)");
            shipHead.AddToClassList("pc-section-heading");
            parent.Add(shipHead);

            int shipLv = p.GetStructureLevel(SquadStructureBranch.ShipHangar);
            var hangar = FindPlayerBuilding(SquadStructureBranch.ShipHangar);
            var shipGrid = new VisualElement();
            shipGrid.AddToClassList("pc-grid-3");
            parent.Add(shipGrid);
            foreach (var s in SquadConquestCatalog.AnuShips)
                BuildTroopCard(shipGrid, s, hangar, shipLv, p.WaveConfig.ShipLineup);

            // 3) Coletores Warcraft
            var workHead = new Label("COLETORES WARCRAFT (ROVER ARANHA · HOVER DRONE · GOLEM INDÍGENA)");
            workHead.AddToClassList("pc-section-heading");
            parent.Add(workHead);

            var main = FindPlayerBuilding(SquadStructureBranch.Citadel);
            int refLv = p.GetStructureLevel(SquadStructureBranch.MineRefinery);
            var wGrid = new VisualElement();
            wGrid.AddToClassList("pc-grid-3");
            parent.Add(wGrid);
            var workerIds = new[] { SquadCatalog.ExpWorker, SquadConquestCatalog.ExpWorkerDrone, SquadConquestCatalog.ExpWorkerGolem };
            foreach (var wid in workerIds)
            {
                var wd = SquadCatalog.Unit(wid);
                if (wd != null) BuildTroopCard(wGrid, wd, main, refLv, null);
            }
        }

        private void BuildTroopCard(VisualElement parent, SquadUnitDef u, SquadEntity spawner, int structureLv, List<string> waveLineup)
        {
            var card = new VisualElement();
            card.AddToClassList("pc-card");
            card.AddToClassList("pc-card--troop");
            parent.Add(card);

            var top = new VisualElement();
            top.style.flexDirection = FlexDirection.Row;
            card.Add(top);

            var tw = new VisualElement();
            tw.AddToClassList("pc-card-thumb-wrap");
            tw.AddToClassList("pc-card-thumb-wrap--sm");
            var img = new VisualElement();
            img.AddToClassList("pc-card-thumb");
            var tex = !string.IsNullOrEmpty(u.ThumbnailPath) ? Resources.Load<Texture2D>(u.ThumbnailPath) : null;
            if (tex != null) img.style.backgroundImage = new StyleBackground(tex);
            tw.Add(img);
            top.Add(tw);

            var info = new VisualElement();
            info.AddToClassList("pc-card-body");
            top.Add(info);

            string flyTag = u.IsFlying ? " ✈ AÉREA" : "";
            var nameLbl = new Label(u.NamePt + flyTag);
            nameLbl.AddToClassList("pc-card-title");
            info.Add(nameLbl);

            var meta = new Label($"HP {u.MaxHp:0} · DMG {u.Damage} · Alc {u.AttackRange:0.#}m · ◆{u.CostMinerals} ⬢{u.CostMetals} · Nv.{u.RequiredStructureLevel}+");
            meta.AddToClassList("pc-card-meta");
            info.Add(meta);

            var desc = new Label(u.DescriptionPt);
            desc.AddToClassList("pc-card-desc");
            card.Add(desc);

            if (u.UnitAbilities != null && u.UnitAbilities.Length > 0)
            {
                var skRow = new VisualElement();
                skRow.AddToClassList("pc-skills-row");
                foreach (var ab in u.UnitAbilities)
                {
                    var chip = new Label($"✦ {ab.NamePt}");
                    chip.AddToClassList("pc-skill-chip");
                    skRow.Add(chip);
                }
                card.Add(skRow);
            }

            bool unlocked = structureLv >= u.RequiredStructureLevel;
            var actRow = new VisualElement();
            actRow.AddToClassList("pc-actions-row");
            card.Add(actRow);

            var uidLocal = u.Id;
            var canTrain = spawner != null ? _sim.CanTrain(spawner, uidLocal) : SquadCommandResult.RequiresBuilding;
            var trainBtn = new Button(() =>
            {
                if (spawner == null)
                {
                    _feedbackBanner = "⚠ Estrutura produtora não encontrada ou em construção!";
                }
                else
                {
                    var res = _sim.TryTrain(spawner, uidLocal);
                    _feedbackBanner = res == SquadCommandResult.Ok
                        ? $"✦ {u.NamePt} adicionado à fila de produção!"
                        : $"⚠ {SquadCommandResultText.Pt(res)}";
                }
                RebuildUi();
            })
            {
                text = !unlocked ? $"🔒 Requer Nv.{u.RequiredStructureLevel}" : "TREINAR AGORA"
            };
            trainBtn.AddToClassList("pc-btn");
            trainBtn.AddToClassList(canTrain == SquadCommandResult.Ok ? "pc-btn--cyan" : "pc-btn--disabled");
            trainBtn.SetEnabled(canTrain == SquadCommandResult.Ok);
            actRow.Add(trainBtn);

            if (waveLineup != null)
            {
                bool inWave = waveLineup.Contains(uidLocal);
                var waveBtn = new Button(() =>
                {
                    if (waveLineup.Contains(uidLocal))
                    {
                        if (waveLineup.Count > 1) waveLineup.Remove(uidLocal);
                        _feedbackBanner = $"{u.NamePt} removido da escalação automática de ondas LoL.";
                    }
                    else
                    {
                        waveLineup.Add(uidLocal);
                        _feedbackBanner = $"✦ {u.NamePt} ativado nas ondas automáticas das 3 rotas!";
                    }
                    RebuildUi();
                })
                {
                    text = inWave ? "✓ NA ONDA AUTO" : "+ ONDA AUTO"
                };
                waveBtn.AddToClassList("pc-btn");
                waveBtn.AddToClassList(!unlocked ? "pc-btn--disabled" : (inWave ? "pc-btn--emerald" : "pc-btn--gold"));
                waveBtn.SetEnabled(unlocked);
                actRow.Add(waveBtn);
            }
        }

        // ── ABA 4: BASE ARCONDE & 6 GENERAIS ESPECIAIS ──────────────────────

        private void BuildArchonIntelTab(VisualElement parent)
        {
            var enemy = _human == SquadFaction.Expedition ? SquadFaction.Void : SquadFaction.Expedition;
            var ep = _sim.Player(enemy);

            SquadEntity citadel = null;
            int enemyTowers = 0;
            foreach (var e in _sim.Entities)
            {
                if (!e.Alive || e.Faction != enemy || !e.IsBuilding) continue;
                if (e.Building.IsMain) citadel = e;
                if (e.Building.StructureBranch == SquadStructureBranch.Tower) enemyTowers++;
            }

            string citStatus = citadel != null
                ? $"CIDADELA CATEDRAL ARCONDE: {Mathf.CeilToInt(citadel.Hp)}/{Mathf.CeilToInt(citadel.MaxHp)} HP (Nv.{ep.GetStructureLevel(SquadStructureBranch.Citadel)})  ·  Torres Espinho Ativas: {enemyTowers} (Nv.{ep.GetStructureLevel(SquadStructureBranch.Tower)})  ·  Ondas Arconde: #{ep.WaveConfig.WavesDispatched}"
                : "CIDADELA ARCONDE DESTRUÍDA!";
            var banner = new Label(citStatus);
            banner.AddToClassList("pc-status-banner");
            banner.style.borderLeftColor = banner.style.borderRightColor = banner.style.borderTopColor = banner.style.borderBottomColor = new Color(0.95f, 0.28f, 0.48f, 0.85f);
            parent.Add(banner);

            var genHead = new Label($"GENERAIS ESPECIAIS DO IMPÉRIO ARCONDE ({SquadConquestCatalog.ArchonGenerals.Count} COMANDANTES)");
            genHead.AddToClassList("pc-section-heading");
            parent.Add(genHead);

            var grid = new VisualElement();
            grid.AddToClassList("pc-grid-2");
            parent.Add(grid);

            foreach (var gen in SquadConquestCatalog.ArchonGenerals)
            {
                SquadEntity live = null;
                foreach (var e in _sim.Entities)
                {
                    if (e.IsHero && e.Faction == enemy && e.Hero != null && e.Hero.HeroId == gen.GeneralId)
                    {
                        live = e;
                        break;
                    }
                }

                var card = new VisualElement();
                card.AddToClassList("pc-card");
                card.AddToClassList("pc-card--archon");
                grid.Add(card);

                var tw = new VisualElement();
                tw.AddToClassList("pc-card-thumb-wrap");
                tw.AddToClassList("pc-card-thumb-wrap--archon");
                var img = new VisualElement();
                img.AddToClassList("pc-card-thumb");
                var tex = Resources.Load<Texture2D>(gen.PortraitPath);
                if (tex != null) img.style.backgroundImage = new StyleBackground(tex);
                tw.Add(img);
                card.Add(tw);

                var body = new VisualElement();
                body.AddToClassList("pc-card-body");
                card.Add(body);

                var title = new Label($"{gen.NamePt} — {gen.TitlePt}");
                title.AddToClassList("pc-card-title");
                title.AddToClassList("pc-card-title--archon");
                body.Add(title);

                string liveTag = live == null
                    ? "RESERVA IMPERIAL (Outro Planeta)"
                    : live.HeroDead
                        ? $"ABATIDO · Renasce no Altar em {Mathf.CeilToInt(live.ReviveTimer)}s"
                        : $"EM CAMPO (Nv.{live.Level}) · HP {Mathf.CeilToInt(live.Hp)}/{Mathf.CeilToInt(live.MaxHp)}";
                var meta = new Label($"{gen.ArchetypePt}  ·  {liveTag}");
                meta.AddToClassList("pc-card-meta");
                body.Add(meta);

                var lore = new Label(gen.LorePt);
                lore.AddToClassList("pc-card-desc");
                body.Add(lore);

                var skRow = new VisualElement();
                skRow.AddToClassList("pc-skills-row");
                foreach (var ab in gen.HeroDef.Abilities)
                {
                    var chip = new Label($"✦ {ab.NamePt}");
                    chip.AddToClassList("pc-skill-chip");
                    chip.AddToClassList("pc-skill-chip--archon");
                    skRow.Add(chip);
                }
                body.Add(skRow);
            }
        }

        // ── Helpers ────────────────────────────────────────────────────────

        private SquadEntity FindPlayerBuilding(SquadStructureBranch branch)
        {
            foreach (var e in _sim.Entities)
                if (e.IsCompleteBuilding && e.Faction == _human && e.Building.StructureBranch == branch)
                    return e;
            return null;
        }

        private static void AddResPill(VisualElement parent, string text, string modifierClass)
        {
            var lbl = new Label(text);
            lbl.AddToClassList("pc-res-pill");
            if (!string.IsNullOrEmpty(modifierClass)) lbl.AddToClassList(modifierClass);
            parent.Add(lbl);
        }

        private void AddTabBtn(VisualElement parent, string label, ConquestCommandModalTab tab, bool archonStyle = false)
        {
            var b = new Button(() => { _activeTab = tab; RebuildUi(); }) { text = label };
            b.AddToClassList("pc-tab-btn");
            if (_activeTab == tab) b.AddToClassList(archonStyle ? "pc-tab-btn--archon-active" : "pc-tab-btn--active");
            parent.Add(b);
        }

        private void AddFilterBtn(VisualElement parent, string label, string filter)
        {
            var b = new Button(() => { _classFilter = filter; RebuildUi(); }) { text = label };
            b.AddToClassList("pc-filter-pill");
            if (_classFilter == filter) b.AddToClassList("pc-filter-pill--active");
            parent.Add(b);
        }

        private void AddLaneBtn(VisualElement parent, string label, SquadLaneId lane)
        {
            var cfg = _sim.Player(_human).WaveConfig;
            var b = new Button(() =>
            {
                cfg.FocusLane = lane;
                _feedbackBanner = lane == SquadLaneId.All
                    ? "✦ Ondas automáticas divididas nas 3 rotas (Topo, Meio e Baixo)."
                    : $"✦ Foco total de ondas concentrado na rota: {label}!";
                RebuildUi();
            })
            { text = label };
            b.AddToClassList("pc-filter-pill");
            if (cfg.FocusLane == lane) b.AddToClassList("pc-filter-pill--active");
            parent.Add(b);
        }
    }
}
