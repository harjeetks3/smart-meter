// Procedural meshes for the MeterLens marker, tether node and plate backing.
// All flat meshes lie in the local XY plane and are meant to be viewed from -Z,
// which matches the Unity world-space Canvas convention (content readable from -Z).
// Materials used with these meshes disable back-face culling, so winding is not critical.

using System.Collections.Generic;
using UnityEngine;

namespace MeterLens
{
    public static class MeterLensMeshes
    {
        /// <summary>Flat annulus. dashCount &gt; 0 produces a dashed ring (each dash fills dashFill of its slot).</summary>
        public static Mesh Ring(float innerRadius, float outerRadius, int segments = 64, int dashCount = 0, float dashFill = 0.55f)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();

            if (dashCount <= 0)
            {
                AppendArc(verts, tris, innerRadius, outerRadius, 0f, Mathf.PI * 2f, segments, closed: true);
            }
            else
            {
                float slot = Mathf.PI * 2f / dashCount;
                int segPerDash = Mathf.Max(2, segments / dashCount);
                for (int d = 0; d < dashCount; d++)
                {
                    float a0 = d * slot;
                    AppendArc(verts, tris, innerRadius, outerRadius, a0, a0 + slot * dashFill, segPerDash, closed: false);
                }
            }

            return Finish(verts, tris, "MeterLensRing");
        }

        public static Mesh Disc(float radius, int segments = 48)
        {
            var verts = new List<Vector3> { Vector3.zero };
            var tris = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f));
            }
            for (int i = 1; i <= segments; i++)
            {
                tris.Add(0);
                tris.Add(i + 1);
                tris.Add(i);
            }
            return Finish(verts, tris, "MeterLensDisc");
        }

        /// <summary>Centred rectangle in XY.</summary>
        public static Mesh Quad(float width, float height)
        {
            float hw = width * 0.5f, hh = height * 0.5f;
            var verts = new List<Vector3>
            {
                new Vector3(-hw, -hh, 0), new Vector3(hw, -hh, 0), new Vector3(hw, hh, 0), new Vector3(-hw, hh, 0)
            };
            var tris = new List<int> { 0, 2, 1, 0, 3, 2 };
            return Finish(verts, tris, "MeterLensQuad");
        }

        /// <summary>
        /// Extruded rounded rectangle centred on the origin: width along X, height along Y,
        /// depth along Z (front face at -depth/2). Used for the plate backing and the rail.
        /// </summary>
        public static Mesh RoundedBox(float width, float height, float depth, float cornerRadius, int cornerSegments = 6)
        {
            cornerRadius = Mathf.Min(cornerRadius, Mathf.Min(width, height) * 0.5f);
            List<Vector2> outline = RoundedRectOutline(width, height, cornerRadius, cornerSegments);
            int n = outline.Count;
            float hz = depth * 0.5f;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();

            // Front cap (-Z), fan from centre.
            int frontCentre = verts.Count;
            verts.Add(new Vector3(0, 0, -hz)); norms.Add(Vector3.back);
            int frontStart = verts.Count;
            foreach (var p in outline) { verts.Add(new Vector3(p.x, p.y, -hz)); norms.Add(Vector3.back); }
            for (int i = 0; i < n; i++)
            {
                tris.Add(frontCentre);
                tris.Add(frontStart + (i + 1) % n);
                tris.Add(frontStart + i);
            }

            // Back cap (+Z).
            int backCentre = verts.Count;
            verts.Add(new Vector3(0, 0, hz)); norms.Add(Vector3.forward);
            int backStart = verts.Count;
            foreach (var p in outline) { verts.Add(new Vector3(p.x, p.y, hz)); norms.Add(Vector3.forward); }
            for (int i = 0; i < n; i++)
            {
                tris.Add(backCentre);
                tris.Add(backStart + i);
                tris.Add(backStart + (i + 1) % n);
            }

            // Side walls, one quad per outline edge with flat normals.
            for (int i = 0; i < n; i++)
            {
                Vector2 a = outline[i];
                Vector2 b = outline[(i + 1) % n];
                Vector2 edge = b - a;
                Vector3 normal = new Vector3(edge.y, -edge.x, 0).normalized;
                int s = verts.Count;
                verts.Add(new Vector3(a.x, a.y, -hz)); norms.Add(normal);
                verts.Add(new Vector3(b.x, b.y, -hz)); norms.Add(normal);
                verts.Add(new Vector3(b.x, b.y, hz)); norms.Add(normal);
                verts.Add(new Vector3(a.x, a.y, hz)); norms.Add(normal);
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
                tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
            }

            var mesh = new Mesh { name = "MeterLensRoundedBox" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static List<Vector2> RoundedRectOutline(float width, float height, float r, int cornerSegments)
        {
            float hw = width * 0.5f, hh = height * 0.5f;
            var pts = new List<Vector2>();
            // Corner centres in counter-clockwise order starting bottom-right.
            Vector2[] centres =
            {
                new Vector2(hw - r, -hh + r), new Vector2(hw - r, hh - r), new Vector2(-hw + r, hh - r), new Vector2(-hw + r, -hh + r)
            };
            float[] startAngles = { -Mathf.PI * 0.5f, 0f, Mathf.PI * 0.5f, Mathf.PI };
            for (int c = 0; c < 4; c++)
            {
                for (int i = 0; i <= cornerSegments; i++)
                {
                    float a = startAngles[c] + i / (float)cornerSegments * Mathf.PI * 0.5f;
                    pts.Add(centres[c] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
                }
            }
            return pts;
        }

        private static void AppendArc(List<Vector3> verts, List<int> tris, float inner, float outer, float a0, float a1, int segments, bool closed)
        {
            int start = verts.Count;
            int count = closed ? segments : segments + 1;
            for (int i = 0; i < count; i++)
            {
                float t = closed ? i / (float)segments : i / (float)segments;
                float a = Mathf.Lerp(a0, a1, t);
                Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                verts.Add(dir * inner);
                verts.Add(dir * outer);
            }
            int rings = closed ? segments : segments;
            for (int i = 0; i < rings; i++)
            {
                int i0 = start + i * 2;
                int i1 = closed ? start + ((i + 1) % segments) * 2 : i0 + 2;
                tris.Add(i0); tris.Add(i1 + 1); tris.Add(i0 + 1);
                tris.Add(i0); tris.Add(i1); tris.Add(i1 + 1);
            }
        }

        private static Mesh Finish(List<Vector3> verts, List<int> tris, string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            var normals = new Vector3[verts.Count];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.back;
            mesh.SetNormals(normals);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
