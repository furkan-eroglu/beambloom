using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// Level progress: how many levels have been completed in order. Level i is unlocked when every
    /// level before it is completed (i &lt;= Completed).
    /// </summary>
    public static class Progress
    {
        const string CompletedKey = "beambloom.completed";

        static int? overrideCompleted;

        public static int Completed => overrideCompleted ?? PlayerPrefs.GetInt(CompletedKey, 0);

        public static bool IsCompleted(int level) => level < Completed;
        public static bool IsUnlocked(int level) => level <= Completed;

        /// <summary>Records that <paramref name="level"/> was finished (never lowers progress).</summary>
        public static void MarkCompleted(int level)
        {
            if (overrideCompleted != null || level + 1 <= Completed) return;
            PlayerPrefs.SetInt(CompletedKey, level + 1);
            PlayerPrefs.Save();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || UNITY_STANDALONE
        /// <summary>PC test hook: -bbcompleted N shows N completed levels without touching saved progress.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            string arg = AutoTest.GetArg("-bbcompleted");
            if (arg != null && int.TryParse(arg, out int n)) overrideCompleted = Mathf.Max(0, n);
        }
#endif
    }
}
