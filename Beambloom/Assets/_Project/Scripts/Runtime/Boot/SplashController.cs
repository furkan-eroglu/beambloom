using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace Beambloom
{
    /// <summary>
    /// Girinci Games intro animation (video + its own sound). The game scene loads in the background meanwhile.
    /// When the video ends (or on a tap after a short while) it fades smoothly into the game.
    /// </summary>
    public class SplashController : MonoBehaviour
    {
        [SerializeField] VideoClip brandVideo;
        [SerializeField] string nextScene = "Game";
        [SerializeField] Color brandBackground = new(0.165f, 0.027f, 0.322f); // Gece Moru #2A0752
        [SerializeField] Color gameBackground = new(0.05f, 0.06f, 0.11f);
        [SerializeField] float skipAfter = 1.2f;
        [SerializeField] float fadeDuration = 0.6f;

        IEnumerator Start()
        {
            Application.targetFrameRate = 60;
            var cam = Camera.main;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = brandBackground;

            var load = SceneManager.LoadSceneAsync(nextScene);
            load.allowSceneActivation = false;

            VideoPlayer player = null;
            if (brandVideo)
            {
                player = gameObject.AddComponent<VideoPlayer>();
                player.playOnAwake = false;
                player.clip = brandVideo;
                player.renderMode = VideoRenderMode.CameraFarPlane;
                player.targetCamera = cam;
                // Fill the screen: the vignette at the video's edge does not match a flat bar color,
                // so a slight side crop is used instead of bars (the logo stays centered and fully visible).
                player.aspectRatio = VideoAspectRatio.FitOutside;
                player.audioOutputMode = VideoAudioOutputMode.Direct;
                player.isLooping = false;
                player.skipOnDrop = true;
                player.Prepare();

                float wait = 0f;
                while (!player.isPrepared && wait < 3f)
                {
                    wait += Time.unscaledDeltaTime;
                    yield return null;
                }
                if (player.isPrepared) player.Play();
            }

            bool playing = player && player.isPrepared;
            float maxDuration = playing ? (float)player.length + 0.2f : 1.2f;
            float elapsed = 0f;
            while (elapsed < maxDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                if (elapsed > skipAfter && Pressed()) break;
                if (playing && elapsed > 0.5f && !player.isPlaying) break;
                yield return null;
            }

            float f = 0f;
            while (f < fadeDuration)
            {
                f += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(f / fadeDuration);
                if (player)
                {
                    player.targetCameraAlpha = 1f - k;
                    if (player.audioTrackCount > 0) player.SetDirectAudioVolume(0, 1f - k);
                }
                cam.backgroundColor = Color.Lerp(brandBackground, gameBackground, k);
                yield return null;
            }

            load.allowSceneActivation = true;
        }

        static bool Pressed()
        {
            var p = Pointer.current;
            return p != null && p.press.wasPressedThisFrame;
        }
    }
}
