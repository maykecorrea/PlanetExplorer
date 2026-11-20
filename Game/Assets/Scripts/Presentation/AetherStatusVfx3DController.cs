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
        private readonly List<StatusEffectType> _toRemoveCache = new List<StatusEffectType>(8);
        private float _animClock;

        private static Texture2D _softGlowTex;
        private static Shader _cachedParticleShader;

        public int ActiveVfxCount => _activeRigs.Count;

        public void BindUnit(CombatUnitState unit)
        {
            _boundUnit = unit;
            EnsureVfxRoot();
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

            // 2. Spawna VFX 3D para novos status ativos
            if (_boundUnit.Statuses == null) return;
            for (int i = 0; i < _boundUnit.Statuses.Count; i++)
            {
                var s = _boundUnit.Statuses[i];
                if (s.RemainingSeconds <= 0f || s.Type == StatusEffectType.None) continue;
                if (_activeRigs.ContainsKey(s.Type)) continue;

                var rig = BuildStatusVfxRig(s.Type);
                if (rig != null)
                {
                    rig.transform.SetParent(_vfxRoot, false);
                    _activeRigs[s.Type] = rig;
                }
            }
        }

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

                    default:
                        break;
                }
            }
        }

        private GameObject BuildStatusVfxRig(StatusEffectType type)
        {
            var root = new GameObject($"Vfx3D_{type}");
            switch (type)
            {
                // ==================== 9 BUFFS ====================
                case StatusEffectType.Protect:
                case StatusEffectType.Shield:
                {
                    // Placas de energia âmbar-dourada metálica nos ombros e tórax
                    root.transform.localPosition = new Vector3(0f, 1.05f, 0f);
                    Color col = new Color(0.96f, 0.72f, 0.25f, 0.72f);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * Mathf.PI * 0.5f;
                        CreateGlowingPrimitive(root.transform, PrimitiveType.Cube, $"Plate_{i}",
                            new Vector3(Mathf.Cos(a) * 0.56f, 0f, Mathf.Sin(a) * 0.56f),
                            new Vector3(0.06f, 0.48f, 0.34f),
                            Quaternion.Euler(0f, -i * 90f, 0f), col);
                    }
                    break;
                }

                case StatusEffectType.Shell:
                {
                    // Runas prateadas e violeta orbitando lentamente a cintura
                    root.transform.localPosition = new Vector3(0f, 0.85f, 0f);
                    Color col = new Color(0.72f, 0.56f, 1.00f, 0.82f);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = (i / 6f) * Mathf.PI * 2f;
                        CreateGlowingPrimitive(root.transform, PrimitiveType.Cube, $"Rune_{i}",
                            new Vector3(Mathf.Cos(a) * 0.62f, (i % 2 == 0 ? 0.08f : -0.08f), Mathf.Sin(a) * 0.62f),
                            new Vector3(0.11f, 0.18f, 0.04f),
                            Quaternion.Euler(0f, -Mathf.Rad2Deg * a, 25f), col);
                    }
                    break;
                }

                case StatusEffectType.Haste:
                {
                    // Linhas de vento dourado e faíscas cinéticas nos calcanhares/ombros
                    root.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                    Color col = new Color(1.00f, 0.86f, 0.34f, 0.85f);
                    for (int i = 0; i < 3; i++)
                    {
                        float a = (i / 3f) * Mathf.PI * 2f;
                        CreateGlowingPrimitive(root.transform, PrimitiveType.Cube, $"WindArc_{i}",
                            new Vector3(Mathf.Cos(a) * 0.52f, i * 0.32f, Mathf.Sin(a) * 0.52f),
                            new Vector3(0.05f, 0.05f, 0.52f),
                            Quaternion.Euler(0f, -Mathf.Rad2Deg * a, 0f), col);
                    }
                    AddSoftParticles(root.transform, new Color(1.00f, 0.85f, 0.30f, 0.75f), 14f, 0.12f, 1.3f, 0.45f);
                    break;
                }

                case StatusEffectType.Regen:
                {
                    // Micro-esporos luminosos verde-jade subindo da armadura
                    root.transform.localPosition = new Vector3(0f, 0.25f, 0f);
                    AddSoftParticles(root.transform, new Color(0.18f, 0.92f, 0.62f, 0.85f), 18f, 0.14f, 0.95f, 0.45f);
                    break;
                }

                case StatusEffectType.Reraise:
                {
                    // Chama branca estelar em formato de fênix acima do ombro direito
                    root.transform.localPosition = new Vector3(0.42f, 1.55f, 0.05f);
                    Color col = new Color(0.95f, 0.98f, 1.00f, 0.92f);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Sphere, "PhoenixCore", Vector3.zero, new Vector3(0.14f, 0.20f, 0.14f), Quaternion.identity, col);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Cube, "WingL", new Vector3(-0.14f, 0.04f, 0f), new Vector3(0.18f, 0.05f, 0.04f), Quaternion.Euler(0f, 0f, 28f), col);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Cube, "WingR", new Vector3(0.14f, 0.04f, 0f), new Vector3(0.18f, 0.05f, 0.04f), Quaternion.Euler(0f, 0f, -28f), col);
                    break;
                }

                case StatusEffectType.Reflect:
                {
                    // Três escudos de cristal lapidado prismático girando ao redor
                    root.transform.localPosition = new Vector3(0f, 1.02f, 0f);
                    Color col = new Color(0.45f, 0.92f, 1.00f, 0.78f);
                    for (int i = 0; i < 3; i++)
                    {
                        float a = (i / 3f) * Mathf.PI * 2f;
                        CreateGlowingPrimitive(root.transform, PrimitiveType.Cube, $"PrismShield_{i}",
                            new Vector3(Mathf.Cos(a) * 0.66f, 0f, Mathf.Sin(a) * 0.66f),
                            new Vector3(0.05f, 0.56f, 0.40f),
                            Quaternion.Euler(0f, -Mathf.Rad2Deg * a, 0f), col);
                    }
                    break;
                }

                case StatusEffectType.Float:
                {
                    // Pedregulhos e anel antigravidade levitando sob as botas
                    root.transform.localPosition = new Vector3(0f, 0.14f, 0f);
                    Color col = new Color(0.40f, 0.82f, 1.00f, 0.75f);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Cylinder, "GravRing", Vector3.zero, new Vector3(0.95f, 0.025f, 0.95f), Quaternion.identity, col);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = (i / 5f) * Mathf.PI * 2f;
                        CreateGlowingPrimitive(root.transform, PrimitiveType.Cube, $"Pebble_{i}",
                            new Vector3(Mathf.Cos(a) * 0.44f, 0.08f + (i % 2) * 0.08f, Mathf.Sin(a) * 0.44f),
                            Vector3.one * 0.09f, Quaternion.Euler(20f * i, 35f * i, 15f * i), new Color(0.65f, 0.72f, 0.80f, 0.9f));
                    }
                    break;
                }

                case StatusEffectType.Invisible:
                {
                    // Halo translúcido de refração óptica camaleão
                    root.transform.localPosition = new Vector3(0f, 0.95f, 0f);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Capsule, "CloakRefract", Vector3.zero, new Vector3(0.75f, 0.85f, 0.75f), Quaternion.identity, new Color(0.66f, 0.88f, 0.95f, 0.22f));
                    break;
                }

                case StatusEffectType.Faith:
                {
                    // Anéis de constelações azul-celeste girando acima da cabeça
                    root.transform.localPosition = new Vector3(0f, 1.92f, 0f);
                    Color col = new Color(0.28f, 0.76f, 1.00f, 0.90f);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Cylinder, "ConstellationRing", Vector3.zero, new Vector3(0.70f, 0.02f, 0.70f), Quaternion.identity, col);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = (i / 6f) * Mathf.PI * 2f;
                        CreateGlowingPrimitive(root.transform, PrimitiveType.Sphere, $"Star_{i}",
                            new Vector3(Mathf.Cos(a) * 0.36f, 0.04f, Mathf.Sin(a) * 0.36f), Vector3.one * 0.07f, Quaternion.identity, Color.white);
                    }
                    break;
                }

                // ==================== 16 DEBUFFS ====================
                case StatusEffectType.Poison:
                {
                    // Névoa tóxica verde-ácido com bolhas químicas
                    root.transform.localPosition = new Vector3(0f, 0.20f, 0f);
                    AddSoftParticles(root.transform, new Color(0.48f, 1.00f, 0.22f, 0.82f), 20f, 0.22f, 0.75f, 0.45f);
                    break;
                }

                case StatusEffectType.Burn:
                {
                    root.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                    AddSoftParticles(root.transform, new Color(1.00f, 0.38f, 0.12f, 0.85f), 22f, 0.20f, 1.15f, 0.38f);
                    break;
                }

                case StatusEffectType.Blind:
                {
                    // Fumaça escura densa cobrindo a altura dos olhos
                    root.transform.localPosition = new Vector3(0f, 1.52f, 0f);
                    AddSoftParticles(root.transform, new Color(0.14f, 0.15f, 0.20f, 0.90f), 16f, 0.28f, 0.25f, 0.28f);
                    break;
                }

                case StatusEffectType.Silence:
                {
                    // Selos rúnicos vermelhos travados em "X" diante do rosto
                    root.transform.localPosition = new Vector3(0f, 1.48f, 0.38f);
                    Color col = new Color(0.92f, 0.22f, 0.30f, 0.92f);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Cube, "SealBarA", Vector3.zero, new Vector3(0.46f, 0.06f, 0.04f), Quaternion.Euler(0f, 0f, 40f), col);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Cube, "SealBarB", Vector3.zero, new Vector3(0.46f, 0.06f, 0.04f), Quaternion.Euler(0f, 0f, -40f), col);
                    break;
                }

                case StatusEffectType.Sleep:
                {
                    // Esporos azuis soníferos flutuando acima da cabeça
                    root.transform.localPosition = new Vector3(0f, 1.65f, 0f);
                    AddSoftParticles(root.transform, new Color(0.35f, 0.54f, 1.00f, 0.85f), 10f, 0.18f, 0.45f, 0.26f);
                    break;
                }

                case StatusEffectType.Immobilize:
                {
                    // Pesos de energia gravitacional roxo-ferro prendendo as botas ao chão
                    root.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                    Color col = new Color(0.50f, 0.28f, 0.95f, 0.90f);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Cylinder, "AnchorDisc", Vector3.zero, new Vector3(1.15f, 0.05f, 1.15f), Quaternion.identity, col);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Cube, "ShackleL", new Vector3(-0.24f, 0.12f, 0f), new Vector3(0.24f, 0.22f, 0.28f), Quaternion.identity, col);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Cube, "ShackleR", new Vector3(0.24f, 0.12f, 0f), new Vector3(0.24f, 0.22f, 0.28f), Quaternion.identity, col);
                    break;
                }

                case StatusEffectType.Disable:
                {
                    // Filamentos de eletricidade estática laranja envolvendo os braços
                    root.transform.localPosition = new Vector3(0f, 1.02f, 0f);
                    Color col = new Color(1.00f, 0.54f, 0.16f, 0.90f);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Cylinder, "StaticBandA", Vector3.zero, new Vector3(0.86f, 0.04f, 0.86f), Quaternion.Euler(14f, 0f, 0f), col);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Cylinder, "StaticBandB", Vector3.zero, new Vector3(0.86f, 0.04f, 0.86f), Quaternion.Euler(-14f, 0f, 0f), col);
                    break;
                }

                case StatusEffectType.Slow:
                {
                    // Lama temporal azul-escura ao redor das pernas
                    root.transform.localPosition = new Vector3(0f, 0.18f, 0f);
                    Color col = new Color(0.16f, 0.30f, 0.58f, 0.80f);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Cylinder, "TimeSludge", Vector3.zero, new Vector3(1.05f, 0.08f, 1.05f), Quaternion.identity, col);
                    break;
                }

                case StatusEffectType.Stop:
                case StatusEffectType.Stun:
                {
                    // Película de gelo temporal transparente envolvendo a unidade
                    root.transform.localPosition = new Vector3(0f, 0.95f, 0f);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Cube, "StasisShell", Vector3.zero, new Vector3(0.92f, 1.82f, 0.92f), Quaternion.identity, new Color(0.60f, 0.92f, 1.00f, 0.34f));
                    break;
                }

                case StatusEffectType.Petrify:
                {
                    // Quartzo cinza-azulado rachado envolvendo a silhueta
                    root.transform.localPosition = new Vector3(0f, 0.90f, 0f);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Cube, "QuartzStatue", Vector3.zero, new Vector3(0.88f, 1.72f, 0.88f), Quaternion.Euler(0f, 18f, 0f), new Color(0.50f, 0.56f, 0.64f, 0.72f));
                    break;
                }

                case StatusEffectType.Confuse:
                {
                    // Estrelas caóticas amarelo-ouro girando tortas sobre a cabeça
                    root.transform.localPosition = new Vector3(0f, 1.86f, 0f);
                    Color col = new Color(1.00f, 0.86f, 0.24f, 0.95f);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (i / 4f) * Mathf.PI * 2f;
                        CreateGlowingPrimitive(root.transform, PrimitiveType.Sphere, $"ChaosStar_{i}",
                            new Vector3(Mathf.Cos(a) * 0.34f, Mathf.Sin(a) * 0.07f, Mathf.Sin(a) * 0.34f), Vector3.one * 0.11f, Quaternion.identity, col);
                    }
                    break;
                }

                case StatusEffectType.Berserk:
                {
                    // Vapor escaldante vermelho-sangue saindo dos ombros
                    root.transform.localPosition = new Vector3(0f, 1.18f, 0f);
                    AddSoftParticles(root.transform, new Color(0.92f, 0.12f, 0.14f, 0.88f), 26f, 0.22f, 1.35f, 0.35f);
                    break;
                }

                case StatusEffectType.Charm:
                {
                    // Pétalas rosadas bioluminescentes orbitando a cabeça
                    root.transform.localPosition = new Vector3(0f, 1.78f, 0f);
                    Color col = new Color(1.00f, 0.44f, 0.72f, 0.92f);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = (i / 5f) * Mathf.PI * 2f;
                        CreateGlowingPrimitive(root.transform, PrimitiveType.Cube, $"Petal_{i}",
                            new Vector3(Mathf.Cos(a) * 0.38f, 0f, Mathf.Sin(a) * 0.38f), new Vector3(0.12f, 0.06f, 0.04f),
                            Quaternion.Euler(25f, -Mathf.Rad2Deg * a, 15f), col);
                    }
                    break;
                }

                case StatusEffectType.Doom:
                {
                    // Chama espectral roxo-negra formando coroa de sentença acima da cabeça
                    root.transform.localPosition = new Vector3(0f, 2.02f, 0f);
                    Color col = new Color(0.46f, 0.10f, 0.68f, 0.92f);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Sphere, "DoomSkull", Vector3.zero, new Vector3(0.26f, 0.30f, 0.26f), Quaternion.identity, col);
                    AddSoftParticles(root.transform, new Color(0.55f, 0.14f, 0.85f, 0.85f), 14f, 0.20f, 0.55f, 0.18f);
                    break;
                }

                case StatusEffectType.Toad:
                {
                    // Sapo-cristal pós-apocalíptico saltitante ao lado/frente
                    root.transform.localPosition = new Vector3(0f, 0.12f, 0.42f);
                    Color col = new Color(0.32f, 0.88f, 0.42f, 0.95f);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Sphere, "ToadBody", Vector3.zero, new Vector3(0.28f, 0.18f, 0.32f), Quaternion.identity, col);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Sphere, "EyeL", new Vector3(-0.08f, 0.11f, 0.10f), Vector3.one * 0.07f, Quaternion.identity, Color.yellow);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Sphere, "EyeR", new Vector3(0.08f, 0.11f, 0.10f), Vector3.one * 0.07f, Quaternion.identity, Color.yellow);
                    break;
                }

                case StatusEffectType.Undead:
                {
                    // Esporos cinzentos fúngicos com brilho roxo pálido
                    root.transform.localPosition = new Vector3(0f, 0.60f, 0f);
                    AddSoftParticles(root.transform, new Color(0.58f, 0.50f, 0.70f, 0.78f), 16f, 0.24f, 0.40f, 0.42f);
                    break;
                }

                case StatusEffectType.Atheist:
                {
                    // Aura opaca de poeira de ferro cinzenta absorvendo brilho mágico
                    root.transform.localPosition = new Vector3(0f, 0.90f, 0f);
                    CreateGlowingPrimitive(root.transform, PrimitiveType.Cylinder, "SignalCutRing", Vector3.zero, new Vector3(0.92f, 0.06f, 0.92f), Quaternion.identity, new Color(0.42f, 0.44f, 0.48f, 0.82f));
                    AddSoftParticles(root.transform, new Color(0.45f, 0.47f, 0.52f, 0.70f), 12f, 0.18f, 0.30f, 0.42f);
                    break;
                }

                default:
                    SafeDestroy(root);
                    return null;
            }

            return root;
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

        private static void AddSoftParticles(Transform parent, Color col, float rate, float size, float speed, float radius)
        {
            var psGo = new GameObject("Particles");
            psGo.transform.SetParent(parent, false);
            var ps = psGo.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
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

            var psr = psGo.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(GetSafeUnlitShader());
            mat.mainTexture = GetSoftGlowTexture();
            mat.color = col;
            psr.sharedMaterial = mat;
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
            const int sz = 32;
            _softGlowTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float nx = (x / (float)(sz - 1)) * 2f - 1f;
                    float ny = (y / (float)(sz - 1)) * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(nx * nx + ny * ny));
                    a = a * a;
                    _softGlowTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            _softGlowTex.Apply();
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
