using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation
{
    /// <summary>Um "clima" de zona da Fase 1: sol, ambiente de céu (Trilight), neblina e grading.</summary>
    [Serializable]
    public struct KharDunAtmosphereKey
    {
        public string Name;
        [Tooltip("Posição da zona no eixo do caminho (metros no mundo, projetado em AxisDirection).")]
        public float AxisValue;

        public Color SunColor;
        public float SunIntensity;
        public Vector3 SunEuler;
        [Range(0f, 1f)] public float SunShadowStrength;

        public Color AmbientSky;
        public Color AmbientEquator;
        public Color AmbientGround;

        public Color FogColor;
        public float FogDensity;

        public float PostExposure;
        public float Saturation;
        public float Contrast;
        public Color ColorFilter;
        public float Vignette;

        [Header("Grading AAA (opcional; só vale com GradeEnabled)")]
        [Tooltip("Liga Split Toning + Lift/Gamma/Gain desta chave (cenas antigas ficam como estavam).")]
        public bool GradeEnabled;
        public Color SplitShadows;
        public Color SplitHighlights;
        [Range(-100f, 100f)] public float SplitBalance;
        public Vector4 Lift;
        public Vector4 Gamma;
        public Vector4 Gain;

        /// <summary>Cor neutra do Split Toning do URP (cinza médio = sem tom).</summary>
        public static readonly Color NeutralSplit = new Color(0.5f, 0.5f, 0.5f, 1f);
        /// <summary>Lift/Gamma/Gain neutro do URP: (1,1,1,offset).</summary>
        public static Vector4 NeutralLgg(float w) => new Vector4(1f, 1f, 1f, w);
        private static Color GradeOr(KharDunAtmosphereKey k, Color c, Color neutral) => k.GradeEnabled ? c : neutral;

        public static KharDunAtmosphereKey Lerp(KharDunAtmosphereKey a, KharDunAtmosphereKey b, float t)
        {
            t = Mathf.Clamp01(t);
            return new KharDunAtmosphereKey
            {
                Name = t < 0.5f ? a.Name : b.Name,
                AxisValue = Mathf.Lerp(a.AxisValue, b.AxisValue, t),
                SunColor = Color.Lerp(a.SunColor, b.SunColor, t),
                SunIntensity = Mathf.Lerp(a.SunIntensity, b.SunIntensity, t),
                SunEuler = Quaternion.Slerp(Quaternion.Euler(a.SunEuler), Quaternion.Euler(b.SunEuler), t).eulerAngles,
                SunShadowStrength = Mathf.Lerp(a.SunShadowStrength, b.SunShadowStrength, t),
                AmbientSky = Color.Lerp(a.AmbientSky, b.AmbientSky, t),
                AmbientEquator = Color.Lerp(a.AmbientEquator, b.AmbientEquator, t),
                AmbientGround = Color.Lerp(a.AmbientGround, b.AmbientGround, t),
                FogColor = Color.Lerp(a.FogColor, b.FogColor, t),
                FogDensity = Mathf.Lerp(a.FogDensity, b.FogDensity, t),
                PostExposure = Mathf.Lerp(a.PostExposure, b.PostExposure, t),
                Saturation = Mathf.Lerp(a.Saturation, b.Saturation, t),
                Contrast = Mathf.Lerp(a.Contrast, b.Contrast, t),
                ColorFilter = Color.Lerp(a.ColorFilter, b.ColorFilter, t),
                Vignette = Mathf.Lerp(a.Vignette, b.Vignette, t),
                GradeEnabled = a.GradeEnabled || b.GradeEnabled,
                SplitShadows = Color.Lerp(GradeOr(a, a.SplitShadows, NeutralSplit), GradeOr(b, b.SplitShadows, NeutralSplit), t),
                SplitHighlights = Color.Lerp(GradeOr(a, a.SplitHighlights, NeutralSplit), GradeOr(b, b.SplitHighlights, NeutralSplit), t),
                SplitBalance = Mathf.Lerp(a.GradeEnabled ? a.SplitBalance : 0f, b.GradeEnabled ? b.SplitBalance : 0f, t),
                Lift = Vector4.Lerp(a.GradeEnabled ? a.Lift : NeutralLgg(0f), b.GradeEnabled ? b.Lift : NeutralLgg(0f), t),
                Gamma = Vector4.Lerp(a.GradeEnabled ? a.Gamma : NeutralLgg(0f), b.GradeEnabled ? b.Gamma : NeutralLgg(0f), t),
                Gain = Vector4.Lerp(a.GradeEnabled ? a.Gain : NeutralLgg(0f), b.GradeEnabled ? b.Gain : NeutralLgg(0f), t)
            };
        }
    }

    /// <summary>
    /// Clima por zona da Fase 1 (Khar-Dûn). No Cenário A o clima muda conforme o herói anda pelo caminho:
    /// deserto (sol forte) -> meio areia/pedra -> rocha -> entrada da caverna. Nos Cenários B/C é a caverna
    /// (ambiente frio e escuro, cristais como fonte principal). Quando este componente existe na cena ele é a
    /// autoridade de sol/ambiente/neblina/grading (o KharDunSceneRuntimeController não sobrescreve mais).
    /// Bloom continua com o HD2DEnvironmentController / Configurações.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KharDunZoneAtmosphere : MonoBehaviour
    {
        public Light Sun;
        [Tooltip("Eixo do caminho no mundo (Cenário A: +X = da nave rumo à caverna).")]
        public Vector3 AxisDirection = Vector3.right;
        [Tooltip("Chaves ordenadas por AxisValue (crescente).")]
        public KharDunAtmosphereKey[] Keys = Array.Empty<KharDunAtmosphereKey>();
        [Tooltip("Tempo (s) para o clima alcançar a zona nova (transição suave ao andar).")]
        public float SmoothSeconds = 1.6f;
        [Tooltip("Pinta o fundo da câmera com a cor da neblina (borda distante some na poeira/escuridão).")]
        public bool DriveCameraBackground = true;

        private KharDunAtmosphereKey _current;
        private bool _hasCurrent;
        private KharDunSceneRuntimeController _runtime;
        private readonly List<Volume> _volumes = new List<Volume>(4);
        private float _nextVolumeRefresh;

        public KharDunAtmosphereKey Current => _current;

        public KharDunAtmosphereKey Evaluate(Vector3 worldPos)
        {
            if (Keys == null || Keys.Length == 0) return _current;
            if (Keys.Length == 1) return Keys[0];

            Vector3 axis = AxisDirection.sqrMagnitude > 1e-6f ? AxisDirection.normalized : Vector3.right;
            float a = Vector3.Dot(worldPos, axis);
            if (a <= Keys[0].AxisValue) return Keys[0];
            int last = Keys.Length - 1;
            if (a >= Keys[last].AxisValue) return Keys[last];
            for (int i = 0; i < last; i++)
            {
                var k0 = Keys[i];
                var k1 = Keys[i + 1];
                if (a >= k0.AxisValue && a <= k1.AxisValue)
                {
                    float span = Mathf.Max(0.001f, k1.AxisValue - k0.AxisValue);
                    float t = (a - k0.AxisValue) / span;
                    t = t * t * (3f - 2f * t); // smoothstep: sem "degrau" na troca de zona
                    return KharDunAtmosphereKey.Lerp(k0, k1, t);
                }
            }
            return Keys[last];
        }

        /// <summary>Aplica na hora o clima do ponto (usado pelas capturas do editor e ao entrar na cena).</summary>
        public void ApplyAt(Vector3 worldPos)
        {
            _current = Evaluate(worldPos);
            _hasCurrent = true;
            Apply(_current, true);
        }

        /// <summary>Encaixa o clima no foco atual sem transição (chamado depois do setup da caverna).</summary>
        public void SnapToFocus()
        {
            ApplyAt(ResolveFocus());
        }

        private void Start()
        {
            SnapToFocus();
        }

        private void LateUpdate()
        {
            var target = Evaluate(ResolveFocus());
            if (!_hasCurrent)
            {
                _current = target;
                _hasCurrent = true;
            }
            else
            {
                float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / Mathf.Max(0.05f, SmoothSeconds));
                _current = KharDunAtmosphereKey.Lerp(_current, target, k);
            }
            Apply(_current, false);
        }

        private Vector3 ResolveFocus()
        {
            if (Application.isPlaying)
            {
                if (_runtime == null) _runtime = FindFirstObjectByType<KharDunSceneRuntimeController>();
                if (_runtime != null)
                {
                    if (_runtime.HeroTransform != null) return _runtime.HeroTransform.position;
                    return _runtime.CameraFocusPoint;
                }
            }
            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 o = cam.transform.position;
                Vector3 f = cam.transform.forward;
                if (f.y < -0.05f) return o + f * (-o.y / f.y);
                return o;
            }
            return transform.position;
        }

        private void Apply(KharDunAtmosphereKey k, bool forceVolumeRefresh)
        {
            // Perfil ENCANTADO: doma grading/luz/névoa da chave (cenas salvas + ajustes de runtime) sem tocar em _current.
            k = EnchantedLookRules.Tame(k);
            if (Sun != null)
            {
                Sun.color = k.SunColor;
                Sun.intensity = k.SunIntensity;
                Sun.transform.rotation = Quaternion.Euler(k.SunEuler);
                Sun.shadowStrength = Mathf.Min(k.SunShadowStrength, 0.62f);
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            // Piso mágico mínimo em cavernas (EnchantedLookRules: caverna = ciano/indigo, nunca breu absoluto)
            RenderSettings.ambientSkyColor = new Color(
                Mathf.Max(k.AmbientSky.r, 0.38f),
                Mathf.Max(k.AmbientSky.g, 0.36f),
                Mathf.Max(k.AmbientSky.b, 0.42f), 1f);
            RenderSettings.ambientEquatorColor = new Color(
                Mathf.Max(k.AmbientEquator.r, 0.32f),
                Mathf.Max(k.AmbientEquator.g, 0.30f),
                Mathf.Max(k.AmbientEquator.b, 0.35f), 1f);
            RenderSettings.ambientGroundColor = new Color(
                Mathf.Max(k.AmbientGround.r, 0.11f),
                Mathf.Max(k.AmbientGround.g, 0.10f),
                Mathf.Max(k.AmbientGround.b, 0.13f), 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = k.FogColor;
            RenderSettings.fogDensity = k.FogDensity;

            if (DriveCameraBackground)
            {
                var cam = Camera.main;
                if (cam != null)
                {
                    if (RenderSettings.skybox == null && cam.clearFlags != CameraClearFlags.SolidColor)
                        cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = k.FogColor;
                }
            }

            if (forceVolumeRefresh || !Application.isPlaying || Time.unscaledTime >= _nextVolumeRefresh)
            {
                _nextVolumeRefresh = Time.unscaledTime + 8f;
                _volumes.Clear();
                _volumes.AddRange(FindObjectsByType<Volume>(FindObjectsSortMode.None));
            }

            float postExposure = EnchantedLookRules.PostExposure(Mathf.Max(k.PostExposure, EnchantedLookRules.CavePostExposure));

            for (int i = 0; i < _volumes.Count; i++)
            {
                var vol = _volumes[i];
                if (vol == null || !vol.isGlobal) continue;
                // Em Play usa a cópia de runtime; no editor (capturas) mexe no perfil salvo sem criar componentes novos.
                VolumeProfile profile = Application.isPlaying ? vol.profile : vol.sharedProfile;
                if (profile == null) continue;

                if (profile.TryGet(out ColorAdjustments adj))
                {
                    adj.active = true;
                    adj.postExposure.Override(postExposure);
                    adj.saturation.Override(k.Saturation);
                    adj.contrast.Override(k.Contrast);
                    adj.colorFilter.Override(k.ColorFilter);
                }
                else if (Application.isPlaying)
                {
                    adj = profile.Add<ColorAdjustments>(true);
                    adj.postExposure.Override(postExposure);
                    adj.saturation.Override(k.Saturation);
                    adj.contrast.Override(k.Contrast);
                    adj.colorFilter.Override(k.ColorFilter);
                }

                if (profile.TryGet(out Vignette vig))
                {
                    vig.active = true;
                    vig.intensity.Override(k.Vignette);
                }
                if (k.GradeEnabled)
                {
                    // AAA Fase 1: sombras azuladas / luz âmbar por faixa (perfil da cena já traz os componentes;
                    // em Play cria se faltar, igual ao ColorAdjustments)
                    if (profile.TryGet(out SplitToning split) || (Application.isPlaying && (split = profile.Add<SplitToning>(true)) != null))
                    {
                        split.active = true;
                        split.shadows.Override(k.SplitShadows);
                        split.highlights.Override(k.SplitHighlights);
                        split.balance.Override(k.SplitBalance);
                    }
                    if (profile.TryGet(out LiftGammaGain lgg) || (Application.isPlaying && (lgg = profile.Add<LiftGammaGain>(true)) != null))
                    {
                        lgg.active = true;
                        lgg.lift.Override(k.Lift);
                        lgg.gamma.Override(k.Gamma);
                        lgg.gain.Override(k.Gain);
                    }
                }
            }
        }
    }
}
