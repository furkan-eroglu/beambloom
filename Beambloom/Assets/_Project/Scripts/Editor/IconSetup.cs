using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Beambloom.EditorTools
{
    /// <summary>
    /// Copies the app icon kit (Brand/02_AppIcon/master, made by Tools/make_icon_kit.py) into the project
    /// and assigns it in Player Settings: default icon, iOS app icons, Android adaptive/round/legacy icons.
    /// Menu: Beambloom/Setup App Icon. Batch: -executeMethod Beambloom.EditorTools.IconSetup.RunBatch
    /// </summary>
    public static class IconSetup
    {
        const string KitFolder = "../Brand/02_AppIcon/master";
        const string AssetFolder = "Assets/_Project/Art/AppIcon";

        [MenuItem("Beambloom/Setup App Icon")]
        public static void Apply()
        {
            var full = Import("icon_full_1024.png", false);
            var background = Import("adaptive_background_1024.png", false);
            var foreground = Import("adaptive_foreground_1024.png", true);
            var monochrome = Import("adaptive_monochrome_1024.png", true);
            var legacy = Import("legacy_square_192.png", true);
            var round = Import("legacy_round_192.png", true);
            if (!full || !background || !foreground)
            {
                Debug.LogError("[Beambloom] Icon kit missing. Run Tools/make_icon_kit.py first.");
                return;
            }

            // Default icon: every platform falls back to it (iOS sizes are generated from it).
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { full }, IconKind.Any);

            SetIOS(full);
            SetAndroid(background, foreground, monochrome, legacy, round);
            AssetDatabase.SaveAssets();
            Debug.Log("[Beambloom] App icon setup done.");
        }

        public static void RunBatch() => Apply();

        static void SetIOS(Texture2D full)
        {
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.iOS))
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.iOS, kind);
                foreach (var icon in icons)
                    for (int layer = 0; layer < icon.maxLayerCount; layer++)
                        icon.SetTexture(full, layer);
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.iOS, kind, icons);
            }
        }

        static void SetAndroid(Texture2D background, Texture2D foreground, Texture2D monochrome, Texture2D legacy, Texture2D round)
        {
            foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                string name = kind.ToString();
                foreach (var icon in icons)
                {
                    if (name.Contains("Adaptive"))
                    {
                        // Layer 0 = background, 1 = foreground, 2 = monochrome (Android 13 themed icons) when supported.
                        icon.SetTexture(background, 0);
                        if (icon.maxLayerCount > 1) icon.SetTexture(foreground, 1);
                        if (icon.maxLayerCount > 2 && monochrome) icon.SetTexture(monochrome, 2);
                    }
                    else if (name.Contains("Round"))
                        icon.SetTexture(round, 0);
                    else
                        icon.SetTexture(legacy, 0);
                }
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
            }
        }

        static Texture2D Import(string file, bool alpha)
        {
            string src = Path.GetFullPath(Path.Combine(KitFolder, file));
            if (!File.Exists(src)) return null;
            Directory.CreateDirectory(AssetFolder);
            string dst = AssetFolder + "/" + file;
            File.Copy(src, dst, true);
            AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);

            if (AssetImporter.GetAtPath(dst) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Default;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = alpha;
                ti.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.maxTextureSize = 1024;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(dst);
        }
    }
}
