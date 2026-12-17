using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;
using Debug = UnityEngine.Debug;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Round 2 do mapa (só shader/luz, sem arte nova): terreno em camadas, rio ácido animado com refração/profundidade/cáusticas/espuma,
    /// vapor e névoa volumétrica esmeralda nas margens, vaga-lumes na floresta, feixes de luz entre as copas (Bosque/Clareira) e borda do mapa escondida.
    /// </summary>
    public sealed partial class VaelMoraMapDresser
    {
        public const string ShaderTerrain = "PlanetDiscover/VaelMora/MapTerrain";
        public const string ShaderAcid = "PlanetDiscover/VaelMora/AcidRiver";
        public const string ShaderGodRay = "PlanetDiscover/VaelMora/GodRay";
        private const string ShaderTerrainResource = "Shaders/VaelMoraMap/VM_MapTerrain";
        private const string ShaderAcidResource = "Shaders/VaelMoraMap/VM_AcidRiver";
        private const string ShaderGodRayResource = "Shaders/VaelMoraMap/VM_GodRay";
        private const string LayerDir = "Textures/VaelMoraMap/T_Map_Layer_";

        public int GodRays { get; private set; }
        public int SteamBanks => _banks.Count;

        public static void EnableCameraFeatures(Camera cam)
        {
            if (cam == null) return;
            var cd = cam.GetComponent<UniversalAdditionalCameraData>(); if (cd == null) return;
            cd.renderPostProcessing = true; cd.requiresDepthTexture = true; cd.requiresColorTexture = true; // refração/profundidade do ácido, feixes suaves
        }

        // ------------------------------------------------------------------ terreno
        private bool DressTerrainShader(Transform gt, Mesh mesh, Color[] oldCol)
        {
            var sh = Resources.Load<Shader>(ShaderTerrainResource) ?? Shader.Find(ShaderTerrain); var moss = Resources.Load<Texture2D>(LayerDir + "moss");
            if (sh == null || moss == null) { Log.Add("terreno: sem shader de camadas — caminho antigo"); return false; }
            var v = mesh.vertices; var wp = gt.localToWorldMatrix; var col = new Color[v.Length]; var hint = new Vector2[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var w = wp.MultiplyPoint3x4(v[i]);
                var c = GroundTint(w.x, w.z, oldCol[i], false);
                var h = GroundHints(w.x, w.z, out float wet);
                c.a = 1f - wet; col[i] = c; hint[i] = h;
            }
            mesh.colors = col; mesh.uv2 = hint; mesh.RecalculateNormals(); mesh.RecalculateTangents();
            var m = new Material(sh) { name = "VM_MapTerrain" };
            foreach (var n in new[] { "moss", "stone", "sand" })
            {
                string prop = "_" + char.ToUpperInvariant(n[0]) + n.Substring(1);
                m.SetTexture(prop, Resources.Load<Texture2D>(LayerDir + n)); m.SetTexture(prop + "N", Resources.Load<Texture2D>(LayerDir + n + "_N"));
            }
            gt.GetComponent<MeshRenderer>().sharedMaterial = m;
            Log.Add("terreno: shader de camadas (musgo/pedra/areia) com dica por região");
            return true;
        }

        // dica de camada por região: x = areia, y = musgo (pedra = resto); wet = borda do ácido
        private static readonly (string id, float sand, float moss)[] Hints =
        {
            ("margem", 0.75f, 0.05f), ("portao", 0.35f, 0.1f), ("bosque", 0.05f, 0.85f), ("clareira", 0.0f, 0.9f), ("clareira_acesso", 0.05f, 0.7f),
            ("ruinas", 0.25f, 0.15f), ("templo", 0.1f, 0.05f), ("covil", 0.05f, 0.0f), ("abismo", 0.3f, 0.45f),
        };
        public static Vector2 GroundHints(float x, float z, out float wet)
        {
            var p = new VmVec2(x, z); float ws = 0.4f, sa = 0.3f * 0.4f, mo = 0.2f * 0.4f;
            foreach (var h in Hints)
            {
                var ch = VaelMoraMapPlan.GetChunk(h.id); if (ch == null) continue;
                float d = VmVec2.Distance(p, ch.Center) / (ch.Radius * 1.25f); float w = Mathf.Clamp01(1f - d); w *= w * 3f;
                sa += h.sand * w; mo += h.moss * w; ws += w;
            }
            wet = 0f;
            for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4f; if (VaelMoraLayout.IsAcidWater(new VmVec2(x + Mathf.Cos(a) * 5f, z + Mathf.Sin(a) * 5f))) { wet = 1f; break; } }
            if (wet < 1f) for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4f + 0.3f; if (VaelMoraLayout.IsAcidWater(new VmVec2(x + Mathf.Cos(a) * 10f, z + Mathf.Sin(a) * 10f))) { wet = 0.45f; break; } }
            return new Vector2(sa / ws, mo / ws);
        }

        // ------------------------------------------------------------------ rio ácido (padronizado com água física realista global, paleta verde esmeralda)
        private bool DressAcidShader()
        {
            var acid = FindDeep(World.SurfaceRoot, "Acid_River_Surface");
            if (acid == null) return false;
            var r = acid.GetComponent<Renderer>();
            if (r == null) return false;
            if (RealisticWaterSurfaceLibrary.LoadUnifiedShader() == null) return false;
            r.sharedMaterial = RealisticWaterSurfaceLibrary.CreateWaterMaterial(
                RealisticWaterPreset.VaelMoraEmeraldGreen,
                "VM_AcidRiver_Map");
            return true;
        }

        // ------------------------------------------------------------------ vapor nas margens
        private readonly List<Vector3> _banks = new List<Vector3>();
        private ParticleSystem _steam; private float _steamAcc; private int _steamCursor;

        private void BuildSteam() { var it = BuildSteamSteps(null); while (it.MoveNext()) { } }

        private IEnumerator BuildSteamSteps(Stopwatch sw)
        {
            var surf = FindDeep(World.SurfaceRoot, "Acid_River_Surface"); float y = surf != null ? surf.position.y : -0.7f;
            for (float x = 24f; x < VaelMoraLayout.Size - 24f; x += 7f)
            {
                if (sw != null && sw.Elapsed.TotalMilliseconds > BudgetMs) { WorstSliceMs = Mathf.Max(WorstSliceMs, (float)sw.Elapsed.TotalMilliseconds); yield return null; sw.Restart(); }
                for (float z = 24f; z < VaelMoraLayout.Size - 24f; z += 7f)
                {
                    var p = new VmVec2(x, z);
                    if (!VaelMoraLayout.IsAcidWater(p) || VaelMoraLayout.ClearingChasm.Contains(p)) continue;
                    bool bank = false; for (int k = 0; k < 8 && !bank; k++) { float a = k * Mathf.PI / 4f; bank = !VaelMoraLayout.IsAcidWater(new VmVec2(x + Mathf.Cos(a) * 6f, z + Mathf.Sin(a) * 6f)); }
                    if (!bank) continue;
                    var q = new Vector3(x, y, z); bool near = false; foreach (var b in _banks) if ((b - q).sqrMagnitude < 16f * 16f) { near = true; break; }
                    if (!near) _banks.Add(q);
                }
            }
            var go = new GameObject("Map_AcidSteam"); go.transform.SetParent(_root, false);
            _steam = go.AddComponent<ParticleSystem>();
            _steam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _steam.main; main.loop = true; main.playOnAwake = false; main.maxParticles = 650; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.0f); main.startSize = new ParticleSystem.MinMaxCurve(1.6f, 3.8f); main.startSpeed = 0f;
            main.startColor = new Color(0.42f, 0.95f, 0.62f, 0.26f); main.gravityModifier = -0.015f; main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var em = _steam.emission; em.enabled = false;
            var sh = _steam.shape; sh.enabled = false;
            var vel = _steam.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.15f, 0.45f); vel.y = new ParticleSystem.MinMaxCurve(0.25f, 0.6f); vel.z = new ParticleSystem.MinMaxCurve(0.2f, 0.55f);
            var sol = _steam.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.55f, 1f, 1.55f));
            var col = _steam.colorOverLifetime; col.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var rend = go.GetComponent<ParticleSystemRenderer>();
            var psh = Resources.Load<Shader>("Shaders/VFX/PD_SoftSteamParticle")
                   ?? Shader.Find("PlanetDiscover/VFX/SoftSteamParticle")
                   ?? Shader.Find("Sprites/Default");
            if (psh != null)
            {
                var m = new Material(psh) { name = "VM_AcidSteam" };
                var dot = SoftDot();
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", dot);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", dot);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
                if (m.HasProperty("_Softness")) m.SetFloat("_Softness", 2.4f);
                m.renderQueue = 3050;
                rend.sharedMaterial = m;
            }
            _steam.Play();

            // Mantos de névoa esmeralda volumétrica ao longo das margens do rio ácido + vaga-lumes dourados no Bosque e Clareira
            var giantTree = new Vector3(VaelMoraLayout.GiantTreeArena.X, GroundY(VaelMoraLayout.GiantTreeArena), VaelMoraLayout.GiantTreeArena.Z);
            var forestChunk = VaelMoraMapPlan.GetChunk("bosque");
            var forestCenter = forestChunk != null
                ? new Vector3(forestChunk.Center.X, GroundY(forestChunk.Center), forestChunk.Center.Z)
                : new Vector3(VaelMoraLayout.GiantTreeArena.X - 45f, 0f, VaelMoraLayout.GiantTreeArena.Z - 45f);
            CavernAtmosphereVfxController.BuildForVaelMoraSurface(_root, _banks, giantTree, forestCenter);
            // Névoa verde tóxica rente ao solo: densa nos pés/tornozelos (+0,07..0,16m) e bem clarinha na canela (+0,29..0,42m)
            VaelMoraToxicGroundMistController.BuildForSurface(
                _root,
                (wx, wz) => VaelMoraWorldBuilder.GroundHeight(wx, wz),
                anchorPosProvider: () =>
                {
                    var ctrl = Object.FindFirstObjectByType<VaelMoraSceneRuntimeController>();
                    if (ctrl != null && ctrl.HeroTransform != null) return ctrl.HeroTransform.position;
                    var cam = Camera.main;
                    return cam != null ? cam.transform.position : (Vector3?)new Vector3(VaelMoraLayout.PlayerSpawn.X, 0f, VaelMoraLayout.PlayerSpawn.Z);
                },
                visibilityProvider: () =>
                {
                    var ctrl = Object.FindFirstObjectByType<VaelMoraSceneRuntimeController>();
                    return ctrl == null || ctrl.Mode == VmMode.Surface;
                });
        }

        private static Texture2D _dot;
        private static Texture2D SoftDot()
        {
            if (_dot != null) return _dot;
            const int n = 64; _dot = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "VM_SoftDot" };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2 - 1, dy = (y + 0.5f) / n * 2 - 1; float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1 - d); a = a * a * (0.75f + 0.25f * Mathf.PerlinNoise(x * 0.17f, y * 0.17f));
                    px[y * n + x] = new Color(1, 1, 1, a);
                }
            _dot.SetPixels(px); _dot.Apply(); return _dot;
        }

        private void EmitSteam(Vector3 p, int count)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                ep.position = p + new Vector3(Random.Range(-4f, 4f), Random.Range(0f, 0.5f), Random.Range(-4f, 4f));
                _steam.Emit(ep, 1);
            }
        }

        /// <summary>Emite poucas partículas por quadro, só nas margens perto do herói (barato, sem sistema por margem).</summary>
        private void TickSteam(Vector3 focus)
        {
            if (_steam == null || _banks.Count == 0 || focus.y < -100f) return;
            _steamAcc += Time.deltaTime * 45f; int n = Mathf.Min(8, (int)_steamAcc); _steamAcc -= n;
            for (int k = 0; k < n * 3 && n > 0; k++)
            {
                var b = _banks[_steamCursor++ % _banks.Count];
                if ((b - focus).sqrMagnitude > 160f * 160f) continue;
                EmitSteam(b, 1); n--;
            }
        }

        // ------------------------------------------------------------------ feixes de luz entre as copas
        private static Mesh _cone;
        private static Mesh Cone()
        {
            if (_cone != null) return _cone;
            const int seg = 14; var v = new List<Vector3>(); var nn = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg; var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(d * 0.35f); v.Add(d * 1f + Vector3.down); nn.Add(d); nn.Add(d); uv.Add(new Vector2(i / (float)seg, 0f)); uv.Add(new Vector2(i / (float)seg, 1f));
                if (i < seg) { int b = i * 2; tri.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 }); }
            }
            _cone = new Mesh { name = "VM_GodRayCone" }; _cone.SetVertices(v); _cone.SetNormals(nn); _cone.SetUVs(0, uv); _cone.SetTriangles(tri, 0);
            _cone.bounds = new Bounds(new Vector3(0, -0.5f, 0), new Vector3(2.2f, 1.2f, 2.2f));
            return _cone;
        }

        private void BuildGodRays()
        {
            var sh = Resources.Load<Shader>(ShaderGodRayResource) ?? Shader.Find(ShaderGodRay); if (sh == null) { Log.Add("feixes: sem shader"); return; }
            var mat = new Material(sh) { name = "VM_GodRay" }; mat.SetFloat("_Intensity", 1.0f);
            var matGold = new Material(sh) { name = "VM_GodRay_Gold" }; matGold.SetColor("_Color", new Color(1.0f, 0.86f, 0.62f)); matGold.SetFloat("_Intensity", 0.8f);
            var sunDir = RenderSettings.sun != null ? RenderSettings.sun.transform.forward : new Vector3(0.35f, -0.85f, 0.4f);
            if (sunDir.y > -0.55f) sunDir = new Vector3(sunDir.x, -0.55f, sunDir.z); // feixe mais em pé (lê melhor entre copas)
            var rot = Quaternion.FromToRotation(Vector3.down, sunDir.normalized);
            var rng = new System.Random(4242);
            // Bosque: entre pares de árvores próximas (vão da copa)
            var trees = new List<Vector3>();
            foreach (var pl in VaelMoraMapPlan.Placements) if (pl.Chunk == "bosque" && pl.Piece.StartsWith("vm_glass_tree", System.StringComparison.Ordinal)) trees.Add(new Vector3(pl.Pos.X, 0f, pl.Pos.Z));
            int made = 0;
            for (int i = 0; i < trees.Count && made < 18; i += 2)
                for (int j = i + 1; j < trees.Count; j++)
                {
                    float d = Vector3.Distance(trees[i], trees[j]); if (d < 9f || d > 18f) continue;
                    var mid = (trees[i] + trees[j]) * 0.5f; AddRay("bosque", mid, rot, 12f + (float)rng.NextDouble() * 3f, 1.4f + (float)rng.NextDouble() * 1.2f, made % 4 == 0 ? matGold : mat); made++; break;
                }
            // Clareira (ref.: raios pela copa caindo no centro/fundo, onde a árvore está)
            var cl = VaelMoraLayout.GiantTreeArena;
            var matCl = new Material(sh) { name = "VM_GodRay_Clareira" }; matCl.SetFloat("_Intensity", 0.32f); matCl.SetFloat("_Dust", 0.75f);
            var matClG = new Material(matCl) { name = "VM_GodRay_ClareiraGold" }; matClG.SetColor("_Color", new Color(1.0f, 0.86f, 0.62f));
            for (int i = 0; i < 7; i++)
            {
                float a = (115f + i * 22f) * Mathf.Deg2Rad; float rr = 5f + (i * 7 % 4) * 5.5f;
                var p = new Vector3(cl.X + Mathf.Cos(a) * rr, 0f, cl.Z + Mathf.Sin(a) * rr);
                AddRay("clareira", p, rot, 30f, 1.8f + (i % 3) * 0.7f, i % 3 == 1 ? matClG : matCl);
            }
            Log.Add($"feixes: {GodRays}");
        }

        private void AddRay(string chunk, Vector3 groundXZ, Quaternion rot, float len, float radius, Material m)
        {
            float gy = GroundY(new VmVec2(groundXZ.x, groundXZ.z));
            var dir = rot * Vector3.down; var top = new Vector3(groundXZ.x, gy, groundXZ.z) - dir * len;
            var go = new GameObject("GodRay"); go.transform.SetParent(ChunkRoot(chunk, VmTimeLayerMask.Ambas), false);
            go.transform.SetPositionAndRotation(top, rot); go.transform.localScale = new Vector3(radius, len, radius);
            go.AddComponent<MeshFilter>().sharedMesh = Cone();
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            GodRays++;
        }

        // ------------------------------------------------------------------ borda do mapa
        /// <summary>Encosta em volta do mapa (sobe 20–70 m com ruído, mesmo shader do chão com dica de pedra), silhuetas de árvores de vidro
        /// e colunas partidas do Mayke no alto, e o céu/névoa fazem o resto. Visual apenas (colisor de borda do greybox continua).</summary>
        private void BuildEdge() { var it = BuildEdgeSteps(null); while (it.MoveNext()) { } }

        private IEnumerator BuildEdgeSteps(Stopwatch sw)
        {
            const float S = VaelMoraLayout.Size; const int ring = 220; float[] dist = { 0f, 8f, 20f, 36f, 58f, 85f, 120f, 170f, 260f, 420f, 700f };
            var verts = new List<Vector3>(); var cols = new List<Color>(); var hint = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i < ring; i++)
            {
                float a = i * Mathf.PI * 2f / ring; var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float k = 0.5f * S / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.y)); var edge = new Vector2(S * 0.5f, S * 0.5f) + dir * k;
                for (int r = 0; r < dist.Length; r++)
                {
                    var p = edge + dir * dist[r];
                    float y = r == 0 ? GroundY(new VmVec2(Mathf.Clamp(p.x, 1f, S - 1f), Mathf.Clamp(p.y, 1f, S - 1f))) - 1.5f : EdgeHeight(p, dist[r]);
                    verts.Add(new Vector3(p.x, y, p.y));
                    float n = Mathf.PerlinNoise(p.x * 0.05f, p.y * 0.05f);
                    cols.Add(new Color(0.30f, 0.30f, 0.33f, 1f) * (0.75f + 0.45f * n)); hint.Add(new Vector2(0.1f, r < 3 ? 0.55f : 0.2f * n));
                }
            }
            int R = dist.Length;
            for (int i = 0; i < ring; i++)
            {
                int i2 = (i + 1) % ring;
                for (int r = 0; r < R - 1; r++) { int a = i * R + r, b = i2 * R + r; tri.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 }); }
            }
            var mesh = new Mesh { name = "VM_MapEdgeSkirt" }; mesh.SetVertices(verts); mesh.SetColors(cols); mesh.SetUVs(1, hint); mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("Map_EdgeSkirt"); go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var gt = FindDeep(World.SurfaceRoot, "Ground_Terrain_Greybox"); var gm = gt != null ? gt.GetComponent<MeshRenderer>().sharedMaterial : null;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = gm;
            var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = mesh; Physics.SyncTransforms(); // só para assentar as silhuetas (fora do mapa)
            // silhuetas no alto da encosta (sempre ligadas; LOD do prefab cuida do custo)
            var rng = new System.Random(909); int sil = 0;
            for (int i = 0; i < 44; i++)
            {
                float a = (i + (float)rng.NextDouble() * 0.6f) * Mathf.PI * 2f / 44f; var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float k = 0.5f * S / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.y)); var p = new Vector2(S * 0.5f, S * 0.5f) + dir * (k + 46f + (float)rng.NextDouble() * 50f);
                string id = i % 5 == 4 ? "vm_debris_08" : (i % 2 == 0 ? "vm_glass_tree_a" : "vm_glass_tree_b");
                if (!_prefabs.TryGetValue(id, out var pf) || pf == null) continue;
                if (!mc.Raycast(new Ray(new Vector3(p.x, 400f, p.y), Vector3.down), out var hit, 800f)) continue;
                float y = hit.point.y - 0.8f;
                if (sw != null && sw.Elapsed.TotalMilliseconds > BudgetMs) { WorstSliceMs = Mathf.Max(WorstSliceMs, (float)sw.Elapsed.TotalMilliseconds); yield return null; sw.Restart(); }
                var t = Object.Instantiate(pf, go.transform, false); t.name = "Edge_" + id;
                t.transform.SetPositionAndRotation(new Vector3(p.x, y, p.y), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                float sc = id == "vm_debris_08" ? 4.5f : 1.6f + (float)rng.NextDouble() * 0.8f; t.transform.localScale = Vector3.one * sc; sil++;
            }
            Log.Add($"borda: encosta {verts.Count} vértices, {sil} silhuetas");
        }

        /// <summary>Cristas em volta do mapa: sobe rápido, depois ondula (ruído "ridged" em 3 oitavas).</summary>
        private static float EdgeHeight(Vector2 p, float d)
        {
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / 70f)) * 30f + Mathf.Clamp01((d - 70f) / 300f) * 45f;
            float n = 0f, amp = 1f, f = 0.008f;
            for (int o = 0; o < 3; o++) { n += (1f - Mathf.Abs(Mathf.PerlinNoise(p.x * f + 17f, p.y * f + 5f) * 2f - 1f)) * amp; amp *= 0.5f; f *= 2.3f; }
            return rise * (0.45f + 0.75f * n / 1.75f) + (d > 8f ? 2f : 0f);
        }

        /// <summary>Versão do Play: cada etapa num quadro, vapor fatiado pelo orçamento.</summary>
        private IEnumerator BuildFxAsync(Stopwatch sw)
        {
            sw.Restart(); BuildGodRays(); WorstSliceMs = Mathf.Max(WorstSliceMs, (float)sw.Elapsed.TotalMilliseconds); yield return null;
            sw.Restart(); var ie = BuildEdgeSteps(sw); while (ie.MoveNext()) yield return null;
            WorstSliceMs = Mathf.Max(WorstSliceMs, (float)sw.Elapsed.TotalMilliseconds); yield return null;
            sw.Restart(); var it = BuildSteamSteps(sw); while (it.MoveNext()) yield return null;
            WorstSliceMs = Mathf.Max(WorstSliceMs, (float)sw.Elapsed.TotalMilliseconds);
        }

        private void BuildFx(bool immediate)
        {
            BuildGodRays(); BuildEdge(); BuildSteam();
            if (immediate && _steam != null)
            {
                // capturas fora do Play: pré-aquece o vapor em todas as margens
                foreach (var b in _banks) EmitSteam(b, 6);
                _steam.Simulate(2.5f, true, false, false);
            }
        }
    }
}
