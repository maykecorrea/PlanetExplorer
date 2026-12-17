using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Quests;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.VaelMora;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Aba MISSÕES (DIÁRIO DE MISSÕES · CRÔNICAS DE ANU AAA) integrada diretamente ao Menu Principal
    /// do Personagem (<see cref="SplitCharacterModalPanel"/>) — também aberta pela tecla [J] e pelo
    /// rastreador de missões no HUD.
    ///
    /// Substitui a antiga janela reta estilo DOS por um códice cósmico gamificado com:
    /// - Fundo estelar <c>bg_missions_chronicle.png</c> + molduras 9-slice metálicas <c>frame_missions_hero_banner.png</c>
    ///   e <c>frame_missions_card.png</c> + baú cósmico <c>icon_missions_vault_chest.png</c>;
    /// - Banner monumental com os 7 Fragmentos da Espada do Destino, Pó de Estrela e objetivo vivo do planeta
    ///   (Khar-Dûn, Vael-Mora com rastreador das 3 Chaves e Forja do Anão);
    /// - 3 sub-abas com contadores vivos: História Principal, Missões Diárias e Secundárias &amp; Classes;
    /// - Layout em 2 colunas gamificado com Códice da Borboleta, Enigma Integrado, Conselho do Dilema (3 pilares)
    ///   e Linha do Tempo dos Capítulos.
    /// </summary>
    public sealed partial class SplitCharacterModalPanel
    {
        public const string MissionsTabIconResource = "Textures/UI/Tabs/tab_missions_icon";
        public const string MissionsStylesheetResource = "UI/MissionsJournalTab";
        public const string MissionsBackdropResource = "Textures/UI/Missions/bg_missions_chronicle";
        public const string MissionsHeroBannerFrameResource = "Textures/UI/Missions/frame_missions_hero_banner";
        public const string MissionsCardFrameResource = "Textures/UI/Missions/frame_missions_card";
        public const string MissionsVaultChestIconResource = "Textures/UI/Missions/icon_missions_vault_chest";

        private static StyleSheet _missionsStylesheet;
        private static readonly Dictionary<string, Texture2D> MissionsTexCache =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private int _missionsSubTabIndex;
        private string _missionsFallbackObjective = "";
        private string _missionsToastText = "";
        private bool _missionsToastIsError;
        private Label _missionsToastLabel;

        /// <summary>Define objetivo de fallback vindo da cena atual (ex.: fase ou estação orbital).</summary>
        public void SetMissionsFallbackObjective(string objective)
        {
            _missionsFallbackObjective = objective ?? "";
        }

        private static void EnsureMissionsStylesheet(VisualElement target)
        {
            if (target == null) return;
            if (_missionsStylesheet == null)
                _missionsStylesheet = Resources.Load<StyleSheet>(MissionsStylesheetResource);
            if (_missionsStylesheet != null && !target.styleSheets.Contains(_missionsStylesheet))
                target.styleSheets.Add(_missionsStylesheet);
        }

        private static Texture2D LoadMissionsArt(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (MissionsTexCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null) MissionsTexCache[resourcePath] = tex;
            return tex;
        }

        private static void ApplyMissionsFrame(VisualElement el, string resourcePath)
        {
            var tex = LoadMissionsArt(resourcePath);
            if (el != null && tex != null)
                el.style.backgroundImage = new StyleBackground(tex);
        }

        private void SetMissionsToast(string message, bool isError = false)
        {
            _missionsToastText = message ?? "";
            _missionsToastIsError = isError;
            if (_missionsToastLabel == null) return;
            if (string.IsNullOrWhiteSpace(_missionsToastText))
            {
                _missionsToastLabel.style.display = DisplayStyle.None;
                return;
            }
            _missionsToastLabel.text = _missionsToastText;
            _missionsToastLabel.RemoveFromClassList("pd-missions-toast-ok");
            _missionsToastLabel.RemoveFromClassList("pd-missions-toast-err");
            _missionsToastLabel.AddToClassList(isError ? "pd-missions-toast-err" : "pd-missions-toast-ok");
            _missionsToastLabel.style.display = DisplayStyle.Flex;
        }

        private void BuildMissionsView(VisualElement parent)
        {
            var s = ResolveSession();
            if (s != null && s.DailyMissions != null && s.Clock != null && s.Galaxy != null)
                DailyMissionSystem.EnsureBoardForDay(s.DailyMissions, s.Clock.Day, s.Galaxy.GalaxySeed);

            var root = new VisualElement { name = "missions_journal_root" };
            root.AddToClassList("pd-missions-root");
            EnsureMissionsStylesheet(root);

            var backdrop = new VisualElement { name = "missions_journal_backdrop", pickingMode = PickingMode.Ignore };
            backdrop.AddToClassList("pd-missions-backdrop");
            ApplyMissionsFrame(backdrop, MissionsBackdropResource);
            root.Add(backdrop);

            var scrim = new VisualElement { pickingMode = PickingMode.Ignore };
            scrim.AddToClassList("pd-missions-scrim");
            root.Add(scrim);

            var shell = new VisualElement { name = "missions_journal_shell" };
            shell.AddToClassList("pd-missions-shell");
            root.Add(shell);

            // 1. BANNER MONUMENTAL DAS CRÔNICAS DE ANU
            shell.Add(BuildMissionsHeroBanner(s));

            // 2. SUB-ABAS GAMIFICADAS (HISTÓRIA · DIÁRIAS · SECUNDÁRIAS)
            shell.Add(BuildMissionsSubTabs(s));

            // 3. TOAST DE FEEDBACK
            _missionsToastLabel = new Label(_missionsToastText) { name = "missions_journal_toast" };
            _missionsToastLabel.AddToClassList("pd-missions-toast");
            if (!string.IsNullOrWhiteSpace(_missionsToastText))
            {
                _missionsToastLabel.AddToClassList(_missionsToastIsError ? "pd-missions-toast-err" : "pd-missions-toast-ok");
                _missionsToastLabel.style.display = DisplayStyle.Flex;
            }
            shell.Add(_missionsToastLabel);

            // 4. CORPO ROLÁVEL
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "missions_journal_scroll" };
            scroll.AddToClassList("pd-missions-scroll");
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            var content = scroll.contentContainer;
            content.style.flexDirection = FlexDirection.Column;
            content.style.paddingRight = 6;
            shell.Add(scroll);

            if (s == null)
            {
                BuildMissionsOfflinePreview(content);
            }
            else if (_missionsSubTabIndex == 0)
            {
                BuildMissionsMainStorySection(content, s);
            }
            else if (_missionsSubTabIndex == 1)
            {
                BuildMissionsDailiesSection(content, s);
            }
            else
            {
                BuildMissionsSideQuestsSection(content, s);
            }

            parent.Add(root);
        }

        private VisualElement BuildMissionsHeroBanner(GameSession s)
        {
            var banner = new VisualElement { name = "missions_hero_banner" };
            banner.AddToClassList("pd-missions-hero-banner");
            ApplyMissionsFrame(banner, MissionsHeroBannerFrameResource);

            var left = new VisualElement();
            left.AddToClassList("pd-missions-hero-left");

            var crestOrb = new VisualElement();
            crestOrb.AddToClassList("pd-missions-crest-orb");
            var crestIcon = new VisualElement();
            crestIcon.AddToClassList("pd-missions-crest-icon");
            ApplyMissionsFrame(crestIcon, MissionsTabIconResource);
            crestOrb.Add(crestIcon);
            left.Add(crestOrb);

            var meta = new VisualElement();
            meta.AddToClassList("pd-missions-hero-meta");

            var eyebrowRow = new VisualElement();
            eyebrowRow.AddToClassList("pd-missions-eyebrow-row");
            var gem = new VisualElement();
            gem.AddToClassList("pd-missions-eyebrow-gem");
            eyebrowRow.Add(gem);
            var eyebrow = new Label("✦ CRÔNICAS DE ANU · CÓDICE DA EXPEDIÇÃO");
            eyebrow.AddToClassList("pd-missions-eyebrow");
            eyebrowRow.Add(eyebrow);
            meta.Add(eyebrowRow);

            var title = new Label("DIÁRIO DE MISSÕES") { name = "missions_hero_title" };
            title.AddToClassList("pd-missions-hero-title");
            meta.Add(title);

            string liveObj = ResolveLiveWorldObjectiveSummary(s);
            var objLbl = new Label(liveObj) { name = "missions_hero_objective" };
            objLbl.AddToClassList("pd-missions-hero-objective");
            meta.Add(objLbl);

            left.Add(meta);
            banner.Add(left);

            // Direita: 7 Fragmentos da Espada do Destino + Pó de Estrela + Sequência Diária
            var right = new VisualElement();
            right.AddToClassList("pd-missions-hero-right");

            int fragments = s?.MainStory?.SwordFragmentsCollected ?? 0;
            int totalFragments = MainStoryChroniclesCatalog.TotalSwordFragments;
            var fragLbl = new Label($"ESPADA DO DESTINO · {fragments}/{totalFragments} FRAGMENTOS");
            fragLbl.AddToClassList("pd-missions-fragments-label");
            right.Add(fragLbl);

            var shardsRow = new VisualElement { name = "missions_sword_fragments_row" };
            shardsRow.AddToClassList("pd-missions-fragments-row");
            for (int i = 0; i < totalFragments; i++)
            {
                var shard = new VisualElement();
                shard.AddToClassList("pd-missions-shard");
                shard.AddToClassList(i < fragments ? "pd-missions-shard-on" : "pd-missions-shard-off");
                shardsRow.Add(shard);
            }
            right.Add(shardsRow);

            var countersRow = new VisualElement();
            countersRow.AddToClassList("pd-missions-counters-row");

            int dust = s != null ? s.CrystalDust : 0;
            countersRow.Add(CreateMissionsCounterPill($"✦ {dust:N0} Pó de Estrela", gold: false));

            int streak = s?.DailyMissions?.DailyStreakDays ?? 0;
            countersRow.Add(CreateMissionsCounterPill($"★ Sequência: {streak}d", gold: true));

            right.Add(countersRow);
            banner.Add(right);

            return banner;
        }

        private static VisualElement CreateMissionsCounterPill(string text, bool gold)
        {
            var pill = new VisualElement();
            pill.AddToClassList("pd-missions-counter-pill");
            if (gold) pill.AddToClassList("pd-missions-counter-pill-gold");
            var lbl = new Label(text);
            lbl.AddToClassList("pd-missions-counter-text");
            pill.Add(lbl);
            return pill;
        }

        private string ResolveLiveWorldObjectiveSummary(GameSession s)
        {
            if (s != null)
            {
                if (s.Journey != null && s.Journey.IsDwarfForgeMissionActive)
                {
                    switch (s.Journey.DwarfForgeMission)
                    {
                        case DwarfForgeMissionStage.TalkToDwarfOnShip:
                            return "◆ Missão Ativa na Nave-Mãe: Fale com o Ferreiro Anão na Sala de Máquinas (Deck 2).";
                        case DwarfForgeMissionStage.OpenDwarfItemShop:
                            return "◆ Missão Ativa na Nave-Mãe: Abra a vitrine de itens do Ferreiro Anão.";
                        case DwarfForgeMissionStage.GoToForgeAndLearn:
                            return "◆ Missão Ativa na Nave-Mãe: Visite a Forja Estelar e aprenda a evoluir equipamentos.";
                    }
                }

                bool phase1Done = (s.Journey != null && s.Journey.Chapter01Completed)
                    || (s.Chapter01Trilogy != null && s.Chapter01Trilogy.Phase1Completed);
                if (!phase1Done && s.Chapter01Trilogy != null && !string.IsNullOrWhiteSpace(s.Chapter01Trilogy.ActiveObjectiveText))
                    return "◆ Khar-Dûn (Capítulo I): " + s.Chapter01Trilogy.ActiveObjectiveText.Trim();

                bool ch2Done = s.Journey != null && s.Journey.Chapter02Completed;
                if (!ch2Done && !string.IsNullOrWhiteSpace(s.VaelMoraProgressSerialized))
                {
                    var vm = VaelMoraProgress.FromSaveString(s.VaelMoraProgressSerialized);
                    if (vm != null && !vm.Chapter02Completed && !vm.VaelDefeated)
                        return "◆ Vael-Mora (Capítulo II): " + vm.GetChronologicalObjectiveSummaryPt();
                }

                var ch = s.MainStory != null ? MainStoryChroniclesCatalog.GetCurrentChapter(s.MainStory) : null;
                if (ch != null && !string.IsNullOrWhiteSpace(ch.ObjectiveSummary))
                    return $"◆ {ch.ActLabel} ({ch.WorldName}): {ch.ObjectiveSummary}";
            }

            if (!string.IsNullOrWhiteSpace(_missionsFallbackObjective))
                return "◆ Objetivo Atual: " + _missionsFallbackObjective.Trim();

            return "◆ Acompanhe a História Principal, Missões Diárias de Pó de Estrela e Provas de Classe.";
        }

        private VisualElement BuildMissionsSubTabs(GameSession s)
        {
            int readyDailies = 0;
            if (s?.DailyMissions?.TodayMissions != null)
            {
                for (int i = 0; i < s.DailyMissions.TodayMissions.Count; i++)
                {
                    var d = s.DailyMissions.TodayMissions[i];
                    if (d != null && d.IsReadyToClaim) readyDailies++;
                }
                if (s.DailyMissions.IsFullChestReady) readyDailies++;
            }

            int readySides = 0;
            if (s?.SideQuests?.AcceptedQuests != null)
            {
                for (int i = 0; i < s.SideQuests.AcceptedQuests.Count; i++)
                {
                    var a = s.SideQuests.AcceptedQuests[i];
                    if (a == null || a.Completed) continue;
                    var def = SideQuestCatalog.Get(a.QuestId);
                    if (def != null && a.Progress >= def.RequiredCount) readySides++;
                }
            }

            int readyMain = 0;
            if (s?.MainStory != null)
            {
                var (_, _, mainReady) = MainStoryChroniclesCatalog.GetChapterProgress(
                    s.MainStory, s.GetHighestBaseUpgradeLevel(), s.Story?.VisitedPlanetIds);
                if (mainReady) readyMain = 1;
            }

            var bar = new VisualElement { name = "missions_subtabs_bar" };
            bar.AddToClassList("pd-missions-subtabs");

            AddMissionsSubTab(bar, 0, "✦ HISTÓRIA PRINCIPAL", readyMain, isLast: false);
            AddMissionsSubTab(bar, 1, "◈ MISSÕES DIÁRIAS", readyDailies, isLast: false);
            AddMissionsSubTab(bar, 2, "◇ SECUNDÁRIAS & CLASSES", readySides, isLast: true);

            return bar;
        }

        private void AddMissionsSubTab(VisualElement bar, int idx, string label, int readyCount, bool isLast)
        {
            bool active = _missionsSubTabIndex == idx;
            var btn = new Button(() =>
            {
                _missionsSubTabIndex = idx;
                SetMissionsToast("");
                RefreshActiveTabContent();
            })
            {
                name = $"missions_subtab_{idx}",
                text = ""
            };
            btn.AddToClassList("pd-missions-subtab-btn");
            if (active) btn.AddToClassList("pd-missions-subtab-btn-active");
            if (isLast) btn.style.marginRight = 0;

            var lbl = new Label(label) { pickingMode = PickingMode.Ignore };
            lbl.AddToClassList("pd-missions-subtab-label");
            btn.Add(lbl);

            if (readyCount > 0)
            {
                var badge = new Label(readyCount == 1 ? "PRONTA!" : $"{readyCount} PRONTAS!") { pickingMode = PickingMode.Ignore };
                badge.AddToClassList("pd-missions-ready-badge");
                btn.Add(badge);
            }

            bar.Add(btn);
        }

        private void BuildMissionsOfflinePreview(VisualElement content)
        {
            var card = CreateMissionsCard(gold: true);
            card.name = "missions_offline_card";
            card.Add(CreateMissionsTagRow("✦ CRÔNICAS DE ANU", "PRÉVIA DO CÓDICE", cyan: true));
            var title = new Label("Nenhuma campanha carregada no momento.");
            title.AddToClassList("pd-missions-card-title");
            card.Add(title);
            var sub = new Label("Inicie ou continue sua jornada para acompanhar capítulos, enigmas, dilemas morais, missões diárias de Pó de Estrela e provas de desbloqueio de classes.");
            sub.AddToClassList("pd-missions-card-subtitle");
            card.Add(sub);
            content.Add(card);
        }

        private void BuildMissionsMainStorySection(VisualElement content, GameSession s)
        {
            // Card vivo da expedição planetária atual (Vael-Mora com as 3 Chaves OU Khar-Dûn)
            BuildActivePlanetExpeditionCard(content, s);

            var ch = s.MainStory != null ? MainStoryChroniclesCatalog.GetCurrentChapter(s.MainStory) : null;
            if (ch == null)
            {
                var doneCard = CreateMissionsCard(ready: true);
                doneCard.name = "missions_story_completed_card";
                doneCard.Add(CreateMissionsTagRow("★ EPÍLOGO CONCLUÍDO", "A ESPIRAL DA BORBOLETA", emerald: true));
                var doneTitle = new Label("CRÔNICAS DE ANU CONCLUÍDAS!");
                doneTitle.AddToClassList("pd-missions-card-title");
                doneCard.Add(doneTitle);
                var doneSub = new Label($"Todos os {s.MainStory?.SwordFragmentsCollected ?? MainStoryChroniclesCatalog.TotalSwordFragments}/{MainStoryChroniclesCatalog.TotalSwordFragments} Fragmentos da Espada do Destino foram reunidos. O universo está livre para sua exploração.");
                doneSub.AddToClassList("pd-missions-card-subtitle");
                doneCard.Add(doneSub);
                content.Add(doneCard);
                BuildChapterTimelineStrip(content, s);
                return;
            }

            var (curr, req, ready) = MainStoryChroniclesCatalog.GetChapterProgress(
                s.MainStory, s.GetHighestBaseUpgradeLevel(), s.Story?.VisitedPlanetIds);

            // Layout 2 colunas: Dossiê Principal do Capítulo à esquerda + Enigma & Dilema à direita
            var split = new VisualElement { name = "missions_story_split" };
            split.AddToClassList("pd-missions-split-row");

            var mainCol = new VisualElement();
            mainCol.AddToClassList("pd-missions-col-main");

            var mainCard = CreateMissionsCard(gold: !ready, ready: ready);
            mainCard.name = "missions_main_chapter_card";
            mainCard.Add(CreateMissionsTagRow($"◆ {ch.ActLabel}", ch.WorldName, emerald: ready));

            var chTitle = new Label(ch.Title);
            chTitle.AddToClassList("pd-missions-card-title");
            mainCard.Add(chTitle);

            if (!string.IsNullOrWhiteSpace(ch.BoardSequenceSummary))
            {
                var routeLbl = new Label("Rota: " + ch.BoardSequenceSummary);
                routeLbl.AddToClassList("pd-missions-card-subtitle");
                mainCard.Add(routeLbl);
            }

            if (!string.IsNullOrWhiteSpace(ch.OpeningDialogue))
            {
                var quoteBox = new VisualElement();
                quoteBox.AddToClassList("pd-missions-quote-box");
                var qTxt = new Label($"\"{ch.OpeningDialogue}\"");
                qTxt.AddToClassList("pd-missions-quote-text");
                quoteBox.Add(qTxt);
                if (!string.IsNullOrWhiteSpace(ch.SpeakerName))
                {
                    var qSpk = new Label("— " + ch.SpeakerName);
                    qSpk.AddToClassList("pd-missions-quote-speaker");
                    quoteBox.Add(qSpk);
                }
                mainCard.Add(quoteBox);
            }

            var objHeader = new VisualElement();
            objHeader.AddToClassList("pd-missions-card-header");
            var objLbl = new Label($"Objetivo Principal: {ch.ObjectiveSummary}");
            objLbl.AddToClassList("pd-missions-card-subtitle");
            objLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            objLbl.style.color = ready ? new Color(0.56f, 1.00f, 0.80f, 1f) : new Color(0.95f, 0.97f, 1.00f, 1f);
            objLbl.style.flexShrink = 1;
            objHeader.Add(objLbl);

            var countTag = new Label($"{curr} / {req}");
            countTag.AddToClassList("pd-missions-tag-pill");
            if (ready) countTag.AddToClassList("pd-missions-tag-emerald");
            objHeader.Add(countTag);
            mainCard.Add(objHeader);

            float ratio = req > 0 ? Mathf.Clamp01(curr / (float)req) : 0f;
            mainCard.Add(CreateMissionsProgressBar(ratio, ready ? "pd-missions-progress-fill-emerald" : null));

            // Medalhões de Recompensa
            var rewRow = new VisualElement();
            rewRow.AddToClassList("pd-missions-rewards-row");
            if (ch.RewardCrystalDust > 0) rewRow.Add(CreateMissionsRewardChip($"✦ +{ch.RewardCrystalDust} Pó de Estrela", "pd-missions-chip-dust"));
            if (ch.RewardGold > 0) rewRow.Add(CreateMissionsRewardChip($"◈ +{ch.RewardGold:N0} Soberanos", "pd-missions-chip-gold"));
            if (ch.RewardXp > 0) rewRow.Add(CreateMissionsRewardChip($"★ +{ch.RewardXp} Experiência", "pd-missions-chip-xp"));
            if (ch.RewardJp > 0) rewRow.Add(CreateMissionsRewardChip($"❖ +{ch.RewardJp} Pontos de Classe", "pd-missions-chip-jp"));
            mainCard.Add(rewRow);

            // Códice da Borboleta (Ensinamento do Capítulo)
            if (!string.IsNullOrWhiteSpace(ch.LifeLessonTitle) && !string.IsNullOrWhiteSpace(ch.LifeLessonTeaching))
            {
                var codexBox = new VisualElement();
                codexBox.AddToClassList("pd-missions-quote-box");
                codexBox.style.borderLeftColor = new Color(0.46f, 0.86f, 1.00f, 0.85f);
                var ct = new Label($"✧ Códice da Borboleta · {ch.LifeLessonTitle}");
                ct.AddToClassList("pd-missions-quote-speaker");
                ct.style.color = new Color(0.62f, 0.92f, 1.00f, 1f);
                ct.style.marginTop = 0;
                codexBox.Add(ct);
                var cb = new Label(ch.LifeLessonTeaching);
                cb.AddToClassList("pd-missions-quote-text");
                cb.style.marginTop = 3;
                codexBox.Add(cb);
                mainCard.Add(codexBox);
            }

            var claimRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.FlexEnd, marginTop = 8 } };
            var claimBtn = CreateMissionsCtaButton(
                ready ? $"✦ CONCLUIR {ch.ActLabel} E RESGATAR" : "OBJETIVO EM ANDAMENTO",
                ready ? "pd-missions-cta-emerald" : "pd-missions-cta-locked",
                () =>
                {
                    var r = s.ClaimCurrentMainStoryChapter();
                    SetMissionsToast(r.Message, !r.Ok);
                    RefreshActiveTabContent();
                });
            claimBtn.name = "missions_claim_chapter_btn";
            claimBtn.SetEnabled(ready);
            claimRow.Add(claimBtn);
            mainCard.Add(claimRow);

            mainCol.Add(mainCard);
            split.Add(mainCol);

            // Coluna Direita: Enigma Integrado + Dilema de Peso Real
            var sideCol = new VisualElement();
            sideCol.AddToClassList("pd-missions-col-side");

            if (!string.IsNullOrWhiteSpace(ch.PuzzleTitle))
            {
                bool solved = s.MainStory != null && s.MainStory.ChapterPuzzleSolved;
                var puzCard = CreateMissionsCard(ready: solved);
                puzCard.name = "missions_enigma_card";
                puzCard.Add(CreateMissionsTagRow("✧ ENIGMA INTEGRADO", solved ? "✓ DECIFRADO" : "PENDENTE", cyan: !solved, emerald: solved));
                var pt = new Label(ch.PuzzleTitle);
                pt.AddToClassList("pd-missions-card-title");
                pt.style.fontSize = 15;
                puzCard.Add(pt);
                if (!string.IsNullOrWhiteSpace(ch.PuzzleDescription))
                {
                    var pd = new Label(ch.PuzzleDescription);
                    pd.AddToClassList("pd-missions-card-subtitle");
                    puzCard.Add(pd);
                }
                if (!solved)
                {
                    var puzAct = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.FlexEnd, marginTop = 10 } };
                    var puzBtn = CreateMissionsCtaButton("✧ DECIFRAR ENIGMA", "pd-missions-cta-cyan", () =>
                    {
                        var r = s.SolveCurrentMainStoryPuzzle();
                        SetMissionsToast(r.Message, !r.Ok);
                        RefreshActiveTabContent();
                    });
                    puzBtn.name = "missions_solve_puzzle_btn";
                    puzAct.Add(puzBtn);
                    puzCard.Add(puzAct);
                }
                sideCol.Add(puzCard);
            }

            if (ch.AnchorSpec != null)
            {
                var dilCard = CreateMissionsCard(gold: true);
                dilCard.name = "missions_dilemma_card";
                string role = !string.IsNullOrWhiteSpace(ch.AnchorSpec.RoleTitle) ? ch.AnchorSpec.RoleTitle : "Personagem-Âncora";
                dilCard.Add(CreateMissionsTagRow("⚖ DILEMA DE PESO REAL", role));

                var dt = new Label(ch.AnchorSpec.AnchorNpcName);
                dt.AddToClassList("pd-missions-card-title");
                dt.style.fontSize = 15.5f;
                dilCard.Add(dt);

                var dd = new Label(ch.AnchorSpec.DilemmaSummary);
                dd.AddToClassList("pd-missions-card-subtitle");
                dd.style.marginBottom = 10;
                dilCard.Add(dd);

                AddMissionsStancePillar(
                    dilCard, s, ChapterConsequenceStance.ShortcutAtCost,
                    "Atalho Direto (1.0× Inimigos)",
                    !string.IsNullOrWhiteSpace(ch.AnchorSpec.ShortcutOptionLabel) ? ch.AnchorSpec.ShortcutOptionLabel : "Caminho rápido com sacrifício do personagem-âncora.",
                    "pd-missions-stance-shortcut");

                AddMissionsStancePillar(
                    dilCard, s, ChapterConsequenceStance.CompassionBrutalHorde,
                    "Provação da Compaixão (Horda Brutal)",
                    !string.IsNullOrWhiteSpace(ch.AnchorSpec.CompassionOptionLabel) ? ch.AnchorSpec.CompassionOptionLabel : "Enfrente uma horda brutal para salvar o personagem-âncora.",
                    "pd-missions-stance-compassion");

                AddMissionsStancePillar(
                    dilCard, s, ChapterConsequenceStance.AwakenedThirdWay,
                    "Terceira Via (Requer Enigma)",
                    !string.IsNullOrWhiteSpace(ch.AnchorSpec.ThirdWayOptionLabel) ? ch.AnchorSpec.ThirdWayOptionLabel : "Use o Enigma decifrado para vencer com maestria tática.",
                    "pd-missions-stance-thirdway");

                sideCol.Add(dilCard);
            }

            split.Add(sideCol);
            content.Add(split);

            // Linha do tempo de todos os capítulos da saga
            BuildChapterTimelineStrip(content, s);
        }

        private void BuildActivePlanetExpeditionCard(VisualElement content, GameSession s)
        {
            if (s == null) return;

            bool phase1Done = (s.Journey != null && s.Journey.Chapter01Completed)
                || (s.Chapter01Trilogy != null && s.Chapter01Trilogy.Phase1Completed);
            if (!phase1Done && s.Chapter01Trilogy != null && !string.IsNullOrWhiteSpace(s.Chapter01Trilogy.ActiveObjectiveText))
            {
                var card = CreateMissionsCard(gold: true);
                card.name = "missions_khardun_expedition_card";
                card.Add(CreateMissionsTagRow("◆ EXPEDIÇÃO PLANETÁRIA · KHAR-DÛN", "CAPÍTULO I ATIVO", cyan: true));
                var t = new Label(s.Chapter01Trilogy.ActiveObjectiveText);
                t.AddToClassList("pd-missions-card-title");
                t.style.fontSize = 15.5f;
                card.Add(t);
                content.Add(card);
                return;
            }

            bool ch2Done = s.Journey != null && s.Journey.Chapter02Completed;
            if (!ch2Done && !string.IsNullOrWhiteSpace(s.VaelMoraProgressSerialized))
            {
                var vm = VaelMoraProgress.FromSaveString(s.VaelMoraProgressSerialized);
                if (vm != null && !vm.Chapter02Completed && !vm.VaelDefeated)
                {
                    var card = CreateMissionsCard(gold: true);
                    card.name = "missions_vaelmora_expedition_card";
                    card.Add(CreateMissionsTagRow("◆ EXPEDIÇÃO PLANETÁRIA · VAEL-MORA", $"CHAVES {vm.KeysOwned}/3", cyan: vm.KeysOwned < 3, emerald: vm.KeysOwned >= 3));

                    var t = new Label(vm.GetChronologicalStepTitlePt());
                    t.AddToClassList("pd-missions-card-title");
                    t.style.fontSize = 15.5f;
                    card.Add(t);

                    var sub = new Label(vm.GetChronologicalObjectiveSummaryPt());
                    sub.AddToClassList("pd-missions-card-subtitle");
                    card.Add(sub);

                    var keysRow = new VisualElement();
                    keysRow.AddToClassList("pd-missions-keys-row");
                    AddKeyPill(keysRow, "Chave do Gigante Árvore", vm.HasKey(VaelMoraGuardian.GiganteArvore));
                    AddKeyPill(keysRow, "Chave da Serpente Tricéfala", vm.HasKey(VaelMoraGuardian.SerpenteTresCabecas));
                    AddKeyPill(keysRow, "Chave do Slime Cósmico", vm.HasKey(VaelMoraGuardian.SlimeCosmico));
                    card.Add(keysRow);

                    content.Add(card);
                }
            }
        }

        private static void AddKeyPill(VisualElement row, string label, bool owned)
        {
            var pill = new Label(owned ? $"✓ {label}" : $"◇ {label}");
            pill.AddToClassList("pd-missions-key-pill");
            pill.AddToClassList(owned ? "pd-missions-key-owned" : "pd-missions-key-missing");
            row.Add(pill);
        }

        private void AddMissionsStancePillar(
            VisualElement parent,
            GameSession s,
            ChapterConsequenceStance stance,
            string title,
            string desc,
            string toneClass)
        {
            bool selected = s.MainStory != null && s.MainStory.SelectedChapterStance == stance;
            var btn = new Button(() =>
            {
                var r = s.SelectMainStoryStance(stance);
                SetMissionsToast(r.Message, !r.Ok);
                RefreshActiveTabContent();
            })
            { text = "" };
            btn.AddToClassList("pd-missions-stance-btn");
            btn.AddToClassList(toneClass);
            if (selected) btn.AddToClassList("pd-missions-stance-selected");

            var tLbl = new Label(selected ? $"✓ {title} (ATIVA)" : title) { pickingMode = PickingMode.Ignore };
            tLbl.AddToClassList("pd-missions-stance-title");
            btn.Add(tLbl);

            var dLbl = new Label(desc) { pickingMode = PickingMode.Ignore };
            dLbl.AddToClassList("pd-missions-stance-desc");
            btn.Add(dLbl);

            parent.Add(btn);
        }

        private static void BuildChapterTimelineStrip(VisualElement content, GameSession s)
        {
            var chapters = MainStoryChroniclesCatalog.Chapters;
            if (chapters == null || chapters.Count == 0) return;
            var currentCh = s?.MainStory != null ? MainStoryChroniclesCatalog.GetCurrentChapter(s.MainStory) : null;
            int curIdx = currentCh != null ? currentCh.ChapterIndex : (s?.MainStory != null ? s.MainStory.CurrentChapterIndex : 0);
            bool allDone = s?.MainStory != null && (s.MainStory.ChroniclesCompleted || currentCh == null);

            var strip = new VisualElement { name = "missions_chapter_timeline" };
            strip.AddToClassList("pd-missions-timeline-bar");

            for (int i = 0; i < chapters.Count; i++)
            {
                var c = chapters[i];
                if (c == null) continue;
                bool doneById = s?.MainStory?.CompletedChapterIds != null && s.MainStory.CompletedChapterIds.Contains(c.ChapterId);
                bool done = allDone || doneById || i < curIdx;
                bool active = !allDone && !done && i == curIdx;
                string prefix = done ? "✓ " : (active ? "✦ " : "");
                var node = new Label($"{prefix}{c.ActLabel}");
                node.AddToClassList("pd-missions-timeline-node");
                node.AddToClassList(done ? "pd-missions-node-done" : (active ? "pd-missions-node-active" : "pd-missions-node-future"));
                node.tooltip = $"{c.ActLabel}: {c.Title} ({c.WorldName})";
                strip.Add(node);
            }
            content.Add(strip);
        }

        private void BuildMissionsDailiesSection(VisualElement content, GameSession s)
        {
            var board = s.DailyMissions;
            if (board == null || board.TodayMissions == null) return;

            // Baú Cósmico Diário 5/5 com arte exclusiva
            int total = Math.Max(1, board.TodayMissions.Count);
            int claimed = board.ClaimedCountToday;
            int streakPct = Mathf.RoundToInt((board.StreakCrystalDustMultiplier - 1f) * 100f);

            var vault = new VisualElement { name = "missions_daily_vault_card" };
            vault.AddToClassList("pd-missions-vault-card");
            ApplyMissionsFrame(vault, MissionsHeroBannerFrameResource);

            var vaultLeft = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexGrow = 1, flexShrink = 1, marginRight = 14 } };
            var chestIcon = new VisualElement();
            chestIcon.AddToClassList("pd-missions-vault-icon");
            ApplyMissionsFrame(chestIcon, MissionsVaultChestIconResource);
            vaultLeft.Add(chestIcon);

            var vaultMeta = new VisualElement { style = { flexDirection = FlexDirection.Column, flexGrow = 1, flexShrink = 1 } };
            var vaultTitle = new Label($"★ BAÚ CÓSMICO DIÁRIO ({claimed}/{total})");
            vaultTitle.AddToClassList("pd-missions-card-title");
            vaultTitle.style.fontSize = 16;
            vaultMeta.Add(vaultTitle);

            var vaultSub = new Label($"Sequência ativa: {board.DailyStreakDays} dias (+{streakPct}% bônus de Pó de Estrela) · Prêmio 5/5: +{DailyMissionSystem.DailyChestBaseCrystalDust} Pó e +{DailyMissionSystem.DailyChestBaseGold:N0} Soberanos");
            vaultSub.AddToClassList("pd-missions-card-subtitle");
            vaultMeta.Add(vaultSub);

            var pipsRow = new VisualElement();
            pipsRow.AddToClassList("pd-missions-pips-row");
            for (int p = 0; p < total; p++)
            {
                var pip = new VisualElement();
                pip.AddToClassList("pd-missions-pip");
                pip.AddToClassList(p < claimed ? "pd-missions-pip-filled" : "pd-missions-pip-empty");
                if (p == total - 1) pip.style.marginRight = 0;
                pipsRow.Add(pip);
            }
            vaultMeta.Add(pipsRow);
            vaultLeft.Add(vaultMeta);
            vault.Add(vaultLeft);

            if (board.IsFullChestReady)
            {
                var openBtn = CreateMissionsCtaButton("✦ ABRIR BAÚ 5/5", "pd-missions-cta-gold", () =>
                {
                    var r = s.ClaimDailyCompletionChest();
                    SetMissionsToast(r.Message, !r.Ok);
                    RefreshActiveTabContent();
                });
                openBtn.name = "missions_open_daily_chest_btn";
                vault.Add(openBtn);
            }
            else if (board.FullCompletionChestClaimed)
            {
                var donePill = new Label("✓ BAÚ RESGATADO HOJE");
                donePill.AddToClassList("pd-missions-tag-pill");
                donePill.AddToClassList("pd-missions-tag-emerald");
                vault.Add(donePill);
            }
            else
            {
                var remPill = new Label($"FALTAM {Math.Max(0, total - claimed)}");
                remPill.AddToClassList("pd-missions-tag-pill");
                vault.Add(remPill);
            }
            content.Add(vault);

            // Grade 2 colunas de missões diárias
            var grid = new VisualElement { name = "missions_dailies_grid" };
            grid.AddToClassList("pd-missions-grid-2col");

            for (int i = 0; i < board.TodayMissions.Count; i++)
            {
                var d = board.TodayMissions[i];
                if (d == null) continue;
                bool ready = d.IsReadyToClaim;
                var card = CreateMissionsCard(ready: ready, done: d.Claimed);
                card.AddToClassList("pd-missions-grid-card");

                string statusTag = d.Claimed ? "✓ CONCLUÍDA" : (ready ? "✦ PRONTA!" : $"{d.CurrentCount} / {d.TargetCount}");
                card.Add(CreateMissionsTagRow("◈ MISSÃO DIÁRIA", statusTag, cyan: !ready && !d.Claimed, emerald: ready || d.Claimed));

                var title = new Label(d.Title);
                title.AddToClassList("pd-missions-card-title");
                title.style.fontSize = 15;
                card.Add(title);

                var desc = new Label(d.Description);
                desc.AddToClassList("pd-missions-card-subtitle");
                card.Add(desc);

                float ratio = d.TargetCount > 0 ? Mathf.Clamp01(d.CurrentCount / (float)d.TargetCount) : 1f;
                card.Add(CreateMissionsProgressBar(ratio, ready || d.Claimed ? "pd-missions-progress-fill-emerald" : "pd-missions-progress-fill-cyan"));

                var footer = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginTop = 6 } };
                var rewRow = new VisualElement();
                rewRow.AddToClassList("pd-missions-rewards-row");
                rewRow.style.marginTop = 0;
                int dust = Mathf.Max(1, Mathf.RoundToInt(d.RewardCrystalDust * board.StreakCrystalDustMultiplier));
                rewRow.Add(CreateMissionsRewardChip($"✦ +{dust} Pó", "pd-missions-chip-dust"));
                if (d.RewardGold > 0) rewRow.Add(CreateMissionsRewardChip($"◈ +{d.RewardGold:N0} Soberanos", "pd-missions-chip-gold"));
                if (d.RewardJp > 0) rewRow.Add(CreateMissionsRewardChip($"❖ +{d.RewardJp} Pontos de Classe", "pd-missions-chip-jp"));
                footer.Add(rewRow);

                if (ready)
                {
                    string tid = d.TemplateId;
                    footer.Add(CreateMissionsCtaButton("✦ RESGATAR", "pd-missions-cta-emerald", () =>
                    {
                        var r = s.ClaimDailyMission(tid);
                        SetMissionsToast(r.Message, !r.Ok);
                        RefreshActiveTabContent();
                    }));
                }
                card.Add(footer);
                grid.Add(card);
            }

            content.Add(grid);
        }

        private void BuildMissionsSideQuestsSection(VisualElement content, GameSession s)
        {
            if (s.SideQuests == null) return;
            int chap = s.MainStory != null ? s.MainStory.CurrentChapterIndex : 0;
            var all = SideQuestCatalog.AllQuests;

            var grid = new VisualElement { name = "missions_sidequests_grid" };
            grid.AddToClassList("pd-missions-grid-2col");

            int visibleCount = 0;
            for (int i = 0; i < all.Count; i++)
            {
                var q = all[i];
                if (q == null) continue;
                var status = SideQuestCatalog.GetStatus(s.SideQuests, q.QuestId, chap);
                if (status == SideQuestStatus.Locked) continue;
                visibleCount++;

                var acc = s.SideQuests.AcceptedQuests?.Find(a => a.QuestId == q.QuestId);
                int prog = acc != null ? acc.Progress : 0;
                bool ready = status == SideQuestStatus.ReadyToClaim;
                bool completed = status == SideQuestStatus.Completed;
                bool hasClassUnlock = !string.IsNullOrWhiteSpace(q.UnlocksClassDisplayName);

                var card = CreateMissionsCard(gold: hasClassUnlock && !ready && !completed, ready: ready, done: completed);
                card.AddToClassList("pd-missions-grid-card");

                string leftTag = hasClassUnlock ? $"✦ PROVA DE CLASSE · {q.UnlocksClassDisplayName}" : "◇ CONTRATO DO MUNDO";
                string rightTag = completed ? "✓ CONCLUÍDA" : (ready ? "✦ PRONTA!" : (status == SideQuestStatus.Available ? "DISPONÍVEL" : $"{prog} / {q.RequiredCount}"));
                card.Add(CreateMissionsTagRow(leftTag, rightTag, cyan: status == SideQuestStatus.Active, emerald: ready || completed));

                var title = new Label(q.Title);
                title.AddToClassList("pd-missions-card-title");
                title.style.fontSize = 15;
                card.Add(title);

                var desc = new Label(q.ObjectiveSummary);
                desc.AddToClassList("pd-missions-card-subtitle");
                card.Add(desc);

                if (status == SideQuestStatus.Active || ready || completed)
                {
                    float ratio = q.RequiredCount > 0 ? Mathf.Clamp01((completed ? q.RequiredCount : prog) / (float)q.RequiredCount) : 1f;
                    card.Add(CreateMissionsProgressBar(ratio, ready || completed ? "pd-missions-progress-fill-emerald" : "pd-missions-progress-fill-cyan"));
                }

                var footer = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, justifyContent = Justify.SpaceBetween, marginTop = 6 } };
                var rewRow = new VisualElement();
                rewRow.AddToClassList("pd-missions-rewards-row");
                rewRow.style.marginTop = 0;
                if (q.RewardCrystalDust > 0) rewRow.Add(CreateMissionsRewardChip($"✦ +{q.RewardCrystalDust} Pó", "pd-missions-chip-dust"));
                if (q.RewardGold > 0) rewRow.Add(CreateMissionsRewardChip($"◈ +{q.RewardGold:N0} Soberanos", "pd-missions-chip-gold"));
                if (q.RewardXp > 0) rewRow.Add(CreateMissionsRewardChip($"★ +{q.RewardXp} Experiência", "pd-missions-chip-xp"));
                footer.Add(rewRow);

                string qid = q.QuestId;
                if (ready)
                {
                    footer.Add(CreateMissionsCtaButton("✦ RESGATAR", "pd-missions-cta-emerald", () =>
                    {
                        var r = s.ClaimSideQuest(qid);
                        SetMissionsToast(r.Message, !r.Ok);
                        RefreshActiveTabContent();
                    }));
                }
                else if (status == SideQuestStatus.Available)
                {
                    footer.Add(CreateMissionsCtaButton("ACEITAR MISSÃO", "pd-missions-cta-cyan", () =>
                    {
                        var r = s.AcceptSideQuest(qid);
                        SetMissionsToast(r.Message, !r.Ok);
                        RefreshActiveTabContent();
                    }));
                }
                card.Add(footer);
                grid.Add(card);
            }

            if (visibleCount == 0)
            {
                var emptyCard = CreateMissionsCard();
                var emptyLbl = new Label("Avance na História Principal para desbloquear novas provas de classe e contratos.");
                emptyLbl.AddToClassList("pd-missions-card-subtitle");
                emptyCard.Add(emptyLbl);
                content.Add(emptyCard);
                return;
            }

            content.Add(grid);
        }

        private static VisualElement CreateMissionsCard(bool gold = false, bool ready = false, bool done = false)
        {
            var card = new VisualElement();
            card.AddToClassList("pd-missions-card");
            if (gold) card.AddToClassList("pd-missions-card-gold");
            if (ready) card.AddToClassList("pd-missions-card-ready");
            if (done) card.AddToClassList("pd-missions-card-done");
            ApplyMissionsFrame(card, MissionsCardFrameResource);
            return card;
        }

        private static VisualElement CreateMissionsTagRow(string leftText, string rightText, bool cyan = false, bool emerald = false)
        {
            var row = new VisualElement();
            row.AddToClassList("pd-missions-card-header");
            var left = new Label(leftText ?? "");
            left.AddToClassList("pd-missions-tag-pill");
            row.Add(left);

            var right = new Label(rightText ?? "");
            right.AddToClassList("pd-missions-tag-pill");
            if (emerald) right.AddToClassList("pd-missions-tag-emerald");
            else if (cyan) right.AddToClassList("pd-missions-tag-cyan");
            row.Add(right);
            return row;
        }

        private static VisualElement CreateMissionsProgressBar(float ratio01, string fillToneClass = null)
        {
            var rail = new VisualElement();
            rail.AddToClassList("pd-missions-progress-rail");
            var fill = new VisualElement();
            fill.AddToClassList("pd-missions-progress-fill");
            if (!string.IsNullOrEmpty(fillToneClass))
                fill.AddToClassList(fillToneClass);
            fill.style.width = Length.Percent(Mathf.Clamp01(ratio01) * 100f);
            rail.Add(fill);
            return rail;
        }

        private static Label CreateMissionsRewardChip(string text, string toneClass)
        {
            var chip = new Label(text ?? "");
            chip.AddToClassList("pd-missions-reward-chip");
            chip.AddToClassList(toneClass);
            return chip;
        }

        private static Button CreateMissionsCtaButton(string text, string toneClass, Action onClick)
        {
            var btn = new Button(() => onClick?.Invoke()) { text = text };
            btn.AddToClassList("pd-missions-cta-btn");
            btn.AddToClassList(toneClass);
            return btn;
        }
    }
}
