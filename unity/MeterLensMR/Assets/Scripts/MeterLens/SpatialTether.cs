// Cyan spatial tether ("conduit") joining the fixed meter marker to the movable Instrument Plate.
//
// Routing rule from the v001 export: the connection node sits on the plate edge nearest the
// marker, at the marker's height clamped inside the edge minus the corner radius. The curve is
// one cubic with horizontal tangents at both ends so it never enters the plate. If the marker
// falls within the plate's horizontal extent the node moves to the top or bottom edge.
//
// The tether re-routes whenever either endpoint transform changes (transform-change detection,
// not an unconditional per-frame rebuild), so it can never appear detached after a release.
// Tether colour never encodes API state.

using UnityEngine;

namespace MeterLens
{
    public class SpatialTether : MonoBehaviour
    {
        public enum State { Hidden, Preview, Idle, Held, Lost }

        [Header("Materials (URP Unlit, transparent, culling off)")]
        [SerializeField] private Material solidLineMaterial;
        [Tooltip("Same shader with a 1-tile dash texture; tiling is set per state.")]
        [SerializeField] private Material dashedLineMaterial;
        [SerializeField] private Material nodeMaterial;

        [Header("Curve")]
        [SerializeField, Range(8, 64)] private int samples = 24;
        [SerializeField] private float handleFraction = 0.4f;
        [SerializeField] private float minHandle = 0.03f;

        public State Current { get; private set; } = State.Hidden;
        public Vector3 NodeWorldPosition { get; private set; }
        public Vector3 StartWorldPosition { get; private set; }
        /// <summary>Panel-local node position of the last route (for tests/diagnostics).</summary>
        public Vector3 NodeLocalPosition { get; private set; }
        public bool NodeOnVerticalEdge { get; private set; } = true;

        private Transform _marker;
        private InstrumentPlatePanel _panel;
        private LineRenderer _line;
        private LineRenderer _glow;
        private MeshRenderer _nodeRing;
        private MeshRenderer _nodeFill;
        private Transform _node;
        private Vector3[] _points;
        private bool _dirty = true;

        // Change detection caches.
        private Vector3 _lastMarkerPos, _lastPanelPos;
        private Quaternion _lastMarkerRot, _lastPanelRot;
        private float _lastW, _lastH;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            Build();
            ApplyState();
        }

        public void SetMaterials(Material solid, Material dashed, Material node)
        {
            solidLineMaterial = solid;
            dashedLineMaterial = dashed;
            nodeMaterial = node;
            if (_line != null) ApplyState();
        }

        public void Configure(Transform marker, InstrumentPlatePanel panel)
        {
            _marker = marker;
            _panel = panel;
            _dirty = true;
        }

        public void MarkDirty()
        {
            _dirty = true;
        }

        public Material PulseMaterial => solidLineMaterial;

        /// <summary>Arc-length sample of the current tether; no separate route or per-frame allocation.</summary>
        public Vector3 PulsePosition(float fraction)
        {
            if (_marker == null || _panel == null) return transform.position;
            if (_dirty || EndpointsChanged()) { Reroute(); _dirty = false; }
            if (_points == null || _points.Length < 2) return transform.position;
            float length = 0;
            for (int i = 1; i < _points.Length; i++) length += Vector3.Distance(_points[i-1], _points[i]);
            float remaining = Mathf.Clamp01(fraction) * length;
            for (int i = 1; i < _points.Length; i++)
            {
                float span = Vector3.Distance(_points[i-1], _points[i]);
                if (remaining <= span && span > 0) return Vector3.Lerp(_points[i-1], _points[i], remaining/span);
                remaining -= span;
            }
            return _points[_points.Length-1];
        }

        private void Build()
        {
            if (_line != null) return;

            _line = gameObject.AddComponent<LineRenderer>();
            SetupLine(_line);

            var glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(transform, false);
            _glow = glowGo.AddComponent<LineRenderer>();
            SetupLine(_glow);
            _glow.enabled = false;

            _node = new GameObject("Node").transform;
            _node.SetParent(transform, false);
            float r = MeterLensDesignTokens.TetherNodeRadiusIdle;
            _nodeRing = MakeMesh(_node, "Ring", MeterLensMeshes.Ring(r - 0.0015f, r));
            _nodeFill = MakeMesh(_node, "Fill", MeterLensMeshes.Disc(r - 0.0015f));

            _points = new Vector3[samples];
        }

        private void SetupLine(LineRenderer lr)
        {
            lr.useWorldSpace = true;
            lr.positionCount = samples;
            lr.alignment = LineAlignment.View;
            lr.numCapVertices = 4;
            lr.numCornerVertices = 2;
            lr.textureMode = LineTextureMode.Stretch;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            lr.sharedMaterial = solidLineMaterial;
        }

        private MeshRenderer MakeMesh(Transform parent, string name, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = nodeMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }

        public void SetState(State state)
        {
            Current = state;
            ApplyState();
            _dirty = true;
        }

        private void ApplyState()
        {
            if (_line == null) return;
            Color cyan = MeterLensDesignTokens.FocusRing;
            Color grey = MeterLensDesignTokens.BorderStructural;
            bool visible = Current != State.Hidden && _marker != null && _panel != null;

            _line.enabled = visible;
            _glow.enabled = visible && Current == State.Held;
            _node.gameObject.SetActive(visible);
            if (!visible) return;

            switch (Current)
            {
                case State.Preview:
                    UseDashed(MeterLensDesignTokens.TetherDashPeriodPreview);
                    SetLine(_line, MeterLensDesignTokens.TetherWidthIdle, MeterLensDesignTokens.WithAlpha(cyan, MeterLensDesignTokens.TetherOpacityPreview));
                    SetNode(MeterLensDesignTokens.TetherNodeRadiusIdle, MeterLensDesignTokens.WithAlpha(cyan, 0.6f), filled: false);
                    break;
                case State.Idle:
                    UseSolid();
                    SetLine(_line, MeterLensDesignTokens.TetherWidthIdle, MeterLensDesignTokens.WithAlpha(cyan, MeterLensDesignTokens.TetherOpacityIdle));
                    SetNode(MeterLensDesignTokens.TetherNodeRadiusIdle, MeterLensDesignTokens.WithAlpha(cyan, 0.9f), filled: true);
                    break;
                case State.Held:
                    UseSolid();
                    SetLine(_line, MeterLensDesignTokens.TetherWidthHeld, cyan);
                    SetLine(_glow, MeterLensDesignTokens.TetherGlowWidth, MeterLensDesignTokens.WithAlpha(cyan, 0.2f));
                    SetNode(MeterLensDesignTokens.TetherNodeRadiusHeld, cyan, filled: true);
                    break;
                case State.Lost:
                    UseDashed(MeterLensDesignTokens.TetherDashPeriodLost);
                    SetLine(_line, MeterLensDesignTokens.TetherWidthIdle, MeterLensDesignTokens.WithAlpha(grey, MeterLensDesignTokens.TetherOpacityLost));
                    SetNode(MeterLensDesignTokens.TetherNodeRadiusIdle, MeterLensDesignTokens.WithAlpha(grey, 0.5f), filled: false);
                    break;
            }
        }

        private void UseSolid()
        {
            _line.sharedMaterial = solidLineMaterial;
            _line.textureMode = LineTextureMode.Stretch;
            _glow.sharedMaterial = solidLineMaterial;
        }

        private void UseDashed(float periodMetres)
        {
            _line.sharedMaterial = dashedLineMaterial != null ? dashedLineMaterial : solidLineMaterial;
            _line.textureMode = LineTextureMode.Tile;
            _line.textureScale = new Vector2(1f / Mathf.Max(0.001f, periodMetres), 1f);
        }

        private void SetLine(LineRenderer lr, float width, Color c)
        {
            lr.startWidth = width;
            lr.endWidth = width;
            SetColor(lr, c);
        }

        private void SetNode(float radius, Color c, bool filled)
        {
            float scale = radius / MeterLensDesignTokens.TetherNodeRadiusIdle;
            _node.localScale = Vector3.one * scale;
            _nodeFill.enabled = filled;
            SetColor(_nodeRing, c);
            SetColor(_nodeFill, c);
        }

        private void LateUpdate()
        {
            if (Current == State.Hidden || _marker == null || _panel == null) return;
            if (_dirty || EndpointsChanged())
            {
                Reroute();
                _dirty = false;
            }
        }

        private bool EndpointsChanged()
        {
            Transform p = _panel.Root;
            bool changed =
                (_marker.position - _lastMarkerPos).sqrMagnitude > 1e-10f ||
                Quaternion.Angle(_marker.rotation, _lastMarkerRot) > 0.01f ||
                (p.position - _lastPanelPos).sqrMagnitude > 1e-10f ||
                Quaternion.Angle(p.rotation, _lastPanelRot) > 0.01f ||
                !Mathf.Approximately(_panel.Width, _lastW) ||
                !Mathf.Approximately(_panel.Height, _lastH);
            return changed;
        }

        /// <summary>Recompute the node and curve now. Safe to call from tests.</summary>
        public void Reroute()
        {
            if (_marker == null || _panel == null) return;
            Transform p = _panel.Root;

            _lastMarkerPos = _marker.position;
            _lastMarkerRot = _marker.rotation;
            _lastPanelPos = p.position;
            _lastPanelRot = p.rotation;
            _lastW = _panel.Width;
            _lastH = _panel.Height;

            float hw = _panel.Width * 0.5f;
            float hh = _panel.Height * 0.5f;
            float r = _panel.CornerRadius;
            float hyst = MeterLensDesignTokens.TetherEdgeHysteresis;

            Vector3 m = p.InverseTransformPoint(_marker.position);

            // Edge choice with hysteresis so a marker near a corner does not flicker between edges.
            bool vertical;
            if (NodeOnVerticalEdge) vertical = Mathf.Abs(m.x) > hw - hyst;
            else vertical = Mathf.Abs(m.x) > hw + hyst;
            NodeOnVerticalEdge = vertical;

            Vector3 nodeLocal;
            Vector3 outwardLocal; // from plate edge toward the marker side
            if (vertical)
            {
                float sx = m.x >= 0f ? 1f : -1f;
                nodeLocal = new Vector3(sx * hw, Mathf.Clamp(m.y, -hh + r, hh - r), 0f);
                outwardLocal = new Vector3(sx, 0f, 0f);
            }
            else
            {
                float sy = m.y >= 0f ? 1f : -1f;
                nodeLocal = new Vector3(Mathf.Clamp(m.x, -hw + r, hw - r), sy * hh, 0f);
                outwardLocal = new Vector3(0f, sy, 0f);
            }
            nodeLocal.z = -_panel.FrontOffset;
            NodeLocalPosition = nodeLocal;

            Vector3 node = p.TransformPoint(nodeLocal);
            Vector3 outward = p.TransformDirection(outwardLocal).normalized;

            // Start at the ring edge, on the side facing the plate.
            Vector3 start = _marker.position - outward * MeterLensDesignTokens.MarkerOuterRadius;
            float span = Mathf.Abs(Vector3.Dot(start - node, outward));
            float handle = Mathf.Max(minHandle, span * handleFraction);

            Vector3 p0 = start;
            Vector3 p1 = start - outward * handle;
            Vector3 p2 = node + outward * handle;
            Vector3 p3 = node;

            if (_points == null || _points.Length != samples) _points = new Vector3[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)(samples - 1);
                _points[i] = Bezier(p0, p1, p2, p3, t);
            }
            _line.positionCount = samples;
            _line.SetPositions(_points);
            _glow.positionCount = samples;
            _glow.SetPositions(_points);

            _node.SetPositionAndRotation(node - outward * 0.0002f, p.rotation);
            NodeWorldPosition = node;
            StartWorldPosition = start;
        }

        private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            float u = 1f - t;
            return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
        }

        // Created on first use: Unity forbids constructing a MaterialPropertyBlock during
        // type initialisation, which AddComponent can trigger in the Editor.
        private static MaterialPropertyBlock _block;

        private static void SetColor(Renderer r, Color c)
        {
            _block ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, c);
            _block.SetColor(ColorId, c);
            r.SetPropertyBlock(_block);
        }
    }
}
