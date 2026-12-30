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
        private static readonly ConditionalWeakTable<object, PreLocalizedText> Marked = new ConditionalWeakTable<object, PreLocalizedText>();

        private PreLocalizedText() { }

        public static void Mark(object target)
        {
            if (target == null) return;
            if (!Marked.TryGetValue(target, out _))
                Marked.Add(target, Marker);
        }

        public static void Unmark(object target)
        {
            if (target == null) return;
            Marked.Remove(target);
        }

        public static bool IsMarked(object target)
        {
            if (target == null) return false;
            if (target is VisualElement ve && ve.userData is PreLocalizedText) return true;
            return Marked.TryGetValue(target, out _);
        }
    }

    [DefaultExecutionOrder(30000)]
    public sealed class RuntimeEnglishTextTranslator : MonoBehaviour
    {
        private sealed class TrackedEntry
        {
            public string OriginalPt;
            public string DynamicSourcePt;
            public string LastAppliedText;
            public GameLanguage LastAppliedLanguage = GameLanguage.BR;
            public string OriginalTooltipPt;
            public string DynamicTooltipSourcePt;
            public string LastAppliedTooltipText;
            public GameLanguage LastAppliedTooltipLanguage = GameLanguage.BR;
        }

        private const float CacheRefreshIntervalSeconds = 0.35f;
        private const float TreeSweepIntervalSeconds = 0.08f;
        private const int MaxRootChildrenInSignature = 32;
        private static readonly ConditionalWeakTable<object, TrackedEntry> Tracked = new ConditionalWeakTable<object, TrackedEntry>();
        private static readonly System.Collections.Generic.List<Behaviour> TmpBuffer = new System.Collections.Generic.List<Behaviour>(64);
        private static bool _tmpReflectionResolved;
        private static Type _tmpTextType;
        private static PropertyInfo _tmpTextProperty;
        private static Type _tmpInputFieldType;
        private static PropertyInfo _tmpInputTextComponentProperty;

        private static UIDocument[] _cachedDocs = Array.Empty<UIDocument>();
        private static Text[] _cachedUiTexts = Array.Empty<Text>();
        private static Behaviour[] _cachedTmpTexts = Array.Empty<Behaviour>();
        private static float _nextCacheRefreshAt;
        private static float _nextUiDocSweepAt;
        private static float _nextUguiSweepAt;
        private static bool _cacheDirty = true;
        private static bool _hasMenuStateSnapshot;
        private static int _lastMenuStateSignature;
        private static bool _hasUiDocsSnapshot;
        private static int _lastUiDocsSignature;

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
        private bool _forceUiDocSweep = true;
        private bool _forceUguiSweep = true;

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
            ScheduleImmediateSweep();
        }

        private void OnDisable()
        {
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            Canvas.willRenderCanvases -= HandleWillRenderCanvases;
            if (Instance == this) Instance = null;
        }

        private void ScheduleImmediateSweep()
        {
            _cacheDirty = true;
            _nextCacheRefreshAt = 0f;
            _nextUiDocSweepAt = 0f;
            _nextUguiSweepAt = 0f;
            _forceUiDocSweep = true;
            _forceUguiSweep = true;
            _hasMenuStateSnapshot = false;
            _hasUiDocsSnapshot = false;
        }

        private void HandleSettingsChanged()
        {
            GameLanguage current = GameSettingsManager.CurrentLanguage;
            LocalizationCatalog.ActiveLanguage = current;
            if (current != _lastLanguage)
            {
                _lastLanguage = current;
                ScheduleImmediateSweep();
                ApplyNow(current);
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ScheduleImmediateSweep();
        }

        private void HandleWillRenderCanvases()
        {
            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            LocalizationCatalog.ActiveLanguage = lang;
            if (lang == GameLanguage.BR) return;

            if (CheckMenuStateChanged())
            {
                _cacheDirty = true;
                _forceUiDocSweep = true;
                _forceUguiSweep = true;
                _nextUiDocSweepAt = 0f;
                _nextUguiSweepAt = 0f;
            }

            float now = Time.unscaledTime;
            if (!_forceUguiSweep && !_cacheDirty && now < _nextUguiSweepAt)
                return;

            if (_cacheDirty || now >= _nextCacheRefreshAt)
                RefreshComponentCache();

            _forceUguiSweep = false;
            _nextUguiSweepAt = now + TreeSweepIntervalSeconds;
            ApplyToCachedUguiAndTmp(lang);
        }

        private void LateUpdate()
        {
            GameLanguage lang = GameSettingsManager.CurrentLanguage;
            LocalizationCatalog.ActiveLanguage = lang;
            if (lang != _lastLanguage)
            {
                _lastLanguage = lang;
                ScheduleImmediateSweep();
            }

            bool isBr = lang == GameLanguage.BR;
            // Em PT-BR nativo, só precisa varrer 1x ao trocar de outro idioma -> BR para restaurar originais
            if (isBr)
            {
                if (!_forceUiDocSweep && !_forceUguiSweep) return;
                ApplyNow(lang);
                return;
            }

            if (CheckMenuStateChanged())
            {
                _cacheDirty = true;
                _forceUiDocSweep = true;
                _forceUguiSweep = true;
                _nextUiDocSweepAt = 0f;
                _nextUguiSweepAt = 0f;
            }

            float now = Time.unscaledTime;
            bool docsChanged = !_forceUiDocSweep && now < _nextUiDocSweepAt && CheckUiDocsChanged();
            bool sweepDocs = _forceUiDocSweep || docsChanged || now >= _nextUiDocSweepAt;
            bool sweepUgui = _forceUguiSweep || now >= _nextUguiSweepAt;
            if (!sweepDocs && !sweepUgui && !_cacheDirty)
                return;

            // Todo fluxo que marca _force*Sweep = true também marca _cacheDirty = true;
            // evita segundo FindObjectsByType quando HandleWillRenderCanvases já atualizou o cache.
            if (_cacheDirty || now >= _nextCacheRefreshAt)
                RefreshComponentCache();

            if (sweepDocs)
            {
                _forceUiDocSweep = false;
                _nextUiDocSweepAt = now + TreeSweepIntervalSeconds;
                ApplyToCachedUiDocuments(lang);
                _lastUiDocsSignature = ComputeUiDocsSignature();
                _hasUiDocsSnapshot = true;
            }
            if (sweepUgui)
            {
                _forceUguiSweep = false;
                _nextUguiSweepAt = now + TreeSweepIntervalSeconds;
                ApplyToCachedUguiAndTmp(lang);
            }
        }

        public static void RequestImmediateRefresh()
        {
            _cacheDirty = true;
            _nextCacheRefreshAt = 0f;
            _nextUiDocSweepAt = 0f;
            _nextUguiSweepAt = 0f;
            _hasMenuStateSnapshot = false;
            _hasUiDocsSnapshot = false;
            if (Instance != null)
            {
                Instance._forceUiDocSweep = true;
                Instance._forceUguiSweep = true;
            }
        }

        public static void ApplyNow()
        {
            ApplyNow(GameSettingsManager.CurrentLanguage);
        }

        public static void ApplyNow(GameLanguage language)
        {
            LocalizationCatalog.ActiveLanguage = language;
            RefreshComponentCache();
            float nextAt = Time.unscaledTime + TreeSweepIntervalSeconds;
            _nextUiDocSweepAt = nextAt;
            _nextUguiSweepAt = nextAt;
            if (Instance != null)
            {
                Instance._forceUiDocSweep = false;
                Instance._forceUguiSweep = false;
            }
            ApplyToCachedUiDocuments(language);
            ApplyToCachedUguiAndTmp(language);
            _lastUiDocsSignature = ComputeUiDocsSignature();
            _hasUiDocsSnapshot = true;
            _lastMenuStateSignature = ComputeMenuStateSignature();
            _hasMenuStateSnapshot = true;
        }

        private static bool CheckMenuStateChanged()
        {
            int sig = ComputeMenuStateSignature();
            if (_hasMenuStateSnapshot && sig == _lastMenuStateSignature)
                return false;
            _hasMenuStateSnapshot = true;
            _lastMenuStateSignature = sig;
            return true;
        }

        private static int ComputeMenuStateSignature()
        {
            unchecked
            {
                int sig = 17;
                sig = (sig * 31) + (int)MenuOpenState.ActiveExclusivePanel;
                sig = (sig * 31) + (MenuOpenState.BigMapOpen ? 1 : 0);
                sig = (sig * 31) + (PlanetDiscover.Presentation.Input.UIInputBlocker.IsModalOpen ? 1 : 0);
                sig = (sig * 31) + (PlanetDiscover.Presentation.Input.UIInputBlocker.IsSoftMenuOpen ? 1 : 0);
                return sig;
            }
        }

        private static bool CheckUiDocsChanged()
        {
            int sig = ComputeUiDocsSignature();
            if (_hasUiDocsSnapshot && sig == _lastUiDocsSignature)
                return false;
            _hasUiDocsSnapshot = true;
            _lastUiDocsSignature = sig;
            return true;
        }

        private static int ComputeUiDocsSignature()
        {
            unchecked
            {
                int hash = 17;
                for (int i = 0; i < _cachedDocs.Length; i++)
                {
                    var doc = _cachedDocs[i];
                    if (doc == null)
                    {
                        hash = (hash * 31) + 1;
                        continue;
                    }

                    bool active = doc.isActiveAndEnabled;
                    hash = (hash * 31) + (active ? 3 : 2);
                    if (!active) continue;

                    var root = doc.rootVisualElement;
                    if (root == null) continue;

                    int childCount = root.childCount;
                    hash = (hash * 31) + childCount;
                    int limit = childCount < MaxRootChildrenInSignature ? childCount : MaxRootChildrenInSignature;
                    for (int j = 0; j < limit; j++)
                    {
                        var child = root[j];
                        if (child == null) continue;
                        hash = (hash * 31) + child.childCount;
                        hash = (hash * 31) + (child.enabledSelf ? 1 : 0);
                        hash = (hash * 31) + (int)child.style.display.value;
                        hash = (hash * 31) + (int)child.style.display.keyword;
                    }
                }
                return hash;
            }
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
                TmpBuffer.Clear();
                for (int i = 0; i < tmpObjects.Length; i++)
                {
                    if (tmpObjects[i] is Behaviour b && b != null)
                        TmpBuffer.Add(b);
                }
                _cachedTmpTexts = TmpBuffer.ToArray();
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
            if (element.userData is PreLocalizedText || PreLocalizedText.IsMarked(element)) return;   // texto já montado no idioma ativo
            string current = element.text;
            if (string.IsNullOrEmpty(current)) return;

            var entry = Tracked.GetOrCreateValue(element);
            if (TryComputeTextUpdate(entry, current, language, isTooltip: false, out string updated))
                element.text = updated;
        }

        private static void ApplyToTooltip(VisualElement element, GameLanguage language)
        {
            if (element == null) return;
            if (element.userData is PreLocalizedText || PreLocalizedText.IsMarked(element)) return;
            string current = element.tooltip;
            if (string.IsNullOrEmpty(current)) return;

            var entry = Tracked.GetOrCreateValue(element);
            if (TryComputeTextUpdate(entry, current, language, isTooltip: true, out string updated))
                element.tooltip = updated;
        }

        public static void ApplyToTextComponent(Text uiText, GameLanguage language)
        {
            if (uiText == null) return;
            if (PreLocalizedText.IsMarked(uiText)) return;
            if (IsInsideEditableInputField(uiText)) return;

            string current = uiText.text;
            if (string.IsNullOrEmpty(current)) return;

            var entry = Tracked.GetOrCreateValue(uiText);
            if (TryComputeTextUpdate(entry, current, language, isTooltip: false, out string updated))
                uiText.text = updated;
        }

        public static void ApplyToTmpComponent(Component tmpText, GameLanguage language)
        {
            if (tmpText == null) return;
            if (PreLocalizedText.IsMarked(tmpText)) return;
            EnsureTmpReflection();
            if (_tmpTextType == null || _tmpTextProperty == null || !_tmpTextType.IsInstanceOfType(tmpText)) return;
            if (IsInsideEditableTmpInputField(tmpText)) return;

            string current = _tmpTextProperty.GetValue(tmpText) as string;
            if (string.IsNullOrEmpty(current)) return;

            var entry = Tracked.GetOrCreateValue(tmpText);
            if (TryComputeTextUpdate(entry, current, language, isTooltip: false, out string updated))
                _tmpTextProperty.SetValue(tmpText, updated);
        }

        private static bool TryComputeTextUpdate(
            TrackedEntry entry,
            string current,
            GameLanguage language,
            bool isTooltip,
            out string updated)
        {
            updated = current;
            string originalPt = isTooltip ? entry.OriginalTooltipPt : entry.OriginalPt;
            string dynamicPt = isTooltip ? entry.DynamicTooltipSourcePt : entry.DynamicSourcePt;
            string lastApplied = isTooltip ? entry.LastAppliedTooltipText : entry.LastAppliedText;
            GameLanguage lastLang = isTooltip ? entry.LastAppliedTooltipLanguage : entry.LastAppliedLanguage;

            if (language == GameLanguage.BR)
            {
                string restore = dynamicPt ?? originalPt;
                bool changed = false;
                if (restore != null && string.Equals(current, lastApplied, StringComparison.Ordinal))
                {
                    if (!string.Equals(current, restore, StringComparison.Ordinal))
                    {
                        updated = restore;
                        changed = true;
                    }
                }
                else
                {
                    originalPt = current;
                    dynamicPt = null;
                }
                StoreEntry(entry, isTooltip, originalPt, dynamicPt, null, GameLanguage.BR);
                return changed;
            }

            bool matchesLast = ReferenceEquals(current, lastApplied)
                || string.Equals(current, lastApplied, StringComparison.Ordinal);
            if (matchesLast && lastLang == language)
                return false;

            string sourcePt;
            if (originalPt == null)
            {
                originalPt = current;
                dynamicPt = null;
                sourcePt = current;
            }
            else if (matchesLast)
            {
                sourcePt = dynamicPt ?? originalPt;
            }
            else if (string.Equals(current, originalPt, StringComparison.Ordinal))
            {
                dynamicPt = null;
                sourcePt = originalPt;
            }
            else
            {
                // Texto dinâmico mudou no meio da sessão: preserva OriginalPt intacto
                // para não corromper a base em trocas futuras de idioma.
                dynamicPt = current;
                sourcePt = current;
            }

            string translated = LocalizationCatalog.TranslateText(sourcePt, language);
            StoreEntry(entry, isTooltip, originalPt, dynamicPt, translated, language);
            if (!string.Equals(current, translated, StringComparison.Ordinal))
            {
                updated = translated;
                return true;
            }
            return false;
        }

        private static void StoreEntry(
            TrackedEntry entry,
            bool isTooltip,
            string originalPt,
            string dynamicPt,
            string lastApplied,
            GameLanguage lastLang)
        {
            if (isTooltip)
            {
                entry.OriginalTooltipPt = originalPt;
                entry.DynamicTooltipSourcePt = dynamicPt;
                entry.LastAppliedTooltipText = lastApplied;
                entry.LastAppliedTooltipLanguage = lastLang;
            }
            else
            {
                entry.OriginalPt = originalPt;
                entry.DynamicSourcePt = dynamicPt;
                entry.LastAppliedText = lastApplied;
                entry.LastAppliedLanguage = lastLang;
            }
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
