using System;

namespace PlanetDiscover.Core.Story
{
    public enum GameplayTutorialStep
    {
        Move = 0,
        Camera = 1,
        Attack = 2,
        Skills = 3,
        Potion = 4,
        Interact = 5,
        Inventory = 6,
        Save = 7,
        Summary = 8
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
        PreviousButton = 10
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
                    new[] { L(TutorialKeyAction.CameraLeft), L(TutorialKeyAction.CameraRight) },
                    new[] { L(TutorialKeyAction.PadCameraLeft), L(TutorialKeyAction.PadCameraRight), L(TutorialKeyAction.PadCameraLeftPs), L(TutorialKeyAction.PadCameraRightPs) },
                    "Arrastar dir. gira · Roda/Stick dá zoom"),
                Row(TutorialSummaryGroup.Movement, "Correr",
                    new[] { L(TutorialKeyAction.Sprint), L(TutorialKeyAction.SprintDodge) },
                    new[] { L(TutorialKeyAction.PadSprint), L(TutorialKeyAction.PadSprintPs) },
                    "Ctrl corre · Shift esquiva"),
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

        public static GameplayTutorialStepCopy Get(GameplayTutorialStep step, Func<TutorialKeyAction, string> labels)
        {
            labels = labels ?? TutorialKeyLabels.Get;
            string L(TutorialKeyAction a) => labels(a);
            switch (step)
            {
                case GameplayTutorialStep.Move:
                    return new GameplayTutorialStepCopy(
                        step, "Andar",
                        MoveBody,
                        new[] { L(TutorialKeyAction.MoveForward), L(TutorialKeyAction.MoveLeft), L(TutorialKeyAction.MoveBack), L(TutorialKeyAction.MoveRight) },
                        new[] { L(TutorialKeyAction.PadMove) },
                        footer: $"Segure {L(TutorialKeyAction.Sprint)} para correr mais rápido e aperte {L(TutorialKeyAction.SprintDodge)} para esquivar (controle: {L(TutorialKeyAction.PadSprint)} / {L(TutorialKeyAction.PadSprintPs)}).",
                        caption: MoveClickCaption);
                case GameplayTutorialStep.Camera:
                    return new GameplayTutorialStepCopy(
                        step, "Câmera",
                        $"Aperte {L(TutorialKeyAction.CameraLeft)} ou {L(TutorialKeyAction.CameraRight)} (ou segure o botão direito e arraste) para girar a visão. A roda do mouse aproxima ou afasta.",
                        new[] { L(TutorialKeyAction.CameraLeft), L(TutorialKeyAction.CameraRight) },
                        new[] { L(TutorialKeyAction.PadCameraLeft), L(TutorialKeyAction.PadCameraRight) },
                        $"No PlayStation: {L(TutorialKeyAction.PadCameraLeftPs)} e {L(TutorialKeyAction.PadCameraRightPs)}. O analógico direito também gira e dá zoom.");
                case GameplayTutorialStep.Attack:
                    return new GameplayTutorialStepCopy(
                        step, "Atacar",
                        $"Clique em um inimigo ou aperte {L(TutorialKeyAction.Attack)} para atacar.",
                        new[] { L(TutorialKeyAction.AttackClick), L(TutorialKeyAction.Attack) },
                        new[] { L(TutorialKeyAction.PadAttack), L(TutorialKeyAction.PadAttackPs) },
                        $"Dica: segure {L(TutorialKeyAction.Attack)} (ou {L(TutorialKeyAction.PadAttack)} / Quadrado no controle) para atacar continuamente e focar o próximo inimigo próximo.");
                case GameplayTutorialStep.Skills:
                    return new GameplayTutorialStepCopy(
                        step, "Habilidades",
                        $"Use as teclas {L(TutorialKeyAction.Skill1)} a {L(TutorialKeyAction.Skill8)} para soltar habilidades da barra. Um clique direito curto no mundo também usa a habilidade {L(TutorialKeyAction.Skill2)}.",
                        new[] { L(TutorialKeyAction.Skill1), L(TutorialKeyAction.Skill2), L(TutorialKeyAction.Skill3), L(TutorialKeyAction.Skill4), "5–8", L(TutorialKeyAction.SkillMouse2) },
                        new[] { L(TutorialKeyAction.PadSkill), L(TutorialKeyAction.PadSkillPs) },
                        "Clique com o botão direito em qualquer slot da barra inferior para trocar a habilidade daquele atalho.");
                case GameplayTutorialStep.Potion:
                    return new GameplayTutorialStepCopy(
                        step, "Poções nos Atalhos",
                        $"Aperte {L(TutorialKeyAction.Potion)}, {L(TutorialKeyAction.ManaPotion)}, G ou V para usar os 4 slots rápidos da barra lateral. Para definir qual poção vai em cada tecla, abra o Inventário ({L(TutorialKeyAction.Inventory)}) ou Itens ({L(TutorialKeyAction.Consumables)}), clique com o botão direito na poção e escolha \"Uso Rápido\".",
                        new[] { L(TutorialKeyAction.Potion), L(TutorialKeyAction.ManaPotion), "G", "V", L(TutorialKeyAction.Inventory), L(TutorialKeyAction.Consumables) },
                        new[] { L(TutorialKeyAction.PadPotion), L(TutorialKeyAction.PadPotionDpad), L(TutorialKeyAction.PadPotionPs) },
                        $"Clicar em um slot da barra lateral direita usa o item na hora. A tecla {L(TutorialKeyAction.Consumables)} abre a aba de Itens e Poções.");
                case GameplayTutorialStep.Interact:
                    return new GameplayTutorialStepCopy(
                        step, "Interagir",
                        $"Chegue perto de um baú, NPC, checkpoint, pilar ou portal e aperte {L(TutorialKeyAction.Interact)} ou {L(TutorialKeyAction.Confirm)} para interagir.",
                        new[] { L(TutorialKeyAction.Interact), L(TutorialKeyAction.Confirm) },
                        new[] { L(TutorialKeyAction.PadInteract), L(TutorialKeyAction.PadInteractPs) },
                        $"Sempre que algo interativo estiver ao alcance, o aviso [{L(TutorialKeyAction.Interact)}] aparece na tela.");
                case GameplayTutorialStep.Inventory:
                    return new GameplayTutorialStepCopy(
                        step, "Inventário e ficha",
                        $"Aperte {L(TutorialKeyAction.Inventory)} para abrir o inventário (bolsa 10×8), {L(TutorialKeyAction.CharacterSheet)} para a ficha do herói, {L(TutorialKeyAction.Equipment)} para equipamentos ou {L(TutorialKeyAction.SkillTree)} para habilidades.",
                        new[] { L(TutorialKeyAction.Inventory), L(TutorialKeyAction.CharacterSheet), L(TutorialKeyAction.Equipment), L(TutorialKeyAction.SkillTree) },
                        new[] { L(TutorialKeyAction.PadInventory), L(TutorialKeyAction.PadInventoryPs) },
                        $"Dentro da ficha, use {L(TutorialKeyAction.CameraLeft)}/{L(TutorialKeyAction.CameraRight)} (ou LB/RB) para trocar de aba e clique direito nos itens para usar, equipar ou mandar ao Uso Rápido.");
                case GameplayTutorialStep.Save:
                    return new GameplayTutorialStepCopy(
                        step, "Salvar o jogo",
                        $"Aperte {L(TutorialKeyAction.QuickSave)} a qualquer momento para abrir os 4 slots de save manual.",
                        new[] { L(TutorialKeyAction.QuickSave) },
                        new[] { L(TutorialKeyAction.PadSave), L(TutorialKeyAction.PadSavePs) },
                        "Ativar os Monólitos de Checkpoint nos mapas também salva automaticamente seu ponto de retorno.");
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
        public const int StepCount = 9;
        public const int InteractiveStepCount = 8;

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
