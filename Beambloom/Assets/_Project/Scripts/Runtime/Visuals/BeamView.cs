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
        Loop
    }

    /// <summary>
    /// Luminous beam for one light source. Three layers (soft haze and glow strips, tinted core line)
    /// with rounded caps and a shimmer, light motes flowing along the path, glowing reflection points
    /// and small spark bursts when the beam front reaches a reflection.
    /// When the path changes, the shared prefix stays and the new part grows outward from the source.
    /// </summary>
    public class BeamView : MonoBehaviour
    {
        const float MoteSpacing = 0.85f;
        const int MaxMotes = 48;

        Theme theme;
        Color color;
        LineRenderer core;
        BeamStrip haze, glow;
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

        /// <summary>OKLab lightness of every beam's core line.</summary>
        const float CoreLightness = 0.85f;

        static Material coreMaterial;

        /// <summary>The glow material set to draw over what is below instead of adding light.</summary>
        static Material CoreMaterial(Theme t)
        {
            if (!coreMaterial)
            {
                coreMaterial = new Material(t.glowMaterial) { name = "BeamCore (runtime)" };
                coreMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            }
            return coreMaterial;
        }

        public void Init(Theme t, Color beamColor, int sortBase = 0)
        {
            theme = t;
            color = beamColor;

            // Every color is built the same way (see BeamPalette): two soft colored layers at the shared beam
            // brightness and a crisp core line in the beam's own color at one shared lightness. The core is drawn
            // over the glow (not added to it), so it shows exactly that lightness in every color: the beams match
            // pixel by pixel apart from hue, and only the white beam has a white core.
            float strength = BeamPalette.Strength(theme, color);
            haze = new BeamStrip(transform, "Haze", theme.glowMaterial, theme.beamHazeWidth, color.WithAlpha(0.11f), sortBase);
            glow = new BeamStrip(transform, "Glow", theme.glowMaterial, theme.beamGlowWidth, color.WithAlpha(0.5f), sortBase + 1);
            core = MakeLine("Core", theme.beamCoreWidth, BeamPalette.Core(theme, color, CoreLightness), sortBase + 2);
            core.sharedMaterial = CoreMaterial(theme);
            float sh = Shimmer ? 1f : 0f;
            VisualFactory.SetGlow(haze.Renderer, theme.beamHazeIntensity * strength, ProceduralArt.BeamProfile, 0.10f * sh);
            VisualFactory.SetGlow(glow.Renderer, theme.beamGlowIntensity * strength, ProceduralArt.BeamProfile, 0.16f * sh);
            VisualFactory.SetGlow(core, 1f, Texture2D.whiteTexture); // hard edges, no shimmer (would clip the brightest hues)

            evenColor = BeamPalette.Even(theme, color);
            tip = VisualFactory.Sprite(transform, "Tip", theme.GlowSprite, theme.glowMaterial, evenColor, sortBase + 4, 0.5f);
            VisualFactory.SetGlow(tip, 1f); // below clipping, so the beam front looks alike in every color
            tip.enabled = false;

            sparks = VisualFactory.CreateBurst(transform, theme, sortBase + 6, 0.4f, 1.6f, 0.03f, 0.08f, 0.4f, 0.9f, 2.8f);
        }

        LineRenderer MakeLine(string lineName, float width, Color c, int order)
        {
            var go = new GameObject(lineName);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.sharedMaterial = theme.glowMaterial;
            lr.widthMultiplier = width;
            lr.startColor = lr.endColor = c;
            lr.numCornerVertices = 12;
            lr.numCapVertices = 24; // smooth round ends even on the wide haze line
            lr.textureMode = LineTextureMode.Tile;
            lr.alignment = LineAlignment.TransformZ;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.sortingOrder = order;
            lr.positionCount = 0;
            return lr;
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
            Apply();
            return Mathf.Max(0f, (total - visible) / Mathf.Max(0.01f, theme.beamGrowSpeed));
        }

        /// <summary>Seconds until the beam front reaches path point <paramref name="index"/> (0 if already lit).</summary>
        public float ArrivalTime(int index)
        {
            if (index < 0 || index >= cumulative.Count) return 0f;
            return Mathf.Max(0f, (cumulative[index] - visible) / Mathf.Max(0.01f, theme.beamGrowSpeed));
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

        void Update()
        {
            if (visible < total)
            {
                visible = Mathf.MoveTowards(visible, total, theme.beamGrowSpeed * Time.deltaTime);
                Apply();
            }
            flowOffset = (flowOffset + theme.beamFlowSpeed * Time.deltaTime) % MoteSpacing;
            UpdateMotes();
        }

        void Apply()
        {
            if (path.Count < 2 || visible <= 0.001f)
            {
                core.positionCount = 0;
                haze.Build(buffer, 0, 0f, 0f);
                glow.Build(buffer, 0, 0f, 0f);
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

            core.positionCount = count;
            core.SetPositions(buffer);

            // Wide layers: fade in from the source (their start would otherwise show as a faint disc around
            // it), fade out at a piece that stops the beam and at the growing front (the tip glow covers it).
            // A beam stopped by a mirror ends with a hard cut under the mirror's dark border instead,
            // where the glass contact light takes over.
            float endFade = !complete ? HeadFade
                : end == BeamEnd.Edge || end == BeamEnd.Mirror || end == BeamEnd.Crystal || end == BeamEnd.Source || end == BeamEnd.Blocked ? 0f : EndFade;
            // A beam stopped by a light source ends at its center, under the opaque dark well: the glow
            // (as wide as the well) stops at full width exactly at the well edge. The wider haze would
            // show a straight cut beside the well, so it fades out over its last stretch instead.
            // A stone works the same way: the glow ends under its body, the wide haze fades before its corners.
            float hazeEndFade = complete && (end == BeamEnd.Source || end == BeamEnd.Blocked) ? SourceHazeFade : endFade;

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
            Vector3[] wide = wideBuffer;
            haze.Build(wide, count, StartFade, hazeEndFade);
            glow.Build(wide, count, StartFade, endFade);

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

        const float StartFade = 0.2f; // from the emitter center; its dark well has radius 0.21
        const float EndFade = 0.3f;
        const float SourceHazeFade = 0.2f;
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
                VisualFactory.SetGlow(m, 2.6f);
                motes.Add(m);
            }

            Color moteColor = Color.Lerp(color, Color.white, 0.6f);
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
