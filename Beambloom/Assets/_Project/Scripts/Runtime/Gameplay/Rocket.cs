using System.Collections;
using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// A small rocket that flies the way its nose points. Light reaching it from any side lights the fuse:
    /// after a short fizz it takes off, its cell empties (beams pass there from then on), and it breaks the
    /// ice of the first frozen flower on its line. It flies over every other piece.
    /// </summary>
    public class Rocket : Piece
    {
        const float QuadSize = 1f;
        const float Scale = 1.22f;
        const int Order = 14;
        const float FuseTime = 0.55f;
        const float Acceleration = 30f, MaxSpeed = 11f;
        static readonly Vector2 NozzleLocal = new(0f, -0.29f * Scale);

        static readonly int KindId = Shader.PropertyToID("_Kind");
        static readonly int QuadSizeId = Shader.PropertyToID("_QuadSize");
        static readonly int LineColorId = Shader.PropertyToID("_LineColor");
        static readonly int FillId = Shader.PropertyToID("_Fill");
        static readonly int WindowId = Shader.PropertyToID("_Window");
        static readonly int LitId = Shader.PropertyToID("_Lit");
        static readonly int ScaleId = Shader.PropertyToID("_Scale");

        public Dir Direction { get; private set; }
        public bool Ignited { get; private set; }

        /// <summary>Where a beam traveling in <paramref name="beamDir"/> stops, measured back from the rocket's center:
        /// under the hull, which is long along the flight line and narrow across it.</summary>
        public float HitInset(Vector2Int beamDir) => beamDir == Direction.ToVector() || beamDir == -Direction.ToVector() ? 0.24f : 0.1f;

        Transform body;
        SpriteRenderer hull, flame, halo;
        MaterialPropertyBlock mpb;
        ParticleSystem sparks, trail;
        Color flameColor;

        protected override void OnSetup(PieceSpec spec)
        {
            Direction = spec.direction;
            if (!GetComponent<PixelSnap>()) gameObject.AddComponent<PixelSnap>();

            halo = VisualFactory.Sprite(transform, "Halo", Theme.GlowSprite, Theme.glowMaterial, Theme.glassRim.WithAlpha(0.12f), Order - 2, 1.35f);
            VisualFactory.SetGlow(halo, 1.1f);

            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            body.localRotation = Quaternion.Euler(0f, 0f, Angle(Direction));

            flameColor = Theme.yellow;
            flame = VisualFactory.Sprite(body, "Flame", ProceduralArt.Flame, Theme.glowMaterial, flameColor.WithAlpha(0f), Order - 1, 0.3f);
            flame.transform.localPosition = NozzleLocal + new Vector2(0f, -0.01f);
            VisualFactory.SetGlow(flame, 2.2f);

            hull = VisualFactory.Sprite(body, "Hull", ShaderQuad.Get(QuadSize), Theme.iceRocketMaterial, Color.white, Order);
            mpb = new MaterialPropertyBlock();
            mpb.SetFloat(KindId, 2f);
            mpb.SetFloat(QuadSizeId, QuadSize);
            var line = Theme.glassRim * Theme.glassRimIntensity;
            line.a = 1f;
            mpb.SetColor(LineColorId, line);
            mpb.SetColor(FillId, Theme.pieceDark);
            mpb.SetColor(WindowId, Theme.glassTint);
            mpb.SetFloat(LitId, 0f);
            mpb.SetFloat(ScaleId, Scale);
            hull.SetPropertyBlock(mpb);

            sparks = VisualFactory.CreateBurst(transform, Theme, Order + 2, 0.4f, 1.6f, 0.025f, 0.06f, 0.2f, 0.5f, 2.6f);
            trail = VisualFactory.CreateBurst(Board.transform, Theme, Order - 3, 0.05f, 0.4f, 0.04f, 0.11f, 0.3f, 0.7f, 2.0f);
        }

        static float Angle(Dir d) => d switch { Dir.Right => -90f, Dir.Down => 180f, Dir.Left => 90f, _ => 0f };

        Vector3 NozzleWorld => body.TransformPoint(NozzleLocal);

        /// <summary>Light reaches the rocket in <paramref name="delay"/> seconds: light the fuse (once).</summary>
        public void Ignite(float delay)
        {
            if (Ignited) return;
            Ignited = true;
            StartCoroutine(Fly(delay));
        }

        IEnumerator Fly(float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);

            // Fuse: the window warms up, sparks fizz at the nozzle, the rocket trembles.
            Vector3 home = transform.position;
            float nextSpark = 0f;
            for (float t = 0f; t < FuseTime; t += Time.deltaTime)
            {
                float k = t / FuseTime;
                mpb.SetFloat(LitId, k);
                hull.SetPropertyBlock(mpb);
                flame.color = flameColor.WithAlpha(0.35f * k);
                flame.transform.localScale = Vector3.one * (0.18f + 0.06f * Mathf.Sin(t * 60f));
                if (t >= nextSpark) { VisualFactory.Emit(sparks, NozzleWorld, flameColor, 2); nextSpark = t + 0.05f; }
                float shake = 0.012f * k;
                body.localPosition = new Vector3(Mathf.Sin(t * 83f) * shake, Mathf.Cos(t * 71f) * shake, 0f);
                yield return null;
            }
            body.localPosition = Vector3.zero;
            mpb.SetFloat(LitId, 1f);
            hull.SetPropertyBlock(mpb);

            // Lift off: the cell is free from now on.
            var crystal = Board.FindIce(Cell, Direction);
            Vector3 dir = (Vector2)Direction.ToVector();
            Vector3 end = crystal ? crystal.transform.position - dir * IceVisual.Half : home + dir * 30f;
            Board.RocketLaunched(this);
            halo.enabled = false;
            var snap = GetComponent<PixelSnap>();
            if (snap) snap.enabled = false;

            float speed = 0f, travelled = 0f, total = Vector3.Distance(home, end);
            nextSpark = 0f;
            float time = 0f;
            while (travelled < total)
            {
                speed = Mathf.Min(MaxSpeed, speed + Acceleration * Time.deltaTime);
                travelled = Mathf.Min(total, travelled + speed * Time.deltaTime);
                transform.position = home + dir * travelled;
                time += Time.deltaTime;
                flame.color = flameColor.WithAlpha(0.95f);
                flame.transform.localScale = Vector3.one * (0.42f + 0.07f * Mathf.Sin(time * 55f));
                if (time >= nextSpark) { VisualFactory.Emit(trail, NozzleWorld, flameColor, 2); nextSpark = time + 0.018f; }
                yield return null;
            }

            // Impact.
            hull.enabled = false;
            flame.enabled = false;
            VisualFactory.Emit(sparks, transform.position, flameColor, 18);
            if (crystal) crystal.Thaw(-(Vector2)dir);
            yield return new WaitForSeconds(1.2f);
            gameObject.SetActive(false);
        }
    }
}
