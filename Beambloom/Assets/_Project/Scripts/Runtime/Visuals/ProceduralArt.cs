using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// High-resolution, anti-aliased procedural placeholder art (SDF based, ~1px soft edges at source resolution).
    /// Replace any of these through the Theme asset; no code changes required.
    /// </summary>
    public static class ProceduralArt
    {
        delegate Color PixelFn(float x, float y, int w, int h);

        static Sprite circle, softGlow, ring, dashedRing, prismFill, prismRim, petal, petalRim, toonPetal, toonPetalLine, roundedSquare, roundedSquareRim, chevron, pixel, vignette;
        static Texture2D beamProfile;

        public static Sprite Circle => circle ??= Make("bb_circle", 256, 256, Center, (x, y, w, h) =>
        {
            float d = Dist(x, y, w, h);
            return White(Edge(w * 0.5f - 2f - d));
        });

        // ---------- Light source (shared by the gameplay piece and the main menu) ----------
        // Ring and direction arc are drawn in the same 1024px space (0.5 world units at scale 1),
        // so they are exactly concentric. Radius hugs the edge of the 0.42-unit well.
        const int SourceTex = 1024;
        const float SourceUnits = 0.5f;
        const float SourcePpu = SourceTex / SourceUnits;
        public const float SourceRingRadius = 0.214f;
        const float SourceArcHalfSpan = 50f;   // degrees each side of the facing direction
        const float SourceArcHalf = 0.017f;    // half thickness of the arc band (world units)
        const float SourceRingThick = 0.0028f; // half thickness of the thin full ring

        static Sprite sourceRing, sourceArc;

        /// <summary>Anti-aliased coverage with a ~1.2px soft edge (d in pixels, positive = outside).</summary>
        static float Cover(float d) => Mathf.Clamp01(0.5f - d / 1.2f);

        /// <summary>Thin full ring of the light source.</summary>
        public static Sprite SourceRing => sourceRing ??= Make("bb_sourceRing", SourceTex, SourceTex, Center, (x, y, w, h) =>
        {
            float r = Dist(x, y, w, h);
            float d = Mathf.Abs(r - SourceRingRadius * SourcePpu) - SourceRingThick * SourcePpu;
            return White(Cover(d));
        }, SourcePpu);

        /// <summary>
        /// Bright direction arc facing +X: an even band with perfectly round tips, centered exactly
        /// on the source ring.
        /// </summary>
        public static Sprite SourceArc => sourceArc ??= Make("bb_sourceArc", SourceTex, SourceTex, Center, (x, y, w, h) =>
        {
            float px = x - w * 0.5f, py = y - h * 0.5f;
            float r = Mathf.Sqrt(px * px + py * py);
            float a = Mathf.Abs(Mathf.Atan2(py, px)) * Mathf.Rad2Deg;
            float R = SourceRingRadius * SourcePpu;
            float d;
            if (a <= SourceArcHalfSpan)
            {
                d = Mathf.Abs(r - R) - SourceArcHalf * SourcePpu;
            }
            else
            {
                // Round cap: distance to the tip point.
                float ea = SourceArcHalfSpan * Mathf.Deg2Rad * Mathf.Sign(py == 0f ? 1f : py);
                float ex = Mathf.Cos(ea) * R, ey = Mathf.Sin(ea) * R;
                d = Mathf.Sqrt((px - ex) * (px - ex) + (py - ey) * (py - ey)) - SourceArcHalf * SourcePpu;
            }
            return White(Cover(d));
        }, SourcePpu);

        static Sprite sourceContact;
        const float SourceContactUnits = 0.72f; // canvas size: the halo fades out well before its edge

        /// <summary>
        /// Light where a beam stops on a light source, for a beam arriving from +X (glow material, tinted
        /// with the beam color): a bright band hugging the source ring around the contact point, with a
        /// soft glow that spreads outward and only a short way into the dark well.
        /// Same center and scale as <see cref="SourceRing"/>, so the band sits exactly on the ring.
        /// </summary>
        public static Sprite SourceContact => sourceContact ??= Make("bb_sourceContact", 768, 768, Center, (x, y, w, h) =>
        {
            float u = SourceContactUnits / w; // world units per pixel
            float px = (x - w * 0.5f) * u, py = (y - h * 0.5f) * u;
            float r = Mathf.Sqrt(px * px + py * py);
            float a = Mathf.Atan2(py, px);
            float dr = r - SourceRingRadius;
            float band = Mathf.Exp(-(dr * dr) / (2f * 0.009f * 0.009f)) * Mathf.Exp(-(a * a) / (2f * 0.36f * 0.36f));
            float sigma = dr > 0f ? 0.032f : 0.014f;
            float halo = 0.42f * Mathf.Exp(-(dr * dr) / (2f * sigma * sigma)) * Mathf.Exp(-(a * a) / (2f * 0.5f * 0.5f));
            float edge = 1f - SmoothStep(0.31f, 0.35f, r);
            return White(Mathf.Clamp01(band + halo) * edge);
        }, 768f / SourceContactUnits);

        // ---------- Blocker contact ----------
        // Light where a beam meets a stone, drawn over the stone. Built in the stone's own units (the stone
        // sprite is RoundedSquare at 0.72 units), on the same rounded-box outline, lit face on +x.
        static Sprite blockerContact;
        const float BlockerContactUnits = 0.96f;
        public const float BlockerSize = 0.72f;
        static readonly float BlockerHalf = BlockerSize * (0.5f - 3f / 256f);  // matches RoundedSquare's 3 px inset
        static readonly float BlockerRadius = BlockerSize * 54f / 256f;

        public static Sprite BlockerContact => blockerContact ??= Make("bb_blockerContact", 512, 512, Center, (x, y, w, h) =>
        {
            float u = BlockerContactUnits / w; // world units per pixel
            float px = (x - w * 0.5f) * u, py = (y - h * 0.5f) * u;
            float sdf = RoundedBox(px, py, BlockerHalf, BlockerHalf, BlockerRadius); // < 0 inside the stone
            // Fades along the face from the hit point; only the +x side is lit. Every falloff is windowed
            // so it reaches exactly zero smoothly instead of leaving a long faint tail.
            float along = Mathf.Exp(-(py * py) / (2f * 0.11f * 0.11f)) * (1f - SmoothStep(0.2f, 0.32f, Mathf.Abs(py)))
                        * SmoothStep(0.05f, 0.25f, px);
            // Thin bright line just inside the stone's edge (where its rim sits).
            float d = sdf + 0.006f;
            float rim = Mathf.Exp(-(d * d) / (2f * 0.0045f * 0.0045f));
            // Soft light washing a little way into the face, and a short halo outside that meets the beam.
            float inner = sdf < 0f ? 0.32f * Mathf.Exp(sdf / 0.04f) * (1f - SmoothStep(0.04f, 0.13f, -sdf)) : 0f;
            float outer = sdf >= 0f ? 0.32f * Mathf.Exp(-(sdf * sdf) / (2f * 0.02f * 0.02f)) * (1f - SmoothStep(0.03f, 0.07f, sdf)) : 0f;
            float a = Mathf.Clamp01((rim + inner + outer) * along);
            // Never reaches the canvas border.
            a *= 1f - SmoothStep(0.40f, 0.47f, Mathf.Max(Mathf.Abs(px), Mathf.Abs(py)));
            return White(a);
        }, 512f / BlockerContactUnits, false, true);

        // ---------- Mirror (shared by the gameplay piece and the main menu) ----------
        // Every layer is generated at its final aspect ratio (no non-uniform scaling), so the
        // rounded ends are true semicircles and all outlines have an even thickness.
        public const float MirrorHalfLength = 0.385f;  // capsule half length incl. caps (world units)
        public const float MirrorHalfThick = 0.052f;   // capsule radius
        public const float MirrorBorder = 0.024f;      // dark backing border around the glass
        const float MirrorPpu = 1024f;
        const float MirrorRimInset = 0.0026f;          // rim centerline, inside the glass edge
        const float MirrorRimHalf = 0.0022f;           // rim half thickness
        const float MirrorShadeReach = 0.085f;         // soft shade reach beyond the backing
        const float MirrorSheenReach = 0.05f;          // sheen reach beyond the glass (mostly under the backing)

        static Sprite mirrorShade, mirrorSheen, mirrorBacking, mirrorBody, mirrorRim;

        /// <summary>Signed distance (world units, negative inside) to the mirror capsule grown by <paramref name="grow"/>.</summary>
        static float MirrorSdf(float px, float py, float grow)
        {
            float ax = Mathf.Max(Mathf.Abs(px) - (MirrorHalfLength - MirrorHalfThick), 0f);
            return Mathf.Sqrt(ax * ax + py * py) - (MirrorHalfThick + grow);
        }

        static Sprite MakeMirror(string name, float halfW, float halfH, float ppu, System.Func<float, float, float, Color> fn)
        {
            int w = Mathf.CeilToInt(halfW * 2f * ppu / 2f) * 2, h = Mathf.CeilToInt(halfH * 2f * ppu / 2f) * 2;
            float px1 = 1f / ppu;
            return Make(name, w, h, Center, (x, y, tw, th) => fn((x - tw * 0.5f) * px1, (y - th * 0.5f) * px1, px1), ppu);
        }

        static float SoftFalloff(float d, float reach) =>
            d <= 0f ? 1f : Mathf.Exp(-(d * d) / (reach * reach * 0.16f)) * (1f - SmoothStep(0.8f * reach, reach, d));

        /// <summary>Soft dark shade around the blade (sprite material), so beams read as passing under the glass.</summary>
        public static Sprite MirrorShade => mirrorShade ??= MakeMirror("bb_mirrorShade",
            MirrorHalfLength + MirrorBorder + MirrorShadeReach + 0.01f, MirrorHalfThick + MirrorBorder + MirrorShadeReach + 0.01f, 512f,
            (px, py, u) => White(SoftFalloff(MirrorSdf(px, py, MirrorBorder), MirrorShadeReach)));

        /// <summary>Faint light caught around the glass (glow material).</summary>
        public static Sprite MirrorSheen => mirrorSheen ??= MakeMirror("bb_mirrorSheen",
            MirrorHalfLength + MirrorBorder + MirrorShadeReach + 0.01f, MirrorHalfThick + MirrorBorder + MirrorShadeReach + 0.01f, 512f,
            (px, py, u) => White(SoftFalloff(MirrorSdf(px, py, 0f), MirrorSheenReach)));

        /// <summary>Crisp dark border of even thickness behind the glass.</summary>
        public static Sprite MirrorBacking => mirrorBacking ??= MakeMirror("bb_mirrorBacking",
            MirrorHalfLength + MirrorBorder + 0.006f, MirrorHalfThick + MirrorBorder + 0.006f, MirrorPpu,
            (px, py, u) => White(Cover(MirrorSdf(px, py, MirrorBorder) / u)));

        /// <summary>Translucent frosted glass, brighter toward the top edge and along the rim. No grain.</summary>
        public static Sprite MirrorBody => mirrorBody ??= MakeMirror("bb_mirrorBody",
            MirrorHalfLength + 0.006f, MirrorHalfThick + 0.006f, MirrorPpu, (px, py, u) =>
            {
                float sd = MirrorSdf(px, py, 0f);
                float v = Mathf.Clamp01((py + MirrorHalfThick) / (2f * MirrorHalfThick));
                float edge = 1f - Mathf.Clamp01(-sd / 0.021f);
                float a = Cover(sd / u) * (0.30f + 0.28f * v + 0.12f * edge * edge);
                float b = Mathf.Lerp(0.82f, 1f, v);
                return new Color(b, b, 1f, Mathf.Clamp01(a));
            });

        /// <summary>Thin, even rim inside the glass edge plus a specular streak with round tips (glow material).</summary>
        public static Sprite MirrorRim => mirrorRim ??= MakeMirror("bb_mirrorRim",
            MirrorHalfLength + 0.006f, MirrorHalfThick + 0.006f, MirrorPpu, (px, py, u) =>
            {
                float sd = MirrorSdf(px, py, 0f);
                float v = Mathf.Clamp01((py + MirrorHalfThick) / (2f * MirrorHalfThick));
                float rim = Cover((Mathf.Abs(sd + MirrorRimInset) - MirrorRimHalf) / u) * Mathf.Lerp(0.55f, 1f, v);

                // Specular streak: a straight capsule near the top edge, fading softly toward its tips.
                const float sx0 = -0.215f, sx1 = 0.175f, sy = 0.38f * MirrorHalfThick;
                float cx = Mathf.Clamp(px, sx0, sx1);
                float ds = Mathf.Sqrt((px - cx) * (px - cx) + (py - sy) * (py - sy)) - MirrorRimHalf;
                float t = Mathf.InverseLerp(sx0, sx1, cx);
                float along = SmoothStep(0f, 0.25f, t) * (1f - SmoothStep(0.72f, 1f, t));
                float streak = Cover(ds / u) * along * 0.75f;
                return White(Mathf.Clamp01(Mathf.Max(rim, streak)));
            });

        static Sprite mirrorContact;

        /// <summary>
        /// Light where a beam touches the mirror (glow material, tinted with the beam color): the glass
        /// lights up from inside, brightest at the contact point and spreading along the blade, with a
        /// faint glow over the edge. Blade space, same as the other mirror layers.
        /// </summary>
        public static Sprite MirrorContact => mirrorContact ??= MakeMirror("bb_mirrorContact",
            MirrorHalfLength + MirrorBorder + 0.06f, MirrorHalfThick + MirrorBorder + 0.06f, 512f, (px, py, u) =>
            {
                float sd = MirrorSdf(px, py, 0f);
                float inside = Cover(sd / u);
                float along = Mathf.Exp(-(px * px) / (0.16f * 0.16f));
                float spot = Mathf.Exp(-(px * px + py * py) / (0.05f * 0.05f));
                float inner = inside * (0.5f * along + 0.5f * spot);
                float o = Mathf.Max(sd, 0f);
                float halo = Mathf.Exp(-(o * o) / (0.03f * 0.03f)) * (1f - SmoothStep(0.05f, 0.075f, o)) * (0.3f * along + 0.4f * spot);
                return White(Mathf.Clamp01(Mathf.Max(inner, halo)));
            });

        static Sprite mirrorDashes;

        /// <summary>Rotation-sweep ring: 28 evenly spaced dashes with even width and perfectly round tips.</summary>
        public static Sprite MirrorDashes => mirrorDashes ??= Make("bb_mirrorDashes", 1024, 1024, Center, (x, y, w, h) =>
        {
            const int dashes = 28;
            const float halfWidth = 4.8f;                 // px (matches the old ring line weight)
            float R = w * 0.5f - 16f;
            float px = x - w * 0.5f, py = y - h * 0.5f;
            float r = Mathf.Sqrt(px * px + py * py);
            float step = Mathf.PI * 2f / dashes;
            float ang = Mathf.Atan2(py, px);
            float k = Mathf.Round(ang / step);
            float local = ang - k * step;
            float halfArc = step * 0.27f - halfWidth / R;  // arc half span without the round cap
            float d;
            if (Mathf.Abs(local) <= halfArc) d = Mathf.Abs(r - R);
            else
            {
                float ea = k * step + halfArc * Mathf.Sign(local);
                float ex = Mathf.Cos(ea) * R, ey = Mathf.Sin(ea) * R;
                d = Mathf.Sqrt((px - ex) * (px - ex) + (py - ey) * (py - ey));
            }
            return White(Cover((d - halfWidth) / 1f));
        });

        // ---------- Flower (shared by the gameplay flower, the main menu and the app icon) ----------
        // Petals are generated at their final width/length, so the outline has one even thickness all
        // around (stretching one generic petal made it thick on the sides and thin at the tip).
        const float PetalPpu = 768f;
        public const float PetalLine = 0.034f;  // petal outline thickness at full size (world units)
        const float PetalPad = 0.004f;

        static readonly System.Collections.Generic.Dictionary<long, Sprite> petalCache = new();

        /// <summary>Cartoon lotus petal of the given size, pivot at its base. <paramref name="outline"/> = only the outline.</summary>
        public static Sprite LotusPetal(float width, float length, bool outline)
        {
            long key = (long)Mathf.RoundToInt(width * 10000f) * 1000000L + Mathf.RoundToInt(length * 10000f) * 10L + (outline ? 1 : 0);
            if (petalCache.TryGetValue(key, out var cached) && cached) return cached;

            int w = Mathf.CeilToInt(width * PetalPpu * 0.5f) * 2 + 2;
            int h = Mathf.CeilToInt(length * PetalPpu) + 2;
            // Half width per pixel row (the outline profile), computed once.
            var half = new float[h + 2];
            for (int i = 0; i < half.Length; i++) half[i] = PetalHalfWidth((i - 0.5f) / PetalPpu, width, length);

            var sprite = Make((outline ? "bb_petalLine_" : "bb_petal_") + key, w, h, new Vector2(0.5f, 0f), (x, y, tw, th) =>
            {
                float wx = (x - tw * 0.5f) / PetalPpu, wy = y / PetalPpu;
                int row = Mathf.Clamp(Mathf.FloorToInt(y + 0.5f), 1, half.Length - 2);
                float hw = PetalHalfWidth(wy, width, length);
                float slope = (half[row + 1] - half[row - 1]) * 0.5f * PetalPpu;
                float side = (hw - Mathf.Abs(wx)) / Mathf.Sqrt(1f + slope * slope);
                float ends = Mathf.Min(wy - PetalPad, length - PetalPad - wy);
                float d = Mathf.Min(side, ends) * PetalPpu; // pixels, positive inside
                if (outline) return White(Cover(-d) * Cover(d - PetalLine * PetalPpu));
                float t = Mathf.Clamp01(wy / length);
                float shade = Mathf.Lerp(0.8f, 1f, SmoothStep(0.03f, 0.4f, t));
                return new Color(shade, shade, shade, Cover(-d));
            }, PetalPpu);
            petalCache[key] = sprite;
            return sprite;
        }

        static float PetalHalfWidth(float y, float width, float length)
        {
            float tt = Mathf.Clamp01((y - PetalPad) / (length - 2f * PetalPad));
            // Clamp: sin(PI) can be a tiny negative number and Pow(negative, x) is NaN.
            return (width * 0.5f - PetalPad) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(tt, 0.82f))), 0.62f);
        }

        static Sprite disc;

        /// <summary>High-resolution filled disc (1 unit across), crisp at any flower size.</summary>
        public static Sprite Disc => disc ??= Make("bb_disc", 1024, 1024, Center, (x, y, w, h) =>
            White(Cover(Dist(x, y, w, h) - (w * 0.5f - 3f))));

        public const float FlowerArcRadius = 0.56f;
        const float ArcPpu = 512f;
        static readonly Sprite[] arcDim = new Sprite[4], arcLit = new Sprite[4];

        /// <summary>
        /// One colored segment of the flower ring for a flower fed by <paramref name="count"/> colors,
        /// centered on angle 0 (rotate it into place). Soft beam-like cross profile, round ends.
        /// <paramref name="lit"/> = the wider lit version.
        /// </summary>
        public static Sprite FlowerArc(int count, bool lit)
        {
            count = Mathf.Clamp(count, 1, 3);
            var cache = lit ? arcLit : arcDim;
            if (cache[count]) return cache[count];
            float width = lit ? 0.06f : 0.035f;
            float sigma = 0.15f * width; // same profile as the beam texture
            float span = count > 1 ? 360f / count - FlowerArcGap : 360f;
            float halfSpan = span * 0.5f * Mathf.Deg2Rad;
            float half = FlowerArcRadius + width * 1.2f;
            int size = Mathf.CeilToInt(half * ArcPpu) * 2;
            cache[count] = Make($"bb_flowerArc{count}{(lit ? "L" : "D")}", size, size, Center, (x, y, w, h) =>
            {
                float px = (x - w * 0.5f) / ArcPpu, py = (y - h * 0.5f) / ArcPpu;
                float r = Mathf.Sqrt(px * px + py * py);
                float d;
                if (count == 1 || Mathf.Abs(Mathf.Atan2(py, px)) <= halfSpan) d = Mathf.Abs(r - FlowerArcRadius);
                else
                {
                    float ea = halfSpan * Mathf.Sign(py == 0f ? 1f : py);
                    float ex = Mathf.Cos(ea) * FlowerArcRadius, ey = Mathf.Sin(ea) * FlowerArcRadius;
                    d = Mathf.Sqrt((px - ex) * (px - ex) + (py - ey) * (py - ey));
                }
                float a = Mathf.Exp(-(d * d) / (2f * sigma * sigma)) * (1f - SmoothStep(0.45f * width, 0.55f * width, d));
                return White(a);
            }, ArcPpu);
            return cache[count];
        }

        /// <summary>Gap between ring segments, degrees.</summary>
        public const float FlowerArcGap = 14f;

        static Sprite mirrorSolid;

        /// <summary>Opaque mirror glass silhouette (same shape as <see cref="MirrorBody"/>), e.g. for the themed icon.</summary>
        public static Sprite MirrorSolid => mirrorSolid ??= MakeMirror("bb_mirrorSolid",
            MirrorHalfLength + 0.006f, MirrorHalfThick + 0.006f, MirrorPpu, (px, py, u) => White(Cover(MirrorSdf(px, py, 0f) / u)));

        static Sprite flame;

        /// <summary>Soft teardrop of light for the rocket's exhaust: round at the top (pivot), tapering down.</summary>
        public static Sprite Flame => flame ??= Make("bb_flame", 128, 256, new Vector2(0.5f, 1f), (x, y, w, h) =>
        {
            float v = 1f - y / h;                       // 0 at the nozzle (top), 1 at the tail
            float u = (x - w * 0.5f) / (w * 0.5f);
            float width = Mathf.Lerp(0.95f, 0.08f, Mathf.Pow(v, 0.75f)) * SmoothStep(0f, 0.08f, v + 0.02f);
            float s = Mathf.Abs(u) / Mathf.Max(width, 1e-3f);
            float a = Mathf.Exp(-s * s * 2.6f) * (1f - SmoothStep(0.55f, 1f, v)) * SmoothStep(0f, 0.06f, v);
            return White(a);
        });

        /// <summary>Smooth gaussian-like falloff, no visible rim.</summary>
        public static Sprite SoftGlow => softGlow ??= Make("bb_glow", 256, 256, Center, (x, y, w, h) =>
        {
            float r = Dist(x, y, w, h) / (w * 0.5f);
            float a = Mathf.Exp(-r * r * 4.2f) * (1f - SmoothStep(0.82f, 1f, r));
            return White(a);
        });

        /// <summary>Thin crisp ring (line ~1% of diameter).</summary>
        public static Sprite Ring => ring ??= Make("bb_ring", 512, 512, Center, (x, y, w, h) =>
        {
            float d = Dist(x, y, w, h);
            float radius = w * 0.5f - 8f;
            return White(Edge(2.6f - Mathf.Abs(d - radius)));
        });

        /// <summary>Thin ring made of short dashes with soft ends.</summary>
        public static Sprite DashedRing => dashedRing ??= Make("bb_dashedRing", 512, 512, Center, (x, y, w, h) =>
        {
            const int dashes = 28;
            float d = Dist(x, y, w, h);
            float radius = w * 0.5f - 8f;
            float angle = Mathf.Atan2(y + 0.5f - h * 0.5f, x + 0.5f - w * 0.5f);
            float f = angle / (Mathf.PI * 2f) * dashes;
            float t = f - Mathf.Floor(f) - 0.5f;
            float seg = Mathf.PI * 2f * radius / dashes;
            float along = Edge(seg * 0.27f - Mathf.Abs(t * seg));
            return White(Edge(2.4f - Mathf.Abs(d - radius)) * along);
        });

        /// <summary>Frosted glass slab body: translucent, brighter toward the top, faint frost grain.</summary>
        public static Sprite PrismFill => prismFill ??= Make("bb_prismFill", 512, 112, Center, (x, y, w, h) =>
        {
            float sdf = PrismSdf(x, y, w, h);
            float inside = Edge(-sdf);
            float v = y / h;
            float depth = Mathf.Clamp01(-sdf / 22f);
            float frost = (Hash(Mathf.Floor(x / 3f), Mathf.Floor(y / 3f)) - 0.5f) * 0.06f;
            float a = inside * (0.30f + 0.28f * v + 0.12f * (1f - depth) + frost);
            float b = Mathf.Lerp(0.82f, 1f, v);
            return new Color(b, b, 1f, Mathf.Clamp01(a));
        });

        static Sprite prismSolid;

        /// <summary>Fully opaque mirror silhouette (same outline as <see cref="PrismFill"/>), e.g. for flat icon shapes.</summary>
        public static Sprite PrismSolid => prismSolid ??= Make("bb_prismSolid", 512, 112, Center, (x, y, w, h) =>
            White(Edge(-PrismSdf(x, y, w, h))));

        /// <summary>Crisp thin rim + an inner specular streak (draw with the glow material).</summary>
        public static Sprite PrismRim => prismRim ??= Make("bb_prismRim", 512, 112, Center, (x, y, w, h) =>
        {
            float sdf = PrismSdf(x, y, w, h);
            float rim = Edge(2.2f - Mathf.Abs(sdf + 2.5f));
            float topBias = Mathf.Lerp(0.55f, 1f, y / h);
            float sx = x / w;
            float streakMask = SmoothStep(0.16f, 0.26f, sx) * (1f - SmoothStep(0.70f, 0.84f, sx));
            float streak = Edge(2.4f - Mathf.Abs(y - h * 0.68f)) * streakMask * 0.75f;
            return White(Mathf.Clamp01(rim * topBias + streak));
        });

        /// <summary>Lotus petal, pivot at the base. Translucent body with luminous edges.</summary>
        public static Sprite Petal => petal ??= Make("bb_petal", 128, 256, new Vector2(0.5f, 0f), (x, y, w, h) =>
        {
            PetalShape(x, y, w, h, out float inside, out float edgeDist, out float t);
            float rim = Mathf.Clamp01(1f - edgeDist / 7f);
            float vein = Mathf.Clamp01(1f - Mathf.Abs(x - w * 0.5f) / 3f) * SmoothStep(0.1f, 0.4f, t) * (1f - SmoothStep(0.6f, 0.95f, t));
            float a = inside * (0.58f + 0.38f * rim + 0.15f * vein + 0.1f * t);
            float b = Mathf.Lerp(0.85f, 1f, rim);
            return new Color(b, b, b, Mathf.Clamp01(a));
        }, 256f);

        /// <summary>Only the petal outline (draw with the glow material for an emissive edge).</summary>
        public static Sprite PetalRim => petalRim ??= Make("bb_petalRim", 128, 256, new Vector2(0.5f, 0f), (x, y, w, h) =>
        {
            PetalShape(x, y, w, h, out float inside, out float edgeDist, out float t);
            float rim = inside * Edge(2.2f - edgeDist);
            return White(rim * Mathf.Lerp(0.4f, 1f, t));
        }, 256f);

        const float ToonLine = 13f; // outline thickness in source pixels

        static readonly Sprite[] sliceFill = new Sprite[4], sliceLine = new Sprite[4];
        // Outer outline thickness in source pixels (dividers use half). The center is drawn 0.42 wide, so this
        // keeps the outline as thick on screen as the petal outlines were tuned for at the old 0.34 size.
        const float SliceLineWidth = 20f * 0.34f / 0.42f;

        /// <summary>Pie slice covering 1/<paramref name="count"/> of a disc, starting at angle 0 (counter-clockwise). Centered pivot.</summary>
        public static Sprite SliceFill(int count)
        {
            count = Mathf.Clamp(count, 1, 3);
            return sliceFill[count] ??= Make("bb_sliceFill" + count, 256, 256, Center, (x, y, w, h) =>
                White(Edge(SliceSdf(x, y, w, h, count, out _))));
        }

        /// <summary>Cartoon outline for <see cref="SliceFill"/>: thick on the rim, thin on the dividers.</summary>
        public static Sprite SliceLine(int count)
        {
            count = Mathf.Clamp(count, 1, 3);
            return sliceLine[count] ??= Make("bb_sliceLine" + count, 256, 256, Center, (x, y, w, h) =>
            {
                float d = SliceSdf(x, y, w, h, count, out float divider);
                float line = Edge(SliceLineWidth - (d == divider ? d * 2f : d));
                return White(Edge(d) * line);
            });
        }

        static float SliceSdf(float x, float y, int w, int h, int count, out float divider)
        {
            float px = x - w * 0.5f, py = y - h * 0.5f;
            float rim = w * 0.5f - 2f - Mathf.Sqrt(px * px + py * py);
            divider = float.MaxValue;
            if (count > 1)
            {
                float span = 2f * Mathf.PI / count;
                // Inward normals of the two straight edges (valid for spans up to 180 degrees).
                float d1 = py;
                float d2 = px * Mathf.Sin(span) - py * Mathf.Cos(span);
                divider = Mathf.Min(d1, d2);
            }
            return Mathf.Min(rim, divider);
        }

        /// <summary>Cartoon lotus petal: flat opaque fill with a gentle shade toward the base. Pivot at the base.</summary>
        public static Sprite ToonPetal => toonPetal ??= Make("bb_toonPetal", 160, 320, new Vector2(0.5f, 0f), (x, y, w, h) =>
        {
            float d = ToonPetalSdf(x, y, w, h, out float t);
            float shade = Mathf.Lerp(0.8f, 1f, SmoothStep(0.03f, 0.4f, t));
            return new Color(shade, shade, shade, Edge(d));
        }, 320f);

        /// <summary>Bold outline matching <see cref="ToonPetal"/>.</summary>
        public static Sprite ToonPetalLine => toonPetalLine ??= Make("bb_toonPetalLine", 160, 320, new Vector2(0.5f, 0f), (x, y, w, h) =>
        {
            float d = ToonPetalSdf(x, y, w, h, out _);
            return White(Edge(d) * Edge(ToonLine - d));
        }, 320f);

        /// <summary>Approximate signed distance (pixels, positive inside) to a pointed, full-bellied lotus petal.</summary>
        static float ToonPetalSdf(float x, float y, int w, int h, out float t)
        {
            const float pad = 3f;
            float HalfWidth(float yy)
            {
                float tt = Mathf.Clamp01((yy - pad) / (h - 2f * pad));
                // Clamp: sin(PI) is a tiny negative number and Pow(negative, 0.62) is NaN, which used to
                // leave a stray horizontal line across the sprite just above the petal tip.
                return (w * 0.5f - pad) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(tt, 0.82f))), 0.62f);
            }

            t = Mathf.Clamp01(y / h);
            float hw = HalfWidth(y);
            float slope = (HalfWidth(y + 1f) - HalfWidth(y - 1f)) * 0.5f;
            float dx = Mathf.Abs(x - w * 0.5f);
            float side = (hw - dx) / Mathf.Sqrt(1f + slope * slope);
            float ends = Mathf.Min(y - pad, h - pad - y);
            return Mathf.Min(side, ends);
        }

        // Stone body + rim, generated at 512 px so the outline stays crisp on large phone screens.
        // The body is fully opaque (shade goes into the color, not the alpha), so beams ending under it never show through.
        public static Sprite RoundedSquare =>roundedSquare ??= Make("bb_rsquare", 512, 512, Center, (x, y, w, h) =>
        {
            float sdf = RoundedBox(x - w * 0.5f, y - h * 0.5f, w * 0.5f - 6f, h * 0.5f - 6f, 108f);
            float shade = Mathf.Lerp(0.85f, 1f, y / h);
            return new Color(shade, shade, shade, Edge(-sdf));
        });

        public static Sprite RoundedSquareRim => roundedSquareRim ??= Make("bb_rsquareRim", 512, 512, Center, (x, y, w, h) =>
        {
            float sdf = RoundedBox(x - w * 0.5f, y - h * 0.5f, w * 0.5f - 6f, h * 0.5f - 6f, 108f);
            return White(Edge(4f - Mathf.Abs(sdf + 6f)) * Mathf.Lerp(0.35f, 1f, y / h));
        });

        public static Sprite Chevron => chevron ??= Make("bb_chevron", 256, 256, Center, (x, y, w, h) =>
        {
            var p = new Vector2(x, y);
            float d = Mathf.Min(SegmentDistance(p, new Vector2(0.42f * w, 0.26f * h), new Vector2(0.62f * w, 0.5f * h)),
                                SegmentDistance(p, new Vector2(0.62f * w, 0.5f * h), new Vector2(0.42f * w, 0.74f * h)));
            return White(Edge(0.045f * w - d));
        });

        public static Sprite Pixel => pixel ??= Make("bb_pixel", 4, 4, Center, (x, y, w, h) => Color.white);

        /// <summary>Radial vignette: transparent center, dark edges (alpha only, tint black).</summary>
        public static Sprite Vignette => vignette ??= Make("bb_vignette", 256, 256, Center, (x, y, w, h) =>
        {
            float r = Dist(x, y, w, h) / (w * 0.5f);
            return new Color(1f, 1f, 1f, SmoothStep(0.45f, 1.25f, r) * 0.9f);
        }, 256f, true);

        /// <summary>Beam line texture: soft gaussian across the width (V), constant along the length (U).</summary>
        /// <summary>Half width (world units) of the soft glow around every beam.</summary>
        public const float BeamGlowReach = 0.18f;

        static Texture2D beamMask;
        static int beamMaskCore, beamMaskHalf;

        /// <summary>
        /// The one pixel pattern every beam is drawn with, defined in screen pixels: one texel per pixel across
        /// the beam (2 * <paramref name="half"/> + 1 rows, point filtered). The middle <paramref name="core"/> rows
        /// (odd) are fully the beam color, the rest is a soft glow that falls off to nothing at the edges.
        /// </summary>
        public static Texture2D BeamMask(int core, int half)
        {
            if (beamMask && core == beamMaskCore && half == beamMaskHalf) return beamMask;
            if (beamMask) Object.Destroy(beamMask);
            beamMaskCore = core; beamMaskHalf = half;
            int h = 2 * half + 1, coreHalf = (core - 1) / 2;
            beamMask = new Texture2D(1, h, TextureFormat.RGBA32, false, true)
            {
                name = "bb_beamMask",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point
            };
            float s1 = core * 1.0f, s2 = core * 2.0f;
            var px = new Color32[h];
            for (int y = 0; y < h; y++)
            {
                int r = Mathf.Abs(y - half);
                float a;
                if (r <= coreHalf) a = 1f;
                else
                {
                    float t = r - coreHalf;
                    float glow = 0.45f * Mathf.Exp(-t * t / (2f * s1 * s1)) + 0.07f * Mathf.Exp(-t * t / (2f * s2 * s2));
                    a = glow * Mathf.Clamp01((half + 0.5f - r) / Mathf.Max(1f, half * 0.25f));
                }
                byte v = (byte)Mathf.RoundToInt(a * 255f);
                px[y] = new Color32(255, 255, 255, v);
            }
            beamMask.SetPixels32(px);
            beamMask.Apply(false, true);
            return beamMask;
        }

        public static Texture2D BeamProfile
        {
            get
            {
                if (beamProfile) return beamProfile;
                const int h = 128;
                beamProfile = new Texture2D(4, h, TextureFormat.RGBA32, false)
                {
                    name = "bb_beamProfile",
                    wrapModeU = TextureWrapMode.Repeat,
                    wrapModeV = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                var px = new Color[4 * h];
                for (int y = 0; y < h; y++)
                {
                    float v = (y + 0.5f) / h - 0.5f;
                    float a = Mathf.Exp(-(v * v) / (2f * 0.15f * 0.15f));
                    for (int x = 0; x < 4; x++) px[y * 4 + x] = White(a);
                }
                beamProfile.SetPixels(px);
                beamProfile.Apply(false, true);
                return beamProfile;
            }
        }

        public static Sprite VerticalGradient(Color bottom, Color mid, Color top)
        {
            return Make("bb_bgGradient", 4, 512, Center, (x, y, w, h) =>
            {
                float t = y / h;
                return t < 0.5f ? Color.Lerp(bottom, mid, t * 2f) : Color.Lerp(mid, top, (t - 0.5f) * 2f);
            }, 4f);
        }

        // ---------- shape helpers ----------

        static readonly Vector2 Center = new(0.5f, 0.5f);

        static float PrismSdf(float x, float y, int w, int h) =>
            RoundedBox(x - w * 0.5f, y - h * 0.5f, w * 0.5f - 4f, h * 0.5f - 4f, h * 0.5f - 4f);

        static void PetalShape(float x, float y, int w, int h, out float inside, out float edgeDist, out float t)
        {
            t = Mathf.Clamp01(y / h);
            // Almond: widest a bit below the middle, pointed tip, rounded base.
            float profile = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.78f))), 0.9f);
            float hw = (w * 0.5f - 3f) * profile;
            float dx = Mathf.Abs(x - w * 0.5f);
            edgeDist = hw - dx;
            inside = Edge(edgeDist) * SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.06f));
        }

        static float Dist(float x, float y, int w, int h) => Vector2.Distance(new Vector2(x, y), new Vector2(w, h) * 0.5f);

        /// <summary>Anti-aliased coverage from a signed pixel distance (positive = inside).</summary>
        static float Edge(float d) => Mathf.Clamp01(d + 0.5f);

        /// <summary>GLSL-style smoothstep (Mathf.SmoothStep has different semantics).</summary>
        static float SmoothStep(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        static float Hash(float x, float y)
        {
            float n = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f;
            return n - Mathf.Floor(n);
        }

        static Color White(float a) => new(1f, 1f, 1f, a);

        static float RoundedBox(float px, float py, float hx, float hy, float r)
        {
            float qx = Mathf.Abs(px) - (hx - r);
            float qy = Mathf.Abs(py) - (hy - r);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outside + inside - r;
        }

        static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 pa = p - a, ba = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * t).magnitude;
        }

        static Sprite Make(string name, int w, int h, Vector2 pivot, PixelFn fn, float ppu = -1f, bool noMips = false, bool hdr = false)
        {
            // hdr: half-float texels for very soft glows drawn at high intensity. With 8 bits their faint
            // tails break into visible steps (linear color space lifts the darkest levels a lot).
            var tex = new Texture2D(w, h, hdr ? TextureFormat.RGBAHalf : TextureFormat.RGBA32, !noMips)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 2
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = fn(x + 0.5f, y + 0.5f, w, h);
            tex.SetPixels(px);
            tex.Apply(!noMips, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, ppu > 0 ? ppu : w, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            return sprite;
        }
    }
}
