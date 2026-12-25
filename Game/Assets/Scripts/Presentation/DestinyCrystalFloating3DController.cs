using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador 3D oficial dos 7 Cristais do Destino (altares de capítulo, vitrine de inspeção
    /// e órbita visual ao redor da Espada do Destino):
    /// - Carrega o FBX real em Resources/Models/Crystals/cristal_destino_01..07;
    /// - Aplica Albedo + Normal PBR 2K calibrados (01, 03, 04, 05, 06) ou preserva slots multi-material
    ///   metálicos/gemas (02 Chama Solar & 07 Polaridade) sem lavar os detalhes da malha;
    /// - Levitação suave, rotação harmônica, Point Light sem sombra (zero custo de shadow-atlas) e motes suaves.
    /// </summary>
    public sealed class DestinyCrystalFloating3DController : MonoBehaviour
    {
        public int FragmentNumber { get; private set; } = 1;
        public DestinyCrystalDefinition Definition { get; private set; }
        public GameObject ModelInstance { get; private set; }
        public Light GlowLight { get; private set; }

        [SerializeField] private float _spinDegreesPerSecond = 34f;
        [SerializeField] private float _bobAmplitude = 0.14f;
        [SerializeField] private float _bobSpeed = 1.95f;
        [SerializeField] private float _tiltAmplitudeDegrees = 4.5f;

        private Vector3 _baseLocalPosition;
        private float _phaseOffset;
        private bool _orbitMode;
        private float _orbitRadius;
        private float _orbitHeight;
        private float _orbitSpeedRadians;
        private float _orbitBaseAngle;

        private static Texture2D _softMoteTex;

        public void Initialize(
            DestinyCrystalDefinition def,
            float uniformScale = 1.0f,
            bool addShadowlessLight = true,
            bool addAuraMotes = true,
            float lightIntensity = 5.5f,
            float lightRange = 14f)
        {
            if (def == null)
                def = DestinyCrystalCatalog.GetByNumber(1);

            Definition = def;
            FragmentNumber = def.FragmentNumber;
            _baseLocalPosition = transform.localPosition;
            _phaseOffset = def.FragmentNumber * 0.91f;

            // Limpa instâncias anteriores caso reinicializado
            if (ModelInstance != null)
            {
                if (Application.isPlaying) Destroy(ModelInstance);
                else DestroyImmediate(ModelInstance);
                ModelInstance = null;
            }

            var prefab = Resources.Load<GameObject>(def.ModelResourcePath);
            if (prefab == null && !string.IsNullOrEmpty(def.FallbackKharDunModelPath))
                prefab = Resources.Load<GameObject>(def.FallbackKharDunModelPath);

            if (prefab != null)
            {
                ModelInstance = Instantiate(prefab, transform, false);
                ModelInstance.name = $"Mesh_{def.CrystalId}";
                ModelInstance.transform.localPosition = Vector3.zero;
                ModelInstance.transform.localRotation = Quaternion.identity;
                ModelInstance.transform.localScale = Vector3.one * Mathf.Max(0.05f, uniformScale);
                StripColliders(ModelInstance);
                ApplyCalibratedCrystalMaterials(ModelInstance, def);
            }
            else
            {
                // Fallback de segurança caso ainda não tenha sido importado
                var fallback = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fallback.name = $"Fallback_{def.CrystalId}";
                fallback.transform.SetParent(transform, false);
                fallback.transform.localRotation = Quaternion.Euler(45f, 35f, 45f);
                fallback.transform.localScale = new Vector3(0.45f, 0.95f, 0.45f) * Mathf.Max(0.05f, uniformScale);
                StripColliders(fallback);
                ModelInstance = fallback;
            }

            Color glowColor = new Color(def.GlowR, def.GlowG, def.GlowB, 1f);

            if (addShadowlessLight)
            {
                if (GlowLight == null)
                {
                    var lightGo = new GameObject($"CrystalLight_{def.FragmentNumber:00}");
                    lightGo.transform.SetParent(transform, false);
                    lightGo.transform.localPosition = new Vector3(0f, 0.72f * uniformScale, 0f);
                    GlowLight = lightGo.AddComponent<Light>();
                }
                GlowLight.type = LightType.Point;
                GlowLight.shadows = LightShadows.None;
                GlowLight.color = glowColor;
                GlowLight.intensity = lightIntensity;
                GlowLight.range = lightRange;
            }

            if (addAuraMotes)
            {
                AttachSoftMotes(transform, glowColor, uniformScale);
                var mistPal = PlanetDiscover.Core.World.EtherealAssetMistRules.CreateHarmonizedPalette(
                    def.GlowR, def.GlowG, def.GlowB,
                    PlanetDiscover.Core.World.EtherealMistTheme.CrystalDestiny,
                    $"Névoa Cristal #{def.FragmentNumber:00}");
                _etherealMist = PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.AttachCustom(
                    gameObject, mistPal, Mathf.Clamp(uniformScale * 0.92f, 0.65f, 1.50f), initialIntensity01: 0.95f);
            }
        }

        private PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController _etherealMist;

        public void ConfigureOrbitMode(float radius, float heightOffset, float baseAngleRadians, float orbitSpeedRadians = 0.85f)
        {
            _orbitMode = true;
            _etherealMist?.SetIntensity(0f);
            _orbitRadius = Mathf.Max(0.15f, radius);
            _orbitHeight = heightOffset;
            _orbitBaseAngle = baseAngleRadians;
            _orbitSpeedRadians = orbitSpeedRadians;
            UpdateOrbitPosition(0f);
        }

        private void Update()
        {
            float t = Time.time + _phaseOffset;

            if (_orbitMode)
            {
                UpdateOrbitPosition(t);
            }
            else
            {
                float bob = Mathf.Sin(t * _bobSpeed) * _bobAmplitude;
                transform.localPosition = _baseLocalPosition + new Vector3(0f, bob, 0f);
            }

            if (ModelInstance != null)
            {
                float yaw = (Time.time * _spinDegreesPerSecond + _phaseOffset * 40f) % 360f;
                float tiltX = Mathf.Sin(t * 1.15f) * _tiltAmplitudeDegrees;
                float tiltZ = Mathf.Cos(t * 0.92f) * (_tiltAmplitudeDegrees * 0.65f);
                ModelInstance.transform.localRotation = Quaternion.Euler(tiltX, yaw, tiltZ);
            }
        }

        private void UpdateOrbitPosition(float timeSec)
        {
            float angle = _orbitBaseAngle + timeSec * _orbitSpeedRadians;
            float bob = Mathf.Sin(timeSec * (_bobSpeed * 1.15f)) * (_bobAmplitude * 0.45f);
            transform.localPosition = new Vector3(
                Mathf.Cos(angle) * _orbitRadius,
                _orbitHeight + bob,
                Mathf.Sin(angle) * _orbitRadius);
        }

        public static DestinyCrystalFloating3DController SpawnCrystalOnAltar(
            int fragmentNumber,
            Transform parent,
            Vector3 localPosition,
            float uniformScale = 1.0f,
            bool addShadowlessLight = true,
            bool addAuraMotes = true)
        {
            var def = DestinyCrystalCatalog.GetByNumber(fragmentNumber) ?? DestinyCrystalCatalog.GetByNumber(1);
            var root = new GameObject($"DestinyCrystal_{def.FragmentNumber:00}_{def.CrystalId}");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPosition;
            root.transform.localRotation = Quaternion.identity;

            var ctrl = root.AddComponent<DestinyCrystalFloating3DController>();
            ctrl.Initialize(def, uniformScale, addShadowlessLight, addAuraMotes);
            return ctrl;
        }

        /// <summary>
        /// Spawna em órbita harmônica os Cristais do Destino já coletados (0..7) ao redor
        /// da Espada do Destino ou do pedestal de vitrine da Nave-Mãe.
        /// </summary>
        public static List<DestinyCrystalFloating3DController> SpawnCollectedSwordOrbitRing(
            Transform anchor,
            int collectedCount,
            float orbitRadius = 0.68f,
            float crystalScale = 0.24f,
            float heightOffset = 0.55f)
        {
            var spawned = new List<DestinyCrystalFloating3DController>();
            if (anchor == null) return spawned;

            int count = Mathf.Clamp(collectedCount, 0, DestinyCrystalCatalog.TotalCrystals);
            if (count <= 0) return spawned;

            for (int i = 0; i < count; i++)
            {
                float angle = (Mathf.PI * 2f * i) / count;
                var ctrl = SpawnCrystalOnAltar(
                    fragmentNumber: i + 1,
                    parent: anchor,
                    localPosition: Vector3.zero,
                    uniformScale: crystalScale,
                    addShadowlessLight: false,
                    addAuraMotes: false);
                ctrl.ConfigureOrbitMode(orbitRadius, heightOffset, angle, 0.90f);
                spawned.Add(ctrl);
            }
            return spawned;
        }

        public static void ApplyCalibratedCrystalMaterials(GameObject root, DestinyCrystalDefinition def)
        {
            if (root == null || def == null) return;

            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return;

            Color glow = new Color(def.GlowR, def.GlowG, def.GlowB, 1f);

            if (def.UsesMultiMaterialPbr)
            {
                // Preserva 100% os múltiplos slots PBR do FBX (ouro metálico, rubi flamejante, eclipse)
                for (int r = 0; r < renderers.Length; r++)
                {
                    var mats = renderers[r].sharedMaterials;
                    if (mats == null || mats.Length == 0) continue;
                    var clones = new Material[mats.Length];
                    for (int m = 0; m < mats.Length; m++)
                    {
                        if (mats[m] == null) continue;
                        var mat = new Material(mats[m]);
                        if (mat.HasProperty("_Smoothness"))
                            mat.SetFloat("_Smoothness", Mathf.Max(mat.GetFloat("_Smoothness"), 0.72f));
                        if (mat.HasProperty("_EmissionColor"))
                        {
                            mat.EnableKeyword("_EMISSION");
                            Color existing = mat.GetColor("_EmissionColor");
                            if (existing.maxColorComponent < 0.08f)
                                mat.SetColor("_EmissionColor", EnchantedLookRules.MagicEmission(glow * (def.EmissionStrength * 0.35f)));
                        }
                        clones[m] = mat;
                    }
                    renderers[r].sharedMaterials = clones;
                    renderers[r].shadowCastingMode = ShadowCastingMode.On;
                    renderers[r].receiveShadows = true;
                }
                return;
            }

            // Cristais texturizados 2K (01, 03, 04, 05, 06): vincula Albedo + Normal PBR dedicados
            var albedo = !string.IsNullOrEmpty(def.AlbedoTextureResourcePath)
                ? Resources.Load<Texture2D>(def.AlbedoTextureResourcePath)
                : null;
            var normal = !string.IsNullOrEmpty(def.NormalTextureResourcePath)
                ? Resources.Load<Texture2D>(def.NormalTextureResourcePath)
                : null;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) return;

            var crystalMat = new Material(shader)
            {
                name = $"Mat_{def.CrystalId}_PBR"
            };
            if (albedo != null)
            {
                if (crystalMat.HasProperty("_BaseMap")) crystalMat.SetTexture("_BaseMap", albedo);
                crystalMat.mainTexture = albedo;
            }
            if (normal != null && crystalMat.HasProperty("_BumpMap"))
            {
                crystalMat.SetTexture("_BumpMap", normal);
                if (crystalMat.HasProperty("_BumpScale")) crystalMat.SetFloat("_BumpScale", 1.15f);
                crystalMat.EnableKeyword("_NORMALMAP");
            }
            if (crystalMat.HasProperty("_BaseColor")) crystalMat.SetColor("_BaseColor", Color.white);
            if (crystalMat.HasProperty("_Metallic")) crystalMat.SetFloat("_Metallic", 0.28f);
            if (crystalMat.HasProperty("_Smoothness")) crystalMat.SetFloat("_Smoothness", 0.78f);
            if (crystalMat.HasProperty("_EmissionColor"))
            {
                crystalMat.EnableKeyword("_EMISSION");
                if (albedo != null && crystalMat.HasProperty("_EmissionMap"))
                    crystalMat.SetTexture("_EmissionMap", albedo);
                crystalMat.SetColor("_EmissionColor", EnchantedLookRules.MagicEmission(glow * (def.EmissionStrength * 0.55f)));
            }

            for (int r = 0; r < renderers.Length; r++)
            {
                renderers[r].sharedMaterial = crystalMat;
                renderers[r].shadowCastingMode = ShadowCastingMode.On;
                renderers[r].receiveShadows = true;
            }
        }

        private static void StripColliders(GameObject root)
        {
            var cols = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (Application.isPlaying) Destroy(cols[i]);
                else DestroyImmediate(cols[i]);
            }
        }

        private static void AttachSoftMotes(Transform parent, Color glowColor, float scale)
        {
            var psGo = new GameObject("CrystalAuraMotes");
            psGo.transform.SetParent(parent, false);
            psGo.transform.localPosition = new Vector3(0f, 0.70f * scale, 0f);

            var ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f * scale, 0.35f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f * scale, 0.11f * scale);
            main.startColor = new ParticleSystem.MinMaxGradient(glowColor, Color.white);
            main.maxParticles = 24;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var emission = ps.emission;
            emission.rateOverTime = 7f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.42f * scale;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(glowColor, 0f), new GradientColorKey(Color.white, 0.5f), new GradientColorKey(glowColor, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = grad;

            var psr = psGo.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                            ?? Shader.Find("Particles/Standard Unlit")
                            ?? Shader.Find("Sprites/Default");
                if (sh != null)
                {
                    var mat = new Material(sh);
                    var tex = GetOrCreateSoftMoteTexture();
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                    mat.mainTexture = tex;
                    if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                    if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
                    if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                    if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.One);
                    if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
                    if (mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)CullMode.Off);
                    mat.SetOverrideTag("RenderType", "Transparent");
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.EnableKeyword("_BLENDMODE_ADD");
                    mat.renderQueue = (int)RenderQueue.Transparent;
                    psr.sharedMaterial = mat;
                }
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }
        }

        private static Texture2D GetOrCreateSoftMoteTexture()
        {
            if (_softMoteTex != null) return _softMoteTex;
            const int sz = 32;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * a;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            _softMoteTex = tex;
            return tex;
        }
    }
}
