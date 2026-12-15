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
        readonly List<Portal> portals = new();
        readonly List<Rocket> rockets = new();
        readonly List<(Rocket rocket, int segment, int point)> rocketHits = new();
        readonly List<(Crystal crystal, Vector2Int dir, int segment, int point)> iceHits = new();
        /// <summary>Each source's beam, one view per straight run between portals (index 0 leaves the source).</summary>
        readonly Dictionary<LightSource, List<BeamView>> beams = new();
        readonly List<List<Vector3>> segmentPoints = new();
        readonly List<BeamEnd> segmentEnds = new();
        readonly Dictionary<Crystal, (BeamColor mask, float delay)> incoming = new();
        readonly List<Vector3> pathBuffer = new();
        readonly HashSet<(Vector2Int, Vector2Int)> visited = new();
        readonly List<(Mirror mirror, int segment, int point)> touched = new();
        (LightSource source, Dir dir, int segment, int point)? blockedBy;
        (Blocker stone, Dir dir, int segment, int point)? stoppedBy;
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
                    PieceType.Portal => Create<Portal>("Portal"),
                    PieceType.Rocket => Create<Rocket>("Rocket"),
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
                    case Portal p: portals.Add(p); break;
                    case Rocket r: rockets.Add(r); break;
                    case Crystal c:
                        crystals.Add(c);
                        c.BloomChanged += OnBloomChanged;
                        break;
                }
            }

            // Pair the portals: the first two with the same pair index lead to each other.
            foreach (var p in portals)
            {
                if (p.Partner) continue;
                foreach (var q in portals)
                    if (q != p && !q.Partner && q.Pair == p.Pair) { p.Partner = q; q.Partner = p; break; }
                if (!p.Partner) Debug.LogWarning($"[Beambloom] {level.name}: portal at {p.Cell} has no partner.");
            }

            foreach (var s in sources) beams[s] = new List<BeamView> { CreateBeamView(s, 0, null) };

            RecomputeBeams();
        }

        BeamView CreateBeamView(LightSource s, int segment, BeamView feeder)
        {
            var view = new GameObject(segment == 0 ? "Beam_" + s.Color : $"Beam_{s.Color}_{segment}").AddComponent<BeamView>();
            view.transform.SetParent(content, false);
            view.Init(theme, theme.GetBeamColor(s.Color));
            view.Kind = s.Color;
            view.Feeder = feeder;
            return view;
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
            portals.Clear();
            rockets.Clear();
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
            foreach (var c in crystals) if (c.Iced) c.Ice.ClearContacts();

            foreach (var source in sources)
            {
                int count = Trace(source, out Crystal hit);
                var views = beams[source];
                while (views.Count < count) views.Add(CreateBeamView(source, views.Count, views[views.Count - 1]));
                float arrival = 0f;
                // Parts in order, so each one knows how far its feeder still has to grow; unused parts are emptied.
                for (int i = 0; i < views.Count; i++)
                {
                    if (i < count) arrival = views[i].SetPath(segmentPoints[i], segmentEnds[i]);
                    else { pathBuffer.Clear(); views[i].SetPath(pathBuffer, BeamEnd.Edge); }
                }
                // Light up the glass of every mirror this beam reflects off or stops at, as the beam front arrives.
                Color beamColor = BeamPalette.Of(theme.GetBeamColor(source.Color)); // contact glows match in every color
                foreach (var t in touched) t.mirror.AddContact(beamColor, views[t.segment].ArrivalTime(t.point));
                if (blockedBy is { } b) b.source.AddContact(beamColor, views[b.segment].ArrivalTime(b.point), b.dir);
                if (stoppedBy is { } st) st.stone.AddContact(beamColor, views[st.segment].ArrivalTime(st.point), st.dir);
                foreach (var ih in iceHits) ih.crystal.Ice.AddContact(beamColor, views[ih.segment].ArrivalTime(ih.point), ih.dir);
                foreach (var rh in rocketHits) rh.rocket.Ignite(views[rh.segment].ArrivalTime(rh.point));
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

        /// <summary>
        /// Follows a source's beam. Each straight run between portals becomes one part in
        /// <see cref="segmentPoints"/> / <see cref="segmentEnds"/>; returns how many parts there are.
        /// </summary>
        int Trace(LightSource source, out Crystal hit)
        {
            int seg = 0;
            List<Vector3> points = SegmentList(0);
            segmentEnds.Clear();
            int Finish(BeamEnd e) { segmentEnds.Add(e); return seg + 1; }
            visited.Clear();
            touched.Clear();
            rocketHits.Clear();
            iceHits.Clear();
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
                    return Finish(BeamEnd.Edge);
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
                            return Finish(BeamEnd.Loop);
                        }

                        Vector2Int? outDir = mirror.Reflect(dir);
                        if (outDir == null)
                        {
                            // Stops on the glass face; the mirror's contact light takes over from there.
                            points.Add(CellToWorld(pos) - (Vector3)(Vector2)dir * (0.07f));
                            touched.Add((mirror, seg, points.Count - 1));
                            return Finish(BeamEnd.Mirror);
                        }

                        if (outDir.Value != dir)
                        {
                            points.Add(CellToWorld(pos));
                            touched.Add((mirror, seg, points.Count - 1));
                            dir = outDir.Value;
                        }
                        continue;
                    }
                    case Crystal frozen when frozen.Iced:
                        // Stops at the ice face; the face lights up instead.
                        points.Add(CellToWorld(pos) - (Vector3)(Vector2)dir * (IceVisual.Half - 0.04f));
                        iceHits.Add((frozen, dir, seg, points.Count - 1));
                        return Finish(BeamEnd.Blocked);
                    case Rocket rocket:
                        points.Add(CellToWorld(pos) - (Vector3)(Vector2)dir * rocket.HitInset(dir));
                        rocketHits.Add((rocket, seg, points.Count - 1));
                        return Finish(BeamEnd.Blocked);
                    case Crystal crystal:
                        points.Add(CellToWorld(pos) - (Vector3)(Vector2)dir * (Crystal.RingRadius));
                        hit = crystal;
                        return Finish(BeamEnd.Crystal);
                    case LightSource other:
                        // Runs into the source's dark well (hidden there); its ring lights up on that side.
                        points.Add(CellToWorld(pos));
                        blockedBy = (other, DirUtil.FromVector(dir), seg, points.Count - 1);
                        return Finish(BeamEnd.Source);
                    case Portal portal:
                    {
                        // Runs into the opening; this part ends at its center (under its dark tunnel).
                        points.Add(CellToWorld(pos));
                        if (!portal.Partner || !visited.Add((pos, dir))) return Finish(BeamEnd.Portal);
                        segmentEnds.Add(BeamEnd.Portal);
                        // ... and goes on from the partner's center in the same direction, as a new part.
                        pos = portal.Partner.Cell;
                        points = SegmentList(++seg);
                        points.Add(CellToWorld(pos) + (Vector3)(Vector2)dir * SourceBeamOffset);
                        continue;
                    }
                    case Blocker stone:
                        // Ends under the stone, a little inside its face (hidden there); the face lights up instead.
                        points.Add(CellToWorld(pos) - (Vector3)(Vector2)dir * (BlockedEndInset));
                        stoppedBy = (stone, DirUtil.FromVector(dir), seg, points.Count - 1);
                        return Finish(BeamEnd.Blocked);
                    default:
                        points.Add(CellToWorld(pos) - (Vector3)(Vector2)dir * (0.38f));
                        return Finish(BeamEnd.Blocked);
                }
            }

            return Finish(BeamEnd.Loop);
        }

        /// <summary>First frozen flower on the line from <paramref name="cell"/> in direction <paramref name="d"/> (null if none).</summary>
        public Crystal FindIce(Vector2Int cell, Dir d)
        {
            Vector2Int step = d.ToVector();
            for (Vector2Int p = cell + step; InBounds(p); p += step)
                if (grid[p.x, p.y] is Crystal c && c.Iced) return c;
            return null;
        }

        /// <summary>A rocket left its cell: light passes there from now on.</summary>
        public void RocketLaunched(Rocket rocket)
        {
            if (grid[rocket.Cell.x, rocket.Cell.y] == rocket) grid[rocket.Cell.x, rocket.Cell.y] = null;
            RecomputeBeams();
        }

        List<Vector3> SegmentList(int index)
        {
            while (segmentPoints.Count <= index) segmentPoints.Add(new List<Vector3>());
            segmentPoints[index].Clear();
            return segmentPoints[index];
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
