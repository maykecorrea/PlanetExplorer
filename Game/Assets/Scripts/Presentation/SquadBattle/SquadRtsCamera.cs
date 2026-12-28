using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Câmera RTS: pan por WASD/setas/bordas da tela/arrastar com botão do meio, zoom suave na roda (com leve inclinação
    /// estilo WC3), Alt+roda gira, limites do mapa e foco suave em pontos (F1-F3, grupos, alertas, minimapa).
    /// </summary>
    public sealed class SquadRtsCamera : MonoBehaviour
    {
        public Camera Cam { get; private set; }
        public Vector3 Focus;
        public float MapSize = 168f;
        public float Zoom = 0.45f; // 0 = perto, 1 = longe
        public float Yaw = 45f;
        public bool EdgePan = true;

        private float _targetZoom = 0.45f;
        private Vector3 _focusVelocity;
        private Vector3? _flyTo;
        private Vector2 _middleDragLast;

        public const float MinDist = 26f, MaxDist = 72f;
        public const float MinCameraHeight = 20.5f;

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
            rig.Apply();
            return rig;
        }

        public void FlyTo(Vector3 p) { _flyTo = new Vector3(p.x, 0f, p.z); }
        public void JumpTo(Vector3 p) { _flyTo = null; Focus = new Vector3(p.x, 0f, p.z); Apply(); }

        public void Tick(float dt, bool pointerOverUi, bool allowKeys)
        {
            var kb = Keyboard.current; var mouse = Mouse.current;
            Vector3 move = Vector3.zero;
            if (allowKeys && kb != null)
            {
                // Letras ficam para comandos (A/S/H/P/Q/W/E/R): câmera nas setas, como no WC3.
                if (kb.upArrowKey.isPressed) move.z += 1f;
                if (kb.downArrowKey.isPressed) move.z -= 1f;
                if (kb.leftArrowKey.isPressed) move.x -= 1f;
                if (kb.rightArrowKey.isPressed) move.x += 1f;
            }
            if (EdgePan && mouse != null && Application.isFocused)
            {
                var mp = mouse.position.ReadValue();
                const float edge = 6f;
                if (mp.x <= edge) move.x -= 1f; else if (mp.x >= Screen.width - edge) move.x += 1f;
                if (mp.y <= edge) move.z -= 1f; else if (mp.y >= Screen.height - edge) move.z += 1f;
            }
            float dist = Mathf.Lerp(MinDist, MaxDist, Zoom);
            float speed = dist * 1.25f * (kb != null && kb.shiftKey.isPressed ? 1.8f : 1f);
            if (move.sqrMagnitude > 0.01f)
            {
                _flyTo = null;
                var rot = Quaternion.Euler(0f, Yaw, 0f);
                Focus += rot * move.normalized * speed * dt;
            }
            if (mouse != null)
            {
                if (mouse.middleButton.wasPressedThisFrame) _middleDragLast = mouse.position.ReadValue();
                if (mouse.middleButton.isPressed)
                {
                    var mp = mouse.position.ReadValue();
                    var d = mp - _middleDragLast; _middleDragLast = mp;
                    var rot = Quaternion.Euler(0f, Yaw, 0f);
                    Focus -= rot * new Vector3(d.x, 0f, d.y) * dist * 0.0022f;
                    _flyTo = null;
                }
                if (!pointerOverUi)
                {
                    float scroll = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scroll) > 0.01f)
                    {
                        if (kb != null && kb.altKey.isPressed) Yaw += Mathf.Sign(scroll) * 7.5f;
                        else _targetZoom = Mathf.Clamp01(_targetZoom - Mathf.Sign(scroll) * 0.08f);
                    }
                }
            }
            if (_flyTo.HasValue)
            {
                Focus = Vector3.SmoothDamp(Focus, _flyTo.Value, ref _focusVelocity, 0.18f, Mathf.Infinity, dt);
                if ((Focus - _flyTo.Value).sqrMagnitude < 0.04f) _flyTo = null;
            }
            Zoom = Mathf.Lerp(Zoom, _targetZoom, 1f - Mathf.Exp(-dt * 10f));
            Focus.x = Mathf.Clamp(Focus.x, 8f, MapSize - 8f);
            Focus.z = Mathf.Clamp(Focus.z, 4f, MapSize - 14f);
            Apply();
        }

        public void Apply()
        {
            float dist = Mathf.Lerp(MinDist, MaxDist, Zoom);
            float pitch = Mathf.Lerp(50f, 62f, Zoom);
            var rot = Quaternion.Euler(pitch, Yaw, 0f);
            Vector3 pos = Focus + rot * new Vector3(0f, 0f, -dist);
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

        /// <summary>Quatro cantos da tela projetados no chão (trapézio da câmera no minimapa).</summary>
        public Vector3[] GroundFrustum()
        {
            var pts = new Vector3[4];
            var corners = new[] { new Vector2(0, 0), new Vector2(Screen.width, 0), new Vector2(Screen.width, Screen.height), new Vector2(0, Screen.height) };
            for (int i = 0; i < 4; i++)
            {
                if (!ScreenToGround(corners[i], out pts[i]))
                {
                    var ray = Cam.ScreenPointToRay(corners[i]);
                    pts[i] = ray.origin + ray.direction * 200f; pts[i].y = 0f;
                }
            }
            return pts;
        }

        /// <summary>Volume global de pós-processamento AAA (bloom, tonemapping ACES, cor, vinheta).</summary>
        public static Volume CreatePostVolume(Transform parent)
        {
            var go = new GameObject("SquadPostVolume");
            go.transform.SetParent(parent, false);
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 50f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.9f); bloom.threshold.Override(1.0f); bloom.scatter.Override(0.65f);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.25f); color.contrast.Override(14f); color.saturation.Override(12f);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.26f); vig.smoothness.Override(0.45f);
            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(-6f);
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
