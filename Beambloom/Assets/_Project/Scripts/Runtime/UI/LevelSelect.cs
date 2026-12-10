using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Beambloom
{
    /// <summary>
    /// LEVELS screens, opened from the main menu:
    ///   Worlds - one card per world; space is open, later worlds are greyed out and locked ("coming soon").
    ///   Map    - the levels of a world as round stops on a winding light path that runs downward from a
    ///            light source. The path is lit up to the furthest unlocked level. Scrolls vertically.
    /// Built like the main menu: world-space sprites + TextMeshPro, laid out against the camera's safe area.
    /// </summary>
    public class LevelSelect : MonoBehaviour
    {
        public enum Page { None, Worlds, Map }

        /// <summary>What sits behind a world's level map.</summary>
        public enum MapBackdrop
        {
            /// <summary>The main menu's drifting color fields.</summary>
            Menu,
            /// <summary>The in-game backdrop (space: even navy with drifting star dust).</summary>
            Game
        }

        struct World
        {
            public string nameKey; // Loc key
            public int firstLevel, levelCount;
            public bool available;
            public MapBackdrop backdrop;
        }

        // Later worlds are placeholders until their biomes are decided.
        static readonly World[] Worlds =
        {
            new() { nameKey = "world.space", firstLevel = 0, levelCount = 50, available = true, backdrop = MapBackdrop.Game },
            new() { nameKey = "comingSoon" },
            new() { nameKey = "comingSoon" },
            new() { nameKey = "comingSoon" },
        };

        /// <summary>Name of the world a level belongs to and the level's number inside that world (1-based).</summary>
        public static string WorldOf(int level, out int number)
        {
            foreach (var w in Worlds)
            {
                if (!w.available || level < w.firstLevel || level >= w.firstLevel + w.levelCount) continue;
                number = level - w.firstLevel + 1;
                return Loc.T(w.nameKey);
            }
            number = level + 1;
            return "";
        }

        const float DesignWidth = 7.5f;
        const float HeaderHeight = 1.45f;
        const float CardWidth = 5.6f, CardHeight = 1.6f, CardGap = 0.32f;
        const float NodeSpacing = 1.7f, PathAmplitude = 1.35f, NodeSize = 0.92f;
        const float SourceAbove = 1.5f; // light source sits this far above the first level
        const int SamplesPerSegment = 14;

        public event Action BackToHome;
        public event Action<int> LevelChosen;
        public Page Current { get; private set; }

        /// <summary>Backdrop the open page wants (the world list keeps the menu's).</summary>
        public MapBackdrop Backdrop => Current == Page.Map ? Worlds[world].backdrop : MapBackdrop.Menu;

        Theme theme;
        CameraFitter fitter;
        TMP_FontAsset titleFont, bodyFont;
        Camera cam;
        int levelCount;
        int world;
        bool built;

        // Shared page state.
        float openedAt;
        bool leaving;
        float scale = 1f;

        // ---- Worlds page ----
        Transform worldsRoot;
        MenuButton worldsBack;
        TextMeshPro worldsTitle;
        readonly List<MenuButton> worldCards = new();
        readonly List<TextMeshPro> worldProgress = new();
        readonly List<TextMeshPro> worldNames = new();
        readonly List<SpriteRenderer> worldChecks = new();
        readonly List<float> cardShake = new();

        // ---- Map page ----
        Transform mapRoot, mapScroll;
        MenuButton mapBack;
        TextMeshPro mapTitle, mapCount;
        SpriteRenderer mapCountIcon;
        readonly List<Node> nodes = new();
        readonly List<(SpriteRenderer r, Color c)> sourceSprites = new();
        Transform sourceRoot;
        LineRenderer pathDim, pathGlow, pathCore;
        readonly List<Vector3> pathLocal = new();
        readonly List<Vector3> clipBuffer = new();
        float scroll, scrollVelocity, maxScroll;
        float viewTop, viewBottom;

        // ---- Input ----
        MenuButton pressedButton;
        Node pressedNode;
        int pressedCard = -1;
        bool dragging, pointerDown;
        float pressY, pressScroll, lastPointerY;

        class Node
        {
            public Transform root;
            public int level;
            public bool exists, unlocked, completed, current;
            public SpriteRenderer halo;
            public float shake, bounce = 1f, press;
            public readonly List<(SpriteRenderer r, Color c)> sprites = new();
            public readonly List<(TextMeshPro t, Color c)> texts = new();
        }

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

        void RefreshTexts()
        {
            if (!built) return;
            worldsTitle.text = Loc.T("realms");
            for (int i = 0; i < worldNames.Count; i++) worldNames[i].text = Loc.T(Worlds[i].nameKey);
            mapTitle.text = Loc.T(Worlds[world].nameKey);
        }

        // ---------------- Open / close ----------------

        public void Open(Page page, int availableLevels, int worldIndex = 0)
        {
            levelCount = availableLevels;
            gameObject.SetActive(true);
            if (!built) Build();
            world = worldIndex;
            Current = page;
            worldsRoot.gameObject.SetActive(page == Page.Worlds);
            mapRoot.gameObject.SetActive(page == Page.Map);
            if (page == Page.Worlds) RefreshWorlds();
            else RefreshMap();
            openedAt = Time.time;
            leaving = false;
            pressedButton = null;
            pressedNode = null;
            pressedCard = -1;
            dragging = pointerDown = false;
            Layout();
            if (page == Page.Map) FocusCurrent();
            Update();
        }

        public void Close()
        {
            Current = Page.None;
            gameObject.SetActive(false);
        }

        // ---------------- Build ----------------

        void Build()
        {
            built = true;
            cam = fitter.GetComponent<Camera>();
            fitter.Fitted += Layout;
            Loc.Changed += RefreshTexts;

            Color headerAccent = new(0.78f, 0.80f, 1f);
            Color titleColor = new(0.92f, 0.93f, 1f);

            // Worlds page.
            worldsRoot = new GameObject("Worlds").transform;
            worldsRoot.SetParent(transform, false);
            worldsBack = MakeBack(worldsRoot, headerAccent);
            worldsTitle = MenuText.Create(worldsRoot, "Title", titleFont, Loc.T("realms"), 4.2f, titleColor, 320);
            worldsTitle.characterSpacing = 10f;

            for (int i = 0; i < Worlds.Length; i++)
            {
                var w = Worlds[i];
                Color accent = w.available ? Color.Lerp(theme.cyan, new Color(0.62f, 0.55f, 1f), 0.45f) : new Color(0.5f, 0.52f, 0.6f);
                var card = MenuButton.Create(worldsRoot, "World" + (i + 1), theme, MenuButton.Style.Tile, new Vector2(CardWidth, CardHeight), accent, 200);
                Color iconColor = w.available ? Color.Lerp(accent, Color.white, 0.35f) : new Color(0.55f, 0.57f, 0.66f);
                card.AddIcon(w.available ? MenuArt.PlanetIcon : MenuArt.LockIcon, iconColor, w.available ? 0.95f : 0.62f,
                    new Vector2(-CardWidth * 0.5f + 0.85f, 0f), 216, w.available ? 1.3f : 0f);

                // Name on top, a small "done/total" counter under it. The check mark beside the counter
                // only appears once every level of the world is finished.
                var name = card.AddText(titleFont, Loc.T(w.nameKey), 4.0f, w.available ? new Color(0.95f, 0.96f, 1f) : new Color(0.58f, 0.60f, 0.70f), Vector2.zero, 220);
                LeftAlign(name, new Vector2(-CardWidth * 0.5f + 1.6f, w.available ? 0.16f : 0f));
                name.characterSpacing = 8f;

                TextMeshPro progress = null;
                SpriteRenderer check = null;
                if (w.available)
                {
                    progress = card.AddText(bodyFont, "0/20", 2.3f, new Color(0.72f, 0.76f, 0.98f), Vector2.zero, 220, true);
                    LeftAlign(progress, new Vector2(-CardWidth * 0.5f + 1.62f, -0.33f));
                    progress.characterSpacing = 4f;
                    check = card.AddIcon(MenuArt.CheckIcon, new Color(1f, 1f, 1f, 0.9f), 0.26f, new Vector2(0f, -0.33f), 217, 1.2f);
                }
                int index = i;
                card.Clicked += () => OnWorldClicked(index);
                worldCards.Add(card);
                worldProgress.Add(progress);
                worldNames.Add(name);
                worldChecks.Add(check);
                cardShake.Add(0f);
            }

            // Map page.
            mapRoot = new GameObject("Map").transform;
            mapRoot.SetParent(transform, false);
            mapBack = MakeBack(mapRoot, headerAccent);
            mapTitle = MenuText.Create(mapRoot, "Title", titleFont, Loc.T(Worlds[0].nameKey), 4.2f, titleColor, 320);
            mapTitle.characterSpacing = 10f;
            mapCountIcon = VisualFactory.Sprite(mapRoot, "CountIcon", MenuArt.CheckIcon, theme.glowMaterial, Color.white, 320, 0.3f);
            VisualFactory.SetGlow(mapCountIcon, 1.2f);
            mapCount = MenuText.Create(mapRoot, "Count", bodyFont, "0/20", 2.4f, new Color(0.80f, 0.83f, 1f), 320);

            mapScroll = new GameObject("Scroll").transform;
            mapScroll.SetParent(mapRoot, false);

            // Light source at the head of the path: the same piece as in the game, shining down.
            sourceRoot = new GameObject("Source").transform;
            sourceRoot.SetParent(mapScroll, false);
            sourceRoot.localPosition = new Vector3(0f, SourceAbove, 0f);
            foreach (var sr in LightSource.BuildVisual(sourceRoot, theme, theme.white, 270f, 150))
                sourceSprites.Add((sr, sr.color));

            pathDim = MakeLine("PathDim", 0.07f, 144);
            pathGlow = MakeLine("PathGlow", 0.34f, 145);
            pathCore = MakeLine("PathCore", 0.065f, 146);
            VisualFactory.SetGlow(pathDim, 1f, ProceduralArt.BeamProfile);
            VisualFactory.SetGlow(pathGlow, theme.beamGlowIntensity, ProceduralArt.BeamProfile);
            VisualFactory.SetGlow(pathCore, theme.beamCoreIntensity, ProceduralArt.BeamProfile);

            BuildPath();
            for (int i = 0; i < Worlds[0].levelCount; i++) nodes.Add(MakeNode(i));
        }

        MenuButton MakeBack(Transform parent, Color accent)
        {
            var b = MenuButton.Create(parent, "Back", theme, MenuButton.Style.Round, new Vector2(0.86f, 0.86f), accent, 300);
            b.AddIcon(MenuArt.BackIcon, new Color(0.88f, 0.89f, 1f), 0.5f, new Vector2(-0.02f, 0f), 315);
            b.Clicked += OnBack;
            return b;
        }

        static void LeftAlign(TextMeshPro t, Vector2 leftEdge)
        {
            const float width = 4f;
            t.alignment = TextAlignmentOptions.Left;
            t.rectTransform.sizeDelta = new Vector2(width, 1f);
            t.transform.localPosition = new Vector3(leftEdge.x + width * 0.5f, leftEdge.y, 0f);
        }

        LineRenderer MakeLine(string lineName, float width, int order)
        {
            var go = new GameObject(lineName);
            go.transform.SetParent(mapRoot, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.sharedMaterial = theme.glowMaterial;
            lr.widthMultiplier = width;
            lr.numCornerVertices = 6;
            lr.numCapVertices = 12;
            lr.textureMode = LineTextureMode.Stretch;
            lr.alignment = LineAlignment.TransformZ;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.sortingOrder = order;
            lr.positionCount = 0;
            return lr;
        }

        static Vector3 NodeLocal(int i) => new(PathAmplitude * Mathf.Sin(i * Mathf.PI / 3f), -i * NodeSpacing, 0f);

        void BuildPath()
        {
            // Straight beams from the source to each stop in turn. y falls linearly with the parameter,
            // so the path always runs downward (used for the clipping below).
            int n = Worlds[0].levelCount;
            var pts = new List<Vector3> { new(0f, SourceAbove, 0f) };
            for (int i = 0; i < n; i++) pts.Add(NodeLocal(i));
            pathLocal.Clear();
            for (int i = 0; i < pts.Count - 1; i++)
            {
                // Several samples per straight leg, so the window clipping and lit split stay exact.
                for (int k = 0; k < SamplesPerSegment; k++)
                    pathLocal.Add(Vector3.Lerp(pts[i], pts[i + 1], k / (float)SamplesPerSegment));
            }
            pathLocal.Add(pts[^1]);
        }

        Node MakeNode(int i)
        {
            var node = new Node { level = Worlds[0].firstLevel + i };
            node.root = new GameObject("Level" + (i + 1)).transform;
            node.root.SetParent(mapScroll, false);
            node.root.localPosition = NodeLocal(i);
            return node;
        }

        void Add(Node node, SpriteRenderer sr)
        {
            node.sprites.Add((sr, sr.color));
        }

        /// <summary>Rebuilds a stop's look for its current state (completed / current / locked).</summary>
        void StyleNode(Node node)
        {
            foreach (Transform child in node.root) Destroy(child.gameObject);
            node.sprites.Clear();
            node.texts.Clear();
            node.halo = null;

            Transform body = node.root;
            bool open = node.unlocked;
            Color white = theme.white;

            if (open)
            {
                node.halo = VisualFactory.Sprite(body, "Halo", theme.GlowSprite, theme.glowMaterial, white.WithAlpha(node.current ? 0.42f : 0.2f), 157, NodeSize * 2.3f);
                VisualFactory.SetGlow(node.halo, 1.3f);
                Add(node, node.halo);
            }
            Add(node, VisualFactory.Sprite(body, "Shadow", theme.GlowSprite, theme.spriteMaterial, new Color(0.01f, 0.01f, 0.04f, 0.55f), 158, NodeSize * 1.6f));
            Color face = open ? new Color(0.13f, 0.15f, 0.31f) : new Color(0.075f, 0.085f, 0.16f);
            Add(node, VisualFactory.Sprite(body, "Disc", ProceduralArt.Disc, theme.spriteMaterial, face, 160, NodeSize));
            var ring = VisualFactory.Sprite(body, "Ring", ProceduralArt.Ring, theme.glowMaterial,
                open ? white.WithAlpha(node.current ? 0.95f : 0.7f) : new Color(0.42f, 0.45f, 0.58f, 0.55f), 161, NodeSize);
            VisualFactory.SetGlow(ring, open ? 2.2f : 1f);
            Add(node, ring);

            if (open)
            {
                var number = MenuText.Create(body, "Number", titleFont, (node.level + 1).ToString(), 3.6f, new Color(0.95f, 0.96f, 1f), 165);
                number.transform.localPosition = new Vector3(0f, 0.02f, 0f);
                node.texts.Add((number, number.color));
            }
            else
            {
                Add(node, VisualFactory.Sprite(body, "Lock", MenuArt.LockIcon, theme.spriteMaterial, new Color(0.46f, 0.49f, 0.62f), 165, 0.46f));
            }

            if (node.completed)
            {
                // Small check-mark badge on the lower right.
                var badgeBack = VisualFactory.Sprite(body, "BadgeBack", ProceduralArt.Disc, theme.spriteMaterial, new Color(0.10f, 0.11f, 0.24f), 166, 0.42f);
                badgeBack.transform.localPosition = new Vector3(0.33f, -0.33f, 0f);
                Add(node, badgeBack);
                var badge = VisualFactory.Sprite(body, "Badge", MenuArt.CheckIcon, theme.glowMaterial, white, 167, 0.36f);
                badge.transform.localPosition = new Vector3(0.33f, -0.33f, 0f);
                VisualFactory.SetGlow(badge, 1.6f);
                Add(node, badge);
            }
        }

        // ---------------- Refresh ----------------

        void RefreshWorlds()
        {
            var w = Worlds[0];
            int done = Mathf.Clamp(Progress.Completed - w.firstLevel, 0, w.levelCount);
            var counter = worldProgress[0];
            counter.text = $"{done}/{w.levelCount}";
            counter.ForceMeshUpdate();
            var check = worldChecks[0];
            check.gameObject.SetActive(done >= w.levelCount);
            check.transform.localPosition = new Vector3(-CardWidth * 0.5f + 1.62f + counter.preferredWidth + 0.24f, -0.33f, 0f);
        }

        void RefreshMap()
        {
            var w = Worlds[world];
            mapTitle.text = Loc.T(w.nameKey);
            int done = Mathf.Clamp(Progress.Completed - w.firstLevel, 0, w.levelCount);
            mapCount.text = $"{done}/{w.levelCount}";
            mapCountIcon.gameObject.SetActive(done >= w.levelCount); // check mark only for a finished world

            foreach (var node in nodes)
            {
                node.exists = node.level < levelCount;
                node.completed = node.exists && Progress.IsCompleted(node.level);
                node.unlocked = node.exists && Progress.IsUnlocked(node.level);
                node.current = node.unlocked && !node.completed;
                StyleNode(node);
            }
        }

        /// <summary>Index of the furthest stop the light reaches (the newest unlocked level).</summary>
        int LitIndex()
        {
            int lit = -1;
            for (int i = 0; i < nodes.Count; i++)
                if (nodes[i].unlocked) lit = i;
            return lit;
        }

        void FocusCurrent()
        {
            int lit = Mathf.Max(0, LitIndex());
            // Put the newest open level about a third of the way down the view.
            float viewH = viewTop - viewBottom;
            scroll = Mathf.Clamp(lit * NodeSpacing * scale - viewH * 0.3f + (SourceAbove + 0.9f) * scale, 0f, maxScroll);
            scrollVelocity = 0f;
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
            // Line widths are in world units: keep the path's on-screen thickness.
            pathDim.widthMultiplier = 0.07f * s;
            pathGlow.widthMultiplier = 0.34f * s;
            pathCore.widthMultiplier = 0.065f * s;
            float top = safe.yMax, bottom = safe.yMin;
            float headerY = top - 0.72f * s;

            // Worlds page.
            worldsBack.transform.position = new Vector3(safe.xMin + 0.72f * s, headerY, 0f);
            worldsBack.transform.localScale = Vector3.one * s;
            worldsTitle.transform.position = new Vector3(cx, headerY, 0f);
            worldsTitle.transform.localScale = Vector3.one * s;
            float y = top - (HeaderHeight + 0.55f + CardHeight * 0.5f) * s;
            for (int i = 0; i < worldCards.Count; i++)
            {
                worldCards[i].transform.localScale = Vector3.one * s;
                worldCards[i].transform.position = new Vector3(cx, y, 0f);
                y -= (CardHeight + CardGap) * s;
            }

            // Map page.
            mapBack.transform.position = new Vector3(safe.xMin + 0.72f * s, headerY, 0f);
            mapBack.transform.localScale = Vector3.one * s;
            mapTitle.transform.position = new Vector3(cx, headerY, 0f);
            mapTitle.transform.localScale = Vector3.one * s;
            mapCount.ForceMeshUpdate();
            float countW = mapCount.preferredWidth * s;
            mapCount.transform.position = new Vector3(safe.xMax - 0.45f * s - countW * 0.5f, headerY, 0f);
            mapCount.transform.localScale = Vector3.one * s;
            mapCountIcon.transform.position = new Vector3(safe.xMax - 0.45f * s - countW - 0.28f * s, headerY, 0f);
            mapCountIcon.transform.localScale = Vector3.one * 0.3f * s;

            viewTop = top - HeaderHeight * s;
            viewBottom = bottom;
            mapScroll.localScale = Vector3.one * s;
            float contentH = ((Worlds[0].levelCount - 1) * NodeSpacing + SourceAbove + 2.6f) * s;
            maxScroll = Mathf.Max(0f, contentH - (viewTop - viewBottom));
            scroll = Mathf.Clamp(scroll, 0f, maxScroll);
            PlaceScroll();
        }

        void PlaceScroll()
        {
            Rect safe = fitter.SafeWorldRect;
            float firstY = viewTop - (SourceAbove + 0.9f) * scale;
            mapScroll.position = new Vector3(safe.center.x, firstY + scroll, 0f);
        }

        // ---------------- Update ----------------

        void Update()
        {
            if (!built || Current == Page.None) return;
            float t = Time.time - openedAt;
            float pageAlpha = Ease.OutCubic(Mathf.Clamp01(t / 0.35f));
            float slide = (1f - pageAlpha) * -0.25f * scale;

            if (Current == Page.Worlds) UpdateWorlds(t, pageAlpha);
            else UpdateMap(pageAlpha, slide);

            if (t > 0.3f && !leaving) HandleInput();
        }

        void UpdateWorlds(float t, float pageAlpha)
        {
            worldsBack.SetVisibility(pageAlpha);
            worldsTitle.alpha = pageAlpha;
            for (int i = 0; i < worldCards.Count; i++)
            {
                // Cards drop in one after another.
                float k = Ease.OutCubic(Mathf.Clamp01((t - 0.05f - i * 0.06f) / 0.4f));
                float dim = Worlds[i].available ? 1f : 0.55f;
                worldCards[i].SetVisibility(k * dim);
                cardShake[i] = Mathf.MoveTowards(cardShake[i], 0f, Time.deltaTime * 2.2f);
                var body = worldCards[i].transform.GetChild(0);
                body.localPosition = new Vector3(Shake(cardShake[i]), (1f - k) * -0.3f, 0f);
            }
        }

        static float Shake(float amount) => amount > 0f ? Mathf.Sin(amount * 40f) * 0.09f * amount : 0f;

        void UpdateMap(float pageAlpha, float slide)
        {
            // Scroll inertia and a soft pull back inside the limits.
            if (!pointerDown)
            {
                scroll += scrollVelocity * Time.deltaTime;
                scrollVelocity = Mathf.MoveTowards(scrollVelocity, 0f, Mathf.Max(6f, Mathf.Abs(scrollVelocity) * 4f) * Time.deltaTime);
                if (scroll < 0f) { scroll = Mathf.Lerp(scroll, 0f, Time.deltaTime * 12f); scrollVelocity = 0f; }
                if (scroll > maxScroll) { scroll = Mathf.Lerp(scroll, maxScroll, Time.deltaTime * 12f); scrollVelocity = 0f; }
            }
            PlaceScroll();
            mapScroll.position += new Vector3(0f, slide, 0f);

            mapBack.SetVisibility(pageAlpha);
            mapTitle.alpha = pageAlpha;
            mapCount.alpha = pageAlpha;
            mapCountIcon.color = Color.white.WithAlpha(0.9f * pageAlpha);

            float fade = 0.7f * scale;
            float pulse = 0.8f + 0.2f * Mathf.Sin(Time.time * 2.2f);
            foreach (var node in nodes)
            {
                float a = pageAlpha * EdgeAlpha(node.root.position.y, fade);
                node.shake = Mathf.MoveTowards(node.shake, 0f, Time.deltaTime * 2.2f);
                node.bounce = Mathf.MoveTowards(node.bounce, 1f, Time.deltaTime * 1.5f);
                node.press = Mathf.MoveTowards(node.press, node == pressedNode && !dragging ? 1f : 0f, Time.deltaTime / 0.08f);
                float sc = (1f + 0.08f * Mathf.Sin((1f - node.bounce) * Mathf.PI)) * (1f - 0.07f * node.press);
                node.root.localScale = Vector3.one * sc;
                node.root.localPosition = NodeLocal(nodes.IndexOf(node)) + new Vector3(Shake(node.shake), 0f, 0f);
                foreach (var (r, c) in node.sprites)
                {
                    float extra = r == node.halo && node.current ? pulse : 1f;
                    r.color = c.WithAlpha(c.a * a * extra);
                }
                foreach (var (tx, c) in node.texts) tx.color = c.WithAlpha(c.a * a);
            }
            float sa = pageAlpha * EdgeAlpha(sourceRoot.position.y, fade);
            foreach (var (r, c) in sourceSprites) r.color = c.WithAlpha(c.a * sa);

            UpdatePath(pageAlpha, fade);
        }

        float EdgeAlpha(float y, float fade)
        {
            float topA = Mathf.Clamp01((viewTop - y) / fade);
            float bottomA = Mathf.Clamp01((y - viewBottom) / fade);
            return Mathf.Min(topA, bottomA);
        }

        void UpdatePath(float pageAlpha, float fade)
        {
            int lit = LitIndex();
            // Lit part: from the source to the newest open stop.
            int litEnd = lit < 0 ? 0 : (lit + 1) * SamplesPerSegment;
            Color white = theme.white;
            SetClipped(pathDim, 0, pathLocal.Count - 1, new Color(0.62f, 0.66f, 0.9f, 0.32f * pageAlpha), fade);
            SetClipped(pathGlow, 0, litEnd, white.WithAlpha(0.42f * pageAlpha), fade);
            SetClipped(pathCore, 0, litEnd, Color.Lerp(white, Color.white, 0.6f).WithAlpha(pageAlpha), fade);
        }

        /// <summary>
        /// Shows samples [from, to] of the path, clipped to the scroll window, fading out softly near its edges.
        /// </summary>
        void SetClipped(LineRenderer lr, int from, int to, Color color, float fade)
        {
            clipBuffer.Clear();
            Vector3 prev = default;
            bool hasPrev = false;
            float lo = viewBottom, hi = viewTop;
            for (int i = from; i <= to && i < pathLocal.Count; i++)
            {
                Vector3 p = mapScroll.TransformPoint(pathLocal[i]);
                p.z = 0f;
                if (hasPrev)
                {
                    // Entering or leaving the window between two samples: add the crossing point.
                    if ((prev.y > hi) != (p.y > hi)) clipBuffer.Add(Vector3.Lerp(prev, p, (hi - prev.y) / (p.y - prev.y)));
                    if ((prev.y < lo) != (p.y < lo)) clipBuffer.Add(Vector3.Lerp(prev, p, (lo - prev.y) / (p.y - prev.y)));
                }
                if (p.y <= hi && p.y >= lo) clipBuffer.Add(p);
                prev = p;
                hasPrev = true;
            }
            if (clipBuffer.Count < 2 || color.a <= 0.001f)
            {
                lr.positionCount = 0;
                return;
            }

            lr.positionCount = clipBuffer.Count;
            lr.SetPositions(clipBuffer.ToArray());

            // Alpha along the line from the window edges (the path only runs downward).
            float total = 0f;
            var cumulative = new float[clipBuffer.Count];
            for (int i = 1; i < clipBuffer.Count; i++)
            {
                total += Vector3.Distance(clipBuffer[i - 1], clipBuffer[i]);
                cumulative[i] = total;
            }
            var keys = new List<GradientAlphaKey>();
            float yStart = clipBuffer[0].y, yEnd = clipBuffer[^1].y;
            keys.Add(new GradientAlphaKey(EdgeAlpha(yStart, fade) * color.a, 0f));
            foreach (float yy in new[] { hi - fade, lo + fade })
            {
                if (yy >= yStart || yy <= yEnd) continue;
                for (int i = 1; i < clipBuffer.Count; i++)
                {
                    if (clipBuffer[i].y > yy) continue;
                    float k = (clipBuffer[i - 1].y - yy) / Mathf.Max(1e-5f, clipBuffer[i - 1].y - clipBuffer[i].y);
                    float len = Mathf.Lerp(cumulative[i - 1], cumulative[i], k);
                    keys.Add(new GradientAlphaKey(color.a, Mathf.Clamp01(len / total)));
                    break;
                }
            }
            keys.Add(new GradientAlphaKey(EdgeAlpha(yEnd, fade) * color.a, 1f));
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) }, keys.ToArray());
            lr.colorGradient = g;
        }

        // ---------------- Input ----------------

        void HandleInput()
        {
            var p = Pointer.current;
            if (p == null) return;
            Vector2 world = cam.ScreenToWorldPoint(p.position.ReadValue());
            bool isMouse = p is Mouse;

            var back = Current == Page.Worlds ? worldsBack : mapBack;
            back.SetHovered(isMouse && back.Contains(world));
            if (Current == Page.Worlds)
                for (int i = 0; i < worldCards.Count; i++)
                    worldCards[i].SetHovered(isMouse && Worlds[i].available && worldCards[i].Contains(world));

            if (Current == Page.Map && Mouse.current != null)
            {
                float wheel = Mouse.current.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f) scrollVelocity = 0f;
                scroll = Mathf.Clamp(scroll - wheel * 0.006f * scale, 0f, maxScroll);
            }

            if (p.press.wasPressedThisFrame)
            {
                pointerDown = true;
                dragging = false;
                pressY = lastPointerY = world.y;
                pressScroll = scroll;
                scrollVelocity = 0f;
                pressedButton = back.Contains(world) ? back : null;
                pressedCard = -1;
                pressedNode = null;
                if (!pressedButton && Current == Page.Worlds)
                    for (int i = 0; i < worldCards.Count; i++)
                        if (worldCards[i].Contains(world)) pressedCard = i;
                if (!pressedButton && Current == Page.Map && world.y < viewTop)
                    pressedNode = NodeAt(world);
                if (pressedButton) pressedButton.SetPressed(true);
                if (pressedCard >= 0 && Worlds[pressedCard].available) worldCards[pressedCard].SetPressed(true);
            }

            if (pointerDown && p.press.isPressed && Current == Page.Map && !pressedButton)
            {
                float dy = world.y - pressY;
                if (!dragging && Mathf.Abs(dy) > 0.18f * scale) dragging = true;
                if (dragging)
                {
                    float target = pressScroll + dy;
                    // Rubber band past the ends.
                    if (target < 0f) target *= 0.35f;
                    if (target > maxScroll) target = maxScroll + (target - maxScroll) * 0.35f;
                    scroll = target;
                    float v = (world.y - lastPointerY) / Mathf.Max(Time.deltaTime, 1e-4f);
                    scrollVelocity = Mathf.Lerp(scrollVelocity, v, 0.5f);
                }
                lastPointerY = world.y;
            }

            if (pointerDown && p.press.wasReleasedThisFrame)
            {
                pointerDown = false;
                if (pressedButton)
                {
                    pressedButton.SetPressed(false);
                    if (pressedButton.Contains(world)) pressedButton.Click();
                }
                else if (pressedCard >= 0)
                {
                    worldCards[pressedCard].SetPressed(false);
                    if (worldCards[pressedCard].Contains(world)) worldCards[pressedCard].Click();
                }
                else if (pressedNode != null && !dragging && NodeAt(world) == pressedNode)
                {
                    OnNodeClicked(pressedNode);
                }
                pressedButton = null;
                pressedCard = -1;
                pressedNode = null;
                dragging = false;
            }
        }

        Node NodeAt(Vector2 world)
        {
            foreach (var node in nodes)
                if (Vector2.Distance(world, node.root.position) <= NodeSize * 0.62f * scale) return node;
            return null;
        }

        // ---------------- Actions ----------------

        void OnBack()
        {
            AudioManager.Instance?.PlayClick();
            if (Current == Page.Map) Open(Page.Worlds, levelCount);
            else
            {
                Close();
                BackToHome?.Invoke();
            }
        }

        void OnWorldClicked(int index)
        {
            AudioManager.Instance?.PlayClick();
            if (!Worlds[index].available)
            {
                cardShake[index] = 1f;
                return;
            }
            Open(Page.Map, levelCount, index);
        }

        void OnNodeClicked(Node node)
        {
            AudioManager.Instance?.PlayClick();
            if (!node.unlocked)
            {
                node.shake = 1f;
                return;
            }
            node.bounce = 0f;
            leaving = true;
            LevelChosen?.Invoke(node.level);
        }

        /// <summary>Test hook (PC auto-test): "back", "world N" (1-based), "level N" (1-based), "scroll units".</summary>
        public void Simulate(string command, string arg)
        {
            switch (command)
            {
                case "back": OnBack(); break;
                case "world": OnWorldClicked(int.Parse(arg) - 1); break;
                case "level":
                    int i = int.Parse(arg) - 1;
                    if (i >= 0 && i < nodes.Count) OnNodeClicked(nodes[i]);
                    break;
                case "scroll":
                    scroll = Mathf.Clamp(float.Parse(arg, System.Globalization.CultureInfo.InvariantCulture) * scale, 0f, maxScroll);
                    scrollVelocity = 0f;
                    break;
            }
        }
    }
}
