using System;
using UnityEngine;

namespace Beambloom
{
    /// <summary>Beam colors. A crystal can require more than one color (flags).</summary>
    [Flags]
    public enum BeamColor
    {
        None = 0,
        Purple = 1,
        Cyan = 2,
        Yellow = 4,
        White = 8,
        Green = 16,
        Red = 32
    }

    public enum Dir
    {
        Up = 0,
        Right = 1,
        Down = 2,
        Left = 3
    }

    public enum PieceType
    {
        Source,
        Mirror,
        Blocker,
        Crystal,
        Portal,
        Rocket
    }

    public static class DirUtil
    {
        static readonly Vector2Int[] Vectors = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

        public static Vector2Int ToVector(this Dir d) => Vectors[(int)d];

        /// <summary>The direction of a unit grid step.</summary>
        public static Dir FromVector(Vector2Int v) =>
            v.y > 0 ? Dir.Up : v.x > 0 ? Dir.Right : v.y < 0 ? Dir.Down : Dir.Left;
    }

    public static class BeamColorUtil
    {
        public static readonly BeamColor[] All = { BeamColor.Purple, BeamColor.Cyan, BeamColor.Yellow, BeamColor.White, BeamColor.Green, BeamColor.Red };

        public static int Count(BeamColor mask)
        {
            int n = 0;
            foreach (var c in All)
                if ((mask & c) != 0) n++;
            return n;
        }

        /// <summary>Returns the first single color in the mask (sources are single-colored).</summary>
        public static BeamColor First(BeamColor mask)
        {
            foreach (var c in All)
                if ((mask & c) != 0) return c;
            return BeamColor.None;
        }
    }
}
