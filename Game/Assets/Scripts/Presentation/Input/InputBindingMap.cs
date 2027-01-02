using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace PlanetDiscover.Presentation.Input
{
    /// <summary>
    /// Ações reais de input do jogo (teclado remapeável). Contextos evitam "conflito" entre teclas
    /// que só existem em modos que não rodam ao mesmo tempo (ex.: Espaço ataca em Khar-Dûn e pausa na arena).
    /// </summary>
    public enum GameInputAction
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
        /// <summary>Painel Controle da IA dos parceiros (feat/party-join). Padrão Y; D-pad ↑ no controle.</summary>
        PartyAI = 39,
        /// <summary>Correr (Shift), separado da Esquiva (Alt) e da câmera (Ctrl).</summary>
        Sprint = 40,
        /// <summary>Poção de Mana (T).</summary>
        ManaPotion = 41,
        /// <summary>Pausa Tática no combate do mapa (Z): congela a luta para escolher alvo/ponto fraco e enfileirar habilidades (feat/boss-genese).</summary>
        TacticalPause = 42,
        /// <summary>Relíquia Raízes da Gênese (X). Fora da barra 1–8; não conflita com Agachar (X só na superfície).</summary>
        GenesisRoots = 43,
        /// <summary>Resetar câmera (Home / clique no analógico direito): volta ao ângulo padrão atrás do herói.</summary>
        CameraReset = 44,
        /// <summary>Próximo alvo (Caps Lock; Mouse 4 como alternativa fixa): cicla do inimigo vivo mais perto para fora.</summary>
        CycleNearestTarget = 45
    }

    [Flags]
    public enum GameInputContext
    {
        None = 0,
        Always = 1,
        Movement = 2,
        WorldCombat = 4,
        TacticalArena = 8,
        PlanetSurface = 16,
        StarMap = 32,
        All = Always | Movement | WorldCombat | TacticalArena | PlanetSurface | StarMap
    }

    /// <summary>Metadados de uma ação (rótulo PT-BR, tecla padrão, contexto, grupo da aba Atalhos).</summary>
    public readonly struct GameInputActionInfo
    {
        public readonly GameInputAction Action;
        public readonly string Label;
        public readonly string Group;
        public readonly Key DefaultKey;
        public readonly GameInputContext Context;
        public readonly string Notes;
        /// <summary>Texto curto de ajuda (PT-BR) para o menu Atalhos e tooltips.</summary>
        public readonly string Description;

        public GameInputActionInfo(GameInputAction action, string label, string group, Key defaultKey, GameInputContext context, string notes = "", string description = "")
        {
            Action = action;
            Label = label ?? "";
            Group = group ?? "";
            DefaultKey = defaultKey;
            Context = context;
            Notes = notes ?? "";
            Description = description ?? "";
        }

        public string TooltipText =>
            !string.IsNullOrEmpty(Description) ? Description
            : (!string.IsNullOrEmpty(Notes) ? Notes : (Label ?? ""));
    }

    /// <summary>
    /// Mapa puro de teclas (sem Keyboard.current). Testável em EditMode.
    /// Persistência é um JSON simples por conta; o store é injetável (PlayerPrefs no jogo, memória nos testes).
    /// </summary>
    public sealed class InputBindingMap
    {
        public const string PrefsKeyPrefix = "PD_KeyBinds_";
        public const string DefaultAccountId = "DEFAULT_ACC";

        public static readonly GameInputActionInfo[] Catalog =
        {
            new GameInputActionInfo(GameInputAction.MoveForward, "Mover frente", "Movimento", Key.W, GameInputContext.Movement, "", "Anda para frente no mundo."),
            new GameInputActionInfo(GameInputAction.MoveLeft, "Mover esquerda", "Movimento", Key.A, GameInputContext.Movement, "", "Anda para a esquerda."),
            new GameInputActionInfo(GameInputAction.MoveBack, "Mover trás", "Movimento", Key.S, GameInputContext.Movement, "", "Anda para trás."),
            new GameInputActionInfo(GameInputAction.MoveRight, "Mover direita", "Movimento", Key.D, GameInputContext.Movement, "", "Anda para a direita."),
            new GameInputActionInfo(GameInputAction.Sprint, "Correr", "Movimento", Key.LeftShift, GameInputContext.Movement | GameInputContext.WorldCombat | GameInputContext.PlanetSurface, "", "Segure Shift para correr mais rápido."),
            new GameInputActionInfo(GameInputAction.SprintDodge, "Esquivar", "Movimento", Key.LeftAlt, GameInputContext.Movement | GameInputContext.WorldCombat, "", "Faz uma esquiva rápida com Alt."),
            new GameInputActionInfo(GameInputAction.Walk, "Andar (passo)", "Movimento", Key.LeftAlt, GameInputContext.PlanetSurface, "", "Caminha devagar segurando Alt."),
            new GameInputActionInfo(GameInputAction.CameraLeft, "Câmera esquerda", "Câmera", Key.Q, GameInputContext.Movement | GameInputContext.WorldCombat, "", "Gira a câmera para a esquerda (ou segure Ctrl + mouse)."),
            new GameInputActionInfo(GameInputAction.CameraRight, "Câmera direita", "Câmera", Key.E, GameInputContext.Movement | GameInputContext.WorldCombat, "", "Gira a câmera para a direita (ou segure Ctrl + mouse)."),
            new GameInputActionInfo(GameInputAction.CameraReset, "Resetar câmera", "Câmera", Key.Home, GameInputContext.Movement | GameInputContext.WorldCombat, "No controle: clique no analógico direito (R3).", "Volta a câmera para o ângulo padrão: atrás do herói, levemente acima, com o horizonte à vista."),
            new GameInputActionInfo(GameInputAction.Interact, "Interagir", "Mundo", Key.F, GameInputContext.WorldCombat | GameInputContext.PlanetSurface, "Enter (Confirmar) também interage no mundo.", "Interage com o que está perto — baú, NPC, pilar ou portal."),
            new GameInputActionInfo(GameInputAction.Confirm, "Confirmar", "Geral", Key.Enter, GameInputContext.Always, "", "Confirma a escolha ou avança o diálogo."),
            new GameInputActionInfo(GameInputAction.Cancel, "Menu / Cancelar", "Geral", Key.Escape, GameInputContext.Always, "", "Abre as configurações, ou fecha o painel que estiver aberto."),
            new GameInputActionInfo(GameInputAction.Attack, "Atacar", "Combate", Key.Space, GameInputContext.WorldCombat, "Aperte ou segure Espaço (ou clique no monstro) para ativar o auto-ataque contínuo no inimigo mais próximo; [1–8] usam habilidades.", "Aperte ou segure [Espaço] (ou clique em um monstro) para travar e executar auto-ataque contínuo no inimigo mais próximo."),
            new GameInputActionInfo(GameInputAction.Skill1, "Habilidade 1", "Combate", Key.Digit1, GameInputContext.WorldCombat | GameInputContext.TacticalArena | GameInputContext.StarMap, "", "Usa a habilidade do slot 1 da barra da classe (mira automaticamente no inimigo mais próximo)."),
            new GameInputActionInfo(GameInputAction.Skill2, "Habilidade 2", "Combate", Key.Digit2, GameInputContext.WorldCombat | GameInputContext.TacticalArena | GameInputContext.StarMap, "Espaço ou clique direito no monstro ativa auto-caça contínua.", "Usa a habilidade do slot 2 da barra da classe (mira automaticamente no inimigo mais próximo)."),
            new GameInputActionInfo(GameInputAction.Skill3, "Habilidade 3", "Combate", Key.Digit3, GameInputContext.WorldCombat | GameInputContext.TacticalArena | GameInputContext.StarMap, "", "Usa a habilidade do slot 3 da barra da classe."),
            new GameInputActionInfo(GameInputAction.Skill4, "Habilidade 4", "Combate", Key.Digit4, GameInputContext.WorldCombat | GameInputContext.TacticalArena | GameInputContext.StarMap, "", "Usa a habilidade do slot 4 da barra da classe."),
            new GameInputActionInfo(GameInputAction.Skill5, "Habilidade 5", "Combate", Key.Digit5, GameInputContext.WorldCombat | GameInputContext.TacticalArena | GameInputContext.StarMap, "", "Usa a habilidade do slot 5 da barra da classe."),
            new GameInputActionInfo(GameInputAction.Skill6, "Habilidade 6", "Combate", Key.Digit6, GameInputContext.WorldCombat | GameInputContext.TacticalArena | GameInputContext.StarMap, "", "Usa a habilidade do slot 6 da barra da classe."),
            new GameInputActionInfo(GameInputAction.Skill7, "Habilidade 7", "Combate", Key.Digit7, GameInputContext.WorldCombat | GameInputContext.TacticalArena | GameInputContext.StarMap, "", "Usa a habilidade do slot 7 da barra da classe."),
            new GameInputActionInfo(GameInputAction.Skill8, "Habilidade 8", "Combate", Key.Digit8, GameInputContext.WorldCombat | GameInputContext.TacticalArena | GameInputContext.StarMap, "", "Usa a habilidade do slot 8 da barra da classe."),
            new GameInputActionInfo(GameInputAction.GenesisRoots, "Raízes da Gênese (relíquia)", "Combate", Key.X, GameInputContext.WorldCombat, "Tecla própria, fora da barra 1–8. X não conflita com Agachar (só na superfície).", "Solta a habilidade de relíquia da Espada do Destino (Raízes da Gênese), liberada ao derrotar o Devorador de Crosta. Padrão: [X]."),
            new GameInputActionInfo(GameInputAction.TacticalPause, "Pausa Tática", "Combate", Key.Z, GameInputContext.WorldCombat, "Só em combate.", "Congela o combate do mapa: clique num alvo ou no ponto fraco esmeralda (pinça em regeneração) para focar e enfileire habilidades [1–8] ou a relíquia [X]. Aperte de novo para retomar."),
            new GameInputActionInfo(GameInputAction.CycleNearestTarget, "Próximo alvo", "Combate", Key.CapsLock, GameInputContext.WorldCombat, "Mouse 4 (botão lateral de voltar) também troca de alvo. Ignorado enquanto você digita.", "Mira no inimigo vivo mais perto que não é o alvo atual; apertando de novo, passa para o próximo mais distante. O alvo ganha um anel no chão."),
            new GameInputActionInfo(GameInputAction.Potion, "Poção de Vida", "Combate", Key.R, GameInputContext.WorldCombat | GameInputContext.PlanetSurface, "", "Bebe uma poção de vida da mochila ou inventário."),
            new GameInputActionInfo(GameInputAction.ManaPotion, "Poção de Mana", "Combate", Key.T, GameInputContext.WorldCombat | GameInputContext.PlanetSurface, "", "Bebe uma poção de mana da mochila ou inventário."),
            new GameInputActionInfo(GameInputAction.Jump, "Pular", "Movimento", Key.Backquote, GameInputContext.Movement | GameInputContext.WorldCombat | GameInputContext.PlanetSurface, "Tecla ['/~] (acima do Tab, ao lado do 1) pula em todos os mapas (Khar-Dûn, Vael-Mora, Mundo dos Sonhos, Nave-Mãe, Hangar, Áurea-Nexo e superfície).", "Pula no mundo com a tecla ['/~] (remapeável em Configurações)."),
            new GameInputActionInfo(GameInputAction.SurfaceDodge, "Esquiva (superfície)", "Superfície", Key.V, GameInputContext.PlanetSurface, "", "Esquiva ou avanço rápido na superfície."),
            new GameInputActionInfo(GameInputAction.Crouch, "Agachar", "Superfície", Key.X, GameInputContext.PlanetSurface, "", "Agacha o herói na exploração da superfície."),
            new GameInputActionInfo(GameInputAction.WeaponCombo, "Combo da arma", "Superfície", Key.G, GameInputContext.PlanetSurface, "", "Desfere um golpe em sequência com a arma na superfície."),
            new GameInputActionInfo(GameInputAction.ShipLanding, "Pousar Nave-Mãe", "Superfície", Key.L, GameInputContext.PlanetSurface, "", "Manda a Nave-Mãe pousar na superfície."),
            new GameInputActionInfo(GameInputAction.Inventory, "Inventário", "Interface", Key.I, GameInputContext.Always, "", "Abre o inventário (grade 10×8). Aperte de novo para fechar."),
            new GameInputActionInfo(GameInputAction.CharacterSheet, "Ficha do herói", "Interface", Key.C, GameInputContext.Always, "", "Abre a ficha do herói (aba Nível). Aperte de novo para fechar."),
            new GameInputActionInfo(GameInputAction.SkillTree, "Árvore de habilidades", "Interface", Key.K, GameInputContext.Always, "", "Abre a árvore de habilidades e classes. Aperte de novo para fechar."),
            new GameInputActionInfo(GameInputAction.Attributes, "Atributos", "Interface", Key.P, GameInputContext.Always, "", "Abre os atributos e a aba Nível. Aperte de novo para fechar."),
            new GameInputActionInfo(GameInputAction.Equipment, "Equipamentos", "Interface", Key.O, GameInputContext.Always, "", "Abre a aba de equipamentos da ficha. Aperte de novo para fechar."),
            new GameInputActionInfo(GameInputAction.Consumables, "Organização do Clã", "Interface", Key.F6, GameInputContext.Always, "", "Abre a aba do Clã (Organização, Facções e Guerras). Aperte de novo para fechar. A tecla H é só da Detonação Remota de Minas no voo espacial."),
            new GameInputActionInfo(GameInputAction.Bestiary, "Bestiário", "Interface", Key.None, GameInputContext.Always, "", "Abre o códice do bestiário pelo menu (sem atalho de teclado)."),
            new GameInputActionInfo(GameInputAction.Journal, "Missões / Crônicas", "Interface", Key.J, GameInputContext.Always, "", "Abre o diário de missões e as Crônicas de ANU. Aperte de novo para fechar."),
            new GameInputActionInfo(GameInputAction.Map, "Mapa da fase", "Interface", Key.M, GameInputContext.Always, "", "Abre ou fecha o mapa expandido da fase atual. Na Nave-Mãe, abre o mapa estelar/cósmico."),
            new GameInputActionInfo(GameInputAction.Minimap, "Minimapa (ciclo)", "Interface", Key.N, GameInputContext.Always, "", "Alterna o modo de exibição do minimapa."),
            new GameInputActionInfo(GameInputAction.QuickSave, "Salvar (slots)", "Interface", Key.F5, GameInputContext.Always, "", "Abre os 4 slots para salvar o jogo."),
            new GameInputActionInfo(GameInputAction.PartyAI, "Controle da IA (parceiros)", "Interface", Key.Y, GameInputContext.WorldCombat, "D-pad ↑ no controle. Só com um parceiro no grupo.", "Abre o painel Controle da IA: modo, alvo, habilidade, poção e distância dos parceiros. Aperte de novo para fechar."),
            new GameInputActionInfo(GameInputAction.CycleUnit, "Ciclar unidade", "Interface", Key.Tab, GameInputContext.TacticalArena, "", "Troca a unidade ativa no combate tático."),
        };

        /// <summary>True quando a ação aceita atalho e remapeamento por teclado (Bestiário abre apenas pela UI/menu).</summary>
        public static bool SupportsKeyboardShortcut(GameInputAction action) => action != GameInputAction.Bestiary;

        private readonly Dictionary<GameInputAction, Key> _keys = new Dictionary<GameInputAction, Key>();

        public InputBindingMap() => RestoreDefaults();

        public static GameInputActionInfo InfoOf(GameInputAction action)
        {
            for (int i = 0; i < Catalog.Length; i++)
                if (Catalog[i].Action == action) return Catalog[i];
            return default;
        }

        /// <summary>
        /// Conflitos no mapa padrão: duas ações com a mesma tecla e contexto que pode ocorrer ao mesmo tempo.
        /// Espaço (ataque vs pulo) não entra — os contextos não se cruzam. R é só da Poção de Vida e T da Poção de Mana.
        /// </summary>
        public static int CountDefaultContextConflicts()
        {
            int n = 0;
            for (int i = 0; i < Catalog.Length; i++)
            {
                if (Catalog[i].DefaultKey == Key.None) continue;
                for (int j = i + 1; j < Catalog.Length; j++)
                {
                    if (Catalog[j].DefaultKey == Key.None) continue;
                    if (Catalog[i].DefaultKey == Catalog[j].DefaultKey && ContextsOverlap(Catalog[i].Action, Catalog[j].Action))
                        n++;
                }
            }
            return n;
        }

        public void RestoreDefaults()
        {
            _keys.Clear();
            for (int i = 0; i < Catalog.Length; i++)
                _keys[Catalog[i].Action] = Catalog[i].DefaultKey;
        }

        public Key GetKey(GameInputAction action)
        {
            if (_keys.TryGetValue(action, out var key)) return key;
            return InfoOf(action).DefaultKey;
        }

        public void SetKey(GameInputAction action, Key key) => _keys[action] = key;

        /// <summary>Duas ações conflitam se compartilham a tecla e o contexto (podem ser apertadas no mesmo modo).</summary>
        public static bool ContextsOverlap(GameInputAction a, GameInputAction b)
        {
            return (InfoOf(a).Context & InfoOf(b).Context) != 0;
        }

        public bool TryFindConflict(GameInputAction action, Key key, out GameInputAction conflict)
        {
            if (key == Key.None)
            {
                conflict = action;
                return false;
            }
            foreach (var kv in _keys)
            {
                if (kv.Key == action) continue;
                if (kv.Value == key && ContextsOverlap(action, kv.Key))
                {
                    conflict = kv.Key;
                    return true;
                }
            }
            conflict = action;
            return false;
        }

        /// <summary>Aplica o rebind. Se houver conflito, devolve a outra ação e não altera nada (o UI pergunta se troca).</summary>
        public bool TryRebind(GameInputAction action, Key key, out GameInputAction conflict)
        {
            if (!SupportsKeyboardShortcut(action))
            {
                conflict = action;
                return false;
            }
            if (TryFindConflict(action, key, out conflict))
                return false;
            _keys[action] = key;
            conflict = action;
            return true;
        }

        /// <summary>Troca as teclas das duas ações (confirmação de conflito).</summary>
        public void Swap(GameInputAction action, GameInputAction other)
        {
            var a = GetKey(action);
            var b = GetKey(other);
            _keys[action] = b;
            _keys[other] = a;
        }

        /// <summary>Atribui a tecla a <paramref name="action"/> e devolve a tecla antiga à ação em conflito.</summary>
        public void TakeAndGiveBack(GameInputAction action, Key newKey, GameInputAction conflict)
        {
            var previous = GetKey(action);
            _keys[action] = newKey;
            _keys[conflict] = previous;
        }

        public static string Keycap(Key key)
        {
            switch (key)
            {
                case Key.None: return "Clique";
                case Key.LeftShift:
                case Key.RightShift: return "Shift";
                case Key.LeftCtrl:
                case Key.RightCtrl: return "Ctrl";
                case Key.LeftAlt:
                case Key.RightAlt: return "Alt";
                case Key.Escape: return "Esc";
                case Key.Enter:
                case Key.NumpadEnter: return "Enter";
                case Key.Space: return "Espaço";
                case Key.Backquote: return "'/~";
                case Key.Tab: return "Tab";
                case Key.CapsLock: return "Caps Lock";
                case Key.Digit1: case Key.Numpad1: return "1";
                case Key.Digit2: case Key.Numpad2: return "2";
                case Key.Digit3: case Key.Numpad3: return "3";
                case Key.Digit4: case Key.Numpad4: return "4";
                case Key.Digit5: case Key.Numpad5: return "5";
                case Key.Digit6: case Key.Numpad6: return "6";
                case Key.Digit7: case Key.Numpad7: return "7";
                case Key.Digit8: case Key.Numpad8: return "8";
                case Key.Digit9: case Key.Numpad9: return "9";
                case Key.Digit0: case Key.Numpad0: return "0";
                case Key.LeftArrow: return "←";
                case Key.RightArrow: return "→";
                case Key.UpArrow: return "↑";
                case Key.DownArrow: return "↓";
                default:
                    string n = key.ToString();
                    if (n.StartsWith("Digit") && n.Length > 5) return n.Substring(5);
                    if (n.Length == 1) return n.ToUpperInvariant();
                    return n;
            }
        }

        public string KeycapOf(GameInputAction action) => Keycap(GetKey(action));

        /// <summary>Texto do prompt flutuante, ex. "[F] Abrir Baú". A tecla é a configurada, não um literal.</summary>
        public static string FormatInteractPrompt(string keycap, string verb)
        {
            string k = string.IsNullOrEmpty(keycap) ? "?" : keycap.Trim();
            if (k.Length > 0 && k[0] != '[') k = "[" + k + "]";
            string v = string.IsNullOrEmpty(verb) ? "Interagir" : verb.Trim();
            return k + " " + v;
        }

        public string ToJson(string accountId)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("{\"accountId\":\"").Append(Escape(accountId ?? DefaultAccountId)).Append("\",\"keys\":{");
            bool first = true;
            foreach (var kv in _keys)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append('"').Append(kv.Key).Append("\":\"").Append(kv.Value).Append('"');
            }
            sb.Append("}}");
            return sb.ToString();
        }

        public void LoadJson(string json)
        {
            RestoreDefaults();
            if (string.IsNullOrEmpty(json)) return;
            int keysAt = json.IndexOf("\"keys\":", StringComparison.Ordinal);
            if (keysAt < 0) return;
            int brace = json.IndexOf('{', keysAt);
            int end = json.IndexOf('}', brace + 1); // fecha o objeto "keys" (LastIndexOf pegava o '}' externo e perdia a última tecla)
            if (brace < 0 || end <= brace) return;
            string body = json.Substring(brace + 1, end - brace - 1);
            var parts = body.Split(',');
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i].Trim();
                int colon = p.IndexOf(':');
                if (colon <= 0) continue;
                string an = Unquote(p.Substring(0, colon));
                string kn = Unquote(p.Substring(colon + 1));
                if (Enum.TryParse(an, out GameInputAction action) && Enum.TryParse(kn, out Key key))
                    _keys[action] = key;
            }
            MigrateLegacyDefaults();
        }

        /// <summary>
        /// Regra do jogo: H é exclusivo da Detonação Remota de Minas no voo espacial (inventário = I).
        /// Contas salvas com a aba do Clã/itens em H, ou com o inventário em H, são migradas.
        /// </summary>
        void MigrateReservedDetonateKey()
        {
            if (GetKey(GameInputAction.Inventory) == Key.H)
                _keys[GameInputAction.Inventory] = Key.I;
            if (GetKey(GameInputAction.Consumables) == Key.H)
                _keys[GameInputAction.Consumables] = Key.F6;
        }

        /// <summary>
        /// Migra contas salvas antes das novas teclas padrão:
        /// - Walk no LeftCtrl → LeftAlt.
        /// - Sprint no LeftCtrl (layout antigo) → LeftShift (libera Ctrl para a câmera); se SprintDodge estava no LeftShift padrão → LeftAlt.
        /// - Contas salvas no layout anterior (Jump em Space com Attack em None ou Space) → devolve Auto-Ataque para Space e move Pular para Backquote ('/~).
        /// </summary>
        void MigrateLegacyDefaults()
        {
            MigrateReservedDetonateKey();
            if (GetKey(GameInputAction.Bestiary) != Key.None)
                _keys[GameInputAction.Bestiary] = Key.None;
            if (GetKey(GameInputAction.Walk) == Key.LeftCtrl)
                _keys[GameInputAction.Walk] = Key.LeftAlt;
            if (GetKey(GameInputAction.Sprint) == Key.LeftCtrl)
            {
                _keys[GameInputAction.Sprint] = Key.LeftShift;
                if (GetKey(GameInputAction.SprintDodge) == Key.LeftShift)
                    _keys[GameInputAction.SprintDodge] = Key.LeftAlt;
            }
            if (GetKey(GameInputAction.Jump) == Key.Space
                && (GetKey(GameInputAction.Attack) == Key.None || GetKey(GameInputAction.Attack) == Key.Space))
            {
                _keys[GameInputAction.Attack] = Key.Space;
                _keys[GameInputAction.Jump] = Key.Backquote;
            }
        }

        private static string Escape(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");

        private static string Unquote(string s)
        {
            s = (s ?? "").Trim();
            if (s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"')
                s = s.Substring(1, s.Length - 2);
            return s.Replace("\\\"", "\"").Replace("\\\\", "\\");
        }
    }

    public interface IInputBindingStore
    {
        string Load(string accountId);
        void Save(string accountId, string json);
    }

    /// <summary>Store em memória, para testes de persistência sem PlayerPrefs.</summary>
    public sealed class MemoryInputBindingStore : IInputBindingStore
    {
        public readonly Dictionary<string, string> Data = new Dictionary<string, string>(StringComparer.Ordinal);

        public string Load(string accountId)
        {
            if (accountId != null && Data.TryGetValue(accountId, out var json)) return json;
            return "";
        }

        public void Save(string accountId, string json)
        {
            Data[accountId ?? InputBindingMap.DefaultAccountId] = json ?? "";
        }
    }

    /// <summary>
    /// Verbos do prompt de interação (mundo). Só o objeto mais próximo é mostrado;
    /// baú aberto / já usado some via <see cref="WorldInteractPromptLogic.ShouldShow"/>.
    /// </summary>
    public static class WorldInteractPromptLogic
    {
        public static string VerbForSocket(string socketName)
        {
            if (string.IsNullOrEmpty(socketName)) return "Interagir";
            if (socketName.StartsWith("Socket_Chest_", StringComparison.OrdinalIgnoreCase)
                || socketName.StartsWith("super_chest_", StringComparison.OrdinalIgnoreCase)
                || socketName.StartsWith("chest_", StringComparison.OrdinalIgnoreCase))
                return "Abrir Baú";
            if (socketName.StartsWith("Socket_Checkpoint_", StringComparison.OrdinalIgnoreCase)) return "Ativar Checkpoint";
            if (socketName == "Socket_Camp_Shelter" || socketName == "Socket_Camp_Hearth"
                || socketName.StartsWith("Socket_Camp_Shelter") || socketName.StartsWith("Socket_Camp_Hearth"))
                return "Descansar";
            if (socketName == "Socket_NPC_DwarfMerchant") return "Falar";
            if (socketName == "Socket_Personagem_Leste") return "Falar";
            if (socketName == "Socket_FloorInscriptionTablet" || socketName == "Socket_FloorInscription_Tablet")
                return "Ler — Ative na ordem para desbloquear o caminho";
            if (socketName.StartsWith("Socket_Pillar_", StringComparison.OrdinalIgnoreCase)
                || socketName.StartsWith("Socket_PuzzlePillar_", StringComparison.OrdinalIgnoreCase))
                return "Girar Pilar";
            if (socketName == "Socket_FloatingCrystal_Pedestal" || socketName == "Socket_CrystalPedestal") return "Coletar Cristal";
            if (socketName == "Socket_EntryStairs_CenarioB")
                return "Sair da Caverna";
            if (socketName == "Trigger_ToCenarioB" || socketName == "Socket_CaveEntrance_Arch"
                || socketName == "Trigger_ToCenarioC" || socketName == "Socket_HiddenPortal_West"
                || socketName == "Socket_EntryPortal_FromCenarioB" || socketName == "Socket_CollapsingGallery_Korr"
                || socketName == "Socket_Portal_ToCenarioC")
                return "Entrar";
            return "Interagir";
        }

        public static string Format(string keycap, string verb) => InputBindingMap.FormatInteractPrompt(keycap, verb);

        /// <summary>
        /// Compatível com fix/chest-open-model (CanShowInteractPrompt): se o gate existir e for falso, o prompt some.
        /// </summary>
        public static bool ShouldShow(bool hasTarget, bool canShowInteractPrompt)
        {
            return hasTarget && canShowInteractPrompt;
        }
    }
}
