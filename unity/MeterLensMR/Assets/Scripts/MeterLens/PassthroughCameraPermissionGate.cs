// Requests the Quest headset camera permission at runtime and makes the outcome explicit.
//
// OVRManager already requests horizonos.permission.HEADSET_CAMERA on startup, but it only
// emits a warning if the user denies it. Passthrough camera access then fails silently and
// object detection simply never produces anything. This gate keeps the camera-dependent
// components switched off until the permission is actually granted, and reports denial
// (including permanent "don't ask again" denial) through events the scene can react to.

using System.Collections;
using UnityEngine;
using UnityEngine.Events;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace MeterLens
{
    [DefaultExecutionOrder(-100)]
    public class PassthroughCameraPermissionGate : MonoBehaviour
    {
        public const string HeadsetCameraPermission = "horizonos.permission.HEADSET_CAMERA";

        [Tooltip("Components enabled once the headset camera permission is granted, and left " +
                 "disabled if it is denied. Typically PassthroughCameraAccess and ObjectDetectionAgent.")]
        [SerializeField] private Behaviour[] gatedComponents = new Behaviour[0];

        [Tooltip("Request the permission on Start if it has not been granted yet.")]
        [SerializeField] private bool requestOnStart = true;

        [Tooltip("Seconds to wait for the user to answer before reporting the request as unresolved.")]
        [SerializeField] private float requestTimeoutSeconds = 60f;

        [Header("Events")]
        public UnityEvent OnPermissionGranted;

        /// <summary>Raised with a human-readable reason when the permission is not available.</summary>
        public UnityEvent<string> OnPermissionDenied;

        /// <summary>True once the headset camera permission has been confirmed granted.</summary>
        public bool IsGranted { get; private set; }

        private bool _resolved;

        private void Awake()
        {
            // Hold the camera-dependent components off until we know where we stand.
            SetGatedComponentsEnabled(false);
        }

        private void Start()
        {
            if (requestOnStart)
            {
                RequestPermission();
            }
        }

        /// <summary>
        /// Requests the headset camera permission. Safe to call again after a denial,
        /// e.g. from a "retry" button.
        /// </summary>
        public void RequestPermission()
        {
            _resolved = false;

#if UNITY_ANDROID && !UNITY_EDITOR
            if (Permission.HasUserAuthorizedPermission(HeadsetCameraPermission))
            {
                Grant();
                return;
            }

            var callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += _ => Grant();
            callbacks.PermissionDenied += _ => Deny(
                "Headset camera permission was denied. Passthrough camera access and object " +
                "detection stay disabled. Grant it in Settings > Apps > MeterLens MR > Permissions.");
            Permission.RequestUserPermission(HeadsetCameraPermission, callbacks);

            StartCoroutine(TimeoutWatchdog());
#else
            // The permission is Android-only; in the Editor there is nothing to gate on.
            Debug.Log($"[{nameof(PassthroughCameraPermissionGate)}] Not an Android player build; " +
                      "treating headset camera permission as granted.");
            Grant();
#endif
        }

        private IEnumerator TimeoutWatchdog()
        {
            yield return new WaitForSecondsRealtime(requestTimeoutSeconds);
            if (_resolved)
            {
                yield break;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            // No callback fired. Re-check directly: the dialog may have been dismissed,
            // or the permission may be permanently denied so no dialog was ever shown.
            if (Permission.HasUserAuthorizedPermission(HeadsetCameraPermission))
            {
                Grant();
                yield break;
            }
#endif
            Deny($"No response to the headset camera permission request after {requestTimeoutSeconds:0} s. " +
                 "It may be permanently denied, in which case Android shows no dialog. " +
                 "Grant it in Settings > Apps > MeterLens MR > Permissions.");
        }

        private void Grant()
        {
            if (_resolved && IsGranted)
            {
                return;
            }

            _resolved = true;
            IsGranted = true;
            SetGatedComponentsEnabled(true);
            Debug.Log($"[{nameof(PassthroughCameraPermissionGate)}] Headset camera permission granted; " +
                      $"enabled {gatedComponents.Length} gated component(s).");
            OnPermissionGranted?.Invoke();
        }

        private void Deny(string reason)
        {
            if (_resolved)
            {
                return;
            }

            _resolved = true;
            IsGranted = false;
            SetGatedComponentsEnabled(false);
            Debug.LogError($"[{nameof(PassthroughCameraPermissionGate)}] {reason}");
            OnPermissionDenied?.Invoke(reason);
        }

        private void SetGatedComponentsEnabled(bool value)
        {
            foreach (var component in gatedComponents)
            {
                if (component != null)
                {
                    component.enabled = value;
                }
            }
        }
    }
}
