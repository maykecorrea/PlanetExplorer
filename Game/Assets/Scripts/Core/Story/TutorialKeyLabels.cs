using System;

namespace PlanetDiscover.Core.Story
{
    /// <summary>
    /// Ações de input cujos rótulos o tutorial mostra.
    /// Os valores 0–39 são 1:1 com <c>GameInputAction</c> de feat/interact-prompt-rebind
    /// (mesmos nomes e inteiros). Depois do merge, a troca é uma linha:
    /// <c>TutorialKeyLabels.Resolver = a =&gt; GameInputBindings.KeycapOf((GameInputAction)(int)a);</c>
    /// e, no boot, <c>GameInputBindings.Changed += () =&gt; TutorialKeyLabels.RaiseChanged();</c>
    /// Os padrões de teclado abaixo espelham o catálogo de <c>InputBindingMap</c> (não inventar teclas).
    /// Ações &gt;= 100 são só de exibição (mouse / controle) e não entram no serviço de rebind.
    /// </summary>
    public enum TutorialKeyAction
    {
        MoveForward = 0,
        MoveLeft = 1,
        MoveBack = 2,
        MoveRight = 3,
        Interact = 4,
        Confirm = 5,
        Cancel = 6,
        Attack = 7,
        Skill1 = 8,
        Skill2 = 9,
        Skill3 = 10,
        Skill4 = 11,
        Skill5 = 12,
        Skill6 = 13,
        Skill7 = 14,
        Skill8 = 15,
        Potion = 16,
        CameraLeft = 17,
        CameraRight = 18,
        SprintDodge = 19,
        Inventory = 20,
        CharacterSheet = 21,
        Map = 22,
        QuickSave = 23,
        CycleUnit = 24,
        Walk = 25,
        Jump = 26,
        SurfaceDodge = 27,
        Crouch = 28,
        WeaponCombo = 30,
        ShipLanding = 31,
        Bestiary = 32,
        Minimap = 33,
        SkillTree = 34,
        Attributes = 35,
        Equipment = 36,
        Consumables = 37,
        Journal = 38,
        PartyAI = 39,
        Sprint = 40,
        ManaPotion = 41,
        TacticalPause = 42,
        GenesisRoots = 43,
        CameraReset = 44,
        /// <summary>Próximo alvo (Caps Lock), espelha GameInputAction.CycleNearestTarget.</summary>
        CycleNearestTarget = 45,

        // Somente exibição (não existem em GameInputAction).
        ClickMove = 100,
        AttackClick = 101,
        SkillMouse2 = 102,
        PadMove = 103,
        PadCameraLeft = 104,
        PadCameraRight = 105,
        PadCameraLeftPs = 106,
        PadCameraRightPs = 107,
        PadAttack = 108,
        PadAttackPs = 109,
        PadPotion = 110,
        PadPotionDpad = 111,
        PadPotionPs = 112,
        PadInteract = 113,
        PadInteractPs = 114,
        PadInventory = 115,
        PadInventoryPs = 116,
        PadSave = 117,
        PadSavePs = 118,
        PadSprint = 119,
        PadSprintPs = 120,
        PadCancel = 121,
        PadCancelPs = 122,
        PadSkill = 123,
        PadSkillPs = 124,
        // Mouse / controle de câmera e mapa (só exibição)
        MouseWheel = 125,
        MouseRightDrag = 126,
        PadCameraStick = 127,
        PadCameraReset = 128
    }

    /// <summary>
    /// Único ponto de rótulo de tecla do tutorial. Hoje devolve os padrões do catálogo
    /// de rebind; depois do merge aponta para <c>GameInputBindings.KeycapOf</c>.
    /// </summary>
    public static class TutorialKeyLabels
    {
        /// <summary>Primeiro inteiro que não é GameInputAction (mouse / controle).</summary>
        public const int FirstDisplayOnlyAction = 100;

        /// <summary>Gancho do serviço de rebind. Se devolver vazio, cai no padrão.</summary>
        public static Func<TutorialKeyAction, string> Resolver;

        /// <summary>Disparado quando os rótulos devem ser redesenhados (ex.: GameInputBindings.Changed).</summary>
        public static event Action Changed;

        public static void ResetResolverForTests()
        {
            Resolver = null;
            Changed = null;
        }

        public static void RaiseChanged() => Changed?.Invoke();

        public static string Get(TutorialKeyAction action)
        {
            // Resolver = GameInputBindings.KeycapOf (ligado em TutorialKeyLabelsBridge, camada Presentation).
            if (Resolver != null)
            {
                string resolved = Resolver(action);
                if (!string.IsNullOrEmpty(resolved))
                    return resolved;
            }
            return GetDefault(action);
        }

        /// <summary>
        /// Mesmo formato de <c>GameInputBindings.FormatInteractPrompt</c>: "[F] Abrir Baú".
        /// Depois do merge: <c>return GameInputBindings.FormatInteractPrompt(verb);</c>
        /// O tutorial NÃO cria um prompt flutuante — só expõe o formatador.
        /// </summary>
        public static string FormatInteractPrompt(string verb)
        {
            string keycap = Get(TutorialKeyAction.Interact);
            string k = string.IsNullOrEmpty(keycap) ? "?" : keycap.Trim();
            if (k.Length > 0 && k[0] != '[') k = "[" + k + "]";
            string v = string.IsNullOrEmpty(verb) ? "Interagir" : verb.Trim();
            return k + " " + v;
        }

        public static bool IsRebindable(TutorialKeyAction action)
            => (int)action >= 0 && (int)action < FirstDisplayOnlyAction;

        public static string GetDefault(TutorialKeyAction action)
        {
            // Padrões 0–35 = InputBindingMap.Catalog + InputBindingMap.Keycap (feat/interact-prompt-rebind).
            switch (action)
            {
                case TutorialKeyAction.MoveForward: return "W";
                case TutorialKeyAction.MoveLeft: return "A";
                case TutorialKeyAction.MoveBack: return "S";
                case TutorialKeyAction.MoveRight: return "D";
                case TutorialKeyAction.Interact: return "F";
                case TutorialKeyAction.Confirm: return "Enter";
                case TutorialKeyAction.Cancel: return "Esc";
                case TutorialKeyAction.Attack: return "Espaço";
                case TutorialKeyAction.Skill1: return "1";
                case TutorialKeyAction.Skill2: return "2";
                case TutorialKeyAction.Skill3: return "3";
                case TutorialKeyAction.Skill4: return "4";
                case TutorialKeyAction.Skill5: return "5";
                case TutorialKeyAction.Skill6: return "6";
                case TutorialKeyAction.Skill7: return "7";
                case TutorialKeyAction.Skill8: return "8";
                case TutorialKeyAction.Potion: return "R";
                case TutorialKeyAction.CameraLeft: return "Q";
                case TutorialKeyAction.CameraRight: return "E";
                case TutorialKeyAction.SprintDodge: return "Alt";
                case TutorialKeyAction.Inventory: return "I";
                case TutorialKeyAction.CharacterSheet: return "C";
                case TutorialKeyAction.Map: return "M";
                case TutorialKeyAction.QuickSave: return "F5";
                case TutorialKeyAction.CycleUnit: return "Tab";
                case TutorialKeyAction.Walk: return "Alt";
                case TutorialKeyAction.Jump: return "'/~";
                case TutorialKeyAction.SurfaceDodge: return "V";
                case TutorialKeyAction.Crouch: return "X";
                case TutorialKeyAction.WeaponCombo: return "G";
                case TutorialKeyAction.ShipLanding: return "L";
                case TutorialKeyAction.Bestiary: return "Clique";
                case TutorialKeyAction.Minimap: return "N";
                case TutorialKeyAction.SkillTree: return "K";
                case TutorialKeyAction.Attributes: return "P";
                case TutorialKeyAction.Equipment: return "O";
                case TutorialKeyAction.Consumables: return "F6";
                case TutorialKeyAction.Journal: return "J";
                case TutorialKeyAction.PartyAI: return "Y";
                case TutorialKeyAction.Sprint: return "Shift";
                case TutorialKeyAction.ManaPotion: return "T";
                case TutorialKeyAction.TacticalPause: return "Z";
                case TutorialKeyAction.GenesisRoots: return "X";
                case TutorialKeyAction.CameraReset: return "Home";
                case TutorialKeyAction.CycleNearestTarget: return "Caps Lock";

                case TutorialKeyAction.ClickMove: return "Clique (mover)";
                case TutorialKeyAction.AttackClick: return "Clique";
                case TutorialKeyAction.SkillMouse2: return "Botão Dir.";
                case TutorialKeyAction.PadMove: return "Stick Esq.";
                case TutorialKeyAction.PadCameraLeft: return "LB";
                case TutorialKeyAction.PadCameraRight: return "RB";
                case TutorialKeyAction.PadCameraLeftPs: return "L1";
                case TutorialKeyAction.PadCameraRightPs: return "R1";
                case TutorialKeyAction.PadAttack: return "X";
                case TutorialKeyAction.PadAttackPs: return "□";
                case TutorialKeyAction.PadPotion: return "LT";
                case TutorialKeyAction.PadPotionDpad: return "↓";
                case TutorialKeyAction.PadPotionPs: return "L2";
                case TutorialKeyAction.PadInteract: return "A";
                case TutorialKeyAction.PadInteractPs: return "✕";
                case TutorialKeyAction.PadInventory: return "View";
                case TutorialKeyAction.PadInventoryPs: return "SHARE";
                case TutorialKeyAction.PadSave: return "Start";
                case TutorialKeyAction.PadSavePs: return "OPTIONS";
                case TutorialKeyAction.PadSprint: return "RT";
                case TutorialKeyAction.PadSprintPs: return "R2";
                case TutorialKeyAction.PadCancel: return "B";
                case TutorialKeyAction.PadCancelPs: return "○";
                case TutorialKeyAction.PadSkill: return "Y";
                case TutorialKeyAction.PadSkillPs: return "△";
                case TutorialKeyAction.MouseWheel: return "Roda do mouse";
                case TutorialKeyAction.MouseRightDrag: return "Botão Dir. + arrastar";
                case TutorialKeyAction.PadCameraStick: return "Stick Dir.";
                case TutorialKeyAction.PadCameraReset: return "R3";
                default: return "";
            }
        }
    }
}
