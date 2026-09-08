using System;
using System.Collections.Generic;

namespace MeterLens
{
    public sealed class MeterGraphPoint
    {
        public double TimeSeconds { get; }
        public MeterReading Reading { get; }
        public bool BreakBefore { get; }
        public double? PowerW => Reading.PowerW;
        public MeterGraphPoint(double time, MeterReading reading, bool breakBefore)
        { TimeSeconds = time; Reading = reading; BreakBefore = breakBefore; }
    }

    /// <summary>Session-only samples. No networking, inferred cadence, interpolation or history reads.</summary>
    public sealed class MeterGraphBuffer
    {
        public const int Capacity = 120;
        private readonly List<MeterGraphPoint> _points = new List<MeterGraphPoint>(Capacity);
        public IReadOnlyList<MeterGraphPoint> Points { get; }
        public int Version { get; private set; }
        public bool IsDemo { get; private set; }
        public double MinimumW { get; private set; }
        public double MaximumW { get; private set; } = 1;
        public double GapSeconds { get; }
        private string _source;
        private bool _breakNext;

        public MeterGraphBuffer(double gapSeconds = 30)
        {
            if (double.IsNaN(gapSeconds) || double.IsInfinity(gapSeconds) || gapSeconds <= 0)
                throw new ArgumentOutOfRangeException(nameof(gapSeconds));
            GapSeconds = gapSeconds;
            Points = _points.AsReadOnly();
        }

        public void Clear(bool demo)
        {
            _points.Clear(); _source = null; _breakNext = false; IsDemo = demo;
            MinimumW = 0; MaximumW = 1; Version++;
        }

        public void MarkBreak() => _breakNext = true;

        public bool Add(MeterReading reading, double? demoElapsedSeconds = null)
        {
            if (reading == null || (!IsDemo && !reading.Timestamp.HasValue)) return false;
            if (IsDemo && (!reading.IsSimulated || !demoElapsedSeconds.HasValue)) return false;
            double time = IsDemo ? demoElapsedSeconds.Value : reading.Timestamp.Value.UtcTicks / (double)TimeSpan.TicksPerSecond;
            if (double.IsNaN(time) || double.IsInfinity(time) || time < 0) return false;
            double? power = reading.PowerW;
            if (power.HasValue && (double.IsNaN(power.Value) || double.IsInfinity(power.Value))) return false;
            string source = reading.MeterId + "\n" + reading.Source + "\n" + reading.IsSimulated;
            if (_source != null && _source != source) Clear(IsDemo);
            _source = source;
            MeterGraphPoint previous = _points.Count == 0 ? null : _points[_points.Count - 1];
            if (previous != null && time <= previous.TimeSeconds) return false;
            bool gap = _breakNext || previous == null || !previous.PowerW.HasValue || !power.HasValue
                || time - previous.TimeSeconds > GapSeconds;
            if (_points.Count == Capacity) _points.RemoveAt(0);
            _points.Add(new MeterGraphPoint(time, reading, gap));
            _breakNext = false;
            if (power.HasValue)
            {
                double padding = Math.Max(1, Math.Abs(power.Value) * 0.1);
                if (power.Value > MaximumW) MaximumW = SafeAdd(power.Value, padding);
                if (power.Value < MinimumW) MinimumW = SafeAdd(power.Value, -padding);
            }
            Version++;
            return true;
        }

        private static double SafeAdd(double a, double b)
        { double sum = a + b; return double.IsInfinity(sum) ? a : sum; }

        public int Nearest(double fraction)
        {
            if (_points.Count == 0) return -1;
            double target = _points[0].TimeSeconds + Math.Max(0, Math.Min(1, fraction))
                * (_points[_points.Count - 1].TimeSeconds - _points[0].TimeSeconds);
            int best = 0;
            for (int i = 1; i < _points.Count; i++)
                if (Math.Abs(_points[i].TimeSeconds - target) < Math.Abs(_points[best].TimeSeconds - target)) best = i;
            return best;
        }
    }
}
