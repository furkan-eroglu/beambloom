using System;
using System.Collections;
using UnityEngine;

namespace Beambloom
{
    public static class Ease
    {
        public static float OutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);
        public static float InOutSine(float t) => -(Mathf.Cos(Mathf.PI * t) - 1f) * 0.5f;

        public static float OutBack(float t, float s = 1.70158f)
        {
            float c3 = s + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + s * Mathf.Pow(t - 1f, 2f);
        }

        /// <summary>
        /// Gentle ease-out-elastic: damped oscillation with ~12% overshoot that settles softly.
        /// Calmer than the textbook elastic curve, suited to a relaxing game.
        /// </summary>
        public static float OutElastic(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            return 1f - Mathf.Exp(-6.5f * t) * Mathf.Cos(t * Mathf.PI * 3.2f);
        }
    }

    /// <summary>Simple coroutine-based tweening with no package dependency.</summary>
    public static class Tweener
    {
        public static Coroutine Run(MonoBehaviour host, float duration, Action<float> step, Action onDone = null, float delay = 0f)
        {
            return host.StartCoroutine(Routine(duration, step, onDone, delay));
        }

        static IEnumerator Routine(float duration, Action<float> step, Action onDone, float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                step(Mathf.Clamp01(t / duration));
                yield return null;
            }
            step(1f);
            onDone?.Invoke();
        }

        /// <summary>Expanding, fading ring effect (tap / bloom wave).</summary>
        public static void Ripple(MonoBehaviour host, Theme theme, Vector3 position, Color color,
            float from, float to, float duration, float intensity = 1.6f, int order = 25)
        {
            // Lives under the host and animates itself: if the host is hidden or cleared mid-way (leaving a level),
            // the ring goes with it instead of being left frozen on screen.
            var sr = VisualFactory.Sprite(host.transform, "Ripple", ProceduralArt.Ring, theme.glowMaterial, color, order, from);
            sr.transform.position = position;
            VisualFactory.SetGlow(sr, intensity);
            var fx = sr.gameObject.AddComponent<RippleFx>();
            fx.Init(sr, color, from, to, duration);
        }
    }

    /// <summary>One expanding, fading ring; destroys itself when done or when it (or its host) is disabled.</summary>
    public class RippleFx : MonoBehaviour
    {
        SpriteRenderer sr;
        Color color;
        float from, to, duration, t;

        public void Init(SpriteRenderer renderer, Color c, float fromScale, float toScale, float seconds)
        {
            sr = renderer;
            color = c;
            from = fromScale;
            to = toScale;
            duration = Mathf.Max(0.01f, seconds);
            Apply(0f);
        }

        void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);
            Apply(k);
            if (k >= 1f) Destroy(gameObject);
        }

        void Apply(float k)
        {
            transform.localScale = Vector3.one * Mathf.Lerp(from, to, Ease.OutCubic(k));
            sr.color = color.WithAlpha(color.a * (1f - k));
        }

        void OnDisable() => Destroy(gameObject);
    }
}
