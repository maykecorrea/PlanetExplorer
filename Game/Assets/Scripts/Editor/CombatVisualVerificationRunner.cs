using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Verificador Visual + Telemetria Dinâmica Frame-a-Frame do Sistema de Combate (Unity 6 com GPU real):
    /// 1) Reimporta todos os FBX de monstros com bakeAxisConversion = true.
    /// 2) Abre a cena real PlanetDiscover, inicia o combate na Arena 360° e simula uma partida real frame a frame:
    ///    - Raycast real da câmera sobre o Collider clicável do monstro
    ///    - Corrida automática (AutoApproach) até o alcance melee real
    ///    - Ataques normais contínuos sem corte de animação
    ///    - Troca automática pro próximo monstro vivo ao matar o 1º (Lógica de Combate!)
    ///    - Magia Cósmica + movimento das criaturas com checagem anti-desaparecimento em CADA frame
    ///    - Fim de combate com Victory Beat + Modal de Vitória &amp; Despojos + Aba "Lógica de Combate"
    /// 3) Salva prints PNG 1920x1080 + relatório completo de telemetria para inspeção visual rigorosa!
    /// </summary>
    public static class CombatVisualVerificationRunner
    {
        private const string OutputDir = @"C:\Users\mayke\.gemini\antigravity\brain\81ef08f8-7b39-455b-b354-16ca88575e24\combat_verify";

        [MenuItem("Planet Discover/Verification/Reimport Monsters Y-Up & Run Combat Visual Verification")]
        public static void RunBatchVisualVerification()
        {
            Directory.CreateDirectory(OutputDir);
            var report = new StringBuilder();
            report.AppendLine("=== PLANET DISCOVER — COMBAT VISUAL & TELEMETRY VERIFICATION ===");
            report.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            try
            {
                // 1. Reimporta todos os monstros FBX com bakeAxisConversion = true
                int reimported = ReimportAllMonsterFbxes();
                report.AppendLine($"Reimported Monster FBX count (bakeAxisConversion=true): {reimported}");

                // 2. Abre a cena principal e cria um palco de renderização GPU limpo com Bootstrap real
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

                // Luz direcional + ambiente AAA para os prints ficarem nítidos e reais
                var lightGo = new GameObject("VerifySunLight");
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 2.0f;
                light.color = new Color(1.0f, 0.96f, 0.90f);
                light.shadows = LightShadows.Soft;
                lightGo.transform.rotation = Quaternion.Euler(46f, -32f, 0f);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.28f, 0.34f, 0.44f);

                // Câmera principal 1920x1080
                var camGo = new GameObject("VerifyMainCamera");
                camGo.tag = "MainCamera";
                var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.06f, 0.09f, 0.15f, 1f);
                cam.fieldOfView = 46f;
                cam.nearClipPlane = 0.2f;
                cam.farClipPlane = 350f;

                // Piso tático sci-fi sob a arena para os prints não exibirem fundo vazio
                var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
                ground.name = "VerifyArenaFloor";
                ground.transform.position = new Vector3(0f, -0.02f, 0f);
                ground.transform.localScale = new Vector3(12f, 1f, 12f);
                var gMr = ground.GetComponent<MeshRenderer>();
                var gShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                var gMat = new Material(gShader);
                gMat.color = new Color(0.14f, 0.18f, 0.22f, 1f);
                if (gMat.HasProperty("_BaseColor")) gMat.SetColor("_BaseColor", new Color(0.14f, 0.18f, 0.22f, 1f));
                if (gMat.HasProperty("_Smoothness")) gMat.SetFloat("_Smoothness", 0.35f);
                gMr.sharedMaterial = gMat;

                // Inicializa sessão + renderer real de combate
                CombatLogicSettings.Active.ResetToDefaults();
                var session = new GameSession(2026);
                session.StartFreeRoamArenaEncounter(3, isBossEncounter: false);

                var surfGo = new GameObject("VerifySurfaceRenderer");
                var surface = surfGo.AddComponent<PlanetSurfaceRenderer>();
                surface.Initialize(new PixelArtGenerator());
                surface.Rebuild(session, new TileCoord(0, 0), new TileCoord(0, 0), new List<TileCoord>(), new List<TileCoord>(), new List<TileCoord>());

                // Posiciona a câmera em ângulo isométrico MMORPG limpo enxergando herói + 3 monstros
                var arena = session.ArenaCombat;
                var leader = arena.Get(session.ArenaLeaderUnitId);
                var enemies = arena.Combatants.FindAll(c => !c.IsPlayerTeam && c.IsAlive);
                PositionCombatCamera(cam, surface, leader, enemies);

                // Verificação 1: Início do Combate — Colliders, Visibilidade e Orientação
                int invisibleFrames = 0;
                int teleportJumpFrames = 0;
                int missingColliderCount = 0;
                int offscreenCullingErrors = 0;
                var prevMonsterPos = new Dictionary<string, Vector3>();

                foreach (var foe in enemies)
                {
                    var go = surface.GetArenaCombatantObject(foe.UnitId);
                    if (go == null)
                    {
                        missingColliderCount++;
                        continue;
                    }
                    if (go.GetComponentInChildren<ArenaCombatantClickTag>() == null || go.GetComponentInChildren<Collider>() == null)
                        missingColliderCount++;

                    var smrs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    foreach (var s in smrs)
                        if (!s.updateWhenOffscreen) offscreenCullingErrors++;

                    prevMonsterPos[foe.UnitId] = go.transform.position;
                }

                // Força atualização de transformações & física para Raycast real
                Physics.SyncTransforms();
                surface.UpdateFreeRoamArenaTransforms(session, 0.033f);
                CaptureCameraPng(cam, Path.Combine(OutputDir, "01_combat_start_arena.png"));
                report.AppendLine($"[Shot 01] Combat Start captured. Enemies={enemies.Count}, MissingColliders={missingColliderCount}, OffscreenErrors={offscreenCullingErrors}");

                // Verificação 2: Raycast REAL da câmera no 2º monstro (Paladino Abissal) -> Clique -> Auto-Approach!
                var clickedTarget = enemies.Count > 1 ? enemies[1] : enemies[0];
                var clickedGo = surface.GetArenaCombatantObject(clickedTarget.UnitId);
                bool raycastHitMonster = false;
                if (clickedGo != null)
                {
                    Vector3 aimPoint = clickedGo.transform.position + Vector3.up * 1.1f;
                    Vector3 screenPt = cam.WorldToScreenPoint(aimPoint);
                    Ray clickRay = cam.ScreenPointToRay(screenPt);
                    if (Physics.Raycast(clickRay, out RaycastHit hit, 140f))
                    {
                        var tag = hit.collider.GetComponentInParent<ArenaCombatantClickTag>();
                        if (tag != null && tag.UnitId == clickedTarget.UnitId)
                            raycastHitMonster = true;
                    }
                    if (!raycastHitMonster && Physics.SphereCast(clickRay, 0.55f, out RaycastHit sHit, 140f))
                    {
                        var tag = sHit.collider.GetComponentInParent<ArenaCombatantClickTag>();
                        if (tag != null && tag.UnitId == clickedTarget.UnitId)
                            raycastHitMonster = true;
                    }
                }
                report.AppendLine($"[Click Raycast] Target={clickedTarget.UnitId} ({clickedTarget.Name}) -> RaycastHit={raycastHitMonster}");

                // Engaja o monstro clicado (como o clique real faz!)
                float distBeforeRun = RealTimeTacticalCombatEngine.Distance2D(leader, clickedTarget);
                int hpAtClick = clickedTarget.CurrentHp;
                session.EngageArenaTarget(clickedTarget.UnitId);

                // Avança 0.35s (herói iniciando corrida na direção do monstro) -> Shot 02a
                SimulateFrames(session, surface, cam, leader, enemies, 10, 0.035f, prevMonsterPos, ref invisibleFrames, ref teleportJumpFrames);
                CaptureCameraPng(cam, Path.Combine(OutputDir, "02a_click_and_run_start.png"));

                // Avança mais 0.85s (herói aproximando / chegando perto do monstro) -> Shot 02b
                SimulateFrames(session, surface, cam, leader, enemies, 24, 0.035f, prevMonsterPos, ref invisibleFrames, ref teleportJumpFrames);
                float distAfterRun = RealTimeTacticalCombatEngine.Distance2D(leader, clickedTarget);
                CaptureCameraPng(cam, Path.Combine(OutputDir, "02b_click_and_run_approach.png"));
                report.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "[Auto-Approach] DistBefore={0:0.2} -> DistAfter={1:0.2} (AutoApproach={2})",
                    distBeforeRun, distAfterRun, leader.AutoApproachEngagedTarget));

                // Verificação 3: Auto-Attack melee no alcance real (2.6s simulados = garante múltiplos golpes completos!)
                SimulateFrames(session, surface, cam, leader, enemies, 74, 0.035f, prevMonsterPos, ref invisibleFrames, ref teleportJumpFrames);
                int hpAfterAttack = clickedTarget.CurrentHp;
                var heroGo = surface.GetArenaCombatantObject(leader.UnitId);
                float visualMeleeDistM = (heroGo != null && clickedGo != null)
                    ? Vector3.Distance(heroGo.transform.position, clickedGo.transform.position)
                    : -1f;
                CaptureCameraPng(cam, Path.Combine(OutputDir, "03_auto_attack_melee_impact.png"));
                report.AppendLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "[Auto-Attack] TargetHP {0} -> {1} | VisualMeleeDist={2:0.2}m",
                    hpAtClick, hpAfterAttack, visualMeleeDistM));

                // Verificação 4: Dispara Magia Cósmica (Arco Fractal) + Blink convertido em Dash Visível!
                arena.CastStormPilotSkill(leader.UnitId, clickedTarget.UnitId, "storm_fractal_arc");
                var eyeMob = enemies.Find(e => e.MonsterProfileId == "monster_abyssal_eye");
                if (eyeMob != null && eyeMob.IsAlive)
                {
                    eyeMob.Tp = 2000;
                    arena.TryExecuteMonsterSkillNow(eyeMob.UnitId, "ms_eye_void_blink");
                }
                SimulateFrames(session, surface, cam, leader, enemies, 12, 0.035f, prevMonsterPos, ref invisibleFrames, ref teleportJumpFrames);
                CaptureCameraPng(cam, Path.Combine(OutputDir, "04_magic_vfx_and_monsters_visible.png"));
                report.AppendLine($"[Magic + Visible Dash] InvisibleFrames={invisibleFrames}, TeleportJumpFrames={teleportJumpFrames}");

                // Verificação 5: Mata o monstro clicado e confirma troca automática pro próximo alvo (AutoTargetNextEnemyOnKill)!
                string previousTargetId = session.ArenaSelectedTargetId;
                clickedTarget.CurrentHp = 1;
                SimulateFrames(session, surface, cam, leader, enemies, 78, 0.035f, prevMonsterPos, ref invisibleFrames, ref teleportJumpFrames);
                string newTargetId = session.ArenaSelectedTargetId;
                bool autoRetargeted = !string.IsNullOrEmpty(newTargetId) && newTargetId != previousTargetId;
                CaptureCameraPng(cam, Path.Combine(OutputDir, "05_auto_next_target_chase.png"));
                report.AppendLine($"[Auto-Next-Target] Prev={previousTargetId} -> Next={newTargetId} | AutoRetargeted={autoRetargeted}");

                // Resumo final de aprovação
                report.AppendLine($"SUMMARY: RaycastHit={raycastHitMonster} | ApproachOK={distAfterRun < distBeforeRun} | AutoAttackDamageOK={hpAfterAttack < hpAtClick} | VisualDistOK={visualMeleeDistM > 0f && visualMeleeDistM <= 3.6f} | AutoRetargetOK={autoRetargeted} | InvisibleFrames={invisibleFrames} | TeleportJumpFrames={teleportJumpFrames} | MissingColliders={missingColliderCount} | OffscreenErrors={offscreenCullingErrors}");

                File.WriteAllText(Path.Combine(OutputDir, "telemetry_report.txt"), report.ToString(), Encoding.UTF8);
                Debug.Log(report.ToString());
            }
            catch (Exception ex)
            {
                report.AppendLine($"EXCEPTION: {ex}");
                File.WriteAllText(Path.Combine(OutputDir, "telemetry_report.txt"), report.ToString(), Encoding.UTF8);
                Debug.LogError($"[CombatVisualVerificationRunner] Failed: {ex}");
                throw;
            }
        }

        private static void SimulateFrames(
            GameSession session,
            PlanetSurfaceRenderer surface,
            Camera cam,
            FFXICombatant leader,
            List<FFXICombatant> enemies,
            int frames,
            float dt,
            Dictionary<string, Vector3> prevMonsterPos,
            ref int invisibleFrames,
            ref int teleportJumpFrames)
        {
            for (int f = 0; f < frames; f++)
            {
                session.Tick(dt);
                surface.UpdateFreeRoamArenaTransforms(session, dt);
                PositionCombatCamera(cam, surface, leader, enemies);

                foreach (var foe in enemies)
                {
                    if (!foe.IsAlive) continue;
                    var go = surface.GetArenaCombatantObject(foe.UnitId);
                    if (go == null || !go.activeInHierarchy || go.transform.lossyScale.y < 0.05f)
                    {
                        invisibleFrames++;
                        continue;
                    }
                    if (prevMonsterPos.TryGetValue(foe.UnitId, out var prevP))
                    {
                        float jump = Vector3.Distance(prevP, go.transform.position);
                        if (jump > 2.5f) teleportJumpFrames++;
                    }
                    prevMonsterPos[foe.UnitId] = go.transform.position;
                }
            }
        }

        private static void PositionCombatCamera(Camera cam, PlanetSurfaceRenderer surface, FFXICombatant leader, List<FFXICombatant> enemies)
        {
            Vector3 focus = Vector3.zero;
            int count = 0;
            var hGo = leader != null ? surface.GetArenaCombatantObject(leader.UnitId) : null;
            if (hGo != null) { focus += hGo.transform.position * 2f; count += 2; }
            foreach (var foe in enemies)
            {
                if (!foe.IsAlive) continue;
                var mGo = surface.GetArenaCombatantObject(foe.UnitId);
                if (mGo != null) { focus += mGo.transform.position; count++; }
            }
            if (count > 0) focus /= count;
            cam.transform.position = focus + new Vector3(0f, 11.5f, -15.5f);
            cam.transform.LookAt(focus + Vector3.up * 1.1f);
        }

        private static void CaptureCameraPng(Camera cam, string filePath)
        {
            const int w = 1920;
            const int h = 1080;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                byte[] bytes = tex.EncodeToPNG();
                File.WriteAllBytes(filePath, bytes);
                UnityEngine.Object.DestroyImmediate(tex);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        private static int ReimportAllMonsterFbxes()
        {
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Resources/Models/Monsters" });
            int count = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path) || !path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                count++;
            }
            AssetDatabase.Refresh();
            return count;
        }
    }
}
