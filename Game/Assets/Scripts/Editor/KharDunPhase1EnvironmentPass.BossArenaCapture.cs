using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.EditorTools
{
    // Capturas offscreen da câmara ampliada do Colosso: arena de cima, ângulos de gameplay, barreira (aberta/fechando/fechada/dissolvendo)
    // e o boss com a prefab limpa vs o FBX original. Usa a câmera tática e o pipeline URP de verdade (pós-processo incluso).
    // Batch: -executeMethod PlanetDiscover.EditorTools.KharDunPhase1EnvironmentPass.BossArenaCaptureBatch  (PD_BOSSCAP_DIR, PD_BOSSCAP_TAG)
    public static partial class KharDunPhase1EnvironmentPass
    {
        public const string BossCapDirEnvVar = "PD_BOSSCAP_DIR";
        public const string BossCapTagEnvVar = "PD_BOSSCAP_TAG";

        public static void BossArenaCaptureBatch()
        {
            bool ok = true;
            try { BossArenaCapture(); }
            catch (Exception e) { ok = false; Debug.LogError("[BossArenaCapture] falhou: " + e); }
            ExitBatch(ok);
        }

        /// <summary>Tudo de uma vez (cabe em uma sessão): malha limpa do boss → bake da arena → capturas.</summary>
        public static void BossArenaBakeAndCaptureBatch()
        {
            bool ok = true;
            try
            {
                KharDunBossCrownMeshBaker.Run();
                KharDunFullSceneDresser.RebakeCenarioCBossArena();
                BossArenaCapture();
            }
            catch (Exception e) { ok = false; Debug.LogError("[BossArenaBakeAndCapture] falhou: " + e); }
            ExitBatch(ok);
        }

        static string BossCapDir()
        {
            string env = Environment.GetEnvironmentVariable(BossCapDirEnvVar);
            return string.IsNullOrWhiteSpace(env) ? "/var/tmp/checkpoint_caps" : env.Trim();
        }

        static void RenderSized(Camera cam, string file, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 1;
            var prevTarget = cam.targetTexture; var prevActive = RenderTexture.active;
            Texture2D tex = null;
            try
            {
                cam.targetTexture = rt; cam.aspect = (float)w / h;
                cam.Render(); cam.Render(); // 1º render do editor sai com shadow map errado
                RenderTexture.active = rt;
                tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(false, false);
                File.WriteAllBytes(file, tex.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture = prevTarget; RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(rt);
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        static GameObject PlaceBossForCapture(GameObject prefab, string name, Vector3 groundPos, float yaw)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name;
            go.transform.position = groundPos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
            HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(go.transform, 5.8f);
            KharDunCrabMaterials.ApplyBossMaterial(go);
            var anim = go.GetComponentInChildren<Animation>(true);
            if (anim != null) { anim.enabled = true; anim.Play(); anim.Sample(); }
            Physics.SyncTransforms();
            float off = HeroRuntimeSpawnAndLocomotion.ComputeFootOffsetY(go.transform);
            go.transform.position = new Vector3(groundPos.x, groundPos.y + off, groundPos.z);
            return go;
        }

        static void BossArenaCapture()
        {
            string dir = BossCapDir(); Directory.CreateDirectory(dir);
            string tag = Environment.GetEnvironmentVariable(BossCapTagEnvVar) ?? "";
            var grid = KharDunCenarioCGridData.Build();
            EditorSceneManager.OpenScene(KharDunCenarioCBuilder.ScenePath, OpenSceneMode.Single);
            Camera cam = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (cam == null) throw new InvalidOperationException("sem câmera no Cenário C");
            var camData = cam.GetUniversalAdditionalCameraData(); if (camData != null) camData.renderPostProcessing = true;
            var atmo = UnityEngine.Object.FindFirstObjectByType<KharDunZoneAtmosphere>();
            var director = UnityEngine.Object.FindFirstObjectByType<KharDunLightingDirector>();
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (ps.transform.parent != null && ps.transform.parent.GetComponent<ParticleSystem>() != null) continue;
                ps.Simulate(6f, true, true, false);
            }

            Vector3 W(int gx, int gy) => new Vector3(KharDunCenarioCGridData.GridToWorldX(gx), grid.GetWorldYAt(gx, gy), KharDunCenarioCGridData.GridToWorldZ(gy));
            var bossSock = grid.FindSocket("Socket_Boss_ColossoSubterraneo");
            Vector3 bossPos = W(bossSock.GridX, bossSock.GridY);

            // boss: prefab limpa e FBX original no mesmo lugar (um por vez)
            var clean = AssetDatabase.LoadAssetAtPath<GameObject>(KharDunBossCrownMeshBaker.PrefabPath);
            var orig = AssetDatabase.LoadAssetAtPath<GameObject>(KharDunBossCrownMeshBaker.FbxPath);
            GameObject bossClean = clean != null ? PlaceBossForCapture(clean, "CAP_BossClean", bossPos, bossSock.YawDegrees) : null;
            GameObject bossOrig = orig != null ? PlaceBossForCapture(orig, "CAP_BossOrig", bossPos, bossSock.YawDegrees) : null;
            if (bossOrig != null) bossOrig.SetActive(false);
            if (bossClean == null) Debug.LogWarning("[BossArenaCapture] prefab limpa ausente: rode o KharDunBossCrownMeshBaker antes.");

            // barreira real do jogo, no estado de captura
            var barrierHost = new GameObject("CAP_BarrierHost");
            var barrier = CenarioCBossArenaBarrierView.Ensure(barrierHost.transform, null);

            var occ = new List<Renderer>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (r.name.Contains("Teto")) occ.Add(r);

            void Shoot(string name, Vector3 focus, float yaw, float pitch, float dist, int w = 1600, int h = 900, bool topDown = false, float orthoSize = 0f)
            {
                var savedPos = cam.transform.position; var savedRot = cam.transform.rotation; float savedFar = cam.farClipPlane;
                bool savedOrtho = cam.orthographic; float savedSize = cam.orthographicSize;
                var hiddenCeil = new List<(Renderer r, bool e)>();
                try
                {
                    if (topDown)
                    {
                        cam.orthographic = true; cam.orthographicSize = orthoSize;
                        cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                        cam.transform.position = focus + Vector3.up * 60f;
                        foreach (var r in occ) { hiddenCeil.Add((r, r.enabled)); r.enabled = false; }
                    }
                    else
                    {
                        cam.orthographic = false;
                        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
                        cam.transform.rotation = rot;
                        cam.transform.position = focus + Vector3.up * 1.0f - rot * Vector3.forward * dist;
                    }
                    cam.farClipPlane = 600f;
                    if (atmo != null) atmo.ApplyAt(focus);
                    if (director != null) director.ApplyAt(focus);
                    var budget = EmulateLightBudget(focus);
                    var hidden = topDown ? new List<(Renderer r, UnityEngine.Rendering.ShadowCastingMode mode, bool enabled)>() : EmulateOccluderFader(cam, focus);
                    try { RenderSized(cam, Path.Combine(dir, name + tag + ".png"), w, h); }
                    finally { RestoreOccluders(hidden); RestoreLightBudget(budget); }
                }
                finally
                {
                    foreach (var (r, e) in hiddenCeil) if (r != null) r.enabled = e;
                    cam.orthographic = savedOrtho; cam.orthographicSize = savedSize;
                    cam.transform.SetPositionAndRotation(savedPos, savedRot); cam.farClipPlane = savedFar;
                }
            }

            grid.GetBossArenaWorldAabb(out float minX, out float minZ, out float maxX, out float maxZ);
            Vector3 arenaCenter = new Vector3((minX + maxX) * 0.5f, 0f, (minZ + maxZ) * 0.5f);
            float topH = (maxZ - minZ) * 0.5f + 3f;
            if (bossClean != null) bossClean.SetActive(false);
            Shoot("arena_topdown_empty", arenaCenter + new Vector3(4f, 0f, 0f), 0, 0, 0, 1100, 2200, true, topH);
            if (bossClean != null) bossClean.SetActive(true);
            barrier.SetSolid(true, instant: true);
            Shoot("arena_topdown_barrier_boss", arenaCenter + new Vector3(4f, 0f, 0f), 0, 0, 0, 1100, 2200, true, topH);
            barrier.SetSolid(false, instant: true);

            Vector3 gate = W(KharDunCenarioCGridData.GateMinX, (KharDunCenarioCGridData.GateMinY + KharDunCenarioCGridData.GateMaxY) / 2);
            Shoot("gate_open_from_vestibule", gate, -70f, 30f, 17f);
            barrier.PreviewForCapture(0.5f, 0f);
            Shoot("gate_closing_half", gate, 105f, 28f, 15f);
            barrier.SetSolid(true, instant: true);
            Shoot("gate_closed_from_inside", gate, 105f, 28f, 15f);
            Shoot("gate_closed_from_inside_wide", gate, 125f, 36f, 24f);
            Shoot("gate_closed_from_vestibule", gate, -75f, 30f, 17f);
            barrier.PreviewForCapture(1f, 0.5f);
            Shoot("gate_dissolving_half", gate, 105f, 28f, 15f);
            barrier.SetSolid(false, instant: true);

            // segundo acesso: boca da galeria lateral (sul)
            Vector3 gateB = W(KharDunCenarioCGridData.GateBMinX, (KharDunCenarioCGridData.GateBMinY + KharDunCenarioCGridData.GateBMaxY) / 2);
            Shoot("gateB_open_from_gallery", gateB, -70f, 30f, 17f);
            barrier.SetSolid(true, instant: true);
            Shoot("gateB_closed_from_inside", gateB, 105f, 28f, 15f);
            Shoot("gateB_closed_from_gallery", gateB, -75f, 30f, 17f);
            barrier.SetSolid(false, instant: true);

            Shoot("arena_gameplay_boss", bossPos, -35f, 38f, 24f);
            Shoot("arena_gameplay_entry", W(13, 18), -35f, 38f, 24f);
            Shoot("arena_gameplay_north", W(8, 9), -35f, 38f, 24f);
            Shoot("arena_gameplay_south", W(8, 34), -35f, 38f, 24f);
            Shoot("arena_gameplay_south_magma", W(3, 33), -50f, 36f, 22f);

            if (bossClean != null)
            {
                Shoot("boss_clean_gameplay", bossPos + Vector3.up * 2.5f, -35f, 36f, 17f);
                Shoot("boss_clean_closeup", bossPos + Vector3.up * 2.5f, -50f, 24f, 12f);
                Shoot("boss_clean_back", bossPos + Vector3.up * 2.5f, 130f, 30f, 13f);
                Shoot("boss_clean_top", bossPos + Vector3.up * 3f, 0f, 78f, 15f);
            }
            if (bossOrig != null)
            {
                if (bossClean != null) bossClean.SetActive(false);
                bossOrig.SetActive(true);
                Shoot("boss_orig_gameplay", bossPos + Vector3.up * 2.5f, -35f, 36f, 17f);
                Shoot("boss_orig_closeup", bossPos + Vector3.up * 2.5f, -50f, 24f, 12f);
                Shoot("boss_orig_back", bossPos + Vector3.up * 2.5f, 130f, 30f, 13f);
                Shoot("boss_orig_top", bossPos + Vector3.up * 3f, 0f, 78f, 15f);
            }
            Debug.Log("[BossArenaCapture] capturas em " + dir);
            // não salva a cena: objetos CAP_* são só de captura
        }
    }
}
