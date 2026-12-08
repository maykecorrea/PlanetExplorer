using System;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Transição suave em degradê das 5 novas texturas de solo da Zona A (sem cortes retos)
    /// + aplicação dos 6 flipbooks VFX 4×4 (fumaça, brasas, faíscas elétricas, poeira do deserto, cristais e godray).
    /// </summary>
    public sealed partial class KharDunZoneAPhase2StoryDresser
    {
        private void ApplySmoothTerrainTextureBlend()
        {
            var sandTex = Resources.Load<Texture2D>("Textures/Environment/ZoneA/Terrain/terrain_desert_sand_ripples");
            var gravelTex = Resources.Load<Texture2D>("Textures/Environment/ZoneA/Terrain/terrain_gravel_pebbles");
            var ashTex = Resources.Load<Texture2D>("Textures/Environment/ZoneA/Terrain/terrain_dark_volcanic_ash");
            var rockTex = Resources.Load<Texture2D>("Textures/Environment/ZoneA/Terrain/terrain_cracked_rock_slab");

            if (sandTex == null && gravelTex == null && ashTex == null && rockTex == null)
                return;

            // Atualiza o material do terreno da Zona A (Mat_ZoneA_DryEarth) para usar as texturas do Flow
            // com degradê suave (_BlendSharp amortecido para nunca gerar linha reta entre materiais).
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
            // AAA Fase 1: o material com faixas de bioma (UV1) já recebe a arte do Flow no passe de editor
            // (versões tileáveis + normais em Assets/Art/KharDun/Flow2D); não sobrescreve os slots em runtime.
            if (mat.HasProperty("_BandEnable") && mat.GetFloat("_BandEnable") > 0.5f) return;
            if (sandTex != null && mat.HasProperty("_SoilMap")) mat.SetTexture("_SoilMap", sandTex);
            if (sandTex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", sandTex);
            if (gravelTex != null && mat.HasProperty("_GrassMap")) mat.SetTexture("_GrassMap", gravelTex);
            if (ashTex != null && mat.HasProperty("_AshMap")) mat.SetTexture("_AshMap", ashTex);
            if (rockTex != null && mat.HasProperty("_RockMap")) mat.SetTexture("_RockMap", rockTex);
            // Degradê suave e harmônico (sem corte reto entre areia, cascalho, cinza e rocha)
            if (mat.HasProperty("_BlendSharp")) mat.SetFloat("_BlendSharp", 1.55f);
            if (mat.HasProperty("_MacroStrength")) mat.SetFloat("_MacroStrength", 0.22f);
        }

        private void InstantiateFlipbookVfx(KharDunCenarioAGridData grid, ZoneAPhase2LayoutPlan plan)
        {
            if (plan == null) return;

            var vfxRoot = new GameObject("ZoneA_AmbientFlipbookVfx");
            vfxRoot.transform.SetParent(transform, false);

            var hf = new KharDunZoneAHeightField(grid);
            Vector2 ship = plan.ShipXZ;
            Vector2 hearth = FindSocketXZ(grid, "Socket_Camp_Hearth", plan.CampXZ);
            Vector2 cave = plan.CaveXZ;

            // 1) Nave caída: fumaça escura + brasas + faíscas elétricas
            SpawnFlipbookEmitter(vfxRoot.transform, "Vfx_ShipDarkSmoke",
                "Textures/Environment/ZoneA/VFX/vfx_flipbook_dark_smoke",
                new Vector3(ship.x, hf.HeightAt(ship.x, ship.y) + 1.4f, ship.y),
                size: 5.2f, lifetime: 3.8f, rate: 1.6f, speedUp: 2.2f, additive: false, tint: new Color(0.85f, 0.85f, 0.88f, 0.72f));

            SpawnFlipbookEmitter(vfxRoot.transform, "Vfx_ShipFireEmbers",
                "Textures/Environment/ZoneA/VFX/vfx_flipbook_fire_embers",
                new Vector3(ship.x + 2.2f, hf.HeightAt(ship.x + 2.2f, ship.y - 1.5f) + 0.9f, ship.y - 1.5f),
                size: 2.8f, lifetime: 1.8f, rate: 2.4f, speedUp: 1.8f, additive: true, tint: new Color(1.0f, 0.82f, 0.55f, 0.95f));

            SpawnFlipbookEmitter(vfxRoot.transform, "Vfx_ShipElectricSparks",
                "Textures/Environment/ZoneA/VFX/vfx_flipbook_electric_sparks",
                new Vector3(ship.x - 2.6f, hf.HeightAt(ship.x - 2.6f, ship.y + 1.8f) + 1.3f, ship.y + 1.8f),
                size: 2.4f, lifetime: 1.1f, rate: 1.4f, speedUp: 0.4f, additive: true, tint: new Color(0.75f, 0.95f, 1.0f, 0.95f));

            // 2) Acampamento: brilho sutil dos cristais
            SpawnFlipbookEmitter(vfxRoot.transform, "Vfx_CampCrystalSparkles",
                "Textures/Environment/ZoneA/VFX/vfx_flipbook_crystal_sparkles",
                new Vector3(hearth.x, hf.HeightAt(hearth.x, hearth.y) + 1.0f, hearth.y),
                size: 2.2f, lifetime: 2.4f, rate: 1.5f, speedUp: 0.8f, additive: true, tint: new Color(0.55f, 0.96f, 1.0f, 0.88f));

            // 3) Trilha do deserto: poeira seca soprada pelo vento
            Vector2 midTrail = new Vector2(KharDunCenarioAGridData.GridToWorldX(37f), KharDunCenarioAGridData.GridToWorldZ(21f));
            SpawnFlipbookEmitter(vfxRoot.transform, "Vfx_DesertDustWind",
                "Textures/Environment/ZoneA/VFX/vfx_flipbook_desert_dust",
                new Vector3(midTrail.x, hf.HeightAt(midTrail.x, midTrail.y) + 0.8f, midTrail.y),
                size: 4.5f, lifetime: 2.8f, rate: 1.2f, speedUp: 0.35f, additive: false, tint: new Color(0.92f, 0.84f, 0.72f, 0.48f));

            // 4) Entrada da Caverna: feixe godray + partículas de cristal
            SpawnFlipbookEmitter(vfxRoot.transform, "Vfx_CaveEntranceGodray",
                "Textures/Environment/ZoneA/VFX/vfx_flipbook_godray_beam",
                new Vector3(cave.x - 4.5f, hf.HeightAt(cave.x - 4.5f, cave.y) + 4.2f, cave.y),
                size: 7.5f, lifetime: 3.6f, rate: 0.65f, speedUp: 0.05f, additive: true, tint: new Color(1.0f, 0.90f, 0.68f, 0.55f));

            SpawnFlipbookEmitter(vfxRoot.transform, "Vfx_CaveEntranceCrystals",
                "Textures/Environment/ZoneA/VFX/vfx_flipbook_crystal_sparkles",
                new Vector3(cave.x - 4.8f, hf.HeightAt(cave.x - 4.8f, cave.y + 4.0f) + 1.6f, cave.y + 4.0f),
                size: 2.6f, lifetime: 2.6f, rate: 1.6f, speedUp: 0.9f, additive: true, tint: new Color(0.45f, 0.92f, 1.0f, 0.90f));
        }

        private static void SpawnFlipbookEmitter(
            Transform parent,
            string name,
            string textureResPath,
            Vector3 worldPos,
            float size,
            float lifetime,
            float rate,
            float speedUp,
            bool additive,
            Color tint)
        {
            var tex = Resources.Load<Texture2D>(textureResPath);
            if (tex == null) return;

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = lifetime;
            main.startSpeed = speedUp;
            main.startSize = size;
            main.startColor = tint;
            main.maxParticles = 24;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.4f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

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
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                          ?? Shader.Find("Particles/Standard Unlit")
                          ?? Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    var mat = new Material(shader) { name = $"Mat_{name}" };
                    mat.SetTexture("_BaseMap", tex);
                    mat.SetTexture("_MainTex", tex);
                    mat.SetColor("_BaseColor", tint);
                    if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                    if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
                    if (additive)
                    {
                        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                    }
                    else
                    {
                        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    }
                    mat.SetInt("_ZWrite", 0);
                    mat.renderQueue = 3000;
                    renderer.sharedMaterial = mat;
                }
            }
        }
    }
}
