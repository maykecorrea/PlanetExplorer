using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Item 7 (Fase 2) — Decals leves moldados ao relevo da Fenda dos Destroços (Cenário A):
    /// - Sulco de impacto e queimado da nave (`decal_impact_crater_groove`, `decal_scorch_burn`)
    /// - Rastro de arrasto da nave até o acampamento (`decal_drag_trail`)
    /// - Pegadas saindo do acampamento pela trilha (`decal_footprint_trail`)
    /// - Manchas de óleo na nave e destroços mecânicos (`decal_oil_stain`)
    /// - Rachaduras no solo vulcânico (`decal_ground_crack`).
    /// Cada categoria é combinada em 1 única malha colada ao heightfield (6 draw calls totais,
    /// zero DBuffer/DecalProjector e zero erro rosa em builds Windows URP).
    /// </summary>
    public sealed partial class KharDunZoneAPhase2StoryDresser
    {
        private readonly Dictionary<ZoneADecalKind, Material> _decalMaterials = new Dictionary<ZoneADecalKind, Material>();
        private readonly List<Mesh> _ownedDecalMeshes = new List<Mesh>();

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
                float y = KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, p.x, p.y);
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
                new Vector3(ship.x, KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, ship.x, ship.y) + 0.18f, ship.y),
                118f,
                new Vector3(13.5f, 15.0f, 3.5f),
                0.88f));
            Vector2 burnTail = ship - crashDir * 7.5f;
            plan.Decals.Add(new ZoneADecalSpec(
                ZoneADecalKind.ScorchBurn,
                new Vector3(burnTail.x, KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, burnTail.x, burnTail.y) + 0.16f, burnTail.y),
                124f,
                new Vector3(8.5f, 10.5f, 3.0f),
                0.76f));

            // 2) Rastro de arrasto contínuo da nave caída até o acampamento (abrigo e suprimentos)
            AddLinearDecalChain(grid, plan, ship, shelter, ZoneADecalKind.DragTrail, 5, 3.4f, 5.2f, 0.80f);
            AddLinearDecalChain(grid, plan, spawn, supplies, ZoneADecalKind.DragTrail, 4, 3.0f, 4.8f, 0.72f);

            // 3) Pegadas saindo do acampamento rumo à bifurcação e ao caminho central
            Vector2 bif = new Vector2(KharDunCenarioAGridData.GridToWorldX(14f), KharDunCenarioAGridData.GridToWorldZ(21f));
            Vector2 mid1 = new Vector2(KharDunCenarioAGridData.GridToWorldX(28f), KharDunCenarioAGridData.GridToWorldZ(21f));
            Vector2 mid2 = new Vector2(KharDunCenarioAGridData.GridToWorldX(46f), KharDunCenarioAGridData.GridToWorldZ(21f));
            Vector2 eastJunc = new Vector2(KharDunCenarioAGridData.GridToWorldX(60f), KharDunCenarioAGridData.GridToWorldZ(19f));

            float caveYawRad = GetCaveYawDegrees(grid) * Mathf.Deg2Rad;
            Vector2 caveOutward = new Vector2(Mathf.Sin(caveYawRad), Mathf.Cos(caveYawRad));
            Vector2 caveSide = new Vector2(Mathf.Cos(caveYawRad), -Mathf.Sin(caveYawRad));
            Vector2 caveGate = cave + caveOutward * 26.2f;
            Vector2 caveLanding = cave + caveOutward * 16.4f;

            AddLinearDecalChain(grid, plan, hearth, bif, ZoneADecalKind.FootprintTrail, 5, 2.2f, 4.2f, 0.72f);
            AddLinearDecalChain(grid, plan, bif, mid1, ZoneADecalKind.FootprintTrail, 5, 2.2f, 4.4f, 0.66f);
            AddLinearDecalChain(grid, plan, mid1, mid2, ZoneADecalKind.FootprintTrail, 6, 2.2f, 4.4f, 0.62f);
            AddLinearDecalChain(grid, plan, eastJunc, caveGate, ZoneADecalKind.FootprintTrail, 3, 2.3f, 4.0f, 0.64f);
            AddLinearDecalChain(grid, plan, caveGate, caveLanding, ZoneADecalKind.FootprintTrail, 3, 2.3f, 3.8f, 0.68f);
            AddLinearDecalChain(grid, plan, caveLanding, cave + caveOutward * 3.0f, ZoneADecalKind.FootprintTrail, 2, 2.1f, 3.6f, 0.66f);

            // 4) Manchas de óleo junto à nave e destroços mecânicos (Wreckage 01..08)
            var rng = new System.Random(Seed + 71);
            plan.Decals.Add(new ZoneADecalSpec(
                ZoneADecalKind.OilStain,
                new Vector3(ship.x + 3.8f, KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, ship.x + 3.8f, ship.y - 2.6f) + 0.14f, ship.y - 2.6f),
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
                    new Vector3(wx + ox, KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, wx + ox, wz + oz) + 0.12f, wz + oz),
                    (float)(rng.NextDouble() * 360.0),
                    new Vector3(sz, sz * 0.85f, 2.4f),
                    0.78f));
            }

            // 5) Rachaduras vulcânicas ao redor da cratera, ao longo das trilhas e flanqueando simetricamente a entrada da caverna
            Vector2[] crackAnchors =
            {
                ship + new Vector2(-6.5f, 4.2f),
                ship + new Vector2(7.0f, -5.5f),
                bif + new Vector2(2.0f, 3.5f),
                mid1 + new Vector2(-4.0f, -3.2f),
                mid2 + new Vector2(3.5f, 3.0f),
                eastJunc + new Vector2(-2.5f, -3.5f),
                cave + caveOutward * 11.2f - caveSide * 5.8f,
                cave + caveOutward * 11.2f + caveSide * 5.8f,
                cave + caveOutward * 20.2f - caveSide * 6.0f,
                cave + caveOutward * 20.2f + caveSide * 6.0f,
                new Vector2(KharDunCenarioAGridData.GridToWorldX(29f), KharDunCenarioAGridData.GridToWorldZ(7f)),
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
                    new Vector3(c.x, KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, c.x, c.y) + 0.14f, c.y),
                    (float)(rng.NextDouble() * 360.0),
                    new Vector3(sz, sz * 1.15f, 2.8f),
                    0.74f));
            }
        }

        private static void AddLinearDecalChain(
            KharDunCenarioAGridData grid,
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
                float y = KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, p.x, p.y);
                plan.Decals.Add(new ZoneADecalSpec(
                    kind,
                    new Vector3(p.x, y + 0.14f, p.y),
                    yaw,
                    new Vector3(width, length, 2.6f),
                    opacity));
            }
        }

        private void InstantiateAllDecals(KharDunCenarioAGridData grid, ZoneAPhase2LayoutPlan plan)
        {
            if (plan == null || plan.Decals.Count == 0) return;

            var root = new GameObject("ZoneA_GroundDecals");
            root.transform.SetParent(transform, false);

            var byKind = new Dictionary<ZoneADecalKind, List<ZoneADecalSpec>>();
            for (int i = 0; i < plan.Decals.Count; i++)
            {
                var spec = plan.Decals[i];
                if (!byKind.TryGetValue(spec.Kind, out var list))
                    byKind[spec.Kind] = list = new List<ZoneADecalSpec>(8);
                list.Add(spec);
            }

            foreach (var kv in byKind)
            {
                var mat = GetOrCreateDecalMaterial(kv.Key);
                if (mat == null) continue;

                Mesh combined = BuildGroundConformingDecalMesh(kv.Key, kv.Value, grid);
                if (combined == null || combined.vertexCount == 0) continue;
                _ownedDecalMeshes.Add(combined);

                var go = new GameObject($"Decals_{kv.Key}");
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = combined;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }

        /// <summary>
        /// Constrói 1 malha combinada para todos os decals da mesma categoria, subdividida em 4×4 por decal
        /// para abraçar qualquer ondulação do solo esculpido (KharDunTerrainSculptRules) sem z-fighting nem DBuffer.
        /// </summary>
        private static Mesh BuildGroundConformingDecalMesh(ZoneADecalKind kind, List<ZoneADecalSpec> specs, KharDunCenarioAGridData grid)
        {
            const int seg = 4;
            int vertsPerDecal = (seg + 1) * (seg + 1);
            int trisPerDecal = seg * seg * 6;

            var verts = new List<Vector3>(specs.Count * vertsPerDecal);
            var norms = new List<Vector3>(specs.Count * vertsPerDecal);
            var uvs = new List<Vector2>(specs.Count * vertsPerDecal);
            var cols = new List<Color32>(specs.Count * vertsPerDecal);
            var tris = new List<int>(specs.Count * trisPerDecal);

            // Altura discreta por camada (0.014m..0.025m) para evitar flutuação e z-fighting entre decals sobrepostos
            float yLift = 0.014f + (int)kind * 0.0022f;
            const float normEps = 0.25f;

            for (int d = 0; d < specs.Count; d++)
            {
                var s = specs[d];
                float rad = s.YawDegrees * Mathf.Deg2Rad;
                float sin = Mathf.Sin(rad);
                float cos = Mathf.Cos(rad);
                // Eixos locais no plano XZ alinhados ao yaw (forward = (sin, cos), right = (cos, -sin))
                Vector2 fwd = new Vector2(sin, cos);
                Vector2 right = new Vector2(cos, -sin);
                float halfW = s.Size.x * 0.5f;
                float halfL = s.Size.y * 0.5f;
                byte aByte = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(s.Opacity) * 255f), 0, 255);
                var col = new Color32(255, 255, 255, aByte);

                int baseVert = verts.Count;
                for (int iy = 0; iy <= seg; iy++)
                {
                    float v = iy / (float)seg;
                    float ly = (v - 0.5f) * 2f * halfL;
                    for (int ix = 0; ix <= seg; ix++)
                    {
                        float u = ix / (float)seg;
                        float lx = (u - 0.5f) * 2f * halfW;
                        float wx = s.Position.x + right.x * lx + fwd.x * ly;
                        float wz = s.Position.z + right.y * lx + fwd.y * ly;
                        float wy = KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, wx, wz) + yLift;
                        float hL = KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, wx - normEps, wz);
                        float hR = KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, wx + normEps, wz);
                        float hD = KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, wx, wz - normEps);
                        float hU = KharDunTerrainSculptRules.SampleCenarioASculptedHeight(grid, wx, wz + normEps);
                        Vector3 n = new Vector3(hL - hR, 2f * normEps, hD - hU).normalized;
                        verts.Add(new Vector3(wx, wy, wz));
                        norms.Add(n);
                        uvs.Add(new Vector2(u, v));
                        cols.Add(col);
                    }
                }

                for (int iy = 0; iy < seg; iy++)
                {
                    for (int ix = 0; ix < seg; ix++)
                    {
                        int i0 = baseVert + iy * (seg + 1) + ix;
                        int i1 = i0 + 1;
                        int i2 = i0 + (seg + 1);
                        int i3 = i2 + 1;
                        // Winding CCW visto de +Y (normal para cima)
                        tris.Add(i0); tris.Add(i2); tris.Add(i1);
                        tris.Add(i1); tris.Add(i2); tris.Add(i3);
                    }
                }
            }

            var mesh = new Mesh { name = $"ZoneA_Decals_{kind}" };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private Material GetOrCreateDecalMaterial(ZoneADecalKind kind)
        {
            if (_decalMaterials.TryGetValue(kind, out var existing) && existing != null)
                return existing;

            string texPath;
            Color tint;
            float blackCut;
            float whiteCut;
            float coreFill;
            float edgeSoftness;
            float baseOpacity;

            switch (kind)
            {
                case ZoneADecalKind.ImpactCraterGroove:
                    texPath = "Textures/Environment/ZoneA/Decals/decal_impact_crater_groove";
                    tint = new Color(0.84f, 0.78f, 0.72f, 1f);
                    blackCut = 0.05f;
                    whiteCut = 0.26f;
                    coreFill = 0.0f;
                    edgeSoftness = 0.28f;
                    baseOpacity = 0.90f;
                    break;
                case ZoneADecalKind.ScorchBurn:
                    texPath = "Textures/Environment/ZoneA/Decals/decal_scorch_burn";
                    tint = new Color(0.72f, 0.64f, 0.58f, 1f);
                    blackCut = 0.14f;
                    whiteCut = 0.36f;
                    coreFill = 0.58f;
                    edgeSoftness = 0.36f;
                    baseOpacity = 0.88f;
                    break;
                case ZoneADecalKind.DragTrail:
                    texPath = "Textures/Environment/ZoneA/Decals/decal_drag_trail";
                    tint = new Color(0.88f, 0.80f, 0.70f, 1f);
                    blackCut = 0.06f;
                    whiteCut = 0.28f;
                    coreFill = 0.0f;
                    edgeSoftness = 0.30f;
                    baseOpacity = 0.78f;
                    break;
                case ZoneADecalKind.FootprintTrail:
                    texPath = "Textures/Environment/ZoneA/Decals/decal_footprint_trail";
                    tint = new Color(0.78f, 0.70f, 0.62f, 1f);
                    blackCut = 0.06f;
                    whiteCut = 0.24f;
                    coreFill = 0.0f;
                    edgeSoftness = 0.24f;
                    baseOpacity = 0.74f;
                    break;
                case ZoneADecalKind.OilStain:
                    texPath = "Textures/Environment/ZoneA/Decals/decal_oil_stain";
                    tint = new Color(0.70f, 0.76f, 0.82f, 1f);
                    blackCut = 0.05f;
                    whiteCut = 0.22f;
                    coreFill = 0.0f;
                    edgeSoftness = 0.28f;
                    baseOpacity = 0.82f;
                    break;
                default: // GroundCrack
                    texPath = "Textures/Environment/ZoneA/Decals/decal_ground_crack";
                    tint = new Color(0.72f, 0.66f, 0.60f, 1f);
                    blackCut = 0.05f;
                    whiteCut = 0.22f;
                    coreFill = 0.0f;
                    edgeSoftness = 0.28f;
                    baseOpacity = 0.80f;
                    break;
            }

            var shader = Resources.Load<Shader>("Shaders/Environment/PD_ZoneADecal")
                      ?? Shader.Find("PlanetDiscover/Environment/ZoneADecal");
            if (shader == null) return null;

            var mat = new Material(shader) { name = $"Mat_ZoneA_Decal_{kind}" };
            var tex = Resources.Load<Texture2D>(texPath);
            if (tex != null)
                mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Opacity", baseOpacity);
            mat.SetFloat("_EdgeSoftness", edgeSoftness);
            mat.SetFloat("_BlackCut", blackCut);
            mat.SetFloat("_WhiteCut", whiteCut);
            mat.SetFloat("_CoreFill", coreFill);
            mat.renderQueue = 2980 + (int)kind;

            _decalMaterials[kind] = mat;
            return mat;
        }
    }
}
