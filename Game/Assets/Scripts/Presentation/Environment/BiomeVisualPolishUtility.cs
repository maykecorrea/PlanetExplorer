using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation.Environment
{
    public enum BiomePostPreset
    {
        SelvaVyr,
        FerrumIX,
        NoZero,
        MiragemDeVidro,
        MotherShip,
        Hangar,
        AureaNexo,
        FendaDestrocos,
        EclipsePerpetuo,
        MarDeNevoa,
        CoracaoAnu,
        PortoLivreSunset,
        ArchonImperial,
        SpaceFlight
    }

    /// <summary>
    /// Utilitário compartilhado de polimento visual URP 17.7 (Unity 6.7):
    /// - Volumes de pós-processamento sutis e coerentes por bioma (ACES, Bloom contido, Grading, Vinheta, GTAO/SSR);
    /// - Textura radial macia para partículas (elimina quadrados opacos);
    /// - Barreiras de energia translúcidas (elimina muros opacos estourados);
    /// - Composição decorativa de perímetro com modelos 3D reais do projeto (sem bloquear caminhos/spawns).
    /// </summary>
    public static class BiomeVisualPolishUtility
    {
        private static Texture2D _softRadialTex;
        private static readonly Dictionary<string, GameObject> _prefabCache = new Dictionary<string, GameObject>();
        private static Shader _softParticleShader;
        private static bool _softParticleShaderSearched;
        private static Shader _energyBarrierShader;
        private static bool _energyBarrierShaderSearched;
        private static readonly Dictionary<Material, Material> _cavernBWallMatCache = new Dictionary<Material, Material>();
        private static readonly HashSet<Material> _cavernBWallLiftedSet = new HashSet<Material>();
        private static readonly Dictionary<Material, Material> _cavernBCrystalMatCache = new Dictionary<Material, Material>();
        private static readonly HashSet<Material> _cavernBCrystalLiftedSet = new HashSet<Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCaches()
        {
            foreach (var kv in _cavernBWallMatCache)
                DestroyOwnedObject(kv.Value);
            _cavernBWallMatCache.Clear();
            _cavernBWallLiftedSet.Clear();

            foreach (var kv in _cavernBCrystalMatCache)
                DestroyOwnedObject(kv.Value);
            _cavernBCrystalMatCache.Clear();
            _cavernBCrystalLiftedSet.Clear();

            DestroyOwnedObject(_softRadialTex);
            _softRadialTex = null;

            _prefabCache.Clear();
            _softParticleShader = null;
            _softParticleShaderSearched = false;
            _energyBarrierShader = null;
            _energyBarrierShaderSearched = false;
        }

        private static void DestroyOwnedObject(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }

        private static Shader GetSoftParticleShader()
        {
            if (_softParticleShader != null) return _softParticleShader;
            if (_softParticleShaderSearched) return null;
            _softParticleShaderSearched = true;
            _softParticleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            return _softParticleShader;
        }

        private static Shader GetEnergyBarrierShader()
        {
            if (_energyBarrierShader != null) return _energyBarrierShader;
            if (_energyBarrierShaderSearched) return null;
            _energyBarrierShaderSearched = true;
            _energyBarrierShader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            return _energyBarrierShader;
        }

        public static Texture2D GetSoftRadialTexture()
        {
            if (_softRadialTex != null) return _softRadialTex;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Tex_BiomeSoftRadialGlow",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float half = (size - 1) * 0.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a); // smoothstep radial falloff
                    byte ab = (byte)Mathf.RoundToInt(a * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, ab);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            _softRadialTex = tex;
            return tex;
        }

        public static Material CreateSoftParticleMaterial(string name, Color tint, bool additive = true)
        {
            var sh = GetSoftParticleShader();
            if (sh == null) return null;

            var mat = new Material(sh) { name = name };
            var radial = GetSoftRadialTexture();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", radial);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", radial);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent + 10;
            return mat;
        }

        public static Material CreateTranslucentEnergyBarrierMaterial(string name, Color tint, Color emission)
        {
            var sh = GetEnergyBarrierShader();
            if (sh == null) return null;

            var mat = new Material(sh) { name = name };
            Color c = new Color(tint.r, tint.g, tint.b, Mathf.Clamp(tint.a, 0.14f, 0.34f));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // Double-sided energy curtain
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.88f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.05f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;

            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            return mat;
        }

        private sealed class OwnedVolumeProfileCleanup : MonoBehaviour
        {
            public VolumeProfile Profile;

            private void OnDestroy()
            {
                if (Profile == null) return;
                DestroyOwnedObject(Profile);
                Profile = null;
            }
        }

        public static Volume EnsureBiomePostVolume(Transform parent, string volumeName, BiomePostPreset preset)
        {
            if (parent != null)
            {
                var existing = parent.Find(volumeName);
                if (existing != null)
                {
                    var ev = existing.GetComponent<Volume>();
                    if (ev != null) return ev;
                }
            }

            var go = new GameObject(volumeName);
            if (parent != null) go.transform.SetParent(parent, false);
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1.5f;
            vol.weight = 1f;

            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            prof.name = volumeName + "_Profile";
            prof.hideFlags = HideFlags.DontSave;
            var cleanup = go.AddComponent<OwnedVolumeProfileCleanup>();
            cleanup.Profile = prof;

            var tm = prof.Add<Tonemapping>(true);
            tm.active = true;
            tm.mode.Override(TonemappingMode.ACES);

            var qp = GameSettingsManager.ActiveQualityProfile;
            var bl = prof.Add<Bloom>(true);
            float bloomThreshold = 1.14f;
            float bloomIntensity = 0.24f;
            float bloomScatter = 0.50f;
            bl.highQualityFiltering.Override(qp.HighQualityBloom);
            bl.maxIterations.Override(qp.BloomMaxIterations);

            var ca = prof.Add<ColorAdjustments>(true);
            var st = prof.Add<SplitToning>(true);
            var vig = prof.Add<Vignette>(true);
            vig.smoothness.Override(0.42f);

            float postExposure = 0.02f;
            float contrast = 0f;
            float saturation = 0f;
            float vigIntensity = 0f;
            bool vigActive = true;

            switch (preset)
            {
                case BiomePostPreset.SelvaVyr:
                    postExposure = 0.08f;
                    contrast = 10f;
                    saturation = 12f;
                    bloomIntensity = 0.26f;
                    st.shadows.Override(EnchantedLookRules.SplitTone(new Color(0.28f, 0.46f, 0.40f, 1f)));
                    st.highlights.Override(EnchantedLookRules.SplitTone(new Color(1.00f, 0.96f, 0.82f, 1f)));
                    st.balance.Override(2f);
                    vig.color.Override(new Color(0.04f, 0.09f, 0.07f, 1f));
                    vigIntensity = 0.22f;
                    break;

                case BiomePostPreset.FerrumIX:
                    postExposure = 0.12f;
                    contrast = 2f;
                    saturation = 4f;
                    st.shadows.Override(EnchantedLookRules.SplitTone(new Color(0.34f, 0.34f, 0.40f, 1f)));
                    st.highlights.Override(EnchantedLookRules.SplitTone(new Color(1.00f, 0.88f, 0.72f, 1f)));
                    st.balance.Override(4f);
                    vig.color.Override(new Color(0.08f, 0.05f, 0.04f, 1f));
                    vigIntensity = 0.09f;
                    break;

                case BiomePostPreset.NoZero:
                    postExposure = 0.06f;
                    contrast = 10f;
                    saturation = 12f;
                    bloomThreshold = 1.12f;
                    bloomIntensity = 0.34f;
                    bloomScatter = 0.54f;
                    st.shadows.Override(EnchantedLookRules.SplitTone(new Color(0.28f, 0.32f, 0.50f, 1f)));
                    st.highlights.Override(EnchantedLookRules.SplitTone(new Color(0.88f, 0.96f, 1.00f, 1f)));
                    st.balance.Override(-2f);
                    vig.color.Override(new Color(0.04f, 0.05f, 0.13f, 1f));
                    vigIntensity = 0.14f;
                    break;

                case BiomePostPreset.MiragemDeVidro:
                    postExposure = 0.08f;
                    contrast = 4f;
                    saturation = 4f;
                    st.shadows.Override(EnchantedLookRules.SplitTone(new Color(0.30f, 0.44f, 0.50f, 1f)));
                    st.highlights.Override(EnchantedLookRules.SplitTone(new Color(1.00f, 0.97f, 0.90f, 1f)));
                    st.balance.Override(-2f);
                    vig.color.Override(new Color(0.05f, 0.10f, 0.13f, 1f));
                    vigIntensity = 0.08f;
                    break;

                case BiomePostPreset.MotherShip:
                    vol.priority = 25f;
                    postExposure = 0.15f;
                    contrast = 0f;
                    saturation = 2f;
                    bloomIntensity = 0.18f;
                    st.active = false;
                    vigActive = false;
                    vigIntensity = 0f;
                    break;

                case BiomePostPreset.Hangar:
                    postExposure = 0.12f;
                    contrast = 8f;
                    saturation = 8f;
                    bloomIntensity = 0.30f;
                    st.shadows.Override(EnchantedLookRules.SplitTone(new Color(0.30f, 0.36f, 0.46f, 1f)));
                    st.highlights.Override(EnchantedLookRules.SplitTone(new Color(1.00f, 0.90f, 0.74f, 1f)));
                    st.balance.Override(4f);
                    vig.color.Override(new Color(0.04f, 0.05f, 0.09f, 1f));
                    vigIntensity = 0.11f;
                    break;

                case BiomePostPreset.AureaNexo:
                    postExposure = 0.10f;
                    contrast = 10f;
                    saturation = 12f;
                    bloomThreshold = 1.12f;
                    bloomIntensity = 0.32f;
                    bloomScatter = 0.52f;
                    st.shadows.Override(EnchantedLookRules.SplitTone(new Color(0.28f, 0.36f, 0.50f, 1f)));
                    st.highlights.Override(EnchantedLookRules.SplitTone(new Color(1.00f, 0.95f, 0.84f, 1f)));
                    st.balance.Override(0f);
                    vig.color.Override(new Color(0.04f, 0.06f, 0.11f, 1f));
                    vigIntensity = 0.12f;
                    break;

                case BiomePostPreset.FendaDestrocos:
                    postExposure = 0.04f;
                    contrast = 15f;
                    saturation = 10f;
                    bloomThreshold = 1.12f;
                    bloomIntensity = 0.34f;
                    bloomScatter = 0.54f;
                    st.shadows.Override(EnchantedLookRules.SplitTone(new Color(0.24f, 0.34f, 0.52f, 1f)));
                    st.highlights.Override(EnchantedLookRules.SplitTone(new Color(1.00f, 0.74f, 0.44f, 1f)));
                    st.balance.Override(-4f);
                    vig.color.Override(new Color(0.03f, 0.05f, 0.10f, 1f));
                    vigIntensity = 0.24f;
                    break;

                case BiomePostPreset.EclipsePerpetuo:
                    postExposure = 0.02f;
                    contrast = 16f;
                    saturation = 11f;
                    bloomThreshold = 1.12f;
                    bloomIntensity = 0.36f;
                    bloomScatter = 0.56f;
                    st.shadows.Override(EnchantedLookRules.SplitTone(new Color(0.28f, 0.22f, 0.50f, 1f)));
                    st.highlights.Override(EnchantedLookRules.SplitTone(new Color(1.00f, 0.80f, 0.48f, 1f)));
                    st.balance.Override(4f);
                    vig.color.Override(new Color(0.05f, 0.03f, 0.10f, 1f));
                    vigIntensity = 0.26f;
                    break;

                case BiomePostPreset.MarDeNevoa:
                    postExposure = 0.04f;
                    contrast = 14f;
                    saturation = 8f;
                    bloomThreshold = 1.14f;
                    bloomIntensity = 0.32f;
                    bloomScatter = 0.55f;
                    st.shadows.Override(EnchantedLookRules.SplitTone(new Color(0.20f, 0.36f, 0.46f, 1f)));
                    st.highlights.Override(EnchantedLookRules.SplitTone(new Color(1.00f, 0.86f, 0.62f, 1f)));
                    st.balance.Override(-6f);
                    vig.color.Override(new Color(0.03f, 0.07f, 0.11f, 1f));
                    vigIntensity = 0.22f;
                    break;

                case BiomePostPreset.CoracaoAnu:
                    postExposure = 0.08f;
                    contrast = 13f;
                    saturation = 13f;
                    bloomThreshold = 1.12f;
                    bloomIntensity = 0.35f;
                    bloomScatter = 0.54f;
                    st.shadows.Override(EnchantedLookRules.SplitTone(new Color(0.24f, 0.32f, 0.56f, 1f)));
                    st.highlights.Override(EnchantedLookRules.SplitTone(new Color(1.00f, 0.92f, 0.64f, 1f)));
                    st.balance.Override(2f);
                    vig.color.Override(new Color(0.04f, 0.05f, 0.12f, 1f));
                    vigIntensity = 0.18f;
                    break;

                case BiomePostPreset.PortoLivreSunset:
                    postExposure = 0.10f;
                    contrast = 11f;
                    saturation = 14f;
                    bloomThreshold = 1.16f;
                    bloomIntensity = 0.30f;
                    bloomScatter = 0.52f;
                    st.shadows.Override(EnchantedLookRules.SplitTone(new Color(0.38f, 0.28f, 0.44f, 1f)));
                    st.highlights.Override(EnchantedLookRules.SplitTone(new Color(1.00f, 0.78f, 0.48f, 1f)));
                    st.balance.Override(10f);
                    vig.color.Override(new Color(0.10f, 0.05f, 0.04f, 1f));
                    vigIntensity = 0.16f;
                    break;

                case BiomePostPreset.ArchonImperial:
                    postExposure = 0.02f;
                    contrast = 15f;
                    saturation = 10f;
                    bloomThreshold = 1.12f;
                    bloomIntensity = 0.34f;
                    bloomScatter = 0.54f;
                    st.shadows.Override(EnchantedLookRules.SplitTone(new Color(0.30f, 0.18f, 0.34f, 1f)));
                    st.highlights.Override(EnchantedLookRules.SplitTone(new Color(1.00f, 0.58f, 0.46f, 1f)));
                    st.balance.Override(-4f);
                    vig.color.Override(new Color(0.09f, 0.02f, 0.04f, 1f));
                    vigIntensity = 0.25f;
                    break;

                case BiomePostPreset.SpaceFlight:
                    // Espaco 3D AAA: prioridade acima da Nave-Mae enquanto ativo; Bloom HDR cinematografico
                    // para motores/lasers/coroa solar + FilmGrain sutil (0.08) contra banding em ceu escuro.
                    vol.priority = 30f;
                    postExposure = 0.06f;
                    contrast = 10f;
                    saturation = 8f;
                    bloomThreshold = 1.05f;
                    bloomIntensity = 0.46f;
                    bloomScatter = 0.56f;
                    st.shadows.Override(new Color(0.28f, 0.38f, 0.58f, 1f));
                    st.highlights.Override(new Color(1.00f, 0.89f, 0.68f, 1f));
                    st.balance.Override(-4f);
                    vig.color.Override(new Color(0.01f, 0.02f, 0.05f, 1f));
                    vig.smoothness.Override(0.48f);
                    vigIntensity = 0.14f;
                    break;
            }

            if (preset == BiomePostPreset.SpaceFlight)
            {
                bl.threshold.Override(bloomThreshold);
                bl.intensity.Override(bloomIntensity * GameSettingsManager.BloomIntensityScale);
                bl.scatter.Override(bloomScatter);

                var grain = prof.Add<FilmGrain>(true);
                grain.active = true;
                grain.type.Override(FilmGrainLookup.Thin1);
                grain.intensity.Override(0.08f);
                grain.response.Override(0.85f);

                var chroma = prof.Add<ChromaticAberration>(true);
                chroma.active = true;
                chroma.intensity.Override(0f);
            }
            else
            {
                // Preserve EnchantedLookRules bloom threshold, scatter, exposure, and split-tone bounds
                // while allowing cinematic biome presets up to contrast 16, saturation 14, vignette 0.26, and boss bloom cap 0.38.
                bl.threshold.Override(EnchantedLookRules.BloomThreshold(bloomThreshold));
                bl.intensity.Override(EnchantedLookRules.BossBloomIntensity(bloomIntensity) * GameSettingsManager.BloomIntensityScale);
                bl.scatter.Override(EnchantedLookRules.BloomScatter(bloomScatter));
            }

            ca.postExposure.Override(EnchantedLookRules.PostExposure(postExposure));
            ca.contrast.Override(Mathf.Clamp(contrast, EnchantedLookRules.ContrastMin, 16f));
            ca.saturation.Override(Mathf.Clamp(saturation, EnchantedLookRules.SaturationMin, 14f));

            vig.active = vigActive;
            vig.intensity.Override(vigActive ? Mathf.Clamp(vigIntensity, 0f, 0.26f) : 0f);

            vol.sharedProfile = prof;
            return vol;
        }

        /// <summary>
        /// Hook seguro para pulsar aberração cromática dinâmica (dobra/turbo/impacto) num Volume existente.
        /// </summary>
        public static void SetVolumeChromaticAberration(Volume vol, float intensity01)
        {
            if (vol == null) return;
            var prof = vol.HasInstantiatedProfile() ? vol.profile : vol.sharedProfile;
            if (prof == null) return;
            if (!prof.TryGet<ChromaticAberration>(out var chroma))
            {
                if (intensity01 <= 0.0001f) return;
                chroma = prof.Add<ChromaticAberration>(true);
            }
            float clamped = float.IsNaN(intensity01) || float.IsInfinity(intensity01)
                ? 0f
                : Mathf.Clamp(intensity01, 0f, 0.25f);
            chroma.active = clamped > 0.0001f;
            chroma.intensity.Override(clamped);
        }

        /// <summary>
        /// MotherShip: reaplica o perfil limpo da Nave-Mãe mantendo ACES Tonemapping ativo
        /// com exposição contida em EnchantedLookRules e contraste neutro.
        /// </summary>
        public static void ReassertMotherShipPost()
        {
            var go = GameObject.Find("MotherShip_BiomePostVolume");
            if (go == null) return;
            var vol = go.GetComponent<Volume>();
            var prof = vol != null ? (vol.HasInstantiatedProfile() ? vol.profile : vol.sharedProfile) : null;
            if (prof == null) return;
            if (!prof.TryGet<Tonemapping>(out var tm)) tm = prof.Add<Tonemapping>(true);
            tm.active = true;
            tm.mode.Override(TonemappingMode.ACES);
            if (prof.TryGet<ColorAdjustments>(out var ca))
            {
                ca.active = true;
                ca.postExposure.Override(EnchantedLookRules.PostExposure(0.15f));
                ca.contrast.Override(EnchantedLookRules.Contrast(0f));
                ca.saturation.Override(EnchantedLookRules.Saturation(0f));
                ca.colorFilter.Override(Color.white);
            }
            if (prof.TryGet<SplitToning>(out var st)) st.active = false;
            if (prof.TryGet<Vignette>(out var vig)) { vig.active = false; vig.intensity.Override(0f); }
        }

        /// <summary>KharDun cenario B: caverna um pouco mais legivel (exposicao alvo idempotente dentro de EnchantedLookRules, vinheta menor), sem mexer na cor dos cristais.</summary>
        private const float CavernBMinPostExposure = EnchantedLookRules.CavePostExposure + 0.10f;
        // DS-228: o chao/rocha da caverna B (GroundBiomeBlend) nao recebe propriedades novas do material na GPU;
        // o preenchimento vai por variavel global, ligada so no cenario B e zerada nas outras cenas Khar-Dun.
        public static readonly Color CavernBFloorFill = new Color(0.20f, 0.18f, 0.155f, 1f);
        public static readonly Color CavernBWallEmission = new Color(0.070f, 0.063f, 0.055f, 1f);

        public static void SetKharDunCavernBFloorFill(bool on)
        {
            Shader.SetGlobalColor("_DS228CaveBFloorFill", on ? CavernBFloorFill : Color.clear);
            Shader.SetGlobalFloat("_DS228CaveBCrystalBlue", on ? 1f : 0f);
        }

        private static void LiftKharDunCavernBWalls()
        {
            foreach (var rr in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var mats = rr.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var mm = mats[i];
                    if (mm == null || _cavernBWallLiftedSet.Contains(mm) || !mm.name.Contains("cave_wall_straight_01_Cave")) continue;
                    if (!_cavernBWallMatCache.TryGetValue(mm, out var inst) || inst == null)
                    {
                        inst = new Material(mm)
                        {
                            name = mm.name + "_CavernB",
                            hideFlags = HideFlags.DontSave
                        };
                        inst.EnableKeyword("_EMISSION");
                        inst.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                        if (inst.HasProperty("_EmissionColor")) inst.SetColor("_EmissionColor", CavernBWallEmission);
                        _cavernBWallMatCache[mm] = inst;
                        _cavernBWallLiftedSet.Add(inst);
                    }
                    mats[i] = inst;
                    changed = true;
                }
                if (changed) rr.sharedMaterials = mats;
            }
        }

        // DS-228: no estado estavel (a partir do 2o quadro) o aglomerado grande da caverna B usa Mat_LS_Crystal_639
        // (nucleo lilas) e aparece rosa-claro; nos quadros anteriores aprovados ele aparece azul vivo.
        // So na caverna B: copia em instancia em cache as cores do cristal azul 389, sem alterar o asset nem outras cenas.
        private static void LiftKharDunCavernBCrystals()
        {
            foreach (var rr in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var mats = rr.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var mm = mats[i];
                    if (mm == null || _cavernBCrystalLiftedSet.Contains(mm) || !mm.name.Contains("Mat_LS_Crystal_639")) continue;
                    if (!_cavernBCrystalMatCache.TryGetValue(mm, out var inst) || inst == null)
                    {
                        inst = new Material(mm)
                        {
                            name = mm.name + "_CavernB",
                            hideFlags = HideFlags.DontSave
                        };
                        if (inst.HasProperty("_BaseColor")) inst.SetColor("_BaseColor", new Color(0.05f, 0.113f, 0.13f, 1f));
                        if (inst.HasProperty("_DeepColor")) inst.SetColor("_DeepColor", new Color(0.0125f, 0.03f, 0.052f, 1f));
                        if (inst.HasProperty("_CoreColor")) inst.SetColor("_CoreColor", new Color(0.616f, 1.2656f, 1.4f, 1.4f));
                        if (inst.HasProperty("_RimColor")) inst.SetColor("_RimColor", new Color(0.984f, 1.4944f, 1.6f, 1.6f));
                        if (inst.HasProperty("_EmissionStrength")) inst.SetFloat("_EmissionStrength", 0.25f);
                        _cavernBCrystalMatCache[mm] = inst;
                        _cavernBCrystalLiftedSet.Add(inst);
                    }
                    mats[i] = inst;
                    changed = true;
                }
                if (changed) rr.sharedMaterials = mats;
            }
        }

        public static void LiftKharDunCavernBPost()
        {
            foreach (var v in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var vp = v.HasInstantiatedProfile() ? v.profile : v.sharedProfile;
                if (vp == null) continue;
                if (vp.TryGet<ColorAdjustments>(out var bca))
                {
                    float targetExposure = EnchantedLookRules.PostExposure(Mathf.Max(bca.postExposure.value, CavernBMinPostExposure));
                    bca.postExposure.Override(targetExposure);
                }
                if (vp.TryGet<Vignette>(out var bvig))
                {
                    bvig.intensity.Override(EnchantedLookRules.Vignette(Mathf.Min(bvig.intensity.value, 0.16f)));
                }
            }
            // Luz de preenchimento fria e sem sombra: silhuetas de monstros/props e demais materiais ficam legiveis.
            if (GameObject.Find("DS228_CavernB_ReadableFill") == null)
            {
                var fg = new GameObject("DS228_CavernB_ReadableFill");
                var fl = fg.AddComponent<Light>();
                fl.type = LightType.Directional;
                fl.color = new Color(0.86f, 0.82f, 0.76f);
                fl.intensity = 0.22f;
                fl.shadows = LightShadows.None;
                fg.transform.rotation = Quaternion.Euler(58f, -30f, 0f);
            }
            SetKharDunCavernBFloorFill(true);
            LiftKharDunCavernBWalls();
            // DS-228: substituido pelo global _DS228CaveBCrystalBlue no shader (a instancia tirava o lilas e o shader nao reconhecia o 639).
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(Mathf.Max(RenderSettings.ambientSkyColor.r, new Color(0.26f, 0.24f, 0.22f).r), Mathf.Max(RenderSettings.ambientSkyColor.g, new Color(0.26f, 0.24f, 0.22f).g), Mathf.Max(RenderSettings.ambientSkyColor.b, new Color(0.26f, 0.24f, 0.22f).b), 1f);
            RenderSettings.ambientEquatorColor = new Color(Mathf.Max(RenderSettings.ambientEquatorColor.r, new Color(0.21f, 0.19f, 0.17f).r), Mathf.Max(RenderSettings.ambientEquatorColor.g, new Color(0.21f, 0.19f, 0.17f).g), Mathf.Max(RenderSettings.ambientEquatorColor.b, new Color(0.21f, 0.19f, 0.17f).b), 1f);
            RenderSettings.ambientGroundColor = new Color(Mathf.Max(RenderSettings.ambientGroundColor.r, new Color(0.14f, 0.13f, 0.115f).r), Mathf.Max(RenderSettings.ambientGroundColor.g, new Color(0.14f, 0.13f, 0.115f).g), Mathf.Max(RenderSettings.ambientGroundColor.b, new Color(0.14f, 0.13f, 0.115f).b), 1f);
        }

        public struct PropPlacement
        {
            public string ResourcePath;
            public Vector3 Position;
            public float Yaw;
            public float TargetHeight;

            public PropPlacement(string resourcePath, Vector3 position, float yaw, float targetHeight)
            {
                ResourcePath = resourcePath;
                Position = position;
                Yaw = yaw;
                TargetHeight = targetHeight;
            }
        }

        /// <summary>
        /// Instancia props 3D decorativos (sem collider, para nunca bloquear navegação/combate)
        /// usando modelos 3D existentes em Resources/, normalizados pela altura desejada e apoiados no chão.
        /// </summary>
        public static void PlaceDecorativeProps(Transform parent, string groupName, PropPlacement[] placements, string biomeTag)
        {
            if (parent == null || placements == null || placements.Length == 0) return;
            var group = new GameObject(groupName);
            group.transform.SetParent(parent, false);

            for (int i = 0; i < placements.Length; i++)
            {
                var p = placements[i];
                if (string.IsNullOrEmpty(p.ResourcePath)) continue;
                if (!_prefabCache.TryGetValue(p.ResourcePath, out var prefab) || prefab == null)
                {
                    prefab = Resources.Load<GameObject>(p.ResourcePath);
                    _prefabCache[p.ResourcePath] = prefab;
                }
                if (prefab == null) continue;

                var inst = Object.Instantiate(prefab, group.transform);
                inst.name = $"{groupName}_{i:00}_{prefab.name}";
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, p.Yaw, 0f);
                inst.transform.localScale = Vector3.one;

                // Remove colliders para nunca travar o jogador nem colisões de combate
                foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                {
                    if (Application.isPlaying) Object.Destroy(col);
                    else Object.DestroyImmediate(col);
                }

                PlanetDiscover.Presentation.Environment.PlanetaryDriveKitDresserBase.EnsureEnvironmentKitMaterialsHaveTextures(inst, p.ResourcePath);

                // Normaliza altura e apoia exatamente no Y desejado
                var rends = inst.GetComponentsInChildren<Renderer>(true);
                if (rends.Length > 0)
                {
                    Bounds b = rends[0].bounds;
                    for (int r = 1; r < rends.Length; r++) b.Encapsulate(rends[r].bounds);
                    float h = Mathf.Max(0.1f, b.size.y);
                    float s = Mathf.Clamp(p.TargetHeight / h, 0.08f, 12f);
                    inst.transform.localScale = Vector3.one * s;
                    float groundedY = p.Position.y - b.min.y * s;
                    inst.transform.position = new Vector3(p.Position.x, groundedY, p.Position.z);
                }
                else
                {
                    inst.transform.position = p.Position;
                }

                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, biomeTag);
            }
        }
    }
}
