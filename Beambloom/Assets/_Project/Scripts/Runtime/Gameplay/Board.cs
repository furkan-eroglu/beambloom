using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Beambloom
{
    /// <summary>
    /// Builds the level, traces the beams across the grid, and rotates mirrors on tap.
    /// <see cref="Solved"/> fires once every crystal has bloomed.
    /// </summary>
    public class Board : MonoBehaviour
    {
        public event Action Solved;

        /// <summary>The beam core starts this far in front of the emitter center (world units).</summary>
        public const float SourceBeamOffset = 0.25f;

        [Tooltip("Tap radius for grabbing a mirror (in cells). Kept generous for mobile.")]
        [SerializeField] float tapRadius = 0.7f;
        /// <summary>
        /// World distance between neighbouring cell centers. Pieces, beams and glows are drawn in fixed world
        /// units (about one unit across), so a spacing a little under 1 packs the cells closer and lets each
        /// piece fill more of its cell on screen; nothing is resampled.
        /// </summary>
        public const float CellSize = 0.9f;

        Theme theme;
        LevelData level;
        Piece[,] grid;
        Transform content;
        Camera cam;
        bool solved;

        readonly List<LightSource> sources = new();
        readonly List<Mirror> mirrors = new();
        readonly List<Crystal> crystals = new();
        readonly Dictionary<LightSource, BeamView> beams = new();
        readonly Dictionary<Crystal, (BeamColor mask, float delay)> incoming = new();
        readonly List<Vector3> pathBuffer = new();
        readonly HashSet<(Vector2Int, Vector2Int)> visited = new();
        readonly List<(Mirror mirror, int point)> touched = new();
        (LightSource source, Dir dir, int point)? blockedBy;
        (Blocker stone, Dir dir, int point)? stoppedBy;
        readonly List<Blocker> blockers = new();

        public bool InputLocked { get; set; }

        /// <summary>Screen taps on these world points are left to the HUD (e.g. its back button).</summary>
        public Func<Vector2, bool> IgnoreTap;
        public Vector2 Size => level ? new Vector2(level.width, level.height) * CellSize : Vector2.zero;

        public void Build(LevelData data, Theme t)
        {
            Clear();
            level = data;
            theme = t;
            solved = false;
            InputLocked = false;
            cam = Camera.main;

            content = new GameObject("Content").transform;
            content.SetParent(transform, false);
            grid = new Piece[level.width, level.height];

            foreach (var spec in level.pieces)
            {
                if (!InBounds(spec.cell) || grid[spec.cell.x, spec.cell.y] != null)
                {
                    Debug.LogWarning($"[Beambloom] {level.name}: cell {spec.cell} is outside the grid or taken, piece skipped.");
                    continue;
                }

                Piece piece = spec.type switch
                {
                    PieceType.Source => Create<LightSource>("Source"),
                    PieceType.Mirror => Create<Mirror>("Mirror"),
                    PieceType.Blocker => Create<Blocker>("Blocker"),
                    _ => Create<Crystal>("Crystal")
                };
                piece.transform.position = CellToWorld(spec.cell);
                piece.Setup(this, theme, spec);
                grid[spec.cell.x, spec.cell.y] = piece;

                switch (piece)
                {
                    case LightSource s: sources.Add(s); break;
                    case Blocker b: blockers.Add(b); break;
                    case Mirror m: mirrors.Add(m); break;
                    case Crystal c:
                        crystals.Add(c);
                        c.BloomChanged += OnBloomChanged;
                        break;
                }
            }

            foreach (var s in sources)
            {
                var view = new GameObject("Beam_" + s.Color).AddComponent<BeamView>();
                view.transform.SetParent(content, false);
                view.Init(theme, theme.GetBeamColor(s.Color));
                view.Kind = s.Color;
                beams[s] = view;
            }

            RecomputeBeams();
        }

        T Create<T>(string pieceName) where T : Piece
        {
            var go = new GameObject(pieceName);
            go.transform.SetParent(content, false);
            return go.AddComponent<T>();
        }

        void Clear()
        {
            if (content) Destroy(content.gameObject);
            sources.Clear();
            mirrors.Clear();
            blockers.Clear();
            crystals.Clear();
            beams.Clear();
        }

        public Vector3 CellToWorld(Vector2Int c)
        {
            return transform.position + new Vector3(
                (c.x - (level.width - 1) * 0.5f) * CellSize,
                (c.y - (level.height - 1) * 0.5f) * CellSize, 0f);
        }

        bool InBounds(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < level.width && c.y < level.height;

        void Update()
        {
            if (InputLocked || solved || level == null) return;
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame) return;

            Vector2 screen = pointer.position.ReadValue();
            Vector3 world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
            if (IgnoreTap != null && IgnoreTap(world)) return;

            Mirror best = null;
            float bestDistance = tapRadius * CellSize;
            foreach (var m in mirrors)
            {
                if (!m.Rotatable) continue;
                float d = Vector2.Distance(world, m.transform.position);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = m;
                }
            }

            if (best == null) return;
            Rotate(best);
        }

        void Rotate(Mirror m)
        {
            m.RotateStep();
            AudioManager.Instance?.PlayTap();
            RecomputeBeams();
        }

        /// <summary>Rotates the mirror on a cell, as if tapped (used by the PC auto-test).</summary>
        public bool TapCell(Vector2Int cell)
        {
            if (InputLocked || solved) return false;
            foreach (var m in mirrors)
            {
                if (m.Cell != cell || !m.Rotatable) continue;
                Rotate(m);
                return true;
            }
            return false;
        }

        /// <summary>Re-traces every beam and reports the colors reaching each crystal.</summary>
        public void RecomputeBeams()
        {
            incoming.Clear();
            foreach (var c in crystals) incoming[c] = (BeamColor.None, 0f);

            foreach (var m in mirrors) m.ClearContacts();
            foreach (var s in sources) s.ClearContacts();
            foreach (var b in blockers) b.ClearContacts();

            foreach (var source in sources)
            {
                BeamEnd end = Trace(source, pathBuffer, out Crystal hit);
                var view = beams[source];
                float arrival = view.SetPath(pathBuffer, end);
                // Light up the glass of every mirror this beam reflects off or stops at, as the beam front arrives.
                Color beamColor = BeamPalette.Of(theme.GetBeamColor(source.Color)); // contact glows match in every color
                foreach (var t in touched) t.mirror.AddContact(beamColor, view.ArrivalTime(t.point));
                if (blockedBy is { } b) b.source.AddContact(beamColor, view.ArrivalTime(b.point), b.dir);
                if (stoppedBy is { } st) st.stone.AddContact(beamColor, view.ArrivalTime(st.point), st.dir);
                if (hit != null)
                {
                    var current = incoming[hit];
                    incoming[hit] = (current.mask | source.Color, Mathf.Max(current.delay, arrival));
                }
            }

            foreach (var pair in incoming)
                pair.Key.SetIncoming(pair.Value.mask, pair.Value.delay);
        }

        /// <summary>How far (world units) a beam runs past the board edge: always beyond any screen edge.</summary>
        const float OffscreenRun = 30f;

        /// <summary>Where a beam stopped by a stone ends: inside the stone's face (half size 0.35), under its opaque body.</summary>
        const float BlockedEndInset = 0.3f;

        BeamEnd Trace(LightSource source, List<Vector3> points, out Crystal hit)
        {
            points.Clear();
            visited.Clear();
            touched.Clear();
            blockedBy = null;
            stoppedBy = null;
            hit = null;

            Vector2Int pos = source.Cell;
            Vector2Int dir = source.Direction.ToVector();
            // Start slightly in front of the emitter center so the beam's rounded end-cap
            // stays hidden under the emitter instead of glowing out behind it.
            points.Add(CellToWorld(pos) + (Vector3)(Vector2)dir * (SourceBeamOffset));

            int guard = level.width * level.height * 4 + 8;
            for (int i = 0; i < guard; i++)
            {
                Vector2Int next = pos + dir;
                if (!InBounds(next))
                {
                    // A beam that leaves the board keeps going until it is well past the screen edge,
                    // so it never seems to stop in mid-air.
                    points.Add(CellToWorld(pos) + (Vector3)(Vector2)dir * (0.5f * CellSize + OffscreenRun));
                    return BeamEnd.Edge;
                }

                pos = next;
                Piece piece = grid[pos.x, pos.y];
                if (piece == null) continue;

                switch (piece)
                {
                    case Mirror mirror:
                    {
                        if (!visited.Add((pos, dir)))
                        {
                            points.Add(CellToWorld(pos));
                            return BeamEnd.Loop;
                        }

                        Vector2Int? outDir = mirror.Reflect(dir);
                        if (outDir == null)
                        {
                            // Stops on the glass face; the mirror's contact light takes over from there.
                            points.Add(CellToWorld(pos) - (Vector3)(Vector2)dir * (0.07f));
                            touched.Add((mirror, points.Count - 1));
                            return BeamEnd.Mirror;
                        }

                        if (outDir.Value != dir)
                        {
                            points.Add(CellToWorld(pos));
                            touched.Add((mirror, points.Count - 1));
                            dir = outDir.Value;
                        }
                        continue;
                    }
                    case Crystal crystal:
                        points.Add(CellToWorld(pos) - (Vector3)(Vector2)dir * (Crystal.RingRadius));
                        hit = crystal;
                        return BeamEnd.Crystal;
                    case LightSource other:
                        // Runs into the source's dark well (hidden there); its ring lights up on that side.
                        points.Add(CellToWorld(pos));
                        blockedBy = (other, DirUtil.FromVector(dir), points.Count - 1);
                        return BeamEnd.Source;
                    case Blocker stone:
                        // Ends under the stone, a little inside its face (hidden there); the face lights up instead.
                        points.Add(CellToWorld(pos) - (Vector3)(Vector2)dir * (BlockedEndInset));
                        stoppedBy = (stone, DirUtil.FromVector(dir), points.Count - 1);
                        return BeamEnd.Blocked;
                    default:
                        points.Add(CellToWorld(pos) - (Vector3)(Vector2)dir * (0.38f));
                        return BeamEnd.Blocked;
                }
            }

            return BeamEnd.Loop;
        }

        void OnBloomChanged(Crystal _)
        {
            if (solved || crystals.Count == 0) return;
            foreach (var c in crystals)
                if (!c.IsBloomed) return;

            solved = true;
            InputLocked = true;
            Solved?.Invoke();
        }
    }
}
