using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// One end of a portal pair. A beam entering from any side leaves the partner's center in the
    /// same direction it was traveling. Portals have no facing and work both ways. The pair is shown by
    /// the shape (see <see cref="PortalVisual"/>).
    /// </summary>
    public class Portal : Piece
    {
        /// <summary>Pair index (0 = circle, 1 = diamond, 2 = hexagon).</summary>
        public int Pair { get; private set; }

        /// <summary>The other portal of the pair (null if the level has no partner for it).</summary>
        public Portal Partner { get; set; }

        /// <summary>Sorting orders: halo, then the tunnel over the beams that end in it.</summary>
        public const int OrderBase = 8;

        protected override void OnSetup(PieceSpec spec)
        {
            Pair = Mathf.Clamp(spec.pair, 0, 2);
            PortalVisual.Build(transform, Theme, (PortalVisual.Shape)Pair, OrderBase);
        }
    }
}
