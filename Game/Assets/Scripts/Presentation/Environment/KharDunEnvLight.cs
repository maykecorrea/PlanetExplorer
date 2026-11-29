using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Luz de cenário da Fase 1 (Khar-Dûn): fogo com flicker, cristal com pulso lento ou luz fixa,
    /// mais um orçamento global de luzes (só as N mais próximas do herói/câmera ficam ligadas).
    /// - PC (Forward+): até <see cref="MaxActiveDesktop"/> luzes de cenário ao mesmo tempo.
    /// - Modo leve (<see cref="PerformanceProfile.IsLowSpec"/>): quem decide é o PerformanceProfile (<see cref="MaxActiveLowSpec"/> = 3
    ///   mais próximas); este componente só anima, para não brigar com ele.
    /// Só mexe em <c>Light.enabled</c>. Quem liga/desliga o GameObject (gameplay: luz de socket limpo, portal oculto)
    /// continua mandando: objeto inativo sai do orçamento.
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
            Magma = 3
        }

        public const int MaxActiveDesktop = 12;
        public const int MaxActiveLowSpec = 3;
        public const float BudgetIntervalSeconds = 0.3f;
        /// <summary>
        /// Teto de luz somada das pontuais de cenário no foco (herói). Acima disso todas as ativas escalam juntas
        /// (orçamento por área: fogo + cristal + lava empilhados não estouram o chão nem o bloom).
        /// </summary>
        public const float MaxLitAtFocus = 7.5f;
        /// <summary>Velocidade do pulso do cristal (rad/s). Igual ao _PulseSpeed do shader PD_KharDunCrystalFaceted.</summary>
        public const float CrystalPulseSpeed = 1.1f;

        [Tooltip("Steady = fixa, Fire = fogueira/braseiro, CrystalPulse = brilho lento do cristal, Magma = lava (flicker lento).")]
        public Mode LightMode = Mode.Steady;
        [Tooltip("Intensidade base (o flicker oscila em volta dela). 0 = usa a intensidade atual da luz no Awake.")]
        public float BaseIntensity;
        [Tooltip("Alcance base. 0 = usa o alcance atual da luz no Awake.")]
        public float BaseRange;
        [Tooltip("Acima desta distância do foco (herói ou câmera) a luz desliga.")]
        public float CullDistance = 40f;
        [Tooltip("Prioridade no orçamento: maior ganha empate de distância (fogueira/checkpoint > cristal decorativo).")]
        public float Priority = 1f;

        private static readonly List<KharDunEnvLight> Registered = new List<KharDunEnvLight>(64);
        private static readonly List<KharDunEnvLight> SortBuffer = new List<KharDunEnvLight>(64);
        private static float _nextBudgetTime;
        private static int _budgetFrame = -1;
        private static KharDunSceneRuntimeController _runtime;

        private Light _light;
        private float _seed;
        private bool _allowedByBudget = true;
        private float _sortKey;
        private Vector3 _basePos;
        private Color _baseColor;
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
            }
            Vector3 p = transform.position;
            _seed = Mathf.Abs(p.x * 12.9898f + p.z * 78.233f) % 97f;
            _basePos = transform.localPosition;
            _baseColor = _light != null ? _light.color : Color.white;
        }

        private void OnEnable()
        {
            if (!Registered.Contains(this)) Registered.Add(this);
            _nextBudgetTime = 0f; // reavalia no próximo quadro
        }

        private void OnDisable()
        {
            Registered.Remove(this);
            _nextBudgetTime = 0f;
        }

        private void Update()
        {
            if (_light == null) return;

            if (PerformanceProfile.IsLowSpec)
            {
                // No modo leve quem liga/desliga é o PerformanceProfile.LimitLights (3 mais próximas da câmera);
                // aqui só anima, para os dois não brigarem (pisca-pisca).
                if (!_light.enabled) return;
            }
            else
            {
                RunBudgetIfDue();
                if (_light.enabled != _allowedByBudget) _light.enabled = _allowedByBudget;
                if (!_allowedByBudget) return;
            }

            float t = Time.time;
            float area = UpdateAreaScale();
            switch (LightMode)
            {
                case Mode.Fire:
                {
                    float n = Mathf.PerlinNoise(_seed, t * 7.3f) * 0.62f + Mathf.PerlinNoise(_seed + 31.7f, t * 17.9f) * 0.38f;
                    // flicker sutil (±15%): fogo vivo sem "pisca-pisca" de lâmpada
                    _light.intensity = BaseIntensity * (0.85f + 0.30f * n) * area;
                    _light.range = BaseRange * (0.96f + 0.06f * n);
                    // brasa mais fraca = luz um pouco mais vermelha (≈1800K), pico mais amarelo (≈2200K)
                    _light.color = Color.Lerp(_baseColor * new Color(1f, 0.86f, 0.70f, 1f), _baseColor, 0.35f + 0.65f * n);
                    // Chama "dança": desloca a luz alguns centímetros (as sombras de contato dos props mexem junto).
                    float jx = (Mathf.PerlinNoise(_seed + 7.1f, t * 3.1f) - 0.5f) * 0.12f;
                    float jz = (Mathf.PerlinNoise(_seed + 13.3f, t * 3.4f) - 0.5f) * 0.12f;
                    transform.localPosition = _basePos + new Vector3(jx, 0f, jz);
                    break;
                }
                case Mode.Magma:
                {
                    float n = Mathf.PerlinNoise(_seed, t * 1.4f);
                    _light.intensity = BaseIntensity * (0.82f + 0.30f * n) * area;
                    break;
                }
                case Mode.CrystalPulse:
                {
                    Vector3 pivot = PulseAnchor != null ? PulseAnchor.position : transform.position;
                    float k = Mathf.Clamp01(PulseAmount);
                    _light.intensity = BaseIntensity * (1f - k + k * CrystalPulse01(t, pivot)) * area;
                    break;
                }
                default:
                    // Steady (luz de gameplay: socket/checkpoint/baú) não é tocada: o gameplay controla a intensidade.
                    break;
            }
        }

        private static void RunBudgetIfDue()
        {
            // Um único cálculo por quadro, a cada BudgetIntervalSeconds, para todas as luzes registradas.
            if (_budgetFrame == Time.frameCount) return;
            if (Time.unscaledTime < _nextBudgetTime) return;
            _budgetFrame = Time.frameCount;
            _nextBudgetTime = Time.unscaledTime + BudgetIntervalSeconds;

            Vector3 focus = ResolveFocus();
            int maxActive = MaxActiveDesktop;

            SortBuffer.Clear();
            for (int i = 0; i < Registered.Count; i++)
            {
                var l = Registered[i];
                if (l == null) continue;
                float d = (l.transform.position - focus).magnitude;
                if (d > l.CullDistance)
                {
                    l._allowedByBudget = false;
                    continue;
                }
                l._sortKey = d / Mathf.Max(0.1f, l.Priority);
                SortBuffer.Add(l);
            }

            SortBuffer.Sort((a, b) => a._sortKey.CompareTo(b._sortKey));
            float lit = 0f;
            for (int i = 0; i < SortBuffer.Count; i++)
            {
                var l = SortBuffer[i];
                l._allowedByBudget = i < maxActive;
                if (!l._allowedByBudget || l._light == null) continue;
                // Contribuição aproximada no herói (queda suave do URP: (1 - (d/r)^2)^2).
                float r = Mathf.Max(0.1f, l.BaseRange);
                float x = Mathf.Clamp01((l.transform.position - focus).magnitude / r);
                float fall = (1f - x * x);
                lit += l.BaseIntensity * fall * fall;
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
            float t = Mathf.Clamp01((_lanternLit - 1.2f) / 4.5f);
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
