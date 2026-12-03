using System;
using System.Collections.Generic;
using System.Linq;

namespace TypeO.Core
{
    public enum Region { Village, Gloamwood, AshenReach, SunkenMire, Frostreach }
    public enum PlaceKind { Village, Camp, Dungeon, Ruin, Shrine, Graveyard, Farmstead, StoneCircle, Wreck, Outpost, Pool }

    /// <summary>A roaming monster pack in the wild (woken by the hero like a camp, no quest, no toast).</summary>
    public struct Pack { public float X, Z; public string EnemyId; public int Count, Tier; public bool Elite; public Region Region; }

    public sealed class Place
    {
        public int Id; public PlaceKind Kind; public string Name = "";
        public float X, Z;                 // metres
        public float Radius = 14f;         // cleared area
        public int Tier;                   // 1..4 difficulty (camps): grows with distance from the village
        public Region Region;
        public string EnemyId = "husk";    // main camp enemy
    }

    public struct Scatter { public float X, Z; public int Kind; public float Scale, Yaw; }   // Kind: 0 tree, 1 rock, 2 bush, 3 dead tree

    /// <summary>
    /// Open world layout (guide Part 3) as plain data: heights, regions, places, roads, scatter. The Unity WorldBuilder
    /// turns it into a Terrain the owner can keep editing with terrain brushes. Same seed, same world. Tested in CoreTests.
    /// </summary>
    public sealed class WorldLayout
    {
        public int Seed, Res;              // heightmap resolution (Res x Res), Unity needs 2^n + 1
        public float Size, MaxHeight;      // metres
        public float[,] Height;            // 0..1, [z, x] like Unity's TerrainData.SetHeights
        public byte[,] Road;               // 1 = road cell, same grid as Height
        public readonly List<Place> Places = new List<Place>();
        public readonly List<(int a, int b)> Roads = new List<(int, int)>();
        public readonly List<Scatter> Props = new List<Scatter>();
        public readonly List<Pack> Packs = new List<Pack>();
        public IEnumerable<Place> Landmarks => Places.Where(p => p.Kind >= PlaceKind.Shrine);
        public Place Village => Places.First(p => p.Kind == PlaceKind.Village);
        public float CellSize => Size / (Res - 1);

        static readonly string[] CampNames = { "Gallows Hollow", "Rotfen Camp", "Ashen Pyre", "Bonecairn", "Wolfsteeth Ridge", "The Weeping Mill", "Cinder Ford", "Blackroot Den",
            "Hangman's Rest", "Mirewatch", "Frostfang Hold", "Crowstone", "Ember Gulch", "Saltgrave", "Thornwick Ruin", "Grimhollow" };

        public static WorldLayout Generate(int seed, int res = 257, float size = 512f, float maxHeight = 40f, int camps = 14, int landmarks = 46, int packs = 70)
        {
            var w = new WorldLayout { Seed = seed, Res = res, Size = size, MaxHeight = maxHeight, Height = new float[res, res], Road = new byte[res, res] };
            var rng = new Rng((uint)seed * 2654435761u + 7u);
            float ox = rng.Range(0f, 1000f), oz = rng.Range(0f, 1000f);
            float c = size * 0.5f;

            // 1. height: fractal value noise, low in the south-west (mire), high in the north-east (frost hills)
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    float wx = x * w.CellSize, wz = z * w.CellSize;
                    float n = Fbm((wx + ox) / 90f, (wz + oz) / 90f, 5);
                    float tilt = ((wx - c) + (wz - c)) / size;            // -1 (SW) .. +1 (NE)
                    float h = 0.35f + 0.35f * (n - 0.5f) * 2f * 0.6f + 0.25f * tilt;
                    float edge = Math.Max(Math.Abs(wx - c), Math.Abs(wz - c)) / c;   // mountains at the map edge keep the player in
                    if (edge > 0.88f) h += (edge - 0.88f) * 6f;
                    w.Height[z, x] = MathX.Clamp01(h);
                }

            // 2. places: village near the centre, camps spread out (min distance), dungeon far away, ruins between
            w.Places.Add(new Place { Id = 0, Kind = PlaceKind.Village, Name = "Thornwick", X = c - 20f, Z = c - 30f, Radius = 36f, Region = Region.Village });
            float minD = size * 0.12f;
            int tries = 0;
            while (w.Places.Count(p => p.Kind == PlaceKind.Camp) < camps && tries++ < 5000)
            {
                float x = rng.Range(size * 0.1f, size * 0.9f), z = rng.Range(size * 0.1f, size * 0.9f);
                if (w.Places.Any(p => Dist(p.X, p.Z, x, z) < minD + p.Radius * 0.5f)) continue;
                var v = w.Places[0];
                float dv = Dist(v.X, v.Z, x, z);
                int tier = 1 + Math.Min(3, (int)(dv / (size * 0.16f)));
                var region = w.RegionAt(x, z);
                w.Places.Add(new Place { Id = w.Places.Count, Kind = PlaceKind.Camp, X = x, Z = z, Radius = 13f, Tier = tier, Region = region,
                    Name = CampNames[w.Places.Count % CampNames.Length], EnemyId = CampEnemy(region, tier, rng, x, z) });
            }
            // dungeon: the camp-free spot farthest from the village
            Place far = null; float best = 0f;
            for (int i = 0; i < 400; i++)
            {
                float x = rng.Range(size * 0.12f, size * 0.88f), z = rng.Range(size * 0.12f, size * 0.88f);
                if (w.Places.Any(p => Dist(p.X, p.Z, x, z) < minD)) continue;
                float d = Dist(w.Village.X, w.Village.Z, x, z);
                if (d > best) { best = d; far = new Place { Kind = PlaceKind.Dungeon, Name = "The Sunken Abbey", X = x, Z = z, Radius = 12f, Tier = 4, Region = w.RegionAt(x, z) }; }
            }
            if (far != null) { far.Id = w.Places.Count; w.Places.Add(far); }
            for (int i = 0; i < 4; i++)
                for (int t = 0; t < 200; t++)
                {
                    float x = rng.Range(size * 0.12f, size * 0.88f), z = rng.Range(size * 0.12f, size * 0.88f);
                    if (w.Places.Any(p => Dist(p.X, p.Z, x, z) < minD * 0.8f)) continue;
                    w.Places.Add(new Place { Id = w.Places.Count, Kind = PlaceKind.Ruin, Name = "Old Ruin", X = x, Z = z, Radius = 10f, Region = w.RegionAt(x, z) });
                    break;
                }

            // 2b. landmarks (map detail pass): small points of interest everywhere, each region its own kinds
            int want = landmarks, guard = 0;
            while (w.Landmarks.Count() < want && guard++ < 8000)
            {
                float x = rng.Range(size * 0.08f, size * 0.92f), z = rng.Range(size * 0.08f, size * 0.92f);
                if (w.Places.Any(p => Dist(p.X, p.Z, x, z) < p.Radius + 22f)) continue;
                var reg = w.RegionAt(x, z);
                var kinds = LandmarkKinds[(int)reg];
                var kind = kinds[rng.Range(0, kinds.Length)];
                w.Places.Add(new Place { Id = w.Places.Count, Kind = kind, X = x, Z = z, Region = reg, Radius = kind == PlaceKind.Farmstead ? 13f : kind == PlaceKind.Graveyard || kind == PlaceKind.Outpost ? 11f : 7f,
                    Name = LandmarkName(kind, reg, rng), Tier = 1 + Math.Min(3, (int)(Dist(w.Village.X, w.Village.Z, x, z) / (size * 0.16f))),
                    EnemyId = kind == PlaceKind.Graveyard ? "thrall" : CampEnemy(reg, 1, rng, x, z) });
            }

            // 3. flatten every place (plateau with a soft rim) so camps and the village stand on level ground
            foreach (var p in w.Places) w.Flatten(p.X, p.Z, p.Radius, p.Radius + (p.Kind >= PlaceKind.Shrine ? 6f : 14f));

            // 4. roads: from the village to every place by cheapest path (slope costs), and a ring between near camps
            foreach (var p in w.Places.Where(p => p.Kind != PlaceKind.Village)) { w.CarveRoad(w.Village, p); w.Roads.Add((w.Village.Id, p.Id)); }

            // 4b. roaming packs: monsters all over the wild (never near the village), harder and bigger far out
            guard = 0;
            while (w.Packs.Count < packs && guard++ < 8000)
            {
                float x = rng.Range(size * 0.08f, size * 0.92f), z = rng.Range(size * 0.08f, size * 0.92f);
                if (Dist(w.Village.X, w.Village.Z, x, z) < 70f) continue;
                if (w.Places.Any(p => Dist(p.X, p.Z, x, z) < p.Radius + 10f) || w.Packs.Any(q => Dist(q.X, q.Z, x, z) < 26f)) continue;
                var reg = w.RegionAt(x, z);
                int tier = 1 + Math.Min(3, (int)(Dist(w.Village.X, w.Village.Z, x, z) / (size * 0.16f)));
                w.Packs.Add(new Pack { X = x, Z = z, Region = reg, Tier = tier, EnemyId = CampEnemy(reg, Math.Min(tier, 3), rng, x, z), Count = 2 + rng.Range(0, 2) + tier / 2, Elite = tier >= 3 && rng.Chance(0.25f) });
            }

            // 5. scatter: trees/rocks by region, never on roads or in clearings
            int target = (int)(size * size / 25f);   // density: map detail pass (owner: "object rich")
            for (int i = 0; i < target; i++)
            {
                float x = rng.Range(4f, size - 4f), z = rng.Range(4f, size - 4f);
                if (w.IsRoad(x, z, 3f) || w.Places.Any(p => Dist(p.X, p.Z, x, z) < p.Radius + 3f)) continue;
                var r = w.RegionAt(x, z);
                float dens = r == Region.Gloamwood ? 1f : r == Region.SunkenMire ? 0.6f : r == Region.Frostreach ? 0.5f : 0.35f;
                if (!rng.Chance(dens)) continue;
                int kind = r == Region.AshenReach ? (rng.Chance(0.5f) ? 1 : 3) : r == Region.SunkenMire ? (rng.Chance(0.5f) ? 3 : 2) : rng.Chance(0.12f) ? 1 : rng.Chance(0.2f) ? 2 : 0;
                w.Props.Add(new Scatter { X = x, Z = z, Kind = kind, Scale = rng.Range(0.8f, 1.35f), Yaw = rng.Range(0f, 360f) });
            }
            return w;
        }

        // which landmarks belong where (index = Region)
        static readonly PlaceKind[][] LandmarkKinds =
        {
            new[] { PlaceKind.Farmstead, PlaceKind.Shrine, PlaceKind.Farmstead, PlaceKind.Wreck },                       // Village outskirts
            new[] { PlaceKind.StoneCircle, PlaceKind.Shrine, PlaceKind.Graveyard, PlaceKind.Wreck, PlaceKind.Farmstead },  // Gloamwood
            new[] { PlaceKind.Pool, PlaceKind.StoneCircle, PlaceKind.Outpost, PlaceKind.Wreck },                         // Ashen Reach (ember pits)
            new[] { PlaceKind.Pool, PlaceKind.Graveyard, PlaceKind.Wreck, PlaceKind.Shrine },                            // Sunken Mire (black pools)
            new[] { PlaceKind.Pool, PlaceKind.Outpost, PlaceKind.Graveyard, PlaceKind.StoneCircle },                     // Frostreach (frozen ponds)
        };
        static string LandmarkName(PlaceKind k, Region r, Rng rng)
        {
            string[] pick = k switch
            {
                PlaceKind.Shrine => new[] { "Wayside Shrine", "Shrine of the Pale Saint", "Forgotten Altar" },
                PlaceKind.Graveyard => new[] { "Old Graves", "The Quiet Yard", "Barrow Field" },
                PlaceKind.Farmstead => new[] { "Burned Farm", "Abandoned Homestead", "Miller's Ruin" },
                PlaceKind.StoneCircle => new[] { "Standing Stones", "The Ninefold Ring", "Witchstones" },
                PlaceKind.Wreck => new[] { "Ambushed Caravan", "Broken Wagon", "Looted Camp" },
                PlaceKind.Outpost => new[] { "Fallen Watchpost", "Lone Tower", "Border Outpost" },
                _ => r == Region.AshenReach ? new[] { "Ember Pit", "Smouldering Hollow" } : r == Region.Frostreach ? new[] { "Frozen Pond", "Icemere" } : new[] { "Black Pool", "Drowned Hollow" },
            };
            return pick[rng.Range(0, pick.Length)];
        }

        // each region has its own monster mix (owner 2026-12-03: "monster rich"); heavier kinds come further out (tier)
        static readonly Dictionary<Region, string[]> Mix = new Dictionary<Region, string[]>
        {
            [Region.SunkenMire] = new[] { "mire_lurker", "thrall", "ghoul", "grave_knight", "husk", "mire_lurker" },   // L1: realistic/dark bodies only (cartoon packs stay out of the world)
            [Region.AshenReach] = new[] { "ash_cinder", "imp", "husk", "ember_wraith", "flayed_one", "ash_cinder" },
            [Region.Frostreach] = new[] { "frost_revenant", "flayed_one", "bone_hexer", "frost_revenant", "thrall" },
        };
        /// <summary>Every kind a region can field (its mix + its heavy).</summary>
        public static string[] RegionKinds(Region r) => (Mix.TryGetValue(r, out var m) ? m : Gloam).Concat(new[] { Heavy(r) }).Distinct().ToArray();
        /// <summary>The big one of each region (far camps, some deep packs).</summary>
        static string Heavy(Region r) => r == Region.Gloamwood ? "brute" : r == Region.AshenReach ? "minotaur" : r == Region.Frostreach ? "cyclops" : "brute";
        static readonly string[] Gloam = { "husk", "thrall", "ghoul", "tome_horror", "husk", "archer", "flayed_one" };

        // draws exactly as many numbers from 'rng' as the first version did (one, except Frostreach and tier 4), so the
        // world layout stays the same; the kind itself is picked from a hash of the place's position
        static string CampEnemy(Region r, int tier, Rng rng, float x, float z)
        {
            if (tier < 4 && r != Region.Frostreach) rng.Chance(0.5f);
            uint h = (uint)(((int)(x * 7.31f) * 73856093) ^ ((int)(z * 5.17f) * 19349663)); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            if (tier >= 3 && (tier >= 4 || h % 5 == 0)) return Heavy(r);
            var pool = Mix.TryGetValue(r, out var m) ? m : Gloam;
            return pool[(int)((h >> 4) % (uint)pool.Length)];
        }

        public Region RegionAt(float x, float z)
        {
            float c = Size * 0.5f, dx = x - c, dz = z - c;
            if (Math.Sqrt(dx * dx + dz * dz) < Size * 0.1f) return Region.Village;
            double a = Math.Atan2(dz, dx) * 180.0 / Math.PI;   // 0 = east, 90 = north
            if (a >= 30 && a < 120) return Region.Gloamwood;
            if (a >= 120 || a < -150) return Region.SunkenMire;
            if (a >= -150 && a < -30) return Region.AshenReach;
            return Region.Frostreach;
        }

        public float HeightAt(float x, float z)
        {
            int ix = Clamp((int)Math.Round(x / CellSize), 0, Res - 1), iz = Clamp((int)Math.Round(z / CellSize), 0, Res - 1);
            return Height[iz, ix] * MaxHeight;
        }

        public bool IsRoad(float x, float z, float margin = 0f)
        {
            int r = (int)Math.Ceiling(margin / CellSize);
            int ix = (int)Math.Round(x / CellSize), iz = (int)Math.Round(z / CellSize);
            for (int dz = -r; dz <= r; dz++) for (int dx = -r; dx <= r; dx++)
            {
                int xx = ix + dx, zz = iz + dz;
                if (xx >= 0 && zz >= 0 && xx < Res && zz < Res && Road[zz, xx] != 0) return true;
            }
            return false;
        }

        void Flatten(float x, float z, float inner, float outer)
        {
            float target = HeightAt(x, z) / MaxHeight;
            int r = (int)Math.Ceiling(outer / CellSize), cx = (int)(x / CellSize), cz = (int)(z / CellSize);
            for (int dz = -r; dz <= r; dz++) for (int dx = -r; dx <= r; dx++)
            {
                int xx = cx + dx, zz = cz + dz;
                if (xx < 0 || zz < 0 || xx >= Res || zz >= Res) continue;
                float d = (float)Math.Sqrt(dx * dx + dz * dz) * CellSize;
                if (d > outer) continue;
                float k = d <= inner ? 1f : 1f - (d - inner) / (outer - inner);
                k = k * k * (3f - 2f * k);   // smoothstep rim
                Height[zz, xx] = Height[zz, xx] * (1f - k) + target * k;
            }
        }

        /// <summary>A* over the height grid (cost = distance + slope), then mark and gently flatten a 3-cell wide road.</summary>
        void CarveRoad(Place a, Place b)
        {
            int sx = (int)(a.X / CellSize), sz = (int)(a.Z / CellSize), tx = (int)(b.X / CellSize), tz = (int)(b.Z / CellSize);
            var cost = new Dictionary<int, float>(); var prev = new Dictionary<int, int>();
            var open = new SortedSet<(float f, int id)>();
            int Id(int x, int z) => z * Res + x;
            cost[Id(sx, sz)] = 0f; open.Add((0f, Id(sx, sz)));
            int goal = Id(tx, tz);
            while (open.Count > 0)
            {
                var cur = open.Min; open.Remove(cur);
                if (cur.id == goal) break;
                int cx = cur.id % Res, cz = cur.id / Res;
                for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int nx = cx + dx, nz = cz + dz;
                    if (nx < 1 || nz < 1 || nx >= Res - 1 || nz >= Res - 1) continue;
                    float slope = Math.Abs(Height[nz, nx] - Height[cz, cx]) * MaxHeight / CellSize;
                    float step = (dx != 0 && dz != 0 ? 1.414f : 1f) * (1f + slope * slope * 30f) * (Road[nz, nx] != 0 ? 0.5f : 1f);   // reuse roads
                    float g = cost[cur.id] + step;
                    int nid = Id(nx, nz);
                    if (cost.TryGetValue(nid, out var old) && old <= g) continue;
                    if (cost.ContainsKey(nid)) open.Remove((old + H(nx, nz, tx, tz), nid));
                    cost[nid] = g; prev[nid] = cur.id; open.Add((g + H(nx, nz, tx, tz), nid));
                }
            }
            if (!prev.ContainsKey(goal)) return;
            var path = new List<int>();
            for (int id = goal; id != Id(sx, sz); id = prev[id]) path.Add(id);
            foreach (var id in path)
            {
                int x = id % Res, z = id / Res;
                for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++) { int xx = x + dx, zz = z + dz; if (xx >= 0 && zz >= 0 && xx < Res && zz < Res) Road[zz, xx] = 1; }
            }
            // smooth heights along the road (average with neighbours) so slopes stay walkable
            foreach (var id in path)
            {
                int x = id % Res, z = id / Res; float s = 0f; int n = 0;
                for (int dz = -2; dz <= 2; dz++) for (int dx = -2; dx <= 2; dx++) { int xx = x + dx, zz = z + dz; if (xx >= 0 && zz >= 0 && xx < Res && zz < Res) { s += Height[zz, xx]; n++; } }
                Height[z, x] = s / n;
            }
        }

        float H(int x, int z, int tx, int tz) => (float)Math.Sqrt((x - tx) * (x - tx) + (z - tz) * (z - tz));
        static float Dist(float ax, float az, float bx, float bz) => (float)Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
        static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;

        /// <summary>Road cells connected to the village (flood fill over the road mask).</summary>
        public bool ReachableByRoad(Place p)
        {
            int sx = (int)(Village.X / CellSize), sz = (int)(Village.Z / CellSize), tx = (int)(p.X / CellSize), tz = (int)(p.Z / CellSize);
            var seen = new bool[Res, Res]; var q = new Queue<(int, int)>(); q.Enqueue((sx, sz)); seen[sz, sx] = true;
            while (q.Count > 0)
            {
                var (x, z) = q.Dequeue();
                if (Math.Abs(x - tx) <= 2 && Math.Abs(z - tz) <= 2) return true;
                for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, nz = z + dz;
                    if (nx < 0 || nz < 0 || nx >= Res || nz >= Res || seen[nz, nx] || Road[nz, nx] == 0) continue;
                    seen[nz, nx] = true; q.Enqueue((nx, nz));
                }
            }
            return false;
        }

        // ---------------------------------------------------------------- noise
        static float Hash(int x, int z) { uint h = (uint)(x * 374761393 + z * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f; }
        static float Smooth(float t) => t * t * (3f - 2f * t);
        static float Value(float x, float z)
        {
            int ix = (int)Math.Floor(x), iz = (int)Math.Floor(z); float fx = Smooth(x - ix), fz = Smooth(z - iz);
            float a = Hash(ix, iz), b = Hash(ix + 1, iz), c = Hash(ix, iz + 1), d = Hash(ix + 1, iz + 1);
            return a + (b - a) * fx + (c - a) * fz + (a - b - c + d) * fx * fz;
        }
        static float Fbm(float x, float z, int oct) { float s = 0, amp = 0.5f, f = 1, norm = 0; for (int i = 0; i < oct; i++) { s += Value(x * f, z * f) * amp; norm += amp; amp *= 0.5f; f *= 2f; } return s / norm; }
    }
}
