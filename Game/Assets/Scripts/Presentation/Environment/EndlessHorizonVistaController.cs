using System.Collections.Generic;
using PlanetDiscover.Core.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Motor universal AAA de <b>Horizonte Sem Fim</b> (ilusão de ótica 360° sem paredões).
    /// Constrói em 1 chamada:
    /// 1) Saia de planície / lago / lava / nuvens de até 1,75 km com curvatura suave;
    /// 2) 4 anéis de silhuetas esculpidas com perspectiva aérea progressiva e parallax rastreado pela câmera;
    /// 3) 3 faixas de bruma atmosférica em deriva lenta entre as camadas;
    /// 4) Manta de névoa rasteira horizontal contornando as bordas jogáveis (ilusão Dream Crossroad / Aion 2);
    /// 5) Anel panorâmico 360° de nuvens volumétricas contraluminadas (<c>tex_aaa_ethereal_horizon_clouds</c>);
    /// 6) Skybox procedural AAA + luz fria de preenchimento celeste + <c>farClipPlane >= 2600 m</c>.
    /// Suporta <see cref="SetVistaVisible"/> para desligar o horizonte externo em cavernas/abismos subterrâneos.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EndlessHorizonVistaController : MonoBehaviour
    {
        private struct ParallaxEntry
        {
            public Transform Transform;
            public float Factor;
            public float BaseY;
        }

        private readonly List<ParallaxEntry> _parallax = new List<ParallaxEntry>(10);
        private readonly List<Object> _ownedAssets = new List<Object>(24);
        private readonly List<Renderer> _vistaRenderers = new List<Renderer>(12);
        private readonly List<Material> _hazeMaterials = new List<Material>(8);

        private VistaBiomeSpec _spec;
        private Vector3 _worldCenter;
        private Material _skyMat;
        private Material _previousSkybox;
        private Light _fillLight;
        private bool _applySkybox;
        private bool _isVisible = true;

        public EndlessHorizonBiome Biome => _spec != null ? _spec.Biome : EndlessHorizonBiome.Phase1_KharDunSteppe;
        public int SilhouetteLayerCount { get; private set; }
        public int MistBandCount { get; private set; }
        public bool HasGroundMistBlanket { get; private set; }
        public bool HasPanoramicCloudVeil { get; private set; }
        public bool IsVistaVisible => _isVisible;

        /// <summary>
        /// Anexa o horizonte sem fim completo a uma cena/mundo, substituindo horizontes fechados por profundidade infinita.
        /// </summary>
        public static EndlessHorizonVistaController Attach(
            Transform parent,
            EndlessHorizonBiome biome,
            Vector3 worldCenter,
            bool applySkybox = true,
            bool addSkyFillLight = true)
        {
            string goName = "AAA_EndlessHorizonVista_" + biome;
            if (parent != null)
            {
                var existing = parent.Find(goName);
                if (existing != null)
                {
                    var ctrl = existing.GetComponent<EndlessHorizonVistaController>();
                    if (ctrl != null) return ctrl;
                }
            }

            var go = new GameObject(goName);
            if (parent != null) go.transform.SetParent(parent, false);
            var vista = go.AddComponent<EndlessHorizonVistaController>();
            vista.BuildFullVista(biome, worldCenter, applySkybox, addSkyFillLight);
            return vista;
        }

        /// <summary>
        /// Anexa apenas a manta de névoa rasteira e o anel panorâmico de nuvens 360° (ideal para Fase 1 Khar-Dûn,
        /// que já possui suas 4 camadas de silhueta rebaixadas em <see cref="KharDunPhase1Skyline"/>).
        /// </summary>
        public static EndlessHorizonVistaController AttachAtmosphericVeilsOnly(
            Transform parent,
            EndlessHorizonBiome biome,
            Vector3 worldCenter)
        {
            string goName = "AAA_HorizonAtmosphericVeils_" + biome;
            if (parent != null)
            {
                var existing = parent.Find(goName);
                if (existing != null)
                {
                    var ctrl = existing.GetComponent<EndlessHorizonVistaController>();
                    if (ctrl != null) return ctrl;
                }
            }

            var go = new GameObject(goName);
            if (parent != null) go.transform.SetParent(parent, false);
            var vista = go.AddComponent<EndlessHorizonVistaController>();
            vista._spec = EndlessHorizonVistaRules.GetSpec(biome);
            vista._worldCenter = worldCenter;
            vista._applySkybox = false;

            var softShader = LoadShader(EndlessHorizonVistaRules.SoftGroundTransitionShaderResource, "PlanetDiscover/Environment/SoftGroundTransition");
            vista.BuildGroundMistBlanket(softShader);
            vista.BuildPanoramicCloudVeil(softShader);
            return vista;
        }

        public void SetVistaVisible(bool visible)
        {
            if (_isVisible == visible) return;
            _isVisible = visible;
            for (int i = 0; i < _vistaRenderers.Count; i++)
            {
                if (_vistaRenderers[i] != null) _vistaRenderers[i].enabled = visible;
            }
            if (_fillLight != null) _fillLight.enabled = visible;
            if (_applySkybox && _skyMat != null)
            {
                if (visible)
                {
                    RenderSettings.skybox = _skyMat;
                }
                else if (RenderSettings.skybox == _skyMat)
                {
                    RenderSettings.skybox = _previousSkybox;
                }
            }
        }

        // ------------------------------------------------------------------ Construção
        private void BuildFullVista(EndlessHorizonBiome biome, Vector3 worldCenter, bool applySkybox, bool addSkyFillLight)
        {
            _spec = EndlessHorizonVistaRules.GetSpec(biome);
            _worldCenter = worldCenter;
            _applySkybox = applySkybox;

            var layerShader = LoadShader("Shaders/Environment/PD_KharDunSkylineLayer", "PlanetDiscover/KharDun/SkylineLayer");
            var mistShader = LoadShader("Shaders/Environment/PD_KharDunSkylineMist", "PlanetDiscover/KharDun/SkylineMist");
            var skyShader = LoadShader("Shaders/Environment/PD_KharDunSkyAAA", "PlanetDiscover/KharDun/SkyAAA");
            var softShader = LoadShader(EndlessHorizonVistaRules.SoftGroundTransitionShaderResource, "PlanetDiscover/Environment/SoftGroundTransition");
            var fallbackLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            BuildOuterExpanseSkirt(layerShader ?? fallbackLit, layerShader != null);
            BuildSilhouetteLayers(layerShader ?? fallbackLit, layerShader != null);
            BuildMistBands(mistShader);
            BuildGroundMistBlanket(softShader);
            BuildPanoramicCloudVeil(softShader);

            if (applySkybox) SetupProceduralSkybox(skyShader);
            if (addSkyFillLight) SetupSkyFillLight();
            ApplyHazeColors();
            UpdateSunUniforms();
        }

        private void BuildOuterExpanseSkirt(Shader shader, bool usesSkylineLayerShader)
        {
            if (shader == null) return;
            const int segments = 160;
            float innerR = _spec.ExpanseInnerRadiusMeters;
            float outerR = _spec.ExpanseOuterRadiusMeters;
            float[] tRings = { 0f, 0.04f, 0.11f, 0.22f, 0.38f, 0.58f, 0.78f, 1.0f };
            int rings = tRings.Length;

            var verts = new Vector3[(segments + 1) * rings];
            var norms = new Vector3[verts.Length];
            var cols = new Color[verts.Length];
            var uv0 = new Vector2[verts.Length];
            var uv1 = new Vector2[verts.Length];

            Color baseCol = ToColor(_spec.ExpanseColor);
            float baseY = _worldCenter.y + _spec.ExpanseBaseYOffsetMeters;

            for (int i = 0; i <= segments; i++)
            {
                float a = (i % segments) / (float)segments * Mathf.PI * 2f;
                float cosA = Mathf.Cos(a);
                float sinA = Mathf.Sin(a);
                for (int k = 0; k < rings; k++)
                {
                    float r = Mathf.Lerp(innerR, outerR, tRings[k]);
                    float distOut = r - innerR;
                    float wx = _worldCenter.x + cosA * r;
                    float wz = _worldCenter.z + sinA * r;
                    float ripple = (EndlessHorizonVistaRules.Noise2(wx * 0.014f, wz * 0.014f) - 0.5f) * 1.6f * EndlessHorizonVistaRules.Smooth(0f, 80f, distOut) * (1f - tRings[k] * 0.7f);
                    if (_spec.ExpanseStyle == VistaExpanseStyle.ShimmeringLakeValley || _spec.ExpanseStyle == VistaExpanseStyle.MirrorGlassDesert)
                        ripple *= 0.15f;
                    float y = EndlessHorizonVistaRules.EvaluateSkirtDropY(baseY, distOut, _spec.ExpanseStyle) + ripple;

                    int idx = i * rings + k;
                    verts[idx] = new Vector3(cosA * r, y - _worldCenter.y, sinA * r);
                    norms[idx] = Vector3.up;

                    float tone = 0.90f + 0.20f * EndlessHorizonVistaRules.Noise2(wx * 0.018f, wz * 0.018f);
                    Color vc = baseCol * tone;
                    vc.a = _spec.ExpanseStyle == VistaExpanseStyle.MoltenAshSea
                        ? EndlessHorizonVistaRules.Smooth(0.62f, 0.88f, EndlessHorizonVistaRules.Noise2(wx * 0.025f, wz * 0.025f)) * 0.45f
                        : 0f;
                    cols[idx] = vc;

                    float haze = Mathf.Pow(tRings[k], 0.72f) * 0.94f;
                    uv0[idx] = new Vector2(haze, 0f);
                    uv1[idx] = new Vector2(a * 32f, 0f);
                }
            }

            var tris = new int[segments * (rings - 1) * 6];
            int t = 0;
            for (int i = 0; i < segments; i++)
            for (int k = 0; k < rings - 1; k++)
            {
                int a0 = i * rings + k;
                int a1 = a0 + 1;
                int b0 = (i + 1) * rings + k;
                int b1 = b0 + 1;
                tris[t++] = a0; tris[t++] = a1; tris[t++] = b0;
                tris[t++] = b0; tris[t++] = a1; tris[t++] = b1;
            }

            var mesh = Own(new Mesh { name = "Mesh_VistaOuterExpanse_" + _spec.Biome, indexFormat = IndexFormat.UInt32 });
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.colors = cols;
            mesh.SetUVs(0, uv0);
            mesh.SetUVs(1, uv1);
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(outerR * 2.4f, 400f, outerR * 2.4f));

            var go = new GameObject("Vista_OuterExpanse");
            go.transform.SetParent(transform, false);
            go.transform.position = _worldCenter;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var mat = Own(new Material(shader) { name = "MAT_VistaOuterExpanse_" + _spec.Biome });
            if (usesSkylineLayerShader)
            {
                mat.SetFloat("_StreakAmount", 0.12f);
                mat.SetFloat("_RimStrength", 0.08f);
                mat.SetColor("_EmberColor", ToColor(_spec.EmberAccent));
                _hazeMaterials.Add(mat);
            }
            else if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", baseCol);
            }
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _vistaRenderers.Add(mr);
        }

        private static readonly float[] SilhouetteRows = { -1f, 0f, 0.28f, 0.58f, 0.84f, 1f };

        private void BuildSilhouetteLayers(Shader shader, bool usesSkylineLayerShader)
        {
            if (shader == null || _spec.Layers == null) return;
            for (int l = 0; l < _spec.Layers.Length; l++)
            {
                var layer = _spec.Layers[l];
                var mesh = BuildSilhouetteMesh(layer);
                var go = new GameObject(layer.Name);
                go.transform.SetParent(transform, false);
                go.transform.position = _worldCenter;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                var mat = Own(new Material(shader) { name = "MAT_" + layer.Name });
                if (usesSkylineLayerShader)
                {
                    mat.SetFloat("_StreakAmount", Mathf.Lerp(0.42f, 0.14f, layer.AerialHaze01));
                    mat.SetFloat("_RimStrength", Mathf.Lerp(0.88f, 0.34f, layer.AerialHaze01));
                    mat.SetColor("_EmberColor", ToColor(_spec.EmberAccent));
                    _hazeMaterials.Add(mat);
                }
                else if (mat.HasProperty("_BaseColor"))
                {
                    mat.SetColor("_BaseColor", ToColor(layer.Albedo));
                }
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                _vistaRenderers.Add(mr);
                _parallax.Add(new ParallaxEntry { Transform = go.transform, Factor = layer.ParallaxFactor, BaseY = _worldCenter.y });
            }
            SilhouetteLayerCount = _spec.Layers.Length;
        }

        private Mesh BuildSilhouetteMesh(VistaLayerProfile layer)
        {
            int seg = layer.Segments;
            int rows = SilhouetteRows.Length;
            var verts = new Vector3[(seg + 1) * rows];
            var cols = new Color[verts.Length];
            var uv0 = new Vector2[verts.Length];
            var uv1 = new Vector2[verts.Length];
            Color albedo = ToColor(layer.Albedo);

            for (int i = 0; i <= seg; i++)
            {
                float a = (i % seg) / (float)seg * Mathf.PI * 2f;
                float p01 = EndlessHorizonVistaRules.EvaluateSilhouetteHeight01(layer, a, _spec.LandmarkAngleRad, out float ember);
                float h = Mathf.Lerp(layer.MinHeightMeters, layer.MaxHeightMeters, p01);
                float jitter = (EndlessHorizonVistaRules.Noise2(Mathf.Cos(a) * 4f + layer.Seed, Mathf.Sin(a) * 4f - layer.Seed) - 0.5f) * 0.065f;
                float r = layer.RadiusMeters * (1f + jitter);
                float cosA = Mathf.Cos(a);
                float sinA = Mathf.Sin(a);

                for (int k = 0; k < rows; k++)
                {
                    float f = SilhouetteRows[k];
                    float y = f < 0f ? -120f : f * h + _spec.ExpanseBaseYOffsetMeters;
                    float rr = r + (f < 0f ? 0f : f * h * layer.SlopeLean);
                    int idx = i * rows + k;
                    verts[idx] = new Vector3(cosA * rr, y, sinA * rr);

                    float tone = EndlessHorizonVistaRules.EvaluateRockTone(layer, a, Mathf.Max(0f, f));
                    Color c = albedo * tone;
                    c.a = f >= 1f ? ember : (f >= 0.84f ? ember * 0.35f : 0f);
                    cols[idx] = c;
                    uv0[idx] = new Vector2(layer.AerialHaze01, Mathf.Max(0f, f));
                    uv1[idx] = new Vector2(a * layer.RadiusMeters * 0.045f, f >= 1f ? 1f : (f >= 0.84f ? 0.55f : 0f));
                }
            }

            var norms = new Vector3[verts.Length];
            for (int i = 0; i <= seg; i++)
            {
                int ip = Mathf.Min(seg, i + 1);
                int im = Mathf.Max(0, i - 1);
                float a = (i % seg) / (float)seg * Mathf.PI * 2f;
                for (int k = 0; k < rows; k++)
                {
                    int kp = Mathf.Min(rows - 1, k + 1);
                    int km = Mathf.Max(1, k - 1);
                    Vector3 da = verts[ip * rows + k] - verts[im * rows + k];
                    Vector3 dv = verts[i * rows + kp] - verts[i * rows + Mathf.Min(km, kp - 1)];
                    if (dv.sqrMagnitude < 1e-6f) dv = Vector3.up;
                    Vector3 n = Vector3.Cross(da, dv).normalized;
                    Vector3 inward = -new Vector3(verts[i * rows + k].x, 0f, verts[i * rows + k].z).normalized;
                    if (Vector3.Dot(n, inward) < 0f) n = -n;
                    float facet = EndlessHorizonVistaRules.EvaluateFacetAngleRad(layer, a, Mathf.Max(0f, SilhouetteRows[k]));
                    n = Quaternion.AngleAxis(facet * Mathf.Rad2Deg, Vector3.up) * n;
                    n = (n + Vector3.up * Mathf.Max(0f, SilhouetteRows[k]) * 0.6f).normalized;
                    norms[i * rows + k] = n;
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

            var m = Own(new Mesh { name = "Mesh_" + layer.Name, indexFormat = IndexFormat.UInt32 });
            m.vertices = verts;
            m.normals = norms;
            m.colors = cols;
            m.SetUVs(0, uv0);
            m.SetUVs(1, uv1);
            m.triangles = tris;
            m.bounds = new Bounds(new Vector3(0f, layer.MaxHeightMeters * 0.5f, 0f), new Vector3(layer.RadiusMeters * 3f, layer.MaxHeightMeters * 3f + 280f, layer.RadiusMeters * 3f));
            return m;
        }

        private void BuildMistBands(Shader mistShader)
        {
            if (mistShader == null || _spec.MistBands == null) return;
            for (int b = 0; b < _spec.MistBands.Length; b++)
            {
                var band = _spec.MistBands[b];
                const int seg = 160;
                float[] rowsF = { 0f, 0.28f, 1f };
                var verts = new Vector3[(seg + 1) * rowsF.Length];
                var uv = new Vector2[verts.Length];
                for (int i = 0; i <= seg; i++)
                {
                    float a = (i % seg) / (float)seg * Mathf.PI * 2f;
                    float cosA = Mathf.Cos(a);
                    float sinA = Mathf.Sin(a);
                    for (int k = 0; k < rowsF.Length; k++)
                    {
                        int idx = i * rowsF.Length + k;
                        verts[idx] = new Vector3(cosA * band.RadiusMeters, -14f + rowsF[k] * (band.HeightMeters + 14f), sinA * band.RadiusMeters);
                        uv[idx] = new Vector2(i / (float)seg * band.RadiusMeters * 0.011f, rowsF[k]);
                    }
                }

                var tris = new int[seg * (rowsF.Length - 1) * 6];
                int t = 0;
                for (int i = 0; i < seg; i++)
                for (int k = 0; k < rowsF.Length - 1; k++)
                {
                    int a0 = i * rowsF.Length + k;
                    int a1 = a0 + 1;
                    int b0 = (i + 1) * rowsF.Length + k;
                    int b1 = b0 + 1;
                    tris[t++] = a0; tris[t++] = b0; tris[t++] = a1;
                    tris[t++] = a1; tris[t++] = b0; tris[t++] = b1;
                }

                var mesh = Own(new Mesh { name = "Mesh_VistaMistBand_" + _spec.Biome + "_" + b });
                mesh.vertices = verts;
                mesh.SetUVs(0, uv);
                mesh.triangles = tris;
                mesh.bounds = new Bounds(new Vector3(0f, band.HeightMeters * 0.5f, 0f), new Vector3(band.RadiusMeters * 3f, band.HeightMeters * 3f + 200f, band.RadiusMeters * 3f));

                var go = new GameObject("Vista_MistBand_" + (b + 1));
                go.transform.SetParent(transform, false);
                go.transform.position = _worldCenter;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                var mat = Own(new Material(mistShader) { name = "MAT_VistaMist_" + _spec.Biome + "_" + b });
                mat.SetFloat("_Opacity", band.Opacity01);
                mat.SetFloat("_Speed", band.DriftSpeed);
                _hazeMaterials.Add(mat);
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                _vistaRenderers.Add(mr);

                float pFactor = _spec.Layers != null && _spec.Layers.Length > 0
                    ? Mathf.Lerp(
                        _spec.Layers[Mathf.Min(b, _spec.Layers.Length - 1)].ParallaxFactor,
                        _spec.Layers[Mathf.Min(b + 1, _spec.Layers.Length - 1)].ParallaxFactor,
                        0.5f)
                    : 0.35f;
                _parallax.Add(new ParallaxEntry { Transform = go.transform, Factor = pFactor, BaseY = _worldCenter.y });
            }
            MistBandCount = _spec.MistBands.Length;
        }

        private void BuildGroundMistBlanket(Shader softShader)
        {
            if (softShader == null) return;
            var gm = _spec.GroundMist;
            if (gm.Opacity01 <= 0.001f || gm.OuterRadiusMeters <= gm.InnerRadiusMeters + 1f) return;

            const int seg = 128;
            const int rings = 5;
            var verts = new Vector3[(seg + 1) * rings];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var cols = new Color[verts.Length];

            for (int i = 0; i <= seg; i++)
            {
                float a = (i % seg) / (float)seg * Mathf.PI * 2f;
                float cosA = Mathf.Cos(a);
                float sinA = Mathf.Sin(a);
                for (int k = 0; k < rings; k++)
                {
                    float v = k / (float)(rings - 1);
                    float r = Mathf.Lerp(gm.InnerRadiusMeters, gm.OuterRadiusMeters, v);
                    // Sobe muito suavemente na metade externa para simular colchão de névoa volumétrica (Dream Crossroad)
                    float y = gm.BaseYOffsetMeters + Mathf.Sin(v * Mathf.PI) * 3.8f;
                    int idx = i * rings + k;
                    verts[idx] = new Vector3(cosA * r, y, sinA * r);
                    norms[idx] = Vector3.up;
                    uvs[idx] = new Vector2(i / (float)seg * 4f, v);
                    cols[idx] = Color.white;
                }
            }

            var tris = new int[seg * (rings - 1) * 6];
            int t = 0;
            for (int i = 0; i < seg; i++)
            for (int k = 0; k < rings - 1; k++)
            {
                int a0 = i * rings + k;
                int a1 = a0 + 1;
                int b0 = (i + 1) * rings + k;
                int b1 = b0 + 1;
                tris[t++] = a0; tris[t++] = a1; tris[t++] = b0;
                tris[t++] = b0; tris[t++] = a1; tris[t++] = b1;
            }

            var mesh = Own(new Mesh { name = "Mesh_VistaGroundMistBlanket_" + _spec.Biome });
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(gm.OuterRadiusMeters * 2.5f, 80f, gm.OuterRadiusMeters * 2.5f));

            var go = new GameObject("Vista_GroundMistBlanket");
            go.transform.SetParent(transform, false);
            go.transform.position = _worldCenter;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var mat = Own(new Material(softShader) { name = "MAT_VistaGroundMist_" + _spec.Biome });
            mat.SetFloat("_Mode", 1f);
            mat.SetColor("_BaseColor", ToColor(gm.CoolColor));
            mat.SetColor("_WarmColor", ToColor(gm.WarmRimColor));
            mat.SetFloat("_MistSpeed", gm.DriftSpeed);
            mat.SetFloat("_Opacity", Mathf.Min(gm.Opacity01, EndlessHorizonVistaRules.MaxGroundMistOpacity));
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _vistaRenderers.Add(mr);
            _parallax.Add(new ParallaxEntry { Transform = go.transform, Factor = 0.22f, BaseY = _worldCenter.y });
            HasGroundMistBlanket = true;
        }

        private void BuildPanoramicCloudVeil(Shader softShader)
        {
            if (softShader == null) return;
            var cv = _spec.CloudVeil;
            if (cv.Opacity01 <= 0.001f || cv.HeightMeters <= 1f) return;

            var cloudTex = Resources.Load<Texture2D>(EndlessHorizonVistaRules.PanoramicCloudsTextureResource);
            const int seg = 128;
            const int rows = 4;
            var verts = new Vector3[(seg + 1) * rows];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var cols = new Color[verts.Length];

            for (int i = 0; i <= seg; i++)
            {
                float u = i / (float)seg * cv.HorizontalRepeats;
                float a = (i % seg) / (float)seg * Mathf.PI * 2f;
                float cosA = Mathf.Cos(a);
                float sinA = Mathf.Sin(a);
                for (int k = 0; k < rows; k++)
                {
                    float v = k / (float)(rows - 1);
                    // Leve curvatura para dentro no topo (efeito domo suave)
                    float r = cv.RadiusMeters * (1f - v * v * 0.06f);
                    float y = cv.BaseYOffsetMeters + v * cv.HeightMeters;
                    int idx = i * rows + k;
                    verts[idx] = new Vector3(cosA * r, y, sinA * r);
                    norms[idx] = new Vector3(-cosA, 0.2f, -sinA).normalized;
                    uvs[idx] = new Vector2(u, v);
                    cols[idx] = Color.white;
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

            var mesh = Own(new Mesh { name = "Mesh_VistaCloudVeil_" + _spec.Biome });
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.colors = cols;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(new Vector3(0f, cv.HeightMeters * 0.5f, 0f), new Vector3(cv.RadiusMeters * 3f, cv.HeightMeters * 3f + 240f, cv.RadiusMeters * 3f));

            var go = new GameObject("Vista_HorizonCloudVeil");
            go.transform.SetParent(transform, false);
            go.transform.position = _worldCenter;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var mat = Own(new Material(softShader) { name = "MAT_VistaCloudVeil_" + _spec.Biome });
            mat.SetFloat("_Mode", 2f);
            if (cloudTex != null) mat.SetTexture("_BaseMap", cloudTex);
            mat.SetColor("_BaseColor", ToColor(cv.CoolTint));
            mat.SetColor("_WarmColor", ToColor(cv.WarmTint));
            mat.SetFloat("_MistSpeed", cv.DriftSpeed);
            mat.SetFloat("_Opacity", Mathf.Min(cv.Opacity01, EndlessHorizonVistaRules.MaxCloudVeilOpacity));
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _vistaRenderers.Add(mr);
            _parallax.Add(new ParallaxEntry { Transform = go.transform, Factor = 0.88f, BaseY = _worldCenter.y });
            HasPanoramicCloudVeil = true;
        }

        private void SetupProceduralSkybox(Shader skyShader)
        {
            if (skyShader == null) return;
            _previousSkybox = RenderSettings.skybox;
            _skyMat = Own(new Material(skyShader) { name = "MAT_EndlessHorizonSky_" + _spec.Biome });
            _skyMat.SetColor("_ZenithColor", ToColor(_spec.SkyZenith));
            _skyMat.SetColor("_HorizonCool", ToColor(_spec.SkyHorizonCool));
            _skyMat.SetColor("_HorizonWarm", ToColor(_spec.SkyHorizonWarm));
            _skyMat.SetColor("_BelowColor", ToColor(_spec.SkyBelow));
            _skyMat.SetColor("_CloudLit", ToColor(_spec.CloudLit));
            _skyMat.SetColor("_CloudShadow", ToColor(_spec.CloudShadow));
            _skyMat.SetColor("_MoonTint", ToColor(_spec.MoonTint));
            if (_skyMat.HasProperty("_CloudCover")) _skyMat.SetFloat("_CloudCover", _spec.CloudCover);
            if (_skyMat.HasProperty("_Exposure")) _skyMat.SetFloat("_Exposure", _spec.SkyExposure);
            RenderSettings.skybox = _skyMat;

            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.Skybox;
                if (cam.farClipPlane < EndlessHorizonVistaRules.MinFarClipMeters)
                    cam.farClipPlane = EndlessHorizonVistaRules.MinFarClipMeters;
            }
        }

        private void SetupSkyFillLight()
        {
            var go = new GameObject("Vista_SkyFillLight");
            go.transform.SetParent(transform, false);
            _fillLight = go.AddComponent<Light>();
            _fillLight.type = LightType.Directional;
            _fillLight.shadows = LightShadows.None;
            _fillLight.color = ToColor(_spec.SkyFillColor);
            _fillLight.intensity = _spec.SkyFillIntensity;
            _fillLight.renderMode = LightRenderMode.ForcePixel;
        }

        private void ApplyHazeColors()
        {
            Color cool = ToColor(_spec.SkyHorizonCool);
            Color warm = ToColor(_spec.SkyHorizonWarm);
            for (int i = 0; i < _hazeMaterials.Count; i++)
            {
                var m = _hazeMaterials[i];
                if (m == null) continue;
                if (m.HasProperty("_HazeColor")) m.SetColor("_HazeColor", cool);
                if (m.HasProperty("_HazeSunColor")) m.SetColor("_HazeSunColor", warm);
            }
        }

        private void UpdateSunUniforms()
        {
            Light sun = RenderSettings.sun;
            if (sun == null)
            {
                var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i] != null && lights[i] != _fillLight && lights[i].type == LightType.Directional && lights[i].enabled)
                    {
                        sun = lights[i];
                        break;
                    }
                }
            }
            if (sun == null) return;
            Vector3 f = sun.transform.forward;
            if (_skyMat != null)
            {
                _skyMat.SetVector("_SunDir", -f);
                _skyMat.SetColor("_SunColor", sun.color * Mathf.Clamp(sun.intensity / 2.2f, 0.65f, 1.30f));
                Vector3 anti = new Vector3(f.x, 0f, f.z);
                anti = anti.sqrMagnitude > 1e-6f ? anti.normalized : Vector3.forward;
                Vector3 side = Vector3.Cross(Vector3.up, anti);
                _skyMat.SetVector("_MoonDir", (anti + side * 0.35f + Vector3.up * 0.42f).normalized);
                _skyMat.SetVector("_Moon2Dir", (anti + side * 0.72f + Vector3.up * 0.25f).normalized);
            }
            if (_fillLight != null)
            {
                float yaw = sun.transform.eulerAngles.y + 180f;
                _fillLight.transform.rotation = Quaternion.Euler(28f, yaw, 0f);
            }
        }

        // ------------------------------------------------------------------ Ciclo URP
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
            if (_isVisible) UpdateSunUniforms();
        }

        private void OnBeginCameraRendering(ScriptableRenderContext ctx, Camera cam)
        {
            if (!_isVisible || cam == null || cam.cameraType != CameraType.Game) return;
            if (cam.farClipPlane < EndlessHorizonVistaRules.MinFarClipMeters)
                cam.farClipPlane = EndlessHorizonVistaRules.MinFarClipMeters;
            if (_applySkybox && _skyMat != null && cam.clearFlags == CameraClearFlags.SolidColor)
                cam.clearFlags = CameraClearFlags.Skybox;

            Vector3 cp = cam.transform.position;
            for (int i = 0; i < _parallax.Count; i++)
            {
                var p = _parallax[i];
                if (p.Transform == null) continue;
                p.Transform.position = new Vector3(
                    _worldCenter.x + (cp.x - _worldCenter.x) * p.Factor,
                    p.BaseY,
                    _worldCenter.z + (cp.z - _worldCenter.z) * p.Factor);
            }
        }

        private void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            if (_applySkybox && _skyMat != null && RenderSettings.skybox == _skyMat)
                RenderSettings.skybox = _previousSkybox;
            for (int i = 0; i < _ownedAssets.Count; i++)
            {
                if (_ownedAssets[i] == null) continue;
                if (Application.isPlaying) Destroy(_ownedAssets[i]);
                else DestroyImmediate(_ownedAssets[i]);
            }
            _ownedAssets.Clear();
        }

        private T Own<T>(T obj) where T : Object
        {
            if (obj != null) _ownedAssets.Add(obj);
            return obj;
        }

        private static Shader LoadShader(string resourcePath, string shaderName)
        {
            var s = Resources.Load<Shader>(resourcePath);
            if (s == null) s = Shader.Find(shaderName);
            return s != null && s.isSupported ? s : null;
        }

        private static Color ToColor(VistaRgba c) => new Color(c.R, c.G, c.B, c.A);
    }
}
