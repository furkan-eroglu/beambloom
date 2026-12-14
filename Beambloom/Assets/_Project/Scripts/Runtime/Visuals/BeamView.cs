using System.Collections.Generic;
using UnityEngine;

namespace Beambloom
{
    public enum BeamEnd
    {
        Edge,
        Blocked,
        /// <summary>Stopped by a mirror's glass (the mirror shows the contact light, so no tip glow).</summary>
        Mirror,
        Crystal,
        /// <summary>Stopped by another light source: the beam runs into its dark well and the ring lights up.</summary>
        Source,
        /// <summary>Entered a portal: the beam runs into its dark opening (and goes on from its partner).</summary>
        Portal,
        Loop
    }

    /// <summary>
    /// Luminous beam for one light source: a single strip drawn with one shared pixel pattern
    /// (<see cref="ProceduralArt.BeamMask"/>: crisp core plus soft glow, one texel per screen pixel, centered on a
    /// pixel) in the beam's color, so every beam is the same pixel for pixel and only its color differs; light motes flowing along the path, glowing reflection points
    /// and small spark bursts when the beam front reaches a reflection.
    /// When the path changes, the shared prefix stays and the new part grows outward from the source.
    /// </summary>
    public class BeamView : MonoBehaviour
    {
        const float MoteSpacing = 0.85f;
        const int MaxMotes = 48;

        Theme theme;
        Color color;
        BeamStrip beam, core;

        /// <summary>Which beam color this is (for the mixed color where two beams cross).</summary>
        public BeamColor Kind { get; set; }

        /// <summary>
        /// The beam part this one continues (the part before a portal), or null for the part leaving the source.
        /// This part only grows once its feeder has fully reached the portal.
        /// </summary>
        public BeamView Feeder { get; set; }

        bool Complete => path.Count >= 2 && visible >= total - 0.0001f;

        /// <summary>Seconds until this part may start growing (its feeders still have to reach their portals).</summary>
        float Delay => Feeder ? Feeder.Delay + Mathf.Max(0f, (Feeder.total - Feeder.visible) / Mathf.Max(0.01f, theme.beamGrowSpeed)) : 0f;

        static readonly List<BeamView> active = new();
        static Sprite crossSprite;
        readonly List<SpriteRenderer> crossPatches = new();
        int visibleCount;
        float corePixels, pixelsPerUnit = 1f;
        SpriteRenderer tip;
        ParticleSystem sparks;
        Color evenColor;

        readonly List<Vector3> path = new();
        readonly List<float> cumulative = new();
        readonly List<SpriteRenderer> motes = new();
        Vector3[] buffer = new Vector3[32];
        float visible, total, flowOffset;
        int bendsReached;
        BeamEnd end;

        /// <summary>
        /// Moving brightness ripple along the beams. Off for still renders (app icon): frozen in a single
        /// frame it reads as a wavy, lumpy beam edge.
        /// </summary>
        public static bool Shimmer = true;

        public void Init(Theme t, Color beamColor, int sortBase = 0)
        {
            theme = t;
            color = beamColor;

            // Every beam is the same strip with the same pixel pattern; only its color differs.
            Color light = BeamPalette.Of(color);
            color = light;
            // Glow adds light (where two beams cross, their glows add up evenly); the crisp core line is drawn
            // over every glow, and where two cores cross a patch shows their mixed color.
            beam = new BeamStrip(transform, "Glow", theme.glowMaterial, ProceduralArt.BeamGlowReach * 2f, light, sortBase);
            core = new BeamStrip(transform, "Core", VisualFactory.BeamMaterial(theme), theme.beamCoreWidth, light, sortBase + 1);
            VisualFactory.SetGlow(core.Renderer, 1f, Texture2D.whiteTexture);

            evenColor = light;
            tip = VisualFactory.Sprite(transform, "Tip", theme.GlowSprite, theme.glowMaterial, evenColor, sortBase + 4, 0.5f);
            VisualFactory.SetGlow(tip, 1f);
            tip.enabled = false;

            sparks = VisualFactory.CreateBurst(transform, theme, sortBase + 6, 0.4f, 1.6f, 0.03f, 0.08f, 0.4f, 0.9f, 2.8f);
        }

        /// <summary>Sets a new path. Returns seconds until the beam front reaches the end.</summary>
        public float SetPath(List<Vector3> points, BeamEnd endKind)
        {
            float common = CommonLength(points);
            path.Clear();
            path.AddRange(points);
            end = endKind;

            cumulative.Clear();
            total = 0f;
            for (int i = 0; i < path.Count; i++)
            {
                if (i > 0) total += Vector3.Distance(path[i - 1], path[i]);
                cumulative.Add(total);
            }

            visible = Mathf.Min(visible, common);
            bendsReached = 0;
            for (int i = 1; i < path.Count - 1; i++)
                if (cumulative[i] <= visible) bendsReached = i;
            if (Feeder && !Feeder.Complete) visible = 0f;
            Apply();
            if (path.Count < 2) return Delay;
            return Delay + Mathf.Max(0f, (total - visible) / Mathf.Max(0.01f, theme.beamGrowSpeed));
        }

        /// <summary>Seconds until the beam front reaches path point <paramref name="index"/> (0 if already lit).</summary>
        public float ArrivalTime(int index)
        {
            if (index < 0 || index >= cumulative.Count) return 0f;
            return Delay + Mathf.Max(0f, (cumulative[index] - visible) / Mathf.Max(0.01f, theme.beamGrowSpeed));
        }

        float CommonLength(List<Vector3> pts)
        {
            if (path.Count == 0 || pts.Count == 0 || path[0] != pts[0]) return 0f;
            float len = 0f;
            int n = Mathf.Min(path.Count, pts.Count);
            for (int i = 1; i < n; i++)
            {
                Vector3 a = pts[i - 1];
                Vector3 oldB = path[i], newB = pts[i];
                if (oldB == newB)
                {
                    len += Vector3.Distance(a, newB);
                    continue;
                }
                if (Vector3.Dot((oldB - a).normalized, (newB - a).normalized) > 0.999f)
                    len += Mathf.Min(Vector3.Distance(a, oldB), Vector3.Distance(a, newB));
                return len;
            }
            return len;
        }

        Vector4 snappedFor;

        void Update()
        {
            if (Feeder && !Feeder.Complete)
            {
                // Waits (unlit) until the light reaches the portal this part leaves from.
                if (visible > 0f) { visible = 0f; bendsReached = 0; Apply(); }
            }
            else if (visible < total)
            {
                visible = Mathf.MoveTowards(visible, total, theme.beamGrowSpeed * Time.deltaTime);
                Apply();
            }
            else if (CameraPixelGrid() != snappedFor) Apply(); // screen size or framing changed: snap to the new pixel grid
            snappedFor = CameraPixelGrid();
            flowOffset = (flowOffset + theme.beamFlowSpeed * Time.deltaTime) % MoteSpacing;
            UpdateMotes();
        }

        /// <summary>What the beam's pixel snapping depends on: screen size, zoom and camera position.</summary>
        static Vector4 CameraPixelGrid()
        {
            Camera cam = Camera.main;
            if (!cam) return Vector4.zero;
            Vector3 p = cam.transform.position;
            return new Vector4(cam.pixelWidth * 4096f + cam.pixelHeight, cam.orthographicSize, p.x, p.y);
        }

        void Apply()
        {
            if (path.Count < 2 || visible <= 0.001f)
            {
                beam.Build(buffer, 0, 0f, 0f);
                core.Build(buffer, 0, 0f, 0f);
                visibleCount = 0;
                tip.enabled = false;
                return;
            }

            int count = 1;
            if (buffer.Length < path.Count) buffer = new Vector3[path.Count * 2];
            buffer[0] = path[0];
            Vector3 head = path[0];
            for (int i = 1; i < path.Count; i++)
            {
                if (cumulative[i] <= visible)
                {
                    buffer[count++] = path[i];
                    head = path[i];
                    continue;
                }
                head = PointAt(visible);
                buffer[count++] = head;
                break;
            }

            bool complete = visible >= total - 0.0001f;

            // Wide layers: fade in from the source (their start would otherwise show as a faint disc around
            // it), fade out at a piece that stops the beam and at the growing front (the tip glow covers it).
            // A beam stopped by a mirror ends with a hard cut under the mirror's dark border instead,
            // where the glass contact light takes over.
            float endFade = !complete ? HeadFade
                : end == BeamEnd.Edge || end == BeamEnd.Mirror || end == BeamEnd.Crystal || end == BeamEnd.Source || end == BeamEnd.Portal || end == BeamEnd.Blocked ? 0f : EndFade;
            // A beam stopped by a light source ends at its center, under the opaque dark well: the glow
            // (as wide as the well) stops at full width exactly at the well edge. The wider haze would
            // show a straight cut beside the well, so it fades out over its last stretch instead.
            // A stone works the same way: the glow ends under its body, the wide haze fades before its corners.

            // A beam feeding a flower stops at its ring, but its soft layers run on to the flower's
            // center at full strength: the flower's opaque dark well covers that part, so the glow ends
            // exactly on the ring's round edge instead of thinning out before it.
            // The soft layers start back at the emitter center, under its opaque dark well, and reach full
            // strength by the well's edge: the beam leaves the source at its normal width.
            if (wideBuffer.Length < count) wideBuffer = new Vector3[count * 2];
            System.Array.Copy(buffer, wideBuffer, count);
            if (count >= 2)
            {
                Vector3 first = (buffer[1] - buffer[0]).normalized;
                wideBuffer[0] -= first * Board.SourceBeamOffset;
            }
            // A beam feeding a flower stops at its ring, but its soft layers run on to the flower's
            // center at full strength: the flower's opaque dark well covers that part, so the glow ends
            // exactly on the ring's round edge instead of thinning out before it.
            if (complete && end == BeamEnd.Crystal && count >= 2)
            {
                Vector3 dir = (buffer[count - 1] - buffer[count - 2]).normalized;
                wideBuffer[count - 1] += dir * Crystal.RingRadius;
            }
            FitToPixels(count);
            beam.Build(wideBuffer, count, StartFade, endFade);
            core.Build(wideBuffer, count, StartFade, endFade);
            visibleCount = count;

            // Spark burst the moment the beam front passes a reflection point.
            for (int i = bendsReached + 1; i < path.Count - 1; i++)
            {
                if (cumulative[i] > visible) break;
                VisualFactory.Emit(sparks, path[i], evenColor, 7);
                bendsReached = i;
            }

            float tipAlpha, tipScale;
            if (!complete)
            {
                tipAlpha = 1f; tipScale = 0.55f;
            }
            else
            {
                switch (end)
                {
                    default: tipAlpha = 0f; tipScale = 0f; break;
                }
            }
            tip.enabled = tipAlpha > 0f;
            // A stopped beam shows no tip: the stone's face lights up instead.
            tip.transform.position = head;
            tip.transform.localScale = Vector3.one * tipScale;
            tip.color = evenColor.WithAlpha(tipAlpha);
        }

        int maskCore, maskHalf;

        /// <summary>
        /// Sizes the beam pattern in whole screen pixels (odd core, so it has a middle row) and moves the beam's
        /// points onto pixel centers: every beam then covers the pixel grid the same way, row for row.
        /// </summary>
        void FitToPixels(int count)
        {
            Camera cam = Camera.main;
            if (!cam || !cam.orthographic) return;
            float ppu = cam.pixelHeight / (2f * cam.orthographicSize);
            int corePx = Mathf.Max(3, Mathf.RoundToInt(theme.beamCoreWidth * ppu) | 1);
            int half = Mathf.Max(corePx, Mathf.RoundToInt(ProceduralArt.BeamGlowReach * ppu));
            if (corePx != maskCore || half != maskHalf)
            {
                maskCore = corePx; maskHalf = half;
                VisualFactory.SetGlow(beam.Renderer, 1f, ProceduralArt.BeamMask(corePx, half));
            }
            beam.HalfWidth = (half + 0.5f) / ppu;
            core.HalfWidth = 0.5f * maskCore / ppu;
            corePixels = maskCore;
            pixelsPerUnit = ppu;
            for (int i = 0; i < count; i++)
            {
                Vector3 sp = cam.WorldToScreenPoint(wideBuffer[i]);
                sp.x = Mathf.Floor(sp.x) + 0.5f;
                sp.y = Mathf.Floor(sp.y) + 0.5f;
                Vector3 w = cam.ScreenToWorldPoint(sp);
                wideBuffer[i] = new Vector3(w.x, w.y, wideBuffer[i].z);
            }
        }

        void OnEnable() => active.Add(this);
        void OnDisable() => active.Remove(this);

        void LateUpdate() => UpdateCrossings();

        /// <summary>
        /// Where this beam's core crosses another beam's core, a square patch the size of the core crossing shows
        /// the two colors mixed (Theme.Mix), drawn over both cores. Each pair is handled by the beam that comes
        /// later in the active list, so a crossing gets exactly one patch.
        /// </summary>
        void UpdateCrossings()
        {
            int used = 0;
            int self = active.IndexOf(this);
            for (int o = 0; o < self; o++)
            {
                var other = active[o];
                if (other.visibleCount < 2 || visibleCount < 2) continue;
                Color mix = BeamPalette.Of(theme.Mix(Kind | other.Kind));
                for (int i = 0; i < visibleCount - 1; i++)
                for (int j = 0; j < other.visibleCount - 1; j++)
                {
                    if (!Cross(wideBuffer[i], wideBuffer[i + 1], other.wideBuffer[j], other.wideBuffer[j + 1], out Vector3 point)) continue;
                    if (used == crossPatches.Count) crossPatches.Add(MakePatch());
                    var patch = crossPatches[used++];
                    patch.enabled = true;
                    patch.color = mix;
                    patch.transform.position = point;
                    patch.transform.localScale = Vector3.one * (corePixels / pixelsPerUnit);
                }
            }
            for (int k = used; k < crossPatches.Count; k++) crossPatches[k].enabled = false;
        }

        SpriteRenderer MakePatch()
        {
            if (!crossSprite)
                crossSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 4f);
            var go = new GameObject("Crossing");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = crossSprite;
            sr.sharedMaterial = VisualFactory.BeamMaterial(theme);
            sr.sortingOrder = 2;
            VisualFactory.SetGlow(sr, 1f);
            return sr;
        }

        /// <summary>Crossing point of a horizontal and a vertical leg (beams only run straight across the grid).</summary>
        static bool Cross(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1, out Vector3 point)
        {
            point = default;
            const float e = 1e-4f;
            bool aH = Mathf.Abs(a0.y - a1.y) < e, aV = Mathf.Abs(a0.x - a1.x) < e;
            bool bH = Mathf.Abs(b0.y - b1.y) < e, bV = Mathf.Abs(b0.x - b1.x) < e;
            if (aH && bV) { point = new Vector3(b0.x, a0.y, a0.z); }
            else if (aV && bH) { point = new Vector3(a0.x, b0.y, a0.z); }
            else return false;
            return Between(point.x, a0.x, a1.x) && Between(point.y, a0.y, a1.y)
                && Between(point.x, b0.x, b1.x) && Between(point.y, b0.y, b1.y);
        }

        static bool Between(float v, float a, float b) => v >= Mathf.Min(a, b) - 1e-4f && v <= Mathf.Max(a, b) + 1e-4f;

        const float StartFade = 0.2f; // from the emitter center; its dark well has radius 0.21
        const float EndFade = 0.3f;
        const float HeadFade = 0.15f;
        Vector3[] wideBuffer = new Vector3[32];

        Vector3 PointAt(float distance)
        {
            for (int i = 1; i < path.Count; i++)
            {
                if (cumulative[i] < distance) continue;
                float seg = cumulative[i] - cumulative[i - 1];
                float t = seg > 0f ? (distance - cumulative[i - 1]) / seg : 1f;
                return Vector3.Lerp(path[i - 1], path[i], t);
            }
            return path.Count > 0 ? path[path.Count - 1] : Vector3.zero;
        }

        /// <summary>Small bright motes drifting from the source along the visible beam.</summary>
        void UpdateMotes()
        {
            if (!theme.beamFlowMotes) return;
            int needed = visible > 0.3f ? Mathf.Min(MaxMotes, Mathf.CeilToInt(visible / MoteSpacing)) : 0;
            while (motes.Count < needed)
            {
                var m = VisualFactory.Sprite(transform, "Mote", theme.GlowSprite, theme.glowMaterial, color, 3, 0.16f);
                VisualFactory.SetGlow(m, 1.6f);
                motes.Add(m);
            }

            Color moteColor = color;
            for (int i = 0; i < motes.Count; i++)
            {
                var m = motes[i];
                if (i >= needed)
                {
                    if (m.enabled) m.enabled = false;
                    continue;
                }
                float d = flowOffset + i * MoteSpacing;
                if (d > visible)
                {
                    m.enabled = false;
                    continue;
                }
                m.enabled = true;
                m.transform.position = PointAt(d);
                // Fade in near the source and out near the beam front.
                float fade = Mathf.Clamp01(d / 0.4f) * Mathf.Clamp01((visible - d) / 0.4f);
                float twinkle = 0.75f + 0.25f * Mathf.Sin(d * 7f + Time.time * 3f);
                m.color = moteColor.WithAlpha(0.55f * fade * twinkle);
            }
        }
    }
}
