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
                    new[] { L(TutorialKeyAction.CameraLeft), L(TutorialKeyAction.CameraRight), "Ctrl + mouse", L(TutorialKeyAction.CameraReset) },
                    new[] { L(TutorialKeyAction.PadCameraLeft), L(TutorialKeyAction.PadCameraRight), L(TutorialKeyAction.PadCameraLeftPs), L(TutorialKeyAction.PadCameraRightPs) },
                    "Ctrl + mouse ou dir. gira/inclina · Roda dá zoom · Home reseta"),
                Row(TutorialSummaryGroup.Movement, "Correr",
                    new[] { L(TutorialKeyAction.Sprint), L(TutorialKeyAction.SprintDodge) },
                    new[] { L(TutorialKeyAction.PadSprint), L(TutorialKeyAction.PadSprintPs) },
                    "Shift corre · Alt esquiva"),
                Row(TutorialSummaryGroup.Combat, "Atacar",
                    new[] { L(TutorialKeyAction.AttackClick), L(TutorialKeyAction.Attack) },
                    new[] { L(TutorialKeyAction.PadAttack), L(TutorialKeyAction.PadAttackPs) },
                    "Clique, Espaço ou botão AUTO ATAQUE no dock"),
                Row(TutorialSummaryGroup.Combat, "Habilidades",
                    new[] { L(TutorialKeyAction.Skill1), L(TutorialKeyAction.Skill2), L(TutorialKeyAction.Skill3), L(TutorialKeyAction.Skill4), "5–8", L(TutorialKeyAction.SkillMouse2) },
                    new[] { L(TutorialKeyAction.PadSkill), L(TutorialKeyAction.PadSkillPs) },
                    "1–8 barra · Dir. no mundo = skill 2 · Dir. no slot = trocar"),
                Row(TutorialSummaryGroup.Combat, "Poção",
                    new[] { L(TutorialKeyAction.Potion), L(TutorialKeyAction.ManaPotion), "G", "V", "F4" },
                    new[] { L(TutorialKeyAction.PadPotion), L(TutorialKeyAction.PadPotionDpad), L(TutorialKeyAction.PadPotionPs) },
                    "5 slots acima das skills · dir. no slot ou [I] → Uso Rápido"),
                Row(TutorialSummaryGroup.Combat, "Interagir",
                    new[] { L(TutorialKeyAction.Interact), L(TutorialKeyAction.Confirm) },
                    new[] { L(TutorialKeyAction.PadInteract), L(TutorialKeyAction.PadInteractPs) },
                    "Baús, NPCs, portais e checkpoints"),
                Row(TutorialSummaryGroup.Interface, "Ficha e Clã",
                    new[] { L(TutorialKeyAction.Inventory), L(TutorialKeyAction.CharacterSheet), L(TutorialKeyAction.SkillTree),
                            L(TutorialKeyAction.Attributes), L(TutorialKeyAction.Equipment), L(TutorialKeyAction.Consumables) },
                    new[] { L(TutorialKeyAction.PadInventory), L(TutorialKeyAction.PadInventoryPs) },
                    "Inventário, ficha, skills, atributos, equip. e Clã"),
                Row(TutorialSummaryGroup.Interface, "Diário e mapa",
                    new[] { L(TutorialKeyAction.Bestiary), L(TutorialKeyAction.Journal), L(TutorialKeyAction.Map), L(TutorialKeyAction.Minimap) },
                    Array.Empty<string>(),
                    "Bestiário, Crônicas (J), mapa e minimapa"),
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
                    "IA dos parceiros (Y) · Trocar unidade tática (Tab)")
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
                            $"Segure Ctrl e mova o mouse, arraste com o botão direito ou aperte {L(TutorialKeyAction.CameraLeft)} / {L(TutorialKeyAction.CameraRight)} para girar a visão 360° ao redor do herói.",
                            $"Hold Ctrl and move the mouse, drag with the right mouse button, or press {L(TutorialKeyAction.CameraLeft)} / {L(TutorialKeyAction.CameraRight)} to rotate the view a full 360° around your hero."),
                        new[] { L(TutorialKeyAction.CameraLeft), L(TutorialKeyAction.CameraRight), "Ctrl + mouse", L(TutorialKeyAction.MouseRightDrag) },
                        new[] { L(TutorialKeyAction.PadCameraLeft), L(TutorialKeyAction.PadCameraRight) },
                        Tx(
                            $"No PlayStation: {L(TutorialKeyAction.PadCameraLeftPs)} e {L(TutorialKeyAction.PadCameraRightPs)}. O analógico direito e arrastar com o botão do meio também giram.",
                            $"On PlayStation: {L(TutorialKeyAction.PadCameraLeftPs)} and {L(TutorialKeyAction.PadCameraRightPs)}. The right stick and middle-mouse drag also rotate."));
                case GameplayTutorialStep.CameraView:
                    return new GameplayTutorialStepCopy(
                        step, Tx("Câmera: zoom, inclinação e reset", "Camera: zoom, tilt and reset"),
                        Tx(
                            $"Role a roda do mouse para aproximar ou afastar. Segure Ctrl + mouse (ou botão direito) e mova para cima/baixo para inclinar a câmera. Aperte {L(TutorialKeyAction.CameraReset)} para voltar ao ângulo padrão.",
                            $"Scroll the mouse wheel to zoom in or out. Hold Ctrl + mouse (or right-click drag) up/down to tilt the camera. Press {L(TutorialKeyAction.CameraReset)} to return to the default angle."),
                        new[] { L(TutorialKeyAction.MouseWheel), "Ctrl + mouse", L(TutorialKeyAction.MouseRightDrag), L(TutorialKeyAction.CameraReset) },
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
                            $"Correr usa {L(TutorialKeyAction.Sprint)}, esquivar usa {L(TutorialKeyAction.SprintDodge)} (controle: {L(TutorialKeyAction.PadSprint)} / {L(TutorialKeyAction.PadSprintPs)}) e mover a câmera usa Ctrl + mouse.",
                            $"Run uses {L(TutorialKeyAction.Sprint)}, dodge uses {L(TutorialKeyAction.SprintDodge)} (controller: {L(TutorialKeyAction.PadSprint)} / {L(TutorialKeyAction.PadSprintPs)}), and camera orbit uses Ctrl + mouse."));
                case GameplayTutorialStep.Attack:
                    return new GameplayTutorialStepCopy(
                        step, Tx("Atacar e travar o alvo", "Attack and lock a target"),
                        Tx(
                            $"Clique em um inimigo ou aperte {L(TutorialKeyAction.Attack)} para atacar.",
                            $"Click an enemy or press {L(TutorialKeyAction.Attack)} to attack."),
                        new[] { L(TutorialKeyAction.AttackClick), L(TutorialKeyAction.Attack) },
                        new[] { L(TutorialKeyAction.PadAttack), L(TutorialKeyAction.PadAttackPs) },
                        Tx(
                            $"Dica: segure {L(TutorialKeyAction.Attack)} (ou ligue o medalhão AUTO ATAQUE à esquerda das skills) para atacar continuamente. Aperte {L(TutorialKeyAction.CycleNearestTarget)} (ou Mouse 4) para trocar de alvo.",
                            $"Tip: hold {L(TutorialKeyAction.Attack)} (or toggle the AUTO ATTACK medallion left of your skills) to fight continuously. Press {L(TutorialKeyAction.CycleNearestTarget)} (or Mouse 4) to switch targets."));
                case GameplayTutorialStep.Skills:
                    return new GameplayTutorialStepCopy(
                        step, Tx("Habilidades", "Skills"),
                        Tx(
                            $"Use as teclas {L(TutorialKeyAction.Skill1)} a {L(TutorialKeyAction.Skill8)} para soltar habilidades da barra inferior. Um clique direito curto no mundo usa a habilidade {L(TutorialKeyAction.Skill2)}.",
                            $"Use keys {L(TutorialKeyAction.Skill1)} to {L(TutorialKeyAction.Skill8)} to cast skills from the bottom bar. A short right-click on the world casts skill {L(TutorialKeyAction.Skill2)}."),
                        new[] { L(TutorialKeyAction.Skill1), L(TutorialKeyAction.Skill2), L(TutorialKeyAction.Skill3), L(TutorialKeyAction.Skill4), "5–8", L(TutorialKeyAction.SkillMouse2) },
                        new[] { L(TutorialKeyAction.PadSkill), L(TutorialKeyAction.PadSkillPs) },
                        Tx(
                            "Clique com o botão direito em qualquer slot da barra inferior para trocar a habilidade. O medalhão à esquerda liga o AUTO ATAQUE.",
                            "Right-click any slot on the bottom bar to swap its skill. The medallion on the left toggles AUTO ATTACK."));
                case GameplayTutorialStep.Potion:
                    return new GameplayTutorialStepCopy(
                        step, Tx("Poções nos Atalhos", "Quick-Slot Potions"),
                        Tx(
                            $"Aperte {L(TutorialKeyAction.Potion)}, {L(TutorialKeyAction.ManaPotion)}, G, V ou F4 para usar os 5 slots rápidos logo acima da barra de habilidades. Clique com o botão direito em qualquer slot (ou em uma poção no Inventário [{L(TutorialKeyAction.Inventory)}] → \"Uso Rápido\") para trocar o item.",
                            $"Press {L(TutorialKeyAction.Potion)}, {L(TutorialKeyAction.ManaPotion)}, G, V or F4 to use the 5 quick slots right above your skill bar. Right-click any slot (or a potion in Inventory [{L(TutorialKeyAction.Inventory)}] → \"Quick Use\") to swap the item."),
                        new[] { L(TutorialKeyAction.Potion), L(TutorialKeyAction.ManaPotion), "G", "V", "F4", L(TutorialKeyAction.Inventory) },
                        new[] { L(TutorialKeyAction.PadPotion), L(TutorialKeyAction.PadPotionDpad), L(TutorialKeyAction.PadPotionPs) },
                        Tx(
                            $"O botão da Bolsa ({L(TutorialKeyAction.Inventory)}) fica logo ao lado das poções. Clicar em um slot usa a poção na hora.",
                            $"The Bag button ({L(TutorialKeyAction.Inventory)}) sits right next to your potions. Clicking any slot uses the potion right away."));
                case GameplayTutorialStep.Interact:
                    return new GameplayTutorialStepCopy(
                        step, Tx("Interagir", "Interact"),
                        Tx(
                            $"Chegue perto de um baú, NPC, checkpoint, pilar ou portal e aperte {L(TutorialKeyAction.Interact)} ou {L(TutorialKeyAction.Confirm)} para interagir.",
                            $"Get close to a chest, NPC, checkpoint, pillar or portal and press {L(TutorialKeyAction.Interact)} or {L(TutorialKeyAction.Confirm)} to interact."),
                        new[] { L(TutorialKeyAction.Interact), L(TutorialKeyAction.Confirm) },
                        new[] { L(TutorialKeyAction.PadInteract), L(TutorialKeyAction.PadInteractPs) },
                        Tx(
                            $"Sempre que algo interativo estiver ao alcance, o aviso [{L(TutorialKeyAction.Interact)}] aparece acima das barras de vida e mana.",
                            $"Whenever something interactive is in reach, the [{L(TutorialKeyAction.Interact)}] prompt appears above your health and mana bars."));
                case GameplayTutorialStep.Inventory:
                    return new GameplayTutorialStepCopy(
                        step, Tx("Inventário e ficha", "Inventory and hero sheet"),
                        Tx(
                            $"Clique no cartão do herói no topo esquerdo ou aperte {L(TutorialKeyAction.Inventory)} (Inventário 10×8), {L(TutorialKeyAction.CharacterSheet)} (Ficha), {L(TutorialKeyAction.Equipment)} (Equip.), {L(TutorialKeyAction.SkillTree)} (Habilidades), {L(TutorialKeyAction.Attributes)} (Atributos) ou {L(TutorialKeyAction.Consumables)} (Clã).",
                            $"Click your hero card at the top left or press {L(TutorialKeyAction.Inventory)} (10×8 Bag), {L(TutorialKeyAction.CharacterSheet)} (Sheet), {L(TutorialKeyAction.Equipment)} (Gear), {L(TutorialKeyAction.SkillTree)} (Skills), {L(TutorialKeyAction.Attributes)} (Stats), or {L(TutorialKeyAction.Consumables)} (Clan)."),
                        new[] { L(TutorialKeyAction.Inventory), L(TutorialKeyAction.CharacterSheet), L(TutorialKeyAction.Equipment), L(TutorialKeyAction.SkillTree), L(TutorialKeyAction.Attributes), L(TutorialKeyAction.Consumables) },
                        new[] { L(TutorialKeyAction.PadInventory), L(TutorialKeyAction.PadInventoryPs) },
                        Tx(
                            $"Dentro da ficha, use {L(TutorialKeyAction.CameraLeft)}/{L(TutorialKeyAction.CameraRight)} (ou LB/RB) para trocar de aba e clique direito nos itens para usar, equipar ou mandar ao Uso Rápido.",
                            $"Inside the sheet, use {L(TutorialKeyAction.CameraLeft)}/{L(TutorialKeyAction.CameraRight)} (or LB/RB) to switch tabs and right-click items to use, equip or assign to Quick Use."));
                case GameplayTutorialStep.MapMenus:
                    return new GameplayTutorialStepCopy(
                        step, Tx("Mapa e menus", "Map and menus"),
                        Tx(
                            $"À direita ficam o Minimapa ({L(TutorialKeyAction.Minimap)} alterna / {L(TutorialKeyAction.Map)} expande) e as Crônicas de ANU ({L(TutorialKeyAction.Journal)}). {L(TutorialKeyAction.Bestiary)} abre o bestiário e {L(TutorialKeyAction.PartyAI)} controla a IA dos parceiros.",
                            $"On the right sit the Minimap ({L(TutorialKeyAction.Minimap)} toggles / {L(TutorialKeyAction.Map)} expands) and ANU Chronicles ({L(TutorialKeyAction.Journal)}). {L(TutorialKeyAction.Bestiary)} opens the bestiary and {L(TutorialKeyAction.PartyAI)} controls partner AI."),
                        new[] { L(TutorialKeyAction.Map), L(TutorialKeyAction.Minimap), L(TutorialKeyAction.Journal), L(TutorialKeyAction.Bestiary), L(TutorialKeyAction.PartyAI), L(TutorialKeyAction.Cancel) },
                        new[] { L(TutorialKeyAction.PadCancel), L(TutorialKeyAction.PadCancelPs) },
                        Tx(
                            $"{L(TutorialKeyAction.Cancel)} abre as Configurações (e fecha o painel aberto). Lá, o botão Rever tutorial / Atalhos mostra este guia de novo.",
                            $"{L(TutorialKeyAction.Cancel)} opens Settings (and closes the open panel). There, Review tutorial / Shortcuts reopens this guide."));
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
