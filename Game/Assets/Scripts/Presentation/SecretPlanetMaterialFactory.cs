using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Fábrica ÚNICA de materiais AAA do Planeta Secreto ("Santuário do Éter").
    /// Garante a REGRA OBRIGATÓRIA Exterior = Interior:
    /// tanto a esfera fraturada vista do espaço (StarMapRenderer) quanto o futuro terreno/rochas/altar
    /// do interior do planeta carregam exatamente o MESMO kit de 7 texturas de SecretPlanetBiomeRegistry.
    /// </summary>
    public static class SecretPlanetMaterialFactory
    {
        public static Material CreateExteriorMaterial(Transform sunRef, Material fallbackLit = null)
        {
            return BuildSurfaceMaterial(useWorldSpaceTriplanar: false, sunRef: sunRef, fallbackLit: fallbackLit);
        }

        /// <summary>
        /// Material compartilhado pronto para o mapa INTERIOR do Planeta Secreto (chão fraturado, falésias,
        /// rochas e abismos de éter). Reutiliza 100% das mesmas texturas do exterior em modo World-Space Triplanar!
        /// </summary>
        public static Material CreateInteriorTerrainMaterial(Material fallbackLit = null)
        {
            return BuildSurfaceMaterial(useWorldSpaceTriplanar: true, sunRef: null, fallbackLit: fallbackLit);
        }

        private static Material BuildSurfaceMaterial(bool useWorldSpaceTriplanar, Transform sunRef, Material fallbackLit)
        {
            var shader = Resources.Load<Shader>(SecretPlanetBiomeRegistry.SurfaceShaderResourcePath)
                      ?? Shader.Find("PlanetDiscover/Environment/SecretPlanetAether");

            var crustAlbedo = Resources.Load<Texture2D>(SecretPlanetBiomeRegistry.CrustAlbedoPath);
            var crustNormal = Resources.Load<Texture2D>(SecretPlanetBiomeRegistry.CrustNormalPath);
            var crustMask = Resources.Load<Texture2D>(SecretPlanetBiomeRegistry.CrustMaskPath);
            var plasmaCore = Resources.Load<Texture2D>(SecretPlanetBiomeRegistry.PlasmaCorePath);
            var flowEnergy = Resources.Load<Texture2D>(SecretPlanetBiomeRegistry.FlowEnergyPath);
            var cavityMask = Resources.Load<Texture2D>(SecretPlanetBiomeRegistry.ExteriorCavityMaskPath);

            if (shader != null)
            {
                var mat = new Material(shader)
                {
                    name = useWorldSpaceTriplanar ? "Mat_SecretPlanet_InteriorTerrain" : "Mat_SecretPlanet_ExteriorAether"
                };

                if (crustAlbedo != null) mat.SetTexture("_BaseMap", crustAlbedo);
                if (crustNormal != null) mat.SetTexture("_BumpMap", crustNormal);
                if (crustMask != null) mat.SetTexture("_CrustMaskMap", crustMask);
                if (plasmaCore != null) mat.SetTexture("_PlasmaMap", plasmaCore);
                if (flowEnergy != null) mat.SetTexture("_FlowMap", flowEnergy);
                if (!useWorldSpaceTriplanar && cavityMask != null) mat.SetTexture("_CavityMaskMap", cavityMask);

                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_BumpScale", useWorldSpaceTriplanar ? 1.25f : 1.40f);
                mat.SetFloat("_UseWorldSpaceTriplanar", useWorldSpaceTriplanar ? 1.0f : 0.0f);
                mat.SetFloat("_CrustTiling", useWorldSpaceTriplanar ? 1.15f : 1.55f);
                mat.SetFloat("_PlasmaTiling", useWorldSpaceTriplanar ? 0.85f : 1.15f);
                mat.SetFloat("_PlasmaFlowSpeed", 0.085f);
                mat.SetFloat("_FlowStreakSpeed", 0.145f);
                mat.SetColor("_PlasmaEmissionTint", new Color(1.38f, 0.94f, 1.18f, 1f));
                mat.SetFloat("_CoreEmissionStrength", useWorldSpaceTriplanar ? 1.95f : 2.95f);
                mat.SetFloat("_CrackEmissionStrength", useWorldSpaceTriplanar ? 1.45f : 1.75f);
                mat.SetFloat("_PulseAmplitude", 0.16f);
                mat.SetFloat("_PulseFrequency", 1.45f);
                mat.SetFloat("_Metallic", 0.18f);
                mat.SetFloat("_SmoothnessScale", 0.88f);
                mat.SetColor("_AtmosphereColor", new Color(0.76f, 0.42f, 1.00f, 1f));
                mat.SetFloat("_AtmospherePower", 3.0f);
                mat.SetFloat("_AtmosphereIntensity", useWorldSpaceTriplanar ? 0.35f : 1.32f);
                mat.SetFloat("_AmbientSpace", useWorldSpaceTriplanar ? 0.24f : 0.13f);

                Vector3 sunPos = sunRef != null ? sunRef.position : new Vector3(40f, 65f, 35f);
                mat.SetVector("_SunWorldPos", new Vector4(sunPos.x, sunPos.y, sunPos.z, 1f));
                return mat;
            }

            // Fallback seguro para URP/Lit mantendo exatamente as mesmas texturas compartilhadas
            Shader litShader = fallbackLit != null
                ? fallbackLit.shader
                : (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            var fb = new Material(litShader) { name = "Mat_SecretPlanet_LitFallback" };
            if (crustAlbedo != null)
            {
                fb.SetTexture("_BaseMap", crustAlbedo);
                fb.mainTexture = crustAlbedo;
            }
            if (crustNormal != null)
            {
                fb.EnableKeyword("_NORMALMAP");
                fb.SetTexture("_BumpMap", crustNormal);
                fb.SetFloat("_BumpScale", 1.25f);
            }
            if (plasmaCore != null)
            {
                fb.EnableKeyword("_EMISSION");
                fb.SetTexture("_EmissionMap", plasmaCore);
                fb.SetColor("_EmissionColor", new Color(1.1f, 0.72f, 1.0f, 1f));
            }
            fb.SetFloat("_Metallic", 0.18f);
            fb.SetFloat("_Smoothness", 0.55f);
            return fb;
        }

        public static Material CreatePlasmaRibbonMaterial(float scrollSpeedU = 0.16f, float intensity = 2.05f)
        {
            var tex = Resources.Load<Texture2D>(SecretPlanetBiomeRegistry.PlasmaRibbonPath);
            return BuildRibbonOrRingMaterial(
                "Mat_SecretPlanet_PlasmaRibbon",
                tex,
                new Color(1.18f, 0.96f, 1.12f, 0.92f),
                scrollSpeedU,
                intensity,
                pulseAmp: 0.14f,
                pulseFreq: 1.85f);
        }

        public static Material CreateOrbitalRingMaterial(float intensity = 1.75f)
        {
            var tex = Resources.Load<Texture2D>(SecretPlanetBiomeRegistry.OrbitalRingPath);
            return BuildRibbonOrRingMaterial(
                "Mat_SecretPlanet_OrbitalRing",
                tex,
                new Color(0.95f, 1.05f, 1.12f, 0.88f),
                scrollSpeedU: 0f,
                intensity: intensity,
                pulseAmp: 0.08f,
                pulseFreq: 1.15f);
        }

        private static Material BuildRibbonOrRingMaterial(
            string matName,
            Texture2D tex,
            Color tint,
            float scrollSpeedU,
            float intensity,
            float pulseAmp,
            float pulseFreq)
        {
            var shader = Resources.Load<Shader>(SecretPlanetBiomeRegistry.RibbonShaderResourcePath)
                      ?? Shader.Find("PlanetDiscover/Environment/SecretPlanetRibbon");
            if (shader != null)
            {
                var mat = new Material(shader) { name = matName };
                if (tex != null) mat.SetTexture("_BaseMap", tex);
                mat.SetColor("_TintColor", tint);
                mat.SetFloat("_ScrollSpeedU", scrollSpeedU);
                mat.SetFloat("_ScrollSpeedV", 0f);
                mat.SetFloat("_Intensity", intensity);
                mat.SetFloat("_PulseAmp", pulseAmp);
                mat.SetFloat("_PulseFreq", pulseFreq);
                return mat;
            }

            var fallbackShader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var fb = new Material(fallbackShader) { name = matName + "_Fallback" };
            if (tex != null) fb.mainTexture = tex;
            fb.color = tint;
            fb.renderQueue = (int)RenderQueue.Transparent + 10;
            return fb;
        }

        /// <summary>
        /// Constrói uma faixa cilíndrica aberta com UVs limpos 0..1 para envolver o Planeta Secreto
        /// com a textura Cosmic_plasma_flame_ribbon (reutilizável também em auroras no interior!).
        /// </summary>
        public static Mesh BuildOpenCylinderRibbonMesh(float radius = 1.24f, float height = 0.68f, int segments = 48)
        {
            int seg = Mathf.Max(16, segments);
            var verts = new Vector3[(seg + 1) * 2];
            var uvs = new Vector2[(seg + 1) * 2];
            var normals = new Vector3[(seg + 1) * 2];
            var tris = new int[seg * 6];
            float halfH = height * 0.5f;

            for (int i = 0; i <= seg; i++)
            {
                float u = i / (float)seg;
                float ang = u * Mathf.PI * 2f;
                float cx = Mathf.Cos(ang);
                float cz = Mathf.Sin(ang);
                Vector3 n = new Vector3(cx, 0f, cz);

                verts[i * 2] = new Vector3(cx * radius, -halfH, cz * radius);
                verts[i * 2 + 1] = new Vector3(cx * radius, halfH, cz * radius);
                normals[i * 2] = n;
                normals[i * 2 + 1] = n;
                uvs[i * 2] = new Vector2(u * 2f, 0f);
                uvs[i * 2 + 1] = new Vector2(u * 2f, 1f);

                if (i < seg)
                {
                    int b = i * 2;
                    int ti = i * 6;
                    tris[ti] = b;
                    tris[ti + 1] = b + 1;
                    tris[ti + 2] = b + 2;
                    tris[ti + 3] = b + 2;
                    tris[ti + 4] = b + 1;
                    tris[ti + 5] = b + 3;
                }
            }

            var mesh = new Mesh { name = "SecretPlanet_PlasmaRibbonBand" };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
