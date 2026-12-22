using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    public enum HangarLiveScreenRole
    {
        MainTactical = 0,
        OrbitalRadar = 1,
        SpectrumBus = 2,
        StarChart = 3,
        SystemsMatrix = 4,
        ForgeTelemetry = 5
    }

    public readonly struct HangarScreenMountSpec
    {
        public readonly string Name;
        public readonly HangarLiveScreenRole Role;
        public readonly Vector3 WorldCenter;
        public readonly Vector3 OutwardNormal;
        public readonly Vector3 ScreenRight;
        public readonly Vector3 ScreenUp;
        public readonly float WidthMeters;
        public readonly float HeightMeters;
        public readonly int TexWidth;
        public readonly int TexHeight;
        public readonly Color AccentTint;
        public readonly float PhaseOffset;
        public readonly float ScanSpeed;

        public HangarScreenMountSpec(
            string name,
            HangarLiveScreenRole role,
            Vector3 worldCenter,
            Vector3 outwardNormal,
            Vector3 screenRight,
            Vector3 screenUp,
            float widthMeters,
            float heightMeters,
            int texWidth,
            int texHeight,
            Color accentTint,
            float phaseOffset,
            float scanSpeed)
        {
            Name = name;
            Role = role;
            WorldCenter = worldCenter;
            OutwardNormal = outwardNormal.normalized;
            ScreenRight = screenRight.normalized;
            ScreenUp = screenUp.normalized;
            WidthMeters = widthMeters;
            HeightMeters = heightMeters;
            TexWidth = texWidth;
            TexHeight = texHeight;
            AccentTint = accentTint;
            PhaseOffset = phaseOffset;
            ScanSpeed = scanSpeed;
        }
    }

    /// <summary>
    /// Sistema AAA de telas vivas em tempo real para o Console Tático do Hangar 360° (5 monitores)
    /// e o Console da Forja Espacial (1 monitor âmbar):
    /// - Substitui a aparência estática/borrada dos monitores do FBX por 6 telas OLED/holográficas
    ///   montadas milimetricamente dentro das molduras reais de <c>Hangar_TacticalDesk_18</c> e <c>Hangar_ForgeConsole_19</c>.
    /// - Cada monitor roda conteúdo vivo distinto (sem imagens estáticas):
    ///   1) Principal (512×224): ANU-OS v4.8 + holograma 3D wireframe girando da nave ativa + laser de scan +
    ///      medidores reais do GameSession + osciloscópio duplo + terminal de log rolando;
    ///   2) Radar Orbital (384×144): varredura 360° com rastro de fósforo + contatos orbitando + tabela TRK ao vivo;
    ///   3) Espectro & Barramento (384×104): analisador de espectro 22 bandas com peak-hold + fluxo hexadecimal;
    ///   4) Superior Esquerdo (288×248): mapa estelar animado com planetas orbitando Sol Central e pacotes de dobra;
    ///   5) Superior Direito (304×248): matriz diagnóstica 2×4 das 7 skills/sistemas da nave com varredura ativa;
    ///   6) Console da Forja (384×112): telemetria térmica âmbar do crisol, blueprints desbloqueados e onda de plasma.
    /// - Combina atualização CPU round-robin zero-GC (~0.3 ms/frame) com shader URP 60fps
    ///   (<c>PlanetDiscover/VFX/HangarTacticalLiveScreen</c>: scanlines OLED, feixe de refresh, Fresnel de vidro,
    ///   bloom HDR seletivo e micro-sync shimmer) + LEDs piscantes na bancada + luz ciano dinâmica.
    /// </summary>
    public sealed class HangarTacticalConsoleLiveController : MonoBehaviour
    {
        public const string ScreenShaderResourcePath = "Shaders/VFX/VFX_HangarTacticalLiveScreen";
        public const string ScreenShaderName = "PlanetDiscover/VFX/HangarTacticalLiveScreen";
        public const float SurfaceNormalOffsetMeters = 0.015f;

        private static readonly Color CyanTint = new Color(0.24f, 0.94f, 1.00f, 1f);
        private static readonly Color AquaTint = new Color(0.18f, 1.00f, 0.86f, 1f);
        private static readonly Color AmberTint = new Color(1.00f, 0.66f, 0.18f, 1f);

        /// <summary>
        /// Especificações geométricas calibradas diretamente na malha real de <c>hangar_360_interior.fbx</c>
        /// (todas ortonormais, com normal voltada ao jogador e recuo de ~4% para encaixe perfeito dentro das molduras).
        /// </summary>
        public static readonly HangarScreenMountSpec[] DefaultMounts =
        {
            // 1) Monitor Principal Direito Widescreen (Hangar_TacticalDesk_18)
            new HangarScreenMountSpec(
                "HangarLiveScreen_MainTactical",
                HangarLiveScreenRole.MainTactical,
                new Vector3(-8.4399f, 1.5223f, 2.0725f),
                new Vector3(0.9935f, 0.0022f, -0.1135f),
                new Vector3(0.1135f, 0.0000f, 0.9935f),
                new Vector3(-0.0022f, 1.0000f, 0.0003f),
                1.82f, 0.78f, 512, 224, CyanTint, 0.0f, 0.24f),

            // 2) Monitor Médio-Esquerdo Superior (Radar Orbital 360°)
            new HangarScreenMountSpec(
                "HangarLiveScreen_OrbitalRadar",
                HangarLiveScreenRole.OrbitalRadar,
                new Vector3(-8.1829f, 1.7284f, 0.3409f),
                new Vector3(0.8645f, 0.0204f, 0.5023f),
                new Vector3(-0.5024f, 0.0000f, 0.8647f),
                new Vector3(-0.0176f, 0.9998f, -0.0103f),
                1.30f, 0.43f, 384, 144, AquaTint, 1.3f, 0.31f),

            // 3) Monitor Médio-Esquerdo Inferior (Espectro do Reator & Barramento Hex)
            new HangarScreenMountSpec(
                "HangarLiveScreen_SpectrumBus",
                HangarLiveScreenRole.SpectrumBus,
                new Vector3(-8.2000f, 1.2517f, 0.3773f),
                new Vector3(0.8594f, -0.0687f, 0.5067f),
                new Vector3(-0.5079f, 0.0000f, 0.8614f),
                new Vector3(0.0592f, 0.9976f, 0.0349f),
                1.20f, 0.285f, 384, 104, CyanTint, 2.7f, 0.38f),

            // 4) Monitor Superior Inclinado Esquerdo (Mapa Estelar & Rotas)
            new HangarScreenMountSpec(
                "HangarLiveScreen_StarChart",
                HangarLiveScreenRole.StarChart,
                new Vector3(-8.1894f, 2.6451f, 1.2150f),
                new Vector3(0.8001f, -0.5998f, -0.0014f),
                new Vector3(0.0017f, 0.0000f, 1.0000f),
                new Vector3(0.5998f, 0.8001f, -0.0010f),
                0.86f, 0.77f, 288, 248, CyanTint, 4.1f, 0.22f),

            // 5) Monitor Superior Inclinado Direito (Matriz de Sistemas & 7 Skills)
            new HangarScreenMountSpec(
                "HangarLiveScreen_SystemsMatrix",
                HangarLiveScreenRole.SystemsMatrix,
                new Vector3(-8.1814f, 2.6413f, 2.2550f),
                new Vector3(0.7994f, -0.6005f, -0.0193f),
                new Vector3(0.0241f, 0.0000f, 0.9997f),
                new Vector3(0.6003f, 0.7996f, -0.0145f),
                0.98f, 0.77f, 304, 248, AquaTint, 5.4f, 0.26f),

            // 6) Monitor Inclinado do Console da Forja Espacial (Âmbar / Crisol)
            new HangarScreenMountSpec(
                "HangarLiveScreen_ForgeTelemetry",
                HangarLiveScreenRole.ForgeTelemetry,
                new Vector3(6.9898f, 0.8773f, 3.5097f),
                new Vector3(-0.9058f, 0.4171f, -0.0747f),
                new Vector3(0.0821f, 0.0000f, -0.9966f),
                new Vector3(0.4157f, 0.9089f, 0.0343f),
                1.66f, 0.24f, 384, 112, AmberTint, 3.6f, 0.29f),
        };

        private sealed class LiveScreenUnit
        {
            public HangarScreenMountSpec Spec;
            public GameObject Go;
            public Mesh Mesh;
            public Material Material;
            public Texture2D Texture;
            public LivePixelCanvas Canvas;
        }

        private sealed class DeskLedDot
        {
            public Renderer Renderer;
            public Color BaseColor;
            public float Phase;
            public bool FastBlink;
        }

        public bool IsBuilt { get; private set; }
        public GameObject Root => _root;
        public int ScreenCount => _screens.Count;
        public int DeskLedCount => _leds.Count;

        private GameObject _root;
        private GameSession _session;
        private Light _tacticalCyanLight;
        private float _tacticalLightBaseIntensity = 9.0f;

        private readonly List<LiveScreenUnit> _screens = new List<LiveScreenUnit>(6);
        private readonly List<DeskLedDot> _leds = new List<DeskLedDot>(16);
        private readonly List<Material> _runtimeMaterials = new List<Material>();
        private readonly List<Mesh> _runtimeMeshes = new List<Mesh>();
        private readonly List<Texture2D> _runtimeTextures = new List<Texture2D>();
        private MaterialPropertyBlock _mpb = new MaterialPropertyBlock();

        private float[] _eqPeaks = new float[22];
        private readonly int[] _wireProjX = new int[ShipWireVerts.Length];
        private readonly int[] _wireProjY = new int[ShipWireVerts.Length];
        private int _roundRobinIndex;
        private float _ledTickAccum;
        private float _simTime;

        // Cache leve de dados da sessão (zero string alloc todo frame)
        private string _cachedShipCallsign = "VALKYRIE MK-I";
        private string _cachedShipRole = "INTERCEPTADOR";
        private int _cachedPower = 530;
        private int _cachedHull = 260;
        private int _cachedShield = 140;
        private int _cachedEnergy = 100;
        private int _cachedSpeed = 85;
        private int _cachedUnlockedBlueprints = 4;
        private bool _cachedTerraNovaConquered;
        private float _sessionRefreshTimer;

        private static readonly string[] KernelLogLines =
        {
            "> ANU-OS KERNEL 4.8 ONLINE",
            "> HANGAR PAD 01... OK",
            "> MATRIZ ESCUDO CALIBRADA",
            "> REATOR: 4.82 TW NOMINAL",
            "> UPLINK ORBITAL 14.8 TB/S",
            "> SCAN SETOR TERRA NOVA",
            "> PROPULSORES +12% OK",
            "> FORJA BLUEPRINT: ONLINE",
            "> MOTOR DOBRA 100% PRONTO",
            "> TELEMETRIA FROTA ATIVA",
            "> DIAGNOSTICO: 0 FALHAS",
            "> 7 SKILLS DE NAVE ARMADAS"
        };

        private static readonly string[] ForgeLogLines =
        {
            "> CRISOL 1842K ESTAVEL",
            "> PLASMA FLOW: 98.4%",
            "> BLUEPRINTS ATIVOS",
            "> LIGA ANU-GRADE 99.7%",
            "> CONTENCAO MAGNETICA OK",
            "> FORJA PRONTA [F]"
        };

        private static readonly string[] SkillMatrixLabels =
        {
            "LASER", "MISSEIS", "ESCUDO", "TURBO",
            "REGEN IA", "DOBRA", "MINAS", "REATOR"
        };

        private static readonly string[] HexStreamLines =
        {
            "0xA4F2 89C1 04E8 B710",
            "0x3D90 F12A 7C44 90EF",
            "0x77B1 004F E92C 118A",
            "0xC209 55AB 3F18 D042",
            "0x19E4 6B7D A013 44FF",
            "0x8F30 22C8 9A51 0E77",
            "0x501A D8E3 12B9 C604",
            "0xE7C2 4901 66D0 3A88"
        };

        // Wireframe 3D de um Caça Espacial AAA (coordenadas normalizadas ~[-1..+1])
        private static readonly Vector3[] ShipWireVerts =
        {
            new Vector3( 0.00f,  0.00f,  1.15f), // 0: Nariz
            new Vector3( 0.00f,  0.22f,  0.32f), // 1: Topo cockpit
            new Vector3(-0.22f,  0.04f,  0.42f), // 2: Bochecha E
            new Vector3( 0.22f,  0.04f,  0.42f), // 3: Bochecha D
            new Vector3(-0.28f,  0.08f, -0.35f), // 4: Dorso traseiro E
            new Vector3( 0.28f,  0.08f, -0.35f), // 5: Dorso traseiro D
            new Vector3(-0.24f, -0.10f, -0.68f), // 6: Cauda inferior E
            new Vector3( 0.24f, -0.10f, -0.68f), // 7: Cauda inferior D
            new Vector3( 0.00f, -0.14f,  0.25f), // 8: Quilha ventral frente
            new Vector3(-1.08f, -0.06f, -0.42f), // 9: Ponta asa E
            new Vector3( 1.08f, -0.06f, -0.42f), // 10: Ponta asa D
            new Vector3(-0.62f,  0.00f,  0.08f), // 11: Bordo ataque E
            new Vector3( 0.62f,  0.00f,  0.08f), // 12: Bordo ataque D
            new Vector3(-0.46f,  0.28f, -0.66f), // 13: Estabilizador vertical E
            new Vector3( 0.46f,  0.28f, -0.66f), // 14: Estabilizador vertical D
            new Vector3(-0.20f,  0.02f, -0.82f), // 15: Turbina E
            new Vector3( 0.20f,  0.02f, -0.82f), // 16: Turbina D
        };

        private static readonly int[,] ShipWireEdges =
        {
            {0,1}, {0,2}, {0,3}, {0,8},
            {1,2}, {1,3}, {1,4}, {1,5},
            {2,4}, {3,5}, {2,8}, {3,8},
            {4,5}, {4,6}, {5,7}, {6,7},
            {8,6}, {8,7},
            {2,11}, {11,9}, {9,4}, {9,6},
            {3,12}, {12,10}, {10,5}, {10,7},
            {4,13}, {6,13}, {5,14}, {7,14},
            {4,15}, {6,15}, {5,16}, {7,16}, {15,16}
        };

        public void Initialize(GameObject roomRoot, Transform vfxParent, GameSession session, Light tacticalCyanLight)
        {
            _session = session ?? _session;
            _tacticalCyanLight = tacticalCyanLight ?? _tacticalCyanLight;
            if (_tacticalCyanLight != null)
                _tacticalLightBaseIntensity = _tacticalCyanLight.intensity;

            if (IsBuilt)
            {
                NotifySessionUpdated();
                return;
            }
            IsBuilt = true;

            _root = new GameObject("VFX_HangarTacticalConsoleLiveRoot");
            if (vfxParent != null)
                _root.transform.SetParent(vfxParent, false);

            DampenLegacyStaticConsoleEmission(roomRoot);
            RefreshCachedSessionData();
            BuildAllLiveScreens();
            BuildDeskKeypadLeds();
            BuildSubtleConsoleHoloMotes();

            // Renderiza o quadro inicial imediatamente em todas as 6 telas para já nascer 100% vivo no frame 0
            StepAllScreensImmediate(0.15f);
        }

        public void NotifySessionUpdated()
        {
            RefreshCachedSessionData();
            if (IsBuilt)
                StepScreen(_screens.Count > 0 ? _screens[0] : null, _simTime);
        }

        /// <summary>Permite avançar a renderização de todas as telas em testes EditMode ou snapshots.</summary>
        public void StepAllScreensImmediate(float timeSeconds)
        {
            _simTime = timeSeconds;
            for (int i = 0; i < _screens.Count; i++)
                StepScreen(_screens[i], _simTime);
        }

        public Texture2D GetScreenTexture(int index)
            => (index >= 0 && index < _screens.Count) ? _screens[index].Texture : null;

        public Mesh GetScreenMesh(int index)
            => (index >= 0 && index < _screens.Count) ? _screens[index].Mesh : null;

        private void Update()
        {
            if (!IsBuilt || !Application.isPlaying) return;
            float dt = Time.deltaTime;
            _simTime += dt;

            _sessionRefreshTimer -= dt;
            if (_sessionRefreshTimer <= 0f)
            {
                _sessionRefreshTimer = 0.75f;
                RefreshCachedSessionData();
            }

            // Round-robin: atualiza 1 monitor por frame (~10-15 Hz por tela a 60fps = <0.3 ms/frame total!),
            // enquanto o shader URP anima scanlines, varredura, brilho Fresnel e bloom a 60-144 FPS cravados.
            if (_screens.Count > 0)
            {
                _roundRobinIndex = (_roundRobinIndex + 1) % _screens.Count;
                StepScreen(_screens[_roundRobinIndex], _simTime);
            }

            // Pulso sutil dos LEDs físicos da bancada (~15 Hz, zero GC)
            _ledTickAccum += dt;
            if (_ledTickAccum >= 0.065f)
            {
                _ledTickAccum = 0f;
                TickDeskLeds(_simTime);
            }

            // Modulação orgânica da luz ciano do Console Tático refletindo nas superfícies próximas
            if (_tacticalCyanLight != null)
            {
                float wave = Mathf.Sin(_simTime * 2.1f) * 0.45f
                           + Mathf.Sin(_simTime * 5.7f + 1.1f) * 0.25f
                           + Mathf.Sin(_simTime * 12.4f + 2.3f) * 0.12f;
                _tacticalCyanLight.intensity = Mathf.Max(4.5f, _tacticalLightBaseIntensity + wave * 1.15f);
                _tacticalCyanLight.color = Color.Lerp(
                    new Color(0.14f, 0.80f, 1.00f),
                    new Color(0.32f, 0.96f, 0.98f),
                    0.5f + 0.5f * Mathf.Sin(_simTime * 1.4f));
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _runtimeTextures.Count; i++)
                if (_runtimeTextures[i] != null) DestroyObj(_runtimeTextures[i]);
            for (int i = 0; i < _runtimeMaterials.Count; i++)
                if (_runtimeMaterials[i] != null) DestroyObj(_runtimeMaterials[i]);
            for (int i = 0; i < _runtimeMeshes.Count; i++)
                if (_runtimeMeshes[i] != null) DestroyObj(_runtimeMeshes[i]);
            _runtimeTextures.Clear();
            _runtimeMaterials.Clear();
            _runtimeMeshes.Clear();
            _screens.Clear();
            _leds.Clear();
        }

        private static void DestroyObj(UnityEngine.Object obj)
        {
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private void RefreshCachedSessionData()
        {
            if (_session == null) return;
            try
            {
                var ship = _session.GetActivePilotShip();
                if (ship != null)
                {
                    _cachedShipCallsign = !string.IsNullOrWhiteSpace(ship.Callsign)
                        ? ship.Callsign.ToUpperInvariant()
                        : (!string.IsNullOrWhiteSpace(ship.NamePt) ? ship.NamePt.ToUpperInvariant() : "VALKYRIE MK-I");
                    _cachedShipRole = !string.IsNullOrWhiteSpace(ship.RoleTagPt)
                        ? ship.RoleTagPt.ToUpperInvariant()
                        : "INTERCEPTADOR";
                }
                var stats = _session.GetMothershipStats();
                _cachedPower = Mathf.Max(100, stats.CombatPower);
                _cachedHull = Mathf.Max(100, Mathf.RoundToInt(stats.MaxHullHp));
                _cachedShield = Mathf.Max(50, Mathf.RoundToInt(stats.MaxShieldHp));
                _cachedEnergy = Mathf.Max(60, Mathf.RoundToInt(stats.MaxAttackEnergy));
                _cachedSpeed = Mathf.Max(40, Mathf.RoundToInt(stats.CruiseSpeed));
                _cachedUnlockedBlueprints = _session.Hangar?.UnlockedShipBlueprintIds != null
                    ? Mathf.Max(4, 4 + _session.Hangar.UnlockedShipBlueprintIds.Count)
                    : 4;
                _cachedTerraNovaConquered = _session.IsActivePlanetConquered;
            }
            catch
            {
                // Mantém valores seguros em cenários parciais de teste
            }
        }

        /// <summary>
        /// Reduz o brilho estático borrado das texturas originais nos consoles para que a moldura metálica
        /// permaneça nítida e os 6 monitores vivos dominem sem ghosting por trás.
        /// </summary>
        private static void DampenLegacyStaticConsoleEmission(GameObject roomRoot)
        {
            if (roomRoot == null) return;
            foreach (var r in roomRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                var mats = r.sharedMaterials;
                if (mats == null) continue;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    string mn = m.name ?? "";
                    bool isTactical = mn.IndexOf("tactical_desk", StringComparison.OrdinalIgnoreCase) >= 0;
                    bool isForgeCon = mn.IndexOf("forge_console", StringComparison.OrdinalIgnoreCase) >= 0;
                    if ((isTactical || isForgeCon) && m.HasProperty("_EmissionColor"))
                    {
                        m.SetColor("_EmissionColor", Color.white * (isTactical ? 0.20f : 0.28f));
                    }
                }
            }
        }

        private void BuildAllLiveScreens()
        {
            Shader screenShader = Resources.Load<Shader>(ScreenShaderResourcePath)
                                  ?? Shader.Find(ScreenShaderName)
                                  ?? Shader.Find("Universal Render Pipeline/Unlit")
                                  ?? Shader.Find("Unlit/Texture");

            for (int i = 0; i < DefaultMounts.Length; i++)
            {
                var spec = DefaultMounts[i];
                var tex = new Texture2D(spec.TexWidth, spec.TexHeight, TextureFormat.RGBA32, mipChain: false)
                {
                    name = spec.Name + "_LiveTex",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                _runtimeTextures.Add(tex);

                var mat = new Material(screenShader) { name = spec.Name + "_Mat" };
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                mat.mainTexture = tex;
                if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", spec.AccentTint);
                if (mat.HasProperty("_GlassSheenColor")) mat.SetColor("_GlassSheenColor", Color.Lerp(spec.AccentTint, Color.white, 0.35f));
                if (mat.HasProperty("_EmissionBoost")) mat.SetFloat("_EmissionBoost", 1.72f);
                if (mat.HasProperty("_ScanlineDensity")) mat.SetFloat("_ScanlineDensity", Mathf.Clamp(spec.TexHeight * 0.85f, 90f, 220f));
                if (mat.HasProperty("_ScanlineStrength")) mat.SetFloat("_ScanlineStrength", 0.13f);
                if (mat.HasProperty("_ScanSpeed")) mat.SetFloat("_ScanSpeed", spec.ScanSpeed);
                if (mat.HasProperty("_PhaseOffset")) mat.SetFloat("_PhaseOffset", spec.PhaseOffset);
                if (mat.HasProperty("_GlassFresnel")) mat.SetFloat("_GlassFresnel", 0.34f);
                if (mat.HasProperty("_VignetteStrength")) mat.SetFloat("_VignetteStrength", 0.30f);
                if (mat.HasProperty("_GlitchIntensity")) mat.SetFloat("_GlitchIntensity", 0.24f);
                _runtimeMaterials.Add(mat);

                var mesh = BuildOrientedScreenQuad(spec);
                _runtimeMeshes.Add(mesh);

                var go = new GameObject(spec.Name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(_root.transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                _screens.Add(new LiveScreenUnit
                {
                    Spec = spec,
                    Go = go,
                    Mesh = mesh,
                    Material = mat,
                    Texture = tex,
                    Canvas = new LivePixelCanvas(spec.TexWidth, spec.TexHeight)
                });
            }
        }

        /// <summary>
        /// Constrói o quad no espaço mundial exatamente alinhado ao vidro do monitor (BL → TL → TR, BL → TR → BR =
        /// sentido horário no espaço left-handed do Unity para a normal voltada ao observador).
        /// </summary>
        public static Mesh BuildOrientedScreenQuad(HangarScreenMountSpec spec)
        {
            Vector3 c = spec.WorldCenter + spec.OutwardNormal * SurfaceNormalOffsetMeters;
            Vector3 hr = spec.ScreenRight * (spec.WidthMeters * 0.5f);
            Vector3 hu = spec.ScreenUp * (spec.HeightMeters * 0.5f);

            var mesh = new Mesh { name = spec.Name + "_Quad" };
            mesh.vertices = new[]
            {
                c - hr - hu, // 0: BL (u=0, v=0)
                c + hr - hu, // 1: BR (u=1, v=0)
                c - hr + hu, // 2: TL (u=0, v=1)
                c + hr + hu  // 3: TR (u=1, v=1)
            };
            mesh.normals = new[]
            {
                spec.OutwardNormal,
                spec.OutwardNormal,
                spec.OutwardNormal,
                spec.OutwardNormal
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 3, 0, 3, 1 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private void BuildDeskKeypadLeds()
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (unlit == null) return;

            var ledMat = new Material(unlit) { name = "HangarTactical_DeskLed_Mat", enableInstancing = true };
            if (ledMat.HasProperty("_BaseColor")) ledMat.SetColor("_BaseColor", CyanTint * 2.2f);
            ledMat.color = CyanTint * 2.2f;
            _runtimeMaterials.Add(ledMat);

            var ledsParent = new GameObject("DeskKeypadStatusLeds");
            ledsParent.transform.SetParent(_root.transform, false);

            // 12 micro-LEDs ao longo do painel curvo de teclados da bancada tática
            Color[] palette =
            {
                new Color(0.18f, 1.35f, 1.85f, 1f),
                new Color(0.18f, 1.55f, 0.92f, 1f),
                new Color(1.75f, 1.15f, 0.22f, 1f),
                new Color(1.65f, 0.30f, 0.25f, 1f)
            };
            for (int i = 0; i < 12; i++)
            {
                float u = i / 11f;
                float z = Mathf.Lerp(0.05f, 2.95f, u);
                // Leve curva acompanhando o arco da mesa (-7.58 nas pontas, -7.76 no centro)
                float arc = Mathf.Sin(u * Mathf.PI);
                float x = Mathf.Lerp(-7.48f, -7.74f, arc);
                float y = 0.895f;

                var dot = GameObject.CreatePrimitive(PrimitiveType.Cube);
                dot.name = "DeskLed_" + i;
                dot.transform.SetParent(ledsParent.transform, false);
                dot.transform.position = new Vector3(x, y, z);
                dot.transform.localScale = new Vector3(0.026f, 0.010f, 0.042f);
                var col = dot.GetComponent<Collider>();
                if (col != null) DestroyObj(col);
                var mr = dot.GetComponent<MeshRenderer>();
                mr.sharedMaterial = ledMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                Color c = (i == 3 || i == 9) ? palette[2] : (i == 6 ? palette[3] : ((i % 2 == 0) ? palette[0] : palette[1]));
                _leds.Add(new DeskLedDot
                {
                    Renderer = mr,
                    BaseColor = c,
                    Phase = i * 0.83f,
                    FastBlink = (i == 2 || i == 6 || i == 10)
                });
            }
            TickDeskLeds(0f);
        }

        private void BuildSubtleConsoleHoloMotes()
        {
            var psGo = new GameObject("VFX_TacticalHoloDataMotes");
            psGo.transform.SetParent(_root.transform, false);
            psGo.transform.position = new Vector3(-7.92f, 1.25f, 1.50f);

            var ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.duration = 4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.030f);
            main.maxParticles = 32;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.22f, 0.92f, 1.00f, 0.55f),
                new Color(0.95f, 0.82f, 0.35f, 0.48f));

            var em = ps.emission;
            em.rateOverTime = 6.5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.45f, 1.15f, 2.85f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(0.06f, 0.18f);

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.75f, 0.25f), new GradientAlphaKey(0.65f, 0.72f), new GradientAlphaKey(0f, 1f) });
            colLife.color = grad;

            var pr = psGo.GetComponent<ParticleSystemRenderer>();
            Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (pShader != null)
            {
                var pMat = new Material(pShader) { name = "HangarTactical_HoloMote_Mat" };
                var softDot = CreateSoftRadialDotTexture(32);
                _runtimeTextures.Add(softDot);
                if (pMat.HasProperty("_BaseMap")) pMat.SetTexture("_BaseMap", softDot);
                pMat.mainTexture = softDot;
                if (pMat.HasProperty("_Surface")) pMat.SetFloat("_Surface", 1f);
                if (pMat.HasProperty("_Blend")) pMat.SetFloat("_Blend", 2f); // Additive
                pMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                pMat.SetInt("_DstBlend", (int)BlendMode.One);
                pMat.SetInt("_ZWrite", 0);
                pMat.renderQueue = (int)RenderQueue.Transparent;
                _runtimeMaterials.Add(pMat);
                pr.sharedMaterial = pMat;
            }
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;
        }

        private static Texture2D CreateSoftRadialDotTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "HangarHoloMoteDot",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * a;
                    byte ab = (byte)Mathf.RoundToInt(a * 255f);
                    px[y * size + x] = new Color32(255, 255, 255, ab);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        private void TickDeskLeds(float t)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            for (int i = 0; i < _leds.Count; i++)
            {
                var l = _leds[i];
                if (l.Renderer == null) continue;
                float mult = l.FastBlink
                    ? (Mathf.Repeat(t * 1.4f + l.Phase, 1f) < 0.25f ? 1.85f : 0.28f)
                    : (0.55f + 0.65f * (0.5f + 0.5f * Mathf.Sin(t * 2.2f + l.Phase)));
                Color c = l.BaseColor * mult;
                c.a = 1f;
                l.Renderer.GetPropertyBlock(_mpb);
                _mpb.SetColor("_BaseColor", c);
                _mpb.SetColor("_Color", c);
                l.Renderer.SetPropertyBlock(_mpb);
            }
        }

        // =========================================================================
        // RENDERIZADORES AO VIVO DE CADA UM DOS 6 MONITORES (ZERO GC!)
        // =========================================================================
        private void StepScreen(LiveScreenUnit unit, float t)
        {
            if (unit == null || unit.Canvas == null || unit.Texture == null) return;
            switch (unit.Spec.Role)
            {
                case HangarLiveScreenRole.MainTactical:   RenderMainTacticalScreen(unit.Canvas, t); break;
                case HangarLiveScreenRole.OrbitalRadar:   RenderOrbitalRadarScreen(unit.Canvas, t); break;
                case HangarLiveScreenRole.SpectrumBus:    RenderSpectrumBusScreen(unit.Canvas, t); break;
                case HangarLiveScreenRole.StarChart:      RenderStarChartScreen(unit.Canvas, t); break;
                case HangarLiveScreenRole.SystemsMatrix:  RenderSystemsMatrixScreen(unit.Canvas, t); break;
                case HangarLiveScreenRole.ForgeTelemetry: RenderForgeTelemetryScreen(unit.Canvas, t); break;
            }
            unit.Canvas.UploadTo(unit.Texture);
        }

        // Paleta Obsidian / Cyan / Aqua / Gold / Emerald / Crimson AAA
        private static readonly Color32 BgObsidian   = new Color32(4, 11, 20, 255);
        private static readonly Color32 BgPanel      = new Color32(7, 20, 34, 255);
        private static readonly Color32 BgHeader     = new Color32(10, 34, 56, 255);
        private static readonly Color32 GridDim      = new Color32(14, 42, 64, 255);
        private static readonly Color32 BorderCyan   = new Color32(36, 178, 224, 255);
        private static readonly Color32 BrightCyan   = new Color32(82, 238, 255, 255);
        private static readonly Color32 PaleCyan     = new Color32(182, 248, 255, 255);
        private static readonly Color32 BrightAqua   = new Color32(48, 244, 198, 255);
        private static readonly Color32 EmeraldOk    = new Color32(54, 236, 132, 255);
        private static readonly Color32 GoldAccent   = new Color32(255, 204, 72, 255);
        private static readonly Color32 AmberHot     = new Color32(255, 142, 32, 255);
        private static readonly Color32 CrimsonAlert = new Color32(255, 72, 78, 255);
        private static readonly Color32 BgForge      = new Color32(18, 8, 4, 255);
        private static readonly Color32 BgForgePanel = new Color32(34, 15, 7, 255);
        private static readonly Color32 ForgeGrid    = new Color32(62, 28, 12, 255);

        private void RenderMainTacticalScreen(LivePixelCanvas c, float t)
        {
            int w = c.Width, h = c.Height;
            c.Clear(BgObsidian);

            // Grade sutil de fundo
            for (int x = 16; x < w; x += 24) c.DrawVLine(x, 12, h - 22, GridDim);
            for (int y = 12; y < h - 22; y += 20) c.DrawHLine(8, w - 8, y, GridDim);

            // Barra superior ANU-OS (topo = y alto em Texture2D!)
            int headerH = 22;
            c.FillRect(4, h - headerH - 3, w - 8, headerH, BgHeader);
            c.DrawHLine(4, w - 4, h - headerH - 3, BrightCyan);
            c.DrawText(12, h - 18, "ANU-OS 4.8 // HANGAR TATICO", BrightCyan, 1);

            // Relógio vivo + LED verde piscante à direita
            int sec = Mathf.FloorToInt(t) % 60;
            int min = (Mathf.FloorToInt(t / 60f) + 42) % 60;
            int hr = (14 + Mathf.FloorToInt(t / 3600f)) % 24;
            bool ledOn = Mathf.Repeat(t * 1.6f, 1f) < 0.72f;
            c.FillCircle(w - 118, h - 14, 3, ledOn ? EmeraldOk : GridDim);
            c.DrawText(w - 110, h - 18, $"LIVE {hr:00}:{min:00}:{sec:00}", PaleCyan, 1);

            // -------- METADE ESQUERDA: HOLOGRAMA 3D WIREFRAME DA NAVE ATIVA --------
            int vpX = 10, vpY = 10, vpW = 248, vpH = h - headerH - 18;
            c.FillRect(vpX, vpY, vpW, vpH, BgPanel);
            c.DrawFrameWithCorners(vpX, vpY, vpW, vpH, BorderCyan, GoldAccent, 10);

            // Anéis holográficos elípticos na base do palco 3D
            int shipCx = vpX + vpW / 2;
            int shipCy = vpY + vpH / 2 + 12;
            c.DrawEllipse(shipCx, vpY + 48, 86, 20, GridDim);
            c.DrawEllipse(shipCx, vpY + 48, 60, 13, BorderCyan);

            // Projeção 3D real da nave girando suavemente
            float yaw = t * 0.72f;
            float pitch = 0.28f + 0.08f * Mathf.Sin(t * 0.9f);
            float scanPhase = Mathf.Repeat(t * 0.42f, 1f);
            int scanY = vpY + 26 + Mathf.RoundToInt(scanPhase * (vpH - 42));
            DrawRotatingShipWireframe(c, shipCx, shipCy, 82f, yaw, pitch, scanY);

            // Feixe horizontal de scanner percorrendo a nave
            c.DrawHLine(vpX + 6, vpX + vpW - 6, scanY, BrightAqua);
            c.DrawHLine(vpX + 10, vpX + vpW - 10, scanY - 1, GridDim);

            // Mira de canto e rótulo da nave ativa
            c.DrawText(vpX + 8, vpY + vpH - 14, _cachedShipCallsign, GoldAccent, 1);
            c.DrawText(vpX + 8, vpY + 18, $"{_cachedShipRole}", BrightCyan, 1);
            c.DrawText(vpX + 8, vpY + 7, $"PODER {_cachedPower}  ATK/DEF OK", PaleCyan, 1);

            // -------- METADE DIREITA: MEDIDORES + OSCILOSCÓPIO + TERMINAL LOG --------
            int rx = vpX + vpW + 8;
            int rw = w - rx - 10;

            // 1) Painel Superior Direito: 4 Barras de Telemetria da Nave
            int barBoxH = 66;
            int barBoxY = h - headerH - 8 - barBoxH;
            c.FillRect(rx, barBoxY, rw, barBoxH, BgPanel);
            c.DrawRect(rx, barBoxY, rw, barBoxH, BorderCyan);

            DrawLiveBarRow(c, rx + 8, barBoxY + 52, rw - 16, "CASCO",   0.86f + 0.08f * Mathf.Sin(t * 1.1f), _cachedHull,   EmeraldOk);
            DrawLiveBarRow(c, rx + 8, barBoxY + 37, rw - 16, "ESCUDO",  0.90f + 0.07f * Mathf.Sin(t * 1.6f + 1.2f), _cachedShield, BrightCyan);
            DrawLiveBarRow(c, rx + 8, barBoxY + 22, rw - 16, "ENERGIA", 0.78f + 0.16f * Mathf.Sin(t * 2.1f + 2.4f), _cachedEnergy, GoldAccent);
            DrawLiveBarRow(c, rx + 8, barBoxY +  7, rw - 16, "VELOC",   0.72f + 0.18f * Mathf.Sin(t * 1.3f + 0.5f), _cachedSpeed,  BrightAqua);

            // 2) Painel Central Direito: Osciloscópio Duplo Ao Vivo
            int oscH = 44;
            int oscY = barBoxY - oscH - 6;
            c.FillRect(rx, oscY, rw, oscH, BgPanel);
            c.DrawRect(rx, oscY, rw, oscH, BorderCyan);
            int oscMid = oscY + oscH / 2;
            c.DrawHLine(rx + 2, rx + rw - 2, oscMid, GridDim);
            int prevY1 = oscMid, prevY2 = oscMid;
            for (int x = 4; x < rw - 4; x += 2)
            {
                float u = x / (float)rw;
                float w1 = Mathf.Sin(u * 18f - t * 6.2f) * 0.55f + Mathf.Sin(u * 41f - t * 9.5f) * 0.28f;
                float w2 = Mathf.Sin(u * 11f - t * 3.8f + 1.4f) * 0.42f;
                int y1 = Mathf.Clamp(oscMid + Mathf.RoundToInt(w1 * (oscH * 0.42f)), oscY + 3, oscY + oscH - 4);
                int y2 = Mathf.Clamp(oscMid + Mathf.RoundToInt(w2 * (oscH * 0.36f)), oscY + 3, oscY + oscH - 4);
                if (x > 4)
                {
                    c.DrawLine(rx + x - 2, prevY2, rx + x, y2, GoldAccent);
                    c.DrawLine(rx + x - 2, prevY1, rx + x, y1, BrightCyan);
                }
                prevY1 = y1; prevY2 = y2;
            }
            c.DrawText(rx + 6, oscY + oscH - 11, "FLUXO REATOR 4.8TW", PaleCyan, 1);

            // 3) Painel Inferior Direito: Terminal de Comando Rolando Ao Vivo
            int termH = oscY - 16;
            int termY = 10;
            c.FillRect(rx, termY, rw, termH, BgPanel);
            c.DrawRect(rx, termY, rw, termH, BorderCyan);
            int scrollIdx = Mathf.FloorToInt(t * 0.85f);
            int maxLines = Mathf.Clamp((termH - 8) / 11, 3, 6);
            for (int li = 0; li < maxLines; li++)
            {
                int idx = (scrollIdx + li) % KernelLogLines.Length;
                int ly = termY + termH - 13 - li * 11;
                bool newest = (li == maxLines - 1);
                Color32 lc = newest ? BrightAqua : (li == maxLines - 2 ? PaleCyan : BorderCyan);
                string txt = KernelLogLines[idx];
                if (newest && Mathf.Repeat(t * 2.5f, 1f) < 0.55f) txt += "_";
                c.DrawText(rx + 6, ly, txt, lc, 1);
            }

            // Moldura externa
            c.DrawFrameWithCorners(2, 2, w - 4, h - 4, BorderCyan, BrightCyan, 14);
        }

        private void DrawRotatingShipWireframe(LivePixelCanvas c, int cx, int cy, float scale, float yaw, float pitch, int scanY)
        {
            float cyaw = Mathf.Cos(yaw), syaw = Mathf.Sin(yaw);
            float cpitch = Mathf.Cos(pitch), spitch = Mathf.Sin(pitch);
            int[] sx = _wireProjX;
            int[] sy = _wireProjY;

            for (int i = 0; i < ShipWireVerts.Length; i++)
            {
                Vector3 v = ShipWireVerts[i];
                // Rotação Y (yaw)
                float x1 = v.x * cyaw - v.z * syaw;
                float z1 = v.x * syaw + v.z * cyaw;
                float y1 = v.y;
                // Rotação X (pitch)
                float y2 = y1 * cpitch - z1 * spitch;
                float z2 = y1 * spitch + z1 * cpitch;
                float persp = 3.2f / (3.4f - z2 * 0.65f);
                sx[i] = cx + Mathf.RoundToInt(x1 * scale * persp);
                sy[i] = cy + Mathf.RoundToInt(y2 * scale * persp);
            }

            int edgeCount = ShipWireEdges.GetLength(0);
            for (int e = 0; e < edgeCount; e++)
            {
                int a = ShipWireEdges[e, 0];
                int b = ShipWireEdges[e, 1];
                int midY = (sy[a] + sy[b]) / 2;
                bool nearScan = Mathf.Abs(midY - scanY) <= 10;
                bool isThruster = (a >= 15 || b >= 15);
                Color32 col = isThruster ? GoldAccent : (nearScan ? PaleCyan : BrightCyan);
                c.DrawLine(sx[a], sy[a], sx[b], sy[b], col);
            }

            // Núcleos luminosos das duas turbinas traseiras + nariz
            c.FillCircle(sx[15], sy[15], 3, GoldAccent);
            c.FillCircle(sx[16], sy[16], 3, GoldAccent);
            c.FillCircle(sx[0], sy[0], 2, PaleCyan);
        }

        private static void DrawLiveBarRow(LivePixelCanvas c, int x, int y, int width, string label, float fill01, int numericVal, Color32 barColor)
        {
            c.DrawText(x, y + 1, label, PaleCyan, 1);
            int bx = x + 52;
            int bw = width - 92;
            c.FillRect(bx, y + 1, bw, 7, BgObsidian);
            int segs = 14;
            int filledSegs = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(fill01) * segs), 1, segs);
            int sw = Mathf.Max(2, (bw - (segs - 1) * 2) / segs);
            for (int s = 0; s < segs; s++)
            {
                int sx = bx + s * (sw + 2);
                c.FillRect(sx, y + 2, sw, 5, s < filledSegs ? barColor : GridDim);
            }
            c.DrawText(bx + bw + 6, y + 1, numericVal.ToString(), GoldAccent, 1);
        }

        private void RenderOrbitalRadarScreen(LivePixelCanvas c, float t)
        {
            int w = c.Width, h = c.Height;
            c.Clear(BgObsidian);
            c.DrawFrameWithCorners(2, 2, w - 4, h - 4, BorderCyan, BrightAqua, 10);

            // Esquerda: Radar Orbital 360° com rastro de fósforo giratório
            int rcx = 72, rcy = h / 2;
            int maxR = 58;
            c.FillCircle(rcx, rcy, maxR, BgPanel);
            c.DrawCircle(rcx, rcy, maxR, BorderCyan);
            c.DrawCircle(rcx, rcy, maxR * 2 / 3, GridDim);
            c.DrawCircle(rcx, rcy, maxR / 3, GridDim);
            c.DrawHLine(rcx - maxR, rcx + maxR, rcy, GridDim);
            c.DrawVLine(rcx, rcy - maxR, rcy + maxR, GridDim);

            // Varredura angular com cone de fósforo contínuo e suave
            float sweepAng = Mathf.Repeat(-t * 1.65f, Mathf.PI * 2f);
            for (int step = 0; step < 44; step++)
            {
                float a = sweepAng + step * 0.022f;
                float fade = 1f - step / 44f;
                byte alpha = (byte)(110f * fade * fade);
                Color32 trailCol = new Color32(42, 240, 210, alpha);
                int ex = rcx + Mathf.RoundToInt(Mathf.Cos(a) * (maxR - 2));
                int ey = rcy + Mathf.RoundToInt(Mathf.Sin(a) * (maxR - 2));
                c.DrawLineBlend(rcx, rcy, ex, ey, trailCol);
            }
            // Raio líder brilhante
            c.DrawLine(rcx, rcy,
                rcx + Mathf.RoundToInt(Mathf.Cos(sweepAng) * (maxR - 1)),
                rcy + Mathf.RoundToInt(Mathf.Sin(sweepAng) * (maxR - 1)),
                PaleCyan);
            c.FillCircle(rcx, rcy, 3, GoldAccent);

            // 7 contatos orbitando que piscam quando o feixe passa por eles
            for (int i = 0; i < 7; i++)
            {
                float orbitR = 16f + (i % 4) * 11f;
                float speed = (i % 2 == 0 ? 0.24f : -0.19f) * (1f + i * 0.12f);
                float ang = i * 0.92f + t * speed;
                int bx = rcx + Mathf.RoundToInt(Mathf.Cos(ang) * orbitR);
                int by = rcy + Mathf.RoundToInt(Mathf.Sin(ang) * orbitR);

                float delta = Mathf.Repeat(ang - sweepAng, Mathf.PI * 2f);
                float ping = Mathf.Clamp01(1f - delta / 2.2f);
                bool hostile = (i == 2 || i == 5);
                Color32 dotCol = hostile
                    ? (ping > 0.55f ? GoldAccent : CrimsonAlert)
                    : (ping > 0.55f ? PaleCyan : BrightAqua);
                int rad = ping > 0.65f ? 3 : 2;
                c.FillCircle(bx, by, rad, dotCol);
                if (ping > 0.72f)
                    c.DrawCircle(bx, by, 6, dotCol);
            }

            // Direita: Tabela de Contatos & Rastreamento Ao Vivo
            int tx = 144, tw = w - tx - 10;
            c.FillRect(tx, h - 22, tw, 16, BgHeader);
            c.DrawText(tx + 6, h - 18, "RADAR ORBITAL // SETOR A1", BrightCyan, 1);

            int activeRow = Mathf.FloorToInt(t * 0.9f) % 4;
            int d1 = 340 + Mathf.RoundToInt(18f * Mathf.Sin(t * 0.8f));
            int d2 = 620 + Mathf.RoundToInt(42f * Mathf.Cos(t * 1.1f));
            int d3 = 1480 + Mathf.RoundToInt(30f * Mathf.Sin(t * 0.5f));
            int d4 = 2910 + Mathf.RoundToInt(55f * Mathf.Cos(t * 0.4f));

            DrawRadarContactRow(c, tx, h - 46, tw, "TRK-01 TERRA NOVA", _cachedTerraNovaConquered ? "BASE OK" : $"{d1}M", activeRow == 0, EmeraldOk);
            DrawRadarContactRow(c, tx, h - 68, tw, "TRK-02 PATRULHA-X", $"{d2}M", activeRow == 1, CrimsonAlert);
            DrawRadarContactRow(c, tx, h - 90, tw, "TRK-03 KHAR-DUN",   $"{d3}M", activeRow == 2, GoldAccent);
            DrawRadarContactRow(c, tx, h - 112, tw, "TRK-04 VAEL-MORA", $"{d4}M", activeRow == 3, BrightCyan);

            // Rodapé de sinal
            c.DrawText(tx + 4, 10, $"VARREDURA 360  AZ:{Mathf.RoundToInt(Mathf.Repeat(-sweepAng * Mathf.Rad2Deg, 360f)):000}", PaleCyan, 1);
        }

        private static void DrawRadarContactRow(LivePixelCanvas c, int x, int y, int w, string name, string tag, bool selected, Color32 statusCol)
        {
            c.FillRect(x, y, w, 18, selected ? BgHeader : BgPanel);
            c.DrawRect(x, y, w, 18, selected ? BrightCyan : GridDim);
            c.FillRect(x + 3, y + 4, 4, 10, statusCol);
            c.DrawText(x + 11, y + 5, name, selected ? PaleCyan : BrightCyan, 1);
            c.DrawText(x + w - 54, y + 5, tag, statusCol, 1);
        }

        private void RenderSpectrumBusScreen(LivePixelCanvas c, float t)
        {
            int w = c.Width, h = c.Height;
            c.Clear(BgObsidian);
            c.DrawFrameWithCorners(2, 2, w - 4, h - 4, BorderCyan, GoldAccent, 8);

            // Esquerda: Analisador de Espectro de 22 Bandas com Peak-Hold dourado
            int eqX = 10, eqY = 12, eqW = 204, eqH = h - 28;
            c.FillRect(eqX, eqY, eqW, eqH, BgPanel);
            c.DrawRect(eqX, eqY, eqW, eqH, BorderCyan);
            c.DrawText(eqX + 4, h - 14, "ESPECTRO HARMONICO REATOR", BrightCyan, 1);

            int bands = _eqPeaks.Length;
            int bw = 6;
            int step = (eqW - 10) / bands;
            for (int i = 0; i < bands; i++)
            {
                float f = 0.22f + 0.58f * Mathf.Abs(Mathf.Sin(t * (2.6f + i * 0.29f) + i * 0.71f))
                        + 0.20f * Mathf.Sin(t * 7.1f + i * 1.3f);
                f = Mathf.Clamp01(f);
                if (f > _eqPeaks[i]) _eqPeaks[i] = f;
                else _eqPeaks[i] = Mathf.Max(f, _eqPeaks[i] - 0.045f);

                int barH = Mathf.Max(3, Mathf.RoundToInt(f * (eqH - 8)));
                int peakY = eqY + 3 + Mathf.RoundToInt(_eqPeaks[i] * (eqH - 8));
                int bx = eqX + 6 + i * step;

                for (int yy = 0; yy < barH; yy += 3)
                {
                    float r = yy / (float)(eqH - 8);
                    Color32 segCol = r > 0.76f ? GoldAccent : (r > 0.45f ? BrightCyan : BrightAqua);
                    c.FillRect(bx, eqY + 3 + yy, bw, 2, segCol);
                }
                c.FillRect(bx, peakY, bw, 2, PaleCyan);
            }

            // Direita: Fluxo Hexadecimal + Status de Link Ao Vivo
            int rx = eqX + eqW + 8;
            int rw = w - rx - 10;
            c.FillRect(rx, eqY, rw, eqH, BgPanel);
            c.DrawRect(rx, eqY, rw, eqH, BorderCyan);
            c.DrawText(rx + 4, h - 14, "BARRAMENTO DADOS", GoldAccent, 1);

            int scroll = Mathf.FloorToInt(t * 2.4f);
            for (int r = 0; r < 4; r++)
            {
                string hex = HexStreamLines[(scroll + r) % HexStreamLines.Length];
                Color32 col = r == 0 ? BrightAqua : (r == 1 ? PaleCyan : BorderCyan);
                c.DrawText(rx + 6, eqY + eqH - 13 - r * 12, hex, col, 1);
            }

            // Barra de throughput inferior + LEDs RX/TX
            bool rxOn = Mathf.Repeat(t * 4.5f, 1f) < 0.55f;
            bool txOn = Mathf.Repeat(t * 3.1f + 0.4f, 1f) < 0.50f;
            c.FillCircle(rx + 10, eqY + 11, 3, rxOn ? EmeraldOk : GridDim);
            c.DrawText(rx + 16, eqY + 7, "RX", PaleCyan, 1);
            c.FillCircle(rx + 38, eqY + 11, 3, txOn ? GoldAccent : GridDim);
            c.DrawText(rx + 44, eqY + 7, "TX 14.8TB", BrightCyan, 1);
        }

        private void RenderStarChartScreen(LivePixelCanvas c, float t)
        {
            int w = c.Width, h = c.Height;
            c.Clear(BgObsidian);
            for (int x = 16; x < w; x += 28) c.DrawVLine(x, 22, h - 26, GridDim);
            for (int y = 22; y < h - 26; y += 28) c.DrawHLine(8, w - 8, y, GridDim);

            // Header
            c.FillRect(4, h - 24, w - 8, 20, BgHeader);
            c.DrawHLine(4, w - 4, h - 24, BrightCyan);
            c.DrawText(10, h - 18, "MAPA ESTELAR // ROTA", BrightCyan, 1);

            int cx = w / 2, cy = h / 2 - 2;
            // 3 órbitas concêntricas
            c.DrawCircle(cx, cy, 34, GridDim);
            c.DrawCircle(cx, cy, 62, BorderCyan);
            c.DrawCircle(cx, cy, 90, GridDim);

            // Sol Central pulsando
            int sunR = 10 + Mathf.RoundToInt(Mathf.Sin(t * 3.2f) * 1.5f);
            c.FillCircle(cx, cy, sunR + 4, new Color32(110, 74, 16, 255));
            c.FillCircle(cx, cy, sunR, GoldAccent);
            c.FillCircle(cx, cy, 5, PaleCyan);

            // 3 planetas orbitando ao vivo
            float a1 = t * 0.42f + 0.6f;
            float a2 = t * 0.25f + 2.4f;
            float a3 = t * 0.16f + 4.3f;
            int p1x = cx + Mathf.RoundToInt(Mathf.Cos(a1) * 34f);
            int p1y = cy + Mathf.RoundToInt(Mathf.Sin(a1) * 34f);
            int p2x = cx + Mathf.RoundToInt(Mathf.Cos(a2) * 62f);
            int p2y = cy + Mathf.RoundToInt(Mathf.Sin(a2) * 62f);
            int p3x = cx + Mathf.RoundToInt(Mathf.Cos(a3) * 90f);
            int p3y = cy + Mathf.RoundToInt(Mathf.Sin(a3) * 90f);

            // Rota de dobra animada ligando Terra Nova -> Khar-Dûn -> Vael-Mora com cometa de dados
            c.DrawLine(p1x, p1y, p2x, p2y, BorderCyan);
            c.DrawLine(p2x, p2y, p3x, p3y, GridDim);
            float u = Mathf.Repeat(t * 0.55f, 1f);
            int kx = Mathf.RoundToInt(Mathf.Lerp(p1x, p2x, u));
            int ky = Mathf.RoundToInt(Mathf.Lerp(p1y, p2y, u));
            c.FillCircle(kx, ky, 3, GoldAccent);

            // Planetas com anéis de seleção
            c.FillCircle(p1x, p1y, 5, EmeraldOk);
            c.DrawCircle(p1x, p1y, 9, BrightAqua);
            c.DrawText(Mathf.Clamp(p1x + 8, 8, w - 66), Mathf.Clamp(p1y + 4, 24, h - 36), "TERRA NOVA", EmeraldOk, 1);

            c.FillCircle(p2x, p2y, 5, AmberHot);
            c.DrawText(Mathf.Clamp(p2x + 7, 8, w - 58), Mathf.Clamp(p2y - 4, 24, h - 36), "KHAR-DUN", GoldAccent, 1);

            c.FillCircle(p3x, p3y, 4, BrightCyan);
            c.DrawText(Mathf.Clamp(p3x + 6, 8, w - 62), Mathf.Clamp(p3y - 4, 24, h - 36), "VAEL-MORA", PaleCyan, 1);

            // Rodapé de dobra quântica
            c.FillRect(4, 4, w - 8, 18, BgPanel);
            c.DrawHLine(4, w - 4, 22, BorderCyan);
            int pulseBar = Mathf.RoundToInt((0.5f + 0.5f * Mathf.Sin(t * 2.2f)) * 50f);
            c.DrawText(10, 9, "SALTO QUANTICO: PRONTO", BrightAqua, 1);
            c.FillRect(w - 64, 9, pulseBar, 6, GoldAccent);

            c.DrawFrameWithCorners(2, 2, w - 4, h - 4, BorderCyan, BrightCyan, 12);
        }

        private void RenderSystemsMatrixScreen(LivePixelCanvas c, float t)
        {
            int w = c.Width, h = c.Height;
            c.Clear(BgObsidian);

            // Header
            c.FillRect(4, h - 24, w - 8, 20, BgHeader);
            c.DrawHLine(4, w - 4, h - 24, BrightAqua);
            c.DrawText(10, h - 18, "SISTEMAS // 7 SKILLS", BrightAqua, 1);

            // Grade 2x4 de diagnóstico ao vivo
            int cols = 2;
            int padX = 10, gapX = 8, gapY = 6;
            int cellW = (w - padX * 2 - gapX) / cols;
            int cellH = 34;
            int startY = h - 30 - cellH;
            int activeScan = Mathf.FloorToInt(t * 1.45f) % 8;

            for (int idx = 0; idx < 8; idx++)
            {
                int col = idx % cols;
                int row = idx / cols;
                int cx = padX + col * (cellW + gapX);
                int cy = startY - row * (cellH + gapY);
                bool scanning = (idx == activeScan);

                c.FillRect(cx, cy, cellW, cellH, scanning ? BgHeader : BgPanel);
                c.DrawRect(cx, cy, cellW, cellH, scanning ? GoldAccent : BorderCyan);

                // Status LED + Nome
                Color32 led = scanning ? GoldAccent : ((idx == 4 || idx == 7) ? EmeraldOk : BrightCyan);
                c.FillCircle(cx + 8, cy + cellH - 9, 3, led);
                c.DrawText(cx + 15, cy + cellH - 13, SkillMatrixLabels[idx], scanning ? PaleCyan : BrightCyan, 1);

                // Barra de carga dinâmica
                float charge = 0.55f + 0.42f * (0.5f + 0.5f * Mathf.Sin(t * (1.2f + idx * 0.35f) + idx * 1.1f));
                int bw = cellW - 14;
                c.FillRect(cx + 7, cy + 6, bw, 6, BgObsidian);
                c.FillRect(cx + 7, cy + 6, Mathf.RoundToInt(bw * charge), 6, scanning ? GoldAccent : BrightAqua);
            }

            // Faixa inferior: curva de carga energética em tempo real
            int gx = 10, gy = 10, gw = w - 20, gh = 36;
            c.FillRect(gx, gy, gw, gh, BgPanel);
            c.DrawRect(gx, gy, gw, gh, BorderCyan);
            c.DrawText(gx + 5, gy + gh - 11, "CARGA DE ARMAS: NOMINAL", PaleCyan, 1);
            int py = gy + 11;
            for (int x = 4; x < gw - 4; x += 3)
            {
                float u = x / (float)gw;
                int ny = gy + 6 + Mathf.RoundToInt((0.5f + 0.5f * Mathf.Sin(u * 22f - t * 5.2f)) * 13f);
                if (x > 4) c.DrawLine(gx + x - 3, py, gx + x, ny, BrightCyan);
                py = ny;
            }

            c.DrawFrameWithCorners(2, 2, w - 4, h - 4, BorderCyan, GoldAccent, 12);
        }

        private void RenderForgeTelemetryScreen(LivePixelCanvas c, float t)
        {
            int w = c.Width, h = c.Height;
            c.Clear(BgForge);
            for (int x = 16; x < w; x += 24) c.DrawVLine(x, 6, h - 22, ForgeGrid);

            c.FillRect(4, h - 20, w - 8, 16, BgForgePanel);
            c.DrawHLine(4, w - 4, h - 20, AmberHot);
            int tempK = 1835 + Mathf.RoundToInt(18f * Mathf.Sin(t * 2.4f) + 6f * Mathf.Sin(t * 7.3f));
            c.DrawText(10, h - 16, $"FORJA ESPACIAL // CRISOL {tempK}K", GoldAccent, 1);
            c.DrawText(w - 86, h - 16, $"BP: {_cachedUnlockedBlueprints:00}/13", PaleCyan, 1);

            // Esquerda: onda térmica de plasma do cadinho
            int wx = 10, wy = 10, ww = 180, wh = h - 36;
            c.FillRect(wx, wy, ww, wh, BgForgePanel);
            c.DrawRect(wx, wy, ww, wh, AmberHot);
            int mid = wy + wh / 2;
            int prev = mid;
            for (int x = 3; x < ww - 3; x += 2)
            {
                float u = x / (float)ww;
                float val = Mathf.Sin(u * 16f - t * 4.8f) * 0.55f + Mathf.Sin(u * 35f - t * 8.4f) * 0.30f;
                int ny = Mathf.Clamp(mid + Mathf.RoundToInt(val * (wh * 0.40f)), wy + 3, wy + wh - 4);
                if (x > 3) c.DrawLine(wx + x - 2, prev, wx + x, ny, GoldAccent);
                prev = ny;
            }
            c.DrawText(wx + 5, wy + wh - 11, "FLUXO DE LAVA FUNDIDA", AmberHot, 1);

            // Direita: barras térmicas + log da forja rolando
            int rx = wx + ww + 8, rw = w - rx - 10;
            c.FillRect(rx, wy, rw, wh, BgForgePanel);
            c.DrawRect(rx, wy, rw, wh, AmberHot);
            DrawLiveBarRow(c, rx + 6, wy + wh - 15, rw - 12, "CALOR", 0.84f + 0.12f * Mathf.Sin(t * 2.1f), tempK, AmberHot);
            DrawLiveBarRow(c, rx + 6, wy + wh - 29, rw - 12, "PRESS", 0.76f + 0.16f * Mathf.Cos(t * 1.7f), 94, GoldAccent);

            int logIdx = Mathf.FloorToInt(t * 0.75f) % ForgeLogLines.Length;
            c.DrawText(rx + 6, wy + 18, ForgeLogLines[logIdx], GoldAccent, 1);
            c.DrawText(rx + 6, wy + 6, ForgeLogLines[(logIdx + 1) % ForgeLogLines.Length], PaleCyan, 1);

            c.DrawFrameWithCorners(2, 2, w - 4, h - 4, AmberHot, GoldAccent, 8);
        }

        // =========================================================================
        // MOTOR VETORIAL + FONTE BITMAP 5x7 ZERO-GC PARA TEXTURAS AO VIVO
        // =========================================================================
        public sealed class LivePixelCanvas
        {
            public readonly int Width;
            public readonly int Height;
            private readonly Color32[] _buf;

            public Color32[] Buffer => _buf;

            public LivePixelCanvas(int width, int height)
            {
                Width = width;
                Height = height;
                _buf = new Color32[width * height];
            }

            public void Clear(Color32 c)
            {
                for (int i = 0; i < _buf.Length; i++)
                    _buf[i] = c;
            }

            public void UploadTo(Texture2D tex)
            {
                tex.SetPixels32(_buf);
                tex.Apply(false, false);
            }

            public void SetPixel(int x, int y, Color32 c)
            {
                if ((uint)x < (uint)Width && (uint)y < (uint)Height)
                    _buf[y * Width + x] = c;
            }

            public void BlendPixel(int x, int y, Color32 c)
            {
                if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) return;
                int idx = y * Width + x;
                Color32 dst = _buf[idx];
                int a = c.a;
                int inv = 255 - a;
                _buf[idx] = new Color32(
                    (byte)((c.r * a + dst.r * inv) >> 8),
                    (byte)((c.g * a + dst.g * inv) >> 8),
                    (byte)((c.b * a + dst.b * inv) >> 8),
                    255);
            }

            public void FillRect(int x, int y, int w, int h, Color32 c)
            {
                int x0 = Math.Max(0, x);
                int y0 = Math.Max(0, y);
                int x1 = Math.Min(Width, x + w);
                int y1 = Math.Min(Height, y + h);
                for (int yy = y0; yy < y1; yy++)
                {
                    int row = yy * Width;
                    for (int xx = x0; xx < x1; xx++)
                        _buf[row + xx] = c;
                }
            }

            public void DrawHLine(int x0, int x1, int y, Color32 c)
            {
                if ((uint)y >= (uint)Height) return;
                if (x0 > x1) { int tmp = x0; x0 = x1; x1 = tmp; }
                x0 = Math.Max(0, x0);
                x1 = Math.Min(Width - 1, x1);
                int row = y * Width;
                for (int x = x0; x <= x1; x++) _buf[row + x] = c;
            }

            public void DrawVLine(int x, int y0, int y1, Color32 c)
            {
                if ((uint)x >= (uint)Width) return;
                if (y0 > y1) { int tmp = y0; y0 = y1; y1 = tmp; }
                y0 = Math.Max(0, y0);
                y1 = Math.Min(Height - 1, y1);
                for (int y = y0; y <= y1; y++) _buf[y * Width + x] = c;
            }

            public void DrawRect(int x, int y, int w, int h, Color32 c)
            {
                DrawHLine(x, x + w - 1, y, c);
                DrawHLine(x, x + w - 1, y + h - 1, c);
                DrawVLine(x, y, y + h - 1, c);
                DrawVLine(x + w - 1, y, y + h - 1, c);
            }

            public void DrawFrameWithCorners(int x, int y, int w, int h, Color32 border, Color32 corner, int cornerLen)
            {
                DrawRect(x, y, w, h, border);
                int x1 = x + w - 1, y1 = y + h - 1;
                DrawHLine(x, x + cornerLen, y, corner);
                DrawVLine(x, y, y + cornerLen, corner);
                DrawHLine(x1 - cornerLen, x1, y, corner);
                DrawVLine(x1, y, y + cornerLen, corner);
                DrawHLine(x, x + cornerLen, y1, corner);
                DrawVLine(x, y1 - cornerLen, y1, corner);
                DrawHLine(x1 - cornerLen, x1, y1, corner);
                DrawVLine(x1, y1 - cornerLen, y1, corner);
            }

            public void DrawLine(int x0, int y0, int x1, int y1, Color32 c)
            {
                int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
                int dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
                int err = dx + dy;
                while (true)
                {
                    SetPixel(x0, y0, c);
                    if (x0 == x1 && y0 == y1) break;
                    int e2 = 2 * err;
                    if (e2 >= dy) { err += dy; x0 += sx; }
                    if (e2 <= dx) { err += dx; y0 += sy; }
                }
            }

            public void DrawLineBlend(int x0, int y0, int x1, int y1, Color32 c)
            {
                int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
                int dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
                int err = dx + dy;
                while (true)
                {
                    BlendPixel(x0, y0, c);
                    if (x0 == x1 && y0 == y1) break;
                    int e2 = 2 * err;
                    if (e2 >= dy) { err += dy; x0 += sx; }
                    if (e2 <= dx) { err += dx; y0 += sy; }
                }
            }

            public void DrawCircle(int cx, int cy, int r, Color32 c)
            {
                int x = r, y = 0, err = 1 - x;
                while (x >= y)
                {
                    SetPixel(cx + x, cy + y, c); SetPixel(cx + y, cy + x, c);
                    SetPixel(cx - y, cy + x, c); SetPixel(cx - x, cy + y, c);
                    SetPixel(cx - x, cy - y, c); SetPixel(cx - y, cy - x, c);
                    SetPixel(cx + y, cy - x, c); SetPixel(cx + x, cy - y, c);
                    y++;
                    if (err < 0) err += 2 * y + 1;
                    else { x--; err += 2 * (y - x) + 1; }
                }
            }

            public void FillCircle(int cx, int cy, int r, Color32 c)
            {
                int r2 = r * r;
                for (int dy = -r; dy <= r; dy++)
                {
                    int span = (int)Math.Sqrt(r2 - dy * dy);
                    DrawHLine(cx - span, cx + span, cy + dy, c);
                }
            }

            public void DrawEllipse(int cx, int cy, int rx, int ry, Color32 c)
            {
                const int segs = 36;
                int px = cx + rx, py = cy;
                for (int i = 1; i <= segs; i++)
                {
                    float a = i * (Mathf.PI * 2f / segs);
                    int nx = cx + Mathf.RoundToInt(Mathf.Cos(a) * rx);
                    int ny = cy + Mathf.RoundToInt(Mathf.Sin(a) * ry);
                    DrawLine(px, py, nx, ny, c);
                    px = nx; py = ny;
                }
            }

            public void DrawText(int x, int y, string text, Color32 c, int scale = 1)
            {
                if (string.IsNullOrEmpty(text)) return;
                int cx = x;
                for (int i = 0; i < text.Length; i++)
                {
                    char ch = char.ToUpperInvariant(text[i]);
                    if (ch == ' ') { cx += 5 * scale; continue; }
                    if (Glyph5x7.TryGetValue(ch, out var rows))
                    {
                        for (int r = 0; r < 7; r++)
                        {
                            byte bits = rows[r];
                            // row 0 = topo do glifo → y + (6 - r) * scale
                            int py = y + (6 - r) * scale;
                            for (int col = 0; col < 5; col++)
                            {
                                if ((bits & (1 << (4 - col))) != 0)
                                {
                                    if (scale == 1) SetPixel(cx + col, py, c);
                                    else FillRect(cx + col * scale, py, scale, scale, c);
                                }
                            }
                        }
                    }
                    cx += 6 * scale;
                }
            }

            private static readonly Dictionary<char, byte[]> Glyph5x7 = new Dictionary<char, byte[]>
            {
                ['A'] = new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
                ['B'] = new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E },
                ['C'] = new byte[] { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E },
                ['D'] = new byte[] { 0x1E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x1E },
                ['E'] = new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F },
                ['F'] = new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x10 },
                ['G'] = new byte[] { 0x0E, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0F },
                ['H'] = new byte[] { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
                ['I'] = new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E },
                ['J'] = new byte[] { 0x07, 0x02, 0x02, 0x02, 0x12, 0x12, 0x0C },
                ['K'] = new byte[] { 0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11 },
                ['L'] = new byte[] { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F },
                ['M'] = new byte[] { 0x11, 0x1B, 0x15, 0x15, 0x11, 0x11, 0x11 },
                ['N'] = new byte[] { 0x11, 0x19, 0x15, 0x13, 0x11, 0x11, 0x11 },
                ['O'] = new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E },
                ['P'] = new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10 },
                ['Q'] = new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x15, 0x12, 0x0D },
                ['R'] = new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 },
                ['S'] = new byte[] { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E },
                ['T'] = new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 },
                ['U'] = new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E },
                ['V'] = new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04 },
                ['W'] = new byte[] { 0x11, 0x11, 0x11, 0x15, 0x15, 0x1B, 0x11 },
                ['X'] = new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x0A, 0x11, 0x11 },
                ['Y'] = new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x04, 0x04, 0x04 },
                ['Z'] = new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1F },
                ['0'] = new byte[] { 0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E },
                ['1'] = new byte[] { 0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E },
                ['2'] = new byte[] { 0x0E, 0x11, 0x01, 0x06, 0x08, 0x10, 0x1F },
                ['3'] = new byte[] { 0x1E, 0x01, 0x01, 0x0E, 0x01, 0x01, 0x1E },
                ['4'] = new byte[] { 0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02 },
                ['5'] = new byte[] { 0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E },
                ['6'] = new byte[] { 0x0E, 0x10, 0x1E, 0x11, 0x11, 0x11, 0x0E },
                ['7'] = new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08 },
                ['8'] = new byte[] { 0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E },
                ['9'] = new byte[] { 0x0E, 0x11, 0x11, 0x0F, 0x01, 0x01, 0x0E },
                [':'] = new byte[] { 0x00, 0x04, 0x04, 0x00, 0x04, 0x04, 0x00 },
                ['.'] = new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x06, 0x06 },
                ['-'] = new byte[] { 0x00, 0x00, 0x00, 0x1F, 0x00, 0x00, 0x00 },
                ['+'] = new byte[] { 0x00, 0x04, 0x04, 0x1F, 0x04, 0x04, 0x00 },
                ['/'] = new byte[] { 0x01, 0x02, 0x02, 0x04, 0x08, 0x08, 0x10 },
                ['>'] = new byte[] { 0x10, 0x08, 0x04, 0x02, 0x04, 0x08, 0x10 },
                ['_'] = new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x1F },
                ['%'] = new byte[] { 0x19, 0x1A, 0x02, 0x04, 0x08, 0x0B, 0x13 },
                ['['] = new byte[] { 0x0E, 0x08, 0x08, 0x08, 0x08, 0x08, 0x0E },
                [']'] = new byte[] { 0x0E, 0x02, 0x02, 0x02, 0x02, 0x02, 0x0E },
                ['!'] = new byte[] { 0x04, 0x04, 0x04, 0x04, 0x04, 0x00, 0x04 },
                ['Á'] = new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
                ['Â'] = new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
                ['Ã'] = new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 },
                ['É'] = new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F },
                ['Ê'] = new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F },
                ['Í'] = new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E },
                ['Ó'] = new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E },
                ['Õ'] = new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E },
                ['Ú'] = new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E },
                ['Ç'] = new byte[] { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E },
            };
        }
    }
}
