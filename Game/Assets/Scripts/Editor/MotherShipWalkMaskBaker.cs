using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PlanetDiscover.Core.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Assa a máscara de caminhada de cada deck da Nave-Mãe a partir da geometria REAL do FBX (mesmos MeshColliders que o
    /// runtime cria): célula caminhável = tem chão sob ela (e sob um anel de 0,30 m ao redor, para não pisar na borda do
    /// vazio) E nenhuma geometria sólida dentro de uma cápsula de raio 0,35 m (raio do herói) entre 0,30 m e 1,90 m
    /// acima do chão E está conectada ao ponto de spawn do herói (ilhas inalcançáveis são descartadas).
    /// Escreve <c>Core/World/MotherShipWalkMaskData.cs</c> + um relatório.
    /// Menu: Tools/Planet Discover/Nave-Mãe/Assar máscara de caminhada.  Batch: -executeMethod ...MotherShipWalkMaskBaker.BakeBatch
    /// </summary>
    public static class MotherShipWalkMaskBaker
    {
        public const float Cell = 0.10f;
        public const float AgentRadius = MotherShipNavigationRules.DefaultAgentRadius;
        private const float RingRadius = 0.30f;

        private static readonly (MotherShipDeckLevel deck, string res, string key)[] Decks =
        {
            (MotherShipDeckLevel.Level1_Cockpit, "Models/Ship/mothership_deck1_cockpit", "Deck1"),
            (MotherShipDeckLevel.Level2_EngineRoom, "Models/Ship/mothership_deck2_engineroom", "Deck2"),
            (MotherShipDeckLevel.Level3_CrewQuarters, "Models/Ship/mothership_deck3_quarters", "Deck3"),
        };

        [MenuItem("Tools/Planet Discover/Nave-Mãe/Assar máscara de caminhada")]
        public static void BakeMenu() => Bake(null);

        public static void BakeBatch()
        {
            string outDir = Environment.GetEnvironmentVariable("PD_FIX_OUT");
            if (string.IsNullOrEmpty(outDir)) outDir = "/var/tmp/fix_0512_caps";
            Directory.CreateDirectory(outDir);
            try { Bake(outDir); }
            catch (Exception ex) { File.WriteAllText(Path.Combine(outDir, "bake_FAIL.txt"), ex.ToString()); Debug.LogError(ex); }
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        public static void Bake(string reportDir)
        {
            var report = new StringBuilder();
            var strings = new Dictionary<string, string>();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (var d in Decks)
            {
                var mask = BakeDeck(d.deck, d.res, d.key, report);
                strings[d.key] = mask != null ? MotherShipWalkMask.Encode(mask) : "";
            }

            string path = Path.Combine(Application.dataPath, "Scripts/Core/World/MotherShipWalkMaskData.cs");
            var sb = new StringBuilder();
            sb.AppendLine("namespace PlanetDiscover.Core.World");
            sb.AppendLine("{");
            sb.AppendLine("    /// <summary>GERADO por MotherShipWalkMaskBaker (Editor, Tools/Planet Discover/Nave-Mãe). Não edite à mão.</summary>");
            sb.AppendLine("    internal static class MotherShipWalkMaskData");
            sb.AppendLine("    {");
            foreach (var k in new[] { "Deck1", "Deck2", "Deck3" })
                sb.AppendLine($"        public const string {k} = \"{strings[k]}\";");
            sb.AppendLine("    }");
            sb.AppendLine("}");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            report.AppendLine("escrito " + path);
            if (!string.IsNullOrEmpty(reportDir))
                File.WriteAllText(Path.Combine(reportDir, "walkmask_bake_report.txt"), report.ToString());
            AssetDatabase.Refresh();
            MotherShipWalkMasks.ClearCache();
        }

        private static MotherShipWalkMask BakeDeck(MotherShipDeckLevel deck, string resPath, string key, StringBuilder report)
        {
            var prefab = Resources.Load<GameObject>(resPath);
            if (prefab == null) { report.AppendLine($"[{key}] prefab ausente {resPath}"); return null; }
            var nav = MotherShipInteriorGridData.GetNavBounds(deck);
            nav.UseWalkMask = false;
            var inst = UnityEngine.Object.Instantiate(prefab);
            inst.transform.position = new Vector3(nav.OffsetX, 0f, 0f);
            inst.transform.rotation = Quaternion.identity;
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && mf.gameObject.GetComponent<Collider>() == null)
                    mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            Physics.SyncTransforms();

            // Spawn do herói (âncora do FBX ou ponto padrão do deck)
            Vector3 spawn = new Vector3(nav.OffsetX, nav.DefaultFloorY, 3.5f);
            foreach (Transform t in inst.GetComponentsInChildren<Transform>(true))
                if (string.Equals(t.name, "Anchor_HeroSpawn", StringComparison.OrdinalIgnoreCase)) { spawn = t.position; break; }

            float minX = nav.MinLocalX + AgentRadius - 0.2f, maxX = nav.MaxLocalX - AgentRadius + 0.2f;
            float minZ = nav.MinLocalZ + AgentRadius - 0.2f, maxZ = nav.MaxLocalZ - AgentRadius + 0.2f;
            int nx = Mathf.CeilToInt((maxX - minX) / Cell) + 1, nz = Mathf.CeilToInt((maxZ - minZ) / Cell) + 1;
            var raw = new bool[nz, nx];
            var groundY = new float[nz, nx];

            bool Ground(float wx, float wz, float refY, out float gy, out float ny)
            {
                gy = 0f; ny = 0f;
                if (Physics.Raycast(new Vector3(wx, refY + 1.3f, wz), Vector3.down, out var h, 2.1f, ~0, QueryTriggerInteraction.Ignore))
                { gy = h.point.y; ny = h.normal.y; return true; }
                return false;
            }

            // Chanfros decorativos de ~2 cm entre placas de piso (ex.: Deck 3) têm normal ~0,46.
            // Se o raio central cair num chanfro mas o piso imediatamente ao redor (±5 cm) for plano
            // na mesma altura (<= 8 cm), trata como piso plano para não assar "paredes invisíveis".
            (float dx, float dz)[] bevelMicroOffsets =
            {
                (0.05f, 0f), (-0.05f, 0f), (0f, 0.05f), (0f, -0.05f),
                (0.05f, 0.05f), (-0.05f, 0.05f), (0.05f, -0.05f), (-0.05f, -0.05f),
            };

            bool GroundFlatAware(float wx, float wz, float refY, out float gy, out float ny)
            {
                if (!Ground(wx, wz, refY, out gy, out ny)) return false;
                if (ny >= 0.6f) return true;
                float bestNy = ny;
                float bestY = gy;
                for (int m = 0; m < bevelMicroOffsets.Length; m++)
                {
                    if (Ground(wx + bevelMicroOffsets[m].dx, wz + bevelMicroOffsets[m].dz, refY, out float oy, out float ony)
                        && ony >= 0.6f && Mathf.Abs(oy - gy) <= 0.08f && ony > bestNy)
                    {
                        bestNy = ony;
                        bestY = oy;
                    }
                }
                gy = bestY;
                ny = bestNy;
                return true;
            }

            for (int iz = 0; iz < nz; iz++)
            {
                for (int ix = 0; ix < nx; ix++)
                {
                    float lx = minX + ix * Cell, lz = minZ + iz * Cell;
                    float wx = lx + nav.OffsetX;
                    float navY = nav.ResolveFloorY(lx, lz);
                    if (!GroundFlatAware(wx, lz, navY, out float gy, out float gny)) continue;
                    if (Mathf.Abs(gy - navY) > 0.6f || gny < 0.6f) continue;
                    bool ringOk = true;
                    for (int k = 0; k < 8 && ringOk; k++)
                    {
                        float a = k * Mathf.PI * 0.25f;
                        if (!Ground(wx + Mathf.Cos(a) * RingRadius, lz + Mathf.Sin(a) * RingRadius, gy, out float ry, out _) || Mathf.Abs(ry - gy) > 0.55f)
                            ringOk = false;
                    }
                    if (!ringOk) continue;
                    Vector3 p1 = new Vector3(wx, gy + 0.30f + AgentRadius, lz);
                    Vector3 p2 = new Vector3(wx, gy + 1.90f - AgentRadius, lz);
                    if (Physics.CheckCapsule(p1, p2, AgentRadius, ~0, QueryTriggerInteraction.Ignore)) continue;
                    raw[iz, ix] = true;
                    groundY[iz, ix] = gy;
                }
            }

            // Flood fill (4-conexo) a partir do spawn
            int sx = Mathf.RoundToInt((spawn.x - nav.OffsetX - minX) / Cell), sz = Mathf.RoundToInt((spawn.z - minZ) / Cell);
            sx = Mathf.Clamp(sx, 0, nx - 1); sz = Mathf.Clamp(sz, 0, nz - 1);
            if (!raw[sz, sx])
            {
                float best = 1e9f; int bx = -1, bz = -1;
                for (int iz = 0; iz < nz; iz++) for (int ix = 0; ix < nx; ix++)
                    if (raw[iz, ix]) { float dd = (ix - sx) * (ix - sx) + (iz - sz) * (iz - sz); if (dd < best) { best = dd; bx = ix; bz = iz; } }
                if (bx >= 0) { report.AppendLine($"[{key}] spawn fora da máscara; usando célula mais próxima a {Mathf.Sqrt(best) * Cell:0.00} m"); sx = bx; sz = bz; }
            }
            var keep = new bool[nz, nx];
            int rawCount = 0, keepCount = 0;
            for (int iz = 0; iz < nz; iz++) for (int ix = 0; ix < nx; ix++) if (raw[iz, ix]) rawCount++;
            if (raw[sz, sx])
            {
                var q = new Queue<Vector2Int>();
                q.Enqueue(new Vector2Int(sx, sz)); keep[sz, sx] = true;
                int[] dx = { 1, -1, 0, 0 }, dz = { 0, 0, 1, -1 };
                while (q.Count > 0)
                {
                    var c = q.Dequeue(); keepCount++;
                    for (int k = 0; k < 4; k++)
                    {
                        int ax = c.x + dx[k], az = c.y + dz[k];
                        if (ax < 0 || az < 0 || ax >= nx || az >= nz || keep[az, ax] || !raw[az, ax]) continue;
                        // não deixa "subir" degraus > 0,55 m entre células vizinhas (parede baixa / móvel)
                        if (Mathf.Abs(groundY[az, ax] - groundY[c.y, c.x]) > 0.55f) continue;
                        keep[az, ax] = true; q.Enqueue(new Vector2Int(ax, az));
                    }
                }
            }
            var bits = MotherShipWalkMask.AllocBits(nx, nz);
            for (int iz = 0; iz < nz; iz++) for (int ix = 0; ix < nx; ix++) if (keep[iz, ix]) MotherShipWalkMask.SetBit(bits, nx, ix, iz, true);
            var mask = new MotherShipWalkMask(minX, minZ, Cell, nx, nz, bits);

            int oldWalkable = 0;
            for (int iz = 0; iz < nz; iz++) for (int ix = 0; ix < nx; ix++)
                if (nav.IsWorldPointWalkable(minX + ix * Cell + nav.OffsetX, minZ + iz * Cell, out _, AgentRadius)) oldWalkable++;
            report.AppendLine($"[{key}] grid {nx}x{nz} cell={Cell}  raw-walkable={rawCount}  connected-to-spawn={keepCount}  old-nav-walkable-in-rect={oldWalkable}  spawnLocal=({spawn.x - nav.OffsetX:0.00},{spawn.z:0.00})");

            // Sockets/interagíveis do deck: precisam ter célula caminhável por perto (raio 1,6 m)
            foreach (var s in MotherShipInteriorGridData.GetAllSockets())
            {
                if (s.Deck != deck) continue;
                float lx = s.X - nav.OffsetX, lz = s.Z;
                float bestD = 1e9f;
                for (int iz = 0; iz < nz; iz++) for (int ix = 0; ix < nx; ix++)
                    if (keep[iz, ix]) { float ddx = minX + ix * Cell - lx, ddz = minZ + iz * Cell - lz; float dd = ddx * ddx + ddz * ddz; if (dd < bestD) bestD = dd; }
                report.AppendLine($"    socket {s.SocketId,-34} local=({lx,6:0.00},{lz,6:0.00}) nearest-walkable={Mathf.Sqrt(bestD):0.00} m");
            }
            UnityEngine.Object.DestroyImmediate(inst);
            return mask;
        }
    }
}
