using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Beambloom
{
    /// <summary>
    /// Main menu shown before the first level: logo on top, the glowing hero flower in the middle,
    /// a big PLAY button (continues from the saved level) and LEVELS / SETTINGS tiles below it.
    /// Built from world-space sprites + TextMeshPro and laid out against the camera's safe area, so it adapts to any portrait aspect ratio.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        // Reference layout area (world units). The camera always shows at least this much.
        const float DesignWidth = 7.5f;

        [SerializeField] Theme theme;
        [SerializeField] CameraFitter cameraFitter;
        [SerializeField] Sprite logo;
        [SerializeField] TMP_FontAsset titleFont;
        [SerializeField] TMP_FontAsset bodyFont;

        public static MainMenu Instance { get; private set; }

        public TMP_FontAsset TitleFont => titleFont;
        public TMP_FontAsset BodyFont => bodyFont;

        /// <summary>Raised when the player taps PLAY (after the button's feedback).</summary>
        public event Action PlayRequested;

        /// <summary>Raised when the player picks a level on the LEVELS map (level index).</summary>
        public event Action<int> LevelChosen;

        class Element
        {
            public Transform root;
            public Action<float> setAlpha;
            public float start, duration = 0.7f;
            public Vector3 from; // offset at the start of the entrance
            public bool pop;
            public Vector3 basePos;
        }

        readonly List<Element> elements = new();
        readonly List<MenuButton> buttons = new();
        readonly List<(SpriteRenderer r, Vector2 anchor, float scale, Color color, float speed, float phase)> aurora = new();

        Camera cam;
        Transform content, backdrop;
        MenuFlower flower;
        SpriteRenderer logoRenderer, logoGlow;
        MenuButton play, levels, settings;
        TextMeshPro playLabel;
        SettingsPanel settingsPanel;
        ParticleSystem bokeh;

        float shownAt;
        bool built, interactive, leaving, introPlayed;
        MenuButton pressedButton;
        int currentLevel, levelCount = 1;
        LevelSelect levelSelect;
        GameObject flowerObject;
        bool HomeActive => content && content.gameObject.activeSelf;

        void Awake()
        {
            Instance = this;
            OpticalSpacing.Apply(titleFont);
            OpticalSpacing.Apply(bodyFont);
            AudioListener.volume = 1f; // on/off now lives in AudioManager (sound effects / music)
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (cameraFitter) cameraFitter.Fitted -= Layout;
            Loc.Changed -= RefreshTexts;
        }

        public void Show(int current, int count)
        {
            currentLevel = current;
            levelCount = count;
            gameObject.SetActive(true);
            if (!built) Build();
            levelSelect.Close();
            settingsPanel.Close();
            content.gameObject.SetActive(true);
            flowerObject.SetActive(true);

            RefreshTexts();
            Layout();

            leaving = false;
            interactive = false;
            flower.SetVisibility(1f);
            flower.SetMotesVisible(true);
            if (!introPlayed)
            {
                // The entrance (elements popping in, the beam lighting the flower) only plays on launch.
                introPlayed = true;
                shownAt = Time.time;
                flower.Open();
                foreach (var e in elements) e.setAlpha(0f);
            }
            else
            {
                shownAt = Time.time - 10f;
                flower.ShowOpened();
            }
        }

        /// <summary>Opens straight on the level map (e.g. when leaving a level).</summary>
        public void ShowMap(int current, int count)
        {
            currentLevel = current;
            levelCount = count;
            gameObject.SetActive(true);
            if (!built) Build();
            Layout();
            OpenLevels(LevelSelect.Page.Map);
        }

        void OpenLevels(LevelSelect.Page page)
        {
            interactive = false;
            leaving = false;
            content.gameObject.SetActive(false);
            flowerObject.SetActive(false);
            levelSelect.Open(page, levelCount);
        }

        void OpenSettings()
        {
            interactive = false;
            leaving = false;
            content.gameObject.SetActive(false);
            flowerObject.SetActive(false);
            settingsPanel.Open();
        }

        public void Hide()
        {
            interactive = false;
            if (levelSelect) levelSelect.Close();
            if (settingsPanel) settingsPanel.Close();
            gameObject.SetActive(false);
        }

        // ---------------- Build ----------------

        void Build()
        {
            built = true;
            cam = cameraFitter.GetComponent<Camera>();
            cameraFitter.Fitted += Layout;

            backdrop = new GameObject("Backdrop").transform;
            backdrop.SetParent(transform, false);
            content = new GameObject("Content").transform;
            content.SetParent(transform, false);

            BuildBackdrop();

            // Hero flower.
            var flowerGo = new GameObject("HeroFlower");
            flowerGo.transform.SetParent(transform, false); // world-scaled by SetLayout
            flower = flowerGo.AddComponent<MenuFlower>();
            flower.Build(theme);
            flowerObject = flowerGo;

            // LEVELS screens (world list + level map) share the backdrop.
            var selectGo = new GameObject("LevelSelect");
            selectGo.transform.SetParent(transform, false);
            levelSelect = selectGo.AddComponent<LevelSelect>();
            levelSelect.Init(theme, cameraFitter, titleFont, bodyFont);
            levelSelect.BackToHome += () => Show(currentLevel, levelCount);
            levelSelect.LevelChosen += i => StartCoroutine(ChooseRoutine(i));
            selectGo.SetActive(false);

            var settingsGo = new GameObject("Settings");
            settingsGo.transform.SetParent(transform, false);
            settingsPanel = settingsGo.AddComponent<SettingsPanel>();
            settingsPanel.Init(theme, cameraFitter, titleFont, bodyFont);
            settingsPanel.BackToHome += () => Show(currentLevel, levelCount);
            settingsGo.SetActive(false);

            // Logo with a soft violet glow behind it.
            var logoRoot = new GameObject("Logo").transform;
            logoRoot.SetParent(content, false);
            logoGlow = VisualFactory.Sprite(logoRoot, "Glow", theme.GlowSprite, theme.glowMaterial, new Color(0.45f, 0.48f, 1f, 0.34f), 60);
            logoGlow.transform.localScale = new Vector3(7.2f, 2.6f, 1f);
            VisualFactory.SetGlow(logoGlow, 0.9f);
            if (logo)
            {
                logoRenderer = VisualFactory.Sprite(logoRoot, "Wordmark", logo, theme.spriteMaterial, Color.white, 62);
                float w = logo.bounds.size.x;
                logoRenderer.transform.localScale = Vector3.one * (5.5f / w);
            }
            AddElement(logoRoot, a =>
            {
                if (logoRenderer) logoRenderer.color = Color.white.WithAlpha(a);
                logoGlow.color = logoGlow.color.WithAlpha(0.34f * a);
            }, 0.2f, new Vector3(0f, 0.35f, 0f), false);

            // PLAY: the strongest element on the screen. Pearl face, navy type, play glyph.
            Color navy = new(0.10f, 0.12f, 0.27f);
            play = MenuButton.Create(content, "PlayButton", theme, MenuButton.Style.Primary, new Vector2(ButtonWidth, 1.25f), Color.white, 200);
            playLabel = play.AddText(titleFont, Loc.T("play"), 5.4f, navy, Vector2.zero, 220);
            playLabel.characterSpacing = 8f;
            LayoutPlayLabel();
            var caption = play.AddText(bodyFont, "", 2.2f, new Color(0.30f, 0.34f, 0.55f), new Vector2(0f, -0.33f), 220, true);
            caption.characterSpacing = 12f;
            play.Clicked += OnPlay;
            AddButton(play, 0.55f);

            // Secondary actions: same width as PLAY, stacked below it, quieter glass style.
            Color levelAccent = Color.Lerp(theme.cyan, Color.white, 0.15f);
            Color settingsAccent = new(0.78f, 0.80f, 1f);
            levels = MakeBar("LevelsButton", Loc.T("levels"), MenuArt.GridIcon, levelAccent);
            settings = MakeBar("SettingsButton", Loc.T("settings"), MenuArt.GearIcon, settingsAccent);
            levels.Clicked += () =>
            {
                if (leaving) return;
                AudioManager.Instance?.PlayClick();
                OpenLevels(LevelSelect.Page.Worlds);
            };
            settings.Clicked += () =>
            {
                if (leaving) return;
                AudioManager.Instance?.PlayClick();
                OpenSettings();
            };
            AddButton(levels, 0.72f);
            AddButton(settings, 0.8f);

            Loc.Changed += RefreshTexts;
        }

        /// <summary>Centers the PLAY label (its width changes with the language).</summary>
        void LayoutPlayLabel()
        {
            playLabel.transform.localPosition = new Vector3(0f, 0.12f, 0f);
        }

        void RefreshTexts()
        {
            if (!built) return;
            playLabel.text = Loc.T("play");
            LayoutPlayLabel();
            // Where PLAY continues: "WORLD NAME · N" (N = level number inside that world).
            string world = LevelSelect.WorldOf(currentLevel, out int number);
            play.Caption.text = world.Length > 0 ? $"{world} · {number}" : Loc.T("level", number);
            levels.Label.text = Loc.T("levels");
            settings.Label.text = Loc.T("settings");
        }

        const float ButtonWidth = 4.6f;
        const float BarHeight = 0.9f;

        MenuButton MakeBar(string name, string text, Sprite icon, Color accent)
        {
            var b = MenuButton.Create(content, name, theme, MenuButton.Style.Tile, new Vector2(ButtonWidth, BarHeight), accent, 200);
            b.AddIcon(icon, accent, 0.42f, new Vector2(-ButtonWidth * 0.5f + 0.55f, 0f), 216, 1.15f);
            var label = b.AddText(titleFont, text, 3.0f, new Color(0.88f, 0.90f, 1f), new Vector2(0f, 0.02f), 220);
            label.characterSpacing = 8f;
            return b;
        }

        void AddButton(MenuButton b, float start)
        {
            buttons.Add(b);
            AddElement(b.transform, b.SetVisibility, start, new Vector3(0f, -0.25f, 0f), true);
        }

        void AddElement(Transform root, Action<float> setAlpha, float start, Vector3 from, bool pop)
        {
            elements.Add(new Element { root = root, setAlpha = setAlpha, start = start, from = from, pop = pop });
        }

        void BuildBackdrop()
        {
            // Large, slowly drifting color fields: violet, turquoise and deep blues.
            AddAurora(new Vector2(-0.38f, 0.34f), 1.25f, new Color(0.44f, 0.27f, 0.90f, 0.42f), 0.07f, 0f);
            AddAurora(new Vector2(0.42f, 0.08f), 1.1f, new Color(0.06f, 0.55f, 0.66f, 0.34f), 0.06f, 1.7f);
            AddAurora(new Vector2(-0.34f, -0.24f), 1.0f, new Color(0.20f, 0.30f, 0.80f, 0.26f), 0.08f, 3.1f);
            AddAurora(new Vector2(0.30f, -0.44f), 1.2f, new Color(0.16f, 0.22f, 0.72f, 0.36f), 0.05f, 4.4f);
            AddAurora(new Vector2(0.10f, 0.50f), 0.9f, new Color(0.30f, 0.20f, 0.70f, 0.30f), 0.06f, 5.2f);
            bokeh = CreateBokeh();
        }

        void AddAurora(Vector2 anchor, float scale, Color color, float speed, float phase)
        {
            var r = VisualFactory.Sprite(backdrop, "Aurora", theme.GlowSprite, theme.glowMaterial, color, -97);
            VisualFactory.SetGlow(r, 0.8f);
            aurora.Add((r, anchor, scale, color, speed, phase));
        }

        // ---------------- Layout ----------------

        void Layout()
        {
            if (!built) return;
            Rect safe = cameraFitter.SafeWorldRect;
            Vector2 view = cameraFitter.ViewSize;
            Vector3 camPos = cameraFitter.transform.position;
            float cx = safe.center.x;

            // Scale down only if the safe area is narrower than the design width (never up).
            // UI scale: designed size (kept on screen via UiScale), only shrunk when the safe area is narrower than the design.
            float ui = cameraFitter.UiScale;
            float s = Mathf.Min(1f, safe.width / (DesignWidth * ui)) * ui;
            content.localScale = Vector3.one * s;
            float top = safe.yMax, bottom = safe.yMin;

            // Bottom stack, bottom-up: SETTINGS, LEVELS, PLAY (one column, same width).
            float settingsY = bottom + (0.6f + BarHeight * 0.5f) * s;
            float levelsY = settingsY + (BarHeight + 0.22f) * s;
            float playY = levelsY + (BarHeight * 0.5f + 0.3f + 0.625f) * s;

            // Top: logo.
            float logoH = logo ? 5.5f * logo.bounds.size.y / logo.bounds.size.x : 1.2f;
            float logoY = top - (1.15f + logoH * 0.5f) * s;

            // Puzzle + flower between the logo and PLAY. The beam runs above the flower
            // (source on the left → mirror A top-right → mirror B right → ring), so the block
            // spans from the flower's bottom petals up to the beam line.
            float regionTop = logoY - (logoH * 0.5f + 0.3f) * s;
            float regionBottom = playY + (0.625f + 0.35f) * s;
            float regionH = regionTop - regionBottom;
            // Kept a little smaller than the space allows so the hero flower does not crowd the screen.
            float radius = Mathf.Clamp((regionH / s - 1.1f) * 0.5f, 1.3f, 2.1f) * 0.8f;
            float beamAbove = radius + 0.5f;
            float blockH = (radius + beamAbove + 0.35f) * s;
            float flowerY = regionBottom + (regionH - blockH) * 0.5f + radius * s;
            float half = safe.width * 0.5f;
            var sourcePos = new Vector3(cx - half + 0.65f * s, flowerY + beamAbove * s, 0f);
            float mirrorX = cx + half - 0.7f * s;

            SetBase(FindElement(play.transform), new Vector3(cx, playY, 0f));
            SetBase(FindElement(levels.transform), new Vector3(cx, levelsY, 0f));
            SetBase(FindElement(settings.transform), new Vector3(cx, settingsY, 0f));
            SetBase(FindElement(logoRenderer ? logoRenderer.transform.parent : logoGlow.transform.parent), new Vector3(cx, logoY, 0f));

            flower.SetLayout(new Vector3(cx, flowerY, 0f), radius * s, sourcePos, mirrorX);

            // Backdrop covers the whole view (not just the safe area).
            backdrop.position = new Vector3(camPos.x, camPos.y, 0f);
            foreach (var a in aurora)
                a.r.transform.localScale = Vector3.one * Mathf.Max(view.x, view.y * 0.62f) * a.scale * 1.6f;
            var shape = bokeh.shape;
            shape.scale = new Vector3(view.x, view.y, 0.1f);
            bokeh.transform.localPosition = Vector3.zero;
        }

        Element FindElement(Transform t)
        {
            foreach (var e in elements)
                if (e.root == t) return e;
            return null;
        }

        static void SetBase(Element e, Vector3 pos)
        {
            if (e == null) return;
            // Positions are world positions; elements live under the scaled content root.
            e.basePos = pos;
            e.root.position = pos;
        }

        // ---------------- Update / input ----------------

        void Update()
        {
            if (!built) return;
            float t = Time.time - shownAt;

            foreach (var e in elements)
            {
                float k = Mathf.Clamp01((t - e.start) / e.duration);
                float a = leaving ? 1f : Ease.OutCubic(k);
                e.setAlpha(a);
                Vector3 offset = Vector3.Lerp(e.from, Vector3.zero, Ease.OutCubic(k));
                e.root.position = e.basePos + offset;
                if (e.pop)
                {
                    float sc = Mathf.LerpUnclamped(0.85f, 1f, Ease.OutBack(k));
                    e.root.localScale = Vector3.one * sc;
                }
            }

            // Logo floats gently.
            var logoRoot = logoGlow.transform.parent;
            var le = FindElement(logoRoot);
            if (le != null && t > le.start + le.duration)
                logoRoot.position = le.basePos + new Vector3(0f, Mathf.Sin(Time.time * 0.9f) * 0.05f, 0f);

            foreach (var a in aurora)
            {
                Vector2 view = cameraFitter.ViewSize;
                float tt = Time.time * a.speed + a.phase;
                Vector2 p = new Vector2(a.anchor.x * view.x, a.anchor.y * view.y) + new Vector2(Mathf.Sin(tt) * 0.6f, Mathf.Cos(tt * 0.8f) * 0.5f);
                a.r.transform.localPosition = new Vector3(p.x, p.y, 5f);
                float breathe = 0.85f + 0.15f * Mathf.Sin(tt * 1.3f);
                a.r.color = a.color.WithAlpha(a.color.a * breathe);
            }

            // Each world's map brings its own backdrop; the menu's color fields step aside for it.
            bool menuBackdrop = levelSelect.Current == LevelSelect.Page.None || levelSelect.Backdrop == LevelSelect.MapBackdrop.Menu;
            if (backdrop.gameObject.activeSelf != menuBackdrop) backdrop.gameObject.SetActive(menuBackdrop);

            if (!interactive && !leaving && t > 0.8f) interactive = true;
            if (interactive && HomeActive) HandleInput();
        }

        void HandleInput()
        {
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
            {
                play.Click();
                return;
            }

            var p = Pointer.current;
            if (p == null) return;
            Vector2 world = cam.ScreenToWorldPoint(p.position.ReadValue());
            MenuButton hit = null;
            foreach (var b in buttons)
                if (b.Contains(world)) hit = b;

            bool isMouse = p is Mouse;
            foreach (var b in buttons) b.SetHovered(isMouse && b == hit);

            if (p.press.wasPressedThisFrame)
            {
                pressedButton = hit;
                if (hit) hit.SetPressed(true);
            }

            if (pressedButton)
            {
                bool inside = pressedButton.Contains(world);
                pressedButton.SetPressed(p.press.isPressed && inside);
                if (p.press.wasReleasedThisFrame)
                {
                    var b = pressedButton;
                    pressedButton = null;
                    b.SetPressed(false);
                    if (inside) b.Click();
                }
            }
        }

        void OnPlay()
        {
            if (leaving) return;
            leaving = true;
            interactive = false;
            AudioManager.Instance?.PlayClick();
            flower.Celebrate();
            StartCoroutine(PlayRoutine());
        }

        IEnumerator PlayRoutine()
        {
            yield return new WaitForSeconds(0.28f);
            PlayRequested?.Invoke();
        }

        IEnumerator ChooseRoutine(int level)
        {
            leaving = true;
            yield return new WaitForSeconds(0.22f);
            LevelChosen?.Invoke(level);
        }

        /// <summary>Test hook (PC auto-test): clicks a menu button by name ("play", "levels", "settings").</summary>
        public void SimulateClick(string name)
        {
            // SETTINGS: "back", "sfx", "music", "lang:tr|en".
            if (settingsPanel && settingsPanel.IsOpen)
            {
                var parts = name.Split(':');
                settingsPanel.Simulate(parts[0], parts.Length > 1 ? parts[1] : null);
                return;
            }
            // LEVELS screens: "back", "world:N", "level:N", "scroll:units".
            if (levelSelect && levelSelect.Current != LevelSelect.Page.None)
            {
                var parts = name.Split(':');
                levelSelect.Simulate(parts[0], parts.Length > 1 ? parts[1] : null);
                return;
            }
            var b = name switch
            {
                "play" => play,
                "levels" => levels,
                "settings" => settings,
                _ => null
            };
            if (b) b.Click();
        }

        ParticleSystem CreateBokeh()
        {
            var go = new GameObject("Bokeh");
            go.transform.SetParent(backdrop, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 15f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.95f);
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.75f, 0.8f, 1f), 0f), new GradientColorKey(new Color(0.55f, 0.5f, 1f), 0.5f), new GradientColorKey(theme.cyan, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(grad) { mode = ParticleSystemGradientMode.RandomColor };
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 30;

            var emission = ps.emission;
            emission.rateOverTime = 2.2f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(8f, 15f, 0.1f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);
            vel.y = new ParticleSystem.MinMaxCurve(0.04f, 0.14f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.13f, 0.3f), new GradientAlphaKey(0.1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = theme.glowMaterial;
            r.sortingOrder = -85;
            VisualFactory.SetGlow(r, 1f, theme.GlowSprite.texture);
            ps.Play();
            return ps;
        }
    }
}
