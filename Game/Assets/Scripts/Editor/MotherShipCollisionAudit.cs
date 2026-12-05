using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PlanetDiscover.Core.World;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Auditoria numérica da colisão da Nave-Mãe: instancia as 3 salas reais (mesma posição/rotação do runtime, com os
    /// MeshColliders que o runtime adiciona) e varre a planta caminhável (<see cref="MotherShipDeckNavBounds"/>) célula a
    /// célula com uma cápsula do tamanho do herói. Marca onde o NAV diz "caminhável" mas existe geometria sólida
    /// (herói/pet atravessam parede) e onde o NAV é restritivo demais (parede invisível).
    /// Batch: -executeMethod PlanetDiscover.Editor.MotherShipCollisionAudit.Run   Env: PD_FIX_OUT (pasta de saída).
    /// </summary>
    public static class MotherShipCollisionAudit
    {
        private const float Step = 0.10f;
        private const float CapsuleRadius = 0.30f;

        private static readonly (MotherShipDeckLevel deck, string res, string key)[] Decks =
        {
            (MotherShipDeckLevel.Level1_Cockpit, "Models/Ship/mothership_deck1_cockpit", "deck1"),
            (MotherShipDeckLevel.Level2_EngineRoom, "Models/Ship/mothership_deck2_engineroom", "deck2"),
            (MotherShipDeckLevel.Level3_CrewQuarters, "Models/Ship/mothership_deck3_quarters", "deck3"),
        };

        public static void Run()
        {
            string outDir = Environment.GetEnvironmentVariable("PD_FIX_OUT");
            if (string.IsNullOrEmpty(outDir)) outDir = "/var/tmp/fix_0512_caps";
            string tag = Environment.GetEnvironmentVariable("PD_FIX_TAG");
            if (string.IsNullOrEmpty(tag)) tag = "audit";
            Directory.CreateDirectory(outDir);
            var report = new StringBuilder();
            int totalBad = 0;
            try
            {
                foreach (var d in Decks)
                    totalBad += AuditDeck(d.deck, d.res, d.key, report);
            }
            catch (Exception ex)
            {
                report.AppendLine("FAIL " + ex);
            }
            report.AppendLine($"TOTAL walkable-but-solid cells (all decks): {totalBad}");
            File.WriteAllText(Path.Combine(outDir, $"mothership_collision_{tag}.txt"), report.ToString());
            Debug.Log("[MotherShipCollisionAudit] bad=" + totalBad);
            EditorApplication.Exit(0);
        }

        public static int AuditDeck(MotherShipDeckLevel deck, string resPath, string key, StringBuilder report)
        {
            var prefab = Resources.Load<GameObject>(resPath);
            if (prefab == null) { report.AppendLine($"[{key}] prefab ausente {resPath}"); return 0; }
            var nav = MotherShipInteriorGridData.GetNavBounds(deck);
            var inst = UnityEngine.Object.Instantiate(prefab);
            inst.name = key + "_audit";
            inst.transform.position = new Vector3(nav.OffsetX, 0f, 0f);
            inst.transform.rotation = Quaternion.identity;
            int colliders = 0;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh != null && mf.gameObject.GetComponent<Collider>() == null)
                {
                    mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                    colliders++;
                }
            }
            Physics.SyncTransforms();

            report.AppendLine($"==== {key}  nav local X[{nav.MinLocalX:0.00},{nav.MaxLocalX:0.00}] Z[{nav.MinLocalZ:0.00},{nav.MaxLocalZ:0.00}] offsetX={nav.OffsetX} meshColliders={colliders}");
            // Renderers (bounds locais ao deck) para identificar paredes/janelas/console
            var rends = inst.GetComponentsInChildren<Renderer>(true);
            report.AppendLine($"renderers={rends.Length}");
            foreach (var r in rends)
            {
                Bounds b = r.bounds;
                float lx0 = b.min.x - nav.OffsetX, lx1 = b.max.x - nav.OffsetX;
                report.AppendLine($"  R {r.name,-40} localX[{lx0,6:0.00},{lx1,6:0.00}] Y[{b.min.y,5:0.00},{b.max.y,5:0.00}] Z[{b.min.z,6:0.00},{b.max.z,6:0.00}] col={(r.GetComponent<Collider>() != null)}");
            }

            float x0 = nav.MinLocalX - 1.5f, x1 = nav.MaxLocalX + 1.5f, z0 = nav.MinLocalZ - 1.5f, z1 = nav.MaxLocalZ + 1.5f;
            int nx = Mathf.RoundToInt((x1 - x0) / Step) + 1, nz = Mathf.RoundToInt((z1 - z0) / Step) + 1;
            var grid = new char[nz, nx];
            int bad = 0, over = 0;
            var badNames = new Dictionary<string, int>();
            float badMinX = 1e9f, badMaxX = -1e9f, badMinZ = 1e9f, badMaxZ = -1e9f;
            var hits = new Collider[16];
            for (int iz = 0; iz < nz; iz++)
            {
                for (int ix = 0; ix < nx; ix++)
                {
                    float lx = x0 + ix * Step, lz = z0 + iz * Step;
                    float wx = lx + nav.OffsetX;
                    bool walk = nav.IsWorldPointWalkable(wx, lz, out float navY, MotherShipNavigationRules.DefaultAgentRadius);
                    // chão real sob o ponto (raycast curto a partir de ~1,3 m acima do chão do nav)
                    float floorY = navY;
                    if (Physics.Raycast(new Vector3(wx, navY + 1.3f, lz), Vector3.down, out var gh, 2.2f, ~0, QueryTriggerInteraction.Ignore))
                        floorY = gh.point.y;
                    Vector3 pA = new Vector3(wx, floorY + CapsuleRadius + 0.30f, lz);
                    Vector3 pB = new Vector3(wx, floorY + 1.60f, lz);
                    int n = Physics.OverlapCapsuleNonAlloc(pA, pB, CapsuleRadius, hits, ~0, QueryTriggerInteraction.Ignore);
                    bool solid = n > 0;
                    char c;
                    if (walk && solid) { c = 'X'; bad++; for (int k = 0; k < n; k++) { string nm = hits[k].name; badNames.TryGetValue(nm, out int v); badNames[nm] = v + 1; } badMinX = Mathf.Min(badMinX, lx); badMaxX = Mathf.Max(badMaxX, lx); badMinZ = Mathf.Min(badMinZ, lz); badMaxZ = Mathf.Max(badMaxZ, lz); }
                    else if (walk) c = '.';
                    else if (solid) c = '#';
                    else { c = 'o'; if (lx >= nav.MinLocalX - 0.01f && lx <= nav.MaxLocalX + 0.01f && lz >= nav.MinLocalZ - 0.01f && lz <= nav.MaxLocalZ + 0.01f) over++; }
                    grid[iz, ix] = c;
                }
            }
            report.AppendLine($"walkable-but-solid (X) cells={bad}  nav-blocked-but-free-inside-rect (o) cells={over}");
            if (bad > 0)
            {
                report.AppendLine($"  X bbox local X[{badMinX:0.00},{badMaxX:0.00}] Z[{badMinZ:0.00},{badMaxZ:0.00}]");
                foreach (var kv in badNames) report.AppendLine($"  X collider {kv.Key} x{kv.Value}");
            }
            // mapa ASCII (a cada 2 células = 0,2 m), z crescente para cima
            report.AppendLine($"MAP legend: '.' walk&free  'X' walk&SOLID(bug)  '#' blocked&solid  'o' blocked&free  | x from {x0:0.0} to {x1:0.0}, z from {z1:0.0} (top) to {z0:0.0}");
            for (int iz = nz - 1; iz >= 0; iz -= 2)
            {
                var sb = new StringBuilder();
                for (int ix = 0; ix < nx; ix += 2) sb.Append(grid[iz, ix]);
                report.AppendLine($"z{(z0 + iz * Step),6:0.0} {sb}");
            }
            UnityEngine.Object.DestroyImmediate(inst);
            return bad;
        }
    }
}
