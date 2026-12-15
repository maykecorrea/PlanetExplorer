using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Visual da espada de Valerius Korr do vídeo de introdução: lâmina de obsidiana negra com rachaduras de lava
    /// vivas (laranja → amarelo no núcleo), as partes douradas/couro do modelo ficam como estão.
    /// Tudo procedural (sem arte nova): textura de rachaduras gerada em código (Voronoi F2−F1 com distorção),
    /// UV planar ao longo da lâmina gerado numa cópia da malha, material URP/Lit com emissão HDR
    /// (só o núcleo da rachadura passa do limiar do bloom) e pulso lento de "magma respirando" + luz quente.
    /// </summary>
    public sealed class LavaBladeLook : MonoBehaviour
    {
        public const string LookMarkerName = "LavaBladeLook";
        public static readonly Color LavaHot = new Color(1.0f, 0.42f, 0.08f);
        public const float EmissionIntensity = 3.2f;
        public float PulsePeriodSeconds = 2.6f;
        public float PulseAmount = 0.22f;

        private static Texture2D _crackEmission, _crackAlbedo;
        private readonly List<Material> _lavaMats = new List<Material>();
        private Light _glow;
        private float _phase;

        /// <summary>Partes que NÃO viram lava (metal dourado, couro do cabo).</summary>
        public static bool KeepsOriginal(string materialName)
        {
            if (string.IsNullOrEmpty(materialName)) return false;
            string n = materialName.ToLowerInvariant();
            return n.Contains("electrum") || n.Contains("gold") || n.Contains("ouro") || n.Contains("leather") || n.Contains("couro") || n.Contains("carbon");
        }

        public static LavaBladeLook Apply(GameObject weapon)
        {
            if (weapon == null) return null;
            var look = weapon.GetComponent<LavaBladeLook>() ?? weapon.AddComponent<LavaBladeLook>();
            look.Build();
            return look;
        }

        private void Build()
        {
            if (_lavaMats.Count > 0) return;
            _phase = UnityEngine.Random.value * 10f;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return;
            EnsureTextures();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                var lavaSubmeshes = new List<int>();
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && KeepsOriginal(mats[i].name)) continue;
                    var m = new Material(shader) { name = "PD_ValeriusLavaObsidian" };
                    m.SetTexture("_BaseMap", _crackAlbedo);
                    m.SetColor("_BaseColor", Color.white);
                    m.SetFloat("_Metallic", 0.72f);
                    m.SetFloat("_Smoothness", 0.62f);
                    m.SetTexture("_EmissionMap", _crackEmission);
                    m.SetColor("_EmissionColor", LavaHot * EmissionIntensity);
                    m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    mats[i] = m;
                    _lavaMats.Add(m);
                    lavaSubmeshes.Add(i);
                }
                r.sharedMaterials = mats;
                if (lavaSubmeshes.Count > 0 && r is MeshRenderer)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null) mf.sharedMesh = WithBladeUv(mf.sharedMesh, lavaSubmeshes);
                }
            }
            // brilho quente na lâmina (alcance curto: ilumina as mãos e o peito como no vídeo)
            var lg = new GameObject("LavaBladeGlow");
            lg.transform.SetParent(transform, false);
            lg.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            _glow = lg.AddComponent<Light>();
            _glow.type = LightType.Point;
            _glow.color = new Color(1f, 0.45f, 0.14f);
            _glow.range = 2.4f;
            _glow.intensity = 1.6f;
            _glow.shadows = LightShadows.None;
        }

        /// <summary>UV planar ao longo da lâmina (u = largura, v = comprimento) só nos vértices das partes que viram lava.</summary>
        private static Mesh WithBladeUv(Mesh src, List<int> submeshes)
        {
            if (!src.isReadable) return src;
            var mesh = Instantiate(src);
            mesh.name = src.name + "_lavaUV";
            var v = mesh.vertices;
            var uv = new Vector2[v.Length];
            var old = mesh.uv;
            if (old != null && old.Length == v.Length) Array.Copy(old, uv, v.Length);
            const float tile = 0.42f; // 1 repetição da textura a cada ~42 cm (no espaço da malha)
            foreach (int s in submeshes)
            {
                if (s >= mesh.subMeshCount) continue;
                foreach (int idx in mesh.GetTriangles(s))
                    uv[idx] = new Vector2(v[idx].x / tile + v[idx].z * 0.37f / tile, v[idx].y / tile);
            }
            mesh.uv = uv;
            return mesh;
        }

        private static void EnsureTextures()
        {
            if (_crackEmission != null && _crackAlbedo != null) return;
            var it = BuildTextures(int.MaxValue);
            while (it.MoveNext()) { }
        }

        /// <summary>Gera as texturas de rachadura em fatias de <paramref name="rowsPerSlice"/> linhas (yield null entre fatias),
        /// para quem monta a cena com orçamento por frame (ex.: Mundo dos Sonhos). Sem efeito se já existem.</summary>
        public static System.Collections.IEnumerator WarmTexturesSliced(int rowsPerSlice = 12)
        {
            if (_crackEmission != null && _crackAlbedo != null) yield break;
            var it = BuildTextures(Mathf.Max(1, rowsPerSlice));
            while (it.MoveNext()) yield return null;
        }

        public static bool TexturesReady => _crackEmission != null && _crackAlbedo != null;

        private static System.Collections.IEnumerator BuildTextures(int rowsPerSlice)
        {
            const int N = 256;
            var rng = new System.Random(7731);
            const int cells = 7;
            var pts = new Vector2[cells * cells];
            for (int y = 0; y < cells; y++)
            for (int x = 0; x < cells; x++)
                pts[y * cells + x] = new Vector2((x + (float)rng.NextDouble()) / cells, (y + (float)rng.NextDouble()) / cells);
            var e = new Color[N * N];
            var a = new Color[N * N];
            for (int py = 0; py < N; py++)
            {
                if (py > 0 && py % rowsPerSlice == 0) yield return null;
            for (int px = 0; px < N; px++)
            {
                float u = (px + 0.5f) / N, w = (py + 0.5f) / N;
                // distorção (rachaduras orgânicas, não poligonais)
                float du = 0.035f * Mathf.Sin(w * 6.283f * 3f + Mathf.Sin(u * 6.283f * 2f) * 1.3f);
                float dw = 0.035f * Mathf.Sin(u * 6.283f * 3f + Mathf.Cos(w * 6.283f * 2f) * 1.1f);
                float f1 = 9f, f2 = 9f;
                Vector2 p = new Vector2(u + du, w + dw);
                // grade com jitter: basta a vizinhança 5×5 de células (com wrap) — ~18× menos distâncias que varrer todas
                int cx = Mathf.FloorToInt(p.x * cells), cy = Mathf.FloorToInt(p.y * cells);
                for (int oy = -2; oy <= 2; oy++)
                for (int ox = -2; ox <= 2; ox++)
                {
                    int gx = cx + ox, gy = cy + oy;
                    int wx = ((gx % cells) + cells) % cells, wy = ((gy % cells) + cells) % cells;
                    var q = pts[wy * cells + wx] + new Vector2((gx - wx) / cells, (gy - wy) / cells);
                    float d = (p - q).magnitude;
                    if (d < f1) { f2 = f1; f1 = d; } else if (d < f2) f2 = d;
                }
                float edge = f2 - f1;                          // 0 na fronteira entre células
                float core = Mathf.Clamp01(1f - edge / 0.012f); // fio fino e quente
                float halo = Mathf.Clamp01(1f - edge / 0.05f);  // borda morna
                // fissuras menores (2ª oitava) mais fracas
                float fine = 0.5f + 0.5f * Mathf.Sin((u * 37f + w * 23f) + Mathf.Sin(w * 41f) * 2f);
                float hairline = Mathf.Clamp01((fine - 0.965f) / 0.035f) * halo * 0.0f;
                float hot = Mathf.Max(core, hairline);
                float warm = halo * halo;
                Color c = new Color(1f, 0.82f, 0.45f) * hot + new Color(0.85f, 0.22f, 0.03f) * (warm * (1f - hot)) * 0.55f;
                c.a = 1f;
                e[py * N + px] = c;
                // obsidiana: quase preta, levemente azulada, com borda queimada perto da rachadura
                float n = 0.5f + 0.5f * Mathf.Sin(u * 53f + Mathf.Cos(w * 29f) * 3f) * Mathf.Cos(w * 47f);
                Color basalt = Color.Lerp(new Color(0.035f, 0.035f, 0.045f), new Color(0.075f, 0.07f, 0.08f), n * 0.6f);
                Color scorched = Color.Lerp(basalt, new Color(0.35f, 0.12f, 0.03f), warm * 0.55f);
                scorched = Color.Lerp(scorched, new Color(1f, 0.55f, 0.15f), hot);
                scorched.a = 1f;
                a[py * N + px] = scorched;
            }
            }
            _crackEmission = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "PD_LavaCracks_Emission", wrapMode = TextureWrapMode.Repeat };
            _crackAlbedo = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "PD_LavaCracks_Albedo", wrapMode = TextureWrapMode.Repeat };
            _crackEmission.SetPixels(e); _crackEmission.Apply(true, false);
            _crackAlbedo.SetPixels(a); _crackAlbedo.Apply(true, false);
        }

        /// <summary>Intensidade da emissão num instante (pulso lento e assimétrico, nunca apaga).</summary>
        public float PulseAt(float t)
        {
            float s = Mathf.Sin((t + _phase) * Mathf.PI * 2f / Mathf.Max(0.3f, PulsePeriodSeconds));
            float s2 = Mathf.Sin((t + _phase) * Mathf.PI * 2f / (PulsePeriodSeconds * 0.37f));
            return 1f + PulseAmount * (0.75f * s + 0.25f * s2);
        }

        private void Update()
        {
            if (_lavaMats.Count == 0) return;
            float k = PulseAt(Time.time);
            var c = EnchantedLookRules.MagicEmission(LavaHot * (EmissionIntensity * k)); // vale do pulso não cai abaixo do limiar
            for (int i = 0; i < _lavaMats.Count; i++) if (_lavaMats[i] != null) _lavaMats[i].SetColor("_EmissionColor", c);
            if (_glow != null) _glow.intensity = 1.6f * k;
        }

        private void OnDestroy()
        {
            foreach (var m in _lavaMats) if (m != null) { if (Application.isPlaying) Destroy(m); else DestroyImmediate(m); }
            _lavaMats.Clear();
        }
    }
}
