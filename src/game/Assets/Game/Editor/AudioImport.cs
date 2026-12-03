using UnityEditor;
using UnityEngine;

namespace TypeO.EditorTools
{
    /// <summary>Music and ambience stream from disk (a 3 min track would cost ~25 MB RAM decompressed); short sfx stay in memory.</summary>
    public sealed class AudioImport : AssetPostprocessor
    {
        public override uint GetVersion() => 1;

        void OnPreprocessAudio()
        {
            var p = assetPath.Replace('\\', '/');
            if (!(assetImporter is AudioImporter ai) || !p.Contains("/Resources/Audio/")) return;
            var s = ai.defaultSampleSettings;
            if (p.Contains("/music_") || p.Contains("/amb_")) { s.loadType = AudioClipLoadType.Streaming; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.6f; }
            else { s.loadType = AudioClipLoadType.DecompressOnLoad; }
            ai.defaultSampleSettings = s;
        }
    }
}
