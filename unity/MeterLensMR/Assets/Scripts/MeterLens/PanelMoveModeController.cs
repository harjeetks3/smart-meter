// Button-based Move fallback (UI_SPEC.md: "a labelled Move action equivalent to grabbing").
//
// While active, the plate rides the active ray at the distance it had when Move was pressed,
// keeping its perpendicular offset from the ray, yaw-facing the user. A select ends the move.
// The scene controller applies the near-limit rule and stores the new offset afterwards.

using Oculus.Interaction;
using UnityEngine;

namespace MeterLens
{
    public class PanelMoveModeController : MonoBehaviour
    {
        [SerializeField] private MeterLensSelectInput input;

        public bool IsActive { get; private set; }

        private Transform _panel;
        private Transform _head;
        private float _distanceAlongRay;
        private Vector3 _offsetInRaySpace;
        private Quaternion _lastRayRotation;
        private bool _hasRayFrame;

        public void SetInput(MeterLensSelectInput selectInput)
        {
            input = selectInput;
        }

        public void Begin(Transform panel, Transform head)
        {
            _panel = panel;
            _head = head;
            _hasRayFrame = false;

            if (input != null && input.TryGetActiveRay(out Ray ray, out _))
            {
                CaptureRayFrame(ray);
            }
            else
            {
                // No ray yet: fall back to the head as the steering frame.
                CaptureRayFrame(new Ray(head.position, head.forward));
            }
            IsActive = true;
        }

        private void CaptureRayFrame(Ray ray)
        {
            Vector3 toPanel = _panel.position - ray.origin;
            _distanceAlongRay = Mathf.Max(0.2f, Vector3.Dot(toPanel, ray.direction));
            Quaternion rayRot = Quaternion.LookRotation(ray.direction, Vector3.up);
            Vector3 onRay = ray.origin + ray.direction * _distanceAlongRay;
            _offsetInRaySpace = Quaternion.Inverse(rayRot) * (_panel.position - onRay);
            _lastRayRotation = rayRot;
            _hasRayFrame = true;
        }

        public void End()
        {
            IsActive = false;
            _panel = null;
        }

        private void Update()
        {
            if (!IsActive || _panel == null || input == null) return;
            if (!input.TryGetActiveRay(out Ray ray, out _)) return;

            if (!_hasRayFrame) CaptureRayFrame(ray);

            Quaternion rayRot = Quaternion.LookRotation(ray.direction, Vector3.up);
            Vector3 position = ray.origin + ray.direction * _distanceAlongRay + rayRot * _offsetInRaySpace;
            Quaternion rotation = _head != null
                ? MeterOriginPlacer.FaceAwayFrom(position, _head.position)
                : Quaternion.LookRotation(Vector3.ProjectOnPlane(ray.direction, Vector3.up).normalized, Vector3.up);
            _panel.SetPositionAndRotation(position, rotation);
            _lastRayRotation = rayRot;
        }
    }
}
