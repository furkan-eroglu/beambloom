using UnityEngine;

namespace Beambloom
{
    /// <summary>All sound feedback in the game. Single access point: AudioManager.Instance.</summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        const string SfxKey = "beambloom.sfx";
        const string MusicKey = "beambloom.music";
        const string LegacySoundKey = "beambloom.sound"; // old single on/off switch

        /// <summary>Sound effects on/off (saved).</summary>
        public static bool SfxOn
        {
            get => PlayerPrefs.GetInt(SfxKey, LegacyDefault()) == 1;
            set { PlayerPrefs.SetInt(SfxKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>Background music on/off (saved).</summary>
        public static bool MusicOn
        {
            get => PlayerPrefs.GetInt(MusicKey, LegacyDefault()) == 1;
            set { PlayerPrefs.SetInt(MusicKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        // Players who muted with the old switch stay muted.
        static int LegacyDefault() => PlayerPrefs.GetInt(LegacySoundKey, 1);

        [SerializeField] Theme theme;
        [SerializeField, Range(0f, 1f)] float sfxVolume = 0.8f;
        [SerializeField, Range(0f, 1f)] float musicVolume = 0.3f;
        [SerializeField] float musicFadeIn = 5f;

        // Pentatonic scale: taps in a row always form a pleasant melody.
        static readonly int[] TapSteps = { 0, 2, 4, 7, 9, 12, 9, 7, 4, 2 };
        // Recorded tap sample: only a gentle variation so it never sounds sped up.
        static readonly int[] CustomTapSteps = { 0, 2, 0, -3, 0, 2, 4, 2 };

        AudioSource[] pool;
        AudioSource music;
        bool customTap;
        float fadeLevel, duck = 1f, duckUntil;

        const float DuckLevel = 0.35f;
        int nextSource, tapIndex;
        AudioClip tap, ui, click, bloom;
        float musicSwitch = 1f;
        AudioClip arrive;

        void Awake()
        {
            Instance = this;
            pool = new AudioSource[8];
            for (int i = 0; i < pool.Length; i++)
            {
                pool[i] = gameObject.AddComponent<AudioSource>();
                pool[i].playOnAwake = false;
            }

            // C6, E5/G5/C6 and a C major arpeggio: soft and consonant.
            tap = theme && theme.tapClip ? theme.tapClip : ProceduralAudio.Bell("tap", ProceduralAudio.Note(15), 0.45f, 0.5f, 0.5f);
            ui = theme && theme.uiClip ? theme.uiClip : ProceduralAudio.Bell("ui", ProceduralAudio.Note(22), 0.35f, 0.4f, 0.4f);
            click = ProceduralAudio.Click("click", 0.7f);
            musicSwitch = MusicOn ? 1f : 0f;
            // One chime for every beam color (a note of the bloom chord), so any number of colors sounds the same.
            arrive = theme && theme.colorArriveClip ? theme.colorArriveClip : ProceduralAudio.Bell("arrive", ProceduralAudio.Note(15), 1.4f, 0.9f);
            bloom = theme && theme.bloomClip ? theme.bloomClip : ProceduralAudio.Chord("bloom",
                new[] { ProceduralAudio.Note(3), ProceduralAudio.Note(7), ProceduralAudio.Note(10), ProceduralAudio.Note(15), ProceduralAudio.Note(19) },
                0.09f, 2.6f, 0.7f);

            customTap = theme && theme.tapClip;

            if (theme && theme.ambientLoop)
            {
                music = gameObject.AddComponent<AudioSource>();
                music.clip = theme.ambientLoop;
                music.loop = true;
                music.volume = 0f;
                music.priority = 0;
                music.Play();
            }
        }

        void Update()
        {
            if (!music) return;
            float dt = Time.unscaledDeltaTime;
            // Music drifts in slowly after the splash instead of starting abruptly.
            fadeLevel = Mathf.MoveTowards(fadeLevel, 1f, dt / Mathf.Max(0.01f, musicFadeIn));
            // Dips quickly under the bloom sound, then eases back.
            float target = Time.unscaledTime < duckUntil ? DuckLevel : 1f;
            duck = Mathf.MoveTowards(duck, target, dt / (target < duck ? 0.25f : 1.8f));
            // Music switch fades rather than cutting.
            musicSwitch = Mathf.MoveTowards(musicSwitch, MusicOn ? 1f : 0f, dt / 0.6f);
            music.volume = musicVolume * fadeLevel * duck * musicSwitch;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void PlayTap()
        {
            var steps = customTap ? CustomTapSteps : TapSteps;
            float pitch = Mathf.Pow(2f, steps[tapIndex++ % steps.Length] / 12f);
            Play(tap, customTap ? 0.95f : 0.45f, pitch);
        }

        /// <summary>Soft chime: continuing to the next level.</summary>
        public void PlayUi() => Play(ui, 0.5f, 1f);

        /// <summary>Button press.</summary>
        public void PlayClick() => Play(click, 0.6f, Random.Range(0.98f, 1.02f));

        /// <summary>A beam reached a flower: the same chime for every beam color.</summary>
        public void PlayArrive() => Play(arrive, 0.55f, 1f);

        public void PlayBloom()
        {
            Play(bloom, 0.8f, 1f);
            if (bloom) duckUntil = Time.unscaledTime + bloom.length * 0.7f;
        }

        void Play(AudioClip clip, float volume, float pitch)
        {
            if (!clip || !SfxOn) return;
            var source = pool[nextSource];
            nextSource = (nextSource + 1) % pool.Length;
            source.pitch = pitch;
            source.PlayOneShot(clip, volume * sfxVolume);
        }
    }
}
