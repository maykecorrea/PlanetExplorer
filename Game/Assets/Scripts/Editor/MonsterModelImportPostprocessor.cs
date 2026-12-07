using System;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Importação automática dos Monstros 3D (Assets/Resources/Models/Monsters/monster_*.fbx):
    /// - Rig Legacy (componente Animation) leve e 100% WebGL-safe com 6 clipes nomeados limpos:
    ///   Idle (Loop), Walk (Loop), Attack (Once), Skill (Once), Hit (Once) e Death (ClampForever).
    /// - Materiais PBR URP Lit importados automaticamente com texturas normais em Resources/Textures/Monsters/.
    /// </summary>
    public sealed class MonsterModelImportPostprocessor : AssetPostprocessor
    {
        private const string MonsterModelsFolder = "Assets/Resources/Models/Monsters/";
        private const string MonsterTexturesFolder = "Assets/Resources/Textures/Monsters/";

        private static readonly string[] LoopClips = { "Idle", "Walk", "Run" };
        /// <summary>Modelos com <c>ReweightSole</c>/<c>SpikeLegs</c> no MonsterLegRigCatalog (pesos refeitos numa cópia da malha).</summary>
        public static readonly string[] ReadableForSoleReweight = { "monster_slag_hound", "monster_shroom_warden", "monster_venom_stalker", "monster_photon_scorpion" };

        private void OnPreprocessModel()
        {
            string norm = assetPath.Replace("\\", "/");
            if (!norm.StartsWith(MonsterModelsFolder, StringComparison.OrdinalIgnoreCase)) return;

            var importer = (ModelImporter)assetImporter;
            // Rigs Legacy com ossos exportados do Blender 3.3.21 devem manter bakeAxisConversion = false
            // para evitar dupla rotação de +90° X nos keyframes do Dragão/Hidra Mecânica!
            importer.bakeAxisConversion = false;
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.importAnimation = true;
            importer.generateAnimations = ModelImporterGenerateAnimations.GenerateAnimations;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.importCameras = false;
            importer.importLights = false;
            // round 5: rigs cuja sola é repesada em runtime (ProceduralQuadrupedRig.ReweightSoles) precisam de Read/Write
            importer.isReadable = Array.IndexOf(ReadableForSoleReweight, System.IO.Path.GetFileNameWithoutExtension(norm)) >= 0;
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            importer.optimizeMeshPolygons = true;
            importer.optimizeMeshVertices = true;
        }

        private void OnPreprocessAnimation()
        {
            string norm = assetPath.Replace("\\", "/");
            if (!norm.StartsWith(MonsterModelsFolder, StringComparison.OrdinalIgnoreCase)) return;

            var importer = (ModelImporter)assetImporter;
            var clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;

            for (int i = 0; i < clips.Length; i++)
            {
                string shortName = CleanTakeName(clips[i].name);
                bool isLoop = Array.IndexOf(LoopClips, shortName) >= 0;
                bool isDeath = string.Equals(shortName, "Death", StringComparison.OrdinalIgnoreCase);

                clips[i].name = shortName;
                clips[i].loopTime = isLoop;
                clips[i].wrapMode = isLoop ? WrapMode.Loop : (isDeath ? WrapMode.ClampForever : WrapMode.Once);
            }
            importer.clipAnimations = clips;
        }

        private void OnPreprocessTexture()
        {
            string norm = assetPath.Replace("\\", "/");
            if (!norm.StartsWith(MonsterTexturesFolder, StringComparison.OrdinalIgnoreCase)) return;

            var importer = (TextureImporter)assetImporter;
            string lower = norm.ToLowerInvariant();
            if (lower.Contains("normal") || lower.Contains("nrm"))
            {
                importer.textureType = TextureImporterType.NormalMap;
            }
            else
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
            }
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.Compressed;
        }

        public static string CleanTakeName(string takeName)
        {
            if (string.IsNullOrEmpty(takeName)) return takeName;
            int bar = takeName.LastIndexOf('|');
            string s = bar >= 0 ? takeName.Substring(bar + 1) : takeName;
            // Remove prefixos comuns de Blender NLA (ex: "Armature|Idle" -> "Idle")
            if (s.EndsWith(".001", StringComparison.Ordinal)) s = s.Substring(0, s.Length - 4);
            return s.Trim();
        }
    }
}
