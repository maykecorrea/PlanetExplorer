using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// AMBIENTE DA FASE 1 (Khar-Dûn, Cenários A/B/C) — passe de ambiente aplicado por cima das cenas montadas
    /// pelo <see cref="KharDunFullSceneDresser"/>. Caminho do jogador:
    ///   A: 1) deserto (nave caída, sol forte) -> 2) meio areia/meio pedra -> 3) só rocha -> 4) entrada da caverna
    ///   B/C: 5) caverna (Khar-Dûn).
    /// O que faz (idempotente: pode rodar de novo na mesma cena):
    /// - Chão: material com mistura de bioma por vértice (areia/rocha/caverna, height blend, sem corte reto).
    /// - Luz: 1 sol direcional quente com sombra (A) ou luz fria fraca (B/C), ambiente Trilight e neblina por zona
    ///   (<see cref="KharDunZoneAtmosphere"/>), luzes pontuais com teto de intensidade/alcance + flicker/pulso
    ///   e orçamento (<see cref="KharDunEnvLight"/>). Cristais com emissão de verdade + glow falso (billboard aditivo).
    /// - Bordas: chão contínuo fora do grid (cratera que sobe), anéis de paredões/penhascos acima da câmera (A)
    ///   ou paredes retas + teto escuro (B/C), com <see cref="KharDunEdgeOccluderFader"/> para não tampar o herói.
    /// - Fogueira real no acampamento (A) e braseiro na Cidade do Koor (C) com flicker (ver <see cref="UseRealFireInCamps"/>).
    /// Texturas: só as que já existem no projeto + 1 textura procedural de glow gerada aqui. Nada de geração por IA.
    /// </summary>
    public static partial class KharDunPhase1EnvironmentPass
    {
        public enum Cenario { A, B, C }

        /// <summary>
        /// O doc antigo de Khar-Dûn dizia "sem fogo". O pedido novo do Mayke (via 3d Specialist) fala em fogueiras com flicker.
        /// true = fogo de verdade no acampamento (A) e braseiro na Cidade do Koor (C). false = mantém a fogueira de cristais.
        /// </summary>
        public static bool UseRealFireInCamps = true;

        public const string EnvRootName = "07_Env_Fase1_Ambiente";
        public const string MatDir = "Assets/Resources/Materials/KharDun/EnvFase1";
        public const string MeshDir = "Assets/Resources/Meshes/KharDun";
        public const string TexDir = "Assets/Resources/Textures/KharDun/EnvFase1";
        public const string GroundShaderPath = "Assets/Resources/Shaders/Environment/PD_KharDunGroundBiomeBlend.shader";
        public const string GroundShaderName = "PlanetDiscover/KharDun/GroundBiomeBlend";
        public const string CaptureDirEnvVar = "PD_ENV_CAPTURE_DIR";

        private const string TexSand = "Assets/Resources/Textures/PBR/ground_sand.jpg";
        private const string TexSandN = "Assets/Resources/Textures/PBR/ground_sand_normal.png";
        private const string TexSlate = "Assets/Resources/Textures/PBR/mat_slate_armor.jpg";
        private const string TexSlateN = "Assets/Resources/Textures/PBR/mat_slate_armor_normal.png";
        private const string TexBasalt = "Assets/Resources/Textures/PBR/ground_rock.jpg";
        private const string TexBasaltN = "Assets/Resources/Textures/PBR/ground_rock_normal.png";
        private const string TexSoil = "Assets/Resources/Textures/PBR/ground_soil.jpg";
        private const string TexSoilN = "Assets/Resources/Textures/PBR/ground_soil_normal.png";
        public const string CaveWallShaderPath = "Assets/Resources/Shaders/Environment/PD_KharDunCaveWallRim.shader";
        /// <summary>Layer das colisões das bordas (só para o raio câmera->herói do fader). "Ignore Raycast" fica fora
        /// do Physics.DefaultRaycastLayers, então clique/chão/combate não acertam essas colisões.</summary>
        public const int EdgeOccluderLayer = 2;
        private const string TexTerracotta = "Assets/Resources/Textures/PBR/ground_terracotta.jpg";
        private const string TexTerracottaN = "Assets/Resources/Textures/PBR/ground_terracotta_normal.png";

        private static readonly StaticEditorFlags EnvStaticFlags =
            StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.BatchingStatic;

        // =====================================================================================
        // MENUS E ENTRADAS DE BATCHMODE
        // =====================================================================================
        [MenuItem("Planet Discover/Khar-Dûn/Ambiente Fase 1/Aplicar nas cenas A, B e C")]
        public static void ApplyAllMenu() => RunAll(captureBefore: false, captureAfter: false);

        [MenuItem("Planet Discover/Khar-Dûn/Ambiente Fase 1/Capturas ANTES + Aplicar + Capturas DEPOIS")]
        public static void CaptureBeforeApplyAfterMenu() => RunAll(captureBefore: true, captureAfter: true);

        [MenuItem("Planet Discover/Khar-Dûn/Ambiente Fase 1/Só capturar zonas (estado atual)")]
        public static void CaptureOnlyMenu() => RunCaptureOnly("atual");

        /// <summary>Batch: aplica o ambiente nas 3 cenas salvas e salva. Sai com 0 (ok) ou 1 (erro).</summary>
        public static void ApplyAllBatch() => ExitBatch(RunAll(captureBefore: false, captureAfter: false));

        /// <summary>Batch: para cada cena A/B/C captura as zonas (antes), aplica, salva e captura de novo (depois).</summary>
        public static void CaptureBeforeApplyAfterBatch() => ExitBatch(RunAll(captureBefore: true, captureAfter: true));

        /// <summary>Batch: só captura as zonas do estado atual das cenas (pasta "atual").</summary>
        public static void CaptureOnlyBatch() => ExitBatch(RunCaptureOnly("atual"));

        private static void ExitBatch(bool ok)
        {
            if (Application.isBatchMode)
                EditorApplication.Exit(ok ? 0 : 1);
        }

        public static string CaptureRoot
        {
            get
            {
                string env = Environment.GetEnvironmentVariable(CaptureDirEnvVar);
                if (!string.IsNullOrWhiteSpace(env)) return env.Trim();
                return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Captures_EnvFase1"));
            }
        }

        private static string ScenePathOf(Cenario c)
        {
            switch (c)
            {
                case Cenario.A: return KharDunCenarioABuilder.ScenePath;
                case Cenario.B: return KharDunCenarioBBuilder.ScenePath;
                default: return KharDunCenarioCBuilder.ScenePath;
            }
        }

        private static bool RunAll(bool captureBefore, bool captureAfter)
        {
            bool ok = true;
            foreach (Cenario c in new[] { Cenario.A, Cenario.B, Cenario.C })
            {
                try
                {
                    var scene = EditorSceneManager.OpenScene(ScenePathOf(c), OpenSceneMode.Single);
                    var ctx = SceneCtx.Create(c);
                    if (captureBefore) CaptureZones(ctx, "antes");
                    ApplyToOpenScene(c);
                    EditorSceneManager.SaveScene(scene, ScenePathOf(c));
                    AssetDatabase.SaveAssets();
                    if (captureAfter) CaptureZones(ctx, "depois");
                    Debug.Log($"[EnvFase1] Cenário {c}: ambiente aplicado e salvo em {ScenePathOf(c)}.");
                }
                catch (Exception e)
                {
                    ok = false;
                    Debug.LogError($"[EnvFase1] Falha no Cenário {c}: {e}");
                }
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[EnvFase1] Fim. Capturas em: {CaptureRoot}");
            return ok;
        }

        private static bool RunCaptureOnly(string phase)
        {
            bool ok = true;
            foreach (Cenario c in new[] { Cenario.A, Cenario.B, Cenario.C })
            {
                try
                {
                    EditorSceneManager.OpenScene(ScenePathOf(c), OpenSceneMode.Single);
                    CaptureZones(SceneCtx.Create(c), phase);
                }
                catch (Exception e)
                {
                    ok = false;
                    Debug.LogError($"[EnvFase1] Falha capturando Cenário {c}: {e}");
                }
            }
            Debug.Log($"[EnvFase1] Capturas em: {CaptureRoot}/{phase}");
            return ok;
        }

        // =====================================================================================
        // PASSE PRINCIPAL (cena já aberta; chamado também pelo KharDunFullSceneDresser antes de salvar)
        // =====================================================================================
        public static void ApplyToOpenScene(Cenario c)
        {
            // Zona A v2 (29/11): o deserto da nave usa o passe de cinza vulcânica (o visual de areia laranja/blocos saiu).
            if (c == Cenario.A)
            {
                ApplyZoneAAshDesert(); // já chama o ApplyLightSources no fim
                return;
            }
            EnsureFolder(MatDir);
            EnsureFolder(TexDir);
            EnsureFolder(MeshDir);

            var ctx = SceneCtx.Create(c);

            var old = GameObject.Find(EnvRootName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            var root = new GameObject(EnvRootName);

            Light sun = RebalanceLights(ctx);
            ApplyGroundBlend(ctx);
            BuildOuterGround(ctx, root.transform);

            var edgeRenderers = new List<Renderer>(256);
            BuildEdges(ctx, root.transform, edgeRenderers);
            if (ctx.IsCave) BuildCaveCeiling(ctx, root.transform);
            var fader = root.AddComponent<KharDunEdgeOccluderFader>();
            fader.EdgeRenderers = edgeRenderers.ToArray();

            var fx = new FxMaterials();
            ApplyCrystalGlow(ctx, root.transform, fx);
            BuildFires(ctx, root.transform, fx);
            BuildMagmaBounce(ctx, root.transform, fx);

            var atmo = root.AddComponent<KharDunZoneAtmosphere>();
            atmo.Sun = sun;
            atmo.AxisDirection = Vector3.right;
            atmo.Keys = ctx.AtmosphereKeys();
            atmo.ApplyAt(ctx.DefaultFocus); // grava sol/ambiente/neblina da zona inicial na cena salva
            ApplyLightSources(c); // passe AAA de fogo/cristal/luz poluída (29/11)

            var activeScene = EditorSceneManager.GetActiveScene();
            if (activeScene.IsValid()) EditorSceneManager.MarkSceneDirty(activeScene);
            Debug.Log($"[EnvFase1] Cenário {c}: {edgeRenderers.Count} renderers de borda, sol = {(sun != null ? sun.name : "nenhum")}.");
            TryApplyLightingAAA(c); // lanternas de mina, lava do boss, Bloom/ACES por zona (não refaz fogo/cristal)
        }

        private static float Smooth01(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        private static bool IsUnder(Transform t, string rootName)
        {
            while (t != null)
            {
                if (t.name == rootName) return true;
                t = t.parent;
            }
            return false;
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath).Replace('\\', '/');
            string leaf = Path.GetFileName(assetPath);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
