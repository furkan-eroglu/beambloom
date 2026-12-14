#if UNITY_EDITOR || DEVELOPMENT_BUILD || UNITY_STANDALONE
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// PC-only scripted test runner that drives the game without the real mouse.
    /// Launch with: -bbtest "t 3 7; w 0.5; s shot; n; q" [-bblevel 2] [-bbout C:/path]
    ///   t x y  = tap the mirror on cell (x, y)
    ///   w sec  = wait
    ///   s name [k] = save a screenshot (name.png) into the output folder, optionally k-times supersized
    ///   n      = press "continue" after a solved level
    ///   m name = click a main-menu button (play, levels, settings, sound)
    ///   q      = quit
    /// </summary>
    public class AutoTest : MonoBehaviour
    {
        /// <summary>Level index forced by -bblevel, or -1.</summary>
        public static int StartLevelOverride { get; private set; } = -1;

        /// <summary>True while a scripted test runs (progress is not saved).</summary>
        public static bool Active { get; private set; }

        string script, outDir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            string level = GetArg("-bblevel");
            if (level != null && int.TryParse(level, out int l)) StartLevelOverride = l;

            string s = GetArg("-bbtest");
            if (s == null) return;
            Active = true;
            Application.runInBackground = true;
            var go = new GameObject("AutoTest");
            DontDestroyOnLoad(go);
            var t = go.AddComponent<AutoTest>();
            t.script = s;
            t.outDir = GetArg("-bbout") ?? Application.persistentDataPath;
        }

        internal static string GetArg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == name) return args[i + 1];
            return null;
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(outDir);
            Board board = null;
            while (board == null)
            {
                board = FindAnyObjectByType<Board>(FindObjectsInactive.Include);
                yield return null;
            }

            foreach (var raw in script.Split(';'))
            {
                var a = raw.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (a.Length == 0) continue;
                switch (a[0])
                {
                    case "t":
                        board.TapCell(new Vector2Int(int.Parse(a[1]), int.Parse(a[2])));
                        break;
                    case "w":
                        yield return new WaitForSecondsRealtime(float.Parse(a[1], CultureInfo.InvariantCulture));
                        break;
                    case "s":
                        yield return new WaitForEndOfFrame();
                        ScreenCapture.CaptureScreenshot(Path.Combine(outDir, a[1] + ".png"), a.Length > 2 ? int.Parse(a[2]) : 1);
                        yield return null;
                        break;
                    case "r":
                        // r name W H: render the main camera straight into a W x H texture (same aspect as the
                        // window) so beam pixel masks are built for that resolution, unlike an upscaled capture.
                        yield return RenderShot(Path.Combine(outDir, a[1] + ".png"), int.Parse(a[2]), int.Parse(a[3]));
                        break;
                    case "m":
                        if (MainMenu.Instance) MainMenu.Instance.SimulateClick(a[1]);
                        break;
                    case "h":
                        var hud = FindAnyObjectByType<LevelHud>(FindObjectsInactive.Include);
                        if (hud) hud.SimulateBack();
                        break;
                    case "n":
                        LevelManager.SimulatePress();
                        break;
                    case "q":
                        yield return new WaitForSecondsRealtime(0.3f);
                        Application.Quit();
                        yield break;
                }
            }
        }

        static IEnumerator RenderShot(string path, int width, int height)
        {
            var cam = Camera.main;
            var rt = new RenderTexture(width, height, 24, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB);
            cam.targetTexture = rt;
            // A few frames so pixel-snapped pieces and beam masks rebuild for the new pixel size.
            for (int i = 0; i < 3; i++) yield return null;
            yield return new WaitForEndOfFrame();
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Destroy(tex);
            rt.Release();
            Destroy(rt);
        }
    }
}
#endif
