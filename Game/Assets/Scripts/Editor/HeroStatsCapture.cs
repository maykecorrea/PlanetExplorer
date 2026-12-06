using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using CharacterModalTab = PlanetDiscover.Presentation.UI.CharacterModalTab;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Capturas t509u/t510u: aba Atributos (resumo completo, "+" persistente) e a placa de Poder de Combate no pedestal (contagem, faísca no anel).
    /// Env: PD_HS_DIR, PD_HS_RES (ex.: 1920x1080), PD_HS_LANG (BR|EN).
    /// Batch: -executeMethod PlanetDiscover.Editor.HeroStatsCapture.Run
    /// </summary>
    public static class HeroStatsCapture
    {
        private struct Step { public string Name; public Action Do; public double Wait; public bool Shot; }
        private static readonly List<Step> Steps = new List<Step>();
        private static float _fakeNow = -1f, _fakeBase;
        private static int _i;
        private static double _nextAt;
        private static bool _done;
        private static string _out, _tag;
        private static Vector2Int _res;
        private static float _scale = 1f;
        private static GameObject _host;
        private static UIThemeAndPanelManager _ui;
        private static SplitCharacterModalPanel _modal;
        private static Hero3DInspectionStage _stage;
        private static UIDocument _doc;
        private static RenderTexture _rt;
        private static Texture2D _read;
        private static GameSession _session;
        private static readonly StringBuilder Report = new StringBuilder();

        public static void Run()
        {
            _out = Environment.GetEnvironmentVariable("PD_HS_DIR");
            if (string.IsNullOrEmpty(_out)) _out = "/var/tmp/hero_stats_caps/shots";
            Directory.CreateDirectory(_out);
            string res = Environment.GetEnvironmentVariable("PD_HS_RES");
            if (string.IsNullOrEmpty(res)) res = "1920x1080";
            var p = res.Split('x');
            _res = new Vector2Int(int.Parse(p[0]), int.Parse(p[1]));
            string lang = (Environment.GetEnvironmentVariable("PD_HS_LANG") ?? "BR").ToUpperInvariant();
            _tag = $"{lang}_{_res.x}x{_res.y}";
            try
            {
                GameSettingsManager.SetLanguage(lang == "EN" ? GameLanguage.EN : GameLanguage.BR);
                Setup();
            }
            catch (Exception ex) { Log("setup FAIL " + ex); Finish(1); return; }
            BuildSteps();
            _nextAt = EditorApplication.timeSinceStartup + 2.0;
            EditorApplication.update += Tick;
        }

        private static void Setup()
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var cam = Camera.main;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.04f, 0.05f, 0.09f, 1f); }
            _host = new GameObject("HeroStatsCaptureHost");
            _ui = _host.AddComponent<UIThemeAndPanelManager>();
            _ui.EnsureInitialized();
            _doc = _host.GetComponent<UIDocument>();
            _session = new GameSession(4242);
            _session.ConfigureNewGameHero("Kael", false);
            _stage = _host.AddComponent<Hero3DInspectionStage>();
            _stage.EnsureBuilt();
            var hero = _session.PlayerSquad[0];
            hero.Level = 7;
            hero.UnspentAttributePoints = 12;
            _modal = _host.AddComponent<SplitCharacterModalPanel>();
            _modal.Initialize(_ui, _stage, null, null, hero, _session.Inventory, _session.MedicalBackpack);

            _rt = new RenderTexture(_res.x, _res.y, 24, RenderTextureFormat.ARGB32) { name = "HeroStatsRT", antiAliasing = 1 };
            _rt.Create();
            _read = new Texture2D(_res.x, _res.y, TextureFormat.RGBA32, false);
            var ps = _doc.panelSettings;
            ps.scaleMode = PanelScaleMode.ConstantPixelSize;
            float lw = Mathf.Log(_res.x / 1920f, 2f), lh = Mathf.Log(_res.y / 1080f, 2f);
            _scale = Mathf.Pow(2f, Mathf.Lerp(lw, lh, 0.5f));
            ps.scale = _scale;
            ps.targetTexture = _rt;
            ps.clearColor = true;
            ps.colorClearValue = new Color(0.04f, 0.05f, 0.09f, 1f);
        }

        private static void PlaqueTick()
        {
            var pl = _modal?.CombatPowerPlaqueElement;
            if (pl == null) return;
            if (_fakeNow > 0f) { pl.ExternalClock = true; pl.Tick(_fakeNow); }
            else pl.Tick(Time.realtimeSinceStartup);
        }

        private static void SparkAt(float dt) { _fakeNow = _fakeBase + dt; }

        private static ScrollView FindAttrScroll()
        {
            // O cabeçalho fica no scroll EXTERNO; o resumo e os status de combate estão no scroll INTERNO
            // (os dois se chamam character_tab_scroll). Preferir o que contém o resumo.
            foreach (var cand in _ui.Root.Query<ScrollView>().ToList())
                if (cand.Q("levelup_change_summary") != null) return cand;
            return _ui.Root.Q<ScrollView>("character_tab_scroll");
        }

        private static void ApplyScroll(ScrollView sv, float y)
        {
            if (sv == null) { Log("scroll NOT FOUND"); return; }
            sv.scrollOffset = new Vector2(0f, y);
            if (sv.verticalScroller != null)
                sv.verticalScroller.value = y <= 0f ? sv.verticalScroller.lowValue : sv.verticalScroller.highValue;
        }

        private static void ScrollAttrToBottom() => ApplyScroll(FindAttrScroll(), 99999f);

        private static void ScrollAttrToTop() => ApplyScroll(FindAttrScroll(), 0f);

        private static void ScrollAttrToCombatStats()
        {
            var sv = FindAttrScroll();
            var row = _ui.Root.Q("levelup_derived_stats_row");
            if (sv == null || row == null) { ScrollAttrToBottom(); return; }
            float y = row.worldBound.y - sv.contentViewport.worldBound.y + sv.scrollOffset.y - 8f;
            ApplyScroll(sv, Mathf.Max(0f, y));
        }

        private static void BuildSteps()
        {
            var hero = _session.PlayerSquad[0];
            void S(string n, Action a, double w, bool shot) => Steps.Add(new Step { Name = n, Do = a, Wait = w, Shot = shot });
            S("01_equip_open_cp_counting", () => _modal.Open(CharacterModalTab.Equipment), 0.4, true);
            S("02_equip_open_cp_final", () => { }, 1.5, true);
            S("03_equip_cp_gain_spark_a", () => hero.BonusFlatAtk += 40, 0.45, true);
            S("04_equip_cp_gain_spark_b", () => { }, 0.35, true);
            S("05_equip_cp_gain_spark_c", () => { }, 0.45, true);
            S("06_equip_cp_gain_settled", () => { }, 1.6, true);
            S("06b_spark_trigger_t0", () =>
            {
                _fakeBase = Time.realtimeSinceStartup + 100f; // relógio sintético, determinístico
                _fakeNow = _fakeBase; var pl = _modal.CombatPowerPlaqueElement; pl.ExternalClock = true;
                pl.Tick(_fakeBase - 1f);
                hero.BonusFlatMag += 90; pl.Refresh(_fakeBase); pl.Tick(_fakeBase);
            }, 0.2, true);
            S("06c_spark_t0.25", () => SparkAt(0.25f), 0.2, true);
            S("06d_spark_t0.45", () => SparkAt(0.45f), 0.2, true);
            S("06e_spark_t0.70", () => SparkAt(0.70f), 0.2, true);
            S("06f_spark_t0.95", () => SparkAt(0.95f), 0.2, true);
            S("06g_spark_t1.40", () => SparkAt(1.40f), 0.2, true);
            S("06h_spark_t2.40_settled", () => SparkAt(2.40f), 0.2, true);
            S("06i_back_to_real_clock", () => { _fakeNow = -1f; _modal.CombatPowerPlaqueElement.ExternalClock = false; }, 0.1, false);
            S("07_attr_open", () => _modal.Open(CharacterModalTab.Attributes), 1.0, true);
            S("08_attr_plus1_int", () => _modal.TrySpendAttributePoint(CoreAttributeType.Intelligence), 0.8, true);
            S("09_attr_plus1_int_summary_scrolled", () => ScrollAttrToBottom(), 1.0, true);
            S("10_attr_multi_draft_summary", () =>
            {
                ScrollAttrToTop();
                _modal.TrySpendAttributePoint(CoreAttributeType.Intelligence);
                _modal.TrySpendAttributePoint(CoreAttributeType.Dexterity);
                _modal.TrySpendAttributePoint(CoreAttributeType.Dexterity);
                _modal.TrySpendAttributePoint(CoreAttributeType.Stamina);
                _modal.TrySpendAttributePoint(CoreAttributeType.Intelligence);
                ScrollAttrToBottom();
            }, 1.0, true);
            S("11_attr_multi_draft_top", () => ScrollAttrToTop(), 0.5, true);
            S("12_attr_saved_top_plus_persist", () => { _modal.ConfirmAndSaveAttributeDistribution(); ScrollAttrToTop(); }, 1.6, true);
            S("13_attr_saved_summary_scrolled", () => ScrollAttrToBottom(), 0.8, true);
            S("13b_attr_saved_combat_rows", () => ScrollAttrToCombatStats(), 0.6, true);
            S("14_equip_back_cp_counting_new_total", () => _modal.Open(CharacterModalTab.Equipment), 0.4, true);
            S("15_equip_back_cp_final", () => { }, 1.5, true);
            S("16_close", () => { _modal.Close(); }, 0.2, false);
        }

        private static void Tick()
        {
            if (_done) return;
            _doc?.rootVisualElement?.MarkDirtyRepaint();
            PlaqueTick();
            if (EditorApplication.timeSinceStartup < _nextAt) return;
            try
            {
                ShotNow();
                if (_i >= Steps.Count) { Finish(0); return; }
                var st = Steps[_i];
                st.Do?.Invoke();
                foreach (var go in UnityEngine.Object.FindObjectsByType<HeroAnimationController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                { try { go.EvaluateGraphStepForBatch(0.5f); } catch { } }
                _stage?.RenderSingleFrame();
                PlaqueTick();
                // espera o 'Wait' e então captura (a captura acontece no PRÓXIMO tick após a espera)
                _pendingShot = st.Shot ? st.Name : null;
                _i++;
                _nextAt = EditorApplication.timeSinceStartup + st.Wait;
            }
            catch (Exception ex) { Log("tick FAIL " + ex); Finish(1); }
        }

        private static string _pendingShot;

        private static void ShotNow()
        {
            if (_pendingShot == null) return;
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            _stage?.RenderSingleFrame();
            PlaqueTick();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            _read.ReadPixels(new Rect(0, 0, _res.x, _res.y), 0, 0);
            _read.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(_out, $"{_tag}_{_pendingShot}.png"), _read.EncodeToPNG());
            Analyze(_pendingShot);
            _pendingShot = null;
        }

        private static void Analyze(string name)
        {
            var sb = new StringBuilder(name);
            var root = _ui.Root;
            var plaque = root.Q(CombatPowerPlaque.RootName);
            var stage = root.Q("hero_preview_stage");
            var hp = root.Q("hero_hp_bar");
            var mp = root.Q("hero_mp_bar");
            if (plaque != null && stage != null)
            {
                Rect pb = plaque.worldBound, sbnd = stage.worldBound;
                bool inside = pb.xMin >= sbnd.xMin - 1 && pb.xMax <= sbnd.xMax + 1 && pb.yMin >= sbnd.yMin - 1 && pb.yMax <= sbnd.yMax + 1;
                sb.Append($" plaque=({pb.x:0},{pb.y:0},{pb.width:0}x{pb.height:0}) insideStage={inside}");
                if (hp != null) sb.Append($" overlapsHpBar={pb.Overlaps(hp.worldBound)}");
                if (mp != null) sb.Append($" overlapsMpBar={pb.Overlaps(mp.worldBound)}");
                var val = plaque.Q<Label>("hero_combat_power_value");
                if (val != null) sb.Append($" value='{val.text}' fontSize={val.resolvedStyle.fontSize:0.0}");
            }
            else sb.Append(" PLAQUE_MISSING");
            Log(sb.ToString());
        }

        private static void Log(string line)
        {
            Report.AppendLine(line);
            Debug.Log("[HeroStatsCap] " + line);
            try { File.WriteAllText(Path.Combine(_out, $"report_{_tag}.txt"), Report.ToString()); } catch { }
        }

        private static void Finish(int code)
        {
            if (_done) return;
            _done = true;
            EditorApplication.update -= Tick;
            try
            {
                if (_doc != null && _doc.panelSettings != null) _doc.panelSettings.targetTexture = null;
                if (_rt != null) { _rt.Release(); UnityEngine.Object.DestroyImmediate(_rt); }
                if (_host != null) UnityEngine.Object.DestroyImmediate(_host);
            }
            catch { }
            Log("done code=" + code);
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}
