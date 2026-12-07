using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetDiscover.Tests.EnvLights.PlayMode
{
    /// <summary>
    /// fx/env-lights-monsters — capturas do JOGO rodando (Play Mode): câmera tática real, pós/atmosfera da zona, orçamento de
    /// luzes e flicker do KharDunEnvLight ativos. Monstros reais do mapa postos a ~3 m e ~5,5 m de cristais/fogos/tochas,
    /// herói a ~4,5 m. Para cada quadro grava a imagem e a máscara de cada monstro (estatística de luminância fora daqui).
    /// Só roda com PD_LC_OUT definido (fora disso é ignorado): PD_LC_SCENES=C,A,B  PD_LC_MAX=9  PD_LC_ZOOM=24
    /// </summary>
    public sealed class EnvLightsMonsterPlayCapture
    {
        private const int W = 1600, H = 900;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly string[] CrystalKeys = { "prop_crystal_cluster", "cristal_destino", "prop_crystal_pedestal", "prop_crystal_lantern", "ZA_prop_crystal_cluster", "ZA_Cristal" };
        private readonly StringBuilder _log = new StringBuilder();
        private KharDunSceneRuntimeController _ctrl;
        private Camera _cam;
        private Material _maskMat;

        private struct Src { public string Kind; public string Name; public Vector3 Pos; }

        private static string Env(string k, string d) { var v = Environment.GetEnvironmentVariable(k); return string.IsNullOrEmpty(v) ? d : v; }

        [UnityTest, Timeout(880000)]
        public IEnumerator CaptureMonstersNearLightSources()
        {
            string outDir = Environment.GetEnvironmentVariable("PD_LC_OUT");
            if (string.IsNullOrEmpty(outDir)) { Assert.Ignore("captura manual (PD_LC_OUT)"); yield break; }
            Directory.CreateDirectory(outDir);
            LogAssert.ignoreFailingMessages = true;
            if (Env("PD_LC_DESKTOP", "0") == "1") ForceDesktopProfile();
            SceneManager.sceneLoaded += AddNpcAudio;
            foreach (var s in Env("PD_LC_SCENES", "C,A,B").Split(','))
            {
                string scene = "Scene_KharDun_Cenario" + s.Trim();
                var load = SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
                while (load != null && !load.isDone) yield return null;
                _ctrl = null;
                for (int i = 0; i < 600; i++)
                {
                    yield return null;
                    if (SceneManager.GetActiveScene().name != scene) continue;
                    _ctrl = UnityEngine.Object.FindFirstObjectByType<KharDunSceneRuntimeController>();
                    if (_ctrl != null && _ctrl.gameObject.scene.name == scene && _ctrl.WorldCombat != null) break;
                    _ctrl = null;
                }
                _log.AppendLine("== " + scene + " lowSpec=" + PerformanceProfile.IsLowSpec + " active=" + SceneManager.GetActiveScene().name);
                if (_ctrl == null) { _log.AppendLine("sem controlador/combate"); File.AppendAllText(Path.Combine(outDir, "capture_log.txt"), _log.ToString()); _log.Clear(); continue; }
                yield return new WaitForSecondsRealtime(1.5f);
                IEnumerator run = null;
                try { run = CaptureScene(s.Trim(), outDir); }
                catch (Exception ex) { _log.AppendLine("EXC " + ex); }
                if (run != null)
                {
                    while (true)
                    {
                        object cur;
                        try { if (!run.MoveNext()) break; cur = run.Current; }
                        catch (Exception ex) { _log.AppendLine("EXC " + ex); break; }
                        yield return cur;
                    }
                }
                File.AppendAllText(Path.Combine(outDir, "capture_log.txt"), _log.ToString());
                _log.Clear();
                _ctrl = null;
            }
            SceneManager.sceneLoaded -= AddNpcAudio;
        }

        /// <summary>No editor o "GetComponent ?? AddComponent" do ferreiro anão quebra (null falso): dá a fonte antes do Start.</summary>
        private static void AddNpcAudio(Scene sc, LoadSceneMode m)
        {
            foreach (var root in sc.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith("npc_", StringComparison.OrdinalIgnoreCase) && t.GetComponent<AudioSource>() == null) t.gameObject.AddComponent<AudioSource>();
        }

        /// <summary>
        /// O xvfb usa renderizador por software → o jogo liga o modo leve sozinho. Para a captura "PC" desliga o modo leve
        /// e devolve o asset URP aos valores salvos (o modo leve mexe nele em memória ao entrar no Play Mode).
        /// </summary>
        private void ForceDesktopProfile()
        {
            var pp = typeof(PerformanceProfile);
            pp.GetField("_resolved", BindingFlags.NonPublic | BindingFlags.Static)?.SetValue(null, true);
            pp.GetField("_lowSpec", BindingFlags.NonPublic | BindingFlags.Static)?.SetValue(null, false);
            foreach (var lr in UnityEngine.Object.FindObjectsByType<LowSpecRuntime>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                UnityEngine.Object.Destroy(lr.gameObject);
            QualitySettings.shadows = UnityEngine.ShadowQuality.All;
            QualitySettings.lodBias = 2f;
#if UNITY_EDITOR
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            string path = urp != null ? UnityEditor.AssetDatabase.GetAssetPath(urp) : null;
            if (!string.IsNullOrEmpty(path))
            {
                string y = File.ReadAllText(path);
                float F(string key, float d) { var m = Regex.Match(y, "\\n  " + key + ": ([0-9.]+)"); return m.Success ? float.Parse(m.Groups[1].Value, Inv) : d; }
                urp.renderScale = F("m_RenderScale", 1f);
                urp.supportsHDR = F("m_SupportsHDR", 1f) > 0.5f;
                urp.msaaSampleCount = (int)F("m_MSAA", 4f);
                urp.shadowDistance = F("m_ShadowDistance", 120f);
                urp.maxAdditionalLightsCount = (int)F("m_AdditionalLightsPerObjectLimit", 24f);
                _log.AppendLine($"URP restaurado de {path}: scale={urp.renderScale} hdr={urp.supportsHDR} shadowDist={urp.shadowDistance} maxAdd={urp.maxAdditionalLightsCount}");
            }
#endif
            _log.AppendLine("modo PC forçado: lowSpec=" + PerformanceProfile.IsLowSpec);
        }

        private IEnumerator CaptureScene(string s, string outDir)
        {
            _cam = _ctrl.TacticalCamera != null ? _ctrl.TacticalCamera : Camera.main;
            if (float.TryParse(Env("PD_LC_ZOOM", ""), NumberStyles.Float, Inv, out float zoom)) _ctrl.CameraDistance = zoom;
            var combat = _ctrl.WorldCombat;
            var mons = new List<Transform>();
            var views = new List<KharDunWorldCombatController.SfxEnemyView>();
            combat.SfxCollectEnemies(views);
            var bySpecies = new Dictionary<string, List<Transform>>();
            foreach (var v in views)
            {
                if (v.T == null) continue;
                if (!bySpecies.TryGetValue(v.T.name, out var l)) bySpecies[v.T.name] = l = new List<Transform>();
                l.Add(v.T);
            }
            for (int i = 0; i < 8; i++) foreach (var kv in bySpecies) if (i < kv.Value.Count) mons.Add(kv.Value[i]);
            combat.enabled = false; // IA parada: o monstro fica onde a captura o põe (animações seguem)
            float yaw0 = _cam.transform.eulerAngles.y;
            _ctrl.enabled = false;  // câmera e herói passam a ser da captura (mesma conta do ApplyCameraTransform)
            if (mons.Count < 2)
            {
                foreach (var id in new[] { "khardun_scout_strong", "monster_devorador_crosta", "monster_besta_crosta", "khardun_scout_weak" })
                {
                    var pf = Resources.Load<GameObject>("Models/KharDun/" + id);
                    if (pf == null) continue;
                    var go = UnityEngine.Object.Instantiate(pf); go.name = id + "_Cap";
                    HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
                    HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(go.transform, id.Contains("devorador") ? 1.6f : 2.0f);
                    KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(go, "Models/KharDun/" + id);
                    InvokeIfExists("PlanetDiscover.Presentation.KharDunMonsterReadability", "Apply", go);
                    mons.Add(go.transform);
                }
            }
            var srcs = CollectSources();
            var spots = PickSpots(srcs, s);
            _log.AppendLine($"monsters={mons.Count} species={bySpecies.Count} sources={srcs.Count} spots={spots.Count} envLights={UnityEngine.Object.FindObjectsByType<KharDunEnvLight>(FindObjectsSortMode.None).Length}");
            var home = new Dictionary<Transform, (Vector3, Quaternion)>();
            foreach (var m in mons) home[m] = (m.position, m.rotation);

            int idx = 0;
            foreach (var sp in spots)
            {
                idx++;
                foreach (var kv in home) kv.Key.SetPositionAndRotation(kv.Value.Item1, kv.Value.Item2);
                float yaw = yaw0;
                Quaternion camRot = Quaternion.Euler(_ctrl.CameraPitchDegrees, yaw, 0f);
                Vector3 right = camRot * Vector3.right; right.y = 0f; right.Normalize();
                Vector3 toCam = -(camRot * Vector3.forward); toCam.y = 0f; toCam.Normalize();
                var a = mons[(2 * idx) % mons.Count];
                var b = mons[(2 * idx + 1) % mons.Count];
                Vector3 pa = Snap(sp.Pos + (right * 0.94f + toCam * 0.34f) * 3.0f);
                Vector3 pb = Snap(sp.Pos + (-right * 0.80f + toCam * 0.60f) * 5.5f);
                Vector3 ph = Snap(sp.Pos + toCam * 4.5f + right * 1.2f);
                Vector3 camPos0 = ph + toCam * 20f + Vector3.up * 15f;
                Vector3 focus = (ph + sp.Pos) * 0.5f;
                for (int f = 0; f < 150; f++) // ~2,5 s: atmosfera (1,6 s), orçamento (0,3 s) e flicker assentam
                {
                    PlaceOnGround(a, pa, camPos0);
                    PlaceOnGround(b, pb, camPos0);
                    if (_ctrl.HeroTransform != null) { PlaceOnGround(_ctrl.HeroTransform, ph, sp.Pos + (ph - sp.Pos) * 3f); _ctrl.HeroTransform.rotation = Quaternion.LookRotation(Flat(sp.Pos - ph).normalized); }
                    MoveHeroFollowers(ph);
                    _cam.transform.position = focus - camRot * Vector3.forward * _ctrl.CameraDistance;
                    _cam.transform.LookAt(focus + Vector3.up * 1.1f);
                    yield return null;
                }
                string tag = $"{s}_{idx:00}_{sp.Kind}_{Safe(sp.Name)}";
                Render(Path.Combine(outDir, tag + ".png"));
                RenderMask(a, Path.Combine(outDir, tag + "__maskA.png"));
                RenderMask(b, Path.Combine(outDir, tag + "__maskB.png"));
                _log.AppendLine(string.Format(Inv, "{0} src={1} @{2} A={3}@{4:F1}m B={5}@{6:F1}m hero={7} activeLights={8} areaScale={9:F2} litAtHero={10:F2}",
                    tag, sp.Name, sp.Pos.ToString("F1"), a.name, Flat(a.position - sp.Pos).magnitude, b.name, Flat(b.position - sp.Pos).magnitude,
                    _ctrl.HeroTransform != null ? _ctrl.HeroTransform.position.ToString("F1") : "-", ActiveLights(sp.Pos), KharDunEnvLight.AreaBudgetScale, KharDunEnvLight.EnvLightAtFocus));
            }
            foreach (var kv in home) if (kv.Key != null) kv.Key.SetPositionAndRotation(kv.Value.Item1, kv.Value.Item2);
            _ctrl.enabled = true;
        }

        private static void MoveHeroFollowers(Vector3 hero)
        {
            foreach (var n in new[] { "DarkAbyss_HeroLanternLight", "DarkAbyss_HeroWarmRimLight" })
            {
                var go = GameObject.Find(n);
                if (go == null) continue;
                var p = go.transform.position; go.transform.position = new Vector3(hero.x, p.y, hero.z);
            }
        }

        private void SetHero(Vector3 p, Vector3 look)
        {
            var f = typeof(KharDunSceneRuntimeController).GetField("_currentHeroGroundY", BindingFlags.NonPublic | BindingFlags.Instance);
            f?.SetValue(_ctrl, p.y);
            _ctrl.CameraFocusPoint = p;
            if (_ctrl.HeroTransform != null)
            {
                Vector3 d = look - p; d.y = 0f;
                if (d.sqrMagnitude > 1e-4f) _ctrl.HeroTransform.rotation = Quaternion.LookRotation(d.normalized);
            }
        }

        private string ActiveLights(Vector3 p)
        {
            int n = 0; var sb = new StringBuilder();
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional || !l.enabled || !l.gameObject.activeInHierarchy || l.intensity <= 0.01f) continue;
                n++;
                float d = Flat(l.transform.position - p).magnitude;
                if (d < 9f) sb.Append(string.Format(Inv, "[{0} I={1:F1} R={2:F1} d={3:F1}{4}]", l.name, l.intensity, l.range, d, l.shadows != LightShadows.None ? " SH" : ""));
            }
            return n + " " + sb;
        }

        private static string Safe(string n) { string r = Regex.Replace(n ?? "x", "[^A-Za-z0-9]+", ""); return r.Substring(0, Math.Min(18, r.Length)); }
        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        private void InvokeIfExists(string type, string method, params object[] args)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType(type);
                if (t == null) continue;
                var m = t.GetMethod(method, BindingFlags.Public | BindingFlags.Static);
                if (m != null) m.Invoke(null, args);
                return;
            }
            _log.AppendLine($"  ({type} ausente)");
        }

        private List<Src> CollectSources()
        {
            var list = new List<Src>();
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                string n = t.name;
                if (n.StartsWith("Light_", StringComparison.Ordinal)) continue;
                bool crystal = false;
                foreach (var k in CrystalKeys) if (n.StartsWith(k, StringComparison.OrdinalIgnoreCase)) { crystal = true; break; }
                if (crystal)
                {
                    bool parentToo = false;
                    for (var p = t.parent; p != null; p = p.parent) foreach (var k in CrystalKeys) if (p.name.StartsWith(k, StringComparison.OrdinalIgnoreCase)) parentToo = true;
                    if (!parentToo) list.Add(new Src { Kind = "cristal", Name = n, Pos = t.position });
                    continue;
                }
                if (n == "Chamas" && t.parent != null && t.parent.Find("Brasas") != null)
                    list.Add(new Src { Kind = "fogo", Name = t.parent.name, Pos = t.parent.position });
            }
            foreach (var l in UnityEngine.Object.FindObjectsByType<KharDunEnvLight>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (l.LightMode == KharDunEnvLight.Mode.Torch)
                {
                    Vector3 p = l.transform.position; p.y = GroundY(p);
                    list.Add(new Src { Kind = "tocha", Name = l.transform.parent != null ? l.transform.parent.name : l.name, Pos = p });
                }
            return list;
        }

        /// <summary>Por zona da atmosfera: cristal, fogo/tocha, cristal — o mais perto do centro da zona, com chão andável ao lado.</summary>
        private List<Src> PickSpots(List<Src> srcs, string s)
        {
            int max = int.TryParse(Env("PD_LC_MAX", "9"), out int mx) ? mx : 9;
            var atmo = UnityEngine.Object.FindFirstObjectByType<KharDunZoneAtmosphere>();
            var res = new List<Src>();
            var used = new HashSet<int>();
            Vector3 axis = atmo != null && atmo.AxisDirection.sqrMagnitude > 1e-6f ? atmo.AxisDirection.normalized : Vector3.right;
            var keys = atmo != null && atmo.Keys.Length > 0 ? atmo.Keys : new[] { new KharDunAtmosphereKey { Name = "all", AxisValue = 0f } };
            foreach (var kind in new[] { "cristal", "fogo|tocha", "cristal" })
                foreach (var k in keys)
                {
                    if (res.Count >= max) break;
                    int best = -1; float bd = float.MaxValue;
                    for (int i = 0; i < srcs.Count; i++)
                    {
                        if (used.Contains(i) || kind.IndexOf(srcs[i].Kind, StringComparison.Ordinal) < 0) continue;
                        if (!HasWalkable(srcs[i].Pos)) continue;
                        bool nearUsed = false;
                        foreach (var r in res) if (Vector3.Distance(r.Pos, srcs[i].Pos) < 6f) nearUsed = true;
                        if (nearUsed) continue;
                        float d = Mathf.Abs(Vector3.Dot(srcs[i].Pos, axis) - k.AxisValue);
                        if (d < bd) { bd = d; best = i; }
                    }
                    if (best >= 0) { used.Add(best); res.Add(srcs[best]); }
                }
            return res;
        }

        private bool HasWalkable(Vector3 p) => _ctrl.NavGraph != null && _ctrl.NavGraph.WorldToCell(p.x, p.z, out int gx, out int gy) && _ctrl.NavGraph.FindNearestWalkable(gx, gy, 3, out _, out _);
        private float GroundY(Vector3 p) => _ctrl.NavGraph != null && _ctrl.NavGraph.WorldToCell(p.x, p.z, out int gx, out int gy) ? _ctrl.NavGraph.CellWorldY(gx, gy) : 0f;

        private Vector3 Snap(Vector3 p)
        {
            var nav = _ctrl.NavGraph;
            if (nav != null && nav.WorldToCell(p.x, p.z, out int gx, out int gy) && nav.FindNearestWalkable(gx, gy, 4, out int nx, out int ny))
            {
                if (nx == gx && ny == gy) return new Vector3(p.x, nav.CellWorldY(gx, gy), p.z);
                return new Vector3(nav.CellCenterX(nx), nav.CellWorldY(nx, ny), nav.CellCenterZ(ny));
            }
            return p;
        }

        private static void PlaceOnGround(Transform m, Vector3 p, Vector3 camPos)
        {
            Vector3 d = camPos - p; d.y = 0f;
            if (d.sqrMagnitude > 1e-4f) m.rotation = Quaternion.LookRotation(d.normalized);
            m.position = p;
            if (HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(m, out Bounds b))
                m.position += Vector3.up * (p.y - b.min.y);
        }

        private void Render(string path)
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var prevT = _cam.targetTexture; Rect prevRect = _cam.rect;
            _cam.rect = new Rect(0f, 0f, 1f, 1f);
            _cam.targetTexture = rt; _cam.aspect = W / (float)H; _cam.Render();
            _cam.targetTexture = prevT; _cam.rect = prevRect; _cam.ResetAspect();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev; rt.Release(); UnityEngine.Object.Destroy(rt);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
        }

        private void RenderMask(Transform mon, string path)
        {
            if (_maskMat == null) { _maskMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); _maskMat.SetColor("_BaseColor", Color.white); }
            var mine = new HashSet<Renderer>();
            foreach (var r in mon.GetComponentsInChildren<Renderer>(false))
                if (!(r is ParticleSystemRenderer) && !(r is LineRenderer) && !(r is TrailRenderer)) mine.Add(r);
            var off = new Dictionary<Renderer, bool>();
            var mats = new Dictionary<Renderer, Material[]>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                off[r] = r.forceRenderingOff;
                if (mine.Contains(r))
                {
                    mats[r] = r.sharedMaterials;
                    var w = new Material[r.sharedMaterials.Length]; for (int i = 0; i < w.Length; i++) w[i] = _maskMat;
                    r.sharedMaterials = w;
                }
                else r.forceRenderingOff = true;
            }
            var data = _cam.GetUniversalAdditionalCameraData();
            bool pp = data.renderPostProcessing; var cf = _cam.clearFlags; var bg = _cam.backgroundColor; bool fog = RenderSettings.fog;
            data.renderPostProcessing = false; _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = Color.black; RenderSettings.fog = false;
            try { Render(path); }
            finally
            {
                data.renderPostProcessing = pp; _cam.clearFlags = cf; _cam.backgroundColor = bg; RenderSettings.fog = fog;
                foreach (var kv in off) if (kv.Key != null) kv.Key.forceRenderingOff = kv.Value;
                foreach (var kv in mats) if (kv.Key != null) kv.Key.sharedMaterials = kv.Value;
            }
        }
    }
}
