using System.Collections.Generic;
using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// Wide soft beam layer (haze / glow) built as a mesh instead of a LineRenderer.
    /// Each straight leg is its own strip. At a reflection both strips are cut exactly along the
    /// mirror line, so their light stays on the mirror's lit side and overlaps smoothly there; no
    /// joints means no warped corner triangles. Other ends are straight cuts, optionally faded.
    /// The cross profile comes from the texture's V coordinate (exact on every strip).
    /// </summary>
    public class BeamStrip
    {
        readonly MeshRenderer renderer;
        readonly Transform space;
        readonly Mesh mesh;
        readonly List<Vector3> verts = new();
        readonly List<Color> colors = new();
        readonly List<Vector2> uvs = new();
        readonly List<int> tris = new();
        readonly List<float> rows = new();

        public Renderer Renderer => renderer;
        public float HalfWidth { get; set; }
        public Color Color { get; set; }

        public BeamStrip(Transform parent, string name, Material material, float width, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            space = go.transform;
            mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            HalfWidth = width * 0.5f;
            Color = color;
        }

        public bool Enabled { set => renderer.enabled = value; }

        /// <summary>
        /// Rebuilds the strip along world points <paramref name="p"/>[0..count). Alpha ramps up over the
        /// first <paramref name="startFade"/> units and down over the last <paramref name="endFade"/> units (0 = hard cut).
        /// </summary>
        public void Build(Vector3[] p, int count, float startFade, float endFade)
        {
            verts.Clear(); colors.Clear(); uvs.Clear(); tris.Clear();
            mesh.Clear();
            if (count < 2) return;

            float total = 0f;
            for (int i = 1; i < count; i++) total += Vector3.Distance(p[i - 1], p[i]);
            if (total < 1e-4f) return;

            float w = HalfWidth;
            float s0 = 0f;
            for (int i = 0; i < count - 1; i++)
            {
                Vector3 A = p[i], B = p[i + 1];
                Vector2 d2 = B - A;
                float len = d2.magnitude;
                if (len < 1e-5f) continue;
                Vector2 d = d2 / len;
                Vector2 n = new(-d.y, d.x);

                // Start / end of the leg for its left (+n) and right (-n) edge. At a reflection the cut
                // follows the mirror line through the corner (normal = outgoing - incoming direction).
                float tl0 = 0f, tr0 = 0f, tl1 = len, tr1 = len;
                if (i > 0 && Cut(Dir(p[i - 1], A), d, d, n, w, out float l, out float r)) { tl0 = l; tr0 = r; }
                if (i < count - 2 && Cut(d, Dir(B, p[i + 2]), d, n, w, out l, out r)) { tl1 = len + l; tr1 = len + r; }

                // Rows (center line parameter); extra rows where a fade reaches full strength.
                rows.Clear();
                float inner0 = Mathf.Max(tl0, tr0), inner1 = Mathf.Min(tl1, tr1);
                if (startFade > 0f) AddRow(startFade - s0, inner0, inner1);
                if (endFade > 0f) AddRow(total - endFade - s0, inner0, inner1);
                rows.Sort();

                int baseIndex = verts.Count;
                Emit(A, d, n, w, tl0, tr0, s0, total, startFade, endFade);
                foreach (float t in rows) Emit(A, d, n, w, t, t, s0, total, startFade, endFade);
                Emit(A, d, n, w, tl1, tr1, s0, total, startFade, endFade);

                int rowCount = rows.Count + 2;
                for (int k = 0; k < rowCount - 1; k++)
                {
                    int a = baseIndex + k * 2;
                    tris.Add(a); tris.Add(a + 1); tris.Add(a + 2);
                    tris.Add(a + 1); tris.Add(a + 3); tris.Add(a + 2);
                }
                s0 += len;
            }

            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
        }

        void AddRow(float t, float min, float max)
        {
            if (t > min + 1e-4f && t < max - 1e-4f) rows.Add(t);
        }

        void Emit(Vector3 A, Vector2 d, Vector2 n, float w, float tl, float tr, float s0, float total, float startFade, float endFade)
        {
            Vector3 left = A + (Vector3)(d * tl + n * w);
            Vector3 right = A + (Vector3)(d * tr - n * w);
            verts.Add(space.InverseTransformPoint(left));
            verts.Add(space.InverseTransformPoint(right));
            // Mesh vertex colors are not converted to linear space for us (unlike LineRenderer / sprites).
            Color c = QualitySettings.activeColorSpace == ColorSpace.Linear ? Color.linear : Color;
            colors.Add(c.WithAlpha(Color.a * Fade(s0 + tl, total, startFade, endFade)));
            colors.Add(c.WithAlpha(Color.a * Fade(s0 + tr, total, startFade, endFade)));
            uvs.Add(new Vector2(s0 + tl, 1f));
            uvs.Add(new Vector2(s0 + tr, 0f));
        }

        static float Fade(float s, float total, float startFade, float endFade)
        {
            float a = startFade > 0f ? Mathf.Clamp01(s / startFade) : 1f;
            if (endFade > 0f) a *= Mathf.Clamp01((total - s) / endFade);
            return a;
        }

        static Vector2 Dir(Vector3 a, Vector3 b)
        {
            Vector2 v = b - a;
            float m = v.magnitude;
            return m > 1e-6f ? v / m : Vector2.zero;
        }

        /// <summary>
        /// Offsets (along <paramref name="d"/>, from the corner) where the strip edges meet the mirror line
        /// of a turn from <paramref name="inDir"/> to <paramref name="outDir"/>. False when there is no turn.
        /// </summary>
        static bool Cut(Vector2 inDir, Vector2 outDir, Vector2 d, Vector2 n, float w, out float left, out float right)
        {
            left = right = 0f;
            Vector2 m = outDir - inDir;
            if (m.sqrMagnitude < 1e-6f) return false;
            m.Normalize();
            float dm = Vector2.Dot(d, m);
            if (Mathf.Abs(dm) < 1e-4f) return false;
            float k = Vector2.Dot(n * w, m) / dm;
            left = -k;
            right = k;
            return true;
        }
    }
}
