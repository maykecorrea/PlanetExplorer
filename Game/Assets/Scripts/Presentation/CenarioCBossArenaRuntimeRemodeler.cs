using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Expande a câmara do Colosso em runtime (a cena assada ainda tem o bolso antigo):
    /// move sockets para o grid novo, recorta rocha que invadiu o chão novo, cria piso e luzes
    /// na área ampliada. Sem precisar re-assar a cena no Editor.
    /// </summary>
    public static class CenarioCBossArenaRuntimeRemodeler
    {
        const string FloorName = "CavC_RuntimeExpandedBossFloor";
        const string LightsName = "CavC_RuntimeExpandedBossLights";

        public static void Apply(KharDunCenarioCGridData grid)
        {
            if (grid == null) return;
            SyncSockets(grid);
            CarveRockFromNewWalkable(grid);
            HidePropsOnNewFloor(grid);
            BuildExpandedFloor(grid);
            PlaceFightLights(grid);
        }

        public static void SyncSockets(KharDunCenarioCGridData grid)
        {
            for (int i = 0; i < grid.Sockets.Count; i++)
            {
                var s = grid.Sockets[i];
                if (s == null || string.IsNullOrEmpty(s.Name)) continue;
                var t = FindTransformByName(s.Name);
                if (t == null) continue;
                float y = grid.GetWorldYAt(s.GridX, s.GridY) + 0.45f;
                t.position = new Vector3(
                    KharDunCenarioCGridData.GridToWorldX(s.GridX),
                    y,
                    KharDunCenarioCGridData.GridToWorldZ(s.GridY));
                t.rotation = Quaternion.Euler(0f, s.YawDegrees, 0f);

                var light = FindTransformByName("Light_" + s.Name) ?? FindTransformByName("Light_Socket_" + s.Name.Replace("Socket_", ""));
                if (light != null)
                    light.position = t.position + Vector3.up * 3.0f;
            }

            // Luzes de luta do Boss: recentrar na câmara nova
            grid.GetBossArenaWorldAabb(out float minX, out float minZ, out float maxX, out float maxZ);
            float cx = (minX + maxX) * 0.5f;
            float cz = (minZ + maxZ) * 0.5f;
            float cy = grid.GetWorldYAt(8, 21) + 4.0f;
            RepositionIfFound("Light_Boss_Colosso_Key", new Vector3(cx, cy + 1.2f, cz));
            RepositionIfFound("Light_Boss_Colosso_VioletRim", new Vector3(minX + 2.2f, cy, cz));
            RepositionIfFound("Light_Boss_Colosso_MagmaRim", new Vector3(KharDunCenarioCGridData.GridToWorldX(2), cy, KharDunCenarioCGridData.GridToWorldZ(32)));

            // Qualquer monólito que tenha ficado no chão da luta (socket antigo) some.
            var monoliths = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < monoliths.Length; i++)
            {
                var tr = monoliths[i];
                if (tr == null || tr.name != "PD_CheckpointMonolith") continue;
                if (!KharDunCenarioCGridData.TryWorldToCell(tr.position.x, tr.position.z, out int gx, out int gy)) continue;
                if (grid.IsBossFightCell(gx, gy)) tr.gameObject.SetActive(false);
            }
        }

        static void RepositionIfFound(string name, Vector3 pos)
        {
            var t = FindTransformByName(name);
            if (t != null) t.position = pos;
        }

        static Transform FindTransformByName(string name)
        {
            var go = GameObject.Find(name);
            return go != null ? go.transform : null;
        }

        static void CarveRockFromNewWalkable(KharDunCenarioCGridData grid)
        {
            var filters = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < filters.Length; i++)
            {
                var mf = filters[i];
                if (mf == null || mf.sharedMesh == null || mf.gameObject == null) continue;
                string n = mf.gameObject.name ?? "";
                if (n.IndexOf("CavC_CavernRock", System.StringComparison.Ordinal) < 0
                    && n.IndexOf("CavernWalls", System.StringComparison.Ordinal) < 0
                    && n.IndexOf("DeepBedrock", System.StringComparison.Ordinal) < 0)
                    continue;
                var mesh = mf.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                var verts = mesh.vertices;
                var tris = mesh.triangles;
                if (verts == null || tris == null || tris.Length < 3) continue;
                var kept = new List<int>(tris.Length);
                var xf = mf.transform;
                for (int t = 0; t < tris.Length; t += 3)
                {
                    Vector3 a = xf.TransformPoint(verts[tris[t]]);
                    Vector3 b = xf.TransformPoint(verts[tris[t + 1]]);
                    Vector3 c = xf.TransformPoint(verts[tris[t + 2]]);
                    Vector3 mid = (a + b + c) / 3f;
                    if (KharDunCenarioCGridData.TryWorldToCell(mid.x, mid.z, out int gx, out int gy)
                        && grid.Walkable[gx, gy]
                        && !KharDunCenarioCGridData.WasLegacyWestWalkable(gx, gy))
                        continue; // recorta rocha que agora é chão da arena/vestíbulo
                    kept.Add(tris[t]);
                    kept.Add(tris[t + 1]);
                    kept.Add(tris[t + 2]);
                }
                if (kept.Count == tris.Length) continue;
                var copy = Object.Instantiate(mesh);
                copy.name = mesh.name + "_CarvedForExpandedArena";
                copy.triangles = kept.ToArray();
                copy.RecalculateBounds();
                mf.sharedMesh = copy;
                var col = mf.GetComponent<MeshCollider>();
                if (col != null) col.sharedMesh = copy;
            }
        }

        static void HidePropsOnNewFloor(KharDunCenarioCGridData grid)
        {
            var trs = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < trs.Length; i++)
            {
                var tr = trs[i];
                if (tr == null) continue;
                string n = tr.name ?? "";
                if (n.IndexOf("prop_", System.StringComparison.OrdinalIgnoreCase) < 0
                    && n.IndexOf("stalagmite", System.StringComparison.OrdinalIgnoreCase) < 0
                    && n.IndexOf("basalt", System.StringComparison.OrdinalIgnoreCase) < 0
                    && n.IndexOf("cliff", System.StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                if (!KharDunCenarioCGridData.TryWorldToCell(tr.position.x, tr.position.z, out int gx, out int gy))
                    continue;
                if (grid.Walkable[gx, gy] && !KharDunCenarioCGridData.WasLegacyWestWalkable(gx, gy))
                    tr.gameObject.SetActive(false);
            }
        }

        static void BuildExpandedFloor(KharDunCenarioCGridData grid)
        {
            if (GameObject.Find(FloorName) != null) return;
            var tiles = new List<(int x, int y)>();
            for (int x = 0; x < KharDunCenarioCGridData.Width; x++)
            for (int y = 0; y < KharDunCenarioCGridData.Height; y++)
            {
                if (!grid.Walkable[x, y]) continue;
                if (KharDunCenarioCGridData.WasLegacyWestWalkable(x, y)) continue;
                var k = grid.Kinds[x, y];
                if (k == KharDunCenarioCTileKind.BossArena
                    || k == KharDunCenarioCTileKind.MiniBossArena
                    || k == KharDunCenarioCTileKind.Corridor
                    || k == KharDunCenarioCTileKind.CollapsingGallery)
                    tiles.Add((x, y));
            }
            if (tiles.Count == 0) return;

            var go = new GameObject(FloorName);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            var mesh = new Mesh { name = FloorName };
            var verts = new List<Vector3>(tiles.Count * 4);
            var uvs = new List<Vector2>(tiles.Count * 4);
            var tris = new List<int>(tiles.Count * 6);
            float ts = KharDunCenarioCGridData.TileSizeMeters;
            for (int i = 0; i < tiles.Count; i++)
            {
                int gx = tiles[i].x, gy = tiles[i].y;
                float cx = KharDunCenarioCGridData.GridToWorldX(gx);
                float cz = KharDunCenarioCGridData.GridToWorldZ(gy);
                float y = grid.GetWorldYAt(gx, gy);
                int vi = verts.Count;
                float h = ts * 0.5f;
                verts.Add(new Vector3(cx - h, y, cz - h));
                verts.Add(new Vector3(cx + h, y, cz - h));
                verts.Add(new Vector3(cx + h, y, cz + h));
                verts.Add(new Vector3(cx - h, y, cz + h));
                uvs.Add(new Vector2(0, 0));
                uvs.Add(new Vector2(1, 0));
                uvs.Add(new Vector2(1, 1));
                uvs.Add(new Vector2(0, 1));
                tris.Add(vi); tris.Add(vi + 2); tris.Add(vi + 1);
                tris.Add(vi); tris.Add(vi + 3); tris.Add(vi + 2);
            }
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (sh != null)
            {
                var mat = new Material(sh);
                var tint = new Color(0.42f, 0.36f, 0.40f, 1f);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
                mr.sharedMaterial = mat;
            }
        }

        static void PlaceFightLights(KharDunCenarioCGridData grid)
        {
            if (GameObject.Find(LightsName) != null) return;
            var root = new GameObject(LightsName);
            grid.GetBossArenaWorldAabb(out float minX, out float minZ, out float maxX, out float maxZ);
            float cy = grid.GetWorldYAt(8, 21) + 3.6f;
            Vector3[] spots =
            {
                new Vector3((minX + maxX) * 0.5f, cy, (minZ + maxZ) * 0.5f),
                new Vector3(minX + 3.5f, cy, minZ + 4f),
                new Vector3(maxX - 3.5f, cy, minZ + 4f),
                new Vector3(minX + 3.5f, cy, maxZ - 4f),
                new Vector3(maxX - 3.5f, cy, maxZ - 4f)
            };
            Color[] cols =
            {
                new Color(0.95f, 0.72f, 1.0f),
                new Color(0.55f, 0.35f, 1.0f),
                new Color(1.0f, 0.45f, 0.70f),
                new Color(0.45f, 0.85f, 1.0f),
                new Color(1.0f, 0.55f, 0.35f)
            };
            for (int i = 0; i < spots.Length; i++)
            {
                var go = new GameObject("FightLight_" + i);
                go.transform.SetParent(root.transform, false);
                go.transform.position = spots[i];
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = cols[i];
                l.range = 18f;
                l.intensity = 5.5f;
                l.shadows = LightShadows.None;
            }
        }
    }
}
