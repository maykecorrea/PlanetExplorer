using System;
using PlanetDiscover.Core.SquadBattle;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Câmera RTS: pan por setas/bordas da tela/arrastar com botão do meio (WASD e Q/E ficam 100% livres para
    /// habilidades/comandos RTS no modo Clássico e para movimento livre do herói quando [V] está ativo),
    /// zoom suave na roda (com inclinação estilo WC3), Alt+roda ou [/] giram o Yaw, Alt+R/Home restaura Yaw,
    /// marcadores de câmera em Ctrl+F6..F9 (salvar) e F6..F9 (ir — sem conflito com heróis F1..F5, menu F10 ou ajuda F11),
    /// limites do mapa compensados pelo Yaw, acompanhamento suave do herói ([Y]/[V]) e foco em pontos (F1-F5, grupos, alertas, minimapa).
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
        public bool FreeHeroMoveActive { get; set; }
        public bool FollowHero { get; private set; }

        public const int BookmarkSlotCount = 4;
        public event Action<int, bool> OnBookmarkChanged;

        private float _targetZoom = 0.45f;
        private Vector3 _focusVelocity;
        private Vector3? _flyTo;
        private Vector2 _middleDragLast;
        private bool _middleDragging;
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
        public const float MinDist = 26f, MaxDist = 72f;
        public const float MinCameraHeight = 20.5f;
        private const float BaseClampMargin = 8f;
        private const float ForwardPerspectiveBias = 5f;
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
            Focus = new Vector3(p.x, 0f, p.z);
            ClampFocusToMap();
            Apply();
        }

        public void Tick(float dt, bool pointerOverUi, bool allowKeys)
        {
            Tick(dt, pointerOverUi, allowKeys, false);
        }

        public void Tick(float dt, bool pointerOverUi, bool allowKeys, bool freeHeroMove)
        {
            var kb = Keyboard.current; var mouse = Mouse.current;
            bool allowInput = allowKeys && !SquadBattleController.IsExternalModalOpen();
            bool allowPan = allowInput && !pointerOverUi;
            // FollowHero é desacoplado de freeHeroMove: [Y] apenas acompanha suavemente e cede ao pan/arraste manual.
            bool _unusedFreeHero = freeHeroMove || FreeHeroMoveActive;
            _ = _unusedFreeHero;
            Vector3 move = Vector3.zero;
            float targetYawSpeed = 0f;
            if (allowInput && kb != null)
            {
                bool ctrl = kb.ctrlKey.isPressed;
                bool alt = kb.altKey.isPressed;
                bool shift = kb.shiftKey.isPressed;

                // Pan por setas (nunca colide com WASD/Q/E/A/S/D de comandos e habilidades RTS).
                if (!ctrl && !alt)
                {
                    if (kb.upArrowKey.isPressed) move.z += 1f;
                    if (kb.downArrowKey.isPressed) move.z -= 1f;
                    if (kb.leftArrowKey.isPressed) move.x -= 1f;
                    if (kb.rightArrowKey.isPressed) move.x += 1f;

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
            _yawVelocity = Mathf.Lerp(_yawVelocity, targetYawSpeed, 1f - Mathf.Exp(-Mathf.Max(0f, dt) * 12f));
            if (Mathf.Abs(_yawVelocity) > 0.05f)
                Yaw += _yawVelocity * dt;

            if (EdgePanEnabled && allowPan && mouse != null && Application.isFocused)
            {
                var mp = mouse.position.ReadValue();
                if (mp.x >= 0f && mp.y >= 0f && mp.x <= Screen.width && mp.y <= Screen.height)
                {
                    float edge = Mathf.Clamp(Screen.height * 0.012f, 6f, 24f);
                    if (mp.x <= edge) move.x -= 1f; else if (mp.x >= Screen.width - edge) move.x += 1f;
                    if (mp.y <= edge) move.z -= 1f; else if (mp.y >= Screen.height - edge) move.z += 1f;
                }
            }
            float dist = Mathf.Lerp(MinDist, MaxDist, Zoom);
            float speedMult = Mathf.Clamp(PanSpeedMultiplier, 0.25f, 3f);
            float speed = dist * 1.25f * speedMult * (kb != null && kb.shiftKey.isPressed ? 1.8f : 1f);
            if (move.sqrMagnitude > 0.01f)
            {
                _flyTo = null;
                FollowHero = false;
                var rot = Quaternion.Euler(0f, Yaw, 0f);
                Focus += rot * move.normalized * speed * dt;
            }
            if (mouse != null && allowPan)
            {
                if (mouse.middleButton.wasPressedThisFrame)
                {
                    _middleDragging = true;
                    _middleDragLast = mouse.position.ReadValue();
                }
                if (mouse.middleButton.isPressed && _middleDragging)
                {
                    var mp = mouse.position.ReadValue();
                    var d = mp - _middleDragLast; _middleDragLast = mp;
                    if (d.sqrMagnitude > 0.25f)
                    {
                        var rot = Quaternion.Euler(0f, Yaw, 0f);
                        Focus -= rot * new Vector3(d.x, 0f, d.y) * dist * 0.0022f;
                        _flyTo = null;
                        FollowHero = false;
                    }
                }
                else if (!mouse.middleButton.isPressed)
                {
                    _middleDragging = false;
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    if (kb != null && kb.altKey.isPressed) Yaw += Mathf.Sign(scroll) * 7.5f;
                    else _targetZoom = Mathf.Clamp01(_targetZoom - Mathf.Sign(scroll) * 0.08f);
                }
            }
            else
            {
                _middleDragging = false;
            }
            if (_flyTo.HasValue)
            {
                Focus = Vector3.SmoothDamp(Focus, _flyTo.Value, ref _focusVelocity, 0.18f, Mathf.Infinity, dt);
                if ((Focus - _flyTo.Value).sqrMagnitude < 0.04f) _flyTo = null;
            }
            else if (FollowHero && _followPosProvider != null)
            {
                var targetPos = _followPosProvider();
                if (targetPos.HasValue)
                {
                    Vector3 desired = new Vector3(targetPos.Value.x, 0f, targetPos.Value.z);
                    Focus = Vector3.SmoothDamp(Focus, desired, ref _focusVelocity, 0.14f, Mathf.Infinity, dt);
                }
            }
            if (_shakeTimer > 0f && dt > 0f)
            {
                _shakeTimer = Mathf.Max(0f, _shakeTimer - dt);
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
            Zoom = Mathf.Lerp(Zoom, _targetZoom, 1f - Mathf.Exp(-dt * 10f));
            ClampFocusToMap();
            Apply();
        }

        private void ClampFocusToMap()
        {
            float yawRad = Yaw * Mathf.Deg2Rad;
            float fwdX = Mathf.Sin(yawRad);
            float fwdZ = Mathf.Cos(yawRad);
            float biasX = fwdX * ForwardPerspectiveBias;
            float biasZ = fwdZ * ForwardPerspectiveBias;
            float halfMap = MapSize * 0.5f;
            float maxBound = Mathf.Max(halfMap, MapSize - MinAbsoluteClampPad);
            float minX = Mathf.Clamp(BaseClampMargin - biasX, MinAbsoluteClampPad, halfMap);
            float maxX = Mathf.Clamp(MapSize - BaseClampMargin - biasX, halfMap, maxBound);
            float minZ = Mathf.Clamp(BaseClampMargin - biasZ, MinAbsoluteClampPad, halfMap);
            float maxZ = Mathf.Clamp(MapSize - BaseClampMargin - biasZ, halfMap, maxBound);
            Focus.x = Mathf.Clamp(Focus.x, minX, maxX);
            Focus.z = Mathf.Clamp(Focus.z, minZ, maxZ);
        }

        public void Apply()
        {
            float dist = Mathf.Lerp(MinDist, MaxDist, Zoom);
            float pitch = Mathf.Lerp(50f, 62f, Zoom);
            var rot = Quaternion.Euler(pitch, Yaw, 0f);
            Vector3 pos = Focus + rot * new Vector3(0f, 0f, -dist) + _shakeOffset;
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
