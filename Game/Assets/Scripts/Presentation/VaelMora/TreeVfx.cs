using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// VFX da Árvore Ancestral com a arte do Mayke (Resources/Textures/VFX/Tree, slots de import_tree_vfx.py) num quad pré-multiplicado
    /// (PD_TreeSprite). Orçamento de intensidade: a soma das camadas ativas é limitada (<see cref="IntensityBudget"/>) e o shader
    /// comprime o pico por matiz (<see cref="Peak"/>), para o bloom do URP não lavar tudo em branco (padrão fx/colosso-power-aaa).
    /// </summary>
    public sealed class TreeVfx : MonoBehaviour
    {
        public const string TextureFolder = "Textures/VFX/Tree/";
        public const string ShaderResource = "Shaders/VFX/Tree/PD_TreeSprite";
        public const float IntensityBudget = 9f, Peak = 1.4f, MaxLayerIntensity = 2.2f;

        /// <summary>Slots com placeholder procedural (arte com defeito; o Mayke refaz) — mesmo nome, troca só o PNG.</summary>
        public static readonly string[] PlaceholderSlots = { "tree_leaf_dust", "tree_leaf_ring", "tree_leaf_decay", "tree_leaf_target", "tree_call_seed", "tree_tide_splash" };
        /// <summary>Lança única recortada de z1/Glass_spears (placeholder até a arte dedicada).</summary>
        public const string SpearSlot = "tree_esp_spear";

        public enum Facing { Ground, Billboard, Beam, Fixed }

        public sealed class Fx
        {
            public string Slot; public Transform T; public MeshRenderer R; public float Age, Life, FadeIn = 0.12f, FadeOut = 0.3f;
            public float SizeFrom = 1f, SizeTo = 1f, Aspect = 1f, Spin, UvFrom = 1f, UvTo = 1f, Intensity = 1f; public Color Tint = Color.white;
            public Facing Face; public Vector3 A, B; public float Width; public Transform Follow; public bool Alive;
            public float Fade01 => Mathf.Clamp01(Age / Mathf.Max(1e-3f, FadeIn)) * Mathf.Clamp01((Life - Age) / Mathf.Max(1e-3f, FadeOut));
        }

        private static TreeVfx _inst;
        private static Mesh _quad;
        private readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();
        private readonly List<Fx> _active = new List<Fx>();
        private readonly Stack<Fx> _pool = new Stack<Fx>();
        private MaterialPropertyBlock _mpb;
        public static float LastBudgetScale { get; private set; } = 1f;
        public static int ActiveCount => _inst != null ? _inst._active.Count : 0;
        public Camera Cam;

        public static TreeVfx Ensure(Transform parent)
        {
            if (_inst != null) return _inst;
            var go = new GameObject("TreeVfx");
            if (parent != null) go.transform.SetParent(parent, false);
            _inst = go.AddComponent<TreeVfx>();
            return _inst;
        }

        private void OnDestroy() { if (_inst == this) _inst = null; }

        public static bool HasSlot(string slot) => Resources.Load<Texture2D>(TextureFolder + slot) != null;

        private Material Mat(string slot)
        {
            if (_mats.TryGetValue(slot, out var m)) return m;
            var sh = Resources.Load<Shader>(ShaderResource) ?? Shader.Find("PlanetDiscover/VFX/TreeSprite") ?? Shader.Find("Universal Render Pipeline/Unlit");
            m = new Material(sh) { name = "tree_" + slot };
            var tex = Resources.Load<Texture2D>(TextureFolder + slot);
            if (tex != null) { tex.wrapMode = TextureWrapMode.Clamp; m.SetTexture("_MainTex", tex); m.SetTexture("_BaseMap", tex); }
            m.SetFloat("_Peak", Peak);
            _mats[slot] = m; return m;
        }

        private static Mesh Quad()
        {
            if (_quad != null) return _quad;
            _quad = new Mesh { name = "tree_quad" };
            _quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
            _quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            _quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _quad.RecalculateBounds(); _quad.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
            return _quad;
        }

        public Fx Spawn(string slot, Vector3 pos, float size, Color tint, float life, Facing face = Facing.Billboard, float intensity = 1f)
        {
            var fx = _pool.Count > 0 ? _pool.Pop() : NewFx();
            fx.Slot = slot; fx.Age = 0f; fx.Life = life; fx.FadeIn = Mathf.Min(0.12f, life * 0.3f); fx.FadeOut = Mathf.Min(0.35f, life * 0.4f);
            fx.SizeFrom = fx.SizeTo = size; fx.Aspect = 1f; fx.Spin = 0f; fx.UvFrom = fx.UvTo = 1f; fx.Tint = tint; fx.Face = face; fx.Follow = null;
            fx.Intensity = Mathf.Min(MaxLayerIntensity, intensity); fx.Alive = true;
            fx.T.gameObject.SetActive(true); fx.T.position = pos; fx.R.sharedMaterial = Mat(slot);
            fx.T.rotation = face == Facing.Ground ? Quaternion.Euler(90f, Random.Range(0f, 360f), 0f) : Quaternion.identity;
            _active.Add(fx); Apply(fx);
            return fx;
        }

        /// <summary>Feixe/quad esticado de A até B com largura fixa, virado para a câmera em torno do eixo.</summary>
        public Fx SpawnBeam(string slot, Vector3 a, Vector3 b, float width, Color tint, float life, float intensity = 1f)
        {
            var fx = Spawn(slot, (a + b) * 0.5f, width, tint, life, Facing.Beam, intensity);
            fx.A = a; fx.B = b; fx.Width = width; Apply(fx);
            return fx;
        }

        public void Kill(Fx fx) { if (fx != null && fx.Alive) fx.Age = Mathf.Max(fx.Age, fx.Life - fx.FadeOut); }

        private Fx NewFx()
        {
            var go = new GameObject("tree_fx"); go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = Quad();
            var r = go.AddComponent<MeshRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return new Fx { T = go.transform, R = r };
        }

        private void LateUpdate() => Step(Time.deltaTime);

        /// <summary>Avança os efeitos (público para captura/teste em editor).</summary>
        public void Step(float dt)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            float total = 0f;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var fx = _active[i];
                fx.Age += dt;
                if (fx.Age >= fx.Life) { fx.Alive = false; fx.T.gameObject.SetActive(false); _active.RemoveAt(i); _pool.Push(fx); continue; }
                total += fx.Intensity * fx.Fade01;
            }
            LastBudgetScale = total > IntensityBudget ? IntensityBudget / total : 1f;
            foreach (var fx in _active) Apply(fx);
        }

        private void Apply(Fx fx)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            float k = Mathf.Clamp01(fx.Age / Mathf.Max(1e-3f, fx.Life));
            float size = Mathf.Lerp(fx.SizeFrom, fx.SizeTo, 1f - (1f - k) * (1f - k));
            var cam = Cam != null ? Cam : Camera.main;
            if (fx.Follow != null) fx.T.position = fx.Follow.position;
            switch (fx.Face)
            {
                case Facing.Ground:
                    fx.T.localScale = new Vector3(size, size * fx.Aspect, 1f);
                    if (fx.Spin != 0f) fx.T.Rotate(0f, 0f, fx.Spin * Time.deltaTime, Space.Self);
                    break;
                case Facing.Billboard:
                    if (cam != null) fx.T.rotation = Quaternion.LookRotation(fx.T.position - cam.transform.position) * Quaternion.Euler(0f, 0f, fx.Spin * fx.Age);
                    fx.T.localScale = new Vector3(size, size * fx.Aspect, 1f);
                    break;
                case Facing.Beam:
                {
                    var axis = fx.B - fx.A; float len = axis.magnitude; if (len < 1e-3f) break;
                    fx.T.position = (fx.A + fx.B) * 0.5f;
                    var toCam = cam != null ? (cam.transform.position - fx.T.position) : Vector3.up;
                    var right = axis / len; var normal = Vector3.ProjectOnPlane(toCam, right).normalized; if (normal.sqrMagnitude < 1e-4f) normal = Vector3.up;
                    fx.T.localScale = new Vector3(len, fx.Width * Mathf.Lerp(fx.SizeFrom, fx.SizeTo, k) / Mathf.Max(1e-3f, fx.SizeFrom), 1f);
                    // eixo X local do quad ao longo do feixe
                    fx.T.rotation = Quaternion.LookRotation(-normal, Vector3.Cross(right, -normal));
                    break;
                }
            }
            fx.R.GetPropertyBlock(_mpb);
            _mpb.SetColor("_TintColor", fx.Tint);
            _mpb.SetFloat("_Fade", fx.Fade01);
            _mpb.SetFloat("_Intensity", fx.Intensity * LastBudgetScale);
            _mpb.SetFloat("_UVScale", Mathf.Lerp(fx.UvFrom, fx.UvTo, k));
            fx.R.SetPropertyBlock(_mpb);
        }
    }
}
