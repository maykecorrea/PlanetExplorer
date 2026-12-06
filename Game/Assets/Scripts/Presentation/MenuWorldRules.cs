namespace PlanetDiscover.Presentation
{
    /// <summary>Quais telas estão abertas agora (leitura crua dos controladores de UI).</summary>
    public struct MenuWorldInputs
    {
        // ---- Congelam o mundo (única exceção: cinemáticos, loading, tutorial/evento roteirizado) ----
        public bool CutsceneVideo;      // vídeo de cutscene
        public bool SlowMoDilemma;      // dilema em câmera lenta (tem o próprio timeScale)
        public bool MapLoading;         // tela de loading/transição de mapa
        public bool KnightIntro;        // fade/encenação do encontro com Valerius
        public bool PillarPuzzle;       // modal do Enigma dos 4 Pilares
        public bool TutorialConfirm;    // "Pular tutorial?" (tutorial bloqueante)
        public bool PartyJoinModal;     // convite de entrada na party (evento roteirizado)
        public bool PartyAiTutorial;    // tutorial da IA do parceiro (bloqueante)
        public bool BalloonDialogue;    // balões do encontro roteirizado (câmera capturada)

        // ---- Menus de gameplay: o mundo CONTINUA; teclas de skill/hotbar seguem valendo ----
        public bool Shop;               // mercador / ferreiro
        public bool SaveSlots;          // slots de save / checkpoint
        public bool ChestLoot;          // loot do baú
        public bool CharacterSheet;     // ficha / inventário / herói / skills
        public bool Bestiary;           // bestiário
        public bool Journal;            // diário / mapa

        // ---- Mundo continua, mas o input de jogo fica travado (rebind de teclas, diálogo por teclado) ----
        public bool Settings;           // configurações (rebind)
        public bool ShortcutsMenu;      // menu de atalhos
        public bool PartyDialogue;      // caixa de diálogo da party
        public bool PartyAiPanel;       // painel da IA do parceiro
    }

    public struct MenuWorldState
    {
        /// <summary>O sim do mundo (IA, combate, spawns, projéteis, status, animações) PARA neste frame.</summary>
        public bool FreezeWorld;
        /// <summary>Nenhum input de jogo (ponteiro, WASD, skills, Espaço) é lido.</summary>
        public bool LockAllInput;
        /// <summary>Algum menu/diálogo (mole ou duro) está aberto.</summary>
        public bool AnyMenuOpen;
        /// <summary>Menu de gameplay aberto sem travar teclas de skill: ponteiro/Enter/F ficam com o menu, hotbar segue.</summary>
        public bool SoftMenuOnly;
    }

    /// <summary>
    /// Regra única (pura, testável) de quando a UI pode parar o mundo.
    /// Pedido do Mayke (t536u, estilo ARPG online): abrir loja/inventário/herói/skills/mapa/bestiário/baú/configurações
    /// NÃO pausa nada — os monstros continuam batendo. Exceções documentadas em Game/Docs/NO_PAUSE_MENUS.md.
    /// </summary>
    public static class MenuWorldRules
    {
        public static MenuWorldState Evaluate(in MenuWorldInputs i)
        {
            bool freeze = i.CutsceneVideo || i.SlowMoDilemma || i.MapLoading || i.KnightIntro || i.PillarPuzzle
                          || i.TutorialConfirm || i.PartyJoinModal || i.PartyAiTutorial || i.BalloonDialogue;
            bool soft = i.Shop || i.SaveSlots || i.ChestLoot || i.CharacterSheet || i.Bestiary || i.Journal;
            bool locking = i.Settings || i.ShortcutsMenu || i.PartyDialogue || i.PartyAiPanel;
            return new MenuWorldState
            {
                FreezeWorld = freeze,
                LockAllInput = freeze || locking,
                AnyMenuOpen = freeze || soft || locking,
                SoftMenuOnly = !freeze && !locking && soft
            };
        }

        /// <summary>O Update da cena deve rodar o tick de combate/IA/spawns neste frame?</summary>
        public static bool ShouldTickWorld(in MenuWorldState s) => !s.FreezeWorld;

        /// <summary>O herói ignora WASD/zoom/rotação de câmera (cliques já passam pelo UIInputBlocker)? Auto-approach de alvo segue.</summary>
        public static bool ShouldIgnoreManualHeroInput(in MenuWorldState s) => s.AnyMenuOpen;

        /// <summary>Menus de gameplay fecham quando o herói cai (não dá pra comprar poção morto).</summary>
        public static bool ShouldCloseMenusOnHeroDown(bool heroDown, in MenuWorldState s) => heroDown && s.AnyMenuOpen && !s.FreezeWorld;
    }
}
