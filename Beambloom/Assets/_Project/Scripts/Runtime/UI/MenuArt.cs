using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// Procedural, anti-aliased art for the main menu: 9-sliced pills (button bodies, glows, rims),
    /// line icons and soft light shapes. Everything is generated once and cached.
    /// </summary>
    public static class MenuArt
    {
        delegate Color PixelFn(float x, float y, int w, int h);

        // Pill textures are 256x256 with a 120px corner radius; 9-slice borders of 124px leave a thin
        // stretchable center. Sprites are sized with SpriteRenderer.size, so the corners shrink to a
        // perfect half-circle for any button height.
        const int PillTex = 256;
        const float PillRadius = 120f;
        const float PillBorder = 124f;

        static Sprite pill, pillRim, pillGlow, pillGloss, ray, gridIcon, gearIcon, speakerIcon, speakerOffIcon, flowerIcon, playIcon;

        /// <summary>Solid pill with a gentle vertical shade (white; tint with SpriteRenderer.color).</summary>
        public static Sprite Pill => pill ??= MakeSliced("bb_pill", (x, y, w, h) =>
        {
            float d = PillSdf(x, y, w, h);
            float v = y / h;
            float shade = Mathf.Lerp(0.86f, 1f, v);
            return new Color(shade, shade, shade, Edge(-d));
        });

        /// <summary>Thin inner rim line, brighter on top (light from above).</summary>
        public static Sprite PillRim => pillRim ??= MakeSliced("bb_pillRim", (x, y, w, h) =>
        {
            float d = PillSdf(x, y, w, h);
            float v = y / h;
            return White(Edge(3.2f - Mathf.Abs(d + 4.5f)) * Mathf.Lerp(0.35f, 1f, SmoothStep(0.2f, 0.9f, v)));
        });

        /// <summary>Wide soft halo around a pill (use with the additive glow material).</summary>
        public static Sprite PillGlow => pillGlow ??= MakeSliced("bb_pillGlow", (x, y, w, h) =>
        {
            // Inner pill is smaller than the texture so the falloff has room.
            float d = RoundedBox(x - w * 0.5f, y - h * 0.5f, w * 0.5f - 64f, h * 0.5f - 64f, 64f);
            float a = d <= 0f ? 1f : Mathf.Exp(-(d * d) / (2f * 22f * 22f));
            return White(a * SmoothStep(64f, 40f, d));
        });

        /// <summary>Top gloss band of a pill: bright at the top edge, fading toward the middle.</summary>
        public static Sprite PillGloss => pillGloss ??= MakeSliced("bb_pillGloss", (x, y, w, h) =>
        {
            float d = PillSdf(x, y, w, h);
            float inset = Edge(-(d + 10f));
            float v = y / h;
            return White(inset * SmoothStep(0.45f, 0.95f, v) * 0.9f);
        });

        // Rounded tiles (square icon buttons): 56px corners at 200 ppu = 0.28 world units.
        const float TileRadius = 56f;
        const float TilePpu = 200f;
        static Sprite tile, tileRim, tileGloss, tileShadow;

        static float TileSdf(float x, float y, int w, int h) =>
            RoundedBox(x - w * 0.5f, y - h * 0.5f, w * 0.5f - 4f, h * 0.5f - 4f, TileRadius);

        public static Sprite Tile => tile ??= MakeSliced("bb_tile", (x, y, w, h) =>
        {
            float d = TileSdf(x, y, w, h);
            float shade = Mathf.Lerp(0.86f, 1f, y / h);
            return new Color(shade, shade, shade, Edge(-d));
        }, TilePpu, 64f);

        public static Sprite TileRim => tileRim ??= MakeSliced("bb_tileRim", (x, y, w, h) =>
        {
            float d = TileSdf(x, y, w, h);
            return White(Edge(2.6f - Mathf.Abs(d + 4f)) * Mathf.Lerp(0.35f, 1f, SmoothStep(0.15f, 0.9f, y / h)));
        }, TilePpu, 64f);

        public static Sprite TileGloss => tileGloss ??= MakeSliced("bb_tileGloss", (x, y, w, h) =>
        {
            float d = TileSdf(x, y, w, h);
            return White(Edge(-(d + 8f)) * SmoothStep(0.5f, 0.98f, y / h) * 0.9f);
        }, TilePpu, 64f);

        /// <summary>A rounded tile filled with a vertical two-color gradient (main button face).</summary>
        public static Sprite GradientTile(string name, Color top, Color bottom) => MakeSliced(name, (x, y, w, h) =>
        {
            float d = TileSdf(x, y, w, h);
            Color c = Color.Lerp(bottom, top, SmoothStep(0.05f, 0.95f, y / h));
            c.a = Edge(-d);
            return c;
        }, TilePpu, 64f);

        /// <summary>Soft blurred tile for contact shadows.</summary>
        public static Sprite TileShadow => tileShadow ??= MakeSliced("bb_tileShadow", (x, y, w, h) =>
        {
            float d = RoundedBox(x - w * 0.5f, y - h * 0.5f, w * 0.5f - 48f, h * 0.5f - 48f, 40f);
            float a = d <= 0f ? 1f : Mathf.Exp(-(d * d) / (2f * 16f * 16f));
            return White(a * SmoothStep(48f, 30f, d));
        }, TilePpu, 100f);

        static Sprite lightRing;

        /// <summary>Glowing ring line: a soft gaussian band at 92% of the radius (for the hero flower's ring).</summary>
        public static Sprite LightRing => lightRing ??= Make("bb_lightRing", 512, 512, new Vector2(0.5f, 0.5f), (x, y, w, h) =>
        {
            float dx = x - w * 0.5f, dy = y - h * 0.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy) / (w * 0.5f);
            float d = (r - 0.92f) / 0.03f;
            return White(Mathf.Exp(-d * d * 0.5f));
        }, 512f);

        /// <summary>Soft light ray: a thin gaussian streak, pivot at its base, fading toward the tip.</summary>
        public static Sprite Ray => ray ??= Make("bb_ray", 64, 512, new Vector2(0.5f, 0f), (x, y, w, h) =>
        {
            float u = (x / w - 0.5f) * 2f;
            float v = y / h;
            float width = Mathf.Lerp(0.25f, 1f, v);
            float across = Mathf.Exp(-(u * u) / (2f * 0.16f * width * width));
            float along = SmoothStep(0f, 0.18f, v) * (1f - SmoothStep(0.45f, 1f, v));
            return White(across * along);
        }, 512f);

        /// <summary>Levels icon: four rounded tiles.</summary>
        public static Sprite GridIcon => gridIcon ??= Icon("bb_iconGrid", (x, y, w, h) =>
        {
            float s = w;
            float best = 1e6f;
            for (int i = 0; i < 2; i++)
            for (int j = 0; j < 2; j++)
            {
                float cx = s * (0.3f + 0.4f * i), cy = s * (0.3f + 0.4f * j);
                best = Mathf.Min(best, RoundedBox(x - cx, y - cy, s * 0.16f, s * 0.16f, s * 0.06f));
            }
            return White(Edge(-best));
        });

        /// <summary>Settings icon: an eight-tooth gear with a hole.</summary>
        public static Sprite GearIcon => gearIcon ??= Icon("bb_iconGear", (x, y, w, h) =>
        {
            float s = w;
            float dx = x - s * 0.5f, dy = y - s * 0.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Atan2(dy, dx);
            float tooth = SmoothStep(-0.25f, 0.25f, Mathf.Cos(a * 8f)); // soft-cornered teeth
            float outer = s * (0.33f + 0.1f * tooth);
            float body = outer - r;
            float hole = r - s * 0.13f;
            return White(Edge(Mathf.Min(body, hole)));
        });

        /// <summary>Sound icon: speaker with two waves.</summary>
        public static Sprite SpeakerIcon => speakerIcon ??= Icon("bb_iconSpeaker", (x, y, w, h) =>
        {
            float s = w;
            float d = SpeakerSdf(x, y, s);
            float dx = x - s * 0.47f, dy = y - s * 0.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float ang = Mathf.Abs(Mathf.Atan2(dy, dx));
            float arcMask = ang < 0.85f ? 1f : 0f;
            float waves = Mathf.Max(Edge(s * 0.035f - Mathf.Abs(r - s * 0.2f)), Edge(s * 0.035f - Mathf.Abs(r - s * 0.33f))) * arcMask * (dx > 0f ? 1f : 0f);
            return White(Mathf.Max(Edge(-d), waves));
        });

        /// <summary>Muted sound icon: speaker with a cross.</summary>
        public static Sprite SpeakerOffIcon => speakerOffIcon ??= Icon("bb_iconSpeakerOff", (x, y, w, h) =>
        {
            float s = w;
            float d = SpeakerSdf(x, y, s);
            var p = new Vector2(x, y);
            float c1 = SegmentDistance(p, new Vector2(s * 0.62f, s * 0.38f), new Vector2(s * 0.84f, s * 0.62f));
            float c2 = SegmentDistance(p, new Vector2(s * 0.62f, s * 0.62f), new Vector2(s * 0.84f, s * 0.38f));
            float cross = Edge(s * 0.04f - Mathf.Min(c1, c2));
            return White(Mathf.Max(Edge(-d), cross));
        });

        /// <summary>Small five-petal flower used beside the progress bar.</summary>
        public static Sprite FlowerIcon => flowerIcon ??= Icon("bb_iconFlower", (x, y, w, h) =>
        {
            float s = w;
            float dx = x - s * 0.5f, dy = y - s * 0.5f;
            float best = 1e6f;
            for (int i = 0; i < 5; i++)
            {
                float a = Mathf.PI * 0.5f + i * Mathf.PI * 2f / 5f;
                float px = Mathf.Cos(a) * s * 0.2f, py = Mathf.Sin(a) * s * 0.2f;
                float ddx = dx - px, ddy = dy - py;
                best = Mathf.Min(best, Mathf.Sqrt(ddx * ddx + ddy * ddy) - s * 0.15f);
            }
            float center = Mathf.Sqrt(dx * dx + dy * dy) - s * 0.09f;
            // Petals as solid, center punched as a ring gap so the flower reads at small sizes.
            float petals = Edge(-best) * Edge(Mathf.Sqrt(dx * dx + dy * dy) - s * 0.13f);
            return White(Mathf.Max(petals, Edge(-center)));
        });

        /// <summary>Rounded play triangle.</summary>
        public static Sprite PlayIcon => playIcon ??= Icon("bb_iconPlay", (x, y, w, h) =>
        {
            float s = w;
            var p = new Vector2(x, y);
            var a = new Vector2(s * 0.32f, s * 0.24f);
            var b = new Vector2(s * 0.32f, s * 0.76f);
            var c = new Vector2(s * 0.78f, s * 0.5f);
            float edge = Mathf.Min(SegmentDistance(p, a, b), Mathf.Min(SegmentDistance(p, b, c), SegmentDistance(p, c, a)));
            bool inside = Cross(b - a, p - a) <= 0f && Cross(c - b, p - b) <= 0f && Cross(a - c, p - c) <= 0f;
            float sd = inside ? edge : -edge;
            return White(Edge(sd + s * 0.05f));
        });

        static Sprite lockIcon, backIcon, planetIcon, checkIcon, musicIcon, globeIcon;

        /// <summary>Music: two beamed eighth notes.</summary>
        public static Sprite MusicIcon => musicIcon ??= Icon("bb_iconMusic", (x, y, w, h) =>
        {
            float s = w;
            var p = new Vector2(x, y);
            // Note heads: slightly tilted ellipses.
            float Head(float cx, float cy)
            {
                float dx = x - cx, dy = y - cy;
                const float c = 0.9f, sn = 0.44f;
                float rx = dx * c + dy * sn, ry = -dx * sn + dy * c;
                return (Mathf.Sqrt(rx * rx / (s * s * 0.0121f) + ry * ry / (s * s * 0.0064f)) - 1f) * s * 0.08f;
            }
            float heads = Mathf.Min(Head(s * 0.31f, s * 0.29f), Head(s * 0.66f, s * 0.35f));
            float stems = Mathf.Min(SegmentDistance(p, new Vector2(s * 0.39f, s * 0.31f), new Vector2(s * 0.39f, s * 0.74f)),
                                    SegmentDistance(p, new Vector2(s * 0.74f, s * 0.37f), new Vector2(s * 0.74f, s * 0.8f))) - s * 0.03f;
            // Beam: a thick slanted bar joining the stem tops.
            float beam = SegmentDistance(p, new Vector2(s * 0.39f, s * 0.71f), new Vector2(s * 0.74f, s * 0.77f)) - s * 0.055f;
            return White(Edge(-Mathf.Min(heads, Mathf.Min(stems, beam))));
        });

        /// <summary>Language: a globe with meridian and latitude lines.</summary>
        public static Sprite GlobeIcon => globeIcon ??= Icon("bb_iconGlobe", (x, y, w, h) =>
        {
            float s = w;
            float dx = x - s * 0.5f, dy = y - s * 0.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float R = s * 0.33f, line = s * 0.032f;
            float outline = Mathf.Abs(r - R);
            float inside = r < R ? 1f : 0f;
            float meridian = Mathf.Abs(Mathf.Sqrt(dx * dx / (R * R * 0.18f) + dy * dy / (R * R)) - 1f) * R * 0.42f;
            float vertical = Mathf.Abs(dx);
            float equator = Mathf.Abs(dy);
            float lat = Mathf.Min(Mathf.Abs(dy - R * 0.52f), Mathf.Abs(dy + R * 0.52f));
            float inner = Mathf.Min(Mathf.Min(meridian, vertical), Mathf.Min(equator, lat));
            float a = Mathf.Max(Edge(line - outline), Edge(line * 0.8f - inner) * inside);
            return White(a);
        });

        /// <summary>Check mark with round ends (completed level).</summary>
        public static Sprite CheckIcon => checkIcon ??= Icon("bb_iconCheck", (x, y, w, h) =>
        {
            float s = w;
            var p = new Vector2(x, y);
            float d = Mathf.Min(SegmentDistance(p, new Vector2(s * 0.25f, s * 0.5f), new Vector2(s * 0.43f, s * 0.32f)),
                                SegmentDistance(p, new Vector2(s * 0.43f, s * 0.32f), new Vector2(s * 0.76f, s * 0.68f)));
            return White(Edge(s * 0.07f - d));
        });

        /// <summary>Padlock: rounded body with a keyhole under a round shackle.</summary>
        public static Sprite LockIcon => lockIcon ??= Icon("bb_iconLock", (x, y, w, h) =>
        {
            float s = w;
            float body = RoundedBox(x - s * 0.5f, y - s * 0.38f, s * 0.22f, s * 0.17f, s * 0.05f);
            float keyhole = Mathf.Sqrt((x - s * 0.5f) * (x - s * 0.5f) + (y - s * 0.4f) * (y - s * 0.4f)) - s * 0.04f;
            float cy = s * 0.56f, R = s * 0.13f;
            float shackle;
            if (y >= cy) shackle = Mathf.Abs(Mathf.Sqrt((x - s * 0.5f) * (x - s * 0.5f) + (y - cy) * (y - cy)) - R);
            else shackle = Mathf.Max(Mathf.Min(Mathf.Abs(x - (s * 0.5f - R)), Mathf.Abs(x - (s * 0.5f + R))), s * 0.5f - y - s * 0.06f);
            float bodyA = Edge(-body) * Edge(keyhole);
            float shackleA = Edge(s * 0.042f - shackle);
            return White(Mathf.Max(bodyA, shackleA));
        });

        /// <summary>Back arrow: a rounded chevron pointing left.</summary>
        public static Sprite BackIcon => backIcon ??= Icon("bb_iconBack", (x, y, w, h) =>
        {
            float s = w;
            var p = new Vector2(x, y);
            float d = Mathf.Min(SegmentDistance(p, new Vector2(s * 0.6f, s * 0.24f), new Vector2(s * 0.36f, s * 0.5f)),
                                SegmentDistance(p, new Vector2(s * 0.36f, s * 0.5f), new Vector2(s * 0.6f, s * 0.76f)));
            return White(Edge(s * 0.055f - d));
        });

        /// <summary>Planet with a tilted ring (the space world).</summary>
        public static Sprite PlanetIcon => planetIcon ??= Icon("bb_iconPlanet", (x, y, w, h) =>
        {
            float s = w;
            float dx = x - s * 0.5f, dy = y - s * 0.5f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float planet = Edge(s * 0.2f - r);
            const float tilt = -0.42f;
            float c = Mathf.Cos(tilt), sn = Mathf.Sin(tilt);
            float rx = dx * c + dy * sn, ry = -dx * sn + dy * c;
            float a = s * 0.4f, b = s * 0.12f;
            float e = Mathf.Sqrt(rx * rx / (a * a) + ry * ry / (b * b));
            float ringD = Mathf.Abs(e - 1f) * b; // approximate distance to the ellipse
            float ring = Edge(s * 0.026f - ringD);
            // The far half of the ring passes behind the planet; a thin gap separates the near half from it.
            if (ry > 0f && r < s * 0.2f) ring = 0f;
            float gap = ry <= 0f ? Edge(ringD - s * 0.06f) : 1f;
            return White(Mathf.Max(planet * gap, ring));
        });

        /// <summary>A pill filled with a vertical two-color gradient (for the main button face).</summary>
        public static Sprite GradientPill(string name, Color top, Color bottom) => MakeSliced(name, (x, y, w, h) =>
        {
            float d = PillSdf(x, y, w, h);
            float v = SmoothStep(0.05f, 0.95f, y / h);
            Color c = Color.Lerp(bottom, top, v);
            c.a = Edge(-d);
            return c;
        });

        /// <summary>A pill filled with a horizontal two-color gradient (progress bar fill).</summary>
        public static Sprite HorizontalGradientPill(string name, Color left, Color right) => MakeSliced(name, (x, y, w, h) =>
        {
            float d = PillSdf(x, y, w, h);
            Color c = Color.Lerp(left, right, x / w);
            c.a = Edge(-d);
            return c;
        });

        // ---------- helpers ----------

        static float SpeakerSdf(float x, float y, float s)
        {
            // Box (magnet) + cone as a trapezoid.
            float box = RoundedBox(x - s * 0.24f, y - s * 0.5f, s * 0.08f, s * 0.11f, s * 0.03f);
            float t = Mathf.Clamp01((x - s * 0.3f) / (s * 0.17f));
            float halfH = Mathf.Lerp(s * 0.11f, s * 0.27f, t);
            float coneX = Mathf.Max(s * 0.28f - x, x - s * 0.47f);
            float coneY = Mathf.Abs(y - s * 0.5f) - halfH;
            float cone = Mathf.Max(coneX, coneY);
            return Mathf.Min(box, cone);
        }

        static float PillSdf(float x, float y, int w, int h) =>
            RoundedBox(x - w * 0.5f, y - h * 0.5f, w * 0.5f - 4f, h * 0.5f - 4f, PillRadius);

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        static float Edge(float d) => Mathf.Clamp01(d + 0.5f);

        static float SmoothStep(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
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

        static Sprite Icon(string name, PixelFn fn) => Make(name, 256, 256, new Vector2(0.5f, 0.5f), fn, 256f);

        static Sprite MakeSliced(string name, PixelFn fn, float ppu = 100f, float border = PillBorder)
        {
            var tex = Texture(name, PillTex, PillTex, fn, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, PillTex, PillTex), new Vector2(0.5f, 0.5f), ppu, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            sprite.name = name;
            return sprite;
        }

        static Sprite Make(string name, int w, int h, Vector2 pivot, PixelFn fn, float ppu)
        {
            var tex = Texture(name, w, h, fn, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, ppu, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            return sprite;
        }

        static Texture2D Texture(string name, int w, int h, PixelFn fn, bool mips)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mips)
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
            tex.Apply(mips, true);
            return tex;
        }
    }
}
