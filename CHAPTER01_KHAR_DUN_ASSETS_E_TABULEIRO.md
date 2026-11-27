# CAPÍTULO I — KHAR-DÛN (TERRA DE VALERIUS KORR)
## Lógica Jogável, Tabuleiros 3D (Mapa 1 & Mapa 2) e Lista Completa de Assets

---

## 1. Fluxo Completo Implementado no Motor (Mapa 1 → Mapa 2)

Toda a lógica da 1ª Fase está implementada em:
- **Lógica Pura & Estados:** [Chapter01KharDunLogic.cs](file:///d:/Planet%20Discover/Game/Assets/Scripts/Core/Story/Chapter01KharDunLogic.cs)
- **Integração na Sessão & Progressão (Lvl 2 / Lvl 3 / Recrutamento / Puzzle):** [GameSession.cs](file:///d:/Planet%20Discover/Game/Assets/Scripts/Backend/GameSession.cs)
- **Tabuleiros 3D, Sockets & Puzzle Interativo:** [Chapter01KharDunSceneController.cs](file:///d:/Planet%20Discover/Game/Assets/Scripts/Presentation/Chapter01KharDunSceneController.cs)
- **Controles, Diálogos com Voz & Câmera:** [GameBootstrapController.cs](file:///d:/Planet%20Discover/Game/Assets/Scripts/Presentation/GameBootstrapController.cs) e [ExclusiveUISuiteController.cs](file:///d:/Planet%20Discover/Game/Assets/Scripts/Presentation/UI/ExclusiveUISuiteController.cs) (`⚔️ CAPÍTULO 1 — KHAR-DÛN (MAPA 1 & 2)`)

### Sequência Jogável
1. **MAPA 1 — Superfície de Khar-Dûn (`chapter01_map1_khardun_surface.fbx`):**
   - Herói sai da nave acidentada (`Socket_HeroSpawn_CrashExit`) e diz a fala padrão de abertura (*"Foi difícil sobreviver, mas graças ao Senhor do Destino eu consegui. Sou grato pela oportunidade de recuperar o legado de toda uma eternidade."*).
   - Avança ao Norte pela trilha de destroços (`Socket_Wreckage_01..08`).
   - **1ª Batalha (Tutorial — `Socket_Battle1_Trigger`):** **3 batedores fracos** saqueando escombros. Ao vencer, o herói **sobe automaticamente para o Nível 2**.
   - Avança mais ao Norte pela trilha.
   - **2ª Batalha (`Socket_Battle2_Trigger`):** **4 batedores bem mais fortes** (somando os **7 batedores** citados na fala canônica de Valerius Korr!). Ao vencer, o herói **sobe automaticamente para o Nível 3**.
   - **Entrada da Caverna (`Socket_ValeriusKorr_Gate`):** Valerius Korr está parado/meditando na porta. Dispara o gancho de vídeo (`video_valerius_korr_meditation`) + diálogo completo → **Valerius Korr entra na party** e o Portal da Caverna abre (`Socket_CaveEntrance_Portal`).
2. **MAPA 2 — Caverna Subterrânea (`chapter01_map2_khardun_cavern.fbx`):**
   - Herói entra no topo da **escadaria iluminada** (`Socket_Map2_HeroSpawn`, altura `+2.80m`) em ambiente escuro cinematográfico e desce até a **clareira redonda** (`0.45m`).
   - O **abismo está sem ponte** (bloqueia fisicamente a travessia); do outro lado gira o **Fragmento 1 — Cristal da Matéria** (`Socket_Fragment1_Altar`).
   - **Puzzle dos 4 Pilares de Luz (`Socket_Pillar_01_Right` .. `Socket_Pillar_04_Left`):**
     - No chão (`Socket_FloorInscription_Clue`) está gravada a pista dos 4 símbolos lidos **DA DIREITA PARA A ESQUERDA**: **`C` (Arco) → `◇` (Prisma) → `↑` (Seta) → `⟁` (`C` Mastigado)**.
     - Cada pilar tem **4 lados**; aperte **`E`** perto do pilar para girar 90° e aperte **`F`** no Pedestal Central (`Socket_PuzzleConfirm_Pedestal`) para validar.
     - **Se errar a ordem:** **3 Monstros de Pedra caem do teto** (`Socket_StoneMonster_Drop_01..03`) e iniciam combate! Ao vencê-los, o jogador volta para tentar novamente.
     - **Se acertar a ordem:** a **Ponte de Luz** (`Socket_LightBridge`) se materializa sobre o abismo → jogador atravessa e coleta o **Fragmento 1 (Cristal da Matéria)**!

---

## 2. Tabuleiros 3D Criados no Blender 3.3.21 LTS

Gerados por [build_chapter01_khardun_maps.py](file:///d:/Planet%20Discover/BlenderSource/Scripts/build_chapter01_khardun_maps.py) com manifesto completo de coordenadas em [chapter01_khardun_sockets_manifest.json](file:///d:/Planet%20Discover/BlenderSource/Assets/chapter01_khardun_sockets_manifest.json):

| Mapa | Arquivo `.blend` | Arquivo `.fbx` na Unity | Sockets & Âncoras |
| :--- | :--- | :--- | :--- |
| **Mapa 1 — Superfície de Khar-Dûn** | `BlenderSource/Assets/chapter01_map1_khardun_surface.blend` | `Game/Assets/Resources/Models/Environment/chapter01_map1_khardun_surface.fbx` | **56** (`23` Sockets de gameplay/assets + `33` Âncoras `CENARIO`) |
| **Mapa 2 — Caverna Subterrânea** | `BlenderSource/Assets/chapter01_map2_khardun_cavern.blend` | `Game/Assets/Resources/Models/Environment/chapter01_map2_khardun_cavern.fbx` | **48** (`17` Sockets de puzzle/luz/altar + `31` Âncoras `CENARIO`) |

---

## 3. Assets da Pasta `BlenderSource/CENARIO` — O que JÁ FOI USADO

Todos os 15 modelos de `BlenderSource/CENARIO` já estavam convertidos em `Game/Assets/Resources/Models/Stage01Props/`. Usamos automaticamente os **11 modelos que combinam com o bioma árido/ferroso e subterrâneo de Khar-Dûn**:

| Arquivo em `BlenderSource/CENARIO` | FBX na Unity | Onde foi encaixado automaticamente |
| :--- | :--- | :--- |
| `pedra.glb` | `prop_basalt_boulder.fbx` | **Mapa 1** (`Anchor_CENARIO_Rock_01..14`, bordas da trilha/cânion) + **Mapa 2** (`Anchor_CENARIO_CaveRock_01..12`, paredes da clareira) |
| `PEDRA-LARANJA.glb` até `PEDRA-LARANJA-6.glb` (6 modelos) | `prop_orange_crystal_01..06.fbx` | **Mapa 1** (`Anchor_CENARIO_OrangeCrystal_01..12`) + **Mapa 2** (`Anchor_CENARIO_CaveCrystal_01..10`) |
| `arvore morta.glb` | `prop_tree_ancient_dead.fbx` | **Mapa 1** (`Anchor_CENARIO_DeadTree_01..06`, vegetação seca de Khar-Dûn) |
| `cogumelo.glb` e `cogumelo2.glb` (2 modelos) | `prop_mushroom_bio_01..02.fbx` | **Mapa 2** (`Anchor_CENARIO_CaveMushroom_01..08`, cogumelos bioluminescentes da caverna escura!) |
| `plataforma-CYBERPUNK.glb` | `prop_cyberpunk_platform.fbx` | **Mapa 1** (`Anchor_CENARIO_Platform_01`, base de checkpoint) + **Mapa 2** (`Anchor_CENARIO_AltarPlatform`, base do altar do Cristal da Matéria!) |

> **Não usados em Khar-Dûn (reservados para planetas verdes/exuberantes):** `arvore.glb`, `ARVORE2.glb`, `flor.glb`, `flor2.glb` — ficam intactos para Terra Nova / Selva de Vyr / Vael-Mora.

---

## 4. Assets de Outras Pastas do Projeto Já Reaproveitados

- **Herói Principal:** `Resources/Models/Characters/Hero_Male_Base.fbx` / `Hero_Female_Base.fbx` (rigados + 188 animações)
- **Valerius Korr na Entrada da Caverna:** `Resources/Models/Characters/Legendaries/Legendary_02_ValeriusKorr.fbx` (em `Socket_ValeriusKorr_Gate`)
- **Disco de Checkpoint:** `Resources/Models/Stage01Props/base_checkpoint_anu.fbx` (em `Socket_Checkpoint_Crash`)
- **Placeholders funcionais já ativos até os assets novos chegarem:**
  - Nave caída: `mothership_droplet_flight.fbx` inclinada `-22°` com luz de fogo
  - Batedores fracos/fortes: `monster_abyssal_eye.fbx` e `monster_abyssal_paladin.fbx`
  - Cristal da Matéria: `CrystalCluster.fbx` girando com feixe de luz

---

## 5. Lista Completa dos Assets NOVOS que Faltam Você Criar

> **Encaixe Automático (Plug & Play):** Assim que você exportar cada `.fbx` para `Game/Assets/Resources/Models/Chapter01/` com o nome exato abaixo, o [Chapter01KharDunSceneController.cs](file:///d:/Planet%20Discover/Game/Assets/Scripts/Presentation/Chapter01KharDunSceneController.cs) **troca o placeholder pelo seu modelo novo automaticamente**, sem precisar mexer em código!

### 🔴 Prioridade ALTA (Essenciais para o visual definitivo da Fase 1)

| # | Asset para Criar | Nome do Arquivo (`.fbx` em `Resources/Models/Chapter01/`) | Socket(s) no Tabuleiro | Escala / Referência |
| :--- | :--- | :--- | :--- | :--- |
| 1 | **Nave Acidentada / Partida de ANU** (casco rachado, fumaça/faíscas, porta aberta) | `crashed_ship_anu.fbx` | `Socket_CrashedShip` (Mapa 1) | ~8m comprimento × 4m altura |
| 2 | **Destroços / Escombros de Nave** (placas metálicas retorcidas, turbinas quebradas) | `wreckage_debris.fbx` | `Socket_Wreckage_01..08` (Mapa 1) | ~1.5–2.5m cada peça |
| 3 | **Batedor Fraco da Horda (3x)** (guerreiro/criatura menor de Khar-Dûn saqueando) | `khardun_scout_weak.fbx` | `Socket_Battle1_Enemy_01..03` (Mapa 1) | ~1.6m altura (rigado) |
| 4 | **Batedor Forte da Horda (4x)** (guerreiro/besta pesada e blindada de Khar-Dûn) | `khardun_scout_strong.fbx` | `Socket_Battle2_Enemy_01..04` (Mapa 1) | ~2.2m altura (rigado) |
| 5 | **Pilar de Luz de 4 Lados** (coluna ancestral com os 4 símbolos gravados: `C`, `◇`, `↑`, `⟁`) | `cavern_light_pillar_4sides.fbx` | `Socket_Pillar_01_Right..04_Left` (Mapa 2) | ~1.2m largura × 3.8m altura |
| 6 | **Monstro de Pedra da Caverna** (golem/criatura rochosa que cai do teto ao errar o puzzle) | `cavern_stone_monster.fbx` | `Socket_StoneMonster_Drop_01..03` (Mapa 2) | ~2.3m altura (rigado) |
| 7 | **Fragmento 1 — Cristal da Matéria** (cristal lendário facetado com núcleo brilhante) | `fragment01_matter_crystal.fbx` | `Socket_Fragment1_Altar` (Mapa 2) | ~1.6m altura |

### 🟡 Prioridade MÉDIA (Acabamento Cinematográfico)

| # | Asset para Criar | Nome do Arquivo / Destino | Socket(s) no Tabuleiro | Escala / Referência |
| :--- | :--- | :--- | :--- | :--- |
| 8 | **Ponte de Basalto Cristalino & Luz** (materializa ao resolver o puzzle) | `cavern_crystal_bridge.fbx` | `Socket_LightBridge` (Mapa 2) | `4.2m` largura × `8.8m` comprimento |
| 9 | **Arco/Portal Monumental da Entrada da Caverna** (substitui o arco base de pedra) | `cave_entrance_arch_khardun.fbx` | `Socket_CaveEntrance_Arch` (Mapa 1) | `9.8m` largura × `7.0m` altura |
| 10 | **Placa Rúnica do Chão** (textura/placa com os 4 símbolos e seta Direita → Esquerda) | `floor_inscription_tablet.fbx` (ou PNG) | `Socket_FloorInscription_Clue` (Mapa 2) | `7.6m × 2.1m` no chão |

### 🎬 Vídeos / Cutscenes (Ganchos já ligados no evento `OnChapter01VideoCue`)

| # | Vídeo | Cue ID no Código | Momento que dispara |
| :--- | :--- | :--- | :--- |
| 11 | **Vídeo da Queda da Nave em Khar-Dûn** | `video_intro_crash_khardun` | Logo antes do herói sair da nave no Mapa 1 |
| 12 | **Vídeo de Valerius Korr Meditando** | `video_valerius_korr_meditation` | Ao chegar na entrada da caverna diante de Valerius Korr |
| 13 | **Transição Entrada na Caverna (Opcional)** | `cutscene_enter_cavern_alliance` | Após fechar a aliança ("A aliança nasceu fria como ferro na chuva...") |
