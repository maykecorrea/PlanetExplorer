using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.EditorTools
{
    // Cristais (emissão de verdade + glow falso) e fogo (fogueira do acampamento e braseiro do Koor).
    public static partial class KharDunPhase1EnvironmentPass
    {
        private sealed class FxMaterials
        {
            private Texture2D _glowTex;
            private Material _glowAdd;
            private Material _fireAdd;
            private Material _emberAdd;
            private Material _smokeAlpha;

            public Texture2D GlowTex
            {
                get { if (_glowTex == null) _glowTex = EnsureGlowTexture(); return _glowTex; }
            }
            public Material GlowAdd
            {
                get { if (_glowAdd == null) _glowAdd = ParticleMat("Mat_EnvF1_FxGlowAdd", Color.white, true); return _glowAdd; }
            }
            public Material FireAdd
            {
                get { if (_fireAdd == null) _fireAdd = ParticleMat("Mat_EnvF1_FxFireAdd", new Color(2.4f, 1.35f, 0.55f, 1f), true); return _fireAdd; }
            }
            public Material EmberAdd
            {
                get { if (_emberAdd == null) _emberAdd = ParticleMat("Mat_EnvF1_FxEmberAdd", new Color(3.0f, 1.4f, 0.4f, 1f), true); return _emberAdd; }
            }
            public Material SmokeAlpha
            {
                get { if (_smokeAlpha == null) _smokeAlpha = ParticleMat("Mat_EnvF1_FxSmoke", new Color(0.20f, 0.18f, 0.16f, 1f), false); return _smokeAlpha; }
            }

            private Material ParticleMat(string name, Color tint, bool additive)
            {
                string path = $"{MatDir}/{name}.mat";
                var fresh = HD2DEnvironmentController.CreateDarkAbyssParticleMaterial(name, GlowTex, tint, additive);
                if (fresh == null) return null;
                var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (existing == null)
                {
                    AssetDatabase.CreateAsset(fresh, path);
                    return fresh;
                }
                existing.shader = fresh.shader;
                existing.CopyPropertiesFromMaterial(fresh);
                existing.shaderKeywords = fresh.shaderKeywords;
                existing.renderQueue = fresh.renderQueue;
                UnityEngine.Object.DestroyImmediate(fresh);
                EditorUtility.SetDirty(existing);
                return existing;
            }

            private static Texture2D EnsureGlowTexture()
            {
                string path = $"{TexDir}/fx_env_soft_glow.png";
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (tex != null) return tex;

                const int size = 128;
                var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
                float half = (size - 1) * 0.5f;
                var px = new Color[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half, dy = (y - half) / half;
                    float r = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float a = Mathf.Pow(1f - r, 2.2f); // núcleo macio, borda 100% transparente
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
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
                    imp.wrapMode = TextureWrapMode.Clamp;
                    imp.mipmapEnabled = true;
                    imp.sRGBTexture = true;
                    imp.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
        }

        private static readonly string[] GlowPropKeys =
            { "prop_crystal_cluster", "prop_crystal_lantern", "prop_crystal_pedestal", "cristal_destino", "prop_cave_mushrooms" };

        private static void ApplyCrystalGlow(SceneCtx ctx, Transform parent, FxMaterials fx)
        {
            var glowRoot = new GameObject("EnvF1_GlowCristais").transform;
            glowRoot.SetParent(parent, false);

            var renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var doneProps = new HashSet<GameObject>();
            int glowCount = 0;
            foreach (var r in renderers)
            {
                if (r == null || IsUnder(r.transform, EnvRootName)) continue;
                GameObject prop = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject);
                if (prop == null) prop = r.gameObject;
                string key = null;
                foreach (var k in GlowPropKeys)
                {
                    if (prop.name.StartsWith(k, StringComparison.OrdinalIgnoreCase)) { key = k; break; }
                }
                if (key == null) continue;

                Vector3 p = r.bounds.center;
                // Faixa de brilho: sob sol forte o cristal só "tem cor"; na sombra/caverna ele ilumina e passa do bloom.
                int tier;
                if (ctx.IsCave) tier = 2;
                else if (p.x >= 92f || ctx.Biome(p.x, p.z).y > 0.35f) tier = 2;
                else if (p.x >= 62f) tier = 1;
                else tier = 0;
                float intensity = tier == 0 ? 1.3f : (tier == 1 ? 2.0f : 2.8f);
                bool mushroom = key == "prop_cave_mushrooms";
                if (mushroom) intensity *= 0.6f;

                var mats = r.sharedMaterials;
                bool changed = false;
                Color hue = new Color(0.30f, 0.90f, 1.00f);
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null) continue;
                    if (src.HasProperty("_EmissionColor")) hue = NormalizeHue(src.GetColor("_EmissionColor"), hue);
                    if (src.name.StartsWith("Mat_EnvF1_", StringComparison.Ordinal)) continue; // já processado
                    mats[i] = GlowVariant(src, tier, hue, intensity);
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;

                if (!mushroom && doneProps.Add(prop))
                {
                    Bounds pb = RendererBounds(prop, out _);
                    float size = Mathf.Clamp(pb.size.y * 1.5f, 1.6f, 6f);
                    float alpha = tier == 0 ? 0.10f : (tier == 1 ? 0.18f : 0.28f);
                    CreateFakeGlow(glowRoot, pb.center + Vector3.up * pb.extents.y * 0.15f, size,
                        new Color(hue.r, hue.g, hue.b, alpha), fx.GlowAdd);
                    glowCount++;
                }
            }
            Debug.Log($"[EnvFase1] Cenário {ctx.Kind}: {glowCount} glows falsos de cristal.");
        }

        private static Color NormalizeHue(Color c, Color fallback)
        {
            float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (m < 0.01f) return fallback;
            return new Color(c.r / m, c.g / m, c.b / m, 1f);
        }

        private static Material GlowVariant(Material src, int tier, Color hue, float intensity)
        {
            string hueKey = $"{Mathf.RoundToInt(hue.r * 9f)}{Mathf.RoundToInt(hue.g * 9f)}{Mathf.RoundToInt(hue.b * 9f)}";
            string name = $"Mat_EnvF1_Glow_{Sanitize(src.name)}_T{tier}_{hueKey}";
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool create = m == null;
            if (create)
            {
                m = new Material(src);
            }
            else
            {
                if (m.shader != src.shader) m.shader = src.shader;
                m.CopyPropertiesFromMaterial(src);
            }
            m.name = name;
            m.enableInstancing = true;
            if (m.HasProperty("_EmissionColor"))
            {
                Texture baseMap = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : null;
                if (baseMap != null && m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", baseMap);
                m.SetColor("_EmissionColor", hue * intensity);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            if (create) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            return m;
        }

        private static string Sanitize(string raw)
        {
            var chars = raw.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (!char.IsLetterOrDigit(chars[i]) && chars[i] != '_' && chars[i] != '-') chars[i] = '_';
            }
            return new string(chars);
        }

        /// <summary>Glow falso: billboard aditivo macio (2 partículas longas em crossfade = brilho constante, respirando).</summary>
        private static void CreateFakeGlow(Transform parent, Vector3 pos, float size, Color color, Material mat)
        {
            var go = new GameObject("EnvF1_FakeGlow");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.duration = 5f;
            main.prewarm = true;
            main.playOnAwake = true;
            main.startLifetime = 10f;
            main.startSpeed = 0f;
            main.startSize = size;
            main.startColor = color;
            main.maxParticles = 3;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0.2f;

            var shape = ps.shape;
            shape.enabled = false;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = mat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
        }

        // ---------------------------------------------------------------------------------
        // FOGO
        // ---------------------------------------------------------------------------------
        private static void BuildFires(SceneCtx ctx, Transform parent, FxMaterials fx)
        {
            if (!UseRealFireInCamps) return;

            if (ctx.Kind == Cenario.A && ctx.HasHearth)
            {
                // Esconde a "fogueira de cristais" antiga no mesmo lugar (o prop continua na cena, só desativado).
                foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (r == null || IsUnder(r.transform, EnvRootName)) continue;
                    GameObject prop = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject);
                    if (prop == null) prop = r.gameObject;
                    if (!prop.name.StartsWith("prop_crystal_cluster", StringComparison.Ordinal)) continue;
                    Vector3 d = prop.transform.position - ctx.HearthSocketPos;
                    d.y = 0f;
                    if (d.magnitude < 0.9f) prop.SetActive(false);
                }
                bool hasHearthLight = GameObject.Find("Light_CampCrystalHearth") != null;
                CreateFire(parent, "EnvF1_Fogueira_Acampamento", ctx.HearthSocketPos, 1f, fx, !hasHearthLight);
            }

            if (ctx.Kind == Cenario.C && ctx.HasBrazier)
                CreateFire(parent, "EnvF1_Braseiro_CidadeDoKoor", ctx.BrazierPos, 0.8f, fx, true);
        }

        private static void CreateFire(Transform parent, string name, Vector3 pos, float scale, FxMaterials fx, bool addLight)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            // Pedras em volta (prop existente, escala pequena).
            var stoneMat = EdgeMaterial("prop_rock_cluster", "Rock", TintRock);
            var tmp = new List<Renderer>();
            var rng = new System.Random(4242);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                Vector3 sp = pos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.75f * scale;
                Vector3 inward = pos - sp;
                inward.y = 0f;
                SpawnEdgeProp("prop_rock_cluster", root.transform, sp, inward.normalized, Vector3.right, 0.32f * scale, false, stoneMat, true, rng, tmp);
            }

            // Chamas.
            var flames = NewParticles(root.transform, "Chamas", pos + Vector3.up * 0.15f, fx.FireAdd);
            {
                var main = flames.main;
                main.loop = true;
                main.duration = 1f;
                main.prewarm = true;
                main.playOnAwake = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.9f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f * scale, 1.2f * scale);
                main.startSize = new ParticleSystem.MinMaxCurve(0.45f * scale, 0.9f * scale);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.gravityModifier = -0.05f;
                main.maxParticles = 48;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = flames.emission;
                em.rateOverTime = 34f;
                var sh = flames.shape;
                sh.enabled = true;
                sh.shapeType = ParticleSystemShapeType.Cone;
                sh.angle = 8f;
                sh.radius = 0.25f * scale;
                sh.rotation = new Vector3(-90f, 0f, 0f);
                var col = flames.colorOverLifetime;
                col.enabled = true;
                var g = new Gradient();
                g.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(1f, 0.85f, 0.45f), 0f), new GradientColorKey(new Color(1f, 0.55f, 0.15f), 0.25f),
                        new GradientColorKey(new Color(0.85f, 0.22f, 0.05f), 0.65f), new GradientColorKey(new Color(0.3f, 0.08f, 0.02f), 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.15f), new GradientAlphaKey(0.5f, 0.6f), new GradientAlphaKey(0f, 1f)
                    });
                col.color = new ParticleSystem.MinMaxGradient(g);
                var sol = flames.sizeOverLifetime;
                sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
            }

            // Brasas subindo.
            var embers = NewParticles(root.transform, "Brasas", pos + Vector3.up * 0.3f, fx.EmberAdd);
            {
                var main = embers.main;
                main.loop = true;
                main.duration = 2f;
                main.prewarm = true;
                main.playOnAwake = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 2.0f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);
                main.maxParticles = 24;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = embers.emission;
                em.rateOverTime = 6f;
                var sh = embers.shape;
                sh.enabled = true;
                sh.shapeType = ParticleSystemShapeType.Cone;
                sh.angle = 18f;
                sh.radius = 0.3f * scale;
                sh.rotation = new Vector3(-90f, 0f, 0f);
                var noise = embers.noise;
                noise.enabled = true;
                noise.strength = 0.6f;
                noise.frequency = 0.8f;
            }

            // Fumaça leve.
            var smoke = NewParticles(root.transform, "Fumaca", pos + Vector3.up * 1.1f * scale, fx.SmokeAlpha);
            {
                var main = smoke.main;
                main.loop = true;
                main.duration = 3f;
                main.prewarm = true;
                main.playOnAwake = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 3.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.8f * scale, 1.6f * scale);
                main.startColor = new Color(0.22f, 0.20f, 0.18f, 0.18f);
                main.maxParticles = 16;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = smoke.emission;
                em.rateOverTime = 4f;
                var sh = smoke.shape;
                sh.enabled = true;
                sh.shapeType = ParticleSystemShapeType.Cone;
                sh.angle = 10f;
                sh.radius = 0.2f;
                sh.rotation = new Vector3(-90f, 0f, 0f);
                var col = smoke.colorOverLifetime;
                col.enabled = true;
                var g = new Gradient();
                g.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
                col.color = new ParticleSystem.MinMaxGradient(g);
            }

            // Glow falso quente em volta da chama.
            CreateFakeGlow(root.transform, pos + Vector3.up * 0.7f * scale, 3.6f * scale, new Color(1f, 0.55f, 0.22f, 0.35f), fx.GlowAdd);

            if (addLight)
            {
                var lg = new GameObject("Light_EnvF1_Fogo");
                lg.transform.SetParent(root.transform, false);
                lg.transform.position = pos + Vector3.up * 1.1f * scale;
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1.0f, 0.58f, 0.26f);
                l.intensity = 3.2f * scale;
                l.range = 9f * scale;
                l.shadows = LightShadows.None;
                var envLight = lg.AddComponent<KharDunEnvLight>();
                envLight.LightMode = KharDunEnvLight.Mode.Fire;
                envLight.BaseIntensity = l.intensity;
                envLight.BaseRange = l.range;
                envLight.Priority = 2.5f;
                envLight.CullDistance = 38f;
            }
        }

        /// <summary>
        /// C (boss/magma): luz quente de "rebote" da lava no chão em volta da fenda + brasas subindo. Estilo arenas do
        /// inferno do Diablo 4: escuro, mas o chão perto da lava lê pela luz laranja rasante.
        /// </summary>
        private static void BuildMagmaBounce(SceneCtx ctx, Transform parent, FxMaterials fx)
        {
            if (ctx.Kind != Cenario.C) return;
            var cells = new Dictionary<Vector2Int, (Vector3 sum, int n)>();
            const float cell = 6f;
            foreach (var mf in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (mf == null || mf.sharedMesh == null || !mf.gameObject.name.Contains("MagmaRift")) continue;
                if (IsUnder(mf.transform, EnvRootName) || !mf.sharedMesh.isReadable) continue;
                var verts = mf.sharedMesh.vertices;
                for (int v = 0; v < verts.Length; v++)
                {
                    Vector3 w = mf.transform.TransformPoint(verts[v]);
                    var key = new Vector2Int(Mathf.FloorToInt(w.x / cell), Mathf.FloorToInt(w.z / cell));
                    cells.TryGetValue(key, out var acc);
                    cells[key] = (acc.sum + w, acc.n + 1);
                }
            }
            if (cells.Count == 0)
            {
                Debug.LogWarning("[EnvFase1] Cenário C: fenda de magma não encontrada (sem rebote de lava).");
                return;
            }

            var picks = new List<(Vector3 pos, int n)>();
            foreach (var kv in cells) picks.Add((kv.Value.sum / kv.Value.n, kv.Value.n));
            picks.Sort((a, b) => b.n.CompareTo(a.n));
            var root = new GameObject("EnvF1_Magma_ReboteQuente");
            root.transform.SetParent(parent, false);
            int made = 0;
            var placed = new List<Vector3>();
            foreach (var pk in picks)
            {
                if (made >= 8) break;
                bool tooClose = false;
                foreach (var q in placed) if ((q - pk.pos).sqrMagnitude < 5f * 5f) { tooClose = true; break; }
                if (tooClose) continue;
                placed.Add(pk.pos);

                var lg = new GameObject($"Light_EnvF1_MagmaBounce_{made}");
                lg.transform.SetParent(root.transform, false);
                lg.transform.position = pk.pos + Vector3.up * 1.1f;
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1.0f, 0.46f, 0.18f);
                l.intensity = 6.0f;
                l.range = 12f;
                l.shadows = LightShadows.None;
                var envLight = lg.AddComponent<KharDunEnvLight>();
                envLight.LightMode = KharDunEnvLight.Mode.Magma;
                envLight.BaseIntensity = l.intensity;
                envLight.BaseRange = l.range;
                envLight.Priority = 1.8f;
                envLight.CullDistance = ctx.LightCullDistance;

                var embers = NewParticles(root.transform, $"Brasas_Magma_{made}", pk.pos + Vector3.up * 0.2f, fx.EmberAdd);
                var main = embers.main;
                main.loop = true;
                main.duration = 3f;
                main.prewarm = true;
                main.playOnAwake = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2.0f, 3.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.3f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.15f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.2f, 1f), new Color(1f, 0.32f, 0.08f, 1f));
                main.maxParticles = 60;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = embers.emission;
                em.rateOverTime = 14f;
                var sh = embers.shape;
                sh.enabled = true;
                sh.shapeType = ParticleSystemShapeType.Box;
                sh.scale = new Vector3(4.5f, 0.2f, 4.5f);
                var noise = embers.noise;
                noise.enabled = true;
                noise.strength = 0.5f;
                noise.frequency = 0.6f;
                made++;
            }
            Debug.Log($"[EnvFase1] Cenário C: {made} luzes de rebote da lava + brasas.");
        }

        private static ParticleSystem NewParticles(Transform parent, string name, Vector3 pos, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = mat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            return ps;
        }
    }
}
