using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using PlanetDiscover.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Tradutor universal de UI em runtime (UGUI Text + TextMeshPro + Unity UI Toolkit VisualElement/Tooltip).
    /// - Auto-iniciado em TODAS as cenas (DontDestroyOnLoad) via RuntimeInitializeOnLoadMethod.
    /// - Aplica tradução PT-BR → Inglês automaticamente sempre que GameSettingsManager.CurrentLanguage não for Português.
    /// - Totalmente bidirecional e sem perdas (guarda o texto original PT em ConditionalWeakTable):
    ///   trocar Idioma EN ↔ PT-BR nas Configurações atualiza toda a UI instantaneamente sem precisar reiniciar o jogo!
    /// - Protege campos digitados pelo jogador (TextField / InputField / TMP_InputField) e a tela inicial de seleção de idioma.
    /// </summary>
    /// <summary>
    /// Marca (em <c>VisualElement.userData</c>) um texto que JÁ foi montado no idioma ativo por quem o criou
    /// (ex.: toast de equipar): o tradutor global não mexe nele — evita frases PT/EN misturadas palavra a palavra.
    /// </summary>
    public sealed class PreLocalizedText
    {
        public static readonly PreLocalizedText Marker = new PreLocalizedText();
        private PreLocalizedText() { }
    }

    [DefaultExecutionOrder(30000)]
    public sealed class RuntimeEnglishTextTranslator : MonoBehaviour
    {
        private sealed class TrackedEntry
        {
            public string OriginalPt;
            public string LastAppliedText;
            public GameLanguage LastAppliedLanguage = GameLanguage.BR;
            public string OriginalTooltipPt;
            public string LastAppliedTooltipText;
            public GameLanguage LastAppliedTooltipLanguage = GameLanguage.BR;
        }

        private const float CacheRefreshIntervalSeconds = 0.35f;
        private static readonly ConditionalWeakTable<object, TrackedEntry> Tracked = new ConditionalWeakTable<object, TrackedEntry>();
        private static bool _tmpReflectionResolved;
        private static Type _tmpTextType;
        private static PropertyInfo _tmpTextProperty;
        private static Type _tmpInputFieldType;
        private static PropertyInfo _tmpInputTextComponentProperty;

        private static UIDocument[] _cachedDocs = Array.Empty<UIDocument>();
        private static Text[] _cachedUiTexts = Array.Empty<Text>();
        private static Behaviour[] _cachedTmpTexts = Array.Empty<Behaviour>();
        private static float _nextCacheRefreshAt;
        private static bool _cacheDirty = true;

        private static void EnsureTmpReflection()
        {
            if (_tmpReflectionResolved) return;
            _tmpReflectionResolved = true;
            _tmpTextType = Type.GetType("TMPro.TMP_Text, Unity.TextMeshPro", throwOnError: false);
            if (_tmpTextType != null)
                _tmpTextProperty = _tmpTextType.GetProperty("text", BindingFlags.Public | BindingFlags.Instance);
            _tmpInputFieldType = Type.GetType("TMPro.TMP_InputField, Unity.TextMeshPro", throwOnError: false);
            if (_tmpInputFieldType != null)
                _tmpInputTextComponentProperty = _tmpInputFieldType.GetProperty("textComponent", BindingFlags.Public | BindingFlags.Instance);
        }

        public static RuntimeEnglishTextTranslator Instance { get; private set; }

        private GameLanguage _lastLanguage = GameLanguage.BR;
        private bool _forceImmediateSweep = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            EnsureGlobal();
        }

        public static RuntimeEnglishTextTranslator EnsureGlobal()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("PlanetDiscover_RuntimeEnglishTranslator");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<RuntimeEnglishTextTranslator>();
            return Instance;
        }

        private void OnEnable()
        {
            Instance = this;
            GameSettingsManager.EnsureLoaded();
            _lastLanguage = GameSettingsManager.CurrentLanguage;
            LocalizationCatalog.ActiveLanguage = _lastLanguage;
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            GameSettingsManager.OnSettingsChanged += HandleSettingsChanged;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            Canvas.willRenderCanvases -= HandleWillRenderCanvases;
            Canvas.willRenderCanvases += HandleWillRenderCanvases;
            _cacheDirty = true;
            _forceImmediateSweep = true;
        }

        private void OnDisable()
        {
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            Canvas.willRenderCanvases -= HandleWillRenderCanvases;
            if (Instance == this) Instance = null;
        }

        private void HandleSettingsChanged()
        {
            GameLanguage current = GameSettingsManager.CurrentLanguage;
            LocalizationCatalog.ActiveLanguage = current;
            if (current != _lastLanguage)
            {
                _lastLanguage = current;
                _cacheDirty = true;
                _forceImmediateSweep = true;
                ApplyNow(current);
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _cacheDirty = true;
            _forceImmediateSweep = true;
        }

        private void HandleWillRenderCanvases()
        {
            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            LocalizationCatalog.ActiveLanguage = lang;
            if (lang == GameLanguage.BR) return;

            if (_cacheDirty || Time.unscaledTime >= _nextCacheRefreshAt)
                RefreshComponentCache();

            ApplyToCachedUguiAndTmp(lang);
        }

        private void LateUpdate()
        {
            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            LocalizationCatalog.ActiveLanguage = lang;
            if (lang != _lastLanguage)
            {
                _lastLanguage = lang;
                _cacheDirty = true;
                _forceImmediateSweep = true;
            }

            bool isBr = lang == GameLanguage.BR;
            // Em PT-BR nativo, só precisa varrer 1x ao trocar de outro idioma -> BR para restaurar originais
            if (isBr)
            {
                if (!_forceImmediateSweep) return;
                _forceImmediateSweep = false;
                _cacheDirty = true;
                ApplyNow(lang);
                return;
            }

            // Nos demais 6 idiomas (EN, PT, FR, AL, CH, AR), roda TODO FRAME (com cache O(1)) sem flicker!
            if (_forceImmediateSweep || _cacheDirty || Time.unscaledTime >= _nextCacheRefreshAt)
            {
                _forceImmediateSweep = false;
                RefreshComponentCache();
            }

            ApplyToCachedUiDocuments(lang);
            ApplyToCachedUguiAndTmp(lang);
        }

        public static void RequestImmediateRefresh()
        {
            _cacheDirty = true;
            if (Instance != null)
                Instance._forceImmediateSweep = true;
        }

        public static void ApplyNow()
        {
            ApplyNow(GameSettingsManager.CurrentLanguage);
        }

        public static void ApplyNow(GameLanguage language)
        {
            LocalizationCatalog.ActiveLanguage = language;
            RefreshComponentCache();
            ApplyToCachedUiDocuments(language);
            ApplyToCachedUguiAndTmp(language);
        }

        private static void RefreshComponentCache()
        {
            _cacheDirty = false;
            _nextCacheRefreshAt = Time.unscaledTime + CacheRefreshIntervalSeconds;

            _cachedDocs = FindObjectsByType<UIDocument>(FindObjectsSortMode.None);
            _cachedUiTexts = FindObjectsByType<Text>(FindObjectsSortMode.None);

            EnsureTmpReflection();
            if (_tmpTextType != null && _tmpTextProperty != null)
            {
                var tmpObjects = FindObjectsByType(_tmpTextType, FindObjectsSortMode.None);
                var list = new System.Collections.Generic.List<Behaviour>(tmpObjects.Length);
                for (int i = 0; i < tmpObjects.Length; i++)
                {
                    if (tmpObjects[i] is Behaviour b && b != null)
                        list.Add(b);
                }
                _cachedTmpTexts = list.ToArray();
            }
            else
            {
                _cachedTmpTexts = Array.Empty<Behaviour>();
            }
        }

        private static void ApplyToCachedUiDocuments(GameLanguage language)
        {
            for (int i = 0; i < _cachedDocs.Length; i++)
            {
                var doc = _cachedDocs[i];
                if (doc == null || !doc.isActiveAndEnabled) continue;
                var root = doc.rootVisualElement;
                if (root != null)
                    ApplyToVisualTree(root, language);
            }
        }

        private static void ApplyToCachedUguiAndTmp(GameLanguage language)
        {
            for (int i = 0; i < _cachedUiTexts.Length; i++)
            {
                var t = _cachedUiTexts[i];
                if (t == null || !t.isActiveAndEnabled) continue;
                ApplyToTextComponent(t, language);
            }

            for (int i = 0; i < _cachedTmpTexts.Length; i++)
            {
                var b = _cachedTmpTexts[i];
                if (b == null || !b.isActiveAndEnabled) continue;
                ApplyToTmpComponent(b, language);
            }
        }

        public static void ApplyToVisualTree(VisualElement root, GameLanguage language)
        {
            if (root == null) return;
            // A tela inicial de seleção de idioma exibe intencionalmente PT e EN juntos
            if (string.Equals(root.name, "StartupLanguageSelectionRoot", StringComparison.Ordinal))
                return;

            // Nunca traduzir o valor digitado pelo usuário dentro de campos de texto (login/senha/nome do herói)
            if (root is TextField tf)
            {
                if (tf.labelElement != null)
                    ApplyToTextElement(tf.labelElement, language);
                return;
            }

            if (root is TextElement te)
            {
                // Pula o elemento interno de texto editável de TextField caso chegue aqui
                if (!te.ClassListContains("unity-text-element--inner-input-field-component"))
                    ApplyToTextElement(te, language);
            }

            if (!string.IsNullOrEmpty(root.tooltip))
            {
                ApplyToTooltip(root, language);
            }

            int childCount = root.childCount;
            for (int i = 0; i < childCount; i++)
            {
                ApplyToVisualTree(root[i], language);
            }
        }

        public static void ApplyToTextElement(TextElement element, GameLanguage language)
        {
            if (element == null) return;
            if (element.userData is PreLocalizedText) return;   // texto já montado no idioma ativo
            string current = element.text;
            if (string.IsNullOrEmpty(current)) return;

            var entry = Tracked.GetOrCreateValue(element);
            if (language == GameLanguage.BR)
            {
                if (entry.OriginalPt != null && string.Equals(current, entry.LastAppliedText, StringComparison.Ordinal))
                    element.text = entry.OriginalPt;
                entry.LastAppliedText = null;
                entry.LastAppliedLanguage = GameLanguage.BR;
                return;
            }

            bool matchesLast = ReferenceEquals(current, entry.LastAppliedText)
                || string.Equals(current, entry.LastAppliedText, StringComparison.Ordinal);
            if (matchesLast && entry.LastAppliedLanguage == language)
                return;

            string sourcePt = (entry.OriginalPt != null && matchesLast) ? entry.OriginalPt : current;
            entry.OriginalPt = sourcePt;
            string translated = LocalizationCatalog.TranslateText(sourcePt, language);
            entry.LastAppliedText = translated;
            entry.LastAppliedLanguage = language;
            if (!string.Equals(current, translated, StringComparison.Ordinal))
                element.text = translated;
        }

        private static void ApplyToTooltip(VisualElement element, GameLanguage language)
        {
            string current = element.tooltip;
            if (string.IsNullOrEmpty(current)) return;

            var entry = Tracked.GetOrCreateValue(element);
            if (language == GameLanguage.BR)
            {
                if (entry.OriginalTooltipPt != null && string.Equals(current, entry.LastAppliedTooltipText, StringComparison.Ordinal))
                    element.tooltip = entry.OriginalTooltipPt;
                entry.LastAppliedTooltipText = null;
                entry.LastAppliedTooltipLanguage = GameLanguage.BR;
                return;
            }

            bool matchesLast = string.Equals(current, entry.LastAppliedTooltipText, StringComparison.Ordinal);
            if (matchesLast && entry.LastAppliedTooltipLanguage == language)
                return;

            string sourcePt = (entry.OriginalTooltipPt != null && matchesLast) ? entry.OriginalTooltipPt : current;
            entry.OriginalTooltipPt = sourcePt;
            string translated = LocalizationCatalog.TranslateText(sourcePt, language);
            entry.LastAppliedTooltipText = translated;
            entry.LastAppliedTooltipLanguage = language;
            if (!string.Equals(current, translated, StringComparison.Ordinal))
                element.tooltip = translated;
        }

        public static void ApplyToTextComponent(Text uiText, GameLanguage language)
        {
            if (uiText == null) return;
            if (IsInsideEditableInputField(uiText)) return;

            string current = uiText.text;
            if (string.IsNullOrEmpty(current)) return;

            var entry = Tracked.GetOrCreateValue(uiText);
            if (language == GameLanguage.BR)
            {
                if (entry.OriginalPt != null && string.Equals(current, entry.LastAppliedText, StringComparison.Ordinal))
                    uiText.text = entry.OriginalPt;
                entry.LastAppliedText = null;
                entry.LastAppliedLanguage = GameLanguage.BR;
                return;
            }

            bool matchesLast = ReferenceEquals(current, entry.LastAppliedText)
                || string.Equals(current, entry.LastAppliedText, StringComparison.Ordinal);
            if (matchesLast && entry.LastAppliedLanguage == language)
                return;

            string sourcePt = (entry.OriginalPt != null && matchesLast) ? entry.OriginalPt : current;
            entry.OriginalPt = sourcePt;
            string translated = LocalizationCatalog.TranslateText(sourcePt, language);
            entry.LastAppliedText = translated;
            entry.LastAppliedLanguage = language;
            if (!string.Equals(current, translated, StringComparison.Ordinal))
                uiText.text = translated;
        }

        public static void ApplyToTmpComponent(Component tmpText, GameLanguage language)
        {
            if (tmpText == null) return;
            EnsureTmpReflection();
            if (_tmpTextType == null || _tmpTextProperty == null || !_tmpTextType.IsInstanceOfType(tmpText)) return;
            if (IsInsideEditableTmpInputField(tmpText)) return;

            string current = _tmpTextProperty.GetValue(tmpText) as string;
            if (string.IsNullOrEmpty(current)) return;

            var entry = Tracked.GetOrCreateValue(tmpText);
            if (language == GameLanguage.BR)
            {
                if (entry.OriginalPt != null && string.Equals(current, entry.LastAppliedText, StringComparison.Ordinal))
                    _tmpTextProperty.SetValue(tmpText, entry.OriginalPt);
                entry.LastAppliedText = null;
                entry.LastAppliedLanguage = GameLanguage.BR;
                return;
            }

            bool matchesLast = ReferenceEquals(current, entry.LastAppliedText)
                || string.Equals(current, entry.LastAppliedText, StringComparison.Ordinal);
            if (matchesLast && entry.LastAppliedLanguage == language)
                return;

            string sourcePt = (entry.OriginalPt != null && matchesLast) ? entry.OriginalPt : current;
            entry.OriginalPt = sourcePt;
            string translated = LocalizationCatalog.TranslateText(sourcePt, language);
            entry.LastAppliedText = translated;
            entry.LastAppliedLanguage = language;
            if (!string.Equals(current, translated, StringComparison.Ordinal))
                _tmpTextProperty.SetValue(tmpText, translated);
        }

        private static bool IsInsideEditableInputField(Text uiText)
        {
            var input = uiText.GetComponentInParent<InputField>();
            return input != null && input.textComponent == uiText;
        }

        private static bool IsInsideEditableTmpInputField(Component tmpText)
        {
            if (_tmpInputFieldType == null || _tmpInputTextComponentProperty == null) return false;
            var input = tmpText.GetComponentInParent(_tmpInputFieldType);
            if (input == null) return false;
            return ReferenceEquals(_tmpInputTextComponentProperty.GetValue(input), tmpText);
        }
    }
}
