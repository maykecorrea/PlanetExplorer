# Áurea-Nexo — Guia Oficial de Encaixe 3D (Plug-and-Play)

Toda a lógica do mundo, locomoção, câmera 360°, **Vista Cósmica Orbital (4º print)**, viagem rápida pelo Astrolábio, Bolsa Prismática, Docas Imperiais, Câmara dos Contratos, Liceu Astral e Diplomacia do Conclave **já estão prontos para receber seus modelos 3D**.

Você **não precisa alterar uma linha de código** para colocar seus modelos 3D no jogo: basta exportar em **`.fbx`** ou **`.glb`** com os nomes exatos abaixo e salvar na pasta indicada. O [`AureaNexoAssetSlotLoader`](file:///home/antigravity/maykecorrea/PlanetExplorer/Game/Assets/Scripts/Presentation/AureaNexo/AureaNexoAssetSlotLoader.cs) detecta o arquivo automaticamente, substitui o proxy arquitetônico pelo seu modelo real, assenta o pivô no chão (`minY = 0`) e mantém todas as interações `[F]`, colisões e rotações funcionando!

---

## Regras Universais de Exportação (Blender → Unity)

- **Pivô:** Origem `(0, 0, 0)` centralizada na **base inferior (`Z = 0`)**.
- **Orientação:** Frente voltada para **`+Y` no Blender** (escala real em metros, `Ctrl + A → All Transforms`).
- **Formatos aceitos:** `.fbx` ou `.glb` (Unity carrega automaticamente por `Resources.Load<GameObject>` sem a extensão).
- **Texturas Mestras (opcional substituir):** salve/sobrescreva em `Game/Assets/Resources/Textures/AureaNexo/`:
  1. `tex_floor_obsidian_gold_inlay.png` *(+ `_normal.png`)*
  2. `tex_wall_dark_imperial_stone.png` *(+ `_normal.png`)*
  3. `tex_trim_antique_gold_filigree.png` *(+ `_normal.png`)*
  4. `tex_energy_crystal_cyan_veins.png` *(+ `_normal.png`, `_emissive.png`)*
  5. `tex_dome_cosmic_stained_glass.png` *(+ `_normal.png`, `_emissive.png`)*
  6. `tex_floor_dock_heavy_metal.png` *(+ `_normal.png`)* — **já instalada a partir do seu `texturas.zip`!**

---

## 1. Vista Cósmica / Orbital (Espaço 3D — 4º Print)

Pasta: **`Game/Assets/Resources/Models/AureaNexo/Macro/`**
*(Base orbital já gerada em `Models/AureaNexo/aurea_nexo_orbital_macro.fbx` e exibida em voo espacial 6-DOF!)*

| Nome Exato do Arquivo (`.fbx` ou `.glb`) | Papel na Vista Cósmica | Bounding Box `(X × Y × Z)` | Instâncias |
| :--- | :--- | :--- | :---: |
| `building_macro_central_citadel_conclave_gothic_gold_obsidian_giant_cyan_crystal_spire` | Cidadela Suprema do Conclave (Norte) | `90m × 90m × 140m` | 1 |
| `building_macro_astral_lyceum_rotunda_obsidian_gold_cosmic_purple_stained_glass_dome` | Rotunda & Cúpula do Liceu Astral (Oeste) | `84m × 84m × 62m` | 1 |
| `building_macro_imperial_trade_hall_gothic_arch_hangar_obsidian_gold_glass_roof` | Pavilhão Imperial (Leste, Sul e 4 Diagonais) | `64m × 40m × 38m` | 6 |
| `prop_macro_obelisk_pylon_obsidian_gold_frame_floating_glowing_cyan_crystal_spire` | Obeliscos Estabilizadores de Cristal (Anel Perimetral) | `16m × 16m × 56m` | 8 |
| `vehicle_macro_imperial_merchant_frigate_spaceship_lowpoly_dark_metal_gold_trim_cyan_thrusters` | Fragatas Mercantes nos Anéis Gravitacionais | `24m × 52m × 14m` | 12 |

---

## 2. Prédios em Escala Humana (`Scene_AureaNexo.unity`)

Pasta: **`Game/Assets/Resources/Models/AureaNexo/Buildings/`**

| Nome Exato do Arquivo (`.fbx` ou `.glb`) | Papel na Cidade | Bounding Box `(X × Z × Altura Y)` | Instâncias |
| :--- | :--- | :--- | :---: |
| `building_conclave_citadel_north` | Cidadela do Conclave (Setor Norte, topo +6m) — Interativo `[F]` Diplomacia | `34m × 34m × 58m` | 1 |
| `building_astral_lyceum_rotunda_dome` | Rotunda & Cúpula de Vitral Cósmico (Oeste, aberta por dentro!) | `56m × 56m × 34m` | 1 |
| `building_prismatic_exchange_pavilion` | Pavilhão da Bolsa Prismática (Docas Leste — Print 2) | `22m × 16m × 18m` | 1 |
| `building_chamber_of_contracts_hall` | Câmara dos Contratos & Diplomacia (Setor Sul) — Interativo `[F]` | `32m × 24m × 26m` | 1 |
| `building_plaza_gothic_gateway_arch` | Arco Gótico Monumental (entradas N/E/S/W da Praça, vão livre 12m) | `18m × 4.5m × 16m` | 4 |
| `building_imperial_market_stall` | Barraca de Comércio Imperial (Praça Central e Docas) | `5.5m × 4.0m × 3.8m` | 6 |

---

## 3. Naves & Docas (`Scene_AureaNexo.unity`)

Pasta: **`Game/Assets/Resources/Models/AureaNexo/Ships/`**

| Nome Exato do Arquivo (`.fbx` ou `.glb`) | Papel nas Docas Imperiais | Bounding Box `(X × Z × Altura Y)` | Instâncias |
| :--- | :--- | :--- | :---: |
| `ship_imperial_merchant_frigate` | Fragata Mercante (Píer Central `[F] Decolar` e Píer Norte `[F] Equipar Nave`) | `16m × 34m × 10m` | 2 |
| `ship_imperial_cargo_freighter` | Nave de Transporte (Píer Sul `[F] Retornar à Nave-Mãe`) | `14m × 30m × 9m` | 1 |
| `tech_dock_orbital_cargo_crane` | Guindaste Orbital de Contêineres nas Docas (Print 2) | `10m × 16m × 18m` | 1 |

---

## 4. Tecnologias & Monumentos (`Scene_AureaNexo.unity`)

Pasta: **`Game/Assets/Resources/Models/AureaNexo/Tech/`**

| Nome Exato do Arquivo (`.fbx` ou `.glb`) | Papel na Cidade | Bounding Box `(X × Z × Altura Y)` | Instâncias |
| :--- | :--- | :--- | :---: |
| `tech_sovereign_astrolabe_monument` | Astrolábio do Soberano (Praça Central, gira automático — `[F]` Viagem Rápida) | `12m × 12m × 14m` | 1 |
| `tech_lyceum_celestial_armillary_sphere` | Esfera Celeste Holográfica do Liceu (Oeste, gira/flutua — `[F]` Arquivo Vivo) | `10m × 10m × 12m` | 1 |
| `tech_astral_brass_telescope` | Telescópio Astral da Varanda Oeste (`[F]` Vista Cósmica Orbital) | `2.4m × 4.2m × 3.4m` | 2 |
| `tech_prismatic_exchange_holo_pillar` | Coluna Holográfica de Cotações da Bolsa Prismática (`[F]` Cotações SOB) | `3.2m × 3.2m × 5.8m` | 3 |
| `tech_crystal_energy_cargo_container` | Contêiner Blindado de Cristal Energético (Docas Imperiais — Print 2) | `4.2m × 2.6m × 2.8m` | 4 |
| `tech_lyceum_holographic_study_desk` | Bancada de Estudo com Globo Holográfico (Liceu Astral — Print 1) | `5.0m × 2.2m × 1.5m` | 2 |
| `tech_astral_fast_travel_beacon` | Farol Astral de Viagem Rápida (1 em cada Distrito, gira automático) | `2.4m × 2.4m × 4.2m` | 4 |

---

## 5. NPCs 3D (`Scene_AureaNexo.unity`)

Pasta: **`Game/Assets/Resources/Models/AureaNexo/NPCs/`** *(Altura humana padrão ~1.80m–1.92m)*

| Nome Exato do Arquivo (`.fbx` ou `.glb`) | Personagem / Função `[F]` | Instâncias |
| :--- | :--- | :---: |
| `npc_chancellor_conclave_aurelius` | Chanceler Aurelius (Setor Norte — Diplomacia das 5 Facções) | 1 |
| `npc_master_broker_valen` | Mestre-Corretor Valen (Docas Leste — Bolsa Prismática) | 1 |
| `npc_dock_admiral_kora` | Almirante Kora (Docas Leste — Decolar ao Espaço 3D) | 1 |
| `npc_chief_archivist_selene` | Arquivista-Chefe Selene (Liceu Oeste — Arquivo Vivo) | 1 |
| `npc_magistrate_lyra_contracts` | Magistrada Lyra (Câmara Sul — Contratos Imperiais) | 1 |
| `npc_imperial_merchant_citizen` | Mercadores da Praça Central | 2 |
| `npc_imperial_sentinel_guard` | Guardas Imperiais do Átrio do Soberano | 2 |
| `npc_astral_lyceum_scholar` | Eruditos & Astrônomos do Liceu Astral | 2 |

---

## 6. Props & Obeliscos (`Scene_AureaNexo.unity`)

Pasta: **`Game/Assets/Resources/Models/AureaNexo/Props/`**

| Nome Exato do Arquivo (`.fbx` ou `.glb`) | Papel na Cidade | Bounding Box `(X × Z × Altura Y)` | Instâncias |
| :--- | :--- | :--- | :---: |
| `prop_floating_cyan_crystal_obelisk` | Obelisco Estabilizador de Cristal Flutuante (Anel Perimetral, flutua/gira) | `9m × 9m × 36m` | 8 |
| `prop_imperial_gold_street_lamp` | Poste Imperial Dourado (Praça Central — Print 3) | `1.1m × 1.1m × 4.8m` | 8 |

---

### Como Conferir no Unity Editor
No menu superior do Unity:
- **`Planet Discover → Áurea-Nexo → Build Scene_AureaNexo`** — reconstrói/atualiza `Scene_AureaNexo.unity`.
- **`Planet Discover → Áurea-Nexo → Audit Drop-In 3D Assets`** — lista no Console quantos slots já receberam seus 3D reais e quais ainda estão usando proxy!
