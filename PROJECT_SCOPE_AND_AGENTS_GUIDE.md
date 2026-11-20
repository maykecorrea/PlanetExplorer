# PLANET DISCOVER — Escopo Mestre do Projeto & Guia de Alinhamento Entre Agentes

> **LEITURA OBRIGATÓRIA PARA TODOS OS AGENTES:** Antes de criar, editar ou exportar qualquer script C#, cena Unity, modelo 3D no Blender, textura ou build WebGL, leia este documento para manter **100% de harmonia visual, arquitetônica e de código** em uma única linha de produção — sem sobrescrever o trabalho de outros agentes.

---

## 1. Visão do Jogo & Direção de Arte Única

- **Projeto:** **Planet Discover** — RPG Tático + Fazenda Cósmica + Conquista Planetária + Combate Orbital, rodando em **Unity 6 (`6000.3.28f1`)** com alvo **WebGL (Navegador)** e **Unity Editor**.
- **Direção de Arte Oficial:** **"Reciclagem Futurista com Elegância AAA"** (NUNCA visual sujo/"favela", NUNCA blocos 16×16 pixelados de chão, NUNCA modelos FBX brancos sem textura!).
  - **Paleta Arquitetônica:** Titânio Branco-Pérola Acetinado + Ouro Solar / Bio-Ouro Metálico + Gunmetal / Obsidiana Anodizada + Vidro Blindado Safira + Tecno-Cristal Ciano/Turquesa com brilho calibrado (sem estourar em borrão branco) + Madeira de Cedro Nobre e Basalto com veios cristalinos.
  - **Protagonista (Aguardando Escolha Final do Usuário):** Divindade Alienígena Mítica e Transcendental (rosto sereno e harmônico, **3º Olho anatômico real na testa** com orb esférico + pálpebras + contorno branco nos olhos + grafismos azuis místicos, **Cocar Cósmico sem os 2 penduricalhos pretos laterais** moldado na testa como tecido, **Armadura Castlevania Cyberpunk** multi-material, **Capa Esfarrapada com o Símbolo de Ouros Dourado `♦`** e **Calça + Botas Altas Van Helsing Cyberpunk**).

---

## 2. Ambiente, Ferramentas & Restrições de Hardware (NÃO QUEBRAR!)

| Recurso | Caminho / Regra Obrigatória |
| :--- | :--- |
| **Disco de Trabalho** | **SEMPRE usar `Z:\Planet Discover\`**. Nunca gravar assets pesados, `.blend` ou texturas em `C:\`. |
| **CPU do Host** | Intel Core 2 Quad Q9650 (máximo SSE4.1). **NÃO usar Blender 4.x** (exige AVX2). Usar exclusivamente **`Z:\Planet Discover\Blender\blender-3.3.21-windows-x64\blender.exe`**. |
| **Unity Editor** | **`Z:\Planet Discover\6000.3.28f1\Editor\Unity.exe`** (Projeto em `Z:\Planet Discover\Game`). |
| **Servidor WebGL Local** | `node Z:\Planet Discover\Game\serve_webgl.mjs` servindo `Z:\Planet Discover\Game\Builds\WebGL` em **`http://localhost:4174`** (`Cache-Control: no-store`). |
| **Comando de Testes EditMode** | `"Z:\Planet Discover\6000.3.28f1\Editor\Unity.exe" -batchmode -nographics -runTests -testPlatform EditMode -projectPath "Z:\Planet Discover\Game" -testResults "Z:\Planet Discover\Game\TestResults.xml" -logFile "Z:\Planet Discover\Game\unity_tests.log"` |
| **Comando de Build WebGL** | `"Z:\Planet Discover\6000.3.28f1\Editor\Unity.exe" -batchmode -nographics -quit -projectPath "Z:\Planet Discover\Game" -executeMethod PlanetDiscover.Editor.PlanetDiscoverSceneBuilder.BuildWebGLBatch -logFile "Z:\Planet Discover\Game\unity_webgl.log"` |
| **Regra de Concorrência Unity** | **Nunca** rodar 2 instâncias de `Unity.exe` ao mesmo tempo no projeto (`Temp\UnityLockfile`). Verifique `Get-Process -Name Unity` antes de disparar testes ou build. |
| **Orçamento WebGL** | Texturas PBR de cenário/prédios: **1024×1024 Albedo + 512×512 Normal Map**. Animações do herói: **sem malha duplicada (`< 700 KB` por clipe)**. |

---

## 3. Mapa de Pastas & Arquivos-Fonte (Single Source of Truth)

### A) Fontes Blender (`Z:\Planet Discover\BlenderSource\`)
- `Assets\`: arquivos `.blend` mestres de todas as construções, props, nave-mãe, coletores e `cosmic_cocar_headpiece.blend`.
- `Characters\`: `.fbx` brutos de animações do Mixamo e `Hero_Male_Base.blend`.
- `pets\`: `.glb` originais dos 4 pets (`partoralemao.glb`, `pug.glb`, `roundrover.glb`, `spacesgip.glb`).
- `Textures\` e `Textures\news\`: texturas fotográficas 4K originais (fonte para gerar os PBRs 1024×1024 da Unity).
- `Scripts\`: scripts Python do Blender 3.3 que geram, texturizam e exportam todos os assets.

### B) Projeto Unity (`Z:\Planet Discover\Game\Assets\`)
- **`Resources\Textures\PBR\`**: **27 texturas Albedo 1024×1024 + 25 Normal Maps tangentes 512×512** (terreno, metais, madeira, pedra, cristais, árvores, céus) importadas automaticamente pelo `AAAPbrTextureImportPostprocessor.cs`.
- **`Resources\HD2D_PBRNormalTemplate.mat`**: material template URP Lit com `_NORMALMAP` e `_EMISSION` ativos — **OBRIGATÓRIO manter** para impedir Shader Variant Stripping no WebGL.
- **`Resources\Models\Buildings\`**:
  - `base_hub.fbx` e `mothership_hq_landed.fbx` — **Quartel General Central / Casa do Personagem** (Nave-Mãe pousada Tecno-Crystal Cyberpunk).
  - `mothership_droplet_flight.fbx` — **Nave-Mãe em Voo** (Grande Gota d'Água Robótica Orgânica).
  - `starship_pad.fbx` — **Prédio 3D do Hangar das Naves** + Nave dos Exilados.
  - `planetary_mine.fbx` — **Mina Planetária** com vagão animado separado (`Mine_DynamicCart_Body`, `Mine_DynamicCart_OreLoad`, `Mine_DynamicExhaustFan`, `Mine_DynamicCranePulley`).
  - `starship_factory.fbx` e `barracks_factory.fbx` — **Fábrica de Naves** (`Factory_DynamicAssemblyRing`, `Factory_DynamicWelderArm_Left/Right`, `Factory_DynamicPrototypeShip`).
  - `barn_building.fbx` — **Celeiro Cósmico**.
  - `hangar_building.fbx` / `_lv2.fbx` / `_lv3.fbx` — **Hangar de Frota Orbital**.
- **`Resources\Models\Props\`**:
  - `ore_pile_unit.fbx` — bloco único empilhável em pirâmide (`1 ➔ 5 ➔ 14` blocos) conforme a Mina despeja minério.
  - `resource_source_metals.fbx` e `resource_source_organics.fbx` — as 2 fontes naturais de recursos com partes móveis.
  - `collector_concept_01_spider_rover.fbx` — **Coletor Aracnídeo Gravitacional Mk2** com `Collector_DynamicMagneticSphere`.
  - `tree.fbx` e `CrystalCluster.fbx`.
- **`Resources\Models\Pets\`** e **`Resources\Textures\Pets\`**:
  - `pet_partoralemao.fbx`, `pet_pug.fbx` (Legacy Animation com 7 clipes: `Idle`, `Walk`, `Run`, `Sniff`, `Idle2`, `Eat`, `Jump`), `pet_roundrover.fbx` (4 rodas separadas `Wheel_1..4`), `pet_spacesgip.fbx` (Nave-Abelha) + seus `*_atlas.png`.
- **`Resources\Animations\Hero\`**: **188 arquivos `.fbx` leves** de animações Humanoid otimizadas para WebGL.

---

## 4. Arquitetura dos Sistemas Ativos na Unity (Regras & Invariantes)

| Sistema | Scripts Principais | Regras Críticas (NÃO Quebrar!) |
| :--- | :--- | :--- |
| **Upgrade Gráfico AAA PBR** | `AAAVisualMaterialUpgrader.cs`, `AAAPbrTextureImportPostprocessor.cs`, `HD2DEnvironmentController.cs`, `PlanetDiscoverSceneBuilder.cs` | Toda construção/prop instanciado passa por `AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(...)` (exceto `HeroPlayer`). Chão usa PBR 1024×1024 + Normal Map sem emendas (`1.004f * TileScale` + `_BaseMap_ST` contínuo). `DepthOfField` **desligado** para nitidez total; `Bloom` calibrado (`threshold=1.12`, `intensity=0.28`). `SMAA High` + `MSAA 4x`. |
| **Prédios Vivos & Pilha da Mina** | `BaseBuildingMotionAndPileController.cs` | Anima automaticamente o ciclo de 5 fases do vagão da mina (`EnterEmpty ➔ MiningInside ➔ ExitFull ➔ RollAndDump +68° ➔ ResetToIdle`), empilhando `ore_pile_unit` em pirâmide (até 14 un.), além do anel/braços da fábrica e núcleos das fontes. |
| **Nave-Mãe (Conquista) & Coletores Gravitacionais** | `MothershipLandingAndGravityCollectorController.cs` | Tecla **`L`** na exploração ativa o voo da Gota d'Água seguindo o cursor; clique esquerdo (ou `L`) confirma o pouso ➔ desce ➔ fumaça multi-colorida + 6 raios elétricos + flash de luz ➔ fade-in suave do Quartel General Central. Mantém **1 Coletor Aracnídeo dedicado por fonte** (Mina, Metais, Orgânicos) levando a **Esfera Magnética** até a Casa Central (`base_hub`). |
| **Pets Companheiros (1 por vez + Status Passivos)** | `PetCompanionController.cs`, `PetModelImportPostprocessor.cs`, `ItemCatalog.cs`, `EquipmentAndConsumableSystem.cs`, `JobAndProgressionSystem.cs` | **Regra absoluta:** **apenas 1 Pet ativo por vez**, equipado como item no slot **`EquipmentSlot.Pet` ("Pet Companheiro")** na Ficha do Personagem (`C`). Cada pet concede **status passivos** somados automaticamente em `CombatUnitState.EnumerateEquippedItemIds()` e anda 24h pelo rastro do herói (com animações nos cães, 4 rodas + farol noturno no Rover e voo pairado + luz noturna na Nave-Abelha). |
| **Movimentos do Herói (360º + 41 Estados)** | `HeroAnimationController.cs`, `HeroModelAndAnimationImporter.cs`, `GameBootstrapController.cs` | Movimentação livre 360º na exploração (`Running` ➔ `masculinocorreepara` ➔ `parado` ➔ `dançaafk3sec`), grade tática no combate. Instância do herói **persiste** entre `Rebuild()` para não reiniciar o `PlayableGraph`. |
| **Hangar & Combate Orbital** | `HangarLaunchAndThrusterController.cs`, `OrbitalCombatRenderer.cs` | Sempre usar `SafeDestroy(...)` (nunca `Destroy(...)` cru) em qualquer código chamado durante `Rebuild()` ou testes EditMode! |

---

## 5. Status Atual & Pendências (Coordenação de Handoff)

- **Testes EditMode:** **`23/24` passando** (todos os testes de coletores, nave-mãe, pets e gameplay passando; 1 falha pré-existente em `RealWorld24hClock_AndPlanetaryDayNightPhases_SyncAccurately`).
- **Build WebGL (`Builds\WebGL\`):** **SINCRONIZADO (`2026-11-20 11:23`, `ExitCode=0`, `CodeOptimization=buildtimes`)** — `FarmHotbar` antiga deletada, `HudHeaderBar` AAA renderizada acima dos demais painéis com `index.html` responsivo `100vw × 100vh` sem barras de rolagem, além de todas as entregas anteriores (Protagonistas **V5.2**, Menu Engrenagem Azul + 7 Idiomas, Coletores Aracnídeos, Pets, VFX 3D dos 25 Status Effects e Void Knight AAA). Servidor local ativo em `http://localhost:4174`.
- **Pendências abertas para os próximos passos:**
  1. **Integração dos assets do Google Flow:** Assim que o usuário salvar retratos/cartas/vídeos em `FlowAssets/`, conectar na UI e cutscenes.
  2. **Modelos `.glb` externos (se gerados pelo usuário):** Caso o usuário baixe um `.glb` em `BlenderSource/Characters/`, riggar no esqueleto Mixamo 78 ossos no Blender 3.3.21 e exportar para Unity.

---

## 6. Protocolo para Outros Agentes (Checklist Antes de Editar)

1. **Leia este arquivo primeiro** e verifique a seção **5 (Status Atual)** e **7 (Log de Alterações)** antes de modificar `PlanetSurfaceRenderer.cs`, `GameBootstrapController.cs`, `GameSession.cs` ou `ItemCatalog.cs`.
2. **Nunca remova ou desfaça** chamadas de outros sistemas no `PlanetSurfaceRenderer.cs` (mantenha `_hangarController`, `_mothershipController`, `_petController` e `AAAVisualMaterialUpgrader` sempre ligados).
3. **Sempre use `SafeDestroy`** em vez de `Destroy` em métodos que podem rodar em EditMode.
4. **Rode os testes EditMode** após alterações C# (meta: `100%` passando, `0` erros de compilação).
5. **Atualize a seção 7 abaixo** com data, o que alterou e se o build WebGL está sincronizado ou precisa de rebuild.

---

## 7. Log de Sincronização Entre Agentes

| Data | Escopo / Entrega | Arquivos Principais | EditMode | WebGL Sync |
| :--- | :--- | :--- | :--- | :--- |
| 2026-11-18 20:46 | Upgrade AAA PBR (27 Albedos 1024px + 25 Normal Maps + 12 construções High-Res + chão contínuo sem frestas + Nave-Mãe Gota d'Água + 3 Coletores Gravitacionais) | `AAAVisualMaterialUpgrader.cs`, `AAAPbrTextureImportPostprocessor.cs`, `MothershipLandingAndGravityCollectorController.cs`, `PlanetSurfaceRenderer.cs`, `HD2DEnvironmentController.cs`, `PlanetDiscoverSceneBuilder.cs` | 21/21 | Sim (20:46) |
| 2026-11-18 23:08 | Sistema de Pets Companheiros (**1 por vez** no slot `EquipmentSlot.Pet`, status passivos nos 4 pets, movimento 24h pelo rastro do herói, animações nos cães, 4 rodas + farol no Rover, voo pairado na Nave-Abelha) + fix `SafeDestroy` no Hangar | `PetCompanionController.cs`, `PetModelImportPostprocessor.cs`, `ItemCatalog.cs`, `EquipmentAndConsumableSystem.cs`, `JobAndProgressionSystem.cs`, `GameSession.cs`, `PlanetSurfaceRenderer.cs`, `HangarLaunchAndThrusterController.cs`, `PlanetDiscoverCoreTests.cs` | **23/23** | Pendente rebuild |
| 2026-11-19 08:52 | Criação do Documento Mestre de Escopo & Alinhamento Multi-Agente | `PROJECT_SCOPE_AND_AGENTS_GUIDE.md`, `AGENTS.md` | 23/23 | — |
| 2026-11-19 14:42 | Header Bar AAA (Backend `HudHeaderSnapshot` + 6 ícones 3D renderizados do `Ultimate RPG Items Bundle-zip` no Blender + Vida/Mana em `%` com tooltip hover de total absoluto + efeitos CSS-like de fluidez/shimmer/glow + 3 Recursos com ícones 3D) | `GameSession.cs`, `HudHeaderBar.cs`, `render_hud_rpg_icons.py`, `Resources/Textures/HUD/icon_*.png`, `PlanetDiscoverCoreTests.cs` | 24/25 (relógio pré-existente por data hardcoded `2026-11-18`) | Pendente rebuild |
| 2026-11-19 14:32 | Coletor Aracnídeo Articulado AAA no Blender 3.3.21 (4 patas com pivôs reais `Hip` + `Knee` ancorados no solo `Z=0`) + caminhada diagonal aracnídea, ancoragem real no terreno e mira ativa ("visar" fonte e QG) em Unity | `build_articulated_spider_collector.py`, `collector_concept_01_spider_rover.blend/.fbx`, `MothershipLandingAndGravityCollectorController.cs` | 23/24 (coletores 100%) | Pendente rebuild |
| 2026-11-19 14:38 | Botão de Configurações com Engrenagem Azul no canto direito do HUD + Modal Completo de Configurações (Som: Música/Efeitos 0%–100%; Gráficos: Sombras ON/OFF, Super HD ON/OFF, Resolução Alta/Média/Baixa; 7 Idiomas: EN, BR, PT, CH, FR, AL, AR UAE) com persistência em `PlayerPrefs` | `GameSettingsManager.cs`, `HudHeaderBar.cs` | 23/24 (HUD/Settings 100%) | Pendente rebuild |
| 2026-11-19 15:24 | Backend completo "Crônicas do Éter Partido": 25 Status Effects (9 Buffs + 16 Debuffs com VFX 3D), 22 Classes Arcanas (Arcanos 0–XXI), 9 Arquétipos Lendários, atributos `Bravery`/`Faith`/`EffectiveFaith`, regras em `AetherStatusRules` + `TacticalCombatEngine` (Protect/Shell/Haste/Slow/Stop/Petrify/Sleep/Immobilize/Disable/Regen/Poison/Doom/Reraise/Undead) + API REST Node.js `/api/codex/*` | `AetherChroniclesCatalog.cs`, `JobAndProgressionSystem.cs`, `TacticalCombatEngine.cs`, `aether_codex.mjs`, `server.mjs` | 23/24 (Combat/Codex 100%) | Pendente rebuild |
| 2026-11-19 15:53 | Integração ElevenLabs Voice Synthesis no Backend: chave protegida em `Server/.env` (`.gitignore`), 6 perfis de voz verificados (56 vozes ativas), cache MP3 em disco, rotas REST `/api/voice/profiles`, `/api/voice/voices` e `/api/voice/speak`, e cliente Unity `VoiceLineService.cs` | `Server/.env`, `Server/.gitignore`, `Server/elevenlabs_voice.mjs`, `Server/server.mjs`, `Game/Assets/Scripts/Backend/VoiceLineService.cs` | — | Pendente rebuild |
| 2026-11-19 16:15 | Personagem 3D **Cavaleiro do Vazio (Void Knight AAA)** modelado sobre o rig Mixamo (`Hero_Male_Deity_AAA.blend` / `Ch05`) com armadura completa de obsidiana + frisos prata-titânio + veios carmesim emissivos + Espada Longa do Vazio separada e render de estúdio | `build_void_knight_aaa.py`, `Void_Knight_AAA.blend`, `Resources/Models/Characters/Void_Knight_AAA.fbx`, `Resources/Models/Weapons/void_greatsword.fbx`, `void_knight_turnaround.png` | — | Pendente rebuild |
| 2026-11-19 19:18 | **Cavaleiro do Vazio v4 AAA**: placas orgânicas curvadas em `bmesh` abraçando a anatomia do `Ch05` com friso prata-titânio integrado na borda + 4 texturas 4K PBR do Flow (`download2`) + Espada Longa do Vazio forjada em peça única losangular (sem lâminas sobrando) + turnaround 3 vistas (Frente/Perfil/Costas/Espada) validado também em deformação de corrida Mixamo | `build_void_knight_aaa.py`, `Void_Knight_AAA.blend`, `Resources/Models/Characters/Void_Knight_AAA.fbx`, `Resources/Models/Weapons/void_greatsword.fbx`, `void_knight_aaa_v4_sheet.png` | — | Pendente rebuild |
| 2026-11-19 19:30 | **Cavaleiro do Vazio v5 AAA (Silhueta Atlética V-Taper)**: corpo base `Ch05` esculpido nos vértices (cintura `-22%` / abdômen `-30%`, quadril e coxas mais esguios mantendo 100% os pesos Mixamo), elmo `-10%` (proporção 8 cabeças), 5 chevrons abdominais 100% simétricos sem vazamento de barriga e Espada Longa do Vazio mantida intacta | `build_void_knight_aaa.py`, `Void_Knight_AAA.blend`, `Resources/Models/Characters/Void_Knight_AAA.fbx`, `Resources/Models/Weapons/void_greatsword.fbx`, `void_knight_aaa_v5_sheet.png` | — | Pendente rebuild |
| 2026-11-19 19:41 | **Cavaleiro do Vazio v6 AAA (Fit Milimétrico Final)**: coxas frontais 100% blindadas (220° medidas direto nos vértices do `Ch05` + veios carmesim diagonais), armadura dorsal + lombar completa nas costas (8 chevrons na coluna + veios nas omoplatas) e couraça dos pés/botas alinhada no eixo e contorno exato dos pés reais do `Ch05` | `build_void_knight_aaa.py`, `Void_Knight_AAA.blend`, `Resources/Models/Characters/Void_Knight_AAA.fbx`, `Resources/Models/Weapons/void_greatsword.fbx`, `void_knight_aaa_v6_sheet.png` | — | Pendente rebuild |
| 2026-11-19 19:48 | **Cavaleiro do Vazio v7 AAA (Blindagem 360° Completa)**: adicionada placa frontal pélvica em V (`VK_PelvisFrontGuard`), placa traseira pélvica (`VK_PelvisRearGuard`), placas traseiras articuladas nas coxas (`VK_ThighRearPlate`), grevas fechadas 360° nas panturrilhas e couraça traseira de calcanhar (`VK_HeelArmor`) — 100% fechado sem vãos em todas as vistas | `build_void_knight_aaa.py`, `Void_Knight_AAA.blend`, `Resources/Models/Characters/Void_Knight_AAA.fbx`, `Resources/Models/Weapons/void_greatsword.fbx`, `void_knight_aaa_v7_sheet.png` | — | Pendente rebuild |
| 2026-11-20 10:09 | **Deploy Online na VPS (`167.172.205.195`)**: Build WebGL recompilado (`ExitCode=0`) e publicado em `/opt/planet-discover/webgl` (PM2 `planet-discover-webgl`, porta `4174`) + Backend Node.js (PvP, Codex, Cloud Save, ElevenLabs Voice) publicado em `/opt/planet-discover/server` (PM2 `planet-discover-api`, porta `4180`, UFW liberado) | `Server/server.mjs`, `Builds/WebGL/*`, `/opt/planet-discover/*` | — | **Sim (VPS 10:09)** |
| 2026-11-20 10:42 | Regra de dança AFK alterada de `3.0s` para **`15.0s`** (`AfkDanceThresholdSeconds = 15.0f`) + testes unitários atualizados | `HeroAnimationController.cs`, `PlanetDiscoverCoreTests.cs` | Pendente | Pendente rebuild |
| 2026-11-20 14:47 | **Backend Bruto Combate FFXI (Fases 1–5)**: Delay/Haste 80% + TP `0–3000`, Fórmulas `fSTR`/`cRatio`/`pDIF`/`MAB vs MDB`, Weapon Skills (`WSC`/`fTP`), Skillchains Lv. 1–4 (`Light`/`Darkness`/`Radiance`/`Umbra`) + Magic Burst 10s, Enmity (`CE 30k + VE 30k = TE 60k`, `-60 VE/s`), GearSwap (`Idle`/`TP`/`WS`/`Precast 80%`/`Midcast`), Progressão `1–119` + Classes `1–100` + 22 Supremas Divindades (bloqueado nos 9 Lendários) + Motor RT com IAs Trusts (`Tank`/`Healer`/`Support`/`DD`/`MagicBurster`) | `Core/Combat/FFXI/*.cs` (7 módulos), `FFXICombatSystemTests.cs` | **6/6 FFXI (100%)** | Pendente rebuild |
| 2026-11-19 15:42 | Sistema VFX 3D Persistente dos 25 Status Effects (9 Buffs + 16 Debuffs) integrado às unidades em combate na Unity (URP/WebGL safe) | `AetherStatusVfx3DController.cs`, `PlanetSurfaceRenderer.cs` | 23/24 | Pendente rebuild |
| 2026-11-19 16:10 | Reconstrução 3D AAA dos Protagonistas **Masculino** (`Hero_Male_Base.fbx`, 2.99 MB) e **Feminino** (`Hero_Female_Base.fbx`, 2.98 MB) no Blender 3.3.21 a partir dos turnarounds do Flow (armadura conformada skinnada no esqueleto Mixamo 78 ossos, cabeça anatômica feminina real, cocar contínuo com 10 penas ciano sem penduricalhos, 3º olho, capa esfarrapada com Ouros Dourado ♦, botas Van Helsing) + seletor Masculino/Feminino ao vivo nas Configurações | `build_reconstructed_male_and_female_heroes.py`, `Hero_Male_Base.fbx`, `Hero_Female_Base.fbx`, `HeroModelAndAnimationImporter.cs`, `GameSettingsManager.cs`, `PlanetSurfaceRenderer.cs`, `HudHeaderBar.cs` | 23/24 (Humanoid + 188 anims OK) | Pendente rebuild |
| 2026-11-19 16:51 | **V3.1 Masterpiece** dos Protagonistas Masculino e Feminino: **Máscaras Cyberpunk Futuristas Primitivas** (sem rosto humano, com 2 visores + 3º Olho cristalino), **10 texturas PBR reais do Google Flow** convertidas em Albedo 1024×1024 + Normal Map tangente 512×512 (`Textures/HeroPBR/`), 10 penas de cristal ciano separadas em leque, colarinho em V, ombreiras curvas em 3 camadas, cinturão diagonal + tassets em escudo, botas Van Helsing com fivelas e capa com dobras reais + Ouros Dourado ♦ | `build_v3_masked_aaa_heroes.py`, `Hero_Male_Base.fbx`, `Hero_Female_Base.fbx`, `Textures/HeroPBR/*` | 23/24 (0 erros, Humanoid OK) | Pendente rebuild |
| 2026-11-19 17:10 | **V5.1 Full-Body AAA Masterpiece** dos Protagonistas Masculino e Feminino: correção de UVs em espaço mundo (`Ch05` 0.01x), 3º Olho 100% reto e simétrico, emissão cristalina preservando facetas, armadura completa esculpida parametricamente (peitoral envolvente + frisos contínuos Ouro Solar + costelas em V + placas oblíquas sobre cota hexagonal + ombreiras aladas 3 camadas + braceletes com barbatana + manoplas articuladas + tassets largos + botas aço gunmetal escovado com tiras/fivelas + capa carvão fosca franzida sob as ombreiras + Ouros ♦) | `build_v5_aaa_fullbody_heroes.py`, `Hero_Male_Base.fbx`, `Hero_Female_Base.fbx` | 23/24 (Humanoid OK) | Pendente rebuild |
| 2026-11-19 19:46 | **V5.2 Fix Axilas/Gola + Sync PBR URP Lit + Build WebGL Completo**: removidos vértices residuais do pescoço (`Z > 1.525`) e trocado recuo seco por falloff radial + 6 passes Laplacian nas axilas ("subaco") sem clipping; criado `HeroModelAndAnimationImporter.SyncHeroV5RigAndPbrMaterials()` (24 materiais `Mat_V5_*` vinculados a `HeroPBR/*_albedo.png` + `*_normal.png` como `NormalMap` real); limpos caches de rig antigos dos `.fbx.meta` (`0` Rig Errors); build WebGL concluído (`ExitCode=0`, `WebGL.data` 90.69 MB) e servido localmente em `http://localhost:4174` | `build_v5_aaa_fullbody_heroes.py`, `Hero_Male_Base.fbx`, `Hero_Female_Base.fbx`, `HeroModelAndAnimationImporter.cs`, `PlanetDiscoverSceneBuilder.cs`, `serve_webgl.py`, `Builds/WebGL/*` | 23/24 (`0` Rig Errors) | **Sim (19:46)** |
| 2026-11-20 11:23 | **Remoção da `FarmHotbar` antiga + Header AAA no Topo + WebGL Fullscreen Responsivo**: deletada barra inferior (`1. Arar`..`Dormir`), `HudHeaderBar` movida para frente da hierarquia do Canvas, `BuildWebGLBatch` ajustado para `CodeOptimization=buildtimes` + patch automático `100vw × 100vh` sem scrollbars em `Builds/WebGL/index.html` + prompts Cósmico-Mágicos AAA (20 classes + 9 lendários + Príncipe de ANU + Cronomante sem anéis) | `GameHUDController.cs`, `PlanetDiscoverSceneBuilder.cs`, `Builds/WebGL/*`, `FLOW_PROMPTS_CLASSES_3D_TURNAROUNDS.md` | 23/24 (`0` erros) | **Sim (11:23)** |
| 2026-11-20 14:46 | **Auto-Rig V2 Zero-Tear de 18 Classes Arcanas 3D (`Mixamo 78 Ossos`)**: após teste real em pose de corrida identificar rasgos em costuras UV, `batch_rig_arcana_classes.py` foi atualizado para **Pré-Solda (`remove_doubles`) antes do `Decimate`** (`~22k` tris / `~10.8k` verts soldados / `1.17–1.23 MB` cada) + **Skinning Anatômico Contínuo** por distância de segmento dos 22 ossos principais Mixamo; **18/18 reprocessadas com 0 falhas** e deformação em corrida validada visualmente sem rasgos | `batch_rig_arcana_classes.py`, `Resources/Models/Characters/Classes/Class_*.fbx`, `HeroModelAndAnimationImporter.cs` | 18/18 V2 Zero-Tear OK | Pendente rebuild WebGL |
