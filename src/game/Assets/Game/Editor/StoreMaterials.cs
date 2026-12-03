using System.IO;
using UnityEditor;
using UnityEngine;

namespace TypeO.EditorTools
{
    /// <summary>
    /// Asset Store packs (tools/import-store.ps1, 2026-12-03) ship materials for Unity's old built-in pipeline (Standard,
    /// Legacy, or their own shaders that we skip): in URP they draw pink. This switches every such material under
    /// Assets/ThirdParty/Store to URP Lit and carries the textures over (read from the saved data, so it also works when
    /// the original shader is missing): _MainTex/_Albedo -> _BaseMap, _Color -> _BaseColor, normal, emission, metallic,
    /// cutout. Edits the pack's own .mat in place (the pack stays outside git). Menu Tools > typeO > Fix Store Materials.
    /// </summary>
    public static class StoreMaterials
    {
        public static int Converted;

        [MenuItem("Tools/typeO/Fix Store Materials")]
        public static void Menu() => Debug.Log($"[store] {Fix()} materials converted to URP");

        public static int Fix()
        {
            const string root = "Assets/ThirdParty/Store";
            if (!AssetDatabase.IsValidFolder(root)) return 0;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            int n = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { root }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(g);
                    var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m == null || m.shader == lit || (m.shader != null && m.shader.name.StartsWith("Universal Render Pipeline"))) continue;
                    if (m.shader != null && (m.shader.name.Contains("Particle") || m.shader.name.Contains("Sprite") || m.shader.name.Contains("Skybox"))) { ToParticle(m); n++; continue; }
                    // read what the old material saved (works even if its shader is gone)
                    var so = new SerializedObject(m);
                    Texture main = Tex(so, "_MainTex", "_Albedo", "_BaseMap", "_BaseColorMap", "_Diffuse", "_MainTexture", "_Texture"), nrm = Tex(so, "_BumpMap", "_NormalMap", "_Normal"),
                        emi = Tex(so, "_EmissionMap", "_Emission"), met = Tex(so, "_MetallicGlossMap", "_MetallicMap", "_MaskMap"), occ = Tex(so, "_OcclusionMap", "_AO");
                    Color col = Col(so, "_Color", Color.white), ecol = Col(so, "_EmissionColor", Color.black);
                    float cutoff = Flt(so, "_Cutoff", -1f), mode = Flt(so, "_Mode", 0f), gloss = Flt(so, "_Glossiness", 0.3f);
                    if (main == null) main = AnyTex(so);   // custom shaders: take the first texture they had
                    m.shader = lit;
                    if (main != null) m.SetTexture("_BaseMap", main);
                    m.SetColor("_BaseColor", col.maxColorComponent < 0.02f ? Color.white : col);
                    if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.EnableKeyword("_NORMALMAP"); }
                    if (met != null) { m.SetTexture("_MetallicGlossMap", met); m.EnableKeyword("_METALLICSPECGLOSSMAP"); }
                    if (occ != null) { m.SetTexture("_OcclusionMap", occ); m.EnableKeyword("_OCCLUSIONMAP"); }
                    m.SetFloat("_Smoothness", Mathf.Clamp(gloss, 0f, 0.6f));
                    if (emi != null || ecol.maxColorComponent > 0.05f)
                    {
                        if (emi != null) m.SetTexture("_EmissionMap", emi);
                        m.SetColor("_EmissionColor", emi != null && ecol.maxColorComponent < 0.05f ? Color.white : ecol);
                        m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    }
                    if (cutoff >= 0f && (mode == 1f || path.ToLower().Contains("leaf") || path.ToLower().Contains("leaves") || m.name.ToLower().Contains("leaf")))
                    {
                        m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", Mathf.Clamp(cutoff, 0.2f, 0.7f)); m.EnableKeyword("_ALPHATEST_ON");
                        m.SetFloat("_Cull", 0f); m.doubleSidedGI = true;   // leaf cards: both sides
                    }
                    m.enableInstancing = true;
                    EditorUtility.SetDirty(m); n++;
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            AssetDatabase.SaveAssets();
            Converted += n;
            return n;
        }

        static void ToParticle(Material m)
        {
            var so = new SerializedObject(m); var t = Tex(so, "_MainTex", "_BaseMap"); var c = Col(so, "_TintColor", Col(so, "_Color", Color.white));
            m.shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (t != null) m.SetTexture("_BaseMap", t);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f);   // transparent, additive
            EditorUtility.SetDirty(m);
        }

        static SerializedProperty Saved(SerializedObject so, string list) => so.FindProperty("m_SavedProperties." + list);

        static Texture Tex(SerializedObject so, params string[] names)
        {
            var arr = Saved(so, "m_TexEnvs"); if (arr == null) return null;
            foreach (var want in names)
                for (int i = 0; i < arr.arraySize; i++)
                {
                    var e = arr.GetArrayElementAtIndex(i);
                    if (e.FindPropertyRelative("first").stringValue != want) continue;
                    var t = e.FindPropertyRelative("second.m_Texture").objectReferenceValue as Texture;
                    if (t != null) return t;
                }
            return null;
        }

        static Texture AnyTex(SerializedObject so)
        {
            var arr = Saved(so, "m_TexEnvs"); if (arr == null) return null;
            for (int i = 0; i < arr.arraySize; i++)
            {
                var e = arr.GetArrayElementAtIndex(i);
                var n = e.FindPropertyRelative("first").stringValue.ToLower();
                if (n.Contains("normal") || n.Contains("bump") || n.Contains("mask") || n.Contains("noise")) continue;
                if (e.FindPropertyRelative("second.m_Texture").objectReferenceValue is Texture t) return t;
            }
            return null;
        }

        static Color Col(SerializedObject so, string name, Color dflt)
        {
            var arr = Saved(so, "m_Colors"); if (arr == null) return dflt;
            for (int i = 0; i < arr.arraySize; i++) { var e = arr.GetArrayElementAtIndex(i); if (e.FindPropertyRelative("first").stringValue == name) return e.FindPropertyRelative("second").colorValue; }
            return dflt;
        }

        static float Flt(SerializedObject so, string name, float dflt)
        {
            var arr = Saved(so, "m_Floats"); if (arr == null) return dflt;
            for (int i = 0; i < arr.arraySize; i++) { var e = arr.GetArrayElementAtIndex(i); if (e.FindPropertyRelative("first").stringValue == name) return e.FindPropertyRelative("second").floatValue; }
            return dflt;
        }
    }
}
