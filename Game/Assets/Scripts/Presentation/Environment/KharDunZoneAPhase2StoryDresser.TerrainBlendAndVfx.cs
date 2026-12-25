using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Transição suave em degradê das 5 novas texturas de solo da Zona A (sem cortes retos)
    /// + aplicação dos 6 flipbooks VFX 4×4 (fumaça, brasas, faíscas elétricas, poeira do deserto, cristais e godray)
    /// + feixes solares volumétricos diagonais, névoa da boca da caverna, braseiros e grading cinematográfico AAA.
    /// </summary>
    public sealed partial class KharDunZoneAPhase2StoryDresser
    {
        private readonly List<Material> _ownedVfxMaterials = new List<Material>();

        private void ApplySmoothTerrainTextureBlend()
        {
            var sandTex = Resources.Load<Texture2D>("Textures/Environment/ZoneA/Terrain/terrain_desert_sand_ripples");
            var gravelTex = Resources.Load<Texture2D>("Textures/Environment/ZoneA/Terrain/terrain_gravel_pebbles");
            var ashTex = Resources.Load<Texture2D>("Textures/Environment/ZoneA/Terrain/terrain_dark_volcanic_ash");
            var rockTex = Resources.Load<Texture2D>("Textures/Environment/ZoneA/Terrain/terrain_cracked_rock_slab");

            if (sandTex == null && gravelTex == null && ashTex == null && rockTex == null)
                return;

            var dryEarthMat = Resources.Load<Material>("Materials/KharDun/ZoneA/Mat_ZoneA_DryEarth");
            ApplyTerrainTexturesToMaterial(dryEarthMat, sandTex, gravelTex, ashTex, rockTex);

            var renderers = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                var shared = r.sharedMaterial;
                if (shared == null) continue;
                if (shared.name.IndexOf("ZoneA_DryEarth", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (shared.shader != null && shared.shader.name.IndexOf("KharDunDryEarth", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    ApplyTerrainTexturesToMaterial(shared, sandTex, gravelTex, ashTex, rockTex);
                }
            }
        }

        private static void ApplyTerrainTexturesToMaterial(
            Material mat,
            Texture2D sandTex,
            Texture2D gravelTex,
            Texture2D ashTex,
            Texture2D rockTex)
        {
            if (mat == null) return;
            // O novo solo esculpido (RealisticSoil) já usa as 8 texturas PBR 2K via _Control0/_Control1.
            if (mat.shader != null && mat.shader.name.IndexOf("RealisticSoil", StringComparison.OrdinalIgnoreCase) >= 0) return;
            // AAA Fase 1: o material com faixas de bioma (UV1) já recebe a arte do Flow no passe de editor
            // (versões tileáveis + normais em Assets/Art/KharDun/Flow2D); não sobrescreve os slots em runtime.
            if (mat.HasProperty("_BandEnable") && mat.GetFloat("_BandEnable") > 0.5f) return;
            if (sandTex != null && mat.HasProperty("_SoilMap")) mat.SetTexture("_SoilMap", sandTex);
            if (sandTex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", sandTex);
            if (gravelTex != null && mat.HasProperty("_GrassMap")) mat.SetTexture("_GrassMap", gravelTex);
            if (ashTex != null && mat.HasProperty("_AshMap")) mat.SetTexture("_AshMap", ashTex);
            if (rockTex != null && mat.HasProperty("_RockMap")) mat.SetTexture("_RockMap", rockTex);
            if (mat.HasProperty("_BlendSharp")) mat.SetFloat("_BlendSharp", 1.55f);
            if (mat.HasProperty("_MacroStrength")) mat.SetFloat("_MacroStrength", 0.22f);
        }

        private void InstantiateFlipbookVfx(KharDunCenarioAGridData grid, ZoneAPhase2LayoutPlan plan)
        {
            if (plan == null) return;

            Vector2 ship = plan.ShipXZ;
            Vector2 hearth = FindSocketXZ(grid, "Socket_Camp_Hearth", plan.CampXZ);
            Vector2 cave = plan.CaveXZ;

            float caveYaw = GetCaveYawDegrees(grid);
            float caveYawRad = caveYaw * Mathf.Deg2Rad;
            Vector2 caveOutward = new Vector2(Mathf.Sin(caveYawRad), Mathf.Cos(caveYawRad));
            Vector2 caveSide = new Vector2(Mathf.Cos(caveYawRad), -Mathf.Sin(caveYawRad));

            // Feixes solares volumétricos diagonais, névoa da boca da caverna, braseiros antigos e partículas douradas (AAA)
            var caveWorld = new Vector3(cave.x, KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, cave.x, cave.y), cave.y);
            var campWorld = new Vector3(hearth.x, KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, hearth.x, hearth.y), hearth.y);
            CavernAtmosphereVfxController.BuildForKharDunZoneACavernMouth(transform, caveWorld, campWorld, caveYaw);
            EnhanceZoneACinematicGrading();

            var vfxShader = Resources.Load<Shader>("Shaders/Environment/PD_ZoneAFlipbookVfx")
                         ?? Shader.Find("PlanetDiscover/Environment/ZoneAFlipbookVfx");
            if (vfxShader == null) return;

            var vfxRoot = new GameObject("ZoneA_AmbientFlipbookVfx");
            vfxRoot.transform.SetParent(transform, false);

            bool lowSpec = PerformanceProfile.IsLowSpec;

            // 1) Nave caída: fumaça escura (sem quadrados pretos!) + faíscas elétricas sutis no casco (sem fogueiras embaixo!)
            SpawnFlipbookEmitter(vfxRoot.transform, vfxShader, "Vfx_ShipDarkSmoke",
                "Textures/Environment/ZoneA/VFX/vfx_flipbook_dark_smoke",
                new Vector3(ship.x, KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, ship.x, ship.y) + 1.8f, ship.y),
                size: 3.2f, lifetime: 3.4f, rate: lowSpec ? 0.7f : 1.1f, speedUp: 1.6f,
                additive: false, tint: new Color(0.42f, 0.40f, 0.44f, 0.58f),
                blackCut: 0.045f, whiteCut: 0.26f, intensity: 0.75f, maxParticles: lowSpec ? 6 : 10);

            SpawnFlipbookEmitter(vfxRoot.transform, vfxShader, "Vfx_ShipElectricSparks",
                "Textures/Environment/ZoneA/VFX/vfx_flipbook_electric_sparks",
                new Vector3(ship.x - 2.6f, KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, ship.x - 2.6f, ship.y + 1.8f) + 1.3f, ship.y + 1.8f),
                size: 1.8f, lifetime: 1.1f, rate: lowSpec ? 0.5f : 0.85f, speedUp: 0.35f,
                additive: true, tint: new Color(0.68f, 0.92f, 1.0f, 0.86f),
                blackCut: 0.04f, whiteCut: 0.22f, intensity: 1.15f, maxParticles: lowSpec ? 5 : 8);

            // 2) Acampamento: brilho sutil dos cristais
            SpawnFlipbookEmitter(vfxRoot.transform, vfxShader, "Vfx_CampCrystalSparkles",
                "Textures/Environment/ZoneA/VFX/vfx_flipbook_crystal_sparkles",
                new Vector3(hearth.x, KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, hearth.x, hearth.y) + 1.0f, hearth.y),
                size: 1.8f, lifetime: 2.2f, rate: lowSpec ? 0.6f : 1.0f, speedUp: 0.7f,
                additive: true, tint: new Color(0.50f, 0.95f, 1.0f, 0.85f),
                blackCut: 0.04f, whiteCut: 0.24f, intensity: 1.15f, maxParticles: lowSpec ? 5 : 8);

            // 3) Trilha do deserto: poeira seca soprada pelo vento (recortada suavemente sem borda)
            Vector2 midTrail = new Vector2(KharDunCenarioAGridData.GridToWorldX(37f), KharDunCenarioAGridData.GridToWorldZ(21f));
            SpawnFlipbookEmitter(vfxRoot.transform, vfxShader, "Vfx_DesertDustWind",
                "Textures/Environment/ZoneA/VFX/vfx_flipbook_desert_dust",
                new Vector3(midTrail.x, KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, midTrail.x, midTrail.y) + 0.7f, midTrail.y),
                size: 3.1f, lifetime: 2.6f, rate: lowSpec ? 0.45f : 0.75f, speedUp: 0.30f,
                additive: false, tint: new Color(0.90f, 0.80f, 0.66f, 0.38f),
                blackCut: 0.05f, whiteCut: 0.30f, intensity: 0.95f, maxParticles: lowSpec ? 5 : 8);

            // 4) Entrada da Caverna: brilho simétrico sobre os dois santuários de cristal (eixo 225°)
            Vector2 cryL = cave + caveOutward * 6.4f - caveSide * 7.0f;
            Vector2 cryR = cave + caveOutward * 6.4f + caveSide * 7.0f;
            SpawnFlipbookEmitter(vfxRoot.transform, vfxShader, "Vfx_CaveEntranceCrystals_L",
                "Textures/Environment/ZoneA/VFX/vfx_flipbook_crystal_sparkles",
                new Vector3(cryL.x, KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, cryL.x, cryL.y) + 1.45f, cryL.y),
                size: 2.0f, lifetime: 2.4f, rate: lowSpec ? 0.5f : 0.9f, speedUp: 0.75f,
                additive: true, tint: new Color(0.45f, 0.92f, 1.0f, 0.85f),
                blackCut: 0.04f, whiteCut: 0.24f, intensity: 1.15f, maxParticles: lowSpec ? 5 : 8);
            SpawnFlipbookEmitter(vfxRoot.transform, vfxShader, "Vfx_CaveEntranceCrystals_R",
                "Textures/Environment/ZoneA/VFX/vfx_flipbook_crystal_sparkles",
                new Vector3(cryR.x, KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, cryR.x, cryR.y) + 1.45f, cryR.y),
                size: 2.0f, lifetime: 2.4f, rate: lowSpec ? 0.5f : 0.9f, speedUp: 0.75f,
                additive: true, tint: new Color(0.45f, 0.92f, 1.0f, 0.85f),
                blackCut: 0.04f, whiteCut: 0.24f, intensity: 1.15f, maxParticles: lowSpec ? 5 : 8);
        }

        private static void EnhanceZoneACinematicGrading()
        {
            var zoneAtmo = FindFirstObjectByType<KharDunZoneAtmosphere>();
            if (zoneAtmo == null || zoneAtmo.Keys == null || zoneAtmo.Keys.Length == 0) return;
            for (int i = 0; i < zoneAtmo.Keys.Length; i++)
            {
                var k = zoneAtmo.Keys[i];
                k.Contrast = Mathf.Max(k.Contrast, 6f);
                k.Saturation = Mathf.Max(k.Saturation, 5f);
                if (!k.GradeEnabled)
                {
                    k.GradeEnabled = true;
                    k.SplitShadows = new Color(0.32f, 0.34f, 0.48f, 1f);
                    k.SplitHighlights = new Color(0.98f, 0.86f, 0.66f, 1f);
                    k.SplitBalance = 6f;
                    k.Lift = KharDunAtmosphereKey.NeutralLgg(-0.02f);
                    k.Gamma = KharDunAtmosphereKey.NeutralLgg(0.01f);
                    k.Gain = KharDunAtmosphereKey.NeutralLgg(0.03f);
                }
                zoneAtmo.Keys[i] = k;
            }
            zoneAtmo.SnapToFocus();
        }

        private void SpawnFlipbookEmitter(
            Transform parent,
            Shader vfxShader,
            string name,
            string textureResPath,
            Vector3 worldPos,
            float size,
            float lifetime,
            float rate,
            float speedUp,
            bool additive,
            Color tint,
            float blackCut,
            float whiteCut,
            float intensity,
            int maxParticles)
        {
            var tex = Resources.Load<Texture2D>(textureResPath);
            if (tex == null) return;

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = lifetime;
            main.startSpeed = speedUp;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.82f, size * 1.12f);
            main.startColor = Color.white;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.Automatic;

            var emission = ps.emission;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.2f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.16f),
                    new GradientAlphaKey(0.85f, 0.68f),
                    new GradientAlphaKey(0f, 1f)
                });
            colOverLife.color = grad;

            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.mode = ParticleSystemAnimationMode.Grid;
            tsa.numTilesX = 4;
            tsa.numTilesY = 4;
            tsa.animation = ParticleSystemAnimationType.WholeSheet;
            tsa.cycleCount = 1;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                var mat = new Material(vfxShader) { name = $"Mat_{name}" };
                mat.SetTexture("_BaseMap", tex);
                mat.SetColor("_BaseColor", tint);
                mat.SetVector("_GridSize", new Vector4(4f, 4f, 0f, 0f));
                mat.SetFloat("_BlackCut", blackCut);
                mat.SetFloat("_WhiteCut", whiteCut);
                mat.SetFloat("_EdgeFade", 0.10f);
                mat.SetFloat("_Intensity", intensity);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                mat.renderQueue = additive ? 3010 : 3000;
                _ownedVfxMaterials.Add(mat);

                renderer.sharedMaterial = mat;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderer.maxParticleSize = 0.45f;
            }

            ps.Play();
        }
    }
}
