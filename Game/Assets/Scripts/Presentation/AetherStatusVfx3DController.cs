using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Controlador de Cenografia VFX 3D Persistente para os 25 Status Effects
    /// da Bíblia "Crônicas do Éter Partido" (9 Buffs + 16 Debuffs).
    /// Anexado a cada unidade em combate (e opcionalmente ao herói), gera e anima
    /// em tempo real auras, escudos prismáticos, runas orbitais, partículas e selos 3D
    /// 100% compatíveis com URP e WebGL.
    /// </summary>
    public class AetherStatusVfx3DController : MonoBehaviour
    {
        private CombatUnitState _boundUnit;
        private Transform _vfxRoot;
        private readonly Dictionary<StatusEffectType, GameObject> _activeRigs = new Dictionary<StatusEffectType, GameObject>();
        private StatusHeadIconRow _headRow;
        private readonly List<StatusEffectType> _toRemoveCache = new List<StatusEffectType>(8);
        private float _animClock;

        private static Texture2D _softGlowTex;
        private static Shader _cachedParticleShader;

        public int ActiveVfxCount => _activeRigs.Count;
        /// <summary>Debuffs com ícone sobre a cabeça agora (os que expiraram saem da conta na hora, mesmo com fade em andamento).</summary>
        public int ActiveOverheadDebuffSigilCount => _headRow != null ? _headRow.ActiveDebuffCount : 0;
        /// <summary>Ícones de status (buffs + debuffs) vivos sobre a cabeça.</summary>
        public int ActiveHeadIconCount => _headRow != null ? _headRow.ActiveCount : 0;
        public StatusHeadIconRow HeadIconRow => _headRow;
        public CombatUnitState BoundUnit => _boundUnit;

        /// <summary>
        /// Opacidade translúcida (25%) aplicada às auras persistentes de status (buffs e debuffs)
        /// ao redor dos personagens, mantendo silhueta e rosto totalmente legíveis sem estouro branco aditivo.
        /// </summary>
        public const float StatusAuraAlphaMultiplier = 0.25f;
        public const float StatusAuraEmissionMultiplier = 0.65f;
        public const float BuffVfxAlphaMultiplier = StatusAuraAlphaMultiplier;
        public const float BuffVfxEmissionMultiplier = StatusAuraEmissionMultiplier;

        public static bool IsPersistentBuffStatus(StatusEffectType type)
        {
            switch (type)
            {
                case StatusEffectType.Protect:
                case StatusEffectType.Shield:
                case StatusEffectType.Shell:
                case StatusEffectType.Haste:
                case StatusEffectType.Regen:
                case StatusEffectType.Reraise:
                case StatusEffectType.Reflect:
                case StatusEffectType.Float:
                case StatusEffectType.Invisible:
                case StatusEffectType.Faith:
                    return true;
                default:
                    return false;
            }
        }

        public static readonly StatusEffectType[] All18DebuffTypes =
        {
            StatusEffectType.Poison, StatusEffectType.Burn, StatusEffectType.Blind, StatusEffectType.Silence,
            StatusEffectType.Sleep, StatusEffectType.Immobilize, StatusEffectType.Disable, StatusEffectType.Slow,
            StatusEffectType.Stop, StatusEffectType.Stun, StatusEffectType.Petrify, StatusEffectType.Confuse,
            StatusEffectType.Berserk, StatusEffectType.Charm, StatusEffectType.Doom, StatusEffectType.Toad,
            StatusEffectType.Undead, StatusEffectType.Atheist
        };

        public void BindUnit(CombatUnitState unit)
        {
            _boundUnit = unit;
            EnsureVfxRoot();
            _headRow = StatusHeadIconRow.GetOrAdd(gameObject, unit);
            SyncActiveStatuses();
        }

        private void EnsureVfxRoot()
        {
            if (_vfxRoot != null) return;
            var go = new GameObject("AetherStatusVfx3DRoot");
            _vfxRoot = go.transform;
            _vfxRoot.SetParent(transform, false);
            _vfxRoot.localPosition = Vector3.zero;
        }

        private void Update()
        {
            if (_boundUnit == null) return;
            _animClock += Time.deltaTime;
            SyncActiveStatuses();
            AnimateActiveRigs(Time.deltaTime);
        }

        public void SyncActiveStatuses()
        {
            if (_boundUnit == null) return;
            EnsureVfxRoot();

            // 1. Remove VFX de status que expiraram
            _toRemoveCache.Clear();
            foreach (var kv in _activeRigs)
            {
                if (!_boundUnit.HasStatus(kv.Key))
                    _toRemoveCache.Add(kv.Key);
            }
            for (int i = 0; i < _toRemoveCache.Count; i++)
            {
                var st = _toRemoveCache[i];
                if (_activeRigs.TryGetValue(st, out var rigObj) && rigObj != null)
                    SafeDestroy(rigObj);
                _activeRigs.Remove(st);
            }

            // 2. Ícones de status sobre a cabeça (todos os efeitos, buffs + debuffs) e rigs VFX 3D persistentes
            _headRow?.Sync();
            if (_boundUnit.Statuses == null) return;
            for (int i = 0; i < _boundUnit.Statuses.Count; i++)
            {
                var s = _boundUnit.Statuses[i];
                if (s.RemainingSeconds <= 0f || s.Type == StatusEffectType.None) continue;
                if (!_activeRigs.ContainsKey(s.Type))
                {
                    var rig = BuildStatusVfxRig(s.Type);
                    if (rig != null)
                    {
                        rig.transform.SetParent(_vfxRoot, false);
                        _activeRigs[s.Type] = rig;
                    }
                }
            }
        }

        public static bool IsOverheadDebuffType(StatusEffectType type)
        {
            for (int i = 0; i < All18DebuffTypes.Length; i++)
                if (All18DebuffTypes[i] == type) return true;
            return false;
        }

        /// <summary>Cor do aro/borda do efeito (paleta de elementos do catálogo de ícones).</summary>
        public static Color GetDebuffOverheadColor(StatusEffectType type) => StatusEffectIconCatalog.RimColor(type);

        private void AnimateActiveRigs(float dt)
        {
            if (dt <= 0f || _activeRigs.Count == 0) return;

            foreach (var kv in _activeRigs)
            {
                var go = kv.Value;
                if (go == null) continue;
                var tr = go.transform;

                switch (kv.Key)
                {
                    case StatusEffectType.Protect:
                    case StatusEffectType.Shield:
                        tr.Rotate(0f, 52f * dt, 0f, Space.Self);
                        float pulse = 1.0f + Mathf.Sin(_animClock * 4.5f) * 0.06f;
                        tr.localScale = Vector3.one * pulse;
                        break;

                    case StatusEffectType.Shell:
                        tr.Rotate(0f, -38f * dt, 0f, Space.Self);
                        tr.localPosition = new Vector3(0f, 0.85f + Mathf.Sin(_animClock * 2.6f) * 0.06f, 0f);
                        break;

                    case StatusEffectType.Haste:
                        tr.Rotate(0f, 220f * dt, 0f, Space.Self);
                        break;

                    case StatusEffectType.Reraise:
                        tr.localPosition = new Vector3(0.42f, 1.55f + Mathf.Sin(_animClock * 3.8f) * 0.08f, 0.05f);
                        tr.Rotate(0f, 85f * dt, 0f, Space.Self);
                        break;

                    case StatusEffectType.Reflect:
                        tr.Rotate(0f, 95f * dt, 0f, Space.Self);
                        break;

                    case StatusEffectType.Float:
                        tr.Rotate(0f, 65f * dt, 0f, Space.Self);
                        break;

                    case StatusEffectType.Faith:
                        tr.Rotate(0f, 45f * dt, 0f, Space.Self);
                        tr.localPosition = new Vector3(0f, 1.92f + Mathf.Sin(_animClock * 2.2f) * 0.04f, 0f);
                        break;

                    case StatusEffectType.Confuse:
                        tr.Rotate(14f * Mathf.Sin(_animClock * 5f) * dt, 180f * dt, 0f, Space.Self);
                        break;

                    case StatusEffectType.Charm:
                        tr.Rotate(0f, 75f * dt, 0f, Space.Self);
                        tr.localPosition = new Vector3(0f, 1.78f + Mathf.Sin(_animClock * 3.2f) * 0.06f, 0f);
                        break;

                    case StatusEffectType.Doom:
                        float doomPulse = 1.0f + Mathf.Sin(_animClock * 7.0f) * 0.12f;
                        tr.localScale = Vector3.one * doomPulse;
                        tr.Rotate(0f, -45f * dt, 0f, Space.Self);
                        break;

                    case StatusEffectType.Slow:
                        tr.Rotate(0f, -18f * dt, 0f, Space.Self);
                        break;

                    case StatusEffectType.Disable:
                        tr.Rotate(0f, 140f * dt, 0f, Space.Self);
                        break;

                    case StatusEffectType.Toad:
                        float hop = Mathf.Abs(Mathf.Sin(_animClock * 5.2f)) * 0.16f;
                        tr.localPosition = new Vector3(0f, 0.12f + hop, 0.42f);
                        break;

                    case StatusEffectType.Poison:
                        tr.Rotate(0f, 24f * dt, 0f, Space.Self);
                        break;

                    case StatusEffectType.Burn:
                        tr.Rotate(0f, -42f * dt, 0f, Space.Self);
                        break;

                    case StatusEffectType.Berserk:
                        float ragePulse = 1.0f + Mathf.Sin(_animClock * 6.2f) * 0.08f;
                        tr.localScale = new Vector3(ragePulse, 1f, ragePulse);
                        tr.Rotate(0f, 68f * dt, 0f, Space.Self);
                        break;

                    case StatusEffectType.Pressagio:
                        tr.Rotate(0f, -32f * dt, 0f, Space.Self);
                        break;

                    default:
                        break;
                }
            }
        }

        private GameObject BuildStatusVfxRig(StatusEffectType type)
        {
            var root = new GameObject($"Vfx3D_{type}");
            float auraAlphaScale = StatusAuraAlphaMultiplier;
            float auraEmissionScale = StatusAuraEmissionMultiplier;
            switch (type)
            {
                // ==================== 9 BUFFS (UPGRADE AAA SHADERS & MESHES BLENDER) ====================
                case StatusEffectType.Protect:
                case StatusEffectType.Shield:
                {
                    // Cúpula Fresnel dourada translúcida: alfa sutil + fresnel na borda, herói 100% legível.
                    root.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                    Color col = new Color(0.98f, 0.82f, 0.32f, 0.62f);
                    CreateAaaStatusMesh(root.transform, "ProtectFresnelDome", VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel,
                        VfxTextureKind.CausticsFine, VfxTextureKind.CausticsFine, Vector3.zero, new Vector3(1.08f, 1.95f, 1.08f), Quaternion.identity, col, 1.65f * auraEmissionScale, 0.6f, 3.6f, auraAlphaScale);
                    break;
                }

                case StatusEffectType.Shell:
                {
                    // Cúpula Arcana violeta + anéis astrolábicos orbitais
                    root.transform.localPosition = new Vector3(0f, 0.85f, 0f);
                    Color col = new Color(0.72f, 0.56f, 1.00f, 0.90f);
                    CreateAaaStatusMesh(root.transform, "ShellRings", VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel,
                        VfxTextureKind.CausticsFine, VfxTextureKind.VoronoiEnergy, Vector3.zero, Vector3.one * 0.72f, Quaternion.identity, col, 2.4f * auraEmissionScale, 0.6f, 0f, auraAlphaScale);
                    break;
                }

                case StatusEffectType.Haste:
                {
                    // Fitas Espirais douradas de aceleração cinética + partículas
                    root.transform.localPosition = new Vector3(0f, 0.15f, 0f);
                    Color col = new Color(1.00f, 0.86f, 0.34f, 0.90f);
                    CreateAaaStatusMesh(root.transform, "HasteRibbons", VfxMeshKind.RibbonSpiral, VfxShaderKind.EnergyFresnel,
                        VfxTextureKind.FluidWisps, VfxTextureKind.FluidWisps, Vector3.zero, new Vector3(0.75f, 0.65f, 0.75f), Quaternion.identity, col, 2.6f * auraEmissionScale, 0.6f, 0f, auraAlphaScale);
                    AddSoftParticles(root.transform, new Color(1.00f, 0.85f, 0.30f, 0.75f * auraAlphaScale), 14f, 0.14f, 1.3f, 0.45f);
                    break;
                }

                case StatusEffectType.Regen:
                {
                    // Micro-esporos luminosos verde-jade + círculo suave no solo
                    root.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                    Color col = new Color(0.18f, 0.96f, 0.64f, 0.88f);
                    CreateAaaStatusMesh(root.transform, "RegenSeal", VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal,
                        VfxTextureKind.AnuCircle, VfxTextureKind.FluidWisps, Vector3.zero, Vector3.one * 0.95f, Quaternion.identity, col, 2.1f * auraEmissionScale, 0.5f, 0f, auraAlphaScale);
                    AddSoftParticles(root.transform, new Color(col.r, col.g, col.b, col.a * auraAlphaScale), 18f, 0.14f, 0.95f, 0.45f);
                    break;
                }

                case StatusEffectType.Reraise:
                {
                    // Estrela Fênix HDR acima do ombro direito
                    root.transform.localPosition = new Vector3(0.42f, 1.55f, 0.05f);
                    Color col = new Color(1.00f, 0.96f, 0.82f, 0.95f);
                    CreateAaaStatusMesh(root.transform, "PhoenixHalo", VfxMeshKind.GroundDisc, VfxShaderKind.ShockwaveRing,
                        VfxTextureKind.ImpactStar, VfxTextureKind.FluidWisps, Vector3.zero, Vector3.one * 0.42f, Quaternion.Euler(90f, 0f, 0f), col, 3.2f * auraEmissionScale, 0.6f, 0f, auraAlphaScale);
                    break;
                }

                case StatusEffectType.Reflect:
                {
                    // 3 Cristais prismáticos facetados (Blender) + Cúpula Fresnel ciano
                    root.transform.localPosition = new Vector3(0f, 1.02f, 0f);
                    Color col = new Color(0.42f, 0.94f, 1.00f, 0.88f);
                    for (int i = 0; i < 3; i++)
                    {
                        float a = (i / 3f) * Mathf.PI * 2f;
                        CreateAaaStatusMesh(root.transform, $"PrismCrystal_{i}", VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel,
                            VfxTextureKind.CausticsFine, VfxTextureKind.VoronoiEnergy,
                            new Vector3(Mathf.Cos(a) * 0.68f, -0.35f, Mathf.Sin(a) * 0.68f),
                            new Vector3(0.48f, 0.58f, 0.48f), Quaternion.Euler(0f, -Mathf.Rad2Deg * a, 0f), col, 2.6f * auraEmissionScale, 0.6f, 0f, auraAlphaScale);
                    }
                    break;
                }

                case StatusEffectType.Float:
                {
                    // Antigravidade AAA: anel de shockwave + 5 pedregulhos/cristais levitando sob as botas!
                    root.transform.localPosition = new Vector3(0f, 0.12f, 0f);
                    Color col = new Color(0.36f, 0.88f, 1.00f, 0.90f);
                    CreateAaaStatusMesh(root.transform, "GravWaveRing", VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing,
                        VfxTextureKind.ShockwaveRing, VfxTextureKind.CausticsFine, Vector3.zero, Vector3.one * 0.68f, Quaternion.identity, col, 2.5f * auraEmissionScale, 0.6f, 0f, auraAlphaScale);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = (i / 5f) * Mathf.PI * 2f;
                        CreateAaaStatusMesh(root.transform, $"LevCrystal_{i}", VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel,
                            VfxTextureKind.VoronoiEnergy, VfxTextureKind.CausticsFine,
                            new Vector3(Mathf.Cos(a) * 0.50f, 0.05f + (i % 2) * 0.10f, Mathf.Sin(a) * 0.50f),
                            Vector3.one * 0.18f, Quaternion.Euler(18f * i, 35f * i, 22f * i), col, 2.2f * auraEmissionScale, 0.6f, 0f, auraAlphaScale);
                    }
                    break;
                }

                case StatusEffectType.Invisible:
                {
                    // Cúpula translúcida de refração óptica Fresnel
                    root.transform.localPosition = new Vector3(0f, 0.06f, 0f);
                    CreateAaaStatusMesh(root.transform, "CloakRefract", VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel,
                        VfxTextureKind.CausticsFine, VfxTextureKind.CausticsFine, Vector3.zero, new Vector3(0.85f, 1.75f, 0.85f), Quaternion.identity,
                        new Color(0.66f, 0.90f, 1.0f, 0.58f), 1.65f * auraEmissionScale, 0.6f, 0f, auraAlphaScale);
                    break;
                }

                case StatusEffectType.Faith:
                {
                    // Círculo Cósmico de ANU azul-celeste girando acima da cabeça!
                    root.transform.localPosition = new Vector3(0f, 1.92f, 0f);
                    Color col = new Color(0.28f, 0.82f, 1.00f, 0.95f);
                    CreateAaaStatusMesh(root.transform, "FaithAnuHalo", VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal,
                        VfxTextureKind.AnuCircle, VfxTextureKind.CausticsFine, Vector3.zero, Vector3.one * 0.78f, Quaternion.identity, col, 2.8f * auraEmissionScale, 0.85f, 0f, auraAlphaScale);
                    break;
                }

                // ==================== 16 DEBUFFS (UPGRADE AAA — MESMA TRANSPARÊNCIA 25% NAS AURAS) ====================
                case StatusEffectType.Poison:
                {
                    // Névoa tóxica baixa rente ao chão (0.2..1.5 m) com anel de corrosão e bolhas/esporos esmeralda (ZERO cone/tornadinho!)
                    root.transform.localPosition = new Vector3(0f, 0.04f, 0f);
                    Color col = new Color(0.32f, 0.96f, 0.40f, 0.86f);
                    Color acidRim = new Color(0.62f, 1.00f, 0.24f, 0.72f);
                    CreateAaaStatusMesh(root.transform, "PoisonVortex", VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal,
                        VfxTextureKind.SmokeDissolve, VfxTextureKind.FluidWisps, Vector3.zero, new Vector3(0.86f, 0.86f, 0.86f), Quaternion.identity, col, 1.85f * auraEmissionScale, 0.35f, 0f, auraAlphaScale);
                    CreateAaaStatusMesh(root.transform, "PoisonSporeHalo", VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing,
                        VfxTextureKind.FluidWisps, VfxTextureKind.SmokeDissolve, new Vector3(0f, 0.12f, 0f), new Vector3(0.46f, 0.22f, 0.46f), Quaternion.identity, acidRim, 1.55f * auraEmissionScale, -0.45f, 0f, auraAlphaScale * 0.75f);
                    AddSoftParticles(root.transform, new Color(col.r, col.g, col.b, col.a * auraAlphaScale), 16f, 0.24f, 0.62f, 0.52f, microShapeMode: 4);
                    break;
                }

                case StatusEffectType.Burn:
                {
                    // Brasa incandescente baixa no solo + fita fina de calor (ZERO cone/funil gigante!)
                    root.transform.localPosition = new Vector3(0f, 0.04f, 0f);
                    Color col = new Color(1.00f, 0.42f, 0.12f, 0.88f);
                    Color goldFlame = new Color(1.00f, 0.78f, 0.24f, 0.78f);
                    CreateAaaStatusMesh(root.transform, "BurnFunnel", VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal,
                        VfxTextureKind.GroundCrack, VfxTextureKind.SmokeDissolve, Vector3.zero, new Vector3(0.84f, 0.84f, 0.84f), Quaternion.identity, col, 2.2f * auraEmissionScale, 0.25f, 0f, auraAlphaScale);
                    CreateAaaStatusMesh(root.transform, "BurnEmberRibbon", VfxMeshKind.RibbonSpiral, VfxShaderKind.EnergyFresnel,
                        VfxTextureKind.FluidWisps, VfxTextureKind.SmokeDissolve, new Vector3(0f, 0.06f, 0f), new Vector3(0.46f, 0.34f, 0.46f), Quaternion.identity, goldFlame, 1.9f * auraEmissionScale, 0.85f, 3.4f, auraAlphaScale * 0.80f, useEnergyRibbon: true);
                    AddSoftParticles(root.transform, new Color(col.r, col.g, col.b, col.a * auraAlphaScale), 20f, 0.18f, 0.92f, 0.42f, microShapeMode: 1);
                    break;
                }

                case StatusEffectType.Blind:
                {
                    root.transform.localPosition = new Vector3(0f, 1.52f, 0f);
                    AddSoftParticles(root.transform, new Color(0.18f, 0.16f, 0.26f, 0.92f * auraAlphaScale), 16f, 0.28f, 0.25f, 0.28f);
                    break;
                }

                case StatusEffectType.Silence:
                {
                    // Selos vermelhos em X (vfx_slash_double_cross) diante do rosto
                    root.transform.localPosition = new Vector3(0f, 1.48f, 0.38f);
                    Color col = new Color(0.98f, 0.22f, 0.32f, 0.95f);
                    CreateAaaStatusMesh(root.transform, "SilenceCross", VfxMeshKind.SlashDoubleCross, VfxShaderKind.ErosionSlash,
                        VfxTextureKind.PierceStreak, VfxTextureKind.VoronoiEnergy, Vector3.zero, Vector3.one * 0.28f, Quaternion.Euler(-90f, 0f, 0f), col, 2.8f * auraEmissionScale, 0.6f, 0f, auraAlphaScale); // −90° desfaz a correção forward: X em pé, de frente, diante do rosto
                    break;
                }

                case StatusEffectType.Sleep:
                {
                    root.transform.localPosition = new Vector3(0f, 1.65f, 0f);
                    AddSoftParticles(root.transform, new Color(0.35f, 0.54f, 1.00f, 0.85f * auraAlphaScale), 10f, 0.18f, 0.45f, 0.26f);
                    break;
                }

                case StatusEffectType.Immobilize:
                {
                    // Cratera gravitacional roxa travando o piso sob as botas!
                    root.transform.localPosition = new Vector3(0f, 0.06f, 0f);
                    Color col = new Color(0.54f, 0.28f, 1.00f, 0.92f);
                    CreateAaaStatusMesh(root.transform, "AnchorCrack", VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal,
                        VfxTextureKind.GroundCrack, VfxTextureKind.VoronoiEnergy, Vector3.zero, Vector3.one * 1.15f, Quaternion.identity, col, 2.6f * auraEmissionScale, 0f, 0f, auraAlphaScale);
                    break;
                }

                case StatusEffectType.Disable:
                {
                    // Arcos elétricos estáticos laranja (vfx_04_lightning_arc) envolvendo o tronco!
                    root.transform.localPosition = new Vector3(0f, 1.02f, 0f);
                    Color col = new Color(1.00f, 0.56f, 0.16f, 0.95f);
                    CreateAaaStatusMesh(root.transform, "StaticArcs", VfxMeshKind.ChronoRings, VfxShaderKind.ErosionSlash,
                        VfxTextureKind.LightningArc, VfxTextureKind.VoronoiEnergy, Vector3.zero, Vector3.one * 0.65f, Quaternion.identity, col, 3.0f * auraEmissionScale, 0.6f, 0f, auraAlphaScale);
                    break;
                }

                case StatusEffectType.Slow:
                {
                    // Relógio Quântico azul-escuro girando em câmera lenta no solo!
                    root.transform.localPosition = new Vector3(0f, 0.06f, 0f);
                    Color col = new Color(0.24f, 0.46f, 0.92f, 0.90f);
                    CreateAaaStatusMesh(root.transform, "SlowClock", VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal,
                        VfxTextureKind.QuantumClock, VfxTextureKind.SmokeDissolve, Vector3.zero, Vector3.one * 1.12f, Quaternion.identity, col, 2.3f * auraEmissionScale, -0.18f, 0f, auraAlphaScale);
                    break;
                }

                case StatusEffectType.Stop:
                case StatusEffectType.Stun:
                {
                    // Estase Temporal AAA: Relógio Quântico congelado + Cúpula Fresnel gélida!
                    root.transform.localPosition = new Vector3(0f, 0.06f, 0f);
                    Color col = new Color(0.52f, 0.92f, 1.00f, 0.92f);
                    CreateAaaStatusMesh(root.transform, "StasisClock", VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal,
                        VfxTextureKind.QuantumClock, VfxTextureKind.VoronoiEnergy, Vector3.zero, Vector3.one * 1.25f, Quaternion.identity, col, 2.8f * auraEmissionScale, 0f, 0f, auraAlphaScale);
                    CreateAaaStatusMesh(root.transform, "StasisDome", VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel,
                        VfxTextureKind.VoronoiEnergy, VfxTextureKind.CausticsFine, Vector3.zero, new Vector3(0.95f, 1.88f, 0.95f), Quaternion.identity, col, 2.4f * auraEmissionScale, 0.6f, 0f, auraAlphaScale);
                    break;
                }

                case StatusEffectType.Petrify:
                {
                    // Estilhaços de quartzo cinza-azulado + cúpula rachada
                    root.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                    Color col = new Color(0.58f, 0.66f, 0.76f, 0.88f);
                    CreateAaaStatusMesh(root.transform, "QuartzDome", VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel,
                        VfxTextureKind.GroundCrack, VfxTextureKind.VoronoiEnergy, Vector3.zero, new Vector3(0.90f, 1.75f, 0.90f), Quaternion.identity, col, 1.8f * auraEmissionScale, 0.6f, 0f, auraAlphaScale);
                    break;
                }

                case StatusEffectType.Confuse:
                {
                    root.transform.localPosition = new Vector3(0f, 1.86f, 0f);
                    Color col = new Color(1.00f, 0.86f, 0.24f, 0.95f);
                    CreateAaaStatusMesh(root.transform, "ChaosRings", VfxMeshKind.ChronoRings, VfxShaderKind.ErosionSlash,
                        VfxTextureKind.ImpactStar, VfxTextureKind.FluidWisps, Vector3.zero, Vector3.one * 0.36f, Quaternion.Euler(22f, 0f, 18f), col, 2.8f * auraEmissionScale, 0.6f, 0f, auraAlphaScale);
                    break;
                }

                case StatusEffectType.Berserk:
                {
                    // Anel pulsante carmesim rente ao chão + faíscas de fúria (ZERO cone invertido!)
                    root.transform.localPosition = new Vector3(0f, 0.10f, 0f);
                    Color col = new Color(0.98f, 0.18f, 0.20f, 0.90f);
                    CreateAaaStatusMesh(root.transform, "BerserkAura", VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing,
                        VfxTextureKind.ShockwaveRing, VfxTextureKind.FluidWisps, Vector3.zero, new Vector3(0.56f, 0.30f, 0.56f), Quaternion.identity, col, 2.4f * auraEmissionScale, 0.8f, 0f, auraAlphaScale);
                    AddSoftParticles(root.transform, new Color(col.r, col.g, col.b, col.a * auraAlphaScale), 22f, 0.18f, 1.10f, 0.38f, microShapeMode: 1);
                    break;
                }

                case StatusEffectType.Charm:
                {
                    root.transform.localPosition = new Vector3(0f, 1.78f, 0f);
                    Color col = new Color(1.00f, 0.44f, 0.76f, 0.95f);
                    CreateAaaStatusMesh(root.transform, "CharmHalo", VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal,
                        VfxTextureKind.AnuCircle, VfxTextureKind.FluidWisps, Vector3.zero, Vector3.one * 0.62f, Quaternion.identity, col, 2.6f * auraEmissionScale, 1.2f, 0f, auraAlphaScale);
                    break;
                }

                case StatusEffectType.Doom:
                {
                    // Relógio de Sentença roxo-negro + anéis astrolábicos pulsando acima da cabeça!
                    root.transform.localPosition = new Vector3(0f, 2.04f, 0f);
                    Color col = new Color(0.62f, 0.16f, 0.95f, 0.95f);
                    CreateAaaStatusMesh(root.transform, "DoomClock", VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal,
                        VfxTextureKind.QuantumClock, VfxTextureKind.SmokeDissolve, Vector3.zero, Vector3.one * 0.68f, Quaternion.identity, col, 3.0f * auraEmissionScale, -1.6f, 0f, auraAlphaScale);
                    AddSoftParticles(root.transform, new Color(col.r, col.g, col.b, col.a * auraAlphaScale), 14f, 0.20f, 0.55f, 0.18f);
                    break;
                }

                case StatusEffectType.Toad:
                {
                    root.transform.localPosition = new Vector3(0f, 0.12f, 0.42f);
                    Color col = new Color(0.32f, 0.88f, 0.42f, 0.95f);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Sphere, "ToadBody", Vector3.zero, new Vector3(0.28f, 0.18f, 0.32f), Quaternion.identity, col);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Sphere, "EyeL", new Vector3(-0.08f, 0.11f, 0.10f), Vector3.one * 0.07f, Quaternion.identity, Color.yellow);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Sphere, "EyeR", new Vector3(0.08f, 0.11f, 0.10f), Vector3.one * 0.07f, Quaternion.identity, Color.yellow);
                    break;
                }

                case StatusEffectType.Undead:
                {
                    root.transform.localPosition = new Vector3(0f, 0.60f, 0f);
                    AddSoftParticles(root.transform, new Color(0.58f, 0.50f, 0.78f, 0.82f * auraAlphaScale), 16f, 0.24f, 0.40f, 0.42f);
                    break;
                }

                case StatusEffectType.Atheist:
                {
                    root.transform.localPosition = new Vector3(0f, 0.90f, 0f);
                    Color col = new Color(0.50f, 0.52f, 0.58f, 0.85f);
                    CreateAaaStatusMesh(root.transform, "SignalCutRings", VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel,
                        VfxTextureKind.SmokeDissolve, VfxTextureKind.SmokeDissolve, Vector3.zero, Vector3.one * 0.66f, Quaternion.identity, col, 1.6f * auraEmissionScale, 0.6f, 0f, auraAlphaScale);
                    AddSoftParticles(root.transform, new Color(col.r, col.g, col.b, col.a * auraAlphaScale), 12f, 0.18f, 0.30f, 0.42f);
                    break;
                }

                case StatusEffectType.Pressagio:
                {
                    // Selo estelar índigo-dourado invertido sob os pés (nunca cone vertical!)
                    root.transform.localPosition = new Vector3(0f, 0.04f, 0f);
                    Color col = new Color(0.71f, 0.43f, 1.00f, 0.84f);
                    CreateAaaStatusMesh(root.transform, "PressagioSeal", VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal,
                        VfxTextureKind.AnuCircle, VfxTextureKind.CausticsFine, Vector3.zero, Vector3.one * 0.86f, Quaternion.identity, col, 1.9f * auraEmissionScale, -0.55f, 0f, auraAlphaScale * 0.88f);
                    break;
                }

                default:
                    SafeDestroy(root);
                    return null;
            }

            return root;
        }

        private static GameObject CreateAaaStatusMesh(
            Transform parent,
            string name,
            VfxMeshKind meshKind,
            VfxShaderKind shaderKind,
            VfxTextureKind mainTex,
            VfxTextureKind noiseTex,
            Vector3 localPos,
            Vector3 localScale,
            Quaternion localRot,
            Color col,
            float emission = 2.4f,
            float spinSpeed = 0.6f,
            float fresnelPower = 0f,
            float alphaScale = 1f,
            bool useEnergyRibbon = false)
        {
            // Trava absoluta anti-tornadinho: nenhuma aura de status pode instanciar o cone invertido VortexFunnel!
            if (meshKind == VfxMeshKind.VortexFunnel)
            {
                meshKind = VfxMeshKind.RibbonSpiral;
                useEnergyRibbon = true;
                localScale = new Vector3(
                    Mathf.Min(localScale.x, 0.56f),
                    Mathf.Min(localScale.y, 0.36f),
                    Mathf.Min(localScale.z, 0.56f));
                if (fresnelPower <= 0f) fresnelPower = 3.4f;
            }

            var mesh = VfxObjectPoolAndLibrary.GetMesh(meshKind);
            var mat = (useEnergyRibbon ? SkillWorldVfx.EnergyRibbonMaterial() : null)
                ?? VfxObjectPoolAndLibrary.GetTemplateMaterial(shaderKind);
            if (mesh == null || mat == null)
                return CreateGlowingPrimitive(parent, PrimitiveType.Sphere, name, localPos, localScale * 0.5f, localRot, new Color(col.r, col.g, col.b, col.a * alphaScale));

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot * VfxMeshBasis.CorrectionRotation(meshKind);
            go.transform.localScale = localScale;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            var mpb = new MaterialPropertyBlock();
            var tMain = VfxObjectPoolAndLibrary.GetTexture(mainTex);
            var tNoise = VfxObjectPoolAndLibrary.GetTexture(noiseTex);
            if (tMain != null) mpb.SetTexture("_MainTex", tMain);
            if (tNoise != null) mpb.SetTexture("_NoiseTex", tNoise);
            mpb.SetColor("_Color", col);
            mpb.SetColor("_CoreColor", new Color(col.r * 1.6f + 0.25f, col.g * 1.6f + 0.25f, col.b * 1.6f + 0.25f, 1f));
            mpb.SetColor("_RimColor", new Color(col.r * 1.8f + 0.30f, col.g * 1.8f + 0.30f, col.b * 1.8f + 0.30f, 1f));
            mpb.SetColor("_AccentColor", new Color(col.r * 1.6f + 0.25f, col.g * 1.6f + 0.25f, col.b * 1.6f + 0.25f, 1f));
            mpb.SetFloat("_EmissionPower", emission);
            mpb.SetFloat("_Alpha", Mathf.Clamp(col.a * alphaScale, 0f, SkillVfxArchetypeCatalog.MaxStatusAuraAlpha));
            mpb.SetFloat("_SpinSpeed", spinSpeed);
            if (fresnelPower > 0f) mpb.SetFloat("_FresnelPower", fresnelPower);
            mr.SetPropertyBlock(mpb);
            return go;
        }

        private static GameObject CreateGlowingPrimitive(Transform parent, PrimitiveType prim, string name, Vector3 localPos, Vector3 localScale, Quaternion localRot, Color col)
        {
            var go = GameObject.CreatePrimitive(prim);
            go.name = name;
            SafeDestroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                var shader = GetSafeUnlitShader();
                var mat = new Material(shader);
                mat.color = col;
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            return go;
        }

        private static void AddSoftParticles(Transform parent, Color col, float rate, float size, float speed, float radius, int microShapeMode = 0)
        {
            var psGo = new GameObject("Particles");
            psGo.transform.SetParent(parent, false);
            var ps = psGo.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size * 1.2f);
            main.startColor = col;
            main.maxParticles = 40;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var em = ps.emission;
            em.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.88f, 0.2f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = psGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = VfxObjectPoolAndLibrary.GetMicroParticleMaterial(microShapeMode)
                ?? SkillWorldVfx.MaterialFor(GetSoftGlowTexture(), additive: true);
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
        }

        private static Shader GetSafeUnlitShader()
        {
            if (_cachedParticleShader == null)
            {
                _cachedParticleShader = Shader.Find("Sprites/Default")
                    ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit");
            }
            return _cachedParticleShader;
        }

        private static Texture2D GetSoftGlowTexture()
        {
            if (_softGlowTex != null) return _softGlowTex;
            const int sz = 64;
            _softGlowTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                name = "StatusSoftGlowPremult",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float ny = ((y + 0.5f) / sz) * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float nx = ((x + 0.5f) / sz) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = r >= 0.96f ? 0f : Mathf.Clamp01(1f - r);
                    float v = a * a;
                    px[y * sz + x] = new Color(v, v, v, v);
                }
            }
            _softGlowTex.SetPixels(px);
            _softGlowTex.Apply(false, false);
            return _softGlowTex;
        }

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
