# 3ª Fase — Ferrum-IX (Fornalha Industrial · Capítulo III) — Lista Completa de Assets 3D & Prompts

> **Cena oficial jogável:** `Game/Assets/Scenes/Scene_FerrumIX.unity`  
> **Controlador & Builder:** `Game/Assets/Scripts/Presentation/FerrumIX/` (`FerrumIXRuntimeController*.cs`, `FerrumIXWorldBuilder.cs`, `FerrumIXAssetSlotLoader.cs`)  
> **Planta 400×400 m (4 Zonas):** `Game/Assets/Scripts/Core/FerrumIX/FerrumIXWorldData.cs`  
> **Arte de referência oficial:** `Game/Assets/Resources/Textures/UI/Loading/loading_ferrum_ix.jpg`  
> **Trilha BGM oficial:** `Game/Assets/Resources/Audio/BGM/bgm_ferrum_ix.ogg`

---

## 1. Como funciona o Sistema Plug-and-Play (Zero Caixa Cinza!)

A **3ª Fase (`Scene_FerrumIX.unity`) já está 100% jogável agora** com **modelos 3D reais** em todos os 70+ slots de cenário e nos 16 spawns de inimigos (passando 100% no `InteractableVisualGuard`).

Sempre que você exportar um novo modelo `.fbx` exclusivo de Ferrum-IX e colocá-lo no caminho exato indicado abaixo dentro de `Game/Assets/Resources/Models/FerrumIX/...`, o **`FerrumIXAssetSlotLoader`** e o **`FerrumIXRuntimeController.Combat`** detectam e trocam automaticamente o modelo provisório pelo seu asset exclusivo **sem precisar editar uma única linha de código ou cena**.

### Regras Técnicas Obrigatórias de Exportação (`.fbx` / Blender → Unity URP)
- **Pivô:** centralizado em `(X=0, Z=0)` com **pés/base em `Y = 0.0`**.
- **Frente do modelo:** eixo **`+Z`** (personagens, monstros, canhões e portões olhando para frente).
- **Escala:** `1 unidade = 1 metro` com *Apply All Transforms* (`Ctrl + A`) no Blender.
- **Trava de Visual 3D (`docs/INTERACTABLE_VISUAL_GUARD.md`):** todo interagível `[F]` precisa ter `MeshRenderer` ou `SkinnedMeshRenderer` válido, zero materiais nulos/rosa e **footprint horizontal menor que `24 m`** (`X < 24 m` e `Z < 24 m`).
- **Texturas PBR (1K para props/mobs, 2K para chefes/arquitetura):** `_albedo.png` (sRGB), `_normal.png` (Normal Map), `_metallic.png` (R=Metallic, A=Smoothness) e `_emissive.png` (HDR para magma, LEDs, runas âmbar/ciano e visores).

---

## 2. Assets 3D que JÁ EXISTEM no Repositório (Já Vivos em Ferrum-IX!)

Estes assets oficiais já estavam prontos no projeto e **NÃO precisam ser recriados**:

| Asset já pronto | Caminho atual em `Game/Assets/Resources/` | Onde entra em Ferrum-IX |
| :--- | :--- | :--- |
| **Dante Ferros (Herói Lendário)** | `Models/Characters/Legendaries/Legendary_03_DanteFerros.fbx` | NPC recrutável em `03a` + aliado atirador de elite na party |
| **Arma Única de Dante (`Canhão Gravitacional Singular`)** | `Models/Weapons/wpn_leg_engenheiro.fbx` | Equipada automaticamente em Dante ao recrutar |
| **Chefe Final: General Blindado Kargos** | `Models/Monsters/monster_iron_general.fbx` | Boss Final Lv. 34 (3 fases) na Caldeira do Núcleo (`03d`) |
| **Cão de Escória Industrial** | `Models/Monsters/monster_slag_hound.fbx` | Monstro comum Lv. 22–29 nas 4 zonas |
| **Fragmento 3/7 — Cristal Cinético** | `Models/Crystals/cristal_destino_03.fbx` | Pedestal da vitória no extremo Norte (`03d`) |
| **Guindaste Pórtico / Forja / Braços Robóticos / Comporta** | `Models/Hangar/Props/hangar_{gantry_crane,ship_forge,robot_arms,blast_door,forge_console,tactical_desk,cargo_crate,power_cart}.fbx` | Fallback industrial de alta qualidade para `03a`/`03c`/`03d` |
| **Shader + Texturas de Lava Fundida** | `Shaders/VFX/VFX_HangarMoltenLava.shader` + `Textures/Hangar/ForgeVfx/hangar_lava_crust_*.png` | Rios de Ferro Líquido e 4 Cascatas Gigantes |
| **Cúpula / Dutos / Torres / Cargueiros** | `Models/AureaNexo/...` + `Models/KharDun/...` + `Prefabs/World/PD_CheckpointMonolith.prefab` | Fallbacks estruturais, baús, checkpoints e tráfego aéreo |

---

## 3. Lista Completa dos 25 Novos Assets 3D para Completar a Fase 3 (Plug-and-Play)

> **Resumo por prioridade:**  
> - **P0 — Essenciais (8 assets):** 3 Inimigos/Mini-Boss + 2 NPCs + 3 Peças Heroicas da Refinaria/Caldeira (mudam completamente a cara única da fase).  
> - **P1 — Identidade Visual da Fornalha (10 assets):** Arquitetura monumental fiel à `loading_ferrum_ix.jpg`, pontes, cúpula, manômetros, posto médico e portão.  
> - **P2 — Polimento & Props Exclusivos (7 assets):** Maquinário de fornalha, baús temáticos de Ferrum-IX, caixotes balísticos, tanques de enxofre e rochas de escória.

---

### A. Inimigos & Mini-Boss (3 Assets — Prioridade P0)

| # | Prioridade | Nome do Asset | Caminho Exato Plug-and-Play (`Resources/...`) | Altura / Dimensão | Orçamento | Fallback Atual |
| :---: | :---: | :--- | :--- | :---: | :---: | :--- |
| **01** | **P0** | **Andarilho de Cerco de Ferrum-IX (Mini-Boss Lv. 32)** | `Models/FerrumIX/Bosses/boss_ferrum_siege_walker.fbx` | `3,6 m × 3,8 m × 3,6 m` | 18k–26k tris + Rig | `monster_mechanical_dragon` |
| **02** | **P0** | **Soldado Balístico da Ordem (Lv. 28–32)** | `Models/FerrumIX/Monsters/monster_ferrum_rail_trooper.fbx` | `2,0 m` (Humanoid) | 12k–18k tris + Rig | `Class_07_LancadorOrbital` |
| **03** | **P0** | **Drone de Fumaça Ácida (Lv. 24–30)** | `Models/FerrumIX/Monsters/monster_ferrum_smog_drone.fbx` | `1,85 m × 1,6 m × 1,6 m` | 8k–12k tris | `collector_concept_02_hover_drone` |

#### Prompts 2D (Frente / Costas / 3-4) → Escultura 3D — Grupo A
- **01 · `boss_ferrum_siege_walker`:**  
  `3D game boss concept sheet (front view, back view, 3/4 view), neutral dark studio background, orthographic turnaround: colossal industrial quadrupedal siege mech walker from volcanic forge world Ferrum-IX, heavy riveted gunmetal iron armor plates scorched by magma, glowing molten orange furnace core inside chest ribs, twin heavy hydraulic siege cannons mounted on shoulders, articulated piston legs with slag claws, subtle copper-amber emissive vents, AAA sci-fi dieselpunk meets cosmic Anunnaki industrial style, clean silhouette, no text.`
- **02 · `monster_ferrum_rail_trooper`:**  
  `3D game enemy character turnaround sheet (front, back, 3/4 view), neutral dark background, T-pose: heavy armored Order of the Loop ballistic soldier from volcanic industrial planet Ferrum-IX, matte charcoal titanium power armor with weathered copper trim, sealed orange-visor gas-mask helmet, heavy magnetized rail-rifle with glowing cyan-amber coils, thermal backpack exhausts, AAA game-ready realistic PBR style, no text.`
- **03 · `monster_ferrum_smog_drone`:**  
  `3D game enemy turnaround sheet (front, side, back, 3/4 view), neutral dark studio background: hovering industrial toxic smog sentinel drone from Ferrum-IX, spherical riveted rusted-steel chassis, twin rotating brass exhaust turbines venting toxic green acid mist, glowing emerald-amber optic lens eye, three underslung chemical canisters and acid nozzle, AAA sci-fi industrial PBR asset, no text.`

---

### B. NPCs Exclusivos de Ferrum-IX (2 Assets — Prioridade P0)

| # | Prioridade | Nome do Asset | Caminho Exato Plug-and-Play (`Resources/...`) | Altura | Orçamento | Fallback Atual |
| :---: | :---: | :--- | :--- | :---: | :---: | :--- |
| **04** | **P0** | **Doutora Neda (Líder da Cúpula Sul — Dilema Moral)** | `Models/FerrumIX/NPCs/npc_ferrum_dra_neda.fbx` | `1,78 m` (Humanoid) | 14k–20k tris + Rig | `Class_01_BioAlquimista` |
| **05** | **P0** | **Operário da Refinaria (Civis da Cúpula Sul · 3 instâncias)** | `Models/FerrumIX/NPCs/npc_ferrum_operario.fbx` | `1,72 m` (Humanoid) | 10k–14k tris + Rig | `npc_koor_miner_a` |

*(Nota: o slot `Models/FerrumIX/NPCs/npc_ferrum_dante_ferros` já usa automaticamente o modelo oficial pronto `Legendary_03_DanteFerros.fbx` — só crie se quiser uma variante exclusiva de capa de poeira.)*

#### Prompts 2D → Escultura 3D — Grupo B
- **04 · `npc_ferrum_dra_neda`:**  
  `3D RPG NPC character turnaround sheet (front, back, 3/4 view), T-pose, neutral dark background: Doctor Neda, resilient chief medical officer of an industrial dome colony on volcanic planet Ferrum-IX, practical white-and-slate reinforced hazmat medical coat weathered with soot, glowing cyan holographic diagnostic wrist-gauntlet, respirator collar around neck, calm determined expression, realistic AAA sci-fi PBR character, no text.`
- **05 · `npc_ferrum_operario`:**  
  `3D RPG NPC character turnaround sheet (front, back, 3/4 view), T-pose, neutral dark background: industrial foundry worker from Ferrum-IX, heavy heat-resistant dark leather apron over orange-ochre utility jumpsuit, welding goggles pushed onto forehead, protective gloves and sturdy steel-toe boots, carrying compact thermal wrench on belt, AAA realistic PBR game character, no text.`

---

### C. Arquitetura Monumental, Pontes & Portão (7 Assets — Prioridade P0/P1)

| # | Prioridade | Nome do Asset | Caminho Exato Plug-and-Play (`Resources/...`) | Dimensão `(X × Y × Z)` | Instâncias | Fallback Atual |
| :---: | :---: | :--- | :--- | :---: | :---: | :--- |
| **06** | **P0** | **Torre Gigante de Fundição com Bica de Lava** | `Models/FerrumIX/Architecture/arch_ferrum_foundry_tower.fbx` | `38 m × 72 m × 38 m` | 4× | `building_hydro_aether_forge` |
| **07** | **P0** | **Cidadela do Núcleo da Refinaria (Fundo Norte)** | `Models/FerrumIX/Architecture/arch_ferrum_refinery_citadel.fbx` | `54 m × 96 m × 54 m` | 1× | `building_macro_central_citadel...` |
| **08** | **P0** | **Portão Blindado da Refinaria `[F]`** *(interagível `< 24 m`)* | `Models/FerrumIX/Architecture/arch_ferrum_refinery_blast_gate.fbx` | `14 m × 10,5 m × 4 m` | 1× | `hangar_blast_door` |
| **09** | **P1** | **Cúpula Civil Pressurizada da Cúpula Sul (`03b`)** | `Models/FerrumIX/Architecture/arch_ferrum_civic_dome.fbx` | `26 m × 18 m × 26 m` | 1× | `building_astral_lyceum_rotunda_dome` |
| **10** | **P1** | **Arco Estrutural Rebitado das Pontes de Lava** | `Models/FerrumIX/Architecture/arch_ferrum_riveted_bridge_arch.fbx` | `16 m × 11 m × 4 m` | 4× | `prop_mine_support_arch` |
| **11** | **P1** | **Muralha de Dutos Ácidos & Tubulações Industriais** | `Models/FerrumIX/Architecture/arch_ferrum_acid_pipe_wall.fbx` | `16 m × 9 m × 4 m` | 3× | `arch_duct_pipes_wall` / `outfall_wall` |
| **12** | **P1** | **Abrigo Pressurizado dos 400 Operários (`03b`)** | `Models/FerrumIX/Architecture/arch_ferrum_worker_shelter.fbx` | `7,5 m × 4,5 m × 6 m` | 2× | `camp_shelter_khardun` |

#### Prompts 2D → Escultura 3D — Grupo C
- **06 · `arch_ferrum_foundry_tower`:**  
  `3D sci-fi architectural asset sheet (front, side, 3/4 view), neutral dark background: colossal dark gunmetal industrial blast-furnace foundry tower matching Ferrum-IX concept art, tapered brutalist steel buttresses, riveted iron plating, elevated magma pouring spout channel glowing molten orange-gold, smokestack crowns and warning amber beacons, AAA game modular landmark, watertight geometry, no text.`
- **07 · `arch_ferrum_refinery_citadel`:**  
  `3D sci-fi monumental landmark turnaround (front, 3/4 view), neutral dark background: massive central refinery citadel cathedral of iron and obsidian on Ferrum-IX, towering industrial furnace spires, giant glowing amber reactor rings embedded in dark steel ribs, brutalist Anunnaki-industrial silhouettes, glowing lava vents at the base, AAA environment centerpiece, no text.`
- **08 · `arch_ferrum_refinery_blast_gate`:**  
  `3D game environment hero prop (front, back, 3/4 view), neutral dark background: massive 14-meter wide reinforced armored refinery blast gate, twin interlocking hydraulic steel doors with chevron hazard stripes, heavy locking pistons, glowing amber-red lock indicator strips and central Anunnaki kinetic seal emblem, cleanly framed archway, AAA PBR asset, no text.`
- **09 · `arch_ferrum_civic_dome`:**  
  `3D sci-fi architectural asset (front, top-3/4 view), neutral dark background: pressurized civilian geodesic refuge dome for a harsh volcanic industrial planet, heavy weathered gunmetal steel ribs framing glowing reinforced teal-blue armored glass panels, airlock entrance bay, external atmospheric filter fans, AAA game building, no text.`
- **10 · `arch_ferrum_riveted_bridge_arch`:**  
  `3D environment modular prop (front, side, 3/4 view), neutral dark background: monumental riveted steel truss bridge arch spanning a lava canyon, weathered dark iron beams, orange industrial warning lamps mounted on top, scorched heat patina at the pillars, clean pass-through opening underneath, AAA game bridge arch, no text.`
- **11 · `arch_ferrum_acid_pipe_wall`:**  
  `3D modular industrial wall segment (front, 3/4 view), neutral dark background: heavy industrial retaining wall lined with massive corroded steel pipes, pressure valves, leaking green acid drainage spouts with glowing emerald residue, steel grates and bolted flanges, AAA sci-fi environment kit, no text.`
- **12 · `arch_ferrum_worker_shelter`:**  
  `3D sci-fi modular shelter prop (front, side, 3/4 view), neutral dark background: compact prefabricated armored worker refuge cabin, corrugated dark titanium hull, yellow-amber exterior status light, sealed pressure hatch door, external air-scrubber unit, weathered industrial PBR textures, no text.`

---

### D. Maquinário & Estações Interagíveis `[F]` (9 Assets — Prioridade P1/P2)

> Todos os interagíveis abaixo têm footprint `< 6 m` para 100% de conformidade com `InteractableVisualGuard`.

| # | Prioridade | Nome do Asset | Caminho Exato Plug-and-Play (`Resources/...`) | Dimensão `(X × Y × Z)` | Instâncias | Fallback Atual |
| :---: | :---: | :--- | :--- | :---: | :---: | :--- |
| **13** | **P1** | **Console de Manômetro da Malha de Pressão `[F]`** | `Models/FerrumIX/Interactives/mach_ferrum_manometer_console.fbx` | `2,8 m × 2,9 m × 2,4 m` | 3× | `hangar_forge_console` |
| **14** | **P1** | **Posto Médico Pressurizado da Cúpula Sul `[F]`** | `Models/FerrumIX/Interactives/station_ferrum_medical_pod.fbx` | `3,6 m × 2,4 m × 2,4 m` | 1× | `hangar_tactical_desk` |
| **15** | **P1** | **Farol de Extração Orbital para Nave-Mãe `[F]`** | `Models/FerrumIX/Interactives/beacon_ferrum_orbital_extraction.fbx` | `3,4 m × 4,6 m × 3,4 m` | 1× | `tech_astral_fast_travel_beacon` |
| **16** | **P1** | **Monólito de Checkpoint Industrial de Ferrum-IX `[F]`** | `Models/FerrumIX/Interactives/checkpoint_ferrum_monolith.fbx` | `2,6 m × 3,0 m × 2,6 m` | 3× | `PD_CheckpointMonolith` |
| **17** | **P1** | **Guindaste Pórtico Pesado de Ferrum-IX** | `Models/FerrumIX/Machinery/mach_ferrum_gantry_crane.fbx` | `14 m × 16 m × 10 m` | 4× | `hangar_gantry_crane` |
| **18** | **P1** | **Cadinho de Metal Fundido da Refinaria** | `Models/FerrumIX/Machinery/mach_ferrum_slag_crucible.fbx` | `9,5 m × 8,5 m × 9,5 m` | 4× | `hangar_ship_forge` |
| **19** | **P2** | **Braço Robótico de Solda Industrial** | `Models/FerrumIX/Machinery/mach_ferrum_welding_arm.fbx` | `5 m × 6,5 m × 5 m` | 2× | `hangar_robot_arms` |
| **20** | **P2** | **Baú Blindado de Suprimentos de Ferrum-IX `[F]`** | `Models/FerrumIX/Interactives/chest_ferrum_supply.fbx` | `2,0 m × 1,5 m × 1,6 m` | 3× | `treasure_chest_anu` |
| **21** | **P2** | **Super Baú Cofre da Refinaria `[F]`** | `Models/FerrumIX/Interactives/super_chest_ferrum_vault.fbx` | `2,4 m × 1,9 m × 2,0 m` | 1× | `super_treasure_chest_anu` |

#### Prompts 2D → Escultura 3D — Grupo D
- **13 · `mach_ferrum_manometer_console`:**  
  `3D interactive game console prop (front, side, 3/4 view), neutral dark background: industrial high-pressure steam manometer control terminal, heavy steel valve wheel, three giant illuminated pressure dial gauges glowing amber and cyan, copper hydraulic pipes anchored to base plate, holographic readout plate, AAA PBR sci-fi prop, no text.`
- **14 · `station_ferrum_medical_pod`:**  
  `3D interactive game station prop (front, 3/4 view), neutral dark background: sci-fi industrial emergency medical recovery kiosk, clean white-and-gunmetal armored housing, glowing cyan-emerald medical bio-scanner holographic emitters, side nanite serum canisters, clean hospital contrast against foundry soot, AAA PBR game asset, no text.`
- **15 · `beacon_ferrum_orbital_extraction`:**  
  `3D interactive sci-fi prop (front, 3/4 view), neutral dark background: heavy orbital extraction transponder beacon for mothership teleportation, octagonal dark titanium base with gold Anunnaki filigree, vertical telescoping antenna with glowing cyan-gold energy core rings hovering at the apex, AAA game asset, no text.`
- **16 · `checkpoint_ferrum_monolith`:**  
  `3D interactive checkpoint shrine (front, 3/4 view), neutral dark background: Anunnaki cosmic checkpoint monolith adapted to industrial Ferrum-IX, dark obsidian-iron obelisk braced by bronze hydraulic clamps, vertical glowing golden-cyan energy crystal channel down the center, stepped hexagonal metallic pedestal, AAA PBR game asset, no text.`
- **17 · `mach_ferrum_gantry_crane`:**  
  `3D industrial environment landmark (front, side, 3/4 view), neutral dark background: colossal weathered yellow-ochre and charcoal steel shipyard gantry crane from Ferrum-IX, heavy truss legs, overhead trolley beam carrying hooked industrial slag chain, warning floodlights, scorched metal PBR finish, no text.`
- **18 · `mach_ferrum_slag_crucible`:**  
  `3D industrial hero machinery (front, 3/4 view), neutral dark background: giant molten iron blast crucible cauldron, thick riveted dark cast-iron vat brimming with glowing incandescent orange-gold molten metal, heavy pouring lip, hydraulic tilt arms and chimney vents, AAA PBR game asset, no text.`
- **19 · `mach_ferrum_welding_arm`:**  
  `3D industrial machinery prop (front, side, 3/4 view), neutral dark background: heavy articulated factory plasma welding robotic arm mounted on a bolted steel pedestal, hydraulic pistons, weathered safety orange and dark grey casing, glowing cyan plasma arc torch head, AAA sci-fi prop, no text.`
- **20 · `chest_ferrum_supply`:**  
  `3D RPG loot chest prop (front, 3/4 view), neutral dark background: reinforced military-industrial supply chest from Ferrum-IX, dark gunmetal alloy case with bronze corner guards, glowing amber lock bar and riveted steel latches, AAA PBR game prop, no text.`
- **21 · `super_chest_ferrum_vault`:**  
  `3D RPG epic loot vault chest (front, 3/4 view), neutral dark background: ornate heavy Anunnaki-industrial refinery vault chest, obsidian and brushed gold plating over armored titanium, glowing molten-gold and cyan crystal core clasp in the center, hydraulic side struts, AAA PBR hero prop, no text.`

---

### E. Props Industriais, Ambiente & Item Único do Chefe (4 Assets — Prioridade P2)

| # | Prioridade | Nome do Asset | Caminho Exato Plug-and-Play (`Resources/...`) | Dimensão `(X × Y × Z)` | Instâncias | Fallback Atual |
| :---: | :---: | :--- | :--- | :---: | :---: | :--- |
| **22** | **P2** | **Caixote Balístico da Ordem** | `Models/FerrumIX/Props/prop_ferrum_ballistic_crate.fbx` | `3,0 m × 2,2 m × 3,0 m` | 10× | `hangar_cargo_crate` |
| **23** | **P2** | **Tanque Pressurizado de Enxofre & Energia** | `Models/FerrumIX/Props/prop_ferrum_sulfur_tank.fbx` | `3,2 m × 2,6 m × 2,4 m` | 4× | `hangar_power_cart` |
| **24** | **P2** | **Penhasco de Basalto & Escória Vulcânica** | `Models/FerrumIX/Props/prop_ferrum_slag_cliff.fbx` | `22 m × 28 m × 22 m` | 6× | `prop_basalt_columns` |
| **25** | **P2** | **Escudo Único de Chefe: Égide da Fornalha de Kargos** *(Equipável na mão esquerda + Vitrine 3D)* | `Models/Weapons/boss_escudo_fornalha_kargos.fbx` | `1,15 m × 1,35 m × 0,25 m` | Drop Boss | `esc_t3_egide_obsidiana` |

#### Prompts 2D → Escultura 3D — Grupo E
- **22 · `prop_ferrum_ballistic_crate`:**  
  `3D sci-fi industrial cover prop (front, 3/4 view), neutral dark background: heavy armored military munitions crate, beveled dark steel panels, reinforced steel corner bumpers, hazard yellow-copper trim and recessed carry handles, AAA PBR prop, no text.`
- **23 · `prop_ferrum_sulfur_tank`:**  
  `3D sci-fi industrial prop (front, side, 3/4 view), neutral dark background: pressurized cylindrical sulfur and thermal fuel tank mounted on a heavy steel skid frame, pressure valves, glowing amber fluid level tube, weathered copper and dark iron metal, AAA PBR asset, no text.`
- **24 · `prop_ferrum_slag_cliff`:**  
  `3D volcanic environment rock formation (front, 3/4 view), neutral dark background: towering jagged black basalt and cooled metallic slag cliff formation with glowing thin molten-orange magma veins deep in the crevices, sharp hexagonal volcanic strata, AAA PBR environment rock, no text.`
- **25 · `boss_escudo_fornalha_kargos`:**  
  `3D RPG epic tower shield weapon turnaround (front, back with forearm grip straps, side profile), neutral dark background: Aegis of Kargos's Furnace, colossal volcanic forge tower shield made of blackened obsidian-iron and brushed bronze, glowing molten lava furnace grate core in the center radiating fire fissures, notched jagged metallic rim, AAA game weapon PBR asset, no text.`

---

## 4. Checklist Rápido de Produção (Ordem Recomendada)

1. **Lote 1 (P0 — Alto Impacto Imediato — 8 modelos):** `boss_ferrum_siege_walker`, `monster_ferrum_rail_trooper`, `monster_ferrum_smog_drone`, `npc_ferrum_dra_neda`, `npc_ferrum_operario`, `arch_ferrum_foundry_tower`, `arch_ferrum_refinery_citadel`, `arch_ferrum_refinery_blast_gate`.
2. **Lote 2 (P1 — Assinatura Visual das 4 Zonas — 10 modelos):** `arch_ferrum_civic_dome`, `arch_ferrum_riveted_bridge_arch`, `arch_ferrum_acid_pipe_wall`, `arch_ferrum_worker_shelter`, `mach_ferrum_manometer_console`, `station_ferrum_medical_pod`, `beacon_ferrum_orbital_extraction`, `checkpoint_ferrum_monolith`, `mach_ferrum_gantry_crane`, `mach_ferrum_slag_crucible`.
3. **Lote 3 (P2 — Polimento Final — 7 modelos):** `mach_ferrum_welding_arm`, `chest_ferrum_supply`, `super_chest_ferrum_vault`, `prop_ferrum_ballistic_crate`, `prop_ferrum_sulfur_tank`, `prop_ferrum_slag_cliff`, `boss_escudo_fornalha_kargos`.
