using System;

namespace MeterLens
{
    /// <summary>Normalized v1 values. Null is unavailable, never a fabricated zero.</summary>
    public sealed class MeterReading
    {
        public string MeterId { get; }
        public string SampleId { get; }
        public DateTimeOffset? Timestamp { get; }
        public DateTimeOffset? ReceivedAt { get; }
        public double? PowerW { get; }
        public double? EnergyImportTotalKwh { get; }
        public double? EnergyExportTotalKwh { get; }
        public string Source { get; }
        public bool IsSimulated { get; }
        public string Quality { get; }
        public string Dataset { get; }
        public double AgeSeconds { get; }
        public double StaleAfterSeconds { get; }
        public bool ReportedStale { get; }

        public MeterReading(string meterId, string sampleId, DateTimeOffset? timestamp,
            DateTimeOffset? receivedAt, double? powerW, double? importKwh, double? exportKwh,
            string source, bool simulated, string quality, string dataset,
            double ageSeconds, double staleAfterSeconds, bool reportedStale = false)
        {
            MeterId = meterId; SampleId = sampleId; Timestamp = timestamp; ReceivedAt = receivedAt;
            PowerW = powerW; EnergyImportTotalKwh = importKwh; EnergyExportTotalKwh = exportKwh;
            Source = source; IsSimulated = simulated || source == "simulator";
            Quality = quality; Dataset = dataset; AgeSeconds = ageSeconds;
            StaleAfterSeconds = staleAfterSeconds; ReportedStale = reportedStale;
        }
    }
}
