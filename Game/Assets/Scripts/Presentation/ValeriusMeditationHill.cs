using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Morro da Meditação de Valerius Korr (Cenário A de Khar-Dûn, área "Personagem Leste", ao sul da Entrada da Caverna).
    /// Montado em runtime em volta do NPC que já está na cena (nada muda no .unity, para não brigar com o retrabalho do
    /// ambiente da Fase 1):
    /// - Maciço de rocha (heightfield com estratos) no material de penhasco da própria cena + kitbash dos props de Khar-Dûn
    ///   (colunas de basalto, blocos de penhasco, rochas, espadas cravadas na rocha — "campo de espadas partidas" do livro).
    /// - Escadaria em "L" pela face sul (16 + 5 degraus) até o platô de 6,4 × 4,8 m a 4,5 m de altura.
    /// - Chão andável = rampa contínua invisível (MeshCollider) que segue o grid (1 degrau de 0,45 m por tile):
    ///   o A*/clique-para-mover e o WASD sobem pelo mesmo grafo de sempre.
    /// - Colisão dos props: malha *_col de Resources/Models/KharDun/Collision quando existir; senão Box. Nunca a malha visual.
    /// - Luz de recorte âmbar nas costas, preenchimento suave e poucas partículas de poeira dourada subindo.
    /// Idempotente: chamar de novo não duplica nada.
    /// </summary>
    public static class ValeriusMeditationHill
    {
        public const string RootName = "05b_ValeriusMeditationHill";
        public const string NpcName = "NPC_ValeriusKorr_Leste";
        public const string SocketName = "Socket_Personagem_Leste";
        public const string ObstacleLayerName = "WorldObstacle";
        public const float MentorYawDegrees = 135f; // de frente para a câmera tática padrão (sudeste) e para quem chega no platô

        private const float T = KharDunCenarioAGridData.TileSizeMeters;
        private const float S = KharDunCenarioAGridData.HeightStepMeters;

        public static float PlateauY => KharDunCenarioAGridData.MeditationPlateauElevation * S;

        // Limites mundiais
        public static float CellMinX(int gx) => gx * T;
        public static float CellMinZ(int gy) => (KharDunCenarioAGridData.Height - 1 - gy) * T;
        public static Vector3 CellCenter(int gx, int gy, float y) => new Vector3(CellMinX(gx) + T * 0.5f, y, CellMinZ(gy) + T * 0.5f);

        // Rampa: trecho A (oeste→leste na linha 30), patamar (68,30), trecho B (sul→norte em x 68) até o platô
        private static float RunAStartX => CellMinX(63);
        private static float RunAEndX => CellMinX(68);
        private static float RowAMinZ => CellMinZ(30);
        private static float RowAMaxZ => CellMinZ(30) + T;
        private static float RunBMinX => CellMinX(68);
        private static float RunBMaxX => CellMinX(68) + T;
        private static float RunBStartZ => CellMinZ(29);
        private static float RunBEndZ => CellMinZ(29) + T;
        private static float RunAStartY => 2 * S;
        private static float LandingY => 8 * S;

        public sealed class Result
        {
            public GameObject Root;
            public Transform Mentor;
            public MeditationPoseDriver Pose;
            public Vector3 MentorSeatPoint;
            public int PropCount;
            public int ColliderCount;
        }

        /// <summary>Altura do piso andável do morro em (x,z), ou NaN fora da escada/platô.</summary>
        public static float WalkSurfaceY(float x, float z)
        {
            float px0 = CellMinX(KharDunCenarioAGridData.MeditationPlateauMinX), px1 = CellMinX(KharDunCenarioAGridData.MeditationPlateauMaxX) + T;
            float pz0 = CellMinZ(KharDunCenarioAGridData.MeditationPlateauMaxY), pz1 = CellMinZ(KharDunCenarioAGridData.MeditationPlateauMinY) + T;
            if (x >= px0 && x <= px1 && z >= pz0 && z <= pz1) return PlateauY;
            if (z >= RowAMinZ && z <= RowAMaxZ && x >= RunAStartX && x < RunAEndX)
                return Mathf.Lerp(RunAStartY, LandingY, (x - RunAStartX) / (RunAEndX - RunAStartX));
            if (z >= RowAMinZ && z <= RowAMaxZ && x >= RunBMinX && x <= RunBMaxX) return LandingY;
            if (x >= RunBMinX && x <= RunBMaxX && z > RowAMaxZ && z <= RunBEndZ)
                return Mathf.Lerp(LandingY, PlateauY, (z - RunBStartZ) / (RunBEndZ - RunBStartZ));
            return float.NaN;
        }

        public static Result Ensure(Transform parentHint = null)
        {
            var existing = GameObject.Find(RootName);
            var mentorGo = GameObject.Find(NpcName);
            if (existing != null)
            {
                return new Result
                {
                    Root = existing,
                    Mentor = mentorGo != null ? mentorGo.transform : null,
                    Pose = mentorGo != null ? mentorGo.GetComponent<MeditationPoseDriver>() : null,
                    MentorSeatPoint = CellCenter(66, 27, PlateauY)
                };
            }

            var res = new Result();
            var root = new GameObject(RootName);
            if (parentHint != null) root.transform.SetParent(parentHint, false);
            root.isStatic = false;
            res.Root = root;

            var mats = ResolveMaterials();
            BuildRockMassif(root.transform, mats.cliff, res);
            BuildStairsAndPlateau(root.transform, mats.floor, mats.trim, res);
            BuildWalkableCollider(root.transform, res);
            KitbashProps(root.transform, res);
            RetireOldSpotProps();
            BuildLightsAndMotes(root.transform);

            // Socket de interação no platô (prompt flutuante e distância 3D apontam para o topo, não para dentro da rocha)
            var socket = GameObject.Find(SocketName);
            Vector3 seat = CellCenter(66, 27, PlateauY);
            if (socket != null) socket.transform.position = new Vector3(socket.transform.position.x, PlateauY, socket.transform.position.z);
            res.MentorSeatPoint = seat;

            if (mentorGo != null)
            {
                var mt = mentorGo.transform;
                mt.position = new Vector3(seat.x, PlateauY, seat.z);
                mt.rotation = Quaternion.Euler(0f, MentorYawDegrees, 0f);
                HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(mentorGo);
                var pose = mentorGo.GetComponent<MeditationPoseDriver>() ?? mentorGo.AddComponent<MeditationPoseDriver>();
                pose.Initialize(PlateauY);
                res.Mentor = mt;
                res.Pose = pose;
            }
            return res;
        }

        // ------------------------------------------------------------------ materiais
        private struct Mats { public Material cliff, floor, trim; }

        private static Mats ResolveMaterials()
        {
            Material cliff = null, floor = null;
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (r == null || r.sharedMaterial == null) continue;
                string n = r.gameObject.name;
                if (cliff == null && n.StartsWith("TerrainA_CliffRock", StringComparison.Ordinal)) cliff = r.sharedMaterial;
                if (floor == null && (n.StartsWith("TerrainA_EastPersonagem", StringComparison.Ordinal) || n.StartsWith("TerrainA_EastJunction", StringComparison.Ordinal)))
                    floor = r.sharedMaterial;
            }
            if (cliff == null) cliff = MakeStoneMaterial("ValeriusHill_Cliff", new Color(0.30f, 0.29f, 0.33f), 0.16f);
            if (floor == null) floor = MakeStoneMaterial("ValeriusHill_Floor", new Color(0.42f, 0.40f, 0.44f), 0.26f);

            // Núcleo do maciço: a mesma pedra, bem mais escura e fosca (só preenche as frestas entre as colunas)
            cliff = new Material(cliff) { name = "ValeriusHill_CoreRock" };
            if (cliff.HasProperty("_BaseColor")) { Color cc = cliff.GetColor("_BaseColor"); cliff.SetColor("_BaseColor", new Color(cc.r * 0.78f, cc.g * 0.75f, cc.b * 0.8f, cc.a)); }
            if (cliff.HasProperty("_Smoothness")) cliff.SetFloat("_Smoothness", 0.12f);
            if (cliff.HasProperty("_EmissionColor")) cliff.SetColor("_EmissionColor", Color.black);

            // Degraus: mesma pedra do chão, um tom mais quente/claro para ler a escadaria do alto
            var trim = new Material(floor) { name = "ValeriusHill_StairStone" };
            Color c = trim.HasProperty("_BaseColor") ? trim.GetColor("_BaseColor") : Color.white;
            if (trim.HasProperty("_BaseColor")) trim.SetColor("_BaseColor", new Color(Mathf.Min(1f, c.r * 1.12f), Mathf.Min(1f, c.g * 1.06f), Mathf.Min(1f, c.b * 1.0f), c.a));
            return new Mats { cliff = cliff, floor = floor, trim = trim };
        }

        private static Material MakeStoneMaterial(string name, Color tint, float smooth)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh) { name = name };
            var alb = Resources.Load<Texture2D>("Textures/KharDun/khardun_stone_floor_albedo");
            var nrm = Resources.Load<Texture2D>("Textures/KharDun/khardun_stone_floor_normal");
            if (alb != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", alb);
            if (nrm != null && m.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", nrm); m.EnableKeyword("_NORMALMAP"); }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }

        // ------------------------------------------------------------------ maciço
        // Altura-alvo (topo da rocha) por célula do retângulo do morro. Pico alto atrás (NW/N/NE), baixo no sudeste
        // para a câmera tática padrão enxergar o mestre e a escadaria.
        private static float MassTargetHeight(int gx, int gy)
        {
            switch (gy)
            {
                case 25: return gx == 64 ? 6.6f : gx == 65 ? 7.3f : gx == 66 ? 6.3f : gx == 67 ? 5.5f : gx == 68 ? 5.9f : gx == 69 ? 6.4f : 5.0f;
                case 26: return gx == 64 ? 6.2f : gx == 69 ? 5.3f : 5.6f;
                case 27: return gx == 64 ? 5.5f : gx == 69 ? 4.9f : 4.8f;
                case 28: return gx == 64 ? 5.0f : gx == 69 ? 4.7f : 4.1f;
                case 29: return gx == 69 ? 4.3f : gx == 70 ? 3.4f : 4.75f;
                case 30: return gx == 69 ? 3.9f : 2.7f;
                case 31:
                {
                    // Mureta baixa de rocha ao lado da escada (abaixo do degrau vizinho, a escada fica à vista)
                    float stairY = Mathf.Lerp(RunAStartY, LandingY, Mathf.Clamp01((CellMinX(gx) + T * 0.5f - RunAStartX) / (RunAEndX - RunAStartX)));
                    return gx >= 69 ? (gx == 69 ? 2.9f : 1.9f) : Mathf.Max(0.85f, stairY - 0.30f);
                }
            }
            return 4.5f;
        }

        private static bool IsWalkableHillCell(int gx, int gy)
        {
            if (KharDunCenarioAGridData.IsMeditationPlateauCell(gx, gy)) return true;
            foreach (var c in KharDunCenarioAGridData.MeditationStairCells) if (c.x == gx && c.y == gy) return true;
            return false;
        }

        private static float Hash(int x, int y)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        private static float ValueNoise(float x, float z)
        {
            int ix = Mathf.FloorToInt(x), iz = Mathf.FloorToInt(z);
            float fx = x - ix, fz = z - iz;
            fx = fx * fx * (3f - 2f * fx); fz = fz * fz * (3f - 2f * fz);
            float a = Hash(ix, iz), b = Hash(ix + 1, iz), c = Hash(ix, iz + 1), d = Hash(ix + 1, iz + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fz);
        }

        private static void BuildRockMassif(Transform parent, Material mat, Result res)
        {
            int gx0 = KharDunCenarioAGridData.MeditationHillMinX, gx1 = KharDunCenarioAGridData.MeditationHillMaxX;
            int gy0 = KharDunCenarioAGridData.MeditationHillMinY, gy1 = KharDunCenarioAGridData.MeditationHillMaxY;
            float x0 = CellMinX(gx0), x1 = CellMinX(gx1) + T;
            float z0 = CellMinZ(gy1), z1 = CellMinZ(gy0) + T;
            const float step = 0.4f;
            int nx = Mathf.CeilToInt((x1 - x0) / step) + 1, nz = Mathf.CeilToInt((z1 - z0) / step) + 1;

            var verts = new Vector3[nx * nz];
            var uvs = new Vector2[nx * nz];
            for (int iz = 0; iz < nz; iz++)
            for (int ix = 0; ix < nx; ix++)
            {
                float x = x0 + ix * step, z = z0 + iz * step;
                float y = MassifHeightAt(x, z);
                verts[iz * nx + ix] = new Vector3(x, y, z);
            }

            // UV "triplanar barato": topo pelo XZ, paredes ganham V pela altura
            for (int i = 0; i < verts.Length; i++)
            {
                var v = verts[i];
                uvs[i] = new Vector2((v.x + v.z * 0.35f) * 0.32f, (v.z - v.x * 0.35f) * 0.18f + v.y * 0.42f);
            }

            var tris = new List<int>((nx - 1) * (nz - 1) * 6);
            for (int iz = 0; iz < nz - 1; iz++)
            for (int ix = 0; ix < nx - 1; ix++)
            {
                int a = iz * nx + ix, b = a + 1, c = a + nx, d = c + 1;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }

            var mesh = new Mesh { name = "ValeriusHill_Massif" };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            var go = new GameObject("Hill_RockMassif");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            SetObstacleLayer(go);
            res.ColliderCount++;
        }

        /// <summary>Altura do topo da rocha. Nos tiles andáveis fica 6 cm abaixo do piso (a escada/platô cobrem).</summary>
        internal static float MassifHeightAt(float x, float z)
        {
            int hx0 = KharDunCenarioAGridData.MeditationHillMinX, hx1 = KharDunCenarioAGridData.MeditationHillMaxX;
            int hy0 = KharDunCenarioAGridData.MeditationHillMinY, hy1 = KharDunCenarioAGridData.MeditationHillMaxY;

            // Vértice em tile andável (ou na borda dele) = abaixo do piso: a parede de rocha sobe DENTRO do tile de rocha
            float walk = WalkSurfaceY(x, z);
            if (!float.IsNaN(walk)) return walk - 0.06f;
            if (IsNearWalkable(x, z, 0.02f)) return Mathf.Max(0.3f, NearestWalkY(x, z) - 0.06f);

            float inside = DistanceInsideRect(x, z);
            if (inside <= 0f) return 0.8f; // borda: encosta no chão vizinho (0,9 m) sem invadir tile andável

            int gx = Mathf.Clamp(Mathf.FloorToInt(x / T), hx0, hx1);
            int gy = Mathf.Clamp(KharDunCenarioAGridData.Height - 1 - Mathf.FloorToInt(z / T), hy0, hy1);
            float self = MassTargetHeight(gx, gy);

            // Interpola as alturas-alvo entre centros de célula de rocha (andável/fora = a própria célula), com ruído e estratos
            float fx = x / T - 0.5f, fz = (KharDunCenarioAGridData.Height - 1) - (z / T - 0.5f);
            int cx = Mathf.FloorToInt(fx), cy = Mathf.FloorToInt(fz);
            float tx = fx - cx, ty = fz - cy;
            float h00 = TargetOr(cx, cy, self), h10 = TargetOr(cx + 1, cy, self), h01 = TargetOr(cx, cy + 1, self), h11 = TargetOr(cx + 1, cy + 1, self);
            float h = Mathf.Lerp(Mathf.Lerp(h00, h10, tx), Mathf.Lerp(h01, h11, tx), ty);

            float n = ValueNoise(x * 0.9f, z * 0.9f) * 0.55f + ValueNoise(x * 2.3f + 17f, z * 2.3f) * 0.22f - 0.38f;
            h += n * Mathf.Clamp01(h / 2.5f);
            // Estratos de basalto (bancadas de ~45 cm)
            h += Mathf.Sin(h * 13.9f) * 0.06f;

            // Pé do paredão: sobe do chão vizinho até a altura cheia em 0,8 m para dentro do retângulo
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(inside / 0.8f));
            return Mathf.Lerp(0.8f, h, k);
        }

        private static float TargetOr(int gx, int gy, float self)
        {
            int hx0 = KharDunCenarioAGridData.MeditationHillMinX, hx1 = KharDunCenarioAGridData.MeditationHillMaxX;
            int hy0 = KharDunCenarioAGridData.MeditationHillMinY, hy1 = KharDunCenarioAGridData.MeditationHillMaxY;
            if (gx < hx0 || gx > hx1 || gy < hy0 || gy > hy1) return self;
            if (IsWalkableHillCell(gx, gy)) return self;
            return MassTargetHeight(gx, gy);
        }

        private static float DistanceInsideRect(float x, float z)
        {
            float x0 = CellMinX(KharDunCenarioAGridData.MeditationHillMinX), x1 = CellMinX(KharDunCenarioAGridData.MeditationHillMaxX) + T;
            float z0 = CellMinZ(KharDunCenarioAGridData.MeditationHillMaxY), z1 = CellMinZ(KharDunCenarioAGridData.MeditationHillMinY) + T;
            return Mathf.Min(Mathf.Min(x - x0, x1 - x), Mathf.Min(z - z0, z1 - z));
        }

        private static bool IsNearWalkable(float x, float z, float pad)
        {
            return !float.IsNaN(WalkSurfaceY(x - pad, z)) || !float.IsNaN(WalkSurfaceY(x + pad, z)) ||
                   !float.IsNaN(WalkSurfaceY(x, z - pad)) || !float.IsNaN(WalkSurfaceY(x, z + pad));
        }

        private static float NearestWalkY(float x, float z)
        {
            float best = float.NaN;
            for (int i = 0; i < 4; i++)
            {
                float dx = i == 0 ? -0.03f : i == 1 ? 0.03f : 0f;
                float dz = i == 2 ? -0.03f : i == 3 ? 0.03f : 0f;
                float y = WalkSurfaceY(x + dx, z + dz);
                if (!float.IsNaN(y) && (float.IsNaN(best) || y > best)) best = y;
            }
            return float.IsNaN(best) ? 0.5f : best;
        }

        // ------------------------------------------------------------------ escada + platô (visual)
        private static void BuildStairsAndPlateau(Transform parent, Material floorMat, Material stairMat, Result res)
        {
            var b = new MeshBuilder();
            // Trecho A: 16 degraus de 0,169 m (8 m), largura do tile
            int stepsA = 16;
            float runA = RunAEndX - RunAStartX;
            for (int i = 0; i < stepsA; i++)
            {
                float xa = RunAStartX + runA * i / stepsA, xb = RunAStartX + runA * (i + 1) / stepsA;
                float top = RunAStartY + (LandingY - RunAStartY) * (i + 1) / stepsA;
                b.AddBox(new Vector3(xa, -0.3f, RowAMinZ + 0.02f), new Vector3(xb + 0.04f, top, RowAMaxZ - 0.02f), bevelTop: 0.03f);
            }
            // Patamar
            b.AddBox(new Vector3(RunBMinX, -0.3f, RowAMinZ + 0.02f), new Vector3(RunBMaxX - 0.02f, LandingY, RowAMaxZ + 0.02f), bevelTop: 0.03f);
            // Trecho B: 5 degraus de 0,18 m
            int stepsB = 5;
            float runB = RunBEndZ - RunBStartZ;
            for (int i = 0; i < stepsB; i++)
            {
                float za = RunBStartZ + runB * i / stepsB, zb = RunBStartZ + runB * (i + 1) / stepsB;
                float top = LandingY + (PlateauY - LandingY) * (i + 1) / stepsB;
                b.AddBox(new Vector3(RunBMinX + 0.02f, -0.3f, za), new Vector3(RunBMaxX - 0.02f, top, zb + 0.04f), bevelTop: 0.03f);
            }
            var stairs = b.ToGameObject("Hill_Stairway_Stone", parent, stairMat);
            stairs.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

            // Platô: laje de pedra com borda levemente irregular (o maciço cobre as laterais)
            var p = new MeshBuilder();
            float px0 = CellMinX(KharDunCenarioAGridData.MeditationPlateauMinX), px1 = CellMinX(KharDunCenarioAGridData.MeditationPlateauMaxX) + T;
            float pz0 = CellMinZ(KharDunCenarioAGridData.MeditationPlateauMaxY), pz1 = CellMinZ(KharDunCenarioAGridData.MeditationPlateauMinY) + T;
            p.AddBox(new Vector3(px0, PlateauY - 0.5f, pz0), new Vector3(px1, PlateauY, pz1), bevelTop: 0.05f);
            // Disco de meditação: pedra lisa e redonda sob o mestre (1,9 m, 6 cm)
            Vector3 seat = CellCenter(66, 27, PlateauY);
            p.AddDisc(seat, 0.95f, 0.06f, 28);
            p.ToGameObject("Hill_Plateau_Slab", parent, floorMat);
        }

        // ------------------------------------------------------------------ chão andável (colisão)
        private static void BuildWalkableCollider(Transform parent, Result res)
        {
            var b = new MeshBuilder();
            // Trecho A (rampa contínua)
            b.AddQuad(new Vector3(RunAStartX - 0.01f, RunAStartY, RowAMinZ), new Vector3(RunAStartX - 0.01f, RunAStartY, RowAMaxZ),
                      new Vector3(RunAEndX, LandingY, RowAMaxZ), new Vector3(RunAEndX, LandingY, RowAMinZ));
            // Patamar
            b.AddQuad(new Vector3(RunBMinX, LandingY, RowAMinZ), new Vector3(RunBMinX, LandingY, RowAMaxZ),
                      new Vector3(RunBMaxX, LandingY, RowAMaxZ), new Vector3(RunBMaxX, LandingY, RowAMinZ));
            // Trecho B
            b.AddQuad(new Vector3(RunBMinX, LandingY, RunBStartZ), new Vector3(RunBMinX, PlateauY, RunBEndZ),
                      new Vector3(RunBMaxX, PlateauY, RunBEndZ), new Vector3(RunBMaxX, LandingY, RunBStartZ));
            // Platô
            float px0 = CellMinX(KharDunCenarioAGridData.MeditationPlateauMinX), px1 = CellMinX(KharDunCenarioAGridData.MeditationPlateauMaxX) + T;
            float pz0 = CellMinZ(KharDunCenarioAGridData.MeditationPlateauMaxY), pz1 = CellMinZ(KharDunCenarioAGridData.MeditationPlateauMinY) + T;
            b.AddQuad(new Vector3(px0, PlateauY, pz0), new Vector3(px0, PlateauY, pz1), new Vector3(px1, PlateauY, pz1), new Vector3(px1, PlateauY, pz0));

            var mesh = b.ToMesh("ValeriusHill_WalkSurface");
            var go = new GameObject("Hill_WalkSurface_Collider");
            go.transform.SetParent(parent, false);
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            res.ColliderCount++;
        }

        // ------------------------------------------------------------------ kitbash
        private struct PropPlacement
        {
            public string Name; public float X, Z, Yaw, Height, Footprint, Sink, TiltX, TiltZ; public bool Collide;
            public Color? Emission; public float Darken;
            public PropPlacement(string n, float x, float z, float yaw, float h, float footprint, float sink = 0.3f, bool collide = true,
                float tiltX = 0f, float tiltZ = 0f, Color? emission = null, float darken = 1f)
            { Name = n; X = x; Z = z; Yaw = yaw; Height = h; Footprint = footprint; Sink = sink; Collide = collide; TiltX = tiltX; TiltZ = tiltZ; Emission = emission; Darken = darken; }
        }

        internal static readonly string[] KitbashAssetNames =
        {
            "prop_basalt_columns", "prop_rock_cluster", "prop_sword_rock_a", "prop_sword_rock_b", "prop_crystal_cluster"
        };

        /// <summary>
        /// Casca do morro = colunas de basalto (o "bolo" de prismas sobe em degraus, lê como butte vulcânico de Khar-Dûn),
        /// uma por tile de rocha, com pegada ≤ 1,45 m para nunca invadir a escada/platô. Alturas = topo da coluna.
        /// </summary>
        private static IEnumerable<PropPlacement> Placements()
        {
            Color cyan = new Color(0.24f, 0.88f, 1.0f) * 1.1f;
            const float fp = 1.42f;
            // (gx, gy, topo em metros, yaw)
            var shell = new (int gx, int gy, float top, float yaw)[]
            {
                // Norte (fundo, mais alto): 6–7,4 m
                (64, 25, 6.9f, 0f), (65, 25, 7.4f, 95f), (66, 25, 6.4f, 180f), (67, 25, 5.8f, 265f), (68, 25, 6.2f, 10f), (69, 25, 6.8f, 100f), (70, 25, 5.6f, 190f),
                // Oeste
                (64, 26, 6.3f, 275f), (64, 27, 5.7f, 5f), (64, 28, 5.2f, 85f), (64, 29, 4.9f, 170f),
                // Leste (desce para o sudeste, onde está a câmera)
                (69, 26, 5.6f, 260f), (70, 26, 6.0f, 350f), (69, 27, 5.1f, 80f), (70, 27, 5.3f, 175f), (69, 28, 4.9f, 265f), (70, 28, 4.5f, 0f),
                (69, 29, 4.4f, 90f), (70, 29, 3.6f, 185f), (69, 30, 4.0f, 270f), (70, 30, 2.9f, 15f), (69, 31, 3.0f, 95f), (70, 31, 2.1f, 180f),
                // Face sul do platô, entre a escada e o topo: borda a ~4,7 m
                (65, 29, 4.75f, 0f), (66, 29, 4.7f, 90f), (67, 29, 4.8f, 180f),
            };
            foreach (var c in shell)
            {
                Vector3 p = CellCenter(c.gx, c.gy, 0f);
                bool nearWalk = c.gy >= 29 || (c.gx >= 64 && c.gx <= 69 && c.gy >= 26 && c.gy <= 28 && (c.gx == 64 || c.gx == 69));
                yield return new PropPlacement("prop_basalt_columns", p.x, p.z, c.yaw + ((c.gx * 7 + c.gy * 3) % 9 - 4), c.top, nearWalk ? fp : 1.85f, 0f, true, 0f, 0f, null, 0.85f);
            }
            // Mureta sul (linha 31): colunas baixas abaixo do degrau vizinho, a escada fica à vista
            for (int gx = 64; gx <= 68; gx++)
            {
                Vector3 p = CellCenter(gx, 31, 0f);
                float stairY = WalkSurfaceY(p.x, CellMinZ(30) + T * 0.5f);
                yield return new PropPlacement("prop_basalt_columns", p.x, p.z, gx * 47f, Mathf.Max(1.1f, stairY - 0.15f), fp, 0f, true, 0f, 0f, null, 0.85f);
            }
            // Espadas partidas cravadas na rocha (lore: "campo de espadas partidas"): no topo das colunas atrás do mestre e na subida
            yield return new PropPlacement("prop_sword_rock_a", CellCenter(65, 25, 0f).x, CellCenter(65, 25, 0f).z, 30f, 1.7f, 1.3f, 0.35f, false, -6f, 5f, null, 0.8f);
            yield return new PropPlacement("prop_sword_rock_b", CellCenter(68, 25, 0f).x, CellCenter(68, 25, 0f).z, -35f, 1.5f, 1.3f, 0.35f, false, -5f, -6f, null, 0.8f);
            yield return new PropPlacement("prop_sword_rock_a", CellCenter(66, 31, 0f).x, CellCenter(66, 31, 0f).z, 110f, 1.2f, 1.1f, 0.3f, false, 8f, 0f, null, 0.8f);
            yield return new PropPlacement("prop_sword_rock_b", CellCenter(70, 30, 0f).x, CellCenter(70, 30, 0f).z, 200f, 1.2f, 1.2f, 0.3f, false, 0f, 6f, null, 0.8f);
            // Cristais ciano no pé (ecoam os veios do chão) — brilho leve
            yield return new PropPlacement("prop_crystal_cluster", CellCenter(70, 31, 0f).x + 0.2f, CellCenter(70, 31, 0f).z - 0.3f, 20f, 1.1f, 1.3f, 0.2f, false, 0f, 0f, cyan);
            yield return new PropPlacement("prop_crystal_cluster", CellCenter(64, 31, 0f).x - 0.2f, CellCenter(64, 31, 0f).z - 0.2f, 140f, 0.9f, 1.1f, 0.2f, false, 0f, 0f, cyan);
        }

        private static void KitbashProps(Transform parent, Result res)
        {
            var group = new GameObject("Hill_Kitbash");
            group.transform.SetParent(parent, false);
            foreach (var p in Placements())
            {
                var go = SpawnProp(p.Name, group.transform);
                if (go == null) continue;
                // Colunas nascem no chão; props de topo (espadas) nascem na altura da rocha local
                bool onTop = !p.Name.StartsWith("prop_basalt_columns", StringComparison.Ordinal);
                float baseY = onTop ? MassifHeightAt(p.X, p.Z) : 0.45f;
                if (onTop && p.Name.StartsWith("prop_sword_rock", StringComparison.Ordinal)) baseY = Mathf.Max(baseY, ColumnTopAt(p.X, p.Z));
                float height = onTop ? p.Height : p.Height - 0.45f;
                if (!onTop)
                {
                    // Coluna: topo só um pouco acima do maciço (coroa facetada), nunca "estaca" solta
                    float core = MassifHeightAt(p.X, p.Z);
                    float jitter = ((Mathf.FloorToInt(p.X * 3.1f) * 13 + Mathf.FloorToInt(p.Z * 2.7f) * 7) % 5) * 0.07f;
                    height = Mathf.Max(0.8f, Mathf.Min(p.Height, core + 0.18f + jitter) - 0.45f);
                }
                FitAndPlace(go, new Vector3(p.X, baseY - p.Sink, p.Z), p.Yaw, height + p.Sink, p.Footprint, p.TiltX, p.TiltZ);
                if (p.Emission.HasValue) ApplyEmission(go, p.Emission.Value);
                if (p.Darken < 0.999f) Darken(go, p.Darken);
                if (p.Collide && AddPropCollider(go, p.Name)) res.ColliderCount++;
                res.PropCount++;
            }
        }

        private static float ColumnTopAt(float x, float z)
        {
            int gx = Mathf.FloorToInt(x / T);
            int gy = KharDunCenarioAGridData.Height - 1 - Mathf.FloorToInt(z / T);
            foreach (var p in Placements())
            {
                if (!p.Name.StartsWith("prop_basalt_columns", StringComparison.Ordinal)) continue;
                if (Mathf.FloorToInt(p.X / T) == gx && KharDunCenarioAGridData.Height - 1 - Mathf.FloorToInt(p.Z / T) == gy) return Mathf.Min(p.Height, MassifHeightAt(p.X, p.Z) + 0.18f) - 0.1f;
            }
            return 0f;
        }

        private static void Darken(GameObject go, float k)
        {
            var block = new MaterialPropertyBlock();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.GetPropertyBlock(block);
                var m = r.sharedMaterial;
                Color c = m != null && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                block.SetColor("_BaseColor", new Color(c.r * k * 0.92f, c.g * k * 0.9f, c.b * k, c.a));
                r.SetPropertyBlock(block);
            }
        }

        private static GameObject SpawnProp(string assetName, Transform parent)
        {
            // 1º: clona uma instância já vestida da cena (material + LOD certos); 2º: Resources + texturas de Khar-Dûn
            GameObject template = null;
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (t == null || t.parent == null) continue;
                if (!t.name.StartsWith(assetName, StringComparison.Ordinal)) continue;
                if (t.GetComponentInChildren<Renderer>() == null) continue;
                if (t.GetComponentInParent<Animator>() != null) continue;
                if (t.root.name == RootName) continue;
                template = t.gameObject;
                break;
            }
            GameObject go;
            if (template != null)
            {
                go = UnityEngine.Object.Instantiate(template, parent);
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            }
            else
            {
                var prefab = Resources.Load<GameObject>($"Models/KharDun/{assetName}");
                if (prefab == null) return null;
                go = UnityEngine.Object.Instantiate(prefab, parent);
                KharDunMonsterVisuals.ApplyKharDunMonsterTexturesIfUntextured(go, $"Models/KharDun/{assetName}");
            }
            go.name = assetName + "_hill";
            go.SetActive(true);
            go.transform.localScale = Vector3.one;
            go.transform.rotation = Quaternion.identity;
            return go;
        }

        private static void FitAndPlace(GameObject go, Vector3 basePos, float yaw, float targetHeight, float footprint, float tiltX, float tiltZ)
        {
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            Bounds bb = RenderBounds(go);
            float h = Mathf.Max(0.01f, bb.size.y);
            float k = targetHeight / h;
            float kxz = footprint / Mathf.Max(0.01f, Mathf.Max(bb.size.x, bb.size.z));
            go.transform.localScale = new Vector3(kxz, k, kxz);
            go.transform.rotation = Quaternion.Euler(tiltX, yaw, tiltZ);
            bb = RenderBounds(go);
            Vector3 offset = new Vector3(basePos.x - bb.center.x, basePos.y - bb.min.y, basePos.z - bb.center.z);
            go.transform.position += offset;
        }

        private static Bounds RenderBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            // MeshFilter + transform (bounds de Renderer só atualizam no próximo frame em edit mode)
            bool any = false;
            Bounds b = default;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                var m = mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var w = m.MultiplyPoint3x4(corner);
                    if (!any) { b = new Bounds(w, Vector3.zero); any = true; } else b.Encapsulate(w);
                }
            }
            if (!any) { b = rs[0].bounds; for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds); }
            return b;
        }

        private static void ApplyEmission(GameObject go, Color c)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.materials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].HasProperty("_EmissionColor")) continue;
                    mats[i].EnableKeyword("_EMISSION");
                    mats[i].SetColor("_EmissionColor", c);
                }
                r.materials = mats;
            }
        }

        /// <summary>Collider do prop: malha *_col (Resources/Models/KharDun/Collision) se existir; senão Box do bounds (88%).</summary>
        internal static bool AddPropCollider(GameObject go, string assetName)
        {
            if (go == null) return false;
            SetObstacleLayer(go);
            Mesh colMesh = LoadCollisionMesh(assetName);
            if (colMesh != null)
            {
                // A _col tem a mesma escala/eixo do visual: aplica no nó da primeira MeshFilter
                var mf = go.GetComponentInChildren<MeshFilter>(true);
                var host = mf != null ? mf.gameObject : go;
                var mc = host.AddComponent<MeshCollider>();
                mc.sharedMesh = colMesh;
                return true;
            }
            Bounds wb = RenderBounds(go);
            var box = go.AddComponent<BoxCollider>();
            Vector3 lossy = go.transform.lossyScale;
            box.center = go.transform.InverseTransformPoint(wb.center);
            Vector3 sizeLocal = Quaternion.Inverse(go.transform.rotation) * wb.size;
            box.size = new Vector3(Mathf.Abs(sizeLocal.x) / Mathf.Max(0.0001f, lossy.x), Mathf.Abs(sizeLocal.y) / Mathf.Max(0.0001f, lossy.y), Mathf.Abs(sizeLocal.z) / Mathf.Max(0.0001f, lossy.z)) * 0.88f;
            return true;
        }

        internal static Mesh LoadCollisionMesh(string assetName)
        {
            var colGo = Resources.Load<GameObject>($"Models/KharDun/Collision/{assetName}_col");
            if (colGo != null)
            {
                var mf = colGo.GetComponentInChildren<MeshFilter>(true);
                if (mf != null && mf.sharedMesh != null) return mf.sharedMesh;
            }
            return Resources.Load<Mesh>($"Models/KharDun/Collision/{assetName}_col");
        }

        private static void SetObstacleLayer(GameObject go)
        {
            int layer = LayerMask.NameToLayer(ObstacleLayerName);
            if (layer < 0) return;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        /// <summary>Espadas/luz que o dresser deixou no chão do antigo ponto ficam dentro da rocha: some com elas.</summary>
        private static void RetireOldSpotProps()
        {
            Vector3 c = CellCenter(66, 27, 0f);
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (t == null || t.root.name == RootName) continue;
                string n = t.name;
                bool candidate = n.StartsWith("prop_sword_rock", StringComparison.Ordinal) || n == "Light_ValeriusKorr_Spot";
                if (!candidate) continue;
                Vector3 p = t.position;
                if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(c.x, c.z)) > 4.5f) continue;
                if (p.y > 2.5f && n != "Light_ValeriusKorr_Spot") continue;
                t.gameObject.SetActive(false);
            }
        }

        // ------------------------------------------------------------------ luz e partículas
        private static void BuildLightsAndMotes(Transform parent)
        {
            Vector3 seat = CellCenter(66, 27, PlateauY);

            // Recorte âmbar nas costas (noroeste, câmera vem do sudeste): contorno quente no capuz e na capa
            var rim = new GameObject("Light_ValeriusHill_Rim").AddComponent<Light>();
            rim.transform.SetParent(parent, false);
            rim.type = LightType.Point;
            rim.color = new Color(1.0f, 0.70f, 0.40f);
            rim.intensity = 7.5f;
            rim.range = 5.5f;
            rim.shadows = LightShadows.None;
            rim.transform.position = seat + new Vector3(-1.2f, 2.4f, 1.6f);

            // Preenchimento frio e fraco pela frente (lua)
            var fill = new GameObject("Light_ValeriusHill_Fill").AddComponent<Light>();
            fill.transform.SetParent(parent, false);
            fill.type = LightType.Point;
            fill.color = new Color(0.55f, 0.70f, 1.0f);
            fill.intensity = 2.2f;
            fill.range = 6.5f;
            fill.shadows = LightShadows.None;
            fill.transform.position = seat + new Vector3(2.2f, 2.0f, -2.0f);

            // Brilho do disco (aura muito sutil no chão do platô)
            var aura = new GameObject("Light_ValeriusHill_Aura").AddComponent<Light>();
            aura.transform.SetParent(parent, false);
            aura.type = LightType.Point;
            aura.color = new Color(1.0f, 0.80f, 0.50f);
            aura.intensity = 1.6f;
            aura.range = 2.6f;
            aura.shadows = LightShadows.None;
            aura.transform.position = seat + new Vector3(0f, 0.35f, 0f);

            // Ciano no pé do morro, ecoando os veios do chão
            var cyan = new GameObject("Light_ValeriusHill_BaseCyan").AddComponent<Light>();
            cyan.transform.SetParent(parent, false);
            cyan.type = LightType.Point;
            cyan.color = new Color(0.28f, 0.88f, 1.0f);
            cyan.intensity = 3.0f;
            cyan.range = 6f;
            cyan.shadows = LightShadows.None;
            cyan.transform.position = new Vector3(112.4f, 1.8f, 20.6f);

            BuildMotes(parent, seat);
        }

        private static void BuildMotes(Transform parent, Vector3 seat)
        {
            var go = new GameObject("VFX_ValeriusHill_Motes");
            go.transform.SetParent(parent, false);
            go.transform.position = seat + Vector3.up * 0.25f;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.duration = 6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.10f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.075f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.78f, 0.42f, 0.75f), new Color(1f, 0.90f, 0.62f, 0.45f));
            main.maxParticles = 40;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.012f;
            var em = ps.emission;
            em.rateOverTime = 4.5f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.6f;
            shape.rotation = new Vector3(90f, 0f, 0f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.08f;
            noise.frequency = 0.35f;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            var template = Resources.Load<Material>(SkillWorldVfx.AdditiveTemplateResource);
            Material m = template != null ? new Material(template) : new Material(SkillWorldVfx.AdditiveParticleShader());
            m.name = "ValeriusHill_Motes";
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            psr.sharedMaterial = m;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            if (Application.isPlaying) ps.Play();
        }

        // ------------------------------------------------------------------ malha simples
        private sealed class MeshBuilder
        {
            private readonly List<Vector3> _v = new List<Vector3>();
            private readonly List<Vector3> _n = new List<Vector3>();
            private readonly List<Vector2> _uv = new List<Vector2>();
            private readonly List<int> _t = new List<int>();

            public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = _v.Count;
                Vector3 n = Vector3.Cross(b - a, d - a).normalized;
                if (n.y < 0f && Mathf.Abs(n.y) > 0.5f) n = -n;
                foreach (var p in new[] { a, b, c, d })
                {
                    _v.Add(p);
                    _n.Add(n);
                    // UV mundial (o tiling da pedra emenda entre peças)
                    Vector2 uv = Mathf.Abs(n.y) > 0.5f ? new Vector2(p.x, p.z) : (Mathf.Abs(n.x) > Mathf.Abs(n.z) ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y));
                    _uv.Add(uv * 0.42f);
                }
                // normal para cima ou para fora: ordem a,b,c,d no sentido horário visto da normal
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
                _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
            }

            /// <summary>Caixa alinhada (min, max). Topo com chanfro pequeno nas bordas.</summary>
            public void AddBox(Vector3 min, Vector3 max, float bevelTop)
            {
                float bv = Mathf.Min(bevelTop, (max.x - min.x) * 0.3f, (max.z - min.z) * 0.3f);
                Vector3 t0 = new Vector3(min.x + bv, max.y, min.z + bv), t1 = new Vector3(min.x + bv, max.y, max.z - bv),
                        t2 = new Vector3(max.x - bv, max.y, max.z - bv), t3 = new Vector3(max.x - bv, max.y, min.z + bv);
                float yb = max.y - bv;
                Vector3 e0 = new Vector3(min.x, yb, min.z), e1 = new Vector3(min.x, yb, max.z), e2 = new Vector3(max.x, yb, max.z), e3 = new Vector3(max.x, yb, min.z);
                Vector3 b0 = new Vector3(min.x, min.y, min.z), b1 = new Vector3(min.x, min.y, max.z), b2 = new Vector3(max.x, min.y, max.z), b3 = new Vector3(max.x, min.y, min.z);
                AddQuad(t0, t1, t2, t3);                // topo
                AddQuadOut(e0, t0, t3, e3, Vector3.back); AddQuadOut(e3, t3, t2, e2, Vector3.right);
                AddQuadOut(e2, t2, t1, e1, Vector3.forward); AddQuadOut(e1, t1, t0, e0, Vector3.left);
                AddQuadOut(b0, e0, e3, b3, Vector3.back); AddQuadOut(b3, e3, e2, b2, Vector3.right);
                AddQuadOut(b2, e2, e1, b1, Vector3.forward); AddQuadOut(b1, e1, e0, b0, Vector3.left);
            }

            private void AddQuadOut(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
            {
                Vector3 n = Vector3.Cross(b - a, d - a);
                if (Vector3.Dot(n, outward) < 0f) { AddQuadRaw(a, d, c, b); }
                else AddQuadRaw(a, b, c, d);
            }

            private void AddQuadRaw(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = _v.Count;
                Vector3 n = Vector3.Cross(b - a, d - a).normalized;
                foreach (var p in new[] { a, b, c, d })
                {
                    _v.Add(p);
                    _n.Add(n);
                    Vector2 uv = Mathf.Abs(n.y) > 0.5f ? new Vector2(p.x, p.z) : (Mathf.Abs(n.x) > Mathf.Abs(n.z) ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y));
                    _uv.Add(uv * 0.42f);
                }
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
                _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
            }

            public void AddDisc(Vector3 center, float radius, float height, int segs)
            {
                int c = _v.Count;
                Vector3 top = center + Vector3.up * height;
                _v.Add(top); _n.Add(Vector3.up); _uv.Add(new Vector2(top.x, top.z) * 0.42f);
                for (int i = 0; i <= segs; i++)
                {
                    float a = i * Mathf.PI * 2f / segs;
                    float r = radius * (0.96f + 0.04f * Mathf.Sin(a * 5f));
                    Vector3 p = top + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    _v.Add(p); _n.Add(Vector3.up); _uv.Add(new Vector2(p.x, p.z) * 0.42f);
                }
                for (int i = 0; i < segs; i++) { _t.Add(c); _t.Add(c + 2 + i); _t.Add(c + 1 + i); }
                // borda
                for (int i = 0; i < segs; i++)
                {
                    Vector3 p0 = _v[c + 1 + i], p1 = _v[c + 2 + i];
                    Vector3 q0 = p0 - Vector3.up * (height + 0.02f), q1 = p1 - Vector3.up * (height + 0.02f);
                    Vector3 mid = (p0 + p1) * 0.5f - center; mid.y = 0f;
                    AddQuadOut(q0, p0, p1, q1, mid.normalized);
                }
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(_v);
                m.SetNormals(_n);
                m.SetUVs(0, _uv);
                m.SetTriangles(_t, 0);
                m.RecalculateBounds();
                m.RecalculateTangents();
                return m;
            }

            public GameObject ToGameObject(string name, Transform parent, Material mat)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = ToMesh(name);
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                return go;
            }
        }
    }
}
