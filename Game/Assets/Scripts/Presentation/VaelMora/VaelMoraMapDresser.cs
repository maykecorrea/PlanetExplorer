using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Core.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace PlanetDiscover.Presentation.VaelMora
{
    /// <summary>
    /// Mapa da fase 3 com os modelos do Mayke (pasta ASSET, 06/12/2026) por cima do greybox do <see cref="VaelMoraWorldBuilder"/>.
    /// Segue <see cref="VaelMoraMapPlan"/>: carrega os prefabs com Resources.LoadAsync, instancia por chunk com orçamento por quadro
    /// (<see cref="BudgetMs"/>) e liga/desliga chunks pela distância do herói (um por quadro), como o feat/dream-world.
    /// Fora do Play (capturas/testes) monta tudo de uma vez (<see cref="BuildImmediate"/>).
    /// Não mexe na lógica do layout: pontes e trilhas continuam com o colisor do greybox como rede de segurança.
    /// </summary>
    public sealed partial class VaelMoraMapDresser : MonoBehaviour
    {
        public const string GroundDetailTexture = "Textures/VaelMoraMap/T_Map_GroundDetail";
        public const string GroundNormalTexture = "Textures/VaelMoraMap/T_Map_GroundDetail_N";
        public static float BudgetMs = 3f;

        public VaelMoraWorld World { get; private set; }
        public Func<Vector3> Focus;
        public bool Done { get; private set; }
        public int Instantiated { get; private set; }
        public int MissingPrefabs { get; private set; }
        public float WorstSliceMs { get; private set; }
        public float WorstToggleMs { get; private set; }
        public int ChunkToggles { get; private set; }
        public EndlessHorizonVistaController HorizonVista { get; private set; }
        public ProceduralFoliageCarpetController FoliageCarpet { get; private set; }
        public readonly Dictionary<string, Transform> Anchors = new Dictionary<string, Transform>();
        public readonly List<string> Log = new List<string>();

        private Transform _root;
        private readonly Dictionary<string, List<Transform>> _chunkRoots = new Dictionary<string, List<Transform>>();
        private readonly Dictionary<string, bool> _chunkOn = new Dictionary<string, bool>();
        private readonly Dictionary<string, GameObject> _prefabs = new Dictionary<string, GameObject>();
        private Collider _ground;
        private int _toggleCursor;
        private bool _outdoorVistaAllowed = true;

        /// <summary>Gancho único chamado depois de <see cref="VaelMoraWorldBuilder.Build"/>.</summary>
        public static VaelMoraMapDresser Attach(VaelMoraWorld w, Func<Vector3> focus)
        {
            if (w == null) return null;
            var d = w.gameObject.GetComponent<VaelMoraMapDresser>() ?? w.gameObject.AddComponent<VaelMoraMapDresser>();
            d.World = w; d.Focus = focus;
            d.Prepare();
            if (Application.isPlaying) d.StartCoroutine(d.BuildAsync());
            else d.BuildImmediate();
            return d;
        }

        public void SetOutdoorVistaEnabled(bool enabled)
        {
            _outdoorVistaAllowed = enabled;
            if (HorizonVista != null) HorizonVista.SetVistaVisible(enabled);
            if (FoliageCarpet != null) FoliageCarpet.SetCarpetVisible(enabled);
        }

        private void Prepare()
        {
            if (_root != null) return;
            _root = new GameObject("12_Map_MaykeArt").transform; _root.SetParent(World.Root, false);
            var gt = FindDeep(World.SurfaceRoot, "Ground_Terrain_Greybox");
            _ground = gt != null ? gt.GetComponent<Collider>() : null;
            Physics.SyncTransforms();
            HideGreybox();
            DressGround(gt);
            DressAtmosphere();
            BuildGroundFoliageAndTimberWalkways();
            BuildDriveEnvironmentKitSurfaceDressing();
            BuildVaelMoraBossArenasDressing();
            BuildAnchors();
        }

        // ------------------------------------------------------------------ greybox substituído pela arte
        private void HideGreybox()
        {
            var s = World.SurfaceRoot;
            foreach (var id in new[] { "ponte_norte", "ponte_sul", "ponte_leste", "ponte_oeste" }) HideRenderers(FindDeep(s, "Bridge_" + id), false);
            HideRenderers(FindDeep(s, "RootBridge_ponte_raizes_clareira"), false);
            var br = FindDeep(s, "11_Bridges_And_Routes");
            if (br != null) foreach (Transform t in br) if (t.name.StartsWith("Root_", StringComparison.Ordinal)) HideRenderers(t, false);
            HideRenderers(FindDeep(s, "RaisedRootTrail_flanco_raizes_bosque"), false);
            HideRenderers(FindDeep(s, "Scanner_Mast"), false);
            HideRenderers(FindDeep(s, "Glass_Tree_Through_Drone"), false);
            var m = FindDeep(s, "Zone1_MargemDosDestrocos");
            if (m != null) foreach (Transform t in m) if (t.name.StartsWith("Wreck_", StringComparison.Ordinal)) HideRenderers(t, true);
            // Covil: colunas cilíndricas de basalto e convés liso da Passagem Partida viram arte (lajes/colunas do Mayke);
            // desliga também os colisores greybox para o herói não flutuar acima das lajes nem bater em colunas invisíveis.
            var cov = FindDeep(s, "Zone6_CovilDaSerpente") ?? FindDeep(s, "BrokenPassage_passagem_ruinas_covil")?.parent;
            HideRenderers(FindDeep(s, "BrokenPassage_passagem_ruinas_covil"), true);
            if (cov != null) foreach (var t in cov.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("BrokenColumn_", StringComparison.Ordinal)) HideRenderers(t, true);
            // Templo: paredes/pórticos em cubo escondidos atrás da fachada de arcos — colisores continuam (o enigma não muda).
            var tz = FindDeep(s, "Zone4_TemploDoPendulo"); var tw = tz != null ? FindDeep(tz, "Wall_0")?.parent : null;
            if (tw != null) foreach (Transform t in tw)
                    if (t.name.StartsWith("Wall_", StringComparison.Ordinal) || t.name.StartsWith("Portico_", StringComparison.Ordinal) || t.name.StartsWith("EastWing_", StringComparison.Ordinal)) HideRenderers(t, false);
            // Arte do Mayke no slot do Scanner: o modelo já tem antena e holo — o mastro procedural fica só como ponto de interação.
            var sc = FindDeep(s, "ART_scanner_outpost");
            if (sc != null) VaelMoraVisuals.FitHeight(sc.gameObject, 4.6f);
        }

        private static void HideRenderers(Transform t, bool alsoColliders)
        {
            if (t == null) return;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            if (alsoColliders) foreach (var c in t.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        }

        /// <summary>Terreno: UV planar (8 m) + detalhe de rocha/grão procedural multiplicado pela cor da zona (shader com cor de vértice).</summary>
        private void DressGround(Transform gt)
        {
            if (gt == null) return;
            var mf = gt.GetComponent<MeshFilter>(); var mr = gt.GetComponent<MeshRenderer>();
            if (mf == null || mr == null || mf.sharedMesh == null) return;
            var tex = Resources.Load<Texture2D>(GroundDetailTexture);
            if (tex == null) { Log.Add("ground: sem T_Map_GroundDetail (fica a cor da zona)"); return; }
            var mesh = mf.sharedMesh; var v = mesh.vertices; var uv = new Vector2[v.Length];
            for (int i = 0; i < v.Length; i++) uv[i] = new Vector2(v[i].x / 9f, v[i].z / 9f);
            mesh.uv = uv;
            var col = mesh.colors; if (col == null || col.Length != v.Length) { col = new Color[v.Length]; for (int i = 0; i < col.Length; i++) col[i] = Color.gray; }
            var wp = gt.localToWorldMatrix;
            if (DressTerrainShader(gt, mesh, col)) return; // shader de camadas (round 2); abaixo fica o caminho antigo como reserva
            for (int i = 0; i < v.Length; i++) { var w = wp.MultiplyPoint3x4(v[i]); col[i] = GroundTint(w.x, w.z, col[i]); }
            mesh.colors = col; mesh.RecalculateTangents();
            var mat = new Material(mr.sharedMaterial) { name = "VM_GroundDetail" };
            mat.SetTexture("_BaseMap", tex); mat.SetColor("_BaseColor", new Color(1.12f, 1.12f, 1.12f, 1f));
            var nrm = Resources.Load<Texture2D>(GroundNormalTexture);
            if (nrm != null) { mat.SetTexture("_BumpMap", nrm); mat.SetFloat("_BumpScale", 1f); mat.EnableKeyword("_NORMALMAP"); }
            mat.SetFloat("_Smoothness", 0.18f);
            mr.sharedMaterial = mat;
        }

        // paleta por região (mistura suave pela distância ao centro do chunk) + manchas em ruído + borda úmida escura no ácido
        private static readonly (string id, Color c)[] Palette =
        {
            ("margem", new Color(0.40f, 0.38f, 0.34f)), ("bosque", new Color(0.20f, 0.30f, 0.29f)), ("clareira", new Color(0.20f, 0.30f, 0.20f)),
            ("clareira_acesso", new Color(0.22f, 0.30f, 0.25f)), ("ruinas", new Color(0.42f, 0.40f, 0.37f)), ("templo", new Color(0.48f, 0.46f, 0.43f)),
            ("covil", new Color(0.25f, 0.24f, 0.28f)), ("abismo", new Color(0.20f, 0.29f, 0.27f)), ("portao", new Color(0.38f, 0.39f, 0.37f)),
            ("atol", new Color(0.28f, 0.42f, 0.46f)), ("fiorde", new Color(0.32f, 0.36f, 0.42f)), ("delta", new Color(0.20f, 0.34f, 0.26f)),
        };
        public static Color GroundTint(float x, float z, Color old, bool wetDarken = true)
        {
            var p = new VmVec2(x, z);
            Color acc = new Color(0.28f, 0.31f, 0.29f) * 0.35f; float wsum = 0.35f;
            foreach (var e in Palette)
            {
                var ch = VaelMoraMapPlan.GetChunk(e.id); if (ch == null) continue;
                float d = VmVec2.Distance(p, ch.Center) / (ch.Radius * 1.25f); float w = Mathf.Clamp01(1f - d); w *= w * 3f;
                acc += e.c * w; wsum += w;
            }
            var c = acc / wsum;
            float n = Mathf.PerlinNoise(x * 0.035f + 11.3f, z * 0.035f + 4.7f), n2 = Mathf.PerlinNoise(x * 0.11f, z * 0.11f);
            c *= 0.82f + 0.3f * n + 0.12f * n2;
            c = Color.Lerp(c, new Color(c.r * 0.8f, c.g * 0.92f, c.b * 1.05f), Mathf.Clamp01(n2 * 1.4f - 0.5f)); // véus violeta/ciano
            if (VaelMoraLayout.IsAcidWater(p)) return old * 0.55f;
            bool wet = false; for (int k = 0; k < 8 && !wet; k++) { float a = k * Mathf.PI / 4f; wet = VaelMoraLayout.IsAcidWater(new VmVec2(x + Mathf.Cos(a) * 4f, z + Mathf.Sin(a) * 4f)); }
            if (wet && wetDarken) c = new Color(c.r * 0.55f, c.g * 0.7f, c.b * 0.62f);
            float lum = old.r * 0.3f + old.g * 0.59f + old.b * 0.11f; if (lum < 0.08f) c *= 0.35f; // ravina/fundos escuros continuam escuros
            c.a = 1f; return c;
        }

        // ------------------------------------------------------------------ atmosfera: horizonte sem fim AAA + névoa única alinhada ao SceneRuntimeController
        public static readonly Color SurfaceFogDefault = new Color(0.54f, 0.70f, 0.60f);
        public static readonly Color MapFog = SurfaceFogDefault;
        public const float MapFogStart = 120f;
        public const float MapFogEnd = 920f;
        private Volume _volume;
        private VaelMoraSceneRuntimeController _runtimeCtrl;
        private void DressAtmosphere()
        {
            _runtimeCtrl = World != null ? World.GetComponentInParent<VaelMoraSceneRuntimeController>() : null;

            HorizonVista = EndlessHorizonVistaController.Attach(
                _root,
                EndlessHorizonBiome.Phase2_VaelMoraEmeraldValley,
                new Vector3(VaelMoraLayout.Center.X, 0f, VaelMoraLayout.Center.Z),
                applySkybox: true,
                addSkyFillLight: true);

            if (RenderSettings.skybox == null)
            {
                var sky = Shader.Find("Skybox/Procedural");
                if (sky != null)
                {
                    var m = new Material(sky) { name = "VM_Map_SkyDusk" };
                    m.SetColor("_SkyTint", new Color(0.92f, 0.52f, 0.86f)); m.SetColor("_GroundColor", new Color(0.30f, 0.32f, 0.40f));
                    m.SetFloat("_AtmosphereThickness", 1.02f); m.SetFloat("_Exposure", 0.95f); m.SetFloat("_SunSize", 0.035f);
                    RenderSettings.skybox = m;
                }
            }
            if (_runtimeCtrl == null)
                ApplyFog();
            if (!DressAcidShader())
            {
                var acid = FindDeep(World.SurfaceRoot, "Acid_River_Surface");
                var am = acid != null ? acid.GetComponent<Renderer>()?.sharedMaterial : null;
                if (am != null)
                    RealisticWaterSurfaceLibrary.ApplyColorPalette(am, RealisticWaterPreset.VaelMoraEmeraldGreen);
            }
            if (_runtimeCtrl == null)
            {
                // Fallback exclusivamente para capturas/testes sem VaelMoraSceneRuntimeController (prioridade 0.5 < 1.0)
                var vgo = new GameObject("Map_GlobalVolume"); vgo.transform.SetParent(_root, false);
                _volume = vgo.AddComponent<Volume>(); _volume.isGlobal = true; _volume.priority = 0.5f;
                var prof = ScriptableObject.CreateInstance<VolumeProfile>();
                var tm = prof.Add<Tonemapping>(true); tm.mode.value = TonemappingMode.ACES;
                var ca = prof.Add<ColorAdjustments>(true); ca.postExposure.value = -0.02f; ca.contrast.value = 7f; ca.saturation.value = 4f;
                var bl = prof.Add<Bloom>(true); bl.threshold.value = EnchantedLookRules.CaveBloomThreshold; bl.intensity.value = 0.28f * GameSettingsManager.BloomIntensityScale; bl.scatter.value = EnchantedLookRules.CaveBloomScatter;
                var vg = prof.Add<Vignette>(true); vg.intensity.value = 0.14f; vg.color.value = new Color(0.05f, 0.03f, 0.08f);
                var smh = prof.Add<ShadowsMidtonesHighlights>(true); smh.shadows.value = new Vector4(0.92f, 0.9f, 1.08f, 0f); smh.highlights.value = new Vector4(1.04f, 1f, 0.96f, 0f);
                _volume.sharedProfile = prof;
            }
            foreach (var cam in Camera.allCameras)
            {
                if (cam != null && cam.farClipPlane < EndlessHorizonVistaRules.MinFarClipMeters)
                    cam.farClipPlane = EndlessHorizonVistaRules.MinFarClipMeters;
                EnableCameraFeatures(cam);
            }
        }

        private void BuildGroundFoliageAndTimberWalkways()
        {
            float SampleY(float x, float z) => VaelMoraWorldBuilder.TerrainHeight(x, z);
            var spawn = VaelMoraLayout.PlayerSpawn;
            var center = VaelMoraLayout.Center;
            var pSouth = VaelMoraLayout.GetRoute("ponte_sul")?.Shape.B ?? new VmVec2(center.X, center.Z - 74f);
            var pNorth = VaelMoraLayout.GetRoute("ponte_norte")?.Shape.B ?? new VmVec2(center.X, center.Z + 74f);
            var pEast = VaelMoraLayout.GetRoute("ponte_leste")?.Shape.B ?? new VmVec2(center.X + 74f, center.Z);
            var pWest = VaelMoraLayout.GetRoute("ponte_oeste")?.Shape.B ?? new VmVec2(center.X - 74f, center.Z);

            // 1) Decks & passarelas rústicas de madeira envelhecida com saia suave de terra/musgo
            var walkwaysRoot = new GameObject("VM_TimberWalkways_AAA");
            walkwaysRoot.transform.SetParent(_root, false);

            WeatheredTimberWalkwayBuilder.BuildBoardwalk(
                walkwaysRoot.transform,
                "VM_Boardwalk_MargemArrival",
                new Vector3(spawn.X, 0f, spawn.Z + 7.5f),
                new Vector3(spawn.X, 0f, spawn.Z + 18.5f),
                widthMeters: 4.0f,
                GroundCarpetBiome.VaelMoraEmerald,
                SampleY,
                addLowRailings: true,
                addEndAprons: true,
                addSideAprons: true,
                addWalkableCollider: false,
                deckElevationAboveGround: 0.05f);

            WeatheredTimberWalkwayBuilder.BuildBoardwalk(
                walkwaysRoot.transform,
                "VM_Boardwalk_ShoreLookout",
                new Vector3(spawn.X - 13.5f, 0f, spawn.Z + 6.0f),
                new Vector3(spawn.X - 21.5f, 0f, spawn.Z + 14.5f),
                widthMeters: 3.2f,
                GroundCarpetBiome.VaelMoraEmerald,
                SampleY,
                addLowRailings: true,
                addEndAprons: true,
                addSideAprons: true,
                addWalkableCollider: false,
                deckElevationAboveGround: 0.05f);

            // Saias orgânicas de musgo/terra nos encontros das 4 pontes centrais com a margem
            WeatheredTimberWalkwayBuilder.BuildStandaloneSoilApron(walkwaysRoot.transform, "VM_BridgeApron_South", new Vector3(pSouth.X, 0f, pSouth.Z - 0.5f), Vector3.forward, 8.2f, GroundCarpetBiome.VaelMoraEmerald, SampleY);
            WeatheredTimberWalkwayBuilder.BuildStandaloneSoilApron(walkwaysRoot.transform, "VM_BridgeApron_North", new Vector3(pNorth.X, 0f, pNorth.Z + 0.5f), Vector3.back, 8.2f, GroundCarpetBiome.VaelMoraEmerald, SampleY);
            WeatheredTimberWalkwayBuilder.BuildStandaloneSoilApron(walkwaysRoot.transform, "VM_BridgeApron_East", new Vector3(pEast.X + 0.5f, 0f, pEast.Z), Vector3.left, 8.2f, GroundCarpetBiome.VaelMoraEmerald, SampleY);
            WeatheredTimberWalkwayBuilder.BuildStandaloneSoilApron(walkwaysRoot.transform, "VM_BridgeApron_West", new Vector3(pWest.X - 0.5f, 0f, pWest.Z), Vector3.right, 8.2f, GroundCarpetBiome.VaelMoraEmerald, SampleY);

            // 2) Tapete GPU-instanciado AAA de grama multi-lâmina, samambaias, pedras musgosas e seixos (~1960m para mundo aberto 2000x2000)
            float carpetSpan = Mathf.Max(468f, VaelMoraLayout.OuterWorldSize - 40f);
            FoliageCarpet = ProceduralFoliageCarpetController.AttachAndPopulate(
                _root,
                GroundCarpetBiome.VaelMoraEmerald,
                new Bounds(new Vector3(center.X, 2f, center.Z), new Vector3(carpetSpan, 24f, carpetSpan)),
                SampleY,
                isExcluded: (x, z) =>
                {
                    var p = new VmVec2(x, z);
                    if (VaelMoraLayout.IsAcidWater(p, false) || VaelMoraLayout.IsChasm(p) || VaelMoraLayout.IsOnBridge(p, true)) return true;
                    if (VaelMoraLayout.IsInsideSerpentSanctuary(p, 3f)) return true;
                    if (VmVec2.Distance(p, center) < VaelMoraLayout.GateIslandRadius + 2f) return true;
                    if (VmVec2.Distance(p, spawn) < 5.2f) return true;
                    // Limpo sobre o deck de chegada na Margem
                    if (Mathf.Abs(x - spawn.X) < 2.4f && z >= spawn.Z + 7f && z <= spawn.Z + 19f) return true;
                    // Sem grama no pátio de mármore interno do Templo
                    if (VmVec2.Distance(p, VaelMoraLayout.TempleHallCenter) < 24f) return true;
                    return false;
                },
                localDensityBoost: (x, z) =>
                {
                    // Margens próximas ao rio/lago ganham vegetação ainda mais luxuriante
                    bool nearShore = VaelMoraLayout.IsAcidWater(new VmVec2(x + 6f, z), false)
                        || VaelMoraLayout.IsAcidWater(new VmVec2(x - 6f, z), false)
                        || VaelMoraLayout.IsAcidWater(new VmVec2(x, z + 6f), false)
                        || VaelMoraLayout.IsAcidWater(new VmVec2(x, z - 6f), false);
                    return nearShore ? 1.45f : 1.0f;
                },
                maxTotalInstances: 22000);
        }

        /// <summary>O controlador do Abismo restaura a névoa padrão da superfície ao sair do labirinto; o mapa reaplica a dele.</summary>
        private static bool ColorClose(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.02f;

        public static void ApplyFog()
        {
            RenderSettings.fogColor = MapFog;
            RenderSettings.fogStartDistance = MapFogStart;
            RenderSettings.fogEndDistance = MapFogEnd;
        }

        private void BuildAnchors()
        {
            var ar = new GameObject("13_Map_Anchors").transform; ar.SetParent(World.Root, false);
            foreach (var a in VaelMoraMapPlan.Anchors)
            {
                var go = new GameObject(a.Id); go.transform.SetParent(ar, false);
                go.transform.position = new Vector3(a.Pos.X, GroundY(a.Pos) + a.Y, a.Pos.Z);
                go.transform.rotation = Quaternion.Euler(0f, a.Yaw, 0f);
                Anchors[a.Id] = go.transform;
            }
        }

        // ------------------------------------------------------------------ montagem
        public void BuildImmediate()
        {
            Prepare();
            foreach (var p in VaelMoraMapPlan.Pieces) if (!_prefabs.ContainsKey(p.Id)) _prefabs[p.Id] = Resources.Load<GameObject>(VaelMoraMapPlan.ResourceDir + p.Id);
            foreach (var pl in VaelMoraMapPlan.Placements) Place(pl);
            BuildFx(true);
            foreach (var k in _chunkRoots.Keys) _chunkOn[k] = true;
            Done = true;
            Log.Add($"dresser: {Instantiated} peças, {MissingPrefabs} sem prefab");
        }

        private IEnumerator BuildAsync()
        {
            var sw = Stopwatch.StartNew();
            var reqs = new List<KeyValuePair<string, ResourceRequest>>();
            foreach (var p in VaelMoraMapPlan.Pieces)
            {
                reqs.Add(new KeyValuePair<string, ResourceRequest>(p.Id, Resources.LoadAsync<GameObject>(VaelMoraMapPlan.ResourceDir + p.Id)));
                if (reqs.Count % 6 == 0) yield return null; // pedidos em lotes, como no dream-world
            }
            foreach (var kv in reqs) { while (!kv.Value.isDone) yield return null; _prefabs[kv.Key] = kv.Value.asset as GameObject; }
            // ordem: chunks mais perto do herói primeiro
            var order = new List<VaelMoraMapPlan_Chunk>();
            foreach (var c in VaelMoraMapPlan.Chunks) order.Add(new VaelMoraMapPlan_Chunk(c, FocusDistance(c)));
            order.Sort((a, b) => a.Dist.CompareTo(b.Dist));
            var all = VaelMoraMapPlan.Placements;
            sw.Restart();
            foreach (var c in order)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i].Chunk != c.Def.Id) continue;
                    Place(all[i]);
                    float ms = (float)sw.Elapsed.TotalMilliseconds;
                    if (ms > BudgetMs) { WorstSliceMs = Mathf.Max(WorstSliceMs, ms); yield return null; sw.Restart(); }
                }
                _chunkOn[c.Def.Id] = true;
            }
            WorstSliceMs = Mathf.Max(WorstSliceMs, (float)sw.Elapsed.TotalMilliseconds);
            yield return BuildFxAsync(sw);
            Done = true;
            Log.Add($"dresser async: {Instantiated} peças, pior fatia {WorstSliceMs:0.0} ms");
        }

        private readonly struct VaelMoraMapPlan_Chunk
        {
            public readonly VmMapChunk Def; public readonly float Dist;
            public VaelMoraMapPlan_Chunk(VmMapChunk d, float dist) { Def = d; Dist = dist; }
        }

        private float FocusDistance(VmMapChunk c)
        {
            if (Focus == null) return 0f;
            var f = Focus();
            if (f.y < -100f) return float.MaxValue; // labirinto/abismo 2D: superfície longe
            return Mathf.Max(0f, Vector2.Distance(new Vector2(f.x, f.z), new Vector2(c.Center.X, c.Center.Z)) - c.Radius);
        }

        private Transform ChunkRoot(string chunk, VmTimeLayerMask layer)
        {
            string key = chunk + "/" + layer;
            Transform parent = _root;
            if (layer == VmTimeLayerMask.Passado && World.LayerPassado != null) parent = World.LayerPassado;
            if (layer == VmTimeLayerMask.Presente && World.LayerPresente != null) parent = World.LayerPresente;
            if (!_chunkRoots.TryGetValue(chunk, out var list)) { list = new List<Transform>(); _chunkRoots[chunk] = list; _chunkOn[chunk] = false; }
            foreach (var t in list) if (t.name == "Chunk_" + key) return t;
            var go = new GameObject("Chunk_" + key); go.transform.SetParent(parent, false);
            list.Add(go.transform);
            return go.transform;
        }

        private void Place(VmPlacement pl)
        {
            if (!_prefabs.TryGetValue(pl.Piece, out var prefab) || prefab == null) { MissingPrefabs++; return; }
            var parent = ChunkRoot(pl.Chunk, pl.Layer);
            var go = Object.Instantiate(prefab, parent, false);
            go.name = pl.Piece;
            VaelMoraVisuals.SetupFbxLodGroupIfNeeded(go);
            VaelMoraVisuals.ApplyMapPiecePbr(go, pl.Piece);
            float baseY = pl.AbsoluteY ? 0f : GroundYForPlacementSlope(pl);
            float y = pl.AbsoluteY ? pl.Y : baseY + pl.Y;
            go.transform.SetPositionAndRotation(new Vector3(pl.Pos.X, y, pl.Pos.Z), Quaternion.Euler(pl.Pitch, pl.Yaw, pl.Roll));
            go.transform.localScale = new Vector3(pl.ScaleX, pl.ScaleY, pl.ScaleZ);
            AddCollider(go, pl);
            AddRaisedPathColliders(go, pl.Collider, GroundY);
            // ponte colossal de raízes: o convés arqueado do Mayke (colisor caminhável) substitui o convés reto do greybox,
            // cuja ponta era um degrau de 0,64 m que barrava o herói (só desliga quando a arte existe)
            if (pl.Piece == "vm_root_arch_bridge" && pl.Collider == VmPieceCollider.WalkableArch && World != null)
                HideRenderers(FindDeep(World.SurfaceRoot, "RootBridge_ponte_raizes_clareira"), true);
            Instantiated++;
        }

        /// <summary>
        /// Assenta árvores, cristais, ruínas, muralhas e destroços no terreno em encostas (amostra centro + 4 bordas
        /// da base, limitando o afundamento a 0,45 m para nunca puxar para dentro de rios/ravinas) — impede base flutuando!
        /// Peças com altura calibrada (passarela/rampa de raízes, altar da Serpente) mantêm o GroundY exato do centro.
        /// </summary>
        private float GroundYForPlacementSlope(VmPlacement pl)
        {
            float centerY = GroundY(pl.Pos);
            if (pl.Collider == VmPieceCollider.RaisedDeck || pl.Collider == VmPieceCollider.RootRamp
                || pl.Piece == "vm_serpent_wall_corner" || pl.Piece == "vm_temple_arch")
                return centerY;

            float probeR = pl.Piece.StartsWith("vm_ruined", StringComparison.Ordinal) || pl.Piece.StartsWith("vm_serpent_wall", StringComparison.Ordinal)
                ? 1.8f
                : 0.85f;
            float minY = centerY;
            float[] dx = { probeR, -probeR, 0f, 0f };
            float[] dz = { 0f, 0f, probeR, -probeR };
            for (int i = 0; i < 4; i++)
            {
                float sy = GroundY(new VmVec2(pl.Pos.X + dx[i], pl.Pos.Z + dz[i]));
                if (sy < minY) minY = sy;
            }
            float seated = Mathf.Max(minY - 0.06f, centerY - 0.45f);
            return Mathf.Min(centerY, seated);
        }

        private static void AddCollider(GameObject go, VmPlacement pl)
        {
            if (pl.Piece == "vm_temple_arch" && pl.Collider == VmPieceCollider.None
                && !string.Equals(pl.Chunk, "templo", StringComparison.Ordinal)
                && !string.Equals(pl.Chunk, "ruinas", StringComparison.Ordinal))
            {
                // Laje interna de pedra do vm_temple_arch (topo nativo em y = 0,42 m, escala acompanhada automaticamente pelo Transform)
                var floorGo = new GameObject("TempleArchRoad_FloorCollider");
                floorGo.transform.SetParent(go.transform, false);
                floorGo.transform.localPosition = new Vector3(0f, 0.21f, 0f);
                var floorCol = floorGo.AddComponent<BoxCollider>();
                floorCol.size = new Vector3(8.8f, 0.42f, 9.2f);
                return;
            }

            switch (pl.Collider)
            {
                case VmPieceCollider.Trunk:
                {
                    var piece = VaelMoraMapPlan.GetPiece(pl.Piece);
                    float baseRadius = piece != null ? piece.TrunkRadius : 0.5f;
                    // Árvores de vidro gigantes (vm_glass_tree_a/b) possuem raízes salientes largas (~1,25 m): alarga cápsula para impedir mobs de entrar nas raízes!
                    if (pl.Piece == "vm_glass_tree_a" || pl.Piece == "vm_glass_tree_b")
                        baseRadius = Mathf.Max(baseRadius, 1.25f);
                    var cc = go.AddComponent<CapsuleCollider>(); cc.radius = baseRadius; cc.height = 7f; cc.center = new Vector3(0f, 3.5f, 0f);
                    break;
                }
                case VmPieceCollider.Box:
                {
                    var lod0 = LodMeshes(go, "_LOD0");
                    if (lod0.Count == 0) break;
                    var inv = go.transform.worldToLocalMatrix; bool has = false; var b = new Bounds();
                    foreach (var mf in lod0)
                    {
                        var mb = mf.sharedMesh.bounds; var m = inv * mf.transform.localToWorldMatrix;
                        for (int i = 0; i < 8; i++)
                        {
                            var c = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                            if (!has) { b = new Bounds(c, Vector3.zero); has = true; } else b.Encapsulate(c);
                        }
                    }
                    var bc = go.AddComponent<BoxCollider>(); bc.center = b.center; bc.size = new Vector3(b.size.x * 0.82f, b.size.y, b.size.z * 0.82f);
                    break;
                }
                case VmPieceCollider.WalkableArch: AddWalkableArch(go); break;
                case VmPieceCollider.WalkableMesh:
                {
                    var lod1 = LodMeshes(go, "_LOD1"); if (lod1.Count == 0) lod1 = LodMeshes(go, "_LOD0");
                    foreach (var mf in lod1) { var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; }
                    break;
                }
            }
        }

        /// <summary>
        /// Colisores sólidos da Trilha Elevada de Raízes (sem atravessar): RaisedDeck = bloco do chão até o piso do tabuleiro
        /// + duas guardas laterais; RootRamp = cunha convexa da borda do tabuleiro (ponta alta, local +Z) até o chão (ponta baixa, local -Z).
        /// </summary>
        public static void AddRaisedPathColliders(GameObject go, VmPieceCollider kind, Func<VmVec2, float> groundAt)
        {
            if (kind == VmPieceCollider.RaisedDeck)
            {
                const float top = VaelMoraMapPlan.RootDeckLocalTop, bottom = -3f;
                var body = go.AddComponent<BoxCollider>(); body.center = new Vector3(0f, (top + bottom) * 0.5f, 0f); body.size = new Vector3(4.5f, top - bottom, 14f);
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    var rail = go.AddComponent<BoxCollider>(); rail.center = new Vector3(sgn * 1.8f, top + 0.6f, 0f); rail.size = new Vector3(0.9f, 1.2f, 14f);
                }
            }
            else if (kind == VmPieceCollider.RootRamp)
            {
                var t = go.transform; Vector3 f = t.forward, r = t.right, p = t.position;
                float hl = VaelMoraMapPlan.RampHalfLen * t.lossyScale.z, hw = 1.3f;
                Vector3 hi = p + f * (hl + 0.3f), lo = p - f * hl;
                float yHi = groundAt(new VmVec2(hi.x, hi.z)) + VaelMoraMapPlan.RootDeckY + VaelMoraMapPlan.RootDeckLocalTop - 0.05f;
                float yLo = groundAt(new VmVec2(lo.x, lo.z)) + 0.02f;
                float yBot = Mathf.Min(yLo, groundAt(new VmVec2(hi.x, hi.z))) - 1.5f;
                var w = new[]
                {
                    new Vector3(hi.x, yHi, hi.z) - r * hw, new Vector3(hi.x, yHi, hi.z) + r * hw, new Vector3(lo.x, yLo, lo.z) - r * hw, new Vector3(lo.x, yLo, lo.z) + r * hw,
                    new Vector3(hi.x, yBot, hi.z) - r * hw, new Vector3(hi.x, yBot, hi.z) + r * hw, new Vector3(lo.x, yBot, lo.z) - r * hw, new Vector3(lo.x, yBot, lo.z) + r * hw,
                };
                var holder = new GameObject("RampCollider"); holder.transform.SetParent(t, false);
                var v = new Vector3[8]; for (int i = 0; i < 8; i++) v[i] = holder.transform.InverseTransformPoint(w[i]);
                var mesh = new Mesh { name = "vm_root_ramp_collider" };
                mesh.vertices = v;
                mesh.triangles = new[] { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 };
                mesh.RecalculateBounds();
                var mc = holder.AddComponent<MeshCollider>(); mc.convex = true; mc.sharedMesh = mesh;
            }
        }

        /// <summary>
        /// Convés caminhável de uma ponte arqueada de raízes: a malha do Mayke é cheia de nós/buracos (a cápsula do herói travava);
        /// amostra o topo da LOD1 no eixo central (fatias de 0,5 m), filtra (mediana + média) e limita a inclinação a ~35°,
        /// e gera uma faixa lisa (MeshCollider) que acompanha o arco visual.
        /// </summary>
        public static void AddWalkableArch(GameObject go, float halfWidthWorld = 2.6f)
        {
            var lods = LodMeshes(go, "_LOD1"); if (lods.Count == 0) lods = LodMeshes(go, "_LOD0");
            if (lods.Count == 0) return;
            var t = go.transform; var sc = t.lossyScale; float hw = halfWidthWorld / Mathf.Max(0.01f, sc.x), core = 1.2f / Mathf.Max(0.01f, sc.x);
            float z0 = float.MaxValue, z1 = float.MinValue; var pts = new List<Vector3>();
            foreach (var mf in lods)
            {
                var m = t.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                foreach (var v in mf.sharedMesh.vertices) { var l = m.MultiplyPoint3x4(v); pts.Add(l); z0 = Mathf.Min(z0, l.z); z1 = Mathf.Max(z1, l.z); }
            }
            const float bin = 0.5f; float binL = bin / Mathf.Max(0.01f, sc.z);
            int n = Mathf.Max(2, Mathf.CeilToInt((z1 - z0) / binL) + 1);
            var top = new float[n]; for (int i = 0; i < n; i++) top[i] = float.NaN;
            foreach (var l in pts)
            {
                if (Mathf.Abs(l.x) > core) continue;
                int i = Mathf.Clamp(Mathf.RoundToInt((l.z - z0) / binL), 0, n - 1);
                if (float.IsNaN(top[i]) || l.y > top[i]) top[i] = l.y;
            }
            // buracos: interpola; pontas sem amostra ficam com a vizinha
            int first = System.Array.FindIndex(top, x => !float.IsNaN(x)); if (first < 0) return;
            for (int i = 0; i < first; i++) top[i] = top[first];
            for (int i = first + 1; i < n; i++)
                if (float.IsNaN(top[i]))
                {
                    int j = i; while (j < n && float.IsNaN(top[j])) j++;
                    for (int k = i; k < j; k++) top[k] = j < n ? Mathf.Lerp(top[i - 1], top[j], (k - i + 1f) / (j - i + 1f)) : top[i - 1];
                    i = j - 1;
                }
            var med = new float[n]; var win = new float[5];
            for (int i = 0; i < n; i++) { for (int k = 0; k < 5; k++) win[k] = top[Mathf.Clamp(i + k - 2, 0, n - 1)]; System.Array.Sort(win); med[i] = win[2]; }
            var y = new float[n];
            for (int i = 0; i < n; i++) { float acc = 0f; for (int k = -2; k <= 2; k++) acc += med[Mathf.Clamp(i + k, 0, n - 1)]; y[i] = acc / 5f; }
            float maxRise = bin * Mathf.Tan(35f * Mathf.Deg2Rad) / Mathf.Max(0.01f, sc.y);
            for (int i = 1; i < n; i++) y[i] = Mathf.Min(y[i], y[i - 1] + maxRise);
            for (int i = n - 2; i >= 0; i--) y[i] = Mathf.Min(y[i], y[i + 1] + maxRise);
            var verts = new Vector3[n * 2]; var tris = new int[(n - 1) * 6];
            for (int i = 0; i < n; i++) { float z = z0 + i * binL; verts[i * 2] = new Vector3(-hw, y[i], z); verts[i * 2 + 1] = new Vector3(hw, y[i], z); }
            for (int i = 0; i < n - 1; i++) { int a = i * 2; tris[i * 6] = a; tris[i * 6 + 1] = a + 2; tris[i * 6 + 2] = a + 1; tris[i * 6 + 3] = a + 1; tris[i * 6 + 4] = a + 2; tris[i * 6 + 5] = a + 3; }
            var mesh = new Mesh { name = "vm_walkable_arch_collider", vertices = verts, triangles = tris }; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var holder = new GameObject("WalkableArchCollider"); holder.transform.SetParent(t, false);
            holder.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static List<MeshFilter> LodMeshes(GameObject go, string suffix)
        {
            var l = new List<MeshFilter>();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh != null && mf.name.EndsWith(suffix, StringComparison.Ordinal)) l.Add(mf);
            return l;
        }

        // ------------------------------------------------------------------ streaming
        private void Update()
        {
            if (Focus != null)
            {
                var f = Focus();
                bool showOutdoor;
                if (_runtimeCtrl != null)
                {
                    // SceneRuntimeController é o dono único de fog/Volume e faz o fade suave superfície <-> caverna (s < 0.72f)
                    if (_volume != null) _volume.weight = 0f;
                    showOutdoor = _runtimeCtrl.Mode == VmMode.Surface && f.y > -100f && _outdoorVistaAllowed;
                }
                else
                {
                    // Fallback sem SceneRuntimeController (capturas/testes isolados)
                    bool surface = f.y > -100f && (ColorClose(RenderSettings.fogColor, SurfaceFogDefault) || ColorClose(RenderSettings.fogColor, MapFog));
                    if (_volume != null) _volume.weight = surface ? 1f : 0f;
                    showOutdoor = surface && _outdoorVistaAllowed && !VaelMoraLayout.IsInsideSerpentSanctuary(new VmVec2(f.x, f.z), 0f);
                }
                if (HorizonVista != null) HorizonVista.SetVistaVisible(showOutdoor);
                if (FoliageCarpet != null) FoliageCarpet.SetCarpetVisible(showOutdoor);
            }
            if (Done && Focus != null) TickSteam(Focus());
            if (!Done || Focus == null || _chunkRoots.Count == 0) return;
            var sw = Stopwatch.StartNew();
            // um chunk avaliado por quadro (round-robin) → no máximo uma troca de estado por quadro
            var c = VaelMoraMapPlan.Chunks[_toggleCursor++ % VaelMoraMapPlan.Chunks.Length];
            if (!_chunkRoots.TryGetValue(c.Id, out var roots)) return;
            float d = FocusDistance(c);
            bool on = _chunkOn.TryGetValue(c.Id, out var cur) && cur;
            bool want = on ? d < VaelMoraMapPlan.StreamOutRadius : d < VaelMoraMapPlan.StreamInRadius;
            if (want == on) return;
            foreach (var t in roots) t.gameObject.SetActive(want);
            _chunkOn[c.Id] = want; ChunkToggles++;
            WorstToggleMs = Mathf.Max(WorstToggleMs, (float)sw.Elapsed.TotalMilliseconds);
        }

        public bool IsChunkActive(string id) => _chunkOn.TryGetValue(id, out var v) && v;

        // ------------------------------------------------------------------ Wave 4: arenas de boss (10 vm_arena_* em Models/EnvironmentKit/Phase2/)
        private const string ArenaModelsResourceRoot = "Models/EnvironmentKit/Phase2/";
        private const string IdPendulumClockDial = "vm_arena_pendulum_clock_dial";
        private const string IdSerpentFloorMedallion = "vm_arena_serpent_floor_medallion";
        private const string IdSerpentBoneCrownGate = "vm_arena_serpent_bone_crown_gate";
        private const string IdSerpentThroneDais = "vm_arena_serpent_throne_dais";
        private const string IdSerpentColossusPillar = "vm_arena_serpent_colossus_pillar";
        private const string IdSerpentBronzeBrazier = "vm_arena_serpent_bronze_brazier";
        private const string IdTreeAcidCauldron = "vm_arena_tree_acid_cauldron";
        private const string IdTreeRootArchGate = "vm_arena_tree_root_arch_gate";
        private const string IdTreeRunicMonolith = "vm_arena_tree_runic_monolith";
        private const string IdTreeGlowVeinSlab = "vm_arena_tree_glow_vein_slab";

        private readonly Dictionary<string, GameObject> _arenaPrefabs = new Dictionary<string, GameObject>(StringComparer.Ordinal);
        public int ArenaPropsSpawned { get; private set; }

        private void BuildVaelMoraBossArenasDressing()
        {
            if (_root == null || World == null) return;
            ArenaPropsSpawned = 0;

            BuildPendulumArenaDressing();
            BuildSerpentArenaDressing();
            BuildTreeBossArenaDressing();

            Log.Add($"boss arenas vm_arena_*: {ArenaPropsSpawned} pecas");
        }

        private GameObject LoadArenaPrefab(string id)
        {
            if (_arenaPrefabs.TryGetValue(id, out var cached)) return cached;
            var pf = Resources.Load<GameObject>(ArenaModelsResourceRoot + id);
            _arenaPrefabs[id] = pf;
            return pf;
        }

        private static void StripArenaColliders(GameObject go)
        {
            var cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                var c = cols[i];
                if (c == null) continue;
                c.enabled = false;
                if (Application.isPlaying) Object.Destroy(c);
                else Object.DestroyImmediate(c);
            }
        }

        private GameObject SpawnArenaProp(
            Transform parent,
            string name,
            string id,
            Vector3 worldPos,
            float yawDeg,
            Vector3 scale,
            bool useLocalPose = false)
        {
            if (parent == null || parent.Find(name) != null) return null;
            var pf = LoadArenaPrefab(id);
            if (pf == null) return null;

            var go = Object.Instantiate(pf, parent, false);
            go.name = name;
            PlanetDiscover.Presentation.Environment.PlanetaryDriveKitDresserBase
                .EnsureEnvironmentKitMaterialsHaveTextures(go, ArenaModelsResourceRoot + id);
            StripArenaColliders(go);

            if (useLocalPose)
            {
                go.transform.localPosition = worldPos;
                go.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            }
            else
            {
                go.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yawDeg, 0f));
            }
            go.transform.localScale = scale;
            ArenaPropsSpawned++;
            return go;
        }

        private void BuildPendulumArenaDressing()
        {
            var temploRoot = ChunkRoot("templo", VmTimeLayerMask.Ambas);
            var c = VaelMoraLayout.TempleHallCenter;
            float hr = VaelMoraLayout.TempleHallRadius;
            // Escala uniforme 0.85 -> altura 9.65 m < teto do Passado (10.5 m)
            SpawnArenaProp(
                temploRoot,
                "Arena_PendulumClockDial",
                IdPendulumClockDial,
                new Vector3(c.X, GroundY(c), c.Z + hr - 3.6f),
                180f,
                Vector3.one * 0.85f);
        }

        private void BuildSerpentArenaDressing()
        {
            var covilRoot = ChunkRoot("covil", VmTimeLayerMask.Ambas);
            var al = VaelMoraLayout.SerpentAltar;
            var toCliff = VaelMoraLayout.SerpentBodyBase - al;
            float baseYaw = Mathf.Atan2(toCliff.X, toCliff.Z) * Mathf.Rad2Deg;

            Vector3 SLPos(float lx, float lz, float y)
            {
                var wp = VaelMoraLayout.SerpentLocalToWorld(lx, lz);
                return new Vector3(wp.X, y, wp.Z);
            }

            bool IsDrySerpentSpot(Vector3 wp)
            {
                return !VaelMoraWorldBuilder.IsPointInSerpentCavernWater(new Vector3(wp.x, 0f, wp.z), out _);
            }

            // Medalhoes de piso (topY = 0.004 + 0.46 * 0.06 = 0.0316 m < 0.035 m para nao encobrir decais)
            var naveMedPos = SLPos(0f, -30f, 0.004f);
            if (IsDrySerpentSpot(naveMedPos))
            {
                SpawnArenaProp(
                    covilRoot,
                    "Arena_SerpentFloorMedallion_Nave",
                    IdSerpentFloorMedallion,
                    naveMedPos,
                    baseYaw,
                    new Vector3(1.70f, 0.06f, 1.70f));
            }

            var altarHaloPos = SLPos(0f, 0f, 0.004f);
            if (IsDrySerpentSpot(altarHaloPos))
            {
                SpawnArenaProp(
                    covilRoot,
                    "Arena_SerpentFloorMedallion_AltarHalo",
                    IdSerpentFloorMedallion,
                    altarHaloPos,
                    baseYaw,
                    new Vector3(2.60f, 0.06f, 2.60f));
            }

            // Portoes de coroa ossea (Sul e Oeste)
            var southGatePos = SLPos(0f, -74.5f, 0f);
            if (IsDrySerpentSpot(southGatePos))
            {
                SpawnArenaProp(
                    covilRoot,
                    "Arena_SerpentBoneCrownGate_South",
                    IdSerpentBoneCrownGate,
                    southGatePos,
                    baseYaw,
                    new Vector3(2.05f, 2.55f, 1.60f));
            }

            var westGatePos = SLPos(-57.5f, 15.5f, 0f);
            if (IsDrySerpentSpot(westGatePos))
            {
                SpawnArenaProp(
                    covilRoot,
                    "Arena_SerpentBoneCrownGate_West",
                    IdSerpentBoneCrownGate,
                    westGatePos,
                    baseYaw + 90f,
                    new Vector3(1.55f, 1.80f, 1.25f));
            }

            // Dais do trono na abside norte
            var thronePos = SLPos(0f, 68f, 0f);
            if (IsDrySerpentSpot(thronePos))
            {
                SpawnArenaProp(
                    covilRoot,
                    "Arena_SerpentThroneDais",
                    IdSerpentThroneDais,
                    thronePos,
                    baseYaw + 180f,
                    new Vector3(2.8f, 2.6f, 2.2f));
            }

            // 4 pares secos de pilares colossais (8x)
            float[] pillarCoords =
            {
                -11.5f, -48f,  11.5f, -48f,
                -11.5f, -20f,  11.5f, -20f,
                -30.0f,  46f,  30.0f,  46f,
                -46.0f,  62f,  46.0f,  62f,
            };
            for (int i = 0; i < pillarCoords.Length; i += 2)
            {
                var pPos = SLPos(pillarCoords[i], pillarCoords[i + 1], 0f);
                if (!IsDrySerpentSpot(pPos)) continue;
                SpawnArenaProp(
                    covilRoot,
                    "Arena_SerpentColossusPillar_" + (i / 2),
                    IdSerpentColossusPillar,
                    pPos,
                    baseYaw,
                    new Vector3(1.45f, 2.8f, 1.45f));
            }

            // Substitui visuais primitivos dos 20 braseiros existentes (mantem colisor de Pedestal e BrazierLight)
            var arch = FindDeep(World.SurfaceRoot, "SerpentSanctuary_Architecture");
            if (arch != null)
            {
                for (int i = 0; i < 20; i++)
                {
                    var br = arch.Find("Sanctuary_Brazier_" + i);
                    if (br == null) continue;

                    var brazierVisual = br.Find("Arena_SerpentBronzeBrazier");
                    if (brazierVisual == null)
                    {
                        var spawned = SpawnArenaProp(
                            br,
                            "Arena_SerpentBronzeBrazier",
                            IdSerpentBronzeBrazier,
                            Vector3.zero,
                            0f,
                            Vector3.one,
                            useLocalPose: true);
                        if (spawned == null) continue;
                    }

                    HideRenderers(br.Find("Pedestal"), false);
                    HideRenderers(br.Find("BronzeBowl"), false);
                    HideRenderers(br.Find("FlameCore"), false);
                }
            }
        }

        private void BuildTreeBossArenaDressing()
        {
            var clareiraRoot = ChunkRoot("clareira", VmTimeLayerMask.Ambas);
            var a = VaelMoraLayout.GiantTreeArena;
            var pockets = VaelMoraLayout.GiantTreeAcidPockets;
            var bridgeRoute = VaelMoraLayout.GetRoute("ponte_raizes_clareira");
            var bridgeB = bridgeRoute != null ? bridgeRoute.Shape.B : new VmVec2(a.X + 64f, a.Z - 4f);
            var clareiraZone = FindDeep(World.SurfaceRoot, "Zone5_ClareiraAncestral");

            // 1) 3 caldeiroes de acido nos focos da Arvore (esconde apenas PocketRim_0..7, mantem agua e interacao vivas)
            for (int i = 0; i < pockets.Length; i++)
            {
                var p = pockets[i];
                var cauldronName = "Arena_TreeAcidCauldron_" + i;
                bool existed = clareiraRoot.Find(cauldronName) != null;
                var spawned = SpawnArenaProp(
                    clareiraRoot,
                    cauldronName,
                    IdTreeAcidCauldron,
                    new Vector3(p.X, VaelMoraWorldBuilder.TerrainHeight(p.X, p.Z) - 0.12f, p.Z),
                    i * 120f,
                    new Vector3(1.05f, 0.90f, 1.05f));

                if ((spawned != null || existed) && clareiraZone != null)
                {
                    var pocketTr = clareiraZone.Find("AcidPocket_" + i);
                    if (pocketTr != null)
                    {
                        for (int cIdx = 0; cIdx < pocketTr.childCount; cIdx++)
                        {
                            var child = pocketTr.GetChild(cIdx);
                            if (child.name.StartsWith("PocketRim_", StringComparison.Ordinal))
                                HideRenderers(child, false);
                        }
                    }
                }
            }

            // 2) Portal de raizes na chegada da ponte colossal (a + dir * 21.5 m)
            var gateDir = new Vector2(bridgeB.X - a.X, bridgeB.Z - a.Z);
            if (gateDir.sqrMagnitude > 1e-4f)
            {
                gateDir.Normalize();
                float gx = a.X + gateDir.x * 21.5f;
                float gz = a.Z + gateDir.y * 21.5f;
                float gateYaw = Mathf.Atan2(gateDir.x, gateDir.y) * Mathf.Rad2Deg;
                SpawnArenaProp(
                    clareiraRoot,
                    "Arena_TreeRootArchGate",
                    IdTreeRootArchGate,
                    new Vector3(gx, VaelMoraWorldBuilder.TerrainHeight(gx, gz) - 0.15f, gz),
                    gateYaw,
                    new Vector3(1.15f, 1.15f, 1.05f));
            }

            // 3) 5 monolitos runicos no anel de 22.8 m (virados para o centro da arena)
            float[] monolithAnglesDeg = { 46f, 100f, 158f, 248f, 284f };
            const float monolithRadius = 22.8f;
            for (int i = 0; i < monolithAnglesDeg.Length; i++)
            {
                float rad = monolithAnglesDeg[i] * Mathf.Deg2Rad;
                float mx = a.X + Mathf.Cos(rad) * monolithRadius;
                float mz = a.Z + Mathf.Sin(rad) * monolithRadius;
                float facingYaw = Mathf.Atan2(a.X - mx, a.Z - mz) * Mathf.Rad2Deg;
                float s = 1.0f + (i % 3) * 0.09f;
                SpawnArenaProp(
                    clareiraRoot,
                    "Arena_TreeRunicMonolith_" + i,
                    IdTreeRunicMonolith,
                    new Vector3(mx, VaelMoraWorldBuilder.TerrainHeight(mx, mz) - 0.25f, mz),
                    facingYaw,
                    Vector3.one * s);
            }

            // 4) 6 lajes de veios luminosos ao longo dos raios dos 3 focos (13.5 m e 23.0 m)
            float[] veinDistances = { 13.5f, 23.0f };
            for (int i = 0; i < pockets.Length; i++)
            {
                var ray = new Vector2(pockets[i].X - a.X, pockets[i].Z - a.Z);
                if (ray.sqrMagnitude <= 1e-4f) continue;
                ray.Normalize();
                float vyaw = Mathf.Atan2(ray.x, ray.y) * Mathf.Rad2Deg;
                for (int j = 0; j < veinDistances.Length; j++)
                {
                    float dist = veinDistances[j];
                    float sx = a.X + ray.x * dist;
                    float sz = a.Z + ray.y * dist;
                    var sp = new VmVec2(sx, sz);
                    if (VaelMoraLayout.IsAcidWater(sp, false) || VaelMoraLayout.ClearingChasm.Contains(sp))
                        continue;

                    SpawnArenaProp(
                        clareiraRoot,
                        "Arena_TreeGlowVeinSlab_" + i + "_" + (j == 0 ? "Inner" : "Outer"),
                        IdTreeGlowVeinSlab,
                        new Vector3(sx, VaelMoraWorldBuilder.TerrainHeight(sx, sz) + 0.01f, sz),
                        vyaw,
                        new Vector3(0.85f, 0.08f, 1.35f));
                }
            }
        }

        // ------------------------------------------------------------------ util
        private float GroundY(VmVec2 p)
        {
            if (_ground != null && _ground.Raycast(new Ray(new Vector3(p.X, 300f, p.Z), Vector3.down), out var hit, 600f)) return hit.point.y;
            return 0f;
        }

        public static Transform FindDeep(Transform t, string name)
        {
            if (t == null) return null;
            if (t.name == name) return t;
            foreach (Transform c in t) { var r = FindDeep(c, name); if (r != null) return r; }
            return null;
        }
    }
}
