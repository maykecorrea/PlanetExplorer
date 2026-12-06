using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Barreira de energia cósmica dos acessos da câmara do Colosso: visual (shader aditivo com trama hexagonal), colisor sólido,
    /// bloqueio no nav-grid e luz. Fecha subindo do chão (~0,7 s) e se dissolve hexágono a hexágono (~1,3 s) quando o Boss morre.
    /// Ao abrir, colisor e bloqueio de nav saem na hora (o jogador pode passar enquanto o campo ainda some).
    /// </summary>
    public sealed class CenarioCBossArenaBarrierView : MonoBehaviour
    {
        public const string ObjectName = "CenarioC_BossArena_ForceField";
        public const string ShaderName = "PlanetDiscover/KharDun/BossForceField";
        public const float CloseSeconds = 0.7f;
        public const float DissolveSeconds = 1.3f;
        const float FieldHeight = 6.2f;
        const float ColliderThickness = 1.0f;

        enum Phase { Hidden, Closing, Solid, Dissolving }

        sealed class Segment
        {
            public GameObject Root;
            public Renderer Wall;
            public BoxCollider Collider;
            public Light Light;
            public Material Mat;
            public Renderer Floor;
            public Material FloorMat;
        }

        WalkGridNavGraph _nav;
        readonly System.Collections.Generic.List<Segment> _segments = new System.Collections.Generic.List<Segment>();
        Phase _phase = Phase.Hidden;
        float _t;
        bool _solid;

        static readonly int FadeId = Shader.PropertyToID("_Fade");
        static readonly int DissolveId = Shader.PropertyToID("_Dissolve");

        /// <summary>Estado lógico: true enquanto a barreira impede a saída (inclui o fechar; não inclui o dissolver).</summary>
        public bool IsSolid => _solid;
        public bool IsVisible => _segments.Count > 0 && _segments[0].Root != null && _segments[0].Root.activeSelf;
        public bool ColliderEnabled
        {
            get
            {
                if (_segments.Count == 0) return false;
                foreach (var s in _segments) if (s.Collider == null || !s.Collider.enabled) return false;
                return true;
            }
        }
        public int SegmentCount => _segments.Count;

        public static CenarioCBossArenaBarrierView Ensure(Transform parent, WalkGridNavGraph nav)
        {
            var existing = parent != null ? parent.GetComponentInChildren<CenarioCBossArenaBarrierView>(true) : null;
            if (existing == null)
            {
                var go = new GameObject(ObjectName);
                if (parent != null) go.transform.SetParent(parent, false);
                existing = go.AddComponent<CenarioCBossArenaBarrierView>();
            }
            existing._nav = nav;
            existing.BuildIfNeeded();
            return existing;
        }

        void BuildIfNeeded()
        {
            if (_segments.Count > 0) return;
            var grid = KharDunCenarioCGridData.Build();
            for (int i = 0; i < KharDunCenarioCGridData.BossArenaGateCount; i++)
                _segments.Add(BuildSegment(grid, i));
            ApplyHidden();
        }

        Segment BuildSegment(KharDunCenarioCGridData grid, int gateIndex)
        {
            KharDunCenarioCGridData.GetBossArenaGate(gateIndex, out var gMinX, out var gMinY, out var gMaxX, out var gMaxY);
            var seg = new Segment();
            float ts = KharDunCenarioCGridData.TileSizeMeters;
            float x0 = KharDunCenarioCGridData.GridToWorldX(gMinX) - ts * 0.5f;
            float x1 = KharDunCenarioCGridData.GridToWorldX(gMaxX) + ts * 0.5f;
            float z0 = KharDunCenarioCGridData.GridToWorldZ(gMaxY) - ts * 0.5f;
            float z1 = KharDunCenarioCGridData.GridToWorldZ(gMinY) + ts * 0.5f;
            float cx = (x0 + x1) * 0.5f;
            float cz = (z0 + z1) * 0.5f;
            float depth = Mathf.Max(ts * 0.35f, Mathf.Abs(z1 - z0));
            float groundY = grid.GetWorldYAt(gMinX, (gMinY + gMaxY) / 2);

            seg.Root = new GameObject("ForceFieldVisual_Gate" + gateIndex);
            seg.Root.transform.SetParent(transform, false);
            seg.Root.transform.position = new Vector3(cx, groundY, cz);

            // Colisor sólido (invisível): sozinho define a parede física; o visual é só um plano fino.
            var colGo = new GameObject("ForceFieldCollider");
            colGo.transform.SetParent(seg.Root.transform, false);
            colGo.transform.localPosition = new Vector3(0f, FieldHeight * 0.5f, 0f);
            seg.Collider = colGo.AddComponent<BoxCollider>();
            seg.Collider.size = new Vector3(ColliderThickness, FieldHeight, depth);

            // Visual: um quad fino (uma camada aditiva, sem quina de caixa); as bordas suaves são feitas no shader.
            var wall = GameObject.CreatePrimitive(PrimitiveType.Quad);
            wall.name = "CosmicForceFieldWall";
            wall.transform.SetParent(seg.Root.transform, false);
            wall.transform.localPosition = new Vector3(0f, FieldHeight * 0.5f, 0f);
            wall.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); // normal em X: a trama corre em Z
            wall.transform.localScale = new Vector3(depth + 0.6f, FieldHeight, 1f);
            var prim = wall.GetComponent<Collider>();
            if (prim != null) Kill(prim);
            seg.Wall = wall.GetComponent<Renderer>();
            seg.Wall.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            seg.Wall.receiveShadows = false;

            // Anel/linha de brilho no chão, na base da barreira
            var floor = GameObject.CreatePrimitive(PrimitiveType.Quad);
            floor.name = "CosmicForceFieldFloorRing";
            floor.transform.SetParent(seg.Root.transform, false);
            floor.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            floor.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            floor.transform.localScale = new Vector3(3.4f, depth + 1.0f, 1f);
            var fprim = floor.GetComponent<Collider>();
            if (fprim != null) Kill(fprim);
            seg.Floor = floor.GetComponent<Renderer>();
            seg.Floor.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            seg.Floor.receiveShadows = false;

            Shader sh = Shader.Find(ShaderName);
            if (sh != null)
            {
                seg.Mat = new Material(sh) { name = "BossForceField_Runtime" };
                seg.FloorMat = new Material(sh) { name = "BossForceFieldFloor_Runtime" };
                foreach (var m in new[] { seg.Mat, seg.FloorMat })
                {
                    m.SetFloat("_Height", FieldHeight);
                    m.SetFloat("_BaseY", groundY);
                    m.SetFloat("_PlaneX", cx);
                    m.SetFloat("_CenterZ", cz);
                    m.SetFloat("_HalfWidth", depth * 0.5f);
                }
                seg.FloorMat.SetFloat("_Mode", 1f);
                seg.Wall.sharedMaterial = seg.Mat;
                seg.Floor.sharedMaterial = seg.FloorMat;
            }
            else
            {
                // Fallback legível (shader fora do build): véu translúcido simples.
                Shader fb = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                if (fb != null)
                {
                    seg.Mat = new Material(fb);
                    var tint = new Color(0.55f, 0.22f, 1.0f, 0.30f);
                    if (seg.Mat.HasProperty("_BaseColor")) seg.Mat.SetColor("_BaseColor", tint);
                    if (seg.Mat.HasProperty("_Color")) seg.Mat.SetColor("_Color", tint);
                    seg.Wall.sharedMaterial = seg.Mat;
                }
                if (seg.Floor != null) UnityEngine.Object.DestroyImmediate(seg.Floor.gameObject);
                seg.Floor = null;
            }

            var lightGo = new GameObject("ForceFieldLight");
            lightGo.transform.SetParent(seg.Root.transform, false);
            lightGo.transform.localPosition = new Vector3(-1.2f, 2.2f, 0f); // lado da câmara (oeste): ilumina o chão de quem está dentro
            seg.Light = lightGo.AddComponent<Light>();
            seg.Light.type = LightType.Point;
            seg.Light.color = new Color(0.66f, 0.34f, 1.0f);
            seg.Light.range = 11f;
            seg.Light.intensity = 0f;
            seg.Light.shadows = LightShadows.None;
            return seg;
        }

        void ForEachSegment(System.Action<Segment> a)
        {
            foreach (var s in _segments) a(s);
        }

        void SetLight(float intensity) => ForEachSegment(s => { if (s.Light != null) s.Light.intensity = intensity; });

        void ApplyHidden()
        {
            _phase = Phase.Hidden;
            ForEachSegment(sg =>
            {
                if (sg.Root != null) sg.Root.SetActive(false);
                if (sg.Collider != null) sg.Collider.enabled = false;
            });
        }

        void SetShader(float fade, float dissolve)
        {
            ForEachSegment(sg =>
            {
                foreach (var m in new[] { sg.Mat, sg.FloorMat })
                {
                    if (m == null) continue;
                    if (m.HasProperty(FadeId)) m.SetFloat(FadeId, fade);
                    if (m.HasProperty(DissolveId)) m.SetFloat(DissolveId, dissolve);
                }
            });
        }

        void ApplyNavBlock(bool blocked)
        {
            if (_nav == null) return;
            for (int i = 0; i < KharDunCenarioCGridData.BossArenaGateCount; i++)
            {
                KharDunCenarioCGridData.GetBossArenaGate(i, out var x0, out var y0, out var x1, out var y1);
                for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    _nav.SetPropBlocked(x, y, blocked);
            }
        }

        public void SetSolid(bool solid, bool instant = false)
        {
            BuildIfNeeded();
            if (_solid == solid && !instant) { if (solid) ApplyNavBlock(true); return; }
            _solid = solid;
            ApplyNavBlock(solid);

            if (solid)
            {
                ForEachSegment(sg => { sg.Root.SetActive(true); sg.Collider.enabled = true; });
                _t = instant ? 1f : 0f;
                _phase = instant ? Phase.Solid : Phase.Closing;
                SetShader(instant ? 1f : 0f, 0f);
                SetLight(instant ? 5.5f : 0f);
            }
            else
            {
                ForEachSegment(sg => sg.Collider.enabled = false); // quem está dentro pode sair assim que o Boss cai
                if (instant || !IsVisible) ApplyHidden();
                else { _t = 0f; _phase = Phase.Dissolving; }
            }
        }


        /// <summary>Auxílio de captura/teste no editor (sem Update): mostra o campo em um instante do fechar (fade) ou do dissolver.</summary>
        public void PreviewForCapture(float fade, float dissolve)
        {
            BuildIfNeeded();
            ForEachSegment(sg => { sg.Root.SetActive(true); if (sg.Collider != null) sg.Collider.enabled = false; });
            SetShader(fade, dissolve);
            SetLight(5.5f * Mathf.Clamp01(fade) * (1f - dissolve));
        }

        void Update()
        {
            if (_segments.Count == 0) return;
            float dt = Time.deltaTime;
            switch (_phase)
            {
                case Phase.Closing:
                    _t = Mathf.Min(1f, _t + dt / CloseSeconds);
                    SetShader(1f - (1f - _t) * (1f - _t), 0f);
                    SetLight(5.5f * _t);
                    if (_t >= 1f) _phase = Phase.Solid;
                    break;
                case Phase.Solid:
                    SetLight(5.5f + Mathf.Sin(Time.time * 3.2f) * 0.6f);
                    break;
                case Phase.Dissolving:
                    _t = Mathf.Min(1f, _t + dt / DissolveSeconds);
                    SetShader(1f, _t);
                    SetLight(5.5f * (1f - _t));
                    if (_t >= 1f) ApplyHidden();
                    break;
            }
        }

        void OnDestroy()
        {
            foreach (var sg in _segments) { if (sg.Mat != null) Kill(sg.Mat); if (sg.FloorMat != null) Kill(sg.FloorMat); }
        }

        static void Kill(Object o)
        {
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }
    }
}
