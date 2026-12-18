# Project: PlanetExplorer — Autonomous Pending Backlog & 4-Part AAA Upgrade

> **Living Single-Source-of-Truth Scope Document**  
> Authoritative Request: `/home/antigravity/maykecorrea/PlanetExplorer/.agents/teamwork/ORIGINAL_REQUEST.md`  
> Survey Evidence: `teamwork_preview_explorer_survey_1/handoff.md`, `teamwork_preview_explorer_survey_2/handoff.md`, `teamwork_preview_spec_miner_survey_3/handoff.md`  
> Mandatory Repo Rules (`AGENTS.md`): Always consult & update `GUIA_DA_BIBLIOTECA.md`; every `[F]` interactable must satisfy `docs/INTERACTABLE_VISUAL_GUARD.md` (renderable 3D mesh/material, non-null valid shader, strict `< 24m` bounds).

---

## Architecture

PlanetExplorer (Unity `6000.3.28f1`, C# 9.0, URP, UI Toolkit, Node.js Server, Blender `4.0.2` AAA asset pipeline) is organized across strict assembly boundaries:

```
┌────────────────────────────────────────────────────────────────────────────┐
│  PlanetDiscover.Core (265+ .cs, noEngineReferences: true, pure C# 9.0)     │
│  Combat rules, SkillCastRules, SkillVfxArchetypeCatalog (24+),             │
│  AetherChroniclesCatalog, ClassSkillBarAndCooldownSystem,                  │
│  ArcanaClassAnimationProfileCatalog, WeaponMotionStyleCatalog,             │
│  GunAnimationRules, ProgressionBalanceCurve, CombatEarlyGameBalanceSystem, │
│  MonsterAttackRules, MonsterEquipmentDropRules, BlacksmithSystem,          │
│  Cosmos/Space/SecretPlanet/CosmicMapMinigame, VaelMora/Phase3-6 Enigmas    │
└───────────────────────────────┬────────────────────────────────────────────┘
                                │
┌───────────────────────────────▼────────────────────────────────────────────┐
│  PlanetDiscover.Backend (22 .cs)                                           │
│  GameSession, SaveRepository (v6+ save slots, colonized planets,           │
│  Aurea Nexo contracts, Cosmic Map minigame pieces, Phase 3-6 puzzles)      │
└───────────────────────────────┬────────────────────────────────────────────┘
                                │
┌───────────────────────────────▼────────────────────────────────────────────┐
│  PlanetDiscover.Presentation (561+ .cs) + PlanetDiscover.VaelMora (57 .cs) │
│  ├─ Unified World Combat: IWorldCombatHost + UnifiedWorldCombatService     │
│  ├─ VFX & Shaders: VfxObjectPoolAndLibrary, SkillWorldVfx (3D FBXs + 58    │
│  │  URP shaders), AetherMagicArtEffect3DController (0 primitives)          │
│  ├─ Animation: HeroAnimationController (Weapon-priority 3-hit M/F +        │
│  │  0-repeat Class Skills M/F + Cast Channel/Release)                      │
│  ├─ UI/UX: TutorialSpotlightCoach + UI_TutorialSpotlightBlur (fixed HUD    │
│  │  & DX11 Y-flip), PlayerCastBarHud, PartyFormation3DStage (GRUPO video)  │
│  └─ Worlds: SpaceFlight3D, MotherShip, Hangar360, SecretPlanet, TerraNova, │
│     AureaNexo, DreamWorld, Khar-Dûn A/B/C, Vael-Mora, Ferrum-IX, No-Zero, │
│     Miragem de Vidro, Selva Vyr                                            │
└────────────────────────────────────────────────────────────────────────────┘
                                │
┌───────────────────────────────▼────────────────────────────────────────────┐
│  Offline Assets & Verification                                             │
│  ├─ BlenderSource/Scripts/ (Blender 4.0.2, Cycles CPU use_denoising=False) │
│  ├─ Game/Assets/Tests/EditMode/ (295+ suites; pure-Core runnable offline)  │
│  ├─ Server/tests/*.test.mjs (61+ Node.js tests)                            │
│  └─ tools/e2e_suite/ (Dual-Track Opaque-Box 4-Tier E2E Verification Suite) │
└────────────────────────────────────────────────────────────────────────────┘
```

### Offline Verification & Toolchain (Verified in VM)
- **Pure C# 9.0 Core Build (0 errors required):**
  ```bash
  OUT="$(mktemp -d -- "${TMPDIR:-/tmp}/pe_core_verify.XXXXXX")"
  find Game/Assets/Scripts/Core -name '*.cs' | sort > "$OUT/core.rsp"
  dotnet /usr/lib/dotnet/sdk/8.0.134/Roslyn/bincore/csc.dll \
    -nologo -target:library -langversion:9.0 -nullable:disable \
    -nowarn:1701,1702,0169,0414,0649 \
    $(for d in /usr/lib/dotnet/packs/Microsoft.NETCore.App.Ref/8.0.34/ref/net8.0/*.dll; do echo -r:"$d"; done) \
    -out:"$OUT/PlanetDiscover.Core.dll" @"$OUT/core.rsp"
  rm -rf "$OUT"
  ```
- **C# 9.0 Syntax Gate (ALL modified `.cs` across Core/Backend/Presentation/VaelMora/Editor/Tests):** Zero C# 10+ syntax (no file-scoped namespaces, global usings, `required`, primary constructors, collection expressions `[...]`, raw string literals).
- **Pure-Core EditMode Unit Tests (offline):** Compile & run pure-Core EditMode test suites against `PlanetDiscover.Core.dll` with a lightweight NUnit runner in a temp dir.
- **Server Tests:** `node --test Server/tests/*.test.mjs` (61/61+ pass).
- **`.meta` & GUID Gate:** Python scan across `Game/Assets/` must report `collisions: 0`, `missing_meta: 0`, `orphan_meta: 0`.
- **Blender 4.0.2 Cycles CPU Visual QA:** `/usr/bin/blender --background -t 2 --python <script.py>` (**ALWAYS pass `-t 2`** to prevent concurrent verification waves from saturating VM CPU / SSH!), with `sys.path.append('/usr/lib/python3/dist-packages')`, `scene.render.engine = 'CYCLES'`, `scene.cycles.device = 'CPU'`, `scene.cycles.use_denoising = False`, `scene.cycles.samples = 12..16`; inspect contact sheets in scratch via `view_file` (never leave scratch images inside `Game/Assets/`).
- **Video QA:** `ffprobe` + `ffmpeg` frame extraction to scratch + visual inspection via `view_file`.
- **Git Tree Safety Rule:** 327 pre-existing uncommitted files sit on `main`. NEVER run `git checkout -- .`, `git reset --hard`, or `git clean`.

---

## Code Layout & Exclusive Milestone Write Ownership

> **Strict Rule:** Concurrent milestones MUST NEVER write the same file. During parallel waves (Wave 2: M3 ∥ M4; Wave 3: M2 ∥ M5), each milestone records its `GUIA_DA_BIBLIOTECA.md` additions in `GUIA_DELTA_<M>.md` inside its state folder; M1 updates `GUIA_DA_BIBLIOTECA.md` in Wave 1 and M6 merges all deltas in Wave 4.

| Milestone | Exclusive Write Paths |
|---|---|
| **M1** | `Game/Assets/Resources/Models/Equipment/<55 base>.fbx`, `BlenderSource/Scripts/align_base_equipment_fbxs_aaa.py`, `Game/Assets/Resources/Models/Planets/planet_secret_aether.fbx.meta`, `Game/Assets/Resources/Textures/Planets/SecretPlanet/*.png.meta`, all 236 missing `.meta` files across `Game/Assets/`, `Game/Assets/StreamingAssets/Videos/party_formation_bg.mp4{,.meta}` (KEEP `mothership_bridge_space_bg.mp4` untouched!), `Game/Assets/Scripts/Presentation/UI/TutorialSpotlightCoach.cs`, `Game/Assets/Resources/Shaders/UI/UI_TutorialSpotlightBlur.shader`, `Game/Assets/Scripts/Presentation/Party/PartnerAiTutorialOverlay.cs`, `Game/Assets/Scripts/Presentation/GameBootstrapController.cs` (`ResolveTargetSceneForSession` only), `Game/Assets/Tests/EditMode/{HeroZoomAndPartyVideoStage,TutorialSpotlightBlurAndAccountClanIsolation}Tests.cs`, `GUIA_DA_BIBLIOTECA.md` (Wave 1 sync) |
| **M2** | `Game/Assets/Resources/Animations/Hero/*.fbx{,.meta}`, `BlenderSource/Scripts/{fix_avatar_neck_and_class_anims_aaa,build_weapon_combos_and_class_skill_anims_aaa}.py`, `Game/Assets/Scripts/Core/Characters/ArcanaClassAnimationProfileCatalog.cs`, `Game/Assets/Scripts/Core/Combat/{WeaponMotionStyleCatalog,GunAnimationRules,WeaponBasicAttackDynamics,AttackTimingRules}.cs`, `Game/Assets/Scripts/Presentation/HeroAnimationController*.cs`, `Game/Assets/Tests/EditMode/{ArcanaClassAnimationsAndNeckClamp,AttackTimingRules,WeaponBasicAttackDynamics,WeaponThreeComboAndClassZeroRepeat}Tests.cs` |
| **M3** | `Game/Assets/Scripts/Core/Combat/{CombatEarlyGameBalanceSystem,ProgressionBalanceCurve,SkillCastRules,ClassSkillBarAndCooldownSystem,AetherChroniclesCatalog,SkillTreeSystem,SkillVfxArchetypeCatalog}.cs`, `Game/Assets/Scripts/Core/Monsters/{MonsterAttackRules,MonsterEquipmentDropRules}.cs`, `Game/Assets/Scripts/Core/Items/BlacksmithEnchantAndDismantleSystem.cs`, `Game/Assets/Scripts/Presentation/{KharDunWorldCombatController,KharDunWorldCombatController.Skills,KharDunWorldCombatController.SkillEffects,WorldLootDropManager,VfxObjectPoolAndLibrary,VfxMeshBasis,SkillWorldVfx,SkillVfxLayers,AetherMagicArtEffect3DController,AetherMagicArtEffect3DController.ExpandedSkills}.cs`, `Game/Assets/Scripts/Presentation/UI/{PlayerCastBarHud,CompactSceneVitalsAndClassBarHud}.cs`, `Game/Assets/Scripts/Presentation/Audio/SfxBus.cs`, `BlenderSource/Scripts/build_aaa_vfx_meshes.py`, `Game/Assets/Resources/Models/VFX/*.fbx{,.meta}`, `Game/Assets/Resources/Textures/UI/Skills/<new_skills>.png{,.meta}`, `Game/Assets/Tests/EditMode/{KharDunCenarioBAndBalance,MidEndgameProgressionBalance,MonsterAttackSpeed,MonsterEquipmentDropRules,BlacksmithBuybackAndMotherShip,SkillVfxDiversityAndAntiTornado,SkillCastRules,PhysicsDefyingSpells}Tests.cs` |
| **M4** | `Game/Assets/Scripts/Core/Cosmos/*`, `Game/Assets/Scripts/Core/Space/*`, `Game/Assets/Scripts/Core/Dream/*`, `Game/Assets/Scripts/Core/SquadBattle/*`, `Game/Assets/Scripts/Backend/{GameSession*,SaveRepository*}.cs`, `Game/Assets/Scripts/Presentation/{SpaceFlightWorld3DController*,OrbitalCombatRenderer,StarMapRenderer,MotherShipInteriorRuntimeController,HangarInteriorRuntimeController,HangarLaunchAndThrusterController,PlanetSurfaceRenderer,BaseBuildModeController,MothershipLandingAndGravityCollectorController}.cs`, `Game/Assets/Scripts/Presentation/{SquadBattle,AureaNexo,Dream}/*`, `Game/Assets/Resources/Models/Ships/Enemies/*`, `Game/Assets/Resources/Models/TerraNova/*`, `Game/Assets/Resources/DreamAssets/*`, `Game/Assets/Resources/Models/SpaceProps/*`, `Game/Assets/Resources/Textures/UI/SpaceSkills/*`, `Game/Assets/Resources/Audio/BGM/bgm_{aurea_nexo,dream_world}.ogg{,.meta}`, `BlenderSource/Scripts/build_{space_ships_and_props,terra_nova_terrain,dream_world_assets}_aaa.py`, `Game/Assets/Tests/EditMode/{SpaceFlight*,Hangar360*,AureaNexo*,DreamWorld*,CosmicMapPathMinigame*,TerraNova*}Tests.cs` |
| **M5** | `Game/Assets/Scripts/Core/VaelMora/*`, `Game/Assets/Scripts/Presentation/VaelMora/*`, `Game/Assets/Resources/Models/VaelMora/*`, `Game/Assets/Resources/Prefabs/VaelMora/*`, `Game/Assets/Scripts/Presentation/Chapter01KharDunSceneController.cs`, `Game/Assets/Resources/Models/Stage01Props/*`, `BlenderSource/Scripts/build_vaelmora_missing_12_prefabs_and_temple_aaa.py`, `Game/Assets/Tests/EditMode/VaelMora/*` |
| **M6** | `Game/Assets/Scripts/Core/{FerrumIX,NoZero,MiragemDeVidro,SelvaVyr}/*`, `Game/Assets/Scripts/Presentation/Combat/{IWorldCombatHost,UnifiedWorldCombatService}.cs`, `Game/Assets/Scripts/Presentation/{FerrumIX,NoZero,MiragemDeVidro,SelvaVyr}/*`, `Game/Assets/Resources/Models/{FerrumIX,NoZero,MiragemDeVidro,SelvaVyr}/*`, `Game/Assets/Resources/Models/Weapons/boss_escudo_fornalha_kargos.fbx{,.meta}`, `Game/Assets/Resources/Audio/BGM/bgm_selva_vyr.ogg{,.meta}`, `BlenderSource/Scripts/{rig_and_animate_phase3_to_6_actors_aaa,build_phase3_to_6_architecture_aaa}.py`, `Game/Assets/Tests/EditMode/{FerrumIXPhase3,NoZeroPhase4,MiragemDeVidroPhase5,SelvaVyrPhase6,Phase3To6CombatParityAndEnigma}Tests.cs`, `GUIA_DA_BIBLIOTECA.md` (consolidating all M2–M6 deltas) |
| **E2E Track** | `TEST_INFRA.md`, `TEST_READY.md`, `tools/e2e_suite/**` (opaque-box requirement-driven 4-tier test runner & test cases) |
| **M7** | Final Milestone integration fixes across any failing Tier 1–4 / Tier 5 gap + final `GUIA_DA_BIBLIOTECA.md` verification + Whole-Project Forensic Audit |

---

## Feature Inventory

Every feature & requirement from `ORIGINAL_REQUEST.md` and Step 0 Surveys (all 26 features mapped — **0 unassigned**):

| # | Feature | Description | Milestone | Source |
|---|---|---|---|---|
| F01 | 55 Base Equipment FBX Alignment | Rebuild/align all 55 unrigged base equipment FBXs (`eq_*`×20, `cal_*`×9, `luv_*`×9, `bot_*`×9, `elm_*`×8) from `_M` clean geometry with multi-slot PBR, beveled rims, centered showcase orientation, paired gloves/boots; fixes `cal_t1_lt_espectro` (2,379 open edges) & `luv_t2_md_vanguarda` (single glove) | M1 | REQ-01, Survey 1 |
| F02 | Global GUID Collision & `.meta` Hygiene | Fix all 3 `SecretPlanet` vs `planet_1` GUID collisions (9 fresh unique GUIDs, 0 broken refs) AND generate unique `.meta` files for all 236 missing assets/dirs (6 dirs + 230 files: 18 BGM `.ogg`, 39 weapons, 94 weapon textures, 39 item icons, 18 Conquest PNGs, 17 scripts/tests, 2 USS, 1 mat, 2 favicons) | M1 | REQ-02, Surveys 1 & 3 |
| F03 | GRUPO Tab Official Video | Download Google Drive video `1pUByd3BsaWG8B9daXx97lzSSScsZKcaz`, save as `Game/Assets/StreamingAssets/Videos/party_formation_bg.mp4` (+ faststart + unique `.meta`), keep `mothership_bridge_space_bg.mp4` intact, verify via `ffprobe`/`ffmpeg` frames + `PartyFormation3DStage` priority tests | M1 | REQ-03, Surveys 1 & 3 |
| F04 | Tutorial Spotlight Blur & Overlay Visual Fixes | Fix `TUT-1` (opaque `outsideAlpha=1.0` erasing HUD), `TUT-2` (D3D11 UV Y-flip cutout inversion), `TUT-3` (URP `Camera.Render()` hitch), `TUT-4` (dynamic aspect RT), `TUT-5` (migrate `PartnerAiTutorialOverlay` to AAA UI Toolkit theme), plus `ResolveTargetSceneForSession` loading art for `Scene_AureaNexo` & `Scene_Hangar_360` | M1 | REQ-06, Surveys 1 & 3 |
| F05 | Weapon Basic Attacks (`>=3`/Type) & Combo Arbitration | Author Blender Humanoid clips (bound to `Mixamo_TPose_Avatar.fbx` guid `1364ced1e826453b8a663e4dabbfa05e`) guaranteeing `>=3` distinct basic attack animations + combat idle + M/F variants across ALL 19 weapon types/subtypes; decouple visual 3-step combo cycling from `<1.4×` `ComboLength` lock; prioritize weapon combos over Arcana override; purge forbidden `"blessing"` & fix `"Shooting Arrow"` hints | M2 | REQ-04, Survey 1 |
| F06 | 22 Arcana Classes Skill Animations (Zero Intra-Class Repetition) | Eliminate all 87+ within-class animation repeats across ALL active skills of all 22 Arcana Classes (including new M3 Casting Time & drought-closing skills), with distinct Start→Mid→End arcs and M/F variants | M2 | REQ-05, Surveys 1 & 3 |
| F07 | Casting Time Animations (Channel Loop + Release) | Author dedicated looping channel (`loopTime: 1`) + dramatic apex release (`loopTime: 0`) Humanoid animations (M/F) per magic/physics-bending school and expose `PlayCastChannelLoop` / `PlayCastRelease` in `HeroAnimationController` | M2 | REQ-05, Surveys 1 & 2 |
| F08 | Core Stat, XP, TTK & Monster Damage Rebalance | Fix `ApplyCurveTo` (preserve gear HP/MP + sync `BaseMag`), replace discontinuous Lv.10→11 cliff & 92.4s TTK spike with smooth monotonic Lv.1→105 ARPG TTK curve, scope `RegularMonsterHitDamage=1` to Lv.1–2 parity, unify JP scaling & eliminate Phase 3–6 spillover triple-dip | M3 | REQ-12, Survey 2 |
| F09 | Loot Drop Tiers, Weapon Mastery & Blacksmith Forge Economy | Align `MonsterEquipmentDropRules.ResolveTierForLevel` with 2-level preview before `SixTierEquipmentCatalog.RequiredLevel`; cap free combat auto-enhance at `+3` (`+4..+17` via Blacksmith Forge); re-curve Forge `3.2^(T-1)` → `2.05^(T-1)` & Dust multipliers; award `CrystalDust` on Elite/Boss kills; add 3.2m `[F]` loot vacuum | M3 | REQ-12, Survey 2 |
| F10 | Real-Time Casting Time Engine & Player Cast Bar HUD | Implement pure-C# `SkillCastRules.cs` (`SkillCastSpec`, Fast Cast/DEX/Haste/Slow math, movement/pushback/interrupt rules, MP/CD deduction on completion), `PlayerCastBarHud.cs`, `SfxBus` cast SFX, `SkillVfxLayers` cast loops, role-differentiated power multipliers, fix dead `TpCost`, wire into Khar-Dûn real-time combat | M3 | REQ-11, Surveys 1 & 2 |
| F11 | Original Physics-Defying Casting Time Spells & Drought Closure | Author 8+ creative physics-defying Casting Time spells (`cro_gravity_inversion`, `cav_singularity_fold`, `hol_prism_refraction`, `ora_chrono_rewind_strike`, `esp_wormhole_ambush`, `ati_orbital_rail_prism`, `arc_antimatter_collapse`, `ter_zero_g_crystal_bloom`), close unlock droughts (+2 skills for 6-skill classes/Protagonist/Legendaries), implement functional Class Passives, generate unique 256×256 RGBA icons (0 intra-class collisions) | M3 | REQ-11, Survey 2 |
| F12 | 24+ AAA VFX Archetypes & 12+ Blender 3D VFX Meshes | Expand `SkillVfxArchetypeCatalog` from 12 → 24+ distinct archetypes (0 intra-class dupes, banned `VortexFunnel`, height `<=3.6m`); fix `build_aaa_vfx_meshes.py` path; generate 12+ sculpted AAA VFX FBXs; replace all 76 `PrimitiveType` spawns in `AetherMagicArtEffect3DController*.cs`; bind pooled 3D FBXs + existing 58 spacetime/gravity/wormhole shaders into `SkillWorldVfx.SpawnArchetypeImpact` | M3 | REQ-11, Surveys 1 & 2 |
| F13 | Modo Espaço Progression Gates, Persistence & AAA 3D Upgrade | Add story/level/warp/shield landing gates for Phases 3–6 in `SpaceFlightWorld3DController`; scale Space XP/SOB via `ProgressionBalanceCurve`; persist `_colonizedMockPlanets` in `GameSession`/`SaveRepository`; upgrade 3 low-KB enemy ships + replace 41 primitives across `OrbitalCombatRenderer`, `StarMapRenderer`, `ShipUniqueSkills`, `Hangar`, `MotherShip`; fix MotherShip stale prompts (`+0→+17`, `Convés 1·2·3·4`); eliminate `ShipUniqueSkillCatalog` 21/72 icon reuse (+51 unique icons) | M4 | REQ-07, Surveys 1, 2 & 3 |
| F14 | Secret Planet (`planet_secret_aether`) & Cosmic Map 5% Chest Minigame | Wire `planet_secret_aether` into `SpaceFlightWorld3DController` (enforcing 7-texture exterior/interior rule); implement `CosmicMapPathMinigameSystem` (5% chest trigger, 4×8 path, 5/5 pieces -> unlock persisted in Save); add playable Secret Planet sanctuary encounter unlocking `arconte_eter` | M4 | REQ-07, Survey 3 |
| F15 | Terra Nova AAA 3D Terrain, Bridges & Colony/Conquest Audit | Replace 961 raw `Cube` tiles, `Cube` bridges & whitebox primitives in `PlanetSurfaceRenderer` / `BaseBuildMode` / `MothershipLanding` / `SquadBattleController` with AAA Blender modular terrain/bridge meshes + PBR textures; add runtime `InteractableVisualGuard.VerifyRuntimeScene`; verify Conquest RTS → Base Mode → Collector harvesting loop | M4 | REQ-08, Surveys 1 & 3 |
| F16 | Aurea Nexo Persistence, VisualGuard, Dialogues & BGM | Migrate leaking static `CompletedContractIds` into per-session `GameSession`/`SaveRepository`; add runtime `InteractableVisualGuard.VerifyRuntimeScene`; upgrade 14 NPCs from `ShowToast` to `PartyDialogueBoxPanel`; add dedicated `bgm_aurea_nexo.ogg` (+ `.meta`) | M4 | REQ-09, Survey 3 |
| F17 | Dream World AAA 3D Assets, Nightmare Boss & Deck-3 Fix | Author AAA Blender assets in `Resources/DreamAssets/` (Nightmare Boss replacing bare Spheres + chests/books/stairs/Escher/doors/portals/pillars/keys/jellyfish replacing 35+ primitives); fix Beam-to-Ship `DreamWorldState.Ticket` Deck 3 override bug; fix hardcoded `step=0` attack combo; add runtime `InteractableVisualGuard.VerifyRuntimeScene`; add `bgm_dream_world.ogg` | M4 | REQ-09, Surveys 1 & 3 |
| F18 | Phase 1 (Khar-Dûn) Polish & Cleanup | Clean legacy `Chapter01KharDunSceneController` primitives; upgrade `<30KB` `Stage01Props` crystals & fallback cubes; verify 0 VisualGuard errors & 0 missing scripts in Cenario A/B/C | M5 | REQ-10, Surveys 1 & 3 |
| F19 | Phase 2 (Vael-Mora) AAA 3D Overhaul & VisualGuard | Build all 12 missing `SlotOrPrim` prefabs + AAA Sage Statue (replacing bare `Capsule`) + Temple/Margem/Abyss/Arena AAA meshes eliminating 192 `Prim()` greybox; add `IWorldInteractable` + runtime `InteractableVisualGuard.VerifyRuntimeScene` (`<24m`) | M5 | REQ-10, Survey 3 |
| F20 | Phase 2 (Vael-Mora) Boss, Reward & Combat Fixes | Fix Vael `BossUnique` (`vaelmora_glass_hydra` → `vaelmora_boss_vael`), fix double guardian drop grant, add Vael boss kill XP + `CrystalDust`, enforce `LevelGapRewardPolicy` & scaled JP on mob kills, wire Casting Time & 24+ VFX into `VaelMoraSceneRuntimeController.Combat.cs` | M5 | REQ-10, REQ-12, Surveys 2 & 3 |
| F21 | Phases 3–6 Unified Combat Engine & Balance Parity | Extract `IWorldCombatHost` + `UnifiedWorldCombatService`; wire Ferrum-IX, No-Zero, Miragem de Vidro, Selva Vyr to full `SkillDeliveryRules`, `SkillCastRules` + Player Cast Bar, `HeroAnimationController`, `SkillWorldVfx`, `AetherMagicArtEffect3DController`, `MapStatusRules` CC/DoT, `CombatFluidityEngine` Dodge/i-frames, `SkillHotbarInput` HUD click & CD sync, `EnemyRespawnRules`, `LevelGapRewardPolicy`, `ProgressionBalanceCurve` (fixing 4.3×–6.6× XP drought & spillover triple-dip), `WorldLootDropManager` SOB magnet + vacuum, translucent shader telegraphs, boss reset on death, fix Phase 1 cry spam, Miragem Lv.44→54 bridge, Phase 5/6 `BossUnique` speciesId fixes | M6 | REQ-10, REQ-12, Surveys 2 & 3 |
| F22 | Phases 3–6 Rigged/Animated Actors, AAA World Meshes, PBR Binding & Audio | Rig & animate Phase 3–6 bosses/mobs/NPCs (eliminating 0-skeleton frozen statues); replace 56 `WorldBuilder` primitives with AAA Blender meshes; build `boss_escudo_fornalha_kargos.fbx`; wire `AAAVisualMaterialUpgrader` + external PBR textures in all 4 `AssetSlotLoader`s; clamp `FerrumIXAssetSlotLoader` `26f → 23.5f` (`<24m`); add `bgm_selva_vyr.ogg` | M6 | REQ-10, Survey 3 |
| F23 | Phases 3–6 Genuine Multi-Step Interactive Enigmas | Replace all 4 trivial 1-click `[F]` puzzles with genuine interactive enigmas (Ferrum-IX Manometer Pressure Balance, No-Zero Harmonic Frequency Sequence, Miragem Causal-Inversion Glass Chess, Selva Vyr Bioluminescent Spore-Pollination Cycle) with visual feedback, hints, reset, and save persistence | M6 | REQ-10, Survey 3 |
| F24 | `GUIA_DA_BIBLIOTECA.md` Full Synchronization | Keep `GUIA_DA_BIBLIOTECA.md` 100% up-to-date with every added/modified file, asset, video, animation, VFX mesh, phase puzzle, and E2E suite | M1, M6, M7 | REQ-13, `AGENTS.md` |
| F25 | Dual-Track Opaque-Box 4-Tier E2E Verification Suite | Build requirement-driven `TEST_INFRA.md`, executable 4-tier `tools/e2e_suite/` (`~150+` tests covering Tiers 1–4 across F01–F24), and publish `TEST_READY.md` | E2E Track | Project Pattern |
| F26 | Final Milestone: 100% E2E Tiers 1–4 + Tier 5 Adversarial Hardening + Whole-Project Audit | Sequentially pass 100% of E2E Tiers 1 → 2 → 3 → 4, execute white-box Tier 5 Challenger-initiated coverage hardening until 0 gaps, and pass unscoped Whole-Project Forensic Audit | M7 | Project Pattern, REQ-13 |

---

## Milestones

| # | Name | Scope (Features) | Dependencies | Wave | Status | Sub-Orch Conv ID |
|---|---|---|---|---|---|---|
| **M1** | Foundation: 55 Base Equipment FBXs, GUID/`.meta` Hygiene, GRUPO Video & Tutorial Blur | F01, F02, F03, F04, F24 (partial) | none | Wave 1 | DONE (5/5 PASS) | `464b1b186f8f5785b527ed944a53926e` |
| **E2E** | E2E Testing Track (Opaque-Box 4-Tier Suite & `TEST_READY.md`) | F25 | none (parallel) | Wave 1 | IN_PROGRESS (`gen2`: Final Track Iter 3 Verification Wave -> `TEST_READY.md`; `118/178` passing!) | `fd295653433ade3fc92ac3e8f84eae7d` |
| **M3** | Core Combat Balance, Economy, Casting Time, Physics-Defying Spells & 24+ AAA VFX | F08, F09, F10, F11, F12 | M1 | Wave 2 | IN_PROGRESS | `c5c22d94c7664ad71b4752144a5aecdd` |
| **M4** | Modo Espaço, Secret Planet, Terra Nova, Aurea Nexo & Dream World AAA Overhaul | F13, F14, F15, F16, F17 | M1 | Wave 2 | IN_PROGRESS | `33ce053faf8d3ad50387ba1382ce9a23` |
| **M2** | Weapon Basic Attacks (≥3/type), 22 Arcana Skill Anims (0 repeats), M/F & Cast Clips | F05, F06, F07 | M1, M3 | Wave 3 | PLANNED | — |
| **M5** | Phase 1 (Khar-Dûn) Polish & Phase 2 (Vael-Mora) Complete 4-Pillar Overhaul | F18, F19, F20 | M1, M3 | Wave 3 | PLANNED | — |
| **M6** | Phases 3–6 (`Ferrum-IX`, `No-Zero`, `Miragem`, `Selva Vyr`) Complete 4-Pillar Overhaul | F21, F22, F23, F24 (merge) | M2, M3, M5 | Wave 4 | PLANNED | — |
| **M7** | Final Milestone: E2E Tiers 1–4 Pass → Tier 5 Adversarial Hardening → Whole-Project Audit | F24 (final), F26 | M1..M6, E2E (`TEST_READY.md`) | Wave 5 | PLANNED | — |

---

## Interface Contracts

### 1. M3 ↔ M2 ↔ M5 ↔ M6: Casting Time Contract (`Core/Combat/SkillCastRules.cs`)
- **Namespace:** `PlanetDiscover.Core.Combat` (pure C# 9.0, zero UnityEngine refs)
- **Types:**
  ```csharp
  public enum CastMovementMode { Full, SlowWalk35, Rooted, SuperArmorRooted }
  public enum CastStatePhase { Idle, Channeling, Releasing, Interrupted, Completed }
  public sealed class SkillCastSpec {
      public string SkillId;
      public float BaseCastSeconds;          // 0f = instant; 0.55..2.40s = cast-time
      public CastMovementMode MovementMode;
      public bool CancelOnMove;
      public bool InterruptibleByHardCc;
      public float PushbackPerHitSeconds;    // default 0.15f
      public int MaxPushbacks;               // default 2
      public string CastAnimationSchool;     // maps to M2 channel-loop + release clips
  }
  public static class SkillCastRules {
      public static SkillCastSpec ResolveSpec(string skillId, int requiredLevel, int mpCost, string deliveryKind);
      public static float ComputeEffectiveCastSeconds(CombatUnitState caster, float baseCastSeconds);
      public static bool TryAdvanceCast(ActiveCastState state, float deltaTime, bool moved, bool hardCc, bool tookHit, out CastStatePhase nextPhase);
  }
  ```
- **Invariant:** MP & Cooldowns deduct ONLY when `nextPhase == CastStatePhase.Completed` (cancelling via Dodge/Move refunds cleanly).
- **Canonical Physics-Defying Casting Time Skill IDs (frozen for M2 animation mapping & M3 implementation):**
  1. `cro_gravity_inversion` (Cronomante Estelar, 1.45s, `GravityInversionDome`)
  2. `cav_singularity_fold` (Cavaleiro do Vazio, 1.85s, `EventHorizonVortex`)
  3. `hol_prism_refraction` (Holográfico, 1.30s, `RefractivePrismBeams`)
  4. `ora_chrono_rewind_strike` (Oráculo Quântico, 1.55s, `ChronoAstrolabeRing` / `PhantomAfterimageDash`)
  5. `esp_wormhole_ambush` (Espectro de Fase, 1.10s, `WormholePortalSlash`)
  6. `ati_orbital_rail_prism` (Atirador de Fótons, 1.75s, `OrbitalStrikeReticle` / `PlasmaArcLightning`)
  7. `arc_antimatter_collapse` (Arcanista de Plasma, 2.00s, `AntimatterMicroStar`)
  8. `ter_zero_g_crystal_bloom` (Terraformador, 1.40s, `CryoCrystalShatter` / `CelestialWingAscension`)
  - *(Note: M3 adds these + drought-closing skills into `AetherChroniclesCatalog.cs` & `SkillTreeSystem.cs` BEFORE Wave 3 M2 runs, so M2 automatically enumerates 100% of active skills across all 22 Arcana Classes with 0 intra-class animation repetitions!)*

### 2. M2 ↔ M3 ↔ M5 ↔ M6: Hero Animation Contract (`HeroAnimationController` & `ArcanaClassAnimationProfileCatalog`)
- Every weapon type (`WeaponKind` + subtype) exposes `>= 3` distinct basic attack clip paths (`M/F`) via `WeaponMotionStyleCatalog` / `GunAnimationRules` + decoupled visual step counter `AttackTimingRules.NextVisualComboStep(int currentStep, int visualVariantCount = 3)` (preserving `AttackTimingRules.ComboLength(rawSpeedFactor)` for existing DPS/finisher tests!).
- Every active skill of every one of the 22 Arcana Classes resolves to a **distinct** clip within its class (0 intra-class duplicates) with `_M` / `_F` gender resolution.
- Casting Time hooks exposed by `HeroAnimationController`:
  - `void PlayCastChannelLoop(string skillId, string castSchool, bool isFemale)`
  - `void PlayCastRelease(string skillId, string castSchool, bool isFemale)`
  - `void CancelCastAnimation()`
- Every `.fbx.meta` in `Game/Assets/Resources/Animations/Hero/` MUST use `animationType: 3`, `copyAvatar: 1`, `lastHumanDescriptionAvatarSource: {fileID: 9000000, guid: 1364ced1e826453b8a663e4dabbfa05e, type: 3}`, `loopTime: 1` for stances/channel-loops, `loopTime: 0` for attacks/spells/releases.

### 3. M3 ↔ M5 ↔ M6: VFX Archetype Contract (`Core/Combat/SkillVfxArchetypeCatalog.cs`)
- `SkillVfxArchetype` expanded from 12 → **24 distinct archetypes** (`ArchetypeCount >= 24`):
  - Existing 12 preserved verbatim.
  - New 12: `GravityInversionDome`, `EventHorizonVortex`, `WormholePortalSlash`, `RefractivePrismBeams`, `AntimatterMicroStar`, `CryoCrystalShatter`, `MagmaEruptionGeyser`, `TidalWaveCrest`, `SonicResonanceRings`, `HexAegisBarrierWall`, `PhantomAfterimageDash`, `CelestialWingAscension`.
- Invariants: `0` duplicate archetypes within any single class hotbar; `VortexFunnel` permanently banned; `MaxHeight <= 3.6m` (`ToxicSporeCloud <= 1.6m`); `MaxAlpha <= 0.72`; `MaxEmission <= 3.0`; `0` `PrimitiveType` spawns in `AetherMagicArtEffect3DController*.cs` and Phase 3–6 telegraphs.

### 4. M3 ↔ M4 ↔ M5 ↔ M6: Unified Progression & Economy Contract (`ProgressionBalanceCurve`)
- All 6 planetary phases AND Space Flight use `ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(int enemyLevel, EnemyRank rank)` for HP, XP, Sovereign (`SOB`), `CrystalDustReward`, and scaled `JP = Math.Max(15, (int)Math.Round(12 + enemyLevel * 1.8 * xpMult))`.
- All planetary combat controllers enforce `LevelGapRewardPolicy` (gray mobs `>= 2` levels below hero award `0` XP/loot/SOB) and avoid JP spillover triple-dipping (`AwardExperience` spillover called ONCE per kill, never inside a per-member squad loop).
- `ApplyCurveTo(CombatUnitState)` preserves 100% of Equipment/Set/Food/Potion HP & MP bonuses and syncs `u.BaseMag = curve.BaseMag`.

### 5. M3 ↔ M6: Unified World Combat Host (`Presentation/Combat/IWorldCombatHost.cs`)
- `IWorldCombatHost` provides scene-agnostic access to hero transform/unit, `HeroAnimationController`, active enemies list, `GameSession`, `WorldLootDropManager`, ground height sampler, checkpoint pose, and HUD toast/dialogue hooks.
- `UnifiedWorldCombatService` drives full real-time combat across Phases 3–6 (`Ferrum-IX`, `No-Zero`, `Miragem de Vidro`, `Selva Vyr`) with zero copy-paste divergence.

### 6. M4 ↔ M6: Save Persistence Contract (`Backend/GameSession.cs` & `SaveRepository.cs`)
- Persist cleanly in `GameSaveSnapshot` (backward-compatible deserialization with empty defaults for older saves):
  - `List<string> ColonizedExplorationPlanetIds` (replaces unsaved `_colonizedMockPlanets`)
  - `List<string> CompletedAureaNexoContractIds` (replaces static leaking `CompletedContractIds`)
  - `int CosmicMapMinigamePiecesCollected` + `bool SecretPlanetAetherUnlocked`
  - `Dictionary<string, bool> PhaseEnigmaSolvedFlags` (persists Phase 3–6 multi-step enigma completion)

### 7. Global Visual Guard Contract (`docs/INTERACTABLE_VISUAL_GUARD.md`)
- Every `[F]` interactable in EVERY scene (`PlanetDiscover`, `Scene_MotherShip_Base`, `Scene_Hangar_360`, `Scene_AureaNexo`, `Scene_DreamWorld`, `Scene_KharDun_CenarioA/B/C`, `Scene_VaelMora`, `Scene_FerrumIX`, `Scene_NoZero`, `Scene_MiragemDeVidro`, `Scene_SelvaVyr`) must implement `IWorldInteractable` (or registered socket), have a renderable active 3D mesh/material with valid non-error shader, strict `< 24m` bounds, and call `InteractableVisualGuard.VerifyRuntimeScene` at runtime.

### 8. Pinned EditMode Test Guard List (Coordinate Explicitly — Never Break Silently!)
- `HeroZoomAndPartyVideoStageTests.cs` (MUST keep `mothership_bridge_space_bg.mp4` > 100 KB alongside `party_formation_bg.mp4`)
- `ArmorConformalFitAaaTests.cs` (DO NOT alter `_M`/`_F` bone weights when aligning the 55 base FBXs)
- `ArcanaClassAnimationsAndNeckClampTests.cs` (Humanoid `animationType: 3`, `copyAvatar: 1`, Mixamo avatar guid `1364ced1e826453b8a663e4dabbfa05e`, `loopTime` rules)
- `AttackTimingRulesTests.cs` (preserve `ComboLength(rawSpeedFactor)` and `ComboPowerMultiplier`; add separate visual step helper)
- `SkillVfxDiversityAndAntiTornadoTests.cs` (update `ArchetypeCount` assertion 12 → 24+ while preserving all anti-tornado/height/alpha/zero-dupe invariants)
- `MidEndgameProgressionBalanceTests.cs`, `KharDunCenarioBAndBalanceTests.cs`, `MonsterAttackSpeedTests.cs`, `MonsterEquipmentDropRulesTests.cs`, `BlacksmithBuybackAndMotherShipTests.cs` (update intentionally where M3 rebalances exact constants, documenting every change in handoff + tests!)

---

## Pre-Existing Out-of-Scope Defects Queued for M7 Polish (Surfaced During M1 Audit)
1. `Game/Assets/Resources/Textures/Equipment/eq_t4_hv_tita_solar_normal.png` (git `HEAD`): truncated PNG (`libpng IDAT` EOF error, decodes `0×0` in Blender) — regenerate clean tangent-space normal map matching dimensions.
2. `Game/Assets/Scripts/Presentation/UI/Item3DInspectionStage.cs`: (a) `L590` `spawnTwinPair` duplicates already-paired armor (`bot_*`/`luv_*`/`cal_*`) because it omits `EquipSlot == EquipmentSlot.Weapon`; (b) `L735–856` `BindExternalPbrMaterialsIfAvailable` applies a single flat preview material instead of delegating wearable equipment to `EquipmentPbrMaterialBinder`.
3. `Game/Assets/Scripts/Presentation/UI/PartyFormation3DStage.cs:19`: stale XML doc comment mentioning `mothership_bridge_space_bg.mp4` as primary instead of `party_formation_bg.mp4`.
4. Pre-existing `HEAD` `.meta`/postprocessor quirks: `4` `bg_clan_*.png.meta` 2-space indent anomaly, `34` `silhouette_*.png.meta` duplicate YAML key, `AAAPbrTextureImportPostprocessor.cs:80` `/PlanetaryConquest/` 2048 preservation, and `Textures/UI/HUD` vs `Hud` case-collision pair.

