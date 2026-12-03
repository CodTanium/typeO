using System;
using System.Collections.Generic;
using System.Linq;

namespace TypeO.Core
{
    public enum RoomKind { Start, Normal, Ambush, Elite, Key, Treasure, Boss }

    public sealed class Room
    {
        public int Id, X, Y, W, H;            // grid cells
        public RoomKind Kind = RoomKind.Normal;
        public int Depth;                      // steps from the start room
        public int CenterX => X + W / 2;
        public int CenterY => Y + H / 2;
        public bool Overlaps(Room o, int gap) => X - gap < o.X + o.W && o.X - gap < X + W && Y - gap < o.Y + o.H && o.Y - gap < Y + H;
    }

    public sealed class Door { public int A, B; public bool Locked; }

    /// <summary>
    /// Procedural dungeon (guide Part 11): rooms on a grid joined by corridors into one connected graph (a spanning tree
    /// plus a few loops). Start = first room; Boss = farthest room, behind a locked door; Key = a dead end reachable
    /// without the boss door; Elite on the main path's middle; Treasure in another dead end. Same seed, same dungeon.
    /// Cells: 0 = solid, 1 = room floor, 2 = corridor floor.
    /// </summary>
    public sealed class DungeonLayout
    {
        public int Width, Height, Seed;
        public byte[,] Cells;
        public readonly List<Room> Rooms = new List<Room>();
        public readonly List<Door> Doors = new List<Door>();
        public Room Start => Rooms.First(r => r.Kind == RoomKind.Start);
        public Room Boss => Rooms.First(r => r.Kind == RoomKind.Boss);
        public Door BossDoor => Doors.First(d => d.Locked);

        public static DungeonLayout Generate(int seed, int roomCount = 9, int width = 64, int height = 64)
        {
            var rng = new Rng((uint)seed);
            for (int attempt = 0; attempt < 20; attempt++)
            {
                var d = TryGenerate(rng, seed, roomCount, width, height);
                if (d != null) return d;
            }
            throw new InvalidOperationException("dungeon generation failed for seed " + seed);
        }

        static DungeonLayout TryGenerate(Rng rng, int seed, int roomCount, int width, int height)
        {
            var d = new DungeonLayout { Width = width, Height = height, Seed = seed, Cells = new byte[width, height] };
            // 1. place rooms (varied sizes: small chambers, big halls)
            int tries = 0;
            while (d.Rooms.Count < roomCount && tries++ < 2000)
            {
                bool big = rng.Chance(0.25f);
                int w = big ? rng.Range(9, 14) : rng.Range(5, 9), h = big ? rng.Range(9, 14) : rng.Range(5, 9);
                var r = new Room { Id = d.Rooms.Count, W = w, H = h, X = rng.Range(1, width - w - 1), Y = rng.Range(1, height - h - 1) };
                if (d.Rooms.Any(o => o.Overlaps(r, 3))) continue;
                d.Rooms.Add(r);
            }
            if (d.Rooms.Count < Math.Max(5, roomCount - 2)) return null;

            // 2. connect: minimum spanning tree on centre distance (Prim) + ~20% extra edges for loops
            var inTree = new HashSet<int> { 0 };
            var edges = new List<(int a, int b)>();
            while (inTree.Count < d.Rooms.Count)
            {
                (int a, int b) best = (-1, -1); int bestD = int.MaxValue;
                foreach (var a in inTree) foreach (var b in d.Rooms) if (!inTree.Contains(b.Id))
                {
                    int dist = Math.Abs(d.Rooms[a].CenterX - b.CenterX) + Math.Abs(d.Rooms[a].CenterY - b.CenterY);
                    if (dist < bestD) { bestD = dist; best = (a, b.Id); }
                }
                edges.Add(best); inTree.Add(best.b);
            }
            int loops = d.Rooms.Count / 5;
            for (int i = 0; i < loops; i++)
            {
                int a = rng.Range(0, d.Rooms.Count), b = rng.Range(0, d.Rooms.Count);
                if (a != b && !edges.Any(e => (e.a == a && e.b == b) || (e.a == b && e.b == a))) edges.Add((a, b));
            }

            // 3. depths by BFS from room 0; boss = deepest leaf-ish room
            var adj = d.Rooms.ToDictionary(r => r.Id, r => new List<int>());
            foreach (var e in edges) { adj[e.a].Add(e.b); adj[e.b].Add(e.a); }
            Bfs(d, adj, 0);
            d.Rooms[0].Kind = RoomKind.Start;
            var boss = d.Rooms.Where(r => r.Id != 0).OrderByDescending(r => r.Depth).ThenByDescending(r => r.W * r.H).First();
            // the boss room must have exactly one way in so the locked door really gates it: drop extra edges to it
            var bossEdges = edges.Where(e => e.a == boss.Id || e.b == boss.Id).ToList();
            if (bossEdges.Count > 1)
            {
                var keep = bossEdges.OrderBy(e => d.Rooms[e.a == boss.Id ? e.b : e.a].Depth).First();
                foreach (var e in bossEdges) if (e != keep) edges.Remove(e);
                foreach (var r in adj.Values) r.Clear();
                foreach (var e in edges) { adj[e.a].Add(e.b); adj[e.b].Add(e.a); }
                if (!Connected(d, adj)) return null;
                Bfs(d, adj, 0);
            }
            boss.Kind = RoomKind.Boss;

            // 4. roles: key in a dead end that is not the boss, treasure in another, elite on the main path, ambushes
            var leaves = d.Rooms.Where(r => r.Kind == RoomKind.Normal && adj[r.Id].Count == 1).OrderByDescending(r => r.Depth).ToList();
            var others = d.Rooms.Where(r => r.Kind == RoomKind.Normal).OrderByDescending(r => r.Depth).ToList();
            var key = leaves.FirstOrDefault() ?? others.FirstOrDefault();
            if (key == null) return null;
            key.Kind = RoomKind.Key;
            var treasure = leaves.Skip(1).FirstOrDefault();
            if (treasure != null) treasure.Kind = RoomKind.Treasure;
            var path = PathTo(d, adj, boss.Id);
            var mid = path.Count > 2 ? d.Rooms[path[path.Count / 2]] : null;
            if (mid != null && mid.Kind == RoomKind.Normal) mid.Kind = RoomKind.Elite;
            foreach (var r in d.Rooms.Where(r => r.Kind == RoomKind.Normal)) if (rng.Chance(0.35f)) r.Kind = RoomKind.Ambush;

            // 5. carve rooms + L-shaped corridors (2 cells wide so the camera and crowds have space)
            foreach (var r in d.Rooms) for (int x = r.X; x < r.X + r.W; x++) for (int y = r.Y; y < r.Y + r.H; y++) d.Cells[x, y] = 1;
            foreach (var e in edges)
            {
                var a = d.Rooms[e.a]; var b = d.Rooms[e.b];
                bool horizFirst = rng.Chance(0.5f);
                int cx = horizFirst ? b.CenterX : a.CenterX, cy = horizFirst ? a.CenterY : b.CenterY;
                Carve(d, a.CenterX, a.CenterY, cx, cy); Carve(d, cx, cy, b.CenterX, b.CenterY);
                d.Doors.Add(new Door { A = e.a, B = e.b, Locked = e.a == boss.Id || e.b == boss.Id });
            }
            // 6. the sealed boss room must not cut the rest apart (a corridor may pass through it)
            var open = d.FloodFrom(d.Rooms[0].CenterX, d.Rooms[0].CenterY, boss);
            if (d.Rooms.Any(r => r != boss && !open[r.CenterX, r.CenterY])) return null;
            if (d.Entrances(boss).Count == 0) return null;
            return d;
        }

        /// <summary>Floor cells just outside a room that touch it: where the game puts sealed doors / barriers.</summary>
        public List<(int x, int y)> Entrances(Room r)
        {
            var list = new List<(int, int)>();
            for (int x = r.X - 1; x <= r.X + r.W; x++) for (int y = r.Y - 1; y <= r.Y + r.H; y++)
            {
                bool inside = x >= r.X && x < r.X + r.W && y >= r.Y && y < r.Y + r.H;
                bool corner = (x == r.X - 1 || x == r.X + r.W) && (y == r.Y - 1 || y == r.Y + r.H);
                if (inside || corner || x < 0 || y < 0 || x >= Width || y >= Height) continue;
                if (Cells[x, y] != 0) list.Add((x, y));
            }
            return list;
        }

        /// <summary>Flood fill over floor cells; cells of 'sealed' (room + its entrance ring) count as walls.</summary>
        public bool[,] FloodFrom(int sx, int sy, Room sealedRoom = null)
        {
            var seen = new bool[Width, Height];
            bool Blocked(int x, int y) => sealedRoom != null && x >= sealedRoom.X - 1 && x <= sealedRoom.X + sealedRoom.W && y >= sealedRoom.Y - 1 && y <= sealedRoom.Y + sealedRoom.H;
            var q = new Queue<(int, int)>(); q.Enqueue((sx, sy)); seen[sx, sy] = true;
            while (q.Count > 0)
            {
                var (x, y) = q.Dequeue();
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= Width || ny >= Height || seen[nx, ny] || Cells[nx, ny] == 0 || Blocked(nx, ny)) continue;
                    seen[nx, ny] = true; q.Enqueue((nx, ny));
                }
            }
            return seen;
        }

        static void Carve(DungeonLayout d, int x0, int y0, int x1, int y1)
        {
            int x = x0, y = y0;
            while (true)
            {
                for (int ox = 0; ox < 2; ox++) for (int oy = 0; oy < 2; oy++)
                {
                    int cx = Math.Min(d.Width - 2, x + ox), cy = Math.Min(d.Height - 2, y + oy);
                    if (d.Cells[cx, cy] == 0) d.Cells[cx, cy] = 2;
                }
                if (x == x1 && y == y1) break;
                if (x != x1) x += Math.Sign(x1 - x); else y += Math.Sign(y1 - y);
            }
        }

        static void Bfs(DungeonLayout d, Dictionary<int, List<int>> adj, int from)
        {
            foreach (var r in d.Rooms) r.Depth = -1;
            var q = new Queue<int>(); q.Enqueue(from); d.Rooms[from].Depth = 0;
            while (q.Count > 0) { int c = q.Dequeue(); foreach (var n in adj[c]) if (d.Rooms[n].Depth < 0) { d.Rooms[n].Depth = d.Rooms[c].Depth + 1; q.Enqueue(n); } }
        }

        static bool Connected(DungeonLayout d, Dictionary<int, List<int>> adj)
        {
            var seen = new HashSet<int> { 0 }; var q = new Queue<int>(); q.Enqueue(0);
            while (q.Count > 0) foreach (var n in adj[q.Dequeue()]) if (seen.Add(n)) q.Enqueue(n);
            return seen.Count == d.Rooms.Count;
        }

        static List<int> PathTo(DungeonLayout d, Dictionary<int, List<int>> adj, int target)
        {
            var prev = new Dictionary<int, int> { [0] = -1 }; var q = new Queue<int>(); q.Enqueue(0);
            while (q.Count > 0) { int c = q.Dequeue(); if (c == target) break; foreach (var n in adj[c]) if (!prev.ContainsKey(n)) { prev[n] = c; q.Enqueue(n); } }
            var path = new List<int>();
            for (int c = target; c != -1 && prev.ContainsKey(c); c = prev[c]) path.Add(c);
            path.Reverse(); return path;
        }

        /// <summary>Reachable rooms from the start when the locked doors are closed (for tests / objectives).</summary>
        public HashSet<int> ReachableWithoutKey()
        {
            var adj = Rooms.ToDictionary(r => r.Id, r => new List<int>());
            foreach (var dr in Doors.Where(x => !x.Locked)) { adj[dr.A].Add(dr.B); adj[dr.B].Add(dr.A); }
            var seen = new HashSet<int> { Start.Id }; var q = new Queue<int>(); q.Enqueue(Start.Id);
            while (q.Count > 0) foreach (var n in adj[q.Dequeue()]) if (seen.Add(n)) q.Enqueue(n);
            return seen;
        }

        /// <summary>Cell-level flood fill: every floor cell connected (no unreachable islands).</summary>
        public bool FloorConnected()
        {
            int total = 0; for (int x = 0; x < Width; x++) for (int y = 0; y < Height; y++) if (Cells[x, y] != 0) total++;
            var s = Start; var seen = new bool[Width, Height]; var q = new Queue<(int, int)>();
            q.Enqueue((s.CenterX, s.CenterY)); seen[s.CenterX, s.CenterY] = true; int count = 0;
            while (q.Count > 0)
            {
                var (x, y) = q.Dequeue(); count++;
                foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= Width || ny >= Height || seen[nx, ny] || Cells[nx, ny] == 0) continue;
                    seen[nx, ny] = true; q.Enqueue((nx, ny));
                }
            }
            return count == total;
        }
    }
}
