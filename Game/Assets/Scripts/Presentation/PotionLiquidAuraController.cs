using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.Audio;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Paleta oficial da cor do líquido de cada poção/comida e matemática harmônica
    /// que combina infinitas auras ativas em UMA única aura fluida contínua (sem briga visual,
    /// sem z-fighting e sem estourar bloom mesmo com 15+ poções ativas simultaneamente).
    /// </summary>
    public static class PotionLiquidPalette
    {
        public readonly struct LiquidColors
        {
            public readonly Color Primary;
            public readonly Color Secondary;

            public LiquidColors(Color primary, Color secondary)
            {
                Primary = primary;
                Secondary = secondary;
            }
        }

        public static LiquidColors Resolve(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
                return new LiquidColors(new Color(0.28f, 0.88f, 1.00f, 1f), new Color(0.75f, 0.96f, 1.00f, 1f));

            string id = itemId.Trim().ToLowerInvariant();

            // Poções de Vida (vermelho rubi luminoso + rosa dourado)
            if (id.StartsWith("pot_heal"))
                return new LiquidColors(new Color(1.00f, 0.20f, 0.34f, 1f), new Color(1.00f, 0.58f, 0.68f, 1f));

            // Poções de Mana (azul safira astral + ciano cristalino)
            if (id.StartsWith("pot_mana"))
                return new LiquidColors(new Color(0.18f, 0.62f, 1.00f, 1f), new Color(0.58f, 0.90f, 1.00f, 1f));

            // Elixir CT (ciano elétrico + relâmpago dourado)
            if (id == "pot_ct")
                return new LiquidColors(new Color(0.20f, 0.92f, 1.00f, 1f), new Color(1.00f, 0.90f, 0.44f, 1f));

            // Fúria Física (laranja fogo solar + ouro incandescente)
            if (id.StartsWith("pot_fury"))
                return new LiquidColors(new Color(1.00f, 0.42f, 0.12f, 1f), new Color(1.00f, 0.82f, 0.28f, 1f));

            // Foco Arcano / Supernova Mental (violeta arcano + magenta estelar)
            if (id.StartsWith("pot_arcane"))
                return new LiquidColors(new Color(0.64f, 0.30f, 1.00f, 1f), new Color(0.90f, 0.58f, 1.00f, 1f));

            // Pele de Titânio / Aegis Duplo (azul aço titânio + prata neon)
            if (id.StartsWith("pot_iron") || id.StartsWith("pot_aegis"))
                return new LiquidColors(new Color(0.36f, 0.78f, 0.98f, 1f), new Color(0.84f, 0.95f, 1.00f, 1f));

            // Espelho de Fase (prisma ciano-lilás)
            if (id == "pot_reflect_veil")
                return new LiquidColors(new Color(0.42f, 0.90f, 1.00f, 1f), new Color(0.80f, 0.60f, 1.00f, 1f));

            // Reflexos Quânticos / Haste (menta quântica + verde elétrico)
            if (id.StartsWith("pot_haste"))
                return new LiquidColors(new Color(0.20f, 0.98f, 0.72f, 1f), new Color(0.68f, 1.00f, 0.88f, 1f));

            // Olho de Águia / Crítico (âmbar solar + dourado brilhante)
            if (id.StartsWith("pot_crit"))
                return new LiquidColors(new Color(1.00f, 0.76f, 0.16f, 1f), new Color(1.00f, 0.94f, 0.62f, 1f));

            // Soro Bio-Regenerativo (esmeralda viva + jade luminoso)
            if (id == "pot_vital_regen")
                return new LiquidColors(new Color(0.18f, 0.92f, 0.44f, 1f), new Color(0.66f, 1.00f, 0.80f, 1f));

            // Panacéia Estelar (pérola luz estelar + ouro celestial)
            if (id == "pot_panacea")
                return new LiquidColors(new Color(0.84f, 0.97f, 1.00f, 1f), new Color(1.00f, 0.94f, 0.70f, 1f));

            // Soro Fênix (carmesim fênix + ouro ardente)
            if (id == "pot_phoenix_serum")
                return new LiquidColors(new Color(1.00f, 0.30f, 0.18f, 1f), new Color(1.00f, 0.84f, 0.34f, 1f));

            // Tônico Neural XP (ouro real + luz estelar)
            if (id == "pot_xp_boost")
                return new LiquidColors(new Color(1.00f, 0.68f, 0.14f, 1f), new Color(1.00f, 0.90f, 0.52f, 1f));

            // Ressonância de Cristal (turquesa cristal + azul éter)
            if (id == "pot_crystal_luck")
                return new LiquidColors(new Color(0.16f, 0.92f, 0.86f, 1f), new Color(0.68f, 1.00f, 0.98f, 1f));

            // Elixir Supremo da Borboleta de ANU (púrpura cósmica + ouro divino)
            if (id == "pot_supreme_anu")
                return new LiquidColors(new Color(0.72f, 0.42f, 1.00f, 1f), new Color(1.00f, 0.86f, 0.36f, 1f));

            // Comidas de Buff (âmbar quente aconchegante)
            if (id.StartsWith("food_"))
                return new LiquidColors(new Color(1.00f, 0.70f, 0.28f, 1f), new Color(1.00f, 0.90f, 0.62f, 1f));

            // Fallback por categoria de buff, se existir
            var pot = PotionBuffSystem.Get(itemId);
            if (pot != null)
            {
                return pot.Category switch
                {
                    PotionBuffCategory.OffensivePhysical => new LiquidColors(new Color(1.00f, 0.42f, 0.12f, 1f), new Color(1.00f, 0.82f, 0.28f, 1f)),
                    PotionBuffCategory.OffensiveMagical  => new LiquidColors(new Color(0.64f, 0.30f, 1.00f, 1f), new Color(0.90f, 0.58f, 1.00f, 1f)),
                    PotionBuffCategory.DefensiveGuard    => new LiquidColors(new Color(0.36f, 0.78f, 0.98f, 1f), new Color(0.84f, 0.95f, 1.00f, 1f)),
                    PotionBuffCategory.AgilityHaste      => new LiquidColors(new Color(0.20f, 0.98f, 0.72f, 1f), new Color(0.68f, 1.00f, 0.88f, 1f)),
                    PotionBuffCategory.PrecisionCritical => new LiquidColors(new Color(1.00f, 0.76f, 0.16f, 1f), new Color(1.00f, 0.94f, 0.62f, 1f)),
                    PotionBuffCategory.VitalityRegen     => new LiquidColors(new Color(0.18f, 0.92f, 0.44f, 1f), new Color(0.66f, 1.00f, 0.80f, 1f)),
                    PotionBuffCategory.ManaRegen         => new LiquidColors(new Color(0.18f, 0.62f, 1.00f, 1f), new Color(0.58f, 0.90f, 1.00f, 1f)),
                    PotionBuffCategory.StatusImmunity    => new LiquidColors(new Color(0.84f, 0.97f, 1.00f, 1f), new Color(1.00f, 0.94f, 0.70f, 1f)),
                    PotionBuffCategory.ProgressionAndLoot=> new LiquidColors(new Color(1.00f, 0.68f, 0.14f, 1f), new Color(0.16f, 0.92f, 0.86f, 1f)),
                    PotionBuffCategory.CosmicElixir      => new LiquidColors(new Color(0.72f, 0.42f, 1.00f, 1f), new Color(1.00f, 0.86f, 0.36f, 1f)),
                    _ => new LiquidColors(new Color(0.28f, 0.88f, 1.00f, 1f), new Color(0.75f, 0.96f, 1.00f, 1f))
                };
            }

            return new LiquidColors(new Color(0.28f, 0.88f, 1.00f, 1f), new Color(0.75f, 0.96f, 1.00f, 1f));
        }

        /// <summary>
        /// Constrói a paleta harmônica contínua a partir de TODOS os buffs de poção/comida ativos
        /// (suporta 1 até ∞ efeitos simultâneos sem limite superior).
        /// </summary>
        public static void CollectActivePalette(
            CombatUnitState unit,
            IReadOnlyList<Color> instantPulseColors,
            List<Color> outPalette,
            out int activeEffectCount)
        {
            outPalette.Clear();
            activeEffectCount = 0;

            if (unit != null && unit.ActivePotionBuffs != null)
            {
                for (int i = 0; i < unit.ActivePotionBuffs.Count; i++)
                {
                    var b = unit.ActivePotionBuffs[i];
                    if (b == null || b.RemainingSeconds <= 0f) continue;
                    activeEffectCount++;
                    var c = Resolve(b.PotionId);
                    outPalette.Add(c.Primary);
                    if (unit.ActivePotionBuffs.Count == 1)
                        outPalette.Add(c.Secondary);
                }
            }

            if (unit != null && unit.ActiveFoodBuffs != null)
            {
                for (int i = 0; i < unit.ActiveFoodBuffs.Count; i++)
                {
                    var f = unit.ActiveFoodBuffs[i];
                    if (f == null || (f.RemainingCombats <= 0 && f.RemainingDays <= 0)) continue;
                    activeEffectCount++;
                    var c = Resolve(f.FoodId);
                    outPalette.Add(c.Primary);
                }
            }

            if (instantPulseColors != null)
            {
                for (int i = 0; i < instantPulseColors.Count; i++)
                {
                    activeEffectCount++;
                    outPalette.Add(instantPulseColors[i]);
                }
            }

            // Se só há 1 cor na paleta, adiciona uma variação luminosa para que o fluxo respire com profundidade.
            if (outPalette.Count == 1)
            {
                Color c = outPalette[0];
                outPalette.Add(Color.Lerp(c, Color.white, 0.42f));
            }
        }

        /// <summary>
        /// Amostra suavemente a cor em uma fase circular [0..1) através de todas as N cores ativas,
        /// usando interpolação cosseno suave para que infinitas auras fluam como UMA única onda cromática.
        /// </summary>
        public static Color SampleHarmonicColor(IReadOnlyList<Color> palette, float phase01)
        {
            if (palette == null || palette.Count == 0) return Color.clear;
            if (palette.Count == 1) return palette[0];

            float wrapped = phase01 - Mathf.Floor(phase01);
            float scaled = wrapped * palette.Count;
            int idxA = Mathf.FloorToInt(scaled) % palette.Count;
            int idxB = (idxA + 1) % palette.Count;
            float frac = scaled - Mathf.Floor(scaled);
            // Smoothstep / cosseno suave elimina qualquer "corte duro" entre cores
            float smooth = 0.5f - 0.5f * Mathf.Cos(frac * Mathf.PI);
            return Color.Lerp(palette[idxA], palette[idxB], smooth);
        }

        /// <summary>
        /// Taxa de emissão normalizada logaritmicamente: mais auras enriquecem suavemente o brilho,
        /// mas NUNCA viram um clarão branco cego nem derrubam FPS mesmo com 20+ poções ativas.
        /// </summary>
        public static float ComputeNormalizedMoteRate(int activeEffectCount)
        {
            if (activeEffectCount <= 0) return 0f;
            float t = Mathf.Log(1f + activeEffectCount) / Mathf.Log(1f + 12f);
            return Mathf.Lerp(15f, 36f, Mathf.Clamp01(t));
        }

        /// <summary>Intensidade normalizada da luz da aura: sempre limpa e harmônica para 1..∞ efeitos.</summary>
        public static float ComputeNormalizedLightIntensity(int activeEffectCount, float time, float rainFlash01)
        {
            if (activeEffectCount <= 0 && rainFlash01 <= 0.001f) return 0f;
            float baseLevel = activeEffectCount <= 0
                ? 0f
                : Mathf.Lerp(1.15f, 1.72f, Mathf.Clamp01(Mathf.Log(1f + activeEffectCount) / Mathf.Log(1f + 10f)));
            float breath = 0.88f + 0.12f * Mathf.Sin(time * 2.1f);
            return baseLevel * breath + rainFlash01 * 2.4f;
        }
    }

    /// <summary>
    /// Controlador 3D AAA de Efeito de Poções no Personagem:
    /// 1) Ao beber qualquer poção: dispara uma CHUVA DE PARTÍCULAS LÍQUIDAS na cor da poção caindo
    ///    sobre o herói + névoa de brilhos ascendentes + onda de absorção no chão + SFX.
    /// 2) Enquanto houver 1..∞ efeitos de poção ativos: mantém UMA ÚNICA AURA HARMÔNICA UNIFICADA
    ///    (anel de chão cromático + 3 filamentos helicoidais entrelaçados + motes ascendentes + luz suave)
    ///    onde todas as cores das poções ativas fluem juntas sem sobreposição, z-fighting ou conflito visual.
    /// </summary>
    public sealed class PotionLiquidAuraController : MonoBehaviour
    {
        public const float InstantPotionAfterglowSeconds = 4.5f;
        /// <summary>Opacidade translúcida (25%) da aura persistente de poções ao redor do personagem.</summary>
        public const float PersistentBuffOpacityMultiplier = 0.25f;
        private const int RingSegments = 48;
        private const int RibbonCount = 3;
        private const int RibbonVerticalSegments = 20;

        private sealed class InstantAfterglow
        {
            public Color Color;
            public float RemainingSeconds;
        }

        private static PotionLiquidAuraController _activeInstance;
        private static int _lastSfxFrame = -1;
        private static Texture2D _dropletTex;
        private static Texture2D _softOrbTex;
        private static Material _sharedParticleMat;
        private static Material _sharedDropletMat;
        private static Material _sharedMeshAdditiveMat;

        private Transform _heroTarget;
        private Func<CombatUnitState> _heroProvider;
        private readonly List<InstantAfterglow> _instantAfterglows = new List<InstantAfterglow>(6);
        private readonly List<Color> _instantColorsScratch = new List<Color>(6);
        private readonly List<Color> _activePalette = new List<Color>(24);

        // Chuva de partículas ao beber poção
        private ParticleSystem _rainDrops;
        private ParticleSystem _rainSparkles;

        // Onda de absorção no chão ao beber poção
        private MeshFilter _rippleFilter;
        private MeshRenderer _rippleRenderer;
        private Mesh _rippleMesh;
        private Color[] _rippleColors;
        private Color _rippleTint;
        private float _rippleElapsed = -1f;
        private const float RippleDuration = 0.85f;

        // Aura unificada infinita (1 anel de chão + 1 malha de 3 filamentos helicoidais + 1 emissor de motes + 1 luz suave)
        private MeshFilter _haloFilter;
        private MeshRenderer _haloRenderer;
        private Mesh _haloMesh;
        private Vector3[] _haloVerts;
        private Color[] _haloColors;

        private MeshFilter _ribbonFilter;
        private MeshRenderer _ribbonRenderer;
        private Mesh _ribbonMesh;
        private Vector3[] _ribbonVerts;
        private Color[] _ribbonColors;

        private ParticleSystem _auraMotes;
        private Light _auraLight;

        private float _time;
        private float _masterAlpha;
        private float _rainFlash01;
        private float _moteEmitAccumulator;
        private int _moteColorCursor;
        private Color _rainPrimary = new Color(0.30f, 0.90f, 1f, 1f);
        private bool _built;

        public int ActiveEffectCount { get; private set; }
        public int ActivePaletteColorCount => _activePalette.Count;
        public float MasterAuraAlpha => _masterAlpha;
        public bool IsRainActive => _rainFlash01 > 0.01f || (_rippleElapsed >= 0f && _rippleElapsed < RippleDuration);

        /// <summary>
        /// Vincula (ou atualiza) a aura unificada ao herói vivo da cena atual.
        /// </summary>
        public static PotionLiquidAuraController BindHero(Transform heroTransform, Func<CombatUnitState> heroProvider)
        {
            if (heroTransform == null) return _activeInstance;

            if (_activeInstance == null)
            {
                var go = new GameObject("PD_HeroPotionLiquidAura");
                _activeInstance = go.AddComponent<PotionLiquidAuraController>();
            }

            _activeInstance._heroTarget = heroTransform;
            _activeInstance._heroProvider = heroProvider;
            _activeInstance.EnsureBuilt();
            _activeInstance.transform.position = heroTransform.position;
            _activeInstance.transform.rotation = Quaternion.identity;
            return _activeInstance;
        }

        /// <summary>Dispara a chuva líquida de partículas na cor da poção e sincroniza a aura no herói ativo.</summary>
        public static void TriggerDrinkEffect(CombatUnitState unit, string itemId, bool playDrinkSfx = true)
        {
            if (playDrinkSfx) PlayPotionDrinkSfxOncePerFrame();
            if (_activeInstance == null) return;

            var boundHero = _activeInstance._heroProvider != null ? _activeInstance._heroProvider() : null;
            if (unit != null && boundHero != null && !string.IsNullOrEmpty(unit.UnitId) &&
                !string.Equals(unit.UnitId, boundHero.UnitId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _activeInstance.PlayPotionLiquidRain(itemId);
        }

        public static void PlayPotionDrinkSfxOncePerFrame()
        {
            if (_lastSfxFrame == Time.frameCount) return;
            _lastSfxFrame = Time.frameCount;
            if (Application.isPlaying)
                GameAudioManager.EnsureGlobal()?.PlaySfx(GameSfxKind.PotionDrink, 0.92f);
        }

        private void OnEnable()
        {
            PotionBuffSystem.PotionDrunk -= HandlePotionDrunk;
            PotionBuffSystem.PotionDrunk += HandlePotionDrunk;
            ConsumableAndFoodRules.MedicalItemUsed -= HandleMedicalItemUsed;
            ConsumableAndFoodRules.MedicalItemUsed += HandleMedicalItemUsed;
            ConsumableAndFoodRules.FoodEaten -= HandleFoodEaten;
            ConsumableAndFoodRules.FoodEaten += HandleFoodEaten;
        }

        private void OnDisable()
        {
            PotionBuffSystem.PotionDrunk -= HandlePotionDrunk;
            ConsumableAndFoodRules.MedicalItemUsed -= HandleMedicalItemUsed;
            ConsumableAndFoodRules.FoodEaten -= HandleFoodEaten;
        }

        private void OnDestroy()
        {
            if (_activeInstance == this) _activeInstance = null;
            if (_haloMesh != null) Destroy(_haloMesh);
            if (_ribbonMesh != null) Destroy(_ribbonMesh);
            if (_rippleMesh != null) Destroy(_rippleMesh);
        }

        private void HandlePotionDrunk(CombatUnitState unit, string itemId, string displayName)
        {
            TriggerDrinkEffect(unit, itemId, playDrinkSfx: true);
        }

        private void HandleMedicalItemUsed(CombatUnitState unit, string itemId, string displayName)
        {
            TriggerDrinkEffect(unit, itemId, playDrinkSfx: true);
        }

        private void HandleFoodEaten(CombatUnitState unit, string itemId, string displayName)
        {
            TriggerDrinkEffect(unit, itemId, playDrinkSfx: true);
        }

        /// <summary>
        /// Dispara imediatamente a chuva de partículas líquidas da cor da poção caindo sobre o herói,
        /// brilho ascendente e onda de absorção no chão.
        /// </summary>
        public void PlayPotionLiquidRain(string itemId)
        {
            EnsureBuilt();
            var liquid = PotionLiquidPalette.Resolve(itemId);
            _rainPrimary = liquid.Primary;
            _rainFlash01 = 1f;
            _rippleTint = liquid.Primary;
            _rippleElapsed = 0f;

            // Poções instantâneas (ex: Mana/CT) recebem brilho residual suave de 4,5s na aura unificada
            bool hasTimedBuff = PotionBuffSystem.IsBuffPotion(itemId) || CombatEarlyGameBalanceSystem.GetHealingPotionSpec(itemId) != null;
            if (!hasTimedBuff)
            {
                _instantAfterglows.Add(new InstantAfterglow
                {
                    Color = liquid.Primary,
                    RemainingSeconds = InstantPotionAfterglowSeconds
                });
                if (_instantAfterglows.Count > 12)
                    _instantAfterglows.RemoveAt(0);
            }

            // 1. Chuva de gotículas luminosas caindo de cima da cabeça até o chão
            if (_rainDrops != null)
            {
                var emit = new ParticleSystem.EmitParams();
                for (int i = 0; i < 58; i++)
                {
                    float angle = (i / 58f) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.22f, 0.22f);
                    float radius = Mathf.Sqrt(UnityEngine.Random.Range(0.06f, 1.0f)) * 0.78f;
                    float y = UnityEngine.Random.Range(1.85f, 2.85f);
                    emit.position = new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
                    emit.velocity = new Vector3(
                        -Mathf.Sin(angle) * UnityEngine.Random.Range(0.08f, 0.28f),
                        -UnityEngine.Random.Range(2.45f, 3.85f),
                        Mathf.Cos(angle) * UnityEngine.Random.Range(0.08f, 0.28f));
                    emit.startLifetime = UnityEngine.Random.Range(0.55f, 0.92f);
                    emit.startSize = UnityEngine.Random.Range(0.11f, 0.20f);
                    Color c = Color.Lerp(liquid.Primary, liquid.Secondary, UnityEngine.Random.Range(0f, 1f));
                    c.a = UnityEngine.Random.Range(0.82f, 1.00f);
                    emit.startColor = c;
                    _rainDrops.Emit(emit, 1);
                }
            }

            // 2. Cintilações / gotas pulverizadas subindo ao redor do corpo
            if (_rainSparkles != null)
            {
                var emit = new ParticleSystem.EmitParams();
                for (int i = 0; i < 34; i++)
                {
                    float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    float radius = UnityEngine.Random.Range(0.28f, 0.82f);
                    float y = UnityEngine.Random.Range(0.15f, 1.45f);
                    emit.position = new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
                    emit.velocity = new Vector3(
                        Mathf.Cos(angle) * UnityEngine.Random.Range(0.12f, 0.42f),
                        UnityEngine.Random.Range(0.65f, 1.55f),
                        Mathf.Sin(angle) * UnityEngine.Random.Range(0.12f, 0.42f));
                    emit.startLifetime = UnityEngine.Random.Range(0.65f, 1.25f);
                    emit.startSize = UnityEngine.Random.Range(0.09f, 0.19f);
                    Color c = Color.Lerp(liquid.Secondary, Color.white, UnityEngine.Random.Range(0.10f, 0.45f));
                    c.a = 0.95f;
                    emit.startColor = c;
                    _rainSparkles.Emit(emit, 1);
                }
            }
        }

        private void LateUpdate()
        {
            Step(Time.deltaTime);
        }

        /// <summary>Avança toda a aura unificada, chuva e luz (também chamável em testes EditMode).</summary>
        public void Step(float dt)
        {
            if (!_built) EnsureBuilt();
            if (dt < 0f) dt = 0f;
            _time += dt;

            // Segue o herói mantendo-se sempre vertical no mundo (chuva cai reta, aura não entorta ao correr)
            if (_heroTarget != null)
            {
                transform.position = _heroTarget.position;
                transform.rotation = Quaternion.identity;
            }

            // Atualiza afterglows instantâneos
            _instantColorsScratch.Clear();
            for (int i = _instantAfterglows.Count - 1; i >= 0; i--)
            {
                _instantAfterglows[i].RemainingSeconds -= dt;
                if (_instantAfterglows[i].RemainingSeconds <= 0f)
                    _instantAfterglows.RemoveAt(i);
                else
                    _instantColorsScratch.Add(_instantAfterglows[i].Color);
            }

            // Monta paleta harmônica com TODOS os efeitos ativos (1..∞)
            var unit = _heroProvider != null ? _heroProvider() : null;
            PotionLiquidPalette.CollectActivePalette(unit, _instantColorsScratch, _activePalette, out int count);
            ActiveEffectCount = count;

            float targetAlpha = count > 0 ? 1f : 0f;
            float fadeRate = targetAlpha > _masterAlpha ? 3.2f : 1.8f;
            _masterAlpha = Mathf.MoveTowards(_masterAlpha, targetAlpha, dt * fadeRate);

            if (_rainFlash01 > 0f)
                _rainFlash01 = Mathf.Max(0f, _rainFlash01 - dt / 0.95f);

            UpdateRipple(dt);
            UpdateHaloRing();
            UpdateFlowRibbons();
            UpdateAuraMotes(dt);
            UpdateAuraLight();
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            EnsureSharedMaterials();

            // 1. Partículas da Chuva de Gotas Líquidas
            var dropsGo = new GameObject("PotionLiquidRainDrops");
            dropsGo.transform.SetParent(transform, false);
            _rainDrops = dropsGo.AddComponent<ParticleSystem>();
            ConfigureRainDrops(_rainDrops);

            // 2. Partículas de Brilho/Spray ao beber
            var sparkGo = new GameObject("PotionLiquidRainSparkles");
            sparkGo.transform.SetParent(transform, false);
            _rainSparkles = sparkGo.AddComponent<ParticleSystem>();
            ConfigureRainSparkles(_rainSparkles);

            // 3. Partículas contínuas da Aura Unificada
            var motesGo = new GameObject("UnifiedAuraMotes");
            motesGo.transform.SetParent(transform, false);
            _auraMotes = motesGo.AddComponent<ParticleSystem>();
            ConfigureAuraMotes(_auraMotes);

            // 4. Anel de chão da Aura Unificada (malha procedural com gradiente cromático contínuo 360°)
            BuildHaloRingMesh();

            // 5. Filamentos helicoidais ascendentes (1 única malha com 3 fluxos entrelaçados)
            BuildFlowRibbonsMesh();

            // 6. Onda expansiva de absorção no chão
            BuildRippleMesh();

            // 7. Luz pontual suave sem sombra
            var lightGo = new GameObject("UnifiedAuraLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            _auraLight = lightGo.AddComponent<Light>();
            _auraLight.type = LightType.Point;
            _auraLight.range = 3.4f;
            _auraLight.intensity = 0f;
            _auraLight.shadows = LightShadows.None;
            _auraLight.renderMode = LightRenderMode.Auto;
            _auraLight.enabled = false;

            _built = true;
        }

        private void ConfigureRainDrops(ParticleSystem ps)
        {
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 160;
            main.gravityModifier = 0.25f;

            var em = ps.emission;
            em.enabled = false;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.14f), new GradientAlphaKey(0.9f, 0.72f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.velocityScale = 0.16f;
            rend.lengthScale = 1.65f;
            rend.sharedMaterial = _sharedDropletMat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }

        private void ConfigureRainSparkles(ParticleSystem ps)
        {
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 120;

            var em = ps.emission;
            em.enabled = false;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.35f), new Keyframe(0.35f, 1.0f), new Keyframe(1f, 0.0f)));

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.sharedMaterial = _sharedParticleMat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }

        private void ConfigureAuraMotes(ParticleSystem ps)
        {
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 96;

            var em = ps.emission;
            em.enabled = false;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.orbitalY = new ParticleSystem.MinMaxCurve(1.45f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.92f, 0.22f), new GradientAlphaKey(0.70f, 0.72f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.25f), new Keyframe(0.30f, 1.0f), new Keyframe(1f, 0.10f)));

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.sharedMaterial = _sharedParticleMat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }

        private void BuildHaloRingMesh()
        {
            var go = new GameObject("UnifiedAuraGroundHalo");
            go.transform.SetParent(transform, false);
            _haloFilter = go.AddComponent<MeshFilter>();
            _haloRenderer = go.AddComponent<MeshRenderer>();
            _haloRenderer.sharedMaterial = _sharedMeshAdditiveMat;
            _haloRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _haloRenderer.receiveShadows = false;

            // 3 anéis concêntricos (interno transparente -> núcleo brilhante -> externo transparente) = zero borda dura!
            int vertsPerSlice = 3;
            int vertCount = (RingSegments + 1) * vertsPerSlice;
            _haloVerts = new Vector3[vertCount];
            _haloColors = new Color[vertCount];
            var uvs = new Vector2[vertCount];
            var tris = new int[RingSegments * 12];

            float[] radii = { 0.36f, 0.66f, 1.04f };
            for (int i = 0; i <= RingSegments; i++)
            {
                float u = i / (float)RingSegments;
                float ang = u * Mathf.PI * 2f;
                float cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                for (int r = 0; r < 3; r++)
                {
                    int idx = i * vertsPerSlice + r;
                    _haloVerts[idx] = new Vector3(cs * radii[r], 0.055f, sn * radii[r]);
                    uvs[idx] = new Vector2(u, r * 0.5f);
                    _haloColors[idx] = Color.clear;
                }
            }

            int ti = 0;
            for (int i = 0; i < RingSegments; i++)
            {
                int a = i * vertsPerSlice;
                int b = (i + 1) * vertsPerSlice;
                // Banda interna (0..1)
                tris[ti++] = a + 0; tris[ti++] = b + 1; tris[ti++] = b + 0;
                tris[ti++] = a + 0; tris[ti++] = a + 1; tris[ti++] = b + 1;
                // Banda externa (1..2)
                tris[ti++] = a + 1; tris[ti++] = b + 2; tris[ti++] = b + 1;
                tris[ti++] = a + 1; tris[ti++] = a + 2; tris[ti++] = b + 2;
            }

            _haloMesh = new Mesh { name = "PD_UnifiedPotionHaloMesh" };
            _haloMesh.vertices = _haloVerts;
            _haloMesh.uv = uvs;
            _haloMesh.colors = _haloColors;
            _haloMesh.triangles = tris;
            _haloMesh.bounds = new Bounds(new Vector3(0f, 0.1f, 0f), new Vector3(2.4f, 0.4f, 2.4f));
            _haloFilter.sharedMesh = _haloMesh;
            _haloRenderer.enabled = false;
        }

        private void BuildFlowRibbonsMesh()
        {
            var go = new GameObject("UnifiedAuraFlowRibbons");
            go.transform.SetParent(transform, false);
            _ribbonFilter = go.AddComponent<MeshFilter>();
            _ribbonRenderer = go.AddComponent<MeshRenderer>();
            _ribbonRenderer.sharedMaterial = _sharedMeshAdditiveMat;
            _ribbonRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _ribbonRenderer.receiveShadows = false;

            int vertsPerRibbon = (RibbonVerticalSegments + 1) * 2;
            int totalVerts = RibbonCount * vertsPerRibbon;
            _ribbonVerts = new Vector3[totalVerts];
            _ribbonColors = new Color[totalVerts];
            var uvs = new Vector2[totalVerts];
            var tris = new int[RibbonCount * RibbonVerticalSegments * 6];

            int ti = 0;
            for (int r = 0; r < RibbonCount; r++)
            {
                int vBase = r * vertsPerRibbon;
                for (int s = 0; s <= RibbonVerticalSegments; s++)
                {
                    float v = s / (float)RibbonVerticalSegments;
                    uvs[vBase + s * 2 + 0] = new Vector2(0f, v);
                    uvs[vBase + s * 2 + 1] = new Vector2(1f, v);
                    _ribbonColors[vBase + s * 2 + 0] = Color.clear;
                    _ribbonColors[vBase + s * 2 + 1] = Color.clear;
                }
                for (int s = 0; s < RibbonVerticalSegments; s++)
                {
                    int i0 = vBase + s * 2;
                    int i1 = i0 + 2;
                    tris[ti++] = i0; tris[ti++] = i1 + 1; tris[ti++] = i1;
                    tris[ti++] = i0; tris[ti++] = i0 + 1; tris[ti++] = i1 + 1;
                }
            }

            _ribbonMesh = new Mesh { name = "PD_UnifiedPotionRibbonsMesh" };
            _ribbonMesh.vertices = _ribbonVerts;
            _ribbonMesh.uv = uvs;
            _ribbonMesh.colors = _ribbonColors;
            _ribbonMesh.triangles = tris;
            _ribbonMesh.bounds = new Bounds(new Vector3(0f, 1.0f, 0f), new Vector3(2.2f, 2.4f, 2.2f));
            _ribbonFilter.sharedMesh = _ribbonMesh;
            _ribbonRenderer.enabled = false;
        }

        private void BuildRippleMesh()
        {
            var go = new GameObject("PotionAbsorptionRipple");
            go.transform.SetParent(transform, false);
            _rippleFilter = go.AddComponent<MeshFilter>();
            _rippleRenderer = go.AddComponent<MeshRenderer>();
            _rippleRenderer.sharedMaterial = _sharedMeshAdditiveMat;
            _rippleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _rippleRenderer.receiveShadows = false;

            int vertCount = (RingSegments + 1) * 3;
            var verts = new Vector3[vertCount];
            _rippleColors = new Color[vertCount];
            var tris = new int[RingSegments * 12];
            float[] radii = { 0.72f, 0.90f, 1.00f };
            for (int i = 0; i <= RingSegments; i++)
            {
                float ang = (i / (float)RingSegments) * Mathf.PI * 2f;
                float cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                for (int r = 0; r < 3; r++)
                    verts[i * 3 + r] = new Vector3(cs * radii[r], 0.07f, sn * radii[r]);
            }
            int ti = 0;
            for (int i = 0; i < RingSegments; i++)
            {
                int a = i * 3, b = (i + 1) * 3;
                tris[ti++] = a + 0; tris[ti++] = b + 1; tris[ti++] = b + 0;
                tris[ti++] = a + 0; tris[ti++] = a + 1; tris[ti++] = b + 1;
                tris[ti++] = a + 1; tris[ti++] = b + 2; tris[ti++] = b + 1;
                tris[ti++] = a + 1; tris[ti++] = a + 2; tris[ti++] = b + 2;
            }
            _rippleMesh = new Mesh { name = "PD_PotionRippleMesh" };
            _rippleMesh.vertices = verts;
            _rippleMesh.colors = _rippleColors;
            _rippleMesh.triangles = tris;
            _rippleFilter.sharedMesh = _rippleMesh;
            _rippleRenderer.enabled = false;
        }

        private void UpdateRipple(float dt)
        {
            if (_rippleRenderer == null || _rippleMesh == null) return;
            if (_rippleElapsed < 0f)
            {
                _rippleRenderer.enabled = false;
                return;
            }

            _rippleElapsed += dt;
            if (_rippleElapsed >= RippleDuration)
            {
                _rippleElapsed = -1f;
                _rippleRenderer.enabled = false;
                return;
            }

            float u = _rippleElapsed / RippleDuration;
            float easeOut = 1f - (1f - u) * (1f - u);
            float scale = Mathf.Lerp(0.32f, 1.48f, easeOut);
            float alpha = Mathf.Sin(u * Mathf.PI) * 0.78f;

            _rippleRenderer.enabled = true;
            _rippleRenderer.transform.localScale = new Vector3(scale, 1f, scale);

            Color core = new Color(_rippleTint.r, _rippleTint.g, _rippleTint.b, alpha);
            Color edge = new Color(_rippleTint.r, _rippleTint.g, _rippleTint.b, 0f);
            for (int i = 0; i <= RingSegments; i++)
            {
                int idx = i * 3;
                _rippleColors[idx + 0] = edge;
                _rippleColors[idx + 1] = core;
                _rippleColors[idx + 2] = edge;
            }
            _rippleMesh.colors = _rippleColors;
        }

        private void UpdateHaloRing()
        {
            if (_haloRenderer == null || _haloMesh == null) return;
            bool visible = _masterAlpha > 0.01f && _activePalette.Count > 0;
            _haloRenderer.enabled = visible;
            if (!visible) return;

            float pulse = 0.88f + 0.12f * Mathf.Sin(_time * 2.4f);
            float coreAlpha = 0.44f * PersistentBuffOpacityMultiplier * _masterAlpha * pulse;
            float phaseShift = _time * 0.24f;

            for (int i = 0; i <= RingSegments; i++)
            {
                float frac = i / (float)RingSegments;
                Color c = PotionLiquidPalette.SampleHarmonicColor(_activePalette, frac - phaseShift);
                float shimmer = 0.86f + 0.14f * Mathf.Sin(frac * Mathf.PI * 6f - _time * 3.1f);
                int idx = i * 3;
                _haloColors[idx + 0] = new Color(c.r, c.g, c.b, 0f);
                _haloColors[idx + 1] = new Color(c.r, c.g, c.b, coreAlpha * shimmer);
                _haloColors[idx + 2] = new Color(c.r, c.g, c.b, 0f);
            }
            _haloMesh.colors = _haloColors;
        }

        private void UpdateFlowRibbons()
        {
            if (_ribbonRenderer == null || _ribbonMesh == null) return;
            bool visible = _masterAlpha > 0.01f && _activePalette.Count > 0;
            _ribbonRenderer.enabled = visible;
            if (!visible) return;

            int vertsPerRibbon = (RibbonVerticalSegments + 1) * 2;
            float baseTwist = Mathf.PI * 1.85f;
            float spin = _time * 1.15f;

            for (int r = 0; r < RibbonCount; r++)
            {
                float strandFrac = r / (float)RibbonCount;
                float strandAngleOffset = strandFrac * Mathf.PI * 2f;
                int vBase = r * vertsPerRibbon;

                for (int s = 0; s <= RibbonVerticalSegments; s++)
                {
                    float v = s / (float)RibbonVerticalSegments;
                    float y = Mathf.Lerp(0.10f, 1.72f, v);
                    // Forma elegante de casulo fluido (mais largo na cintura, estreitando suavemente nos extremos)
                    float envelope = Mathf.Sin(v * Mathf.PI);
                    float radius = Mathf.Lerp(0.56f, 0.74f, envelope) + 0.04f * Mathf.Sin(_time * 2.0f + v * 5.0f + strandAngleOffset);
                    float ang = strandAngleOffset + v * baseTwist + spin;
                    float cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);

                    // Largura suave da faixa de energia que se afina nas pontas
                    float halfHeight = Mathf.Lerp(0.025f, 0.085f, envelope);
                    Vector3 center = new Vector3(cs * radius, y, sn * radius);
                    Vector3 up = new Vector3(0f, halfHeight, 0f);

                    int i0 = vBase + s * 2;
                    _ribbonVerts[i0 + 0] = center - up;
                    _ribbonVerts[i0 + 1] = center + up;

                    // Cor harmônica contínua acompanhando a altura e o tempo — todas as poções fluem como 1 só rio de luz!
                    Color c = PotionLiquidPalette.SampleHarmonicColor(_activePalette, strandFrac + v * 0.42f - _time * 0.30f);
                    float alpha = envelope * envelope * 0.34f * PersistentBuffOpacityMultiplier * _masterAlpha;
                    Color vc = new Color(c.r, c.g, c.b, alpha);
                    _ribbonColors[i0 + 0] = vc;
                    _ribbonColors[i0 + 1] = vc;
                }
            }

            _ribbonMesh.vertices = _ribbonVerts;
            _ribbonMesh.colors = _ribbonColors;
        }

        private void UpdateAuraMotes(float dt)
        {
            if (_auraMotes == null || _masterAlpha <= 0.01f || _activePalette.Count == 0) return;

            float rate = PotionLiquidPalette.ComputeNormalizedMoteRate(ActiveEffectCount) * _masterAlpha;
            _moteEmitAccumulator += rate * dt;
            int toEmit = Mathf.Min(6, Mathf.FloorToInt(_moteEmitAccumulator));
            if (toEmit <= 0) return;
            _moteEmitAccumulator -= toEmit;

            var emit = new ParticleSystem.EmitParams();
            for (int i = 0; i < toEmit; i++)
            {
                float phase = ((_moteColorCursor++) % 64) / 64f + _time * 0.17f;
                Color c = PotionLiquidPalette.SampleHarmonicColor(_activePalette, phase);
                c = Color.Lerp(c, Color.white, 0.18f);
                c.a = 0.88f * PersistentBuffOpacityMultiplier * _masterAlpha;

                float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float radius = UnityEngine.Random.Range(0.42f, 0.78f);
                emit.position = new Vector3(Mathf.Cos(angle) * radius, UnityEngine.Random.Range(0.08f, 0.65f), Mathf.Sin(angle) * radius);
                emit.velocity = new Vector3(0f, UnityEngine.Random.Range(0.55f, 1.10f), 0f);
                emit.startLifetime = UnityEngine.Random.Range(1.15f, 1.85f);
                emit.startSize = UnityEngine.Random.Range(0.065f, 0.14f);
                emit.startColor = c;
                _auraMotes.Emit(emit, 1);
            }
        }

        private void UpdateAuraLight()
        {
            if (_auraLight == null) return;
            float intensity = PotionLiquidPalette.ComputeNormalizedLightIntensity(ActiveEffectCount, _time, _rainFlash01);
            intensity *= Mathf.Lerp(0.35f, 1f, _rainFlash01);
            bool on = intensity > 0.02f;
            _auraLight.enabled = on;
            if (!on) return;

            Color c = _activePalette.Count > 0
                ? PotionLiquidPalette.SampleHarmonicColor(_activePalette, _time * 0.22f)
                : _rainPrimary;
            if (_rainFlash01 > 0.05f)
                c = Color.Lerp(c, _rainPrimary, _rainFlash01 * 0.75f);

            _auraLight.color = c;
            _auraLight.intensity = intensity;
        }

        private static void EnsureSharedMaterials()
        {
            if (_softOrbTex == null) _softOrbTex = CreateSoftOrbTexture(64);
            if (_dropletTex == null) _dropletTex = CreateDropletTexture(32, 64);

            Shader particleShader =
                Shader.Find("Universal Render Pipeline/Particles/Unlit") ??
                Shader.Find("Particles/Standard Unlit") ??
                Shader.Find("Sprites/Default") ??
                Shader.Find("Unlit/Transparent");

            if (_sharedParticleMat == null && particleShader != null)
            {
                _sharedParticleMat = CreateAdditiveMaterial(particleShader, _softOrbTex, "PD_PotionAuraOrbMat");
            }
            if (_sharedDropletMat == null && particleShader != null)
            {
                _sharedDropletMat = CreateAdditiveMaterial(particleShader, _dropletTex, "PD_PotionRainDropletMat");
            }
            if (_sharedMeshAdditiveMat == null && particleShader != null)
            {
                _sharedMeshAdditiveMat = CreateAdditiveMaterial(particleShader, null, "PD_PotionAuraMeshMat");
            }
        }

        private static Material CreateAdditiveMaterial(Shader shader, Texture2D mainTex, string matName)
        {
            var m = new Material(shader) { name = matName };
            if (mainTex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", mainTex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", mainTex);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f); // Transparent
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f);     // Additive
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_BLENDMODE_ADD");
            m.renderQueue = 3100;
            return m;
        }

        private static Texture2D CreateSoftOrbTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "PD_PotionSoftOrbTex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float core = Mathf.Clamp01(1f - d);
                float a = core * core * core;
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D CreateDropletTexture(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "PD_PotionDropletTex",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h; // 0 = base (cabeça da gota), 1 = cauda superior
                // Largura maior na ponta inferior (v ~ 0.25) e afinando suavemente até a cauda (v -> 1)
                float profileWidth = v < 0.25f
                    ? Mathf.Sqrt(Mathf.Clamp01(v / 0.25f))
                    : Mathf.Pow(Mathf.Clamp01(1f - (v - 0.25f) / 0.75f), 1.4f);
                for (int x = 0; x < w; x++)
                {
                    float u = ((x + 0.5f) / w - 0.5f) * 2f;
                    float dist = profileWidth > 0.001f ? Mathf.Abs(u) / profileWidth : 2f;
                    float a = Mathf.Clamp01(1f - dist);
                    a = a * a * Mathf.Clamp01(1f - v * 0.35f);
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
