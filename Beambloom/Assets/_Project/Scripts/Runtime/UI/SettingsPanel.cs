using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Beambloom
{
    /// <summary>
    /// SETTINGS screens opened from the main menu:
    ///   Main      - sound effects and music switches, and a LANGUAGE row showing the current language.
    ///   Languages - the list of available languages; the selected one carries a check mark.
    /// Same building blocks and header as the LEVELS screens.
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        enum Page { Main, Languages }

        const float DesignWidth = 7.5f;
        const float HeaderHeight = 1.45f;
        const float RowWidth = 5.6f, RowHeight = 1.25f, RowGap = 0.32f;
        // Switch parts are built at double size and shown at half scale, so the tile sprite's
        // corners come out at a tighter radius: a rounded rectangle, not a stretched ellipse.
        const float SwitchWidth = 1.1f, SwitchHeight = 0.58f, KnobSize = 0.44f, SwitchBuildScale = 2f;

        static readonly Language[] Languages = { Language.Turkish, Language.English };

        public event Action BackToHome;
        public bool IsOpen { get; private set; }

        Theme theme;
        CameraFitter fitter;
        TMP_FontAsset titleFont, bodyFont;
        Camera cam;
        bool built, leaving;
        float openedAt, scale = 1f;
        Page page;

        // Header (shared by both pages).
        MenuButton back;
        TextMeshPro title;

        // Main page.
        Transform mainRoot;
        MenuButton sfxRow, musicRow, languageRow;
        TextMeshPro sfxLabel, musicLabel, languageLabel, languageValue;
        readonly List<MenuButton> mainRows = new();
        Switch sfxSwitch, musicSwitch;

        // Languages page.
        Transform languagesRoot;
        readonly List<MenuButton> languageRows = new();
        readonly List<SpriteRenderer> languageChecks = new();
        readonly List<float> checkValues = new();

        MenuButton pressedButton;

        class Switch
        {
            public Transform root;
            public SpriteRenderer track, rim, knob, knobGlow;
            public float value; // 0 off, 1 on (animated)
        }

        static string LanguageName(Language l) => l == Language.Turkish ? Loc.T("turkish") : Loc.T("english");

        List<MenuButton> Rows => page == Page.Main ? mainRows : languageRows;

        public void Init(Theme t, CameraFitter cameraFitter, TMP_FontAsset title, TMP_FontAsset body)
        {
            theme = t;
            fitter = cameraFitter;
            titleFont = title;
            bodyFont = body;
        }

        void OnDestroy()
        {
            if (fitter) fitter.Fitted -= Layout;
            Loc.Changed -= RefreshTexts;
        }

        public void Open()
        {
            gameObject.SetActive(true);
            if (!built) Build();
            IsOpen = true;
            sfxSwitch.value = AudioManager.SfxOn ? 1f : 0f;
            musicSwitch.value = AudioManager.MusicOn ? 1f : 0f;
            ShowPage(Page.Main);
        }

        public void Close()
        {
            IsOpen = false;
            StopAllCoroutines();
            gameObject.SetActive(false);
        }

        void ShowPage(Page p)
        {
            page = p;
            leaving = false;
            pressedButton = null;
            openedAt = Time.time;
            mainRoot.gameObject.SetActive(p == Page.Main);
            languagesRoot.gameObject.SetActive(p == Page.Languages);
            for (int i = 0; i < Languages.Length; i++) checkValues[i] = Loc.Current == Languages[i] ? 1f : 0f;
            RefreshTexts();
            Layout();
            Update();
        }

        // ---------------- Build ----------------

        void Build()
        {
            built = true;
            cam = fitter.GetComponent<Camera>();
            fitter.Fitted += Layout;
            Loc.Changed += RefreshTexts;

            Color accent = new(0.78f, 0.80f, 1f);
            Color titleColor = new(0.92f, 0.93f, 1f);
            Color iconColor = new(0.86f, 0.88f, 1f);

            back = MenuButton.Create(transform, "Back", theme, MenuButton.Style.Round, new Vector2(0.86f, 0.86f), accent, 300);
            back.AddIcon(MenuArt.BackIcon, iconColor, 0.5f, new Vector2(-0.02f, 0f), 315);
            back.Clicked += OnBack;
            title = MenuText.Create(transform, "Title", titleFont, "", 4.2f, titleColor, 320);
            title.characterSpacing = 10f;

            // Main page.
            mainRoot = new GameObject("Main").transform;
            mainRoot.SetParent(transform, false);

            sfxRow = MakeRow(mainRoot, "SoundEffects", MenuArt.SpeakerIcon, accent, iconColor, mainRows, out sfxLabel);
            sfxSwitch = MakeSwitch(sfxRow.transform.GetChild(0));
            sfxRow.Clicked += () =>
            {
                AudioManager.SfxOn = !AudioManager.SfxOn;
                AudioManager.Instance?.PlayClick(); // heard only when switching on
            };

            musicRow = MakeRow(mainRoot, "Music", MenuArt.MusicIcon, accent, iconColor, mainRows, out musicLabel);
            musicSwitch = MakeSwitch(musicRow.transform.GetChild(0));
            musicRow.Clicked += () =>
            {
                AudioManager.MusicOn = !AudioManager.MusicOn;
                AudioManager.Instance?.PlayClick();
            };

            // LANGUAGE: shows the current language on the right with a chevron; opens the list.
            languageRow = MakeRow(mainRoot, "Language", MenuArt.GlobeIcon, accent, iconColor, mainRows, out languageLabel);
            var langBody = languageRow.transform.GetChild(0);
            var chevron = languageRow.AddIcon(MenuArt.BackIcon, new Color(0.70f, 0.74f, 0.95f), 0.42f, new Vector2(RowWidth * 0.5f - 0.5f, 0f), 222);
            chevron.flipX = true;
            languageValue = MenuText.Create(langBody, "Value", titleFont, "", 2.7f, new Color(0.70f, 0.74f, 0.95f), 221);
            languageValue.characterSpacing = 6f;
            languageValue.alignment = TextAlignmentOptions.Right;
            languageValue.rectTransform.sizeDelta = new Vector2(2.4f, 1f);
            languageValue.transform.localPosition = new Vector3(RowWidth * 0.5f - 0.82f - 1.2f, 0.02f, 0f);
            languageRow.Clicked += () =>
            {
                AudioManager.Instance?.PlayClick();
                ShowPage(Page.Languages);
            };

            // Languages page.
            languagesRoot = new GameObject("Languages").transform;
            languagesRoot.SetParent(transform, false);
            foreach (var language in Languages)
            {
                var row = MenuButton.Create(languagesRoot, "Language" + language, theme, MenuButton.Style.Tile, new Vector2(RowWidth, RowHeight), accent, 200);
                var label = row.AddText(titleFont, LanguageName(language), 3.1f, new Color(0.92f, 0.93f, 1f), Vector2.zero, 220);
                label.characterSpacing = 6f;
                label.alignment = TextAlignmentOptions.Left;
                label.rectTransform.sizeDelta = new Vector2(3.6f, 1f);
                label.transform.localPosition = new Vector3(-RowWidth * 0.5f + 0.6f + 1.8f, 0.02f, 0f);
                var check = VisualFactory.Sprite(row.transform.GetChild(0), "Check", MenuArt.CheckIcon, theme.glowMaterial, Color.white, 222, 0.5f);
                check.transform.localPosition = new Vector3(RowWidth * 0.5f - 0.65f, 0f, 0f);
                VisualFactory.SetGlow(check, 1.4f);
                var chosen = language;
                row.Clicked += () => ChooseLanguage(chosen);
                languageRows.Add(row);
                languageChecks.Add(check);
                checkValues.Add(0f);
            }
        }

        MenuButton MakeRow(Transform parent, string rowName, Sprite icon, Color accent, Color iconColor, List<MenuButton> list, out TextMeshPro label)
        {
            var row = MenuButton.Create(parent, rowName, theme, MenuButton.Style.Tile, new Vector2(RowWidth, RowHeight), accent, 200);
            row.AddIcon(icon, iconColor, 0.56f, new Vector2(-RowWidth * 0.5f + 0.6f, 0f), 216);
            label = row.AddText(titleFont, "", 3.1f, new Color(0.92f, 0.93f, 1f), Vector2.zero, 220);
            label.characterSpacing = 6f;
            label.alignment = TextAlignmentOptions.Left;
            label.rectTransform.sizeDelta = new Vector2(3.4f, 1f);
            label.transform.localPosition = new Vector3(-RowWidth * 0.5f + 1.15f + 1.7f, 0.02f, 0f);
            list.Add(row);
            return row;
        }

        Switch MakeSwitch(Transform parent)
        {
            const float k = SwitchBuildScale;
            var sw = new Switch { root = new GameObject("Switch").transform };
            sw.root.SetParent(parent, false);
            sw.root.localPosition = new Vector3(RowWidth * 0.5f - 0.45f - SwitchWidth * 0.5f, 0f, 0f);
            sw.root.localScale = Vector3.one / k;
            sw.track = Sliced(sw.root, "Track", MenuArt.Tile, theme.spriteMaterial, 230, new Vector2(SwitchWidth, SwitchHeight) * k);
            sw.rim = Sliced(sw.root, "Rim", MenuArt.TileRim, theme.glowMaterial, 231, new Vector2(SwitchWidth, SwitchHeight) * k);
            VisualFactory.SetGlow(sw.rim, 1.1f);
            sw.knobGlow = VisualFactory.Sprite(sw.root, "KnobGlow", theme.GlowSprite, theme.glowMaterial, Color.white, 232, KnobSize * 2.2f * k);
            VisualFactory.SetGlow(sw.knobGlow, 1.2f);
            sw.knob = Sliced(sw.root, "Knob", MenuArt.Tile, theme.spriteMaterial, 233, new Vector2(KnobSize, KnobSize) * k);
            return sw;
        }

        static SpriteRenderer Sliced(Transform parent, string spriteName, Sprite sprite, Material material, int order, Vector2 size)
        {
            var sr = VisualFactory.Sprite(parent, spriteName, sprite, material, Color.white, order);
            sr.drawMode = SpriteDrawMode.Sliced;
            sr.size = size;
            return sr;
        }

        void RefreshTexts()
        {
            if (!built) return;
            title.text = page == Page.Main ? Loc.T("settings") : Loc.T("language");
            sfxLabel.text = Loc.T("sfx");
            musicLabel.text = Loc.T("music");
            languageLabel.text = Loc.T("language");
            languageValue.text = LanguageName(Loc.Current);
        }

        // ---------------- Layout ----------------

        void Layout()
        {
            if (!built) return;
            Rect safe = fitter.SafeWorldRect;
            float cx = safe.center.x;
            float ui = fitter.UiScale;
            scale = Mathf.Min(1f, safe.width / (DesignWidth * ui)) * ui;
            float s = scale;
            float headerY = safe.yMax - 0.72f * s;

            back.transform.position = new Vector3(safe.xMin + 0.72f * s, headerY, 0f);
            back.transform.localScale = Vector3.one * s;
            title.transform.position = new Vector3(cx, headerY, 0f);
            title.transform.localScale = Vector3.one * s;

            foreach (var list in new[] { mainRows, languageRows })
            {
                float y = safe.yMax - (HeaderHeight + 0.55f) * s;
                foreach (var row in list)
                {
                    float h = row.Size.y;
                    row.transform.localScale = Vector3.one * s;
                    row.transform.position = new Vector3(cx, y - h * 0.5f * s, 0f);
                    y -= (h + RowGap) * s;
                }
            }
        }

        // ---------------- Update ----------------

        void Update()
        {
            if (!built || !IsOpen) return;
            float t = Time.time - openedAt;
            float pageAlpha = Ease.OutCubic(Mathf.Clamp01(t / 0.35f));
            back.SetVisibility(pageAlpha);
            title.alpha = pageAlpha;

            float dt = Time.unscaledDeltaTime;
            var rows = Rows;
            for (int i = 0; i < rows.Count; i++)
            {
                float k = Ease.OutCubic(Mathf.Clamp01((t - 0.05f - i * 0.06f) / 0.4f));
                rows[i].SetVisibility(k);
                rows[i].transform.GetChild(0).localPosition = new Vector3(0f, (1f - k) * -0.3f, 0f);
                if (page == Page.Languages)
                {
                    checkValues[i] = Mathf.MoveTowards(checkValues[i], Loc.Current == Languages[i] ? 1f : 0f, dt / 0.15f);
                    float c = Ease.OutBack(checkValues[i]);
                    languageChecks[i].transform.localScale = Vector3.one * 0.5f * Mathf.Max(0f, c);
                    languageChecks[i].color = Color.white.WithAlpha(0.95f * checkValues[i] * k);
                }
            }

            if (page == Page.Main)
            {
                ApplySwitch(sfxSwitch, AudioManager.SfxOn, Ease.OutCubic(Mathf.Clamp01((t - 0.05f) / 0.4f)), dt);
                ApplySwitch(musicSwitch, AudioManager.MusicOn, Ease.OutCubic(Mathf.Clamp01((t - 0.11f) / 0.4f)), dt);
                languageValue.alpha = Ease.OutCubic(Mathf.Clamp01((t - 0.17f) / 0.4f));
            }

            if (t > 0.3f && !leaving) HandleInput();
        }

        void ApplySwitch(Switch sw, bool on, float alpha, float dt)
        {
            sw.value = Mathf.MoveTowards(sw.value, on ? 1f : 0f, dt / 0.16f);
            float v = Ease.InOutSine(sw.value);
            Color onColor = Color.Lerp(theme.cyan, new Color(0.62f, 0.55f, 1f), 0.35f);
            Color offColor = new(0.06f, 0.07f, 0.15f);
            sw.track.color = Color.Lerp(offColor, onColor, v).WithAlpha(0.95f * alpha);
            sw.rim.color = Color.Lerp(new Color(0.55f, 0.58f, 0.78f), Color.white, v).WithAlpha((0.45f + 0.35f * v) * alpha);
            float travel = (SwitchWidth - KnobSize) * 0.5f - 0.07f;
            var pos = new Vector3(Mathf.Lerp(-travel, travel, v) * SwitchBuildScale, 0f, 0f);
            sw.knob.transform.localPosition = pos;
            sw.knob.color = Color.Lerp(new Color(0.55f, 0.58f, 0.72f), Color.white, v).WithAlpha(alpha);
            sw.knobGlow.transform.localPosition = pos;
            sw.knobGlow.color = Color.white.WithAlpha(0.3f * v * alpha);
        }

        // ---------------- Input ----------------

        void HandleInput()
        {
            var p = Pointer.current;
            if (p == null) return;
            Vector2 world = cam.ScreenToWorldPoint(p.position.ReadValue());
            bool isMouse = p is Mouse;
            var rows = Rows;

            MenuButton hit = back.Contains(world) ? back : null;
            if (!hit)
                foreach (var row in rows)
                    if (row.Contains(world)) hit = row;
            back.SetHovered(isMouse && hit == back);
            foreach (var row in rows) row.SetHovered(isMouse && hit == row);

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

        void ChooseLanguage(Language language)
        {
            AudioManager.Instance?.PlayClick();
            Loc.Current = language; // stays on the list; the player leaves with the back button
        }

        void OnBack()
        {
            AudioManager.Instance?.PlayClick();
            if (page == Page.Languages)
            {
                ShowPage(Page.Main);
                return;
            }
            Close();
            BackToHome?.Invoke();
        }

        /// <summary>Test hook (PC auto-test): "back", "sfx", "music", "language" (opens the list), "lang:tr|en".</summary>
        public void Simulate(string command, string arg)
        {
            switch (command)
            {
                case "back": OnBack(); break;
                case "sfx": sfxRow.Click(); break;
                case "music": musicRow.Click(); break;
                case "language": languageRow.Click(); break;
                case "lang": languageRows[arg == "en" ? 1 : 0].Click(); break;
            }
        }
    }
}
