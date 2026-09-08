// Compact Instrument Plate (approved v001 direction "Instrument plate + cyan conduit").
//
// Single opaque plate, two-column readout, inset sparkline, machined top rail.
// Bound to normalized REST snapshots or an explicitly labelled local Demo fixture.
// The rail carries the Meta Interaction SDK
// grab components; grabbing the rail moves this root while the meter marker stays fixed.

using System;
using System.Globalization;
using Oculus.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MeterLens
{
    public class InstrumentPlatePanel : MonoBehaviour
    {
        public enum RailVisual { Idle, Hover, Grabbed }

        [Header("Geometry (metres)")]
        [SerializeField] private float width = MeterLensDesignTokens.PanelWidth;
        [SerializeField] private float height = MeterLensDesignTokens.PanelHeight;
        [SerializeField] private float thickness = MeterLensDesignTokens.PanelThickness;
        [SerializeField] private float cornerRadius = MeterLensDesignTokens.PanelCornerRadius;

        [Header("3D parts (wired by MeterLensSceneBuilder)")]
        public Renderer plateRenderer;
        public Renderer railRenderer;
        public Material plateOpaqueMaterial;
        public Material plateTransparentMaterial;
        public Material railOpaqueMaterial;
        public Material railTransparentMaterial;
        public Image railBar;
        public TMP_Text railLabel;
        public CanvasGroup railCanvasGroup;

        [Header("Canvas (wired by MeterLensSceneBuilder)")]
        public Canvas canvas;
        public CanvasGroup canvasGroup;
        public Image plateBorder;
        public Image ribbonBackground;
        public TMP_Text ribbonText;
        public TMP_Text titleText;
        public Image sourceBadgeBorder;
        public TMP_Text sourceBadgeText;
        public Image statusDot;
        public TMP_Text statusText;
        public TMP_Text powerLabelText;
        public TMP_Text powerValueText;
        public TMP_Text powerUnitText;
        public TMP_Text directionText;
        public TMP_Text importLabelText;
        public TMP_Text importValueText;
        public TMP_Text exportLabelText;
        public TMP_Text exportValueText;
        public TMP_Text sparkTopLabel;
        public TMP_Text sparkZeroLabel;
        public TMP_Text sparkLabelText;
        public TMP_Text sparkRangeText;
        public UISparkline sparkline;
        public TMP_Text footerHintText;
        public Button expandButton;
        public Button moveButton;
        public Image moveButtonBorder;
        public TMP_Text moveButtonLabel;
        public Button repositionButton;
        public Button menuButton;

        [Header("Interaction (wired by MeterLensSceneBuilder)")]
        public Grabbable railGrabbable;
        public PanelRailTransformer railTransformer;
        public RayInteractable railRayInteractable;
        public RayInteractable canvasRayInteractable;
        [Tooltip("GrabInteractable and HandGrabInteractable on the rail.")]
        public Behaviour[] railGrabInteractables = new Behaviour[0];

        public event Action MoveRequested;
        public event Action RepositionRequested;
        public event Action SourceToggleRequested;
        public event Action ExpandRequested;
        public bool GraphManaged { get; set; }
        public bool IsExpanded { get; private set; }
        public event Action RailGrabBegan;
        public event Action RailGrabEnded;

        public Transform Root => transform;
        public float Width => width;
        public float Height => height;
        public float Thickness => thickness;
        public float CornerRadius => cornerRadius;
        /// <summary>Distance from the root origin to the front face along -Z.</summary>
        public float FrontOffset => thickness * 0.5f;

        public bool IsPreview { get; private set; }
        public bool IsMoveSelected { get; private set; }
        public bool InteractionEnabled { get; private set; } = true;
        public RailVisual CurrentRailVisual { get; private set; } = RailVisual.Idle;
        public SimulatedMeterFixture BoundFixture { get; private set; }

        private int _railHoverCount;
        private Color _dataAccent = MeterLensDesignTokens.StatusSimulated;

        private void Awake()
        {
            if (expandButton != null)
            {
                expandButton.interactable = true;
                expandButton.onClick.AddListener(() => ExpandRequested?.Invoke());
                var text = expandButton.GetComponentInChildren<TMP_Text>(true);
                if (text != null) text.color = MeterLensDesignTokens.TextPrimary;
                expandButton.targetGraphic.color = MeterLensDesignTokens.SurfaceCard;
                var border = expandButton.transform.Find("Border")?.GetComponent<Image>();
                if (border != null) border.color = MeterLensDesignTokens.BorderStructural;
            }
            if (menuButton != null)
            {
                menuButton.interactable = true;
                menuButton.onClick.AddListener(() => SourceToggleRequested?.Invoke());
            }
            if (moveButton != null) moveButton.onClick.AddListener(() => MoveRequested?.Invoke());
            if (repositionButton != null) repositionButton.onClick.AddListener(() => RepositionRequested?.Invoke());

            if (railGrabbable != null) railGrabbable.WhenPointerEventRaised += OnRailPointerEvent;
            if (railTransformer != null)
            {
                railTransformer.TransformBegan += OnRailTransformBegan;
                railTransformer.TransformEnded += OnRailTransformEnded;
            }

            ApplyRailVisual(RailVisual.Idle);
            SetMoveSelected(false);
        }

        private void OnDestroy()
        {
            if (railGrabbable != null) railGrabbable.WhenPointerEventRaised -= OnRailPointerEvent;
            if (railTransformer != null)
            {
                railTransformer.TransformBegan -= OnRailTransformBegan;
                railTransformer.TransformEnded -= OnRailTransformEnded;
            }
        }

        // ---- Data binding ----

        public void Bind(SimulatedMeterFixture fixture)
        {
            BoundFixture = fixture;
            if (fixture == null) return;

            Color purple = MeterLensDesignTokens.StatusSimulated;
            _dataAccent = purple;
            if (sparkline != null) sparkline.gameObject.SetActive(true);
            if (sparkTopLabel != null) sparkTopLabel.gameObject.SetActive(true);
            if (sparkZeroLabel != null) sparkZeroLabel.gameObject.SetActive(true);

            Set(titleText, "MeterLens");
            Set(ribbonText, "SIMULATED");
            if (ribbonBackground != null) ribbonBackground.color = purple;
            Set(sourceBadgeText, "SIMULATED · fixture", purple);
            if (sourceBadgeBorder != null) sourceBadgeBorder.color = purple;

            // No fabricated freshness age for fixtures.
            Set(statusText, "No live source", MeterLensDesignTokens.TextSecondary);
            if (statusDot != null) statusDot.color = MeterLensDesignTokens.TextSecondary;

            Set(powerLabelText, "Current power");
            Set(powerValueText, fixture.PowerText, fixture.hasPower ? MeterLensDesignTokens.DataPower : MeterLensDesignTokens.TextSecondary);
            Set(powerUnitText, "W");
            Set(directionText, fixture.DirectionText, fixture.hasPower ? MeterLensDesignTokens.TextPrimary : MeterLensDesignTokens.TextSecondary);

            Set(importLabelText, "Imported total");
            Set(importValueText, ValueWithUnit(fixture.ImportText, "kWh"), MeterLensDesignTokens.DataImport);
            Set(exportLabelText, "Exported total");
            Set(exportValueText, ValueWithUnit(fixture.ExportText, "kWh"), MeterLensDesignTokens.DataExport);

            if (!GraphManaged)
            {
            Set(sparkTopLabel, fixture.sparklineAxisTopW.ToString("0"));
            Set(sparkZeroLabel, "0 W");
            Set(sparkLabelText, fixture.sparklineLabel);
            Set(sparkRangeText, fixture.sparklineRange);
            if (sparkline != null)
            {
                sparkline.color = MeterLensDesignTokens.DataPower;
                sparkline.SetData(fixture.sparklineW, 0f, fixture.sparklineAxisTopW);
            }
            }

            Set(footerHintText, "Demo replay · No live source");
            SetSourceButton(true);
            if (!IsPreview && plateBorder != null) plateBorder.color = _dataAccent;
        }

        public void Bind(MeterConnectionSnapshot snapshot, SimulatedMeterFixture fixture)
        {
            if (snapshot.IsLocalDemo && fixture != null)
            {
                Bind(fixture);
                // Use the normalized fixture values too, so invalid numbers never reach the readout.
                BindNumbers(snapshot.Reading);
                return;
            }
            BoundFixture = null;
            var reading = snapshot.Reading;
            bool simulated = snapshot.IsLocalDemo || reading?.IsSimulated == true;
            bool lastKnown = snapshot.State == MeterConnectionState.Offline || snapshot.State == MeterConnectionState.Invalid
                || snapshot.State == MeterConnectionState.Empty;
            Color statusColour = snapshot.State == MeterConnectionState.Live ? MeterLensDesignTokens.StatusFresh
                : snapshot.State == MeterConnectionState.Stale ? MeterLensDesignTokens.StatusStale
                : snapshot.State == MeterConnectionState.Simulated ? MeterLensDesignTokens.StatusSimulated
                : snapshot.State == MeterConnectionState.Connecting || snapshot.State == MeterConnectionState.Empty
                    ? MeterLensDesignTokens.TextSecondary : MeterLensDesignTokens.StatusError;
            _dataAccent = simulated ? MeterLensDesignTokens.StatusSimulated : statusColour;
            Set(titleText, "MeterLens");
            Set(ribbonText, simulated ? "SIMULATED" : "METER DATA");
            if (ribbonBackground != null) ribbonBackground.color = _dataAccent;
            string source = reading == null ? "No reading" : reading.IsSimulated ? "SIMULATED · API"
                : reading.Source == "meter" ? "Meter" : reading.Source == "legacy" ? "Legacy source"
                : reading.Source == "manual" ? "Manual source" : reading.Source == "api" ? "API source" : "Unknown source";
            Set(sourceBadgeText, source, _dataAccent);
            if (sourceBadgeBorder != null) sourceBadgeBorder.color = _dataAccent;
            if (statusDot != null) statusDot.color = statusColour;
            string age = snapshot.AgeSeconds.HasValue ? $" · {Math.Floor(snapshot.AgeSeconds.Value):0} s old" : "";
            string label = snapshot.State == MeterConnectionState.Empty ? "No readings yet" : snapshot.State.ToString();
            Set(statusText, label + age + (reading?.Quality == "partial" ? " · Partial" : ""), statusColour);
            BindNumbers(reading);
            if (lastKnown && reading != null) Set(powerLabelText, "Last-known power");
            else Set(powerLabelText, snapshot.State == MeterConnectionState.Stale ? "Last reported power" : "Current power");
            if (!GraphManaged)
            {
            if (sparkline != null) { sparkline.SetData(null, 0, 1); sparkline.gameObject.SetActive(false); }
            if (sparkTopLabel != null) sparkTopLabel.gameObject.SetActive(false);
            if (sparkZeroLabel != null) sparkZeroLabel.gameObject.SetActive(false);
            Set(sparkLabelText, "Live graph not implemented");
            Set(sparkRangeText, reading?.Timestamp?.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture) ?? "No sample time");
            }
            Set(footerHintText, string.IsNullOrEmpty(snapshot.Detail)
                ? "Session graph · No history download" : snapshot.Detail);
            SetSourceButton(snapshot.IsLocalDemo);
            if (!IsPreview && plateBorder != null) plateBorder.color = _dataAccent;
        }

        private void BindNumbers(MeterReading reading)
        {
            Set(powerLabelText, "Current power");
            Set(powerValueText, Format(reading?.PowerW, "0.0"), MeterLensDesignTokens.DataPower);
            Set(powerUnitText, "W");
            Set(importLabelText, "Imported total");
            Set(exportLabelText, "Exported total");
            Set(importValueText, ValueWithUnit(Format(reading?.EnergyImportTotalKwh, "0.000"), "kWh"), MeterLensDesignTokens.DataImport);
            Set(exportValueText, ValueWithUnit(Format(reading?.EnergyExportTotalKwh, "0.000"), "kWh"), MeterLensDesignTokens.DataExport);
            double? power = reading?.PowerW;
            Set(directionText, !power.HasValue ? "Power unavailable" : power > 5 ? "Drawing from grid" : power < -5 ? "Exporting" : "Near idle");
        }

        // Both panel sizes reuse this surface and its already-wired grab/input components.
        public void SetExpandedGeometry()
        {
            IsExpanded = true; width = 0.90f; height = 0.60f;
        }

        private static string Format(double? value, string format) => value.HasValue
            ? value.Value.ToString(format, CultureInfo.InvariantCulture) : "—";

        private void SetSourceButton(bool demo)
        {
            if (menuButton == null) return;
            menuButton.interactable = true;
            var label = menuButton.GetComponentInChildren<TMP_Text>(true);
            Set(label, demo ? "Go\nLive" : "Use\nDemo", MeterLensDesignTokens.TextPrimary);
            if (label != null) label.fontSize = 13;
            // Reuse the existing 48 mm target without overlapping its old hamburger icon.
            for (int i = 0; i < 3; i++)
            {
                var bar = menuButton.transform.Find("Bar" + i);
                if (bar != null) bar.gameObject.SetActive(false);
            }
            if (menuButton.targetGraphic != null) menuButton.targetGraphic.color = MeterLensDesignTokens.SurfaceCard;
        }

        private static string ValueWithUnit(string value, string unit)
        {
            string hex = ColorUtility.ToHtmlStringRGB(MeterLensDesignTokens.TextSecondary);
            return $"{value} <size=70%><color=#{hex}>{unit}</color></size>";
        }

        private static void Set(TMP_Text t, string text)
        {
            if (t != null) t.text = text;
        }

        private static void Set(TMP_Text t, string text, Color c)
        {
            if (t == null) return;
            t.text = text;
            t.color = c;
        }

        // ---- Presentation states ----

        /// <summary>Placement preview: 55 % plate, cyan trim. Confirmed: opaque, current data-state trim.</summary>
        public void SetPreview(bool preview)
        {
            IsPreview = preview;
            float alpha = preview ? MeterLensDesignTokens.PreviewPlateOpacity : 1f;

            if (canvasGroup != null) canvasGroup.alpha = alpha;
            if (railCanvasGroup != null) railCanvasGroup.alpha = alpha;
            if (plateBorder != null)
            {
                plateBorder.color = preview
                    ? MeterLensDesignTokens.WithAlpha(MeterLensDesignTokens.FocusRing, 0.9f)
                    : _dataAccent;
            }

            SwapMaterial(plateRenderer, preview ? plateTransparentMaterial : plateOpaqueMaterial, MeterLensDesignTokens.SurfacePanel, alpha);
            ApplyRailVisual(CurrentRailVisual);
        }

        private void SwapMaterial(Renderer r, Material m, Color baseColor, float alpha)
        {
            if (r == null) return;
            if (m != null) r.sharedMaterial = m;
            MeterMarkerRing.SetColor(r, MeterLensDesignTokens.WithAlpha(baseColor, alpha));
        }

        /// <summary>Enables or disables rail grabbing and canvas ray input together.</summary>
        public void SetInteractionEnabled(bool enabled)
        {
            InteractionEnabled = enabled;
            if (railRayInteractable != null) railRayInteractable.enabled = enabled;
            if (canvasRayInteractable != null) canvasRayInteractable.enabled = enabled;
            foreach (var b in railGrabInteractables)
            {
                if (b != null) b.enabled = enabled;
            }
            if (canvasGroup != null)
            {
                canvasGroup.interactable = enabled;
                canvasGroup.blocksRaycasts = enabled;
            }
        }

        public void SetMoveSelected(bool selected)
        {
            IsMoveSelected = selected;
            Color c = selected ? MeterLensDesignTokens.FocusRing : MeterLensDesignTokens.BorderStructural;
            if (moveButtonBorder != null) moveButtonBorder.color = c;
            if (moveButtonLabel != null) moveButtonLabel.color = selected ? MeterLensDesignTokens.FocusRing : MeterLensDesignTokens.TextPrimary;
        }

        private void OnRailPointerEvent(PointerEvent evt)
        {
            switch (evt.Type)
            {
                case PointerEventType.Hover:
                    _railHoverCount++;
                    if (CurrentRailVisual == RailVisual.Idle) ApplyRailVisual(RailVisual.Hover);
                    break;
                case PointerEventType.Unhover:
                    _railHoverCount = Mathf.Max(0, _railHoverCount - 1);
                    if (CurrentRailVisual == RailVisual.Hover && _railHoverCount == 0) ApplyRailVisual(RailVisual.Idle);
                    break;
                case PointerEventType.Cancel:
                    _railHoverCount = 0;
                    if (CurrentRailVisual != RailVisual.Grabbed) ApplyRailVisual(RailVisual.Idle);
                    break;
            }
        }

        private void OnRailTransformBegan()
        {
            ApplyRailVisual(RailVisual.Grabbed);
            RailGrabBegan?.Invoke();
        }

        private void OnRailTransformEnded()
        {
            ApplyRailVisual(_railHoverCount > 0 ? RailVisual.Hover : RailVisual.Idle);
            RailGrabEnded?.Invoke();
        }

        public void ApplyRailVisual(RailVisual visual)
        {
            CurrentRailVisual = visual;
            float alpha = IsPreview ? MeterLensDesignTokens.PreviewPlateOpacity : 1f;
            Color fill;
            Color accent;
            string label = "Move";
            switch (visual)
            {
                case RailVisual.Hover:
                    fill = Color.Lerp(MeterLensDesignTokens.SurfaceCard, MeterLensDesignTokens.FocusRing, 0.25f);
                    accent = MeterLensDesignTokens.TextPrimary;
                    break;
                case RailVisual.Grabbed:
                    fill = MeterLensDesignTokens.FocusRing;
                    accent = MeterLensDesignTokens.SurfaceBase;
                    label = "Grabbed";
                    break;
                default:
                    fill = IsPreview ? MeterLensDesignTokens.SurfacePanel : MeterLensDesignTokens.SurfaceCard;
                    accent = IsPreview ? MeterLensDesignTokens.TextDisabled : MeterLensDesignTokens.TextSecondary;
                    break;
            }
            SwapMaterial(railRenderer, IsPreview ? railTransparentMaterial : railOpaqueMaterial, fill, alpha);
            if (railBar != null) railBar.color = accent;
            if (railLabel != null)
            {
                railLabel.text = label;
                railLabel.color = accent;
            }
        }
    }
}
