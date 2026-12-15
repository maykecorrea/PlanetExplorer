using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Fileira de ícones de status sobre a cabeça de uma unidade (herói, parceiro, monstro, chefe, unidades táticas).
    /// - Billboard em espaço do mundo (raiz própria, fora da hierarquia da unidade: não herda escala/rotação do modelo).
    /// - Até <see cref="MaxIcons"/> ícones por unidade: debuffs primeiro (controle pesado à esquerda), depois buffs menores.
    /// - Cada ícone: arte do efeito + aro na cor do elemento + varredura radial da duração + selo de stack (2..9) + pulso nos últimos 3 s.
    /// - Pop-in elástico ao nascer, fade/encolhe ao expirar; tamanho em tela quase constante (encolhe só bem longe).
    /// - Shader com ZTest Always: nunca fica atrás do modelo.
    /// Alimentado por <see cref="AetherStatusVfx3DController"/> (chama <see cref="Sync"/>); também se atualiza sozinho no LateUpdate.
    /// </summary>
    public sealed class StatusHeadIconRow : MonoBehaviour
    {
        public const int MaxIcons = 5;
        public const float TargetPixels = 52f;
        public const float UrgentSeconds = 3f;
        public const float PopInSeconds = 0.30f;
        public const float FadeOutSeconds = 0.28f;
        public const float MaxVisibleDistance = 140f;
        private const float BuffScale = 0.80f;
        private const string ShaderName = "PlanetDiscover/VFX/StatusHeadIcon";

        private sealed class Icon
        {
            public StatusEffectType Type;
            public StatusIconInfo Info;
            public GameObject Go;
            public MeshRenderer Renderer;
            public MaterialPropertyBlock Mpb;
            public float Age;
            public float DeathAge;
            public bool Dying;
            public float Remaining;
            public float Total;
            public int Stack = 1;
            public float SlotX;      // posição horizontal suavizada (em "slots")
            public bool SlotInit;
        }

        private CombatUnitState _unit;
        private Transform _root;
        private readonly List<Icon> _icons = new List<Icon>(MaxIcons);
        private readonly List<Icon> _dying = new List<Icon>(MaxIcons);
        private readonly List<StatusEffectType> _wantTypes = new List<StatusEffectType>(8);
        private readonly List<Renderer> _rendererScratch = new List<Renderer>(32);
        private float _headY = 2.2f;
        private bool _headInit;
        private float _headTimer;
        private float _clock;

        private static Mesh _quad;
        private static Material _mat;
        private static Texture2D _digits;
        private static Camera _cam;
        private static int _camFrame = -1;
        private static readonly int PropMain = Shader.PropertyToID("_MainTex");
        private static readonly int PropRim = Shader.PropertyToID("_Rim");
        private static readonly int PropFill = Shader.PropertyToID("_Fill");
        private static readonly int PropStack = Shader.PropertyToID("_Stack");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropPulse = Shader.PropertyToID("_Pulse");

        /// <summary>Ícones vivos (sem os que estão saindo).</summary>
        public int ActiveCount => _icons.Count;
        public int DyingCount => _dying.Count;
        public int ActiveDebuffCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _icons.Count; i++) if (!_icons[i].Info.IsBuff) n++;
                return n;
            }
        }
        public Transform RowRoot => _root;

        public static StatusHeadIconRow GetOrAdd(GameObject host, CombatUnitState unit)
        {
            if (host == null) return null;
            var row = host.GetComponent<StatusHeadIconRow>();
            if (row == null) row = host.AddComponent<StatusHeadIconRow>();
            row.Bind(unit);
            return row;
        }

        public void Bind(CombatUnitState unit)
        {
            if (!ReferenceEquals(_unit, unit)) ClearAll();
            _unit = unit;
            Sync();
        }

        public bool Has(StatusEffectType type)
        {
            for (int i = 0; i < _icons.Count; i++) if (_icons[i].Type == type) return true;
            return false;
        }

        public StatusEffectType TypeAt(int index) => _icons[index].Type;

        public int StackOf(StatusEffectType type)
        {
            for (int i = 0; i < _icons.Count; i++) if (_icons[i].Type == type) return _icons[i].Stack;
            return 0;
        }

        // ---------------------------------------------------------------- sincronização com o estado da unidade
        public void Sync()
        {
            _wantTypes.Clear();
            if (_unit != null && _unit.Statuses != null)
            {
                var list = _unit.Statuses;
                for (int i = 0; i < list.Count; i++)
                {
                    var s = list[i];
                    if (s == null || s.Type == StatusEffectType.None || s.RemainingSeconds <= 0f) continue;
                    if (!_wantTypes.Contains(s.Type)) _wantTypes.Add(s.Type);
                }
                // ordena por prioridade (debuffs críticos primeiro, buffs por último); lista pequena -> inserção
                for (int i = 1; i < _wantTypes.Count; i++)
                {
                    var k = _wantTypes[i];
                    int kp = StatusEffectIconCatalog.Priority(k);
                    int j = i - 1;
                    while (j >= 0 && StatusEffectIconCatalog.Priority(_wantTypes[j]) > kp) { _wantTypes[j + 1] = _wantTypes[j]; j--; }
                    _wantTypes[j + 1] = k;
                }
                if (_wantTypes.Count > MaxIcons) _wantTypes.RemoveRange(MaxIcons, _wantTypes.Count - MaxIcons);
            }

            // remove os que não são mais desejados
            for (int i = _icons.Count - 1; i >= 0; i--)
            {
                if (_wantTypes.Contains(_icons[i].Type)) continue;
                RemoveIcon(_icons[i], i);
            }

            // cria os novos e atualiza dados
            for (int w = 0; w < _wantTypes.Count; w++)
            {
                var type = _wantTypes[w];
                Icon ic = null;
                for (int i = 0; i < _icons.Count; i++) if (_icons[i].Type == type) { ic = _icons[i]; break; }
                if (ic == null)
                {
                    ic = CreateIcon(type);
                    if (ic == null) continue;
                    _icons.Add(ic);
                }
                float remaining = 0f;
                int stack = 0;
                var list = _unit.Statuses;
                for (int i = 0; i < list.Count; i++)
                {
                    var s = list[i];
                    if (s == null || s.Type != type || s.RemainingSeconds <= 0f) continue;
                    stack++;
                    if (s.RemainingSeconds > remaining) remaining = s.RemainingSeconds;
                }
                ic.Remaining = remaining;
                if (remaining > ic.Total) ic.Total = remaining;   // refresh maior reinicia a varredura
                ic.Stack = Mathf.Max(1, stack);
            }

            // mantém a ordem da lista = ordem desejada (para o layout)
            _icons.Sort(IconOrder);
        }

        private static readonly Comparison<Icon> IconOrder = (a, b) => a.Info.Priority.CompareTo(b.Info.Priority);

        private Icon CreateIcon(StatusEffectType type)
        {
            var info = StatusEffectIconCatalog.Get(type);
            if (info == null) return null;
            EnsureRoot();
            var go = new GameObject("StatusIcon_" + type);
            go.transform.SetParent(_root, false);
            go.layer = gameObject.layer;
            if (!Application.isPlaying) go.hideFlags = HideFlags.DontSave;
            go.AddComponent<MeshFilter>().sharedMesh = GetQuad();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            mr.allowOcclusionWhenDynamic = false;

            var icon = new Icon { Type = type, Info = info, Go = go, Renderer = mr, Mpb = new MaterialPropertyBlock() };
            var tex = StatusEffectIconCatalog.LoadTexture(type);
            icon.Mpb.SetTexture(PropMain, tex != null ? tex : Texture2D.whiteTexture);
            icon.Mpb.SetColor(PropRim, StatusEffectIconCatalog.RimColor(info.Rim));
            icon.Mpb.SetFloat(PropFill, 0f);
            icon.Mpb.SetFloat(PropStack, 0f);
            icon.Mpb.SetFloat(PropAlpha, 0f);
            icon.Mpb.SetFloat(PropPulse, 0f);
            mr.SetPropertyBlock(icon.Mpb);
            go.transform.localScale = Vector3.zero;
            return icon;
        }

        private void RemoveIcon(Icon ic, int indexInIcons)
        {
            _icons.RemoveAt(indexInIcons);
            if (!Application.isPlaying)
            {
                DestroyNow(ic.Go);
                return;
            }
            ic.Dying = true;
            ic.DeathAge = 0f;
            _dying.Add(ic);
        }

        private void ClearAll()
        {
            for (int i = 0; i < _icons.Count; i++) DestroyNow(_icons[i].Go);
            for (int i = 0; i < _dying.Count; i++) DestroyNow(_dying[i].Go);
            _icons.Clear();
            _dying.Clear();
        }

        // ---------------------------------------------------------------- animação + posicionamento
        private void LateUpdate() => Tick(Time.unscaledDeltaTime); // continua animando na Pausa Tática

        /// <summary>Avança animação/posição por dt (LateUpdate chama com o delta real; capturas em edit mode chamam com passos fixos).</summary>
        public void Tick(float dt)
        {
            if (_unit == null) return;
            Sync();
            _clock += dt;
            if (_root == null || (_icons.Count == 0 && _dying.Count == 0)) return;

            UpdateHeadHeight(dt);
            Camera cam = GetCamera();
            Vector3 anchor = transform.position + Vector3.up * _headY;
            float dist = cam != null ? Vector3.Distance(cam.transform.position, anchor) : 12f;
            bool visible = cam != null ? dist < MaxVisibleDistance : true;
            _root.gameObject.SetActive(visible && gameObject.activeInHierarchy);
            if (!visible) return;

            float size = ComputeWorldSize(cam, dist);
            Quaternion face = cam != null ? cam.transform.rotation : Quaternion.identity;
            Vector3 right = cam != null ? cam.transform.right : Vector3.right;
            Vector3 up = cam != null ? cam.transform.up : Vector3.up;
            _root.position = anchor;
            _root.rotation = Quaternion.identity;

            float gap = 1.10f;
            int n = _icons.Count;
            for (int i = 0; i < n; i++)
            {
                var ic = _icons[i];
                ic.Age += dt;
                float target = (i - (n - 1) * 0.5f) * gap;
                if (!ic.SlotInit) { ic.SlotX = target; ic.SlotInit = true; }
                else ic.SlotX = Mathf.Lerp(ic.SlotX, target, 1f - Mathf.Exp(-16f * dt));

                float pop = Mathf.Clamp01(ic.Age / PopInSeconds);
                float scale = ElasticOut(pop);
                float alpha = Mathf.Clamp01(ic.Age / 0.12f);
                float baseSize = size * (ic.Info.IsBuff ? BuffScale : 1f);
                float bob = Mathf.Sin(_clock * 2.6f + i * 0.9f) * 0.035f * size;
                Place(ic, anchor + right * (ic.SlotX * size) + up * (bob + (ic.Info.IsBuff ? -0.06f * size : 0f)), face, baseSize * scale);
                Paint(ic, alpha);
            }

            for (int i = _dying.Count - 1; i >= 0; i--)
            {
                var ic = _dying[i];
                ic.DeathAge += dt;
                float k = Mathf.Clamp01(ic.DeathAge / FadeOutSeconds);
                if (k >= 1f || ic.Go == null)
                {
                    DestroyNow(ic.Go);
                    _dying.RemoveAt(i);
                    continue;
                }
                float scale = Mathf.Lerp(1f, 0.55f, k * k);
                float baseSize = size * (ic.Info.IsBuff ? BuffScale : 1f);
                Place(ic, anchor + right * (ic.SlotX * size) + up * (k * 0.35f * size), face, baseSize * scale);
                ic.Mpb.SetFloat(PropAlpha, 1f - k);
                ic.Renderer.SetPropertyBlock(ic.Mpb);
            }
        }

        private static void Place(Icon ic, Vector3 pos, Quaternion face, float size)
        {
            var t = ic.Go.transform;
            t.position = pos;
            t.rotation = face;
            t.localScale = new Vector3(size, size, 1f);
        }

        private static void Paint(Icon ic, float alpha)
        {
            float fill = ic.Total > 0.1f ? 1f - Mathf.Clamp01(ic.Remaining / ic.Total) : 0f;
            float pulse = (ic.Remaining > 0f && ic.Remaining <= UrgentSeconds && ic.Total > UrgentSeconds + 0.5f)
                ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f)
                : 0f;
            ic.Mpb.SetFloat(PropFill, fill);
            ic.Mpb.SetFloat(PropStack, ic.Stack);
            ic.Mpb.SetFloat(PropAlpha, alpha);
            ic.Mpb.SetFloat(PropPulse, pulse);
            ic.Renderer.SetPropertyBlock(ic.Mpb);
        }

        /// <summary>Tamanho em metros do ícone: ~52 px em tela (constante), encolhendo só além de ~25 m; com limites para não sumir/estourar.</summary>
        public static float ComputeWorldSize(Camera cam, float dist)
        {
            float screenH = Screen.height > 0 ? Screen.height : 1080f;
            float px = TargetPixels * Mathf.Clamp(screenH / 1080f, 0.6f, 1.6f);
            px *= Mathf.Lerp(1f, 0.55f, Mathf.InverseLerp(25f, 70f, dist));
            float worldPerPx;
            if (cam == null) worldPerPx = 0.012f;
            else if (cam.orthographic) worldPerPx = 2f * cam.orthographicSize / screenH;
            else worldPerPx = 2f * Mathf.Max(0.5f, dist) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / screenH;
            return Mathf.Clamp(px * worldPerPx, 0.30f, 1.80f);
        }

        private static float ElasticOut(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            const float c4 = 2f * Mathf.PI / 3f;
            return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
        }

        // ---------------------------------------------------------------- altura da cabeça
        private void UpdateHeadHeight(float dt)
        {
            _headTimer -= dt;
            if (_headTimer <= 0f)
            {
                _headTimer = 0.5f;
                float target = MeasureTopLocalY();
                if (!_headInit) { _headY = target; _headInit = true; }
                else _headY = Mathf.Lerp(_headY, target, 0.35f);
            }
        }

        /// <summary>Topo do modelo acima do pivô da unidade (ignora VFX/auras/sombras), com folga para barras de vida; limitado a 1,2–6,5 m.</summary>
        private float MeasureTopLocalY()
        {
            float baseY = transform.position.y;
            float top = float.NegativeInfinity;
            _rendererScratch.Clear();
            GetComponentsInChildren(false, _rendererScratch);
            for (int i = 0; i < _rendererScratch.Count; i++)
            {
                var r = _rendererScratch[i];
                if (r == null || !r.enabled) continue;
                if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
                if (IsVfxRenderer(r)) continue;
                float y = r.bounds.max.y;
                if (y > top) top = y;
            }
            _rendererScratch.Clear();
            float local = float.IsNegativeInfinity(top) ? 1.9f : top - baseY;
            return Mathf.Clamp(local, 1.2f, 6.5f) + 0.55f;
        }

        private static bool IsVfxRenderer(Renderer r)
        {
            for (var t = r.transform; t != null; t = t.parent)
            {
                string n = t.name;
                if (string.Equals(n, PlanetDiscover.Presentation.Characters.ModularAvatarEquipmentAssembler.EquippedMeshesRootName, StringComparison.Ordinal) ||
                    n.StartsWith("ModularSocket_", StringComparison.Ordinal) ||
                    n.StartsWith("EquippedWeapon_", StringComparison.Ordinal) ||
                    n.StartsWith("EquippedShield_", StringComparison.Ordinal) ||
                    n.StartsWith("EquippedBow_", StringComparison.Ordinal) ||
                    n.StartsWith("AetherStatusVfx3DRoot", StringComparison.Ordinal) || n.StartsWith("StatusIcon_", StringComparison.Ordinal) ||
                    n.IndexOf("Aura", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Vfx", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Shadow", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Telegraph", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Glow", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Halo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Mist", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Decal", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- ciclo de vida
        private void EnsureRoot()
        {
            if (_root != null) return;
            var go = new GameObject("StatusHeadIcons_" + gameObject.name);
            if (!Application.isPlaying) go.hideFlags = HideFlags.DontSave;
            go.layer = gameObject.layer;
            _root = go.transform;
            _root.position = transform.position + Vector3.up * _headY;
        }

        private void OnEnable()
        {
            if (_root != null) _root.gameObject.SetActive(true);
        }

        private void OnDisable()
        {
            if (_root != null) _root.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_root != null) DestroyNow(_root.gameObject);
            _root = null;
            _icons.Clear();
            _dying.Clear();
        }

        private static void DestroyNow(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        // ---------------------------------------------------------------- recursos estáticos
        private static Camera GetCamera()
        {
            if (_camFrame == Time.frameCount && _cam != null) return _cam;
            _camFrame = Time.frameCount;
            var c = Camera.main;
            if (c == null || !c.isActiveAndEnabled)
            {
                c = null;
                var all = Camera.allCameras;
                for (int i = 0; i < all.Length; i++)
                    if (all[i] != null && all[i].isActiveAndEnabled && all[i].cameraType == CameraType.Game) { c = all[i]; break; }
            }
            _cam = c;
            return _cam;
        }

        private static Mesh GetQuad()
        {
            if (_quad != null) return _quad;
            _quad = new Mesh { name = "pd_status_icon_quad", hideFlags = HideFlags.HideAndDontSave };
            _quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
            _quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            _quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            _quad.RecalculateBounds();
            _quad.bounds = new Bounds(Vector3.zero, new Vector3(1f, 1f, 0.2f));
            return _quad;
        }

        private static Material GetMaterial()
        {
            if (_mat != null) return _mat;
            Shader sh = Resources.Load<Shader>("Shaders/VFX/PD_StatusHeadIcon")
                        ?? Shader.Find(ShaderName)
                        ?? Shader.Find("Universal Render Pipeline/Unlit")
                        ?? Shader.Find("Sprites/Default");
            _mat = new Material(sh) { name = "pd_status_head_icon", hideFlags = HideFlags.HideAndDontSave };
            _mat.renderQueue = 3200;
            _mat.SetTexture("_DigitTex", GetDigitAtlas());
            return _mat;
        }

        private static readonly string[] Glyphs =
        {
            "01110,10001,10011,10101,11001,10001,01110", // 0
            "00100,01100,00100,00100,00100,00100,01110", // 1
            "01110,10001,00001,00010,00100,01000,11111", // 2
            "11110,00001,00001,01110,00001,00001,11110", // 3
            "00010,00110,01010,10010,11111,00010,00010", // 4
            "11111,10000,11110,00001,00001,10001,01110", // 5
            "00110,01000,10000,11110,10001,10001,01110", // 6
            "11111,00001,00010,00100,01000,01000,01000", // 7
            "01110,10001,10001,01110,10001,10001,01110", // 8
            "01110,10001,10001,01111,00001,00010,01100"  // 9
        };

        /// <summary>Atlas procedural 10 células (20x28 px cada, fonte 5x7 ampliada 4x) com os dígitos do selo de stack.</summary>
        public static Texture2D GetDigitAtlas()
        {
            if (_digits != null) return _digits;
            const int cw = 20, ch = 28, scale = 4;
            var tex = new Texture2D(cw * 10, ch, TextureFormat.RGBA32, false)
            {
                name = "pd_status_digits",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            var px = new Color32[cw * 10 * ch];
            var black = new Color32(0, 0, 0, 255);
            for (int i = 0; i < px.Length; i++) px[i] = black;
            var white = new Color32(255, 255, 255, 255);
            for (int d = 0; d < 10; d++)
            {
                string[] rows = Glyphs[d].Split(',');
                for (int row = 0; row < 7; row++)
                    for (int col = 0; col < 5; col++)
                    {
                        if (rows[row][col] != '1') continue;
                        for (int sy = 0; sy < scale; sy++)
                            for (int sx = 0; sx < scale; sx++)
                            {
                                int x = d * cw + col * scale + sx;
                                int y = (ch - 1) - (row * scale + sy); // textura: y=0 embaixo
                                px[y * (cw * 10) + x] = white;
                            }
                    }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _digits = tex;
            return _digits;
        }
    }
}
