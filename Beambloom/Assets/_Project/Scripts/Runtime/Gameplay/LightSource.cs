using System.Collections.Generic;
using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// Single-color light emitter: a dark glass well with a calm, steady HDR ring and luminous core.
    /// A brighter, thicker arc on the ring faces the emission direction so the player can read
    /// where the light is heading at a glance.
    /// </summary>
    public class LightSource : Piece
    {
        public Dir Direction { get; private set; }
        public BeamColor Color { get; private set; }

        /// <summary>Contact lights per arrival side (index = Dir), created on first use.</summary>
        readonly SpriteRenderer[] contactLights = new SpriteRenderer[4];
        readonly float[] contactLevels = new float[4];
        readonly UnityEngine.Color[] contactColors = new UnityEngine.Color[4];
        readonly List<(int side, UnityEngine.Color color, float at)> contacts = new();
        const float ContactFadeIn = 0.12f, ContactFadeOut = 0.22f;

        /// <summary>Forgets all beam contacts (call before re-tracing the beams).</summary>
        public void ClearContacts() => contacts.Clear();

        /// <summary>
        /// A beam of <paramref name="color"/> traveling in <paramref name="beamDir"/> will stop on this
        /// source in <paramref name="delay"/> seconds; its ring lights up on that side, like a mirror's glass.
        /// </summary>
        public void AddContact(UnityEngine.Color color, float delay, Dir beamDir)
        {
            int side = (int)Opposite(beamDir);
            if (!contactLights[side])
            {
                var sr = VisualFactory.Sprite(transform, "Contact" + (Dir)side, ProceduralArt.SourceContact, Theme.glowMaterial,
                    UnityEngine.Color.white.WithAlpha(0f), 4 + 11, 1f);
                VisualFactory.SetGlow(sr, Mirror.ContactIntensity);
                sr.transform.localRotation = Quaternion.Euler(0f, 0f, Facing((Dir)side));
                contactLights[side] = sr;
            }
            contacts.Add((side, color, Time.time + delay));
        }

        static Dir Opposite(Dir d) => d switch
        {
            Dir.Right => Dir.Left,
            Dir.Left => Dir.Right,
            Dir.Up => Dir.Down,
            _ => Dir.Up
        };

        static float Facing(Dir d) => d switch
        {
            Dir.Right => 0f,
            Dir.Up => 90f,
            Dir.Left => 180f,
            _ => 270f
        };

        void Update()
        {
            for (int side = 0; side < 4; side++)
            {
                var sr = contactLights[side];
                if (!sr) continue;
                bool lit = false;
                UnityEngine.Color mix = UnityEngine.Color.black;
                foreach (var c in contacts)
                {
                    if (c.side != side || Time.time < c.at) continue;
                    lit = true;
                    mix = new UnityEngine.Color(Mathf.Max(mix.r, c.color.r), Mathf.Max(mix.g, c.color.g), Mathf.Max(mix.b, c.color.b));
                }
                if (lit) contactColors[side] = Mirror.ContactTint(mix);
                float k = contactLevels[side] = Mathf.MoveTowards(contactLevels[side], lit ? 1f : 0f,
                    Time.deltaTime / (lit ? ContactFadeIn : ContactFadeOut));
                sr.color = contactColors[side].WithAlpha(k * (2f - k) * 0.85f);
            }
        }

        protected override void OnSetup(PieceSpec spec)
        {
            Direction = spec.direction;
            Color = BeamColorUtil.First(spec.color);
            if (Color == BeamColor.None) Color = BeamColor.Yellow;
            var tint = Theme.GetBeamColor(Color);

            BuildVisual(transform, Theme, tint, Facing(Direction), 4);
        }

        /// <summary>
        /// Builds the light source's look under <paramref name="parent"/>: halo, dark well, inner glow,
        /// thin ring, HDR core and the bright arc facing <paramref name="facing"/> (degrees, 0 = right).
        /// Shared by the gameplay piece and the main menu, so both always look identical.
        /// Sorting orders start at <paramref name="orderBase"/>. Returns the created renderers.
        /// </summary>
        public static List<SpriteRenderer> BuildVisual(Transform parent, Theme theme, UnityEngine.Color tint, float facing, int orderBase)
        {
            var list = new List<SpriteRenderer>();
            // Centered on a screen pixel, so every light source renders pixel for pixel the same (see PixelSnap).
            if (!parent.GetComponent<PixelSnap>()) parent.gameObject.AddComponent<PixelSnap>();
            SpriteRenderer Add(string name, Sprite sprite, Material material, UnityEngine.Color color, int order, float scale, float glow = 0f)
            {
                var sr = VisualFactory.Sprite(parent, name, sprite, material, color, orderBase + order, scale);
                if (glow > 0f) VisualFactory.SetGlow(sr, glow);
                list.Add(sr);
                return sr;
            }

            // Built the same way in every color, like the beam (see BeamPalette): the core dot and the arc are crisp,
            // plain white shapes (no HDR boost, which clipped them into blocky blobs and merged the white source's
            // arc with its ring), and the soft glow layers carry the beam's light color with the same strength.
            tint = BeamPalette.Of(tint);
            UnityEngine.Color core = UnityEngine.Color.white;

            Add("Halo", theme.GlowSprite, theme.glowMaterial, tint.WithAlpha(0.28f), 0, 1.1f, 1.2f);
            Add("Well", theme.SourceSprite, theme.spriteMaterial, theme.pieceDark, 6, 0.42f);
            Add("InnerGlow", theme.GlowSprite, theme.glowMaterial, tint.WithAlpha(0.5f), 7, 0.36f, 1.4f);
            // Thin ring + bright arc share one pixel space, so they are exactly concentric.
            Add("Ring", ProceduralArt.SourceRing, theme.glowMaterial, tint.WithAlpha(0.55f), 8, 1f, 1.6f);
            Add("Core", theme.CircleSprite, theme.spriteMaterial, core, 9, 0.12f);
            var arc = Add("DirectionArc", ProceduralArt.SourceArc, theme.spriteMaterial, core, 10, 1f);
            arc.transform.localRotation = Quaternion.Euler(0f, 0f, facing);
            return list;
        }
    }
}
