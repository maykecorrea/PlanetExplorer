using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// TRAVA PERMANENTE: nenhum interagível (prompt "[F] ...") sem visual 3D, sem material nulo, sem shader de erro.
    /// Varre todas as cenas do build (sockets com prompt + IWorldInteractable) e todos os prefabs do projeto.
    /// Menu: Planet Discover/Validar/Interagíveis sem visual 3D
    /// Batch: Unity -batchmode -executeMethod PlanetDiscover.EditorTools.InteractableVisualValidator.RunBatch
    /// O build é bloqueado por <see cref="InteractableVisualBuildGate"/>.
    /// </summary>
    public static class InteractableVisualValidator
    {
        public static IEnumerable<string> BuildScenePaths() =>
            EditorBuildSettings.scenes.Where(s => s.enabled && !string.IsNullOrEmpty(s.path)).Select(s => s.path);

        /// <summary>Roda tudo. Restaura as cenas abertas no fim. Retorna as linhas de problema (vazio = ok).</summary>
        public static List<string> ValidateAll(bool includePrefabs = true)
        {
            var problems = new List<string>();
            SceneSetup[] setup = null;
            try
            {
                setup = EditorSceneManager.GetSceneManagerSetup();
                foreach (var path in BuildScenePaths())
                {
                    if (!File.Exists(path)) { problems.Add($"{path}: cena do build não existe"); continue; }
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    problems.AddRange(InteractableVisualGuard.AuditScene(scene));
                }
            }
            finally
            {
                if (setup != null && setup.Length > 0 && setup.Any(s => !string.IsNullOrEmpty(s.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
            if (includePrefabs) problems.AddRange(ValidatePrefabs());
            return problems;
        }

        public static List<string> ValidatePrefabs()
        {
            var problems = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) continue;
                problems.AddRange(InteractableVisualGuard.AuditPrefabRoot(go, path));
            }
            return problems;
        }

        [MenuItem("Planet Discover/Validar/Interagíveis sem visual 3D")]
        public static void RunFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var p = ValidateAll();
            if (p.Count == 0) EditorUtility.DisplayDialog("Trava de visual 3D", "OK: todo interagível tem visual 3D válido.", "OK");
            else
            {
                foreach (var l in p) Debug.LogError(InteractableVisualGuard.LogTag + " " + l);
                EditorUtility.DisplayDialog("Trava de visual 3D", $"{p.Count} interagível(is) sem visual 3D — veja o Console.", "OK");
            }
        }

        public static void RunBatch()
        {
            int code = 0;
            try
            {
                var p = ValidateAll();
                foreach (var l in p) Debug.LogError(InteractableVisualGuard.LogTag + " " + l);
                Debug.Log($"{InteractableVisualGuard.LogTag} RESULTADO: {(p.Count == 0 ? "OK" : p.Count + " problema(s)")}");
                code = p.Count == 0 ? 0 : 2;
            }
            catch (Exception e) { Debug.LogError(InteractableVisualGuard.LogTag + " falha: " + e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }

    /// <summary>Bloqueia QUALQUER build de player se algum interagível estiver sem visual 3D.</summary>
    public sealed class InteractableVisualBuildGate : IPreprocessBuildWithReport
    {
        public int callbackOrder => -1000;

        /// <summary>Só para o autoteste do gate (batch): força problemas extras.</summary>
        internal static List<string> SelfTestExtraProblems;

        public void OnPreprocessBuild(BuildReport report)
        {
            List<string> problems;
            try { problems = InteractableVisualValidator.ValidateAll(); }
            catch (Exception e)
            {
                // falha interna do validador não pode passar em silêncio
                throw new BuildFailedException($"{InteractableVisualGuard.LogTag} validador falhou no pré-build: {e.Message}");
            }
            if (SelfTestExtraProblems != null) problems.AddRange(SelfTestExtraProblems);
            if (problems.Count == 0)
            {
                Debug.Log($"{InteractableVisualGuard.LogTag} pré-build OK: todos os interagíveis têm visual 3D.");
                return;
            }
            foreach (var l in problems) Debug.LogError(InteractableVisualGuard.LogTag + " " + l);
            throw new BuildFailedException(
                $"{InteractableVisualGuard.LogTag} BUILD BLOQUEADO: {problems.Count} interagível(is) sem visual 3D / material inválido. " +
                "Primeiro: " + problems[0] + " — ver docs/INTERACTABLE_VISUAL_GUARD.md");
        }

        /// <summary>Batch: prova que o gate passa no projeto e bloqueia com um problema injetado (sem buildar player).</summary>
        public static void SelfTestBatch()
        {
            int code = 0;
            var gate = new InteractableVisualBuildGate();
            try { gate.OnPreprocessBuild(null); Debug.Log("[VISUAL-GUARD] selftest 1/2 OK: projeto passa no gate"); }
            catch (Exception e) { Debug.LogError("[VISUAL-GUARD] selftest 1/2 FALHOU: " + e.Message); code = 2; }
            SelfTestExtraProblems = new List<string> { "SelfTest/Socket_Checkpoint_Fake: sem visual" };
            try { gate.OnPreprocessBuild(null); Debug.LogError("[VISUAL-GUARD] selftest 2/2 FALHOU: gate não bloqueou"); code = 3; }
            catch (BuildFailedException e) { Debug.Log("[VISUAL-GUARD] selftest 2/2 OK: gate bloqueou → " + e.Message); }
            finally { SelfTestExtraProblems = null; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}
