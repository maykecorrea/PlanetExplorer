using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Gera os assets do Monólito de Checkpoint (malhas procedurais, materiais, textura de runas, prefab em Resources)
    /// e coloca o monólito em todo Socket_Checkpoint_* que esteja SEM visual 3D nas cenas do build.
    /// Batch: -executeMethod PlanetDiscover.EditorTools.CheckpointMonolithBaker.ApplyBatch
    /// Capturas: -executeMethod PlanetDiscover.EditorTools.CheckpointMonolithBaker.CaptureBatch (env PD_CHKVIS_OUT)
    /// </summary>
    public static class CheckpointMonolithBaker
    {
        public const string ModelDir = "Assets/Resources/Models/Checkpoint";
        public const string MatDir = "Assets/Resources/Materials/Checkpoint";
        public const string TexDir = "Assets/Resources/Textures/Checkpoint";
        public const string PrefabDir = "Assets/Resources/Prefabs/World";
        public const string PrefabPath = PrefabDir + "/PD_CheckpointMonolith.prefab";
        private const string StoneSrcMat = "Assets/Resources/Materials/KharDun/EnvFase1/Mat_EnvF1_Edge_prop_basalt_columns_Rock.mat";
        private const string MoteSrcMat = "Assets/Resources/Materials/KharDun/EnvFase1/Mat_EnvF1_FxGlowAdd.mat";
        private const string CrystalShaderPath = "Assets/Resources/Shaders/Environment/PD_KharDunCrystalFaceted.shader";
        private const string RuneDecalShader = "PlanetDiscover/VFX/GroundRuneDecal";

        // ------------------------------------------------------------------ assets
        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static Mesh SaveMesh(Mesh m, string file)
        {
            string path = $"{ModelDir}/{file}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                existing.Clear();
                EditorUtility.CopySerialized(m, existing);
                existing.name = m.name;
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(m);
                return existing;
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static Material SaveMat(Material m, string file)
        {
            string path = $"{MatDir}/{file}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                existing.shader = m.shader;
                existing.CopyPropertiesFromMaterial(m);
                existing.shaderKeywords = m.shaderKeywords;
                existing.globalIlluminationFlags = m.globalIlluminationFlags;
                existing.renderQueue = m.renderQueue;
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(m);
                return existing;
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        public static GameObject EnsureAssets()
        {
            EnsureFolder(ModelDir); EnsureFolder(MatDir); EnsureFolder(TexDir); EnsureFolder(PrefabDir);

            var stoneMesh = SaveMesh(CheckpointMonolithMeshes.BuildStone(), "Mesh_Checkpoint_Stone");
            var runeMesh = SaveMesh(CheckpointMonolithMeshes.BuildRunes(), "Mesh_Checkpoint_Runes");
            var crystalMesh = SaveMesh(CheckpointMonolithMeshes.BuildCrystal(), "Mesh_Checkpoint_Crystal");
            var shardMesh = SaveMesh(CheckpointMonolithMeshes.BuildShard(), "Mesh_Checkpoint_Shard");
            var circleMesh = SaveMesh(CheckpointMonolithMeshes.BuildGroundQuad(CheckpointMonolithMeshes.RuneCircleDiameter), "Mesh_Checkpoint_RuneCircle");

            // textura (máscara linear no canal R)
            string texPath = TexDir + "/Tex_Checkpoint_RuneCircle.png";
            var tex = CheckpointMonolithMeshes.BuildRuneCircleTexture();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
            ti.sRGBTexture = false; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp; ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.maxTextureSize = 1024; ti.anisoLevel = 4;
            ti.SaveAndReimport();
            var runeTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

            // pedra: mesma família de basalto do cenário, um pouco mais fria/escura (pedra antiga)
            var stoneSrc = AssetDatabase.LoadAssetAtPath<Material>(StoneSrcMat);
            Material stone = stoneSrc != null ? new Material(stoneSrc) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            stone.name = "Mat_Checkpoint_Stone";
            if (stone.HasProperty("_BaseColor")) stone.SetColor("_BaseColor", new Color(0.95f, 0.92f, 1.0f, 1f));
            if (stone.HasProperty("_Color")) stone.SetColor("_Color", new Color(0.95f, 0.92f, 1.0f, 1f));
            if (stone.HasProperty("_Smoothness")) stone.SetFloat("_Smoothness", 0.32f);
            stone.enableInstancing = true;
            stone = SaveMat(stone, "Mat_Checkpoint_Stone");

            var csh = AssetDatabase.LoadAssetAtPath<Shader>(CrystalShaderPath) ?? Shader.Find("PlanetDiscover/KharDun/CrystalFaceted");
            var crystal = new Material(csh) { name = "Mat_Checkpoint_Crystal" };
            crystal.SetColor("_BaseColor", new Color(0.05f, 0.20f, 0.30f, 1f));
            crystal.SetColor("_DeepColor", new Color(0.01f, 0.025f, 0.07f, 1f));
            crystal.SetColor("_CoreColor", new Color(0.45f, 1.35f, 1.9f, 1f));
            crystal.SetColor("_RimColor", new Color(0.9f, 1.9f, 2.6f, 1f));
            crystal.SetFloat("_EmissionStrength", 1f);
            crystal.SetFloat("_RimStrength", 1f);
            crystal.SetFloat("_RimPower", 2.6f);
            crystal.SetFloat("_Facet", 0.9f);
            crystal.SetFloat("_FacetVariation", 0.85f);
            crystal.SetFloat("_HeightRange", 2.0f);
            crystal.SetFloat("_TipBoost", 1.8f);
            crystal.SetFloat("_Smoothness", 0.93f);
            crystal.SetFloat("_PulseAmount", 0.2f);
            crystal.SetFloat("_PulseSpeed", 1.4f);
            crystal = SaveMat(crystal, "Mat_Checkpoint_Crystal");

            // runas: mesmo shader facetado (emissão embutida, sem keyword _EMISSION que o URP derruba ao salvar)
            var rune = new Material(csh) { name = "Mat_Checkpoint_Runes" };
            rune.SetColor("_BaseColor", new Color(0.02f, 0.06f, 0.09f, 1f));
            rune.SetColor("_DeepColor", new Color(0.02f, 0.06f, 0.09f, 1f));
            rune.SetColor("_CoreColor", new Color(0.25f, 0.85f, 1.6f, 1f));
            rune.SetColor("_RimColor", new Color(0.4f, 1.1f, 1.8f, 1f));
            rune.SetFloat("_EmissionStrength", 1f);
            rune.SetFloat("_RimStrength", 0.3f);
            rune.SetFloat("_Facet", 0f);
            rune.SetFloat("_FacetVariation", 0f);
            rune.SetFloat("_HeightRange", 0.2f);
            rune.SetFloat("_TipBoost", 0f);
            rune.SetFloat("_Smoothness", 0.6f);
            rune.SetFloat("_PulseAmount", 0.15f);
            rune.SetFloat("_PulseSpeed", 2.1f);
            rune = SaveMat(rune, "Mat_Checkpoint_Runes");

            var dsh = Shader.Find(RuneDecalShader);
            var circle = new Material(dsh) { name = "Mat_Checkpoint_RuneCircle" };
            circle.SetTexture("_MainTex", runeTex);
            circle.SetColor("_Color", new Color(0.10f, 0.62f, 1.30f, 1f));
            circle.SetColor("_AccentColor", new Color(0.30f, 1.20f, 2.0f, 1f));
            circle.SetFloat("_EmissionPower", 2.2f);
            circle.SetFloat("_SpinSpeed", 0.12f);
            circle.SetFloat("_PulseSpeed", 1.6f);
            circle.SetFloat("_Dissolve", 0f);
            circle.SetFloat("_Alpha", 1f);
            circle = SaveMat(circle, "Mat_Checkpoint_RuneCircle");

            var moteMat = AssetDatabase.LoadAssetAtPath<Material>(MoteSrcMat);

            AssetDatabase.SaveAssets();

            // ------------------------------------------------------------------ prefab
            var root = new GameObject(CheckpointMonolithVisual.InstanceName);
            try
            {
                var mono = root.AddComponent<CheckpointMonolithVisual>();

                var stoneGo = MakeMesh(root.transform, "Stone_Plinth_And_Claws", stoneMesh, stone, ShadowCastingMode.On);
                var runeGo = MakeMesh(root.transform, "Runes_Inlay", runeMesh, rune, ShadowCastingMode.Off);
                var circleGo = MakeMesh(root.transform, "RuneCircle_Ground", circleMesh, circle, ShadowCastingMode.Off);
                circleGo.transform.localPosition = new Vector3(0f, 0.035f, 0f);
                // anel de runas pousa na normal do terreno (padrão VfxGroundAnchor, fix/vfx-aura-alignment)
                var anchor = circleGo.AddComponent<VfxGroundAnchor>();
                anchor.Target = null;
                anchor.Lift = 0.035f;
                anchor.AreaRadius = CheckpointMonolithMeshes.RuneCircleDiameter * 0.5f;
                anchor.Yaw = VfxGroundAnchor.YawMode.Fixed;
                anchor.AlignToTerrain = true;
                anchor.ResampleInterval = 1f; // objeto parado: amostra pouco

                var pivot = new GameObject("CrystalPivot").transform;
                pivot.SetParent(root.transform, false);
                pivot.localPosition = new Vector3(0f, CheckpointMonolithMeshes.CrystalPivotY, 0f);
                var crystalGo = MakeMesh(pivot, "Crystal_Core", crystalMesh, crystal, ShadowCastingMode.On);

                var orbit = new GameObject("ShardOrbit").transform;
                orbit.SetParent(root.transform, false);
                orbit.localPosition = new Vector3(0f, CheckpointMonolithMeshes.CrystalPivotY - 0.15f, 0f);
                var shards = new List<Renderer>();
                for (int i = 0; i < 3; i++)
                {
                    float a = i / 3f * Mathf.PI * 2f;
                    var sg = MakeMesh(orbit, "Crystal_Shard_" + i, shardMesh, crystal, ShadowCastingMode.Off);
                    sg.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.82f, (i - 1) * 0.22f, Mathf.Sin(a) * 0.82f);
                    sg.transform.localRotation = Quaternion.Euler(18f * (i - 1), i * 40f, 14f);
                    shards.Add(sg.GetComponent<Renderer>());
                }

                var lg = new GameObject("CheckpointGlowLight").transform;
                lg.SetParent(root.transform, false);
                lg.localPosition = new Vector3(0f, 1.75f, 0f);
                var light = lg.gameObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = mono.LightColor;
                light.intensity = 0.7f;
                light.range = 4.5f;
                light.shadows = LightShadows.None;

                var motesGo = new GameObject("Motes_Rising");
                motesGo.transform.SetParent(root.transform, false);
                motesGo.transform.localPosition = new Vector3(0f, 0.55f, 0f);
                motesGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                var ps = motesGo.AddComponent<ParticleSystem>();
                ConfigureMotes(ps, moteMat);

                // colisor sólido na base (o herói não atravessa); camada de obstáculo do mundo
                var colGo = new GameObject("Collider_Base");
                colGo.transform.SetParent(root.transform, false);
                int obstacle = LayerMask.NameToLayer(SolidWorldPropColliders.ObstacleLayerName);
                if (obstacle >= 0) colGo.layer = obstacle;
                var cap = colGo.AddComponent<CapsuleCollider>();
                cap.center = new Vector3(0f, 1.25f, 0f);
                cap.radius = 1.05f;
                cap.height = 2.5f;
                cap.direction = 1;

                mono.CrystalRenderer = crystalGo.GetComponent<Renderer>();
                mono.ShardRenderers = shards.ToArray();
                mono.RuneRenderer = runeGo.GetComponent<Renderer>();
                mono.RuneCircleRenderer = circleGo.GetComponent<Renderer>();
                mono.GlowLight = light;
                mono.Motes = ps;
                mono.CrystalPivot = pivot;
                mono.ShardOrbit = orbit;

                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool ok);
                if (!ok || prefab == null) throw new Exception("falha ao salvar " + PrefabPath);
                Debug.Log("[CheckpointMonolith] prefab salvo: " + PrefabPath);
                return prefab;
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static GameObject MakeMesh(Transform parent, string name, Mesh mesh, Material mat, ShadowCastingMode shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows;
            mr.receiveShadows = true;
            return go;
        }

        private static void ConfigureMotes(ParticleSystem ps, Material mat)
        {
            var main = ps.main;
            main.duration = 5f; main.loop = true; main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.10f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0.95f, 1f, 0.9f), new Color(0.85f, 1f, 1f, 0.7f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.04f;
            main.maxParticles = 160;
            var em = ps.emission; em.rateOverTime = 1.5f;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 14f; sh.radius = 0.55f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(0.5f, 0.95f, 1f), 0f), new GradientColorKey(new Color(0.8f, 1f, 1f), 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.6f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.3f));
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.6f;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = mat != null ? mat : new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        // ------------------------------------------------------------------ cenas
        /// <summary>Coloca o monólito em todo Socket_Checkpoint_* sem visual 3D da cena aberta. Retorna os nomes corrigidos.</summary>
        public static List<string> PlaceMissingInScene(Scene scene, GameObject prefab)
        {
            var fixedNames = new List<string>();
            var root = InteractableVisualGuard.FindSocketsRoot(scene);
            if (root == null) return fixedNames;
            var visuals = InteractableVisualGuard.CollectSceneVisuals(scene);
            foreach (Transform sock in root)
            {
                if (!sock.name.StartsWith("Socket_Checkpoint_", StringComparison.Ordinal)) continue;
                if (CheckpointMonolithVisual.FindOn(sock) != null) continue;
                var c = InteractableVisualGuard.CheckSceneInteractable(sock.gameObject, visuals);
                if (c.Ok) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, sock);
                inst.name = CheckpointMonolithVisual.InstanceName;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;
                inst.transform.position = new Vector3(sock.position.x, GroundYUnder(sock.position, 1.2f, inst) - 0.04f, sock.position.z);
                Physics.SyncTransforms();
                foreach (var a in inst.GetComponentsInChildren<VfxGroundAnchor>(true)) a.Snap();
                fixedNames.Add($"{scene.name}/{sock.name}");
                Debug.Log($"[CheckpointMonolith] {scene.name}/{sock.name}: monólito colocado em {inst.transform.position} (antes: {c.Reason})");
            }
            return fixedNames;
        }

        /// <summary>Menor altura de chão sob o círculo da base (raio r), ignorando o próprio monólito e gatilhos.</summary>
        public static float GroundYUnder(Vector3 p, float r, GameObject ignore)
        {
            float best = float.PositiveInfinity;
            for (int i = 0; i <= 8; i++)
            {
                Vector3 q = i == 0 ? p : p + new Vector3(Mathf.Cos(i / 8f * Mathf.PI * 2f), 0f, Mathf.Sin(i / 8f * Mathf.PI * 2f)) * r;
                var hits = Physics.RaycastAll(q + Vector3.up * 6f, Vector3.down, 14f, ~0, QueryTriggerInteraction.Ignore);
                float top = float.NegativeInfinity;
                foreach (var h in hits)
                {
                    if (ignore != null && h.collider.transform.IsChildOf(ignore.transform)) continue;
                    if (SolidWorldPropColliders.IsSolidPropName(h.collider.name) && !h.collider.name.StartsWith("Terrain", StringComparison.Ordinal)) continue;
                    if (h.point.y > top) top = h.point.y;
                }
                if (!float.IsNegativeInfinity(top) && Mathf.Abs(top - p.y) < 2f) best = Mathf.Min(best, top);
            }
            return float.IsPositiveInfinity(best) ? p.y : best;
        }

        public static void ApplyBatch()
        {
            int code = 0;
            try
            {
                var prefab = EnsureAssets();
                var all = new List<string>();
                foreach (var path in InteractableVisualValidator.BuildScenePaths())
                {
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    var before = InteractableVisualGuard.AuditScene(scene);
                    foreach (var b in before) Debug.Log("[CheckpointMonolith] ANTES " + b);
                    var fixedHere = PlaceMissingInScene(scene, prefab);
                    if (fixedHere.Count > 0)
                    {
                        EditorSceneManager.MarkSceneDirty(scene);
                        EditorSceneManager.SaveScene(scene);
                        all.AddRange(fixedHere);
                    }
                }
                Debug.Log($"[CheckpointMonolith] corrigidos: {all.Count} → {string.Join(", ", all)}");
                var p = InteractableVisualValidator.ValidateAll();
                foreach (var l in p) Debug.LogError("[CheckpointMonolith] DEPOIS " + l);
                Debug.Log($"[CheckpointMonolith] validação final: {(p.Count == 0 ? "OK" : p.Count + " problema(s)")}");
                code = p.Count == 0 ? 0 : 2;
            }
            catch (Exception e) { Debug.LogError("[CheckpointMonolith] FALHA: " + e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        /// <summary>Só audita (antes de mexer): lista tudo que está sem visual em todas as cenas do build.</summary>
        public static void AuditOnlyBatch() => InteractableVisualValidator.RunBatch();
    }
}
