#if UNITY_EDITOR || DEVELOPMENT_BUILD || UNITY_STANDALONE
using System.Collections.Generic;
using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// PC-only portal test board. Launch with: -bbportal 1
    /// Three beams (white, yellow, purple) each turn at a mirror into one portal and leave its partner in the
    /// same direction: circle (4,4)->(2,10), diamond (3,7)->(5,3), hexagon (3,11)->(6,5).
    /// No beam enters a portal at the start; each solving mirror is one tap away: "t 1 4; t 5 7; t 3 12" (any order) solves it.
    /// -bbflat: flat background without stars, dust or beam motes (for pixel measurements);
    /// -bbnobloom (with -bbflat): bloom off as well.
    /// </summary>
    public static class PortalPreview
    {
        public static bool Active { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init() => Active = AutoTest.GetArg("-bbportal") != null;

        static bool HasArg(string arg) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), arg) >= 0;

        static PieceSpec Source(int x, int y, Dir d, BeamColor c) => new() { type = PieceType.Source, cell = new Vector2Int(x, y), direction = d, color = c };
        static PieceSpec Mirror(int x, int y, int rot) => new() { type = PieceType.Mirror, cell = new Vector2Int(x, y), rotation = rot, rotatable = true };
        static PieceSpec Flower(int x, int y, BeamColor c) => new() { type = PieceType.Crystal, cell = new Vector2Int(x, y), color = c };
        static PieceSpec Portal(int x, int y, int pair) => new() { type = PieceType.Portal, cell = new Vector2Int(x, y), pair = pair };

        public static void Build(Board board, Theme theme, CameraFitter fitter)
        {
            var level = ScriptableObject.CreateInstance<LevelData>();
            level.name = "PortalTest";
            level.width = 8;
            level.height = 14;
            level.pieces = new List<PieceSpec>
            {
                // White: up from (1,2); mirror (1,4) turns it right into the circle (4,4); out of (2,10) to the right.
                Source(1, 2, Dir.Up, BeamColor.White), Mirror(1, 4, 0), Portal(4, 4, 0), Portal(2, 10, 0),
                Flower(6, 10, BeamColor.White),
                // Yellow: down from (5,8); mirror (5,7) turns it left into the diamond (3,7); out of (5,3) to the left,
                // then mirror (3,3) turns it down into its flower.
                Source(5, 8, Dir.Down, BeamColor.Yellow), Mirror(5, 7, 0), Portal(3, 7, 1), Portal(5, 3, 1),
                Mirror(3, 3, 1), Flower(3, 1, BeamColor.Yellow),
                // Purple: left from (6,12); mirror (3,12) turns it down into the hexagon (3,11); out of (6,5) downward.
                Source(6, 12, Dir.Left, BeamColor.Purple), Mirror(3, 12, 0), Portal(3, 11, 2), Portal(6, 5, 2),
                Flower(6, 1, BeamColor.Purple),
            };
            // Nothing stands in the 8 cells around a flower (mirrors there would overlap the open bloom).

            if (AutoTest.GetArg("-bbportal") == "rocket")
            {
                // Rocket test: white turns at (2,3) into the rocket (5,3), which flies up and frees the flower (5,10);
                // then (2,3) and (2,10) send white up and right into it. Close-up row: a rocket per direction and
                // a frozen flower in the bottom row for pixel checks.
                level.name = "RocketTest";
                level.pieces = new List<PieceSpec>
                {
                    Source(2, 1, Dir.Up, BeamColor.White), Mirror(2, 3, 0), Mirror(2, 10, 0),
                    new() { type = PieceType.Rocket, cell = new Vector2Int(5, 3), direction = Dir.Up },
                    new() { type = PieceType.Crystal, cell = new Vector2Int(5, 10), color = BeamColor.White, iced = true },
                    new() { type = PieceType.Rocket, cell = new Vector2Int(1, 6), direction = Dir.Left },
                    new() { type = PieceType.Rocket, cell = new Vector2Int(3, 6), direction = Dir.Down },
                    new() { type = PieceType.Rocket, cell = new Vector2Int(6, 6), direction = Dir.Right },
                };
            }

            if (HasArg("-bbflat"))
            {
                // Measuring: flat background with no stars or dust, so only the pieces differ between pixels.
                var bg = fitter.GetComponent<BackgroundView>();
                if (bg) bg.SetHidden(true);
                var cam = fitter.GetComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = theme.backgroundTop;
                BeamView.Shimmer = false;
                theme = Object.Instantiate(theme);
                theme.beamFlowMotes = false;
                if (HasArg("-bbnobloom"))
                {
                    var volume = Object.FindAnyObjectByType<UnityEngine.Rendering.Volume>();
                    if (volume && volume.profile.TryGet(out UnityEngine.Rendering.Universal.Bloom b)) b.active = false;
                }
            }

            board.Build(level, theme);
            fitter.SetContent(board.Size, board.transform.position);
        }
    }
}
#endif
