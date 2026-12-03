using System.Collections.Generic;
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
    /// Builds the open world (guide Part 3, region "Thornwick vale") from WorldLayout into Assets/Game/Maps/World.unity:
    /// Unity Terrain (edit with the terrain brushes), 6 painted layers, ~3.5k trees/rocks as normal objects (move/delete freely),
    /// village + NPCs, 14 camps, dungeon crypt with portal, ruins, lights, NavMesh. The scene is the owner's map: it is only
    /// (re)built when missing or with TYPEO_RESET_WORLD=1. Menu: Tools > typeO > Build World.
    /// </summary>
    public static class WorldBuilder
    {
        const string Dir = "Assets/Game/Maps/World", ScenePath = "Assets/Game/Maps/World.unity";
        public const int Seed = 7;
        static readonly Dictionary<string, (GameObject prefab, float unit)> Models = new Dictionary<string, (GameObject, float)>();

        [MenuItem("Tools/typeO/Build World (overwrites Maps/World)")]
        public static void BuildMenu() { if (EditorUtility.DisplayDialog("Build World", "This replaces Maps/World.unity and its terrain. Your hand edits there are lost. Continue?", "Rebuild", "Cancel")) Build(true); }

        public static void BuildBatch()
        {
            try { Build(System.Environment.GetEnvironmentVariable("TYPEO_RESET_WORLD") == "1"); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogError("[game] world build failed: " + e); EditorApplication.Exit(1); }
        }

        public static void Build(bool force)
        {
            if (File.Exists(ScenePath) && !force) { Debug.Log("[game] world exists (owner map), not rebuilt: set TYPEO_RESET_WORLD=1 to rebuild"); AddToBuild(); return; }
            Directory.CreateDirectory(Dir);
            var t0 = System.DateTime.Now;
            var w = WorldLayout.Generate(Seed);
            int fixedMats = PolyHavenMaterials.Fix(DeadReal.Concat(RocksReal).Concat(BushesReal).Concat(CampPropsReal).Concat(GroundCover.Select(g => g.name)).Concat(new[] { "gothic_statue", "horse_statue_01", "brass_candleholders", "kite_shield", "wooden_axe", "rock_07", "rock_09", "boulder_01", "stone_fire_pit", "wooden_lantern_01", "wooden_picnic_table", "wooden_crate_01", "wooden_crate_02", "Barrel_01", "wooden_bucket_01", "wooden_bucket_02", "wooden_barrels_01", "old_military_crate", "wooden_ladder" }).ToArray());
            Debug.Log($"[world] Poly Haven materials fixed: {fixedMats} models");
            Models.Clear();   // reimported models: look them up again
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Atmosphere();
            var root = new GameObject("World");
            var terrain = BuildTerrain(w, root);
            var nature = new GameObject("Nature"); nature.transform.SetParent(root.transform);
            int props = Scatter(w, nature.transform, terrain);
            var places = new GameObject("Places"); places.transform.SetParent(root.transform);
            foreach (var p in w.Places)
            {
                var pos = OnGround(terrain, p.X, p.Z);
                switch (p.Kind)
                {
                    case PlaceKind.Village: Village(w, p, pos, places.transform, terrain); break;
                    case PlaceKind.Camp: CampAt(p, pos, places.transform, terrain); break;
                    case PlaceKind.Dungeon: DungeonAt(p, pos, places.transform); break;
                    case PlaceKind.Ruin: RuinAt(p, pos, places.transform, terrain); break;
                    default: Landmark(p, pos, places.transform, terrain); break;
                }
            }
            Packs(w, places.transform, terrain);
            RoadDecor(w, places.transform, terrain);
            new GameObject("GameDirector").AddComponent<GameDirector>();
            new GameObject("WorldInfo").AddComponent<WorldInfo>().Seed = Seed;

            var surface = root.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.overrideVoxelSize = true; surface.voxelSize = 0.25f;
            surface.overrideTileSize = true; surface.tileSize = 128;
            surface.BuildNavMesh();
            AssetDatabase.DeleteAsset(Dir + "/World_NavMesh.asset");
            AssetDatabase.CreateAsset(surface.navMeshData, Dir + "/World_NavMesh.asset");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuild();
            AssetDatabase.SaveAssets();
            Debug.Log($"[game] world built: {w.Places.Count} places, {props} props, {(System.DateTime.Now - t0).TotalSeconds:0}s -> {ScenePath}");
        }

        /// <summary>World first (the game starts there); the play test jumps to the arena by itself.</summary>
        static void AddToBuild()
        {
            var want = new[] { ScenePath, "Assets/Game/Generated/Arena.unity", "Assets/Game/Maps/Map01.unity", "Assets/Game/Generated/Dungeon.unity" };
            EditorBuildSettings.scenes = want.Where(File.Exists).Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
        }

        // ------------------------------------------------------------------ atmosphere
        static void Atmosphere()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            // look pass L1 (2026-12-03, owner: "looks like 2005"): neutral bright key light with long diagonal shadows, cool haze
            // instead of brown fog; warm light only comes from fires/windows (contrast warm-local vs cool-ambient = the ARPG look)
            sun.type = LightType.Directional; sun.color = new Color(1f, 0.95f, 0.88f); sun.intensity = 1.65f; sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.92f;
            sun.transform.rotation = Quaternion.Euler(40f, -32f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.4f, 0.48f); RenderSettings.ambientEquatorColor = new Color(0.24f, 0.24f, 0.24f); RenderSettings.ambientGroundColor = new Color(0.08f, 0.08f, 0.08f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogColor = new Color(0.42f, 0.45f, 0.5f); RenderSettings.fogDensity = 0.0085f;
            var cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = RenderSettings.fogColor; cam.farClipPlane = 220f;
            // dusk sky (Poly Haven, CC0) lights the world: sky-blue in the shadows, warm on lit sides (image-based ambient)
            var hdr = AssetDatabase.LoadAssetAtPath<Texture>("Assets/Game/Sky/sky_dusk.hdr");
            if (hdr != null)
            {
                var sky = new Material(Shader.Find("Skybox/Panoramic")); sky.SetTexture("_MainTex", hdr); sky.SetFloat("_Exposure", 0.9f);
                AssetDatabase.DeleteAsset(Dir + "/Sky.mat"); AssetDatabase.CreateAsset(sky, Dir + "/Sky.mat");
                RenderSettings.skybox = sky; RenderSettings.ambientMode = AmbientMode.Skybox; RenderSettings.ambientIntensity = 0.85f;   // L1: 0.55 + brown fog = mud; contrast now comes from the grade + shadows
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox; RenderSettings.reflectionIntensity = 0.7f;
                DynamicGI.UpdateEnvironment();
            }
            cam.gameObject.AddComponent<AudioListener>();
        }

        // ------------------------------------------------------------------ terrain
        static Terrain BuildTerrain(WorldLayout w, GameObject root)
        {
            var td = new TerrainData { heightmapResolution = w.Res };
            td.size = new Vector3(w.Size, w.MaxHeight, w.Size);
            td.SetHeights(0, 0, w.Height);
            td.alphamapResolution = 512;   // 1 m per texel: soft region edges
            // graphics pass G3: a ground per region (picked from the ambientCG library by eye) + two noise scales
            var named = new (string name, TerrainLayer layer)[]
            {
                // L1: Unity Terrain Sample grounds first ("ts:"), ambientCG as fallback (fresh PC without the store pack)
                ("grass", Layer("grass", 9f, "ts:Grass_A", "ambientcg-Grass007", "ambientcg-Moss002")), ("dirt", Layer("dirt", 8f, "ts:Grass_Soil", "ambientcg-Ground067", "ambientcg-Ground037")),
                ("rock", Layer("rock", 12f, "ts:Rock", "ambientcg-Rock051", "ambientcg-Rock058")), ("road", Layer("road", 7f, "ts:Soil_Rocks", "ambientcg-Gravel041", "ambientcg-Ground079S")),
                ("mire", Layer("mire", 8f, "ts:Grass_Moss", "ambientcg-Moss002", "ambientcg-Ground068")), ("frost", Layer("frost", 10f, "ts:Snow", "ambientcg-Snow010A", "ambientcg-Snow001", "ambientcg-Rock064")),
                ("leaves", Layer("leaves", 8f, "ts:Grass_Dry", "ambientcg-Ground023")), ("needles", Layer("needles", 8f, "ts:Heather", "ambientcg-Ground048")),
                ("mud", Layer("mud", 7f, "ts:Muddy", "ambientcg-Ground044")), ("ash", Layer("ash", 8f, "ts:Black_Sand", "ambientcg-Ground110")),
            };
            var have = named.Where(l => l.layer != null).ToArray();
            td.terrainLayers = have.Select(l => l.layer).ToArray();
            int n = td.terrainLayers.Length;
            int Idx(string nm) { for (int i = 0; i < have.Length; i++) if (have[i].name == nm) return i; return -1; }
            int G = Idx("grass"), D = Idx("dirt"), R = Idx("rock"), RD = Idx("road"), M = Idx("mire"), F = Idx("frost"), LV = Idx("leaves"), ND = Idx("needles"), MU = Idx("mud"), A = Idx("ash");
            AssetDatabase.DeleteAsset(Dir + "/World_Terrain.asset");
            AssetDatabase.CreateAsset(td, Dir + "/World_Terrain.asset");
            if (G >= 0)
            {
                int ar = td.alphamapResolution;
                var map = new float[ar, ar, n];
                var wgt = new float[n];
                void Add(int i, float v) { if (i >= 0) wgt[i] += Mathf.Max(0f, v); else if (G >= 0) wgt[G] += Mathf.Max(0f, v) * 0.5f; }   // missing layer: some grass instead
                float big = 0f, small = 0f, noise = 0f, h = 0f;   // set per texel, read by Paint
                void Paint(Region r)
                {
                                switch (r)
                                {
                                    case Region.AshenReach: Add(A, 0.6f + 0.4f * noise); Add(D, 0.3f * (1f - noise)); Add(R, 0.25f * small); break;
                                    case Region.SunkenMire: Add(M, 0.25f + 0.35f * noise); Add(MU, 0.35f + 0.6f * (1f - noise)); break;
                                    case Region.Frostreach: { float sn = Mathf.Clamp01(0.65f + 0.25f * noise + h * 0.6f); Add(F, sn); Add(R, (1f - sn) * 0.6f); Add(ND, (1f - sn) * 0.4f); break; }
                                    case Region.Gloamwood: Add(LV, 0.45f + 0.4f * big); Add(ND, 0.35f * (1f - big)); Add(G, 0.35f * Mathf.Clamp01(small * 1.6f - 0.6f)); Add(MU, 0.15f * (1f - small)); break;
                                    default: Add(G, 0.6f + 0.35f * noise); Add(D, 0.3f * (1f - noise)); Add(LV, 0.15f * Mathf.Clamp01(1f - big * 1.5f)); break;   // Thornwick fields
                                }
                }
                for (int z = 0; z < ar; z++)
                    for (int x = 0; x < ar; x++)
                    {
                        float wx = (x + 0.5f) / ar * w.Size, wz = (z + 0.5f) / ar * w.Size;
                        float steep = td.GetSteepness((x + 0.5f) / ar, (z + 0.5f) / ar);
                        var reg = w.RegionAt(wx, wz);
                        h = w.HeightAt(wx, wz) / w.MaxHeight;
                        big = Mathf.PerlinNoise(wx * 0.035f, wz * 0.035f); small = Mathf.PerlinNoise(wx * 0.17f + 31f, wz * 0.17f + 7f);
                        noise = big * 0.7f + small * 0.3f;
                        System.Array.Clear(wgt, 0, n);
                        if (w.IsRoad(wx, wz, 1f)) Add(RD, 1f);
                        else if (steep > 30f) Add(R, 1f);
                        else
                        {
                            // region edges blend: mix the ground of the regions sampled 10 m around (no hard border line)
                            for (int sIdx = 0; sIdx < 5; sIdx++)
                            {
                                float ox = sIdx == 1 ? 10f : sIdx == 2 ? -10f : 0f, oz = sIdx == 3 ? 10f : sIdx == 4 ? -10f : 0f;
                                var reg2 = sIdx == 0 ? reg : w.RegionAt(wx + ox, wz + oz);
                                float sw = sIdx == 0 ? 0.4f : 0.15f;
                                var before = (float[])wgt.Clone(); System.Array.Clear(wgt, 0, n);
                                Paint(reg2);
                                for (int i = 0; i < n; i++) wgt[i] = before[i] + wgt[i] * sw;
                            }
                            if (steep > 20f) { float k = (steep - 20f) / 10f; for (int i = 0; i < n; i++) wgt[i] *= 1f - k; Add(R, k); }
                        }
                        float sum = 0f; for (int i = 0; i < n; i++) sum += wgt[i];
                        for (int i = 0; i < n; i++) map[z, x, i] = sum > 0 ? wgt[i] / sum : (i == G ? 1 : 0);
                    }
                td.SetAlphamaps(0, 0, map);
                Debug.Log($"[world] terrain layers: {n} ({string.Join(", ", have.Select(l => l.name))})");
            }
            Grass(w, td);
            var go = Terrain.CreateTerrainGameObject(td);
            go.name = "Terrain (edit with the terrain brushes)"; go.transform.SetParent(root.transform);
            var t = go.GetComponent<Terrain>();
            t.heightmapPixelError = 4; t.basemapDistance = 120f; t.drawInstanced = true;
            t.detailObjectDistance = 55f; t.detailObjectDensity = 1f;
            return t;
        }

        /// <summary>Terrain detail grass (instanced meshes, drawn only near the camera): thick in Gloamwood + village fields,
        /// thin in the mire and frost, none on roads, rock slopes or the dry Ashen Reach. Paint more with the terrain detail brush.</summary>
        /// <summary>Ground cover (Poly Haven, CC0): name, height (m), density per region
        /// [Village, Gloamwood, AshenReach, SunkenMire, Frostreach] in plants per 1 m cell.</summary>
        static readonly (string name, float h, float[] dens)[] GroundCover =
        {
            // thin grass blades vanish from the camera height: broad plants (ferns, nettles, sorrel) carry the look
            ("grass_medium_01", 0.6f, new[] { 1.0f, 0.5f, 0f, 0.8f, 0.1f }),
            ("grass_medium_02", 0.55f, new[] { 0.8f, 0.4f, 0.1f, 0.6f, 0.1f }),
            ("grass_bermuda_01", 0.35f, new[] { 0.6f, 0.2f, 0.1f, 0.3f, 0f }),
            ("fern_02", 0.9f,          new[] { 0.25f, 1.6f, 0f, 1.0f, 0f }),
            ("nettle_plant", 0.9f,     new[] { 0.3f, 0.6f, 0f, 0.8f, 0f }),
            ("weed_plant_02", 0.6f,    new[] { 0.35f, 0.3f, 0.4f, 0.6f, 0.05f }),
            ("shrub_sorrel_01", 0.45f, new[] { 0.4f, 0.9f, 0f, 0.4f, 0f }),
        };

        /// <summary>
        /// One mesh + one material, upright, in metres: terrain details draw only the raw mesh (no node scale / rotation),
        /// so an FBX with a Blender axis fix on its node would lie flat or be 100x too big. Saved in Generated/Details.
        /// </summary>
        static (GameObject prefab, float unit) BakedDetail(string name)
        {
            var (src, _) = Model(name); if (src == null) return (null, 1f);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
            inst.transform.position = Vector3.zero; inst.transform.rotation = Quaternion.identity; inst.transform.localScale = Vector3.one;
            var mfs = inst.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh != null).ToArray();
            if (mfs.Length == 0) { Object.DestroyImmediate(inst); return (null, 1f); }
            var lodGroup = inst.GetComponent<LODGroup>();
            if (lodGroup != null) { var l0 = lodGroup.GetLODs(); if (l0.Length > 0) { var keep = l0[0].renderers.Select(r => r.GetComponent<MeshFilter>()).Where(f => f != null).ToArray(); if (keep.Length > 0) mfs = keep; } }
            var mat = mfs[0].GetComponent<MeshRenderer>().sharedMaterial;
            var combine = mfs.Select(f => new CombineInstance { mesh = f.sharedMesh, transform = f.transform.localToWorldMatrix }).ToArray();
            var mesh = new Mesh { name = name + "_detail", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(combine, true, true);
            var b = mesh.bounds; var shift = new Vector3(-b.center.x, -b.min.y, -b.center.z);   // feet on the ground, centred
            var v = mesh.vertices; for (int i = 0; i < v.Length; i++) v[i] += shift; mesh.vertices = v; mesh.RecalculateBounds();
            Object.DestroyImmediate(inst);
            const string dir = "Assets/Game/Generated/Details";
            if (!AssetDatabase.IsValidFolder(dir)) { Directory.CreateDirectory(dir); AssetDatabase.Refresh(); }
            AssetDatabase.DeleteAsset($"{dir}/{name}_detail.asset"); AssetDatabase.CreateAsset(mesh, $"{dir}/{name}_detail.asset");
            var go = new GameObject(name + "_2k");   // name ends in _2k: counted as realistic by the game test
            go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{dir}/{name}.prefab"); Object.DestroyImmediate(go);
            return (prefab, Mathf.Max(0.01f, mesh.bounds.size.y));
        }

        /// <summary>Terrain detail plants (instanced, drawn only near the camera): realistic ground cover per region, thinned
        /// by noise into patches, none on roads or steep rock. Paint more with the terrain detail brush. Falls back to the
        /// low-poly grass if the Poly Haven plants are missing.</summary>
        static void Grass(WorldLayout w, TerrainData td)
        {
            var protos = new List<DetailPrototype>(); var dens = new List<float[]>();
            foreach (var (n, hgt, d) in GroundCover)
            {
                var (prefab, unit) = BakedDetail(n);   // detail meshes ignore node transforms: bake an upright, metre-sized copy
                if (prefab == null) continue;
                protos.Add(new DetailPrototype
                {
                    prototype = prefab, usePrototypeMesh = true, renderMode = DetailRenderMode.VertexLit, useInstancing = true,
                    minHeight = hgt * 0.7f / unit, maxHeight = hgt * 1.3f / unit, minWidth = hgt * 0.7f / unit, maxWidth = hgt * 1.3f / unit, noiseSpread = 0.4f
                });
                dens.Add(d);
            }
            if (protos.Count == 0)
            {
                foreach (var n in new[] { "Grass_Common_Tall", "Grass_Wispy_Tall", "Fern_1" })
                {
                    var (prefab, unit) = Model(n); if (prefab == null) continue;
                    protos.Add(new DetailPrototype { prototype = prefab, usePrototypeMesh = true, renderMode = DetailRenderMode.VertexLit, useInstancing = true, minHeight = 0.6f / unit, maxHeight = 1.1f / unit, minWidth = 0.6f / unit, maxWidth = 1.1f / unit, noiseSpread = 0.3f });
                    dens.Add(new[] { 2f, 3f, 0f, 1.2f, 0.2f });
                }
            }
            if (protos.Count == 0) { Debug.LogWarning("[game] no grass meshes found"); return; }
            Random.InitState(Seed);   // same plants every rebuild
            var vil = w.Village;
            td.SetDetailResolution(512, 32);
            td.detailPrototypes = protos.ToArray();
            int res = td.detailResolution;
            for (int k = 0; k < protos.Count; k++)
            {
                var layer = new int[res, res];
                for (int z = 0; z < res; z++)
                    for (int x = 0; x < res; x++)
                    {
                        float wx = (x + 0.5f) / res * w.Size, wz = (z + 0.5f) / res * w.Size;
                        if (w.IsRoad(wx, wz, 1.5f) || td.GetSteepness((x + 0.5f) / res, (z + 0.5f) / res) > 25f) continue;
                        if (Dist2(wx, wz, vil.X, vil.Z) < 24f * 24f) continue;   // the market square stays clear
                        float dd = dens[k][(int)w.RegionAt(wx, wz)] * 0.5f;   // Poly Haven plants are heavy: half the listed density
                        float n = Mathf.PerlinNoise(wx * 0.06f + k * 13f, wz * 0.06f + k * 5f);
                        float v = dd * Mathf.Clamp01(n * 1.8f - 0.45f);
                        layer[z, x] = Mathf.FloorToInt(v) + (Random.value < v - Mathf.Floor(v) ? 1 : 0);   // fractional density = chance
                    }
                td.SetDetailLayer(0, 0, k, layer);
            }
            Debug.Log($"[world] ground cover: {protos.Count} plant kinds");
        }

        static float Dist2(float ax, float az, float bx, float bz) => (ax - bx) * (ax - bx) + (az - bz) * (az - bz);

        const string TsDir = "Assets/ThirdParty/Store/terrain-asset-pack-terrain-sample/TerrainSampleAssets/Textures/Terrain";
        /// <summary>
        /// L1 (2026-12-03): Unity's Terrain Sample grounds (owner's store pack): photo-real colour + normal + mask map
        /// (metal/AO/height/smoothness), made for terrains. "ts:Grass_A" in the folder list picks one; else ambientCG.
        /// </summary>
        static TerrainLayer TsLayer(string name, float tile, string stem)
        {
            var col = $"{TsDir}/{stem}_BaseColor.tif"; if (AssetDatabase.LoadAssetAtPath<Texture2D>(col) == null) return null;
            string nor = $"{TsDir}/{stem}_Normal.tif", mask = $"{TsDir}/{stem}_MaskMap.tif";
            if (AssetImporter.GetAtPath(nor) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
            if (AssetImporter.GetAtPath(mask) is TextureImporter mi && mi.sRGBTexture) { mi.sRGBTexture = false; mi.SaveAndReimport(); }   // data, not colour
            var layer = new TerrainLayer { diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(col), tileSize = new Vector2(tile, tile), normalScale = 1f, smoothness = 0f };
            layer.normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(nor);
            var mt = AssetDatabase.LoadAssetAtPath<Texture2D>(mask); if (mt != null) layer.maskMapTexture = mt;
            var path = $"{Dir}/Layer_{name}.terrainlayer";
            AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(layer, path);
            TsLayers++;
            return layer;
        }
        public static int TsLayers;

        static TerrainLayer Layer(string name, float tile, params string[] folders)
        {
            foreach (var f in folders)
            {
                if (f.StartsWith("ts:")) { var l = TsLayer(name, tile, f.Substring(3)); if (l != null) return l; continue; }
                var dir = "Assets/ThirdParty/" + f;
                if (!AssetDatabase.IsValidFolder(dir)) continue;
                var files = Directory.GetFiles(dir, "*.jpg", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')).ToArray();
                var col = files.FirstOrDefault(p => p.EndsWith("_Color.jpg"));
                if (col == null) continue;
                var nor = files.FirstOrDefault(p => p.EndsWith("_NormalGL.jpg"));
                if (nor != null && AssetImporter.GetAtPath(nor) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
                var layer = new TerrainLayer { diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(col), tileSize = new Vector2(tile, tile) };
                if (nor != null) layer.normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(nor);
                var path = $"{Dir}/Layer_{name}.terrainlayer";
                AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(layer, path);
                return layer;
            }
            Debug.LogWarning("[game] no texture for terrain layer " + name);
            return null;
        }

        static Vector3 OnGround(Terrain t, float x, float z) { var p = new Vector3(x, 0f, z); p.y = t.SampleHeight(p) + t.transform.position.y; return p; }

        // ------------------------------------------------------------------ models
        /// <summary>Find a model by file name in ThirdParty; unit = its height in metres at scale 1 (measured once).</summary>
        public static int TentsPlaced;
        static (GameObject prefab, float unit) Model(string name)
        {
            if (Models.TryGetValue(name, out var m)) return m;
            GameObject prefab = null;
            foreach (var g in AssetDatabase.FindAssets(name + " t:Model", new[] { "Assets/ThirdParty" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                var fn = Path.GetFileNameWithoutExtension(p);   // Poly Haven files carry their resolution: rock_07_2k.fbx
                if (fn == name || fn == name + "_2k" || fn == name + "_1k" || fn == name + "_4k") { prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p); break; }
            }
            if (prefab == null && AssetDatabase.IsValidFolder("Assets/ThirdParty/Store"))   // owner's Asset Store packs ship prefabs (e.g. one tree per prefab, one bundle FBX)
                foreach (var g in AssetDatabase.FindAssets(name + " t:Prefab", new[] { "Assets/ThirdParty/Store" }))
                {
                    var p = AssetDatabase.GUIDToAssetPath(g);
                    if (Path.GetFileNameWithoutExtension(p) == name) { prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p); break; }
                }
            float unit = 1f;
            if (prefab != null)
            {
                var tmp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var rs = tmp.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); unit = Mathf.Max(0.01f, b.size.y); }
                Object.DestroyImmediate(tmp);
            }
            return Models[name] = (prefab, unit);
        }

        /// <summary>Place a model at a target height (m). Collider: "tree" trunk capsule, "box" from bounds, "" none.</summary>
        static GameObject Put(string model, Transform parent, Vector3 pos, float height, float yaw, string collider = "box")
        {
            var (prefab, unit) = Model(model);
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.localRotation;   // keep the import rotation (Blender kits: -90 X)
            go.transform.localScale = Vector3.one * (height / unit);
            go.isStatic = true;
            var src = AssetDatabase.GetAssetPath(prefab);
            if (src.Contains("megakit")) MonsterRigs.Retexture(go, Path.GetDirectoryName(src));   // MegaKit FBX materials come untextured
            if (collider == "tree") { var c = go.AddComponent<CapsuleCollider>(); c.radius = 0.35f * unit / height; c.height = unit * 0.6f; c.center = new Vector3(0f, unit * 0.3f, 0f); }
            else if (collider == "box")
            {
                var rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    var bc = go.AddComponent<BoxCollider>();
                    bc.center = go.transform.InverseTransformPoint(b.center);
                    var s = go.transform.lossyScale; bc.size = new Vector3(b.size.x / s.x, b.size.y / s.y, b.size.z / s.z);
                }
            }
            return go;
        }

        static readonly string[] Trees = { "CommonTree_1", "CommonTree_2", "CommonTree_3", "CommonTree_4", "CommonTree_5" };
        static readonly string[] Pines = { "Pine_1", "Pine_2", "Pine_3", "Pine_4", "Pine_5" };
        static readonly string[] Dead = { "DeadTree_1", "DeadTree_2", "DeadTree_3", "DeadTree_4", "DeadTree_5" };
        static readonly string[] Rocks = { "Rock_Medium_1", "Rock_Medium_2", "Rock_Medium_3" };
        static readonly string[] Bushes = { "Bush_Common", "Bush_Common_Flowers", "Fern_1", "Plant_1_Big", "Plant_7_Big" };

        // graphics pass G2: one realistic style (Poly Haven, CC0 photo-scanned). The low-poly sets above stay as fallback
        // when a pack is missing (e.g. a fresh PC before get-assets ran).
        // Budget: game models only (< ~8 MB per file). Poly Haven trees are film scans (pine_tree_01 = 633 MB, millions of
        // triangles: 22 fps), so living trees stay low-poly until game-ready realistic trees arrive (store wish list).
        static readonly string[] TreesReal = { "tree_small_02", "fir_sapling_medium", "tree_small_02" };   // L1: realistic living trees (Poly Haven, LOD + far cull); toy trees only as fallback
        static readonly string[] PinesReal = { "fir_sapling_medium", "fir_sapling", "pine_sapling_small" };
        static readonly string[] DeadReal = { "dead_tree_trunk", "dead_tree_trunk_02", "quiver_tree_01", "quiver_tree_02", "tree_stump_01", "tree_stump_02" };
        static readonly string[] RocksReal = { "rock_moss_set_01", "rock_moss_set_02", "rock_07", "rock_09", "boulder_01", "namaqualand_rocks_01", "stone_01" };
        static readonly string[] BushesReal = { "shrub_01", "shrub_02", "shrub_03", "shrub_04", "fern_02", "wild_rooibos_bush", "grass_medium_01", "nettle_plant", "weed_plant_02", "shrub_sorrel_01", "dry_branches_medium_01" };
        static readonly string[] SnowPines = { "Snow04", "Snow06", "Snow07", "Snow08" }, RedPines = { "AutumnRed02", "AutumnRed05", "AutumnRed06" }, DarkFirs = { "Summer03", "Summer05", "Summer01" };
        static readonly Dictionary<string[], string[]> _real = new Dictionary<string[], string[]>();
        /// <summary>The realistic names that really exist in the project, else the fallback set.</summary>
        static string[] Real(string[] real, string[] fallback)
        {
            if (_real.TryGetValue(real, out var have)) return have;
            var ok = real.Where(n => Model(n).prefab != null).ToArray();
            Debug.Log($"[world] realistic set {real[0]}..: {ok.Length}/{real.Length} found" + (ok.Length == 0 ? " -> low-poly fallback" : ""));
            return _real[real] = ok.Length > 0 ? ok : fallback;
        }

        /// <summary>Far props fade out (cull below 1.2% of the screen): the fog hides them anyway and a big world stays fast.</summary>
        static void CullFar(GameObject go, float screen = 0.012f)
        {
            var rs = go.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return;
            var lod = go.GetComponent<LODGroup>();
            if (lod != null)   // model ships its own LODs (Poly Haven trees): only make the last one cull at 'screen'
            {
                var lods = lod.GetLODs();
                if (lods.Length > 0 && lods[lods.Length - 1].screenRelativeTransitionHeight < screen && (lods.Length == 1 || lods[lods.Length - 2].screenRelativeTransitionHeight > screen)) { lods[lods.Length - 1].screenRelativeTransitionHeight = screen; lod.SetLODs(lods); }
                return;
            }
            lod = go.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(screen, rs) }); lod.RecalculateBounds();
        }

        /// <summary>
        /// L1: the Poly Haven trees are photo scans (15-72 MB models). Unity 6.3 builds a mesh LOD chain on import
        /// (ModelImporter.generateMeshLods): far trees draw a fraction of the triangles. Only these models are reimported.
        /// </summary>
        static void TreeLods()
        {
            foreach (var n in TreesReal.Concat(PinesReal).Distinct())
            {
                var pf = Model(n).prefab; if (pf == null) continue;
                if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(pf)) is ModelImporter mi && !mi.generateMeshLods)
                { mi.generateMeshLods = true; mi.SaveAndReimport(); Debug.Log("[world] mesh LODs generated for " + n); }
            }
        }

        static int Scatter(WorldLayout w, Transform parent, Terrain t)
        {
            TreeLods();
            var groups = new Dictionary<Region, Transform>();
            int n = 0; int i = 0;
            foreach (var s in w.Props)
            {
                var reg = w.RegionAt(s.X, s.Z);
                if (!groups.TryGetValue(reg, out var g)) { g = new GameObject(reg.ToString()).transform; g.SetParent(parent); groups[reg] = g; }
                var pos = OnGround(t, s.X, s.Z);
                string[] set; float h; string col;
                switch (s.Kind)
                {
                    case 0: set = reg == Region.Frostreach || (reg == Region.Gloamwood && i % 3 == 0) ? Real(PinesReal, Pines) : reg == Region.AshenReach ? Real(DeadReal, Dead) : Real(TreesReal, Trees);
                        // owner's 51 Low Poly Trees (2026-12-03): every second tree is a regional kind (snowy pines, blood-red pines, dark firs)
                        if (false && i % 2 == 0) { var rt = Real(reg == Region.Frostreach ? SnowPines : reg == Region.AshenReach ? RedPines : reg == Region.Gloamwood ? DarkFirs : DarkFirs, set); if (rt != set) set = rt; }
                        h = 9f * s.Scale; col = "tree"; break;
                    case 1: set = Real(RocksReal, Rocks); h = 1.4f * s.Scale; col = "box"; break;
                    case 2: set = Real(BushesReal, Bushes); h = 1.0f * s.Scale; col = ""; break;
                    default: set = Real(DeadReal, Dead); h = 5f * s.Scale; col = "tree"; break;
                }
                var placed = Put(set[i++ % set.Length], g, pos, h, s.Yaw, col);
                if (placed != null)
                {
                    n++; CullFar(placed, s.Kind == 2 ? 0.03f : 0.018f);
                    if (s.Kind == 2 || (s.Kind == 1 && s.Scale < 1f))   // bushes + small rocks: no shadow (cheap; their shadow is barely seen)
                        foreach (var r in placed.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            return n;
        }

        // ------------------------------------------------------------------ places
        static void Village(WorldLayout w, Place p, Vector3 c, Transform parent, Terrain t)
        {
            var v = new GameObject("Village " + p.Name).transform; v.SetParent(parent); v.position = c;
            new GameObject("PlayerStart").AddComponent<PlayerStart>().transform.position = c + new Vector3(4f, 0f, -6f);
            var well = Put("Well", v, c, 3f, 0f);
            var mats = (wall: TexMat("HouseWall", 3f, "ambientcg-Bricks106A", "ambientcg-Bricks105") ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Resources/Materials/Wall.mat"),
                        wood: TexMat("HouseRoof", 2f, "ambientcg-Planks037A", "ambientcg-Planks040") ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Resources/Materials/Wood.mat"));
            if (well != null && mats.wall != null) foreach (var r in well.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mats.wall;   // stone, not toy green
            // market square + village life (Kenney fantasy town kit, CC0)
            StoneFountain(v, OnGround(t, c.x + 9f, c.z + 7f));
            MarketSquare(w, c, v, t);
            // market: realistic tables with goods (Poly Haven); the Kenney stalls / carts / banners were toy-like next to them
            bool real = Model("wooden_picnic_table").prefab != null;
            string[] stalls = { "stall-red", "stall-green", "stall" };
            for (int i = 0; i < 3; i++)
            {
                float a = (200f + i * 35f) * Mathf.Deg2Rad; var sp = OnGround(t, c.x + Mathf.Cos(a) * 14f, c.z + Mathf.Sin(a) * 14f);
                if (w.IsRoad(sp.x, sp.z, 2f)) continue;
                float yaw = -a * Mathf.Rad2Deg + 90f;
                if (!real) { Put(stalls[i], v, sp, 2.6f, yaw); Put("stall-bench", v, sp + new Vector3(1.6f, 0f, 0f), 0.6f, 0f); continue; }
                Put("wooden_picnic_table", v, sp, 0.8f, yaw);
                var side = Quaternion.Euler(0, yaw, 0) * Vector3.right;
                Put(i % 2 == 0 ? "wooden_crate_01" : "wooden_crate_02", v, OnGround(t, sp.x + side.x * 1.8f, sp.z + side.z * 1.8f), 0.7f, yaw + 15f);
                Put("Barrel_01", v, OnGround(t, sp.x - side.x * 1.7f, sp.z - side.z * 1.7f), 1.0f, i * 40f);
                Put("wooden_bucket_01", v, OnGround(t, sp.x - side.x * 1.7f + 0.7f, sp.z - side.z * 1.7f + 0.5f), 0.35f, i * 70f, "none");
            }
            if (!real) for (int i = 0; i < 2; i++) { var cp = OnGround(t, c.x - 12f + i * 25f, c.z + 15f - i * 30f); if (!w.IsRoad(cp.x, cp.z, 2f)) Put(i == 0 ? "cart" : "cart-high", v, cp, 1.7f, 30f + i * 70f); }
            for (int i = 0; i < 8; i++)
            {
                float a = (i * 45f + 22f) * Mathf.Deg2Rad; var lp = OnGround(t, c.x + Mathf.Cos(a) * 18f, c.z + Mathf.Sin(a) * 18f);
                VillageMats();
                if (_timber != null && Model("wooden_lantern_01").prefab != null)   // timber post + realistic lantern (Poly Haven)
                {
                    var post = new GameObject("Lantern post").transform; post.SetParent(v); post.position = lp;
                    Block(post, "Post", new Vector3(0, 1.3f, 0), new Vector3(0.18f, 2.6f, 0.18f), _timber);
                    Block(post, "Arm", new Vector3(0.35f, 2.5f, 0), new Vector3(0.7f, 0.12f, 0.12f), _timber);
                    Put("wooden_lantern_01", post, lp + new Vector3(0.62f, 1.95f, 0f), 0.5f, 0f, "none");
                    var pc = post.gameObject.AddComponent<CapsuleCollider>(); pc.radius = 0.15f; pc.height = 2.6f; pc.center = new Vector3(0, 1.3f, 0);
                    foreach (var bc in post.GetComponentsInChildren<BoxCollider>()) Object.DestroyImmediate(bc);
                    Lamp(v, lp + new Vector3(0.62f, 2.15f, 0f), 8f);
                }
                else { Put("lantern", v, lp, 2.6f, 0f); Lamp(v, lp + Vector3.up * 2.4f, 8f); }
                if (i % 2 == 0 && Model("wooden_picnic_table").prefab == null) Put(i % 4 == 0 ? "banner-red" : "banner-green", v, lp + new Vector3(0.8f, 0f, 0.8f), 3.2f, i * 45f);
            }
            // L1: the toy Kenney windmill and watchtowers are gone (style: dark realistic)
            // houses around the square, off the roads (placeholders: swap for kit buildings in the editor)
            // 2026-12-03: the old single ring (20/27 m, 16 spots) found only 2 spots off the roads/plaza; now 3 rings x 24
            // directions, 12 m between houses, up to 12 houses
            int built = 0; var placed = new List<Vector2>();
            for (int i = 0; i < 72 && built < 12; i++)
            {
                float r = 24f + (i / 24) * 10f, a = ((i % 24) * 15f + (i / 24) * 7.5f) * Mathf.Deg2Rad;
                float x = c.x + Mathf.Cos(a) * r, z = c.z + Mathf.Sin(a) * r;
                if (w.IsRoad(x, z, 4f) || placed.Exists(q => (q - new Vector2(x, z)).sqrMagnitude < 12f * 12f)) continue;
                if (Mathf.Abs(t.SampleHeight(new Vector3(x - 4f, 0, z)) - t.SampleHeight(new Vector3(x + 4f, 0, z))) > 1.5f) continue;   // no houses on slopes
                placed.Add(new Vector2(x, z));
                var pos = OnGround(t, x, z);
                var hrot = Quaternion.LookRotation(new Vector3(c.x - x, 0f, c.z - z));
                VillageMats();
                bool mega = MegaKit.House(v, pos, hrot, built, _window, _footing);   // owner's MegaKit (2026-12-03), else the block houses
                if (mega || TimberHouse(v, pos, hrot, built))   // life by the door: barrels, a bucket, crates, a ladder (Poly Haven)
                {
                    var fwd = hrot * Vector3.forward; var rgt = hrot * Vector3.right; float hd = mega ? MegaKit.LastHalfDepth : 3.4f + (built % 2) * 0.5f;
                    if (mega && MegaKit.LastHalfWidth > 2.5f) rgt *= MegaKit.LastHalfWidth / 3.5f;
                    var door = pos + fwd * (hd + 0.6f);
                    Put("wooden_barrels_01", v, OnGround(t, door.x + rgt.x * 2.3f, door.z + rgt.z * 2.3f), 1.0f, built * 33f);
                    Put(built % 2 == 0 ? "wooden_crate_02" : "old_military_crate", v, OnGround(t, door.x - rgt.x * 2.6f, door.z - rgt.z * 2.6f), 0.6f, built * 21f);
                    if (built % 3 == 0) Put("wooden_bucket_02", v, OnGround(t, door.x - rgt.x * 1.8f + fwd.x * 0.4f, door.z - rgt.z * 1.8f + fwd.z * 0.4f), 0.35f, 0f, "none");
                    if (built % 3 == 1) Put("wooden_ladder", v, OnGround(t, pos.x + rgt.x * 4.4f, pos.z + rgt.z * 4.4f), 3.2f, Quaternion.LookRotation(rgt).eulerAngles.y, "none");
                }
                else if (!KenneyHouse(v, pos, hrot, 3 + built % 2, 2 + (built / 2) % 2, mats.wood, built)) House(v, pos, hrot, mats.wall, mats.wood, built);
                built++;
            }
            foreach (var corner in new[] { new Vector3(-30, 0, -30), new Vector3(30, 0, -30), new Vector3(-30, 0, 30), new Vector3(30, 0, 30) })
            { }   // L1: watchtowers removed (toy style)
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad; var lp = OnGround(t, c.x + Mathf.Cos(a) * 12f, c.z + Mathf.Sin(a) * 12f);
                Lamp(v, lp + Vector3.up * 1.6f, 9f, true);   // a bonfire on the ground (fire-basket model removed: its colour texture does not import, it showed toy-green)
            }
            Npc(v, OnGround(t, c.x + 3f, c.z + 3f), "elder", "Elder Maren", "elder", "Thornwick has stood three hundred winters. I fear it will not see a fourth.");
            Npc(v, OnGround(t, c.x - 9f, c.z + 6f), "captain", "Captain Hale", "captain", "Keep your blade close. The roads are not ours anymore.");
            Npc(v, OnGround(t, c.x + 10f, c.z - 7f), "healer", "Sister Ilse", "healer", "Bleeding? Sit. Breathe. Drink this.");
            Npc(v, OnGround(t, c.x - 8f, c.z - 9f), "smith", "Garran the Smith", "smith", "Steel's steel. Bring me junk, I'll pay in coin.");
            Put("Anvil", v, OnGround(t, c.x - 7f, c.z - 11f), 0.9f, 30f);
        }

        /// <summary>URP Lit material with an ambientCG colour + normal map, saved next to the world (owner can edit it).</summary>
        static Material TexMat(string name, float tiling, params string[] folders)
        {
            foreach (var f in folders)
            {
                var dir = "Assets/ThirdParty/" + f;
                if (!AssetDatabase.IsValidFolder(dir)) continue;
                var files = Directory.GetFiles(dir, "*.jpg", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')).ToArray();
                var col = files.FirstOrDefault(p => p.EndsWith("_Color.jpg")); if (col == null) continue;
                var nor = files.FirstOrDefault(p => p.EndsWith("_NormalGL.jpg"));
                if (nor != null && AssetImporter.GetAtPath(nor) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(col)); m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
                if (nor != null) { m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(nor)); m.EnableKeyword("_NORMALMAP"); }
                m.SetFloat("_Smoothness", 0.1f);
                var path = $"{Dir}/{name}.mat"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(m, path);
                return m;
            }
            return null;
        }

        /// <summary>
        /// A house from Kenney wall pieces: cx x cz cells, door in the middle of the front, shuttered windows, plain walls,
        /// plank roof. Pieces are measured (width, height, which side is thin) so the kit's units never matter.
        /// Falls back to the block house if the kit is missing.
        /// </summary>
        static bool KenneyHouse(Transform parent, Vector3 pos, Quaternion rot, int cx, int cz, Material roof, int seed)
        {
            var (wall, _) = Model("wall-wood"); if (wall == null) (wall, _) = Model("wall");
            if (wall == null) return false;
            var probe = (GameObject)PrefabUtility.InstantiatePrefab(wall);
            var rs0 = probe.GetComponentsInChildren<Renderer>(); var b0 = rs0[0].bounds; foreach (var r in rs0) b0.Encapsulate(r.bounds);
            Object.DestroyImmediate(probe);
            bool thinZ = b0.size.z < b0.size.x;
            float width = thinZ ? b0.size.x : b0.size.z, cell = 2.4f, k = cell / Mathf.Max(0.01f, width), height = b0.size.y * k;
            var h = new GameObject("House " + seed).transform; h.SetParent(parent); h.position = pos; h.rotation = rot;
            // sides: (normal, along, count)
            var sides = new[] { (Vector3.forward, Vector3.right, cx), (Vector3.back, Vector3.right, cx), (Vector3.right, Vector3.forward, cz), (Vector3.left, Vector3.forward, cz) };
            for (int s = 0; s < 4; s++)
            {
                var (n, along, count) = sides[s];
                float half = (s < 2 ? cz : cx) * cell * 0.5f;
                for (int i = 0; i < count; i++)
                {
                    string piece = s == 0 && i == count / 2 ? "wall-wood-door" : (i + seed + s) % 2 == 0 ? "wall-wood-window-shutters" : "wall-wood";
                    var (pf, _) = Model(piece); if (pf == null) pf = wall;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, h);
                    go.transform.localScale = Vector3.one * k;
                    float yaw = Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg + (thinZ ? 0f : 90f);
                    go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    var localCenter = n * half + along * ((i - (count - 1) * 0.5f) * cell) + Vector3.up * height * 0.5f;
                    var rs = go.GetComponentsInChildren<Renderer>(); var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
                    go.transform.position += h.TransformPoint(localCenter) - bb.center;
                    go.isStatic = true;
                }
            }
            for (int s = -1; s <= 1; s += 2)   // plank roof over the footprint
            {
                var r = GameObject.CreatePrimitive(PrimitiveType.Cube); r.name = "Roof"; r.transform.SetParent(h, false);
                float d = cz * cell;
                r.transform.localPosition = new Vector3(0f, height + d * 0.17f, s * d * 0.25f); r.transform.localRotation = Quaternion.Euler(s * 35f, 0f, 0f);
                r.transform.localScale = new Vector3(cx * cell + 0.8f, 0.25f, d * 0.64f); r.GetComponent<Renderer>().sharedMaterial = roof;
                Object.DestroyImmediate(r.GetComponent<Collider>()); r.isStatic = true;
            }
            var col = h.gameObject.AddComponent<BoxCollider>(); col.size = new Vector3(cx * cell, height, cz * cell); col.center = new Vector3(0f, height * 0.5f, 0f);
            return true;
        }

        // ------------------------------------------------------------------ G7: half-timbered houses from textured blocks
        // Kenney models map each face onto one atlas pixel (no real texture possible); cubes have real UVs, so the village
        // houses are built here: stone footing, plaster walls, dark timber frame + braces, glowing windows, tiled roof, chimney.
        static Material _plaster, _timber, _tiles, _footing, _window;
        static void VillageMats()
        {
            if (_plaster != null) return;
            _plaster = TexMat("Plaster", 1f, "ambientcg-Plaster003", "ambientcg-PaintedPlaster004"); if (_plaster != null) _plaster.SetColor("_BaseColor", new Color(0.78f, 0.76f, 0.72f));
            _timber = TexMat("Timber", 1f, "ambientcg-Wood066", "ambientcg-Planks038"); if (_timber != null) _timber.SetColor("_BaseColor", new Color(0.42f, 0.32f, 0.24f));
            _tiles = TexMat("RoofTiles", 3f, "ambientcg-RoofingTiles013A", "ambientcg-RoofingTiles006", "ambientcg-Planks037A");
            _footing = TexMat("Footing", 2f, "ambientcg-PavingStones126A", "ambientcg-Bricks105", "ambientcg-Rock051"); if (_footing != null) _footing.SetColor("_BaseColor", new Color(0.55f, 0.53f, 0.5f));   // L1: the light paving glared under the brighter sun
            _window = new Material(Shader.Find("Universal Render Pipeline/Lit")); _window.SetColor("_BaseColor", new Color(0.12f, 0.08f, 0.05f));
            _window.EnableKeyword("_EMISSION"); _window.SetColor("_EmissionColor", new Color(1f, 0.55f, 0.2f) * 2.2f); _window.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            AssetDatabase.DeleteAsset($"{Dir}/WindowGlow.mat"); AssetDatabase.CreateAsset(_window, $"{Dir}/WindowGlow.mat");
            foreach (var m in new[] { _plaster, _timber, _tiles, _footing }) if (m != null) EditorUtility.SetDirty(m);
        }

        static GameObject Block(Transform h, string name, Vector3 c, Vector3 size, Material m, Vector3 euler = default)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube); b.name = name; b.transform.SetParent(h, false);
            b.transform.localPosition = c; b.transform.localRotation = Quaternion.Euler(euler); b.transform.localScale = size;
            b.GetComponent<Renderer>().sharedMaterial = m; b.isStatic = true;
            return b;
        }

        /// <summary>Triangle prism for the gable ends (UVs from the local position so plaster tiles 1 per 3 m).</summary>
        static Mesh _gable;
        static Mesh Gable()
        {
            if (_gable != null) return _gable;
            var v = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(0, 1, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(0, 1, 0.5f) };
            var m = new Mesh { name = "Gable", vertices = v, triangles = new[] { 0, 2, 1, 3, 4, 5 }, uv = v.Select(p => new Vector2(p.x + 0.5f, p.y)).ToArray() };
            m.RecalculateNormals(); m.RecalculateBounds();
            AssetDatabase.DeleteAsset($"{Dir}/Gable.asset"); AssetDatabase.CreateAsset(m, $"{Dir}/Gable.asset");
            return _gable = m;
        }

        static bool TimberHouse(Transform parent, Vector3 pos, Quaternion rot, int i)
        {
            VillageMats(); if (_plaster == null || _timber == null || _tiles == null) return false;
            var h = new GameObject("House " + i).transform; h.SetParent(parent); h.position = pos; h.rotation = rot;
            float w = 7f + (i % 3) * 1.2f, d = 5.5f + (i % 2) * 1f, wallH = 3.1f + (i % 2) * 0.6f, foot = 0.6f;
            const float tb = 0.22f, out_ = 0.06f;   // timber thickness, how far it stands out of the plaster
            Block(h, "Footing", new Vector3(0, foot * 0.5f - 0.2f, 0), new Vector3(w + 0.3f, foot + 0.4f, d + 0.3f), _footing ?? _timber);
            float y0 = foot, yc = y0 + wallH * 0.5f;
            Block(h, "Walls", new Vector3(0, yc, 0), new Vector3(w, wallH, d), _plaster);
            // frame: corner posts, sill + top + mid rails on all four sides, braces on the long sides
            foreach (var sx in new[] { -1, 1 }) foreach (var sz in new[] { -1, 1 })
                Block(h, "Post", new Vector3(sx * (w * 0.5f), yc, sz * (d * 0.5f)), new Vector3(tb + out_, wallH, tb + out_), _timber);
            foreach (var yy in new[] { y0 + 0.1f, y0 + wallH * 0.55f, y0 + wallH - 0.1f })
            {
                Block(h, "Rail", new Vector3(0, yy, d * 0.5f + out_ * 0.5f), new Vector3(w, tb, tb), _timber);
                Block(h, "Rail", new Vector3(0, yy, -d * 0.5f - out_ * 0.5f), new Vector3(w, tb, tb), _timber);
                Block(h, "Rail", new Vector3(w * 0.5f + out_ * 0.5f, yy, 0), new Vector3(tb, tb, d), _timber);
                Block(h, "Rail", new Vector3(-w * 0.5f - out_ * 0.5f, yy, 0), new Vector3(tb, tb, d), _timber);
            }
            float braceLen = Mathf.Sqrt(1.6f * 1.6f + wallH * 0.55f * wallH * 0.55f), braceAng = Mathf.Atan2(wallH * 0.55f, 1.6f) * Mathf.Rad2Deg;
            foreach (var sz in new[] { -1, 1 }) foreach (var sx in new[] { -1, 1 })
                Block(h, "Brace", new Vector3(sx * (w * 0.5f - 0.9f), y0 + wallH * 0.28f, sz * (d * 0.5f + out_ * 0.5f)), new Vector3(braceLen, tb * 0.8f, tb * 0.8f), _timber, new Vector3(0, 0, sx * braceAng));
            // door (front = +Z towards the square) and glowing windows
            Block(h, "Door", new Vector3(0.4f, y0 + 1.05f, d * 0.5f + out_), new Vector3(1.1f, 2.1f, 0.12f), _timber);
            foreach (var wx in new[] { -w * 0.3f, w * 0.3f + 0.5f })
            {
                Block(h, "Window", new Vector3(wx, y0 + wallH * 0.72f, d * 0.5f + out_ * 0.6f), new Vector3(0.8f, 0.75f, 0.06f), _window);
                Block(h, "Sill", new Vector3(wx, y0 + wallH * 0.72f - 0.42f, d * 0.5f + out_), new Vector3(1.0f, 0.1f, 0.18f), _timber);
            }
            Block(h, "Window", new Vector3(0, y0 + wallH * 0.72f, -d * 0.5f - out_ * 0.6f), new Vector3(0.8f, 0.75f, 0.06f), _window);
            // roof: gable ends + two tiled slabs + ridge beam + stone chimney
            float roofH = d * 0.55f, yr = y0 + wallH;
            foreach (var sx in new[] { -1, 1 })
            {
                var g = new GameObject("Gable"); g.transform.SetParent(h, false); g.transform.localPosition = new Vector3(sx * w * 0.5f, yr, 0);
                g.transform.localRotation = Quaternion.Euler(0, 90, 0); g.transform.localScale = new Vector3(d, roofH, 0.2f);
                g.AddComponent<MeshFilter>().sharedMesh = Gable(); g.AddComponent<MeshRenderer>().sharedMaterial = _plaster; g.isStatic = true;
            }
            float slope = Mathf.Atan2(roofH, d * 0.5f) * Mathf.Rad2Deg, slab = Mathf.Sqrt(roofH * roofH + d * d * 0.25f) + 0.5f;
            foreach (var sz in new[] { -1, 1 })
                Block(h, "Roof", new Vector3(0, yr + roofH * 0.5f + 0.12f, sz * d * 0.25f), new Vector3(w + 0.8f, 0.18f, slab), _tiles, new Vector3(sz * slope, 0, 0));
            Block(h, "Ridge", new Vector3(0, yr + roofH + 0.12f, 0), new Vector3(w + 0.9f, 0.22f, 0.3f), _timber);
            Block(h, "Chimney", new Vector3(w * 0.28f, yr + roofH * 0.75f, -d * 0.18f), new Vector3(0.7f, roofH + 0.8f, 0.7f), _footing ?? _plaster);
            var col = h.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0, y0 + wallH * 0.5f, 0); col.size = new Vector3(w, wallH + foot, d);
            foreach (Transform c in h) { var bc = c.GetComponent<BoxCollider>(); if (bc != null) Object.DestroyImmediate(bc); }
            return true;
        }

        /// <summary>Round stone fountain from textured cylinders (real UVs) with dark water.</summary>
        static void StoneFountain(Transform parent, Vector3 pos)
        {
            VillageMats(); if (_footing == null) { Put("fountain-round", parent, pos, 0.8f, 0f); return; }
            var f = new GameObject("Fountain").transform; f.SetParent(parent); f.position = pos;
            GameObject Cyl(string n, Vector3 c, Vector3 sz, Material m) { var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); g.name = n; g.transform.SetParent(f, false); g.transform.localPosition = c; g.transform.localScale = sz; g.GetComponent<Renderer>().sharedMaterial = m; g.isStatic = true; return g; }
            Cyl("Basin", new Vector3(0, 0.35f, 0), new Vector3(4.2f, 0.35f, 4.2f), _footing);
            var water = new Material(Shader.Find("Universal Render Pipeline/Lit")); water.SetColor("_BaseColor", new Color(0.05f, 0.08f, 0.09f)); water.SetFloat("_Smoothness", 0.95f);
            AssetDatabase.DeleteAsset($"{Dir}/Water.mat"); AssetDatabase.CreateAsset(water, $"{Dir}/Water.mat");
            var wtr = Cyl("Water", new Vector3(0, 0.71f, 0), new Vector3(3.6f, 0.02f, 3.6f), water);   // just above the solid basin top: a dark pool inside a stone rim Object.DestroyImmediate(wtr.GetComponent<Collider>());
            Cyl("Pillar", new Vector3(0, 1.2f, 0), new Vector3(0.6f, 1.0f, 0.6f), _footing);
            Cyl("Bowl", new Vector3(0, 2.1f, 0), new Vector3(1.6f, 0.12f, 1.6f), _footing);
        }

        static void House(Transform parent, Vector3 pos, Quaternion rot, Material wall, Material roof, int i)
        {
            var h = new GameObject("House " + i).transform; h.SetParent(parent); h.position = pos; h.rotation = rot;
            float w = 6f + i % 3, d = 5f + i % 2;
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube); body.name = "Walls"; body.transform.SetParent(h, false);
            body.transform.localPosition = new Vector3(0, 1.6f, 0); body.transform.localScale = new Vector3(w, 3.2f, d); body.GetComponent<Renderer>().sharedMaterial = wall;
            for (int s = -1; s <= 1; s += 2)
            {
                var r = GameObject.CreatePrimitive(PrimitiveType.Cube); r.name = "Roof"; r.transform.SetParent(h, false);
                r.transform.localPosition = new Vector3(0, 4.0f, s * d * 0.25f); r.transform.localRotation = Quaternion.Euler(s * 35f, 0, 0);
                r.transform.localScale = new Vector3(w + 0.6f, 0.25f, d * 0.62f); r.GetComponent<Renderer>().sharedMaterial = roof;
            }
            foreach (Transform c in h) c.gameObject.isStatic = true;
        }

        /// <summary>Warm point light that flickers (Flame); fire = also draw flames + sparks at its foot ('height' below it).</summary>
        static void Lamp(Transform parent, Vector3 pos, float range, bool fire = false, float height = 1.6f)
        {
            var l = new GameObject(fire ? "Fire" : "Torch light").AddComponent<Light>(); l.transform.SetParent(parent); l.transform.position = pos;
            l.type = LightType.Point; l.range = range; l.intensity = 2.5f; l.color = new Color(1f, 0.6f, 0.3f); l.shadows = LightShadows.None;
            var f = l.gameObject.AddComponent<Flame>(); f.Intensity = fire ? 3.2f : 2.2f; f.ShowFire = fire; f.FireHeight = height;
        }

        static void Npc(Transform parent, Vector3 pos, string id, string name, string role, string idle)
        {
            var n = new GameObject(name).AddComponent<Npc>(); n.transform.SetParent(parent); n.transform.position = pos;
            n.Id = id; n.DisplayName = name; n.Role = role; n.Idle = idle;
        }

        static readonly string[] CampProps = { "Barrel", "Crate_Wooden", "Banner_1", "Cauldron", "Barrel_Holder", "Bag", "Crate_Metal" };
        static readonly string[] CampPropsReal = { "wooden_crate_01", "wooden_barrels_01", "Barrel_01", "old_military_crate", "wooden_bucket_01", "wooden_crate_02", "Barrel_02", "wooden_military_crate" };
        /// <summary>
        /// L1 (2026-12-03): the square was an empty gravel plain. Now a market: 4 stalls (timber posts, canvas roof, a counter
        /// with goods), MegaKit wagons, piles of crates and barrels, benches. All realistic props (Poly Haven / MegaKit).
        /// </summary>
        public static int MarketProps;
        static void MarketSquare(WorldLayout w, Vector3 c, Transform v, Terrain t)
        {
            VillageMats(); if (_timber == null) return;
            if (_canvas == null) { var probe = new GameObject("probe"); Canvas(probe); Object.DestroyImmediate(probe); }
            var m = new GameObject("Market").transform; m.SetParent(v); m.position = c;
            string[] goods = { "ceramic_pot", "jug_01", "brass_pot_01", "CheeseBox_01", "wooden_bucket_01", "sweet_potato", "metal_jug", "brass_vase_02" };
            int gi = 0;
            for (int s = 0; s < 4; s++)
            {
                float a = (200f + s * 38f) * Mathf.Deg2Rad, r = 14f;
                var p = OnGround(t, c.x + Mathf.Cos(a) * r, c.z + Mathf.Sin(a) * r);
                var stall = new GameObject("Stall " + s).transform; stall.SetParent(m); stall.position = p;
                stall.rotation = Quaternion.LookRotation(new Vector3(c.x - p.x, 0f, c.z - p.z));   // counter faces the fountain
                foreach (var sx in new[] { -1.4f, 1.4f }) foreach (var sz in new[] { -0.9f, 0.9f })
                    Block(stall, "Post", new Vector3(sx, sz > 0 ? 1.15f : 1.35f, sz), new Vector3(0.14f, sz > 0 ? 2.3f : 2.7f, 0.14f), _timber);
                var roof = Block(stall, "Canvas", new Vector3(0, 2.45f, 0), new Vector3(3.3f, 0.06f, 2.3f), _canvas, new Vector3(-10f, 0, 0));
                Block(stall, "Counter", new Vector3(0, 0.85f, 0.75f), new Vector3(2.9f, 0.1f, 0.7f), _timber);
                Block(stall, "CounterFront", new Vector3(0, 0.42f, 1.08f), new Vector3(2.9f, 0.8f, 0.06f), _timber);
                for (int k = 0; k < 3; k++)
                {
                    var gp = stall.TransformPoint(new Vector3(-0.9f + k * 0.9f, 0.9f, 0.75f));
                    if (Put(goods[gi++ % goods.Length], stall, gp, 0.32f, k * 47f, "none") != null) MarketProps++;
                }
                var side = stall.TransformPoint(new Vector3(2.1f, 0f, 0.2f));
                if (Put(s % 2 == 0 ? "wooden_barrels_01" : "wine_barrel_01", stall, OnGround(t, side.x, side.z), 1.0f, s * 30f) != null) MarketProps++;
                var back = stall.TransformPoint(new Vector3(-1.9f, 0f, -0.6f));
                if (Put(s % 2 == 0 ? "wooden_crate_01" : "wooden_crate_02", stall, OnGround(t, back.x, back.z), 0.7f, s * 17f) != null) MarketProps++;
                foreach (var col in stall.GetComponentsInChildren<BoxCollider>()) Object.DestroyImmediate(col);
                var bc = stall.gameObject.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 1.2f, 0.2f); bc.size = new Vector3(3.2f, 2.4f, 2.2f);
                roof.isStatic = true;
            }
            // wagons and piles of goods on the other side of the square
            (float ang, float rad, string what, float h)[] spots =
            {
                (35f, 12f, "Prop_Wagon", 1.6f), (95f, 15f, "Prop_Wagon", 1.6f), (60f, 16f, "old_military_crate", 0.6f), (130f, 13f, "wooden_crate_01", 0.7f),
                (140f, 13.6f, "wooden_crate_02", 0.7f), (150f, 15f, "Barrel_01", 1.0f), (320f, 12f, "painted_wooden_bench", 0.9f), (340f, 12.5f, "painted_wooden_bench", 0.9f),
                (300f, 15f, "wooden_barrels_01", 1.0f), (10f, 16f, "wooden_crate_02", 0.7f), (172f, 9f, "wooden_bucket_02", 0.35f), (260f, 9.5f, "wooden_crate_01", 0.6f),
            };
            foreach (var sp in spots)
            {
                float a = sp.ang * Mathf.Deg2Rad; var p = OnGround(t, c.x + Mathf.Cos(a) * sp.rad, c.z + Mathf.Sin(a) * sp.rad);
                if (Put(sp.what, m, p, sp.h, sp.ang * 1.7f) != null) MarketProps++;
            }
            Debug.Log($"[world] market square: 4 stalls, {MarketProps} props");
        }

        static Material _canvas;
        /// <summary>Kenney tents are bright toy red: give them a worn dark canvas (ambientCG fabric if present, else a dull brown).</summary>
        static void Canvas(GameObject tent)
        {
            if (_canvas == null)
            {
                _canvas = TexMat("TentCanvas", 1.5f, "ambientcg-Fabric004", "ambientcg-Fabric026", "ambientcg-Fabric030") ?? new Material(Shader.Find("Universal Render Pipeline/Lit"));
                _canvas.SetColor("_BaseColor", new Color(0.42f, 0.36f, 0.28f));
                if (!AssetDatabase.Contains(_canvas)) AssetDatabase.CreateAsset(_canvas, "Assets/Game/Generated/TentCanvas.mat");
            }
            foreach (var r in tent.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int k = 0; k < mats.Length; k++) if (mats[k] != null && !mats[k].name.ToLower().Contains("wood")) mats[k] = _canvas;
                r.sharedMaterials = mats;
            }
        }

        static void CampAt(Place p, Vector3 c, Transform parent, Terrain t)
        {
            var go = new GameObject($"Camp {p.Name} (tier {p.Tier})");
            go.transform.SetParent(parent); go.transform.position = c;
            var camp = go.AddComponent<Camp>();
            camp.CampId = p.Id; camp.CampName = p.Name; camp.EnemyId = p.EnemyId; camp.Tier = p.Tier; camp.Count = 4 + p.Tier; camp.Radius = p.Radius * 0.8f;
            Put("Cauldron", go.transform, c, 1.0f, 0f);
            Lamp(go.transform, OnGround(t, c.x + 1.8f, c.z) + Vector3.up * 1.4f, 13f, true, 1.4f);   // the camp fire burns in the fire pit
            if (Put("stone_fire_pit", go.transform, c + new Vector3(1.8f, 0f, 0f), 0.45f, p.Id * 30f, "none") == null)
                Put("campfireStones_rocks", go.transform, c + new Vector3(1.6f, 0f, 0f), 0.5f, p.Id * 30f, "none");
            // tents ring the fire (Kenney Nature Kit), facing it; more tents in bigger camps
            int tents = 2 + Mathf.Min(2, p.Tier / 2);
            for (int i = 0; i < tents; i++)
            {
                float a = (i * 360f / tents + p.Id * 29f + 20f) * Mathf.Deg2Rad;
                var pos = OnGround(t, c.x + Mathf.Cos(a) * p.Radius * 0.6f, c.z + Mathf.Sin(a) * p.Radius * 0.6f);
                float yaw = Mathf.Atan2(c.x - pos.x, c.z - pos.z) * Mathf.Rad2Deg;   // door towards the fire
                var tent = Put(i % 2 == 0 ? "tent_detailedOpen" : "tent_smallOpen", go.transform, pos, i % 2 == 0 ? 2.6f : 2.0f, yaw);
                if (tent != null) { TentsPlaced++; Canvas(tent); }
            }
            for (int i = 0; i < 8; i++)
            {
                float a = (i * 45f + p.Id * 13f) * Mathf.Deg2Rad;
                var pos = OnGround(t, c.x + Mathf.Cos(a) * p.Radius, c.z + Mathf.Sin(a) * p.Radius);
                var cp = Real(CampPropsReal, CampProps);
                Put(cp[(i + p.Id) % cp.Length], go.transform, pos, i % 3 == 2 ? 1.6f : 0.9f, i * 40f);
            }
            var zone = new GameObject("Zone").AddComponent<PlaceZone>(); zone.transform.SetParent(go.transform, false);
            zone.PlaceId = p.Id; zone.PlaceName = p.Name; zone.Radius = p.Radius;
        }

        static void DungeonAt(Place p, Vector3 c, Transform parent)
        {
            var go = new GameObject("Dungeon " + p.Name); go.transform.SetParent(parent); go.transform.position = c;
            Put("crypt-large", go.transform, c + new Vector3(0, 0, 6f), 6f, 180f);
            var spot = new GameObject("Portal").AddComponent<PortalSpot>(); spot.transform.SetParent(go.transform); spot.transform.position = c;
            spot.Scene = "Dungeon"; spot.NewSeed = true;
            var zone = new GameObject("Zone").AddComponent<PlaceZone>(); zone.transform.SetParent(go.transform, false);
            zone.PlaceId = p.Id; zone.PlaceName = p.Name; zone.Radius = 14f;
            Lamp(go.transform, c + new Vector3(2, 2, 3), 10f); Lamp(go.transform, c + new Vector3(-2, 2, 3), 10f);
        }

        // ------------------------------------------------------------------ map detail pass: landmarks + roaming packs
        static Material _stone, _ice, _ember, _blackWater, _earth;
        static void LandmarkMats()
        {
            VillageMats();
            if (_stone != null) return;
            _stone = TexMat("GraveStone", 0.6f, "ambientcg-Rock051", "ambientcg-Rock058", "ambientcg-PavingStones126A");
            Material Plain(string n, Color c, float smooth, Color emit)
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth);
                if (emit.maxColorComponent > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emit); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
                AssetDatabase.DeleteAsset($"{Dir}/{n}.mat"); AssetDatabase.CreateAsset(m, $"{Dir}/{n}.mat"); return m;
            }
            _ice = Plain("Ice", new Color(0.62f, 0.74f, 0.82f), 0.92f, Color.black);
            _ember = TexMat("Embers", 3f, "ambientcg-Ground110", "ambientcg-Ground044");   // ash texture; its own colour map drives the glow -> glowing cracks, not a flat disc
            if (_ember != null)
            {
                _ember.SetColor("_BaseColor", new Color(0.35f, 0.3f, 0.28f));
                _ember.EnableKeyword("_EMISSION"); _ember.SetTexture("_EmissionMap", _ember.GetTexture("_BaseMap")); _ember.SetTextureScale("_EmissionMap", new Vector2(3f, 3f));
                _ember.SetColor("_EmissionColor", new Color(1f, 0.3f, 0.05f) * 1.4f); _ember.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; EditorUtility.SetDirty(_ember);
            }
            else _ember = Plain("Embers", new Color(0.08f, 0.04f, 0.03f), 0.2f, new Color(1f, 0.32f, 0.06f) * 1.6f);
            _earth = TexMat("GraveEarth", 1f, "ambientcg-Ground044", "ambientcg-Ground067") ?? _footing;
            _blackWater = Plain("BlackWater", new Color(0.03f, 0.05f, 0.04f), 0.96f, Color.black);
        }
        public static int LandmarksBuilt;

        static void Landmark(Place p, Vector3 c, Transform parent, Terrain t)
        {
            LandmarkMats();
            var root = new GameObject($"Landmark {p.Kind} {p.Name}").transform; root.SetParent(parent); root.position = c;
            var rng = new Rng((uint)(p.Id * 7919 + 13));
            Vector3 G(float dx, float dz) => OnGround(t, c.x + dx, c.z + dz);
            switch (p.Kind)
            {
                case PlaceKind.Shrine:
                    Block(root, "Platform", new Vector3(0, 0.1f, 0), new Vector3(3.6f, 0.4f, 3.6f), _footing ?? _stone);
                    Block(root, "Step", new Vector3(0, -0.05f, 2.1f), new Vector3(2.2f, 0.25f, 0.8f), _footing ?? _stone);
                    Block(root, "Pedestal", new Vector3(0, 0.75f, -0.4f), new Vector3(0.9f, 1.0f, 0.9f), _stone);
                    if (Put("gothic_statue", root, c + new Vector3(0, 1.25f, -0.4f), 2.1f, rng.Range(0f, 40f) - 20f, "none") == null) Put("horse_statue_01", root, c + new Vector3(0, 1.25f, -0.4f), 1.6f, 0f, "none");
                    foreach (var sx in new[] { -1, 1 }) Put("brass_candleholders", root, c + new Vector3(sx * 0.9f, 0.3f, 0.5f), 0.4f, sx * 30f, "none");
                    Lamp(root, c + new Vector3(0, 1.0f, 0.6f), 6f);
                    break;
                case PlaceKind.Graveyard:
                {
                    for (int row = 0; row < 3; row++)
                        for (int k = 0; k < 5; k++)
                        {
                            if (rng.Chance(0.2f)) continue;
                            var gp = G(-6f + k * 3f + rng.Range(-0.4f, 0.4f), -3.5f + row * 3.2f);
                            var stone = new GameObject("Grave").transform; stone.SetParent(root); stone.position = gp;
                            stone.rotation = Quaternion.Euler(rng.Range(-12f, 12f), rng.Range(-15f, 15f), rng.Range(-10f, 10f));
                            if (rng.Chance(0.3f)) { Block(stone, "Cross", new Vector3(0, 0.6f, 0), new Vector3(0.16f, 1.2f, 0.16f), _stone); Block(stone, "Arm", new Vector3(0, 0.85f, 0), new Vector3(0.6f, 0.15f, 0.15f), _stone); }
                            else { Block(stone, "Slab", new Vector3(0, 0.45f, 0), new Vector3(0.62f, 0.9f + rng.Range(-0.2f, 0.25f), 0.14f), _stone); }
                            Block(stone, "Mound", new Vector3(0, 0.03f, -0.9f), new Vector3(0.8f, 0.18f, 1.5f), _earth ?? _stone);
                        }
                    Fence(root, c, 9f, 6.5f, rng);
                    Put(Real(DeadReal, Dead)[0], root, G(7f, 4.5f), 5f, rng.Range(0f, 360f), "tree");
                    break;
                }
                case PlaceKind.Farmstead:
                {
                    var hrot = Quaternion.Euler(0, rng.Range(0f, 360f), 0);
                    if (TimberHouse(root, c, hrot, p.Id))
                    {
                        var house = root.GetChild(root.childCount - 1);
                        var kids = new List<Transform>(); foreach (Transform ch in house) kids.Add(ch);
                        foreach (var ch in kids)
                        {
                            if (ch.name == "Roof" && rng.Chance(0.75f)) Object.DestroyImmediate(ch.gameObject);              // burned: roof caved in
                            else if (ch.name == "Window") ch.GetComponent<Renderer>().sharedMaterial = _timber;              // no light inside
                        }
                    }
                    for (int i = 0; i < 9; i++)   // fallen roof beams
                    {
                        var bp = c + hrot * new Vector3(rng.Range(-5f, 5f), 0f, rng.Range(-5f, 5f));
                        Block(root, "Beam", root.InverseTransformPoint(OnGround(t, bp.x, bp.z)) + Vector3.up * 0.1f, new Vector3(rng.Range(1.5f, 3.2f), 0.2f, 0.22f), _timber, new Vector3(rng.Range(-8f, 8f), rng.Range(0f, 180f), rng.Range(-15f, 15f)));
                    }
                    Fence(root, c, 11f, 10f, rng, 0.45f);
                    Put("wooden_barrels_01", root, G(4.5f, -4f), 1f, 20f); Put("old_military_crate", root, G(-5f, 3.5f), 0.6f, 50f);
                    Put("wooden_bucket_01", root, G(-4f, -5f), 0.35f, 0f, "none");
                    break;
                }
                case PlaceKind.StoneCircle:
                {
                    int n = 7 + rng.Range(0, 3); var rocks = Real(RocksReal, Rocks);
                    for (int i = 0; i < n; i++)
                    {
                        float a = i * Mathf.PI * 2f / n; var sp = G(Mathf.Cos(a) * 5f, Mathf.Sin(a) * 5f);
                        var st = Put(i % 2 == 0 ? "rock_07" : "rock_09", root, sp, rng.Range(2.4f, 3.4f), rng.Range(0f, 360f)) ?? Put(rocks[i % rocks.Length], root, sp, 2.8f, 0f);
                        if (st != null) st.transform.localScale = Vector3.Scale(st.transform.localScale, new Vector3(0.4f, 1f, 0.4f));   // tall, narrow standing stones
                    }
                    Put("boulder_01", root, c + Vector3.up * 0.1f, 0.7f, rng.Range(0f, 360f));
                    var glow = new GameObject("Witchlight").AddComponent<Light>(); glow.transform.SetParent(root); glow.transform.position = c + Vector3.up * 1.6f;
                    glow.type = LightType.Point; glow.range = 9f; glow.color = new Color(0.45f, 0.65f, 1f); glow.shadows = LightShadows.None;
                    var gf = glow.gameObject.AddComponent<Flame>(); gf.Intensity = 2.2f; gf.ShowFire = false; gf.Flicker = 0.5f;
                    break;
                }
                case PlaceKind.Wreck:
                {
                    for (int i = 0; i < 10; i++)
                    {
                        var bp = G(rng.Range(-4f, 4f), rng.Range(-4f, 4f));
                        Block(root, "Plank", root.InverseTransformPoint(bp) + Vector3.up * 0.08f, new Vector3(rng.Range(0.8f, 2.4f), 0.06f, 0.3f), _timber, new Vector3(rng.Range(-10f, 10f), rng.Range(0f, 180f), rng.Range(-12f, 12f)));
                    }
                    Block(root, "Wheel", new Vector3(1.5f, 0.06f, -1f), new Vector3(1.1f, 0.08f, 1.1f), _timber, new Vector3(0, 20f, 0));
                    Put("wooden_barrels_01", root, G(-2f, 1.5f), 1f, 40f); Put("wooden_crate_01", root, G(2.2f, 2f), 0.7f, 25f); Put("wooden_crate_02", root, G(2.8f, 1.1f), 0.5f, 70f);
                    Put("stone_fire_pit", root, G(-1f, -2.5f), 0.4f, 0f, "none");
                    Put("kite_shield", root, G(0.6f, -0.6f) + Vector3.up * 0.05f, 0.9f, 80f, "none");
                    Put("wooden_axe", root, G(-0.8f, 0.4f) + Vector3.up * 0.05f, 0.8f, 10f, "none");
                    var tent = Put("tent_smallOpen", root, G(-3.5f, -3f), 1.8f, rng.Range(0f, 360f));
                    if (tent != null) { Canvas(tent); tent.transform.rotation *= Quaternion.Euler(0, 0, 25f); }   // collapsed
                    break;
                }
                case PlaceKind.Outpost:
                {
                    for (int sx = -1; sx <= 1; sx += 2) for (int sz = -1; sz <= 1; sz += 2)
                        Block(root, "Leg", new Vector3(sx * 1.3f, 3f, sz * 1.3f), new Vector3(0.28f, 6f, 0.28f), _timber);
                    Block(root, "Floor", new Vector3(0, 5.2f, 0), new Vector3(3.4f, 0.2f, 3.4f), _timber);
                    foreach (var (dx, dz, w2, d2) in new[] { (0f, 1.6f, 3.4f, 0.12f), (0f, -1.6f, 3.4f, 0.12f), (1.6f, 0f, 0.12f, 3.4f), (-1.6f, 0f, 0.12f, 3.4f) })
                        Block(root, "Rail", new Vector3(dx, 5.9f, dz), new Vector3(w2, 0.12f, d2), _timber);
                    Block(root, "Roof", new Vector3(0, 7.1f, 0), new Vector3(3.8f, 0.2f, 3.8f), _tiles ?? _timber, new Vector3(0, 45f, 0));
                    Put("wooden_ladder", root, c + new Vector3(0f, 0f, 1.75f), 5.4f, 0f, "none");
                    for (int i = 0; i < 22; i++)   // sharpened palisade stakes, leaning out
                    {
                        float a = i * Mathf.PI * 2f / 22f; if (i % 11 == 0) continue;   // two gaps = gates
                        var sp = G(Mathf.Cos(a) * 8f, Mathf.Sin(a) * 8f);
                        Block(root, "Stake", root.InverseTransformPoint(sp) + Vector3.up * 1.1f, new Vector3(0.24f, 2.4f, 0.24f), _timber, new Vector3(Mathf.Sin(a) * 14f, 0, -Mathf.Cos(a) * 14f));
                    }
                    Lamp(root, G(2.5f, -2.5f) + Vector3.up * 1.3f, 11f, true, 1.3f);
                    Put("wooden_crate_02", root, G(-2.5f, 2.6f), 0.6f, 15f);
                    break;
                }
                case PlaceKind.Pool:
                {
                    var mat = p.Region == Region.Frostreach ? _ice : p.Region == Region.AshenReach ? _ember : _blackWater;
                    var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder); disc.name = "Pool"; disc.transform.SetParent(root, false);
                    disc.transform.localPosition = new Vector3(0, 0.04f, 0); disc.transform.localScale = new Vector3(9f, 0.02f, 7f);
                    disc.GetComponent<Renderer>().sharedMaterial = mat; Object.DestroyImmediate(disc.GetComponent<Collider>()); disc.isStatic = true;
                    var rocks = Real(RocksReal, Rocks);
                    for (int i = 0; i < 9; i++) { float a = i * 0.7f + rng.Range(0f, 0.3f); Put(rocks[i % rocks.Length], root, G(Mathf.Cos(a) * 4.8f, Mathf.Sin(a) * 3.9f), rng.Range(0.5f, 1.3f), rng.Range(0f, 360f)); }
                    if (p.Region == Region.AshenReach) for (int i = 0; i < 3; i++) Lamp(root, G(rng.Range(-2f, 2f), rng.Range(-1.5f, 1.5f)) + Vector3.up * 0.8f, 8f, true, 0.8f);
                    else if (p.Region == Region.SunkenMire) for (int i = 0; i < 3; i++) Put(Real(DeadReal, Dead)[i % 2], root, G(rng.Range(-6f, 6f), rng.Range(-5f, 5f)), 4f, rng.Range(0f, 360f), "tree");
                    break;
                }
            }
            // guards: the dangerous landmarks hold a pack
            if (p.Kind == PlaceKind.Graveyard || p.Kind == PlaceKind.Wreck || p.Kind == PlaceKind.Outpost || p.Kind == PlaceKind.StoneCircle)
                PackAt(root, c, p.EnemyId, 3 + p.Tier / 2, p.Tier, p.Tier >= 3);
            LandmarksBuilt++;
        }

        /// <summary>Timber fence around (2*hx x 2*hz) with gaps; 'broken' = chance a section is missing.</summary>
        static void Fence(Transform root, Vector3 c, float hx, float hz, Rng rng, float broken = 0.15f)
        {
            var sides = new[] { (new Vector3(0, 0, hz), hx, 0f), (new Vector3(0, 0, -hz), hx, 0f), (new Vector3(hx, 0, 0), hz, 90f), (new Vector3(-hx, 0, 0), hz, 90f) };
            foreach (var (mid, half, yaw) in sides)
                for (float u = -half; u < half - 0.1f; u += 2.4f)
                {
                    if (rng.Chance(broken)) continue;
                    var along = Quaternion.Euler(0, yaw, 0) * Vector3.right;
                    var pos = mid + along * (u + 1.2f);
                    Block(root, "Post", pos + Vector3.up * 0.6f, new Vector3(0.14f, 1.2f, 0.14f), _timber);
                    Block(root, "Rail", pos + Vector3.up * 0.85f, new Vector3(2.4f, 0.09f, 0.07f), _timber, new Vector3(0, yaw, rng.Range(-4f, 4f)));
                    Block(root, "Rail", pos + Vector3.up * 0.45f, new Vector3(2.4f, 0.09f, 0.07f), _timber, new Vector3(0, yaw, rng.Range(-6f, 6f)));
                }
        }

        public static int RoadDecorPlaced;
        /// <summary>Life along the roads: milestones, lantern posts (every 4th lit), broken fence bits, a lost barrel or crate.</summary>
        static void RoadDecor(WorldLayout w, Transform parent, Terrain t)
        {
            LandmarkMats();
            var root = new GameObject("Road decor").transform; root.SetParent(parent);
            var placed = new List<Vector3>(); var rng = new Rng(4242u); int k = 0;
            float cell = w.CellSize;
            for (int z = 2; z < w.Res - 2; z += 3)
                for (int x = 2; x < w.Res - 2; x += 3)
                {
                    if (w.Road[z, x] == 0) continue;
                    float wx = x * cell, wz = z * cell;
                    if (w.Places.Any(p => Dist2(p.X, p.Z, wx, wz) < (p.Radius + 12f) * (p.Radius + 12f))) continue;
                    if (placed.Any(q => Dist2(q.x, q.z, wx, wz) < 26f * 26f)) continue;
                    Vector3? side = null;   // a spot just off the road
                    foreach (var d in new[] { new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1) })
                        if (!w.IsRoad(wx + d.x * 3.2f, wz + d.y * 3.2f, 0.5f)) { side = new Vector3(wx + d.x * 3.2f, 0f, wz + d.y * 3.2f); break; }
                    if (side == null) continue;
                    var sp = OnGround(t, side.Value.x, side.Value.z); placed.Add(sp);
                    var it = new GameObject("Roadside").transform; it.SetParent(root); it.position = sp;
                    switch (k++ % 4)
                    {
                        case 0: Block(it, "Milestone", new Vector3(0, 0.4f, 0), new Vector3(0.45f, 0.95f, 0.28f), _stone, new Vector3(rng.Range(-6f, 6f), rng.Range(0f, 180f), rng.Range(-5f, 5f))); break;
                        case 1:
                            Block(it, "Post", new Vector3(0, 1.3f, 0), new Vector3(0.18f, 2.6f, 0.18f), _timber);
                            Block(it, "Arm", new Vector3(0.35f, 2.5f, 0), new Vector3(0.7f, 0.12f, 0.12f), _timber);
                            Put("wooden_lantern_01", it, sp + new Vector3(0.62f, 1.95f, 0f), 0.5f, 0f, "none");
                            if (k % 8 == 2) Lamp(it, sp + new Vector3(0.62f, 2.15f, 0f), 9f);
                            break;
                        case 2:
                            for (int f = 0; f < 3; f++) Block(it, "Fence", new Vector3(f * 2.2f - 2.2f, 0.6f, 0), new Vector3(0.14f, 1.2f, 0.14f), _timber, new Vector3(rng.Range(-15f, 15f), 0, rng.Range(-15f, 15f)));
                            Block(it, "Rail", new Vector3(-1.1f, 0.8f, 0), new Vector3(2.4f, 0.09f, 0.07f), _timber, new Vector3(0, 0, rng.Range(-12f, 12f)));
                            break;
                        default: Put(rng.Chance(0.5f) ? "Barrel_01" : "wooden_crate_01", it, sp, rng.Range(0.6f, 1f), rng.Range(0f, 360f)); break;
                    }
                    RoadDecorPlaced++;
                }
            Debug.Log($"[world] road decor: {RoadDecorPlaced}");
        }

        static void PackAt(Transform parent, Vector3 pos, string enemy, int count, int tier, bool elite)
        {
            var go = new GameObject("Pack " + enemy); go.transform.SetParent(parent); go.transform.position = pos;
            var cp = go.AddComponent<Camp>(); cp.Roaming = true; cp.EnemyId = enemy; cp.Count = count; cp.Tier = tier; cp.Elite = elite;
            cp.Radius = 4f; cp.WakeRange = 55f; cp.RespawnSeconds = 240f; cp.CampId = -1; cp.CampName = "Pack";
        }

        static void Packs(WorldLayout w, Transform parent, Terrain t)
        {
            var root = new GameObject("Roaming packs").transform; root.SetParent(parent);
            foreach (var q in w.Packs) PackAt(root, OnGround(t, q.X, q.Z), q.EnemyId, q.Count, q.Tier, q.Elite);
            Debug.Log($"[world] roaming packs: {w.Packs.Count}, landmarks built: {LandmarksBuilt}");
        }

        static readonly string[] RuinProps = { "gravestone-cross", "gravestone-broken", "gravestone-round", "crypt-small", "column-large", "debris", "cross-column" };

        static void RuinAt(Place p, Vector3 c, Transform parent, Terrain t)
        {
            var go = new GameObject("Ruin " + p.Id); go.transform.SetParent(parent); go.transform.position = c;
            for (int i = 0; i < 9; i++)
            {
                float a = (i * 40f + p.Id * 7f) * Mathf.Deg2Rad, r = 3f + (i % 3) * 3f;
                Put(RuinProps[i % RuinProps.Length], go.transform, OnGround(t, c.x + Mathf.Cos(a) * r, c.z + Mathf.Sin(a) * r), i % 7 == 3 ? 3.5f : 1.4f, i * 31f);
            }
            var sp = new GameObject("Spawn").AddComponent<SpawnPoint>(); sp.transform.SetParent(go.transform); sp.transform.position = c;
            sp.EnemyId = p.Region switch { Region.SunkenMire => p.Id % 2 == 0 ? "mire_lurker" : "thrall", Region.Frostreach => "frost_revenant", Region.AshenReach => p.Id % 2 == 0 ? "ash_cinder" : "husk", _ => "husk" }; sp.Count = 4; sp.Spread = 4f;
        }
    }
}
