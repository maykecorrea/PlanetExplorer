using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Configura automaticamente o personagem principal (Hero_Male_Base.fbx) e todas as animações Mixamo
    /// em Assets/Resources/Animations/Hero/ como Humanoid com Avatar compartilhado, Loop/Root Bake limpos
    /// (zero flutuação/torção) e Materiais URP Lit com texturas extraídas.
    /// </summary>
    public class HeroModelAndAnimationImporter : AssetPostprocessor
    {
        public const string HeroModelPath = "Assets/Resources/Models/Characters/Hero_Male_Base.fbx";
        public const string HeroFemaleModelPath = "Assets/Resources/Models/Characters/Hero_Female_Base.fbx";
        public const string HeroTPoseAvatarPath = "Assets/Resources/Animations/Hero/Hero_TPose_Avatar.fbx";
        public const string MixamoTPoseAvatarPath = "Assets/Resources/Animations/Hero/Mixamo_TPose_Avatar.fbx";
        public const string HeroTexturesDir = "Assets/Resources/Models/Characters/Textures";
        public const string HeroPbrDir = "Assets/Resources/Models/Characters/Textures/HeroPBR";
        public const string HeroPbrV2Dir = "Assets/Resources/Textures/HeroPBR_V2";
        public const string RosterPbrDir = "Assets/Resources/Models/Characters/Textures/RosterPBR";
        public const string HeroMaterialsDir = "Assets/Resources/Models/Characters/Materials";
        public const string HeroMaleV2MatName = "Mat_Hero_Male_V2";
        public const string HeroFemaleV2MatName = "Mat_Hero_Female_V2";
        public const string HeroMaleFaceMatName = "Mat_Hero_Male_Base_Face";
        public const string HeroFemaleFaceMatName = "Mat_Hero_Female_Base_Face";
        private const string ModularBodyPbrShaderName = "PlanetDiscover/Characters/ModularBodyPBR";
        public const string ArcanaClassesDir = "Assets/Resources/Models/Characters/Classes";
        public const string ArcanaClassTexturesDir = "Assets/Resources/Models/Characters/Classes/Textures";
        public const string ArcanaClassMaterialsDir = "Assets/Resources/Models/Characters/Classes/Materials";
        public const string LegendariesDir = "Assets/Resources/Models/Characters/Legendaries";
        public const string LegendaryTexturesDir = "Assets/Resources/Models/Characters/Legendaries/Textures";
        public const string LegendaryMaterialsDir = "Assets/Resources/Models/Characters/Legendaries/Materials";
        public const string HeroAnimFolder = "Assets/Resources/Animations/Hero";

        private static bool _syncingHeroV2;

        internal static bool IsFaceMaterialName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string clean = name;
            while (true)
            {
                int idx = clean.IndexOf("(Instance)", StringComparison.OrdinalIgnoreCase);
                if (idx < 0) break;
                clean = clean.Remove(idx, "(Instance)".Length);
            }
            return clean.TrimEnd().EndsWith("_Face", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool ShouldPreserveFaceMaterial(Material mat)
        {
            if (mat == null) return false;
            if (mat.shader != null && string.Equals(mat.shader.name, ModularBodyPbrShaderName, StringComparison.Ordinal))
                return true;
            return IsFaceMaterialName(mat.name);
        }

        private static void EnsureFaceSlotRemap(ModelImporter imp, string matDir, string charId)
        {
            if (imp == null || string.IsNullOrEmpty(matDir) || string.IsNullOrEmpty(charId)) return;
            string faceMatName = $"Mat_{charId}_Face";
            var faceMat = AssetDatabase.LoadAssetAtPath<Material>($"{matDir}/{faceMatName}.mat");
            if (faceMat != null)
            {
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), faceMatName), faceMat);
            }
        }

        private void OnPreprocessTexture()
        {
            var texImporter = assetImporter as TextureImporter;
            if (texImporter == null) return;

            string norm = assetPath.Replace("\\", "/");
            bool isHeroPbrV2 = norm.StartsWith(HeroPbrV2Dir + "/", StringComparison.OrdinalIgnoreCase);
            if (isHeroPbrV2)
            {
                ConfigureHeroPbrV2TextureImporter(texImporter, norm);
                return;
            }

            bool isHeroPbr = norm.StartsWith(HeroPbrDir + "/", StringComparison.OrdinalIgnoreCase);
            bool isRosterPbr = norm.StartsWith(RosterPbrDir + "/", StringComparison.OrdinalIgnoreCase);
            bool isClassPbr = norm.StartsWith(ArcanaClassTexturesDir + "/", StringComparison.OrdinalIgnoreCase);
            bool isLegendaryPbr = norm.StartsWith(LegendaryTexturesDir + "/", StringComparison.OrdinalIgnoreCase);
            if (!isHeroPbr && !isRosterPbr && !isClassPbr && !isLegendaryPbr)
                return;

            if (norm.EndsWith("_face_mask.png", StringComparison.OrdinalIgnoreCase))
            {
                texImporter.textureType = TextureImporterType.Default;
                texImporter.sRGBTexture = false;
                texImporter.maxTextureSize = 2048;
                texImporter.wrapMode = TextureWrapMode.Clamp;
                texImporter.alphaSource = TextureImporterAlphaSource.FromInput;
                texImporter.alphaIsTransparency = false;
                texImporter.anisoLevel = 8;
            }
            else if (norm.EndsWith("_face_emissive.png", StringComparison.OrdinalIgnoreCase))
            {
                texImporter.textureType = TextureImporterType.Default;
                texImporter.sRGBTexture = true;
                texImporter.maxTextureSize = 1024;
                texImporter.wrapMode = TextureWrapMode.Clamp;
                texImporter.anisoLevel = 4;
            }
            else if (norm.EndsWith("_normal.png", StringComparison.OrdinalIgnoreCase))
            {
                texImporter.textureType = TextureImporterType.NormalMap;
                texImporter.sRGBTexture = false;
                texImporter.maxTextureSize = 1024;
                texImporter.wrapMode = TextureWrapMode.Repeat;
                texImporter.anisoLevel = 4;
            }
            else if (norm.EndsWith("_albedo.png", StringComparison.OrdinalIgnoreCase))
            {
                texImporter.textureType = TextureImporterType.Default;
                texImporter.sRGBTexture = true;
                texImporter.maxTextureSize = 2048;
                texImporter.wrapMode = TextureWrapMode.Repeat;
                texImporter.filterMode = FilterMode.Trilinear;
                texImporter.anisoLevel = 8;
            }
            else if (norm.EndsWith("_metallic_smoothness.png", StringComparison.OrdinalIgnoreCase))
            {
                texImporter.textureType = TextureImporterType.Default;
                texImporter.sRGBTexture = false;
                texImporter.maxTextureSize = 1024;
                texImporter.wrapMode = TextureWrapMode.Repeat;
                texImporter.alphaSource = TextureImporterAlphaSource.FromInput;
                texImporter.alphaIsTransparency = false;
                texImporter.anisoLevel = 4;
            }
            else if (norm.EndsWith("_occlusion.png", StringComparison.OrdinalIgnoreCase))
            {
                texImporter.textureType = TextureImporterType.Default;
                texImporter.sRGBTexture = false;
                texImporter.maxTextureSize = 1024;
                texImporter.wrapMode = TextureWrapMode.Repeat;
                texImporter.anisoLevel = 4;
            }
            else if (norm.EndsWith("_emissive.png", StringComparison.OrdinalIgnoreCase))
            {
                texImporter.textureType = TextureImporterType.Default;
                texImporter.sRGBTexture = true;
                texImporter.maxTextureSize = 1024;
                texImporter.wrapMode = TextureWrapMode.Repeat;
                texImporter.anisoLevel = 4;
            }
        }

        private static bool ConfigureHeroPbrV2TextureImporter(TextureImporter texImporter, string normPath)
        {
            bool dirty = false;
            bool isFaceTex = normPath.IndexOf("_face_", StringComparison.OrdinalIgnoreCase) >= 0;
            int nonAlbedoMaxSize = isFaceTex ? 2048 : 1024;
            if (normPath.EndsWith("_face_mask.png", StringComparison.OrdinalIgnoreCase))
            {
                if (texImporter.textureType != TextureImporterType.Default || texImporter.sRGBTexture || texImporter.maxTextureSize != 2048
                    || texImporter.wrapMode != TextureWrapMode.Clamp || texImporter.alphaSource != TextureImporterAlphaSource.FromInput
                    || texImporter.alphaIsTransparency)
                {
                    texImporter.textureType = TextureImporterType.Default;
                    texImporter.sRGBTexture = false;
                    texImporter.maxTextureSize = 2048;
                    texImporter.wrapMode = TextureWrapMode.Clamp;
                    texImporter.alphaSource = TextureImporterAlphaSource.FromInput;
                    texImporter.alphaIsTransparency = false;
                    texImporter.anisoLevel = 8;
                    dirty = true;
                }
            }
            else if (normPath.EndsWith("_face_emissive.png", StringComparison.OrdinalIgnoreCase))
            {
                if (texImporter.textureType != TextureImporterType.Default || !texImporter.sRGBTexture || texImporter.maxTextureSize != 1024
                    || texImporter.wrapMode != TextureWrapMode.Clamp)
                {
                    texImporter.textureType = TextureImporterType.Default;
                    texImporter.sRGBTexture = true;
                    texImporter.maxTextureSize = 1024;
                    texImporter.wrapMode = TextureWrapMode.Clamp;
                    texImporter.anisoLevel = 4;
                    dirty = true;
                }
            }
            else if (normPath.EndsWith("_normal.png", StringComparison.OrdinalIgnoreCase))
            {
                if (texImporter.textureType != TextureImporterType.NormalMap || texImporter.sRGBTexture || texImporter.maxTextureSize != nonAlbedoMaxSize
                    || (!isFaceTex && texImporter.wrapMode != TextureWrapMode.Repeat))
                {
                    texImporter.textureType = TextureImporterType.NormalMap;
                    texImporter.sRGBTexture = false;
                    texImporter.maxTextureSize = nonAlbedoMaxSize;
                    texImporter.wrapMode = isFaceTex ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                    dirty = true;
                }
            }
            else if (normPath.EndsWith("_albedo.png", StringComparison.OrdinalIgnoreCase))
            {
                if (texImporter.textureType != TextureImporterType.Default || !texImporter.sRGBTexture || texImporter.maxTextureSize != 2048
                    || (!isFaceTex && texImporter.wrapMode != TextureWrapMode.Repeat))
                {
                    texImporter.textureType = TextureImporterType.Default;
                    texImporter.sRGBTexture = true;
                    texImporter.maxTextureSize = 2048;
                    texImporter.wrapMode = isFaceTex ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                    dirty = true;
                }
            }
            else if (normPath.EndsWith("_metallic_smoothness.png", StringComparison.OrdinalIgnoreCase))
            {
                if (texImporter.textureType != TextureImporterType.Default || texImporter.sRGBTexture || texImporter.maxTextureSize != nonAlbedoMaxSize
                    || texImporter.alphaSource != TextureImporterAlphaSource.FromInput || texImporter.alphaIsTransparency)
                {
                    texImporter.textureType = TextureImporterType.Default;
                    texImporter.sRGBTexture = false;
                    texImporter.maxTextureSize = nonAlbedoMaxSize;
                    texImporter.wrapMode = isFaceTex ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                    texImporter.alphaSource = TextureImporterAlphaSource.FromInput;
                    texImporter.alphaIsTransparency = false;
                    dirty = true;
                }
            }
            else if (normPath.EndsWith("_roughness.png", StringComparison.OrdinalIgnoreCase)
                     || normPath.EndsWith("_metallic.png", StringComparison.OrdinalIgnoreCase)
                     || normPath.EndsWith("_occlusion.png", StringComparison.OrdinalIgnoreCase))
            {
                if (texImporter.textureType != TextureImporterType.Default || texImporter.sRGBTexture || texImporter.maxTextureSize != nonAlbedoMaxSize
                    || (!isFaceTex && texImporter.wrapMode != TextureWrapMode.Repeat))
                {
                    texImporter.textureType = TextureImporterType.Default;
                    texImporter.sRGBTexture = false;
                    texImporter.maxTextureSize = nonAlbedoMaxSize;
                    texImporter.wrapMode = isFaceTex ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                    texImporter.anisoLevel = 4;
                    dirty = true;
                }
            }
            return dirty;
        }

        private Material OnAssignMaterialModel(Material material, Renderer renderer)
        {
            string norm = assetPath.Replace("\\", "/");
            bool isMale = norm.Equals(HeroModelPath, StringComparison.OrdinalIgnoreCase);
            bool isFemale = norm.Equals(HeroFemaleModelPath, StringComparison.OrdinalIgnoreCase);
            if (!isMale && !isFemale)
                return null;

            // Preserve Slot 1 (*_Face) using PlanetDiscover/Characters/ModularBodyPBR — never overwrite with body V2 material
            if (material != null && IsFaceMaterialName(material.name))
            {
                string faceMatName = isFemale ? HeroFemaleFaceMatName : HeroMaleFaceMatName;
                var faceMat = AssetDatabase.LoadAssetAtPath<Material>($"{HeroMaterialsDir}/{faceMatName}.mat");
                return faceMat != null ? faceMat : null;
            }

            return EnsurePrincipalHeroV2Material(isFemale);
        }

        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            if (_syncingHeroV2 || importedAssets == null || importedAssets.Length == 0)
                return;

            bool touchedHeroV2 = false;
            for (int i = 0; i < importedAssets.Length; i++)
            {
                string p = importedAssets[i].Replace("\\", "/");
                if (p.StartsWith(HeroPbrV2Dir + "/", StringComparison.OrdinalIgnoreCase)
                    || p.Equals(HeroModelPath, StringComparison.OrdinalIgnoreCase)
                    || p.Equals(HeroFemaleModelPath, StringComparison.OrdinalIgnoreCase))
                {
                    touchedHeroV2 = true;
                    break;
                }
            }

            if (!touchedHeroV2)
                return;

            try
            {
                _syncingHeroV2 = true;
                EnsurePrincipalHeroV2Material(isFemale: false);
                EnsurePrincipalHeroV2Material(isFemale: true);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                _syncingHeroV2 = false;
            }
        }

        private static readonly string[] LoopKeywords =
        {
            "running", "parado", "idle", "andar", "walk", "run", "strafe",
            "correndo", "correndodelado", "dança", "danca", "afk", "ginga", "descendo", "negociando"
        };

        public static readonly string[] KharDunHumanoidFbxPaths =
        {
            "Assets/Resources/Models/KharDun/khardun_scout_weak.fbx",
            "Assets/Resources/Models/KharDun/khardun_scout_strong.fbx",
            "Assets/Resources/Models/KharDun/monster_colosso_pedra_general.fbx",
            "Assets/Resources/Models/KharDun/cavern_stone_monster.fbx",
            "Assets/Resources/Models/KharDun/npc_koor_dwarf_merchant.fbx",
            "Assets/Resources/Models/KharDun/npc_koor_miner_a.fbx",
            "Assets/Resources/Models/KharDun/npc_koor_scavenger_b.fbx",
        };

        private static bool IsKharDunHumanoidFbx(string normPath)
        {
            for (int i = 0; i < KharDunHumanoidFbxPaths.Length; i++)
                if (normPath.Equals(KharDunHumanoidFbxPaths[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        public static void ReimportAllCanonicalTPoseHumanoids()
        {
            var allPaths = new List<string> { HeroModelPath, HeroFemaleModelPath };
            allPaths.AddRange(KharDunHumanoidFbxPaths);
            foreach (string path in allPaths)
            {
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null) continue;
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.bakeAxisConversion = false;
                imp.humanDescription = new HumanDescription(); // Rebuild clean Avatar from new canonical T-Pose FBX!
                imp.SaveAndReimport();
                if (Array.IndexOf(HeroFingerMapper.HeroModelPaths, path) >= 0 && HeroFingerMapper.EnsureFingersMapped(imp))
                    imp.SaveAndReimport(); // o auto-mapper perde os 30 dedos (4 juntas por dedo): remapeia
            }
            EnsurePrincipalHeroV2Material(isFemale: false);
            EnsurePrincipalHeroV2Material(isFemale: true);
            AssetDatabase.SaveAssets();
            Debug.Log($"[HeroModelAndAnimationImporter] Reimported {allPaths.Count} canonical T-Pose Humanoid rigs cleanly.");
        }

        private void OnPreprocessModel()
        {
            var importer = assetImporter as ModelImporter;
            if (importer == null) return;

            string norm = assetPath.Replace("\\", "/");
            if (norm.Equals(HeroModelPath, StringComparison.OrdinalIgnoreCase)
                || norm.Equals(HeroFemaleModelPath, StringComparison.OrdinalIgnoreCase)
                || IsKharDunHumanoidFbx(norm)
                || (norm.StartsWith(ArcanaClassesDir + "/", StringComparison.OrdinalIgnoreCase)
                    && norm.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                || (norm.StartsWith(LegendariesDir + "/", StringComparison.OrdinalIgnoreCase)
                    && norm.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)))
            {
                ConfigureHeroCharacterImporter(importer);
                // 30 falanges Humanoid só nos protagonistas: as malhas de Classes/Lendários não têm pesos de dedo (mão modelada rígida),
                // mapear não muda o visual e reserializaria 32 .meta.
                if (norm.Equals(HeroModelPath, StringComparison.OrdinalIgnoreCase) || norm.Equals(HeroFemaleModelPath, StringComparison.OrdinalIgnoreCase))
                    HeroFingerMapper.EnsureFingersMapped(importer);
            }
            else if (norm.Equals(HeroTPoseAvatarPath, StringComparison.OrdinalIgnoreCase)
                     || norm.Equals(MixamoTPoseAvatarPath, StringComparison.OrdinalIgnoreCase))
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                if (norm.Equals(MixamoTPoseAvatarPath, StringComparison.OrdinalIgnoreCase))
                    HeroFingerMapper.EnsureFingersMapped(importer);
            }
            else if (norm.StartsWith(HeroAnimFolder + "/", StringComparison.OrdinalIgnoreCase) &&
                     norm.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
            {
                ConfigureHeroAnimationImporter(importer, norm);
            }
        }

        private void OnPreprocessAnimation()
        {
            var importer = assetImporter as ModelImporter;
            if (importer == null) return;

            string norm = assetPath.Replace("\\", "/");
            if (!norm.StartsWith(HeroAnimFolder + "/", StringComparison.OrdinalIgnoreCase))
                return;

            var clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;

            string fileLower = Path.GetFileNameWithoutExtension(norm).ToLowerInvariant();
            bool shouldLoop = ShouldLoopClip(fileLower);
            bool hasTrimRange = TryGetTrimmedFrameRange(fileLower, out float trimFirst, out float trimLast);

            for (int i = 0; i < clips.Length; i++)
            {
                if (hasTrimRange)
                {
                    clips[i].firstFrame = Mathf.Max(clips[i].firstFrame, trimFirst);
                    clips[i].lastFrame = Mathf.Min(clips[i].lastFrame, trimLast);
                }
                clips[i].loopTime = shouldLoop;
                clips[i].loopPose = shouldLoop;
                clips[i].lockRootRotation = true;
                clips[i].keepOriginalOrientation = true;
                clips[i].lockRootHeightY = true;
                clips[i].keepOriginalPositionY = true;
                clips[i].heightFromFeet = !IsAuthoredIdle(norm); // Planta ambos os pés no solo Y=0; idle autorado: altura Original (já vem com os pés no chão do Blender)
                clips[i].lockRootPositionXZ = false; // Permite descartar delta horizontal via applyRootMotion=false (In-Place real!)
                clips[i].keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
        }

        private static bool TryGetTrimmedFrameRange(string fileLower, out float firstFrame, out float lastFrame)
        {
            // Remove cauda estática de exportações padrão do Blender (1..250) para transições fluidas sem congelamento
            if (fileLower == "parado")
            {
                firstFrame = 1f;
                lastFrame = 194f; // Respiração/idle ativo dura frames 1..194 (~6.4s); 195..250 eram estáticos
                return true;
            }
            firstFrame = 0f;
            lastFrame = 0f;
            return false;
        }

        private static bool ShouldLoopClip(string fileLower)
        {
            if (fileLower.Contains("correepara") || fileLower.Contains("stop"))
                return false;

            foreach (var kw in LoopKeywords)
            {
                if (fileLower.Contains(kw)) return true;
            }
            return false;
        }

        private static void ConfigureHeroCharacterImporter(ModelImporter importer)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.bakeAxisConversion = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.materialSearch = ModelImporterMaterialSearch.RecursiveUp;
            importer.importAnimation = true;
        }

        private static Material EnsurePrincipalHeroV2Material(bool isFemale)
        {
            Directory.CreateDirectory(HeroMaterialsDir);
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (urpLit == null) return null;

            string matName = isFemale ? HeroFemaleV2MatName : HeroMaleV2MatName;
            string texPrefix = isFemale ? "hero_female_v2" : "hero_male_v2";
            string matPath = $"{HeroMaterialsDir}/{matName}.mat";

            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{HeroPbrV2Dir}/{texPrefix}_albedo.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{HeroPbrV2Dir}/{texPrefix}_normal.png");
            var metallicSmoothness = AssetDatabase.LoadAssetAtPath<Texture2D>($"{HeroPbrV2Dir}/{texPrefix}_metallic_smoothness.png");
            var occlusion = AssetDatabase.LoadAssetAtPath<Texture2D>($"{HeroPbrV2Dir}/{texPrefix}_occlusion.png");

            if (albedo != null)
            {
                mat.SetTexture("_BaseMap", albedo);
                mat.SetTextureScale("_BaseMap", Vector2.one);
                mat.SetTextureOffset("_BaseMap", Vector2.zero);
            }
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_EnvironmentReflections", 1.0f);
            mat.SetFloat("_SpecularHighlights", 1.0f);

            if (metallicSmoothness != null)
            {
                mat.SetTexture("_MetallicGlossMap", metallicSmoothness);
                mat.SetTextureScale("_MetallicGlossMap", Vector2.one);
                mat.SetTextureOffset("_MetallicGlossMap", Vector2.zero);
                mat.SetFloat("_Metallic", 1.0f);
                mat.SetFloat("_Smoothness", 0.94f);
                if (mat.HasProperty("_SmoothnessTextureChannel"))
                    mat.SetFloat("_SmoothnessTextureChannel", 0f); // Metallic Alpha = Smoothness
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else
            {
                mat.DisableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetTexture("_MetallicGlossMap", null);
                mat.SetFloat("_Metallic", 0.25f);
                mat.SetFloat("_Smoothness", 0.45f);
            }

            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetTextureScale("_BumpMap", Vector2.one);
                mat.SetTextureOffset("_BumpMap", Vector2.zero);
                mat.SetFloat("_BumpScale", 1.15f);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                mat.DisableKeyword("_NORMALMAP");
            }

            if (occlusion != null && mat.HasProperty("_OcclusionMap"))
            {
                mat.SetTexture("_OcclusionMap", occlusion);
                if (mat.HasProperty("_OcclusionStrength"))
                    mat.SetFloat("_OcclusionStrength", 0.78f);
            }

            var emissive = AssetDatabase.LoadAssetAtPath<Texture2D>($"{HeroPbrV2Dir}/{texPrefix}_emissive.png");
            if (emissive != null)
            {
                mat.SetTexture("_EmissionMap", emissive);
                mat.SetTextureScale("_EmissionMap", Vector2.one);
                mat.SetTextureOffset("_EmissionMap", Vector2.zero);
                Color curEm = mat.HasProperty("_EmissionColor") ? mat.GetColor("_EmissionColor") : Color.black;
                if (curEm.maxColorComponent < 0.05f)
                    curEm = new Color(1.75f, 1.75f, 1.75f, 1f);
                mat.SetColor("_EmissionColor", curEm);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                mat.EnableKeyword("_EMISSION");
            }
            else if (mat.HasProperty("_EmissionMap") && mat.GetTexture("_EmissionMap") != null)
            {
                mat.EnableKeyword("_EMISSION");
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", null);
                mat.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        [MenuItem("Planet Discover/Sync Principal Heroes V2 (Humanoid + HeroPBR_V2)")]
        public static void SyncPrincipalHeroesV2Batch()
        {
            Directory.CreateDirectory(HeroMaterialsDir);
            if (Directory.Exists(HeroPbrV2Dir))
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { HeroPbrV2Dir }))
                {
                    string p = AssetDatabase.GUIDToAssetPath(guid).Replace("\\", "/");
                    var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (ti != null && ConfigureHeroPbrV2TextureImporter(ti, p))
                        ti.SaveAndReimport();
                }
            }

            var maleMat = EnsurePrincipalHeroV2Material(isFemale: false);
            var femaleMat = EnsurePrincipalHeroV2Material(isFemale: true);
            AssetDatabase.SaveAssets();

            var targets = new (string Path, string MatName, Material Mat, string FaceMatName)[]
            {
                (HeroModelPath, HeroMaleV2MatName, maleMat, HeroMaleFaceMatName),
                (HeroFemaleModelPath, HeroFemaleV2MatName, femaleMat, HeroFemaleFaceMatName)
            };

            int synced = 0;
            foreach (var t in targets)
            {
                var imp = AssetImporter.GetAtPath(t.Path) as ModelImporter;
                if (imp == null) continue;

                ConfigureHeroCharacterImporter(imp);

                var faceMat = AssetDatabase.LoadAssetAtPath<Material>($"{HeroMaterialsDir}/{t.FaceMatName}.mat");

                // Clear stale V1/V5 remaps so zero old textures ever leak onto the new V2 protagonists,
                // while ALWAYS preserving *_Face material remaps (PlanetDiscover/Characters/ModularBodyPBR).
                var existingRemaps = imp.GetExternalObjectMap();
                foreach (var kv in existingRemaps)
                {
                    if (kv.Key.type != typeof(Material)) continue;
                    if (string.Equals(kv.Key.name, t.MatName, StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.Equals(kv.Key.name, t.FaceMatName, StringComparison.OrdinalIgnoreCase)) continue;
                    if (IsFaceMaterialName(kv.Key.name)) continue;
                    imp.RemoveRemap(kv.Key);
                }

                if (faceMat != null)
                {
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), t.FaceMatName), faceMat);
                }

                if (t.Mat != null)
                {
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), t.MatName), t.Mat);
                    // Also remap non-face embedded material slots inside the FBX to the body V2 material;
                    // route any *_Face sub-asset to its dedicated face material (never the body material).
                    var subAssets = AssetDatabase.LoadAllAssetsAtPath(t.Path);
                    if (subAssets != null)
                    {
                        foreach (var sub in subAssets)
                        {
                            if (!(sub is Material subMat) || string.IsNullOrEmpty(subMat.name)) continue;
                            if (IsFaceMaterialName(subMat.name))
                            {
                                if (faceMat != null)
                                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), subMat.name), faceMat);
                                continue;
                            }
                            if (!string.Equals(subMat.name, t.MatName, StringComparison.OrdinalIgnoreCase))
                            {
                                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), subMat.name), t.Mat);
                            }
                        }
                    }
                }

                imp.SaveAndReimport();
                EnsureMixamoHandsMapped(t.Path, imp);
                synced++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[PlanetDiscover] Principal Heroes V2 sincronizados ({synced}/2 -> Humanoid 78-bone + URP Lit HeroPBR_V2)!");
        }

        private static Dictionary<string, Quaternion> LoadHeroTPoseRotations()
        {
            var map = new Dictionary<string, Quaternion>(StringComparer.OrdinalIgnoreCase);
            var heroImporter = AssetImporter.GetAtPath(HeroModelPath) as ModelImporter;
            if (heroImporter == null) return map;

            var skel = heroImporter.humanDescription.skeleton;
            if (skel == null) return map;

            foreach (var b in skel)
            {
                if (!string.IsNullOrEmpty(b.name) && b.name.StartsWith("mixamorig:", StringComparison.OrdinalIgnoreCase))
                    map[b.name] = b.rotation;
            }
            return map;
        }

        private static bool ApplyHeroTPoseRotations(ModelImporter animImporter, Dictionary<string, Quaternion> heroTPose)
        {
            if (animImporter == null || heroTPose == null || heroTPose.Count == 0) return false;
            var hd = animImporter.humanDescription;
            if (hd.skeleton == null || hd.skeleton.Length == 0) return false;

            bool changed = false;
            var skel = hd.skeleton;
            for (int i = 0; i < skel.Length; i++)
            {
                if (heroTPose.TryGetValue(skel[i].name, out var cleanRot))
                {
                    if (Quaternion.Angle(skel[i].rotation, cleanRot) > 0.25f)
                    {
                        skel[i].rotation = cleanRot;
                        changed = true;
                    }
                }
            }

            if (changed)
            {
                hd.skeleton = skel;
                animImporter.humanDescription = hd;
            }
            return changed;
        }

        private static Avatar LoadAvatarAtPath(string fbxPath)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            if (assets == null) return null;
            foreach (var a in assets)
            {
                if (a is Avatar av && av.isHuman && av.isValid)
                    return av;
            }
            return null;
        }

        private static Avatar LoadTPoseAvatar() => LoadAvatarAtPath(HeroTPoseAvatarPath);

        private static Avatar LoadMixamoTPoseAvatar() => LoadAvatarAtPath(MixamoTPoseAvatarPath);

        internal static bool IsAuthoredIdle(string path) =>
            !string.IsNullOrEmpty(path) && Path.GetFileName(path).StartsWith("Idle_Authored_", StringComparison.OrdinalIgnoreCase);

        internal static bool IsPureMixamoGenderIdle(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string name = Path.GetFileName(path);
            return string.Equals(name, "Idle_Parado_Feminino.fbx", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "Idle_Parado_Masculino.fbx", StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "Idle_Combate_Guarda.fbx", StringComparison.OrdinalIgnoreCase);
        }

        private static void ConfigureHeroAnimationImporter(ModelImporter importer, string assetNormPath = null)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            // Idles autorados (Idle_Authored_<id>.fbx) são posados no esqueleto do PRÓPRIO personagem no Blender: o .meta aponta o avatar
            // do próprio modelo (fix_avatar_meta.py). Com o T-Pose masculino o "Feet" calculava a altura com a proporção errada
            // e o corpo descia a altura do tornozelo (5-12 cm) em quem tem outra proporção.
            if (IsAuthoredIdle(assetNormPath))
            {
                // respeita o avatar escolhido no .meta pelo pipeline (fix_avatar_meta.py); sem fonte, gera do próprio arquivo
                if (!(importer.avatarSetup == ModelImporterAvatarSetup.CopyFromOther && importer.sourceAvatar != null))
                {
                    importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    importer.sourceAvatar = null;
                }
                importer.importAnimation = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                return;
            }

            // Idles oficiais de gênero (Idle_Parado_Feminino.fbx / Idle_Parado_Masculino.fbx):
            // rig Mixamo 65 ossos em T-Pose horizontal puro (0,00° de diferença para Mixamo_TPose_Avatar.fbx).
            // Nunca copiar Hero_TPose_Avatar.fbx (-18° A-pose), senão Unity abre os braços +18° e torce punhos/pernas!
            if (IsPureMixamoGenderIdle(assetNormPath))
            {
                var mixamoAv = LoadMixamoTPoseAvatar();
                if (mixamoAv != null)
                {
                    importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                    importer.sourceAvatar = mixamoAv;
                }
                // Se Mixamo_TPose_Avatar ainda está na fila do AssetDatabase, preserva o sourceAvatar já gravado no .meta.
                importer.importAnimation = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                return;
            }

            // REGRA DE OURO DO MOVIMENTO LIMPO:
            // Demais animações Mixamo em Animations/Hero/ compartilham o Avatar T-Pose simétrico (`Hero_TPose_Avatar.fbx`),
            // impedindo que bind-poses tortos de frame 0 destruam o retargeting Humanoid nos personagens!
            var tposeAv = LoadTPoseAvatar();
            if (tposeAv != null)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = tposeAv;
            }
            else
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.sourceAvatar = null;
            }
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
        }

        [MenuItem("Planet Discover/Fix Hero Movement Rig & Materials")]
        public static void SetupAllHeroAssetsBatch()
        {
            Directory.CreateDirectory(HeroTexturesDir);
            Directory.CreateDirectory(HeroMaterialsDir);

            // 1. Configura Hero_Male_Base.fbx e Hero_Female_Base.fbx (Humanoid 78-bone + URP Lit HeroPBR_V2 em disco)
            SyncPrincipalHeroesV2Batch();

            // 1b. Garante Avatars T-Pose puros (Armature sem malhas) antes de reimportar animações
            foreach (string avPath in new[] { HeroTPoseAvatarPath, MixamoTPoseAvatarPath })
            {
                var avImporter = AssetImporter.GetAtPath(avPath) as ModelImporter;
                if (avImporter != null)
                {
                    avImporter.animationType = ModelImporterAnimationType.Human;
                    avImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    avImporter.importAnimation = false;
                    avImporter.materialImportMode = ModelImporterMaterialImportMode.None;
                    if (avPath.Equals(MixamoTPoseAvatarPath, StringComparison.OrdinalIgnoreCase))
                        HeroFingerMapper.EnsureFingersMapped(avImporter);
                    avImporter.SaveAndReimport();
                }
            }

            // 2. Reimporta TODAS as animações em Assets/Resources/Animations/Hero/ com o Avatar T-Pose limpo adequado!
            var tposeAvatar = LoadTPoseAvatar();
            var mixamoTPoseAvatar = LoadMixamoTPoseAvatar();
            var allAnimFbxFiles = Directory.GetFiles(
                Path.Combine(Directory.GetCurrentDirectory(), HeroAnimFolder),
                "*.fbx",
                SearchOption.TopDirectoryOnly);

            int count = 0;
            foreach (var absPath in allAnimFbxFiles)
            {
                string fileName = Path.GetFileName(absPath);
                if (string.Equals(fileName, "Hero_TPose_Avatar.fbx", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(fileName, "Mixamo_TPose_Avatar.fbx", StringComparison.OrdinalIgnoreCase))
                    continue;

                string path = $"{HeroAnimFolder}/{fileName}";
                var animImporter = AssetImporter.GetAtPath(path) as ModelImporter;
                if (animImporter == null) continue;

                string fileLower = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                bool isGenderIdle = IsPureMixamoGenderIdle(path);
                Avatar expectedAvatar = isGenderIdle ? mixamoTPoseAvatar : tposeAvatar;
                bool wantCopyTPose = expectedAvatar != null;
                bool wantLoop = ShouldLoopClip(fileLower);
                bool hasTrimRange = TryGetTrimmedFrameRange(fileLower, out float wantFirst, out float wantLast);

                bool clipsOk = animImporter.clipAnimations != null && animImporter.clipAnimations.Length > 0;
                if (clipsOk)
                {
                    foreach (var c in animImporter.clipAnimations)
                    {
                        bool frameMismatch = hasTrimRange && (Mathf.Abs(c.firstFrame - wantFirst) > 0.5f || Mathf.Abs(c.lastFrame - wantLast) > 0.5f);
                        if (c.loopTime != wantLoop || c.lockRootPositionXZ || !c.lockRootHeightY || !c.lockRootRotation || c.heightFromFeet == IsAuthoredIdle(path) || frameMismatch)
                        {
                            clipsOk = false;
                            break;
                        }
                    }
                }

                bool avatarOk = IsAuthoredIdle(path) ? true : wantCopyTPose
                    ? (animImporter.avatarSetup == ModelImporterAvatarSetup.CopyFromOther && animImporter.sourceAvatar == expectedAvatar)
                    : (animImporter.avatarSetup == ModelImporterAvatarSetup.CreateFromThisModel && animImporter.sourceAvatar == null);

                if (avatarOk && clipsOk && animImporter.animationType == ModelImporterAnimationType.Human)
                    continue;

                ConfigureHeroAnimationImporter(animImporter, path);
                animImporter.SaveAndReimport();
                count++;
            }

            // 3. Reimporta todos os prédios/props de Stage01Props com bakeAxisConversion=true (100% retos/Y-up!)
            string stage01Dir = Path.Combine(Directory.GetCurrentDirectory(), "Assets/Resources/Models/Stage01Props");
            if (Directory.Exists(stage01Dir))
            {
                foreach (var absFbx in Directory.GetFiles(stage01Dir, "*.fbx", SearchOption.TopDirectoryOnly))
                {
                    string rel = "Assets/Resources/Models/Stage01Props/" + Path.GetFileName(absFbx);
                    var mi = AssetImporter.GetAtPath(rel) as ModelImporter;
                    if (mi != null && !mi.bakeAxisConversion)
                    {
                        mi.bakeAxisConversion = true;
                        mi.SaveAndReimport();
                    }
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            SyncHeroV5RigAndPbrMaterials();
            Debug.Log($"[PlanetDiscover] Hero Humanoid Rig + T-Pose simetrica injetada em {count} animacoes ativas com sucesso!");
        }

        private readonly struct V5MatSpec
        {
            public readonly string Suffix;
            public readonly string TexKey;
            public readonly Color Tint;
            public readonly float Tiling;
            public readonly float Smoothness;
            public readonly float Metallic;
            public readonly float BumpScale;
            public readonly bool HasEmission;
            public readonly Color EmissionColor;

            public V5MatSpec(string suffix, string texKey, Color tint, float tiling, float smoothness, float metallic, float bumpScale, bool hasEmission = false, Color emissionColor = default)
            {
                Suffix = suffix;
                TexKey = texKey;
                Tint = tint;
                Tiling = tiling;
                Smoothness = smoothness;
                Metallic = metallic;
                BumpScale = bumpScale;
                HasEmission = hasEmission;
                EmissionColor = emissionColor;
            }
        }

        private static readonly V5MatSpec[] HeroV5MaterialSpecs =
        {
            new V5MatSpec("Mask",      "mask",     new Color(0.95f, 0.94f, 0.91f, 1f), 1.6f, 0.78f, 0.65f, 0.75f),
            new V5MatSpec("Cocar",     "cocar",    new Color(0.95f, 0.93f, 0.89f, 1f), 2.2f, 0.72f, 0.55f, 0.75f),
            new V5MatSpec("Titanium",  "titanium", new Color(0.93f, 0.95f, 0.98f, 1f), 1.5f, 0.76f, 0.78f, 0.45f),
            new V5MatSpec("Gold",      "gold",     new Color(1.00f, 0.84f, 0.36f, 1f), 2.2f, 0.78f, 0.90f, 0.80f),
            new V5MatSpec("HexMesh",   "hexmesh",  new Color(0.36f, 0.40f, 0.48f, 1f), 7.5f, 0.62f, 0.68f, 0.95f),
            new V5MatSpec("Obsidian",  "titanium", new Color(0.18f, 0.21f, 0.27f, 1f), 2.0f, 0.74f, 0.82f, 0.40f),
            new V5MatSpec("Sapphire",  "sapphire", new Color(0.26f, 0.62f, 1.00f, 1f), 2.0f, 0.92f, 0.28f, 0.65f, true, new Color(0.08f, 0.34f, 0.74f, 1f)),
            new V5MatSpec("Crystal",   "crystal",  new Color(0.32f, 0.94f, 1.00f, 1f), 1.8f, 0.90f, 0.18f, 0.65f, true, new Color(0.15f, 1.30f, 1.45f, 1f)),
            new V5MatSpec("OpticCyan", "crystal",  new Color(0.42f, 0.97f, 1.00f, 1f), 2.0f, 0.94f, 0.10f, 0.35f, true, new Color(0.30f, 2.04f, 2.15f, 1f)),
            new V5MatSpec("Leather",   "leather",  new Color(0.24f, 0.26f, 0.31f, 1f), 3.8f, 0.44f, 0.10f, 0.72f),
            new V5MatSpec("BootSteel", "titanium", new Color(0.36f, 0.40f, 0.46f, 1f), 1.8f, 0.74f, 0.84f, 0.42f),
            new V5MatSpec("CapeCloth", "leather",  new Color(0.15f, 0.17f, 0.21f, 1f), 5.5f, 0.14f, 0.03f, 0.55f),
        };

        [MenuItem("Planet Discover/Sync Hero V5 PBR Materials & Humanoid Rigs")]
        public static void SyncHeroV5RigAndPbrMaterials()
        {
            Directory.CreateDirectory(HeroMaterialsDir);
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (urpLit == null) return;

            // 1. Garante NormalMap real em todas as texturas HeroPBR/*_normal.png e 1024px em *_albedo.png
            var pbrTexGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { HeroPbrDir });
            foreach (var g in pbrTexGuids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g).Replace("\\", "/");
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti == null) continue;
                bool dirty = false;
                if (p.EndsWith("_normal.png", StringComparison.OrdinalIgnoreCase))
                {
                    if (ti.textureType != TextureImporterType.NormalMap || ti.sRGBTexture || ti.maxTextureSize != 512)
                    {
                        ti.textureType = TextureImporterType.NormalMap;
                        ti.sRGBTexture = false;
                        ti.maxTextureSize = 512;
                        ti.wrapMode = TextureWrapMode.Repeat;
                        dirty = true;
                    }
                }
                else if (p.EndsWith("_albedo.png", StringComparison.OrdinalIgnoreCase))
                {
                    if (ti.textureType != TextureImporterType.Default || !ti.sRGBTexture || ti.maxTextureSize != 1024)
                    {
                        ti.textureType = TextureImporterType.Default;
                        ti.sRGBTexture = true;
                        ti.maxTextureSize = 1024;
                        ti.wrapMode = TextureWrapMode.Repeat;
                        dirty = true;
                    }
                }
                if (dirty) ti.SaveAndReimport();
            }

            // 2. Configura e vincula os 24 materiais URP Lit (12 Masculino + 12 Feminino) com Albedo + NormalMap do Flow
            string[] genders = { "Male", "Female" };
            var matMapByGender = new Dictionary<string, Dictionary<string, Material>>(StringComparer.OrdinalIgnoreCase);

            foreach (var gender in genders)
            {
                var gMap = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
                matMapByGender[gender] = gMap;

                foreach (var spec in HeroV5MaterialSpecs)
                {
                    string matName = $"Mat_V5_{gender}_{spec.Suffix}";
                    string matPath = $"{HeroMaterialsDir}/{matName}.mat";
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (mat == null)
                    {
                        mat = new Material(urpLit);
                        AssetDatabase.CreateAsset(mat, matPath);
                    }
                    else
                    {
                        mat.shader = urpLit;
                    }

                    var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{HeroPbrDir}/hero_pbr_{spec.TexKey}_albedo.png");
                    var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{HeroPbrDir}/hero_pbr_{spec.TexKey}_normal.png");

                    if (albedo != null)
                    {
                        mat.SetTexture("_BaseMap", albedo);
                        mat.SetTextureScale("_BaseMap", new Vector2(spec.Tiling, spec.Tiling));
                        mat.SetTextureOffset("_BaseMap", Vector2.zero);
                    }
                    mat.SetColor("_BaseColor", spec.Tint);
                    mat.SetFloat("_Metallic", spec.Metallic);
                    mat.SetFloat("_Smoothness", spec.Smoothness);

                    if (normal != null)
                    {
                        mat.SetTexture("_BumpMap", normal);
                        mat.SetTextureScale("_BumpMap", new Vector2(spec.Tiling, spec.Tiling));
                        mat.SetFloat("_BumpScale", spec.BumpScale);
                        mat.EnableKeyword("_NORMALMAP");
                    }
                    else
                    {
                        mat.DisableKeyword("_NORMALMAP");
                    }

                    if (spec.HasEmission)
                    {
                        mat.EnableKeyword("_EMISSION");
                        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                        if (albedo != null)
                        {
                            mat.SetTexture("_EmissionMap", albedo);
                            mat.SetTextureScale("_EmissionMap", new Vector2(spec.Tiling, spec.Tiling));
                        }
                        mat.SetColor("_EmissionColor", spec.EmissionColor);
                    }
                    else
                    {
                        mat.DisableKeyword("_EMISSION");
                        mat.SetTexture("_EmissionMap", null);
                        mat.SetColor("_EmissionColor", Color.black);
                    }

                    EditorUtility.SetDirty(mat);
                    gMap[matName] = mat;
                }
            }

            AssetDatabase.SaveAssets();

            // 3. Sincroniza os Novos Protagonistas Principais V2 (HeroPBR_V2 — zero texturas v1/v5 antigas!)
            SyncPrincipalHeroesV2Batch();
            SyncArcanaClassRigAndPbrMaterials();
            Debug.Log("[PlanetDiscover] Principal Heroes V2 (HeroPBR_V2) + Humanoid Rigs sincronizados com sucesso!");
        }

        [MenuItem("Planet Discover/Sync Arcana Classes 3D Rigs & PBR Materials")]
        public static void SyncArcanaClassRigAndPbrMaterials()
        {
            if (!Directory.Exists(ArcanaClassesDir)) return;
            Directory.CreateDirectory(ArcanaClassMaterialsDir);

            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (urpLit == null) return;

            var fbxGuids = AssetDatabase.FindAssets("t:Model", new[] { ArcanaClassesDir });
            int synced = 0;

            foreach (var guid in fbxGuids)
            {
                string fbxPath = AssetDatabase.GUIDToAssetPath(guid).Replace("\\", "/");
                if (!fbxPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;

                string classId = Path.GetFileNameWithoutExtension(fbxPath);
                string matName = $"Mat_{classId}";
                string matPath = $"{ArcanaClassMaterialsDir}/{matName}.mat";

                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(urpLit);
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else
                {
                    mat.shader = urpLit;
                }

                var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ArcanaClassTexturesDir}/{classId}_albedo.png");
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ArcanaClassTexturesDir}/{classId}_normal.png");
                var metallicSmoothness = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ArcanaClassTexturesDir}/{classId}_metallic_smoothness.png");
                var occlusion = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ArcanaClassTexturesDir}/{classId}_occlusion.png");
                var emissive = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ArcanaClassTexturesDir}/{classId}_emissive.png");

                if (albedo != null) mat.SetTexture("_BaseMap", albedo);
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_EnvironmentReflections", 1.0f);
                mat.SetFloat("_SpecularHighlights", 1.0f);

                if (metallicSmoothness != null)
                {
                    mat.SetTexture("_MetallicGlossMap", metallicSmoothness);
                    mat.SetFloat("_Metallic", 1.0f);
                    mat.SetFloat("_Smoothness", 0.94f);
                    if (mat.HasProperty("_SmoothnessTextureChannel"))
                        mat.SetFloat("_SmoothnessTextureChannel", 0f);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
                else
                {
                    mat.DisableKeyword("_METALLICSPECGLOSSMAP");
                    mat.SetTexture("_MetallicGlossMap", null);
                    mat.SetFloat("_Metallic", 0.35f);
                    mat.SetFloat("_Smoothness", 0.56f);
                }

                if (normal != null)
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.SetFloat("_BumpScale", 1.15f);
                    mat.EnableKeyword("_NORMALMAP");
                }
                else
                {
                    mat.DisableKeyword("_NORMALMAP");
                }

                if (occlusion != null && mat.HasProperty("_OcclusionMap"))
                {
                    mat.SetTexture("_OcclusionMap", occlusion);
                    if (mat.HasProperty("_OcclusionStrength"))
                        mat.SetFloat("_OcclusionStrength", 0.78f);
                }

                if (emissive != null)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    mat.SetTexture("_EmissionMap", emissive);
                    mat.SetColor("_EmissionColor", new Color(1.75f, 1.75f, 1.75f, 1f));
                }
                else
                {
                    mat.DisableKeyword("_EMISSION");
                    mat.SetTexture("_EmissionMap", null);
                    mat.SetColor("_EmissionColor", Color.black);
                }

                EditorUtility.SetDirty(mat);

                var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (imp != null)
                {
                    ConfigureHeroCharacterImporter(imp);
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), matName), mat);
                    EnsureFaceSlotRemap(imp, ArcanaClassMaterialsDir, classId);
                    imp.SaveAndReimport();
                }

                synced++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[PlanetDiscover] {synced} Classes Arcanas 3D sincronizadas (Humanoid + URP Lit PBR)!");
        }

        [MenuItem("Planet Discover/Sync Full Roster (Protagonists + Legendaries + Classes + 189 Animations)")]
        public static void SyncAllRosterModelsAndAnimationsBatch()
        {
            Directory.CreateDirectory(HeroMaterialsDir);
            Directory.CreateDirectory(LegendaryMaterialsDir);
            Directory.CreateDirectory(ArcanaClassMaterialsDir);

            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (urpLit == null)
            {
                Debug.LogError("[PlanetDiscover] Shader URP Lit não encontrado!");
                return;
            }

            // 1. Garante Hero_TPose_Avatar.fbx e Mixamo_TPose_Avatar.fbx válidos antes de importar animações
            foreach (string avPath in new[] { HeroTPoseAvatarPath, MixamoTPoseAvatarPath })
            {
                var avImporter = AssetImporter.GetAtPath(avPath) as ModelImporter;
                if (avImporter != null)
                {
                    avImporter.animationType = ModelImporterAnimationType.Human;
                    avImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    avImporter.importAnimation = false;
                    avImporter.materialImportMode = ModelImporterMaterialImportMode.None;
                    if (avPath.Equals(MixamoTPoseAvatarPath, StringComparison.OrdinalIgnoreCase))
                        HeroFingerMapper.EnsureFingersMapped(avImporter);
                    avImporter.SaveAndReimport();
                }
            }

            // 2. Garante importação correta de texturas RosterPBR, Legendaries/Textures e Classes/Textures
            EnsureFolderPbrTextures(RosterPbrDir);
            EnsureFolderPbrTextures(LegendaryTexturesDir);
            EnsureFolderPbrTextures(ArcanaClassTexturesDir);

            // 3. Sincroniza Novos Protagonistas Principais V2 (78-bone Mixamo + HeroPBR_V2 URP Lit!)
            SyncPrincipalHeroesV2Batch();
            int heroSynced = (File.Exists(Path.Combine(Directory.GetCurrentDirectory(), HeroModelPath)) ? 1 : 0)
                           + (File.Exists(Path.Combine(Directory.GetCurrentDirectory(), HeroFemaleModelPath)) ? 1 : 0);

            // 4. Sincroniza TODOS os Heróis Lendários
            int legendSynced = 0;
            if (Directory.Exists(LegendariesDir))
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { LegendariesDir }))
                {
                    string fbxPath = AssetDatabase.GUIDToAssetPath(guid).Replace("\\", "/");
                    if (!fbxPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
                    if (SyncSingleRosterCharacter(fbxPath, LegendaryTexturesDir, LegendaryMaterialsDir, urpLit))
                        legendSynced++;
                }
            }

            // 5. Sincroniza TODAS as Classes Arcanas
            int classSynced = 0;
            if (Directory.Exists(ArcanaClassesDir))
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ArcanaClassesDir }))
                {
                    string fbxPath = AssetDatabase.GUIDToAssetPath(guid).Replace("\\", "/");
                    if (!fbxPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
                    if (SyncSingleRosterCharacter(fbxPath, ArcanaClassTexturesDir, ArcanaClassMaterialsDir, urpLit))
                        classSynced++;
                }
            }

            // 6. Sincroniza TODAS as animações .fbx em Assets/Resources/Animations/Hero/
            var tposeAvatar = LoadTPoseAvatar();
            var mixamoTPoseAvatar = LoadMixamoTPoseAvatar();
            int animTotal = 0;
            int animUpdated = 0;
            string animFullDir = Path.Combine(Directory.GetCurrentDirectory(), HeroAnimFolder);
            if (Directory.Exists(animFullDir))
            {
                foreach (var fullFile in Directory.GetFiles(animFullDir, "*.fbx", SearchOption.TopDirectoryOnly))
                {
                    string fileName = Path.GetFileName(fullFile);
                    if (fileName.Equals("Hero_TPose_Avatar.fbx", StringComparison.OrdinalIgnoreCase)
                        || fileName.Equals("Mixamo_TPose_Avatar.fbx", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string relPath = $"{HeroAnimFolder}/{fileName}";
                    var animImporter = AssetImporter.GetAtPath(relPath) as ModelImporter;
                    if (animImporter == null) continue;
                    animTotal++;

                    string fileLower = Path.GetFileNameWithoutExtension(relPath).ToLowerInvariant();
                    bool isGenderIdle = IsPureMixamoGenderIdle(relPath);
                    Avatar expectedAvatar = isGenderIdle ? mixamoTPoseAvatar : tposeAvatar;
                    bool wantCopyTPose = (isGenderIdle || fileLower == "running" || fileLower == "masculinocorreepara") && expectedAvatar != null;
                    bool wantLoop = ShouldLoopClip(fileLower);
                    bool hasTrimRange = TryGetTrimmedFrameRange(fileLower, out float wantFirst, out float wantLast);

                    bool clipsOk = animImporter.clipAnimations != null && animImporter.clipAnimations.Length > 0;
                    if (clipsOk)
                    {
                        foreach (var c in animImporter.clipAnimations)
                        {
                            bool frameMismatch = hasTrimRange && (Mathf.Abs(c.firstFrame - wantFirst) > 0.5f || Mathf.Abs(c.lastFrame - wantLast) > 0.5f);
                            if (c.loopTime != wantLoop || c.lockRootPositionXZ || !c.lockRootHeightY || !c.lockRootRotation || frameMismatch)
                            {
                                clipsOk = false;
                                break;
                            }
                        }
                    }

                    bool avatarOk = IsAuthoredIdle(relPath) ? true : wantCopyTPose
                        ? (animImporter.avatarSetup == ModelImporterAvatarSetup.CopyFromOther && animImporter.sourceAvatar == expectedAvatar)
                        : (animImporter.avatarSetup == ModelImporterAvatarSetup.CreateFromThisModel && animImporter.sourceAvatar == null);

                    if (avatarOk && clipsOk && animImporter.animationType == ModelImporterAnimationType.Human)
                        continue;

                    ConfigureHeroAnimationImporter(animImporter, relPath);
                    animImporter.SaveAndReimport();
                    animUpdated++;
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 7. Auditoria final de Avatars Humanoid válidos
            int validModels = 0;
            int invalidModels = 0;
            var allCharPaths = new List<string> { HeroModelPath, HeroFemaleModelPath };
            if (Directory.Exists(LegendariesDir))
            {
                foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { LegendariesDir }))
                {
                    string p = AssetDatabase.GUIDToAssetPath(g).Replace("\\", "/");
                    if (p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) allCharPaths.Add(p);
                }
            }
            if (Directory.Exists(ArcanaClassesDir))
            {
                foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { ArcanaClassesDir }))
                {
                    string p = AssetDatabase.GUIDToAssetPath(g).Replace("\\", "/");
                    if (p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) allCharPaths.Add(p);
                }
            }

            foreach (var cp in allCharPaths)
            {
                Avatar av = null;
                foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(cp))
                {
                    if (sub is Avatar a) { av = a; break; }
                }
                if (av != null && av.isValid && av.isHuman)
                {
                    validModels++;
                }
                else
                {
                    invalidModels++;
                    Debug.LogError($"[ROSTER RIG INVALID] {cp} -> Avatar nulo ou inválido!");
                }
            }

            Debug.Log($"[FULL ROSTER SYNC OK] Protagonistas={heroSynced} | Lendários={legendSynced} | Classes={classSynced} | AnimsTotal={animTotal} (Atualizadas={animUpdated}) | AvatarsValidos={validModels} | Invalidos={invalidModels}");
        }

        private static void EnsureFolderPbrTextures(string texFolder)
        {
            if (!Directory.Exists(texFolder)) return;
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { texFolder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g).Replace("\\", "/");
                var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti == null) continue;
                bool dirty = false;
                if (p.EndsWith("_face_mask.png", StringComparison.OrdinalIgnoreCase))
                {
                    if (ti.textureType != TextureImporterType.Default || ti.sRGBTexture || ti.maxTextureSize != 2048
                        || ti.wrapMode != TextureWrapMode.Clamp || ti.alphaSource != TextureImporterAlphaSource.FromInput
                        || ti.alphaIsTransparency)
                    {
                        ti.textureType = TextureImporterType.Default;
                        ti.sRGBTexture = false;
                        ti.maxTextureSize = 2048;
                        ti.wrapMode = TextureWrapMode.Clamp;
                        ti.alphaSource = TextureImporterAlphaSource.FromInput;
                        ti.alphaIsTransparency = false;
                        ti.anisoLevel = 8;
                        dirty = true;
                    }
                }
                else if (p.EndsWith("_face_emissive.png", StringComparison.OrdinalIgnoreCase))
                {
                    if (ti.textureType != TextureImporterType.Default || !ti.sRGBTexture || ti.maxTextureSize != 1024
                        || ti.wrapMode != TextureWrapMode.Clamp)
                    {
                        ti.textureType = TextureImporterType.Default;
                        ti.sRGBTexture = true;
                        ti.maxTextureSize = 1024;
                        ti.wrapMode = TextureWrapMode.Clamp;
                        ti.anisoLevel = 4;
                        dirty = true;
                    }
                }
                else if (p.EndsWith("_normal.png", StringComparison.OrdinalIgnoreCase))
                {
                    if (ti.textureType != TextureImporterType.NormalMap || ti.sRGBTexture || ti.maxTextureSize != 1024)
                    {
                        ti.textureType = TextureImporterType.NormalMap;
                        ti.sRGBTexture = false;
                        ti.maxTextureSize = 1024;
                        ti.wrapMode = TextureWrapMode.Repeat;
                        ti.anisoLevel = 4;
                        dirty = true;
                    }
                }
                else if (p.EndsWith("_albedo.png", StringComparison.OrdinalIgnoreCase))
                {
                    if (ti.textureType != TextureImporterType.Default || !ti.sRGBTexture || ti.maxTextureSize != 2048)
                    {
                        ti.textureType = TextureImporterType.Default;
                        ti.sRGBTexture = true;
                        ti.maxTextureSize = 2048;
                        ti.wrapMode = TextureWrapMode.Repeat;
                        ti.filterMode = FilterMode.Trilinear;
                        ti.anisoLevel = 8;
                        dirty = true;
                    }
                }
                else if (p.EndsWith("_metallic_smoothness.png", StringComparison.OrdinalIgnoreCase))
                {
                    if (ti.textureType != TextureImporterType.Default || ti.sRGBTexture || ti.maxTextureSize != 1024
                        || ti.alphaSource != TextureImporterAlphaSource.FromInput || ti.alphaIsTransparency)
                    {
                        ti.textureType = TextureImporterType.Default;
                        ti.sRGBTexture = false;
                        ti.maxTextureSize = 1024;
                        ti.wrapMode = TextureWrapMode.Repeat;
                        ti.alphaSource = TextureImporterAlphaSource.FromInput;
                        ti.alphaIsTransparency = false;
                        ti.anisoLevel = 4;
                        dirty = true;
                    }
                }
                else if (p.EndsWith("_occlusion.png", StringComparison.OrdinalIgnoreCase))
                {
                    if (ti.textureType != TextureImporterType.Default || ti.sRGBTexture || ti.maxTextureSize != 1024)
                    {
                        ti.textureType = TextureImporterType.Default;
                        ti.sRGBTexture = false;
                        ti.maxTextureSize = 1024;
                        ti.wrapMode = TextureWrapMode.Repeat;
                        ti.anisoLevel = 4;
                        dirty = true;
                    }
                }
                else if (p.EndsWith("_emissive.png", StringComparison.OrdinalIgnoreCase))
                {
                    if (ti.textureType != TextureImporterType.Default || !ti.sRGBTexture || ti.maxTextureSize != 1024)
                    {
                        ti.textureType = TextureImporterType.Default;
                        ti.sRGBTexture = true;
                        ti.maxTextureSize = 1024;
                        ti.wrapMode = TextureWrapMode.Repeat;
                        ti.anisoLevel = 4;
                        dirty = true;
                    }
                }
                if (dirty) ti.SaveAndReimport();
            }
        }

        private static bool SyncSingleRosterCharacter(string fbxPath, string texDir, string matDir, Shader urpLit)
        {
            var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (imp == null) return false;

            string charId = Path.GetFileNameWithoutExtension(fbxPath);
            string matName = $"Mat_{charId}";
            string matPath = $"{matDir}/{matName}.mat";

            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/{charId}_albedo.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/{charId}_normal.png");
            var metallicSmoothness = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/{charId}_metallic_smoothness.png");
            var occlusion = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/{charId}_occlusion.png");
            var emissive = AssetDatabase.LoadAssetAtPath<Texture2D>($"{texDir}/{charId}_emissive.png");

            if (albedo == null)
            {
                Debug.LogWarning($"[PlanetDiscover] Albedo não encontrado para {charId} em {texDir}");
                return false;
            }

            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = urpLit;
            }

            mat.SetTexture("_BaseMap", albedo);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_EnvironmentReflections", 1.0f);
            mat.SetFloat("_SpecularHighlights", 1.0f);

            if (metallicSmoothness != null)
            {
                mat.SetTexture("_MetallicGlossMap", metallicSmoothness);
                mat.SetFloat("_Metallic", 1.0f);
                mat.SetFloat("_Smoothness", 0.94f);
                if (mat.HasProperty("_SmoothnessTextureChannel"))
                    mat.SetFloat("_SmoothnessTextureChannel", 0f);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else
            {
                mat.DisableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetTexture("_MetallicGlossMap", null);
                mat.SetFloat("_Metallic", 0.34f);
                mat.SetFloat("_Smoothness", 0.56f);
            }

            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", 1.15f);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                mat.DisableKeyword("_NORMALMAP");
            }

            if (occlusion != null && mat.HasProperty("_OcclusionMap"))
            {
                mat.SetTexture("_OcclusionMap", occlusion);
                if (mat.HasProperty("_OcclusionStrength"))
                    mat.SetFloat("_OcclusionStrength", 0.78f);
            }

            if (emissive != null)
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                mat.SetTexture("_EmissionMap", emissive);
                mat.SetColor("_EmissionColor", new Color(1.75f, 1.75f, 1.75f, 1f));
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", null);
                mat.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(mat);

            ConfigureHeroCharacterImporter(imp);
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), matName), mat);
            EnsureFaceSlotRemap(imp, matDir, charId);
            imp.SaveAndReimport();

            // Garantia extra: se o auto-mapper do Unity omitir LeftHand/RightHand em algum esqueleto Mixamo
            // com cadeias extras de cabelo/dreads, injeta explicitamente mixamorig:LeftHand / RightHand!
            EnsureMixamoHandsMapped(fbxPath, imp);
            return true;
        }

        private static void EnsureMixamoHandsMapped(string fbxPath, ModelImporter imp)
        {
            Avatar av = null;
            foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
                if (sub is Avatar a) { av = a; break; }
            if (av != null && av.isValid && av.isHuman) return;

            var hd = imp.humanDescription;
            if (hd.skeleton == null || hd.skeleton.Length == 0) return;

            var skelNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in hd.skeleton) skelNames.Add(s.name);

            var list = new List<HumanBone>(hd.human ?? Array.Empty<HumanBone>());
            var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var hb in list) existing.Add(hb.humanName);

            bool changed = false;
            var requiredPairs = new (string Human, string Mixamo)[]
            {
                ("LeftHand", "mixamorig:LeftHand"),
                ("RightHand", "mixamorig:RightHand"),
                ("LeftLowerArm", "mixamorig:LeftForeArm"),
                ("RightLowerArm", "mixamorig:RightForeArm"),
                ("LeftUpperArm", "mixamorig:LeftArm"),
                ("RightUpperArm", "mixamorig:RightArm"),
            };

            foreach (var pair in requiredPairs)
            {
                if (!existing.Contains(pair.Human) && skelNames.Contains(pair.Mixamo))
                {
                    list.Add(new HumanBone
                    {
                        humanName = pair.Human,
                        boneName = pair.Mixamo,
                        limit = new HumanLimit { useDefaultValues = true }
                    });
                    changed = true;
                }
            }

            if (changed)
            {
                hd.human = list.ToArray();
                imp.humanDescription = hd;
                imp.SaveAndReimport();
                Debug.Log($"[PlanetDiscover] Mixamo Humanoid Hands reparadas automaticamente em {fbxPath}!");
            }
        }

        private static void EnsureHeroUrpMaterials(ModelImporter heroImporter)
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (urpLit == null) return;

            var texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { HeroTexturesDir });
            var extractedTextures = new List<Texture2D>();
            foreach (var tg in texGuids)
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(tg));
                if (tex != null) extractedTextures.Add(tex);
            }

            var processedMats = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

            // Atualiza tanto subAssets quanto materiais externos ja extraidos em Materials/,
            // preservando materiais *_Face e o shader PlanetDiscover/Characters/ModularBodyPBR.
            var existingMatGuids = AssetDatabase.FindAssets("t:Material", new[] { HeroMaterialsDir });
            foreach (var mg in existingMatGuids)
            {
                string mPath = AssetDatabase.GUIDToAssetPath(mg).Replace("\\", "/");
                var mat = AssetDatabase.LoadAssetAtPath<Material>(mPath);
                if (mat == null || ShouldPreserveFaceMaterial(mat)) continue;
                processedMats[mat.name] = mat;
            }

            var subAssets = AssetDatabase.LoadAllAssetsAtPath(HeroModelPath);
            if (subAssets != null)
            {
                foreach (var sub in subAssets)
                {
                    if (!(sub is Material srcMat)) continue;
                    string matPath = $"{HeroMaterialsDir}/{SanitizeName(srcMat.name)}.mat";
                    if (IsFaceMaterialName(srcMat.name))
                    {
                        var existingFaceMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                        if (existingFaceMat != null)
                            heroImporter.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), srcMat.name), existingFaceMat);
                        continue;
                    }
                    var urpMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (urpMat == null)
                    {
                        urpMat = new Material(urpLit);
                        AssetDatabase.CreateAsset(urpMat, matPath);
                    }
                    else if (ShouldPreserveFaceMaterial(urpMat))
                    {
                        continue;
                    }
                    processedMats[srcMat.name] = urpMat;
                    heroImporter.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), srcMat.name), urpMat);
                }
            }

            foreach (var kv in processedMats)
            {
                var urpMat = kv.Value;
                if (urpMat == null || IsFaceMaterialName(kv.Key) || ShouldPreserveFaceMaterial(urpMat)) continue;
                urpMat.shader = urpLit;

                Texture mainTex = urpMat.HasProperty("_BaseMap") ? urpMat.GetTexture("_BaseMap") : null;
                if (mainTex == null && extractedTextures.Count > 0)
                    mainTex = FindMatchingTexture(extractedTextures, kv.Key) ?? extractedTextures[0];

                if (mainTex != null)
                {
                    urpMat.SetTexture("_BaseMap", mainTex);
                    urpMat.SetColor("_BaseColor", Color.white);
                }
                else
                {
                    ApplyStyledHeroMaterial(urpMat, kv.Key);
                }
                EditorUtility.SetDirty(urpMat);
            }

            EditorUtility.SetDirty(heroImporter);
        }

        private static void ApplyStyledHeroMaterial(Material mat, string matName)
        {
            string m = matName.ToLowerInvariant();
            Color col = ResolveSurvivorFallbackColor(matName);
            mat.SetColor("_BaseColor", col);
            mat.DisableKeyword("_EMISSION");

            if (m.Contains("cybercyan"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.15f, 1.5f, 2.0f, 1f));
                mat.SetFloat("_Smoothness", 0.75f);
                mat.SetFloat("_Metallic", 0.35f);
            }
            else if (m.Contains("cosmicgold"))
            {
                mat.SetFloat("_Smoothness", 0.78f);
                mat.SetFloat("_Metallic", 0.85f);
            }
            else if (m.Contains("gunmetal") || m.Contains("titanium") || m.Contains("obsidian"))
            {
                mat.SetFloat("_Smoothness", 0.62f);
                mat.SetFloat("_Metallic", 0.65f);
            }
            else if (m.Contains("ch05_body1"))
            {
                mat.SetFloat("_Smoothness", 0.55f);
                mat.SetFloat("_Metallic", 0.45f);
            }
            else if (m.Contains("ch05_body"))
            {
                mat.SetFloat("_Smoothness", 0.40f);
                mat.SetFloat("_Metallic", 0.20f);
            }
            else
            {
                mat.SetFloat("_Smoothness", 0.32f);
                mat.SetFloat("_Metallic", 0.05f);
            }
        }

        private static Texture2D FindMatchingTexture(List<Texture2D> textures, string matName)
        {
            string m = matName.ToLowerInvariant();
            foreach (var t in textures)
            {
                string tn = t.name.ToLowerInvariant();
                if (tn.Contains(m) || m.Contains(tn)) return t;
            }
            foreach (var t in textures)
            {
                string tn = t.name.ToLowerInvariant();
                if (tn.Contains("diffuse") || tn.Contains("albedo") || tn.Contains("color") || tn.Contains("base"))
                    return t;
            }
            return null;
        }

        private static Color ResolveSurvivorFallbackColor(string matName)
        {
            string m = matName.ToLowerInvariant();
            if (m.Contains("cybercyan"))
                return new Color(0.08f, 0.86f, 0.98f, 1f);
            if (m.Contains("cosmicgold"))
                return new Color(0.92f, 0.72f, 0.22f, 1f);
            if (m.Contains("gunmetal"))
                return new Color(0.16f, 0.19f, 0.25f, 1f);
            if (m.Contains("obsidiantip"))
                return new Color(0.08f, 0.06f, 0.14f, 1f);
            if (m.Contains("whitetitanium"))
                return new Color(0.74f, 0.79f, 0.86f, 1f);
            if (m.Contains("whitefeather"))
                return new Color(0.91f, 0.93f, 0.96f, 1f);
            if (m.Contains("blackpupil"))
                return new Color(0.03f, 0.03f, 0.04f, 1f);
            if (m.Contains("blueiris"))
                return new Color(0.12f, 0.54f, 0.94f, 1f);
            if (m.Contains("sclerawhite"))
                return new Color(0.93f, 0.93f, 0.94f, 1f);
            if (m.Contains("eyewhiteliner"))
                return new Color(0.60f, 0.42f, 0.34f, 1f);
            if (m.Contains("skin") || m.Contains("face") || m.Contains("head") || m.Contains("pele") || m.Contains("eyelid"))
                return new Color(0.74f, 0.53f, 0.40f, 1f);
            if (m.Contains("ch05_body2"))
                return new Color(0.13f, 0.14f, 0.18f, 1f);
            if (m.Contains("ch05_body1"))
                return new Color(0.24f, 0.48f, 0.74f, 1f);
            if (m.Contains("joint") || m.Contains("beta_joints") || m.Contains("metal") || m.Contains("armor"))
                return new Color(0.18f, 0.24f, 0.32f, 1f);
            if (m.Contains("hair") || m.Contains("cabelo"))
                return new Color(0.14f, 0.10f, 0.08f, 1f);
            if (m.Contains("eye"))
                return new Color(0.10f, 0.78f, 0.95f, 1f);
            // Traje tático azul-ardósia Survivor em vez de branco lavado!
            return new Color(0.19f, 0.31f, 0.48f, 1f);
        }

        private static string SanitizeName(string raw)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                raw = raw.Replace(c, '_');
            return raw.Replace(":", "_").Trim();
        }
    }
}
