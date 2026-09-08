using System;

namespace MeterLens
{
    public enum MeterPulseCue { None, Normal, HighUsage }

    /// <summary>Pure timestamp/dwell policy. Spatial/transport eligibility is supplied by the runtime.</summary>
    public sealed class MeterPulsePolicy
    {
        public bool WarningEnabled { get; private set; }
        public double ThresholdW { get; private set; } = 2000;
        public bool HighUsage { get; private set; }
        public bool Suspended { get; private set; } = true;
        private int _highCount, _lowCount, _session = -1;
        private string _source;
        private double? _lastTime;
        private DateTimeOffset? _lastTimestamp;
        private bool _baseline = true;

        public void ConfigureWarning(bool enabled, double threshold)
        {
            if (double.IsNaN(threshold) || double.IsInfinity(threshold) || threshold <= 0)
                throw new ArgumentOutOfRangeException(nameof(threshold));
            if (enabled == WarningEnabled && threshold == ThresholdW) return;
            WarningEnabled = enabled; ThresholdW = threshold;
            HighUsage = false; _highCount = _lowCount = 0; _baseline = true;
        }

        public void ResetSession(int session)
        {
            _session = session; _source = null; _lastTime = null; _lastTimestamp = null;
            HighUsage = false; Suspend();
        }

        public void Suspend()
        { Suspended = true; _baseline = true; _highCount = _lowCount = 0; }

        public MeterPulseCue Observe(MeterReading reading, int session, bool eligible, double? demoElapsed = null)
        {
            if (_session != session) ResetSession(session);
            if (reading == null) { Suspend(); return MeterPulseCue.None; }
            bool demo = demoElapsed.HasValue;
            string source = reading.MeterId + "\n" + reading.Source + "\n" + reading.IsSimulated + "\n" + demo;
            if (_source != source)
            {
                _source = source; _lastTime = null; _lastTimestamp = null; HighUsage = false; Suspend();
            }
            if (!eligible) Suspend();
            if (demo)
            {
                double time = demoElapsed.Value;
                if (!reading.IsSimulated || time < 0 || double.IsNaN(time) || double.IsInfinity(time))
                { Suspend(); return MeterPulseCue.None; }
                if (_lastTime.HasValue && time <= _lastTime) return MeterPulseCue.None;
                _lastTime = time;
            }
            else
            {
                if (!reading.Timestamp.HasValue) { Suspend(); return MeterPulseCue.None; }
                if (_lastTimestamp.HasValue && reading.Timestamp <= _lastTimestamp) return MeterPulseCue.None;
                _lastTimestamp = reading.Timestamp;
            }
            if (!eligible || !reading.PowerW.HasValue || double.IsNaN(reading.PowerW.Value)
                || double.IsInfinity(reading.PowerW.Value) || (reading.Quality != "ok" && reading.Quality != "partial"))
            { Suspend(); return MeterPulseCue.None; }
            bool baseline = _baseline;
            _baseline = false; Suspended = false;
            bool entered = false;
            double power = reading.PowerW.Value;
            if (WarningEnabled)
            {
                _highCount = power > ThresholdW ? Math.Min(2, _highCount + 1) : 0;
                _lowCount = power < ThresholdW * 0.9 ? Math.Min(2, _lowCount + 1) : 0;
                if (!HighUsage && _highCount == 2) { HighUsage = true; entered = true; }
                else if (HighUsage && _lowCount == 2) HighUsage = false;
            }
            // First response after startup/source/recovery establishes baseline; never replay backlog.
            if (baseline) return MeterPulseCue.None;
            return entered ? MeterPulseCue.HighUsage : MeterPulseCue.Normal;
        }
    }
}
