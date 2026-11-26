using UnityEditor;
using UnityEngine;

namespace OCoveiro.EditorTools
{
    /// <summary>
    /// Configura a importação dos sons automaticamente:
    /// - Música e ambiente (music_*, amb_*): tocados direto do disco (Streaming), comprimidos.
    /// - Efeitos curtos: descomprimidos na memória (tocam sem atraso).
    /// </summary>
    public class AudioImportSettings : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/Resources/Audio/")) return;
            var importer = (AudioImporter)assetImporter;
            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            bool longSound = file.StartsWith("music_") || file.StartsWith("amb_");

            var settings = importer.defaultSampleSettings;
            if (longSound)
            {
                settings.loadType = AudioClipLoadType.Streaming;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.6f;
            }
            else
            {
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.ADPCM;
            }
            importer.defaultSampleSettings = settings;
            importer.forceToMono = !longSound;
            importer.loadInBackground = longSound;
        }
    }
}
