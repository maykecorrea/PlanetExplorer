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

        private const string MonsterAuthoredIdleFolder = "Assets/Resources/Animations/Monsters/";

        private static readonly string[] LoopClips = { "Idle", "Walk", "Run", "Idle_Authored" };
        /// <summary>Modelos com <c>ReweightSole</c>/<c>SpikeLegs</c> no MonsterLegRigCatalog (pesos refeitos numa cópia da malha).</summary>
        public static readonly string[] ReadableForSoleReweight = { "monster_slag_hound", "monster_shroom_warden", "monster_venom_stalker", "monster_photon_scorpion" };

        private static bool IsAuthoredIdle(string norm) =>
            norm.StartsWith(MonsterAuthoredIdleFolder, StringComparison.OrdinalIgnoreCase);

        private void OnPreprocessModel()
        {
            if (VaelMoraGuardianImportPostprocessor.PreprocessModel(assetPath, assetImporter)) return; // boss Vael (Fase 3)
            if (VaelMoraBossModelImport.PreprocessModel(assetPath, assetImporter)) return; // Guardiões da Fase 3 (modelos reais)
            string norm = assetPath.Replace("\\", "/");
            if (IsAuthoredIdle(norm))
            {
                // Idles autorados no Blender (só esqueleto + curvas): Legacy, mesmo bakeAxisConversion dos modelos, sem malha/material.
                var imp = (ModelImporter)assetImporter;
                imp.bakeAxisConversion = false;
                imp.animationType = ModelImporterAnimationType.Legacy;
                imp.importAnimation = true;
                imp.generateAnimations = ModelImporterGenerateAnimations.GenerateAnimations;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.importCameras = false;
                imp.importLights = false;
                imp.importBlendShapes = false;
                imp.resampleCurves = false;
                imp.animationCompression = ModelImporterAnimationCompression.Off;
                return;
            }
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
            if (VaelMoraGuardianImportPostprocessor.PreprocessAnimation(assetPath, assetImporter)) return; // boss Vael (Fase 3)
            if (VaelMoraBossModelImport.PreprocessAnimation(assetPath, assetImporter)) return; // Guardiões da Fase 3 (modelos reais)
            string norm = assetPath.Replace("\\", "/");
            if (!norm.StartsWith(MonsterModelsFolder, StringComparison.OrdinalIgnoreCase) && !IsAuthoredIdle(norm)) return;

            var importer = (ModelImporter)assetImporter;
            // Migração Unity 6.7: não materializa clipAnimations em modelos cujo .meta deixava a lista vazia
            // (clipes padrão); só configura quando o .meta já define clipes ou o arquivo é novo.
            var existingClips = importer.clipAnimations;
            if (!importer.importSettingsMissing && (existingClips == null || existingClips.Length == 0)) return;
            // Migração Unity 6.7: clipes já autorados no .meta são preservados (recriar a partir de defaultClipAnimations
            // reordenava os clipes e trocava os internalID, ex.: monster_mechanical_dragon).
            if (!importer.importSettingsMissing && existingClips != null && existingClips.Length > 0) return;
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

        /// <summary>
        /// Arma embutida solta na raiz (iron_general e rift_reaper): vira filha do osso da mão, com a pega autorada em
        /// PlanetDiscover.Presentation.MonsterEmbeddedWeaponGrips. As curvas antigas dos clipes no caminho da raiz ficam sem alvo.
        /// </summary>
        private void OnPostprocessModel(GameObject root)
        {
            string norm = assetPath.Replace("\\", "/");
            if (!norm.StartsWith(MonsterModelsFolder, StringComparison.OrdinalIgnoreCase)) return;
            string id = System.IO.Path.GetFileNameWithoutExtension(norm);
            if (!PlanetDiscover.Presentation.MonsterEmbeddedWeaponGrips.TryGet(id, out var g)) return;
            Transform weapon = root.transform.Find(g.Weapon);
            Transform hand = PlanetDiscover.Presentation.MonsterEmbeddedWeaponGrips.FindDeep(root.transform, g.HandBone);
            if (weapon == null || hand == null)
            {
                Debug.LogWarning($"[MonsterWeapon] {id}: arma '{g.Weapon}' ou mão '{g.HandBone}' não encontrada");
                return;
            }
            weapon.SetParent(hand, true);
            weapon.position += root.transform.TransformVector(g.PalmRoot - g.GripRoot);
            Debug.Log($"[MonsterWeapon] {id}: '{g.Weapon}' presa em {g.HandBone} (pega {g.GripRoot} -> punho {g.PalmRoot})");
        }

        /// <summary>
        /// Idle autorado: o FBX do clip traz também curvas estáticas dos nós que não são ossos (Armature, RootNode, vazios no lugar
        /// da malha), com a codificação de escala/eixo do Blender, que no modelo do Unity é outra. Ficam só as curvas dos ossos que
        /// formam o esqueleto do modelo (abaixo dos ossos de SkinnedMeshRenderer.bones), casadas pelo nome do osso e regravadas com o caminho
        /// do modelo; o resto do modelo não é tocado.
        /// </summary>
        private void OnPostprocessAnimation(GameObject root, AnimationClip clip)
        {
            string norm = assetPath.Replace("\\", "/");
            if (!IsAuthoredIdle(norm)) return;
            string id = System.IO.Path.GetFileNameWithoutExtension(norm);
            if (id.StartsWith("Idle_Authored_", StringComparison.Ordinal)) id = id.Substring("Idle_Authored_".Length);
            GameObject model = null;
            foreach (var dir in new[] { MonsterModelsFolder, "Assets/Resources/Models/KharDun/" })
                if ((model = AssetDatabase.LoadAssetAtPath<GameObject>(dir + id + ".fbx")) != null) break;
            if (model == null) { Debug.LogWarning($"[MonsterIdle] modelo de {id} não encontrado; clip sem filtro de ossos"); return; }
            // ossos do modelo por NOME (únicos no rig): o caminho no FBX do clip pode ter outro topo (raiz colapsada/Armature).
            // Esqueleto = tudo abaixo (inclusive) do osso mais alto de cada cadeia que deforma a malha, inclusive ossos sem peso que
            // carregam peças rígidas; ficam de fora os nós com malha e os contêineres acima do esqueleto (Armature, RootNode).
            var boneByName = new System.Collections.Generic.Dictionary<string, string>();
            var deform = new System.Collections.Generic.HashSet<Transform>();
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var b in smr.bones) if (b != null) deform.Add(b);
            var stack = new System.Collections.Generic.Stack<Transform>();
            foreach (var b in deform) if (b.parent == null || !deform.Contains(b.parent)) stack.Push(b);
            while (stack.Count > 0)
            {
                var t = stack.Pop();
                if (t.GetComponent<Renderer>() != null || t.GetComponent<MeshFilter>() != null) continue;
                boneByName[t.name] = AnimationUtility.CalculateTransformPath(t, model.transform);
                foreach (Transform c in t) stack.Push(c);
            }
            int kept = 0, dropped = 0; string sample = null;
            foreach (var bnd in AnimationUtility.GetCurveBindings(clip))
            {
                var curve = AnimationUtility.GetEditorCurve(clip, bnd);
                AnimationUtility.SetEditorCurve(clip, bnd, null);
                int slash = bnd.path.LastIndexOf('/');
                string leaf = slash >= 0 ? bnd.path.Substring(slash + 1) : bnd.path;
                if (!boneByName.TryGetValue(leaf, out string modelPath)) { dropped++; continue; }
                // o caminho do modelo tem de terminar no caminho do clip (só muda o topo); senão é outro nó com o mesmo nome
                if (modelPath != bnd.path && !modelPath.EndsWith("/" + bnd.path, StringComparison.Ordinal) && !bnd.path.EndsWith("/" + modelPath, StringComparison.Ordinal)
                    && bnd.path.Contains("/") && modelPath.Contains("/"))
                {
                    string ca = bnd.path.Substring(bnd.path.IndexOf('/') + 1), mb = modelPath.Substring(modelPath.IndexOf('/') + 1);
                    if (!mb.EndsWith(ca, StringComparison.Ordinal) && !ca.EndsWith(mb, StringComparison.Ordinal)) { dropped++; continue; }
                }
                var nb = bnd; nb.path = modelPath; AnimationUtility.SetEditorCurve(clip, nb, curve); kept++;
                if (sample == null && modelPath != bnd.path) sample = bnd.path + " -> " + modelPath;
            }
            Debug.Log($"[MonsterIdle] {id}: {kept} curvas de osso, {dropped} removidas (nós que não são ossos){(sample != null ? "; caminho remapeado ex.: " + sample : "")}");
        }

        private static readonly string[] LinearDataTokens = { "orm", "ao", "mask", "maskmap", "aomap" };

        private static bool IsLinearDataTexture(string lowerFileNameWithoutExt)
        {
            if (string.IsNullOrEmpty(lowerFileNameWithoutExt)) return false;
            if (lowerFileNameWithoutExt.Contains("metallic")
                || lowerFileNameWithoutExt.Contains("smoothness")
                || lowerFileNameWithoutExt.Contains("roughness")
                || lowerFileNameWithoutExt.Contains("occlusion"))
                return true;
            var tokens = lowerFileNameWithoutExt.Split(new[] { '_', '-', '.', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < tokens.Length; i++)
                if (Array.IndexOf(LinearDataTokens, tokens[i]) >= 0) return true;
            return false;
        }

        private void OnPreprocessTexture()
        {
            if (VaelMoraGuardianImportPostprocessor.PreprocessTexture(assetPath, assetImporter)) return; // boss Vael (Fase 3)
            if (VaelMoraBossModelImport.PreprocessTexture(assetPath, assetImporter)) return; // Guardiões da Fase 3 (modelos reais)
            string norm = assetPath.Replace("\\", "/");
            if (!norm.StartsWith(MonsterTexturesFolder, StringComparison.OrdinalIgnoreCase)) return;

            var importer = (TextureImporter)assetImporter;
            string lower = norm.ToLowerInvariant();
            string fileName = System.IO.Path.GetFileNameWithoutExtension(lower);
            if (lower.Contains("normal") || lower.Contains("nrm"))
            {
                importer.textureType = TextureImporterType.NormalMap;
            }
            else if (IsLinearDataTexture(fileName))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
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
