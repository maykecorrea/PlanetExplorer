using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Sincronizador Plug & Play 1-Clique para as novas entregas do Mayke:
    /// Basta soltar qualquer .glb (sem _shaded), .png/.jpg 2D ou o .mp4 pós-boss dentro de:
    ///   D:\Planet Discover\BlenderSource\CENARIO\PRIMEIRA FAZE\ENTREGAS_NOVAS\
    /// e clicar no menu abaixo — tudo é convertido, importado e encaixado automaticamente nos 3 mapas!
    /// </summary>
    public static class KharDunAssetDropInSyncer
    {
        public const string DropInDir = @"D:\Planet Discover\BlenderSource\CENARIO\PRIMEIRA FAZE\ENTREGAS_NOVAS";
        public const string BlenderExe = @"D:\Planet Discover\Blender\blender-3.3.21-windows-x64\blender.exe";
        public const string BlenderDropInScript = @"D:\Planet Discover\BlenderSource\Scripts\convert_khardun_dropin_glbs.py";

        [MenuItem("Planet Discover/Khar-Dûn/Sincronizar Novos Assets 3D, 2D e Vídeo (ENTREGAS_NOVAS)")]
        public static void SyncDropInAssetsAndRebuildScenes()
        {
            Directory.CreateDirectory(DropInDir);

            // 1. Converte quaisquer .glb (sem _shaded) via Blender 3.3.21 -> Resources/Models/KharDun/*.fbx
            if (File.Exists(BlenderExe) && File.Exists(BlenderDropInScript))
            {
                var psi = new ProcessStartInfo
                {
                    FileName = BlenderExe,
                    Arguments = $"--background --python \"{BlenderDropInScript}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (var p = Process.Start(psi))
                {
                    p?.WaitForExit();
                }
            }

            // 2. Copia artes 2D (ícones e retratos) e o vídeo .mp4 pós-boss para os caminhos oficiais
            int copied2D = 0;
            int copiedVideos = 0;
            foreach (string file in Directory.GetFiles(DropInDir, "*.*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                string fileName = Path.GetFileName(file);
                string lowName = fileName.ToLowerInvariant();

                if (ext == ".mp4")
                {
                    string dstDir = Path.Combine(Application.streamingAssetsPath, "Videos");
                    Directory.CreateDirectory(dstDir);
                    string targetName = lowName.Contains("cenario") || lowName.Contains("boss") || lowName.Contains("colosso") || lowName.Contains("ending")
                        ? "khardun_cenarioC_ending.mp4"
                        : fileName;
                    File.Copy(file, Path.Combine(dstDir, targetName), overwrite: true);
                    copiedVideos++;
                }
                else if (ext == ".png" || ext == ".jpg")
                {
                    bool isPortrait = lowName.StartsWith("portrait_");
                    string dstDir = isPortrait
                        ? Path.Combine(Application.dataPath, "Resources", "Textures", "UI", "Portraits")
                        : Path.Combine(Application.dataPath, "Resources", "Textures", "UI", "Items");
                    Directory.CreateDirectory(dstDir);
                    File.Copy(file, Path.Combine(dstDir, fileName), overwrite: true);
                    copied2D++;
                }
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 3. Re-monta automaticamente as 3 cenas substituindo os cubos placeholders pelos novos modelos 3D reais!
            KharDunFullSceneDresser.DressAllThreeKharDunScenesInternal();

            Debug.Log($"[KharDunAssetDropInSyncer] Sincronização concluída! 2D copiados: {copied2D} | Vídeos copiados: {copiedVideos} | 3 cenas atualizadas.");
        }
    }
}
