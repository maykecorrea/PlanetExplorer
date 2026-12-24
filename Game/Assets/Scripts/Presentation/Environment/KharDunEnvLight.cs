using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Luz de cenário da Fase 1 (Khar-Dûn): um único sistema de flicker/orçamento.
    /// - Fogo: flicker aprovado em feat/light-sources-pass (≈2000K, ±15%).
    /// - Tocha/lanterna de mina: flicker menor e mais rápido (modo Torch).
    /// - Cristal: pulso sincronizado com o shader PD_KharDunCrystalFaceted.
    /// - Orçamento: no máximo <see cref="MaxActiveDesktop"/> pontuais ligadas, no máximo
    ///   <see cref="KharDunLightingProfile.MaxShadowedDesktop"/> com sombra, e teto
    ///   <see cref="MaxLitAtFocus"/> (todas as ativas escalam juntas se a soma passa).
    /// Modo leve: o PerformanceProfile limita as luzes; este componente só anima.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Light))]
    public sealed class KharDunEnvLight : MonoBehaviour
    {
        public enum Mode
        {
            Steady = 0,
            Fire = 1,
            CrystalPulse = 2,
            Magma = 3,
            /// <summary>Lanterna/tocha de mina (flicker menor e mais rápido que a fogueira).</summary>
            Torch = 4,
            /// <summary>Sinalizador âmbar de emergência da nave caída (pulso rítmico de alerta).</summary>
            EmergencyBeacon = 5
        }

        /// <summary>Forward+: 20 pontuais de cenário ligadas em volta do herói (cristal/fogo agora iluminam de verdade, 06/12).</summary>
        public const int MaxActiveDesktop = 20;
        public const int MaxActiveLowSpec = 3;
        public const float BudgetIntervalSeconds = 0.3f;
        /// <summary>
        /// Teto de IRRADIÂNCIA somada (I·janela/d², como o URP) das pontuais de cenário no herói. Acima disso todas as ativas
        /// escalam juntas (fogo + cristal + lava empilhados não estouram o chão nem o bloom). Medido nas capturas de 06/12.
        /// </summary>
        public const float MaxLitAtFocus = 4.5f;
        /// <summary>Distância mínima (m) na conta de irradiância (o herói nunca fica "dentro" da lâmpada).</summary>
        public const float MinLitDistance = 1.5f;
        /// <summary>Velocidade do pulso do cristal (rad/s). Igual ao _PulseSpeed do shader PD_KharDunCrystalFaceted.</summary>
        public const float CrystalPulseSpeed = 1.1f;

        [Tooltip("Steady = fixa, Fire = fogueira/braseiro, CrystalPulse = brilho lento do cristal, Magma = lava, Torch = lanterna de mina.")]
        public Mode LightMode = Mode.Steady;
        [Tooltip("Intensidade base (o flicker oscila em volta dela). 0 = usa a intensidade atual da luz no Awake.")]
        public float BaseIntensity;
        [Tooltip("Alcance base. 0 = usa o alcance atual da luz no Awake.")]
        public float BaseRange;
        [Tooltip("Acima desta distância do foco (herói ou câmera) a luz desliga.")]
        public float CullDistance = 40f;
        [Tooltip("Prioridade no orçamento: maior ganha empate de distância (fogueira/checkpoint > cristal decorativo).")]
        public float Priority = 1f;
        [Tooltip("Pode ganhar sombra suave quando for a fonte permitida mais próxima do herói (orçamento: uma sombra por vez). false = o componente nunca mexe na sombra desta luz.")]
        public bool AllowShadows;
        [Tooltip("Distância máxima (m) do herói para esta luz ganhar sombra.")]
        public float ShadowDistance = KharDunLightingProfile.DefaultShadowDistance;

        private static readonly List<KharDunEnvLight> Registered = new List<KharDunEnvLight>(64);
        private static readonly List<KharDunEnvLight> BudgetLights = new List<KharDunEnvLight>(64);
        private static readonly List<KharDunLightingProfile.BudgetInput> BudgetInputs = new List<KharDunLightingProfile.BudgetInput>(64);
        private static bool[] _activeBuf = new bool[64];
        private static bool[] _shadowBuf = new bool[64];
        private static float _nextBudgetTime;
        private static int _budgetFrame = -1;
        private static KharDunSceneRuntimeController _runtime;

        private Light _light;
        private float _seed;
        private bool _allowedByBudget = true;
        private bool _shadowByBudget;
        private Vector3 _basePos;
        private Color _baseColor;
        private Color _emberColor;
        private static float _areaScale = 1f;
        private static float _areaScaleTarget = 1f;
        private static int _areaFrame = -1;

        /// <summary>Fase do pulso do cristal pela posição (mesma conta no shader: fmod(|x*12.9898 + z*78.233|, 97)).</summary>
        public static float CrystalPhase(Vector3 worldPos) => Mathf.Abs(worldPos.x * 12.9898f + worldPos.z * 78.233f) % 97f;

        /// <summary>Pulso 0..1 do cristal, sincronizado com o material facetado do mesmo grupo.</summary>
        public static float CrystalPulse01(float time, Vector3 pivotWorldPos) =>
            0.5f + 0.5f * Mathf.Sin(time * CrystalPulseSpeed + CrystalPhase(pivotWorldPos));

        [Tooltip("CrystalPulse: pivô do cristal que esta luz acompanha (o pulso fica em fase com o material). Vazio = a própria luz.")]
        public Transform PulseAnchor;
        [Tooltip("Fração do pulso (0 = fixa). Cristal: 0,15.")]
        public float PulseAmount = 0.15f;

        /// <summary>Fator do orçamento por área aplicado a todas as luzes de cenário ativas (1 = sem corte).</summary>
        public static float AreaBudgetScale => _areaScale;

        private void Awake()
        {
            _light = GetComponent<Light>();
            if (_light != null)
            {
                if (BaseIntensity <= 0f) BaseIntensity = _light.intensity;
                if (BaseRange <= 0f) BaseRange = _light.range;
                _baseColor = _light.color;
                _emberColor = KharDunLightingProfile.EmberTint(_baseColor);
            }
            _seed = KharDunLightingProfile.SeedFromPosition(transform.position);
            _basePos = transform.localPosition;
        }

        private void OnEnable()
        {
            if (_light == null) _light = GetComponent<Light>();
            if (!Registered.Contains(this)) Registered.Add(this);
            _nextBudgetTime = 0f;
        }

        private void OnDisable()
        {
            Registered.Remove(this);
            _nextBudgetTime = 0f;
        }

        private void LateUpdate()
        {
            if (_light == null) return;
            // Modo leve: o PerformanceProfile já limita as luzes extras; não brigar com ele.
            if (!PerformanceProfile.IsLowSpec)
            {
                RunBudgetIfDue();
                if (_light.enabled != _allowedByBudget) _light.enabled = _allowedByBudget;
                if (AllowShadows)
                {
                    var wanted = _allowedByBudget && _shadowByBudget ? LightShadows.Soft : LightShadows.None;
                    if (_light.shadows != wanted) _light.shadows = wanted;
                }
                if (!_allowedByBudget) return;
            }

            Animate(Time.time, UpdateAreaScale());
        }

        /// <summary>Flicker/pulso de um quadro (jogo e capturas em batch).</summary>
        private void Animate(float t, float area)
        {
            switch (LightMode)
            {
                case Mode.Fire:
                case Mode.Torch:
                {
                    bool torch = LightMode == Mode.Torch;
                    KharDunLightingProfile.FireFlicker(_seed, t, torch, out float im, out float rm, out float ember);
                    _light.intensity = BaseIntensity * im * area * EnchantedLookRules.EnvironmentLightScale;
                    _light.range = BaseRange * rm;
                    _light.color = Color.Lerp(_baseColor, _emberColor, ember * 0.35f);
                    // Chama "dança": desloca a luz alguns centímetros (as sombras de contato dos props mexem junto).
                    float amp = torch ? 0.05f : 0.12f;
                    float jx = (Mathf.PerlinNoise(_seed + 7.1f, t * 3.1f) - 0.5f) * amp;
                    float jz = (Mathf.PerlinNoise(_seed + 13.3f, t * 3.4f) - 0.5f) * amp;
                    transform.localPosition = _basePos + new Vector3(jx, 0f, jz);
                    break;
                }
                case Mode.Magma:
                {
                    float n = Mathf.PerlinNoise(_seed, t * 1.4f);
                    _light.intensity = BaseIntensity * (0.82f + 0.30f * n) * area * EnchantedLookRules.EnvironmentLightScale;
                    break;
                }
                case Mode.CrystalPulse:
                {
                    Vector3 pivot = PulseAnchor != null ? PulseAnchor.position : transform.position;
                    float k = Mathf.Clamp01(PulseAmount);
                    _light.intensity = BaseIntensity * (1f - k + k * CrystalPulse01(t, pivot)) * area * EnchantedLookRules.EnvironmentLightScale;
                    break;
                }
                case Mode.EmergencyBeacon:
                {
                    // Pulso rítmico de sinalizador de emergência (ciclo ~1,6 s: sobe rápido, pisca, cai para 12%).
                    float cycle = Mathf.Repeat(t * 0.625f + _seed * 0.13f, 1f);
                    float pulse = cycle < 0.18f
                        ? Mathf.SmoothStep(0f, 1f, cycle / 0.18f)
                        : (cycle < 0.34f ? 1f : Mathf.SmoothStep(1f, 0f, Mathf.Clamp01((cycle - 0.34f) / 0.32f)));
                    float level = Mathf.Lerp(0.12f, 1.15f, pulse);
                    _light.intensity = BaseIntensity * level * area * EnchantedLookRules.EnvironmentLightScale;
                    _light.range = BaseRange * Mathf.Lerp(0.78f, 1.06f, pulse);
                    break;
                }
                default:
                    // Steady (luz de gameplay: socket/checkpoint/baú) não é tocada: o gameplay controla a intensidade.
                    break;
            }
        }

        /// <summary>
        /// Capturas em batch (editor parado, sem LateUpdate): registra as luzes da cena, roda o orçamento no foco dado e
        /// aplica flicker/pulso no instante <paramref name="time"/> — a mesma luz que o jogo mostraria.
        /// </summary>
        public static void EvaluateForBatch(Vector3 focus, float time)
        {
            foreach (var l in FindObjectsByType<KharDunEnvLight>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (l != null && l._light == null) l.Awake();
            // Não mexer em enabled aqui: OnEnable já registra, e ligar de novo duplicaria a lista.
            Registered.Clear();
            foreach (var l in FindObjectsByType<KharDunEnvLight>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (l != null && l.isActiveAndEnabled && !Registered.Contains(l)) Registered.Add(l);
            RunBudget(focus);
            _areaScale = _areaScaleTarget;
            _areaFrame = Time.frameCount;
            foreach (var l in Registered)
            {
                if (l._light == null) continue;
                l._light.enabled = l._allowedByBudget;
                if (l.AllowShadows) l._light.shadows = l._allowedByBudget && l._shadowByBudget ? LightShadows.Soft : LightShadows.None;
                if (l._allowedByBudget) l.Animate(time, _areaScale);
            }
        }

        private static void RunBudgetIfDue()
        {
            if (Time.frameCount == _budgetFrame) return;
            if (Time.unscaledTime < _nextBudgetTime) return;
            _budgetFrame = Time.frameCount;
            _nextBudgetTime = Time.unscaledTime + BudgetIntervalSeconds;
            RunBudget(ResolveFocus());
        }

        private static void RunBudget(Vector3 focus)
        {

            BudgetLights.Clear();
            BudgetInputs.Clear();
            for (int i = 0; i < Registered.Count; i++)
            {
                var l = Registered[i];
                if (l == null) continue;
                BudgetLights.Add(l);
                BudgetInputs.Add(new KharDunLightingProfile.BudgetInput
                {
                    Distance = (l.transform.position - focus).magnitude,
                    Priority = l.Priority,
                    CullDistance = l.CullDistance,
                    AllowShadows = l.AllowShadows,
                    ShadowDistance = l.ShadowDistance
                });
            }
            int n = BudgetLights.Count;
            if (_activeBuf.Length < n) { _activeBuf = new bool[n * 2]; _shadowBuf = new bool[n * 2]; }
            int maxActive = PerformanceProfile.IsReducedQuality ? 4 : MaxActiveDesktop;
            int maxShadowed = PerformanceProfile.IsReducedQuality ? 0 : KharDunLightingProfile.MaxShadowedDesktop;
            KharDunLightingProfile.SelectBudget(BudgetInputs, maxActive, maxShadowed, _activeBuf, _shadowBuf);

            float lit = 0f;
            for (int i = 0; i < n; i++)
            {
                var l = BudgetLights[i];
                l._allowedByBudget = _activeBuf[i];
                l._shadowByBudget = _shadowBuf[i];
                if (!l._allowedByBudget || l._light == null) continue;
                lit += IrradianceAt(l.BaseIntensity, l.BaseRange, BudgetInputs[i].Distance);
            }
            EnvLightAtFocus = lit;
            // Orçamento por área: se a soma passa do teto, todas as ativas descem juntas (sem mudar a proporção).
            _areaScaleTarget = lit > MaxLitAtFocus ? Mathf.Clamp(MaxLitAtFocus / lit, 0.45f, 1f) : 1f;
        }

        /// <summary>Fator do orçamento suavizado (1 vez por quadro, ≈0,3 s de transição).</summary>
        private static float UpdateAreaScale()
        {
            if (_areaFrame != Time.frameCount)
            {
                _areaFrame = Time.frameCount;
                _areaScale = Mathf.Lerp(_areaScale, _areaScaleTarget, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
            }
            return _areaScale;
        }

        /// <summary>
        /// Irradiância de uma pontual URP a <paramref name="distance"/> m (pura): I · janela / d², janela = (1 − (d²/r²)²)².
        /// É o que de fato acende o chão/monstro (inverso do quadrado), não a intensidade crua.
        /// </summary>
        public static float IrradianceAt(float intensity, float range, float distance)
        {
            float r = Mathf.Max(0.1f, range);
            float d2 = Mathf.Max(distance * distance, MinLitDistance * MinLitDistance);
            float x = d2 / (r * r);
            float win = Mathf.Clamp01(1f - x * x);
            return intensity * win * win / d2;
        }

        /// <summary>Soma de luz que entra no orçamento por área (pura, para testes): aproximação da queda do URP.</summary>
        public static float AreaScaleFor(float litAtFocus) =>
            litAtFocus > MaxLitAtFocus ? Mathf.Clamp(MaxLitAtFocus / litAtFocus, 0.45f, 1f) : 1f;

        /// <summary>Soma aproximada da luz das pontuais de ambiente no herói (atualizada no orçamento, a cada 0,3 s).</summary>
        public static float EnvLightAtFocus { get; private set; }

        private static float _lanternLit;
        private static int _lanternFrame = -1;

        /// <summary>
        /// Fator para a lanterna HD2D do herói não empilhar com cristal/fogo/lava (QA 29/11): 1 longe de luzes,
        /// cai até <paramref name="minScale"/> quando o herói já está dentro de uma mancha forte de luz.
        /// </summary>
        public static float LanternScale(float minScale = 0.45f)
        {
            if (Registered.Count == 0) return 1f;
            // O orçamento só recalcula a cada 0,3 s: suaviza (≈0,25 s) para a lanterna não "pular" de degrau.
            if (Time.frameCount != _lanternFrame)
            {
                _lanternFrame = Time.frameCount;
                _lanternLit = Mathf.Lerp(_lanternLit, EnvLightAtFocus, 1f - Mathf.Exp(-4f * Time.unscaledDeltaTime));
            }
            // Só abaixa a lanterna quando a mancha de luz já é forte de verdade (irradiância > ~1.5); antes de 06/12 caía já em 0.6.
            float t = Mathf.Clamp01((_lanternLit - 1.5f) / 3.0f);
            return Mathf.Lerp(1f, minScale, t * t * (3f - 2f * t));
        }

        private static Vector3 ResolveFocus()
        {
            if (_runtime == null) _runtime = FindFirstObjectByType<KharDunSceneRuntimeController>();
            if (_runtime != null && _runtime.HeroTransform != null) return _runtime.HeroTransform.position;
            var cam = Camera.main;
            if (cam != null)
            {
                // Ponto do chão olhado pela câmera tática (plano y = 0).
                Vector3 o = cam.transform.position;
                Vector3 f = cam.transform.forward;
                if (f.y < -0.05f) return o + f * (-o.y / f.y);
                return o;
            }
            return Vector3.zero;
        }
    }
}
