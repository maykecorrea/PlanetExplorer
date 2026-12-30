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
        public const string ShaderRealisticTerrain = "PlanetDiscover/VaelMora/PD_VaelMoraRealisticTerrain";
        public const string ShaderTerrain = "PlanetDiscover/VaelMora/MapTerrain";
        public const string ShaderAcid = "PlanetDiscover/VaelMora/AcidRiver";
        public const string ShaderGodRay = "PlanetDiscover/VaelMora/GodRay";
        private const string ShaderRealisticTerrainResource = "Shaders/VaelMoraMap/PD_VaelMoraRealisticTerrain";
        private const string ShaderTerrainResource = "Shaders/VaelMoraMap/VM_MapTerrain";
        private const string ShaderAcidResource = "Shaders/VaelMoraMap/VM_AcidRiver";
        private const string ShaderGodRayResource = "Shaders/VaelMoraMap/VM_GodRay";
        private const string LayerDir = "Textures/VaelMoraMap/T_Map_Layer_";
        private const int SplatMapResolution = 1024;

        private Texture2D _control0Tex;
        private Texture2D _control1Tex;
        private Material _terrainMat;

        public int GodRays { get; private set; }
        public int SteamBanks => _banks.Count;
        public int DriveSurfacePropsSpawned { get; private set; }

        public static void EnableCameraFeatures(Camera cam)
        {
            if (cam == null) return;
            var cd = cam.GetComponent<UniversalAdditionalCameraData>(); if (cd == null) return;
            cd.renderPostProcessing = true; cd.requiresDepthTexture = true; cd.requiresColorTexture = true; // refração/profundidade do ácido, feixes suaves
        }

        // ------------------------------------------------------------------ terreno
        private bool DressTerrainShader(Transform gt, Mesh mesh, Color[] oldCol)
        {
            if (TryDressRealisticTerrainShader(gt, mesh, oldCol))
                return true;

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
            _terrainMat = m;
            gt.GetComponent<MeshRenderer>().sharedMaterial = m;
            Log.Add("terreno: shader de camadas fallback (musgo/pedra/areia) com dica por região");
            return true;
        }

        private bool TryDressRealisticTerrainShader(Transform gt, Mesh mesh, Color[] oldCol)
        {
            var sh = Resources.Load<Shader>(ShaderRealisticTerrainResource) ?? Shader.Find(ShaderRealisticTerrain);
            var mossTex = Resources.Load<Texture2D>(LayerDir + "moss");
            if (sh == null || mossTex == null) return false;

            float worldOrigin = VaelMoraLayout.OuterWorldOrigin;
            float worldSize = VaelMoraLayout.OuterWorldSize;
            var v = mesh.vertices;
            var wp = gt.localToWorldMatrix;
            var uv = new Vector2[v.Length];
            var col = new Color[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var w = wp.MultiplyPoint3x4(v[i]);
                uv[i] = new Vector2(Mathf.Clamp01((w.x - worldOrigin) / worldSize), Mathf.Clamp01((w.z - worldOrigin) / worldSize));
                var c = GroundTint(w.x, w.z, oldCol[i], false);
                c.a = 1f;
                col[i] = c;
            }
            mesh.uv = uv;
            mesh.colors = col;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();

            BuildTerrainSplatMaps(worldOrigin, worldSize);

            var sandTex = Resources.Load<Texture2D>(LayerDir + "sand") ?? mossTex;
            var stoneTex = Resources.Load<Texture2D>(LayerDir + "stone") ?? sandTex;
            var basaltTex = Resources.Load<Texture2D>("Textures/PBR/ground_rock") ?? stoneTex;
            var acidMudTex = Resources.Load<Texture2D>("Textures/PBR/ground_mud") ?? mossTex;
            var crystalLeafTex = Resources.Load<Texture2D>("Textures/PBR/ground_crystal") ?? mossTex;

            var mossN = Resources.Load<Texture2D>(LayerDir + "moss_N");
            var sandN = Resources.Load<Texture2D>(LayerDir + "sand_N");
            var stoneN = Resources.Load<Texture2D>(LayerDir + "stone_N");
            var basaltN = Resources.Load<Texture2D>("Textures/PBR/ground_rock_normal") ?? stoneN;
            var acidMudN = Resources.Load<Texture2D>("Textures/PBR/ground_mud_normal") ?? mossN;
            var crystalLeafN = Resources.Load<Texture2D>("Textures/PBR/ground_crystal_normal") ?? mossN;

            var mat = new Material(sh) { name = "VM_RealisticTerrain_AAA" };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mossTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Control0")) mat.SetTexture("_Control0", _control0Tex);
            if (mat.HasProperty("_Control1")) mat.SetTexture("_Control1", _control1Tex);

            void BindLayer(int idx, Texture2D diff, Texture2D norm, Color tint, float scale, float smoothness)
            {
                string prefix = "_Layer" + idx;
                if (diff != null && mat.HasProperty(prefix + "Map")) mat.SetTexture(prefix + "Map", diff);
                if (norm != null && mat.HasProperty(prefix + "Normal")) mat.SetTexture(prefix + "Normal", norm);
                if (mat.HasProperty(prefix + "Tint")) mat.SetColor(prefix + "Tint", tint);
                if (mat.HasProperty(prefix + "Scale")) mat.SetFloat(prefix + "Scale", scale);
                if (mat.HasProperty(prefix + "Smoothness")) mat.SetFloat(prefix + "Smoothness", smoothness);
            }

            BindLayer(0, mossTex,        mossN,        new Color(0.36f, 0.52f, 0.34f, 1f), 5.5f, 0.16f); // Emerald Moss (desaturated for warm/cool contrast)
            BindLayer(1, sandTex,        sandN,        new Color(0.84f, 0.73f, 0.54f, 1f), 5.0f, 0.18f); // Wreckage Sand / Coastal Gravel (warm ochre)
            BindLayer(2, stoneTex,       stoneN,       new Color(0.80f, 0.75f, 0.64f, 1f), 4.6f, 0.28f); // Ancient Anu Flagstone (warm limestone)
            BindLayer(3, basaltTex,      basaltN,      new Color(0.32f, 0.35f, 0.38f, 1f), 6.8f, 0.36f); // Wet Dark Basalt (triplanar + dual-scale)
            BindLayer(4, acidMudTex,     acidMudN,     new Color(0.22f, 0.38f, 0.31f, 1f), 4.8f, 0.50f); // Iridescent Acid Mud (capped <= 0.62)
            BindLayer(5, crystalLeafTex, crystalLeafN, new Color(0.30f, 0.66f, 0.64f, 1f), 4.2f, 0.42f); // Crystal Leaf Litter

            if (mat.HasProperty("_AcidLevelY")) mat.SetFloat("_AcidLevelY", VaelMoraWorldBuilder.AcidSurfaceY);
            if (mat.HasProperty("_VertexTintStrength")) mat.SetFloat("_VertexTintStrength", 0.16f);

            _terrainMat = mat;
            gt.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Log.Add($"terreno: PD_VaelMoraRealisticTerrain (6 camadas + splatmap {SplatMapResolution}x{SplatMapResolution})");
            return true;
        }

        private void BuildTerrainSplatMaps(float worldOrigin, float worldSize)
        {
            if (_control0Tex != null) Object.DestroyImmediate(_control0Tex);
            if (_control1Tex != null) Object.DestroyImmediate(_control1Tex);

            int res = SplatMapResolution;
            _control0Tex = new Texture2D(res, res, TextureFormat.RGBA32, mipChain: false, linear: true)
            {
                name = "VM_Terrain_Control0",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            _control1Tex = new Texture2D(res, res, TextureFormat.RGBA32, mipChain: false, linear: true)
            {
                name = "VM_Terrain_Control1",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var p0 = new Color32[res * res];
            var p1 = new Color32[res * res];
            float inv = 1f / (res - 1);
            float worldMax = worldOrigin + worldSize;
            const float step = 2.0f;

            for (int iz = 0; iz < res; iz++)
            {
                float wz = worldOrigin + iz * inv * worldSize;
                int row = iz * res;
                for (int ix = 0; ix < res; ix++)
                {
                    float wx = worldOrigin + ix * inv * worldSize;
                    float h = VaelMoraTerrainSculptRules.SampleVaelMoraSurfaceHeight(wx, wz);
                    float hL = VaelMoraTerrainSculptRules.SampleVaelMoraSurfaceHeight(Mathf.Max(worldOrigin, wx - step), wz);
                    float hR = VaelMoraTerrainSculptRules.SampleVaelMoraSurfaceHeight(Mathf.Min(worldMax, wx + step), wz);
                    float hD = VaelMoraTerrainSculptRules.SampleVaelMoraSurfaceHeight(wx, Mathf.Max(worldOrigin, wz - step));
                    float hU = VaelMoraTerrainSculptRules.SampleVaelMoraSurfaceHeight(wx, Mathf.Min(worldMax, wz + step));
                    float dhdx = (hR - hL) / (2f * step);
                    float dhdz = (hU - hD) / (2f * step);
                    float grad = Mathf.Sqrt(dhdx * dhdx + dhdz * dhdz);
                    float slope01 = Mathf.Clamp01(1f - 1f / Mathf.Sqrt(1f + grad * grad));

                    VaelMoraTerrainSculptRules.ComputeVaelMoraSoilWeights(
                        wx, wz, h, slope01,
                        out float wMoss, out float wSand, out float wStone,
                        out float wBasalt, out float wAcidMud, out float wCrystalLeaf);

                    p0[row + ix] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(wMoss * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(wSand * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(wStone * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(wBasalt * 255f), 0, 255));
                    p1[row + ix] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(wAcidMud * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(wCrystalLeaf * 255f), 0, 255),
                        0,
                        255);
                }
            }

            _control0Tex.SetPixels32(p0);
            _control0Tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            _control1Tex.SetPixels32(p1);
            _control1Tex.Apply(updateMipmaps: false, makeNoLongerReadable: false);
        }

        // dica de camada por região: x = areia, y = musgo (pedra = resto); wet = borda do ácido
        private static readonly (string id, float sand, float moss)[] Hints =
        {
            ("margem", 0.75f, 0.05f), ("portao", 0.35f, 0.1f), ("bosque", 0.05f, 0.85f), ("clareira", 0.0f, 0.9f), ("clareira_acesso", 0.05f, 0.7f),
            ("ruinas", 0.25f, 0.15f), ("templo", 0.1f, 0.05f), ("covil", 0.05f, 0.0f), ("abismo", 0.3f, 0.45f),
            ("atol", 0.55f, 0.25f), ("fiorde", 0.12f, 0.45f), ("delta", 0.32f, 0.52f),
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
                (wx, wz) => VaelMoraWorldBuilder.TerrainHeight(wx, wz),
                anchorPosProvider: () =>
                {
                    var ctrl = Object.FindFirstObjectByType<VaelMoraSceneRuntimeController>();
                    if (ctrl != null && ctrl.Hero != null) return ctrl.Hero.position;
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
            const float origin = VaelMoraLayout.OuterWorldOrigin;
            const float S = VaelMoraLayout.OuterWorldSize;
            const float half = S * 0.5f;
            var center = new Vector2(origin + half, origin + half);
            const int ring = 220; float[] dist = { 0f, 8f, 20f, 36f, 58f, 85f, 120f, 170f, 260f, 420f, 700f };
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var cols = new List<Color>(); var hint = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i < ring; i++)
            {
                float a = i * Mathf.PI * 2f / ring; var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float k = half / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.y)); var edge = center + dir * k;
                for (int r = 0; r < dist.Length; r++)
                {
                    var p = edge + dir * dist[r];
                    float y = r == 0 ? GroundY(new VmVec2(Mathf.Clamp(p.x, origin + 1f, origin + S - 1f), Mathf.Clamp(p.y, origin + 1f, origin + S - 1f))) - 1.5f : EdgeHeight(p, dist[r]);
                    verts.Add(new Vector3(p.x, y, p.y));
                    uvs.Add(new Vector2(Mathf.Clamp01((p.x - origin) / S), Mathf.Clamp01((p.y - origin) / S)));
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
            var mesh = new Mesh { name = "VM_MapEdgeSkirt" }; mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetColors(cols); mesh.SetUVs(1, hint); mesh.SetTriangles(tri, 0);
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
                float k = half / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.y)); var p = center + dir * (k + 46f + (float)rng.NextDouble() * 50f);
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

        // ------------------------------------------------------------------ DriveKit Ambiente Fase 2 (10 habitats + ClearingChasm + GateIsland)
        private readonly Dictionary<string, GameObject> _drivePrefabs = new Dictionary<string, GameObject>(System.StringComparer.Ordinal);

        private void BuildDriveEnvironmentKitSurfaceDressing()
        {
            if (_root == null || _root.Find("15_DriveKit_Surface_AAA") != null) return;

            var kitRoot = new GameObject("15_DriveKit_Surface_AAA").transform;
            kitRoot.SetParent(_root, false);
            DriveSurfacePropsSpawned = 0;

            var rng = new System.Random(202612);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            var groupCache = new Dictionary<string, Transform>(System.StringComparer.Ordinal);
            Transform Group(string key)
            {
                if (groupCache.TryGetValue(key, out var g)) return g;
                g = new GameObject(key).transform;
                g.SetParent(kitRoot, false);
                groupCache[key] = g;
                return g;
            }

            GameObject LoadDrivePrefab(string id)
            {
                if (_drivePrefabs.TryGetValue(id, out var cached)) return cached;
                if (!VaelMoraPhase2DriveAssetCatalog.TryGet(id, out var spec))
                {
                    _drivePrefabs[id] = null;
                    return null;
                }
                var pf = Resources.Load<GameObject>(VaelMoraPhase2DriveAssetCatalog.GetResourcePath(spec.Id));
                _drivePrefabs[id] = pf;
                return pf;
            }

            bool IsSmallFlora(string id) =>
                id == "vm_moss_carpet" || id == "vm_grass_medium_01" || id == "vm_grass_acid_reed"
                || id == "vm_fern_02" || id == "vm_fern_clump" || id == "vm_flower_bio"
                || id == "vm_flower_glass_lily" || id == "vm_flower_periwinkle" || id == "vm_lupine_bush";

            bool IsKeepClear(VmVec2 p, float minGolden, bool allowWater, bool allowChasmRim)
            {
                if (p.X < VaelMoraLayout.OuterWorldOrigin + 24f || p.Z < VaelMoraLayout.OuterWorldOrigin + 24f
                    || p.X > VaelMoraLayout.OuterWorldMax - 24f || p.Z > VaelMoraLayout.OuterWorldMax - 24f) return false;
                if (!allowChasmRim && VaelMoraLayout.ClearingChasm.Contains(p)) return false;
                if (VaelMoraLayout.IsOnBridge(p, true)) return false;
                if (!allowWater && VaelMoraLayout.IsAcidWater(p, false)) return false;
                if (VaelMoraLayout.IsInsideSerpentSanctuary(p, 2.5f)) return false;

                if (VmVec2.Distance(p, VaelMoraLayout.PlayerSpawn) < 12f) return false;
                if (VmVec2.Distance(p, VaelMoraLayout.LandingShip) < 16f) return false;
                if (VmVec2.Distance(p, VaelMoraLayout.RestPoint) < 8.5f) return false;
                if (VmVec2.Distance(p, VaelMoraLayout.ScannerOutpost) < 8.5f) return false;
                if (VmVec2.Distance(p, VaelMoraLayout.AureliaEncounterSpot) < 9.5f) return false;
                if (VmVec2.Distance(p, VaelMoraLayout.TempleHallCenter) < 26f) return false;
                if (VmVec2.Distance(p, VaelMoraLayout.GiantTreeArena) < 22f) return false;
                if (VmVec2.Distance(p, VaelMoraLayout.RuinsPrismPedestal) < 8f) return false;
                if (VmVec2.Distance(p, VaelMoraLayout.RuinsHouseCheckpoint) < 7f) return false;
                if (VmVec2.Distance(p, VaelMoraLayout.AbyssDivePoint) < 7f) return false;

                var shrines = VaelMoraLayout.GetLoreShrines();
                for (int i = 0; i < shrines.Count; i++)
                    if (VmVec2.Distance(p, new VmVec2(shrines[i].PosX, shrines[i].PosZ)) < 6f) return false;

                return VaelMoraMapPlan.DistanceToGoldenPaths(p) >= minGolden;
            }

            void Spawn(string group, string id, float x, float z, float yaw, float scale, float embed = 0.08f,
                bool allowWater = false, bool allowChasmRim = false, float minGolden = 5.5f, float pitch = 0f, float roll = 0f, float? forceY = null)
            {
                var p = new VmVec2(x, z);
                if (!forceY.HasValue && !IsKeepClear(p, minGolden, allowWater, allowChasmRim)) return;
                var pf = LoadDrivePrefab(id);
                if (pf == null) return;

                var go = Object.Instantiate(pf, Group(group), false);
                go.name = "DK_" + id;
                // Nenhum colisor bloqueante nos adereços DriveKit (mantém pontes, trilhas, spawn e altares 100% livres)
                foreach (var col in go.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(col);

                float nativeBoost = id == "vm_rock_07" ? 8.5f
                    : id == "vm_rock_09" ? 14f
                    : id == "vm_moss_carpet" ? 9f
                    : id == "vm_mossy_arch_bridge" ? 7.5f
                    : 1f;
                float y = forceY.HasValue ? forceY.Value : VaelMoraWorldBuilder.TerrainHeight(x, z) - embed;
                go.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(pitch, yaw, roll));
                go.transform.localScale = Vector3.one * (scale * nativeBoost);

                if (IsSmallFlora(id))
                {
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                DriveSurfacePropsSpawned++;
            }

            void Scatter(string group, string[] ids, VmVec2 center, float rMin, float rMax, int count,
                float sMin, float sMax, float embed = 0.08f, bool allowWater = false, float minGolden = 5.5f)
            {
                int placed = 0;
                for (int t = 0; t < count * 5 && placed < count; t++)
                {
                    double a = rng.NextDouble() * Mathf.PI * 2f;
                    float rr = Mathf.Lerp(rMin, rMax, (float)rng.NextDouble());
                    float x = center.X + (float)System.Math.Cos(a) * rr;
                    float z = center.Z + (float)System.Math.Sin(a) * rr;
                    if (!IsKeepClear(new VmVec2(x, z), minGolden, allowWater, false)) continue;
                    string id = ids[rng.Next(ids.Length)];
                    Spawn(group, id, x, z, R(0f, 360f), R(sMin, sMax), embed: embed, allowWater: allowWater, minGolden: minGolden);
                    placed++;
                }
            }

            // 1) Margem dos Destroços (500, 124) — pier, embarcações naufragadas, lanternas e flora costeira
            var margem = new VmVec2(500f, 124f);
            Spawn("01_Margem", "vm_wooden_pier",     484f, 64f,  15f, 1.05f, embed: 0.12f, allowWater: true, minGolden: 6f);
            Spawn("01_Margem", "vm_sailboat_wreck",  446f, 64f, 132f, 1.15f, embed: 0.18f, allowWater: true, minGolden: 6f);
            Spawn("01_Margem", "vm_harbor_lantern",  492f, 148f,  0f, 1.05f, embed: 0.06f, minGolden: 4.5f);
            Spawn("01_Margem", "vm_harbor_lantern",  508f, 148f, 180f, 1.05f, embed: 0.06f, minGolden: 4.5f);
            Spawn("01_Margem", "vm_rustic_lantern",  472f, 118f, 25f, 1.0f,  embed: 0.05f);
            Spawn("01_Margem", "vm_rustic_lantern",  528f, 122f, 210f, 1.0f, embed: 0.05f);
            Scatter("01_Margem", new[] { "vm_island_tree_01" }, margem, 38f, 96f, 10, 0.9f, 1.3f, embed: 0.12f);
            Scatter("01_Margem", new[] { "vm_rock_07", "vm_rock_moss_set" }, margem, 28f, 98f, 16, 0.8f, 1.5f, embed: 0.25f);
            Scatter("01_Margem", new[] { "vm_grass_medium_01", "vm_fern_clump", "vm_moss_carpet" }, margem, 18f, 94f, 34, 0.9f, 1.45f, embed: 0.04f);

            // 2) GateIsland (500, 500) — lanternas diagonais, arcos musgosos decorativos e musgo/flores
            var gate = VaelMoraLayout.Center;
            for (int i = 0; i < 4; i++)
            {
                float ang = (45f + i * 90f) * Mathf.Deg2Rad;
                Spawn("02_GateIsland", "vm_harbor_lantern",
                    gate.X + Mathf.Cos(ang) * 16.5f, gate.Z + Mathf.Sin(ang) * 16.5f,
                    i * 90f + 45f, 1.15f, embed: 0.04f, minGolden: 3.5f);
            }
            Spawn("02_GateIsland", "vm_mossy_arch_bridge", 500f, 412f,   0f, 0.92f, embed: 0.12f, minGolden: 0f, forceY: VaelMoraWorldBuilder.TerrainHeight(500f, 412f) - 0.15f);
            Spawn("02_GateIsland", "vm_mossy_arch_bridge", 500f, 588f, 180f, 0.92f, embed: 0.12f, minGolden: 0f, forceY: VaelMoraWorldBuilder.TerrainHeight(500f, 588f) - 0.15f);
            Scatter("02_GateIsland", new[] { "vm_flower_periwinkle", "vm_moss_carpet", "vm_rock_moss_set" }, gate, 10f, 18f, 12, 0.85f, 1.25f, embed: 0.06f, minGolden: 3.5f);

            // 3) Bosque de Vidro (316, 504) — salgueiros de vidro, lírios, samambaias, lupines e cristais teal
            var bosque = new VmVec2(316f, 504f);
            Scatter("03_Bosque", new[] { "vm_tree_willow_glass", "vm_willow_tree" }, bosque, 18f, 96f, 18, 0.95f, 1.4f, embed: 0.15f, minGolden: 6.5f);
            Scatter("03_Bosque", new[] { "vm_crystal_cluster_teal" }, bosque, 14f, 88f, 14, 0.85f, 1.45f, embed: 0.10f);
            Scatter("03_Bosque", new[] { "vm_flower_glass_lily", "vm_flower_bio", "vm_fern_02", "vm_fern_clump", "vm_lupine_bush", "vm_moss_carpet" }, bosque, 12f, 96f, 44, 0.85f, 1.45f, embed: 0.04f);

            // 4) Clareira Ancestral (110, 524) + borda rochosa da ravina ClearingChasm (x≈186 e x≈214)
            var clareira = VaelMoraLayout.GiantTreeArena;
            Scatter("04_Clareira", new[] { "vm_banyan_tree", "vm_willow_tree", "vm_tree_willow_glass" }, clareira, 28f, 68f, 14, 1.0f, 1.45f, embed: 0.15f, minGolden: 6.5f);
            Scatter("04_Clareira", new[] { "vm_fern_02", "vm_flower_glass_lily", "vm_rock_moss_set" }, clareira, 24f, 66f, 24, 0.85f, 1.35f, embed: 0.08f);
            Spawn("04_Clareira", "vm_waterfall_cascade", 48f, 542f, 90f, 1.35f, embed: 0.35f);
            for (float cz = 40f; cz <= 960f; cz += 52f)
            {
                if (Mathf.Abs(cz - 516f) < 34f) continue; // mantém livre a Ponte Colossal de Raízes
                Spawn("04_ChasmRim", "vm_mossy_cliff_wall", 184f + R(-2f, 1f), cz,        90f + R(-14f, 14f), R(1.1f, 1.65f), embed: 0.65f, allowChasmRim: true, minGolden: 8f);
                Spawn("04_ChasmRim", "vm_rock_09",          216f + R(-1f, 2f), cz + 18f,  R(0f, 360f),        R(1.2f, 2.0f),  embed: 0.50f, allowChasmRim: true, minGolden: 8f);
                Spawn("04_ChasmRim", "vm_rock_moss_set",    185f + R(-2f, 1f), cz + 26f,  R(0f, 360f),        R(1.0f, 1.6f),  embed: 0.35f, allowChasmRim: true, minGolden: 8f);
                if (cz < 160f || cz > 860f)
                    Spawn("04_ChasmRim", "vm_mossy_cliff_wall", 218f + R(-1f, 2f), cz + 10f, 270f + R(-14f, 14f), R(1.05f, 1.5f), embed: 0.60f, allowChasmRim: true, minGolden: 8f);
            }

            // 5) Ruínas Afundadas (704, 504) — rotunda, astrolábio, grelhas, arcos musgosos e falésias
            var ruinas = new VmVec2(704f, 504f);
            Spawn("05_Ruinas", "vm_ancient_rotunda",    678f, 476f,  25f, 1.05f, embed: 0.15f, minGolden: 7f);
            Spawn("05_Ruinas", "vm_astrolabe_pedestal", 734f, 512f, 195f, 1.05f, embed: 0.08f, minGolden: 6f);
            Spawn("05_Ruinas", "vm_drain_grate",        692f, 520f,  45f, 1.15f, embed: 0.04f, minGolden: 4.5f);
            Spawn("05_Ruinas", "vm_drain_grate",        718f, 488f, 135f, 1.15f, embed: 0.04f, minGolden: 4.5f);
            Spawn("05_Ruinas", "vm_mossy_arch_bridge",  664f, 536f,  35f, 0.90f, embed: 0.12f, minGolden: 6f);
            Spawn("05_Ruinas", "vm_rustic_lantern",     624f, 506f,   0f, 1.05f, embed: 0.05f);
            Scatter("05_Ruinas", new[] { "vm_mossy_cliff_wall", "vm_rock_moss_set" }, ruinas, 36f, 92f, 14, 0.95f, 1.55f, embed: 0.45f);
            Scatter("05_Ruinas", new[] { "vm_fern_clump", "vm_flower_periwinkle", "vm_lupine_bush" }, ruinas, 16f, 88f, 26, 0.9f, 1.4f, embed: 0.05f);

            // 6) Templo do Pêndulo (500, 864) — arcos externos, rotunda, astrolábio, cascatas e flora periwinkle/lupine
            var templo = VaelMoraLayout.TempleHallCenter;
            Spawn("06_Templo", "vm_ancient_rotunda",    446f, 898f,  45f, 1.10f, embed: 0.18f, minGolden: 7f);
            Spawn("06_Templo", "vm_astrolabe_pedestal", 548f, 836f, 210f, 1.10f, embed: 0.06f, minGolden: 6f);
            Spawn("06_Templo", "vm_waterfall_cascade",  450f, 846f, 115f, 1.25f, embed: 0.30f);
            Spawn("06_Templo", "vm_waterfall_cascade",  552f, 888f, 250f, 1.25f, embed: 0.30f);
            Spawn("06_Templo", "vm_mossy_arch_bridge",  500f, 804f,   0f, 0.95f, embed: 0.10f, minGolden: 0f, forceY: VaelMoraWorldBuilder.TerrainHeight(500f, 804f) - 0.12f);
            Spawn("06_Templo", "vm_harbor_lantern",     488f, 822f,   0f, 1.10f, embed: 0.05f, minGolden: 3.5f);
            Spawn("06_Templo", "vm_harbor_lantern",     512f, 822f, 180f, 1.10f, embed: 0.05f, minGolden: 3.5f);
            Scatter("06_Templo", new[] { "vm_flower_periwinkle", "vm_lupine_bush", "vm_moss_carpet", "vm_fern_02" }, templo, 38f, 76f, 26, 0.9f, 1.4f, embed: 0.06f);

            // 7) Covil da Serpente (856, 796) — apenas encosta basáltica externa (NUNCA dentro do santuário plano!)
            var covil = new VmVec2(856f, 796f);
            Scatter("07_CovilOuter", new[] { "vm_mossy_cliff_wall", "vm_rock_09", "vm_rock_07" }, covil, 82f, 148f, 18, 1.15f, 1.85f, embed: 0.65f, minGolden: 6.5f);
            Spawn("07_CovilOuter", "vm_cave_grotto_arch", 792f, 676f,  29f, 1.35f, embed: 0.35f, minGolden: 4.5f);
            Spawn("07_CovilOuter", "vm_acid_waterfall_a", 928f, 728f, 240f, 1.25f, embed: 0.30f);

            // 8) Abismo Submerso (810, 200) — arco da gruta, cascatas ácidas, juncos, píer e cristais
            var abismo = VaelMoraLayout.AbyssLagoonCenter;
            Spawn("08_Abismo", "vm_cave_grotto_arch", 748f, 262f, 135f, 1.25f, embed: 0.25f, allowWater: true, minGolden: 4f);
            Spawn("08_Abismo", "vm_acid_waterfall_a", 862f, 256f, 225f, 1.30f, embed: 0.30f, allowWater: true);
            Spawn("08_Abismo", "vm_wooden_pier",      746f, 244f, 135f, 0.95f, embed: 0.08f, allowWater: true, minGolden: 3.5f);
            Spawn("08_Abismo", "vm_rustic_lantern",   744f, 238f, 135f, 1.05f, embed: 0.05f, allowWater: true, minGolden: 3.5f);
            Scatter("08_Abismo", new[] { "vm_grass_acid_reed", "vm_flower_glass_lily", "vm_crystal_cluster_teal" }, abismo, 72f, 96f, 28, 0.9f, 1.55f, embed: 0.08f, allowWater: true, minGolden: 4.5f);
            Scatter("08_Abismo", new[] { "vm_rock_moss_set" }, abismo, 80f, 108f, 12, 0.95f, 1.6f, embed: 0.30f, allowWater: false, minGolden: 5f);

            // 9) Habitat Externo: Atol dos Cristais Cantantes (165, 165)
            var atol = new VmVec2(165f, 165f);
            Spawn("09_Atol", "vm_sailboat_wreck", 118f, 136f,  68f, 1.15f, embed: 0.16f, allowWater: true);
            Spawn("09_Atol", "vm_harbor_lantern", 174f, 170f, 220f, 1.10f, embed: 0.06f);
            Scatter("09_Atol", new[] { "vm_island_tree_01", "vm_jacaranda_tree" }, atol, 26f, 108f, 14, 0.95f, 1.38f, embed: 0.14f);
            Scatter("09_Atol", new[] { "vm_crystal_cluster_teal", "vm_rock_07" }, atol, 20f, 112f, 18, 0.9f, 1.6f, embed: 0.18f);
            Scatter("09_Atol", new[] { "vm_flower_glass_lily", "vm_flower_bio", "vm_grass_medium_01", "vm_moss_carpet" }, atol, 16f, 108f, 34, 0.9f, 1.45f, embed: 0.04f);

            // 10) Habitat Externo: Fiorde Nebuloso do Pêndulo (165, 845)
            var fiorde = new VmVec2(165f, 845f);
            Spawn("10_Fiorde", "vm_ancient_rotunda",   142f, 868f,  60f, 1.10f, embed: 0.18f);
            Spawn("10_Fiorde", "vm_mossy_arch_bridge", 190f, 808f,  35f, 1.0f,  embed: 0.16f);
            Spawn("10_Fiorde", "vm_waterfall_cascade", 104f, 882f, 125f, 1.40f, embed: 0.35f);
            Spawn("10_Fiorde", "vm_harbor_lantern",    156f, 836f,  20f, 1.08f, embed: 0.05f);
            Scatter("10_Fiorde", new[] { "vm_banyan_tree", "vm_jacaranda_tree" }, fiorde, 28f, 112f, 14, 0.95f, 1.42f, embed: 0.14f);
            Scatter("10_Fiorde", new[] { "vm_mossy_cliff_wall", "vm_rock_09", "vm_rock_moss_set" }, fiorde, 38f, 118f, 18, 1.0f, 1.7f, embed: 0.45f);
            Scatter("10_Fiorde", new[] { "vm_lupine_bush", "vm_fern_02" }, fiorde, 20f, 106f, 28, 0.9f, 1.4f, embed: 0.05f);

            // 11) Habitat Externo: Delta Bioluminescente Ácido (890, 95)
            var delta = new VmVec2(890f, 95f);
            Spawn("11_Delta", "vm_acid_waterfall_a", 942f, 122f, 260f, 1.25f, embed: 0.28f, allowWater: true);
            Spawn("11_Delta", "vm_drain_grate",      870f, 104f,  15f, 1.15f, embed: 0.04f);
            Spawn("11_Delta", "vm_rustic_lantern",   876f,  86f, 210f, 1.05f, embed: 0.05f);
            Scatter("11_Delta", new[] { "vm_willow_tree" }, delta, 24f, 76f, 8, 0.9f, 1.32f, embed: 0.14f);
            Scatter("11_Delta", new[] { "vm_grass_acid_reed", "vm_crystal_cluster_teal", "vm_flower_bio", "vm_flower_glass_lily", "vm_fern_clump" }, delta, 16f, 82f, 32, 0.9f, 1.5f, embed: 0.06f, allowWater: true);
            Scatter("11_Delta", new[] { "vm_rock_moss_set" }, delta, 26f, 80f, 10, 0.9f, 1.5f, embed: 0.25f);

            // 12) Faixas inter-habitat e anel perimetral (elimina os vazios de 61% com clusters orgânicos de rocha/árvore/ruína/flora)
            string[] bandTrees = { "vm_island_tree_01", "vm_jacaranda_tree", "vm_banyan_tree", "vm_willow_tree", "vm_tree_willow_glass" };
            string[] bandRocks = { "vm_rock_moss_set", "vm_rock_07", "vm_rock_09", "vm_mossy_cliff_wall" };
            string[] bandRuins = { "vm_ancient_rotunda", "vm_astrolabe_pedestal", "vm_mossy_arch_bridge", "vm_rustic_lantern" };
            string[] bandFlora = { "vm_fern_02", "vm_fern_clump", "vm_lupine_bush", "vm_flower_periwinkle", "vm_flower_bio", "vm_grass_medium_01", "vm_moss_carpet" };
            VmVec2[] bandHubs =
            {
                // Faixas oeste (Atol <-> Clareira <-> Fiorde)
                new VmVec2(100f, 340f), new VmVec2(105f, 700f), new VmVec2(60f, 295f), new VmVec2(60f, 665f), new VmVec2(62f, 445f),
                // Faixas sul (Atol <-> Margem <-> Abismo/Delta)
                new VmVec2(335f, 128f), new VmVec2(335f, 275f), new VmVec2(672f, 128f), new VmVec2(656f, 282f),
                // Anel costeiro sul e norte
                new VmVec2(316f, 52f), new VmVec2(500f, 48f), new VmVec2(698f, 54f), new VmVec2(320f, 944f), new VmVec2(680f, 944f),
                // Flancos inter-habitat centrais (longe das estradas douradas e pontes)
                new VmVec2(342f, 350f), new VmVec2(658f, 350f), new VmVec2(352f, 682f), new VmVec2(648f, 682f),
                // Faixas norte (Fiorde <-> Templo <-> Covil)
                new VmVec2(328f, 862f), new VmVec2(316f, 748f), new VmVec2(676f, 892f), new VmVec2(692f, 744f),
                // Perímetro leste (Abismo <-> Ruínas <-> Covil)
                new VmVec2(905f, 365f), new VmVec2(912f, 505f), new VmVec2(908f, 625f), new VmVec2(944f, 272f), new VmVec2(946f, 442f), new VmVec2(946f, 588f),
            };
            for (int h = 0; h < bandHubs.Length; h++)
            {
                var hub = bandHubs[h];
                if (h % 3 == 0)
                    Spawn("12_PerimeterBands", bandRuins[(h / 3) % bandRuins.Length], hub.X, hub.Z, R(0f, 360f), R(0.85f, 1.15f), embed: 0.16f, minGolden: 7.5f);
                Scatter("12_PerimeterBands", bandTrees, hub, 10f, 58f, 3, 0.90f, 1.38f, embed: 0.14f, minGolden: 7.5f);
                Scatter("12_PerimeterBands", bandRocks, hub, 8f, 62f, 3, 0.90f, 1.55f, embed: 0.35f, minGolden: 7.5f);
                Scatter("12_PerimeterBands", bandFlora, hub, 6f, 56f, 5, 0.88f, 1.42f, embed: 0.04f, minGolden: 7.0f);
            }

            // 13) Wilds externos desktop 2000x2000 m ([-500..+1500] fora do distrito histórico [0..1000])
            for (int i = 0; i < 16; i++)
            {
                float ang = (i * (Mathf.PI * 2f) / 16f) + 0.19f;
                float rr = (i % 2 == 0) ? 740f : 860f;
                var outerHub = new VmVec2(
                    VaelMoraLayout.Center.X + Mathf.Cos(ang) * rr,
                    VaelMoraLayout.Center.Z + Mathf.Sin(ang) * rr);
                if (i % 4 == 0)
                    Spawn("13_OuterWilds_2000m", bandRuins[(i / 4) % bandRuins.Length], outerHub.X, outerHub.Z, R(0f, 360f), R(0.95f, 1.3f), embed: 0.18f, minGolden: 7.5f);
                Scatter("13_OuterWilds_2000m", bandTrees, outerHub, 12f, 88f, 3, 0.95f, 1.55f, embed: 0.16f, minGolden: 7.5f);
                Scatter("13_OuterWilds_2000m", bandRocks, outerHub, 10f, 92f, 3, 0.95f, 1.75f, embed: 0.40f, minGolden: 7.5f);
                Scatter("13_OuterWilds_2000m", bandFlora, outerHub, 8f, 76f, 4, 0.90f, 1.48f, embed: 0.05f, minGolden: 7.0f);
            }

            Log.Add($"drivekit superficie: {DriveSurfacePropsSpawned} props nos 10 habitats + faixas perimetrais + wilds 2000m");
        }

        private void OnDestroy()
        {
            if (_control0Tex != null) { Object.DestroyImmediate(_control0Tex); _control0Tex = null; }
            if (_control1Tex != null) { Object.DestroyImmediate(_control1Tex); _control1Tex = null; }
            if (_terrainMat != null) { Object.DestroyImmediate(_terrainMat); _terrainMat = null; }
        }
    }
}
