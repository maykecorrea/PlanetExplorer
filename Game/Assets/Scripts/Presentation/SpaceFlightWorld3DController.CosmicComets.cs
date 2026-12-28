using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Cometas Cósmicos 3D AAA voando pelo Universo (núcleo de pedra preta vulcânica real + 5 camadas visuais GPU):
    /// 1. Núcleo de Pedra Preta Vulcânica (<c>space_comet_black_rock.fbx</c> / <c>prop_basalt_boulder.fbx</c>)
    ///    com shader <c>PD_CosmicCometRock.shader</c> (obsidiana negra, fissuras incandescentes e arco térmico frontal)
    /// 2. Coma &amp; Arco de Choque Volumétrico em 4 planos estrelados (<c>VFX_CosmicCometPlume.shader</c>)
    /// 3. Cauda Dupla Astronômica: Fita de Plasma Iônico brilhante + Fita Larga de Poeira/Vapor Cósmico
    /// 4. Emissor GPU de faíscas incandescentes e estilhaços em World Space
    /// 5. PointLight dinâmico iluminando a nave e planetas quando o cometa cruza próximo.
    /// Colisão física com a nave causa exatamente 25% do Escudo Máximo ou 25% da Vida Máxima do Casco!
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        public const string CometRockModelResource = "Models/SpaceCombat/space_comet_black_rock";
        public const string CometFallbackRockModelResource = "Models/Stage01Props/prop_basalt_boulder";
        public const string CometRockAlbedoResource = "Textures/VFX/vfx_comet_black_rock_albedo";
        public const string CometRockNormalResource = "Textures/VFX/vfx_comet_black_rock_normal";
        public const string CometRockFissuresResource = "Textures/VFX/vfx_comet_black_rock_fissures";
        public const string CometRockShaderResource = "Shaders/VFX/PD_CosmicCometRock";
        public const string CometPlumeShaderResource = "Shaders/VFX/VFX_CosmicCometPlume";

        private sealed class CometVisualRig
        {
            public SpaceCometPhysicsBody Body;
            public Transform Root;
            public Transform RockPivot;
            public Transform PlumePivot;
            public Material RockMaterial;
            public TrailRenderer IonTail;
            public TrailRenderer DustTail;
            public ParticleSystem DebrisParticles;
            public Light ComaLight;
        }

        private readonly List<CometVisualRig> _cometVisuals = new List<CometVisualRig>(28);
        private GameObject _cachedCometBlackRockPrefab;
        private GameObject _cachedCometBasaltPrefab;
        private bool _loadedCometPrefabs;
        private Mesh _cometStarPlumeMesh;
        private Texture2D _cometRockAlbedoTex;
        private Texture2D _cometRockNormalTex;
        private Texture2D _cometRockFissuresTex;
        private Shader _cometRockShader;
        private Shader _cometPlumeShader;
        private Material _cometDustTailMat;
        private readonly Dictionary<SpaceCometArchetype, Material> _cometPlumeMats =
            new Dictionary<SpaceCometArchetype, Material>();

        public int SpawnedCometCount => _cometVisuals.Count;
        public float CometImpactFlashTimer { get; private set; }
        public int TotalCometImpactsReceived { get; private set; }

        private void EnsureCosmicCometAssets()
        {
            EnsureSculptedMissileAssets();
            EnsureSpaceOrdnanceAssets();

            if (!_loadedCometPrefabs)
            {
                _loadedCometPrefabs = true;
                _cachedCometBlackRockPrefab = Resources.Load<GameObject>(CometRockModelResource);
                _cachedCometBasaltPrefab = Resources.Load<GameObject>(CometFallbackRockModelResource);
            }

            if (_cometRockAlbedoTex == null)
                _cometRockAlbedoTex = Resources.Load<Texture2D>(CometRockAlbedoResource);
            if (_cometRockNormalTex == null)
                _cometRockNormalTex = Resources.Load<Texture2D>(CometRockNormalResource);
            if (_cometRockFissuresTex == null)
                _cometRockFissuresTex = Resources.Load<Texture2D>(CometRockFissuresResource);
            if (_cometRockShader == null)
                _cometRockShader = Resources.Load<Shader>(CometRockShaderResource)
                                ?? Shader.Find("PlanetDiscover/VFX/CosmicCometRock")
                                ?? Shader.Find("Universal Render Pipeline/Lit")
                                ?? Shader.Find("Standard");
            if (_cometPlumeShader == null)
                _cometPlumeShader = Resources.Load<Shader>(CometPlumeShaderResource)
                                 ?? Shader.Find("PlanetDiscover/VFX/CosmicCometPlume")
                                 ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                                 ?? Shader.Find("Sprites/Default");

            if (_cometStarPlumeMesh == null)
                _cometStarPlumeMesh = BuildCometStarPlumeMesh("CosmicCometStarPlumeMesh", frontLead: 1.55f, tailLength: 14.5f, width: 4.4f);

            if (_cometDustTailMat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                      ?? Shader.Find("Particles/Standard Unlit")
                      ?? Shader.Find("Sprites/Default");
                _cometDustTailMat = new Material(sh) { name = "Mat_CosmicCometDustTail" };
                var softTex = CreateSoftSpaceDustTexture();
                _cometDustTailMat.mainTexture = softTex;
                if (_cometDustTailMat.HasProperty("_BaseMap")) _cometDustTailMat.SetTexture("_BaseMap", softTex);
                if (_cometDustTailMat.HasProperty("_BaseColor")) _cometDustTailMat.SetColor("_BaseColor", Color.white);
                if (_cometDustTailMat.HasProperty("_Surface")) _cometDustTailMat.SetFloat("_Surface", 1f);
                if (_cometDustTailMat.HasProperty("_Blend")) _cometDustTailMat.SetFloat("_Blend", 2f);
                _cometDustTailMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                _cometDustTailMat.SetInt("_DstBlend", (int)BlendMode.One);
                _cometDustTailMat.SetInt("_ZWrite", 0);
                _cometDustTailMat.renderQueue = (int)RenderQueue.Transparent + 19;
            }
        }

        private Material GetOrCreateCometPlumeMat(SpaceCometArchetype archetype)
        {
            if (_cometPlumeMats.TryGetValue(archetype, out var existing) && existing != null)
                return existing;

            GetCometPalette(archetype, out Color headHdr, out Color tailHdr, out _, out _, out _);
            var mat = new Material(_cometPlumeShader) { name = $"Mat_CosmicCometPlume_{archetype}" };
            var flameTex = Resources.Load<Texture2D>(MissileFlameTexResource) ?? CreateSoftSpaceDustTexture();
            var noiseTex = Resources.Load<Texture2D>("Textures/VFX/vfx_03b_fluid_wisps") ?? flameTex;
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", flameTex);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", flameTex);
            if (mat.HasProperty("_NoiseTex")) mat.SetTexture("_NoiseTex", noiseTex);
            if (mat.HasProperty("_HeadColor")) mat.SetColor("_HeadColor", headHdr);
            if (mat.HasProperty("_TailColor")) mat.SetColor("_TailColor", tailHdr);
            if (mat.HasProperty("_ScrollSpeed")) mat.SetFloat("_ScrollSpeed", archetype == SpaceCometArchetype.SolarFire ? 3.2f : 2.5f);
            if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", 2.25f);
            if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", 0.96f);

            _cometPlumeMats[archetype] = mat;
            return mat;
        }

        private Material CreateCometBlackRockMaterial(SpaceCometArchetype archetype)
        {
            GetCometPalette(archetype, out Color bowHdr, out Color fissureHdr, out Color rimHdr, out _, out _);
            var mat = new Material(_cometRockShader) { name = $"Mat_CometBlackRock_{archetype}" };
            if (_cometRockAlbedoTex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _cometRockAlbedoTex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", _cometRockAlbedoTex);
            }
            if (_cometRockNormalTex != null && mat.HasProperty("_BumpMap"))
                mat.SetTexture("_BumpMap", _cometRockNormalTex);
            if (_cometRockFissuresTex != null && mat.HasProperty("_FissureMap"))
                mat.SetTexture("_FissureMap", _cometRockFissuresTex);

            // Pedra preta vulcânica de obsidiana (nunca esverdeada nem cinza lavada!)
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0.11f, 0.12f, 0.16f, 1f));
            if (mat.HasProperty("_FissureColor")) mat.SetColor("_FissureColor", fissureHdr);
            if (mat.HasProperty("_BowShockColor")) mat.SetColor("_BowShockColor", bowHdr);
            if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", rimHdr);
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.55f);
            if (mat.HasProperty("_TriplanarScale")) mat.SetFloat("_TriplanarScale", 1.75f);
            if (mat.HasProperty("_FissurePulse")) mat.SetFloat("_FissurePulse", 2.8f);
            return mat;
        }

        private static void GetCometPalette(
            SpaceCometArchetype archetype,
            out Color bowHeadHdr,
            out Color tailFissureHdr,
            out Color rimHdr,
            out Color trailCore,
            out Color trailOuter)
        {
            switch (archetype)
            {
                case SpaceCometArchetype.CryoIon:
                    bowHeadHdr = new Color(2.60f, 3.85f, 4.60f, 1f);
                    tailFissureHdr = new Color(0.32f, 2.35f, 3.85f, 1f);
                    rimHdr = new Color(0.35f, 1.55f, 2.45f, 1f);
                    trailCore = new Color(0.76f, 0.98f, 1.00f);
                    trailOuter = new Color(0.12f, 0.62f, 1.00f);
                    break;

                case SpaceCometArchetype.VoidAstral:
                    bowHeadHdr = new Color(3.20f, 2.10f, 4.40f, 1f);
                    tailFissureHdr = new Color(2.15f, 0.52f, 3.85f, 1f);
                    rimHdr = new Color(1.45f, 0.45f, 2.55f, 1f);
                    trailCore = new Color(0.95f, 0.80f, 1.00f);
                    trailOuter = new Color(0.56f, 0.16f, 0.98f);
                    break;

                default: // SolarFire
                    bowHeadHdr = new Color(4.40f, 3.10f, 1.45f, 1f);
                    tailFissureHdr = new Color(3.60f, 1.25f, 0.24f, 1f);
                    rimHdr = new Color(2.10f, 0.86f, 0.22f, 1f);
                    trailCore = new Color(1.00f, 0.94f, 0.72f);
                    trailOuter = new Color(0.96f, 0.34f, 0.06f);
                    break;
            }
        }

        /// <summary>
        /// Constrói uma malha estrelada de 4 planos cruzados (0°, 45°, 90°, 135°) ao longo do eixo -Z
        /// envolvendo a face frontal da pedra preta (+frontLead) até a cauda (-tailLength) para leitura 360° volumétrica.
        /// </summary>
        private static Mesh BuildCometStarPlumeMesh(string name, float frontLead, float tailLength, float width)
        {
            const int planeCount = 4;
            var verts = new Vector3[planeCount * 4];
            var uvs = new Vector2[planeCount * 4];
            var colors = new Color[planeCount * 4];
            var tris = new int[planeCount * 6];
            float hh = width * 0.5f;

            for (int p = 0; p < planeCount; p++)
            {
                float ang = (p * 45f) * Mathf.Deg2Rad;
                Vector3 axis = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f) * hh;
                int v0 = p * 4;
                verts[v0 + 0] = -axis + new Vector3(0f, 0f, frontLead);
                verts[v0 + 1] =  axis + new Vector3(0f, 0f, frontLead);
                verts[v0 + 2] =  axis + new Vector3(0f, 0f, -tailLength);
                verts[v0 + 3] = -axis + new Vector3(0f, 0f, -tailLength);

                uvs[v0 + 0] = new Vector2(0f, 0f);
                uvs[v0 + 1] = new Vector2(0f, 1f);
                uvs[v0 + 2] = new Vector2(1f, 1f);
                uvs[v0 + 3] = new Vector2(1f, 0f);

                colors[v0 + 0] = Color.white;
                colors[v0 + 1] = Color.white;
                colors[v0 + 2] = Color.white;
                colors[v0 + 3] = Color.white;

                int t0 = p * 6;
                tris[t0 + 0] = v0 + 0;
                tris[t0 + 1] = v0 + 1;
                tris[t0 + 2] = v0 + 2;
                tris[t0 + 3] = v0 + 0;
                tris[t0 + 4] = v0 + 2;
                tris[t0 + 5] = v0 + 3;
            }

            var mesh = new Mesh
            {
                name = name,
                vertices = verts,
                uv = uvs,
                colors = colors,
                triangles = tris
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void BuildCosmicComets()
        {
            ClearCosmicCometsVisuals();
            if (PhysicsWorld == null || _worldRoot == null) return;
            EnsureCosmicCometAssets();

            var cometsContainer = new GameObject("CosmicComets3D").transform;
            cometsContainer.SetParent(_worldRoot, false);

            for (int i = 0; i < PhysicsWorld.Comets.Count; i++)
            {
                var body = PhysicsWorld.Comets[i];
                if (body == null) continue;

                GetCometPalette(body.Archetype, out _, out _, out _, out Color trailCore, out Color trailOuter);

                var cometRoot = new GameObject($"CosmicComet_{body.CometId:00}_{body.Archetype}");
                cometRoot.transform.SetParent(cometsContainer, false);
                cometRoot.transform.localPosition = ToV3(body.Position);

                // CAMADA 1: Núcleo 3D de Pedra Preta Vulcânica (space_comet_black_rock.fbx / prop_basalt_boulder.fbx)
                var rockPivot = new GameObject("CometBlackRockNucleus").transform;
                rockPivot.SetParent(cometRoot.transform, false);
                var rockMat = CreateCometBlackRockMaterial(body.Archetype);

                GameObject rockPrefab = (i % 3 == 2 && _cachedCometBasaltPrefab != null)
                    ? _cachedCometBasaltPrefab
                    : (_cachedCometBlackRockPrefab ?? _cachedCometBasaltPrefab);

                GameObject rockObj;
                if (rockPrefab != null)
                {
                    rockObj = Instantiate(rockPrefab, rockPivot);
                    rockObj.name = "CometBlackRockMesh";
                    NormalizeImportedShipOrientation(rockObj);
                    FitAndCenterVisualModel(rockObj, body.Radius);
                    foreach (var c in rockObj.GetComponentsInChildren<Collider>(true)) SafeDestroy(c);
                }
                else
                {
                    rockObj = InstantiateSpacePropOrSmoothFallback(
                        "Models/SpaceProps/space_gravity_well_core",
                        "CometBlackRockMesh",
                        rockPivot,
                        fitTargetRadius: body.Radius,
                        fallbackLonSegs: 16,
                        fallbackLatSegs: 12);
                    rockObj.transform.localScale = Vector3.Scale(rockObj.transform.localScale, new Vector3(1.05f, 0.88f, 1.12f));
                }

                var rockRenderers = rockObj.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < rockRenderers.Length; r++)
                {
                    rockRenderers[r].sharedMaterial = rockMat;
                    rockRenderers[r].shadowCastingMode = ShadowCastingMode.Off;
                    rockRenderers[r].receiveShadows = false;
                }

                // Pivô orientado ao longo da velocidade do cometa (coma frontal + cauda voltada para trás)
                var plumePivot = new GameObject("CometVelocityAlignedVfx").transform;
                plumePivot.SetParent(cometRoot.transform, false);
                Vector3 vel = ToV3(body.Velocity);
                if (vel.sqrMagnitude > 0.01f)
                    plumePivot.localRotation = Quaternion.LookRotation(vel.normalized, Vector3.up);

                // CAMADA 2: Coma & Arco de Choque Volumétrico 3D em 4 Planos Estrelados (VFX_CosmicCometPlume)
                var plumeGo = new GameObject("CometVolumetricBowShockPlume");
                plumeGo.transform.SetParent(plumePivot, false);
                plumeGo.transform.localScale = Vector3.one * (body.Radius * 0.82f);
                plumeGo.AddComponent<MeshFilter>().sharedMesh = _cometStarPlumeMesh;
                var plumeMr = plumeGo.AddComponent<MeshRenderer>();
                plumeMr.sharedMaterial = GetOrCreateCometPlumeMat(body.Archetype);
                plumeMr.shadowCastingMode = ShadowCastingMode.Off;
                plumeMr.receiveShadows = false;

                // CAMADA 3A: Cauda de Plasma Iônico Brilhante (longa e afunilada em ponta de agulha)
                var ionGo = new GameObject("CometIonPlasmaTail");
                ionGo.transform.SetParent(plumePivot, false);
                ionGo.transform.localPosition = new Vector3(0f, 0f, -body.Radius * 0.45f);
                var ionTrail = ionGo.AddComponent<TrailRenderer>();
                ionTrail.time = body.IsLocalSectorRoamer ? 3.8f : 5.4f;
                ionTrail.minVertexDistance = 1.6f;
                ionTrail.numCornerVertices = 3;
                ionTrail.numCapVertices = 3;
                ionTrail.material = _cometTrailCoreMat ?? _additiveTrailMat ?? _lineMat;
                ionTrail.shadowCastingMode = ShadowCastingMode.Off;
                ionTrail.receiveShadows = false;
                ionTrail.widthCurve = new AnimationCurve(
                    new Keyframe(0.00f, body.Radius * 1.45f),
                    new Keyframe(0.24f, body.Radius * 1.15f),
                    new Keyframe(0.65f, body.Radius * 0.42f),
                    new Keyframe(1.00f, 0.00f));
                var ionGrad = new Gradient();
                ionGrad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(trailCore, 0.00f),
                        new GradientColorKey(Color.Lerp(trailCore, trailOuter, 0.45f), 0.28f),
                        new GradientColorKey(trailOuter, 0.72f),
                        new GradientColorKey(trailOuter * 0.35f, 1.00f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(0.96f, 0.00f),
                        new GradientAlphaKey(0.74f, 0.32f),
                        new GradientAlphaKey(0.28f, 0.74f),
                        new GradientAlphaKey(0.00f, 1.00f)
                    });
                ionTrail.colorGradient = ionGrad;

                // CAMADA 3B: Cauda Larga de Poeira & Vapor Cósmico (visibilidade cinematográfica à longa distância)
                var dustGo = new GameObject("CometCosmicDustTail");
                dustGo.transform.SetParent(plumePivot, false);
                dustGo.transform.localPosition = new Vector3(0f, 0f, -body.Radius * 0.85f);
                var dustTrail = dustGo.AddComponent<TrailRenderer>();
                dustTrail.time = body.IsLocalSectorRoamer ? 5.8f : 7.8f;
                dustTrail.minVertexDistance = 2.4f;
                dustTrail.numCornerVertices = 2;
                dustTrail.material = _cometDustTailMat ?? _additiveTrailMat ?? _lineMat;
                dustTrail.shadowCastingMode = ShadowCastingMode.Off;
                dustTrail.receiveShadows = false;
                dustTrail.widthCurve = new AnimationCurve(
                    new Keyframe(0.00f, body.Radius * 1.85f),
                    new Keyframe(0.32f, body.Radius * 2.95f),
                    new Keyframe(0.75f, body.Radius * 1.90f),
                    new Keyframe(1.00f, 0.00f));
                var dustGrad = new Gradient();
                dustGrad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(Color.Lerp(trailCore, trailOuter, 0.65f), 0.00f),
                        new GradientColorKey(trailOuter, 0.48f),
                        new GradientColorKey(trailOuter * 0.25f, 1.00f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(0.38f, 0.00f),
                        new GradientAlphaKey(0.22f, 0.42f),
                        new GradientAlphaKey(0.00f, 1.00f)
                    });
                dustTrail.colorGradient = dustGrad;

                // CAMADA 4: Partículas GPU de Faíscas, Gelo Sublimado e Fragmentos Incandescentes (World Space)
                var sparksGo = new GameObject("CometDebrisAndSparksVfx");
                sparksGo.transform.SetParent(plumePivot, false);
                sparksGo.transform.localPosition = Vector3.zero;
                var ps = sparksGo.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 14f);
                main.startSize = new ParticleSystem.MinMaxCurve(body.Radius * 0.14f, body.Radius * 0.36f);
                main.maxParticles = 120;
                main.startColor = new ParticleSystem.MinMaxGradient(trailCore, trailOuter);

                var em = ps.emission;
                em.rateOverTime = 36f;

                var sh = ps.shape;
                sh.enabled = true;
                sh.shapeType = ParticleSystemShapeType.Sphere;
                sh.radius = body.Radius * 0.85f;

                var noise = ps.noise;
                noise.enabled = true;
                noise.strength = 3.2f;
                noise.frequency = 0.65f;
                noise.scrollSpeed = 0.9f;
                noise.quality = ParticleSystemNoiseQuality.Medium;

                var colOver = ps.colorOverLifetime;
                colOver.enabled = true;
                colOver.color = ionGrad;

                var sizeOver = ps.sizeOverLifetime;
                sizeOver.enabled = true;
                sizeOver.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                    new Keyframe(0f, 1.0f), new Keyframe(0.55f, 0.65f), new Keyframe(1f, 0.05f)));

                var pr = sparksGo.GetComponent<ParticleSystemRenderer>();
                if (pr != null)
                {
                    pr.sharedMaterial = _cometSparkMat ?? SkillWorldVfx.MaterialFor(CreateSoftSpaceDustTexture(), additive: true);
                    pr.renderMode = ParticleSystemRenderMode.Stretch;
                    pr.velocityScale = 0.055f;
                    pr.lengthScale = 2.4f;
                    pr.shadowCastingMode = ShadowCastingMode.Off;
                    pr.receiveShadows = false;
                }

                // CAMADA 5: PointLight dinâmico na coma dos 12 cometas principais para refletir na nave ao cruzar próximo
                Light comaLight = null;
                if (i < 12)
                {
                    var lGo = new GameObject("CometComaPointLight");
                    lGo.transform.SetParent(plumePivot, false);
                    lGo.transform.localPosition = new Vector3(0f, 0f, body.Radius * 0.95f);
                    comaLight = lGo.AddComponent<Light>();
                    comaLight.type = LightType.Point;
                    comaLight.color = Color.Lerp(trailCore, trailOuter, 0.45f);
                    comaLight.intensity = 6.5f;
                    comaLight.range = body.Radius * 14f;
                    comaLight.shadows = LightShadows.None;
                }

                _cometVisuals.Add(new CometVisualRig
                {
                    Body = body,
                    Root = cometRoot.transform,
                    RockPivot = rockPivot,
                    PlumePivot = plumePivot,
                    RockMaterial = rockMat,
                    IonTail = ionTrail,
                    DustTail = dustTrail,
                    DebrisParticles = ps,
                    ComaLight = comaLight
                });
            }
        }

        private void SyncCosmicCometVisuals(float dt)
        {
            if (CometImpactFlashTimer > 0f)
                CometImpactFlashTimer = Mathf.Max(0f, CometImpactFlashTimer - dt);

            for (int i = 0; i < _cometVisuals.Count; i++)
            {
                var rig = _cometVisuals[i];
                if (rig?.Body == null || rig.Root == null) continue;

                var body = rig.Body;
                rig.Root.localPosition = ToV3(body.Position);

                // Se o cometa fez reciclagem de setor longe da nave, limpa os TrailRenderers para nunca desenhar linha de teleporte!
                if (body.JustRespawned)
                {
                    body.JustRespawned = false;
                    rig.IonTail?.Clear();
                    rig.DustTail?.Clear();
                    rig.DebrisParticles?.Clear();
                }

                // Rotação caótica orgânica da pedra preta vulcânica nos 3 eixos
                if (rig.RockPivot != null)
                {
                    Vector3 spinAxis = ToV3(body.SpinAxis);
                    if (spinAxis.sqrMagnitude < 0.001f) spinAxis = Vector3.up;
                    rig.RockPivot.Rotate(spinAxis.normalized, body.SpinSpeedDegPerSec * dt, Space.Self);
                }

                // Alinha a coma/cauda exatamente à direção de movimento do cometa e atualiza arco de calor no shader da rocha!
                Vector3 vel = ToV3(body.Velocity);
                if (vel.sqrMagnitude > 0.01f)
                {
                    Vector3 dir = vel.normalized;
                    if (rig.PlumePivot != null)
                        rig.PlumePivot.localRotation = Quaternion.LookRotation(dir, Vector3.up);
                    if (rig.RockMaterial != null && rig.RockMaterial.HasProperty("_VelocityDirWS"))
                    {
                        Vector3 dirWs = _worldRoot != null ? _worldRoot.TransformDirection(dir) : dir;
                        rig.RockMaterial.SetVector("_VelocityDirWS", new Vector4(dirWs.x, dirWs.y, dirWs.z, 0f));
                    }
                }

                if (rig.ComaLight != null)
                {
                    rig.ComaLight.intensity = 6.2f + Mathf.Sin(Time.time * 14f + body.CometId * 1.7f) * 1.4f;
                }
            }
        }

        private void HandleCometCollision(SpaceCometCollisionEvent evt)
        {
            if (!IsActive || PhysicsWorld == null) return;
            if (CombatState.IsDamageImmune || InvulnerabilityGuard.IsInvulnerable) return; // nave em ruptura/reconstrução ou invulnerável: sem dano nem nova explosão

            SyncMothershipStatsToPhysics(refillVitals: false);
            bool emergency = CombatState.ApplyCometPercentDamage(
                CurrentStats,
                out float damageDealt,
                out bool hitShield,
                out bool shieldBroken);

            TotalCometImpactsReceived++;
            CometImpactFlashTimer = 0.85f;
            NotifyShieldImpactPulse(hitShield ? 0.85f : 0.45f, heavyImpact: true);
            _cameraShakeTimer = Mathf.Max(_cameraShakeTimer, 0.58f);
            _cameraShakePower = Mathf.Max(_cameraShakePower, 0.56f);

            Vector3 contactWorld = _worldRoot != null
                ? _worldRoot.TransformPoint(ToV3(evt.ContactWorldPos))
                : (_shipRoot != null ? _shipRoot.transform.position : Vector3.zero);
            Vector3 normalWorld = _worldRoot != null
                ? _worldRoot.TransformDirection(ToV3(evt.ImpactNormal)).normalized
                : Vector3.up;

            // Explosão cinética AAA de impacto de cometa no ponto exato do choque!
            Color impactCol = hitShield
                ? new Color(0.24f, 0.92f, 1.00f)
                : new Color(1.00f, 0.36f, 0.14f);
            SpawnStarFlash(contactWorld, new Color(1.00f, 0.86f, 0.42f), 5.6f, 0.32f, lightIntensity: 8.5f);
            SpawnSpaceShockwaveRing(contactWorld, Quaternion.LookRotation(normalWorld.sqrMagnitude > 0.01f ? normalWorld : Vector3.forward, Vector3.up),
                impactCol, 0.9f, 11.5f, 0.46f);
            SpawnSpaceShockwaveRing(contactWorld, Quaternion.Euler(75f, 30f, 0f),
                new Color(1.00f, 0.48f, 0.14f), 0.7f, 8.8f, 0.38f);
            SpawnSparkBurst(contactWorld, new Color(1.00f, 0.52f, 0.16f), 44, speed: 28f);

            string cometName = evt.Comet != null ? evt.Comet.Name : "Cometa";
            string popupTxt;
            string toastTxt;
            if (hitShield && !shieldBroken)
            {
                popupTxt = TLocal($"COMETA! -25% ESCUDO (-{damageDealt:0})", $"COMET HIT! -25% SHIELD (-{damageDealt:0})");
                toastTxt = TLocal(
                    $"IMPACTO DE COMETA ({cometName})! Escudo absorveu -25% (-{damageDealt:0} Escudo).",
                    $"COMET IMPACT ({cometName})! Force Field took -25% (-{damageDealt:0} Shield).");
            }
            else if (shieldBroken)
            {
                popupTxt = TLocal($"COMETA! ESCUDO ROMPIDO (-{damageDealt:0})", $"COMET HIT! SHIELD SHATTERED (-{damageDealt:0})");
                toastTxt = TLocal(
                    $"IMPACTO DE COMETA ({cometName})! Escudo rompido e Casco atingido (-25% · -{damageDealt:0})!",
                    $"COMET IMPACT ({cometName})! Shield shattered and Hull struck (-25% · -{damageDealt:0})!");
            }
            else
            {
                popupTxt = TLocal($"COMETA! -25% CASCO (-{damageDealt:0})", $"COMET HIT! -25% HULL (-{damageDealt:0})");
                toastTxt = TLocal(
                    $"IMPACTO DIRETO DE COMETA ({cometName})! Casco sofreu -25% da vida total (-{damageDealt:0} HP)!",
                    $"DIRECT COMET IMPACT ({cometName})! Hull took -25% max HP (-{damageDealt:0} HP)!");
            }

            PushDamagePopup(contactWorld + Vector3.up * 2.2f, popupTxt,
                hitShield && !shieldBroken ? new Color(0.32f, 0.94f, 1.00f) : ElementalColorPalette.IncomingDamage,
                isCrit: true, isBig: true);
            OnToastMessage?.Invoke(toastTxt);

            if (emergency)
            {
                HandlePlayerSpaceShipFatalDeath(
                    _shipRoot != null ? _shipRoot.transform.position : contactWorld,
                    causePt: $"CASCO ROMPIDO POR COMETA ({cometName.ToUpperInvariant()})!",
                    causeEn: $"HULL SHATTERED BY COMET ({cometName.ToUpperInvariant()})!",
                    relocateToPlanetaryMothership: false);
            }
        }

        private void ClearCosmicCometsVisuals()
        {
            for (int i = 0; i < _cometVisuals.Count; i++)
            {
                if (_cometVisuals[i].RockMaterial != null) SafeDestroy(_cometVisuals[i].RockMaterial);
            }
            _cometVisuals.Clear();
            CometImpactFlashTimer = 0f;
        }
    }
}
