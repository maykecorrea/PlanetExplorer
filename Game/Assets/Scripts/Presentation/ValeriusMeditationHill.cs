using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Pico da Meditação de Valerius Korr (Cenário A de Khar-Dûn, área "Personagem Leste", ao sul da Entrada da Caverna).
    /// Montado em runtime em volta do NPC que já está na cena (nada muda no .unity):
    /// - Pico de rocha orgânico (heightfield com ruído "ridged", estratos e saia irregular) no material de penhasco da
    ///   Fase 1 (Mat_EnvF1_Cliff_A, shader GroundBiomeBlend: areia nas rampas e plataformas, ardósia nas faces).
    ///   Base larga encostada nas paredes leste/sul da clareira, afunilando até um platô natural a 6,3 m; o cume atrás
    ///   do Valerius chega a ~8,5 m com os blocos fissurados e estalagmites da Fase 1 (girados, escalados, sobrepostos).
    /// - Trilha sinuosa de lajes de pedra (cliff_ledge achatado e inclinado) pela face sul e depois pela face leste.
    /// - Chão andável = fita invisível (MeshCollider) que acompanha a trilha (rampa contínua, ~0,49 m por tile) e o platô;
    ///   o grid tem 1 degrau (0,45 m) por tile no mesmo traçado, então o A*/clique-para-mover sobe pelo grafo de sempre.
    /// - Luz de recorte âmbar nas costas, spot quente de cima, feixe de luz suave e poeira dourada: lugar sagrado.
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
        /// <summary>Escala do mapa A em relação à planta original de 1,6 m/tile (coordenadas fixas abaixo foram autoradas em 1,6 m).</summary>
        private const float K = T / 1.6f;
        private const float S = KharDunCenarioAGridData.HeightStepMeters;
        private const float GroundY = 2 * S;

        public static float PlateauY => KharDunCenarioAGridData.MeditationPlateauElevation * S;

        // Limites mundiais
        public static float CellMinX(int gx) => gx * T;
        public static float CellMinZ(int gy) => (KharDunCenarioAGridData.Height - 1 - gy) * T;
        public static Vector3 CellCenter(int gx, int gy, float y) => new Vector3(CellMinX(gx) + T * 0.5f, y, CellMinZ(gy) + T * 0.5f);

        private static int CellXOf(float x) => Mathf.FloorToInt(x / T);
        private static int CellYOf(float z) => KharDunCenarioAGridData.Height - 1 - Mathf.FloorToInt(z / T);

        // Área do maciço (mundo): retângulo do grid + sobra larga para sustentar a ponte/passagem lateral 3× mais larga
        private static float MassifX0 => CellMinX(KharDunCenarioAGridData.MeditationHillMinX);
        private static float MassifX1 => CellMinX(KharDunCenarioAGridData.MeditationHillMaxX) + T + 3.6f;
        private static float MassifZ0 => CellMinZ(KharDunCenarioAGridData.MeditationHillMaxY) - 3.6f;
        private static float MassifZ1 => CellMinZ(KharDunCenarioAGridData.MeditationHillMinY) + T;

        // Meia-largura do leito plano da passagem lateral (3× o antigo ~0,75 m -> ~5,7 m planos + transição)
        private const float WidePathFlatHalfWidth = 2.85f;
        private const float WidePathBlendWidth = 1.15f;
        private const float WidePathShoulderStart = 3.05f;

        // Cume a noroeste do platô (atrás do Valerius, visto da câmera tática sudeste)
        private static readonly Vector2 Summit = new Vector2(105.4f * K, 30.4f * K);
        private const float SummitY = 8.2f;

        public sealed class Result
        {
            public GameObject Root;
            public Transform Mentor;
            /// <summary>Legado (lótus). Desde 29/11 ele fica ajoelhado: ver <see cref="Kneel"/>.</summary>
            public MeditationPoseDriver Pose;
            /// <summary>Pose de chegada: ajoelhado no monte de pedras com a espada de lava nas mãos.</summary>
            public KneelingBladePoseDriver Kneel;
            /// <summary>Altura (Y) do topo do monte de pedras onde ele ajoelha.</summary>
            public float KneelStoneY;
            public Vector3 MentorSeatPoint;
            public int PropCount;
            public int ColliderCount;
        }

        // ------------------------------------------------------------------ trilha (linha central)
        private static Vector2[] _pathPts;
        private static float[] _pathLen;
        private static float _pathTotal;

        /// <summary>
        /// Linha central da passagem lateral alargada (centrada na faixa dupla de 2 tiles = 6,4 m):
        /// corre na divisa entre y=32 e y=33 no trecho sul, faz curva ampla na quina sudeste (x=69..70, y=32..33),
        /// sobe pela divisa entre x=69 e x=70 na face leste e entra no platô por (68..69, 28).
        /// </summary>
        private static void EnsurePath()
        {
            if (_pathPts != null) return;
            float southCenterZ = CellMinZ(32);                  // divisa exata entre y=32 e y=33
            float eastCenterX = CellMinX(69) + T * 0.85f;       // centrado na faixa dupla x=69..70
            float entryRowZ = CellCenter(68, 29, 0f).z;         // linha y=29 de entrada ao platô
            float entryColX = CellCenter(68, 29, 0f).x;
            float plateauEntryZ = CellMinZ(28);                 // borda sul do platô (y=28)

            var pts = new List<Vector2>
            {
                new Vector2(CellMinX(63), southCenterZ),
                new Vector2(eastCenterX, southCenterZ),
                new Vector2(eastCenterX, entryRowZ),
                new Vector2(entryColX, entryRowZ),
                new Vector2(entryColX, plateauEntryZ)
            };
            _pathPts = pts.ToArray();
            _pathLen = new float[_pathPts.Length];
            for (int i = 1; i < _pathPts.Length; i++) _pathLen[i] = _pathLen[i - 1] + Vector2.Distance(_pathPts[i - 1], _pathPts[i]);
            _pathTotal = _pathLen[_pathLen.Length - 1];
        }

        // Traçado VISUAL da trilha: a linha das células arredondada (Chaikin) e com um leve serpentear lateral.
        // O piso andável continua na faixa das células; isto só decide onde ficam as lajes e o leito esculpido.
        private static Vector2[] _visPts;
        private static float[] _visLen;

        private static void EnsureVisualPath()
        {
            if (_visPts != null) return;
            EnsurePath();
            var pts = new List<Vector2>(_pathPts);
            for (int it = 0; it < 3; it++)
            {
                var q = new List<Vector2> { pts[0] };
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    q.Add(Vector2.Lerp(pts[i], pts[i + 1], 0.25f));
                    q.Add(Vector2.Lerp(pts[i], pts[i + 1], 0.75f));
                }
                q.Add(pts[pts.Count - 1]);
                pts = q;
            }
            // reamostra a cada 0,2 m e aplica o serpentear (zero nas pontas)
            var lens = new List<float> { 0f };
            for (int i = 1; i < pts.Count; i++) lens.Add(lens[i - 1] + Vector2.Distance(pts[i - 1], pts[i]));
            float total = lens[lens.Count - 1];
            var outPts = new List<Vector2>();
            int seg = 1;
            for (float sl = 0f; sl <= total + 1e-3f; sl += 0.2f)
            {
                while (seg < pts.Count - 1 && lens[seg] < sl) seg++;
                float t = Mathf.Clamp01((sl - lens[seg - 1]) / Mathf.Max(1e-4f, lens[seg] - lens[seg - 1]));
                Vector2 c = Vector2.Lerp(pts[seg - 1], pts[seg], t);
                Vector2 dir = (pts[seg] - pts[seg - 1]).normalized;
                Vector2 side = new Vector2(-dir.y, dir.x);
                float taper = Mathf.Clamp01(sl / 1.2f) * Mathf.Clamp01((total - sl) / 1.6f);
                float lat = (0.2f * Mathf.Sin(sl * 0.62f + 0.4f) + 0.07f * Mathf.Sin(sl * 1.55f + 2.1f)) * taper;
                outPts.Add(c + side * lat);
            }
            _visPts = outPts.ToArray();
            _visLen = new float[_visPts.Length];
            for (int i = 1; i < _visPts.Length; i++) _visLen[i] = _visLen[i - 1] + Vector2.Distance(_visPts[i - 1], _visPts[i]);
        }

        private static float DistToVisualPath(Vector2 p)
        {
            EnsureVisualPath();
            float best = float.MaxValue;
            for (int i = 1; i < _visPts.Length; i++) best = Mathf.Min(best, DistToSegment(p, _visPts[i - 1], _visPts[i]));
            return best;
        }

        private static Vector2 VisualPointAt(float sl, out Vector2 dir)
        {
            EnsureVisualPath();
            int i = 1;
            while (i < _visPts.Length - 1 && _visLen[i] < sl) i++;
            dir = (_visPts[i] - _visPts[i - 1]).normalized;
            float t = Mathf.Clamp01((sl - _visLen[i - 1]) / Mathf.Max(1e-4f, _visLen[i] - _visLen[i - 1]));
            return Vector2.Lerp(_visPts[i - 1], _visPts[i], t);
        }

        private static float PathHeightAtLength(float u) => Mathf.Lerp(GroundY, PlateauY, Mathf.Clamp01(u / _pathTotal));

        /// <summary>Projeção na linha central: distância lateral, comprimento percorrido e direção do trecho.</summary>
        private static float ProjectOnPath(Vector2 p, out float u, out Vector2 dir)
        {
            EnsurePath();
            float best = float.MaxValue; u = 0f; dir = Vector2.right;
            for (int i = 1; i < _pathPts.Length; i++)
            {
                Vector2 a = _pathPts[i - 1], b = _pathPts[i], ab = b - a;
                float L = ab.magnitude;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / (L * L));
                float d = Vector2.Distance(p, a + ab * t);
                if (d < best - 1e-5f) { best = d; u = _pathLen[i - 1] + t * L; dir = ab / L; }
            }
            return best;
        }

        private static bool IsPathCell(int gx, int gy)
            => KharDunCenarioAGridData.IsMeditationStairCell(gx, gy);

        // Cantos inteiros (ix, iy) da malha de elevação contínua em degraus (2.0 = GroundY .. 14.0 = PlateauY).
        // Interpolação bilinear nos 4 cantos garante continuidade C0 exata (0,000 m de degrau entre tiles),
        // elimina os saltos de Voronoi de ~1,0 m em (69,30)/(68,32) que faziam SampleGroundY rejeitar o piso
        // e afundar o herói no chão, e mantém todo ponto da rampa dentro de [-0,67m..+0,52m] do gridY.
        private static Dictionary<(int ix, int iy), float> _rampCornerSteps;

        private static Dictionary<(int ix, int iy), float> EnsureRampCornerSteps()
        {
            if (_rampCornerSteps != null) return _rampCornerSteps;
            var c = new Dictionary<(int ix, int iy), float>(64);
            foreach (var p in KharDunCenarioAGridData.MeditationPlateauCells)
            {
                c[(p.x, p.y)] = KharDunCenarioAGridData.MeditationPlateauElevation;
                c[(p.x + 1, p.y)] = KharDunCenarioAGridData.MeditationPlateauElevation;
                c[(p.x, p.y + 1)] = KharDunCenarioAGridData.MeditationPlateauElevation;
                c[(p.x + 1, p.y + 1)] = KharDunCenarioAGridData.MeditationPlateauElevation;
            }
            // Canto diagonal compartilhado entre platô (68,28, elev=14) e degrau (69,29, elev=12):
            // 13,15 degraus (5,92 m = +0,52 m sobre gridY=5,40 m, abaixo do teto de 0,60 m do SampleGroundY).
            c[(69, 29)] = 13.15f;
            c[(70, 28)] = 12.80f;
            c[(70, 29)] = 12.50f;
            c[(71, 29)] = 12.50f;
            c[(68, 30)] = 12.20f;
            c[(69, 30)] = 11.50f;
            c[(70, 30)] = 11.50f;
            c[(71, 30)] = 11.50f;
            c[(69, 31)] = 10.50f;
            c[(70, 31)] = 10.50f;
            c[(71, 31)] = 10.50f;

            float[] row32 = { 2.0f, 3.5f, 4.5f, 5.5f, 6.5f, 7.5f, 8.7f, 9.5f, 9.5f };
            float[] row33 = { 2.0f, 3.5f, 4.5f, 5.5f, 6.5f, 7.5f, 8.5f, 9.0f, 9.0f };
            for (int k = 0; k < row32.Length; k++)
            {
                int ix = 63 + k;
                c[(ix, 32)] = row32[k];
                c[(ix, 33)] = row33[k];
                c[(ix, 34)] = row33[k];
            }
            _rampCornerSteps = c;
            return c;
        }

        private static bool IsWalkableHillCell(int gx, int gy)
            => KharDunCenarioAGridData.IsMeditationPlateauCell(gx, gy) || IsPathCell(gx, gy);

        /// <summary>Altura do piso andável do pico em (x,z), ou NaN fora da trilha/platô.</summary>
        public static float WalkSurfaceY(float x, float z)
        {
            float cx = x / T;
            float cy = KharDunCenarioAGridData.Height - (z / T);
            int gx = Mathf.FloorToInt(cx);
            int gy = Mathf.FloorToInt(cy);
            if (!IsWalkableHillCell(gx, gy)) return float.NaN;

            float fx = Mathf.Clamp01(cx - gx);
            float fy = Mathf.Clamp01(cy - gy);

            // Em (68,28), mantém platô 100% plano (6,30 m) no centro e chanfra apenas o triângulo SE (fx+fy>1)
            // até o canto compartilhado (69,29)=13,15 para costura C0 exata com (68,29) e (69,28).
            if (gx == 68 && gy == 28)
            {
                float w = Mathf.Max(0f, fx + fy - 1f);
                return (KharDunCenarioAGridData.MeditationPlateauElevation - (KharDunCenarioAGridData.MeditationPlateauElevation - 13.15f) * w) * S;
            }

            if (KharDunCenarioAGridData.IsMeditationPlateauCell(gx, gy))
                return PlateauY;

            var corners = EnsureRampCornerSteps();
            if (!corners.TryGetValue((gx, gy), out float c00) ||
                !corners.TryGetValue((gx + 1, gy), out float c10) ||
                !corners.TryGetValue((gx, gy + 1), out float c01) ||
                !corners.TryGetValue((gx + 1, gy + 1), out float c11))
            {
                ProjectOnPath(new Vector2(x, z), out float u, out _);
                return PathHeightAtLength(u);
            }

            float top = Mathf.Lerp(c00, c10, fx);
            float bot = Mathf.Lerp(c01, c11, fx);
            return Mathf.Lerp(top, bot, fy) * S;
        }

        /// <summary>Normal geométrica exata da superfície andável em (x,z) para assentar lajes perfeitamente rentes ao piso.</summary>
        private static Vector3 SampleWalkSurfaceNormal(float x, float z, float yCenter)
        {
            const float eps = 0.35f;
            float yPosX = WalkSurfaceY(x + eps, z);
            float yNegX = WalkSurfaceY(x - eps, z);
            float yPosZ = WalkSurfaceY(x, z + eps);
            float yNegZ = WalkSurfaceY(x, z - eps);

            float dx = (!float.IsNaN(yPosX) && !float.IsNaN(yNegX)) ? (yPosX - yNegX) / (2f * eps)
                : (!float.IsNaN(yPosX) ? (yPosX - yCenter) / eps
                : (!float.IsNaN(yNegX) ? (yCenter - yNegX) / eps : 0f));

            float dz = (!float.IsNaN(yPosZ) && !float.IsNaN(yNegZ)) ? (yPosZ - yNegZ) / (2f * eps)
                : (!float.IsNaN(yPosZ) ? (yPosZ - yCenter) / eps
                : (!float.IsNaN(yNegZ) ? (yCenter - yNegZ) / eps : 0f));

            return new Vector3(-dx, 1f, -dz).normalized;
        }

        /// <summary>Distância e altura do ponto andável mais próximo (rampa ou platô) para esculpir a rocha sem saltos.</summary>
        private static float NearestWalkableHillPoint(Vector2 p, out float nearestY)
        {
            float bestDist = float.MaxValue;
            float bestY = GroundY;

            void ConsiderCell(int gx, int gy)
            {
                float x0 = CellMinX(gx), z0 = CellMinZ(gy);
                float qx = Mathf.Clamp(p.x, x0 + 0.002f, x0 + T - 0.002f);
                float qz = Mathf.Clamp(p.y, z0 + 0.002f, z0 + T - 0.002f);
                float d = Vector2.Distance(p, new Vector2(qx, qz));
                if (d < bestDist)
                {
                    bestDist = d;
                    float wy = WalkSurfaceY(qx, qz);
                    if (!float.IsNaN(wy)) bestY = wy;
                }
            }

            foreach (var c in KharDunCenarioAGridData.MeditationStairCells) ConsiderCell(c.x, c.y);
            foreach (var c in KharDunCenarioAGridData.MeditationStairShoulderCells) ConsiderCell(c.x, c.y);
            foreach (var c in KharDunCenarioAGridData.MeditationPlateauCells) ConsiderCell(c.x, c.y);
            nearestY = bestY;
            return bestDist;
        }

        /// <summary>Distância (m) até a célula andável mais próxima do pico (0 dentro). Usado para esculpir a rocha.</summary>
        private static float DistToCells(Vector2 p, bool plateau)
        {
            float best = float.MaxValue;
            if (plateau)
            {
                foreach (var c in KharDunCenarioAGridData.MeditationPlateauCells) best = Mathf.Min(best, DistToCell(p, c.x, c.y));
            }
            return best;
        }

        private static float DistToCell(Vector2 p, int gx, int gy)
        {
            float x0 = CellMinX(gx), z0 = CellMinZ(gy);
            float dx = Mathf.Max(0f, Mathf.Max(x0 - p.x, p.x - (x0 + T)));
            float dz = Mathf.Max(0f, Mathf.Max(z0 - p.y, p.y - (z0 + T)));
            return Mathf.Sqrt(dx * dx + dz * dz);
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
                    Kneel = mentorGo != null ? mentorGo.GetComponent<KneelingBladePoseDriver>() : null,
                    KneelStoneY = mentorGo != null && mentorGo.GetComponent<KneelingBladePoseDriver>() != null ? mentorGo.GetComponent<KneelingBladePoseDriver>().GroundY : PlateauY,
                    MentorSeatPoint = CellCenter(66, 27, PlateauY)
                };
            }

            var res = new Result();
            var root = new GameObject(RootName);
            if (parentHint != null) root.transform.SetParent(parentHint, false);
            root.isStatic = false;
            res.Root = root;

            EnsurePath();
            BuildRockMassif(root.transform, ResolveCliffMaterial(), res);
            BuildWalkableCollider(root.transform, res);
            BuildPathSlabs(root.transform, res);
            KitbashRocks(root.transform, res);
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
                // Pose de chegada do vídeo de introdução (29/11): ajoelhado no topo do monte de pedras, espada de lava
                // atravessada nas mãos. A meditação (lótus) antiga sai; o ValeriusKnightIntroDirector o levanta depois.
                var oldLotus = mentorGo.GetComponent<MeditationPoseDriver>();
                if (oldLotus != null) { oldLotus.Release(); UnityEngine.Object.DestroyImmediate(oldLotus); }
                float stoneY = BuildKneelingStoneHeap(root.transform, seat, res);
                var kneel = mentorGo.GetComponent<KneelingBladePoseDriver>() ?? mentorGo.AddComponent<KneelingBladePoseDriver>();
                kneel.Initialize(stoneY);
                res.Mentor = mt;
                res.Kneel = kneel;
            }
            return res;
        }

        // ------------------------------------------------------------------ monte de pedras (pose de chegada)
        public const string StoneHeapName = "ValeriusKneelStoneHeap";
        /// <summary>Altura máxima do monte acima do platô: abaixo do degrau do herói (0,6 m) — ele sobe, nunca vira parede.</summary>
        public const float StoneHeapMaxHeight = 0.42f;
        /// <summary>Topo do monte onde os joelhos apoiam, acima do platô.</summary>
        public const float KneelStoneTopAbovePlateau = 0.36f;

        /// <summary>
        /// Afloramento de basalto sob Valerius (igual ao vídeo): laje facetada de topo plano onde o joelho e o pé da frente
        /// apoiam, rochas encaixadas em volta e cascalho que mistura ao chão (<see cref="VolcanicOutcrop"/>). A laje tem
        /// colisor (o herói pisa por cima, como degrau: ≤ 0,42 m); o resto é visual. Depois, as 6 espadas cravadas em volta.
        /// Retorna o Y do topo onde o joelho apoia.
        /// </summary>
        private static float BuildKneelingStoneHeap(Transform parent, Vector3 seat, Result res)
        {
            Vector3 fw = Quaternion.Euler(0f, MentorYawDegrees, 0f) * Vector3.forward;
            var outcrop = VolcanicOutcrop.Build(parent, seat, fw, PlateauY, KneelStoneTopAbovePlateau, (x, z) => GroundUnder(x, z));
            if (outcrop.SlabCollider != null)
            {
                SetObstacleLayer(outcrop.SlabCollider.gameObject);
                res.ColliderCount++;
            }
            res.PropCount += outcrop.Rocks.Count;
            BuildKneelSwordRing(outcrop.Root, seat, fw, outcrop, res);
            res.KneelStoneY = outcrop.TopY;
            return outcrop.TopY;
        }

        /// <summary>Chão sob (x,z): piso andável do pico; senão a rocha do maciço; NaN se nenhum.</summary>
        private static float GroundUnder(float x, float z)
        {
            float w = WalkSurfaceY(x, z);
            if (!float.IsNaN(w)) return w;
            float m = MassifHeightAt(x, z, out _);
            return m;
        }

        // ------------------------------------------------------------------ espadas cravadas em volta (vídeo)
        public const string KneelSwordName = "ValeriusRingSword";
        /// <summary>(ângulo a partir da frente dele, raio, inclinação, comprimento, modelo, cravada numa rocha do anel).</summary>
        private static readonly (float ang, float rad, float tilt, float len, string asset, bool onRock)[] SwordRing =
        {
            (62f, 1.32f, 13f, 1.12f, "Models/Weapons/wpn_t4_espada_1m", false),
            (-56f, 1.42f, 19f, 1.34f, "Models/Weapons/wpn_t4_espada_2m", false),
            (115f, 0.95f, 24f, 1.12f, "Models/Weapons/wpn_t4_espada_1m", true),
            (-122f, 1.0f, 10f, 1.34f, "Models/Weapons/wpn_t4_espada_2m", true),
            (160f, 1.5f, 27f, 1.12f, "Models/Weapons/wpn_t4_espada_1m", false),
            (-165f, 1.38f, 16f, 1.34f, "Models/Weapons/wpn_t4_espada_2m", false),
        };

        private static void BuildKneelSwordRing(Transform parent, Vector3 seat, Vector3 fw, VolcanicOutcrop.Result outcrop, Result res)
        {
            var group = new GameObject("ValeriusRingSwords").transform;
            group.SetParent(parent, false);
            int i = 0;
            foreach (var (ang, rad, tilt, len, asset, onRock) in SwordRing)
            {
                i++;
                var prefab = Resources.Load<GameObject>(asset);
                if (prefab == null) continue;
                Vector3 radial = Quaternion.AngleAxis(ang, Vector3.up) * fw;
                Vector3 entry = seat + radial * rad;
                float g = GroundUnder(entry.x, entry.z);
                if (float.IsNaN(g)) g = PlateauY;
                if (onRock && outcrop.SwordSeats.Count > 0)
                {
                    // a rocha do anel mais próxima: crava no topo dela
                    // só rochas no mesmo setor (±35°): a espada nunca cruza a frente do cavaleiro
                    float best = float.MaxValue;
                    foreach (var (rock, top) in outcrop.SwordSeats)
                    {
                        Vector3 to = top - seat; to.y = 0f;
                        if (Vector3.Angle(to, radial) > 35f) continue;
                        float d = new Vector2(top.x - entry.x, top.z - entry.z).sqrMagnitude;
                        if (d < best) { best = d; entry = top; g = top.y; }
                    }
                }
                entry.y = g;
                var go = UnityEngine.Object.Instantiate(prefab, group, false);
                go.name = $"{KneelSwordName}_{i}";
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                DressSwordMaterials(go);
                PlantSword(go, entry, radial, tilt, len, ang);
                res.PropCount++;
            }
        }

        private static Material _ringSteel;
        /// <summary>
        /// Material sem textura (sai branco chapado fora do pipeline do equipamento) vira aço escuro envelhecido;
        /// os que já têm textura ficam como estão.
        /// </summary>
        private static void DressSwordMaterials(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    bool textured = m != null && ((m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) || (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null));
                    if (textured) continue;
                    if (_ringSteel == null)
                    {
                        var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                        _ringSteel = new Material(sh) { name = "PD_RingSword_DarkSteel" };
                        if (_ringSteel.HasProperty("_BaseColor")) _ringSteel.SetColor("_BaseColor", new Color(0.16f, 0.15f, 0.15f));
                        if (_ringSteel.HasProperty("_Color")) _ringSteel.SetColor("_Color", new Color(0.16f, 0.15f, 0.15f));
                        if (_ringSteel.HasProperty("_Metallic")) _ringSteel.SetFloat("_Metallic", 0.85f);
                        if (_ringSteel.HasProperty("_Smoothness")) _ringSteel.SetFloat("_Smoothness", 0.42f);
                    }
                    mats[i] = _ringSteel;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        /// <summary>
        /// Crava a espada de ponta no chão: o cabo inclina para fora (tilt) com um leve desvio lateral; ~22% da lâmina
        /// enterrada. O eixo da arma (cabo → ponta) vem da malha: a ponta é o lado longe da guarda (fatia mais larga).
        /// </summary>
        internal static void PlantSword(GameObject go, Vector3 entry, Vector3 radialOut, float tiltDeg, float length, float seedAngle)
        {
            go.transform.localScale = Vector3.one;
            go.transform.rotation = Quaternion.identity;
            go.transform.position = Vector3.zero;
            SwordAxis(go, out float minY, out float maxY, out bool tipAtPlusY);
            float k = length / Mathf.Max(0.05f, maxY - minY);
            Vector3 ps = go.transform.parent != null ? go.transform.parent.lossyScale : Vector3.one;
            go.transform.localScale = new Vector3(k / Mathf.Max(1e-4f, ps.x), k / Mathf.Max(1e-4f, ps.y), k / Mathf.Max(1e-4f, ps.z));
            Vector3 side = Vector3.Cross(Vector3.up, radialOut).normalized;
            float sideLean = Mathf.Sin(seedAngle * 0.37f) * 7f;
            Vector3 handle = Quaternion.AngleAxis(sideLean, radialOut) * (Quaternion.AngleAxis(-tiltDeg, side) * Vector3.up);
            Vector3 tipDir = -handle.normalized;
            Vector3 axisLocal = tipAtPlusY ? Vector3.up : Vector3.down;
            // chapa da lâmina virada para o centro (lê de frente para quem olha o cavaleiro)
            Vector3 flat = Vector3.ProjectOnPlane(-radialOut, tipDir).normalized;
            Quaternion r = Quaternion.LookRotation(flat, tipAtPlusY ? tipDir : -tipDir);
            go.transform.rotation = r * Quaternion.Euler(0f, seedAngle * 0.5f % 40f - 20f, 0f);
            float tipDist = (tipAtPlusY ? maxY : -minY) * k;
            float bury = length * 0.22f;
            Vector3 tip = entry + tipDir * bury;
            go.transform.position = tip - tipDir * tipDist;
        }

        /// <summary>Extensão no eixo Y local e de que lado fica a ponta (oposto à fatia mais larga = guarda).</summary>
        private static void SwordAxis(GameObject go, out float minY, out float maxY, out bool tipAtPlusY)
        {
            minY = float.PositiveInfinity; maxY = float.NegativeInfinity;
            var pts = new List<Vector3>();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                if (mesh == null) continue;
                var m = go.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                if (mesh.isReadable)
                {
                    var vs = mesh.vertices;
                    for (int i = 0; i < vs.Length; i++) pts.Add(m.MultiplyPoint3x4(vs[i]));
                }
                else
                {
                    var b = mesh.bounds;
                    for (int i = 0; i < 8; i++)
                        pts.Add(m.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z)));
                }
            }
            foreach (var p in pts) { minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y); }
            tipAtPlusY = true;
            if (pts.Count < 50 || float.IsInfinity(minY)) return;
            const int S = 24;
            var w = new float[S];
            for (int i = 0; i < S; i++) w[i] = 0f;
            float span = Mathf.Max(1e-4f, maxY - minY);
            foreach (var p in pts)
            {
                int s = Mathf.Clamp((int)((p.y - minY) / span * S), 0, S - 1);
                w[s] = Mathf.Max(w[s], Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)));
            }
            int widest = 0;
            for (int i = 1; i < S; i++) if (w[i] > w[widest]) widest = i;
            tipAtPlusY = widest < S / 2;
        }

        // ------------------------------------------------------------------ materiais
        private const string EnvMatRoot = "Materials/KharDun/EnvFase1/";

        private static Material ResolveCliffMaterial()
        {
            var m = Resources.Load<Material>(EnvMatRoot + "Mat_EnvF1_Cliff_A");
            if (m != null)
            {
                m = new Material(m) { name = "ValeriusPeak_Cliff" };
                BlendWithZoneAGround(m);
                return m;
            }
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (r != null && r.sharedMaterial != null && r.gameObject.name.StartsWith("TerrainA_CliffRock", StringComparison.Ordinal))
                    return r.sharedMaterial;
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var fb = new Material(sh) { name = "ValeriusPeak_CliffFallback" };
            var alb = Resources.Load<Texture2D>("Textures/KharDun/khardun_stone_floor_albedo");
            if (alb != null && fb.HasProperty("_BaseMap")) fb.SetTexture("_BaseMap", alb);
            if (fb.HasProperty("_BaseColor")) fb.SetColor("_BaseColor", new Color(0.34f, 0.32f, 0.35f));
            return fb;
        }

        // Paleta do chão novo da Zona A (terra seca): mesma textura de solo e rocha no marrom-acinzentado do DryEarth
        private const string ZoneASoilAlbedo = "Textures/KharDun/ZoneA/zoneA_soil_albedo";
        private static readonly Color ZoneARockTint = new Color(1.32f, 1.06f, 0.78f, 1f);
        private static readonly Color ZoneAPropTint = new Color(0.95f, 0.80f, 0.62f, 1f);
        private static readonly Dictionary<string, Material> _propMatCache = new Dictionary<string, Material>();

        /// <summary>Faz o pico conversar com o chão da Zona A: solo rachado como "areia" e rocha mais quente.</summary>
        private static void BlendWithZoneAGround(Material m)
        {
            var soil = Resources.Load<Texture2D>(ZoneASoilAlbedo);
            if (soil != null && m.HasProperty("_SandMap"))
            {
                m.SetTexture("_SandMap", soil);
                // UV do maciço: 1 unidade = 3,2 m; o solo do DryEarth repete a cada ~6,3 m
                if (m.HasProperty("_SandTiling")) m.SetFloat("_SandTiling", 0.5f);
                if (m.HasProperty("_SandTint")) m.SetColor("_SandTint", new Color(1.0f, 0.95f, 0.88f, 1f));
            }
            if (m.HasProperty("_RockTint")) m.SetColor("_RockTint", ZoneARockTint);
        }

        private static Material EnvPropMaterial(string assetName)
        {
            if (_propMatCache.TryGetValue(assetName, out var cached) && cached != null) return cached;
            var src = EnvPropMaterialRaw(assetName);
            if (src == null) return null;
            var mat = new Material(src) { name = src.name + "_ZoneA" };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", ZoneAPropTint);
            _propMatCache[assetName] = mat;
            return mat;
        }

        private static Material EnvPropMaterialRaw(string assetName)
        {
            string file = assetName switch
            {
                "prop_stalagmite_a" => "Mat_EnvF1_Edge_prop_stalagmite_a_Entrance",
                _ => $"Mat_EnvF1_Edge_{assetName}_Rock"
            };
            return Resources.Load<Material>(EnvMatRoot + file);
        }

        // ------------------------------------------------------------------ pico (heightfield)
        private static float Fbm(float x, float z, int oct, float f0)
        {
            float a = 0.5f, f = f0, sum = 0f, norm = 0f;
            for (int i = 0; i < oct; i++)
            {
                sum += a * (Mathf.PerlinNoise(x * f + 31.7f * i, z * f - 17.3f * i) * 2f - 1f);
                norm += a; a *= 0.5f; f *= 2.03f;
            }
            return sum / norm;
        }

        private static float Ridged(float x, float z)
        {
            float a = 0.5f, f = 0.33f, sum = 0f, norm = 0f;
            for (int i = 0; i < 4; i++)
            {
                float n = 1f - Mathf.Abs(Mathf.PerlinNoise(x * f + 5.1f + 11f * i, z * f + 9.7f - 7f * i) * 2f - 1f);
                sum += a * n * n; norm += a; a *= 0.5f; f *= 2.1f;
            }
            return sum / norm; // 0..1
        }

        private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>Cone do pico: cume a noroeste do platô (atrás do Valerius), raio curto a oeste/norte (onde a clareira
        /// é andável) e longo a sul/leste (onde a trilha sobe). Perfil côncavo: íngreme no alto, abre na base.</summary>
        private static float ConeHeight(float x, float z)
        {
            float dx = x - Summit.x, dz = z - Summit.y;
            float ang = Mathf.Atan2(dz, dx);
            float wob = 1f + 0.16f * Mathf.Sin(ang * 3f + 0.7f) + 0.09f * Mathf.Sin(ang * 5f - 1.3f) + (Mathf.PerlinNoise(x * 0.35f, z * 0.35f) - 0.5f) * 0.25f;
            float rx = (dx < 0f ? 4.6f : 8.4f) * K * wob, rz = (dz > 0f ? 4.2f : 11.0f) * K * wob;
            float rn = Mathf.Sqrt((dx / rx) * (dx / rx) + (dz / rz) * (dz / rz));
            float f = Mathf.Pow(Mathf.Clamp01(1f - rn), 0.8f);
            return GroundY - 0.3f + (SummitY - GroundY + 0.3f) * f;
        }

        /// <summary>Rocha "natural" antes de esculpir trilha/platô: cone + ombro que sobe da trilha para dentro da espiral.</summary>
        private static float NaturalHeight(float x, float z)
        {
            var p = new Vector2(x, z);
            float h = ConeHeight(x, z);
            // ombro: dentro da espiral a rocha sobe somente após a faixa larga de 3× (nunca invade o piso andável)
            float d = ProjectOnPath(p, out float u, out Vector2 dir);
            if (u > 0.2f && d < 8.5f)
            {
                Vector2 inner = new Vector2(-dir.y, dir.x); // trilha vira sempre à esquerda: o miolo fica à esquerda
                Vector2 q = PointOnPath(u);
                float sgn = Vector2.Dot(p - q, inner);
                float hp = PathHeightAtLength(u);
                if (sgn > 0.3f)
                {
                    float shoulder = hp + 0.3f + Mathf.Max(0f, d - WidePathShoulderStart) * (0.78f + 0.25f * Mathf.PerlinNoise(x * 0.5f + 9f, z * 0.5f));
                    shoulder = Mathf.Min(shoulder, PlateauY - 0.35f);
                    float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((d - 6.8f) / 1.7f));
                    h = Mathf.Max(h, Mathf.Lerp(h, shoulder, fade));
                }
                else if (sgn < -0.3f)
                {
                    // lado de fora: barranco íngreme só depois da borda externa da passagem alargada
                    float bank = hp - Mathf.Max(0f, d - WidePathShoulderStart) * 2.2f;
                    h = Mathf.Max(h, bank);
                }
            }
            // relevo: crista "ridged" + estratos leves (só onde já é encosta)
            float steepish = Mathf.Clamp01((h - GroundY) / 2.0f);
            float rid = Ridged(x, z);
            h += ((rid - 0.45f) * 0.55f + Fbm(x, z, 3, 0.9f) * 0.25f) * steepish;
            float strata = 0.7f;
            float hs = Mathf.Floor(h / strata) * strata;
            float fr = (h - hs) / strata;
            h = Mathf.Lerp(h, hs + strata * Mathf.SmoothStep(0f, 1f, fr), 0.12f * steepish);
            return h;
        }

        private static Vector2 PointOnPath(float u)
        {
            EnsurePath();
            for (int i = 1; i < _pathPts.Length; i++)
                if (u <= _pathLen[i] || i == _pathPts.Length - 1)
                    return Vector2.Lerp(_pathPts[i - 1], _pathPts[i], Mathf.Clamp01((u - _pathLen[i - 1]) / (_pathLen[i] - _pathLen[i - 1])));
            return _pathPts[_pathPts.Length - 1];
        }

        /// <summary>Quanto a borda oeste/norte (que dá para o chão andável da clareira) deixa a rocha subir.</summary>
        private static float EdgeCap(float x, float z)
        {
            float dW = x - MassifX0;
            float dN = MassifZ1 - z;
            float jitter = (Mathf.PerlinNoise(x * 0.35f + 3.3f, z * 0.35f - 1.1f) - 0.5f) * 2.2f
                + (Mathf.PerlinNoise(x * 1.1f - 7.7f, z * 1.1f + 2.9f) - 0.5f) * 0.6f + 0.6f;
            float d = Mathf.Min(dW, dN) - jitter;
            if (d <= 0f) return GroundY - 0.3f;
            return GroundY - 0.3f + d * 1.5f;
        }

        /// <summary>Altura final do maciço: rocha natural esculpida pela trilha e pelo platô (100% aderente ao WalkSurfaceY).</summary>
        private static float MassifHeightAt(float x, float z, out float flatWeight)
        {
            // Sobre qualquer célula andável da rampa ou do platô, o maciço acompanha exatamente o piso andável (-3 cm),
            // evitando que a rocha suba por cima da trilha (colisão falsa) ou que o EdgeCap abra buraco sob o pé do herói.
            float exactWalkY = WalkSurfaceY(x, z);
            if (!float.IsNaN(exactWalkY))
            {
                flatWeight = 1f;
                return exactWalkY - 0.03f;
            }

            var p = new Vector2(x, z);
            float h = NaturalHeight(x, z);
            flatWeight = 0f;

            // Fora das células andáveis: transição suave a partir da borda exata do piso andável (sem saltos de Voronoi)
            float dWalk = NearestWalkableHillPoint(p, out float nearY);
            if (dWalk < WidePathBlendWidth + 0.65f)
            {
                float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(dWalk / (WidePathBlendWidth + 0.65f)));
                float target = nearY - 0.03f;
                // Evita que a encosta suba abruptamente colada na borda da rampa
                float side = h > target ? Mathf.Min(h, target + dWalk * 1.15f) : h;
                h = Mathf.Lerp(side, target, w);
                flatWeight = Mathf.Max(flatWeight, w * 0.55f);
            }

            // borda que dá para o chão andável: cai abaixo do piso com contorno irregular (sem quina reta)
            h = Mathf.Min(h, EdgeCap(x, z));
            return h;
        }

        private static void BuildRockMassif(Transform parent, Material mat, Result res)
        {
            const float step = 0.2f;
            int nx = Mathf.CeilToInt((MassifX1 - MassifX0) / step) + 1;
            int nz = Mathf.CeilToInt((MassifZ1 - MassifZ0) / step) + 1;
            var verts = new Vector3[nx * nz];
            var flat = new float[nx * nz];
            for (int iz = 0; iz < nz; iz++)
            for (int ix = 0; ix < nx; ix++)
            {
                float x = Mathf.Min(MassifX1, MassifX0 + ix * step);
                float z = Mathf.Min(MassifZ1, MassifZ0 + iz * step);
                float y = MassifHeightAt(x, z, out float fw);
                // pequeno deslocamento lateral nas faces íngremes quebra a "grade" do heightfield
                verts[iz * nx + ix] = new Vector3(x, y, z);
                flat[iz * nx + ix] = fw;
            }
            // 2 passes de suavização só na rocha (trilha e platô ficam exatos): tira as lascas da grade de 0,2 m
            for (int pass = 0; pass < 2; pass++)
            {
                var ys = new float[verts.Length];
                for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                {
                    int i = iz * nx + ix;
                    if (ix == 0 || iz == 0 || ix == nx - 1 || iz == nz - 1) { ys[i] = verts[i].y; continue; }
                    float avg = (verts[i - 1].y + verts[i + 1].y + verts[i - nx].y + verts[i + nx].y) * 0.25f;
                    float keep = Mathf.Clamp01(flat[i] * 3f);
                    ys[i] = Mathf.Lerp(Mathf.Lerp(verts[i].y, avg, 0.6f), verts[i].y, keep);
                }
                for (int i = 0; i < verts.Length; i++) verts[i].y = ys[i];
            }
            var tris = new List<int>((nx - 1) * (nz - 1) * 6);
            for (int iz = 0; iz < nz - 1; iz++)
            for (int ix = 0; ix < nx - 1; ix++)
            {
                int a = iz * nx + ix, b = a + 1, c = a + nx, d = c + 1;
                // só triângulos acima do chão (o resto fica escondido sob o piso da clareira)
                if (verts[a].y < GroundY - 0.2f && verts[b].y < GroundY - 0.2f && verts[c].y < GroundY - 0.2f && verts[d].y < GroundY - 0.2f) continue;
                if (((ix + iz) & 1) == 0) { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d); }
                else { tris.Add(a); tris.Add(c); tris.Add(d); tris.Add(a); tris.Add(d); tris.Add(b); }
            }
            var mesh = new Mesh { name = "ValeriusPeak_Massif", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            var normals = mesh.normals;

            // UV (1 unidade = 3,2 m, como o chão da Fase 1): planar com cisalhamento pela altura, para a textura também
            // correr nas faces íngremes sul/leste/oeste/norte (as que a câmera tática vê) sem esticar
            var uv = new Vector2[verts.Length];
            var col = new Color[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 v = verts[i], n = normals[i];
                uv[i] = new Vector2(v.x + 0.85f * v.y, v.z - 0.85f * v.y) / 3.2f;
                // areia só como poeira no leito da trilha/platô e em bolsões quase planos
                float sand = Mathf.Clamp01(flat[i] * 0.85f + Mathf.Clamp01((n.y - 0.80f) / 0.15f) * 0.45f);
                sand *= Mathf.Lerp(0.55f, 1f, Mathf.PerlinNoise(v.x * 0.7f, v.z * 0.7f));
                // oclusão falsa: dobras e pé do morro mais escuros, cume mais claro
                float ao = Mathf.Clamp01(0.7f + (v.y - GroundY) / (SummitY - GroundY) * 0.3f);
                float bright = 0.5f + (Ridged(v.x, v.z) - 0.5f) * 0.12f;
                col[i] = new Color(sand, 0f, bright, ao);
            }
            mesh.uv = uv;
            mesh.colors = col;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            var go = new GameObject("ValeriusPeak_Massif");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            // colisão do maciço (obstáculo: o clique na rocha não vira destino, a câmera não atravessa)
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            SetObstacleLayer(go);
            res.ColliderCount++;
        }

        // ------------------------------------------------------------------ chão andável (colisão)
        private static void BuildWalkableCollider(Transform parent, Result res)
        {
            // sub = 6 (par): amostra exata no centro da célula (0,5; 0,5) e ao longo da diagonal de chanfro em (68,28).
            const int sub = 6;
            var go = new GameObject("ValeriusPeak_WalkSurface");
            go.transform.SetParent(parent, false);
            var verts = new List<Vector3>();
            var tris = new List<int>();
            void AddCell(int gx, int gy)
            {
                float x0 = CellMinX(gx), z0 = CellMinZ(gy);
                int baseIdx = verts.Count;
                for (int iz = 0; iz <= sub; iz++)
                for (int ix = 0; ix <= sub; ix++)
                {
                    // amostra um tiquinho para dentro da célula (a função é C0 contínua; evita pegar a célula vizinha)
                    float fx = Mathf.Clamp(ix / (float)sub, 0.0005f, 0.9995f), fz = Mathf.Clamp(iz / (float)sub, 0.0005f, 0.9995f);
                    float x = x0 + fx * T, z = z0 + fz * T;
                    float y = WalkSurfaceY(x, z);
                    verts.Add(new Vector3(x0 + ix / (float)sub * T, y, z0 + iz / (float)sub * T));
                }
                bool splitAD = gx == 68 && gy == 28;
                for (int iz = 0; iz < sub; iz++)
                for (int ix = 0; ix < sub; ix++)
                {
                    int a = baseIdx + iz * (sub + 1) + ix, b = a + 1, c = a + sub + 1, d = c + 1;
                    if (splitAD) { tris.Add(a); tris.Add(c); tris.Add(d); tris.Add(a); tris.Add(d); tris.Add(b); }
                    else { tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(d); }
                }
            }
            foreach (var c in KharDunCenarioAGridData.MeditationStairCells) AddCell(c.x, c.y);
            foreach (var c in KharDunCenarioAGridData.MeditationStairShoulderCells) AddCell(c.x, c.y);
            foreach (var c in KharDunCenarioAGridData.MeditationPlateauCells) AddCell(c.x, c.y);
            var mesh = new Mesh { name = "ValeriusPeak_WalkSurface" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            res.ColliderCount++;
        }

        // ------------------------------------------------------------------ lajes da trilha (rentes ao piso andável)
        private static void BuildPathSlabs(Transform parent, Result res)
        {
            var mat = EnvPropMaterial("prop_cliff_ledge_block");
            var group = new GameObject("ValeriusPeak_PathSlabs").transform;
            group.SetParent(parent, false);
            var rng = new System.Random(4127);
            EnsureVisualPath();
            float visTotal = _visLen[_visLen.Length - 1];
            float[] lateralOffsets = { -1.10f, 1.10f };
            for (float sl = 0.6f; sl < visTotal - 0.50f; sl += 1.55f + (float)rng.NextDouble() * 0.35f)
            {
                Vector2 center = VisualPointAt(sl, out Vector2 dir);
                Vector2 side = new Vector2(-dir.y, dir.x);
                for (int lane = 0; lane < lateralOffsets.Length; lane++)
                {
                    float jitterAlong = ((float)rng.NextDouble() - 0.5f) * 0.25f;
                    float jitterSide = ((float)rng.NextDouble() - 0.5f) * 0.16f;
                    Vector2 p = center + dir * jitterAlong + side * (lateralOffsets[lane] + jitterSide);
                    float yCenter = WalkSurfaceY(p.x, p.y);
                    if (float.IsNaN(yCenter)) continue; // nunca pendura laje fora da faixa andável

                    var go = SpawnProp("prop_cliff_ledge_block", group);
                    if (go == null) return;
                    if (mat != null) foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = mat;

                    float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg + ((float)rng.NextDouble() - 0.5f) * 16f;
                    float thick = 0.14f + (float)rng.NextDouble() * 0.04f;
                    float foot = 1.95f + (float)rng.NextDouble() * 0.45f;
                    FitAndPlace(go, new Vector3(p.x, 0f, p.y), 0f, thick, foot, 0f, 0f);

                    // Alinha o plano da laje exatamente à normal local do piso andável (funciona em retas e curvas de 90°).
                    Vector3 walkNormal = SampleWalkSurfaceNormal(p.x, p.y, yCenter);
                    go.transform.rotation = Quaternion.FromToRotation(Vector3.up, walkNormal) * Quaternion.Euler(0f, yaw, 0f);

                    Bounds bb = RenderBounds(go);
                    go.transform.position += new Vector3(p.x - bb.center.x, yCenter - bb.max.y + 0.015f, p.y - bb.center.z);

                    // Trava absoluta de colisão visual: nenhum vértice da laje pode subir mais de +1,5 cm acima do
                    // piso andável (impede que pés/pernas do herói ou pet afundem dentro de lajes empinadas).
                    float maxProtrusion = MeasureMaxProtrusionAboveWalkSurface(go, yCenter);
                    const float maxAllowedProtrusion = 0.015f;
                    if (maxProtrusion > maxAllowedProtrusion)
                        go.transform.position -= new Vector3(0f, maxProtrusion - maxAllowedProtrusion, 0f);

                    SetNoCollision(go);
                    res.PropCount++;
                }
            }
        }

        private static float MeasureMaxProtrusionAboveWalkSurface(GameObject go, float fallbackWalkY)
        {
            float maxExcess = float.NegativeInfinity;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                if (mesh == null) continue;
                Matrix4x4 l2w = mf.transform.localToWorldMatrix;

                if (mesh.isReadable)
                {
                    var verts = mesh.vertices;
                    if (verts != null && verts.Length > 0)
                    {
                        int stride = Mathf.Max(1, verts.Length / 128);
                        for (int i = 0; i < verts.Length; i += stride)
                        {
                            Vector3 w = l2w.MultiplyPoint3x4(verts[i]);
                            float wy = WalkSurfaceY(w.x, w.z);
                            if (float.IsNaN(wy)) wy = fallbackWalkY;
                            float excess = w.y - wy;
                            if (excess > maxExcess) maxExcess = excess;
                        }
                        continue;
                    }
                }

                // Fallback seguro para malhas não-legíveis (isReadable: 0 em builds Standalone):
                // amostra grade 3×3 da face superior do bounds local transformado para mundo.
                var mb = mesh.bounds;
                for (int ix = -1; ix <= 1; ix++)
                for (int iz = -1; iz <= 1; iz++)
                {
                    Vector3 localTop = mb.center + new Vector3(mb.extents.x * ix, mb.extents.y, mb.extents.z * iz);
                    Vector3 w = l2w.MultiplyPoint3x4(localTop);
                    float wy = WalkSurfaceY(w.x, w.z);
                    if (float.IsNaN(wy)) wy = fallbackWalkY;
                    float excess = w.y - wy;
                    if (excess > maxExcess) maxExcess = excess;
                }
            }
            return float.IsNegativeInfinity(maxExcess) ? 0f : maxExcess;
        }

        private static Vector2 PointAtLength(float u, out Vector2 dir)
        {
            EnsurePath();
            for (int i = 1; i < _pathPts.Length; i++)
            {
                if (u <= _pathLen[i] || i == _pathPts.Length - 1)
                {
                    Vector2 a = _pathPts[i - 1], b = _pathPts[i];
                    float L = _pathLen[i] - _pathLen[i - 1];
                    dir = (b - a) / L;
                    // curvas arredondadas: perto da quina mistura a direção com o próximo trecho
                    float t = Mathf.Clamp01((u - _pathLen[i - 1]) / L);
                    if (i < _pathPts.Length - 1 && L - t * L < 0.5f)
                    {
                        Vector2 nd = (_pathPts[i + 1] - b).normalized;
                        dir = Vector2.Lerp(dir, nd, 0.5f * (1f - (L - t * L) / 0.5f)).normalized;
                    }
                    return a + (b - a) * t;
                }
            }
            dir = Vector2.right;
            return _pathPts[_pathPts.Length - 1];
        }

        /// <summary>+1/-1: qual lado da trilha é o "de fora" (rocha mais baixa).</summary>
        private static float OutsideSign(Vector2 p, Vector2 side)
        {
            Vector2 a = p + side * 1.6f, b = p - side * 1.6f;
            return NaturalHeight(a.x, a.y) < NaturalHeight(b.x, b.y) ? 1f : -1f;
        }

        private static void SetNoCollision(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        // ------------------------------------------------------------------ rochas (kitbash da Fase 1)
        private struct RockPlacement
        {
            public string Asset; public float X, Z, Height, Foot, Yaw, TiltX, TiltZ, Sink; public bool Collide;
            public RockPlacement(string a, float x, float z, float h, float foot, float yaw, float tx, float tz, float sink, bool collide = true)
            { Asset = a; X = x; Z = z; Height = h; Foot = foot; Yaw = yaw; TiltX = tx; TiltZ = tz; Sink = sink; Collide = collide; }
        }

        // Base = superfície do maciço no ponto − Sink × altura (as rochas saem de dentro da encosta, nunca pousadas nela)
        private static IEnumerable<RockPlacement> RockPlacements()
        {
            const string F = "prop_fissured_cliff_block", L = "prop_cliff_ledge_block", R = "prop_rock_cluster", St = "prop_stalagmite_a";
            // Cume (atrás do Valerius): blocos fissurados inclinados uns contra os outros + agulhas
            yield return new RockPlacement(F, 105.0f, 30.9f, 2.4f, 2.3f, 17f, -16f, 19f, 0.6f);
            yield return new RockPlacement(F, 106.6f, 31.2f, 2.0f, 2.0f, 71f, 18f, -12f, 0.55f);
            yield return new RockPlacement(F, 103.9f, 29.2f, 2.0f, 2.0f, 133f, -10f, -21f, 0.6f);
            yield return new RockPlacement(St, 105.8f, 31.7f, 1.4f, 0.8f, 40f, 9f, -6f, 0.3f);
            yield return new RockPlacement(St, 104.4f, 30.2f, 1.1f, 0.6f, 200f, -12f, 8f, 0.3f);
            yield return new RockPlacement(St, 107.6f, 30.3f, 1.0f, 0.55f, 120f, 13f, 4f, 0.3f);
            yield return new RockPlacement(F, 108.7f, 29.7f, 1.6f, 1.8f, 248f, 14f, 16f, 0.6f);
            // Saia oeste/norte (pé do pico): rochas grandes meio enterradas, sobrepostas
            yield return new RockPlacement(F, 103.4f, 31.4f, 2.4f, 1.8f, 12f, 14f, -18f, 0.45f);
            yield return new RockPlacement(R, 103.3f, 29.2f, 2.0f, 1.8f, 190f, -12f, 15f, 0.4f);
            yield return new RockPlacement(F, 103.3f, 26.3f, 2.2f, 1.7f, 77f, 17f, 10f, 0.45f);
            yield return new RockPlacement(R, 103.4f, 23.4f, 1.5f, 1.8f, 300f, -16f, -12f, 0.4f);
            yield return new RockPlacement(R, 103.5f, 20.6f, 1.0f, 1.7f, 230f, 9f, 14f, 0.4f);
            yield return new RockPlacement(F, 107.6f, 32.7f, 2.2f, 1.9f, 145f, -11f, 17f, 0.45f);
            yield return new RockPlacement(R, 110.4f, 32.6f, 1.8f, 2.0f, 58f, 15f, -10f, 0.4f);
            yield return new RockPlacement(F, 113.2f, 30.6f, 2.8f, 2.0f, 205f, -12f, 9f, 0.45f);
            // Barranco sul (fora da trilha y 32, encostando na parede y 34)
            yield return new RockPlacement(R, 104.4f, 16.7f, 0.8f, 1.5f, 15f, 14f, 10f, 0.4f);
            yield return new RockPlacement(L, 107.2f, 16.6f, 1.0f, 1.7f, 100f, -12f, 16f, 0.45f);
            yield return new RockPlacement(R, 110.2f, 16.7f, 1.5f, 1.7f, 250f, 16f, -9f, 0.4f);
            // Barranco leste (fora da trilha x 69, encostando na parede x 71)
            yield return new RockPlacement(F, 113.3f, 21.4f, 2.6f, 1.9f, 330f, 11f, -15f, 0.45f);
            yield return new RockPlacement(R, 113.4f, 25.2f, 2.4f, 1.9f, 20f, -13f, 11f, 0.45f);
        }

        private static readonly Vector2 PeakCore = new Vector2(107.0f * K, 25.6f * K);

        private static void KitbashRocks(Transform parent, Result res)
        {
            var group = new GameObject("ValeriusPeak_Rocks").transform;
            group.SetParent(parent, false);
            foreach (var raw in RockPlacements())
            {
                // v2.1: sem agulhas/blocos facetados pequenos (liam como lascas angulosas): viram aglomerados e afundam mais
                if (raw.Asset == "prop_stalagmite_a") continue;
                var pl = raw;
                if (pl.Asset == "prop_fissured_cliff_block" && pl.Height < 2.25f) pl.Asset = "prop_rock_cluster";
                pl.Sink = Mathf.Min(0.7f, pl.Sink + 0.12f);
                pl.TiltX *= 0.6f; pl.TiltZ *= 0.6f;
                var go = SpawnProp(pl.Asset, group);
                if (go == null) continue;
                var m = EnvPropMaterial(pl.Asset);
                if (m != null) foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = m;
                // se invadir chão andável, empurra para o miolo do pico (até 5 × 0,4 m); se ainda invadir, descarta
                var pos = new Vector2(pl.X * K, pl.Z * K); // autorado em 1,6 m/tile
                bool ok = false;
                for (int attempt = 0; attempt < 6 && !ok; attempt++)
                {
                    float baseY = MassifHeightAt(pos.x, pos.y, out _) - pl.Sink * pl.Height;
                    FitAndPlace(go, new Vector3(pos.x, baseY, pos.y), pl.Yaw, pl.Height, pl.Foot, pl.TiltX, pl.TiltZ);
                    ok = !IntrudesWalkable(go);
                    if (!ok) pos = Vector2.MoveTowards(pos, PeakCore, 0.4f);
                }
                if (!ok)
                {
                    Debug.Log($"[ValeriusPeak] rocha descartada (invadia chão andável): {pl.Asset} @ {pl.X:F1},{pl.Z:F1}");
                    UnityEngine.Object.DestroyImmediate(go);
                    continue;
                }
                if (pl.Collide && AddPropCollider(go, pl.Asset)) res.ColliderCount++;
                res.PropCount++;
            }

            // (espadas: agora cravadas em volta do cavaleiro, no afloramento — BuildKneelSwordRing)
        }

        /// <summary>O prop invade o volume onde o herói anda (trilha, platô ou chão livre em volta)?</summary>
        private static bool IntrudesWalkable(GameObject go)
        {
            Bounds b = RenderBounds(go);
            // amostra a pegada (encolhida: as malhas são irregulares, o bounds é conservador demais)
            Vector3 c = b.center, e = b.extents * 0.6f;
            for (int i = -2; i <= 2; i++)
            for (int j = -2; j <= 2; j++)
            {
                float x = c.x + e.x * i / 2f, z = c.z + e.z * j / 2f;
                int gx = CellXOf(x), gy = CellYOf(z);
                bool hillCell = gx >= KharDunCenarioAGridData.MeditationHillMinX && gx <= KharDunCenarioAGridData.MeditationHillMaxX
                    && gy >= KharDunCenarioAGridData.MeditationHillMinY && gy <= KharDunCenarioAGridData.MeditationHillMaxY;
                float walkY = WalkSurfaceY(x, z);
                if (!float.IsNaN(walkY))
                {
                    if (b.max.y > walkY + 0.12f) return true;
                    continue;
                }
                if (!hillCell && gx >= 0 && gx < KharDunCenarioAGridData.Width && gy >= 0 && gy < KharDunCenarioAGridData.Height)
                {
                    // fora do pico: só pode encostar em células de rocha (paredes da clareira)
                    if (gx < 71 && gy < 34 && b.max.y > GroundY + 0.1f) return true;
                }
            }
            return false;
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
                mc.convex = SolidWorldPropColliders.StyleFor(assetName) == SolidWorldPropColliders.ColliderStyle.ConvexColMesh;
                return true;
            }
            bool anyLocal = false;
            Bounds localBounds = default;
            Matrix4x4 worldToRoot = go.transform.worldToLocalMatrix;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                var r = mf.GetComponent<Renderer>();
                if (r != null && !r.enabled) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Matrix4x4 toRoot = worldToRoot * mf.transform.localToWorldMatrix;
                for (int ix = -1; ix <= 1; ix += 2)
                for (int iy = -1; iy <= 1; iy += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                {
                    Vector3 pt = toRoot.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3(ix, iy, iz)));
                    if (!anyLocal) { localBounds = new Bounds(pt, Vector3.zero); anyLocal = true; }
                    else localBounds.Encapsulate(pt);
                }
            }
            if (!anyLocal) return false;
            var box = go.AddComponent<BoxCollider>();
            box.center = localBounds.center;
            box.size = new Vector3(localBounds.size.x * 0.88f, localBounds.size.y, localBounds.size.z * 0.88f);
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

        // ------------------------------------------------------------------ luz, feixe e partículas
        private static void BuildLightsAndMotes(Transform parent)
        {
            Vector3 seat = CellCenter(66, 27, PlateauY);

            // Recorte âmbar nas costas (noroeste, a câmera vem do sudeste): contorno quente no capuz e na capa
            AddPoint(parent, "Light_ValeriusHill_Rim", seat + new Vector3(-1.1f, 2.2f, 1.5f), new Color(1.0f, 0.66f, 0.34f), 5f, 5f);
            // Preenchimento frio e fraco pela frente (lua)
            AddPoint(parent, "Light_ValeriusHill_Fill", seat + new Vector3(2.2f, 2.0f, -2.0f), new Color(0.55f, 0.70f, 1.0f), 1.8f, 6f);
            // Brilho baixo no chão do platô
            AddPoint(parent, "Light_ValeriusHill_Aura", seat + new Vector3(0f, 0.35f, 0f), new Color(1.0f, 0.80f, 0.50f), 1.4f, 2.4f);
            // Ciano no pé da trilha, ecoando os veios do chão (e marcando por onde se sobe)
            AddPoint(parent, "Light_ValeriusHill_BaseCyan", CellCenter(62, 32, GroundY + 1.0f), new Color(0.28f, 0.88f, 1.0f), 2.6f, 5f);
            // Lanternas quentes fracas ao longo da trilha (lê a subida de longe)
            AddPoint(parent, "Light_ValeriusHill_Path1", CellCenter(66, 32, 0f) + new Vector3(0f, 2.6f + 0.9f, -0.6f), new Color(1.0f, 0.72f, 0.42f), 1.6f, 3.6f);
            AddPoint(parent, "Light_ValeriusHill_Path2", CellCenter(69, 30, 0f) + new Vector3(0.6f, 5.3f + 0.9f, 0f), new Color(1.0f, 0.72f, 0.42f), 1.6f, 3.6f);

            // Luar frio nas faces sul/leste. Passe de luzes 29/11: a Zona A v2.2 é de dia; com 9/8/5 o "luar" lavava o pico
            // de azul por cima do sol (luz poluída). Fica só um preenchimento frio nas faces de sombra.
            AddPoint(parent, "Light_ValeriusPeak_MoonS", new Vector3(106.5f * K, 6.5f, 14.0f * K), new Color(0.62f, 0.72f, 1.0f), 3.2f, 11f);
            AddPoint(parent, "Light_ValeriusPeak_MoonE", new Vector3(117.0f * K, 8.0f, 22.5f * K), new Color(0.62f, 0.72f, 1.0f), 2.8f, 10f);
            AddPoint(parent, "Light_ValeriusPeak_MoonW", new Vector3(99.8f * K, 7.5f, 25.0f * K), new Color(0.60f, 0.70f, 1.0f), 1.8f, 9f);
            AddPoint(parent, "Light_ValeriusPeak_Bounce", new Vector3(107.5f * K, 4.2f, 20.0f * K), new Color(0.95f, 0.80f, 0.62f), 2.4f, 6.5f);

            // Spot quente de cima: "poça" de luz sagrada no platô
            var spot = new GameObject("Light_ValeriusHill_Halo").AddComponent<Light>();
            spot.transform.SetParent(parent, false);
            spot.type = LightType.Spot;
            spot.color = new Color(1.0f, 0.88f, 0.70f);
            spot.intensity = 5f;
            spot.range = 10f;
            spot.spotAngle = 38f;
            spot.innerSpotAngle = 18f;
            spot.shadows = LightShadows.None;
            spot.transform.position = seat + new Vector3(0.6f, 6.5f, 0.4f);
            spot.transform.rotation = Quaternion.LookRotation((seat + Vector3.up * 0.4f) - spot.transform.position, Vector3.forward);

            BuildLightShaft(parent, seat);
            BuildMotes(parent, seat);
        }

        private static void AddPoint(Transform parent, string name, Vector3 pos, Color c, float intensity, float range)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.type = LightType.Point;
            l.color = c;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            l.transform.position = pos;
        }

        /// <summary>Feixe de luz suave caindo sobre o Valerius: 3 planos cruzados aditivos com degradê (sem borda dura).</summary>
        private static void BuildLightShaft(Transform parent, Vector3 seat)
        {
            const int w = 64, h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "ValeriusHill_ShaftGradient", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h; // v = 0 embaixo
                float across = Mathf.Exp(-u * u * 4.5f) * (1f - Mathf.Pow(Mathf.Abs(u), 6f));
                float along = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v / 0.12f)) * Mathf.Lerp(1f, 0.15f, v) * (1f - Mathf.SmoothStep(0.8f, 1f, v));
                float streak = 0.82f + 0.18f * Mathf.PerlinNoise(x * 0.18f, 3.1f);
                byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(255f * across * along * streak), 0, 255);
                px[y * w + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);

            var template = Resources.Load<Material>(EnvMatRoot + "Mat_EnvF1_FxGlowAdd") ?? Resources.Load<Material>(SkillWorldVfx.AdditiveTemplateResource);
            Material m = template != null ? new Material(template) : new Material(SkillWorldVfx.AdditiveParticleShader());
            m.name = "ValeriusHill_LightShaft";
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            Color tint = new Color(1.0f, 0.78f, 0.48f, 0.30f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            const float height = 6.5f, rBottom = 0.95f, rTop = 1.7f;
            for (int k = 0; k < 3; k++)
            {
                float ang = k * 60f * Mathf.Deg2Rad;
                Vector3 a = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                int b0 = verts.Count;
                verts.Add(-a * rBottom); verts.Add(a * rBottom);
                verts.Add(-a * rTop + Vector3.up * height); verts.Add(a * rTop + Vector3.up * height);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(0, 1)); uvs.Add(new Vector2(1, 1));
                tris.AddRange(new[] { b0, b0 + 2, b0 + 1, b0 + 1, b0 + 2, b0 + 3 });
                tris.AddRange(new[] { b0, b0 + 1, b0 + 2, b0 + 1, b0 + 3, b0 + 2 }); // dupla face
            }
            var mesh = new Mesh { name = "ValeriusHill_LightShaft" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            var go = new GameObject("VFX_ValeriusHill_LightShaft");
            go.transform.SetParent(parent, false);
            go.transform.position = seat + new Vector3(0.15f, 0.05f, 0.1f);
            // levemente inclinado, como luz entrando de cima/noroeste
            go.transform.rotation = Quaternion.Euler(-7f, 0f, 6f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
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
            psr.sharedMaterial = VfxObjectPoolAndLibrary.GetMicroParticleMaterial(0)
                ?? SkillWorldVfx.MaterialFor(AetherMagicArtEffect3DController.GetSoftGlowTexture(), additive: true);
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
