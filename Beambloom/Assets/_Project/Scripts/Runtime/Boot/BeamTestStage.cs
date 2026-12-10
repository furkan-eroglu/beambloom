#if UNITY_EDITOR || DEVELOPMENT_BUILD || UNITY_STANDALONE
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Beambloom
{
    /// <summary>
    /// PC-only measuring stage: one straight beam of every beam color, side by side and far apart, nothing else
    /// on the board, over a flat background with no stars, dust, motes or vignette. Used to check that all beam
    /// colors (beams and light sources) look equally thick and bright.
    /// Launch with: -bbbeamtest (combine with -bbtest "w 4; s beams; q" to save it).
    /// -bbflowers adds a flower of each beam's color at the end of its beam (it blooms), and -bbglowonly hides
    /// every non-glowing sprite (petals, wells, outlines) so only the glow layers are left to measure.
    /// Beams run left to right on rows 1, 3, 5, 7, 9, 11 in BeamColorUtil.All order (-bbbuds: closed flowers instead).
    /// </summary>
    public static class BeamTestStage
    {
        public static bool Active { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init() => Active = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-bbbeamtest") >= 0;

        static bool HasArg(string arg) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), arg) >= 0;

        public static void Build(Board board, Theme theme, CameraFitter fitter)
        {
            var level = ScriptableObject.CreateInstance<LevelData>();
            level.name = "BeamTest";
            level.width = 8;
            level.height = 14;
            var pieces = new List<PieceSpec>();
            int row = 1;
            // -bbbuds: no beams, just one closed flower per color in the middle column (the pre-bloom color hints).
            bool buds = HasArg("-bbbuds");
            foreach (var c in BeamColorUtil.All)
            {
                pieces.Add(buds
                    ? new PieceSpec { type = PieceType.Crystal, cell = new Vector2Int(4, row), color = c }
                    : new PieceSpec { type = PieceType.Source, cell = new Vector2Int(0, row), direction = Dir.Right, color = c });
                row += 2;
            }
            bool flowers = HasArg("-bbflowers");
            if (flowers)
            {
                row = 1;
                foreach (var c in BeamColorUtil.All)
                {
                    pieces.Add(new PieceSpec { type = PieceType.Crystal, cell = new Vector2Int(7, row), color = c });
                    row += 2;
                }
            }
            // A flower no beam reaches, so the board never counts as solved.
            pieces.Add(new PieceSpec { type = PieceType.Crystal, cell = flowers ? new Vector2Int(0, 13) : new Vector2Int(7, 13), color = BeamColor.None });
            level.pieces = pieces;

            BeamView.Shimmer = false; // a still, steady beam for measuring
            var stageTheme = Object.Instantiate(theme);
            stageTheme.beamFlowMotes = false; // no motes drifting along the beams

            // Flat, even background: no gradient, center light, dust or stars, and no screen-edge vignette.
            var bg = fitter.GetComponent<BackgroundView>();
            if (bg) bg.SetHidden(true);
            var cam = fitter.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = theme.backgroundTop;
            var volume = Object.FindAnyObjectByType<Volume>();
            if (volume && volume.profile.TryGet(out Vignette v)) v.active = false;

            board.Build(level, stageTheme);
            board.InputLocked = true;

            if (HasArg("-bbglowonly"))
                foreach (var sr in board.GetComponentsInChildren<SpriteRenderer>(true))
                    if (sr.sharedMaterial != theme.glowMaterial) sr.enabled = false;
        }
    }
}
#endif
