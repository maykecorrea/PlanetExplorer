using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// ZONA A v2: vegetação seca espalhada pelo chão inteiro (tufos de capim, arbustos secos, gravetos, pedrinhas)
    /// desenhada por GPU instancing (<see cref="Graphics.RenderMeshInstanced"/>), sem GameObject por planta.
    /// - Instâncias assadas no editor (KharDunPhase1EnvironmentPass.ZoneA) num .bytes (posição, giro, escala, inclinação).
    /// - Em pedaços de <see cref="ChunkSize"/> m: só os pedaços dentro da distância do tipo e do frustum da câmera.
    /// - LOD por densidade: cada pedaço tem as instâncias embaralhadas; longe desenha só a fração da frente
    ///   (some suave com dither no shader). Capim/gravetos não projetam sombra; arbustos e pedras sim.
    /// Funciona em play e no editor (capturas com camera.Render) pelo beginCameraRendering do URP.
    /// </summary>
    [ExecuteAlways]
    public sealed partial class KharDunZoneAVegetation : MonoBehaviour
    {
        public const float ChunkSize = 24f;
        public const int Magic = 0x4741565A; // "ZVAG"
        public const int Version = 1;
        public const float CenarioADeclutterDensityMultiplier = 0.62f;

        [Serializable]
        public sealed class TypeDef
        {
            public string Name;
            public Mesh Mesh;
            public Material Material;
            public float DrawDistance = 60f;
            public float FullDensityDistance = 30f;
            public bool CastShadows;
        }

        public TextAsset Data;
        public TypeDef[] Types = Array.Empty<TypeDef>();
        [Range(0.1f, 1.5f)] public float DensityScale = 1f;
        [Range(0.25f, 1.5f)] public float DistanceScale = 1f;

        private sealed class Chunk
        {
            public Bounds Bounds;
            public Matrix4x4[] M;
            public byte[] V; // variação de forma do arbusto (kit novo), só nos pedaços de arbusto
        }

        private List<Chunk>[] _chunks;
        private TextAsset _builtFrom;
        private readonly Plane[] _planes = new Plane[6];

        /// <summary>Instância crua (posição no chão, giro Y em graus, escala, inclinação X/Z em graus).</summary>
        public struct Instance
        {
            public Vector3 Pos; public float Yaw, Scale, TiltX, TiltZ;
        }

        // ------------------------------------------------------------------ formato
        public static byte[] Encode(IList<List<Instance>> perType)
        {
            using (var ms = new System.IO.MemoryStream())
            using (var w = new System.IO.BinaryWriter(ms))
            {
                w.Write(Magic); w.Write(Version); w.Write(perType.Count);
                foreach (var list in perType)
                {
                    w.Write(list.Count);
                    foreach (var i in list)
                    {
                        w.Write(i.Pos.x); w.Write(i.Pos.y); w.Write(i.Pos.z);
                        w.Write(i.Yaw); w.Write(i.Scale); w.Write(i.TiltX); w.Write(i.TiltZ);
                    }
                }
                w.Flush();
                return ms.ToArray();
            }
        }

        public static List<List<Instance>> Decode(byte[] bytes)
        {
            var res = new List<List<Instance>>();
            if (bytes == null || bytes.Length < 12) return res;
            using (var ms = new System.IO.MemoryStream(bytes))
            using (var r = new System.IO.BinaryReader(ms))
            {
                if (r.ReadInt32() != Magic || r.ReadInt32() != Version) return res;
                int types = r.ReadInt32();
                for (int t = 0; t < types; t++)
                {
                    int n = r.ReadInt32();
                    var list = new List<Instance>(n);
                    for (int i = 0; i < n; i++)
                    {
                        var ins = new Instance();
                        ins.Pos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        ins.Yaw = r.ReadSingle(); ins.Scale = r.ReadSingle(); ins.TiltX = r.ReadSingle(); ins.TiltZ = r.ReadSingle();
                        list.Add(ins);
                    }
                    res.Add(list);
                }
            }
            return res;
        }

        public int TotalInstances
        {
            get
            {
                EnsureBuilt();
                int n = 0;
                if (_chunks != null) foreach (var l in _chunks) if (l != null) foreach (var c in l) n += c.M.Length;
                return n;
            }
        }

        private const float CliffLipMarginMeters = -0.35f;
        private const float MaxGroundedHeightAboveGrid = 0.65f;

        private bool ShouldFilterCenarioACliffs()
        {
            return Data != null && (
                string.Equals(Data.name, "ZoneA_Vegetation", StringComparison.OrdinalIgnoreCase)
                || (gameObject.scene.IsValid() && string.Equals(gameObject.scene.name, "Scene_KharDun_CenarioA", StringComparison.OrdinalIgnoreCase)));
        }

        private static bool IsBlockedByCliffXZ(float x, float z, KharDunZoneAHeightField hf)
        {
            if (hf == null) return false;
            if (!hf.IsWalkableAt(x, z)) return true;
            if (hf.SignedDistAt(x, z) >= CliffLipMarginMeters) return true;
            return KharDunZoneAHeightField.InHillRect(x, z);
        }

        private static bool IsElevatedAboveTerrain(float x, float z, float groundedY, KharDunZoneAHeightField hf)
        {
            return hf != null && groundedY > hf.GridYAt(x, z) + MaxGroundedHeightAboveGrid;
        }

        // ------------------------------------------------------------------ construção dos pedaços
        private void EnsureBuilt()
        {
            if (_chunks != null && _builtFrom == Data) return;
            _builtFrom = Data;
            _chunks = new List<Chunk>[Types.Length];
            if (Data == null) return;
            var perType = Decode(Data.bytes);
            // áreas sem mato: base de monólitos de checkpoint (o capim não atravessa a pedra do plinto)
            var keepOut = new List<Vector4>();
            foreach (var mono in FindObjectsByType<CheckpointMonolithVisual>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mono == null || (gameObject.scene.IsValid() && mono.gameObject.scene != gameObject.scene)) continue;
                var p = mono.transform.position;
                keepOut.Add(new Vector4(p.x, p.z, CheckpointMonolithVisual.VegetationKeepOutRadius * CheckpointMonolithVisual.VegetationKeepOutRadius, 0f));
            }
            bool frontierActive = IsFrontierActive();
            KharDunZoneAHeightField hf = ShouldFilterCenarioACliffs() ? KharDunZoneAHeightField.GetOrCreateShared() : null;
            for (int t = 0; t < Types.Length && t < perType.Count; t++)
            {
                var map = new Dictionary<long, List<Instance>>();
                foreach (var i in perType[t])
                {
                    if (IsBlockedByCliffXZ(i.Pos.x, i.Pos.z, hf)) continue;
                    bool blocked = false;
                    for (int k = 0; k < keepOut.Count && !blocked; k++)
                    {
                        float dx = i.Pos.x - keepOut[k].x, dz = i.Pos.z - keepOut[k].y;
                        blocked = dx * dx + dz * dz < keepOut[k].z;
                    }
                    if (blocked) continue;
                    long key = ((long)Mathf.FloorToInt(i.Pos.x / ChunkSize) << 32) ^ (uint)Mathf.FloorToInt(i.Pos.z / ChunkSize);
                    if (!map.TryGetValue(key, out var l)) map[key] = l = new List<Instance>();
                    l.Add(i);
                }
                var chunks = new List<Chunk>();
                foreach (var kv in map)
                {
                    var l = kv.Value;
                    // embaralha determinístico: o "prefixo" de qualquer tamanho cobre o pedaço inteiro por igual
                    var rng = new System.Random(l.Count * 7919 + (int)(kv.Key & 0xffff));
                    for (int i = l.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var tmp = l[i]; l[i] = l[j]; l[j] = tmp; }
                    var mats = new Matrix4x4[l.Count];
                    int validCount = 0;
                    Vector3 mn = Vector3.positiveInfinity, mx = Vector3.negativeInfinity;
                    for (int i = 0; i < l.Count; i++)
                    {
                        var ins = l[i];
                        // Pos.y já vem assado a partir do KharDunZoneAHeightField no .bytes; evita reconstruir o heightfield
                        // por chunk ou disparar dezenas de milhares de Physics.Raycast síncronos no 1º frame de renderização.
                        float groundedY = ResolveGroundedY(ins.Pos.x, ins.Pos.z, ins.Pos.y, frontierActive);
                        if (IsElevatedAboveTerrain(ins.Pos.x, ins.Pos.z, groundedY, hf)) continue;
                        ins.Pos.y = groundedY;
                        float tx = Mathf.Clamp(ins.TiltX, -10f, 10f);
                        float tz = Mathf.Clamp(ins.TiltZ, -10f, 10f);
                        mats[validCount++] = Matrix4x4.TRS(ins.Pos, Quaternion.Euler(tx, ins.Yaw, tz), Vector3.one * ins.Scale);
                        mn = Vector3.Min(mn, ins.Pos); mx = Vector3.Max(mx, ins.Pos);
                    }
                    if (validCount == 0) continue;
                    if (validCount < mats.Length) Array.Resize(ref mats, validCount);
                    var b = new Bounds(); b.SetMinMax(mn - Vector3.one * 2.5f, mx + Vector3.one * 2.5f);
                    chunks.Add(new Chunk { M = mats, Bounds = b });
                }
                _chunks[t] = chunks;
            }
            PrepareShrubs();
            EnsureSolidRockColliders(perType, keepOut, hf);
        }

        private bool IsFrontierActive()
        {
            var ext = FindFirstObjectByType<KharDunOpenFrontierExtension>();
            return ext != null && (!gameObject.scene.IsValid() || ext.gameObject.scene == gameObject.scene);
        }

        /// <summary>Reancora instâncias externas e colisores de pedra após a Fronteira Aberta ser anexada.</summary>
        public void RefreshForFrontier()
        {
            _chunks = null;
            _shrubChunks = null;
            _rockCollidersRoot = null;
            EnsureBuilt();
        }

        public const string RockCollidersRootName = "ZA_Veg_RockColliders";
        public const float SolidRockGroupMinScale = 0.72f;
        private GameObject _rockCollidersRoot;

        /// <summary>
        /// Garante colliders leves para grupos de pedras grandes (tipos 10 e 11 — "Pedras A/B") desenhados
        /// via GPU instancing. Capim, arbustos, gravetos, pedrinhas e ossadas permanecem 100% sem collider.
        /// </summary>
        public int EnsureSolidRockColliders()
        {
            if (Data == null || Types == null || Types.Length <= 10) return 0;
            var perType = Decode(Data.bytes);
            var keepOut = CollectCheckpointKeepOuts();
            KharDunZoneAHeightField hf = ShouldFilterCenarioACliffs() ? KharDunZoneAHeightField.GetOrCreateShared() : null;
            return EnsureSolidRockColliders(perType, keepOut, hf);
        }

        private List<Vector4> CollectCheckpointKeepOuts()
        {
            var keepOut = new List<Vector4>();
            foreach (var mono in FindObjectsByType<CheckpointMonolithVisual>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mono == null || (gameObject.scene.IsValid() && mono.gameObject.scene != gameObject.scene)) continue;
                var p = mono.transform.position;
                keepOut.Add(new Vector4(p.x, p.z, CheckpointMonolithVisual.VegetationKeepOutRadius * CheckpointMonolithVisual.VegetationKeepOutRadius, 0f));
            }
            return keepOut;
        }

        private int EnsureSolidRockColliders(List<List<Instance>> perType, List<Vector4> keepOut, KharDunZoneAHeightField hf)
        {
            if (perType == null || Types == null) return 0;
            Transform existing = transform.Find(RockCollidersRootName);
            if (_rockCollidersRoot != null && existing == _rockCollidersRoot.transform)
                return _rockCollidersRoot.transform.childCount;
            if (existing != null)
            {
                if (Application.isPlaying) Destroy(existing.gameObject);
                else DestroyImmediate(existing.gameObject);
            }

            var root = new GameObject(RockCollidersRootName);
            root.transform.SetParent(transform, false);
            _rockCollidersRoot = root;
            int obstacleLayer = SolidWorldPropColliders.ObstacleLayerIndex;
            bool frontierActive = IsFrontierActive();
            int count = 0;

            for (int t = 10; t <= 11 && t < Types.Length && t < perType.Count; t++)
            {
                var list = perType[t];
                for (int i = 0; i < list.Count; i++)
                {
                    var ins = list[i];
                    if (ins.Scale < SolidRockGroupMinScale) continue;
                    if (IsBlockedByCliffXZ(ins.Pos.x, ins.Pos.z, hf)) continue;
                    bool blocked = false;
                    for (int k = 0; k < keepOut.Count && !blocked; k++)
                    {
                        float dx = ins.Pos.x - keepOut[k].x, dz = ins.Pos.z - keepOut[k].y;
                        blocked = dx * dx + dz * dz < keepOut[k].z;
                    }
                    if (blocked) continue;

                    float groundedY = ResolveGroundedY(ins.Pos.x, ins.Pos.z, ins.Pos.y, frontierActive);
                    if (IsElevatedAboveTerrain(ins.Pos.x, ins.Pos.z, groundedY, hf)) continue;
                    Vector3 pos = new Vector3(ins.Pos.x, groundedY, ins.Pos.z);
                    float tx = Mathf.Clamp(ins.TiltX, -10f, 10f);
                    float tz = Mathf.Clamp(ins.TiltZ, -10f, 10f);

                    var go = new GameObject($"RockGroupCol_{t}_{i}");
                    go.transform.SetParent(root.transform, false);
                    go.transform.position = pos;
                    go.transform.rotation = Quaternion.Euler(tx, ins.Yaw, tz);
                    go.transform.localScale = Vector3.one * ins.Scale;
                    if (obstacleLayer > 0) go.layer = obstacleLayer;

                    // Corpo central da pedra (r=0,38..0,50 m no gerador MakeRockGroup); satélites rasteiros ficam pisáveis.
                    var cap = go.AddComponent<CapsuleCollider>();
                    cap.direction = 1;
                    cap.radius = 0.42f;
                    cap.height = 0.78f;
                    cap.center = new Vector3(0f, 0.25f, 0f);
                    count++;
                }
            }
            return count;
        }

        private static float ResolveGroundedY(float x, float z, float bakedY, bool frontierActive)
        {
            const float mapW = KharDunCenarioAGridData.Width * KharDunCenarioAGridData.TileSizeMeters;
            const float mapD = KharDunCenarioAGridData.Height * KharDunCenarioAGridData.TileSizeMeters;
            if (x >= 0f && x <= mapW && z >= 0f && z <= mapD)
                return KharDunPhase1BiomeEnvironmentBuilder.SampleUnifiedGroundY(x, z) - 0.05f;
            if (frontierActive
                && !KharDunOpenFrontierWorldData.IsInsideCoreCenarioA(x, z, 0f)
                && KharDunOpenFrontierWorldData.IsInsideFrontierBounds(x, z))
            {
                return KharDunOpenFrontierWorldData.SampleFrontierTerrainY(x, z) - 0.05f;
            }
            return KharDunPhase1SkylineRules.LoweredOuterHeight(x, z, bakedY) - 0.05f;
        }

        // ------------------------------------------------------------------ desenho
        private void OnEnable()
        {
            _chunks = null; _shrubChunks = null;
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        }

        private void OnValidate() { _chunks = null; _shrubChunks = null; }

        private void OnBeginCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == null || !isActiveAndEnabled) return;
            if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            if ((cam.cullingMask & (1 << gameObject.layer)) == 0) return;
            if (gameObject.scene.IsValid() && cam.scene.IsValid() && cam.scene != gameObject.scene) return;
            Draw(cam);
        }

        public void Draw(Camera cam)
        {
            EnsureBuilt();
            if (_chunks == null) return;
            var qp = GameSettingsManager.ActiveQualityProfile;
            float zoneScale = ShouldFilterCenarioACliffs() ? CenarioADeclutterDensityMultiplier : 1f;
            float effDensity = DensityScale * qp.FoliageDensityScale * zoneScale;
            float effDistance = DistanceScale * qp.FoliageDistanceScale;
            GeometryUtility.CalculateFrustumPlanes(cam, _planes);
            Vector3 cp = cam.transform.position;
            for (int t = 0; t < Types.Length && t < _chunks.Length; t++)
            {
                var td = Types[t];
                var list = _chunks[t];
                if (td == null || td.Mesh == null || td.Material == null || list == null) continue;
                float far = td.DrawDistance * effDistance, full = td.FullDensityDistance * effDistance;
                var rp = new RenderParams(td.Material)
                {
                    camera = cam,
                    layer = gameObject.layer,
                    shadowCastingMode = td.CastShadows && qp.ShadowsEnabled ? ShadowCastingMode.On : ShadowCastingMode.Off,
                    receiveShadows = true,
                    worldBounds = new Bounds(Vector3.zero, Vector3.one * 1e5f),
                };
                foreach (var c in list)
                {
                    float d = Mathf.Sqrt(c.Bounds.SqrDistance(cp));
                    if (d > far) continue;
                    if (!GeometryUtility.TestPlanesAABB(_planes, c.Bounds)) continue;
                    float frac = d <= full ? 1f : Mathf.Lerp(1f, 0.25f, (d - full) / Mathf.Max(1f, far - full));
                    int count = Mathf.Clamp(Mathf.RoundToInt(c.M.Length * frac * effDensity), 0, c.M.Length);
                    rp.worldBounds = c.Bounds;
                    for (int start = 0; start < count; start += 1023)
                        Graphics.RenderMeshInstanced(rp, td.Mesh, 0, c.M, Mathf.Min(1023, count - start), start);
                }
            }
            DrawShrubs(cam, cp, effDensity, effDistance);
        }
    }
}
