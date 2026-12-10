using UnityEngine;

namespace Beambloom
{
    /// <summary>Common base of every piece on the grid.</summary>
    public abstract class Piece : MonoBehaviour
    {
        public Vector2Int Cell { get; private set; }
        protected Theme Theme { get; private set; }
        protected Board Board { get; private set; }

        public void Setup(Board board, Theme theme, PieceSpec spec)
        {
            Board = board;
            Theme = theme;
            Cell = spec.cell;
            OnSetup(spec);
        }

        protected abstract void OnSetup(PieceSpec spec);
    }
}
