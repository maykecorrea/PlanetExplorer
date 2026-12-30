using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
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

        private static bool IsEnglish => GameSettingsManager.CurrentLanguage == GameLanguage.EN;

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
            var cb = _onClose;
            _onClose = null;
            cb?.Invoke();
        }

        private void OnDestroy()
        {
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
            bool en = IsEnglish;

            string planetId = _planet != null ? _planet.PlanetId : PlanetConquestManager.RecommendedFirstBasePlanetId;
            string planetName = _planet != null ? _planet.Name : "Terra Nova";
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
                ? (en ? "COLONY DEFENSE | ACTIVE ARCHON SIEGE" : "DEFESA DE COLÔNIA | CERCO ARCONDE ATIVO")
                : (en ? "PLANETARY CONQUEST | STARCRAFT + LOL + WARCRAFT" : "CONQUISTA PLANETÁRIA | MODO STARCRAFT + LOL + WARCRAFT"));
            kicker.AddToClassList("pc-kicker-text");
            kickerRow.Add(kicker);
            AddPngIcon(kickerRow, IconStarPath, 14f);
            hLeft.Add(kickerRow);

            string layoutLabel = theater != null ? FormatLayoutLabel(theater.LayoutKind, en) : (en ? "Aurora Rift" : "Fenda de Aurora");
            var title = new Label(underSiege
                ? (en ? $"DEFEND {planetName.ToUpperInvariant()}  (TIER {tier})  |  {layoutLabel.ToUpperInvariant()}" : $"DEFENDER {planetName.ToUpperInvariant()}  (TIER {tier})  |  {layoutLabel.ToUpperInvariant()}")
                : (en ? $"INVASION OF {planetName.ToUpperInvariant()}  (TIER {tier})  |  {layoutLabel.ToUpperInvariant()}" : $"INVASÃO DE {planetName.ToUpperInvariant()}  (TIER {tier})  |  {layoutLabel.ToUpperInvariant()}"));
            title.AddToClassList("pc-title");
            hLeft.Add(title);

            string biomeLabel = _planet != null
                ? (en ? $"{_planet.Biome} | Rarity {_planet.Rarity} | Min Lv. {_planet.RequiredMinLevel}" : $"{_planet.Biome} | Raridade {_planet.Rarity} | Nível Mín. {_planet.RequiredMinLevel}")
                : (en ? "Frontier Sector" : "Setor Frontier");
            var sub = new Label(underSiege
                ? (en ? $"Repel the Archon Generals in {layoutLabel} to restore 100% tribute and earn defense bonuses | {biomeLabel}" : $"Expulse os Generais Arcondes em {layoutLabel} para restaurar 100% dos tributos e garantir bônus de defesa | {biomeLabel}")
                : (en ? $"Destroy the Archon Citadel in {layoutLabel} to unlock BASE MODE + Warcraft Harvesters on {planetName} | {biomeLabel}" : $"Destrua a Cidadela Arconde em {layoutLabel} para liberar o MODO BASE + Coletores Warcraft em {planetName} | {biomeLabel}"));
            sub.AddToClassList("pc-subtitle");
            hLeft.Add(sub);

            var closeBtn = new Button(Close);
            closeBtn.AddToClassList("pc-close-btn");
            var closeIcon = CosmicUi.CreateInlineImageIcon(IconClosePath, 22f, "pc_close_icon");
            if (closeIcon != null) closeBtn.Add(closeIcon);
            else closeBtn.text = "X";
            header.Add(closeBtn);

            // Faixa tática do teatro (100% USS)
            var intelBar = new VisualElement();
            intelBar.AddToClassList("pc-intel-bar");
            shell.Add(intelBar);

            var theaterInfoCol = new VisualElement();
            theaterInfoCol.AddToClassList("pc-intel-left");
            intelBar.Add(theaterInfoCol);

            var theaterNameLbl = new Label(en
                ? $"THEATER: {layoutLabel.ToUpperInvariant()}  |  2 TACTICAL RELAYS (+25% economy / -30% Orbital CD)"
                : $"TEATRO: {layoutLabel.ToUpperInvariant()}  |  2 RELÉS TÁTICOS (+25% economia / -30% CD Orbital)");
            theaterNameLbl.AddToClassList("pc-card-title");
            theaterNameLbl.AddToClassList("pc-intel-title");
            theaterInfoCol.Add(theaterNameLbl);

            bool hasHazard = theater != null && theater.HazardKind != SquadBiomeHazardKind.None;
            string hazardText = hasHazard
                ? (en
                    ? $"[BIOME HAZARD] {FormatHazardLabel(theater.HazardKind, true)} every {theater.HazardIntervalSeconds:0}s (dmg {theater.HazardDamage}, radius {theater.HazardRadius:0.#}m)"
                    : $"[ALERTA DE BIOMA] {FormatHazardLabel(theater.HazardKind, false)} a cada {theater.HazardIntervalSeconds:0}s (dano {theater.HazardDamage}, raio {theater.HazardRadius:0.#}m)")
                : (en
                    ? "Stable climate — no periodic environmental hazard in this theater."
                    : "Clima estável — sem perigo ambiental periódico neste teatro.");
            var hazardLbl = new Label(hazardText);
            hazardLbl.AddToClassList("pc-intel-hazard");
            hazardLbl.AddToClassList(hasHazard ? "pc-intel-hazard--warn" : "pc-intel-hazard--safe");
            theaterInfoCol.Add(hazardLbl);

            var empireCol = new VisualElement();
            empireCol.AddToClassList("pc-intel-empire-col");
            intelBar.Add(empireCol);

            int colCount = galacticBonuses != null ? galacticBonuses.ConqueredColonyCount : 0;
            float prodPct = galacticBonuses != null ? galacticBonuses.PassiveProductionBonusPct : 0f;
            float warpPct = galacticBonuses != null ? galacticBonuses.WarpFuelDiscountPct : 0f;
            int bonusSup = galacticBonuses != null ? galacticBonuses.InitialRtsSupplyBonus : 0;

            var empireHead = new Label(en ? $"GALACTIC EMPIRE ({colCount} COLONIES)" : $"IMPÉRIO GALÁCTICO ({colCount} COLÔNIAS)");
            empireHead.AddToClassList("pc-intel-empire-head");
            empireCol.Add(empireHead);

            var empireVals = new Label(en
                ? $"+{prodPct:0}% prod  /  -{warpPct:0}% warp  /  +{bonusSup} starting RTS supply"
                : $"+{prodPct:0}% prod  /  -{warpPct:0}% warp  /  +{bonusSup} sup RTS inicial");
            empireVals.AddToClassList("pc-intel-empire-vals");
            empireCol.Add(empireVals);

            // 2 Columns: Base ANU vs Base Arconde
            var cols = new VisualElement();
            cols.AddToClassList("pc-briefing-columns");
            shell.Add(cols);

            // Left: Base ANU
            var colAnu = new VisualElement();
            colAnu.AddToClassList("pc-briefing-col");
            cols.Add(colAnu);

            var anuHead = new Label(en ? "ANU BASE | SOVEREIGN EXPEDITION (YOUR ARMY)" : "BASE ANU | EXPEDIÇÃO SOBERANA (SEU EXÉRCITO)");
            anuHead.AddToClassList("pc-section-heading");
            colAnu.Add(anuHead);

            var anuModulesScroll = new ScrollView(ScrollViewMode.Vertical);
            anuModulesScroll.AddToClassList("pc-scroll");
            colAnu.Add(anuModulesScroll);

            int extraAnuCount = SquadExpandedRosterCatalog.AnuTacticalUnits.Count + CountLotDByFaction(SquadFaction.Expedition);
            AddModuleSummaryRow(anuModulesScroll,
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_citadel",
                en ? "ANU Citadel + Upgradeable Towers (Lv.1 to Lv.5)" : "Cidadela ANU + Torres Evoluíveis (Nv.1 a Nv.5)",
                en
                    ? "Built with Terra Nova & Aurea-Nexo 3D assets. Upgrade Towers (anti-Cosmic at Lv.4!), Citadel, Barracks, Den, Hangar & Mine!"
                    : "Construída com os assets 3D de Terra Nova e Áurea-Nexo. Evolua Torres (anti-Cósmico no Nv.4!), Cidadela, Quartel, Covil, Hangar e Mina!");

            AddModuleSummaryRow(anuModulesScroll,
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_barracks_classes",
                en
                    ? $"Ground Troops: {SquadConquestCatalog.AnuGroundClasses.Count} Classes + {SquadConquestCatalog.AnuUniqueClasses.Count} Uniques + {extraAnuCount} Tactical/Orbital"
                    : $"Tropas Terrenas: {SquadConquestCatalog.AnuGroundClasses.Count} Classes + {SquadConquestCatalog.AnuUniqueClasses.Count} Únicos + {extraAnuCount} Táticas/Orbitais",
                en
                    ? "All Arcana Classes, Unique Heroes, tactical Detectors/Stealth, and vertical Ground/Air/Cosmic squads across 3 lanes!"
                    : "Todas as Classes Arcanas, Heróis Únicos, Detectores/Furtivas e tropas verticais Solo/Aérea/Cósmica nas 3 rotas (Topo/Meio/Baixo)!");

            AddModuleSummaryRow(anuModulesScroll,
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_monster_den",
                en ? $"ANU Monster Sanctuary ({SquadConquestCatalog.AnuMonsters.Count} Allied Creatures)" : $"Santuário de Monstros ANU ({SquadConquestCatalog.AnuMonsters.Count} Criaturas Aliadas)",
                en
                    ? "Mecha-Raccoon, Sentinel Bee, Quantum Frog, Magma Wolf, Wyvern, Crystal Guardian, and Mechanical Dragon with active Bestiary skills!"
                    : "Mecha-Guaxinim, Abelha Sentinela, Sapo Quântico, Lobo Magma, Serpe, Guardião Cristal e Dragão Mecânico usando skills reais do Bestiário!");

            AddModuleSummaryRow(anuModulesScroll,
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_ship_hangar",
                en ? $"ANU Star Hangar ({SquadConquestCatalog.AnuShips.Count} Air/Cosmic Ships)" : $"Hangar Estelar ANU ({SquadConquestCatalog.AnuShips.Count} Naves Aéreas/Cósmicas)",
                en
                    ? "Falcon, Phoenix, Aegis Corvette, Enlil Lance, Ark of Anu & Leviathan flying across Air and Cosmic altitude layers!"
                    : "Falcão, Fênix, Corveta Aegis, Lança de Enlil, Arca de Anu e Leviatã — voam nas camadas Aérea e Cósmica sobre cordilheiras!");

            AddModuleSummaryRow(anuModulesScroll,
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_harvester_mine",
                en ? "Warcraft Harvesters (Spider Rover | Hover Drone | Golem)" : "Coletores Warcraft (Rover Aranha | Hover Drone | Golem)",
                en
                    ? "Automatically harvest Crystals & Metals to fund Lv.1 to Lv.5 base upgrades (Organic Matter is exclusive for living troops; watch Upkeep tiers 50/80!)."
                    : "Coletam Cristais e Metais automaticamente para financiar upgrades Nv.1 a 5 da base (Matéria Orgânica é exclusiva para tropas vivas; atenção ao Upkeep 50/80!).");

            // Right: Base Arconde + Defending Generals
            var colArc = new VisualElement();
            colArc.AddToClassList("pc-briefing-col");
            colArc.AddToClassList("pc-briefing-col--archon");
            cols.Add(colArc);

            var arcHead = new Label(en ? "ARCHON BASE | ENEMY FORCE & DEFENDING GENERALS" : "BASE ARCONDE | FORÇA CONTRÁRIA & GENERAIS DEFENSORES");
            arcHead.AddToClassList("pc-section-heading");
            colArc.Add(arcHead);

            var arcScroll = new ScrollView(ScrollViewMode.Vertical);
            arcScroll.AddToClassList("pc-scroll");
            colArc.Add(arcScroll);

            int arcExclusive = SquadExpandedRosterCatalog.ArchonExclusiveUnits.Count + CountLotDByFaction(SquadFaction.Void);
            AddModuleSummaryRow(arcScroll,
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_citadel",
                en ? "Archon Cathedral Fortress (NE)" : "Fortaleza Catedral Arconde (NE)",
                en
                    ? $"Cathedral Citadel, 4 Crimson Spire Towers, Crypt ({arcExclusive} exclusive/Lot D troops), Abyss Pit ({SquadConquestCatalog.ArchonMonsters.Count} Monsters) and Orbital Dock ({SquadConquestCatalog.ArchonShips.Count} Ships)."
                    : $"Cidadela Catedral, 4 Torres Espinho Carmesim, Cripta ({arcExclusive} exclusivas/Lote D), Fossa Abissal ({SquadConquestCatalog.ArchonMonsters.Count} Monstros) e Doca Orbital ({SquadConquestCatalog.ArchonShips.Count} Naves da Armada Arconde).",
                isArchon: true);

            var genSection = new Label(en
                ? $"ARCHON GENERALS ASSIGNED TO {planetName.ToUpperInvariant()} ({generals.Count})"
                : $"GENERAIS ARCONDE DESIGNADOS PARA {planetName.ToUpperInvariant()} ({generals.Count})");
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

                var gName = new Label($"{gen.NamePt} — {gen.TitlePt}");
                gName.AddToClassList("pc-card-title");
                gName.AddToClassList("pc-card-title--archon");
                body.Add(gName);

                var gMeta = new Label(en
                    ? $"Archetype: {gen.RolePt}  |  HP {gen.HeroDef.Body.MaxHp:0}  |  DMG {gen.HeroDef.Body.Damage}  |  Range {gen.HeroDef.Body.AttackRange:0.#}m"
                    : $"Arquétipo: {gen.RolePt}  |  HP {gen.HeroDef.Body.MaxHp:0}  |  Dano {gen.HeroDef.Body.Damage}  |  Alcance {gen.HeroDef.Body.AttackRange:0.#}m");
                gMeta.AddToClassList("pc-card-meta");
                body.Add(gMeta);

                var gLore = new Label(gen.LorePt);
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
                    var chipTxt = new Label(ab.NamePt);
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

            var diffLbl = new Label(en ? "ARCHON AI DIFFICULTY: " : "DIFICULDADE DA IA ARCONDE: ");
            diffLbl.AddToClassList("pc-kicker");
            diffLbl.AddToClassList("pc-diff-label");
            diffRow.Add(diffLbl);

            AddDifficultyButton(diffRow, en ? "EASY" : "FÁCIL", SquadAiDifficulty.Easy);
            AddDifficultyButton(diffRow, "NORMAL", SquadAiDifficulty.Normal);
            AddDifficultyButton(diffRow, en ? "HARD" : "DIFÍCIL", SquadAiDifficulty.Hard);

            var ctaRow = new VisualElement();
            ctaRow.AddToClassList("pc-tabs-group");
            footer.Add(ctaRow);

            var cancelBtn = new Button(Close) { text = en ? "CANCEL" : "CANCELAR" };
            cancelBtn.AddToClassList("pc-btn");
            cancelBtn.AddToClassList("pc-btn--disabled");
            cancelBtn.AddToClassList("pc-cancel-btn");
            ctaRow.Add(cancelBtn);

            var launchBtn = new Button(() =>
            {
                var cb = _onLaunch;
                var diff = _difficulty;
                Close();
                cb?.Invoke(planetId, diff);
            })
            {
                text = underSiege
                    ? (en ? "DEFEND COLONY NOW" : "DEFENDER COLÔNIA AGORA")
                    : (en ? "LAUNCH PLANETARY CONQUEST" : "INICIAR CONQUISTA PLANETÁRIA")
            };
            launchBtn.AddToClassList("pc-cta-launch");
            ctaRow.Add(launchBtn);
        }

        private static int CountLotDByFaction(SquadFaction faction)
        {
            int n = 0;
            foreach (var u in SquadExpandedRosterCatalog.LotDVerticalCombatUnits)
                if (u != null && u.Faction == faction) n++;
            return n;
        }

        private static string FormatLayoutLabel(SquadTheaterLayoutKind layout, bool en)
        {
            switch (layout)
            {
                case SquadTheaterLayoutKind.ArquipelagoAbissal: return en ? "Abyssal Archipelago" : "Arquipélago Abissal";
                case SquadTheaterLayoutKind.CaldeiraVulcanica: return en ? "Volcanic Caldera" : "Caldeira Vulcânica";
                case SquadTheaterLayoutKind.LabirintoPrismas: return en ? "Prism Labyrinth" : "Labirinto de Prismas";
                case SquadTheaterLayoutKind.CanyonDunas: return en ? "Dune Canyon" : "Cânion de Dunas";
                case SquadTheaterLayoutKind.CidadelaEclipse: return en ? "Eclipse Citadel" : "Cidadela do Eclipse";
                default: return en ? "Aurora Rift" : "Fenda de Aurora";
            }
        }

        private static string FormatHazardLabel(SquadBiomeHazardKind hazard, bool en)
        {
            switch (hazard)
            {
                case SquadBiomeHazardKind.MagmaPulse: return en ? "Magma Pulse" : "Pulso de Magma";
                case SquadBiomeHazardKind.IonicTide: return en ? "Ionic Tide (stun)" : "Maré Iônica (atordoamento)";
                case SquadBiomeHazardKind.SporeStorm: return en ? "Spore Storm (mana drain)" : "Tempestade de Esporos (dreno de mana)";
                case SquadBiomeHazardKind.AetherFissure: return en ? "Aether Fissure (stun)" : "Fissura de Éter (atordoamento)";
                default: return en ? "Stable" : "Estável";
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
