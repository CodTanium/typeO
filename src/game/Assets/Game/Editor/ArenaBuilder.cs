using System.IO;
using System.Linq;
using TypeO.Core;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace TypeO.EditorTools
{
    /// <summary>
    /// Builds the combat test arena from code: Assets/Game/Generated/Arena.unity (rebuilt every time, never edit by hand).
    /// Also creates Assets/Game/Maps/Map01.unity once (a copy for the owner to edit freely; never overwritten).
    /// Batch: unity.ps1 -Method TypeO.EditorTools.ArenaBuilder.BuildBatch
    /// </summary>
    public static class ArenaBuilder
    {
        const string Gen = "Assets/Game/Generated", Mats = "Assets/Game/Resources/Materials", ArenaPath = Gen + "/Arena.unity", MapPath = "Assets/Game/Maps/Map01.unity";

        [MenuItem("Tools/typeO/Build Arena (generated)")]
        public static void Build()
        {
            Directory.CreateDirectory(Gen); Directory.CreateDirectory(Mats); Directory.CreateDirectory("Assets/Game/Maps");
            var m = MakeMaterials();
            try { CharacterRigBuilder.BuildAll(); }   // optional: models + animators; the game falls back to capsules
            catch (System.Exception e) { Debug.LogWarning("[game] character rigs failed (capsules stay): " + e.Message); }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // light + atmosphere: low cold sun, dark ambient, fog (dark fantasy baseline; art pass later)
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = new Color(1f, 0.86f, 0.7f); sun.intensity = 1.3f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(38f, -35f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.22f, 0.24f, 0.3f); RenderSettings.ambientEquatorColor = new Color(0.14f, 0.13f, 0.13f); RenderSettings.ambientGroundColor = new Color(0.05f, 0.05f, 0.05f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = new Color(0.08f, 0.09f, 0.11f);
            RenderSettings.fogStartDistance = 28f; RenderSettings.fogEndDistance = 70f;
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = RenderSettings.fogColor;
            camGo.AddComponent<AudioListener>();

            var level = new GameObject("Level");
            // ground
            Box(level, "Ground", new Vector3(0, -0.5f, 10), new Vector3(110, 1, 130), m.ground);
            // outer walls
            Box(level, "Wall N", new Vector3(0, 2, 75), new Vector3(110, 5, 1.5f), m.wall);
            Box(level, "Wall S", new Vector3(0, 2, -55), new Vector3(110, 5, 1.5f), m.wall);
            Box(level, "Wall E", new Vector3(55, 2, 10), new Vector3(1.5f, 5, 130), m.wall);
            Box(level, "Wall W", new Vector3(-55, 2, 10), new Vector3(1.5f, 5, 130), m.wall);
            // ruins: cover that breaks line of sight
            for (int i = 0; i < 7; i++)
            {
                float a = i * 51f * Mathf.Deg2Rad; var p = new Vector3(Mathf.Cos(a) * 18f, 0, Mathf.Sin(a) * 14f + 4f);
                Box(level, "Pillar " + i, p + Vector3.up * 1.75f, new Vector3(1.3f, 3.5f, 1.3f), m.wall);
            }
            Box(level, "Ruin wall A", new Vector3(-14, 1.2f, -10), new Vector3(9, 2.4f, 0.8f), m.wall, 20f);
            Box(level, "Ruin wall B", new Vector3(12, 1f, 20), new Vector3(7, 2f, 0.8f), m.wall, -35f);
            // raised platform with stairs (step offset) and a ramp (slope)
            Box(level, "Platform", new Vector3(32, 1f, -20), new Vector3(16, 2f, 16), m.stone);
            for (int s = 0; s < 6; s++)   // 6 steps x 0.335 m = 2 m (platform top); each step 0.6 m deep, under the 0.45 m step offset
            {
                float h = (s + 1) * 0.335f;
                Box(level, "Step " + s, new Vector3(24f - (6 - s) * 0.6f + 0.3f, h * 0.5f, -20f), new Vector3(0.6f, h, 5f), m.stone);
            }
            var ramp = Box(level, "Ramp", new Vector3(32, 0.55f, -8.1f), new Vector3(6, 0.4f, 9f), m.stone); ramp.transform.rotation = Quaternion.Euler(-13f, 0, 0);
            // corridor north to the boss arena
            Box(level, "Corridor W", new Vector3(-4.5f, 2, 34), new Vector3(1.2f, 4, 14), m.wall);
            Box(level, "Corridor E", new Vector3(4.5f, 2, 34), new Vector3(1.2f, 4, 14), m.wall);
            Box(level, "Gate wall W", new Vector3(-28, 2, 27), new Vector3(46, 4, 1.2f), m.wall);
            Box(level, "Gate wall E", new Vector3(28, 2, 27), new Vector3(46, 4, 1.2f), m.wall);
            // boss arena: ring of wall segments, opening to the south
            for (int i = 0; i < 20; i++)
            {
                float ang = i * 18f; if (ang > 160f && ang < 200f) continue;   // gap at the corridor (angle measured from north)
                var dir = Quaternion.Euler(0, ang, 0) * Vector3.forward;
                var seg = Box(level, "Arena wall " + i, new Vector3(0, 2.5f, 55) + dir * 17f, new Vector3(5.6f, 5, 1.2f), m.wall);
                seg.transform.rotation = Quaternion.LookRotation(dir);
            }
            Box(level, "Arena floor", new Vector3(0, 0.02f, 55), new Vector3(30, 0.04f, 30), m.stone);

            // breakables (do not bake into the navmesh: they can disappear)
            var props = new GameObject("Breakables");
            for (int i = 0; i < 10; i++)
            {
                bool barrel = i % 3 == 0;
                var p = new Vector3(-8 + (i % 5) * 4f, 0, -14 + (i / 5) * 3f + (i % 2));
                Breakable(props, barrel, p, barrel ? m.barrel : m.wood);
            }
            Breakable(props, true, new Vector3(6, 0, 10), m.barrel); Breakable(props, false, new Vector3(-6, 0, 12), m.wood);

            // markers (the map-editor contract): PlayerStart + SpawnPoints
            new GameObject("PlayerStart").AddComponent<PlayerStart>().transform.position = new Vector3(0, 0, -30);
            var spawns = new GameObject("Spawns");
            Spawn(spawns, "husk", new Vector3(-10, 0, -2), 4, 2.5f);
            Spawn(spawns, "thrall", new Vector3(10, 0, -4), 6, 2f);
            Spawn(spawns, "archer", new Vector3(32, 2, -22), 3, 3f);
            Spawn(spawns, "brute", new Vector3(-22, 0, 12), 1, 0f);
            Spawn(spawns, "husk", new Vector3(18, 0, 14), 1, 0f, EliteAffix.MoltenTrail, EliteAffix.Swift);
            Spawn(spawns, "husk", new Vector3(-18, 0, 22), 1, 0f, EliteAffix.Summoner, EliteAffix.Warded);
            Spawn(spawns, "thrall", new Vector3(0, 0, 34), 3, 1.5f);
            Spawn(spawns, "warden_of_ash", new Vector3(0, 0, 58), 1, 0f);

            new GameObject("GameDirector").AddComponent<GameDirector>();
            var portal = new GameObject("DungeonPortal").AddComponent<PortalSpot>();
            portal.transform.position = new Vector3(-14, 0, -40);   // away from the play-test walking lane (x 0..10, z -30..-20) portal.Scene = "Dungeon"; portal.NewSeed = true;

            // navmesh
            var surface = level.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            var navPath = Gen + "/Arena_NavMesh.asset";
            AssetDatabase.DeleteAsset(navPath);
            AssetDatabase.CreateAsset(surface.navMeshData, navPath);

            EditorSceneManager.SaveScene(scene, ArenaPath);
            // the owner's map is created once and never overwritten; TYPEO_RESET_MAP=1 refreshes it on purpose (one-time repairs only)
            if (File.Exists(MapPath) && System.Environment.GetEnvironmentVariable("TYPEO_RESET_MAP") == "1") { AssetDatabase.DeleteAsset(MapPath); Debug.Log("[game] map reset on request"); }
            if (!File.Exists(MapPath)) { AssetDatabase.CopyAsset(ArenaPath, MapPath); Debug.Log("[game] created your editable map " + MapPath); }
            BuildDungeonScene();
            EditorSceneManager.OpenScene(ArenaPath);
            var scenes = new[] { ArenaPath, MapPath, DungeonPath }.Where(File.Exists).Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
            EditorBuildSettings.scenes = scenes;
            PlayerSettings.productName = "typeO"; PlayerSettings.companyName = "CodTanium";
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.resizableWindow = true; PlayerSettings.runInBackground = true;
            AssetDatabase.SaveAssets();
            Debug.Log($"[game] arena built: {ArenaPath}, navmesh {navPath}");
            // open world: built once (owner's map afterwards); also puts World first in the build list
            WorldBuilder.Build(System.Environment.GetEnvironmentVariable("TYPEO_RESET_WORLD") == "1");
        }

        const string DungeonPath = Gen + "/Dungeon.unity";

        /// <summary>Dungeon scene: only light + camera + DungeonBuilder + GameDirector; the level is generated on Play from a seed.</summary>
        static void BuildDungeonScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sun = new GameObject("Moon").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = new Color(0.55f, 0.62f, 0.85f); sun.intensity = 0.8f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(55f, 30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.2f, 0.17f, 0.15f);   // warm dark stone, not blue
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = new Color(0.03f, 0.03f, 0.04f);
            RenderSettings.fogStartDistance = 22f; RenderSettings.fogEndDistance = 48f;
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            camGo.AddComponent<AudioListener>();
            // the rest of the light comes from the player's own torch (point light made in Spawner.SpawnPlayer)
            new GameObject("DungeonBuilder").AddComponent<DungeonBuilder>();
            new GameObject("GameDirector").AddComponent<GameDirector>();
            EditorSceneManager.SaveScene(scene, DungeonPath);
        }

        public static void BuildBatch()
        {
            try { Build(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogError("[game] build arena failed: " + e); EditorApplication.Exit(1); }
        }

        /// <summary>Windows player for the play test: unity.ps1 -Method TypeO.EditorTools.ArenaBuilder.BuildPlayerBatch</summary>
        public static void BuildPlayerBatch()
        {
            // build through the project path Unity opened (the short junction), never the long real path
            var outDir = Path.Combine(Directory.GetCurrentDirectory(), "Build", "Windows");
            var opts = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = Path.Combine(outDir, "typeO.exe"), target = BuildTarget.StandaloneWindows64, options = BuildOptions.None
            };
            var report = UnityEditor.BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[game] player build {report.summary.result} errors={report.summary.totalErrors} -> {opts.locationPathName}");
            EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }

        // ------------------------------------------------------------------ helpers
        static GameObject Box(GameObject parent, string name, Vector3 pos, Vector3 size, Material mat, float yaw = 0f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.transform.SetParent(parent.transform, false);
            go.transform.position = pos; go.transform.localScale = size; go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic);
            return go;
        }

        static void Breakable(GameObject parent, bool barrel, Vector3 pos, Material mat)
        {
            var go = GameObject.CreatePrimitive(barrel ? PrimitiveType.Cylinder : PrimitiveType.Cube);
            go.name = barrel ? "Barrel (explodes)" : "Crate";
            go.transform.SetParent(parent.transform, false);
            go.transform.position = pos + Vector3.up * (barrel ? 0.6f : 0.45f);
            go.transform.localScale = barrel ? new Vector3(0.8f, 0.6f, 0.8f) : Vector3.one * 0.9f;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<Actor>();
            var b = go.AddComponent<Breakable>(); b.Explodes = barrel; b.Health = barrel ? 8f : 15f;
            go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            var obs = go.AddComponent<UnityEngine.AI.NavMeshObstacle>(); obs.carving = true; obs.shape = UnityEngine.AI.NavMeshObstacleShape.Box; obs.size = Vector3.one;
        }

        static void Spawn(GameObject parent, string id, Vector3 pos, int count, float spread, params EliteAffix[] affixes)
        {
            var go = new GameObject($"Spawn {id}{(affixes.Length > 0 ? " (elite)" : "")}");
            go.transform.SetParent(parent.transform, false); go.transform.position = pos;
            var sp = go.AddComponent<SpawnPoint>(); sp.EnemyId = id; sp.Count = count; sp.Spread = spread; sp.Affixes = affixes;
        }

        struct MatSet { public Material ground, wall, stone, wood, barrel; }

        static MatSet MakeMaterials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            Material Lit(string name, Color c, float smooth = 0.15f, bool emission = false)
            {
                var path = $"{Mats}/{name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) { mat = new Material(lit); AssetDatabase.CreateAsset(mat, path); }
                mat.SetColor("_BaseColor", c); mat.SetFloat("_Smoothness", smooth);
                if (emission) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", Color.black); mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
                EditorUtility.SetDirty(mat); return mat;
            }
            // graphics pass: dungeon/arena stone gets real ambientCG photo textures (colour + normal); tint keeps it dark
            Material Textured(Material mat, params string[] folders)
            {
                foreach (var f in folders)
                {
                    var dir = "Assets/ThirdParty/" + f; if (!AssetDatabase.IsValidFolder(dir)) continue;
                    var files = System.IO.Directory.GetFiles(dir, "*.jpg", System.IO.SearchOption.AllDirectories).Select(x => x.Replace('\\', '/')).ToArray();
                    var col = files.FirstOrDefault(x => x.EndsWith("_Color.jpg")); if (col == null) continue;
                    var nor = files.FirstOrDefault(x => x.EndsWith("_NormalGL.jpg"));
                    if (nor != null && AssetImporter.GetAtPath(nor) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
                    mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(col));
                    if (nor != null) { mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(nor)); mat.EnableKeyword("_NORMALMAP"); }
                    EditorUtility.SetDirty(mat); return mat;
                }
                return mat;
            }
            Material Transparent(string name, Color c, bool additive)
            {
                var path = $"{Mats}/{name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) { mat = new Material(unlit); AssetDatabase.CreateAsset(mat, path); }
                mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", additive ? 2f : 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f); mat.SetFloat("_Cull", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.SetColor("_BaseColor", c);
                EditorUtility.SetDirty(mat); return mat;
            }
            Lit("Actor", Color.white, 0.25f, true);
            Transparent("FxAdditive", new Color(1f, 0.8f, 0.5f, 0.6f), true);
            Transparent("FxTelegraph", new Color(1f, 0.15f, 0.05f, 0.45f), false);
            return new MatSet
            {
                ground = Lit("Ground", new Color(0.2f, 0.19f, 0.17f), 0.05f),
                wall = Textured(Lit("Wall", new Color(0.62f, 0.6f, 0.58f), 0.1f), "ambientcg-Bricks105", "ambientcg-Bricks106A"),
                stone = Textured(Lit("Stone", new Color(0.6f, 0.58f, 0.56f), 0.1f), "ambientcg-PavingStones126A", "ambientcg-PavingStones128"),
                wood = Lit("Wood", new Color(0.42f, 0.28f, 0.16f), 0.1f, true),
                barrel = Lit("Barrel", new Color(0.5f, 0.18f, 0.1f), 0.2f, true),
            };
        }
    }

    /// <summary>Map-editor helpers: GameObject > typeO menu places markers at the scene view pivot.</summary>
    public static class MapMenu
    {
        static Vector3 Pivot() => SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
        static void Place<T>(string name, System.Action<T> setup = null) where T : Component
        {
            var go = new GameObject(name); go.transform.position = Pivot();
            var c = go.AddComponent<T>(); setup?.Invoke(c);
            Undo.RegisterCreatedObjectUndo(go, "Place " + name); Selection.activeGameObject = go;
        }
        [MenuItem("GameObject/typeO/Spawn Point (husk)", false, 10)] static void SpawnHusk() => Place<SpawnPoint>("Spawn husk");
        [MenuItem("GameObject/typeO/Spawn Point (elite)", false, 11)] static void SpawnElite() => Place<SpawnPoint>("Spawn elite", s => s.Affixes = new[] { EliteAffix.Brutal, EliteAffix.Swift });
        [MenuItem("GameObject/typeO/Spawn Point (boss)", false, 12)] static void SpawnBoss() => Place<SpawnPoint>("Spawn boss", s => s.EnemyId = "warden_of_ash");
        [MenuItem("GameObject/typeO/Player Start", false, 13)] static void Start() => Place<PlayerStart>("PlayerStart");
        [MenuItem("GameObject/typeO/Game Director", false, 14)] static void Director() => Place<GameDirector>("GameDirector");
        [MenuItem("GameObject/typeO/Breakable Crate", false, 15)] static void Crate()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = "Crate"; go.transform.position = Pivot() + Vector3.up * 0.45f; go.transform.localScale = Vector3.one * 0.9f;
            go.AddComponent<Actor>(); go.AddComponent<Breakable>(); go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            var o = go.AddComponent<UnityEngine.AI.NavMeshObstacle>(); o.carving = true;
            Undo.RegisterCreatedObjectUndo(go, "Place crate"); Selection.activeGameObject = go;
        }

        [MenuItem("Tools/typeO/Bake NavMesh (open scene)")]
        static void Bake()
        {
            var surfaces = Object.FindObjectsByType<NavMeshSurface>(FindObjectsSortMode.None);
            if (surfaces.Length == 0) { Debug.LogWarning("[game] no NavMeshSurface in the scene: add one to your Level root."); return; }
            foreach (var s in surfaces)
            {
                s.BuildNavMesh();
                var scenePath = s.gameObject.scene.path;
                var path = Path.ChangeExtension(scenePath, null) + "_NavMesh.asset";
                AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(s.navMeshData, path);
                EditorUtility.SetDirty(s);
            }
            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            Debug.Log("[game] navmesh baked");
        }
    }
}
