using UnityEngine;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;

namespace PlanetDiscover.Presentation.Mounts
{
    /// <summary>
    /// Eleva suavemente a camera principal durante o voo/hover da montaria (sem drift acumulado)
    /// e reposiciona a barra aerea "HeroOverheadVitals" usando a camera ja elevada.
    /// </summary>
    [DefaultExecutionOrder(950)]
    public sealed class MountFlightCameraAndVitalsFollower : MonoBehaviour
    {
        private const float LiftSmoothingRate = 10f;
        private const float MaxDeltaTime = 0.05f;
        private const float OverheadHeadOffsetY = 0.30f;
        private const float OverheadMaxDistance = 180f;
        private const float OverheadMinDepth = 0.1f;
        private const float LiftEpsilon = 1e-4f;
        private const float CameraDriftSqrTolerance = 1e-4f;
        private const float MinApplyLiftMeters = 0.002f;
        private const float SnapZeroTargetThreshold = 0.001f;
        private const float SnapZeroSmoothedThreshold = 0.005f;
        private const string HeroOverheadObjectName = "HeroOverheadVitals";

        private HeroMountRigController _rig;
        private float _smoothedLiftY;
        private Camera _lastCamera;
        private Vector3 _lastLiftedCameraPos;
        private float _lastAppliedLiftY;
        private RectTransform _heroOverheadRt;
        private Canvas _heroOverheadCanvas;
        private WorldOverheadVitalsAndTargetOverlay _cachedOverlay;

        private void Awake()
        {
            _rig = GetComponent<HeroMountRigController>();
        }

        private void LateUpdate()
        {
            if (_rig == null)
            {
                _rig = GetComponent<HeroMountRigController>();
            }

            float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, MaxDeltaTime);
            float targetLift = (_rig != null && _rig.IsMounted) ? Mathf.Max(0f, _rig.CurrentCameraLiftMeters) : 0f;
            if (float.IsNaN(targetLift) || float.IsInfinity(targetLift))
            {
                targetLift = 0f;
            }

            float lerp = dt > 0f ? (1f - Mathf.Exp(-LiftSmoothingRate * dt)) : 1f;
            _smoothedLiftY = Mathf.Lerp(_smoothedLiftY, targetLift, lerp);
            if (float.IsNaN(_smoothedLiftY) || float.IsInfinity(_smoothedLiftY))
            {
                _smoothedLiftY = 0f;
            }

            if (targetLift <= SnapZeroTargetThreshold && _smoothedLiftY < SnapZeroSmoothedThreshold)
            {
                _smoothedLiftY = 0f;
            }

            Camera cam = Camera.main;

            // Anti-drift: desfaz o deslocamento do frame anterior se a camera nao foi movida externamente.
            RestoreCameraLiftIfUnchanged();

            if (cam != null && _smoothedLiftY > MinApplyLiftMeters)
            {
                cam.transform.position += Vector3.up * _smoothedLiftY;
                _lastLiftedCameraPos = cam.transform.position;
                _lastAppliedLiftY = _smoothedLiftY;
                _lastCamera = cam;
            }
            else
            {
                _lastAppliedLiftY = 0f;
                _lastCamera = cam;
            }

            UpdateHeroOverheadPosition(cam);
        }

        private void UpdateHeroOverheadPosition(Camera cam)
        {
            WorldOverheadVitalsAndTargetOverlay overlay = WorldOverheadVitalsAndTargetOverlay.ActiveInstance;
            if (overlay != _cachedOverlay || _heroOverheadRt == null)
            {
                _cachedOverlay = overlay;
                if (overlay != null)
                {
                    _heroOverheadRt = overlay.transform.Find(HeroOverheadObjectName) as RectTransform;
                    _heroOverheadCanvas = overlay.GetComponentInParent<Canvas>();
                }
                else
                {
                    _heroOverheadRt = null;
                    _heroOverheadCanvas = null;
                }
            }

            if (_rig == null || !_rig.IsMounted || cam == null || _heroOverheadRt == null || UIInputBlocker.IsModalOpen)
            {
                return;
            }

            if (!_rig.TryGetRiderHeadWorldPosition(out Vector3 liveHeadWorld))
            {
                return;
            }

            Vector3 sp = cam.WorldToScreenPoint(liveHeadWorld + Vector3.up * OverheadHeadOffsetY);
            if (sp.z > OverheadMinDepth && sp.z <= OverheadMaxDistance)
            {
                if (!_heroOverheadRt.gameObject.activeSelf)
                {
                    _heroOverheadRt.gameObject.SetActive(true);
                }

                var parentRt = _heroOverheadRt.parent as RectTransform;
                Camera canvasCam = (_heroOverheadCanvas != null && _heroOverheadCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                    ? _heroOverheadCanvas.worldCamera
                    : null;

                if (parentRt != null
                    && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                        parentRt,
                        new Vector2(sp.x, sp.y),
                        canvasCam,
                        out Vector2 localPt))
                {
                    _heroOverheadRt.anchoredPosition = localPt;
                }
            }
            else if (_heroOverheadRt.gameObject.activeSelf)
            {
                _heroOverheadRt.gameObject.SetActive(false);
            }
        }

        private void RestoreCameraLiftIfUnchanged()
        {
            if (_lastCamera != null
                && _lastAppliedLiftY > LiftEpsilon
                && Vector3.SqrMagnitude(_lastCamera.transform.position - _lastLiftedCameraPos) < CameraDriftSqrTolerance)
            {
                _lastCamera.transform.position -= Vector3.up * _lastAppliedLiftY;
            }

            _lastAppliedLiftY = 0f;
        }

        private void OnDisable()
        {
            RestoreCameraLiftIfUnchanged();
        }

        private void OnDestroy()
        {
            RestoreCameraLiftIfUnchanged();
        }
    }
}
