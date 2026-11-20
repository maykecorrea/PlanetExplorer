using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Câmera orbital HD-2D estilo Octopath/FFT: inclinação diorama, rotação suave em 45° (Q/E),
    /// zoom com roda do mouse e alternância automática para visão galáctica no Mapa Estelar.
    /// </summary>
    public class HD2DCameraRig : MonoBehaviour
    {
        public Camera TargetCamera;
        public float Distance = 20f;
        public float MinDistance = 8f;
        public float MaxDistance = 44f;
        public float PitchDegrees = 40f;
        public float YawDegrees = 45f;
        public float SmoothSpeed = 10f;

        private Vector3 _focusPoint = Vector3.zero;
        private float _targetYaw = 45f;
        private float _targetDistance = 20f;
        private float _targetStarMapDistance = StarMapRenderer.Phase1CameraDistance;
        private float _targetPitch = 40f;

        public bool IsStarMapView { get; set; }
        public float StarMapZoomDistance => _targetStarMapDistance;

        public void SetStarMapZoomDistance(float dist)
        {
            _targetStarMapDistance = Mathf.Clamp(dist, 20f, 450f);
        }

        public void SetFocus(Vector3 worldPos) => _focusPoint = worldPos;

        public void SnapToFocus(Vector3 worldPos)
        {
            _focusPoint = worldPos;
            UpdateTransform(1f);
        }

        public void RotateStep(float deltaDegrees) => _targetYaw += deltaDegrees;

        private void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (kb != null)
            {
                if (kb.qKey.wasPressedThisFrame) _targetYaw -= 45f;
                if (kb.eKey.wasPressedThisFrame) _targetYaw += 45f;
            }

            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    if (IsStarMapView)
                    {
                        float factor = scroll > 0 ? 0.84f : 1.19f;
                        _targetStarMapDistance = Mathf.Clamp(_targetStarMapDistance * factor, 20f, 450f);
                    }
                    else
                    {
                        float step = scroll > 0 ? -1.5f : 1.5f;
                        _targetDistance = Mathf.Clamp(_targetDistance + step, MinDistance, MaxDistance);
                    }
                }

                if (mouse.rightButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    _targetYaw += delta.x * 0.25f;
                    _targetPitch = Mathf.Clamp(_targetPitch - delta.y * 0.20f, 22f, 68f);
                }
            }

            UpdateTransform(Mathf.Clamp01(Time.unscaledDeltaTime * SmoothSpeed));
        }

        private void UpdateTransform(float t)
        {
            if (TargetCamera == null) TargetCamera = Camera.main;
            if (TargetCamera == null) return;

            TargetCamera.farClipPlane = IsStarMapView ? 2500f : 350f;
            float desiredDist = IsStarMapView ? _targetStarMapDistance : _targetDistance;
            float desiredPitch = IsStarMapView ? Mathf.Lerp(32f, 52f, Mathf.InverseLerp(38f, 420f, _targetStarMapDistance)) : _targetPitch;
            Vector3 desiredFocus = IsStarMapView ? Vector3.zero : _focusPoint;

            YawDegrees = Mathf.LerpAngle(YawDegrees, _targetYaw, t);
            Distance = Mathf.Lerp(Distance, desiredDist, t);
            PitchDegrees = Mathf.Lerp(PitchDegrees, desiredPitch, t);

            Quaternion rot = Quaternion.Euler(PitchDegrees, YawDegrees, 0f);
            Vector3 camPos = desiredFocus - (rot * Vector3.forward) * Distance;

            TargetCamera.transform.position = Vector3.Lerp(TargetCamera.transform.position, camPos, t == 1f ? 1f : Mathf.Min(1f, t * 1.4f));
            TargetCamera.transform.LookAt(desiredFocus);
        }
    }
}
