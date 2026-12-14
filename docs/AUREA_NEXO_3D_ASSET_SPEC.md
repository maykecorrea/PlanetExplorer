# Áurea-Nexo — Guia Oficial da Capital Estelar Circular (62 Assets 3D Reais)

A Capital Orbital **Áurea-Nexo** (`Scene_AureaNexo.unity` + **Vista Cósmica** no Voo Espacial 6-DOF) está **100% construída em formato de Grande Círculo com Ruas em Estrela de 8 Pontas** vistas de cima, utilizando **TODOS os 57 modelos 3D únicos** fornecidos no pack + **5 modelos Macro Orbitais** (total **62 FBXs otimizados** com **155 mapas PBR** e **231 materiais** mapeados em `aurea_nexo_assets_materials.json`, **0 proxies** e **100% conformidade com `InteractableVisualGuard`**).

---

## 1. Arquitetura Urbana: Grande Círculo + Estrela de 8 Pontas (9 Distritos)

- **Malha Base Jogável (1:1):** `Game/Assets/Resources/Models/AureaNexo/aurea_nexo_city_base.fbx`
- **Malha Base Vista Cósmica (Orbital `R=500m`):** `Game/Assets/Resources/Models/AureaNexo/aurea_nexo_orbital_macro.fbx`
- **Gerador Blender:** [`BlenderSource/Scripts/build_aurea_nexo_world.py`](../BlenderSource/Scripts/build_aurea_nexo_world.py)
- **Conversor Batch dos 62 Assets 3D:** [`BlenderSource/Scripts/process_aurea_nexo_drive_assets.py`](../BlenderSource/Scripts/process_aurea_nexo_drive_assets.py)
- **Planta & Navegação Analítica:** [`AureaNexoWorldData.cs`](../Game/Assets/Scripts/Core/World/AureaNexoWorldData.cs)

### Os 9 Distritos Estelares & Entradas Interativas `[F]` (14 Portais 3D Reais)

| Distrito / Posição na Estrela | Prédio Principal 3D | Entrada 3D Interativa `[F]` (`< 30m`, `VisualGuard OK`) | Função no Jogo |
| :--- | :--- | :--- | :--- |
| **Átrio do Soberano** *(Centro da Estrela)* | `tech_sovereign_astrolabe_monument` *(Fonte Central de Cristal)* | `Tech_Sovereign_Astrolabe` & `Tech_AureaNexo_Checkpoint_Disc` | Viagem Rápida (9 distritos), Vista Cósmica `[V]` & **Save/Load Checkpoint** |
| **Cidadela do Conclave** *(Ponta Norte)* | `building_conclave_citadel_north` + `building_noble_spire_house2` | `Door_Entrance_Conclave_Citadel` & `Door_Entrance_Clan_Chancellery` | **Conselho das 5 Facções** & **Chancelaria de Clãs (`ClanManagementModalPanel`)** |
| **Docas Imperiais & Grande Empório** *(Ponta Leste)* | `building_chamber_of_contracts_hall` + `building_imperial_mansion_house3` + 3 Naves | `Door_Entrance_Grand_Emporium`, `Door_Entrance_Prismatic_Exchange`, `Door_Dock_Launch_Space`, `Door_Dock_Shipyard_Equip`, `Door_Dock_Return_MotherShip` | **Loja Universal AAA**, **Bolsa Prismática (SOB)**, **Decolar ao Espaço 3D**, **Equipar Nave** e **Retornar à Nave-Mãe** |
| **Liceu Astral & Observatório** *(Ponta Oeste)* | `building_astral_lyceum_rotunda_dome` *(2 alas + Esfera Celeste)* | `Door_Entrance_Astral_Lyceum`, `Door_Entrance_Observatory_Wing`, `Tech_Observatory_Telescope_N/S` | **Arquivo Vivo & Bestiário** e **Observatório / Vista Cósmica Orbital `[V]`** |
| **Câmara dos Contratos** *(Ponta Sul)* | `building_chamber_of_contracts_hall` | `Door_Entrance_Contracts_Chamber` | **Mural de 6 Contratos Imperiais** (aceitar + concluir com recompensa real SOB/XP) |
| **Banco & Cofre Quântico** *(Ponta Nordeste)* | `building_chamber_of_contracts_hall` | `Door_Entrance_Quantum_Bank` | **Câmbio Real de Recursos** (Metais, Minerais, Orgânicos e Pó de Cristal ↔ SOB) + Cofre |
| **Botica de Relíquias Cósmicas** *(Ponta Noroeste)* | `building_cosmic_apothecary_house1` | `Door_Entrance_Cosmic_Apothecary` | **Botica Cósmica** (9 Poções Raras, Elixires & Bebidas de ANU integradas ao `ItemCatalog`) |
| **Taverna & Galé Imperial** *(Ponta Sudoeste)* | `building_imperial_mansion_house3` | `Door_Entrance_Imperial_Tavern` | **Cozinha Cósmica (`KitchenCookingModalView`)** + **Descanso 100% HP/MP** |
| **Forja Hidrelétrica Aether** *(Ponta Sudeste)* | `building_hydro_aether_forge` | `Door_Entrance_Aether_Forge` | **Ferreiro, Aprimoramento (+0..+11) & Fusão de Gemas (`DwarfMerchantAndBlacksmithModal`)** |

---

## 2. Inventário Completo dos 62 Modelos 3D Reais Integrados (`Resources/Models/AureaNexo/`)

- **`Macro/` (5 assets — 28 instâncias na Vista Cósmica / Voo Espacial 6-DOF):**
  - `building_macro_central_citadel_conclave_gothic_gold_obsidian_giant_cyan_crystal_spire`
  - `building_macro_astral_lyceum_rotunda_obsidian_gold_cosmic_purple_stained_glass_dome`
  - `building_macro_imperial_trade_hall_gothic_arch_hangar_obsidian_gold_glass_roof`
  - `prop_macro_obelisk_pylon_obsidian_gold_frame_floating_glowing_cyan_crystal_spire`
  - `vehicle_macro_imperial_merchant_frigate_spaceship_lowpoly_dark_metal_gold_trim_cyan_thrusters`
- **`Buildings/` (8 prédios & casas reais — 8 marcos + 24 casas nos 8 quarteirões + 6 quiosques):**
  `building_conclave_citadel_north`, `building_astral_lyceum_rotunda_dome`, `building_chamber_of_contracts_hall`, `building_hydro_aether_forge`, `building_cosmic_apothecary_house1`, `building_noble_spire_house2`, `building_imperial_mansion_house3`, `building_imperial_market_stall`.
- **`Architecture/` (21 módulos — 4 portas/portais reais + 17 peças urbanas):**
  `door_cosmic_portal_arch`, `door_imperial_double_gate`, `door_gothic_arched_portal`, `door_stained_glass_arch`, `arch_bridge_ornate`, `arch_bridge_tunnel`, `arch_bridge_vault_gate`, `arch_stairs_grand`, `arch_ramp_gold_rail`, `arch_floating_crystal_steps`, `arch_wall_straight`, `arch_wall_corner`, `arch_wall_bay_window`, `arch_pillar_corinthian`, `arch_flying_buttress`, `arch_duct_pipes_wall`, `arch_duct_outfall_wall`, `arch_floor_star_inlay`, `arch_floor_curb_grate`, `arch_floor_corner_sidewalk`, `arch_floor_bridge_grate`.
- **`Ships/` (2 naves) & `Vehicles/` (3 veículos hover circulando na Avenida Circular 360°):**
  `ship_imperial_merchant_frigate`, `ship_imperial_cargo_freighter`, `vehicle_diplomatic_gondola`, `vehicle_crystal_cargo_hauler`, `vehicle_imperial_transit_shuttle`.
- **`Tech/` (7 monumentos & consoles):**
  `tech_sovereign_astrolabe_monument`, `tech_lyceum_celestial_armillary_sphere`, `tech_astral_brass_telescope`, `tech_prismatic_exchange_holo_pillar`, `tech_lyceum_holographic_study_desk`, `tech_crystal_energy_cargo_container`, `tech_astral_fast_travel_beacon`.
- **`NPCs/` (2 personagens 3D em 14 postos) & `Fauna/` (3 espécies animadas):**
  `npc_elven_noble_diplomat`, `npc_cosmic_imperial_scholar`, `fauna_ether_manta_ray` (planando sobre a estrela), `fauna_cosmic_koi_carp` (nadando na fonte e nos canais), `fauna_prism_imperial_owl` (circulando o Liceu e o Conclave).
- **`Props/` (11 peças de cenografia urbana):**
  `prop_floating_cyan_crystal_obelisk`, `prop_imperial_gold_street_lamp`, `prop_district_crystal_fountain`, `prop_imperial_crystal_bench`, `prop_winged_guardian_statue`, `prop_crystal_lantern_cage`, `prop_crystal_flora_planter`, `prop_cyan_energy_barrier`, `prop_energy_floor_grate`, `prop_crystal_street_signpost`, `prop_crystal_gold_balustrade`.
