// One-grab transformer for the Instrument Plate rail.
//
// The plate follows the grab point 1:1 with roll (and pitch) locked, so the plate always
// stays upright. Yaw follows the hand. Near-limit snap-back and the single re-face on
// release are handled by the scene controller through TransformEnded.

using System;
using Oculus.Interaction;
using UnityEngine;

namespace MeterLens
{
    public class PanelRailTransformer : MonoBehaviour, ITransformer
    {
        public event Action TransformBegan;
        public event Action TransformEnded;

        public bool IsTransforming { get; private set; }

        private IGrabbable _grabbable;
        private Vector3 _grabLocalPosition;   // grab point in target local space
        private Quaternion _grabLocalRotation; // grab rotation relative to target rotation

        public void Initialize(IGrabbable grabbable)
        {
            _grabbable = grabbable;
        }

        public void BeginTransform()
        {
            Transform target = _grabbable.Transform;
            Pose grab = _grabbable.GrabPoints[0];
            _grabLocalPosition = target.InverseTransformPoint(grab.position);
            _grabLocalRotation = Quaternion.Inverse(target.rotation) * grab.rotation;
            IsTransforming = true;
            TransformBegan?.Invoke();
        }

        public void UpdateTransform()
        {
            Transform target = _grabbable.Transform;
            Pose grab = _grabbable.GrabPoints[0];

            // Full rotation the grab implies, then keep only yaw so the plate stays level.
            Quaternion implied = grab.rotation * Quaternion.Inverse(_grabLocalRotation);
            Vector3 forward = implied * Vector3.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-6f)
            {
                forward = target.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude < 1e-6f) forward = Vector3.forward;
            }
            Quaternion yawOnly = Quaternion.LookRotation(forward.normalized, Vector3.up);

            // Position so the original grab point stays under the hand.
            Vector3 scaledLocal = Vector3.Scale(_grabLocalPosition, target.lossyScale);
            Vector3 position = grab.position - yawOnly * scaledLocal;

            target.SetPositionAndRotation(position, yawOnly);
        }

        public void EndTransform()
        {
            IsTransforming = false;
            TransformEnded?.Invoke();
        }
    }
}
