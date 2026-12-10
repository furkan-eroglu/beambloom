using UnityEditor;
using UnityEngine;

namespace Beambloom.EditorTools
{
    /// <summary>
    /// Applies import settings to the game's audio clips and plugs them into the default theme.
    /// Menu: Beambloom/Setup Audio. Batch: -executeMethod Beambloom.EditorTools.AudioSetup.RunBatch
    /// </summary>
    public static class AudioSetup
    {
        const string ThemePath = "Assets/_Project/Data/Themes/Theme_Default.asset";
        const string Sfx = "Assets/_Project/Audio/SFX/";
        const string Music = "Assets/_Project/Audio/Music/";

        [MenuItem("Beambloom/Setup Audio")]
        public static void Apply()
        {
            AssetDatabase.Refresh();
            Configure(Sfx + "SFX_Tap.wav", false);
            Configure(Sfx + "SFX_Arrive.wav", false);
            Configure(Sfx + "SFX_Bloom.wav", false);
            Configure(Sfx + "SFX_Continue.wav", false);
            Configure(Music + "Ambient_Loop.wav", true);

            var theme = AssetDatabase.LoadAssetAtPath<Theme>(ThemePath);
            if (!theme)
            {
                Debug.LogError("[Beambloom] Theme not found: " + ThemePath);
                return;
            }

            theme.tapClip = Load(Sfx + "SFX_Tap.wav") ?? theme.tapClip;
            theme.colorArriveClip = Load(Sfx + "SFX_Arrive.wav") ?? theme.colorArriveClip;
            theme.bloomClip = Load(Sfx + "SFX_Bloom.wav") ?? theme.bloomClip;
            theme.uiClip = Load(Sfx + "SFX_Continue.wav") ?? theme.uiClip;
            theme.ambientLoop = Load(Music + "Ambient_Loop.wav") ?? theme.ambientLoop;
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
            Debug.Log("[Beambloom] Audio setup done.");
        }

        public static void RunBatch() => Apply();

        static AudioClip Load(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path);

        static void Configure(string path, bool music)
        {
            if (AssetImporter.GetAtPath(path) is not AudioImporter importer) return;
            var s = importer.defaultSampleSettings;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            if (music)
            {
                // Long loop: stream from disk to keep memory low on phones.
                s.loadType = AudioClipLoadType.Streaming;
                s.quality = 0.45f;
                importer.loadInBackground = true;
            }
            else
            {
                // Short effects: decoded once so they play instantly.
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.quality = 0.7f;
                importer.loadInBackground = false;
            }
            importer.defaultSampleSettings = s;
            importer.SaveAndReimport();
        }
    }
}
