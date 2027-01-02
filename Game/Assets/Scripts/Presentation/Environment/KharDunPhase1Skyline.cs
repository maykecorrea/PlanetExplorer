using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// FASE 1 AAA (Khar-Dûn Cenário A): luz/cor limpa + horizonte aberto em camadas de profundidade.
    /// - Troca o paredão de cratera (malha "ZA_Montanhas_ForaDoGrid", 10–46 m, textura repetida) por uma borda baixa com brechas
    ///   e uma planície de cinza que some na bruma (cópia da malha original rebaixada; a original só é escondida).
    /// - 4 camadas de silhueta (morros, mesas, picos, cordilheira com vulcão) + 3 faixas de bruma com parallax por camada.
    /// - Céu procedural (sol, luas, nuvens altas) no lugar do fundo de cor sólida marrom.
    /// - Clima por zona novo (<see cref="KharDunPhase1SkylineRules.BuildAtmosphereKeys"/>), sombra suave, luz de preenchimento fria
    ///   do céu e limpeza do pós (sem grão/aberração/distorção, balanço de branco leve).
    /// - Limites invisíveis (colisores) onde era o paredão; o grid continua sendo a regra de onde se anda.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KharDunPhase1Skyline : MonoBehaviour
    {
        public const string RootName = "ZA_HorizonteAAA";
        private const string OuterMountainsName = "ZA_Montanhas_ForaDoGrid";
        private const string OuterMountainsResource = "Meshes/KharDun/ZoneA/ZoneA_OuterMountains";

        private struct ParallaxLayer { public Transform T; public float Factor; public bool IsPanorama; }

        private readonly List<ParallaxLayer> _parallax = new List<ParallaxLayer>(8);
        private readonly List<Object> _owned = new List<Object>(16);
        private readonly List<Material> _hazeMats = new List<Material>(8);
        private readonly List<Volume> _volumes = new List<Volume>(4);
        private readonly List<GameObject> _panoramaFogVeilGos = new List<GameObject>(4);
        private readonly List<GameObject> _legacyMistGos = new List<GameObject>(4);
        private GameObject _perimeterCollidersRoot;
        private GameObject _nearSkirtGo;
        private GameObject _loweredOuterMountainsGo;
        private bool _frontierCompatApplied;
        private bool _duplicateVeilsPruned;
        private KharDunZoneAtmosphere _zone;
        private KharDunSceneRuntimeController _runtime;
        private Material _skyMat;
        private Light _fill;
        private float _nextPostRefresh;

        public bool HasLoweredRim { get; private set; }
        public int LayerCount { get; private set; }
        public EndlessHorizonVistaController AtmosphericVeils { get; private set; }
        public ProceduralFoliageCarpetController SteppeCarpet { get; private set; }

        public static KharDunPhase1Skyline EnsureInScene(KharDunSceneRuntimeController runtime)
        {
            if (runtime == null || runtime.SceneKind != KharDunSceneKind.CenarioA_CrateraDaNave) return null;
            var existing = FindFirstObjectByType<KharDunPhase1Skyline>();
            if (existing != null) return existing;
            var go = new GameObject(RootName);
            if (runtime.gameObject.scene.IsValid()) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, runtime.gameObject.scene);
            var sky = go.AddComponent<KharDunPhase1Skyline>();
            sky._runtime = runtime;
            sky.Build();
            return sky;
        }

        private void Build()
        {
            _zone = FindFirstObjectByType<KharDunZoneAtmosphere>();
            var layerShader = LoadShader("Shaders/Environment/PD_KharDunSkylineLayer", "PlanetDiscover/KharDun/SkylineLayer");
            var mistShader = LoadShader("Shaders/Environment/PD_KharDunSkylineMist", "PlanetDiscover/KharDun/SkylineMist");
            var skyShader = LoadShader("Shaders/Environment/PD_KharDunSkyAAA", "PlanetDiscover/KharDun/SkyAAA");
            var panoramaShader = LoadShader("Shaders/Environment/PD_HorizonParallaxPanorama", "PlanetDiscover/Environment/HorizonParallaxPanorama");

            RemoveLegacyBlockyBorderRocks();
            ApplyAtmosphere();
            Material groundMat = LowerOuterMountains();
            var effectiveLayerShader = layerShader ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit");
            if (effectiveLayerShader != null)
            {
                BuildSkirt(groundMat, effectiveLayerShader);
            }
            if (!TryBuildPanoramicImageLayers(panoramaShader))
            {
                if (effectiveLayerShader != null) BuildLayers(effectiveLayerShader);
                if (mistShader != null) BuildMist(mistShader);
            }
            BuildPerimeterColliders();
            SealZoneABoundaryWallsAndGroundOrphanSwords();
            SetupSky(skyShader);
            SetupSunAndFill();
            CleanPost(true);
            BuildHorizonAtmosphericVeilsAndGroundCarpet();
            if (IsFrontierActive())
                ApplyFrontierCompatibilityMode();
            PruneDuplicateFogVeilsIfVistaActive();
        }

        private bool IsFrontierActive()
        {
            var ext = FindFirstObjectByType<KharDunOpenFrontierExtension>();
            return ext != null && (!gameObject.scene.IsValid() || ext.gameObject.scene == gameObject.scene);
        }

        /// <summary>
        /// Desliga colisores/malhas legadas que cortam ou bloqueiam a Fronteira 1000×1000 m quando ativa:
        /// ZA_Limites_Invisiveis, ZA_Planicie_Perto (y=-3.5m) e HorizonCloud_01..06.
        /// </summary>
        public void ApplyFrontierCompatibilityMode()
        {
            if (_perimeterCollidersRoot == null)
            {
                var found = transform.Find("ZA_Limites_Invisiveis");
                if (found != null) _perimeterCollidersRoot = found.gameObject;
            }
            if (_perimeterCollidersRoot != null)
            {
                foreach (var col in _perimeterCollidersRoot.GetComponentsInChildren<Collider>(true))
                    if (col != null) col.enabled = false;
                _perimeterCollidersRoot.SetActive(false);
            }

            if (_nearSkirtGo == null)
            {
                var found = transform.Find("ZA_Planicie_Perto");
                if (found != null) _nearSkirtGo = found.gameObject;
            }
            if (_nearSkirtGo != null)
                _nearSkirtGo.SetActive(false);

            if (_loweredOuterMountainsGo != null)
            {
                foreach (var mr in _loweredOuterMountainsGo.GetComponentsInChildren<MeshRenderer>(true))
                    if (mr != null) mr.enabled = false;
                _loweredOuterMountainsGo.SetActive(false);
            }

            var scene = gameObject.scene;
            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                var tr = allTransforms[i];
                if (tr == null || (scene.IsValid() && tr.gameObject.scene != scene)) continue;
                if (tr.name.StartsWith("HorizonCloud_", System.StringComparison.OrdinalIgnoreCase))
                {
                    tr.gameObject.SetActive(false);
                }
                else if (tr.name.Equals(OuterMountainsName, System.StringComparison.OrdinalIgnoreCase)
                    || tr.name.Equals(OuterMountainsName + "_AAA", System.StringComparison.OrdinalIgnoreCase))
                {
                    var outerMr = tr.GetComponent<MeshRenderer>();
                    if (outerMr != null) outerMr.enabled = false;
                    tr.gameObject.SetActive(false);
                }
            }

            _frontierCompatApplied = true;
            PruneDuplicateFogVeilsIfVistaActive();
        }

        private void PruneDuplicateFogVeilsIfVistaActive()
        {
            bool vistaActive = AtmosphericVeils != null
                || FindFirstObjectByType<EndlessHorizonVistaController>() != null;
            if (!vistaActive) return;

            for (int i = 0; i < _panoramaFogVeilGos.Count; i++)
                if (_panoramaFogVeilGos[i] != null) _panoramaFogVeilGos[i].SetActive(false);
            for (int i = 0; i < _legacyMistGos.Count; i++)
                if (_legacyMistGos[i] != null) _legacyMistGos[i].SetActive(false);

            _duplicateVeilsPruned = true;
        }

        /// <summary>
        /// Remove completamente as antigas pedras/paredões flutuantes de borda (<c>EnvF1_Bordas</c> / <c>Edge_prop_*</c>)
        /// da superfície da Zona A — os colisores invisíveis em <see cref="BuildPerimeterColliders"/> preservam o limite jogável.
        /// </summary>
        private void RemoveLegacyBlockyBorderRocks()
        {
            var scene = gameObject.scene;
            var faders = FindObjectsByType<KharDunEdgeOccluderFader>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < faders.Length; i++)
            {
                if (faders[i] != null && (!scene.IsValid() || faders[i].gameObject.scene == scene))
                    faders[i].EdgeRenderers = new Renderer[0];
            }

            var toRemove = new List<GameObject>();
            var allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                var tr = allTransforms[i];
                if (tr == null || (scene.IsValid() && tr.gameObject.scene != scene)) continue;
                string n = tr.name;
                if (n.Equals("EnvF1_Bordas", System.StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("Edge_prop_cliff_ledge_block", System.StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("Edge_prop_fissured_cliff_block", System.StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("Edge_prop_basalt_columns", System.StringComparison.OrdinalIgnoreCase)
                    || n.StartsWith("Edge_prop_rock_cluster", System.StringComparison.OrdinalIgnoreCase))
                {
                    toRemove.Add(tr.gameObject);
                }
            }
            for (int i = 0; i < toRemove.Count; i++)
            {
                var go = toRemove[i];
                if (go == null) continue;
                go.SetActive(false);
                if (Application.isPlaying) Destroy(go);
                else DestroyImmediate(go);
            }
        }

        /// <summary>
        /// Veda frestas de céu em segmentos de muralhas de borda de Areias de Khar-Dûn (estendendo saia/sobreposição e
        /// substituindo caixas chapadas preto/azul por rocha desértica quente) e aterra/limpa qualquer espada roxa
        /// flutuante órfã acima dos cristais ou do solo.
        /// </summary>
        private void SealZoneABoundaryWallsAndGroundOrphanSwords()
        {
            var scene = gameObject.scene;
            var hf = KharDunZoneAHeightField.GetOrCreateShared();
            var renderers = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            for (int i = 0; i < renderers.Length; i++)
            {
                var mr = renderers[i];
                if (mr == null || (scene.IsValid() && mr.gameObject.scene != scene)) continue;
                var tr = mr.transform;
                string n = tr.name;

                // A) Veda segmentos de parede de borda com folga/saia no terreno e estilo de rocha desértica
                bool isBoundaryWall =
                    n.IndexOf("BoundaryWall", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("BorderWall", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("EdgeWall", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("Paredao", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("ZA_Borda", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (isBoundaryWall)
                {
                    Vector3 sc = tr.localScale;
                    tr.localScale = new Vector3(sc.x * 1.14f, sc.y * 1.08f, sc.z * 1.14f);
                    Vector3 p = tr.position;
                    float gy = hf.HeightAt(p.x, p.z);
                    if (mr.bounds.min.y > gy - 1.2f)
                        tr.position = new Vector3(p.x, p.y - (mr.bounds.min.y - (gy - 1.4f)), p.z);

                    var mat = mr.sharedMaterial;
                    if (mat != null)
                    {
                        Color col = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : (mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.gray);
                        bool flatDarkBlueOrBlack = (col.r < 0.14f && col.g < 0.18f && col.b < 0.34f) || (col.b > col.r * 1.35f && col.r < 0.25f);
                        if (flatDarkBlueOrBlack)
                        {
                            var desertMat = Own(new Material(mat) { name = mat.name + "_DesertRock" });
                            Color desertSandRock = new Color(0.46f, 0.34f, 0.24f, 1f);
                            if (desertMat.HasProperty("_BaseColor")) desertMat.SetColor("_BaseColor", desertSandRock);
                            if (desertMat.HasProperty("_Color")) desertMat.SetColor("_Color", desertSandRock);
                            if (desertMat.HasProperty("_Smoothness")) desertMat.SetFloat("_Smoothness", 0.12f);
                            mr.sharedMaterial = desertMat;
                        }
                    }
                    continue;
                }

                // B) Corrige espada roxa/vazio flutuando no ar acima do cristal/chão em Areias de Khar-Dûn
                bool isSwordMesh =
                    n.IndexOf("void_greatsword", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("ValeriusLavaBlade_Kneel", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("prop_sword", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (isSwordMesh)
                {
                    if (tr.GetComponentInParent<CharacterWeaponAttachmentController>() != null) continue;
                    var kneel = tr.GetComponentInParent<KneelingBladePoseDriver>();
                    if (kneel != null && kneel.IsReady && kneel.gameObject.activeInHierarchy) continue;

                    if (n.IndexOf("ValeriusLavaBlade_Kneel", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        mr.gameObject.SetActive(false);
                        continue;
                    }

                    float gy = hf.HeightAt(tr.position.x, tr.position.z);
                    float bottomY = mr.bounds.min.y;
                    if (bottomY > gy + 0.35f)
                    {
                        float drop = bottomY - (gy - 0.10f);
                        tr.position = new Vector3(tr.position.x, tr.position.y - drop, tr.position.z);
                    }
                }
            }
        }

        private static Shader LoadShader(string res, string name)
        {
            var s = Resources.Load<Shader>(res);
            if (s == null) s = Shader.Find(name);
            return s != null && s.isSupported ? s : null;
        }

        private T Own<T>(T o) where T : Object { if (o != null) _owned.Add(o); return o; }

        // ------------------------------------------------------------------ clima
        private void ApplyAtmosphere()
        {
            if (_zone == null) return;
            _zone.Keys = KharDunPhase1SkylineRules.BuildAtmosphereKeys();
            _zone.SmoothSeconds = 2.2f;
            _zone.SnapToFocus();
        }

        // ------------------------------------------------------------------ paredão -> borda baixa
        /// <summary>
        /// Rebaixa o paredão: a malha das montanhas de fora do grid e a margem de 8 m dos pedaços do chão fino ("ZA_Chao_NN").
        /// Cópia legível da malha original (Resources) -> renderer novo; o renderer antigo só é desligado (pode estar em
        /// static batching). O MeshCollider original do chão fica como está (o grid continua mandando em onde se anda).
        /// </summary>
        private Material LowerOuterMountains()
        {
            var old = GameObject.Find(OuterMountainsName);
            Material mat = null;
            if (old != null)
            {
                var mr = old.GetComponent<MeshRenderer>();
                mat = mr != null ? mr.sharedMaterial : null;
                if (LowerRenderer(old, Resources.Load<Mesh>(OuterMountainsResource), recolorPlain: true)) HasLoweredRim = true;
            }
            var chunks = new List<MeshRenderer>(48);
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (r != null && r.gameObject.scene == gameObject.scene && r.name.StartsWith("ZA_Chao_", System.StringComparison.Ordinal)) chunks.Add(r);
            foreach (var r in chunks)
            {
                string idx = r.name.Substring("ZA_Chao_".Length);
                var src = Resources.Load<Mesh>("Meshes/KharDun/ZoneA/ZoneA_Terrain_" + idx);
                LowerRenderer(r.gameObject, src, recolorPlain: false);
            }
            return mat;
        }

        private bool LowerRenderer(GameObject old, Mesh src, bool recolorPlain)
        {
            var oldMr = old != null ? old.GetComponent<MeshRenderer>() : null;
            if (oldMr == null || !oldMr.enabled) return false;
            if (src == null || !src.isReadable)
            {
                var mf = old.GetComponent<MeshFilter>();
                src = mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable && !mf.sharedMesh.name.StartsWith("Combined") ? mf.sharedMesh : null;
            }
            if (src == null) return false;
            var srcV = src.vertices;
            var t = old.transform;
            bool any = false;
            for (int i = 0; i < srcV.Length && !any; i++)
            {
                Vector3 w = t.TransformPoint(srcV[i]);
                if (KharDunPhase1SkylineRules.LoweringBlend(KharDunPhase1SkylineRules.OutsideDistance(w.x, w.z)) > 0f
                    && KharDunPhase1SkylineRules.LoweredOuterHeight(w.x, w.z, w.y) < w.y - 0.01f) any = true;
            }
            if (!any) return false;

            var mesh = Own(Instantiate(src));
            mesh.name = src.name + "_AAA";
            var v = mesh.vertices;
            var nrm = mesh.normals;
            var c = mesh.colors;
            bool hasN = nrm != null && nrm.Length == v.Length;
            bool hasCol = c != null && c.Length == v.Length;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 w = t.TransformPoint(v[i]);
                float s = KharDunPhase1SkylineRules.OutsideDistance(w.x, w.z);
                float blend = KharDunPhase1SkylineRules.LoweringBlend(s);
                if (blend <= 0f) continue;
                float ny = KharDunPhase1SkylineRules.LoweredOuterHeight(w.x, w.z, w.y);
                float drop = w.y - ny;
                if (drop <= 0.001f) continue;
                v[i] = t.InverseTransformPoint(new Vector3(w.x, ny, w.z));
                if (hasN)
                {
                    float k = blend * Mathf.Clamp01(drop / 0.6f);
                    Vector3 nT = t.InverseTransformDirection(KharDunPhase1SkylineRules.RimTargetNormal(w.x, w.z));
                    nrm[i] = Vector3.Slerp(nrm[i], nT, k).normalized;
                }
                if (hasCol)
                {
                    float r = recolorPlain ? KharDunPhase1SkylineRules.Smooth(14f, 34f, s) : 0f;
                    // menos "rocha" onde o paredão virou chão baixo (a textura de rocha esticada era o padrão repetido)
                    float k = Mathf.Max(r, blend * Mathf.Clamp01(drop / 4f) * 0.6f);
                    c[i].r = Mathf.Lerp(c[i].r, Mathf.Min(c[i].r, 0.32f), k);
                }
            }
            mesh.vertices = v;
            if (hasN) mesh.normals = nrm; else mesh.RecalculateNormals();
            if (hasCol) mesh.colors = c;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            var go = new GameObject(old.name + "_AAA");
            go.layer = old.layer;
            go.transform.SetParent(t.parent, false);
            go.transform.SetPositionAndRotation(t.position, t.rotation);
            go.transform.localScale = t.localScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr2 = go.AddComponent<MeshRenderer>();
            mr2.sharedMaterials = oldMr.sharedMaterials;
            mr2.shadowCastingMode = oldMr.shadowCastingMode;
            mr2.receiveShadows = true;
            mr2.lightProbeUsage = oldMr.lightProbeUsage;
            oldMr.enabled = false;
            if (old.name == OuterMountainsName) _loweredOuterMountainsGo = go;
            return true;
        }

        // ------------------------------------------------------------------ planície de cinza até o horizonte
        private void BuildSkirt(Material groundMat, Shader layerShader)
        {
            Vector2 c = KharDunPhase1SkylineRules.MapCenter;
            float reach = KharDunPhase1SkylineRules.OuterMeshReach - 6f;
            float[] nearD = { 0f, 6f, 14f, 26f, 42f, 64f, 92f, 130f, 180f };
            float[] farD = { 380f, 460f, 560f, 700f, 880f, 1100f, 1360f, 1660f, 2000f };
            const int seg = 256;

            if (groundMat != null)
            {
                var near = BuildSkirtMesh("ZoneA_Skirt_Near", c, reach, nearD, seg, true);
                var go = new GameObject("ZA_Planicie_Perto");
                go.transform.SetParent(transform, false);
                go.transform.position = new Vector3(0f, -3.5f, 0f);
                go.AddComponent<MeshFilter>().sharedMesh = near;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = groundMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
                _nearSkirtGo = go;
            }
            var far = BuildSkirtMesh("ZoneA_Skirt_Far", c, reach, farD, seg, false);
            var fgo = new GameObject("ZA_Planicie_Longe");
            fgo.transform.SetParent(transform, false);
            fgo.AddComponent<MeshFilter>().sharedMesh = far;
            var fmr = fgo.AddComponent<MeshRenderer>();
            var fm = Own(new Material(layerShader) { name = "MAT_ZA_PlanicieLonge" });
            fm.SetFloat("_FogMix", 1f);
            fm.SetFloat("_StreakAmount", 0.15f);
            fm.SetFloat("_RimStrength", 0f);
            _hazeMats.Add(fm);
            fmr.sharedMaterial = fm;
            fmr.shadowCastingMode = ShadowCastingMode.Off;
            fmr.receiveShadows = false;
        }

        private static float[] Concat(float[] a, float[] b)
        {
            var r = new float[a.Length + b.Length - 1];
            a.CopyTo(r, 0);
            for (int i = 1; i < b.Length; i++) r[a.Length + i - 1] = b[i];
            return r;
        }

        private Mesh BuildSkirtMesh(string name, Vector2 c, float reach, float[] dist, int seg, bool dryEarthLayout)
        {
            int rings = dist.Length;
            var verts = new Vector3[(seg + 1) * rings];
            var norms = new Vector3[verts.Length];
            var cols = new Color[verts.Length];
            var uv0 = new Vector2[verts.Length];
            var uv1 = new Vector2[verts.Length];
            float x0 = -reach, z0 = -reach, x1 = KharDunPhase1SkylineRules.MapWidth + reach, z1 = KharDunPhase1SkylineRules.MapHeight + reach;
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                // raio até a borda do retângulo expandido (onde a malha rebaixada termina)
                float tx = dir.x > 1e-4f ? (x1 - c.x) / dir.x : dir.x < -1e-4f ? (x0 - c.x) / dir.x : float.MaxValue;
                float tz = dir.y > 1e-4f ? (z1 - c.y) / dir.y : dir.y < -1e-4f ? (z0 - c.y) / dir.y : float.MaxValue;
                float r0 = Mathf.Min(tx, tz);
                for (int k = 0; k < rings; k++)
                {
                    float d = dist[k];
                    Vector2 p = c + dir * (r0 + d);
                    float inner = KharDunPhase1SkylineRules.LoweredOuterHeight(p.x, p.y, 999f) - 0.06f;
                    float dune = (KharDunPhase1SkylineRules.Noise2(p.x * 0.012f, p.y * 0.012f) - 0.5f) * 2.4f
                                 * KharDunPhase1SkylineRules.Smooth(0f, 40f, d) * (1f - KharDunPhase1SkylineRules.Smooth(300f, 700f, d));
                    float y = Mathf.Lerp(inner, KharDunPhase1SkylineRules.SkirtHeight(d) + dune, KharDunPhase1SkylineRules.Smooth(0f, 40f, d));
                    if (!dryEarthLayout && dist[0] > 0f && k == 0) y -= 0.08f; // por baixo da fronteira AAA (sem z-fight)
                    int idx = i * rings + k;
                    verts[idx] = new Vector3(p.x, y, p.y);
                    norms[idx] = Vector3.up;
                    if (dryEarthLayout)
                    {
                        cols[idx] = new Color(0.22f, 0f, 0f, 0.92f);
                        uv0[idx] = p;
                        uv1[idx] = new Vector2(KharDunZoneAHeightField.BandCoord(p.x, p.y), 1f);
                    }
                    else
                    {
                        float tone = 0.92f + 0.16f * KharDunPhase1SkylineRules.Noise2(p.x * 0.02f, p.y * 0.02f);
                        Color warmSandTint = new Color(0.58f, 0.46f, 0.34f, 1f);
                        cols[idx] = warmSandTint * tone;
                        cols[idx].a = 0f;
                        float haze = Mathf.Pow(KharDunPhase1SkylineRules.Smooth(380f, 1900f, d), 0.8f) * 0.9f;
                        uv0[idx] = new Vector2(haze, 0f);
                        uv1[idx] = new Vector2(a * 40f, 0f);
                    }
                }
            }
            var tris = new int[seg * (rings - 1) * 6];
            int t = 0;
            for (int i = 0; i < seg; i++)
            for (int k = 0; k < rings - 1; k++)
            {
                int a0 = i * rings + k, a1 = a0 + 1, b0 = (i + 1) * rings + k, b1 = b0 + 1;
                // normal para cima (horário visto de cima)
                tris[t++] = a0; tris[t++] = a1; tris[t++] = b0;
                tris[t++] = b0; tris[t++] = a1; tris[t++] = b1;
            }
            var m = Own(new Mesh { name = name, indexFormat = IndexFormat.UInt32 });
            m.vertices = verts;
            m.colors = cols;
            m.SetUVs(0, uv0);
            m.SetUVs(1, uv1);
            m.triangles = tris;
            m.RecalculateNormals();
            var n = m.normals;
            for (int i = 0; i < n.Length; i++) if (n[i].y < 0f) n[i] = -n[i];
            m.normals = n;
            if (dryEarthLayout) m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ camadas panorâmicas AAA multi-camadas (imagens com movimento + parallax)
        private struct PanoramaRingSpec
        {
            public string Name;
            public string ResourcePath;
            public float Radius;
            public float BottomY;
            public float TopY;
            public float Parallax;
            public float TileU;
            public float OffsetU;
            public float ScrollSpeed;
            public float WaveAmp;
            public float WaveSpeed;
            public float HazeBlend;
            public float SunRim;
            public float BottomFade;
            public float TopFade;
            public float BottomMistHeight;
            public float BottomMistStrength;
            public float Opacity;
            public float PulseAmp;
            public float PulseSpeed;
            public float EmberGlow;
            public int RenderQueue;
            public Color Tint;
        }

        private bool TryBuildPanoramicImageLayers(Shader panoramaShader)
        {
            if (panoramaShader == null) return false;
            var farTex = Resources.Load<Texture2D>("Textures/Environment/HorizonAAA/tex_khardun_horizon_far_peaks");
            var midTex = Resources.Load<Texture2D>("Textures/Environment/HorizonAAA/tex_khardun_horizon_mid_mesas");
            var nearTex = Resources.Load<Texture2D>("Textures/Environment/HorizonAAA/tex_khardun_horizon_near_dunes");
            if (farTex == null || midTex == null || nearTex == null) return false;

            var veilTex = Resources.Load<Texture2D>("Textures/Environment/HorizonAAA/tex_khardun_horizon_drift_veil");
            var cloudTex = Resources.Load<Texture2D>("Textures/Environment/HorizonAAA/tex_aaa_ethereal_horizon_clouds");

            var rings = new List<PanoramaRingSpec>(6);
            if (cloudTex != null)
            {
                rings.Add(new PanoramaRingSpec
                {
                    Name = "ZA_Panorama_0_NuvensAltas",
                    ResourcePath = "Textures/Environment/HorizonAAA/tex_aaa_ethereal_horizon_clouds",
                    Radius = 3850f, BottomY = 120f, TopY = 1280f, Parallax = 0.88f,
                    TileU = 6f, OffsetU = 0.12f, ScrollSpeed = 0.0018f, WaveAmp = 0.006f, WaveSpeed = 0.14f,
                    HazeBlend = 0.25f, SunRim = 0.42f, BottomFade = 0.24f, TopFade = 0.30f,
                    BottomMistHeight = 0.0f, BottomMistStrength = 0.0f, Opacity = 0.42f,
                    PulseAmp = 0.08f, PulseSpeed = 0.18f, EmberGlow = 0f, RenderQueue = 2910,
                    Tint = new Color(1.00f, 0.96f, 0.92f, 1f)
                });
            }

            rings.Add(new PanoramaRingSpec
            {
                Name = "ZA_Panorama_1_Cordilheira",
                ResourcePath = "Textures/Environment/HorizonAAA/tex_khardun_horizon_far_peaks",
                Radius = 3420f, BottomY = -36f, TopY = 740f, Parallax = 0.82f,
                TileU = 6f, OffsetU = 0.05f, ScrollSpeed = 0.00035f, WaveAmp = 0f, WaveSpeed = 0f,
                HazeBlend = 0.28f, SunRim = 0.36f, BottomFade = 0f, TopFade = 0.02f,
                BottomMistHeight = 0.26f, BottomMistStrength = 0.34f, Opacity = 0.98f,
                PulseAmp = 0f, PulseSpeed = 0f, EmberGlow = 0.72f, RenderQueue = 2920,
                Tint = new Color(0.96f, 0.94f, 0.98f, 1f)
            });

            if (veilTex != null)
            {
                rings.Add(new PanoramaRingSpec
                {
                    Name = "ZA_Panorama_2_BrumaFundo",
                    ResourcePath = "Textures/Environment/HorizonAAA/tex_khardun_horizon_drift_veil",
                    Radius = 2820f, BottomY = -30f, TopY = 560f, Parallax = 0.72f,
                    TileU = 6f, OffsetU = 0.0f, ScrollSpeed = 0.0052f, WaveAmp = 0.015f, WaveSpeed = 0.26f,
                    HazeBlend = 0.45f, SunRim = 0.48f, BottomFade = 0.16f, TopFade = 0.22f,
                    BottomMistHeight = 0.0f, BottomMistStrength = 0.0f, Opacity = 0.34f,
                    PulseAmp = 0.18f, PulseSpeed = 0.32f, EmberGlow = 0f, RenderQueue = 2930,
                    Tint = new Color(1.06f, 0.96f, 0.86f, 1f)
                });
            }

            rings.Add(new PanoramaRingSpec
            {
                Name = "ZA_Panorama_3_Mesas",
                ResourcePath = "Textures/Environment/HorizonAAA/tex_khardun_horizon_mid_mesas",
                Radius = 2280f, BottomY = -28f, TopY = 440f, Parallax = 0.62f,
                TileU = 7f, OffsetU = 0.34f, ScrollSpeed = -0.00018f, WaveAmp = 0f, WaveSpeed = 0f,
                HazeBlend = 0.16f, SunRim = 0.26f, BottomFade = 0f, TopFade = 0.02f,
                BottomMistHeight = 0.24f, BottomMistStrength = 0.30f, Opacity = 1.0f,
                PulseAmp = 0f, PulseSpeed = 0f, EmberGlow = 0f, RenderQueue = 2940,
                Tint = new Color(1.02f, 0.94f, 0.86f, 1f)
            });

            if (veilTex != null)
            {
                rings.Add(new PanoramaRingSpec
                {
                    Name = "ZA_Panorama_4_BrumaMedia",
                    ResourcePath = "Textures/Environment/HorizonAAA/tex_khardun_horizon_drift_veil",
                    Radius = 1860f, BottomY = -24f, TopY = 340f, Parallax = 0.50f,
                    TileU = 7f, OffsetU = 0.48f, ScrollSpeed = -0.0072f, WaveAmp = 0.018f, WaveSpeed = 0.35f,
                    HazeBlend = 0.40f, SunRim = 0.38f, BottomFade = 0.16f, TopFade = 0.22f,
                    BottomMistHeight = 0.0f, BottomMistStrength = 0.0f, Opacity = 0.28f,
                    PulseAmp = 0.20f, PulseSpeed = 0.40f, EmberGlow = 0f, RenderQueue = 2950,
                    Tint = new Color(1.08f, 0.94f, 0.78f, 1f)
                });
            }

            rings.Add(new PanoramaRingSpec
            {
                Name = "ZA_Panorama_5_Dunas",
                ResourcePath = "Textures/Environment/HorizonAAA/tex_khardun_horizon_near_dunes",
                Radius = 1520f, BottomY = -22f, TopY = 268f, Parallax = 0.42f,
                TileU = 8f, OffsetU = 0.18f, ScrollSpeed = 0f, WaveAmp = 0f, WaveSpeed = 0f,
                HazeBlend = 0.08f, SunRim = 0.18f, BottomFade = 0f, TopFade = 0.02f,
                BottomMistHeight = 0.20f, BottomMistStrength = 0.24f, Opacity = 1.0f,
                PulseAmp = 0f, PulseSpeed = 0f, EmberGlow = 0f, RenderQueue = 2960,
                Tint = new Color(1.00f, 0.93f, 0.84f, 1f)
            });

            Vector2 c = KharDunPhase1SkylineRules.MapCenter;
            for (int i = 0; i < rings.Count; i++)
            {
                var spec = rings[i];
                var tex = Resources.Load<Texture2D>(spec.ResourcePath);
                if (tex == null) continue;
                tex.wrapModeU = TextureWrapMode.Repeat;
                tex.wrapModeV = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Trilinear;
                tex.anisoLevel = 16;
                tex.mipMapBias = -0.5f;

                bool anchorDeep = spec.BottomFade <= 0.001f;
                var mesh = BuildPanoramaCylinderMesh("Mesh_" + spec.Name, spec.Radius, spec.BottomY, spec.TopY, anchorDeep);
                var go = new GameObject(spec.Name);
                go.transform.SetParent(transform, false);
                go.transform.position = new Vector3(c.x, 0f, c.y);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;

                var mr = go.AddComponent<MeshRenderer>();
                var mat = Own(new Material(panoramaShader) { name = "MAT_" + spec.Name });
                mat.renderQueue = spec.RenderQueue;
                mat.SetTexture("_MainTex", tex);
                mat.SetColor("_Tint", spec.Tint);
                mat.SetColor("_HazeColor", KharDunPhase1SkylineRules.SkyHorizonCool);
                mat.SetColor("_HazeSunColor", KharDunPhase1SkylineRules.SkyHorizonWarm);
                mat.SetFloat("_HazeBlend", spec.HazeBlend);
                mat.SetFloat("_SunRimStrength", spec.SunRim);
                mat.SetFloat("_ScrollSpeed", spec.ScrollSpeed);
                mat.SetFloat("_VerticalWaveAmp", spec.WaveAmp);
                mat.SetFloat("_VerticalWaveSpeed", spec.WaveSpeed);
                mat.SetFloat("_TileU", spec.TileU);
                mat.SetFloat("_TileV", 1f);
                mat.SetFloat("_OffsetU", spec.OffsetU);
                mat.SetFloat("_OffsetV", 0f);
                mat.SetFloat("_BottomFade", spec.BottomFade);
                mat.SetFloat("_TopFade", spec.TopFade);
                mat.SetFloat("_BottomMistHeight", spec.BottomMistHeight);
                mat.SetFloat("_BottomMistStrength", spec.BottomMistStrength);
                mat.SetFloat("_Opacity", spec.Opacity);
                mat.SetFloat("_PulseAmp", spec.PulseAmp);
                mat.SetFloat("_PulseSpeed", spec.PulseSpeed);
                mat.SetFloat("_EmberGlow", spec.EmberGlow);
                mat.SetFloat("_FogMix", 0f);
                if (mat.HasProperty("_MipBias")) mat.SetFloat("_MipBias", -0.55f);
                if (mat.HasProperty("_Sharpness")) mat.SetFloat("_Sharpness", spec.BottomFade <= 0.001f ? 0.38f : 0.12f);
                _hazeMats.Add(mat);

                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                _parallax.Add(new ParallaxLayer { T = go.transform, Factor = spec.Parallax, IsPanorama = true });
                if (spec.Name.IndexOf("Bruma", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    _panoramaFogVeilGos.Add(go);
            }

            LayerCount = rings.Count;
            return LayerCount > 0;
        }

        private Mesh BuildPanoramaCylinderMesh(string meshName, float radius, float bottomY, float topY, bool anchorDeep)
        {
            const int seg = 256;
            float[] ys = anchorDeep ? new[] { -120f, bottomY, topY } : new[] { bottomY, topY };
            float[] vs = anchorDeep ? new[] { 0.0f, 0.04f, 1.0f } : new[] { 0.0f, 1.0f };
            int rows = ys.Length;

            var verts = new Vector3[(seg + 1) * rows];
            var uvs = new Vector2[verts.Length];
            for (int i = 0; i <= seg; i++)
            {
                float u = i / (float)seg;
                float a = u * Mathf.PI * 2f;
                float cosA = Mathf.Cos(a);
                float sinA = Mathf.Sin(a);
                for (int k = 0; k < rows; k++)
                {
                    int idx = i * rows + k;
                    verts[idx] = new Vector3(cosA * radius, ys[k], sinA * radius);
                    uvs[idx] = new Vector2(u, vs[k]);
                }
            }

            var tris = new int[seg * (rows - 1) * 6];
            int t = 0;
            for (int i = 0; i < seg; i++)
            for (int k = 0; k < rows - 1; k++)
            {
                int a0 = i * rows + k;
                int a1 = a0 + 1;
                int b0 = (i + 1) * rows + k;
                int b1 = b0 + 1;
                tris[t++] = a0; tris[t++] = b0; tris[t++] = a1;
                tris[t++] = a1; tris[t++] = b0; tris[t++] = b1;
            }

            var m = Own(new Mesh { name = meshName, indexFormat = IndexFormat.UInt32 });
            m.vertices = verts;
            m.SetUVs(0, uvs);
            m.triangles = tris;
            m.bounds = new Bounds(new Vector3(0f, (bottomY + topY) * 0.5f, 0f), new Vector3(radius * 3f, Mathf.Abs(topY - bottomY) * 2f + 280f, radius * 3f));
            return m;
        }

        // ------------------------------------------------------------------ camadas de silhueta (fallback legado)
        private static readonly float[] Rows = { -1f, 0f, 0.3f, 0.6f, 0.85f, 1f };

        private void BuildLayers(Shader layerShader)
        {
            Vector2 c = KharDunPhase1SkylineRules.MapCenter;
            var specs = KharDunPhase1SkylineRules.Layers;
            for (int l = 0; l < specs.Length; l++)
            {
                var spec = specs[l];
                var mesh = BuildLayerMesh(spec);
                var go = new GameObject(spec.Name);
                go.transform.SetParent(transform, false);
                go.transform.position = new Vector3(c.x, 0f, c.y);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                var mat = Own(new Material(layerShader) { name = "MAT_" + spec.Name });
                mat.SetFloat("_StreakAmount", Mathf.Lerp(0.45f, 0.15f, spec.Haze));
                mat.SetFloat("_RimStrength", Mathf.Lerp(0.9f, 0.3f, spec.Haze));
                mat.SetColor("_EmberColor", KharDunPhase1SkylineRules.EmberColor);
                _hazeMats.Add(mat);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                _parallax.Add(new ParallaxLayer { T = go.transform, Factor = spec.Parallax });
            }
            LayerCount = specs.Length;
        }

        private Mesh BuildLayerMesh(KharDunPhase1SkylineRules.LayerSpec spec)
        {
            int seg = spec.Segments, rows = Rows.Length;
            var verts = new Vector3[(seg + 1) * rows];
            var cols = new Color[verts.Length];
            var uv0 = new Vector2[verts.Length];
            var uv1 = new Vector2[verts.Length];
            var heights = new float[seg + 1];
            for (int i = 0; i <= seg; i++)
            {
                float a = (i % seg) / (float)seg * Mathf.PI * 2f;
                float p01 = KharDunPhase1SkylineRules.LayerProfile01(spec, a, out float ember);
                float h = Mathf.Lerp(spec.MinHeight, spec.MaxHeight, p01);
                heights[i] = h;
                float jitter = (KharDunPhase1SkylineRules.Noise2(Mathf.Cos(a) * 4f + spec.Seed, Mathf.Sin(a) * 4f - spec.Seed) - 0.5f) * 0.07f;
                float r = spec.Radius * (1f + jitter);
                float cosA = Mathf.Cos(a), sinA = Mathf.Sin(a);
                for (int k = 0; k < rows; k++)
                {
                    float f = Rows[k];
                    float y = f < 0f ? -110f : f * h;
                    float rr = r + (f < 0f ? 0f : f * h * spec.Lean);
                    int idx = i * rows + k;
                    verts[idx] = new Vector3(cosA * rr, y, sinA * rr);
                    float tone = KharDunPhase1SkylineRules.LayerTone(spec, a, Mathf.Max(0f, f));
                    var col = spec.Albedo * tone;
                    col.a = f >= 1f ? ember : (f >= 0.85f ? ember * 0.35f : 0f);
                    cols[idx] = col;
                    uv0[idx] = new Vector2(spec.Haze, Mathf.Max(0f, f));
                    uv1[idx] = new Vector2(a * spec.Radius * 0.05f, f >= 1f ? 1f : (f >= 0.85f ? 0.55f : 0f));
                }
            }
            // normais: perpendiculares à encosta, viradas para o centro, com "facetas" (variação de luz como rocha esculpida)
            var norms = new Vector3[verts.Length];
            for (int i = 0; i <= seg; i++)
            {
                int ip = Mathf.Min(seg, i + 1), im = Mathf.Max(0, i - 1);
                for (int k = 0; k < rows; k++)
                {
                    int kp = Mathf.Min(rows - 1, k + 1), km = Mathf.Max(1, k - 1);
                    Vector3 da = verts[ip * rows + k] - verts[im * rows + k];
                    Vector3 dv = verts[i * rows + kp] - verts[i * rows + Mathf.Min(km, kp - 1)];
                    if (dv.sqrMagnitude < 1e-6f) dv = Vector3.up;
                    Vector3 n = Vector3.Cross(da, dv).normalized;
                    Vector3 inward = -new Vector3(verts[i * rows + k].x, 0f, verts[i * rows + k].z).normalized;
                    if (Vector3.Dot(n, inward) < 0f) n = -n;
                    float a = (i % seg) / (float)seg * Mathf.PI * 2f;
                    float facet = KharDunPhase1SkylineRules.LayerFacet(spec, a, Mathf.Max(0f, Rows[k]));
                    n = Quaternion.AngleAxis(facet * Mathf.Rad2Deg, Vector3.up) * n;
                    n = (n + Vector3.up * Mathf.Max(0f, Rows[k]) * 0.6f).normalized;
                    norms[i * rows + k] = n;
                }
            }
            var tris = new int[seg * (rows - 1) * 6];
            int t = 0;
            for (int i = 0; i < seg; i++)
            for (int k = 0; k < rows - 1; k++)
            {
                int a0 = i * rows + k, a1 = a0 + 1, b0 = (i + 1) * rows + k, b1 = b0 + 1;
                tris[t++] = a0; tris[t++] = b0; tris[t++] = a1;
                tris[t++] = a1; tris[t++] = b0; tris[t++] = b1;
            }
            var m = Own(new Mesh { name = "Mesh_" + spec.Name, indexFormat = IndexFormat.UInt32 });
            m.vertices = verts;
            m.normals = norms;
            m.colors = cols;
            m.SetUVs(0, uv0);
            m.SetUVs(1, uv1);
            m.triangles = tris;
            m.RecalculateBounds();
            // o anel segue a câmera em parte (parallax): limites largos para nunca sumir por culling
            m.bounds = new Bounds(new Vector3(0f, spec.MaxHeight * 0.5f, 0f), new Vector3(spec.Radius * 3f, spec.MaxHeight * 3f + 240f, spec.Radius * 3f));
            return m;
        }

        // ------------------------------------------------------------------ faixas de bruma
        private void BuildMist(Shader mistShader)
        {
            Vector2 c = KharDunPhase1SkylineRules.MapCenter;
            var bands = KharDunPhase1SkylineRules.MistBands;
            var specs = KharDunPhase1SkylineRules.Layers;
            for (int b = 0; b < bands.Length; b++)
            {
                float radius = bands[b].x, height = bands[b].y, opacity = bands[b].z;
                const int seg = 192;
                float[] rowsF = { 0f, 0.25f, 1f };
                var verts = new Vector3[(seg + 1) * rowsF.Length];
                var uv = new Vector2[verts.Length];
                for (int i = 0; i <= seg; i++)
                {
                    float a = (i % seg) / (float)seg * Mathf.PI * 2f;
                    for (int k = 0; k < rowsF.Length; k++)
                    {
                        int idx = i * rowsF.Length + k;
                        verts[idx] = new Vector3(Mathf.Cos(a) * radius, -12f + rowsF[k] * (height + 12f), Mathf.Sin(a) * radius);
                        uv[idx] = new Vector2(i / (float)seg * radius * 0.012f, rowsF[k]);
                    }
                }
                var tris = new int[seg * (rowsF.Length - 1) * 6];
                int t = 0;
                for (int i = 0; i < seg; i++)
                for (int k = 0; k < rowsF.Length - 1; k++)
                {
                    int a0 = i * rowsF.Length + k, a1 = a0 + 1, b0 = (i + 1) * rowsF.Length + k, b1 = b0 + 1;
                    tris[t++] = a0; tris[t++] = b0; tris[t++] = a1;
                    tris[t++] = a1; tris[t++] = b0; tris[t++] = b1;
                }
                var m = Own(new Mesh { name = "Mesh_ZA_Bruma_" + b });
                m.vertices = verts;
                m.SetUVs(0, uv);
                m.triangles = tris;
                m.bounds = new Bounds(new Vector3(0f, height * 0.5f, 0f), new Vector3(radius * 3f, height * 3f + 200f, radius * 3f));
                var go = new GameObject("ZA_Horizonte_Bruma_" + (b + 1));
                go.transform.SetParent(transform, false);
                go.transform.position = new Vector3(c.x, 0f, c.y);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var mr = go.AddComponent<MeshRenderer>();
                var mat = Own(new Material(mistShader) { name = "MAT_ZA_Bruma_" + b });
                mat.SetFloat("_Opacity", opacity);
                mat.SetFloat("_Speed", 0.010f + 0.006f * b);
                _hazeMats.Add(mat);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                float f = Mathf.Lerp(specs[Mathf.Min(b, specs.Length - 1)].Parallax, specs[Mathf.Min(b + 1, specs.Length - 1)].Parallax, 0.5f);
                _parallax.Add(new ParallaxLayer { T = go.transform, Factor = f });
                _legacyMistGos.Add(go);
            }
        }

        // ------------------------------------------------------------------ limites invisíveis
        private void BuildPerimeterColliders()
        {
            var root = new GameObject("ZA_Limites_Invisiveis");
            root.transform.SetParent(transform, false);
            root.layer = 2; // Ignore Raycast: não pega clique, câmera nem raycast de chão
            _perimeterCollidersRoot = root;
            float w = KharDunPhase1SkylineRules.MapWidth, h = KharDunPhase1SkylineRules.MapHeight;
            const float pad = 2.5f, thick = 4f, height = 40f;
            void Wall(string n, Vector3 center, Vector3 size)
            {
                var go = new GameObject(n);
                go.layer = 2;
                go.transform.SetParent(root.transform, false);
                go.transform.position = center;
                var bc = go.AddComponent<BoxCollider>();
                bc.size = size;
            }
            Wall("Limite_Sul", new Vector3(w * 0.5f, height * 0.5f - 5f, -pad - thick * 0.5f), new Vector3(w + 2f * (pad + thick), height, thick));
            Wall("Limite_Norte", new Vector3(w * 0.5f, height * 0.5f - 5f, h + pad + thick * 0.5f), new Vector3(w + 2f * (pad + thick), height, thick));
            Wall("Limite_Oeste", new Vector3(-pad - thick * 0.5f, height * 0.5f - 5f, h * 0.5f), new Vector3(thick, height, h + 2f * pad));
            Wall("Limite_Leste", new Vector3(w + pad + thick * 0.5f, height * 0.5f - 5f, h * 0.5f), new Vector3(thick, height, h + 2f * pad));
        }

        // ------------------------------------------------------------------ céu, sol e preenchimento
        private void SetupSky(Shader skyShader)
        {
            if (skyShader == null) return; // sem shader: fica o fundo antigo (cor da névoa)
            _skyMat = Own(new Material(skyShader) { name = "MAT_ZA_CeuAAA" });
            _skyMat.SetColor("_ZenithColor", KharDunPhase1SkylineRules.SkyZenith);
            _skyMat.SetColor("_HorizonCool", KharDunPhase1SkylineRules.SkyHorizonCool);
            _skyMat.SetColor("_HorizonWarm", KharDunPhase1SkylineRules.SkyHorizonWarm);
            _skyMat.SetColor("_BelowColor", KharDunPhase1SkylineRules.SkyBelow);
            _skyMat.SetColor("_CloudLit", KharDunPhase1SkylineRules.CloudLit);
            _skyMat.SetColor("_CloudShadow", KharDunPhase1SkylineRules.CloudShadow);
            _skyMat.SetColor("_MoonTint", KharDunPhase1SkylineRules.MoonTint);
            RenderSettings.skybox = _skyMat;
            if (_zone != null) _zone.DriveCameraBackground = false;
            var cam = _runtime != null && _runtime.TacticalCamera != null ? _runtime.TacticalCamera : Camera.main;
            if (cam != null) cam.clearFlags = CameraClearFlags.Skybox;
            foreach (var m in _hazeMats)
            {
                if (m.HasProperty("_HazeColor")) m.SetColor("_HazeColor", KharDunPhase1SkylineRules.SkyHorizonCool);
                if (m.HasProperty("_HazeSunColor")) m.SetColor("_HazeSunColor", KharDunPhase1SkylineRules.SkyHorizonWarm);
            }
        }

        private void SetupSunAndFill()
        {
            Light sun = _zone != null ? _zone.Sun : RenderSettings.sun;
            if (sun == null) return;
            RenderSettings.sun = sun;
            sun.shadows = LightShadows.Soft;
            var go = new GameObject("ZA_LuzCeu_Preenchimento");
            go.transform.SetParent(transform, false);
            _fill = go.AddComponent<Light>();
            _fill.type = LightType.Directional;
            _fill.shadows = LightShadows.None;
            _fill.color = KharDunPhase1SkylineRules.SkyFillColor;
            _fill.intensity = KharDunPhase1SkylineRules.SkyFillIntensity;
            _fill.renderMode = LightRenderMode.ForcePixel;
            UpdateSunDependents();
        }

        private void UpdateSunDependents()
        {
            Light sun = _zone != null ? _zone.Sun : RenderSettings.sun;
            if (sun == null) return;
            Vector3 f = sun.transform.forward;
            if (_skyMat != null)
            {
                _skyMat.SetVector("_SunDir", -f);
                _skyMat.SetColor("_SunColor", sun.color * Mathf.Clamp(sun.intensity / 2.6f, 0.6f, 1.2f));
                // luas no céu oposto ao sol
                Vector3 anti = new Vector3(f.x, 0f, f.z);
                anti = anti.sqrMagnitude > 1e-6f ? anti.normalized : Vector3.forward;
                Vector3 side = Vector3.Cross(Vector3.up, anti);
                _skyMat.SetVector("_MoonDir", (anti + side * 0.35f + Vector3.up * 0.42f).normalized);
                _skyMat.SetVector("_Moon2Dir", (anti + side * 0.75f + Vector3.up * 0.26f).normalized);
            }
            if (_fill != null)
            {
                float yaw = sun.transform.eulerAngles.y + 180f;
                _fill.transform.rotation = Quaternion.Euler(28f, yaw, 0f);
            }
        }

        // ------------------------------------------------------------------ pós limpo
        private void CleanPost(bool force)
        {
            if (!force && Time.unscaledTime < _nextPostRefresh) return;
            _nextPostRefresh = Time.unscaledTime + 8f;
            _volumes.Clear();
            _volumes.AddRange(FindObjectsByType<Volume>(FindObjectsSortMode.None));
            for (int i = 0; i < _volumes.Count; i++)
            {
                var vol = _volumes[i];
                if (vol == null || !vol.isGlobal) continue;
                var profile = vol.profile;
                if (profile == null) continue;
                if (profile.TryGet(out FilmGrain grain)) grain.active = false;
                if (profile.TryGet(out ChromaticAberration ca)) ca.active = false;
                if (profile.TryGet(out LensDistortion ld)) ld.active = false;
                if (profile.TryGet(out PaniniProjection pp)) pp.active = false;
                if (!profile.TryGet(out WhiteBalance wb)) wb = profile.Add<WhiteBalance>(true);
                wb.active = true;
                wb.temperature.Override(3f);
                wb.tint.Override(1.5f);
                if (profile.TryGet(out Vignette vig))
                {
                    vig.color.Override(new Color(0.06f, 0.05f, 0.07f));
                    vig.smoothness.Override(0.45f);
                    vig.rounded.Override(false);
                }
                if (profile.TryGet(out Tonemapping tm) && tm.mode.value != TonemappingMode.ACES) tm.mode.Override(TonemappingMode.ACES);
            }
        }

        // ------------------------------------------------------------------ Horizonte AAA extra + tapete realista + passarelas madeira-areia
        /// <summary>Ponta da ponte da caverna (lado da porta), em metros do pivô do arco, no eixo da boca (+Z local do socket).</summary>
        private const float CaveBoardwalkDoorEndDistance = 6.5f;
        private const float CaveBoardwalkLength = 8.2f;

        private static float DistanceToSegmentXZ(float x, float z, Vector3 a, Vector3 b)
        {
            float abx = b.x - a.x, abz = b.z - a.z;
            float len2 = abx * abx + abz * abz;
            float t = len2 > 1e-6f ? Mathf.Clamp01(((x - a.x) * abx + (z - a.z) * abz) / len2) : 0f;
            float dx = x - (a.x + abx * t), dz = z - (a.z + abz * t);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private void BuildHorizonAtmosphericVeilsAndGroundCarpet()
        {
            Vector2 c = KharDunPhase1SkylineRules.MapCenter;
            var existingVista = FindFirstObjectByType<EndlessHorizonVistaController>();
            AtmosphericVeils = existingVista != null
                ? existingVista
                : EndlessHorizonVistaController.AttachAtmosphericVeilsOnly(
                    transform,
                    EndlessHorizonBiome.Phase1_KharDunSteppe,
                    new Vector3(c.x, 0f, c.y));
            PruneDuplicateFogVeilsIfVistaActive();

            var grid = KharDunCenarioAGridData.Build();
            var keepOutSockets = new List<Vector3>(grid.Sockets.Count);
            Vector2 caveXZ = new Vector2(180f, 70f);
            for (int i = 0; i < grid.Sockets.Count; i++)
            {
                var s = grid.Sockets[i];
                float sx = KharDunCenarioAGridData.GridToWorldX(s.GridX);
                float sz = KharDunCenarioAGridData.GridToWorldZ(s.GridY);
                float r = s.Category == KharDunSocketCategory.CrashedShip ? 12f
                    : (s.Category == KharDunSocketCategory.CaveEntrance ? 8f : 4.2f);
                keepOutSockets.Add(new Vector3(sx, sz, r * r));
                if (s.Category == KharDunSocketCategory.CaveEntrance)
                    caveXZ = new Vector2(sx, sz);
            }

            const float MaxCarpetElevationAboveGrid = 0.65f;
            int groundPickMask = SolidWorldPropColliders.GroundPickLayerMask & ~(1 << 4);
            var groundRayHits = new RaycastHit[32];
            bool hasCachedSample = false;
            float cachedSampleX = 0f;
            float cachedSampleZ = 0f;
            float cachedSampleY = 0f;

            float SampleGroundY(float x, float z)
            {
                if (hasCachedSample && x == cachedSampleX && z == cachedSampleZ)
                    return cachedSampleY;

                float bestDist = float.PositiveInfinity;
                float bestY = 0f;
                bool found = false;
                int hitCount = Physics.RaycastNonAlloc(
                    new Vector3(x, 60f, z),
                    Vector3.down,
                    groundRayHits,
                    120f,
                    groundPickMask,
                    QueryTriggerInteraction.Ignore);
                RaycastHit[] hitsToScan = groundRayHits;
                if (hitCount == groundRayHits.Length)
                {
                    hitsToScan = Physics.RaycastAll(
                        new Vector3(x, 60f, z),
                        Vector3.down,
                        120f,
                        groundPickMask,
                        QueryTriggerInteraction.Ignore);
                    hitCount = hitsToScan.Length;
                }
                for (int h = 0; h < hitCount; h++)
                {
                    var hit = hitsToScan[h];
                    if (hit.collider == null) continue;
                    if (!SolidWorldPropColliders.IsWalkableGroundCollider(hit.collider)) continue;
                    if (hit.distance < bestDist)
                    {
                        bestDist = hit.distance;
                        bestY = hit.point.y;
                        found = true;
                    }
                }

                float resolvedY;
                if (found)
                {
                    resolvedY = bestY;
                }
                else
                {
                    int gx = Mathf.Clamp(KharDunZoneAHeightField.TileX(x), 0, KharDunCenarioAGridData.Width - 1);
                    int gy = Mathf.Clamp(KharDunZoneAHeightField.TileY(z), 0, KharDunCenarioAGridData.Height - 1);
                    resolvedY = grid.GetWorldYAt(gx, gy);
                }

                hasCachedSample = true;
                cachedSampleX = x;
                cachedSampleZ = z;
                cachedSampleY = resolvedY;
                return resolvedY;
            }

            // 1) Passarelas rústicas de madeira envelhecida com transição suave areia-madeira (expedição da nave + acesso da caverna)
            var walkwaysRoot = new GameObject("ZA_TimberWalkways_AAA");
            walkwaysRoot.transform.SetParent(transform, false);

            Vector3 trailStart = new Vector3(44.8f, 0f, 71.2f);
            Vector3 trailEnd = new Vector3(54.4f, 0f, 71.2f);
            WeatheredTimberWalkwayBuilder.BuildBoardwalk(
                walkwaysRoot.transform,
                "KD_Boardwalk_ExpeditionTrail",
                trailStart,
                trailEnd,
                widthMeters: 3.4f,
                GroundCarpetBiome.KharDunSteppe,
                SampleGroundY,
                addLowRailings: true,
                addEndAprons: true,
                addSideAprons: true,
                addWalkableCollider: true,
                deckElevationAboveGround: 0.045f,
                addRailingColliders: true);

            // Ponte da caverna alinhada à PORTA: a boca do cave_entrance_arch_khardun abre no +Z local do socket
            // (yaw 225° => sudoeste). Antes ficava a oeste do arco (caveXZ.x-15 .. -6.8, z-0.8), torta e à esquerda dos degraus.
            float caveYaw = 225f;
            for (int i = 0; i < grid.Sockets.Count; i++)
                if (grid.Sockets[i].Category == KharDunSocketCategory.CaveEntrance) { caveYaw = grid.Sockets[i].YawDegrees; break; }
            float caveYawRad = caveYaw * Mathf.Deg2Rad;
            Vector3 caveOutward = new Vector3(Mathf.Sin(caveYawRad), 0f, Mathf.Cos(caveYawRad));
            // Ponta da porta encostada no pé do último degrau (~6,5 m do pivô do arco); 8,2 m de ponte como antes.
            Vector3 caveEnd = new Vector3(caveXZ.x, 0f, caveXZ.y) + caveOutward * CaveBoardwalkDoorEndDistance;
            Vector3 caveStart = caveEnd + caveOutward * CaveBoardwalkLength;
            WeatheredTimberWalkwayBuilder.BuildBoardwalk(
                walkwaysRoot.transform,
                "KD_Boardwalk_CaveApproach",
                caveStart,
                caveEnd,
                widthMeters: 3.4f,
                GroundCarpetBiome.KharDunSteppe,
                SampleGroundY,
                addLowRailings: true,
                addEndAprons: true,
                addSideAprons: true,
                addWalkableCollider: true,
                deckElevationAboveGround: 0.045f,
                addRailingColliders: true);

            // 2) Tapete GPU-instanciado de grama curva 3D, arbustos, rochas e cascalho de estepe em toda Zona A
            hasCachedSample = false;
            SteppeCarpet = ProceduralFoliageCarpetController.AttachAndPopulate(
                transform,
                GroundCarpetBiome.KharDunSteppe,
                new Bounds(new Vector3(c.x, 2f, c.y), new Vector3(KharDunPhase1SkylineRules.MapWidth - 4f, 24f, KharDunPhase1SkylineRules.MapHeight - 4f)),
                SampleGroundY,
                isExcluded: (x, z) =>
                {
                    int gx = KharDunZoneAHeightField.TileX(x);
                    int gy = KharDunZoneAHeightField.TileY(z);
                    if (gx < 0 || gy < 0 || gx >= KharDunCenarioAGridData.Width || gy >= KharDunCenarioAGridData.Height) return true;
                    if (!grid.Walkable[gx, gy]) return true;
                    if (KharDunZoneAHeightField.InHillRect(x, z)) return true;
                    // Não brota dentro das passarelas de madeira
                    if (x >= trailStart.x - 0.5f && x <= trailEnd.x + 0.5f && Mathf.Abs(z - trailStart.z) < 2.2f) return true;
                    if (DistanceToSegmentXZ(x, z, caveStart, caveEnd) < 2.2f) return true;
                    for (int k = 0; k < keepOutSockets.Count; k++)
                    {
                        float dx = x - keepOutSockets[k].x;
                        float dz = z - keepOutSockets[k].y;
                        if (dx * dx + dz * dz < keepOutSockets[k].z) return true;
                    }
                    // Trava extra contra beirais de falésia/rocha marcados como caminháveis
                    float py = SampleGroundY(x, z);
                    if (py > grid.GetWorldYAt(gx, gy) + MaxCarpetElevationAboveGrid) return true;
                    return false;
                },
                localDensityBoost: null,
                maxTotalInstances: 9500);
        }

        // ------------------------------------------------------------------ ciclo
        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        }

        private void LateUpdate()
        {
            if (!_frontierCompatApplied && IsFrontierActive())
                ApplyFrontierCompatibilityMode();
            else if (!_duplicateVeilsPruned)
                PruneDuplicateFogVeilsIfVistaActive();
            UpdateSunDependents();
            CleanPost(false);
        }

        private void OnBeginCameraRendering(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == null || cam.cameraType != CameraType.Game) return;
            if (cam != Camera.main && (_runtime == null || cam != _runtime.TacticalCamera)) return;
            float minClip = Mathf.Max(KharDunPhase1SkylineRules.MinFarClip, EndlessHorizonVistaRules.MinFarClipMeters);
            if (cam.farClipPlane < minClip) cam.farClipPlane = minClip;
            if (_skyMat != null && cam.clearFlags == CameraClearFlags.SolidColor) cam.clearFlags = CameraClearFlags.Skybox;
            Vector2 c = KharDunPhase1SkylineRules.MapCenter;
            Vector3 p = cam.transform.position;
            float vScale = EndlessHorizonVistaRules.ComputeResponsiveVerticalScale(cam.aspect, cam.fieldOfView);
            for (int i = 0; i < _parallax.Count; i++)
            {
                var l = _parallax[i];
                if (l.T == null) continue;
                if (l.IsPanorama)
                {
                    float yOff = EndlessHorizonVistaRules.ComputeResponsiveHorizonOffsetY(p.y, 0f, l.Factor);
                    l.T.position = new Vector3(c.x + (p.x - c.x) * l.Factor, yOff, c.y + (p.z - c.y) * l.Factor);
                    l.T.localScale = new Vector3(1f, vScale, 1f);
                }
                else
                {
                    l.T.position = new Vector3(c.x + (p.x - c.x) * l.Factor, 0f, c.y + (p.z - c.y) * l.Factor);
                }
            }
        }

        private void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            if (RenderSettings.skybox == _skyMat && _skyMat != null) RenderSettings.skybox = null;
            for (int i = 0; i < _owned.Count; i++)
            {
                if (_owned[i] == null) continue;
                if (Application.isPlaying) Destroy(_owned[i]); else DestroyImmediate(_owned[i]);
            }
            _owned.Clear();
        }
    }
}
