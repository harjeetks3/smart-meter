using System;
using System.Collections.Generic;

namespace MeterLens
{
    public enum MeterConnectionState { Connecting, Live, Stale, Offline, Invalid, Empty, Simulated }

    public sealed class MeterConnectionSnapshot
    {
        public MeterConnectionState State { get; }
        public MeterReading Reading { get; }
        public double? AgeSeconds { get; }
        public string Detail { get; }
        public bool IsLocalDemo { get; }
        public MeterConnectionSnapshot(MeterConnectionState state, MeterReading reading, double? age,
            string detail, bool localDemo = false)
        { State = state; Reading = reading; AgeSeconds = age; Detail = detail; IsLocalDemo = localDemo; }
    }

    /// <summary>Pure state machine, clock supplied by caller; independent of scene/input/network.</summary>
    public sealed class MeterReadingSession
    {
        private readonly Dictionary<string, DateTimeOffset> _timestamps = new Dictionary<string, DateTimeOffset>();
        private MeterReading _reading;
        private double _receivedAt;
        private double _ageAtReceipt;
        private MeterConnectionState _transport = MeterConnectionState.Connecting;
        private string _detail = "Connecting…";

        public bool Accept(MeterReading reading, double now)
        {
            if (reading == null || !reading.Timestamp.HasValue) throw new ArgumentException("A dated reading is required");
            string key = reading.MeterId + "\n" + reading.Source + "\n" + reading.IsSimulated;
            DateTimeOffset timestamp = reading.Timestamp.Value;
            bool seen = _timestamps.TryGetValue(key, out var previous);
            _transport = MeterConnectionState.Live;
            _detail = "";
            if (seen && timestamp < previous)
            {
                _detail = "Older response ignored";
                return false;
            }
            bool newer = !seen || timestamp > previous;
            double carriedAge = _reading != null && _reading.MeterId == reading.MeterId
                && _reading.Source == reading.Source && _reading.Timestamp == reading.Timestamp
                ? Age(now) : 0;
            _reading = reading;
            _ageAtReceipt = Math.Max(reading.AgeSeconds, carriedAge);
            _receivedAt = now;
            // Bounded identities: this is a single configured meter client, not a history store.
            if (!seen && _timestamps.Count >= 32) _timestamps.Clear();
            _timestamps[key] = timestamp;
            return newer;
        }

        public void Fail(MeterConnectionState state, string detail)
        { _transport = state; _detail = detail; }

        private double Age(double now) => _ageAtReceipt + Math.Max(0, now - _receivedAt);

        public MeterConnectionSnapshot Snapshot(double now)
        {
            double? age = _reading == null ? (double?)null : Age(now);
            var state = _transport;
            if (state == MeterConnectionState.Live && _reading != null)
            {
                if (_reading.ReportedStale || age > _reading.StaleAfterSeconds) state = MeterConnectionState.Stale;
                else if (_reading.IsSimulated) state = MeterConnectionState.Simulated;
            }
            return new MeterConnectionSnapshot(state, _reading, age, _detail);
        }
    }
}
