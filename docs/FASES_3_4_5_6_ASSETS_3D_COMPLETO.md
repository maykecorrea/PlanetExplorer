# Documento Mestre de Assets 3D — Fases 3, 4, 5 e 6 (Planet Discover)

> **Catálogo oficial 100% fiel ao código das 4 fases planetárias da Campanha Principal (Capítulos III a VI):**
> - **Fase 3 — Ferrum-IX (Cap. III):** `Game/Assets/Scenes/Scene_FerrumIX.unity` · `Game/Assets/Scripts/Core/FerrumIX/FerrumIXWorldData.cs` · ref. `docs/FERRUM_IX_FASE3_ASSETS_3D.md`
> - **Fase 4 — Nó-Zero (Cap. IV):** `Game/Assets/Scenes/Scene_NoZero.unity` · `Game/Assets/Scripts/Core/NoZero/NoZeroWorldData.cs`
> - **Fase 5 — Miragem de Vidro (Cap. V):** `Game/Assets/Scenes/Scene_MiragemDeVidro.unity` · `Game/Assets/Scripts/Core/MiragemDeVidro/MiragemWorldData.cs`
> - **Fase 6 — Selva Venenosa de Vyr (Cap. VI):** `Game/Assets/Scenes/Scene_SelvaVyr.unity` · `Game/Assets/Scripts/Core/SelvaVyr/SelvaVyrWorldData.cs`
>
> **Status atual:** todas as 4 cenas (`400 × 400 m` cada) já são **100% jogáveis agora com modelos 3D reais em todos os 413 pontos do mapa** (zero caixa cinza, 100% aprovadas na trava `InteractableVisualGuard`). **Atualização de disco:** os **`143/143` FBXs plug-and-play** (`FerrumIX:26`, `NoZero:43`, `MiragemDeVidro:36`, `SelvaVyr:38`) e **`bgm_selva_vyr.ogg`** (commit `0ee1f0d12`) já estão presentes em disco; este documento preserva o catálogo plug-and-play e os prompts originais para referência e regeração — **sem editar uma única linha de código ou cena**.

---

## Sumário Rápido

1. [Resumo Executivo & Painel Geral das 4 Fases (3, 4, 5 e 6)](#1-resumo-executivo--painel-geral-das-4-fases-3-4-5-e-6)
2. [FASE 3 — Ferrum-IX (Fornalha Industrial · Cap. III)](#2-fase-3--ferrum-ix-fornalha-industrial--cap-iii)
3. [FASE 4 — Nó-Zero (Megaestrutura dos Loops · Cap. IV)](#3-fase-4--nó-zero-megaestrutura-dos-loops--cap-iv)
4. [FASE 5 — Miragem de Vidro (Oráculo Silencioso · Cap. V)](#4-fase-5--miragem-de-vidro-oráculo-silencioso--cap-v)
5. [FASE 6 — Selva Venenosa de Vyr (Copa-Mãe · Cap. VI)](#5-fase-6--selva-venenosa-de-vyr-copa-mãe--cap-vi)
6. [Checklist Final de Produção em Lotes (P0 → P1 → P2)](#6-checklist-final-de-produção-em-lotes-p0--p1--p2)

---

## 1. Resumo Executivo & Painel Geral das 4 Fases (3, 4, 5 e 6)

### 1.1 Painel Consolidado das 4 Fases

| Fase / Capítulo | Cena Oficial | Planeta no Espaço (`SpacePlanetId`) | 4 Zonas (`400 × 400 m`) | Faixa de Níveis | Herói Lendário + Arma Única *(JÁ PRONTOS)* | Cristal do Destino *(JÁ PRONTO)* | Slots no Mapa (Cenário + Inimigos · `[F]`) | Já Prontos no Código (`exists`) + Base `.fbx` | Assets 3D Plug-and-Play no Disco *(Exclusivos + Opcionais)* | Áudio BGM & Arte Loading |
| :--- | :--- | :--- | :--- | :---: | :--- | :--- | :---: | :--- | :---: | :--- |
| **Fase 3 · Ferrum-IX** *(Cap. III)* | `Scene_FerrumIX.unity` | `planet_ferrum` *(Ferrum-IX)* | `03a` Plataforma Oxidada · `03b` Cúpulas Civis · `03c` Malha de Pressão · `03d` Núcleo da Refinaria | **Lv. 22–34** | `Legendary_03_DanteFerros.fbx` + `wpn_leg_engenheiro.fbx` *(Canhão Gravitacional Singular)* | `cristal_destino_03.fbx` *(3/7 · Cinético)* | **80** *(64 + 16 · 16 `[F]`)* | **2 diretos** (`monster_slag_hound`, `monster_iron_general`) + Herói + Arma + Cristal | **26/26** *(24 novos + 2 opc.)* | `bgm_ferrum_ix.ogg` *(presente)* · `loading_ferrum_ix.jpg` *(presente)* |
| **Fase 4 · Nó-Zero** *(Cap. IV)* | `Scene_NoZero.unity` | `planet_cristal` *(Aetherion / Nó-Zero)* | `04a` Praça dos 11 Minutos · `04b` Avenida dos Reflexos · `04c` Bastilha dos Servidores · `04d` Torre do Metrônomo | **Lv. 30–44** | `Legendary_06_RheaVoss.fbx` + `wpn_leg_quebradora.fbx` *(Desmontadora Vulcânica Divina)* | `cristal_destino_04.fbx` *(4/7 · Passado)* | **110** *(92 + 18 · 16 `[F]`)* | **1 mob `.fbx` base** (`monster_abyssal_paladin`) + Herói + Arma + Cristal | **43/43** *(40 novos + 3 opc.)* | `bgm_no_zero.ogg` *(presente)* · `loading_no_zero.jpg` *(presente)* |
| **Fase 5 · Miragem de Vidro** *(Cap. V)* | `Scene_MiragemDeVidro.unity` | `planet_duna` *(Kharak Duna / Miragem)* | `05a` Ponte de Correntes · `05b` Pátio do Tabuleiro · `05c` Cripta Branca · `05d` Labirinto Psíquico | **Lv. 54–68** | `Legendary_04_LucienVey.fbx` + `wpn_leg_inquisidor.fbx` *(Rapieira Neural do Inquisidor)* | `cristal_destino_05.fbx` *(5/7 · Futuro)* | **106** *(89 + 17 · 16 `[F]`)* | **3 mobs `.fbx` base** (`void_beetle`, `photon_scorpion`, `abyssal_eye`) + Herói + Arma + Cristal | **36/36** *(31 novos + 5 opc.)* | `bgm_miragem_vidro.ogg` *(presente)* · `loading_miragem_vidro.jpg` *(presente)* |
| **Fase 6 · Selva de Vyr** *(Cap. VI)* | `Scene_SelvaVyr.unity` | `planet_vyr` *(Selva de Vyr)* | `06a` Pântano de Esporos · `06b` Raízes da Copa-Mãe · `06c` Berçário Dracônico · `06d` Santuário da Draga Alquímica | **Lv. 65–78** | `Legendary_05_NyraAstria.fbx` + `wpn_leg_hibrida.fbx` *(Chicote Vivo Dracônico Estelar)* | `cristal_destino_06.fbx` *(6/7 · Vida)* | **117** *(100 + 17 · 16 `[F]`)* | **3 mobs `.fbx` base** (`carnivore_plant`, `venom_stalker`, `crystal_wyvern`) + Herói + Arma + Cristal | **38/38** *(33 novos + 5 opc.)* | `bgm_selva_vyr.ogg` *(presente em disco, commit `0ee1f0d12`)* · `loading_selva_vyr.jpg` *(presente)* |
| **TOTAL CONSOLIDADO** | **4 Cenas** | **4 Planetas** | **16 Zonas Jogáveis** | **Lv. 22–78** | **4 Heróis + 4 Armas Únicas Prontos** | **4 Cristais Prontos** | **413** *(345 cenário + 68 inimigos · 64 `[F]`)* | **145 caminhos únicos no código** *(2 já apontam direto a `.fbx` prontos)* | **143/143 modelos 3D** *(128 exclusivos + 15 variantes opc.; `FerrumIX:26`, `NoZero:43`, `MiragemDeVidro:36`, `SelvaVyr:38`)* | **4/4 BGMs prontas** *(`bgm_selva_vyr.ogg` em `0ee1f0d12`)* · **4/4 loadings prontos** |

> **Resumo direto para economizar tempo de produção:**
> - Dos **145 caminhos únicos** (`126` de cenário + `19` de inimigos) declarados nos 4 `*WorldData.cs`:
>   - **2 caminhos** já existem diretamente em disco (`monster_slag_hound.fbx` e `monster_iron_general.fbx` em Ferrum-IX).
>   - **15 caminhos** são **variantes opcionais de fase (`P2 · Opcional`)** cujo fallback já é um `.fbx` oficial dedicado do próprio personagem/cristal/monstro (`4` Heróis Lendários, `4` Cristais do Destino e `7` Monstros/Mini-Boss em `Resources/Models/Monsters/`). Você **não precisa recriá-los** para lançar as fases — só produza se quiser uma skin exclusiva de bioma ou pedestal customizado.
>   - **143/143 drop-in 3D já presentes em disco** (`FerrumIX:26`, `NoZero:43`, `MiragemDeVidro:36`, `SelvaVyr:38`): **128 modelos exclusivos** (`37` P0, `53` P1, `38` P2) + **15 variantes opcionais** P2, mais **`1` trilha de áudio P0 já presente em disco** (`Game/Assets/Resources/Audio/BGM/bgm_selva_vyr.ogg`, commit `0ee1f0d12`).

### 1.2 Como Funciona o Sistema 100% Plug-and-Play (Zero Código!)

Cada fase possui dois carregadores dedicados (`*AssetSlotLoader.cs` para cenário e `*RuntimeController.Combat.cs` para inimigos):
1. Ao carregar a cena, o jogo tenta `Resources.Load<GameObject>(DropInResourcePath)` (ou `DropInModelPath` para monstros/chefes).
2. Se o arquivo `.fbx` (ou `.prefab`) **ainda não existir** na pasta `Game/Assets/Resources/Models/<Fase>/...`, o loader instancia automaticamente o `FallbackResourcePath` / `FallbackModelPath` (sempre um modelo 3D real existente no projeto, nunca caixa cinza).
3. Assim que você salvar o seu `.fbx` no **caminho exato** listado nas tabelas abaixo e o Unity reimportar o asset, **o modelo exclusivo entra em cena imediatamente**, já posicionado, rotacionado, aterrado e escalonado proporcionalmente (`AutoFitHeight = true`), **sem tocar em nenhum script `.cs` ou cena `.unity`**.
4. Na **Fase 6**, o mesmo vale para a trilha musical: basta colocar o arquivo em `Game/Assets/Resources/Audio/BGM/bgm_selva_vyr.ogg` que `SelvaVyrRuntimeController.UnifiedHud.cs` troca automaticamente o fallback (`bgm_vaelmora.ogg`) pela trilha exclusiva de Vyr.

### 1.3 Regras Técnicas Obrigatórias (Blender → Unity URP + Trava `InteractableVisualGuard`)

Siga este padrão em **100% dos `.fbx`** exportados para evitar bugs de escala, rotação, iluminação ou bloqueio de build:

| Regra | Especificação Obrigatória | Motivo no Motor |
| :--- | :--- | :--- |
| **Pivô / Origem** | Centralizado em **`(X = 0, Z = 0)`** com **base / pés em `Y = 0.0`** | O `*AssetSlotLoader` ancora todos os slots diretamente sobre `SampleWalkableFloorY(x, z)`; pivô deslocado faz o prop flutuar ou enterrar. |
| **Orientação Frontal** | Frente olhando para **`+Z`** (eixo azul no Unity) | Personagens, NPCs, monstros, portões `[F]` e consoles usam `YawDegrees` calibrado para `+Z`. |
| **Escala & Transforms** | **`1 unidade = 1 metro`** · aplicar *Apply All Transforms* (`Ctrl + A`) no Blender antes de exportar `.fbx` (`Scale = 1,1,1`) | Garante proporção real, colisores corretos e impede falhas de `scale == 0` na trava visual. |
| **Trava `InteractableVisualGuard`** *(ver `docs/INTERACTABLE_VISUAL_GUARD.md`)* | Todo objeto com prompt **`[F]`** DEVE ter `MeshRenderer` ou `SkinnedMeshRenderer` ativo com malha válida, **zero materiais nulos/rosa** (URP Lit/Unlit compatível) e **footprint horizontal `< 24 m`** (`X < 24 m` e `Z < 24 m` — margem segura sob o teto de `30 m` do validador). | O teste EditMode (`InteractableVisualGuardTests.cs`), a checagem runtime e o `InteractableVisualBuildGate` **bloqueiam o build** se qualquer interagível violar a trava. |
| **Texturas PBR URP** | **1K (`1024²`)** para props, flora e mobs comuns · **2K (`2048²`)** para chefes, NPCs principais e marcos arquiteturais: `_albedo.png` (sRGB), `_normal.png` (Normal Map OpenGL/DirectX convertido), `_metallic.png` (`R=Metallic`, `A=Smoothness`) e `_emissive.png` (HDR para magma, neon, cristal e bioluminescência). | Mantém estabilidade de VRAM e visual AAA consistente com os shaders URP do projeto. |
| **Rig & Animação** | **Humanoid** (Unity Avatar) para NPCs/soldados humanoides; **Generic Rig** para quadrúpedes, mechs, drones, aracnídeos, esfinges, serpes e chefes colossais. | Permite reaproveitamento de animações base e controle limpo nos `RuntimeController.Combat`. |
| **Nomeação de Arquivos** | Exatamente minúsculo com underscores conforme o caminho listado, **sem acentos nem espaços** (Unity `Resources.Load` é case-sensitive em Linux/Android/macOS). | Evita `Resources.Load` retornando `null` em builds finais. |

> **Nota sobre os 4 Equipamentos Únicos de Chefe (Bônus de Polimento):** diferentemente dos `143` caminhos de mundo/inimigos em `*WorldData.cs` (que são 100% plug-and-play sem código), os 4 itens exclusivos de chefe (`boss_escudo_fornalha_kargos`, `boss_diadema_prisma_nozero`, `boss_coroa_oraculo_miragem`, `boss_manoplas_soberana_vyr`) já possuem modelos 3D reais vinculados em `Game/Assets/Scripts/Core/Items/BossUniqueItemRules.cs`. Criá-los em modelos exclusivos é **P2 (Bônus Opcional)** e requer atualizar o campo `ResourceModelPath` correspondente quando estiverem prontos.

---

## 2. FASE 3 — Ferrum-IX (Fornalha Industrial · Cap. III)

> **Cena:** `Game/Assets/Scenes/Scene_FerrumIX.unity` · **Planeta no Espaço:** `planet_ferrum` · **Níveis:** `Lv. 22–34`  
> **Zonas (`400 × 400 m`):** `03a Plataforma Oxidada` · `03b Cúpulas Civis (Cúpula Sul)` · `03c A Malha de Pressão` · `03d Núcleo da Refinaria & Caldeira de Kargos`  
> **Arte oficial de referência:** `Game/Assets/Resources/Textures/UI/Loading/loading_ferrum_ix.jpg` · **BGM oficial:** `Game/Assets/Resources/Audio/BGM/bgm_ferrum_ix.ogg` ✅  
> **Totais do código (`FerrumIXWorldData.cs`):** `64` slots de cenário (`16` `[F]`) + `16` spawns de inimigos = **`80` instâncias** · `28` caminhos únicos (`2` já existentes diretamente + `24` novos + `2` variantes opcionais).

### 2.0 O que JÁ EXISTE no projeto (não precisa criar)

| Asset Já Pronto | Caminho Atual em `Game/Assets/Resources/` | Uso em Ferrum-IX |
| :--- | :--- | :--- |
| **Dante Ferros (Herói Lendário)** | `Models/Characters/Legendaries/Legendary_03_DanteFerros.fbx` | NPC recrutável em `03a` + aliado Engenheiro Balístico na party |
| **Arma Única: Canhão Gravitacional Singular** | `Models/Weapons/wpn_leg_engenheiro.fbx` | Equipada automaticamente em Dante Ferros ao recrutar |
| **Fragmento 3/7 — Cristal Cinético** | `Models/Crystals/cristal_destino_03.fbx` | Pedestal da vitória no extremo Norte (`03d`) |
| **Chefe Final: General Blindado Kargos (Lv. 34)** | `Models/Monsters/monster_iron_general.fbx` | `DropInModelPath` oficial na Caldeira do Núcleo (`03d`, 1×) |
| **Cão de Escória Industrial (Lv. 22–29)** | `Models/Monsters/monster_slag_hound.fbx` | `DropInModelPath` oficial em `03a`, `03b` e `03c` (5×) |
| **Arte de Loading & Trilha BGM** | `Textures/UI/Loading/loading_ferrum_ix.jpg` · `Audio/BGM/bgm_ferrum_ix.ogg` | Tela de transição + música industrial da fase |
| **Escudo Único de Chefe (Fallback Real)** | `Models/Weapons/esc_t3_egide_obsidiana.fbx` | Modelo atual de `boss_escudo_fornalha_kargos` (*Égide da Fornalha de Kargos*) |
| **Shader/Texturas de Lava + Fallbacks Industriais** | `Shaders/VFX/VFX_HangarMoltenLava.shader` · `Textures/Hangar/ForgeVfx/hangar_lava_crust_*.png` · `Models/Hangar/Props/hangar_*.fbx` · `Models/AureaNexo/...` · `Models/KharDun/...` · `Prefabs/World/PD_CheckpointMonolith.prefab` · `Models/AureaNexo/Ships/ship_imperial_cargo_freighter.fbx` | Rios de ferro líquido, 4 cascatas, tráfego cargueiro aéreo e fallbacks provisórios dos 64 slots |

### 2.1 Monstros & Chefes para Criar — Fase 3 (`3` modelos · `3 P0`)

| # | Prior. | Nome do Asset | Caminho Exato Plug-and-Play (`Game/Assets/Resources/...`) | Dimensão `(X × Y × Z)` / Altura | Inst. | Orçamento / Rig | Fallback Atual |
| :---: | :---: | :--- | :--- | :---: | :---: | :--- | :--- |
| **F3-01** | **P0** | **Andarilho de Cerco de Ferrum-IX** *(Mini-Boss Lv. 32 · `03d`)* | `Game/Assets/Resources/Models/FerrumIX/Bosses/boss_ferrum_siege_walker.fbx` | `3,6 × 3,6 × 3,8 m` *(Alt. `3,6 m`)* | 1× | 18k–26k tris + Generic Rig | `Models/Monsters/monster_mechanical_dragon` |
| **F3-02** | **P0** | **Soldado Balístico da Ordem** *(Mob Lv. 28–32 · `03b/03c/03d`)* | `Game/Assets/Resources/Models/FerrumIX/Monsters/monster_ferrum_rail_trooper.fbx` | `1,1 × 2,0–2,05 × 1,0 m` | 5× | 12k–18k tris + Humanoid Rig | `Models/Characters/Classes/Class_07_LancadorOrbital` |
| **F3-03** | **P0** | **Drone de Fumaça Ácida** *(Mob Lv. 24–30 · `03a/03b/03c`)* | `Game/Assets/Resources/Models/FerrumIX/Monsters/monster_ferrum_smog_drone.fbx` | `1,6 × 1,85–1,95 × 1,6 m` | 4× | 8k–12k tris + Generic Rig | `Models/Props/collector_concept_02_hover_drone` |

#### Prompts Concept Sheet (Frente / Costas / 3-4) → Escultura 3D — Fase 3 · Monstros & Chefes
- **F3-01 · `boss_ferrum_siege_walker`:**  
  `3D game boss concept sheet (front view, back view, 3/4 view), neutral dark studio background, orthographic turnaround: colossal industrial quadrupedal siege mech walker from volcanic forge world Ferrum-IX, heavy riveted gunmetal iron armor plates scorched by magma, glowing molten orange furnace core inside chest ribs, twin heavy hydraulic siege cannons mounted on shoulders, articulated piston legs with slag claws, subtle copper-amber emissive vents, AAA sci-fi dieselpunk meets cosmic Anunnaki industrial style, clean silhouette, no text.`
- **F3-02 · `monster_ferrum_rail_trooper`:**  
  `3D game enemy character turnaround sheet (front, back, 3/4 view), neutral dark background, T-pose: heavy armored Order of the Loop ballistic soldier from volcanic industrial planet Ferrum-IX, matte charcoal titanium power armor with weathered copper trim, sealed orange-visor gas-mask helmet, heavy magnetized rail-rifle with glowing cyan-amber coils, thermal backpack exhausts, AAA game-ready realistic PBR style, no text.`
- **F3-03 · `monster_ferrum_smog_drone`:**  
  `3D game enemy turnaround sheet (front, side, back, 3/4 view), neutral dark studio background: hovering industrial toxic smog sentinel drone from Ferrum-IX, spherical riveted rusted-steel chassis, twin rotating brass exhaust turbines venting toxic green acid mist, glowing emerald-amber optic lens eye, three underslung chemical canisters and acid nozzle, AAA sci-fi industrial PBR asset, no text.`

### 2.2 Estruturas & Arquitetura para o Cenário — Fase 3 (`7` modelos · `3 P0 · 4 P1`)

| # | Prior. | Nome do Asset | Caminho Exato Plug-and-Play (`Game/Assets/Resources/...`) | Dimensão `(X × Y × Z)` | Inst. | Orçamento | Fallback Atual |
| :---: | :---: | :--- | :--- | :---: | :---: | :--- | :--- |
| **F3-04** | **P0** | **Torre Gigante de Fundição com Bica de Lava** | `Game/Assets/Resources/Models/FerrumIX/Architecture/arch_ferrum_foundry_tower.fbx` | `36–40 × 64–76 × 36–40 m` | 4× | 18k–28k tris | `Models/AureaNexo/Buildings/building_hydro_aether_forge` |
| **F3-05** | **P0** | **Cidadela do Núcleo da Refinaria** *(Marco Norte)* | `Game/Assets/Resources/Models/FerrumIX/Architecture/arch_ferrum_refinery_citadel.fbx` | `54 × 96 × 54 m` | 1× | 28k–42k tris | `Models/AureaNexo/Macro/building_macro_central_citadel_conclave_gothic_gold_obsidian_giant_cyan_crystal_spire` |
| **F3-06** | **P0** | **Portão Blindado da Refinaria** **`[F]`** | `Game/Assets/Resources/Models/FerrumIX/Architecture/arch_ferrum_refinery_blast_gate.fbx` | `14,0 × 10,5 × 4,0 m` **`[F] < 24 m`** | 1× | 12k–18k tris | `Models/Hangar/Props/hangar_blast_door` |
| **F3-07** | **P1** | **Cúpula Civil Pressurizada (Cúpula Sul `03b`)** | `Game/Assets/Resources/Models/FerrumIX/Architecture/arch_ferrum_civic_dome.fbx` | `26 × 18 × 26 m` | 1× | 16k–24k tris | `Models/AureaNexo/Buildings/building_astral_lyceum_rotunda_dome` |
| **F3-08** | **P1** | **Arco Estrutural Rebitado das Pontes de Lava** | `Game/Assets/Resources/Models/FerrumIX/Architecture/arch_ferrum_riveted_bridge_arch.fbx` | `16–18 × 11–12 × 4 m` | 4× | 8k–14k tris | `Models/KharDun/prop_mine_support_arch` |
| **F3-09** | **P1** | **Muralha de Dutos Ácidos & Tubulações** | `Game/Assets/Resources/Models/FerrumIX/Architecture/arch_ferrum_acid_pipe_wall.fbx` | `14–16 × 8–9 × 4 m` | 3× | 8k–14k tris | `Models/AureaNexo/Architecture/arch_duct_pipes_wall` / `arch_duct_outfall_wall` |
| **F3-10** | **P1** | **Abrigo Pressurizado dos 400 Operários (`03b`)** | `Game/Assets/Resources/Models/FerrumIX/Architecture/arch_ferrum_worker_shelter.fbx` | `7,5 × 4,5 × 6,0 m` | 2× | 6k–10k tris | `Models/KharDun/camp_shelter_khardun` |

#### Prompts Concept Sheet → Escultura 3D — Fase 3 · Estruturas & Arquitetura
- **F3-04 · `arch_ferrum_foundry_tower`:**  
  `3D sci-fi architectural asset sheet (front, side, 3/4 view), neutral dark background: colossal dark gunmetal industrial blast-furnace foundry tower matching Ferrum-IX concept art, tapered brutalist steel buttresses, riveted iron plating, elevated magma pouring spout channel glowing molten orange-gold, smokestack crowns and warning amber beacons, AAA game modular landmark, watertight geometry, no text.`
- **F3-05 · `arch_ferrum_refinery_citadel`:**  
  `3D sci-fi monumental landmark turnaround (front, 3/4 view), neutral dark background: massive central refinery citadel cathedral of iron and obsidian on Ferrum-IX, towering industrial furnace spires, giant glowing amber reactor rings embedded in dark steel ribs, brutalist Anunnaki-industrial silhouettes, glowing lava vents at the base, AAA environment centerpiece, no text.`
- **F3-06 · `arch_ferrum_refinery_blast_gate`:**  
  `3D game environment hero prop (front, back, 3/4 view), neutral dark background: massive 14-meter wide reinforced armored refinery blast gate, twin interlocking hydraulic steel doors with chevron hazard stripes, heavy locking pistons, glowing amber-red lock indicator strips and central Anunnaki kinetic seal emblem, cleanly framed archway, AAA PBR asset, no text.`
- **F3-07 · `arch_ferrum_civic_dome`:**  
  `3D sci-fi architectural asset (front, top-3/4 view), neutral dark background: pressurized civilian geodesic refuge dome for a harsh volcanic industrial planet, heavy weathered gunmetal steel ribs framing glowing reinforced teal-blue armored glass panels, airlock entrance bay, external atmospheric filter fans, AAA game building, no text.`
- **F3-08 · `arch_ferrum_riveted_bridge_arch`:**  
  `3D environment modular prop (front, side, 3/4 view), neutral dark background: monumental riveted steel truss bridge arch spanning a lava canyon, weathered dark iron beams, orange industrial warning lamps mounted on top, scorched heat patina at the pillars, clean pass-through opening underneath, AAA game bridge arch, no text.`
- **F3-09 · `arch_ferrum_acid_pipe_wall`:**  
  `3D modular industrial wall segment (front, 3/4 view), neutral dark background: heavy industrial retaining wall lined with massive corroded steel pipes, pressure valves, leaking green acid drainage spouts with glowing emerald residue, steel grates and bolted flanges, AAA sci-fi environment kit, no text.`
- **F3-10 · `arch_ferrum_worker_shelter`:**  
  `3D sci-fi modular shelter prop (front, side, 3/4 view), neutral dark background: compact prefabricated armored worker refuge cabin, corrugated dark titanium hull, yellow-amber exterior status light, sealed pressure hatch door, external air-scrubber unit, weathered industrial PBR textures, no text.`

### 2.3 Outras Coisas para Compor o Mapa em Geral — Fase 3 (`16` drop-ins 3D + `1` Equipamento Único Bônus)

| # | Prior. | Subtipo | Nome do Asset | Caminho Exato Plug-and-Play (`Game/Assets/Resources/...`) | Dimensão `(X × Y × Z)` | Inst. | Orçamento / Rig | Fallback Atual |
| :---: | :---: | :--- | :--- | :--- | :---: | :---: | :--- | :--- |
| **F3-11** | **P0** | NPC Dilema | **Doutora Neda** *(Cúpula Sul · Dilema Moral)* **`[F]`** | `Game/Assets/Resources/Models/FerrumIX/NPCs/npc_ferrum_dra_neda.fbx` | `1,0 × 1,78 × 1,0 m` **`[F] < 24 m`** | 1× | 14k–20k tris + Humanoid | `Models/Characters/Classes/Class_01_BioAlquimista` |
| **F3-12** | **P0** | NPC Civil | **Operário da Refinaria** *(Civis da Cúpula Sul)* | `Game/Assets/Resources/Models/FerrumIX/NPCs/npc_ferrum_operario.fbx` | `0,95 × 1,72 × 0,95 m` | 3× | 10k–14k tris + Humanoid | `Models/KharDun/npc_koor_miner_a` / `npc_koor_scavenger_b` |
| **F3-13** | **P1** | Enigma `[F]` | **Console de Manômetro (Malha de Pressão)** **`[F]`** | `Game/Assets/Resources/Models/FerrumIX/Interactives/mach_ferrum_manometer_console.fbx` | `2,8 × 2,9 × 2,4 m` **`[F] < 24 m`** | 3× | 5k–9k tris | `Models/Hangar/Props/hangar_forge_console` |
| **F3-14** | **P1** | Estação `[F]` | **Posto Médico Pressurizado da Cúpula Sul** **`[F]`** | `Game/Assets/Resources/Models/FerrumIX/Interactives/station_ferrum_medical_pod.fbx` | `3,6 × 2,4 × 2,4 m` **`[F] < 24 m`** | 1× | 6k–10k tris | `Models/Hangar/Props/hangar_tactical_desk` |
| **F3-15** | **P1** | Extração `[F]` | **Farol de Extração Orbital para Nave-Mãe** **`[F]`** | `Game/Assets/Resources/Models/FerrumIX/Interactives/beacon_ferrum_orbital_extraction.fbx` | `3,4 × 4,6 × 3,4 m` **`[F] < 24 m`** | 1× | 6k–10k tris | `Models/AureaNexo/Tech/tech_astral_fast_travel_beacon` |
| **F3-16** | **P1** | Checkpoint `[F]` | **Monólito de Checkpoint Industrial** **`[F]`** | `Game/Assets/Resources/Models/FerrumIX/Interactives/checkpoint_ferrum_monolith.fbx` | `2,6 × 3,0 × 2,6 m` **`[F] < 24 m`** | 3× | 5k–9k tris | `Prefabs/World/PD_CheckpointMonolith` |
| **F3-17** | **P1** | Maquinário | **Guindaste Pórtico Pesado de Ferrum-IX** | `Game/Assets/Resources/Models/FerrumIX/Machinery/mach_ferrum_gantry_crane.fbx` | `14 × 16 × 10 m` | 4× | 10k–16k tris | `Models/Hangar/Props/hangar_gantry_crane` |
| **F3-18** | **P1** | Maquinário | **Cadinho de Metal Fundido da Refinaria** | `Game/Assets/Resources/Models/FerrumIX/Machinery/mach_ferrum_slag_crucible.fbx` | `9–10 × 8–9 × 9–10 m` | 4× | 8k–14k tris | `Models/Hangar/Props/hangar_ship_forge` |
| **F3-19** | **P2** | Maquinário | **Braço Robótico de Solda Industrial** | `Game/Assets/Resources/Models/FerrumIX/Machinery/mach_ferrum_welding_arm.fbx` | `5,0 × 6,5 × 5,0 m` | 2× | 6k–10k tris | `Models/Hangar/Props/hangar_robot_arms` |
| **F3-20** | **P2** | Baú `[F]` | **Baú Blindado de Suprimentos** **`[F]`** | `Game/Assets/Resources/Models/FerrumIX/Interactives/chest_ferrum_supply.fbx` | `2,0 × 1,5 × 1,6 m` **`[F] < 24 m`** | 3× | 3k–6k tris | `Models/KharDun/treasure_chest_anu` |
| **F3-21** | **P2** | Super Baú `[F]` | **Super Baú Cofre da Refinaria** **`[F]`** | `Game/Assets/Resources/Models/FerrumIX/Interactives/super_chest_ferrum_vault.fbx` | `2,4 × 1,9 × 2,0 m` **`[F] < 24 m`** | 1× | 5k–8k tris | `Models/KharDun/super_treasure_chest_anu` |
| **F3-22** | **P2** | Prop | **Caixote Balístico da Ordem** | `Game/Assets/Resources/Models/FerrumIX/Props/prop_ferrum_ballistic_crate.fbx` | `3,0 × 2,2 × 3,0 m` | 10× | 1,5k–3k tris | `Models/Hangar/Props/hangar_cargo_crate` |
| **F3-23** | **P2** | Prop | **Tanque Pressurizado de Enxofre & Energia** | `Game/Assets/Resources/Models/FerrumIX/Props/prop_ferrum_sulfur_tank.fbx` | `3,2 × 2,6 × 2,4 m` | 4× | 3k–5k tris | `Models/Hangar/Props/hangar_power_cart` |
| **F3-24** | **P2** | Ambiente | **Penhasco de Basalto & Escória Vulcânica** | `Game/Assets/Resources/Models/FerrumIX/Props/prop_ferrum_slag_cliff.fbx` | `22 × 28 × 22 m` | 6× | 5k–9k tris | `Models/KharDun/prop_basalt_columns` |
| **F3-25** | **P2** *(Opc.)* | NPC Herói `[F]` | **Dante Ferros (Variante Capa de Fuligem)** **`[F]`** *(já usa `Legendary_03_DanteFerros.fbx`)* | `Game/Assets/Resources/Models/FerrumIX/NPCs/npc_ferrum_dante_ferros.fbx` | `1,0 × 1,85 × 1,0 m` **`[F] < 24 m`** | 1× | 16k–22k tris + Humanoid | `Models/Characters/Legendaries/Legendary_03_DanteFerros` |
| **F3-26** | **P2** *(Opc.)* | Altar `[F]` | **Altar-Pedestal do Cristal Cinético 3/7** **`[F]`** *(já usa `cristal_destino_03.fbx`)* | `Game/Assets/Resources/Models/FerrumIX/Crystals/cristal_destino_03.fbx` | `2,4 × 4,2 × 2,4 m` **`[F] < 24 m`** | 1× | 5k–9k tris | `Models/Crystals/cristal_destino_03` |
| **F3-B1** | **P2** *(Bônus)* | Drop Boss | **Égide da Fornalha de Kargos** *(Equipável · atualizar `BossUniqueItemRules.cs`)* | `Game/Assets/Resources/Models/Weapons/boss_escudo_fornalha_kargos.fbx` | `1,15 × 1,35 × 0,25 m` | Drop | 4k–8k tris | `Models/Weapons/esc_t3_egide_obsidiana` |

#### Prompts Concept Sheet → Escultura 3D — Fase 3 · Outras Coisas
- **F3-11 · `npc_ferrum_dra_neda`:**  
  `3D RPG NPC character turnaround sheet (front, back, 3/4 view), T-pose, neutral dark background: Doctor Neda, resilient chief medical officer of an industrial dome colony on volcanic planet Ferrum-IX, practical white-and-slate reinforced hazmat medical coat weathered with soot, glowing cyan holographic diagnostic wrist-gauntlet, respirator collar around neck, calm determined expression, realistic AAA sci-fi PBR character, no text.`
- **F3-12 · `npc_ferrum_operario`:**  
  `3D RPG NPC character turnaround sheet (front, back, 3/4 view), T-pose, neutral dark background: industrial foundry worker from Ferrum-IX, heavy heat-resistant dark leather apron over orange-ochre utility jumpsuit, welding goggles pushed onto forehead, protective gloves and sturdy steel-toe boots, carrying compact thermal wrench on belt, AAA realistic PBR game character, no text.`
- **F3-13 · `mach_ferrum_manometer_console`:**  
  `3D interactive game console prop (front, side, 3/4 view), neutral dark background: industrial high-pressure steam manometer control terminal, heavy steel valve wheel, three giant illuminated pressure dial gauges glowing amber and cyan, copper hydraulic pipes anchored to base plate, holographic readout plate, AAA PBR sci-fi prop, no text.`
- **F3-14 · `station_ferrum_medical_pod`:**  
  `3D interactive game station prop (front, 3/4 view), neutral dark background: sci-fi industrial emergency medical recovery kiosk, clean white-and-gunmetal armored housing, glowing cyan-emerald medical bio-scanner holographic emitters, side nanite serum canisters, clean hospital contrast against foundry soot, AAA PBR game asset, no text.`
- **F3-15 · `beacon_ferrum_orbital_extraction`:**  
  `3D interactive sci-fi prop (front, 3/4 view), neutral dark background: heavy orbital extraction transponder beacon for mothership teleportation, octagonal dark titanium base with gold Anunnaki filigree, vertical telescoping antenna with glowing cyan-gold energy core rings hovering at the apex, AAA game asset, no text.`
- **F3-16 · `checkpoint_ferrum_monolith`:**  
  `3D interactive checkpoint shrine (front, 3/4 view), neutral dark background: Anunnaki cosmic checkpoint monolith adapted to industrial Ferrum-IX, dark obsidian-iron obelisk braced by bronze hydraulic clamps, vertical glowing golden-cyan energy crystal channel down the center, stepped hexagonal metallic pedestal, AAA PBR game asset, no text.`
- **F3-17 · `mach_ferrum_gantry_crane`:**  
  `3D industrial environment landmark (front, side, 3/4 view), neutral dark background: colossal weathered yellow-ochre and charcoal steel shipyard gantry crane from Ferrum-IX, heavy truss legs, overhead trolley beam carrying hooked industrial slag chain, warning floodlights, scorched metal PBR finish, no text.`
- **F3-18 · `mach_ferrum_slag_crucible`:**  
  `3D industrial hero machinery (front, 3/4 view), neutral dark background: giant molten iron blast crucible cauldron, thick riveted dark cast-iron vat brimming with glowing incandescent orange-gold molten metal, heavy pouring lip, hydraulic tilt arms and chimney vents, AAA PBR game asset, no text.`
- **F3-19 · `mach_ferrum_welding_arm`:**  
  `3D industrial machinery prop (front, side, 3/4 view), neutral dark background: heavy articulated factory plasma welding robotic arm mounted on a bolted steel pedestal, hydraulic pistons, weathered safety orange and dark grey casing, glowing cyan plasma arc torch head, AAA sci-fi prop, no text.`
- **F3-20 · `chest_ferrum_supply`:**  
  `3D RPG loot chest prop (front, 3/4 view), neutral dark background: reinforced military-industrial supply chest from Ferrum-IX, dark gunmetal alloy case with bronze corner guards, glowing amber lock bar and riveted steel latches, AAA PBR game prop, no text.`
- **F3-21 · `super_chest_ferrum_vault`:**  
  `3D RPG epic loot vault chest (front, 3/4 view), neutral dark background: ornate heavy Anunnaki-industrial refinery vault chest, obsidian and brushed gold plating over armored titanium, glowing molten-gold and cyan crystal core clasp in the center, hydraulic side struts, AAA PBR hero prop, no text.`
- **F3-22 · `prop_ferrum_ballistic_crate`:**  
  `3D sci-fi industrial cover prop (front, 3/4 view), neutral dark background: heavy armored military munitions crate, beveled dark steel panels, reinforced steel corner bumpers, hazard yellow-copper trim and recessed carry handles, AAA PBR prop, no text.`
- **F3-23 · `prop_ferrum_sulfur_tank`:**  
  `3D sci-fi industrial prop (front, side, 3/4 view), neutral dark background: pressurized cylindrical sulfur and thermal fuel tank mounted on a heavy steel skid frame, pressure valves, glowing amber fluid level tube, weathered copper and dark iron metal, AAA PBR asset, no text.`
- **F3-24 · `prop_ferrum_slag_cliff`:**  
  `3D volcanic environment rock formation (front, 3/4 view), neutral dark background: towering jagged black basalt and cooled metallic slag cliff formation with glowing thin molten-orange magma veins deep in the crevices, sharp hexagonal volcanic strata, AAA PBR environment rock, no text.`
- **F3-25 · `npc_ferrum_dante_ferros` *(Opcional)*:**  
  `3D RPG legendary hero turnaround sheet (front, back, 3/4 view), T-pose, neutral dark background: Dante Ferros, veteran ballistic engineer on volcanic Ferrum-IX, weathered soot-stained trench coat over gunmetal-copper kinetic harness, heavy bandolier of rail-slug cells, glowing amber ocular rangefinder, realistic AAA sci-fi PBR character, no text.`
- **F3-26 · `Crystals/cristal_destino_03` *(Opcional)*:**  
  `3D game quest shrine asset (front, 3/4 view), neutral dark background: industrial Anunnaki forged-iron and brushed-bronze pedestal cradling a floating glowing incandescent amber-gold faceted Kinetic Crystal shard, magnetic containment prongs with subtle sparks, clean silhouette under 3 meters wide, AAA PBR prop, no text.`
- **F3-B1 · `boss_escudo_fornalha_kargos` *(Bônus Drop Boss)*:**  
  `3D RPG epic tower shield weapon turnaround (front, back with forearm grip straps, side profile), neutral dark background: Aegis of Kargos's Furnace, colossal volcanic forge tower shield made of blackened obsidian-iron and brushed bronze, glowing molten lava furnace grate core in the center radiating fire fissures, notched jagged metallic rim, AAA game weapon PBR asset, no text.`

---

## 3. FASE 4 — Nó-Zero (Megaestrutura dos Loops · Cap. IV)

> **Cena:** `Game/Assets/Scenes/Scene_NoZero.unity` · **Planeta no Espaço:** `planet_cristal` *(Aetherion / Nó-Zero)* · **Níveis:** `Lv. 30–44`  
> **Zonas (`400 × 400 m`):** `04a Praça dos 11 Minutos` · `04b Avenida dos Reflexos` · `04c Bastilha dos Servidores` · `04d Torre do Metrônomo`  
> **Arte oficial de referência:** `Game/Assets/Resources/Textures/UI/Loading/loading_no_zero.jpg` · **BGM oficial:** `Game/Assets/Resources/Audio/BGM/bgm_no_zero.ogg` ✅  
> **Totais do código (`NoZeroWorldData.cs`):** `92` slots de cenário (`16` `[F]`) + `18` spawns de inimigos = **`110` instâncias** · `43` caminhos drop-in únicos (`40` novos exclusivos + `3` variantes opcionais que já têm `.fbx` base oficial).

### 3.0 O que JÁ EXISTE no projeto (não precisa criar)

| Asset Já Pronto | Caminho Atual em `Game/Assets/Resources/` | Uso em Nó-Zero |
| :--- | :--- | :--- |
| **Rhea Voss (Herói Lendário)** | `Models/Characters/Legendaries/Legendary_06_RheaVoss.fbx` | NPC recrutável em `04a` + aliada Quebradora de Sistemas na party |
| **Arma Única: Desmontadora Vulcânica Divina** | `Models/Weapons/wpn_leg_quebradora.fbx` | Equipada automaticamente em Rhea Voss ao recrutar |
| **Fragmento 4/7 — Cristal do Passado** | `Models/Crystals/cristal_destino_04.fbx` | Altar da vitória no extremo Norte (`04d`) |
| **Mini-Boss: Paladino Abissal Alado (Lv. 42)** | `Models/Monsters/monster_abyssal_paladin.fbx` | Fallback direto já pronto na Bastilha dos Servidores (`04c`, 1×) |
| **Arte de Loading & Trilha BGM** | `Textures/UI/Loading/loading_no_zero.jpg` · `Audio/BGM/bgm_no_zero.ogg` | Tela de transição + trilha quântica da megaestrutura |
| **Diadema Único de Chefe (Fallback Real)** | `Models/Equipment/elm_t3_diadema_astral.fbx` | Modelo atual de `boss_diadema_prisma_nozero` (*Diadema Prismático de Nó-Zero*) |
| **Fallbacks Cyber-Cósmicos & Tráfego Espacial** | `Models/AureaNexo/{Macro,Buildings,Architecture,Tech,Props,NPCs,Vehicles,Ships}/...` (`ship_imperial_merchant_frigate.fbx`) · `Models/VaelMora/...` · `Models/Hangar/Props/...` · `Models/Props/{treasure_chest_anu,super_treasure_chest_anu}.fbx` · `Prefabs/World/PD_CheckpointMonolith.prefab` · `Models/Monsters/{monster_void_beetle,monster_rift_reaper,monster_anu_titan}.fbx` | Fallbacks 3D provisórios de alta resolução em 100% dos 110 pontos da cena |

### 3.1 Monstros & Chefes para Criar — Fase 4 (`4` modelos · `3 P0 · 1 P2 Opcional`)

| # | Prior. | Nome do Asset | Caminho Exato Plug-and-Play (`Game/Assets/Resources/...`) | Dimensão `(X × Y × Z)` / Altura | Inst. | Orçamento / Rig | Fallback Atual |
| :---: | :---: | :--- | :--- | :---: | :---: | :--- | :--- |
| **F4-01** | **P0** | **Sentinela do Ontem · Prismática de Nó-Zero** *(Boss Final Lv. 44 · `04d`)* | `Game/Assets/Resources/Models/NoZero/Bosses/boss_nozero_sentinel_of_yesterday.fbx` | `3,6 × 3,85 × 3,2 m` *(Alt. `3,85 m`)* | 1× | 22k–32k tris + Generic/Humanoid Rig | `Models/Monsters/monster_anu_titan` |
| **F4-02** | **P0** | **Caranguejo-Cristal** *(Mob Lv. 30–41 · `04a/04b/04c/04d`)* | `Game/Assets/Resources/Models/NoZero/Monsters/monster_nozero_crystal_crab.fbx` | `1,9 × 1,65–1,90 × 2,0 m` | 8× | 10k–15k tris + Generic Rig | `Models/Monsters/monster_void_beetle` |
| **F4-03** | **P0** | **Espectro de Loop Quântico** *(Mob Lv. 32–42 · `04a/04b/04c/04d`)* | `Game/Assets/Resources/Models/NoZero/Monsters/monster_nozero_loop_wraith.fbx` | `1,3 × 2,05–2,25 × 1,3 m` | 8× | 12k–17k tris + Generic/Humanoid Rig | `Models/Monsters/monster_rift_reaper` |
| **F4-04** | **P2** *(Opc.)* | **Paladino Abissal Alado — Variante Nó-Zero** *(Mini-Boss Lv. 42 · `04c` · já tem `.fbx` base)* | `Game/Assets/Resources/Models/NoZero/Bosses/miniboss_nozero_abyssal_paladin.fbx` | `2,8 × 3,25 × 2,2 m` *(Alt. `3,25 m`)* | 1× | 18k–26k tris + Humanoid Rig | `Models/Monsters/monster_abyssal_paladin` |

#### Prompts Concept Sheet (Frente / Costas / 3-4) → Escultura 3D — Fase 4 · Monstros & Chefes
- **F4-01 · `boss_nozero_sentinel_of_yesterday`:**  
  `3D RPG final boss concept sheet (front view, back view, 3/4 view), orthographic turnaround, neutral dark studio background: Sentinel of Yesterday, colossal 3.85-meter cosmic-cybernetic temporal warden from megastructure Node-Zero, towering obsidian-glass and brushed-gold humanoid construct, halo of giant interlocking clockwork pendulum rings frozen at 11:00 floating behind its shoulders, prism-crystal chest core radiating cyan-violet holographic light, twin elongated harmonic clock-hand glaives, geometric Anunnaki faceless mirrored visor, AAA sci-fi fantasy PBR game boss, clean silhouette, no text.`
- **F4-02 · `monster_nozero_crystal_crab`:**  
  `3D game monster turnaround sheet (front, side, back, 3/4 view), neutral dark studio background: Node-Zero Crystal Crab, armored hexapedal biomechanical crustacean built from dark obsidian alloy and jagged translucent cyan-violet prism crystal plates, twin heavy crystalline pincer claws glowing with quantum fiber conduits, glowing optic sensor cluster on carapace, sleek sci-fi Anunnaki construct aesthetic, AAA PBR game asset, no text.`
- **F4-03 · `monster_nozero_loop_wraith`:**  
  `3D game enemy turnaround sheet (front, back, 3/4 view), neutral dark studio background: Quantum Loop Wraith from temporal megastructure Node-Zero, hovering ghostly cyber-arcane specter wrapped in tattered obsidian-indigo holo-ribbons and broken gold chronometer rings, glowing cyan-magenta glitching crystal ribcage, faceless mirrored obsidian hood, elongated spectral talons trailing fiber-optic filaments, AAA sci-fi fantasy PBR enemy, no text.`
- **F4-04 · `miniboss_nozero_abyssal_paladin` *(Opcional)*:**  
  `3D RPG mini-boss turnaround sheet (front, back, 3/4 view), T-pose, neutral dark studio background: Node-Zero Quantum variant of the Winged Abyssal Paladin, 3.25-meter imposing armored templar in matte obsidian-violet plate with gilded geometric trim, six-feathered translucent cyan hard-light prism wings, glowing clockwork sigil shield and elongated optic-energy halberd, AAA sci-fi fantasy PBR asset, no text.`

### 3.2 Estruturas & Arquitetura para o Cenário — Fase 4 (`13` modelos · `4 P0 · 7 P1 · 2 P2`)

| # | Prior. | Nome do Asset | Caminho Exato Plug-and-Play (`Game/Assets/Resources/...`) | Dimensão `(X × Y × Z)` | Inst. | Orçamento | Fallback Atual |
| :---: | :---: | :--- | :--- | :---: | :---: | :--- | :--- |
| **F4-05** | **P0** | **Cidadela Colossal do Metrônomo** *(Marco Norte)* | `Game/Assets/Resources/Models/NoZero/Architecture/spire_nozero_metronome_citadel.fbx` | `56 × 98 × 56 m` | 1× | 28k–44k tris | `Models/AureaNexo/Macro/building_macro_central_citadel_conclave_gothic_gold_obsidian_giant_cyan_crystal_spire` |
| **F4-06** | **P0** | **Relógio-Obelisco Congelado em 11:00** *(Praça `04a`)* | `Game/Assets/Resources/Models/NoZero/Architecture/monument_nozero_clock_11_00.fbx` | `8,5 × 13,5 × 8,5 m` | 1× | 12k–18k tris | `Models/AureaNexo/Tech/tech_sovereign_astrolabe_monument` |
| **F4-07** | **P0** | **Barreira de Fase do Metrônomo** **`[F]`** | `Game/Assets/Resources/Models/NoZero/Architecture/gate_nozero_metronome_phase.fbx` | `14,0 × 10,5 × 4,0 m` **`[F] < 24 m`** | 1× | 12k–18k tris | `Models/AureaNexo/Architecture/door_cosmic_portal_arch` |
| **F4-08** | **P0** | **Obelisco Flutuante de Cristal Ciano-Obsidiana** | `Game/Assets/Resources/Models/NoZero/Architecture/obelisk_nozero_chrono_pylon.fbx` | `7,5 × 22 × 7,5 m` | 6× | 8k–14k tris | `Models/AureaNexo/Macro/prop_macro_obelisk_pylon_obsidian_gold_frame_floating_glowing_cyan_crystal_spire` |
| **F4-09** | **P1** | **Rotunda de Vitral Obsidiana-Violeta (`04b`)** | `Game/Assets/Resources/Models/NoZero/Architecture/rotunda_nozero_mirror_hall.fbx` | `38 × 34 × 38 m` | 1× | 20k–30k tris | `Models/AureaNexo/Macro/building_macro_astral_lyceum_rotunda_obsidian_gold_cosmic_purple_stained_glass_dome` |
| **F4-10** | **P1** | **Catedral de Servidores Quânticos (`04c`)** | `Game/Assets/Resources/Models/NoZero/Architecture/bastion_nozero_server_cathedral.fbx` | `40 × 34 × 36 m` | 1× | 20k–30k tris | `Models/AureaNexo/Macro/building_macro_imperial_trade_hall_gothic_arch_hangar_obsidian_gold_glass_roof` |
| **F4-11** | **P1** | **Agulha de Obsidiana & Vidro Espelhado** | `Game/Assets/Resources/Models/NoZero/Architecture/tower_nozero_obsidian_needle.fbx` | `26–28 × 62–74 × 26–28 m` | 4× | 14k–22k tris | `Models/AureaNexo/Buildings/building_noble_spire_house2` |
| **F4-12** | **P1** | **Arco das Pontes de Fibra Óptica & Viaduto** | `Game/Assets/Resources/Models/NoZero/Architecture/arch_nozero_bridge_span.fbx` | `18–20 × 11,5–12,5 × 4,2–4,4 m` | 4× | 8k–14k tris | `Models/AureaNexo/Architecture/arch_bridge_vault_gate` |
| **F4-13** | **P1** | **Pilar de Espelho Prismático (`04b`)** | `Game/Assets/Resources/Models/NoZero/Architecture/mirror_nozero_prism_pillar.fbx` | `3,8 × 11,5 × 3,8 m` | 6× | 5k–9k tris | `Models/VaelMora/arena_pilar_cristal` |
| **F4-14** | **P1** | **Arco Portal da Avenida dos Reflexos (`04b`)** | `Game/Assets/Resources/Models/NoZero/Architecture/arch_nozero_reflection_portal.fbx` | `14 × 11 × 3,8 m` | 1× | 8k–14k tris | `Models/VaelMora/portao_de_luz_arco` |
| **F4-15** | **P1** | **Nicho Prismático da Arena do Pêndulo (`04d`)** | `Game/Assets/Resources/Models/NoZero/Architecture/arch_nozero_pendulum_niche.fbx` | `7,5 × 10,5 × 5,0 m` | 4× | 6k–11k tris | `Models/VaelMora/arena_nicho_arco` |
| **F4-16** | **P2** | **Moldura-Espelho de Vitral da Avenida (`04b`)** | `Game/Assets/Resources/Models/NoZero/Architecture/arch_nozero_mirror_frame.fbx` | `10 × 9,5 × 3,2 m` | 2× | 6k–10k tris | `Models/AureaNexo/Architecture/door_stained_glass_arch` |
| **F4-17** | **P2** | **Pedestal Anelar Prismático do Pêndulo (`04d`)** | `Game/Assets/Resources/Models/NoZero/Architecture/pedestal_nozero_prism_ring.fbx` | `3,2 × 4,5 × 3,2 m` | 2× | 4k–7k tris | `Models/VaelMora/pedestal_prisma_secundario` |

#### Prompts Concept Sheet → Escultura 3D — Fase 4 · Estruturas & Arquitetura
- **F4-05 · `spire_nozero_metronome_citadel`:**  
  `3D sci-fi monumental landmark turnaround (front, side, 3/4 view), neutral dark background: colossal 98-meter Central Metronome Citadel of megastructure Node-Zero, towering gothic-futuristic obsidian-black spire inlaid with brushed gold ribs, giant suspended glowing cyan-violet pendulum core visible inside open structural arches, floating concentric holographic time rings circling the crown, AAA cosmic Anunnaki architecture, watertight mesh, no text.`
- **F4-06 · `monument_nozero_clock_11_00`:**  
  `3D sci-fi environment hero landmark (front, side, 3/4 view), neutral dark background: monumental 13.5-meter obsidian and gold clock-obelisk frozen at 11:00 for Node-Zero plaza, stepped circular dark marble plinth, tall beveled crystal-obsidian dial face with illuminated cyan-gold clock hands locked at eleven o'clock, floating brass gyroscopic astrolabe rings around the apex, AAA PBR asset, no text.`
- **F4-07 · `gate_nozero_metronome_phase`:**  
  `3D interactive game gate asset (front, back, 3/4 view), neutral dark background: 14-meter wide cosmic-tech Metronome Phase Barrier gate, twin curved obsidian-and-gold pylon columns framing an interlocking shimmering violet-cyan hard-light temporal energy barrier with concentric clockwork seal rings in the center, clean passable frame, AAA PBR prop, no text.`
- **F4-08 · `obelisk_nozero_chrono_pylon`:**  
  `3D sci-fi architectural monolith (front, 3/4 view), neutral dark background: 22-meter floating Chrono-Pylon obelisk from Node-Zero, dark faceted obsidian-titanium outer cage inlaid with gold geometric lines suspending an elongated levitating glowing cyan crystal spire down its hollow axis, subtle energy arcs, AAA modular landmark, no text.`
- **F4-09 · `rotunda_nozero_mirror_hall`:**  
  `3D sci-fi architectural landmark (front, 3/4 view), neutral dark background: grand obsidian and gold geodesic Mirror Hall rotunda dome, sweeping gothic-futuristic arches filled with luminous violet-indigo reflective stained glass panels, polished mirror-like stone buttresses, glowing cyan cornice trim, AAA cosmic-cyberpunk architecture, no text.`
- **F4-10 · `bastion_nozero_server_cathedral`:**  
  `3D sci-fi architectural landmark (front, side, 3/4 view), neutral dark background: monumental Quantum Server Cathedral bastion, cavernous brutalist-gothic obsidian-steel hangar hall with towering vertical cooling fins, glowing turquoise fiber-optic conduit galleries along the facade, gold Anunnaki roof trusses and smoked glass skylight, AAA environment building, no text.`
- **F4-11 · `tower_nozero_obsidian_needle`:**  
  `3D sci-fi architectural asset (front, side, 3/4 view), neutral dark background: razor-sharp towering obsidian and mirrored-glass needle skyscraper spire from Node-Zero, angular geometric facets, vertical strips of glowing cyan and violet neon data lines, gold crown antenna, AAA sci-fi megastructure skyline tower, no text.`
- **F4-12 · `arch_nozero_bridge_span`:**  
  `3D modular environment bridge arch (front, side, 3/4 view), neutral dark background: sleek 20-meter sci-fi obsidian and brushed-gold vaulted bridge arch spanning a temporal chasm, glowing cyan optic-fiber veins running along the inner ribs, crystalline keystone emblem at the apex, clean open passage beneath, AAA PBR asset, no text.`
- **F4-13 · `mirror_nozero_prism_pillar`:**  
  `3D modular architectural prop (front, side, 3/4 view), neutral dark background: 11.5-meter tall faceted mirror-prism avenue pillar from Node-Zero, dark obsidian fluted column base transitioning into reflective chrome-glass geometric prisms with glowing cyan-violet beveled edges and gold trim collars, AAA game asset, no text.`
- **F4-14 · `arch_nozero_reflection_portal`:**  
  `3D environment architectural archway (front, back, 3/4 view), neutral dark background: ornate 14-meter obsidian and silver-mirror portal arch marking the Avenue of Reflections, twin faceted prism pilasters crowned by a crescent clockwork arch emitting soft cyan-violet refraction light, clean walkthrough opening, AAA PBR asset, no text.`
- **F4-15 · `arch_nozero_pendulum_niche`:**  
  `3D architectural arena prop (front, side, 3/4 view), neutral dark background: sculpted 10.5-meter curved obsidian-and-gold ceremonial arena alcove niche, faceted translucent violet crystal backing panel with illuminated harmonic wave engravings, stepped marble plinth, AAA boss arena modular piece, no text.`
- **F4-16 · `arch_nozero_mirror_frame`:**  
  `3D sci-fi architectural wall prop (front, 3/4 view), neutral dark background: monumental 10-meter ornate vertical mirror archway frame in dark obsidian and filigree gold holding a deep swirling reflective violet-indigo mirror glass surface with subtle frozen ripple reflections, AAA PBR environment asset, no text.`
- **F4-17 · `pedestal_nozero_prism_ring`:**  
  `3D sci-fi environment prop (front, 3/4 view), neutral dark background: 4.5-meter ceremonial obsidian and gold hexagonal pedestal supporting twin hovering counter-angled brass and cyan-crystal prism rings, subtle harmonic light core at the center, AAA PBR asset, no text.`

### 3.3 Outras Coisas para Compor o Mapa em Geral — Fase 4 (`26` drop-ins 3D + `1` Equipamento Único Bônus)

| # | Prior. | Subtipo | Nome do Asset | Caminho Exato Plug-and-Play (`Game/Assets/Resources/...`) | Dimensão `(X × Y × Z)` | Inst. | Orçamento / Rig | Fallback Atual |
| :---: | :---: | :--- | :--- | :--- | :---: | :---: | :--- | :--- |
| **F4-18** | **P0** | NPC Dilema | **Violinista Solenne** *(Dilema Moral `04b`)* **`[F]`** | `Game/Assets/Resources/Models/NoZero/NPCs/npc_nozero_solenne_violinist.fbx` | `1,0 × 1,78 × 1,0 m` **`[F] < 24 m`** | 1× | 14k–20k tris + Humanoid | `Models/Characters/Classes/Class_17_TecelaNeon` |
| **F4-19** | **P0** | Enigma `[F]` | **Torre de Frequência Grave (1/3)** **`[F]`** | `Game/Assets/Resources/Models/NoZero/Tech/tower_nozero_freq_low.fbx` | `3,0 × 5,2 × 3,0 m` **`[F] < 24 m`** | 1× | 6k–10k tris | `Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar` |
| **F4-20** | **P0** | Enigma `[F]` | **Torre de Frequência Média (2/3)** **`[F]`** | `Game/Assets/Resources/Models/NoZero/Tech/tower_nozero_freq_mid.fbx` | `3,0 × 5,2 × 3,0 m` **`[F] < 24 m`** | 1× | 6k–10k tris | `Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar` |
| **F4-21** | **P0** | Enigma `[F]` | **Torre de Frequência Aguda (3/3)** **`[F]`** | `Game/Assets/Resources/Models/NoZero/Tech/tower_nozero_freq_high.fbx` | `3,0 × 5,2 × 3,0 m` **`[F] < 24 m`** | 1× | 6k–10k tris | `Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar` |
| **F4-22** | **P1** | NPC Civil | **Cidadão Congelado no Loop A** | `Game/Assets/Resources/Models/NoZero/NPCs/npc_nozero_loop_citizen_a.fbx` | `0,95 × 1,75 × 0,95 m` | 2× | 10k–14k tris + Humanoid | `Models/AureaNexo/NPCs/npc_cosmic_imperial_scholar` |
| **F4-23** | **P1** | NPC Civil | **Cidadão Congelado no Loop B** | `Game/Assets/Resources/Models/NoZero/NPCs/npc_nozero_loop_citizen_b.fbx` | `0,95 × 1,75 × 0,95 m` | 1× | 10k–14k tris + Humanoid | `Models/AureaNexo/NPCs/npc_elven_noble_diplomat` |
| **F4-24** | **P1** | Estação `[F]` | **Estação Harmônica de Cura (`04b`)** **`[F]`** | `Game/Assets/Resources/Models/NoZero/Tech/station_nozero_harmonic_heal.fbx` | `3,4 × 2,4 × 2,4 m` **`[F] < 24 m`** | 1× | 6k–10k tris | `Models/AureaNexo/Tech/tech_lyceum_holographic_study_desk` |
| **F4-25** | **P1** | Extração `[F]` | **Pad de Extração Orbital para Nave-Mãe** **`[F]`** | `Game/Assets/Resources/Models/NoZero/Tech/beacon_nozero_extraction_pad.fbx` | `3,4 × 4,6 × 3,4 m` **`[F] < 24 m`** | 1× | 6k–10k tris | `Models/AureaNexo/Tech/tech_astral_fast_travel_beacon` |
| **F4-26** | **P1** | Checkpoint `[F]` | **Monólito de Checkpoint Quântico** **`[F]`** | `Game/Assets/Resources/Models/NoZero/Props/checkpoint_nozero_monolith.fbx` | `2,6 × 3,0 × 2,6 m` **`[F] < 24 m`** | 3× | 5k–9k tris | `Prefabs/World/PD_CheckpointMonolith` |
| **F4-27** | **P1** | Tech | **Esfera Armilar / Giroscópio Temporal** | `Game/Assets/Resources/Models/NoZero/Tech/core_nozero_temporal_gyro.fbx` | `5,4–7,0 × 6,6–8,8 × 5,4–7,0 m` | 3× | 10k–16k tris | `Models/AureaNexo/Tech/tech_lyceum_celestial_armillary_sphere` |
| **F4-28** | **P1** | Tech | **Rack de Servidor Quântico (`04c`)** | `Game/Assets/Resources/Models/NoZero/Tech/server_nozero_quantum_rack.fbx` | `3,4 × 4,2 × 2,8 m` | 6× | 5k–8k tris | `Models/Hangar/Props/hangar_forge_console` |
| **F4-29** | **P1** | Tech | **Contêiner de Memória Cristalina (`04c`)** | `Game/Assets/Resources/Models/NoZero/Tech/rack_nozero_memory_cell.fbx` | `4,2 × 3,0 × 3,2 m` | 4× | 4k–7k tris | `Models/AureaNexo/Tech/tech_crystal_energy_cargo_container` |
| **F4-30** | **P1** | Ambiente | **Obelisco de Estilhaço Flutuante das Fendas** | `Game/Assets/Resources/Models/NoZero/Props/prop_nozero_floating_shard_obelisk.fbx` | `9,0 × 24,0 × 9,0 m` | 6× | 6k–10k tris | `Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk` |
| **F4-31** | **P2** | Tech | **Scanner de Relé Cronológico (`04c`)** | `Game/Assets/Resources/Models/NoZero/Tech/scanner_nozero_chronos_relay.fbx` | `4,8 × 5,8 × 4,8 m` | 1× | 6k–10k tris | `Models/VaelMora/scanner_outpost` |
| **F4-32** | **P2** | Tech | **Braço Robótico Tecelão de Fibra Óptica (`04c`)** | `Game/Assets/Resources/Models/NoZero/Tech/arm_nozero_fiber_loom.fbx` | `4,5 × 6,0 × 4,5 m` | 2× | 6k–10k tris | `Models/Hangar/Props/hangar_robot_arms` |
| **F4-33** | **P2** | Baú `[F]` | **Baú Quântico de Dados** **`[F]`** | `Game/Assets/Resources/Models/NoZero/Props/chest_nozero_quantum_cache.fbx` | `2,0 × 1,5 × 1,6 m` **`[F] < 24 m`** | 3× | 3k–6k tris | `Models/Props/treasure_chest_anu` |
| **F4-34** | **P2** | Super Baú `[F]` | **Super Baú Cofre do Metrônomo** **`[F]`** | `Game/Assets/Resources/Models/NoZero/Props/super_chest_nozero_metronome_vault.fbx` | `2,4 × 1,9 × 2,0 m` **`[F] < 24 m`** | 1× | 5k–8k tris | `Models/Props/super_treasure_chest_anu` |
| **F4-35** | **P2** | Prop | **Escultura de Vidro Espelhado A (`04b`)** | `Game/Assets/Resources/Models/NoZero/Props/prop_nozero_glass_sculpture_a.fbx` | `5,5 × 8,2 × 5,5 m` | 1× | 5k–9k tris | `Models/VaelMora/arvore_vidro_a` |
| **F4-36** | **P2** | Prop | **Escultura de Vidro Espelhado B (`04b`)** | `Game/Assets/Resources/Models/NoZero/Props/prop_nozero_glass_sculpture_b.fbx` | `5,5 × 8,2 × 5,5 m` | 1× | 5k–9k tris | `Models/VaelMora/arvore_vidro_b` |
| **F4-37** | **P2** | Prop | **Fonte de Água Congelada no Minuto 11 (`04b`)** | `Game/Assets/Resources/Models/NoZero/Props/prop_nozero_chrono_fountain.fbx` | `7,2 × 4,8 × 7,2 m` | 1× | 7k–11k tris | `Models/AureaNexo/Props/prop_district_crystal_fountain` |
| **F4-38** | **P2** | Prop | **Estátua de Sentinela Alada do Metrônomo** | `Game/Assets/Resources/Models/NoZero/Props/prop_nozero_sentinel_statue.fbx` | `4,2 × 7,6 × 4,2 m` | 2× | 8k–12k tris | `Models/AureaNexo/Props/prop_winged_guardian_statue` |
| **F4-39** | **P2** | Iluminação | **Lanterna Neon-Cristalina das Praças** | `Game/Assets/Resources/Models/NoZero/Props/prop_nozero_neon_lantern.fbx` | `1,8 × 4,6 × 1,8 m` | 8× | 2k–4k tris | `Models/AureaNexo/Props/prop_crystal_lantern_cage` |
| **F4-40** | **P2** | Prop | **Nódulo de Cristal Quântico** | `Game/Assets/Resources/Models/NoZero/Props/prop_nozero_quantum_node.fbx` | `3,0 × 3,2 × 3,0 m` | 4× | 2,5k–5k tris | `Models/VaelMora/cristal_ciano_nodulo` |
| **F4-41** | **P2** | Veículo | **Ônibus Espacial de Trânsito Congelado em 11:00** | `Game/Assets/Resources/Models/NoZero/Props/vehicle_nozero_frozen_shuttle.fbx` | `6,2 × 3,8 × 9,5 m` | 1× | 10k–16k tris | `Models/AureaNexo/Vehicles/vehicle_imperial_transit_shuttle` |
| **F4-42** | **P2** *(Opc.)* | NPC Herói `[F]` | **Rhea Voss (Variante Neon-Loop)** **`[F]`** *(já usa `Legendary_06_RheaVoss.fbx`)* | `Game/Assets/Resources/Models/NoZero/NPCs/npc_nozero_rhea_voss.fbx` | `1,0 × 1,85 × 1,0 m` **`[F] < 24 m`** | 1× | 16k–22k tris + Humanoid | `Models/Characters/Legendaries/Legendary_06_RheaVoss` |
| **F4-43** | **P2** *(Opc.)* | Altar `[F]` | **Altar Cronológico do Cristal do Passado 4/7** **`[F]`** *(já usa `cristal_destino_04.fbx`)* | `Game/Assets/Resources/Models/NoZero/Props/altar_nozero_crystal_04.fbx` | `2,4 × 4,2 × 2,4 m` **`[F] < 24 m`** | 1× | 5k–9k tris | `Models/Crystals/cristal_destino_04` |
| **F4-B1** | **P2** *(Bônus)* | Drop Boss | **Diadema Prismático de Nó-Zero** *(Equipável · atualizar `BossUniqueItemRules.cs`)* | `Game/Assets/Resources/Models/Equipment/boss_diadema_prisma_nozero.fbx` | `0,32 × 0,24 × 0,32 m` | Drop | 3k–6k tris | `Models/Equipment/elm_t3_diadema_astral` |

#### Prompts Concept Sheet → Escultura 3D — Fase 4 · Outras Coisas
- **F4-18 · `npc_nozero_solenne_violinist`:**  
  `3D RPG NPC character turnaround sheet (front, back, 3/4 view), T-pose, neutral dark background: Violinist Solenne from Node-Zero, graceful young musician caught in a neural time-loop, flowing dark indigo-and-silver futuristic concert coat with delicate glowing cyan fiber-optic neural conduits braided along her spine and collar, holding a sleek translucent crystal-and-gold cybernetic violin at her side, serene wistful expression, AAA sci-fi PBR character, no text.`
- **F4-19 · `tower_nozero_freq_low`:**  
  `3D interactive puzzle tower prop (front, side, 3/4 view), neutral dark background: Low-Frequency Resonance Tower (Bass) from Node-Zero, 5.2-meter heavy octagonal obsidian-titanium pillar with broad deep-violet sub-harmonic acoustic resonance plates and thick glowing indigo crystal bass coils vibrating near the base, gold Anunnaki tuning dial, AAA sci-fi prop, no text.`
- **F4-20 · `tower_nozero_freq_mid`:**  
  `3D interactive puzzle tower prop (front, side, 3/4 view), neutral dark background: Mid-Frequency Resonance Tower from Node-Zero, 5.2-meter sleek obsidian and brushed-gold acoustic column with three mid-mounted rotating mirrored glass prism lenses and glowing turquoise harmonic wave rings floating around the shaft, AAA sci-fi prop, no text.`
- **F4-21 · `tower_nozero_freq_high`:**  
  `3D interactive puzzle tower prop (front, side, 3/4 view), neutral dark background: High-Frequency Resonance Tower (Treble) from Node-Zero, 5.2-meter slender needle-crowned obsidian spire with delicate golden tuning-fork spires at the apex radiating brilliant white-cyan holographic waveform arcs, crystal emitter core, AAA sci-fi prop, no text.`
- **F4-22 · `npc_nozero_loop_citizen_a`:**  
  `3D RPG NPC character turnaround sheet (front, back, 3/4 view), T-pose, neutral dark background: Node-Zero citizen frozen in an 11-minute nostalgic loop (variant A), sleek dark slate and silver futuristic scholar attire with subtle glowing cyan chronometer lapel pin and soft holographic time-glitch shimmer along cuffs, realistic AAA sci-fi PBR character, no text.`
- **F4-23 · `npc_nozero_loop_citizen_b`:**  
  `3D RPG NPC character turnaround sheet (front, back, 3/4 view), T-pose, neutral dark background: Node-Zero citizen frozen in an 11-minute nostalgic loop (variant B), elegant cosmic-cyberpunk noble overcoat in deep plum-obsidian and brushed gold trim, translucent prism monocle visor, peaceful distant expression, AAA sci-fi PBR character, no text.`
- **F4-24 · `station_nozero_harmonic_heal`:**  
  `3D interactive healing station prop (front, side, 3/4 view), neutral dark background: Node-Zero Harmonic Restoration Console, sleek curved dark obsidian and gold desk topped with a hovering golden-cyan crystalline tuning crystal and concentric healing soundwave holo-rings, emerald-cyan light emitters, AAA PBR game asset, no text.`
- **F4-25 · `beacon_nozero_extraction_pad`:**  
  `3D interactive sci-fi prop (front, 3/4 view), neutral dark background: Node-Zero Orbital Mothership Extraction Beacon, polished obsidian and gold hexagonal teleport plinth with four angled crystal resonator prongs projecting a vertical cyan-violet beam core, Anunnaki astrolabe engravings, AAA PBR prop, no text.`
- **F4-26 · `checkpoint_nozero_monolith`:**  
  `3D interactive checkpoint shrine (front, 3/4 view), neutral dark background: Node-Zero Quantum Checkpoint Monolith, tall faceted black obsidian obelisk wrapped in floating brass clockwork rings and vertical glowing cyan-violet temporal runes, stepped geometric pedestal, AAA PBR game prop, no text.`
- **F4-27 · `core_nozero_temporal_gyro`:**  
  `3D sci-fi monumental machine (front, side, 3/4 view), neutral dark background: colossal 7.5-meter Temporal Armillary Gyroscope Core for Node-Zero quantum servers, multiple nested brushed-gold and dark titanium celestial rings spinning around a blazing cyan-violet quantum crystal sphere mounted on a heavy obsidian pedestal, AAA PBR asset, no text.`
- **F4-28 · `server_nozero_quantum_rack`:**  
  `3D sci-fi environment prop (front, side, back, 3/4 view), neutral dark background: 4.2-meter tall Quantum Server Rack monolith from Node-Zero, sleek obsidian-black chassis housing stacked translucent cyan crystal memory blades, vertical magenta-blue fiber-optic cabling bundles and subtle gold trim vents, AAA cyberpunk-cosmic asset, no text.`
- **F4-29 · `rack_nozero_memory_cell`:**  
  `3D sci-fi tech prop (front, side, 3/4 view), neutral dark background: armored Crystalline Memory Storage Container from Node-Zero, horizontal matte-black alloy housing with ribbed gold clamps locking glowing translucent cyan-violet data crystal cylinders inside an armored glass viewport, AAA PBR prop, no text.`
- **F4-30 · `prop_nozero_floating_shard_obelisk`:**  
  `3D sci-fi environment landmark (front, 3/4 view), neutral dark background: 24-meter fractured floating obsidian and glowing cyan crystal monolith cluster suspended over a temporal void rift, geometric jagged shards levitating in vertical alignment with subtle gold Anunnaki bands, AAA PBR environment asset, no text.`
- **F4-31 · `scanner_nozero_chronos_relay`:**  
  `3D sci-fi tech prop (front, side, 3/4 view), neutral dark background: 5.8-meter Chronos Relay Dish Scanner outpost, tripod dark obsidian tower supporting a faceted golden-glass parabolic temporal sensor array with glowing cyan holographic telemetry rings, AAA PBR asset, no text.`
- **F4-32 · `arm_nozero_fiber_loom`:**  
  `3D sci-fi machinery prop (front, side, 3/4 view), neutral dark background: 6-meter articulated Quantum Optic-Fiber Weaving Robotic Arm, sleek obsidian and brushed-gold precision mechanical joints holding a glowing violet-cyan laser loom head weaving luminous filaments, bolted hexagonal base, AAA PBR asset, no text.`
- **F4-33 · `chest_nozero_quantum_cache`:**  
  `3D RPG loot chest prop (front, 3/4 view), neutral dark background: Node-Zero Quantum Data Cache treasure chest, faceted dark obsidian alloy casket with brushed gold geometric filigree, glowing cyan-violet holographic keypad lock bar across the lid, AAA PBR prop, no text.`
- **F4-34 · `super_chest_nozero_metronome_vault`:**  
  `3D RPG epic vault chest prop (front, 3/4 view), neutral dark background: ornate Metronome Vault Super Chest, royal obsidian and mirror-gold Anunnaki reliquary with miniature interlocking clockwork gear crest on the lid, pulsing cyan-magenta crystal core lock, AAA PBR hero prop, no text.`
- **F4-35 · `prop_nozero_glass_sculpture_a`:**  
  `3D sci-fi decorative art sculpture (front, 3/4 view), neutral dark background: 8.2-meter tall abstract branching mirrored-glass tree sculpture on a sleek black obsidian plinth, razor-clean crystalline branches refracting cyan and violet light with delicate gold wire veins, AAA environment prop, no text.`
- **F4-36 · `prop_nozero_glass_sculpture_b`:**  
  `3D sci-fi decorative art sculpture (front, 3/4 view), neutral dark background: 8.2-meter spiraling hourglass-inspired blown-glass and brushed-gold sculpture for Node-Zero Avenue of Reflections, frozen translucent cyan-violet glass ribbons rising from an obsidian marble base, AAA environment prop, no text.`
- **F4-37 · `prop_nozero_chrono_fountain`:**  
  `3D sci-fi environment prop (front, top-3/4 view), neutral dark background: 7.2-meter circular Frozen Time Fountain in black obsidian and gold, crystal-clear water arcs completely frozen mid-splash like sculpted translucent cyan glass droplets suspended above a mirrored pool basin, AAA PBR centerpiece, no text.`
- **F4-38 · `prop_nozero_sentinel_statue`:**  
  `3D sci-fi monumental statue (front, side, back, 3/4 view), neutral dark background: 7.6-meter Winged Temporal Sentinel Guardian Statue carved from polished obsidian stone and gilded bronze, geometric stylized wings folded around an upright hourglass staff, serene faceless helm, stepped plinth, AAA PBR asset, no text.`
- **F4-39 · `prop_nozero_neon_lantern`:**  
  `3D sci-fi streetlamp prop (front, 3/4 view), neutral dark background: 4.6-meter tall Node-Zero geometric neon-crystal street lantern, slender dark obsidian post with brushed-gold filigree cage suspending a glowing floating cyan-violet elongated crystal prism, AAA modular lighting prop, no text.`
- **F4-40 · `prop_nozero_quantum_node`:**  
  `3D sci-fi environment prop (front, 3/4 view), neutral dark background: 3.2-meter cluster of faceted glowing cyan-violet quantum crystals erupting from an obsidian hexagonal socket collar with gold circuit engravings, AAA PBR prop, no text.`
- **F4-41 · `vehicle_nozero_frozen_shuttle`:**  
  `3D sci-fi vehicle prop (front, side, back, 3/4 view), neutral dark background: 9.5-meter sleek futuristic civic transit hover-shuttle frozen mid-departure at minute 11:00, streamlined glossy obsidian-white hull with brushed gold trim, tinted violet panoramic cabin glass, glowing idle cyan thruster rings, AAA sci-fi vehicle PBR asset, no text.`
- **F4-42 · `npc_nozero_rhea_voss` *(Opcional)*:**  
  `3D RPG legendary hero turnaround sheet (front, back, 3/4 view), T-pose, neutral dark background: Rhea Voss, fearless System Breaker rebel in Node-Zero neon-loop attire, cropped tactical dark obsidian jacket with glowing cyan-magenta circuit seams, armored bracers with holographic slicer-gauntlet, confident stance, AAA sci-fi PBR character, no text.`
- **F4-43 · `altar_nozero_crystal_04` *(Opcional)*:**  
  `3D game quest shrine asset (front, 3/4 view), neutral dark background: ornate Node-Zero obsidian and gold chronometer altar pedestal holding a levitating radiant sapphire-violet faceted Crystal of the Past inside delicate rotating astrolabe rings, footprint under 3 meters, AAA PBR prop, no text.`
- **F4-B1 · `boss_diadema_prisma_nozero` *(Bônus Drop Boss)*:**  
  `3D RPG epic headgear turnaround (front, side, back, 3/4 view), neutral dark background: Prismatic Diadem of Node-Zero, sleek royal obsidian-and-gold geometric circlet crown inlaid with floating triangular cyan-violet prism crystals forming a delicate temporal halo, AAA PBR equipment showcase asset, no text.`

---

## 4. FASE 5 — Miragem de Vidro (Oráculo Silencioso · Cap. V)

> **Cena:** `Game/Assets/Scenes/Scene_MiragemDeVidro.unity` · **Planeta no Espaço:** `planet_duna` *(Kharak Duna / Miragem)* · **Níveis:** `Lv. 54–68`  
> **Zonas (`400 × 400 m`):** `05a Ponte de Correntes` · `05b Pátio do Tabuleiro` · `05c Cripta Branca` · `05d Labirinto Psíquico & Arena do Oráculo Silencioso`  
> **Arte oficial de referência:** `Game/Assets/Resources/Textures/UI/Loading/loading_miragem_vidro.jpg` · **BGM oficial:** `Game/Assets/Resources/Audio/BGM/bgm_miragem_vidro.ogg` ✅  
> **Totais do código (`MiragemWorldData.cs`):** `89` slots de cenário (`16` `[F]`) + `17` spawns de inimigos = **`106` instâncias** · `36` caminhos drop-in únicos (`31` novos exclusivos + `5` variantes opcionais que já têm `.fbx` base oficial).

### 4.0 O que JÁ EXISTE no projeto (não precisa criar)

| Asset Já Pronto | Caminho Atual em `Game/Assets/Resources/` | Uso em Miragem de Vidro |
| :--- | :--- | :--- |
| **Lucien Vey (Herói Lendário)** | `Models/Characters/Legendaries/Legendary_04_LucienVey.fbx` | NPC recrutável em `05a` + aliado Inquisidor Psiônico na party |
| **Arma Única: Rapieira Neural do Inquisidor** | `Models/Weapons/wpn_leg_inquisidor.fbx` | Equipada automaticamente em Lucien Vey ao recrutar |
| **Fragmento 5/7 — Cristal do Futuro** | `Models/Crystals/cristal_destino_05.fbx` | Altar da vitória no extremo Norte (`05d`) |
| **Besouro do Vazio (Lv. 54–61)** | `Models/Monsters/monster_void_beetle.fbx` | Fallback `.fbx` dedicado já ativo em `05a` e `05b` (5×) |
| **Escorpião-Fóton das Dunas (Lv. 56–64)** | `Models/Monsters/monster_photon_scorpion.fbx` | Fallback `.fbx` dedicado já ativo em `05a`, `05b` e `05c` (6×) |
| **Olho Abissal Flutuante (Lv. 62–66)** | `Models/Monsters/monster_abyssal_eye.fbx` | Fallback `.fbx` dedicado já ativo em `05c` e `05d` (4×) |
| **Arte de Loading & Trilha BGM** | `Textures/UI/Loading/loading_miragem_vidro.jpg` · `Audio/BGM/bgm_miragem_vidro.ogg` | Tela de transição + trilha etérea do Oráculo Silencioso |
| **Coroa Única de Chefe (Fallback Real)** | `Models/Equipment/elm_t4_coroa_estelar.fbx` | Modelo atual de `boss_coroa_oraculo_miragem` (*Coroa do Oráculo da Miragem*) |
| **Fallbacks de Mosteiro & Fauna Etérea Aérea** | `Models/AureaNexo/{Macro,Buildings,Architecture,Tech,Props,NPCs,Fauna}/...` (`fauna_ether_manta_ray.fbx` / `fauna_prism_imperial_owl.fbx`) · `Models/VaelMora/...` · `Models/KharDun/{treasure_chest_anu,super_treasure_chest_anu}.fbx` · `Prefabs/World/PD_CheckpointMonolith.prefab` · `Models/Monsters/{monster_eclipse_hollow_knight,monster_shadow_inquisitor}.fbx` | Fauna aérea, colunas de mármore, árvores de vidro e fallbacks provisórios dos 106 pontos da cena |

### 4.1 Monstros & Chefes para Criar — Fase 5 (`5` modelos · `2 P0 · 3 P2 Opcionais`)

| # | Prior. | Nome do Asset | Caminho Exato Plug-and-Play (`Game/Assets/Resources/...`) | Dimensão `(X × Y × Z)` / Altura | Inst. | Orçamento / Rig | Fallback Atual |
| :---: | :---: | :--- | :--- | :---: | :---: | :--- | :--- |
| **F5-01** | **P0** | **Parasita Psíquico da Noite Eterna** *(Boss Final Lv. 68 · `05d`)* | `Game/Assets/Resources/Models/MiragemDeVidro/Bosses/boss_miragem_psychic_parasite.fbx` | `3,8 × 3,70 × 3,5 m` *(Alt. `3,70 m`)* | 1× | 22k–32k tris + Generic Rig | `Models/Monsters/monster_shadow_inquisitor` |
| **F5-02** | **P0** | **Esfinge de Vidro da Miragem** *(Mini-Boss Lv. 65 · `05c`)* | `Game/Assets/Resources/Models/MiragemDeVidro/Bosses/boss_miragem_oracle_sphinx.fbx` | `3,4 × 3,45 × 4,4 m` *(Alt. `3,45 m`)* | 1× | 20k–28k tris + Generic Rig | `Models/Monsters/monster_eclipse_hollow_knight` |
| **F5-03** | **P2** *(Opc.)* | **Besouro do Vazio Vitrificado** *(Mob Lv. 54–61 · `05a/05b` · já tem `.fbx` base)* | `Game/Assets/Resources/Models/MiragemDeVidro/Monsters/monster_miragem_void_beetle.fbx` | `1,8 × 1,75–1,90 × 2,1 m` | 5× | 10k–15k tris + Generic Rig | `Models/Monsters/monster_void_beetle` |
| **F5-04** | **P2** *(Opc.)* | **Escorpião-Fóton Espelhado** *(Mob Lv. 56–64 · `05a/05b/05c` · já tem `.fbx` base)* | `Game/Assets/Resources/Models/MiragemDeVidro/Monsters/monster_miragem_photon_scorpion.fbx` | `2,0 × 1,85–2,05 × 2,6 m` | 6× | 12k–17k tris + Generic Rig | `Models/Monsters/monster_photon_scorpion` |
| **F5-05** | **P2** *(Opc.)* | **Olho Abissal Profético** *(Mob Lv. 62–66 · `05c/05d` · já tem `.fbx` base)* | `Game/Assets/Resources/Models/MiragemDeVidro/Monsters/monster_miragem_abyssal_eye.fbx` | `1,9 × 2,10–2,20 × 1,9 m` | 4× | 10k–15k tris + Generic Rig | `Models/Monsters/monster_abyssal_eye` |

#### Prompts Concept Sheet (Frente / Costas / 3-4) → Escultura 3D — Fase 5 · Monstros & Chefes
- **F5-01 · `boss_miragem_psychic_parasite`:**  
  `3D RPG final boss concept sheet (front view, back view, 3/4 view), orthographic turnaround, neutral dark studio background: Psychic Parasite of Eternal Night, terrifying 3.7-meter eldritch-cosmic mind entity hijacking a white-marble and gold monastery oracle, levitating skeletal-porcelain torso fused with crystalline amethyst neural tendrils and shattered mirrored glass shards forming a jagged crown of floating eye-mirrors, blindfolded porcelain oracle mask split open to reveal a pulsing ultraviolet psychic abyss core, draped in frayed white-gold monastic ribbons, AAA cosmic dark-fantasy PBR boss, clean silhouette, no text.`
- **F5-02 · `boss_miragem_oracle_sphinx`:**  
  `3D RPG mini-boss concept sheet (front, side, back, 3/4 view), orthographic turnaround, neutral dark studio background: Mirage Glass Sphinx guarding the White Crypt, majestic 3.45-meter leonine guardian sculpted from translucent frosted crystal glass, polished white marble and ornate Anunnaki gold filigree, soaring geometric stained-glass wings glowing amethyst and gold, serene blindfolded alabaster sphinx face with floating golden prophetic halo, razor crystal claws, AAA sci-fi mythic PBR boss, no text.`
- **F5-03 · `monster_miragem_void_beetle` *(Opcional)*:**  
  `3D game monster turnaround sheet (front, side, back, 3/4 view), neutral dark studio background: Vitrified Mirage variant of the Void Beetle, sleek desert-glass scarab carapace made of glossy obsidian-gold mirror plates and translucent amethyst crystal wing-shells, glowing sand-gold and violet psychic fissures along mandibles, AAA sci-fi fantasy PBR asset, no text.`
- **F5-04 · `monster_miragem_photon_scorpion` *(Opcional)*:**  
  `3D game monster turnaround sheet (front, side, back, 3/4 view), neutral dark studio background: Mirrored Mirage variant of the Dune Photon Scorpion, articulated white-gold ceramic and reflective prism-glass exoskeleton, curved crystalline stinger tail housing an incandescent golden-violet refraction lens, sharp mirrored pincers, AAA sci-fi fantasy PBR asset, no text.`
- **F5-05 · `monster_miragem_abyssal_eye` *(Opcional)*:**  
  `3D game enemy turnaround sheet (front, side, back, 3/4 view), neutral dark studio background: Prophetic Oracle variant of the Floating Abyssal Eye, levitating golden astrolabe ring framing a faceted smoked-glass ocular sphere with a glowing amethyst-gold slit iris, trailing slender shattered mirror feathers and psychic crystal filaments, AAA cosmic fantasy PBR asset, no text.`

### 4.2 Estruturas & Arquitetura para o Cenário — Fase 5 (`11` modelos · `3 P0 · 7 P1 · 1 P2`)

| # | Prior. | Nome do Asset | Caminho Exato Plug-and-Play (`Game/Assets/Resources/...`) | Dimensão `(X × Y × Z)` | Inst. | Orçamento | Fallback Atual |
| :---: | :---: | :--- | :--- | :---: | :---: | :--- | :--- |
| **F5-06** | **P0** | **Catedral do Oráculo Silencioso** *(Marco Norte)* | `Game/Assets/Resources/Models/MiragemDeVidro/Architecture/arch_miragem_oracle_cathedral.fbx` | `54 × 94 × 54 m` | 1× | 28k–44k tris | `Models/AureaNexo/Macro/building_macro_central_citadel_conclave_gothic_gold_obsidian_giant_cyan_crystal_spire` |
| **F5-07** | **P0** | **Selo do Ponto Cego (Portal do Labirinto)** **`[F]`** | `Game/Assets/Resources/Models/MiragemDeVidro/Architecture/arch_miragem_blindspot_seal.fbx` | `14,0 × 11,0 × 4,2 m` **`[F] < 24 m`** | 1× | 12k–18k tris | `Models/AureaNexo/Architecture/door_cosmic_portal_arch` |
| **F5-08** | **P0** | **Torre Espelhada de Mármore e Ouro** | `Game/Assets/Resources/Models/MiragemDeVidro/Architecture/arch_miragem_mirror_spire.fbx` | `28–32 × 56–64 × 28–32 m` | 4× | 16k–24k tris | `Models/AureaNexo/Buildings/building_noble_spire_house2` |
| **F5-09** | **P1** | **Rotunda do Mosteiro de Vidro (`05b` Oeste)** | `Game/Assets/Resources/Models/MiragemDeVidro/Architecture/arch_miragem_glass_rotunda.fbx` | `38 × 34 × 38 m` | 1× | 18k–28k tris | `Models/AureaNexo/Buildings/building_astral_lyceum_rotunda_dome` |
| **F5-10** | **P1** | **Cúpula da Cripta Branca (`05c` Leste)** | `Game/Assets/Resources/Models/MiragemDeVidro/Architecture/arch_miragem_crypt_dome.fbx` | `40 × 38 × 40 m` | 1× | 20k–30k tris | `Models/AureaNexo/Macro/building_macro_astral_lyceum_rotunda_obsidian_gold_cosmic_purple_stained_glass_dome` |
| **F5-11** | **P1** | **Nave Translúcida da Cripta Branca (`05c`)** | `Game/Assets/Resources/Models/MiragemDeVidro/Architecture/arch_miragem_white_crypt_hall.fbx` | `28 × 24 × 24 m` | 1× | 14k–22k tris | `Models/AureaNexo/Buildings/building_chamber_of_contracts_hall` |
| **F5-12** | **P1** | **Portal Gótico da Ponte de Correntes (`05a`)** | `Game/Assets/Resources/Models/MiragemDeVidro/Architecture/arch_miragem_chain_portal.fbx` | `16 × 12 × 4 m` | 2× | 9k–15k tris | `Models/AureaNexo/Architecture/door_gothic_arched_portal` |
| **F5-13** | **P1** | **Arco de Vitral Prismático (`05b`/`05c`)** | `Game/Assets/Resources/Models/MiragemDeVidro/Architecture/arch_miragem_prism_arch.fbx` | `16 × 11,5 × 4 m` | 2× | 8k–14k tris | `Models/AureaNexo/Architecture/door_stained_glass_arch` |
| **F5-14** | **P1** | **Arco do Viaduto de Prisma do Labirinto (`05d`)** | `Game/Assets/Resources/Models/MiragemDeVidro/Architecture/arch_miragem_labyrinth_arch.fbx` | `18 × 12,5 × 4 m` | 2× | 8k–14k tris | `Models/VaelMora/portao_de_luz_arco` |
| **F5-15** | **P1** | **Coluna de Mármore Branco e Ouro** | `Game/Assets/Resources/Models/MiragemDeVidro/Architecture/arch_miragem_marble_pillar.fbx` | `3,4 × 11,5 × 3,4 m` | 10× | 4k–7k tris | `Models/AureaNexo/Architecture/arch_pillar_corinthian` |
| **F5-16** | **P2** | **Nicho de Vidro da Arena do Oráculo (`05d`)** | `Game/Assets/Resources/Models/MiragemDeVidro/Architecture/arch_miragem_oracle_niche.fbx` | `10 × 11 × 5 m` | 2× | 6k–11k tris | `Models/VaelMora/arena_nicho_arco` |

#### Prompts Concept Sheet → Escultura 3D — Fase 5 · Estruturas & Arquitetura
- **F5-06 · `arch_miragem_oracle_cathedral`:**  
  `3D sci-fi fantasy monumental landmark turnaround (front, side, 3/4 view), neutral dark background: colossal 94-meter Silent Oracle Glass Cathedral matching Glass Mirage concept art, soaring translucent white marble and gilded gold gothic monastery spires emerging from vitrified desert mirror-glass, massive amethyst-gold rose window shaped like a blindfolded celestial eye, floating golden halo spires above the nave, watertight AAA environment centerpiece, no text.`
- **F5-07 · `arch_miragem_blindspot_seal`:**  
  `3D interactive game gate asset (front, back, 3/4 view), neutral dark background: 14-meter wide Blind-Spot Labyrinth Seal gate in polished white marble, black mirror glass and inlaid gold, double pointed monastic archway sealed by an intricate translucent golden-violet eye-and-eclipse holographic veil with floating geometric keys, clean walkable archway frame, AAA PBR prop, no text.`
- **F5-08 · `arch_miragem_mirror_spire`:**  
  `3D architectural landmark asset (front, side, 3/4 view), neutral dark background: 60-meter tall Mirrored Marble and Gold Monastery Spire rising out of vitrified quartz desert sand, fluted ivory stone buttresses cradling towering reflective golden-silver glass spire panels, luminous violet beacon lantern crown, AAA sci-fi mythic architecture, no text.`
- **F5-09 · `arch_miragem_glass_rotunda`:**  
  `3D architectural building asset (front, top-3/4 view), neutral dark background: 38-meter grand Glass Monastery Rotunda in luminous white marble and brushed gold ribs, translucent iridescent frosted-glass dome refracting desert sunlight and violet aurora light, ornate colonnade entrance ring, AAA PBR landmark, no text.`
- **F5-10 · `arch_miragem_crypt_dome`:**  
  `3D architectural landmark asset (front, 3/4 view), neutral dark background: 40-meter White Crypt Sanctuary Dome, alabaster-white sculpted stone rotunda crowned with an ornate gothic gold filigree glass dome glowing soft amethyst-pearl from within, silent sphinx reliefs along the cornice, AAA PBR building, no text.`
- **F5-11 · `arch_miragem_white_crypt_hall`:**  
  `3D architectural building asset (front, side, 3/4 view), neutral dark background: 28-meter translucent White Crypt monastic nave hall, rhythmic white marble flying buttresses framing tall smoked-crystal stained glass windows with gold geometric tracery, serene desert cathedral proportions, AAA PBR asset, no text.`
- **F5-12 · `arch_miragem_chain_portal`:**  
  `3D modular environment bridge arch (front, back, 3/4 view), neutral dark background: 16-meter gothic white-marble and gold suspension portal arch anchoring heavy gilded iron bridge chains spanning a glassy desert abyss, twin hanging incense-crystal braziers, clean wide walkthrough opening underneath, AAA PBR prop, no text.`
- **F5-13 · `arch_miragem_prism_arch`:**  
  `3D modular architectural archway (front, side, 3/4 view), neutral dark background: 16-meter Prism Stained-Glass Archway in ivory marble and filigree gold, translucent faceted diamond-glass spandrels refracting soft violet and warm champagne-gold light, clean walkable passage, AAA PBR environment asset, no text.`
- **F5-14 · `arch_miragem_labyrinth_arch`:**  
  `3D modular environment bridge arch (front, side, 3/4 view), neutral dark background: 18-meter Psychic Labyrinth Viaduct Arch, sculptural white-and-obsidian twin mirrored pylons converging into a luminous crystal prism vault overhead with floating golden celestial rings, open walkthrough beneath, AAA PBR asset, no text.`
- **F5-15 · `arch_miragem_marble_pillar`:**  
  `3D modular architectural column (front, side, 3/4 view), neutral dark background: 11.5-meter fluted ivory-white marble monastery column inlaid with vertical brushed gold channels, faceted translucent crystal capital crown glowing softly with pale violet-gold energy, octagonal carved plinth, AAA PBR kit asset, no text.`
- **F5-16 · `arch_miragem_oracle_niche`:**  
  `3D architectural arena prop (front, side, 3/4 view), neutral dark background: 11-meter curved white marble and gold Oracle Arena Alcove Niche, tall reflective black-mirror glass slab inset inside an ornate gothic arch flanked by slim prism candelabras, AAA boss arena prop, no text.`

### 4.3 Outras Coisas para Compor o Mapa em Geral — Fase 5 (`20` drop-ins 3D + `1` Equipamento Único Bônus)

| # | Prior. | Subtipo | Nome do Asset | Caminho Exato Plug-and-Play (`Game/Assets/Resources/...`) | Dimensão `(X × Y × Z)` | Inst. | Orçamento / Rig | Fallback Atual |
| :---: | :---: | :--- | :--- | :--- | :---: | :---: | :--- | :--- |
| **F5-17** | **P0** | NPC Dilema | **Noviço Cego Elien** *(Dilema Moral `05b`)* **`[F]`** | `Game/Assets/Resources/Models/MiragemDeVidro/NPCs/npc_miragem_novico_elien.fbx` | `1,0 × 1,76 × 1,0 m` **`[F] < 24 m`** | 1× | 14k–20k tris + Humanoid | `Models/AureaNexo/NPCs/npc_cosmic_imperial_scholar` |
| **F5-18** | **P0** | Enigma `[F]` | **Torre do Destino (Xadrez da Causalidade)** **`[F]`** | `Game/Assets/Resources/Models/MiragemDeVidro/Puzzle/puzzle_miragem_chess_rook.fbx` | `2,6 × 3,8 × 2,6 m` **`[F] < 24 m`** | 1× | 5k–9k tris | `Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk` |
| **F5-19** | **P0** | Enigma `[F]` | **Bispo do Espelho (Xadrez da Causalidade)** **`[F]`** | `Game/Assets/Resources/Models/MiragemDeVidro/Puzzle/puzzle_miragem_chess_bishop.fbx` | `2,6 × 3,9 × 2,6 m` **`[F] < 24 m`** | 1× | 5k–9k tris | `Models/AureaNexo/Tech/tech_prismatic_exchange_holo_pillar` |
| **F5-20** | **P0** | Enigma `[F]` | **Rei Invertido (Xadrez da Causalidade)** **`[F]`** | `Game/Assets/Resources/Models/MiragemDeVidro/Puzzle/puzzle_miragem_chess_king.fbx` | `3,2 × 4,4 × 3,2 m` **`[F] < 24 m`** | 1× | 6k–10k tris | `Models/AureaNexo/Tech/tech_sovereign_astrolabe_monument` |
| **F5-21** | **P1** | NPC Monge | **Noviço Silencioso do Mosteiro** | `Game/Assets/Resources/Models/MiragemDeVidro/NPCs/npc_miragem_monk_novice.fbx` | `0,95 × 1,74 × 0,95 m` | 3× | 10k–14k tris + Humanoid | `Models/AureaNexo/NPCs/npc_elven_noble_diplomat` / `npc_cosmic_imperial_scholar` |
| **F5-22** | **P1** | Estação `[F]` | **Fonte de Silêncio (Cura 100% HP/MP)** **`[F]`** | `Game/Assets/Resources/Models/MiragemDeVidro/Props/prop_miragem_silence_fountain.fbx` | `4,8 × 3,6 × 4,8 m` **`[F] < 24 m`** | 1× | 7k–11k tris | `Models/AureaNexo/Props/prop_district_crystal_fountain` |
| **F5-23** | **P1** | Extração `[F]` | **Farol de Extração Orbital para Nave-Mãe** **`[F]`** | `Game/Assets/Resources/Models/MiragemDeVidro/Props/beacon_miragem_orbital_extraction.fbx` | `3,4 × 4,6 × 3,4 m` **`[F] < 24 m`** | 1× | 6k–10k tris | `Models/AureaNexo/Tech/tech_astral_fast_travel_beacon` |
| **F5-24** | **P1** | Checkpoint `[F]` | **Monólito de Checkpoint de Mármore e Vidro** **`[F]`** | `Game/Assets/Resources/Models/MiragemDeVidro/Props/checkpoint_miragem_monolith.fbx` | `2,6 × 3,0 × 2,6 m` **`[F] < 24 m`** | 3× | 5k–9k tris | `Prefabs/World/PD_CheckpointMonolith` |
| **F5-25** | **P1** | Prop | **Obelisco Espelhado do Tabuleiro** | `Game/Assets/Resources/Models/MiragemDeVidro/Props/prop_miragem_mirror_obelisk.fbx` | `4,2 × 12,5 × 4,2 m` | 6× | 5k–9k tris | `Models/AureaNexo/Macro/prop_macro_obelisk_pylon_obsidian_gold_frame_floating_glowing_cyan_crystal_spire` |
| **F5-26** | **P1** | Ambiente | **Lasca Gigante de Areia Vitrificada** *(Dunas)* | `Game/Assets/Resources/Models/MiragemDeVidro/Props/prop_miragem_vitrified_shard.fbx` | `14 × 24 × 14 m` | 6× | 5k–9k tris | `Models/VaelMora/arena_pilar_cristal` |
| **F5-27** | **P2** | Baú `[F]` | **Baú Relicário da Miragem** **`[F]`** | `Game/Assets/Resources/Models/MiragemDeVidro/Props/chest_miragem_reliquary.fbx` | `2,0 × 1,5 × 1,6 m` **`[F] < 24 m`** | 3× | 3k–6k tris | `Models/KharDun/treasure_chest_anu` |
| **F5-28** | **P2** | Super Baú `[F]` | **Super Baú Cofre do Oráculo Silencioso** **`[F]`** | `Game/Assets/Resources/Models/MiragemDeVidro/Props/super_chest_miragem_oracle_vault.fbx` | `2,4 × 1,9 × 2,0 m` **`[F] < 24 m`** | 1× | 5k–8k tris | `Models/KharDun/super_treasure_chest_anu` |
| **F5-29** | **P2** | Prop | **Esfera Armilar Celestial do Oráculo** | `Game/Assets/Resources/Models/MiragemDeVidro/Props/prop_miragem_celestial_armillary.fbx` | `4,2 × 5,2 × 4,2 m` | 4× | 8k–12k tris | `Models/AureaNexo/Tech/tech_lyceum_celestial_armillary_sphere` |
| **F5-30** | **P2** | Prop | **Púlpito Holográfico do Oráculo** | `Game/Assets/Resources/Models/MiragemDeVidro/Props/prop_miragem_oracle_lectern.fbx` | `3,0 × 2,2 × 2,4 m` | 4× | 4k–7k tris | `Models/AureaNexo/Tech/tech_lyceum_holographic_study_desk` |
| **F5-31** | **P2** | Prop | **Estátua de Monge Silencioso / Guardião Alado** | `Game/Assets/Resources/Models/MiragemDeVidro/Props/prop_miragem_oracle_statue.fbx` | `3,2 × 6,2 × 3,2 m` | 4× | 8k–12k tris | `Models/AureaNexo/Props/prop_winged_guardian_statue` |
| **F5-32** | **P2** | Iluminação | **Luminária Dourada Prismática** | `Game/Assets/Resources/Models/MiragemDeVidro/Props/prop_miragem_prism_lamp.fbx` | `1,6 × 5,4 × 1,6 m` | 8× | 2k–4k tris | `Models/AureaNexo/Props/prop_imperial_gold_street_lamp` |
| **F5-33** | **P2** | Flora/Arte | **Árvore Esculpida de Vidro e Ouro** | `Game/Assets/Resources/Models/MiragemDeVidro/Props/prop_miragem_glass_tree.fbx` | `5,0 × 8,5 × 5,0 m` | 6× | 5k–9k tris | `Models/VaelMora/arvore_vidro_a` / `arvore_vidro_b` |
| **F5-34** | **P2** | Mobiliário | **Banco de Mármore e Cristal** | `Game/Assets/Resources/Models/MiragemDeVidro/Props/prop_miragem_marble_bench.fbx` | `3,2 × 1,6 × 1,6 m` | 6× | 2k–4k tris | `Models/AureaNexo/Props/prop_imperial_crystal_bench` |
| **F5-35** | **P2** *(Opc.)* | NPC Herói `[F]` | **Lucien Vey (Variante Manto da Miragem)** **`[F]`** *(já usa `Legendary_04_LucienVey.fbx`)* | `Game/Assets/Resources/Models/MiragemDeVidro/NPCs/npc_miragem_lucien_vey.fbx` | `1,0 × 1,88 × 1,0 m` **`[F] < 24 m`** | 1× | 16k–22k tris + Humanoid | `Models/Characters/Legendaries/Legendary_04_LucienVey` |
| **F5-36** | **P2** *(Opc.)* | Altar `[F]` | **Altar Profético do Cristal do Futuro 5/7** **`[F]`** *(já usa `cristal_destino_05.fbx`)* | `Game/Assets/Resources/Models/MiragemDeVidro/Puzzle/altar_miragem_future_crystal.fbx` | `2,4 × 4,2 × 2,4 m` **`[F] < 24 m`** | 1× | 5k–9k tris | `Models/Crystals/cristal_destino_05` |
| **F5-B1** | **P2** *(Bônus)* | Drop Boss | **Coroa do Oráculo da Miragem** *(Equipável · atualizar `BossUniqueItemRules.cs`)* | `Game/Assets/Resources/Models/Equipment/boss_coroa_oraculo_miragem.fbx` | `0,34 × 0,28 × 0,34 m` | Drop | 3k–6k tris | `Models/Equipment/elm_t4_coroa_estelar` |

#### Prompts Concept Sheet → Escultura 3D — Fase 5 · Outras Coisas
- **F5-17 · `npc_miragem_novico_elien`:**  
  `3D RPG NPC character turnaround sheet (front, back, 3/4 view), T-pose, neutral dark background: Blind Novice Elien from the Glass Mirage monastery, slender young monastic apprentice wearing flowing ivory-white and champagne-gold linen robes with delicate amethyst psychic filaments glowing faintly around his white silk blindfold, brass prophetic rosary beads at waist, calm resilient posture, AAA realistic sci-fi fantasy PBR character, no text.`
- **F5-18 · `puzzle_miragem_chess_rook`:**  
  `3D interactive puzzle prop (front, side, 3/4 view), neutral dark background: colossal 3.8-meter sculpted Chess Rook of Destiny from Glass Mirage courtyard, glossy black obsidian glass and brushed gold crenellated tower chess piece with levitating fractured crown ring and glowing amethyst-gold psychic rune veins, circular marble plinth, AAA PBR prop, no text.`
- **F5-19 · `puzzle_miragem_chess_bishop`:**  
  `3D interactive puzzle prop (front, side, 3/4 view), neutral dark background: colossal 3.9-meter sculpted Mirror Chess Bishop from Glass Mirage courtyard, tall black obsidian and mirrored silver-gold mitered chess piece split diagonally by a glowing translucent violet-gold prism lens core, ornate stepped marble base, AAA PBR prop, no text.`
- **F5-20 · `puzzle_miragem_chess_king`:**  
  `3D interactive puzzle prop (front, side, 3/4 view), neutral dark background: colossal 4.4-meter sculpted Inverted Chess King from Glass Mirage courtyard, majestic black-mirror glass and gilded gold sovereign chess piece topped with an upside-down floating celestial astrolabe crown radiating golden-amethyst light, carved marble base, AAA PBR hero prop, no text.`
- **F5-21 · `npc_miragem_monk_novice`:**  
  `3D RPG NPC character turnaround sheet (front, back, 3/4 view), T-pose, neutral dark background: Silent Glass Monastery Novice monk, minimalist alabaster-white hooded monastic vestments trimmed with matte gold geometric lines, translucent pale-gold crystal prayer tablet held at hip, peaceful posture, AAA PBR character, no text.`
- **F5-22 · `prop_miragem_silence_fountain`:**  
  `3D interactive healing station prop (front, top-3/4 view), neutral dark background: Fountain of Silence in polished white marble and brushed gold, tranquil shallow mirror-pool basin with floating lotus-shaped translucent quartz petals glowing pale turquoise-gold and gentle luminous mist core, footprint under 5 meters, AAA PBR prop, no text.`
- **F5-23 · `beacon_miragem_orbital_extraction`:**  
  `3D interactive sci-fi prop (front, 3/4 view), neutral dark background: Glass Mirage Orbital Extraction Beacon, sculpted ivory marble and brushed-gold octagonal sanctuary plinth holding a slender spire of suspended mirrored-glass rings glowing warm gold and cyan at the tip, AAA PBR asset, no text.`
- **F5-24 · `checkpoint_miragem_monolith`:**  
  `3D interactive checkpoint shrine (front, 3/4 view), neutral dark background: Glass Mirage Monastic Checkpoint Monolith, fluted white marble and gold obelisk framing a vertical floating smoked-crystal mirror prism inscribed with glowing golden-violet Anunnaki runes, stepped circular base, AAA PBR prop, no text.`
- **F5-25 · `prop_miragem_mirror_obelisk`:**  
  `3D environment landmark prop (front, 3/4 view), neutral dark background: 12.5-meter towering Mirrored Obelisk framing a giant chessboard courtyard, sharp black-mirror obsidian and gold lattice cage cradling a floating glowing silver-amethyst glass spire, AAA PBR asset, no text.`
- **F5-26 · `prop_miragem_vitrified_shard`:**  
  `3D desert-glass environment rock formation (front, 3/4 view), neutral dark background: colossal 24-meter jagged crystalline vitrified desert sand shard emerging at an angle from melted glass dunes, translucent champagne-amber and pearl-violet fused quartz facets catching strong specular reflections, AAA PBR environment landmark, no text.`
- **F5-27 · `chest_miragem_reliquary`:**  
  `3D RPG loot chest prop (front, 3/4 view), neutral dark background: Glass Mirage monastic reliquary treasure chest, polished ivory marble and dark obsidian-glass coffer wrapped in ornate Anunnaki brushed-gold clasps with a glowing amethyst-gold eye seal lock, AAA PBR prop, no text.`
- **F5-28 · `super_chest_miragem_oracle_vault`:**  
  `3D RPG epic vault chest prop (front, 3/4 view), neutral dark background: Silent Oracle Grand Vault Super Chest, opulent white marble, black mirror glass and filigreed gold sanctuary coffer crowned with miniature celestial rings and a radiant violet-gold faceted prism heart lock, AAA PBR hero prop, no text.`
- **F5-29 · `prop_miragem_celestial_armillary`:**  
  `3D environment prop (front, side, 3/4 view), neutral dark background: 5.2-meter Oracle Celestial Armillary Sphere, interlocking brushed-gold astronomical rings inscribed with subtle geometric notches orbiting a translucent pale-violet mirrored glass orb on a fluted white marble pedestal, AAA PBR prop, no text.`
- **F5-30 · `prop_miragem_oracle_lectern`:**  
  `3D environment prop (front, side, 3/4 view), neutral dark background: monastic Oracle Study Lectern made of sculpted ivory marble and gilded bronze, angled obsidian mirror reading surface projecting a soft golden-violet holographic prophecy diagram, AAA PBR prop, no text.`
- **F5-31 · `prop_miragem_oracle_statue`:**  
  `3D monumental statue prop (front, side, back, 3/4 view), neutral dark background: 6.2-meter Silent Monk Guardian Statue carved from luminous white marble with gold accents, robed winged monastic figure wearing a sculpted golden blindfold holding an open glass mirror-book against its chest, carved stone pedestal, AAA PBR asset, no text.`
- **F5-32 · `prop_miragem_prism_lamp`:**  
  `3D environment lighting prop (front, 3/4 view), neutral dark background: 5.4-meter ornate imperial gold and white-marble monastery streetlamp, curved filigree lantern crown enclosing a glowing faceted crystal-prism flame casting warm gold and soft violet light, AAA modular prop, no text.`
- **F5-33 · `prop_miragem_glass_tree`:**  
  `3D fantasy-sci-fi flora prop (front, 3/4 view), neutral dark background: 8.5-meter delicate Glass-and-Gold Monastery Tree, twisted brushed-gold trunk and branches bearing clustered translucent diamond-like glass leaves shimmering in pearl-white, champagne-gold and faint amethyst, AAA environment asset, no text.`
- **F5-34 · `prop_miragem_marble_bench`:**  
  `3D modular furniture prop (front, side, 3/4 view), neutral dark background: sleek 3.2-meter white marble monastic cloister bench with curved gold Anunnaki armrests and translucent inlaid crystal strip along the backrest, AAA PBR prop, no text.`
- **F5-35 · `npc_miragem_lucien_vey` *(Opcional)*:**  
  `3D RPG legendary hero turnaround sheet (front, back, 3/4 view), T-pose, neutral dark background: Lucien Vey, aristocratic Psionic Inquisitor in Glass Mirage desert-monastery cloak, tailored charcoal-white and gold longcoat dusted with sparkling quartz sand, subtle violet-silver psychic aura crystals along his collar, sharp poised stance, AAA PBR character, no text.`
- **F5-36 · `altar_miragem_future_crystal` *(Opcional)*:**  
  `3D game quest shrine asset (front, 3/4 view), neutral dark background: ornate white-marble and mirrored-gold Oracle Altar holding a hovering radiant amethyst-gold faceted Future Crystal shard inside a delicate twin crescent halo, footprint under 3 meters, AAA PBR prop, no text.`
- **F5-B1 · `boss_coroa_oraculo_miragem` *(Bônus Drop Boss)*:**  
  `3D RPG epic headgear turnaround (front, side, back, 3/4 view), neutral dark background: Crown of the Mirage Oracle, radiant brushed-gold celestial crown inlaid with translucent faceted amethyst prism spires and a delicate floating mirrored star-eye sigil above the brow, AAA PBR equipment showcase asset, no text.`

---

## 5. FASE 6 — Selva Venenosa de Vyr (Copa-Mãe · Cap. VI)

> **Cena:** `Game/Assets/Scenes/Scene_SelvaVyr.unity` · **Planeta no Espaço:** `planet_vyr` *(Selva de Vyr)* · **Níveis:** `Lv. 65–78`  
> **Zonas (`400 × 400 m`):** `06a Pântano de Esporos` · `06b Raízes da Copa-Mãe` · `06c Berçário Dracônico` · `06d Santuário da Draga Alquímica`  
> **Arte oficial de referência:** `Game/Assets/Resources/Textures/UI/Loading/loading_selva_vyr.jpg` · **BGM oficial:** `Game/Assets/Resources/Audio/BGM/bgm_selva_vyr.ogg` *(presente em disco desde `0ee1f0d12`; fallback histórico: `Audio/BGM/bgm_vaelmora.ogg`)*
> **Totais do código (`SelvaVyrWorldData.cs`):** `100` slots de cenário (`16` `[F]`) + `17` spawns de inimigos = **`117` instâncias** · `38/38` caminhos drop-in 3D únicos presentes em disco (`33` novos exclusivos + `5` variantes opcionais que já têm `.fbx` base oficial) + **`1/1` trilha BGM presente** (`bgm_selva_vyr.ogg`, `0ee1f0d12`).

### 5.0 O que JÁ EXISTE no projeto (não precisa criar)

| Asset Já Pronto | Caminho Atual em `Game/Assets/Resources/` | Uso na Selva Venenosa de Vyr |
| :--- | :--- | :--- |
| **Nyra Astria (Herói Lendário)** | `Models/Characters/Legendaries/Legendary_05_NyraAstria.fbx` | NPC recrutável em `06a` + aliada Híbrida Dracônica na party |
| **Arma Única: Chicote Vivo Dracônico Estelar** | `Models/Weapons/wpn_leg_hibrida.fbx` | Equipada automaticamente em Nyra Astria ao recrutar |
| **Fragmento 6/7 — Cristal da Vida** | `Models/Crystals/cristal_destino_06.fbx` | Altar da vitória no extremo Norte (`06d`) |
| **Planta Carnívora de Vyr (Lv. 65–76)** | `Models/Monsters/monster_carnivore_plant.fbx` | Fallback `.fbx` dedicado já ativo em `06a`, `06c` e `06d` (5×) |
| **Predador de Esporos Ácidos (Lv. 66–76)** | `Models/Monsters/monster_venom_stalker.fbx` | Fallback `.fbx` dedicado já ativo nas 4 zonas (6×) |
| **Serpe-Cristal de Vyr (Lv. 71–75)** | `Models/Monsters/monster_crystal_wyvern.fbx` | Fallback `.fbx` dedicado já ativo em `06b`, `06c` e `06d` (4×) |
| **Arte de Loading** | `Textures/UI/Loading/loading_selva_vyr.jpg` | Tela de transição oficial da 6ª Fase *(BGM própria pendente na Seção 5.3)* |
| **Manoplas Únicas de Chefe (Fallback Real)** | `Models/Equipment/luv_t5_luvas_arquiteto.fbx` | Modelo atual de `boss_manoplas_soberana_vyr` (*Manoplas da Soberana de Vyr*) |
| **Fallbacks Orgânicos, Raízes & Cascatas** | `Models/Stage01Props/{prop_tree_lush_01,prop_tree_lush_02,prop_tree_ancient_dead,prop_mushroom_bio_01,prop_mushroom_bio_02,prop_flower_alien_01,prop_flower_alien_02}.fbx` · `Models/VaelMora/{Bosses/boss_arvore_ancestral,Map/vm_root_arch_bridge,Map/vm_temple_arch,portao_de_luz_arco,arvore_vidro_a,arvore_vidro_b,cristal_ciano_nodulo}.fbx` · `Models/AureaNexo/...` · `Models/Hangar/Props/...` · `Models/KharDun/...` · `Prefabs/World/PD_CheckpointMonolith.prefab` · `Models/Monsters/{monster_shroom_warden,monster_shadow_inquisitor}.fbx` | Flora bioluminescente, raízes-ponte, 4 cascatas turquesa, 14 águas-vivas flutuantes procedurais e fallbacks provisórios dos 117 pontos |

### 5.1 Monstros & Chefes para Criar — Fase 6 (`5` modelos · `2 P0 · 3 P2 Opcionais`)

| # | Prior. | Nome do Asset | Caminho Exato Plug-and-Play (`Game/Assets/Resources/...`) | Dimensão `(X × Y × Z)` / Altura | Inst. | Orçamento / Rig | Fallback Atual |
| :---: | :---: | :--- | :--- | :---: | :---: | :--- | :--- |
| **F6-01** | **P0** | **Alquimista Corrompido da Ordem** *(Boss Final Lv. 78 · `06d`)* | `Game/Assets/Resources/Models/SelvaVyr/Bosses/boss_vyr_corrupted_alchemist.fbx` | `2,8 × 3,60 × 2,6 m` *(Alt. `3,60 m`)* | 1× | 22k–30k tris + Humanoid/Generic Rig | `Models/Monsters/monster_shadow_inquisitor` |
| **F6-02** | **P0** | **Soberana Bioluminescente de Vyr** *(Mini-Boss Lv. 75 · `06c`)* | `Game/Assets/Resources/Models/SelvaVyr/Bosses/boss_vyr_bio_sovereign.fbx` | `3,6 × 3,70 × 3,6 m` *(Alt. `3,70 m`)* | 1× | 20k–28k tris + Generic Rig | `Models/Monsters/monster_shroom_warden` |
| **F6-03** | **P2** *(Opc.)* | **Planta Carnívora de Vyr** *(Mob Lv. 65–76 · `06a/06c/06d` · já tem `.fbx` base)* | `Game/Assets/Resources/Models/SelvaVyr/Monsters/monster_vyr_carnivore_bloom.fbx` | `2,1 × 2,15–2,50 × 2,1 m` | 5× | 10k–15k tris + Generic Rig | `Models/Monsters/monster_carnivore_plant` |
| **F6-04** | **P2** *(Opc.)* | **Predador de Esporos Ácidos** *(Mob Lv. 66–76 · `06a–06d` · já tem `.fbx` base)* | `Game/Assets/Resources/Models/SelvaVyr/Monsters/monster_vyr_venom_stalker.fbx` | `1,8 × 1,85–2,10 × 2,2 m` | 6× | 12k–16k tris + Generic Rig | `Models/Monsters/monster_venom_stalker` |
| **F6-05** | **P2** *(Opc.)* | **Serpe-Cristal de Vyr** *(Mob Lv. 71–75 · `06b/06c/06d` · já tem `.fbx` base)* | `Game/Assets/Resources/Models/SelvaVyr/Monsters/monster_vyr_crystal_wyvern.fbx` | `3,2 × 2,45–2,60 × 3,4 m` | 4× | 14k–20k tris + Generic Rig | `Models/Monsters/monster_crystal_wyvern` |

#### Prompts Concept Sheet (Frente / Costas / 3-4) → Escultura 3D — Fase 6 · Monstros & Chefes
- **F6-01 · `boss_vyr_corrupted_alchemist`:**  
  `3D RPG final boss concept sheet (front view, back view, 3/4 view), orthographic turnaround, neutral dark studio background: Corrupted Order Alchemist, menacing 3.6-meter armored bio-industrial warlord from the Venomous Jungle of Vyr, towering blackened-bronze and obsidian hazmat exosuit draped in charred crimson-violet alchemical robes, glowing toxic-emerald and magma-orange pressurized chemical tanks strapped to his back with hoses feeding a twin-nozzle incendiary spore cannon staff, ornate plague-beak gas mask helmet with piercing golden-green lenses, corrupted glowing roots creeping up his greaves, AAA sci-fi dark-fantasy PBR boss, clean silhouette, no text.`
- **F6-02 · `boss_vyr_bio_sovereign`:**  
  `3D RPG mini-boss concept sheet (front, side, back, 3/4 view), orthographic turnaround, neutral dark studio background: Bioluminescent Sovereign of Vyr, regal 3.7-meter living floral-fungal jungle guardian queen, sculptural dark-emerald bark and translucent bioluminescent turquoise crystal carapace, towering blooming luminous orchid-and-mushroom crown radiating golden pollen and teal spore veins, articulated thorny whip-vine limbs and radiant violet-jade heart core inside her chest ribs, AAA cosmic bio-fantasy PBR boss, no text.`
- **F6-03 · `monster_vyr_carnivore_bloom` *(Opcional)*:**  
  `3D game monster turnaround sheet (front, side, back, 3/4 view), neutral dark studio background: Vyr Bioluminescent variant of the Carnivore Plant, giant predatory alien jungle orchid with obsidian-jade serrated jaws lined with glowing violet acid fangs, coiled bioluminescent turquoise root-tentacle base and golden-rimmed translucent nectar petals, AAA sci-fi fantasy PBR asset, no text.`
- **F6-04 · `monster_vyr_venom_stalker` *(Opcional)*:**  
  `3D game monster turnaround sheet (front, side, back, 3/4 view), neutral dark studio background: Vyr Canopy variant of the Acid Venom Stalker, sleek quadrupedal reptilian-insectoid jungle ambusher with dark wet-slate chitin covered in glowing emerald and magenta toxic spore sacs along its spine, translucent teal fin crests and dripping acid fangs, AAA PBR game monster, no text.`
- **F6-05 · `monster_vyr_crystal_wyvern` *(Opcional)*:**  
  `3D game monster turnaround sheet (front, side, back, 3/4 view), neutral dark studio background: Vyr Mother-Canopy variant of the Crystal Wyvern, agile winged draconic jungle guardian with emerald-obsidian scales, iridescent stained-glass membrane wings glowing turquoise and gold like living veins, crystalline horned crest, AAA sci-fi fantasy PBR asset, no text.`

### 5.2 Estruturas & Arquitetura para o Cenário — Fase 6 (`7` modelos · `3 P0 · 4 P1`)

| # | Prior. | Nome do Asset | Caminho Exato Plug-and-Play (`Game/Assets/Resources/...`) | Dimensão `(X × Y × Z)` | Inst. | Orçamento | Fallback Atual |
| :---: | :---: | :--- | :--- | :---: | :---: | :--- | :--- |
| **F6-06** | **P0** | **Tronco Colossal da Copa-Mãe** *(Marco Norte)* | `Game/Assets/Resources/Models/SelvaVyr/Architecture/arch_vyr_mother_canopy_trunk.fbx` | `58 × 108 × 58 m` | 1× | 28k–46k tris | `Models/VaelMora/Bosses/boss_arvore_ancestral` |
| **F6-07** | **P0** | **Barreira de Esporos / Comporta Alquímica** **`[F]`** | `Game/Assets/Resources/Models/SelvaVyr/Architecture/arch_vyr_dredge_spore_gate.fbx` | `14,0 × 10,2 × 4,0 m` **`[F] < 24 m`** | 1× | 12k–18k tris | `Models/VaelMora/portao_de_luz_arco` |
| **F6-08** | **P0** | **Guindaste da Draga Alquímica Incendiária (`06d`)** | `Game/Assets/Resources/Models/SelvaVyr/Architecture/arch_vyr_alchemical_dredge_crane.fbx` | `14 × 17 × 10 m` | 2× | 12k–18k tris | `Models/Hangar/Props/hangar_gantry_crane` |
| **F6-09** | **P1** | **Arco-Ponte de Raízes Monumentais** | `Game/Assets/Resources/Models/SelvaVyr/Architecture/arch_vyr_root_arch.fbx` | `18–20 × 12–13 × 8 m` | 4× | 10k–16k tris | `Models/VaelMora/Map/vm_root_arch_bridge` |
| **F6-10** | **P1** | **Arco de Vitral Orgânico (Berçário `06c`)** | `Game/Assets/Resources/Models/SelvaVyr/Architecture/arch_vyr_nursery_stained_arch.fbx` | `12 × 11 × 3,6 m` | 3× | 8k–14k tris | `Models/AureaNexo/Architecture/door_stained_glass_arch` |
| **F6-11** | **P1** | **Arco do Santuário Norte de Vyr (`06d`)** | `Game/Assets/Resources/Models/SelvaVyr/Architecture/arch_vyr_sanctuary_arch.fbx` | `13 × 12 × 4 m` | 2× | 8k–14k tris | `Models/VaelMora/Map/vm_temple_arch` |
| **F6-12** | **P1** | **Tubulação Alquímica Corrosiva da Ordem (`06d`)** | `Game/Assets/Resources/Models/SelvaVyr/Architecture/arch_vyr_alchemical_pipeline.fbx` | `15 × 8,5 × 3,6 m` | 2× | 8k–14k tris | `Models/AureaNexo/Architecture/arch_duct_pipes_wall` |

#### Prompts Concept Sheet → Escultura 3D — Fase 6 · Estruturas & Arquitetura
- **F6-06 · `arch_vyr_mother_canopy_trunk`:**  
  `3D sci-fi fantasy monumental landmark turnaround (front, side, 3/4 view), neutral dark background: colossal 108-meter Mother-Canopy World-Tree Trunk matching Venomous Jungle of Vyr concept art, spiraling ancient ironwood roots intertwined with glowing golden-amber and bioluminescent turquoise sap veins, hanging luminous moss curtains, crystalline bark cavities cradling giant turquoise waterfalls, grand cathedral-scale living organic spire, watertight AAA landmark, no text.`
- **F6-07 · `arch_vyr_dredge_spore_gate`:**  
  `3D interactive game gate asset (front, back, 3/4 view), neutral dark background: 14-meter wide Alchemical Floodgate and Living Spore Barrier, harsh blackened-iron Order chemical bulkhead doors choked by giant bioluminescent emerald-violet vine tendrils and sealed by glowing toxic-amber hydraulic pressure locks, clean framed walkable portal, AAA PBR hero prop, no text.`
- **F6-08 · `arch_vyr_alchemical_dredge_crane`:**  
  `3D industrial-alchemical environment landmark (front, side, 3/4 view), neutral dark background: 17-meter Incendiary Chemical Dredge Gantry Crane built by the Order inside a bioluminescent jungle, corroded dark bronze-iron steel truss frame with heavy chemical siphon hoses, suspended glowing amber-orange incendiary tank claw and warning vents, stained with green sap corrosion, AAA PBR asset, no text.`
- **F6-09 · `arch_vyr_root_arch`:**  
  `3D modular organic environment arch (front, side, 3/4 view), neutral dark background: 20-meter monumental Living Root Bridge Arch spanning a glowing venomous jungle lagoon, massive twisted ancient banyan-like roots braided into a soaring natural cathedral arch studded with glowing turquoise bracket fungi and golden sap veins, clean wide walkthrough opening beneath, AAA PBR asset, no text.`
- **F6-10 · `arch_vyr_nursery_stained_arch`:**  
  `3D fantasy architectural archway (front, side, 3/4 view), neutral dark background: 12-meter Organic Stained-Glass Draconic Nursery Archway, living pale silver-gold twisted branches seamlessly fused around translucent emerald, turquoise and opal stained-glass wing-motif panels, soft bioluminescent pollen glow, clean passable arch, AAA PBR asset, no text.`
- **F6-11 · `arch_vyr_sanctuary_arch`:**  
  `3D architectural environment archway (front, side, 3/4 view), neutral dark background: 13-meter ancient Anunnaki Jungle Sanctuary Stone Arch overgrown with bioluminescent turquoise moss and glowing golden root veins, weathered mossy basalt pillars inlaid with bronze life-runes, open walkable passage, AAA PBR prop, no text.`
- **F6-12 · `arch_vyr_alchemical_pipeline`:**  
  `3D modular industrial wall segment (front, 3/4 view), neutral dark background: 15-meter Order Alchemical Extraction Pipeline Wall invading a bioluminescent jungle, massive riveted dark steel chemical conduits, brass pressure gauges, glass sight-tubes bubbling with glowing toxic violet-orange incendiary fluid, tangled glowing jungle vines wrapping the stanchions, AAA PBR asset, no text.`

### 5.3 Outras Coisas para Compor o Mapa em Geral — Fase 6 (`26` drop-ins 3D + `1` BGM P0 + `1` Equipamento Único Bônus)

| # | Prior. | Subtipo | Nome do Asset | Caminho Exato Plug-and-Play (`Game/Assets/Resources/...`) | Dimensão `(X × Y × Z)` | Inst. | Orçamento / Rig | Fallback Atual |
| :---: | :---: | :--- | :--- | :--- | :---: | :---: | :--- | :--- |
| **F6-13** | **P0** | NPC Dilema | **Cria Albina da Copa-Mãe** *(Dilema Moral `06c`)* **`[F]`** | `Game/Assets/Resources/Models/SelvaVyr/NPCs/npc_vyr_cria_albina.fbx` | `1,6 × 1,55 × 1,6 m` **`[F] < 24 m`** | 1× | 12k–18k tris + Generic Rig | `Models/Monsters/monster_crystal_wyvern` |
| **F6-14** | **P0** | Enigma `[F]` | **Flor-Mãe Alfa (Ventos Biológicos)** **`[F]`** | `Game/Assets/Resources/Models/SelvaVyr/Flora/flora_vyr_mother_flower_alpha.fbx` | `3,4 × 3,8 × 3,4 m` **`[F] < 24 m`** | 1× | 6k–10k tris | `Models/Stage01Props/prop_flower_alien_01` |
| **F6-15** | **P0** | Enigma `[F]` | **Flor-Mãe Beta (Dutos da Copa-Mãe)** **`[F]`** | `Game/Assets/Resources/Models/SelvaVyr/Flora/flora_vyr_mother_flower_beta.fbx` | `3,4 × 3,8 × 3,4 m` **`[F] < 24 m`** | 1× | 6k–10k tris | `Models/Stage01Props/prop_flower_alien_02` |
| **F6-16** | **P0** | Enigma `[F]` | **Flor-Mãe Gama (Selo de Nuvens Tóxicas)** **`[F]`** | `Game/Assets/Resources/Models/SelvaVyr/Flora/flora_vyr_mother_flower_gamma.fbx` | `3,6 × 4,0 × 3,6 m` **`[F] < 24 m`** | 1× | 6k–10k tris | `Models/Stage01Props/prop_flower_alien_01` |
| **F6-A1** | **P0** *(Áudio)* | BGM Fase 6 | **Trilha Sonora Oficial — Selva Venenosa de Vyr** *(100% plug-and-play!)* | `Game/Assets/Resources/Audio/BGM/bgm_selva_vyr.ogg` | `Loop 2:30–3:30 · 44,1kHz Vorbis` | 1× | Estéreo OGG | `Audio/BGM/bgm_vaelmora.ogg` |
| **F6-17** | **P1** | Estação `[F]` | **Fonte de Néctar Purificador (`06b`)** **`[F]`** | `Game/Assets/Resources/Models/SelvaVyr/Props/prop_vyr_nectar_fountain.fbx` | `4,2 × 3,4 × 4,2 m` **`[F] < 24 m`** | 1× | 7k–11k tris | `Models/AureaNexo/Props/prop_district_crystal_fountain` |
| **F6-18** | **P1** | Extração `[F]` | **Farol de Extração Orbital para Nave-Mãe** **`[F]`** | `Game/Assets/Resources/Models/SelvaVyr/Props/prop_vyr_extraction_beacon.fbx` | `3,4 × 4,6 × 3,4 m` **`[F] < 24 m`** | 1× | 6k–10k tris | `Models/AureaNexo/Tech/tech_astral_fast_travel_beacon` |
| **F6-19** | **P1** | Checkpoint `[F]` | **Monólito de Checkpoint Orgânico de Vyr** **`[F]`** | `Game/Assets/Resources/Models/SelvaVyr/Props/prop_vyr_checkpoint_monolith.fbx` | `2,6 × 3,0 × 2,6 m` **`[F] < 24 m`** | 3× | 5k–9k tris | `Prefabs/World/PD_CheckpointMonolith` |
| **F6-20** | **P1** | Draga | **Caldeira / Tanque Químico da Draga (`06d`)** | `Game/Assets/Resources/Models/SelvaVyr/Props/prop_vyr_chemical_vat.fbx` | `8,5 × 7,5 × 8,5 m` | 2× | 8k–14k tris | `Models/Hangar/Props/hangar_ship_forge` |
| **F6-21** | **P1** | Flora | **Árvore Gigante da Selva de Vyr 01** | `Game/Assets/Resources/Models/SelvaVyr/Flora/flora_vyr_canopy_tree_01.fbx` | `11 × 17–23 × 11 m` | 8× | 8k–14k tris | `Models/Stage01Props/prop_tree_lush_01` |
| **F6-22** | **P1** | Flora | **Árvore Gigante da Selva de Vyr 02** | `Game/Assets/Resources/Models/SelvaVyr/Flora/flora_vyr_canopy_tree_02.fbx` | `11 × 17–23 × 11 m` | 8× | 8k–14k tris | `Models/Stage01Props/prop_tree_lush_02` |
| **F6-23** | **P1** | Flora | **Árvore de Vitral Bioluminescente A (`06b`/`06c`)** | `Game/Assets/Resources/Models/SelvaVyr/Flora/flora_vyr_glass_canopy_a.fbx` | `9 × 14–17 × 9 m` | 4× | 7k–12k tris | `Models/VaelMora/arvore_vidro_a` |
| **F6-24** | **P1** | Flora | **Árvore de Vitral Bioluminescente B (`06b`/`06c`)** | `Game/Assets/Resources/Models/SelvaVyr/Flora/flora_vyr_glass_canopy_b.fbx` | `9 × 14–17 × 9 m` | 4× | 7k–12k tris | `Models/VaelMora/arvore_vidro_b` |
| **F6-25** | **P1** | Flora | **Cogumelo Bioluminescente Gigante 01** | `Game/Assets/Resources/Models/SelvaVyr/Flora/flora_vyr_giant_mushroom_01.fbx` | `4,6 × 5,2–7,4 × 4,6 m` | 6× | 4k–7k tris | `Models/Stage01Props/prop_mushroom_bio_01` |
| **F6-26** | **P1** | Flora | **Cogumelo Bioluminescente Gigante 02** | `Game/Assets/Resources/Models/SelvaVyr/Flora/flora_vyr_giant_mushroom_02.fbx` | `4,6 × 5,2–7,4 × 4,6 m` | 6× | 4k–7k tris | `Models/Stage01Props/prop_mushroom_bio_02` |
| **F6-27** | **P2** | Flora | **Árvore Ancestral Queimada pela Draga (`06d`)** | `Game/Assets/Resources/Models/SelvaVyr/Flora/flora_vyr_scorched_root_tree.fbx` | `9 × 14 × 9 m` | 4× | 6k–10k tris | `Models/Stage01Props/prop_tree_ancient_dead` |
| **F6-28** | **P2** | Flora | **Orquídea Venenosa Bioluminescente 01** | `Game/Assets/Resources/Models/SelvaVyr/Flora/flora_vyr_venom_orchid_01.fbx` | `3,0 × 2,8 × 3,0 m` | 4× | 3k–5k tris | `Models/Stage01Props/prop_flower_alien_01` |
| **F6-29** | **P2** | Flora | **Orquídea Venenosa Bioluminescente 02** | `Game/Assets/Resources/Models/SelvaVyr/Flora/flora_vyr_venom_orchid_02.fbx` | `3,0 × 2,8 × 3,0 m` | 4× | 3k–5k tris | `Models/Stage01Props/prop_flower_alien_02` |
| **F6-30** | **P2** | Flora | **Canteiro de Esporos & Fungos de Vyr** | `Game/Assets/Resources/Models/SelvaVyr/Flora/flora_vyr_spore_bed.fbx` | `3,8 × 2,2 × 3,8 m` | 4× | 2,5k–4,5k tris | `Models/KharDun/prop_cave_flora` / `prop_cave_mushrooms` |
| **F6-31** | **P2** | Baú `[F]` | **Baú de Esporos de Vyr** **`[F]`** | `Game/Assets/Resources/Models/SelvaVyr/Props/prop_vyr_spore_chest.fbx` | `2,0 × 1,5 × 1,6 m` **`[F] < 24 m`** | 3× | 3k–6k tris | `Models/KharDun/treasure_chest_anu` |
| **F6-32** | **P2** | Super Baú `[F]` | **Super Baú da Draga Alquímica** **`[F]`** | `Game/Assets/Resources/Models/SelvaVyr/Props/prop_vyr_dredge_super_chest.fbx` | `2,4 × 1,9 × 2,0 m` **`[F] < 24 m`** | 1× | 5k–8k tris | `Models/KharDun/super_treasure_chest_anu` |
| **F6-33** | **P2** | Draga | **Cilindro Incendiário Químico da Ordem** | `Game/Assets/Resources/Models/SelvaVyr/Props/prop_vyr_incendiary_canister.fbx` | `3,2 × 2,6 × 2,4 m` | 4× | 3k–5k tris | `Models/Hangar/Props/hangar_power_cart` |
| **F6-34** | **P2** | Prop | **Ninho-Berçário Cristalino (`06c`)** | `Game/Assets/Resources/Models/SelvaVyr/Props/prop_vyr_nursery_nest_planter.fbx` | `4,2 × 2,8 × 4,2 m` | 2× | 4k–7k tris | `Models/AureaNexo/Props/prop_crystal_flora_planter` |
| **F6-35** | **P2** | Prop | **Nódulo de Cristal Ciano-Esmeralda em Raiz** | `Game/Assets/Resources/Models/SelvaVyr/Props/prop_vyr_crystal_root_node.fbx` | `3,2 × 4,4 × 3,2 m` | 4× | 2,5k–5k tris | `Models/VaelMora/cristal_ciano_nodulo` |
| **F6-36** | **P2** | Ambiente | **Penhasco de Ravina Selvagem** | `Game/Assets/Resources/Models/SelvaVyr/Props/prop_vyr_ravine_cliff.fbx` | `24 × 32 × 24 m` | 6× | 5k–9k tris | `Models/KharDun/prop_basalt_columns` |
| **F6-37** | **P2** *(Opc.)* | NPC Herói `[F]` | **Nyra Astria (Variante Selva Bioluminescente)** **`[F]`** *(já usa `Legendary_05_NyraAstria.fbx`)* | `Game/Assets/Resources/Models/SelvaVyr/NPCs/npc_vyr_nyra_astria.fbx` | `1,0 × 1,85 × 1,0 m` **`[F] < 24 m`** | 1× | 16k–22k tris + Humanoid | `Models/Characters/Legendaries/Legendary_05_NyraAstria` |
| **F6-38** | **P2** *(Opc.)* | Altar `[F]` | **Altar Vivo do Cristal da Vida 6/7** **`[F]`** *(já usa `cristal_destino_06.fbx`)* | `Game/Assets/Resources/Models/SelvaVyr/Props/prop_vyr_life_crystal_altar.fbx` | `2,4 × 4,3 × 2,4 m` **`[F] < 24 m`** | 1× | 5k–9k tris | `Models/Crystals/cristal_destino_06` |
| **F6-B1** | **P2** *(Bônus)* | Drop Boss | **Manoplas da Soberana de Vyr** *(Equipável · atualizar `BossUniqueItemRules.cs`)* | `Game/Assets/Resources/Models/Equipment/boss_manoplas_soberana_vyr.fbx` | `0,45 × 0,25 × 0,45 m` *(Par)* | Drop | 4k–7k tris | `Models/Equipment/luv_t5_luvas_arquiteto` |

#### Prompts Concept Sheet → Escultura 3D & Áudio — Fase 6 · Outras Coisas
- **F6-13 · `npc_vyr_cria_albina`:**  
  `3D RPG creature NPC turnaround sheet (front, side, back, 3/4 view), neutral dark studio background: Albino Hatchling of the Mother-Canopy from Venomous Jungle of Vyr, adorable yet fragile 1.55-meter newborn pearl-white crystalline dragon hatchling, iridescent opalescent translucent stained-glass wings catching soft turquoise and golden pollen light, large expressive golden-aqua eyes, delicate tiny crystal horn buds, protective curled stance, AAA sci-fi fantasy PBR character, no text.`
- **F6-14 · `flora_vyr_mother_flower_alpha`:**  
  `3D interactive puzzle plant prop (front, top-3/4 view), neutral dark background: Mother-Flower Alpha (Biological Winds) from Venomous Jungle of Vyr, 3.8-meter towering luminous giant lotus-orchid bloom rooted in braided mossy roots, translucent turquoise-emerald wind-sail petals opening around a floating golden-cyan pollen stamen orb, AAA bio-fantasy PBR prop, no text.`
- **F6-15 · `flora_vyr_mother_flower_beta`:**  
  `3D interactive puzzle plant prop (front, top-3/4 view), neutral dark background: Mother-Flower Beta (Canopy Ducts) from Venomous Jungle of Vyr, 3.8-meter sculptural bell-shaped trumpet blossom with glowing golden-amber honeycombed pollen chambers, coiled bioluminescent jade-violet tendril flutes channeling air currents, AAA PBR prop, no text.`
- **F6-16 · `flora_vyr_mother_flower_gamma`:**  
  `3D interactive puzzle plant prop (front, top-3/4 view), neutral dark background: Mother-Flower Gamma (Toxic Cloud Seal) from Venomous Jungle of Vyr, 4-meter radiant crystalline crown-flower with layered iridescent opal-emerald and lavender-violet frosted petals holding a pulsing purifying aquamarine pollen core, AAA PBR hero prop, no text.`
- **F6-A1 · `bgm_selva_vyr.ogg` *(Briefing de Composição Musical P0)*:**  
  `Loopable 3-minute atmospheric sci-fi fantasy jungle BGM (96 BPM, D Dorian / Lydian): lush nocturnal bioluminescent rainforest soundscape blending warm wooden marimba arpeggios, haunting bamboo/ethereal flutes, deep pulsing organic tribal percussion, crystalline glass-harp shimmers and subtle warm synth pads hinting at ancient living fragility versus distant ominous industrial menace. Seamless loop, export 44.1 kHz stereo OGG Vorbis directly to Game/Assets/Resources/Audio/BGM/bgm_selva_vyr.ogg.`
- **F6-17 · `prop_vyr_nectar_fountain`:**  
  `3D interactive healing station prop (front, top-3/4 view), neutral dark background: Purifying Nectar Fountain of Vyr, sculpted natural terraced mossy limestone and living gold-veined root basin filled with luminous golden-turquoise glowing healing nectar overflowing gently from a blossoming crystal lotus spout, footprint under 4.5 meters, AAA PBR asset, no text.`
- **F6-18 · `prop_vyr_extraction_beacon`:**  
  `3D interactive sci-fi prop (front, 3/4 view), neutral dark background: Vyr Jungle Orbital Mothership Extraction Beacon, octagonal brushed-gold and dark titanium Anunnaki transponder plinth entwined with bioluminescent emerald vines and tiny glowing turquoise spore mushrooms around its base, projecting a clean vertical cyan-gold light spire, AAA PBR prop, no text.`
- **F6-19 · `prop_vyr_checkpoint_monolith`:**  
  `3D interactive checkpoint shrine (front, 3/4 view), neutral dark background: Vyr Living Jungle Checkpoint Monolith, dark mossy basalt and gold Anunnaki obelisk embraced by bioluminescent turquoise roots with glowing emerald-gold vertical life-crystal core and carved circular stone base, AAA PBR prop, no text.`
- **F6-20 · `prop_vyr_chemical_vat`:**  
  `3D industrial-alchemical environment prop (front, side, 3/4 view), neutral dark background: 8.5-meter Order Alchemical Dredge Chemical Vat, heavy riveted dark cast-iron and tarnished bronze cauldron brimming with bubbling glowing toxic violet-orange incendiary sludge, heavy exhaust chimney vents and pressure valve manifolds, AAA PBR prop, no text.`
- **F6-21 · `flora_vyr_canopy_tree_01`:**  
  `3D alien rainforest environment tree (front, 3/4 view), neutral dark background: 20-meter lush bioluminescent Vyr Canopy Tree (variant 01), wide buttressed dark bark roots glowing with faint emerald-gold sap veins, dense layered deep-teal and jade foliage canopy dotted with hanging luminous cyan moss tendrils, AAA environment foliage asset, no text.`
- **F6-22 · `flora_vyr_canopy_tree_02`:**  
  `3D alien rainforest environment tree (front, 3/4 view), neutral dark background: 20-meter twisted Vyr Jungle Canopy Tree (variant 02), overarching gnarled mangrove-like trunk with glowing turquoise shelf-fungi rings along the bark, broad umbrella crown of deep emerald leaves and faint violet bioluminescent blossoms, AAA environment tree, no text.`
- **F6-23 · `flora_vyr_glass_canopy_a`:**  
  `3D fantasy-sci-fi flora asset (front, 3/4 view), neutral dark background: 15-meter Bioluminescent Stained-Glass Tree (variant A) from Vyr Draconic Nursery, graceful pale silver-jade living trunk splitting into crystalline translucent turquoise and golden-opal glass fronds glowing softly like cathedral stained glass, AAA environment asset, no text.`
- **F6-24 · `flora_vyr_glass_canopy_b`:**  
  `3D fantasy-sci-fi flora asset (front, 3/4 view), neutral dark background: 15-meter Bioluminescent Stained-Glass Tree (variant B) from Vyr Mother-Canopy, weeping willow-style luminous trunk with hanging translucent amethyst, emerald and gold crystal prism curtains swaying organically, AAA environment asset, no text.`
- **F6-25 · `flora_vyr_giant_mushroom_01`:**  
  `3D alien jungle flora prop (front, side, 3/4 view), neutral dark background: 6-meter Giant Bioluminescent Mushroom cluster (variant 01) matching Vyr concept art, thick ribbed ivory-teal stalks supporting broad translucent turquoise-cyan umbrella caps with glowing golden-green underside gills and soft emissive spots, AAA PBR asset, no text.`
- **F6-26 · `flora_vyr_giant_mushroom_02`:**  
  `3D alien jungle flora prop (front, side, 3/4 view), neutral dark background: 6-meter Giant Bioluminescent Mushroom cluster (variant 02) from Vyr, tiered violet-magenta and aquamarine glowing fungal caps with delicate lacy luminous spore veils cascading beneath the rims, clustered organic mossy base, AAA PBR asset, no text.`
- **F6-27 · `flora_vyr_scorched_root_tree`:**  
  `3D environment tree prop (front, 3/4 view), neutral dark background: 14-meter Ancient Vyr Jungle Tree charred and scorched by incendiary chemical fire, blackened cracked trunk with faintly smoldering orange-amber ember fissures inside hollowed bark and dying dimmed turquoise root tips, dramatic silhouette, AAA PBR asset, no text.`
- **F6-28 · `flora_vyr_venom_orchid_01`:**  
  `3D alien flora prop (front, top-3/4 view), neutral dark background: 2.8-meter Venomous Bioluminescent Orchid (variant 01), vibrant deep-violet and neon-emerald spotted alien jungle flower with curved thorny stem, translucent nectar pouch glowing bright chartreuse-purple, AAA PBR prop, no text.`
- **F6-29 · `flora_vyr_venom_orchid_02`:**  
  `3D alien flora prop (front, top-3/4 view), neutral dark background: 2.8-meter Bioluminescent Jungle Orchid (variant 02), graceful cluster of star-shaped aquamarine and golden-tipped alien petals rising from glossy dark-emerald broad leaves with subtle glowing pollen filaments, AAA PBR prop, no text.`
- **F6-30 · `flora_vyr_spore_bed`:**  
  `3D ground foliage cluster prop (front, top-3/4 view), neutral dark background: 3.8-meter low alien Spore Bed and glowing fungal cluster, mossy jungle soil mound crowded with bulbous glowing emerald, turquoise and violet spore pods, tiny ferns and bioluminescent lichen, AAA ground dressing prop, no text.`
- **F6-31 · `prop_vyr_spore_chest`:**  
  `3D RPG loot chest prop (front, 3/4 view), neutral dark background: Vyr Jungle Spore Treasure Chest, weathered Anunnaki bronze and dark-wood coffer overgrown with glowing turquoise bioluminescent moss, gold vine filigree corners and a radiant emerald amber-sap clasp, AAA PBR prop, no text.`
- **F6-32 · `prop_vyr_dredge_super_chest`:**  
  `3D RPG epic vault chest prop (front, 3/4 view), neutral dark background: Alchemical Dredge Armored Super Chest, heavy blackened-steel and brushed-gold Order containment coffer partially wrapped in glowing emerald jungle roots with an illuminated crystal-core bio-hazard vault lock, AAA PBR hero prop, no text.`
- **F6-33 · `prop_vyr_incendiary_canister`:**  
  `3D sci-fi hazard prop (front, side, 3/4 view), neutral dark background: Order Incendiary Chemical Canister dropped into Vyr's jungle, rugged dark steel pressurized cylinder mounted on impact fins, hazard stripes, glass core glowing volatile orange-amber and toxic violet chemical plasma, leaking faint fumes, AAA PBR prop, no text.`
- **F6-34 · `prop_vyr_nursery_nest_planter`:**  
  `3D fantasy environment prop (front, top-3/4 view), neutral dark background: 4.2-meter Crystalline Draconic Nursery Nest Planter, woven silver-gold living roots cradling a bed of glowing iridescent moss, translucent turquoise crystal blooms and smooth opalescent dragon eggshell shards, AAA PBR prop, no text.`
- **F6-35 · `prop_vyr_crystal_root_node`:**  
  `3D environment crystal prop (front, 3/4 view), neutral dark background: 4.4-meter glowing Cyan-Emerald Crystal Root Node, jagged translucent sea-green and aquamarine crystal cluster bursting from tightly coiled ancient dark jungle roots laced with golden sap veins, AAA PBR asset, no text.`
- **F6-36 · `prop_vyr_ravine_cliff`:**  
  `3D environment rock formation (front, 3/4 view), neutral dark background: towering 32-meter jagged Jungle Ravine Cliff wall of wet dark mossy basalt rock draped with cascading thick roots, glowing turquoise lichen veins and clusters of miniature bioluminescent mushrooms clinging to ledges, AAA PBR environment rock, no text.`
- **F6-37 · `npc_vyr_nyra_astria` *(Opcional)*:**  
  `3D RPG legendary hero turnaround sheet (front, back, 3/4 view), T-pose, neutral dark background: Nyra Astria, Draconic Hybrid scout in Venomous Jungle of Vyr variant attire, agile obsidian-emerald scaled leather armor dusted with golden bioluminescent pollen, shimmering translucent turquoise draconic wing-crest accents and glowing jade bracers, alert graceful stance, AAA PBR character, no text.`
- **F6-38 · `prop_vyr_life_crystal_altar` *(Opcional)*:**  
  `3D game quest shrine asset (front, 3/4 view), neutral dark background: living Mother-Canopy Altar holding the levitating radiant emerald-gold faceted Crystal of Life cradled inside blooming golden-wood roots and translucent crystal petals, footprint under 3 meters, AAA PBR prop, no text.`
- **F6-B1 · `boss_manoplas_soberana_vyr` *(Bônus Drop Boss)*:**  
  `3D RPG epic gauntlets pair turnaround (top, palm, side, 3/4 view), neutral dark background: Gauntlets of the Sovereign of Vyr, ornate sculpted bioluminescent emerald-crystal and brushed-gold armored battle gauntlets braided with glowing living turquoise vine filigree and golden pollen knuckle gems, AAA PBR equipment showcase asset, no text.`

---

## 6. Checklist Final de Produção em Lotes (P0 → P1 → P2)

### 6.1 Matriz Consolidada de Produção (Totais Exatos das 4 Fases)

| Categoria / Lote | Fase 3 · Ferrum-IX | Fase 4 · Nó-Zero | Fase 5 · Miragem de Vidro | Fase 6 · Selva de Vyr | **TOTAL (4 Fases)** |
| :--- | :---: | :---: | :---: | :---: | :---: |
| **1. Monstros & Chefes** *(P0 novos / P2 opc.)* | `3` *(3 / 0)* | `4` *(3 / 1)* | `5` *(2 / 3)* | `5` *(2 / 3)* | **`17`** *(10 P0 + 7 P2 opc.)* |
| **2. Estruturas & Arquitetura** *(P0 / P1 / P2)* | `7` *(3 / 4 / 0)* | `13` *(4 / 7 / 2)* | `11` *(3 / 7 / 1)* | `7` *(3 / 4 / 0)* | **`38`** *(13 P0 + 22 P1 + 3 P2)* |
| **3. Outras Coisas 3D do Mapa** *(P0 / P1 / P2)* | `16` *(2 / 6 / 8)* | `26` *(4 / 9 / 13)* | `20` *(4 / 6 / 10)* | `26` *(4 / 10 / 12)* | **`88`** *(14 P0 + 31 P1 + 43 P2)* |
| **SUBTOTAL 3D PLUG-AND-PLAY (`WorldData`)** | **`26/26`** | **`43/43`** | **`36/36`** | **`38/38`** | **`143/143` modelos 3D** *(128 novos + 15 opc., em disco)* |
| **Áudio BGM (Plug-and-Play P0)** | `1/1` | `1/1` | `1/1` | `1/1` (`bgm_selva_vyr.ogg`, `0ee1f0d12`) | **`4/4` arquivos `.ogg` presentes** |
| **Bônus Equipamentos Únicos de Chefe (P2)** | `1` *(escudo)* | `1` *(diadema)* | `1` *(coroa)* | `1` *(manoplas)* | **`4` equipamentos opcionais** |

> **Conferência matemática com o código-fonte:** `143` caminhos drop-in acima + `2` monstros já prontos diretamente em `FerrumIXWorldData.cs` (`Models/Monsters/monster_slag_hound` e `Models/Monsters/monster_iron_general`) = **`145` caminhos únicos literais** nos 4 arquivos `*WorldData.cs` (`28 + 43 + 36 + 38 = 145`).

---

### 6.2 LOTE P0 — Essenciais de Alto Impacto (`37` Modelos 3D + `1` BGM)

> **Por que fazer primeiro:** estes `37` modelos + `1` trilha eliminam 100% dos monstros/chefes sem visual próprio, dão identidade única aos 4 marcos monumentais, aos 4 portões `[F]`, aos 4 NPCs de Dilema Moral e às peças/torres/flores dos enigmas.

#### Fase 3 · Ferrum-IX (`8` P0)
- [x] `Models/FerrumIX/Bosses/boss_ferrum_siege_walker.fbx` *(Mini-Boss Lv. 32)*
- [x] `Models/FerrumIX/Monsters/monster_ferrum_rail_trooper.fbx` *(Mob 5×)*
- [x] `Models/FerrumIX/Monsters/monster_ferrum_smog_drone.fbx` *(Mob 4×)*
- [x] `Models/FerrumIX/Architecture/arch_ferrum_foundry_tower.fbx` *(4×)*
- [x] `Models/FerrumIX/Architecture/arch_ferrum_refinery_citadel.fbx` *(1×)*
- [x] `Models/FerrumIX/Architecture/arch_ferrum_refinery_blast_gate.fbx` *(`[F] < 24 m`)*
- [x] `Models/FerrumIX/NPCs/npc_ferrum_dra_neda.fbx` *(NPC Dilema `[F] < 24 m`)*
- [x] `Models/FerrumIX/NPCs/npc_ferrum_operario.fbx` *(NPC 3×)*

#### Fase 4 · Nó-Zero (`11` P0)
- [x] `Models/NoZero/Bosses/boss_nozero_sentinel_of_yesterday.fbx` *(Boss Final Lv. 44)*
- [x] `Models/NoZero/Monsters/monster_nozero_crystal_crab.fbx` *(Mob 8×)*
- [x] `Models/NoZero/Monsters/monster_nozero_loop_wraith.fbx` *(Mob 8×)*
- [x] `Models/NoZero/Architecture/spire_nozero_metronome_citadel.fbx` *(1×)*
- [x] `Models/NoZero/Architecture/monument_nozero_clock_11_00.fbx` *(1×)*
- [x] `Models/NoZero/Architecture/gate_nozero_metronome_phase.fbx` *(`[F] < 24 m`)*
- [x] `Models/NoZero/Architecture/obelisk_nozero_chrono_pylon.fbx` *(6×)*
- [x] `Models/NoZero/NPCs/npc_nozero_solenne_violinist.fbx` *(NPC Dilema `[F] < 24 m`)*
- [x] `Models/NoZero/Tech/tower_nozero_freq_low.fbx` *(Enigma `[F] < 24 m`)*
- [x] `Models/NoZero/Tech/tower_nozero_freq_mid.fbx` *(Enigma `[F] < 24 m`)*
- [x] `Models/NoZero/Tech/tower_nozero_freq_high.fbx` *(Enigma `[F] < 24 m`)*

#### Fase 5 · Miragem de Vidro (`9` P0)
- [x] `Models/MiragemDeVidro/Bosses/boss_miragem_psychic_parasite.fbx` *(Boss Final Lv. 68)*
- [x] `Models/MiragemDeVidro/Bosses/boss_miragem_oracle_sphinx.fbx` *(Mini-Boss Lv. 65)*
- [x] `Models/MiragemDeVidro/Architecture/arch_miragem_oracle_cathedral.fbx` *(1×)*
- [x] `Models/MiragemDeVidro/Architecture/arch_miragem_blindspot_seal.fbx` *(`[F] < 24 m`)*
- [x] `Models/MiragemDeVidro/Architecture/arch_miragem_mirror_spire.fbx` *(4×)*
- [x] `Models/MiragemDeVidro/NPCs/npc_miragem_novico_elien.fbx` *(NPC Dilema `[F] < 24 m`)*
- [x] `Models/MiragemDeVidro/Puzzle/puzzle_miragem_chess_rook.fbx` *(Enigma `[F] < 24 m`)*
- [x] `Models/MiragemDeVidro/Puzzle/puzzle_miragem_chess_bishop.fbx` *(Enigma `[F] < 24 m`)*
- [x] `Models/MiragemDeVidro/Puzzle/puzzle_miragem_chess_king.fbx` *(Enigma `[F] < 24 m`)*

#### Fase 6 · Selva Venenosa de Vyr (`9` P0 3D + `1` BGM P0)
- [x] `Models/SelvaVyr/Bosses/boss_vyr_corrupted_alchemist.fbx` *(Boss Final Lv. 78)*
- [x] `Models/SelvaVyr/Bosses/boss_vyr_bio_sovereign.fbx` *(Mini-Boss Lv. 75)*
- [x] `Models/SelvaVyr/Architecture/arch_vyr_mother_canopy_trunk.fbx` *(1×)*
- [x] `Models/SelvaVyr/Architecture/arch_vyr_dredge_spore_gate.fbx` *(`[F] < 24 m`)*
- [x] `Models/SelvaVyr/Architecture/arch_vyr_alchemical_dredge_crane.fbx` *(2×)*
- [x] `Models/SelvaVyr/NPCs/npc_vyr_cria_albina.fbx` *(NPC Dilema `[F] < 24 m`)*
- [x] `Models/SelvaVyr/Flora/flora_vyr_mother_flower_alpha.fbx` *(Enigma `[F] < 24 m`)*
- [x] `Models/SelvaVyr/Flora/flora_vyr_mother_flower_beta.fbx` *(Enigma `[F] < 24 m`)*
- [x] `Models/SelvaVyr/Flora/flora_vyr_mother_flower_gamma.fbx` *(Enigma `[F] < 24 m`)*
- [x] `Audio/BGM/bgm_selva_vyr.ogg` *(Trilha sonora exclusiva da Fase 6)*

---

### 6.3 LOTE P1 — Identidade Visual Completa das 16 Zonas (`53` Modelos 3D)

#### Fase 3 · Ferrum-IX (`10` P1: `4` Estruturas + `6` Outros)
- [x] `Models/FerrumIX/Architecture/arch_ferrum_civic_dome.fbx`
- [x] `Models/FerrumIX/Architecture/arch_ferrum_riveted_bridge_arch.fbx`
- [x] `Models/FerrumIX/Architecture/arch_ferrum_acid_pipe_wall.fbx`
- [x] `Models/FerrumIX/Architecture/arch_ferrum_worker_shelter.fbx`
- [x] `Models/FerrumIX/Interactives/mach_ferrum_manometer_console.fbx` *(`[F] < 24 m`)*
- [x] `Models/FerrumIX/Interactives/station_ferrum_medical_pod.fbx` *(`[F] < 24 m`)*
- [x] `Models/FerrumIX/Interactives/beacon_ferrum_orbital_extraction.fbx` *(`[F] < 24 m`)*
- [x] `Models/FerrumIX/Interactives/checkpoint_ferrum_monolith.fbx` *(`[F] < 24 m`)*
- [x] `Models/FerrumIX/Machinery/mach_ferrum_gantry_crane.fbx`
- [x] `Models/FerrumIX/Machinery/mach_ferrum_slag_crucible.fbx`

#### Fase 4 · Nó-Zero (`16` P1: `7` Estruturas + `9` Outros)
- [x] `Models/NoZero/Architecture/rotunda_nozero_mirror_hall.fbx`
- [x] `Models/NoZero/Architecture/bastion_nozero_server_cathedral.fbx`
- [x] `Models/NoZero/Architecture/tower_nozero_obsidian_needle.fbx`
- [x] `Models/NoZero/Architecture/arch_nozero_bridge_span.fbx`
- [x] `Models/NoZero/Architecture/mirror_nozero_prism_pillar.fbx`
- [x] `Models/NoZero/Architecture/arch_nozero_reflection_portal.fbx`
- [x] `Models/NoZero/Architecture/arch_nozero_pendulum_niche.fbx`
- [x] `Models/NoZero/NPCs/npc_nozero_loop_citizen_a.fbx`
- [x] `Models/NoZero/NPCs/npc_nozero_loop_citizen_b.fbx`
- [x] `Models/NoZero/Tech/station_nozero_harmonic_heal.fbx` *(`[F] < 24 m`)*
- [x] `Models/NoZero/Tech/beacon_nozero_extraction_pad.fbx` *(`[F] < 24 m`)*
- [x] `Models/NoZero/Props/checkpoint_nozero_monolith.fbx` *(`[F] < 24 m`)*
- [x] `Models/NoZero/Tech/core_nozero_temporal_gyro.fbx`
- [x] `Models/NoZero/Tech/server_nozero_quantum_rack.fbx`
- [x] `Models/NoZero/Tech/rack_nozero_memory_cell.fbx`
- [x] `Models/NoZero/Props/prop_nozero_floating_shard_obelisk.fbx`

#### Fase 5 · Miragem de Vidro (`13` P1: `7` Estruturas + `6` Outros)
- [x] `Models/MiragemDeVidro/Architecture/arch_miragem_glass_rotunda.fbx`
- [x] `Models/MiragemDeVidro/Architecture/arch_miragem_crypt_dome.fbx`
- [x] `Models/MiragemDeVidro/Architecture/arch_miragem_white_crypt_hall.fbx`
- [x] `Models/MiragemDeVidro/Architecture/arch_miragem_chain_portal.fbx`
- [x] `Models/MiragemDeVidro/Architecture/arch_miragem_prism_arch.fbx`
- [x] `Models/MiragemDeVidro/Architecture/arch_miragem_labyrinth_arch.fbx`
- [x] `Models/MiragemDeVidro/Architecture/arch_miragem_marble_pillar.fbx`
- [x] `Models/MiragemDeVidro/NPCs/npc_miragem_monk_novice.fbx`
- [x] `Models/MiragemDeVidro/Props/prop_miragem_silence_fountain.fbx` *(`[F] < 24 m`)*
- [x] `Models/MiragemDeVidro/Props/beacon_miragem_orbital_extraction.fbx` *(`[F] < 24 m`)*
- [x] `Models/MiragemDeVidro/Props/checkpoint_miragem_monolith.fbx` *(`[F] < 24 m`)*
- [x] `Models/MiragemDeVidro/Props/prop_miragem_mirror_obelisk.fbx`
- [x] `Models/MiragemDeVidro/Props/prop_miragem_vitrified_shard.fbx`

#### Fase 6 · Selva Venenosa de Vyr (`14` P1: `4` Estruturas + `10` Outros)
- [x] `Models/SelvaVyr/Architecture/arch_vyr_root_arch.fbx`
- [x] `Models/SelvaVyr/Architecture/arch_vyr_nursery_stained_arch.fbx`
- [x] `Models/SelvaVyr/Architecture/arch_vyr_sanctuary_arch.fbx`
- [x] `Models/SelvaVyr/Architecture/arch_vyr_alchemical_pipeline.fbx`
- [x] `Models/SelvaVyr/Props/prop_vyr_nectar_fountain.fbx` *(`[F] < 24 m`)*
- [x] `Models/SelvaVyr/Props/prop_vyr_extraction_beacon.fbx` *(`[F] < 24 m`)*
- [x] `Models/SelvaVyr/Props/prop_vyr_checkpoint_monolith.fbx` *(`[F] < 24 m`)*
- [x] `Models/SelvaVyr/Props/prop_vyr_chemical_vat.fbx`
- [x] `Models/SelvaVyr/Flora/flora_vyr_canopy_tree_01.fbx`
- [x] `Models/SelvaVyr/Flora/flora_vyr_canopy_tree_02.fbx`
- [x] `Models/SelvaVyr/Flora/flora_vyr_glass_canopy_a.fbx`
- [x] `Models/SelvaVyr/Flora/flora_vyr_glass_canopy_b.fbx`
- [x] `Models/SelvaVyr/Flora/flora_vyr_giant_mushroom_01.fbx`
- [x] `Models/SelvaVyr/Flora/flora_vyr_giant_mushroom_02.fbx`

---

### 6.4 LOTE P2 — Polimento, Baús, Props & Variantes Opcionais (`53` Modelos 3D + `4` Bônus)

#### A. Polimento Exclusivo do Cenário (`38` Modelos 3D)
- **Fase 3 · Ferrum-IX (`6`):**
  - [x] `Models/FerrumIX/Machinery/mach_ferrum_welding_arm.fbx`
  - [x] `Models/FerrumIX/Interactives/chest_ferrum_supply.fbx` *(`[F] < 24 m`)*
  - [x] `Models/FerrumIX/Interactives/super_chest_ferrum_vault.fbx` *(`[F] < 24 m`)*
  - [x] `Models/FerrumIX/Props/prop_ferrum_ballistic_crate.fbx`
  - [x] `Models/FerrumIX/Props/prop_ferrum_sulfur_tank.fbx`
  - [x] `Models/FerrumIX/Props/prop_ferrum_slag_cliff.fbx`
- **Fase 4 · Nó-Zero (`13`):**
  - [x] `Models/NoZero/Architecture/arch_nozero_mirror_frame.fbx`
  - [x] `Models/NoZero/Architecture/pedestal_nozero_prism_ring.fbx`
  - [x] `Models/NoZero/Tech/scanner_nozero_chronos_relay.fbx`
  - [x] `Models/NoZero/Tech/arm_nozero_fiber_loom.fbx`
  - [x] `Models/NoZero/Props/chest_nozero_quantum_cache.fbx` *(`[F] < 24 m`)*
  - [x] `Models/NoZero/Props/super_chest_nozero_metronome_vault.fbx` *(`[F] < 24 m`)*
  - [x] `Models/NoZero/Props/prop_nozero_glass_sculpture_a.fbx`
  - [x] `Models/NoZero/Props/prop_nozero_glass_sculpture_b.fbx`
  - [x] `Models/NoZero/Props/prop_nozero_chrono_fountain.fbx`
  - [x] `Models/NoZero/Props/prop_nozero_sentinel_statue.fbx`
  - [x] `Models/NoZero/Props/prop_nozero_neon_lantern.fbx`
  - [x] `Models/NoZero/Props/prop_nozero_quantum_node.fbx`
  - [x] `Models/NoZero/Props/vehicle_nozero_frozen_shuttle.fbx`
- **Fase 5 · Miragem de Vidro (`9`):**
  - [x] `Models/MiragemDeVidro/Architecture/arch_miragem_oracle_niche.fbx`
  - [x] `Models/MiragemDeVidro/Props/chest_miragem_reliquary.fbx` *(`[F] < 24 m`)*
  - [x] `Models/MiragemDeVidro/Props/super_chest_miragem_oracle_vault.fbx` *(`[F] < 24 m`)*
  - [x] `Models/MiragemDeVidro/Props/prop_miragem_celestial_armillary.fbx`
  - [x] `Models/MiragemDeVidro/Props/prop_miragem_oracle_lectern.fbx`
  - [x] `Models/MiragemDeVidro/Props/prop_miragem_oracle_statue.fbx`
  - [x] `Models/MiragemDeVidro/Props/prop_miragem_prism_lamp.fbx`
  - [x] `Models/MiragemDeVidro/Props/prop_miragem_glass_tree.fbx`
  - [x] `Models/MiragemDeVidro/Props/prop_miragem_marble_bench.fbx`
- **Fase 6 · Selva Venenosa de Vyr (`10`):**
  - [x] `Models/SelvaVyr/Flora/flora_vyr_scorched_root_tree.fbx`
  - [x] `Models/SelvaVyr/Flora/flora_vyr_venom_orchid_01.fbx`
  - [x] `Models/SelvaVyr/Flora/flora_vyr_venom_orchid_02.fbx`
  - [x] `Models/SelvaVyr/Flora/flora_vyr_spore_bed.fbx`
  - [x] `Models/SelvaVyr/Props/prop_vyr_spore_chest.fbx` *(`[F] < 24 m`)*
  - [x] `Models/SelvaVyr/Props/prop_vyr_dredge_super_chest.fbx` *(`[F] < 24 m`)*
  - [x] `Models/SelvaVyr/Props/prop_vyr_incendiary_canister.fbx`
  - [x] `Models/SelvaVyr/Props/prop_vyr_nursery_nest_planter.fbx`
  - [x] `Models/SelvaVyr/Props/prop_vyr_crystal_root_node.fbx`
  - [x] `Models/SelvaVyr/Props/prop_vyr_ravine_cliff.fbx`

#### B. Variantes Opcionais de Fase (`15` Modelos 3D — já possuem `.fbx` base oficial pronto no projeto!)
- **Variantes de Monstros & Mini-Boss (`7`):**
  - [x] `Models/NoZero/Bosses/miniboss_nozero_abyssal_paladin.fbx` *(base pronta: `monster_abyssal_paladin.fbx`)*
  - [x] `Models/MiragemDeVidro/Monsters/monster_miragem_void_beetle.fbx` *(base pronta: `monster_void_beetle.fbx`)*
  - [x] `Models/MiragemDeVidro/Monsters/monster_miragem_photon_scorpion.fbx` *(base pronta: `monster_photon_scorpion.fbx`)*
  - [x] `Models/MiragemDeVidro/Monsters/monster_miragem_abyssal_eye.fbx` *(base pronta: `monster_abyssal_eye.fbx`)*
  - [x] `Models/SelvaVyr/Monsters/monster_vyr_carnivore_bloom.fbx` *(base pronta: `monster_carnivore_plant.fbx`)*
  - [x] `Models/SelvaVyr/Monsters/monster_vyr_venom_stalker.fbx` *(base pronta: `monster_venom_stalker.fbx`)*
  - [x] `Models/SelvaVyr/Monsters/monster_vyr_crystal_wyvern.fbx` *(base pronta: `monster_crystal_wyvern.fbx`)*
- **Variantes de Heróis Lendários & Altares de Cristal (`8` · todos `[F] < 24 m`):**
  - [x] `Models/FerrumIX/NPCs/npc_ferrum_dante_ferros.fbx` *(base pronta: `Legendary_03_DanteFerros.fbx`)*
  - [x] `Models/FerrumIX/Crystals/cristal_destino_03.fbx` *(base pronta: `cristal_destino_03.fbx`)*
  - [x] `Models/NoZero/NPCs/npc_nozero_rhea_voss.fbx` *(base pronta: `Legendary_06_RheaVoss.fbx`)*
  - [x] `Models/NoZero/Props/altar_nozero_crystal_04.fbx` *(base pronta: `cristal_destino_04.fbx`)*
  - [x] `Models/MiragemDeVidro/NPCs/npc_miragem_lucien_vey.fbx` *(base pronta: `Legendary_04_LucienVey.fbx`)*
  - [x] `Models/MiragemDeVidro/Puzzle/altar_miragem_future_crystal.fbx` *(base pronta: `cristal_destino_05.fbx`)*
  - [x] `Models/SelvaVyr/NPCs/npc_vyr_nyra_astria.fbx` *(base pronta: `Legendary_05_NyraAstria.fbx`)*
  - [x] `Models/SelvaVyr/Props/prop_vyr_life_crystal_altar.fbx` *(base pronta: `cristal_destino_06.fbx`)*

#### C. Bônus Opcional — 4 Equipamentos Únicos de Chefe (`BossUniqueItemRules.cs`)
- [x] `Models/Weapons/boss_escudo_fornalha_kargos.fbx` *(ativo em `BossUniqueItemRules.cs`; fallback anterior: `Models/Weapons/esc_t3_egide_obsidiana.fbx`)*
- [x] `Models/Equipment/boss_diadema_prisma_nozero.fbx` *(ativo em `BossUniqueItemRules.cs`; fallback anterior: `Models/Equipment/elm_t3_diadema_astral.fbx`)*
- [x] `Models/Equipment/boss_coroa_oraculo_miragem.fbx` *(ativo em `BossUniqueItemRules.cs`; fallback anterior: `Models/Equipment/elm_t4_coroa_estelar.fbx`)*
- [x] `Models/Equipment/boss_manoplas_soberana_vyr.fbx` *(ativo em `BossUniqueItemRules.cs`; fallback anterior: `Models/Equipment/luv_t5_luvas_arquiteto.fbx`)*
