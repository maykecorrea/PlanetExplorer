using UnityEngine;
using UnityEngine.Rendering;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Planetas do Voo Espacial com visual AAA limpo:
    /// - superfície = esfera UV lisa (os FBX legados planet_N e vários planet_cosmos_* são malhas irregulares/fragmentadas,
    ///   com silhueta amassada; Terra Nova usa o legado planet_1);
    /// - material PD_RealisticPlanet (mapeamento esférico em espaço de objeto, dia/noite, terminador);
    /// - camada de nuvens separada logo acima da superfície, transparente com alfa correto;
    /// - halo atmosférico (PD_PlanetAtmosphere) numa casca um pouco maior, só no limbo.
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        public const float PlanetCloudLayerScale = 1.018f;
        public const float PlanetAtmosphereLayerScale = 1.045f;
        public const int PlanetSphereLonSegments = 96;
        public const int PlanetSphereLatSegments = 64;
        private const string PlanetAxialTiltRootName = "PlanetAxialTiltRoot";

        private struct PlanetCloudLayerEntry
        {
            public Transform Layer;
            public string BodyId;
            public float SurfaceSpinDegPerSec;
            public float CloudSpinDegPerSec;
        }

        private struct PlanetShaderSyncEntry
        {
            public Transform Pivot;
            public Transform TiltRoot;
            public Material SurfaceMat;
            public Material CloudMat;
            public Material AtmoMat;
            public Material RingMat;
            public float SurfaceRadius;
            public float AtmosphereRadius;
            public float RingInnerRadius;
            public float RingOuterRadius;
            public bool HasRing;
        }

        private enum PlanetCloudBiomeKind
        {
            Terran,
            GasGiant,
            IceWorld,
            Volcanic,
            Desert
        }

        private struct PlanetCloudBiomeTuning
        {
            public PlanetCloudBiomeKind Kind;
            public Vector2 Tiling;
            public float BumpStrength;
            public float SelfShadowStrength;
            public float SilverLiningStrength;
            public float AnisotropyG;
            public float YawOffsetDeg;
        }

        private Shader _cloudLayerShader;
        private Shader _planetaryRingShader;
        private readonly System.Collections.Generic.List<PlanetCloudLayerEntry> _planetCloudLayers = new System.Collections.Generic.List<PlanetCloudLayerEntry>();
        private readonly System.Collections.Generic.List<PlanetShaderSyncEntry> _planetShaderSyncEntries = new System.Collections.Generic.List<PlanetShaderSyncEntry>();
        private static readonly System.Collections.Generic.Dictionary<PlanetCloudBiomeKind, Texture2D> _cachedBiomeCloudTextures =
            new System.Collections.Generic.Dictionary<PlanetCloudBiomeKind, Texture2D>();

        private static readonly int PropSunDir = Shader.PropertyToID("_SunDir");
        private static readonly int PropSunWorldPos = Shader.PropertyToID("_SunWorldPos");
        private static readonly int PropPlanetCenter = Shader.PropertyToID("_PlanetCenter");
        private static readonly int PropPlanetRadius = Shader.PropertyToID("_PlanetRadius");
        private static readonly int PropAtmosphereRadius = Shader.PropertyToID("_AtmosphereRadius");
        private static readonly int PropRingNormal = Shader.PropertyToID("_RingNormal");
        private static readonly int PropRingInnerRadius = Shader.PropertyToID("_RingInnerRadius");
        private static readonly int PropRingOuterRadius = Shader.PropertyToID("_RingOuterRadius");
        private static readonly int PropRingShadowStrength = Shader.PropertyToID("_RingShadowStrength");

        private void ClearPlanetCloudLayers()
        {
            _planetCloudLayers.Clear();
            _planetShaderSyncEntries.Clear();
        }

        private static Transform GetOrCreatePlanetAxialTiltRoot(Transform pivot, CelestialBodyPhysicsState body)
        {
            if (pivot == null) return null;
            Transform tiltRoot = pivot.Find(PlanetAxialTiltRootName);
            if (tiltRoot == null)
            {
                var go = new GameObject(PlanetAxialTiltRootName);
                tiltRoot = go.transform;
                tiltRoot.SetParent(pivot, false);
                go.layer = pivot.gameObject.layer;
            }

            float axialTiltDeg = body != null ? body.AxialTiltDeg : 0f;
            tiltRoot.localPosition = Vector3.zero;
            tiltRoot.localRotation = Quaternion.Euler(0f, 0f, -axialTiltDeg);
            tiltRoot.localScale = Vector3.one;
            return tiltRoot;
        }

        private void RegisterPlanetCloudLayer(Transform layer, CelestialBodyPhysicsState body)
        {
            if (layer == null) return;
            string bodyId = body != null ? body.BodyId : string.Empty;
            for (int i = _planetCloudLayers.Count - 1; i >= 0; i--)
            {
                var existing = _planetCloudLayers[i];
                if (existing.Layer == null ||
                    (!string.IsNullOrEmpty(bodyId) && string.Equals(existing.BodyId, bodyId, System.StringComparison.OrdinalIgnoreCase)))
                {
                    _planetCloudLayers.RemoveAt(i);
                }
            }

            float surfaceSpin = body != null ? body.SpinDegPerSec : PlanetOrbitalPhysicsCatalog.EarthReferenceVisualSpinDegPerSec;
            float cloudSpin;
            if (body != null)
            {
                float mult = Mathf.Max(1.05f, body.CloudDifferentialMultiplier > 0f ? body.CloudDifferentialMultiplier : 1.22f);
                cloudSpin = Mathf.Abs(body.CloudSpinDegPerSec) > 0.0001f
                    ? body.CloudSpinDegPerSec
                    : PlanetOrbitalPhysicsCatalog.ComputeCloudSpinDegPerSec(surfaceSpin, mult);
                if (Mathf.Abs(surfaceSpin) > 0.0001f &&
                    (Mathf.Sign(cloudSpin) != Mathf.Sign(surfaceSpin) || Mathf.Abs(cloudSpin) <= Mathf.Abs(surfaceSpin)))
                {
                    cloudSpin = PlanetOrbitalPhysicsCatalog.ComputeCloudSpinDegPerSec(surfaceSpin, mult);
                }
            }
            else
            {
                cloudSpin = PlanetOrbitalPhysicsCatalog.ComputeCloudSpinDegPerSec(surfaceSpin, 1.22f);
            }

            _planetCloudLayers.Add(new PlanetCloudLayerEntry
            {
                Layer = layer,
                BodyId = bodyId,
                SurfaceSpinDegPerSec = surfaceSpin,
                CloudSpinDegPerSec = cloudSpin
            });
        }

        private struct SpacePlanetVisualProfile
        {
            public Color AtmosphereColor;
            public float AtmospherePower;
            public float AtmosphereIntensity;
            public Color CloudTint;
            public float CloudLayerOpacity;
            public float SurfaceCloudShadowOpacity;
            public float CloudSpeed;
            public Color EmissionTint;
            public float EmissionStrength;
            public float NightOnlyEmission;
            public float SmoothnessScale;
            public float Metallic;
            public float BumpScale;
            public float Saturation;
            public float Contrast;
        }

        private static SpacePlanetVisualProfile GetSpacePlanetVisualProfile(int idx, CelestialGravityClass gravityClass)
        {
            // Planetas 1..11: espelham exatamente a identidade oficial de StarMapRenderer.GetOfficialPlanetLook
            if (idx >= 1 && idx <= 11)
            {
                var look = StarMapRenderer.GetOfficialPlanetLook(idx);
                return new SpacePlanetVisualProfile
                {
                    AtmosphereColor = look.AtmosphereColor,
                    AtmospherePower = look.AtmospherePower,
                    AtmosphereIntensity = Mathf.Clamp(look.AtmosphereIntensity * 0.68f, 0.45f, 1.15f),
                    CloudTint = look.CloudTint,
                    CloudLayerOpacity = Mathf.Clamp(look.CloudOpacity * 1.15f, 0.14f, 0.78f),
                    SurfaceCloudShadowOpacity = Mathf.Clamp(look.CloudOpacity * 0.20f, 0.04f, 0.14f),
                    CloudSpeed = look.CloudSpeed,
                    EmissionTint = look.EmissionTint,
                    EmissionStrength = look.EmissionStrength,
                    NightOnlyEmission = look.NightOnlyEmission,
                    SmoothnessScale = look.SmoothnessScale,
                    Metallic = look.Metallic,
                    BumpScale = Mathf.Clamp(look.BumpScale * 0.92f, 0.95f, 1.65f),
                    Saturation = look.Saturation,
                    Contrast = look.Contrast
                };
            }

            // Planetas 12..26 (Cosmos Extra): perfis orbitais AAA sob medida para cada um dos 15 mundos
            switch (idx)
            {
                case 12: // Vespera Prime (Terrestrial outonal dourado + mares índigo)
                    return MakeProfile(new Color(0.32f, 0.76f, 1.00f, 1f), 3.1f, 0.85f, new Color(0.98f, 0.96f, 0.92f, 1f), 0.62f, 0.014f, new Color(1.00f, 0.78f, 0.38f, 1f), 1.45f, 1.0f, 0.96f, 0.04f, 1.35f, 1.10f, 1.08f);
                case 13: // Kaelor Abissal (Gigante de Gelo cobalto-safira)
                    return MakeProfile(new Color(0.24f, 0.64f, 1.00f, 1f), 2.9f, 0.95f, new Color(0.76f, 0.90f, 1.00f, 1f), 0.24f, 0.018f, new Color(0.32f, 0.88f, 1.00f, 1f), 0.95f, 0.85f, 0.55f, 0.02f, 0.75f, 1.14f, 1.10f);
                case 14: // Orbe de Obsidiana (Super-Terra vulcânica vidro negro + fissuras rubi)
                    return MakeProfile(new Color(0.95f, 0.26f, 0.18f, 1f), 3.0f, 0.88f, new Color(0.42f, 0.30f, 0.30f, 1f), 0.22f, 0.015f, new Color(1.00f, 0.28f, 0.16f, 1f), 2.05f, 0.05f, 0.82f, 0.16f, 1.55f, 1.10f, 1.15f);
                case 15: // Zefíria IV (Super-Terra estepes jade, cânions terracota e mares turquesa)
                    return MakeProfile(new Color(0.38f, 0.86f, 0.94f, 1f), 3.2f, 0.82f, new Color(0.96f, 0.98f, 0.94f, 1f), 0.48f, 0.013f, new Color(1.00f, 0.84f, 0.48f, 1f), 1.25f, 1.0f, 0.88f, 0.04f, 1.40f, 1.10f, 1.08f);
                case 16: // Cinturão de Ágata (Planeta anão rochoso com estratos minerais ágata)
                    return MakeProfile(new Color(0.76f, 0.82f, 0.72f, 1f), 3.8f, 0.48f, new Color(0.88f, 0.86f, 0.80f, 1f), 0.10f, 0.008f, new Color(0.38f, 0.94f, 0.82f, 1f), 0.95f, 0.55f, 0.62f, 0.12f, 1.60f, 1.12f, 1.12f);
                case 17: // Nébula Draconis (Gigante Gasoso carmesim/bronze/âmbar)
                    return MakeProfile(new Color(1.00f, 0.44f, 0.18f, 1f), 2.8f, 0.95f, new Color(0.98f, 0.76f, 0.56f, 1f), 0.20f, 0.020f, new Color(1.00f, 0.62f, 0.24f, 1f), 1.10f, 0.80f, 0.52f, 0.02f, 0.80f, 1.15f, 1.12f);
                case 18: // Tálassa Gelada (Mundo glacial fraturado estilo Europa com fissuras turquesa)
                    return MakeProfile(new Color(0.54f, 0.92f, 1.00f, 1f), 3.0f, 0.88f, new Color(0.90f, 0.98f, 1.00f, 1f), 0.24f, 0.011f, new Color(0.24f, 0.96f, 1.00f, 1f), 1.35f, 0.35f, 1.08f, 0.08f, 1.38f, 1.08f, 1.10f);
                case 19: // Forja de Éter (Super-Terra metálica bronze-titânio + veios ciano elétricos)
                    return MakeProfile(new Color(0.26f, 0.86f, 1.00f, 1f), 2.9f, 0.92f, new Color(0.70f, 0.86f, 0.96f, 1f), 0.22f, 0.014f, new Color(0.24f, 0.92f, 1.00f, 1f), 1.95f, 0.05f, 0.88f, 0.34f, 1.52f, 1.10f, 1.14f);
                case 20: // Santuário de Jade (Paraíso tropical esmeralda-jade e lagunas turquesa)
                    return MakeProfile(new Color(0.24f, 0.92f, 0.76f, 1f), 3.0f, 0.88f, new Color(0.94f, 1.00f, 0.98f, 1f), 0.64f, 0.016f, new Color(0.45f, 1.00f, 0.78f, 1f), 1.40f, 0.95f, 1.02f, 0.04f, 1.32f, 1.14f, 1.08f);
                case 21: // Escarpa Carmesim (Anão rochoso escarlate com cânion gigante e crateras)
                    return MakeProfile(new Color(0.92f, 0.42f, 0.30f, 1f), 3.6f, 0.56f, new Color(0.94f, 0.74f, 0.64f, 1f), 0.12f, 0.009f, new Color(1.00f, 0.58f, 0.36f, 1f), 0.85f, 0.65f, 0.52f, 0.08f, 1.62f, 1.12f, 1.12f);
                case 22: // Aurelia Nova (Gigante de Gelo champanhe/ouro-rosa/lilás)
                    return MakeProfile(new Color(1.00f, 0.82f, 0.66f, 1f), 3.0f, 0.90f, new Color(1.00f, 0.94f, 0.88f, 1f), 0.22f, 0.017f, new Color(1.00f, 0.86f, 0.64f, 1f), 0.90f, 0.85f, 0.58f, 0.04f, 0.72f, 1.08f, 1.08f);
                case 23: // Bastião de Quartzo (Super-Terra alabastro-prata e bacias ardósia)
                    return MakeProfile(new Color(0.72f, 0.88f, 1.00f, 1f), 3.3f, 0.74f, new Color(0.92f, 0.96f, 1.00f, 1f), 0.18f, 0.010f, new Color(0.68f, 0.90f, 1.00f, 1f), 1.05f, 0.55f, 0.96f, 0.18f, 1.50f, 1.06f, 1.12f);
                case 24: // Horizonte Cinza (Gigante Gasoso titânio-prata tempestuoso + raios ciano)
                    return MakeProfile(new Color(0.56f, 0.78f, 0.94f, 1f), 3.0f, 0.86f, new Color(0.84f, 0.90f, 0.96f, 1f), 0.24f, 0.019f, new Color(0.42f, 0.90f, 1.00f, 1f), 1.10f, 0.75f, 0.55f, 0.06f, 0.82f, 1.06f, 1.12f);
                case 25: // Trono das Estrelas (Gigante Gasoso índigo real, violeta e ouro líquido)
                    return MakeProfile(new Color(0.72f, 0.56f, 1.00f, 1f), 2.8f, 1.00f, new Color(0.96f, 0.88f, 1.00f, 1f), 0.20f, 0.018f, new Color(1.00f, 0.84f, 0.42f, 1f), 1.25f, 0.70f, 0.62f, 0.08f, 0.82f, 1.14f, 1.12f);
                case 26: // Júpiter Titã (Super-Gigante Gasoso Joviano 318 M⊕)
                    return MakeProfile(new Color(0.98f, 0.78f, 0.52f, 1f), 2.8f, 0.94f, new Color(1.00f, 0.95f, 0.86f, 1f), 0.18f, 0.022f, new Color(1.00f, 0.76f, 0.42f, 1f), 0.95f, 0.85f, 0.52f, 0.02f, 0.85f, 1.12f, 1.10f);
                default:
                    bool gas = gravityClass == CelestialGravityClass.GasGiant
                            || gravityClass == CelestialGravityClass.TitanicGasGiant
                            || gravityClass == CelestialGravityClass.IceGiant;
                    return MakeProfile(new Color(0.42f, 0.74f, 1.00f, 1f), 3.2f, 0.78f, Color.white, gas ? 0.22f : 0.58f, 0.014f, Color.white, 1.10f, 0.70f, 0.85f, 0.06f, 1.25f, 1.08f, 1.08f);
            }
        }

        private static SpacePlanetVisualProfile MakeProfile(
            Color atmoCol, float atmoPow, float atmoInt,
            Color cloudTint, float cloudLayerOp, float cloudSpeed,
            Color emTint, float emStr, float nightOnlyEm,
            float smoothScale, float metallic, float bumpScale, float sat, float contrast)
        {
            return new SpacePlanetVisualProfile
            {
                AtmosphereColor = atmoCol,
                AtmospherePower = atmoPow,
                AtmosphereIntensity = atmoInt,
                CloudTint = cloudTint,
                CloudLayerOpacity = cloudLayerOp,
                SurfaceCloudShadowOpacity = Mathf.Clamp(cloudLayerOp * 0.18f, 0.03f, 0.14f),
                CloudSpeed = cloudSpeed,
                EmissionTint = emTint,
                EmissionStrength = emStr,
                NightOnlyEmission = nightOnlyEm,
                SmoothnessScale = smoothScale,
                Metallic = metallic,
                BumpScale = bumpScale,
                Saturation = sat,
                Contrast = contrast
            };
        }

        /// <summary>Superfície sempre com PD_RealisticPlanet 4K (UV esférico seamless + normal 1:1 + micro-relevo orbital).</summary>
        private Material BuildSmoothPlanetSurfaceMaterial(Material sourceMat, CelestialBodyPhysicsState body, int idx, bool isCosmosGlb)
        {
            if (_realisticPlanetShader == null || !_realisticPlanetShader.isSupported)
                return sourceMat;

            Texture albedo = sourceMat != null ? (sourceMat.HasProperty("_BaseMap") ? sourceMat.GetTexture("_BaseMap") : sourceMat.mainTexture) : null;
            if (albedo == null) return sourceMat;

            var profile = GetSpacePlanetVisualProfile(idx, body.GravityClass);
            var cloudBiome = ResolvePlanetCloudBiomeTuning(idx, body.BodyId, body.GravityClass);
            Texture2D biomeCloudTex = GetBiomeCloudTexture(cloudBiome.Kind);
            float cloudSpeed = profile.CloudSpeed * (body.IsRetrograde ? -1f : 1f);
            var mat = new Material(_realisticPlanetShader) { name = $"Mat_PlanetSurface_{body.BodyId}" };
            mat.SetTexture("_BaseMap", albedo);
            if (sourceMat != null && sourceMat.HasProperty("_BumpMap"))
            {
                var n = sourceMat.GetTexture("_BumpMap");
                if (n != null) { mat.SetTexture("_BumpMap", n); mat.EnableKeyword("_NORMALMAP"); }
            }
            if (sourceMat != null && sourceMat.HasProperty("_EmissionMap"))
            {
                var e = sourceMat.GetTexture("_EmissionMap");
                if (e != null) { mat.SetTexture("_EmissionMap", e); mat.EnableKeyword("_EMISSION"); }
            }
            if (biomeCloudTex != null && mat.HasProperty("_CloudMap")) mat.SetTexture("_CloudMap", biomeCloudTex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_BumpScale", profile.BumpScale);
            mat.SetColor("_EmissionColor", profile.EmissionTint);
            mat.SetFloat("_EmissionStrength", profile.EmissionStrength);
            mat.SetFloat("_NightOnlyEmission", profile.NightOnlyEmission);
            mat.SetColor("_CloudTint", profile.CloudTint);
            mat.SetFloat("_CloudOpacity", profile.SurfaceCloudShadowOpacity);
            // PD_RealisticPlanet.shader já aplica * 0.08 em _CloudSpeed; passar o valor sem pré-escala.
            mat.SetFloat("_CloudSpeed", cloudSpeed);
            mat.SetFloat("_SmoothnessScale", profile.SmoothnessScale);
            mat.SetFloat("_Metallic", profile.Metallic);
            mat.SetFloat("_Saturation", profile.Saturation);
            mat.SetFloat("_Contrast", profile.Contrast);
            mat.SetColor("_AtmosphereColor", profile.AtmosphereColor);
            mat.SetFloat("_AtmospherePower", profile.AtmospherePower);
            mat.SetFloat("_AtmosphereIntensity", profile.AtmosphereIntensity);
            mat.SetFloat("_AmbientSpace", PlanetVisualRules.AmbientFor(body.BodyId));
            mat.SetVector(PropSunWorldPos, new Vector4(SpaceOriginOffset.x, SpaceOriginOffset.y, SpaceOriginOffset.z, 1f));
            if (mat.HasProperty(PropPlanetRadius)) mat.SetFloat(PropPlanetRadius, body.SurfaceRadius);
            _spaceWorldOwnedMats.Add(mat);
            return mat;
        }

        private void BuildPlanetCloudAndAtmosphereLayers(Transform pivot, Transform surface, CelestialBodyPhysicsState body, int idx, bool isCosmosGlb)
        {
            var profile = GetSpacePlanetVisualProfile(idx, body.GravityClass);
            var cloudBiome = ResolvePlanetCloudBiomeTuning(idx, body.BodyId, body.GravityClass);
            Texture2D biomeCloudTex = GetBiomeCloudTexture(cloudBiome.Kind);
            Transform tiltRoot = GetOrCreatePlanetAxialTiltRoot(pivot, body);
            Transform layerParent = tiltRoot != null ? tiltRoot : pivot;
            if (surface != null && surface != tiltRoot && surface != pivot && surface.parent != layerParent)
            {
                surface.SetParent(layerParent, false);
            }

            Material surfaceMat = surface != null ? surface.GetComponent<MeshRenderer>()?.sharedMaterial : null;
            Material cloudMat = null;
            Material atmoMat = null;

            float cloudShear = profile.CloudSpeed * 0.08f * (body.IsRetrograde ? -1f : 1f);
            float ambient = PlanetVisualRules.AmbientFor(body.BodyId);

            if (_cloudLayerShader == null)
                _cloudLayerShader = Resources.Load<Shader>("Shaders/Environment/PD_PlanetCloudLayer")
                                 ?? Shader.Find("PlanetDiscover/Environment/PlanetCloudLayer");

            if (_cloudLayerShader != null && biomeCloudTex != null && profile.CloudLayerOpacity > 0.05f)
            {
                var cmat = new Material(_cloudLayerShader) { name = $"Mat_PlanetClouds_{body.BodyId}" };
                cmat.SetTexture("_CloudMap", biomeCloudTex);
                cmat.SetColor("_CloudTint", profile.CloudTint);
                cmat.SetFloat("_Opacity", profile.CloudLayerOpacity);
                cmat.SetFloat("_Speed", cloudShear);
                cmat.SetFloat("_Ambient", ambient);
                cmat.SetVector(PropSunWorldPos, new Vector4(SpaceOriginOffset.x, SpaceOriginOffset.y, SpaceOriginOffset.z, 1f));
                if (cmat.HasProperty("_CloudTiling")) cmat.SetVector("_CloudTiling", new Vector4(cloudBiome.Tiling.x, cloudBiome.Tiling.y, 0f, 0f));
                if (cmat.HasProperty("_BumpStrength")) cmat.SetFloat("_BumpStrength", cloudBiome.BumpStrength);
                if (cmat.HasProperty("_SelfShadowStrength")) cmat.SetFloat("_SelfShadowStrength", cloudBiome.SelfShadowStrength);
                if (cmat.HasProperty("_SilverLiningStrength")) cmat.SetFloat("_SilverLiningStrength", cloudBiome.SilverLiningStrength);
                if (cmat.HasProperty("_AnisotropyG")) cmat.SetFloat("_AnisotropyG", cloudBiome.AnisotropyG);
                cmat.renderQueue = (int)RenderQueue.Transparent + 4;
                _spaceWorldOwnedMats.Add(cmat);
                cloudMat = cmat;

                var clouds = CreateMeshVisualObject($"PlanetCloudLayer_{body.BodyId}", layerParent, GetOrCreateCachedSmoothSphereMesh(PlanetSphereLonSegments, PlanetSphereLatSegments), cmat);
                clouds.transform.localPosition = Vector3.zero;
                clouds.transform.localRotation = Quaternion.Euler(0f, cloudBiome.YawOffsetDeg, 0f);
                clouds.transform.localScale = Vector3.one * (body.SurfaceRadius * 2f * PlanetCloudLayerScale);
                clouds.layer = pivot.gameObject.layer;
                clouds.GetComponent<MeshRenderer>().allowOcclusionWhenDynamic = false;
                RegisterPlanetCloudLayer(clouds.transform, body);
            }

            if (_atmosphereShader != null)
            {
                var amat = new Material(_atmosphereShader) { name = $"Mat_PlanetAtmosphere_{body.BodyId}" };
                amat.SetColor("_AtmosphereColor", profile.AtmosphereColor);
                amat.SetFloat("_FresnelPower", Mathf.Max(2.8f, profile.AtmospherePower + 0.4f));
                amat.SetFloat("_Intensity", Mathf.Clamp(profile.AtmosphereIntensity * 1.15f, 0.50f, 1.30f));
                amat.SetVector(PropSunWorldPos, new Vector4(SpaceOriginOffset.x, SpaceOriginOffset.y, SpaceOriginOffset.z, 1f));
                if (amat.HasProperty(PropPlanetRadius)) amat.SetFloat(PropPlanetRadius, body.SurfaceRadius);
                if (amat.HasProperty(PropAtmosphereRadius)) amat.SetFloat(PropAtmosphereRadius, body.SurfaceRadius * PlanetAtmosphereLayerScale);
                amat.renderQueue = (int)RenderQueue.Transparent + 8;
                _spaceWorldOwnedMats.Add(amat);
                atmoMat = amat;

                var atmo = CreateMeshVisualObject($"PlanetAtmosphereHalo_{body.BodyId}", layerParent, GetOrCreateCachedSmoothSphereMesh(PlanetSphereLonSegments, PlanetSphereLatSegments), amat);
                atmo.transform.localPosition = Vector3.zero;
                atmo.transform.localRotation = Quaternion.identity;
                atmo.transform.localScale = Vector3.one * (body.SurfaceRadius * 2f * PlanetAtmosphereLayerScale);
                atmo.layer = pivot.gameObject.layer;
                atmo.GetComponent<MeshRenderer>().allowOcclusionWhenDynamic = false;
            }

            Material ringMat = BuildPlanetaryRingLayer(layerParent, body, idx, profile, out float ringInnerRadius, out float ringOuterRadius);

            var syncEntry = new PlanetShaderSyncEntry
            {
                Pivot = pivot,
                TiltRoot = layerParent,
                SurfaceMat = surfaceMat,
                CloudMat = cloudMat,
                AtmoMat = atmoMat,
                RingMat = ringMat,
                SurfaceRadius = body.SurfaceRadius,
                AtmosphereRadius = body.SurfaceRadius * PlanetAtmosphereLayerScale,
                RingInnerRadius = ringInnerRadius,
                RingOuterRadius = ringOuterRadius,
                HasRing = ringMat != null && ringOuterRadius > ringInnerRadius + 0.01f
            };
            _planetShaderSyncEntries.Add(syncEntry);
            SyncSinglePlanetShaderUniforms(syncEntry, ResolveCurrentSunWorldPos());
        }

        private static Texture2D _cachedPlanetRingTex;
        private static Mesh _cachedPlanetRingWideMesh;
        private static Mesh _cachedPlanetRingNarrowMesh;

        private struct PlanetRingVisualSpec
        {
            public bool HasRing;
            public bool WideBand;
            public float OuterRadiusMult;
            public Color Tint;
            public float Opacity;
        }

        /// <summary>
        /// Alinha a seleção de planetas anelados com <c>StarMapHologramFx.ShouldHavePlanetaryRings</c>
        /// e estende anéis esculpidos estilo Saturno aos gigantes gasosos/gelo do cosmos extra.
        /// </summary>
        private static PlanetRingVisualSpec ResolvePlanetRingSpec(CelestialBodyPhysicsState body, int idx, SpacePlanetVisualProfile profile)
        {
            if (body == null || string.IsNullOrEmpty(body.BodyId))
                return default;

            string id = body.BodyId;
            if (string.Equals(id, "planet_cristal", System.StringComparison.OrdinalIgnoreCase))
                return new PlanetRingVisualSpec { HasRing = true, WideBand = true, OuterRadiusMult = 2.45f, Tint = new Color(0.76f, 0.90f, 1.00f, 1f), Opacity = 0.80f };
            if (string.Equals(id, "planet_duna", System.StringComparison.OrdinalIgnoreCase))
                return new PlanetRingVisualSpec { HasRing = true, WideBand = true, OuterRadiusMult = 2.55f, Tint = new Color(0.96f, 0.84f, 0.62f, 1f), Opacity = 0.84f };
            if (string.Equals(id, "planet_fenda", System.StringComparison.OrdinalIgnoreCase))
                return new PlanetRingVisualSpec { HasRing = true, WideBand = false, OuterRadiusMult = 2.28f, Tint = new Color(0.58f, 0.88f, 0.92f, 1f), Opacity = 0.66f };
            if (string.Equals(id, "planet_eclipse", System.StringComparison.OrdinalIgnoreCase))
                return new PlanetRingVisualSpec { HasRing = true, WideBand = true, OuterRadiusMult = 2.38f, Tint = new Color(0.78f, 0.74f, 0.68f, 1f), Opacity = 0.72f };
            if (string.Equals(id, "planet_anu_core", System.StringComparison.OrdinalIgnoreCase))
                return new PlanetRingVisualSpec { HasRing = true, WideBand = false, OuterRadiusMult = 2.32f, Tint = new Color(0.98f, 0.88f, 0.58f, 1f), Opacity = 0.76f };

            if (string.Equals(id, "cosmos_planet_22", System.StringComparison.OrdinalIgnoreCase)) // Aurelia Nova
                return new PlanetRingVisualSpec { HasRing = true, WideBand = true, OuterRadiusMult = 2.62f, Tint = new Color(0.98f, 0.86f, 0.74f, 1f), Opacity = 0.82f };
            if (string.Equals(id, "cosmos_planet_25", System.StringComparison.OrdinalIgnoreCase)) // Trono das Estrelas
                return new PlanetRingVisualSpec { HasRing = true, WideBand = true, OuterRadiusMult = 2.58f, Tint = new Color(0.84f, 0.72f, 1.00f, 1f), Opacity = 0.78f };
            if (string.Equals(id, "cosmos_planet_jupiter", System.StringComparison.OrdinalIgnoreCase)) // Júpiter Titã
                return new PlanetRingVisualSpec { HasRing = true, WideBand = true, OuterRadiusMult = 2.38f, Tint = new Color(0.94f, 0.80f, 0.58f, 1f), Opacity = 0.62f };
            if (string.Equals(id, "cosmos_planet_13", System.StringComparison.OrdinalIgnoreCase)) // Kaelor Abissal
                return new PlanetRingVisualSpec { HasRing = true, WideBand = false, OuterRadiusMult = 2.26f, Tint = new Color(0.62f, 0.82f, 1.00f, 1f), Opacity = 0.64f };
            if (string.Equals(id, "cosmos_planet_17", System.StringComparison.OrdinalIgnoreCase)) // Nébula Draconis
                return new PlanetRingVisualSpec { HasRing = true, WideBand = false, OuterRadiusMult = 2.30f, Tint = new Color(0.95f, 0.64f, 0.44f, 1f), Opacity = 0.62f };
            if (string.Equals(id, "cosmos_planet_18", System.StringComparison.OrdinalIgnoreCase)) // Tálassa Gelada
                return new PlanetRingVisualSpec { HasRing = true, WideBand = false, OuterRadiusMult = 2.20f, Tint = new Color(0.74f, 0.94f, 1.00f, 1f), Opacity = 0.54f };
            if (string.Equals(id, "cosmos_planet_24", System.StringComparison.OrdinalIgnoreCase)) // Horizonte Cinza
                return new PlanetRingVisualSpec { HasRing = true, WideBand = false, OuterRadiusMult = 2.28f, Tint = new Color(0.78f, 0.84f, 0.92f, 1f), Opacity = 0.58f };

            // Espelha a regra de índice (planetIndex % 4 == 2) de StarMapHologramFx para planetas de campanha
            if (idx >= 1 && idx <= 11 && ((idx - 1) % 4 == 2))
            {
                Color blended = Color.Lerp(new Color(0.88f, 0.86f, 0.82f, 1f), profile.AtmosphereColor, 0.38f);
                blended.a = 1f;
                return new PlanetRingVisualSpec { HasRing = true, WideBand = false, OuterRadiusMult = 2.24f, Tint = blended, Opacity = 0.60f };
            }

            return default;
        }

        private Material BuildPlanetaryRingLayer(
            Transform layerParent,
            CelestialBodyPhysicsState body,
            int idx,
            SpacePlanetVisualProfile profile,
            out float innerRadiusWorld,
            out float outerRadiusWorld)
        {
            innerRadiusWorld = 0f;
            outerRadiusWorld = 0f;
            var spec = ResolvePlanetRingSpec(body, idx, profile);
            if (!spec.HasRing || layerParent == null) return null;

            if (_planetaryRingShader == null)
            {
                _planetaryRingShader = Resources.Load<Shader>("Shaders/Environment/PD_PlanetaryRing")
                                    ?? Shader.Find("PlanetDiscover/Environment/PlanetaryRing");
            }

            Shader ringShader = _planetaryRingShader;
            bool usingDedicatedRingShader = ringShader != null && ringShader.isSupported;
            if (!usingDedicatedRingShader)
            {
                ringShader = (_litTemplate != null ? _litTemplate.shader : null)
                          ?? (_additiveTrailMat != null ? _additiveTrailMat.shader : null)
                          ?? Shader.Find("Universal Render Pipeline/Unlit")
                          ?? Shader.Find("Sprites/Default");
            }
            if (ringShader == null) return null;

            float innerRatio = spec.WideBand ? 0.56f : 0.67f;
            outerRadiusWorld = body.SurfaceRadius * spec.OuterRadiusMult;
            innerRadiusWorld = outerRadiusWorld * innerRatio;

            var ringTex = GetOrCreatePlanetaryRingTexture();
            var rmat = new Material(ringShader) { name = $"Mat_PlanetRing_{body.BodyId}" };
            Color baseCol = new Color(spec.Tint.r, spec.Tint.g, spec.Tint.b, spec.Opacity);
            if (rmat.HasProperty("_BaseMap")) rmat.SetTexture("_BaseMap", ringTex);
            if (rmat.HasProperty("_MainTex")) rmat.SetTexture("_MainTex", ringTex);
            if (rmat.HasProperty("_BaseColor")) rmat.SetColor("_BaseColor", baseCol);
            if (rmat.HasProperty("_Color")) rmat.SetColor("_Color", baseCol);
            if (rmat.HasProperty("_Cull")) rmat.SetInt("_Cull", usingDedicatedRingShader ? (int)CullMode.Back : (int)CullMode.Off);

            if (usingDedicatedRingShader)
            {
                if (rmat.HasProperty("_Cull")) rmat.SetFloat("_Cull", (float)CullMode.Back);
                if (rmat.HasProperty("_InnerRadiusRatio")) rmat.SetFloat("_InnerRadiusRatio", innerRatio);
                if (rmat.HasProperty(PropPlanetRadius)) rmat.SetFloat(PropPlanetRadius, body.SurfaceRadius);
                if (rmat.HasProperty("_AmbientSpace")) rmat.SetFloat("_AmbientSpace", Mathf.Clamp(PlanetVisualRules.AmbientFor(body.BodyId) * 0.55f, 0.02f, 0.14f));
                if (rmat.HasProperty("_ShadowSoftness")) rmat.SetFloat("_ShadowSoftness", 0.06f);
                if (rmat.HasProperty("_BacklitScatter")) rmat.SetFloat("_BacklitScatter", 1.15f);
                if (rmat.HasProperty("_AnisotropyG")) rmat.SetFloat("_AnisotropyG", 0.68f);
                if (rmat.HasProperty("_OppositionSurge")) rmat.SetFloat("_OppositionSurge", 0.48f);
                if (rmat.HasProperty("_GlintStrength")) rmat.SetFloat("_GlintStrength", 0.55f);
                if (rmat.HasProperty("_MicroRingletContrast")) rmat.SetFloat("_MicroRingletContrast", 0.45f);
                if (rmat.HasProperty(PropSunWorldPos)) rmat.SetVector(PropSunWorldPos, new Vector4(SpaceOriginOffset.x, SpaceOriginOffset.y, SpaceOriginOffset.z, 1f));
            }
            else
            {
                if (rmat.HasProperty("_Surface")) rmat.SetFloat("_Surface", 1f);
                if (rmat.HasProperty("_Blend")) rmat.SetFloat("_Blend", 0f);
                if (rmat.HasProperty("_SrcBlend")) rmat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                if (rmat.HasProperty("_DstBlend")) rmat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                if (rmat.HasProperty("_ZWrite")) rmat.SetInt("_ZWrite", 0);
                rmat.SetOverrideTag("RenderType", "Transparent");
                rmat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                rmat.DisableKeyword("_ALPHATEST_ON");
                rmat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                rmat.SetShaderPassEnabled("DepthOnly", false);
                rmat.SetShaderPassEnabled("SHADOWCASTER", false);
            }
            rmat.renderQueue = (int)RenderQueue.Transparent + 6;
            _spaceWorldOwnedMats.Add(rmat);

            Mesh ringMesh = spec.WideBand
                ? GetOrCreatePlanetaryRingMesh(ref _cachedPlanetRingWideMesh, innerRatio: innerRatio, radialSegments: 128, name: "PD_SaturnRingWideMesh")
                : GetOrCreatePlanetaryRingMesh(ref _cachedPlanetRingNarrowMesh, innerRatio: innerRatio, radialSegments: 112, name: "PD_SaturnRingNarrowMesh");

            var ringGo = CreateMeshVisualObject($"PlanetRing_{body.BodyId}", layerParent, ringMesh, rmat);
            ringGo.transform.localPosition = Vector3.zero;
            ringGo.transform.localRotation = Quaternion.identity;
            ringGo.transform.localScale = Vector3.one * outerRadiusWorld;
            ringGo.layer = layerParent.gameObject.layer;

            var mr = ringGo.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.allowOcclusionWhenDynamic = false;
            }
            return rmat;
        }

        private static Texture2D GetOrCreatePlanetaryRingTexture()
        {
            if (_cachedPlanetRingTex != null) return _cachedPlanetRingTex;

            const int width = 512;
            const int height = 32;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: true)
            {
                name = "PD_SaturnPlanetaryRingTex",
                wrapModeU = TextureWrapMode.Clamp,
                wrapModeV = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear
            };

            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float angle = (y / (float)height) * Mathf.PI * 2f;
                float azimuthMod = 0.94f + 0.04f * Mathf.Sin(angle * 3f + 0.5f) + 0.02f * Mathf.Cos(angle * 7f - 1.1f);
                for (int x = 0; x < width; x++)
                {
                    float t = x / (float)(width - 1);
                    float edgeFade = Mathf.SmoothStep(0f, 1f, t / 0.045f) * Mathf.SmoothStep(0f, 1f, (1f - t) / 0.045f);

                    // Perfil radial estilo Saturno: Anel C translúcido, Anel B denso, Divisão de Cassini, Anel A + fenda de Encke, Anel F fino
                    float density;
                    float brightness;
                    float warmth;
                    if (t < 0.22f)
                    {
                        float ct = Mathf.InverseLerp(0.03f, 0.22f, t);
                        density = Mathf.Lerp(0.08f, 0.34f, ct);
                        brightness = 0.72f + 0.14f * Mathf.Sin(t * 95f);
                        warmth = 0.15f;
                    }
                    else if (t < 0.56f)
                    {
                        float bt = Mathf.InverseLerp(0.22f, 0.56f, t);
                        float fine = 0.86f + 0.14f * Mathf.Sin(t * 190f + 0.4f) * Mathf.Cos(t * 67f);
                        density = (0.72f + 0.24f * Mathf.Sin(bt * Mathf.PI)) * fine;
                        brightness = (0.94f + 0.10f * Mathf.Sin(t * 120f)) * Mathf.Lerp(0.92f, 1.06f, bt);
                        warmth = 0.55f + 0.25f * Mathf.Sin(bt * Mathf.PI);
                    }
                    else if (t < 0.635f)
                    {
                        // Divisão de Cassini bem definida e translúcida
                        float distEdge = Mathf.Min(t - 0.56f, 0.635f - t);
                        float softGap = Mathf.Clamp01(distEdge / 0.014f);
                        density = Mathf.Lerp(0.32f, 0.035f, softGap);
                        brightness = 0.52f;
                        warmth = 0.0f;
                    }
                    else if (t < 0.895f)
                    {
                        float at = Mathf.InverseLerp(0.635f, 0.895f, t);
                        float ringlets = 0.88f + 0.12f * Mathf.Sin(t * 230f - 0.8f);
                        density = Mathf.Lerp(0.66f, 0.42f, at * 0.7f) * ringlets;
                        brightness = 0.88f + 0.08f * Mathf.Cos(t * 145f);
                        warmth = 0.25f;
                        // Fenda estreita de Encke no Anel A
                        if (t > 0.805f && t < 0.826f)
                        {
                            float ed = Mathf.Min(t - 0.805f, 0.826f - t);
                            density *= Mathf.Lerp(0.85f, 0.08f, Mathf.Clamp01(ed / 0.004f));
                        }
                    }
                    else if (t >= 0.925f && t <= 0.955f)
                    {
                        float ft = Mathf.InverseLerp(0.925f, 0.955f, t);
                        density = Mathf.Sin(ft * Mathf.PI) * 0.42f;
                        brightness = 1.02f;
                        warmth = 0.40f;
                    }
                    else
                    {
                        density = 0.02f;
                        brightness = 0.68f;
                        warmth = 0.10f;
                    }

                    float alpha = Mathf.Clamp01(density * edgeFade * azimuthMod);
                    float r = Mathf.Clamp01(brightness * (0.94f + 0.09f * warmth));
                    float g = Mathf.Clamp01(brightness * (0.93f + 0.03f * warmth));
                    float b = Mathf.Clamp01(brightness * (0.98f - 0.08f * warmth));

                    pixels[y * width + x] = new Color32(
                        (byte)Mathf.RoundToInt(r * 255f),
                        (byte)Mathf.RoundToInt(g * 255f),
                        (byte)Mathf.RoundToInt(b * 255f),
                        (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            _cachedPlanetRingTex = tex;
            return tex;
        }

        private static Mesh GetOrCreatePlanetaryRingMesh(ref Mesh cacheSlot, float innerRatio, int radialSegments, string name)
        {
            if (cacheSlot != null) return cacheSlot;

            int ringVerts = (radialSegments + 1) * 2;
            // Face superior (+Y) + face inferior (-Y) para visibilidade garantida mesmo sob fallback com Cull Back
            var verts = new Vector3[ringVerts * 2];
            var norms = new Vector3[ringVerts * 2];
            var uvs = new Vector2[ringVerts * 2];
            var cols = new Color32[ringVerts * 2];
            var tris = new int[radialSegments * 12];
            var white = new Color32(255, 255, 255, 255);

            for (int i = 0; i <= radialSegments; i++)
            {
                float v = i / (float)radialSegments;
                float a = v * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);

                Vector3 pIn = new Vector3(c * innerRatio, 0f, s * innerRatio);
                Vector3 pOut = new Vector3(c, 0f, s);

                int topIn = i * 2;
                int topOut = topIn + 1;
                verts[topIn] = pIn; norms[topIn] = Vector3.up; uvs[topIn] = new Vector2(0f, v); cols[topIn] = white;
                verts[topOut] = pOut; norms[topOut] = Vector3.up; uvs[topOut] = new Vector2(1f, v); cols[topOut] = white;

                int botIn = ringVerts + topIn;
                int botOut = botIn + 1;
                verts[botIn] = pIn; norms[botIn] = Vector3.down; uvs[botIn] = new Vector2(0f, v); cols[botIn] = white;
                verts[botOut] = pOut; norms[botOut] = Vector3.down; uvs[botOut] = new Vector2(1f, v); cols[botOut] = white;
            }

            int ti = 0;
            for (int i = 0; i < radialSegments; i++)
            {
                int a = i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                // Superior (+Y)
                tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;

                // Inferior (-Y)
                int ba = ringVerts + a;
                int bb = ringVerts + b;
                int bc = ringVerts + c;
                int bd = ringVerts + d;
                tris[ti++] = ba; tris[ti++] = bb; tris[ti++] = bc;
                tris[ti++] = bb; tris[ti++] = bd; tris[ti++] = bc;
            }

            var mesh = new Mesh { name = name };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.colors32 = cols;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            cacheSlot = mesh;
            return mesh;
        }

        private Vector3 ResolveCurrentSunWorldPos()
        {
            if (_sunCoreTransform != null) return _sunCoreTransform.position;
            if (_worldRoot != null) return _worldRoot.position;
            return SpaceOriginOffset;
        }

        private static void SyncSinglePlanetShaderUniforms(in PlanetShaderSyncEntry e, Vector3 sunWorldPos)
        {
            if (e.Pivot == null) return;
            Vector3 pCenter = e.Pivot.position;
            Vector3 toSun = sunWorldPos - pCenter;
            Vector3 sunDir = toSun.sqrMagnitude > 0.001f ? toSun.normalized : new Vector3(0.75f, 0.42f, 0.52f).normalized;
            Vector3 ringN = e.TiltRoot != null ? e.TiltRoot.up.normalized : Vector3.up;

            Vector4 sunPosVec = new Vector4(sunWorldPos.x, sunWorldPos.y, sunWorldPos.z, 1f);
            Vector4 sunDirVec = new Vector4(sunDir.x, sunDir.y, sunDir.z, 1f);
            Vector4 centerVec = new Vector4(pCenter.x, pCenter.y, pCenter.z, 1f);
            Vector4 ringNVec = new Vector4(ringN.x, ringN.y, ringN.z, 1f);
            float ringShadowStr = e.HasRing ? 0.85f : 0f;

            ApplyPlanetBodyUniforms(e.SurfaceMat, sunPosVec, sunDirVec, centerVec, e.SurfaceRadius, e.AtmosphereRadius, ringNVec, e.RingInnerRadius, e.RingOuterRadius, ringShadowStr);
            ApplyPlanetBodyUniforms(e.CloudMat, sunPosVec, sunDirVec, centerVec, e.SurfaceRadius, e.AtmosphereRadius, ringNVec, e.RingInnerRadius, e.RingOuterRadius, ringShadowStr);
            ApplyPlanetBodyUniforms(e.AtmoMat, sunPosVec, sunDirVec, centerVec, e.SurfaceRadius, e.AtmosphereRadius, ringNVec, e.RingInnerRadius, e.RingOuterRadius, 0f);
            ApplyPlanetBodyUniforms(e.RingMat, sunPosVec, sunDirVec, centerVec, e.SurfaceRadius, e.AtmosphereRadius, ringNVec, e.RingInnerRadius, e.RingOuterRadius, 0f);
        }

        private static void ApplyPlanetBodyUniforms(
            Material mat,
            Vector4 sunPosVec,
            Vector4 sunDirVec,
            Vector4 centerVec,
            float planetRadius,
            float atmoRadius,
            Vector4 ringNVec,
            float ringInnerRadius,
            float ringOuterRadius,
            float ringShadowStrength)
        {
            if (mat == null) return;
            if (mat.HasProperty(PropSunWorldPos)) mat.SetVector(PropSunWorldPos, sunPosVec);
            if (mat.HasProperty(PropSunDir)) mat.SetVector(PropSunDir, sunDirVec);
            if (mat.HasProperty(PropPlanetCenter)) mat.SetVector(PropPlanetCenter, centerVec);
            if (planetRadius > 0.01f && mat.HasProperty(PropPlanetRadius)) mat.SetFloat(PropPlanetRadius, planetRadius);
            if (atmoRadius > 0.01f && mat.HasProperty(PropAtmosphereRadius)) mat.SetFloat(PropAtmosphereRadius, atmoRadius);
            if (mat.HasProperty(PropRingNormal)) mat.SetVector(PropRingNormal, ringNVec);
            if (mat.HasProperty(PropRingInnerRadius)) mat.SetFloat(PropRingInnerRadius, ringInnerRadius);
            if (mat.HasProperty(PropRingOuterRadius)) mat.SetFloat(PropRingOuterRadius, ringOuterRadius);
            if (mat.HasProperty(PropRingShadowStrength)) mat.SetFloat(PropRingShadowStrength, ringShadowStrength);
        }

        private static PlanetCloudBiomeTuning ResolvePlanetCloudBiomeTuning(int idx, string bodyId, CelestialGravityClass gravityClass)
        {
            string id = bodyId ?? string.Empty;
            float yawOffset = ((idx * 47) % 360);

            if (gravityClass == CelestialGravityClass.GasGiant || gravityClass == CelestialGravityClass.TitanicGasGiant)
            {
                return new PlanetCloudBiomeTuning
                {
                    Kind = PlanetCloudBiomeKind.GasGiant,
                    Tiling = new Vector2(1.65f, 1.0f),
                    BumpStrength = 0.85f,
                    SelfShadowStrength = 0.48f,
                    SilverLiningStrength = 0.72f,
                    AnisotropyG = 0.58f,
                    YawOffsetDeg = yawOffset
                };
            }

            if (gravityClass == CelestialGravityClass.IceGiant
                || idx == 13 || idx == 18 || idx == 22 || idx == 23
                || id.IndexOf("cristal", System.StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("gelo", System.StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("ice", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return new PlanetCloudBiomeTuning
                {
                    Kind = PlanetCloudBiomeKind.IceWorld,
                    Tiling = new Vector2(1.35f, 1.0f),
                    BumpStrength = 0.75f,
                    SelfShadowStrength = 0.42f,
                    SilverLiningStrength = 1.25f,
                    AnisotropyG = 0.72f,
                    YawOffsetDeg = yawOffset
                };
            }

            if (idx == 14 || idx == 19
                || id.IndexOf("magma", System.StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("vulc", System.StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("forja", System.StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("obsid", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return new PlanetCloudBiomeTuning
                {
                    Kind = PlanetCloudBiomeKind.Volcanic,
                    Tiling = new Vector2(1.40f, 1.0f),
                    BumpStrength = 1.55f,
                    SelfShadowStrength = 0.76f,
                    SilverLiningStrength = 0.85f,
                    AnisotropyG = 0.62f,
                    YawOffsetDeg = yawOffset
                };
            }

            if (idx == 16 || idx == 21
                || id.IndexOf("duna", System.StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("deserto", System.StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("escarpa", System.StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("agata", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return new PlanetCloudBiomeTuning
                {
                    Kind = PlanetCloudBiomeKind.Desert,
                    Tiling = new Vector2(1.25f, 1.0f),
                    BumpStrength = 1.05f,
                    SelfShadowStrength = 0.58f,
                    SilverLiningStrength = 0.95f,
                    AnisotropyG = 0.64f,
                    YawOffsetDeg = yawOffset
                };
            }

            return new PlanetCloudBiomeTuning
            {
                Kind = PlanetCloudBiomeKind.Terran,
                Tiling = Vector2.one,
                BumpStrength = 1.35f,
                SelfShadowStrength = 0.62f,
                SilverLiningStrength = 1.05f,
                AnisotropyG = 0.68f,
                YawOffsetDeg = yawOffset
            };
        }

        private Texture2D GetBiomeCloudTexture(PlanetCloudBiomeKind kind)
        {
            if (kind == PlanetCloudBiomeKind.Terran)
                return _cloudsTex;

            if (_cachedBiomeCloudTextures.TryGetValue(kind, out Texture2D cached) && cached != null)
                return cached;

            const int width = 512;
            const int height = 256;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: true)
            {
                name = $"PD_BiomeClouds_{kind}",
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear
            };

            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = (y + 0.5f) / height;
                float lat = (v - 0.5f) * Mathf.PI;
                float cosLat = Mathf.Cos(lat);
                float polarSoft = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(cosLat * 2.2f));
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width;
                    float lon = u * Mathf.PI * 2f;
                    // Seamless periodic longitudinal turbulence using cylindrical unit vector
                    float cx = Mathf.Cos(lon);
                    float sz = Mathf.Sin(lon);

                    float w1 = Mathf.Sin(cx * 3.1f + v * 9.5f) * Mathf.Cos(sz * 3.1f - v * 6.2f);
                    float w2 = Mathf.Sin(cx * 7.3f - sz * 5.2f + v * 17.0f) * 0.5f;
                    float w3 = Mathf.Cos(cx * 13.7f + sz * 11.4f - v * 28.0f) * 0.25f;
                    float n = (w1 * 0.55f + w2 + w3) * 0.5f + 0.5f;

                    float cov;
                    float tone;
                    switch (kind)
                    {
                        case PlanetCloudBiomeKind.GasGiant:
                        {
                            float bands = 0.5f + 0.5f * Mathf.Sin(v * Mathf.PI * 12.0f + w1 * 1.45f);
                            float swirls = Mathf.Clamp01(n * 0.75f + bands * 0.55f);
                            cov = Mathf.SmoothStep(0.32f, 0.90f, swirls) * Mathf.Lerp(0.48f, 1.0f, polarSoft);
                            tone = Mathf.Lerp(0.76f, 1.0f, bands);
                            break;
                        }
                        case PlanetCloudBiomeKind.IceWorld:
                        {
                            float cirrus = Mathf.Abs(Mathf.Sin(v * Mathf.PI * 8.0f + cx * 2.2f + w2 * 2.4f));
                            cov = Mathf.SmoothStep(0.56f, 0.96f, n * 0.65f + cirrus * 0.45f) * Mathf.Lerp(0.35f, 1.0f, polarSoft);
                            tone = Mathf.Lerp(0.88f, 1.0f, n);
                            break;
                        }
                        case PlanetCloudBiomeKind.Volcanic:
                        {
                            float plumes = Mathf.Clamp01(n * 0.85f + Mathf.Max(0f, w1) * 0.35f);
                            cov = Mathf.SmoothStep(0.42f, 0.88f, plumes) * polarSoft;
                            tone = Mathf.Lerp(0.42f, 0.78f, n);
                            break;
                        }
                        default: // Desert dust ribbons
                        {
                            float streak = 0.5f + 0.5f * Mathf.Sin(v * Mathf.PI * 7.0f - lon * 1.0f + w1 * 1.8f);
                            cov = Mathf.SmoothStep(0.46f, 0.92f, streak * 0.60f + n * 0.52f) * polarSoft;
                            tone = Mathf.Lerp(0.78f, 0.96f, streak);
                            break;
                        }
                    }

                    byte rgb = (byte)Mathf.Clamp(Mathf.RoundToInt(tone * 255f), 0, 255);
                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(cov * 255f), 0, 255);
                    pixels[y * width + x] = new Color32(rgb, rgb, rgb, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            _cachedBiomeCloudTextures[kind] = tex;
            return tex;
        }

        /// <summary>Nuvens giram de forma diferencial (sempre mais rápido que a superfície, no mesmo sentido e eixo inclinado) e sincronizam uniforms solares/anéis.</summary>
        private void TickPlanetCloudLayers(float dt)
        {
            for (int i = _planetCloudLayers.Count - 1; i >= 0; i--)
            {
                var entry = _planetCloudLayers[i];
                if (entry.Layer == null)
                {
                    _planetCloudLayers.RemoveAt(i);
                    continue;
                }
                entry.Layer.Rotate(Vector3.up, entry.CloudSpinDegPerSec * dt, Space.Self);
            }

            Vector3 sunPos = ResolveCurrentSunWorldPos();
            for (int i = _planetShaderSyncEntries.Count - 1; i >= 0; i--)
            {
                var sync = _planetShaderSyncEntries[i];
                if (sync.Pivot == null)
                {
                    _planetShaderSyncEntries.RemoveAt(i);
                    continue;
                }
                SyncSinglePlanetShaderUniforms(sync, sunPos);
            }
        }

        /// <summary>
        /// Constrói o <b>Planeta Confederado Galáctico</b> (<c>hub_aurea_nexo</c>) em nível AAA:
        /// - Esfera planetária 4K Ecumenópole (<c>planet_confederado_galactico_{albedo,normal,emissive}</c>) com luzes urbanas dourado/ciano no lado noturno;
        /// - 60+ construções 3D reais de Áurea-Nexo (Cidadelas, Liceus, Hangares, Obeliscos, Torres Nobres e Forjas) ancoradas nas normais esféricas por todo o globo + Coroa Estelar Orbital macro no topo;
        /// - Anel de tráfego orbital com fragatas mercantes imperiais 3D;
        /// - Atmosfera multicamada AAA (nuvens 4K em deriva + halo Rayleigh azul-ciano + corona imperial dourada + anéis orbitais luminosos).
        /// </summary>
        private Transform BuildConfederatedGalacticPlanet3D(
            Transform pivot,
            CelestialBodyPhysicsState hub,
            PlanetDiscover.Presentation.AureaNexo.AureaNexoAssetSlotLoader hubLoader)
        {
            float surfaceR = Mathf.Max(40f, hub.SurfaceRadius);
            Transform tiltRoot = GetOrCreatePlanetAxialTiltRoot(pivot, hub);
            Transform layerParent = tiltRoot != null ? tiltRoot : pivot;
            var hubCloudTint = new Color(0.92f, 0.96f, 1.00f, 1f);
            const float hubCloudSpeed = 0.012f;
            float hubCloudSpeedSigned = hubCloudSpeed * (hub.IsRetrograde ? -1f : 1f);
            float hubCloudShear = hubCloudSpeedSigned * 0.08f;
            float hubAmbient = PlanetVisualRules.AmbientFor(hub.BodyId);

            var spinGroup = new GameObject("PlanetaConfederadoGalactico_SpinGroup");
            spinGroup.transform.SetParent(layerParent, false);
            spinGroup.transform.localPosition = Vector3.zero;
            spinGroup.transform.localRotation = Quaternion.identity;

            // 1. Esfera planetária lisa 96x64 com texturas PBR 4K exclusivas da Ecumenópole Confederada
            string prefix = PlanetDiscover.Core.World.AureaNexoWorldData.ConfederatedPlanetTexturePrefix;
            var albedo = Resources.Load<Texture2D>($"{prefix}_albedo")
                      ?? Resources.Load<Texture2D>($"{prefix}_tex")
                      ?? Resources.Load<Texture2D>("Textures/Planets/planet_3_albedo");
            var normal = Resources.Load<Texture2D>($"{prefix}_normal")
                      ?? Resources.Load<Texture2D>("Textures/Planets/planet_3_normal");
            var emissive = Resources.Load<Texture2D>($"{prefix}_emissive")
                        ?? Resources.Load<Texture2D>("Textures/Planets/planet_3_emissive");

            var surfaceSphere = CreateMeshVisualObject($"PlanetSurface_{hub.BodyId}", spinGroup.transform, GetOrCreateCachedSmoothSphereMesh(PlanetSphereLonSegments, PlanetSphereLatSegments));
            surfaceSphere.transform.localPosition = Vector3.zero;
            surfaceSphere.transform.localScale = Vector3.one * (surfaceR * 2f);
            surfaceSphere.layer = pivot.gameObject.layer;

            Material surfaceMat;
            if (_realisticPlanetShader != null && _realisticPlanetShader.isSupported && albedo != null)
            {
                surfaceMat = new Material(_realisticPlanetShader) { name = "Mat_PlanetaConfederadoGalactico_Surface" };
                surfaceMat.SetTexture("_BaseMap", albedo);
                if (normal != null) { surfaceMat.SetTexture("_BumpMap", normal); surfaceMat.EnableKeyword("_NORMALMAP"); }
                if (emissive != null) { surfaceMat.SetTexture("_EmissionMap", emissive); surfaceMat.EnableKeyword("_EMISSION"); }
                if (_cloudsTex != null) surfaceMat.SetTexture("_CloudMap", _cloudsTex);
                surfaceMat.SetColor("_BaseColor", Color.white);
                surfaceMat.SetFloat("_BumpScale", 1.35f);
                surfaceMat.SetColor("_EmissionColor", new Color(1.00f, 0.94f, 0.80f, 1f));
                surfaceMat.SetFloat("_EmissionStrength", 2.15f);
                surfaceMat.SetFloat("_NightOnlyEmission", 0.58f);
                surfaceMat.SetColor("_CloudTint", hubCloudTint);
                surfaceMat.SetFloat("_CloudOpacity", 0.08f);
                // PD_RealisticPlanet.shader já aplica * 0.08 em _CloudSpeed; passar o valor sem pré-escala.
                surfaceMat.SetFloat("_CloudSpeed", hubCloudSpeedSigned);
                surfaceMat.SetFloat("_SmoothnessScale", 0.95f);
                surfaceMat.SetFloat("_Metallic", 0.14f);
                surfaceMat.SetFloat("_Saturation", 1.12f);
                surfaceMat.SetFloat("_Contrast", 1.08f);
                surfaceMat.SetColor("_AtmosphereColor", new Color(0.28f, 0.82f, 1.00f, 1f));
                surfaceMat.SetFloat("_AtmospherePower", 3.1f);
                surfaceMat.SetFloat("_AtmosphereIntensity", 0.72f);
                surfaceMat.SetFloat("_AmbientSpace", hubAmbient);
                surfaceMat.SetVector(PropSunWorldPos, new Vector4(SpaceOriginOffset.x, SpaceOriginOffset.y, SpaceOriginOffset.z, 1f));
                if (surfaceMat.HasProperty(PropPlanetRadius)) surfaceMat.SetFloat(PropPlanetRadius, surfaceR);
            }
            else
            {
                var litShader = (_litTemplate != null ? _litTemplate.shader : null)
                             ?? Shader.Find("Universal Render Pipeline/Lit")
                             ?? Shader.Find("Standard");
                surfaceMat = litShader != null ? new Material(litShader) : new Material(_litTemplate);
                if (albedo != null) { surfaceMat.SetTexture("_BaseMap", albedo); surfaceMat.SetTexture("_MainTex", albedo); surfaceMat.SetColor("_BaseColor", Color.white); }
                if (normal != null) { surfaceMat.SetTexture("_BumpMap", normal); surfaceMat.EnableKeyword("_NORMALMAP"); }
                if (emissive != null) { surfaceMat.SetTexture("_EmissionMap", emissive); surfaceMat.EnableKeyword("_EMISSION"); surfaceMat.SetColor("_EmissionColor", new Color(1.00f, 0.88f, 0.56f) * 1.65f); }
                surfaceMat.SetFloat("_Smoothness", 0.45f);
                surfaceMat.SetFloat("_Metallic", 0.18f);
            }

            var smr = surfaceSphere.GetComponent<MeshRenderer>();
            smr.shadowCastingMode = ShadowCastingMode.Off;
            smr.receiveShadows = false;
            smr.allowOcclusionWhenDynamic = false;
            smr.sharedMaterial = surfaceMat;
            _spaceWorldOwnedMats.Add(surfaceMat);

            // 2. Coroa Imperial de Áurea-Nexo (Cidade Estelar Macro real assentada no hemisfério norte-equatorial)
            var crownAnchor = new GameObject("AureaNexo_CapitalCrown_3D");
            crownAnchor.transform.SetParent(spinGroup.transform, false);
            Vector3 crownDir = new Vector3(0.32f, 0.88f, 0.35f).normalized;
            crownAnchor.transform.localPosition = crownDir * (surfaceR * 0.992f);
            crownAnchor.transform.localRotation = Quaternion.FromToRotation(Vector3.up, crownDir);
            // 1000m de base macro -> ~330m de diâmetro na superfície do planeta de 873.6m de raio (imponente do espaço!)
            float crownScale = (surfaceR / 873.6f) * 0.33f;
            crownAnchor.transform.localScale = Vector3.one * crownScale;

            var macroPrefab = Resources.Load<GameObject>(PlanetDiscover.Core.World.AureaNexoWorldData.OrbitalMacroModelPath);
            if (macroPrefab != null)
            {
                var baseInst = Instantiate(macroPrefab, crownAnchor.transform);
                baseInst.name = "aurea_nexo_orbital_macro_CrownBase";
                baseInst.transform.localPosition = Vector3.zero;
                baseInst.transform.localRotation = Quaternion.identity;
                PrepareSpaceConstructionVisual(baseInst, pivot.gameObject.layer);
                hubLoader.BindManifestMaterials(baseInst, PlanetDiscover.Core.World.AureaNexoWorldData.OrbitalMacroManifestPath);
            }
            var macroSlotsHost = new GameObject("MacroDropInSlots_3D");
            macroSlotsHost.transform.SetParent(crownAnchor.transform, false);
            hubLoader.PopulateSlots(macroSlotsHost.transform, PlanetDiscover.Core.World.AureaNexoWorldData.GetOrbitalMacroAssetSlots(), addColliders: false);
            PrepareSpaceConstructionVisual(macroSlotsHost, pivot.gameObject.layer);

            // 3. 60+ Construções 3D Monumentais distribuídas por TODO o planeta (Ecumenópole visível do espaço em 360°!)
            PopulateConfederatedPlanetGlobalMegastructures(spinGroup.transform, surfaceR, pivot.gameObject.layer, hubLoader);

            // 4. Camada de nuvens atmosféricas semi-translúcidas (deixa as megacidades e luzes brilharem por baixo)
            Material hubCloudMat = null;
            if (_cloudLayerShader == null)
                _cloudLayerShader = Resources.Load<Shader>("Shaders/Environment/PD_PlanetCloudLayer")
                                 ?? Shader.Find("PlanetDiscover/Environment/PlanetCloudLayer");
            if (_cloudLayerShader != null && _cloudsTex != null)
            {
                var cmat = new Material(_cloudLayerShader) { name = "Mat_PlanetaConfederado_Clouds" };
                cmat.SetTexture("_CloudMap", _cloudsTex);
                cmat.SetColor("_CloudTint", hubCloudTint);
                cmat.SetFloat("_Opacity", 0.36f);
                cmat.SetFloat("_Speed", hubCloudShear);
                cmat.SetFloat("_Ambient", hubAmbient);
                cmat.SetVector(PropSunWorldPos, new Vector4(SpaceOriginOffset.x, SpaceOriginOffset.y, SpaceOriginOffset.z, 1f));
                cmat.renderQueue = (int)RenderQueue.Transparent + 4;
                _spaceWorldOwnedMats.Add(cmat);
                hubCloudMat = cmat;

                var clouds = CreateMeshVisualObject($"PlanetCloudLayer_{hub.BodyId}", layerParent, GetOrCreateCachedSmoothSphereMesh(PlanetSphereLonSegments, PlanetSphereLatSegments), cmat);
                clouds.transform.localPosition = Vector3.zero;
                clouds.transform.localRotation = Quaternion.identity;
                clouds.transform.localScale = Vector3.one * (surfaceR * 2f * 1.032f);
                clouds.layer = pivot.gameObject.layer;
                clouds.GetComponent<MeshRenderer>().allowOcclusionWhenDynamic = false;
                RegisterPlanetCloudLayer(clouds.transform, hub);
            }

            // 5. Atmosfera AAA Dupla Camada: Halo Rayleigh Azul-Ciano + Corona Dourada Imperial
            Material hubAtmoInnerMat = null;
            Material hubAtmoGoldMat = null;
            if (_atmosphereShader != null)
            {
                hubAtmoInnerMat = BuildConfederatedAtmosphereShell(
                    layerParent,
                    $"PlanetAtmosphereInner_{hub.BodyId}",
                    surfaceR * 2f * 1.064f,
                    new Color(0.24f, 0.80f, 1.00f, 1.0f),
                    fresnelPower: 3.1f,
                    intensity: 1.28f,
                    queueOffset: 8,
                    planetRadius: surfaceR);
                hubAtmoGoldMat = BuildConfederatedAtmosphereShell(
                    layerParent,
                    $"PlanetAtmosphereCoronaGold_{hub.BodyId}",
                    surfaceR * 2f * 1.105f,
                    new Color(1.00f, 0.82f, 0.38f, 0.82f),
                    fresnelPower: 4.5f,
                    intensity: 0.72f,
                    queueOffset: 10,
                    planetRadius: surfaceR);
            }

            Vector3 sunNow = ResolveCurrentSunWorldPos();
            var hubInnerSync = new PlanetShaderSyncEntry
            {
                Pivot = pivot,
                TiltRoot = layerParent,
                SurfaceMat = surfaceMat,
                CloudMat = hubCloudMat,
                AtmoMat = hubAtmoInnerMat,
                SurfaceRadius = surfaceR,
                AtmosphereRadius = surfaceR * 1.064f
            };
            _planetShaderSyncEntries.Add(hubInnerSync);
            SyncSinglePlanetShaderUniforms(hubInnerSync, sunNow);

            if (hubAtmoGoldMat != null)
            {
                var hubGoldSync = new PlanetShaderSyncEntry
                {
                    Pivot = pivot,
                    TiltRoot = layerParent,
                    AtmoMat = hubAtmoGoldMat,
                    SurfaceRadius = surfaceR,
                    AtmosphereRadius = surfaceR * 1.105f
                };
                _planetShaderSyncEntries.Add(hubGoldSync);
                SyncSinglePlanetShaderUniforms(hubGoldSync, sunNow);
            }

            // 6. Anéis Orbitais de Trânsito da Confederação + Fragatas Mercantes 3D patrulhando a órbita alta!
            var skyBelt = new GameObject("ConfederatedOrbitalSkyBelt_3D");
            skyBelt.transform.SetParent(pivot, false);
            skyBelt.transform.localPosition = Vector3.zero;
            skyBelt.transform.localRotation = Quaternion.Euler(14f, 22f, -8f);
            BuildRingLine(skyBelt.transform, "ConfederatedSkyRing_GoldInner", surfaceR * 1.15f,
                new Color(1.00f, 0.84f, 0.36f, 0.56f), 4.2f);
            BuildRingLine(skyBelt.transform, "ConfederatedSkyRing_CyanOuter", surfaceR * 1.21f,
                new Color(0.26f, 0.90f, 1.00f, 0.44f), 2.8f);

            var frigatePrefab = Resources.Load<GameObject>(
                "Models/AureaNexo/Macro/vehicle_macro_imperial_merchant_frigate_spaceship_lowpoly_dark_metal_gold_trim_cyan_thrusters");
            if (frigatePrefab != null)
            {
                var trafficRing = new GameObject("ConfederatedOrbitalTraffic_3D");
                trafficRing.transform.SetParent(skyBelt.transform, false);
                var trafficSpinner = trafficRing.AddComponent<PlanetDiscover.Presentation.AureaNexo.AureaNexoAmbientSpinner>();
                trafficSpinner.DegreesPerSecond = 4.5f;
                const int frigateCount = 10;
                float beltR = surfaceR * 1.18f;
                float shipScale = Mathf.Max(1.4f, surfaceR * 0.016f);
                for (int fi = 0; fi < frigateCount; fi++)
                {
                    float ang = (fi / (float)frigateCount) * Mathf.PI * 2f;
                    float yOff = ((fi % 3) - 1) * (surfaceR * 0.025f);
                    var shipGo = Instantiate(frigatePrefab, trafficRing.transform);
                    shipGo.name = $"ConfederatedOrbitalFrigate_{fi:00}";
                    shipGo.transform.localPosition = new Vector3(Mathf.Cos(ang) * beltR, yOff, Mathf.Sin(ang) * beltR);
                    Vector3 tangent = new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                    shipGo.transform.localRotation = Quaternion.LookRotation(tangent, Vector3.up);
                    shipGo.transform.localScale = Vector3.one * shipScale;
                    hubLoader.ApplyAssetMaterials(shipGo, "vehicle_macro_imperial_merchant_frigate_spaceship_lowpoly_dark_metal_gold_trim_cyan_thrusters");
                    PrepareSpaceConstructionVisual(shipGo, pivot.gameObject.layer);
                }
            }

            return spinGroup.transform;
        }

        private Material BuildConfederatedAtmosphereShell(
            Transform parent,
            string name,
            float diameter,
            Color color,
            float fresnelPower,
            float intensity,
            int queueOffset,
            float planetRadius)
        {
            var amat = new Material(_atmosphereShader) { name = "Mat_" + name };
            amat.SetColor("_AtmosphereColor", color);
            amat.SetFloat("_FresnelPower", fresnelPower);
            amat.SetFloat("_Intensity", intensity);
            amat.SetVector(PropSunWorldPos, new Vector4(SpaceOriginOffset.x, SpaceOriginOffset.y, SpaceOriginOffset.z, 1f));
            if (amat.HasProperty(PropPlanetRadius)) amat.SetFloat(PropPlanetRadius, planetRadius);
            if (amat.HasProperty(PropAtmosphereRadius)) amat.SetFloat(PropAtmosphereRadius, diameter * 0.5f);
            amat.renderQueue = (int)RenderQueue.Transparent + queueOffset;
            _spaceWorldOwnedMats.Add(amat);
            var atmo = CreateMeshVisualObject(name, parent, GetOrCreateCachedSmoothSphereMesh(PlanetSphereLonSegments, PlanetSphereLatSegments), amat);
            atmo.transform.localPosition = Vector3.zero;
            atmo.transform.localRotation = Quaternion.identity;
            atmo.transform.localScale = Vector3.one * diameter;
            atmo.layer = parent.gameObject.layer;
            atmo.GetComponent<MeshRenderer>().allowOcclusionWhenDynamic = false;
            return amat;
        }

        private void PopulateConfederatedPlanetGlobalMegastructures(
            Transform spinGroup,
            float surfaceR,
            int layer,
            PlanetDiscover.Presentation.AureaNexo.AureaNexoAssetSlotLoader hubLoader)
        {
            var host = new GameObject("ConfederatedPlanet_Global3DCities");
            host.transform.SetParent(spinGroup, false);

            var catalog = new (string ResourcePath, string AssetKey, float TargetHeightRatio)[]
            {
                ("Models/AureaNexo/Macro/building_macro_central_citadel_conclave_gothic_gold_obsidian_giant_cyan_crystal_spire",
                 "building_macro_central_citadel_conclave_gothic_gold_obsidian_giant_cyan_crystal_spire", 0.115f),
                ("Models/AureaNexo/Macro/building_macro_astral_lyceum_rotunda_obsidian_gold_cosmic_purple_stained_glass_dome",
                 "building_macro_astral_lyceum_rotunda_obsidian_gold_cosmic_purple_stained_glass_dome", 0.082f),
                ("Models/AureaNexo/Macro/building_macro_imperial_trade_hall_gothic_arch_hangar_obsidian_gold_glass_roof",
                 "building_macro_imperial_trade_hall_gothic_arch_hangar_obsidian_gold_glass_roof", 0.072f),
                ("Models/AureaNexo/Macro/prop_macro_obelisk_pylon_obsidian_gold_frame_floating_glowing_cyan_crystal_spire",
                 "prop_macro_obelisk_pylon_obsidian_gold_frame_floating_glowing_cyan_crystal_spire", 0.088f),
                ("Models/AureaNexo/Buildings/building_conclave_citadel_north",
                 "building_conclave_citadel_north", 0.095f),
                ("Models/AureaNexo/Buildings/building_hydro_aether_forge",
                 "building_hydro_aether_forge", 0.078f),
                ("Models/AureaNexo/Buildings/building_noble_spire_house2",
                 "building_noble_spire_house2", 0.084f),
                ("Models/AureaNexo/Buildings/building_imperial_mansion_house3",
                 "building_imperial_mansion_house3", 0.070f),
            };

            var loadedPrefabs = new GameObject[catalog.Length];
            var measuredHeights = new float[catalog.Length];
            for (int c = 0; c < catalog.Length; c++)
            {
                loadedPrefabs[c] = Resources.Load<GameObject>(catalog[c].ResourcePath);
                if (loadedPrefabs[c] != null)
                {
                    // Estima altura base do prefab em espaço local para escalar proporcionalmente ao raio planetário
                    float maxExt = 1f;
                    foreach (var mf in loadedPrefabs[c].GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mf == null || mf.sharedMesh == null) continue;
                        var sz = mf.sharedMesh.bounds.size;
                        float h = Mathf.Max(sz.y, Mathf.Max(sz.x, sz.z) * 0.5f);
                        if (h > maxExt) maxExt = h;
                    }
                    measuredHeights[c] = Mathf.Max(0.5f, maxExt);
                }
            }

            // Distribuição Fibonacci esférica (64 clusters de megacidades em todas as latitudes — evita a coroa norte-equatorial)
            Vector3 crownDir = new Vector3(0.32f, 0.88f, 0.35f).normalized;
            const int totalStructures = 64;
            const float goldenAngle = 2.39996323f;

            for (int i = 0; i < totalStructures; i++)
            {
                float t = (i + 0.5f) / totalStructures;
                float y = 1f - 2f * t;
                // Mantém fora dos polos extremos (onde há pinçamento UV)
                y = Mathf.Clamp(y, -0.90f, 0.90f);
                float rHoriz = Mathf.Sqrt(Mathf.Max(0.001f, 1f - y * y));
                float theta = i * goldenAngle;
                Vector3 dir = new Vector3(Mathf.Cos(theta) * rHoriz, y, Mathf.Sin(theta) * rHoriz).normalized;

                // Evita sobreposição com a Coroa Imperial de Áurea-Nexo
                if (Vector3.Dot(dir, crownDir) > 0.92f) continue;

                int pick = i % catalog.Length;
                var prefab = loadedPrefabs[pick];
                if (prefab == null)
                {
                    for (int fb = 0; fb < loadedPrefabs.Length; fb++)
                    {
                        if (loadedPrefabs[fb] != null) { pick = fb; prefab = loadedPrefabs[fb]; break; }
                    }
                }
                if (prefab == null) continue;

                var inst = Instantiate(prefab, host.transform);
                inst.name = $"ConfedMegastructure_{i:00}_{catalog[pick].AssetKey}";
                // Afunda ~1.8% no globo para que a base da construção nunca flutue sobre a curvatura da esfera!
                inst.transform.localPosition = dir * (surfaceR * 0.982f);
                float yaw = (i * 53.7f) % 360f;
                inst.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir) * Quaternion.Euler(0f, yaw, 0f);

                float variation = 0.78f + ((i * 19) % 7) * 0.08f;
                float targetH = surfaceR * catalog[pick].TargetHeightRatio * variation;
                float scale = Mathf.Clamp(targetH / measuredHeights[pick], 0.05f, surfaceR * 0.25f);
                inst.transform.localScale = Vector3.one * scale;

                hubLoader.ApplyAssetMaterials(inst, catalog[pick].AssetKey);
                PrepareSpaceConstructionVisual(inst, layer);
            }
        }

        private static void PrepareSpaceConstructionVisual(GameObject root, int layer)
        {
            if (root == null) return;
            foreach (var col in root.GetComponentsInChildren<Collider>(true))
                SafeDestroy(col);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = true;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.allowOcclusionWhenDynamic = false;
                r.gameObject.layer = layer;
            }
            root.layer = layer;
        }
    }
}
