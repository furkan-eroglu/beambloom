using UnityEngine;

namespace Beambloom
{
    /// <summary>Shortcuts for building sprite layers, HDR glow and particle bursts.</summary>
    public static class VisualFactory
    {
        static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int ShimmerId = Shader.PropertyToID("_Shimmer");
        static MaterialPropertyBlock block;

        public static SpriteRenderer Sprite(Transform parent, string name, Sprite sprite, Material material,
            Color color, int order, float scale = 1f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = material;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        static Material beamMaterial;

        /// <summary>Material for beams: the glow shader with normal alpha blending, so each beam pixel is exactly
        /// background mixed with the beam color by the beam pattern's coverage.</summary>
        public static Material BeamMaterial(Theme theme)
        {
            if (!beamMaterial)
            {
                beamMaterial = new Material(theme.glowMaterial) { name = "Beam (runtime)" };
                beamMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            }
            return beamMaterial;
        }

        /// <summary>Sets the HDR intensity of the additive glow material on one renderer.</summary>
        public static void SetGlow(Renderer r, float intensity, Texture texture = null, float shimmer = 0f)
        {
            block ??= new MaterialPropertyBlock();
            block.Clear();
            if (r is SpriteRenderer sr && sr.sprite) texture ??= sr.sprite.texture;
            if (texture) block.SetTexture(MainTexId, texture);
            block.SetFloat(IntensityId, intensity);
            block.SetFloat(ShimmerId, shimmer);
            r.SetPropertyBlock(block);
        }

        /// <summary>A one-shot spark emitter (call Emit on it). Soft glowing motes that drift and fade.</summary>
        public static ParticleSystem CreateBurst(Transform parent, Theme theme, int order, float speedMin, float speedMax,
            float sizeMin, float sizeMax, float lifeMin, float lifeMax, float intensity = 2.4f)
        {
            var go = new GameObject("Sparks");
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 200;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.05f;

            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 0.15f;
            limit.dampen = 0.08f;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.2f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.06f), new GradientAlphaKey(0.55f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = theme.glowMaterial;
            r.sortingOrder = order;
            SetGlow(r, intensity, theme.GlowSprite.texture);
            return ps;
        }

        public static void Emit(ParticleSystem ps, Vector3 position, Color color, int count)
        {
            var ep = new ParticleSystem.EmitParams
            {
                position = position,
                applyShapeToPosition = true,
                startColor = color
            };
            ps.Emit(ep, count);
        }

        public static Color WithAlpha(this Color c, float a) => new(c.r, c.g, c.b, a);
    }
}
