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
        AureaNexo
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
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                  ?? Shader.Find("Particles/Standard Unlit")
                  ?? Shader.Find("Universal Render Pipeline/Unlit");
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
            var sh = Shader.Find("Universal Render Pipeline/Lit")
                  ?? Shader.Find("Universal Render Pipeline/Unlit");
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

            var tm = prof.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.Neutral);

            var qp = GameSettingsManager.ActiveQualityProfile;
            var bl = prof.Add<Bloom>(true);
            bl.threshold.Override(1.14f);
            bl.intensity.Override(0.24f * GameSettingsManager.BloomIntensityScale);
            bl.scatter.Override(0.50f);
            bl.highQualityFiltering.Override(qp.HighQualityBloom);
            bl.maxIterations.Override(qp.BloomMaxIterations);

            var ca = prof.Add<ColorAdjustments>(true);
            var st = prof.Add<SplitToning>(true);
            var vig = prof.Add<Vignette>(true);
            vig.smoothness.Override(0.42f);

            switch (preset)
            {
                case BiomePostPreset.SelvaVyr:
                    ca.postExposure.Override(0.40f);
                    ca.contrast.Override(0f);
                    ca.saturation.Override(0f);
                    st.shadows.Override(EnchantedLookRules.SplitTone(new Color(0.32f, 0.48f, 0.44f, 1f)));
                    st.highlights.Override(EnchantedLookRules.SplitTone(new Color(1.00f, 0.98f, 0.88f, 1f)));
                    st.balance.Override(0f);
                    vig.active = false;
                    vig.color.Override(new Color(0.05f, 0.10f, 0.09f, 1f));
                    vig.intensity.Override(0f);
                    break;

                case BiomePostPreset.FerrumIX:
                    ca.postExposure.Override(0.42f);
                    ca.contrast.Override(2f);
                    ca.saturation.Override(4f);
                    st.shadows.Override(EnchantedLookRules.SplitTone(new Color(0.34f, 0.34f, 0.40f, 1f)));
                    st.highlights.Override(EnchantedLookRules.SplitTone(new Color(1.00f, 0.88f, 0.72f, 1f)));
                    st.balance.Override(4f);
                    vig.color.Override(new Color(0.08f, 0.05f, 0.04f, 1f));
                    vig.intensity.Override(0.09f);
                    break;

                case BiomePostPreset.NoZero:
                    ca.postExposure.Override(0.22f);
                    ca.contrast.Override(2f);
                    ca.saturation.Override(4f);
                    st.shadows.Override(EnchantedLookRules.SplitTone(new Color(0.30f, 0.34f, 0.48f, 1f)));
                    st.highlights.Override(EnchantedLookRules.SplitTone(new Color(0.90f, 0.96f, 1.00f, 1f)));
                    st.balance.Override(-2f);
                    vig.color.Override(new Color(0.05f, 0.05f, 0.12f, 1f));
                    vig.intensity.Override(0.09f);
                    break;

                case BiomePostPreset.MiragemDeVidro:
                    ca.postExposure.Override(0.08f);
                    ca.contrast.Override(4f);
                    ca.saturation.Override(4f);
                    st.shadows.Override(EnchantedLookRules.SplitTone(new Color(0.30f, 0.44f, 0.50f, 1f)));
                    st.highlights.Override(EnchantedLookRules.SplitTone(new Color(1.00f, 0.97f, 0.90f, 1f)));
                    st.balance.Override(-2f);
                    vig.color.Override(new Color(0.05f, 0.10f, 0.13f, 1f));
                    vig.intensity.Override(0.08f);
                    break;

                case BiomePostPreset.MotherShip:
                    vol.priority = 25f;
                    ca.postExposure.Override(0.52f);
                    ca.contrast.Override(0f);
                    ca.saturation.Override(2f);
                    bl.intensity.Override(0.18f * GameSettingsManager.BloomIntensityScale);
                    st.active = false;
                    vig.active = false;
                    vig.intensity.Override(0f);
                    break;

                case BiomePostPreset.Hangar:
                    ca.postExposure.Override(0.34f);
                    ca.contrast.Override(12f);
                    ca.saturation.Override(10f);
                    bl.intensity.Override(0.34f * GameSettingsManager.BloomIntensityScale);
                    st.shadows.Override(EnchantedLookRules.SplitTone(new Color(0.30f, 0.36f, 0.46f, 1f)));
                    st.highlights.Override(EnchantedLookRules.SplitTone(new Color(1.00f, 0.90f, 0.74f, 1f)));
                    st.balance.Override(4f);
                    vig.color.Override(new Color(0.04f, 0.05f, 0.09f, 1f));
                    vig.intensity.Override(0.11f);
                    break;

                case BiomePostPreset.AureaNexo:
                    ca.postExposure.Override(0.18f);
                    ca.contrast.Override(2f);
                    ca.saturation.Override(5f);
                    bl.intensity.Override(0.25f * GameSettingsManager.BloomIntensityScale);
                    st.shadows.Override(EnchantedLookRules.SplitTone(new Color(0.28f, 0.36f, 0.50f, 1f)));
                    st.highlights.Override(EnchantedLookRules.SplitTone(new Color(1.00f, 0.95f, 0.84f, 1f)));
                    st.balance.Override(0f);
                    vig.color.Override(new Color(0.04f, 0.06f, 0.11f, 1f));
                    vig.intensity.Override(0.08f);
                    break;
            }

            vol.sharedProfile = prof;
            return vol;
        }

        /// <summary>
        /// MotherShip: o Harmonize reaplica ACES e zera a exposicao do volume do bioma (ACES escurece piso e sombras).
        /// Reaplica depois dele: sem tonemapping (como o perfil global), exposicao de clareamento e contraste neutro.
        /// </summary>
        public static void ReassertMotherShipPost()
        {
            var go = GameObject.Find("MotherShip_BiomePostVolume");
            if (go == null) return;
            var vol = go.GetComponent<Volume>();
            var prof = vol != null ? (vol.HasInstantiatedProfile() ? vol.profile : vol.sharedProfile) : null;
            if (prof == null) return;
            if (prof.TryGet<Tonemapping>(out var tm)) { tm.active = false; tm.mode.Override(TonemappingMode.None); }
            if (prof.TryGet<ColorAdjustments>(out var ca)) { ca.active = true; ca.postExposure.Override(0.45f); ca.contrast.Override(0f); ca.saturation.Override(0f); ca.colorFilter.Override(Color.white); }
            if (prof.TryGet<SplitToning>(out var st)) st.active = false;
            if (prof.TryGet<Vignette>(out var vig)) { vig.active = false; vig.intensity.Override(0f); }
        }

        /// <summary>KharDun cenario B: caverna um pouco mais legivel (exposicao +0,30, vinheta menor), sem mexer na cor dos cristais.</summary>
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
                for (int i = 0; i < mats.Length; i++)
                {
                    var mm = mats[i];
                    if (mm == null || !mm.name.Contains("cave_wall_straight_01_Cave")) continue;
                    var inst = rr.materials[i];
                    inst.EnableKeyword("_EMISSION");
                    inst.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    inst.SetColor("_EmissionColor", CavernBWallEmission);
                }
            }
        }

        // DS-228: no estado estavel (a partir do 2o quadro) o aglomerado grande da caverna B usa Mat_LS_Crystal_639
        // (nucleo lilas) e aparece rosa-claro; nos quadros anteriores aprovados ele aparece azul vivo.
        // So na caverna B: copia em instancia as cores do cristal azul 389, sem alterar o asset nem outras cenas.
        private static void LiftKharDunCavernBCrystals()
        {
            var done = new System.Collections.Generic.HashSet<Material>();
            foreach (var rr in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var mats = rr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var mm = mats[i];
                    if (mm == null || !mm.name.Contains("Mat_LS_Crystal_639")) continue;
                    var inst = rr.materials[i];
                    if (!done.Add(inst)) continue;
                    if (inst.HasProperty("_BaseColor")) inst.SetColor("_BaseColor", new Color(0.05f, 0.113f, 0.13f, 1f));
                    if (inst.HasProperty("_DeepColor")) inst.SetColor("_DeepColor", new Color(0.0125f, 0.03f, 0.052f, 1f));
                    if (inst.HasProperty("_CoreColor")) inst.SetColor("_CoreColor", new Color(0.616f, 1.2656f, 1.4f, 1.4f));
                    if (inst.HasProperty("_RimColor")) inst.SetColor("_RimColor", new Color(0.984f, 1.4944f, 1.6f, 1.6f));
                    if (inst.HasProperty("_EmissionStrength")) inst.SetFloat("_EmissionStrength", 0.25f);
                }
            }
        }

        public static void LiftKharDunCavernBPost()
        {
            foreach (var v in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var vp = v.HasInstantiatedProfile() ? v.profile : v.sharedProfile;
                if (vp == null) continue;
                if (vp.TryGet<ColorAdjustments>(out var bca)) bca.postExposure.Override(bca.postExposure.value + 0.10f);
                if (vp.TryGet<Vignette>(out var bvig)) bvig.intensity.Override(Mathf.Min(bvig.intensity.value, 0.16f));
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
