using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Seção "HERÓIS ÚNICOS" da Seleção de Classe (abaixo dos 22 Arcanos): classes de party dos heróis canônicos
    /// (Herdeiro de ANU — Kael/Aelira — e os lendários), cada uma com card de retrato oficial (moldura platina/ciano).
    /// Não são selecionáveis como classe do jogador; o clique abre a ficha informativa do herói.
    /// Dados: <see cref="UniqueHeroClassCatalog"/>; retratos: <see cref="CharacterPortraitCatalog"/>.
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        private static readonly Color UniquePlatinum = CosmicTheme.Hex(0xDCE9F4);
        private static readonly Color UniquePlatinumDim = CosmicTheme.Hex(0x7E93A8);
        private static readonly Color UniqueCyan = CosmicTheme.Hex(0x5FE0FF);

        private string _selectedUniqueHeroKey;

        private enum UniqueHeroState { Hero, InParty, Recruited, NotRecruited }

        private UniqueHeroState ResolveUniqueHeroState(UniqueHeroClassEntry e, GameSession session)
        {
            bool heroIsFemale = CharacterPortraitCatalog.ActiveHeroIsFemale;
            if (e.IsProtagonistLine && e.IsFemaleProtagonist == heroIsFemale) return UniqueHeroState.Hero;

            bool inSquad = UniqueHeroFoundIn(e, session != null ? session.PlayerSquad : null);
            if (inSquad) return UniqueHeroState.InParty;
            bool inReserve = UniqueHeroFoundIn(e, session != null ? session.ReserveSquad : null);
            if (inReserve) return UniqueHeroState.Recruited;
            if (e.IsProtagonistLine) return UniqueHeroState.NotRecruited; // o gêmeo de ANU só conta quando entra de fato na party
            var recruited = session != null && session.MainStory != null ? session.MainStory.RecruitedLegendaryIds : null;
            return UniqueHeroClassCatalog.IsRecruited(e, recruited) ? UniqueHeroState.Recruited : UniqueHeroState.NotRecruited;
        }

        private static bool UniqueHeroFoundIn(UniqueHeroClassEntry e, List<CombatUnitState> list)
        {
            if (list == null) return false;
            for (int i = 0; i < list.Count; i++)
            {
                var u = list[i];
                if (u == null) continue;
                if (!string.IsNullOrEmpty(u.Name) && u.Name.IndexOf(e.DisplayName, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (!string.IsNullOrEmpty(u.UnitId) && u.UnitId.IndexOf(e.HeroKey, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (!e.IsProtagonistLine && e.HeroKey != "selene_vaelor" && e.HeroKey != "noxian_vaelor"
                    && !string.IsNullOrEmpty(e.LegendaryId)
                    && (string.Equals(u.ArcanaClassId, e.LegendaryId, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(u.BaseLineageId, e.LegendaryId, StringComparison.OrdinalIgnoreCase)))
                    return true;
            }
            return false;
        }

        private static string UniqueHeroStateLabel(UniqueHeroState s)
        {
            switch (s)
            {
                case UniqueHeroState.Hero: return "SEU HERÓI";
                case UniqueHeroState.InParty: return "NA PARTY";
                case UniqueHeroState.Recruited: return "RECRUTADO";
                default: return "NÃO RECRUTADO";
            }
        }

        private static Color UniqueHeroStateColor(UniqueHeroState s)
        {
            switch (s)
            {
                case UniqueHeroState.Hero: return CosmicTheme.Gold;
                case UniqueHeroState.InParty: return EmeraldGlow;
                case UniqueHeroState.Recruited: return UniqueCyan;
                default: return CosmicTheme.Hex(0xFF9C72);
            }
        }

        private void BuildUniqueHeroClassesSection(VisualElement parent)
        {
            var session = ResolveSession();
            var all = UniqueHeroClassCatalog.All;

            var states = new Dictionary<string, UniqueHeroState>(StringComparer.OrdinalIgnoreCase);
            int owned = 0;
            for (int i = 0; i < all.Count; i++)
            {
                var st = ResolveUniqueHeroState(all[i], session);
                states[all[i].HeroKey] = st;
                if (st != UniqueHeroState.NotRecruited) owned++;
            }

            if (string.IsNullOrEmpty(_selectedUniqueHeroKey) || UniqueHeroClassCatalog.Get(_selectedUniqueHeroKey) == null)
            {
                _selectedUniqueHeroKey = CharacterPortraitCatalog.ActiveHeroIsFemale ? "aelira" : "kael";
            }

            var section = new VisualElement { name = "professions_unique_heroes_section" };
            section.style.flexDirection = FlexDirection.Column;
            section.style.flexShrink = 0;
            section.style.marginTop = 6;
            section.style.paddingBottom = 4;

            // Cabeçalho: ——— HERÓIS ÚNICOS — CLASSES DE PARTY ———   [x / N]
            var head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            head.style.justifyContent = Justify.SpaceBetween;
            head.style.height = 36;
            head.style.marginBottom = 6;
            head.style.paddingLeft = 6; head.style.paddingRight = 6;

            var titleGroup = new VisualElement();
            titleGroup.style.flexDirection = FlexDirection.Row;
            titleGroup.style.alignItems = Align.Center;
            titleGroup.style.justifyContent = Justify.Center;
            titleGroup.style.flexGrow = 1;
            titleGroup.style.flexShrink = 1;
            titleGroup.Add(CreateHeaderRuleLine(true));
            var t1 = new Label("HERÓIS ÚNICOS");
            t1.style.fontSize = 18; t1.style.unityFontStyleAndWeight = FontStyle.Bold; t1.style.letterSpacing = 2.4f;
            t1.style.color = UniquePlatinum; t1.style.textShadow = CosmicUi.Glow(UniqueCyan, 8f, 0.45f);
            t1.style.whiteSpace = WhiteSpace.NoWrap; t1.style.marginLeft = 14; t1.style.marginRight = 8;
            var t2 = new Label("— CLASSES DE PARTY");
            t2.style.fontSize = 15; t2.style.letterSpacing = 1.8f; t2.style.color = UniquePlatinumDim;
            t2.style.whiteSpace = WhiteSpace.NoWrap; t2.style.marginRight = 14;
            titleGroup.Add(t1); titleGroup.Add(t2);
            titleGroup.Add(CreateHeaderRuleLine(false));
            head.Add(titleGroup);
            var countChip = CosmicUi.Badge($"{owned} / {all.Count} NA CAMPANHA", UniqueCyan, out _, size: 11);
            countChip.style.marginLeft = 10;
            countChip.style.flexShrink = 0;
            head.Add(countChip);
            section.Add(head);

            // Ficha (atualizada no clique, sem reconstruir a tela)
            var detail = new VisualElement { name = "professions_unique_detail" };
            var cardMap = new Dictionary<string, VisualElement>(StringComparer.OrdinalIgnoreCase);
            Action<string> select = key =>
            {
                _selectedUniqueHeroKey = key;
                foreach (var kv in cardMap)
                    SetUniqueCardSelected(kv.Value, string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase));
                FillUniqueHeroDetail(detail, UniqueHeroClassCatalog.Get(key), states);
            };

            // Grade responsiva de cards (quebra de linha conforme a largura)
            var grid = new VisualElement { name = "professions_unique_grid" };
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.justifyContent = Justify.Center;
            for (int i = 0; i < all.Count; i++)
            {
                var entry = all[i];
                var card = BuildUniqueHeroCard(entry, states[entry.HeroKey], entry.HeroKey == _selectedUniqueHeroKey, select);
                cardMap[entry.HeroKey] = card;
                grid.Add(card);
            }
            section.Add(grid);

            detail.style.flexDirection = FlexDirection.Row;
            detail.style.alignItems = Align.Stretch;
            detail.style.flexShrink = 0;
            detail.style.marginTop = 8;
            detail.style.minHeight = 120;
            detail.style.paddingLeft = 14; detail.style.paddingRight = 14;
            detail.style.paddingTop = 10; detail.style.paddingBottom = 10;
            CosmicSkin.Attach(detail, CosmicSurface.Panel, UniquePlatinum).Chamfer = 10f;
            section.Add(detail);
            FillUniqueHeroDetail(detail, UniqueHeroClassCatalog.Get(_selectedUniqueHeroKey), states);

            parent.Add(section);
        }

        private static void SetUniqueCardSelected(VisualElement card, bool selected)
        {
            Color c = selected ? CosmicTheme.Gold : UniquePlatinum;
            SetBorderColor(card.style, c);
            SetBorderWidth(card.style, selected ? 2.4f : 1.6f);
            card.userData = selected;
        }

        private VisualElement BuildUniqueHeroCard(UniqueHeroClassEntry e, UniqueHeroState state, bool selected, Action<string> onSelect)
        {
            bool owned = state != UniqueHeroState.NotRecruited;

            var card = new VisualElement { name = "unique_hero_card_" + e.HeroKey, pickingMode = PickingMode.Position };
            card.style.flexGrow = 1;
            card.style.flexShrink = 1;
            card.style.flexBasis = 138;
            card.style.minWidth = 118;
            card.style.maxWidth = 190;
            card.style.height = 218;
            card.style.marginLeft = 4; card.style.marginRight = 4; card.style.marginBottom = 8;
            card.style.position = Position.Relative;
            card.style.overflow = Overflow.Hidden;
            card.style.backgroundColor = new Color(0.020f, 0.030f, 0.050f, 0.98f);
            SetBorderRadius(card.style, 7f);
            SetUniqueCardSelected(card, selected);
            card.tooltip = $"{e.DisplayName} — {e.ClassName} ({UniqueHeroStateLabel(state)}). Classe de party: clique para ver a ficha.";

            // Mesmo padrão dos cards de classe (Arcanos): card dedicado quando em campanha, silhueta dedicada quando bloqueado;
            // sem arte dedicada cai no retrato oficial e, por fim, na silhueta procedural.
            Texture2D tex = LoadUniqueHeroCardTexture(e, owned);
            var art = new VisualElement { name = tex != null ? "unique_hero_card_art" : "unique_hero_card_silhouette", pickingMode = PickingMode.Ignore };
            art.style.position = Position.Absolute;
            art.style.left = 2; art.style.top = 2; art.style.right = 2; art.style.bottom = 2;
            if (tex != null)
            {
                art.style.backgroundImage = new StyleBackground(tex);
                art.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                art.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
                art.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top);
            }
            else
            {
                art.generateVisualContent += ctx => PaintUniqueHeroSilhouette(ctx.painter2D, art.contentRect, owned);
            }
            card.Add(art);

            // Vinheta inferior para leitura do nome
            var shade = new VisualElement { pickingMode = PickingMode.Ignore };
            shade.style.position = Position.Absolute;
            shade.style.left = 2; shade.style.right = 2; shade.style.bottom = 2;
            shade.style.height = Length.Percent(46);
            shade.style.backgroundColor = new Color(0.01f, 0.02f, 0.04f, 0.74f);
            card.Add(shade);

            // Topo: selo de tipo + cadeado / estrela
            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.style.position = Position.Absolute;
            top.style.left = 6; top.style.right = 6; top.style.top = 6;
            top.style.flexDirection = FlexDirection.Row;
            top.style.justifyContent = Justify.SpaceBetween;
            top.style.alignItems = Align.Center;
            var tag = new Label(e.IsProtagonistLine ? "ANU" : "ÚNICO");
            tag.style.fontSize = 9; tag.style.unityFontStyleAndWeight = FontStyle.Bold; tag.style.letterSpacing = 1.2f;
            tag.style.color = UniquePlatinum;
            tag.style.backgroundColor = new Color(0.02f, 0.05f, 0.10f, 0.86f);
            tag.style.paddingLeft = 4; tag.style.paddingRight = 4; tag.style.paddingTop = 1; tag.style.paddingBottom = 1;
            SetBorderRadius(tag.style, 3f); SetBorderWidth(tag.style, 1f);
            SetBorderColor(tag.style, new Color(UniqueCyan.r, UniqueCyan.g, UniqueCyan.b, 0.6f));
            top.Add(tag);
            if (state == UniqueHeroState.Hero)
            {
                var star = new Label("★");
                star.style.fontSize = 12; star.style.color = CosmicTheme.Gold;
                top.Add(star);
            }
            else if (!owned)
            {
                var lockIcon = new VisualElement { pickingMode = PickingMode.Ignore };
                lockIcon.style.width = 16; lockIcon.style.height = 16;
                lockIcon.generateVisualContent += ctx => PaintMiniPadlock(ctx.painter2D, lockIcon.contentRect);
                top.Add(lockIcon);
            }
            card.Add(top);

            // Rodapé: nome, classe, estado
            var foot = new VisualElement { pickingMode = PickingMode.Ignore };
            foot.style.position = Position.Absolute;
            foot.style.left = 6; foot.style.right = 6; foot.style.bottom = 7;
            foot.style.flexDirection = FlexDirection.Column;
            foot.style.alignItems = Align.Center;
            var name = new Label(e.DisplayName.ToUpperInvariant());
            name.style.fontSize = 12; name.style.unityFontStyleAndWeight = FontStyle.Bold; name.style.unityTextAlign = TextAnchor.MiddleCenter;
            name.style.color = owned ? Color.white : CosmicTheme.Hex(0xA6B4C8);
            name.style.whiteSpace = WhiteSpace.Normal;
            var cls = new Label(e.ClassName.ToUpperInvariant());
            cls.style.fontSize = 9.5f; cls.style.letterSpacing = 0.8f; cls.style.unityTextAlign = TextAnchor.MiddleCenter;
            cls.style.color = UniqueCyan; cls.style.whiteSpace = WhiteSpace.Normal; cls.style.marginTop = 1;
            var st = new Label(UniqueHeroStateLabel(state));
            st.style.fontSize = 9.5f; st.style.unityFontStyleAndWeight = FontStyle.Bold; st.style.letterSpacing = 1.1f;
            st.style.color = UniqueHeroStateColor(state); st.style.marginTop = 3;
            foot.Add(name); foot.Add(cls); foot.Add(st);
            card.Add(foot);

            card.RegisterCallback<PointerEnterEvent>(_ =>
            {
                if (!(card.userData is bool sel && sel)) { SetBorderColor(card.style, UniqueCyan); SetBorderWidth(card.style, 2.2f); }
            });
            card.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                bool sel = card.userData is bool b && b;
                SetBorderColor(card.style, sel ? CosmicTheme.Gold : UniquePlatinum);
                SetBorderWidth(card.style, sel ? 2.4f : 1.6f);
            });
            card.RegisterCallback<PointerDownEvent>(_ => onSelect?.Invoke(e.HeroKey));
            return card;
        }

        private void FillUniqueHeroDetail(VisualElement detail, UniqueHeroClassEntry e, Dictionary<string, UniqueHeroState> states)
        {
            // Mantém os filhos do CosmicSkin (fundo); remove apenas o conteúdo anterior.
            for (int i = detail.childCount - 1; i >= 0; i--)
                if (detail[i].name == "unique_detail_content") detail.RemoveAt(i);
            if (e == null) return;
            var state = states.TryGetValue(e.HeroKey, out var s) ? s : UniqueHeroState.NotRecruited;

            var content = new VisualElement { name = "unique_detail_content" };
            content.style.flexDirection = FlexDirection.Row;
            content.style.flexGrow = 1;
            content.style.flexShrink = 1;
            content.style.alignItems = Align.Center;

            // Retrato circular-quadrado
            var pic = new VisualElement { pickingMode = PickingMode.Ignore };
            pic.style.width = 96; pic.style.height = 96; pic.style.flexShrink = 0; pic.style.marginRight = 16;
            SetBorderRadius(pic.style, 8f); SetBorderWidth(pic.style, 2f); SetBorderColor(pic.style, UniquePlatinum);
            pic.style.backgroundColor = new Color(0.02f, 0.03f, 0.05f, 1f);
            var tex = LoadUniqueHeroCardTexture(e, state != UniqueHeroState.NotRecruited);
            if (tex != null)
            {
                pic.style.backgroundImage = new StyleBackground(tex);
                pic.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                pic.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top);
            }
            else
            {
                pic.generateVisualContent += ctx => PaintUniqueHeroSilhouette(ctx.painter2D, pic.contentRect, state != UniqueHeroState.NotRecruited);
            }
            content.Add(pic);

            var col = new VisualElement();
            col.style.flexDirection = FlexDirection.Column;
            col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0;

            var titleRow = new VisualElement();
            titleRow.style.flexDirection = FlexDirection.Row; titleRow.style.alignItems = Align.Center; titleRow.style.flexWrap = Wrap.Wrap;
            var nm = new Label($"{e.DisplayName.ToUpperInvariant()} — {e.ClassName.ToUpperInvariant()}");
            nm.style.fontSize = 18; nm.style.unityFontStyleAndWeight = FontStyle.Bold; nm.style.letterSpacing = 1.4f;
            nm.style.color = CosmicTheme.Hex(0xEAF4FF); nm.style.marginRight = 12;
            var stLbl = new Label(UniqueHeroStateLabel(state));
            stLbl.style.fontSize = 11; stLbl.style.unityFontStyleAndWeight = FontStyle.Bold; stLbl.style.letterSpacing = 1.1f;
            stLbl.style.color = UniqueHeroStateColor(state);
            titleRow.Add(nm); titleRow.Add(stLbl);
            col.Add(titleRow);

            var role = new Label(e.RoleTitle);
            role.style.fontSize = 11.5f; role.style.unityFontStyleAndWeight = FontStyle.Bold; role.style.color = UniqueCyan;
            role.style.marginTop = 2;
            col.Add(role);

            var lore = new Label(UniqueHeroClassCatalog.LoreLine(e));
            lore.style.fontSize = 12; lore.style.color = CosmicTheme.Hex(0xBAC8DC); lore.style.whiteSpace = WhiteSpace.Normal; lore.style.marginTop = 5;
            col.Add(lore);

            string cmd = UniqueHeroClassCatalog.CommandSetName(e);
            var skills = UniqueHeroClassCatalog.SkillNames(e, 5);
            if (!string.IsNullOrEmpty(cmd) || skills.Count > 0)
            {
                string line = (string.IsNullOrEmpty(cmd) ? "" : "Comando: " + cmd) + (skills.Count > 0 ? (string.IsNullOrEmpty(cmd) ? "" : "  ·  ") + "Habilidades: " + string.Join(", ", skills) : "");
                var sk = new Label(line);
                sk.style.fontSize = 11; sk.style.color = CosmicTheme.Hex(0xD6C08A); sk.style.whiteSpace = WhiteSpace.Normal; sk.style.marginTop = 5;
                col.Add(sk);
            }

            string info;
            if (state == UniqueHeroState.Hero) info = "Esta é a classe do seu herói. As habilidades do Herdeiro de ANU são exclusivas e não mudam com os Arcanos.";
            else if (state == UniqueHeroState.NotRecruited)
            {
                string chap = UniqueHeroClassCatalog.RecruitChapterLabel(e);
                info = e.IsProtagonistLine ? "Entra na party ao longo da história de ANU." : "Entra na party na história" + (string.IsNullOrEmpty(chap) ? "." : ": " + chap + ".");
            }
            else info = "Classe de party: o herói luta com as habilidades únicas dele e não pode ser escolhido como classe do jogador.";
            var hint = new Label(info);
            hint.style.fontSize = 10.5f; hint.style.unityFontStyleAndWeight = FontStyle.Italic; hint.style.color = UniquePlatinumDim;
            hint.style.whiteSpace = WhiteSpace.Normal; hint.style.marginTop = 5;
            col.Add(hint);

            content.Add(col);
            detail.Add(content);
        }

        /// <summary>Silhueta elegante (cabeça + ombros) para heróis únicos ainda sem retrato oficial.</summary>
        public const string UniqueHeroCardsRoot = "Textures/UI/Professions/Cards/card_hero_";
        public const string UniqueHeroSilhouettesRoot = "Textures/UI/Professions/Silhouettes/silhouette_hero_";

        /// <summary>Arte do card: card dedicado (em campanha) ou silhueta dedicada (bloqueado), igual aos cards de classe dos Arcanos.</summary>
        public static Texture2D LoadUniqueHeroCardTexture(UniqueHeroClassEntry e, bool unlocked)
        {
            if (e == null) return null;
            var tex = Resources.Load<Texture2D>((unlocked ? UniqueHeroCardsRoot : UniqueHeroSilhouettesRoot) + e.HeroKey);
            if (tex != null) return tex;
            // Fallback: card dedicado (nunca o retrato tingido) e, sem nada, o retrato oficial só para quem já está em campanha.
            tex = Resources.Load<Texture2D>(UniqueHeroCardsRoot + e.HeroKey);
            if (tex != null && !unlocked) return null;
            if (tex != null) return tex;
            if (!unlocked) return null;
            string path = e.PortraitResourcePath;
            return string.IsNullOrEmpty(path) ? null : Resources.Load<Texture2D>(path);
        }

        private static void PaintUniqueHeroSilhouette(Painter2D p, Rect r, bool owned)
        {
            if (r.width < 4f || r.height < 4f) return;
            Color c = owned ? new Color(0.86f, 0.92f, 0.97f, 0.55f) : new Color(0.50f, 0.58f, 0.68f, 0.38f);
            p.fillColor = c;
            float cx = r.width * 0.5f;
            float headR = Mathf.Min(r.width, r.height) * 0.17f;
            p.BeginPath();
            p.Arc(new Vector2(cx, r.height * 0.34f), headR, 0f, 360f);
            p.Fill();
            p.BeginPath();
            p.MoveTo(new Vector2(cx - r.width * 0.36f, r.height));
            p.BezierCurveTo(new Vector2(cx - r.width * 0.36f, r.height * 0.62f), new Vector2(cx - r.width * 0.14f, r.height * 0.52f), new Vector2(cx, r.height * 0.52f));
            p.BezierCurveTo(new Vector2(cx + r.width * 0.14f, r.height * 0.52f), new Vector2(cx + r.width * 0.36f, r.height * 0.62f), new Vector2(cx + r.width * 0.36f, r.height));
            p.ClosePath();
            p.Fill();
        }
    }
}
