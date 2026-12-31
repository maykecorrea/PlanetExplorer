using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI.PlanetaryConquest
{
    /// <summary>
    /// Modal AAA da Sala de Guerra de Conquista Planetária (UI Toolkit, sortingOrder 540).
    /// Exibido sempre que o jogador decide conquistar um planeta: apresenta Base ANU (Classes + Heróis Únicos,
    /// Monstros, Naves Aéreas, Coletores Warcraft), a Base Arconde defensora e seus Generais Especiais,
    /// seleção de dificuldade e disparo imediato do Modo Conquista Planetária (StarCraft + LoL + Warcraft).
    /// Zero emojis ou glifos Unicode de ícone (100% PNGs reais via CosmicUi).
    /// </summary>
    public sealed class PlanetaryConquestBriefingModalView : MonoBehaviour
    {
        public const string InputOwner = "planetary-conquest-briefing";
        public const string StylesheetPath = "UI/PlanetaryConquestModals";
        private const string IconStarPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_star";
        private const string IconClosePath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_close";
        private const string IconSobPath = "Textures/UI/GemSanctuary/icon_sob";
        private const string IconMetalPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_metal";
        private const string IconCrystalPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_crystal";
        private const string IconOrganicPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_organic";
        private const string IconDustPath = "Textures/UI/GemSanctuary/icon_stardust";
        private const string IconPlanetFallbackPath = "Textures/UI/AureaNexo/icon_aurea_planet_hub";
        private const string IconRelayPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_relay_beacon";
        private const string IconWarningPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_warning";
        private const string IconBossFallbackPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_tag_massive";

        private static GameLanguage ActiveLang => LocalizationCatalog.ActiveLanguage;

        private static string Loc(string key, string pt, string en)
        {
            var lang = ActiveLang;
            if (!string.IsNullOrEmpty(key))
            {
                string fromCat = ConquestLocalization.Get(lang, key, null, null);
                if (!string.Equals(fromCat, key, StringComparison.Ordinal))
                    return fromCat;
            }
            return LocalizationCatalog.T(pt, en, lang);
        }

        private static string LocFmt(string key, string ptFmt, string enFmt, params object[] args)
        {
            var lang = ActiveLang;
            if (!string.IsNullOrEmpty(key))
            {
                string fromCat = ConquestLocalization.Get(lang, key, null, null);
                if (!string.Equals(fromCat, key, StringComparison.Ordinal))
                    return ConquestLocalization.FormatLang(lang, key, ptFmt, enFmt, args);
            }
            return SafeFormat(LocalizationCatalog.T(ptFmt, enFmt, lang), args);
        }

        private static string LocGenText(string pt, string key = null)
        {
            if (string.IsNullOrEmpty(pt))
                return string.Empty;
            var lang = ActiveLang;
            if (!string.IsNullOrEmpty(key))
            {
                string fromCat = ConquestLocalization.Get(lang, key, null, null);
                if (!string.Equals(fromCat, key, StringComparison.Ordinal))
                    return fromCat;
            }
            return LocalizationCatalog.TranslateText(pt, lang);
        }

        private static string SafeFormat(string pattern, params object[] args)
        {
            if (string.IsNullOrEmpty(pattern) || args == null || args.Length == 0)
                return pattern ?? string.Empty;
            try { return string.Format(pattern, args); }
            catch (FormatException) { return pattern; }
        }

        private UIDocument _document;
        private PanelSettings _fallbackPanelSettings;
        private VisualElement _root;
        private GameSession _session;
        private PlanetNode _planet;
        private SquadAiDifficulty _difficulty = SquadAiDifficulty.Normal;
        private Action<string, SquadAiDifficulty> _onLaunch;
        private Action _onClose;
        private bool _isOpen;

        public bool IsOpen => _isOpen;

        public static PlanetaryConquestBriefingModalView GetOrCreate(Transform parent = null)
        {
            var existing = FindFirstObjectByType<PlanetaryConquestBriefingModalView>();
            if (existing != null) return existing;
            var go = new GameObject("PlanetaryConquestBriefingModalView");
            if (parent != null) go.transform.SetParent(parent, false);
            return go.AddComponent<PlanetaryConquestBriefingModalView>();
        }

        public void Show(GameSession session, PlanetNode planet, Action<string, SquadAiDifficulty> onLaunch, Action onClose = null)
        {
            bool wasOpen = _isOpen;
            _session = session;
            _planet = planet;
            _difficulty = SquadAiDifficulty.Normal;
            _onLaunch = onLaunch;
            _onClose = onClose;
            _isOpen = true;

            EnsureDocument();
            RebuildUi();
            _root.style.display = DisplayStyle.Flex;
            if (!wasOpen)
                UIInputBlocker.OpenModal(InputOwner);
            UIInputBlocker.RegisterPanelRoot(_root);
        }

        public void Close()
        {
            if (!_isOpen) return;
            _isOpen = false;
            if (_root != null)
            {
                _root.style.display = DisplayStyle.None;
                UIInputBlocker.UnregisterPanelRoot(_root);
            }
            UIInputBlocker.CloseModal(InputOwner);
            _onLaunch = null;
            var cb = _onClose;
            _onClose = null;
            cb?.Invoke();
        }

        private void OnDestroy()
        {
            _onLaunch = null;
            _onClose = null;
            if (_isOpen)
                UIInputBlocker.CloseModal(InputOwner);
            if (_root != null)
                UIInputBlocker.UnregisterPanelRoot(_root);
            if (_fallbackPanelSettings != null)
            {
                Destroy(_fallbackPanelSettings);
                _fallbackPanelSettings = null;
            }
        }

        private void Update()
        {
            if (!_isOpen) return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                Close();
        }

        private void EnsureDocument()
        {
            if (_document != null && _root != null) return;
            _document = gameObject.GetComponent<UIDocument>() ?? gameObject.AddComponent<UIDocument>();
            var ps = Resources.Load<PanelSettings>("UI/RuntimePanelSettings");
            if (ps == null)
            {
                ps = ScriptableObject.CreateInstance<PanelSettings>();
                var defaultTheme = Resources.Load<ThemeStyleSheet>("UI/UnityDefaultRuntimeTheme");
                if (defaultTheme != null)
                    ps.themeStyleSheet = defaultTheme;
                ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                ps.referenceResolution = new Vector2Int(1920, 1080);
                ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                ps.match = 0.5f;
                _fallbackPanelSettings = ps;
            }
            _document.panelSettings = ps;
            _document.sortingOrder = 540;
            _root = _document.rootVisualElement;
            _root.AddToClassList("pd-cosmic-skip");
            var ss = Resources.Load<StyleSheet>(StylesheetPath);
            if (ss != null && !_root.styleSheets.Contains(ss))
                _root.styleSheets.Add(ss);
        }

        private void RebuildUi()
        {
            _root.Clear();
            SquadConquestCatalog.EnsureInitialized();

            string planetId = _planet != null ? _planet.PlanetId : PlanetConquestManager.RecommendedFirstBasePlanetId;
            string planetName = _planet != null ? _planet.Name : Loc("conquest.terra_nova", "Terra Nova", "Terra Nova");
            int tier = _planet != null ? Mathf.Max(1, _planet.DangerLevel) : 1;
            var theater = _planet != null
                ? SquadPlanetTheaterCatalog.GetForPlanet(_planet)
                : SquadPlanetTheaterCatalog.GetForPlanetId(planetId, dangerLevel: tier, displayName: planetName);
            var generals = theater != null ? theater.BuildDefendingGenerals() : null;
            if (generals == null || generals.Count == 0)
                generals = SquadConquestCatalog.GetDefendingGeneralsForPlanet(planetId, tier);
            var galacticBonuses = _session != null && _session.PlanetConquest != null
                ? _session.PlanetConquest.GetGalacticConquestBonuses()
                : null;
            bool underSiege = _session != null && _session.PlanetConquest != null && _session.PlanetConquest.IsPlanetUnderSiege(planetId);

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
            frame.AddToClassList("pc-modal-frame-anu");
            frame.pickingMode = PickingMode.Ignore;
            shell.Add(frame);

            // Header
            var header = new VisualElement();
            header.AddToClassList("pc-header-bar");
            shell.Add(header);

            var hLeft = new VisualElement();
            hLeft.AddToClassList("pc-header-left");
            header.Add(hLeft);

            var kickerRow = new VisualElement();
            kickerRow.AddToClassList("pc-kicker-row");
            AddPngIcon(kickerRow, IconStarPath, 14f);
            var kicker = new Label(underSiege
                ? Loc("briefing.kicker_siege",
                    "DEFESA DE COLÔNIA | CERCO ARCONDE ATIVO",
                    "COLONY DEFENSE | ACTIVE ARCHON SIEGE")
                : Loc("briefing.kicker_conquest",
                    "CONQUISTA PLANETÁRIA | MODO STARCRAFT + LOL + WARCRAFT",
                    "PLANETARY CONQUEST | STARCRAFT + LOL + WARCRAFT"));
            kicker.AddToClassList("pc-kicker-text");
            kickerRow.Add(kicker);
            AddPngIcon(kickerRow, IconStarPath, 14f);
            hLeft.Add(kickerRow);

            string layoutLabel = theater != null
                ? FormatLayoutLabel(theater.LayoutKind)
                : Loc("briefing.layout_aurora", "Fenda de Aurora", "Aurora Rift");
            var title = new Label(underSiege
                ? LocFmt("briefing.title_defend",
                    "DEFENDER {0}  (TIER {1})  |  {2}",
                    "DEFEND {0}  (TIER {1})  |  {2}",
                    planetName.ToUpperInvariant(), tier, layoutLabel.ToUpperInvariant())
                : LocFmt("briefing.title_invade",
                    "INVASÃO DE {0}  (TIER {1})  |  {2}",
                    "INVASION OF {0}  (TIER {1})  |  {2}",
                    planetName.ToUpperInvariant(), tier, layoutLabel.ToUpperInvariant()));
            title.AddToClassList("pc-title");
            hLeft.Add(title);

            string biomeLabel = _planet != null
                ? LocFmt("briefing.biome_meta",
                    "{0} | Raridade {1} | Nível Mín. {2}",
                    "{0} | Rarity {1} | Min Lv. {2}",
                    _planet.Biome, _planet.Rarity, _planet.RequiredMinLevel)
                : Loc("briefing.frontier_sector", "Setor Frontier", "Frontier Sector");
            var sub = new Label(underSiege
                ? LocFmt("briefing.sub_defend",
                    "Expulse os Generais Arcondes em {0} para restaurar 100% dos tributos e garantir bônus de defesa | {1}",
                    "Repel the Archon Generals in {0} to restore 100% tribute and earn defense bonuses | {1}",
                    layoutLabel, biomeLabel)
                : LocFmt("briefing.sub_invade",
                    "Destrua a Cidadela Arconde em {0} para liberar o MODO BASE + Coletores Warcraft em {1} | {2}",
                    "Destroy the Archon Citadel in {0} to unlock BASE MODE + Warcraft Harvesters on {1} | {2}",
                    layoutLabel, planetName, biomeLabel));
            sub.AddToClassList("pc-subtitle");
            hLeft.Add(sub);

            var closeBtn = new Button(Close);
            closeBtn.AddToClassList("pc-close-btn");
            var closeIcon = CosmicUi.CreateInlineImageIcon(IconClosePath, 22f, "pc_close_icon");
            if (closeIcon != null) closeBtn.Add(closeIcon);
            else closeBtn.text = "X";
            header.Add(closeBtn);

            // Faixa tática do teatro com preview real do planeta (100% USS)
            var intelBar = new VisualElement();
            intelBar.AddToClassList("pc-intel-bar");
            shell.Add(intelBar);

            var previewWrap = new VisualElement();
            previewWrap.AddToClassList("pc-planet-preview-wrap");
            var previewImg = new VisualElement();
            previewImg.AddToClassList("pc-planet-preview-img");
            Texture2D planetTex = ResolvePlanetPreviewTexture(_session, _planet, planetId);
            if (planetTex != null)
            {
                previewImg.style.backgroundImage = new StyleBackground(planetTex);
            }
            else
            {
                var fbTex = Resources.Load<Texture2D>(IconPlanetFallbackPath);
                if (fbTex != null) previewImg.style.backgroundImage = new StyleBackground(fbTex);
            }
            previewWrap.Add(previewImg);
            var tierBadge = new Label(LocFmt("hud.tier_fmt", "TIER {0}", "TIER {0}", tier).ToUpperInvariant());
            tierBadge.AddToClassList("pc-planet-preview-tier");
            previewWrap.Add(tierBadge);
            intelBar.Add(previewWrap);

            var theaterInfoCol = new VisualElement();
            theaterInfoCol.AddToClassList("pc-intel-left");
            intelBar.Add(theaterInfoCol);

            var theaterNameLbl = new Label(LocFmt("briefing.theater_bar",
                "TEATRO: {0}  |  2 RELÉS TÁTICOS (+25% economia / -30% CD Orbital)",
                "THEATER: {0}  |  2 TACTICAL RELAYS (+25% economy / -30% Orbital CD)",
                layoutLabel.ToUpperInvariant()));
            theaterNameLbl.AddToClassList("pc-card-title");
            theaterNameLbl.AddToClassList("pc-intel-title");
            theaterInfoCol.Add(theaterNameLbl);

            string relayNamesText = theater != null ? FormatRelayNames(theater.RelayNamesPt) : string.Empty;
            if (!string.IsNullOrEmpty(relayNamesText))
            {
                var relayRow = new VisualElement();
                relayRow.AddToClassList("pc-kicker-row");
                relayRow.style.flexWrap = Wrap.NoWrap;
                AddPngIcon(relayRow, IconRelayPath, 13f);
                var relayLbl = new Label(LocFmt("briefing.intel_relays",
                    "Relés: {0}",
                    "Relays: {0}",
                    relayNamesText));
                relayLbl.AddToClassList("pc-intel-hazard");
                relayLbl.AddToClassList("pc-feedback-text");
                relayRow.Add(relayLbl);
                theaterInfoCol.Add(relayRow);
            }

            string bossCreepName = theater != null ? ResolveBossCreepDisplayName(theater.BossCreepId) : string.Empty;
            if (!string.IsNullOrEmpty(bossCreepName))
            {
                var bossRow = new VisualElement();
                bossRow.AddToClassList("pc-kicker-row");
                bossRow.style.flexWrap = Wrap.NoWrap;
                AddPngIcon(bossRow, ResolveBossCreepIconPath(theater.BossCreepId), 13f);
                var bossLbl = new Label(LocFmt("briefing.intel_boss",
                    "Chefe Neutro: {0}",
                    "Neutral Boss: {0}",
                    bossCreepName));
                bossLbl.AddToClassList("pc-intel-hazard");
                bossLbl.AddToClassList("pc-feedback-text");
                bossLbl.AddToClassList("pc-feedback-text--warn");
                bossRow.Add(bossLbl);
                theaterInfoCol.Add(bossRow);
            }

            bool hasHazard = theater != null && theater.HazardKind != SquadBiomeHazardKind.None;
            string hazardText = hasHazard
                ? LocFmt("briefing.hazard_active",
                    "[ALERTA DE BIOMA] {0} a cada {1:0}s (dano {2}, raio {3:0.#}m)",
                    "[BIOME HAZARD] {0} every {1:0}s (dmg {2}, radius {3:0.#}m)",
                    FormatHazardLabel(theater.HazardKind),
                    theater.HazardIntervalSeconds,
                    theater.HazardDamage,
                    theater.HazardRadius)
                : Loc("briefing.hazard_none",
                    "Clima estável — sem perigo ambiental periódico neste teatro.",
                    "Stable climate — no periodic environmental hazard in this theater.");
            var hazardRow = new VisualElement();
            hazardRow.AddToClassList("pc-kicker-row");
            hazardRow.style.flexWrap = Wrap.NoWrap;
            AddPngIcon(hazardRow, hasHazard ? IconWarningPath : IconStarPath, 13f);
            var hazardLbl = new Label(hazardText);
            hazardLbl.AddToClassList("pc-intel-hazard");
            hazardLbl.AddToClassList(hasHazard ? "pc-intel-hazard--warn" : "pc-intel-hazard--safe");
            hazardLbl.style.flexShrink = 1f;
            hazardLbl.style.marginLeft = 8f;
            hazardRow.Add(hazardLbl);
            theaterInfoCol.Add(hazardRow);

            var empireCol = new VisualElement();
            empireCol.AddToClassList("pc-intel-empire-col");
            intelBar.Add(empireCol);

            int colCount = galacticBonuses != null ? galacticBonuses.ConqueredColonyCount : 0;
            float prodPct = galacticBonuses != null ? galacticBonuses.PassiveProductionBonusPct : 0f;
            float warpPct = galacticBonuses != null ? galacticBonuses.WarpFuelDiscountPct : 0f;
            int bonusSup = galacticBonuses != null ? galacticBonuses.InitialRtsSupplyBonus : 0;

            var empireHead = new Label(LocFmt("briefing.empire_head",
                "IMPÉRIO GALÁCTICO ({0} COLÔNIAS)",
                "GALACTIC EMPIRE ({0} COLONIES)",
                colCount));
            empireHead.AddToClassList("pc-intel-empire-head");
            empireCol.Add(empireHead);

            var empireVals = new Label(LocFmt("briefing.empire_vals",
                "+{0:0}% prod  /  -{1:0}% warp  /  +{2} sup RTS inicial",
                "+{0:0}% prod  /  -{1:0}% warp  /  +{2} starting RTS supply",
                prodPct, warpPct, bonusSup));
            empireVals.AddToClassList("pc-intel-empire-vals");
            empireCol.Add(empireVals);

            // Faixa de Recompensas Esperadas da Conquista (SOB / Metal / Cristal / Orgânico / Pó de Estrela / Bônus de Colônia)
            shell.Add(BuildExpectedRewardsPanel(planetId, tier, underSiege));

            // 2 Columns: Base ANU vs Base Arconde
            var cols = new VisualElement();
            cols.AddToClassList("pc-briefing-columns");
            shell.Add(cols);

            // Left: Base ANU
            var colAnu = new VisualElement();
            colAnu.AddToClassList("pc-briefing-col");
            cols.Add(colAnu);

            var anuHead = new Label(Loc("briefing.anu_head",
                "BASE ANU | EXPEDIÇÃO SOBERANA (SEU EXÉRCITO)",
                "ANU BASE | SOVEREIGN EXPEDITION (YOUR ARMY)"));
            anuHead.AddToClassList("pc-section-heading");
            colAnu.Add(anuHead);

            var anuModulesScroll = new ScrollView(ScrollViewMode.Vertical);
            anuModulesScroll.AddToClassList("pc-scroll");
            colAnu.Add(anuModulesScroll);

            CountExtraByBranch(
                SquadFaction.Expedition,
                out int anuExtraGround,
                out int anuExtraMonsters,
                out int anuExtraShips,
                out int anuExtraAirShips,
                out int anuExtraCosmicShips);
            int anuGroundBase = SquadConquestCatalog.AnuGroundClasses.Count;
            int anuUniqueBase = SquadConquestCatalog.AnuUniqueClasses.Count;
            int anuMonsterBase = SquadConquestCatalog.AnuMonsters.Count;
            int anuShipBase = SquadConquestCatalog.AnuShips.Count;
            CountShipsByLayer(SquadConquestCatalog.AnuShips, out int anuBaseAirShips, out int anuBaseCosmicShips);
            int totalAnuMonsters = anuMonsterBase + anuExtraMonsters;
            int totalAnuShips = anuShipBase + anuExtraShips;
            int totalAnuAirShips = anuBaseAirShips + anuExtraAirShips;
            int totalAnuCosmicShips = anuBaseCosmicShips + anuExtraCosmicShips;

            AddModuleSummaryRow(anuModulesScroll,
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_citadel",
                Loc("briefing.mod_citadel_title",
                    "Cidadela ANU + Torres Evoluíveis (Nv.1 a Nv.5)",
                    "ANU Citadel + Upgradeable Towers (Lv.1 to Lv.5)"),
                Loc("briefing.mod_citadel_desc",
                    "Construída com os assets 3D de Terra Nova e Áurea-Nexo. Evolua Torres (anti-Cósmico no Nv.4!), Cidadela, Quartel, Covil, Hangar e Mina!",
                    "Built with Terra Nova & Aurea-Nexo 3D assets. Upgrade Towers (anti-Cosmic at Lv.4!), Citadel, Barracks, Den, Hangar & Mine!"));

            AddModuleSummaryRow(anuModulesScroll,
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_barracks_classes",
                LocFmt("briefing.mod_barracks_ground_title",
                    "Tropas Terrenas: {0} Classes + {1} Únicos + {2} Táticas",
                    "Ground Troops: {0} Classes + {1} Uniques + {2} Tactical",
                    anuGroundBase,
                    anuUniqueBase,
                    anuExtraGround),
                Loc("briefing.mod_barracks_ground_desc",
                    "Todas as Classes Arcanas, Heróis Únicos, infiltradores furtivos e baterias antiaéreas/antiorbitais terrestres nas 3 rotas (Topo/Meio/Baixo)!",
                    "All Arcana Classes, Unique Heroes, stealth infiltrators, and ground anti-air/anti-orbital batteries across 3 lanes!"));

            AddModuleSummaryRow(anuModulesScroll,
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_monster_den",
                LocFmt("briefing.mod_monster_title",
                    "Santuário de Monstros ANU ({0} Criaturas Aliadas)",
                    "ANU Monster Sanctuary ({0} Allied Creatures)",
                    totalAnuMonsters),
                LocFmt("briefing.mod_monster_desc_counts",
                    "{0} base + {1} táticas (Guaxinim, Vespa, Sapo, Flamingo, Guardião Micélio, Planta de Vyr, Serpe, Hidra, Titã, Garça, Vespa EMP, Purificador e Cão de Basalto) com skills reais!",
                    "{0} base + {1} tactical (Mecha-Raccoon, Sentinel Bee, Marsh Frog, Prism Flamingo, Warden, Carnivore Plant, Wyvern, Hydra, Titan, Heron, EMP Wasp, Purifier & Basalt Hound) with real skills!",
                    anuMonsterBase,
                    anuExtraMonsters));

            AddModuleSummaryRow(anuModulesScroll,
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_ship_hangar",
                LocFmt("briefing.mod_ship_title",
                    "Hangar Estelar ANU ({0} Naves Aéreas/Cósmicas)",
                    "ANU Star Hangar ({0} Air/Cosmic Ships)",
                    totalAnuShips),
                LocFmt("briefing.mod_ship_desc_counts",
                    "{0} Aéreas + {1} Cósmicas ({2} base + {3} táticas/orbitais: inclui Sonda Detectora, Porta-Drones, Dardo EMP, Caça Serafim e Corveta Gravitacional).",
                    "{0} Air + {1} Cosmic ({2} base + {3} tactical/orbital: includes Detector Probe, Drone Carrier, EMP Dart, Seraph Fighter & Gravity Corvette).",
                    totalAnuAirShips,
                    totalAnuCosmicShips,
                    anuShipBase,
                    anuExtraShips));

            AddModuleSummaryRow(anuModulesScroll,
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_harvester_mine",
                Loc("briefing.mod_worker_title",
                    "Coletores Warcraft (Rover Aranha | Hover Drone | Golem)",
                    "Warcraft Harvesters (Spider Rover | Hover Drone | Golem)"),
                Loc("briefing.mod_worker_desc",
                    "Coletam Cristais e Metais automaticamente para financiar upgrades Nv.1 a 5 da base (Matéria Orgânica é exclusiva para tropas vivas; atenção ao Upkeep 50/80!).",
                    "Automatically harvest Crystals & Metals to fund Lv.1 to Lv.5 base upgrades (Organic Matter is exclusive for living troops; watch Upkeep tiers 50/80!)."));

            // Right: Base Arconde + Defending Generals
            var colArc = new VisualElement();
            colArc.AddToClassList("pc-briefing-col");
            colArc.AddToClassList("pc-briefing-col--archon");
            cols.Add(colArc);

            var arcHead = new Label(Loc("briefing.archon_head",
                "BASE ARCONDE | FORÇA CONTRÁRIA & GENERAIS DEFENSORES",
                "ARCHON BASE | ENEMY FORCE & DEFENDING GENERALS"));
            arcHead.AddToClassList("pc-section-heading");
            colArc.Add(arcHead);

            var arcScroll = new ScrollView(ScrollViewMode.Vertical);
            arcScroll.AddToClassList("pc-scroll");
            colArc.Add(arcScroll);

            CountExtraByBranch(
                SquadFaction.Void,
                out int arcExtraGround,
                out int arcExtraMonsters,
                out int arcExtraShips,
                out int arcExtraAirShips,
                out int arcExtraCosmicShips);
            CountShipsByLayer(SquadConquestCatalog.ArchonShips, out int arcBaseAirShips, out int arcBaseCosmicShips);
            int totalArcMonsters = SquadConquestCatalog.ArchonMonsters.Count + arcExtraMonsters;
            int totalArcShips = SquadConquestCatalog.ArchonShips.Count + arcExtraShips;
            int totalArcAirShips = arcBaseAirShips + arcExtraAirShips;
            int totalArcCosmicShips = arcBaseCosmicShips + arcExtraCosmicShips;
            AddModuleSummaryRow(arcScroll,
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_citadel",
                Loc("briefing.archon_fortress_title",
                    "Fortaleza Catedral Arconde (NE)",
                    "Archon Cathedral Fortress (NE)"),
                LocFmt("briefing.archon_fortress_desc_counts",
                    "Cidadela Catedral, 4 Torres Espinho Carmesim, Cripta ({0} Terrenas exclusivas/Lote D), Fossa Abissal ({1} Monstros) e Doca Orbital ({2} Naves: {3} Aéreas / {4} Cósmicas).",
                    "Cathedral Citadel, 4 Crimson Spire Towers, Crypt ({0} Ground exclusive/Lot D), Abyss Pit ({1} Monsters), and Orbital Dock ({2} Ships: {3} Air / {4} Cosmic).",
                    arcExtraGround,
                    totalArcMonsters,
                    totalArcShips,
                    totalArcAirShips,
                    totalArcCosmicShips),
                isArchon: true);

            var genSection = new Label(LocFmt("briefing.archon_generals_head",
                "GENERAIS ARCONDE DESIGNADOS PARA {0} ({1})",
                "ARCHON GENERALS ASSIGNED TO {0} ({1})",
                planetName.ToUpperInvariant(), generals.Count));
            genSection.AddToClassList("pc-section-heading");
            arcScroll.Add(genSection);

            foreach (var gen in generals)
            {
                var card = new VisualElement();
                card.AddToClassList("pc-card");
                card.AddToClassList("pc-card--archon");
                card.AddToClassList("pc-card--full");
                arcScroll.Add(card);

                var slotFrame = new VisualElement { pickingMode = PickingMode.Ignore };
                slotFrame.AddToClassList("pc-card-slot-frame");
                slotFrame.AddToClassList("pc-card-slot-frame--archon");
                card.Add(slotFrame);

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

                string genKeyPrefix = string.IsNullOrEmpty(gen.GeneralId) ? null : "general." + gen.GeneralId;
                string gNameText = LocGenText(gen.NamePt, genKeyPrefix != null ? genKeyPrefix + ".name" : null);
                string gTitleText = LocGenText(gen.TitlePt, genKeyPrefix != null ? genKeyPrefix + ".title" : null);
                var gName = new Label($"{gNameText} — {gTitleText}");
                gName.AddToClassList("pc-card-title");
                gName.AddToClassList("pc-card-title--archon");
                body.Add(gName);

                string gRoleText = LocGenText(gen.RolePt, genKeyPrefix != null ? genKeyPrefix + ".role" : null);
                var gMeta = new Label(LocFmt("briefing.general_meta",
                    "Arquétipo: {0}  |  HP {1:0}  |  Dano {2}  |  Alcance {3:0.#}m",
                    "Archetype: {0}  |  HP {1:0}  |  DMG {2}  |  Range {3:0.#}m",
                    gRoleText,
                    gen.HeroDef.Body.MaxHp,
                    gen.HeroDef.Body.Damage,
                    gen.HeroDef.Body.AttackRange));
                gMeta.AddToClassList("pc-card-meta");
                body.Add(gMeta);

                var gLore = new Label(LocGenText(gen.LorePt, genKeyPrefix != null ? genKeyPrefix + ".lore" : null));
                gLore.AddToClassList("pc-card-desc");
                body.Add(gLore);

                var skRow = new VisualElement();
                skRow.AddToClassList("pc-skills-row");
                foreach (var ab in gen.HeroDef.Abilities)
                {
                    var chip = new VisualElement();
                    chip.AddToClassList("pc-skill-chip-row");
                    chip.AddToClassList("pc-skill-chip-row--archon");
                    AddPngIcon(chip, IconStarPath, 11f);
                    string abKey = string.IsNullOrEmpty(ab.SkillId) ? null : "skill." + ab.SkillId + ".name";
                    var chipTxt = new Label(LocGenText(ab.NamePt, abKey));
                    chipTxt.AddToClassList("pc-skill-chip-text");
                    chipTxt.AddToClassList("pc-skill-chip-text--archon");
                    chip.Add(chipTxt);
                    skRow.Add(chip);
                }
                body.Add(skRow);
            }

            // Footer: Difficulty + Launch CTA
            var footer = new VisualElement();
            footer.AddToClassList("pc-footer-bar");
            shell.Add(footer);

            var diffRow = new VisualElement();
            diffRow.AddToClassList("pc-tabs-group");
            footer.Add(diffRow);

            var diffLbl = new Label(Loc("briefing.ai_difficulty",
                "DIFICULDADE DA IA ARCONDE: ",
                "ARCHON AI DIFFICULTY: "));
            diffLbl.AddToClassList("pc-kicker");
            diffLbl.AddToClassList("pc-diff-label");
            diffRow.Add(diffLbl);

            AddDifficultyButton(diffRow, Loc("briefing.diff_easy", "FÁCIL", "EASY"), SquadAiDifficulty.Easy);
            AddDifficultyButton(diffRow, Loc("briefing.diff_normal", "NORMAL", "NORMAL"), SquadAiDifficulty.Normal);
            AddDifficultyButton(diffRow, Loc("briefing.diff_hard", "DIFÍCIL", "HARD"), SquadAiDifficulty.Hard);

            var ctaRow = new VisualElement();
            ctaRow.AddToClassList("pc-tabs-group");
            footer.Add(ctaRow);

            var cancelBtn = new Button(Close) { text = Loc("hud.cancel", "CANCELAR", "CANCEL").ToUpperInvariant() };
            cancelBtn.AddToClassList("pc-btn");
            cancelBtn.AddToClassList("pc-btn--disabled");
            cancelBtn.AddToClassList("pc-cancel-btn");
            ctaRow.Add(cancelBtn);

            var launchBtn = new Button(() =>
            {
                if (!_isOpen) return;
                var cb = _onLaunch;
                var diff = _difficulty;
                _onLaunch = null;
                try
                {
                    cb?.Invoke(planetId, diff);
                }
                finally
                {
                    if (_isOpen && _onLaunch == null)
                        Close();
                }
            })
            {
                text = underSiege
                    ? Loc("conquest.defend_colony", "DEFENDER COLÔNIA AGORA", "DEFEND COLONY NOW").ToUpperInvariant()
                    : Loc("briefing.launch_conquest", "INICIAR CONQUISTA PLANETÁRIA", "LAUNCH PLANETARY CONQUEST")
            };
            launchBtn.AddToClassList("pc-cta-launch");
            ctaRow.Add(launchBtn);
        }

        private static void CountExtraByBranch(
            SquadFaction faction,
            out int groundCount,
            out int monsterCount,
            out int shipCount,
            out int airShipCount,
            out int cosmicShipCount)
        {
            groundCount = 0;
            monsterCount = 0;
            shipCount = 0;
            airShipCount = 0;
            cosmicShipCount = 0;

            var factionExtra = faction == SquadFaction.Expedition
                ? SquadExpandedRosterCatalog.AnuTacticalUnits
                : SquadExpandedRosterCatalog.ArchonExclusiveUnits;

            CountUnitsByBranch(factionExtra, faction, ref groundCount, ref monsterCount, ref shipCount, ref airShipCount, ref cosmicShipCount);
            CountUnitsByBranch(SquadExpandedRosterCatalog.LotDVerticalCombatUnits, faction, ref groundCount, ref monsterCount, ref shipCount, ref airShipCount, ref cosmicShipCount);
        }

        private static void CountUnitsByBranch(
            IReadOnlyList<SquadUnitDef> units,
            SquadFaction faction,
            ref int groundCount,
            ref int monsterCount,
            ref int shipCount,
            ref int airShipCount,
            ref int cosmicShipCount)
        {
            if (units == null) return;
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                if (u == null || u.Faction != faction) continue;
                switch (u.Branch)
                {
                    case SquadTroopBranch.Worker:
                    case SquadTroopBranch.General:
                        break;
                    case SquadTroopBranch.Monster:
                        monsterCount++;
                        break;
                    case SquadTroopBranch.AirShip:
                        shipCount++;
                        if (u.AltitudeLayer == SquadAltitudeLayer.Cosmic) cosmicShipCount++;
                        else airShipCount++;
                        break;
                    default:
                        if (u.IsFlying || u.AltitudeLayer == SquadAltitudeLayer.Air || u.AltitudeLayer == SquadAltitudeLayer.Cosmic)
                        {
                            shipCount++;
                            if (u.AltitudeLayer == SquadAltitudeLayer.Cosmic) cosmicShipCount++;
                            else airShipCount++;
                        }
                        else
                        {
                            groundCount++;
                        }
                        break;
                }
            }
        }

        private static void CountShipsByLayer(IReadOnlyList<SquadUnitDef> ships, out int airCount, out int cosmicCount)
        {
            airCount = 0;
            cosmicCount = 0;
            if (ships == null) return;
            for (int i = 0; i < ships.Count; i++)
            {
                var u = ships[i];
                if (u == null) continue;
                if (u.AltitudeLayer == SquadAltitudeLayer.Cosmic) cosmicCount++;
                else airCount++;
            }
        }

        private static string FormatRelayNames(string[] relayNamesPt)
        {
            if (relayNamesPt == null || relayNamesPt.Length == 0)
                return string.Empty;
            var parts = new List<string>(relayNamesPt.Length);
            for (int i = 0; i < relayNamesPt.Length; i++)
            {
                string raw = relayNamesPt[i];
                if (string.IsNullOrWhiteSpace(raw)) continue;
                parts.Add(LocalizationCatalog.TranslateText(raw, ActiveLang));
            }
            return string.Join(" / ", parts);
        }

        private static string ResolveBossCreepDisplayName(string bossCreepId)
        {
            if (string.IsNullOrWhiteSpace(bossCreepId))
                return string.Empty;
            var def = SquadCatalog.Unit(bossCreepId);
            if (def != null && !string.IsNullOrWhiteSpace(def.NamePt))
                return LocGenText(def.NamePt);

            string clean = bossCreepId.Trim();
            if (clean.StartsWith("creep_", StringComparison.OrdinalIgnoreCase))
                clean = clean.Substring("creep_".Length);
            string[] words = clean.Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < words.Length; i++)
            {
                string w = words[i];
                words[i] = w.Length == 1
                    ? w.ToUpperInvariant()
                    : char.ToUpperInvariant(w[0]) + w.Substring(1);
            }
            return string.Join(" ", words);
        }

        private static string ResolveBossCreepIconPath(string bossCreepId)
        {
            if (!string.IsNullOrWhiteSpace(bossCreepId))
            {
                var def = SquadCatalog.Unit(bossCreepId);
                if (def != null && !string.IsNullOrWhiteSpace(def.PortraitPath) && Resources.Load<Texture2D>(def.PortraitPath) != null)
                    return def.PortraitPath;
            }
            return IconBossFallbackPath;
        }

        private static string FormatLayoutLabel(SquadTheaterLayoutKind layout)
        {
            switch (layout)
            {
                case SquadTheaterLayoutKind.ArquipelagoAbissal:
                    return Loc("briefing.layout_archipelago", "Arquipélago Abissal", "Abyssal Archipelago");
                case SquadTheaterLayoutKind.CaldeiraVulcanica:
                    return Loc("briefing.layout_caldera", "Caldeira Vulcânica", "Volcanic Caldera");
                case SquadTheaterLayoutKind.LabirintoPrismas:
                    return Loc("briefing.layout_prism", "Labirinto de Prismas", "Prism Labyrinth");
                case SquadTheaterLayoutKind.CanyonDunas:
                    return Loc("briefing.layout_dunes", "Cânion de Dunas", "Dune Canyon");
                case SquadTheaterLayoutKind.CidadelaEclipse:
                    return Loc("briefing.layout_eclipse", "Cidadela do Eclipse", "Eclipse Citadel");
                default:
                    return Loc("briefing.layout_aurora", "Fenda de Aurora", "Aurora Rift");
            }
        }

        private static string FormatHazardLabel(SquadBiomeHazardKind hazard)
        {
            switch (hazard)
            {
                case SquadBiomeHazardKind.MagmaPulse:
                    return Loc("briefing.hazard_magma", "Pulso de Magma", "Magma Pulse");
                case SquadBiomeHazardKind.IonicTide:
                    return Loc("briefing.hazard_ionic", "Maré Iônica (atordoamento)", "Ionic Tide (stun)");
                case SquadBiomeHazardKind.SporeStorm:
                    return Loc("briefing.hazard_spore", "Tempestade de Esporos (dreno de mana)", "Spore Storm (mana drain)");
                case SquadBiomeHazardKind.AetherFissure:
                    return Loc("briefing.hazard_aether", "Fissura de Éter (atordoamento)", "Aether Fissure (stun)");
                case SquadBiomeHazardKind.CryoStorm:
                    return Loc("briefing.hazard_cryo", "Tempestade Criogênica", "Cryo Storm");
                default:
                    return Loc("briefing.hazard_stable", "Estável", "Stable");
            }
        }

        private void AddDifficultyButton(VisualElement parent, string label, SquadAiDifficulty d)
        {
            var btn = new Button(() => { _difficulty = d; RebuildUi(); }) { text = label };
            btn.AddToClassList("pc-filter-pill");
            if (_difficulty == d) btn.AddToClassList("pc-filter-pill--active");
            parent.Add(btn);
        }

        private static void AddPngIcon(VisualElement parent, string resourcePath, float sizePx)
        {
            var icon = CosmicUi.CreateInlineImageIcon(resourcePath, sizePx, "pc_inline_icon");
            if (icon != null) parent.Add(icon);
        }

        private static Texture2D ResolvePlanetPreviewTexture(GameSession session, PlanetNode planet, string planetId)
        {
            string id = !string.IsNullOrEmpty(planetId) ? planetId : (planet != null ? planet.PlanetId : string.Empty);
            if (string.Equals(id, "planet_secret_aether", StringComparison.OrdinalIgnoreCase))
                return Resources.Load<Texture2D>("Textures/Planets/SecretPlanet/secret_planet_plasma_core");

            int visualIdx = 0;
            if (!string.IsNullOrEmpty(id))
            {
                if (string.Equals(id, "planet_confederado_galactico", StringComparison.OrdinalIgnoreCase))
                {
                    visualIdx = 27;
                }
                else if (string.Equals(id, "cosmos_planet_jupiter", StringComparison.OrdinalIgnoreCase))
                {
                    visualIdx = 26;
                }
                else if (id.StartsWith("cosmos_planet_", StringComparison.OrdinalIgnoreCase) &&
                         int.TryParse(id.Substring("cosmos_planet_".Length), out int parsedIdx))
                {
                    visualIdx = parsedIdx;
                }
                else if (session != null && session.Galaxy != null && session.Galaxy.Planets != null)
                {
                    for (int i = 0; i < session.Galaxy.Planets.Count; i++)
                    {
                        var node = session.Galaxy.Planets[i];
                        if (node != null && string.Equals(node.PlanetId, id, StringComparison.OrdinalIgnoreCase))
                        {
                            visualIdx = i + 1;
                            break;
                        }
                    }
                }
            }

            if (visualIdx <= 0 && TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(id))
                visualIdx = 1;

            if (visualIdx > 0)
            {
                var tex = SpaceUniverseStarMapView.LoadPlanetTexture(visualIdx);
                if (tex != null) return tex;
            }
            return Resources.Load<Texture2D>(IconPlanetFallbackPath);
        }

        private static (int sov, int met, int min, int org, int dust) ComputeFoundingReward(PlanetRarity rarity, int tier, bool isFirst)
        {
            int rarityBonus = rarity == PlanetRarity.Legendary ? 3 : rarity == PlanetRarity.Rare ? 2 : 1;
            int clampedTier = Mathf.Max(1, tier);
            return (
                (isFirst ? 500 : 350) + rarityBonus * 220 + clampedTier * 90,
                16 + rarityBonus * 10,
                14 + rarityBonus * 8,
                12 + rarityBonus * 8,
                45 + rarityBonus * 30
            );
        }

        private VisualElement BuildExpectedRewardsPanel(string planetId, int tier, bool underSiege)
        {
            var strip = new VisualElement();
            strip.AddToClassList("pc-rewards-strip");

            var rec = _session != null && _session.PlanetConquest != null
                ? _session.PlanetConquest.GetRecord(planetId)
                : null;
            bool isConquered = rec != null && rec.IsConquered;
            bool alreadyWon = rec != null && (rec.GroundBattleWon || rec.GroundBattlesWonCount > 0);
            bool hasPendingFounding = !isConquered;
            bool isFirst = _session == null || _session.PlanetConquest == null || !_session.PlanetConquest.HasFirstBase;
            var rarity = _planet != null ? _planet.Rarity : PlanetRarity.Common;

            int expSov;
            int expMet;
            int expMin;
            int expOrg;
            int expDust;
            string modeSub;
            string colonyBonusText;

            if (underSiege)
            {
                int colLv = rec != null ? Mathf.Max(1, rec.ColonyLevel) : 1;
                int rarityMult = rarity == PlanetRarity.Legendary ? 3 : rarity == PlanetRarity.Rare ? 2 : 1;
                float scale = 1f + (rarityMult - 1) * 0.35f + (Mathf.Max(1, tier) - 1) * 0.15f;
                expSov = Mathf.Max(260 + colLv * 140, Mathf.RoundToInt((260 + colLv * 140) * scale));
                expDust = Mathf.Max(35 + colLv * 20, Mathf.RoundToInt((35 + colLv * 20) * scale));
                expMet = Mathf.Max(6 + colLv * 4, Mathf.RoundToInt((6 + colLv * 4) * scale));
                expMin = Mathf.Max(6 + colLv * 4, Mathf.RoundToInt((6 + colLv * 4) * scale));
                expOrg = Mathf.Max(4 + colLv * 3, Mathf.RoundToInt((4 + colLv * 3) * scale));
                modeSub = Loc("briefing.rewards_sub_siege", "Defesa de cerco (tributos restaurados)", "Siege defense (tributes restored)");
                colonyBonusText = Loc("briefing.rewards_colony_restore", "100% Tributos", "100% Tributes");
            }
            else if (alreadyWon)
            {
                var rep = PlanetConquestManager.ComputeRepeatSkirmishRewards(rarity, tier);
                if (hasPendingFounding)
                {
                    var founding = ComputeFoundingReward(rarity, tier, isFirst);
                    expSov = rep.Sovereigns + founding.sov;
                    expMet = rep.Metals + founding.met;
                    expMin = rep.Minerals + founding.min;
                    expOrg = rep.Organic + founding.org;
                    expDust = rep.CrystalDust + founding.dust;
                    var (cSov, _, _, _) = PlanetConquestManager.ComputeCycleYield(_planet, 1);
                    modeSub = isFirst
                        ? Loc("briefing.rewards_sub_repeat_founding_first",
                            "Escaramuça (20%) + 1a Fundação da Base pendente",
                            "Repeat skirmish (20%) + Pending 1st Base Founding")
                        : Loc("briefing.rewards_sub_repeat_founding",
                            "Escaramuça (20%) + Fundação da Colônia pendente",
                            "Repeat skirmish (20%) + Pending Colony Founding");
                    colonyBonusText = LocFmt("briefing.rewards_colony_empire", "+4% prod · +{0} SOB/60s", "+4% prod · +{0} SOB/60s", cSov);
                }
                else
                {
                    expSov = rep.Sovereigns;
                    expMet = rep.Metals;
                    expMin = rep.Minerals;
                    expOrg = rep.Organic;
                    expDust = rep.CrystalDust;
                    modeSub = Loc("briefing.rewards_sub_repeat", "Escaramuça repetida (20%)", "Repeat skirmish (20%)");
                    var (cSov, _, _, _) = PlanetConquestManager.ComputeCycleYield(_planet, rec != null ? rec.ColonyLevel : 1);
                    colonyBonusText = LocFmt("briefing.rewards_colony_cycle", "+{0} SOB/60s", "+{0} SOB/60s", cSov);
                }
            }
            else
            {
                var bat = PlanetConquestManager.ComputeBattleRewards(rarity, tier, won: true);
                if (hasPendingFounding)
                {
                    var founding = ComputeFoundingReward(rarity, tier, isFirst);
                    expSov = bat.Sovereigns + founding.sov;
                    expMet = bat.Metals + founding.met;
                    expMin = bat.Minerals + founding.min;
                    expOrg = bat.Organic + founding.org;
                    expDust = bat.CrystalDust + founding.dust;
                    var (cSov, _, _, _) = PlanetConquestManager.ComputeCycleYield(_planet, 1);
                    modeSub = isFirst
                        ? Loc("briefing.rewards_sub_first", "Batalha + 1a Fundação da Base", "Battle + 1st Base Founding")
                        : Loc("briefing.rewards_sub_conquest", "Batalha + Fundação da Colônia", "Battle + Colony Founding");
                    colonyBonusText = LocFmt("briefing.rewards_colony_empire", "+4% prod · +{0} SOB/60s", "+4% prod · +{0} SOB/60s", cSov);
                }
                else
                {
                    expSov = bat.Sovereigns;
                    expMet = bat.Metals;
                    expMin = bat.Minerals;
                    expOrg = bat.Organic;
                    expDust = bat.CrystalDust;
                    var (cSov, _, _, _) = PlanetConquestManager.ComputeCycleYield(_planet, rec != null ? rec.ColonyLevel : 1);
                    modeSub = Loc("briefing.rewards_sub_battle_only", "Vitória em batalha", "Battle victory");
                    colonyBonusText = LocFmt("briefing.rewards_colony_cycle", "+{0} SOB/60s", "+{0} SOB/60s", cSov);
                }
            }

            var header = new VisualElement();
            header.AddToClassList("pc-rewards-header");
            var title = new Label(Loc("briefing.rewards_title", "RECOMPENSAS ESPERADAS", "EXPECTED REWARDS"));
            title.AddToClassList("pc-rewards-title");
            header.Add(title);
            var sub = new Label(modeSub);
            sub.AddToClassList("pc-rewards-sub");
            header.Add(sub);
            strip.Add(header);

            var chips = new VisualElement();
            chips.AddToClassList("pc-rewards-chips");
            AddRewardStripChip(chips, IconSobPath, $"+{expSov:N0} {Loc("res.sovereigns", "SOB", "SOB")}", "pc-reward-chip--sob");
            AddRewardStripChip(chips, IconMetalPath, $"+{expMet} {Loc("res.metals", "Metal", "Metals")}", "pc-reward-chip--metal");
            AddRewardStripChip(chips, IconCrystalPath, $"+{expMin} {Loc("res.minerals", "Cristal", "Minerals")}", "pc-reward-chip--crystal");
            AddRewardStripChip(chips, IconOrganicPath, $"+{expOrg} {Loc("res.organic", "Orgânico", "Organic")}", "pc-reward-chip--organic");
            AddRewardStripChip(chips, IconDustPath, $"+{expDust} {Loc("conquest.star_dust", "Pó de Estrela", "Star Dust")}", "pc-reward-chip--dust");
            AddRewardStripChip(chips, IconStarPath, colonyBonusText, "pc-reward-chip--colony");
            strip.Add(chips);

            return strip;
        }

        private static void AddRewardStripChip(VisualElement parent, string iconPath, string text, string modifierClass)
        {
            var chip = new VisualElement();
            chip.AddToClassList("pc-reward-chip");
            if (!string.IsNullOrEmpty(modifierClass)) chip.AddToClassList(modifierClass);
            AddPngIcon(chip, iconPath, 13f);
            var lbl = new Label(text);
            lbl.AddToClassList("pc-reward-chip-text");
            chip.Add(lbl);
            parent.Add(chip);
        }

        private static void AddModuleSummaryRow(VisualElement parent, string thumbPath, string title, string desc, bool isArchon = false)
        {
            var card = new VisualElement();
            card.AddToClassList("pc-card");
            card.AddToClassList("pc-card--full");
            card.AddToClassList("pc-card--row");
            if (isArchon) card.AddToClassList("pc-card--archon");
            parent.Add(card);

            var slotFrame = new VisualElement { pickingMode = PickingMode.Ignore };
            slotFrame.AddToClassList("pc-card-slot-frame");
            if (isArchon) slotFrame.AddToClassList("pc-card-slot-frame--archon");
            card.Add(slotFrame);

            var tw = new VisualElement();
            tw.AddToClassList("pc-card-thumb-wrap");
            tw.AddToClassList("pc-card-thumb-wrap--sm");
            if (isArchon) tw.AddToClassList("pc-card-thumb-wrap--archon");
            var img = new VisualElement();
            img.AddToClassList("pc-card-thumb");
            var tex = Resources.Load<Texture2D>(thumbPath);
            if (tex != null) img.style.backgroundImage = new StyleBackground(tex);
            tw.Add(img);
            card.Add(tw);

            var body = new VisualElement();
            body.AddToClassList("pc-card-body");
            card.Add(body);

            var lbl = new Label(title);
            lbl.AddToClassList("pc-card-title");
            if (isArchon) lbl.AddToClassList("pc-card-title--archon");
            body.Add(lbl);

            var dl = new Label(desc);
            dl.AddToClassList("pc-card-desc");
            body.Add(dl);
        }
    }
}
