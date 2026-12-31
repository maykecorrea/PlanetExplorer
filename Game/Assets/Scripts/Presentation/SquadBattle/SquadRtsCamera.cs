using System;
using PlanetDiscover.Core.SquadBattle;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Câmera RTS: pan por setas/bordas da tela/arrastar com botão do meio/analógico esquerdo do Gamepad (WASD e Q/E ficam
    /// 100% livres para habilidades/comandos RTS no modo Clássico e para movimento livre do herói quando [V] está ativo),
    /// zoom suave na roda ou gatilhos LT/RT (com inclinação estilo WC3), Alt+roda ou [/] ou analógico direito X giram o Yaw,
    /// Alt+R/Home restaura Yaw, marcadores de câmera em Ctrl+F6..F9 (salvar) e F6..F9 (ir — sem conflito com heróis F1..F5,
    /// menu F10 ou ajuda F11), limites do mapa dinâmicos por Zoom/Yaw, acompanhamento suave do herói ([Y]/[V]) e foco em pontos.
    /// </summary>
    public sealed class SquadRtsCamera : MonoBehaviour
    {
        public Camera Cam { get; private set; }
        public Vector3 Focus;
        public float MapSize = 168f;
        public float Zoom = 0.45f; // 0 = perto, 1 = longe
        public float Yaw = DefaultYaw;
        public bool EdgePan = true;
        public bool EdgePanEnabled { get => EdgePan; set => EdgePan = value; }
        public float PanSpeedMultiplier { get; set; } = 1f;
        public bool GamepadControlsEnabled { get; set; } = true;
        public bool GamepadLeftStickPanEnabled { get; set; } = true;
        public bool FreeHeroMoveActive { get; set; }
        public bool FollowHero { get; private set; }
        public bool ConfineCursorWhenFocused { get; set; }
        public bool MatchPaused { get; set; }
        public bool IsMiddleDragging => _middleDragging;

        public const int BookmarkSlotCount = 4;
        public event Action<int, bool> OnBookmarkChanged;

        private float _targetZoom = 0.45f;
        private Vector3 _focusVelocity;
        private Vector3? _flyTo;
        private Vector2 _middleDragLast;
        private bool _middleDragging;
        private bool _appliedCursorConfine;
        private Func<Vector3?> _followPosProvider;
        private float _yawVelocity;
        private float _shakeIntensity;
        private float _shakeDuration;
        private float _shakeTimer;
        private Vector3 _shakeOffset;
        private readonly Vector3[] _bookmarkFocus = new Vector3[BookmarkSlotCount];
        private readonly float[] _bookmarkYaw = new float[BookmarkSlotCount];
        private readonly float[] _bookmarkZoom = new float[BookmarkSlotCount];
        private readonly bool[] _bookmarkSet = new bool[BookmarkSlotCount];
        private readonly Vector2[] _frustumScreenCorners = new Vector2[4];

        public const float DefaultYaw = 45f;
        public const float MinDist = 27.5f, MaxDist = 72f;
        public const float MinPitch = 50f, MaxPitch = 62f;
        public const float MinCameraHeight = 20.5f;
        private const float DefaultFieldOfView = 38f;
        private const float DragDeadzoneHeightFraction = 0.0005f;
        private const float MaxDragWorldDeltaFactor = 2.5f;
        private const float MinDragWorldDeltaClamp = 8f;
        private const float ScrollDeadzone = 0.05f;
        private const float RawScrollThreshold = 10f;
        private const float RawScrollNotch = 120f;
        private const float MaxScrollStepsPerFrame = 3f;
        private const float ZoomStepPerScroll = 0.08f;
        private const float AltScrollYawDegreesPerNotch = 7.5f;
        private const float YawDampingRate = 12f;
        private const float AltScrollYawImpulseDegPerSec = AltScrollYawDegreesPerNotch * YawDampingRate;
        private const float MaxYawVelocityDegPerSec = 300f;
        private const float EdgeBorderMarginPx = 1f;
        private const float EdgePanZoneHeightFraction = 0.012f;
        private const float MinEdgePanPixels = 6f;
        private const float MaxEdgePanPixels = 48f;
        private const float MinEdgePanIntensity = 0.5f;
        private const float GamepadOrbitDeadzone = 0.22f;
        private const float GamepadTriggerDeadzone = 0.12f;
        private const float GamepadYawSpeedDegPerSec = 90f;
        private const float GamepadZoomSpeed = 0.85f;
        private const float BaseClampMargin = 8f;
        private const float MaxDynamicClampMargin = 28f;
        private const float DynamicMarginScale = 0.55f;
        private const float MinAbsoluteClampPad = 2f;

        public static SquadRtsCamera Create(Transform parent, Vector3 focus, float mapSize)
        {
            var go = new GameObject("SquadRtsCamera");
            go.transform.SetParent(parent, false);
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = 38f;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 560f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.04f, 0.07f);
            go.AddComponent<AudioListener>();
            var data = go.GetComponent<UniversalAdditionalCameraData>() ?? go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var rig = go.AddComponent<SquadRtsCamera>();
            rig.Cam = cam;
            rig.Focus = focus;
            rig.MapSize = mapSize;
            rig.ClampFocusToMap();
            rig.Apply();
            return rig;
        }

        public void SetClearColor(Color color)
        {
            if (Cam == null) return;
            color.a = 1f;
            Cam.backgroundColor = color;
        }

        public void SetSkyboxMode(bool useSkybox)
        {
            if (Cam == null) return;
            Cam.clearFlags = useSkybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
        }

        public void SetFollowHero(Func<Vector3?> posProvider, bool enabled = true)
        {
            _followPosProvider = posProvider;
            FollowHero = enabled && posProvider != null;
            if (FollowHero) _flyTo = null;
            else _focusVelocity = Vector3.zero;
        }

        public void SetFollowTarget(Transform target, bool enabled = true)
        {
            if (target == null)
            {
                SetFollowHero(null, false);
                return;
            }
            SetFollowHero(() => target != null ? (Vector3?)target.position : null, enabled);
        }

        public bool ToggleFollowHero()
        {
            FollowHero = !FollowHero && _followPosProvider != null;
            if (FollowHero) _flyTo = null;
            else _focusVelocity = Vector3.zero;
            return FollowHero;
        }

        public void ResetYaw()
        {
            Yaw = DefaultYaw;
            _yawVelocity = 0f;
        }

        /// <summary>Salva posição, Yaw e Zoom atuais no slot (0..3 -> Ctrl+F6..F9).</summary>
        public void SaveBookmark(int slot)
        {
            if (slot < 0 || slot >= BookmarkSlotCount) return;
            _bookmarkFocus[slot] = new Vector3(Focus.x, 0f, Focus.z);
            _bookmarkYaw[slot] = Yaw;
            _bookmarkZoom[slot] = _targetZoom;
            _bookmarkSet[slot] = true;
            OnBookmarkChanged?.Invoke(slot, true);
        }

        /// <summary>Retorna true se o marcador de câmera estiver salvo no slot informado (0..3).</summary>
        public bool HasBookmark(int slot) => slot >= 0 && slot < BookmarkSlotCount && _bookmarkSet[slot];

        /// <summary>Move a câmera para o marcador salvo (0..3 -> F6..F9). Retorna false se vazio.</summary>
        public bool RecallBookmark(int slot, bool instant = true)
        {
            if (!HasBookmark(slot)) return false;
            FollowHero = false;
            Yaw = _bookmarkYaw[slot];
            _yawVelocity = 0f;
            _targetZoom = Mathf.Clamp01(_bookmarkZoom[slot]);
            if (instant)
            {
                _flyTo = null;
                _focusVelocity = Vector3.zero;
                Zoom = _targetZoom;
                Focus = _bookmarkFocus[slot];
                ClampFocusToMap();
                Apply();
            }
            else
            {
                _flyTo = _bookmarkFocus[slot];
            }
            OnBookmarkChanged?.Invoke(slot, false);
            return true;
        }

        public void ClearBookmarks()
        {
            for (int i = 0; i < BookmarkSlotCount; i++)
                _bookmarkSet[i] = false;
        }

        public void TriggerShake(float intensity, float durationSeconds)
        {
            if (intensity <= 0f || durationSeconds <= 0f) return;
            float clampedIntensity = Mathf.Clamp(intensity, 0.05f, 4f);
            float clampedDuration = Mathf.Clamp(durationSeconds, 0.05f, 3f);
            if (_shakeTimer > 0f && _shakeDuration > 0.001f)
            {
                float currentAmp = _shakeIntensity * (_shakeTimer / _shakeDuration);
                _shakeIntensity = Mathf.Max(currentAmp, clampedIntensity);
                _shakeDuration = Mathf.Max(_shakeTimer, clampedDuration);
                _shakeTimer = _shakeDuration;
            }
            else
            {
                _shakeIntensity = clampedIntensity;
                _shakeDuration = clampedDuration;
                _shakeTimer = clampedDuration;
            }
        }

        public void FlyTo(Vector3 p) { FollowHero = false; _flyTo = new Vector3(p.x, 0f, p.z); }

        public void JumpTo(Vector3 p)
        {
            FollowHero = false;
            _flyTo = null;
            _focusVelocity = Vector3.zero;
            Focus = new Vector3(p.x, 0f, p.z);
            ClampFocusToMap();
            Apply();
        }

        /// <summary>Cancela imediatamente qualquer arraste de câmera em andamento (ex.: perda de foco ou abertura de modal).</summary>
        public void CancelAllDrags()
        {
            _middleDragging = false;
            _middleDragLast = Vector2.zero;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                CancelAllDrags();
                _yawVelocity = 0f;
                ReleaseCursorConfine();
            }
        }

        private void OnDisable()
        {
            CancelAllDrags();
            ReleaseCursorConfine();
        }

        private void OnDestroy()
        {
            CancelAllDrags();
            ReleaseCursorConfine();
        }

        private void ApplyCursorConfine(bool shouldConfine)
        {
            if (shouldConfine)
            {
                if (Cursor.lockState == CursorLockMode.None)
                {
                    Cursor.lockState = CursorLockMode.Confined;
                    _appliedCursorConfine = true;
                }
            }
            else
            {
                ReleaseCursorConfine();
            }
        }

        private void ReleaseCursorConfine()
        {
            if (!_appliedCursorConfine) return;
            _appliedCursorConfine = false;
            if (Cursor.lockState == CursorLockMode.Confined)
                Cursor.lockState = CursorLockMode.None;
        }

        public void Tick(float dt, bool pointerOverUi, bool allowKeys)
        {
            Tick(dt, pointerOverUi, allowKeys, false, false, false);
        }

        public void Tick(float dt, bool pointerOverUi, bool allowKeys, bool freeHeroMove, bool suppressEdgePan = false, bool matchPaused = false)
        {
            float safeDt = (float.IsNaN(dt) || float.IsInfinity(dt)) ? 0f : Mathf.Max(0f, dt);
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var gp = Gamepad.current;
            bool allowInput = allowKeys && !SquadBattleController.IsExternalModalOpen();
            bool allowPan = allowInput && !pointerOverUi;
            bool isPaused = matchPaused || MatchPaused;
            ApplyCursorConfine(ConfineCursorWhenFocused && allowInput && Application.isFocused);
            // FollowHero é desacoplado de freeHeroMove: [Y] apenas acompanha suavemente e cede ao pan/arraste manual.
            bool _unusedFreeHero = freeHeroMove || FreeHeroMoveActive;
            _ = _unusedFreeHero;

            Vector3 kbMove = Vector3.zero;
            Vector3 stickMove = Vector3.zero;
            float targetYawSpeed = 0f;

            if (allowInput && kb != null)
            {
                bool ctrl = kb.ctrlKey.isPressed;
                bool alt = kb.altKey.isPressed;
                bool shift = kb.shiftKey.isPressed;

                // Pan por setas (nunca colide com WASD/Q/E/A/S/D de comandos e habilidades RTS).
                if (!ctrl && !alt)
                {
                    if (kb.upArrowKey.isPressed) kbMove.z += 1f;
                    if (kb.downArrowKey.isPressed) kbMove.z -= 1f;
                    if (kb.leftArrowKey.isPressed) kbMove.x -= 1f;
                    if (kb.rightArrowKey.isPressed) kbMove.x += 1f;

                    // Orbita suave de Yaw em teclas dedicadas livres ([ e ]) além de Alt+Scroll.
                    if (kb.leftBracketKey.isPressed) targetYawSpeed -= 65f;
                    if (kb.rightBracketKey.isPressed) targetYawSpeed += 65f;
                }

                if (kb.homeKey.wasPressedThisFrame || (alt && kb.rKey.wasPressedThisFrame))
                {
                    Yaw = DefaultYaw;
                    _yawVelocity = 0f;
                }

                // Marcadores de câmera em F6..F9 (Ctrl+F6..F9 salva; F6..F9 pula — zero choque com F1..F5 dos heróis).
                for (int i = 0; i < BookmarkSlotCount; i++)
                {
                    Key bk = Key.F6 + i;
                    if (!kb[bk].wasPressedThisFrame) continue;
                    if (ctrl && !alt) SaveBookmark(i);
                    else if (!ctrl && !alt && !shift) RecallBookmark(i, instant: true);
                }
            }

            if (allowInput && GamepadControlsEnabled && gp != null)
            {
                if (GamepadLeftStickPanEnabled)
                {
                    Vector2 ls = DesktopInputRouter.ApplyRadialDeadzone(gp.leftStick.ReadValue(), DesktopInputRouter.StickDeadzone);
                    stickMove = new Vector3(ls.x, 0f, ls.y);
                }

                Vector2 rs = DesktopInputRouter.ApplyRadialDeadzone(gp.rightStick.ReadValue(), GamepadOrbitDeadzone);
                float stickYawSpeed = rs.x * GamepadYawSpeedDegPerSec;
                if (Mathf.Abs(stickYawSpeed) > Mathf.Abs(targetYawSpeed))
                    targetYawSpeed = stickYawSpeed;

                float lt = ApplyTriggerDeadzone(gp.leftTrigger.ReadValue(), GamepadTriggerDeadzone);
                float rt = ApplyTriggerDeadzone(gp.rightTrigger.ReadValue(), GamepadTriggerDeadzone);
                float zoomTrigger = lt - rt; // LT afasta (+), RT aproxima (-)
                if (Mathf.Abs(zoomTrigger) > 0.001f)
                    _targetZoom = Mathf.Clamp01(_targetZoom + zoomTrigger * GamepadZoomSpeed * safeDt);
            }

            _yawVelocity = Mathf.Lerp(_yawVelocity, targetYawSpeed, 1f - Mathf.Exp(-safeDt * YawDampingRate));

            float screenHeight = Mathf.Max(1f, Screen.height);
            float dist = Mathf.Lerp(MinDist, MaxDist, Mathf.Clamp01(Zoom));

            // Atualiza arraste com botão do meio antes do edge-pan para pausar edge-pan no mesmo frame do clique.
            // Uma vez iniciado na viewport (!pointerOverUi), mantém o arraste vivo mesmo cruzando a HUD até soltar o botão.
            if (mouse != null && allowInput)
            {
                if (allowPan && mouse.middleButton.wasPressedThisFrame)
                {
                    _middleDragging = true;
                    _middleDragLast = mouse.position.ReadValue();
                }

                if (_middleDragging && mouse.middleButton.isPressed)
                {
                    var mp = mouse.position.ReadValue();
                    var d = mp - _middleDragLast;
                    float minDragPx = Mathf.Max(0.25f, screenHeight * DragDeadzoneHeightFraction);
                    if (d.sqrMagnitude > minDragPx * minDragPx)
                    {
                        Vector3 worldDelta = ComputeMiddleDragWorldDelta(_middleDragLast, mp, d, screenHeight, dist);
                        _middleDragLast = mp;
                        if (worldDelta.sqrMagnitude > 0f)
                        {
                            Focus += worldDelta;
                            _flyTo = null;
                            _focusVelocity = Vector3.zero;
                            FollowHero = false;
                        }
                    }
                }
                else if (!mouse.middleButton.isPressed)
                {
                    CancelAllDrags();
                }

                if (allowPan)
                {
                    float scroll = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scroll) > ScrollDeadzone)
                    {
                        float normalizedScroll = Mathf.Abs(scroll) > RawScrollThreshold ? (scroll / RawScrollNotch) : scroll;
                        float scaledScroll = Mathf.Clamp(normalizedScroll, -MaxScrollStepsPerFrame, MaxScrollStepsPerFrame);
                        if (kb != null && kb.altKey.isPressed)
                        {
                            _yawVelocity = Mathf.Clamp(
                                _yawVelocity + scaledScroll * AltScrollYawImpulseDegPerSec,
                                -MaxYawVelocityDegPerSec,
                                MaxYawVelocityDegPerSec);
                        }
                        else
                        {
                            _targetZoom = Mathf.Clamp01(_targetZoom - scaledScroll * ZoomStepPerScroll);
                        }
                    }
                }
            }
            else
            {
                CancelAllDrags();
            }

            if (Mathf.Abs(_yawVelocity) > 0.05f)
                Yaw += _yawVelocity * safeDt;

            Vector3 edgeMove = Vector3.zero;
            if (EdgePanEnabled && allowPan && !suppressEdgePan && !_middleDragging && mouse != null && Application.isFocused
                && Screen.width > 2 && Screen.height > 2)
            {
                var mp = mouse.position.ReadValue();
                // Margem interna de 1px evita EdgePan preso quando o cursor congela na borda da janela (0 / Screen.width).
                if (mp.x >= EdgeBorderMarginPx && mp.y >= EdgeBorderMarginPx
                    && mp.x <= Screen.width - EdgeBorderMarginPx && mp.y <= Screen.height - EdgeBorderMarginPx)
                {
                    float edge = Mathf.Clamp(screenHeight * EdgePanZoneHeightFraction, MinEdgePanPixels, MaxEdgePanPixels);
                    if (mp.x <= edge)
                        edgeMove.x -= Mathf.Lerp(MinEdgePanIntensity, 1f, Mathf.Clamp01((edge - mp.x) / edge));
                    else if (mp.x >= Screen.width - edge)
                        edgeMove.x += Mathf.Lerp(MinEdgePanIntensity, 1f, Mathf.Clamp01((mp.x - (Screen.width - edge)) / edge));
                    if (mp.y <= edge)
                        edgeMove.z -= Mathf.Lerp(MinEdgePanIntensity, 1f, Mathf.Clamp01((edge - mp.y) / edge));
                    else if (mp.y >= Screen.height - edge)
                        edgeMove.z += Mathf.Lerp(MinEdgePanIntensity, 1f, Mathf.Clamp01((mp.y - (Screen.height - edge)) / edge));
                }
            }

            Vector3 move = kbMove + edgeMove;
            if (move.sqrMagnitude > 1f) move.Normalize();
            if (stickMove.sqrMagnitude > move.sqrMagnitude)
                move = stickMove;
            if (move.sqrMagnitude > 1f) move.Normalize();

            float speedMult = Mathf.Clamp(PanSpeedMultiplier, 0.25f, 3f);
            float speed = dist * 1.25f * speedMult * (kb != null && kb.shiftKey.isPressed ? 1.8f : 1f);
            if (move.sqrMagnitude > 0.0001f)
            {
                _flyTo = null;
                _focusVelocity = Vector3.zero;
                FollowHero = false;
                var rot = Quaternion.Euler(0f, Yaw, 0f);
                Focus += rot * move * speed * safeDt;
            }

            if (_flyTo.HasValue)
            {
                if (safeDt > 0f)
                {
                    Focus = Vector3.SmoothDamp(Focus, _flyTo.Value, ref _focusVelocity, 0.18f, Mathf.Infinity, safeDt);
                    if ((Focus - _flyTo.Value).sqrMagnitude < 0.04f)
                    {
                        _flyTo = null;
                        _focusVelocity = Vector3.zero;
                    }
                }
            }
            else if (FollowHero && _followPosProvider != null)
            {
                var targetPos = _followPosProvider();
                if (targetPos.HasValue)
                {
                    if (safeDt > 0f)
                    {
                        Vector3 desired = new Vector3(targetPos.Value.x, 0f, targetPos.Value.z);
                        Focus = Vector3.SmoothDamp(Focus, desired, ref _focusVelocity, 0.14f, Mathf.Infinity, safeDt);
                    }
                }
                else
                {
                    _focusVelocity = Vector3.zero;
                }
            }
            else
            {
                _focusVelocity = Vector3.zero;
            }

            if (isPaused)
            {
                _shakeOffset = Vector3.zero;
            }
            else if (_shakeTimer > 0f && safeDt > 0f)
            {
                _shakeTimer = Mathf.Max(0f, _shakeTimer - safeDt);
                float decay = _shakeDuration > 0.001f ? (_shakeTimer / _shakeDuration) : 0f;
                float amp = _shakeIntensity * decay * decay;
                float t = Time.unscaledTime * 42f;
                _shakeOffset = new Vector3(
                    Mathf.Sin(t * 1.13f) * amp,
                    Mathf.Cos(t * 1.47f) * amp * 0.5f,
                    Mathf.Sin(t * 0.91f + 1.3f) * amp);
            }
            else if (_shakeTimer <= 0f)
            {
                _shakeOffset = Vector3.zero;
            }

            Zoom = Mathf.Clamp01(Mathf.Lerp(Zoom, Mathf.Clamp01(_targetZoom), 1f - Mathf.Exp(-safeDt * 10f)));
            ClampFocusToMap();
            Apply();
        }

        private Vector3 ComputeMiddleDragWorldDelta(Vector2 prevScreen, Vector2 currScreen, Vector2 screenDelta, float screenHeight, float dist)
        {
            Vector3 worldDelta;
            if (ScreenToGround(prevScreen, out Vector3 prevWorld) && ScreenToGround(currScreen, out Vector3 currWorld)
                && IsFinite(prevWorld) && IsFinite(currWorld))
            {
                worldDelta = prevWorld - currWorld;
                worldDelta.y = 0f;
            }
            else
            {
                // Fallback normalizado por Screen.height (escala derivada do FOV) quando o raio fica paralelo ao horizonte ou Cam == null.
                float fovDeg = (Cam != null && Cam.fieldOfView > 1f) ? Cam.fieldOfView : DefaultFieldOfView;
                float visibleHeightAtDist = 2f * dist * Mathf.Tan(Mathf.Clamp(fovDeg * 0.5f, 5f, 40f) * Mathf.Deg2Rad);
                float pitchRad = Mathf.Lerp(MinPitch, MaxPitch, Mathf.Clamp01(Zoom)) * Mathf.Deg2Rad;
                float sinPitch = Mathf.Max(0.25f, Mathf.Sin(pitchRad));
                Vector2 nd = screenDelta / screenHeight;
                var rot = Quaternion.Euler(0f, Yaw, 0f);
                worldDelta = -(rot * new Vector3(nd.x, 0f, nd.y / sinPitch)) * visibleHeightAtDist;
            }

            if (!IsFinite(worldDelta))
                return Vector3.zero;

            float maxDelta = Mathf.Max(MinDragWorldDeltaClamp, dist * MaxDragWorldDeltaFactor);
            float sqrMag = worldDelta.sqrMagnitude;
            if (sqrMag > maxDelta * maxDelta)
                worldDelta *= maxDelta / Mathf.Sqrt(sqrMag);

            return worldDelta;
        }

        private static bool IsFinite(Vector3 v)
        {
            return !float.IsNaN(v.x) && !float.IsInfinity(v.x)
                && !float.IsNaN(v.y) && !float.IsInfinity(v.y)
                && !float.IsNaN(v.z) && !float.IsInfinity(v.z);
        }

        private static float ApplyTriggerDeadzone(float raw, float deadzone)
        {
            float clamped = Mathf.Clamp01(raw);
            if (clamped <= deadzone) return 0f;
            return Mathf.Clamp01((clamped - deadzone) / Mathf.Max(0.001f, 1f - deadzone));
        }

        private float ResolveViewportAspect()
        {
            if (Cam != null && Cam.aspect > 0.01f && !float.IsNaN(Cam.aspect) && !float.IsInfinity(Cam.aspect))
                return Mathf.Clamp(Cam.aspect, 0.5f, 4f);
            if (Screen.height > 0 && Screen.width > 0)
                return Mathf.Clamp((float)Screen.width / Screen.height, 0.5f, 4f);
            return 16f / 9f;
        }

        private void ClampFocusToMap()
        {
            if (MapSize <= 0f) return;

            float safeZoom = Mathf.Clamp01(Zoom);
            float dist = Mathf.Lerp(MinDist, MaxDist, safeZoom);
            float pitch = Mathf.Lerp(MinPitch, MaxPitch, safeZoom);
            float sinPitch = Mathf.Sin(pitch * Mathf.Deg2Rad);
            float cosPitch = Mathf.Cos(pitch * Mathf.Deg2Rad);
            float effectiveDist = sinPitch > 0.001f ? Mathf.Max(dist, (MinCameraHeight - Focus.y) / sinPitch) : dist;
            float camHeight = effectiveDist * sinPitch;
            float horizDist = effectiveDist * cosPitch;

            float fov = (Cam != null && Cam.fieldOfView > 1f) ? Cam.fieldOfView : DefaultFieldOfView;
            float aspect = ResolveViewportAspect();
            float vHalfDeg = Mathf.Clamp(fov * 0.5f, 5f, 40f);
            float topAngleRad = Mathf.Max(12f, pitch - vHalfDeg) * Mathf.Deg2Rad;
            float botAngleRad = Mathf.Min(85f, pitch + vHalfDeg) * Mathf.Deg2Rad;
            float topReach = Mathf.Max(0f, camHeight / Mathf.Tan(topAngleRad) - horizDist);
            float botReach = Mathf.Max(0f, horizDist - camHeight / Mathf.Tan(botAngleRad));

            float forwardBias = (topReach - botReach) * 0.5f;
            float yawRad = Yaw * Mathf.Deg2Rad;
            float fwdX = Mathf.Sin(yawRad);
            float fwdZ = Mathf.Cos(yawRad);
            float biasX = fwdX * forwardBias;
            float biasZ = fwdZ * forwardBias;

            float forwardHalfExtent = (topReach + botReach) * 0.5f;
            float lateralHalfExtent = effectiveDist * Mathf.Tan(vHalfDeg * Mathf.Deg2Rad) * aspect;
            float projectedHalfX = Mathf.Abs(fwdX) * forwardHalfExtent + Mathf.Abs(fwdZ) * lateralHalfExtent;
            float projectedHalfZ = Mathf.Abs(fwdZ) * forwardHalfExtent + Mathf.Abs(fwdX) * lateralHalfExtent;

            float halfMap = MapSize * 0.5f;
            float absPad = Mathf.Min(MinAbsoluteClampPad, halfMap);
            float maxDynamicMargin = Mathf.Max(absPad, Mathf.Min(MaxDynamicClampMargin, halfMap - absPad));
            float minDynamicMargin = Mathf.Max(absPad, Mathf.Min(BaseClampMargin, maxDynamicMargin));
            float marginX = Mathf.Clamp(projectedHalfX * DynamicMarginScale, minDynamicMargin, maxDynamicMargin);
            float marginZ = Mathf.Clamp(projectedHalfZ * DynamicMarginScale, minDynamicMargin, maxDynamicMargin);

            float maxBound = Mathf.Max(halfMap, MapSize - absPad);
            float minX = Mathf.Clamp(marginX - biasX, absPad, halfMap);
            float maxX = Mathf.Clamp(MapSize - marginX - biasX, halfMap, maxBound);
            float minZ = Mathf.Clamp(marginZ - biasZ, absPad, halfMap);
            float maxZ = Mathf.Clamp(MapSize - marginZ - biasZ, halfMap, maxBound);
            Focus.x = Mathf.Clamp(Focus.x, minX, maxX);
            Focus.z = Mathf.Clamp(Focus.z, minZ, maxZ);
        }

        public void Apply()
        {
            Zoom = Mathf.Clamp01(Zoom);
            float dist = Mathf.Lerp(MinDist, MaxDist, Zoom);
            float pitch = Mathf.Lerp(MinPitch, MaxPitch, Zoom);
            float sinPitch = Mathf.Sin(pitch * Mathf.Deg2Rad);
            float effectiveDist = sinPitch > 0.001f ? Mathf.Max(dist, (MinCameraHeight - Focus.y) / sinPitch) : dist;
            var rot = Quaternion.Euler(pitch, Yaw, 0f);
            Vector3 pos = Focus + rot * new Vector3(0f, 0f, -effectiveDist) + _shakeOffset;
            if (pos.y < MinCameraHeight) pos.y = MinCameraHeight;
            transform.position = pos;
            transform.rotation = rot;
        }

        public bool ScreenToGround(Vector2 screen, out Vector3 world)
        {
            world = Vector3.zero;
            if (Cam == null) return false;
            var ray = Cam.ScreenPointToRay(screen);
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return false;
            float t = -ray.origin.y / ray.direction.y;
            if (t < 0f) return false;
            world = ray.origin + ray.direction * t;
            return true;
        }

        /// <summary>Preenche os quatro cantos da tela projetados no chão sem alocar arrays.</summary>
        public void GetGroundFrustum(Vector3[] outCorners)
        {
            if (outCorners == null || outCorners.Length < 4) return;
            if (Cam == null)
            {
                for (int i = 0; i < 4; i++) outCorners[i] = Focus;
                return;
            }
            _frustumScreenCorners[0] = new Vector2(0f, 0f);
            _frustumScreenCorners[1] = new Vector2(Screen.width, 0f);
            _frustumScreenCorners[2] = new Vector2(Screen.width, Screen.height);
            _frustumScreenCorners[3] = new Vector2(0f, Screen.height);
            for (int i = 0; i < 4; i++)
            {
                if (!ScreenToGround(_frustumScreenCorners[i], out outCorners[i]))
                {
                    var ray = Cam.ScreenPointToRay(_frustumScreenCorners[i]);
                    outCorners[i] = ray.origin + ray.direction * 200f;
                    outCorners[i].y = 0f;
                }
            }
        }

        /// <summary>Quatro cantos da tela projetados no chão (trapézio da câmera no minimapa).</summary>
        public Vector3[] GroundFrustum()
        {
            var pts = new Vector3[4];
            GetGroundFrustum(pts);
            return pts;
        }

        /// <summary>Volume global de pós-processamento AAA (bloom, tonemapping ACES, cor, vinheta).</summary>
        public static Volume CreatePostVolume(Transform parent) => CreatePostVolume(parent, null);

        /// <summary>Volume global de pós-processamento guiado pelo teatro/bioma ativo (cor, contraste, exposição, bloom e split-tone).</summary>
        public static Volume CreatePostVolume(Transform parent, SquadPlanetTheaterSpec theater)
        {
            var go = new GameObject("SquadPostVolume");
            go.transform.SetParent(parent, false);
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 50f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();

            var layout = theater != null ? theater.LayoutKind : SquadTheaterLayoutKind.FendaDeAurora;
            float bloomIntensity = 0.44f;
            float bloomThreshold = 1.06f;
            float bloomScatter = 0.58f;
            float postExposure = 0.14f;
            float contrast = 12f;
            float saturation = 10f;
            float vigIntensity = 0.20f;
            float temperature = -2f;
            Color shadowTone = new Color(0.32f, 0.40f, 0.46f, 1f);
            Color highlightTone = new Color(1.00f, 0.96f, 0.88f, 1f);
            Color vigColor = new Color(0.04f, 0.06f, 0.08f, 1f);
            float splitBalance = 0f;

            switch (layout)
            {
                case SquadTheaterLayoutKind.ArquipelagoAbissal:
                    bloomIntensity = 0.48f; bloomThreshold = 1.05f;
                    postExposure = 0.12f; contrast = 13f; saturation = 10f;
                    vigIntensity = 0.22f; temperature = -12f;
                    shadowTone = new Color(0.24f, 0.40f, 0.48f, 1f);
                    highlightTone = new Color(0.86f, 0.98f, 1.00f, 1f);
                    vigColor = new Color(0.02f, 0.07f, 0.11f, 1f);
                    splitBalance = -4f;
                    break;
                case SquadTheaterLayoutKind.CaldeiraVulcanica:
                    bloomIntensity = 0.56f; bloomThreshold = 1.02f;
                    postExposure = 0.08f; contrast = 16f; saturation = 12f;
                    vigIntensity = 0.26f; temperature = 14f;
                    shadowTone = new Color(0.34f, 0.24f, 0.30f, 1f);
                    highlightTone = new Color(1.00f, 0.82f, 0.62f, 1f);
                    vigColor = new Color(0.10f, 0.03f, 0.02f, 1f);
                    splitBalance = 6f;
                    break;
                case SquadTheaterLayoutKind.LabirintoPrismas:
                    bloomIntensity = 0.58f; bloomThreshold = 1.04f;
                    postExposure = 0.12f; contrast = 14f; saturation = 13f;
                    vigIntensity = 0.22f; temperature = -8f;
                    shadowTone = new Color(0.28f, 0.28f, 0.48f, 1f);
                    highlightTone = new Color(0.92f, 0.94f, 1.00f, 1f);
                    vigColor = new Color(0.05f, 0.04f, 0.12f, 1f);
                    splitBalance = -2f;
                    break;
                case SquadTheaterLayoutKind.CanyonDunas:
                    bloomIntensity = 0.38f; bloomThreshold = 1.12f;
                    postExposure = 0.10f; contrast = 13f; saturation = 9f;
                    vigIntensity = 0.18f; temperature = 10f;
                    shadowTone = new Color(0.42f, 0.32f, 0.28f, 1f);
                    highlightTone = new Color(1.00f, 0.94f, 0.78f, 1f);
                    vigColor = new Color(0.09f, 0.06f, 0.03f, 1f);
                    splitBalance = 5f;
                    break;
                case SquadTheaterLayoutKind.CidadelaEclipse:
                    bloomIntensity = 0.54f; bloomThreshold = 1.02f;
                    postExposure = 0.06f; contrast = 16f; saturation = 11f;
                    vigIntensity = 0.27f; temperature = -4f;
                    shadowTone = new Color(0.32f, 0.20f, 0.34f, 1f);
                    highlightTone = new Color(1.00f, 0.86f, 0.68f, 1f);
                    vigColor = new Color(0.07f, 0.02f, 0.06f, 1f);
                    splitBalance = -2f;
                    break;
            }

            if (theater?.Palette != null)
            {
                var p = theater.Palette;
                var palShadow = new Color(p.Fog.R, p.Fog.G, p.Fog.B, 1f);
                var palLight = new Color(p.Light.R, p.Light.G, p.Light.B, 1f);
                shadowTone = Color.Lerp(shadowTone, palShadow, 0.35f);
                highlightTone = Color.Lerp(highlightTone, palLight, 0.30f);
            }

            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(bloomIntensity); bloom.threshold.Override(bloomThreshold); bloom.scatter.Override(bloomScatter);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(postExposure); color.contrast.Override(contrast); color.saturation.Override(saturation);
            var split = profile.Add<SplitToning>(true);
            split.shadows.Override(shadowTone);
            split.highlights.Override(highlightTone);
            split.balance.Override(splitBalance);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(vigIntensity); vig.smoothness.Override(0.45f); vig.color.Override(vigColor);
            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(temperature);
            vol.sharedProfile = profile;
            var cleanup = go.AddComponent<SquadPostVolumeOwner>();
            cleanup.OwnedProfile = profile;
            return vol;
        }

        private sealed class SquadPostVolumeOwner : MonoBehaviour
        {
            public VolumeProfile OwnedProfile;
            private void OnDestroy()
            {
                if (OwnedProfile != null)
                {
                    SquadVisualKit.SafeDestroy(OwnedProfile);
                    OwnedProfile = null;
                }
            }
        }
    }
}
