#if UNITY_EDITOR || DEVELOPMENT_BUILD || UNITY_STANDALONE
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Beambloom
{
    /// <summary>
    /// PC-only stage for rendering the app icon with the real in-game pieces.
    /// Launch with: -bbicon z|stairs|u [-bbiconmode full|bg|black|white|mono] [-bbiconfill 0.78] [-bbiconcircle 0.3]
    /// (combine with -bbtest "w 9; s icon; q" to save it).
    ///   full  = complete icon (background + pieces)
    ///   bg    = background only (Android adaptive background layer)
    ///   black / white = pieces over a flat matte; two renders give the transparent foreground layer
    ///   mono  = pieces over black without bloom, the source of the Android themed (monochrome) icon
    /// The beam and flower are white (the flower blooms in the white pearl tones, like in the game).
    /// </summary>
    public static class IconStudio
    {
        const float FlowerRadius = 0.8f, MirrorRadius = 0.45f;

        public static string Layout { get; private set; }
        public static string Mode { get; private set; }
        public static bool Active => Layout != null;

        /// <summary>Share of the icon the pieces span (lower = more margin, e.g. for Android's circular crop).</summary>
        static float contentFill = 0.78f;

        /// <summary>When set, the pieces are fitted inside a circle of this radius (share of the icon size)
        /// instead of a square; used for Android adaptive layers whose safe zone is a circle.</summary>
        static float circleRadius = -1f;

        struct Stage
        {
            public int size;
            public PieceSpec[] pieces;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            Layout = AutoTest.GetArg("-bbicon");
            Mode = AutoTest.GetArg("-bbiconmode") ?? "full";
            string fill = AutoTest.GetArg("-bbiconfill");
            if (fill != null && float.TryParse(fill, NumberStyles.Float, CultureInfo.InvariantCulture, out float f))
                contentFill = Mathf.Clamp(f, 0.2f, 1f);
            string circle = AutoTest.GetArg("-bbiconcircle");
            if (circle != null && float.TryParse(circle, NumberStyles.Float, CultureInfo.InvariantCulture, out float cr) && cr > 0f)
                circleRadius = Mathf.Clamp(cr, 0.1f, 0.5f);
        }

        static PieceSpec Source(int x, int y, Dir d, BeamColor c = BeamColor.White) => new() { type = PieceType.Source, cell = new Vector2Int(x, y), direction = d, color = c };
        static PieceSpec Mirror(int x, int y, int rot) => new() { type = PieceType.Mirror, cell = new Vector2Int(x, y), rotation = rot, rotatable = true };
        static PieceSpec Flower(int x, int y) => new() { type = PieceType.Crystal, cell = new Vector2Int(x, y), color = BeamColor.White };

        static Stage Get(string name) => name switch
        {
            // Enters top-left, drops down, runs right into a flower at the bottom-right.
            "z" => new Stage
            {
                size = 8,
                pieces = new[] { Source(0, 4, Dir.Right), Mirror(2, 4, 3), Mirror(2, 2, 3), Flower(4, 2) }
            },
            // Enters from the top, turns along the bottom and climbs to a flower at the top-right.
            "u" => new Stage
            {
                size = 9,
                pieces = new[] { Source(2, 8, Dir.Down), Mirror(2, 2, 3), Mirror(4, 2, 1), Flower(4, 4) }
            },
            // Dev check: beams stopping on other light sources (head-on and from the side).
            "blocktest" => new Stage
            {
                size = 6,
                pieces = new[]
                {
                    Source(0, 3, Dir.Right), Source(5, 3, Dir.Left, BeamColor.Purple),
                    Source(2, 0, Dir.Up, BeamColor.Cyan), Source(2, 5, Dir.Right),
                    Mirror(0, 5, 0), Flower(5, 0)
                }
            },
            // Staircase (chosen app icon): enters bottom-left, climbs to a flower at the top-right.
            _ => new Stage
            {
                size = 8,
                pieces = new[] { Source(0, 2, Dir.Right), Mirror(2, 2, 1), Mirror(2, 4, 1), Flower(4, 4) }
            }
        };

        public static void Build(Board board, Theme theme, CameraFitter fitter)
        {
            var stage = Get(Layout);
            var level = ScriptableObject.CreateInstance<LevelData>();
            level.name = "Icon_" + Layout;
            level.width = level.height = stage.size;
            // The background layer has no pieces at all.
            level.pieces = Mode == "bg" ? new List<PieceSpec>() : new List<PieceSpec>(stage.pieces);

            var iconTheme = Object.Instantiate(theme);
            BeamView.Shimmer = false; // a still image: no frozen ripple along the beam
            board.Build(level, iconTheme);
            board.InputLocked = true;

            bool matte = Mode == "black" || Mode == "white" || Mode == "mono";
            if (matte)
            {
                var bg = fitter.GetComponent<BackgroundView>();
                if (bg) bg.SetHidden(true);
                var cam = fitter.GetComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Mode == "white" ? Color.white : Color.black;
                // The screen-edge vignette would darken the white matte and break the alpha extraction.
                var volume = Object.FindAnyObjectByType<Volume>();
                if (volume && volume.profile.TryGet(out Vignette v)) v.active = false;
                // Themed (monochrome) icon source: no bloom haze, so petals and their outlines stay crisp.
                if (Mode == "mono" && volume && volume.profile.TryGet(out Bloom bloom)) bloom.active = false;

                // Solid mirror bodies in the themed icon: the translucent glass would otherwise drop out
                // and leave only a thin outline that disappears at small sizes.
                if (Mode == "mono") board.gameObject.AddComponent<MonoGlowHider>();
                if (Mode == "mono")
                    foreach (var m in board.GetComponentsInChildren<Mirror>())
                    foreach (var sr in m.GetComponentsInChildren<SpriteRenderer>())
                        if (sr.name == "Body")
                        {
                            sr.sprite = ProceduralArt.MirrorSolid;
                            sr.color = Color.white;
                        }
            }

            // Frame the mirrors + flower so they fill only the middle of the icon: iOS rounds the corners
            // and Android adaptive icons crop to a circle. The source stays outside, so the beam
            // appears to enter from the edge.
            var bounds = new Rect();
            bool first = true;
            foreach (var spec in stage.pieces)
            {
                if (spec.type == PieceType.Source) continue;
                float r = spec.type == PieceType.Crystal ? FlowerRadius : MirrorRadius;
                Vector2 c = board.CellToWorld(spec.cell);
                var b = Rect.MinMaxRect(c.x - r, c.y - r, c.x + r, c.y + r);
                bounds = first ? b : Rect.MinMaxRect(Mathf.Min(bounds.xMin, b.xMin), Mathf.Min(bounds.yMin, b.yMin),
                    Mathf.Max(bounds.xMax, b.xMax), Mathf.Max(bounds.yMax, b.yMax));
                first = false;
            }
            if (circleRadius > 0f)
            {
                // Smallest circle around the box center that holds every piece.
                float reach = 0f;
                foreach (var spec in stage.pieces)
                {
                    if (spec.type == PieceType.Source) continue;
                    float r = spec.type == PieceType.Crystal ? FlowerRadius : MirrorRadius;
                    reach = Mathf.Max(reach, Vector2.Distance(board.CellToWorld(spec.cell), bounds.center) + r);
                }
                // The frame is 2 * halfHeight wide; the circle must be circleRadius of that.
                fitter.SetOverride(bounds.center, reach / (2f * circleRadius));
            }
            else
                fitter.SetOverride(bounds.center, Mathf.Max(bounds.width, bounds.height) * 0.5f / contentFill);
        }
    }

    /// <summary>
    /// Themed (monochrome) icon: the beam glow, halos and rings are drawn as soft sprites, not by bloom,
    /// so they are hidden by name every frame (beams and the flower ring appear after the first solve).
    /// </summary>
    sealed class MonoGlowHider : MonoBehaviour
    {
        static readonly HashSet<string> Hidden = new HashSet<string>
        {
            "Glow", "Halo", "InnerGlow", "Ring", "CoreGlow", "Lit", "Dim", "Outline", "TouchHalo", "PinGlow"
        };

        void LateUpdate()
        {
            foreach (var r in GetComponentsInChildren<Renderer>())
                if (r.enabled && Hidden.Contains(r.gameObject.name)) r.enabled = false;
        }
    }
}
#endif
