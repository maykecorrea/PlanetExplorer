using System;
using System.IO;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.World;
using PlanetDiscover.Editor;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Verificação GPU 1920×1080 do Fix Definitivo de Movimento dos Heróis v2 (Canonical T-Pose)
    /// e Fim Total do T-Pose em TODOS os Inimigos & NPCs (Khar-Dûn A/C, Arenas A/C e Nave-Mãe Deck 2).
    /// SEM compilar .exe!
    /// </summary>
    public static class TPoseAndMotionFixVerificationRunner
    {
        private const string OutputDir =
            @"C:\Users\mayke\.gemini\antigravity\brain\81ef08f8-7b39-455b-b354-16ca88575e24\all_phases_verify\tpose_and_motion_fix";

        public static void RunBatch()
        {
            Directory.CreateDirectory(OutputDir);
            var sb = new StringBuilder();
            int passed = 0;
            int failed = 0;

            void Check(string name, bool ok, string detail)
            {
                if (ok) passed++;
                else failed++;
                string line = $"{(ok ? "[PASS]" : "[FAIL]")} {name}: {detail}";
                sb.AppendLine(line);
                Debug.Log("[TPoseFixVerify] " + line);
            }

            try
            {
                // 1. Verifica que os 9 rigs canônicos já importados permanecem Humanoid válidos (sem reimport pesado)
                string[] all9 =
                {
                    "Models/Characters/Hero_Male_Base",
                    "Models/Characters/Hero_Female_Base",
                    "Models/KharDun/khardun_scout_weak",
                    "Models/KharDun/khardun_scout_strong",
                    "Models/KharDun/monster_colosso_pedra_general",
                    "Models/KharDun/cavern_stone_monster",
                    "Models/KharDun/npc_koor_dwarf_merchant",
                    "Models/KharDun/npc_koor_miner_a",
                    "Models/KharDun/npc_koor_scavenger_b",
                };
                foreach (string res in all9)
                {
                    var prefab = Resources.Load<GameObject>(res);
                    var anim = prefab != null ? prefab.GetComponentInChildren<Animator>(true) : null;
                    bool ok = anim != null && anim.avatar != null && anim.avatar.isHuman && anim.avatar.isValid;
                    Check($"RigHumanoid_{Path.GetFileName(res)}", ok,
                        ok ? anim.avatar.name : (prefab == null ? "missing prefab" : "invalid avatar"));
                }

                // 2. Shot 01 & 02 & 03: Scene_KharDun_CenarioA — Male Idle, Female Idle, Male Running Mid-Stride!
                EditorSceneManager.OpenScene("Assets/Scenes/Scene_KharDun_CenarioA.unity", OpenSceneMode.Single);
                var kharCtrl = UnityEngine.Object.FindFirstObjectByType<KharDunSceneRuntimeController>();
                Check("KharDunA_ControllerFound", kharCtrl != null, kharCtrl != null ? kharCtrl.name : "null");
                if (kharCtrl != null)
                {
                    var session = new GameSession(2026);
                    session.Journey.HeroCreated = true;
                    session.Journey.HeroIsFemale = false;
                    GameSettingsManager.SetActiveCharacterProfileOverride(null);
                    GameSettingsManager.SetHeroGender(HeroProtagonistGender.Male);

                    kharCtrl.InitializeRuntime(session, createHudAndModals: false);
                    kharCtrl.SimulateMovementStep(Vector2.zero, 0.35f, false);
                    kharCtrl.SimulateMovementStep(Vector2.zero, 0.35f, false);
                    Physics.SyncTransforms();

                    var cam = kharCtrl.TacticalCamera ?? Camera.main;
                    var hero = kharCtrl.HeroTransform;
                    if (cam != null && hero != null)
                    {
                        Vector3 look = hero.position + Vector3.up * 0.95f;
                        cam.transform.position = hero.position + hero.forward * 2.9f + hero.right * 0.55f + Vector3.up * 1.25f;
                        cam.transform.LookAt(look, Vector3.up);
                        CaptureCameraPng(cam, Path.Combine(OutputDir, "01_male_v2_idle_natural.png"));
                    }
                    Check("MaleV2_IdleGrounding", Mathf.Abs(kharCtrl.CurrentHeroGroundDelta) < 0.05f,
                        $"delta={kharCtrl.CurrentHeroGroundDelta:F4}m");

                    // Corrida real mid-stride (1.0s — direção livre para leste/norte sem bater na parede)
                    Vector3 p0 = hero != null ? hero.position : Vector3.zero;
                    for (int i = 0; i < 16; i++)
                        kharCtrl.SimulateMovementStep(new Vector2(1f, 0.35f), 0.05f, false);
                    Physics.SyncTransforms();
                    float moved = hero != null ? Vector2.Distance(new Vector2(p0.x, p0.z), new Vector2(hero.position.x, hero.position.z)) : 0f;
                    var wpnCtrl = hero != null ? hero.GetComponent<CharacterWeaponAttachmentController>() : null;
                    var hAnim = hero != null ? hero.GetComponent<HeroAnimationController>() : null;
                    var rhBone = kharCtrl.HeroAnimator?.UnityAnimator != null
                        ? kharCtrl.HeroAnimator.UnityAnimator.GetBoneTransform(HumanBodyBones.RightHand)
                        : null;
                    float wpnHandDist = (wpnCtrl?.RightHandWeapon != null && rhBone != null)
                        ? Vector3.Distance(wpnCtrl.RightHandWeapon.transform.position, rhBone.position) : -1f;
                    Check("MaleV2_RunningDisplacement", moved > 4.0f && wpnHandDist < 0.25f,
                        $"moved={moved:F2}m, delta={kharCtrl.CurrentHeroGroundDelta:F4}m, state={hAnim?.CurrentState}, clip={hAnim?.CurrentClipName}, wpnHandDist={wpnHandDist:F3}m");

                    if (cam != null && hero != null)
                    {
                        Vector3 look = hero.position + Vector3.up * 0.95f;
                        cam.transform.position = hero.position + hero.forward * 2.4f + hero.right * 2.1f + Vector3.up * 1.55f;
                        cam.transform.LookAt(look, Vector3.up);
                        CaptureCameraPng(cam, Path.Combine(OutputDir, "03_male_v2_running_midstride.png"));
                    }

                    // Female Idle natural
                    session.Journey.HeroIsFemale = true;
                    GameSettingsManager.SetHeroGender(HeroProtagonistGender.Female);
                    kharCtrl.RespawnHeroAtDefaultSpawn();
                    kharCtrl.SimulateMovementStep(Vector2.zero, 0.35f, false);
                    kharCtrl.SimulateMovementStep(Vector2.zero, 0.35f, false);
                    Physics.SyncTransforms();
                    hero = kharCtrl.HeroTransform;
                    if (cam != null && hero != null)
                    {
                        Vector3 look = hero.position + Vector3.up * 0.90f;
                        cam.transform.position = hero.position + hero.forward * 2.8f + hero.right * 0.50f + Vector3.up * 1.22f;
                        cam.transform.LookAt(look, Vector3.up);
                        CaptureCameraPng(cam, Path.Combine(OutputDir, "02_female_v2_idle_natural.png"));
                    }
                    Check("FemaleV2_IdleGrounding", Mathf.Abs(kharCtrl.CurrentHeroGroundDelta) < 0.05f,
                        $"delta={kharCtrl.CurrentHeroGroundDelta:F4}m");
                    DisposeAllHeroAnimators();
                }

                // 3. Shot 04: Arena A — Female v2 + 3 Scouts VIVOS (ZERO T-Pose!)
                EditorSceneManager.OpenScene("Assets/Scenes/Scene_Arena_KharDun_CenarioA.unity", OpenSceneMode.Single);
                var arenaA = UnityEngine.Object.FindFirstObjectByType<ParallelCombatArenaController>();
                if (arenaA != null)
                {
                    var s = new GameSession(2026);
                    s.Journey.HeroCreated = true;
                    s.Journey.HeroIsFemale = true;
                    GameSettingsManager.SetHeroGender(HeroProtagonistGender.Female);
                    arenaA.InitializeArenaRuntime(s, createHud: false);
                    arenaA.SimulateArenaMovementStep(Vector2.zero, 0.25f, false);
                    Physics.SyncTransforms();

                    var cam = arenaA.ArenaCamera ?? Camera.main;
                    if (cam != null && arenaA.LeaderTransform != null)
                    {
                        Vector3 lp = arenaA.LeaderTransform.position;
                        cam.transform.position = lp + new Vector3(-5.8f, 4.6f, -6.5f);
                        cam.transform.LookAt(lp + new Vector3(0f, 1.1f, 5.2f), Vector3.up);
                        CaptureCameraPng(cam, Path.Combine(OutputDir, "04_arenaA_scouts_alive_no_tpose.png"));
                    }
                    Check("ArenaA_ScoutsAlive", arenaA.AliveEnemyCount == 3, $"enemies={arenaA.AliveEnemyCount}");
                    DisposeAllHeroAnimators();
                }

                // 4. Shot 05: Arena C — Male v2 + Valerius Korr + 2 Stone Generals VIVOS (ZERO T-Pose!)
                EditorSceneManager.OpenScene("Assets/Scenes/Scene_Arena_KharDun_CenarioC.unity", OpenSceneMode.Single);
                var arenaC = UnityEngine.Object.FindFirstObjectByType<ParallelCombatArenaController>();
                if (arenaC != null)
                {
                    var s = new GameSession(2026);
                    s.Journey.HeroCreated = true;
                    s.Journey.HeroIsFemale = false;
                    GameSettingsManager.SetHeroGender(HeroProtagonistGender.Male);
                    arenaC.InitializeArenaRuntime(s, createHud: false);
                    arenaC.SimulateArenaMovementStep(Vector2.zero, 0.25f, false);
                    Physics.SyncTransforms();

                    var cam = arenaC.ArenaCamera ?? Camera.main;
                    if (cam != null && arenaC.LeaderTransform != null)
                    {
                        Vector3 lp = arenaC.LeaderTransform.position;
                        cam.transform.position = lp + new Vector3(-6.2f, 5.0f, -7.2f);
                        cam.transform.LookAt(lp + new Vector3(0.5f, 1.3f, 5.8f), Vector3.up);
                        CaptureCameraPng(cam, Path.Combine(OutputDir, "05_arenaC_korr_generals_no_tpose.png"));
                    }
                    Check("ArenaC_PartyAndGeneralsAlive", arenaC.PartyActorCount >= 2 && arenaC.AliveEnemyCount >= 2,
                        $"party={arenaC.PartyActorCount}, enemies={arenaC.AliveEnemyCount}");
                    DisposeAllHeroAnimators();
                }

                // 5. Shot 06: MotherShip Deck 2 — O Anão Mercador vivo + Male v2 andando limpo (ZERO T-Pose!)
                EditorSceneManager.OpenScene("Assets/Scenes/Scene_MotherShip_Base.unity", OpenSceneMode.Single);
                var shipCtrl = UnityEngine.Object.FindFirstObjectByType<MotherShipInteriorRuntimeController>();
                if (shipCtrl != null)
                {
                    var s = new GameSession(2026);
                    s.Journey.HeroCreated = true;
                    s.Journey.HeroIsFemale = false;
                    s.CenarioCBossDilemma.KorrCityAbandoned = false;
                    s.ReconcileDwarfRescueStateForMotherShip();
                    GameSettingsManager.SetHeroGender(HeroProtagonistGender.Male);
                    shipCtrl.InitializeMotherShipRuntime(s, createHud: false);
                    shipCtrl.SwitchToDeck(MotherShipDeckLevel.Level2_EngineRoom);
                    for (int i = 0; i < 12; i++)
                        shipCtrl.SimulateMotherShipMovementStep(new Vector2(0f, 1f), 0.05f, false);
                    Physics.SyncTransforms();

                    var dwarf = GameObject.Find("Socket_L2_DwarfNpc3D_Model3D");
                    bool dwarfAnimated = dwarf != null && dwarf.GetComponent<HeroAnimationController>() != null;
                    Check("MotherShip_DwarfAnimated", dwarfAnimated, dwarf != null ? dwarf.name : "null");
                    CaptureCameraPng(shipCtrl.ShipCamera, Path.Combine(OutputDir, "06_mothership_deck2_dwarf_and_hero_no_tpose.png"));
                    DisposeAllHeroAnimators();
                }

                sb.AppendLine();
                sb.AppendLine($"SUMMARY: {passed} PASSED / {failed} FAILED");
            }
            catch (Exception ex)
            {
                failed++;
                sb.AppendLine($"[EXCEPTION] {ex}");
                Debug.LogException(ex);
            }
            finally
            {
                DisposeAllHeroAnimators();
                GameSettingsManager.SetHeroGender(HeroProtagonistGender.Male);
                File.WriteAllText(Path.Combine(OutputDir, "telemetry_tpose_fix.txt"), sb.ToString());
            }

            if (Application.isBatchMode)
                EditorApplication.Exit(failed == 0 ? 0 : 1);
        }

        private static void DisposeAllHeroAnimators()
        {
            var ctrls = UnityEngine.Object.FindObjectsByType<HeroAnimationController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var c in ctrls)
                if (c != null) c.DisposeGraphForBatch();
        }

        private static void CaptureCameraPng(Camera cam, string outputPath)
        {
            if (cam == null) return;
            var desc = new RenderTextureDescriptor(1920, 1080, RenderTextureFormat.ARGB32, 24) { sRGB = true, msaaSamples = 1 };
            var rt = new RenderTexture(desc);
            rt.Create();
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
            File.WriteAllBytes(outputPath, tex.EncodeToPNG());
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }
    }
}
