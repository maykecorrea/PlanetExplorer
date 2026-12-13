# GUIA DA BIBLIOTECA — Planet Discover

> **Mapa completo de arquivos do projeto**, dividido em **FRONTEND** e **BACKEND** por área.
> Use `Ctrl + F` neste arquivo para localizar em segundos onde está qualquer tela, regra, modelo 3D, áudio, texto ou servidor.

---

## Busca Rápida ("Quero mexer em X → vá em Y")

| Quero mexer em... | Onde ir |
| :--- | :--- |
| **Idiomas / Tradução (7 línguas)** | `Game/Assets/Scripts/Core/LocalizationCatalog.cs`, `Core/Localization/MultiLanguageTextCatalog*.cs`, `Core/EnglishTextCatalog.cs`, `Presentation/UI/RuntimeEnglishTextTranslator.cs` |
| **Login, Menu Principal, Criação do Herói** | `Presentation/UI/LoginAndMainMenuPanel.cs`, `Presentation/UI/StartupLanguageSelectionPanel.cs` |
| **Ficha, Inventário, Equipamentos, Skills, Atributos, Profissões** | `Presentation/UI/SplitCharacterModalPanel*.cs`, `Presentation/UI/Hero3DInspectionStage.cs` |
| **Configurações (Vídeo, Áudio, Controles, Idioma)** | `Presentation/UI/SettingsModalPanel.cs`, `Presentation/GameSettingsManager.cs` |
| **HUD (Vida/Mana, Barra de Skills, Minimapa, Loot, Poções)** | `Presentation/UI/CompactSceneVitalsAndClassBarHud.cs`, `HudSideItemsDock.cs`, `HudConsumableQuickBar.cs`, `KharDunHudMinimap.cs`, `LootFeedOverlay.cs` |
| **Retratos 2D & Conversas / Diálogos (Tema Global)** | `Presentation/UI/GlobalCosmicChatTheme.cs` + `Resources/UI/GlobalCosmicChat.uss`, `Core/Story/CharacterPortraitCatalog.cs`, `Presentation/UI/CharacterPortraitView.cs`, `Presentation/Party/PartyDialogueBoxPanel.cs`, `Presentation/SpeechBalloonDialogueOverlay.cs`, `Presentation/VaelMora/VaelMoraHud.cs`, `Presentation/VaelMora/VaelBossHud.cs`, `Presentation/Dream/DreamHud.cs` |
| **Loja, Ferreiro, Forja & Gemas** | `Presentation/UI/UniversalNpcShopView.cs`, `KoorDwarfShopPanel.cs`, `DwarfMerchantAndBlacksmithModal.cs`, `Core/Items/UniversalShopLogic.cs`, `Core/Items/BlacksmithEnchantAndDismantleSystem.cs` |
| **Tutorial do Jogo** | `Core/Story/GameplayTutorialFlow.cs`, `Presentation/UI/GameplayTutorialOverlay.cs` |
| **Mapa Fase 1 (Khar-Dûn A/B/C) & Combate** | `Presentation/KharDunSceneRuntimeController*.cs`, `Presentation/KharDunWorldCombatController*.cs` |
| **Mapa Fase 2 (Vael-Mora) & Boss Vael** | `Presentation/VaelMora/VaelMoraSceneRuntimeController*.cs`, `VaelBossPresenter.cs`, `VaelBossHud.cs`, `VaelLines.cs` |
| **Nave-Mãe (3 Decks), Voo Espacial 3D & Menu da Nave** | `Presentation/MotherShipInteriorRuntimeController.cs`, `Presentation/SpaceFlightWorld3DController.cs`, `Presentation/UI/SpaceFlightHudOverlay.cs`, `Presentation/UI/ShipEquipmentModalView.cs`, `Core/Cosmos/MothershipLoadoutSystem.cs`, `Presentation/StarMapRenderer.cs` |
| **Hangar Espacial 360° (Interior Fechado, Forja & Caça)** | `Scenes/Scene_Hangar_360.unity`, `Presentation/HangarInteriorRuntimeController.cs`, `Core/World/HangarInteriorGridData.cs`, `Editor/HangarSceneBuilder.cs`, `Resources/Models/Hangar/`, `Resources/Textures/Hangar/`, `Resources/Textures/UI/Hangar/`, `BlenderSource/Scripts/build_complete_360_hangar.py` |
| **Modelos 3D de Personagens & Armas na Mão** | `Resources/Models/Characters/`, `Resources/Models/Weapons/`, `Presentation/CharacterWeaponAttachmentController.cs`, `Presentation/HeroAnimationController*.cs` |
| **Áudio, BGM, Rádio & Vozes** | `Presentation/Audio/GameAudioManager.cs`, `Presentation/Audio/SfxEventRouter.cs`, `Presentation/UI/BgmMusicPlayerOverlay.cs`, `Backend/VoiceLineService.cs` |
| **Save, Conta, Login & API VPS** | `Backend/GameSession.cs`, `Backend/SaveRepository.cs`, `Backend/VpsAccountApiClient.cs`, `Server/server.mjs`, `Server/database_schema.sql` |

---

# 1. FRONTEND

Tudo o que o jogador vê, ouve, clica e interage (`Game/Assets/Scripts/Presentation/`, `Scenes/`, `Resources/`, `StreamingAssets/`).

---

## Frontend > UI / UX

Pasta principal: `Game/Assets/Scripts/Presentation/UI/`

### Telas Iniciais, Login & Menu
| Arquivo | Para que serve |
| :--- | :--- |
| `StartupLanguageSelectionPanel.cs` + `Resources/UI/StartupLanguageSelection.uss` | Tela inicial cósmica AAA de seleção de idioma (7 idiomas: BR, EN, PT, FR, AL, CH, AR) com 5 artes/molduras dedicadas em `Textures/UI/Language/` (observatório estelar 16:9, moldura octogonal titânio/ouro/cristal, molduras idle/ativo dos cartões, botão alado celestial), bandeiras biseladas, partículas estelares, brilho varredor e telemetria do vídeo de abertura. |
| `LanguageFlagIcons.cs` | Bandeiras e ícones de cada idioma. |
| `LoginAndMainMenuPanel.cs` | Tela de Login, Criar Conta, Menu Principal (Continuar / Novo Jogo / Configurações / Sair) e integração com a tela de Criação de Avatar (`AvatarCreationScreenController`). |
| `CharacterCreation/AvatarCreationScreenController.cs` + `Resources/UI/CharacterCreation/AvatarCreationScreen.uss` | **Tela AAA de Criação de Avatar (14 Corpos M01..M07 / F01..F07 + PT Dupla):** blindada 100% em `#AvatarCreationScreenRoot` (especificidade `100+` imune a `.pd-root Button/Label`) + sprites 9-slice sem texto em `Resources/UI/CharacterCreation/` + tradução dinâmica nos 7 idiomas; placa superior gravada + pílula suspensa de subtítulo, símbolos vetoriais `Painter2D` de gênero (`GenderSymbolIconElement` ♂/♀), retículo de zoom (`ZoomReticleIconElement`) e dial astrolábio curvo 360° com leitura de graus (`Orbit360DialElement`), grade 2×7 simétrica (`7` linhas explícitas `M01–M07 | F01–F07`), seletor do aliado canônico (`Kael`/`Aelira` no Slot PT 2), camada full-screen `cc_stage_3d_layer` calibrada 1:1 ao centro do disco luminoso de `bg_char_creation_stage.png` (`ComputePedestalFramingForViewport`, pés `75,8%`), cartões Tarô full-bleed G1 (`Sucateiro`/`Bio-Alquimista`) com vinheta `Painter2D` e molduras esculpidas (`frame_cc_class_card_{idle,selected}.png`), console de atributos com 4 barras de energia chanfradas pulsantes (`CosmicEnergyBarElement`), leitura numérica, badges de Arma/Habilidade + trilha `G1▸G2▸G5` em `frame_cc_subpanel_cosmic.png`, preview da árvore das 22 Classes, simulador ao vivo limpo com pílulas clicáveis `BASE | G1 | G5`, input Unicode 3–16 + gerador cósmico + popup de confirmação esculpido e navegação completa Teclado/Mouse + Gamepad (`DesktopInputRouter`). |
| `PasswordRecoveryOverlayBuilder.cs` | Fluxo de recuperação de senha por código de e-mail. |
| `ExclusiveUISuiteController.cs` | Gerenciador central de painéis exclusivos (abre/fecha telas sem sobreposição). |
| `MapTransitionLoadingController.cs` | Tela de loading global (`DontDestroyOnLoad`) entre mapas com arte/vídeo por cena. |
| `DreamSleepPreludeOverlay.cs` | Prelúdio cinematográfico AAA antes do Mundo dos Sonhos (`Resources/UI/DreamSleepPrelude.uss`): fade-out suave até escuro + "Dormindo" nos 7 idiomas + crossfade para o loading. |

### Ficha do Personagem, Inventário, Equipamentos, Skills & Profissões
| Arquivo | Para que serve |
| :--- | :--- |
| `SplitCharacterModalPanel.cs` | Núcleo do modal Full Screen de Ficha / Inventário (abas, bolsa 10×8, clique direito/2× em itens, detalhes). |
| `SplitCharacterModalPanel.Equipment.cs` | Aba `EQUIP.` (11 slots, comparação no hover, seletor lateral de equipar). |
| `SplitCharacterModalPanel.Attributes.cs` | Aba `NÍVEL` (distribuição de pontos de atributos, cartões e preview). |
| `SplitCharacterModalPanel.AttributeSummary.cs` | Resumo de ganho/mudança de atributos. |
| `SplitCharacterModalPanel.Professions.cs` | Aba `PROFISSÕES` (22 Arcanos: mural Ordem/Equilíbrio/Caos — silhueta dourada oficial em `Textures/UI/Professions/Silhouettes/silhouette_{classId}.png` enquanto bloqueada e arte revelada em `Cards/card_{classId}.png` após desbloquear; modelo 3D liberado **somente** para classes desbloqueadas, console Dark Sci-Fi de radar hexagonal `ProfessionRadarSciFi.uss` e 5 skills). |
| `SplitCharacterModalPanel.SkillHotbar.cs` | Vínculo das habilidades na barra de atalhos (`1–8`). |
| `SplitCharacterModalPanel.GemSockets.cs` | Encaixe de gemas/cristais em equipamentos. |
| `SplitCharacterModalPanel.PartyRosterAndAutoLevel.cs` | Troca de personagem inspecionado na party e auto-evolução. |
| `SplitCharacterModalPanel.PartyTab.cs` + `Resources/UI/PartyFormationTab.uss` | **Aba `GRUPO` (7ª aba Full Screen AAA):** palco 3D interativo em formação (até 5 membros simultâneos, 4 formações táticas), clique direto no personagem 3D seleciona e abre o painel lateral com gestão individual da IA, ordem na formação, Ativar/Reserva, Auto Evolução e atalhos rápidos. |
| `PartyFormation3DStage.cs` | Palco 3D dedicado de formação do grupo (`RenderTexture 1440×900`, 5 pedestais holográficos ouro/ciano, iluminação 3 pontos isolada sem luz/neblina/sombra externa, suporte a Avatar Customizado PT 1 + armadura modular + Aliado Canônico PT 2 via `CharacterActionProfileCatalog.ResolveStageModelAndProfileForUnit`, aterramento por esqueleto `isReadable: 0`, órbita/zoom, raycast de clique direto no 3D e placas flutuantes). |
| `SplitCharacterModalPanel.SpeedStat.cs` | Exibição e cálculo visual do atributo Velocidade (`Speed`). |
| `Hero3DInspectionStage.cs` | Palco 3D (RenderTexture 1024×1280, rig de estúdio isolado de 5 pontos — Key frontal 3/4 + Fill + Rim ciano + Beauty Dish Point de rosto + Rebote ciano do pedestal, supressão de luzes direcionais e neblina `RenderSettings.fog` externas, sombra de contato 3D `StageContactShadowDisc`, avaliação imediata em PlayMode `EvaluateImmediateForShowcase`, travas anti-clipping de câmera em `FrameCameraOnHero`, aterramento das solas em `Y=0`, enquadramento customizável `SetViewportFraming`, sempre desarmado `ShowWeaponsOnStage = false`) que exibe Avatar Customizado PT 1 (`Avatar_M01..F07` + idles naturais + `ModularAvatarEquipmentAssembler`), Aliado Canônico PT 2 (Kael/Aelira) e demais heróis/classes. |
| `Item3DModelResolver.cs` / `Item3DMockFactory.cs` / `Item3DInspectionStage.cs` / `Item3DViewportFactory.cs` | **Visualizador 3D Universal de TODOS os Itens (Real + Mock 3D Procedural):** exibe 100% dos itens do catálogo em 3D ao vivo (com rotação 360°, visão por baixo `-88°` / `⬇ BASE`, zoom, 3 presets de iluminação de estúdio isolados via `RenderPipelineManager` e modal tela cheia `Item3DFullInspectorModal`) no Tooltip do Inventário/Equipamentos, Menu de Contexto, Loja NPC, Forja e Cozinha — além de alimentar os drops 3D no chão. Busca automática em `ResourceModelPath`, `Models/Items/<id>`, `Models/Equipment/<id>`, `Models/Weapons/<id>`, `Models/Consumables/<id>`, `Models/Pets/<id>`, `Models/Crystals/<id>` e `Models/Currency/<id>`; itens que ainda não têm `.fbx/.glb/.prefab` próprio recebem automaticamente um **Mock 3D PBR procedural** reconhecível por categoria/slot (`badge 3D · MOCK`), e as moedas `SOB` usam automaticamente `Models/Currency/sob_coin` (ou mock dourado). |
| `InventorySidebarLayout.cs` | Regras de layout da barra lateral / grid do inventário. |
| `SkillHotbarPickerModal.cs` | Modal de escolha de tecla/slot para habilidades. |
| `SkillHotbarInput.cs` | Leitura das teclas `1–8` da barra de habilidades. |
| `SkillTooltipFormatter.cs` | Formatação dos tooltips de habilidades. |
| `EquipmentEquipBannerOverlay.cs` | Banner/toast exibido ao equipar item. |

### HUD de Jogo (Exploração & Combate)
| Arquivo | Para que serve |
| :--- | :--- |
| `CompactSceneVitalsAndClassBarHud.cs` | HUD inferior de HP/MP líquidos e barra de 8 habilidades da classe (central) + integra `CosmicExpBarView` na lateral inferior esquerda. |
| `CosmicExpBarView.cs` | Barra lateral cósmica AAA de EXP no canto inferior esquerdo (moldura 9-slice `hud_cosmic_exp_bar_frame.png`, shader `Shaders/UI/UI_CosmicExpBar.shader` + `UI/CosmicExpBar.mat`, fluxo violeta→ciano→ouro, pop `+X EXP` e explosão de Level Up). |
| `LiquidVitalBarView.cs` / `LiquidVitalFxModel.cs` / `DelayedVitalBarModel.cs` | Efeito líquido e barra fantasma de HP/MP. |
| `HudHeaderBar.cs` (em `Presentation/`) | Barra superior de informações/atalhos. |
| `HudTopLeftLayout.cs` | Posicionamento do cartão do herói e da party no canto superior esquerdo. |
| `HudSideItemsDock.cs` / `HudConsumableQuickBar.cs` | Barra lateral direita de consumíveis/poções (`R`, `T`, `G`, `V`, `H`). |
| `HudRightRailStyle.cs` | Estilo do trilho direito (minimapa, loot, dock de itens e ícone Star Trek `Textures/UI/Hud/icon_beam_to_ship.png`). |
| `KharDunHudMinimap.cs` / `HudMinimapController.cs` | Minimapa / mapa expandido (`N`), névoa de guerra, marcador da Base e botão compacto ao lado esquerdo (`BeamToShipButton`) com silhueta sendo desmaterializada estilo Star Trek para teletransporte imediato à Nave-Mãe (Khar-Dûn, Vael-Mora e Mundo dos Sonhos). |
| `LootFeedOverlay.cs` / `LootFeedLayout.cs` / `LootFeedModel.cs` | Feed de itens coletados abaixo do minimapa. |
| `HudQuestTrackerCard.cs` / `HudQuestTrackerModel.cs` | Cartão do objetivo/missão atual no HUD. |
| `HudShortcutsMenu.cs` | Menu rápido de atalhos no HUD. |
| `CombatTargetHeaderHud.cs` | Barra de vida moderna e encorpada do inimigo/Boss no topo (sem sombra de fundo, moldura 9-slice `hud_target_hp_frame_modern`, brasão de nível `hud_target_level_crest` à direita, queda fluida via `Shaders/UI/UI_TargetVitalBarModern.shader` e barra de conjuração de habilidades inimigas AAA com moldura `vfx_cavern_cast_frame` + ícone de skill + contagem regressiva pulsante). |
| `CombatFloatingFeedbackController.cs` / `FloatingDamageNumberSystem.cs` | Números de dano flutuantes e textos de combate. |
| `HeroStatusEffectsTray.cs` | Bandeja de ícones de buffs/debuffs ativos no herói. |
| `LowHpBloodOverlay.cs` / `LowHpBloodOverlayRules.cs` | Vinheta vermelha de vida baixa na tela. |
| `VitalCrystalHintOverlay.cs` / `VitalCrystalHintRules.cs` / `VitalCrystalHintArt.cs` | Aviso único da Base marcada no mapa em vida baixa (popups de poção removidos). |
| `WorldInteractPromptView.cs` + `Resources/UI/WorldInteractPromptModal.uss` + `Resources/Textures/UI/HUD/hud_frame_interact_prompt.png` | **Modal flutuante personalizado AAA de interação `[F]`** (global em Nave-Mãe, Khar-Dûn, Vael-Mora e Mundo dos Sonhos): moldura metálica cósmica exclusiva com gema superior e ponta-guia, medalhão octogonal animado em `Painter2D` para a tecla `[F]`/Gamepad, parsing inteligente em 2 níveis (Título + chips estruturados ex.: `Dormir` · `100% HP/MP` · `Mundo dos Sonhos`), 6 paletas temáticas automáticas e margem segura direita evitando colisão com o Quest Tracker. |
| `CheckpointBannerUI.cs` / `CheckpointBannerTimeline.cs` / `CheckpointFeedbackTracker.cs` | Banner visual de "Ponto de Controle Salvo". |
| `TreasureChestLootModalPanel.cs` | Modal de recompensa ao abrir Baú / Super Baú do Tesouro. |
| `PillarSymbolChoiceModal.cs` | Modal do puzzle de símbolos dos pilares (Khar-Dûn Cenário B). |
| `BestiaryCodexPanel.cs` | Painel do Bestiário / Codex de monstros. |
| `SaveSlotsModalPanel.cs` / `SaveSlotTextFormatter.cs` / `SaveSlotSelection.cs` / `SaveOverwritePrompt.cs` + `Resources/UI/SaveSlotsModal.uss` | Modal Cósmico AAA (UI Toolkit + Painter2D) de 4 slots de Save (`F5` / Checkpoints): molduras dedicadas em `Textures/UI/SaveSlots/` (cofre, cartões ativo/idle 1040×124, medalhão de retrato, emblema astrolábio e confirmação âmbar), tipografia `PlanetDiscoverCosmicTitle` + `Runic`, retratos 2D por slot, formatação limpa de locais/datas e onda de choque ao salvar/carregar. |
| `SaveLoadAlertModal.cs` + `Resources/UI/SaveLoadAlertModal.uss` | **Modal Alert Cósmico AAA de Salvar / Carregar Jogo (Sucesso & Erro)**: disparado em todos os fluxos de save/load (`SaveSlotsModalPanel`, Menu de Opções e `ContinueSavedJourney`), com molduras metálicas dedicadas (`frame_saveload_alert_success/error.png`), brasões cristalinos (`icon_saveload_success/error_crest.png`), nebulosa volumétrica cósmica AAA (`vfx_saveload_aura_success/error.png`) + motor vivo de **76 partículas texturizadas em GPU** (`vfx_saveload_particle_orb/star/streak.png`: 22 faíscas-cometa radiais de abertura, 38 brasas/bokeh ascendentes e 16 estrelas cintilantes de 4 pontas atrás do modal — zero elipses chapadas), cartão de telemetria formatado (Slot, Herói/Nível, Local e Data/Hora ou diagnóstico de erro) e `sortingOrder = 9985`. |
| `QuantumLiquidMetalButtonFx.cs` | **Efeito AAA "Azul Metálico Líquido Quântico" reutilizável para qualquer `Button` (UI Toolkit)**: `Attach(button)` + `SetActive(bool)` + `Tick(t)`. Camadas com texturas procedurais (cache estático, zero assets): aura 9-slice pulsante, base cromada azul que respira, 2 camadas de metal líquido em loop (ondas + cáusticas), reflexo especular diagonal, 12 partículas quânticas com tunelamento, vidro superior e borda viva ciano↔branco (dourada no hover). Usado no botão "CONTINUAR JORNADA" do alerta azul de Load (`SaveLoadAlertModal`, classe USS `pd-qlm--active`). |
| `SettingsModalPanel.cs` | Modal de Configurações (Vídeo, Áudio, Controles, Combate, Idioma, Conta/Logout). |
| `BgmMusicPlayerOverlay.cs` | Rádio Cósmica (player de músicas BGM no HUD). |
| `GameplayTutorialOverlay.cs` / `GameplayTutorialLayout.cs` / `TutorialSpotlightCoach.cs` | Tutorial AAA interativo com recorte de foco/desfoque e setinha/mãozinha animada (gameplay + loja). |
| `GalacticAndOnlinePanels.cs` | Painéis galácticos, Mapa Estelar, Diálogo com Voz e Online/PvP. |
| `SpaceFlightHudOverlay.cs` / `SpacePropulsionControlView.cs` / `SpaceHardcoreKillHudView.cs` / `CosmicSandProgressBarElement.cs` / `ShipEquipmentModalView.cs` / `Ship3DInspectionStage.cs` / `PlanetConquestHudOverlay.cs` | HUD de voo espacial 3D (radar contido + barra de **7 skills** incluindo `[7]` Mina Cósmica / `[H]` Detonação Remota + **Card de Telemetria Emoldurado reposicionado acima do Chat/PAINÉIS + Barras de Plasma Animadas Painter2D + Modal Panorâmico de Controle de Propulsão & Velocidade `[U]`** via `SpacePropulsionControlView.cs`, `UI/SpacePropulsionControl.uss` e molduras RGBA `Textures/UI/SpaceCombat/{hud_frame_space_telemetry,modal_frame_space_propulsion,hud_frame_space_bar_bezel}.png` + **Modal Hardcore Superior de Abate + Barra de XP em Plasma Animado 60fps Painter2D + Popups Flutuantes Agrupados sem sobreposição** via `SpaceHardcoreKillHudView.cs`, `UI/SpaceHardcoreKillHud.uss` e moldura 21:9 `Textures/UI/SpaceCombat/kill_xp_modal_frame.png` + **Barra de `%` de Areia Cósmica Fluídica** com `CosmicSandProgressBarElement.cs`, `UI/SpaceCosmicSandBar.uss` e `hud_frame_cosmic_sand_bar.png` + overlays `SpaceWormholeOverlay.uss`, `SpaceSolarAtmosphere.uss` e `SpaceMineExplosionOverlay.uss`), Menu Exclusivo da Nave-Mãe (4 slots exclusivos + Nave 3D flutuando à direita) e conquista de planetas. |
| `AionStyleGameHudOverlay.cs` / `CosmicCombatHudOverlay.cs` / `RpgPreBattlePanels.cs` / `FFXICombatAndAdminPanels.cs` | Overlays de combate clássico/arena e painel dev/admin. |

### Loja, Ferreiro & Cozinha
| Arquivo | Para que serve |
| :--- | :--- |
| `UniversalNpcShopView.cs` | UI universal da Loja 3 colunas (Comprar, Vender, Recomprar, afinidade, inspetor). |
| `KoorDwarfShopPanel.cs` | Loja do Anão de Koor (herda `UniversalNpcShopView`). |
| `DwarfMerchantAndBlacksmithModal.cs` | Modal do Anão Ferreiro na Nave-Mãe (Maestria & Forja +0→+17, Gemas 2→1, Desmontar). |
| `WeaponMasteryXpBarView.cs` | Barra personalizada animada CSS/Painter2D de XP e Maestria por Tipo de Arma (+0→+17, 10 XP mob = 1 XP arma) exibida em todos os modais de arma. |
| `KitchenCookingModalView.cs` + `Resources/UI/KitchenCookingModal.uss` | Modal Cyberpunk Neon **Full Screen 100% × 100% dedicado** (`KitchenCookingModal_UIDoc`, `sortingOrder = 9955` acima de todo HUD/rádio) da Cozinha Unificada (Nave-Mãe Deck 3 e Base Terra Nova: vitrines ampliadas, esquadrão com Fome/Sede, CTAs balanceados `flex-basis: 0` sem corte, arte `Textures/UI/Kitchen/`, **molduras de resultado com exterior 100% transparente sem fundo preto explodindo**, textos e botão `CONTINUAR` centralizados dentro da janela de vidro obsidiana, e **novo VFX AAA de nebulosa volumétrica `vfx_kitchen_aura_culinary.png` + 76 partículas GPU em Verdinho Esmeralda, Laranja Quente e Degradê Vermelho** nos modais de Sucesso / Grande Sucesso ★ Superior / Falha). |
| `ShopUiWidgets.cs` | Componentes reutilizáveis das telas de loja. |

### Retratos 2D, Tema Cósmico & Tradutor Runtime
| Arquivo | Para que serve |
| :--- | :--- |
| `CharacterPortraitView.cs` | Carrega e exibe retratos 2D (foto de perfil) sem esticar em UITK e UGUI (`LoadForDialogueSpeaker`). |
| `GlobalCosmicChatTheme.cs` + `Resources/UI/GlobalCosmicChat.uss` | **Tema visual GLOBAL AAA de todos os chats, diálogos, sussurros e legendas** (UGUI + UI Toolkit + Painter2D `PaintCosmicChatFrameVfx`, corpo obsidiana, texto branco puro e molduras 9-slice `dialogue_balloon_cosmic_frame` / `dialogue_portrait_cosmic_frame`). |
| `GlobalOnlineChatOverlay.cs` + `ClanManagementModalPanel.cs` + `Resources/UI/GlobalOnlineChatAndClans.uss` + `Resources/Textures/UI/Clans/crest_clan_*.png` | **Chat Global Online (Abas `CHAT` · `TRADE` · `CLAN`), Sistema Completo de Clãs & Conflito de Facções**: dock persistente AAA ampliado no canto inferior esquerdo (`556×376` padrão, **Modo Amplo `740×500`** em 1 clique e barra minimizada `556×46` sem sobreposição), faixa de contexto do canal, cartões estruturados de mensagem com wrap 100% sem corte, barra de rolagem cósmica fina, mini brasão real no botão `CLÃ`, polling incremental, comandos `/chat`·`/trade`·`/clan`, barra de vínculo de itens + preço em Soberanos na aba `TRADE`, bloqueio automático de teclas durante digitação (`UIInputBlocker`) e Modal Full Screen de Clãs & Guerra Galáctica (explorar/filtrar por Facção, fundar com 4 brasões cósmicos AAA + seleção de Facção + prévia ao vivo, convites, aprovações, patentes Líder/Oficial/Veterano/Membro, transferência de liderança, MOTD, cofre/doações, histórico de atividades, **aba Conflito de Facções com as 5 facções galácticas + 6 setores disputados + juramento/sinergia +25%**, **Guerras de Clã com desafios/aposta em escrow/placar ao vivo** e **Ranking Galáctico**). |
| `CharacterPortraitPicker.cs` | Seletor de retrato do herói na criação/perfil. |
| `RuntimeEnglishTextTranslator.cs` | Tradutor universal em runtime para todos os **7 idiomas** (UI Toolkit, UGUI `Text`, `TMP_Text`, tooltips). |
| `UIThemeAndPanelManager.cs` / `PDDesignSystem.cs` / `NextGenUpgradeCssVfx.cs` / `PdOrnateFrameStyle.cs` / `OrnateUiFrames.cs` / `HudUiKit.cs` | Sistema de tema visual, fontes, molduras chanfradas, VFX next-gen CSS/Painter2D de upgrade e helpers de UI. |
| `Presentation/UI/CosmicNeon/` e `Presentation/UI/CosmicTheme/` | Tema oficial `CosmicNeon` / `CosmicTheme` (`CosmicThemeApplier`, `CosmicAuraFrame`, etc.). |
| `PanelTransitionAnimator.cs` / `UguiPanelTransition.cs` / `PanelAnimationModel.cs` / `PanelVisibilityState.cs` / `MenuOpenState.cs` | Animações de abertura/fechamento e estado de menus abertos. |
| `CelestialManaCursorOverlay.cs` / `GameCursorTheme.cs` (em `Presentation/`) | Cursor customizado (luva UI e espada de combate com aura). |

---

## Frontend > Cenas, Mapas & Exploração

### Cenas Unity (`Game/Assets/Scenes/`)
| Cena | Para que serve |
| :--- | :--- |
| `PlanetDiscover.unity` | Cena inicial (Seleção de Idioma → Login → Menu Principal → Criação do Herói → Prólogo). |
| `Scene_KharDun_CenarioA.unity` | Fase 1 — Khar-Dûn Cenário A (Nave caída, exploração inicial, encontro com Valerius). |
| `Scene_KharDun_CenarioB.unity` | Fase 1 — Khar-Dûn Cenário B (Caverna, puzzle dos pilares, placa no chão). |
| `Scene_KharDun_CenarioC.unity` | Fase 1 — Khar-Dûn Cenário C (Cidade de Koor, Loja do Anão, Boss Colosso Caranguejo e fuga). |
| `Scene_MotherShip_Base.unity` | Nave-Mãe (3 Decks: Ponte/Mapa Estelar, Sala de Máquinas/Anão Ferreiro, Alojamentos/Tripulação). |
| `Scene_VaelMora.unity` | Fase 2 — Planeta Vael-Mora (Superfície, Alternância Temporal, Abismo Aquático, 4 Bosses). |
| `Scene_DreamWorld.unity` | Cena do Mundo dos Sonhos (`Presentation/Dream/`, HUD unificado do mundo real + atalhos globais em `DreamWorldSceneRuntimeController.UnifiedHud.cs`, console AAA do sono em `DreamHud.cs` + `Resources/UI/DreamHud.uss` e retorno rápido de queda). |
| `Scene_Hangar_360.unity` | **Hangar Espacial 360° Completo:** interior subterrâneo blindado 100% fechado em 360° (24,7×32,05×10,85 m + claraboia/escotilha retrátil 12,65 m, antepara sul com comporta/mezanino/janela de observação, Caça Estelar Leve, Forja Fundida, Console Âmbar, Mesa Tática Ciano, Ponte Rolante, Braços Robóticos e Carrinho de Energia). |
| `Scene_AureaNexo.unity` | **Áurea-Nexo — Capital Orbital & Hub Galáctico (5 Distritos + Vista Cósmica):** mundo básico caminhável 1:1 (`Models/AureaNexo/aurea_nexo_city_base.fbx` + 6 texturas PBR seamless em `Textures/AureaNexo/` incluindo `tex_floor_dock_heavy_metal`), integrado ao Voo Espacial 6-DOF como **Vista Cósmica Orbital** (`Models/AureaNexo/aurea_nexo_orbital_macro.fbx` + 28 slots Macro auto-swap) e pronto para receber 100% dos assets 3D do usuário (Prédios, Naves, Tecnologias, NPCs e Props — guia completo em `docs/AUREA_NEXO_3D_ASSET_SPEC.md`). |

### Controladores de Cena, Câmera & Interação (`Game/Assets/Scripts/Presentation/`)
| Arquivo | Para que serve |
| :--- | :--- |
| `GameBootstrapController.cs` | Controlador principal da cena `PlanetDiscover` (fluxo inicial e modos globais). |
| `KharDunSceneRuntimeController*.cs` | Controlador runtime completo de Khar-Dûn A/B/C (spawn, interação `[F]`, portas, baús, transições, HUD direito e normalizador PBR/emissivo HDR de **todos** os cristais nas Partes 1, 2 e 3: `prop_crystal_cluster`, `prop_crystal_pedestal`, `prop_crystal_lantern`, `cristal_destino_01/02`, `cavern_crystal_bridge`, `ZA_Cristal*` e `prop_orange_crystal_*` + `PD_KharDunCrystalFaceted.shader` com textura triplanar). |
| `Environment/KharDunCenarioCExpansionBuilder.cs` + `Core/Story/KharDunCenarioCGridData.cs` | **Expansão 5× do mapa do Boss em Khar-Dûn Cenário C (`180×74` = `34.099 m²`, `5,05×`)**: remove o Colosso do antigo ponto curto, abre 3 grandes galerias profundas para Oeste (`E6..E15`, 2 novos Generais Profundos, 4 novos Baús 3D), reloca a Cidadela Final do Boss + Fenda de Magma + Auto-Checkpoint + 2 Portões + 10 luzes de luta para o extremo final Oeste (`x ≈ -173,6 m`) preservando `0,00 m` de alinhamento com o setor legado assado. |
| `MotherShipInteriorRuntimeController.cs` | Controlador runtime dos 3 decks da Nave-Mãe (**Teletransporte Quântico** com `MotherShipElevatorModalView.cs`, **Lei de Câmera Fixa interna** sem órbita livre nos 3 cômodos pequenos, Ferreiro, Cozinha Full Screen, **descanso direto nas Cabines / Quarto do Capitão** com fade rápido `0.5s` + 100% HP/MP + aviso discreto sem telas de conversa, Núcleo Quântico e Mapa Estelar). |
| `HangarInteriorRuntimeController.cs` | Controlador runtime AAA do **Hangar Espacial 360°** (`Scene_Hangar_360.unity`): auto-bootstrap de `Models/Hangar/hangar_360_interior.fbx` + manifesto PBR `Textures/Hangar/hangar_360_interior_materials.json`, **câmera orbital livre 360°** travada dentro da abóbada fechada (`HangarInteriorGridData.ClampCameraInsideEnclosure`), herói animado + pet, partículas/luz pulsante da Forja Fundida, BGM oficial `bgm_ground_hangar_v2` e 5 estações `[F]` (`HangarInteractableStation : IWorldInteractable`, 0 erros no `InteractableVisualGuard`). |
| `AureaNexo/AureaNexoRuntimeController.cs` + `AureaNexo/AureaNexoAssetSlotLoader.cs` + `Core/World/AureaNexoWorldData.cs` + `Core/World/AureaNexoHubRules.cs` + `Editor/AureaNexoSceneBuilder.cs` | **Capital Orbital Áurea-Nexo (`Scene_AureaNexo.unity`) + Vista Cósmica em `SpaceFlightWorld3DController`:** arquitetura Plug-and-Play para receber TODOS os assets 3D do usuário em `Models/AureaNexo/{Macro,Buildings,Ships,Tech,NPCs,Props}/` (auto-swap automático de proxies arquitetônicos com bounding boxes exatas, 100% `InteractableVisualGuard`), locomoção + câmera orbital 360° + modo **Vista Cósmica `[V]`**, viagem rápida pelo Astrolábio (`[M]`), Bolsa Prismática (cotações SOB), Docas Imperiais (decolagem direta ao Espaço 3D / Equipar Nave / Nave-Mãe), Câmara dos Contratos, Liceu Astral & Observatório Cósmico e Conselho das 5 Facções (`docs/AUREA_NEXO_3D_ASSET_SPEC.md`, `Tests/EditMode/AureaNexoHubTests.cs`, `BlenderSource/Scripts/build_aurea_nexo_world.py`). |
| `VaelMora/VaelMoraSceneRuntimeController*.cs` | Controlador runtime completo de Vael-Mora (superfície, combate global + `BossCombat.cs` de mira/travamento/skills `[1–8]` nos 4 bosses e soldados + `CombatOverlay` / Party HUD / IA `[Y]`, Checkpoint 3D `PD_CheckpointMonolith` dentro da casa hexagonal das Ruínas Afundadas em `(307, 250)` com piso caminhável e auto-save, abismo/nado, templo temporal, arena, 4 bosses, mobs, persistência em save/load, retorno à Nave-Mãe pela nave/portal de extração, BGM dinâmica e drop-in de áudio em `Audio/VaelMora/`). |
| `HD2DCameraRig.cs` / `CameraCollisionRules.cs` / `CombatCameraFeel.cs` | Câmera isométrica/HD-2D, zoom, colisão, hit-stop e micro-shake. |
| `TreasureChestWorldController.cs` / `TreasureChestInteractable3D.cs` / `TreasureChestModelFit.cs` | Baús 3D no mundo, posicionamento no solo, abertura única e VFX. |
| `World/WorldLootDrop3D.cs` / `World/WorldLootDropManager.cs` | **Drops Físicos 3D no Chão (Itens 3D + Pilhas/Morros Empilhados de Moedas SOB Reais):** ao derrotar monstros (Khar-Dûn, Vael-Mora e Planetas), apenas XP vai direto; todos os itens (3D real ou mock 3D) e as moedas **SOB** caem no chão. Usa a moeda 3D oficial em tamanho real (`5,8 cm × 1,02 cm` em `Models/Currency/sob_coin.fbx` + PBR 1K em `Textures/Currency/sob_coin_*.png`) com lógica física de empilhamento (grade hexagonal de colunas + moedas apoiadas na encosta por consulta de suporte `<= 34°`) escalando continuamente: `<=250` monte de moedas (1..52), `250+` morrinho (58..112), `750+` morrinho maior (118..178), `1500+` monte maior (184..232) e `3000+` montanha crescente (236..280), caindo em ondas progressivas de baixo para cima combinadas em `1..6` draw calls. Coleta por `[F]`, clique direto ou aproximação magnética; implementa `IWorldInteractable` (100% compatível com `InteractableVisualGuard`). |
| `KharDunPillarPuzzleController.cs` / `PillarSymbolArt.cs` / `PillarActivationGlow.cs` | Puzzle dos pilares em Khar-Dûn Cenário B. |
| `CenarioCSlowMoDilemmaOverlay.cs` / `CenarioCBossArenaBarrierView.cs` | Dilema da caverna desmoronando e barreira da arena no Cenário C. |
| `SpaceFlightWorld3DController*.cs` (`WormholeVfx.cs`, `RealisticSun.cs`, `GravityAndBlackHoles.cs`, `SacredFields.cs`, `CosmicMissileAndMines.cs`, `CosmicComets.cs`, `DebrisAndKillCam.cs`, `EnemyGuardsAndPlanetEntry.cs`) / `Vfx/MotherShipDualLaserVfxController.cs` / `UI/SacredFieldSigilBadgeElement.cs` / `HangarLaunchAndThrusterController.cs` / `OrbitalCombatRenderer.cs` / `StarMapRenderer.cs` / `PlanetSurfaceRenderer.cs` | Voo espacial 3D 6-DOF em **Mapa Cósmico Gigante (+1500% = 16× distância entre planetas, > 22 km de diâmetro, farClip 36 km, SkyDome 28 km)**, **Campos 3D de Geometria Sagrada Dedicada + Distorção Sutil do Espaço-Tempo em Campos Magnéticos (`SacredFields.cs`)** (`Shaders/VFX/VFX_SacredGeometryField.shader`, `VFX_MagneticSpacetimeDistortion.shader`, `Textures/VFX/{vfx_sacred_shield_mandala,vfx_sacred_healing_mandala}.png`, `Textures/UI/SpaceCombat/hud_frame_sacred_phase_panel.png` e `UI/SacredFieldSigilBadgeElement.cs`: **Campo de Escudo `[3]`** com Cubo de Metatron + anéis 3D Merkaba contra-rotativos + domo cristalino ciano-ouro + selo Aegis frontal; **Campo de Cura `[5]`** com Flor da Vida + Semente da Vida 7 círculos + Lótus 12 pétalas + dupla hélice bio-harmônica esmeralda-ouro; **refração real do espaço-tempo (`_CameraOpaqueTexture`)** envolvendo os campos magnéticos da nave, de todos os planetas magnetizados, do Sol Hélios-ANU e dos 4 Buracos Negros; layout AAA do card de fase/recarga com moldura 9-slice, medalhão vetorial 60fps e 2 linhas sem sobreposição), **Frotas Inimigas Espaciais Completas + Patrulha Pirata Dinâmica (`EnemyGuardsAndPlanetEntry.cs`)** (todos os **26 planetas incluindo Terra Nova** com 3–4 guardas orbitais 3D + invasores no perímetro de mundos conquistados + Capitânias Dreadnought Bosses, somados a **12 naves corsárias de espaço profundo** em 4 esquadrões que acompanham o setor atual do jogador no cosmos 16× com escala visível `2.65×–5.15×`, rastros carmesim `EnemyEngineTrail` e **auto-respawn zero-GC** com onda de dobra), **Gravidade & Magnetosferas Variadas por Massa + 4 Buracos Negros AAA** (`GravityAndBlackHoles.cs`, `Shaders/VFX/VFX_BlackHoleEventHorizon.shader`, `VFX_BlackHoleAccretionDisk.shader`, `VFX_CosmicMagnetosphere.shader`, `Textures/VFX/{vfx_blackhole_accretion_spiral,vfx_magnetic_field_flux}.png` e `UI/SpaceBlackHoleAndMagneticOverlay.uss`: planetas com massas `0,38 M⊕` até `Júpiter Titã 318 M⊕` onde maior massa = maior gravidade e maior campo magnético/magnetosfera 3D; Sol Hélios-ANU com magnetosfera massiva `2.400 G` + 6 arcos coronais 3D + tempestade magnética solar; 4 Singularidades de Kerr — `Gargantua-ANU`, `Abismo de Malakor`, `Olho do Vazio`, `Horizonte Ômega` — com horizonte de eventos negro, anel de fótons de Einstein, disco de acreção relativístico, jatos polares e campo magnético extremo `850 kG–2,2 MG` onde escapar só é possível com **Dobra Espacial `[TAB]`**), **Laser Dual Volumétrico Estilo Sabre de Luz HDR + Raios Elétricos 28 Nós em 4 Estágios** (`Vfx/MotherShipDualLaserVfxController.cs`, `Shaders/PD_CosmicLaserBeamHDR.shader`, `Materials/VFX/MAT_MotherShip_LaserHDR.mat`, 15 sprites reais em `Textures/VFX/Laser/`, sockets `LeftLaserMuzzle`/`RightLaserMuzzle` na fuselagem de `ship_cosmic_base.fbx`, rajada em 4 estágios + disparo contínuo ao segurar o botão + raycast híbrido analítico 6-DOF por canhão + retícula reativa no HUD), 4 turbinas volumétricas AAA (`ShipThrusterVfxRig`) + 4 rastros calibrados nos 4 bocais traseiros reais de `ship_cosmic_base.fbx` (zero fogo nas asas), **Pool 3D de 20 Peças de Destroços + Explosão da Nave do Jogador + Kill Cam Slow-Mo Anti-Enjoo** (`DebrisAndKillCam.cs`: 20 modelos otimizados ~1.012 tris cada em `Models/SpaceCombat/Debris/space_debris_01..20.fbx` + 33 mapas PBR 512×512 em `Textures/SpaceCombat/Debris/`, pool pré-instanciado de 60 peças zero-GC, randomização anti-repetição `SpaceDebrisRandomizer`, 10–14 peças em inimigos e 16–20 em Bosses e na **explosão da Nave-Mãe do jogador** com reconstrução pela IA Regenerativa, brasa laranja `0.85s`→metal queimado, rastro de fumaça/faíscas nas 4 maiores peças, retorno ao pool em `3.5s` e Kill Cam `0.20x` com cooldown mínimo de `6s` + restauração garantida de `Time.timeScale`), **Cometas Cósmicos 3D de Pedra Preta Vulcânica** (`CosmicComets.cs`: 24 cometas voando pelo universo com `space_comet_black_rock.fbx` + `prop_basalt_boulder.fbx`, shaders `PD_CosmicCometRock.shader` e `VFX_CosmicCometPlume.shader` e dano exato de **25% do Escudo Máximo ou 25% da Vida Máxima do Casco**), **Míssil 3D Real + Cauda de Cometa GPU 4 Camadas AAA** (`space_cosmic_missile.fbx`), **Minas Cósmicas Flutuantes `[7]`** (`space_proximity_mine_a/b.fbx`, `[H]` detonação remota, explosão cromática Vermelho→Verde→Roxo→Roxo Escuro→Preto Pequeno→Some), **Sol Central Realista AAA**, **Dobra de Buraco de Minhoca com Velocidade Crescente ao Infinito + Combustível de Dobra Finito**, combate cósmico 8 fases/skill, Dreadnoughts orbitais e Mapa Estelar. |
| `RealisticWaterSurfaceLibrary.cs` / `RealisticWaterInteractionController.cs` / `Environment/KharDunCavernEnclosureController.cs` + `Resources/Shaders/Environment/PD_RealisticWaterCommon.hlsl` & `PD_RealisticWater.shader` + `Resources/Textures/KharDun/khardun_cavern_wall_strata_*.png` | **Sistema Global Padronizado e Ultra-Leve de Água Física Realista + Paredões Rochosos Esculpidos 3-Estratos** — 4 ondas Gerstner 3D, 3 camadas de micro-normais + brilho facetado, anéis procedurais de gotejamento, refração de Snell + orla úmida, wakes `_Ripple0.._Ripple3`. Usado na **Água Ácida de Vael-Mora** (`VaelMoraEmeraldGreen`), **poças rasas de caverna** (`CavernDampEmerald`: 8 na Grande Caverna da Serpente + **7 em Khar-Dûn Cenário B** + **18 na caverna 5× de Khar-Dûn Cenário C**), Planetas/Base Terra Nova e Mundo dos Sonhos. Paredões das cavernas B/C com textura PBR seamless de estratos rochosos + normal + tangentes + veios minerais + neblina/iluminação recalibradas (`KharDunZoneAtmosphere`). |
| `Presentation/Interaction/` / `Presentation/World/` / `Presentation/Environment/` / `Presentation/ShipAlive/` | Interações no mundo, iluminação ambiente e vida na Nave-Mãe. |

---

## Frontend > Personagens, 3D, Animação & Armas

Pasta principal: `Game/Assets/Scripts/Presentation/`
| Arquivo | Para que serve |
| :--- | :--- |
| `HeroRuntimeSpawnAndLocomotion.cs` | Spawn do herói 3D (carrega automaticamente o corpo customizado `Models/Characters/Avatars/Avatar_M01..F07` + altura 1,82m/1,72m quando `session.Avatar.IsConfigured`, com fallback para `Hero_Male_Base`/`Hero_Female_Base`), escala padrão, locomoção, colisão, alinhamento no terreno e sincronização de equipamentos modulares (`SyncModularAvatarEquipment`). |
| `HeroAnimationController*.cs` | Playables/Animator do herói (Idle, corrida 8 direções, ataque, esquiva — priorizando `Dodge_Authored_*`, stagger, stance yaw). |
| `HumanoidAnatomicalHandAndArmPose.cs` + `Resources/Models/Characters/Hero_Female_Base.fbx` & `Hero_Male_Base.fbx` | **Anatomia AAA de Braços, Cotovelos, Punhos e Mãos**: em `Hero_Female_Base.fbx`, malha dos braços/cotovelos densificada e esculpida com ponta do olécrano + bracelete/punho rígidos sem torção + esqueleto realinhado dentro do braço/cotovelo/punho/5 dedos + 30 falanges skinnadas (também nos 30 ossos dos dedos de `Hero_Male_Base.fbx`). Em runtime, `HumanoidAnatomicalHandAndArmPose` aplica distribuição de torção rádio-ulna, trava fisiológica de punho quebrado, empunhadura real de arma/escudo com os 5 dedos e cascata relaxada viva na mão livre. |
| `Characters/ModularAvatarEquipmentAssembler.cs` | **Montador 3D Modular de Avatar (1 único `Animator` + `MasterSkeleton`):** remapeia `SkinnedMeshRenderer.bones` caminhando pela cadeia pai + `rootBone = Hips` com `localBounds` compensado pela `lossyScale` da Armature (3m reais mesmo em `0.0094`), instancia peças `_M`/`_F` em `EquippedMeshesRoot` sem ossos duplicados (usando o caminho Skinned para todas as peças riggadas — armaduras, calças, botas, luvas, elmos e coroas — e fallback rígido quando unskinned), vincula automaticamente texturas PBR 1K via `EquipmentPbrMaterialBinder`, **aplica BlendShapes `Shrink_*`, `PD_ModularBodyPBR` (`_CoveredZones`/`_DiscardMask`), `soleThickness` e `gloveOuterRadiusOffset` SOMENTE para peças efetivamente montadas** (zero decapitação/amputação quando um FBX ainda não existe) e sincroniza ao vivo em Khar-Dûn, Nave-Mãe, Vael-Mora, Mundo dos Sonhos, Planetas, `Hero3DInspectionStage` e `PartyFormation3DStage` (zero `mesh.vertices`, `isReadable: 0`). |
| `Characters/EquipmentPbrMaterialBinder.cs` | **Vinculador PBR 1K Cacheado de Equipamentos & Moedas 3D:** resolve automaticamente `Textures/{Currency,Equipment,Items,Weapons}/<key>_{albedo,normal,metallic,emissive}` (removendo sufixo `_M`/`_F`, vinculando `_MetallicGlossMap` e GPU Instancing), preserva materiais multi-slot nativos (ex.: `elm_t3_diadema_astral`) e evita vazamento de Material em `ModularAvatarEquipmentAssembler`, `Item3DMockFactory` (pilhas SOB), `WorldLootDrop3D` e `Item3DInspectionStage`. |
| `CharacterWeaponAttachmentController.cs` | Acopla todas as 40 armas e escudos 3D calibrados (+ fallback 3D por `WeaponKind` para armas clássicas `eq_*`) nas mãos (`RightHand`/`LeftHand`/`LeftForeArm`), garante zero arma/escudo fantasma em PT 1 (`hero_avatar`) e PT 2 (`ally_kael_anu`/`ally_aelira_anu`), bloqueia escudo com arma 2M, detecta frame feminino `AvatarBody_F01..F07` com folga de antebraço medida em Blender, reposiciona o escudo ao vivo em `SetGloveOuterRadiusOffset` e usa cache compartilhado de materiais PBR (zero vazamento de Material em trocas). |
| `CharacterVisualEquipmentController.cs` | Atualiza visual de equipamentos no personagem. |
| `CharacterActionProfileCatalog.cs` / `CharacterIdlePersonalityCatalog.cs` / `CharacterIdlePersonalityDriver.cs` | Perfis de animação e personalidade de Idle/Esquiva por personagem/classe (`Idle_Authored_hero_princess_anu.fbx`, `Dodge_Authored_hero_princess_anu.fbx` e `Idle_Authored_paladina_solar.fbx` em `Resources/Animations/Hero/`, gerados por `BlenderSource/Scripts/author_hero_princess_epic_idle.py`, `author_hero_princess_dodge.py` e `fix_aurelia_paladina_solar_model_and_idle.py`) + **14 idles naturais individuais dos avatares customizáveis (`avatar_m01..avatar_m07`, `avatar_f01..avatar_f07`)** com postura relaxada, contrapposto, respiração orgânica, dedos relaxados desarmados e pés firmes no chão. |
| `WeaponBladeAuraController.cs` / `WeaponSwingTrailController.cs` / `WeaponMotionStyleCatalog.cs` / `LavaBladeLook.cs` | Aura da lâmina (encantamento +2→+11), rastro de golpe e shader da Espada de Lava do Valerius. |
| `PetCompanionController.cs` | Pet companheiro seguindo o herói em Khar-Dûn, Nave-Mãe, Vael-Mora, Mundo dos Sonhos e Planetas. |
| `DwarfBlacksmithLivingController.cs` | Animação viva do Anão Ferreiro (respiração, olhar, faíscas na bigorna). |
| `AAAVisualMaterialUpgrader.cs` | Upgrade automático de materiais PBR URP nos modelos instanciados (preserva materiais com shader customizado `PlanetDiscover/Characters/ModularBodyPBR`). |
| `MonsterAnimationController.cs` / `MonsterWeaponRig.cs` / `MonsterWeaponCombat.cs` | Animação e armas 3D nas mãos dos monstros humanoides. |

---

## Frontend > Combate, Bosses & VFX

| Arquivo / Pasta | Para que serve |
| :--- | :--- |
| `Presentation/KharDunWorldCombatController*.cs` | Combate em tempo real em Khar-Dûn (ataque, skills, auto-combat, IA de inimigos, aggro, respawn, armas de monstros, parceria com Valerius, Boss Gênese). Distância de parada dos monstros corpo a corpo: `Core/Monsters/MonsterAggressionRules.PreferredStrikeStopMeters` (alcances em `MonsterWeaponCatalog`). |
| `Presentation/KharDunCrabBossController.cs` + `Presentation/BossColosso/` + `Presentation/BossGenesis/` | Boss Colosso Caranguejo das Espadas (animações, ataques, pinças, raízes, arena). |
| `Presentation/VaelMora/VaelBossPresenter.cs` + `VaelBossHud.cs` + `VaelLines.cs` + `VaelVfx.cs` + `VaelMoraCrystalGuardianBoss.cs` | Boss **VAEL — O Mestre do Tempo** (HUD, 7 falas oficiais `VO_Vael_*`, câmera colossal, dilatação temporal, VFX). |
| `Presentation/VaelMora/AncestralTreeHud.cs` / `CosmicSerpentHud.cs` / `GlobKingHud.cs` / `VaelMoraBossHudLayout.cs` | HUDs AAA padronizados dos demais bosses de Vael-Mora (Gigante Árvore, Serpente Cósmica, Rei Glob) com máscara pontiaguda `<=====>`, corredor central seguro sem colisão com Party/Minimapa, auto-hide por distância e exclusividade mútua. |
| `Presentation/VaelMora/VaelMoraWorldBuilder.cs` + `VaelMoraSerpentModel.cs` + `VaelMoraSerpentRig.cs` + `VaelMoraBossModel.cs` + `VaelMoraSceneRuntimeController.Mobs.cs` + `VaelMoraMobRig.cs` + `Core/VaelMora/VaelMoraMapPlan.cs` + `Core/VaelMora/VaelMoraMobPlacement.cs` | **Grande Caverna Subterrânea da Serpente Expandida (~2,43× maior)** (abóbada rochosa dupla de 198×138×138 m / montanha 154 m, paredões rochosos de 36–52 m, muralhas internas altíssimas de 24–35 m, 34 estalactites, estalagmites, cristais luminosos, 20 pilares, 20 braseiros, piso 112×112 m + abside do trono e `Video_Serpent_Intro.mp4` na entrada), **36 Aracnídeos da Caverna** (`22× AracnideoOsseo` + `14× AracnideoVenenoCaverna` rigged 3 LODs + 4 habilidades com telegraphs, teias, poças ácidas, anel de 8 espinhos 3D e cast-bar UI-UX) e **3 Guardiões corrigidos**. |
| `Presentation/AetherMagicArtEffect3DController*.cs` / `AetherStatusVfx3DController.cs` / `SkillWorldVfx.cs` / `PotionLiquidAuraController.cs` | VFX 3D de todas as habilidades, buffs persistentes e poções. |
| `Presentation/Vfx/WeaponBasicProjectileVfx.cs` | **Projéteis 3D de Ataque Básico por Arma** (`WeaponBasicProjectileRunner`): flecha 3D parabólica (Arco), raio de luz de plasma ciano + rajada dupla (Rifle/Pistolas Duplas), bola de plasma energética arcano-cósmica com anéis orbitais (Cajado/Grimório/Orbe), disco giratório (Chakram/Leques), lança de energia (Tridente) e estalo de plasma (Chicote) — ativo em Khar-Dûn, Vael-Mora (Mobs/Bosses), Mundo dos Sonhos e Arena 360°. |
| `Presentation/Vfx/EnemyBloodFluidVfxController.cs` + `Resources/Shaders/VFX/VFX_EnemyFluidPuddle.shader` + `Resources/Textures/VFX/Blood/` + `Tests/EditMode/EnemyBloodFluidVfxTests.cs` | **Sistema AAA de Sangue, Fluido Interno e Faíscas dos Inimigos (Zero-GC):** classifica todos os inimigos e bosses em 3 arquétipos (**Humanoides** = sangue vermelho arterial realista; **Robôs/Mecânicos** = fluido azul elétrico + explosão intensa de faíscas metálicas quicando no chão e arcos elétricos na morte; **Cristais/Aracnídeos/Slimes/Alienígenas** = sangue verde fluorescente bioluminescente HDR). Coreografia em 4 estágios: explosão pressurizada saindo do tronco → queda balística sincronizada no solo (`VfxGroundAlign` + micro-splash) → escorrimento viscoso no chão com declive real e reflexo espelhado úmido → evaporação orgânica das bordas até sumir e reciclar no pool (ativo em Khar-Dûn, Vael-Mora Mobs/Bosses/Abismo, Arena 360° e Combate Tático). |
| `Presentation/Environment/DynamicCloudAndRainController.cs` + `Resources/Shaders/Environment/PD_StylizedVolumetricCloud.shader` + `Core/World/DynamicCloudAndRainWeatherRules.cs` | **Nuvens Volumétricas 3D Estilizadas, Bloqueio de Luz (Sombras Móveis no Chão) & Chuva Sutil Aleatória**: deck de cúmulos 3D multi-lóbulos com normais suavizadas, sombra móvel sincronizada 1:1 com o vento e raio solar via URP Directional Light Cookie (`256×256`), chuva sutil 3 camadas GPU + áudio ambiente leve em todos os cenários externos (Khar-Dûn A, Vael-Mora Superfície, Mundo dos Sonhos, Planetas & Arena 360°), supressão automática em cavernas/abismo/nave/espaço e **Modificadores Elementais de Ambiente Molhado** (`+28%` Raios, `+18%` Água, `+16%` Gelo, `−26%` Fogo/Lava/Queimadura, `−10%` Luz). |
| `Presentation/Environment/CavernAtmosphereVfxController.cs` + `Resources/Shaders/Environment/PD_CavernVolumetricGodRay.shader` + `Resources/Shaders/Environment/PD_CavernVolumetricMist.shader` + `Resources/Shaders/VaelMoraMap/VM_GodRay.shader` + `Tests/EditMode/CavernAtmosphereAndVisualsTests.cs` | **Atmosfera, Luzes Volumétricas, Névoas & Upgrade Gráfico AAA dos Cenários 1 (Khar-Dûn A/B/C) e 2 (Vael-Mora Superfície, Grande Caverna da Serpente e Abismo)**: feixes diagonais multi-raios com 3 planos suaves por Fresnel + depth-soft + poças de luz solar rebatida; mantos de névoa volumétrica ondulante em 2 camadas (esmeralda sobre poças/margens, violeta-índigo junto aos paredões, brasa âmbar na cidadela de magma); braseiros/tochas quentes esculpidas com núcleo HDR e halo no piso; campos GPU de vaga-lumes dourados e esporos; **Volume Global URP (ACES + Bloom HDR + SplitToning 3-tons + Vinheta)** e transição dinâmica suave **Superfície ↔ Caverna da Serpente** em `VaelMoraSceneRuntimeController.cs`. |
| `Presentation/Vfx/SkillMultiStageChoreographyDirector.cs` + `Presentation/UI/SkillStageAndCombatFlowHud.cs` + `Resources/UI/SkillStageAndCombatFlow.uss` + `Resources/Shaders/VFX/VFX_TemporalGravityDistortion.shader` + `Resources/Shaders/VFX/VFX_SkillGroundDynamicLayer.shader` + `Tests/EditMode/CombatFluidityAndSkillUxTests.cs` | **Sistema AAA de Coreografia em 5 a 7 Estágios, 17 UI-UX Criativos, Ambiente/Clima/Solo & Distorção Temporal/Gravidade (100% das habilidades do jogo):** combina em cada cast um teatro de **5 a 7 estágios nomeados**, decal dinâmico de solo (`VFX_SkillGroundDynamicLayer`) + detritos 3D levitando/despencando, modulação reversível de ambiente (URP `ColorAdjustments`/Bloom/Fog/Sol), modulação bidirecional do clima (`DynamicCloudAndRainController`: chuva congelada, chuva invertida subindo, trovoada, nevasca, eclipse, raios crepusculares) + micro-clima 3D, lente refrativa real (`VFX_TemporalGravityDistortion` com `_CameraOpaqueTexture`, aberração cromática, anti-gravidade `-0.88G..-1.15G`, Zero-G, hiper-gravidade `+2.85G..+3.80G` e rebobinamento `-1.0x`), HUD UI Toolkit + `Painter2D` com **17 arquétipos visuais únicos** + widget de Fluxo (`D→ANU`) e Input Buffer ao vivo. |
| `Presentation/VfxObjectPoolAndLibrary.cs` / `VfxPool.cs` / `VfxGroundAlign.cs` / `VfxGroundAnchor.cs` | Pool de VFX e alinhamento no solo. |
| `Presentation/StatusEffects/` | Efeitos visuais de status (fogo, gelo, veneno, raio, etc.). |

---

## Frontend > Party & Diálogos

Pasta principal: `Game/Assets/Scripts/Presentation/Party/`
| Arquivo | Para que serve |
| :--- | :--- |
| `PartyCompanionDirector.cs` | Diretor da party em cena (encontro com Valerius, seguir herói com A*, troca de líder `[TAB]`, retratos 2D). |
| `PartyDialogueBoxPanel.cs` | Caixa de diálogo cinematográfica com retrato 2D do falante, typewriter e voz. |
| `PartyJoinModalPanel.cs` | Modal "NOVO PARCEIRO NO GRUPO" ao recrutar companheiro. |
| `HudPartyFrame.cs` | Barra lateral dos membros da party no HUD (foto 2D, HP/MP, modo IA). |
| `PartnerAiControlPanel.cs` / `PartnerAiTutorialOverlay.cs` | Painel de controle da IA dos companheiros (`[Y]`). |
| `Presentation/SpeechBalloonDialogueOverlay.cs` | Balões de fala presos sobre a cabeça dos personagens no mundo (com foto de perfil 2D). |

---

## Frontend > Áudio, Vídeos & Input

| Arquivo / Pasta | Para que serve |
| :--- | :--- |
| `Presentation/Audio/GameAudioManager.cs` | Gerenciador global de BGM (18 trilhas padrão oficiais `.ogg` em `Resources/Audio/BGM/` com randomização Fisher-Yates Shuffle-Bag anti-repetição para faixas multi-versão: Chefe 2v, Exploração Espacial 3v, Combate Espacial 2v), Rádio Cósmica (45 faixas = 18 padrão + 27 extras `.mp4`), SFX e `AudioListener` persistente. |
| `Presentation/Audio/SfxEventRouter.cs` | Roteamento de SFX de golpes, passos, habilidades e Boss. |
| `Presentation/CutsceneVideoOverlayController.cs` | Player de vídeos/cutscenes (Abertura, Valerius, derrota do Boss) com botão Skip. |
| `Presentation/Input/` (`GameInputBindings`, `UIInputBlocker`, `GameplayUiRuntime`, `TutorialKeyLabelsBridge`) | Mapa de teclas com rebind, bloqueio de input com menus abertos e runtime de UI. |
| `Presentation/DesktopInputRouter.cs` | Roteamento unificado de teclado, mouse e controle (Xbox/PlayStation). |
| `Presentation/GameSettingsManager.cs` | Persistência local das configurações (gráficos, áudio, idioma, rebinds, flags de tutorial/dicas). |

---

## Frontend > Assets Visuais & Recursos

| Pasta | O que tem dentro |
| :--- | :--- |
| `Game/Assets/Resources/Models/Characters/Avatars/` | **14 Corpos Base Customizáveis do Avatar (`Avatar_M01..M07.fbx` @ 1,82m · `Avatar_F01..F07.fbx` @ 1,72m):** malha monobloco intacta (~47k tris, Humanoid Unity, `isReadable: 0`, pose rest colinear `-4°`, 5 BlendShapes `Shrink_*`, Vertex Color RGBA `Col`, skinning Volumetric Bone Heat + barreira sagital + Limit 4), 14 materiais URP `Materials/Mat_Avatar_M01..F07.mat` (`PD_ModularBodyPBR.shader`) e 42 mapas PBR 2K `Textures/Avatar_M01..F07_{albedo,normal,metallic_smoothness}.png`. |
| `Game/Assets/Resources/Models/Characters/Classes/` | Modelos `.fbx`, materiais `.mat` e texturas PBR 2K das 22 Classes Arcanas (`Class_00_Sucateiro.fbx` etc.). |
| `Game/Assets/Resources/Models/Characters/Legendaries/` | Modelos `.fbx` e texturas dos Heróis Lendários (`Legendary_02_ValeriusKorr.fbx` etc.). |
| `Game/Assets/Resources/Models/Weapons/` | **79 armas/escudos 3D calibrados** (23 originais de classes/lendários + 17 alienígenas/cósmicos + **39 novos modelos do Arsenal Expandido Tiers 1..5** em `SixTierEquipmentCatalog.RegisterExpanded39ArsenalWeapons`: adagas, espadas 1M/2M, maças/marretas 1M/2M, machadinhas/machados, pistolas 1M, grimórios flutuantes, cetro/cajado, arcos, rifles e 5 escudos T1..T5, com PBR 1K em `Textures/Weapons/<id>_{albedo,normal,emissive}.png`, ícones 512×512 RGBA em `Textures/UI/Items/<id>.png` e VFX de corda de energia em `Presentation/Vfx/WeaponEnergyBowstringVfx.cs`) + `Monsters/` (8 armas de monstros). |
| `Game/Assets/Resources/Models/Equipment/` + `Textures/Equipment/` | **38 Modelos 3D Oficiais de Equipamentos Vestíveis (114 `.fbx` = Vitrine/Drop `<id>.fbx` + Rig Modular `<id>_M.fbx` / `<id>_F.fbx` · 42 itens do catálogo):** 18 Armaduras Peitorais T1–T4 (+ 4 `arm_t1..t4` compartilhando os mesmos 3D), 5 Botas (`bot_t1/t2/t4/t5/t6`), 5 Calças (`cal_t1/t2/t4/t5/t6`), 4 Capacetes/Coroas (`elm_t2/t3/t4/t5`) e todas as **6 Luvas T1–T6** (`luv_t1..t6`), acompanhados de **109 mapas PBR 1K** (`_albedo`, `_normal`, `_emissive`) em `Textures/Equipment/` e teste de integração `Equipment38Pack3DIntegrationTests.cs`. |
| `Game/Assets/Resources/Models/Currency/` + `Textures/Currency/` | **Moeda 3D Oficial SOB (`sob_coin.fbx` + 4 mapas PBR 1K):** moeda facetada chanfrada dupla-face (bússola estelar dourada + núcleo cristal ciano) gerada via bake High-to-Low (`500k → 384 tris`, `isReadable: 1`, tamanho real `5,8 cm × 1,02 cm`) com `sob_coin_albedo.png`, `sob_coin_normal.png`, `sob_coin_metallic.png` (`R=Metallic, A=Smoothness`) e `sob_coin_emissive.png` para empilhamento físico em pilhas/morros dinâmicos no chão. |
| `Game/Assets/Resources/Models/Hangar/` + `Textures/Hangar/` + `Textures/UI/Hangar/` | **Hangar Espacial 360° Completo:** mapa 3D completo 100% fechado em 360° (`hangar_360_interior.fbx`, ~149k tris, escala humana `2.45×`, 10 âncoras `Anchor_*` embutidas) + **9 props modulares isolados** em `Props/` (`hangar_starfighter_light`, `hangar_blast_door`, `hangar_gantry_crane`, `hangar_robot_arms`, `hangar_power_cart`, `hangar_forge_console`, `hangar_tactical_desk`, `hangar_ship_forge`, `hangar_cargo_crate`) + manifesto PBR `Textures/Hangar/hangar_360_interior_materials.json` (24 materiais PBR 1K: paredes blindadas rebitadas, rocha subterrânea do teto abobadado, piso industrial, vigas, chevrons, lava fundida, vidro da sala de observação e mapas 1K dos 8 props) + **UI Kit do Hangar** (`Textures/UI/Hangar/hangar_ui_*.png`, `hangar_360_banner_art.png`) e **10 ícones 512×512 de peças de nave** em `Textures/UI/Hangar/ShipParts/`. |
| `Game/Assets/Resources/Models/KharDun/` | Props e nave pousada/acidentada `crashed_ship_anu.fbx` (vinculada em `.fbx.meta` a `Materials/KharDun/Prop_crashed_ship_anu.mat` + texturas PBR 2K `Textures/KharDun/crashed_ship_anu_{albedo,normal,metallic_smoothness}.png`). |
| `Game/Assets/Resources/Models/VaelMora/` | Modelos 3D do mapa, mobs (incluindo os 2 Aracnídeos da Caverna rigged em 3 LODs `Mobs/mob_aracnideo_osseo.fbx` e `Mobs/mob_aracnideo_veneno.fbx` + PBR 1K em `Textures/VaelMora/Mobs/`) e 4 bosses de Vael-Mora. |
| `Game/Assets/Resources/Textures/UI/Avatars/` | **14 Miniaturas de Rosto 512×512 (`portrait_M01..M07.png`, `portrait_F01..F07.png`)** em formato Sprite para a grade `2×7` da Tela de Criação de Avatar, HUD do Líder e Slots de Save. |
| `Game/Assets/Resources/Textures/UI/Portraits/` | Todos os retratos 2D de personagens (`Characters/`, `Cutout/`), Anão de Koor e Bosses (`portrait_boss_*`). Retratos 3D de monstros ficam em `Textures/UI/Bestiary/` (incluindo `vaelmora_aracnideoosseo.jpg` e `vaelmora_aracnideovenenocaverna.jpg`). |
| `Game/Assets/Resources/Textures/UI/Dialogue/` | Molduras AAA personalizadas do chat/balão de diálogo cósmico (`dialogue_balloon_cosmic_frame.png` 9-slice + `dialogue_portrait_cosmic_frame.png` medalhão de perfil). |
| `Game/Assets/Resources/Textures/UI/Language/` | Pacote AAA da tela inicial de seleção de idioma: fundo 16:9 (`bg_language_cosmic_nebula.jpg`), moldura octogonal do modal (`frame_language_modal_cosmic.png`), molduras metálicas dos cartões (`frame_language_card_idle.png` e `frame_language_card_active.png`) e botão alado dourado celestial (`btn_language_continue_cosmic.png`). |
| `Game/Assets/Resources/Textures/UI/party/` + `Tabs/tab_party_icon.png` + `UI/PartyFormationTab.uss` | Pacote AAA da aba **GRUPO** (Formação 3D & Comando de IA): ícone da aba (`Tabs/tab_party_icon.png`), fundo panorâmico do santuário tático 16:9 (`bg_party_formation_sanctuary.jpg`), pedestais holográficos 3D ouro/ciano (`pedestal_party_slot_gold.png`, `pedestal_party_slot_cyan.png`), moldura cósmica do inspetor (`frame_party_inspector_cosmic.png`) e folha de estilos USS (`PartyFormationTab.uss`). |
| `Game/Assets/Resources/Textures/UI/SaveSlots/` + `UI/SaveSlotsModal.uss` | Pacote AAA do modal **Checkpoint · 4 Slots de Save**: fundo cósmico do cofre (`bg_saveslots_chronicle_vault.jpg`), moldura principal titânio/ouro/cristais (`frame_saveslots_modal_cosmic.png`), moldura de confirmação âmbar (`frame_saveslot_confirm_modal.png`), molduras nativas 1040×124 dos cartões ativo/idle (`frame_saveslot_card_selected.png`, `frame_saveslot_card_idle.png`), medalhão de retrato (`frame_saveslot_portrait_medallion.png`), emblema astrolábio (`icon_saveslots_chronicle_emblem.png`) e folha de estilos USS (`SaveSlotsModal.uss`). |
| `Game/Assets/Resources/Textures/UI/MotherShip/` | Artes dos 3 conveses no modal Teletransporte Quântico (`deck_01_bridge.png`, `deck_02_engineering.png`, `deck_03_habitation.png`) e banner AAA do modal **VOO ESPACIAL** (`space_flight_launch_banner.png`). |
| `Game/Assets/Resources/Textures/UI/Abilities/Cavern/` + `Textures/VFX/Cavern/` | 4 ícones AAA 256×256 das habilidades dos Aracnídeos da Caverna (`skill_cavern_bone_pounce`, `skill_cavern_venom_web`, `skill_cavern_bone_spikes`, `skill_cavern_venom_barrage`), moldura AAA da barra de conjuração inimiga (`vfx_cavern_cast_frame.png`) e 3 decals VFX 512×512 (`vfx_cavern_web_trap`, `vfx_cavern_bone_nova`, `vfx_cavern_acid_pool`). |
| `Game/Assets/Resources/Textures/UI/Professions/` | Artes da aba **PROFISSÕES** (22 Arcanos): fundos/molduras (`bg_profession_mural`, `bg_profession_chamber`, `frame_card_{ordem,equilibrio,caos}`, `pedestal_profession_holo`), 22 cards revelados coloridos (`Cards/card_{classId}.png` exibidos após desbloquear) e 22 silhuetas douradas oficiais (`Silhouettes/silhouette_{classId}.png` exibidas enquanto bloqueadas, com modelo 3D travado até desbloquear). |
| `Game/Assets/Resources/UI/CharacterCreation/` | Pacote AAA da **Tela de Criação de Avatar (14 Corpos)** — 23 sprites PNG 100% livres de texto (`Full Rect`, 9-Slice, `sRGB`, `AlphaIsTransparency`) para os 7 idiomas (`bg_char_creation_stage.png`, `ui_outer_screen_margins.png`, `ui_modal_side_vertical.png`, `modal_confirm_popup.png`, `input_hero_name.png`, `frame_cc_subpanel_cosmic.png`, `frame_cc_class_card_{idle,selected}.png`, `slot_body_{normal,hover,selected}.png`, `toggle_circle_{idle,active}.png`, `btn_cta_{normal,hover}.png`, `btn_secondary_{normal,hover}.png`, `divider_{diamond,astrolabe}.png`, `slider_orbit_360.png`, `btn_close_x.png`, pranchas-fonte) + `AvatarCreationScreen.uss`. |
| `Game/Assets/Resources/Textures/UI/` | Artes 2D da UI por tela (`Shop/`, `Equipment/`, `Attributes/`, `Radio/`, `Items/` — inclui 17 miniaturas RGBA das novas armas/escudos + **38 ícones 512×512 AAA** de elmos/luvas/calças/botas `elm_t1..t6`/`luv_t1..t6`/`cal_t1..t6`/`bot_t1..t6`, peças da nave `ship_*`, recursos `res_*` e sementes `seed_*` + colares `col_t1..t6` e armaduras `eq_t1..t6_*` vinculados, `Skills/`, `SpaceCombat/` — 15 ícones 512×512 AAA + 2 retículas HUD + 2 molduras cósmicas `hud_frame_space_power.png` / `hud_frame_space_sovereigns.png` + 2 emblemas `icon_space_power_core.png` / `icon_space_sovereign_coin.png` + `hud_frame_cosmic_sand_bar.png` + `kill_xp_modal_frame.png`, `Loading/`, `Login/`, etc.). |
| `Game/Assets/Resources/Shaders/` + `Resources/Materials/VFX/` + `Resources/Textures/VFX/{Laser,Blood,SkillStages}/` + `Resources/Textures/UI/SkillStages/` | Shaders URP de ambiente, **Corpo Modular PBR Lit (`PD_ModularBodyPBR.shader` — SRP Batcher + `MaterialPropertyBlock`, URP Forward+ `_CLUSTER_LIGHT_LOOP` + Reflection Probe Blending, piso mínimo hemisférico de pele `_SkinAmbientFloor` + wrap difuso quente `_SkinSubsurfaceWrap`, Vertex Color RGBA Segunda Pele `#101218` via `_CoveredZones` + `clip()` no canal `A` via `_DiscardMask`)**, UI (`UI_CosmicNeon.shader`, `UI_CelestialManaCursor.shader`), **Laser Sabre de Luz HDR (`PD_CosmicLaserBeamHDR.shader` + `Materials/VFX/MAT_MotherShip_LaserHDR.mat` + 15 sprites/tiles em `Textures/VFX/Laser/`)**, **Sangue & Fluido Interno AAA (`VFX/VFX_EnemyFluidPuddle.shader` + 9 texturas 1K/512 em `Textures/VFX/Blood/`: 2 splatters empacotados RGBA + 2 normal maps tangentes + ruído de fluxo/dissolução seamless + sprite sheet 2×2 de gotas + explosão de névoa + arcos/agulhas de faíscas de robô)**, **Estágios de Skills & Distorção Temporal/Gravidade AAA (`VFX/VFX_TemporalGravityDistortion.shader` + `VFX/VFX_SkillGroundDynamicLayer.shader` + 19 artes 1K RGBA em `Textures/VFX/SkillStages/` + moldura 9-slice `Textures/UI/SkillStages/ui_frame_skill_stage_hud.png`)**, VFX (`VFX/VFX_SpaceThrusterPlume.shader`, `VFX/VFX_SpaceHexShield.shader`, `VFX/PD_CosmicCometRock.shader`, `VFX/VFX_CosmicCometPlume.shader`) e monstros. |
| `Game/Assets/StreamingAssets/Videos/` | Vídeos de abertura 1080p (PT-BR e EN) e cutscenes `.mp4`. |
| `Game/Assets/Resources/Audio/BGM/` | **18 Trilhas Padrão Oficiais do Jogo (`.ogg` Stereo 44.1 kHz Streaming Vorbis):** Login, Menu, Khar-Dûn, Caverna/Dungeon, Nave-Mãe, Hangar Terrestre, Combate Tático, Chefe (2v randomizadas), Exploração Espacial (3v randomizadas), Combate Espacial (2v randomizadas), Vael-Mora, Ferrum-IX, Miragem de Vidro e Nó Zero. |
| `Game/Assets/StreamingAssets/Audio/BGM/` | 27 faixas extras da Rádio Cósmica (`.mp4` com capa animada). |
| `BlenderSource/` + `docs/CUSTOM_AVATAR_AND_EQUIPMENT_PIPELINE.md` | Arquivos fonte originais (`.glb`, `.blend`, concept arts, `Hangar/hangar_360_complete.blend`, `ICONES PERSONAGENS - MONSTROS BOSS/`) e scripts Python do Blender incluindo **`Scripts/normalize_base_body.py`** (14 corpos base `M01..M07` 1,82m / `F01..F07` 1,72m, rosto rígido, skinning Volumetric Bone Heat PDE + Dual-Quaternion + barreira sagital + Limit 4, extração PBR 2K Unity, Vertex Color RGBA e 5 Shape Keys `Shrink_*`), **`Scripts/slice_and_fit_ai_armor.py`**, **`Scripts/process_38_equipment_pack.py`** (pipeline automatizado de soldagem UV-safe, decimação ~8k tris, ajuste anatômico em `Avatar_M01`/`Avatar_F01`, transferência de pesos com barreira sagital e exportação tripla `<id>.fbx` + `<id>_M.fbx` + `<id>_F.fbx`), **`Scripts/process_sob_coin.py`** (bake High-to-Low Cycles da moeda SOB 500k→384 tris + 4 mapas PBR 1K em tamanho real 5,8 cm), **`Scripts/build_complete_360_hangar.py`** (completa o Hangar 360° com teto abobadado rochoso/blindado, escotilha central, antepara sul/mezanino/comporta, Forja Fundida, escala humana `2.45×` e exportação FBX + 9 props + manifesto PBR) e `Scripts/build_vaelmora_cavern_arachnids.py`. Especificação mestre em `docs/CUSTOM_AVATAR_AND_EQUIPMENT_PIPELINE.md`. |

---

# 2. BACKEND

Toda a lógica pura de jogo, dados, persistência, conta, servidor VPS e testes (`Game/Assets/Scripts/Backend/`, `Game/Assets/Scripts/Core/`, `Server/`).

---

## Backend > Sessão, Conta, Save & Voz (Cliente)

Pasta: `Game/Assets/Scripts/Backend/`
| Arquivo | Para que serve |
| :--- | :--- |
| `GameSession.cs` | Estado vivo completo do jogador (esquadrão PT1 Avatar Customizado + PT2 Aliado Canônico Kael/Aelira com Espada do Destino & Anel Dimensional, inventário, moedas, progresso, modo de jogo, ações de gameplay). |
| `SaveRepository.cs` / `VpsSaveSync.cs` | Gravação/leitura de saves locais (4 slots, `GameSaveSnapshot.Version = 5` com `AvatarCustomizationData` + migração automática retrocompatível de saves antigos) e sincronização com a VPS. |
| `BackendEndpointConfig.cs` / `VpsHttpTransport.cs` / `VpsAccountApiClient.cs` / `VpsAccountBackend.cs` | Comunicação HTTP com a API do servidor VPS. |
| `IAccountAuth.cs` / `LocalAccountAuthProvider.cs` / `LocalAccountDatabaseService.cs` | Autenticação de conta (login/registro local e remoto). |
| `PersistentAuthSession.cs` / `LocalEncryptedAuthSessionStore.cs` / `AccountInputRules.cs` | Sessão persistente criptografada ("Manter conectado 30 dias") e validação de campos. |
| `PasswordRecoveryService.cs` | Fluxo cliente de recuperação de senha por código. |
| `VoiceLineService.cs` | Reprodução e síntese de falas/vozes (clipes locais + ElevenLabs via backend). |
| `PvPOnlineClient.cs` | Cliente de partidas PvP online. |
| `OnlineSocialApiClient.cs` / `OnlineSocialService.cs` + `Core/Online/OnlineChatAndClanModels.cs` + `Core/Online/FactionConflictModels.cs` | Cliente HTTP + Serviço do Chat Global Online (`Chat` · `Trade` · `Clan`), Sistema de Clãs, **Conflito de Facções** (5 facções, 6 setores contestados, patentes bélicas, sinergia +25%) e **Guerras de Clã** (desafios, aposta em escrow, placar, ranking e atividade) com fallback local persistido e recuperação automática de 404 legado. |
| `GemSaveManifestBuilder.cs` | Serialização/manifesto de gemas equipadas para o save. |

---

## Backend > Servidor API / VPS (Node.js + SQL)

Pasta: `Server/`
| Arquivo | Para que serve |
| :--- | :--- |
| `server.mjs` | Servidor HTTP/API principal (rotas de conta, save, chat global, clãs, conflito de facções, guerras de clã, gemas, voz, saúde). |
| `social_chat_clans.mjs` + `tests/social_chat_clans.test.mjs` | **API Online de Chat Global (`GET/POST /api/chat/*` — canais `chat`, `trade`, `clan`) e Clãs (`/api/clans/*`)** em SQLite WAL compartilhado com contas/sessões Bearer, seed opcional dos 5 clãs iniciais por facção, filtro por facção, rate limit por canal, presença online, patentes, convites, solicitações, MOTD, cofre/doações, log de atividades e evolução de nível. |
| `faction_conflict.mjs` + `tests/faction_conflict.test.mjs` | **API Online de Conflito de Facções (`/api/factions/*`) & Guerras de Clãs (`/api/clans/wars*`, `/api/clans/faction`, `/api/clans/leaderboard`, `/api/clans/activity`)** em SQLite WAL com migração aditiva segura, Temporadas, 5 Facções Galácticas oficiais, 6 Setores contestados com conquista/broadcast global, Patentes Bélicas, Sinergia Clã+Facção (+25%), Guerras entre Clãs com escrow de cofre e resolução automática por meta/tempo. |
| `account_store.mjs` | Regras de cadastro, login, hash de senha e tokens de sessão. |
| `game_database.mjs` + `database_schema.sql` | Conexão e schema completo do banco de dados do jogo (incluindo tabelas de Clãs, Conflito de Facções e Guerras). |
| `elevenlabs_voice.mjs` | Integração backend com ElevenLabs para geração/cache de vozes. |
| `resend_email.mjs` | Envio de e-mails de recuperação de senha (Resend). |
| `gem_sockets.mjs` + `catalog/gem_socket_catalog.json` | Validação server-side de gemas e sockets. |
| `aether_codex.mjs` | Dados de codex no servidor. |
| `deploy/` e `scripts/pd-db-backup.sh` | Nginx, cron e backup automático do banco na VPS. |
| `download_portal/index.html` | Página web do portal de download do instalador. |

---

## Backend > Core — Combate, Classes & Progressão

Pasta: `Game/Assets/Scripts/Core/Combat/` (C# puro, sem `UnityEngine`)
| Arquivo | Para que serve |
| :--- | :--- |
| `ArcanaProfessionCatalog.cs` | Definição oficial das **22 Classes Arcanas** (Ordem/Equilíbrio/Caos, radar, requisitos, status). |
| `JobAndProgressionSystem.cs` / `ProgressionBalanceCurve.cs` / `CombatEarlyGameBalanceSystem.cs` | Níveis, XP, curva de atributos e balanceamento global oficial (monstros/bosses `+150% HP` / `+50% DEF`, herói `−50%` movimento / `−75%` attack speed). |
| `SkillTreeSystem.cs` / `ClassSkillBarAndCooldownSystem.cs` / `SkillHotbarBindings.cs` | Árvore de habilidades, evolução de skills e mapeamento da barra `1–8`. |
| `CombatPowerCalculator.cs` / `SpeedStatRules.cs` / `LevelGapRewardPolicy.cs` | Poder de combate, regras de Velocidade e regra de 2+ níveis sem XP/loot. |
| `WeaponBasicAttackDynamics.cs` | Catálogo puro de alcance real em metros, trajetória balística/helicoidal, rajada, elemento e escalonamento (ATK/MAG) do ataque básico por arma (Arco, Rifle, Pistolas Duplas, Cajado, Grimório, Orbe, Chakram, Leques, Tridente, Chicote e Corpo-a-Corpo). |
| `EnemyBloodFluidRules.cs` | Regras puras C# (zero `UnityEngine`) de classificação de 100% dos monstros e chefes em 3 arquétipos de fluido (**Humanoide Vermelho**, **Robô Azul + Faíscas**, **Cristal/Alien Verde Fluorescente**), paletas calibradas, balística exata de queda das gotas e curvas de escorrimento viscoso/evaporação orgânica no chão. |
| `CombatFluidityEngine.cs` | Motor puro C# de **Fluidez AAA de Combate**: `CombatInputBuffer` com TTL (`0.38s`) e tolerância de CD (`0.25s`), Recovery Cancel (Básico→Skill), Emergency Dodge-Cancel, Weaving fluido pós-skill (`0.34s–0.52s`), Soft-Lock aderente durante strafe WASD, Esquiva Perfeita (dilatação temporal + `-2s` CD + `+10 MP` + contra-ataque `+25%`), Finisher `1.28×` e `CombatFlowTracker` (`D→ANU`). |
| `SkillCinematicsAndUxCatalog.cs` + `SkillCinematicsAndUxCatalog.AllClasses.cs` | Catálogo Mestre puro C# de **100% das habilidades do jogo** (zero skills esquecidas): **17 arquétipos criativos de UI-UX** (`SkillUiUxStyle`), **5 a 7 estágios nomeados por skill**, modulação de **Ambiente + Clima + Solo** e perfis reais de **Distorção Temporal & Gravidade** (Anti-Gravidade, Zero-G, Hiper-Gravidade, Estase, Rebobinamento e Dobra). |
| `KharDunCrabBossCombatSystem.cs` / `KharDunCrabGenesisMechanics.cs` / `GenesisRootsSkill.cs` | Lógica pura do Boss Colosso Caranguejo e da relíquia Raízes da Gênese. |
| `Core/Combat/FFXI/` | Motor de combate tático/tempo real, fórmulas de dano, Enmity, Skillchains, PartyRoster e Tier 119. |

---

## Backend > Core — Itens, Economia, Loja, Forja & Gemas

Pasta: `Game/Assets/Scripts/Core/Items/`
| Arquivo | Para que serve |
| :--- | :--- |
| `ItemCatalog.cs` / `SixTierEquipmentCatalog.cs` / `SixTierLootAndShopCatalog.cs` | Catálogo oficial de todos os itens, armas, armaduras, poções e materiais. |
| `InventorySystem.cs` / `EquipmentAndConsumableSystem.cs` / `PotionBuffSystem.cs` | Bolsa 10×8, peso, equipar/desequipar e efeitos de poções. |
| `ItemHoverComparisonEngine.cs` / `GearPassiveEffectsEngine.cs` | Motor de comparação de equipamentos no hover (com preview de Conjuntos 2p/3p/5p e alerta de quebra) e passivas únicas. |
| `ArmorSetSystem.cs` | **Sistema Oficial de Conjuntos de Armadura (6 Tiers × 3 Arquétipos Pesada/Média/Leve · 5 peças: Cabeça/Peitoral/Luvas/Pernas/Botas · patamares reais 2p/3p/5p + Multi-Set):** aplica bônus reais em `CombatUnitState`, `GearPassiveEffectsEngine` e `FFXICombatant`, e alimenta a UI-UX AAA da aba `EQUIP.` (`SplitCharacterModalPanel.Equipment.cs`), Tooltip de Hover (`#hover_tooltip_set_box`), Banner de Equipar (`EquipmentEquipBannerOverlay.cs`) e Loja NPC (`UniversalNpcShopView.cs`). |
| `UniversalShopLogic.cs` / `ShopLayoutMath.cs` / `ShopText.cs` | Lógica universal de compra, venda, recompra e preços. |
| `BlacksmithEnchantAndDismantleSystem.cs` / `CraftingEngine.cs` / `KitchenCookingSystem.cs` | Evolução de armas (+0→+17) & Maestria por tipo, desmontagem, crafting e Sistema Unificado de Cozinha (Nave-Mãe & Base). |
| `SurvivalNeedsSystem.cs` | Sistema de Sobrevivência (Fome & Sede para Herói e personagens secundários, consumo por hora cósmica, alimentos/bebidas e Game Over → último Checkpoint). |
| `GemSocketSystem.cs` / `GemSocketRules.cs` / `DestinyCrystalGems.cs` | Sistema de sockets de gemas e Cristais do Destino. |
| `TreasureChestSystem.cs` | Regras de drop de Baús Comuns e Super Baús 3×. |
| `Item3DMockCatalog.cs` / `WorldLootDropRules.cs` | Regras puras C# (zero `UnityEngine`) de silhuetas/paletas PBR dos mocks 3D universais de itens, espalhamento parabólico no solo e motor físico de empilhamento real de moedas **SOB** (tamanho real `5,8 cm × 1,02 cm`, colunas hexagonais em degraus até 5 anéis + moedas apoiadas com gravidade no centro de massa e ondas de queda `1..6` escalando em `<=250` monte, `250+` morrinho, `750+` morrinho maior, `1500+` monte maior e `3000+` montanha crescente). |

---

## Backend > Core — Localização (7 Idiomas), História & Retratos

Pasta: `Game/Assets/Scripts/Core/` e `Core/Story/`
| Arquivo | Para que serve |
| :--- | :--- |
| `Core/LocalizationCatalog.cs` | Catálogo central de idiomas (`Get`, `T`, `TranslateText`) para todos os 7 idiomas. |
| `Core/Localization/MultiLanguageTextCatalog.cs` + `.PT/.FR/.AL/.CH/.AR.cs` | Motor multilíngue (3 camadas) e dicionários/templates/glossários de PT-PT, FR, DE, ZH e AR. |
| `Core/EnglishTextCatalog.cs` / `EnglishItemNames.cs` / `EnglishItemFlavor.cs` | Catálogo completo de tradução PT-BR → Inglês (`EN`). |
| `Core/Story/CharacterPortraitCatalog.cs` | Mapa canônico de todos os 38 retratos de personagens, Anão de Koor e Bosses. |
| `Core/Story/GameplayTutorialFlow.cs` / `TutorialKeyLabels.cs` | Passos e textos oficiais do tutorial (inclui tutorial de Poções nos Hotkeys). |
| `Core/Story/Chapter01KharDunLogic.cs` / `Chapter01TrilogyProgressState.cs` / `KharDunPillarPuzzle.cs` | Estado, progressão, diálogos e puzzles da Fase 1 (Khar-Dûn). |
| `Core/Story/ValeriusEncounterDialogue.cs` / `PartyJoinFlow.cs` / `PartyCompanionLore.cs` / `PartyLeaderSwitchRules.cs` / `PartnerAiModels.cs` | Roteiro do encontro com Valerius, entrada na party, troca de líder `[TAB]` e modelos da IA. |
| `Core/Story/KoorDwarfMerchantSystem.cs` / `MerchantAffinityRules.cs` | Vitrine curada do Anão (3–5/tipo, low-lvl, Comum + máx. 1 Raro, aleatória a cada 24h do Sol Central, limite 1×/item) e afinidade. |
| `Core/Story/BossDialogueCatalog.cs` | Roteiro oficial unificado de falas e IDs de áudio (`VO_*`) de todos os 5 Bosses (Fase 1 Khar-Dûn e Fase 2 Vael-Mora). |
| `Core/Story/MainStoryChroniclesSystem.cs` / `OpeningVideoCatalog.cs` | Crônicas principais e catálogo dos vídeos de abertura (antigo `CrewDialogueAndBanterCatalog.cs` removido do projeto). |

---

## Backend > Core — Vael-Mora, Monstros, Mundo & Cosmos

| Pasta / Arquivos | Para que serve |
| :--- | :--- |
| `Core/Characters/AvatarCustomizationData.cs` | **Core 100% C# Puro (zero `UnityEngine`) do Avatar Customizável (14 Corpos `M01..M07` 1,82m / `F01..F07` 1,72m):** `AvatarCustomizationData`, validação Unicode 3–16, `AvatarPresetCatalog`, `BodyCoverageMask` (`[Flags]`), `AvatarCoverageRules` (agregação dos 11 slots, BlendShapes `Shrink_*`, máscaras `_CoveredZones`/`_DiscardMask` do shader URP, normalização de ossos e caminhos `_M`/`_F`). |
| `Core/VaelMora/` (`VaelBossFight.cs`, `AncestralTreeFight.cs`, `CosmicSerpentFight.cs`, `GlobKingFight.cs`, `VaelMoraDialogueCatalog.cs`, `VaelMoraProgress.cs`, `Aquatic2DLocomotion.cs`, `TemplePendulumPuzzle.cs`) | Toda a lógica pura da Fase 2 (Vael-Mora): os 4 Bosses, tribunal da serpente, nado 2D, diálogos e progresso. |
| `Core/Monsters/` (`MonsterSystem.cs`, `MonsterWeaponCatalog.cs`, `EnemyPersistenceRules.cs`, `MonsterBestiaryCodex.cs`) | Catálogo de monstros, regra de persistência (sem leash), 8 armas de monstros e Bestiário. |
| `Core/Navigation/` (`WalkGridNavGraph.cs`, `EnemyCrowdSteering.cs`) | Pathfinding A* em grid e desvio de obstáculos/multidão. |
| `Core/World/` (`MotherShipInteriorGridData.cs`, `HangarInteriorGridData.cs`, `PlanetSurfaceGenerator.cs`, `WorldGrid3D.cs`) | Dados de grid/colisão da Nave-Mãe, planta caminhável + trava de câmera 360° do Hangar Espacial (`HangarInteriorGridData.cs`) e geração de superfície planetária. |
| `Core/Cosmos/` (`StarGalaxySystem.cs`, `PlanetConquestSystem.cs`, `OrbitalFleetCombatSystem.cs`, `SpaceFlightPhysicsEngine.cs`, `MothershipLoadoutSystem.cs`) | Galáxia, conquista colonial de planetas, combate orbital, física espacial e equipamentos/skills/IA regenerativa da Nave-Mãe. |
| `Core/Base/` (`BaseUpgradeSystem.cs`, `ResourceMineSystem.cs`, `BarracksAndFleetSystem.cs`) | Evolução da Base, minas de recursos e frota. |
| `Core/Quests/` / `Core/Farming/` / `Core/PvP/` / `Core/TimeEvents/` / `Core/Dream/` / `Core/Security/` | Missões diárias/secundárias, fazenda, PvP, Relógio do Sol Central Cósmico (24h · dormir = 12h), Mundo dos Sonhos e cofre de checkpoint. |

---

## Backend > Editor & Testes

| Pasta | Para que serve |
| :--- | :--- |
| `Game/Assets/Scripts/Editor/` | Builders de cena (`MotherShipSceneBuilder`, `HangarSceneBuilder`), importadores (`HeroModelAndAnimationImporter`, `AudioImportPostprocessor`), harnesses de captura e trava pré-build (`InteractableVisualBuildGate`). |
| `Game/Assets/Tests/EditMode/` | Suíte completa de testes unitários EditMode (combate, localização 7 idiomas, inventário, loja, party, bosses, trava visual 3D, visualizador 3D de itens, **Hangar 360°** em `Hangar360IntegrationTests.cs` e **Avatar Customizável + Armadura Modular + PT Dupla** em `CustomAvatarAndModularEquipmentTests.cs`). |
| `Server/tests/` | Testes automatizados do servidor Node.js (contas, banco, segurança, gemas). |
