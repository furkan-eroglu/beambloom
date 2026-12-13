using System.Collections.Generic;
using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// Keeps a piece's visuals centered on a screen pixel center: the piece itself stays where gameplay puts it,
    /// its child visuals are shifted by less than half a pixel. Every copy of the piece then lands on the pixel
    /// grid the same way and renders pixel for pixel the same (the beams are snapped the same way).
    /// </summary>
    public class PixelSnap : MonoBehaviour
    {
        readonly Dictionary<Transform, Vector3> basePositions = new();
        readonly List<Transform> stale = new();

        void LateUpdate()
        {
            Camera cam = Camera.main;
            if (!cam) return;

            Vector3 pos = transform.position;
            Vector3 sp = cam.WorldToScreenPoint(pos);
            sp.x = Mathf.Floor(sp.x) + 0.5f;
            sp.y = Mathf.Floor(sp.y) + 0.5f;
            Vector3 w = cam.ScreenToWorldPoint(sp);
            Vector3 delta = transform.InverseTransformVector(new Vector3(w.x - pos.x, w.y - pos.y, 0f));

            foreach (Transform child in transform)
            {
                if (!basePositions.TryGetValue(child, out Vector3 basePos))
                    basePositions[child] = basePos = child.localPosition;
                child.localPosition = basePos + delta;
            }

            if (basePositions.Count > transform.childCount)
            {
                stale.Clear();
                foreach (var t in basePositions.Keys) if (!t || t.parent != transform) stale.Add(t);
                foreach (var t in stale) basePositions.Remove(t);
            }
        }
    }
}
