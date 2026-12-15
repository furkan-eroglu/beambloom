using System.Collections;
using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// The ice block over a frozen flower (Beambloom/IceRocket shader, kind 0) and its shattering:
    /// the block splits into glass shards (kind 1) that fly apart, spin and fade, with a white flash.
    /// </summary>
    public class IceVisual : MonoBehaviour
    {
        /// <summary>Half size of the ice block (world units). Beams stop at this distance from the center.</summary>
        public const float Half = 0.62f;
        const float Corner = 0.17f;
        const float QuadSize = 1.36f;
        const int Order = 60;

        static readonly int KindId = Shader.PropertyToID("_Kind");
        static readonly int QuadSizeId = Shader.PropertyToID("_QuadSize");
        static readonly int HalfId = Shader.PropertyToID("_Half");
        static readonly int CornerId = Shader.PropertyToID("_Corner");
        static readonly int LineColorId = Shader.PropertyToID("_LineColor");
        static readonly int AId = Shader.PropertyToID("_A");
        static readonly int BId = Shader.PropertyToID("_B");
        static readonly int CId = Shader.PropertyToID("_C");
        static readonly int PhaseId = Shader.PropertyToID("_Phase");
        static readonly int IceTopId = Shader.PropertyToID("_IceTop");
        static readonly int IceBottomId = Shader.PropertyToID("_IceBottom");

        // Pale, see-through glass: the flower and the colors it asks for stay readable under the ice.
        static readonly Color IceTop = new(0.84f, 0.93f, 1f, 0.44f);
        static readonly Color IceBottom = new(0.60f, 0.76f, 0.97f, 0.34f);

        Theme theme;
        SpriteRenderer block, halo;
        ParticleSystem sparks;

        public static IceVisual Build(Transform parent, Theme theme, float phase)
        {
            var go = new GameObject("Ice");
            go.transform.SetParent(parent, false);
            var ice = go.AddComponent<IceVisual>();
            ice.theme = theme;
            ice.halo = VisualFactory.Sprite(go.transform, "IceHalo", theme.GlowSprite, theme.glowMaterial, new Color(0.75f, 0.9f, 1f, 0.14f), Order - 1, 2.3f);
            VisualFactory.SetGlow(ice.halo, 1.1f);
            ice.block = VisualFactory.Sprite(go.transform, "Block", ShaderQuad.Get(QuadSize), theme.iceRocketMaterial, Color.white, Order);
            var mpb = new MaterialPropertyBlock();
            mpb.SetFloat(KindId, 0f);
            mpb.SetFloat(QuadSizeId, QuadSize);
            mpb.SetFloat(HalfId, Half);
            mpb.SetFloat(CornerId, Corner);
            mpb.SetFloat(PhaseId, phase);
            mpb.SetColor(LineColorId, LineColor(theme));
            mpb.SetColor(IceTopId, IceTop);
            mpb.SetColor(IceBottomId, IceBottom);
            ice.block.SetPropertyBlock(mpb);
            ice.sparks = VisualFactory.CreateBurst(go.transform, theme, Order + 4, 0.6f, 2.6f, 0.03f, 0.075f, 0.35f, 0.8f, 2.2f);
            return ice;
        }

        static Color LineColor(Theme theme)
        {
            var c = theme.glassRim * theme.glassRimIntensity;
            c.a = 1f;
            return c;
        }

        // Light touching the ice: a soft glow on the face it reaches, in the beam's color.
        readonly SpriteRenderer[] contactLights = new SpriteRenderer[4];
        readonly float[] contactLevels = new float[4];
        readonly Color[] contactColors = new Color[4];
        readonly System.Collections.Generic.List<(int side, Color color, float at)> contacts = new();
        bool broken;

        public void ClearContacts() => contacts.Clear();

        /// <summary>A beam traveling in <paramref name="beamDir"/> reaches the ice in <paramref name="delay"/> seconds.</summary>
        public void AddContact(Color color, float delay, Vector2Int beamDir)
        {
            int side = (int)DirUtil.FromVector(-beamDir);
            if (!contactLights[side])
            {
                var sr = VisualFactory.Sprite(transform, "Contact", theme.GlowSprite, theme.glowMaterial, Color.white.WithAlpha(0f), Order + 2, 0.5f);
                sr.transform.localPosition = (Vector2)((Dir)side).ToVector() * (Half - 0.02f);
                sr.transform.localScale = new Vector3(((Dir)side == Dir.Up || (Dir)side == Dir.Down) ? 0.7f : 0.38f,
                    ((Dir)side == Dir.Up || (Dir)side == Dir.Down) ? 0.38f : 0.7f, 1f);
                VisualFactory.SetGlow(sr, 1.6f);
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
                if (!broken)
                    foreach (var c in contacts)
                    {
                        if (c.side != side || Time.time < c.at) continue;
                        lit = true;
                        mix = new Color(Mathf.Max(mix.r, c.color.r), Mathf.Max(mix.g, c.color.g), Mathf.Max(mix.b, c.color.b));
                    }
                if (lit) contactColors[side] = mix;
                float k = contactLevels[side] = Mathf.MoveTowards(contactLevels[side], lit ? 1f : 0f, Time.deltaTime / (lit ? 0.12f : 0.2f));
                sr.color = contactColors[side].WithAlpha(k * (2f - k) * 0.8f);
            }
        }

        /// <summary>Breaks the ice: shards fly out from <paramref name="from"/> (the side the rocket came from).</summary>
        public void Shatter(Vector2 from)
        {
            StartCoroutine(ShatterRoutine(from.normalized));
        }

        // Shard corners: the block's outline cut into wedges around a point a little off center.
        static readonly float[] CutAngles = { 18f, 62f, 104f, 148f, 196f, 238f, 286f, 332f };

        IEnumerator ShatterRoutine(Vector2 from)
        {
            broken = true;
            block.enabled = false;
            var flash = VisualFactory.Sprite(transform, "Flash", theme.GlowSprite, theme.glowMaterial, Color.white, Order + 3, 1.2f);
            VisualFactory.SetGlow(flash, 2.4f);
            VisualFactory.Emit(sparks, transform.position, new Color(0.85f, 0.95f, 1f), 26);

            var center = new Vector2(0.05f, -0.04f) - from * 0.08f;
            int n = CutAngles.Length;
            var shards = new Transform[n];
            var renderers = new SpriteRenderer[n];
            var vel = new Vector2[n];
            var spin = new float[n];
            var rng = new System.Random(Mathf.RoundToInt(transform.position.x * 97f + transform.position.y * 131f));
            for (int i = 0; i < n; i++)
            {
                Vector2 a = OnOutline(CutAngles[i]), b = OnOutline(CutAngles[(i + 1) % n]);
                Vector2 c = (center + a + b) / 3f;
                var sr = VisualFactory.Sprite(transform, "Shard", ShaderQuad.Get(QuadSize), theme.iceRocketMaterial, Color.white, Order + 1);
                sr.transform.localPosition = c;
                var mpb = new MaterialPropertyBlock();
                mpb.SetFloat(KindId, 1f);
                mpb.SetFloat(QuadSizeId, QuadSize);
                mpb.SetVector(AId, center - c);
                mpb.SetVector(BId, a - c);
                mpb.SetVector(CId, b - c);
                mpb.SetColor(LineColorId, LineColor(theme));
                mpb.SetColor(IceTopId, IceTop);
                mpb.SetColor(IceBottomId, IceBottom);
                sr.SetPropertyBlock(mpb);
                shards[i] = sr.transform;
                renderers[i] = sr;
                Vector2 outward = (c - center).normalized;
                float speed = 1.5f + (float)rng.NextDouble() * 1.3f;
                vel[i] = (outward * 0.85f - from * 0.35f).normalized * speed + Vector2.up * 0.5f;
                spin[i] = ((float)rng.NextDouble() * 2f - 1f) * 420f;
            }

            const float Duration = 0.7f;
            for (float t = 0f; t < Duration; t += Time.deltaTime)
            {
                float k = t / Duration;
                flash.color = Color.white.WithAlpha((1f - k) * (1f - k) * 0.9f);
                flash.transform.localScale = Vector3.one * Mathf.Lerp(1.1f, 2.2f, k);
                halo.color = halo.color.WithAlpha(0.14f * (1f - k));
                for (int i = 0; i < n; i++)
                {
                    vel[i] += Vector2.down * 4.5f * Time.deltaTime;
                    shards[i].localPosition += (Vector3)(vel[i] * Time.deltaTime);
                    shards[i].localRotation *= Quaternion.Euler(0f, 0f, spin[i] * Time.deltaTime);
                    shards[i].localScale = Vector3.one * Mathf.Lerp(1f, 0.55f, k);
                    renderers[i].color = Color.white.WithAlpha(1f - k * k);
                }
                yield return null;
            }
            for (int i = 0; i < n; i++) Destroy(shards[i].gameObject);
            Destroy(flash.gameObject);
            halo.enabled = false;
        }

        /// <summary>Point on the block's outline in the given direction (corner rounding ignored, shards overlap it).</summary>
        static Vector2 OnOutline(float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            var d = new Vector2(Mathf.Cos(r), Mathf.Sin(r));
            return d * (Half / Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)));
        }
    }

    /// <summary>Plain square sprites (one per size) for shader-drawn pieces.</summary>
    public static class ShaderQuad
    {
        static readonly System.Collections.Generic.Dictionary<float, Sprite> quads = new();

        public static Sprite Get(float size)
        {
            if (quads.TryGetValue(size, out var s) && s) return s;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "bb_quad", filterMode = FilterMode.Point };
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply(false, true);
            s = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f / size, 0, SpriteMeshType.FullRect);
            s.name = "bb_quad_" + size;
            quads[size] = s;
            return s;
        }
    }
}
