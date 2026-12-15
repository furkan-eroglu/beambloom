using System;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// Play-test log: one CSV line per level attempt (level, outcome, seconds, taps, attempt number),
    /// written to playlog.csv in the app's persistent data folder. Used offline to calibrate the
    /// difficulty bots in Tools/LevelLab against real play. Nothing is sent anywhere.
    /// </summary>
    public static class PlayLog
    {
        const string AttemptKey = "beambloom.attempts.";
        const string Header = "time,level,name,outcome,seconds,taps,attempt";

        static int level = -1;
        static string levelName;
        static int taps;
        static float startedAt, pausedAt = -1f, pausedTotal;

        public static string FilePath => Path.Combine(Application.persistentDataPath, "playlog.csv");

        static bool Enabled
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || UNITY_STANDALONE
                if (AutoTest.Active) return false;
#endif
                return true;
            }
        }

        /// <summary>A level was loaded and play starts now.</summary>
        public static void Begin(int levelIndex, string name)
        {
            End("restart");
            level = levelIndex;
            levelName = name;
            taps = 0;
            startedAt = Time.realtimeSinceStartup;
            pausedAt = -1f;
            pausedTotal = 0f;
        }

        public static void Tap()
        {
            if (level >= 0) taps++;
        }

        /// <summary>Closes the open attempt: "solved", "left" (back to the map), "skipped", "quit", "restart".</summary>
        public static void End(string outcome)
        {
            if (level < 0) return;
            int lv = level;
            level = -1;
            if (!Enabled) return;
            if (pausedAt >= 0f) Resume();
            float seconds = Time.realtimeSinceStartup - startedAt - pausedTotal;
            // An attempt with no taps that ends by restarting is just a reload, not play.
            if (taps == 0 && outcome == "restart") return;

            string key = AttemptKey + lv;
            int attempt = PlayerPrefs.GetInt(key, 0) + 1;
            PlayerPrefs.SetInt(key, attempt);
            PlayerPrefs.Save();

            string line = string.Join(",",
                DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                (lv + 1).ToString(CultureInfo.InvariantCulture),
                levelName,
                outcome,
                seconds.ToString("0.0", CultureInfo.InvariantCulture),
                taps.ToString(CultureInfo.InvariantCulture),
                attempt.ToString(CultureInfo.InvariantCulture));
            try
            {
                bool fresh = !File.Exists(FilePath);
                File.AppendAllText(FilePath, (fresh ? Header + "\n" : "") + line + "\n");
            }
            catch (Exception e)
            {
                Debug.LogWarning("PlayLog: " + e.Message);
            }
        }

        /// <summary>Time with the app in the background does not count as play.</summary>
        public static void Pause()
        {
            if (level >= 0 && pausedAt < 0f) pausedAt = Time.realtimeSinceStartup;
        }

        public static void Resume()
        {
            if (pausedAt < 0f) return;
            pausedTotal += Time.realtimeSinceStartup - pausedAt;
            pausedAt = -1f;
        }
    }
}
