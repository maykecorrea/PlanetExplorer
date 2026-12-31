# Regra Obrigatória — Coerência Visual Exterior ↔ Interior e Catálogo das 6 Cenas de Planetas Secretos

> **REGRA DEFINIDA PELO DIRETOR (NÃO QUEBRAR):**
> **Todas as texturas usadas para construir o Planeta Secreto `planet_secret_aether` por FORA (órbita no Mapa Estelar) DEVEM ser exatamente as mesmas reutilizadas para construir o planeta por DENTRO (mapa explorável, chão, falésias, fendas de plasma, céu/auroras e altar do Arconte do Éter), garantindo 100% de compatibilidade visual entre exterior e interior.**
>
> **Regra de catálogo:** o projeto possui exatamente **6 cenas `.unity` dedicadas** de Planetas Secretos (`SecretPlanetSceneCatalog.SecretPlanetCount = 6`). Apenas **`planet_secret_aether` permanece NÃO colonizável** (`SupportsPlanetaryConquestRts = false` / `supportsRts: false`); os outros **5** (`cosmos_planet_14`, `cosmos_planet_18`, `cosmos_planet_17`, `cosmos_planet_19`, `cosmos_planet_25`) suportam Conquista Planetária RTS.

---

## 1. Kit Oficial Único de Texturas Compartilhadas (`Resources/Textures/Planets/SecretPlanet/`)

Fonte canônica em código: `Game/Assets/Scripts/Core/Cosmos/SecretPlanetBiomeRegistry.cs` (`SecretPlanetBiomeRegistry.SharedExteriorInteriorTexturePaths`) e fábrica única `Game/Assets/Scripts/Presentation/SecretPlanetMaterialFactory.cs`.

| Textura Compartilhada (`Resources/Textures/Planets/SecretPlanet/`) | Origem (`PLANETA SECRETO/TEXTURAS/`) | Uso no **EXTERIOR (Órbita)** | Uso Obrigatório no **INTERIOR (Mapa)** |
| :--- | :--- | :--- | :--- |
| `secret_planet_crust_albedo.png` (`1024×1024`, RGB+Smoothness) | Derivada de `Grayscale_jagged_fracture` + paleta `Cosmic_plasma` + `VFX_flow_noise` | Placas tectônicas de obsidiana-índigo fraturada e fragmentos flutuantes | **Chão principal, rochas, falésias e pilares** do mapa interior |
| `secret_planet_crust_normal.png` (`1024×1024`, NormalMap) | Derivada de `Grayscale_jagged_fracture` | Relevo micro-rochoso e sulcos profundos nas placas externas | **Normal Map oficial** do solo e paredões rochosos internos |
| `secret_planet_crust_mask.png` (`1024×1024`, Linear RGB) | `Grayscale_jagged_fracture_texture` (`R`=fendas, `G`=borda quente, `B`=ruído) | Controla onde o plasma cósmico vaza pelas fissuras da crosta | Controla **rachaduras incandescentes no chão e paredes** do interior |
| `secret_planet_plasma_core.png` (`1024×1024`, sRGB) | `Cosmic_plasma_texture_map_194fcd95.jpg` | Núcleo vivo dourado-magenta-violeta brilhando entre as placas partidas | **Rios, crateras, fendas abissais e coração de éter** no interior |
| `secret_planet_flow_energy.png` (`1024×1024`, sRGB) | `VFX_flow_noise_texture_streaks_e950460e.jpg` | Correntes animadas deslizando sobre o núcleo e fissuras | **Fluxo animado das fendas no piso + correntes de éter no céu** |
| `secret_planet_plasma_ribbon.png` (`1376×768`, RGBA32) | `Cosmic_plasma_flame_ribbon_sweeping_7c044a6b.jpg` | 2 faixas/coroas inclinadas de plasma girando ao redor do planeta | **Auroras cósmicas no céu + barreiras/vórtices de energia** no interior |
| `secret_planet_orbital_ring.png` (`1024×1024`, RGBA32) | `Orbital_scanner_ring_UI_7ba36c5c.jpg` | Anel orbital holográfico dourado-ciano no plano equatorial | **Selo rúnico/altar circular gigante** do Arconte do Éter no chão do interior |

*(Mapa auxiliar exclusivo da malha externa: `secret_planet_ao_cavity.png`, assado em Cycles sobre `planet_secret_aether.fbx` contendo `R`=profundidade radial, `G`=Cycles AO, `B`=parede de fratura.)*

---

## 2. Como Aplicar no Interior (1 Chamada — Zero Divergência)

O shader **`PD_SecretPlanetAether.shader`** já possui o modo duplo `_UseWorldSpaceTriplanar`:
- `_UseWorldSpaceTriplanar = 0` → **Exterior orbital** (`SecretPlanetMaterialFactory.CreateExteriorMaterial(...)`), projeção triplanar em Object-Space + cavidade assada.
- `_UseWorldSpaceTriplanar = 1` → **Interior explorável** (`SecretPlanetMaterialFactory.CreateInteriorTerrainMaterial(...)`), projeção triplanar em **World-Space** usando **exatamente o mesmo kit de texturas** sem emendas em terrenos, rochas e ilhas flutuantes!

E para auroras/altar do interior:
- `SecretPlanetMaterialFactory.CreatePlasmaRibbonMaterial(...)`
- `SecretPlanetMaterialFactory.CreateOrbitalRingMaterial(...)`

Nos outros 5 planetas secretos (`cosmos_planet_14`, `cosmos_planet_18`, `cosmos_planet_17`, `cosmos_planet_19`, `cosmos_planet_25`), `UsesSharedAetherExteriorInteriorTextures = false`: cada um carrega seu próprio orbe orbital (`Models/Planets/Cosmos/planet_cosmos_<id>`) com 3 texturas (`Textures/Planets/Cosmos/planet_cosmos_<id>_{albedo,normal,emissive}`) e 6 camadas PBR de terreno (`TerrainLayerAlbedoPaths` + `TerrainLayerNormalPaths`) coerentes com sua atmosfera e bioma.

---

## 3. Catálogo Canônico das 6 Cenas Dedicadas de Planetas Secretos

Fontes canônicas:
- `Game/Assets/Scripts/Core/Cosmos/SecretPlanetSceneCatalog.cs` (`SecretPlanetCount = 6`)
- `Game/Assets/Scripts/Core/Cosmos/StarGalaxySystem.cs` (nós estelares e `RequiredMinLevel`)
- `Game/Assets/Scripts/Editor/SecretPlanetsSceneBuilder.cs` (`BuildAllSecretPlanetScenes` / `BuildTalassaGeladaScene`)
- `Game/Assets/Scripts/Presentation/SecretPlanets/SecretPlanetSceneRuntimeController.cs` (`DefaultPlanetId`)
- `Server/planet_conquest.mjs` (paridade de conquista e `supportsRts`)

| `PlanetId` | Nome PT | Cena (`Game/Assets/Scenes/`) | `LoadingMapId` | `Atmosphere` | `Biome` (Catálogo / Galáxia) | `Hazard` | `RequiredMinLevel` | Tier / Perigo / Raridade | `SupportsPlanetaryConquestRts` | Kit 7 texturas Éter | Modelo exterior (`Resources/`) |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :---: | :---: | :---: | :---: | :--- |
| `planet_secret_aether` | Santuário do Éter | `Scene_Secret_SantuarioEter.unity` | `secret_santuario_eter` | `AetherSanctum` | `PlanetBiome.Crystalline` | `SquadBiomeHazardKind.None` | **1** | 4 / 4 / `Legendary` | **`false`** (não colonizável) | `true` | `Models/Planets/planet_secret_aether` |
| `cosmos_planet_14` | Orbe de Obsidiana | `Scene_Secret_OrbeObsidiana.unity` | `secret_orbe_obsidiana` | `VolcanicCaldera` | `PlanetBiome.Volcanic` | `SquadBiomeHazardKind.MagmaPulse` | **45** | 3 / 3 / `Rare` | `true` | `false` | `Models/Planets/Cosmos/planet_cosmos_14` |
| `cosmos_planet_18` | **Tálassa Gelada** | `Scene_Secret_TalassaGelada.unity` | `secret_talassa_gelada` | `GlacialSanctum` | **`PlanetBiome.Glacial`**\* | **`SquadBiomeHazardKind.CryoStorm`** | **48** | 3 / 3 / `Rare` | `true` | `false` | `Models/Planets/Cosmos/planet_cosmos_18` |
| `cosmos_planet_17` | Nébula Draconis | `Scene_Secret_NebulaDraconis.unity` | `secret_nebula_draconis` | `DraconicCitadel` | `PlanetBiome.Volcanic` | `SquadBiomeHazardKind.MagmaPulse` | **68** | 4 / 4 / `Legendary` | `true` | `false` | `Models/Planets/Cosmos/planet_cosmos_17` |
| `cosmos_planet_19` | Forja de Éter | `Scene_Secret_ForjaEter.unity` | `secret_forja_eter` | `EtherForge` | `PlanetBiome.Volcanic` | `SquadBiomeHazardKind.MagmaPulse` | **72** | 3 / 3 / `Rare` | `true` | `false` | `Models/Planets/Cosmos/planet_cosmos_19` |
| `cosmos_planet_25` | Trono das Estrelas | `Scene_Secret_TronoEstrelas.unity` | `secret_trono_estrelas` | `CelestialThrone` | `PlanetBiome.Crystalline` | `SquadBiomeHazardKind.AetherFissure` | **88** | 4 / 4 / `Legendary` | `true` | `false` | `Models/Planets/Cosmos/planet_cosmos_25` |

\* *Nota de paridade atual de bioma para `cosmos_planet_18`:* `SecretPlanetSceneCatalog.cs` (`:1031`) e `StarGalaxySystem.cs` (`:645`) usam `PlanetBiome.Glacial`; `SquadPlanetTheaterCatalog.cs:817` (layout `ArquipelagoAbissal` com `SquadBiomeHazardKind.CryoStorm`) e `Server/planet_conquest.mjs:321` ainda registram `'Oceanic'`.

### Progressão canônica de níveis (`RequiredMinLevel`)

- **5 secretos conquistáveis (ordem estritamente crescente):** `cosmos_planet_14` (**45**) < `cosmos_planet_18` (**48**) < `cosmos_planet_17` (**68**) < `cosmos_planet_19` (**72**) < `cosmos_planet_25` (**88**).
- **`planet_secret_aether`:** permanece `RequiredMinLevel = 1` (desbloqueado ao reunir **5/5 pedaços do Mapa Cósmico**).

### Regra obrigatória: `planet_secret_aether` permanece NÃO colonizável

- `SupportsPlanetaryConquestRts = false` (`SecretPlanetSceneCatalog.cs:566`), `SupportsRts = false` (`SquadPlanetTheaterCatalog.cs`) e `supportsRts: false` (`Server/planet_conquest.mjs:203`).
- `IsColonized = false` e `OrbitalDefenseCleared = true` (`SecretPlanetBiomeRegistry.cs:99-100`).
- No servidor (`Server/planet_conquest.mjs`), as rotas de conquista/colonização (`clearOrbit`, `start-battle`, `report-battle` e `found-colony`) retornam **`422 rts_not_supported`**, validado em `Server/tests/planet_conquest.test.mjs`.
- Função exclusiva: santuário explorável/orbital para derrotar o Guardião, sintonizar o Altar e desbloquear a classe secreta **`arconte_eter`** (`SpecialCosmicMageClassSystem.ClassId`), adicionando seu `MappedCoreJob` em `StudiedUnlockedJobs` de todo o elenco (`GetAllRosterUnits()`).
- **Contagem do catálogo após promover `cosmos_planet_18` a secreto:** **6 planetas secretos** (`1` não colonizável + `5` com RTS) e **10 mundos `cosmos_*` extras não-secretos** (**26 planetas conquistáveis** no total).

---

## 4. Detalhamento de `cosmos_planet_18` — Tálassa Gelada (`Scene_Secret_TalassaGelada.unity`)

- **Identidade:** `cosmos_planet_18` / `Scene_Secret_TalassaGelada.unity` / `secret_talassa_gelada` / `GlacialSanctum` / `PlanetBiome.Glacial` / `SquadBiomeHazardKind.CryoStorm`.
- **Progressão e conquista:** `RequiredMinLevel = 48`, `PlanetTier = 3`, `DangerLevel = 3`, `Rarity = Rare`, `SupportsPlanetaryConquestRts = true`, `WorldHalfExtentMeters = 132`.
- **Áudio e horizonte:** `BgmTrackKey = "SecretPlanets"`, `HorizonBiome = EndlessHorizonBiome.DreamWorld_AstralHorizon`.
- **Exterior e camadas PBR:** `Models/Planets/Cosmos/planet_cosmos_18` + `Textures/Planets/Cosmos/planet_cosmos_18_{albedo,normal,emissive}`; 6 camadas PBR de terreno em `Textures/PBR/`: `ground_ice`, `ground_snow`, `ground_crystal`, `ground_rock`, `ground_pbr_03_crystal_vein_bedrock` e `ground_pbr_06_liquid_aether_shallows` (com seus respectivos `_normal`).
- **Perigo ambiental `CryoStorm` em runtime** (`SecretPlanetSceneRuntimeController.cs:152-154, 2253-2316`):
  - Intervalo: `14.0s` (`CryoStormIntervalSec`)
  - Telégrafo visual no solo: `2.2s` (`CryoStormTelegraphSec`)
  - Raio de impacto: `5.5m` (`CryoStormRadiusMeters`)
  - Dano na ressonância: `Mathf.Max(5, Mathf.RoundToInt(_guardianAtk * 0.42f * mult))` (`mult = 0.25f` durante o buff defensivo/Égide).

### Os 4 FBXs glaciais versionados (tracked) em `Game/Assets/Resources/Models/EnvironmentKit/Phase8/`

| Arquivo FBX (tracked no git) | Tamanho | Papel em `SecretPlanetSceneCatalog.BuildTalassaGelada()` |
| :--- | :---: | :--- |
| `ice_aurora_obelisk_beacon.fbx` | 297.788 B | Anel interno de 6 obeliscos (`IceAuroraObelisk_*`, colisor sólido) + fallback do altar e das espirais |
| `ice_crystal_spire_cluster.fbx` | 312.316 B | Anel externo de 6 espirais (`IceCrystalSpire_*`) + perímetro glacial + fallback dos obeliscos e ruínas |
| `ice_frozen_temple_ruin.fbx` | 401.820 B | Modelo principal do Altar (`AltarModelPath`) + prop `IceTempleRuins_W` (colisor sólido) |
| `ice_glacier_arch_cavern.fbx` | 541.884 B | Portão de Conquista RTS (`ConquestGateModelPath`) + prop `IceGlacierArch_N` |

---

## 5. Guardiões, Recompensas Unificadas, Relíquia, Loot e Invulnerabilidade de 3 s

Valores exatos definidos em `Game/Assets/Scripts/Core/Cosmos/SecretPlanetSceneCatalog.cs`:

| `PlanetId` | Guardião (`GuardianNamePt`) | Nível Rec. / HP Base / ATK Base | Soberanos | Poeira | Metais | Minerais | Orgânico | XP | JP | Título da Recompensa |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :---: | :--- |
| `planet_secret_aether` | Sentinela Guardião do Éter | 14 / 520 / 24 | 2500 | 180 | 120 | 240 | 80 | 1200 | 220 | Classe Secreta: Arconte do Éter (`arconte_eter`) |
| `cosmos_planet_14` | Guardião de Obsidiana | 24 / 780 / 34 | 3200 | 160 | 320 | 240 | 50 | 1500 | 240 | Núcleo de Obsidiana (+320 Metais · +240 Minerais) |
| `cosmos_planet_18` | Guardião Criogênico de Tálassa | 28 / 880 / 37 | 3600 | 190 | 200 | 340 | 200 | 1700 | 260 | Relíquia Criogênica (+340 Minerais · +200 Orgânico) |
| `cosmos_planet_17` | Wyvern Guardião de Draconis | 38 / 1250 / 48 | 5200 | 300 | 340 | 380 | 220 | 2400 | 360 | Relíquia Draconis (+5200 Soberanos · +300 Poeira) |
| `cosmos_planet_19` | Guardião Autômato da Forja | 30 / 980 / 40 | 4000 | 220 | 420 | 280 | 60 | 1900 | 290 | Ligas do Cadinho (+420 Metais · +220 Poeira) |
| `cosmos_planet_25` | Sentinela Celestial | 46 / 1620 / 58 | 6800 | 420 | 360 | 480 | 180 | 3200 | 480 | Bênção Estelar (+6800 Soberanos · +420 Poeira) |

### Fórmula unificada (Cena Dedicada e Santuário Orbital)

Tanto `SecretPlanetSceneRuntimeController.cs` (`GrantGuardianRewards`, `TryAttuneAltar`) quanto `SpaceFlightWorld3DController.SecretPlanetSanctuary.cs` (`GrantSanctuaryGuardianRewards`, `TryAttuneSanctumAltar`) aplicam exatamente as mesmas regras:

1. **Primeira derrota do Guardião** (`MarkSecretPlanetGuardianDefeated(planetId)`):
   - Calcula o snapshot de chefe via `ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(guardianLevel, MonsterCombatRank.UniqueBoss)` (onde `guardianLevel = Clamp(Max(GuardianRecommendedLevel, heroLevel + 2), 1, 105)`).
   - **Soberanos:** `Mathf.Max(spec.RewardSovereigns / 2, snap.SovereignsReward)`.
   - **Poeira de Cristal:** `Mathf.Max(spec.RewardCrystalDust / 2, snap.CrystalDustReward)`.
   - **XP / JP** (para cada unidade viva de `PlayerSquad`): `Mathf.Max(spec.RewardXp, snap.XpReward)` / `Mathf.Max(spec.RewardJobPoints, snap.JobPointsReward)`.
   - **Loot real na mochila:** `SpaceLootDropSystem.RollSpaceKillLoot(SpaceLootSourceKind.SanctuaryGuardian, guardianSpeciesId, planetId, guardianLevel, isElite: true, isBoss: true, ...)` entregue via `GrantSpaceLootDirectToBackpack(...)` (cena dedicada) ou `GrantAndAnnounceSpaceLoot(...)` (santuário orbital).
   - Salva a campanha imediatamente via `SaveActiveCampaignDirect()`.
2. **Sintonização do Altar / Reivindicação da Relíquia** (`HasClaimedSecretPlanetRelic(planetId)` / `MarkSecretPlanetRelicClaimed(planetId)`):
   - O estado da relíquia é **independente** de `IsClassUnlocked` (impede exploit de pular o Guardião/duplicar loot e evita bloqueio indevido caso a classe já esteja liberada).
   - Concede integralmente `RewardSovereigns`, `RewardCrystalDust`, `RewardMetals`, `RewardMinerals` e `RewardOrganicMatter` e persiste com `SaveActiveCampaignDirect()`.
   - Fallback glacial no santuário orbital (`SpaceFlightWorld3DController.SecretPlanetSanctuary.cs:1533-1537`) espelha o catálogo: `3600` SOB / `190` Pó / `200` Metais / `340` Minerais / `200` Orgânicos.
   - Em `planet_secret_aether`, também desbloqueia `arconte_eter` e adiciona `MappedCoreJob` em `StudiedUnlockedJobs` de todo o elenco (`GetAllRosterUnits()`).
3. **Invulnerabilidade de recuperação de 3,0 s após derrota**:
   - `DefeatRecoveryInvulnSec = 3.0f` (`SecretPlanetSceneRuntimeController.cs:151`) e `SanctuaryDefeatRecoveryInvulnSec = 3.0f` (`SpaceFlightWorld3DController.SecretPlanetSanctuary.cs:416`).
   - Ao esgotar a ressonância do herói, o Guardião é restaurado, o ataque/telégrafo é reiniciado, o jogador recebe **3 s de invulnerabilidade de recuperação** e o ciclo também respeita `InvulnerabilityGuard.IsInvulnerable` global.

---

## 6. Verificações e Testes de Referência

- `Game/Assets/Scripts/Editor/SecretPlanetsSceneBuilder.cs` — `BuildAllSecretPlanetScenes` e `BuildTalassaGeladaScene` (lê parâmetros 1:1 de `SecretPlanetSceneCatalog` e registra as 6 cenas no `EditorBuildSettings`).
- `Game/Assets/Tests/EditMode/SecretPlanetsDedicatedScenesTests.cs` — valida as 6 cenas `.unity`, GUIDs únicos, assets em `Resources/`, as 7 texturas compartilhadas de `planet_secret_aether`, `TalassaGelada_UsesGlacialBiomeCryoStormAndPhase8IceAssets` (4 FBXs `Phase8/ice_*`, `Glacial`, `CryoStorm`, `SupportsPlanetaryConquestRts`) e ausência de ícones Unicode proibidos.
- `Game/Assets/Tests/EditMode/OpenWorld2000mAndDualLogicPlanetsTests.cs` — valida `planet_secret_aether` com RTS desabilitado e paridade de `10` extras não-secretos com catálogo/servidor.
- `Game/Assets/Tests/EditMode/PlanetConquestRtsCompleteTests.cs` — valida `cosmos_planet_18` com `SquadBiomeHazardKind.CryoStorm`.
- `Server/tests/planet_conquest.test.mjs` — valida os 6 planetas secretos, 10 extras não-secretos, progressão `45 < 48 < 68 < 72 < 88` e bloqueio `422 rts_not_supported` para `planet_secret_aether`.
- *Pendência informativa não bloqueante:* `Server/story_codex.mjs` e `SECRET_IDS` em `Server/tests/full_completion_audit.test.mjs` ainda listam apenas os 5 planetas secretos originais (sem `cosmos_planet_18`).
