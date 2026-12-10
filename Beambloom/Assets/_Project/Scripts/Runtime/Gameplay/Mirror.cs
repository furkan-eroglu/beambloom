using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// Frosted-glass prism / mirror. Each tap rotates it by 45 degrees. States:
    /// 0 = —  (horizontal beams pass, vertical beams stop)
    /// 1 = /  (reflects)
    /// 2 = |  (vertical beams pass, horizontal beams stop)
    /// 3 = \  (reflects)
    /// </summary>
    public class Mirror : Piece
    {
        const float RotateDuration = 0.18f;
        const float PulseScale = 0.08f;
        const float OutlineDiameter = 0.84f;
        const float OutlineIdleAlpha = 0.13f;

        public int State { get; private set; }
        public bool Rotatable { get; private set; }

        Transform pivot;
        SpriteRenderer touchHalo, rim, sheen;
        SpriteRenderer outline, contact;

        public const float ContactIntensity = 2.2f;
        const float ContactFadeIn = 0.12f, ContactFadeOut = 0.22f;
        readonly System.Collections.Generic.List<(Color color, float at)> contacts = new();
        Color contactColor = Color.white;
        float contactLevel;

        /// <summary>Forgets all beam contacts (call before re-tracing the beams).</summary>
        public void ClearContacts() => contacts.Clear();

        /// <summary>A beam of <paramref name="color"/> will touch this mirror in <paramref name="delay"/> seconds.</summary>
        public void AddContact(Color color, float delay) => contacts.Add((color, Time.time + delay));

        /// <summary>Contact light tint for a beam color: the beam hue, lifted toward white like the beam core.</summary>
        public static Color ContactTint(Color beam) => Color.Lerp(beam, Color.white, 0.35f);

        void UpdateContact()
        {
            bool lit = false;
            Color mix = Color.black;
            foreach (var c in contacts)
            {
                if (Time.time < c.at) continue;
                lit = true;
                mix = new Color(Mathf.Max(mix.r, c.color.r), Mathf.Max(mix.g, c.color.g), Mathf.Max(mix.b, c.color.b));
            }
            if (lit) contactColor = ContactTint(mix);
            contactLevel = Mathf.MoveTowards(contactLevel, lit ? 1f : 0f, Time.deltaTime / (lit ? ContactFadeIn : ContactFadeOut));
            contact.color = contactColor.WithAlpha(contactLevel * (2f - contactLevel) * 0.85f);
        }
        float angle, fromAngle, targetAngle, rotateT = 1f;
        float touch;

        protected override void OnSetup(PieceSpec spec)
        {
            State = ((spec.rotation % 4) + 4) % 4;
            Rotatable = spec.rotatable;
            angle = fromAngle = targetAngle = State * 45f;

            if (Rotatable)
            {
                // Faint dashed circle showing the mirror's rotation sweep; brightens when touched.
                outline = VisualFactory.Sprite(transform, "Outline", ProceduralArt.MirrorDashes, Theme.glowMaterial, Theme.glassRim.WithAlpha(OutlineIdleAlpha), 5, OutlineDiameter);
                VisualFactory.SetGlow(outline, 1f);
                touchHalo = VisualFactory.Sprite(transform, "TouchHalo", Theme.GlowSprite, Theme.glowMaterial, Theme.glassRim.WithAlpha(0f), 4, 1.45f);
                VisualFactory.SetGlow(touchHalo, 1.4f);
            }

            pivot = new GameObject("Pivot").transform;
            pivot.SetParent(transform, false);
            var parts = BuildVisual(transform, pivot, Theme, Rotatable ? 1f : 0.55f, 7, -1); // beams start at order 0
            rim = parts.rim;
            sheen = parts.sheen;
            contact = parts.contact;

            pivot.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        public struct VisualParts
        {
            public SpriteRenderer rim, sheen, contact;
            public System.Collections.Generic.List<SpriteRenderer> all;
        }

        /// <summary>
        /// Builds the mirror's layers (shared by the gameplay piece and the main menu). The blade goes
        /// under <paramref name="pivot"/> (rotate that), the pin under <paramref name="root"/>.
        /// Every sprite is drawn at its native size: no non-uniform scaling, so outlines stay even.
        /// The soft shade goes at <paramref name="shadeOrder"/>, which must be below the beams: drawn over them
        /// it darkened their glow right before the mirror and the beam looked pinched there.
        /// Orders: (shade +0 unused), sheen +1, backing +2, glass +3, rim +4, beam contact light +5, pin +6, pin light +7.
        /// The contact light starts fully transparent; tint it with the beam color when a beam touches the mirror.
        /// </summary>
        public static VisualParts BuildVisual(Transform root, Transform pivot, Theme theme, float dim, int orderBase, int shadeOrder)
        {
            var all = new System.Collections.Generic.List<SpriteRenderer>();
            SpriteRenderer Add(SpriteRenderer sr) { all.Add(sr); return sr; }

            // Soft dark shade on the background around the blade (under the beams), plus a crisp dark border
            // behind the glass (over the beams), so a beam running along the blade reads as passing under it.
            Add(VisualFactory.Sprite(pivot, "Shade", ProceduralArt.MirrorShade, theme.spriteMaterial, theme.pieceDark.WithAlpha(0.7f), shadeOrder));
            // Very soft light caught around the prism.
            var sheen = Add(VisualFactory.Sprite(pivot, "Sheen", ProceduralArt.MirrorSheen, theme.glowMaterial, theme.glassTint.WithAlpha(0.10f * dim), orderBase + 1));
            VisualFactory.SetGlow(sheen, 1.1f);
            Add(VisualFactory.Sprite(pivot, "Backing", ProceduralArt.MirrorBacking, theme.spriteMaterial, theme.pieceDark, orderBase + 2));

            // Translucent frosted body.
            var tint = theme.glassTint * dim;
            tint.a = theme.glassTint.a;
            Add(VisualFactory.Sprite(pivot, "Body", theme.MirrorSprite, theme.spriteMaterial, tint, orderBase + 3));

            // Crisp HDR rim + specular streak.
            var rim = Add(VisualFactory.Sprite(pivot, "Rim", theme.MirrorRimSprite, theme.glowMaterial, theme.glassRim.WithAlpha(0.9f * dim), orderBase + 4));
            VisualFactory.SetGlow(rim, theme.glassRimIntensity * dim);

            // Light where a beam touches the glass (not part of `all`: driven by the beam, not faded with the piece).
            var contact = VisualFactory.Sprite(pivot, "Contact", ProceduralArt.MirrorContact, theme.glowMaterial, Color.white.WithAlpha(0f), orderBase + 5);
            VisualFactory.SetGlow(contact, ContactIntensity);

            // Pivot pin.
            Add(VisualFactory.Sprite(root, "Pin", theme.CircleSprite, theme.spriteMaterial, theme.pieceDark, orderBase + 6, 0.085f));
            var pinGlow = Add(VisualFactory.Sprite(root, "PinGlow", theme.CircleSprite, theme.glowMaterial, theme.glassRim.WithAlpha(0.5f * dim), orderBase + 7, 0.035f));
            VisualFactory.SetGlow(pinGlow, 1.6f);

            return new VisualParts { rim = rim, sheen = sheen, contact = contact, all = all };
        }

        /// <summary>Outgoing direction for an incoming direction; null = the beam stops here.</summary>
        public Vector2Int? Reflect(Vector2Int d)
        {
            switch (State)
            {
                case 0: return d.y == 0 ? d : null;
                case 2: return d.x == 0 ? d : null;
                case 1: return new Vector2Int(d.y, d.x);
                default: return new Vector2Int(-d.y, -d.x);
            }
        }

        public void RotateStep()
        {
            State = (State + 1) % 4;
            fromAngle = angle;               // continue smoothly if tapped mid-rotation
            targetAngle += 45f;
            rotateT = 0f;
            touch = 1f;
            Tweener.Ripple(Board, Theme, transform.position, Theme.glassRim.WithAlpha(0.35f), 0.7f, 1.25f, 0.5f, 1.3f);
        }

        void Update()
        {
            if (contact) UpdateContact();

            if (rotateT < 1f)
            {
                rotateT = Mathf.Min(1f, rotateT + Time.deltaTime / RotateDuration);
                angle = Mathf.LerpUnclamped(fromAngle, targetAngle, Ease.OutBack(rotateT, 1.6f));
                pivot.localRotation = Quaternion.Euler(0f, 0f, angle);

                // Scale pulse 1.0 -> 1.08 -> 1.0 over the rotation.
                float s = 1f + PulseScale * Mathf.Sin(rotateT * Mathf.PI);
                transform.localScale = Vector3.one * s;
            }

            if (touchHalo && touch > 0f)
            {
                touch = Mathf.MoveTowards(touch, 0f, Time.deltaTime / 0.55f);
                float e = touch * touch;
                touchHalo.color = Theme.glassRim.WithAlpha(0.32f * e);
                outline.color = Theme.glassRim.WithAlpha(OutlineIdleAlpha + 0.3f * e);
                rim.color = Theme.glassRim.WithAlpha(Mathf.Min(1f, 0.9f + 0.3f * e));
            }
        }
    }
}
