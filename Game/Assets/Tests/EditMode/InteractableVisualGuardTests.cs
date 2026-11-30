using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// TRAVA PERMANENTE (29/11): nenhum interagível com prompt "[F] ..." sem visual 3D.
    /// Origem: Socket_Checkpoint_B/C do Cenário A ficaram só com o prompt — o passe da Zona A apagou o prop_crystal_pedestal.
    /// Varre TODAS as cenas do build e TODOS os prefabs. Regras: docs/INTERACTABLE_VISUAL_GUARD.md.
    /// </summary>
    public class InteractableVisualGuardTests
    {
        private readonly List<Object> _temp = new List<Object>();

        [TearDown]
        public void Cleanup()
        {
            foreach (var o in _temp) if (o != null) Object.DestroyImmediate(o);
            _temp.Clear();
            InteractableVisualGuard.ResetRuntimeState();
        }

        private GameObject Temp(GameObject go) { _temp.Add(go); return go; }

        private static Material LitMaterial() => new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));

        // ------------------------------------------------------------------ regras unitárias
        [Test]
        public void EmptySocket_HasNoVisual()
        {
            var go = Temp(new GameObject("Socket_Checkpoint_Test"));
            var c = InteractableVisualGuard.CheckOwnVisual(go, true);
            Assert.IsFalse(c.Ok);
            Assert.IsFalse(InteractableVisualGuard.CheckSceneInteractable(go, new List<Renderer>()).Ok);
        }

        [Test]
        public void ChildMesh_WithValidMaterial_IsVisual()
        {
            var go = Temp(new GameObject("Socket_Chest_Test"));
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.SetParent(go.transform, false);
            cube.GetComponent<Renderer>().sharedMaterial = LitMaterial();
            Assert.IsTrue(InteractableVisualGuard.CheckOwnVisual(go, true).Ok);
        }

        [Test]
        public void NullMaterial_Fails()
        {
            var go = Temp(new GameObject("Socket_Chest_Null"));
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.SetParent(go.transform, false);
            cube.GetComponent<Renderer>().sharedMaterials = new Material[] { null };
            var c = InteractableVisualGuard.CheckOwnVisual(go, true);
            Assert.IsFalse(c.Ok);
            StringAssert.Contains("material nulo", c.Reason);
        }

        [Test]
        public void ErrorShader_Fails()
        {
            var go = Temp(new GameObject("Socket_NPC_Err"));
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.SetParent(go.transform, false);
            var err = Shader.Find("Hidden/InternalErrorShader");
            Assume.That(err != null);
            cube.GetComponent<Renderer>().sharedMaterial = new Material(err);
            Assert.IsFalse(InteractableVisualGuard.CheckOwnVisual(go, true).Ok);
        }

        [Test]
        public void MeshRendererWithoutMesh_Fails()
        {
            var go = Temp(new GameObject("Socket_Portal_NoMesh"));
            go.AddComponent<MeshFilter>();
            go.AddComponent<MeshRenderer>().sharedMaterial = LitMaterial();
            Assert.IsFalse(InteractableVisualGuard.CheckOwnVisual(go, true).Ok);
        }

        [Test]
        public void DisabledOnlyRenderer_Fails()
        {
            var go = Temp(new GameObject("Socket_Checkpoint_Off"));
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.SetParent(go.transform, false);
            cube.GetComponent<Renderer>().sharedMaterial = LitMaterial();
            cube.GetComponent<Renderer>().enabled = false;
            Assert.IsFalse(InteractableVisualGuard.CheckOwnVisual(go, true).Ok);
        }

        [Test]
        public void NeighbourProp_OnTopOfSocket_Counts_FarProp_DoesNot()
        {
            var sock = Temp(new GameObject("Socket_Checkpoint_N"));
            sock.transform.position = new Vector3(10f, 0f, 10f);
            var prop = Temp(GameObject.CreatePrimitive(PrimitiveType.Cylinder));
            prop.name = "prop_crystal_pedestal";
            prop.GetComponent<Renderer>().sharedMaterial = LitMaterial();
            prop.transform.position = new Vector3(10.4f, 1f, 10f);
            var list = new List<Renderer> { prop.GetComponent<Renderer>() };
            Assert.IsTrue(InteractableVisualGuard.CheckSceneInteractable(sock, list).Ok);
            prop.transform.position = new Vector3(16f, 1f, 10f);
            Assert.IsFalse(InteractableVisualGuard.CheckSceneInteractable(sock, list).Ok, "prop a 6 m não é o visual do checkpoint");
        }

        [Test]
        public void GroundTile_NeverCountsAsVisual()
        {
            var ground = Temp(GameObject.CreatePrimitive(PrimitiveType.Cube));
            ground.name = "TerrainA_Tile_00";
            ground.transform.localScale = new Vector3(80f, 0.2f, 80f);
            ground.GetComponent<Renderer>().sharedMaterial = LitMaterial();
            Assert.IsTrue(InteractableVisualGuard.IsGroundLike(ground.GetComponent<Renderer>()));
        }

        [Test]
        public void PromptSocketRules_MatchRuntimeScan()
        {
            Assert.IsTrue(InteractableVisualGuard.IsPromptSocketName("Socket_Checkpoint_B"));
            Assert.IsTrue(InteractableVisualGuard.IsPromptSocketName("Socket_Chest_01"));
            Assert.IsTrue(InteractableVisualGuard.IsPromptSocketName("Socket_Camp_Hearth"));
            Assert.IsFalse(InteractableVisualGuard.IsPromptSocketName("Socket_Encounter_M1_Enemy_01"));
            Assert.IsFalse(InteractableVisualGuard.IsPromptSocketName("Socket_PlayerSpawn_Crash"));
            Assert.IsFalse(InteractableVisualGuard.IsPromptSocketName("Socket_Camp_Supplies"));
            Assert.IsFalse(InteractableVisualGuard.IsPromptSocketName("Socket_Wreckage_01"));
        }

        [Test]
        public void Runtime_LogsLoudErrorOnce_ForInteractableWithoutVisual()
        {
            var go = Temp(new GameObject("Socket_Checkpoint_RuntimeEmpty"));
            go.transform.position = new Vector3(5000f, 0f, 5000f);
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"\[VISUAL-GUARD\] INTERAGÍVEL SEM VISUAL 3D"));
            Assert.IsFalse(InteractableVisualGuard.VerifyRuntime(go, "teste"));
            Assert.IsFalse(InteractableVisualGuard.VerifyRuntime(go, "teste")); // 2ª vez não loga de novo
            Assert.AreEqual(1, InteractableVisualGuard.RuntimeErrorCount);
        }

        // ------------------------------------------------------------------ monólito
        [Test]
        public void CheckpointMonolith_Prefab_IsComplete_AndSized()
        {
            var prefab = Resources.Load<GameObject>(CheckpointMonolithVisual.PrefabResourcePath);
            Assert.IsNotNull(prefab, "prefab do monólito ausente em Resources/" + CheckpointMonolithVisual.PrefabResourcePath);
            var mono = prefab.GetComponent<CheckpointMonolithVisual>();
            Assert.IsNotNull(mono);
            Assert.IsNotNull(mono.CrystalRenderer); Assert.IsNotNull(mono.RuneRenderer); Assert.IsNotNull(mono.RuneCircleRenderer);
            Assert.IsNotNull(mono.GlowLight); Assert.IsNotNull(mono.Motes); Assert.IsNotNull(mono.CrystalPivot);
            Assert.IsTrue(InteractableVisualGuard.CheckOwnVisual(prefab, false).Ok, InteractableVisualGuard.CheckOwnVisual(prefab, false).Reason);
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
                Assert.IsTrue(InteractableVisualGuard.IsRenderableVisual(r, false, out string p), p);
            var anchor = mono.RuneCircleRenderer.GetComponent<VfxGroundAnchor>();
            Assert.IsNotNull(anchor, "anel de runas precisa do VfxGroundAnchor (pousa na normal do terreno)");
            Assert.AreEqual(CheckpointMonolithMeshes.RuneCircleDiameter * 0.5f, anchor.AreaRadius, 1e-3f, "AreaRadius = raio do anel");
            var col = prefab.GetComponentInChildren<CapsuleCollider>(true);
            Assert.IsNotNull(col, "colisor sólido na base");
            Assert.IsFalse(col.isTrigger);
            var inst = Temp((GameObject)Object.Instantiate(prefab));
            var b = new Bounds(inst.transform.position, Vector3.zero);
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>()) b.Encapsulate(r.bounds);
            Assert.That(b.size.y, Is.InRange(2.0f, 3.2f), "altura coerente com o herói (≈1,8 m)");
        }

        [Test]
        public void CheckpointMonolith_States_InactiveDim_ActiveBright()
        {
            Assert.Less(CheckpointMonolithVisual.CrystalEmission(0f, 1f), CheckpointMonolithVisual.CrystalEmission(1f, 0f) * 0.4f);
            Assert.Less(CheckpointMonolithVisual.LightIntensity(0f, 1f), CheckpointMonolithVisual.LightIntensity(1f, 0f) * 0.4f);
            Assert.Greater(CheckpointMonolithVisual.RuneIntensity(1f, 1f), CheckpointMonolithVisual.RuneIntensity(1f, 0f), "pulso");
            var prefab = Resources.Load<GameObject>(CheckpointMonolithVisual.PrefabResourcePath);
            var inst = Temp((GameObject)Object.Instantiate(prefab));
            var mono = inst.GetComponent<CheckpointMonolithVisual>();
            mono.SetActivated(false, true);
            mono.StepForCapture(0.1f);
            float lOff = mono.GlowLight.intensity;
            mono.SetActivated(true, false);
            for (int i = 0; i < 90; i++) mono.StepForCapture(1f / 30f);
            Assert.IsTrue(mono.IsActivated);
            Assert.AreEqual(1f, mono.Level01, 1e-3f);
            Assert.Greater(mono.GlowLight.intensity, lOff * 3f);
        }

        // ------------------------------------------------------------------ varredura do projeto
        private static IEnumerable<string> BuildScenes() =>
            EditorBuildSettings.scenes.Where(s => s.enabled && !string.IsNullOrEmpty(s.path)).Select(s => s.path);

        [Test]
        public void AllBuildScenes_EveryInteractableHasRenderableVisual()
        {
            var problems = new List<string>();
            int checkedCount = 0;
            foreach (var path in BuildScenes())
            {
                Assert.IsTrue(File.Exists(path), "cena do build ausente: " + path);
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                checkedCount += InteractableVisualGuard.CollectSceneInteractables(scene).Count;
                problems.AddRange(InteractableVisualGuard.AuditScene(scene));
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Assert.Greater(checkedCount, 10, "a varredura precisa achar os interagíveis das cenas");
            Assert.IsEmpty(problems, "Interagíveis SEM VISUAL 3D:\n" + string.Join("\n", problems));
        }

        [Test]
        public void AllBuildScenes_EveryCheckpointSocketHasMonolithOrModel_AndCollider()
        {
            foreach (var path in BuildScenes())
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var root = InteractableVisualGuard.FindSocketsRoot(scene);
                if (root == null) continue;
                foreach (Transform s in root)
                {
                    if (!s.name.StartsWith("Socket_Checkpoint_")) continue;
                    var mono = CheckpointMonolithVisual.FindOn(s);
                    if (mono == null) continue; // checkpoints com prop_crystal_pedestal (B/C): cobertos pela varredura acima
                    Assert.IsNotNull(mono.GetComponentInChildren<Collider>(), $"{scene.name}/{s.name}: monólito sem colisor");
                    Assert.Less(Mathf.Abs(mono.transform.position.y - s.position.y), 1.5f, $"{scene.name}/{s.name}: monólito fora do chão");
                }
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void CenarioA_CheckpointsBandC_HaveMonolith()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Scene_KharDun_CenarioA.unity", OpenSceneMode.Single);
            foreach (var n in new[] { "Socket_Checkpoint_B", "Socket_Checkpoint_C" })
            {
                var s = GameObject.Find(n);
                Assert.IsNotNull(s, n);
                Assert.IsNotNull(CheckpointMonolithVisual.FindOn(s.transform), n + " sem monólito (bug do checkpoint invisível)");
            }
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void AllPrefabs_InteractablesHaveRenderableVisual()
        {
            var problems = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go != null) problems.AddRange(InteractableVisualGuard.AuditPrefabRoot(go, path));
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void BuildGate_IsRegistered()
        {
            var t = System.AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("PlanetDiscover.EditorTools.InteractableVisualBuildGate", false))
                .FirstOrDefault(x => x != null);
            Assert.IsNotNull(t, "hook de pré-build (IPreprocessBuildWithReport) ausente");
            Assert.IsTrue(typeof(UnityEditor.Build.IPreprocessBuildWithReport).IsAssignableFrom(t));
        }
    }
}
