using PlanetDiscover.Core;
using PlanetDiscover.Presentation.Input;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>Aba da Ficha do herói que precisa estar aberta durante o passo do guia de pontos.</summary>
    public enum LevelUpTutorialTab
    {
        None = 0,
        Attributes = 1,
        SkillTree = 2,
        AutoEvolution = 3
    }

    /// <summary>O que o spotlight recorta: nada (cartão centralizado), o botão da aba, ou o 1º elemento real encontrado pelo nome.</summary>
    public enum LevelUpTutorialTargetKind
    {
        None = 0,
        TabButton = 1,
        Elements = 2
    }

    public struct LevelUpTutorialStep
    {
        public LevelUpTutorialTab Tab;
        public LevelUpTutorialTargetKind TargetKind;
        /// <summary>Nomes (name) de elementos REAIS do SplitCharacterModalPanel, tentados em ordem até achar um visível.</summary>
        public string[] ElementNames;
        public Color Accent;
        public string Title;
        public string Body;
        public string Tip;
    }

    /// <summary>
    /// Conteúdo (PT-BR + EN, demais idiomas via LocalizationCatalog.T) do guia "pontos de atributo e de skill" que abre no nível 2.
    /// Os números dos atributos vêm do que a ficha realmente aplica (GetAttributePerPointShortHint) e os nomes de elementos
    /// citados em <see cref="AllElementNames"/> existem no SplitCharacterModalPanel (teste de deriva confere o código-fonte).
    /// Evite o caractere '&lt;' nos textos: o efeito de digitação usa rich text para esconder o restante da fala.
    /// </summary>
    public static class LevelUpPointsTutorialContent
    {
        public const int StepCount = 17;

        public const string ElPointsCrest = "levelup_points_crest";
        public const string ElAttrList = "levelup_attributes_list";
        public const string ElAttrPlusFirst = "attr_plus_str";
        public const string ElAttrRowFirst = "attr_row_str";
        public const string ElCommitSave = "btn_attr_commit_save";
        public const string ElCommitBar = "levelup_commit_bar";
        public const string ElJpBadge = "skill_tree_jp_badge";
        public const string ElSpentBadge = "skill_tree_spent_badge";
        public const string ElUpgradeBtn = "skill_tree_upgrade_btn";
        public const string ElInspector = "skill_tree_inspector";
        public const string ElTreeScroll = "skill_tree_scroll";
        public const string ElTabsBar = "character_sidebar_tabs";
        public const string ElAutoOpenBtn = "btn_open_auto_levelup_modal";
        public const string ElAutoModal = "auto_levelup_destiny_modal";
        public const string ElAutoCardsRow = "auto_levelup_destiny_cards_row";
        public const string ElAutoFooter = "auto_levelup_footer";
        public const string ElAutoDisableBtn = "btn_auto_levelup_disable";
        public const string ElAutoCloseBtn = "btn_auto_levelup_close";

        /// <summary>Todo nome de elemento usado pelo guia (o teste confere que cada um ainda existe no código da ficha).</summary>
        public static readonly string[] AllElementNames =
        {
            ElPointsCrest, ElAttrList, ElAttrPlusFirst, ElAttrRowFirst, ElCommitSave, ElCommitBar,
            ElJpBadge, ElSpentBadge, ElUpgradeBtn, ElInspector, ElTreeScroll, ElTabsBar,
            ElAutoOpenBtn, ElAutoModal, ElAutoCardsRow, ElAutoFooter, ElAutoDisableBtn, ElAutoCloseBtn
        };

        private static string T(string pt, string en) => LocalizationCatalog.T(pt, en);

        /// <summary>"[C]" mesmo se o keycap vier sem colchetes; cai no padrão se o mapa não responder.</summary>
        public static string Key(GameInputAction action, string fallback)
        {
            string cap = null;
            try { cap = GameInputBindings.KeycapOf(action); } catch { cap = null; }
            if (string.IsNullOrWhiteSpace(cap)) cap = fallback;
            cap = cap.Trim();
            return cap.Length > 0 && cap[0] == '[' ? cap : "[" + cap + "]";
        }

        public static LevelUpTutorialStep Get(int index, int level = 2)
        {
            int lv = Mathf.Max(LevelUpPointsTutorialRules.MinLevel, level);
            string kSheet = Key(GameInputAction.CharacterSheet, "C");
            string kAttr = Key(GameInputAction.Attributes, "P");
            string kSkills = Key(GameInputAction.SkillTree, "K");
            string kS1 = Key(GameInputAction.Skill1, "1");
            string kS8 = Key(GameInputAction.Skill8, "8");
            Color gold = CosmicTheme.Gold;
            Color cyan = CosmicTheme.Cyan;

            var s = new LevelUpTutorialStep { Accent = gold, Tab = LevelUpTutorialTab.None, TargetKind = LevelUpTutorialTargetKind.None, ElementNames = new string[0] };
            switch (index)
            {
                case 0:
                    s.Title = T("NÍVEL " + lv + " ALCANÇADO!", "LEVEL " + lv + " REACHED!");
                    s.Body = T(
                        "Parabéns, herói! Você evoluiu e ficou mais forte. A cada nível você ganha pontos para moldar o personagem do seu jeito. Vou te mostrar rapidinho como usá-los.",
                        "Congratulations, hero! You leveled up and grew stronger. Every level gives you points to shape your character your way. Let me quickly show you how to use them.");
                    s.Tip = T("Guia obrigatório no primeiro nível · Reveja depois em Configurações.", "Required guide on your first level-up · Replay later in Settings.");
                    break;
                case 1:
                    s.Accent = cyan;
                    s.Title = T("DOIS TIPOS DE PONTOS", "TWO KINDS OF POINTS");
                    s.Body = T(
                        "ATRIBUTOS: você ganha 3 pontos a cada nível e gasta na aba NÍVEL (Força, Vitalidade, Destreza e outros).\n\nSKILLS: os pontos de habilidade são os JP, que você ganha em combate e gasta na aba MAGIAS para aprender e evoluir habilidades.",
                        "ATTRIBUTES: you get 3 points every level and spend them in the LEVEL tab (Strength, Stamina, Dexterity and more).\n\nSKILLS: skill points are JP, earned in combat and spent in the SKILLS tab to learn and upgrade abilities.");
                    s.Tip = T("Atributos: 3 por nível  ·  Skills: JP", "Attributes: 3 per level  ·  Skills: JP");
                    break;
                case 2:
                    s.Title = T("ABRA A FICHA DO HERÓI", "OPEN THE HERO SHEET");
                    s.Body = T(
                        "Aperte " + kSheet + " (ou " + kAttr + ") para abrir a Ficha na aba NÍVEL e " + kSkills + " para ir direto à árvore de habilidades. Aperte de novo para fechar. Agora vou abrir a ficha para você.",
                        "Press " + kSheet + " (or " + kAttr + ") to open the Sheet on the LEVEL tab and " + kSkills + " to go straight to the skill tree. Press again to close. I will open the sheet for you now.");
                    s.Tip = T("Teclas atuais: ficha " + kSheet + "  ·  atributos " + kAttr + "  ·  habilidades " + kSkills, "Current keys: sheet " + kSheet + "  ·  attributes " + kAttr + "  ·  skills " + kSkills);
                    break;
                case 3:
                    s.Tab = LevelUpTutorialTab.Attributes;
                    s.TargetKind = LevelUpTutorialTargetKind.TabButton;
                    s.Title = T("ABA NÍVEL", "LEVEL TAB");
                    s.Body = T(
                        "Esta é a aba NÍVEL. É aqui que os pontos de atributo são distribuídos entre os 8 atributos do herói.",
                        "This is the LEVEL tab. This is where attribute points are distributed among the hero's 8 attributes.");
                    s.Tip = T("Atalho: " + kSheet + " ou " + kAttr, "Shortcut: " + kSheet + " or " + kAttr);
                    break;
                case 4:
                    s.Tab = LevelUpTutorialTab.Attributes;
                    s.TargetKind = LevelUpTutorialTargetKind.Elements;
                    s.ElementNames = new[] { ElPointsCrest };
                    s.Title = T("PONTOS RESTANTES", "POINTS LEFT");
                    s.Body = T(
                        "O escudo mostra quantos pontos de atributo você ainda tem para gastar. Dourado: ainda há pontos. Quando chega a zero ele fica azul.",
                        "The shield shows how many attribute points you still have to spend. Gold: you still have points. When it reaches zero it turns blue.");
                    s.Tip = T("Cada nível dá +3 pontos.", "Every level gives +3 points.");
                    break;
                case 5:
                    s.Tab = LevelUpTutorialTab.Attributes;
                    s.TargetKind = LevelUpTutorialTargetKind.Elements;
                    s.ElementNames = new[] { ElAttrPlusFirst, ElAttrRowFirst, ElAttrList };
                    s.Title = T("O BOTÃO +", "THE + BUTTON");
                    s.Body = T(
                        "Clique no + ao lado de um atributo para investir 1 ponto (Shift+clique investe até 5 de uma vez). O botão -1 desfaz pontos que ainda não foram salvos.",
                        "Click the + next to an attribute to invest 1 point (Shift+click invests up to 5 at once). The -1 button undoes points that are not saved yet.");
                    s.Tip = T("Pode testar agora: clique no + de Força.", "Try it now: click the + on Strength.");
                    break;
                case 6:
                    s.Accent = cyan;
                    s.Tab = LevelUpTutorialTab.Attributes;
                    s.TargetKind = LevelUpTutorialTargetKind.Elements;
                    s.ElementNames = new[] { ElAttrList };
                    s.Title = T("O QUE CADA ATRIBUTO FAZ", "WHAT EACH ATTRIBUTE DOES");
                    s.Body = T(
                        "FORÇA: +2 dano físico e +2,5 kg de peso\nINTELIGÊNCIA: +2 dano mágico e +4 MP\nDESTREZA: +0,02/s de velocidade de ataque por ponto e +1% crítico a cada 2 pontos\nVITALIDADE: +8 HP, +1 defesa física e +1,5 kg de peso\nDARMA: +0,5% crítico e +0,1% de drop bônus\nRESISTÊNCIA: +0,5% de resistência elemental\nSABEDORIA: +0,2 de mana por segundo\nSPEED: +1% movimento, +1,5% estudo arcano, +2% coleta e fazenda",
                        "STRENGTH: +2 physical damage and +2.5 kg weight\nINTELLIGENCE: +2 magic damage and +4 MP\nDEXTERITY: +0.02/s attack speed per point and +1% crit every 2 points\nSTAMINA: +8 HP, +1 physical defense and +1.5 kg weight\nDHARMA: +0.5% crit and +0.1% bonus drop\nRESISTANCE: +0.5% elemental resistance\nWISDOM: +0.2 mana per second\nSPEED: +1% movement, +1.5% arcane study, +2% gathering and farming");
                    s.Tip = T("Valores por ponto investido.", "Values per invested point.");
                    break;
                case 7:
                    s.Tab = LevelUpTutorialTab.Attributes;
                    s.TargetKind = LevelUpTutorialTargetKind.Elements;
                    s.ElementNames = new[] { ElCommitSave, ElCommitBar };
                    s.Title = T("SALVE SEUS PONTOS", "SAVE YOUR POINTS");
                    s.Body = T(
                        "Depois de colocar os pontos, clique em SALVAR PONTOS para confirmar. Atenção: se você fechar a ficha sem salvar, os pontos voltam para você redistribuir. Depois de salvos, só a Poção do Esquecimento reseta.",
                        "After placing your points, click SAVE POINTS to confirm. Careful: if you close the sheet without saving, the points go back to you to redistribute. Once saved, only the Potion of Oblivion resets them.");
                    s.Tip = T("Sem salvar, nada é gasto de verdade.", "Nothing is really spent until you save.");
                    break;
                case 8:
                    s.Accent = cyan;
                    s.Tab = LevelUpTutorialTab.SkillTree;
                    s.TargetKind = LevelUpTutorialTargetKind.TabButton;
                    s.Title = T("ABA MAGIAS", "SKILLS TAB");
                    s.Body = T(
                        "Agora a árvore de habilidades. Aqui você gasta os pontos de skill (JP) para aprender e evoluir as habilidades e passivas da sua classe.",
                        "Now the skill tree. Here you spend skill points (JP) to learn and upgrade your class abilities and passives.");
                    s.Tip = T("Atalho: " + kSkills, "Shortcut: " + kSkills);
                    break;
                case 9:
                    s.Accent = cyan;
                    s.Tab = LevelUpTutorialTab.SkillTree;
                    s.TargetKind = LevelUpTutorialTargetKind.Elements;
                    s.ElementNames = new[] { ElJpBadge, ElSpentBadge, ElTreeScroll };
                    s.Title = T("SEUS PONTOS DE SKILL", "YOUR SKILL POINTS");
                    s.Body = T(
                        "O selo dourado no topo mostra quantos JP você tem disponíveis. O selo ao lado mostra quanto você já evoluiu na árvore. Ganhe mais JP vencendo inimigos.",
                        "The gold badge at the top shows how many JP you have available. The badge beside it shows how much you have already upgraded in the tree. Earn more JP by defeating enemies.");
                    s.Tip = T("JP = pontos de skill.", "JP = skill points.");
                    break;
                case 10:
                    s.Tab = LevelUpTutorialTab.SkillTree;
                    s.TargetKind = LevelUpTutorialTargetKind.Elements;
                    s.ElementNames = new[] { ElUpgradeBtn, ElInspector, ElTreeScroll };
                    s.Title = T("COMO GASTAR UM PONTO DE SKILL", "HOW TO SPEND A SKILL POINT");
                    s.Body = T(
                        "Clique numa habilidade da árvore para selecioná-la, use o botão APRENDER (ou EVOLUIR) e confirme: o custo em JP aparece no botão. Dois cliques rápidos no ícone evoluem direto. Habilidade bloqueada mostra o requisito.",
                        "Click an ability in the tree to select it, use the LEARN (or UPGRADE) button and confirm: the JP cost is shown on the button. Two quick clicks on the icon upgrade it right away. A locked ability shows its requirement.");
                    s.Tip = T("Clique, APRENDER, confirmar.", "Click, LEARN, confirm.");
                    break;
                case 11:
                    s.Tab = LevelUpTutorialTab.SkillTree;
                    s.TargetKind = LevelUpTutorialTargetKind.Elements;
                    s.ElementNames = new[] { ElTreeScroll };
                    s.Title = T("COLOQUE NA BARRA", "PUT IT ON THE BAR");
                    s.Body = T(
                        "A habilidade aprendida entra sozinha no próximo slot livre da barra de habilidades (teclas " + kS1 + " a " + kS8 + "). Para escolher outro slot, clique com o botão direito na habilidade aprendida e escolha o atalho.",
                        "A learned ability goes by itself into the next free slot of the skill bar (keys " + kS1 + " to " + kS8 + "). To pick another slot, right-click the learned ability and choose the hotkey.");
                    s.Tip = T("Botão direito: escolher o atalho.", "Right-click: choose the hotkey.");
                    break;
                case 12:
                    s.Tab = LevelUpTutorialTab.AutoEvolution;
                    s.TargetKind = LevelUpTutorialTargetKind.Elements;
                    s.ElementNames = new[] { ElAutoOpenBtn };
                    s.Title = T("AUTO EVOLUÇÃO (MANUAL)", "AUTO EVOLUTION (MANUAL)");
                    s.Body = T(
                        "A Auto Evolução vem DESLIGADA (MANUAL) por padrão para que você controle cada atributo e habilidade do herói. Quando quiser automatizar os próximos níveis, clique neste botão para abrir o menu Pilares de Anu.",
                        "Auto Evolution starts OFF (MANUAL) by default so you control every hero stat and skill. Whenever you want to automate future level-ups, click this button to open the Pillars of Anu menu.");
                    s.Tip = T("Padrão: MANUAL  ·  Você decide cada ponto.", "Default: MANUAL  ·  You control every point.");
                    break;
                case 13:
                    s.Accent = cyan;
                    s.Tab = LevelUpTutorialTab.AutoEvolution;
                    s.TargetKind = LevelUpTutorialTargetKind.Elements;
                    s.ElementNames = new[] { ElAutoCardsRow, ElAutoModal };
                    s.Title = T("OS 3 PILARES DE ANU", "THE 3 PILLARS OF ANU");
                    s.Body = T(
                        "Se ativar a Auto Evolução, um pilar guia automaticamente atributos e skills ao subir de nível:\n\n1º Agressivo: foca em ataque, crítico e dano explosivo.\n2º Equilibrado: distribui entre ataque, vida, velocidade, resistência e árvore completa.\n3º Defensivo: prioriza vida, defesa, resistência elemental, passivas e suporte.",
                        "If you turn Auto Evolution on, a pillar automatically guides attributes and skills on level-up:\n\n1st Aggressive: focuses on offense, critical hits and burst damage.\n2nd Balanced: spreads across offense, vitality, speed, resistance and the full tree.\n3rd Defensive: prioritizes vitality, defense, elemental resistance, passives and support.");
                    s.Tip = T("1º Agressivo  ·  2º Equilibrado  ·  3º Defensivo", "1st Aggressive  ·  2nd Balanced  ·  3rd Defensive");
                    break;
                case 14:
                    s.Tab = LevelUpTutorialTab.AutoEvolution;
                    s.TargetKind = LevelUpTutorialTargetKind.Elements;
                    s.ElementNames = new[] { ElAutoDisableBtn, ElAutoFooter };
                    s.Title = T("DESLIGAR E VOLTAR AO MANUAL", "TURN OFF AND RETURN TO MANUAL");
                    s.Body = T(
                        "Ativou um pilar e mudou de ideia? Volte a este menu e clique em DESLIGAR AUTO EVOLUÇÃO (MANUAL) para retomar o controle total a qualquer momento. Enquanto estiver em Manual, este botão fica desabilitado.",
                        "Activated a pillar and changed your mind? Come back to this menu and click DISABLE AUTO EVOLUTION (MANUAL) to take back full control at any time. While already in Manual mode, this button stays disabled.");
                    s.Tip = T("Troque ou desligue quando quiser.", "Switch or disable whenever you like.");
                    break;
                case 15:
                    s.Tab = LevelUpTutorialTab.AutoEvolution;
                    s.TargetKind = LevelUpTutorialTargetKind.Elements;
                    s.ElementNames = new[] { ElAutoCloseBtn };
                    s.Title = T("ESCOLHA OU FECHE EM MANUAL", "CHOOSE OR CLOSE IN MANUAL");
                    s.Body = T(
                        "Escolha um pilar acima se quiser automatizar os próximos níveis, ou mantenha o modo MANUAL e clique em PRÓXIMO. Depois deste guia, FECHAR (ESC) sai sem alterar nada.",
                        "Pick a pillar above if you want to automate future level-ups, or stay in MANUAL mode and click NEXT. After this guide, CLOSE (ESC) exits without changing anything.");
                    s.Tip = T("Próximo mantém o modo atual.", "Next keeps your current mode.");
                    break;
                default:
                    s.Title = T("PRONTO, HERÓI!", "ALL SET, HERO!");
                    s.Body = T(
                        "Resumo: distribua Status na aba NÍVEL (" + kSheet + "), evolua habilidades na aba MAGIAS (" + kSkills + ") e use a Auto Evolução quando quiser (ela começa em MANUAL). Para rever este guia: Configurações, botão Rever guia de pontos. Boa jornada!",
                        "Recap: spend Stats in the LEVEL tab (" + kSheet + "), upgrade abilities in the SKILLS tab (" + kSkills + "), and use Auto Evolution whenever you like (it starts in MANUAL). To replay this guide: Settings, Replay points guide button. Good journey!");
                    s.Tip = T("Status (NÍVEL)  ·  Magias (MAGIAS)  ·  Auto Evolução (MANUAL)", "Stats (LEVEL)  ·  Skills (SKILLS)  ·  Auto Evolution (MANUAL)");
                    break;
            }
            return s;
        }
    }
}
