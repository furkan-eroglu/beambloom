using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Beambloom
{
    /// <summary>Level flow: load → play → flower blooms → "next" → soft transition to the next level.</summary>
    public class LevelManager : MonoBehaviour
    {
        const string ProgressKey = "beambloom.level";

        [SerializeField] Theme theme;
        [SerializeField] LevelSet levelSet;
        [SerializeField] Board board;
        [SerializeField] LevelHud hud;
        [SerializeField] CameraFitter cameraFitter;
        [SerializeField] MainMenu menu;

        int index;
        SpriteRenderer fader;
        bool busy, solvedWaiting;

        void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
        }

        void Start()
        {
            fader = VisualFactory.Sprite(cameraFitter.transform, "Fader", ProceduralArt.Pixel, theme.spriteMaterial, theme.backgroundBottom, 1000, 400f);
            fader.transform.localPosition = new Vector3(0f, 0f, 1f);

            board.Solved += OnSolved;
            hud.BackRequested += OnBackRequested;
            board.IgnoreTap = hud.IsOverButton;
            index = Mathf.Clamp(PlayerPrefs.GetInt(ProgressKey, 0), 0, levelSet.levels.Count - 1);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || UNITY_STANDALONE
            if (AutoTest.StartLevelOverride >= 0) index = Mathf.Clamp(AutoTest.StartLevelOverride, 0, levelSet.levels.Count - 1);
#endif

            bool showMenu = menu != null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || UNITY_STANDALONE
            // Scripted level tests and the icon renderer go straight to the board.
            if (AutoTest.StartLevelOverride >= 0 || IconStudio.Active || BeamTestStage.Active || PortalPreview.Active) showMenu = false;
#endif
            if (showMenu) StartCoroutine(MenuRoutine());
            else
            {
                if (menu) menu.Hide();
                StartCoroutine(LoadRoutine(index, true));
            }
        }

        IEnumerator MenuRoutine(bool map = false)
        {
            busy = true;
            board.InputLocked = true;
            hud.HideNext();
            hud.gameObject.SetActive(false);
            board.gameObject.SetActive(false); // the menu draws over the empty backdrop
            int chosen = -1;
            void OnPlay() => chosen = index;
            void OnChosen(int i) => chosen = i;
            menu.PlayRequested += OnPlay;
            menu.LevelChosen += OnChosen;
            if (map) menu.ShowMap(index, levelSet.levels.Count);
            else menu.Show(index, levelSet.levels.Count);
            yield return Fade(0f, map ? 0.5f : 0.9f);
            while (chosen < 0) yield return null;
            menu.PlayRequested -= OnPlay;
            menu.LevelChosen -= OnChosen;

            yield return Fade(1f, 0.5f);
            menu.Hide();
            index = Mathf.Clamp(chosen, 0, levelSet.levels.Count - 1);
            board.gameObject.SetActive(true);
            hud.gameObject.SetActive(true);
            yield return LoadRoutine(index, true);
        }

        /// <summary>Leaves the level for the LEVELS map (HUD back button).</summary>
        void OnBackRequested()
        {
            if (menu == null || busy && !solvedWaiting) return;
            StopAllCoroutines();
            StartCoroutine(BackRoutine());
        }

        IEnumerator BackRoutine()
        {
            PlayLog.End("left");
            busy = true;
            solvedWaiting = false;
            board.InputLocked = true;
            AudioManager.Instance?.PlayClick();
            yield return Fade(1f, 0.4f);
            yield return MenuRoutine(true);
        }

        void OnDestroy()
        {
            if (board) board.Solved -= OnSolved;
            if (hud) hud.BackRequested -= OnBackRequested;
        }

        IEnumerator LoadRoutine(int i, bool first)
        {
            busy = true;
            board.InputLocked = true;
            if (!first) yield return Fade(1f, 0.45f);

#if UNITY_EDITOR || DEVELOPMENT_BUILD || UNITY_STANDALONE
            if (IconStudio.Active)
            {
                // App icon render: a staged scene, no HUD, framed tightly.
                IconStudio.Build(board, theme, cameraFitter);
                hud.gameObject.SetActive(false);
                fader.color = fader.color.WithAlpha(0f);
                busy = false;
                yield break;
            }
            if (PortalPreview.Active)
            {
                PortalPreview.Build(board, theme, cameraFitter);
                hud.gameObject.SetActive(false);
                fader.color = fader.color.WithAlpha(0f);
                busy = false;
                yield break;
            }
            if (BeamTestStage.Active)
            {
                // Beam measuring stage: every beam color side by side, no HUD.
                BeamTestStage.Build(board, theme, cameraFitter);
                hud.gameObject.SetActive(false);
                fader.color = fader.color.WithAlpha(0f);
                busy = false;
                yield break;
            }
#endif
            board.Build(levelSet.levels[i], theme);
            PlayLog.Begin(i, levelSet.levels[i].name);
            cameraFitter.SetContent(board.Size, board.transform.position);
            hud.Setup(theme, levelSet.levels.Count, i, cameraFitter, menu ? menu.TitleFont : null, menu ? menu.BodyFont : null);

            yield return Fade(0f, first ? 1.0f : 0.55f);
            busy = false;
        }

        IEnumerator Fade(float target, float duration)
        {
            float start = fader.color.a;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                fader.color = fader.color.WithAlpha(Mathf.Lerp(start, target, Ease.InOutSine(Mathf.Clamp01(t / duration))));
                yield return null;
            }
            fader.color = fader.color.WithAlpha(target);
        }

        void OnSolved()
        {
            PlayLog.End("solved");
            StartCoroutine(SolvedRoutine());
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) PlayLog.Pause();
            else PlayLog.Resume();
        }

        void OnApplicationQuit() => PlayLog.End("quit");

        IEnumerator SolvedRoutine()
        {
            int nextIndex = (index + 1) % levelSet.levels.Count;
            bool saveProgress = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || UNITY_STANDALONE
            saveProgress = !AutoTest.Active;
#endif
            if (saveProgress)
            {
                PlayerPrefs.SetInt(ProgressKey, nextIndex);
                PlayerPrefs.Save();
                Progress.MarkCompleted(index);
            }
            solvedWaiting = true;

            yield return new WaitForSeconds(1.6f);
            hud.ShowNext();
            yield return new WaitForSeconds(0.25f);
            // A tap on the HUD's back button leaves for the map instead of continuing.
            while (!PressedThisFrame() || PointerOverHud()) yield return null;

            solvedWaiting = false;
            AudioManager.Instance?.PlayUi();
            hud.HideNext();
            index = nextIndex;
            yield return LoadRoutine(index, false);
        }

        static bool simulatedPress;

        /// <summary>Acts like a tap on the next frame (used by the PC auto-test).</summary>
        public static void SimulatePress() => simulatedPress = true;

        bool PointerOverHud()
        {
            var p = Pointer.current;
            if (p == null) return false;
            var cam = cameraFitter.GetComponent<Camera>();
            return hud.IsOverButton(cam.ScreenToWorldPoint(p.position.ReadValue()));
        }

        static bool PressedThisFrame()
        {
            if (simulatedPress)
            {
                simulatedPress = false;
                return true;
            }
            var p = Pointer.current;
            return p != null && p.press.wasPressedThisFrame;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || UNITY_STANDALONE
        void Update()
        {
            // Test shortcuts (editor + PC build; not on mobile): N = next level, R = restart level.
            var kb = Keyboard.current;
            if (kb == null || busy) return;
            if (kb.nKey.wasPressedThisFrame)
            {
                StopAllCoroutines();
                PlayLog.End("skipped");
                index = (index + 1) % levelSet.levels.Count;
                StartCoroutine(LoadRoutine(index, false));
            }
            else if (kb.rKey.wasPressedThisFrame)
            {
                StopAllCoroutines();
                StartCoroutine(LoadRoutine(index, false));
            }
        }
#endif
    }
}
