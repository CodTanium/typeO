using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace TypeO.EditorTools
{
    /// <summary>
    /// Graphics pass G2: proper URP materials for Poly Haven models. Their FBX materials come in half-linked (rocks white,
    /// leaves as solid cards: the leaf shape is a separate *_alpha png). For each material slot "M" this builds
    /// Assets/Game/Generated/PolyHaven/M.mat from textures/M_diff_2k (+ M_alpha_2k merged into the alpha channel ->
    /// alpha-clipped, two-sided leaves; + M_nor_gl_2k normal map) and remaps the model to it. Runs from Build World;
    /// menu Tools > typeO > Fix Poly Haven Materials. Already-fixed models are skipped.
    /// </summary>
    public static class PolyHavenMaterials
    {
        const string Out = "Assets/Game/Generated/PolyHaven";

        [MenuItem("Tools/typeO/Fix Poly Haven Materials")]
        public static void Menu() => Debug.Log($"[polyhaven] {Fix(null)} models fixed");

        /// <summary>Fix the given model names (folder suffix after "polyhaven-"), or all when null. Returns how many changed.</summary>
        public static int Tinted;
        public static int Fix(string[] only)
        {
            if (!AssetDatabase.IsValidFolder(Out)) { Directory.CreateDirectory(Out); AssetDatabase.Refresh(); }
            int changed = 0;
            foreach (var dir in Directory.GetDirectories("Assets/ThirdParty", "polyhaven-*"))
            {
                var name = Path.GetFileName(dir).Substring("polyhaven-".Length);
                if (only != null && !only.Contains(name)) continue;
                var fbx = Directory.GetFiles(dir, "*.fbx").FirstOrDefault(); if (fbx == null) continue;
                fbx = fbx.Replace('\\', '/');
                if (!(AssetImporter.GetAtPath(fbx) is ModelImporter mi)) continue;
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(fbx); if (go == null) continue;
                var slots = go.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.name).Distinct().ToArray();
                var tex = Directory.GetFiles(Path.Combine(dir, "textures")).Where(f => !f.EndsWith(".meta")).Select(f => f.Replace('\\', '/')).ToArray();
                bool any = false;
                foreach (var slot in slots)
                {
                    var key = new AssetImporter.SourceAssetIdentifier(typeof(Material), slot);
                    if (mi.GetExternalObjectMap().ContainsKey(key)) continue;   // already fixed
                    var mat = Build(slot, name, tex); if (mat == null) continue;
                    mi.AddRemap(key, mat); any = true;
                }
                if (any) { mi.SaveAndReimport(); changed++; }
                // L1: the fir/pine scans read silver-blue under the cool light: darker green needles, warm bark, no shine
                if (Regex.IsMatch(name, "^(fir_|pine_|tree_small)"))
                    foreach (var m in mi.GetExternalObjectMap().Values.OfType<Material>())
                    {
                        bool leaf = m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > 0.5f;
                        m.SetColor("_BaseColor", leaf ? new Color(0.5f, 0.62f, 0.44f) : new Color(0.72f, 0.66f, 0.6f));
                        m.SetFloat("_Smoothness", 0.04f); EditorUtility.SetDirty(m); Tinted++;
                    }
            }
            AssetDatabase.SaveAssets();
            return changed;
        }

        static string Find(string[] tex, string prefix, string kind) =>
            tex.FirstOrDefault(f => Path.GetFileName(f).StartsWith(prefix + "_" + kind + "_"));

        static Material Build(string slot, string model, string[] tex)
        {
            // texture prefix = material name (multi-material models: quiver_tree_01_leaf), else the model name.
            // L1 (2026-12-03): tree slots are often named differently from their textures (fir_sapling: slots did not match
            // "fir_sapling_twigs_diff" -> the trees kept half-linked silver materials). Fallbacks: a slot word in the file
            // name, then leaf-like vs bark-like, then the model name.
            string pre = Find(tex, slot, "diff") != null ? slot : null;
            var diffs = tex.Where(f => Path.GetFileName(f).Contains("_diff_")).ToArray();
            string Stem(string f) { var n = Path.GetFileName(f); return n.Substring(0, n.IndexOf("_diff_")); }
            if (pre == null)
            {
                var words = slot.ToLowerInvariant().Split('_', '.', ' ', '-').Where(wd => wd.Length > 2 && wd != "material" && !model.Contains(wd)).ToArray();
                var hit = diffs.FirstOrDefault(f => words.Any(wd => Path.GetFileName(f).ToLowerInvariant().Contains("_" + wd)));
                bool leafy = Regex.IsMatch(slot.ToLowerInvariant(), "leaf|leaves|twig|needle|foliage|branches_?alpha|card");
                bool barky = Regex.IsMatch(slot.ToLowerInvariant(), "bark|trunk|branch|wood|stem");
                if (hit == null && leafy) hit = diffs.FirstOrDefault(f => Regex.IsMatch(Path.GetFileName(f), "leaf|leaves|twig|needle"));
                if (hit == null && barky) hit = diffs.FirstOrDefault(f => Regex.IsMatch(Path.GetFileName(f), "bark|trunk|branch"));
                if (hit != null) pre = Stem(hit);
            }
            if (pre == null) pre = Find(tex, model, "diff") != null ? model : (diffs.Length == 1 ? Stem(diffs[0]) : null);
            if (pre == null) { Debug.LogWarning($"[polyhaven] {model}: no texture for slot '{slot}' (have {string.Join(", ", diffs.Select(Path.GetFileName))})"); return null; }
            var diff = Find(tex, pre, "diff"); if (diff == null) return null;
            var alpha = Find(tex, pre, "alpha");
            var nor = tex.FirstOrDefault(f => Path.GetFileName(f).StartsWith(pre + "_nor_gl_") && !f.EndsWith(".exr"));
            var path = $"{Out}/{slot}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
            Texture2D baseMap = alpha != null ? Merge(diff, alpha, $"{Out}/{slot}_diffalpha.png") : AssetDatabase.LoadAssetAtPath<Texture2D>(diff);
            mat.SetTexture("_BaseMap", baseMap); mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.12f); mat.SetFloat("_Metallic", 0f);
            if (nor != null)
            {
                if (AssetImporter.GetAtPath(nor) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
                mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(nor)); mat.EnableKeyword("_NORMALMAP");
            }
            if (alpha != null)
            {
                mat.SetFloat("_AlphaClip", 1f); mat.SetFloat("_Cutoff", 0.45f); mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetFloat("_Cull", 0f); mat.doubleSidedGI = true;   // leaves: both sides
                mat.SetOverrideTag("RenderType", "TransparentCutout"); mat.renderQueue = 2450;
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>diff RGB + alpha-map grey -> one RGBA png (saved once, reused).</summary>
        static Texture2D Merge(string diff, string alpha, string outPath)
        {
            if (File.Exists(outPath)) return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
            var d = Readable(diff); var a = Readable(alpha);
            if (d == null || a == null) return AssetDatabase.LoadAssetAtPath<Texture2D>(diff);
            int w = Mathf.Min(d.width, 2048), h = Mathf.Min(d.height, 2048);
            var res = new Texture2D(w, h, TextureFormat.RGBA32, true);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                var c = d.GetPixelBilinear(u, v); c.a = a.GetPixelBilinear(u, v).grayscale; px[y * w + x] = c;
            }
            res.SetPixels(px); res.Apply();
            File.WriteAllBytes(outPath, res.EncodeToPNG());
            Object.DestroyImmediate(res); Object.DestroyImmediate(d); Object.DestroyImmediate(a);
            AssetDatabase.ImportAsset(outPath);
            if (AssetImporter.GetAtPath(outPath) is TextureImporter ti) { ti.alphaIsTransparency = true; ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.45f; ti.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        }

        /// <summary>Copy of a texture file the CPU can read (works whatever the importer settings are).</summary>
        static Texture2D Readable(string file)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            return t.LoadImage(File.ReadAllBytes(file)) ? t : null;
        }
    }
}
