using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Garante importação limpa (Editor & WebGL) dos clipes de voz offline em Assets/Resources/Audio/Voices/:
    /// - Force To Mono ativado
    /// - Load Type = DecompressOnLoad (0 latência na fala de limite/diálogo e WebGL-safe)
    /// - Load In Background desativado
    /// </summary>
    public class AudioImportPostprocessor : AssetPostprocessor
    {
        private void OnPreprocessAudio()
        {
            if (string.IsNullOrEmpty(assetPath)) return;
            string normalized = assetPath.Replace('\\', '/');
            if (!normalized.Contains("Resources/Audio/Voices/")) return;

            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = true;
            importer.loadInBackground = false;

            var defaultSettings = importer.defaultSampleSettings;
            defaultSettings.loadType = AudioClipLoadType.DecompressOnLoad;
            defaultSettings.preloadAudioData = true;
            importer.defaultSampleSettings = defaultSettings;

            var webglSettings = importer.GetOverrideSampleSettings("WebGL");
            webglSettings.loadType = AudioClipLoadType.DecompressOnLoad;
            webglSettings.compressionFormat = AudioCompressionFormat.AAC;
            importer.SetOverrideSampleSettings("WebGL", webglSettings);
        }
    }
}
