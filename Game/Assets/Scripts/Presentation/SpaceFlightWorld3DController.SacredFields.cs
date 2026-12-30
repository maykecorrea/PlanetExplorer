using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Campos Energéticos 3D com Geometria Sagrada Dedicada & Distorção Sutil do Espaço-Tempo:
    /// - Campo de Escudo ([3] CAMPO FORÇA): Cubo de Metatron + Estrela Merkaba contra-rotativa +
    ///   Domo Geodésico Cristalino Ciano-Ouro + Selo Aegis frontal + Lenteamento Espaço-Tempo;
    /// - Campo de Cura ([5] REGEN IA): Flor da Vida + Semente da Vida (7 círculos entrelaçados) +
    ///   Mandala Lótus de 12 Pétalas (piso e coroa) + Dupla Hélice Bio-Harmônica + Lenteamento Espaço-Tempo;
    /// - Helper compartilhado de Distorção do Espaço-Tempo (VFX_MagneticSpacetimeDistortion) também
    ///   acoplado ao redor de todas as Magnetosferas Planetárias, do Sol Hélios-ANU e dos 4 Buracos Negros.
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        public const string SacredGeometryFieldShaderResource = "Shaders/VFX/VFX_SacredGeometryField";
        public const string MagneticSpacetimeDistortionShaderResource = "Shaders/VFX/VFX_MagneticSpacetimeDistortion";
        public const string SacredShieldMandalaTexResource = "Textures/VFX/vfx_sacred_shield_mandala";
        public const string SacredHealingMandalaTexResource = "Textures/VFX/vfx_sacred_healing_mandala";

        // --- Rig 3D Sagrado do Campo de Escudo ([3] CAMPO FORÇA — Metatron / Merkaba Aegis) ---
        private GameObject _sacredShieldRoot;
        private Material _sacredShieldDomeMat;
        private Material _sacredShieldDiscMat;
        private Material _sacredShieldSpacetimeMat;
        private Transform _shieldEquatorialMandala;
        private Transform _shieldBowSeal;
        private Transform _shieldMerkabaRingA;
        private Transform _shieldMerkabaRingB;
        private Transform _shieldSpacetimeShell;
        private float _shieldAppear01;
        private SpaceShieldFieldVisualState _shieldVisualState;
        private readonly List<(LineRenderer Renderer, Color StartBase, Color EndBase)> _shieldMerkabaLines = new List<(LineRenderer, Color, Color)>(8);
        private const int ShieldImpactRippleSlots = 4;
        private readonly Vector4[] _shieldImpactRipples = new Vector4[ShieldImpactRippleSlots];
        private readonly float[] _shieldImpactAgesSec = new float[ShieldImpactRippleSlots];
        private readonly float[] _shieldImpactDurationsSec = new float[ShieldImpactRippleSlots];
        private int _shieldImpactWriteIdx;
        private float _lastShieldBloomSfxUnscaledTime = -999f;
        private const float ShieldBloomSfxCooldownSec = 0.28f;
        private static readonly int[] ShieldImpactPropIds =
        {
            Shader.PropertyToID("_ImpactPoint0"),
            Shader.PropertyToID("_ImpactPoint1"),
            Shader.PropertyToID("_ImpactPoint2"),
            Shader.PropertyToID("_ImpactPoint3")
        };

        // --- Rig 3D Sagrado do Campo de Cura ([5] REGEN IA — Flor da Vida / Semente da Vida / Lótus) ---
        private GameObject _sacredHealingRoot;
        private GameObject _sacredHealingDome;
        private Material _sacredHealingDomeMat;
        private Material _sacredHealingDiscMat;
        private Material _sacredHealingSpacetimeMat;
        private Transform _healingFloorMandala;
        private Transform _healingCrownMandala;
        private Transform _healingSeedOfLifeRoot;
        private Transform _healingBioHelixRoot;
        private Transform _healingSpacetimeShell;
        private float _healingAppear01;
        private readonly List<(LineRenderer Renderer, Color StartBase, Color EndBase)> _healingSacredLines = new List<(LineRenderer, Color, Color)>(12);

        // --- Contagem global de shells de distorção espaço-tempo ao redor de campos magnéticos ---
        private int _spawnedMagneticDistortionShellCount;

        public bool HasSacredShieldFieldBuilt =>
            _sacredShieldRoot != null && _shipForceFieldDome != null && _shieldEquatorialMandala != null && _shieldMerkabaRingA != null;

        public bool HasSacredHealingFieldBuilt =>
            _sacredHealingRoot != null && _sacredHealingDome != null && _healingFloorMandala != null && _healingSeedOfLifeRoot != null;

        public bool HasMagneticSpacetimeDistortionBuilt => _spawnedMagneticDistortionShellCount > 0;
        public int SpawnedMagneticDistortionShellCount => _spawnedMagneticDistortionShellCount;

        private void BuildMothershipSacredFields()
        {
            _sacredShieldRoot = null;
            _sacredHealingRoot = null;
            _sacredHealingDome = null;
            _shieldAppear01 = 0f;
            _healingAppear01 = 0f;
            _shieldVisualState = default;
            _shieldMerkabaLines.Clear();
            _healingSacredLines.Clear();
            _shieldImpactWriteIdx = 0;
            for (int ri = 0; ri < ShieldImpactRippleSlots; ri++)
            {
                _shieldImpactRipples[ri] = Vector4.zero;
                _shieldImpactAgesSec[ri] = 0f;
                _shieldImpactDurationsSec[ri] = 0f;
            }

            if (_shipVisualPivot == null) return;

            var sacredShader = Resources.Load<Shader>(SacredGeometryFieldShaderResource)
                            ?? Shader.Find("PlanetDiscover/VFX/SacredGeometryField")
                            ?? Resources.Load<Shader>("Shaders/VFX/VFX_SpaceHexShield")
                            ?? Shader.Find("PlanetDiscover/VFX/SpaceHexShield");
            var distShader = Resources.Load<Shader>(MagneticSpacetimeDistortionShaderResource)
                          ?? Shader.Find("PlanetDiscover/VFX/MagneticSpacetimeDistortion");

            var shieldTex = Resources.Load<Texture2D>(SacredShieldMandalaTexResource)
                         ?? Resources.Load<Texture2D>("Textures/VFX/vfx_hex_shield_alpha")
                         ?? CreateSoftSpaceDustTexture();
            var healingTex = Resources.Load<Texture2D>(SacredHealingMandalaTexResource)
                          ?? Resources.Load<Texture2D>("Textures/VFX/vfx_hex_shield_alpha")
                          ?? CreateSoftSpaceDustTexture();

            Mesh smoothDomeMesh = BuildSmoothStarSphereMesh("SacredFieldCrystalSphere", lonSegs: 40, latSegs: 28);
            Material lineGlowMat = _additiveTrailMat ?? _lineMat;

            // =========================================================================
            // 1. CAMPO DE ESCUDO SAGRADO — CUBO DE METATRON + MERKABA + AEGIS CIANO/OURO
            // =========================================================================
            _sacredShieldRoot = new GameObject("MothershipSacredShieldRig");
            _sacredShieldRoot.transform.SetParent(_shipVisualPivot, false);
            _sacredShieldRoot.transform.localPosition = Vector3.zero;

            // 1a. Domo Cristalino com Geometria Sagrada (centro transparente + borda diamante + Metatron)
            _shipForceFieldDome = new GameObject("MothershipForceFieldDome");
            _shipForceFieldDome.transform.SetParent(_sacredShieldRoot.transform, false);
            _shipForceFieldDome.transform.localPosition = Vector3.zero;
            _shipForceFieldDome.transform.localScale = new Vector3(8.0f, 4.4f, 9.0f);
            var shieldMf = _shipForceFieldDome.AddComponent<MeshFilter>();
            shieldMf.sharedMesh = smoothDomeMesh;
            var shieldMr = _shipForceFieldDome.AddComponent<MeshRenderer>();
            shieldMr.shadowCastingMode = ShadowCastingMode.Off;
            shieldMr.receiveShadows = false;

            _sacredShieldDomeMat = CreateSacredFieldMaterial(
                sacredShader, shieldTex,
                primaryHdr: new Color(0.14f, 1.50f, 2.70f, 1f),
                goldHdr: new Color(2.45f, 1.88f, 0.54f, 1f),
                impactHdr: new Color(0.92f, 2.35f, 3.20f, 1f),
                fieldMode: 0f, flatMandala: 0f, fresnelPower: 3.55f, patternScale: 5.5f, flowSpeed: 0.58f, alpha: 0.0f);
            _shipForceFieldMat = _sacredShieldDomeMat;
            shieldMr.sharedMaterial = _sacredShieldDomeMat;

            // 1b. Mandala Equatorial Flutuante (Cubo de Metatron 1024x1024 girando ao redor da nave)
            _sacredShieldDiscMat = CreateSacredFieldMaterial(
                sacredShader, shieldTex,
                primaryHdr: new Color(0.18f, 1.48f, 2.60f, 1f),
                goldHdr: new Color(2.55f, 1.98f, 0.60f, 1f),
                impactHdr: new Color(1.05f, 2.40f, 3.25f, 1f),
                fieldMode: 0f, flatMandala: 1f, fresnelPower: 2.0f, patternScale: 1f, flowSpeed: 0.65f, alpha: 0.0f);

            _shieldEquatorialMandala = CreateSacredMandalaQuad(
                _sacredShieldRoot.transform, "ShieldEquatorialMetatronDisc",
                _sacredShieldDiscMat,
                localPos: new Vector3(0f, -0.35f, 0f),
                localEuler: new Vector3(90f, 0f, 0f),
                size: 10.8f);

            // 1c. Selo Frontal Aegis (escudo sagrado vertical diante da proa da nave)
            _shieldBowSeal = CreateSacredMandalaQuad(
                _sacredShieldRoot.transform, "ShieldBowAegisSeal",
                _sacredShieldDiscMat,
                localPos: new Vector3(0f, 0.22f, 5.15f),
                localEuler: Vector3.zero,
                size: 5.4f);

            // 1d. Anéis 3D Merkaba (Estrela de 6 Pontas + Octógono Aegis + Círculo Circunscrito contra-rotativos)
            _shieldMerkabaRingA = BuildSacredMerkabaWireframe(
                _sacredShieldRoot.transform, "ShieldMerkabaRing_A",
                radius: 5.35f,
                tiltEuler: new Vector3(32f, 0f, 18f),
                primaryCol: new Color(0.24f, 0.94f, 1.00f, 0.78f),
                accentGoldCol: new Color(1.00f, 0.84f, 0.36f, 0.72f),
                lineMat: lineGlowMat);

            _shieldMerkabaRingB = BuildSacredMerkabaWireframe(
                _sacredShieldRoot.transform, "ShieldMerkabaRing_B",
                radius: 5.65f,
                tiltEuler: new Vector3(-34f, 30f, -18f),
                primaryCol: new Color(1.00f, 0.82f, 0.32f, 0.70f),
                accentGoldCol: new Color(0.24f, 0.90f, 1.00f, 0.68f),
                lineMat: lineGlowMat);

            CollectTrackedSacredLines(_shieldMerkabaRingA, _shieldMerkabaLines);
            CollectTrackedSacredLines(_shieldMerkabaRingB, _shieldMerkabaLines);

            // 1e. Distorção Sutil do Espaço-Tempo em Transparent-10 (renderiza ANTES do domo e turbinas para nunca apagá-los!)
            if (distShader != null)
            {
                var lensGo = CreateMagneticSpacetimeDistortionShell(
                    _sacredShieldRoot.transform,
                    "ShieldSpacetimeLensShell",
                    smoothDomeMesh,
                    distShader,
                    scaleVec: new Vector3(9.1f, 5.2f, 10.2f),
                    distortionStrength: 0.010f,
                    chromaticSplit: 0.14f,
                    waveFreq: 7.4f,
                    waveSpeed: 1.35f,
                    metricTint: new Color(0.24f, 0.92f, 1.48f, 1f),
                    shimmerAlpha: 0.08f,
                    out _sacredShieldSpacetimeMat,
                    renderQueueOffset: -10);
                _shieldSpacetimeShell = lensGo != null ? lensGo.transform : null;
                if (_sacredShieldSpacetimeMat != null && _sacredShieldSpacetimeMat.HasProperty("_GlobalWeight"))
                    _sacredShieldSpacetimeMat.SetFloat("_GlobalWeight", 0f);
            }

            _sacredShieldRoot.SetActive(false);

            // =========================================================================
            // 2. CAMPO DE CURA SAGRADO — FLOR DA VIDA + SEMENTE DA VIDA + LÓTUS ESMERALDA
            // =========================================================================
            _sacredHealingRoot = new GameObject("MothershipSacredHealingRig");
            _sacredHealingRoot.transform.SetParent(_shipVisualPivot, false);
            _sacredHealingRoot.transform.localPosition = Vector3.zero;

            // 2a. Domo Bio-Harmônico Flor da Vida (levemente maior que o escudo para coexistirem em harmonia!)
            _sacredHealingDome = new GameObject("MothershipSacredHealingDome");
            _sacredHealingDome.transform.SetParent(_sacredHealingRoot.transform, false);
            _sacredHealingDome.transform.localPosition = Vector3.zero;
            _sacredHealingDome.transform.localScale = new Vector3(8.55f, 4.95f, 9.65f);
            var healMf = _sacredHealingDome.AddComponent<MeshFilter>();
            healMf.sharedMesh = smoothDomeMesh;
            var healMr = _sacredHealingDome.AddComponent<MeshRenderer>();
            healMr.shadowCastingMode = ShadowCastingMode.Off;
            healMr.receiveShadows = false;

            _sacredHealingDomeMat = CreateSacredFieldMaterial(
                sacredShader, healingTex,
                primaryHdr: new Color(0.16f, 2.15f, 1.15f, 1f),
                goldHdr: new Color(2.65f, 2.15f, 0.72f, 1f),
                impactHdr: new Color(1.10f, 2.85f, 1.65f, 1f),
                fieldMode: 1f, flatMandala: 0f, fresnelPower: 3.30f, patternScale: 4.8f, flowSpeed: 0.48f, alpha: 0.0f);
            healMr.sharedMaterial = _sacredHealingDomeMat;

            // 2b. Mandalas Flor da Vida & Lótus 12 Pétalas (piso sagrado abaixo + coroa celeste acima)
            _sacredHealingDiscMat = CreateSacredFieldMaterial(
                sacredShader, healingTex,
                primaryHdr: new Color(0.18f, 2.25f, 1.18f, 1f),
                goldHdr: new Color(2.70f, 2.22f, 0.75f, 1f),
                impactHdr: new Color(1.25f, 2.95f, 1.75f, 1f),
                fieldMode: 1f, flatMandala: 1f, fresnelPower: 2.0f, patternScale: 1f, flowSpeed: 0.52f, alpha: 0.0f);

            _healingFloorMandala = CreateSacredMandalaQuad(
                _sacredHealingRoot.transform, "HealingSanctuaryFloorLotus",
                _sacredHealingDiscMat,
                localPos: new Vector3(0f, -2.05f, 0f),
                localEuler: new Vector3(90f, 0f, 0f),
                size: 11.4f);

            _healingCrownMandala = CreateSacredMandalaQuad(
                _sacredHealingRoot.transform, "HealingSanctuaryCrownMandala",
                _sacredHealingDiscMat,
                localPos: new Vector3(0f, 2.35f, 0f),
                localEuler: new Vector3(90f, 0f, 0f),
                size: 7.4f);

            // 2c. Semente da Vida 3D (7 círculos sagrados matematicamente entrelaçados em esmeralda/ouro)
            _healingSeedOfLifeRoot = BuildSacredSeedOfLifeWireframe(
                _sacredHealingRoot.transform, "HealingSeedOfLifeRings",
                ringRadius: 2.35f,
                emeraldCol: new Color(0.24f, 1.00f, 0.66f, 0.76f),
                goldCol: new Color(1.00f, 0.88f, 0.42f, 0.70f),
                lineMat: lineGlowMat);

            // 2d. Dupla Hélice Bio-Harmônica Ascendente ao redor da fuselagem
            _healingBioHelixRoot = BuildSacredHealingBioHelix(
                _sacredHealingRoot.transform, "HealingBioHarmonicHelix",
                radius: 4.55f,
                height: 4.6f,
                emeraldCol: new Color(0.26f, 1.00f, 0.68f, 0.74f),
                goldCol: new Color(1.00f, 0.86f, 0.40f, 0.68f),
                lineMat: lineGlowMat);

            CollectTrackedSacredLines(_healingSeedOfLifeRoot, _healingSacredLines);
            CollectTrackedSacredLines(_healingBioHelixRoot, _healingSacredLines);

            // 2e. Distorção Sutil do Espaço-Tempo Bio-Harmônica em Transparent-10 (nunca sobrepõe o domo de cura/turbinas)
            if (distShader != null)
            {
                var healLensGo = CreateMagneticSpacetimeDistortionShell(
                    _sacredHealingRoot.transform,
                    "HealingSpacetimeLensShell",
                    smoothDomeMesh,
                    distShader,
                    scaleVec: new Vector3(9.6f, 5.6f, 10.7f),
                    distortionStrength: 0.010f,
                    chromaticSplit: 0.12f,
                    waveFreq: 6.4f,
                    waveSpeed: 1.15f,
                    metricTint: new Color(0.24f, 1.32f, 0.86f, 1f),
                    shimmerAlpha: 0.08f,
                    out _sacredHealingSpacetimeMat,
                    renderQueueOffset: -10);
                _healingSpacetimeShell = healLensGo != null ? healLensGo.transform : null;
                if (_sacredHealingSpacetimeMat != null && _sacredHealingSpacetimeMat.HasProperty("_GlobalWeight"))
                    _sacredHealingSpacetimeMat.SetFloat("_GlobalWeight", 0f);
            }

            _sacredHealingRoot.SetActive(false);
        }

        internal void NotifyShieldImpactPulse(float strength01, bool heavyImpact = false, Vector3? hitWorldPos = null)
        {
            bool overcharged = CombatState != null && CombatState.IsForceFieldOvercharged;
            float shieldHp = CombatState != null ? CombatState.CurrentShieldHp : 0f;
            bool registered = SpaceShieldFieldVisualRules.RegisterImpactPulse(
                ref _shieldVisualState,
                strength01,
                overcharged,
                shieldHp,
                heavyImpact);
            if (registered)
            {
                _shieldImpactFlashTimer = Mathf.Max(_shieldImpactFlashTimer, heavyImpact ? 0.42f : 0.24f);
            }

            // Record localized hit direction in the 4-slot rolling ripple ring buffer (fallback = ship forward)
            Vector3 localDir;
            if (_shipForceFieldDome != null && hitWorldPos.HasValue)
            {
                Vector3 localHit = _shipForceFieldDome.transform.InverseTransformPoint(hitWorldPos.Value);
                localDir = localHit.sqrMagnitude > 0.0001f ? localHit.normalized : Vector3.forward;
            }
            else if (_shipRoot != null && hitWorldPos.HasValue)
            {
                Vector3 delta = hitWorldPos.Value - _shipRoot.transform.position;
                Vector3 localHit = _shipRoot.transform.InverseTransformDirection(delta);
                localDir = localHit.sqrMagnitude > 0.0001f ? localHit.normalized : Vector3.forward;
            }
            else
            {
                localDir = Vector3.forward;
            }

            int slot = _shieldImpactWriteIdx % ShieldImpactRippleSlots;
            _shieldImpactWriteIdx = (slot + 1) % ShieldImpactRippleSlots;
            _shieldImpactRipples[slot] = new Vector4(localDir.x, localDir.y, localDir.z, 0.002f);
            _shieldImpactAgesSec[slot] = 0f;
            _shieldImpactDurationsSec[slot] = heavyImpact ? 1.05f : 0.72f;

            if (registered && Application.isPlaying && IsActive && !_isSpaceShipDead)
            {
                float now = Time.unscaledTime;
                if ((now - _lastShieldBloomSfxUnscaledTime) >= ShieldBloomSfxCooldownSec)
                {
                    _lastShieldBloomSfxUnscaledTime = now;
                    float vol = heavyImpact ? 0.56f : 0.36f;
                    MysticAudioRuntimeService.PlayGeneral("shield_aether_bloom", Vector3.zero, vol, is2D: true, pitchJitter: 0.04f);
                }
            }
        }

        private static void CollectTrackedSacredLines(Transform root, List<(LineRenderer Renderer, Color StartBase, Color EndBase)> target)
        {
            if (root == null || target == null) return;
            var lines = root.GetComponentsInChildren<LineRenderer>(true);
            for (int i = 0; i < lines.Length; i++)
            {
                var lr = lines[i];
                if (lr != null)
                    target.Add((lr, lr.startColor, lr.endColor));
            }
        }

        private static void ApplyTrackedLineAlphaScale(List<(LineRenderer Renderer, Color StartBase, Color EndBase)> list, float alphaScale)
        {
            float a = Mathf.Clamp01(alphaScale);
            for (int i = 0; i < list.Count; i++)
            {
                var entry = list[i];
                if (entry.Renderer == null) continue;
                Color s = entry.StartBase;
                Color e = entry.EndBase;
                s.a *= a;
                e.a *= a;
                entry.Renderer.startColor = s;
                entry.Renderer.endColor = e;
            }
        }

        private void TickMothershipSacredFields(float dt)
        {
            if (CombatState == null) return;
            float now = Time.time;

            // --- 1. CAMPO DE ESCUDO SAGRADO ([3] CAMPO FORÇA + ondulação suavizada de impacto, ZERO piscada/strobe) ---
            SpaceShieldFieldVisualRules.Step(
                ref _shieldVisualState,
                dt,
                CombatState.IsForceFieldOvercharged,
                CombatState.ForceFieldOverchargeTimer,
                now);

            // Advance 4-slot localized hit ripple ring buffer (w=0 or >=1 marks inactive in VFX_SpaceHexShield)
            for (int ri = 0; ri < ShieldImpactRippleSlots; ri++)
            {
                float dur = _shieldImpactDurationsSec[ri];
                if (dur > 0.001f)
                {
                    _shieldImpactAgesSec[ri] += dt;
                    float age01 = _shieldImpactAgesSec[ri] / dur;
                    if (age01 >= 1f)
                    {
                        _shieldImpactDurationsSec[ri] = 0f;
                        _shieldImpactAgesSec[ri] = 0f;
                        _shieldImpactRipples[ri].w = 0f;
                    }
                    else
                    {
                        _shieldImpactRipples[ri].w = Mathf.Clamp(age01, 0.002f, 0.998f);
                    }
                }
            }

            float maxShieldCap = CurrentStats != null ? CurrentStats.MaxShieldHp : 0f;
            float lowShieldRatio = maxShieldCap > 1f
                ? Mathf.Clamp01(1f - CombatState.CurrentShieldHp / maxShieldCap)
                : 0f;

            _shieldAppear01 = Mathf.Max(_shieldVisualState.OverchargeEnvelope01, _shieldVisualState.ImpactRippleEnvelope01);

            if (_sacredShieldRoot != null)
            {
                bool showShield = _shieldVisualState.IsRigVisible;
                if (_sacredShieldRoot.activeSelf != showShield)
                    _sacredShieldRoot.SetActive(showShield);

                if (showShield)
                {
                    _sacredShieldRoot.transform.localScale = Vector3.one * _shieldVisualState.RigScale;

                    float spinSpeed = CombatState.IsForceFieldOvercharged ? 22f : 14f;
                    if (_shipForceFieldDome != null)
                        _shipForceFieldDome.transform.Rotate(Vector3.up, spinSpeed * dt, Space.Self);

                    bool showOverchargeLayers = _shieldVisualState.AreSacredOverchargeLayersVisible;
                    if (_shieldEquatorialMandala != null)
                    {
                        if (_shieldEquatorialMandala.gameObject.activeSelf != showOverchargeLayers)
                            _shieldEquatorialMandala.gameObject.SetActive(showOverchargeLayers);
                        if (showOverchargeLayers)
                            _shieldEquatorialMandala.Rotate(Vector3.forward, 20f * dt, Space.Self);
                    }
                    if (_shieldBowSeal != null)
                    {
                        if (_shieldBowSeal.gameObject.activeSelf != showOverchargeLayers)
                            _shieldBowSeal.gameObject.SetActive(showOverchargeLayers);
                        if (showOverchargeLayers)
                        {
                            _shieldBowSeal.Rotate(Vector3.forward, -32f * dt, Space.Self);
                            float sealScale = 5.4f + Mathf.Sin(now * 3.6f) * 0.14f + _shieldVisualState.ImpactFlash01 * 0.55f;
                            _shieldBowSeal.localScale = new Vector3(sealScale, sealScale, 1f);
                        }
                    }
                    if (_shieldMerkabaRingA != null)
                    {
                        if (_shieldMerkabaRingA.gameObject.activeSelf != showOverchargeLayers)
                            _shieldMerkabaRingA.gameObject.SetActive(showOverchargeLayers);
                        if (showOverchargeLayers)
                            _shieldMerkabaRingA.Rotate(new Vector3(0.18f, 1f, 0.12f).normalized, 30f * dt, Space.Self);
                    }
                    if (_shieldMerkabaRingB != null)
                    {
                        if (_shieldMerkabaRingB.gameObject.activeSelf != showOverchargeLayers)
                            _shieldMerkabaRingB.gameObject.SetActive(showOverchargeLayers);
                        if (showOverchargeLayers)
                            _shieldMerkabaRingB.Rotate(new Vector3(-0.15f, -1f, 0.20f).normalized, 24f * dt, Space.Self);
                    }

                    ApplyTrackedLineAlphaScale(_shieldMerkabaLines, _shieldVisualState.MerkabaLineAlphaScale);

                    if (_sacredShieldDomeMat != null)
                    {
                        if (_sacredShieldDomeMat.HasProperty("_Alpha")) _sacredShieldDomeMat.SetFloat("_Alpha", _shieldVisualState.DomeAlpha);
                        if (_sacredShieldDomeMat.HasProperty("_ImpactFlash")) _sacredShieldDomeMat.SetFloat("_ImpactFlash", _shieldVisualState.ImpactFlash01);
                        ApplyShieldRippleAndLowShieldUniforms(_sacredShieldDomeMat, lowShieldRatio);
                    }
                    if (_sacredShieldDiscMat != null)
                    {
                        if (_sacredShieldDiscMat.HasProperty("_Alpha")) _sacredShieldDiscMat.SetFloat("_Alpha", _shieldVisualState.OverchargeDiscAlpha);
                        if (_sacredShieldDiscMat.HasProperty("_ImpactFlash")) _sacredShieldDiscMat.SetFloat("_ImpactFlash", _shieldVisualState.ImpactFlash01);
                        ApplyShieldRippleAndLowShieldUniforms(_sacredShieldDiscMat, lowShieldRatio);
                    }
                    if (_sacredShieldSpacetimeMat != null && _sacredShieldSpacetimeMat.HasProperty("_GlobalWeight"))
                    {
                        _sacredShieldSpacetimeMat.SetFloat("_GlobalWeight", _shieldVisualState.SpacetimeLensWeight);
                    }
                }
            }

            // --- 2. CAMPO DE CURA SAGRADO ([5] REGEN IA — Flor da Vida + Semente + Lótus) ---
            bool healingActive = CombatState.IsRegenPulseActive;
            float healingTarget = healingActive ? 1f : 0f;
            _healingAppear01 = Mathf.MoveTowards(_healingAppear01, healingTarget, dt * (healingActive ? 5.2f : 3.2f));

            if (_sacredHealingRoot != null)
            {
                bool showHealing = _healingAppear01 > 0.01f;
                if (_sacredHealingRoot.activeSelf != showHealing)
                    _sacredHealingRoot.SetActive(showHealing);

                if (showHealing)
                {
                    float ease = _healingAppear01 * _healingAppear01 * (3f - 2f * _healingAppear01);
                    float breath = 1f + Mathf.Sin(now * 2.8f) * 0.022f;
                    _sacredHealingRoot.transform.localScale = Vector3.one * (Mathf.Lerp(0.90f, 1.0f, ease) * breath);

                    if (_sacredHealingDome != null)
                        _sacredHealingDome.transform.Rotate(Vector3.up, -18f * dt, Space.Self);
                    if (_healingFloorMandala != null)
                        _healingFloorMandala.Rotate(Vector3.forward, 16f * dt, Space.Self);
                    if (_healingCrownMandala != null)
                        _healingCrownMandala.Rotate(Vector3.forward, -25f * dt, Space.Self);
                    if (_healingSeedOfLifeRoot != null)
                        _healingSeedOfLifeRoot.Rotate(Vector3.up, 20f * dt, Space.Self);
                    if (_healingBioHelixRoot != null)
                    {
                        _healingBioHelixRoot.Rotate(Vector3.up, 52f * dt, Space.Self);
                        _healingBioHelixRoot.localPosition = new Vector3(0f, Mathf.Sin(now * 2.4f) * 0.28f, 0f);
                    }

                    ApplyTrackedLineAlphaScale(_healingSacredLines, ease);

                    float alphaScale = 0.84f * ease;
                    float pulse = 0.16f + 0.14f * Mathf.Sin(now * 3.6f);
                    if (_sacredHealingDomeMat != null)
                    {
                        if (_sacredHealingDomeMat.HasProperty("_Alpha")) _sacredHealingDomeMat.SetFloat("_Alpha", alphaScale);
                        if (_sacredHealingDomeMat.HasProperty("_ImpactFlash")) _sacredHealingDomeMat.SetFloat("_ImpactFlash", pulse);
                    }
                    if (_sacredHealingDiscMat != null)
                    {
                        if (_sacredHealingDiscMat.HasProperty("_Alpha")) _sacredHealingDiscMat.SetFloat("_Alpha", alphaScale * 0.85f);
                        if (_sacredHealingDiscMat.HasProperty("_ImpactFlash")) _sacredHealingDiscMat.SetFloat("_ImpactFlash", pulse);
                    }
                    if (_sacredHealingSpacetimeMat != null && _sacredHealingSpacetimeMat.HasProperty("_GlobalWeight"))
                    {
                        _sacredHealingSpacetimeMat.SetFloat("_GlobalWeight", Mathf.Clamp01(alphaScale * 0.45f));
                    }
                }
            }
        }

        private void ApplyShieldRippleAndLowShieldUniforms(Material mat, float lowShieldRatio)
        {
            if (mat == null) return;
            if (mat.HasProperty("_ImpactPointsInLocalSpace"))
                mat.SetFloat("_ImpactPointsInLocalSpace", 1.0f);
            for (int ri = 0; ri < ShieldImpactRippleSlots; ri++)
            {
                int id = ShieldImpactPropIds[ri];
                if (mat.HasProperty(id))
                    mat.SetVector(id, _shieldImpactRipples[ri]);
            }
            if (mat.HasProperty("_LowShieldRatio"))
                mat.SetFloat("_LowShieldRatio", lowShieldRatio);
        }

        private Material CreateSacredFieldMaterial(
            Shader shader,
            Texture2D mandalaTex,
            Color primaryHdr,
            Color goldHdr,
            Color impactHdr,
            float fieldMode,
            float flatMandala,
            float fresnelPower,
            float patternScale,
            float flowSpeed,
            float alpha)
        {
            if (shader == null)
                return SkillWorldVfx.MaterialFor(mandalaTex ?? CreateSoftSpaceDustTexture(), additive: true);

            var mat = new Material(shader);
            if (mandalaTex != null && mat.HasProperty("_SacredTex")) mat.SetTexture("_SacredTex", mandalaTex);
            if (mandalaTex != null && mat.HasProperty("_HexTex")) mat.SetTexture("_HexTex", mandalaTex);
            if (mat.HasProperty("_PrimaryColor")) mat.SetColor("_PrimaryColor", primaryHdr);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", primaryHdr);
            if (mat.HasProperty("_AccentGoldColor")) mat.SetColor("_AccentGoldColor", goldHdr);
            if (mat.HasProperty("_ImpactColor")) mat.SetColor("_ImpactColor", impactHdr);
            if (mat.HasProperty("_FieldMode")) mat.SetFloat("_FieldMode", fieldMode);
            if (mat.HasProperty("_FlatMandalaMode")) mat.SetFloat("_FlatMandalaMode", flatMandala);
            if (mat.HasProperty("_FresnelPower")) mat.SetFloat("_FresnelPower", fresnelPower);
            if (mat.HasProperty("_PatternScale")) mat.SetFloat("_PatternScale", patternScale);
            if (mat.HasProperty("_FlowSpeed")) mat.SetFloat("_FlowSpeed", flowSpeed);
            if (mat.HasProperty("_ImpactFlash")) mat.SetFloat("_ImpactFlash", 0f);
            if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", alpha);
            mat.renderQueue = (int)RenderQueue.Transparent + 30;
            return mat;
        }

        private static Transform CreateSacredMandalaQuad(
            Transform parent,
            string name,
            Material mat,
            Vector3 localPos,
            Vector3 localEuler,
            float size)
        {
            var quad = CreateMeshVisualObject(name, parent, GetOrCreateUnitQuadMesh(), mat);
            quad.transform.localPosition = localPos;
            quad.transform.localRotation = Quaternion.Euler(localEuler);
            quad.transform.localScale = new Vector3(size, size, 1f);
            return quad.transform;
        }

        /// <summary>
        /// Constrói um conjunto 3D de Geometria Sagrada Merkaba / Metatron (círculo circunscrito +
        /// dois triângulos equiláteros entrelaçados formando Estrela de 6 Pontas + raios octogonais).
        /// </summary>
        private static Transform BuildSacredMerkabaWireframe(
            Transform parent,
            string name,
            float radius,
            Vector3 tiltEuler,
            Color primaryCol,
            Color accentGoldCol,
            Material lineMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.Euler(tiltEuler);

            // 1. Círculo Sagrado Circunscrito (48 segmentos)
            AddSacredLoopLine(root.transform, "OuterCircle", BuildCirclePointsXZ(radius, 48), primaryCol, 0.085f, lineMat, loop: true);

            // 2. Triângulo Equilátero A (0°, 120°, 240°) — Estrela Merkaba
            AddSacredLoopLine(root.transform, "MerkabaTriA", BuildPolygonPointsXZ(radius * 0.96f, 3, 0f), accentGoldCol, 0.075f, lineMat, loop: true);

            // 3. Triângulo Equilátero B (60°, 180°, 300°) — Estrela de Davi / Hexagrama Sagrado
            AddSacredLoopLine(root.transform, "MerkabaTriB", BuildPolygonPointsXZ(radius * 0.96f, 3, 60f), primaryCol, 0.075f, lineMat, loop: true);

            // 4. Hexágono Interno de Metatron
            AddSacredLoopLine(root.transform, "MetatronInnerHex", BuildPolygonPointsXZ(radius * 0.56f, 6, 30f), accentGoldCol, 0.060f, lineMat, loop: true);

            return root.transform;
        }

        /// <summary>
        /// Constrói a Semente da Vida 3D exata (1 círculo central + 6 círculos periféricos tangentes
        /// formando a roseta sagrada de 6 pétalas + anel envolvente da Flor da Vida).
        /// </summary>
        private static Transform BuildSacredSeedOfLifeWireframe(
            Transform parent,
            string name,
            float ringRadius,
            Color emeraldCol,
            Color goldCol,
            Material lineMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, -1.85f, 0f);

            // Círculo envolvente da Flor da Vida (raio = 2 * ringRadius)
            AddSacredLoopLine(root.transform, "FlowerOuterHalo", BuildCirclePointsXZ(ringRadius * 2.08f, 56), goldCol, 0.08f, lineMat, loop: true);

            // Círculo central da Semente da Vida
            AddSacredLoopLine(root.transform, "SeedCenter", BuildCirclePointsXZ(ringRadius, 36), emeraldCol, 0.068f, lineMat, loop: true);

            // 6 círculos periféricos deslocados por ringRadius em 0°, 60°, 120°, 180°, 240°, 300°
            for (int k = 0; k < 6; k++)
            {
                float ang = k * 60f * Mathf.Deg2Rad;
                Vector3 center = new Vector3(Mathf.Cos(ang) * ringRadius, 0f, Mathf.Sin(ang) * ringRadius);
                var pts = BuildCirclePointsXZ(ringRadius, 32, center);
                AddSacredLoopLine(root.transform, $"SeedPetal_{k + 1}", pts, k % 2 == 0 ? emeraldCol : goldCol, 0.058f, lineMat, loop: true);
            }

            return root.transform;
        }

        /// <summary>
        /// Constrói duas hélices bio-harmônicas sagradas entrelaçadas subindo suavemente em torno da nave durante Cura.
        /// </summary>
        private static Transform BuildSacredHealingBioHelix(
            Transform parent,
            string name,
            float radius,
            float height,
            Color emeraldCol,
            Color goldCol,
            Material lineMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = Vector3.zero;

            const int segs = 44;
            for (int strand = 0; strand < 2; strand++)
            {
                float phaseOffset = strand * Mathf.PI;
                var pts = new Vector3[segs];
                for (int i = 0; i < segs; i++)
                {
                    float u = i / (float)(segs - 1);
                    float ang = u * Mathf.PI * 3.0f + phaseOffset;
                    float env = Mathf.Sin(u * Mathf.PI);
                    float r = radius * (0.72f + 0.32f * env);
                    float y = (u - 0.5f) * height;
                    pts[i] = new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
                }
                AddSacredLoopLine(
                    root.transform,
                    strand == 0 ? "BioHelixEmerald" : "BioHelixGold",
                    pts,
                    strand == 0 ? emeraldCol : goldCol,
                    0.072f,
                    lineMat,
                    loop: false);
            }

            return root.transform;
        }

        private static Vector3[] BuildCirclePointsXZ(float radius, int segments, Vector3 center = default)
        {
            var pts = new Vector3[segments];
            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                pts[i] = center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            }
            return pts;
        }

        private static Vector3[] BuildPolygonPointsXZ(float radius, int sides, float startAngleDeg)
        {
            var pts = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (startAngleDeg + (360f / sides) * i) * Mathf.Deg2Rad;
                pts[i] = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            }
            return pts;
        }

        private static void AddSacredLoopLine(
            Transform parent,
            string name,
            Vector3[] points,
            Color color,
            float width,
            Material lineMat,
            bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = loop;
            lr.positionCount = points.Length;
            lr.SetPositions(points);
            lr.startWidth = width;
            lr.endWidth = width;
            lr.numCornerVertices = 2;
            lr.numCapVertices = 2;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            if (lineMat != null) lr.sharedMaterial = lineMat;
            lr.startColor = color;
            lr.endColor = loop ? color : new Color(color.r, color.g, color.b, color.a * 0.25f);
        }

        /// <summary>
        /// Cria uma cúpula sutil de deformação do espaço-tempo (refração real de _CameraOpaqueTexture
        /// + micro-dispersão cromática + brilho iridescente da curvatura métrica) ao redor de campos magnéticos.
        /// </summary>
        private GameObject CreateMagneticSpacetimeDistortionShell(
            Transform parent,
            string name,
            Mesh sphereMesh,
            Shader distShader,
            Vector3 scaleVec,
            float distortionStrength,
            float chromaticSplit,
            float waveFreq,
            float waveSpeed,
            Color metricTint,
            float shimmerAlpha,
            out Material matOut,
            int renderQueueOffset = 12)
        {
            matOut = null;
            if (parent == null || sphereMesh == null || distShader == null) return null;

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = scaleVec;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = sphereMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var mat = new Material(distShader);
            if (mat.HasProperty("_MetricTint")) mat.SetColor("_MetricTint", metricTint);
            if (mat.HasProperty("_DistortionStrength")) mat.SetFloat("_DistortionStrength", distortionStrength);
            if (mat.HasProperty("_ChromaticSplit")) mat.SetFloat("_ChromaticSplit", chromaticSplit);
            if (mat.HasProperty("_WaveFreq")) mat.SetFloat("_WaveFreq", waveFreq);
            if (mat.HasProperty("_WaveSpeed")) mat.SetFloat("_WaveSpeed", waveSpeed);
            if (mat.HasProperty("_RimPower")) mat.SetFloat("_RimPower", 2.95f);
            if (mat.HasProperty("_ShimmerAlpha")) mat.SetFloat("_ShimmerAlpha", shimmerAlpha);
            if (mat.HasProperty("_GlobalWeight")) mat.SetFloat("_GlobalWeight", 1.0f);
            mat.renderQueue = (int)RenderQueue.Transparent + renderQueueOffset;

            mr.sharedMaterial = mat;
            matOut = mat;
            _spawnedMagneticDistortionShellCount++;
            return go;
        }
    }
}
