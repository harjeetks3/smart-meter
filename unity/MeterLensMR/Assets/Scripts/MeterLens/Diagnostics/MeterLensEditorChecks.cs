// Editor-only, script-driven interaction checks for the MeterLens slice.
// Runs inside Play Mode without a headset (uses the Editor camera-ray fallback) and writes
// Logs/meterlens_editor_checks.txt. These checks exercise state logic and tether routing;
// they do not prove headset comfort, hand tracking or passthrough behaviour.

#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace MeterLens.Diagnostics
{
    public class MeterLensEditorChecks : MonoBehaviour
    {
        public const string ReportPath = "Logs/meterlens_editor_checks.txt";
        public static bool ExitPlayModeWhenDone = true;

        private readonly List<string> _lines = new List<string>();
        private int _pass, _fail;

        private void Start()
        {
            StartCoroutine(Run());
        }

        private void Check(bool ok, string name, string detail = "")
        {
            if (ok) _pass++; else _fail++;
            string line = $"{(ok ? "PASS" : "FAIL")}  {name}{(string.IsNullOrEmpty(detail) ? "" : "  [" + detail + "]")}";
            _lines.Add(line);
            if (ok) Debug.Log("[MeterLens Checks] " + line);
            else Debug.LogError("[MeterLens Checks] " + line);
        }

        private IEnumerator Run()
        {
            _lines.Add($"MeterLens editor interaction checks - {System.DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            _lines.Add($"Unity {Application.unityVersion} | scene {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name} | XR device active: {UnityEngine.XR.XRSettings.isDeviceActive}");
            _lines.Add(string.Empty);

            yield return null;
            yield return null;

            var controller = FindAnyObjectByType<MeterLensSceneController>();
            Check(controller != null, "Scene controller present");
            if (controller == null) { Finish(); yield break; }
            // Existing geometry/interaction assertions must never depend on the API or network.
            controller.DataConnection.UseDemo();

            var input = controller.Input;
            var placer = controller.Placer;
            Check(input != null && placer != null, "Input and placer wired");
            Check(input != null && input.UsingEditorFallback, "Editor fallback input active (no XR device)", input != null ? $"fallback={input.UsingEditorFallback}" : "");

            // Let the placer consume the camera ray for a few frames.
            for (int i = 0; i < 4; i++) yield return null;

            Check(controller.Current == MeterLensSceneController.State.Placing, "Starts in Placing", controller.Current.ToString());
            Check(controller.Toolbar != null && controller.Toolbar.gameObject.activeSelf, "Toolbar visible while placing");
            Check(controller.Marker != null && controller.Marker.Current == MeterMarkerRing.State.Preview, "Marker in Preview state");
            Check(controller.Tether != null && controller.Tether.Current == SpatialTether.State.Preview, "Tether in Preview state");
            Check(controller.Panel != null && controller.Panel.IsPreview, "Panel in preview presentation");
            Check(controller.Panel != null && !controller.Panel.InteractionEnabled, "Panel interaction disabled while placing");

            Transform head = controller.Head;
            Check(head != null, "Head transform resolved", head != null ? head.name : "null");
            if (head == null || placer == null) { Finish(); yield break; }

            Check(placer.HasPreview, "Placer produced a preview from the fallback ray");
            float d = Vector3.Distance(controller.Marker.transform.position, head.position);
            Check(Mathf.Abs(d - MeterLensDesignTokens.DefaultViewDistance) < 0.02f, "Fallback marker distance is 1.0 m", $"d={d:0.000}");

            // Nudges.
            Vector3 before = controller.Marker.transform.position;
            placer.NudgeFurther();
            yield return null;
            float moved = Vector3.Distance(controller.Marker.transform.position, before);
            Check(Mathf.Abs(moved - MeterLensDesignTokens.NudgeStep) < 0.005f, "Further nudges marker by 5 cm", $"moved={moved:0.000}");
            placer.NudgeNearer();
            yield return null;
            float restoredDist = Vector3.Distance(controller.Marker.transform.position, before);
            Check(restoredDist < 0.005f, "Nearer restores marker position", $"delta={restoredDist:0.000}");

            before = controller.Marker.transform.position;
            placer.NudgeRaise();
            yield return null;
            float dy = controller.Marker.transform.position.y - before.y;
            Check(Mathf.Abs(dy - MeterLensDesignTokens.NudgeStep) < 0.005f, "Raise moves marker up 5 cm", $"dy={dy:0.000}");
            placer.NudgeLower();
            yield return null;

            // Panel side flip.
            Vector3 markerPos = controller.Marker.transform.position;
            Vector3 view = Vector3.ProjectOnPlane(markerPos - head.position, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, view);
            float sideBefore = Vector3.Dot(controller.Panel.Root.position - markerPos, right);
            Check(sideBefore < -0.3f, "Default panel side is left of marker", $"lateral={sideBefore:0.00}");
            placer.SetPanelSide(1);
            yield return null;
            float sideAfter = Vector3.Dot(controller.Panel.Root.position - markerPos, right);
            Check(sideAfter > 0.3f, "Right flips panel to the right", $"lateral={sideAfter:0.00}");
            placer.SetPanelSide(-1);
            yield return null;

            // Confirm.
            Vector3 confirmedMarkerPos = controller.Marker.transform.position;
            controller.Confirm();
            yield return null;
            Check(controller.Current == MeterLensSceneController.State.Placed, "Confirm enters Placed", controller.Current.ToString());
            Check(controller.Marker.Current == MeterMarkerRing.State.Confirmed, "Marker Confirmed after Confirm");
            Check(controller.Tether.Current == SpatialTether.State.Idle, "Tether Idle after Confirm");
            Check(!controller.Toolbar.gameObject.activeSelf, "Toolbar hidden after Confirm");
            Check(!controller.Panel.IsPreview && controller.Panel.InteractionEnabled, "Panel opaque and interactive after Confirm");

            // Fixture binding and SIMULATED visibility.
            var panel = controller.Panel;
            Check(panel.ribbonText != null && panel.ribbonText.text == "SIMULATED" && panel.ribbonText.gameObject.activeInHierarchy, "SIMULATED ribbon visible");
            Check(panel.sourceBadgeText != null && panel.sourceBadgeText.text.Contains("SIMULATED"), "Source badge says SIMULATED", panel.sourceBadgeText != null ? panel.sourceBadgeText.text : "");
            Check(panel.statusText != null && panel.statusText.text == "No live source", "Status shows 'No live source' (no fabricated age)", panel.statusText != null ? panel.statusText.text : "");
            var graphPoints = controller.Graph.Buffer.Points;
            Check(graphPoints.Count > 0 && panel.powerValueText.text == graphPoints[graphPoints.Count-1].PowerW.Value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), "Power agrees with Demo replay graph");
            Check(panel.importValueText != null && panel.importValueText.text.StartsWith("1240.520"), "Import total bound", panel.importValueText != null ? panel.importValueText.text : "");
            Check(panel.exportValueText != null && panel.exportValueText.text.StartsWith("12.310"), "Export total bound", panel.exportValueText != null ? panel.exportValueText.text : "");
            Check(panel.directionText != null && panel.directionText.text == "Drawing from grid", "Direction text follows +5 W rule");
            Check(panel.expandButton != null && panel.expandButton.interactable, "Expand graph enabled");
            Check(panel.footerHintText != null && panel.footerHintText.text.Contains("No live source"), "Demo provenance shown");
            Check(panel.sparkline != null && panel.sparkline.PointCount > 0, "Demo replay provides graph points");

            // Tether geometry after confirm.
            var tether = controller.Tether;
            tether.Reroute();
            float startToMarker = Vector3.Distance(tether.StartWorldPosition, controller.Marker.transform.position);
            Check(Mathf.Abs(startToMarker - MeterLensDesignTokens.MarkerOuterRadius) < 0.002f, "Tether starts at ring edge", $"r={startToMarker:0.0000}");
            float hw = panel.Width * 0.5f, hh = panel.Height * 0.5f;
            Vector3 nl = tether.NodeLocalPosition;
            bool onEdge = Mathf.Abs(Mathf.Abs(nl.x) - hw) < 0.001f || Mathf.Abs(Mathf.Abs(nl.y) - hh) < 0.001f;
            Check(onEdge, "Tether node lies on a plate edge", $"local=({nl.x:0.000},{nl.y:0.000})");
            Check(tether.NodeOnVerticalEdge && nl.x > 0f, "Node on right edge when panel is left of marker", $"x={nl.x:0.000}");
            Vector3 nodeWorld = tether.NodeWorldPosition;
            Vector3 nodeInPanel = panel.Root.InverseTransformPoint(nodeWorld);
            Check(Mathf.Abs(nodeInPanel.z + panel.FrontOffset) < 0.001f, "Node sits on the plate front face", $"z={nodeInPanel.z:0.0000}");

            // Move the panel across the marker programmatically: tether must re-route and marker must not move.
            Vector3 markerBefore = controller.Marker.transform.position;
            panel.Root.position += panel.Root.right * 0.9f;
            yield return null; // LateUpdate change detection
            nl = tether.NodeLocalPosition;
            Check(tether.NodeOnVerticalEdge && nl.x < 0f, "Node switches to left edge after crossing marker", $"x={nl.x:0.000}");
            Check((controller.Marker.transform.position - markerBefore).sqrMagnitude < 1e-10f, "Marker unchanged by panel move");
            float endGap = Vector3.Distance(tether.NodeWorldPosition, panel.Root.TransformPoint(nl));
            Check(endGap < 0.0005f, "Tether end coincides with routed node", $"gap={endGap:0.0000}");
            // Place the panel above the marker (within horizontal extent): node should go to bottom edge.
            panel.Root.position = controller.Marker.transform.position + Vector3.up * 0.5f;
            yield return null;
            nl = tether.NodeLocalPosition;
            Check(!tether.NodeOnVerticalEdge && nl.y < 0f, "Node moves to bottom edge when marker is below the plate", $"local=({nl.x:0.000},{nl.y:0.000})");
            // Restore to the confirmed pose.
            panel.Root.SetPositionAndRotation(controller.ConfirmedPanelPose.position, controller.ConfirmedPanelPose.rotation);
            yield return null;

            // Rail grab simulation: release stores the pose and re-faces the user.
            controller.SimulateRailGrabAndRelease();
            yield return null;
            Check(controller.Current == MeterLensSceneController.State.Placed, "Rail release keeps Placed state");
            Vector3 fwd = panel.Root.forward;
            Vector3 toPanel = Vector3.ProjectOnPlane(panel.Root.position - head.position, Vector3.up).normalized;
            Check(Vector3.Dot(fwd, toPanel) > 0.99f, "Panel re-faces user on release (yaw)", $"dot={Vector3.Dot(fwd, toPanel):0.000}");

            // Near-limit: pose closer than 0.50 m snaps back.
            Pose keep = controller.ConfirmedPanelPose;
            controller.NotifyRailGrabBegan();
            panel.Root.position = head.position + head.forward * 0.3f;
            controller.NotifyRailGrabEnded();
            yield return null;
            Check(Vector3.Distance(panel.Root.position, keep.position) < 0.001f, "Near-limit pose snaps back to pre-grab pose", $"d={Vector3.Distance(panel.Root.position, keep.position):0.000}");

            // Move mode via button fallback.
            controller.RequestMove();
            yield return null;
            Check(controller.Current == MeterLensSceneController.State.Moving, "Move button enters Moving", controller.Current.ToString());
            Check(!panel.InteractionEnabled, "Panel interaction disabled while Moving");
            Check(panel.IsMoveSelected, "Move button shows Selected while Moving");
            Check(tether.Current == SpatialTether.State.Held, "Tether Held while Moving");
            input.SimulateSelect();
            yield return null;
            Check(controller.Current == MeterLensSceneController.State.Placed, "Select ends Moving", controller.Current.ToString());
            Check(panel.InteractionEnabled && !panel.IsMoveSelected, "Panel interactive again after Moving");
            Check(tether.Current == SpatialTether.State.Idle, "Tether Idle after Moving");

            // Reposition keeps panel offset, Cancel restores.
            Pose markerConfirmed = controller.ConfirmedMarkerPose;
            Pose panelConfirmed = controller.ConfirmedPanelPose;
            controller.RequestReposition();
            yield return null;
            Check(controller.Current == MeterLensSceneController.State.Repositioning, "Reposition enters Repositioning", controller.Current.ToString());
            Check(controller.Toolbar.gameObject.activeSelf && panel.IsPreview, "Toolbar and preview shown during Reposition");
            Vector3 offsetBefore = Quaternion.Inverse(controller.Marker.transform.rotation) * (panel.Root.position - controller.Marker.transform.position);
            placer.NudgeFurther();
            yield return null;
            Vector3 offsetAfter = Quaternion.Inverse(controller.Marker.transform.rotation) * (panel.Root.position - controller.Marker.transform.position);
            Check((offsetAfter - offsetBefore).magnitude < 0.002f, "Panel keeps marker-relative offset while repositioning", $"delta={(offsetAfter - offsetBefore).magnitude:0.0000}");
            controller.Cancel();
            yield return null;
            Check(controller.Current == MeterLensSceneController.State.Placed, "Cancel returns to Placed", controller.Current.ToString());
            Check(Vector3.Distance(controller.Marker.transform.position, markerConfirmed.position) < 0.001f, "Cancel restores marker pose");
            Check(Vector3.Distance(panel.Root.position, panelConfirmed.position) < 0.001f, "Cancel restores panel pose");
            Check(panel.ribbonText.gameObject.activeInHierarchy && panel.ribbonText.text == "SIMULATED", "SIMULATED still visible after full flow");

            // Expanded view must not alter the compact pose or meter anchor.
            var compactPose = new Pose(panel.Root.position, panel.Root.rotation);
            Vector3 fixedMarker = controller.Marker.transform.position;
            int sourceSession = controller.DataConnection.SourceSessionVersion;
            controller.ExpandGraph();
            yield return new WaitForSecondsRealtime(0.2f);
            Check(controller.IsExpanded && !panel.gameObject.activeSelf, "Expansion hides compact panel");
            var expanded = controller.Expanded.Surface;
            Check(expanded.Width == 0.9f && expanded.Height == 0.6f, "Expanded physical dimensions");
            Check(expanded.sparkline.PointCount == panel.sparkline.PointCount, "Both views share samples");
            Check(expanded.canvas.GetComponent<BoxCollider>().size == new Vector3(900,600,2), "Expanded ray bounds match Canvas");
            controller.Tether.Reroute();
            var edge = controller.Tether.NodeLocalPosition;
            Check(Mathf.Abs(Mathf.Abs(edge.x)-0.45f)<0.001f || Mathf.Abs(Mathf.Abs(edge.y)-0.30f)<0.001f, "Tether routes to expanded bounds");
            controller.NotifyRailGrabBegan();
            expanded.Root.position += expanded.Root.right * 0.15f;
            controller.NotifyRailGrabEnded();
            Check(Vector3.Distance(fixedMarker,controller.Marker.transform.position)<0.001f, "Expanded grab leaves meter fixed");
            controller.Expanded.Previous.onClick.Invoke();
            Check(controller.Expanded.Inspection.text.Contains("SIMULATED"), "Sample inspection labels simulation");
            controller.RequestMove();
            Check(controller.Current == MeterLensSceneController.State.Moving, "Expanded Move fallback starts");
            controller.EndMove();
            controller.ReturnToCompact();
            Check(!controller.IsExpanded && panel.gameObject.activeSelf && panel.InteractionEnabled, "Return restores compact interaction");
            Check(Vector3.Distance(panel.Root.position,compactPose.position)<0.001f && Quaternion.Angle(panel.Root.rotation,compactPose.rotation)<0.01f, "Return restores exact compact pose");
            Check(controller.DataConnection.SourceSessionVersion == sourceSession, "Expansion never restarts data session");

            var effects = controller.EnergyEffects;
            Check(effects != null, "Energy pulse subscriber created");
            Check(panel.GetComponent<EnergyEffectsControls>() != null && expanded.GetComponent<EnergyEffectsControls>() != null,
                "Both panels have native Effects controls");
            Check(Vector3.Distance(controller.Tether.PulsePosition(0), controller.Tether.StartWorldPosition) < 0.001f
                && Vector3.Distance(controller.Tether.PulsePosition(1), controller.Tether.NodeWorldPosition) < 0.001f,
                "Pulse path shares exact tether endpoints");
            bool previousMotion = effects.ReducedMotion;
            effects.SetReducedMotion(true);
            Check(controller.ReducedMotion && controller.Marker.ReducedMotion && !effects.PulseActive,
                "Reduced motion propagates and immediately cancels travel");
            effects.SetReducedMotion(previousMotion);
            effects.SetPulses(false);
            Check(!effects.PulseActive, "Pulses Off immediately cancels travel");
            effects.SetPulses(true);
            effects.SetWarning(true);
            Check(effects.CanDemoSpike, "Explicit local Demo enables spike control when warning enabled");
            effects.DemoSpike();
            Check(effects.SpikePending && !effects.CanDemoSpike, "Demo spike queues once without stacking");
            effects.SetWarning(false);
            Check(!effects.Policy.HighUsage, "Disabling warning clears its badge policy");
            Check(controller.DataConnection.SourceSessionVersion == sourceSession, "Effects controls never restart connection");

            Finish();
        }

        private void Finish()
        {
            _lines.Add(string.Empty);
            _lines.Add($"{_pass} passed, {_fail} failed");
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, string.Join("\n", _lines) + "\n", Encoding.UTF8);
            Debug.Log($"[MeterLens Checks] {_pass} passed, {_fail} failed. Report: {ReportPath}");
            if (ExitPlayModeWhenDone)
            {
                UnityEditor.EditorApplication.ExitPlaymode();
            }
        }
    }
}
#endif
