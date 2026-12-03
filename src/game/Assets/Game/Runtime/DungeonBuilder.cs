using System.Collections.Generic;
using System.Linq;
using TypeO.Core;
using Unity.AI.Navigation;
using UnityEngine;

namespace TypeO
{
    /// <summary>
    /// Turns a Core DungeonLayout into a playable level at runtime (guide Part 11): merged floor strips, walls on every
    /// floor/solid edge, NavMesh baked on the fly, PlayerStart in the start room, SpawnPoints by room kind, a key in the
    /// key room, glowing barriers on every boss-room entrance (they vanish when the key is taken), exit portal after the boss.
    /// Runs in Awake so GameDirector.Start finds the markers it creates.
    /// </summary>
    public sealed class DungeonBuilder : MonoBehaviour
    {
        public float Cell = 2f, WallHeight = 3.5f;
        public int Seed;                        // 0 = take Session.DungeonSeed
        public int RoomCount = 9;
        public DungeonLayout Layout { get; private set; }
        public static DungeonBuilder Current { get; private set; }
        public readonly List<GameObject> Barriers = new List<GameObject>();
        public bool KeyTaken { get; private set; }
        NavMeshSurface _surface;

        void Awake()
        {
            Current = this;
            int seed = Seed != 0 ? Seed : Session.DungeonSeed;
            Layout = DungeonLayout.Generate(seed, RoomCount);
            Build();
            EnemyBrain.Killed += OnKilled;
            Debug.Log($"[game] dungeon seed {seed}: {Layout.Rooms.Count} rooms, boss room {Layout.Boss.Id}");
        }

        void OnDestroy() { EnemyBrain.Killed -= OnKilled; if (Current == this) Current = null; }

        public Vector3 CellPos(int x, int y) => new Vector3((x + 0.5f) * Cell, 0f, (y + 0.5f) * Cell);
        public Vector3 RoomCenter(Room r) => CellPos(r.CenterX, r.CenterY);

        void Build()
        {
            var L = Layout;
            var root = new GameObject("DungeonLevel");
            var floorMat = Resources.Load<Material>("Materials/Stone");
            var wallMat = Resources.Load<Material>("Materials/Wall");
            // floor: one box per horizontal run of floor cells (few colliders, fast navmesh bake)
            for (int y = 0; y < L.Height; y++)
                for (int x = 0; x < L.Width; x++)
                {
                    if (L.Cells[x, y] == 0) continue;
                    int x0 = x; while (x + 1 < L.Width && L.Cells[x + 1, y] != 0) x++;
                    var a = CellPos(x0, y); var b = CellPos(x, y);
                    Block(root, "Floor", (a + b) * 0.5f + Vector3.down * 0.5f, new Vector3((x - x0 + 1) * Cell, 1f, Cell), floorMat);
                }
            // walls: a solid cell touching floor becomes a wall pillar (merged per run as well)
            for (int y = 0; y < L.Height; y++)
                for (int x = 0; x < L.Width; x++)
                {
                    if (!IsWall(x, y)) continue;
                    int x0 = x; while (x + 1 < L.Width && IsWall(x + 1, y)) x++;
                    var a = CellPos(x0, y); var b = CellPos(x, y);
                    Block(root, "Wall", (a + b) * 0.5f + Vector3.up * (WallHeight * 0.5f), new Vector3((x - x0 + 1) * Cell, WallHeight, Cell), wallMat);
                }
            _surface = root.AddComponent<NavMeshSurface>();
            _surface.collectObjects = CollectObjects.Children;
            _surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            _surface.BuildNavMesh();

            // markers
            new GameObject("PlayerStart").AddComponent<PlayerStart>().transform.position = RoomCenter(L.Start);
            var rng = new Rng((uint)L.Seed * 7919u + 1u);
            foreach (var r in L.Rooms)
            {
                var c = RoomCenter(r);
                switch (r.Kind)
                {
                    case RoomKind.Normal:   // crypt mix (owner's monster packs); same random draws as before, so layouts stay the same
                    {
                        var pool = rng.Chance(0.5f) ? CryptFlesh : CryptBone; int hsh = Mathf.Abs((int)(c.x * 31f) ^ (int)(c.z * 17f));
                        Spawn(c, pool[hsh % pool.Length], 2 + rng.Range(0, 3), 2f); break;
                    }
                    case RoomKind.Ambush: Spawn(c, "thrall", 6, 3f); Spawn(c + Vector3.right * 2f, "archer", 1, 2f); Spawn(c - Vector3.right * 2f, "bone_hexer", 1, 2f); break;
                    case RoomKind.Elite: Spawn(c, "husk", 1, 0f, Elites.Roll(rng, 2)); Spawn(c, "husk", 3, 3f); break;
                    case RoomKind.Key: Spawn(c, "brute", 1, 0f); KeyPickup.Create(c + Vector3.forward * 1.5f); break;
                    case RoomKind.Treasure: LootDrop.Spawn(c, false, true); Spawn(c, "archer", 2, 3f); break;
                    case RoomKind.Boss: Spawn(c, "warden_of_ash", 1, 0f); break;
                }
            }
            foreach (var (x, y) in L.Entrances(L.Boss)) Barriers.Add(Barrier(CellPos(x, y)));
            // torches on the room walls: flickering light + small flame (graphics pass G4); the dungeon was a black void
            foreach (var r in L.Rooms)
            {
                Torch(root, CellPos(r.X, r.CenterY) + new Vector3(-Cell * 0.45f, 0f, 0f));
                Torch(root, CellPos(r.X + r.W - 1, r.CenterY) + new Vector3(Cell * 0.45f, 0f, 0f));
                if (r.W * r.H > 30) Torch(root, CellPos(r.CenterX, r.Y + r.H - 1) + new Vector3(0f, 0f, Cell * 0.45f));
                Torch(root, CellPos(r.CenterX, r.Y) + new Vector3(0f, 0f, -Cell * 0.45f));
            }
        }

        bool IsWall(int x, int y)
        {
            var L = Layout;
            if (L.Cells[x, y] != 0) return false;
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++)
            {
                int nx = x + dx, ny = y + dy;
                if (nx >= 0 && ny >= 0 && nx < L.Width && ny < L.Height && L.Cells[nx, ny] != 0) return true;
            }
            return false;
        }

        /// <summary>Cube mesh whose UVs follow world size (1 texture tile per TileM metres on every face): long merged
        /// walls show many bricks instead of one stretched brick. Cached per size.</summary>
        const float TileM = 2f;
        static readonly System.Collections.Generic.Dictionary<Vector3, Mesh> _uvCubes = new System.Collections.Generic.Dictionary<Vector3, Mesh>();
        static Mesh WorldUvCube(Mesh cube, Vector3 size)
        {
            if (_uvCubes.TryGetValue(size, out var m) && m != null) return m;
            m = Instantiate(cube); m.name = "WorldUvCube";
            var v = m.vertices; var n = m.normals; var uv = new Vector2[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var p = Vector3.Scale(v[i], size);
                uv[i] = Mathf.Abs(n[i].y) > 0.5f ? new Vector2(p.x, p.z) / TileM : Mathf.Abs(n[i].x) > 0.5f ? new Vector2(p.z, p.y) / TileM : new Vector2(p.x, p.y) / TileM;
            }
            m.uv = uv; return _uvCubes[size] = m;
        }

        static void Block(GameObject parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.transform.SetParent(parent.transform, false);
            go.transform.position = pos; go.transform.localScale = size;
            var mf = go.GetComponent<MeshFilter>(); mf.sharedMesh = WorldUvCube(mf.sharedMesh, size);
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            go.isStatic = true;
        }

        public static int Torches;
        static void Torch(GameObject root, Vector3 at)
        {
            var stick = GameObject.CreatePrimitive(PrimitiveType.Cube); stick.name = "Torch"; stick.transform.SetParent(root.transform, false);
            stick.transform.position = at + Vector3.up * 1.9f; stick.transform.localScale = new Vector3(0.09f, 0.55f, 0.09f);
            stick.transform.rotation = Quaternion.LookRotation(Vector3.up, -new Vector3(at.x, 0f, at.z).normalized) * Quaternion.Euler(0f, 0f, 0f);
            Destroy(stick.GetComponent<Collider>());
            var wood = Resources.Load<Material>("Materials/Wood"); if (wood != null) stick.GetComponent<MeshRenderer>().sharedMaterial = wood;
            var l = new GameObject("Torch light").AddComponent<Light>(); l.transform.SetParent(root.transform, false); l.transform.position = at + Vector3.up * 2.35f;
            l.type = LightType.Point; l.range = 10f; l.color = new Color(1f, 0.58f, 0.28f); l.shadows = LightShadows.None;
            var f = l.gameObject.AddComponent<Flame>(); f.Intensity = 3f; f.FireHeight = 0.15f; f.ShowFire = true;
            Torches++;
        }

        static readonly string[] CryptFlesh = { "husk", "ghoul", "tome_horror", "husk" }, CryptBone = { "thrall", "grave_knight", "bone_hexer", "thrall" };

        static void Spawn(Vector3 pos, string id, int count, float spread, EliteAffix[] affixes = null)
        {
            var sp = new GameObject("Spawn " + id).AddComponent<SpawnPoint>();
            sp.transform.position = pos; sp.EnemyId = id; sp.Count = count; sp.Spread = spread; sp.Affixes = affixes ?? new EliteAffix[0];
        }

        GameObject Barrier(Vector3 pos)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Boss seal"; go.transform.position = pos + Vector3.up * 1.5f; go.transform.localScale = new Vector3(Cell, 3f, Cell);
            go.GetComponent<MeshRenderer>().sharedMaterial = Fx.TeleMat;
            var obs = go.AddComponent<UnityEngine.AI.NavMeshObstacle>(); obs.carving = true; obs.shape = UnityEngine.AI.NavMeshObstacleShape.Box; obs.size = Vector3.one;
            return go;
        }

        public void TakeKey()
        {
            if (KeyTaken) return;
            KeyTaken = true;
            foreach (var b in Barriers) if (b != null) Destroy(b);
            Barriers.Clear();
            Hud.Toast("The seal breaks. The Abbot awaits."); CameraRig.Shake(0.4f);
            Sfx.Play("key", PlayerController.Instance != null ? PlayerController.Instance.transform.position : Vector3.zero);
        }

        void OnKilled(EnemyBrain e)
        {
            if (!e.IsBoss) return;
            Portal.Create(e.transform.position + Vector3.forward * 3f, Session.ReturnScene, false, new Color(0.3f, 0.6f, 1f, 0.7f));
            Hud.Toast("Dungeon cleared! A portal opens.");
            Session.Save();
        }

        /// <summary>Objective line for the HUD.</summary>
        public string Objective => !KeyTaken ? "Find the Abbot's Key" : Hud.Boss != null && Hud.Boss.Actor.Alive ? "Slay the Ashen Abbot" : "Leave through the portal";
    }
}
