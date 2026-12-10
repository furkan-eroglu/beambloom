using System.Collections.Generic;
using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// The main menu's hero: the game's own lotus (dark glass well, light ring, two layers of six
    /// cartoon petals, round core) in white, plus a tiny solved puzzle around it. On show a single
    /// beam leaves a light source, bounces off two mirrors, reaches the ring and the flower blooms
    /// with the same spin as in a level.
    /// </summary>
    public class MenuFlower : MonoBehaviour
    {
        // Same geometry as Crystal (in cell units); the flower is scaled up for the menu.
        const float ArcRadius = 0.56f;
        const float OuterLength = 0.70f;
        const float CoreDiameter = 0.34f;
        const float PetalOpenDuration = 0.95f;
        const float PetalStagger = 0.045f;
        const float BloomSpin = 360f;
        const float BloomSpinDuration = 1.15f;

        // Story timing (seconds after Open).
        const float BeamDelay = 0.35f;
        const float BeamSpeed = 11f; // world units per second
        const float SourceFade = 0.2f; // glow fade-in from the source center (its well radius is 0.21)
        const float BloomPause = 0.15f;

        /// <summary>Mirror / source size relative to a gameplay cell.</summary>
        public const float PieceScale = 1.45f;

        struct LayerDef
        {
            public int count;
            public float angleOffset, width, length, delay, swirl;
            public int order;
            public Color fill, line;
        }

        class Petal
        {
            public Transform pivot;
            public SpriteRenderer fill, line;
            public float width, length, delay, baseAngle, swirl;
            public Color bloomFill, bloomLine;
        }

        class Ripple
        {
            public SpriteRenderer r;
            public float start, duration, from, to, alpha;
        }

        static readonly Color MutedFill = new(0.50f, 0.51f, 0.54f);
        static readonly Color MutedLine = new(0.28f, 0.29f, 0.32f);
        // Soft, slightly cool whites: white but not glaring against the night background.
        // The bloomed white flower's tones, derived exactly like the in-game white flower (see Crystal):
        // outer petals lighter, inner petals the pearl tone, outlines its ink, core halfway to white.
        Color PetalInner, PetalOuter, CoreColor, LineSlate;
        static readonly Color LightWhite = new(0.86f, 0.92f, 1f);

        Theme theme;
        Transform flower, rays, rig;
        readonly List<Petal> petals = new();
        readonly List<SpriteRenderer> rayRenderers = new();
        readonly List<Ripple> ripples = new();
        readonly List<SpriteRenderer> rigSprites = new();
        readonly List<Color> rigColors = new();
        readonly List<Vector3> path = new();
        Transform source, mirrorA, mirrorB;
        LineRenderer beamCore;
        BeamStrip beamGlow;
        readonly List<SpriteRenderer> contacts = new(); // mirror A, mirror B glass light
        SpriteRenderer halo, coreFill, coreLine, coreGlow, well;
        ParticleSystem motes, burst;

        float openStart = -100f, visibility = 1f, flash, scale = 1f, pathLength = 1f;
        float spin, spinFrom, spinTo, spinStart = -100f, drift, bloomAt = 10f;
        bool bloomed;

        public void Build(Theme t)
        {
            theme = t;
            PetalInner = theme.whitePetal;
            PetalOuter = Color.Lerp(theme.whitePetal, Color.white, 0.45f);
            CoreColor = Color.Lerp(theme.whitePetal, Color.white, 0.5f);
            LineSlate = Crystal.Ink(theme.whitePetal);

            halo = VisualFactory.Sprite(transform, "Halo", theme.GlowSprite, theme.glowMaterial, LightWhite.WithAlpha(0f), -58, 4.0f);
            VisualFactory.SetGlow(halo, 1.0f);

            rays = new GameObject("Rays").transform;
            rays.SetParent(transform, false);
            const int rayCount = 12;
            for (int i = 0; i < rayCount; i++)
            {
                var ray = VisualFactory.Sprite(rays, "Ray", MenuArt.Ray, theme.glowMaterial, LightWhite.WithAlpha(0f), -56);
                ray.transform.localRotation = Quaternion.Euler(0f, 0f, i * 360f / rayCount);
                ray.transform.localScale = new Vector3(i % 2 == 0 ? 1.5f : 1.0f, i % 2 == 0 ? 1.8f : 1.3f, 1f);
                VisualFactory.SetGlow(ray, 1.0f);
                rayRenderers.Add(ray);
            }

            well = VisualFactory.Sprite(transform, "Well", ProceduralArt.Disc, theme.spriteMaterial, theme.pieceDark, -50, ArcRadius * 2f);
            BuildRing();

            coreGlow = VisualFactory.Sprite(transform, "CoreGlow", theme.GlowSprite, theme.glowMaterial, Color.white.WithAlpha(0f), -45, 0.9f);
            VisualFactory.SetGlow(coreGlow, 1.2f);

            flower = new GameObject("Flower").transform;
            flower.SetParent(transform, false);
            LayerDef[] layers =
            {
                new() { count = 6, angleOffset = 0f,  width = 0.64f, length = OuterLength, delay = 0.00f, swirl = -35f, order = -40, fill = PetalOuter, line = LineSlate },
                new() { count = 6, angleOffset = 30f, width = 0.52f, length = 0.48f, delay = 0.14f, swirl = -75f, order = -28, fill = PetalInner, line = LineSlate },
            };
            foreach (var layer in layers)
            {
                for (int i = 0; i < layer.count; i++)
                {
                    var pivot = new GameObject("Petal").transform;
                    pivot.SetParent(flower, false);
                    float angle = layer.angleOffset + i * 360f / layer.count;
                    pivot.localRotation = Quaternion.Euler(0f, 0f, angle);
                    petals.Add(new Petal
                    {
                        pivot = pivot,
                        width = layer.width,
                        length = layer.length,
                        delay = layer.delay + i * PetalStagger,
                        baseAngle = angle,
                        swirl = layer.swirl,
                        bloomFill = layer.fill,
                        bloomLine = layer.line,
                        fill = VisualFactory.Sprite(pivot, "Fill", ProceduralArt.LotusPetal(layer.width * 0.5f, layer.length, false), theme.spriteMaterial, MutedFill, layer.order + i * 2),
                        line = VisualFactory.Sprite(pivot, "Line", ProceduralArt.LotusPetal(layer.width * 0.5f, layer.length, true), theme.spriteMaterial, MutedLine, layer.order + i * 2 + 1)
                    });
                }
            }

            coreFill = VisualFactory.Sprite(flower, "Core", ProceduralArt.SliceFill(1), theme.spriteMaterial, MutedFill, -14, CoreDiameter);
            coreLine = VisualFactory.Sprite(flower, "CoreLine", ProceduralArt.SliceLine(1), theme.spriteMaterial, MutedLine, -13, CoreDiameter);

            BuildRig();

            motes = CreateMotes();
            burst = VisualFactory.CreateBurst(transform, theme, 30, 1.0f, 3.0f, 0.05f, 0.13f, 1.0f, 2.0f, 2.2f);
            Apply();
        }

        SpriteRenderer ring;

        void BuildRing()
        {
            // A single full ring (one beam feeds this flower). The band sits at 92% of the sprite
            // radius, so size the sprite so the band lands on ArcRadius.
            ring = VisualFactory.Sprite(transform, "Ring", MenuArt.LightRing, theme.glowMaterial, theme.arcDim, -48, ArcRadius * 2f / 0.92f);
        }

        /// <summary>Light source + two mirrors, drawn like the gameplay pieces. Lives unscaled beside the flower.</summary>
        void BuildRig()
        {
            rig = new GameObject("PuzzleRig").transform;
            rig.SetParent(transform.parent, false);

            // Light source: built by the gameplay LightSource itself (same code, same look), in the
            // menu's white light, facing right toward the first mirror.
            source = new GameObject("Source").transform;
            source.SetParent(rig, false);
            source.localScale = Vector3.one * PieceScale;
            foreach (var sr in LightSource.BuildVisual(source, theme, LightWhite, 0f, -44))
            {
                rigSprites.Add(sr);
                rigColors.Add(sr.color);
            }

            mirrorA = BuildMirror("MirrorA");
            mirrorB = BuildMirror("MirrorB");

            // Same wide-layer strip as the gameplay beam: cut along each mirror line.
            // Under the dark well (-50): like in the game, the glow runs on to the flower center and the
            // well hides that part, so it ends exactly on the ring edge at full strength.
            beamGlow = new BeamStrip(rig, "BeamGlow", theme.glowMaterial, 0.42f * PieceScale * 0.75f, LightWhite.WithAlpha(0.35f), -51);
            VisualFactory.SetGlow(beamGlow.Renderer, 1.2f, ProceduralArt.BeamProfile, 0.1f);
            beamCore = BeamLine("BeamCore", -45, 2.2f);
        }

        Transform BuildMirror(string name)
        {
            var root = new GameObject(name).transform;
            root.SetParent(rig, false);
            root.localScale = Vector3.one * PieceScale;
            var pivot = new GameObject("Pivot").transform;
            pivot.SetParent(root, false);
            var parts = Mirror.BuildVisual(root, pivot, theme, 1f, -35, -52); // shade under the beam glow (-51)
            contacts.Add(parts.contact);
            foreach (var sr in parts.all)
            {
                rigSprites.Add(sr);
                rigColors.Add(sr.color);
            }
            return root;
        }

        SpriteRenderer RigSprite(Transform parent, string name, Sprite sprite, Material material, Color color, int order, float size, float glow = 0f)
        {
            var sr = VisualFactory.Sprite(parent, name, sprite, material, color, order, size);
            if (glow > 0f) VisualFactory.SetGlow(sr, glow);
            rigSprites.Add(sr);
            rigColors.Add(color);
            return sr;
        }

        LineRenderer BeamLine(string name, int order, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(rig, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.sharedMaterial = theme.glowMaterial;
            lr.numCapVertices = 24;
            lr.numCornerVertices = 12;
            lr.textureMode = LineTextureMode.Stretch;
            lr.alignment = LineAlignment.TransformZ;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.sortingOrder = order;
            lr.positionCount = 0;
            VisualFactory.SetGlow(lr, intensity, ProceduralArt.BeamProfile, 0.1f);
            return lr;
        }

        /// <summary>
        /// Places the flower (world center, outer petal reach) and the puzzle: the source sits at
        /// sourcePos and shoots right, mirror A turns the beam down, mirror B turns it left into the ring.
        /// </summary>
        public void SetLayout(Vector3 center, float radius, Vector3 sourcePos, float mirrorX)
        {
            transform.position = center;
            scale = radius / OuterLength;
            transform.localScale = Vector3.one * scale;

            source.position = sourcePos;
            mirrorA.position = new Vector3(mirrorX, sourcePos.y, 0f);
            mirrorB.position = new Vector3(mirrorX, center.y, 0f);
            // "\" sends a rightward beam down; "/" sends a downward beam left.
            mirrorA.GetChild(0).localRotation = Quaternion.Euler(0f, 0f, -45f);
            mirrorB.GetChild(0).localRotation = Quaternion.Euler(0f, 0f, 45f);

            path.Clear();
            path.Add(sourcePos);
            path.Add(mirrorA.position);
            path.Add(mirrorB.position);
            path.Add(new Vector3(center.x + ArcRadius * scale, center.y, 0f));
            pathLength = 0f;
            for (int i = 1; i < path.Count; i++) pathLength += Vector3.Distance(path[i - 1], path[i]);
            bloomAt = BeamDelay + pathLength / BeamSpeed + BloomPause;
        }

        public void Open()
        {
            openStart = Time.time;
            bloomed = false;
            spin = spinFrom = spinTo = 0f;
            drift = 0f;
        }

        /// <summary>Shows the flower already lit and bloomed, without the intro (or its sound).</summary>
        public void ShowOpened()
        {
            openStart = Time.time - bloomAt - 30f;
            bloomed = true;
            spinFrom = spinTo = spin;
            spinStart = -1000f;
        }

        /// <summary>A soft pulse + spark burst (on Play).</summary>
        public void Celebrate()
        {
            flash = 1f;
            VisualFactory.Emit(burst, transform.position, Color.white, 18);
            AddRipple(0.9f, 2.4f, 0.9f, 0.35f);
        }

        public void SetVisibility(float a) => visibility = a;

        public void SetMotesVisible(bool on)
        {
            if (on) motes.Play();
            else motes.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        void OnDisable()
        {
            // Never leave a half-finished ripple behind when the menu closes.
            foreach (var r in ripples)
                if (r.r) Destroy(r.r.gameObject);
            ripples.Clear();
            if (rig) rig.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            if (rig) rig.gameObject.SetActive(true);
        }

        void AddRipple(float from, float to, float duration, float alpha)
        {
            // Child of the flower (in flower units), so it hides together with the menu.
            var sr = VisualFactory.Sprite(transform, "Ripple", ProceduralArt.Ring, theme.glowMaterial, LightWhite.WithAlpha(alpha), -60, from);
            VisualFactory.SetGlow(sr, 1.3f);
            ripples.Add(new Ripple { r = sr, start = Time.time, duration = duration, from = from, to = to, alpha = alpha });
        }

        void Update()
        {
            float since = Time.time - openStart;
            if (!bloomed && since >= bloomAt)
            {
                bloomed = true;
                spinFrom = spin;
                spinTo = spin + BloomSpin;
                spinStart = Time.time;
                AudioManager.Instance?.PlayBloom();
                VisualFactory.Emit(burst, transform.position, Color.white, 14);
                AddRipple(0.8f, 2.8f, 1.2f, 0.3f);
            }
            float st = Mathf.Clamp01((Time.time - spinStart) / BloomSpinDuration);
            spin = Mathf.LerpUnclamped(spinFrom, spinTo, Ease.OutCubic(st));
            if (bloomed) drift += Time.deltaTime * 5f;
            rays.localRotation = Quaternion.Euler(0f, 0f, -Time.time * 4f);
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 1.4f);

            for (int i = ripples.Count - 1; i >= 0; i--)
            {
                var r = ripples[i];
                float k = (Time.time - r.start) / r.duration;
                if (k >= 1f || !r.r)
                {
                    if (r.r) Destroy(r.r.gameObject);
                    ripples.RemoveAt(i);
                    continue;
                }
                r.r.transform.localScale = Vector3.one * Mathf.Lerp(r.from, r.to, Ease.OutCubic(k));
                r.r.color = LightWhite.WithAlpha(r.alpha * (1f - k) * visibility);
            }

            Apply();
        }

        void Apply()
        {
            float t = Time.time;
            float since = t - openStart;
            float v = visibility;
            float sinceBloom = since - bloomAt;
            float bloom = Mathf.Clamp01(sinceBloom / 1.0f);

            for (int i = 0; i < rigSprites.Count; i++)
                rigSprites[i].color = rigColors[i].WithAlpha(rigColors[i].a * v);

            // The beam front travels along the path: source → mirror A → mirror B → ring.
            float travelled = Mathf.Max(0f, (since - BeamDelay) * BeamSpeed);
            UpdateBeam(Mathf.Min(travelled, pathLength), v);
            float lit = travelled >= pathLength ? Mathf.Clamp01((travelled - pathLength) / (BeamSpeed * 0.25f)) : 0f;

            Color rc = Color.Lerp(theme.arcDim, LightWhite, lit);
            rc.a = Mathf.Lerp(0.6f, 0.95f, lit) * v;
            ring.color = rc;
            VisualFactory.SetGlow(ring, Mathf.Lerp(1f, 1.4f, lit));

            flower.localRotation = Quaternion.Euler(0f, 0f, spin + drift);
            foreach (var p in petals)
            {
                float open, colorT, twist;
                if (bloomed)
                {
                    float k = Mathf.Clamp01((sinceBloom - p.delay) / PetalOpenDuration);
                    open = Mathf.LerpUnclamped(0.3f, 1f, Ease.OutElastic(k));
                    colorT = Ease.InOutSine(Mathf.Clamp01(k * 1.6f));
                    float tw = Mathf.Clamp01(sinceBloom / (BloomSpinDuration + p.delay));
                    twist = p.swirl * (1f - Ease.OutCubic(tw));
                }
                else
                {
                    open = Mathf.Lerp(0.04f, 0.3f, lit);
                    colorT = 0.4f * lit;
                    twist = 0f;
                }
                p.pivot.localScale = Vector3.one * Mathf.LerpUnclamped(0.62f, 1f, open); // uniform: even outline
                p.pivot.localRotation = Quaternion.Euler(0f, 0f, p.baseAngle + twist);
                p.fill.color = Color.Lerp(MutedFill, p.bloomFill, colorT).WithAlpha(v);
                p.line.color = Color.Lerp(MutedLine, p.bloomLine, colorT).WithAlpha(v);
            }

            float coreT = bloomed ? Mathf.Clamp01(sinceBloom / 0.5f) : 0.6f * lit;
            coreFill.color = Color.Lerp(MutedFill, CoreColor, coreT).WithAlpha(v);
            coreLine.color = Color.Lerp(MutedLine, LineSlate, coreT).WithAlpha(v);
            well.color = theme.pieceDark.WithAlpha(v);

            float pulse = 0.9f + 0.1f * Mathf.Sin(t * 1.1f);
            coreGlow.color = Color.white.WithAlpha((Mathf.Lerp(0.05f * lit, 0.18f, bloom) + flash * 0.2f) * v);
            halo.color = LightWhite.WithAlpha((Mathf.Lerp(0.03f * lit, 0.09f, bloom) * pulse + flash * 0.15f) * v);
            for (int i = 0; i < rayRenderers.Count; i++)
            {
                float tw = 0.6f + 0.4f * Mathf.Sin(t * 0.6f + i * 1.7f);
                rayRenderers[i].color = LightWhite.WithAlpha(0.06f * tw * bloom * v);
            }
        }

        /// <summary>Draws the beam along the path up to a travelled distance.</summary>
        void UpdateBeam(float distance, float v)
        {
            bool on = distance > 0.001f && v > 0f && path.Count > 1;
            beamGlow.Enabled = beamCore.enabled = on;

            // Mirror glass lights up as the beam front reaches it (same contact light as in the game).
            float reach = 0f;
            for (int i = 0; i < contacts.Count && i + 1 < path.Count; i++)
            {
                reach += Vector3.Distance(path[i], path[i + 1]);
                float k = on ? Mathf.Clamp01((distance - reach) / (BeamSpeed * 0.12f)) : 0f;
                contacts[i].color = Mirror.ContactTint(LightWhite).WithAlpha(k * (2f - k) * 0.85f * v);
            }
            if (!on) return;

            var pts = new List<Vector3> { path[0] };
            float left = distance;
            for (int i = 1; i < path.Count && left > 0f; i++)
            {
                float seg = Vector3.Distance(path[i - 1], path[i]);
                if (left >= seg)
                {
                    pts.Add(path[i]);
                    left -= seg;
                }
                else
                {
                    pts.Add(Vector3.Lerp(path[i - 1], path[i], left / seg));
                    left = 0f;
                }
            }
            var arr = pts.ToArray();
            beamCore.positionCount = arr.Length;
            beamCore.SetPositions(arr);
            beamGlow.Color = LightWhite.WithAlpha(0.35f * v);
            bool arrived = distance >= pathLength - 0.0001f;
            if (arrived) arr[arr.Length - 1] = transform.position; // on to the flower center (hidden by the well)
            // Starts at the source center under its dark well and is at full strength by the well's edge,
            // so the beam leaves the source at its normal width.
            beamGlow.Build(arr, arr.Length, SourceFade * PieceScale, arrived ? 0f : 0.15f * PieceScale);
            beamCore.widthMultiplier = 0.065f * PieceScale;
            beamCore.startColor = beamCore.endColor = LightWhite.WithAlpha(0.9f * v);
        }

        ParticleSystem CreateMotes()
        {
            var go = new GameObject("Motes");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.10f);
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(LightWhite, 0.5f), new GradientColorKey(theme.cyan, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(grad) { mode = ParticleSystemGradientMode.RandomColor };
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 30;
            main.scalingMode = ParticleSystemScalingMode.Shape; // follow the flower size, keep mote size

            var emission = ps.emission;
            emission.rateOverTime = 4f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = OuterLength * 1.1f;
            shape.radiusThickness = 0.6f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);
            vel.y = new ParticleSystem.MinMaxCurve(0.10f, 0.30f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.1f;
            noise.frequency = 0.4f;
            noise.scrollSpeed = 0.2f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.7f, 0.15f), new GradientAlphaKey(0.35f, 0.5f), new GradientAlphaKey(0.6f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = theme.glowMaterial;
            r.sortingOrder = 20;
            VisualFactory.SetGlow(r, 1.8f, theme.GlowSprite.texture);
            ps.Play();
            return ps;
        }
    }
}
