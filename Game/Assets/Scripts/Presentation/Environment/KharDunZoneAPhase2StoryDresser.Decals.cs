using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Item 7 (Fase 2) — Decals URP (`DecalProjector`) da Fenda dos Destroços (Cenário A):
    /// - Sulco de impacto e queimado da nave (`decal_impact_crater_groove`, `decal_scorch_burn`)
    /// - Rastro de arrasto da nave até o acampamento (`decal_drag_trail`)
    /// - Pegadas saindo do acampamento pela trilha (`decal_footprint_trail`)
    /// - Manchas de óleo na nave e destroços mecânicos (`decal_oil_stain`)
    /// - Rachaduras no solo vulcânico (`decal_ground_crack`).
    /// </summary>
    public sealed partial class KharDunZoneAPhase2StoryDresser
    {
        private readonly Dictionary<ZoneADecalKind, Material> _decalMaterials = new Dictionary<ZoneADecalKind, Material>();

        private static void PlanAllDecals(KharDunCenarioAGridData grid, KharDunZoneAHeightField hf, ZoneAPhase2LayoutPlan plan)
        {
            Vector2 ship = plan.ShipXZ;
            Vector2 spawn = FindSocketXZ(grid, "Socket_PlayerSpawn", ship + new Vector2(14f, -14f));
            Vector2 shelter = FindSocketXZ(grid, "Socket_Camp_Shelter", new Vector2(14.4f, 56f));
            Vector2 hearth = FindSocketXZ(grid, "Socket_Camp_Hearth", new Vector2(24f, 50f));
            Vector2 supplies = FindSocketXZ(grid, "Socket_Camp_Supplies", new Vector2(30.4f, 40f));
            Vector2 cave = plan.CaveXZ;

            // 1) Sulco de impacto + queimado da nave (alinhado ao vetor de queda 118°)
            Vector2 crashDir = new Vector2(Mathf.Sin(118f * Mathf.Deg2Rad), Mathf.Cos(118f * Mathf.Deg2Rad)).normalized;
            for (int i = 0; i < 3; i++)
            {
                Vector2 p = ship - crashDir * (i * 6.5f - 2.0f);
                float y = hf.HeightAt(p.x, p.y);
                plan.Decals.Add(new ZoneADecalSpec(
                    ZoneADecalKind.ImpactCraterGroove,
                    new Vector3(p.x, y + 0.15f, p.y),
                    118f,
                    new Vector3(9.5f - i * 1.1f, 12.5f, 3.2f),
                    0.92f - i * 0.08f));
            }

            // Queimado concentrado sob a fuselagem e motores da nave
            plan.Decals.Add(new ZoneADecalSpec(
                ZoneADecalKind.ScorchBurn,
                new Vector3(ship.x, hf.HeightAt(ship.x, ship.y) + 0.18f, ship.y),
                118f,
                new Vector3(13.5f, 15.0f, 3.5f),
                0.88f));
            Vector2 burnTail = ship - crashDir * 7.5f;
            plan.Decals.Add(new ZoneADecalSpec(
                ZoneADecalKind.ScorchBurn,
                new Vector3(burnTail.x, hf.HeightAt(burnTail.x, burnTail.y) + 0.16f, burnTail.y),
                124f,
                new Vector3(8.5f, 10.5f, 3.0f),
                0.76f));

            // 2) Rastro de arrasto contínuo da nave caída até o acampamento (abrigo e suprimentos)
            AddLinearDecalChain(hf, plan, ship, shelter, ZoneADecalKind.DragTrail, 5, 3.4f, 5.2f, 0.80f);
            AddLinearDecalChain(hf, plan, spawn, supplies, ZoneADecalKind.DragTrail, 4, 3.0f, 4.8f, 0.72f);

            // 3) Pegadas saindo do acampamento rumo à bifurcação e ao caminho central
            Vector2 bif = new Vector2(KharDunCenarioAGridData.GridToWorldX(14f), KharDunCenarioAGridData.GridToWorldZ(21f));
            Vector2 mid1 = new Vector2(KharDunCenarioAGridData.GridToWorldX(28f), KharDunCenarioAGridData.GridToWorldZ(21f));
            Vector2 mid2 = new Vector2(KharDunCenarioAGridData.GridToWorldX(46f), KharDunCenarioAGridData.GridToWorldZ(21f));
            Vector2 eastJunc = new Vector2(KharDunCenarioAGridData.GridToWorldX(60f), KharDunCenarioAGridData.GridToWorldZ(19f));

            AddLinearDecalChain(hf, plan, hearth, bif, ZoneADecalKind.FootprintTrail, 5, 2.2f, 4.2f, 0.72f);
            AddLinearDecalChain(hf, plan, bif, mid1, ZoneADecalKind.FootprintTrail, 5, 2.2f, 4.4f, 0.66f);
            AddLinearDecalChain(hf, plan, mid1, mid2, ZoneADecalKind.FootprintTrail, 6, 2.2f, 4.4f, 0.62f);
            AddLinearDecalChain(hf, plan, eastJunc, cave, ZoneADecalKind.FootprintTrail, 5, 2.3f, 4.2f, 0.68f);

            // 4) Manchas de óleo junto à nave e destroços mecânicos (Wreckage 01..08)
            var rng = new System.Random(Seed + 71);
            plan.Decals.Add(new ZoneADecalSpec(
                ZoneADecalKind.OilStain,
                new Vector3(ship.x + 3.8f, hf.HeightAt(ship.x + 3.8f, ship.y - 2.6f) + 0.14f, ship.y - 2.6f),
                32f,
                new Vector3(5.2f, 4.4f, 2.6f),
                0.86f));

            foreach (var s in grid.Sockets)
            {
                if (s.Category != KharDunSocketCategory.Wreckage) continue;
                float wx = KharDunCenarioAGridData.GridToWorldX(s.GridX);
                float wz = KharDunCenarioAGridData.GridToWorldZ(s.GridY);
                float ox = ((float)rng.NextDouble() - 0.5f) * 2.2f;
                float oz = ((float)rng.NextDouble() - 0.5f) * 2.2f;
                float sz = 2.8f + (float)rng.NextDouble() * 2.2f;
                plan.Decals.Add(new ZoneADecalSpec(
                    ZoneADecalKind.OilStain,
                    new Vector3(wx + ox, hf.HeightAt(wx + ox, wz + oz) + 0.12f, wz + oz),
                    (float)(rng.NextDouble() * 360.0),
                    new Vector3(sz, sz * 0.85f, 2.4f),
                    0.78f));
            }

            // 5) Rachaduras vulcânicas ao redor da cratera, ao longo das trilhas e na boca da caverna
            Vector2[] crackAnchors =
            {
                ship + new Vector2(-6.5f, 4.2f),
                ship + new Vector2(7.0f, -5.5f),
                bif + new Vector2(2.0f, 3.5f),
                mid1 + new Vector2(-4.0f, -3.2f),
                mid2 + new Vector2(3.5f, 3.0f),
                eastJunc + new Vector2(-2.5f, -3.5f),
                cave + new Vector2(-7.5f, -2.0f),
                cave + new Vector2(-4.2f, 3.4f),
                new Vector2(KharDunCenarioAGridData.GridToWorldX(26f), KharDunCenarioAGridData.GridToWorldZ(7f)),
                new Vector2(KharDunCenarioAGridData.GridToWorldX(32f), KharDunCenarioAGridData.GridToWorldZ(37f)),
                new Vector2(KharDunCenarioAGridData.GridToWorldX(48f), KharDunCenarioAGridData.GridToWorldZ(36f)),
                new Vector2(KharDunCenarioAGridData.GridToWorldX(45f), KharDunCenarioAGridData.GridToWorldZ(8f))
            };

            for (int i = 0; i < crackAnchors.Length; i++)
            {
                Vector2 c = crackAnchors[i];
                float sz = 4.2f + (float)rng.NextDouble() * 3.8f;
                plan.Decals.Add(new ZoneADecalSpec(
                    ZoneADecalKind.GroundCrack,
                    new Vector3(c.x, hf.HeightAt(c.x, c.y) + 0.14f, c.y),
                    (float)(rng.NextDouble() * 360.0),
                    new Vector3(sz, sz * 1.15f, 2.8f),
                    0.74f));
            }
        }

        private static void AddLinearDecalChain(
            KharDunZoneAHeightField hf,
            ZoneAPhase2LayoutPlan plan,
            Vector2 from,
            Vector2 to,
            ZoneADecalKind kind,
            int segments,
            float width,
            float length,
            float opacity)
        {
            Vector2 delta = to - from;
            if (delta.sqrMagnitude < 1f || segments <= 0) return;
            float yaw = Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg;

            for (int i = 0; i < segments; i++)
            {
                float t = (i + 0.5f) / segments;
                Vector2 p = Vector2.Lerp(from, to, t);
                float y = hf.HeightAt(p.x, p.y);
                plan.Decals.Add(new ZoneADecalSpec(
                    kind,
                    new Vector3(p.x, y + 0.14f, p.y),
                    yaw,
                    new Vector3(width, length, 2.6f),
                    opacity));
            }
        }

        private static Mesh _sharedDecalBoxMesh;

        private static Mesh GetSharedDecalBoxMesh()
        {
            if (_sharedDecalBoxMesh != null) return _sharedDecalBoxMesh;
            var m = new Mesh { name = "PD_ZoneADecalBox" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, -0.5f), new Vector3( 0.5f, -0.5f, -0.5f),
                new Vector3( 0.5f,  0.5f, -0.5f), new Vector3(-0.5f,  0.5f, -0.5f),
                new Vector3(-0.5f, -0.5f,  0.5f), new Vector3( 0.5f, -0.5f,  0.5f),
                new Vector3( 0.5f,  0.5f,  0.5f), new Vector3(-0.5f,  0.5f,  0.5f),
            };
            m.triangles = new[]
            {
                0, 2, 1, 0, 3, 2,
                4, 5, 6, 4, 6, 7,
                0, 1, 5, 0, 5, 4,
                2, 3, 7, 2, 7, 6,
                0, 4, 7, 0, 7, 3,
                1, 2, 6, 1, 6, 5,
            };
            m.RecalculateBounds();
            _sharedDecalBoxMesh = m;
            return m;
        }

        private void InstantiateAllDecals(ZoneAPhase2LayoutPlan plan)
        {
            if (plan == null || plan.Decals.Count == 0) return;

            var root = new GameObject("ZoneA_URP_Decals");
            root.transform.SetParent(transform, false);
            var boxMesh = GetSharedDecalBoxMesh();

            for (int i = 0; i < plan.Decals.Count; i++)
            {
                var spec = plan.Decals[i];
                var mat = GetOrCreateDecalMaterial(spec.Kind, spec.Opacity);
                if (mat == null) continue;

                var go = new GameObject($"Decal_{spec.Kind}_{i:00}");
                go.transform.SetParent(root.transform, false);
                // Caixa projetada pela profundidade em espaço Y local: X = largura, Y = profundidade vertical, Z = comprimento
                go.transform.position = spec.Position;
                go.transform.rotation = Quaternion.Euler(0f, spec.YawDegrees, 0f);
                go.transform.localScale = new Vector3(spec.Size.x, spec.Size.z, spec.Size.y);

                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = boxMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
        }

        private Material GetOrCreateDecalMaterial(ZoneADecalKind kind, float opacity)
        {
            if (_decalMaterials.TryGetValue(kind, out var existing) && existing != null)
                return existing;

            string texPath;
            Color tint;
            float alphaMode;
            float threshold;
            float edgeSoftness;

            switch (kind)
            {
                case ZoneADecalKind.ImpactCraterGroove:
                    texPath = "Textures/Environment/ZoneA/Decals/decal_impact_crater_groove";
                    tint = new Color(0.82f, 0.76f, 0.72f, 1f);
                    alphaMode = 0f;
                    threshold = 0.2f;
                    edgeSoftness = 0.30f;
                    break;
                case ZoneADecalKind.ScorchBurn:
                    texPath = "Textures/Environment/ZoneA/Decals/decal_scorch_burn";
                    tint = new Color(0.75f, 0.70f, 0.68f, 1f);
                    alphaMode = 1f;
                    threshold = 0.16f;
                    edgeSoftness = 0.34f;
                    break;
                case ZoneADecalKind.DragTrail:
                    texPath = "Textures/Environment/ZoneA/Decals/decal_drag_trail";
                    tint = new Color(0.88f, 0.82f, 0.74f, 1f);
                    alphaMode = 0f;
                    threshold = 0.22f;
                    edgeSoftness = 0.32f;
                    break;
                case ZoneADecalKind.FootprintTrail:
                    texPath = "Textures/Environment/ZoneA/Decals/decal_footprint_trail";
                    tint = new Color(0.84f, 0.78f, 0.70f, 1f);
                    alphaMode = 1f;
                    threshold = 0.20f;
                    edgeSoftness = 0.30f;
                    break;
                case ZoneADecalKind.OilStain:
                    texPath = "Textures/Environment/ZoneA/Decals/decal_oil_stain";
                    tint = new Color(0.32f, 0.36f, 0.42f, 1f);
                    alphaMode = 2f;
                    threshold = 0.12f;
                    edgeSoftness = 0.32f;
                    break;
                default: // GroundCrack
                    texPath = "Textures/Environment/ZoneA/Decals/decal_ground_crack";
                    tint = new Color(0.68f, 0.64f, 0.62f, 1f);
                    alphaMode = 1f;
                    threshold = 0.22f;
                    edgeSoftness = 0.28f;
                    break;
            }

            var shader = Resources.Load<Shader>("Shaders/Environment/PD_ZoneADecal")
                      ?? Shader.Find("PlanetDiscover/Environment/ZoneADecal");
            if (shader == null || !shader.isSupported) return null;

            var mat = new Material(shader) { name = $"Mat_ZoneA_Decal_{kind}", enableInstancing = true };
            var tex = Resources.Load<Texture2D>(texPath);
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("Base_Map")) mat.SetTexture("Base_Map", tex);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Opacity")) mat.SetFloat("_Opacity", opacity);
            if (mat.HasProperty("_EdgeSoftness")) mat.SetFloat("_EdgeSoftness", edgeSoftness);
            if (mat.HasProperty("_AlphaMode")) mat.SetFloat("_AlphaMode", alphaMode);
            if (mat.HasProperty("_MaskThreshold")) mat.SetFloat("_MaskThreshold", threshold);

            _decalMaterials[kind] = mat;
            return mat;
        }
    }
}
