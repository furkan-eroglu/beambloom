using System;
using System.Collections.Generic;
using UnityEngine;

namespace Beambloom
{
    [Serializable]
    public class PieceSpec
    {
        public PieceType type;

        [Tooltip("Grid cell (0,0 = bottom left)")]
        public Vector2Int cell;

        [Tooltip("Light source: the direction the beam leaves in. Rocket: the direction it flies.")]
        public Dir direction;

        [Tooltip("Mirror only: 0 = —, 1 = /, 2 = |, 3 = \\  (each tap +45°)")]
        [Range(0, 3)]
        public int rotation;

        [Tooltip("Mirror only: can the player rotate it?")]
        public bool rotatable = true;

        [Tooltip("Source: beam color. Crystal: colors needed to bloom (None = any light).")]
        public BeamColor color;

        [Tooltip("Portal only: which pair it belongs to (0 = circle, 1 = diamond, 2 = hexagon). Exactly two portals share a pair.")]
        [Range(0, 2)]
        public int pair;

        [Tooltip("Crystal only: starts frozen in ice (a rocket has to break it first).")]
        public bool iced;
    }

    /// <summary>A single level: grid size + pieces.</summary>
    [CreateAssetMenu(menuName = "Beambloom/Level", fileName = "Level_")]
    public class LevelData : ScriptableObject
    {
        [Min(2)] public int width = 6;
        [Min(2)] public int height = 9;
        public List<PieceSpec> pieces = new();
    }
}
