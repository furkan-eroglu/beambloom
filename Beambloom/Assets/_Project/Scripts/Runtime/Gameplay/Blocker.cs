using System.Collections.Generic;
using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// Opaque dark stone that stops light. Kept quiet so it never competes with the glass.
    /// The beam ends hidden under the stone; the face it hits lights up instead (like a mirror's glass),
    /// so the light never shows a hard cut against the stone's edge.
    /// </summary>
    public class Blocker : Piece
    {
        /// <summary>Contact lights per lit side (index = Dir), created on first use.</summary>
        readonly SpriteRenderer[] contactLights = new SpriteRenderer[4];
        readonly float[] contactLevels = new float[4];
        readonly Color[] contactColors = new Color[4];
        readonly List<(int side, Color color, float at)> contacts = new();
        const float ContactFadeIn = 0.12f, ContactFadeOut = 0.22f;

        protected override void OnSetup(PieceSpec spec)
        {
            VisualFactory.Sprite(transform, "Body", Theme.BlockerSprite, Theme.spriteMaterial, Theme.blocker, 10, ProceduralArt.BlockerSize);
            var rim = VisualFactory.Sprite(transform, "Rim", ProceduralArt.RoundedSquareRim, Theme.glowMaterial,
                new Color(0.72f, 0.78f, 1f, 0.62f), 11, ProceduralArt.BlockerSize);
            VisualFactory.SetGlow(rim, 0.9f);
        }

        /// <summary>Forgets all beam contacts (call before re-tracing the beams).</summary>
        public void ClearContacts() => contacts.Clear();

        /// <summary>A beam traveling in <paramref name="beamDir"/> reaches this stone in <paramref name="delay"/> seconds.</summary>
        public void AddContact(Color color, float delay, Dir beamDir)
        {
            int side = (int)DirUtil.FromVector(-beamDir.ToVector());
            if (!contactLights[side])
            {
                var sr = VisualFactory.Sprite(transform, "Contact" + (Dir)side, ProceduralArt.BlockerContact, Theme.glowMaterial,
                    Color.white.WithAlpha(0f), 12, 1f);
                VisualFactory.SetGlow(sr, Mirror.ContactIntensity);
                sr.transform.localRotation = Quaternion.Euler(0f, 0f, (Dir)side switch
                {
                    Dir.Right => 0f,
                    Dir.Up => 90f,
                    Dir.Left => 180f,
                    _ => 270f
                });
                contactLights[side] = sr;
            }
            contacts.Add((side, color, Time.time + delay));
        }

        void Update()
        {
            for (int side = 0; side < 4; side++)
            {
                var sr = contactLights[side];
                if (!sr) continue;
                bool lit = false;
                Color mix = Color.black;
                foreach (var c in contacts)
                {
                    if (c.side != side || Time.time < c.at) continue;
                    lit = true;
                    mix = new Color(Mathf.Max(mix.r, c.color.r), Mathf.Max(mix.g, c.color.g), Mathf.Max(mix.b, c.color.b));
                }
                if (lit) contactColors[side] = Mirror.ContactTint(mix);
                float k = contactLevels[side] = Mathf.MoveTowards(contactLevels[side], lit ? 1f : 0f,
                    Time.deltaTime / (lit ? ContactFadeIn : ContactFadeOut));
                sr.color = contactColors[side].WithAlpha(k * (2f - k) * 0.85f);
            }
        }
    }
}
