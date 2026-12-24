using System;

namespace PlanetDiscover.Core.Story
{
    public enum GameplayTutorialStep
    {
        Move = 0,
        /// <summary>Girar a câmera (Q/E e botão direito arrastando).</summary>
        Camera = 1,
        /// <summary>Zoom, inclinação (pitch) e resetar a câmera para o ângulo padrão.</summary>
        CameraView = 2,
        /// <summary>Correr (Shift) e esquivar (Alt).</summary>
        Sprint = 3,
        Attack = 4,
        Skills = 5,
        Potion = 6,
        Interact = 7,
        Inventory = 8,
        /// <summary>Mapa, minimapa, diário, bestiário, IA dos parceiros e menu (Esc).</summary>
        MapMenus = 9,
        Save = 10,
        Summary = 11
    }

    public enum GameplayTutorialAction
    {
        Move = 0,
        CameraRotate = 1,
        Attack = 2,
        Skill = 3,
        Potion = 4,
        Interact = 5,
        OpenInventoryOrCharacter = 6,
        QuickSave = 7,
        NextButton = 8,
        DismissSummary = 9,
        PreviousButton = 10,
        CameraView = 11,
        Sprint = 12,
        MapOrMenus = 13
    }

    public enum TutorialSummaryGroup
    {
        Movement = 0,
        Combat = 1,
        Interface = 2
    }

    public readonly struct TutorialSummaryRow
    {
        public readonly TutorialSummaryGroup Group;
        public readonly string ActionName;
        public readonly string[] KeyboardCaps;
        public readonly string[] GamepadCaps;
        public readonly string Subtitle;

        public TutorialSummaryRow(TutorialSummaryGroup group, string actionName, string[] keyboardCaps, string[] gamepadCaps, string subtitle)
        {
            Group = group;
            ActionName = actionName ?? "";
            KeyboardCaps = keyboardCaps ?? Array.Empty<string>();
            GamepadCaps = gamepadCaps ?? Array.Empty<string>();
            Subtitle = subtitle ?? "";
        }
    }

    /// <summary>
    /// Textos oficiais PT-BR do tutorial introdutório (atalhos reais do DesktopInputRouter / combate de Khar-Dûn).
    /// </summary>
    public static class GameplayTutorialCopy
    {
        public const string SkipButton = "PULAR TUTORIAL";
        public const string PreviousButton = "Anterior";
        public const string NextButton = "Próximo";
        public const string ReplayStepsButton = "Rever passo a passo";
        public const string SkipConfirmTitle = "Pular o tutorial?";
        public const string SkipConfirmBody = "Sem problema! Você pode ver os atalhos depois em Configurações, no botão Rever tutorial / Atalhos.";
        public const string SkipConfirmYes = "Sim, pular";
        public const string SkipConfirmNo = "Continuar";
        public const string SummaryTitle = "Você já sabe o básico!";
        public const string SummaryLead = "Guarde estes atalhos. Eles valem no teclado e no controle.";
        public const string SummaryClose = "Fechar";
        public const string SettingsReviewButton = "REVER TUTORIAL / ATALHOS";
        public const string CursorSourceId = "gameplay-tutorial";

        public const string SummaryFooter = "Você pode abrir esta lista de novo em Configurações, no botão Rever tutorial / Atalhos.";

        public const string GroupMovement = "Movimento";
        public const string GroupCombat = "Combate";
        public const string GroupInterface = "Interface";

        public const string MoveBody = "Use as Setas ou WASD para andar pelo planeta.";
        public const string MoveClickCaption = "Andar somente com Setas, WASD ou Stick.";

        public static TutorialSummaryRow[] SummaryGrid => BuildSummaryGrid(TutorialKeyLabels.Get);

        /// <summary>Forma textual da grade (testes e busca). A UI usa <see cref="SummaryGrid"/>.</summary>
        public static string[] SummaryRows => FlattenSummaryRows(BuildSummaryGrid(TutorialKeyLabels.Get));

        public static TutorialSummaryRow[] BuildSummaryGrid(Func<TutorialKeyAction, string> labels)
        {
            labels = labels ?? TutorialKeyLabels.Get;
            string L(TutorialKeyAction a) => labels(a);
            return new[]
            {
                Row(TutorialSummaryGroup.Movement, "Andar",
                    new[] { L(TutorialKeyAction.MoveForward), L(TutorialKeyAction.MoveLeft), L(TutorialKeyAction.MoveBack), L(TutorialKeyAction.MoveRight) },
                    new[] { "Stick" },
                    "Setas ou WASD (sem clique no chão)"),
                Row(TutorialSummaryGroup.Movement, "Câmera",
                    new[] { L(TutorialKeyAction.CameraLeft), L(TutorialKeyAction.CameraRight), L(TutorialKeyAction.CameraReset) },
                    new[] { L(TutorialKeyAction.PadCameraLeft), L(TutorialKeyAction.PadCameraRight), L(TutorialKeyAction.PadCameraLeftPs), L(TutorialKeyAction.PadCameraRightPs) },
                    "Ctrl + mouse ou dir. gira · Roda dá zoom · Home reseta"),
                Row(TutorialSummaryGroup.Movement, "Correr",
                    new[] { L(TutorialKeyAction.Sprint), L(TutorialKeyAction.SprintDodge) },
                    new[] { L(TutorialKeyAction.PadSprint), L(TutorialKeyAction.PadSprintPs) },
                    "Shift corre · Alt esquiva"),
                Row(TutorialSummaryGroup.Combat, "Atacar",
                    new[] { L(TutorialKeyAction.AttackClick), L(TutorialKeyAction.Attack) },
                    new[] { L(TutorialKeyAction.PadAttack), L(TutorialKeyAction.PadAttackPs) },
                    "Clique esq. ou dir. no inimigo para atacar"),
                Row(TutorialSummaryGroup.Combat, "Habilidades",
                    new[] { L(TutorialKeyAction.Skill1), L(TutorialKeyAction.Skill2), L(TutorialKeyAction.Skill3), L(TutorialKeyAction.Skill4), "5–8", L(TutorialKeyAction.SkillMouse2) },
                    new[] { L(TutorialKeyAction.PadSkill), L(TutorialKeyAction.PadSkillPs) },
                    "1–8 barra · Dir. = habilidade 2"),
                Row(TutorialSummaryGroup.Combat, "Poção",
                    new[] { L(TutorialKeyAction.Potion), L(TutorialKeyAction.ManaPotion), "G", "V" },
                    new[] { L(TutorialKeyAction.PadPotion), L(TutorialKeyAction.PadPotionDpad), L(TutorialKeyAction.PadPotionPs) },
                    "4 slots rápidos · [I] dir. → Uso Rápido"),
                Row(TutorialSummaryGroup.Combat, "Interagir",
                    new[] { L(TutorialKeyAction.Interact), L(TutorialKeyAction.Confirm) },
                    new[] { L(TutorialKeyAction.PadInteract), L(TutorialKeyAction.PadInteractPs) },
                    "Baús, NPCs, portais e checkpoints"),
                Row(TutorialSummaryGroup.Interface, "Ficha e itens",
                    new[] { L(TutorialKeyAction.Inventory), L(TutorialKeyAction.CharacterSheet), L(TutorialKeyAction.SkillTree),
                            L(TutorialKeyAction.Attributes), L(TutorialKeyAction.Equipment), L(TutorialKeyAction.Consumables) },
                    new[] { L(TutorialKeyAction.PadInventory), L(TutorialKeyAction.PadInventoryPs) },
                    "Inventário, ficha, skills, atributos, equip. e itens"),
                Row(TutorialSummaryGroup.Interface, "Diário e mapa",
                    new[] { L(TutorialKeyAction.Bestiary), L(TutorialKeyAction.Journal), L(TutorialKeyAction.Map), L(TutorialKeyAction.Minimap) },
                    Array.Empty<string>(),
                    "Bestiário, missões, mapa e minimapa"),
                Row(TutorialSummaryGroup.Interface, "Salvar",
                    new[] { L(TutorialKeyAction.QuickSave) },
                    new[] { L(TutorialKeyAction.PadSave), L(TutorialKeyAction.PadSavePs) },
                    "4 slots manuais + checkpoints"),
                Row(TutorialSummaryGroup.Interface, "Configurações",
                    new[] { L(TutorialKeyAction.Cancel) },
                    new[] { L(TutorialKeyAction.PadCancel), L(TutorialKeyAction.PadCancelPs) },
                    "Menu / Fechar painel"),
                Row(TutorialSummaryGroup.Interface, "Grupo e IA",
                    new[] { L(TutorialKeyAction.PartyAI), L(TutorialKeyAction.CycleUnit) },
                    Array.Empty<string>(),
                    "IA dos parceiros (Y) · Trocar herói (Tab)")
            };
        }

        public static string[] BuildSummaryRows(Func<TutorialKeyAction, string> labels)
            => FlattenSummaryRows(BuildSummaryGrid(labels));

        public static string GroupTitle(TutorialSummaryGroup group)
        {
            switch (group)
            {
                case TutorialSummaryGroup.Combat: return GroupCombat;
                case TutorialSummaryGroup.Interface: return GroupInterface;
                default: return GroupMovement;
            }
        }

        private static TutorialSummaryRow Row(TutorialSummaryGroup group, string name, string[] keyboard, string[] gamepad, string subtitle)
            => new TutorialSummaryRow(group, name, keyboard, gamepad, subtitle);

        private static string[] FlattenSummaryRows(TutorialSummaryRow[] rows)
        {
            var texts = new string[rows.Length];
            for (int i = 0; i < rows.Length; i++)
            {
                var r = rows[i];
                string keys = string.Join(" ", r.KeyboardCaps ?? Array.Empty<string>());
                string pad = (r.GamepadCaps != null && r.GamepadCaps.Length > 0)
                    ? "  ·  " + string.Join(" ", r.GamepadCaps)
                    : "";
                string note = string.IsNullOrEmpty(r.Subtitle) ? "" : "  —  " + r.Subtitle;
                texts[i] = r.ActionName + ": " + keys + pad + note;
            }
            return texts;
        }

        public static GameplayTutorialStepCopy Get(GameplayTutorialStep step)
            => Get(step, TutorialKeyLabels.Get);

        /// <summary>Texto no idioma ativo (PT-BR é a fonte; EN é escrito aqui, sem depender do catálogo de tradução em runtime).</summary>
        private static string Tx(string pt, string en) => LocalizationCatalog.T(pt, en);

        public static GameplayTutorialStepCopy Get(GameplayTutorialStep step, Func<TutorialKeyAction, string> labels)
        {
            labels = labels ?? TutorialKeyLabels.Get;
            string L(TutorialKeyAction a) => labels(a);
            switch (step)
            {
                case GameplayTutorialStep.Move:
                    return new GameplayTutorialStepCopy(
                        step, Tx("Andar", "Walk"),
                        Tx(MoveBody, "Use the Arrow keys or WASD to walk around the planet."),
                        new[] { L(TutorialKeyAction.MoveForward), L(TutorialKeyAction.MoveLeft), L(TutorialKeyAction.MoveBack), L(TutorialKeyAction.MoveRight) },
                        new[] { L(TutorialKeyAction.PadMove) },
                        footer: Tx(
                            $"Segure {L(TutorialKeyAction.Sprint)} para correr mais rápido e aperte {L(TutorialKeyAction.SprintDodge)} para esquivar (controle: {L(TutorialKeyAction.PadSprint)} / {L(TutorialKeyAction.PadSprintPs)}).",
                            $"Hold {L(TutorialKeyAction.Sprint)} to run faster and press {L(TutorialKeyAction.SprintDodge)} to dodge (controller: {L(TutorialKeyAction.PadSprint)} / {L(TutorialKeyAction.PadSprintPs)})."),
                        caption: Tx(MoveClickCaption, "Walk only with the Arrows, WASD or the Stick."));
                case GameplayTutorialStep.Camera:
                    return new GameplayTutorialStepCopy(
                        step, Tx("Câmera: girar", "Camera: rotate"),
                        Tx(
                            $"Aperte {L(TutorialKeyAction.CameraLeft)} ou {L(TutorialKeyAction.CameraRight)}, segure Ctrl e mova o mouse (ou arraste com o botão direito) para girar a visão ao redor do herói. A volta é livre, 360°.",
                            $"Press {L(TutorialKeyAction.CameraLeft)} or {L(TutorialKeyAction.CameraRight)}, hold Ctrl and move the mouse (or drag with the right mouse button) to rotate the view around your hero. The turn is free, a full 360°."),
                        new[] { L(TutorialKeyAction.CameraLeft), L(TutorialKeyAction.CameraRight), L(TutorialKeyAction.MouseRightDrag) },
                        new[] { L(TutorialKeyAction.PadCameraLeft), L(TutorialKeyAction.PadCameraRight) },
                        Tx(
                            $"No PlayStation: {L(TutorialKeyAction.PadCameraLeftPs)} e {L(TutorialKeyAction.PadCameraRightPs)}. O analógico direito também gira. O botão do meio do mouse arrastando gira igual.",
                            $"On PlayStation: {L(TutorialKeyAction.PadCameraLeftPs)} and {L(TutorialKeyAction.PadCameraRightPs)}. The right stick also rotates. Dragging with the middle mouse button rotates too."));
                case GameplayTutorialStep.CameraView:
                    return new GameplayTutorialStepCopy(
                        step, Tx("Câmera: zoom, inclinação e reset", "Camera: zoom, tilt and reset"),
                        Tx(
                            $"Role a roda do mouse para aproximar ou afastar. Segure o botão direito e arraste para cima ou para baixo para inclinar a câmera, do horizonte até uma visão de cima. Aperte {L(TutorialKeyAction.CameraReset)} para voltar ao ângulo padrão, atrás do herói.",
                            $"Scroll the mouse wheel to zoom in or out. Hold the right mouse button and drag up or down to tilt the camera, from the horizon to a top-down view. Press {L(TutorialKeyAction.CameraReset)} to return to the default angle, behind your hero."),
                        new[] { L(TutorialKeyAction.MouseWheel), L(TutorialKeyAction.MouseRightDrag), L(TutorialKeyAction.CameraReset) },
                        new[] { L(TutorialKeyAction.PadCameraStick), L(TutorialKeyAction.PadCameraReset) },
                        Tx(
                            $"No controle, o analógico direito gira (lados) e dá zoom (cima e baixo); clique nele ({L(TutorialKeyAction.PadCameraReset)}) para resetar a câmera.",
                            $"On a controller, the right stick rotates (sideways) and zooms (up and down); click it ({L(TutorialKeyAction.PadCameraReset)}) to reset the camera."),
                        caption: Tx("O ângulo padrão: atrás do herói, levemente acima, com o horizonte à vista.", "The default angle: behind your hero, slightly above, with the horizon in view."));
                case GameplayTutorialStep.Sprint:
                    return new GameplayTutorialStepCopy(
                        step, Tx("Correr e esquivar", "Run and dodge"),
                        Tx(
                            $"Segure {L(TutorialKeyAction.Sprint)} enquanto anda para correr. Aperte {L(TutorialKeyAction.SprintDodge)} para dar uma esquiva rápida.",
                            $"Hold {L(TutorialKeyAction.Sprint)} while walking to run. Press {L(TutorialKeyAction.SprintDodge)} for a quick dodge."),
                        new[] { L(TutorialKeyAction.Sprint), L(TutorialKeyAction.SprintDodge) },
                        new[] { L(TutorialKeyAction.PadSprint), L(TutorialKeyAction.PadSprintPs) },
                        Tx(
                            $"Em combate, apertar {L(TutorialKeyAction.SprintDodge)} (ou {L(TutorialKeyAction.PadSprint)} / {L(TutorialKeyAction.PadSprintPs)}) esquiva; para voltar a correr, solte e aperte de novo.",
                            $"In combat, pressing {L(TutorialKeyAction.SprintDodge)} (or {L(TutorialKeyAction.PadSprint)} / {L(TutorialKeyAction.PadSprintPs)}) dodges; to run again, release and press it again."));
                case GameplayTutorialStep.Attack:
                    return new GameplayTutorialStepCopy(
                        step, Tx("Atacar e travar o alvo", "Attack and lock a target"),
                        Tx(
                            $"Clique em um inimigo ou aperte {L(TutorialKeyAction.Attack)} para atacar.",
                            $"Click an enemy or press {L(TutorialKeyAction.Attack)} to attack."),
                        new[] { L(TutorialKeyAction.AttackClick), L(TutorialKeyAction.Attack) },
                        new[] { L(TutorialKeyAction.PadAttack), L(TutorialKeyAction.PadAttackPs) },
                        Tx(
                            $"Dica: segure {L(TutorialKeyAction.Attack)} (ou {L(TutorialKeyAction.PadAttack)} / Quadrado no controle) para atacar continuamente e travar o inimigo mais próximo; ao derrotá-lo, o auto-ataque foca o próximo. Aperte {L(TutorialKeyAction.CycleNearestTarget)} (ou Mouse 4) para pular para o próximo inimigo mais próximo — o alvo atual ganha um anel no chão.",
                            $"Tip: hold {L(TutorialKeyAction.Attack)} (or {L(TutorialKeyAction.PadAttack)} / Square on a controller) to attack continuously and lock onto the nearest enemy; once it falls, auto-attack focuses the next one. Press {L(TutorialKeyAction.CycleNearestTarget)} (or Mouse 4) to jump to the next nearest enemy — your current target gets a ring on the ground."));
                case GameplayTutorialStep.Skills:
                    return new GameplayTutorialStepCopy(
                        step, Tx("Habilidades", "Skills"),
                        Tx(
                            $"Use as teclas {L(TutorialKeyAction.Skill1)} a {L(TutorialKeyAction.Skill8)} para soltar habilidades da barra. Um clique direito curto no mundo também usa a habilidade {L(TutorialKeyAction.Skill2)}.",
                            $"Use keys {L(TutorialKeyAction.Skill1)} to {L(TutorialKeyAction.Skill8)} to cast skills from the bar. A short right-click on the world also casts skill {L(TutorialKeyAction.Skill2)}."),
                        new[] { L(TutorialKeyAction.Skill1), L(TutorialKeyAction.Skill2), L(TutorialKeyAction.Skill3), L(TutorialKeyAction.Skill4), "5–8", L(TutorialKeyAction.SkillMouse2) },
                        new[] { L(TutorialKeyAction.PadSkill), L(TutorialKeyAction.PadSkillPs) },
                        Tx(
                            "Clique com o botão direito em qualquer slot da barra inferior para trocar a habilidade daquele atalho.",
                            "Right-click any slot on the bottom bar to change the skill assigned to that shortcut."));
                case GameplayTutorialStep.Potion:
                    return new GameplayTutorialStepCopy(
                        step, Tx("Poções nos Atalhos", "Quick-Slot Potions"),
                        Tx(
                            $"Aperte {L(TutorialKeyAction.Potion)}, {L(TutorialKeyAction.ManaPotion)}, G ou V para usar os 4 slots rápidos da barra lateral. Para definir qual poção vai em cada tecla, abra o Inventário ({L(TutorialKeyAction.Inventory)}) ou Itens ({L(TutorialKeyAction.Consumables)}), clique com o botão direito na poção e escolha \"Uso Rápido\".",
                            $"Press {L(TutorialKeyAction.Potion)}, {L(TutorialKeyAction.ManaPotion)}, G or V to use the 4 quick slots on the side bar. To assign a potion to any key, open Inventory ({L(TutorialKeyAction.Inventory)}) or Items ({L(TutorialKeyAction.Consumables)}), right-click the potion and choose \"Quick Use\"."),
                        new[] { L(TutorialKeyAction.Potion), L(TutorialKeyAction.ManaPotion), "G", "V", L(TutorialKeyAction.Inventory), L(TutorialKeyAction.Consumables) },
                        new[] { L(TutorialKeyAction.PadPotion), L(TutorialKeyAction.PadPotionDpad), L(TutorialKeyAction.PadPotionPs) },
                        Tx(
                            $"Clicar em um slot da barra lateral direita usa o item na hora. A tecla {L(TutorialKeyAction.Consumables)} abre a aba de Itens e Poções.",
                            $"Clicking a slot on the right side bar uses the item right away. The {L(TutorialKeyAction.Consumables)} key opens the Items and Potions tab."));
                case GameplayTutorialStep.Interact:
                    return new GameplayTutorialStepCopy(
                        step, Tx("Interagir", "Interact"),
                        Tx(
                            $"Chegue perto de um baú, NPC, checkpoint, pilar ou portal e aperte {L(TutorialKeyAction.Interact)} ou {L(TutorialKeyAction.Confirm)} para interagir.",
                            $"Get close to a chest, NPC, checkpoint, pillar or portal and press {L(TutorialKeyAction.Interact)} or {L(TutorialKeyAction.Confirm)} to interact."),
                        new[] { L(TutorialKeyAction.Interact), L(TutorialKeyAction.Confirm) },
                        new[] { L(TutorialKeyAction.PadInteract), L(TutorialKeyAction.PadInteractPs) },
                        Tx(
                            $"Sempre que algo interativo estiver ao alcance, o aviso [{L(TutorialKeyAction.Interact)}] aparece na tela.",
                            $"Whenever something interactive is in reach, the [{L(TutorialKeyAction.Interact)}] prompt shows up on screen."));
                case GameplayTutorialStep.Inventory:
                    return new GameplayTutorialStepCopy(
                        step, Tx("Inventário e ficha", "Inventory and hero sheet"),
                        Tx(
                            $"Aperte {L(TutorialKeyAction.Inventory)} para abrir o inventário (bolsa 10×8), {L(TutorialKeyAction.CharacterSheet)} para a ficha do herói, {L(TutorialKeyAction.Equipment)} para equipamentos ou {L(TutorialKeyAction.SkillTree)} para habilidades.",
                            $"Press {L(TutorialKeyAction.Inventory)} to open your inventory (10×8 bag), {L(TutorialKeyAction.CharacterSheet)} for the hero sheet, {L(TutorialKeyAction.Equipment)} for equipment or {L(TutorialKeyAction.SkillTree)} for skills."),
                        new[] { L(TutorialKeyAction.Inventory), L(TutorialKeyAction.CharacterSheet), L(TutorialKeyAction.Equipment), L(TutorialKeyAction.SkillTree) },
                        new[] { L(TutorialKeyAction.PadInventory), L(TutorialKeyAction.PadInventoryPs) },
                        Tx(
                            $"Dentro da ficha, use {L(TutorialKeyAction.CameraLeft)}/{L(TutorialKeyAction.CameraRight)} (ou LB/RB) para trocar de aba e clique direito nos itens para usar, equipar ou mandar ao Uso Rápido.",
                            $"Inside the sheet, use {L(TutorialKeyAction.CameraLeft)}/{L(TutorialKeyAction.CameraRight)} (or LB/RB) to switch tabs and right-click items to use, equip or assign to Quick Use."));
                case GameplayTutorialStep.MapMenus:
                    return new GameplayTutorialStepCopy(
                        step, Tx("Mapa e menus", "Map and menus"),
                        Tx(
                            $"Aperte {L(TutorialKeyAction.Map)} para o mapa cósmico e {L(TutorialKeyAction.Minimap)} para alternar o minimapa. {L(TutorialKeyAction.Journal)} abre o diário de missões, {L(TutorialKeyAction.Bestiary)} o bestiário e {L(TutorialKeyAction.PartyAI)} o controle da IA dos parceiros.",
                            $"Press {L(TutorialKeyAction.Map)} for the cosmic map and {L(TutorialKeyAction.Minimap)} to cycle the minimap. {L(TutorialKeyAction.Journal)} opens the quest journal, {L(TutorialKeyAction.Bestiary)} the bestiary and {L(TutorialKeyAction.PartyAI)} the partner AI control."),
                        new[] { L(TutorialKeyAction.Map), L(TutorialKeyAction.Minimap), L(TutorialKeyAction.Journal), L(TutorialKeyAction.Bestiary), L(TutorialKeyAction.PartyAI), L(TutorialKeyAction.Cancel) },
                        new[] { L(TutorialKeyAction.PadCancel), L(TutorialKeyAction.PadCancelPs) },
                        Tx(
                            $"{L(TutorialKeyAction.Cancel)} abre as Configurações (e fecha o painel que estiver aberto). Lá, o botão Rever tutorial / Atalhos mostra tudo isto de novo.",
                            $"{L(TutorialKeyAction.Cancel)} opens Settings (and closes whichever panel is open). There, the Review tutorial / Shortcuts button shows all this again."));
                case GameplayTutorialStep.Save:
                    return new GameplayTutorialStepCopy(
                        step, Tx("Salvar o jogo", "Save the game"),
                        Tx(
                            $"Aperte {L(TutorialKeyAction.QuickSave)} a qualquer momento para abrir os 4 slots de save manual.",
                            $"Press {L(TutorialKeyAction.QuickSave)} anytime to open the 4 manual save slots."),
                        new[] { L(TutorialKeyAction.QuickSave) },
                        new[] { L(TutorialKeyAction.PadSave), L(TutorialKeyAction.PadSavePs) },
                        Tx(
                            "Ativar os Monólitos de Checkpoint nos mapas também salva automaticamente seu ponto de retorno.",
                            "Activating the Checkpoint Monoliths on the maps also auto-saves your return point."));
                default:
                    return new GameplayTutorialStepCopy(
                        GameplayTutorialStep.Summary, SummaryTitle, SummaryLead,
                        Array.Empty<string>(), Array.Empty<string>(), SummaryFooter);
            }
        }
    }

    public readonly struct GameplayTutorialStepCopy
    {
        public readonly GameplayTutorialStep Step;
        public readonly string Title;
        public readonly string Body;
        public readonly string[] Keycaps;
        public readonly string[] GamepadCaps;
        public readonly string Footer;
        public readonly string Caption;

        public GameplayTutorialStepCopy(
            GameplayTutorialStep step, string title, string body,
            string[] keycaps, string[] gamepadCaps, string footer = "", string caption = "")
        {
            Step = step;
            Title = title ?? "";
            Body = body ?? "";
            Keycaps = keycaps ?? Array.Empty<string>();
            GamepadCaps = gamepadCaps ?? Array.Empty<string>();
            Footer = footer ?? "";
            Caption = caption ?? "";
        }
    }

    /// <summary>
    /// Máquina de estados pura do tutorial introdutório (testável em EditMode, sem cena).
    /// Conclusão e pulo ficam em <see cref="PlayerJourneyProgressState"/> e andam com o save da conta.
    /// </summary>
    public sealed class GameplayTutorialFlow
    {
        public const int StepCount = 12;
        public const int InteractiveStepCount = 11;

        public bool IsActive { get; private set; }
        public bool IsSummaryOnly { get; private set; }
        public bool IsAwaitingSkipConfirm { get; private set; }
        public bool IsFinished { get; private set; }
        public bool WasSkipped { get; private set; }
        public GameplayTutorialStep CurrentStep { get; private set; }

        public GameplayTutorialStepCopy CurrentCopy => GameplayTutorialCopy.Get(CurrentStep);
        public bool IsSummary => CurrentStep == GameplayTutorialStep.Summary;
        public bool IsVisible => IsActive && !IsFinished;
        public bool CanGoBack => IsActive && !IsFinished && !IsSummaryOnly && !IsAwaitingSkipConfirm && (int)CurrentStep > 0 && !IsSummary;

        /// <summary>
        /// Oferece o tutorial só na primeira entrada de jogabilidade (cratera / mapa 1),
        /// depois do diálogo inicial, e nunca de novo se o save/conta já concluiu ou pulou.
        /// </summary>
        public static bool ShouldAutoStart(
            PlayerJourneyProgressState journey,
            bool isFirstGameplayMap,
            bool introDialogueOpen,
            bool alreadyWonEarlyCombat)
        {
            if (journey != null && journey.GameplayTutorialFinished) return false;
            if (!isFirstGameplayMap) return false;
            if (introDialogueOpen) return false;
            if (alreadyWonEarlyCombat) return false;
            return true;
        }

        public void Start()
        {
            IsActive = true;
            IsSummaryOnly = false;
            IsAwaitingSkipConfirm = false;
            IsFinished = false;
            WasSkipped = false;
            CurrentStep = GameplayTutorialStep.Move;
        }

        /// <summary>Reabre só o cartão de atalhos (Configurações: Rever tutorial / Atalhos).</summary>
        public void OpenSummaryOnly()
        {
            IsActive = true;
            IsSummaryOnly = true;
            IsAwaitingSkipConfirm = false;
            IsFinished = false;
            WasSkipped = false;
            CurrentStep = GameplayTutorialStep.Summary;
        }

        /// <summary>Reinicia o tutorial interativo passo a passo a partir do primeiro passo (Move).</summary>
        public void RestartStepByStep()
        {
            Start();
        }

        public bool Notify(GameplayTutorialAction action)
        {
            if (!IsActive || IsFinished) return false;
            if (IsAwaitingSkipConfirm) return false;

            if (action == GameplayTutorialAction.PreviousButton)
            {
                if (!CanGoBack) return false;
                CurrentStep = (GameplayTutorialStep)((int)CurrentStep - 1);
                return true;
            }

            if (IsSummaryOnly || CurrentStep == GameplayTutorialStep.Summary)
            {
                if (action == GameplayTutorialAction.DismissSummary || action == GameplayTutorialAction.NextButton)
                {
                    if (IsSummaryOnly)
                    {
                        HideSummaryWithoutPersisting();
                        return true;
                    }
                    Complete(skipped: false);
                    return true;
                }
                return false;
            }

            if (action == GameplayTutorialAction.NextButton || ActionMatchesCurrentStep(action))
            {
                Advance();
                return true;
            }
            return false;
        }

        public void RequestSkip()
        {
            if (!IsActive || IsFinished || IsSummaryOnly) return;
            // No cartão final o tutorial já acabou: fecha sem perguntar de novo.
            if (CurrentStep == GameplayTutorialStep.Summary)
            {
                Complete(skipped: false);
                return;
            }
            IsAwaitingSkipConfirm = true;
        }

        public void ConfirmSkip()
        {
            if (!IsActive || IsFinished || !IsAwaitingSkipConfirm) return;
            IsAwaitingSkipConfirm = false;
            Complete(skipped: true);
        }

        public void CancelSkip()
        {
            IsAwaitingSkipConfirm = false;
        }

        public void ApplyPersistence(PlayerJourneyProgressState journey)
        {
            if (journey == null || !IsFinished) return;
            journey.GameplayTutorialFinished = true;
            journey.GameplayTutorialSkipped = WasSkipped;
        }

        public static void ResetForNewGame(PlayerJourneyProgressState journey)
        {
            if (journey == null) return;
            journey.GameplayTutorialFinished = false;
            journey.GameplayTutorialSkipped = false;
        }

        private void Advance()
        {
            if (CurrentStep == GameplayTutorialStep.Summary)
            {
                Complete(skipped: false);
                return;
            }
            CurrentStep = (GameplayTutorialStep)((int)CurrentStep + 1);
        }

        private void Complete(bool skipped)
        {
            IsFinished = true;
            WasSkipped = skipped;
            IsActive = false;
            IsAwaitingSkipConfirm = false;
            IsSummaryOnly = false;
            CurrentStep = GameplayTutorialStep.Summary;
        }

        private void HideSummaryWithoutPersisting()
        {
            IsActive = false;
            IsSummaryOnly = false;
            IsAwaitingSkipConfirm = false;
        }

        public static bool ActionMatchesCurrentStep(GameplayTutorialStep step, GameplayTutorialAction action)
        {
            if (action == GameplayTutorialAction.NextButton) return step != GameplayTutorialStep.Summary;
            if (action == GameplayTutorialAction.DismissSummary) return step == GameplayTutorialStep.Summary;
            switch (step)
            {
                case GameplayTutorialStep.Move: return action == GameplayTutorialAction.Move;
                case GameplayTutorialStep.Camera: return action == GameplayTutorialAction.CameraRotate;
                case GameplayTutorialStep.CameraView: return action == GameplayTutorialAction.CameraView;
                case GameplayTutorialStep.Sprint: return action == GameplayTutorialAction.Sprint;
                case GameplayTutorialStep.MapMenus: return action == GameplayTutorialAction.MapOrMenus;
                case GameplayTutorialStep.Attack: return action == GameplayTutorialAction.Attack;
                case GameplayTutorialStep.Skills: return action == GameplayTutorialAction.Skill;
                case GameplayTutorialStep.Potion: return action == GameplayTutorialAction.Potion;
                case GameplayTutorialStep.Interact: return action == GameplayTutorialAction.Interact;
                case GameplayTutorialStep.Inventory: return action == GameplayTutorialAction.OpenInventoryOrCharacter;
                case GameplayTutorialStep.Save: return action == GameplayTutorialAction.QuickSave;
                default: return false;
            }
        }

        private bool ActionMatchesCurrentStep(GameplayTutorialAction action)
            => ActionMatchesCurrentStep(CurrentStep, action);
    }
}
