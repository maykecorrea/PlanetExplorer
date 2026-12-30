using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.Input
{
    /// <summary>
    /// Estado puro (sem Unity) do portão de entrada da UI: modais com contagem de referência,
    /// janela de "engolir" o clique depois que um modal fecha ou troca de passo, e a trava do clique
    /// que começou em cima da UI (segurar e soltar fora do botão não vira "andar").
    /// Testável em EditMode: o chamador passa frame, tempo e o estado do botão.
    /// </summary>
    public sealed class UIInputGateState
    {
        public const float DefaultSwallowSeconds = 0.15f;
        public const float MaxSwallowReleaseSeconds = 1.5f;

        private readonly Dictionary<string, int> _owners = new Dictionary<string, int>();
        private float _swallowUntilTime = float.NegativeInfinity;
        private int _swallowUntilFrame = int.MinValue;
        private float _keySwallowUntilTime = float.NegativeInfinity;
        private int _keySwallowUntilFrame = int.MinValue;
        private bool _swallowUntilRelease;
        private float _swallowReleaseStartTime = float.NegativeInfinity;
        private float _swallowReleaseMaxTime = float.NegativeInfinity;
        private int _swallowReleaseStartFrame = int.MinValue;
        private bool _pressOwnedByUi;
        private bool _sawPress; // o frame do aperto foi avaliado (senão, segurar cai no "está em cima da UI?")

        private int _evalFrame = int.MinValue;
        private bool _evalBlocked;

        public bool IsModalOpen => _owners.Count > 0;

        // Menus "moles" (loja, inventário, mapa…): o MUNDO continua rodando (monstros, tempo, status), então
        // eles NÃO travam teclas de skill/hotbar (só ponteiro e Enter/F de confirmar). Modais "duros" acima travam tudo.
        private readonly HashSet<string> _softOwners = new HashSet<string>();
        public bool IsSoftMenuOpen => _softOwners.Count > 0;

        /// <summary>Idempotente (polling): menu de gameplay aberto sem congelar o mundo nem as teclas de skill.</summary>
        public void SetSoft(string owner, bool open, int frame, float now, bool pointerHeld)
        {
            if (string.IsNullOrEmpty(owner)) return;
            if (open)
            {
                if (_softOwners.Add(owner)) Invalidate();
            }
            else if (_softOwners.Remove(owner))
            {
                if (_softOwners.Count == 0 && _owners.Count == 0)
                    RequestSwallow(frame, now, pointerHeld, DefaultSwallowSeconds, swallowKeys: pointerHeld);
                Invalidate();
            }
        }
        public int OpenCount
        {
            get { int n = 0; foreach (var kv in _owners) n += kv.Value; return n; }
        }

        public bool IsOpenBy(string owner) => !string.IsNullOrEmpty(owner) && _owners.ContainsKey(owner);

        /// <summary>Abre (conta +1) um modal do dono. Pares Open/Close podem se aninhar.</summary>
        public void Open(string owner)
        {
            if (string.IsNullOrEmpty(owner)) return;
            _owners.TryGetValue(owner, out int n);
            _owners[owner] = n + 1;
            Invalidate();
        }

        /// <summary>Fecha (conta −1). Quando o último modal fecha, engole o clique/tecla que fechou.</summary>
        public void Close(string owner, int frame, float now, bool pointerHeld)
        {
            if (string.IsNullOrEmpty(owner) || !_owners.TryGetValue(owner, out int n)) return;
            if (n <= 1) _owners.Remove(owner);
            else _owners[owner] = n - 1;
            if (_owners.Count == 0)
                RequestSwallow(frame, now, pointerHeld, DefaultSwallowSeconds, swallowKeys: pointerHeld);
            Invalidate();
        }

        /// <summary>Forma idempotente para modais lidos por polling (aberto/fechado a cada frame).</summary>
        public void Set(string owner, bool open, int frame, float now, bool pointerHeld)
        {
            if (string.IsNullOrEmpty(owner)) return;
            bool has = _owners.ContainsKey(owner);
            if (open && !has) { _owners[owner] = 1; Invalidate(); }
            else if (!open && has)
            {
                _owners.Remove(owner);
                if (_owners.Count == 0)
                    RequestSwallow(frame, now, pointerHeld, DefaultSwallowSeconds, swallowKeys: pointerHeld);
                Invalidate();
            }
        }

        /// <summary>Remove incondicionalmente um modal (sem swallow) — ex.: limpeza ao descarregar a cena dona.</summary>
        public void ForceCloseOwner(string owner)
        {
            if (string.IsNullOrEmpty(owner)) return;
            if (_owners.Remove(owner)) Invalidate();
        }

        /// <summary>Remove incondicionalmente um menu mole (sem swallow) — ex.: limpeza ao descarregar a cena dona.</summary>
        public void ForceCloseSoftOwner(string owner)
        {
            if (string.IsNullOrEmpty(owner)) return;
            if (_softOwners.Remove(owner)) Invalidate();
        }

        /// <summary>
        /// Engole o ponteiro por <paramref name="seconds"/> e, no mínimo, até o frame seguinte.
        /// Se o botão ainda estiver apertado, também espera soltar (+1 frame depois de soltar), com
        /// trava de segurança de <see cref="MaxSwallowReleaseSeconds"/> caso o evento de soltura se perca.
        /// <paramref name="swallowKeys"/> (clique na UI / SwallowPointer) também engole Espaço e skills;
        /// fechar o modal pelo teclado não deve travar essas teclas.
        /// </summary>
        public void RequestSwallow(int frame, float now, bool pointerHeld, float seconds = DefaultSwallowSeconds,
            bool swallowKeys = true)
        {
            _swallowUntilTime = Mathf.Max(_swallowUntilTime, now + Mathf.Max(0f, seconds));
            _swallowUntilFrame = Mathf.Max(_swallowUntilFrame, frame + 1);
            if (pointerHeld)
            {
                if (!_swallowUntilRelease || now < _swallowReleaseStartTime)
                {
                    _swallowReleaseStartTime = now;
                    _swallowReleaseStartFrame = frame;
                    _swallowReleaseMaxTime = now + MaxSwallowReleaseSeconds;
                }
                else
                {
                    _swallowReleaseMaxTime = Mathf.Max(_swallowReleaseMaxTime, now + MaxSwallowReleaseSeconds);
                }
                _swallowUntilRelease = true;
            }
            if (swallowKeys)
            {
                _keySwallowUntilTime = Mathf.Max(_keySwallowUntilTime, now + Mathf.Max(0f, seconds));
                _keySwallowUntilFrame = Mathf.Max(_keySwallowUntilFrame, frame + 1);
            }
            Invalidate();
        }

        private void ExpireStaleSwallowUntilRelease(int frame, float now)
        {
            if (!_swallowUntilRelease) return;
            if (now < _swallowReleaseStartTime) return;
            // Exige >= 2 frames decorridos para não quebrar testes EditMode que avançam tempo em 1 único frame com held=true.
            if (now >= _swallowReleaseMaxTime && (frame < _swallowReleaseStartFrame || frame - _swallowReleaseStartFrame >= 2))
                ClearSwallowUntilRelease();
        }

        /// <summary>Remove apenas a trava de esperar soltar o botão (ex.: ponteiro desconectado ou timeout).</summary>
        public void ClearSwallowUntilRelease()
        {
            if (!_swallowUntilRelease) return;
            _swallowUntilRelease = false;
            _swallowReleaseStartTime = float.NegativeInfinity;
            _swallowReleaseMaxTime = float.NegativeInfinity;
            _swallowReleaseStartFrame = int.MinValue;
            Invalidate();
        }

        /// <summary>
        /// Limpa apenas estados transitórios de swallow/arrasto (preserva modais ativos da cena).
        /// </summary>
        public void ResetTransientSwallow()
        {
            _swallowUntilTime = float.NegativeInfinity;
            _swallowUntilFrame = int.MinValue;
            _keySwallowUntilTime = float.NegativeInfinity;
            _keySwallowUntilFrame = int.MinValue;
            _swallowUntilRelease = false;
            _swallowReleaseStartTime = float.NegativeInfinity;
            _swallowReleaseMaxTime = float.NegativeInfinity;
            _swallowReleaseStartFrame = int.MinValue;
            _pressOwnedByUi = false;
            _sawPress = false;
            Invalidate();
        }

        public bool IsSwallowing(int frame, float now)
        {
            ExpireStaleSwallowUntilRelease(frame, now);
            return _swallowUntilRelease || now < _swallowUntilTime || frame <= _swallowUntilFrame;
        }

        /// <summary>
        /// Espaço, skills e poção: bloqueados com modal aberto ou só depois de um clique na UI
        /// (não depois de fechar o modal pelo teclado).
        /// </summary>
        public bool AreGameplayKeysBlocked(int frame, float now) =>
            IsModalOpen || now < _keySwallowUntilTime || frame <= _keySwallowUntilFrame;

        /// <summary>
        /// Enter/F/confirmar: também engolidos na janela de 0,15 s após qualquer fechamento,
        /// para a tecla que fechou o modal não reabrir baú/NPC.
        /// </summary>
        public bool AreConfirmKeysBlocked(int frame, float now) =>
            IsModalOpen || IsSoftMenuOpen || IsSwallowing(frame, now);

        /// <summary>
        /// Avalia uma vez por frame se o ponteiro pode agir no MUNDO (andar, mirar, atacar, abrir baú).
        /// Chamadas repetidas no mesmo frame devolvem o mesmo resultado.
        /// </summary>
        public bool IsWorldPointerBlocked(int frame, float now, bool pressedThisFrame, bool held, bool overUi)
        {
            if (frame == _evalFrame) return _evalBlocked;

            ExpireStaleSwallowUntilRelease(frame, now);
            bool down = pressedThisFrame || held;
            if (_swallowUntilRelease && !down)
            {
                ClearSwallowUntilRelease();
                _swallowUntilFrame = Mathf.Max(_swallowUntilFrame, frame + 1); // soltou: +1 frame
            }
            bool swallowing = IsSwallowing(frame, now);

            if (pressedThisFrame)
            {
                _pressOwnedByUi = overUi || IsModalOpen || IsSoftMenuOpen || swallowing;
                _sawPress = true;
            }
            else if (!held)
            {
                _pressOwnedByUi = false;
                _sawPress = false;
            }

            bool blocked;
            if (IsModalOpen || IsSoftMenuOpen || swallowing) blocked = true;
            else if (pressedThisFrame) blocked = overUi;
            else if (held) blocked = _sawPress ? _pressOwnedByUi : overUi; // arrastar do mundo por cima do HUD continua andando
            else blocked = overUi;                    // hover

            _evalFrame = frame;
            _evalBlocked = blocked;
            return blocked;
        }

        public void Invalidate() => _evalFrame = int.MinValue;

        public void Reset()
        {
            _owners.Clear();
            _softOwners.Clear();
            ResetTransientSwallow();
        }
    }

    /// <summary>
    /// Serviço central: nenhum clique/toque que cai na UI chega ao mundo (andar, alvo, ataque, baú),
    /// e nenhum modal aberto deixa passar entrada de jogo. Cobre as duas UIs do projeto:
    /// uGUI (Canvas + GraphicRaycaster via EventSystem.RaycastAll) e UI Toolkit (Panel.Pick nas raízes
    /// registradas + áreas registradas, ex. o cartão do tutorial). Input System novo apenas
    /// (activeInputHandler = 1): Mouse, Touchscreen e Gamepad.
    /// </summary>
    public static class UIInputBlocker
    {
        private static readonly UIInputGateState State = new UIInputGateState();
        private static readonly HashSet<string> DefaultPersistentOwners = new HashSet<string>(System.StringComparer.Ordinal)
        {
            "death-rewind-notice",
            "space-death-modal",
            "GlobalOnlineChatInput",
            "GlobalOnlineChatDragging",
            "Item3DFullInspectorModal",
            "ClanManagementModal",
            "CosmicMapPathMinigameOverlay"
        };
        private static readonly HashSet<string> RuntimePersistentOwners = new HashSet<string>(System.StringComparer.Ordinal);
        private static readonly Dictionary<string, int> OwnerSceneHandles = new Dictionary<string, int>(System.StringComparer.Ordinal);
        private static readonly Dictionary<string, int> SoftOwnerSceneHandles = new Dictionary<string, int>(System.StringComparer.Ordinal);
        private static readonly List<VisualElement> PanelRoots = new List<VisualElement>();
        private static readonly List<VisualElement> PickAreas = new List<VisualElement>();
        private static readonly List<RaycastResult> RaycastBuffer = new List<RaycastResult>();
        private static PointerEventData _pointerData;
        private static EventSystem _pointerEventSystem;

        private static int _overUiFrame = int.MinValue;
        private static Vector2 _overUiPos;
        private static bool _overUiCached;

        public static UIInputGateState GateState => State;
        public static bool IsModalOpen => State.IsModalOpen;
        public static bool IsModalOpenFor(string owner) => State.IsOpenBy(owner);

        private static int Frame => Time.frameCount;
        private static float Now => Time.unscaledTime;

        private static bool IsPersistentOwner(string owner) =>
            !string.IsNullOrEmpty(owner) && (DefaultPersistentOwners.Contains(owner) || RuntimePersistentOwners.Contains(owner));

        private static void TrackOwnerOpen(string owner, bool persistAcrossScenes, Dictionary<string, int> sceneMap)
        {
            if (string.IsNullOrEmpty(owner)) return;
            if (persistAcrossScenes)
            {
                RuntimePersistentOwners.Add(owner);
                sceneMap.Remove(owner);
                return;
            }
            if (IsPersistentOwner(owner)) return;
            if (!sceneMap.ContainsKey(owner))
            {
                var activeScene = SceneManager.GetActiveScene();
                if (activeScene.IsValid())
                    sceneMap[owner] = Unity67IdCompat.LegacyHandle(activeScene.handle);
            }
        }

        private static void ClearOwnerTrackingIfClosed(string owner, Dictionary<string, int> sceneMap, bool stillOpen)
        {
            if (string.IsNullOrEmpty(owner) || stillOpen) return;
            sceneMap.Remove(owner);
            if (!State.IsOpenBy(owner))
                RuntimePersistentOwners.Remove(owner);
        }

        // ===== Modais =====
        public static void OpenModal(string owner) => OpenModal(owner, persistAcrossScenes: false);
        public static void OpenModal(string owner, bool persistAcrossScenes)
        {
            TrackOwnerOpen(owner, persistAcrossScenes, OwnerSceneHandles);
            State.Open(owner);
        }

        public static void CloseModal(string owner)
        {
            State.Close(owner, Frame, Now, IsPointerHeld());
            ClearOwnerTrackingIfClosed(owner, OwnerSceneHandles, State.IsOpenBy(owner));
        }

        public static void SetModalOpen(string owner, bool open) => SetModalOpen(owner, open, persistAcrossScenes: false);
        public static void SetModalOpen(string owner, bool open, bool persistAcrossScenes)
        {
            if (open) TrackOwnerOpen(owner, persistAcrossScenes, OwnerSceneHandles);
            State.Set(owner, open, Frame, Now, IsPointerHeld());
            if (!open) ClearOwnerTrackingIfClosed(owner, OwnerSceneHandles, State.IsOpenBy(owner));
        }

        /// <summary>Menu de gameplay aberto com o mundo rodando (ver <see cref="UIInputGateState.SetSoft"/>).</summary>
        public static void SetSoftMenuOpen(string owner, bool open) => SetSoftMenuOpen(owner, open, persistAcrossScenes: false);
        public static void SetSoftMenuOpen(string owner, bool open, bool persistAcrossScenes)
        {
            if (open) TrackOwnerOpen(owner, persistAcrossScenes, SoftOwnerSceneHandles);
            State.SetSoft(owner, open, Frame, Now, IsPointerHeld());
            if (!open)
            {
                SoftOwnerSceneHandles.Remove(owner);
                if (!State.IsOpenBy(owner))
                    RuntimePersistentOwners.Remove(owner);
            }
        }
        public static bool IsSoftMenuOpen => State.IsSoftMenuOpen;

        /// <summary>Engole o clique atual e as teclas de jogo (botão da UI acabou de ser usado).</summary>
        public static void SwallowPointer(float seconds = UIInputGateState.DefaultSwallowSeconds) =>
            State.RequestSwallow(Frame, Now, IsPointerHeld(), seconds, swallowKeys: true);

        /// <summary>Limpa apenas estados transitórios de swallow/arrasto (nunca fecha modais ativos da cena).</summary>
        public static void ResetTransientSwallow()
        {
            State.ResetTransientSwallow();
            _overUiFrame = int.MinValue;
            _overUiCached = false;
        }

        // ===== Registro de UI Toolkit =====
        /// <summary>Raiz de um UIDocument: elementos visíveis e "clicáveis" dentro dela contam como UI.</summary>
        public static void RegisterPanelRoot(VisualElement root)
        {
            if (root != null && !PanelRoots.Contains(root)) PanelRoots.Add(root);
        }

        public static void UnregisterPanelRoot(VisualElement root) => PanelRoots.Remove(root);

        /// <summary>Área que sempre bloqueia o mundo quando visível (cartão do tutorial, confirmação…).</summary>
        public static void RegisterPickArea(VisualElement area)
        {
            if (area != null && !PickAreas.Contains(area)) PickAreas.Add(area);
        }

        public static void UnregisterPickArea(VisualElement area) => PickAreas.Remove(area);

        /// <summary>
        /// Permite que um <see cref="UnityEngine.UIElements.Button"/> do UI Toolkit aceite clique esquerdo
        /// mesmo enquanto [SHIFT] ou [ALT] estiverem pressionados (essencial no Voo Espacial 3D, onde segurar
        /// SHIFT/ALT libera o cursor para minimizar o chat e clicar nos botões do HUD).
        /// </summary>
        public static void AllowFreeCursorModifierClicks(UnityEngine.UIElements.Button btn)
        {
            var activators = btn?.clickable?.activators;
            if (activators == null) return;
            AddLeftClickActivatorIfMissing(activators, EventModifiers.Shift);
            AddLeftClickActivatorIfMissing(activators, EventModifiers.Alt);
            AddLeftClickActivatorIfMissing(activators, EventModifiers.Control);
            AddLeftClickActivatorIfMissing(activators, EventModifiers.Shift | EventModifiers.Alt);
            AddLeftClickActivatorIfMissing(activators, EventModifiers.Shift | EventModifiers.Control);
            AddLeftClickActivatorIfMissing(activators, EventModifiers.Alt | EventModifiers.Control);
            AddLeftClickActivatorIfMissing(activators, EventModifiers.Shift | EventModifiers.Alt | EventModifiers.Control);
        }

        /// <summary>Aplica <see cref="AllowFreeCursorModifierClicks"/> em todos os botões dentro de uma subárvore UI Toolkit.</summary>
        public static void AllowFreeCursorModifierClicksInHierarchy(VisualElement root, bool disableFocusable = false)
        {
            if (root == null) return;
            root.Query<UnityEngine.UIElements.Button>().ForEach(btn =>
            {
                AllowFreeCursorModifierClicks(btn);
                if (disableFocusable) btn.focusable = false;
            });
        }

        private static void AddLeftClickActivatorIfMissing(List<ManipulatorActivationFilter> activators, EventModifiers modifiers)
        {
            for (int i = 0; i < activators.Count; i++)
            {
                if (activators[i].button == UnityEngine.UIElements.MouseButton.LeftMouse && activators[i].modifiers == modifiers)
                    return;
            }
            activators.Add(new ManipulatorActivationFilter
            {
                button = UnityEngine.UIElements.MouseButton.LeftMouse,
                modifiers = modifiers
            });
        }

        // ===== Ponteiro =====
        public static bool TryGetPointer(out Vector2 position, out bool pressed, out bool held)
        {
            var mouse = Mouse.current;
            bool mouseActive = mouse != null && (
                mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame ||
                mouse.leftButton.isPressed || mouse.rightButton.isPressed);

            var touch = Touchscreen.current;
            if (touch != null && !mouseActive)
            {
                var primary = touch.primaryTouch;
                var phase = primary.phase.ReadValue();
                bool touchPressed = primary.press.wasPressedThisFrame;
                bool touchHeld = primary.press.isPressed;
                bool touchPhaseActive =
                    phase == UnityEngine.InputSystem.TouchPhase.Began ||
                    phase == UnityEngine.InputSystem.TouchPhase.Moved ||
                    phase == UnityEngine.InputSystem.TouchPhase.Stationary;
                bool touchNotCanceled = phase != UnityEngine.InputSystem.TouchPhase.Canceled;
                bool touchActive = touchNotCanceled && (
                    touchPressed ||
                    (touchHeld && touchPhaseActive) ||
                    (mouse == null && primary.press.wasReleasedThisFrame));
                if (touchActive)
                {
                    position = primary.position.ReadValue();
                    pressed = touchPressed;
                    held = touchHeld;
                    return true;
                }
            }
            if (mouse != null)
            {
                position = mouse.position.ReadValue();
                pressed = mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame;
                held = mouse.leftButton.isPressed || mouse.rightButton.isPressed;
                return true;
            }
            position = default;
            pressed = held = false;
            return false;
        }

        public static bool IsPointerHeld()
        {
            var mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed)) return true;
            var touch = Touchscreen.current;
            return touch != null && touch.primaryTouch.press.isPressed;
        }

        /// <summary>O ponteiro está em cima de UI clicável (uGUI ou UI Toolkit)?</summary>
        public static bool IsPointerOverUi()
        {
            return TryGetPointer(out Vector2 p, out _, out _) && IsPointerOverUi(p);
        }

        public static bool IsPointerOverUi(Vector2 screenPos)
        {
            if (_overUiFrame == Frame && _overUiPos == screenPos) return _overUiCached;
            bool over = IsOverUgui(screenPos) || IsOverUiToolkit(screenPos);
            _overUiFrame = Frame;
            _overUiPos = screenPos;
            _overUiCached = over;
            return over;
        }

        /// <summary>
        /// O mundo deve ignorar o ponteiro neste frame (clique, segurar e hover): modal aberto,
        /// janela de engolir, clique que começou na UI ou ponteiro em cima da UI.
        /// </summary>
        public static bool IsWorldPointerBlocked
        {
            get
            {
                if (!TryGetPointer(out Vector2 p, out bool pressed, out bool held))
                {
                    State.ClearSwallowUntilRelease();
                    return State.IsModalOpen || State.IsSoftMenuOpen || State.IsSwallowing(Frame, Now);
                }
                bool overUi = IsPointerOverUi(p);
                return State.IsWorldPointerBlocked(Frame, Now, pressed, held, overUi);
            }
        }

        /// <summary>Espaço, skills e poção bloqueados agora (modal ou clique recente na UI).</summary>
        // Campo de texto focado / rebind já são tratados em GameInputBindings.WasPressed (IsTextInputFocused/IsListening).
        public static bool AreGameplayKeysBlocked => State.AreGameplayKeysBlocked(Frame, Now);

        /// <summary>Enter/F/confirmar bloqueados agora (modal ou janela de 0,15 s após fechar).</summary>
        public static bool AreConfirmKeysBlocked => State.AreConfirmKeysBlocked(Frame, Now);

        /// <summary>Clique esquerdo novo que o mundo pode usar.</summary>
        public static bool WorldLeftPressedThisFrame()
        {
            var mouse = Mouse.current;
            return mouse != null && mouse.leftButton.wasPressedThisFrame && !IsWorldPointerBlocked;
        }

        public static bool WorldLeftHeld()
        {
            var mouse = Mouse.current;
            return mouse != null && mouse.leftButton.isPressed && !IsWorldPointerBlocked;
        }

        public static bool WorldRightPressedThisFrame()
        {
            var mouse = Mouse.current;
            return mouse != null && mouse.rightButton.wasPressedThisFrame && !IsWorldPointerBlocked;
        }

        // Play Mode sem domain reload: começa limpo (nenhum modal "preso" da sessão anterior).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            ResetForTests();
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            Application.focusChanged -= OnApplicationFocusChanged;
            Application.focusChanged += OnApplicationFocusChanged;
        }

        private static void OnSceneUnloaded(Scene unloadedScene)
        {
            ClearOwnersForScene(unloadedScene);
            ResetTransientSwallow();
        }

        private static void ClearOwnersForScene(Scene unloadedScene)
        {
            if (!unloadedScene.IsValid()) return;
            int handle = Unity67IdCompat.LegacyHandle(unloadedScene.handle);
            ClearSceneMap(OwnerSceneHandles, handle, isSoft: false);
            ClearSceneMap(SoftOwnerSceneHandles, handle, isSoft: true);
        }

        private static void ClearSceneMap(Dictionary<string, int> sceneMap, int unloadedHandle, bool isSoft)
        {
            if (sceneMap.Count == 0) return;
            List<string> toRemove = null;
            foreach (var kv in sceneMap)
            {
                if (kv.Value != unloadedHandle) continue;
                if (IsPersistentOwner(kv.Key)) continue;
                if (toRemove == null) toRemove = new List<string>();
                toRemove.Add(kv.Key);
            }
            if (toRemove == null) return;
            for (int i = 0; i < toRemove.Count; i++)
            {
                string owner = toRemove[i];
                sceneMap.Remove(owner);
                if (isSoft) State.ForceCloseSoftOwner(owner);
                else State.ForceCloseOwner(owner);
            }
        }

        private static void OnApplicationFocusChanged(bool hasFocus)
        {
            if (hasFocus) return;
            ResetTransientSwallow();
            const string chatDraggingOwner = "GlobalOnlineChatDragging";
            if (State.IsOpenBy(chatDraggingOwner))
            {
                State.ForceCloseOwner(chatDraggingOwner);
                OwnerSceneHandles.Remove(chatDraggingOwner);
                RuntimePersistentOwners.Remove(chatDraggingOwner);
            }
            GameInputBindings.CancelListen();
            _overUiFrame = int.MinValue;
            _overUiCached = false;
        }

        public static void ResetForTests()
        {
            State.Reset();
            OwnerSceneHandles.Clear();
            SoftOwnerSceneHandles.Clear();
            RuntimePersistentOwners.Clear();
            PanelRoots.Clear();
            PickAreas.Clear();
            _overUiFrame = int.MinValue;
            _overUiCached = false;
            _pointerData = null;
            _pointerEventSystem = null;
        }

        // ===== uGUI =====
        private static bool IsOverUgui(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            if (_pointerData == null || _pointerEventSystem != es)
            {
                _pointerData = new PointerEventData(es);
                _pointerEventSystem = es;
            }
            _pointerData.Reset();
            _pointerData.position = screenPos;
            RaycastBuffer.Clear();
            es.RaycastAll(_pointerData, RaycastBuffer);
            for (int i = 0; i < RaycastBuffer.Count; i++)
            {
                var r = RaycastBuffer[i];
                if (r.gameObject == null) continue;
                // Só o GraphicRaycaster dos Canvas de tela. UI Toolkit é tratado à parte (a raiz cheia
                // de tela do UIDocument bloquearia tudo); canvas em world space (placas de nome) não conta.
                if (!(r.module is GraphicRaycaster gr)) continue;
                var canvas = gr.GetComponent<Canvas>();
                if (canvas != null && canvas.renderMode == RenderMode.WorldSpace) continue;
                return true;
            }
            return false;
        }

        // ===== UI Toolkit =====
        private static bool IsOverUiToolkit(Vector2 screenPos)
        {
            for (int i = PickAreas.Count - 1; i >= 0; i--)
            {
                var area = PickAreas[i];
                if (area == null) { PickAreas.RemoveAt(i); continue; }
                if (area.panel == null || !IsEffectivelyVisible(area)) continue;
                Vector2 pp = ToPanel(area.panel, screenPos);
                if (area.worldBound.Contains(pp)) return true;
            }
            for (int i = PanelRoots.Count - 1; i >= 0; i--)
            {
                var root = PanelRoots[i];
                if (root == null) { PanelRoots.RemoveAt(i); continue; }
                var panel = root.panel;
                if (panel == null) continue;
                Vector2 pp = ToPanel(panel, screenPos);
                var picked = panel.Pick(pp);
                if (IsBlockingPick(picked, root, panel.visualTree)) return true;
            }
            return false;
        }

        /// <summary>
        /// Um elemento escolhido pelo Pick só conta como UI se não for a raiz nem um contêiner de tela inteira
        /// (camadas cheias de tela não podem engolir todo clique no mundo; modal de tela cheia já
        /// bloqueia pelo contador de modais).
        /// </summary>
        public static bool IsBlockingPick(VisualElement picked, VisualElement root, VisualElement visualTree)
        {
            if (picked == null || picked == root || picked == visualTree) return false;
            if (picked.panel != null && !IsEffectivelyVisible(picked)) return false; // painel em fade (opacidade 0)
            var reference = root != null ? root.worldBound : (visualTree != null ? visualTree.worldBound : Rect.zero);
            return !CoversMostOf(picked.worldBound, reference);
        }

        public static bool CoversMostOf(Rect a, Rect reference)
        {
            float refArea = reference.width * reference.height;
            if (refArea <= 1f) return false;
            float ix = Mathf.Max(0f, Mathf.Min(a.xMax, reference.xMax) - Mathf.Max(a.xMin, reference.xMin));
            float iy = Mathf.Max(0f, Mathf.Min(a.yMax, reference.yMax) - Mathf.Max(a.yMin, reference.yMin));
            return ix * iy >= refArea * 0.9f;
        }

        /// <summary>
        /// Converte a posição do Input System / <c>Input.mousePosition</c> (origem embaixo à esquerda)
        /// para o espaço de tela que <see cref="RuntimePanelUtils.ScreenToPanel"/> espera (origem no topo).
        /// Docs Unity 6000: <c>yTopLeft = screenHeight - yBottomLeft</c>; o ScreenToPanel depois aplica a escala do painel.
        /// Sem este flip, o Pick cai no lado vertical oposto da tela.
        /// </summary>
        public static Vector2 FlipScreenYForUiToolkit(Vector2 screenPos, int screenHeight) =>
            new Vector2(screenPos.x, screenHeight - screenPos.y);

        private static Vector2 ToPanel(IPanel panel, Vector2 screenPos)
        {
            return RuntimePanelUtils.ScreenToPanel(panel, FlipScreenYForUiToolkit(screenPos, Screen.height));
        }

        private static bool IsEffectivelyVisible(VisualElement e)
        {
            for (var cur = e; cur != null; cur = cur.parent)
            {
                var rs = cur.resolvedStyle;
                if (rs.display == DisplayStyle.None || rs.visibility == Visibility.Hidden || rs.opacity <= 0.01f)
                    return false;
            }
            return true;
        }
    }
}
