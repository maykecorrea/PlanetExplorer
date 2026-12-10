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
| **Retratos 2D & Conversas / Diálogos** | `Core/Story/CharacterPortraitCatalog.cs`, `Presentation/UI/CharacterPortraitView.cs`, `Presentation/Party/PartyDialogueBoxPanel.cs`, `Presentation/SpeechBalloonDialogueOverlay.cs`, `Presentation/VaelMora/VaelMoraHud.cs` |
| **Loja, Ferreiro, Forja & Gemas** | `Presentation/UI/UniversalNpcShopView.cs`, `KoorDwarfShopPanel.cs`, `DwarfMerchantAndBlacksmithModal.cs`, `Core/Items/UniversalShopLogic.cs`, `Core/Items/BlacksmithEnchantAndDismantleSystem.cs` |
| **Tutorial do Jogo** | `Core/Story/GameplayTutorialFlow.cs`, `Presentation/UI/GameplayTutorialOverlay.cs` |
| **Mapa Fase 1 (Khar-Dûn A/B/C) & Combate** | `Presentation/KharDunSceneRuntimeController*.cs`, `Presentation/KharDunWorldCombatController*.cs` |
| **Mapa Fase 2 (Vael-Mora) & Boss Vael** | `Presentation/VaelMora/VaelMoraSceneRuntimeController*.cs`, `VaelBossPresenter.cs`, `VaelBossHud.cs`, `VaelLines.cs` |
| **Nave-Mãe (3 Decks), Voo Espacial 3D & Menu da Nave** | `Presentation/MotherShipInteriorRuntimeController.cs`, `Presentation/SpaceFlightWorld3DController.cs`, `Presentation/UI/SpaceFlightHudOverlay.cs`, `Presentation/UI/ShipEquipmentModalView.cs`, `Core/Cosmos/MothershipLoadoutSystem.cs`, `Presentation/StarMapRenderer.cs` |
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
| `StartupLanguageSelectionPanel.cs` | Modal inicial de escolha de idioma (7 idiomas: BR, EN, PT, FR, AL, CH, AR) com bandeiras e logo. |
| `LanguageFlagIcons.cs` | Bandeiras e ícones de cada idioma. |
| `LoginAndMainMenuPanel.cs` | Tela de Login, Criar Conta, Menu Principal (Continuar / Novo Jogo / Configurações / Sair) e Criação do Herói. |
| `PasswordRecoveryOverlayBuilder.cs` | Fluxo de recuperação de senha por código de e-mail. |
| `ExclusiveUISuiteController.cs` | Gerenciador central de painéis exclusivos (abre/fecha telas sem sobreposição). |
| `MapTransitionLoadingController.cs` | Tela de loading global (`DontDestroyOnLoad`) entre mapas com arte/vídeo por cena. |

### Ficha do Personagem, Inventário, Equipamentos, Skills & Profissões
| Arquivo | Para que serve |
| :--- | :--- |
| `SplitCharacterModalPanel.cs` | Núcleo do modal Full Screen de Ficha / Inventário (abas, bolsa 10×8, clique direito/2× em itens, detalhes). |
| `SplitCharacterModalPanel.Equipment.cs` | Aba `EQUIP.` (11 slots, comparação no hover, seletor lateral de equipar). |
| `SplitCharacterModalPanel.Attributes.cs` | Aba `NÍVEL` (distribuição de pontos de atributos, cartões e preview). |
| `SplitCharacterModalPanel.AttributeSummary.cs` | Resumo de ganho/mudança de atributos. |
| `SplitCharacterModalPanel.Professions.cs` | Aba `PROFISSÕES` (22 Arcanos: mural Ordem/Equilíbrio/Caos, radar hexagonal, inspeção 3D e 5 skills). |
| `SplitCharacterModalPanel.SkillHotbar.cs` | Vínculo das habilidades na barra de atalhos (`1–8`). |
| `SplitCharacterModalPanel.GemSockets.cs` | Encaixe de gemas/cristais em equipamentos. |
| `SplitCharacterModalPanel.PartyRosterAndAutoLevel.cs` | Troca de personagem inspecionado na party e auto-evolução. |
| `SplitCharacterModalPanel.SpeedStat.cs` | Exibição e cálculo visual do atributo Velocidade (`Speed`). |
| `Hero3DInspectionStage.cs` | Palco 3D (RenderTexture 1024×1280, iluminação 3 pontos + HDR) que gira o personagem nos menus. |
| `InventorySidebarLayout.cs` | Regras de layout da barra lateral / grid do inventário. |
| `SkillHotbarPickerModal.cs` | Modal de escolha de tecla/slot para habilidades. |
| `SkillHotbarInput.cs` | Leitura das teclas `1–8` da barra de habilidades. |
| `SkillTooltipFormatter.cs` | Formatação dos tooltips de habilidades. |
| `EquipmentEquipBannerOverlay.cs` | Banner/toast exibido ao equipar item. |

### HUD de Jogo (Exploração & Combate)
| Arquivo | Para que serve |
| :--- | :--- |
| `CompactSceneVitalsAndClassBarHud.cs` | HUD inferior de HP, MP, EXP e barra de habilidades da classe. |
| `LiquidVitalBarView.cs` / `LiquidVitalFxModel.cs` / `DelayedVitalBarModel.cs` | Efeito líquido e barra fantasma de HP/MP. |
| `HudHeaderBar.cs` (em `Presentation/`) | Barra superior de informações/atalhos. |
| `HudTopLeftLayout.cs` | Posicionamento do cartão do herói e da party no canto superior esquerdo. |
| `HudSideItemsDock.cs` / `HudConsumableQuickBar.cs` | Barra lateral direita de consumíveis/poções (`R`, `T`, `G`, `V`, `H`). |
| `HudRightRailStyle.cs` | Estilo do trilho direito (minimapa, loot, dock de itens). |
| `KharDunHudMinimap.cs` / `HudMinimapController.cs` | Minimapa / mapa expandido (`N`), névoa de guerra e marcador da Base. |
| `LootFeedOverlay.cs` / `LootFeedLayout.cs` / `LootFeedModel.cs` | Feed de itens coletados abaixo do minimapa. |
| `HudQuestTrackerCard.cs` / `HudQuestTrackerModel.cs` | Cartão do objetivo/missão atual no HUD. |
| `HudShortcutsMenu.cs` | Menu rápido de atalhos no HUD. |
| `CombatTargetHeaderHud.cs` | Barra de vida/nome do inimigo ou Boss focado no topo. |
| `CombatFloatingFeedbackController.cs` / `FloatingDamageNumberSystem.cs` | Números de dano flutuantes e textos de combate. |
| `HeroStatusEffectsTray.cs` | Bandeja de ícones de buffs/debuffs ativos no herói. |
| `LowHpBloodOverlay.cs` / `LowHpBloodOverlayRules.cs` | Vinheta vermelha de vida baixa na tela. |
| `VitalCrystalHintOverlay.cs` / `VitalCrystalHintRules.cs` / `VitalCrystalHintArt.cs` | Aviso único da Base marcada no mapa em vida baixa (popups de poção removidos). |
| `WorldInteractPromptView.cs` | Prompt flutuante `[F] Interagir / Abrir / Conversar`. |
| `CheckpointBannerUI.cs` / `CheckpointBannerTimeline.cs` / `CheckpointFeedbackTracker.cs` | Banner visual de "Ponto de Controle Salvo". |
| `TreasureChestLootModalPanel.cs` | Modal de recompensa ao abrir Baú / Super Baú do Tesouro. |
| `PillarSymbolChoiceModal.cs` | Modal do puzzle de símbolos dos pilares (Khar-Dûn Cenário B). |
| `BestiaryCodexPanel.cs` | Painel do Bestiário / Codex de monstros. |
| `SaveSlotsModalPanel.cs` / `SaveSlotSelection.cs` / `SaveOverwritePrompt.cs` | Modal de 4 slots de Save (`F5`). |
| `SettingsModalPanel.cs` | Modal de Configurações (Vídeo, Áudio, Controles, Combate, Idioma, Conta/Logout). |
| `BgmMusicPlayerOverlay.cs` | Rádio Cósmica (player de músicas BGM no HUD). |
| `GameplayTutorialOverlay.cs` / `GameplayTutorialLayout.cs` / `TutorialSpotlightCoach.cs` | Tutorial AAA interativo com recorte de foco/desfoque e setinha/mãozinha animada (gameplay + loja). |
| `GalacticAndOnlinePanels.cs` | Painéis galácticos, Mapa Estelar, Diálogo com Voz e Online/PvP. |
| `SpaceFlightHudOverlay.cs` / `ShipEquipmentModalView.cs` / `Ship3DInspectionStage.cs` / `PlanetConquestHudOverlay.cs` | HUD de voo espacial 3D (radar contido + barra de 6 skills + atalhos), Menu Exclusivo da Nave-Mãe (4 slots exclusivos + Nave 3D flutuando à direita) e conquista de planetas. |
| `AionStyleGameHudOverlay.cs` / `CosmicCombatHudOverlay.cs` / `RpgPreBattlePanels.cs` / `FFXICombatAndAdminPanels.cs` | Overlays de combate clássico/arena e painel dev/admin. |

### Loja, Ferreiro & Cozinha
| Arquivo | Para que serve |
| :--- | :--- |
| `UniversalNpcShopView.cs` | UI universal da Loja 3 colunas (Comprar, Vender, Recomprar, afinidade, inspetor). |
| `KoorDwarfShopPanel.cs` | Loja do Anão de Koor (herda `UniversalNpcShopView`). |
| `DwarfMerchantAndBlacksmithModal.cs` | Modal do Anão Ferreiro na Nave-Mãe (Forja +0→+11, Gemas 2→1, Desmontar). |
| `KitchenCookingModalView.cs` | Modal Cyberpunk Neon da Cozinha Unificada (Nave-Mãe Deck 3 e Base Terra Nova: receitas, lote, servir ao esquadrão e despensa). |
| `ShopUiWidgets.cs` | Componentes reutilizáveis das telas de loja. |

### Retratos 2D, Tema Cósmico & Tradutor Runtime
| Arquivo | Para que serve |
| :--- | :--- |
| `CharacterPortraitView.cs` | Carrega e exibe retratos 2D (foto de perfil) sem esticar em UITK e UGUI (`LoadForDialogueSpeaker`). |
| `CharacterPortraitPicker.cs` | Seletor de retrato do herói na criação/perfil. |
| `RuntimeEnglishTextTranslator.cs` | Tradutor universal em runtime para todos os **7 idiomas** (UI Toolkit, UGUI `Text`, `TMP_Text`, tooltips). |
| `UIThemeAndPanelManager.cs` / `PDDesignSystem.cs` / `PdOrnateFrameStyle.cs` / `OrnateUiFrames.cs` / `HudUiKit.cs` | Sistema de tema visual, fontes, molduras chanfradas e helpers de UI. |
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
| `Scene_DreamWorld.unity` | Cena do Mundo dos Sonhos (`Presentation/Dream/`). |

### Controladores de Cena, Câmera & Interação (`Game/Assets/Scripts/Presentation/`)
| Arquivo | Para que serve |
| :--- | :--- |
| `GameBootstrapController.cs` | Controlador principal da cena `PlanetDiscover` (fluxo inicial e modos globais). |
| `KharDunSceneRuntimeController*.cs` | Controlador runtime completo de Khar-Dûn A/B/C (spawn, interação `[F]`, portas, baús, transições, HUD direito). |
| `MotherShipInteriorRuntimeController.cs` | Controlador runtime dos 3 decks da Nave-Mãe (elevador, câmeras, Ferreiro, diálogo da tripulação, Mapa Estelar). |
| `VaelMora/VaelMoraSceneRuntimeController*.cs` | Controlador runtime completo de Vael-Mora (superfície, combate global + `CombatOverlay` / Party HUD / IA `[Y]`, abismo/nado, templo temporal, arena, 4 bosses, mobs, persistência em save/load, retorno à Nave-Mãe pela nave/portal de extração, BGM dinâmica e drop-in de áudio em `Audio/VaelMora/`). |
| `HD2DCameraRig.cs` / `CameraCollisionRules.cs` / `CombatCameraFeel.cs` | Câmera isométrica/HD-2D, zoom, colisão, hit-stop e micro-shake. |
| `TreasureChestWorldController.cs` / `TreasureChestInteractable3D.cs` / `TreasureChestModelFit.cs` | Baús 3D no mundo, posicionamento no solo, abertura única e VFX. |
| `KharDunPillarPuzzleController.cs` / `PillarSymbolArt.cs` / `PillarActivationGlow.cs` | Puzzle dos pilares em Khar-Dûn Cenário B. |
| `CenarioCSlowMoDilemmaOverlay.cs` / `CenarioCBossArenaBarrierView.cs` | Dilema da caverna desmoronando e barreira da arena no Cenário C. |
| `SpaceFlightWorld3DController*.cs` / `HangarLaunchAndThrusterController.cs` / `OrbitalCombatRenderer.cs` / `StarMapRenderer.cs` / `PlanetSurfaceRenderer.cs` | Voo espacial 3D 6-DOF, 3 turbinas volumétricas AAA (`ShipThrusterVfxRig`), combate cósmico 8 fases/skill, Dreadnoughts orbitais, lock-on `[R]` + lead pip e Mapa Estelar. |
| `Presentation/Interaction/` / `Presentation/World/` / `Presentation/Environment/` / `Presentation/ShipAlive/` | Interações no mundo, iluminação ambiente e vida na Nave-Mãe. |

---

## Frontend > Personagens, 3D, Animação & Armas

Pasta principal: `Game/Assets/Scripts/Presentation/`
| Arquivo | Para que serve |
| :--- | :--- |
| `HeroRuntimeSpawnAndLocomotion.cs` | Spawn do herói 3D, escala padrão, locomoção, colisão e alinhamento no terreno. |
| `HeroAnimationController*.cs` | Playables/Animator do herói (Idle, corrida 8 direções, ataque, esquiva, stagger, stance yaw). |
| `CharacterWeaponAttachmentController.cs` | Acopla todas as 23 armas e escudos 3D nas mãos (`RightHand`/`LeftHand`/`LeftForeArm`) e escolhe loadout por classe. |
| `CharacterVisualEquipmentController.cs` | Atualiza visual de equipamentos no personagem. |
| `CharacterActionProfileCatalog.cs` / `CharacterIdlePersonalityCatalog.cs` / `CharacterIdlePersonalityDriver.cs` | Perfis de animação e personalidade de Idle por personagem/classe. |
| `WeaponBladeAuraController.cs` / `WeaponSwingTrailController.cs` / `WeaponMotionStyleCatalog.cs` / `LavaBladeLook.cs` | Aura da lâmina (encantamento +2→+11), rastro de golpe e shader da Espada de Lava do Valerius. |
| `PetCompanionController.cs` | Pet companheiro seguindo o herói em Khar-Dûn e Nave-Mãe. |
| `DwarfBlacksmithLivingController.cs` | Animação viva do Anão Ferreiro (respiração, olhar, faíscas na bigorna). |
| `AAAVisualMaterialUpgrader.cs` | Upgrade automático de materiais PBR URP nos modelos instanciados. |
| `MonsterAnimationController.cs` / `MonsterWeaponRig.cs` / `MonsterWeaponCombat.cs` | Animação e armas 3D nas mãos dos monstros humanoides. |

---

## Frontend > Combate, Bosses & VFX

| Arquivo / Pasta | Para que serve |
| :--- | :--- |
| `Presentation/KharDunWorldCombatController*.cs` | Combate em tempo real em Khar-Dûn (ataque, skills, auto-combat, IA de inimigos, aggro, respawn, armas de monstros, parceria com Valerius, Boss Gênese). |
| `Presentation/KharDunCrabBossController.cs` + `Presentation/BossColosso/` + `Presentation/BossGenesis/` | Boss Colosso Caranguejo das Espadas (animações, ataques, pinças, raízes, arena). |
| `Presentation/VaelMora/VaelBossPresenter.cs` + `VaelBossHud.cs` + `VaelLines.cs` + `VaelVfx.cs` + `VaelMoraCrystalGuardianBoss.cs` | Boss **VAEL — O Mestre do Tempo** (HUD, 7 falas oficiais `VO_Vael_*`, câmera colossal, dilatação temporal, VFX). |
| `Presentation/VaelMora/AncestralTreeHud.cs` / `CosmicSerpentHud.cs` / `GlobKingHud.cs` | HUDs e apresentadores dos demais bosses de Vael-Mora (Gigante Árvore, Serpente Cósmica, Rei Glob). |
| `Presentation/AetherMagicArtEffect3DController*.cs` / `AetherStatusVfx3DController.cs` / `SkillWorldVfx.cs` / `PotionLiquidAuraController.cs` | VFX 3D de todas as habilidades, buffs persistentes e poções. |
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
| `Presentation/Audio/GameAudioManager.cs` | Gerenciador global de BGM, Rádio (27 trilhas), SFX e `AudioListener` persistente. |
| `Presentation/Audio/SfxEventRouter.cs` | Roteamento de SFX de golpes, passos, habilidades e Boss. |
| `Presentation/CutsceneVideoOverlayController.cs` | Player de vídeos/cutscenes (Abertura, Valerius, derrota do Boss) com botão Skip. |
| `Presentation/Input/` (`GameInputBindings`, `UIInputBlocker`, `GameplayUiRuntime`, `TutorialKeyLabelsBridge`) | Mapa de teclas com rebind, bloqueio de input com menus abertos e runtime de UI. |
| `Presentation/DesktopInputRouter.cs` | Roteamento unificado de teclado, mouse e controle (Xbox/PlayStation). |
| `Presentation/GameSettingsManager.cs` | Persistência local das configurações (gráficos, áudio, idioma, rebinds, flags de tutorial/dicas). |

---

## Frontend > Assets Visuais & Recursos

| Pasta | O que tem dentro |
| :--- | :--- |
| `Game/Assets/Resources/Models/Characters/Classes/` | Modelos `.fbx`, materiais `.mat` e texturas PBR 2K das 22 Classes Arcanas (`Class_00_Sucateiro.fbx` etc.). |
| `Game/Assets/Resources/Models/Characters/Legendaries/` | Modelos `.fbx` e texturas dos Heróis Lendários (`Legendary_02_ValeriusKorr.fbx` etc.). |
| `Game/Assets/Resources/Models/Weapons/` | 23 armas/escudos 3D calibrados + `Monsters/` (8 armas de monstros). |
| `Game/Assets/Resources/Models/VaelMora/` | Modelos 3D do mapa, mobs e 4 bosses de Vael-Mora. |
| `Game/Assets/Resources/Textures/UI/Portraits/` | Todos os retratos 2D de personagens (`Characters/`, `Cutout/`), Anão de Koor e Bosses (`portrait_boss_*`). |
| `Game/Assets/Resources/Textures/UI/` | Artes 2D da UI por tela (`Shop/`, `Equipment/`, `Attributes/`, `Radio/`, `Items/`, `Skills/`, `SpaceCombat/` — 15 ícones 512×512 AAA + 2 retículas HUD, `Loading/`, `Login/`, `Professions/`, etc.). |
| `Game/Assets/Resources/Shaders/` | Shaders URP de ambiente, UI (`UI_CosmicNeon.shader`, `UI_CelestialManaCursor.shader`), VFX (`VFX/VFX_SpaceThrusterPlume.shader`, `VFX/VFX_SpaceHexShield.shader`) e monstros. |
| `Game/Assets/StreamingAssets/Videos/` | Vídeos de abertura 1080p (PT-BR e EN) e cutscenes `.mp4`. |
| `Game/Assets/StreamingAssets/Audio/BGM/` | 27 faixas da Rádio Cósmica / BGM. |
| `BlenderSource/` | Arquivos fonte originais (`.glb`, `.blend`, concept arts, `ICONES PERSONAGENS - MONSTROS BOSS/`, scripts Python do Blender). |

---

# 2. BACKEND

Toda a lógica pura de jogo, dados, persistência, conta, servidor VPS e testes (`Game/Assets/Scripts/Backend/`, `Game/Assets/Scripts/Core/`, `Server/`).

---

## Backend > Sessão, Conta, Save & Voz (Cliente)

Pasta: `Game/Assets/Scripts/Backend/`
| Arquivo | Para que serve |
| :--- | :--- |
| `GameSession.cs` | Estado vivo completo do jogador (esquadrão, inventário, moedas, progresso, modo de jogo, ações de gameplay). |
| `SaveRepository.cs` / `VpsSaveSync.cs` | Gravação/leitura de saves locais (4 slots) e sincronização com a VPS. |
| `BackendEndpointConfig.cs` / `VpsHttpTransport.cs` / `VpsAccountApiClient.cs` / `VpsAccountBackend.cs` | Comunicação HTTP com a API do servidor VPS. |
| `IAccountAuth.cs` / `LocalAccountAuthProvider.cs` / `LocalAccountDatabaseService.cs` | Autenticação de conta (login/registro local e remoto). |
| `PersistentAuthSession.cs` / `LocalEncryptedAuthSessionStore.cs` / `AccountInputRules.cs` | Sessão persistente criptografada ("Manter conectado 30 dias") e validação de campos. |
| `PasswordRecoveryService.cs` | Fluxo cliente de recuperação de senha por código. |
| `VoiceLineService.cs` | Reprodução e síntese de falas/vozes (clipes locais + ElevenLabs via backend). |
| `PvPOnlineClient.cs` | Cliente de partidas PvP online. |
| `GemSaveManifestBuilder.cs` | Serialização/manifesto de gemas equipadas para o save. |

---

## Backend > Servidor API / VPS (Node.js + SQL)

Pasta: `Server/`
| Arquivo | Para que serve |
| :--- | :--- |
| `server.mjs` | Servidor HTTP/API principal (rotas de conta, save, gemas, voz, saúde). |
| `account_store.mjs` | Regras de cadastro, login, hash de senha e tokens de sessão. |
| `game_database.mjs` + `database_schema.sql` | Conexão e schema do banco de dados do jogo. |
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
| `JobAndProgressionSystem.cs` / `ProgressionBalanceCurve.cs` / `CombatEarlyGameBalanceSystem.cs` | Níveis, XP, curva de atributos e balanceamento. |
| `SkillTreeSystem.cs` / `ClassSkillBarAndCooldownSystem.cs` / `SkillHotbarBindings.cs` | Árvore de habilidades, evolução de skills e mapeamento da barra `1–8`. |
| `CombatPowerCalculator.cs` / `SpeedStatRules.cs` / `LevelGapRewardPolicy.cs` | Poder de combate, regras de Velocidade e regra de 2+ níveis sem XP/loot. |
| `KharDunCrabBossCombatSystem.cs` / `KharDunCrabGenesisMechanics.cs` / `GenesisRootsSkill.cs` | Lógica pura do Boss Colosso Caranguejo e da relíquia Raízes da Gênese. |
| `Core/Combat/FFXI/` | Motor de combate tático/tempo real, fórmulas de dano, Enmity, Skillchains, PartyRoster e Tier 119. |

---

## Backend > Core — Itens, Economia, Loja, Forja & Gemas

Pasta: `Game/Assets/Scripts/Core/Items/`
| Arquivo | Para que serve |
| :--- | :--- |
| `ItemCatalog.cs` / `SixTierEquipmentCatalog.cs` / `SixTierLootAndShopCatalog.cs` | Catálogo oficial de todos os itens, armas, armaduras, poções e materiais. |
| `InventorySystem.cs` / `EquipmentAndConsumableSystem.cs` / `PotionBuffSystem.cs` | Bolsa 10×8, peso, equipar/desequipar e efeitos de poções. |
| `ItemHoverComparisonEngine.cs` / `GearPassiveEffectsEngine.cs` | Motor de comparação de equipamentos no hover e passivas únicas. |
| `UniversalShopLogic.cs` / `ShopLayoutMath.cs` / `ShopText.cs` | Lógica universal de compra, venda, recompra e preços. |
| `BlacksmithEnchantAndDismantleSystem.cs` / `CraftingEngine.cs` / `KitchenCookingSystem.cs` | Evolução de armas (+0→+11), desmontagem, crafting e Sistema Unificado de Cozinha (Nave-Mãe & Base). |
| `GemSocketSystem.cs` / `GemSocketRules.cs` / `DestinyCrystalGems.cs` | Sistema de sockets de gemas e Cristais do Destino. |
| `TreasureChestSystem.cs` | Regras de drop de Baús Comuns e Super Baús 3×. |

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
| `Core/Story/KoorDwarfMerchantSystem.cs` / `MerchantAffinityRules.cs` | Regras e afinidade do Anão Mercador de Koor. |
| `Core/Story/CrewDialogueAndBanterCatalog.cs` / `MainStoryChroniclesSystem.cs` / `OpeningVideoCatalog.cs` | Falas da tripulação na Nave-Mãe, crônicas principais e catálogo dos vídeos de abertura. |

---

## Backend > Core — Vael-Mora, Monstros, Mundo & Cosmos

| Pasta / Arquivos | Para que serve |
| :--- | :--- |
| `Core/VaelMora/` (`VaelBossFight.cs`, `AncestralTreeFight.cs`, `CosmicSerpentFight.cs`, `GlobKingFight.cs`, `VaelMoraDialogueCatalog.cs`, `VaelMoraProgress.cs`, `Aquatic2DLocomotion.cs`, `TemplePendulumPuzzle.cs`) | Toda a lógica pura da Fase 2 (Vael-Mora): os 4 Bosses, tribunal da serpente, nado 2D, diálogos e progresso. |
| `Core/Monsters/` (`MonsterSystem.cs`, `MonsterWeaponCatalog.cs`, `EnemyPersistenceRules.cs`, `MonsterBestiaryCodex.cs`) | Catálogo de monstros, regra de persistência (sem leash), 8 armas de monstros e Bestiário. |
| `Core/Navigation/` (`WalkGridNavGraph.cs`, `EnemyCrowdSteering.cs`) | Pathfinding A* em grid e desvio de obstáculos/multidão. |
| `Core/World/` (`MotherShipInteriorGridData.cs`, `PlanetSurfaceGenerator.cs`, `WorldGrid3D.cs`) | Dados de grid da Nave-Mãe e geração de superfície planetária. |
| `Core/Cosmos/` (`StarGalaxySystem.cs`, `PlanetConquestSystem.cs`, `OrbitalFleetCombatSystem.cs`, `SpaceFlightPhysicsEngine.cs`, `MothershipLoadoutSystem.cs`) | Galáxia, conquista colonial de planetas, combate orbital, física espacial e equipamentos/skills/IA regenerativa da Nave-Mãe. |
| `Core/Base/` (`BaseUpgradeSystem.cs`, `ResourceMineSystem.cs`, `BarracksAndFleetSystem.cs`) | Evolução da Base, minas de recursos e frota. |
| `Core/Quests/` / `Core/Farming/` / `Core/PvP/` / `Core/TimeEvents/` / `Core/Dream/` / `Core/Security/` | Missões diárias/secundárias, fazenda, PvP, relógio galáctico, Mundo dos Sonhos e cofre de checkpoint. |

---

## Backend > Editor & Testes

| Pasta | Para que serve |
| :--- | :--- |
| `Game/Assets/Scripts/Editor/` | Builders de cena, importadores (`HeroModelAndAnimationImporter`, `AudioImportPostprocessor`), harnesses de captura e trava pré-build (`InteractableVisualBuildGate`). |
| `Game/Assets/Tests/EditMode/` | Suíte completa de testes unitários EditMode (combate, localização 7 idiomas, inventário, loja, party, bosses, trava visual 3D). |
| `Server/tests/` | Testes automatizados do servidor Node.js (contas, banco, segurança, gemas). |
