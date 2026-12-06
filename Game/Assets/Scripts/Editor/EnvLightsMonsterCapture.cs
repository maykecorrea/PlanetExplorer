using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;
using PlanetDiscover.EditorTools;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// fx/env-lights-monsters — sonda e capturas da luz de cristais/fogo nos monstros (câmera tática do jogo, pós e
    /// atmosfera da zona). Batch: -executeMethod PlanetDiscover.Editor.EnvLightsMonsterCapture.Probe | Capture
    /// PD_LC_SCENE=A|B|C, PD_LC_OUT=/var/tmp/light_caps/&lt;fase&gt;
    /// </summary>
    public static class EnvLightsMonsterCapture
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly StringBuilder Log = new StringBuilder();
        private static KharDunSceneRuntimeController _ctrl;

        private static string Env(string k, string d) { var v = Environment.GetEnvironmentVariable(k); return string.IsNullOrEmpty(v) ? d : v; }

        private static string ScenePathOf(string s) => s == "A" ? KharDunCenarioABuilder.ScenePath : s == "B" ? KharDunCenarioBBuilder.ScenePath : KharDunCenarioCBuilder.ScenePath;

        private static void OpenAndInit(string s)
        {
            var scene = EditorSceneManager.OpenScene(ScenePathOf(s), OpenSceneMode.Single);
            if (!scene.IsValid()) throw new Exception("cena inválida " + s);
            _ctrl = UnityEngine.Object.FindFirstObjectByType<KharDunSceneRuntimeController>();
            if (_ctrl == null) throw new Exception("KharDunSceneRuntimeController ausente");
            GameSettingsManager.SetActiveCharacterProfileOverride(string.Empty);
            GameSettingsManager.SetHeroGender(HeroProtagonistGender.Male);
            var session = new GameSession();
            session.Journey.HeroCreated = true; session.Journey.HeroIsFemale = false; session.Journey.HeroName = "Kael";
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name.StartsWith("npc_", StringComparison.OrdinalIgnoreCase) && t.GetComponent<AudioSource>() == null) t.gameObject.AddComponent<AudioSource>();
            _ctrl.InitializeRuntime(session, createHudAndModals: false);
            Physics.SyncTransforms();
        }

        // =====================================================================================
        // SONDA
        // =====================================================================================
        public static void Probe()
        {
            string s = Env("PD_LC_SCENE", "C");
            string outDir = Env("PD_LC_OUT", "/var/tmp/light_caps/probe");
            int code = 0;
            try
            {
                Directory.CreateDirectory(outDir);
                OpenAndInit(s);
                Log.AppendLine($"scene {s}");
                Log.AppendLine(string.Format(Inv, "ambient mode={0} sky={1} eq={2} gr={3} int={4:F2} fog={5} fogCol={6} dens={7:F4}",
                    RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor,
                    RenderSettings.ambientIntensity, RenderSettings.fog, RenderSettings.fogColor, RenderSettings.fogDensity));
                var atmo = UnityEngine.Object.FindFirstObjectByType<KharDunZoneAtmosphere>();
                if (atmo != null) foreach (var k in atmo.Keys)
                    Log.AppendLine(string.Format(Inv, "  atmo {0} axis={1:F0} sun={2:F2} sky={3} eq={4} gr={5} exp={6:F2}", k.Name, k.AxisValue, k.SunIntensity, k.AmbientSky, k.AmbientEquator, k.AmbientGround, k.PostExposure));
                Log.AppendLine("LIGHTS");
                foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var el = l.GetComponent<KharDunEnvLight>();
                    Log.AppendLine(string.Format(Inv, "  {0} | {1} en={2}/{3} col=({4:F2},{5:F2},{6:F2}) I={7:F2} R={8:F1} sh={9} pos={10} env={11} par={12}",
                        l.name, l.type, l.enabled, l.gameObject.activeInHierarchy, l.color.r, l.color.g, l.color.b, l.intensity, l.range, l.shadows,
                        l.transform.position.ToString("F1"), el != null ? el.LightMode + "/P" + el.Priority.ToString("F1", Inv) + "/C" + el.CullDistance.ToString("F0", Inv) : "-",
                        l.transform.parent != null ? l.transform.parent.name : "-"));
                }
                var rx = new Regex("crystal|cristal|fogo|fogueir|torch|tocha|lantern|brase|brazier|forge|forja|lava|magma|vela|candle|chama", RegexOptions.IgnoreCase);
                var counts = new SortedDictionary<string, int>();
                foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (!rx.IsMatch(t.name)) continue;
                    if (t.parent != null && rx.IsMatch(t.parent.name)) continue;
                    string key = Regex.Replace(t.name, @"[_ ]?\(?\d+\)?$", "") + "  <" + (t.parent != null ? Regex.Replace(t.parent.name, @"[_ ]?\(?\d+\)?$", "") : "-") + ">";
                    counts.TryGetValue(key, out int c); counts[key] = c + 1;
                }
                Log.AppendLine("SOURCE-LIKE ROOTS");
                foreach (var kv in counts) Log.AppendLine($"  {kv.Value,3} {kv.Key}");
                Log.AppendLine("ENEMIES");
                var views = new List<KharDunWorldCombatController.SfxEnemyView>();
                _ctrl.WorldCombat?.SfxCollectEnemies(views);
                var seenMat = new HashSet<Material>();
                foreach (var v in views)
                {
                    if (v.T == null) continue;
                    Log.AppendLine(string.Format(Inv, "  {0} sp={1} pos={2} h={3:F1} layer={4}", v.T.name, v.SpeciesId, v.T.position.ToString("F1"), v.Height, LayerMask.LayerToName(v.T.gameObject.layer)));
                    foreach (var r in v.T.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r is ParticleSystemRenderer) continue;
                        foreach (var m in r.sharedMaterials)
                        {
                            if (m == null || !seenMat.Add(m)) continue;
                            Log.AppendLine("      " + DescribeMat(r, m));
                        }
                    }
                }
                if (_ctrl.WorldCombat != null && _ctrl.WorldCombat.SfxBossTransform != null) Log.AppendLine("  BOSS " + _ctrl.WorldCombat.SfxBossTransform.position.ToString("F1"));
                Log.AppendLine(string.Format(Inv, "hero={0} cam pitch={1:F0} dist={2:F0} camYaw={3:F0}", _ctrl.HeroTransform != null ? _ctrl.HeroTransform.position.ToString("F1") : "-",
                    _ctrl.CameraPitchDegrees, _ctrl.CameraDistance, _ctrl.TacticalCamera != null ? _ctrl.TacticalCamera.transform.eulerAngles.y : -1));
                var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (urp != null) Log.AppendLine(string.Format(Inv, "URP addLights={0} max={1} shadowAtlas={2} supportsAddShadows={3}", urp.additionalLightsRenderingMode, urp.maxAdditionalLightsCount, urp.additionalLightsShadowmapResolution, urp.supportsAdditionalLightShadows));
            }
            catch (Exception ex) { Debug.LogException(ex); Log.AppendLine("EXC " + ex); code = 1; }
            File.WriteAllText(Path.Combine(outDir, "probe_" + Env("PD_LC_SCENE", "C") + ".txt"), Log.ToString());
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }


        // =====================================================================================
        // CAPTURAS (câmera tática do jogo; monstros reais ao lado de cristais/fogos)
        // =====================================================================================
        private const int W = 1600, H = 900;
        private static Camera _cam;
        private static WalkGridNavGraph _nav;
        private static Material _maskMat;
        private static readonly string[] CrystalKeys = { "prop_crystal_cluster", "cristal_destino", "prop_crystal_pedestal", "prop_crystal_lantern", "ZA_prop_crystal_cluster", "cavern_crystal_bridge", "ZA_Cristal" };

        private struct Src { public string Kind; public string Name; public Vector3 Pos; }

        public static void Capture()
        {
            string s = Env("PD_LC_SCENE", "C");
            string outDir = Env("PD_LC_OUT", "/var/tmp/light_caps/before");
            int code = 0;
            var spawned = new List<GameObject>();
            try
            {
                Directory.CreateDirectory(outDir);
                SkillWorldVfx.AllowEditModeForTests = true;
                OpenAndInit(s);
                _nav = _ctrl.NavGraph;
                _cam = _ctrl.TacticalCamera != null ? _ctrl.TacticalCamera : Camera.main;
                _cam.enabled = true;
                var urp = _cam.GetComponent<UniversalAdditionalCameraData>() ?? _cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                urp.renderPostProcessing = true;
                urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                _cam.farClipPlane = Mathf.Max(_cam.farClipPlane, 300f);
                float yaw = _cam.transform.eulerAngles.y;
                var atmo = UnityEngine.Object.FindFirstObjectByType<KharDunZoneAtmosphere>();
                var dir = UnityEngine.Object.FindFirstObjectByType<KharDunLightingDirector>();

                // monstros do jogo (A/C); B não tem combate: instancia os modelos reais do jogo
                var mons = new List<Transform>();
                var views = new List<KharDunWorldCombatController.SfxEnemyView>();
                _ctrl.WorldCombat?.SfxCollectEnemies(views);
                var bySpecies = new Dictionary<string, List<Transform>>();
                foreach (var v in views)
                {
                    if (v.T == null) continue;
                    string key = v.T.name;
                    if (!bySpecies.TryGetValue(key, out var l)) bySpecies[key] = l = new List<Transform>();
                    l.Add(v.T);
                }
                // intercala espécies: [scout, crab, wolf, colosso, scout, crab...]
                for (int i = 0; i < 8; i++) foreach (var kv in bySpecies) if (i < kv.Value.Count) mons.Add(kv.Value[i]);
                if (mons.Count < 2)
                {
                    foreach (var id in new[] { "khardun_scout_strong", "monster_devorador_crosta", "monster_besta_crosta", "khardun_scout_weak" })
                    {
                        var pf = Resources.Load<GameObject>("Models/KharDun/" + id);
                        if (pf == null) continue;
                        var go = UnityEngine.Object.Instantiate(pf); go.name = id + "_Cap"; spawned.Add(go);
                        HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
                        HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(go.transform, id.Contains("devorador") ? 1.6f : 2.0f);
                        KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(go, "Models/KharDun/" + id);
                        InvokeIfExists("PlanetDiscover.Presentation.KharDunMonsterReadability", "Apply", go);
                        mons.Add(go.transform);
                    }
                }
                Log.AppendLine($"scene {s} monsters={mons.Count} species={bySpecies.Count}");

                var srcs = CollectSources();
                var spots = PickSpots(srcs, atmo, s);
                Log.AppendLine($"sources={srcs.Count} spots={spots.Count}");
                var savedPos = new Dictionary<Transform, (Vector3, Quaternion)>();
                foreach (var m in mons) savedPos[m] = (m.position, m.rotation);

                int idx = 0;
                foreach (var sp in spots)
                {
                    idx++;
                    foreach (var kv in savedPos) kv.Key.SetPositionAndRotation(kv.Value.Item1, kv.Value.Item2);
                    Quaternion camRot = Quaternion.Euler(_ctrl.CameraPitchDegrees, yaw, 0f);
                    Vector3 right = camRot * Vector3.right; right.y = 0f; right.Normalize();
                    Vector3 toCam = -(camRot * Vector3.forward); toCam.y = 0f; toCam.Normalize();
                    var a = mons[(2 * idx) % mons.Count];
                    var b = mons[(2 * idx + 1) % mons.Count];
                    Vector3 pa = Snap(sp.Pos + (right * 0.94f + toCam * 0.34f) * 3.0f);
                    Vector3 pb = Snap(sp.Pos + (-right * 0.80f + toCam * 0.60f) * 5.5f);
                    Vector3 camPos0 = sp.Pos - camRot * Vector3.forward * _ctrl.CameraDistance;
                    PlaceOnGround(a, pa, camPos0);
                    PlaceOnGround(b, pb, camPos0);
                    if (_ctrl.HeroTransform != null)
                    {
                        Vector3 ph = Snap(sp.Pos + toCam * 4.5f + right * 1.2f);
                        _ctrl.HeroTransform.position = ph;
                        _ctrl.HeroTransform.rotation = Quaternion.LookRotation(Flat(sp.Pos - ph));
                    }
                    Physics.SyncTransforms();
                    Animate(0.05f); Animate(0.25f);
                    Vector3 focus = (sp.Pos + pa + pb) / 3f;
                    Vector3 hero = _ctrl.HeroTransform != null ? _ctrl.HeroTransform.position : focus;
                    if (atmo != null) atmo.ApplyAt(hero);
                    if (dir != null) dir.ApplyAt(hero);
                    MoveHeroFollowers(hero);
                    InvokeIfExists("PlanetDiscover.Presentation.KharDunEnvLight", "EvaluateForBatch", hero, 1.3f);
                    Vector3 camPos = focus - camRot * Vector3.forward * _ctrl.CameraDistance;
                    _cam.transform.SetPositionAndRotation(camPos, camRot);
                    string tag = $"{s}_{idx:00}_{sp.Kind}_{Safe(sp.Name)}";
                    Render(Path.Combine(outDir, tag + ".png"));
                    RenderMask(a, Path.Combine(outDir, tag + "__maskA.png"));
                    RenderMask(b, Path.Combine(outDir, tag + "__maskB.png"));
                    Log.AppendLine(string.Format(Inv, "{0} src={1} @{2} zone={3} A={4}@{5:F1}m B={6}@{7:F1}m lightsNear={8}", tag, sp.Name, sp.Pos.ToString("F1"),
                        atmo != null ? atmo.Evaluate(hero).Name : "-", a.name, Vector3.Distance(Flat(a.position), Flat(sp.Pos)), b.name,
                        Vector3.Distance(Flat(b.position), Flat(sp.Pos)), LightsNear(sp.Pos, 10f)));
                }
                foreach (var kv in savedPos) if (kv.Key != null) kv.Key.SetPositionAndRotation(kv.Value.Item1, kv.Value.Item2);
            }
            catch (Exception ex) { Debug.LogException(ex); Log.AppendLine("EXC " + ex); code = 1; }
            finally { SkillWorldVfx.AllowEditModeForTests = false; foreach (var g in spawned) if (g != null) UnityEngine.Object.DestroyImmediate(g); }
            File.AppendAllText(Path.Combine(outDir, "capture_log.txt"), Log.ToString());
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        private static string Safe(string n) => Regex.Replace(n ?? "x", "[^A-Za-z0-9]+", "").Substring(0, Math.Min(18, Regex.Replace(n ?? "x", "[^A-Za-z0-9]+", "").Length));
        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v : Vector3.forward; }

        private static void InvokeIfExists(string type, string method, params object[] args)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType(type);
                if (t == null) continue;
                var m = t.GetMethod(method, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                if (m == null) { Log.AppendLine($"  ({type}.{method} ausente)"); return; }
                m.Invoke(null, args);
                return;
            }
            Log.AppendLine($"  ({type} ausente)");
        }

        private static string LightsNear(Vector3 p, float r)
        {
            var sb = new StringBuilder();
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (l.type != LightType.Point || !l.enabled) continue;
                float d = Vector3.Distance(Flat(l.transform.position), Flat(p));
                if (d > r) continue;
                sb.Append(string.Format(Inv, "[{0} I={1:F1} R={2:F1} d={3:F1}]", l.name, l.intensity, l.range, d));
            }
            return sb.ToString();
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

        private static List<Src> CollectSources()
        {
            var list = new List<Src>();
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                string n = t.name;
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

        /// <summary>Por zona da atmosfera: até 2 cristais + 1 fogo/tocha mais perto do centro da zona e com chão andável ao lado.</summary>
        private static List<Src> PickSpots(List<Src> srcs, KharDunZoneAtmosphere atmo, string s)
        {
            int max = int.TryParse(Env("PD_LC_MAX", "9"), out int mx) ? mx : 9;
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

        private static bool HasWalkable(Vector3 p) => _nav != null && _nav.WorldToCell(p.x, p.z, out int gx, out int gy) && _nav.FindNearestWalkable(gx, gy, 3, out _, out _);

        private static float GroundY(Vector3 p) => _nav != null && _nav.WorldToCell(p.x, p.z, out int gx, out int gy) ? _nav.CellWorldY(gx, gy) : 0f;

        private static Vector3 Snap(Vector3 p)
        {
            if (_nav != null && _nav.WorldToCell(p.x, p.z, out int gx, out int gy) && _nav.FindNearestWalkable(gx, gy, 4, out int nx, out int ny))
            {
                // mantém a posição pedida se a célula já é andável (só corrige a altura)
                if (nx == gx && ny == gy) return new Vector3(p.x, _nav.CellWorldY(gx, gy), p.z);
                return new Vector3(_nav.CellCenterX(nx), _nav.CellWorldY(nx, ny), _nav.CellCenterZ(ny));
            }
            return p;
        }

        private static void PlaceOnGround(Transform m, Vector3 p, Vector3 camPos)
        {
            m.rotation = Quaternion.LookRotation(Flat(camPos - p));
            m.position = p;
            Physics.SyncTransforms();
            if (HeroRuntimeSpawnAndLocomotion.TryComputeCharacterBounds(m, out Bounds b))
                m.position += Vector3.up * (p.y - b.min.y);
        }

        private static void Animate(float dt)
        {
            foreach (var a in UnityEngine.Object.FindObjectsByType<HeroAnimationController>(FindObjectsSortMode.None))
                if (a != null) a.EvaluateGraphStepForBatch(dt);
        }

        private static void Render(string path)
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var prevT = _cam.targetTexture; Rect prevRect = _cam.rect;
            _cam.rect = new Rect(0f, 0f, 1f, 1f);
            _cam.targetTexture = rt; _cam.aspect = W / (float)H; _cam.Render();
            _cam.rect = prevRect; _cam.ResetAspect();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev; _cam.targetTexture = prevT; rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        /// <summary>Máscara do monstro: só os renderers dele em branco unlit, resto desligado, sem pós/neblina.</summary>
        private static void RenderMask(Transform mon, string path)
        {
            if (_maskMat == null) { _maskMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); _maskMat.SetColor("_BaseColor", Color.white); }
            var mine = new HashSet<Renderer>();
            foreach (var r in mon.GetComponentsInChildren<Renderer>(false))
                if (!(r is ParticleSystemRenderer) && !(r is LineRenderer) && !(r is TrailRenderer)) mine.Add(r);
            var all = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            var off = new Dictionary<Renderer, bool>();
            var mats = new Dictionary<Renderer, Material[]>();
            foreach (var r in all)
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

        private static string DescribeMat(Renderer r, Material m)
        {
            var sb = new StringBuilder();
            sb.Append(r.GetType().Name).Append(' ').Append(r.name).Append(" :: ").Append(m.name).Append(" [").Append(m.shader != null ? m.shader.name : "null").Append(']');
            if (m.HasProperty("_BaseColor")) sb.Append(" base=").Append(m.GetColor("_BaseColor"));
            Texture bm = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
            if (bm != null) sb.Append(" baseMap=").Append(bm.name).Append(" avg=").Append(AvgTex(bm));
            if (m.HasProperty("_Smoothness")) sb.Append(" sm=").Append(m.GetFloat("_Smoothness").ToString("F2", Inv));
            if (m.HasProperty("_Metallic")) sb.Append(" met=").Append(m.GetFloat("_Metallic").ToString("F2", Inv));
            if (m.HasProperty("_BumpMap")) sb.Append(" nrm=").Append(m.GetTexture("_BumpMap") != null);
            if (m.HasProperty("_EmissionColor")) sb.Append(" emi=").Append(m.IsKeywordEnabled("_EMISSION")).Append(m.GetColor("_EmissionColor"));
            if (m.HasProperty("_EmissionMap")) sb.Append(" emiMap=").Append(m.GetTexture("_EmissionMap") != null ? m.GetTexture("_EmissionMap").name : "-");
            sb.Append(" mesh=").Append(r is SkinnedMeshRenderer sk && sk.sharedMesh != null ? sk.sharedMesh.name + " nrmls=" + (sk.sharedMesh.normals?.Length ?? 0) : "");
            return sb.ToString();
        }

        private static string AvgTex(Texture t)
        {
            try
            {
                var rt = RenderTexture.GetTemporary(64, 64, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                Graphics.Blit(t, rt);
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false, true);
                tex.ReadPixels(new Rect(0, 0, 64, 64), 0, 0); tex.Apply();
                RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                double r = 0, g = 0, b = 0; var px = tex.GetPixels();
                foreach (var c in px) { r += c.r; g += c.g; b += c.b; }
                UnityEngine.Object.DestroyImmediate(tex);
                int n = px.Length;
                return string.Format(Inv, "({0:F3},{1:F3},{2:F3})", r / n, g / n, b / n);
            }
            catch (Exception e) { return "err:" + e.Message; }
        }

        [MenuItem("Planet Discover/Khar-Dûn/Luz AAA/Criar material do contorno dos monstros")]
        public static void EnsureRimMaterial()
        {
            const string shaderPath = "Assets/Resources/Shaders/Monsters/PD_MonsterRimShell.shader";
            const string matPath = "Assets/Resources/Materials/Monsters/Mat_MonsterRimShell.mat";
            var sh = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
            if (sh == null) { Debug.LogError("[LuzMonstro] shader do contorno ausente: " + shaderPath); return; }
            if (!AssetDatabase.IsValidFolder("Assets/Resources/Materials/Monsters"))
            {
                if (!AssetDatabase.IsValidFolder("Assets/Resources/Materials")) AssetDatabase.CreateFolder("Assets/Resources", "Materials");
                AssetDatabase.CreateFolder("Assets/Resources/Materials", "Monsters");
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { m = new Material(sh) { name = "Mat_MonsterRimShell" }; AssetDatabase.CreateAsset(m, matPath); }
            else if (m.shader != sh) m.shader = sh;
            m.enableInstancing = true;
            m.SetColor("_RimColor", new Color(0.50f, 0.64f, 0.80f, 1f));
            m.SetFloat("_RimStrength", 0.42f);
            m.SetFloat("_RimPower", 2.6f);
            m.SetFloat("_TopBias", 0.45f);
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
        }

        public static void EnsureRimMaterialBatch()
        {
            EnsureRimMaterial();
            if (Application.isBatchMode)
                EditorApplication.Exit(AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/Monsters/Mat_MonsterRimShell.mat") != null ? 0 : 1);
        }

        /// <summary>Cria o material do contorno e captura a fase (PD_LC_OUT / PD_LC_SCENE).</summary>
        public static void AfterApplyCapture()
        {
            EnsureRimMaterial();
            Capture();
        }

    }
}
