using System;
using UnityEngine;

namespace Beambloom
{
    /// <summary>
    /// Fits the orthographic camera so the board plus the top/bottom UI margin sit inside the screen's safe area (notch,
    /// home indicator). Works at every aspect ratio.
    /// The camera always frames at least a fixed <see cref="Frame"/> (8x14 cells), whatever the level's
    /// grid size, so pieces, beams and flowers keep one size across all levels. Smaller grids sit centered.
    /// The menus and the HUD are designed for the old 6x9 framing; <see cref="UiScale"/> tells them how much
    /// larger to draw themselves in world units so they keep their on-screen size.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFitter : MonoBehaviour
    {
        [SerializeField] float sideMargin = 0.75f;
        [SerializeField] float topReserve = 1.8f;
        [SerializeField] float bottomReserve = 2.4f;

        public event Action Fitted;
        public Rect SafeWorldRect { get; private set; }
        public Vector2 ViewSize => new(Cam.orthographicSize * 2f * Cam.aspect, Cam.orthographicSize * 2f);

        /// <summary>Grid area every level is framed for (cells).</summary>
        public static readonly Vector2 Frame = new(8f, 14f);

        /// <summary>The same frame in world units (cells are <see cref="Board.CellSize"/> apart).</summary>
        static Vector2 FrameWorld => Frame * Board.CellSize;

        /// <summary>The framing the UI was designed against (a 6x9 board).</summary>
        static readonly Vector2 UiReference = new(6f, 9f);

        /// <summary>
        /// How much larger (in world units) UI must be drawn to keep its designed on-screen size
        /// with the current camera. 1 = the 6x9 framing the UI was designed for.
        /// </summary>
        public float UiScale { get; private set; } = 1f;

        Camera cam;
        Camera Cam => cam ? cam : cam = GetComponent<Camera>();
        Vector2 contentSize = new(6f, 9f);
        Vector2 contentCenter;
        Rect lastSafe;
        Vector2Int lastScreen;

        void Awake() => cam = GetComponent<Camera>();

        bool hasOverride;
        Vector2 overrideCenter;
        float overrideHalfHeight;

        /// <summary>Frames an exact world rectangle instead of the board (used by the PC icon renderer).</summary>
        public void SetOverride(Vector2 center, float halfHeight)
        {
            hasOverride = true;
            overrideCenter = center;
            overrideHalfHeight = halfHeight;
            Fit();
        }

        public void SetContent(Vector2 size, Vector2 center)
        {
            contentSize = size;
            contentCenter = center;
            Fit();
        }

        void LateUpdate()
        {
            if (Screen.safeArea != lastSafe || Screen.width != lastScreen.x || Screen.height != lastScreen.y)
                Fit();
        }

        public void Fit()
        {
            if (!cam) cam = GetComponent<Camera>();
            float sw = Screen.width, sh = Screen.height;
            if (sw <= 0f || sh <= 0f) return;

            Rect safe = Screen.safeArea;
            lastSafe = safe;
            lastScreen = new Vector2Int(Screen.width, Screen.height);

            if (hasOverride)
            {
                UiScale = 1f;
                cam.orthographicSize = overrideHalfHeight;
                transform.position = new Vector3(overrideCenter.x, overrideCenter.y, transform.position.z);
                SafeWorldRect = new Rect(overrideCenter - ViewSize * 0.5f, ViewSize);
                Fitted?.Invoke();
                return;
            }

            float fx = Mathf.Max(0.1f, safe.width / sw);
            float fy = Mathf.Max(0.1f, safe.height / sh);
            float aspect = sw / sh;

            // Camera size the UI was designed for (6x9 board).
            float FitSize(Vector2 cells, float uiScale) => Mathf.Max(
                (cells.x + sideMargin * 2f * uiScale) * 0.5f / (aspect * fx),
                (cells.y + (topReserve + bottomReserve) * uiScale) * 0.5f / fy);
            float referenceSize = FitSize(UiReference, 1f);

            // The margins and HUD reserves belong to the UI, so they grow with UiScale; a few rounds settle it.
            Vector2 area = Vector2.Max(contentSize, FrameWorld);
            float ui = 1f, size = referenceSize;
            for (int i = 0; i < 6; i++)
            {
                size = FitSize(area, ui);
                ui = size / referenceSize;
            }
            UiScale = ui;
            cam.orthographicSize = size;

            // Align the content area's center with the safe area's center.
            float regionCenterY = contentCenter.y + (topReserve - bottomReserve) * 0.5f * ui;
            float safeOffsetX = safe.center.x / sw - 0.5f;
            float safeOffsetY = safe.center.y / sh - 0.5f;
            var p = transform.position;
            p.x = contentCenter.x - safeOffsetX * size * 2f * aspect;
            p.y = regionCenterY - safeOffsetY * size * 2f;
            transform.position = p;

            Vector3 bl = cam.ScreenToWorldPoint(new Vector3(safe.xMin, safe.yMin, 0f));
            Vector3 tr = cam.ScreenToWorldPoint(new Vector3(safe.xMax, safe.yMax, 0f));
            SafeWorldRect = Rect.MinMaxRect(bl.x, bl.y, tr.x, tr.y);
            Fitted?.Invoke();
        }
    }
}
