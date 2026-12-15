using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// Target node: a two-layer cartoon lotus inside a segmented color ring.
    /// Each ring segment lights up when a beam of that color arrives; when every required color
    /// is present the petals unfold outward layer by layer, shifting from a muted bud to the beam colors.
    /// </summary>
    public class Crystal : Piece
    {
        const float ArcRadius = 0.56f;
        const float PetalOpenDuration = 0.95f;
        const float PetalStagger = 0.045f;
        const float ArriveSpin = 40f;        // degrees the bud turns per arriving color
        const float ArriveSpinDuration = 0.8f;
        const float BloomSpin = 360f;        // fast twirl while the lotus opens
        const float BloomSpinDuration = 1.15f;

        /// <summary>Radius where incoming beams stop (they touch the ring, not the core).</summary>
        public const float RingRadius = ArcRadius;

        struct LayerDef
        {
            public int count;
            public float angleOffset, width, length, delay, lighten, swirl;
            public int order; // first sorting order; each petal takes two (fill + outline)
        }

        static readonly LayerDef[] Layers =
        {
            // Cartoon lotus: a pale outer ring and a saturated inner ring, six petals each so
            // one, two or three beam colors share them evenly.
            new() { count = 6, angleOffset = 0f,  width = 0.64f, length = 0.70f, delay = 0.00f, lighten = 0.45f, swirl = -35f, order = 18 },
            new() { count = 6, angleOffset = 30f, width = 0.52f, length = 0.48f, delay = 0.14f, lighten = 0.00f, swirl = -75f, order = 30 },
        };

        // Bud colors before any light arrives.
        // Neutral gray (no blue cast) so an unlit petal never reads as a beam color of its own.
        static readonly Color MutedFill = new(0.50f, 0.51f, 0.54f);
        static readonly Color MutedLine = new(0.28f, 0.29f, 0.32f);

        /// <summary>
        /// Before a color arrives its core slice is painted flat in that color (no glow) and its arc shows it,
        /// so players can read what the flower needs; arriving light then brightens and lights them.
        /// </summary>
        const float HintShade = 0.85f, ArcHint = 0.85f, ArcHintAlpha = 0.75f;
        const float CoreDiameter = 0.42f;

        class Petal
        {
            public Transform pivot;
            public SpriteRenderer fill, line;
            public float width, length, delay, open, openFrom, colorT, baseAngle, swirl, twist;
            public Color bloomFill, bloomLine;
            public BeamColor color;
        }

        class Arc
        {
            public BeamColor color;
            public SpriteRenderer dim, glow; // thin dim segment and the wider lit segment, cross-faded
            public float lit, target;
        }

        public BeamColor Required { get; private set; }
        public bool IsBloomed { get; private set; }
        public event Action<Crystal> BloomChanged;

        readonly List<Arc> arcs = new();
        readonly List<Petal> petals = new();
        Transform flower;
        SpriteRenderer coreGlow, coreSpark, halo;

        /// <summary>One pie slice of the center per required color; fills in when that color arrives.</summary>
        class CoreSlice
        {
            public BeamColor color;
            public SpriteRenderer fill, line;
            public Color bloomFill, bloomLine, hintFill, hintLine;
            public float t;
        }

        readonly List<CoreSlice> slices = new();
        ParticleSystem burst;

        BeamColor applied;
        Coroutine pending;
        float bloomStart, spin, drift;
        float spinFrom, spinTo, spinStart, spinDuration = 1f;

        protected override void OnSetup(PieceSpec spec)
        {
            Required = spec.color;
            if (!GetComponent<PixelSnap>()) gameObject.AddComponent<PixelSnap>(); // identical pixels in every flower

            halo = VisualFactory.Sprite(transform, "Halo", Theme.GlowSprite, Theme.glowMaterial, Color.white.WithAlpha(0f), 3, 2.25f);
            VisualFactory.SetGlow(halo, 1.3f);

            // Dark glass well so incoming beam glow never bleeds into the flower.
            VisualFactory.Sprite(transform, "Well", ProceduralArt.Disc, Theme.spriteMaterial, Theme.pieceDark, 12, ArcRadius * 2f);

            BuildArcs();

            coreGlow = VisualFactory.Sprite(transform, "CoreGlow", Theme.GlowSprite, Theme.glowMaterial, Theme.petalBloom.WithAlpha(0f), 17, 1.05f);
            VisualFactory.SetGlow(coreGlow, 1.5f);

            flower = new GameObject("Flower").transform;
            flower.SetParent(transform, false);
            for (int li = 0; li < Layers.Length; li++)
            {
                for (int i = 0; i < Layers[li].count; i++)
                    petals.Add(MakePetal(Layers[li], li, i));
            }

            BuildCore();
            coreSpark = VisualFactory.Sprite(transform, "CoreSpark", Theme.GlowSprite, Theme.glowMaterial, Color.white.WithAlpha(0f), 42, 0.3f); // under the center slices so their colors stay readable
            VisualFactory.SetGlow(coreSpark, 2.6f);

            ApplyVisuals(0f);

            if (spec.iced) ice = IceVisual.Build(transform, Theme, (spec.cell.x * 0.37f + spec.cell.y * 0.61f) % 1f);
        }

        IceVisual ice;
        bool thawed;

        /// <summary>Still frozen: stops light like a stone and cannot bloom until a rocket breaks the ice.</summary>
        public bool Iced => ice && !thawed;

        public IceVisual Ice => ice;

        /// <summary>A rocket coming from direction <paramref name="from"/> breaks the ice.</summary>
        public void Thaw(Vector2 from)
        {
            if (!Iced) return;
            thawed = true;
            ice.Shatter(from);
            Board.RecomputeBeams();
        }

        Petal MakePetal(LayerDef layer, int layerIndex, int index)
        {
            // Petals take the colors of the beams that feed this crystal, cycling around the flower.
            var colors = new List<BeamColor>();
            foreach (var c in BeamColorUtil.All)
                if ((Required & c) != 0) colors.Add(c);
            BeamColor petalColor = colors.Count == 0 ? BeamColor.None : colors[(index + layerIndex) % colors.Count];
            Color baseColor = petalColor == BeamColor.None ? Theme.petalBloom : Theme.GetPetalColor(petalColor);

            var pivotT = new GameObject("Petal").transform;
            pivotT.SetParent(flower, false);
            float baseAngle = layer.angleOffset + index * (360f / layer.count);
            pivotT.localRotation = Quaternion.Euler(0f, 0f, baseAngle);

            var p = new Petal
            {
                pivot = pivotT,
                width = layer.width,
                length = layer.length,
                delay = layer.delay + index * PetalStagger,
                baseAngle = baseAngle,
                swirl = layer.swirl,
                bloomFill = Color.Lerp(baseColor, Color.white, layer.lighten),
                bloomLine = Outline(baseColor),
                color = petalColor,
                // Each petal sits on its own pair of orders so overlaps read like stacked paper cut-outs.
                // Drawn at its true size (layer width is the old stretch factor of a 0.5-unit-wide petal).
                fill = VisualFactory.Sprite(pivotT, "Fill", ProceduralArt.LotusPetal(layer.width * 0.5f, layer.length, false), Theme.spriteMaterial, MutedFill, layer.order + index * 2),
                line = VisualFactory.Sprite(pivotT, "Line", ProceduralArt.LotusPetal(layer.width * 0.5f, layer.length, true), Theme.spriteMaterial, MutedLine, layer.order + index * 2 + 1)
            };
            return p;
        }

        void BuildCore()
        {
            var colors = new List<BeamColor>();
            foreach (var c in BeamColorUtil.All)
                if ((Required & c) != 0) colors.Add(c);
            if (colors.Count == 0) colors.Add(BeamColor.None);

            int n = colors.Count;
            for (int i = 0; i < n; i++)
            {
                Color beam = colors[i] == BeamColor.None ? Theme.petalBloom : Theme.GetBeamColor(colors[i]);
                Color tone = colors[i] == BeamColor.None ? beam : Theme.GetPetalColor(colors[i]);
                var s = new CoreSlice
                {
                    color = colors[i],
                    // The full petal color (as the inner petals), so the center clearly shows its color.
                    bloomFill = tone,
                    bloomLine = Outline(tone),
                    hintFill = (beam * HintShade).WithAlpha(1f),
                    hintLine = Outline(beam),
                    fill = VisualFactory.Sprite(flower, "CoreSlice_" + colors[i], ProceduralArt.SliceFill(n), Theme.spriteMaterial, MutedFill, 43, CoreDiameter),
                    line = VisualFactory.Sprite(flower, "CoreSliceLine_" + colors[i], ProceduralArt.SliceLine(n), Theme.spriteMaterial, MutedLine, 44, CoreDiameter)
                };
                float angle = 90f + i * 360f / n;
                s.fill.transform.localRotation = s.line.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
                slices.Add(s);
            }
        }

        /// <summary>
        /// Cartoon outline of a flower part in color <paramref name="c"/>: the usual richer ink tone, at one shared
        /// darkness for every color, so each shape shows the same crisp edge and size (see BeamPalette.WithLightness).
        /// </summary>
        static Color Outline(Color c) => BeamPalette.WithLightness(Ink(c), OutlineLightness);

        const float OutlineLightness = 0.34f;

        /// <summary>Darker, richer version of a petal color for its cartoon outline (shared with the menu flower).</summary>
        public static Color Ink(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            return Color.HSVToRGB(h, Mathf.Min(1f, s * 1.35f + 0.12f), v * 0.8f);
        }

        void BuildArcs()
        {
            var colors = new List<BeamColor>();
            foreach (var c in BeamColorUtil.All)
                if ((Required & c) != 0) colors.Add(c);
            if (colors.Count == 0) colors.Add(BeamColor.None);

            int n = colors.Count;
            for (int i = 0; i < n; i++)
            {
                // Same segment layout as before: each starts at 90 + i * 360/n (+ half the gap).
                float center = 90f + i * (360f / n) + (n > 1 ? 180f / n : 0f);
                var root = new GameObject("Arc_" + colors[i]).transform;
                root.SetParent(transform, false);
                root.localRotation = Quaternion.Euler(0f, 0f, center);
                var arc = new Arc
                {
                    color = colors[i],
                    dim = VisualFactory.Sprite(root, "Dim", ProceduralArt.FlowerArc(n, false), Theme.glowMaterial, Color.clear, 15),
                    glow = VisualFactory.Sprite(root, "Lit", ProceduralArt.FlowerArc(n, true), Theme.glowMaterial, Color.clear, 16)
                };
                VisualFactory.SetGlow(arc.dim, 1f);
                // Same strength in every color, like the beams (see BeamPalette).
                VisualFactory.SetGlow(arc.glow, ArcIntensity);
                arcs.Add(arc);
                UpdateArc(arc);
            }
        }

        /// <summary>The board reports which colors reach this crystal and when the beam front arrives.</summary>
        public void SetIncoming(BeamColor mask, float delay)
        {
            BeamColor lost = applied & ~mask;
            if (lost != BeamColor.None)
            {
                applied &= ~lost;
                SpinBy(-ArriveSpin * 0.5f * BeamColorUtil.Count(lost), ArriveSpinDuration);
                Refresh();
            }

            if (pending != null)
            {
                StopCoroutine(pending);
                pending = null;
            }

            BeamColor gained = mask & ~applied;
            if (gained != BeamColor.None)
                pending = StartCoroutine(ApplyAfter(gained, delay));
        }

        IEnumerator ApplyAfter(BeamColor gained, float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            pending = null;
            applied |= gained;
            foreach (var c in BeamColorUtil.All)
            {
                if ((gained & c) == 0) continue;
                AudioManager.Instance?.PlayArrive();
                if (!burst) burst = CreateBurst();
                VisualFactory.Emit(burst, transform.position, BeamPalette.Of(Theme.GetBeamColor(c)), 8);
            }
            Tweener.Ripple(Board, Theme, transform.position, BeamPalette.Of(Theme.Mix(gained)).WithAlpha(0.5f), 0.9f, 1.4f, 0.55f, 1.8f);
            SpinBy(ArriveSpin * BeamColorUtil.Count(gained), ArriveSpinDuration);
            Refresh();
        }

        /// <summary>Turns the flower by an extra amount, starting fast and easing out.</summary>
        void SpinBy(float degrees, float duration)
        {
            spinFrom = spin;
            spinTo += degrees;
            spinStart = Time.time;
            spinDuration = duration;
        }

        bool Satisfied => Required == BeamColor.None ? applied != BeamColor.None : (applied & Required) == Required;

        void Refresh()
        {
            foreach (var arc in arcs)
                arc.target = arc.color == BeamColor.None ? (applied != BeamColor.None ? 1f : 0f) : ((applied & arc.color) != 0 ? 1f : 0f);

            bool s = Satisfied;
            if (s == IsBloomed) return;
            IsBloomed = s;
            if (s)
            {
                bloomStart = Time.time;
                foreach (var p in petals) p.openFrom = p.open;
                SpinBy(BloomSpin, BloomSpinDuration);
                OnBloom();
            }
            BloomChanged?.Invoke(this);
        }

        void OnBloom()
        {
            AudioManager.Instance?.PlayBloom();
            BeamColor mask = Required == BeamColor.None ? applied : Required;
            Color mix = BeamPalette.Of(Theme.Mix(mask));
            Tweener.Ripple(Board, Theme, transform.position, mix.WithAlpha(0.7f), 0.6f, 2.2f, 1.3f, 2f); // rings stay within the bloom halo
            // Both rings and the extra sparks follow the beam colors, so a white flower blooms all in white.
            Tweener.Ripple(Board, Theme, transform.position, mix.WithAlpha(0.55f), 0.5f, 1.7f, 1.0f, 2f);

            if (!burst) burst = CreateBurst();
            foreach (var c in BeamColorUtil.All)
                if ((mask & c) != 0) VisualFactory.Emit(burst, transform.position, BeamPalette.Of(Theme.GetBeamColor(c)), 16);
            VisualFactory.Emit(burst, transform.position, mix, 18);
        }

        void Update()
        {
            float dt = Time.deltaTime;

            float litFraction = 0f;
            foreach (var arc in arcs)
            {
                if (!Mathf.Approximately(arc.lit, arc.target))
                {
                    arc.lit = Mathf.MoveTowards(arc.lit, arc.target, dt / 0.35f);
                    UpdateArc(arc);
                }
                litFraction += arc.lit;
            }
            litFraction /= Mathf.Max(1, arcs.Count);

            float bloomAmount = 0f;
            foreach (var p in petals)
            {
                if (IsBloomed)
                {
                    float t = (Time.time - bloomStart - p.delay) / PetalOpenDuration;
                    // Start from whatever partial opening the bud already had.
                    p.open = Mathf.LerpUnclamped(p.openFrom, 1f, Ease.OutElastic(Mathf.Clamp01(t)));
                    p.colorT = Mathf.Max(p.colorT, Ease.InOutSine(Mathf.Clamp01(t * 1.6f)));
                    // Inner layers trail behind and unwind into place: a spiral unfolding.
                    float tw = Mathf.Clamp01((Time.time - bloomStart) / (BloomSpinDuration + p.delay));
                    p.twist = p.swirl * (1f - Ease.OutCubic(tw));
                }
                else
                {
                    // Unbloomed: petals of an arriving color lift and take on a hint of it.
                    bool fed = p.color == BeamColor.None ? applied != BeamColor.None : (applied & p.color) != 0;
                    p.open = Mathf.MoveTowards(p.open, fed ? 0.3f : 0.04f, dt / 0.45f);
                    p.colorT = Mathf.MoveTowards(p.colorT, fed ? 0.4f : 0f, dt / 0.45f);
                    p.twist = Mathf.MoveTowards(p.twist, 0f, dt * 90f);
                }
                bloomAmount += p.colorT;
            }
            bloomAmount /= Mathf.Max(1, petals.Count);

            float st = Mathf.Clamp01((Time.time - spinStart) / Mathf.Max(0.01f, spinDuration));
            spin = Mathf.LerpUnclamped(spinFrom, spinTo, Ease.OutCubic(st));
            if (IsBloomed) drift += dt * 5f * bloomAmount;
            // Pre-bloom color hints should not light the core like a real bloom.
            ApplyVisuals(IsBloomed ? bloomAmount : bloomAmount * 0.25f, litFraction);
        }

        const float ArcIntensity = 1f;

        void UpdateArc(Arc arc)
        {
            Color beam = BeamPalette.Of(arc.color == BeamColor.None ? Theme.petalBloom : Theme.GetBeamColor(arc.color));
            // Same light color and strength in every color, so the ring (and its pre-bloom hint) look alike.
            arc.dim.color = Color.Lerp(Theme.arcDim, beam, ArcHint).WithAlpha(ArcHintAlpha * (1f - arc.lit));
            arc.glow.color = beam.WithAlpha(arc.lit);
        }

        void ApplyVisuals(float bloom, float litFraction = 0f)
        {
            flower.localRotation = Quaternion.Euler(0f, 0f, spin + drift);
            // Deliberately no idle "breathing" (scale or glow pulse): resizing the thin cartoon
            // outlines every frame made their edges shimmer, and the glow pulse was barely visible.

            float openSum = 0f;
            foreach (var p in petals)
            {
                openSum += p.open;
                // Closed bud: short and narrow. Open: full size (elastic overshoot allowed).
                // Uniform scale only, so the outline keeps one even thickness while the petal opens.
                p.pivot.localScale = Vector3.one * Mathf.LerpUnclamped(0.62f, 1f, p.open);
                p.pivot.localRotation = Quaternion.Euler(0f, 0f, p.baseAngle + p.twist);

                p.fill.color = Color.Lerp(MutedFill, p.bloomFill, p.colorT);
                p.line.color = Color.Lerp(MutedLine, p.bloomLine, p.colorT);
            }

            // The center grows with the petals (same curve), so a closed bud keeps the opened flower's proportions.
            float coreScale = CoreDiameter * Mathf.LerpUnclamped(0.62f, 1f, petals.Count > 0 ? openSum / petals.Count : 1f);
            foreach (var s in slices)
            {
                s.fill.transform.localScale = s.line.transform.localScale = Vector3.one * coreScale;
                // Arrived colors fill their slice (fully once the flower blooms); missing ones stay gray.
                bool fed = s.color == BeamColor.None ? applied != BeamColor.None : (applied & s.color) != 0;
                float target = IsBloomed ? 1f : fed ? 0.8f : 0f;
                s.t = Mathf.MoveTowards(s.t, target, Time.deltaTime / 0.35f);
                s.fill.color = Color.Lerp(s.hintFill, s.bloomFill, s.t);
                s.line.color = Color.Lerp(s.hintLine, s.bloomLine, s.t);
            }
            // Before the bloom the glow only shows colors that have actually arrived.
            BeamColor glowMask = IsBloomed || applied == BeamColor.None ? Required : applied;
            Color coreGlowColor = BeamPalette.Of(Color.Lerp(Theme.Mix(glowMask), Color.white, 0.3f));
            coreGlow.color = coreGlowColor.WithAlpha(Mathf.Lerp(0.10f * litFraction, 0.6f, bloom));
            coreSpark.color = Color.white.WithAlpha(0.35f * bloom);

            BeamColor haloMask = applied == BeamColor.None ? Required : applied;
            Color haloColor = BeamPalette.Of(Theme.Mix(haloMask));
            halo.color = haloColor.WithAlpha(Mathf.Lerp(0.10f * litFraction, 0.32f, bloom));

        }

        ParticleSystem CreateBurst() =>
            VisualFactory.CreateBurst(transform, Theme, 46, 0.5f, 2.4f, 0.05f, 0.14f, 1.0f, 1.9f, 2.4f);
    }
}
