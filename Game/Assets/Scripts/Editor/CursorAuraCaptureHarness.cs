using System;
using System.IO;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Captura o cursor de espada com e sem aura de mana, sobre deserto, caverna e HUD.
    /// Batch: -executeMethod PlanetDiscover.Editor.CursorAuraCaptureHarness.CaptureBatch
    /// Pasta: CURSOR_AURA_OUT ou /workspace/games/PlanetExplorer_CONTEXTO/cursor_aura
    /// </summary>
    public static class CursorAuraCaptureHarness
    {
        public const int Width = 1920;
        public const int Height = 1080;

        public static void CaptureBatch()
        {
            string dest = Environment.GetEnvironmentVariable("CURSOR_AURA_OUT");
            if (string.IsNullOrEmpty(dest))
                dest = "/workspace/games/PlanetExplorer_CONTEXTO/cursor_aura";
            try
            {
                CaptureTo(dest);
                Debug.Log("[CursorAuraCapture] OK → " + dest);
            }
            catch (Exception ex)
            {
                Debug.LogError("[CursorAuraCapture] FALHA: " + ex);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            finally
            {
                CelestialManaCursorOverlay.TearDownForTests();
                GameCursorTheme.ResetUiPointerForTests();
            }
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        [MenuItem("Planet Discover/Captura/Cursor aura de mana (antes + depois)")]
        public static void CaptureFromMenu()
        {
            CaptureTo("/workspace/games/PlanetExplorer_CONTEXTO/cursor_aura");
            EditorUtility.RevealInFinder("/workspace/games/PlanetExplorer_CONTEXTO/cursor_aura");
        }

        public static void CaptureTo(string destDir)
        {
            string antes = Path.Combine(destDir, "antes");
            string depois = Path.Combine(destDir, "depois");
            Directory.CreateDirectory(antes);
            Directory.CreateDirectory(depois);
            Directory.CreateDirectory(Path.Combine(depois, "frames"));
            foreach (var stale in Directory.GetFiles(Path.Combine(depois, "frames"), "*.png"))
                File.Delete(stale);

            CopyIfExists(Path.Combine(destDir, "mayke_antes.png"), Path.Combine(antes, "mayke_deserto.png"));

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("CursorAuraCam", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = Height / 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.07f, 0.06f, 1f);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 50f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.enabled = true;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            // RT permanente: Tick e TipScreenPosition precisam do pixel size 1920×1080.
            // Ligar/desligar targetTexture a cada quadro redimensionava o canvas e
            // a espada sumia a partir do segundo frame.
            var captureRt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            captureRt.antiAliasing = 1;
            captureRt.Create();
            cam.targetTexture = captureRt;
            cam.rect = new Rect(0f, 0f, 1f, 1f);

            var bgGo = new GameObject("Background", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(RawImage));
            var bgCanvas = bgGo.GetComponent<Canvas>();
            bgCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            bgCanvas.worldCamera = cam;
            bgCanvas.planeDistance = 2f;
            bgCanvas.sortingOrder = 0;
            bgGo.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            Stretch((RectTransform)bgGo.transform);
            var bgImg = bgGo.GetComponent<RawImage>();
            bgImg.raycastTarget = false;
            bgImg.color = Color.white;

            var oldGo = new GameObject("OldSword", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(RawImage));
            var oldCanvas = oldGo.GetComponent<Canvas>();
            oldCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            oldCanvas.worldCamera = cam;
            oldCanvas.planeDistance = 1f;
            oldCanvas.sortingOrder = 10;
            oldGo.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            var oldRt = (RectTransform)oldGo.transform;
            var oldImg = oldGo.GetComponent<RawImage>();
            oldImg.raycastTarget = false;
            var swordTex = GameCursorTheme.LoadSoftwareCursorTexture();
            oldImg.texture = swordTex;
            oldRt.sizeDelta = new Vector2(34f, 34f);
            oldRt.pivot = GameCursorTheme.SoftwarePivotFor(swordTex);
            oldRt.anchorMin = oldRt.anchorMax = Vector2.zero;
            oldGo.SetActive(false);

            bool origAura = GameSettingsManager.CursorManaAuraEnabled;
            GameSettingsManager.SetCursorManaAuraEnabled(true);

            WarmupAuraShader();
            var overlay = CelestialManaCursorOverlay.Ensure();
            if (overlay == null || !overlay.HasAuraMaterial)
                throw new InvalidOperationException(
                    "Shader da aura não entrou no material — recusando o RawImage estático.");
            overlay.SetRenderCamera(cam);
            CelestialManaCursorOverlay.PreviewForceVisible = true;
            overlay.ClearTrail();
            Canvas.ForceUpdateCanvases();

            // mayke_antes é recorte nativo 258×199: só vai para a pasta "antes",
            // nunca esticado como fundo 1920×1080 (isso deslocava a ponta e pixelava o crop).
            string maykeAntes = "/workspace/games/PlanetExplorer_CONTEXTO/cursor_aura/mayke_antes.png";
            if (File.Exists(maykeAntes))
            {
                File.Copy(maykeAntes, Path.Combine(antes, "deserto.png"), true);
                File.Copy(maykeAntes, Path.Combine(antes, "mayke_deserto.png"), true);
                SaveFileCrop(maykeAntes, Path.Combine(antes, "deserto_crop.png"));
                SaveFileCrop(maykeAntes, Path.Combine(antes, "mayke_deserto_crop.png"));
            }

            var shots = new[]
            {
                ("deserto", FirstExisting(
                    "/workspace/games/PlanetExplorer_CONTEXTO/zoneA_v2/v22/depois/A_5_aberta_camera_jogo.png",
                    "/workspace/games/PlanetExplorer_CONTEXTO/zoneA_v2/depois/A_2_areia_pedra.png"),
                    new Vector2(820f, 520f)),
                ("caverna", FirstExisting(
                    "/workspace/games/PlanetExplorer_CONTEXTO/lighting_aaa/depois/B_1_tochas_anel.png",
                    "/workspace/games/PlanetExplorer_CONTEXTO/lights_pass/depois/B1_caverna_pilares.png",
                    "/workspace/games/PlanetExplorer_CONTEXTO/lighting_aaa/depois/B_5_visao_geral.png"),
                    new Vector2(960f, 540f)),
                ("ui_hud", FirstExisting(
                    "/workspace/games/PlanetExplorer_CONTEXTO/integ_2911b/hud/hud_full.png",
                    "/workspace/games/PlanetExplorer_CONTEXTO/main_hero_portraits/hud_full.png"),
                    new Vector2(1100f, 420f))
            };

            foreach (var s in shots)
            {
                if (string.IsNullOrEmpty(s.Item2) || !File.Exists(s.Item2))
                {
                    Debug.LogWarning("[CursorAuraCapture] fundo ausente: " + s.Item1 + " " + s.Item2);
                    continue;
                }
                ApplyBackground(bgImg, s.Item2);
                Vector2 pos = s.Item3;

                GameCursorTheme.SetHoverKind(CursorHoverKind.Default);
                // Não sobrescrever o recorte nativo do Mayke em antes/deserto.png.
                bool keepNativeAntes = s.Item1 == "deserto" && File.Exists(maykeAntes);
                oldGo.SetActive(true);
                oldRt.position = new Vector3(pos.x, pos.y, 0f);
                oldImg.color = Color.white;
                if (!keepNativeAntes)
                {
                    Canvas.ForceUpdateCanvases();
                    var before = RenderCam(cam);
                    File.WriteAllBytes(Path.Combine(antes, s.Item1 + ".png"), before.EncodeToPNG());
                    SaveCursorCrop(before, Path.Combine(antes, s.Item1 + "_crop.png"), pos);
                    UnityEngine.Object.DestroyImmediate(before);
                }
                oldGo.SetActive(false);

                CelestialManaCursorOverlay.PreviewForceVisible = true;
                CelestialManaCursorOverlay.PreviewPosition = pos;
                CelestialManaCursorOverlay.PreviewVelocity = Vector2.zero;
                GameCursorTheme.SetHoverKind(CursorHoverKind.Default);
                GameSettingsManager.SetCursorManaAuraEnabled(true);
                overlay.ClearTrail();

                const int frames = 12;
                const float cycle = 2.4f;
                Texture2D mid = null;
                var framePaths = new string[frames];
                for (int i = 0; i < frames; i++)
                {
                    float t = i * (cycle / frames);
                    // Órbita larga o bastante para os PNG diferirem mesmo se o shader
                    // animar pouco; o tempo avança os wisps e as estrelas.
                    float ang = t * 6.2831853f;
                    Vector2 framePos = pos + new Vector2(Mathf.Cos(ang) * 36f, Mathf.Sin(ang) * 28f);
                    CelestialManaCursorOverlay.PreviewTime = t;
                    CelestialManaCursorOverlay.PreviewPosition = framePos;
                    CelestialManaCursorOverlay.PreviewVelocity = new Vector2(-Mathf.Sin(ang) * 200f, Mathf.Cos(ang) * 160f);
                    overlay.Tick(cycle / frames, t);
                    Canvas.ForceUpdateCanvases();
                    var tex = RenderCam(cam);
                    if (i == 0)
                        Debug.Log("[CursorAuraCapture] " + s.Item1 + " tip=" + overlay.TipScreenPosition() +
                                  " mouse=" + framePos + " aura=" + overlay.HasAuraMaterial);
                    framePaths[i] = Path.Combine(depois, "frames", s.Item1 + "_" + i.ToString("00") + ".png");
                    File.WriteAllBytes(framePaths[i], tex.EncodeToPNG());
                    if (i == 0)
                    {
                        File.WriteAllBytes(Path.Combine(depois, s.Item1 + ".png"), tex.EncodeToPNG());
                        SaveCursorCrop(tex, Path.Combine(depois, s.Item1 + "_crop.png"), overlay.TipScreenPosition());
                    }
                    if (i == frames / 2) mid = tex;
                    else UnityEngine.Object.DestroyImmediate(tex);
                }
                AssertPngsAreDistinct(framePaths, "frames de " + s.Item1);
                CelestialManaCursorOverlay.PreviewPosition = pos;
                CelestialManaCursorOverlay.PreviewVelocity = Vector2.zero;
                if (mid != null)
                {
                    File.WriteAllBytes(Path.Combine(depois, s.Item1 + "_t10.png"), mid.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(mid);
                }
            }

            string desertBg = FirstExisting(
                "/workspace/games/PlanetExplorer_CONTEXTO/zoneA_v2/v22/depois/A_5_aberta_camera_jogo.png",
                "/workspace/games/PlanetExplorer_CONTEXTO/zoneA_v2/depois/A_2_areia_pedra.png");
            if (!string.IsNullOrEmpty(desertBg) && File.Exists(desertBg))
            {
                ApplyBackground(bgImg, desertBg);
                Vector2 pos = new Vector2(820f, 520f);
                overlay.ClearTrail();
                CelestialManaCursorOverlay.PreviewForceVisible = true;
                CelestialManaCursorOverlay.PreviewPosition = pos;
                CelestialManaCursorOverlay.PreviewTime = 0.85f;
                CelestialManaCursorOverlay.PreviewVelocity = Vector2.zero;

                GameCursorTheme.SetHoverKind(CursorHoverKind.Attack);
                CelestialManaCursorOverlay.PreviewPosition = pos;
                CelestialManaCursorOverlay.PreviewTime = 0.85f;
                overlay.Tick(0.016f, 0.85f);
                Canvas.ForceUpdateCanvases();
                var atk = RenderCam(cam);
                File.WriteAllBytes(Path.Combine(depois, "hover_ataque.png"), atk.EncodeToPNG());
                SaveCursorCrop(atk, Path.Combine(depois, "hover_ataque_crop.png"), overlay.TipScreenPosition());
                UnityEngine.Object.DestroyImmediate(atk);

                GameCursorTheme.SetHoverKind(CursorHoverKind.Interact);
                CelestialManaCursorOverlay.PreviewTime = 1.35f;
                overlay.Tick(0.016f, 1.35f);
                Canvas.ForceUpdateCanvases();
                var inter = RenderCam(cam);
                File.WriteAllBytes(Path.Combine(depois, "hover_interagir.png"), inter.EncodeToPNG());
                SaveCursorCrop(inter, Path.Combine(depois, "hover_interagir_crop.png"), overlay.TipScreenPosition());
                UnityEngine.Object.DestroyImmediate(inter);

                GameCursorTheme.SetHoverKind(CursorHoverKind.Default);
                CelestialManaCursorOverlay.PreviewVelocity = new Vector2(1800f, -1100f);
                Vector2 origin = pos - new Vector2(110f, -60f);
                for (int i = 0; i < 10; i++)
                {
                    float u = i / 9f;
                    CelestialManaCursorOverlay.PreviewPosition = Vector2.Lerp(origin, pos, u);
                    CelestialManaCursorOverlay.PreviewTime = 1.0f + i * 0.03f;
                    overlay.Tick(0.016f, 1.0f + i * 0.03f);
                }
                CelestialManaCursorOverlay.PreviewPosition = pos;
                overlay.Tick(0.016f, 1.30f);
                Canvas.ForceUpdateCanvases();
                var trail = RenderCam(cam);
                File.WriteAllBytes(Path.Combine(depois, "rastro.png"), trail.EncodeToPNG());
                SaveCursorCrop(trail, Path.Combine(depois, "rastro_crop.png"), overlay.TipScreenPosition());
                UnityEngine.Object.DestroyImmediate(trail);

                AssertPngsAreDistinct(new[]
                {
                    Path.Combine(depois, "deserto.png"),
                    Path.Combine(depois, "hover_ataque.png"),
                    Path.Combine(depois, "hover_interagir.png"),
                    Path.Combine(depois, "rastro.png")
                }, "deserto vs hover vs rastro");
            }

            GameSettingsManager.SetCursorManaAuraEnabled(origAura);
            CelestialManaCursorOverlay.TearDownForTests();
            GameCursorTheme.ResetUiPointerForTests();
            cam.targetTexture = null;
            captureRt.Release();
            UnityEngine.Object.DestroyImmediate(captureRt);
        }

        private static void CopyIfExists(string src, string dst)
        {
            if (File.Exists(src)) File.Copy(src, dst, true);
        }

        private static void WarmupAuraShader()
        {
            var sh = AssetDatabase.LoadAssetAtPath<Shader>(
                "Assets/Resources/Shaders/UI/UI_CelestialManaCursor.shader");
            if (sh == null)
                sh = GameCursorTheme.LoadAuraShader();
            if (sh == null)
                throw new InvalidOperationException(
                    "Não achei UI/CelestialManaCursor em Resources nem no AssetDatabase.");
            Shader.Find(GameCursorTheme.AuraShaderName);
        }

        private static void AssertPngsAreDistinct(string[] paths, string label)
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            int existing = 0;
            for (int i = 0; i < paths.Length; i++)
            {
                if (string.IsNullOrEmpty(paths[i]) || !File.Exists(paths[i])) continue;
                existing++;
                string hash = FileHash(paths[i]);
                if (!seen.Add(hash))
                    throw new InvalidOperationException(
                        "Captura '" + label + "' gerou PNG idênticos (" + paths[i] + "). A aura/tempo/hover não entrou no quadro.");
            }
            if (existing < 2)
                throw new InvalidOperationException("Captura '" + label + "' não gerou PNG suficientes para comparar.");
        }

        private static string FileHash(string path)
        {
            using (var md5 = System.Security.Cryptography.MD5.Create())
            using (var fs = File.OpenRead(path))
            {
                var bytes = md5.ComputeHash(fs);
                return BitConverter.ToString(bytes);
            }
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void ApplyBackground(RawImage img, string path)
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(File.ReadAllBytes(path)))
                throw new InvalidOperationException("Falha ao ler fundo " + path);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            img.texture = tex;
        }

        /// <summary>
        /// Ponta da espada em pixels do arquivo (x da esquerda, y de baixo, como GetPixels32).
        /// </summary>
        public static bool TryDetectSwordTipPx(string path, out int tipX, out int tipY, out int width, out int height)
        {
            tipX = tipY = width = height = 0;
            try
            {
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                if (!tex.LoadImage(File.ReadAllBytes(path))) return false;
                int w = tex.width, h = tex.height;
                width = w;
                height = h;
                var px = tex.GetPixels32();
                int bestX = -1, bestY = -1, bestScore = int.MaxValue, hits = 0;
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var c = px[y * w + x];
                    if (c.r < 150 || c.g < 155 || c.b < 160) continue;
                    if (c.b < c.r - 8) continue;
                    int max = Math.Max(c.r, Math.Max(c.g, c.b));
                    int min = Math.Min(c.r, Math.Min(c.g, c.b));
                    if (max - min > 55) continue;
                    if (c.r + c.g + c.b < 480) continue;
                    hits++;
                    int score = x + (h - 1 - y);
                    if (score < bestScore) { bestScore = score; bestX = x; bestY = y; }
                }
                UnityEngine.Object.DestroyImmediate(tex);
                if (hits < 8 || bestX < 0) return false;
                tipX = bestX;
                tipY = bestY;
                return true;
            }
            catch { return false; }
        }

        public static Vector2 DetectSwordTip(string path, Vector2 fallback)
        {
            if (!TryDetectSwordTipPx(path, out int tipX, out int tipY, out int w, out int h) || w <= 0 || h <= 0)
                return fallback;
            return new Vector2(tipX * (Width / (float)w), tipY * (Height / (float)h));
        }

        private static void SaveFileCrop(string srcPath, string destPath)
        {
            try
            {
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                if (!tex.LoadImage(File.ReadAllBytes(srcPath))) return;
                int w = tex.width, h = tex.height;
                int tipX, tipY;
                if (!TryDetectSwordTipPx(srcPath, out tipX, out tipY, out _, out _))
                {
                    tipX = w / 4;
                    tipY = h / 2;
                }
                int s = Mathf.Min(280, w, h);
                int x = Mathf.Clamp(tipX - s / 2, 0, w - s);
                int y = Mathf.Clamp(tipY - s / 2, 0, h - s);
                var crop = new Texture2D(s, s, TextureFormat.RGB24, false, false);
                crop.SetPixels(tex.GetPixels(x, y, s, s));
                crop.Apply();
                File.WriteAllBytes(destPath, crop.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(crop);
                UnityEngine.Object.DestroyImmediate(tex);
            }
            catch { /* captura auxiliar: não derruba o lote */ }
        }

        private static string FirstExisting(params string[] paths)
        {
            for (int i = 0; i < paths.Length; i++)
                if (!string.IsNullOrEmpty(paths[i]) && File.Exists(paths[i])) return paths[i];
            return paths.Length > 0 ? paths[0] : null;
        }

        private static Texture2D RenderCam(Camera cam)
        {
            var rt = cam.targetTexture;
            if (rt == null)
                throw new InvalidOperationException("Camera da captura sem RenderTexture 1920×1080.");
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            return tex;
        }

        private static void SaveCursorCrop(Texture2D full, string path, Vector2 tip)
        {
            const int s = 280;
            int x = Mathf.Clamp(Mathf.RoundToInt(tip.x) - s / 2, 0, full.width - s);
            int y = Mathf.Clamp(Mathf.RoundToInt(tip.y) - s / 2, 0, full.height - s);
            var crop = new Texture2D(s, s, TextureFormat.RGB24, false, false);
            crop.SetPixels(full.GetPixels(x, y, s, s));
            crop.Apply();
            File.WriteAllBytes(path, crop.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(crop);
        }
    }
}
