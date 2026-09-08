// Manual meter-origin placement (UI_SPEC.md "Manual meter placement and anchor lifecycle").
//
// The user points the controller or hand ray at the meter. A room-surface hit from
// MR Utility Kit is optional assistance; without a room the marker sits at an adjustable
// distance along the ray. Nearer/Further (5 cm) is the only depth control in that case.
// Nothing here recognises a meter: the marker is a user-chosen point.

using System;
using Meta.XR.MRUtilityKit;
using Oculus.Interaction;
using UnityEngine;

namespace MeterLens
{
    public class MeterOriginPlacer : MonoBehaviour
    {
        [SerializeField] private MeterLensSelectInput input;
        [SerializeField] private float defaultDistance = MeterLensDesignTokens.DefaultViewDistance;
        [SerializeField] private float maxRayDistance = 6f;
        [SerializeField] private float nudgeStep = MeterLensDesignTokens.NudgeStep;

        /// <summary>Raised whenever the preview marker pose changes.</summary>
        public event Action PreviewUpdated;

        public bool IsPlacing { get; private set; }
        public bool HasPreview { get; private set; }
        public bool HasSurfaceHit { get; private set; }
        public Pose MarkerPose { get; private set; }
        public float DistanceOffset { get; private set; }
        public float VerticalOffset { get; private set; }
        /// <summary>-1 = panel to the left of the marker (default), +1 = right.</summary>
        public int PanelSide { get; private set; } = -1;

        private Vector3 _baseHitPosition;
        private Vector3 _baseNormal;
        private Vector3 _baseRayDirection;
        private bool _hasBase;

        public float NudgeStep => nudgeStep;

        public void SetInput(MeterLensSelectInput selectInput)
        {
            input = selectInput;
        }

        /// <summary>Enter placement. If a previous marker pose exists it is shown until the ray moves the preview.</summary>
        public void Begin(Pose? restoreFrom = null)
        {
            IsPlacing = true;
            DistanceOffset = 0f;
            VerticalOffset = 0f;
            _hasBase = false;

            if (restoreFrom.HasValue)
            {
                MarkerPose = restoreFrom.Value;
                HasPreview = true;
                PreviewUpdated?.Invoke();
            }
            else
            {
                HasPreview = false;
            }
        }

        public void End()
        {
            IsPlacing = false;
        }

        private void Update()
        {
            if (!IsPlacing || input == null) return;
            if (!input.TryGetActiveRay(out Ray ray, out RayInteractor interactor)) return;

            // Freeze the preview while the ray is on UI (toolbar) so buttons can be pressed
            // without dragging the marker onto the toolbar.
            if (input.IsRayOverInteractable(interactor)) return;

            if (TryRoomHit(ray, out RaycastHit hit))
            {
                _baseHitPosition = hit.point;
                _baseNormal = hit.normal;
                HasSurfaceHit = true;
            }
            else
            {
                _baseHitPosition = ray.GetPoint(defaultDistance);
                _baseNormal = -ray.direction;
                HasSurfaceHit = false;
            }
            _baseRayDirection = ray.direction.normalized;
            _hasBase = true;
            RecomputePose();
        }

        private bool TryRoomHit(Ray ray, out RaycastHit hit)
        {
            hit = default;
            var mruk = MRUK.Instance;
            if (mruk == null) return false;
            MRUKRoom room = mruk.GetCurrentRoom();
            if (room == null) return false;
            return room.Raycast(ray, maxRayDistance, out hit);
        }

        private void RecomputePose()
        {
            if (!_hasBase) return;
            Vector3 position = _baseHitPosition
                               + _baseRayDirection * DistanceOffset
                               + Vector3.up * VerticalOffset;
            MarkerPose = new Pose(position, MarkerRotation(_baseNormal, _baseRayDirection));
            HasPreview = true;
            PreviewUpdated?.Invoke();
        }

        /// <summary>Marker +Z points into the surface (away from the user), matching the panel convention.</summary>
        private static Quaternion MarkerRotation(Vector3 surfaceNormal, Vector3 rayDirection)
        {
            Vector3 forward = -surfaceNormal;
            if (Mathf.Abs(surfaceNormal.y) > 0.9f)
            {
                // Floor or ceiling hit: face along the ray instead of straight up/down.
                forward = rayDirection;
                forward.y = 0f;
            }
            if (forward.sqrMagnitude < 1e-6f) forward = Vector3.forward;
            return Quaternion.LookRotation(forward.normalized, Vector3.up);
        }

        // ---- Toolbar controls ----

        public void NudgeNearer() => NudgeDistance(-nudgeStep);
        public void NudgeFurther() => NudgeDistance(nudgeStep);
        public void NudgeRaise() => NudgeVertical(nudgeStep);
        public void NudgeLower() => NudgeVertical(-nudgeStep);

        public void NudgeDistance(float metres)
        {
            DistanceOffset += metres;
            RecomputePose();
        }

        public void NudgeVertical(float metres)
        {
            VerticalOffset += metres;
            RecomputePose();
        }

        public void SetPanelSide(int side)
        {
            PanelSide = side < 0 ? -1 : 1;
            PreviewUpdated?.Invoke();
        }

        /// <summary>
        /// Default compact-panel pose for a marker: centre 0.45 m to the side and 0.15 m above,
        /// facing the user with roll locked (yaw only).
        /// </summary>
        public Pose ComputeDefaultPanelPose(Pose marker, Transform head)
        {
            Vector3 headPos = head != null ? head.position : marker.position - marker.forward;
            Vector3 view = marker.position - headPos;
            view.y = 0f;
            if (view.sqrMagnitude < 1e-6f) view = Vector3.ProjectOnPlane(marker.forward, Vector3.up);
            if (view.sqrMagnitude < 1e-6f) view = Vector3.forward;
            view.Normalize();

            Vector3 right = Vector3.Cross(Vector3.up, view);
            Vector3 position = marker.position
                               + right * (PanelSide * MeterLensDesignTokens.PanelLateralOffset)
                               + Vector3.up * MeterLensDesignTokens.PanelVerticalOffset;
            return new Pose(position, FaceAwayFrom(position, headPos));
        }

        /// <summary>Yaw-only rotation whose +Z points away from the head, so canvas content faces the user.</summary>
        public static Quaternion FaceAwayFrom(Vector3 position, Vector3 headPosition)
        {
            Vector3 forward = position - headPosition;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-6f) forward = Vector3.forward;
            return Quaternion.LookRotation(forward.normalized, Vector3.up);
        }
    }
}
