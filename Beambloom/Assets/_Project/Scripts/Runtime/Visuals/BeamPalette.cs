using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// Makes every beam color look the same pixel by pixel, apart from its hue. Each glowing color is drawn at the
    /// same perceived brightness: the brightness the darkest beam color reaches at full strength. That way no
    /// color ever has to be pushed past what the screen can show (which would clip it into a thicker, flatter
    /// band), and bloom (no threshold, so it spreads every pixel in proportion to its light) treats them all alike.
    /// Beam core lines use <see cref="Core"/>: one shared lightness and saturation, so each beam shows its own hue
    /// (only the white beam has a white core). Source dots and arcs stay pure white and identical in every color.
    /// Adding a color to the theme is all it takes; checked on the -bbbeamtest stage.
    /// </summary>
    public static class BeamPalette
    {
        /// <summary>Light multiplier that gives <paramref name="c"/> the shared beam brightness.</summary>
        public static float Strength(Theme theme, Color c)
        {
            float lum = Luminance(c), peak = Peak(c);
            if (lum <= 0.0001f) return 1f;
            return Mathf.Min(SharedLuminance(theme) / lum, 1f / peak);
        }

        /// <summary><paramref name="c"/> scaled to the shared beam brightness (for tints such as sparks and contacts).</summary>
        public static Color Even(Theme theme, Color c)
        {
            Color lin = c.linear * Strength(theme, c);
            return new Color(lin.r, lin.g, lin.b).gamma.WithAlpha(c.a);
        }

        /// <summary>
        /// A flat (non-glowing) tone of <paramref name="c"/> for flower parts: every beam hue gets the same OKLab
        /// lightness <paramref name="lightness"/> and the same saturation (the most all hues can share there), so
        /// petals, center markers and outlines match pixel by pixel apart from hue. Near-gray colors keep their own tint.
        /// </summary>
        public static Color Flat(Theme theme, Color c, float lightness)
        {
            ToOklab(c, out _, out float a, out float b);
            float chroma = Mathf.Sqrt(a * a + b * b), hue = Mathf.Atan2(b, a);
            if (chroma >= NeutralChroma) chroma = SharedChroma(theme, lightness);
            return FromOklab(lightness, chroma * Mathf.Cos(hue), chroma * Mathf.Sin(hue)).WithAlpha(c.a);
        }

        const float NeutralChroma = 0.03f;

        /// <summary>
        /// Tinted core line color: every beam hue at the same OKLab <paramref name="lightness"/> and the same
        /// saturation (the most all hues share there), so the cores match pixel by pixel apart from hue and never clip.
        /// Near-gray colors (the white beam) get a neutral core of that lightness.
        /// </summary>
        public static Color Core(Theme theme, Color c, float lightness) => Flat(theme, c, lightness);

        /// <summary>
        /// <paramref name="c"/> with its OKLab lightness set to <paramref name="lightness"/>, keeping its hue and as much
        /// of its own saturation as the screen can show there. Used for flower outlines: every color's outline is
        /// equally dark, so each colored shape keeps the same visible edge and size, while the colors stay their own.
        /// </summary>
        public static Color WithLightness(Color c, float lightness)
        {
            ToOklab(c, out _, out float a, out float b);
            float chroma = Mathf.Sqrt(a * a + b * b), hue = Mathf.Atan2(b, a);
            float lo = 0f, hi = chroma;
            for (int i = 0; i < 24; i++)
            {
                float mid = 0.5f * (lo + hi);
                if (InGamut(lightness, mid * Mathf.Cos(hue), mid * Mathf.Sin(hue))) lo = mid; else hi = mid;
            }
            return FromOklab(lightness, lo * Mathf.Cos(hue), lo * Mathf.Sin(hue)).WithAlpha(c.a);
        }

        static float SharedChroma(Theme theme, float lightness)
        {
            float shared = float.MaxValue;
            foreach (var bc in BeamColorUtil.All)
            {
                ToOklab(theme.GetBeamColor(bc), out _, out float a, out float b);
                float chroma = Mathf.Sqrt(a * a + b * b);
                if (chroma < NeutralChroma) continue;
                float hue = Mathf.Atan2(b, a);
                // The most chroma this hue can show at this lightness while staying on screen.
                float lo = 0f, hi = chroma;
                for (int i = 0; i < 24; i++)
                {
                    float mid = 0.5f * (lo + hi);
                    if (InGamut(lightness, mid * Mathf.Cos(hue), mid * Mathf.Sin(hue))) lo = mid; else hi = mid;
                }
                shared = Mathf.Min(shared, lo);
            }
            return shared == float.MaxValue ? 0f : shared;
        }

        static void ToOklab(Color c, out float L, out float a, out float b)
        {
            Color lin = c.linear;
            float l = Mathf.Pow(0.4122214708f * lin.r + 0.5363325363f * lin.g + 0.0514459929f * lin.b, 1f / 3f);
            float m = Mathf.Pow(0.2119034982f * lin.r + 0.6806995451f * lin.g + 0.1073969566f * lin.b, 1f / 3f);
            float s = Mathf.Pow(0.0883024619f * lin.r + 0.2817188376f * lin.g + 0.6299787005f * lin.b, 1f / 3f);
            L = 0.2104542553f * l + 0.7936177850f * m - 0.0040720468f * s;
            a = 1.9779984951f * l - 2.4285922050f * m + 0.4505937099f * s;
            b = 0.0259040371f * l + 0.7827717662f * m - 0.8086757660f * s;
        }

        static Vector3 OklabToLinear(float L, float a, float b)
        {
            float l = L + 0.3963377774f * a + 0.2158037573f * b;
            float m = L - 0.1055613458f * a - 0.0638541728f * b;
            float s = L - 0.0894841775f * a - 1.2914855480f * b;
            l *= l * l; m *= m * m; s *= s * s;
            return new Vector3(
                4.0767416621f * l - 3.3077115913f * m + 0.2309699292f * s,
                -1.2684380046f * l + 2.6097574011f * m - 0.3413193965f * s,
                -0.0041960863f * l - 0.7034186147f * m + 1.7076147010f * s);
        }

        static bool InGamut(float L, float a, float b)
        {
            Vector3 v = OklabToLinear(L, a, b);
            const float e = 0.0001f;
            return v.x >= -e && v.y >= -e && v.z >= -e && v.x <= 1f + e && v.y <= 1f + e && v.z <= 1f + e;
        }

        static Color FromOklab(float L, float a, float b)
        {
            Vector3 v = OklabToLinear(L, a, b);
            return new Color(Mathf.Clamp01(v.x), Mathf.Clamp01(v.y), Mathf.Clamp01(v.z)).gamma;
        }

        /// <summary>The brightness the darkest beam color reaches with its strongest channel at full.</summary>
        static float SharedLuminance(Theme theme)
        {
            float shared = float.MaxValue;
            foreach (var bc in BeamColorUtil.All)
            {
                Color c = theme.GetBeamColor(bc);
                shared = Mathf.Min(shared, Luminance(c) / Mathf.Max(Peak(c), 0.0001f));
            }
            return shared;
        }

        static float Luminance(Color c)
        {
            c = c.linear;
            return 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
        }

        static float Peak(Color c)
        {
            c = c.linear;
            return Mathf.Max(c.r, Mathf.Max(c.g, c.b));
        }
    }
}
