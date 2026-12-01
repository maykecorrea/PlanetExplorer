using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace PlanetDiscover.Core
{
    /// <summary>
    /// Catálogo e motor completo de tradução PT-BR → Inglês (AAA) em C# puro (PlanetDiscover.Core, noEngineReferences).
    /// Opera em 3 camadas determinísticas e com cache O(1):
    ///   1) Dicionário exato (frases, botões, menus, diálogos, telas de loading, tutorial, dilema, combate cósmico, física 3D, conquista, ferreiro, rádio);
    ///   2) Regras parametrizadas (Regex) para strings dinâmicas interpoladas (HP, Mana, Soberanos, Dia, Nível, Distância, Cooldowns, Prompts [F]);
    ///   3) Glossário frase-a-frase e palavra-a-palavra (preservando tags rich-text &lt;color&gt;, números, atalhos e nomes próprios).
    /// </summary>
    public static class EnglishTextCatalog
    {
        private const int MaxCacheEntries = 4096;
        private static readonly Dictionary<string, string> Cache = new Dictionary<string, string>(StringComparer.Ordinal);

        private readonly struct RegexRule
        {
            public readonly Regex Pattern;
            public readonly string Replacement;

            public RegexRule(string pattern, string replacement, RegexOptions options = RegexOptions.Compiled)
            {
                Pattern = new Regex(pattern, options);
                Replacement = replacement;
            }
        }

        // =====================================================================
        // 1. DICIONÁRIO EXATO (VERBATIM AAA ENGLISH)
        // =====================================================================
        private static readonly Dictionary<string, string> Exact = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // --- Login, Registro, Menu Principal & Criação do Herói ---
            ["✦ CRÔNICAS DO ÉTER PARTIDO ✦"] = "✦ CHRONICLES OF THE SHATTERED AETHER ✦",
            ["Acesso à Conta · Progresso salvo no BD exclusivo do seu Login"] = "Account Access · Progress saved to your dedicated account database",
            ["ENTRAR"] = "SIGN IN",
            ["CRIAR CONTA"] = "CREATE ACCOUNT",
            ["E-MAIL"] = "EMAIL",
            ["USUÁRIO"] = "USERNAME",
            ["E-MAIL OU USUÁRIO"] = "EMAIL OR USERNAME",
            ["SENHA"] = "PASSWORD",
            ["CONFIRMAR SENHA"] = "CONFIRM PASSWORD",
            ["Mostrar / Ocultar Senha"] = "Show / Hide Password",
            ["ENTRAR NO JOGO  ▸"] = "ENTER GAME  ▸",
            ["CRIAR CONTA & ENTRAR  ▸"] = "CREATE ACCOUNT & PLAY  ▸",
            ["SAIR DO JOGO"] = "QUIT GAME",
            ["SAIR PARA O DESKTOP"] = "EXIT TO DESKTOP",
            ["SAIR"] = "EXIT",
            ["Manter conectado automaticamente"] = "Keep me signed in automatically",
            ["Lembrar login automaticamente"] = "Remember login automatically",
            ["Conectando…"] = "Connecting…",
            ["Criando conta…"] = "Creating account…",
            ["Salvando sessão de 30 dias…"] = "Saving 30-day session…",
            ["Nenhuma sessão persistente."] = "No active saved session.",
            ["Entre com seu e-mail ou usuário e a senha para carregar seu progresso."] = "Sign in with your email or username and password to load your progress.",
            ["Crie sua conta: e-mail, usuário e senha — todo progresso fica salvo na sua conta."] = "Create your account with email, username and password — all progress is saved to your account.",
            ["PROTEJA SUA CONTA"] = "PROTECT YOUR ACCOUNT",
            ["Adicione seu e-mail pra proteger sua conta e liberar compras na Steam"] = "Add your email to protect your account and unlock Steam purchases",
            ["Seu e-mail vira a identidade da conta. Você só define uma vez."] = "Your email becomes your account identity. You only set it once.",
            ["Não foi possível salvar o e-mail."] = "Could not save email.",
            ["Senha muito curta"] = "Password is too short",
            ["não conferem"] = "do not match",
            ["As senhas não conferem."] = "Passwords do not match.",
            ["CONTA: —"] = "ACCOUNT: —",
            ["CONTINUAR JORNADA  ▸"] = "CONTINUE JOURNEY  ▸",
            ["CONTINUAR (SEM SAVE)"] = "CONTINUE (NO SAVE)",
            ["CONTINUAR ▸"] = "CONTINUE ▸",
            ["NOVO JOGO (HISTÓRIA)"] = "NEW GAME (STORY)",
            ["CONFIGURAÇÕES"] = "SETTINGS",
            ["TROCAR CONTA / LOGOUT"] = "SWITCH ACCOUNT / LOGOUT",
            ["TROCAR CONTA"] = "SWITCH ACCOUNT",
            ["🧪 [DEV] ARENA DE TESTES (CENÁRIO BRANCO)"] = "🧪 [DEV] TEST ARENA (WHITEBOX)",
            ["✦ INÍCIO DA CAMPANHA ✦"] = "✦ CAMPAIGN START ✦",
            ["CRIAÇÃO DO PORTADOR DE ANU"] = "CREATE THE BEARER OF ANU",
            ["Escolha sua linhagem real e nome para iniciar sua jornada na Fase 1 (Khar-Dûn)."] = "Choose your royal lineage and name to begin your journey in Stage 1 (Khar-Dûn).",
            ["★ PRÍNCIPE DE ANU"] = "★ PRINCE OF ANU",
            ["★ PRINCESA DE ANU"] = "★ PRINCESS OF ANU",
            ["Linhagem Solar • Tranças Zero-G • Lâmina Imperial"] = "Solar Lineage • Zero-G Braids • Imperial Blade",
            ["Linhagem Astral • Tranças Zero-G • Lâmina Celestial"] = "Astral Lineage • Zero-G Braids • Celestial Blade",
            ["✦  ESCOLHER RETRATO"] = "✦  CHOOSE PORTRAIT",
            ["NOME DO HERÓI"] = "HERO NAME",
            ["INICIAR JORNADA  ▸"] = "START JOURNEY  ▸",
            ["INICIAR PRÓLOGO  ▸"] = "START PROLOGUE  ▸",
            ["◂  VOLTAR AO MENU"] = "◂  BACK TO MENU",
            ["← VOLTAR"] = "← BACK",
            ["VOLTAR"] = "BACK",
            ["FECHAR"] = "CLOSE",
            ["FECHAR  ✕"] = "CLOSE  ✕",
            ["FECHAR (ESC)"] = "CLOSE (ESC)",
            ["FECHAR [ESC]"] = "CLOSE [ESC]",
            ["SALVAR"] = "SAVE",
            ["SALVAR & VOLTAR  ▸"] = "SAVE & BACK  ▸",
            ["CONFIRMAR"] = "CONFIRM",
            ["CANCELAR"] = "CANCEL",

            // --- Configurações (SettingsModalPanel) ---
            ["✦ CONFIGURAÇÕES DO SISTEMA ✦"] = "✦ SYSTEM SETTINGS ✦",
            ["Personalize gráficos, equilíbrio de brilho/Bloom, áudio, atalhos do teclado, controle Gamepad e idioma."] = "Customize graphics, Bloom/brightness balance, audio, keybindings, Gamepad controls and language.",
            ["VÍDEO & BRILHO"] = "VIDEO & BRIGHTNESS",
            ["ÁUDIO"] = "AUDIO",
            ["CONTROLES & ATALHOS"] = "CONTROLS & SHORTCUTS",
            ["LÓGICA DE COMBATE"] = "COMBAT LOGIC",
            ["Lógica de Combate"] = "Combat Logic",
            ["LÓGICA"] = "LOGIC",
            ["CONTA & SISTEMA"] = "ACCOUNT & SYSTEM",
            ["Exibição & Qualidade Gráfica (PC Desktop)"] = "Display & Graphics Quality (PC Desktop)",
            ["Tela Cheia"] = "Fullscreen",
            ["Usa a resolução nativa do monitor em tela cheia limpa."] = "Uses your monitor's native resolution in crisp fullscreen.",
            ["Sincronização Vertical (VSync)"] = "Vertical Sync (VSync)",
            ["Sombras Dinâmicas 4K"] = "4K Dynamic Shadows",
            ["Sombras suaves em personagens, construções e arenas."] = "Soft shadows on characters, buildings and arenas.",
            ["Anti-Aliasing MSAA 4× & Super nitidez"] = "4× MSAA Anti-Aliasing & Super Sharpness",
            ["PERFIL DE RESOLUÇÃO 3D"] = "3D RESOLUTION PROFILE",
            ["Alta"] = "High",
            ["Média"] = "Medium",
            ["Baixa"] = "Low",
            ["Harmonização de Brilho & Bloom HDR"] = "HDR Brightness & Bloom Balance",
            ["Controla a intensidade do brilho luminoso em magias, cristais e luzes. Recomendado: Equilibrado (55%) ou Suave (35%)."] = "Controls glow intensity on spells, crystals and lights. Recommended: Balanced (55%) or Soft (35%).",
            ["Desligado"] = "Off",
            ["Suave"] = "Soft",
            ["Equilibrado"] = "Balanced",
            ["Vibrante"] = "Vibrant",
            ["Aura de mana celestial"] = "Celestial Mana Aura",
            ["Brilho azul animado na espada, para o cursor não se perder no cenário."] = "Animated blue blade glow so your cursor never gets lost in the scene.",
            ["Mixagem de Áudio"] = "Audio Mixing",
            ["Música (BGM)"] = "Music (BGM)",
            ["Efeitos & Combate (SFX)"] = "Effects & Combat (SFX)",
            ["Vozes & Diálogos"] = "Voices & Dialogues",
            ["• Controla dublagens e falas dos personagens nos diálogos."] = "• Controls character voice lines during dialogues.",
            ["• As cutscenes pós-Boss mantêm sua trilha sonora (BGM) ativa sem conflito de áudio, e os efeitos de combate respondem em tempo real ao ajuste de SFX."] = "• Post-Boss cutscenes keep your game BGM active cleanly, and combat effects respond in real time to SFX volume.",
            ["PC Desktop · Teclado/Mouse & Controle (Gamepad)"] = "PC Desktop · Keyboard/Mouse & Gamepad",
            ["Dispositivo ativo: Teclado + Mouse (conecte um controle Xbox, PlayStation ou Steam Deck a qualquer momento)"] = "Active device: Keyboard + Mouse (connect an Xbox, PlayStation or Steam Deck controller anytime)",
            ["Vibração Tátil do Controle (Rumble)"] = "Controller Haptic Rumble",
            ["Feedback tátil em golpes críticos, STUN do Boss e explosões de arena."] = "Tactile feedback on critical hits, Boss STUN and arena explosions.",
            ["Idioma da Interface & Legendas (7 Idiomas)"] = "Interface & Subtitle Language (7 Languages)",
            ["Atalhos do teclado"] = "Keyboard Shortcuts",
            ["RESTAURAR ATALHOS PADRÃO"] = "RESTORE DEFAULT KEYBINDS",
            ["Atalhos restaurados para o padrão desta conta."] = "Keybindings restored to this account's defaults.",
            ["Teclas trocadas e salvas nesta conta."] = "Keys swapped and saved for this account.",
            ["REVER TUTORIAL / ATALHOS"] = "REVIEW TUTORIAL / SHORTCUTS",
            ["Lógica de Combate — Alvo & Ataque Automático"] = "Combat Logic — Targeting & Auto-Attack",
            ["Ao clicar em uma criatura, o herói se move até o alcance real e inicia combos de Normal Hit sem precisar clicar novamente."] = "Clicking an enemy moves the hero into range and starts Normal Hit combos automatically.",
            ["Ir Automaticamente para o Próximo Inimigo ao Matar"] = "Auto-Target Next Enemy on Kill",
            ["Assim que o alvo atual cai, o herói já trava e corre para atacar o próximo monstro vivo mais próximo."] = "Once the current target falls, the hero immediately locks onto and engages the next nearest enemy.",
            ["WASD Cancela Perseguição Automática"] = "WASD Cancels Auto-Chase",
            ["Permite interromper a corrida automática instantaneamente ao esquivar ou reposicionar no teclado/controle."] = "Instantly cancels auto-chase when dodging or repositioning with keyboard/controller.",
            ["Reaproximação Automática Pós-Knockback"] = "Auto Re-Engage After Knockback",
            ["Se o monstro recuar ou for empurrado, o herói acompanha automaticamente sem travar o auto-attack."] = "If an enemy retreats or is knocked back, the hero follows automatically without stalling auto-attack.",
            ["Alcance Real, Ritmo dos Golpes & Empurrão"] = "True Range, Swing Cadence & Knockback",
            ["Alcance Corpo-a-Corpo (m lógicos)"] = "Melee Reach (logical m)",
            ["Velocidade das Animações de Golpe Normal"] = "Normal Hit Animation Speed",
            ["Empurrão em Crítico de Normal Hit"] = "Critical Normal Hit Knockback",
            ["Tempo de Respiro Pós-Morte (Victory Beat)"] = "Post-Kill Victory Beat",
            ["Anel Holográfico 3D no Alvo Selecionado"] = "3D Holographic Ring on Selected Target",
            ["Mostra o indicador luminoso no chão sob a criatura atualmente travada."] = "Displays a glowing ground ring beneath the currently locked target.",
            ["Números Flutuantes de Dano & Crítico"] = "Floating Damage & Critical Numbers",
            ["Exibe popups coloridos por elemento, crítico e cura em cima das unidades."] = "Displays color-coded elemental, critical and healing popups above units.",
            ["Exibir Tela de Vitória & Despojos ao Vencer"] = "Show Victory & Loot Screen on Win",
            ["Abre o resumo completo com Soberanos, Pó de Cristal, itens e Super Baú do Tesouro."] = "Opens the full summary with Sovereigns, Crystal Dust, items and Super Treasure Chest.",
            ["Forçar Criaturas Sempre Visíveis (Anti-Culling 3D)"] = "Keep Creatures Always Visible (3D Anti-Culling)",
            ["Mantém animação e renderização ativas mesmo com ossos fora da bind-pose para nenhum bicho sumir."] = "Keeps animation and rendering active even outside bind-pose bounds so no creature disappears.",
            ["Substituir Teleporte Seco de Criaturas por Dash Visível"] = "Replace Instant Creature Teleport with Visible Dash",
            ["Impede monstros de desaparecerem instantaneamente ao trocar de platô — usam deslocamento visível com rastro."] = "Prevents monsters from snapping between ledges — they perform a visible dash with trail.",
            ["Dicas de combate"] = "Combat Tips",
            ["Dica de Cristal de Vida"] = "Life Crystal Tip",
            ["Mostra um aviso com a tecla do cristal quando a vida estiver baixa. Pode ser desligada no próprio aviso."] = "Shows a hotkey prompt when HP is low. Can be dismissed directly on the prompt.",
            ["Dica de Cristal de Mana"] = "Mana Crystal Tip",
            ["Mostra um aviso com a tecla do cristal quando a mana estiver baixa. Independente da dica de vida."] = "Shows a hotkey prompt when MP is low. Independent of the HP tip.",
            ["Sessão & Jogo"] = "Session & Game",
            ["↺  RESTAURAR PADRÕES"] = "↺  RESTORE DEFAULTS",
            ["ATIVADO"] = "ON",
            ["DESATIVADO"] = "OFF",
            ["LIGADO"] = "ON",
            ["DESLIGADO"] = "OFF",

            // --- Telas de Loading (MapTransitionLoadingController) ---
            ["COLÔNIA SOBERANA"] = "SOVEREIGN COLONY",
            ["TERRA NOVA — BASE DE ANU"] = "TERRA NOVA — ANU BASE",
            ["Organize sua Party (1–5 heróis), evolua equipamentos na forja e decole do Hangar Orbital."] = "Organize your Party (1–5 heroes), upgrade gear at the forge and launch from the Orbital Hangar.",
            ["CAPÍTULO I · MAPA 1"] = "CHAPTER I · MAP 1",
            ["KHAR-DÛN — SUPERFÍCIE DE FERRO"] = "KHAR-DÛN — IRON SURFACE",
            ["CAPÍTULO I · PLANETA"] = "CHAPTER I · PLANET",
            ["KHAR-DÛN — TERRA DE VALERIUS KORR"] = "KHAR-DÛN — LAND OF VALERIUS KORR",
            ["\"Força verdadeira não é gritar mais alto — é dominar o próprio ego no meio do caos.\" — Valerius Korr"] = "\"True strength is not shouting louder — it is mastering your own ego in the midst of chaos.\" — Valerius Korr",
            ["CAPÍTULO I · MAPA 2"] = "CHAPTER I · MAP 2",
            ["KHAR-DÛN — CAVERNA DOS 4 PILARES"] = "KHAR-DÛN — CAVERN OF THE 4 PILLARS",
            ["Observe os símbolos gravados no chão (Direita → Esquerda) antes de girar os 4 Pilares de Luz — errar desperta os Monstros de Pedra."] = "Study the symbols carved into the floor (Right → Left) before turning the 4 Light Pillars — a wrong pattern awakens the Stone Monsters.",
            ["CAPÍTULO II"] = "CHAPTER II",
            ["VAEL-MORA — CIDADELA SUBMERSA"] = "VAEL-MORA — SUNKEN CITADEL",
            ["As ruínas afundadas de Vael-Mora guardam o Cristal da Chama Solar — e o destino do Portador."] = "The sunken ruins of Vael-Mora guard the Solar Flame Crystal — and the Bearer's destiny.",
            ["CAPÍTULO III"] = "CHAPTER III",
            ["FERRUM-IX — FORNALHA INDUSTRIAL"] = "FERRUM-IX — INDUSTRIAL FURNACE",
            ["No mundo de Dante Ferros, cada disparo certeiro aproveita altura e linha de visão."] = "On Dante Ferros's world, every decisive shot leverages high ground and line of sight.",
            ["SETOR VULCÂNICO"] = "VOLCANIC SECTOR",
            ["PYROS IV — CALDEIRAS DE MAGMA"] = "PYROS IV — MAGMA CALDERAS",
            ["A Hidra Mecânica de ANU vigia as forjas vulcânicas — prepare magias de Gelo e Água."] = "The Mechanical Hydra of ANU guards the volcanic forges — prepare Ice and Water spells.",
            ["CAPÍTULO IV"] = "CHAPTER IV",
            ["NÓ-ZERO — MEGAESTRUTURA DO LOOP"] = "NODE-ZERO — LOOP MEGASTRUCTURE",
            ["AETHERION / NÓ-ZERO — MEGAESTRUTURA"] = "AETHERION / NODE-ZERO — MEGASTRUCTURE",
            ["Quebre o ciclo de 11 minutos ao lado de Rhea Voss para resgatar o Cristal do Passado."] = "Break the 11-minute loop alongside Rhea Voss to recover the Crystal of the Past.",
            ["CAPÍTULO V"] = "CHAPTER V",
            ["MIRAGEM DE VIDRO — ORÁCULO SILENCIOSO"] = "GLASS MIRAGE — SILENT ORACLE",
            ["KHARAK DUNA / MIRAGEM DE VIDRO"] = "KHARAK DUNA / GLASS MIRAGE",
            ["Lucien Vey corta ilusões e profecias falsas — confie na ação presente, não no medo do amanhã."] = "Lucien Vey cuts through illusions and false prophecies — trust present action, not fear of tomorrow.",
            ["CAPÍTULO VI"] = "CHAPTER VI",
            ["SELVA VENENOSA DE VYR — COPA-MÃE"] = "VENOMOUS JUNGLE OF VYR — MOTHER-CANOPY",
            ["Prepare antídotos contra Radiação; a força de Nyra Astria floresce onde o veneno queima."] = "Pack Radiation antidotes; Nyra Astria's strength blooms where venom burns.",
            ["CAPÍTULO VII"] = "CHAPTER VII",
            ["FENDA DOS DESTROÇOS"] = "DEBRIS RIFT",
            ["Kieran Ashvale domina saltos extremos entre destroços orbitais — aproveite o terreno elevado."] = "Kieran Ashvale masters extreme leaps across orbital wreckage — seize the high ground.",
            ["CAPÍTULO VIII"] = "CHAPTER VIII",
            ["SANTUÁRIO DO ECLIPSE"] = "ECLIPSE SANCTUARY",
            ["Luz e Sombra caminham juntas: Selene e Noxian harmonizam os Cristais da Polaridade."] = "Light and Shadow walk together: Selene and Noxian harmonize the Polarity Crystals.",
            ["CAPÍTULO IX"] = "CHAPTER IX",
            ["MAR DE NÉVOA ÔMEGA"] = "OMEGA MIST SEA",
            ["Darian Locke conhece cada corrente estelar para romper o bloqueio rumo ao coração de ANU."] = "Darian Locke knows every star current to break the blockade toward the heart of ANU.",
            ["CAPÍTULO X · CLÍMAX"] = "CHAPTER X · CLIMAX",
            ["CORAÇÃO ESTILHAÇADO DE ANU"] = "SHATTERED HEART OF ANU",
            ["Todos os 7 Cristais do Destino e os 9 Heróis Lendários convergem diante do Arquiteto Malakor."] = "All 7 Crystals of Destiny and the 9 Legendary Heroes converge before Architect Malakor.",
            ["NAVEGAÇÃO ESTELAR"] = "STAR NAVIGATION",
            ["MAPA CÓSMICO EM 4 CAMADAS"] = "4-LAYER COSMIC MAP",
            ["Alterne entre Sistema Solar, Galáxias, Nebulosas e Universo — respeite o nível mínimo de cada planeta."] = "Switch between Solar System, Galaxies, Nebulae and Universe — watch each planet's minimum level.",
            ["NAVE-MÃE · HUB DE COMANDO"] = "MOTHERSHIP · COMMAND HUB",
            ["NAVE-MÃE DE ANU — CONVÉSES 1 A 3"] = "ANU MOTHERSHIP — DECKS 1 TO 3",
            ["Coordene sua esquadra, forje equipamentos no Hangar, abra o Mapa Estelar e decole para conquistar novos planetas."] = "Coordinate your squad, forge gear in the workshop, open the Star Map and launch to conquer new planets.",
            ["SIMULAÇÃO TÁTICA"] = "TACTICAL SIMULATION",
            ["ARENA LIVRE 360° — TESTE DE COMBATE"] = "360° FREE ARENA — COMBAT TEST",
            ["Use terreno alto (+40% dano), ataques pelas costas (+45%) e Critical Knockback para derrubar inimigos de platôs."] = "Use high ground (+40% damage), backstabs (+45%) and Critical Knockback to knock enemies off ledges.",
            ["PRÓLOGO"] = "PROLOGUE",
            ["CIDADELA DOURADA DE ANU"] = "GOLDEN CITADEL OF ANU",
            ["O meteoro cristalino rasgou os céus de ANU. Empunhe a Espada do Destino e o Anel Dimensional."] = "The crystalline meteor tore the skies of ANU. Wield the Sword of Destiny and the Dimensional Ring.",
            ["TRANSIÇÃO PLANETÁRIA"] = "PLANETARY TRANSITION",
            ["Pré-carregando sua Party ativa e o terreno do setor destino..."] = "Preloading your active Party and destination sector terrain...",
            ["Carregando setor..."] = "Loading sector...",
            ["Construindo cenário e posicionando Party..."] = "Building environment and deploying Party...",
            ["Pronto!"] = "Ready!",

            // --- Tutorial Introdutório & Dicas Vitais ---
            ["PULAR TUTORIAL"] = "SKIP TUTORIAL",
            ["Próximo"] = "Next",
            ["Pular o tutorial?"] = "Skip the tutorial?",
            ["Sem problema! Você pode ver os atalhos depois em Configurações, no botão Rever tutorial / Atalhos."] = "No problem! You can view shortcuts later in Settings under Review Tutorial / Shortcuts.",
            ["Sim, pular"] = "Yes, skip",
            ["Continuar"] = "Continue",
            ["Você já sabe o básico!"] = "You've got the basics!",
            ["Guarde estes atalhos. Eles valem no teclado e no controle."] = "Keep these shortcuts handy. They work on both keyboard and controller.",
            ["Fechar"] = "Close",
            ["Você pode abrir esta lista de novo em Configurações, no botão Rever tutorial / Atalhos."] = "You can reopen this list anytime in Settings under Review Tutorial / Shortcuts.",
            ["Movimento"] = "Movement",
            ["Combate"] = "Combat",
            ["Andar"] = "Move",
            ["Câmera"] = "Camera",
            ["Correr"] = "Sprint",
            ["Atacar"] = "Attack",
            ["Habilidades"] = "Skills",
            ["Poção"] = "Potion",
            ["Interagir"] = "Interact",
            ["Abrir o baú"] = "Open Chest",
            ["Inventário e ficha"] = "Inventory & Character",
            ["Salvar o jogo"] = "Save Game",
            ["Ficha e itens"] = "Character & Items",
            ["Diário e mapa"] = "Journal & Map",
            ["Salvar"] = "Save",
            ["Configurações"] = "Settings",
            ["IA do grupo"] = "Party AI",
            ["Use WASD para andar, ou clique no chão para ir até lá."] = "Use WASD to move, or click the ground to walk there.",
            ["Clique no chão para ir até lá."] = "Click the ground to move there.",
            ["Zoom: roda ou analógico dir."] = "Zoom: mouse wheel or right stick",
            ["Ctrl corre · Shift esquiva"] = "Ctrl sprints · Shift dodges",
            ["Clique no inimigo"] = "Click an enemy",
            ["Dir. = habilidade 2"] = "Right-click = Skill 2",
            ["Vida e Mana"] = "Health & Mana",
            ["Baús e objetos"] = "Chests & objects",
            ["Inventário, ficha, skills, atributos, equipamentos e itens"] = "Inventory, sheet, skills, attributes, gear & items",
            ["Bestiário, missões, mapa e minimapa"] = "Bestiary, quests, map & minimap",
            ["Com um parceiro no grupo"] = "With a partner in your party",
            ["Usar Cristal de Vida"] = "Use Life Crystal",
            ["Usar Cristal de Mana"] = "Use Mana Crystal",
            ["Base marcada no mapa — descanse lá para encher sua vida"] = "Base marked on map — rest there to restore full HP",
            ["Não visualizar mais esta dica"] = "Don't show this tip again",

            // --- Fase 1 Khar-Dûn: Diálogo de Valerius, Objetivos & Dilema 7s ---
            ["Crônicas de ANU"] = "Chronicles of ANU",
            ["CRÔNICAS DE ANU"] = "CHRONICLES OF ANU",
            ["Você matou sete batedores da minha horda. Três mereciam porque atacavam sem pensar. Quatro me deram trabalho para treinar. Responda antes que eu abra seu peito: o que um sobrevivente luminoso de ANU está fazendo no meu quintal?"] = "You killed seven scouts from my horde. Three deserved it for charging blindly. Four took real effort to train. Answer before I split your chest open: what is a luminous survivor of ANU doing in my backyard?",
            ["Minha nave caiu com o núcleo partido. Preciso entrar na caverna e alcançar o subterrâneo para conseguir energia e sair daqui."] = "My ship crashed with a shattered core. I need to enter the cavern and reach the depths to gather energy and get off this world.",
            ["*Riso curto pelo nariz* 'Sair daqui'... Vocês luminosos sempre têm pressa. Lá nas profundezas existe um grande fragmento de cristal — e eu quero devolver a visita a quem atacou meu clã no céu. Você tem a nave. Eu tenho o caminho."] = "*Short scoff* 'Get off this world'... You luminous ones are always in a hurry. Deep underground lies a massive crystal shard — and I want to return the favor to whoever attacked my clan from the sky. You have the ship. I know the way.",
            ["(riso curto pelo nariz) 'Sair daqui'... Vocês luminosos sempre têm pressa. Lá nas profundezas existe um grande fragmento de cristal — e eu quero devolver a visita a quem atacou meu clã no céu. Você tem a nave. Eu tenho o caminho."] = "(short scoff) 'Get off this world'... You luminous ones are always in a hurry. Deep underground lies a massive crystal shard — and I want to return the favor to whoever attacked my clan from the sky. You have the ship. I know the way.",
            ["Eu não confio em você. Acabamos de nos conhecer."] = "I don't trust you. We just met.",
            ["Excelente! Se confiasse em quem acabou de conhecer, eu me recusaria a viajar com um idiota."] = "Excellent! If you trusted someone you just met, I'd refuse to travel with an idiot.",
            ["Explore a Cratera da Nave, fortaleça-se nos 3 caminhos (Lv. 1–3) e encontre Valerius Korr na Entrada da Caverna a Leste."] = "Explore the Crash Crater, grow stronger across the 3 paths (Lv. 1–3) and meet Valerius Korr at the East Cave Entrance.",
            ["Atravesse a Entrada da Caverna com Valerius Korr até o Cenário B (Lv. 3–5)."] = "Cross the Cave Entrance with Valerius Korr into Stage B (Lv. 3–5).",
            ["Cenário B: Leia a Placa 'SÍMBOLOS DOS PILARES', alinhe os 4 Pilares do Enigma e atravesse a Ponte de Cristal."] = "Stage B: Read the 'PILLAR SYMBOLS' tablet, align the 4 Enigma Pillars and cross the Crystal Bridge.",
            ["Ordem dos 4 Pilares gravada no chão (NE → SE → NW → SW): [C] → [◇] → [↑] → [⟁]."] = "4-Pillar order carved on the floor (NE → SE → NW → SW): [C] → [◇] → [↑] → [⟁].",
            ["Ponte de Cristal materializada sobre o Precipício! Atravesse até a Ilha Central e pegue o Cristal Flutuante."] = "Crystal Bridge materialized over the Chasm! Cross to the Central Island and claim the Floating Crystal.",
            ["Sequência incorreta! Monstros de Pedra caíram do teto — derrote-os e ajuste os 4 Pilares (C, ◇, ↑, ⟁)."] = "Incorrect sequence! Stone Monsters dropped from the ceiling — defeat them and align the 4 Pillars (C, ◇, ↑, ⟁).",
            ["Cristal coletado! O Portal Oculto a Oeste abriu com luz intensa — atravesse para o Cenário C (Cidade do Koor)!"] = "Crystal collected! The Hidden West Portal opened in blinding light — cross into Stage C (Koor City)!",
            ["Cenário C: Visite O Anão na Cidade do Koor, atravesse as cavernas (Lv. 4–5) e enfrente o Colosso Subterrâneo (BOSS Lv. 6) a Oeste!"] = "Stage C: Visit The Dwarf in Koor City, push through the caverns (Lv. 4–5) and face the Subterranean Colossus (BOSS Lv. 6) to the West!",
            ["O TETO ESTÁ DESABANDO! DECIDA EM MENOS DE 7 SEGUNDOS!"] = "THE CEILING IS COLLAPSING! DECIDE IN UNDER 7 SECONDS!",
            ["VOCÊ MORREU NO DESABAMENTO — VOLTANDO AO CHECKPOINT DO BOSS!"] = "YOU DIED IN THE COLLAPSE — RETURNING TO THE BOSS CHECKPOINT!",
            ["[1] AJUDAR KORR A SALVAR A CIDADE DO KOOR\n(A saída direta fecha — volte tudo pela entrada · GANHA LEALDADE DE KORR)"] = "[1] HELP KORR SAVE KOOR CITY\n(Direct exit collapses — fight back to the entrance · EARNS KORR'S LOYALTY)",
            ["[2] NÃO SALVAR A CIDADE E IR DIRETO\n(Escape imediato sem voltar · Terá consequência grave com Korr no futuro)"] = "[2] ABANDON THE CITY AND ESCAPE DIRECTLY\n(Immediate exit without backtracking · Severe consequences with Korr later)",
            ["A SAÍDA DIRETA DESABOU! Ajude Korr a evacuar a Cidade do Koor e volte TODO o caminho até o Portal de Entrada a Leste!"] = "THE DIRECT EXIT COLLAPSED! Help Korr evacuate Koor City and race ALL the way back to the East Entry Portal!",
            ["FASE 1 CONCLUÍDA! Você escapou direto com o cristal (cicatriz permanente com Korr gravada no Save)."] = "STAGE 1 COMPLETE! You escaped directly with the crystal (permanent rift with Korr recorded in Save).",
            ["FASE 1 CONCLUÍDA! Cidade do Koor salva e retorno concluído — LEALDADE DE VALERIUS KORR CONQUISTADA!"] = "STAGE 1 COMPLETE! Koor City saved and escape completed — VALERIUS KORR'S LOYALTY EARNED!",
            ["CAPÍTULO I CONCLUÍDO"] = "CHAPTER I COMPLETED",

            // --- Nave-Mãe (3 Convéses) & Mapa Estelar Holográfico ---
            ["NAVE-MÃE"] = "MOTHERSHIP",
            ["Nave-Mãe"] = "Mothership",
            ["NAVE-MÃE GOTA D'ÁGUA"] = "DROPLET MOTHERSHIP",
            ["NAVE-MÃE · NÍVEL 1 — PONTE DE COMANDO (MAPA ESTELAR)"] = "MOTHERSHIP · DECK 1 — COMMAND BRIDGE (STAR MAP)",
            ["NAVE-MÃE · NÍVEL 2 — SALA DE MÁQUINAS & OFICINA DO ANÃO"] = "MOTHERSHIP · DECK 2 — ENGINE ROOM & DWARF WORKSHOP",
            ["NAVE-MÃE · NÍVEL 3 — COZINHA & QUARTOS DA TRIPULAÇÃO"] = "MOTHERSHIP · DECK 3 — GALLEY & CREW QUARTERS",
            ["Nave-Mãe · Save Rápido"] = "Mothership · Quick Save",
            ["Check Point — Nave-Mãe"] = "Checkpoint — Mothership",
            ["Checkpoint da Nave (4 Slots de Save + Cura 100%)"] = "Ship Checkpoint (4 Save Slots + 100% Heal)",
            ["Checkpoint da Nave-Mãe pronto."] = "Mothership Checkpoint ready.",
            ["Console de Comando (Mapa Estelar & Rota Orbital)"] = "Command Console (Star Map & Orbital Route)",
            ["Abrir Mapa Estelar Holográfico (Viajar para Planetas)"] = "Open Holographic Star Map (Travel to Planets)",
            ["Elevador -> Descer para Sala de Máquinas (Nível 2)"] = "Elevator -> Go down to Engine Room (Deck 2)",
            ["Elevador -> Subir para Ponte de Comando (Nível 1)"] = "Elevator -> Go up to Command Bridge (Deck 1)",
            ["Elevador -> Voltar para Sala de Máquinas (Nível 2)"] = "Elevator -> Return to Engine Room (Deck 2)",
            ["Inspecionar Núcleo / Reator Quântico da Nave"] = "Inspect Ship Quantum Core / Reactor",
            ["NÚCLEO QUÂNTICO DA NAVE-MÃE"] = "MOTHERSHIP QUANTUM CORE",
            ["Núcleo Quântico estável em 100% de eficiência."] = "Quantum Core stable at 100% efficiency.",
            ["Falar com O Anão (Loja 0% Juros & Ferreiro +0 → +11)"] = "Talk to The Dwarf (0% Interest Shop & Blacksmith +0 → +11)",
            ["O Anão (Sala de Máquinas · 0% Juros)"] = "The Dwarf (Engine Room · 0% Interest)",
            ["Baía da Oficina Vazia (Cidade do Korr não foi salva)"] = "Empty Workshop Bay (Koor City was not saved)",
            ["A oficina está vazia — O Anão permaneceu na Cidade do Korr."] = "The workshop is empty — The Dwarf stayed behind in Koor City.",
            ["Sem o resgate da Cidade do Korr no Capítulo I, o Anão não embarcou na Nave-Mãe."] = "Without rescuing Koor City in Chapter I, The Dwarf did not board the Mothership.",
            ["Quarto do Capitão"] = "Captain's Quarters",
            ["Quarto do Capitão (Descansar 100% HP/MP)"] = "Captain's Quarters (Rest 100% HP/MP)",
            ["Cabines da Tripulação"] = "Crew Cabins",
            ["Cabines de Korr & Heróis Lendários (Conversas & Descanso)"] = "Korr & Legendary Heroes Cabins (Talk & Rest)",
            ["Cozinha da Tripulação"] = "Crew Galley",
            ["Cozinha & Cafeteira (Conversas da Tripulação)"] = "Galley & Coffee Maker (Crew Conversations)",
            ["Mesa de Refeições (Conversas & Banters da Tripulação)"] = "Mess Hall Table (Crew Banter & Talks)",
            ["Refeitório da Nave-Mãe"] = "Mothership Mess Hall",
            ["sem cura aqui — descanse no Quarto do Capitão ou nas Cabines"] = "no healing here — rest in the Captain's Quarters or Cabins",
            ["COMUNICAÇÃO INTERNA DA NAVE-MÃE"] = "MOTHERSHIP INTERNAL COMMS",
            ["MAPA ESTELAR HOLOGRÁFICO — CONQUISTA & COLÔNIAS"] = "HOLOGRAPHIC STAR MAP — CONQUEST & COLONIES",
            ["OBJETIVO DA LINHA OFICIAL: Selecione TERRA NOVA abaixo para iniciar a Conquista da sua 1ª Base Planetária!"] = "MAIN MISSION: Select TERRA NOVA below to begin the Conquest of your 1st Planetary Base!",
            ["Khar-Dûn já foi concluída! Escolha Terra Nova para fundar sua 1ª Base Planetária."] = "Khar-Dûn is already completed! Choose Terra Nova to found your 1st Planetary Base.",
            ["DECOLAR NO ESPAÇO 3D"] = "LAUNCH INTO 3D SPACE",
            ["MAPA ESPACIAL 3D (VOO LIVRE 6-DOF)  ·  Pilote a Nave-Mãe com Gravidade, Inércia Newtoniana, Órbitas e Dobra!"] = "3D SPACE MAP (6-DOF FREE FLIGHT)  ·  Pilot the Mothership with Gravity, Newtonian Inertia, Orbits & Warp!",
            ["CONQUISTAR 1ª BASE"] = "CONQUER 1ST BASE",
            ["CONTINUAR CONQUISTA"] = "CONTINUE CONQUEST",
            ["IR PARA BASE"] = "GO TO BASE",
            ["[CAP. I · ORIGEM]"] = "[CH. I · ORIGIN]",
            ["[ÓRBITA HOSTIL · COMBATE CÓSMICO]"] = "[HOSTILE ORBIT · COSMIC COMBAT]",
            ["[POUSO DA NAVE-MÃE LIBERADO]"] = "[MOTHERSHIP LANDING CLEARED]",
            ["[★ 1ª BASE · POUSAR NAVE-MÃE]"] = "[★ 1ST BASE · LAND MOTHERSHIP]",

            // --- Conquista de Planeta (PlanetConquestHudOverlay) ---
            ["OPERAÇÃO DE CONQUISTA"] = "CONQUEST OPERATION",
            ["OPERAÇÃO DE CONQUISTA PLANETÁRIA"] = "PLANETARY CONQUEST OPERATION",
            ["MISSÃO OFICIAL · 1ª BASE PLANETÁRIA"] = "OFFICIAL MISSION · 1ST PLANETARY BASE",
            ["1ª BASE OFICIAL · COLÔNIA ATIVA"] = "1ST OFFICIAL BASE · ACTIVE COLONY",
            ["1ª BASE PLANETÁRIA FUNDADA"] = "1ST PLANETARY BASE FOUNDED",
            ["1. ÓRBITA"] = "1. ORBIT",
            ["3. POUSO NAVE-MÃE"] = "3. MOTHERSHIP LANDING",
            ["4. BASE ATIVA"] = "4. ACTIVE BASE",
            ["ENFRENTAR GUARDIÃO"] = "FIGHT GUARDIAN",
            ["CONVOCAR NAVE-MÃE [L]"] = "SUMMON MOTHERSHIP [L]",
            ["POUSAR NAVE-MÃE"] = "LAND MOTHERSHIP",
            ["Zona de pouso purificada! Convoque a Nave-Mãe (Gota d'Água) para fundar sua Base."] = "Landing zone secured! Summon the Droplet Mothership to found your Base.",
            ["Mova o cursor sobre o terreno e CLIQUE ESQUERDO (ou [L]) para pousar a Gota d'Água!"] = "Aim at the terrain and LEFT-CLICK (or press [L]) to land the Droplet Mothership!",
            ["Nave-Mãe em metamorfose: erguendo Quartel General e liberando Coletores Gravitacionais..."] = "Mothership metamorphosing: raising Headquarters and deploying Gravity Collectors...",
            ["Colônia ativa — gerando recursos e Soberanos automaticamente a cada ciclo!"] = "Colony active — automatically generating resources and Sovereigns each cycle!",
            ["VOLTAR À NAVE-MÃE"] = "RETURN TO MOTHERSHIP",
            ["COLETAR TRIBUTOS"] = "COLLECT TRIBUTES",
            ["EVOLUIR COLÔNIA"] = "UPGRADE COLONY",
            ["  ·  Colônias produzindo recursos e Soberanos em tempo real"] = "  ·  Colonies producing resources and Sovereigns in real time",

            // --- Mapa Espacial 3D com Física Real 6-DOF (SpaceFlightHudOverlay) ---
            ["NAVEGAÇÃO ESPACIAL 3D · FÍSICA 6-DOF"] = "3D SPACE NAVIGATION · 6-DOF PHYSICS",
            ["RADAR ESTELAR (11 PLANETAS)"] = "STELLAR RADAR (11 PLANETS)",
            ["[ESC] INTERIOR DA NAVE-MÃE"] = "[ESC] MOTHERSHIP INTERIOR",
            ["[O] SINCRONIZAR ÓRBITA"] = "[O] MATCH ORBIT",
            ["[O] ÓRBITA SINCRONIZADA ✓"] = "[O] ORBIT MATCHED ✓",
            ["[TAB] DOBRA QUÂNTICA"] = "[TAB] QUANTUM WARP",
            ["[F] INICIAR CONQUISTA / POUSO"] = "[F] START CONQUEST / LAND",
            ["[F] POUSAR NA COLÔNIA"] = "[F] LAND AT COLONY",
            ["ALERTA TÉRMICO: CORONA SOLAR — ESCUDO REPULSOR ATIVO!"] = "THERMAL ALERT: SOLAR CORONA — REPULSOR SHIELD ACTIVE!",
            ["Z: Assistido / Newtoniano Puro  ·  O: Sincronizar Órbita  ·  TAB: Dobra  ·  F: Pousar"] = "Z: Assisted / Pure Newtonian  ·  O: Match Orbit  ·  TAB: Warp  ·  F: Land",
            ["VOO ASSISTIDO (RCS)"] = "ASSISTED FLIGHT (RCS)",
            ["NEWTONIANO PURO (ZERO ATRITO)"] = "PURE NEWTONIAN (ZERO DRAG)",
            ["FORÇA G: 0.00 G"] = "G-FORCE: 0.00 G",
            ["GRAVIDADE: 0.00 m/s²"] = "GRAVITY: 0.00 m/s²",
            ["V. ORBITAL: 0.0 m/s  |  ESCAPE: 0.0 m/s"] = "ORBITAL V: 0.0 m/s  |  ESCAPE: 0.0 m/s",

            // --- Combate Cósmico Tático AAA + Diretor de Órbita (CosmicCombatHudOverlay) ---
            ["COMBATE CÓSMICO"] = "COSMIC COMBAT",
            ["INICIAR COMBATE CÓSMICO"] = "LAUNCH COSMIC COMBAT",
            ["DESCER AO PLANETA (CONQUISTA)"] = "DESCEND TO PLANET (CONQUEST)",
            ["[ESPAÇO] CÂMERA LENTA (0.25x)"] = "[SPACE] SLOW-MO (0.25x)",
            ["[ESPAÇO] CÂMERA LENTA TÁTICA (0.25x)"] = "[SPACE] TACTICAL SLOW-MO (0.25x)",
            ["[ESPAÇO] VISÃO MARECHAL 0.25x ATIVA"] = "[SPACE] MARSHAL VISION 0.25x ACTIVE",
            ["ENERGIA QUÂNTICA: 40/100"] = "QUANTUM ENERGY: 40/100",
            ["LANÇA (+15% ATK)"] = "SPEAR (+15% ATK)",
            ["MURALHA (+25% DEF)"] = "WALL (+25% DEF)",
            ["FLANCO (IGNORA VANGUARDA)"] = "FLANK (BYPASSES VANGUARD)",
            ["[Q] AVANÇAR"] = "[Q] ADVANCE",
            ["[W] PROTEGER NAVE-MÃE"] = "[W] PROTECT MOTHERSHIP",
            ["[E] INTERCEPTAR"] = "[E] INTERCEPT",
            ["[1] CANHÃO SOLAR"] = "[1] SOLAR CANNON",
            ["[2] DOMO ESCUDO"] = "[2] SHIELD DOME",
            ["[3] PULSO PEM"] = "[3] EMP PULSE",
            ["[4] SOBRECARGA"] = "[4] OVERDRIVE",
            ["RETIRADA TÁTICA (3s · SEM DANO)"] = "TACTICAL RETREAT (3s · NO DAMAGE)",
            ["RETIRADA TÁTICA (3s)"] = "TACTICAL RETREAT (3s)",
            ["RETIRADA TÁTICA CONCLUÍDA (SEM DANO ESTRUTURAL)"] = "TACTICAL RETREAT COMPLETE (NO STRUCTURAL DAMAGE)",
            ["SALTO DE EMERGÊNCIA AUTOMÁTICO (20% HP DA NAVE-MÃE)"] = "AUTOMATIC EMERGENCY JUMP (20% MOTHERSHIP HP)",
            ["ATENÇÃO (PERMADEATH): Nave destruída é perdida para sempre. Naves sobreviventes mantêm exatamente o HP restante e ganham Veterania!"] = "WARNING (PERMADEATH): Destroyed ships are lost permanently. Surviving ships keep their exact remaining HP and gain Veterancy!",
            ["Esquadras sobreviventes mantiveram exatamente o HP com que escaparam."] = "Surviving squadrons retained the exact HP they escaped with.",
            ["Nave-Mãe sofreu dano estrutural — repare com Metais + Soberanos antes do próximo confronto."] = "Mothership suffered structural damage — repair with Metals + Sovereigns before the next battle.",
            ["REPARAR NAVE-MÃE"] = "REPAIR MOTHERSHIP",
            ["Órbita limpa! Desembarque para Conquista Planetária liberado."] = "Orbit cleared! Planetary Conquest landing unlocked.",
            ["  ·  ★ BOSS ORBITAL COM 3 PARTES DESTRUTÍVEIS!"] = "  ·  ★ ORBITAL BOSS WITH 3 DESTRUCTIBLE PARTS!",
            ["ESCUDO"] = "SHIELD",
            ["ESCUDO ✓"] = "SHIELD ✓",
            ["TORRETAS"] = "TURRETS",
            ["TORRETAS ✓"] = "TURRETS ✓",
            ["NÚCLEO"] = "CORE",
            ["NÚCLEO ✓"] = "CORE ✓",
            ["NÚCLEO (BLIND.)"] = "CORE (ARMORED)",
            ["★ NÚCLEO EXPOSTO"] = "★ CORE EXPOSED",
            ["CAÇA INTERCEPTADOR"] = "INTERCEPTOR FIGHTER",
            ["BOMBARDEIRO"] = "BOMBER",
            ["ARTILHARIA"] = "ARTILLERY",
            ["Triângulo Tático Orbital: Caça > Bombardeiro > Artilharia > Caça | Nave-Mãe Gota d'Água pronta"] = "Orbital Tactical Triangle: Fighter > Bomber > Artillery > Fighter | Droplet Mothership ready",
            ["Vantagem contra Bombardeiro · Rápido e ágil"] = "Strong vs Bomber · Fast and agile",
            ["Vantagem contra Artilharia · Blindagem pesada"] = "Strong vs Artillery · Heavy armor",
            ["Vantagem contra Caça · Longo alcance de plasma"] = "Strong vs Fighter · Long-range plasma",
            ["NA FROTA ✓"] = "IN FLEET ✓",

            // --- Anão Mercador & Ferreiro ---
            ["O ANÃO — MERCADOR & FERREIRO DA NAVE"] = "THE DWARF — SHIP MERCHANT & BLACKSMITH",
            ["1º · VENDA & COMPRA DE ITENS"] = "1ST · BUY & SELL ITEMS",
            ["2º · FERREIRO (FORJA & DESMONTAR)"] = "2ND · BLACKSMITH (FORGE & DISMANTLE)",
            ["LOJA DO ANÃO — COMPRA, VENDA & BUY BACK (+5%)"] = "DWARF SHOP — BUY, SELL & BUYBACK (+5%)",
            ["Loja Dupla (<< Seu Inventário | Loja & Buy Back +5% >>) · Saldo do Lucro em Soberanos"] = "Dual Shop (<< Your Inventory | Shop & Buyback +5% >>) · Profit Balance in Sovereigns",
            ["Itens vendidos nesta visita na Nave. Recompra custa +5% acima da venda e ZERA ao sair da Nave!"] = "Items sold on this ship visit. Buyback costs +5% over sale price and RESETS when leaving the Ship!",
            ["CONFIRMAR NEGÓCIO"] = "CONFIRM DEAL",
            ["← COMPRAR"] = "← BUY",
            ["VENDER →"] = "SELL →",
            ["RECOMPRAR"] = "BUYBACK",
            ["Selecione itens para vender ou comprar primeiro."] = "Select items to sell or buy first.",
            ["OFICINA DO FERREIRO — EVOLUÇÃO DE ARMAS (+0 → +11) & DESMONTAGEM"] = "BLACKSMITH WORKSHOP — WEAPON FORGING (+0 → +11) & DISMANTLING",
            ["Evolua armas (+0 → +11 · 6 Runas · Brilho da Lâmina a partir do +2!) ou desmonte em Metais & Minerais"] = "Upgrade weapons (+0 → +11 · 6 Runes · Blade Glow starting at +2!) or dismantle into Metals & Minerals",
            ["DESMONTAR EQUIPAMENTOS"] = "DISMANTLE GEAR",
            ["DESMONTAR EQUIPAMENTOS → METAIS & MINERAIS (Taxa crescente em Soberanos por Tier)"] = "DISMANTLE GEAR → METALS & MINERALS (Tier-scaled fee in Sovereigns)",
            ["Nenhum equipamento desmontável na bolsa."] = "No dismantlable equipment in your bag.",
            ["⚒ SEGREDO DO FERREIRO — EVOLUÇÃO VISUAL DA LÂMINA (+2 → +11)"] = "⚒ BLACKSMITH'S SECRET — VISUAL BLADE EVOLUTION (+2 → +11)",
            ["AÇO PURO"] = "PURE STEEL",
            ["Sem brilho na lâmina"] = "No blade glow",
            ["Brilho forte + faíscas + Runa 3"] = "Bright glow + sparks + Rune 3",
            ["Brilho máximo + Anel Rúnico + Partículas!"] = "Max glow + Runic Ring + Particles!",

            // --- Baú do Tesouro & Super Baú ---
            ["BAÚ DO TESOURO"] = "TREASURE CHEST",
            ["SUPER BAÚ DO TESOURO"] = "SUPER TREASURE CHEST",
            ["SUPER BAÚ DO TESOURO · DROP 3×"] = "SUPER TREASURE CHEST · 3× DROP",
            ["★ SUPER BAÚ DO TESOURO · DROP 3×"] = "★ SUPER TREASURE CHEST · 3× DROP",
            ["Relíquia de Chefe/General · 3× chance de Lendário, Épico, Raro e Normal + 2,5× Soberanos e Pó."] = "Boss/General Relic · 3× Legendary, Epic, Rare & Normal odds + 2.5× Sovereigns & Dust.",
            ["✓ COLETAR LOOT E CONTINUAR"] = "✓ COLLECT LOOT & CONTINUE",
            ["Item obtido do Baú do Tesouro."] = "Item obtained from Treasure Chest.",
            ["★ JACKPOT LENDÁRIO (0,1%)"] = "★ LEGENDARY JACKPOT (0.1%)",
            ["★ JACKPOT LENDÁRIO (0,3% · 3× SUPER)"] = "★ LEGENDARY JACKPOT (0.3% · 3× SUPER)",
            ["✦ TESOURO ÉPICO (1%)"] = "✦ EPIC TREASURE (1%)",
            ["✦ TESOURO ÉPICO (3% · 3× SUPER)"] = "✦ EPIC TREASURE (3% · 3× SUPER)",
            ["◆ TESOURO RARO (5%)"] = "◆ RARE TREASURE (5%)",
            ["◆ TESOURO RARO (15% · 3× SUPER)"] = "◆ RARE TREASURE (15% · 3× SUPER)",
            ["● TESOURO NORMAL (25%)"] = "● NORMAL TREASURE (25%)",
            ["● TESOURO NORMAL (75% · 3× SUPER)"] = "● NORMAL TREASURE (75% · 3× SUPER)",
            ["★ BAÚS DO TESOURO — PRÊMIO LENDÁRIO DA TELA (0,1% · ACIMA DA TIER DO MAPA!)"] = "★ TREASURE CHESTS — SCREEN LEGENDARY PRIZE (0.1% · ABOVE MAP TIER!)",
            ["Chances ao abrir Baú (Tecla E):  0,1% Prêmio Lendário  ·  1% Épico  ·  5% Raro  ·  25% Normal  ·  68,9% Loot Comum"] = "Chest Odds (Key E):  0.1% Legendary Prize  ·  1% Epic  ·  5% Rare  ·  25% Normal  ·  68.9% Common Loot",

            // --- Bestiário, Rádio, Atalhos, HUD & Painéis Galácticos ---
            ["CÓDICE BESTIÁRIO"] = "BESTIARY CODEX",
            ["Códice Bestiário [B]"] = "Bestiary Codex [B]",
            ["??? · Não descoberto"] = "??? · Undiscovered",
            ["não descoberto"] = "undiscovered",
            ["Nível ???"] = "Level ???",
            ["Planeta ???"] = "Planet ???",
            ["CRIATURAS DO PLANETA (DESCOBERTAS APÓS ABATER 1×)"] = "PLANET CREATURES (DISCOVERED AFTER 1 KILL)",
            ["POSSÍVEIS DROPS · CHANCE REAL"] = "POSSIBLE DROPS · TRUE CHANCE",
            ["POSSÍVEIS DROPS GERAIS DO PLANETA (SEPARADOS POR TIER)"] = "PLANET GENERAL DROPS (BY TIER)",
            ["Nenhuma informação revelada ainda. Derrote esta criatura pelo menos 1 vez em combate para desbloquear a imagem, as fraquezas elementais e a tabela completa de drops."] = "No intel revealed yet. Defeat this creature at least once in combat to unlock its portrait, elemental weaknesses and full drop table.",
            ["Selecione um planeta para visualizar monstros e drops."] = "Select a planet to inspect monsters and drops.",
            ["Selecione um planeta para inspecionar Monstros/Drops, Rotas Comerciais em Soberanos ou Contratos & Diplomacia!"] = "Select a planet to inspect Monsters/Drops, Trade Routes in Sovereigns or Contracts & Diplomacy!",
            ["♪  RÁDIO CÓSMICA  ·  ESCOLHA QUALQUER MÚSICA"] = "♪  COSMIC RADIO  ·  PICK ANY TRACK",
            ["♪ RÁDIO · AMBIENTE"] = "♪ RADIO · AMBIENT",
            ["♪ RÁDIO · MANUAL"] = "♪ RADIO · MANUAL",
            ["♪ RÁDIO · MANUAL · ALEATÓRIO"] = "♪ RADIO · MANUAL · SHUFFLE",
            ["♪ RÁDIO · PAUSADO"] = "♪ RADIO · PAUSED",
            ["Sem Música"] = "No Music",
            ["Selecione uma faixa"] = "Select a track",
            ["TODAS"] = "ALL",
            ["COMBATE"] = "COMBAT",
            ["CALMA"] = "CALM",
            ["CAVERNA"] = "CAVERN",
            ["NAVE"] = "SHIP",
            ["NATUREZA"] = "NATURE",
            ["ALEAT"] = "SHUF",
            ["LISTA"] = "LIST",
            ["ATALHOS"] = "SHORTCUTS",
            ["Clique num ícone de painel para abrir"] = "Click a panel icon to open",
            ["Passe o mouse num ícone para ver o que ele faz"] = "Hover an icon to see what it does",
            ["INVENTÁRIO"] = "INVENTORY",
            ["Inventário [I]"] = "Inventory [I]",
            ["Inventário & Itens"] = "Inventory & Items",
            ["EQUIP."] = "GEAR",
            ["EQUIPAMENTOS"] = "EQUIPMENT",
            ["ITENS"] = "ITEMS",
            ["MAGIAS"] = "SKILLS",
            ["NÍVEL"] = "LEVEL",
            ["Árvore de habilidades [K]"] = "Skill Tree [K]",
            ["Abre a árvore de habilidades e classes."] = "Opens the skill tree and classes.",
            ["Abre o inventário em grade 10×8."] = "Opens the 10×8 grid inventory.",
            ["Acessa a Nave-Mãe ou a Base Planetária."] = "Accesses the Mothership or Planetary Base.",
            ["Acompanha História Principal, Diárias e Conversas."] = "Tracks Main Story, Dailies and Crew Talks.",
            ["Ajusta regras e ritmo do combate 360°."] = "Adjusts 360° combat rules and pacing.",
            ["Bebe uma poção de fortalecimento ativa."] = "Drinks an active buff potion.",
            ["Poção de Vida"] = "Health Potion",
            ["Poção de Mana"] = "Mana Potion",
            ["Poção de Buff"] = "Buff Potion",
            ["Habilidades 1–8"] = "Skills 1–8",
            ["História / Missões"] = "Story / Quests",
            ["Missões & Crônicas"] = "Quests & Chronicles",
            ["MISSÃO"] = "QUEST",
            ["Hangar & Frota"] = "Hangar & Fleet",
            ["HANGAR & FROTA ORBITAL"] = "HANGAR & ORBITAL FLEET",
            ["Comércio & Diplomacia"] = "Trade & Diplomacy",
            ["Base Planetária"] = "Planetary Base",
            ["Upgrades da Base"] = "Base Upgrades",
            ["CONSTRUIR / EQUIPAR"] = "BUILD / EQUIP",
            ["MAPA ESTELAR — EXPLORAÇÃO, ROTAS COMERCIAIS & DIPLOMACIA (11 PLANETAS)"] = "STAR MAP — EXPLORATION, TRADE ROUTES & DIPLOMACY (11 PLANETS)",
            ["🗺 EXPLORAÇÃO & DROPS"] = "🗺 EXPLORATION & DROPS",
            ["⚖ ROTAS & MERCADO (11 PLANETAS)"] = "⚖ ROUTES & MARKET (11 PLANETS)",
            ["📜 CONTRATOS INTERPLANETÁRIOS & DIPLOMACIA DAS 5 FACÇÕES"] = "📜 INTERPLANETARY CONTRACTS & 5-FACTION DIPLOMACY",
            ["MELHORES ROTAS INTERPLANETÁRIAS DESTE PLANETA (LUCRO EM SOBERANOS)"] = "BEST INTERPLANETARY ROUTES FROM THIS PLANET (PROFIT IN SOVEREIGNS)",
            ["DIPLOMACIA GALÁCTICA & PACTOS COMERCIAIS (5 FACÇÕES)"] = "GALACTIC DIPLOMACY & TRADE PACTS (5 FACTIONS)",
            ["VIAJAR PARA O PLANETA ▸"] = "TRAVEL TO PLANET ▸",
            ["Nenhuma rota direta de excedente → alta demanda encontrada para este planeta."] = "No direct surplus → high-demand route found for this planet.",
            ["Quadro de contratos já está completo (5 ativos)."] = "Contract board is already full (5 active).",
            ["Soberanos"] = "Sovereigns",
            ["Soberano"] = "Sovereign",
            ["Pó de Cristal"] = "Crystal Dust",
            ["Orgânicos"] = "Organics",
            ["Metais"] = "Metals",
            ["Minerais"] = "Minerals",
            ["VIDA"] = "HP",
            ["MANA"] = "MP",
            ["CRÍTICO"] = "CRITICAL",
            ["Chefe"] = "Boss",
            ["Herói"] = "Hero",
            ["Herói Nv.1"] = "Hero Lv.1",
            ["KAEL (CAPITÃO)"] = "KAEL (CAPTAIN)",
            ["Grupo (1/5)"] = "Party (1/5)",
            ["DANO DO GRUPO · 0 DPS"] = "PARTY DAMAGE · 0 DPS",
            ["MINIMAPA"] = "MINIMAP",
            ["Órbita Segura"] = "Safe Orbit",
            ["ÓRBITA PLANETÁRIA"] = "PLANETARY ORBIT",
            ["Superfície"] = "Surface",
            ["≡ PAINÉIS"] = "≡ PANELS",
            ["≡ PAINÉIS [DEV]"] = "≡ PANELS [DEV]",
            ["» SAQUE"] = "» LOOT",
            ["SAQUE"] = "LOOT",
            ["PONTOS RESTANTES"] = "POINTS LEFT",
            ["PONTO\nRESTANTE"] = "POINT\nLEFT",
            ["PONTOS\nRESTANTES"] = "POINTS\nLEFT",
            ["SUBIR DE NÍVEL"] = "LEVEL UP",
            ["Distribua seus pontos ganhos para aprimorar as capacidades vitais do seu herói."] = "Spend your earned points to enhance your hero's core combat abilities.",
            ["✦  STATUS DE COMBATE"] = "✦  COMBAT STATS",
            ["ATUAL  →  PRÓXIMO"] = "CURRENT  →  NEXT",
            ["ATRIBUTOS ATIVOS"] = "ACTIVE STATS",
            ["✦  RESISTÊNCIAS ELEMENTAIS"] = "✦  ELEMENTAL RESISTANCES",
            ["MITIGAÇÃO"] = "MITIGATION",
            ["⚡ PODER DE COMBATE"] = "⚡ COMBAT POWER",
            ["HP Máximo"] = "Max HP",
            ["MP Máximo"] = "Max MP",
            ["Dano Físico"] = "Physical Damage",
            ["Dano Mágico"] = "Magic Damage",
            ["Defesa Física"] = "Physical Defense",
            ["Chance de Crítico"] = "Critical Chance",
            ["Peso Máximo"] = "Max Weight",
            ["ATRIBUTOS"] = "ATTRIBUTES",
            ["↺ REFAZER"] = "↺ UNDO DRAFT",
            ["✓ SALVO"] = "✓ SAVED",
            ["Distribua pontos com [+1] acima e clique em SALVAR para confirmar."] = "Spend points with [+1] above and click SAVE to confirm.",
            ["🔒 Pontos já salvos são permanentes — só a Poção do Esquecimento redistribui."] = "🔒 Saved points are permanent — only a Potion of Oblivion can respec.",
            ["Poção do Esquecimento"] = "Potion of Oblivion",
            ["Reinicia todos os atributos salvos de um herói para o valor base (10), devolvendo 100% dos pontos investidos para redistribuir."] = "Resets all saved attributes of a hero back to base (10), refunding 100% of invested points to redistribute.",
            ["FORÇA"] = "STRENGTH",
            ["INTELIGÊNCIA"] = "INTELLIGENCE",
            ["DESTREZA"] = "DEXTERITY",
            ["VITALIDADE"] = "VITALITY",
            ["VIGOR"] = "STAMINA",
            ["CD: 0s (Básica — livre)"] = "CD: 0s (Basic — free)",
            ["Somente habilidades conectadas à sua classe ativa aparecem nesta barra."] = "Only skills bound to your active class appear on this bar.",
            ["Usa as habilidades dos slots 1 a 8 da barra da classe. No mundo, o botão direito do mouse também usa a habilidade 2."] = "Uses class bar skills in slots 1–8. In the world, right-click also triggers Skill 2.",
            ["Troca para o set de geração de TP."] = "Switches to the TP generation gearset.",
            ["Troca para o set de mitigação (-50% dano recebido)."] = "Switches to the damage mitigation gearset (-50% damage taken).",
            ["O Éter Partido pulsa além da órbita. Preparem os Trusts — vamos avançar!"] = "The Shattered Aether pulses beyond orbit. Ready the Trusts — move out!",
            ["01. Terra Nova (Base)"] = "01. Terra Nova (Base)",
            ["02. Khar-Dûn (Cap. I)"] = "02. Khar-Dûn (Ch. I)",
            ["04. Ferrum-IX (Cap. III)"] = "04. Ferrum-IX (Ch. III)",
            ["05. Aetherion / Nó-Zero"] = "05. Aetherion / Node-Zero",
            ["06. Pyros IV (Vulcânico)"] = "06. Pyros IV (Volcanic)",
            ["08. Selva de Vyr (Cap. VI)"] = "08. Jungle of Vyr (Ch. VI)",
            ["09. Fenda dos Destroços"] = "09. Debris Rift",
            ["10. Santuário do Eclipse"] = "10. Eclipse Sanctuary",
            ["11. Coração de ANU"] = "11. Heart of ANU",
            ["CORAÇÃO ANU"] = "ANU CORE",
            ["CONQUISTAR (DEV)"] = "CONQUER (DEV)",
            ["[DEV] Combate Tático"] = "[DEV] Tactical Combat",
            ["34 Heróis"] = "34 Heroes",
            ["Modo Prévia"] = "Preview Mode",
            ["Só consulta"] = "View only",
            ["Simulado"] = "Simulated",
            ["CINEMATOGRÁFICO"] = "CINEMATIC",
            ["TROCAR"] = "SWAP",
            ["Espaço"] = "Space",
            ["Cristal"] = "Crystal",
            ["TUTORIAL"] = "TUTORIAL",
        };

        // =====================================================================
        // 2. REGRAS PARAMETRIZADAS (REGEX PARA STRINGS DINÂMICAS)
        // =====================================================================
        private static readonly RegexRule[] Templates =
        {
            // Login & Conta
            new RegexRule(@"^CONTA:\s*(.+?)\s*·\s*SAVE ISOLADO$", "ACCOUNT: $1  ·  ISOLATED SAVE"),
            new RegexRule(@"^✦ Conta '(.+?)' conectada ao BD exclusivo!$", "✦ Account '$1' connected to dedicated database!"),
            new RegexRule(@"^✦ Jornada retomada:\s*(.+)$", "✦ Journey resumed: $1"),

            // Relógio, Dia & Minimapa
            new RegexRule(@"(\d{2}:\d{2}:\d{2})\s*·\s*Dia\s+(\d+)", "$1  ·  Day $2"),
            new RegexRule(@"Dia\s+(\d+)\s*\(([^)]+)\)", "Day $1 ($2)"),
            new RegexRule(@"\bDia\s+(\d+)\b", "Day $1"),
            new RegexRule(@"\bDia Planetário\b", "Planetary Day"),
            new RegexRule(@"\bNoite Planetária\b", "Planetary Night"),
            new RegexRule(@"\bAmanhecer\b", "Dawn"),
            new RegexRule(@"\bEntardecer\b", "Dusk"),

            // Grupo, HP, Mana, Nível & DPS
            new RegexRule(@"^Grupo\s*\((\d+)/(\d+)\)$", "Party ($1/$2)"),
            new RegexRule(@"^Vida:\s*(.+)$", "HP: $1"),
            new RegexRule(@"^Mana:\s*(.+)$", "MP: $1"),
            new RegexRule(@"^DANO DO GRUPO\s*·\s*(.+)$", "PARTY DAMAGE · $1"),
            new RegexRule(@"^Herói\s+Nv\.(\d+)$", "Hero Lv.$1"),
            new RegexRule(@"\bNv\.(\d+)\b", "Lv.$1"),
            new RegexRule(@"\bNível\s+(\d+)\b", "Level $1"),
            new RegexRule(@"\bAbatidos:\s*(\d+)×", "Slain: $1×"),

            // Loading dinâmico
            new RegexRule(@"^Entrando em\s+(.+)\.\.\.$", "Entering $1..."),

            // Tutorial dinâmico
            new RegexRule(@"^Aperte\s+(.+?)\s+ou\s+(.+?)\s+para girar a visão\. A roda do mouse aproxima ou afasta\.$", "Press $1 or $2 to rotate the camera. Mouse wheel zooms in or out."),
            new RegexRule(@"^No PlayStation:\s*(.+?)\s+e\s+(.+?)\. O analógico direito também gira e dá zoom\.$", "On PlayStation: $1 and $2. The right stick also rotates and zooms."),
            new RegexRule(@"^Clique em um inimigo ou aperte\s+(.+?)\s+para atacar\.$", "Click an enemy or press $1 to attack."),
            new RegexRule(@"^Use as teclas\s+(.+?)\s+a\s+(.+?)\s+para soltar habilidades\. O\s+(.+?)\s+do mouse também usa a habilidade\s+(.+?)\.$", "Use keys $1 to $2 to cast skills. Mouse $3 also casts skill $4."),
            new RegexRule(@"^Aperte\s+(.+?)\s+para beber uma Poção de Vida\.$", "Press $1 to drink a Health Potion."),
            new RegexRule(@"^No PlayStation:\s*(.+?)\s+ou para baixo no direcional\.$", "On PlayStation: $1 or D-Pad Down."),
            new RegexRule(@"^Chegue perto de um baú e aperte\s+(.+?)\s+ou\s+(.+?)\s+para abrir\.$", "Approach a chest and press $1 or $2 to open it."),
            new RegexRule(@"^Aperte\s+(.+?)\s+para abrir o inventário, ou\s+(.+?)\s+para ver a ficha do herói\.$", "Press $1 to open inventory, or $2 to view your character sheet."),
            new RegexRule(@"^Aperte\s+(.+?)\s+para abrir os 4 slots de save\.$", "Press $1 to open the 4 save slots."),
            new RegexRule(@"^Passo\s+(\d+)\s+de\s+(\d+)$", "Step $1 of $2"),

            // Nave-Mãe & Conquista Planetária
            new RegexRule(@"^\[(.+?)\]:\s*Andar\s*\|\s*\[1\]\s*Comando\s*\[2\]\s*Máquinas\s*\[3\]\s*Quartos$", "[$1]: Move  |  [1] Bridge  [2] Engine Room  [3] Quarters"),
            new RegexRule(@"^Órbita Atual:\s*(.+?)\s*·\s*Soberanos:\s*(.+)$", "Current Orbit: $1   ·   Sovereigns: $2"),
            new RegexRule(@"^IMPÉRIO COLONIAL:\s*(\d+)/(\d+)\s*Planetas Conquistados$", "COLONIAL EMPIRE: $1/$2 Planets Conquered"),
            new RegexRule(@"^\[★ 1ª BASE · GUARDIÕES (\d+)/(\d+)\]$", "[★ 1ST BASE · GUARDIANS $1/$2]"),
            new RegexRule(@"^\[1ª BASE · COLÔNIA NV\.(\d+)\]$", "[1ST BASE · COLONY LV.$1]"),
            new RegexRule(@"^\[CONQUISTA:\s*(\d+)/(\d+)\s*GUARDIÕES\]$", "[CONQUEST: $1/$2 GUARDIANS]"),
            new RegexRule(@"^\[CONQUISTADO · NV\.(\d+)\]$", "[CONQUERED · LV.$1]"),
            new RegexRule(@"^2\. GUARDIÕES (\d+)/(\d+)$", "2. GUARDIANS $1/$2"),
            new RegexRule(@"^ENFRENTAR GUARDIÃO \((\d+)/(\d+)\)$", "FIGHT GUARDIAN ($1/$2)"),
            new RegexRule(@"^Derrote (\d+) Guardião\(ões\) do Território para liberar o Sinalizador de Pouso\.$", "Defeat $1 Territory Guardian(s) to unlock the Landing Beacon."),
            new RegexRule(@"^COLÔNIA #(\d+) · ATIVA$", "COLONY #$1 · ACTIVE"),
            new RegexRule(@"^COLÔNIA #(\d+) FUNDADA$", "COLONY #$1 FOUNDED"),
            new RegexRule(@"^(.+?) CONQUISTADO COM SUCESSO!$", "$1 SUCCESSFULLY CONQUERED!"),
            new RegexRule(@"^IR P/ BASE \(\+(.+?)\)$", "GO TO BASE (+$1)"),
            new RegexRule(@"^Tributos prontos:\s*\+(.+?) Soberanos,\s*(.+)$", "Tributes ready: +$1 Sovereigns, $2"),
            new RegexRule(@"^\s*·\s*Tributos prontos:\s*\+(.+?) Soberanos\s*(.+)$", "  ·  Tributes ready: +$1 Sovereigns $2"),
            new RegexRule(@"^Produção por ciclo:\s*\+(.+?) Soberanos\s*·\s*(.+)$", "Output per cycle: +$1 Sovereigns · $2"),
            new RegexRule(@"^(.+?): HP e MP de todo o esquadrão restaurados em 100%!$", "$1: Full squad HP and MP restored to 100%!"),
            new RegexRule(@"^(.+?): conversa da tripulação \(sem cura\)\.$", "$1: crew conversation (no healing)."),

            // Mapa Espacial 3D
            new RegexRule(@"^FORÇA G:\s*(.+)$", "G-FORCE: $1"),
            new RegexRule(@"^GRAVIDADE:\s*(.+)$", "GRAVITY: $1"),
            new RegexRule(@"^V\. ORBITAL:\s*(.+?)\s*\|\s*ESCAPE:\s*(.+)$", "ORBITAL V: $1  |  ESCAPE: $2"),
            new RegexRule(@"^ÓRBITA DE\s+(.+)$", "ORBIT OF $1"),
            new RegexRule(@"^LIMITE ATMOSFÉRICO DE\s+(.+?)\s*—\s*REPULSOR ATIVO$", "$1 ATMOSPHERIC BOUNDARY — REPULSOR ACTIVE"),
            new RegexRule(@"^Colônia Nv\.(\d+) ativa\s*·\s*Distância:\s*(.+)$", "Colony Lv.$1 active · Distance: $2"),
            new RegexRule(@"^Planeta pronto para operação de conquista\s*·\s*Distância:\s*(.+)$", "Planet ready for conquest · Distance: $1"),

            // Combate Cósmico Tático AAA + Eventos
            new RegexRule(@"^PONTE DO MARECHAL\s*·\s*ÓRBITA DE\s+(.+)$", "MARSHAL'S BRIDGE · ORBIT OF $1"),
            new RegexRule(@"^VITÓRIA CÓSMICA EM\s+(.+)!$", "COSMIC VICTORY AT $1!"),
            new RegexRule(@"^ENERGIA QUÂNTICA:\s*(.+?)\s*\(Triângulo Abates:\s*(\d+)\)$", "QUANTUM ENERGY: $1  (Triangle Kills: $2)"),
            new RegexRule(@"^NAVE-MÃE\s+HP\s+(.+?)\s*·\s*ESCUDO\s+(.+)$", "MOTHERSHIP  HP $1  ·  SHIELD $2"),
            new RegexRule(@"^RADAR INIMIGO:\s*Formação\s+(.+?)\s*·\s*(.*)$", "ENEMY RADAR: $1 Formation  ·  $2"),
            new RegexRule(@"^Caças:\s*(\d+)\s*\|\s*Bombardeiros:\s*(\d+)\s*\|\s*Artilharia:\s*(\d+)$", "Fighters: $1 | Bombers: $2 | Artillery: $3"),
            new RegexRule(@"^CANCELAR RETIRADA \((.+?)\)$", "CANCEL RETREAT ($1)"),
            new RegexRule(@"^REPARAR NAVE-MÃE \(-(\d+)% CASCO · (.+?)M / (.+?) SOB\.\)$", "REPAIR MOTHERSHIP (-$1% HULL · $2M / $3 SOV.)"),
            new RegexRule(@"^ESCUDO\s+(\d+)$", "SHIELD $1"),
            new RegexRule(@"^TORRETAS\s+(\d+)$", "TURRETS $1"),
            new RegexRule(@"^NÚCLEO\s+(\d+)$", "CORE $1"),
            new RegexRule(@"^⚠ SIFÃO\s*(.*)$", "⚠ SIPHON $1"),

            // Ferreiro, Loja & Bestiário
            new RegexRule(@"^⚒ FORJAR EVOLUÇÃO \(\+(\d+)\)$", "⚒ FORGE UPGRADE (+$1)"),
            new RegexRule(@"^Custo Forja \+(\d+):\s*(.+?) Soberanos · (.+?) Metais · (.+?) Minerais$", "Forge +$1 Cost: $2 Sovereigns · $3 Metals · $4 Minerals"),
            new RegexRule(@"^ARMAS SECUNDÁRIAS \(MESMA TIER T(\d+) · \+(.+?) XP CADA\)$", "FODDER WEAPONS (SAME TIER T$1 · +$2 XP EACH)"),
            new RegexRule(@"^Sacrificar 1× concede \+(.+?) XP para (.+)$", "Sacrificing 1× grants +$1 XP to $2"),
            new RegexRule(@"^Nenhuma arma T(\d+) sobrando na bolsa para sacrificar\..*$", "No spare T$1 weapon in bag to sacrifice. Defeat monsters or open chests for same-tier weapons!"),
            new RegexRule(@"^Taxa:\s*(.+?) Soberanos\s*→\s*Recebe \+(.+?) Metais e \+(.+?) Minerais$", "Fee: $1 Sovereigns  →  Yields +$2 Metals and +$3 Minerals"),
            new RegexRule(@"^Venda \(25%\):\s*\+(.+?) Soberanos/un$", "Sell (25%): +$1 Sovereigns/ea"),
            new RegexRule(@"^Compra:\s*(.+?) Soberanos/un$", "Buy: $1 Sovereigns/ea"),
            new RegexRule(@"^Recompra \(\+5%\):\s*(.+?) Soberanos/un \(vendeu por (.+?)\)$", "Buyback (+5%): $1 Sovereigns/ea (sold for $2)"),
            new RegexRule(@"^VENDER 1 \(\+(.+?) Soberanos\)$", "SELL 1 (+$1 Sovereigns)"),
            new RegexRule(@"^COMPRAR \((.+?) Sob\.\)$", "BUY ($1 Sov.)"),
            new RegexRule(@"^Negócio concluído! Vendeu (\d+)x · Comprou (\d+)x\.$", "Deal complete! Sold $1× · Bought $2×."),
            new RegexRule(@"^<< NOSSO INVENTÁRIO\s*\|\s*(.+?) Soberanos\s*\|\s*Peso:\s*(.+)$", "<< YOUR INVENTORY  |  $1 Sovereigns  |  Weight: $2"),
            new RegexRule(@"^Soberanos:\s*(.+)$", "Sovereigns: $1"),
            new RegexRule(@"^Livro Bestiário de ANU\s*·\s*Descobertos:\s*(.+)$", "ANU Bestiary Codex  ·  Discovered: $1"),
            new RegexRule(@"^★ (.+?) \(CHEFE\)$", "★ $1 (BOSS)"),
            new RegexRule(@"^Bioma:\s*(.+?)\s*·\s*Perigo\s*(\d+)\s*·\s*Nível mín\.:\s*(\d+)\s*·\s*Recursos:\s*(.+)$", "Biome: $1  ·  Danger $2  ·  Min Lv.: $3  ·  Resources: $4"),
            new RegexRule(@"^CONTRATOS ATIVOS \((\d+)\) · CONCLUÍDOS:\s*(\d+)$", "ACTIVE CONTRACTS ($1) · COMPLETED: $2"),
            new RegexRule(@"^Rota orbital traçada para (.+?) \(Lv\. (\d+)–(\d+)\)!$", "Orbital route plotted to $1 (Lv. $2–$3)!"),
            new RegexRule(@"^MERCADO LOCAL ATUAL:\s*(.+?)\s*—\s*VENDER CARGAS DA BOLSA$", "LOCAL MARKET: $1 — SELL CARGO FROM BAG"),
            new RegexRule(@"^\+(.+?) Soberanos$", "+$1 Sovereigns"),
            new RegexRule(@"^\+(.+?) Pó de Cristal$", "+$1 Crystal Dust"),
            new RegexRule(@"^\+(.+?) Orgânicos$", "+$1 Organics"),
            new RegexRule(@"^(.+?) Soberanos$", "$1 Sovereigns"),
            new RegexRule(@"^(.+?) desbloqueia no Nível (\d+)\.$", "$1 unlocks at Level $2."),
            new RegexRule(@"^\[EVENTO\]\s*(.+)$", "[EVENT] $1"),
            new RegexRule(@"^✓ SALVAR PONTOS \((\d+)\)$", "✓ SAVE POINTS ($1)"),
            new RegexRule(@"^🧪 POÇÃO DO ESQUECIMENTO \(x(\d+)\)$", "🧪 POTION OF OBLIVION (x$1)"),
            new RegexRule(@"^✦ (\d+) ponto\(s\) em rascunho — ajuste com \[-1\] / \[\+1\] e clique em SALVAR \(permanente!\)\.$", "✦ $1 draft point(s) — adjust with [-1] / [+1] and click SAVE (permanent!)."),
            new RegexRule(@"^✓ Pontos já salvos são permanentes! Use uma Poção do Esquecimento para redistribuir\.$", "Saved attribute points are permanent! Use a Potion of Oblivion to respec."),
            new RegexRule(@"^✦ Checkpoint ativado e salvo no Slot (\d+)! \(\[F\] ou clique p/ 4 Slots\)$", "✦ Checkpoint activated & auto-saved to Slot $1! ([F] or click for 4 Slots)"),
            new RegexRule(@"^Abrir ficha do herói\s*\[(.+?)\]$", "Open character sheet  [$1]"),
            new RegexRule(@"^Controle conectado:\s*(.+?)\s*\(troca automática de glifos ativa!\)$", "Controller connected: $1 (automatic glyph switching active!)"),
            new RegexRule(@"^Voz indisponível \((.+?)\)$", "Voice unavailable ($1)"),
        };

        // =====================================================================
        // 3. GLOSSÁRIO DE FRASES & TERMOS (LONGEST-FIRST FALLBACK)
        // =====================================================================
        private static readonly (string Pt, string En)[] PhraseGlossary =
        {
            // Expressões compostas de gameplay / UI / combate
            ("Sifão Quântico", "Quantum Siphon"),
            ("Nuvem de Espelho de Fase", "Phase Mirror Cloud"),
            ("Poço Gravitacional Errático", "Erratic Gravity Well"),
            ("Apagão Iônico de Telemetria", "Ionic Telemetry Blackout"),
            ("Erupção Solar", "Solar Flare"),
            ("Névoa Cristalina", "Crystal Mist"),
            ("Canhão Solar de ANU", "ANU Solar Cannon"),
            ("Domo de Escudo Quântico", "Quantum Shield Dome"),
            ("Pulso PEM", "EMP Pulse"),
            ("Sobrecarga dos Motores", "Engine Overdrive"),
            ("Visão do Marechal", "Marshal Vision"),
            ("Ponte do Marechal", "Marshal's Bridge"),
            ("Nave-Mãe", "Mothership"),
            ("Base Planetária", "Planetary Base"),
            ("Base Terra Nova", "Terra Nova Base"),
            ("Mapa Estelar", "Star Map"),
            ("Mapa Espacial", "Space Map"),
            ("Espaço 3D", "3D Space"),
            ("Combate Cósmico", "Cosmic Combat"),
            ("Combate Tático", "Tactical Combat"),
            ("Cidade do Koor", "Koor City"),
            ("O Anão Ferreiro", "The Dwarf Blacksmith"),
            ("O Anão", "The Dwarf"),
            ("Entrada da Caverna", "Cave Entrance"),
            ("Cratera da Nave", "Crash Crater"),
            ("Ponte de Cristal", "Crystal Bridge"),
            ("Cristal Flutuante", "Floating Crystal"),
            ("Portal Oculto", "Hidden Portal"),
            ("Colosso Subterrâneo", "Subterranean Colossus"),
            ("Super Baú do Tesouro", "Super Treasure Chest"),
            ("Baú do Tesouro", "Treasure Chest"),
            ("Pó de Cristal", "Crystal Dust"),
            ("Cristais do Destino", "Crystals of Destiny"),
            ("Cristal da Matéria", "Matter Crystal"),
            ("Cristal de Vida", "Life Crystal"),
            ("Cristal de Mana", "Mana Crystal"),
            ("Espada do Destino", "Sword of Destiny"),
            ("Anel Dimensional", "Dimensional Ring"),
            ("Herdeiro de ANU", "Heir of ANU"),
            ("Portador de ANU", "Bearer of ANU"),
            ("Portadora de ANU", "Bearer of ANU"),
            ("Príncipe de ANU", "Prince of ANU"),
            ("Princesa de ANU", "Princess of ANU"),
            ("Crônicas de ANU", "Chronicles of ANU"),
            ("Eclipse Cósmico", "Cosmic Eclipse"),
            ("Santuário do Eclipse", "Eclipse Sanctuary"),
            ("Fenda dos Destroços", "Debris Rift"),
            ("Selva de Vyr", "Jungle of Vyr"),
            ("Coração de ANU", "Heart of ANU"),
            ("Sala de Máquinas", "Engine Room"),
            ("Ponte de Comando", "Command Bridge"),
            ("Quarto do Capitão", "Captain's Quarters"),
            ("Cabines da Tripulação", "Crew Cabins"),
            ("Cozinha & Quartos", "Galley & Quarters"),
            ("Conversas da Tripulação", "Crew Talks"),
            ("História Principal", "Main Story"),
            ("Missões Diárias", "Daily Missions"),
            ("Missões Secundárias", "Side Quests"),
            ("Ponto de Controle", "Checkpoint"),
            ("Disco de Checkpoint", "Checkpoint Disc"),
            ("Mochila Médica", "Medical Backpack"),
            ("Árvore de Habilidades", "Skill Tree"),
            ("Ficha do Herói", "Character Sheet"),
            ("Pontos de Atributo", "Attribute Points"),
            ("Resistências Elementais", "Elemental Resistances"),
            ("Bônus de Conjunto", "Set Bonus"),
            ("Recompensa", "Reward"),
            ("Recompensas", "Rewards"),
            ("Requerido", "Required"),
            ("Disponível", "Available"),
            ("Disponíveis", "Available"),
            ("Bloqueado", "Locked"),
            ("Bloqueada", "Locked"),
            ("Desbloqueado", "Unlocked"),
            ("Desbloqueada", "Unlocked"),
            ("Concluído", "Completed"),
            ("Concluída", "Completed"),
            ("Conquistado", "Conquered"),
            ("Conquistada", "Conquered"),
            ("Destruído", "Destroyed"),
            ("Destruída", "Destroyed"),
            ("Sobreviventes", "Survivors"),
            ("Soberanos", "Sovereigns"),
            ("Soberano", "Sovereign"),
            ("Energia Quântica", "Quantum Energy"),
            ("Câmera Lenta", "Slow-Mo"),
            ("Retirada Tática", "Tactical Retreat"),
            ("Salto de Emergência", "Emergency Jump"),
            ("Gerador de Escudo", "Shield Generator"),
            ("Núcleo Quântico", "Quantum Core"),
            ("Vanguarda", "Vanguard"),
            ("Retaguarda", "Rearguard"),
            ("Bombardeiros", "Bombers"),
            ("Bombardeiro", "Bomber"),
            ("Artilharia", "Artillery"),
            ("Caças", "Fighters"),
            ("Caça", "Fighter"),
            ("Formação", "Formation"),
            ("Postura", "Stance"),
            ("Veterania", "Veterancy"),
            ("Órbita Hostil", "Hostile Orbit"),
            ("Órbita", "Orbit"),
            ("Planetas", "Planets"),
            ("Planeta", "Planet"),
            ("Colônias", "Colonies"),
            ("Colônia", "Colony"),
            ("Guardiões", "Guardians"),
            ("Guardião", "Guardian"),
            ("Ferreiro", "Blacksmith"),
            ("Mercador", "Merchant"),
            ("Inventário", "Inventory"),
            ("Equipamentos", "Equipment"),
            ("Equipamento", "Equipment"),
            ("Equipado", "Equipped"),
            ("Equipar", "Equip"),
            ("Desequipar", "Unequip"),
            ("Desmontar", "Dismantle"),
            ("Aprimorar", "Upgrade"),
            ("Evoluir", "Upgrade"),
            ("Forjar", "Forge"),
            ("Comprar", "Buy"),
            ("Vender", "Sell"),
            ("Recomprar", "Buyback"),
            ("Coletar", "Collect"),
            ("Abrir", "Open"),
            ("Fechar", "Close"),
            ("Voltar", "Back"),
            ("Avançar", "Advance"),
            ("Proteger", "Protect"),
            ("Interceptar", "Intercept"),
            ("Confirmar", "Confirm"),
            ("Cancelar", "Cancel"),
            ("Continuar", "Continue"),
            ("Iniciar", "Start"),
            ("Pular", "Skip"),
            ("Salvar", "Save"),
            ("Carregar", "Load"),
            ("Descansar", "Rest"),
            ("Conversar com", "Talk to"),
            ("Falar com", "Talk to"),
            ("Inspecionar", "Inspect"),
            ("Entrar em", "Enter"),
            ("Entrar na", "Enter"),
            ("Entrar no", "Enter"),
            ("Atravesse", "Cross"),
            ("Atravessar", "Cross"),
            ("Derrote", "Defeat"),
            ("Explore", "Explore"),
            ("Capítulo", "Chapter"),
            ("Cenário", "Stage"),
            ("Fase", "Stage"),
            ("Missões", "Quests"),
            ("Missão", "Quest"),
            ("Habilidades", "Skills"),
            ("Habilidade", "Skill"),
            ("Atributos", "Attributes"),
            ("Atributo", "Attribute"),
            ("Armas", "Weapons"),
            ("Arma", "Weapon"),
            ("Armaduras", "Armor"),
            ("Armadura", "Armor"),
            ("Escudo", "Shield"),
            ("Torretas", "Turrets"),
            ("Núcleo", "Core"),
            ("Poções", "Potions"),
            ("Poção", "Potion"),
            ("Itens", "Items"),
            ("Metais", "Metals"),
            ("Minerais", "Minerals"),
            ("Orgânicos", "Organics"),
            ("Lendário", "Legendary"),
            ("Lendária", "Legendary"),
            ("Épico", "Epic"),
            ("Épica", "Epic"),
            ("Raro", "Rare"),
            ("Rara", "Rare"),
            ("Comum", "Common"),
            ("Inimigos", "Enemies"),
            ("Inimigo", "Enemy"),
            ("Aliados", "Allies"),
            ("Aliado", "Ally"),
            ("Monstros", "Monsters"),
            ("Monstro", "Monster"),
            ("Chefe", "Boss"),
            ("Força", "Strength"),
            ("Inteligência", "Intelligence"),
            ("Destreza", "Dexterity"),
            ("Vitalidade", "Vitality"),
            ("Vigor", "Stamina"),
            ("Ataque", "Attack"),
            ("Defesa", "Defense"),
            ("Velocidade", "Speed"),
            ("Crítico", "Critical"),
            ("Dano", "Damage"),
            ("Cura", "Heal"),
            ("Vida", "HP"),
            ("Peso", "Weight"),
            ("Preço", "Price"),
            ("Custo", "Cost"),
            ("Recarga", "Cooldown"),
            ("Distância", "Distance"),
            ("Gravidade", "Gravity"),
            ("Fogo", "Fire"),
            ("Gelo", "Ice"),
            ("Veneno", "Poison"),
            ("Raio", "Lightning"),
            ("Cósmico", "Cosmic"),
            ("Sombra", "Shadow"),
            ("Luz", "Light"),
            ("Frota", "Fleet"),
            ("Esquadra", "Squadron"),
            ("Esquadras", "Squadrons"),
            ("Contratos", "Contracts"),
            ("Contrato", "Contract"),
            ("Diplomacia", "Diplomacy"),
            ("Comércio", "Trade"),
            ("Configurações", "Settings"),
            ("Atalhos", "Shortcuts"),
            ("Bestiário", "Bestiary"),
            ("Minimapa", "Minimap"),
            ("Rádio", "Radio"),
            ("Pausado", "Paused"),
            ("Baú", "Chest"),
            ("Nível", "Level"),
            ("Grupo", "Party"),
            ("Herói", "Hero"),
            ("Vitória", "Victory"),
            ("Derrota", "Defeat"),
            ("Atenção", "Warning"),
            ("Alerta", "Alert"),
            ("Sucesso", "Success"),
            ("Erro", "Error"),
            ("Sim", "Yes"),
            ("Não", "No"),
        };

        /// <summary>
        /// Traduz uma string PT-BR para Inglês usando: (1) Dicionário Exato, (2) Regras Regex, (3) Glossário de Frases/Termos.
        /// Preserva quebras de linha, tags rich-text (&lt;color=...&gt;), números, ícones e nomes próprios.
        /// </summary>
        public static string Translate(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text ?? string.Empty;

            if (Cache.TryGetValue(text, out string cached))
                return cached;

            string result = TranslateUncached(text);

            if (Cache.Count >= MaxCacheEntries)
                Cache.Clear();
            Cache[text] = result;
            return result;
        }

        private static string TranslateUncached(string text)
        {
            // 1. Match exato completo (inclusive multi-linha!)
            if (Exact.TryGetValue(text, out string exactHit))
                return exactHit;

            string trimmed = text.Trim();
            if (trimmed.Length != text.Length && Exact.TryGetValue(trimmed, out string trimmedHit))
            {
                int lead = text.IndexOf(trimmed, StringComparison.Ordinal);
                string prefix = lead > 0 ? text.Substring(0, lead) : string.Empty;
                string suffix = lead + trimmed.Length < text.Length ? text.Substring(lead + trimmed.Length) : string.Empty;
                return prefix + trimmedHit + suffix;
            }

            // 2. Se for multi-linha, traduz linha por linha (reaproveitando Exact + Templates em cada linha!)
            if (text.IndexOf('\n') >= 0)
            {
                string[] lines = text.Split('\n');
                bool anyChanged = false;
                for (int i = 0; i < lines.Length; i++)
                {
                    string origLine = lines[i];
                    string translatedLine = TranslateSingleLine(origLine);
                    if (!string.Equals(origLine, translatedLine, StringComparison.Ordinal))
                    {
                        lines[i] = translatedLine;
                        anyChanged = true;
                    }
                }
                return anyChanged ? string.Join("\n", lines) : text;
            }

            return TranslateSingleLine(text);
        }

        private static string TranslateSingleLine(string line)
        {
            if (string.IsNullOrWhiteSpace(line))
                return line;

            if (Exact.TryGetValue(line, out string exactLine))
                return exactLine;

            string trimmed = line.Trim();
            if (trimmed.Length != line.Length && Exact.TryGetValue(trimmed, out string exactTrim))
                return line.Replace(trimmed, exactTrim);

            // Se a linha já parece 100% numérica/código/chave curta sem letras PT, pula rápido
            if (!LooksPotentiallyPortuguese(line))
                return line;

            // Protege tags rich-text (<color=#...>, </color>, <b>, </b>, etc.)
            List<string> tags = null;
            string work = line;
            if (work.IndexOf('<') >= 0 && work.IndexOf('>') > work.IndexOf('<'))
            {
                tags = new List<string>();
                work = Regex.Replace(work, @"<[^>]+>", m =>
                {
                    int idx = tags.Count;
                    tags.Add(m.Value);
                    return "\uE000" + idx + "\uE001";
                });
            }

            // 2. Regras parametrizadas (Regex)
            for (int i = 0; i < Templates.Length; i++)
            {
                if (Templates[i].Pattern.IsMatch(work))
                {
                    work = Templates[i].Pattern.Replace(work, Templates[i].Replacement);
                }
            }

            // Se ainda restam termos PT após as regras parametrizadas, aplica o glossário preservando caixa
            work = ApplyGlossary(work);

            // Restaura tags rich-text
            if (tags != null && tags.Count > 0)
            {
                for (int i = 0; i < tags.Count; i++)
                    work = work.Replace("\uE000" + i + "\uE001", tags[i]);
            }

            return work;
        }

        private static bool LooksPotentiallyPortuguese(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c >= '\u00C0' && c <= '\u00FF') return true; // acentos PT-BR (á, é, í, ó, ú, ã, õ, ç, â, ê, ô...)
                if (char.IsLetter(c)) return true;
            }
            return false;
        }

        private static string ApplyGlossary(string input)
        {
            string current = input;
            for (int i = 0; i < PhraseGlossary.Length; i++)
            {
                string pt = PhraseGlossary[i].Pt;
                string en = PhraseGlossary[i].En;
                int searchFrom = 0;

                while (searchFrom < current.Length)
                {
                    int idx = current.IndexOf(pt, searchFrom, StringComparison.OrdinalIgnoreCase);
                    if (idx < 0) break;

                    bool leftOk = idx == 0 || !IsWordChar(current[idx - 1]);
                    int endIdx = idx + pt.Length;
                    bool rightOk = endIdx >= current.Length || !IsWordChar(current[endIdx]);

                    if (leftOk && rightOk)
                    {
                        string matched = current.Substring(idx, pt.Length);
                        string rep = MatchCase(matched, en);
                        current = current.Substring(0, idx) + rep + current.Substring(endIdx);
                        searchFrom = idx + rep.Length;
                    }
                    else
                    {
                        searchFrom = idx + 1;
                    }
                }
            }
            return current;
        }

        private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';

        private static string MatchCase(string source, string replacement)
        {
            if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(replacement))
                return replacement;

            bool allUpper = true;
            bool hasLetter = false;
            for (int i = 0; i < source.Length; i++)
            {
                if (char.IsLetter(source[i]))
                {
                    hasLetter = true;
                    if (!char.IsUpper(source[i])) { allUpper = false; break; }
                }
            }
            if (hasLetter && allUpper && source.Length >= 2)
                return replacement.ToUpperInvariant();

            if (char.IsLower(source[0]))
                return char.ToLowerInvariant(replacement[0]) + (replacement.Length > 1 ? replacement.Substring(1) : string.Empty);

            return replacement;
        }

        public static int ExactEntryCount => Exact.Count;
        public static int TemplateRuleCount => Templates.Length;
        public static int GlossaryEntryCount => PhraseGlossary.Length;
    }
}
