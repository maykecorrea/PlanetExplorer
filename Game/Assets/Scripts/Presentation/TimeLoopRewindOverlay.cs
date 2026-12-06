using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Rebobinamento do laço temporal ao morrer (~2,15 s, tempo não escalado):
    /// distorção + dessaturação com o par ouro/ciano de <c>ora_rollback</c>, scanlines,
    /// VFX da Espiral já existente e uma linha no tom do Éter/Disco.
    /// Sem Animator Controller e sem shader novo — tudo montado em runtime a partir de Resources/código.
    /// </summary>
    public sealed class TimeLoopRewindOverlay : MonoBehaviour
    {
        public const float DurationSeconds = 2.15f;
        public const float MidRestoreAtSeconds = 0.45f;

        // ora_rollback: CharacterActionProfileCatalog Hex("#FFD966") / Hex("#2AF5D2")
        public static readonly Color Gold = new Color(1f, 0.85098f, 0.4f, 1f);
        public static readonly Color Cyan = new Color(0.1647f, 0.9608f, 0.8235f, 1f);

        public static bool IsPlaying { get; private set; }

        // Entrar em Play com "Domain Reload" desligado não pode herdar IsPlaying/instância destruída da sessão anterior
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { IsPlaying = false; _instance = null; }

        private static TimeLoopRewindOverlay _instance;

        private Action _midRestore;
        private Action _onComplete;
        private float _elapsed;
        private bool _midFired;
        private Canvas _canvas;
        private CanvasGroup _group;
        private Image _wash;
        private Image _chromaGold;
        private Image _chromaCyan;
        private Image _scanlines;
        private Image _vignette;
        private Text _lore;
        private readonly List<ColorAdjSnapshot> _adjSnapshots = new List<ColorAdjSnapshot>();

        private struct ColorAdjSnapshot
        {
            public ColorAdjustments Adj;
            public bool WasActive;
            public bool HadFilter;
            public Color Filter;
            public bool HadSat;
            public float Saturation;
            public bool HadContrast;
            public float Contrast;
            public bool HadExposure;
            public float Exposure;
        }

        /// <summary>
        /// Dispara o efeito. Se já estiver tocando, não reinicia (evita camada dupla com o evento de morte).
        /// </summary>
        public static void Play(string loreLine, Action midRestore = null, Action onComplete = null)
        {
            if (IsPlaying && _instance != null)
                return;

            var host = _instance;
            if (host == null)
            {
                var go = new GameObject("TimeLoopRewindOverlay");
                DontDestroyOnLoad(go);
                host = go.AddComponent<TimeLoopRewindOverlay>();
                _instance = host;
            }

            host.Begin(loreLine, midRestore, onComplete);
        }

        private void Begin(string loreLine, Action midRestore, Action onComplete)
        {
            _midRestore = midRestore;
            _onComplete = onComplete;
            _elapsed = 0f;
            _midFired = false;
            IsPlaying = true;

            EnsureUi();
            if (_lore != null)
                _lore.text = string.IsNullOrEmpty(loreLine)
                    ? LocalizationCatalog.Get("checkpoint.rewind.line")
                    : loreLine;

            _group.alpha = 0f;
            _canvas.gameObject.SetActive(true);
            CaptureAndApplyColorAdjustments();
            PlayWorldEffects();

            var audio = GameAudioManager.Instance;
            if (audio != null)
                audio.PlaySfx(GameSfxKind.TimeLoopRewind, 0.9f);
        }

        private void Update()
        {
            if (!IsPlaying) return;

            _elapsed += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(_elapsed / DurationSeconds);
            ApplyVisuals(u);

            if (!_midFired && _elapsed >= MidRestoreAtSeconds)
            {
                _midFired = true;
                try { _midRestore?.Invoke(); }
                catch (Exception ex) { Debug.LogWarning("[TimeLoopRewind] mid-restore: " + ex.Message); }
            }

            if (_elapsed >= DurationSeconds)
                Finish();
        }

        private void ApplyVisuals(float u)
        {
            // Entra rápido, segura, sai no último quarto — cobre o snap do rewind.
            float fadeIn = Mathf.Clamp01(u / 0.18f);
            float fadeOut = u < 0.78f ? 1f : 1f - Mathf.Clamp01((u - 0.78f) / 0.22f);
            float envelope = fadeIn * fadeOut;
            if (_group != null) _group.alpha = envelope;

            float pulse = 0.5f + 0.5f * Mathf.Sin(_elapsed * 11.5f);
            if (_wash != null)
                _wash.color = Color.Lerp(new Color(Gold.r, Gold.g, Gold.b, 0.10f),
                    new Color(Cyan.r, Cyan.g, Cyan.b, 0.16f), pulse) * new Color(1f, 1f, 1f, envelope);

            float shift = (0.6f + 0.4f * pulse) * 18f;
            if (_chromaGold != null)
            {
                _chromaGold.rectTransform.anchoredPosition = new Vector2(-shift, shift * 0.25f);
                var c = Gold; c.a = 0.10f * envelope; _chromaGold.color = c;
            }
            if (_chromaCyan != null)
            {
                _chromaCyan.rectTransform.anchoredPosition = new Vector2(shift, -shift * 0.2f);
                var c = Cyan; c.a = 0.12f * envelope; _chromaCyan.color = c;
            }
            if (_scanlines != null)
            {
                _scanlines.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Repeat(_elapsed * 140f, 8f));
                var c = Color.black; c.a = 0.22f * envelope; _scanlines.color = c;
            }
            if (_vignette != null)
            {
                var c = new Color(0.02f, 0.06f, 0.08f, 0.55f * envelope);
                _vignette.color = c;
            }
            if (_lore != null)
            {
                var c = Color.Lerp(Gold, Cyan, 0.35f + 0.2f * pulse);
                c.a = Mathf.Clamp01(envelope * 1.15f);
                _lore.color = c;
            }
        }

        private void Finish()
        {
            if (!_midFired)
            {
                _midFired = true;
                try { _midRestore?.Invoke(); }
                catch (Exception ex) { Debug.LogWarning("[TimeLoopRewind] late mid-restore: " + ex.Message); }
            }

            RestoreColorAdjustments();
            if (_canvas != null) _canvas.gameObject.SetActive(false);
            IsPlaying = false;
            var done = _onComplete;
            _midRestore = null;
            _onComplete = null;
            try { done?.Invoke(); }
            catch (Exception ex) { Debug.LogWarning("[TimeLoopRewind] complete: " + ex.Message); }
        }

        private void PlayWorldEffects()
        {
            Vector3 pos = Vector3.zero;
            var cam = Camera.main;
            if (cam != null) pos = cam.transform.position + cam.transform.forward * 6f;
            AetherMagicArtEffect3DController.PlaySkillEffect("ora_rollback", pos, pos, this);
            VisceralCombatImpactController.SpawnRealityDistortionCastStart(
                pos, Cyan, maxRadius: 5.2f, duration: 0.72f, distortionStrength: 0.06f);
        }

        private void CaptureAndApplyColorAdjustments()
        {
            RestoreColorAdjustments();
            var volumes = FindObjectsByType<Volume>(FindObjectsSortMode.None);
            Color tint = Color.Lerp(Gold, Cyan, 0.42f);
            tint = new Color(Mathf.Lerp(tint.r, 0.85f, 0.25f), Mathf.Lerp(tint.g, 0.92f, 0.2f), 1f);
            for (int i = 0; i < volumes.Length; i++)
            {
                var vol = volumes[i];
                if (vol == null) continue;
                var profile = vol.profile != null ? vol.profile : vol.sharedProfile;
                if (profile == null) continue;
                if (!profile.TryGet(out ColorAdjustments adj) || adj == null) continue;

                var snap = new ColorAdjSnapshot
                {
                    Adj = adj,
                    WasActive = adj.active,
                    HadFilter = adj.colorFilter.overrideState,
                    Filter = adj.colorFilter.value,
                    HadSat = adj.saturation.overrideState,
                    Saturation = adj.saturation.value,
                    HadContrast = adj.contrast.overrideState,
                    Contrast = adj.contrast.value,
                    HadExposure = adj.postExposure.overrideState,
                    Exposure = adj.postExposure.value
                };
                _adjSnapshots.Add(snap);

                adj.active = true;
                adj.saturation.Override(-38f);
                adj.contrast.Override(18f);
                adj.postExposure.Override(-0.12f);
                adj.colorFilter.Override(tint);
            }
        }

        private void RestoreColorAdjustments()
        {
            for (int i = 0; i < _adjSnapshots.Count; i++)
            {
                var s = _adjSnapshots[i];
                if (s.Adj == null) continue;
                s.Adj.active = s.WasActive;
                if (s.HadFilter) s.Adj.colorFilter.Override(s.Filter);
                else s.Adj.colorFilter.overrideState = false;
                if (s.HadSat) s.Adj.saturation.Override(s.Saturation);
                else s.Adj.saturation.overrideState = false;
                if (s.HadContrast) s.Adj.contrast.Override(s.Contrast);
                else s.Adj.contrast.overrideState = false;
                if (s.HadExposure) s.Adj.postExposure.Override(s.Exposure);
                else s.Adj.postExposure.overrideState = false;
            }
            _adjSnapshots.Clear();
        }

        private void OnDestroy()
        {
            if (IsPlaying) RestoreColorAdjustments();
            if (_instance == this)
            {
                _instance = null;
                IsPlaying = false;
            }
        }

        private void EnsureUi()
        {
            if (_canvas != null) return;

            var root = new GameObject("TimeLoopRewindCanvas", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            _canvas = root.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 920;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            root.AddComponent<GraphicRaycaster>();
            _group = root.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;

            _wash = CreateFullImage(root.transform, "Wash", MakeSolidTexture(Color.white));
            _chromaGold = CreateFullImage(root.transform, "ChromaGold", MakeSoftVignette(true));
            _chromaCyan = CreateFullImage(root.transform, "ChromaCyan", MakeSoftVignette(true));
            _vignette = CreateFullImage(root.transform, "Vignette", MakeSoftVignette(false));
            _scanlines = CreateFullImage(root.transform, "Scanlines", MakeScanlineTexture());
            _scanlines.type = Image.Type.Tiled;
            var scanRt = _scanlines.rectTransform;
            scanRt.sizeDelta = new Vector2(0f, 8f);
            scanRt.offsetMin = new Vector2(0f, -8f);
            scanRt.offsetMax = new Vector2(0f, 8f);

            var loreGo = new GameObject("LoreLine", typeof(RectTransform));
            loreGo.transform.SetParent(root.transform, false);
            var loreRt = loreGo.GetComponent<RectTransform>();
            loreRt.anchorMin = new Vector2(0.12f, 0.38f);
            loreRt.anchorMax = new Vector2(0.88f, 0.58f);
            loreRt.offsetMin = Vector2.zero;
            loreRt.offsetMax = Vector2.zero;
            _lore = loreGo.AddComponent<Text>();
            _lore.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _lore.fontSize = 36;
            _lore.alignment = TextAnchor.MiddleCenter;
            _lore.horizontalOverflow = HorizontalWrapMode.Wrap;
            _lore.verticalOverflow = VerticalWrapMode.Overflow;
            _lore.raycastTarget = false;
            _lore.color = Gold;
        }

        private static Image CreateFullImage(Transform parent, string name, Texture2D tex)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;
            if (tex != null)
                img.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 16f, 0, SpriteMeshType.FullRect);
            return img;
        }

        private static Texture2D MakeSolidTexture(Color color)
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixel(0, 0, color);
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D MakeScanlineTexture()
        {
            var tex = new Texture2D(1, 8, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Point;
            for (int y = 0; y < 8; y++)
            {
                bool line = y == 0 || y == 1;
                tex.SetPixel(0, y, line ? new Color(0f, 0f, 0f, 0.55f) : new Color(0f, 0f, 0f, 0f));
            }
            tex.Apply(false, false);
            return tex;
        }

        private static Texture2D MakeSoftVignette(bool inverted)
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            float cx = (s - 1) * 0.5f, cy = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = (x - cx) / cx;
                    float ny = (y - cy) / cy;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = inverted
                        ? Mathf.Clamp01(1f - d * 0.85f)
                        : Mathf.Clamp01((d - 0.35f) / 0.75f);
                    a = a * a;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply(false, false);
            return tex;
        }
    }
}
