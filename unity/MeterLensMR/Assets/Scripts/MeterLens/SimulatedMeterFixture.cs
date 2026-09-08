// Local, clearly labelled SIMULATED fixture data for the first MeterLens implementation slice.
//
// This is not a reading from a meter and is never written anywhere. It exists so the
// Instrument Plate can be laid out and tested before the read-only API adapter exists.
// Field names mirror the v1 API contract (docs/API_V1.md) so the later adapter can
// replace this object without changing the panel binding.

using System.Globalization;
using UnityEngine;

namespace MeterLens
{
    [CreateAssetMenu(fileName = "SimulatedFixture", menuName = "MeterLens/Simulated Meter Fixture")]
    public class SimulatedMeterFixture : ScriptableObject
    {
        [Header("Provenance (always simulated for this asset type)")]
        [Tooltip("Local fixture id. Uses the demo: namespace required by UI_SPEC.md.")]
        public string meterId = "demo:fixture-001";
        public string sampleId = "demo:sample-0024";
        [Tooltip("quality.source equivalent. Fixed to 'simulator' for fixtures.")]
        public string qualitySource = "simulator";
        [Tooltip("Text for the source badge. Must say SIMULATED.")]
        public string sourceBadgeText = "SIMULATED · fixture";
        [Tooltip("Text for the freshness/connection slot. No fabricated age is shown for fixtures.")]
        public string freshnessText = "No live source";
        public string sampleTimeLabel = "14:08:42";

        [Header("Readings (nullable fields carry an explicit availability flag)")]
        public bool hasPower = true;
        public double powerW = 742.0;
        public bool hasImportTotal = true;
        public double energyImportTotalKwh = 1240.520;
        public bool hasExportTotal = true;
        public double energyExportTotalKwh = 12.310;

        [Header("Sparkline (fixture samples in W, oldest first)")]
        public float[] sparklineW =
        {
            563, 571, 558, 580, 575, 592, 586, 603, 598, 619, 612, 631,
            626, 644, 639, 657, 652, 671, 666, 684, 679, 702, 716, 742
        };
        public float sparklineAxisTopW = 800f;
        public string sparklineLabel = "Now · 24 samples";
        public string sparklineRange = "14:07:30 → 14:08:42";

        /// <summary>Fixtures are simulated by definition.</summary>
        public bool IsSimulated => true;

        /// <summary>Local demo has no invented observation timestamp or live freshness.</summary>
        public MeterReading ToReading()
        {
            return new MeterReading(meterId, sampleId, null, null,
                hasPower && Finite(powerW) ? (double?)powerW : null,
                hasImportTotal && Finite(energyImportTotalKwh) && energyImportTotalKwh >= 0 ? (double?)energyImportTotalKwh : null,
                hasExportTotal && Finite(energyExportTotalKwh) && energyExportTotalKwh >= 0 ? (double?)energyExportTotalKwh : null,
                "simulator", true, "ok", "fixture", 0, 30);
        }

        private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        public string PowerText => hasPower ? powerW.ToString("0.0", CultureInfo.InvariantCulture) : "—";
        public string ImportText => hasImportTotal ? energyImportTotalKwh.ToString("0.000", CultureInfo.InvariantCulture) : "—";
        public string ExportText => hasExportTotal ? energyExportTotalKwh.ToString("0.000", CultureInfo.InvariantCulture) : "—";

        /// <summary>Direction text follows the ±5 W descriptive convention from UI_SPEC.md. Missing power makes no claim.</summary>
        public string DirectionText
        {
            get
            {
                if (!hasPower) return "Power not in this reading";
                if (powerW > 5.0) return "Drawing from grid";
                if (powerW < -5.0) return "Exporting";
                return "Near idle";
            }
        }
    }
}
