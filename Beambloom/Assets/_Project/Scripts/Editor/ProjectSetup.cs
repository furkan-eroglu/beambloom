using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Video;
using TMPro;
using UnityEngine.TextCore.LowLevel;

namespace Beambloom.EditorTools
{
    /// <summary>
    /// Menu: Beambloom ▸ Project Setup. Creates the materials, theme, levels, bloom settings,
    /// the Splash + Game scenes and the mobile player settings. Safe to run again;
    /// it does not overwrite existing level/theme files (scenes are rebuilt).
    /// </summary>
    public static class ProjectSetup
    {
        const string Root = "Assets/_Project";
        const string ScenesDir = Root + "/Scenes";
        const string SplashScene = ScenesDir + "/Splash.unity";
        const string GameScene = ScenesDir + "/Game.unity";
        const string BrandVideo = Root + "/Brand/Video/GirinciLogo_Portrait.mp4";
        const string ThemePath = Root + "/Data/Themes/Theme_Default.asset";
        const string LevelSetPath = Root + "/Data/LevelSet_Main.asset";
        const string ProfilePath = Root + "/Settings/VP_Beambloom.asset";
        const string LogoPath = Root + "/Art/Logo/beambloom_logo_2048.png";
        const string FontDir = Root + "/Art/Fonts/Baloo2";
        const string TitleFontPath = FontDir + "/Baloo2-ExtraBold SDF.asset";
        const string BodyFontPath = FontDir + "/Baloo2-SemiBold SDF.asset";
        // Prewarmed glyphs (the assets stay dynamic, so anything else is added on demand).
        const string FontChars = "ABCÇDEFGĞHIİJKLMNOÖPQRSŞTUÜVWXYZabcçdefgğhıijklmnoöpqrsştuüvwxyz0123456789/%:.,!?-+ ";

        [MenuItem("Beambloom/Project Setup")]
        public static void Run()
        {
            AssetDatabase.Refresh();

            var spriteMat = CreateMaterial(Root + "/Art/Materials/Mat_SpriteUnlit.mat", "Universal Render Pipeline/2D/Sprite-Unlit-Default");
            var glowMat = CreateMaterial(Root + "/Art/Materials/Mat_Glow.mat", "Beambloom/AdditiveGlow");

            var theme = LoadOrCreate<Theme>(ThemePath, out _);
            theme.spriteMaterial = spriteMat;
            theme.glowMaterial = glowMat;
            EditorUtility.SetDirty(theme);

            CreateLevels();
            CreateVolumeProfile(ProfilePath);
            ConfigureVideo();
            ConfigureLogo();
            CreateFontAsset(FontDir + "/Baloo2-ExtraBold.ttf", TitleFontPath);
            CreateFontAsset(FontDir + "/Baloo2-SemiBold.ttf", BodyFontPath);

            // Opening a new scene can release in-memory asset objects: write to disk first,
            // then load fresh from the path for each scene.
            AssetDatabase.SaveAssets();
            CreateGameScene();
            CreateSplashScene();

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(SplashScene, true),
                new EditorBuildSettingsScene(GameScene, true)
            };

            ConfigurePlayer();
            AssetDatabase.SaveAssets();
            Debug.Log("[Beambloom] Setup complete. Open the Splash scene and press Play.");
        }

        // ---------------- Materyaller / tema ----------------

        static Material CreateMaterial(string path, string shaderName)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat) return mat;
            var shader = Shader.Find(shaderName);
            if (!shader)
            {
                Debug.LogError($"[Beambloom] Shader not found: {shaderName}");
                return null;
            }
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static T LoadOrCreate<T>(string path, out bool created) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            created = asset == null;
            if (asset) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        // ---------------- Test seviyeleri ----------------

        static LevelSet CreateLevels()
        {
            var levels = new List<LevelData>
            {
                // 1) First Light: one white beam, one mirror, two taps. The player learns the rule here.
                // Colored beams and several sources come in later levels.
                MakeLevel("Level_01_FirstLight", Src(0, 6, Dir.Right, BeamColor.White), Mir(4, 6, 1), Cry(4, 2, BeamColor.White)),
                // 2) Double Turn: two mirrors in a row; the second one only matters once the first is right (3 taps).
                MakeLevel("Level_02_DoubleTurn", Src(0, 7, Dir.Right, BeamColor.White), Mir(4, 7, 1), Mir(4, 3, 0), Cry(1, 3, BeamColor.White)),
                // 3) Long Way: the beam goes around three corners to reach the flower (4 taps).
                MakeLevel("Level_03_LongWay", Src(5, 1, Dir.Left, BeamColor.White), Mir(1, 1, 1), Mir(1, 6, 0), Mir(4, 6, 2), Cry(4, 3, BeamColor.White)),
                // 4) Straight Through: a mirror in the beam's way must be set straight so the beam passes through it (3 taps).
                MakeLevel("Level_04_StraightThrough", Src(0, 7, Dir.Right, BeamColor.White), Mir(4, 7, 1), Mir(4, 4, 1), Cry(4, 1, BeamColor.White)),
                // 5) Around the Stone: a stone blocks the straight line; the beam goes around it, passing through one mirror on the way (6 taps).
                MakeLevel("Level_05_AroundTheStone", Src(0, 5, Dir.Right, BeamColor.White), Mir(1, 5, 0), Blk(3, 5),
                    Mir(1, 2, 2), Mir(3, 2, 3), Mir(5, 2, 0), Cry(5, 5, BeamColor.White)),
                // 6) Two Lights: the first yellow beam; the flower opens only when the white and the yellow beam both reach it (5 taps).
                MakeLevel("Level_06_TwoLights", Src(0, 8, Dir.Right, BeamColor.White), Src(5, 0, Dir.Up, BeamColor.Yellow),
                    Mir(3, 8, 1), Mir(3, 6, 1), Mir(5, 4, 1), Cry(3, 4, BeamColor.White | BeamColor.Yellow)),
                // 7) Shared Mirror: the yellow beam already reaches the flower through a straight mirror, but the white beam
                // needs that same mirror; turned diagonal it serves both beams, one on each face (6 taps).
                MakeLevel("Level_07_SharedMirror", Src(5, 4, Dir.Left, BeamColor.White), Src(2, 7, Dir.Down, BeamColor.Yellow),
                    Mir(2, 4, 2), Mir(0, 4, 0), Mir(0, 1, 1), Cry(2, 1, BeamColor.White | BeamColor.Yellow)),
                // 8) Stone and Two Lights: a review level. A stone sits on the white beam's straight line to the flower, so it
                // goes around it; the yellow beam turns down onto the flower just under the stone (7 taps).
                MakeLevel("Level_08_StoneAndTwoLights", Src(3, 8, Dir.Down, BeamColor.White), Src(0, 3, Dir.Right, BeamColor.Yellow),
                    Blk(3, 4), Mir(3, 6, 2), Mir(5, 6, 1), Mir(5, 1, 3), Mir(3, 3, 1), Cry(3, 1, BeamColor.White | BeamColor.Yellow)),
                // 9) Each to Its Own: the first level with two flowers, one white and one yellow. Both beams start stopped on a
                // mirror standing square to them; the easy turns lead each beam to the wrong flower, and the right paths cross
                // on an empty cell (6 taps).
                MakeLevel("Level_09_EachToItsOwn", Src(2, 8, Dir.Down, BeamColor.White), Src(0, 4, Dir.Right, BeamColor.Yellow),
                    Mir(2, 6, 0), Mir(4, 4, 2), Mir(2, 1, 2), Cry(4, 1, BeamColor.White), Cry(4, 6, BeamColor.Yellow)),
                // 10) Crossroads Mirror (8x14): both beams meet on one shared mirror; which way it leans decides which flower
                // each beam reaches. A stone sits on the straight line to the upper flower, so that road goes around it; a decoy
                // mirror offers a shortcut to the wrong flower (9 taps).
                MakeLevel("Level_10_CrossroadsMirror", 8, 14, Src(0, 6, Dir.Right, BeamColor.White), Src(7, 6, Dir.Left, BeamColor.Yellow),
                    Blk(4, 10), Mir(2, 6, 2), Mir(4, 6, 3), Mir(4, 9, 2), Mir(1, 9, 1), Mir(4, 2, 0), Mir(1, 12, 0),
                    Cry(4, 12, BeamColor.White), Cry(2, 2, BeamColor.Yellow)),
                // 11) Purple Light (8x14): the first purple beam. The purple flower stands on the yellow beam's straight line to
                // its own flower, so the yellow beam goes around it and crosses the purple beam on the way. Both beams start stopped on a
                // mirror standing square to them (7 taps).
                MakeLevel("Level_11_PurpleLight", 8, 14, Src(0, 9, Dir.Right, BeamColor.Yellow), Src(7, 4, Dir.Left, BeamColor.Purple),
                    Mir(1, 9, 2), Mir(1, 6, 2), Mir(6, 6, 0), Mir(3, 4, 1), Mir(5, 4, 2),
                    Cry(3, 9, BeamColor.Purple), Cry(6, 9, BeamColor.Yellow)),
                // 12) Three Lights (8x14): white to its own flower, yellow and purple meet in one two-color flower.
                // White and yellow turn on neighbouring mirrors in the same column, and the purple beam runs up
                // under the yellow one, so a wrong turn sends a beam into the other flower (9 taps).
                MakeLevel("Level_12_ThreeLights", 8, 14, Src(0, 11, Dir.Right, BeamColor.White), Src(6, 12, Dir.Down, BeamColor.Yellow),
                    Src(6, 1, Dir.Up, BeamColor.Purple),
                    Mir(4, 11, 0), Mir(4, 7, 0), Mir(6, 6, 3), Mir(4, 6, 0), Mir(6, 4, 1),
                    Cry(2, 7, BeamColor.White), Cry(4, 4, BeamColor.Yellow | BeamColor.Purple)),
                // 13) Long Way (8x14): one purple beam, a chain of eight mirrors winding across the board to a flower in
                // the far corner. The stone blocks the short cut on the beam's own row, so it must take the long way round (12 taps).
                MakeLevel("Level_13_LongWay", 8, 14, Src(7, 5, Dir.Left, BeamColor.Purple),
                    Mir(5, 5, 0), Mir(5, 2, 3), Mir(3, 2, 1), Mir(3, 5, 2), Mir(0, 5, 1), Mir(0, 9, 3), Mir(4, 9, 0), Mir(4, 11, 0),
                    Blk(4, 5), Cry(7, 11, BeamColor.Purple)),
                // 14) Three Color Bloom (8x14): the first flower that needs all three colors. Each beam must take a different
                // side of the flower; the stone on the yellow beam's straight road in (one cell short of the flower) sends it over the top (11 taps).
                MakeLevel("Level_14_ThreeColorBloom", 8, 14, Src(2, 5, Dir.Right, BeamColor.White), Src(0, 8, Dir.Right, BeamColor.Yellow),
                    Src(3, 2, Dir.Up, BeamColor.Purple),
                    Mir(7, 8, 2), Mir(7, 5, 3), Mir(5, 11, 2), Mir(2, 11, 3), Mir(2, 8, 0), Mir(5, 6, 3), Mir(3, 6, 3),
                    Blk(3, 8), Cry(5, 8, BeamColor.White | BeamColor.Yellow | BeamColor.Purple)),
                // 15) Cyan Light (8x14): the first cyan beam. White and cyan each go to their own flower; one of them has to take the longer way round (12 taps).
                MakeLevel("Level_15_CyanLight", 8, 14,
                    Src(2, 9, Dir.Right, BeamColor.Cyan), Src(4, 5, Dir.Up, BeamColor.White), Mir(3, 11, 0),
                    Mir(4, 8, 2), Mir(4, 9, 3), Mir(4, 11, 0), Mir(4, 12, 3), Mir(6, 12, 2), Mir(7, 2, 0), Mir(7, 8, 2),
                    Mir(7, 11, 1), Blk(4, 13), Cry(3, 2, BeamColor.White), Cry(6, 5, BeamColor.Cyan)),
                // 16) Two In One (8x14): cyan and yellow meet in one two-color flower, purple goes to its own; three decoy mirrors (14 taps).
                MakeLevel("Level_16_TwoInOne", 8, 14,
                    Src(2, 5, Dir.Up, BeamColor.Yellow), Src(2, 11, Dir.Left, BeamColor.Cyan),
                    Src(7, 9, Dir.Down, BeamColor.Purple), Mir(0, 1, 1), Mir(0, 3, 0), Mir(0, 9, 1), Mir(0, 11, 3),
                    Mir(1, 0, 2), Mir(1, 7, 0), Mir(2, 7, 2), Mir(2, 9, 3), Mir(4, 7, 0), Mir(6, 7, 0), Mir(7, 1, 3),
                    Blk(1, 8), Cry(4, 9, BeamColor.Cyan | BeamColor.Yellow), Cry(5, 3, BeamColor.Purple)),
                // 17) Green Light (8x14): the first green beam. White and cyan share a flower, green has its own; for two beams the obvious road is the wrong one (14 taps).
                MakeLevel("Level_17_GreenLight", 8, 14,
                    Src(1, 4, Dir.Up, BeamColor.Green), Src(2, 8, Dir.Right, BeamColor.White),
                    Src(4, 5, Dir.Up, BeamColor.Cyan), Mir(0, 1, 2), Mir(0, 2, 1), Mir(0, 10, 0), Mir(0, 13, 1),
                    Mir(1, 1, 2), Mir(1, 13, 3), Mir(2, 9, 0), Mir(4, 7, 3), Mir(4, 8, 0), Mir(4, 10, 1), Mir(6, 5, 1),
                    Mir(6, 7, 1), Mir(6, 13, 2), Blk(2, 12), Blk(4, 1), Cry(6, 2, BeamColor.Cyan | BeamColor.White),
                    Cry(6, 9, BeamColor.Green)),
                // 18) Red Light (8x14): the first red beam. Four beams, two two-color flowers (yellow + red, purple + green), many tempting dead ends (19 taps).
                MakeLevel("Level_18_RedLight", 8, 14,
                    Src(1, 0, Dir.Up, BeamColor.Green), Src(4, 6, Dir.Left, BeamColor.Red),
                    Src(5, 7, Dir.Up, BeamColor.Yellow), Src(7, 2, Dir.Down, BeamColor.Purple), Mir(1, 1, 1),
                    Mir(1, 5, 0), Mir(1, 6, 2), Mir(1, 9, 0), Mir(2, 2, 3), Mir(2, 3, 2), Mir(2, 4, 1), Mir(2, 6, 1),
                    Mir(3, 0, 2), Mir(3, 2, 3), Mir(4, 9, 3), Mir(5, 5, 1), Mir(5, 9, 0), Mir(6, 5, 0), Mir(7, 0, 0),
                    Mir(7, 9, 3), Mir(7, 11, 2), Blk(0, 1), Blk(6, 8), Cry(4, 11, BeamColor.Yellow | BeamColor.Red),
                    Cry(5, 2, BeamColor.Purple | BeamColor.Green)),
                // 19) Five Lights (8x14): five beams, three flowers (white + red, cyan + green, yellow) (19 taps).
                MakeLevel("Level_19_FiveLights", 8, 14,
                    Src(3, 0, Dir.Right, BeamColor.Red), Src(5, 6, Dir.Down, BeamColor.Cyan),
                    Src(6, 11, Dir.Down, BeamColor.White), Src(7, 6, Dir.Down, BeamColor.Yellow),
                    Src(7, 7, Dir.Left, BeamColor.Green), Mir(0, 3, 1), Mir(0, 10, 1), Mir(1, 0, 0), Mir(1, 1, 1),
                    Mir(1, 13, 3), Mir(3, 9, 0), Mir(4, 2, 2), Mir(4, 7, 1), Mir(5, 1, 0), Mir(5, 5, 2), Mir(5, 7, 0),
                    Mir(5, 13, 1), Mir(6, 0, 0), Mir(6, 4, 1), Mir(6, 5, 2), Mir(6, 8, 0), Mir(6, 9, 3), Mir(7, 2, 0),
                    Blk(0, 2), Blk(2, 10), Cry(1, 7, BeamColor.Cyan | BeamColor.Green),
                    Cry(3, 4, BeamColor.White | BeamColor.Red), Cry(4, 11, BeamColor.Yellow))
            };

            var set = LoadOrCreate<LevelSet>(LevelSetPath, out bool created);
            if (created || set.levels.Count == 0)
            {
                set.levels = levels;
                EditorUtility.SetDirty(set);
            }
            return set;
        }

        static LevelData MakeLevel(string name, params PieceSpec[] pieces) => MakeLevel(name, 6, 9, pieces);

        static LevelData MakeLevel(string name, int width, int height, params PieceSpec[] pieces)
        {
            var level = LoadOrCreate<LevelData>($"{Root}/Data/Levels/{name}.asset", out bool created);
            if (created)
            {
                level.width = width;
                level.height = height;
                level.pieces = new List<PieceSpec>(pieces);
                EditorUtility.SetDirty(level);
            }
            return level;
        }

        static PieceSpec Src(int x, int y, Dir d, BeamColor c) =>
            new() { type = PieceType.Source, cell = new Vector2Int(x, y), direction = d, color = c, rotatable = false };

        static PieceSpec Mir(int x, int y, int rotation, bool rotatable = true) =>
            new() { type = PieceType.Mirror, cell = new Vector2Int(x, y), rotation = rotation, rotatable = rotatable };

        static PieceSpec Blk(int x, int y) =>
            new() { type = PieceType.Blocker, cell = new Vector2Int(x, y), rotatable = false };

        static PieceSpec Cry(int x, int y, BeamColor need) =>
            new() { type = PieceType.Crystal, cell = new Vector2Int(x, y), color = need, rotatable = false };

        // ---------------- Bloom / post-process ----------------

        static VolumeProfile CreateVolumeProfile(string path)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }

            // Dreamy bloom with a wide soft scatter.
            if (!profile.TryGet(out Bloom bloom)) bloom = AddComponent<Bloom>(profile);
            // No threshold: everything blooms in proportion to its light, so every beam color glows the same way
            // and GlowBalance only has to even out brightness (tuned on the -bbbeamtest stage).
            bloom.threshold.value = 0f;
            bloom.intensity.value = 0.2f;
            bloom.scatter.value = 0.8f;
            bloom.clamp.value = 32f;
            bloom.highQualityFiltering.value = false;
            bloom.tint.value = Color.white;

            // No lens vignette: the whole screen stays even, pieces can sit near the edges.
            if (!profile.TryGet(out Vignette vignette)) vignette = AddComponent<Vignette>(profile);
            vignette.intensity.value = 0f;
            vignette.smoothness.value = 0.6f;
            vignette.color.value = new Color(0.01f, 0.012f, 0.03f);
            vignette.center.value = new Vector2(0.5f, 0.5f);
            vignette.rounded.value = false;

            EditorUtility.SetDirty(bloom);
            EditorUtility.SetDirty(vignette);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        static T AddComponent<T>(VolumeProfile profile) where T : VolumeComponent
        {
            var component = profile.Add<T>(true);
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        // ---------------- Menu: logo + fonts ----------------

        static void ConfigureLogo()
        {
            if (AssetImporter.GetAtPath(LogoPath) is not TextureImporter importer)
            {
                Debug.LogWarning($"[Beambloom] Logo not found: {LogoPath}");
                return;
            }
            if (importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single && importer.mipmapEnabled)
                return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePivot = new Vector2(0.5f, 0.5f);
            importer.spritePixelsPerUnit = 100f;
            importer.mipmapEnabled = true;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        static Sprite LoadSprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        static void CreateFontAsset(string ttfPath, string assetPath)
        {
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath)) return;
            var font = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (!font)
            {
                Debug.LogError($"[Beambloom] Font not found: {ttfPath}");
                return;
            }

            var asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            asset.name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            // No kerning: the UI uses wide letter spacing, where kerning pairs (AY, YA...) look collapsed,
            // and dynamic fonts load those pairs lazily, so spacing could differ between launches.
            asset.getFontFeatures = false;
            asset.TryAddCharacters(FontChars, out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.LogWarning($"[Beambloom] {asset.name} eksik karakterler: {missing}");

            AssetDatabase.CreateAsset(asset, assetPath);
            var atlas = asset.atlasTextures[0];
            atlas.name = asset.name + " Atlas";
            AssetDatabase.AddObjectToAsset(atlas, asset);
            asset.material.name = asset.name + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
        }

        // ---------------- Splash video ----------------

        static VideoClip ConfigureVideo()
        {
            var importer = AssetImporter.GetAtPath(BrandVideo) as VideoClipImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[Beambloom] Splash video not found: {BrandVideo}");
                return null;
            }

            var settings = importer.defaultTargetSettings;
            if (!settings.enableTranscoding || settings.resizeMode != VideoResizeMode.HalfRes)
            {
                // 4K source → 1080x1920 H.264: hardware-decoded on iOS and Android, and a smaller file.
                settings.enableTranscoding = true;
                settings.codec = VideoCodec.H264;
                settings.resizeMode = VideoResizeMode.HalfRes;
                settings.bitrateMode = VideoBitrateMode.Medium;
                settings.spatialQuality = VideoSpatialQuality.HighSpatialQuality;
                importer.defaultTargetSettings = settings;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<VideoClip>(BrandVideo);
        }

        // ---------------- Sahneler ----------------

        static void CreateGameScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var theme = AssetDatabase.LoadAssetAtPath<Theme>(ThemePath);
            var levelSet = AssetDatabase.LoadAssetAtPath<LevelSet>(LevelSetPath);
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);

            var cam = CreateCamera(theme.backgroundBottom, true);
            var fitter = cam.gameObject.AddComponent<CameraFitter>();
            var background = cam.gameObject.AddComponent<BackgroundView>();
            SetField(background, "theme", theme);

            var volumeGo = new GameObject("Global Volume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;

            var root = new GameObject("GameRoot");
            var audio = root.AddComponent<AudioManager>();
            SetField(audio, "theme", theme);

            var board = new GameObject("Board").AddComponent<Board>();
            board.transform.SetParent(root.transform, false);
            var hud = new GameObject("Hud").AddComponent<LevelHud>();
            hud.transform.SetParent(root.transform, false);

            var menu = new GameObject("MainMenu").AddComponent<MainMenu>();
            menu.transform.SetParent(root.transform, false);
            SetField(menu, "theme", theme);
            SetField(menu, "cameraFitter", fitter);
            SetField(menu, "logo", LoadSprite(LogoPath));
            SetField(menu, "titleFont", AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TitleFontPath));
            SetField(menu, "bodyFont", AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BodyFontPath));

            var manager = root.AddComponent<LevelManager>();
            SetField(manager, "theme", theme);
            SetField(manager, "levelSet", levelSet);
            SetField(manager, "board", board);
            SetField(manager, "hud", hud);
            SetField(manager, "cameraFitter", fitter);
            SetField(manager, "menu", menu);

            EditorSceneManager.SaveScene(scene, GameScene);
        }

        static void CreateSplashScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var video = AssetDatabase.LoadAssetAtPath<VideoClip>(BrandVideo);
            var theme = AssetDatabase.LoadAssetAtPath<Theme>(ThemePath);
            var cam = CreateCamera(new Color(0.165f, 0.027f, 0.322f), false);
            var splash = new GameObject("Splash").AddComponent<SplashController>();
            SetField(splash, "brandVideo", video);
            SetField(splash, "gameBackground", theme.backgroundBottom);
            EditorSceneManager.SaveScene(scene, SplashScene);
        }

        static Camera CreateCamera(Color background, bool postProcessing)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            go.transform.position = new Vector3(0f, 0f, -10f);
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 8f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 100f;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = postProcessing;
            go.AddComponent<AudioListener>();
            return cam;
        }

        static void SetField(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null)
            {
                Debug.LogError($"[Beambloom] {target.GetType().Name}.{field} field not found.");
                return;
            }
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetField(Object target, string field, Color value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).colorValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------- Mobile player settings ----------------

        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "Girinci Games";
            PlayerSettings.productName = "Beambloom";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.girincigames.beambloom");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.girincigames.beambloom");

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;

            // Our own Girinci Games intro is shown instead of the Unity logo.
            PlayerSettings.SplashScreen.show = false;

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
        }

        /// <summary>From the command line: Unity -batchmode -executeMethod Beambloom.EditorTools.ProjectSetup.RunBatch</summary>
        public static void RunBatch()
        {
            Run();
            if (!Directory.Exists(Path.GetFullPath(ScenesDir))) Debug.LogError("[Beambloom] Scenes could not be created.");
        }
    }
}
