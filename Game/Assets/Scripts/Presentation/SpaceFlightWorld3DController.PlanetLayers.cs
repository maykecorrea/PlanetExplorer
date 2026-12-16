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
        private Shader _cloudLayerShader;
        private readonly System.Collections.Generic.List<Transform> _planetCloudLayers = new System.Collections.Generic.List<Transform>();

        private GameObject ReplaceWithSmoothPlanetSphere(GameObject meshObj, Transform pivot, CelestialBodyPhysicsState body, Material sourceMat, int idx, bool isCosmosGlb)
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = $"PlanetSurface_{body.BodyId}";
            SafeDestroy(sphere.GetComponent<Collider>());
            sphere.transform.SetParent(pivot, false);
            sphere.transform.localPosition = Vector3.zero;
            sphere.transform.localRotation = Quaternion.identity;
            sphere.transform.localScale = Vector3.one * (body.SurfaceRadius * 2f);
            sphere.layer = pivot.gameObject.layer;

            var mr = sphere.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.allowOcclusionWhenDynamic = false;
            mr.sharedMaterial = BuildSmoothPlanetSurfaceMaterial(sourceMat, body, idx, isCosmosGlb);

            if (meshObj != null && meshObj != sphere) SafeDestroy(meshObj);
            return sphere;
        }

        /// <summary>Superfície sempre com PD_RealisticPlanet quando disponível (UV esférico por direção), mantendo as texturas já escolhidas.</summary>
        private Material BuildSmoothPlanetSurfaceMaterial(Material sourceMat, CelestialBodyPhysicsState body, int idx, bool isCosmosGlb)
        {
            if (_realisticPlanetShader == null || !_realisticPlanetShader.isSupported)
                return sourceMat;

            Texture albedo = sourceMat != null ? (sourceMat.HasProperty("_BaseMap") ? sourceMat.GetTexture("_BaseMap") : sourceMat.mainTexture) : null;
            if (albedo == null) return sourceMat;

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
            // Nuvens agora ficam na camada própria acima da superfície (sombra leve projetada continua aqui).
            if (_cloudsTex != null) mat.SetTexture("_CloudMap", _cloudsTex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_BumpScale", 0.9f);
            mat.SetFloat("_CloudOpacity", 0.10f);
            mat.SetFloat("_AmbientSpace", PlanetVisualRules.AmbientFor(body.BodyId));
            mat.SetFloat("_AtmosphereIntensity", 0.35f);
            mat.SetVector("_SunWorldPos", new Vector4(SpaceOriginOffset.x, SpaceOriginOffset.y, SpaceOriginOffset.z, 1f));
            return mat;
        }

        private void BuildPlanetCloudAndAtmosphereLayers(Transform pivot, Transform surface, CelestialBodyPhysicsState body, int idx, bool isCosmosGlb)
        {
            // Gigantes gasosos já têm bandas de nuvens na própria textura: camada extra bem mais leve.
            bool gasGiant = body.GravityClass == CelestialGravityClass.GasGiant
                         || body.GravityClass == CelestialGravityClass.TitanicGasGiant
                         || body.GravityClass == CelestialGravityClass.IceGiant;

            if (_cloudLayerShader == null)
                _cloudLayerShader = Resources.Load<Shader>("Shaders/Environment/PD_PlanetCloudLayer")
                                 ?? Shader.Find("PlanetDiscover/Environment/PlanetCloudLayer");

            if (_cloudLayerShader != null && _cloudsTex != null)
            {
                var clouds = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                clouds.name = $"PlanetCloudLayer_{body.BodyId}";
                SafeDestroy(clouds.GetComponent<Collider>());
                clouds.transform.SetParent(pivot, false);
                clouds.transform.localPosition = Vector3.zero;
                clouds.transform.localScale = Vector3.one * (body.SurfaceRadius * 2f * PlanetCloudLayerScale);
                clouds.layer = pivot.gameObject.layer;
                var cmr = clouds.GetComponent<MeshRenderer>();
                cmr.shadowCastingMode = ShadowCastingMode.Off;
                cmr.receiveShadows = false;
                var cmat = new Material(_cloudLayerShader) { name = $"Mat_PlanetClouds_{body.BodyId}" };
                cmat.SetTexture("_CloudMap", _cloudsTex);
                cmat.SetFloat("_Opacity", gasGiant ? 0.32f : 0.92f);
                cmat.SetVector("_SunWorldPos", new Vector4(SpaceOriginOffset.x, SpaceOriginOffset.y, SpaceOriginOffset.z, 1f));
                cmat.renderQueue = (int)RenderQueue.Transparent + 4;
                cmr.sharedMaterial = cmat;
                _planetCloudLayers.Add(clouds.transform);
            }

            if (_atmosphereShader != null)
            {
                var atmo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                atmo.name = $"PlanetAtmosphereHalo_{body.BodyId}";
                SafeDestroy(atmo.GetComponent<Collider>());
                atmo.transform.SetParent(pivot, false);
                atmo.transform.localPosition = Vector3.zero;
                atmo.transform.localScale = Vector3.one * (body.SurfaceRadius * 2f * PlanetAtmosphereLayerScale);
                atmo.layer = pivot.gameObject.layer;
                var amr = atmo.GetComponent<MeshRenderer>();
                amr.shadowCastingMode = ShadowCastingMode.Off;
                amr.receiveShadows = false;
                var amat = new Material(_atmosphereShader) { name = $"Mat_PlanetAtmosphere_{body.BodyId}" };
                bool terra = TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(body.BodyId);
                amat.SetColor("_AtmosphereColor", terra ? new Color(0.36f, 0.70f, 1.0f, 1f) : new Color(0.42f, 0.74f, 1.0f, 1f));
                amat.SetFloat("_FresnelPower", 3.6f);
                amat.SetFloat("_Intensity", gasGiant ? 0.75f : 1.0f);
                amat.SetVector("_SunWorldPos", new Vector4(SpaceOriginOffset.x, SpaceOriginOffset.y, SpaceOriginOffset.z, 1f));
                amat.renderQueue = (int)RenderQueue.Transparent + 8;
                amr.sharedMaterial = amat;
            }
        }

        /// <summary>Nuvens giram um pouco mais rápido que a superfície (deriva atmosférica).</summary>
        private void TickPlanetCloudLayers(float dt)
        {
            for (int i = 0; i < _planetCloudLayers.Count; i++)
            {
                var t = _planetCloudLayers[i];
                if (t != null) t.Rotate(Vector3.up, 11.5f * dt, Space.Self);
            }
        }
    }
}
