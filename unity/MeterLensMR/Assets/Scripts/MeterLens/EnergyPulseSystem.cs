using System;
using TMPro;
using UnityEngine;
using UnityEngine.XR;

namespace MeterLens
{
    /// <summary>Visual subscriber only. Never requests data or writes meter/backend state.</summary>
    public sealed class EnergyPulseSystem : MonoBehaviour
    {
        public MeterPulsePolicy Policy { get; } = new MeterPulsePolicy();
        public bool PulsesEnabled { get; private set; } = true;
        public bool ReducedMotion => _owner != null && _owner.ReducedMotion;
        public bool LocalDemo => _owner != null && _owner.DataConnection.IsDemo;
        public bool SpikePending => _owner != null && _owner.Graph.DemoSpikePending;
        public bool CanDemoSpike => LocalDemo && Policy.WarningEnabled && !SpikePending;
        public bool PulseActive => _pulse != null && _pulse.enabled;
        public string WarningText => !Policy.HighUsage ? "" : _snapshot?.Reading?.IsSimulated == true
            ? (Policy.Suspended ? "SIMULATED · Last known high usage · import" : "SIMULATED · High usage · import")
            : (Policy.Suspended ? "Last known high usage · import" : "High usage · import");

        private MeterLensSceneController _owner;
        private MeterConnectionSnapshot _snapshot;
        private double _snapshotAt;
        private int _session = -1;
        private string _source;
        private LineRenderer _pulse;
        private TMP_Text _markerLabel;
        private float _pulseAt, _duration;
        private bool _paused, _focused = true;
        private readonly Vector3[] _segment = new Vector3[8];

        public void Initialize(MeterLensSceneController owner)
        {
            _owner = owner;
            var go = new GameObject("NewReadingPulse"); go.transform.SetParent(transform, false);
            _pulse = go.AddComponent<LineRenderer>();
            _pulse.useWorldSpace = true; _pulse.positionCount = _segment.Length;
            _pulse.numCapVertices = 3; _pulse.numCornerVertices = 2;
            _pulse.sharedMaterial = owner.Tether.PulseMaterial;
            _pulse.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _pulse.receiveShadows = false; _pulse.enabled = false;
            owner.Panel.gameObject.AddComponent<EnergyEffectsControls>().Build(this, owner.Panel, owner.DataConnection);
            owner.Expanded.Surface.gameObject.AddComponent<EnergyEffectsControls>().Build(this, owner.Expanded.Surface, owner.DataConnection);
            _markerLabel = EnergyEffectsControls.CreateMarkerLabel(owner.Marker.transform, owner.Panel);
            owner.DataConnection.StateChanged += OnState;
            owner.DataConnection.NewReading += OnReading;
            owner.Graph.DemoSample += OnDemoReading;
            OnState(owner.DataConnection.Current);
        }

        public void SetPulses(bool value) { PulsesEnabled = value; if (!value) CancelPulse(); }
        public void SetReducedMotion(bool value)
        { _owner.SetReducedMotion(value); if (value) CancelPulse(); }
        public void SetWarning(bool value)
        { Policy.ConfigureWarning(value, Policy.ThresholdW); CancelPulse(); }
        public void AdjustThreshold(int delta)
        {
            Policy.ConfigureWarning(Policy.WarningEnabled, Math.Max(500, Math.Min(10000, Policy.ThresholdW + delta)));
            CancelPulse();
        }
        public void DemoSpike()
        { if (CanDemoSpike) _owner.Graph.QueueDemoSpike(Policy.ThresholdW * 1.25); }

        private void OnState(MeterConnectionSnapshot snapshot)
        {
            _snapshot = snapshot; _snapshotAt = Time.realtimeSinceStartupAsDouble;
            string source = snapshot?.Reading == null ? null : snapshot.Reading.MeterId + "\n" +
                snapshot.Reading.Source + "\n" + snapshot.Reading.IsSimulated;
            if (_session != _owner.DataConnection.SourceSessionVersion || (source != null && _source != source))
            {
                _session = _owner.DataConnection.SourceSessionVersion;
                _source = source; Policy.ResetSession(_session); CancelPulse();
            }
            if (!Eligible()) Suspend();
        }

        private void OnReading(MeterReading reading)
        {
            if (LocalDemo) return;
            Receive(reading, null);
        }
        private void OnDemoReading(MeterReading reading, double elapsed)
        {
            if (!LocalDemo) return;
            _snapshot = new MeterConnectionSnapshot(MeterConnectionState.Simulated, reading, null,
                "Demo replay · No live source", true);
            _snapshotAt = Time.realtimeSinceStartupAsDouble;
            Receive(reading, elapsed);
        }
        private void Receive(MeterReading reading, double? demoElapsed)
        {
            var cue = Policy.Observe(reading, _session, Eligible(), demoElapsed);
            if (cue == MeterPulseCue.None || !PulsesEnabled || ReducedMotion || PulseActive) return;
            bool high = cue == MeterPulseCue.HighUsage;
            _duration = high ? 0.8f : 0.6f; _pulseAt = Time.unscaledTime;
            _pulse.widthMultiplier = high ? 0.012f : 0.008f;
            Color colour = high ? MeterLensDesignTokens.StatusStale : reading.IsSimulated
                ? MeterLensDesignTokens.StatusSimulated : MeterLensDesignTokens.FocusRing;
            _pulse.startColor = _pulse.endColor = Color.white;
            MeterMarkerRing.SetColor(_pulse, colour);
            _pulse.enabled = true;
        }

        private bool SpatialReady()
        {
            if (_owner == null || _paused || !_focused || !_owner.HasConfirmedPose || _owner.Head == null
                || _owner.Current != MeterLensSceneController.State.Placed
                || _owner.Marker.Current != MeterMarkerRing.State.Confirmed
                || !_owner.Marker.gameObject.activeInHierarchy
                || !_owner.ActivePanel.gameObject.activeInHierarchy
                || (_owner.Tether.Current != SpatialTether.State.Idle && _owner.Tether.Current != SpatialTether.State.Held)) return false;
#if UNITY_EDITOR
            if (!XRSettings.isDeviceActive) return true; // Existing mouse/keyboard placement preview.
#endif
            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            return head.isValid && head.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && tracked;
        }
        private bool Eligible()
        {
            if (!isActiveAndEnabled || !SpatialReady() || _snapshot?.Reading?.PowerW == null) return false;
            var reading = _snapshot.Reading;
            if (double.IsNaN(reading.PowerW.Value) || double.IsInfinity(reading.PowerW.Value)
                || (reading.Quality != "ok" && reading.Quality != "partial")) return false;
            if (LocalDemo) return _snapshot.IsLocalDemo && reading.IsSimulated;
            if (_snapshot.State != MeterConnectionState.Live && _snapshot.State != MeterConnectionState.Simulated) return false;
            double age = (_snapshot.AgeSeconds ?? double.PositiveInfinity)
                + Math.Max(0, Time.realtimeSinceStartupAsDouble - _snapshotAt);
            return !reading.ReportedStale && age <= reading.StaleAfterSeconds;
        }

        private void LateUpdate()
        {
            if (_owner == null) return;
            if (!Eligible()) Suspend();
            if (!PulsesEnabled || ReducedMotion) CancelPulse();
            if (PulseActive)
            {
                float progress = (Time.unscaledTime - _pulseAt) / _duration;
                if (progress >= 1) CancelPulse();
                else
                {
                    // One bounded segment; no particles, backlog, per-reading objects or full-field flash.
                    for (int i = 0; i < _segment.Length; i++)
                        _segment[i] = _owner.Tether.PulsePosition(Mathf.Clamp01(progress * 1.12f - 0.12f + i * 0.12f / (_segment.Length-1)));
                    for (int i = 1; i < _segment.Length; i++)
                    {
                        Vector3 a = _segment[i-1], ab = _segment[i]-a;
                        float t = ab.sqrMagnitude > 0 ? Mathf.Clamp01(Vector3.Dot(_owner.Head.position-a, ab)/ab.sqrMagnitude) : 0;
                        if (Vector3.Distance(_owner.Head.position, a+ab*t) < MeterLensDesignTokens.NearLimit) CancelPulse();
                    }
                    if (PulseActive) _pulse.SetPositions(_segment);
                }
            }
            bool badge = SpatialReady() && Policy.HighUsage;
            _markerLabel.transform.parent.gameObject.SetActive(badge);
            if (badge)
            {
                var root = _markerLabel.transform.parent;
                root.position = _owner.Marker.transform.position + Vector3.up * 0.09f;
                root.rotation = MeterOriginPlacer.FaceAwayFrom(root.position, _owner.Head.position);
                _markerLabel.text = WarningText;
            }
        }

        private void CancelPulse() { if (_pulse != null) _pulse.enabled = false; }
        private void Suspend() { Policy.Suspend(); CancelPulse(); }
        private void OnApplicationPause(bool value) { _paused = value; Suspend(); }
        private void OnApplicationFocus(bool value) { _focused = value; if (!value) Suspend(); }
        private void OnDisable() { Suspend(); if (_markerLabel != null) _markerLabel.transform.parent.gameObject.SetActive(false); }
        private void OnDestroy()
        {
            if (_owner == null) return;
            if (_owner.DataConnection != null)
            { _owner.DataConnection.StateChanged -= OnState; _owner.DataConnection.NewReading -= OnReading; }
            if (_owner.Graph != null) _owner.Graph.DemoSample -= OnDemoReading;
        }
    }
}
