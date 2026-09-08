// Timestamp-aware bounded Canvas mesh; shallow spatial offset in the expanded view.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MeterLens
{
    [RequireComponent(typeof(CanvasRenderer))]
    public class UISparkline : MaskableGraphic, IPointerClickHandler
    {
        [SerializeField] private float thickness = 1.5f;
        private IReadOnlyList<MeterGraphPoint> _points;
        private double _min, _max = 1;
        private int _selected = -1;
        public event Action<float> Selected;
        public int PointCount => _points?.Count ?? 0;

        public void SetGraph(IReadOnlyList<MeterGraphPoint> points, double min, double max, int selected = -1)
        { _points = points; _min = min; _max = Math.Max(max, min + 0.001); _selected = selected; SetVerticesDirty(); }

        // Compatibility for the original fixture checks; this is explicitly simulated elapsed time.
        public void SetData(float[] samples, float min, float max)
        {
            var points = new List<MeterGraphPoint>();
            if (samples != null) for (int i = 0; i < samples.Length; i++)
                points.Add(new MeterGraphPoint(i, new MeterReading("demo:plot", null, null, null,
                    float.IsNaN(samples[i]) || float.IsInfinity(samples[i]) ? (double?)null : samples[i],
                    null, null, "simulator", true, "partial", "fixture", 0, 30), i == 0));
            SetGraph(points, min, max);
        }

        public void OnPointerClick(PointerEventData evt)
        {
            if (!raycastTarget || !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,
                evt.position, evt.pressEventCamera, out var p)) return;
            Rect r = rectTransform.rect;
            Selected?.Invoke(Mathf.InverseLerp(r.xMin + 3, r.xMax - 3, p.x));
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_points == null || _points.Count == 0) return;
            Rect r = GetPixelAdjustedRect();
            bool any = false;
            for (int i = 0; i < _points.Count; i++) if (_points[i].PowerW.HasValue) { any = true; break; }
            if (!any) return;
            float y0 = Y(r, 0);
            AddSegment(vh, new Vector2(r.xMin, y0), new Vector2(r.xMax, y0), 0.6f, MeterLensDesignTokens.BorderStructural);
            for (int i = 0; i < _points.Count; i++)
            {
                if (!_points[i].PowerW.HasValue) continue;
                Vector2 p = Point(r, i);
                bool connectedLeft = i > 0 && !_points[i].BreakBefore && _points[i - 1].PowerW.HasValue;
                bool connectedRight = i + 1 < _points.Count && !_points[i + 1].BreakBefore && _points[i + 1].PowerW.HasValue;
                if (connectedLeft) AddSegment(vh, Point(r, i - 1), p, thickness, color);
                if ((!connectedLeft && !connectedRight) || i == _selected)
                {
                    float radius = i == _selected ? 3 : 1.8f;
                    AddSegment(vh, p - Vector2.right * radius, p + Vector2.right * radius,
                        radius * 2, i == _selected ? MeterLensDesignTokens.TextPrimary : color);
                }
            }
        }

        private float Y(Rect r, double value)
        {
            // Halving before subtraction avoids overflow for extreme finite payloads.
            double ratio = (value * 0.5 - _min * 0.5) / (_max * 0.5 - _min * 0.5);
            return Mathf.Lerp(r.yMin + 3, r.yMax - 3, (float)ratio);
        }

        private Vector2 Point(Rect r, int i)
        {
            double span = _points[_points.Count - 1].TimeSeconds - _points[0].TimeSeconds;
            float x = span > 0 ? (float)((_points[i].TimeSeconds - _points[0].TimeSeconds) / span) : 0.5f;
            return new Vector2(Mathf.Lerp(r.xMin + 3, r.xMax - 3, x), Y(r, _points[i].PowerW.Value));
        }

        private static void AddSegment(VertexHelper vh, Vector2 a, Vector2 b, float width, Color c)
        {
            Vector2 n = new Vector2(-(b-a).normalized.y, (b-a).normalized.x) * width * 0.5f;
            int i = vh.currentVertCount;
            vh.AddVert(a-n,c,Vector2.zero); vh.AddVert(a+n,c,Vector2.zero);
            vh.AddVert(b+n,c,Vector2.zero); vh.AddVert(b-n,c,Vector2.zero);
            vh.AddTriangle(i,i+1,i+2); vh.AddTriangle(i,i+2,i+3);
        }
    }
}
