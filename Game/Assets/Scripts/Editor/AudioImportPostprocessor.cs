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

            if (normalized.Contains("Resources/Audio/BGM/"))
            {
                var bgmImporter = (AudioImporter)assetImporter;
                bgmImporter.forceToMono = false;
                bgmImporter.loadInBackground = true;

                var bgmDefault = bgmImporter.defaultSampleSettings;
                bgmDefault.loadType = AudioClipLoadType.Streaming;
                bgmDefault.compressionFormat = AudioCompressionFormat.Vorbis;
                bgmDefault.quality = 0.85f;
                bgmDefault.preloadAudioData = false;
                bgmImporter.defaultSampleSettings = bgmDefault;

                var bgmStandalone = bgmImporter.GetOverrideSampleSettings("Standalone");
                bgmStandalone.loadType = AudioClipLoadType.Streaming;
                bgmStandalone.compressionFormat = AudioCompressionFormat.Vorbis;
                bgmStandalone.quality = 0.85f;
                bgmStandalone.preloadAudioData = false;
                bgmImporter.SetOverrideSampleSettings("Standalone", bgmStandalone);
                return;
            }

            if (normalized.Contains("Resources/Audio/SFX/ambience/") || normalized.Contains("Resources/Audio/VaelMora/amb_"))
            {
                var ambImporter = (AudioImporter)assetImporter;
                ambImporter.forceToMono = false;
                ambImporter.loadInBackground = true;
                var ambDefault = ambImporter.defaultSampleSettings;
                ambDefault.loadType = AudioClipLoadType.Streaming;
                ambDefault.compressionFormat = AudioCompressionFormat.Vorbis;
                ambDefault.quality = 0.78f;
                ambDefault.preloadAudioData = false;
                ambImporter.defaultSampleSettings = ambDefault;
                return;
            }

            if (normalized.Contains("Resources/Audio/SFX/conquest/"))
            {
                var conquestImporter = (AudioImporter)assetImporter;
                // Preserve existing per-clip forceToMono so mono combat/weapon clips stay mono and stereo UI/order clips stay stereo.
                conquestImporter.loadInBackground = false;
                var cqDefault = conquestImporter.defaultSampleSettings;
                if (cqDefault.loadType == AudioClipLoadType.Streaming)
                    cqDefault.loadType = AudioClipLoadType.CompressedInMemory;
                cqDefault.compressionFormat = AudioCompressionFormat.Vorbis;
                cqDefault.quality = 0.75f;
                cqDefault.preloadAudioData = true;
                conquestImporter.defaultSampleSettings = cqDefault;
                return;
            }

            if (normalized.Contains("Resources/Audio/SFX/monsters_")
                || normalized.Contains("Resources/Audio/SFX/mystic_general/")
                || normalized.Contains("Resources/Audio/SFX/Mounts/")
                || normalized.Contains("Resources/Audio/VaelMora/"))
            {
                var sfxImporter = (AudioImporter)assetImporter;
                bool isMountSfx = normalized.Contains("Resources/Audio/SFX/Mounts/");
                bool keepStereo = normalized.Contains("monsters_sm/")
                    || normalized.Contains("monsters_secret/")
                    || normalized.Contains("mystic_general/")
                    || isMountSfx;
                sfxImporter.forceToMono = !keepStereo;
                sfxImporter.loadInBackground = false;
                var sfxDefault = sfxImporter.defaultSampleSettings;
                if (!isMountSfx || sfxDefault.loadType == AudioClipLoadType.Streaming)
                    sfxDefault.loadType = AudioClipLoadType.CompressedInMemory;
                sfxDefault.compressionFormat = AudioCompressionFormat.Vorbis;
                sfxDefault.quality = 0.75f;
                sfxDefault.preloadAudioData = true;
                sfxImporter.defaultSampleSettings = sfxDefault;
                return;
            }

            if (!normalized.Contains("Resources/Audio/Voices/")) return;

            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = true;
            importer.loadInBackground = false;

            var defaultSettings = importer.defaultSampleSettings;
            defaultSettings.loadType = AudioClipLoadType.DecompressOnLoad;
            defaultSettings.preloadAudioData = true;
            importer.defaultSampleSettings = defaultSettings;

            // Desktop Nativo (Windows / macOS / Linux): Vorbis HQ comprimido em memória (leve na RAM e zero stutter)
            var standaloneSettings = importer.GetOverrideSampleSettings("Standalone");
            standaloneSettings.loadType = AudioClipLoadType.CompressedInMemory;
            standaloneSettings.compressionFormat = AudioCompressionFormat.Vorbis;
            standaloneSettings.quality = 0.85f;
            standaloneSettings.preloadAudioData = true;
            importer.SetOverrideSampleSettings("Standalone", standaloneSettings);

            var webglSettings = importer.GetOverrideSampleSettings("WebGL");
            webglSettings.loadType = AudioClipLoadType.DecompressOnLoad;
            webglSettings.compressionFormat = AudioCompressionFormat.AAC;
            importer.SetOverrideSampleSettings("WebGL", webglSettings);
        }
    }
}
