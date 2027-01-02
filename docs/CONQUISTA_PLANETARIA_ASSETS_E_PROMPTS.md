# Conquista Planetária — Guia Completo de Assets 3D/2D & Prompts de Produção

> **Modo Oficial:** **Conquista Planetária** (StarCraft + LoL + Warcraft) -> Vitória libera automaticamente o **Modo Base** do planeta!
> **Arquivos de Catálogo Plug-and-Play:** [`SquadConquestCatalog.cs`](../Game/Assets/Scripts/Core/SquadBattle/SquadConquestCatalog.cs) · [`SquadMapCatalog.cs`](../Game/Assets/Scripts/Core/SquadBattle/SquadMapCatalog.cs) · [`SquadPlanetTheaterCatalog.cs`](../Game/Assets/Scripts/Core/SquadBattle/SquadPlanetTheaterCatalog.cs) · [`SquadExpandedRosterCatalog.cs`](../Game/Assets/Scripts/Core/SquadBattle/SquadExpandedRosterCatalog.cs) · [`SquadVisualKit.cs`](../Game/Assets/Scripts/Presentation/SquadBattle/SquadVisualKit.cs) · [`SquadBattleController.cs`](../Game/Assets/Scripts/Presentation/SquadBattle/SquadBattleController.cs) · [`BaseBuildingCatalog.cs`](../Game/Assets/Scripts/Core/Base/BaseBuildingCatalog.cs) · [`ArchonBaseRuntimeController.cs`](../Game/Assets/Scripts/Presentation/ArchonBase/ArchonBaseRuntimeController.cs) · [`SecretPlanetSceneCatalog.cs`](../Game/Assets/Scripts/Core/Cosmos/SecretPlanetSceneCatalog.cs) · [`MotherShipQuantumAndCommsModal.cs`](../Game/Assets/Scripts/Presentation/UI/MotherShipQuantumAndCommsModal.cs)

---

## Resumo Atualizado — Estado Real Waves 0–4

| Frente | Estado Real (Waves 0–4) | Detalhes / Caminhos Verificados |
|---|---|---|
| **Wave 0 (Segurança & Servidor)** | Concluído | Paridade `Server/planet_conquest.mjs` (`10` extras não-secretos + `6` planetas secretos; `cosmos_planet_18` promovido para `isSecret: true`, `supportsRts: true`, `requiredMinLevel: 48`). |
| **Wave 1 (Core RTS, Catálogos & Localização)** | Concluído | `26` teatros planetários, `6` layouts (`FendaDeAurora`, `ArquipelagoAbissal`, `CaldeiraVulcanica`, `LabirintoPrismas`, `CanyonDunas`, `CidadelaEclipse`), catálogo expandido e localização em `7` idiomas (`EN, BR, PT, CH, FR, AL, AR`). |
| **Wave 2 (Apresentação RTS, HUD & Landmarks)** | Concluído | `Phase11_SharedArenas/{cq_cosmic_dragon_altar, cq_lane_checkpoint_arch, cq_triple_resource_node}.fbx` plugados em `SquadBattleController.SpawnSharedArenaLandmarks`; troca automática de tier `_t3`/`_t5` em `SquadVisualKit.TryResolveBuildingTierModelPath`; leitura PBR `Ground_<Layout>.png` + `_normal.png`. |
| **Wave 3 (Modais, Hubs, ArchonBase & Secretos)** | Concluído | `Scene_ArchonBase`, `Scene_PlanetaryConquest`, **6 cenas secretas dedicadas** (incluindo `Scene_Secret_TalassaGelada.unity` / `cosmos_planet_18`) e aba **Comunicações (`COMMS`)** em `MotherShipQuantumAndCommsModal.cs`. |
| **Wave 4 (Assets, Metas, Texturas PBR & Guards)** | Concluído | **153 PNGs base** em `Textures/UI/PlanetaryConquest/` (**todos os 42 `.png.meta` `textureType: 0` convertidos para Sprite `textureType: 8` — 157/157 em `textureType: 8`**) + **4 novas miniaturas dedicadas de defesa ANU** (`157 PNGs` no total), **12 novas texturas PBR seamless de terreno** (`Textures/SquadBattle/Ground_*` + `_normal.png`), limpeza de fallbacks binários PT/EN para 7 idiomas e guards (`NoBrokenUnicodeIconsInUiTests.cs` e `ProceduralScenesVisualGuardTests.cs`). |

---

## Como usar os prompts deste guia (Pipeline 2D -> 3D)

1. **Estruturas da Base Arconde (Seção 2):** gere **1 imagem isométrica 3/4 isolada em fundo neutro escuro** com o prompt abaixo e importe no seu gerador 3D (Meshy, Tripo3D, Rodin, Hunyuan3D ou Blender). Salve o `.fbx` no caminho exato indicado (`Game/Assets/Resources/Models/ArchonBase/<arquivo>.fbx`) — **o jogo já detecta e troca o visual automaticamente sem alterar 1 linha de código!** Para evoluções Nv.3–4 e Nv.5, basta salvar `<nome_base>_t3.fbx` e `<nome_base>_t5.fbx` ao lado do modelo base.
2. **Generais Arconde & Monstros (Seções 3 e 5):**
   - **Prompt 2D (Retrato/Card):** gera a arte principal 2D de alta definição (1:1).
   - **Prompt Turnaround 3D (Frente / Lateral / Traseira):** gera a folha ortográfica 3-vistas em **A-pose neutra sobre fundo cinza liso** (`front view, side view, back view`), ideal para geração Multi-View 3D (Tripo/Meshy/Rodin) com anatomia e silhueta limpas para rigging automático!

---

## Seção 1 — Base ANU (42 Assets 3D Dedicados em `Models/SquadBattle/` + Fallbacks Reais)

A Base ANU (quadrante Sudoeste) hoje conta com **42 FBXs dedicados já presentes no repositório**: **12 estruturas base + 16 evoluções `_t3`/`_t5`** em `Game/Assets/Resources/Models/SquadBattle/Base/` (8 pares: `anu_astral_lyceum`, `anu_barracks`, `anu_citadel`, `anu_forge`, `anu_mine_refinery`, `anu_monster_sanctuary`, `anu_ship_hangar`, `anu_supply_pylon`), **9 props modulares** em `Base/Props/` (`anu_barricade`, `anu_bridge`, `anu_crystal_brazier`, `anu_floor_tile`, `anu_gatehouse`, `anu_guardian_statue`, `anu_wall_corner_tower`, `anu_wall_straight`, `anu_war_banner`) e **5 unidades** em `Units/` (`exp_coletor`, `exp_coletor_drone`, `exp_coletor_golem`, `anu_det_probe`, `anu_inf_stealth`), mantendo fallbacks reais de `Models/Stage01Props/` (Terra Nova) e `Models/AureaNexo/` (Cidade Principal).

| Módulo na Conquista Planetária | ID no Código | Modelo 3D Dedicado (`Models/SquadBattle/`) | Fallback 3D Real (`AureaNexo` / `Stage01Props`) | Níveis / Miniatura |
|---|---|---|---|---|
| **Cidadela Soberana ANU** | `exp_bastiao` | `Models/SquadBattle/Base/anu_citadel.fbx` | `Models/AureaNexo/Macro/building_macro_central_citadel_conclave_gothic_gold_obsidian_giant_cyan_crystal_spire.fbx` | Nv.1->5 · `icon_mod_anu_citadel` |
| **Quartel das 22 Classes ANU** | `exp_quartel` | `Models/SquadBattle/Base/anu_barracks.fbx` | `Models/AureaNexo/Buildings/building_conclave_citadel_north.fbx` | Nv.1->5 · `icon_mod_barracks_classes` |
| **Santuário dos Monstros ANU** | `exp_covil_monstros` | `Models/SquadBattle/Base/anu_monster_sanctuary.fbx` | `Models/Stage01Props/base_cosmic_bonsai.fbx` | Nv.1->5 · `icon_mod_monster_den` |
| **Hangar Estelar ANU** | `exp_hangar_naves` | `Models/SquadBattle/Base/anu_ship_hangar.fbx` | `Models/Stage01Props/base_hangar_crown.fbx` | Nv.1->5 · `icon_mod_ship_hangar` |
| **Torre de Defesa / Torreta ANU** | `exp_torre` / `anu_defense_turret` | `Models/SquadBattle/Base/anu_defense_turret.fbx` (`anu_spire_tower.fbx` também presente) | `Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk.fbx` | Nv.1->5 · `icon_mod_anu_defense_turret` / `icon_mod_anu_spire_tower` |
| **Refinaria de Singularidade ANU** | `exp_mina_base` | `Models/SquadBattle/Base/anu_mine_refinery.fbx` | `Models/Stage01Props/base_singularity_mine.fbx` | Nv.1->5 · `icon_mod_harvester_mine` |
| **Forja Hidro-Éter ANU** | `exp_forja` | `Models/SquadBattle/Base/anu_forge.fbx` | `Models/AureaNexo/Buildings/building_hydro_aether_forge.fbx` | Pesquisas · `icon_mod_anu_forge` |
| **Liceu Astral / Santuário ANU** | `exp_santuario` | `Models/SquadBattle/Base/anu_astral_lyceum.fbx` (`anu_astral_shrine.fbx` também presente) | `Models/AureaNexo/Macro/building_macro_astral_lyceum_rotunda_obsidian_gold_cosmic_purple_stained_glass_dome.fbx` | Conjuradores · `icon_mod_anu_astral_lyceum` / `icon_mod_anu_astral_shrine` |
| **Obelisco de Éter ANU** | `exp_silo` | `Models/SquadBattle/Base/anu_supply_pylon.fbx` (`anu_relay_beacon.fbx` também presente) | `Models/AureaNexo/Macro/prop_macro_obelisk_pylon_obsidian_gold_frame_floating_glowing_cyan_crystal_spire.fbx` | +8 Suprimento · `icon_mod_anu_supply_pylon` / `icon_mod_anu_relay_beacon` |
| **Muralha / Portão / Ponte ANU** | `anu_wall_straight`, `anu_gatehouse`, `anu_bridge` | `Models/SquadBattle/Base/Props/anu_{wall_straight,gatehouse,bridge}.fbx` | — | Wave 4: `icon_mod_anu_{wall_straight,gatehouse,bridge}` |
| **Coletor Aranha (Warcraft)** | `exp_coletor` | `Models/SquadBattle/Units/exp_coletor.fbx` | `Models/Props/collector_concept_01_spider_rover.fbx` | Nv.1 |
| **Drone Coletor Orbital** | `exp_coletor_drone` | `Models/SquadBattle/Units/exp_coletor_drone.fbx` | `Models/Props/collector_concept_02_hover_drone.fbx` | Nv.2 (Voador) |
| **Golem Coletor de Koor** | `exp_coletor_golem` | `Models/SquadBattle/Units/exp_coletor_golem.fbx` | `Models/Props/collector_concept_03_indigenous_golem.fbx` | Nv.3 (+50% carga) |

**Wave 4 — 4 novas miniaturas dedicadas de defesa ANU (`BaseBuildingCatalog.cs` -> 14/14 módulos com ícone único):**
- `anu_defense_turret` -> `Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_defense_turret.png`
- `anu_wall_straight` -> `Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_wall_straight.png`
- `anu_gatehouse` -> `Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_gatehouse.png`
- `anu_bridge` -> `Textures/UI/PlanetaryConquest/Modules/icon_mod_anu_bridge.png`

**Tropas da Base ANU (100% usando modelos 3D & skills reais do jogo; apenas 2 unidades táticas ainda usam fallback — ver Seção 2.C):**
- **Ramo 1 — Terrenas:** Todas as **22 Classes Arcanas** (`Models/Characters/Classes/Class_00..21`) + **13 Heróis Únicos** (`Kael`, `Aelira`, 10 Lendários `Legendary_01..09`, `Arconte do Éter`).
- **Ramo 2 — Monstros ANU (9 espécies):** Guaxinim-Sucateiro, Vespa-Drone, Anfíbio-Meca, Flamingo-Prisma, Guardião Micélio Alfa, Planta Carnívora de Vyr, Serpe-Cristal de Vyr, Hidra Mecânica de ANU, Titã Fraturado de ANU.
- **Ramo 3 — Naves Estelares ANU (9 naves aéreas):** Falcon, Vyper Mk-I, Águia Solar ANU, Astrolábio Aegis, Titan Aegis, Lança-Trilho Hélios, Tempestade de Órion, Ziggurat de Núcleo, Arca Planetária ANU.

---

## Seção 2 — Base Arconde: 50 Assets 3D Presentes + Prompts de Produção & Evoluções

> **Status Atual (Waves 0–4):** `Game/Assets/Resources/Models/ArchonBase/` já contém **50 FBXs reais**: **12 estruturas principais** na raiz (`archon_cathedral_citadel`, `archon_legion_crypt`, `archon_monster_abyss_pit`, `archon_starship_dock`, `archon_generals_altar`, `archon_crimson_spire_tower`, `archon_war_obelisk`, `archon_void_pylon`, `archon_dark_extractor`, `archon_citadel_portal`, `archon_dock_beacon`, `archon_war_table`), **6 generais** em `Generals/`, **14 props** em `Props/` (`archon_barricade`, `archon_bridge`, `archon_crimson_brazier`, `archon_crimson_crystal_node`, `archon_dark_citadel_spire`, `archon_defense_turret`, `archon_floor_tile`, `archon_guardian_statue`, `archon_wall_straight`, `archon_wall_tower`, `archon_war_banner`, `prop_creep_camp_ring`, `prop_ruined_monolith`, `resource_organic_spore_node`) e **18 unidades** em `Units/` (6 `arc_inf_*`, 4 `archon_{aa_orbital_flak,air_siphon_frigate,cosmic_harpoon_corvette,cosmic_wraith_fighter}`, `archon_harvester_golem`, `archon_sw_volatile_spore` e 6 `void_*` incluindo `void_drone.fbx`). Os prompts originais abaixo são preservados para regeração e produção das variantes pendentes (ver **Seção 2.C**).
> **Linguagem visual unificada do Império Arconde:** Arquitetura **Gótica Cósmica Abissal** feita de obsidiana vulcânica facetada, metal negro escovado, costelas pontiagudas, vitrais corrompidos e veios incandescentes de **plasma carmesim e violeta-abismo** (contraste direto com o ouro-branco-ciano da Base ANU).
> **Pasta de destino no Unity:** `Game/Assets/Resources/Models/ArchonBase/<arquivo>.fbx`

### A. 9 Estruturas Principais (já linkadas direto no `SquadConquestCatalog.cs`)

| # | Asset / Estrutura | Arquivo `.fbx` Plug-and-Play | Prompt de Imagem (1 imagem pronta para gerar o 3D) |
|---|---|---|---|
| 1 | **Cidadela Catedral Arconde** (Núcleo HQ) | `archon_cathedral_citadel.fbx` | `3D game asset render, isometric 3/4 view, colossal gothic cosmic Archon Cathedral Citadel fortress, jagged black obsidian spires, dark gunmetal rib arches, floating crimson and violet singularity core inside central cage, glowing red energy conduits, symmetrical RTS headquarters building, clean silhouette, neutral dark studio background, PBR metallic obsidian texture, AAA sci-fi fantasy strategy game art, no text, no ground clutter` |
| 2 | **Cripta de Legiões Arconde** (Quartel Terreno) | `archon_legion_crypt.fbx` | `3D game asset render, isometric 3/4 view, Archon Legion Crypt barracks structure, brutalist gothic obsidian fortress gate with spiked buttresses, glowing crimson portal doorway emitting dark violet mist, sharp metallic iron ribs, RTS military production building, centered isolated object, neutral dark studio background, AAA sci-fi dark fantasy game asset, no text` |
| 3 | **Fossa Abissal de Monstros** (Base dos Monstros) | `archon_monster_abyss_pit.fbx` | `3D game asset render, isometric 3/4 view, Archon Abyssal Monster Pit incubation crater, circular jagged obsidian carapace ribs curving over a glowing violet-crimson bio-magma fissure, organic dark chitin spikes fused with gothic dark-metal clamps, RTS monster spawner building, isolated object, neutral dark studio background, AAA game art, no text` |
| 4 | **Doca Orbital Arconde** (Hangar de Naves) | `archon_starship_dock.fbx` | `3D game asset render, isometric 3/4 view, Archon Orbital Starship Dock launchpad, angular gothic black obsidian landing deck flanked by four curved crimson plasma pylons and holographic red launch rings, industrial dark-steel gantries, RTS starport building, isolated object, neutral dark studio background, AAA sci-fi strategy game asset, no text` |
| 5 | **Altar dos Generais Arconde** (Base de Criação dos 6 Generais) | `archon_generals_altar.fbx` | `3D game asset render, isometric 3/4 view, Archon Generals Summoning Altar sanctuary, octagonal stepped obsidian dais with six tall spiked gothic arches surrounding a levitating fractured crimson-violet void prism, arcane red runes etched on stone, RTS hero altar building, isolated object, neutral dark studio background, AAA game art, no text` |
| 6 | **Torre Espinho Carmesim** (Torre Nv.1–5) | `archon_crimson_spire_tower.fbx` | `3D game asset render, isometric 3/4 view, Archon Crimson Spire Defense Tower, tall razor-sharp gothic black obsidian obelisk split at the crown holding a floating burning crimson plasma crystal, armored metal base with spiked fins, RTS defense turret, isolated object, neutral dark studio background, AAA sci-fi dark fantasy game asset, no text` |
| 7 | **Obelisco de Guerra Arconde** (Santuário / Pesquisas) | `archon_war_obelisk.fbx` | `3D game asset render, isometric 3/4 view, Archon War Obelisk arcane research spire, levitating fractured black obsidian monolith encircled by three rotating dark-iron astrolabe rings glowing with violet-red plasma veins, stepped armored pedestal, RTS tech building, isolated object, neutral dark studio background, AAA game art, no text` |
| 8 | **Pilar de Sifão do Vazio** (Suprimento) | `archon_void_pylon.fbx` | `3D game asset render, isometric 3/4 view, Archon Void Siphon Pylon supply node, compact gothic dark-metal tripod frame encasing a vertically suspended pulsing magenta-crimson crystal core, energy arcs along metallic blades, RTS supply pylon, isolated object, neutral dark studio background, AAA sci-fi strategy game asset, no text` |
| 9 | **Extrator Sombrio Arconde** (Refinaria / Mina) | `archon_dark_extractor.fbx` | `3D game asset render, isometric 3/4 view, Archon Dark Matter Ore Extractor refinery, industrial gothic obsidian drill-rig with heavy clawed legs, glowing crimson plasma furnace core, dark iron ore chute and exhaust vents, RTS resource dropoff building, isolated object, neutral dark studio background, AAA game art, no text` |

### B. 15 Assets de Evolução de Torre, Fortificação, Cenário e Drone Arconde

| # | Asset de Cenário / Evolução | Arquivo `.fbx` Destino | Prompt de Imagem (1 imagem pronta para gerar o 3D) |
|---|---|---|---|
| 10 | **Torre Espinho Evoluída (Nv.3–4)** | `archon_crimson_spire_tower_t3.fbx` | `3D game asset render, isometric 3/4 view, upgraded Tier-3 Archon Defense Spire Tower, reinforced gothic obsidian fortress turret with dual rotating dark-iron ring cannons and blazing crimson-violet crystal prism at apex, heavy armored skirts, RTS upgraded tower, isolated object, neutral dark studio background, AAA game art, no text` |
| 11 | **Torre Catedral Ômega (Nv.5)** | `archon_crimson_spire_tower_t5.fbx` | `3D game asset render, isometric 3/4 view, ultimate Tier-5 Archon Cathedral Omega Tower, massive gothic obsidian citadel spire with floating crown of six crimson void shards, intense blazing red-purple singularity eye at peak, heavy gothic flying buttresses, RTS max-level fortress tower, isolated object, neutral dark studio background, AAA game art, no text` |
| 12 | **Muralha Reta Arconde** | `archon_wall_straight.fbx` | `3D game asset render, isometric 3/4 view, modular gothic sci-fi Archon fortress straight wall segment, heavy black obsidian masonry with sharp vertical metallic ribs, glowing narrow crimson energy slit along parapet, defensive spikes on top, isolated modular tile, neutral dark studio background, AAA game art, no text` |
| 13 | **Muralha de Canto / Bastião** | `archon_wall_corner_bastion.fbx` | `3D game asset render, isometric 3/4 view, modular gothic sci-fi Archon corner wall bastion, thick octagonal black obsidian tower-pillar connecting two wall joints, glowing crimson vertical energy seam and spiked iron crown, isolated modular tile, neutral dark studio background, AAA game art, no text` |
| 14 | **Portão Fortificado Arconde** | `archon_fortress_gate.fbx` | `3D game asset render, isometric 3/4 view, massive Archon Fortress Gatehouse arch, twin spiked obsidian towers joined by a gothic pointed bridge arch with translucent red laser forcefield bars, armored iron spikes, RTS base entrance gate, isolated object, neutral dark studio background, AAA game art, no text` |
| 15 | **Ponte Abissal Arconde** | `archon_abyssal_bridge.fbx` | `3D game asset render, isometric 3/4 view, modular Archon Abyssal Bridge segment, dark obsidian roadway flanked by gothic spiked iron railings and glowing crimson energy guide strips, underside dark-metal arch ribs, isolated modular bridge prop, neutral dark studio background, AAA game art, no text` |
| 16 | **Estátua Monumental de Malakor** | `archon_statue_malakor.fbx` | `3D game asset render, isometric 3/4 view, towering dark obsidian monument statue of Archon Emperor Malakor in jagged hooded gothic armor holding a fractured cosmic halberd, cracked pedestal with glowing crimson-violet seams, base centerpiece prop, isolated object, neutral dark studio background, AAA game art, no text` |
| 17 | **Forja do Vazio Arconde** (Sub-módulo) | `archon_void_forge.fbx` | `3D game asset render, isometric 3/4 view, Archon Void Forge weaponsmith building, gothic obsidian anvil hall with open fiery crimson-violet plasma crucible in center, crooked dark-iron chimney spires and glowing molten channels, isolated RTS structure, neutral dark studio background, AAA game art, no text` |
| 18 | **Estandarte / Banner da Legião Arconde** | `archon_war_banner.fbx` | `3D game asset render, isometric 3/4 view, tall gothic dark-iron Archon War Banner flagpole, jagged spearhead top with small glowing red crystal, tattered deep-crimson and black fabric banner bearing an angular silver-gold fractured eclipse sigil, isolated base prop, neutral dark studio background, AAA game art, no text` |
| 19 | **Braseiro / Tocha de Plasma Carmesim** | `archon_plasma_brazier.fbx` | `3D game asset render, isometric 3/4 view, gothic black obsidian and dark-iron Archon Plasma Brazier street torch, tall spiked pedestal bowl holding hovering crimson-violet energy flames, isolated environment lighting prop, neutral dark studio background, AAA game art, no text` |
| 20 | **Barricada Espinhosa de Rota** | `archon_lane_barricade.fbx` | `3D game asset render, isometric 3/4 view, low modular Archon tactical lane barricade, angled black steel armor plates with razor obsidian spikes and a glowing red energy trip-bar, isolated combat prop, neutral dark studio background, AAA game art, no text` |
| 21 | **Veio de Cristal Corrompido** (Recurso) | `archon_corrupted_crystal_vein.fbx` | `3D game asset render, isometric 3/4 view, large cluster of jagged glowing magenta-crimson void crystals erupting from fractured black volcanic rock, glowing purple veins at the base, RTS harvestable resource node, isolated object, neutral dark studio background, AAA game art, no text` |
| 22 | **Mina de Metal Escuro** (Recurso) | `archon_dark_metal_deposit.fbx` | `3D game asset render, isometric 3/4 view, exposed heavy dark-titanium and basalt ore vein with glowing orange-crimson slag seams and jagged metallic crystal outcrops, RTS metal resource deposit, isolated object, neutral dark studio background, AAA game art, no text` |
| 23 | **Placa de Pavimento / Piso Arconde** | `archon_ground_slab_tile.fbx` | `3D game asset render, isometric 3/4 view, square modular gothic Archon base floor slab, chamfered dark obsidian stone tiles framed in black steel with subtle glowing crimson geometric circuit lines at edges, isolated flat floor tile, neutral dark studio background, AAA game art, no text` |
| 24 | **Drone Coletor Arconde** (Operário dedicado — **PRESENTE em `Units/void_drone.fbx`**) | `archon_harvester_drone.fbx` *(nome real no repo: `Units/void_drone.fbx`)* | `3D game asset render, isometric 3/4 view, hovering Archon Harvester Drone worker unit, sleek gothic black-obsidian insectoid chassis with three curved crimson laser mining claws underneath and a glowing violet-red thruster ring, compact RTS worker unit, isolated object, neutral dark studio background, AAA game art, no text` |

### C. Auditoria Exata de FBXs Primários (24/24 Concluídos) + Variantes de Evolução (`_t3` / `_t5`)

Verificação direta em `Game/Assets/Resources/Models/` contra todos os `ModelPath` registrados em [`ArchonBaseRuntimeController.cs`](../Game/Assets/Scripts/Presentation/ArchonBase/ArchonBaseRuntimeController.cs), [`SquadConquestCatalog.cs`](../Game/Assets/Scripts/Core/SquadBattle/SquadConquestCatalog.cs) e [`SquadExpandedRosterCatalog.cs`](../Game/Assets/Scripts/Core/SquadBattle/SquadExpandedRosterCatalog.cs). **24/24 FBXs primários já estão presentes em disco com `.meta` e GUID único** (`archon_war_table.fbx` + texturas PBR em `Textures/SquadBattle/Models/archon_war_table_*.png` resolvidos desde o PR #101, commit `33fe05697`):

| Grupo | Qtd. | Caminho Primário (`.fbx`) | Status / Fallback 3D Histórico | Origem no Código |
|---|---|---|---|---|
| **Mesa de Guerra da Base Arconde** | 1 | [x] `Models/ArchonBase/archon_war_table.fbx` | **Concluído** *(PR #101 `33fe05697`; PBR em `Textures/SquadBattle/Models/archon_war_table_{albedo,emissive,metallic_smoothness,normal}.png`)* | `ArchonBaseRuntimeController.cs:178` |
| **Generais Arconde** | 6 | [x] `Models/ArchonBase/Generals/gen_archon_vorath.fbx` | **Concluído** *(fallback: `Models/Monsters/monster_abyssal_paladin.fbx`)* | `SquadConquestCatalog.cs:1018` |
| | | [x] `Models/ArchonBase/Generals/gen_archon_nyxara.fbx` | **Concluído** *(fallback: `Models/Characters/Classes/Class_17_TecelaNeon.fbx`)* | `SquadConquestCatalog.cs:1030` |
| | | [x] `Models/ArchonBase/Generals/gen_archon_kralox.fbx` | **Concluído** *(fallback: `Models/Monsters/monster_iron_general.fbx`)* | `SquadConquestCatalog.cs:1042` |
| | | [x] `Models/ArchonBase/Generals/gen_archon_zephyra.fbx` | **Concluído** *(fallback: `Models/Monsters/monster_rift_reaper.fbx`)* | `SquadConquestCatalog.cs:1054` |
| | | [x] `Models/ArchonBase/Generals/gen_archon_morthael.fbx` | **Concluído** *(fallback: `Models/Monsters/monster_shadow_inquisitor.fbx`)* | `SquadConquestCatalog.cs:1066` |
| | | [x] `Models/ArchonBase/Generals/gen_archon_malakor_avatar.fbx` | **Concluído** *(fallback: `Models/Monsters/monster_eclipse_hollow_knight.fbx`)* | `SquadConquestCatalog.cs:1078` |
| **Tropas & Naves Exclusivas Arconde** | 10 | [x] `Models/ArchonBase/Units/arc_inf_acolyte.fbx` (Flagelador Carmesim) | **Concluído** *(fallback: `Models/KharDun/khardun_scout_weak.fbx`)* | `SquadExpandedRosterCatalog.cs:206` |
| | | [x] `Models/ArchonBase/Units/arc_inf_marksman.fbx` (Atirador de Fenda) | **Concluído** *(fallback: `Models/Characters/Classes/Class_16_AtiradorFotons.fbx`)* | `SquadExpandedRosterCatalog.cs:229` |
| | | [x] `Models/ArchonBase/Units/arc_inf_stalker.fbx` (Ceifador do Eclipse) | **Concluído** *(fallback: `Models/Characters/Classes/Class_12_Saqueador.fbx`)* | `SquadExpandedRosterCatalog.cs:252` |
| | | [x] `Models/ArchonBase/Units/arc_inf_warlock.fbx` (Cantor Entrópico) | **Concluído** *(fallback: `Models/Characters/Classes/Class_17_TecelaNeon.fbx`)* | `SquadExpandedRosterCatalog.cs:275` |
| | | [x] `Models/ArchonBase/Units/arc_inf_bombardier.fbx` (Morteiro de Obsidiana) | **Concluído** *(fallback: `Models/Characters/Classes/Class_07_LancadorOrbital.fbx`)* | `SquadExpandedRosterCatalog.cs:297` |
| | | [x] `Models/ArchonBase/Units/arc_inf_templar.fbx` (Vanguarda Astral Arconde) | **Concluído** *(fallback: `Models/Characters/Classes/Class_09_Psionico.fbx`)* | `SquadExpandedRosterCatalog.cs:320` |
| | | [x] `Models/ArchonBase/Units/archon_aa_orbital_flak.fbx` (Bateria Flak Abissal) | **Concluído** *(fallback: `Models/ArchonBase/Props/archon_defense_turret.fbx`)* | `SquadExpandedRosterCatalog.cs:1440` |
| | | [x] `Models/ArchonBase/Units/archon_cosmic_wraith_fighter.fbx` (Espectro Orbital) | **Concluído** *(fallback: `Models/Ships/Enemies/enemy_void_interceptor.fbx`)* | `SquadExpandedRosterCatalog.cs:1492` |
| | | [x] `Models/ArchonBase/Units/archon_cosmic_harpoon_corvette.fbx` (Corveta Arpão) | **Concluído** *(fallback: `Models/Ships/Enemies/enemy_archon_cruiser.fbx`)* | `SquadExpandedRosterCatalog.cs:1543` |
| | | [x] `Models/ArchonBase/Units/archon_air_siphon_frigate.fbx` (Fragata Sifão) | **Concluído** *(fallback: `Models/Ships/Enemies/enemy_space_heavy.fbx`)* | `SquadExpandedRosterCatalog.cs:1595` |
| **Unidades Base Void** *(além de `void_drone.fbx`)* | 5 | [x] `Models/ArchonBase/Units/void_saqueador.fbx` | **Concluído** *(fallback: `Models/Characters/Classes/Class_12_Saqueador.fbx`)* | `SquadConquestCatalog.cs:1356` |
| | | [x] `Models/ArchonBase/Units/void_espectro.fbx` | **Concluído** *(fallback: `Models/Characters/Classes/Class_18_EspectroFase.fbx`)* | `SquadConquestCatalog.cs:1356` |
| | | [x] `Models/ArchonBase/Units/void_tecela.fbx` | **Concluído** *(fallback: `Models/Characters/Classes/Class_17_TecelaNeon.fbx`)* | `SquadConquestCatalog.cs:1356` |
| | | [x] `Models/ArchonBase/Units/void_arcanista.fbx` | **Concluído** *(fallback: `Models/Characters/Classes/Class_15_ArcanistaPlasma.fbx`)* | `SquadConquestCatalog.cs:1356` |
| | | [x] `Models/ArchonBase/Units/void_holografico.fbx` | **Concluído** *(fallback: `Models/Characters/Classes/Class_20_Holografico.fbx`)* | `SquadConquestCatalog.cs:1356` |
| **Unidades Táticas ANU** | 2 | [x] `Models/SquadBattle/Units/anu_det_probe.fbx` (Sonda Detectora ANU) | **Concluído** *(fallback: `Models/Props/collector_concept_02_hover_drone.fbx`)* | `SquadExpandedRosterCatalog.cs:509` |
| | | [x] `Models/SquadBattle/Units/anu_inf_stealth.fbx` (Espectro Infiltrador ANU) | **Concluído** *(fallback: `Models/Characters/Classes/Class_18_EspectroFase.fbx`)* | `SquadExpandedRosterCatalog.cs:573` |

> **Variantes Opcionais de Evolução por Tier (`_t3` / `_t5`):** o runtime já suporta troca automática via [`SquadVisualKit.TryResolveBuildingTierModelPath`](../Game/Assets/Scripts/Presentation/SquadBattle/SquadVisualKit.cs) (`level >= 5` busca `<baseModelPath>_t5.fbx` e depois `_t3.fbx`; `level >= 3` busca `<baseModelPath>_t3.fbx`; sem eles, mantém o modelo base). Hoje há **16 arquivos `_t3.fbx` / `_t5.fbx` de construção** presentes em `Models/SquadBattle/Base/` (8 pares ANU: `astral_lyceum`, `barracks`, `citadel`, `forge`, `mine_refinery`, `monster_sanctuary`, `ship_hangar`, `supply_pylon`) e **0** em `Models/ArchonBase/` (os prompts #10 e #11 da Seção 2.B servem como ponto de partida para `archon_crimson_spire_tower_t3.fbx` e `_t5.fbx`, extensível a qualquer cidadela, quartel, hangar, santuário ou torre).

---

## Seção 3 — Os 6 Generais Especiais do Império Arconde (Heróis da Força Contrária)

Os 6 Generais são invocados pelo **Altar dos Generais Arconde** durante a Conquista Planetária (planetas Tier 1–2 têm 1 General comandante; planetas Tier 3–5 recebem 2 Generais em rotas diferentes!) e **já têm seus retratos 2D AAA criados** em `Game/Assets/Resources/Textures/UI/PlanetaryConquest/Generals/<id>.png` (**todos os 6 convertidos de `textureType: 0` para Sprite `textureType: 8` na Wave 4**), **6/6 modelos 3D `.fbx` dedicados presentes** em `Game/Assets/Resources/Models/ArchonBase/Generals/<id>.fbx` e 4 habilidades reais ligadas no código (os fallbacks da **Seção 2.C** permanecem como segurança).

> **Pasta 3D Plug-and-Play:** `Game/Assets/Resources/Models/ArchonBase/Generals/<id>.fbx`

### 1. Lorde Vorath — *O Carrasco Carmesim* (`gen_archon_vorath`)
- **Planetas:** Terra Nova (T1) · Flanqueador em planos superiores · **Rota:** Mid · **Papel:** Tanque / Executor de Vanguarda
- **4 Skills Reais:** `Lâmina Sanguínea` · `Pacto de Obsidiana` · `Ruptura do Vazio` · **ULT:** `Colapso Gravitacional`
- **Retrato 2D já criado:** `Textures/UI/PlanetaryConquest/Generals/gen_archon_vorath.png` · **3D Alvo:** `Models/ArchonBase/Generals/gen_archon_vorath.fbx`
- **Prompt 2D (Card / Full-Art):**
  > `AAA dark sci-fi fantasy character key art portrait, Lord Vorath The Crimson Executioner, imposing Archon Empire warlord in jagged black obsidian gothic plate armor with spiked pauldrons, glowing crimson visor slit inside horned dark helm, wielding a massive crimson plasma greatsword, cape of dark void embers, dramatic red-violet cosmic backlighting, ultra detailed PBR metal textures, no text`
- **Prompt Turnaround 3D (Frente / Lateral / Traseira):**
  > `3D character turnaround model sheet, orthographic front view, side view, and back view, standing neutral A-pose, Lord Vorath Archon Executioner, heavy jagged black obsidian gothic sci-fi plate armor, horned dark helmet with glowing crimson eye slit, asymmetrical spiked shoulder armor, dark crimson metallic trim, heavy armored boots, clean symmetrical silhouette for 3D modeling and rigging, flat neutral gray background, even studio lighting, no weapon in hand, no text`

### 2. Arquiduquesa Nyxara — *Tecelã do Eclipse* (`gen_archon_nyxara`)
- **Planetas:** Vael-Mora / Oceania Prime (T1/T2), Santuário do Eclipse (T4) · **Rota:** Top · **Papel:** Maga / Controladora Umbral
- **4 Skills Reais:** `Explosão de Plasma Negro` · `Prisão de Estase` · `Onda de Matéria Escura` · **ULT:** `Eclipse Anulador`
- **Retrato 2D já criado:** `Textures/UI/PlanetaryConquest/Generals/gen_archon_nyxara.png` · **3D Alvo:** `Models/ArchonBase/Generals/gen_archon_nyxara.fbx`
- **Prompt 2D (Card / Full-Art):**
  > `AAA dark sci-fi fantasy character key art portrait, Archduchess Nyxara Weaver of the Eclipse, regal female Archon cosmic sorceress with floating obsidian-gold eclipse halo behind her head, sleek dark violet-black armored robe with glowing magenta void constellations, luminous lavender eyes, levitating dark singularity orbs around her hands, dramatic violet eclipse aura, ultra detailed, no text`
- **Prompt Turnaround 3D (Frente / Lateral / Traseira):**
  > `3D character turnaround model sheet, orthographic front view, side view, and back view, standing neutral A-pose, Archduchess Nyxara female Archon cosmic sorceress, form-fitting dark obsidian gothic cyber-robe with high angular collar, sleek metallic violet-gold filigree trim, floating crescent eclipse crown behind head, tall armored boots, clean readable silhouette for 3D sculpting and rigging, flat neutral gray background, even studio lighting, no floating loose particles, no text`

### 3. Marechal Kralox — *Titã das Fornalhas* (`gen_archon_kralox`)
- **Planetas:** Ferrum-IX (T2), Pyros IV (T3) · **Rota:** Bot · **Papel:** Cerco / Demolidor de Torres
- **4 Skills Reais:** `Martelada de Fundição` · `Blindagem de Aço Arconde` · `Terremoto da Fornalha` · **ULT:** `Cataclismo Termobárico`
- **Retrato 2D já criado:** `Textures/UI/PlanetaryConquest/Generals/gen_archon_kralox.png` · **3D Alvo:** `Models/ArchonBase/Generals/gen_archon_kralox.fbx`
- **Prompt 2D (Card / Full-Art):**
  > `AAA dark sci-fi fantasy character key art portrait, Marshal Kralox Titan of the Furnaces, colossal juggernaut Archon general in massive dark forged-iron and volcanic obsidian exo-armor, glowing molten orange-crimson reactor core in chest, exhaust vents on broad shoulders, heavy industrial gothic siege helmet with glowing red optical visor, holding colossal plasma forge-hammer, sparks and embers, ultra detailed, no text`
- **Prompt Turnaround 3D (Frente / Lateral / Traseira):**
  > `3D character turnaround model sheet, orthographic front view, side view, and back view, standing neutral A-pose, Marshal Kralox hulking juggernaut Archon siege general, massive dark forged steel and obsidian power armor, broad furnace shoulder stacks, glowing crimson molten core on chest plate, heavy hydraulic legs and gauntlets, gothic iron helmet, clean solid mechanical geometry for 3D modeling and rigging, flat neutral gray background, even studio lighting, no weapon, no text`

### 4. Inquisidora Zephyra — *Ceifadora de Fase* (`gen_archon_zephyra`)
- **Planetas:** Aetherion / Nó-Zero (T2/T3), Fenda dos Destroços (T4) · **Rota:** Top · **Papel:** Assassina / Caçadora de Heróis
- **4 Skills Reais:** `Lâmina Neurotóxica` · `Passo da Fenda` · `Tempestade de Lâminas` · **ULT:** `Colapso da Ampulheta`
- **Retrato 2D já criado:** `Textures/UI/PlanetaryConquest/Generals/gen_archon_zephyra.png` · **3D Alvo:** `Models/ArchonBase/Generals/gen_archon_zephyra.fbx`
- **Prompt 2D (Card / Full-Art):**
  > `AAA dark sci-fi fantasy character key art portrait, Inquisitor Zephyra Phase Reaper, lethal agile female Archon cyber-assassin wearing sleek matte black obsidian stealth armor with neon crimson-violet phase energy conduits, half-mask visor with piercing cyan-red eyes, twin curved dark energy phase-daggers, dramatic dark rift lightning behind her, ultra detailed, no text`
- **Prompt Turnaround 3D (Frente / Lateral / Traseira):**
  > `3D character turnaround model sheet, orthographic front view, side view, and back view, standing neutral A-pose, Inquisitor Zephyra agile female Archon stealth assassin, sleek matte black obsidian tactical armor with sharp angular shoulder fins, glowing crimson-violet circuit seams, metallic half-visor mask, sleek twin cloak tails, armored sprint boots, clean silhouette for 3D modeling and rigging, flat neutral gray background, even studio lighting, no weapons, no text`

### 5. Sumo-Sacerdote Morthael — *Profeta da Entropia* (`gen_archon_morthael`)
- **Planetas:** Kharak Duna (T3), Selva de Vyr (T4) · **Rota:** Mid · **Papel:** Suporte / Necro-Curandeiro
- **4 Skills Reais:** `Sifão de Fé Entrópico` · `Restauração Profana` · `Cântico da Legião` · **ULT:** `Sentença do Abismo`
- **Retrato 2D já criado:** `Textures/UI/PlanetaryConquest/Generals/gen_archon_morthael.png` · **3D Alvo:** `Models/ArchonBase/Generals/gen_archon_morthael.fbx`
- **Prompt 2D (Card / Full-Art):**
  > `AAA dark sci-fi fantasy character key art portrait, High Priest Morthael Prophet of Entropy, tall spectral Archon cathedral hierarch wearing ornate gothic black-and-bronze ceremonial armor vestments, tall miter crown shaped like fractured obsidian spire, golden-crimson skull-mask visor, holding a dark void reliquary staff glowing with necrotic emerald-violet fire, ominous cosmic cathedral mood, no text`
- **Prompt Turnaround 3D (Frente / Lateral / Traseira):**
  > `3D character turnaround model sheet, orthographic front view, side view, and back view, standing neutral A-pose, High Priest Morthael tall slender Archon gothic cathedral priest, ornate black obsidian and dark bronze armored mantle, tall spiked gothic crown-helmet with smooth metallic mask face, glowing violet-crimson runes on chest stole, layered ceremonial robe lower coat, clean geometry for 3D modeling and rigging, flat neutral gray background, even studio lighting, no staff, no text`

### 6. Avatar de Malakor — *Soberano do Éter Partido* (`gen_archon_malakor_avatar`)
- **Planetas:** Coração de ANU (T5) e Planetas Supremos · **Rota:** Mid · **Papel:** Comandante Supremo Arconde
- **4 Skills Reais:** `Corte do Éter Partido` · `Paradoxo Temporal` · `Chuva de Meteoros Sombrios` · **ULT:** `Singularidade: Buraco Negro`
- **Retrato 2D já criado:** `Textures/UI/PlanetaryConquest/Generals/gen_archon_malakor_avatar.png` · **3D Alvo:** `Models/ArchonBase/Generals/gen_archon_malakor_avatar.fbx`
- **Prompt 2D (Card / Full-Art):**
  > `AAA dark sci-fi fantasy final boss key art portrait, Avatar of Malakor Sovereign of the Shattered Aether, supreme cosmic Archon emperor in majestic jagged obsidian and antique gold gothic god-armor, shattered solar eclipse crown floating above horned mask, burning crimson-gold singularity star inside open chest ribcage, cosmic mantle of dark stars and void lightning, awe-inspiring epic scale, no text`
- **Prompt Turnaround 3D (Frente / Lateral / Traseira):**
  > `3D character turnaround model sheet, orthographic front view, side view, and back view, standing neutral A-pose, Avatar of Malakor supreme Archon cosmic god-emperor, majestic ornate black obsidian and dark gold gothic plate armor, angular winged shoulder spires, horned imperial helmet with glowing crimson-gold slit, luminous void-star core embedded in chest armor, long split imperial cape, armored greaves, clean high-detail silhouette for 3D modeling and rigging, flat neutral gray background, even studio lighting, no text`

---

## Seção 4 — Auditoria Completa de TODOS os Monstros e Bosses do Jogo (77 Entidades)

### 4.1 — Os 49 Monstros Oficiais do Bestiário (`MonsterBestiaryCodex.cs`)
- **49/49 JÁ possuem Arte 2D** em `Game/Assets/Resources/Textures/UI/Bestiary/<id>.jpg|.png`.
- **49/49 JÁ possuem Modelo 3D `.fbx`** em disco (**29 base + 5 em pastas de fase + 15 novos em `Models/Monsters/` = 20/20 concluídos**!).
- Os prompts originais de Turnaround 3D (Frente/Lateral/Traseira) seguem preservados na **Seção 5.1** para regeração.

| # | Species ID | Nome (PT-BR) | Planeta / Fase | Boss? | 2D? | Ref 3D? | 3D (.fbx)? | Caminho 3D Atual / Ação |
|---|---|---|---|---|---|---|---|---|
| 1 | `slime_sprout` | Slime Broto | Terra Nova | Não | Sim | Sim | **Sim** | [x] `Models/Monsters/slime_sprout.fbx` |
| 2 | `mecha_raccoon_scrapper` | Guaxinim-Sucateiro Mecânico | Terra Nova | Não | Sim | Não | Sim | `Models/Monsters/monster_mecha_raccoon.fbx` |
| 3 | `mecha_bee_sentinel` | Vespa-Drone Sentinela | Terra Nova | Não | Sim | Não | Sim | `Models/Monsters/monster_mecha_bee.fbx` |
| 4 | `shroom_warden_alpha` | Guardião Micélio Alfa | Terra Nova | Sim | Sim | Não | Sim | `Models/Monsters/monster_shroom_warden.fbx` |
| 5 | `khardun_scout_weak` | Batedor Fraco da Horda | Khar-Dûn (Cap.1) | Não | Sim | Sim | Sim | `Models/KharDun/khardun_scout_weak.fbx` |
| 6 | `khardun_scout_strong` | Batedor Pesado da Horda | Khar-Dûn (Cap.1) | Não | Sim | Sim | Sim | `Models/KharDun/khardun_scout_strong.fbx` |
| 7 | `cavern_stone_monster` | Monstro de Pedra da Caverna | Khar-Dûn (Cap.1) | Não | Sim | Sim | Sim | `Models/KharDun/cavern_stone_monster.fbx` |
| 8 | `monster_colosso_pedra_general` | Colosso de Pedra da Crosta | Khar-Dûn (Cap.1) | Mini-Boss | Sim | Não | Sim | `Models/KharDun/monster_colosso_pedra_general.fbx` |
| 9 | `khardun_scarab_general` | Escaravelho-Caranguejo General | Khar-Dûn (Cap.1) | Mini-Boss | Sim | Não | Sim | `Models/KharDun/monster_escaravelho_general.fbx` |
| 10 | `khardun_lava_crab` | Caranguejo de Lava | Khar-Dûn (Cap.1) | Não | Sim | Não | Sim | `Models/KharDun/monster_devorador_crosta.fbx` |
| 11 | `khardun_crust_devourer` | Colosso Caranguejo Cósmico | Khar-Dûn (Cap.1) | Sim | Sim | Sim | Sim | `Models/KharDun/boss_colosso_caranguejo_cosmico.fbx` |
| 12 | `tide_weaver` | Tecelão das Marés | Vael-Mora / Oceania | Não | Sim | Sim | **Sim** | [x] `Models/Monsters/tide_weaver.fbx` |
| 13 | `mecha_frog_marsh` | Anfíbio-Meca do Pântano | Vael-Mora / Oceania | Não | Sim | Não | Sim | `Models/Monsters/monster_mecha_frog.fbx` |
| 14 | `mecha_flamingo_prism` | Flamingo-Prisma Vítreo | Vael-Mora / Oceania | Não | Sim | Não | Sim | `Models/Monsters/monster_mecha_flamingo.fbx` |
| 15 | `vaelmora_glass_hydra` | Leviatã de Vidro de Vael-Mora | Vael-Mora / Oceania | Sim | Sim | Sim | **Sim** | [x] `Models/Monsters/vaelmora_glass_hydra.fbx` |
| 16 | `vaelmora_aracnideoosseo` | Aracnídeo Ósseo | Vael-Mora / Oceania | Não | Sim | Não | Sim | `Models/VaelMora/Mobs/mob_aracnideo_osseo.fbx` |
| 17 | `vaelmora_aracnideovenenocaverna` | Matriarca Abissal | Vael-Mora / Oceania | Elite | Sim | Não | Sim | `Models/VaelMora/Mobs/mob_aracnideo_veneno.fbx` |
| 18 | `ferrum_slag_hound` | Cão de Escória Industrial | Ferrum-IX | Não | Sim | Sim | Sim | `Models/Monsters/monster_slag_hound.fbx` |
| 19 | `ferrum_smog_drone` | Drone de Fumaça Ácida | Ferrum-IX | Não | Sim | Sim | **Sim** | [x] `Models/FerrumIX/Monsters/monster_ferrum_smog_drone.fbx` *(pasta de fase)* |
| 20 | `ferrum_rail_trooper` | Soldado Balístico da Ordem | Ferrum-IX | Não | Sim | Sim | **Sim** | [x] `Models/FerrumIX/Monsters/monster_ferrum_rail_trooper.fbx` *(pasta de fase)* |
| 21 | `ferrum_iron_general` | General Blindado Kargos | Ferrum-IX | Sim | Sim | Não | Sim | `Models/Monsters/monster_iron_general.fbx` |
| 22 | `crystal_crab` | Caranguejo-Cristal | Aetherion / Nó-Zero | Não | Sim | Sim | **Sim** | [x] `Models/NoZero/Monsters/monster_nozero_crystal_crab.fbx` *(pasta de fase)* |
| 23 | `nozero_loop_wraith` | Espectro de Loop Quântico | Aetherion / Nó-Zero | Não | Sim | Sim | **Sim** | [x] `Models/NoZero/Monsters/monster_nozero_loop_wraith.fbx` *(pasta de fase)* |
| 24 | `monster_abyssal_paladin` | Paladino Abissal Alado | Aetherion / Nó-Zero | Não | Sim | Não | Sim | `Models/Monsters/monster_abyssal_paladin.fbx` |
| 25 | `nozero_prism_architect` | Sentinela Prismática de Nó-Zero | Aetherion / Nó-Zero | Sim | Sim | Sim | **Sim** | [x] `Models/Monsters/nozero_prism_architect.fbx` |
| 26 | `magma_stalker` | Predador Magma | Pyros IV | Não | Sim | Sim | **Sim** | [x] `Models/Monsters/magma_stalker.fbx` |
| 27 | `pyros_obsidian_hound` | Cérbero de Obsidiana | Pyros IV | Não | Sim | Sim | Sim | `Models/Monsters/monster_obsidian_hound.fbx` |
| 28 | `pyros_ember_seraph` | Serafim das Brasas | Pyros IV | Não | Sim | Sim | **Sim** | [x] `Models/Monsters/pyros_ember_seraph.fbx` |
| 29 | `monster_mechanical_dragon` | Hidra Mecânica de ANU | Pyros IV | Sim | Sim | Não | Sim | `Models/Monsters/monster_mechanical_dragon.fbx` |
| 30 | `void_beetle` | Besouro do Vazio | Kharak Duna | Não | Sim | Sim | Sim | `Models/Monsters/monster_void_beetle.fbx` |
| 31 | `dune_photon_scorpion` | Escorpião-Fóton das Dunas | Kharak Duna | Não | Sim | Não | Sim | `Models/Monsters/monster_photon_scorpion.fbx` |
| 32 | `monster_abyssal_eye` | Olho Abissal Flutuante | Kharak Duna | Não | Sim | Não | Sim | `Models/Monsters/monster_abyssal_eye.fbx` |
| 33 | `mirage_oracle_sphinx` | Esfinge de Vidro da Miragem | Kharak Duna | Sim | Sim | Sim | **Sim** | [x] `Models/Monsters/mirage_oracle_sphinx.fbx` |
| 34 | `vyr_carnivore_bloom` | Planta Carnívora de Vyr | Selva de Vyr | Não | Sim | Não | Sim | `Models/Monsters/monster_carnivore_plant.fbx` |
| 35 | `vyr_venom_stalker` | Predador de Esporos Ácidos | Selva de Vyr | Não | Sim | Sim | Sim | `Models/Monsters/monster_venom_stalker.fbx` |
| 36 | `vyr_crystal_wyvern` | Serpe-Cristal de Vyr | Selva de Vyr | Não | Sim | Não | Sim | `Models/Monsters/monster_crystal_wyvern.fbx` |
| 37 | `vyr_bio_sovereign` | Soberana Bioluminescente de Vyr | Selva de Vyr | Sim | Sim | Sim | **Sim** | [x] `Models/SelvaVyr/Bosses/boss_vyr_bio_sovereign.fbx` *(pasta de fase)* |
| 38 | `rift_corsair_raider` | Corsário da Fenda Dimensional | Fenda dos Destroços | Não | Sim | Sim | **Sim** | [x] `Models/Monsters/rift_corsair_raider.fbx` |
| 39 | `rift_chrono_golem` | Colosso de Destroços Estelares | Fenda dos Destroços | Não | Sim | Sim | **Sim** | [x] `Models/Monsters/rift_chrono_golem.fbx` |
| 40 | `rift_dimensional_reaper` | Ceifador da Ampulheta Partida | Fenda dos Destroços | Não | Sim | Sim | Sim | `Models/Monsters/monster_rift_reaper.fbx` |
| 41 | `rift_void_dreadnought` | Leviatã-Casco da Fenda | Fenda dos Destroços | Sim | Sim | Sim | **Sim** | [x] `Models/Monsters/rift_void_dreadnought.fbx` |
| 42 | `eclipse_hollow_knight` | Cavaleiro Oco do Eclipse | Santuário do Eclipse | Não | Sim | Não | Sim | `Models/Monsters/monster_eclipse_hollow_knight.fbx` |
| 43 | `eclipse_shadow_inquisitor` | Inquisidor do Véu Sombrio | Santuário do Eclipse | Não | Sim | Sim | Sim | `Models/Monsters/monster_shadow_inquisitor.fbx` |
| 44 | `eclipse_twin_seraph` | Anomalia Gêmea do Eclipse | Santuário do Eclipse | Não | Sim | Sim | **Sim** | [x] `Models/Monsters/eclipse_twin_seraph.fbx` |
| 45 | `eclipse_umbral_warden` | Guardião Umbral do Santuário | Santuário do Eclipse | Sim | Sim | Sim | **Sim** | [x] `Models/Monsters/eclipse_umbral_warden.fbx` |
| 46 | `anu_omega_sentinel` | Sentinela Ômega de Névoa | Coração de ANU | Não | Sim | Sim | **Sim** | [x] `Models/Monsters/anu_omega_sentinel.fbx` |
| 47 | `anu_fractured_titan` | Titã Fraturado de ANU | Coração de ANU | Não | Sim | Sim | Sim | `Models/Monsters/monster_anu_titan.fbx` |
| 48 | `anu_twilight_herald` | Arauto da Ordem Crepuscular | Coração de ANU | Não | Sim | Sim | **Sim** | [x] `Models/Monsters/anu_twilight_herald.fbx` |
| 49 | `malakor_sovereign_eclipse` | Malakor — Soberano do Éter Partido | Coração de ANU | Final Boss | Sim | Sim | **Sim** | [x] `Models/Monsters/malakor_sovereign_eclipse.fbx` |

### 4.2 — Monstros, Bosses de Fase & Especiais FORA do Bestiário (28 Entidades)

| # | ID | Nome | Fase / Origem | Tem 2D? | Tem 3D? | Ação Necessária |
|---|---|---|---|---|---|---|
| 50 | `khardun_lava_wolf` | Lobo de Lava da Crosta | Khar-Dûn (Cap.1) | [x] **Sim** (`Textures/UI/Bestiary/khardun_lava_wolf.png`) | Sim (`Models/KharDun/monster_besta_crosta.fbx`) | **Concluído** *(alias em `CharacterPortraitCatalog.cs`)* |
| 51 | `boss_colosso_subterraneo` | Colosso Subterrâneo | Khar-Dûn (Caverna) | [x] **Sim** (`Textures/UI/Portraits/portrait_boss_colosso_subterraneo.png`) | Sim (`Models/KharDun/boss_colosso_subterraneo.fbx`) | **Concluído** *(alias `boss_colosso_subterraneo`)* |
| 52 | `boss_guardiao_cristal` | Guardião de Cristal (Boss) | Vael-Mora (Cap.2) | [x] **Sim** (`Textures/UI/Portraits/portrait_boss_guardiao_cristal.jpg`) | Sim (`Models/VaelMora/boss_guardiao_cristal.fbx`) | **Concluído** *(alias `guardiao_cristal`)* |
| 53 | `boss_arvore_ancestral` | Gigante Árvore Ancestral | Vael-Mora (Cap.2) | [x] **Sim** (`Textures/UI/Portraits/portrait_boss_gigante_arvore.jpg`) | Sim (`Models/VaelMora/Bosses/boss_arvore_ancestral.fbx`) | **Concluído** *(alias `boss_arvore_ancestral` em `CharacterPortraitCatalog.cs`)* |
| 54 | `boss_serpente_cosmica` | Serpente Cósmica (3 Cabeças) | Vael-Mora (Cap.2) | [x] **Sim** (`Textures/UI/Portraits/portrait_boss_serpente_cosmica.jpg`) | Sim (`Models/VaelMora/Bosses/boss_serpente_cosmica.fbx`) | **Concluído** *(alias `serpente_cosmica`)* |
| 55 | `boss_rei_glob` | Rei Glob (Slime Cósmico) | Vael-Mora (Cap.2) | [x] **Sim** (`Textures/UI/Portraits/portrait_boss_glob_king.jpg`) | Sim (`Models/VaelMora/Bosses/boss_rei_glob.fbx`) | **Concluído** *(alias `boss_rei_glob` em `CharacterPortraitCatalog.cs`)* |
| 56 | `soldado_lanceiro` | Soldado Lanceiro (Invocação) | Vael-Mora (Cap.2) | [x] **Sim** (`Textures/UI/Bestiary/soldado_lanceiro.png`) | Sim (`Models/VaelMora/Bosses/soldado_lanceiro.fbx`) | **Concluído** *(alias em `CharacterPortraitCatalog.cs`)* |
| 57 | `soldado_mago` | Soldado Mago (Invocação) | Vael-Mora (Cap.2) | [x] **Sim** (`Textures/UI/Bestiary/soldado_mago.png`) | Sim (`Models/VaelMora/Bosses/soldado_mago.fbx`) | **Concluído** *(alias em `CharacterPortraitCatalog.cs`)* |
| 58 | `mob_slime_acido_comum` | Slime Ácido Comum | Vael-Mora (Cap.2) | **NÃO** | **Prefab** (`Models/VaelMora/mob_slime_acido_comum.prefab`; `VaelMoraMobArtSetup.cs` mapeia p/ `vm_mob_slime_rapido.prefab`, sem `.fbx` dedicado) | **Criar 2D** *(opcional: `.fbx` dedicado)* |
| 59 | `mob_slime_espinho_cristal` | Slime Espinho de Cristal | Vael-Mora (Cap.2) | **NÃO** | **NÃO** (Procedural) | **Criar 2D + 3D** (Prompt 5.2 #10) |
| 60 | `mob_slime_divisor_meduso` | Slime Divisor Meduso | Vael-Mora (Cap.2) | **NÃO** | **NÃO** (Procedural) | **Criar 2D + 3D** (Prompt 5.2 #11) |
| 61 | `mob_slime_bruto` | Slime Bruto | Vael-Mora (Cap.2) | **NÃO** | **NÃO** (Procedural) | **Criar 2D + 3D** (Prompt 5.2 #12) |
| 62 | `mob_slime_atirador` | Slime Atirador | Vael-Mora (Cap.2) | **NÃO** | **NÃO** (Procedural) | **Criar 2D + 3D** (Prompt 5.2 #13) |
| 63 | `mob_slime_rapido` | Slime Rápido | Vael-Mora (Cap.2) | **NÃO** | **NÃO** (Procedural) | **Criar 2D + 3D** (Prompt 5.2 #14) |
| 64 | `mob_guardiao_cristal_bosque` | Guardião de Cristal Errante | Vael-Mora (Bosque) | **NÃO** | **NÃO** (Procedural) | **Criar 2D + 3D** (Prompt 5.2 #15) |
| 65 | `mob_arvore_broto_de_vidro` | Broto de Vidro | Vael-Mora (Clareira) | **NÃO** | **NÃO** (Procedural) | **Criar 2D + 3D** (Prompt 5.2 #16) |
| 66 | `mob_arvore_tronco_escudo` | Tronco-Escudo | Vael-Mora (Clareira) | **NÃO** | **NÃO** (Usa árvore) | **Criar 2D + 3D** (Prompt 5.2 #17) |
| 67 | `mob_arvore_flor_esporo` | Flor-Esporo / Tecelã de Raiz | Vael-Mora (Clareira) | **NÃO** | **NÃO** (Usa flor) | **Criar 2D + 3D** (Prompt 5.2 #18) |
| 68 | `mob_drone_ordem_crepuscular` | Drone da Ordem Crepuscular | Vael-Mora (Bosque) | **NÃO** | **NÃO** (Usa drone) | **Criar 2D + 3D** (Prompt 5.2 #19) |
| 69 | `dream_nightmare` | Pesadelo Onírico | Cap.0 / Sonho | **NÃO** | **Sim (Boss FBX)** (`DreamAssets/dream_nightmare_boss.fbx`, ref. `DreamNightmare.cs:19`) | **Criar 2D** *(sem `dream_nightmare.fbx` separado; usa `dream_nightmare_boss.fbx`)* |
| 70 | `arconte_eter` | Arconte do Éter (Classe Secreta) | Classe Única | **NÃO** (Usa skill) | **Mapeado** (`Models/Characters/Classes/Class_21_NucleoPrimordial.fbx` em `SquadConquestCatalog.cs:551` e `SplitCharacterModalPanel.Professions.cs:532`) | **Opcional: Criar 2D + `.fbx` exclusivo** *(já funcional via `Class_21_NucleoPrimordial.fbx`)* |
| 71 | `enemy_space_fighter` | Caça Espacial Hostil | Órbita 3D | Sim (`UI/Ships/Enemies/`) | Sim (`Ships/Enemies/`) | Pronto (Prompt 5.3 #1 p/ regeração) |
| 72 | `enemy_space_heavy` | Bombardeiro Pesado Hostil | Órbita 3D | Sim (`UI/Ships/Enemies/`) | Sim (`Ships/Enemies/`) | Pronto (Prompt 5.3 #2 p/ regeração) |
| 73 | `enemy_space_sniper` | Sniper Orbital Hostil | Órbita 3D | Sim (`UI/Ships/Enemies/`) | Sim (`Ships/Enemies/`) | Pronto (Prompt 5.3 #3 p/ regeração) |
| 74 | `enemy_void_interceptor` | Interceptador do Vazio | Órbita 3D | Sim (`UI/Ships/Enemies/`) | Sim (`Ships/Enemies/`) | Pronto (Prompt 5.3 #4 p/ regeração) |
| 75 | `enemy_archon_cruiser` | Cruzador Arconde | Órbita 3D | Sim (`UI/Ships/Enemies/`) | Sim (`Ships/Enemies/`) | Pronto (Prompt 5.3 #5 p/ regeração) |
| 76 | `enemy_leviathan_dreadnought` | Dreadnought Leviatã | Órbita 3D | Sim (`UI/Ships/Enemies/`) | Sim (`Ships/Enemies/`) | Pronto (Prompt 5.3 #6 p/ regeração) |
| 77 | `void_drone` (RTS) | Drone Coletor Arconde | Base Arconde RTS | **NÃO** | Sim (`Models/ArchonBase/Units/void_drone.fbx`) | 3D concluído (opcional: ícone 2D) |

---

## Seção 5 — Prompts Prontos (2D + Turnaround 3D Frente / Lateral / Traseira)

### 5.1 — Prompts de Turnaround 3D (Frente / Lateral / Traseira) para os 20 Monstros do Bestiário *(20/20 `.fbx` Concluídos)*

> Todos estes 20 monstros **já têm arte 2D pronta** no Bestiário e **20/20 `.fbx` presentes em disco**: **15** em `Game/Assets/Resources/Models/Monsters/<species_id>.fbx` e **5** em pastas de fase (`Models/FerrumIX/Monsters/monster_ferrum_{smog_drone,rail_trooper}.fbx`, `Models/NoZero/Monsters/monster_nozero_{crystal_crab,loop_wraith}.fbx` e `Models/SelvaVyr/Bosses/boss_vyr_bio_sovereign.fbx`). Os prompts abaixo são preservados para regeração.

1. **`slime_sprout` — Slime Broto (Terra Nova)**
   - **3D Turnaround:** `3D creature turnaround model sheet, orthographic front view, side view, and back view, translucent emerald-green bioluminescent slime creature with two luminous golden-leaf botanical sprouts growing from its rounded dome head, glowing cyan mineral core visible inside jelly body, cute-yet-alien sci-fi RPG monster, clean silhouette for 3D modeling, flat neutral gray background, even studio lighting, no text`
2. **`tide_weaver` — Tecelão das Marés (Vael-Mora)**
   - **3D Turnaround:** `3D creature turnaround model sheet, orthographic front view, side view, and back view, standing neutral A-pose, oceanic bioluminescent alien manta-humanoid tide weaver, translucent sapphire fins along arms and back, pearlescent coral carapace armor plates, glowing aqua hydro-runes along torso, sleek amphibious limbs, clean silhouette for 3D modeling and rigging, flat neutral gray background, even studio lighting, no text`
3. **`vaelmora_glass_hydra` — Leviatã de Vidro de Vael-Mora (Boss)**
   - **3D Turnaround:** `3D monster turnaround model sheet, orthographic front view, side view, and back view, colossal three-headed crystalline glass sea hydra boss, faceted translucent cyan-prismatic crystal scales reinforced with antique golden oceanic bone ridges, three long serpentine necks, bioluminescent aqua throat cores, heavy finned tail base, clean readable geometry for 3D modeling, flat neutral gray background, even studio lighting, no text`
4. **`ferrum_smog_drone` — Drone de Fumaça Ácida (Ferrum-IX)**
   - **3D Turnaround:** `3D enemy turnaround model sheet, orthographic front view, side view, and back view, industrial rusted gunmetal hovering smog drone, spherical armored furnace hull with glowing toxic chartreuse acid glass canisters mounted on sides, triple exhaust chimney pipes on top, single red mechanical optical lens in front, clean hard-surface sci-fi geometry for 3D modeling, flat neutral gray background, even studio lighting, no smoke particles, no text`
5. **`ferrum_rail_trooper` — Soldado Balístico da Ordem (Ferrum-IX)**
   - **3D Turnaround:** `3D character turnaround model sheet, orthographic front view, side view, and back view, standing neutral A-pose, heavy sci-fi industrial Order ballistic trooper, bulky dark iron and copper-trimmed powered armor, sealed angular gas-mask helmet with glowing amber visor, armored ammo bandolier and back recoil stabilizer pack, heavy steel boots, clean silhouette for 3D modeling and rigging, flat neutral gray background, even studio lighting, no weapon in hand, no text`
6. **`crystal_crab` — Caranguejo-Cristal (Aetherion / Nó-Zero)**
   - **3D Turnaround:** `3D creature turnaround model sheet, orthographic front view, side view, and back view, alien crystalline crab monster, heavy geometric carapace made of faceted violet and electric-cyan quartz spires, asymmetric giant crystal-crusher claw and sharp blade pincer, six armored segmented quartz legs, glowing prism eyes, clean silhouette for 3D modeling and rigging, flat neutral gray background, even studio lighting, no text`
7. **`nozero_loop_wraith` — Espectro de Loop Quântico (Aetherion / Nó-Zero)**
   - **3D Turnaround:** `3D character turnaround model sheet, orthographic front view, side view, and back view, neutral A-pose hovering stance, quantum loop wraith entity, tattered floating dark indigo cloak fused with fragmented chrome geometric rings around shoulders and waist, featureless reflective obsidian mask with cyan hourglass glyph, elongated clawed cyber-hands, clean silhouette for 3D modeling, flat neutral gray background, even studio lighting, no text`
8. **`nozero_prism_architect` — Sentinela Prismática de Nó-Zero (Boss)**
   - **3D Turnaround:** `3D boss turnaround model sheet, orthographic front view, side view, and back view, neutral A-pose, towering geometric cosmic Prism Architect sentinel, floating interlocking white-marble and dark-gold pyramidal armor segments around a blazing cyan holographic prism core, six angular winged crystal arrays mounted on back, faceless golden diamond head, clean symmetrical geometry for 3D modeling, flat neutral gray background, even studio lighting, no text`
9. **`magma_stalker` — Predador Magma (Pyros IV)**
   - **3D Turnaround:** `3D creature turnaround model sheet, orthographic front view, side view, and back view, quadrupedal alien volcanic magma stalker beast, sleek jagged black basalt armor plates over glowing incandescent molten lava musculature, razor obsidian dorsal fins, glowing orange magma fangs and eyes, muscular predatory feline-reptilian build, clean silhouette for 3D modeling and rigging, flat neutral gray background, even studio lighting, no text`
10. **`pyros_ember_seraph` — Serafim das Brasas (Pyros IV)**
    - **3D Turnaround:** `3D character turnaround model sheet, orthographic front view, side view, and back view, standing neutral A-pose, volcanic cosmic Ember Seraph warrior, blackened bronze gothic armor cracked with molten solar-orange plasma lines, four rigid metallic feathered wings tipped in glowing ember crystals, blazing halo crown, faceless dark gold visor, clean silhouette for 3D modeling and rigging, flat neutral gray background, even studio lighting, no text`
11. **`mirage_oracle_sphinx` — Esfinge de Vidro da Miragem (Boss — Kharak Duna)**
    - **3D Turnaround:** `3D boss turnaround model sheet, orthographic front view, side view, and back view, regal cosmic desert Glass Oracle Sphinx, lion-like body sculpted from gilded sandstone and reflective mirrored crystal plates, folded geometric golden wings on back, enigmatic cyber-Egyptian pharaoh mask with glowing turquoise third-eye jewel, clean monumental silhouette for 3D modeling, flat neutral gray background, even studio lighting, no text`
12. **`vyr_bio_sovereign` — Soberana Bioluminescente de Vyr (Boss)**
    - **3D Turnaround:** `3D boss turnaround model sheet, orthographic front view, side view, and back view, standing neutral A-pose, majestic alien Bio-Sovereign empress of Vyr jungle, tall organic-chitin floral armor in deep emerald and dark violet with glowing bioluminescent magenta-teal pollen veins, large sculpted orchid-petal collar crown, graceful vine-armored limbs, clean silhouette for 3D modeling and rigging, flat neutral gray background, even studio lighting, no text`
13. **`rift_corsair_raider` — Corsário da Fenda Dimensional (Fenda dos Destroços)**
    - **3D Turnaround:** `3D character turnaround model sheet, orthographic front view, side view, and back view, standing neutral A-pose, dimensional void space pirate raider, asymmetric salvaged dark-chrome exo-coat with tattered burgundy void-scarf, cracked astronaut helmet displaying glowing neon magenta skull-hologram visor, cybernetic hook-arm brace, thruster belt, clean silhouette for 3D modeling and rigging, flat neutral gray background, even studio lighting, no weapon, no text`
14. **`rift_chrono_golem` — Colosso de Destroços Estelares (Fenda dos Destroços)**
    - **3D Turnaround:** `3D monster turnaround model sheet, orthographic front view, side view, and back view, standing neutral A-pose, massive starship-wreckage Chrono Golem, hulking torso built from riveted hull plates and golden clockwork astrolabe gears held together by glowing cyan-violet temporal energy joints, colossal heavy fist gauntlets, small glowing visor head, clean mechanical geometry for 3D modeling and rigging, flat neutral gray background, even studio lighting, no text`
15. **`rift_void_dreadnought` — Leviatã-Casco da Fenda (Boss)**
    - **3D Turnaround:** `3D boss turnaround model sheet, orthographic front view, side view, and back view, hovering eldritch Void Hull Leviathan boss, biomechanical fusion of ruined gothic spaceship prow and monstrous armored chitin carapace, giant glowing violet singularity maw at front, six articulated mechanical rib-tentacles underneath, dorsal laser spine ridges, clean silhouette for 3D modeling, flat neutral gray background, even studio lighting, no text`
16. **`eclipse_twin_seraph` — Anomalia Gêmea do Eclipse (Santuário do Eclipse)**
    - **3D Turnaround:** `3D character turnaround model sheet, orthographic front view, side view, and back view, standing neutral A-pose, surreal split-duality Eclipse Twin Seraph, left half white-gold radiant solar armor with bright halo wing, right half jagged black obsidian void armor with dark crimson-violet wing, dual-faced sun-and-moon metallic mask, seamless vertical fracture glowing down the center, clean symmetrical silhouette for 3D modeling and rigging, flat neutral gray background, even studio lighting, no text`
17. **`eclipse_umbral_warden` — Guardião Umbral do Santuário (Boss)**
    - **3D Turnaround:** `3D boss turnaround model sheet, orthographic front view, side view, and back view, standing neutral A-pose, colossal gothic Umbral Sanctuary Warden knight, towering dark obsidian cathedral armor with tall stained-glass violet pauldrons, chained eclipse censer rings on back, hooded iron crown helmet with three glowing crimson eyes, heavy armored sabatons, clean silhouette for 3D modeling and rigging, flat neutral gray background, even studio lighting, no weapon, no text`
18. **`anu_omega_sentinel` — Sentinela Ômega de Névoa (Coração de ANU)**
    - **3D Turnaround:** `3D character turnaround model sheet, orthographic front view, side view, and back view, standing neutral A-pose, ancient corrupted ANU Omega Sentinel construct, sleek ivory-white ceramic and antique gold Sumerian-sci-fi guardian armor cracked with glowing cyan-violet mist seams, floating geometric sacred-geometry ring behind shoulders, sleek visor head, clean silhouette for 3D modeling and rigging, flat neutral gray background, even studio lighting, no text`
19. **`anu_twilight_herald` — Arauto da Ordem Crepuscular (Coração de ANU)**
    - **3D Turnaround:** `3D character turnaround model sheet, orthographic front view, side view, and back view, standing neutral A-pose, regal Twilight Order Herald archon-templar, dark twilight-blue and brushed gold ceremonial plate armor, high geometric Sumerian winged collar, sweeping split mantle with gold star embroidery, glowing amber-violet triple-eye helmet, clean silhouette for 3D modeling and rigging, flat neutral gray background, even studio lighting, no text`
20. **`malakor_sovereign_eclipse` — Malakor, Soberano do Éter Partido (Final Boss)**
    - **3D Turnaround:** `3D final boss turnaround model sheet, orthographic front view, side view, and back view, standing neutral A-pose, Malakor Sovereign of the Shattered Aether, towering cosmic god-king in jagged black-obsidian, white-gold and cracked-crystal celestial armor, massive double-ring shattered eclipse halo fused to back armor, open cosmic void chest cavity holding a golden-crimson black-hole star, crowned horned god-mask, clean iconic silhouette for 3D modeling and rigging, flat neutral gray background, even studio lighting, no weapon, no text`

---

### 5.2 — Prompts 2D + Turnaround 3D (Frente / Lateral / Traseira) para Monstros & Bosses FORA do Bestiário

#### A. Já têm 3D `.fbx` e **8/8 Arte 2D Concluída** *(3 novas em `Textures/UI/Bestiary/` + 5 existentes em `Textures/UI/Portraits/`)*

1. [x] **`khardun_lava_wolf` — Lobo de Lava da Crosta** *(3D: `Models/KharDun/monster_besta_crosta.fbx` · 2D: `Textures/UI/Bestiary/khardun_lava_wolf.png`)*
   - **Prompt 2D:** `AAA sci-fi dark fantasy monster bestiary portrait card, ferocious volcanic Lava Wolf hound of Khar-Dun, cracked black obsidian hide glowing with molten orange magma fissures, sharp basalt fangs, burning amber eyes, volcanic cavern embers background, dramatic rim lighting, square composition, no text`
2. [x] **`boss_colosso_subterraneo` — Colosso Subterrâneo** *(3D: `Models/KharDun/boss_colosso_subterraneo.fbx` · 2D: `Textures/UI/Portraits/portrait_boss_colosso_subterraneo.png`)*
   - **Prompt 2D:** `AAA sci-fi fantasy boss portrait card, colossal Subterranean Stone-Crystal Colossus golem of Khar-Dun caverns, towering jagged dark basalt torso embedded with glowing cyan-gold crystal clusters, glowing furnace core in chest, epic underground lighting, no text`
3. [x] **`boss_guardiao_cristal` — Guardião de Cristal (Boss Vael-Mora)** *(3D: `Models/VaelMora/boss_guardiao_cristal.fbx` · 2D: `Textures/UI/Portraits/portrait_boss_guardiao_cristal.jpg`)*
   - **Prompt 2D:** `AAA sci-fi fantasy boss portrait card, towering Vael-Mora Crystal Guardian giant knight made of faceted translucent sapphire-cyan crystal and ancient corroded bronze armor, glowing prism core chest, mystical glass forest aura, no text`
4. [x] **`boss_arvore_ancestral` — Gigante Árvore Ancestral (Boss Vael-Mora)** *(3D: `Models/VaelMora/Bosses/boss_arvore_ancestral.fbx` · 2D: `Textures/UI/Portraits/portrait_boss_gigante_arvore.jpg`, alias `boss_arvore_ancestral`)*
   - **Prompt 2D:** `AAA sci-fi fantasy boss portrait card, colossal Ancestral Glass-Tree Giant boss of Vael-Mora, gnarled obsidian-bark treant intertwined with glowing emerald bioluminescent roots and translucent crystal branches, ancient glowing amber eyes in trunk, misty alien forest atmosphere, no text`
5. [x] **`boss_serpente_cosmica` — Serpente Cósmica das 3 Eras (Boss Vael-Mora)** *(3D: `Models/VaelMora/Bosses/boss_serpente_cosmica.fbx` · 2D: `Textures/UI/Portraits/portrait_boss_serpente_cosmica.jpg`)*
   - **Prompt 2D:** `AAA sci-fi fantasy boss portrait card, mythic three-headed Cosmic Serpent of Past Present and Future, armored iridescent obsidian-gold celestial scales, three distinct glowing serpent heads radiating cyan, gold and violet temporal energy, subterranean temple ruins background, no text`
6. [x] **`boss_rei_glob` — Rei Glob, Slime Cósmico (Boss Vael-Mora)** *(3D: `Models/VaelMora/Bosses/boss_rei_glob.fbx` · 2D: `Textures/UI/Portraits/portrait_boss_glob_king.jpg`, alias `boss_rei_glob`)*
   - **Prompt 2D:** `AAA sci-fi fantasy boss portrait card, colossal King Glob Cosmic Slime monarch, massive shimmering translucent nebula-violet and acid-emerald gelatinous body wearing a floating fractured golden crown, swirling galaxy stars and floating crystal shards suspended inside jelly body, dramatic glowing rim light, no text`
7. [x] **`soldado_lanceiro` — Soldado Lanceiro Astral** *(3D: `Models/VaelMora/Bosses/soldado_lanceiro.fbx` · 2D: `Textures/UI/Bestiary/soldado_lanceiro.png`)*
   - **Prompt 2D:** `AAA sci-fi fantasy portrait card, ancient Vael-Mora Spectral Lancer construct soldier, weathered silver-teal temple armor with glowing aqua crystal spear, luminous visor helmet, sunken temple atmosphere, no text`
8. [x] **`soldado_mago` — Soldado Mago Astral** *(3D: `Models/VaelMora/Bosses/soldado_mago.fbx` · 2D: `Textures/UI/Bestiary/soldado_mago.png`)*
   - **Prompt 2D:** `AAA sci-fi fantasy portrait card, ancient Vael-Mora Spectral Mage construct, hooded dark sapphire and gold runes mantle, floating crystal grimoire halo, glowing cyan arcane eyes, sunken temple mist, no text`

#### B. FALTAM AMBOS (2D + 3D) *(exceto #9 com prefab, #20 com `dream_nightmare_boss.fbx` e #21 mapeado p/ `Class_21_NucleoPrimordial.fbx`)* — Prompt 2D + Prompt Turnaround 3D (Frente / Lateral / Traseira)

9. **`mob_slime_acido_comum` — Slime Ácido Comum (Vael-Mora)** *(3D atual: prefab `Models/VaelMora/mob_slime_acido_comum.prefab`; sem `.fbx` dedicado — `VaelMoraMobArtSetup.cs` mapeia p/ `vm_mob_slime_rapido.prefab`)*
   - **Prompt 2D:** `AAA sci-fi fantasy bestiary card portrait, bubbling neon acid-green alien slime creature with translucent toxic jelly body, glowing yellow core bubbles, corrosive steam on ancient stone, dramatic lighting, no text`
   - **Prompt 3D Turnaround:** `3D creature turnaround model sheet, orthographic front view, side view, and back view, alien translucent acid-green jelly slime blob with smooth bulbous dome, visible floating dark-emerald core sphere inside, subtle drip lobes around flat base, clean organic shape for 3D modeling, flat neutral gray background, even studio lighting, no text`

10. **`mob_slime_espinho_cristal` — Slime Espinho de Cristal (Vael-Mora)**
    - **Prompt 2D:** `AAA sci-fi fantasy bestiary card portrait, spiky cyan-violet crystal slime monster, translucent deep-teal jelly body bristling with razor-sharp glowing amethyst crystal spikes erupting from its back, dramatic lighting, no text`
    - **Prompt 3D Turnaround:** `3D creature turnaround model sheet, orthographic front view, side view, and back view, translucent teal-blue slime monster studded with sharp faceted amethyst and cyan crystal spikes protruding from its upper dome, glowing inner crystal core, clean readable silhouette for 3D modeling, flat neutral gray background, even studio lighting, no text`

11. **`mob_slime_divisor_meduso` — Slime Divisor Meduso (Vael-Mora)**
    - **Prompt 2D:** `AAA sci-fi fantasy bestiary card portrait, hovering bioluminescent jellyfish-slime alien creature, translucent electric-magenta and cyan bell dome with twin glowing splitting nuclei inside and short glowing tendrils beneath, dramatic underwater-cosmic lighting, no text`
    - **Prompt 3D Turnaround:** `3D creature turnaround model sheet, orthographic front view, side view, and back view, hovering translucent magenta-cyan jellyfish slime creature, domed translucent bell with twin glowing orb nuclei inside and six thick sculpted gelatinous tentacles hanging symmetrically beneath, clean silhouette for 3D modeling, flat neutral gray background, even studio lighting, no text`

12. **`mob_slime_bruto` — Slime Bruto (Vael-Mora)**
    - **Prompt 2D:** `AAA sci-fi fantasy bestiary card portrait, massive heavy armored brute slime golem, thick dark-emerald toxic gelatin torso with embedded mossy basalt boulders forming heavy shoulders and massive club-fists, glowing yellow eyes, dramatic lighting, no text`
    - **Prompt 3D Turnaround:** `3D creature turnaround model sheet, orthographic front view, side view, and back view, neutral A-pose, hulking Brute Slime monster, thick dark-green gelatinous gorilla-like body reinforced with embedded dark basalt rock plates on shoulders, chest and massive fists, glowing yellow core eyes, clean silhouette for 3D modeling and rigging, flat neutral gray background, even studio lighting, no text`

13. **`mob_slime_atirador` — Slime Atirador (Vael-Mora)**
    - **Prompt 2D:** `AAA sci-fi fantasy bestiary card portrait, ranged spitter alien slime creature, sleek translucent amber-lime gelatinous body with an elongated organic mortar-tube crest on top glowing with pressurized plasma acid, bright focused eyes, no text`
    - **Prompt 3D Turnaround:** `3D creature turnaround model sheet, orthographic front view, side view, and back view, alien Spitter Slime ranged monster, teardrop translucent lime-amber gelatin body with four stubby anchoring tendrils and a prominent angled bio-cannon nozzle on its back glowing neon green, clean silhouette for 3D modeling, flat neutral gray background, even studio lighting, no text`

14. **`mob_slime_rapido` — Slime Rápido (Vael-Mora)**
    - **Prompt 2D:** `AAA sci-fi fantasy bestiary card portrait, sleek aerodynamic electric-cyan speed slime creature, streamlined swept-back crystalline jelly fin crest, glowing white-blue lightning core streaking forward, dramatic motion aura, no text`
    - **Prompt 3D Turnaround:** `3D creature turnaround model sheet, orthographic front view, side view, and back view, sleek aerodynamic electric-cyan Speed Slime monster, low forward-leaning wedge jelly body with swept-back translucent hydro-fins and bright glowing lightning-blue core, clean silhouette for 3D modeling, flat neutral gray background, even studio lighting, no text`

15. **`mob_guardiao_cristal_bosque` — Guardião de Cristal Errante (Bosque de Vidro)**
    - **Prompt 2D:** `AAA sci-fi fantasy bestiary card portrait, wandering forest Crystal Guardian sentinel, slender golem sculpted from frosted glass-teal crystal shards bound by antique brass rings, glowing cyan core eye, mystical glass forest glow, no text`
    - **Prompt 3D Turnaround:** `3D monster turnaround model sheet, orthographic front view, side view, and back view, standing neutral A-pose, slender Glass Forest Crystal Guardian construct, faceted translucent cyan-teal crystal limbs held by dark bronze geometric bands, floating crystal shoulder pauldrons, glowing diamond core torso, clean geometry for 3D modeling and rigging, flat neutral gray background, even studio lighting, no text`

16. **`mob_arvore_broto_de_vidro` — Broto de Vidro (Clareira de Vael-Mora)**
    - **Prompt 2D:** `AAA sci-fi fantasy bestiary card portrait, agile alien Glass-Sprout swarm creature, small twisted dark-root sapling body topped with razor-sharp translucent emerald glass leaves and a glowing turquoise bud-eye, mystical forest lighting, no text`
    - **Prompt 3D Turnaround:** `3D creature turnaround model sheet, orthographic front view, side view, and back view, neutral standing pose, small agile Glass-Sprout plant creature, gnarled dark-wood tripod root legs, rounded woody torso with single glowing cyan seed-eye and a crown of sharp faceted translucent green glass leaves, clean silhouette for 3D modeling and rigging, flat neutral gray background, even studio lighting, no text`

17. **`mob_arvore_tronco_escudo` — Tronco-Escudo (Clareira de Vael-Mora)**
    - **Prompt 2D:** `AAA sci-fi fantasy bestiary card portrait, heavy Shield-Trunk treant defender, broad gnarled dark-obsidian bark body fused with an enormous interwoven wall-shield of petrified branches and glowing emerald moss crystal runes, menacing glowing amber eyes, no text`
    - **Prompt 3D Turnaround:** `3D creature turnaround model sheet, orthographic front view, side view, and back view, neutral A-pose, bulky Shield-Trunk treant tank monster, thick dark gnarled bark body, oversized broad interwoven branch-and-crystal armor plates covering chest and giant left forearm shield, glowing green rune veins, sturdy root legs, clean silhouette for 3D modeling and rigging, flat neutral gray background, even studio lighting, no text`

18. **`mob_arvore_flor_esporo` — Flor-Esporo / Tecelã de Raiz (Clareira de Vael-Mora)**
    - **Prompt 2D:** `AAA sci-fi fantasy bestiary card portrait, eerie bioluminescent Spore-Flower Root Weaver monster, tall sinuous purple-emerald alien lotus creature with glowing toxic golden stamen lantern, creeping roots and luminescent pollen mist, no text`
    - **Prompt 3D Turnaround:** `3D creature turnaround model sheet, orthographic front view, side view, and back view, neutral standing pose, tall alien Spore-Flower creature, twisting dark-violet root stalk with four mobile root-feet, large sculpted glowing magenta-emerald lotus blossom head with luminous golden stamen core and two leafy whip tendrils, clean silhouette for 3D modeling and rigging, flat neutral gray background, even studio lighting, no text`

19. **`mob_drone_ordem_crepuscular` — Drone da Ordem Crepuscular (Bosque de Vidro)**
    - **Prompt 2D:** `AAA sci-fi fantasy enemy card portrait, sleek Twilight Order patrol reconnaissance drone, angular matte-indigo and brushed-gold diamond chassis, glowing violet scanner optic lens, twin floating golden wing-blades, misty forest lighting, no text`
    - **Prompt 3D Turnaround:** `3D enemy turnaround model sheet, orthographic front view, side view, and back view, hovering Twilight Order sci-fi reconnaissance drone, symmetrical faceted dark-indigo and antique-gold diamond chassis, glowing purple central optic eye, twin floating golden stabilizer blades on flanks, clean hard-surface sci-fi geometry for 3D modeling, flat neutral gray background, even studio lighting, no text`

20. **`dream_nightmare` — Pesadelo Onírico (Prólogo / Sonho)** *(3D existente como Boss FBX: `DreamAssets/dream_nightmare_boss.fbx`, ref. `DreamNightmare.cs:19`)*
    - **Prompt 2D:** `AAA dark cosmic fantasy boss portrait card, ethereal Dream Nightmare shadow entity, towering silhouette of fractured midnight void smoke and cracked obsidian mask with three weeping violet-white star eyes, tattered astral cloak ribbons, surreal dreamscape aura, no text`
    - **Prompt 3D Turnaround:** `3D character turnaround model sheet, orthographic front view, side view, and back view, neutral hovering A-pose, Dream Nightmare cosmic shadow phantom, elongated dark-obsidian skeletal torso draped in sculpted tattered midnight cloak strips, smooth fractured dark-porcelain mask with three glowing violet-white star eyes, clawed spectral hands, clean silhouette for 3D modeling and rigging, flat neutral gray background, even studio lighting, no text`

21. **`arconte_eter` — Arconte do Éter (Classe Única Secreta — Time ANU)** *(3D mapeado p/ `Models/Characters/Classes/Class_21_NucleoPrimordial.fbx` em `SquadConquestCatalog.cs:551` e `SplitCharacterModalPanel.Professions.cs:532`; sem `.fbx` exclusivo)*
    - **Prompt 2D:** `AAA cosmic RPG hero card portrait, Archon of the Aether secret cosmic sage, transcendent humanoid mage in pristine white-obsidian and radiant gold Sumerian-sci-fi robes, floating dual light-and-darkness celestial astrolabe rings behind head, luminous cyan-gold eyes, holding orbiting twin orbs of light and dark matter, epic astral sanctuary background, no text`
    - **Prompt 3D Turnaround:** `3D character turnaround model sheet, orthographic front view, side view, and back view, standing neutral A-pose, Archon of the Aether secret cosmic mage hero, ornate white-obsidian and gold Sumerian-futuristic armored robes, floating double-ring golden celestial halo behind shoulders, sleek mystical masked hood with glowing cyan-gold eyes, symmetrical layered mantle, clean silhouette for 3D modeling and rigging, flat neutral gray background, even studio lighting, no text`

---

### 5.3 — Prompts 2D (Ícones/Cards) das 6 Naves Inimigas Espaciais *(6/6 já presentes em `Textures/UI/Ships/Enemies/` — prompts mantidos p/ regeração)*

1. **`enemy_space_fighter.png`:** `AAA sci-fi game icon card, sleek sharp dark-obsidian and crimson Archon Space Fighter interceptor flying in 3/4 view against deep dark space, glowing red twin ion thrusters, sharp razor wings, crisp metallic highlights, square composition, no text`
2. **`enemy_space_heavy.png`:** `AAA sci-fi game icon card, bulky armored dark-gunmetal Archon Heavy Assault Bomber spacecraft in 3/4 view, twin crimson torpedo pods, heavy angular obsidian hull plating, red engine glow, deep space backdrop, no text`
3. **`enemy_space_sniper.png`:** `AAA sci-fi game icon card, long needle-nosed dark obsidian Archon Railgun Sniper spacecraft in 3/4 view, elongated glowing violet-crimson accelerator barrel along spine, sleek stealth fins, deep space backdrop, no text`
4. **`enemy_void_interceptor.png`:** `AAA sci-fi game icon card, crescent-winged Void Interceptor starfighter in 3/4 view, dark metallic black-purple hull with glowing magenta singularity core, razor forward scythes, deep space backdrop, no text`
5. **`enemy_archon_cruiser.png`:** `AAA sci-fi game icon card, majestic gothic Archon War Cruiser capital ship in 3/4 view, cathedral-like spiked black obsidian superstructure, glowing crimson broadside batteries and violet bridge spire, deep space backdrop, no text`
6. **`enemy_leviathan_dreadnought.png`:** `AAA sci-fi game icon card, colossal Archon Leviathan Dreadnought super-capital flagship in 3/4 view, massive gothic obsidian fortress warship with blazing crimson spinal super-cannon and rotating void-ring reactor, deep space backdrop, no text`

---

## Seção 6 — Inventário Consolidado de UI 2D, Texturas PBR e Landmarks Plugados (Waves 0–4)

### 6.1 — `Game/Assets/Resources/Textures/UI/PlanetaryConquest/` (153 PNGs base + 4 novas miniaturas de defesa = 157 PNGs)

Todos os **42 `.png.meta` que estavam como `textureType: 0` (Default)** foram convertidos na **Wave 4** para **Sprite (`textureType: 8`)** — verificação em disco: **157/157 `.png.meta` em `textureType: 8` (`0` em `textureType: 0`)**.

| Subpasta | Qtd. PNGs | Conteúdo Principal |
|---|---|---|
| **(raiz)** | `7` | `bg_conquest_war_room.png`, `bg_conquest_hud_bar.png`, `bg_conquest_victory.png`, `bg_conquest_defeat.png`, `frame_conquest_modal_anu.png`, `frame_conquest_modal_archon.png`, `frame_conquest_card_slot.png` |
| `Generals/` | `6` | Retratos 2D dos 6 Generais Arconde (`gen_archon_{vorath,nyxara,kralox,zephyra,morthael,malakor_avatar}.png`) |
| `Icons/` | `66` | Ícones de comando, recursos, camadas (`ground`/`air`/`cosmic`), tags de unidade, autocast, manutenção (`upkeep`), status e UI RTS (`icon_pc_*.png`) |
| `Modules/` | `25` *(21 base + 4 Wave 4)* | Módulos ANU (`icon_mod_anu_*.png`), Arconde (`icon_mod_archon_*.png`), clássicos (`icon_mod_{barracks_classes,harvester_mine,monster_den,ship_hangar,tower_upgrade}.png`) + **4 novas miniaturas dedicadas de defesa ANU da Wave 4** |
| `Units/` | `53` | Cards/ícones de tropas táticas ANU, exclusivas Arconde, monstros, summons e creeps neutros |
| **Total** | **157** *(153 base + 4 Wave 4)* | **157/157 `textureType: 8` (Sprite)** — consumidos por `PlanetaryConquestBriefingModalView`, `PlanetaryConquestBaseUpgradeModalView`, `SquadHud`, `BaseBuildingCatalog` e `MotherShipQuantumAndCommsModal` |

**4 novas miniaturas dedicadas de defesa ANU (Wave 4 — `Modules/`):**
- `icon_mod_anu_defense_turret.png` (`anu_defense_turret`)
- `icon_mod_anu_wall_straight.png` (`anu_wall_straight`)
- `icon_mod_anu_gatehouse.png` (`anu_gatehouse`)
- `icon_mod_anu_bridge.png` (`anu_bridge`)

### 6.2 — 12 Novas Texturas PBR Seamless de Terreno (`Game/Assets/Resources/Textures/SquadBattle/`)

Criadas na **Wave 4** e carregadas automaticamente por [`SquadVisualKit.LoadAuthoredGroundTexture`](../Game/Assets/Scripts/Presentation/SquadBattle/SquadVisualKit.cs) e `SquadVisualKit.LoadAuthoredGroundNormalMap` (`GroundTexturesDir = "Textures/SquadBattle/"`):

| Layout (`SquadTheaterLayoutKind`) | Albedo Seamless | Normal Map Tangent-Space | Tema Visual |
|---|---|---|---|
| `FendaDeAurora` | `Ground_FendaDeAurora.png` | `Ground_FendaDeAurora_normal.png` | Pedra esmeralda/musgo com poeira cristalina |
| `ArquipelagoAbissal` | `Ground_ArquipelagoAbissal.png` | `Ground_ArquipelagoAbissal_normal.png` | Basalto oceânico escuro, ardósia úmida e veios minerais |
| `CaldeiraVulcanica` | `Ground_CaldeiraVulcanica.png` | `Ground_CaldeiraVulcanica_normal.png` | Basalto obsidiano, cinzas e fissuras de brasa |
| `LabirintoPrismas` | `Ground_LabirintoPrismas.png` | `Ground_LabirintoPrismas_normal.png` | Lajes violeta/quartzo com poeira prismática |
| `CanyonDunas` | `Ground_CanyonDunas.png` | `Ground_CanyonDunas_normal.png` | Arenito terracota com ondulações de duna |
| `CidadelaEclipse` | `Ground_CidadelaEclipse.png` | `Ground_CidadelaEclipse_normal.png` | Monólitos de ardósia antiga com rejunte dourado do vazio |

### 6.3 — 3 Landmarks AAA Plugados (`Models/EnvironmentKit/Phase11_SharedArenas/`)

Espelhados também em `Models/EnvironmentKit/17_Conquista_Planetaria/` e instanciados automaticamente por [`SquadBattleController.SpawnSharedArenaLandmarks`](../Game/Assets/Scripts/Presentation/SquadBattle/SquadBattleController.cs) (com fallback procedural caso ausentes):

- **`cq_cosmic_dragon_altar.fbx`** — Altar do Dragão Cósmico posicionado no acampamento central do chefe (com luz pontual ciano).
- **`cq_lane_checkpoint_arch.fbx`** — Arcos de checkpoint orientados pela tangente das 3 rotas (`Top`, `Mid` oeste/leste e `Bot`).
- **`cq_triple_resource_node.fbx`** — Monumentos triplos de recursos (cristal/metal/orgânico) nas expansões disputadas NW/SE do modo Conquista Planetária.

---

## Seção 7 — As 6 Cenas Secretas Dedicadas (Waves 3–4)

Verificadas diretamente em [`SecretPlanetSceneCatalog.cs`](../Game/Assets/Scripts/Core/Cosmos/SecretPlanetSceneCatalog.cs), [`SquadPlanetTheaterCatalog.cs`](../Game/Assets/Scripts/Core/SquadBattle/SquadPlanetTheaterCatalog.cs) e `Game/Assets/Scenes/Scene_Secret_*.unity`:

| Planet ID | Nome | Cena Unity (`.unity`) | Bioma | Hazard RTS | Nv. Mín. | RTS / Colonizável? |
|---|---|---|---|---|---|---|
| `planet_secret_aether` | **Santuário do Éter** | `Scene_Secret_SantuarioEter.unity` | `Crystalline` | — | `1` | **Não** (`SupportsPlanetaryConquestRts = false`) |
| `cosmos_planet_14` | **Orbe de Obsidiana** | `Scene_Secret_OrbeObsidiana.unity` | `Volcanic` | `MagmaPulse` | `45` | Sim (`true`) |
| `cosmos_planet_18` | **Tálassa Gelada** | `Scene_Secret_TalassaGelada.unity` | `Glacial` *(ver nota abaixo)* | `CryoStorm` | `48` | Sim (`true`) — usa 4 FBXs `Models/EnvironmentKit/Phase8/ice_{aurora_obelisk_beacon,crystal_spire_cluster,frozen_temple_ruin,glacier_arch_cavern}.fbx` |
| `cosmos_planet_17` | **Nébula Draconis** | `Scene_Secret_NebulaDraconis.unity` | `Volcanic` | `MagmaPulse` | `68` | Sim (`true`) |
| `cosmos_planet_19` | **Forja de Éter** | `Scene_Secret_ForjaEter.unity` | `Volcanic` | `MagmaPulse` | `72` | Sim (`true`) |
| `cosmos_planet_25` | **Trono das Estrelas** | `Scene_Secret_TronoEstrelas.unity` | `Crystalline` | `AetherFissure` | `88` | Sim (`true`) |

> **Nota de paridade (`cosmos_planet_18`):** `SecretPlanetSceneCatalog.cs` e `StarGalaxySystem.cs` já usam `PlanetBiome.Glacial`, `RequiredMinLevel = 48` e `SupportsPlanetaryConquestRts = true` (e o servidor `Server/planet_conquest.mjs` já marca `isSecret: true, supportsRts: true, requiredMinLevel: 48`). Em `SquadPlanetTheaterCatalog.cs:817` e `Server/planet_conquest.mjs:321`, o campo de bioma ainda mantém `Oceanic` por paridade de testes legados, embora o hazard já seja `CryoStorm` e a paleta já seja glacial.

---

## Seção 8 — Aba de Comunicações (`COMMS`) em `MotherShipQuantumAndCommsModal.cs`

A aba `4` (`ReactorTab_Comms`) de [`MotherShipQuantumAndCommsModal.cs`](../Game/Assets/Scripts/Presentation/UI/MotherShipQuantumAndCommsModal.cs) centraliza o comando galáctico e a entrada direta na Conquista Planetária, usando **100% ícones PNG reais** (zero emojis Unicode):

- **Ícone da aba e atualização:** `Textures/UI/SpaceCombat/Icons/icon_space_radar_scan` + badge dinâmico (`UpdateCommsTabBadge`) priorizando cercos ativos.
- **4 seções integradas:**
  1. **Alertas Táticos** (`CommsAlertsSection` · `icon_space_warp_alert`)
  2. **Cercos Ativos** (`CommsSiegesSection` · `icon_pc_warning`) — botão direto de defesa por planeta
  3. **Conquistados & Fronteira** (`CommsPlanetsSection` · `icon_aurea_planet_hub` / `icon_faction_archon`) — status `rec == null || !rec.IsConquered` e lançamento direto do briefing RTS
  4. **Contratos Galácticos** (`CommsContractsSection` · `icon_aurea_contracts`)
- **Proteção de ciclo de vida & salvamento:** `OpenConquestBriefingFromComms` valida alvos vivos (`IsCommsTargetAlive` + `hadTheme`), encapsula callbacks em `try/catch`, salva a campanha (`session?.SaveActiveCampaignDirect()`) e restaura com segurança o estado interno da Nave-Mãe (`RestoreIsInsideMotherShip(true)`).
