using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Capturas em batchmode do brilho dos Pilares, do modal do enigma (vermelho/verde/roxo+azul)
    /// e do nascimento das trevas (sigilo + desenterrar) para 3 tipos de corpo.
    /// Unity -batchmode -executeMethod PlanetDiscover.EditorTools.PillarAndDarkSpawnCaptureHarness.CaptureBatch
    /// </summary>
    public static class PillarAndDarkSpawnCaptureHarness
    {
        private const int W = 1600, H = 900;
        private const string ScenePath = "Assets/Scenes/Scene_KharDun_CenarioB.unity";

        public static void CaptureBatch()
        {
            string dest = Environment.GetEnvironmentVariable("PILLAR_CAPTURE_DIR");
            if (string.IsNullOrEmpty(dest)) dest = "/workspace/pe_pillar_captures";
            Directory.CreateDirectory(dest);
            int code = 0;
            try { CaptureTo(dest); Debug.Log("[PillarCapture] OK → " + dest); }
            catch (Exception ex) { Debug.LogError("[PillarCapture] FALHA: " + ex); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        [MenuItem("Planet Discover/Captura/Pilares + Nascimento das Trevas")]
        public static void CaptureFromMenu() => CaptureTo("/workspace/pe_pillar_captures");

        public static void CaptureTo(string dest)
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (var c in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) c.enabled = false;

            var camGo = new GameObject("PillarCaptureCam", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.02f, 0.035f);
            cam.allowHDR = true;

            // ── Pilares ──
            var sockets = new Transform[4];
            Vector3 center = Vector3.zero; int n = 0;
            for (int i = 0; i < 4; i++)
            {
                var g = GameObject.Find(KharDunPillarPuzzleData.PillarSocketNames[i]);
                if (g == null) continue;
                sockets[i] = g.transform; center += g.transform.position; n++;
            }
            if (n == 0) throw new Exception("sockets dos pilares não encontrados na cena B");
            center /= n;

            var models = new List<Transform>();
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name.StartsWith("cavern_light_pillar_4sides", StringComparison.Ordinal)) models.Add(t);
            Debug.Log($"[PillarCapture] pilares-modelo: {models.Count}, centro {center}");

            var glows = new PillarActivationGlow[4];
            for (int i = 0; i < 4; i++)
            {
                if (sockets[i] == null) continue;
                Transform best = null; float bd = 3.5f;
                foreach (var m in models)
                {
                    float d = Vector2.Distance(new Vector2(m.position.x, m.position.z), new Vector2(sockets[i].position.x, sockets[i].position.z));
                    if (d < bd) { bd = d; best = m; }
                }
                var lg = GameObject.Find("Light_" + KharDunPillarPuzzleData.PillarSocketNames[i]);
                var go = new GameObject("PillarGlow_" + i);
                go.transform.position = sockets[i].position;
                glows[i] = go.AddComponent<PillarActivationGlow>();
                glows[i].Bind(best, lg != null ? lg.GetComponent<Light>() : null, center);
                glows[i].SetCameraForCapture(cam);
                if (best != null)
                {
                    var names = new List<string>();
                    foreach (var rr in best.GetComponentsInChildren<Renderer>(true)) foreach (var mm in rr.sharedMaterials) if (mm != null) names.Add(rr.name + ":" + mm.name);
                    Debug.Log($"[PillarCapture] pilar {i} slots emissivos={glows[i].EmissiveSlotCount} materiais=[{string.Join(", ", names)}]");
                }
                glows[i].SetState(PillarGlowState.Dormant, -1, false);
            }

            var p0 = sockets[0].position;
            float hgt = glows[0] != null ? Mathf.Max(2f, glows[0].Height) : 3f;
            Vector3 toCenter = center - p0; toCenter.y = 0f;
            if (toCenter.sqrMagnitude < 0.01f) toCenter = Vector3.back;
            toCenter.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, toCenter);
            Vector3 closePos = p0 + toCenter * (hgt * 1.55f + 2.2f) + side * 1.4f + Vector3.up * (hgt * 0.55f);
            Vector3 closeLook = p0 + Vector3.up * (hgt * 0.5f);

            Shot(cam, closePos, closeLook, dest, "01_pillar_before.png", () => Step(glows, 0.2f, 4));

            glows[0].SetState(PillarGlowState.Activated, (int)CavernPillarSymbol.ArcC, true);
            float sw = PillarActivationGlow.SweepSeconds;
            Shot(cam, closePos, closeLook, dest, "02a_pillar_climb_30.png", () => Step(glows, sw * 0.30f, 8));
            Debug.Log($"[PillarCapture] frente da subida 30%: y={glows[0].GlowFrontY:0.00} (base {glows[0].transform.position.y:0.00}, altura {glows[0].Height:0.00}, overlays {glows[0].ClimbSlotCount})");
            Shot(cam, closePos, closeLook, dest, "02b_pillar_climb_60.png", () => Step(glows, sw * 0.30f, 8));
            Debug.Log($"[PillarCapture] frente da subida 60%: y={glows[0].GlowFrontY:0.00}");
            Shot(cam, closePos, closeLook, dest, "03_pillar_activated.png", () => Step(glows, 2.6f, 26));

            // modal sobre a cena
            var modalGo = new GameObject("PillarModalCapture");
            var modal = modalGo.AddComponent<PillarSymbolChoiceModal>();
            modal.UseCameraForCapture(cam);
            modal.Open(1, -1, 1, _ => { }, () => { });
            Shot(cam, closePos, closeLook, dest, "04_modal_qual_voce_quer_ativar.png", () => Canvas.ForceUpdateCanvases());
            modal.Close();
            modal.ShowPartnerLine(KharDunPillarPuzzleData.PartnerLine, 99f, () => { });
            Vector3 widePos = center + (-toCenter) * 2f + Vector3.up * 1.5f; // atrás do pilar 0 olhando a praça
            Vector3 wideBack = center - Vector3.forward * 0.1f;
            float spread = 0f;
            for (int i = 0; i < 4; i++) if (sockets[i] != null)
            {
                Vector3 d = sockets[i].position - center; d.y = 0f; spread = Mathf.Max(spread, d.magnitude);
                Debug.Log($"[PillarCapture] {sockets[i].name} @ {sockets[i].position}");
            }
            widePos = center + new Vector3(0f, spread * 1.15f + 6f, -(spread * 1.45f + 7f)); // enquadra os 4 pilares
            wideBack = center + Vector3.up * 1.2f;
            Shot(cam, widePos, wideBack, dest, "08_valerius_deixa_que_eu_resolvo.png", () => Canvas.ForceUpdateCanvases());
            modal.Close();
            UnityEngine.Object.DestroyImmediate(modalGo);

            for (int i = 0; i < 4; i++) glows[i]?.SetState(PillarGlowState.Activated, (int)KharDunPillarPuzzleData.Solution[i], false);
            Shot(cam, widePos, wideBack, dest, "05a_pillars_all_lit.png", () => Step(glows, 1.2f, 12));
            for (int i = 0; i < 4; i++) glows[i]?.SetState(PillarGlowState.Wrong, -1 < 0 ? (int)KharDunPillarPuzzleData.Solution[(i + 1) % 4] : 0, true);
            Shot(cam, widePos, wideBack, dest, "05_pillars_wrong_red.png", () => Step(glows, 1.6f, 16));
            Shot(cam, closePos, closeLook, dest, "05b_pillar_wrong_red_close.png", () => Step(glows, 0.3f, 3));
            for (int i = 0; i < 4; i++) glows[i]?.SetState(PillarGlowState.Correct, (int)KharDunPillarPuzzleData.Solution[i], true);
            Shot(cam, widePos, wideBack, dest, "06_pillars_correct_green.png", () => Step(glows, 1.4f, 14));
            for (int i = 0; i < 4; i++) glows[i]?.SetState(PillarGlowState.Solved, (int)KharDunPillarPuzzleData.Solution[i], true);
            Shot(cam, widePos, wideBack, dest, "07_pillars_solved_purple_blue.png", () => Step(glows, 1.8f, 18));
            Shot(cam, closePos, closeLook, dest, "07b_pillar_solved_close.png", () => Step(glows, 0.9f, 9));

            for (int i = 0; i < 4; i++) glows[i]?.SetState(PillarGlowState.Dormant, -1, false);
            Step(glows, 0.5f, 5);

            // ── Nascimento das trevas ──
            string[] species = { "cavern_stone_monster", "monster_besta_crosta", "monster_devorador_crosta" };
            Vector3 basePos = center + toCenter * -0.0f + side * 0f;
            for (int s = 0; s < species.Length; s++)
            {
                // chão real (o centro dos sockets pode ficar abaixo do relevo do piso; no jogo o nascimento usa os pés do monstro)
                Vector3 g = center + side * ((s - 1) * 0.01f);
                float gy = HeroRuntimeSpawnAndLocomotion.SampleGroundY(g, g.y);
                Debug.Log($"[PillarCapture] chão do nascimento: socket y={g.y:0.000} raycast y={gy:0.000}");
                g.y = gy;
                CaptureEmergence(cam, dest, species[s], g, s);
            }
        }

        private static void CaptureEmergence(Camera cam, string dest, string species, Vector3 ground, int index)
        {
            var profile = MonsterEmergenceStyleCatalog.Resolve(species);
            var prefab = Resources.Load<GameObject>("Models/KharDun/" + species);
            GameObject go = null;
            float height = 2f, foot = 0f;
            Vector3 camDir = new Vector3(0.35f, 0f, -1f).normalized;
            if (prefab != null)
            {
                go = UnityEngine.Object.Instantiate(prefab);
                go.name = species;
                HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
                KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(go, "Models/KharDun/" + species);
                float target = profile.Body == MonsterEmergenceBody.HumanoidClaw ? 2.05f : 1.6f;
                go.transform.position = ground;
                if (HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(go.transform, out Bounds b) && b.size.y > 0.01f)
                {
                    float k = target / b.size.y;
                    float maxXZ = Mathf.Max(b.size.x, b.size.z) * k;
                    if (profile.Body != MonsterEmergenceBody.HumanoidClaw && maxXZ > 3.2f) k *= 3.2f / maxXZ;
                    go.transform.localScale *= k;
                    HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(go.transform, out b);
                    height = b.size.y;
                    foot = go.transform.position.y - b.min.y;
                }
                go.transform.rotation = Quaternion.LookRotation(camDir, Vector3.up); // de frente para a câmera
            }
            else Debug.LogWarning("[PillarCapture] modelo ausente: " + species);

            var fx = DarkSpawnVfxPool.Acquire();
            float draw = MonsterEmergenceStyleCatalog.SigilDrawSeconds, rise = profile.EmergeSeconds;
            fx.Play(ground, -camDir, profile, draw, rise, MonsterEmergenceStyleCatalog.RoarBeatSeconds);

            float r = profile.IsBoss ? 4.6f : Mathf.Max(1.6f, profile.SigilRadiusMeters);
            Vector3 camPos = ground + camDir * (r * 2.3f + 3.2f) + Vector3.up * (r * 1.25f + 2.1f);
            Vector3 look = ground + Vector3.up * 0.75f;
            Vector3 topPos = ground + camDir * 0.9f + Vector3.up * (r * 3.1f + 1.5f);

            float t = 0f;
            void Advance(float until)
            {
                const float dt = 1f / 30f;
                while (t < until - 1e-4f)
                {
                    t += dt; fx.StepForCapture(dt);
                    ApplyPose(go, ground, foot, height, profile, t, draw, rise, camDir);
                }
            }
            string tag = $"{9 + index * 4:00}_{profile.Body}_{species}";
            Advance(draw * 0.6f);
            Shot(cam, topPos, ground, dest, tag + "_a_sigil_drawing_top.png", null);
            Advance(draw + 0.05f);
            Shot(cam, topPos, ground, dest, tag + "_b_sigil_full_top.png", null);
            Advance(draw + rise * 0.35f);
            Shot(cam, camPos, look, dest, tag + "_c_emerging_35.png", null);
            Advance(draw + rise * 0.7f);
            Shot(cam, camPos, look, dest, tag + "_d_emerging_70.png", null);
            Advance(draw + rise + MonsterEmergenceStyleCatalog.RoarBeatSeconds * 0.5f);
            Shot(cam, camPos, look + Vector3.up * 0.4f, dest, tag + "_e_out_roar.png", null);

            fx.Stop();
            if (go != null) UnityEngine.Object.DestroyImmediate(go);
        }

        private static void ApplyPose(GameObject go, Vector3 ground, float foot, float height, MonsterEmergenceProfile p, float t, float draw, float rise, Vector3 camDir)
        {
            if (go == null) return;
            float rise01 = Mathf.Clamp01((t - draw) / rise);
            KharDunWorldCombatController.ComputeEmergencePose(p.Body, p.IsBoss, rise01, t, height,
                out float dy, out float pitch, out float roll, out float spin, out float sideOff, out float scale);
            Vector3 fwd = camDir;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            go.transform.position = ground + Vector3.up * (foot + dy) + right * sideOff;
            go.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(pitch, spin, roll);
            // escala do portal: proporcional ao tamanho já ajustado
            if (p.Body == MonsterEmergenceBody.FlyingPortal) go.transform.localScale = Vector3.one * scale;
        }

        private static void Step(PillarActivationGlow[] glows, float seconds, int steps)
        {
            float dt = seconds / Mathf.Max(1, steps);
            for (int s = 0; s < steps; s++)
                for (int i = 0; i < glows.Length; i++) glows[i]?.StepForCapture(dt);
        }

        private static void Shot(Camera cam, Vector3 pos, Vector3 look, string dest, string file, Action before)
        {
            cam.transform.position = pos;
            cam.transform.rotation = Quaternion.LookRotation((look - pos).normalized, Vector3.up);
            before?.Invoke();
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            rt.Create();
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            File.WriteAllBytes(Path.Combine(dest, file), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[PillarCapture] " + file);
        }
    }
}
