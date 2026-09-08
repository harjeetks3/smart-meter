// Design tokens for the MeterLens Instrument Plate, transcribed from
// docs/meterlens/DESIGN_TOKENS.md and the approved v001 export
// (docs/meterlens/exports/v001/meterlens-2a.dc.html, drawn at 1 mm = 1.5 px).
//
// World geometry is in metres. Canvas geometry is authored in millimetres
// (Canvas localScale = 0.001), so design px / 1.5 = canvas units.

using UnityEngine;

namespace MeterLens
{
    public static class MeterLensDesignTokens
    {
        // ---- Colours (sRGB hex from DESIGN_TOKENS.md) ----
        public static readonly Color SurfaceBase = Hex("#0B1220");
        public static readonly Color SurfacePanel = Hex("#131D30");
        public static readonly Color SurfaceCard = Hex("#19253A");
        public static readonly Color TextPrimary = Hex("#E8EEF8");
        public static readonly Color TextSecondary = Hex("#9BACBF");
        public static readonly Color DataPower = Hex("#F59E0B");
        public static readonly Color DataImport = Hex("#38BDF8");
        public static readonly Color DataExport = Hex("#4ADE80");
        public static readonly Color StatusFresh = Hex("#4ADE80");
        public static readonly Color StatusStale = Hex("#FBBF24");
        public static readonly Color StatusError = Hex("#F87171");
        public static readonly Color StatusSimulated = Hex("#C4B5FD");
        public static readonly Color FocusRing = Hex("#7DD3FC");
        public static readonly Color BorderStructural = Hex("#64748B");
        public static readonly Color BorderDisabled = Hex("#3B475C");
        public static readonly Color TextDisabled = Hex("#64748B");

        // ---- Panel geometry (metres) ----
        public const float PanelWidth = 0.60f;
        public const float PanelHeight = 0.42f;
        public const float PanelThickness = 0.008f;
        public const float PanelCornerRadius = 0.012f;
        public const float ButtonCornerRadius = 0.006f;

        // ---- Rail (metres): 180 x 48 px in the export, 16 mm capture depth ----
        public const float RailWidth = 0.120f;
        public const float RailHeight = 0.032f;
        public const float RailDepth = 0.016f;
        public const float RailCaptureDepth = 0.020f;

        // ---- Marker (metres): 0.05 m ring, 3 px stroke, 18 px ticks, r4 dot, r54 halo ----
        public const float MarkerOuterRadius = 0.025f;
        public const float MarkerStroke = 0.002f;
        public const float MarkerTickLength = 0.012f;
        public const float MarkerTickInnerRadius = 0.020f;
        public const float MarkerDotRadius = 0.0027f;
        public const float MarkerHaloRadius = 0.036f;
        public const float MarkerSettleRadius = 0.031f;
        public const float MarkerSettleSeconds = 0.18f;

        // ---- Tether (metres) ----
        public const float TetherWidthIdle = 0.002f;
        public const float TetherWidthHeld = 0.0027f;
        public const float TetherGlowWidth = 0.011f;
        public const float TetherNodeRadiusIdle = 0.0053f;
        public const float TetherNodeRadiusHeld = 0.0073f;
        public const float TetherDashPeriodPreview = 0.0173f; // 14 + 12 px
        public const float TetherDashPeriodLost = 0.0333f;    // 28 + 22 px
        public const float TetherOpacityPreview = 0.5f;
        public const float TetherOpacityIdle = 0.7f;
        public const float TetherOpacityHeld = 1.0f;
        public const float TetherOpacityLost = 0.4f;
        public const float TetherEdgeHysteresis = 0.02f;

        // ---- Placement ----
        public const float PanelLateralOffset = 0.45f;
        public const float PanelVerticalOffset = 0.15f;
        public const float DefaultViewDistance = 1.0f;
        public const float NearLimit = 0.50f;
        public const float NudgeStep = 0.05f;
        public const float ToolbarPitchBelowEyeDegrees = 10f;

        // ---- Preview presentation ----
        public const float PreviewPlateOpacity = 0.55f;

        public static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
        }

        public static Color WithAlpha(Color c, float a)
        {
            c.a = a;
            return c;
        }
    }
}
