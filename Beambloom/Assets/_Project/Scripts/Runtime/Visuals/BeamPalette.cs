using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// Beam light colors. Every beam color is its theme color, scaled once by the shared <see cref="Headroom"/>
    /// so that no channel (plus bloom) ever reaches the screen's maximum: a clipped channel would change the
    /// beam's pixel pattern. Beams, light sources, flower glow, sparks and contacts all use these colors.
    /// </summary>
    public static class BeamPalette
    {
        /// <summary>Shared linear scale for every beam color.</summary>
        public const float Headroom = 0.85f;

        /// <summary>Beam light color for theme color <paramref name="c"/>: the same color, scaled by <see cref="Headroom"/>.</summary>
        public static Color Of(Color c)
        {
            Color lin = c.linear * Headroom;
            return new Color(lin.r, lin.g, lin.b).gamma.WithAlpha(c.a);
        }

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
    }
}
