// Select-gesture and active-ray source for MeterLens.
//
// Reuses the selectors the installed Meta Interaction SDK rig already drives its ray
// interactors with (ControllerSelector for the index trigger, IndexPinchSelector for hands),
// so "confirm" means exactly what the rig treats as select. No new input mapping is added.
//
// In the Editor with no XR device active, a keyboard/camera fallback is used so placement
// logic can be exercised without a headset. That fallback compiles out of player builds.

using System;
using System.Collections.Generic;
using Oculus.Interaction;
using UnityEngine;
using UnityEngine.XR;
#if UNITY_EDITOR && ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MeterLens
{
    public class MeterLensSelectInput : MonoBehaviour
    {
        /// <summary>Raised on the select-down edge. The argument is the RayInteractor bound to the selector, or null.</summary>
        public event Action<RayInteractor> SelectDown;

        private readonly List<Binding> _bindings = new List<Binding>();
        private RayInteractor _lastSelectRay;
        private RayInteractor[] _rays = Array.Empty<RayInteractor>();

        private class Binding
        {
            public ISelector Selector;
            public RayInteractor Ray;
            public Action Handler;
        }

        public bool UsingEditorFallback
        {
            get
            {
#if UNITY_EDITOR
                return !XRSettings.isDeviceActive;
#else
                return false;
#endif
            }
        }

        private void OnEnable()
        {
            Rebind();
        }

        private void OnDisable()
        {
            Unbind();
        }

        /// <summary>Re-scan the scene for rig selectors. Call if the interaction rig is rebuilt at runtime.</summary>
        public void Rebind()
        {
            Unbind();

            _rays = FindObjectsByType<RayInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            foreach (var selector in FindObjectsByType<ControllerSelector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Bind(selector, FindRayFor(selector));
            }
            foreach (var selector in FindObjectsByType<IndexPinchSelector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Bind(selector, FindRayFor(selector));
            }

            Debug.Log($"[MeterLens] SelectInput bound {_bindings.Count} rig selector(s), {_rays.Length} ray interactor(s)." +
                      (UsingEditorFallback ? " Editor fallback active (no XR device)." : string.Empty));
        }

        private void Bind(ISelector selector, RayInteractor ray)
        {
            var binding = new Binding { Selector = selector, Ray = ray };
            binding.Handler = () =>
            {
                if (binding.Ray != null) _lastSelectRay = binding.Ray;
                SelectDown?.Invoke(binding.Ray);
            };
            selector.WhenSelected += binding.Handler;
            _bindings.Add(binding);
        }

        private void Unbind()
        {
            foreach (var b in _bindings)
            {
                if (b.Selector != null) b.Selector.WhenSelected -= b.Handler;
            }
            _bindings.Clear();
        }

        private static RayInteractor FindRayFor(Component selector)
        {
            var ray = selector.GetComponent<RayInteractor>();
            if (ray == null) ray = selector.GetComponentInParent<RayInteractor>();
            if (ray == null) ray = selector.GetComponentInChildren<RayInteractor>(true);
            return ray;
        }

        /// <summary>
        /// The ray the user is currently pointing with. Prefers the interactor that last selected,
        /// then any enabled ray interactor (right side first), then the Editor fallback camera ray.
        /// </summary>
        public bool TryGetActiveRay(out Ray ray, out RayInteractor interactor)
        {
            interactor = null;

            if (IsUsable(_lastSelectRay))
            {
                interactor = _lastSelectRay;
            }
            else
            {
                RayInteractor fallback = null;
                foreach (var r in _rays)
                {
                    if (!IsUsable(r)) continue;
                    if (r.name.IndexOf("Right", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        (r.transform.parent != null && r.transform.parent.name.IndexOf("Right", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        interactor = r;
                        break;
                    }
                    if (fallback == null) fallback = r;
                }
                if (interactor == null) interactor = fallback;
            }

            if (interactor != null)
            {
                ray = interactor.Ray;
                return true;
            }

#if UNITY_EDITOR
            if (UsingEditorFallback && Camera.main != null)
            {
                var cam = Camera.main.transform;
                ray = new Ray(cam.position, cam.forward);
                return true;
            }
#endif
            ray = default;
            return false;
        }

        private static bool IsUsable(RayInteractor r)
        {
            return r != null && r.isActiveAndEnabled && r.State != InteractorState.Disabled;
        }

        /// <summary>True while the given ray is hovering or selecting an ISDK interactable (UI or rail).</summary>
        public bool IsRayOverInteractable(RayInteractor ray)
        {
            return ray != null && (ray.State == InteractorState.Hover || ray.State == InteractorState.Select);
        }

        /// <summary>True if any usable ray is currently hovering or selecting an interactable.</summary>
        public bool IsAnyRayOverInteractable()
        {
            foreach (var r in _rays)
            {
                if (IsUsable(r) && IsRayOverInteractable(r)) return true;
            }
            return false;
        }

#if UNITY_EDITOR
        private void Update()
        {
            if (!UsingEditorFallback) return;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame)
            {
                SelectDown?.Invoke(null);
            }
#endif
        }

        /// <summary>Editor/test hook: raise a select without any device.</summary>
        public void SimulateSelect()
        {
            SelectDown?.Invoke(null);
        }
#endif
    }
}
