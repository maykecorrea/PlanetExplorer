using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.EditorTools
{
    /// <summary>
    /// ZONA A v2.1 — "terra seca de Khar-Dûn" (direção do Mayke: chão orgânico com capim/arbustos secos, menos pedra,
    /// mapa bem maior e mais monstros). Histórico: v2 era "deserto de cinza vulcânica" (só a transição da caverna ficou).
    /// - Mapa 4× maior: tile do grid A = 3,2 m (era 1,6 m); o layout da cena é escalado 2× em XZ uma vez (marcador).
    /// - Velocidade do herói na cena A: 9,5 -> 6,5 m/s (corrida 13,1 -> 9,0 m/s).
    /// - Vegetação seca por GPU instancing (KharDunZoneAVegetation) + 41 monstros novos em bandos (grid A).
    /// (texto abaixo: base v2)
    /// Substitui o visual de tiles/blocos da zona A (o grid lógico e os sockets NÃO mudam):
    /// - Chão: 1 malha contínua (<see cref="KharDunZoneAHeightField"/>) com dunas de verdade e planaltos de basalto
    ///   orgânicos no lugar dos blocos de CliffRock; shader PD_KharDunAshDesert (cinza grafite/marrom + basalto triplanar
    ///   da mesma família da caverna). Os TerrainA_* antigos ficam desligados (renderer e collider).
    /// - Fora do grid: montanhas (mesma malha/shader), baixas no lado da câmera.
    /// - Props: os soltos ("confete") nas rochas/arenas saem; entram composições (rocha grande + 2–4 menores) e o
    ///   conjunto de destroços da nave com fogo, faíscas e chão chamuscado. Cristais azuis só perto da caverna.
    /// - Luz: sol baixo avermelhado (1 direcional), céu ambiente vermelho escuro, neblina rasteira, cinza no ar,
    ///   clima por zona esfriando rumo à caverna (<see cref="KharDunZoneAtmosphere"/>).
    /// Idempotente (pode rodar de novo na mesma cena). Nada de imagem gerada por IA: texturas procedurais.
    /// </summary>
    public static partial class KharDunPhase1EnvironmentPass
    {
        public const string ZoneARootName = "07_ZoneA_DryEarth_v2";
        public const string ZoneAOldRootName = "07_ZoneA_AshDesert_v2";
        public const string ZoneALayoutScaleMarker = "ZA_LayoutScaleMarker_Tile3_2m";
        public const float ZoneAHeroMoveSpeed = 6.5f;
        public const string ZoneAShaderPath = "Assets/Resources/Shaders/Environment/PD_KharDunDryEarth.shader";
        public const string ZoneATexDir = "Assets/Resources/Textures/KharDun/ZoneA";
        public const string ZoneAMeshDir = "Assets/Resources/Meshes/KharDun/ZoneA";
        public const string ZoneAMatDir = "Assets/Resources/Materials/KharDun/ZoneA";
        public const string ZoneACaptureDirEnvVar = "PD_ZONEA_CAPTURE_DIR";

        private static readonly string[] ZoneAPropRoots =
        {
            "03_CrashedShip_Camp_Wreckage", "04_Arenas_Crystals_Lanterns_Cover", "05_CaveEntrance_And_ValeriusKorr",
            "06_Gameplay_Sockets_And_Triggers"
        };

        // =====================================================================================
        // MENUS / BATCH
        // =====================================================================================
        [MenuItem("Planet Discover/Khar-Dûn/Zona A v2 (cinza vulcânica)/Aplicar na cena A")]
        public static void ZoneAApplyMenu()
        {
            var scene = EditorSceneManager.OpenScene(KharDunCenarioABuilder.ScenePath, OpenSceneMode.Single);
            ApplyZoneAAshDesert();
            EditorSceneManager.SaveScene(scene, KharDunCenarioABuilder.ScenePath);
        }

        [MenuItem("Planet Discover/Khar-Dûn/Zona A v2 (cinza vulcânica)/Capturas ANTES + Aplicar + DEPOIS")]
        public static void ZoneACaptureApplyMenu() => ZoneARun(true, true, true);

        /// <summary>Batch: captura (antes), aplica, salva a cena A e captura (depois). Sai 0/1.</summary>
        public static void ZoneACaptureApplyBatch() => ExitBatch(ZoneARun(true, true, true));

        /// <summary>Batch: aplica sem capturar e salva.</summary>
        public static void ZoneAApplyBatch() => ExitBatch(ZoneARun(false, true, false));

        /// <summary>Batch: só captura o estado atual (pasta "depois").</summary>
        public static void ZoneACaptureOnlyBatch() => ExitBatch(ZoneARun(false, false, true));

        private static string ZoneACaptureRoot
        {
            get
            {
                string env = Environment.GetEnvironmentVariable(ZoneACaptureDirEnvVar);
                if (!string.IsNullOrWhiteSpace(env)) return env.Trim();
                return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Captures_ZoneA_v2"));
            }
        }

        private static bool ZoneARun(bool before, bool apply, bool after)
        {
            try
            {
                var scene = EditorSceneManager.OpenScene(KharDunCenarioABuilder.ScenePath, OpenSceneMode.Single);
                if (before) ZoneACapture("antes");
                if (apply)
                {
                    ApplyZoneAAshDesert();
                    EditorSceneManager.SaveScene(scene, KharDunCenarioABuilder.ScenePath);
                    AssetDatabase.SaveAssets();
                }
                if (after) ZoneACapture("depois");
                Debug.Log($"[ZonaA] OK. Capturas em {ZoneACaptureRoot}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[ZonaA] Falha: " + e);
                return false;
            }
        }

        // =====================================================================================
        // PASSE PRINCIPAL
        // =====================================================================================
        public static void ApplyZoneAAshDesert()
        {
            EnsureFolder(ZoneAMeshDir);
            EnsureFolder(ZoneAMatDir);
            EnsureFolder(MatDir);
            EnsureFolder(TexDir);
            ConfigureZoneATextures();

            var oldEnv = GameObject.Find(EnvRootName);
            if (oldEnv != null) UnityEngine.Object.DestroyImmediate(oldEnv);
            foreach (var on in new[] { ZoneARootName, ZoneAOldRootName })
            {
                var old = GameObject.Find(on);
                if (old != null) UnityEngine.Object.DestroyImmediate(old);
            }
            // 0) mapa 4× maior: o layout da cena (planta 1,6 m) vira 3,2 m por tile (uma vez só) + herói mais lento
            ScaleZoneALayout();
            SetZoneAHeroSpeed();
            var root = new GameObject(ZoneARootName);

            var grid = KharDunCenarioAGridData.Build();
            var ctx = SceneCtx.Create(Cenario.A);

            // 1) props soltos ("confete") saem antes de medir onde o chão precisa ficar calmo
            int removed = RemoveLooseProps(grid);

            // 2) campo de altura (dunas calmas perto de tudo que fica no chão)
            var calm = new List<Vector2>();
            foreach (var rn in ZoneAPropRoots)
            {
                var r = GameObject.Find(rn);
                if (r == null) continue;
                foreach (Transform ch in r.transform) calm.Add(new Vector2(ch.position.x, ch.position.z));
            }
            var hf = new KharDunZoneAHeightField(grid, calm);

            // 3) chão novo + montanhas, chão antigo desligado
            var mat = ZoneAGroundMaterial(kit: false, cave: 0f);
            BuildZoneATerrain(hf, root.transform, mat);
            BuildZoneAOuterMountains(hf, root.transform, mat);
            DisableOldTerrain();

            // 4) tudo que estava no chão do grid acompanha a altura nova
            int moved = RegroundProps(hf);
            int monsters = SpawnZoneAMonsterPacks(hf, grid);

            // 5) composições
            var fx = new FxMaterials();
            var kitMat = ZoneAGroundMaterial(kit: true, cave: 0f);
            var kitCaveMat = ZoneAGroundMaterial(kit: true, cave: 1f);
            int comps = BuildRockCompositions(hf, root.transform, kitMat, kitCaveMat);
            BuildShipCrashSite(hf, ctx, root.transform, fx, kitMat);
            BuildCaveCrystals(hf, root.transform, fx, kitCaveMat);
            BuildCampFire(hf, ctx, root.transform, fx);
            BuildZoneAVegetation(hf, root.transform, mat);

            // 6) luz / clima / neblina / cinza no ar
            Light sun = ZoneALights();
            BuildGroundMist(hf, root.transform, fx);
            BuildAshFall(hf, root.transform);

            var atmo = root.AddComponent<KharDunZoneAtmosphere>();
            atmo.Sun = sun;
            atmo.AxisDirection = Vector3.right;
            atmo.Keys = ZoneAAtmosphereKeys();
            atmo.ApplyAt(ctx.DefaultFocus);

            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = atmo.Keys[0].FogColor;
                cam.farClipPlane = Mathf.Max(cam.farClipPlane, 420f);
            }

            var active = EditorSceneManager.GetActiveScene();
            if (active.IsValid()) EditorSceneManager.MarkSceneDirty(active);
            ApplyLightSources(Cenario.A); // passe AAA de fogo/cristal/luz poluída (29/11)
            Debug.Log($"[ZonaA] aplicado: {removed} props soltos removidos, {moved} objetos reassentados, {comps} composições de rocha, {monsters} monstros novos.");
            TryApplyLightingAAA(Cenario.A); // Bloom/ACES por zona (não refaz fogo/cristal aprovados)
        }

        // =====================================================================================
        // TEXTURAS E MATERIAIS
        // =====================================================================================
        private static void ConfigureZoneATextures()
        {
            void Cfg(string file, bool normal, bool srgb)
            {
                string p = $"{ZoneATexDir}/{file}";
                var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                if (imp == null) { Debug.LogWarning("[ZonaA] textura ausente: " + p); return; }
                bool dirty = false;
                var want = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (imp.textureType != want) { imp.textureType = want; dirty = true; }
                if (!normal && imp.sRGBTexture != srgb) { imp.sRGBTexture = srgb; dirty = true; }
                if (imp.wrapMode != TextureWrapMode.Repeat) { imp.wrapMode = TextureWrapMode.Repeat; dirty = true; }
                if (imp.anisoLevel != 8) { imp.anisoLevel = 8; dirty = true; }
                if (imp.mipmapEnabled != true) { imp.mipmapEnabled = true; dirty = true; }
                if (dirty) imp.SaveAndReimport();
            }
            Cfg("zoneA_ash_albedo.png", false, true);
            Cfg("zoneA_ash_normal.png", true, false);
            Cfg("zoneA_macro_noise.png", false, false);
            Cfg("zoneA_soil_albedo.png", false, true);
            Cfg("zoneA_soil_normal.png", true, false);
            Cfg("zoneA_drygrass_albedo.png", false, true);
            Cfg("zoneA_drygrass_normal.png", true, false);
            // normal do basalto da caverna precisa estar como NormalMap
            var rockN = AssetImporter.GetAtPath(TexBasaltN) as TextureImporter;
            if (rockN != null && rockN.textureType != TextureImporterType.NormalMap)
            {
                rockN.textureType = TextureImporterType.NormalMap;
                rockN.SaveAndReimport();
            }
        }

        private static Material ZoneAGroundMaterial(bool kit, float cave)
        {
            var sh = AssetDatabase.LoadAssetAtPath<Shader>(ZoneAShaderPath);
            if (sh == null || ShaderUtil.ShaderHasError(sh))
            {
                Debug.LogError("[ZonaA] shader PD_KharDunAshDesert com erro/ausente; usando URP/Lit.");
                sh = Shader.Find("Universal Render Pipeline/Lit");
            }
            string name = kit ? (cave > 0.5f ? "Mat_ZoneA_BasaltKit_Cave" : "Mat_ZoneA_BasaltKit") : "Mat_ZoneA_DryEarth";
            string path = $"{ZoneAMatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(sh) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            if (m.shader != sh) m.shader = sh;
            m.enableInstancing = true;
            m.SetTexture("_AshMap", Tex($"{ZoneATexDir}/zoneA_ash_albedo.png"));
            m.SetTexture("_AshNormal", Tex($"{ZoneATexDir}/zoneA_ash_normal.png"));
            m.SetTexture("_MacroMap", Tex($"{ZoneATexDir}/zoneA_macro_noise.png"));
            m.SetTexture("_SoilMap", Tex($"{ZoneATexDir}/zoneA_soil_albedo.png"));
            m.SetTexture("_SoilNormal", Tex($"{ZoneATexDir}/zoneA_soil_normal.png"));
            m.SetTexture("_GrassMap", Tex($"{ZoneATexDir}/zoneA_drygrass_albedo.png"));
            m.SetTexture("_GrassNormal", Tex($"{ZoneATexDir}/zoneA_drygrass_normal.png"));
            m.SetTexture("_RockMap", Tex(TexBasalt));
            m.SetTexture("_RockNormal", Tex(TexBasaltN));
            m.SetTexture("_BaseMap", Tex($"{ZoneATexDir}/zoneA_soil_albedo.png"));
            foreach (var (prop, val) in new[] { ("_GrassCover", 0.50f), ("_SoilScale", 6.3f), ("_SlopeRock", 0.55f), ("_MacroScale", 64f), ("_MacroWarm", 0.5f), ("_MacroStrength", 0.26f) })
                if (m.HasProperty(prop)) m.SetFloat(prop, val);
            if (m.HasProperty("_RockTint")) m.SetColor("_RockTint", new Color(0.80f, 0.70f, 0.60f, 1f));
            // v2.2: terra quente e legível (ocre/marrom claro/ferrugem); o capim do chão fica um tom abaixo dos tufos 3D
            if (m.HasProperty("_SoilTint")) m.SetColor("_SoilTint", new Color(1.0f, 0.97f, 0.92f, 1f));
            if (m.HasProperty("_GrassTint")) m.SetColor("_GrassTint", new Color(0.86f, 0.78f, 0.60f, 1f));
            m.SetFloat("_KitMode", kit ? 1f : 0f);
            m.SetFloat("_KitCave", cave);
            EditorUtility.SetDirty(m);
            return m;
        }

        // =====================================================================================
        // CHÃO
        // =====================================================================================
        private const int ChunkCells = 64;

        private static void BuildZoneATerrain(KharDunZoneAHeightField hf, Transform parent, Material mat)
        {
            var root = new GameObject("ZA_Chao_CinzaEBasalto").transform;
            root.SetParent(parent, false);
            int chunk = 0;
            for (int cz = 0; cz < hf.Nz - 1; cz += ChunkCells)
            for (int cx = 0; cx < hf.Nx - 1; cx += ChunkCells)
            {
                int x1 = Mathf.Min(hf.Nx - 1, cx + ChunkCells);
                int z1 = Mathf.Min(hf.Nz - 1, cz + ChunkCells);
                int nx = x1 - cx + 1, nz = z1 - cz + 1;
                var verts = new Vector3[nx * nz];
                var norms = new Vector3[nx * nz];
                var cols = new Color[nx * nz];
                var uvs = new Vector2[nx * nz];
                for (int iz = 0; iz < nz; iz++)
                for (int ix = 0; ix < nx; ix++)
                {
                    int gx = cx + ix, gz = cz + iz;
                    int k = iz * nx + ix;
                    Vector3 p = hf.VertexPos(gx, gz);
                    verts[k] = p;
                    norms[k] = hf.NormalAtVertex(gx, gz);
                    uvs[k] = new Vector2(p.x, p.z);
                    cols[k] = ZoneAVertexColor(hf, p, hf.RockAtVertex(gx, gz), hf.AoAtVertex(gx, gz));
                }
                var tris = new int[(nx - 1) * (nz - 1) * 6];
                int t = 0;
                for (int iz = 0; iz < nz - 1; iz++)
                for (int ix = 0; ix < nx - 1; ix++)
                {
                    int i0 = iz * nx + ix, i1 = i0 + 1, i2 = i0 + nx, i3 = i2 + 1;
                    // diagonal que segue a curvatura (menos "serrilhado" nas faces)
                    float d03 = Mathf.Abs(verts[i0].y - verts[i3].y), d12 = Mathf.Abs(verts[i1].y - verts[i2].y);
                    if (d03 <= d12)
                    {
                        tris[t++] = i0; tris[t++] = i2; tris[t++] = i3;
                        tris[t++] = i0; tris[t++] = i3; tris[t++] = i1;
                    }
                    else
                    {
                        tris[t++] = i0; tris[t++] = i2; tris[t++] = i1;
                        tris[t++] = i1; tris[t++] = i2; tris[t++] = i3;
                    }
                }
                var mesh = new Mesh { name = $"ZoneA_Terrain_{chunk:00}" };
                if (verts.Length > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.vertices = verts;
                mesh.normals = norms;
                mesh.uv = uvs;
                mesh.colors = cols;
                mesh.triangles = tris;
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                mesh = PersistMesh(mesh, $"{ZoneAMeshDir}/ZoneA_Terrain_{chunk:00}.asset");

                var go = new GameObject($"ZA_Chao_{chunk:00}");
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
                go.layer = 0; // Default: o herói/inimigos pisam (SampleGroundY), não é obstáculo
                GameObjectUtility.SetStaticEditorFlags(go, EnvStaticFlags);
                chunk++;
            }
        }

        private static Color ZoneAVertexColor(KharDunZoneAHeightField hf, Vector3 p, float rock, float ao)
        {
            // G: entrada da caverna (veios ciano acendem, cinza esfria) | B: chamuscado em volta da nave
            float dc = Vector2.Distance(new Vector2(p.x, p.z), hf.CaveXZ);
            float cave = Mathf.Clamp01(1f - (dc - 6f) / 16f);
            cave = cave * cave * (3f - 2f * cave);
            float ds = Vector2.Distance(new Vector2(p.x, p.z), hf.ShipXZ);
            float n = Mathf.PerlinNoise(p.x * 0.23f + 3.1f, p.z * 0.23f - 1.7f);
            float scorch = Mathf.Clamp01(1f - (ds - 3.5f) / (7.5f + n * 4f));
            scorch *= Mathf.Lerp(0.6f, 1f, n);
            return new Color(rock, cave, scorch, ao);
        }

        /// <summary>Anel de montanhas fora da malha fina (1,6 m por célula). Sem colisão (ninguém chega lá).</summary>
        private static void BuildZoneAOuterMountains(KharDunZoneAHeightField hf, Transform parent, Material mat)
        {
            const float cell = 1.6f;
            const float reach = 90f;
            float ix0 = hf.X0 + 0.8f, iz0 = hf.Z0 + 0.8f;
            float ix1 = hf.X0 + (hf.Nx - 1) * KharDunZoneAHeightField.Cell - 0.8f;
            float iz1 = hf.Z0 + (hf.Nz - 1) * KharDunZoneAHeightField.Cell - 0.8f;
            float x0 = -reach, z0 = -reach, x1 = hf.Wm + reach, z1 = hf.Hm + reach;
            int nx = Mathf.CeilToInt((x1 - x0) / cell) + 1, nz = Mathf.CeilToInt((z1 - z0) / cell) + 1;
            var verts = new List<Vector3>(nx * nz);
            var cols = new List<Color>(nx * nz);
            var uvs = new List<Vector2>(nx * nz);
            var hgt = new float[nx * nz];
            for (int iz = 0; iz < nz; iz++)
            for (int ix = 0; ix < nx; ix++)
            {
                float x = x0 + ix * cell, z = z0 + iz * cell;
                float y = hf.HeightAt(x, z);
                bool inner = x > ix0 && x < ix1 && z > iz0 && z < iz1;
                if (inner) y -= 0.08f; // por baixo da malha fina (sem z-fight)
                hgt[iz * nx + ix] = y;
                verts.Add(new Vector3(x, y, z));
                uvs.Add(new Vector2(x, z));
            }
            var norms = new Vector3[nx * nz];
            for (int iz = 0; iz < nz; iz++)
            for (int ix = 0; ix < nx; ix++)
            {
                int xa = Mathf.Max(0, ix - 1), xb = Mathf.Min(nx - 1, ix + 1);
                int za = Mathf.Max(0, iz - 1), zb = Mathf.Min(nz - 1, iz + 1);
                float dx = (hgt[iz * nx + xb] - hgt[iz * nx + xa]) / ((xb - xa) * cell);
                float dz = (hgt[zb * nx + ix] - hgt[za * nx + ix]) / ((zb - za) * cell);
                norms[iz * nx + ix] = new Vector3(-dx, 1f, -dz).normalized;
                Vector3 p = verts[iz * nx + ix];
                float slope = 1f - norms[iz * nx + ix].y;
                float rock = Mathf.Clamp01(slope * 3.5f);
                float hgtFade = Mathf.Clamp01((p.y - 2.5f) / 6f);
                rock = Mathf.Max(rock, hgtFade * 0.8f);
                cols.Add(ZoneAVertexColor(hf, p, rock, Mathf.Lerp(0.75f, 1f, Mathf.Clamp01(p.y / 14f))));
            }
            var tris = new List<int>(nx * nz * 6);
            for (int iz = 0; iz < nz - 1; iz++)
            for (int ix = 0; ix < nx - 1; ix++)
            {
                float cx0 = x0 + ix * cell, cz0 = z0 + iz * cell;
                bool inner = cx0 >= ix0 && cx0 + cell <= ix1 && cz0 >= iz0 && cz0 + cell <= iz1;
                if (inner) continue;
                int i0 = iz * nx + ix, i1 = i0 + 1, i2 = i0 + nx, i3 = i2 + 1;
                tris.Add(i0); tris.Add(i2); tris.Add(i1);
                tris.Add(i1); tris.Add(i2); tris.Add(i3);
            }
            var mesh = new Mesh { name = "ZoneA_OuterMountains", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.normals = norms;
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            mesh = PersistMesh(mesh, $"{ZoneAMeshDir}/ZoneA_OuterMountains.asset");
            var go = new GameObject("ZA_Montanhas_ForaDoGrid");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
            GameObjectUtility.SetStaticEditorFlags(go, EnvStaticFlags);
        }

        private static void DisableOldTerrain()
        {
            foreach (var mf in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mf == null) continue;
                string n = mf.gameObject.name;
                bool old = n.StartsWith("TerrainA_", StringComparison.Ordinal) || n == "KharDun_HorizonBedrock_Skirt";
                if (!old) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null) mr.enabled = false;
                foreach (var c in mf.GetComponents<Collider>()) c.enabled = false;
            }
        }

        // =====================================================================================
        // PROPS
        // =====================================================================================
        private static bool IsPropInstance(GameObject go, out string asset)
        {
            asset = null;
            var src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
            string n = src != null ? src.name : go.name;
            asset = n;
            return PrefabUtility.IsAnyPrefabInstanceRoot(go);
        }

        /// <summary>Remove o "confete": rochas soltas no topo dos blocos (02) e cristais/lanternas/rochas das arenas longe da caverna (04).</summary>
        private static int RemoveLooseProps(KharDunCenarioAGridData grid)
        {
            int removed = 0;
            var kill = new List<GameObject>();
            var cliffs = GameObject.Find("02_Cliffs_Walls_And_Rocks");
            if (cliffs != null)
            {
                foreach (Transform ch in cliffs.transform)
                {
                    if (ch.name.StartsWith("TerrainA_", StringComparison.Ordinal)) continue;
                    kill.Add(ch.gameObject);
                }
            }
            var arenas = GameObject.Find("04_Arenas_Crystals_Lanterns_Cover");
            float caveX = KharDunCenarioAGridData.GridToWorldX(57);
            // TRAVA (29/11): este passe apagava o prop_crystal_pedestal dos Checkpoints B/C (é "crystal" e fica longe da
            // caverna) e o jogador via só o prompt "[F] Ativar Checkpoint" no chão. Nada que esteja em cima de um socket
            // com prompt (checkpoint, baú, NPC, portal...) pode ser removido aqui.
            var promptPoints = new List<Vector3>();
            var sockRoot = GameObject.Find("06_Gameplay_Sockets_And_Triggers") ?? GameObject.Find("05_Gameplay_Sockets_And_Triggers");
            if (sockRoot != null)
                foreach (Transform s in sockRoot.transform)
                    if (InteractableVisualGuard.IsPromptSocketName(s.name)) promptPoints.Add(s.position);
            bool NearPrompt(Vector3 p)
            {
                foreach (var q in promptPoints)
                    if (new Vector2(p.x - q.x, p.z - q.z).sqrMagnitude < 3.2f * 3.2f) return true;
                return false;
            }
            if (arenas != null)
            {
                foreach (Transform ch in arenas.transform)
                {
                    if (NearPrompt(ch.position)) continue; // visual/luz de interagível: nunca é "confete"
                    IsPropInstance(ch.gameObject, out string asset);
                    string n = (asset ?? ch.name).ToLowerInvariant();
                    bool nearCave = ch.position.x >= caveX;
                    bool isLight = ch.GetComponent<Light>() != null;
                    if (isLight)
                    {
                        if (!nearCave) kill.Add(ch.gameObject);
                        continue;
                    }
                    if (n.Contains("crystal") && !nearCave) kill.Add(ch.gameObject);
                    else if (n.Contains("rock_cluster")) kill.Add(ch.gameObject);
                }
            }
            foreach (var go in kill)
            {
                if (go == null) continue;
                UnityEngine.Object.DestroyImmediate(go);
                removed++;
            }
            return removed;
        }

        private static int RegroundProps(KharDunZoneAHeightField hf)
        {
            int moved = 0;
            foreach (var rn in ZoneAPropRoots)
            {
                var r = GameObject.Find(rn);
                if (r == null) continue;
                foreach (Transform ch in r.transform)
                {
                    Vector3 p = ch.position;
                    if (KharDunZoneAHeightField.InHillRect(p.x, p.z)) continue;
                    if (!hf.IsWalkableAt(p.x, p.z)) continue;
                    float dy = hf.HeightAt(p.x, p.z) - hf.GridYAt(p.x, p.z);
                    if (Mathf.Abs(dy) < 0.005f) continue;
                    ch.position = p + Vector3.up * dy;
                    moved++;
                }
            }
            // luzes soltas nas raízes de luz também acompanham
            return moved;
        }

        private static GameObject SpawnKit(string asset, Transform parent, Vector3 basePos, float yaw, float height,
            float tiltX, float tiltZ, float sink, Material mat, float maxRadius)
        {
            var prefab = LoadModel(asset);
            if (prefab == null) { Debug.LogWarning("[ZonaA] modelo ausente: " + asset); return null; }
            var inst = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (inst == null) return null;
            inst.name = "ZA_" + asset;
            inst.transform.SetParent(parent, false);
            inst.transform.position = basePos;
            inst.transform.rotation = Quaternion.Euler(tiltX, yaw, tiltZ);
            Physics.SyncTransforms();
            Bounds b = RendererBounds(inst, out bool any);
            if (!any) { UnityEngine.Object.DestroyImmediate(inst); return null; }
            float s = b.size.y > 0.01f ? height / b.size.y : 1f;
            float rad = 0.5f * Mathf.Max(b.size.x, b.size.z) * s;
            if (maxRadius > 0f && rad > maxRadius) s *= maxRadius / rad;
            inst.transform.localScale *= s;
            Physics.SyncTransforms();
            b = RendererBounds(inst, out _);
            inst.transform.position += new Vector3(basePos.x - b.center.x, basePos.y - b.min.y - sink, basePos.z - b.center.z);
            foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = mr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = ShadowCastingMode.On;
            }
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            // Regra do Mayke: pedra/cristal grande/destroço bloqueia (primitiva ou casco convexo no tamanho visível);
            // cópia pequena (pedrinha) fica sem collider. Mesma regra do binder de runtime, então re-rodar o passe mantém.
            SolidWorldPropColliders.EnsureOn(inst);
            GameObjectUtility.SetStaticEditorFlags(inst, EnvStaticFlags);
            return inst;
        }

        private static readonly string[] PrimaryRocks = { "prop_fissured_cliff_block", "prop_basalt_columns", "prop_rock_cluster", "prop_fissured_cliff_block" };
        private static readonly string[] SecondaryRocks = { "prop_rock_cluster", "prop_stalagmite_a", "prop_rock_cluster", "prop_basalt_columns" };

        /// <summary>Composições: 1 rocha grande + 2–4 menores, sempre dentro da rocha (nunca invade o andável).</summary>
        private static int BuildRockCompositions(KharDunZoneAHeightField hf, Transform parent, Material kitMat, Material kitCaveMat)
        {
            var root = new GameObject("ZA_Composicoes_Rocha").transform;
            root.SetParent(parent, false);
            var rng = new System.Random(2911);
            var cands = new List<(Vector2 p, float sd)>();
            for (int iz = 0; iz < hf.Nz; iz += 3)
            for (int ix = 0; ix < hf.Nx; ix += 3)
            {
                float sd = hf.SignedDistAtVertex(ix, iz);
                if (sd < 1.6f) continue;
                Vector3 v = hf.VertexPos(ix, iz);
                if (v.x < 0.5f || v.z < 0.5f || v.x > hf.Wm - 0.5f || v.z > hf.Hm - 0.5f) continue;
                if (KharDunZoneAHeightField.InHillRect(v.x, v.z)) continue;
                cands.Add((new Vector2(v.x, v.z), sd));
            }
            // embaralha determinístico, prioriza perto da borda (lê melhor da câmera)
            for (int i = cands.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var tmp = cands[i]; cands[i] = cands[j]; cands[j] = tmp; }
            // v2.1 (menos pedra): só nas bordas do mapa e em poucas formações; borda externa primeiro
            float EdgeD(Vector2 p) => Mathf.Min(Mathf.Min(p.x, hf.Wm - p.x), Mathf.Min(p.y, hf.Hm - p.y));
            cands.Sort((a, b) => (EdgeD(a.p) > 14f ? 1 : 0).CompareTo(EdgeD(b.p) > 14f ? 1 : 0));

            var placed = new List<Vector2>();
            int made = 0;
            foreach (var c in cands)
            {
                if (made >= 18) break;
                bool far = true;
                foreach (var q in placed) if ((q - c.p).sqrMagnitude < 20f * 20f) { far = false; break; }
                if (!far) continue;
                placed.Add(c.p);
                float caveD = Vector2.Distance(c.p, hf.CaveXZ);
                var mat = caveD < 18f ? kitCaveMat : kitMat;
                var comp = new GameObject($"ZA_Composicao_{made:00}").transform;
                comp.SetParent(root, false);
                comp.position = new Vector3(c.p.x, hf.HeightAt(c.p.x, c.p.y), c.p.y);

                float maxR = Mathf.Max(0.8f, c.sd - 0.35f);
                float hPrimary = Mathf.Lerp(2.6f, 4.6f, (float)rng.NextDouble()) * Mathf.Lerp(0.85f, 1.2f, Mathf.Clamp01((c.sd - 1.6f) / 4f));
                string prim = PrimaryRocks[rng.Next(PrimaryRocks.Length)];
                SpawnKit(prim, comp, comp.position, (float)rng.NextDouble() * 360f, hPrimary,
                    (float)(rng.NextDouble() * 10 - 5), (float)(rng.NextDouble() * 10 - 5), 0.55f, mat, Mathf.Min(maxR, 3.2f));

                int nSec = 2 + rng.Next(3);
                for (int s = 0; s < nSec; s++)
                {
                    float a = (float)(rng.NextDouble() * Math.PI * 2);
                    float d = Mathf.Lerp(1.3f, 2.8f, (float)rng.NextDouble());
                    Vector2 sp = c.p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d;
                    float ssd = hf.SignedDistAt(sp.x, sp.y);
                    if (ssd < 0.9f) continue; // não invade a trilha
                    float hs = Mathf.Lerp(0.7f, 1.9f, (float)rng.NextDouble());
                    string sec = SecondaryRocks[rng.Next(SecondaryRocks.Length)];
                    SpawnKit(sec, comp, new Vector3(sp.x, hf.HeightAt(sp.x, sp.y), sp.y), (float)rng.NextDouble() * 360f, hs,
                        (float)(rng.NextDouble() * 24 - 12), (float)(rng.NextDouble() * 24 - 12), 0.25f, mat, Mathf.Min(ssd - 0.3f, 1.4f));
                }
                made++;
            }
            return made;
        }

        // =====================================================================================
        // NAVE CAÍDA (luz quente da zona): fogos, faíscas, destroços agrupados
        // =====================================================================================
        private static void BuildShipCrashSite(KharDunZoneAHeightField hf, SceneCtx ctx, Transform parent, FxMaterials fx, Material kitMat)
        {
            var root = new GameObject("ZA_Nave_Queda").transform;
            root.SetParent(parent, false);
            Vector2 s = hf.ShipXZ;
            // destroços extras pequenos em volta da nave (meio enterrados), em arco — composição, não confete
            var rng = new System.Random(616);
            Bounds shipB = new Bounds(new Vector3(s.x, 0f, s.y), Vector3.one * 6f);
            var ship = FindPropByAsset("crashed_ship_anu");
            if (ship != null) shipB = RendererBounds(ship, out _);
            float rad = Mathf.Max(3f, 0.5f * Mathf.Max(shipB.size.x, shipB.size.z));

            // fogos no casco e em 2 destroços próximos
            var firePts = new List<Vector3>
            {
                new Vector3(shipB.center.x - rad * 0.35f, 0f, shipB.center.z - rad * 0.25f),
                new Vector3(shipB.center.x + rad * 0.45f, 0f, shipB.center.z + rad * 0.10f),
            };
            foreach (var name in new[] { "Socket_Wreckage_02", "Socket_Wreckage_03" })
            {
                var w = GameObject.Find(name);
                if (w != null) firePts.Add(w.transform.position + new Vector3(0.6f, 0f, -0.4f));
            }
            for (int i = 0; i < firePts.Count; i++)
            {
                Vector3 p = firePts[i];
                p.y = hf.HeightAt(p.x, p.z) + 0.05f;
                CreateFire(root, $"ZA_Fogo_Nave_{i}", p, i < 2 ? 0.85f : 0.6f, fx, i == 0 || i == 2);
            }
            // faíscas caindo do casco
            var sparks = NewParticles(root, "ZA_Faiscas_Casco", shipB.center + Vector3.up * Mathf.Max(1.2f, shipB.extents.y * 0.6f), fx.EmberAdd);
            {
                var main = sparks.main;
                main.loop = true; main.duration = 2.5f; main.prewarm = true; main.playOnAwake = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.0f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.5f, 1f), new Color(1f, 0.45f, 0.12f, 1f));
                main.gravityModifier = 0.9f;
                main.maxParticles = 90;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = sparks.emission;
                em.rateOverTime = 6f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0.4f, 10, 18, 3, 0.7f) });
                var sh = sparks.shape;
                sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = rad * 0.5f;
                var psr = sparks.GetComponent<ParticleSystemRenderer>();
                psr.renderMode = ParticleSystemRenderMode.Stretch;
                psr.velocityScale = 0.06f;
                psr.lengthScale = 1.5f;
            }
            // luz quente principal da zona (o "sol" de perto)
            var lg = new GameObject("Light_ZA_Nave_Brasa");
            lg.transform.SetParent(root, false);
            lg.transform.position = shipB.center + Vector3.up * 2.2f;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.50f, 0.22f);
            l.intensity = 6.5f;
            l.range = 24f;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.7f;
            var el = lg.AddComponent<KharDunEnvLight>();
            el.LightMode = KharDunEnvLight.Mode.Fire;
            el.BaseIntensity = l.intensity;
            el.BaseRange = l.range;
            el.Priority = 3f;
            el.CullDistance = 70f;
            // fumaça densa subindo da nave
            var smoke = NewParticles(root, "ZA_Fumaca_Nave", shipB.center + Vector3.up * 1.5f, fx.SmokeAlpha);
            {
                var main = smoke.main;
                main.loop = true; main.duration = 4f; main.prewarm = true; main.playOnAwake = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
                main.startSize = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
                main.startColor = new Color(0.10f, 0.085f, 0.08f, 0.35f);
                main.maxParticles = 40;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = smoke.emission; em.rateOverTime = 4f;
                var sh = smoke.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = rad * 0.4f;
                var vel = smoke.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(0.4f, 0.9f); vel.y = new ParticleSystem.MinMaxCurve(0.6f, 1.0f); vel.z = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
                var col = smoke.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(new Color(0.9f, 0.6f, 0.45f), 0f), new GradientColorKey(Color.white, 0.4f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
                col.color = new ParticleSystem.MinMaxGradient(g);
                var sol = smoke.sizeOverLifetime; sol.enabled = true;
                sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
            }
            // pedras chamuscadas meio enterradas em arco atrás da nave (sulco do impacto)
            for (int i = 0; i < 7; i++)
            {
                float a = Mathf.Lerp(-2.3f, -0.6f, i / 6f) + (float)(rng.NextDouble() * 0.2 - 0.1);
                float d = rad + 1.6f + (float)rng.NextDouble() * 1.8f;
                float x = shipB.center.x + Mathf.Cos(a) * d, z = shipB.center.z + Mathf.Sin(a) * d;
                if (!hf.IsWalkableAt(x, z) && hf.SignedDistAt(x, z) < 0.6f) continue;
                if (NearSocket(x, z, 1.8f)) continue;
                SpawnKit(i % 3 == 0 ? "prop_basalt_columns" : "prop_rock_cluster", root, new Vector3(x, hf.HeightAt(x, z), z),
                    (float)rng.NextDouble() * 360f, Mathf.Lerp(0.35f, 0.75f, (float)rng.NextDouble()),
                    (float)(rng.NextDouble() * 30 - 15), (float)(rng.NextDouble() * 30 - 15), 0.12f, kitMat, 0.7f);
            }
        }

        private static bool NearSocket(float x, float z, float r)
        {
            var root = GameObject.Find("06_Gameplay_Sockets_And_Triggers");
            if (root == null) return false;
            foreach (Transform t in root.transform)
            {
                float dx = t.position.x - x, dz = t.position.z - z;
                if (dx * dx + dz * dz < r * r) return true;
            }
            return false;
        }

        private static GameObject FindPropByAsset(string asset)
        {
            foreach (var rn in ZoneAPropRoots)
            {
                var r = GameObject.Find(rn);
                if (r == null) continue;
                foreach (var tr in r.GetComponentsInChildren<Transform>(true))
                {
                    if (!PrefabUtility.IsAnyPrefabInstanceRoot(tr.gameObject)) continue;
                    var src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(tr.gameObject);
                    if (src != null && src.name == asset) return tr.gameObject;
                }
            }
            return null;
        }

        private static void BuildCampFire(KharDunZoneAHeightField hf, SceneCtx ctx, Transform parent, FxMaterials fx)
        {
            if (!ctx.HasHearth || !UseRealFireInCamps) return;
            var p = ctx.HearthSocketPos;
            p.y = hf.HeightAt(p.x, p.z) + 0.03f;
            var hearthLight = GameObject.Find("Light_CampCrystalHearth");
            if (hearthLight != null)
            {
                var l = hearthLight.GetComponent<Light>();
                if (l != null) { l.color = new Color(1f, 0.56f, 0.26f); l.intensity = Mathf.Min(l.intensity, 3.4f); l.range = Mathf.Min(Mathf.Max(l.range, 9f), 11f); }
            }
            // a fogueira de cristais do socket dá lugar ao fogo de verdade
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                var go = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject) ?? r.gameObject;
                var src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(go);
                if (src == null || !src.name.StartsWith("prop_crystal_cluster", StringComparison.Ordinal)) continue;
                Vector3 d = go.transform.position - ctx.HearthSocketPos; d.y = 0f;
                if (d.magnitude < 0.9f) go.SetActive(false);
            }
            CreateFire(parent, "ZA_Fogueira_Acampamento", p, 1f, fx, hearthLight == null);
        }

        // =====================================================================================
        // CRISTAIS AZUIS (transição para a zona B)
        // =====================================================================================
        private static void BuildCaveCrystals(KharDunZoneAHeightField hf, Transform parent, FxMaterials fx, Material kitCaveMat)
        {
            var root = new GameObject("ZA_Cristais_EntradaCaverna").transform;
            root.SetParent(parent, false);
            var crystalMat = GetOrCreateZoneAMaterial("Mat_ZoneA_CrystalBlue", m =>
            {
                m.SetColor("_BaseColor", new Color(0.20f, 0.62f, 0.95f, 1f));
                m.SetFloat("_Smoothness", 0.86f);
                m.SetFloat("_Metallic", 0.05f);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(0.25f, 1.35f, 2.4f));
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            });
            // pontos na rocha que encosta na área da caverna (sd 0,6..2,5 m), mais perto do arco
            var rng = new System.Random(4411);
            var cands = new List<Vector2>();
            for (int iz = 0; iz < hf.Nz; iz += 2)
            for (int ix = 0; ix < hf.Nx; ix += 2)
            {
                Vector3 v = hf.VertexPos(ix, iz);
                float d = Vector2.Distance(new Vector2(v.x, v.z), hf.CaveXZ);
                if (d < 3.5f || d > 15f) continue;
                float sd = hf.SignedDistAtVertex(ix, iz);
                if (sd < 0.7f || sd > 2.6f) continue;
                if (KharDunZoneAHeightField.InHillRect(v.x, v.z)) continue;
                cands.Add(new Vector2(v.x, v.z));
            }
            cands.Sort((a, b) => Vector2.Distance(a, hf.CaveXZ).CompareTo(Vector2.Distance(b, hf.CaveXZ)));
            var placed = new List<Vector2>();
            int made = 0;
            foreach (var c in cands)
            {
                if (made >= 6) break;
                bool far = true;
                foreach (var q in placed) if ((q - c).sqrMagnitude < 4.2f * 4.2f) { far = false; break; }
                if (!far) continue;
                placed.Add(c);
                var grp = new GameObject($"ZA_Cristal_{made}").transform;
                grp.SetParent(root, false);
                Vector3 b = new Vector3(c.x, hf.HeightAt(c.x, c.y), c.y);
                grp.position = b;
                float sc = made < 2 ? 1.6f : 1.0f;
                var g1 = SpawnKit("prop_crystal_cluster", grp, b, (float)rng.NextDouble() * 360f, 1.25f * sc, 8f, -6f, 0.15f, crystalMat, 1.0f * sc);
                var g2 = SpawnKit("prop_crystal_cluster", grp, b + new Vector3(0.7f, 0f, -0.5f) * sc, (float)rng.NextDouble() * 360f, 0.7f * sc, -14f, 10f, 0.12f, crystalMat, 0.6f * sc);
                SpawnKit("prop_rock_cluster", grp, b + new Vector3(-0.6f, 0f, 0.4f) * sc, (float)rng.NextDouble() * 360f, 0.9f * sc, 0f, 0f, 0.3f, kitCaveMat, 0.9f * sc);
                CreateFakeGlow(grp, b + Vector3.up * 0.8f * sc, 2.6f * sc, new Color(0.25f, 0.75f, 1f, 0.32f), fx.GlowAdd);
                if (made < 3)
                {
                    var lg = new GameObject($"Light_ZA_Cristal_{made}");
                    lg.transform.SetParent(grp, false);
                    lg.transform.position = b + Vector3.up * 1.4f;
                    var l = lg.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = new Color(0.30f, 0.78f, 1.0f);
                    l.intensity = 2.6f;
                    l.range = 8.5f;
                    l.shadows = LightShadows.None;
                    var el = lg.AddComponent<KharDunEnvLight>();
                    el.LightMode = KharDunEnvLight.Mode.CrystalPulse;
                    el.BaseIntensity = l.intensity;
                    el.BaseRange = l.range;
                    el.Priority = 1.6f;
                    el.CullDistance = 40f;
                }
                made++;
            }
            // cristais que sobraram nas arenas perto da caverna também ficam azuis
            var arenas = GameObject.Find("04_Arenas_Crystals_Lanterns_Cover");
            if (arenas != null)
                foreach (Transform ch in arenas.transform)
                {
                    var src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(ch.gameObject);
                    string n = src != null ? src.name : ch.name;
                    if (!n.Contains("crystal")) continue;
                    foreach (var mr in ch.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var mats = mr.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++) mats[i] = crystalMat;
                        mr.sharedMaterials = mats;
                    }
                    var l = ch.GetComponentInChildren<Light>();
                    if (l != null) { l.color = new Color(0.30f, 0.78f, 1.0f); l.intensity = Mathf.Min(l.intensity, 2.4f); }
                }
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type != LightType.Point || !l.name.StartsWith("Light_Arena_", StringComparison.Ordinal)) continue;
                l.color = new Color(0.30f, 0.78f, 1.0f);
                l.intensity = Mathf.Min(l.intensity, 2.4f);
                l.range = Mathf.Min(l.range, 10f);
            }
        }

        private static Material GetOrCreateZoneAMaterial(string name, Action<Material> cfg)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            string path = $"{ZoneAMatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(lit) { name = name, enableInstancing = true };
                cfg(m);
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                if (m.shader != lit) m.shader = lit;
                cfg(m);
                EditorUtility.SetDirty(m);
            }
            return m;
        }

        // =====================================================================================
        // LUZ, CLIMA, NEBLINA, CINZA NO AR
        // =====================================================================================
        private static Light ZoneALights()
        {
            Light sun = null;
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l == null || l.type != LightType.Directional) continue;
                if (sun == null && l.shadows != LightShadows.None) { sun = l; continue; }
                l.enabled = false; // 1 direcional só (o fill frio azul deixava o deserto chapado e "noturno")
            }
            if (sun == null)
            {
                var env = GameObject.Find("00_Lighting_Camera_PostFX");
                var go = new GameObject("DirectionalLight_ZoneA_Sun");
                if (env != null) go.transform.SetParent(env.transform, false);
                sun = go.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.enabled = true;
            sun.name = "DirectionalLight_ZoneA_LuzFria";
            sun.shadows = LightShadows.Soft;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;
            sun.shadowNearPlane = 10f;
            sun.transform.rotation = Quaternion.Euler(33f, 62f, 0f);

            // luzes de gameplay ficam; a luz fria da entrada da caverna fica mais contida
            var caveLight = GameObject.Find("Light_CaveEntrance_Cyan");
            if (caveLight != null)
            {
                var l = caveLight.GetComponent<Light>();
                if (l != null) { l.color = new Color(0.32f, 0.78f, 1.0f); l.intensity = Mathf.Min(l.intensity, 3.2f); }
            }
            var core = GameObject.Find("Light_ShipCrackedCore_Amber");
            if (core != null)
            {
                var l = core.GetComponent<Light>();
                if (l != null) { l.color = new Color(1f, 0.55f, 0.25f); l.intensity = Mathf.Min(l.intensity, 3.0f); }
            }
            return sun;
        }

        private static KharDunAtmosphereKey[] ZoneAAtmosphereKeys()
        {
            KharDunAtmosphereKey K(string n, float axis, Color sunC, float sunI, Color sky, Color eq, Color gr, Color fog, float fogD,
                float exp, float sat, float con, Color filter, float vig)
                => new KharDunAtmosphereKey
                {
                    Name = n, AxisValue = axis, SunColor = sunC, SunIntensity = sunI, SunEuler = new Vector3(47f, 62f, 0f),
                    SunShadowStrength = 0.68f, AmbientSky = sky, AmbientEquator = eq, AmbientGround = gr, FogColor = fog,
                    FogDensity = fogD, PostExposure = exp, Saturation = sat, Contrast = con, ColorFilter = filter, Vignette = vig
                };
            // v2.2: luz do dia QUENTE e clara (chão legível, herói/monstros destacados); esfria só perto da caverna
            return new[]
            {
                K("A1_NaveCaida", 24f, new Color(1.00f, 0.90f, 0.76f), 2.55f,
                    new Color(0.52f, 0.54f, 0.60f), new Color(0.44f, 0.39f, 0.33f), new Color(0.24f, 0.19f, 0.14f),
                    new Color(0.50f, 0.44f, 0.38f), 0.0040f, 0.35f, -2f, 10f, new Color(1.00f, 0.97f, 0.92f), 0.22f),
                K("A2_Trilhas", 110f, new Color(0.99f, 0.90f, 0.78f), 2.45f,
                    new Color(0.50f, 0.52f, 0.59f), new Color(0.42f, 0.38f, 0.33f), new Color(0.23f, 0.19f, 0.14f),
                    new Color(0.48f, 0.43f, 0.38f), 0.0045f, 0.32f, -4f, 11f, new Color(1.00f, 0.97f, 0.93f), 0.24f),
                K("A4_EntradaCaverna", 208f, new Color(0.86f, 0.84f, 0.90f), 2.0f,
                    new Color(0.40f, 0.43f, 0.52f), new Color(0.32f, 0.31f, 0.32f), new Color(0.16f, 0.14f, 0.13f),
                    new Color(0.30f, 0.30f, 0.33f), 0.0060f, 0.25f, -4f, 13f, new Color(0.96f, 0.97f, 1.00f), 0.30f)
            };
        }

        /// <summary>Neblina rasteira: partículas horizontais grandes e quase transparentes sobre o andável.</summary>
        private static void BuildGroundMist(KharDunZoneAHeightField hf, Transform parent, FxMaterials fx)
        {
            var root = new GameObject("ZA_NeblinaRasteira").transform;
            root.SetParent(parent, false);
            var mistMat = MistMaterial(fx);
            int made = 0;
            for (float z = 8f; z < hf.Hm; z += 22f)
            for (float x = 8f; x < hf.Wm; x += 26f)
            {
                // só onde tem andável no bloco
                int walk = 0;
                for (float dz = -6f; dz <= 6f; dz += 3f)
                for (float dx = -6f; dx <= 6f; dx += 3f)
                    if (hf.IsWalkableAt(x + dx, z + dz)) walk++;
                if (walk < 6) continue;
                float y = hf.HeightAt(x, z) + 0.35f;
                var ps = NewParticles(root, $"ZA_Neblina_{made:00}", new Vector3(x, y, z), mistMat);
                var main = ps.main;
                main.loop = true; main.duration = 10f; main.prewarm = true; main.playOnAwake = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(12f, 18f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(7f, 12f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(0.62f, 0.56f, 0.48f, 0.06f); // poeira quente
                main.maxParticles = 14;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = ps.emission; em.rateOverTime = 0.9f;
                var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(16f, 0.3f, 14f);
                var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(0.15f, 0.35f); vel.y = new ParticleSystem.MinMaxCurve(0f, 0f); vel.z = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
                var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
                var col = ps.colorOverLifetime; col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
                col.color = new ParticleSystem.MinMaxGradient(g);
                var psr = ps.GetComponent<ParticleSystemRenderer>();
                psr.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // neblina não faz manchas de sombra no chão
                psr.receiveShadows = false;
                psr.sortingFudge = 10f;
                made++;
            }
        }

        private static Material MistMaterial(FxMaterials fx)
        {
            string path = $"{ZoneAMatDir}/Mat_ZoneA_Mist.mat";
            var fresh = HD2DEnvironmentController.CreateDarkAbyssParticleMaterial("Mat_ZoneA_Mist", fx.GlowTex, new Color(1f, 1f, 1f, 1f), false);
            if (fresh == null) return fx.SmokeAlpha;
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

        /// <summary>Cinza fina caindo no ar (bem esparsa).</summary>
        private static void BuildAshFall(KharDunZoneAHeightField hf, Transform parent)
        {
            var fx = new FxMaterials();
            var ps = NewParticles(parent, "ZA_CinzaNoAr", new Vector3(hf.Wm * 0.5f, 9f, hf.Hm * 0.5f), fx.SmokeAlpha);
            var main = ps.main;
            main.loop = true; main.duration = 8f; main.prewarm = true; main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.52f, 0.46f, 0.55f), new Color(0.38f, 0.36f, 0.33f, 0.45f)); // poeira seca
            main.gravityModifier = 0.015f;
            main.maxParticles = 700;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 70f;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(hf.Wm + 10f, 6f, hf.Hm + 10f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.3f, 0.7f); vel.y = new ParticleSystem.MinMaxCurve(-0.35f, -0.15f); vel.z = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.3f;
        }

        // =====================================================================================
        // CAPTURAS (mesmos enquadramentos A_1..A_4 do world-env + 1 aberta na câmera do jogo)
        // =====================================================================================
        private static void ZoneACapture(string phase)
        {
            var ctx = SceneCtx.Create(Cenario.A);
            string dir = Path.Combine(ZoneACaptureRoot, phase);
            Directory.CreateDirectory(dir);
            var shots = new List<Shot>
            {
                new Shot("A_1_deserto_nave", 11, 21, -35f, 24f),
                new Shot("A_2_areia_pedra", 26, 20, -35f, 24f),
                new Shot("A_3_rocha", 45, 20, -35f, 24f),
                new Shot("A_4_entrada_caverna", 63, 13, 45f, 24f),
                new Shot("A_5_aberta_camera_jogo", 22, 22, -35f, 40f),
                new Shot("A_6_visao_geral_qa", 36, 22, -35f, 150f) { Pitch = 52f, NoFog = true },
                new Shot("A_7_tamanho_mapa_topo", 36, 22, 0f, 260f) { Pitch = 70f, NoFog = true },
            };
            Camera cam = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (cam == null) { Debug.LogError("[ZonaA] sem câmera"); return; }
            Vector3 oldPos = cam.transform.position;
            Quaternion oldRot = cam.transform.rotation;
            float oldFar = cam.farClipPlane;
            var atmo = UnityEngine.Object.FindFirstObjectByType<KharDunZoneAtmosphere>();
            bool scaled = IsZoneALayoutScaled();
            float unscaledK = 1.6f / KharDunCenarioAGridData.TileSizeMeters;
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (ps.transform.parent != null && ps.transform.parent.GetComponent<ParticleSystem>() != null) continue;
                ps.Simulate(8f, true, true, false);
            }
            Physics.SyncTransforms();
            try
            {
                foreach (var shot in shots)
                {
                    Vector3 focus = ctx.WorldPos(shot.Gx, shot.Gy);
                    // "antes" = cena ainda na planta de 1,6 m/tile: mesmo enquadramento lógico (mesmo tile)
                    if (!scaled) { focus.x *= unscaledK; focus.z *= unscaledK; }
                    focus.y = SampleSceneGround(focus);
                    Quaternion rot = Quaternion.Euler(shot.Pitch, shot.Yaw, 0f);
                    cam.transform.rotation = rot;
                    cam.transform.position = focus + Vector3.up * 1.0f - rot * Vector3.forward * shot.Dist;
                    cam.farClipPlane = Mathf.Max(oldFar, 600f);
                    if (atmo != null) atmo.ApplyAt(focus);
                    bool fogWas = RenderSettings.fog;
                    if (shot.NoFog) RenderSettings.fog = false;
                    var hidden = EmulateOccluderFader(cam, focus);
                    foreach (var veg in UnityEngine.Object.FindObjectsByType<KharDunZoneAVegetation>(FindObjectsSortMode.None)) veg.Draw(cam);
                    try { RenderToPng(cam, Path.Combine(dir, shot.Name + ".png")); }
                    finally { RestoreOccluders(hidden); RenderSettings.fog = fogWas; }
                }
            }
            finally
            {
                cam.transform.SetPositionAndRotation(oldPos, oldRot);
                cam.farClipPlane = oldFar;
                if (atmo != null) atmo.ApplyAt(ctx.DefaultFocus);
            }
            Debug.Log($"[ZonaA] {shots.Count} capturas '{phase}' em {dir}");
        }

        private static float SampleSceneGround(Vector3 p)
        {
            var hits = Physics.RaycastAll(new Vector3(p.x, p.y + 8f, p.z), Vector3.down, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = p.y; bool found = false;
            foreach (var h in hits)
            {
                if (h.normal.y < 0.45f) continue;
                if (h.point.y > p.y + 2.2f || h.point.y < p.y - 1.6f) continue;
                if (!found || h.point.y > best) { best = h.point.y; found = true; }
            }
            return best;
        }
    }
}
