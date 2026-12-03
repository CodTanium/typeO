using UnityEditor;

namespace TypeO.EditorTools
{
    /// <summary>
    /// Import rule for the owner's Asset Store packs (2026-12-03): some ship 4K-8K textures (about 1 GB per monster).
    /// From the isometric camera a monster is never more than ~300 px tall, so textures are capped at 1024 (UI-size
    /// sprite sheets at 2048): fast imports, a small build, same look. The source files stay untouched in the cache.
    /// </summary>
    public sealed class StoreImport : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        /// <summary>Rigged store characters without own clips: import as Humanoid so the UAL library can animate them.</summary>
        public static bool BorrowsUal(string p)
        {
            p = p.Replace('\\', '/');
            if (!p.Contains("/ThirdParty/Store/")) return false;
            var f = System.IO.Path.GetFileNameWithoutExtension(p);
            return f == "One_Eye" || f == "BookHeadMonster" || (p.Contains("low-poly-monster-character-pack") && (f == "Skeleton" || f.StartsWith("Skell_") || f == "Minotaur" || f == "Orc" || f == "WereWolf"));
        }

        void OnPreprocessModel()
        {
            if (!BorrowsUal(assetPath) || !(assetImporter is ModelImporter mi)) return;
            mi.animationType = ModelImporterAnimationType.Human; mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        }

        void OnPreprocessTexture()
        {
            var p = assetPath.Replace('\\', '/');
            if (!p.Contains("/ThirdParty/Store/") || !(assetImporter is TextureImporter ti)) return;
            int cap = p.ToLowerInvariant().Contains("vfx") || p.ToLowerInvariant().Contains("spritesheet") ? 2048 : 1024;
            if (ti.maxTextureSize > cap) ti.maxTextureSize = cap;
        }
    }
}
