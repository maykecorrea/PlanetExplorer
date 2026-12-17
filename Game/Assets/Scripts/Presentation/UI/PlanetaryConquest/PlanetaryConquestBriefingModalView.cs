using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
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
    /// Exibido sempre que o jogador decide conquistar um planeta: apresenta Base ANU (22 Classes + 13 Heróis Únicos,
    /// Monstros, Naves Aéreas, Coletores Warcraft), a Base Arconde defensora e seus Generais Especiais do Arconde,
    /// seleção de dificuldade e disparo imediato do Modo Conquista Planetária (StarCraft + LoL + Warcraft).
    /// </summary>
    public sealed class PlanetaryConquestBriefingModalView : MonoBehaviour
    {
        public const string InputOwner = "planetary-conquest-briefing";
        public const string StylesheetPath = "UI/PlanetaryConquestModals";

        private UIDocument _document;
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
            _session = session;
            _planet = planet;
            _onLaunch = onLaunch;
            _onClose = onClose;
            _isOpen = true;

            EnsureDocument();
            RebuildUi();
            _root.style.display = DisplayStyle.Flex;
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
            string planetName = _planet != null ? _planet.Name : "Terra Nova";
            int tier = _planet != null ? Mathf.Max(1, _planet.DangerLevel) : 1;
            var generals = SquadConquestCatalog.GetDefendingGeneralsForPlanet(planetId, tier);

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

            var kicker = new Label("✦ CONQUISTA PLANETÁRIA · MODO STARCRAFT + LOL + WARCRAFT ✦");
            kicker.AddToClassList("pc-kicker");
            hLeft.Add(kicker);

            var title = new Label($"INVASÃO DE {planetName.ToUpperInvariant()}  (TIER {tier})");
            title.AddToClassList("pc-title");
            hLeft.Add(title);

            string biomeLabel = _planet != null ? $"{_planet.Biome} · Raridade {_planet.Rarity} · Nível Mín. {_planet.RequiredMinLevel}" : "Setor Frontier";
            var sub = new Label($"Destrua a Cidadela Arconde em 3 rotas para liberar o MODO BASE + Coletores Warcraft em {planetName} · {biomeLabel}");
            sub.AddToClassList("pc-subtitle");
            hLeft.Add(sub);

            var closeBtn = new Button(Close) { text = "✕" };
            closeBtn.AddToClassList("pc-close-btn");
            header.Add(closeBtn);

            // 2 Columns: Base ANU vs Base Arconde
            var cols = new VisualElement();
            cols.AddToClassList("pc-briefing-columns");
            shell.Add(cols);

            // Left: Base ANU
            var colAnu = new VisualElement();
            colAnu.AddToClassList("pc-briefing-col");
            cols.Add(colAnu);

            var anuHead = new Label("BASE ANU · EXPEDIÇÃO SOBERANA (SEU EXÉRCITO)");
            anuHead.AddToClassList("pc-section-heading");
            colAnu.Add(anuHead);

            var anuModulesScroll = new ScrollView(ScrollViewMode.Vertical);
            anuModulesScroll.AddToClassList("pc-scroll");
            colAnu.Add(anuModulesScroll);

            AddModuleSummaryRow(anuModulesScroll,
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_citadel",
                "Cidadela ANU + Torres Evoluíveis (Nv.1 → Nv.5)",
                "Construída com os assets 3D de Terra Nova & Áurea-Nexo. Evolua Torres (dano, alcance e splash!), Cidadela, Quartel, Covil, Hangar e Mina!");

            AddModuleSummaryRow(anuModulesScroll,
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_barracks_classes",
                $"Tropas Terrenas: {SquadConquestCatalog.AnuGroundClasses.Count} Classes Arcanas + {SquadConquestCatalog.AnuUniqueClasses.Count} Heróis Únicos",
                "Todas as 22 Classes + 12 Heróis Únicos + Arconte do Éter com habilidades reais disparadas automaticamente em combate nas 3 rotas (Topo/Meio/Baixo)!");

            AddModuleSummaryRow(anuModulesScroll,
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_monster_den",
                $"Santuário de Monstros ANU ({SquadConquestCatalog.AnuMonsters.Count} Criaturas Aliadas)",
                "Mecha-Guaxinim, Abelha Sentinela, Sapo Quântico, Lobo Magma, Serpe, Guardião Cristal e Dragão Mecânico usando skills reais do Bestiário!");

            AddModuleSummaryRow(anuModulesScroll,
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_ship_hangar",
                $"Hangar Estelar ANU ({SquadConquestCatalog.AnuShips.Count} Naves Aéreas)",
                "Falcão, Fênix, Corveta Aegis, Lança de Enlil, Arca de Anu e Leviatã — voam sobre cordilheiras e disparam feixes/mísseis estelares!");

            AddModuleSummaryRow(anuModulesScroll,
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_harvester_mine",
                "Coletores Warcraft (Rover Aranha · Hover Drone · Golem)",
                "Coletam Cristais e Metais automaticamente das jazidas até a Cidadela/Mina para financiar upgrades Nv.1→5 e novas tropas!");

            // Right: Base Arconde + Defending Generals
            var colArc = new VisualElement();
            colArc.AddToClassList("pc-briefing-col");
            colArc.AddToClassList("pc-briefing-col--archon");
            cols.Add(colArc);

            var arcHead = new Label("BASE ARCONDE · FORÇA CONTRÁRIA & GENERAIS DEFENSORES");
            arcHead.AddToClassList("pc-section-heading");
            colArc.Add(arcHead);

            var arcScroll = new ScrollView(ScrollViewMode.Vertical);
            arcScroll.AddToClassList("pc-scroll");
            colArc.Add(arcScroll);

            AddModuleSummaryRow(arcScroll,
                "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_citadel",
                "Fortaleza Catedral Arconde (NE)",
                $"Cidadela Catedral, 4 Torres Espinho Carmesim, Cripta, Fossa Abissal ({SquadConquestCatalog.ArchonMonsters.Count} Monstros Corrompidos) e Doca Orbital ({SquadConquestCatalog.ArchonShips.Count} Naves da Armada Arconde).",
                isArchon: true);

            var genSection = new Label($"GENERAIS ARCONDE DESIGNADOS PARA {planetName.ToUpperInvariant()} ({generals.Count})");
            genSection.AddToClassList("pc-section-heading");
            arcScroll.Add(genSection);

            foreach (var gen in generals)
            {
                var card = new VisualElement();
                card.AddToClassList("pc-card");
                card.AddToClassList("pc-card--archon");
                card.style.width = Length.Percent(100);
                arcScroll.Add(card);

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

                var gMeta = new Label($"Arquétipo: {gen.ArchetypePt}  ·  HP {gen.HeroDef.Body.MaxHp:0}  ·  Dano {gen.HeroDef.Body.Damage}  ·  Alcance {gen.HeroDef.Body.AttackRange:0.#}m");
                gMeta.AddToClassList("pc-card-meta");
                body.Add(gMeta);

                var gLore = new Label(gen.LorePt);
                gLore.AddToClassList("pc-card-desc");
                body.Add(gLore);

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

            // Footer: Difficulty + Launch CTA
            var footer = new VisualElement();
            footer.AddToClassList("pc-footer-bar");
            shell.Add(footer);

            var diffRow = new VisualElement();
            diffRow.AddToClassList("pc-tabs-group");
            footer.Add(diffRow);

            var diffLbl = new Label("DIFICULDADE DA IA ARCONDE: ");
            diffLbl.AddToClassList("pc-kicker");
            diffLbl.style.marginRight = 8;
            diffRow.Add(diffLbl);

            AddDifficultyButton(diffRow, "FÁCIL", SquadAiDifficulty.Easy);
            AddDifficultyButton(diffRow, "NORMAL", SquadAiDifficulty.Normal);
            AddDifficultyButton(diffRow, "DIFÍCIL", SquadAiDifficulty.Hard);

            var ctaRow = new VisualElement();
            ctaRow.AddToClassList("pc-tabs-group");
            footer.Add(ctaRow);

            var cancelBtn = new Button(Close) { text = "CANCELAR" };
            cancelBtn.AddToClassList("pc-btn");
            cancelBtn.AddToClassList("pc-btn--disabled");
            cancelBtn.style.height = 48;
            cancelBtn.style.paddingLeft = 22;
            cancelBtn.style.paddingRight = 22;
            ctaRow.Add(cancelBtn);

            var launchBtn = new Button(() =>
            {
                var cb = _onLaunch;
                var diff = _difficulty;
                Close();
                cb?.Invoke(planetId, diff);
            })
            { text = "⚔ INICIAR CONQUISTA PLANETÁRIA" };
            launchBtn.AddToClassList("pc-cta-launch");
            ctaRow.Add(launchBtn);
        }

        private void AddDifficultyButton(VisualElement parent, string label, SquadAiDifficulty d)
        {
            var btn = new Button(() => { _difficulty = d; RebuildUi(); }) { text = label };
            btn.AddToClassList("pc-filter-pill");
            if (_difficulty == d) btn.AddToClassList("pc-filter-pill--active");
            parent.Add(btn);
        }

        private static void AddModuleSummaryRow(VisualElement parent, string thumbPath, string title, string desc, bool isArchon = false)
        {
            var card = new VisualElement();
            card.AddToClassList("pc-card");
            if (isArchon) card.AddToClassList("pc-card--archon");
            card.style.width = Length.Percent(100);
            card.style.flexDirection = FlexDirection.Row;
            parent.Add(card);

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
