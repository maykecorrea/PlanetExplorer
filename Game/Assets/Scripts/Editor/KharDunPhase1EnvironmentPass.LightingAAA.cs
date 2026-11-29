using System;
using System.Collections.Generic;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// LUZ AAA da Fase 1 — aplicado POR CIMA do passe aprovado feat/light-sources-pass (fogo flipbook, cristais
    /// facetados, braseiro do Koor, orçamento por área). Não refaz fogo nem cristal: só acrescenta o que falta.
    /// - Cavernas B/C: lanternas de mina (poste + gaiola + chama + luz âmbar) nos pontos de luz quente "sem fonte"
    ///   e ao longo das paredes; luzes coloridas sem fonte ficam fracas; ar mais escuro (poças de luz).
    /// - Boss (C): lava com crosta/rachaduras (PD_KharDunMagma), no máximo 4 luzes de rebote.
    /// - Pós por zona: <see cref="KharDunLightingDirector"/> (Bloom + ACES). Zona A dia permanece como aprovada.
    /// - Orçamento de sombra: marca os fogos existentes com AllowShadows (1 sombra por vez em runtime).
    /// Idempotente. Texturas: nenhuma nova. Nada de IA.
    /// </summary>
    public static partial class KharDunPhase1EnvironmentPass
    {
        public const string LightingRootName = "08_LuzAAA";
        public const string LightingMatDir = "Assets/Resources/Materials/KharDun/LuzAAA";
        public const string MagmaShaderPath = "Assets/Resources/Shaders/Environment/PD_KharDunMagma.shader";
        public const string MagmaShaderName = "PlanetDiscover/KharDun/Magma";
        private const string SparksName = "Faiscas_LuzAAA";

        private sealed class LightingReport
        {
            public int Fires, FireLights, Crystals, CrystalMats, CrystalLights, Glows, Lanterns, Anchored, Tamed, MagmaRenderers, MagmaLightsOff;
            public override string ToString() =>
                $"fogos {Fires} (luzes {FireLights}), cristais {Crystals} renderers/{CrystalMats} materiais/{CrystalLights} luzes, " +
                $"glows {Glows}, lanternas {Lanterns} ({Anchored} ancoradas), luzes sem fonte domadas {Tamed}, " +
                $"lava {MagmaRenderers} renderers, rebotes desligados {MagmaLightsOff}";
        }

        /// <summary>Aplica a Luz AAA na cena aberta (chamado pelos menus/batch e no fim dos passes de ambiente).</summary>
        public static void ApplyLightingAAA(Cenario c)
        {
            EnsureFolder(MatDir);
            EnsureFolder(TexDir);
            EnsureFolder(LightingMatDir);

            var old = GameObject.Find(LightingRootName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            var root = new GameObject(LightingRootName);

            var ctx = SceneCtx.Create(c);
            var fx = new FxMaterials();
            var rep = new LightingReport();

            // Fogo e cristais já vêm de feat/light-sources-pass (aprovados). Não refazer.
            MarkFireShadowBudgets();
            if (ctx.IsCave)
            {
                var anchors = TameSourcelessLights(ctx, rep);
                BuildCaveLanterns(ctx, root.transform, fx, anchors, rep);
                DarkenCaveAir(ctx);
            }
            if (c == Cenario.C) UpgradeMagma(rep);

            EnsurePostComponents();
            var director = root.AddComponent<KharDunLightingDirector>();
            director.AxisDirection = Vector3.right;
            director.Keys = KharDunLightingProfile.PostKeysFor(ToProfileScene(c));
            director.ApplyAt(ctx.DefaultFocus);

            var active = EditorSceneManager.GetActiveScene();
            if (active.IsValid()) EditorSceneManager.MarkSceneDirty(active);
            Debug.Log($"[LuzAAA] Cenário {c}: {rep}");
        }

        /// <summary>Gancho dos passes de ambiente: nunca derruba o passe que chamou.</summary>
        private static void TryApplyLightingAAA(Cenario c)
        {
            try { ApplyLightingAAA(c); }
            catch (Exception e) { Debug.LogError($"[LuzAAA] Falha no Cenário {c} (o resto do ambiente foi aplicado): {e}"); }
        }

        private static KharDunLightingProfile.Scene ToProfileScene(Cenario c) =>
            c == Cenario.A ? KharDunLightingProfile.Scene.A : (c == Cenario.B ? KharDunLightingProfile.Scene.B : KharDunLightingProfile.Scene.C);

        private static void ApplyPreset(Light l, KharDunLightingProfile.LightPreset p, float scale, float cullDistance)
        {
            l.type = LightType.Point;
            l.color = p.Color;
            l.intensity = p.Intensity * scale;
            l.range = p.Range * Mathf.Sqrt(Mathf.Max(0.05f, scale));
            l.shadows = LightShadows.None; // o orçamento liga a sombra em runtime (só na fonte mais perto)
            l.shadowStrength = 0.85f;
            l.shadowBias = 0.05f;
            l.shadowNormalBias = 0.4f;
            l.shadowNearPlane = 0.2f;
            l.renderMode = LightRenderMode.Auto;
            var el = l.GetComponent<KharDunEnvLight>();
            if (el == null) el = l.gameObject.AddComponent<KharDunEnvLight>();
            el.LightMode = p.Mode;
            el.BaseIntensity = l.intensity;
            el.BaseRange = l.range;
            el.Priority = p.Priority;
            el.AllowShadows = p.AllowShadows;
            el.ShadowDistance = p.ShadowDistance;
            el.CullDistance = cullDistance;
            EditorUtility.SetDirty(l);
            EditorUtility.SetDirty(el);
        }

        /// <summary>
        /// Não mexe em intensidade/cor/alcance do fogo aprovado: só habilita o orçamento de 1 sombra por vez.
        /// </summary>
        private static void MarkFireShadowBudgets()
        {
            foreach (var el in UnityEngine.Object.FindObjectsByType<KharDunEnvLight>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (el == null || el.LightMode != KharDunEnvLight.Mode.Fire) continue;
                el.AllowShadows = true;
                el.ShadowDistance = el.name.IndexOf("Nave_Brasa", System.StringComparison.Ordinal) >= 0
                    ? 30f
                    : KharDunLightingProfile.DefaultShadowDistance;
                EditorUtility.SetDirty(el);
            }
        }

        // =====================================================================================
#if false // fogo/cristal do lighting-aaa original: não compilar (base aprovada é light-sources-pass)
        // FOGO
        // =====================================================================================
        private static void UpgradeFires(SceneCtx ctx, FxMaterials fx, LightingReport rep)
        {
            var roots = new HashSet<Transform>();
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (ps == null || ps.name != "Chamas" || ps.transform.parent == null) continue;
                if (IsUnder(ps.transform, LightingRootName)) continue;
                roots.Add(ps.transform.parent);
            }

            foreach (var fireRoot in roots)
            {
                var flames = fireRoot.Find("Chamas").GetComponent<ParticleSystem>();
                // escala do CreateFire: startSize máx = 0,9 × escala
                float scale = Mathf.Clamp(flames.main.startSize.constantMax / 0.9f, 0.3f, 2f);
                Vector3 pos = fireRoot.position;

                // Faíscas (estalos com rajadas), recriadas a cada execução.
                var oldSparks = fireRoot.Find(SparksName);
                if (oldSparks != null) UnityEngine.Object.DestroyImmediate(oldSparks.gameObject);
                BuildFireSparks(fireRoot, pos + Vector3.up * 0.35f * scale, scale, fx);

                // Glow falso: menor e mais fraco (antes 0,35 de alfa somava no bloom e "estourava" a chama).
                foreach (Transform ch in fireRoot)
                {
                    if (ch.name != "EnvF1_FakeGlow") continue;
                    var g = ch.GetComponent<ParticleSystem>();
                    if (g == null) continue;
                    var main = g.main;
                    var col = main.startColor.color;
                    col.a = Mathf.Min(col.a, 0.20f);
                    main.startColor = col;
                    main.startSize = Mathf.Min(main.startSize.constant, 3.0f * scale);
                    rep.Glows++;
                }

                // Luz da fogueira (se tiver): preset Campfire na escala do fogo, com sombra pelo orçamento.
                var lightTr = fireRoot.Find("Light_EnvF1_Fogo");
                if (lightTr != null)
                {
                    var l = lightTr.GetComponent<Light>();
                    if (l != null) { ApplyPreset(l, KharDunLightingProfile.Campfire, scale, ctx.LightCullDistance + 4f); rep.FireLights++; }
                }
                rep.Fires++;
            }

            // Fogueira de cristais antiga virou fogo: a luz dela fica com o preset do fogo.
            var hearth = GameObject.Find("Light_CampCrystalHearth");
            if (hearth != null && UseRealFireInCamps)
            {
                var l = hearth.GetComponent<Light>();
                if (l != null) { ApplyPreset(l, KharDunLightingProfile.Campfire, 1f, ctx.LightCullDistance + 4f); rep.FireLights++; }
            }

            // Brasa principal da nave (Zona A aprovada): mantém cor/força/alcance, só entra no orçamento de sombra.
            var brasa = GameObject.Find("Light_ZA_Nave_Brasa");
            if (brasa != null)
            {
                var l = brasa.GetComponent<Light>();
                var el = brasa.GetComponent<KharDunEnvLight>();
                if (l != null && el != null)
                {
                    l.shadows = LightShadows.None;
                    el.LightMode = KharDunEnvLight.Mode.Fire;
                    el.AllowShadows = true;
                    el.ShadowDistance = 30f;
                    EditorUtility.SetDirty(l);
                    EditorUtility.SetDirty(el);
                    rep.FireLights++;
                }
            }
        }

        private static void BuildFireSparks(Transform parent, Vector3 pos, float scale, FxMaterials fx)
        {
            var sparks = NewParticles(parent, SparksName, pos, fx.EmberAdd);
            var main = sparks.main;
            main.loop = true;
            main.duration = 1.3f;
            main.prewarm = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f * scale, 3.2f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.045f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.86f, 0.55f, 1f), new Color(1f, 0.5f, 0.15f, 1f));
            main.gravityModifier = 0.55f;
            main.maxParticles = 40;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = sparks.emission;
            em.rateOverTime = 3f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 4, 9, 0, 1.3f) { probability = 0.6f } });
            var sh = sparks.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 25f;
            sh.radius = 0.2f * scale;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            var noise = sparks.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 1.2f;
            var col = sparks.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.45f, 0.12f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var psr = sparks.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.05f;
            psr.lengthScale = 1.6f;
        }

        // =====================================================================================
        // CRISTAIS
        // =====================================================================================
        private static Shader LoadCustomShader(string path, string name)
        {
            var sh = AssetDatabase.LoadAssetAtPath<Shader>(path);
            if (sh == null) sh = Shader.Find(name);
            if (sh == null) { Debug.LogError("[LuzAAA] shader não encontrado: " + path); return null; }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            sh = AssetDatabase.LoadAssetAtPath<Shader>(path) ?? Shader.Find(name);
            if (sh == null) { Debug.LogError("[LuzAAA] shader não encontrado após reimport: " + path); return null; }
            if (ShaderUtil.ShaderHasError(sh))
            {
                Debug.LogError("[LuzAAA] shader com erro de compilação (mantém o material antigo): " + path);
                return null;
            }
            // Shader.FindPass não existe nesta versão; Material.FindPass sim.
            // isSupported fica true se só o Fallback Lit sobreviveu — isso pintou a placa amarela na fenda.
            var probe = new Material(sh);
            int forward = probe.FindPass("ForwardLit");
            int passes = probe.passCount;
            UnityEngine.Object.DestroyImmediate(probe);
            if (forward < 0)
            {
                Debug.LogError("[LuzAAA] shader sem passe ForwardLit neste renderer (mantém o material antigo): " + path + " passes=" + passes);
                return null;
            }
            return sh;
        }

        private static bool IsCrystalMaterialName(string n)
        {
            if (string.IsNullOrEmpty(n)) return false;
            return n == "Mat_ZoneA_CrystalBlue"
                   || n.StartsWith("Mat_LuzAAA_Cristal_", StringComparison.Ordinal)
                   || n.StartsWith("Mat_EnvF1_Glow_Prop_prop_crystal_cluster", StringComparison.Ordinal)
                   || n.StartsWith("Mat_EnvF1_Glow_Prop_prop_crystal_pedestal", StringComparison.Ordinal)
                   || n.StartsWith("Prop_prop_crystal_cluster_em", StringComparison.Ordinal)
                   || n.StartsWith("Prop_prop_crystal_pedestal_em", StringComparison.Ordinal);
        }

        private static void UpgradeCrystals(SceneCtx ctx, LightingReport rep)
        {
            var shader = LoadCustomShader(CrystalShaderPath, CrystalShaderName);
            var cache = new Dictionary<string, Material>();
            if (shader != null)
            {
                foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (r == null || IsUnder(r.transform, LightingRootName)) continue;
                    var mats = r.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var src = mats[i];
                        if (src == null || !IsCrystalMaterialName(src.name)) continue;
                        var mf = r.GetComponent<MeshFilter>();
                        Mesh mesh = mf != null ? mf.sharedMesh : null;
                        int tier = CrystalTier(ctx, r.bounds.center);
                        mats[i] = CrystalMaterial(src, shader, mesh, tier, cache);
                        changed = true;
                    }
                    if (!changed) continue;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = ShadowCastingMode.On;
                    EditorUtility.SetDirty(r);
                    rep.Crystals++;
                }
            }
            rep.CrystalMats = cache.Count;

            // Glow falso dos cristais (não os do fogo): pequeno e fraco. O cristal brilha pela emissão do shader.
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (ps == null || ps.name != "EnvF1_FakeGlow") continue;
                var parent = ps.transform.parent;
                if (parent != null && parent.Find("Chamas") != null) continue; // glow de fogo (tratado no fogo)
                if (IsUnder(ps.transform, LightingRootName)) continue;
                var main = ps.main;
                var col = main.startColor.color;
                float hueMax = Mathf.Max(col.r, Mathf.Max(col.g, col.b));
                bool cold = col.b >= col.r; // cristal ciano/azul
                if (!cold || hueMax <= 0f) continue;
                col.a = Mathf.Min(col.a, ctx.IsCave ? 0.16f : 0.12f);
                main.startColor = col;
                main.startSize = Mathf.Min(main.startSize.constant, 1.8f);
                rep.Glows++;
            }

            // Luzes dos cristais da Zona A (Valerius/entrada) e das arenas: frias e pequenas.
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l == null || l.type != LightType.Point) continue;
                string n = l.name;
                if (n.StartsWith("Light_ZA_Cristal_", StringComparison.Ordinal) || n.StartsWith("Light_Arena_", StringComparison.Ordinal))
                {
                    ApplyPreset(l, KharDunLightingProfile.Crystal, 1f, ctx.LightCullDistance);
                    rep.CrystalLights++;
                }
            }
        }

        /// <summary>0 = sob sol forte, 1 = sombra/entrada da caverna, 2 = caverna.</summary>
        private static int CrystalTier(SceneCtx ctx, Vector3 p)
        {
            if (ctx.IsCave) return 2;
            Vector2 d = new Vector2(p.x - ctx.ArchPos.x, p.z - ctx.ArchPos.z);
            return d.magnitude < 48f ? 1 : 0;
        }

        private static Material CrystalMaterial(Material src, Shader shader, Mesh mesh, int tier, Dictionary<string, Material> cache)
        {
            Color hue = new Color(0.20f, 0.78f, 1.0f);
            if (src.HasProperty("_CoreColor")) hue = NormalizeHue(src.GetColor("_CoreColor"), hue);
            else if (src.HasProperty("_EmissionColor")) hue = NormalizeHue(src.GetColor("_EmissionColor"), hue);
            string hueKey = $"{Mathf.RoundToInt(hue.r * 9f)}{Mathf.RoundToInt(hue.g * 9f)}{Mathf.RoundToInt(hue.b * 9f)}";
            string meshKey = mesh != null ? Sanitize(mesh.name) : "sem_malha";
            string name = $"Mat_LuzAAA_Cristal_{meshKey}_{hueKey}_T{tier}";
            if (cache.TryGetValue(name, out var cached)) return cached;

            string path = $"{LightingMatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool create = m == null;
            if (create) m = new Material(shader) { name = name };
            else if (m.shader != shader) m.shader = shader;
            m.enableInstancing = true;

            // Textura do próprio prop (se tiver); senão branco/flat.
            Texture baseMap = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : null;
            Texture bump = src.HasProperty("_BumpMap") ? src.GetTexture("_BumpMap") : null;
            if (src == m) { baseMap = m.GetTexture("_BaseMap"); bump = m.GetTexture("_BumpMap"); }
            m.SetTexture("_BaseMap", baseMap);
            m.SetTexture("_BumpMap", bump);
            if (baseMap != null && src.HasProperty("_BaseMap"))
            {
                m.SetTextureScale("_BaseMap", src.GetTextureScale("_BaseMap"));
                m.SetTextureOffset("_BaseMap", src.GetTextureOffset("_BaseMap"));
            }

            // Corpo escuro com um toque da cor; brilho interno sobe por faixa (sol < sombra < caverna).
            float core = tier == 0 ? 0.90f : (tier == 1 ? 1.15f : 1.35f);
            float rim = tier == 0 ? 1.20f : (tier == 1 ? 1.50f : 1.70f);
            m.SetColor("_BaseColor", new Color(0.03f + hue.r * 0.05f, 0.06f + hue.g * 0.16f, 0.08f + hue.b * 0.20f, 1f));
            m.SetFloat("_BumpScale", 0.6f);
            m.SetFloat("_Smoothness", 0.88f);
            m.SetFloat("_Metallic", 0.0f);
            m.SetFloat("_Facet", 0.7f);
            m.SetColor("_CoreColor", hue);
            m.SetFloat("_CoreIntensity", core);
            m.SetFloat("_CoreBase", 0.22f);
            m.SetColor("_RimColor", Color.Lerp(hue, Color.white, 0.25f));
            m.SetFloat("_RimIntensity", rim);
            m.SetFloat("_RimPower", 3.0f);
            m.SetFloat("_FacetVariation", 0.45f);
            m.SetFloat("_PulseAmp", 0.08f);
            m.SetFloat("_PulseSpeed", 1.25f);
            Bounds mb = mesh != null ? mesh.bounds : new Bounds(Vector3.up * 0.5f, Vector3.one);
            m.SetVector("_ObjHeightRange", new Vector4(mb.min.y, Mathf.Max(mb.max.y, mb.min.y + 0.01f), 0f, 0f));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

            if (create) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            cache[name] = m;
            return m;
        }

        // =====================================================================================
        // CAVERNAS: luzes coloridas sem fonte (luz poluída) + lanternas
        // =====================================================================================
#endif

        private static Shader LoadCustomShader(string path, string name)
        {
            var sh = AssetDatabase.LoadAssetAtPath<Shader>(path);
            if (sh == null) sh = Shader.Find(name);
            if (sh == null) { Debug.LogError("[LuzAAA] shader não encontrado: " + path); return null; }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            sh = AssetDatabase.LoadAssetAtPath<Shader>(path) ?? Shader.Find(name);
            if (sh == null) { Debug.LogError("[LuzAAA] shader não encontrado após reimport: " + path); return null; }
            if (ShaderUtil.ShaderHasError(sh))
            {
                Debug.LogError("[LuzAAA] shader com erro de compilação (mantém o material antigo): " + path);
                return null;
            }
            // Shader.FindPass não existe nesta versão; Material.FindPass sim.
            // isSupported fica true se só o Fallback Lit sobreviveu — isso pintou a placa amarela na fenda.
            var probe = new Material(sh);
            int forward = probe.FindPass("ForwardLit");
            int passes = probe.passCount;
            UnityEngine.Object.DestroyImmediate(probe);
            if (forward < 0)
            {
                Debug.LogError("[LuzAAA] shader sem passe ForwardLit neste renderer (mantém o material antigo): " + path + " passes=" + passes);
                return null;
            }
            return sh;
        }

        private static bool IsWarm(Color c) => c.r > c.b + 0.15f;

        private static Color Desaturate(Color c, float amount)
        {
            float lum = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
            return Color.Lerp(c, new Color(lum, lum, lum, c.a), amount);
        }

        /// <summary>Devolve as luzes quentes "sem fonte" que vão virar lanternas (âncoras).</summary>
        private static List<Light> TameSourcelessLights(SceneCtx ctx, LightingReport rep)
        {
            var anchors = new List<Light>();
            var crystalRenderers = new List<Renderer>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (r == null || r.sharedMaterial == null) continue;
                string mn = r.sharedMaterial.name;
                var sh = r.sharedMaterial.shader;
                if (mn.StartsWith("Mat_LS_Crystal_", StringComparison.Ordinal)
                    || (sh != null && sh.name == "PlanetDiscover/KharDun/CrystalFaceted"))
                    crystalRenderers.Add(r);
            }

            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l == null || l.type != LightType.Point || IsUnder(l.transform, LightingRootName)) continue;
                string n = l.name;
                bool ring = n.StartsWith("Light_CavernRing_", StringComparison.Ordinal);
                bool loop = n.StartsWith("Light_Loop_", StringComparison.Ordinal);
                if (ring || loop || n == "Light_EntryStairs")
                {
                    if (IsWarm(l.color)) { anchors.Add(l); continue; }
                    // Ciano: vira a luz pequena do cristal mais próximo (fonte visível) ou só fica fraca.
                    Renderer best = null;
                    float bestD = 6f;
                    foreach (var cr in crystalRenderers)
                    {
                        Vector3 d = cr.bounds.center - l.transform.position;
                        d.y = 0f;
                        if (d.magnitude < bestD) { bestD = d.magnitude; best = cr; }
                    }
                    // Não aplica o preset de cristal: as luzes dos cristais facetados já estão aprovadas.
                    // Só enfraquece o fill ciano sem fonte (e encosta no cristal mais perto, se houver).
                    if (best != null) l.transform.position = best.bounds.center + Vector3.up * (best.bounds.extents.y + 0.6f);
                    l.intensity = Mathf.Min(l.intensity, 1.0f);
                    l.range = Mathf.Min(l.range, 5.5f);
                    l.shadows = LightShadows.None;
                    var elc = l.GetComponent<KharDunEnvLight>();
                    if (elc != null) { elc.BaseIntensity = l.intensity; elc.BaseRange = l.range; EditorUtility.SetDirty(elc); }
                    EditorUtility.SetDirty(l);
                    rep.Tamed++;
                    continue;
                }
                if (n == "Light_WestWall_AmbientRim" || n == "Light_CidadeDoKoor_CyanRim" || n == "Light_Boss_Colosso_VioletRim")
                {
                    float capI = n == "Light_Boss_Colosso_VioletRim" ? 2.0f : (n == "Light_WestWall_AmbientRim" ? 1.2f : 1.6f);
                    float capR = n == "Light_Boss_Colosso_VioletRim" ? 12f : (n == "Light_WestWall_AmbientRim" ? 8f : 6f);
                    l.color = Desaturate(l.color, 0.4f);
                    l.intensity = Mathf.Min(l.intensity, capI);
                    l.range = Mathf.Min(l.range, capR);
                    l.shadows = LightShadows.None;
                    var el = l.GetComponent<KharDunEnvLight>();
                    if (el != null) { el.BaseIntensity = l.intensity; el.BaseRange = l.range; EditorUtility.SetDirty(el); }
                    EditorUtility.SetDirty(l);
                    rep.Tamed++;
                }
            }
            anchors.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return anchors;
        }

        private struct LanternSpot
        {
            public Vector3 Pos;     // pé do poste (no chão)
            public Vector3 Outward; // do muro para o andável (para onde o braço aponta)
        }

        /// <summary>Tiles andáveis encostados no muro (pelo menos 1 vizinho 4-dir bloqueado ou fora do grid).</summary>
        private static List<LanternSpot> LanternCandidates(SceneCtx ctx)
        {
            var list = new List<LanternSpot>();
            var dirs = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
            for (int y = 0; y < ctx.Height; y++)
            for (int x = 0; x < ctx.Width; x++)
            {
                if (!ctx.Walkable(x, y)) continue;
                Vector3 wall = Vector3.zero;
                foreach (var d in dirs)
                {
                    int nx = x + d.x, ny = y + d.y;
                    bool blocked = nx < 0 || ny < 0 || nx >= ctx.Width || ny >= ctx.Height || !ctx.Walkable(nx, ny);
                    // grid y cresce para -Z no mundo
                    if (blocked) wall += new Vector3(d.x, 0f, -d.y);
                }
                if (wall.sqrMagnitude < 0.5f) continue;
                wall.Normalize();
                Vector3 c = ctx.WorldPos(x, y);
                list.Add(new LanternSpot { Pos = c + wall * (0.38f * ctx.Ts), Outward = -wall });
            }
            return list;
        }

        private static void BuildCaveLanterns(SceneCtx ctx, Transform parent, FxMaterials fx, List<Light> anchors, LightingReport rep)
        {
            var root = new GameObject("LuzAAA_Lanternas").transform;
            root.SetParent(parent, false);
            var cands = LanternCandidates(ctx);
            if (cands.Count == 0) { Debug.LogWarning($"[LuzAAA] Cenário {ctx.Kind}: sem tiles encostados no muro para lanternas."); return; }

            // Zonas proibidas: arena do boss (a luz lá é a lava) e em cima de baú/checkpoint/portal.
            var avoid = new List<(Vector3 p, float r)>();
            var boss = GameObject.Find("Light_MagmaRift_Glow");
            if (boss != null) avoid.Add((boss.transform.position, 16f));
            // Fontes quentes que já existem: lanterna não encosta nelas.
            var warmSources = new List<Vector3>();
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (l == null || l.type != LightType.Point) continue;
                string n = l.name;
                if (n.StartsWith("Light_Socket_", StringComparison.Ordinal) || n.IndexOf("Portal", StringComparison.OrdinalIgnoreCase) >= 0)
                    avoid.Add((l.transform.position, 3.2f));
                var el = l.GetComponent<KharDunEnvLight>();
                bool fire = el != null && (el.LightMode == KharDunEnvLight.Mode.Fire || el.LightMode == KharDunEnvLight.Mode.Torch);
                if (!anchors.Contains(l) && (fire || n.IndexOf("Warm", StringComparison.Ordinal) >= 0 || n.IndexOf("Shelter", StringComparison.Ordinal) >= 0))
                    warmSources.Add(l.transform.position);
            }

            bool Allowed(Vector3 p)
            {
                foreach (var a in avoid)
                {
                    Vector3 d = p - a.p; d.y = 0f;
                    if (d.magnitude < a.r) return false;
                }
                return true;
            }

            int max = ctx.Kind == Cenario.B ? KharDunLightingProfile.MaxLanternsB : KharDunLightingProfile.MaxLanternsC;
            var placed = new List<Vector3>();
            int made = 0;

            // 1) âncoras: a luz quente que estava "no ar" ganha a lanterna dela no muro mais perto.
            foreach (var a in anchors)
            {
                if (made >= max) break;
                Vector3 ap = a.transform.position;
                int best = -1;
                float bestD = 7f;
                for (int i = 0; i < cands.Count; i++)
                {
                    if (!Allowed(cands[i].Pos)) continue;
                    Vector3 d = cands[i].Pos - ap; d.y = 0f;
                    float dm = d.magnitude;
                    if (dm < bestD) { bestD = dm; best = i; }
                }
                if (best < 0)
                {
                    // sem muro perto: a luz fica onde está, só vira tocha (fonte quente fraca)
                    ApplyPreset(a, KharDunLightingProfile.CaveLantern, 0.85f, ctx.LightCullDistance);
                    rep.Tamed++;
                    continue;
                }
                var spot = cands[best];
                CreateLantern(root, $"LuzAAA_Lanterna_{made:00}", spot, fx, a, ctx);
                placed.Add(spot.Pos);
                made++;
                rep.Anchored++;
            }

            // 2) preenchimento: ponto mais longe de tudo que já ilumina (poças espaçadas, breu entre elas).
            while (made < max)
            {
                int best = -1;
                float bestScore = KharDunLightingProfile.LanternSpacing;
                for (int i = 0; i < cands.Count; i++)
                {
                    Vector3 p = cands[i].Pos;
                    if (!Allowed(p)) continue;
                    float dmin = float.MaxValue;
                    foreach (var q in placed) { Vector3 d = p - q; d.y = 0f; dmin = Mathf.Min(dmin, d.magnitude); }
                    foreach (var q in warmSources) { Vector3 d = p - q; d.y = 0f; dmin = Mathf.Min(dmin, d.magnitude); }
                    if (dmin >= bestScore + 0.001f) { bestScore = dmin; best = i; }
                }
                if (best < 0) break;
                var spot = cands[best];
                CreateLantern(root, $"LuzAAA_Lanterna_{made:00}", spot, fx, null, ctx);
                placed.Add(spot.Pos);
                made++;
            }
            rep.Lanterns = made;
        }

        private static Material LuzMaterial(string name, Action<Material> cfg)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            string path = $"{LightingMatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool create = m == null;
            if (create) m = new Material(lit) { name = name };
            else if (m.shader != lit) m.shader = lit;
            m.enableInstancing = true;
            cfg(m);
            if (create) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            return m;
        }

        private static Material _lanternIron, _lanternGlass;

        private static GameObject LanternPart(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, bool castShadow)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = localScale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
            return go;
        }

        /// <summary>Lanterna de mina: poste de ferro + braço + gaiola com vidro âmbar aceso + chaminha + luz Torch.</summary>
        private static void CreateLantern(Transform parent, string name, LanternSpot spot, FxMaterials fx, Light anchor, SceneCtx ctx)
        {
            _lanternIron = LuzMaterial("Mat_LuzAAA_LanternaFerro", m =>
            {
                m.SetColor("_BaseColor", KharDunLightingProfile.Hex(0x2E2925));
                m.SetFloat("_Metallic", 0.75f);
                m.SetFloat("_Smoothness", 0.38f);
            });
            _lanternGlass = LuzMaterial("Mat_LuzAAA_LanternaVidro", m =>
            {
                m.SetColor("_BaseColor", KharDunLightingProfile.Hex(0xFFD9A8));
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Smoothness", 0.7f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", KharDunLightingProfile.Hex(0xFFB36B) * 2.2f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            });

            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            Vector3 fwd = spot.Outward.sqrMagnitude > 0.01f ? spot.Outward.normalized : Vector3.forward;
            root.SetPositionAndRotation(spot.Pos, Quaternion.LookRotation(fwd, Vector3.up));

            const float arm = 0.5f;
            const float coreY = 2.06f;
            LanternPart(PrimitiveType.Cylinder, "Poste", root, new Vector3(0f, 1.2f, 0f), new Vector3(0.09f, 1.2f, 0.09f), _lanternIron, true);
            LanternPart(PrimitiveType.Cube, "Braco", root, new Vector3(0f, 2.3f, arm * 0.5f), new Vector3(0.06f, 0.06f, arm + 0.06f), _lanternIron, true);
            LanternPart(PrimitiveType.Cube, "Tampa", root, new Vector3(0f, 2.24f, arm), new Vector3(0.28f, 0.05f, 0.28f), _lanternIron, false);
            LanternPart(PrimitiveType.Cube, "Fundo", root, new Vector3(0f, 1.88f, arm), new Vector3(0.26f, 0.04f, 0.26f), _lanternIron, false);
            for (int i = 0; i < 4; i++)
            {
                float sx = (i & 1) == 0 ? -0.11f : 0.11f;
                float sz = (i & 2) == 0 ? -0.11f : 0.11f;
                LanternPart(PrimitiveType.Cube, $"Barra_{i}", root, new Vector3(sx, coreY, arm + sz), new Vector3(0.025f, 0.34f, 0.025f), _lanternIron, true);
            }
            LanternPart(PrimitiveType.Sphere, "Vidro", root, new Vector3(0f, coreY, arm), new Vector3(0.16f, 0.22f, 0.16f), _lanternGlass, false);
            foreach (Transform ch in root)
                if (ch.name != "Vidro") GameObjectUtility.SetStaticEditorFlags(ch.gameObject, StaticEditorFlags.BatchingStatic);

            Vector3 core = root.TransformPoint(new Vector3(0f, coreY, arm));

            // Chaminha dentro do vidro (lê o "fogo" mesmo de longe).
            var flame = NewParticles(root, "Chama", core + Vector3.down * 0.04f, fx.FireAdd);
            {
                var main = flame.main;
                main.loop = true; main.duration = 1f; main.prewarm = true; main.playOnAwake = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.18f);
                main.maxParticles = 12;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                var em = flame.emission; em.rateOverTime = 14f;
                var sh = flame.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 5f; sh.radius = 0.03f;
                sh.rotation = new Vector3(-90f, 0f, 0f);
                var col = flame.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(
                    new[] { new GradientColorKey(new Color(1f, 0.85f, 0.45f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.12f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.2f), new GradientAlphaKey(0f, 1f) });
                col.color = new ParticleSystem.MinMaxGradient(g);
            }
            CreateFakeGlow(root, core, 1.1f, new Color(1f, 0.62f, 0.30f, 0.16f), fx.GlowAdd);

            Light l = anchor;
            if (l == null)
            {
                var lg = new GameObject("Light_LuzAAA_Lanterna");
                lg.transform.SetParent(root, false);
                l = lg.AddComponent<Light>();
            }
            l.transform.position = core + fwd * 0.12f; // um pouco à frente do vidro: o poste não faz sombra no andável
            ApplyPreset(l, KharDunLightingProfile.CaveLantern, 1f, ctx.LightCullDistance);
        }

        /// <summary>B/C: com lanternas acesas o ar volta a ser escuro (o ganho de legibilidade era para caverna sem fonte).</summary>
        private static void DarkenCaveAir(SceneCtx ctx)
        {
            var atmo = UnityEngine.Object.FindFirstObjectByType<KharDunZoneAtmosphere>();
            if (atmo == null) return;
            var keys = ctx.AtmosphereKeys(); // sempre a partir da fonte (idempotente)
            for (int i = 0; i < keys.Length; i++) keys[i] = KharDunLightingProfile.LanternLitCaveKey(keys[i]);
            atmo.Keys = keys;
            atmo.ApplyAt(ctx.DefaultFocus);
            EditorUtility.SetDirty(atmo);
        }

        // =====================================================================================
        // LAVA (boss C)
        // =====================================================================================
        private static void UpgradeMagma(LightingReport rep)
        {
            var shader = LoadCustomShader(MagmaShaderPath, MagmaShaderName);
            if (shader != null)
            {
                Material magma = null;
                foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (r == null) continue;
                    var mats = r.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var src = mats[i];
                        if (src == null || src.name != "Mat_Em_MagmaRiftLava") continue;
                        if (magma == null) magma = MagmaMaterial(src, shader);
                        mats[i] = magma;
                        changed = true;
                    }
                    if (!changed) continue;
                    r.sharedMaterials = mats;
                    EditorUtility.SetDirty(r);
                    rep.MagmaRenderers++;
                }
            }

            // Rebote: no máximo N luzes (as primeiras pelo nome = as maiores fatias da fenda).
            var bounce = new List<Light>();
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (l != null && l.name.StartsWith("Light_EnvF1_MagmaBounce_", StringComparison.Ordinal)) bounce.Add(l);
            bounce.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            for (int i = 0; i < bounce.Count; i++)
            {
                var l = bounce[i];
                bool keep = i < KharDunLightingProfile.MaxMagmaBounceLights;
                if (keep)
                {
                    l.gameObject.SetActive(true);
                    ApplyPreset(l, KharDunLightingProfile.MagmaBounce, 1f, 34f);
                }
                else
                {
                    l.gameObject.SetActive(false);
                    rep.MagmaLightsOff++;
                }
            }

            // Luz principal da lava: a única com sombra na arena (contorno do boss contra a fenda).
            var glow = GameObject.Find("Light_MagmaRift_Glow");
            if (glow != null)
            {
                var l = glow.GetComponent<Light>();
                if (l != null)
                {
                    l.intensity = Mathf.Min(l.intensity, 6f);
                    l.range = Mathf.Min(l.range, 16f);
                    l.shadows = LightShadows.None;
                    var el = glow.GetComponent<KharDunEnvLight>();
                    if (el == null) el = glow.AddComponent<KharDunEnvLight>();
                    el.LightMode = KharDunEnvLight.Mode.Magma;
                    el.BaseIntensity = l.intensity;
                    el.BaseRange = l.range;
                    el.Priority = 2.2f;
                    el.AllowShadows = true;
                    el.ShadowDistance = 20f;
                    EditorUtility.SetDirty(l);
                    EditorUtility.SetDirty(el);
                }
            }
            foreach (var n in new[] { "Light_MagmaRift_North", "Light_MagmaRift_South" })
            {
                var go = GameObject.Find(n);
                var l = go != null ? go.GetComponent<Light>() : null;
                if (l == null) continue;
                l.intensity = Mathf.Min(l.intensity, 4.5f);
                l.range = Mathf.Min(l.range, 12f);
                var el = go.GetComponent<KharDunEnvLight>();
                if (el != null) { el.BaseIntensity = l.intensity; el.BaseRange = l.range; EditorUtility.SetDirty(el); }
                EditorUtility.SetDirty(l);
            }
        }

        private static Material MagmaMaterial(Material src, Shader shader)
        {
            const string name = "Mat_LuzAAA_Magma";
            string path = $"{LightingMatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool create = m == null;
            if (create) m = new Material(shader) { name = name };
            else if (m.shader != shader) m.shader = shader;
            m.enableInstancing = true;
            if (src.HasProperty("_BaseMap"))
            {
                m.SetTexture("_BaseMap", src.GetTexture("_BaseMap"));
                m.SetTextureScale("_BaseMap", src.GetTextureScale("_BaseMap"));
                m.SetTextureOffset("_BaseMap", src.GetTextureOffset("_BaseMap"));
            }
            if (src.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", src.GetTexture("_BumpMap"));
            m.SetFloat("_BumpScale", 1.0f);
            m.SetColor("_CrustColor", KharDunLightingProfile.Hex(0x16110F));
            m.SetColor("_HotColor", new Color(4.2f, 1.35f, 0.25f, 1f));   // #FF5A0F × ~4 (HDR)
            m.SetColor("_WarmColor", new Color(0.9f, 0.18f, 0.03f, 1f));
            m.SetFloat("_MoltenAmount", 0.42f);
            m.SetFloat("_EdgeWidth", 0.16f);
            m.SetFloat("_NoiseScale", 0.32f);
            m.SetFloat("_FlowSpeed", 0.06f);
            m.SetFloat("_PulseAmp", 0.12f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            if (create) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            return m;
        }

        // =====================================================================================
        // PÓS: garante Tonemapping ACES + Bloom nos volumes globais (o diretor só ajusta o que existe)
        // =====================================================================================
        private static void EnsurePostComponents()
        {
            foreach (var vol in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (vol == null || !vol.isGlobal || vol.sharedProfile == null) continue;
                var profile = vol.sharedProfile;
                if (!profile.TryGet(out Tonemapping tm)) tm = profile.Add<Tonemapping>(true);
                tm.active = true;
                tm.mode.Override(TonemappingMode.ACES);
                if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(true);
                bloom.active = true;
                bloom.highQualityFiltering.Override(true);
                EditorUtility.SetDirty(profile);
            }
        }
    }
}
