using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using PlanetDiscover.Presentation.UI;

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

        // ===== Carimbos pintados (PNG) + sprites procedurais ilustrados de fallback =====
        private static readonly Sprite[] SilCache = new Sprite[6];
        private static Sprite _vignette;

        private const float ContourWidth = 0.0135f;

        /// <summary>Indica se existe carimbo PNG pintado para o marco (true = tint Color.white; false = aplicar tint do bioma).</summary>
        public static bool HasPaintedStamp(KharDunLandmarkKind kind)
        {
            return KharDunMapVisualAssets.SpriteForLandmark(kind) != null;
        }

        /// <summary>Retorna o carimbo PNG pintado quando disponível; caso contrário, usa a silhueta procedural ilustrada.</summary>
        public static Sprite StampOrSilhouette(KharDunLandmarkKind kind)
        {
            var painted = KharDunMapVisualAssets.SpriteForLandmark(kind);
            return painted != null ? painted : Silhouette(kind);
        }

        public static Sprite Silhouette(KharDunLandmarkKind kind)
        {
            int i = Mathf.Clamp((int)kind, 0, SilCache.Length - 1);
            if (SilCache[i] != null) return SilCache[i];
            const int W = 128, H = 128;
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W, v = (y + 0.5f) / H;
                    int hit = 0;
                    float brSum = 0f;
                    // 2x2 supersampling para bordas e chanfros sedosos
                    for (int sy = 0; sy < 2; sy++)
                    {
                        for (int sx = 0; sx < 2; sx++)
                        {
                            float uu = u + (sx - 0.5f) * 0.5f / W;
                            float vv = v + (sy - 0.5f) * 0.5f / H;
                            if (Shape(kind, uu, vv, out float b)) { hit++; brSum += b; }
                        }
                    }
                    float a = hit * 0.25f;
                    float br = hit > 0 ? Mathf.Clamp01(brSum / hit) : 1f;
                    byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(br * 255f), 0, 255);
                    px[y * W + x] = new Color32(g, g, g, (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255));
                }
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "PD_MapSil_" + kind
            };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0f), 100f);
            sp.name = tex.name;
            SilCache[i] = sp;
            return sp;
        }

        // v = 0 na base (pivot), 1 no topo. Luz vinda de cima-esquerda para alinhar com a sombra projetada (-64 graus).
        private static bool Shape(KharDunLandmarkKind kind, float u, float v, out float br)
        {
            switch (kind)
            {
                case KharDunLandmarkKind.Crystal: return SampleCrystal(u, v, out br);
                case KharDunLandmarkKind.Pillar: return SamplePillar(u, v, out br);
                case KharDunLandmarkKind.Gate: return SampleGate(u, v, out br);
                case KharDunLandmarkKind.Statue: return SampleStatue(u, v, out br);
                case KharDunLandmarkKind.Tree: return SampleTree(u, v, out br);
                default: return SampleBuilding(u, v, out br);
            }
        }

        // ----- 1. Crystal: aglomerado facetado de 6 pontas sobre leito mineral chanfrado -----
        private static readonly Vector2[] CrystalMain =
        {
            new Vector2(0.355f, 0.00f), new Vector2(0.315f, 0.34f), new Vector2(0.325f, 0.67f),
            new Vector2(0.415f, 0.85f), new Vector2(0.505f, 0.975f), new Vector2(0.615f, 0.835f),
            new Vector2(0.690f, 0.635f), new Vector2(0.680f, 0.32f), new Vector2(0.645f, 0.00f)
        };
        private static readonly Vector2[] CrystalLeft =
        {
            new Vector2(0.165f, 0.01f), new Vector2(0.115f, 0.33f), new Vector2(0.125f, 0.525f),
            new Vector2(0.205f, 0.685f), new Vector2(0.310f, 0.520f), new Vector2(0.365f, 0.30f),
            new Vector2(0.370f, 0.01f)
        };
        private static readonly Vector2[] CrystalRight =
        {
            new Vector2(0.630f, 0.01f), new Vector2(0.640f, 0.31f), new Vector2(0.695f, 0.48f),
            new Vector2(0.790f, 0.595f), new Vector2(0.875f, 0.45f), new Vector2(0.880f, 0.24f),
            new Vector2(0.835f, 0.01f)
        };
        private static readonly Vector2[] CrystalFarLeft =
        {
            new Vector2(0.055f, 0.00f), new Vector2(0.045f, 0.19f), new Vector2(0.095f, 0.355f),
            new Vector2(0.175f, 0.22f), new Vector2(0.205f, 0.00f)
        };
        private static readonly Vector2[] CrystalFarRight =
        {
            new Vector2(0.795f, 0.00f), new Vector2(0.825f, 0.20f), new Vector2(0.905f, 0.325f),
            new Vector2(0.955f, 0.17f), new Vector2(0.945f, 0.00f)
        };
        private static readonly Vector2[] CrystalFrontMini =
        {
            new Vector2(0.350f, 0.00f), new Vector2(0.345f, 0.17f), new Vector2(0.425f, 0.305f),
            new Vector2(0.515f, 0.175f), new Vector2(0.505f, 0.00f)
        };
        private static readonly Vector2[] CrystalBase =
        {
            new Vector2(0.085f, 0.00f), new Vector2(0.060f, 0.048f), new Vector2(0.155f, 0.092f),
            new Vector2(0.335f, 0.098f), new Vector2(0.520f, 0.088f), new Vector2(0.720f, 0.095f),
            new Vector2(0.895f, 0.075f), new Vector2(0.945f, 0.040f), new Vector2(0.915f, 0.00f)
        };

        private static bool SampleCrystal(float u, float v, out float br)
        {
            br = 1f;
            float sdFront = SdPolygon(u, v, CrystalFrontMini);
            float sdBase = SdPolygon(u, v, CrystalBase);
            float sdMain = SdPolygon(u, v, CrystalMain);
            float sdLeft = SdPolygon(u, v, CrystalLeft);
            float sdRight = SdPolygon(u, v, CrystalRight);
            float sdFarL = SdPolygon(u, v, CrystalFarLeft);
            float sdFarR = SdPolygon(u, v, CrystalFarRight);

            float sdUnion = Mathf.Min(sdBase, Mathf.Min(sdFront, Mathf.Min(sdMain, Mathf.Min(sdLeft, Mathf.Min(sdRight, Mathf.Min(sdFarL, sdFarR))))));
            if (sdUnion > 0f) return false;

            if (sdBase <= 0f && v < 0.098f)
            {
                float facets = (u < 0.25f) ? 0.56f : (u < 0.48f ? 0.66f : (u < 0.72f ? 0.48f : 0.38f));
                if (v < 0.032f) facets *= 0.80f;
                float rockRidge = Mathf.Min(
                    SdSegment(u, v, 0.060f, 0.048f, 0.295f, 0.068f),
                    Mathf.Min(
                        SdSegment(u, v, 0.295f, 0.068f, 0.530f, 0.044f),
                        Mathf.Min(
                            SdSegment(u, v, 0.530f, 0.044f, 0.765f, 0.066f),
                            SdSegment(u, v, 0.765f, 0.066f, 0.945f, 0.040f))));
                float seam = SeamLine(rockRidge, 0.0052f);
                br = Mathf.Lerp(facets, 0.22f, seam * 0.78f);
                br = ApplyContourInk(sdUnion, br, ContourWidth, 0.20f);
                return true;
            }

            if (sdFront <= 0f)
            {
                float ridge = 0.425f + (0.15f - v) * 0.04f;
                br = u < ridge ? 0.92f : 0.56f;
                if (v > 0.17f) br = u < ridge ? 1.00f : 0.72f;
                float rSeam = SeamLine(u - ridge, 0.0045f);
                float cSeam = SeamLine(v - (0.175f + Mathf.Abs(u - ridge) * 0.18f), 0.0045f);
                br = Mathf.Lerp(br, 0.99f, rSeam * 0.45f * (u < ridge ? 1f : 0.25f));
                br = Mathf.Lerp(br, 0.26f, cSeam * 0.55f);
                br = ApplyContourInk(Mathf.Max(sdFront, sdUnion), br, ContourWidth * 0.85f, 0.22f);
                return true;
            }

            if (sdMain <= 0f)
            {
                float ridgeX = v > 0.65f
                    ? Mathf.Lerp(0.485f, 0.505f, (v - 0.65f) / 0.325f)
                    : Mathf.Lerp(0.495f, 0.485f, v / 0.65f);
                float crownCut = 0.665f - 0.055f * Mathf.Abs(u - 0.485f) / 0.20f;
                if (v > crownCut)
                {
                    if (u < ridgeX - 0.04f) br = 1.00f;
                    else if (u < ridgeX) br = 0.94f;
                    else if (u < ridgeX + 0.07f) br = 0.74f;
                    else br = 0.52f;
                }
                else
                {
                    if (u < ridgeX - 0.085f) br = 0.84f;
                    else if (u < ridgeX) br = 0.95f - (0.66f - v) * 0.14f;
                    else if (u < ridgeX + 0.085f) br = 0.63f - (0.66f - v) * 0.09f;
                    else br = 0.43f;
                }
                // Fissuras e veios internos de clivagem
                float dRidge = SdSegment(u, v, 0.505f, 0.975f, 0.485f, 0.65f);
                dRidge = Mathf.Min(dRidge, SdSegment(u, v, 0.485f, 0.65f, 0.495f, 0.00f));
                float dCut = Mathf.Min(SdSegment(u, v, 0.485f, 0.65f, 0.325f, 0.67f),
                    SdSegment(u, v, 0.485f, 0.65f, 0.690f, 0.635f));
                float dTop = Mathf.Min(SdSegment(u, v, 0.492f, 0.775f, 0.415f, 0.85f),
                    SdSegment(u, v, 0.492f, 0.775f, 0.615f, 0.835f));
                float dSideL = SdSegment(u, v, 0.398f, 0.658f, 0.390f, 0.06f);
                float dSideR = SdSegment(u, v, 0.592f, 0.648f, 0.598f, 0.05f);
                float dCrack = SdSegment(u, v, 0.37f, 0.44f, 0.51f, 0.39f);

                br = Mathf.Lerp(br, 1.00f, SeamLine(dRidge, 0.0065f) * 0.55f);
                br = Mathf.Lerp(br, 0.28f, SeamLine(dCut, 0.0048f) * 0.55f);
                br = Mathf.Lerp(br, 0.34f, SeamLine(dTop, 0.0042f) * 0.42f);
                br = Mathf.Lerp(br, 0.30f, SeamLine(Mathf.Min(dSideL, dSideR), 0.0042f) * 0.45f);
                br = Mathf.Lerp(br, 0.26f, SeamLine(dCrack, 0.0036f) * 0.40f);
                // Oclusao suave perto da ponta frontal e base
                br *= Mathf.Lerp(0.62f, 1f, SmoothRange(0f, 0.025f, sdFront));
                br *= Mathf.Lerp(0.76f, 1f, SmoothRange(0.06f, 0.24f, v));
                br = ApplyContourInk(sdUnion, br, ContourWidth, 0.22f);
                return true;
            }

            if (sdLeft <= 0f)
            {
                float ridge = Mathf.Lerp(0.265f, 0.205f, v / 0.685f);
                br = u < ridge ? (v > 0.48f ? 0.96f : 0.80f) : (v > 0.48f ? 0.66f : 0.50f);
                float dR = SdSegment(u, v, 0.205f, 0.685f, 0.265f, 0.02f);
                float dC = SdSegment(u, v, 0.125f, 0.525f, 0.310f, 0.520f);
                br = Mathf.Lerp(br, 0.98f, SeamLine(dR, 0.0055f) * 0.38f);
                br = Mathf.Lerp(br, 0.28f, SeamLine(dC, 0.0045f) * 0.50f);
                br *= Mathf.Lerp(0.56f, 1f, SmoothRange(0f, 0.024f, sdMain));
                br *= Mathf.Lerp(0.66f, 1f, SmoothRange(0f, 0.022f, sdFarL));
                br = ApplyContourInk(sdUnion, br, ContourWidth, 0.22f);
                return true;
            }

            if (sdRight <= 0f)
            {
                float ridge = Mathf.Lerp(0.735f, 0.790f, v / 0.595f);
                br = u < ridge ? (v > 0.43f ? 0.76f : 0.60f) : (v > 0.43f ? 0.50f : 0.38f);
                float dR = SdSegment(u, v, 0.790f, 0.595f, 0.735f, 0.02f);
                float dC = SdSegment(u, v, 0.695f, 0.48f, 0.875f, 0.45f);
                br = Mathf.Lerp(br, 0.90f, SeamLine(dR, 0.0050f) * 0.28f);
                br = Mathf.Lerp(br, 0.24f, SeamLine(dC, 0.0045f) * 0.52f);
                br *= Mathf.Lerp(0.55f, 1f, SmoothRange(0f, 0.024f, sdMain));
                br *= Mathf.Lerp(0.68f, 1f, SmoothRange(0f, 0.020f, sdFarR));
                br = ApplyContourInk(sdUnion, br, ContourWidth, 0.20f);
                return true;
            }

            if (sdFarL <= 0f)
            {
                br = u < 0.115f ? 0.84f : 0.52f;
                br = Mathf.Lerp(br, 0.26f, SeamLine(SdSegment(u, v, 0.095f, 0.355f, 0.125f, 0.00f), 0.0045f) * 0.45f);
                br *= Mathf.Lerp(0.62f, 1f, SmoothRange(0f, 0.022f, sdLeft));
                br = ApplyContourInk(sdUnion, br, ContourWidth, 0.20f);
                return true;
            }

            // sdFarR
            br = u < 0.895f ? 0.62f : 0.38f;
            br = Mathf.Lerp(br, 0.24f, SeamLine(SdSegment(u, v, 0.905f, 0.325f, 0.875f, 0.00f), 0.0045f) * 0.48f);
            br *= Mathf.Lerp(0.60f, 1f, SmoothRange(0f, 0.022f, sdRight));
            br = ApplyContourInk(sdUnion, br, ContourWidth, 0.20f);
            return true;
        }

        // ----- 2. Pillar: coluna classica com entasis, caneluras, plinto escalonado e capitel com volutas -----
        private static bool SamplePillar(float u, float v, out float br)
        {
            br = 1f;
            if (v < 0f || v > 0.985f) return false;
            float dx = u - 0.5f;
            float ax = Mathf.Abs(dx);
            float halfW;
            float zone = 0f; // 0 plinth, 1 torus, 2 collar, 3 shaft, 4 astragal, 5 echinus, 6 abacus

            if (v < 0.068f)
            {
                halfW = Mathf.Lerp(0.372f, 0.354f, v / 0.068f);
                zone = 0f;
            }
            else if (v < 0.118f)
            {
                float t = (v - 0.068f) / 0.050f;
                halfW = Mathf.Lerp(0.315f, 0.225f, t) + 0.032f * Mathf.Sin(t * Mathf.PI);
                zone = 1f;
            }
            else if (v < 0.155f)
            {
                float t = (v - 0.118f) / 0.037f;
                halfW = 0.228f - 0.038f * Mathf.Sin(t * Mathf.PI * 0.85f);
                zone = 2f;
            }
            else if (v < 0.805f)
            {
                float t = (v - 0.155f) / 0.650f;
                halfW = 0.184f * (1f - 0.17f * t) + 0.015f * Mathf.Sin(t * Mathf.PI);
                // Pequenos lascamentos antigos na silhueta
                if (dx > 0f && Mathf.Abs(v - 0.32f) < 0.018f)
                    halfW -= 0.014f * (1f - Mathf.Abs(v - 0.32f) / 0.018f);
                if (dx < 0f && Mathf.Abs(v - 0.68f) < 0.016f)
                    halfW -= 0.012f * (1f - Mathf.Abs(v - 0.68f) / 0.016f);
                zone = 3f;
            }
            else if (v < 0.842f)
            {
                float t = (v - 0.805f) / 0.037f;
                halfW = 0.165f + 0.042f * Mathf.Sin(t * Mathf.PI);
                zone = 4f;
            }
            else if (v < 0.932f)
            {
                float t = (v - 0.842f) / 0.090f;
                halfW = Mathf.Lerp(0.168f, 0.315f, t * t * (0.45f + 0.55f * t)) + 0.036f * Mathf.Sin(t * Mathf.PI);
                zone = 5f;
            }
            else
            {
                float t = (v - 0.932f) / 0.053f;
                halfW = Mathf.Lerp(0.342f, 0.362f, t);
                zone = 6f;
            }

            if (ax > halfW) return false;

            float sd = Mathf.Max(ax - halfW, Mathf.Max(-v, v - 0.985f));
            float rel = dx / Mathf.Max(0.01f, halfW);
            float cylLight = Mathf.Clamp01(0.68f - rel * 0.30f + 0.14f * Mathf.Sqrt(Mathf.Max(0f, 1f - rel * rel)));

            if (zone < 0.5f)
            {
                br = cylLight * 0.90f;
                if (v > 0.052f) br = Mathf.Min(1f, br + 0.16f); // chanfro superior iluminado
                if (v < 0.014f) br *= 0.72f;
                br = Mathf.Lerp(br, 0.25f, SeamLine(ax - halfW * 0.62f, 0.005f) * 0.32f);
            }
            else if (zone < 1.5f)
            {
                float t = (v - 0.068f) / 0.050f;
                float ny = Mathf.Lerp(-0.55f, 0.75f, t);
                br = Mathf.Clamp01(cylLight * (0.86f + ny * 0.16f));
                br = Mathf.Lerp(br, 0.24f, SeamLine(v - 0.068f, 0.005f) * 0.65f);
            }
            else if (zone < 2.5f)
            {
                br = cylLight * 0.80f;
                br = Mathf.Lerp(br, 0.26f, SeamLine(v - 0.118f, 0.005f) * 0.60f);
                br = Mathf.Lerp(br, 0.95f, SeamLine(v - 0.150f, 0.004f) * 0.30f);
            }
            else if (zone < 3.5f)
            {
                // 5 caneluras verticais com sombreamento concavo realista
                float flutePhase = rel * 5f * Mathf.PI;
                float fluteShade = Mathf.Cos(flutePhase);
                float arris = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(fluteShade)), 4f);
                br = cylLight * (0.88f + 0.14f * Mathf.Sin(flutePhase)) - arris * 0.08f;
                // Frisos horizontais de tambores de pedra
                float seam1 = SeamLine(v - 0.365f - dx * 0.03f, 0.0048f);
                float seam2 = SeamLine(v - 0.585f + dx * 0.025f, 0.0048f);
                br = Mathf.Lerp(br, 0.22f, Mathf.Max(seam1, seam2) * 0.72f);
                // Sombra de oclusao sob o capitel e sobre o plinto
                br *= Mathf.Lerp(0.76f, 1f, SmoothRange(0.155f, 0.215f, v));
                br *= Mathf.Lerp(0.68f, 1f, SmoothRange(0.805f, 0.745f, v));
                // Faixa ornamental de losangos no pescoco da coluna
                if (v > 0.742f && v < 0.776f)
                {
                    float band = SeamLine(Mathf.Abs(v - 0.759f) - 0.015f, 0.0038f);
                    float dia = Mathf.Abs(Mathf.Repeat(rel * 2.5f + 0.5f, 1f) - 0.5f) * 2f + Mathf.Abs(v - 0.759f) / 0.015f;
                    br = Mathf.Lerp(br, 0.28f, Mathf.Max(band, SeamLine(dia - 0.85f, 0.08f) * 0.65f) * 0.58f);
                }
            }
            else if (zone < 4.5f)
            {
                float t = (v - 0.805f) / 0.037f;
                br = Mathf.Clamp01(cylLight * (0.85f + t * 0.16f));
                br = Mathf.Lerp(br, 0.24f, SeamLine(v - 0.805f, 0.0048f) * 0.68f);
            }
            else if (zone < 5.5f)
            {
                float t = (v - 0.842f) / 0.090f;
                br = Mathf.Clamp01(cylLight * (0.76f + 0.22f * t));
                // Olhos espiralados das volutas laterais
                float eyeL = SdCircle(u, v, 0.5f - 0.205f, 0.896f, 0.026f);
                float eyeR = SdCircle(u, v, 0.5f + 0.205f, 0.896f, 0.026f);
                float eyeRing = SeamLine(Mathf.Min(Mathf.Abs(eyeL), Mathf.Abs(eyeR)), 0.0052f);
                br = Mathf.Lerp(br, 0.24f, eyeRing * 0.82f);
                if (Mathf.Min(eyeL, eyeR) < -0.011f) br *= 0.62f;
                // Folha de acanto/estria central
                br = Mathf.Lerp(br, 0.28f, SeamLine(Mathf.Abs(rel) - 0.34f, 0.035f) * 0.36f);
                br *= Mathf.Lerp(0.68f, 1f, SmoothRange(0.932f, 0.895f, v));
            }
            else
            {
                br = cylLight * 0.96f;
                if (v > 0.968f) br = Mathf.Min(1f, br + 0.14f);
                if (v < 0.946f) br *= 0.72f;
                br = Mathf.Lerp(br, 0.22f, SeamLine(v - 0.932f, 0.005f) * 0.75f);
            }

            br = ApplyContourInk(sd, br, ContourWidth, 0.22f);
            return true;
        }

        // ----- 3. Gate: portal em arco ogival com pilastras em alvenaria, aduelas radiais e pedra-chave -----
        private static bool SampleGate(float u, float v, out float br)
        {
            br = 1f;
            if (v < 0f || v > 0.988f) return false;
            float dx = u - 0.5f;
            float ax = Mathf.Abs(dx);

            // Arco apontado de dois centros
            float springV = 0.535f;
            float centerOffset = 0.045f;
            float rOut = 0.415f;
            float rIn = 0.250f;
            float archDx = ax + centerOffset;
            float archDy = Mathf.Max(0f, v - springV);
            float archR = Mathf.Sqrt(archDx * archDx + archDy * archDy);

            // Pedra-chave esculpida saliente no apice do arco
            bool inKeystone = v >= 0.748f && v <= 0.986f && ax <= Mathf.Lerp(0.050f, 0.074f, (v - 0.748f) / 0.238f);
            if (inKeystone)
            {
                float kw = Mathf.Lerp(0.050f, 0.074f, (v - 0.748f) / 0.238f);
                float sdK = Mathf.Max(ax - kw, Mathf.Max(0.748f - v, v - 0.986f));
                br = dx < 0f ? 0.98f : 0.72f;
                if (v > 0.958f) br = Mathf.Min(1f, br + 0.08f);
                if (v < 0.778f) br *= 0.76f;
                // Runa losango gravada no centro da pedra-chave
                float dia = ax / 0.025f + Mathf.Abs(v - 0.872f) / 0.050f;
                if (dia < 1.0f) br = Mathf.Lerp(br, 0.26f, dia > 0.65f ? 0.78f : 0.35f);
                br = ApplyContourInk(sdK, br, ContourWidth * 0.9f, 0.20f);
                return true;
            }

            // Moldura externa do arco (arquivolta)
            bool inArch = v >= springV && archR <= rOut && archR >= rIn;
            // Pilastras, impostas e plintos escalonados
            bool inPlinth = v < 0.105f && ax >= 0.160f && ax <= 0.435f;
            if (v >= 0.058f && v < 0.105f) inPlinth = ax >= 0.178f && ax <= 0.415f;
            bool inPier = v >= 0.105f && v < 0.502f && ax >= 0.195f && ax <= 0.388f;
            bool inImpost = v >= 0.502f && v < springV + 0.020f && ax >= 0.178f && ax <= 0.408f;

            if (!(inArch || inPlinth || inPier || inImpost)) return false;

            float sd;
            if (inArch)
            {
                float sdArch = Mathf.Max(archR - rOut, rIn - archR);
                float angle = Mathf.Atan2(archDy, ax); // 0 na imposta, PI/2 no apice
                // 9 aduelas radiais alternando leve variacao tonal
                float wedgePos = angle / (Mathf.PI * 0.5f) * 4.5f;
                int wedgeIdx = Mathf.FloorToInt(wedgePos);
                float wedgeSeam = SeamLine(Mathf.Min(wedgePos - wedgeIdx, wedgeIdx + 1f - wedgePos) * 0.10f, 0.0046f);
                float altTone = ((wedgeIdx & 1) == 0) ? 0.04f : -0.04f;
                float light = 0.78f - dx * 0.45f + (archR - rIn) / (rOut - rIn) * 0.10f + altTone;
                // Friso duplo da arquivolta interna e externa
                float trimIn = SeamLine(archR - (rIn + 0.032f), 0.0048f);
                float trimOut = SeamLine(archR - (rOut - 0.032f), 0.0048f);
                br = Mathf.Clamp01(light);
                br = Mathf.Lerp(br, 0.24f, Mathf.Max(wedgeSeam * 0.75f, Mathf.Max(trimIn, trimOut) * 0.65f));
                // Sombra projetada da pedra-chave sobre o arco adjacente
                if (v > 0.74f && ax < 0.095f)
                    br *= Mathf.Lerp(0.68f, 1f, SmoothRange(0.055f, 0.095f, ax));
                sd = sdArch;
            }
            else if (inImpost)
            {
                br = (dx < 0f ? 0.94f : 0.70f);
                if (v > springV - 0.002f) br = Mathf.Min(1f, br + 0.08f);
                if (v < 0.518f) br *= 0.76f;
                br = Mathf.Lerp(br, 0.22f, SeamLine(v - 0.528f, 0.0045f) * 0.62f);
                sd = Mathf.Max(Mathf.Max(0.178f - ax, ax - 0.408f), Mathf.Max(0.502f - v, v - (springV + 0.020f)));
            }
            else if (inPlinth)
            {
                float lo = v < 0.058f ? 0.160f : 0.178f;
                float hi = v < 0.058f ? 0.435f : 0.415f;
                br = (dx < 0f ? 0.84f : 0.58f);
                if (v < 0.020f) br *= 0.74f;
                br = Mathf.Lerp(br, 0.22f, SeamLine(v - 0.058f, 0.005f) * 0.75f);
                sd = Mathf.Max(Mathf.Max(lo - ax, ax - hi), -v);
            }
            else
            {
                // Alvenaria com juntas escalonadas nas duas pilastras
                float pierRel = (ax - 0.195f) / (0.388f - 0.195f); // 0 interno, 1 externo
                float sideLight = dx < 0f ? Mathf.Lerp(0.76f, 0.92f, pierRel) : Mathf.Lerp(0.46f, 0.66f, 1f - pierRel);
                float courseH = 0.079f;
                float rowF = (v - 0.105f) / courseH;
                int row = Mathf.FloorToInt(rowF);
                float rowFrac = rowF - row;
                float hSeam = SeamLine(Mathf.Min(rowFrac, 1f - rowFrac) * courseH, 0.0045f);
                float vSplit = ((row & 1) == 0) ? 0.56f : 0.40f;
                float vSeam = SeamLine(pierRel - vSplit, 0.028f);
                float blockShade = ((row * 3 + (dx < 0f ? 1 : 2)) & 1) == 0 ? 0.035f : -0.035f;
                br = Mathf.Clamp01(sideLight + blockShade);
                br = Mathf.Lerp(br, 0.23f, Mathf.Max(hSeam * 0.72f, vSeam * 0.50f));
                // Borda de pilastra interna recuada
                br = Mathf.Lerp(br, 0.28f, SeamLine(pierRel - 0.18f, 0.025f) * 0.48f);
                // Sombra sob a imposta
                br *= Mathf.Lerp(0.70f, 1f, SmoothRange(0.502f, 0.455f, v));
                sd = Mathf.Max(0.195f - ax, ax - 0.388f);
            }

            br = ApplyContourInk(sd, br, ContourWidth, 0.21f);
            return true;
        }

        // ----- 4. Statue: obelisco-monolito esculpido com contrafortes escalonados e piramidio -----
        private static bool SampleStatue(float u, float v, out float br)
        {
            br = 1f;
            if (v < 0f || v > 0.988f) return false;
            float dx = u - 0.5f;
            float ax = Mathf.Abs(dx);

            float halfW;
            bool inButtress = false;
            float sdButt = 1f;

            if (v < 0.062f)
            {
                halfW = Mathf.Lerp(0.395f, 0.372f, v / 0.062f);
            }
            else if (v < 0.115f)
            {
                halfW = Mathf.Lerp(0.312f, 0.286f, (v - 0.062f) / 0.053f);
            }
            else if (v < 0.155f)
            {
                float t = (v - 0.115f) / 0.040f;
                halfW = 0.320f - 0.065f * t + 0.015f * Mathf.Sin(t * Mathf.PI);
            }
            else if (v < 0.775f)
            {
                float t = (v - 0.155f) / 0.620f;
                halfW = Mathf.Lerp(0.190f, 0.128f, t);
                // Contrafortes/abas esculpidas escalonadas na base do monumento
                float bw = 0f;
                if (v < 0.285f) bw = Mathf.Lerp(0.285f, 0.255f, (v - 0.155f) / 0.130f);
                else if (v < 0.430f) bw = Mathf.Lerp(0.235f, 0.172f, (v - 0.285f) / 0.145f);
                if (bw > halfW && ax <= bw)
                {
                    inButtress = true;
                    sdButt = Mathf.Max(ax - bw, Mathf.Max(v - 0.430f, 0.155f - v));
                }
            }
            else if (v < 0.808f)
            {
                float t = (v - 0.775f) / 0.033f;
                halfW = 0.132f + 0.028f * Mathf.Sin(t * Mathf.PI);
            }
            else
            {
                halfW = 0.145f * (1f - (v - 0.808f) / 0.180f);
            }

            bool inMain = ax <= halfW;
            if (!inMain && !inButtress) return false;

            float sd = inButtress ? sdButt : Mathf.Max(ax - halfW, Mathf.Max(-v, v - 0.988f));

            if (inButtress && ax > halfW)
            {
                br = dx < 0f ? 0.82f : 0.48f;
                float stepSeam = SeamLine(v - 0.285f, 0.0055f);
                br = Mathf.Lerp(br, 0.24f, stepSeam * 0.72f);
                br = Mathf.Lerp(br, 0.28f, SeamLine(ax - halfW, 0.005f) * 0.55f);
            }
            else if (v < 0.155f)
            {
                br = dx < 0f ? 0.88f : 0.58f;
                if (v > 0.132f) br = Mathf.Min(1f, br + 0.10f);
                if (v < 0.018f) br *= 0.74f;
                br = Mathf.Lerp(br, 0.23f, Mathf.Max(SeamLine(v - 0.062f, 0.005f), SeamLine(v - 0.115f, 0.005f)) * 0.75f);
            }
            else if (v < 0.775f)
            {
                // 3 planos facetados (chanfro esquerdo, face central bipartida, chanfro direito)
                float rel = dx / Mathf.Max(0.01f, halfW);
                if (rel < -0.52f) br = 0.84f;
                else if (rel < 0f) br = 0.96f;
                else if (rel < 0.52f) br = 0.64f;
                else br = 0.42f;
                // Aresta central + chanfros laterais
                br = Mathf.Lerp(br, 1.00f, SeamLine(ax, 0.0042f) * 0.35f);
                br = Mathf.Lerp(br, 0.28f, SeamLine(Mathf.Abs(rel) - 0.52f, 0.032f) * 0.52f);
                // Bandas horizontais esculpidas
                float band = Mathf.Max(SeamLine(v - 0.455f, 0.005f), SeamLine(v - 0.718f, 0.005f));
                br = Mathf.Lerp(br, 0.24f, band * 0.70f);
                // Medalhao losango esculpido
                float dia = ax / 0.056f + Mathf.Abs(v - 0.605f) / 0.088f;
                if (dia < 1.0f)
                {
                    if (dia > 0.70f) br = 0.24f;
                    else br = dx < 0f ? 1.00f : 0.76f;
                }
                // Riscos runicos centrais abaixo do medalhao
                if (v > 0.22f && v < 0.42f && ax < 0.038f)
                {
                    float gBar = SeamLine(Mathf.Abs(Mathf.Repeat(v * 20f, 1f) - 0.5f), 0.14f);
                    br = Mathf.Lerp(br, 0.26f, gBar * 0.55f);
                }
                br *= Mathf.Lerp(0.76f, 1f, SmoothRange(0.155f, 0.22f, v));
                br *= Mathf.Lerp(0.72f, 1f, SmoothRange(0.775f, 0.72f, v));
            }
            else if (v < 0.808f)
            {
                br = dx < 0f ? 0.96f : 0.64f;
                br = Mathf.Lerp(br, 0.22f, SeamLine(v - 0.775f, 0.0048f) * 0.68f);
            }
            else
            {
                // Piramidio facetado nitido
                br = dx < 0f ? 1.00f : 0.46f;
                br = Mathf.Lerp(br, 1.00f, SeamLine(ax, 0.004f) * 0.45f);
            }

            br = ApplyContourInk(sd, br, ContourWidth, 0.20f);
            return true;
        }

        // ----- 5. Tree: copa organica multi-lobulada com folhas sombreadas e tronco nodoso com raizes -----
        private struct Lobe
        {
            public readonly float Cx, Cy, Rx, Ry, ShadeBias, ScallopPhase;
            public Lobe(float cx, float cy, float rx, float ry, float shadeBias, float scallopPhase)
            {
                Cx = cx; Cy = cy; Rx = rx; Ry = ry; ShadeBias = shadeBias; ScallopPhase = scallopPhase;
            }
        }

        // Ordenados de baixo/atras para cima/frente para sobreposicao organica natural
        private static readonly Lobe[] TreeLobes =
        {
            new Lobe(0.27f, 0.46f, 0.150f, 0.115f, -0.09f, 0.4f),
            new Lobe(0.72f, 0.47f, 0.155f, 0.115f, -0.14f, 1.2f),
            new Lobe(0.50f, 0.44f, 0.185f, 0.125f, -0.12f, 2.1f),
            new Lobe(0.20f, 0.57f, 0.140f, 0.125f,  0.03f, 0.8f),
            new Lobe(0.79f, 0.58f, 0.142f, 0.122f, -0.10f, 3.0f),
            new Lobe(0.36f, 0.59f, 0.175f, 0.145f,  0.07f, 1.7f),
            new Lobe(0.64f, 0.60f, 0.168f, 0.140f, -0.05f, 2.5f),
            new Lobe(0.30f, 0.72f, 0.152f, 0.132f,  0.14f, 0.3f),
            new Lobe(0.67f, 0.73f, 0.145f, 0.126f, -0.01f, 1.9f),
            new Lobe(0.50f, 0.75f, 0.178f, 0.148f,  0.12f, 3.4f),
            new Lobe(0.46f, 0.855f, 0.145f, 0.118f, 0.20f, 0.9f)
        };

        private static bool SampleTree(float u, float v, out float br)
        {
            br = 1f;
            if (v < 0f || v > 0.985f) return false;

            // 1) Avaliar copa multi-lobulada com recorte folhoso sutil
            float bestSd = 1f;
            int topIdx = -1;
            float topLocalD = 1f;
            for (int i = 0; i < TreeLobes.Length; i++)
            {
                var l = TreeLobes[i];
                float dx = (u - l.Cx) / l.Rx;
                float dy = (v - l.Cy) / l.Ry;
                float ang = Mathf.Atan2(dy, dx);
                float scallop = 0.045f * Mathf.Sin(ang * 7f + l.ScallopPhase) + 0.024f * Mathf.Sin(ang * 13f - l.ScallopPhase * 1.4f);
                float sd = (Mathf.Sqrt(dx * dx + dy * dy) - (1f + scallop)) * Mathf.Min(l.Rx, l.Ry);
                if (sd < bestSd) bestSd = sd;
                if (sd <= 0f)
                {
                    topIdx = i;
                    topLocalD = sd;
                }
            }

            if (topIdx >= 0)
            {
                var l = TreeLobes[topIdx];
                float nx = Mathf.Clamp((u - l.Cx) / l.Rx, -1f, 1f);
                float ny = Mathf.Clamp((v - l.Cy) / l.Ry, -1f, 1f);
                float nz = Mathf.Sqrt(Mathf.Max(0.05f, 1f - Mathf.Min(0.95f, nx * nx + ny * ny)));
                // Luz solar upper-left (-0.54, 0.72, 0.44)
                float ndl = Mathf.Clamp01(nx * -0.54f + ny * 0.72f + nz * 0.44f);
                float heightBoost = SmoothRange(0.32f, 0.90f, v) * 0.16f;
                br = Mathf.Clamp01(0.40f + ndl * 0.48f + heightBoost + l.ShadeBias);

                // Tracos sutis de tufo de folhagem dentro do lobo superior
                if (topLocalD > -0.020f && topLocalD < -0.002f && ny < 0.05f)
                    br *= 0.76f;
                // Fenda/oclusao crescente onde um lobo superior se sobrepoe ao inferior
                float overlapRim = SeamLine(topLocalD + 0.006f, 0.007f);
                if (topIdx >= 3 && ny < 0.25f)
                    br = Mathf.Lerp(br, 0.26f, overlapRim * 0.58f);

                // Textura organica discreta de folha
                float leafTex = 0.035f * Mathf.Sin(u * 58f + v * 21f) * Mathf.Cos(v * 52f - u * 18f);
                br = Mathf.Clamp01(br + leafTex);
                br = ApplyContourInk(bestSd, br, ContourWidth, 0.19f);
                return true;
            }

            // 2) Tronco nodoso curvado + raizes visiveis + bifurcacacao sob a copa
            if (v < 0.44f)
            {
                float t = Mathf.Clamp01(v / 0.40f);
                float center = 0.50f - 0.022f * Mathf.Sin(t * Mathf.PI * 1.35f);
                float halfW = Mathf.Lerp(0.095f, 0.060f, t);
                // Base alargada em raizes expostas
                if (v < 0.16f)
                {
                    float r = 1f - v / 0.16f;
                    halfW += 0.125f * r * r;
                    // Recortes entre raizes laterais e raiz central
                    if (v < 0.06f && Mathf.Abs(u - (0.43f + v * 0.4f)) < 0.015f) return false;
                    if (v < 0.05f && Mathf.Abs(u - (0.58f - v * 0.5f)) < 0.014f) return false;
                }
                float dTrunk = Mathf.Abs(u - center) - halfW;
                float dForkL = SdSegment(u, v, center - 0.015f, 0.29f, 0.36f, 0.43f) - 0.028f;
                float dForkR = SdSegment(u, v, center + 0.015f, 0.30f, 0.64f, 0.43f) - 0.026f;
                float sdTrunk = Mathf.Min(dTrunk, Mathf.Min(dForkL, dForkR));
                if (sdTrunk <= 0f)
                {
                    float rel = (u - center) / Mathf.Max(0.02f, halfW);
                    br = Mathf.Clamp01(0.56f - rel * 0.20f);
                    // Ranhuras verticais da casca
                    float bark = SeamLine(Mathf.Sin((u - center) * 105f + Mathf.Sin(v * 22f) * 0.9f), 0.18f);
                    br = Mathf.Lerp(br, 0.22f, bark * 0.42f);
                    // Sombra profunda projetada pela copa
                    br *= Mathf.Lerp(0.46f, 1f, SmoothRange(0.02f, 0.16f, bestSd));
                    br *= Mathf.Lerp(0.62f, 1f, SmoothRange(0.38f, 0.18f, v));
                    br = ApplyContourInk(sdTrunk, br, ContourWidth * 0.9f, 0.18f);
                    return true;
                }
            }

            return false;
        }

        // ----- 6. Building: torre/bastiao fortificado com base chanfrada, porta em arco, corbeis, telhado curvo e chamine -----
        private static bool SampleBuilding(float u, float v, out float br)
        {
            br = 1f;
            if (v < 0f || v > 0.988f) return false;
            float dx = u - 0.5f;
            float ax = Mathf.Abs(dx);

            // Pinaculo superior (finial)
            if (v >= 0.905f)
            {
                float t = (v - 0.905f) / 0.083f;
                float w = Mathf.Lerp(0.020f, 0.004f, t);
                if (Mathf.Abs(v - 0.928f) < 0.015f) w = 0.025f;
                if (ax <= w)
                {
                    br = dx < 0f ? 0.98f : 0.52f;
                    float sdF = Mathf.Max(ax - w, v - 0.988f);
                    br = ApplyContourInk(sdF, br, ContourWidth * 0.65f, 0.22f);
                    return true;
                }
            }

            // Chamine/torreao assimetrico no lado direito do telhado
            if (v >= 0.60f && v <= 0.858f && u >= 0.668f && u <= 0.785f)
            {
                float roofW = RoofHalfWidth(v);
                if (ax > roofW - 0.02f)
                {
                    float chCenter = 0.726f;
                    bool cap = v >= 0.822f;
                    float halfCh = cap ? 0.068f : 0.052f;
                    float dCh = Mathf.Abs(u - chCenter) - halfCh;
                    if (dCh <= 0f)
                    {
                        br = u < chCenter ? 0.78f : 0.44f;
                        if (cap && v > 0.842f) br = Mathf.Min(1f, br + 0.12f);
                        br = Mathf.Lerp(br, 0.22f, SeamLine(v - 0.822f, 0.0048f) * 0.70f);
                        float sdCh = Mathf.Max(dCh, v - 0.858f);
                        br = ApplyContourInk(sdCh, br, ContourWidth * 0.85f, 0.20f);
                        return true;
                    }
                }
            }

            // Telhado curvo com beiral saliente e telhas em escama
            if (v >= 0.555f && v <= 0.918f)
            {
                float halfW = RoofHalfWidth(v);
                if (ax <= halfW)
                {
                    float sdR = Mathf.Max(ax - halfW, Mathf.Max(0.555f - v, v - 0.918f));
                    br = dx < 0f ? 0.94f : 0.52f;
                    // 7 fileiras curvas de telhas de ardosia
                    float bow = 0.018f * (1f - (ax / Mathf.Max(0.05f, halfW)));
                    float rowF = (v + bow - 0.555f) / 0.052f;
                    int row = Mathf.FloorToInt(rowF);
                    float frac = rowF - row;
                    float hSeam = SeamLine(frac * 0.052f, 0.0045f);
                    float vOffset = ((row & 1) == 0) ? 0f : 0.5f;
                    float vSeam = SeamLine(Mathf.Abs(Mathf.Repeat(dx * 16f + vOffset, 1f) - 0.5f) - 0.46f, 0.06f);
                    br += ((row & 1) == 0 ? 0.03f : -0.03f);
                    br = Mathf.Lerp(br, 0.24f, Mathf.Max(hSeam * 0.72f, vSeam * 0.35f));
                    // Crista central e sombra na borda inferior do beiral
                    br = Mathf.Lerp(br, 1.00f, SeamLine(ax, 0.0045f) * 0.35f);
                    if (v < 0.580f) br *= 0.72f;
                    br = ApplyContourInk(sdR, br, ContourWidth, 0.20f);
                    return true;
                }
            }

            // Cornija com mata-caes (corbeis) sob o beiral
            if (v >= 0.500f && v < 0.562f)
            {
                float t = (v - 0.500f) / 0.062f;
                float halfW = Mathf.Lerp(0.312f, 0.402f, t);
                if (ax <= halfW)
                {
                    float sdC = ax - halfW;
                    br = dx < 0f ? 0.86f : 0.50f;
                    // 7 colchetes de pedra ritmados
                    if (v < 0.538f)
                    {
                        float brack = Mathf.Cos(dx * 54f);
                        br *= brack > 0f ? 0.96f : 0.62f;
                    }
                    br = Mathf.Lerp(br, 0.22f, SeamLine(v - 0.538f, 0.0045f) * 0.70f);
                    br = ApplyContourInk(sdC, br, ContourWidth, 0.20f);
                    return true;
                }
            }

            // Corpo de alvenaria da torre + sapata chanfrada
            float wallHalfW;
            if (v < 0.105f)
            {
                wallHalfW = Mathf.Lerp(0.386f, 0.344f, v / 0.105f);
            }
            else if (v < 0.505f)
            {
                wallHalfW = Mathf.Lerp(0.336f, 0.308f, (v - 0.105f) / 0.400f);
            }
            else
            {
                return false;
            }

            if (ax > wallHalfW) return false;
            float sdW = Mathf.Max(ax - wallHalfW, -v);

            float wallLight = dx < 0f ? 0.86f : 0.56f;
            if (v < 0.105f)
            {
                br = wallLight * 0.90f;
                br = Mathf.Lerp(br, 0.23f, SeamLine(v - 0.056f, 0.0048f) * 0.70f);
                br = Mathf.Lerp(br, 0.22f, SeamLine(v - 0.105f, 0.0052f) * 0.75f);
            }
            else
            {
                // Juntas de alvenaria + pedras de cunhal nos cantos
                float courseH = 0.068f;
                float rowF = (v - 0.105f) / courseH;
                int row = Mathf.FloorToInt(rowF);
                float frac = rowF - row;
                float hSeam = SeamLine(Mathf.Min(frac, 1f - frac) * courseH, 0.0040f);
                float vOff = ((row & 1) == 0) ? 0f : 0.5f;
                float vSeam = SeamLine(Mathf.Abs(Mathf.Repeat(dx * 7.5f + vOff, 1f) - 0.5f) - 0.46f, 0.05f);
                br = wallLight + (((row & 1) == 0) ? 0.025f : -0.025f);
                br = Mathf.Lerp(br, 0.25f, Mathf.Max(hSeam * 0.62f, vSeam * 0.32f));
                // Pedras de esquina mais claras (quoin blocks)
                float quoinW = ((row & 1) == 0) ? 0.062f : 0.042f;
                if (wallHalfW - ax < quoinW)
                    br = Mathf.Clamp01(br + 0.08f);
                // Sombra sob os corbeis
                br *= Mathf.Lerp(0.68f, 1f, SmoothRange(0.505f, 0.445f, v));
            }

            // Porta principal em arco com moldura de pedra
            float doorSpring = 0.165f;
            float doorHalf = 0.084f;
            bool inDoorRect = v < doorSpring && ax < doorHalf;
            bool inDoorArch = v >= doorSpring && Mathf.Sqrt(dx * dx + (v - doorSpring) * (v - doorSpring)) < doorHalf;
            float doorRingD = v >= doorSpring
                ? Mathf.Sqrt(dx * dx + (v - doorSpring) * (v - doorSpring)) - doorHalf
                : ax - doorHalf;
            if (inDoorRect || inDoorArch)
            {
                br = 0.19f + 0.05f * (1f - ax / doorHalf);
                // Divisao de tabuas verticais na porta
                br = Mathf.Lerp(br, 0.11f, SeamLine(Mathf.Abs(Mathf.Repeat(dx * 18f, 1f) - 0.5f), 0.10f) * 0.50f);
            }
            else if (doorRingD >= 0f && doorRingD < 0.026f && v < 0.278f)
            {
                br = Mathf.Clamp01(wallLight + 0.14f);
                if (doorRingD < 0.008f) br *= 0.62f;
            }

            // Frestas / janelas em arco no andar superior
            for (int wIdx = -1; wIdx <= 1; wIdx++)
            {
                float wx = wIdx * 0.172f;
                float wy = wIdx == 0 ? 0.390f : 0.365f;
                float hw = wIdx == 0 ? 0.028f : 0.022f;
                float hh = wIdx == 0 ? 0.058f : 0.048f;
                float wdx = Mathf.Abs(u - (0.5f + wx));
                bool inWin = wdx < hw && (v > wy - hh * 0.6f && (v < wy + hh * 0.25f || (wdx * wdx + (v - (wy + hh * 0.25f)) * (v - (wy + hh * 0.25f))) < hw * hw));
                if (inWin) br = 0.17f;
                else if (wdx < hw + 0.015f && v > wy - hh * 0.72f && v < wy - hh * 0.55f) br = Mathf.Min(1f, wallLight + 0.16f); // peitoril iluminado
            }

            br = ApplyContourInk(sdW, br, ContourWidth, 0.20f);
            return true;
        }

        private static float RoofHalfWidth(float v)
        {
            float t = Mathf.Clamp01((v - 0.555f) / 0.363f);
            return 0.452f * Mathf.Pow(1f - t, 1.32f) + 0.016f * (1f - t);
        }

        // ===== Auxiliares matematicos SDF & acabamento de tinta =====
        private static float SmoothRange(float edge0, float edge1, float x)
        {
            float denom = edge1 - edge0;
            if (Mathf.Abs(denom) < 1e-6f) return x >= edge1 ? 1f : 0f;
            float t = Mathf.Clamp01((x - edge0) / denom);
            return t * t * (3f - 2f * t);
        }

        private static float SeamLine(float dist, float halfWidth)
        {
            return 1f - SmoothRange(halfWidth * 0.35f, halfWidth, Mathf.Abs(dist));
        }

        private static float ApplyContourInk(float sd, float br, float width, float inkValue)
        {
            float rim = 1f - SmoothRange(-width * 0.25f, -width, sd);
            return Mathf.Lerp(br, inkValue, Mathf.Clamp01(rim) * 0.78f);
        }

        private static float SdCircle(float px, float py, float cx, float cy, float r)
        {
            float dx = px - cx, dy = py - cy;
            return Mathf.Sqrt(dx * dx + dy * dy) - r;
        }

        private static float SdSegment(float px, float py, float ax, float ay, float bx, float by)
        {
            float pax = px - ax, pay = py - ay;
            float bax = bx - ax, bay = by - ay;
            float denom = bax * bax + bay * bay;
            float h = denom > 1e-8f ? Mathf.Clamp01((pax * bax + pay * bay) / denom) : 0f;
            float dx = pax - bax * h, dy = pay - bay * h;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        private static float SdPolygon(float x, float y, Vector2[] p)
        {
            float minDist = 1e6f;
            bool inside = false;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
            {
                float d = SdSegment(x, y, p[j].x, p[j].y, p[i].x, p[i].y);
                if (d < minDist) minDist = d;
                if (((p[i].y > y) != (p[j].y > y)) && (x < (p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y) + p[i].x))
                    inside = !inside;
            }
            return inside ? -minDist : minDist;
        }

        /// <summary>Vinheta radial warm-obsidian cartografica 256x256 (centro transparente, cantos em alpha 0.58).</summary>
        public static Sprite Vignette()
        {
            if (_vignette != null) return _vignette;
            const int N = 256;
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f;
                    float dy = (y + 0.5f) / N * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    // Centro cristalino ate ~52% do raio; rampa quintica sedosa ate 0.58 nos cantos
                    float t = Mathf.InverseLerp(0.52f, 1.408f, d);
                    float s = t * t * t * (t * (t * 6f - 15f) + 10f);
                    float dither = (Hash01(x, y) - 0.5f) / 255f;
                    float a = Mathf.Clamp01(s * 0.58f + dither * (s > 0.01f ? 1f : 0f));
                    // Tom warm-obsidian: sepia escuro sutil na borda interna que aprofunda nos cantos
                    byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(24f, 11f, s)), 0, 255);
                    byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(18f, 8f, s)), 0, 255);
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(13f, 6f, s)), 0, 255);
                    px[y * N + x] = new Color32(r, g, b, (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255));
                }
            }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "PD_MapVignette"
            };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _vignette = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
            _vignette.name = tex.name;
            return _vignette;
        }

        private static float Hash01(int x, int y)
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h ^ (h >> 16)) / 4294967295f;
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
        public Action<Vector2> OnDoubleClickAt;

        public void OnPointerEnter(PointerEventData e) => OnHover?.Invoke(true);
        public void OnPointerExit(PointerEventData e) => OnHover?.Invoke(false);
        public void OnPointerMove(PointerEventData e) => OnMove?.Invoke(e.position);
        public void OnBeginDrag(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left || e.button == PointerEventData.InputButton.Middle) OnDragState?.Invoke(true); }
        public void OnDrag(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left || e.button == PointerEventData.InputButton.Middle) OnDragDelta?.Invoke(e.delta); }
        public void OnEndDrag(PointerEventData e) => OnDragState?.Invoke(false);
        public void OnScroll(PointerEventData e) => OnWheel?.Invoke(e.scrollDelta.y, e.position);
        public void OnPointerClick(PointerEventData e)
        {
            if (e.clickCount >= 2 && e.button == PointerEventData.InputButton.Left)
            {
                if (OnDoubleClickAt != null) OnDoubleClickAt.Invoke(e.position);
                else OnDoubleClick?.Invoke();
            }
        }
    }
}
