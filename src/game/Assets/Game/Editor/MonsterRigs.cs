using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace TypeO.EditorTools
{
    /// <summary>
    /// Monsters from the owner's packs (2026-12-03): Asset Store (TS WORK goblins/troll/wolf, Tree Monster, Watcher,
    /// Monster Buddy mushroom, PixeliusVita 09/10) and Quaternius Bestiary (imp, puglin). Each comes with its own rig and
    /// clips; this finds the clips by name (idle/walk/run/attack/hit/die), builds the same Animator interface the game
    /// drives (Speed, Attack+AttackIndex, Hit, Dead: CharacterRigBuilder.Controller) and saves Resources/Characters/&lt;id&gt;.
    /// A missing pack is skipped (the enemy then uses its fallback model). Enemy data points at these ids (Content.cs Model).
    /// </summary>
    public static class MonsterRigs
    {
        const string CharDir = "Assets/Game/Resources/Characters", MatDir = "Assets/Game/Generated/CharMats";

        // id, prefab/model file name, folder part the clips live in (under ThirdParty), clip-name must contain, tint strength, yaw fix
        static readonly (string id, string model, string clips, string must, float tint, float yaw)[] Specs =
        {
            ("goblin",    "goblin_01_Mecanim.prefab",      "Animations/Mecanim/goblin",    "", 0.3f, 0f),
            ("hobgoblin", "Hobgoblin_002_Mecanim.prefab",  "Animations/Mecanim/hobgoblin", "", 0.3f, 0f),
            ("troll",     "troll_02_01_Mecanim.prefab",    "Animations/Mecanim/troll",     "", 0.35f, 0f),
            ("wolf",      "wolf_02_Mecanim.prefab",        "Animations/Mecanim/wolf",      "", 0.3f, 0f),
            ("treant",    "Tree Monster.prefab",           "Tree Monster/Animations",      "", 0.25f, 0f),
            ("watcher",   "Watcher_A.prefab",              "Watcher/Animation",            "", 0.3f, 0f),
            ("mushroom",  "MushroomAngryPBR.prefab",       "Animation/Mushroom",           "Angry", 0.65f, 0f),   // cartoon red: take most of the bog tint
            ("monster09", "Monster09_01.prefab",           "Monster09/Anim",               "", 0.3f, 0f),   // dark red winged demon variant
            ("monster10", "Monster10_08.prefab",           "Monster10/Anim/InPlace_Anim",  "", 0.3f, 0f),   // bone-white crawler variant (the others are candy-coloured)
            ("ghoul",     "IDOL Prefab.prefab",            "MONSTER X/FBX",                "", 0.2f, 0f),   // MONSTER X: hulking realistic ghoul
            ("mutant",    "Base mesh MonsterMutant7 skin3.prefab", "MonsterMutant 7/Animations", "", 0.2f, 0f),
            ("bookhead",  "BookHeadMonster_withBlood.prefab", "BookHeadMonster/URP",       "", 0.2f, 0f),
            ("cyclops",   "One_Eye.prefab",                "One_Eye_Monster",              "", 0.3f, 0f),
            // Low Poly Monster Character Pack: rigged, no clips -> UAL library (StoreImport makes them Humanoid)
            ("skel_warrior", "Skell_Warrior.prefab",       "-no-clips-",                   "", 0.5f, 0f),
            ("skel_mage",    "Skell_Mage.prefab",          "-no-clips-",                   "", 0.5f, 0f),
            ("minotaur",     "Minotaur.prefab",            "-no-clips-",                   "", 0.4f, 0f),
            ("werewolf",     "WereWolf.prefab",            "-no-clips-",                   "", 0.4f, 0f),
            ("imp",       "Imp.fbx",                       "quaternius-bestiary-dungeon-monsters", "", 0.25f, 0f),
            ("puglin",    "Puglin.fbx",                    "quaternius-bestiary-dungeon-monsters", "", 0.25f, 0f),
        };
        public static readonly List<string> Built = new List<string>();

        public static int BuildAll()
        {
            Built.Clear();
            int fixedMats = StoreMaterials.Fix();
            int made = 0;
            foreach (var s in Specs)
            {
                try { if (Build(s.id, s.model, s.clips, s.must, s.tint, s.yaw)) { made++; Built.Add(s.id); } }
                catch (System.Exception e) { Debug.LogWarning($"[game] monster {s.id} skipped: {e.Message}"); }
            }
            Debug.Log($"[game] store monsters built: {made}/{Specs.Length} ({string.Join(", ", Built)}); store materials converted {fixedMats}");
            return made;
        }

        static string FindFile(string fileName)
        {
            foreach (var g in AssetDatabase.FindAssets(Path.GetFileNameWithoutExtension(fileName), new[] { "Assets/ThirdParty" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileName(p) == fileName) return p;
            }
            return null;
        }

        static bool Build(string id, string modelFile, string clipFolder, string must, float tint, float yaw)
        {
            var modelPath = FindFile(modelFile);
            if (modelPath == null) return false;
            // clips: every non-legacy clip in .anim / model files whose path contains the folder part
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var g in AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets/ThirdParty" }).Concat(AssetDatabase.FindAssets("t:Model", new[] { "Assets/ThirdParty" })).Distinct())
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (!p.Replace('\\', '/').Contains(clipFolder)) continue;
                if (modelFile.EndsWith(".fbx") && Path.GetFileName(p) != modelFile && p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) && clipFolder.StartsWith("quaternius")) continue;   // bestiary: only this model's clips
                foreach (var c in AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>())
                {
                    if (c.name.StartsWith("__preview__") || c.legacy) continue;
                    if (must.Length > 0 && !c.name.Contains(must) && !Path.GetFileName(p).Contains(must)) continue;
                    var key = (c.name.Contains("|") ? c.name.Substring(c.name.LastIndexOf('|') + 1) : c.name);
                    if (c.name == "Take 001" || c.name == "mixamo.com" || c.name == "Armature|mixamo.com|Layer0") key = Path.GetFileNameWithoutExtension(p);   // one clip per file: name it by the file
                    if (!clips.ContainsKey(key)) clips[key] = c;
                }
            }
            if (clips.Count == 0) return BorrowUal(id, modelPath, tint, yaw);

            AnimationClip Find(string[] want, string[] not)
            {
                foreach (var w in want)
                    foreach (var kv in clips.OrderBy(k => k.Key.Length).ThenBy(k => k.Key))
                    {
                        var n = kv.Key.ToLowerInvariant();
                        if (n.Contains(w) && !not.Any(x => n.Contains(x))) return kv.Value;
                    }
                return null;
            }
            var side = new[] { "bwd", "back", "lft", "rgt", "left", "right", "strafe", "turn" };
            var idle = Find(new[] { "idlebattle", "battleidle", "idle01", "idle1", "idle", "idol" }, new[] { "plant", "tobattle", "v02", "normal" }) ?? Find(new[] { "idle", "idol" }, new string[0]);
            var walk = Find(new[] { "walkfwd", "walk" }, side);
            var run = Find(new[] { "runfwd", "run" }, side) ?? walk;
            var attacks = clips.Where(kv => kv.Key.ToLowerInvariant().Contains("attack")).OrderBy(kv => kv.Key.ToLowerInvariant().Contains("spike") ? 1 : 0).ThenBy(kv => kv.Key).Select(kv => kv.Value).Take(3).ToList();
            if (attacks.Count == 0) { var sh = Find(new[] { "shoot", "bite", "punch", "slash" }, new string[0]); if (sh != null) attacks.Add(sh); }
            while (attacks.Count < 3 && attacks.Count > 0) attacks.Add(attacks[attacks.Count % Mathf.Max(1, attacks.Count)]);
            var hit = Find(new[] { "gethit", "hit", "damage", "behurt", "hurt" }, new string[0]);
            var die = Find(new[] { "die", "dead", "death" }, new string[0]);
            if (idle == null || attacks.Count == 0) { Debug.LogWarning($"[game] monster {id}: idle/attack not found in {string.Join(", ", clips.Keys)}"); return false; }
            foreach (var c in new[] { idle, walk, run }) if (c != null) Loop(c);

            var ctrl = CharacterRigBuilder.Controller("M_" + id, new[] { (idle, 0f), (walk, 1.6f), (run, 4.6f) }.Where(x => x.Item1 != null).ToArray(),
                attacks.ToArray(), attacks[0], null, null, null, hit, null, die);

            var src = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = id;
            Clean(go);
            var anim = go.GetComponentInChildren<Animator>();
            if (anim == null) { anim = go.AddComponent<Animator>(); anim.avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault(); }
            anim.runtimeAnimatorController = ctrl; anim.applyRootMotion = false;
            var info = go.AddComponent<ModelInfo>(); info.TintStrength = tint; info.YawFix = yaw; info.Source = Path.GetFileNameWithoutExtension(modelPath);
            Retexture(go, Path.GetDirectoryName(modelPath));
            Directory.CreateDirectory(CharDir);
            PrefabUtility.SaveAsPrefabAsset(go, $"{CharDir}/{id}.prefab");
            Object.DestroyImmediate(go);
            Debug.Log($"[game] monster {id}: idle={idle?.name} walk={walk?.name} run={run?.name} attacks={string.Join("/", attacks.Select(a => a.name))} hit={hit?.name} die={die?.name}");
            return true;
        }

        /// <summary>No clips of its own: if the rig maps as Humanoid, drive it with the UAL "Soldier" controller (retargeting).</summary>
        static bool BorrowUal(string id, string modelPath, float tint, float yaw)
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>("Assets/Game/Generated/Anim/Soldier.controller");
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var fbx = src == null ? null : src.GetComponentInChildren<Animator>()?.avatar;
            if (fbx == null) fbx = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();
            if (fbx == null)   // prefab -> look for the model it was made from
                foreach (var dep in AssetDatabase.GetDependencies(modelPath, false))
                    if (dep.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) { fbx = AssetDatabase.LoadAllAssetsAtPath(dep).OfType<Avatar>().FirstOrDefault(); if (fbx != null) break; }
            if (ctrl == null || fbx == null || !fbx.isHuman || !fbx.isValid) { Debug.LogWarning($"[game] monster {id}: no clips and no humanoid rig ({(fbx == null ? "no avatar" : "generic")}) - skipped"); return false; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = id; Clean(go);
            var anim = go.GetComponentInChildren<Animator>() ?? go.AddComponent<Animator>();
            anim.avatar = fbx; anim.runtimeAnimatorController = ctrl; anim.applyRootMotion = false;
            var info = go.AddComponent<ModelInfo>(); info.TintStrength = tint; info.YawFix = yaw; info.Source = Path.GetFileNameWithoutExtension(modelPath) + " + UAL";
            Retexture(go, Path.GetDirectoryName(modelPath));
            PrefabUtility.SaveAsPrefabAsset(go, $"{CharDir}/{id}.prefab"); Object.DestroyImmediate(go);
            Debug.Log($"[game] monster {id}: humanoid rig, animated with the UAL library");
            return true;
        }

        static void Loop(AnimationClip c)
        {
            if (AssetDatabase.IsSubAsset(c)) return;   // inside a model: its importer decides
            var s = AnimationUtility.GetAnimationClipSettings(c);
            if (s.loopTime) return;
            s.loopTime = true; AnimationUtility.SetAnimationClipSettings(c, s); EditorUtility.SetDirty(c);
        }

        /// <summary>Strip pack demo parts: missing scripts, colliders, rigidbodies, lights, cameras, legacy Animation.</summary>
        static void Clean(GameObject go)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            foreach (var c in go.GetComponentsInChildren<Component>(true))
                if (c is Collider || c is Rigidbody || c is Light || c is Camera || c is Animation || c is AudioSource) Object.DestroyImmediate(c);
        }

        /// <summary>
        /// Models whose materials came in without a texture (FBX embedded, or textures in a sibling folder): build URP Lit
        /// materials in Generated/CharMats from the pack's BaseColor/Albedo + Normal textures, matched by material name.
        /// </summary>
        public static void Retexture(GameObject go, string modelDir)
        {
            if (string.IsNullOrEmpty(modelDir)) return;
            modelDir = modelDir.Replace('\\', '/');
            var packRoot = modelDir; var tp = modelDir.IndexOf("/ThirdParty/");
            if (tp >= 0) { var rest = modelDir.Substring(tp + 12); var cut = rest.IndexOf('/'); packRoot = modelDir.Substring(0, tp + 12) + (cut < 0 ? rest : rest.Substring(0, cut)); }
            if (!TexCache.TryGetValue(packRoot, out var texPaths))
                TexCache[packRoot] = texPaths = AssetDatabase.FindAssets("t:Texture2D", new[] { packRoot }).Select(AssetDatabase.GUIDToAssetPath).Where(p => !p.Contains("Unreal")).ToList();
            if (texPaths.Count == 0) return;
            bool IsColor(string n) => n.Contains("basecolor") || n.Contains("albedo") || n.Contains("diffuse") || n.EndsWith("_d") || n.Contains("_d_") || n.Contains("color");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Directory.CreateDirectory(MatDir);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials; bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m != null && m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) continue;
                    if (m != null && m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null && m.shader == lit) continue;
                    var key = System.Text.RegularExpressions.Regex.Replace((m != null ? m.name : r.name).ToLowerInvariant(), "^(mi|m|mat|t)_", "").Replace("material", "").Trim('_', ' ');
                    var words = key.Split('_', ' ', '.').Where(w => w.Length > 2).ToArray();
                    string best = null; int score = -1;
                    foreach (var p in texPaths)
                    {
                        var n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
                        if (!IsColor(n)) continue;
                        int s = words.Count(w => n.Contains(w)) * 10 - n.Length / 20 + (n.Contains("dark") ? 0 : 1);
                        if (s > score) { score = s; best = p; }
                    }
                    if (best == null || (score < 10 && texPaths.Count(p => IsColor(Path.GetFileNameWithoutExtension(p).ToLowerInvariant())) > 1)) continue;   // no name match: never guess between textures
                    var outPath = $"{MatDir}/{Path.GetFileNameWithoutExtension(best)}.mat";
                    var nm = AssetDatabase.LoadAssetAtPath<Material>(outPath);
                    if (nm == null)
                    {
                        nm = new Material(lit) { name = Path.GetFileNameWithoutExtension(best) };
                        nm.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(best));
                        var stem = Path.GetFileNameWithoutExtension(best).ToLowerInvariant().Replace("basecolor", "").Replace("albedo", "").Replace("_dark", "").TrimEnd('_', '1', '2', '3');
                        var nrm = texPaths.FirstOrDefault(p => { var n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant(); return n.Contains("normal") && n.StartsWith(stem.TrimEnd('_')); });
                        if (nrm != null) { MakeNormal(nrm); nm.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(nrm)); nm.EnableKeyword("_NORMALMAP"); }
                        var emi = texPaths.FirstOrDefault(p => { var n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant(); return n.Contains("emissive") && n.StartsWith(stem.TrimEnd('_')); });
                        if (emi != null) { nm.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(emi)); nm.SetColor("_EmissionColor", Color.white * 1.5f); nm.EnableKeyword("_EMISSION"); }
                        nm.SetFloat("_Smoothness", 0.25f); nm.enableInstancing = true;
                        AssetDatabase.CreateAsset(nm, outPath);
                    }
                    mats[i] = nm; changed = true; Retextured++;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }
        public static int Retextured;
        static readonly Dictionary<string, List<string>> TexCache = new Dictionary<string, List<string>>();

        static void MakeNormal(string path)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
        }
    }
}
