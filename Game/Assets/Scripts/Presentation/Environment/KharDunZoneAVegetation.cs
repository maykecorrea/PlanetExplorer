using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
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
            for (int t = 0; t < Types.Length && t < perType.Count; t++)
            {
                var map = new Dictionary<long, List<Instance>>();
                foreach (var i in perType[t])
                {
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
                    var c = new Chunk { M = new Matrix4x4[l.Count] };
                    Vector3 mn = Vector3.positiveInfinity, mx = Vector3.negativeInfinity;
                    var heightField = new KharDunZoneAHeightField(KharDunCenarioAGridData.Build());
                    const int groundMask = ~((1 << 2) | (1 << 4));
                    for (int i = 0; i < l.Count; i++)
                    {
                        var ins = l[i];
                        // Garante que cada planta/arbusto fique firmemente assentado no solo real (nunca flutuando como origami)
                        float groundY = KharDunPhase1SkylineRules.LoweredOuterHeight(ins.Pos.x, ins.Pos.z, heightField.HeightAt(ins.Pos.x, ins.Pos.z));
                        if (Physics.Raycast(new Vector3(ins.Pos.x, groundY + 12f, ins.Pos.z), Vector3.down, out var gHit, 28f, groundMask, QueryTriggerInteraction.Ignore))
                            groundY = Mathf.Min(groundY, gHit.point.y);
                        ins.Pos.y = groundY - 0.06f;
                        float tx = Mathf.Clamp(ins.TiltX, -10f, 10f);
                        float tz = Mathf.Clamp(ins.TiltZ, -10f, 10f);
                        c.M[i] = Matrix4x4.TRS(ins.Pos, Quaternion.Euler(tx, ins.Yaw, tz), Vector3.one * ins.Scale);
                        mn = Vector3.Min(mn, ins.Pos); mx = Vector3.Max(mx, ins.Pos);
                    }
                    var b = new Bounds(); b.SetMinMax(mn - Vector3.one * 2.5f, mx + Vector3.one * 2.5f);
                    c.Bounds = b;
                    chunks.Add(c);
                }
                _chunks[t] = chunks;
            }
            PrepareShrubs();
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
            if (gameObject.scene.IsValid() && cam.scene.IsValid() && cam.scene != gameObject.scene) return;
            Draw(cam);
        }

        public void Draw(Camera cam)
        {
            EnsureBuilt();
            if (_chunks == null) return;
            GeometryUtility.CalculateFrustumPlanes(cam, _planes);
            Vector3 cp = cam.transform.position;
            for (int t = 0; t < Types.Length && t < _chunks.Length; t++)
            {
                var td = Types[t];
                var list = _chunks[t];
                if (td == null || td.Mesh == null || td.Material == null || list == null) continue;
                float far = td.DrawDistance * DistanceScale, full = td.FullDensityDistance * DistanceScale;
                var rp = new RenderParams(td.Material)
                {
                    camera = cam,
                    layer = gameObject.layer,
                    shadowCastingMode = td.CastShadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
                    receiveShadows = true,
                    worldBounds = new Bounds(Vector3.zero, Vector3.one * 1e5f),
                };
                foreach (var c in list)
                {
                    float d = Mathf.Sqrt(c.Bounds.SqrDistance(cp));
                    if (d > far) continue;
                    if (!GeometryUtility.TestPlanesAABB(_planes, c.Bounds)) continue;
                    float frac = d <= full ? 1f : Mathf.Lerp(1f, 0.25f, (d - full) / Mathf.Max(1f, far - full));
                    int count = Mathf.Clamp(Mathf.RoundToInt(c.M.Length * frac * DensityScale), 0, c.M.Length);
                    rp.worldBounds = c.Bounds;
                    for (int start = 0; start < count; start += 1023)
                        Graphics.RenderMeshInstanced(rp, td.Mesh, 0, c.M, Mathf.Min(1023, count - start), start);
                }
            }
            DrawShrubs(cam, cp);
        }
    }
}
