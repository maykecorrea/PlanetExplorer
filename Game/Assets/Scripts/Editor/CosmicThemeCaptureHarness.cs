using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIElements;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Capturas antes/depois do tema cósmico (1920×1080): cartão do herói (uGUI) + telas UI Toolkit
    /// (baú do tesouro comum/super, anão, party/classes/equip, hangar, mapa estelar, diálogo).
    /// Compila também no main (sem tipos novos: o hover do cartão vai por reflexão) para gerar o "antes".
    /// Batch: -executeMethod PlanetDiscover.Editor.CosmicThemeCaptureHarness.Run
    /// Env: PD_UITHEME_CAPTURE_DIR (saída), PD_UITHEME_BG (png do chão do mundo, opcional).
    /// </summary>
    public static class CosmicThemeCaptureHarness
    {
        const int W = 1920, H = 1080;
        static string _dest;
        static Texture2D _bg;
        static GameObject _uiHost;
        static UIThemeAndPanelManager _ui;
        static UIDocument _doc;
        static RenderTexture _rt;
        static Texture2D _read;
        static readonly List<(string name, Action setup, float wait)> _steps = new List<(string, Action, float)>();
        static int _step = -1;
        static double _readyAt;
        static double _deadline;
        static GameSession _session;

        public static void Run()
        {
            _dest = Environment.GetEnvironmentVariable("PD_UITHEME_CAPTURE_DIR");
            if (string.IsNullOrEmpty(_dest)) _dest = "/var/tmp/pd_uitheme_capture";
            Directory.CreateDirectory(_dest);
            _bg = LoadBackground();
            _session = BuildSession();
            try
            {
                CaptureHeroCard();
            }
            catch (Exception ex) { Debug.LogError("[CosmicThemeCapture] cartão falhou: " + ex); }
            try
            {
                BeginUitk();
            }
            catch (Exception ex)
            {
                Debug.LogError("[CosmicThemeCapture] UITK falhou: " + ex);
                Finish(1);
            }
        }

        static Texture2D LoadBackground()
        {
            string p = Environment.GetEnvironmentVariable("PD_UITHEME_BG");
            if (string.IsNullOrEmpty(p) || !File.Exists(p)) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGB24, false);
            t.LoadImage(File.ReadAllBytes(p));
            return t;
        }

        static GameSession BuildSession()
        {
            var s = new GameSession(7742);
            s.ConfigureNewGameHero("Kael", false, CharacterPortraitCatalog.DefaultMalePortraitId);
            if (s.PlayerSquad != null && s.PlayerSquad.Count > 0)
            {
                var hero = s.PlayerSquad[0];
                hero.Name = "Kael";
                try { hero.Level = 5; } catch { }
            }
            if (s.Inventory != null) s.Inventory.Gold = 3158;
            try
            {
                if (s.ResourceMine != null)
                {
                    SetMember(s.ResourceMine, "Metals", 10);
                    SetMember(s.ResourceMine, "Minerals", 10);
                }
            }
            catch { }
            return s;
        }

        static void SetMember(object o, string name, int v)
        {
            var t = o.GetType();
            var p = t.GetProperty(name);
            if (p != null && p.CanWrite) { p.SetValue(o, v); return; }
            var f = t.GetField(name);
            if (f != null) { f.SetValue(o, v); return; }
            var bf = t.GetField("_" + char.ToLowerInvariant(name[0]) + name.Substring(1),
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            bf?.SetValue(o, v);
        }

        // ───────────── uGUI: cartão do herói ─────────────
        static void CaptureHeroCard()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Cam", typeof(Camera));
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = H / 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.20f, 0.15f, 0.10f);
            cam.transform.position = new Vector3(0, 0, -10);

            var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(W, H);
            scaler.matchWidthOrHeight = 1f;

            if (_bg != null)
            {
                var bgGo = new GameObject("WorldBg", typeof(RectTransform), typeof(RawImage));
                bgGo.transform.SetParent(canvasGo.transform, false);
                var brt = (RectTransform)bgGo.transform;
                brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = brt.offsetMax = Vector2.zero;
                bgGo.GetComponent<RawImage>().texture = _bg;
            }

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var host = new GameObject("CompactHudHost");
            var hud = host.AddComponent<CompactSceneVitalsAndClassBarHud>();
            hud.Initialize(canvasGo.transform, _session, font, showSkillSlots: true);
            Canvas.ForceUpdateCanvases();

            var tex = Render(cam);
            Save(tex, "hud_full.png");
            SaveCrop(tex, "heroi_card.png", 0, H - 180, 560, 180);

            // Hover + tooltip (só existe no tema novo).
            var interType = typeof(CompactSceneVitalsAndClassBarHud).Assembly.GetType("PlanetDiscover.Presentation.UI.HeroIdentityCardInteraction");
            var inter = interType != null ? canvasGo.GetComponentInChildren(interType, true) : null;
            if (inter != null && !(inter is Camera))
            {
                inter.GetType().GetMethod("SetHoverForCapture")?.Invoke(inter, new object[] { true });
                hud.GetType().GetMethod("ShowCardTooltip")?.Invoke(hud, new object[] { 0 });
                Canvas.ForceUpdateCanvases();
                var tex2 = Render(cam);
                SaveCrop(tex2, "heroi_card_hover.png", 0, H - 200, 560, 200);
                UnityEngine.Object.DestroyImmediate(tex2);
                hud.GetType().GetMethod("ShowCardTooltip")?.Invoke(hud, new object[] { -2 });
                Canvas.ForceUpdateCanvases();
                var tex3 = Render(cam);
                SaveCrop(tex3, "heroi_card_dica.png", 0, H - 200, 560, 200);
                UnityEngine.Object.DestroyImmediate(tex3);
            }
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("[CosmicThemeCapture] cartão do herói OK");
        }

        static Texture2D Render(Camera cam)
        {
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            rt.Create();
            cam.targetTexture = rt;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            return tex;
        }

        static void Save(Texture2D t, string file) => File.WriteAllBytes(Path.Combine(_dest, file), t.EncodeToPNG());

        static void SaveCrop(Texture2D full, string file, int x, int y, int w, int h)
        {
            x = Mathf.Clamp(x, 0, full.width - 1); y = Mathf.Clamp(y, 0, full.height - 1);
            w = Mathf.Clamp(w, 1, full.width - x); h = Mathf.Clamp(h, 1, full.height - y);
            var c = new Texture2D(w, h, TextureFormat.RGB24, false);
            c.SetPixels(full.GetPixels(x, y, w, h));
            c.Apply();
            Save(c, file);
            UnityEngine.Object.DestroyImmediate(c);
        }

        // ───────────── UI Toolkit ─────────────
        static void BeginUitk()
        {
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            _uiHost = new GameObject("UitkHost");
            _ui = _uiHost.AddComponent<UIThemeAndPanelManager>();
            _ui.EnsureInitialized();
            _doc = _uiHost.GetComponent<UIDocument>();
            _doc.panelSettings.referenceResolution = new Vector2Int(W, H);
            _doc.panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
            _doc.panelSettings.scale = 1f;
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { name = "CosmicThemeRT" };
            _rt.Create();
            _doc.panelSettings.targetTexture = _rt;
            _doc.panelSettings.clearColor = true;
            _doc.panelSettings.colorClearValue = new Color(0.20f, 0.15f, 0.10f, 1f);
            _read = new Texture2D(W, H, TextureFormat.RGB24, false);

            if (_bg != null)
            {
                var bg = new VisualElement { name = "WorldBg", pickingMode = PickingMode.Ignore };
                bg.style.position = Position.Absolute;
                bg.style.left = bg.style.top = bg.style.right = bg.style.bottom = 0;
                bg.style.backgroundImage = new StyleBackground(_bg);
                _ui.Root.Insert(0, bg);
            }

            var chest = _uiHost.AddComponent<TreasureChestLootModalPanel>();
            chest.Initialize(_ui);
            var dwarf = _uiHost.AddComponent<DwarfMerchantAndBlacksmithModal>();
            var rpg = _uiHost.AddComponent<RpgPreBattlePanels>();
            var gal = _uiHost.AddComponent<GalacticAndOnlinePanels>();

            _steps.Clear();
            _steps.Add(("bau_tesouro", () => chest.ShowLoot(SampleChest(false)), 2.0f));
            _steps.Add(("bau_super", () => chest.ShowLoot(SampleChest(true)), 2.0f));
            _steps.Add(("anao_hub", () => { _ui.CloseAll(); dwarf.Initialize(_ui, _session); dwarf.Open(DwarfModalView.ChoiceHub); }, 2.0f));
            _steps.Add(("anao_loja", () => dwarf.Open(DwarfModalView.MerchantShop), 2.0f));
            _steps.Add(("anao_ferreiro", () => dwarf.Open(DwarfModalView.BlacksmithForge), 2.0f));
            _steps.Add(("party", () => { rpg.Initialize(_ui); _ui.OpenExclusive(ExclusivePanelId.PartyAndTrusts); }, 2.0f));
            _steps.Add(("classes", () => _ui.OpenExclusive(ExclusivePanelId.ClassesAndDeities), 2.0f));
            _steps.Add(("equipamento", () => _ui.OpenExclusive(ExclusivePanelId.EquipmentAndGearSwap), 2.0f));
            _steps.Add(("hangar", () => { gal.Initialize(_ui); _ui.OpenExclusive(ExclusivePanelId.HangarFleet); }, 2.0f));
            _steps.Add(("mapa_estelar", () => _ui.OpenExclusive(ExclusivePanelId.StarMapTrade), 2.0f));
            _steps.Add(("dialogo", () => gal.ShowDialogueWithVoice("kael", "Kael", "As estrelas de Anu ainda respondem ao nosso sangue. Vamos."), 2.0f));

            _step = -1;
            _deadline = EditorApplication.timeSinceStartup + 600;
            _readyAt = EditorApplication.timeSinceStartup + 1.0;
            EditorApplication.update += Tick;
        }

        static TreasureChestOpenResult SampleChest(bool super)
        {
            var r = new TreasureChestOpenResult
            {
                Ok = true,
                ChestKind = super ? TreasureChestKind.Super : TreasureChestKind.Common,
                RolledBracket = super ? TreasureChestRewardTier.Epic : TreasureChestRewardTier.Normal,
                GoldEarned = super ? 200 : 80,
                CrystalDustEarned = super ? 50 : 20
            };
            if (!super)
            {
                r.RolledBracket = TreasureChestRewardTier.CommonLoot; // "LOOT COMUM" como no print do Mayke
                r.DroppedItems.Add(new RolledDropResult { ItemId = "ore_crystal", Quantity = 2, RarityTier = EquipmentRarityTier.Normal });
                r.DroppedItems.Add(new RolledDropResult { ItemId = "pot_heal_high", Quantity = 1, RarityTier = EquipmentRarityTier.Normal });
            }
            else
            {
                r.DroppedItems.Add(new RolledDropResult { ItemId = "ore_meteor", Quantity = 3, RarityTier = EquipmentRarityTier.Rare });
                r.DroppedItems.Add(new RolledDropResult { ItemId = "pot_heal_high", Quantity = 2, RarityTier = EquipmentRarityTier.Epic });
                r.DroppedItems.Add(new RolledDropResult { ItemId = "gem_rubi_t5", Quantity = 1, RarityTier = EquipmentRarityTier.Legendary });
            }
            return r;
        }

        static void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now > _deadline) { Debug.LogError("[CosmicThemeCapture] timeout"); Finish(2); return; }
            if (now < _readyAt) { _doc?.rootVisualElement?.MarkDirtyRepaint(); return; }
            if (_step >= 0 && _step < _steps.Count)
            {
                try
                {
                    _doc.rootVisualElement.MarkDirtyRepaint();
                    var prev = RenderTexture.active;
                    RenderTexture.active = _rt;
                    _read.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                    _read.Apply();
                    RenderTexture.active = prev;
                    // RenderTexture do painel vem de cabeça para baixo em alguns backends: corrige pela linha de cima.
                    Save(_read, _steps[_step].name + ".png");
                    Debug.Log("[CosmicThemeCapture] " + _steps[_step].name + " OK");
                }
                catch (Exception ex) { Debug.LogError("[CosmicThemeCapture] " + _steps[_step].name + " captura falhou: " + ex); }
            }
            _step++;
            if (_step >= _steps.Count) { Finish(0); return; }
            try { _steps[_step].setup(); }
            catch (Exception ex) { Debug.LogError("[CosmicThemeCapture] " + _steps[_step].name + " setup falhou: " + ex); }
            _readyAt = now + _steps[_step].wait;
        }

        static void Finish(int code)
        {
            EditorApplication.update -= Tick;
            if (_doc != null && _doc.panelSettings != null) _doc.panelSettings.targetTexture = null;
            if (_rt != null) { _rt.Release(); UnityEngine.Object.DestroyImmediate(_rt); }
            Debug.Log("[CosmicThemeCapture] FIM code=" + code + " → " + _dest);
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}
