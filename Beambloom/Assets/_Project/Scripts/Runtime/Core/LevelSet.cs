using System.Collections.Generic;
using UnityEngine;

namespace Beambloom
{
    /// <summary>The list of levels in play order.</summary>
    [CreateAssetMenu(menuName = "Beambloom/Level Set", fileName = "LevelSet")]
    public class LevelSet : ScriptableObject
    {
        public List<LevelData> levels = new();
    }
}
