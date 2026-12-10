using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// Velvet background: deep indigo gradient, a faint light behind the board center,
    /// a soft radial vignette and slowly drifting, twinkling dust motes. Parented to the camera.
    /// </summary>
    [RequireComponent(typeof(CameraFitter))]
    public class BackgroundView : MonoBehaviour
    {
        [SerializeField] Theme theme;

        CameraFitter fitter;
        SpriteRenderer gradient, centerLight, vignette;
        ParticleSystem dust;

        void Awake()
        {
            fitter = GetComponent<CameraFitter>();
            fitter.Fitted += Layout;

            var sprite = theme.backgroundSprite ? theme.backgroundSprite
                : ProceduralArt.VerticalGradient(theme.backgroundBottom, theme.backgroundMid, theme.backgroundTop);
            gradient = VisualFactory.Sprite(transform, "Gradient", sprite, theme.spriteMaterial, Color.white, -100);
            gradient.transform.localPosition = new Vector3(0f, 0f, 20f);

            centerLight = VisualFactory.Sprite(transform, "CenterLight", theme.GlowSprite, theme.spriteMaterial, theme.centerLight, -99);
            centerLight.transform.localPosition = new Vector3(0f, 0f, 19f);

            vignette = VisualFactory.Sprite(transform, "Vignette", ProceduralArt.Vignette, theme.spriteMaterial,
                new Color(0.01f, 0.012f, 0.025f, theme.vignetteStrength), -80);
            vignette.transform.localPosition = new Vector3(0f, 0f, 18f);

            dust = CreateDust();
            Layout();
        }

        void OnDestroy()
        {
            if (fitter) fitter.Fitted -= Layout;
        }

        void Layout()
        {
            Vector2 view = fitter.ViewSize * 1.08f;
            Vector2 g = gradient.sprite.bounds.size;
            gradient.transform.localScale = new Vector3(view.x / g.x, view.y / g.y, 1f);

            float lightSize = Mathf.Max(view.x, view.y * 0.6f) * 1.1f;
            centerLight.transform.localScale = Vector3.one * lightSize;

            // Vignette stretched to the view; slightly larger than the screen so corners are soft.
            vignette.transform.localScale = new Vector3(view.x * 1.15f, view.y * 1.08f, 1f);

            var shape = dust.shape;
            shape.scale = new Vector3(view.x, view.y, 0.1f);
        }

        /// <summary>Hides the whole backdrop (gradient, light, vignette, dust), e.g. for transparent icon layers.</summary>
        public void SetHidden(bool hidden)
        {
            gradient.enabled = centerLight.enabled = vignette.enabled = !hidden;
            dust.GetComponent<ParticleSystemRenderer>().enabled = !hidden;
        }

        void Update()
        {
            // Barely perceptible breathing of the center light keeps the scene alive.
            float b = 1f + 0.06f * Mathf.Sin(Time.time * 0.35f);
            centerLight.color = theme.centerLight.WithAlpha(theme.centerLight.a * b);
        }

        ParticleSystem CreateDust()
        {
            var go = new GameObject("Dust");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, 15f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 16f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.10f);
            main.startColor = theme.dust;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 70;

            var emission = ps.emission;
            emission.rateOverTime = 4.5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(8f, 16f, 0.1f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
            vel.y = new ParticleSystem.MinMaxCurve(0.015f, 0.09f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.05f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.1f;

            // Fade in/out with a gentle twinkle.
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.2f), new GradientAlphaKey(0.35f, 0.4f),
                    new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0.4f, 0.8f), new GradientAlphaKey(0f, 1f)
                });
            col.color = g;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = theme.glowMaterial;
            r.sortingOrder = -90;
            VisualFactory.SetGlow(r, 1.3f, theme.GlowSprite.texture);

            ps.Play();
            return ps;
        }
    }
}
