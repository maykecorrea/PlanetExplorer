using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PlanetDiscover.Presentation
{
    public enum KharDunLandmarkKind { Crystal = 0, Pillar = 1, Gate = 2, Statue = 3, Tree = 4, Building = 5 }

    /// <summary>Marco do cenário (cristal, pilar, portal...) em coordenadas de mundo, usado nas silhuetas 3D leves do mapa de área.</summary>
    public struct KharDunMapLandmark
    {
        public KharDunLandmarkKind Kind;
        public float WorldX;
        public float WorldZ;
        /// <summary>Meia-largura da pegada, em metros.</summary>
        public float Radius;
        /// <summary>Altura real, em metros.</summary>
        public float Height;
    }

    /// <summary>
    /// Fontes que conhecem seus marcos explicitamente (opcional). Sem isso o mapa deriva os marcos da geometria real da cena
    /// (<see cref="KharDunMapLandmarks.ScanScene"/>), então qualquer área/planeta que use o mesmo mapa ganha as silhuetas.
    /// </summary>
    public interface IKharDunMinimapLandmarkSource
    {
        void CollectLandmarks(List<KharDunMapLandmark> into);
    }

    /// <summary>Descoberta de marcos pela geometria da cena + sprites procedurais de silhueta (sem arte reciclada).</summary>
    public static class KharDunMapLandmarks
    {
        public const int MaxLandmarks = 160;
        private const float ClusterMeters = 2.0f;

        private static readonly string[][] Keywords =
        {
            /* Crystal  */ new[] { "crystal", "cristal", "shard", "destino" },
            /* Pillar   */ new[] { "pillar", "pilar", "column", "coluna", "stalag", "estalag", "pylon" },
            /* Gate     */ new[] { "gate", "portal", "portao", "portão", "arch", "arco", "door", "porta", "entrance" },
            /* Statue   */ new[] { "statue", "estatua", "estátua", "obelisk", "obelisco", "monolith", "monolito", "totem", "altar", "sword", "tablet", "inscription" },
            /* Tree     */ new[] { "tree", "arvore", "árvore" },
            /* Building */ new[] { "tower", "torre", "house", "casa", "hut", "building", "predio", "prédio", "forge", "forja", "castle", "castelo", "fort", "shelter", "abrigo", "ship", "nave" },
        };

        private static readonly string[] Reject =
        {
            "light", "luz", "glow", "particle", "icon", "marker", "minimap", "beam", "hero", "player", "enemy", "inimigo",
            "pickup", "drop", "loot", "hint", "halo", "fx", "vfx", "decal", "shadow", "sombra", "ui_", "hud"
        };

        /// <summary>Classifica um nome (e os nomes dos pais) em um tipo de marco; false se não parecer um marco.</summary>
        public static bool TryClassify(string name, out KharDunLandmarkKind kind)
        {
            kind = KharDunLandmarkKind.Pillar;
            if (string.IsNullOrEmpty(name)) return false;
            for (int i = 0; i < Reject.Length; i++)
                if (name.IndexOf(Reject[i], StringComparison.OrdinalIgnoreCase) >= 0) return false;
            for (int k = 0; k < Keywords.Length; k++)
            {
                var words = Keywords[k];
                for (int w = 0; w < words.Length; w++)
                {
                    if (HasWord(name, words[w])) { kind = (KharDunLandmarkKind)k; return true; }
                }
            }
            return false;
        }

        // Palavra no início do nome ou depois de separador/maiúscula (evita "street" casar com "tree").
        private static bool HasWord(string s, string word)
        {
            int from = 0;
            while (from < s.Length)
            {
                int idx = s.IndexOf(word, from, StringComparison.OrdinalIgnoreCase);
                if (idx < 0) return false;
                if (idx == 0 || !char.IsLetter(s[idx - 1]) || char.IsUpper(s[idx])) return true;
                from = idx + 1;
            }
            return false;
        }

        /// <summary>Junta pedaços do mesmo objeto (mesmo tipo, a menos de ~2 m) numa única pegada.</summary>
        public static void AddClustered(Dictionary<long, KharDunMapLandmark> into, KharDunLandmarkKind kind, Bounds b)
        {
            int cx = Mathf.FloorToInt(b.center.x / ClusterMeters);
            int cz = Mathf.FloorToInt(b.center.z / ClusterMeters);
            long key = ((long)(int)kind << 56) ^ ((long)(cx & 0xFFFFFFF) << 28) ^ (long)(cz & 0xFFFFFFF);
            float r = Mathf.Max(b.extents.x, b.extents.z);
            float h = b.size.y;
            if (into.TryGetValue(key, out var old))
            {
                old.Radius = Mathf.Max(old.Radius, r);
                old.Height = Mathf.Max(old.Height, h);
                into[key] = old;
            }
            else
            {
                into[key] = new KharDunMapLandmark { Kind = kind, WorldX = b.center.x, WorldZ = b.center.z, Radius = r, Height = h };
            }
        }

        private const int MaxAncestorLevels = 6;
        private const int MaxRenderersPerProp = 24;

        private struct PropAcc { public KharDunLandmarkKind Kind; public Bounds Bounds; public int Count; }

        /// <summary>
        /// Varre os renderers ativos da cena e agrupa por PROP: sobe a hierarquia (até 6 níveis) até achar o ancestral cujo nome é de um marco
        /// (ex.: "prop_crystal_cluster_5x_03", "prop_stalagmite_a", "cave_entrance_arch_khardun", "cristal_destino_01").
        /// Posição, pegada e altura vêm dos bounds reais dos renderers. Maiores primeiro, até <see cref="MaxLandmarks"/>.
        /// </summary>
        public static void ScanScene(Rect worldXZ, List<KharDunMapLandmark> into)
        {
            into.Clear();
            var props = new Dictionary<int, PropAcc>();
            var renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || !r.enabled) continue;
                var b = r.bounds;
                if (!worldXZ.Contains(new Vector2(b.center.x, b.center.z))) continue;
                var t = r.transform;
                for (int lvl = 0; lvl <= MaxAncestorLevels && t != null; lvl++, t = t.parent)
                {
                    if (!TryClassify(t.name, out var kind)) continue;
                    int id = Unity67IdCompat.LegacyInstanceId(t);
                    if (props.TryGetValue(id, out var acc)) { acc.Bounds.Encapsulate(b); acc.Count++; props[id] = acc; }
                    else props[id] = new PropAcc { Kind = kind, Bounds = b, Count = 1 };
                    break;
                }
            }
            foreach (var kv in props)
            {
                var a = kv.Value;
                if (a.Count > MaxRenderersPerProp) continue;                       // raiz de grupo (ex.: "...GatePylons"), não um prop
                if (a.Bounds.extents.x > 14f || a.Bounds.extents.z > 14f) continue; // cenário inteiro, não marco
                float rad = Mathf.Max(a.Bounds.extents.x, a.Bounds.extents.z);
                if (rad < 0.25f || a.Bounds.size.y < 0.5f || a.Bounds.size.y > 60f) continue;
                into.Add(new KharDunMapLandmark { Kind = a.Kind, WorldX = a.Bounds.center.x, WorldZ = a.Bounds.center.z, Radius = rad, Height = a.Bounds.size.y });
            }
            Finish(into);
        }

        /// <summary>Corta no limite e ordena do fundo (norte) para a frente (sul), para o pintor desenhar certo.</summary>
        public static void Finish(List<KharDunMapLandmark> into)
        {
            if (into.Count > MaxLandmarks)
            {
                into.Sort((a, b) => (b.Radius * b.Height).CompareTo(a.Radius * a.Height));
                into.RemoveRange(MaxLandmarks, into.Count - MaxLandmarks);
            }
            into.Sort((a, b) => b.WorldZ.CompareTo(a.WorldZ));
        }

        // ===== Sprites procedurais (silhueta branca/cinza; a cor entra pelo tint do Image) =====
        private static readonly Sprite[] SilCache = new Sprite[6];
        private static Sprite _vignette;

        public static Sprite Silhouette(KharDunLandmarkKind kind)
        {
            int i = (int)kind;
            if (SilCache[i] != null) return SilCache[i];
            const int W = 64, H = 96;
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                    float a = 0f, br = 1f;
                    // 2x2 supersampling para borda suave
                    int hit = 0; float brSum = 0f;
                    for (int sy = 0; sy < 2; sy++)
                        for (int sx = 0; sx < 2; sx++)
                        {
                            float uu = u + (sx - 0.5f) * 0.5f / W, vv = v + (sy - 0.5f) * 0.5f / H;
                            if (Shape(kind, uu, vv, out float b)) { hit++; brSum += b; }
                        }
                    a = hit / 4f;
                    br = hit > 0 ? brSum / hit : 1f;
                    byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(br * 255f), 0, 255);
                    px[y * W + x] = new Color32(g, g, g, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "PD_MapSil_" + kind };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0f), 100f);
            sp.name = tex.name;
            SilCache[i] = sp;
            return sp;
        }

        // v = 0 na base, 1 no topo. Devolve se o ponto é sólido e o brilho (faceta clara/escura).
        private static bool Shape(KharDunLandmarkKind kind, float u, float v, out float br)
        {
            br = 1f;
            switch (kind)
            {
                case KharDunLandmarkKind.Crystal:
                {
                    if (InPoly(u, v, Main)) { br = u < 0.50f ? 0.72f : 1f; return true; }
                    if (InPoly(u, v, Left)) { br = 0.62f; return true; }
                    if (InPoly(u, v, Right)) { br = 0.85f; return true; }
                    return false;
                }
                case KharDunLandmarkKind.Pillar:
                {
                    bool plinth = v < 0.08f && u > 0.14f && u < 0.86f;
                    bool shaft = v >= 0.08f && v < 0.88f && u > 0.30f && u < 0.70f;
                    bool cap = v >= 0.88f && u > 0.20f && u < 0.80f;
                    if (!(plinth || shaft || cap)) return false;
                    br = u < 0.5f ? 0.78f : 1f; return true;
                }
                case KharDunLandmarkKind.Gate:
                {
                    bool postL = u > 0.04f && u < 0.26f && v < 0.72f;
                    bool postR = u > 0.74f && u < 0.96f && v < 0.72f;
                    float dx = u - 0.5f, dy = (v - 0.62f) * 0.96f / 1.0f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    bool arch = v >= 0.62f && d < 0.46f && d > 0.24f;
                    if (!(postL || postR || arch)) return false;
                    br = u < 0.5f ? 0.80f : 1f; return true;
                }
                case KharDunLandmarkKind.Statue:
                {
                    if (v < 0.07f) { if (u > 0.18f && u < 0.82f) { br = 0.8f; return true; } return false; }
                    float half = 0.17f + 0.07f * (1f - v);
                    if (v < 0.82f) { if (Mathf.Abs(u - 0.5f) < half) { br = u < 0.5f ? 0.75f : 1f; return true; } return false; }
                    float tip = half * (1f - (v - 0.82f) / 0.18f);
                    if (Mathf.Abs(u - 0.5f) < tip) { br = u < 0.5f ? 0.85f : 1f; return true; }
                    return false;
                }
                case KharDunLandmarkKind.Tree:
                {
                    if (v < 0.34f && Mathf.Abs(u - 0.5f) < 0.07f) { br = 0.7f; return true; }
                    float cx = u - 0.5f, cy = (v - 0.64f) / 0.36f * 0.5f;
                    if (cx * cx + cy * cy < 0.2f * 0.2f * 1.4f && v > 0.26f) { br = v > 0.66f ? 1f : 0.82f; return true; }
                    return false;
                }
                default: // Building
                {
                    if (v < 0.58f && u > 0.10f && u < 0.90f) { br = u < 0.5f ? 0.78f : 0.92f; return true; }
                    if (v >= 0.58f)
                    {
                        float t = (v - 0.58f) / 0.42f;
                        float half = 0.46f * (1f - t);
                        if (Mathf.Abs(u - 0.5f) < half) { br = 1f; return true; }
                    }
                    return false;
                }
            }
        }

        private static readonly Vector2[] Main = { new Vector2(0.36f, 0f), new Vector2(0.28f, 0.58f), new Vector2(0.50f, 1f), new Vector2(0.72f, 0.60f), new Vector2(0.66f, 0f) };
        private static readonly Vector2[] Left = { new Vector2(0.04f, 0f), new Vector2(0.09f, 0.34f), new Vector2(0.24f, 0.52f), new Vector2(0.32f, 0f) };
        private static readonly Vector2[] Right = { new Vector2(0.68f, 0f), new Vector2(0.74f, 0.40f), new Vector2(0.90f, 0.30f), new Vector2(0.96f, 0f) };

        private static bool InPoly(float x, float y, Vector2[] p)
        {
            bool inside = false;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
            {
                if (((p[i].y > y) != (p[j].y > y)) && (x < (p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y) + p[i].x))
                    inside = !inside;
            }
            return inside;
        }

        /// <summary>Vinheta radial preta (centro transparente) para o mapa grande.</summary>
        public static Sprite Vignette()
        {
            if (_vignette != null) return _vignette;
            const int N = 128;
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy * 0.85f);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.35f, d)) * 0.62f;
                    px[y * N + x] = new Color32(0, 4, 10, (byte)Mathf.RoundToInt(a * 255f));
                }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "PD_MapVignette" };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _vignette = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
            return _vignette;
        }
    }

    /// <summary>
    /// Superfície invisível sobre o mapa grande: arrastar (pan), roda do mouse (zoom), duplo clique (recentrar) e hover (cursor de mãozinha + parallax).
    /// </summary>
    public sealed class KharDunMapDragSurface : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler, IPointerClickHandler
    {
        public Action<bool> OnHover;
        public Action<Vector2> OnMove;          // posição de tela
        public Action<bool> OnDragState;
        public Action<Vector2> OnDragDelta;     // delta em pixels de tela
        public Action<float, Vector2> OnWheel; // y da roda, posição de tela
        public Action OnDoubleClick;

        public void OnPointerEnter(PointerEventData e) => OnHover?.Invoke(true);
        public void OnPointerExit(PointerEventData e) => OnHover?.Invoke(false);
        public void OnPointerMove(PointerEventData e) => OnMove?.Invoke(e.position);
        public void OnBeginDrag(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left || e.button == PointerEventData.InputButton.Middle) OnDragState?.Invoke(true); }
        public void OnDrag(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left || e.button == PointerEventData.InputButton.Middle) OnDragDelta?.Invoke(e.delta); }
        public void OnEndDrag(PointerEventData e) => OnDragState?.Invoke(false);
        public void OnScroll(PointerEventData e) => OnWheel?.Invoke(e.scrollDelta.y, e.position);
        public void OnPointerClick(PointerEventData e) { if (e.clickCount >= 2 && e.button == PointerEventData.InputButton.Left) OnDoubleClick?.Invoke(); }
    }
}
