using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// The portal's look: a soft halo and a dark tunnel opening drawn by the Beambloom/Portal shader
    /// (exact anti-aliasing at any resolution). The pair a portal belongs to is shown by its shape:
    /// circle, diamond or hexagon, with identical line weights. The diamond and hexagon are scaled down a
    /// little from the circle's area, because their corners make them look bigger at the same area.
    /// </summary>
    public static class PortalVisual
    {
        public enum Shape { Circle = 0, Diamond = 1, Hexagon = 2 }

        /// <summary>Size of the circle portal (world units); the other shapes are sized from it (see Optical).</summary>
        public const float Radius = 0.33f;

        /// <summary>Area scale per shape (circle, diamond, hexagon) so all three read as the same size.</summary>
        static readonly float[] Optical = { 1f, 0.94f, 0.97f };
        const float QuadSize = 1f;

        static readonly int ShapeId = Shader.PropertyToID("_Shape");
        static readonly int RadiusId = Shader.PropertyToID("_Radius");
        static readonly int QuadSizeId = Shader.PropertyToID("_QuadSize");
        static readonly int LineColorId = Shader.PropertyToID("_LineColor");
        static readonly int FillId = Shader.PropertyToID("_Fill");
        static Sprite quad;

        /// <summary>A plain one-unit square for shader-drawn pieces.</summary>
        static Sprite Quad
        {
            get
            {
                if (quad) return quad;
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "bb_quad", filterMode = FilterMode.Point };
                tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
                tex.Apply(false, true);
                quad = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f / QuadSize, 0, SpriteMeshType.FullRect);
                quad.name = "bb_quad";
                return quad;
            }
        }

        /// <summary>Builds the portal under <paramref name="parent"/>; sorting orders start at <paramref name="orderBase"/>.</summary>
        public static void Build(Transform parent, Theme theme, Shape shape, int orderBase)
        {
            // Centered on a screen pixel, so every portal renders pixel for pixel the same (see PixelSnap).
            if (!parent.GetComponent<PixelSnap>()) parent.gameObject.AddComponent<PixelSnap>();

            var halo = VisualFactory.Sprite(parent, "Halo", theme.GlowSprite, theme.glowMaterial, theme.glassRim.WithAlpha(0.16f), orderBase, 1.3f);
            VisualFactory.SetGlow(halo, 1.2f);

            var body = VisualFactory.Sprite(parent, "Tunnel", Quad, theme.portalMaterial, Color.white, orderBase + 1);
            var block = new MaterialPropertyBlock();
            block.SetFloat(ShapeId, (float)shape);
            block.SetFloat(RadiusId, Radius * Optical[(int)shape]);
            block.SetFloat(QuadSizeId, QuadSize);
            var line = theme.glassRim * theme.glassRimIntensity;
            line.a = 1f;
            block.SetColor(LineColorId, line);
            block.SetColor(FillId, theme.pieceDark);
            body.SetPropertyBlock(block);
        }
    }
}
