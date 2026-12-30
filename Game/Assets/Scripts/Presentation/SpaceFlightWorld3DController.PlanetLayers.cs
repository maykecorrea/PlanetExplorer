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

        private Shader _cloudLayerShader;
        private readonly System.Collections.Generic.List<PlanetCloudLayerEntry> _planetCloudLayers = new System.Collections.Generic.List<PlanetCloudLayerEntry>();

        private void ClearPlanetCloudLayers()
        {
            _planetCloudLayers.Clear();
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

        private GameObject ReplaceWithSmoothPlanetSphere(GameObject meshObj, Transform pivot, CelestialBodyPhysicsState body, Material sourceMat, int idx, bool isCosmosGlb)
        {
            var surfaceMat = BuildSmoothPlanetSurfaceMaterial(sourceMat, body, idx, isCosmosGlb);
            Transform tiltRoot = GetOrCreatePlanetAxialTiltRoot(pivot, body);
            Transform surfaceParent = tiltRoot != null ? tiltRoot : pivot;
            var sphere = CreateMeshVisualObject($"PlanetSurface_{body.BodyId}", surfaceParent, GetOrCreateCachedSmoothSphereMesh(PlanetSphereLonSegments, PlanetSphereLatSegments), surfaceMat);
            sphere.transform.localPosition = Vector3.zero;
            sphere.transform.localRotation = Quaternion.identity;
            sphere.transform.localScale = Vector3.one * (body.SurfaceRadius * 2f);
            sphere.layer = pivot.gameObject.layer;

            var mr = sphere.GetComponent<MeshRenderer>();
            mr.allowOcclusionWhenDynamic = false;

            if (meshObj != null && meshObj != sphere) SafeDestroy(meshObj);
            return sphere;
        }

        /// <summary>Superfície sempre com PD_RealisticPlanet 4K (UV esférico seamless + normal 1:1 + micro-relevo orbital).</summary>
        private Material BuildSmoothPlanetSurfaceMaterial(Material sourceMat, CelestialBodyPhysicsState body, int idx, bool isCosmosGlb)
        {
            if (_realisticPlanetShader == null || !_realisticPlanetShader.isSupported)
                return sourceMat;

            Texture albedo = sourceMat != null ? (sourceMat.HasProperty("_BaseMap") ? sourceMat.GetTexture("_BaseMap") : sourceMat.mainTexture) : null;
            if (albedo == null) return sourceMat;

            var profile = GetSpacePlanetVisualProfile(idx, body.GravityClass);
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
            if (_cloudsTex != null) mat.SetTexture("_CloudMap", _cloudsTex);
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
            mat.SetVector("_SunWorldPos", new Vector4(SpaceOriginOffset.x, SpaceOriginOffset.y, SpaceOriginOffset.z, 1f));
            _spaceWorldOwnedMats.Add(mat);
            return mat;
        }

        private void BuildPlanetCloudAndAtmosphereLayers(Transform pivot, Transform surface, CelestialBodyPhysicsState body, int idx, bool isCosmosGlb)
        {
            var profile = GetSpacePlanetVisualProfile(idx, body.GravityClass);
            Transform tiltRoot = GetOrCreatePlanetAxialTiltRoot(pivot, body);
            Transform layerParent = tiltRoot != null ? tiltRoot : pivot;
            if (surface != null && surface != tiltRoot && surface != pivot && surface.parent != layerParent)
            {
                surface.SetParent(layerParent, false);
            }

            float cloudShear = profile.CloudSpeed * 0.08f * (body.IsRetrograde ? -1f : 1f);
            float ambient = PlanetVisualRules.AmbientFor(body.BodyId);

            if (_cloudLayerShader == null)
                _cloudLayerShader = Resources.Load<Shader>("Shaders/Environment/PD_PlanetCloudLayer")
                                 ?? Shader.Find("PlanetDiscover/Environment/PlanetCloudLayer");

            if (_cloudLayerShader != null && _cloudsTex != null && profile.CloudLayerOpacity > 0.05f)
            {
                var cmat = new Material(_cloudLayerShader) { name = $"Mat_PlanetClouds_{body.BodyId}" };
                cmat.SetTexture("_CloudMap", _cloudsTex);
                cmat.SetColor("_CloudTint", profile.CloudTint);
                cmat.SetFloat("_Opacity", profile.CloudLayerOpacity);
                cmat.SetFloat("_Speed", cloudShear);
                cmat.SetFloat("_Ambient", ambient);
                cmat.SetVector("_SunWorldPos", new Vector4(SpaceOriginOffset.x, SpaceOriginOffset.y, SpaceOriginOffset.z, 1f));
                cmat.renderQueue = (int)RenderQueue.Transparent + 4;
                _spaceWorldOwnedMats.Add(cmat);

                var clouds = CreateMeshVisualObject($"PlanetCloudLayer_{body.BodyId}", layerParent, GetOrCreateCachedSmoothSphereMesh(PlanetSphereLonSegments, PlanetSphereLatSegments), cmat);
                clouds.transform.localPosition = Vector3.zero;
                clouds.transform.localRotation = Quaternion.identity;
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
                amat.SetVector("_SunWorldPos", new Vector4(SpaceOriginOffset.x, SpaceOriginOffset.y, SpaceOriginOffset.z, 1f));
                amat.renderQueue = (int)RenderQueue.Transparent + 8;
                _spaceWorldOwnedMats.Add(amat);

                var atmo = CreateMeshVisualObject($"PlanetAtmosphereHalo_{body.BodyId}", layerParent, GetOrCreateCachedSmoothSphereMesh(PlanetSphereLonSegments, PlanetSphereLatSegments), amat);
                atmo.transform.localPosition = Vector3.zero;
                atmo.transform.localRotation = Quaternion.identity;
                atmo.transform.localScale = Vector3.one * (body.SurfaceRadius * 2f * PlanetAtmosphereLayerScale);
                atmo.layer = pivot.gameObject.layer;
                atmo.GetComponent<MeshRenderer>().allowOcclusionWhenDynamic = false;
            }
        }

        /// <summary>Nuvens giram de forma diferencial (sempre mais rápido que a superfície, no mesmo sentido e eixo inclinado).</summary>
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
                surfaceMat.SetVector("_SunWorldPos", new Vector4(SpaceOriginOffset.x, SpaceOriginOffset.y, SpaceOriginOffset.z, 1f));
            }
            else
            {
                var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? _litTemplate?.shader ?? Shader.Find("Standard");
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
                cmat.SetVector("_SunWorldPos", new Vector4(SpaceOriginOffset.x, SpaceOriginOffset.y, SpaceOriginOffset.z, 1f));
                cmat.renderQueue = (int)RenderQueue.Transparent + 4;
                _spaceWorldOwnedMats.Add(cmat);

                var clouds = CreateMeshVisualObject($"PlanetCloudLayer_{hub.BodyId}", layerParent, GetOrCreateCachedSmoothSphereMesh(PlanetSphereLonSegments, PlanetSphereLatSegments), cmat);
                clouds.transform.localPosition = Vector3.zero;
                clouds.transform.localRotation = Quaternion.identity;
                clouds.transform.localScale = Vector3.one * (surfaceR * 2f * 1.032f);
                clouds.layer = pivot.gameObject.layer;
                clouds.GetComponent<MeshRenderer>().allowOcclusionWhenDynamic = false;
                RegisterPlanetCloudLayer(clouds.transform, hub);
            }

            // 5. Atmosfera AAA Dupla Camada: Halo Rayleigh Azul-Ciano + Corona Dourada Imperial
            if (_atmosphereShader != null)
            {
                BuildConfederatedAtmosphereShell(
                    layerParent,
                    $"PlanetAtmosphereInner_{hub.BodyId}",
                    surfaceR * 2f * 1.064f,
                    new Color(0.24f, 0.80f, 1.00f, 1.0f),
                    fresnelPower: 3.1f,
                    intensity: 1.28f,
                    queueOffset: 8);
                BuildConfederatedAtmosphereShell(
                    layerParent,
                    $"PlanetAtmosphereCoronaGold_{hub.BodyId}",
                    surfaceR * 2f * 1.105f,
                    new Color(1.00f, 0.82f, 0.38f, 0.82f),
                    fresnelPower: 4.5f,
                    intensity: 0.72f,
                    queueOffset: 10);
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

        private void BuildConfederatedAtmosphereShell(
            Transform parent,
            string name,
            float diameter,
            Color color,
            float fresnelPower,
            float intensity,
            int queueOffset)
        {
            var amat = new Material(_atmosphereShader) { name = "Mat_" + name };
            amat.SetColor("_AtmosphereColor", color);
            amat.SetFloat("_FresnelPower", fresnelPower);
            amat.SetFloat("_Intensity", intensity);
            amat.SetVector("_SunWorldPos", new Vector4(SpaceOriginOffset.x, SpaceOriginOffset.y, SpaceOriginOffset.z, 1f));
            amat.renderQueue = (int)RenderQueue.Transparent + queueOffset;
            _spaceWorldOwnedMats.Add(amat);

            var atmo = CreateMeshVisualObject(name, parent, GetOrCreateCachedSmoothSphereMesh(PlanetSphereLonSegments, PlanetSphereLatSegments), amat);
            atmo.transform.localPosition = Vector3.zero;
            atmo.transform.localRotation = Quaternion.identity;
            atmo.transform.localScale = Vector3.one * diameter;
            atmo.layer = parent.gameObject.layer;
            atmo.GetComponent<MeshRenderer>().allowOcclusionWhenDynamic = false;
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
