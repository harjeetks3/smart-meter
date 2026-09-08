// Meter-origin marker: 0.05 m outline ring with four ticks, a centre dot and a 12 % halo.
// Geometry follows the v001 export (r37 ring / 3 px stroke / 18 px ticks / r4 dot / r54 halo at 1.5 px per mm).
// Preview is dashed, Confirmed is solid with the halo, Lost is faded structural grey.
// The marker never moves with the panel; the scene controller only sets its pose during placement.

using System.Collections;
using UnityEngine;

namespace MeterLens
{
    public class MeterMarkerRing : MonoBehaviour
    {
        public enum State { Preview, Confirmed, Lost }

        [Tooltip("URP Unlit, transparent, culling off. Colours are applied per renderer via property blocks.")]
        [SerializeField] private Material unlitMaterial;
        [SerializeField] private bool reducedMotion;

        public State Current { get; private set; } = State.Preview;
        public bool ReducedMotion
        {
            get => reducedMotion;
            set
            {
                reducedMotion = value;
                if (value && _settleRoutine != null) SetState(Current);
            }
        }

        private MeshRenderer _ringSolid, _ringDashed, _dot, _halo, _settle;
        private MeshRenderer[] _ticks;
        private Transform _visualRoot;
        private Coroutine _settleRoutine;
        private bool _built;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            Build();
            Apply();
        }

        public void SetMaterial(Material material)
        {
            unlitMaterial = material;
            if (_built)
            {
                foreach (var r in GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = material;
            }
        }

        private void Build()
        {
            if (_built) return;
            _built = true;

            _visualRoot = new GameObject("Visual").transform;
            _visualRoot.SetParent(transform, false);

            float outer = MeterLensDesignTokens.MarkerOuterRadius;
            float stroke = MeterLensDesignTokens.MarkerStroke;

            _halo = Make("Halo", MeterLensMeshes.Disc(MeterLensDesignTokens.MarkerHaloRadius));
            _settle = Make("Settle", MeterLensMeshes.Ring(MeterLensDesignTokens.MarkerSettleRadius - stroke * 0.5f, MeterLensDesignTokens.MarkerSettleRadius + stroke * 0.5f));
            _ringSolid = Make("RingSolid", MeterLensMeshes.Ring(outer - stroke, outer));
            _ringDashed = Make("RingDashed", MeterLensMeshes.Ring(outer - stroke, outer, 64, 12, 0.57f));
            _dot = Make("Dot", MeterLensMeshes.Disc(MeterLensDesignTokens.MarkerDotRadius, 24));

            _ticks = new MeshRenderer[4];
            float tickLen = MeterLensDesignTokens.MarkerTickLength;
            float tickMid = MeterLensDesignTokens.MarkerTickInnerRadius + tickLen * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                float angle = i * 90f;
                var tick = Make("Tick" + i, MeterLensMeshes.Quad(stroke, tickLen));
                tick.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
                tick.transform.localPosition = tick.transform.localRotation * new Vector3(0f, tickMid, 0f);
                _ticks[i] = tick;
            }

            // Slight z separation keeps halo behind the ring without z-fighting.
            _halo.transform.localPosition = new Vector3(0, 0, 0.0006f);
            _settle.transform.localPosition = new Vector3(0, 0, 0.0003f);
            _settle.enabled = false;
        }

        private MeshRenderer Make(string name, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_visualRoot, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = unlitMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return mr;
        }

        public void SetState(State state, bool animateSettle = false)
        {
            Current = state;
            Apply();

            if (_settleRoutine != null)
            {
                StopCoroutine(_settleRoutine);
                _settleRoutine = null;
                _visualRoot.localScale = Vector3.one;
                _settle.enabled = false;
            }
            if (state == State.Confirmed && animateSettle && !reducedMotion && isActiveAndEnabled)
            {
                _settleRoutine = StartCoroutine(Settle());
            }
        }

        private void Apply()
        {
            if (!_built) return;
            Color cyan = MeterLensDesignTokens.FocusRing;
            Color grey = MeterLensDesignTokens.BorderStructural;

            switch (Current)
            {
                case State.Preview:
                    Show(_ringDashed, MeterLensDesignTokens.WithAlpha(cyan, 0.8f));
                    Hide(_ringSolid);
                    Hide(_halo);
                    TintTicksAndDot(MeterLensDesignTokens.WithAlpha(cyan, 0.8f));
                    break;
                case State.Confirmed:
                    Show(_ringSolid, cyan);
                    Hide(_ringDashed);
                    Show(_halo, MeterLensDesignTokens.WithAlpha(cyan, 0.12f));
                    TintTicksAndDot(cyan);
                    break;
                case State.Lost:
                    Show(_ringDashed, MeterLensDesignTokens.WithAlpha(grey, 0.5f));
                    Hide(_ringSolid);
                    Hide(_halo);
                    TintTicksAndDot(MeterLensDesignTokens.WithAlpha(grey, 0.5f));
                    break;
            }
        }

        private void TintTicksAndDot(Color c)
        {
            foreach (var t in _ticks) Show(t, c);
            Show(_dot, c);
        }

        private IEnumerator Settle()
        {
            float duration = MeterLensDesignTokens.MarkerSettleSeconds;
            float t = 0f;
            _settle.enabled = true;
            while (t < duration)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / duration);
                _visualRoot.localScale = Vector3.one * Mathf.Lerp(1.1f, 1f, k);
                SetColor(_settle, MeterLensDesignTokens.WithAlpha(MeterLensDesignTokens.FocusRing, Mathf.Lerp(0.4f, 0f, k)));
                yield return null;
            }
            _visualRoot.localScale = Vector3.one;
            _settle.enabled = false;
            _settleRoutine = null;
        }

        private static void Show(MeshRenderer r, Color c)
        {
            r.enabled = true;
            SetColor(r, c);
        }

        private static void Hide(MeshRenderer r)
        {
            r.enabled = false;
        }

        // Created on first use: Unity forbids constructing a MaterialPropertyBlock during
        // type initialisation, which AddComponent can trigger in the Editor.
        private static MaterialPropertyBlock _block;

        public static void SetColor(Renderer r, Color c)
        {
            _block ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, c);
            _block.SetColor(ColorId, c);
            r.SetPropertyBlock(_block);
        }
    }
}
