# PlanetExplorer — E2E Testing Infrastructure (`TEST_INFRA.md`)

> **Authoritative Requirements:** `.agents/teamwork/ORIGINAL_REQUEST.md`  
> **Project Scope:** `PROJECT.md` (`F01`–`F24`, Interface Contracts `#1`–`#8`)  
> **Repo Rules (`AGENTS.md`):** `GUIA_DA_BIBLIOTECA.md`, `docs/INTERACTABLE_VISUAL_GUARD.md`  
> **Owner:** E2E Testing Track (`sub_orch_e2e`) — Dual Track, independent of Implementation Track

---

## 1. Test Philosophy

PlanetExplorer's E2E verification suite (`tools/e2e_suite/`) is strictly **opaque-box** and **requirement-driven**. Tests are organized around **14 user-facing Requirement Feature Areas (`A01`–`A14`)** covering 100% of `PROJECT.md § Feature Inventory` (`F01`–`F24`, 0 unassigned) — NOT mirroring internal implementation milestones or private implementation details.

### Testing Methodologies Applied
1. **Category-Partition Testing (Tier 1 — 79 tests):** Partitions each requirement area into independent user-facing contracts and asserts every deliverable across assets, metadata, media, shaders, C# Core rules, animation rigs, VFX, economy, worlds, scenes, server persistence, and build hygiene.
2. **Boundary Value Analysis & Negative Testing (Tier 2 — 73 tests):** Probes exact numerical and behavioral boundaries (`min-1`, `min`, `max`, `max+1`), null/empty/unknown/corrupt inputs, exploit/anti-cheat edges, cross-save isolation, graphics-API UV conventions (`D3D11` vs `OpenGL`), and malformed asset/media/syntax rejection.
3. **Cross-Feature Pairwise Combination Testing (Tier 3 — 18 tests):** Exercises interacting feature pairs across subsystem boundaries (e.g., Casting Time × Channel/Release Animations × 24+ VFX × Unique Icons; Weapon 3-Hit Priority × 22 Arcana Class Skills; XP Curve × 2-Level Drop Preview × `+3` Mastery Cap × Blacksmith Forge; Secret Planet GUID Fix × 7-Texture Shader × Space Flight × Cosmic Map Minigame; Dream World Ticket × MotherShip Deck Routing).
4. **Real-World Application & Campaign Workload Scenarios (Tier 4 — 8 scenarios):** Executes end-to-end multi-step release gates, full 22-class × 19-weapon showcases, Lv. 1→100 campaign/economy lifecycles, interplanetary exploration loops, 6-chapter campaign walkthroughs, worst-case boss combat stress workloads, multi-slot save/load + server persistence lifecycles, and 26-scene AAA visual audits.

### Non-Negotiable Integrity & Progressive-Testability Principles
- **Zero Cheating / Zero Tautologies:** Every test invokes real offline verification tools (`dotnet` Roslyn `csc.dll -langversion:9.0`, compiled `PlanetDiscover.Core.dll`, pure-Core EditMode NUnit runner, `node --test`, `/usr/bin/blender --background`, `ffprobe`/`ffmpeg`, stateful C# 9.0 lexer, Unity `.meta`/GUID parser). No test hardcodes `PASS`, swallows exceptions as `PASS`, or mocks away broken requirements.
- **Progressive Testability (Dual-Track Safe):** Because Implementation Milestones `M1`–`M6` execute concurrently, the C# Core harness uses reflection (`ContractResolver`) for not-yet-created M2–M6 public contracts (`SkillCastRules`, `CosmicMapPathMinigameSystem`, `AttackTimingRules.NextVisualComboStep`, new `SkillVfxArchetype` values, Phase 3–6 multi-step enigma types) so the runner **always compiles and executes cleanly (`errored == 0`)**, PASSing preserved invariants today and reporting crisp, actionable `FAIL` diagnostics for unimplemented M1–M6 requirements until Final Milestone `M7` drives all 178 tests to 100% PASS!
- **Zero Working-Tree Side Effects:** All compiled DLLs, `.rsp` files, Blender manifests, and extracted `ffmpeg` frames live strictly in ephemeral `tempfile.mkdtemp(prefix="pe_e2e_")` directories removed in `finally:` cleanup. `tools/e2e_suite/` NEVER writes into `Game/Assets/`, `BlenderSource/`, `Server/`, or `GUIA_DA_BIBLIOTECA.md`.

---

## 2. Feature Inventory & Coverage Matrix (`N = 14` Areas → `F01`–`F24`, 0 Unassigned)

| Area | Requirement Feature Area | Mapped Features | Tier 1 | Tier 2 | Tier 3 (Involved) | Tier 4 (Involved) | Primary Engines |
|---|---|---|---:|---:|---:|---:|---|
| **A01** | Asset, GUID & `.meta` Integrity | `F02` | 5 | 5 | 4 | 2 | `python_meta` |
| **A02** | Base Equipment 3D Visual Quality (55 Base + 110 `_M`/`_F`) | `F01` | 6 | 5 | 1 | 1 | `blender_batch`, `python_static` |
| **A03** | GRUPO Tab Video & Media Pipeline | `F03` | 5 | 5 | 1 | 1 | `ffprobe`, `python_meta`, `python_static` |
| **A04** | Visual Zero-Bugs, Tutorial Spotlight Blur & Global VisualGuard | `F04`, VisualGuard | 6 | 5 | 2 | 3 | `python_static` |
| **A05** | Weapon Basic Attack Combos (`>=3`/type, M/F, Arbitration) | `F05` | 6 | 5 | 1 | 1 | `csharp_core_e2e`, `python_static`, `blender_batch` |
| **A06** | 22 Arcana Classes Skill Animations & Cast Channel/Release Clips | `F06`, `F07` | 5 | 5 | 2 | 1 | `csharp_core_e2e`, `python_meta`, `python_static` |
| **A07** | Real-Time Casting Time Engine & Physics-Defying Spells | `F10`, `F11` | 6 | 5 | 4 | 2 | `csharp_core_e2e`, `python_static` |
| **A08** | 24+ AAA VFX Archetypes, 3D VFX Meshes & Skill Icons | `F12`, `F11` icons | 6 | 5 | 2 | 2 | `csharp_core_e2e`, `blender_batch`, `python_static` |
| **A09** | Core Stats, XP Curve, TTK, Monster Damage, Loot & Forge Economy | `F08`, `F09` | 6 | 6 | 4 | 3 | `csharp_core_e2e`, `python_static` |
| **A10** | Modo Espaço, MotherShip, Hangar 360° & Secret Planet | `F13`, `F14` | 6 | 6 | 5 | 2 | `csharp_core_e2e`, `python_static`, `blender_batch` |
| **A11** | Terra Nova, Aurea Nexo & Dream World Hubs & Side Modes | `F15`, `F16`, `F17` | 5 | 5 | 3 | 3 | `csharp_core_e2e`, `python_static`, `blender_batch`, `ffprobe` |
| **A12** | Phase 1 (Khar-Dûn) & Phase 2 (Vael-Mora) World & Boss Integrity | `F18`, `F19`, `F20` | 6 | 5 | 2 | 3 | `csharp_core_e2e`, `python_static`, `blender_batch` |
| **A13** | Phases 3–6 (`Ferrum-IX`, `No-Zero`, `Miragem`, `Selva Vyr`) Parity, Rigs & Enigmas | `F21`, `F22`, `F23` | 6 | 6 | 5 | 5 | `csharp_core_e2e`, `python_static`, `blender_batch`, `ffprobe` |
| **A14** | Build Compilation (C# 9.0), Pure-Core EditMode, Online Server & `GUIA_DA_BIBLIOTECA.md` | `F24` | 5 | 5 | 1 | 2 | `csharp_core_e2e`, `csharp_editmode`, `node_server`, `python_static` |
| **TOTAL** | **All 14 Areas (`F01`–`F24`, 24/24 covered, 0 unassigned)** | **`F01`–`F24`** | **79** | **73** | **18** | **8** | **178 Executable Tests** |

---

## 3. Coverage Thresholds (`N = 14` Feature Areas)

| Tier | Required Formula | Minimum Required | Implemented Target | Margin |
|---|---|---:|---:|---:|
| **Tier 1 (Feature Coverage)** | `>= 5 * N` (`>= 5` per area) | `70` | **79** (`5–6`/area) | `+9` |
| **Tier 2 (Boundary & Negative)** | `>= 5 * N` (`>= 5` per area) | `70` | **73** (`5–6`/area) | `+3` |
| **Tier 3 (Pairwise Combinations)** | `>= N` | `14` | **18** | `+4` |
| **Tier 4 (Real-World Scenarios)** | `>= max(5, N // 2)` | `7` | **8** | `+1` |
| **Grand Total** | **`>= 161`** | **`161`** | **178** | **`+17`** |

---

## 4. Test Architecture

### 4.1 Canonical Runner Command & CLI Contract
```bash
python3 tools/e2e_suite/run_e2e.py \
  --tier <1|2|3|4|all> \
  [--json <path/to/report.json>] \
  [--md <path/to/report.md>] \
  [--filter <substring>] \
  [--skip-blender]
```

### 4.2 Strict Exit Code Semantics
| Exit Code | Meaning | Condition |
|---:|---|---|
| **`0`** | **100% PASS (Release-Ready)** | `total > 0 and failed == 0 and errored == 0 and skipped == 0` |
| **`1`** | **Requirement Failure (Clean Progressive Run)** | `failed > 0 and errored == 0` |
| **`2`** | **Harness / Compilation / Toolchain Error or Empty Selection** | `errored > 0 or total == 0` (or invalid CLI arguments) |
| **`3`** | **Partial Pass With Skipped Tests** | `total > 0 and failed == 0 and errored == 0 and skipped > 0` (e.g., `--skip-blender` dev loop — NEVER allowed to fake exit `0`!) |

### 4.3 Seven Offline Execution Engines (Verified in This Linux VM)
1. **`csharp_core_e2e` (`engines/csharp_engine.py` + `csharp_harness/*.cs`)**:
   - Compiles `Game/Assets/Scripts/Core/**/*.cs` (`265+` files, `noEngineReferences: true`) **once per run** into `<tmp>/PlanetDiscover.Core.dll` via `/usr/lib/dotnet/dotnet /usr/lib/dotnet/sdk/8.0.134/Roslyn/bincore/csc.dll -nologo -target:library -langversion:9.0 -nullable:disable -nowarn:1701,1702,0169,0414,0649` against `/usr/lib/dotnet/packs/Microsoft.NETCore.App.Ref/8.0.34/ref/net8.0/*.dll`.
   - Dynamically globs and compiles all `tools/e2e_suite/csharp_harness/*.cs` into `<tmp>/E2EHarness.dll` + `net8.0` (`8.0.34`) `.runtimeconfig.json`, discovers all `IE2ETestModule` classes via reflection, executes live tests against `PlanetDiscover.Core.dll`, and returns structured JSON.
   - Uses `ContractResolver` (`Assembly.GetType`/`GetMethod`/`Enum.TryParse`) for M2–M6 target contracts (`SkillCastRules`, `CosmicMapPathMinigameSystem`, `AttackTimingRules.NextVisualComboStep`, new `SkillVfxArchetype` members, Phase 3–6 multi-step enigmas) so unimplemented milestones return crisp `FAIL` diagnostics with zero compile errors.
   - *Reconciled Assembly Note:* `WeaponMotionStyleCatalog`, `GunAnimationRules`, `SkillDeliveryRules`, `ApplyCurveTo`, and `SaveRepository` currently reside in `Presentation/` or `Backend/` (not `Core/`); tests inspect them via `python_static` (with reflection fallback in `Core` if M2/M3 migrates pure helpers). When checking Tier 6 Blacksmith Forge costs, select a T6 weapon across `ItemCatalog.All` (including hero-bound uniques) because non-hero-bound T6 drops currently exclude weapons.
2. **`csharp_editmode` (`csharp_harness/HarnessCommon.cs` `NUnitShim` + `EditModeRunner`)**:
   - Auto-discovers all pure-Core EditMode test files under `Game/Assets/Tests/EditMode/**/*.cs` (excluding files referencing `UnityEngine`, `UnityEditor`, `PlanetDiscover.Presentation`, `PlanetDiscover.Backend`, `PlanetDiscover.VaelMora`, `PlanetDiscover.Editor` — currently **33 files / 241 `[Test]` methods**).
   - Provides a standalone C# 9.0 `NUnit.Framework` shim with **element-wise `IEnumerable`/array equality in `Assert.AreEqual`** (required by `SquadBattleRulesTests.cs:43`) and full `[Test]`/`[TestCase]`/`[SetUp]`/`[TearDown]`/`[OneTimeSetUp]`/`[OneTimeTearDown]` lifecycle, plus `Assert`, `Is`, `Does`, `StringAssert`, `CollectionAssert`, `Assume`.
   - Transparently reports every failing EditMode test (including the 2 genuine pre-existing failures in `EnemyCrowdSteeringTests` & `UniqueHeroClassCatalogTests` until fixed).
3. **`blender_batch` (`engines/blender_engine.py` + `engines/blender_inspector.py`)**:
   - Collects all `.fbx` targets needed by selected tests into one `<tmp>/blender_manifest.json` and launches **ONE single** `/usr/bin/blender --background --python tools/e2e_suite/engines/blender_inspector.py -- --manifest <in> --out <out>` call with `sys.path.append('/usr/lib/python3/dist-packages')` (`PIL`, `numpy`) and `scene.cycles.use_denoising = False` safety.
   - Supports 3 manifest modes for speed (`~45–55s` full 213-FBX audit):
     - `full`: Equipment (55 base + `_M`/`_F` sample), VFX, Enemy Ships, Secret Planet, Kargos Shield, DreamAssets, Vael-Mora new FBXs (`meshes, armatures, bone_names, vertex_groups, verts, faces, tris, open_edges, non_manifold, zero_area_faces, nan_verts, loose_islands, uv_layers, materials, cameras, lights, bbox, sym_ratio, center_gap_ratio`).
     - `anim`: Phase 3–6 Actors (`{Bosses,Monsters,NPCs}/*.fbx`) and authored Hero weapon/skill/cast FBXs (`armatures, bone_count, bone_names, meshes, verts, materials, bbox, action_count, action_frame_span, action_has_motion`).
     - `light`: Phase 3–6 static props/architecture/flora/tech (`meshes, verts, tris, materials, bbox, cameras, lights`).
   - *Reconciled Geometry Rules:*
     - Paired glove/boot detection (`luv_*`, `bot_*`) MUST check **X-span width (`0.42m <= width < 1.20m`)**, **L/R symmetry ratio (`>= 0.95`)**, AND **center-gap density (`|x| < max(0.015, 0.04*width)` `<= 3%` of verts)** — because single centered glove `luv_t2_md_vanguarda.fbx` false-passes naive `x_neg > 0 && x_pos > 0`!
     - VFX meshes legitimately carry `0` FBX material slots (shader-bound at runtime) and `uv_layers >= 1`; `planet_secret_aether.fbx` legitimately has split-face boundary edges (`29,828`).
4. **`ffprobe` (`engines/asset_media_engine.py`)**:
   - Executes `/usr/bin/ffprobe -v error -print_format json -show_format -show_streams`, `/usr/bin/ffmpeg -v error -t 1 -i <mp4> -f null -` bitstream integrity checks, 3-frame luminance/motion probes (deleted from `<tmp>`), and MP4 `moov`-before-`mdat` (`+faststart`) checks for videos and Vorbis `.ogg` BGMs.
5. **`python_meta` (`engines/asset_media_engine.py`)**:
   - Single cached walk of `Game/Assets/` checking GUID collisions, missing file/dir `.meta`, orphan `.meta`, `folderAsset: yes` segregation, `EditorBuildSettings.asset` 26 enabled scenes, `.unity` local script GUID resolution, and Unity 6 Hero animation `.fbx.meta` rules.
   - *Reconciled Unity 6 Schema Rule:* Unity `6000.7.1f1` (`d6f3d73be958`, `ModelImporter serializedVersion: 24300`) serializes `CopyFromOther` as **`avatarSetup: 2`** (NOT legacy `copyAvatar: 1`, which is absent in `283/283` Hero `.fbx.meta` files!). Validators enforce `animationType: 3` across ALL `Animations/Hero/*.fbx.meta`, and enforce (`avatarSetup: 2` OR legacy `copyAvatar: 1`) + `guid: 1364ced1e826453b8a663e4dabbfa05e` + strict `loopTime` (`1` stances/channels, `0` attacks/spells/releases) across all `ClassAnim_*` and newly authored M2 clips!
6. **`python_static` (`engines/asset_media_engine.py`)**:
   - Includes the verified **stateful character-by-character C# lexer** (tracking nested `{...}` inside interpolated strings `$"..."`/`$@"..."`, stripping comments/strings while preserving line numbers, directly detecting `"""` raw string literals) enforcing all **17 banned C# 10+ syntax rules** across `1,253+` `.cs` files (`0` false positives verified!).
   - Checks `.asmdef` JSON/DAG invariants, PNG IHDR dimensions & MD5 collisions, Tutorial Blur shader/coach/overlay contracts, VisualGuard runtime coverage & `< 24m` (`<= 23.5f`) clamps across all 26 scenes, Presentation/Backend persistence & combat parity contracts, and `GUIA_DA_BIBLIOTECA.md` semantic synchronization.
7. **`node_server` (`engines/asset_media_engine.py`)**:
   - Runs `node --test Server/tests/*.test.mjs` (full 61+ suite and targeted security/anti-exploit suites), parsing TAP trailer (`# tests`, `# pass`, `# fail`, `# cancelled`, `# skipped`) and exit code.

### 4.4 Directory Layout & Plugin Auto-Discovery
```
tools/e2e_suite/
├── run_e2e.py                      # Master CLI runner, auto-discovery, JSON/MD reporter, exit codes 0/1/2/3
├── e2e_models.py                   # TestSpec, TestResult, RunContext, SuiteRegistry
├── engines/
│   ├── asset_media_engine.py       # python_meta, python_static (17-rule C# 9.0 lexer), ffprobe/ffmpeg, node_server
│   ├── blender_engine.py           # Single-process Blender batch orchestrator & cache
│   ├── blender_inspector.py        # Blender 4.0.2 headless FBX geometry/symmetry/rig/action inspector
│   └── csharp_engine.py            # Roslyn Core builder, C# harness compiler/runner, Pure-Core EditMode runner
├── csharp_harness/
│   ├── HarnessCommon.cs            # Program entry, IE2ETestModule discovery, ContractResolver, NUnitShim & EditModeRunner
│   ├── Tier1CoreTests.cs           # Tier 1 C# Core opaque-box E2E tests
│   ├── Tier2BoundaryTests.cs       # Tier 2 C# Core BVA & negative tests
│   ├── Tier3PairwiseTests.cs       # Tier 3 C# Core cross-feature pairwise tests
│   └── Tier4ScenarioTests.cs       # Tier 4 C# Core campaign/combat/economy workload simulations
└── tiers/
    ├── tier1_features.py           # 79 Tier 1 tests (T1-A01-01 .. T1-A14-05)
    ├── tier2_boundaries.py         # 73 Tier 2 tests (T2-A01-01 .. T2-A14-05)
    ├── tier3_pairwise.py           # 18 Tier 3 tests (T3-PW-01 .. T3-PW-18)
    └── tier4_scenarios.py          #  8 Tier 4 scenarios (T4-SC-01 .. T4-SC-08)
```

### 4.5 JSON & Markdown Report Schemas
- **JSON (`--json <path>`)**: `schema_version`, `timestamp_utc`, `repo_head`, `tier_arg`, `filter`, `skip_blender`, `duration_seconds`, `exit_code`, `summary` (`total`, `passed`, `failed`, `errored`, `skipped`, `by_tier`, `by_area`, `by_engine`), and `tests[]` (`id`, `tier`, `area`, `features`, `engine`, `name`, `progressive_expectation`, `status`, `duration_ms`, `message`, `evidence`).
- **Markdown (`--md <path>`)**: Executive scorecard table, per-Tier / per-Area / per-Engine breakdowns, and full test-by-test status & diagnostic table.

---

## 5. Real-World Application & Campaign Workload Scenarios (Tier 4 — 8 Scenarios)

| ID | Areas | Features | Scenario Description & Acceptance Criteria |
|---|---|---|---|
| `T4-SC-01` | A01–A04, A14 | F01–F04, F24 | **Unity Windows Build Pre-Flight & Zero-Drift Release Gate:** Full `.meta`/GUID hygiene (0 collisions/missing/orphans), 26 valid scenes, 55 aligned multi-slot PBR base equipment FBXs, valid H.264 `party_formation_bg.mp4` + `mothership_bridge_space_bg.mp4`, TUT-1..5 clean, 0 C# 10+ syntax, 0-error Core C# 9.0 build, synced `GUIA_DA_BIBLIOTECA.md`. |
| `T4-SC-02` | A05–A08 | F05–F07, F10–F12 | **Full 22-Class × 19-Weapon Combat Showcase & Physics-Defying Cast Rotation:** Cycles all 19 weapon categories through 3-hit basic combos at `1.0x`/`1.4x`/`1.9x` (M & F) and executes all active skills across all 22 Arcana Classes (incl. all 8 physics-defying cast ultimates: channel loop → pushback → apex release → 24+ pooled 3D VFX + unique icon), asserting 0 missing assets, 0 intra-class repeats, 0 primitive/tornado VFX. |
| `T4-SC-03` | A09, A12, A13 | F08, F09, F20, F21 | **Full Lv. 1 → Lv. 100 Hero Progression, TTK, Loot & Forge Economy Lifecycle:** Simulates progression across Lv. 1→10→18→28→40→58→72→95→100 verifying monotonic HP/DEF/XP (0 Lv. 10→11 cliff), smooth ARPG TTK across Bands 1–4, preserved gear HP/MP/`BaseMag`, gray-mob `LevelGapRewardPolicy`, 2-level preview drop tiers, `+3` auto-enhance cap transitioning into re-curved Blacksmith `+4..+11` funded by SOB + `CrystalDust`, and Miragem Lv. 44→54 bridge. |
| `T4-SC-04` | A01, A04, A10, A11 | F02, F04, F13–F17 | **Complete Cosmic Exploration Loop:** MotherShip (`+0→+17`, `Convés 1·2·3·4`) → Hangar 360° (72 unique ship skill icons) → AAA enemy ships & scaled Space XP → Terra Nova RTS conquest → AAA-mesh Base Mode → Aurea Nexo persisted contracts/dialogues/`bgm_aurea_nexo.ogg` → AAA Dream World (sculpted Nightmare Boss + `bgm_dream_world.ogg`) & Deck-1 Beam-to-Ship fix → 5% Cosmic Map Path Minigame 5/5 pieces → unlock `planet_secret_aether` (7 shared textures, unique GUIDs) & `arconte_eter`. |
| `T4-SC-05` | A09, A12, A13 | F18–F23 | **Sequential 6-Chapter Planetary Campaign Walkthrough:** Full Fragments 1/7→6/7 loop across Khar-Dûn (4-Pillar puzzle & Crab Boss) → Vael-Mora (Temple, 3 Guardians, Serpent Tribunal, Acid Abyss, Vael Boss dropping `boss_ampulheta_vael` + XP/Dust) → Ferrum-IX (Pressure Enigma, Third Way, rigged Kargos + `boss_escudo_fornalha_kargos.fbx`) → No-Zero (Harmonic Enigma, Sentinela) → Miragem (Causal Chess Enigma, Parasita) → Selva Vyr (Pollination Enigma, Alquimista, `bgm_selva_vyr.ogg`). |
| `T4-SC-06` | A07, A09, A13 | F08, F10, F11, F21 | **High-Pressure Boss Combat Stress Workload:** Cast `arc_antimatter_collapse` (2.0s), eat 4 hits (pushback caps at `2×0.15s`), dodge-cancel mid-cast (0 MP/CD lost), recast under Haste (faster completion, MP/CD deducted strictly on `Completed`), test hard-CC interrupt, status DoTs/CCs, and death-rewind boss/telegraph reset. |
| `T4-SC-07` | A10, A11, A13, A14 | F13, F14, F16, F23, F24 | **Multi-Slot Save/Load Isolation, Legacy v6 Migration & Online Server Persistence:** Verifies Slot 1 persists colonized exploration planets, Aurea Nexo contracts, Cosmic Map pieces + Secret Planet unlock, and Phase 3–6 enigmas; Slot 2 stays isolated with 0 static leakage; legacy v6 JSON defaults cleanly; `Server/tests/*.test.mjs` passes 100% (`>= 61` tests). |
| `T4-SC-08` | A04, A08, A11, A12, A13 | F04, F12, F15, F17, F19, F22 | **Zero-Visual-Bugs & Zero-Greybox Scene-Wide AAA Audit (All 26 Build Scenes):** Verifies global `InteractableVisualGuard` (`< 24m`), `0` `PrimitiveType` VFX spawns, `0` cylinder telegraphs, `0` primitive architectural/boss placeholders in Terra Nova/Dream World/Vael-Mora/Phases 3–6, rigged animated Phase 3–6 actors, and external PBR texture binding. |

---

## 6. Authoritative Test Catalog Reference (`178` Tests Across Tiers 1–4)

The full 178-test specification table (every `Test ID`, `Area`, `Features`, `Engine`, opaque-box criterion, and `Progressive Status`) is frozen in `.agents/teamwork/sub_orch_e2e/spec_0_matrix/handoff.md` with the following reconciled ground-truth overrides enforced across all implementations:
1. **Unity 6 Hero Animation `.fbx.meta` (`T1-A05-02`, `T1-A06-04`, `T2-A06-03`, `T2-A06-04`, `T3-PW-05`):** Assert `animationType: 3` across all `Animations/Hero/*.fbx.meta`, and assert (`avatarSetup: 2` OR legacy `copyAvatar: 1`) + `guid: 1364ced1e826453b8a663e4dabbfa05e` + strict `loopTime` (`1` stances/channels, `0` combos/spells/releases) across `ClassAnim_*` and newly authored M2 clips.
2. **Paired Glove/Boot Geometry (`T1-A02-04`, `T2-A02-02`):** Verify pairedness via X-span (`0.42m <= span_x < 1.20m`), L/R vertex symmetry (`>= 0.95`), AND center-gap vertex density (`<= 3%`), catching single centered `luv_t2_md_vanguarda.fbx`.
3. **VFX & Planet Mesh Rules (`T1-A08-03`, `T2-A08-03`, `T1-A10-06`):** VFX FBXs require `verts > 0`, `tris > 0`, `uv_layers >= 1` (0 FBX material slots allowed); `planet_secret_aether.fbx` allows split-face boundary edges (`non_manifold == 0`).
4. **Pure-Core EditMode Transparency (`T1-A14-03`):** Executes all 33+ pure-Core EditMode suites (`>= 241` `[Test]` methods) via `NUnitShim` with element-wise `IEnumerable` array comparison in `Assert.AreEqual`, reporting all failures truthfully (including the 2 pre-existing repo failures until fixed).
5. **C# 9.0 Syntax Gate (`T1-A14-02`):** Uses the verified stateful character-by-character C# lexer + 17 C# 10+ ban rules across `Game/Assets/Scripts/**/*.cs`, `Game/Assets/Tests/**/*.cs`, and `tools/e2e_suite/csharp_harness/*.cs` (`0` false positives verified across `1,253` files).
