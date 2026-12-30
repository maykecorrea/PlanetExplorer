using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Magnetosferas Planetárias/Solares Proporcionais à Massa + 4 Buracos Negros AAA (Singularidades de Kerr):
    /// - Planetas mais pesados exibem magnetosferas 3D mais amplas e luminosas (de leves sem aura até Júpiter Titã 318 M⊕ com dupla cúpula + arcos dipolares);
    /// - Sol Hélios-ANU exibe magnetosfera solar colossal + 6 grandes arcos coronais magnéticos 3D;
    /// - 4 Buracos Negros nível AAA (Gargantua-ANU, Abismo de Malakor, Olho do Vazio, Horizonte Ômega) com:
    ///   (1) Horizonte de Eventos negro absoluto + Anel de Fótons HDR de Einstein;
    ///   (2) Halo de Lenteamento Gravitacional billboard 6-DOF (luz curvando acima/abaixo da esfera negra);
    ///   (3) Disco de Acreção Relativístico Equatorial + Disco Interno ISCO inclinado;
    ///   (4) Jatos Relativísticos Polares gêmeos;
    ///   (5) Gaiola de Magnetosfera Extrema + Anel de Aviso da Zona Sem Retorno;
    ///   (6) 2 Sistemas de Partículas GPU (matéria em espiral sendo engolida + jatos polares).
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        public const string BlackHoleEventHorizonShaderResource = "Shaders/VFX/VFX_BlackHoleEventHorizon";
        public const string BlackHoleAccretionShaderResource = "Shaders/VFX/VFX_BlackHoleAccretionDisk";
        public const string CosmicMagnetosphereShaderResource = "Shaders/VFX/VFX_CosmicMagnetosphere";
        public const string BlackHoleAccretionTexResource = "Textures/VFX/vfx_blackhole_accretion_spiral";
        public const string MagneticFluxTexResource = "Textures/VFX/vfx_magnetic_field_flux";
        public const string BlackHoleOverlayUssResource = "UI/SpaceBlackHoleAndMagneticOverlay";

        private sealed class BlackHoleVisualEntry
        {
            public BlackHolePhysicsBody Body;
            public Transform Root;
            public Transform SpinPivot;
            public Transform EventHorizonSphere;
            public Transform LensingBillboard;
            public Transform EquatorialDisk;
            public Transform InnerTiltedDisk;
            public Transform MagnetoCage;
            public Material EventHorizonMat;
            public Material LensingBillboardMat;
            public Material EquatorialDiskMat;
            public Material InnerTiltedDiskMat;
            public LineRenderer CaptureRing;
            public float BaseCaptureRingAlpha;
        }

        private sealed class MagnetosphereVisualEntry
        {
            public Transform ShellTransform;
            public float SpinSpeedDeg;
        }

        private readonly List<BlackHoleVisualEntry> _blackHoleVisuals = new List<BlackHoleVisualEntry>(4);
        private readonly List<MagnetosphereVisualEntry> _magnetosphereVisuals = new List<MagnetosphereVisualEntry>(28);
        private Transform _solarMagnetosphereRoot;
        private Transform _solarMagneticLoopsRoot;

        public int SpawnedBlackHoleCount => _blackHoleVisuals.Count;
        public int SpawnedMagnetosphereCount => _magnetosphereVisuals.Count;
        public bool HasBlackHolesBuilt => _blackHoleVisuals.Count >= 4;
        public bool HasSolarMagnetosphereBuilt => _solarMagnetosphereRoot != null && _solarMagneticLoopsRoot != null;
        public float BlackHoleHorizonFlashTimer { get; private set; }
        public int TotalBlackHoleHorizonCrushes { get; private set; }

        public void TryWarpToBlackHoleFromRadar(string blackHoleId)
        {
            if (PhysicsWorld == null || string.IsNullOrEmpty(blackHoleId)) return;
            if (PhysicsWorld.TryEngageWarpToBlackHoleRim(blackHoleId, out string msg))
            {
                CombatState.SetSkillPhase(MothershipSkillId.QuantumWarp, 1, 2.2f);
                TriggerWormholeEntryBurst();
                OnToastMessage?.Invoke(msg);
            }
            else
            {
                OnToastMessage?.Invoke(msg);
            }
        }

        private void BuildPlanetaryAndSolarMagnetospheres()
        {
            _magnetosphereVisuals.Clear();
            _solarMagnetosphereRoot = null;
            _solarMagneticLoopsRoot = null;

            if (PhysicsWorld == null || _worldRoot == null) return;

            var magShader = Resources.Load<Shader>(CosmicMagnetosphereShaderResource)
                         ?? Shader.Find("PlanetDiscover/VFX/CosmicMagnetosphere");
            var distShader = Resources.Load<Shader>(MagneticSpacetimeDistortionShaderResource)
                          ?? Shader.Find("PlanetDiscover/VFX/MagneticSpacetimeDistortion");
            var fluxTex = Resources.Load<Texture2D>(MagneticFluxTexResource) ?? CreateSoftSpaceDustTexture();
            if (magShader == null) return;

            Mesh dipoleSphereMesh = BuildSmoothStarSphereMesh("MagnetosphereDipoleSphere", lonSegs: 40, latSegs: 28);

            // 1. Magnetosfera Colossal do Sol Hélios-ANU + 6 Arcos Magnéticos Coronais 3D + Lenteamento Espaço-Tempo
            if (_sunCoreTransform != null && PhysicsWorld.Bodies.Count > 0 && PhysicsWorld.Bodies[0].IsStar)
            {
                var sunBody = PhysicsWorld.Bodies[0];
                var solarMagGo = new GameObject("SolarMagnetosphereComplex");
                solarMagGo.transform.SetParent(_worldRoot, false);
                solarMagGo.transform.localPosition = Vector3.zero;
                solarMagGo.transform.localRotation = Quaternion.Euler(0f, 0f, sunBody.MagneticDipoleTiltDeg);
                _solarMagnetosphereRoot = solarMagGo.transform;

                // Cupula Magnetica Solar Interna (halo sutil sem ofuscar o viewport)
                var innerShell = CreateMagnetosphereShell(
                    solarMagGo.transform, "SolarMagnetosphereInner", dipoleSphereMesh, magShader, fluxTex,
                    radius: sunBody.SurfaceRadius * 2.15f,
                    primaryHdr: new Color(1.05f, 0.56f, 0.12f, 1f),
                    auroraHdr: new Color(1.25f, 0.92f, 0.34f, 1f),
                    flowSpeed: 0.65f, tilingU: 4.0f, tilingV: 2.5f, fresnelPow: 2.4f, auroraStr: 0.75f, alpha: 0.08f);
                _magnetosphereVisuals.Add(new MagnetosphereVisualEntry { ShellTransform = innerShell.transform, SpinSpeedDeg = 8.5f });

                // Cupula Magnetica Solar Externa (heliosfera discreta para nao cobrir a tela com brilho aditivo)
                var outerShell = CreateMagnetosphereShell(
                    solarMagGo.transform, "SolarMagnetosphereOuter", dipoleSphereMesh, magShader, fluxTex,
                    radius: sunBody.SurfaceRadius * 3.65f,
                    primaryHdr: new Color(0.88f, 0.36f, 0.08f, 1f),
                    auroraHdr: new Color(1.05f, 0.64f, 0.18f, 1f),
                    flowSpeed: -0.44f, tilingU: 3.0f, tilingV: 2.0f, fresnelPow: 3.1f, auroraStr: 0.55f, alpha: 0.03f);
                _magnetosphereVisuals.Add(new MagnetosphereVisualEntry { ShellTransform = outerShell.transform, SpinSpeedDeg = -5.2f });

                // Deformacao sutil do espaco-tempo ao redor do campo magnetico solar
                if (distShader != null)
                {
                    float solarDistDiam = sunBody.SurfaceRadius * 3.98f * 2f;
                    CreateMagneticSpacetimeDistortionShell(
                        solarMagGo.transform,
                        "SolarMagneticSpacetimeWarp",
                        dipoleSphereMesh,
                        distShader,
                        scaleVec: Vector3.one * solarDistDiam,
                        distortionStrength: 0.022f,
                        chromaticSplit: 0.18f,
                        waveFreq: 7.2f,
                        waveSpeed: 1.15f,
                        metricTint: new Color(0.85f, 0.56f, 0.20f, 1f),
                        shimmerAlpha: 0.02f,
                        out _);
                }

                // 6 Grandes Arcos Dipolares de Fluxo Magnético Solar 3D
                var loopsRoot = new GameObject("SolarCoronalMagneticLoops");
                loopsRoot.transform.SetParent(solarMagGo.transform, false);
                _solarMagneticLoopsRoot = loopsRoot.transform;

                for (int k = 0; k < 6; k++)
                {
                    float azDeg = k * 60f;
                    float loopApex = sunBody.SurfaceRadius * (1.85f + (k % 2) * 0.65f);
                    BuildDipoleFluxLoop(
                        loopsRoot.transform,
                        $"SolarFluxLoop_{k + 1}",
                        azDeg,
                        innerRadius: sunBody.SurfaceRadius * 0.96f,
                        outerApexRadius: loopApex,
                        startColor: new Color(1.00f, 0.82f, 0.28f, 0.62f),
                        endColor: new Color(1.00f, 0.44f, 0.12f, 0.48f),
                        width: 1.65f);
                }
            }

            // 2. Magnetosferas Planetárias proporcionais à massa real (M⊕) e ao campo dipolar (Gauss)
            for (int i = 0; i < PhysicsWorld.Bodies.Count; i++)
            {
                var body = PhysicsWorld.Bodies[i];
                if (body == null || body.IsStar) continue;
                if (body.MagneticFieldGauss < 0.80f) continue; // Mundos anões leves quase sem dínamo magnético
                if (!_planetRoots.TryGetValue(body.BodyId, out var planetPivot) || planetPivot == null) continue;

                Transform tiltRoot = planetPivot.Find("PlanetAxialTiltRoot");
                if (tiltRoot == null) tiltRoot = planetPivot;
                var magPivot = new GameObject($"Magnetosphere_{body.BodyId}");
                magPivot.transform.SetParent(tiltRoot, false);
                magPivot.transform.localPosition = Vector3.zero;
                magPivot.transform.localRotation = Quaternion.Euler(0f, 0f, body.MagneticDipoleTiltDeg);

                // Escala visual e paleta autêntica conforme classe de massa/gravidade
                float shellScale;
                float alpha;
                Color primaryCol;
                Color auroraCol;
                int dipoleLoops = 0;
                bool addOuterShell = false;
                float spacetimeDistStrength;

                switch (body.GravityClass)
                {
                    case CelestialGravityClass.TitanicGasGiant:
                        shellScale = 3.95f;
                        alpha = 0.44f;
                        primaryCol = new Color(0.22f, 1.75f, 2.85f, 1f);
                        auroraCol = new Color(1.55f, 0.72f, 2.95f, 1f);
                        dipoleLoops = 4;
                        addOuterShell = true;
                        spacetimeDistStrength = 0.020f;
                        break;
                    case CelestialGravityClass.GasGiant:
                        shellScale = 3.25f;
                        alpha = 0.38f;
                        primaryCol = new Color(0.24f, 1.55f, 2.75f, 1f);
                        auroraCol = new Color(0.86f, 2.35f, 1.95f, 1f);
                        dipoleLoops = 4;
                        addOuterShell = true;
                        spacetimeDistStrength = 0.016f;
                        break;
                    case CelestialGravityClass.IceGiant:
                        shellScale = 2.65f;
                        alpha = 0.34f;
                        primaryCol = new Color(0.32f, 1.42f, 2.95f, 1f);
                        auroraCol = new Color(0.54f, 2.45f, 2.25f, 1f);
                        dipoleLoops = 2;
                        spacetimeDistStrength = 0.013f;
                        break;
                    case CelestialGravityClass.SuperEarth:
                        shellScale = 2.05f;
                        alpha = 0.28f;
                        primaryCol = new Color(0.18f, 1.25f, 2.35f, 1f);
                        auroraCol = new Color(0.45f, 2.15f, 1.72f, 1f);
                        dipoleLoops = 2;
                        spacetimeDistStrength = 0.0105f;
                        break;
                    default: // Terrestrial (Terra Nova, Oceania, etc.)
                        shellScale = 1.52f;
                        alpha = 0.20f;
                        primaryCol = new Color(0.18f, 1.05f, 2.10f, 1f);
                        auroraCol = new Color(0.32f, 2.00f, 1.48f, 1f);
                        spacetimeDistStrength = 0.0085f;
                        break;
                }

                var shell = CreateMagnetosphereShell(
                    magPivot.transform, "DipoleShellInner", dipoleSphereMesh, magShader, fluxTex,
                    // t731u: com planetas 84x o escudo (raio x 1,5..3,95) virava um domo de até 4,5 km engolindo a nave e os vizinhos;
                    // agora fica colado ao planeta (superfície + 115..200 m), abaixo da órbita de acoplagem (+350 m).
                    radius: PlanetOrbitZoneRules.MagnetosphereShellRadius(body.SurfaceRadius, shellScale),
                    primaryHdr: primaryCol,
                    auroraHdr: auroraCol,
                    flowSpeed: 0.36f + (int)body.GravityClass * 0.08f,
                    tilingU: 3.0f, tilingV: 2.0f, fresnelPow: 2.7f, auroraStr: 1.25f, alpha: alpha);
                _magnetosphereVisuals.Add(new MagnetosphereVisualEntry
                {
                    ShellTransform = shell.transform,
                    SpinSpeedDeg = 10f + (int)body.GravityClass * 3.5f
                });

                if (addOuterShell)
                {
                    var outer = CreateMagnetosphereShell(
                        magPivot.transform, "DipoleShellOuter", dipoleSphereMesh, magShader, fluxTex,
                        radius: PlanetOrbitZoneRules.MagnetosphereOuterShellRadius(body.SurfaceRadius, shellScale),
                        primaryHdr: auroraCol * 0.85f,
                        auroraHdr: primaryCol * 0.90f,
                        flowSpeed: -0.28f,
                        tilingU: 2.0f, tilingV: 1.6f, fresnelPow: 3.3f, auroraStr: 0.90f, alpha: alpha * 0.56f);
                    _magnetosphereVisuals.Add(new MagnetosphereVisualEntry
                    {
                        ShellTransform = outer.transform,
                        SpinSpeedDeg = -6.5f
                    });
                }

                // Pequena deformação do espaço-tempo envolvendo o limite externo do campo magnético planetário
                if (distShader != null)
                {
                    float distScale = PlanetOrbitZoneRules.MagnetosphereDistortionRadius(body.SurfaceRadius, shellScale, addOuterShell) * 2f;
                    CreateMagneticSpacetimeDistortionShell(
                        magPivot.transform,
                        "PlanetMagneticSpacetimeWarp",
                        dipoleSphereMesh,
                        distShader,
                        scaleVec: Vector3.one * distScale,
                        distortionStrength: spacetimeDistStrength,
                        chromaticSplit: 0.14f,
                        waveFreq: 6.8f,
                        waveSpeed: 1.10f + (int)body.GravityClass * 0.14f,
                        metricTint: Color.Lerp(primaryCol, auroraCol, 0.35f) * 0.55f,
                        shimmerAlpha: 0.09f + (int)body.GravityClass * 0.015f,
                        out _);
                }

                for (int l = 0; l < dipoleLoops; l++)
                {
                    float azDeg = (360f / dipoleLoops) * l;
                    BuildDipoleFluxLoop(
                        magPivot.transform,
                        $"PlanetDipoleLoop_{l + 1}",
                        azDeg,
                        innerRadius: body.SurfaceRadius * 1.04f,
                        outerApexRadius: PlanetOrbitZoneRules.MagnetosphereOuterShellRadius(body.SurfaceRadius, shellScale),
                        startColor: new Color(0.28f, 0.92f, 1.00f, 0.34f),
                        endColor: new Color(0.62f, 0.45f, 1.00f, 0.24f),
                        width: Mathf.Max(0.16f, body.SurfaceRadius * 0.012f));
                }
            }
        }

        private void BuildAllBlackHoles()
        {
            _blackHoleVisuals.Clear();
            if (PhysicsWorld == null || _worldRoot == null) return;

            var horizonShader = Resources.Load<Shader>(BlackHoleEventHorizonShaderResource)
                             ?? Shader.Find("PlanetDiscover/VFX/BlackHoleEventHorizon")
                             ?? Shader.Find("Universal Render Pipeline/Unlit");
            var accretionShader = Resources.Load<Shader>(BlackHoleAccretionShaderResource)
                               ?? Shader.Find("PlanetDiscover/VFX/BlackHoleAccretionDisk")
                               ?? Shader.Find("Universal Render Pipeline/Unlit");
            var magShader = Resources.Load<Shader>(CosmicMagnetosphereShaderResource)
                         ?? Shader.Find("PlanetDiscover/VFX/CosmicMagnetosphere");
            var distShader = Resources.Load<Shader>(MagneticSpacetimeDistortionShaderResource)
                          ?? Shader.Find("PlanetDiscover/VFX/MagneticSpacetimeDistortion");

            var spiralTex = Resources.Load<Texture2D>(BlackHoleAccretionTexResource) ?? CreateSoftSpaceDustTexture();
            var fluxTex = Resources.Load<Texture2D>(MagneticFluxTexResource) ?? CreateSoftSpaceDustTexture();

            Mesh smoothSphere = BuildSmoothStarSphereMesh("BlackHoleEventHorizonMesh", lonSegs: 56, latSegs: 40);
            Mesh diskMesh = BuildPlanarAccretionDiskMesh("BlackHoleAccretionDiskMesh", radialRings: 10, angularSegs: 96);
            Mesh jetConeMesh = BuildTaperedJetConeMesh("BlackHolePolarJetConeMesh", segs: 28);

            var groupRoot = new GameObject("CosmicBlackHoles3D").transform;
            groupRoot.SetParent(_worldRoot, false);

            for (int i = 0; i < PhysicsWorld.BlackHoles.Count; i++)
            {
                var bh = PhysicsWorld.BlackHoles[i];
                if (bh == null) continue;

                ResolveBlackHolePalette(
                    bh.VisualThemeIndex,
                    out Color photonHdr,
                    out Color rimAccentHdr,
                    out Color diskInnerHdr,
                    out Color diskMidHdr,
                    out Color diskOuterHdr,
                    out Color jetHdr,
                    out Color magHdr,
                    out Color lightCol);

                var rootGo = new GameObject($"BlackHole_{bh.BodyId}");
                rootGo.transform.SetParent(groupRoot, false);
                rootGo.transform.localPosition = ToV3(bh.Position);

                Vector3 spinAxis = ToV3(bh.SpinAxis);
                if (spinAxis.sqrMagnitude < 0.001f) spinAxis = Vector3.up;
                Quaternion spinAlign = Quaternion.FromToRotation(Vector3.up, spinAxis.normalized);

                var spinPivot = new GameObject("KerrSpinPivot").transform;
                spinPivot.SetParent(rootGo.transform, false);
                spinPivot.localPosition = Vector3.zero;
                spinPivot.localRotation = spinAlign;

                // 1) Esfera do Horizonte de Eventos (vazio negro absoluto + Anel de Fótons HDR de Einstein)
                var coreGo = new GameObject("EventHorizonCore");
                coreGo.transform.SetParent(spinPivot, false);
                coreGo.transform.localPosition = Vector3.zero;
                coreGo.transform.localScale = Vector3.one * (bh.EventHorizonRadius * 2f);
                coreGo.AddComponent<MeshFilter>().sharedMesh = smoothSphere;
                var coreMr = coreGo.AddComponent<MeshRenderer>();
                coreMr.shadowCastingMode = ShadowCastingMode.Off;
                coreMr.receiveShadows = false;
                var coreMat = new Material(horizonShader) { name = $"Mat_BH_Horizon_{bh.BodyId}" };
                if (coreMat.HasProperty("_PhotonRingColor")) coreMat.SetColor("_PhotonRingColor", photonHdr);
                if (coreMat.HasProperty("_RimAccentColor")) coreMat.SetColor("_RimAccentColor", rimAccentHdr);
                if (coreMat.HasProperty("_CoreShadowPower")) coreMat.SetFloat("_CoreShadowPower", 3.6f);
                if (coreMat.HasProperty("_PhotonRingPower")) coreMat.SetFloat("_PhotonRingPower", 9.0f);
                if (coreMat.HasProperty("_ShimmerSpeed")) coreMat.SetFloat("_ShimmerSpeed", 2.6f);
                if (coreMat.HasProperty("_Intensity")) coreMat.SetFloat("_Intensity", 1.45f);
                coreMr.sharedMaterial = coreMat;

                // 2) Halo de Lenteamento Gravitacional (Billboard Gargantua: luz curvando acima e abaixo da esfera negra!)
                var lensMat = CreateAccretionMaterial(accretionShader, spiralTex, $"Mat_BH_Lens_{bh.BodyId}",
                    diskInnerHdr * 1.15f, diskMidHdr * 0.92f, diskOuterHdr * 1.10f,
                    spinSpeed: 0.48f, innerR: 0.22f, outerFade: 0.95f, doppler: 0.24f, intensity: 1.18f);
                var lensGo = CreateMeshVisualObject("EinsteinGravitationalLensHalo", rootGo.transform, GetOrCreateUnitQuadMesh(), lensMat);
                lensGo.transform.localPosition = Vector3.zero;
                lensGo.transform.localScale = Vector3.one * (bh.EventHorizonRadius * 4.55f);

                // 3) Disco de Acreção Relativístico Equatorial (malha circular radial de alta resolução)
                var diskGo = new GameObject("EquatorialAccretionDisk");
                diskGo.transform.SetParent(spinPivot, false);
                diskGo.transform.localPosition = Vector3.zero;
                diskGo.transform.localScale = new Vector3(bh.AccretionOuterRadius * 2f, 1f, bh.AccretionOuterRadius * 2f);
                diskGo.AddComponent<MeshFilter>().sharedMesh = diskMesh;
                var diskMr = diskGo.AddComponent<MeshRenderer>();
                diskMr.shadowCastingMode = ShadowCastingMode.Off;
                diskMr.receiveShadows = false;
                var diskMat = CreateAccretionMaterial(accretionShader, spiralTex, $"Mat_BH_Disk_{bh.BodyId}",
                    diskInnerHdr, diskMidHdr, diskOuterHdr,
                    spinSpeed: 0.95f, innerR: 0.16f, outerFade: 0.97f, doppler: 0.44f, intensity: 1.55f);
                diskMr.sharedMaterial = diskMat;

                // 4) Disco Interno ISCO Inclinado (turbulência de plasma quente contra-oscilante)
                var innerDiskGo = new GameObject("InnerIscoPlasmaDisk");
                innerDiskGo.transform.SetParent(spinPivot, false);
                innerDiskGo.transform.localPosition = Vector3.zero;
                innerDiskGo.transform.localRotation = Quaternion.Euler(9.5f, 0f, -6.0f);
                innerDiskGo.transform.localScale = new Vector3(bh.AccretionOuterRadius * 1.42f, 1f, bh.AccretionOuterRadius * 1.42f);
                innerDiskGo.AddComponent<MeshFilter>().sharedMesh = diskMesh;
                var innerDiskMr = innerDiskGo.AddComponent<MeshRenderer>();
                innerDiskMr.shadowCastingMode = ShadowCastingMode.Off;
                innerDiskMr.receiveShadows = false;
                var innerDiskMat = CreateAccretionMaterial(accretionShader, spiralTex, $"Mat_BH_InnerDisk_{bh.BodyId}",
                    photonHdr * 1.1f, diskInnerHdr, diskMidHdr,
                    spinSpeed: 1.48f, innerR: 0.19f, outerFade: 0.94f, doppler: 0.36f, intensity: 1.05f);
                innerDiskMr.sharedMaterial = innerDiskMat;

                // 5) Jatos Relativísticos Polares Gêmeos (Norte & Sul ao longo do eixo de rotação Kerr)
                if (magShader != null)
                {
                    BuildPolarJetCone(spinPivot, "RelativisticPolarJet_North", jetConeMesh, magShader, fluxTex,
                        bh.EventHorizonRadius * 0.65f, bh.PolarJetLength, +1f, jetHdr, photonHdr);
                    BuildPolarJetCone(spinPivot, "RelativisticPolarJet_South", jetConeMesh, magShader, fluxTex,
                        bh.EventHorizonRadius * 0.65f, bh.PolarJetLength, -1f, jetHdr, photonHdr);
                }

                // 6) Gaiola da Magnetosfera Relativística Extrema + 4 Arcos Dipolares + Anel de Alerta da Zona Sem Retorno
                Transform cageTr = null;
                if (magShader != null)
                {
                    var cageGo = CreateMagnetosphereShell(
                        spinPivot, "ExtremeMagnetosphereCage", smoothSphere, magShader, fluxTex,
                        radius: bh.AccretionOuterRadius * 1.42f,
                        primaryHdr: magHdr,
                        auroraHdr: jetHdr,
                        flowSpeed: 1.18f, tilingU: 4.5f, tilingV: 3.0f, fresnelPow: 2.2f, auroraStr: 1.85f, alpha: 0.42f);
                    cageTr = cageGo.transform;

                    for (int k = 0; k < 4; k++)
                    {
                        BuildDipoleFluxLoop(
                            spinPivot,
                            $"BlackHoleFluxArc_{k + 1}",
                            k * 90f,
                            innerRadius: bh.PhotonSphereRadius,
                            outerApexRadius: bh.AccretionOuterRadius * 1.75f,
                            startColor: new Color(0.74f, 0.34f, 1.00f, 0.56f),
                            endColor: new Color(1.00f, 0.46f, 0.24f, 0.44f),
                            width: 2.1f);
                    }
                }

                // Deformação relativística do espaço-tempo ao redor do campo magnético extremo do Buraco Negro
                if (distShader != null)
                {
                    float bhWarpDiam = bh.AccretionOuterRadius * 1.58f * 2f;
                    CreateMagneticSpacetimeDistortionShell(
                        spinPivot,
                        "BlackHoleMagneticSpacetimeWarp",
                        smoothSphere,
                        distShader,
                        scaleVec: Vector3.one * bhWarpDiam,
                        distortionStrength: 0.036f,
                        chromaticSplit: 0.28f,
                        waveFreq: 9.2f,
                        waveSpeed: 2.05f,
                        metricTint: Color.Lerp(magHdr, photonHdr, 0.45f) * 0.42f,
                        shimmerAlpha: 0.16f,
                        out _);
                }

                var capRingGo = BuildRingLine(spinPivot, "NoEscapeCapturePerimeterRing", bh.NoEscapeCaptureRadius,
                    new Color(1.00f, 0.22f, 0.44f, 0.38f), 1.85f);
                var capLr = capRingGo != null ? capRingGo.GetComponent<LineRenderer>() : null;

                // 7) 2 Sistemas de Partículas GPU: Matéria Espiralando para o Abismo + Faíscas dos Jatos Polares
                CreateBlackHoleInfallParticles(spinPivot, bh, diskInnerHdr, diskOuterHdr);
                CreateBlackHoleJetParticles(spinPivot, bh, jetHdr);

                // Luz pontual de alta intensidade iluminando o casco da nave ao se aproximar do disco de acreção
                var lightGo = new GameObject("AccretionPointLight");
                lightGo.transform.SetParent(rootGo.transform, false);
                var pt = lightGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = lightCol;
                pt.intensity = 6.5f;
                pt.range = bh.GravityWellRadius * 1.15f;
                pt.shadows = LightShadows.None;

                _blackHoleVisuals.Add(new BlackHoleVisualEntry
                {
                    Body = bh,
                    Root = rootGo.transform,
                    SpinPivot = spinPivot,
                    EventHorizonSphere = coreGo.transform,
                    LensingBillboard = lensGo.transform,
                    EquatorialDisk = diskGo.transform,
                    InnerTiltedDisk = innerDiskGo.transform,
                    MagnetoCage = cageTr,
                    EventHorizonMat = coreMat,
                    LensingBillboardMat = lensMat,
                    EquatorialDiskMat = diskMat,
                    InnerTiltedDiskMat = innerDiskMat,
                    CaptureRing = capLr,
                    BaseCaptureRingAlpha = 0.38f
                });
            }
        }

        private void SyncBlackHolesAndMagnetospheres(float dt)
        {
            if (BlackHoleHorizonFlashTimer > 0f)
                BlackHoleHorizonFlashTimer = Mathf.Max(0f, BlackHoleHorizonFlashTimer - dt);

            // Rotação contínua das magnetosferas planetárias e solar
            if (_solarMagneticLoopsRoot != null)
                _solarMagneticLoopsRoot.Rotate(Vector3.up, 6.2f * dt, Space.Self);

            for (int i = 0; i < _magnetosphereVisuals.Count; i++)
            {
                var mv = _magnetosphereVisuals[i];
                if (mv?.ShellTransform != null)
                    mv.ShellTransform.Rotate(Vector3.up, mv.SpinSpeedDeg * dt, Space.Self);
            }

            // Animação 6-DOF dos 4 Buracos Negros AAA
            Camera cam = _flightCamera != null ? _flightCamera : Camera.main;
            Vector4 camWorldVec = cam != null
                ? new Vector4(cam.transform.position.x, cam.transform.position.y, cam.transform.position.z, 1f)
                : Vector4.zero;
            float now = Time.time;

            for (int i = 0; i < _blackHoleVisuals.Count; i++)
            {
                var e = _blackHoleVisuals[i];
                if (e == null || e.Root == null) continue;

                if (e.Body != null)
                    e.Root.localPosition = ToV3(e.Body.Position);

                if (e.EquatorialDisk != null)
                    e.EquatorialDisk.Rotate(Vector3.up, 22f * dt, Space.Self);
                if (e.InnerTiltedDisk != null)
                    e.InnerTiltedDisk.Rotate(Vector3.up, -38f * dt, Space.Self);
                if (e.MagnetoCage != null)
                    e.MagnetoCage.Rotate(Vector3.up, 28f * dt, Space.Self);

                // Sync Kerr spin axis and optional camera-relative uniforms defensively
                Vector3 spinAxisWs = e.SpinPivot != null ? e.SpinPivot.up.normalized : Vector3.up;
                Vector4 spinAxisVec = new Vector4(spinAxisWs.x, spinAxisWs.y, spinAxisWs.z, 1f);
                SyncBlackHoleShaderUniforms(e.EventHorizonMat, spinAxisVec, camWorldVec);
                SyncBlackHoleShaderUniforms(e.EquatorialDiskMat, spinAxisVec, camWorldVec);
                SyncBlackHoleShaderUniforms(e.InnerTiltedDiskMat, spinAxisVec, camWorldVec);
                SyncBlackHoleShaderUniforms(e.LensingBillboardMat, spinAxisVec, camWorldVec);

                // Billboard de lente gravitacional sempre orientado à câmera (efeito Gargantua em 360° 6-DOF!)
                if (e.LensingBillboard != null && cam != null)
                {
                    Vector3 toCam = cam.transform.position - e.LensingBillboard.position;
                    if (toCam.sqrMagnitude > 0.01f)
                        e.LensingBillboard.rotation = Quaternion.LookRotation(-toCam.normalized, cam.transform.up);
                }

                // Pulso dramático no anel da Zona Sem Retorno quando o piloto se aproxima
                if (e.CaptureRing != null && PhysicsWorld != null && e.Body != null)
                {
                    float dist = CosmicVec3.Distance(PhysicsWorld.Ship.Position, e.Body.Position);
                    float proximity01 = Mathf.Clamp01(1f - (dist - e.Body.NoEscapeCaptureRadius) / Mathf.Max(1f, e.Body.GravityWellRadius));
                    float pulse = 0.65f + 0.35f * Mathf.Sin(now * (3.5f + proximity01 * 5.0f));
                    float alpha = Mathf.Lerp(0.18f, 0.88f, proximity01) * pulse;
                    Color c = dist <= e.Body.NoEscapeCaptureRadius
                        ? new Color(1.00f, 0.16f, 0.34f, alpha)
                        : new Color(0.86f, 0.28f, 1.00f, alpha);
                    e.CaptureRing.startColor = c;
                    e.CaptureRing.endColor = c;
                }
            }
        }

        private static void SyncBlackHoleShaderUniforms(Material mat, Vector4 spinAxisVec, Vector4 camWorldVec)
        {
            if (mat == null) return;
            if (mat.HasProperty("_SpinAxisWS")) mat.SetVector("_SpinAxisWS", spinAxisVec);
            if (camWorldVec.w > 0.5f && mat.HasProperty("_CameraWorldPos")) mat.SetVector("_CameraWorldPos", camWorldVec);
        }

        private void ComputeBlackHoleAndMagneticCameraFeel(out float extraFov, out float tremor)
        {
            extraFov = 0f;
            tremor = 0f;
            if (PhysicsWorld == null || PhysicsWorld.Ship.WarpActive) return;

            var tel = PhysicsWorld.Telemetry;
            if (tel.IsNearBlackHole)
            {
                float cap = Mathf.Clamp01(tel.BlackHoleCaptureIntensity01);
                extraFov = cap * 14f;
                tremor = tel.IsTrappedInBlackHole ? (0.14f + cap * 0.42f) : (cap * 0.10f);
            }
            else if (tel.IsInSolarMagneticStorm)
            {
                float mag = Mathf.Clamp01(tel.MagneticFieldNormalized01);
                extraFov = mag * 1.4f;
                tremor = mag * 0.022f;
            }
        }

        private void HandleBlackHoleHorizonCrush(BlackHoleHorizonCrushEvent evt)
        {
            if (!IsActive || PhysicsWorld == null) return;
            if (CombatState.IsDamageImmune || ActiveUniqueSkills.PhaseInvulnerableActive || InvulnerabilityGuard.IsInvulnerable) return; // nave em ruptura/reconstrução, fase invulnerável ou invulnerável: sem dano nem nova explosão

            SyncMothershipStatsToPhysics(refillVitals: false);
            float dmgReduction = 1f - Mathf.Clamp01(ActiveUniqueSkills.DamageReductionFraction);
            float rawTidalDamage = (CurrentStats.MaxShieldHp + CurrentStats.MaxHullHp) * Mathf.Clamp(evt.TidalDamageRatio, 0.15f, 0.65f) * dmgReduction;
            bool emergency = CombatState.ApplyIncomingDamage(rawTidalDamage, CurrentStats, out float applied);

            TotalBlackHoleHorizonCrushes++;
            BlackHoleHorizonFlashTimer = 1.15f;
            Vector3 shipPos = _shipRoot != null ? _shipRoot.transform.position : SpaceOriginOffset;
            Vector3 bhHitPos = evt.BlackHole != null
                ? shipPos + (SpaceOriginOffset + ToV3(evt.BlackHole.Position) - shipPos).normalized * 4.5f
                : shipPos;
            NotifyShieldImpactPulse(0.95f, heavyImpact: true, hitWorldPos: bhHitPos);
            _cameraShakeTimer = Mathf.Max(_cameraShakeTimer, 0.85f);
            _cameraShakePower = Mathf.Max(_cameraShakePower, 0.88f);
            SpawnStarFlash(shipPos, new Color(0.86f, 0.36f, 1.00f), 8.5f, 0.45f, lightIntensity: 11f);
            SpawnSpaceShockwaveRing(shipPos, Quaternion.identity, new Color(1.00f, 0.24f, 0.48f), 1.5f, 18f, 0.58f);
            SpawnSparkBurst(shipPos, new Color(0.82f, 0.34f, 1.00f), 58, speed: 34f);

            string bhName = evt.BlackHole != null ? evt.BlackHole.Name : "Singularidade";
            PushDamagePopup(shipPos + Vector3.up * 2.5f,
                TLocal($"FORÇA DE MARÉ! -{applied:0} · USE DOBRA [TAB]!", $"TIDAL CRUSH! -{applied:0} · WARP [TAB] TO ESCAPE!"),
                ElementalColorPalette.IncomingDamageCrit, isCrit: true, isBig: true);
            OnToastMessage?.Invoke(TLocal(
                $"HORIZONTE DE EVENTOS ({bhName})! Dano de maré -{applied:0} — APERTE [TAB] PARA FUGIR POR DOBRA ESPACIAL!",
                $"EVENT HORIZON ({bhName})! Tidal crush -{applied:0} — PRESS [TAB] FOR QUANTUM WARP ESCAPE!"));

            if (emergency)
            {
                HandlePlayerSpaceShipFatalDeath(
                    shipPos,
                    causePt: $"ESMAGADO POR SINGULARIDADE ({bhName.ToUpperInvariant()})!",
                    causeEn: $"CRUSHED BY SINGULARITY ({bhName.ToUpperInvariant()})!",
                    relocateToPlanetaryMothership: true);
            }
        }

        private static GameObject CreateMagnetosphereShell(
            Transform parent, string name, Mesh sphereMesh, Shader magShader, Texture2D fluxTex,
            float radius, Color primaryHdr, Color auroraHdr,
            float flowSpeed, float tilingU, float tilingV, float fresnelPow, float auroraStr, float alpha)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = Vector3.one * (radius * 2f);
            go.AddComponent<MeshFilter>().sharedMesh = sphereMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var mat = new Material(magShader) { name = $"Mat_{name}" };
            if (fluxTex != null && mat.HasProperty("_FluxTex")) mat.SetTexture("_FluxTex", fluxTex);
            if (mat.HasProperty("_PrimaryColor")) mat.SetColor("_PrimaryColor", primaryHdr);
            if (mat.HasProperty("_AuroraColor")) mat.SetColor("_AuroraColor", auroraHdr);
            if (mat.HasProperty("_FlowSpeed")) mat.SetFloat("_FlowSpeed", flowSpeed);
            if (mat.HasProperty("_TilingU")) mat.SetFloat("_TilingU", tilingU);
            if (mat.HasProperty("_TilingV")) mat.SetFloat("_TilingV", tilingV);
            if (mat.HasProperty("_FresnelPower")) mat.SetFloat("_FresnelPower", fresnelPow);
            if (mat.HasProperty("_AuroraStrength")) mat.SetFloat("_AuroraStrength", auroraStr);
            if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", alpha);
            mr.sharedMaterial = mat;
            return go;
        }

        private void BuildDipoleFluxLoop(
            Transform parent, string name, float azimuthDeg, float innerRadius, float outerApexRadius,
            Color startColor, Color endColor, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.Euler(0f, azimuthDeg, 0f);

            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = false;
            lr.widthMultiplier = width;
            lr.material = _lineMat;
            lr.startColor = startColor;
            lr.endColor = endColor;

            // Equação exata de uma linha de campo dipolar magnético: r(θ) = R_max * sin²(θ)
            const int segs = 36;
            lr.positionCount = segs;
            for (int i = 0; i < segs; i++)
            {
                float t = i / (float)(segs - 1);
                float theta = Mathf.Lerp(0.24f, Mathf.PI - 0.24f, t);
                float sinT = Mathf.Sin(theta);
                float r = Mathf.Max(innerRadius, outerApexRadius * sinT * sinT);
                float x = r * sinT;
                float y = r * Mathf.Cos(theta);
                lr.SetPosition(i, new Vector3(x, y, 0f));
            }
        }

        private static Material CreateAccretionMaterial(
            Shader shader, Texture2D spiralTex, string matName,
            Color innerHdr, Color midHdr, Color outerHdr,
            float spinSpeed, float innerR, float outerFade, float doppler, float intensity)
        {
            var mat = new Material(shader) { name = matName };
            if (spiralTex != null)
            {
                if (mat.HasProperty("_DiskTex")) mat.SetTexture("_DiskTex", spiralTex);
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", spiralTex);
            }
            if (mat.HasProperty("_InnerHotColor")) mat.SetColor("_InnerHotColor", innerHdr);
            if (mat.HasProperty("_MidPlasmaColor")) mat.SetColor("_MidPlasmaColor", midHdr);
            if (mat.HasProperty("_OuterHaloColor")) mat.SetColor("_OuterHaloColor", outerHdr);
            if (mat.HasProperty("_SpinSpeed")) mat.SetFloat("_SpinSpeed", spinSpeed);
            if (mat.HasProperty("_InnerRadius")) mat.SetFloat("_InnerRadius", innerR);
            if (mat.HasProperty("_OuterFade")) mat.SetFloat("_OuterFade", outerFade);
            if (mat.HasProperty("_DopplerStrength")) mat.SetFloat("_DopplerStrength", doppler);
            if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", intensity);
            return mat;
        }

        private static void BuildPolarJetCone(
            Transform parent, string name, Mesh coneMesh, Shader magShader, Texture2D fluxTex,
            float baseRadius, float length, float ySign, Color jetHdr, Color coreHdr)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, ySign * baseRadius * 0.7f, 0f);
            go.transform.localRotation = ySign > 0f ? Quaternion.identity : Quaternion.Euler(180f, 0f, 0f);
            go.transform.localScale = new Vector3(baseRadius * 2.4f, length, baseRadius * 2.4f);

            go.AddComponent<MeshFilter>().sharedMesh = coneMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var mat = new Material(magShader) { name = $"Mat_{name}" };
            if (fluxTex != null && mat.HasProperty("_FluxTex")) mat.SetTexture("_FluxTex", fluxTex);
            if (mat.HasProperty("_PrimaryColor")) mat.SetColor("_PrimaryColor", jetHdr);
            if (mat.HasProperty("_AuroraColor")) mat.SetColor("_AuroraColor", coreHdr);
            if (mat.HasProperty("_FlowSpeed")) mat.SetFloat("_FlowSpeed", 2.4f);
            if (mat.HasProperty("_TilingU")) mat.SetFloat("_TilingU", 2.0f);
            if (mat.HasProperty("_TilingV")) mat.SetFloat("_TilingV", 4.0f);
            if (mat.HasProperty("_FresnelPower")) mat.SetFloat("_FresnelPower", 1.5f);
            if (mat.HasProperty("_AuroraStrength")) mat.SetFloat("_AuroraStrength", 0.55f);
            if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", 0.56f);
            mr.sharedMaterial = mat;
        }

        private void CreateBlackHoleInfallParticles(Transform parent, BlackHolePhysicsBody bh, Color hotCol, Color outerCol)
        {
            var go = new GameObject("BlackHoleInfallParticles");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 2f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.8f, 5.2f);
            main.maxParticles = 240;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(Mathf.Min(1f, hotCol.r), Mathf.Min(1f, hotCol.g), Mathf.Min(1f, hotCol.b), 0.92f),
                new Color(Mathf.Min(1f, outerCol.r), Mathf.Min(1f, outerCol.g), Mathf.Min(1f, outerCol.b), 0.78f));

            var em = ps.emission;
            em.rateOverTime = 58f;

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Donut;
            sh.radius = bh.AccretionOuterRadius * 0.92f;
            sh.donutRadius = bh.EventHorizonRadius * 0.45f;
            sh.rotation = new Vector3(90f, 0f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.orbitalY = new ParticleSystem.MinMaxCurve(2.6f);
            vel.radial = new ParticleSystem.MinMaxCurve(-bh.AccretionOuterRadius * 0.34f);

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.sharedMaterial = SkillWorldVfx.MaterialFor(CreateSoftSpaceDustTexture(), additive: true);
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }
        }

        private void CreateBlackHoleJetParticles(Transform parent, BlackHolePhysicsBody bh, Color jetCol)
        {
            var go = new GameObject("BlackHolePolarJetParticles");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(bh.PolarJetLength * 0.45f, bh.PolarJetLength * 0.75f);
            main.startSize = new ParticleSystem.MinMaxCurve(2.2f, 6.4f);
            main.maxParticles = 140;
            main.startColor = new Color(Mathf.Min(1f, jetCol.r), Mathf.Min(1f, jetCol.g), Mathf.Min(1f, jetCol.b), 0.85f);

            var em = ps.emission;
            em.rateOverTime = 42f;

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 6f;
            sh.radius = bh.EventHorizonRadius * 0.35f;
            sh.rotation = new Vector3(-90f, 0f, 0f);

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr != null)
            {
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.velocityScale = 0.04f;
                pr.lengthScale = 2.8f;
                pr.sharedMaterial = SkillWorldVfx.MaterialFor(CreateSoftSpaceDustTexture(), additive: true);
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
            }
        }

        private static void ResolveBlackHolePalette(
            int themeIndex,
            out Color photonHdr,
            out Color rimAccentHdr,
            out Color diskInnerHdr,
            out Color diskMidHdr,
            out Color diskOuterHdr,
            out Color jetHdr,
            out Color magHdr,
            out Color lightCol)
        {
            switch (themeIndex)
            {
                case 1: // Abismo de Malakor (Carmesim / Violeta Sombrio)
                    photonHdr = new Color(4.80f, 2.20f, 1.65f, 1f);
                    rimAccentHdr = new Color(2.40f, 0.35f, 2.95f, 1f);
                    diskInnerHdr = new Color(4.30f, 2.15f, 1.45f, 1f);
                    diskMidHdr = new Color(2.85f, 0.42f, 0.38f, 1f);
                    diskOuterHdr = new Color(1.45f, 0.22f, 2.35f, 1f);
                    jetHdr = new Color(2.25f, 0.48f, 3.10f, 1f);
                    magHdr = new Color(1.95f, 0.32f, 2.45f, 1f);
                    lightCol = new Color(1.00f, 0.36f, 0.62f);
                    break;
                case 2: // Olho do Vazio (Quasar Ciano / Índigo)
                    photonHdr = new Color(3.60f, 4.60f, 5.20f, 1f);
                    rimAccentHdr = new Color(0.55f, 1.85f, 3.85f, 1f);
                    diskInnerHdr = new Color(3.40f, 4.30f, 4.80f, 1f);
                    diskMidHdr = new Color(0.38f, 1.75f, 3.20f, 1f);
                    diskOuterHdr = new Color(0.92f, 0.36f, 2.85f, 1f);
                    jetHdr = new Color(0.75f, 2.65f, 4.10f, 1f);
                    magHdr = new Color(0.45f, 1.95f, 3.45f, 1f);
                    lightCol = new Color(0.45f, 0.88f, 1.00f);
                    break;
                case 3: // Horizonte Ômega (Supermassivo Ouro Imperial / Índigo)
                    photonHdr = new Color(5.20f, 3.85f, 1.90f, 1f);
                    rimAccentHdr = new Color(1.95f, 0.65f, 3.60f, 1f);
                    diskInnerHdr = new Color(4.60f, 3.55f, 2.10f, 1f);
                    diskMidHdr = new Color(2.80f, 1.18f, 0.24f, 1f);
                    diskOuterHdr = new Color(1.38f, 0.32f, 2.55f, 1f);
                    jetHdr = new Color(2.40f, 1.45f, 3.80f, 1f);
                    magHdr = new Color(1.85f, 0.88f, 2.95f, 1f);
                    lightCol = new Color(1.00f, 0.74f, 0.36f);
                    break;
                default: // 0: Gargantua-ANU (Clássico Interstellar Ouro-Âmbar / Violeta)
                    photonHdr = new Color(4.80f, 3.35f, 1.60f, 1f);
                    rimAccentHdr = new Color(1.55f, 0.68f, 3.25f, 1f);
                    diskInnerHdr = new Color(4.40f, 3.35f, 2.15f, 1f);
                    diskMidHdr = new Color(2.75f, 0.96f, 0.22f, 1f);
                    diskOuterHdr = new Color(1.18f, 0.36f, 2.28f, 1f);
                    jetHdr = new Color(1.40f, 1.85f, 3.60f, 1f);
                    magHdr = new Color(1.35f, 0.62f, 2.85f, 1f);
                    lightCol = new Color(1.00f, 0.68f, 0.32f);
                    break;
            }
        }

        private static Mesh BuildPlanarAccretionDiskMesh(string meshName, int radialRings, int angularSegs)
        {
            var mesh = new Mesh { name = meshName };
            int ringVerts = angularSegs + 1;
            int vertCount = (radialRings + 1) * ringVerts;
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[radialRings * angularSegs * 6];

            int vi = 0;
            for (int r = 0; r <= radialRings; r++)
            {
                float rf = Mathf.Lerp(0.14f, 0.50f, r / (float)radialRings);
                for (int a = 0; a <= angularSegs; a++)
                {
                    float ang = (a / (float)angularSegs) * Mathf.PI * 2f;
                    float x = Mathf.Cos(ang) * rf;
                    float z = Mathf.Sin(ang) * rf;
                    verts[vi] = new Vector3(x, 0f, z);
                    uvs[vi] = new Vector2(0.5f + x, 0.5f + z);
                    vi++;
                }
            }

            int ti = 0;
            for (int r = 0; r < radialRings; r++)
            {
                for (int a = 0; a < angularSegs; a++)
                {
                    int c0 = r * ringVerts + a;
                    int c1 = c0 + 1;
                    int n0 = (r + 1) * ringVerts + a;
                    int n1 = n0 + 1;
                    tris[ti++] = c0; tris[ti++] = n0; tris[ti++] = c1;
                    tris[ti++] = c1; tris[ti++] = n0; tris[ti++] = n1;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildTaperedJetConeMesh(string meshName, int segs)
        {
            var mesh = new Mesh { name = meshName };
            int rings = 6;
            int ringVerts = segs + 1;
            var verts = new Vector3[(rings + 1) * ringVerts];
            var uvs = new Vector2[(rings + 1) * ringVerts];
            var colors = new Color[(rings + 1) * ringVerts];
            var tris = new int[rings * segs * 6];

            int vi = 0;
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                // Estreito na base do polo e se expandindo em feixe colimado que desvanece na ponta
                float rad = Mathf.Lerp(0.12f, 0.72f, Mathf.Pow(t, 0.75f));
                float alpha = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * (1f - t * 0.45f);
                if (r == 0) alpha = 0.25f;
                if (r == rings) alpha = 0f;
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float ang = u * Mathf.PI * 2f;
                    verts[vi] = new Vector3(Mathf.Cos(ang) * rad, t, Mathf.Sin(ang) * rad);
                    uvs[vi] = new Vector2(u, t);
                    colors[vi] = new Color(1f, 1f, 1f, alpha);
                    vi++;
                }
            }

            int ti = 0;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int c0 = r * ringVerts + s;
                    int c1 = c0 + 1;
                    int n0 = (r + 1) * ringVerts + s;
                    int n1 = n0 + 1;
                    tris[ti++] = c0; tris[ti++] = n0; tris[ti++] = c1;
                    tris[ti++] = c1; tris[ti++] = n0; tris[ti++] = n1;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
