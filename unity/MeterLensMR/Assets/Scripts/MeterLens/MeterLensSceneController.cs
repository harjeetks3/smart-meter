// Orchestrates the first MeterLens slice: manual meter-origin placement, the fixed marker,
// the compact Instrument Plate, the spatial tether, the placement toolbar and panel movement.
//
// Flow: Placing -> Placed <-> Moving, Placed -> Repositioning -> Placed.
// Read-only REST/Demo graphing is separate from placement. Compact/expanded share one active surface.
// No persistent anchor or history fetching. Data effects use the existing read-only stream.

using Oculus.Interaction;
using UnityEngine;

namespace MeterLens
{
    public class MeterLensSceneController : MonoBehaviour
    {
        public enum State { Placing, Placed, Repositioning, Moving }

        [Header("Systems")]
        [SerializeField] private MeterLensSelectInput input;
        [SerializeField] private MeterOriginPlacer placer;
        [SerializeField] private PanelMoveModeController moveMode;
        [SerializeField] private DataConnectionManager dataConnection;

        [Header("Content")]
        [SerializeField] private SimulatedMeterFixture fixture;
        [SerializeField] private MeterMarkerRing markerPrefab;
        [SerializeField] private InstrumentPlatePanel panelPrefab;
        [SerializeField] private SpatialTether tetherPrefab;
        [SerializeField] private PlacementToolbar toolbarPrefab;
        [SerializeField] private ExpandedGraphPanel expandedGraphPrefab;

        [Header("Options")]
        [SerializeField] private bool reducedMotion;
        [SerializeField, Min(1)] private float graphGapSeconds = 30;

        public State Current { get; private set; } = State.Placing;
        public MeterMarkerRing Marker { get; private set; }
        public InstrumentPlatePanel Panel { get; private set; }
        public SpatialTether Tether { get; private set; }
        public PlacementToolbar Toolbar { get; private set; }
        public Transform Head { get; private set; }
        public bool HasConfirmedPose => _hasConfirmedPose;
        public Pose ConfirmedMarkerPose => _confirmedMarker;
        public Pose ConfirmedPanelPose => _confirmedPanel;
        public MeterLensSelectInput Input => input;
        public MeterOriginPlacer Placer => placer;
        public DataConnectionManager DataConnection => dataConnection;
        public ExpandedGraphPanel Expanded { get; private set; }
        public MeterGraphPresenter Graph { get; private set; }
        public EnergyPulseSystem EnergyEffects { get; private set; }
        public bool ReducedMotion => reducedMotion;
        public void SetReducedMotion(bool value)
        {
            reducedMotion = value;
            if (Marker != null) Marker.ReducedMotion = value;
            if (value && Expanded != null && Expanded.IsTransitioning) Expanded.Reveal(true);
        }
        public bool IsExpanded => Expanded != null && Expanded.gameObject.activeSelf;
        // Shared surface abstraction: both layouts reuse the same tested InstrumentPlatePanel input contract.
        public InstrumentPlatePanel ActivePanel => IsExpanded ? Expanded.Surface : Panel;

        private bool _hasConfirmedPose;
        private Pose _confirmedMarker;
        private Pose _confirmedPanel;
        private Pose _panelOffsetInMarkerSpace;
        private Pose _preGrabPanelPose;
        private bool _railHeld;

        private void Start()
        {
            Head = FindHead();

            Marker = Instantiate(markerPrefab, transform);
            Marker.name = "MeterMarker";
            Marker.ReducedMotion = reducedMotion;

            Panel = Instantiate(panelPrefab, transform);
            Panel.name = "InstrumentPlatePanel";
            if (dataConnection == null) dataConnection = GetComponent<DataConnectionManager>();
            if (dataConnection == null) dataConnection = gameObject.AddComponent<DataConnectionManager>();
            Panel.SourceToggleRequested += dataConnection.ToggleSource;
            Panel.ExpandRequested += ExpandGraph;
            Panel.MoveRequested += OnMoveRequested;
            Panel.RepositionRequested += OnRepositionRequested;
            Panel.RailGrabBegan += NotifyRailGrabBegan;
            Panel.RailGrabEnded += NotifyRailGrabEnded;

            Expanded = expandedGraphPrefab != null ? Instantiate(expandedGraphPrefab, transform)
                : new GameObject("ExpandedGraph").AddComponent<ExpandedGraphPanel>();
            Expanded.transform.SetParent(transform, false);
            Expanded.Build(panelPrefab);
            Expanded.Surface.ExpandRequested += ReturnToCompact;
            Expanded.Surface.MoveRequested += OnMoveRequested;
            Expanded.Surface.SourceToggleRequested += dataConnection.ToggleSource;
            Expanded.Surface.RailGrabBegan += NotifyRailGrabBegan;
            Expanded.Surface.RailGrabEnded += NotifyRailGrabEnded;
            Expanded.gameObject.SetActive(false);
            Graph = gameObject.AddComponent<MeterGraphPresenter>();
            Graph.Initialize(dataConnection, fixture, Panel, Expanded, graphGapSeconds);
            dataConnection.Initialize(fixture);

            Tether = Instantiate(tetherPrefab, transform);
            Tether.name = "SpatialTether";
            Tether.Configure(Marker.transform, Panel);

            Toolbar = Instantiate(toolbarPrefab, transform);
            Toolbar.name = "PlacementToolbar";
            Toolbar.LeftPressed += () => OnToolbarSide(-1);
            Toolbar.RightPressed += () => OnToolbarSide(1);
            Toolbar.RaisePressed += () => { if (placer.IsPlacing) placer.NudgeRaise(); };
            Toolbar.LowerPressed += () => { if (placer.IsPlacing) placer.NudgeLower(); };
            Toolbar.NearerPressed += () => { if (placer.IsPlacing) placer.NudgeNearer(); };
            Toolbar.FurtherPressed += () => { if (placer.IsPlacing) placer.NudgeFurther(); };
            Toolbar.ConfirmPressed += Confirm;
            Toolbar.CancelPressed += Cancel;
            Toolbar.SetFootnote("5 cm steps · marker 0.05 m · distance from room hit, or Nearer/Further when no room mesh");

            placer.PreviewUpdated += OnPreviewUpdated;
            input.SelectDown += OnSelectDown;

            EnterPlacing(reposition: false);
            EnergyEffects = gameObject.AddComponent<EnergyPulseSystem>();
            EnergyEffects.Initialize(this);
        }

        private void OnDestroy()
        {
            if (dataConnection != null)
            {
                if (Panel != null) Panel.SourceToggleRequested -= dataConnection.ToggleSource;
                if (Expanded != null) Expanded.Surface.SourceToggleRequested -= dataConnection.ToggleSource;
            }
            if (placer != null) placer.PreviewUpdated -= OnPreviewUpdated;
            if (input != null) input.SelectDown -= OnSelectDown;
        }

        public void ExpandGraph()
        {
            if (Current != State.Placed || _railHeld || IsExpanded || Head == null) return;
            StoreConfirmedPoses();
            Vector3 delta = Panel.Root.position - Head.position;
            if (delta.sqrMagnitude < 0.001f) delta = Head.forward;
            Vector3 position = Head.position + delta.normalized * Mathf.Max(1.0f, delta.magnitude);
            Expanded.Surface.Root.SetPositionAndRotation(position, MeterOriginPlacer.FaceAwayFrom(position, Head.position));
            Panel.SetInteractionEnabled(false); Panel.gameObject.SetActive(false);
            Expanded.Reveal(reducedMotion);
            Tether.Configure(Marker.transform, Expanded.Surface);
            Tether.SetState(SpatialTether.State.Idle);
        }

        public void ReturnToCompact()
        {
            if (!IsExpanded || Current != State.Placed || _railHeld || Expanded.IsTransitioning) return;
            Expanded.Surface.SetInteractionEnabled(false);
            Expanded.gameObject.SetActive(false);
            Panel.Root.SetPositionAndRotation(_confirmedPanel.position, _confirmedPanel.rotation);
            Panel.gameObject.SetActive(true); Panel.SetInteractionEnabled(true);
            Tether.Configure(Marker.transform, Panel); Tether.SetState(SpatialTether.State.Idle);
        }

        private static Transform FindHead()
        {
            var rig = FindAnyObjectByType<OVRCameraRig>();
            if (rig != null && rig.centerEyeAnchor != null) return rig.centerEyeAnchor;
            return Camera.main != null ? Camera.main.transform : null;
        }

        // ---- Placement ----

        private void EnterPlacing(bool reposition)
        {
            Current = reposition ? State.Repositioning : State.Placing;
            if (_railHeld) _railHeld = false;

            placer.Begin(reposition && _hasConfirmedPose ? _confirmedMarker : (Pose?)null);

            Marker.SetState(MeterMarkerRing.State.Preview);
            Panel.SetPreview(true);
            Panel.SetInteractionEnabled(false);
            Panel.SetMoveSelected(false);
            Tether.SetState(SpatialTether.State.Preview);

            Toolbar.SetInstruction(reposition ? PlacementToolbar.RepositionInstruction : PlacementToolbar.DefaultInstruction);
            Toolbar.Show(ToolbarPose());

            if (!reposition && !_hasConfirmedPose)
            {
                // Nothing to show until the ray produces a preview: keep marker/panel where the toolbar is
                // so the user sees the plate immediately, then the first ray update moves them.
                Marker.gameObject.SetActive(placer.HasPreview);
                Panel.gameObject.SetActive(placer.HasPreview);
            }
            else
            {
                Marker.gameObject.SetActive(true);
                Panel.gameObject.SetActive(true);
            }
        }

        private Pose ToolbarPose()
        {
            if (Head == null) return new Pose(Vector3.forward, Quaternion.identity);
            Vector3 forward = Vector3.ProjectOnPlane(Head.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-6f) forward = Vector3.forward;
            forward.Normalize();
            float drop = Mathf.Tan(MeterLensDesignTokens.ToolbarPitchBelowEyeDegrees * Mathf.Deg2Rad) * MeterLensDesignTokens.DefaultViewDistance;
            Vector3 pos = Head.position + forward * MeterLensDesignTokens.DefaultViewDistance + Vector3.down * drop;
            return new Pose(pos, MeterOriginPlacer.FaceAwayFrom(pos, Head.position));
        }

        private void OnPreviewUpdated()
        {
            if (Current != State.Placing && Current != State.Repositioning) return;

            Pose marker = placer.MarkerPose;
            Marker.gameObject.SetActive(true);
            Panel.gameObject.SetActive(true);
            Marker.transform.SetPositionAndRotation(marker.position, marker.rotation);

            Pose panel = Current == State.Repositioning && _hasConfirmedPose
                ? ApplyOffset(marker, _panelOffsetInMarkerSpace)
                : placer.ComputeDefaultPanelPose(marker, Head);
            Panel.Root.SetPositionAndRotation(panel.position, panel.rotation);
            Tether.MarkDirty();
        }

        private void OnToolbarSide(int side)
        {
            if (!placer.IsPlacing) return;
            if (Current == State.Repositioning && _hasConfirmedPose)
            {
                // Mirror the stored offset across the marker's vertical plane.
                Vector3 p = _panelOffsetInMarkerSpace.position;
                if (Mathf.Sign(p.x) != Mathf.Sign(side)) p.x = -p.x;
                _panelOffsetInMarkerSpace = new Pose(p, _panelOffsetInMarkerSpace.rotation);
                OnPreviewUpdated();
            }
            else
            {
                placer.SetPanelSide(side);
            }
        }

        public void Confirm()
        {
            if (Current != State.Placing && Current != State.Repositioning) return;
            if (!placer.HasPreview) return;

            placer.End();
            Marker.transform.SetPositionAndRotation(placer.MarkerPose.position, placer.MarkerPose.rotation);
            Marker.SetState(MeterMarkerRing.State.Confirmed, animateSettle: true);
            Panel.SetPreview(false);
            Panel.SetInteractionEnabled(true);
            Tether.SetState(SpatialTether.State.Idle);
            Toolbar.Hide();
            StoreConfirmedPoses();
            Current = State.Placed;
        }

        public void Cancel()
        {
            if (Current != State.Placing && Current != State.Repositioning) return;

            if (_hasConfirmedPose)
            {
                placer.End();
                Marker.transform.SetPositionAndRotation(_confirmedMarker.position, _confirmedMarker.rotation);
                Panel.Root.SetPositionAndRotation(_confirmedPanel.position, _confirmedPanel.rotation);
                Marker.SetState(MeterMarkerRing.State.Confirmed);
                Panel.SetPreview(false);
                Panel.SetInteractionEnabled(true);
                Tether.SetState(SpatialTether.State.Idle);
                Toolbar.Hide();
                Current = State.Placed;
            }
            else
            {
                Toolbar.SetInstruction(PlacementToolbar.NothingToRestore);
            }
        }

        private void StoreConfirmedPoses()
        {
            _confirmedMarker = new Pose(Marker.transform.position, Marker.transform.rotation);
            _confirmedPanel = new Pose(Panel.Root.position, Panel.Root.rotation);
            _panelOffsetInMarkerSpace = new Pose(
                Quaternion.Inverse(_confirmedMarker.rotation) * (_confirmedPanel.position - _confirmedMarker.position),
                Quaternion.Inverse(_confirmedMarker.rotation) * _confirmedPanel.rotation);
            _hasConfirmedPose = true;
        }

        private static Pose ApplyOffset(Pose marker, Pose offset)
        {
            return new Pose(marker.position + marker.rotation * offset.position, marker.rotation * offset.rotation);
        }

        // ---- Select gesture ----

        private void OnSelectDown(RayInteractor ray)
        {
            // Selecting on the toolbar or plate is handled by the UI itself.
            if (ray != null ? input.IsRayOverInteractable(ray) : input.IsAnyRayOverInteractable()) return;

            switch (Current)
            {
                case State.Placing:
                case State.Repositioning:
                    Confirm();
                    break;
                case State.Moving:
                    EndMove();
                    break;
            }
        }

        // ---- Move (button fallback) ----

        private void OnMoveRequested()
        {
            RequestMove();
        }

        public void RequestMove()
        {
            if (Current != State.Placed || _railHeld || (IsExpanded && Expanded.IsTransitioning)) return;
            _preGrabPanelPose = new Pose(ActivePanel.Root.position, ActivePanel.Root.rotation);
            ActivePanel.SetInteractionEnabled(false);
            ActivePanel.SetMoveSelected(true);
            Tether.SetState(SpatialTether.State.Held);
            moveMode.Begin(ActivePanel.Root, Head);
            Current = State.Moving;
        }

        public void EndMove()
        {
            if (Current != State.Moving) return;
            moveMode.End();
            FinalizePanelPose();
            ActivePanel.SetInteractionEnabled(true);
            ActivePanel.SetMoveSelected(false);
            Tether.SetState(SpatialTether.State.Idle);
            Current = State.Placed;
        }

        // ---- Rail grab ----

        public void NotifyRailGrabBegan()
        {
            if (Current != State.Placed) return;
            _railHeld = true;
            _preGrabPanelPose = new Pose(ActivePanel.Root.position, ActivePanel.Root.rotation);
            Tether.SetState(SpatialTether.State.Held);
        }

        public void NotifyRailGrabEnded()
        {
            if (!_railHeld) return;
            _railHeld = false;
            FinalizePanelPose();
            Tether.SetState(SpatialTether.State.Idle);
        }

        /// <summary>
        /// Near-limit rule: poses closer than 0.50 m to the head snap back to the pre-move pose.
        /// Otherwise the plate re-faces the user once (yaw only) and the new offset is stored.
        /// </summary>
        private void FinalizePanelPose()
        {
            Transform root = ActivePanel.Root;
            if (Head != null && PanelDistanceToHead(ActivePanel) < MeterLensDesignTokens.NearLimit)
            {
                root.SetPositionAndRotation(_preGrabPanelPose.position, _preGrabPanelPose.rotation);
            }
            else if (Head != null)
            {
                root.rotation = MeterOriginPlacer.FaceAwayFrom(root.position, Head.position);
            }
            if (!IsExpanded) StoreConfirmedPoses();
            Tether.MarkDirty();
        }

        private float PanelDistanceToHead(InstrumentPlatePanel surface)
        {
            if (!IsExpanded) return Vector3.Distance(surface.Root.position, Head.position);
            Vector3 local = surface.Root.InverseTransformPoint(Head.position);
            Vector3 closest = new Vector3(Mathf.Clamp(local.x, -surface.Width/2, surface.Width/2),
                Mathf.Clamp(local.y, -surface.Height/2, surface.Height/2), -surface.FrontOffset);
            return Vector3.Distance(Head.position, surface.Root.TransformPoint(closest));
        }

        // ---- Reposition ----

        private void OnRepositionRequested()
        {
            RequestReposition();
        }

        public void RequestReposition()
        {
            if (Current != State.Placed || _railHeld || IsExpanded) return;
            EnterPlacing(reposition: true);
        }

        /// <summary>Editor/test hook: pretend the rail was grabbed and released at the current pose.</summary>
        public void SimulateRailGrabAndRelease()
        {
            NotifyRailGrabBegan();
            NotifyRailGrabEnded();
        }
    }
}
