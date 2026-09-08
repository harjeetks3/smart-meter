using System;
using System.Globalization;
using UnityEngine;
using TMPro;

namespace MeterLens
{
    /// <summary>One buffer drives both views. Only the existing data manager performs network requests.</summary>
    public sealed class MeterGraphPresenter : MonoBehaviour
    {
        public MeterGraphBuffer Buffer { get; private set; } = new MeterGraphBuffer();
        private DataConnectionManager _connection;
        private SimulatedMeterFixture _fixture;
        private InstrumentPlatePanel _compact;
        private ExpandedGraphPanel _expanded;
        private int _session = -1, _demoIndex, _renderVersion = -1;
        private double _nextDemo, _demoElapsed;
        private MeterGraphPoint _selection;
        private string _selectionMessage = "Select the plot, or use Previous / Next";
        private TMP_Text[] _zeroLabels;
        public event Action<MeterReading, double> DemoSample;
        public bool DemoSpikePending => _demoSpikeRemaining > 0;
        private int _demoSpikeRemaining;
        private double _demoSpikeW;

        public bool QueueDemoSpike(double watts)
        {
            if (_connection == null || !_connection.IsDemo || _fixture == null || DemoSpikePending
                || _fixture.sparklineW == null || _fixture.sparklineW.Length == 0
                || double.IsNaN(watts) || double.IsInfinity(watts) || watts <= 0) return false;
            _demoSpikeW = watts; _demoSpikeRemaining = 3;
            return true;
        }

        public void Initialize(DataConnectionManager connection, SimulatedMeterFixture fixture,
            InstrumentPlatePanel compact, ExpandedGraphPanel expanded, float gapSeconds = 30)
        {
            Buffer = new MeterGraphBuffer(float.IsNaN(gapSeconds) || float.IsInfinity(gapSeconds) ? 30 : Math.Max(1,gapSeconds));
            _connection = connection; _fixture = fixture; _compact = compact; _expanded = expanded;
            _zeroLabels = new TMP_Text[2];
            var surfaces = new[] { compact, expanded.Surface };
            for (int i = 0; i < surfaces.Length; i++)
            {
                _zeroLabels[i] = Instantiate(surfaces[i].sparkZeroLabel, surfaces[i].sparkZeroLabel.transform.parent);
                _zeroLabels[i].name = "SignedZeroBaselineLabel";
                _zeroLabels[i].text = "0 W";
                _zeroLabels[i].gameObject.SetActive(false);
            }
            compact.GraphManaged = true;
            connection.NewReading += OnReading;
            connection.StateChanged += OnState;
            expanded.Surface.sparkline.Selected += SelectFraction;
            expanded.Previous.onClick.AddListener(() => Step(-1));
            expanded.Next.onClick.AddListener(() => Step(1));
            if (connection.Current != null) OnState(connection.Current);
        }

        private void OnDestroy()
        {
            if (_connection != null) { _connection.NewReading -= OnReading; _connection.StateChanged -= OnState; }
            if (_expanded != null && _expanded.Surface != null) _expanded.Surface.sparkline.Selected -= SelectFraction;
        }

        private void OnState(MeterConnectionSnapshot state)
        {
            if (_session != _connection.SourceSessionVersion)
            {
                _session = _connection.SourceSessionVersion;
                Buffer.Clear(state.IsLocalDemo); _selection = null;
                _selectionMessage = "Select the plot, or use Previous / Next";
                _demoIndex = 0; _demoElapsed = 0; _nextDemo = Time.realtimeSinceStartupAsDouble;
                _demoSpikeRemaining = 0;
            }
            if (!state.IsLocalDemo && (state.State == MeterConnectionState.Offline || state.State == MeterConnectionState.Invalid
                || state.State == MeterConnectionState.Empty || state.State == MeterConnectionState.Stale)) Buffer.MarkBreak();
            // Revalidated source changes may not raise NewReading if that timestamp was seen before.
            // The buffer also deduplicates, so state refreshes never create extra points.
            if (!state.IsLocalDemo && (state.State == MeterConnectionState.Live || state.State == MeterConnectionState.Stale
                || state.State == MeterConnectionState.Simulated)) Buffer.Add(state.Reading);
            BindState(state);
            Render();
        }

        private void OnReading(MeterReading reading)
        {
            if (Buffer.Add(reading)) Render();
        }

        private void Update()
        {
            if (_connection == null || !_connection.IsDemo || _fixture == null
                || Time.realtimeSinceStartupAsDouble < _nextDemo) return;
            _nextDemo = Time.realtimeSinceStartupAsDouble + 2;
            var values = _fixture.sparklineW;
            if (values == null || values.Length == 0) return;
            double? power = _fixture.hasPower ? (double?)values[_demoIndex % values.Length] : null;
            if (_demoSpikeRemaining > 0) { power = _demoSpikeW; _demoSpikeRemaining--; }
            _demoIndex++;
            if (power.HasValue && (double.IsInfinity(power.Value) || double.IsNaN(power.Value))) power = null;
            var basis = _fixture.ToReading();
            var reading = new MeterReading(basis.MeterId, "demo:replay:" + _demoIndex, null, null, power,
                basis.EnergyImportTotalKwh, basis.EnergyExportTotalKwh, "simulator", true,
                power.HasValue ? "ok" : "partial", "fixture", 0, 30);
            double elapsed = _demoElapsed;
            Buffer.Add(reading, elapsed); _demoElapsed += 2;
            BindState(new MeterConnectionSnapshot(MeterConnectionState.Simulated, reading, null, "Demo replay", true));
            Render();
            DemoSample?.Invoke(reading, elapsed);
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused) { Buffer.MarkBreak(); _nextDemo = Time.realtimeSinceStartupAsDouble + 2; }
        }

        private void BindState(MeterConnectionSnapshot state)
        {
            _compact.Bind(state, _fixture);
            _expanded.Surface.Bind(state, _fixture);
        }

        private void SelectFraction(float x)
        { int i = Buffer.Nearest(x); if (i >= 0) { _selection = Buffer.Points[i]; _renderVersion = -1; Render(); } }
        private void Step(int direction)
        {
            int count = Buffer.Points.Count;
            if (count == 0) return;
            int index = IndexOfSelection();
            index = index < 0 ? (direction < 0 ? count - 1 : 0) : Mathf.Clamp(index + direction, 0, count - 1);
            _selection = Buffer.Points[index]; _renderVersion = -1; Render();
        }
        private int IndexOfSelection()
        { for (int i = 0; i < Buffer.Points.Count; i++) if (ReferenceEquals(Buffer.Points[i], _selection)) return i; return -1; }

        private string TimeLabel(MeterGraphPoint point) => Buffer.IsDemo
            ? $"+{point.TimeSeconds:0}s" : point.Reading.Timestamp.Value.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);

        private void Render()
        {
            if (_renderVersion == Buffer.Version) return;
            _renderVersion = Buffer.Version;
            int selected = IndexOfSelection();
            if (_selection != null && selected < 0) { _selection = null; _selectionMessage = "Selected sample left the session window"; }
            bool simulated = Buffer.IsDemo || (Buffer.Points.Count > 0 && Buffer.Points[0].Reading.IsSimulated);
            var panels = new[] { _compact, _expanded.Surface };
            for (int p = 0; p < panels.Length; p++)
            {
                var panel = panels[p];
                panel.sparkline.color = simulated ? MeterLensDesignTokens.StatusSimulated : MeterLensDesignTokens.FocusRing;
                panel.sparkline.gameObject.SetActive(true);
                panel.sparkline.SetGraph(Buffer.Points, Buffer.MinimumW, Buffer.MaximumW, panel.IsExpanded ? selected : -1);
                panel.sparkTopLabel.gameObject.SetActive(true); panel.sparkZeroLabel.gameObject.SetActive(true);
                panel.sparkTopLabel.text = Buffer.MaximumW.ToString("0.#", CultureInfo.InvariantCulture) + " W";
                panel.sparkZeroLabel.text = Buffer.MinimumW.ToString("0.#", CultureInfo.InvariantCulture) + " W";
                double fraction = -(Buffer.MinimumW * 0.5) / (Buffer.MaximumW * 0.5 - Buffer.MinimumW * 0.5);
                // A labelled zero when negative values are present; min/max remain at the edges.
                _zeroLabels[p].gameObject.SetActive(Buffer.MinimumW < 0 && fraction > 0.12 && fraction < 0.88);
                var plot = panel.sparkline.rectTransform;
                var labelPos = _zeroLabels[p].rectTransform.anchoredPosition;
                _zeroLabels[p].rectTransform.anchoredPosition = new Vector2(labelPos.x,
                    plot.anchoredPosition.y - 3 - (float)(1-fraction)*(plot.sizeDelta.y-6) + _zeroLabels[p].rectTransform.sizeDelta.y/2);
                int count = Buffer.Points.Count, valid = 0;
                foreach (var point in Buffer.Points) if (point.PowerW.HasValue) valid++;
                if (count == 0 || valid == 0) { panel.sparkTopLabel.text = ""; panel.sparkZeroLabel.text = ""; _zeroLabels[p].gameObject.SetActive(false); }
                panel.sparkLabelText.text = (simulated ? "SIMULATED · " : "Now · ") + (count == 0 ? "Waiting for readings" : valid == 0 ? "Power unavailable" : count == 1 ? "One reading" : $"{count} samples");
                panel.sparkRangeText.text = count == 0 ? "This session only" : (Buffer.IsDemo ? "Elapsed " : "")
                    + TimeLabel(Buffer.Points[0]) + " → " + TimeLabel(Buffer.Points[count - 1]);
            }
            _expanded.Previous.interactable = Buffer.Points.Count > 0 && (selected < 0 || selected > 0);
            _expanded.Next.interactable = Buffer.Points.Count > 0 && (selected < 0 || selected < Buffer.Points.Count - 1);
            _expanded.Inspection.text = _selection == null ? _selectionMessage
                : (Buffer.IsDemo || _selection.Reading.IsSimulated ? "SIMULATED · " : _selection.Reading.Source + " · ")
                    + (Buffer.IsDemo ? TimeLabel(_selection) : _selection.Reading.Timestamp.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture))
                    + " · " + (_selection.PowerW?.ToString("0.0", CultureInfo.InvariantCulture) ?? "Unavailable") + " W";
        }
    }
}
