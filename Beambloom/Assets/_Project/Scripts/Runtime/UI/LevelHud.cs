using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace Beambloom
{
    /// <summary>
    /// Quiet HUD: a back button top-left, the world name and level number at the top center and,
    /// once solved, a pulsing "continue" arrow at the bottom.
    /// Positioned against the safe area.
    /// </summary>
    public class LevelHud : MonoBehaviour
    {
        Theme theme;
        CameraFitter fitter;
        Transform nextRoot;
        SpriteRenderer nextIcon, nextRing, nextGlow;
        float nextAlpha, nextTarget;
        MenuButton back;
        bool backPressed;
        TextMeshPro worldText, levelText;
        int levelIndex;

        /// <summary>
        /// The title texts live on Unity's built-in "UI" layer and are drawn by an overlay camera after bloom,
        /// so a bright beam passing under them never washes the letters out.
        /// </summary>
        const int OverlayLayer = 5;
        Camera mainCam, overlayCam;

        /// <summary>Raised when the back button (top-left) is tapped: leave the level for the LEVELS map.</summary>
        public event Action BackRequested;

        /// <summary>True when a world point is on a HUD button (the board ignores taps there).</summary>
        public bool IsOverButton(Vector2 world) => back && back.gameObject.activeInHierarchy && back.Contains(world);

        public void Setup(Theme t, int levelCount, int current, CameraFitter cameraFitter, TMP_FontAsset titleFont, TMP_FontAsset bodyFont)
        {
            theme = t;
            levelIndex = current;
            if (fitter != cameraFitter)
            {
                if (fitter) fitter.Fitted -= Layout;
                fitter = cameraFitter;
                SetupOverlayCamera(fitter.GetComponent<Camera>());
                fitter.Fitted += Layout;
            }

            if (!nextRoot) Build(titleFont, bodyFont);
            RefreshTexts();

            nextTarget = nextAlpha = 0f;
            ApplyNext();
            Layout();
        }

        void Build(TMP_FontAsset titleFont, TMP_FontAsset bodyFont)
        {
            nextRoot = new GameObject("Next").transform;
            nextRoot.SetParent(transform, false);
            nextGlow = VisualFactory.Sprite(nextRoot, "Glow", theme.GlowSprite, theme.glowMaterial, Color.white, 50, 1.8f);
            VisualFactory.SetGlow(nextGlow, 1.2f);
            nextRing = VisualFactory.Sprite(nextRoot, "Ring", ProceduralArt.Ring, theme.glowMaterial, Color.white, 51, 0.9f);
            VisualFactory.SetGlow(nextRing, 1.5f);
            nextIcon = VisualFactory.Sprite(nextRoot, "Icon", ProceduralArt.Chevron, theme.glowMaterial, Color.white, 52, 0.75f);
            VisualFactory.SetGlow(nextIcon, 2f);

            // Back to the LEVELS map: same round glass button as the menu, kept small and quiet.
            back = MenuButton.Create(transform, "Back", theme, MenuButton.Style.Round, new Vector2(0.78f, 0.78f), new Color(0.78f, 0.80f, 1f), 60);
            back.AddIcon(MenuArt.BackIcon, new Color(0.88f, 0.89f, 1f), 0.46f, new Vector2(-0.02f, 0f), 75);
            back.SetVisibility(0.85f);

            // Where the player is: small world name over the level number.
            worldText = MenuText.Create(transform, "World", bodyFont, "", 2.1f, new Color(0.70f, 0.74f, 0.95f, 0.85f), 60);
            worldText.characterSpacing = 12f;
            levelText = MenuText.Create(transform, "Level", titleFont, "", 3.5f, new Color(0.93f, 0.94f, 1f, 0.95f), 60);
            levelText.characterSpacing = 8f;
            worldText.gameObject.layer = levelText.gameObject.layer = OverlayLayer;
            // A soft dark halo (invisible on the night sky) keeps the letters apart from a beam passing behind them.
            var halo = new Color(0.03f, 0.04f, 0.10f, 0.8f);
            MenuText.Style(worldText, Color.clear, 0f, halo, 0f, 0.6f);
            MenuText.Style(levelText, Color.clear, 0f, halo, 0f, 0.6f);
            Loc.Changed += RefreshTexts;
        }

        void RefreshTexts()
        {
            if (!worldText) return;
            string world = LevelSelect.WorldOf(levelIndex, out int number);
            worldText.text = world;
            levelText.text = Loc.T("level", number);
        }

        void SetupOverlayCamera(Camera cam)
        {
            if (!cam || overlayCam) return;
            mainCam = cam;
            var go = new GameObject("HudOverlayCamera");
            go.transform.SetParent(cam.transform, false);
            overlayCam = go.AddComponent<Camera>();
            overlayCam.orthographic = true;
            overlayCam.cullingMask = 1 << OverlayLayer;
            overlayCam.nearClipPlane = cam.nearClipPlane;
            overlayCam.farClipPlane = cam.farClipPlane;
            var data = overlayCam.GetUniversalAdditionalCameraData();
            data.renderType = CameraRenderType.Overlay;
            data.renderPostProcessing = false;
            cam.GetUniversalAdditionalCameraData().cameraStack.Add(overlayCam);
            cam.cullingMask &= ~(1 << OverlayLayer);
            SyncOverlayCamera();
        }

        void SyncOverlayCamera()
        {
            if (overlayCam && mainCam) overlayCam.orthographicSize = mainCam.orthographicSize;
        }

        void LateUpdate() => SyncOverlayCamera();

        void OnDestroy()
        {
            Loc.Changed -= RefreshTexts;
            if (fitter) fitter.Fitted -= Layout;
        }

        void Layout()
        {
            if (!fitter || !nextRoot) return;
            Rect safe = fitter.SafeWorldRect;
            // HUD sizes are designed for the 6x9 framing; UiScale keeps them the same size on screen.
            float ui = fitter.UiScale;
            nextRoot.position = new Vector3(safe.center.x, safe.yMin + 1.25f * ui, 0f);
            back.transform.position = new Vector3(safe.xMin + 0.7f * ui, safe.yMax - 0.8f * ui, 0f);
            back.transform.localScale = Vector3.one * ui;
            worldText.transform.position = new Vector3(safe.center.x, safe.yMax - 0.55f * ui, 0f);
            worldText.transform.localScale = Vector3.one * ui;
            levelText.transform.position = new Vector3(safe.center.x, safe.yMax - 0.9f * ui, 0f);
            levelText.transform.localScale = Vector3.one * ui;
        }

        void HandleBack()
        {
            var p = Pointer.current;
            if (p == null || !back) return;
            var cam = fitter ? fitter.GetComponent<Camera>() : Camera.main;
            Vector2 world = cam.ScreenToWorldPoint(p.position.ReadValue());
            bool over = back.Contains(world);
            back.SetHovered(p is Mouse && over);
            if (p.press.wasPressedThisFrame && over) backPressed = true;
            back.SetPressed(backPressed && p.press.isPressed && over);
            if (backPressed && p.press.wasReleasedThisFrame)
            {
                backPressed = false;
                back.SetPressed(false);
                if (over)
                {
                    back.Click();
                    BackRequested?.Invoke();
                }
            }
        }

        /// <summary>Test hook (PC auto-test): taps the back button.</summary>
        public void SimulateBack() => BackRequested?.Invoke();

        public void ShowNext() => nextTarget = 1f;
        public void HideNext() => nextTarget = 0f;

        void Update()
        {
            if (!nextRoot) return;
            nextAlpha = Mathf.MoveTowards(nextAlpha, nextTarget, Time.deltaTime * 2.5f);
            ApplyNext();
            HandleBack();
        }

        void ApplyNext()
        {
            if (!nextRoot) return;
            float pulse = 1f + 0.06f * Mathf.Sin(Time.time * 2.4f);
            float ui = fitter ? fitter.UiScale : 1f;
            nextRoot.localScale = Vector3.one * (Mathf.Lerp(0.85f, 1f, Ease.OutCubic(nextAlpha)) * pulse * ui);
            nextGlow.color = theme.glassRim.WithAlpha(0.14f * nextAlpha); // neutral: not tied to any beam color
            nextRing.color = theme.glassRim.WithAlpha(0.7f * nextAlpha);
            nextIcon.color = theme.glassRim.WithAlpha(nextAlpha);
            nextRoot.gameObject.SetActive(nextAlpha > 0.001f);
        }
    }
}
