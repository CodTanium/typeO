using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace TypeO.EditorTools
{
    /// <summary>
    /// Import rules for the CC0 Quaternius character packs in Assets/ThirdParty:
    /// Universal Animation Library 1+2 (one Mannequin rig, 89 clips) as Humanoid; the monster pack Skeleton as Generic.
    /// Loops: clip names with Loop/Idle/Running/Walk. Humanoid clips are baked in place (root locked): code owns movement.
    /// </summary>
    public sealed class CharacterImport : AssetPostprocessor
    {
        static bool IsUal(string p) => p.Contains("AnimationLibrary_Unity_Standard") || p.Contains("UAL2_Standard");
        static bool IsMonster(string p) => p.Replace('\\', '/').Contains("Animated Monster Pack");
        static bool Loops(string n) => n.Contains("Loop") || n.EndsWith("Idle") || n.Contains("Running") || n.Contains("Walk") || n == "Sword_Idle";
        // owner's itch packs (2026-12-03): Universal Base Characters + Fantasy Outfits share the UAL skeleton -> Humanoid
        static bool IsOutfit(string p) { p = p.Replace('\\', '/'); return (p.Contains("quaternius-outfits-fantasy") || p.Contains("quaternius-universal-base-characters")) && !p.Contains("/Hairstyles/") && !p.Contains("Eyebrows") && !p.Contains("Hair_"); }

        public override uint GetVersion() => 4;   // bump when the import rules change: Unity then reimports the packs

        void OnPreprocessModel()
        {
            if (!(assetImporter is ModelImporter mi)) return;
            // packs reuse texture names (every Kenney kit has its own "colormap.png"): only look next to the model,
            // otherwise Unity paints a model with another kit's palette (toy-green graveyard props)
            if (assetPath.Replace('\\', '/').Contains("/ThirdParty/")) mi.materialSearch = ModelImporterMaterialSearch.Local;
            if (IsUal(assetPath) || IsOutfit(assetPath)) { mi.animationType = ModelImporterAnimationType.Human; mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; }
            else if (IsMonster(assetPath)) { mi.animationType = ModelImporterAnimationType.Generic; mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; }
        }

        void OnPreprocessAnimation()
        {
            if (!(assetImporter is ModelImporter mi) || !(IsUal(assetPath) || IsMonster(assetPath))) return;
            mi.animationCompression = ModelImporterAnimationCompression.Off;   // keep every keyframe: smoother motion
            mi.resampleCurves = true;
            var clips = mi.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.loopTime = Loops(c.name);
                if (IsUal(assetPath))
                {
                    c.lockRootRotation = true; c.lockRootHeightY = true; c.lockRootPositionXZ = true;
                    c.keepOriginalOrientation = true; c.keepOriginalPositionY = true; c.keepOriginalPositionXZ = true;
                }
            }
            mi.clipAnimations = clips;
        }
    }

    /// <summary>
    /// Tools > typeO > Build Character Rigs: Animator controllers + prefabs in Resources/Characters (Warden, husk, archer,
    /// brute, warden_of_ash = Mannequin with UAL clips; thrall = Skeleton). The game picks them up by id; without them
    /// it keeps the capsule bodies, so a failed import never breaks play.
    /// </summary>
    public static class CharacterRigBuilder
    {
        const string AnimDir = "Assets/Game/Generated/Anim", CharDir = "Assets/Game/Resources/Characters";

        static string Find(string fileName)
        {
            foreach (var g in AssetDatabase.FindAssets(Path.GetFileNameWithoutExtension(fileName)))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileName(p) == fileName) return p;
            }
            return null;
        }

        static Dictionary<string, AnimationClip> Clips(params string[] paths)
        {
            var d = new Dictionary<string, AnimationClip>();
            foreach (var p in paths.Where(p => p != null))
                foreach (var c in AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>())
                    if (!c.name.StartsWith("__preview__"))
                    {
                        var key = c.name.Contains("|") ? c.name.Substring(c.name.LastIndexOf('|') + 1) : c.name;   // "Armature|Idle_Loop" -> "Idle_Loop"
                        if (!d.ContainsKey(key)) d[key] = c;
                    }
            return d;
        }

        static AnimationClip Pick(Dictionary<string, AnimationClip> clips, params string[] names)
        {
            foreach (var n in names) if (clips.TryGetValue(n, out var c)) return c;
            Debug.LogWarning("[game] clip not found: " + string.Join(" / ", names) + "  (have e.g. " + string.Join(", ", clips.Keys.Take(6)) + ")");
            return null;
        }

        [MenuItem("Tools/typeO/Build Character Rigs")]
        public static void BuildAll()
        {
            string ual1 = Find("AnimationLibrary_Unity_Standard.fbx"), ual2 = Find("UAL2_Standard.fbx"), skel = Find("Skeleton.fbx"), sword = Find("Sword.fbx");
            if (ual1 == null) { Debug.LogWarning("[game] character rigs skipped: UAL1 not imported (run tools/import-assets.ps1)"); return; }
            Directory.CreateDirectory(AnimDir); Directory.CreateDirectory(CharDir);
            var c = Clips(ual1, ual2);
            int made = 0;

            var warden = Humanoid("Warden", c,
                loco: new[] { (Pick(c, "Idle_Loop", "Sword_Idle"), 0f), (Pick(c, "Walk_Loop"), 1.6f), (Pick(c, "Jog_Fwd_Loop"), 4.5f), (Pick(c, "Sprint_Loop"), 7f) },
                combo: new[] { Pick(c, "Sword_Regular_A", "Sword_Attack"), Pick(c, "Sword_Regular_B", "Sword_Attack"), Pick(c, "Sword_Regular_C", "Sword_Attack") },
                heavy: Pick(c, "Sword_Attack", "Sword_Regular_Combo"), leap: Pick(c, "NinjaJump_Start", "Jump_Start"), shout: Pick(c, "Spell_Simple_Shoot", "Yes"),
                dodge: Pick(c, "Roll"), hit: Pick(c, "Hit_Chest", "Hit_Knockback"), potion: Pick(c, "Consume"), death: Pick(c, "Death01"));
            var husk = Humanoid("Husk", c,
                loco: new[] { (Pick(c, "Zombie_Idle_Loop", "Idle_Loop"), 0f), (Pick(c, "Zombie_Walk_Fwd_Loop", "Walk_Loop"), 1.5f), (Pick(c, "Jog_Fwd_Loop"), 4.5f) },
                combo: new[] { Pick(c, "Zombie_Scratch", "Punch_Jab"), Pick(c, "Zombie_Scratch", "Punch_Cross"), Pick(c, "Zombie_Scratch", "Punch_Jab") },
                heavy: Pick(c, "Sword_Attack"), leap: null, shout: Pick(c, "Spell_Simple_Shoot"), dodge: null, hit: Pick(c, "Hit_Chest"), potion: null, death: Pick(c, "Death01"));
            var soldier = Humanoid("Soldier", c,
                loco: new[] { (Pick(c, "Idle_Loop"), 0f), (Pick(c, "Walk_Loop"), 1.5f), (Pick(c, "Jog_Fwd_Loop"), 4.5f) },
                combo: new[] { Pick(c, "Sword_Regular_A", "Sword_Attack"), Pick(c, "Sword_Regular_B", "Sword_Attack"), Pick(c, "Sword_Regular_C", "Sword_Attack") },
                heavy: Pick(c, "Sword_Attack"), leap: null, shout: Pick(c, "Spell_Simple_Shoot", "OverhandThrow"), dodge: null, hit: Pick(c, "Hit_Knockback", "Hit_Chest"), potion: null, death: Pick(c, "Death01"));

            // real bodies (owner's Quaternius outfits, CC0, same skeleton): hero = ranger, husks = dead peasants, archers = female
            // rangers, villagers = peasants. Missing pack -> the grey mannequin (tint strength 1) as before.
            string ranger = Find("Male_Ranger.fbx"), rangerF = Find("Female_Ranger.fbx"), peasant = Find("Male_Peasant.fbx"), peasantF = Find("Female_Peasant.fbx");
            made += Prefab("Warden", ranger ?? ual1, warden, ranger != null ? 0.15f : 1f) + Prefab("husk", peasant ?? ual1, husk, peasant != null ? 0.6f : 1f)
                  + Prefab("archer", rangerF ?? ual1, soldier, rangerF != null ? 0.35f : 1f) + Prefab("brute", ual1, soldier)
                  + Prefab("warden_of_ash", ranger ?? ual1, soldier, ranger != null ? 0.75f : 1f)
                  + Prefab("villager_m", peasant ?? ual1, soldier, peasant != null ? 0.2f : 1f) + Prefab("villager_f", peasantF ?? ual1, soldier, peasantF != null ? 0.2f : 1f);
            made += MonsterRigs.BuildAll();
            // weapons: the owner's Asset Store swords (FREE - Low Poly Swords) first, the Quaternius knight's as fallback
            var heroSword = Find("Sword15_Iron.prefab") ?? sword;
            if (heroSword != null) { var w = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(heroSword)); PrefabUtility.UnpackPrefabInstance(w, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction); PrefabUtility.SaveAsPrefabAsset(w, CharDir + "/Warden_Weapon.prefab"); Object.DestroyImmediate(w); }
            // armour pieces (Quaternius knight, CC0): mounted on head / chest bones at runtime (CharacterVisual.Armour)
            if (ranger != null) AssetDatabase.DeleteAsset(CharDir + "/Warden_Helmet.prefab");   // generated output: the ranger hero shows his face (the knight helmet sat like a box)
            foreach (var (file, id) in new[] { (ranger != null ? "-none-" : "Helmet1.fbx", "Warden_Helmet"), ("ShoulderPads.fbx", "Warden_Shoulders"), ("Club.fbx", "brute_Weapon"),
                                                ("Sword1_Bronze.prefab|ShortSword.fbx", "archer_Weapon"), ("Sword15_Lava.prefab|Sword.fbx", "warden_of_ash_Weapon"), ("Helmet3.fbx", "warden_of_ash_Helmet") })
            {
                string path = null; foreach (var f in file.Split('|')) { path = Find(f); if (path != null) break; }
                if (path == null) continue;
                var a = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path)); PrefabUtility.SaveAsPrefabAsset(a, $"{CharDir}/{id}.prefab"); Object.DestroyImmediate(a);
            }

            if (skel != null)
            {
                var s = Clips(skel);
                var sk = Controller("Thrall", new[] { (Pick(s, "Skeleton_Idle"), 0f), (Pick(s, "Skeleton_Running"), 3f) },
                    new[] { Pick(s, "Skeleton_Attack"), Pick(s, "Skeleton_Attack"), Pick(s, "Skeleton_Attack") }, Pick(s, "Skeleton_Attack"), null, null, null, null, null, Pick(s, "Skeleton_Death"));
                made += Prefab("thrall", skel, sk);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[game] character rigs built: {made} prefabs, {c.Count} clips (UAL2 {(ual2 != null ? "yes" : "missing")}, skeleton {(skel != null ? "yes" : "missing")})");
        }

        static AnimatorController Humanoid(string name, Dictionary<string, AnimationClip> c, (AnimationClip clip, float speed)[] loco, AnimationClip[] combo,
            AnimationClip heavy, AnimationClip leap, AnimationClip shout, AnimationClip dodge, AnimationClip hit, AnimationClip potion, AnimationClip death)
            => Controller(name, loco, combo, heavy, leap, shout, dodge, hit, potion, death);

        public static AnimatorController Controller(string name, (AnimationClip clip, float speed)[] loco, AnimationClip[] combo, AnimationClip heavy,
            AnimationClip leap, AnimationClip shout, AnimationClip dodge, AnimationClip hit, AnimationClip potion, AnimationClip death)
        {
            var path = $"{AnimDir}/{name}.controller";
            AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("AttackIndex", AnimatorControllerParameterType.Int);
            foreach (var t in new[] { "Attack", "Heavy", "Leap", "Shout", "Dodge", "Hit", "Potion" }) ctrl.AddParameter(t, AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter(new AnimatorControllerParameter { name = "AttackRate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            var sm = ctrl.layers[0].stateMachine;

            var locoState = ctrl.CreateBlendTreeInController("Locomotion", out var tree, 0);
            tree.blendType = BlendTreeType.Simple1D; tree.blendParameter = "Speed"; tree.useAutomaticThresholds = false;
            foreach (var (clip, speed) in loco) if (clip != null) tree.AddChild(clip, speed);
            sm.defaultState = locoState;

            // impact = fraction of the clip where the blow lands; such states run at (impact time x AttackRate), AttackRate = 1 / gameplay windup
            void Action(string state, AnimationClip clip, string trigger, int index = -1, float back = 0.8f, float impact = 0f)
            {
                if (clip == null) return;
                var st = sm.AddState(state); st.motion = clip;
                if (impact > 0f) { st.speed = clip.length * impact; st.speedParameterActive = true; st.speedParameter = "AttackRate"; }
                var t = sm.AddAnyStateTransition(st);
                t.AddCondition(AnimatorConditionMode.If, 0, trigger);
                if (index >= 0) t.AddCondition(AnimatorConditionMode.Equals, index, "AttackIndex");
                t.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead");
                t.hasExitTime = false; t.duration = 0.06f; t.canTransitionToSelf = true;
                var r = st.AddTransition(locoState); r.hasExitTime = true; r.exitTime = back; r.duration = 0.15f;
            }
            for (int i = 0; i < combo.Length; i++) Action("Attack" + (char)('A' + i), combo[i], "Attack", i, 0.75f, 0.4f);
            Action("Heavy", heavy, "Heavy", -1, 0.8f, 0.45f); Action("Leap", leap, "Leap", -1, 0.8f, 0.5f); Action("Shout", shout, "Shout", -1, 0.8f, 0.5f);
            Action("Dodge", dodge, "Dodge", -1, 0.7f, 0.9f);   // roll clip stretched to the dodge time
            Action("Hit", hit, "Hit"); Action("Potion", potion, "Potion");   // were stuck inside the comment above until 2026-12-03
            if (death != null)
            {
                var d = sm.AddState("Death"); d.motion = death;
                var t = sm.AddAnyStateTransition(d); t.AddCondition(AnimatorConditionMode.If, 0, "Dead"); t.hasExitTime = false; t.duration = 0.1f; t.canTransitionToSelf = false;
                var up = d.AddTransition(locoState); up.AddCondition(AnimatorConditionMode.IfNot, 0, "Dead"); up.hasExitTime = false; up.duration = 0.2f;
            }
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        static int Prefab(string id, string modelPath, AnimatorController ctrl, float tintStrength = 1f)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null || ctrl == null) return 0;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = id;
            var anim = go.GetComponentInChildren<Animator>() ?? go.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            var avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();
            if (avatar != null) anim.avatar = avatar;
            anim.applyRootMotion = false;
            var info = go.AddComponent<ModelInfo>(); info.TintStrength = tintStrength; info.Source = Path.GetFileNameWithoutExtension(modelPath);
            MonsterRigs.Retexture(go, Path.GetDirectoryName(modelPath));
            PrefabUtility.SaveAsPrefabAsset(go, $"{CharDir}/{id}.prefab");
            Object.DestroyImmediate(go);
            return 1;
        }
    }
}
