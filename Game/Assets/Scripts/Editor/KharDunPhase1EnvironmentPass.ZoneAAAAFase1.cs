using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// Zona A (Terra Nova) · AAA Fase 1 (08/12) — só visual, sem mexer em gameplay/navegação:
    ///   item 3: poeira de luz (god rays), AO de contato no pé das rochas, pós por faixa (Split Toning + Lift/Gamma/Gain);
    ///   item 4: poças de luz de fogo/cristal ao longo da trilha (1 a cada ~30 m, poucas e fortes, fonte visível);
    ///   item 5: 3 anéis de rocha na borda (passe antigo) assentados nas montanhas + fader de oclusão religado,
    ///           pedras de 0,6 m das fogueiras (Edge_prop_rock_cluster) em escala legível.
    /// Chamado pelo <see cref="ApplyZoneAAshDesert"/>; idempotente (o root da Zona A é refeito a cada execução).
    /// </summary>
    public static partial class KharDunPhase1EnvironmentPass
    {
        // ---------------------------------------------------------------- trilha nave -> caverna (mesma da vegetação)
        private static List<Vector2> ZoneATrailWorld()
        {
            float T = KharDunCenarioAGridData.TileSizeMeters;
            Vector2 W(int gx, int gy) => new Vector2(gx * T + T * 0.5f, (KharDunCenarioAGridData.Height - 1 - gy) * T + T * 0.5f);
            return new List<Vector2> { W(13, 22), W(19, 21), W(26, 20), W(36, 21), W(46, 20), W(54, 20), W(58, 17), W(59, 12), W(63, 12), W(67, 10) };
        }

        private static Vector2 TrailAt(List<Vector2> tr, float s, out Vector2 dir)
        {
            dir = Vector2.right;
            for (int i = 1; i < tr.Count; i++)
            {
                float L = Vector2.Distance(tr[i - 1], tr[i]);
                if (s <= L || i == tr.Count - 1)
                {
                    dir = (tr[i] - tr[i - 1]).normalized;
                    return tr[i - 1] + dir * Mathf.Min(s, L);
                }
                s -= L;
            }
            return tr[tr.Count - 1];
        }

        // ---------------------------------------------------------------- arte 2D do Flow (terreno)
        public const string Flow2DTerrainDir = "Assets/Art/KharDun/Flow2D/Terrain";
        private const string FlowSand = Flow2DTerrainDir + "/kd_flow_sand_ripples.png";
        private const string FlowSandN = Flow2DTerrainDir + "/kd_flow_sand_ripples_normal.png";
        private const string FlowSlab = Flow2DTerrainDir + "/kd_flow_rock_slab.png";
        private const string FlowSlabN = Flow2DTerrainDir + "/kd_flow_rock_slab_normal.png";
        private const string FlowGravel = Flow2DTerrainDir + "/kd_flow_gravel.png";
        private const string FlowGravelN = Flow2DTerrainDir + "/kd_flow_gravel_normal.png";
        private const string FlowTrail = Flow2DTerrainDir + "/kd_flow_trail_dirt.png";
        private const string FlowTrailN = Flow2DTerrainDir + "/kd_flow_trail_dirt_normal.png";
        private const string FlowAsh = Flow2DTerrainDir + "/kd_flow_volcanic_ash.png";
        private const string FlowAshN = Flow2DTerrainDir + "/kd_flow_volcanic_ash_normal.png";

        /// <summary>Import das texturas de terreno do Flow: repeat, mips, aniso 8, 2048, normais como NormalMap linear.</summary>
        private static void EnsureFlow2DTerrainImports()
        {
            foreach (var path in new[] { FlowSand, FlowSandN, FlowSlab, FlowSlabN, FlowGravel, FlowGravelN, FlowTrail, FlowTrailN, FlowAsh, FlowAshN })
            {
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) { Debug.LogWarning($"[AAA Fase1] textura Flow ausente: {path}"); continue; }
                bool normal = path.EndsWith("_normal.png");
                var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                bool dirty = imp.textureType != type || imp.wrapMode != TextureWrapMode.Repeat || !imp.mipmapEnabled
                             || imp.anisoLevel != 8 || imp.maxTextureSize != 2048 || imp.sRGBTexture == normal;
                if (!dirty) continue;
                imp.textureType = type;
                imp.sRGBTexture = !normal;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.mipmapEnabled = true;
                imp.filterMode = FilterMode.Trilinear;
                imp.anisoLevel = 8;
                imp.maxTextureSize = 2048;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
        }

        /// <summary>UV1.y do chão: 0 no miolo da trilha nave->caverna, 1 a partir de ~6,5 m dela (máscara da textura de trilha).</summary>
        private static List<Vector2> _trailCache;
        private static float ZoneATrailDist01(float x, float z)
        {
            var tr = _trailCache ??= ZoneATrailWorld();
            var p = new Vector2(x, z);
            float best = float.MaxValue;
            for (int i = 1; i < tr.Count; i++)
            {
                Vector2 a = tr[i - 1], ab = tr[i] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return Mathf.Clamp01((best - 1.4f) / 5.0f);
        }

        private static float TrailLength(List<Vector2> tr)
        {
            float L = 0f;
            for (int i = 1; i < tr.Count; i++) L += Vector2.Distance(tr[i - 1], tr[i]);
            return L;
        }

        // =====================================================================================
        // ITEM 4 — poças de luz ao longo da trilha
        // =====================================================================================
        public const string TrailFirePrefix = "ZA_FogoTrilha_";
        public const string TrailCrystalLightPrefix = "Light_ZA_TrilhaCristal_";
        public const float TrailPoolSpacing = 28f;

        private static int BuildTrailLightPools(KharDunZoneAHeightField hf, SceneCtx ctx, Transform parent, FxMaterials fx, Material kitCaveMat)
        {
            var root = new GameObject("ZA_PocasDeLuz_Trilha").transform;
            root.SetParent(parent, false);
            var tr = ZoneATrailWorld();
            float total = TrailLength(tr);

            var sockets = new List<Vector2>();
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (t.name.StartsWith("Socket_", StringComparison.Ordinal)) sockets.Add(new Vector2(t.position.x, t.position.z));
            var strong = new List<Vector2>();
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (l.enabled && l.type == LightType.Point && l.intensity >= 3f && l.range >= 8f)
                    strong.Add(new Vector2(l.transform.position.x, l.transform.position.z));
            // fogueira do acampamento (feita logo antes) também conta
            var camp = GameObject.Find("ZA_Fogueira_Acampamento");
            if (camp != null) strong.Add(new Vector2(camp.transform.position.x, camp.transform.position.z));

            var crystalMat = GetOrCreateZoneAMaterial("Mat_ZoneA_CrystalBlue", m =>
            {
                m.SetColor("_BaseColor", new Color(0.20f, 0.62f, 0.95f, 1f));
                m.SetFloat("_Smoothness", 0.86f);
                m.SetFloat("_Metallic", 0.05f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(0.25f, 1.35f, 2.4f));
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            });

            var rng = new System.Random(8812);
            int made = 0;
            var placed = new List<Vector2>();
            var why = new Dictionary<string, int>();
            void Why(string k) => why[k] = why.TryGetValue(k, out int v) ? v + 1 : 1;
            for (float s = 24f; s < total - 4f; s += TrailPoolSpacing)
            {
                Vector2 c = TrailAt(tr, s, out Vector2 dir);
                Vector2 nrm = new Vector2(-dir.y, dir.x);
                bool crystal = c.x >= 150f;
                float bestScore = float.MaxValue; Vector2 best = default; bool found = false;
                for (int pass = 0; pass < 3 && !found; pass++)
                for (float along = -8f; along <= 8f; along += 1f)
                for (float r = 3f; r <= 10f; r += 0.5f)
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 q = c + dir * along + nrm * (side * r);
                    if (KharDunZoneAHeightField.InHillRect(q.x, q.y)) { Why("morro"); continue; }
                    if (q.x < 2f || q.y < 2f || q.x > hf.Wm - 2f || q.y > hf.Hm - 2f) { Why("borda"); continue; }
                    float sd = hf.SignedDistAt(q.x, q.y);
                    // passo 0 — fogo: topo/ombro da laje logo acima da trilha; cristal: brota da face da rocha.
                    // passo 1 — pé da rocha (sem colisor: não bloqueia a navegação), longe do miolo da trilha.
                    bool inRock = crystal ? (sd >= 0.4f && sd <= 3.0f) : (sd >= 1.0f && sd <= 7.5f);
                    bool atFoot = sd >= -1.4f && sd <= -0.2f && r >= 3.5f;
                    // passo 2 — chão aberto (trilha larga sem rocha perto): ao lado da trilha, fora do miolo
                    bool open = sd < -0.2f && r >= 4.5f && r <= 8f;
                    if (pass == 0 ? !inRock : (pass == 1 ? !atFoot : !open)) { Why("sd"); continue; }
                    if (pass == 0 && hf.IsWalkableAt(q.x, q.y)) { Why("andavel"); continue; }
                    int ix = Mathf.Clamp(Mathf.RoundToInt((q.x - hf.X0) / KharDunZoneAHeightField.Cell), 0, hf.Nx - 1);
                    int iz = Mathf.Clamp(Mathf.RoundToInt((q.y - hf.Z0) / KharDunZoneAHeightField.Cell), 0, hf.Nz - 1);
                    if (!crystal && hf.NormalAtVertex(ix, iz).y < 0.82f) { Why("inclinado"); continue; }
                    float rise = hf.HeightAt(q.x, q.y) - hf.HeightAt(c.x, c.y);
                    if (rise > 4.0f) { Why("alto"); continue; }
                    bool ok = true;
                    foreach (var k in sockets) if ((k - q).sqrMagnitude < 5f * 5f) { ok = false; break; }
                    if (!ok) { Why("socket"); continue; }
                    foreach (var k in strong) if ((k - q).sqrMagnitude < 9f * 9f) { ok = false; break; }
                    if (!ok) { Why("luz"); continue; }
                    foreach (var k in placed) if ((k - q).sqrMagnitude < 18f * 18f) { ok = false; break; }
                    if (!ok) { Why("outra"); continue; }
                    // perto da trilha, no fundo da tela (norte/leste: a câmera de yaw 45° vê a fonte sem ela tampar o herói)
                    float score = pass * 10f + Mathf.Abs(r - 5f) + Mathf.Abs(along) * 0.25f + (Vector2.Dot(nrm * side, new Vector2(0.7f, 0.7f)) > 0f ? 0f : 2.0f) + Mathf.Max(0f, rise - 1.5f);
                    if (score < bestScore) { bestScore = score; best = q; found = true; }
                }
                if (!found)
                {
                    var sbw = new System.Text.StringBuilder();
                    foreach (var kv in why) sbw.Append($"{kv.Key}={kv.Value} ");
                    Debug.LogWarning($"[ZonaA·AAA] poça de luz s={s:0}: sem lugar livre perto de ({c.x:0},{c.y:0}) — {sbw}");
                    why.Clear();
                    continue;
                }
                why.Clear();
                placed.Add(best);
                Vector3 p = new Vector3(best.x, hf.HeightAt(best.x, best.y), best.y);
                if (!crystal)
                {
                    CreateFire(root, $"{TrailFirePrefix}{made}", p, 1.15f, fx, true);
                }
                else
                {
                    var grp = new GameObject($"ZA_CristalTrilha_{made}").transform;
                    grp.SetParent(root, false);
                    grp.position = p;
                    SpawnKit("prop_crystal_cluster", grp, p, (float)rng.NextDouble() * 360f, 2.2f, 8f, -6f, 0.15f, crystalMat, 1.6f);
                    SpawnKit("prop_crystal_cluster", grp, p + new Vector3(0.9f, 0f, -0.6f), (float)rng.NextDouble() * 360f, 1.2f, -14f, 10f, 0.12f, crystalMat, 1.0f);
                    Vector2 away = (best - c).normalized * 0.9f; // pedra de apoio para dentro da rocha (nunca na trilha)
                    SpawnKit("prop_rock_cluster", grp, p + new Vector3(away.x, 0f, away.y), (float)rng.NextDouble() * 360f, 1.2f, 0f, 0f, 0.3f, kitCaveMat, 1.2f);
                    CreateFakeGlow(grp, p + Vector3.up * 1.1f, 3.0f, new Color(0.25f, 0.75f, 1f, 0.26f), fx.GlowAdd);
                    var lg = new GameObject($"{TrailCrystalLightPrefix}{made}");
                    lg.transform.SetParent(grp, false);
                    lg.transform.position = p + Vector3.up * 1.7f;
                    var l = lg.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(0.32f, 0.80f, 1.0f);
                    l.shadows = LightShadows.None;
                    var el = lg.AddComponent<KharDunEnvLight>();
                    el.LightMode = KharDunEnvLight.Mode.CrystalPulse;
                    el.Priority = 1.8f;
                    el.CullDistance = 44f;
                }
                made++;
            }
            Debug.Log($"[ZonaA·AAA] {made} poças de luz na trilha ({total:0} m).");
            return made;
        }

        // =====================================================================================
        // ITEM 5 — 3 anéis de rocha (passe antigo) + fader de oclusão
        // =====================================================================================
        private static int BuildZoneAEdgeRings(KharDunZoneAHeightField hf, SceneCtx ctx, Transform parent, Material kitMat)
        {
            // anéis assentados na malha real das montanhas; afundam mais onde a montanha é alta (viram cristas, não torres)
            ctx.GroundOverride = (x, z) =>
            {
                float h = hf.HeightAt(x, z);
                return h - Mathf.Clamp(0.45f * (h - 3f), 0f, 12f);
            };
            var list = new List<Renderer>(256);
            try { BuildEdges(ctx, parent, list); }
            finally { ctx.GroundOverride = null; }
            foreach (var r in list)
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = kitMat; // mesmas faixas de bioma do chão
                r.sharedMaterials = mats;
            }

            KharDunEdgeOccluderFader fader = null;
            foreach (var f in UnityEngine.Object.FindObjectsByType<KharDunEdgeOccluderFader>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (f == null) continue;
                if (fader == null) fader = f;
                else f.EdgeRenderers = new Renderer[0];
            }
            if (fader == null) fader = parent.gameObject.AddComponent<KharDunEdgeOccluderFader>();
            fader.enabled = true;
            fader.EdgeRenderers = list.ToArray();
            EditorUtility.SetDirty(fader);
            Debug.Log($"[ZonaA·AAA] anéis de borda: {list.Count} renderers no fader ({fader.gameObject.name}).");
            return list.Count;
        }

        // =====================================================================================
        // ITEM 3 — poeira de luz (god rays)
        // =====================================================================================
        private static void BuildZoneAGodRays(KharDunZoneAHeightField hf, Transform parent, FxMaterials fx)
        {
            var root = new GameObject("ZA_RaiosDeLuz").transform;
            root.SetParent(parent, false);
            Vector3 sunDir = Quaternion.Euler(ZoneASunEuler) * Vector3.forward; // sentido da luz (desce)
            var tr = ZoneATrailWorld();
            float total = TrailLength(tr);
            int n = 0;
            for (float s = 6f; s < total; s += 13f)
            {
                Vector2 c = TrailAt(tr, s, out Vector2 dir);
                bool cool = c.x >= 175f;
                Vector3 p = new Vector3(c.x, hf.HeightAt(c.x, c.y) + 7f, c.y) - sunDir * 2f;
                var ps = NewParticles(root, $"ZA_RaioDeLuz_{n++}", p, fx.GlowAdd);
                var main = ps.main;
                main.loop = true;
                main.duration = 9f;
                main.prewarm = true;
                main.playOnAwake = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.45f);
                main.startSize = new ParticleSystem.MinMaxCurve(2.2f, 3.6f);
                main.maxParticles = 10;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startColor = cool ? new Color(0.55f, 0.78f, 1.0f, 0.030f) : new Color(1.0f, 0.74f, 0.46f, 0.036f);
                var em = ps.emission;
                em.rateOverTime = 1.0f;
                var sh = ps.shape;
                sh.enabled = true;
                sh.shapeType = ParticleSystemShapeType.Box;
                sh.scale = new Vector3(16f, 2f, 16f);
                sh.randomDirectionAmount = 0f;
                // emite ao longo do sentido do sol (o box gira para o eixo +Z apontar para sunDir)
                ps.transform.rotation = Quaternion.LookRotation(sunDir, Vector3.up);
                sh.rotation = Vector3.zero;
                sh.alignToDirection = false;
                var col = ps.colorOverLifetime;
                col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.35f), new GradientAlphaKey(1f, 0.65f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var psr = ps.GetComponent<ParticleSystemRenderer>();
                psr.renderMode = ParticleSystemRenderMode.Stretch;
                psr.lengthScale = 6.5f;
                psr.velocityScale = 0f;
                psr.cameraVelocityScale = 0f;
                psr.sortingFudge = 5f;
                psr.maxParticleSize = 3f;
            }
            Debug.Log($"[ZonaA·AAA] {n} feixes de luz.");
        }

        // =====================================================================================
        // finalização (depois de fogo/cristal/LuzAAA)
        // =====================================================================================
        private static void FinalizeZoneAAAAFase1(KharDunZoneAHeightField hf, Transform root, int pools, int edges)
        {
            int lights = TuneTrailPoolLights();
            int stones = ScaleTinyFireStones(hf);
            int ao = BakeContactAO(root);
            int vols = EnsureGradingComponents();
            var atmo = root.GetComponent<KharDunZoneAtmosphere>();
            if (atmo != null) atmo.ApplyAt(SceneCtx.Create(Cenario.A).DefaultFocus);
            Debug.Log($"[ZonaA·AAA] Fase 1: {pools} poças / {lights} luzes afinadas, {edges} rochas de borda, {stones} pedras de fogueira, AO de contato em {ao} vértices, grading em {vols} volume(s).");
        }

        /// <summary>Poças fortes e poucas: fogo 7 / alcance 10,5; cristal 6,5 / 10,5. Sem sombra (orçamento fica com nave/acampamento).</summary>
        private static int TuneTrailPoolLights()
        {
            int n = 0;
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l == null || l.type != LightType.Point) continue;
                bool fire = false, crystal = l.name.StartsWith(TrailCrystalLightPrefix, StringComparison.Ordinal);
                for (var p = l.transform.parent; p != null && !crystal; p = p.parent)
                    if (p.name.StartsWith(TrailFirePrefix, StringComparison.Ordinal)) { fire = true; break; }
                if (!fire && !crystal) continue;
                l.intensity = fire ? 7.0f : 6.5f;
                l.range = 10.5f;
                l.shadows = LightShadows.None;
                var el = l.GetComponent<KharDunEnvLight>() ?? l.gameObject.AddComponent<KharDunEnvLight>();
                el.BaseIntensity = l.intensity;
                el.BaseRange = l.range;
                el.AllowShadows = false;
                el.LightMode = fire ? KharDunEnvLight.Mode.Fire : KharDunEnvLight.Mode.CrystalPulse;
                EditorUtility.SetDirty(l);
                EditorUtility.SetDirty(el);
                n++;
            }
            return n;
        }

        /// <summary>As pedras em volta das fogueiras (Edge_prop_rock_cluster, ~0,3 m) ficavam minúsculas no mapa v2 (×2): 0,55 m, anel ≥ 0,95 m.</summary>
        private static int ScaleTinyFireStones(KharDunZoneAHeightField hf)
        {
            int n = 0;
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t == null || t.name != "Edge_prop_rock_cluster" || t.parent == null) continue;
                if (t.parent.Find("Chamas") == null) continue; // só as do anel de fogueira
                Bounds b = RendererBounds(t.gameObject, out bool any);
                if (!any || b.size.y > 0.8f || b.size.y < 0.01f) continue;
                float k = 0.55f / b.size.y;
                t.localScale *= k;
                Vector3 c = t.parent.position;
                Vector3 off = t.position - c; off.y = 0f;
                if (off.magnitude > 0.01f && off.magnitude < 0.95f) off = off.normalized * 0.95f;
                Vector3 np = c + off;
                Physics.SyncTransforms();
                Bounds b2 = RendererBounds(t.gameObject, out _);
                float ground = hf.HeightAt(np.x, np.z);
                t.position = new Vector3(np.x, t.position.y + (ground - 0.06f - b2.min.y), np.z);
                EditorUtility.SetDirty(t);
                n++;
            }
            return n;
        }

        /// <summary>
        /// AO de contato: escurece o chão (alfa da cor de vértice) no pé de cada rocha/destroço/cristal da Zona A.
        /// Substitui as manchas escuras grandes do macro (−60%) por sombra onde a rocha encosta no chão.
        /// </summary>
        private static int BakeContactAO(Transform root)
        {
            var feet = new List<Bounds>(512);
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (r == null) continue;
                string n = r.gameObject.name;
                if (n.StartsWith("ZA_Chao_", StringComparison.Ordinal) || n.StartsWith("ZA_Montanhas", StringComparison.Ordinal)) continue;
                if (r.GetComponent<MeshFilter>() == null) continue;
                Bounds b = r.bounds;
                if (b.size.y < 0.35f || b.size.x > 40f || b.size.z > 40f) continue;
                feet.Add(b);
            }
            // nave / props fora do root (arco, destroços)
            foreach (var name in new[] { "Socket_CaveEntrance_Arch" })
            {
                var go = GameObject.Find(name);
                if (go == null) continue;
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(false)) if (r.bounds.size.y > 0.35f) feet.Add(r.bounds);
            }
            int touched = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(false))
            {
                if (mf == null || !mf.gameObject.name.StartsWith("ZA_Chao_", StringComparison.Ordinal)) continue;
                var mesh = mf.sharedMesh;
                if (mesh == null) continue;
                var v = mesh.vertices;
                var col = mesh.colors;
                if (col == null || col.Length != v.Length) continue;
                Bounds mb = mesh.bounds;
                mb.Expand(4f);
                bool changed = false;
                foreach (var b in feet)
                {
                    if (!mb.Intersects(b)) continue;
                    float rad = Mathf.Clamp(0.35f * Mathf.Max(b.extents.x, b.extents.z), 0.6f, 1.8f);
                    float strength = Mathf.Clamp01(b.size.y / 2.5f) * 0.42f + 0.12f;
                    for (int i = 0; i < v.Length; i++)
                    {
                        Vector3 p = v[i];
                        float dx = Mathf.Max(0f, Mathf.Abs(p.x - b.center.x) - b.extents.x * 0.85f);
                        float dz = Mathf.Max(0f, Mathf.Abs(p.z - b.center.z) - b.extents.z * 0.85f);
                        if (dx > rad || dz > rad) continue;
                        if (p.y > b.min.y + 0.9f || p.y < b.min.y - 1.2f) continue;
                        float d = Mathf.Sqrt(dx * dx + dz * dz);
                        if (d > rad) continue;
                        float f = 1f - d / rad;
                        f = f * f * (3f - 2f * f);
                        var c = col[i];
                        c.a = Mathf.Min(c.a, Mathf.Lerp(c.a, c.a * (1f - strength), f));
                        col[i] = c;
                        changed = true;
                        touched++;
                    }
                }
                if (changed)
                {
                    mesh.colors = col;
                    EditorUtility.SetDirty(mesh);
                }
            }
            AssetDatabase.SaveAssets();
            return touched;
        }

        /// <summary>Grading AAA: o perfil global da cena precisa ter ColorAdjustments / SplitToning / LiftGammaGain (o clima só ajusta).</summary>
        private static int EnsureGradingComponents()
        {
            int n = 0;
            foreach (var vol in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (vol == null || !vol.isGlobal || vol.sharedProfile == null) continue;
                var profile = vol.sharedProfile;
                string path = AssetDatabase.GetAssetPath(profile);
                if (!string.IsNullOrEmpty(path) && !path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                {
                    // perfil compartilhado em asset: copia para um perfil só da Zona A (não muda as outras cenas)
                    string dst = $"{ZoneAMatDir}/ZoneA_GlobalVolume_AAA.asset";
                    var own = AssetDatabase.LoadAssetAtPath<VolumeProfile>(dst);
                    if (own == null)
                    {
                        own = UnityEngine.Object.Instantiate(profile);
                        AssetDatabase.CreateAsset(own, dst);
                        foreach (var comp in own.components) { comp.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy; AssetDatabase.AddObjectToAsset(comp, own); }
                    }
                    vol.sharedProfile = own;
                    profile = own;
                    EditorUtility.SetDirty(vol);
                }
                AddIfMissing<ColorAdjustments>(profile);
                AddIfMissing<SplitToning>(profile);
                AddIfMissing<LiftGammaGain>(profile);
                if (profile.TryGet(out Bloom bloom))
                {
                    bloom.active = true;
                }
                EditorUtility.SetDirty(profile);
                n++;
            }
            return n;
        }

        private static void AddIfMissing<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T _)) return;
            var c = profile.Add<T>(true);
            string path = AssetDatabase.GetAssetPath(profile);
            if (!string.IsNullOrEmpty(path) && !path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
            {
                c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(c, profile);
            }
        }
    }
}
