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

        /// <summary>
        /// Constrói o <b>Planeta Confederado Galáctico</b> (<c>hub_aurea_nexo</c>) em nível AAA:
        /// - Esfera planetária 2K Ecumenópole (<c>planet_confederado_galactico_{albedo,normal,emissive}</c>) com luzes urbanas dourado/ciano no lado noturno;
        /// - 60+ construções 3D reais de Áurea-Nexo (Cidadelas, Liceus, Hangares, Obeliscos, Torres Nobres e Forjas) ancoradas nas normais esféricas por todo o globo + Coroa Estelar Orbital macro no topo;
        /// - Anel de tráfego orbital com fragatas mercantes imperiais 3D;
        /// - Atmosfera multicamada AAA (nuvens em deriva + halo Rayleigh azul-ciano + corona imperial dourada + anéis orbitais luminosos).
        /// </summary>
        private Transform BuildConfederatedGalacticPlanet3D(
            Transform pivot,
            CelestialBodyPhysicsState hub,
            PlanetDiscover.Presentation.AureaNexo.AureaNexoAssetSlotLoader hubLoader)
        {
            float surfaceR = Mathf.Max(40f, hub.SurfaceRadius);
            var spinGroup = new GameObject("PlanetaConfederadoGalactico_SpinGroup");
            spinGroup.transform.SetParent(pivot, false);
            spinGroup.transform.localPosition = Vector3.zero;
            spinGroup.transform.localRotation = Quaternion.identity;

            // 1. Esfera planetária lisa com texturas PBR 2K exclusivas da Ecumenópole Confederada
            string prefix = PlanetDiscover.Core.World.AureaNexoWorldData.ConfederatedPlanetTexturePrefix;
            var albedo = Resources.Load<Texture2D>($"{prefix}_albedo")
                      ?? Resources.Load<Texture2D>($"{prefix}_tex")
                      ?? Resources.Load<Texture2D>("Textures/Planets/planet_3_albedo");
            var normal = Resources.Load<Texture2D>($"{prefix}_normal")
                      ?? Resources.Load<Texture2D>("Textures/Planets/planet_3_normal");
            var emissive = Resources.Load<Texture2D>($"{prefix}_emissive")
                        ?? Resources.Load<Texture2D>("Textures/Planets/planet_3_emissive");

            var surfaceSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            surfaceSphere.name = $"PlanetSurface_{hub.BodyId}";
            SafeDestroy(surfaceSphere.GetComponent<Collider>());
            surfaceSphere.transform.SetParent(spinGroup.transform, false);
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
                surfaceMat.SetFloat("_CloudOpacity", 0.08f);
                surfaceMat.SetFloat("_SmoothnessScale", 0.95f);
                surfaceMat.SetFloat("_Metallic", 0.14f);
                surfaceMat.SetFloat("_Saturation", 1.12f);
                surfaceMat.SetFloat("_Contrast", 1.08f);
                surfaceMat.SetColor("_AtmosphereColor", new Color(0.28f, 0.82f, 1.00f, 1f));
                surfaceMat.SetFloat("_AtmospherePower", 3.1f);
                surfaceMat.SetFloat("_AtmosphereIntensity", 0.72f);
                surfaceMat.SetFloat("_AmbientSpace", PlanetVisualRules.AmbientFor(hub.BodyId));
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
                var clouds = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                clouds.name = $"PlanetCloudLayer_{hub.BodyId}";
                SafeDestroy(clouds.GetComponent<Collider>());
                clouds.transform.SetParent(pivot, false);
                clouds.transform.localPosition = Vector3.zero;
                clouds.transform.localScale = Vector3.one * (surfaceR * 2f * 1.032f);
                clouds.layer = pivot.gameObject.layer;
                var cmr = clouds.GetComponent<MeshRenderer>();
                cmr.shadowCastingMode = ShadowCastingMode.Off;
                cmr.receiveShadows = false;
                cmr.allowOcclusionWhenDynamic = false;
                var cmat = new Material(_cloudLayerShader) { name = "Mat_PlanetaConfederado_Clouds" };
                cmat.SetTexture("_CloudMap", _cloudsTex);
                cmat.SetFloat("_Opacity", 0.36f);
                cmat.SetVector("_SunWorldPos", new Vector4(SpaceOriginOffset.x, SpaceOriginOffset.y, SpaceOriginOffset.z, 1f));
                cmat.renderQueue = (int)RenderQueue.Transparent + 4;
                cmr.sharedMaterial = cmat;
                _planetCloudLayers.Add(clouds.transform);
            }

            // 5. Atmosfera AAA Dupla Camada: Halo Rayleigh Azul-Ciano + Corona Dourada Imperial
            if (_atmosphereShader != null)
            {
                BuildConfederatedAtmosphereShell(
                    pivot,
                    $"PlanetAtmosphereInner_{hub.BodyId}",
                    surfaceR * 2f * 1.064f,
                    new Color(0.24f, 0.80f, 1.00f, 1.0f),
                    fresnelPower: 3.1f,
                    intensity: 1.28f,
                    queueOffset: 8);
                BuildConfederatedAtmosphereShell(
                    pivot,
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
            Transform pivot,
            string name,
            float diameter,
            Color color,
            float fresnelPower,
            float intensity,
            int queueOffset)
        {
            var atmo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            atmo.name = name;
            SafeDestroy(atmo.GetComponent<Collider>());
            atmo.transform.SetParent(pivot, false);
            atmo.transform.localPosition = Vector3.zero;
            atmo.transform.localScale = Vector3.one * diameter;
            atmo.layer = pivot.gameObject.layer;
            var amr = atmo.GetComponent<MeshRenderer>();
            amr.shadowCastingMode = ShadowCastingMode.Off;
            amr.receiveShadows = false;
            amr.allowOcclusionWhenDynamic = false;
            var amat = new Material(_atmosphereShader) { name = "Mat_" + name };
            amat.SetColor("_AtmosphereColor", color);
            amat.SetFloat("_FresnelPower", fresnelPower);
            amat.SetFloat("_Intensity", intensity);
            amat.SetVector("_SunWorldPos", new Vector4(SpaceOriginOffset.x, SpaceOriginOffset.y, SpaceOriginOffset.z, 1f));
            amat.renderQueue = (int)RenderQueue.Transparent + queueOffset;
            amr.sharedMaterial = amat;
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
