using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Passe AAA das FONTES DE LUZ (29/11, pedido do Mayke: "luzes do fogo, fogueira, cristal").
    /// Roda depois do ambiente da Fase 1 em cada cena (A, B, C) e é idempotente:
    /// - FOGO: chama em flipbook procedural (4×4) alpha + núcleo aditivo, brasas esticadas subindo, fumaça leve,
    ///   cama de brasas no chão, lenha carbonizada nas fogueiras, luz pontual ≈2000K com queda e flicker
    ///   (KharDunEnvLight.Fire); sombra só nas importantes (fogueira do acampamento, destroço da nave, braseiro do Koor).
    /// - CRISTAL: material facetado (PD_KharDunCrystalFaceted: faceta + fresnel + emissão interna + pulso) no lugar do
    ///   Lit emissivo chapado; glow falso bem mais fraco; luz fria que acompanha o pulso do cristal.
    /// - LUZ POLUÍDA: tabela de intensidade/alcance por luz (sem pilhas de 5/14 iguais), luzes duplicadas desligadas,
    ///   metal do cristal do destino sem emissão, raios gigantes cortados.
    /// Nada de imagem gerada por IA: todas as texturas são procedurais.
    /// </summary>
    public static partial class KharDunPhase1EnvironmentPass
    {
        public const string LightsTexDir = "Assets/Resources/Textures/KharDun/EnvFase1/LightsPass";
        public const string LightsMatDir = "Assets/Resources/Materials/KharDun/EnvFase1/LightsPass";
        public const string LightsMeshDir = "Assets/Resources/Meshes/KharDun/LightsPass";
        public const string CrystalShaderPath = "Assets/Resources/Shaders/Environment/PD_KharDunCrystalFaceted.shader";
        public const string CrystalShaderName = "PlanetDiscover/KharDun/CrystalFaceted";
        /// <summary>Temperatura do fogo (K). 1800–2200K = laranja de lenha.</summary>
        public const float FireKelvin = 2000f;
        public const string FireUpgradedMarker = "LS_FogoAAA";

        [MenuItem("Planet Discover/Khar-Dûn/Ambiente Fase 1/Passe de fontes de luz (fogo, cristal) nas cenas A, B e C")]
        public static void LightSourcesApplyMenu() => LightSourcesApplyAll(false, false);

        /// <summary>Batch: aplica o passe de luzes nas 3 cenas e salva (sem capturar).</summary>
        public static void LightSourcesApplyBatch() => ExitBatch(LightSourcesApplyAll(false, false));

        /// <summary>Batch: aplica e salva; depois captura (fase "depois").</summary>
        public static void LightSourcesApplyCaptureBatch() => ExitBatch(LightSourcesApplyAll(false, true));

        private static bool LightSourcesApplyAll(bool before, bool after)
        {
            bool ok = true;
            if (before) ok &= LightSourcesCapture("antes");
            foreach (Cenario c in new[] { Cenario.A, Cenario.B, Cenario.C })
            {
                try
                {
                    var scene = EditorSceneManager.OpenScene(ScenePathOf(c), OpenSceneMode.Single);
                    ApplyLightSources(c);
                    EditorSceneManager.SaveScene(scene, ScenePathOf(c));
                    AssetDatabase.SaveAssets();
                }
                catch (Exception e)
                {
                    ok = false;
                    Debug.LogError($"[Luzes] Falha no Cenário {c}: {e}");
                }
            }
            AssetDatabase.SaveAssets();
            if (after)
            {
                string phase = Environment.GetEnvironmentVariable("PD_LIGHTS_PHASE");
                ok &= LightSourcesCapture(string.IsNullOrWhiteSpace(phase) ? "depois" : phase.Trim());
            }
            return ok;
        }

        /// <summary>Passe na cena aberta (chamado também no fim do ApplyToOpenScene).</summary>
        public static void ApplyLightSources(Cenario c)
        {
            EnsureFolder(LightsTexDir);
            EnsureFolder(LightsMatDir);
            EnsureFolder(LightsMeshDir);
            var ctx = SceneCtx.Create(c);
            var lx = new LightFx();
            int fires = UpgradeFires(ctx, lx);
            int crystals = UpgradeCrystals(ctx, lx);
            int tuned = TuneSceneLights(ctx);
            var active = EditorSceneManager.GetActiveScene();
            if (active.IsValid()) EditorSceneManager.MarkSceneDirty(active);
            Debug.Log($"[Luzes] Cenário {c}: {fires} fogos AAA, {crystals} renderers de cristal facetado, {tuned} luzes ajustadas.");
        }

        // =====================================================================================
        // TEXTURAS / MATERIAIS PROCEDURAIS
        // =====================================================================================
        private sealed class LightFx
        {
            private Material _flame, _core, _ember, _smoke, _coal, _logs, _pool;
            private Mesh _logMesh;

            public Material Flame => _flame ??= ParticleMatLS("Mat_LS_FireFlipbook", FlameFlipbook(), new Color(3.0f, 1.25f, 0.32f, 1f), false);
            public Material Pool => _pool ??= ParticleMatLS("Mat_LS_FirePool", EmberDot(), new Color(1.3f, 0.55f, 0.16f, 1f), true);
            public Material Core => _core ??= ParticleMatLS("Mat_LS_FireCore", FlameFlipbook(), new Color(3.2f, 2.0f, 0.9f, 1f), true);
            public Material Ember => _ember ??= ParticleMatLS("Mat_LS_Ember", EmberDot(), new Color(4.0f, 1.7f, 0.45f, 1f), true);
            public Material Smoke => _smoke ??= ParticleMatLS("Mat_LS_Smoke", SmokePuff(), new Color(0.17f, 0.15f, 0.14f, 1f), false);
            public Material Coal => _coal ??= ParticleMatLS("Mat_LS_CoalBed", CoalBed(), new Color(2.2f, 0.75f, 0.22f, 1f), true);
            public Material Logs => _logs ??= LogMaterial();
            public Mesh LogMesh => _logMesh ??= BuildLogMesh();
        }

        private static Material ParticleMatLS(string name, Texture2D tex, Color tint, bool additive)
        {
            string path = $"{LightsMatDir}/{name}.mat";
            var fresh = HD2DEnvironmentController.CreateDarkAbyssParticleMaterial(name, tex, tint, additive);
            if (fresh == null) return null;
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing == null) { AssetDatabase.CreateAsset(fresh, path); return fresh; }
            existing.shader = fresh.shader;
            existing.CopyPropertiesFromMaterial(fresh);
            existing.shaderKeywords = fresh.shaderKeywords;
            existing.renderQueue = fresh.renderQueue;
            UnityEngine.Object.DestroyImmediate(fresh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        private static Texture2D SaveProceduralTex(string file, int w, int h, Color[] px, bool srgb, TextureWrapMode wrap)
        {
            string path = $"{LightsTexDir}/{file}";
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.SetPixels(px);
            t.Apply(false, false);
            string full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", path));
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllBytes(full, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Default;
                imp.alphaIsTransparency = true;
                imp.wrapMode = wrap;
                imp.mipmapEnabled = true;
                imp.sRGBTexture = srgb;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>smoothstep do HLSL (o Mathf.SmoothStep do Unity é outra coisa: interpola from→to).</summary>
        private static float Sstep(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        private static float Fbm(float x, float y, int oct = 4)
        {
            float a = 0.5f, s = 0f, n = 0f;
            for (int i = 0; i < oct; i++)
            {
                s += a * Mathf.PerlinNoise(x, y);
                n += a;
                x = x * 2.03f + 17.1f; y = y * 2.03f + 9.7f;
                a *= 0.5f;
            }
            return s / n;
        }

        /// <summary>Flipbook 4×4 de chama (512²): língua de fogo distorcida por fbm subindo, quebrando no topo ao longo dos quadros.</summary>
        private static Texture2D FlameFlipbook()
        {
            const string file = "fx_ls_flame_flipbook_4x4_v3.png";
            var have = AssetDatabase.LoadAssetAtPath<Texture2D>($"{LightsTexDir}/{file}");
            if (have != null) return have;
            const int tile = 128, n = 4, size = tile * n;
            var px = new Color[size * size];
            for (int f = 0; f < n * n; f++)
            {
                int fx = f % n, fy = (n - 1) - f / n; // quadro 0 em cima à esquerda (convenção do Unity)
                float t = f / (float)(n * n - 1);
                for (int y = 0; y < tile; y++)
                for (int x = 0; x < tile; x++)
                {
                    float u = (x + 0.5f) / tile, v = (y + 0.5f) / tile; // v = 0 embaixo
                    float rise = t * 1.6f;
                    float dn = Fbm(u * 3.2f + 3.7f, v * 2.6f - rise * 2.2f + f * 0.07f);
                    float dn2 = Fbm(u * 6.5f + 11.3f, v * 5.0f - rise * 3.0f);
                    float xo = (dn - 0.5f) * 0.42f * Mathf.Pow(v, 0.8f) + (dn2 - 0.5f) * 0.10f;
                    float dx = Mathf.Abs(u - 0.5f + xo);
                    // largura: base arredondada, afina para a ponta; a chama "encolhe" no fim da vida
                    float top = Mathf.Lerp(0.92f, 0.55f, t);
                    float vv = v / top;
                    float width = 0.25f * Mathf.Pow(Mathf.Clamp01(1f - vv), 0.85f) * Mathf.Sqrt(Mathf.Clamp01(vv / 0.12f) * 0.85f + 0.15f);
                    float body = 1f - Sstep(width * 0.55f, width, dx);
                    // quebra em línguas perto da ponta
                    float tongues = Sstep(0.30f, 0.62f, dn2 + (1f - vv) * 0.55f);
                    float fadeTop = 1f - Sstep(0.70f, 1.0f, vv + (dn - 0.5f) * 0.35f);
                    float fadeBottom = Sstep(0.0f, 0.10f, v);
                    float a = Mathf.Clamp01(body * tongues * fadeTop * fadeBottom * Mathf.Lerp(1f, 0.75f, t));
                    float core = Mathf.Clamp01(a * a * 1.3f * (1f - vv * 0.6f));
                    float lum = Mathf.Lerp(0.55f, 1f, core);
                    px[(fy * tile + y) * size + fx * tile + x] = new Color(lum, lum, lum, a);
                }
            }
            return SaveProceduralTex(file, size, size, px, true, TextureWrapMode.Clamp);
        }

        private static Texture2D EmberDot()
        {
            const string file = "fx_ls_ember_dot_v2.png";
            var have = AssetDatabase.LoadAssetAtPath<Texture2D>($"{LightsTexDir}/{file}");
            if (have != null) return have;
            const int s = 32;
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x + 0.5f) / s * 2f - 1f, dy = (y + 0.5f) / s * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(Mathf.Exp(-r * r * 9f) * 1.1f);
                px[y * s + x] = new Color(1f, 1f, 1f, a);
            }
            return SaveProceduralTex(file, s, s, px, true, TextureWrapMode.Clamp);
        }

        private static Texture2D SmokePuff()
        {
            const string file = "fx_ls_smoke_puff_v2.png";
            var have = AssetDatabase.LoadAssetAtPath<Texture2D>($"{LightsTexDir}/{file}");
            if (have != null) return have;
            const int s = 128;
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (x + 0.5f) / s, v = (y + 0.5f) / s;
                float dx = u * 2f - 1f, dy = v * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float nz = Fbm(u * 4f + 2.3f, v * 4f + 5.1f, 5);
                float a = Mathf.Clamp01((1f - Sstep(0.25f, 1f, r + (nz - 0.5f) * 0.6f)) * Mathf.Lerp(0.55f, 1.15f, nz));
                float lum = Mathf.Lerp(0.75f, 1f, nz);
                px[y * s + x] = new Color(lum, lum, lum, a);
            }
            return SaveProceduralTex(file, s, s, px, true, TextureWrapMode.Clamp);
        }

        /// <summary>Cama de brasas (aditiva): disco com pontos incandescentes e veios, borda escura (não acende nada).</summary>
        private static Texture2D CoalBed()
        {
            const string file = "fx_ls_coal_bed_v2.png";
            var have = AssetDatabase.LoadAssetAtPath<Texture2D>($"{LightsTexDir}/{file}");
            if (have != null) return have;
            const int s = 128;
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float u = (x + 0.5f) / s, v = (y + 0.5f) / s;
                float dx = u * 2f - 1f, dy = v * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float cells = Fbm(u * 9f + 1.3f, v * 9f + 7.7f, 3);
                float veins = 1f - Mathf.Abs(Fbm(u * 5f + 4.1f, v * 5f + 2.2f, 4) * 2f - 1f);
                float glow = Mathf.Pow(Mathf.Clamp01((cells - 0.48f) * 3.2f), 1.6f) * 0.9f + Mathf.Pow(veins, 8f) * 0.7f;
                float center = 1f - Sstep(0.15f, 0.95f, r);
                float a = Mathf.Clamp01(glow * center * 1.2f);
                px[y * s + x] = new Color(1f, Mathf.Lerp(0.55f, 1f, glow), Mathf.Lerp(0.35f, 0.9f, glow), a);
            }
            return SaveProceduralTex(file, s, s, px, true, TextureWrapMode.Clamp);
        }

        /// <summary>Lenha carbonizada: casca escura com fibras + emissão nas rachaduras perto da ponta que fica no fogo.</summary>
        private static Material LogMaterial()
        {
            const int w = 128, h = 256;
            string fa = "fx_ls_log_albedo_v3.png", fe = "fx_ls_log_emission_v3.png";
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{LightsTexDir}/{fa}");
            var emis = AssetDatabase.LoadAssetAtPath<Texture2D>($"{LightsTexDir}/{fe}");
            if (albedo == null || emis == null)
            {
                var pa = new Color[w * h];
                var pe = new Color[w * h];
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w, v = (y + 0.5f) / h; // u = volta, v = comprimento (1 = ponta no fogo)
                    float fib = Fbm(u * 22f, v * 2.5f, 4);
                    float cracks = 1f - Mathf.Abs(Fbm(u * 10f + 3f, v * 6f + 1f, 4) * 2f - 1f);
                    float charK = Sstep(0.10f, 0.70f, v);
                    Color bark = Color.Lerp(new Color(0.11f, 0.075f, 0.05f), new Color(0.06f, 0.045f, 0.035f), fib);
                    Color charC = Color.Lerp(new Color(0.035f, 0.032f, 0.03f), new Color(0.13f, 0.12f, 0.115f), fib * fib);
                    Color c = Color.Lerp(bark, charC, charK) * Mathf.Lerp(1f, 0.55f, Mathf.Pow(cracks, 6f));
                    c.a = 1f;
                    pa[y * w + x] = c;
                    float g = Mathf.Pow(cracks, 10f) * Sstep(0.55f, 0.98f, v) + Sstep(0.93f, 1f, v) * 0.6f * fib;
                    pe[y * w + x] = new Color(1f, 0.42f, 0.10f, 1f) * Mathf.Clamp01(g);
                }
                albedo = SaveProceduralTex(fa, w, h, pa, true, TextureWrapMode.Repeat);
                emis = SaveProceduralTex(fe, w, h, pe, true, TextureWrapMode.Repeat);
            }
            string path = $"{LightsMatDir}/Mat_LS_CharredLog.mat";
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool create = m == null;
            if (create) m = new Material(lit) { name = "Mat_LS_CharredLog" };
            else if (m.shader != lit) m.shader = lit;
            m.enableInstancing = true;
            m.SetTexture("_BaseMap", albedo);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.05f);
            m.SetFloat("_Metallic", 0f);
            m.SetTexture("_EmissionMap", emis);
            m.SetColor("_EmissionColor", new Color(1.8f, 1.8f, 1.8f));
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            if (create) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Tora de 1 m (eixo +Y, base em 0, ponta no fogo em 1) com casca irregular; UV v = comprimento.</summary>
        private static Mesh BuildLogMesh()
        {
            string path = $"{LightsMeshDir}/LS_CharredLog_v3.asset";
            var have = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (have != null && have.vertexCount > 0) return have;
            const int seg = 10, rings = 6;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings;
                for (int s = 0; s <= seg; s++)
                {
                    float u = s / (float)seg, a = u * Mathf.PI * 2f;
                    float rad = 0.5f * (0.78f + 0.44f * Mathf.PerlinNoise(u * 3f + 1.7f, v * 4f + 0.3f)) * Mathf.Lerp(1f, 0.72f, v * v);
                    verts.Add(new Vector3(Mathf.Cos(a) * rad, v, Mathf.Sin(a) * rad));
                    uvs.Add(new Vector2(u, v));
                }
            }
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < seg; s++)
            {
                int i0 = r * (seg + 1) + s, i1 = i0 + 1, i2 = i0 + seg + 1, i3 = i2 + 1;
                tris.Add(i0); tris.Add(i2); tris.Add(i1);
                tris.Add(i1); tris.Add(i2); tris.Add(i3);
            }
            // tampas
            foreach (int cap in new[] { 0, rings })
            {
                int c = verts.Count;
                verts.Add(new Vector3(0f, cap == 0 ? 0f : 1f, 0f));
                uvs.Add(new Vector2(0.5f, cap == 0 ? 0f : 1f));
                for (int s = 0; s < seg; s++)
                {
                    int a = cap * (seg + 1) + s, b = a + 1;
                    if (cap == 0) { tris.Add(c); tris.Add(a); tris.Add(b); }
                    else { tris.Add(c); tris.Add(b); tris.Add(a); }
                }
            }
            var mesh = new Mesh { name = "LS_CharredLog" };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            if (have != null) { have.Clear(); EditorUtility.CopySerialized(mesh, have); return have; }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static Color FireLightColor()
        {
            Color k = Mathf.CorrelatedColorTemperatureToRGB(FireKelvin);
            // ≈2000K puro é laranja-saturado demais no chão: 18% para o branco (lê como lenha, não como neon).
            return Color.Lerp(k, Color.white, 0.18f);
        }

        // =====================================================================================
        // FOGO
        // =====================================================================================
        private static int UpgradeFires(SceneCtx ctx, LightFx lx)
        {
            var roots = new List<Transform>();
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (t.name != "Chamas" || t.parent == null || t.GetComponent<ParticleSystem>() == null) continue;
                if (t.parent.Find("Brasas") == null) continue;
                if (!roots.Contains(t.parent)) roots.Add(t.parent);
            }
            int shadowed = 0;
            // importância: fogueira do acampamento > braseiro do Koor > fogo grande da nave
            roots.Sort((a, b) => FireImportance(b).CompareTo(FireImportance(a)));
            foreach (var root in roots)
            {
                float scale = EstimateFireScale(root);
                bool campfire = root.name.Contains("Fogueira") || root.name.Contains("Braseiro");
                if (campfire) scale = Mathf.Max(scale, 0.8f); // braseiro do Koor era minúsculo (raio 0,1) — lenha e chama sumiam
                bool important = FireImportance(root) >= 2 && shadowed < 2;
                UpgradeFire(ctx, root, scale, campfire, lx);
                if (FireLight(ctx, root, scale, campfire, important)) shadowed++;
            }
            return roots.Count;
        }

        private static int FireImportance(Transform root)
        {
            if (root.name.Contains("Fogueira")) return 3;
            if (root.name.Contains("Braseiro")) return 3;
            if (root.name.EndsWith("_0", StringComparison.Ordinal)) return 1;
            return 0;
        }

        private static float EstimateFireScale(Transform root)
        {
            var marker = root.Find(FireUpgradedMarker);
            if (marker != null) return Mathf.Max(0.3f, marker.localScale.x);
            float s = 1f;
            var ps = root.Find("Chamas")?.GetComponent<ParticleSystem>();
            if (ps != null)
            {
                var sh = ps.shape;
                s = Mathf.Clamp(sh.radius / 0.25f, 0.4f, 1.6f);
            }
            var m = new GameObject(FireUpgradedMarker);
            m.transform.SetParent(root, false);
            m.transform.localScale = Vector3.one * s; // guarda a escala original (o passe pode rodar de novo)
            return s;
        }

        private static ParticleSystem ChildPS(Transform root, string name, Vector3 worldPos, Material mat)
        {
            var t = root.Find(name);
            ParticleSystem ps;
            if (t == null) ps = NewParticles(root, name, worldPos, mat);
            else
            {
                ps = t.GetComponent<ParticleSystem>() ?? t.gameObject.AddComponent<ParticleSystem>();
                t.position = worldPos;
                var r = t.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = mat;
            }
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return ps;
        }

        private static void Flipbook(ParticleSystem ps)
        {
            var ts = ps.textureSheetAnimation;
            ts.enabled = true;
            ts.mode = ParticleSystemAnimationMode.Grid;
            ts.numTilesX = 4;
            ts.numTilesY = 4;
            ts.animation = ParticleSystemAnimationType.WholeSheet;
            ts.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 0.999f));
            ts.cycleCount = 1;
        }

        private static Gradient Grad(Color[] cols, float[] ct, float[] alphas, float[] at)
        {
            var g = new Gradient();
            var ck = new GradientColorKey[cols.Length];
            for (int i = 0; i < cols.Length; i++) ck[i] = new GradientColorKey(cols[i], ct[i]);
            var ak = new GradientAlphaKey[alphas.Length];
            for (int i = 0; i < alphas.Length; i++) ak[i] = new GradientAlphaKey(alphas[i], at[i]);
            g.SetKeys(ck, ak);
            return g;
        }

        private static void UpgradeFire(SceneCtx ctx, Transform root, float s, bool campfire, LightFx lx)
        {
            if (root.name == "EnvF1_Braseiro_CidadeDoKoor" && ctx.HasBrazier)
                root.position = FindFreeFireSpot(ctx.BrazierPos, root); // estava meio dentro da tenda do abrigo
            if (ctx.Kind != Cenario.A) root.position = SnapFireToGround(root); // piso da caverna tem altura própria (lenha enterrada)
            Vector3 basePos = root.position; // CreateFire: raiz no chão, no centro do fogo

            // 1) Chama principal: flipbook alpha (cobre o chão mesmo sob sol), cor quente HDR
            var flames = ChildPS(root, "Chamas", basePos + Vector3.up * 0.30f * s, lx.Flame);
            {
                var main = flames.main;
                main.loop = true; main.duration = 1f; main.prewarm = true; main.playOnAwake = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.1f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.30f * s, 0.65f * s);
                main.startSize = new ParticleSystem.MinMaxCurve(1.3f * s, 1.8f * s);
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.85f, 1f), new Color(1f, 0.80f, 0.60f, 1f));
                main.gravityModifier = -0.08f;
                main.maxParticles = 40;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.scalingMode = ParticleSystemScalingMode.Shape;
                var em = flames.emission; em.enabled = true; em.rateOverTime = 26f;
                var sh = flames.shape;
                sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 6f; sh.radius = 0.20f * s;
                sh.rotation = new Vector3(-90f, 0f, 0f);
                var col = flames.colorOverLifetime; col.enabled = true;
                col.color = new ParticleSystem.MinMaxGradient(Grad(
                    new[] { new Color(1f, 0.85f, 0.50f), new Color(1f, 0.55f, 0.16f), new Color(0.90f, 0.26f, 0.05f), new Color(0.30f, 0.06f, 0.02f) },
                    new[] { 0f, 0.22f, 0.60f, 1f },
                    new[] { 0f, 1f, 0.85f, 0f }, new[] { 0f, 0.08f, 0.55f, 1f }));
                var sol = flames.sizeOverLifetime; sol.enabled = true;
                var curve = new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.55f));
                sol.size = new ParticleSystem.MinMaxCurve(1f, curve);
                var nz = flames.noise; nz.enabled = true; nz.strength = 0.25f * s; nz.frequency = 1.3f; nz.scrollSpeed = 0.8f;
                Flipbook(flames);
                var r = flames.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Billboard;
                r.sortingFudge = -1f;
            }

            // 2) Núcleo aditivo amarelo-branco (é ele que passa do bloom)
            var core = ChildPS(root, "Nucleo", basePos + Vector3.up * 0.18f * s, lx.Core);
            {
                var main = core.main;
                main.loop = true; main.duration = 1f; main.prewarm = true; main.playOnAwake = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.55f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f * s, 0.5f * s);
                main.startSize = new ParticleSystem.MinMaxCurve(0.55f * s, 0.8f * s);
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
                main.maxParticles = 24;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = core.emission; em.enabled = true; em.rateOverTime = 20f;
                var sh = core.shape;
                sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 4f; sh.radius = 0.12f * s;
                sh.rotation = new Vector3(-90f, 0f, 0f);
                var col = core.colorOverLifetime; col.enabled = true;
                col.color = new ParticleSystem.MinMaxGradient(Grad(
                    new[] { new Color(1f, 0.95f, 0.8f), new Color(1f, 0.7f, 0.3f) }, new[] { 0f, 1f },
                    new[] { 0f, 0.8f, 0f }, new[] { 0f, 0.2f, 1f }));
                Flipbook(core);
                core.GetComponent<ParticleSystemRenderer>().sortingFudge = -2f;
            }

            // 3) Brasas/faíscas subindo (esticadas pela velocidade, sacudidas por ruído)
            var embers = ChildPS(root, "Brasas", basePos + Vector3.up * 0.25f * s, lx.Ember);
            {
                var main = embers.main;
                main.loop = true; main.duration = 2f; main.prewarm = true; main.playOnAwake = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.0f * s + 0.4f, 2.2f * s + 0.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.45f, 1f), new Color(1f, 0.5f, 0.15f, 1f));
                main.gravityModifier = -0.05f;
                main.maxParticles = 60;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = embers.emission; em.enabled = true; em.rateOverTime = 9f * s + 3f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0.6f, (short)4, (short)9, 1, 1.7f) });
                var sh = embers.shape;
                sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 16f; sh.radius = 0.25f * s;
                sh.rotation = new Vector3(-90f, 0f, 0f);
                var col = embers.colorOverLifetime; col.enabled = true;
                col.color = new ParticleSystem.MinMaxGradient(Grad(
                    new[] { new Color(1f, 0.9f, 0.6f), new Color(1f, 0.45f, 0.1f), new Color(0.7f, 0.12f, 0.02f) }, new[] { 0f, 0.5f, 1f },
                    new[] { 1f, 1f, 0f }, new[] { 0f, 0.6f, 1f }));
                var sol = embers.sizeOverLifetime; sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
                var nz = embers.noise; nz.enabled = true; nz.strength = 0.9f; nz.frequency = 1.1f; nz.scrollSpeed = 0.6f;
                var r = embers.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.05f;
                r.lengthScale = 1.2f;
            }

            // 4) Fumaça leve (alpha, escura, cresce e gira devagar)
            var smoke = ChildPS(root, "Fumaca", basePos + Vector3.up * 1.0f * s, lx.Smoke);
            {
                var main = smoke.main;
                main.loop = true; main.duration = 3f; main.prewarm = true; main.playOnAwake = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(3.0f, 4.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.7f * s, 1.2f * s);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(1f, 1f, 1f, 0.22f);
                main.maxParticles = 20;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = smoke.emission; em.enabled = true; em.rateOverTime = 3.5f;
                var sh = smoke.shape;
                sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 8f; sh.radius = 0.15f * s;
                sh.rotation = new Vector3(-90f, 0f, 0f);
                var col = smoke.colorOverLifetime; col.enabled = true;
                col.color = new ParticleSystem.MinMaxGradient(Grad(
                    new[] { new Color(0.55f, 0.42f, 0.32f), Color.white }, new[] { 0f, 0.4f },
                    new[] { 0f, 1f, 0f }, new[] { 0f, 0.25f, 1f }));
                var sol = smoke.sizeOverLifetime; sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.4f));
                var rol = smoke.rotationOverLifetime; rol.enabled = true; rol.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
                var nz = smoke.noise; nz.enabled = true; nz.strength = 0.35f; nz.frequency = 0.4f;
            }

            // 5) Cama de brasas no chão (quad aditivo deitado)
            var bed = root.Find("LS_CamaDeBrasas");
            if (bed == null)
            {
                var go = new GameObject("LS_CamaDeBrasas");
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                bed = go.transform;
            }
            bed.position = basePos + Vector3.up * 0.04f;
            bed.rotation = Quaternion.Euler(90f, 0f, 0f);
            bed.localScale = Vector3.one * (campfire ? 1.0f : 1.3f) * s;
            bed.GetComponent<MeshRenderer>().sharedMaterial = lx.Coal;

            // 5b) Poça de luz quente no chão (aditiva, gaussiana): o chão em volta "acende" mesmo sob o sol da Zona A
            var pool = root.Find("LS_PocaDeLuz");
            if (pool == null)
            {
                var go = new GameObject("LS_PocaDeLuz");
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                var mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                pool = go.transform;
            }
            pool.position = basePos + Vector3.up * 0.03f;
            pool.rotation = Quaternion.Euler(90f, 0f, 0f);
            pool.localScale = Vector3.one * (campfire ? 4.2f : 3.4f) * s;
            pool.GetComponent<MeshRenderer>().sharedMaterial = lx.Pool;

            // 6) Lenha carbonizada em "tenda" (só fogueira/braseiro; o fogo da nave queima destroço)
            var logs = root.Find("LS_Lenha");
            if (campfire)
            {
                if (logs != null) UnityEngine.Object.DestroyImmediate(logs.gameObject);
                var lroot = new GameObject("LS_Lenha").transform;
                lroot.SetParent(root, false);
                lroot.position = basePos;
                const int count = 5;
                for (int i = 0; i < count; i++)
                {
                    float a = (i / (float)count) * 360f + 17f;
                    var log = new GameObject($"Tora_{i}");
                    log.transform.SetParent(lroot, false);
                    Quaternion yaw = Quaternion.Euler(0f, a, 0f);
                    Vector3 outward = yaw * Vector3.forward;
                    Vector3 foot = basePos + outward * 0.46f * s + Vector3.up * 0.04f;
                    Vector3 tip = basePos + Vector3.up * (0.34f + 0.05f * Mathf.Sin(i * 2.3f)) * s + outward * 0.05f * s;
                    Vector3 dir = tip - foot;
                    log.transform.position = foot;
                    log.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir.normalized) * Quaternion.Euler(0f, a * 3f, 0f);
                    log.transform.localScale = new Vector3(0.15f * s, dir.magnitude * 1.10f, 0.15f * s);
                    log.AddComponent<MeshFilter>().sharedMesh = lx.LogMesh;
                    var mr = log.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = lx.Logs;
                    mr.shadowCastingMode = ShadowCastingMode.On;
                }
            }

            // 7) Glow falso quente bem mais discreto (o "borrão" laranja chapado era ele)
            var glow = root.Find("EnvF1_FakeGlow");
            if (glow != null)
            {
                var gps = glow.GetComponent<ParticleSystem>();
                var main = gps.main;
                main.startSize = (ctx.Kind == Cenario.A ? 1.8f : 2.4f) * s;
                main.startColor = new Color(1f, 0.55f, 0.22f, ctx.Kind == Cenario.A ? 0.08f : 0.16f);
                glow.position = basePos + Vector3.up * 0.45f * s;
            }
        }

        private static Vector3 SnapFireToGround(Transform root)
        {
            Physics.SyncTransforms();
            Vector3 p = root.position;
            float best = float.NegativeInfinity;
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 2.5f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(root)) continue;
                if (Mathf.Abs(h.point.y - p.y) > 1.2f) continue; // viga/teto acima não conta
                if (float.IsNegativeInfinity(best) || Mathf.Abs(h.point.y - p.y) < Mathf.Abs(best - p.y)) best = h.point.y;
            }
            if (float.IsNegativeInfinity(best)) return p;
            Debug.Log($"[Luzes] {root.name}: chão em y={best:0.00} (raiz estava em {p.y:0.00})");
            return new Vector3(p.x, best, p.z);
        }

        /// <summary>Ponto livre perto do original (sem props/colisores num raio de ~0,7 m), o mais perto possível.</summary>
        private static Vector3 FindFreeFireSpot(Vector3 origin, Transform self)
        {
            Physics.SyncTransforms();
            var rends = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int Hits(Vector3 p)
            {
                int h = 0;
                var box = new Bounds(p + Vector3.up * 0.6f, new Vector3(1.5f, 1.1f, 1.5f));
                foreach (var r in rends)
                {
                    if (r == null || r.transform.IsChildOf(self) || r is ParticleSystemRenderer) continue;
                    if (IsUnder(r.transform, EnvRootName)) continue;
                    var b = r.bounds;
                    if (b.size.x > 7f || b.size.z > 7f) continue; // piso/paredão
                    if (b.max.y < p.y + 0.12f) continue;           // coisa rente ao chão
                    if (b.Intersects(box)) h++;
                }
                return h;
            }
            Vector3 best = origin; int bestH = Hits(origin);
            if (bestH == 0) return origin;
            for (float rad = 0.6f; rad <= 2.41f && bestH > 0; rad += 0.6f)
            for (int k = 0; k < 12; k++)
            {
                float a = k / 12f * Mathf.PI * 2f;
                Vector3 p = origin + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rad;
                int h = Hits(p);
                if (h < bestH) { bestH = h; best = p; if (h == 0) break; }
            }
            return best;
        }

        /// <summary>Luz do fogo (≈2000K, queda suave, flicker). Retorna true se ficou com sombra.</summary>
        private static bool FireLight(SceneCtx ctx, Transform root, float s, bool campfire, bool important)
        {
            Vector3 p = root.position;
            var marker = root.Find(FireUpgradedMarker);
            if (marker != null) p = marker.position;
            Light best = null; float bestD = 2.8f;
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (l.type != LightType.Point) continue;
                if (!(l.name.Contains("Fogo") || l.name.Contains("Hearth") || l.name.Contains("Brasa") && !l.name.Contains("Nave"))) continue;
                Vector3 d = l.transform.position - p; d.y = 0f;
                if (d.magnitude < bestD) { bestD = d.magnitude; best = l; }
            }
            if (best == null && !campfire && !important) return false; // fogos pequenos da nave: só VFX (orçamento)
            if (best == null)
            {
                var lg = new GameObject("Light_EnvF1_Fogo");
                lg.transform.SetParent(root, false);
                best = lg.AddComponent<Light>();
                best.type = LightType.Point;
            }
            best.transform.position = p + Vector3.up * (0.75f * s + 0.25f);
            best.color = FireLightColor();
            bool day = ctx.Kind == Cenario.A;
            // sob o sol da Zona A precisa de mais energia para o chão em volta acender; na caverna menos (sem estourar)
            best.intensity = (campfire ? (day ? 6.0f : 6.5f) : (day ? 4.0f : 3.6f)) * Mathf.Lerp(0.8f, 1.1f, Mathf.InverseLerp(0.5f, 1f, s));
            best.range = (campfire ? (day ? 8.5f : 10f) : 6.5f) * Mathf.Lerp(0.85f, 1.1f, Mathf.InverseLerp(0.5f, 1f, s));
            best.shadows = important ? LightShadows.Soft : LightShadows.None;
            best.shadowStrength = 0.75f;
            best.shadowNearPlane = 0.3f;
            best.shadowBias = 0.05f;
            best.shadowNormalBias = 0.4f;
            var el = best.GetComponent<KharDunEnvLight>() ?? best.gameObject.AddComponent<KharDunEnvLight>();
            el.LightMode = KharDunEnvLight.Mode.Fire;
            el.BaseIntensity = best.intensity;
            el.BaseRange = best.range;
            el.Priority = campfire ? 2.5f : 1.6f;
            el.CullDistance = ctx.LightCullDistance;
            return important;
        }

        // =====================================================================================
        // CRISTAIS
        // =====================================================================================
        private static readonly string[] CrystalPropKeys = { "prop_crystal_cluster", "cristal_destino", "prop_crystal_pedestal", "prop_crystal_lantern", "ZA_prop_crystal_cluster" };

        private static bool IsCrystalSlot(string propKey, Material m)
        {
            if (m == null) return false;
            string n = m.name;
            if (n.StartsWith("Mat_LS_Crystal_", StringComparison.Ordinal)) return true;
            if (n.Contains("CrystalBlue")) return true;
            if (n.Contains("Chalcedony")) return true;
            if (propKey == "prop_crystal_cluster" || propKey == "ZA_prop_crystal_cluster")
                return false; // prop_crystal_cluster possui textura PBR dedicada (albedo + normal): não sobrescrever com shader liso sem textura!
            return false; // cristal_destino/pedestal/lanterna: arte própria (só a emissão é contida, ver TameHeroCrystal)
        }

        /// <summary>Metais do cristal do destino/lanterna não brilham (a variação Glow do passe antigo acendia tudo).</summary>
        private static bool IsMetalGlowSlot(Material m)
        {
            if (m == null || !m.name.StartsWith("Mat_EnvF1_Glow_", StringComparison.Ordinal)) return false;
            string n = m.name;
            return n.Contains("alloy") || n.Contains("bronze") || n.Contains("brass") || n.Contains("borders")
                   || n.Contains("faceplate") || n.Contains("Cinnabar");
        }

        private static Material CrystalMaterial(Color hue, int tier, bool sunny)
        {
            string key = $"{Mathf.RoundToInt(hue.r * 9f)}{Mathf.RoundToInt(hue.g * 9f)}{Mathf.RoundToInt(hue.b * 9f)}";
            string name = $"Mat_LS_Crystal_{key}_{(sunny ? "Sol" : "Sombra")}{tier}";
            string path = $"{LightsMatDir}/{name}.mat";
            var sh = AssetDatabase.LoadAssetAtPath<Shader>(CrystalShaderPath) ?? Shader.Find(CrystalShaderName);
            if (sh == null || ShaderUtil.ShaderHasError(sh)) { Debug.LogError("[Luzes] shader de cristal com erro/ausente"); return null; }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool create = m == null;
            if (create) m = new Material(sh) { name = name };
            else if (m.shader != sh) m.shader = sh;
            m.enableInstancing = true;
            Color h = hue; h.a = 1f;
            m.SetColor("_BaseColor", new Color(h.r * 0.10f + 0.02f, h.g * 0.10f + 0.025f, h.b * 0.10f + 0.03f, 1f));
            m.SetColor("_DeepColor", new Color(h.r * 0.025f + 0.005f, h.g * 0.025f + 0.008f, h.b * 0.04f + 0.012f, 1f));
            m.SetColor("_CoreColor", Color.Lerp(h, Color.white, 0.2f) * 1.4f);
            Color rim = Color.Lerp(h, Color.white, 0.45f);
            m.SetColor("_RimColor", rim * 1.6f);
            float strength = sunny ? 1.25f : 0.8f;
            m.SetFloat("_EmissionStrength", strength);
            m.SetFloat("_RimStrength", sunny ? 0.9f : 1.0f);
            m.SetFloat("_RimPower", 3.0f);
            m.SetFloat("_Facet", 0.85f);
            m.SetFloat("_FacetVariation", 0.6f);
            m.SetFloat("_HeightRange", 1.4f);
            m.SetFloat("_TipBoost", sunny ? 2.2f : 1.4f);
            m.SetFloat("_Smoothness", 0.92f);
            m.SetFloat("_PulseAmount", 0.22f);
            m.SetFloat("_PulseSpeed", KharDunEnvLight.CrystalPulseSpeed);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            if (create) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            return m;
        }

        private static int UpgradeCrystals(SceneCtx ctx, LightFx lx)
        {
            int count = 0;
            var renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var firstRendererOfProp = new Dictionary<GameObject, Transform>();
            foreach (var r in renderers)
            {
                if (r == null) continue;
                GameObject prop = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject) ?? r.gameObject;
                string key = null;
                foreach (var k in CrystalPropKeys)
                    if (prop.name.StartsWith(k, StringComparison.OrdinalIgnoreCase)) { key = k; break; }
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    if (IsMetalGlowSlot(m) && m.IsKeywordEnabled("_EMISSION"))
                    {
                        m.SetColor("_EmissionColor", Color.black);
                        m.DisableKeyword("_EMISSION");
                        EditorUtility.SetDirty(m);
                        continue;
                    }
                    if (key == "cristal_destino" && m.name.StartsWith("Mat_EnvF1_Glow_", StringComparison.Ordinal) && m.HasProperty("_EmissionColor"))
                    {
                        // cristal do destino: emissão 2,8 estourava em branco chapado (luz poluída) -> 1,5
                        Color e = m.GetColor("_EmissionColor");
                        float mx = Mathf.Max(e.r, Mathf.Max(e.g, e.b));
                        if (mx > 1.5f) { m.SetColor("_EmissionColor", e * (1.5f / mx)); EditorUtility.SetDirty(m); }
                        continue;
                    }
                    if (key == null && !m.name.Contains("CrystalBlue")) continue;
                    if (!IsCrystalSlot(key ?? "", m)) continue;
                    Color hue = new Color(0.30f, 0.85f, 1.00f);
                    if (m.HasProperty("_EmissionColor")) hue = NormalizeHue(m.GetColor("_EmissionColor"), hue);
                    else if (m.HasProperty("_CoreColor")) hue = NormalizeHue(m.GetColor("_CoreColor"), hue);
                    if (hue.b < hue.r) continue; // âmbar/quente: não é o cristal ciano (fica com o material dele)
                    Vector3 p = r.bounds.center;
                    bool sunny = ctx.Kind == Cenario.A && !(ctx.Biome(p.x, p.z).y > 0.6f);
                    int tier = ctx.IsCave ? 2 : 1;
                    var cm = CrystalMaterial(hue, tier, sunny);
                    if (cm == null) continue;
                    if (mats[i] != cm) { mats[i] = cm; changed = true; }
                    count++;
                }
                if (changed) r.sharedMaterials = mats;
                if (key != null && !firstRendererOfProp.ContainsKey(prop)) firstRendererOfProp[prop] = r.transform;
            }

            // glow falso dos cristais: menor e bem mais fraco (o volume agora vem do material)
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (t.name != "EnvF1_FakeGlow" || t.parent == null) continue;
                if (t.parent.Find("Chamas") != null) continue; // glow de fogo é tratado no fogo
                var ps = t.GetComponent<ParticleSystem>();
                if (ps == null) continue;
                var main = ps.main;
                Color c = main.startColor.color;
                float alpha = ctx.Kind == Cenario.A ? 0.06f : 0.11f;
                main.startColor = new Color(c.r, c.g, c.b, alpha);
                float size = main.startSize.constant;
                main.startSize = Mathf.Min(size, ctx.Kind == Cenario.A ? 1.6f : 2.6f);
            }

            // luzes dos cristais da Zona A: frias, mais baixas (acendem a rocha em volta) e pulsando junto com o cristal
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!l.name.StartsWith("Light_ZA_Cristal_", StringComparison.Ordinal)) continue;
                Transform grp = l.transform.parent;
                Transform anchor = null;
                if (grp != null)
                {
                    var mr = grp.GetComponentInChildren<MeshRenderer>();
                    if (mr != null) anchor = mr.transform;
                    l.transform.position = grp.position + Vector3.up * 1.0f;
                }
                l.color = new Color(0.36f, 0.80f, 1.00f);
                l.intensity = 3.4f;
                l.range = 7f;
                l.shadows = LightShadows.None;
                var el = l.GetComponent<KharDunEnvLight>() ?? l.gameObject.AddComponent<KharDunEnvLight>();
                el.LightMode = KharDunEnvLight.Mode.CrystalPulse;
                el.BaseIntensity = l.intensity;
                el.BaseRange = l.range;
                el.PulseAnchor = anchor;
                el.PulseAmount = 0.18f;
            }
            return count;
        }

        // =====================================================================================
        // LUZ POLUÍDA / ORÇAMENTO
        // =====================================================================================
        /// <summary>Valores absolutos (idempotente) por nome de luz: (intensidade, alcance). -1 = não mexe.</summary>
        private static readonly Dictionary<string, Vector2> LightTable = new Dictionary<string, Vector2>
        {
            // A — acampamento da nave: brasa principal larga demais + núcleo âmbar empilhados lavavam o chão
            { "Light_ZA_Nave_Brasa", new Vector2(5.0f, 13f) },
            { "Light_ShipCrackedCore_Amber", new Vector2(2.4f, 9f) },
            { "Light_CaveEntrance_Cyan", new Vector2(3.0f, 14f) },
            // B — caverna dos pilares: tudo era 5/14 igual (luz chapada de todos os lados)
            { "Light_CrystalBridge_EastHead", new Vector2(3.4f, 10f) },
            { "Light_CrystalBridge_WestHead", new Vector2(3.4f, 10f) },
            { "Light_CrystalBridge_Center", new Vector2(4.0f, 11f) },
            { "Light_TabletRunes", new Vector2(2.8f, 8f) },
            { "Light_WestWall_AmbientRim", new Vector2(3.2f, 12f) },
            { "Light_FloatingCrystal_WarmRim", new Vector2(3.2f, 10f) },
            { "Light_FloatingCrystal_Main", new Vector2(5.0f, 13f) },
            { "Light_EntryStairs", new Vector2(4.2f, 12f) },
            { "Light_CavernRing_00", new Vector2(4.2f, 13f) },
            { "Light_CavernRing_01", new Vector2(4.2f, 13f) },
            { "Light_CavernRing_02", new Vector2(4.2f, 13f) },
            { "Light_CavernRing_03", new Vector2(4.2f, 13f) },
            { "Light_CavernRing_04", new Vector2(4.2f, 13f) },
            // C — arena do boss: 6 luzes de 7/18 empilhadas sobre a lava
            { "Light_MagmaRift_Glow", new Vector2(6.0f, 15f) },
            { "Light_MagmaRift_South", new Vector2(5.0f, 12f) },
            { "Light_MagmaRift_North", new Vector2(5.0f, 12f) },
            { "Light_Boss_Colosso_MagmaRim", new Vector2(5.0f, 14f) },
            { "Light_Boss_Colosso_VioletRim", new Vector2(4.2f, 13f) },
            { "Light_Boss_Colosso_Key", new Vector2(6.0f, 15f) },
            // C — Cidade do Koor: o braseiro vira a luz quente principal; o resto recua
            { "Light_KorrShelter", new Vector2(3.5f, 11f) },
            { "Light_CidadeDoKoor_CyanRim", new Vector2(3.0f, 10f) },
            { "Light_CidadeDoKoor_Warm", new Vector2(4.2f, 13f) },
        };

        private static int TuneSceneLights(SceneCtx ctx)
        {
            int tuned = 0;
            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var l in lights)
            {
                if (l == null || l.type == LightType.Directional) continue;
                if (LightTable.TryGetValue(l.name, out var v))
                {
                    l.intensity = v.x;
                    l.range = v.y;
                    if (l.name == "Light_ZA_Nave_Brasa") l.shadows = LightShadows.Soft;
                    var el = l.GetComponent<KharDunEnvLight>();
                    if (el != null) { el.BaseIntensity = l.intensity; el.BaseRange = l.range; }
                    tuned++;
                }
            }
            // luz decorativa colada numa de gameplay (mesmo lugar, mesma cor) = duplicada: desliga a decorativa
            foreach (var a in lights)
            {
                if (a == null || !a.enabled || a.type != LightType.Point || !a.name.StartsWith("Light_Arena_", StringComparison.Ordinal)) continue;
                foreach (var b in lights)
                {
                    if (b == null || b == a || !b.enabled || !b.name.StartsWith("Light_Socket_", StringComparison.Ordinal)) continue;
                    if (Vector3.Distance(a.transform.position, b.transform.position) < 2.0f)
                    {
                        a.enabled = false;
                        tuned++;
                        break;
                    }
                }
            }
            // segurança: nenhuma pontual de cenário com sombra além das escolhidas (fogo importante + brasa da nave)
            int shadowed = 0;
            foreach (var l in lights)
            {
                if (l == null || l.type == LightType.Directional || l.shadows == LightShadows.None) continue;
                shadowed++;
                if (shadowed > 3) { l.shadows = LightShadows.None; tuned++; }
            }
            return tuned;
        }
    }
}
